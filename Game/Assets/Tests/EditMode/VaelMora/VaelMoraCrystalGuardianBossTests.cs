using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Boss final da Fase 3 (Guardião do Cristal): escala 17 m, clipes, LODs, pés no chão e sincronia golpe/telegraph.</summary>
    public sealed class VaelMoraCrystalGuardianBossTests
    {
        [Test]
        public void Scale_Is_Colossal_16_to_18m_About_Ten_Heroes()
        {
            Assert.That(VaelMoraCrystalGuardianBoss.TargetHeightMeters, Is.InRange(16f, 18f));
            Assert.That(VaelMoraCrystalGuardianBoss.HeroRatio, Is.InRange(8.8f, 10f));
        }

        [Test]
        public void Attack_Clip_Impact_Lands_At_End_Of_Telegraph()
        {
            foreach (CrystalGuardianAttack a in System.Enum.GetValues(typeof(CrystalGuardianAttack)))
            {
                var clip = VaelMoraCrystalGuardianBoss.ClipFor(a);
                float impact = VaelMoraCrystalGuardianBoss.ImpactSeconds(clip);
                Assert.Greater(impact, 0.5f, clip);
                float tel = CrystalGuardianFight.TelegraphSeconds;
                Assert.AreEqual(tel, impact / VaelMoraCrystalGuardianBoss.SpeedForTelegraph(clip, tel), 0.05f, clip + " (estágio 1)");
                Assert.AreEqual(tel * 0.85f, impact / VaelMoraCrystalGuardianBoss.SpeedForTelegraph(clip, tel * 0.85f), 0.05f, clip + " (estágio 2)");
            }
        }

        [Test]
        public void Model_Has_All_Clips_Lods_And_Budget()
        {
            var model = Resources.Load<GameObject>(VaelMoraCrystalGuardianBoss.ModelResourcePath);
            Assert.IsNotNull(model, "FBX do boss em Resources/" + VaelMoraCrystalGuardianBoss.ModelResourcePath);
            var anim = model.GetComponentInChildren<Animation>(true);
            Assert.IsNotNull(anim, "rig Legacy");
            foreach (var c in VaelMoraCrystalGuardianBoss.AllClips) Assert.IsNotNull(anim[c], "clipe " + c);
            var lod = model.GetComponentInChildren<LODGroup>(true);
            Assert.IsNotNull(lod, "LODGroup (_LOD0/_LOD1/_LOD2)");
            Assert.AreEqual(3, lod.lodCount);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.name.EndsWith("LOD0")) Assert.LessOrEqual(smr.sharedMesh.triangles.Length / 3, 62000, "orçamento LOD0");
        }

        [Test]
        public void Spawned_Boss_Is_17m_With_Feet_On_Ground()
        {
            var boss = VaelMoraCrystalGuardianBoss.Spawn(null, Vector3.zero, Quaternion.identity);
            Assert.IsNotNull(boss);
            try
            {
                Assert.IsNotNull(boss.Anim);
                var foot = new[] { Find(boss.transform, "foot.L"), Find(boss.transform, "foot.R") };
                Assert.IsNotNull(foot[0]); Assert.IsNotNull(foot[1]);
                boss.Anim[VaelMoraCrystalGuardianBoss.Idle].clip.SampleAnimation(boss.Anim.gameObject, 0f);
                var b = BakedBounds(boss.gameObject);
                Assert.AreEqual(VaelMoraCrystalGuardianBoss.TargetHeightMeters, b.size.y, VaelMoraCrystalGuardianBoss.TargetHeightMeters * 0.04f, "altura 16–18 m");
                float sole = SoleY(boss.gameObject, foot[0].position, foot[1].position, 0.17f * VaelMoraCrystalGuardianBoss.WorldScale);
                Assert.AreEqual(0f, sole, 0.15f, "sola dos pés no chão (y=0)");
                Assert.Greater(b.min.y, -0.5f, "só a barra do manto/cauda pode afundar um pouco no chão");
                float rest = Mathf.Min(foot[0].position.y, foot[1].position.y);
                // pés plantados (IK) em todos os clipes de combate/locomoção, exceto a queda da morte
                foreach (var clip in VaelMoraCrystalGuardianBoss.AllClips)
                {
                    if (clip == VaelMoraCrystalGuardianBoss.Death) continue;
                    var c = boss.Anim[clip].clip;
                    for (float t = 0f; t <= c.length; t += 1f / 10f)
                    {
                        c.SampleAnimation(boss.Anim.gameObject, t);
                        float lo = Mathf.Min(foot[0].position.y, foot[1].position.y);
                        Assert.AreEqual(rest, lo, 0.04f * VaelMoraCrystalGuardianBoss.WorldScale, $"{clip} t={t:F1}: pé de apoio no chão");
                    }
                }
            }
            finally { Object.DestroyImmediate(boss.gameObject); }
        }

        static Transform Find(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        /// <summary>Menor Y da malha perto dos pés (sem a cauda do manto).</summary>
        static float SoleY(GameObject go, Vector3 fl, Vector3 fr, float r)
        {
            float m = 99f, r2 = r * r;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.name.EndsWith("LOD0")) continue;
                var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                var l2w = smr.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    var w = l2w.MultiplyPoint3x4(v);
                    float a = (w.x - fl.x) * (w.x - fl.x) + (w.z - fl.z) * (w.z - fl.z), b = (w.x - fr.x) * (w.x - fr.x) + (w.z - fr.z) * (w.z - fr.z);
                    if ((a < r2 || b < r2) && w.y < Mathf.Min(fl.y, fr.y) + r) m = Mathf.Min(m, w.y);
                }
                Object.DestroyImmediate(mesh);
            }
            return m;
        }

        static Bounds BakedBounds(GameObject go)
        {
            Bounds b = default; bool any = false;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.name.EndsWith("LOD0")) continue;
                var m = new Mesh(); smr.BakeMesh(m, true);
                var l2w = smr.transform.localToWorldMatrix;
                foreach (var v in m.vertices) { var w = l2w.MultiplyPoint3x4(v); if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w); }
                Object.DestroyImmediate(m);
            }
            return b;
        }
    }
}
