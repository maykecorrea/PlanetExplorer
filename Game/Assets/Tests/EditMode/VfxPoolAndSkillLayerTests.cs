using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>DS-11 etapa a: pool de VFX (sem Instantiate/Destroy no combate) + escala do modo leve.</summary>
    public sealed class VfxPoolTests
    {
        [SetUp]
        public void SetUp()
        {
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = true;
            VfxQuality.ForceLowSpec = false;
        }

        [TearDown]
        public void TearDown()
        {
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = false;
            VfxQuality.ForceLowSpec = null;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (go != null && go.transform.parent == null && (go.name.StartsWith("Skill") || go.name.StartsWith("AAA_") || go.name.StartsWith("pool_test")))
                    Object.DestroyImmediate(go);
        }

        [Test]
        public void Acquire_Release_Acquire_ReusesSameObject()
        {
            var a = VfxPool.Acquire("pool_test", () => new GameObject("pool_test"));
            VfxPool.Release(a);
            Assert.IsFalse(a.gameObject.activeSelf, "devolvido fica inativo");
            Assert.AreEqual(1, VfxPool.FreeCount("pool_test"));
            var b = VfxPool.Acquire("pool_test", () => new GameObject("pool_test"));
            Assert.AreSame(a, b);
            Assert.IsTrue(b.gameObject.activeSelf);
            Assert.AreEqual(1, VfxPool.Created);
            Assert.AreEqual(1, VfxPool.Reused);
            Assert.AreEqual(1, VfxPool.Active);
        }

        [Test]
        public void Release_Twice_IsIgnored_And_OnReleasedRunsOnce()
        {
            int calls = 0;
            var a = VfxPool.Acquire("pool_test", () => new GameObject("pool_test"));
            a.OnReleased = () => calls++;
            VfxPool.Release(a);
            VfxPool.Release(a);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, VfxPool.FreeCount("pool_test"));
            Assert.AreEqual(0, VfxPool.Active);
        }

        [Test]
        public void Prewarm_FillsFreeList_WithoutLeavingActives()
        {
            VfxPool.Prewarm("pool_test", 5, () => new GameObject("pool_test"));
            Assert.AreEqual(5, VfxPool.FreeCount("pool_test"));
            Assert.AreEqual(0, VfxPool.Active);
            for (int i = 0; i < 5; i++) VfxPool.Acquire("pool_test", null);
            Assert.AreEqual(5, VfxPool.Created, "acquire depois do prewarm não cria nada novo");
        }

        [Test]
        public void FreeList_IsCapped()
        {
            var list = new System.Collections.Generic.List<PooledVfx>();
            for (int i = 0; i < VfxPool.MaxFreePerKey + 6; i++) list.Add(VfxPool.Acquire("pool_test", () => new GameObject("pool_test")));
            foreach (var p in list) VfxPool.Release(p);
            Assert.AreEqual(VfxPool.MaxFreePerKey, VfxPool.FreeCount("pool_test"));
        }

        [Test]
        public void Tick_ReleaseAfter_And_SafetyLifetime_ReturnToPool()
        {
            var a = VfxPool.Acquire("pool_test", () => new GameObject("pool_test"));
            a.ReleaseAfter(0.5f);
            a.Tick(0.3f);
            Assert.IsFalse(a.InPool);
            a.Tick(0.3f);
            Assert.IsTrue(a.InPool);

            var b = VfxPool.Acquire("pool_test", null);
            Assert.AreSame(a, b, "o relógio zera no reuso");
            b.SetSafetyLifetime(1f);
            b.Tick(0.9f);
            Assert.IsFalse(b.InPool);
            b.Tick(0.2f);
            Assert.IsTrue(b.InPool);
        }

        [Test]
        public void VfxQuality_LowSpec_ScalesCountsAndLights()
        {
            VfxQuality.ForceLowSpec = false;
            Assert.AreEqual(20, VfxQuality.Count(20));
            Assert.AreEqual(3, VfxQuality.MaxTransientLights);
            Assert.IsTrue(VfxQuality.ExtraLayers);
            VfxQuality.ForceLowSpec = true;
            Assert.AreEqual(9, VfxQuality.Count(20));
            Assert.AreEqual(1, VfxQuality.Count(1), "nunca zera um burst que existia");
            Assert.AreEqual(0, VfxQuality.Count(0));
            Assert.AreEqual(1, VfxQuality.MaxTransientLights);
            Assert.IsFalse(VfxQuality.ExtraLayers);
        }

        [Test]
        public void Projectile_EndThenSpawn_ReusesRoot_AndTurnsLightOff()
        {
            var r1 = SkillWorldVfx.SpawnProjectile(Vector3.zero, Vector3.forward, Color.cyan, Color.blue, 1f);
            Assert.IsNotNull(r1);
            int created = VfxPool.Created;
            SkillWorldVfx.EndProjectile(r1);
            var light = r1.GetComponentInChildren<Light>(true);
            Assert.IsFalse(light.gameObject.activeSelf, "luz apaga na hora do fim");
            r1.GetComponent<PooledVfx>().Tick(0.7f);
            Assert.IsFalse(r1.activeSelf, "volta ao pool depois do rastro");
            var r2 = SkillWorldVfx.SpawnProjectile(Vector3.one, Vector3.right, Color.red, Color.yellow, 1f);
            Assert.AreSame(r1, r2, "segundo projétil reusa a mesma raiz");
            Assert.AreEqual(Vector3.one, r2.transform.position);
            Assert.IsTrue(r2.GetComponentInChildren<TrailRenderer>().emitting);
        }

        [Test]
        public void Impact_Twice_DoesNotGrowCreatedCount_AfterRelease()
        {
            SkillWorldVfx.Impact(Vector3.zero, 0f, Color.white, Color.gray, 1f, 0f);
            int firstCreated = VfxPool.Created;
            Assert.Greater(firstCreated, 0, "o impacto usa o pool");
            // devolve tudo que está ativo (simula o fim dos sistemas)
            foreach (var p in Object.FindObjectsByType<PooledVfx>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) VfxPool.Release(p);
            SkillWorldVfx.Impact(Vector3.one, 0f, Color.white, Color.gray, 1f, 0f);
            Assert.AreEqual(firstCreated, VfxPool.Created, "segundo impacto só reusa");
            Assert.Greater(VfxPool.Reused, 0);
        }

        [Test]
        public void HdrSparks_LowSpec_EmitsFewerParticles()
        {
            VfxQuality.ForceLowSpec = true;
            var ps = VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, Vector3.zero, Color.white, 20);
            Assert.IsNotNull(ps.GetComponent<PooledVfx>(), "sem pai = do pool");
            Assert.AreEqual(9f, ps.emission.GetBurst(0).count.constant);
        }
    }
}
