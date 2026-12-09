using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class VfxAuraCenterTests
    {
        const float CenterMaxXz = 0.05f;

        [Test]
        public void ZUpHelixProxy_WithoutCorrection_IsOffsetOnZ_AndWithCorrection_IsCenteredOnY()
        {
            var mesh = VfxMeshBasis.CreateZUpHelixProxy(radius: 1f, height: 2.6f);
            Vector3 pos = new Vector3(4f, 0.15f, 7f);
            Vector3 scale = new Vector3(0.75f, 0.65f, 0.75f);

            Vector3 raw = VfxMeshBasis.WorldBoundsCenter(mesh, pos, Quaternion.identity, scale);
            Assert.Greater(VfxMeshBasis.XzDistance(raw, pos), 0.8f,
                "Sem a correção, o centro da hélice Z-up deve cair longe do herói no XZ (o bug do print).");

            Quaternion corr = VfxMeshBasis.CorrectionRotation(VfxMeshKind.RibbonSpiral);
            Vector3 fixedCenter = VfxMeshBasis.WorldBoundsCenter(mesh, pos, corr, scale);
            Assert.Less(VfxMeshBasis.XzDistance(fixedCenter, pos), CenterMaxXz,
                $"Com -90° em X, o XZ deve ficar no herói (foi {VfxMeshBasis.XzDistance(fixedCenter, pos):0.000}).");
            Assert.Greater(fixedCenter.y - pos.y, 0.6f, "A hélice corrigida deve subir no Y, em volta do corpo.");
        }

        [Test]
        public void RibbonAndDomeMeshes_WhenLoaded_HaveXzCenterUnderThreshold_AfterCorrection()
        {
            AssertMeshCentered(VfxMeshKind.RibbonSpiral, new Vector3(0.75f, 0.65f, 0.75f));
            AssertMeshCentered(VfxMeshKind.DomeHemi, new Vector3(1.08f, 1.95f, 1.08f));
            AssertMeshCentered(VfxMeshKind.VortexFunnel, Vector3.one);
            AssertMeshCentered(VfxMeshKind.ChronoRings, Vector3.one * 0.72f);
            AssertMeshCentered(VfxMeshKind.GroundDisc, Vector3.one * 0.95f);
        }

        static void AssertMeshCentered(VfxMeshKind kind, Vector3 scale)
        {
            var mesh = VfxObjectPoolAndLibrary.GetMesh(kind);
            if (mesh == null)
            {
                Assert.Inconclusive($"Malha {kind} não carregou neste runner.");
                return;
            }
            Vector3 origin = new Vector3(3f, 0f, -2f);
            Vector3 raw = VfxMeshBasis.WorldBoundsCenter(mesh, origin, Quaternion.identity, scale);
            Vector3 fixedC = VfxMeshBasis.WorldBoundsCenter(mesh, origin, VfxMeshBasis.CorrectionRotation(kind), scale);
            // As malhas Z-up reais têm altura no Z; sem correção o XZ sai do origem.
            // (Se alguma já estivesse Y-up de verdade, raw também passaria — aí a correção não pode deslocar o XZ.)
            Assert.Less(VfxMeshBasis.XzDistance(fixedC, origin), CenterMaxXz, $"{kind} corrigida deve ficar no XZ do conjurador.");
            Assert.Less(VfxMeshBasis.XzDistance(fixedC, origin), VfxMeshBasis.XzDistance(raw, origin) + 0.001f);
        }

        [Test]
        public void LumProt_IsCasterAnchored_AndSpawnIgnoresOffsetTarget()
        {
            var spec = CharacterActionProfileCatalog.GetSkillChoreography("lum_prot");
            Assert.IsNotNull(spec, "lum_prot precisa ter coreografia.");
            Assert.AreEqual(MagicArtEffectPattern.ConcentricAegisDome, spec.VfxPattern);
            Assert.IsTrue(VfxMeshBasis.IsCasterAnchoredPattern(spec.VfxPattern));

            Vector3 caster = new Vector3(10f, 0f, 20f);
            Vector3 click = caster + new Vector3(1.8f, 0f, -0.4f);
            var go = AetherMagicArtEffect3DController.SpawnNow(spec, caster, click);
            try
            {
                Assert.IsNotNull(go);
                Assert.Less(VfxMeshBasis.XzDistance(go.transform.position, caster), CenterMaxXz,
                    "A aura de lum_prot deve nascer no conjurador, não no ponto de clique.");
            }
            finally
            {
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HasteRibbons_AreCenteredOnCaster_AndFollowAfterMove()
        {
            var host = AssertStatusRigFollows(StatusEffectType.Haste, "HasteRibbons");
            if (host != null) Object.DestroyImmediate(host);
        }

        [Test]
        public void ProtectDome_IsCenteredOnCaster_Follows_AndUsesSubtleFresnel()
        {
            var host = AssertStatusRigFollows(StatusEffectType.Protect, "ProtectFresnelDome");
            try
            {
                var mr = FindNamed<MeshRenderer>(host, "ProtectFresnelDome");
                if (mr == null)
                {
                    Assert.Inconclusive("Cúpula Protect não montou a malha (Resources ausente).");
                    return;
                }
                var mpb = new MaterialPropertyBlock();
                mr.GetPropertyBlock(mpb);
                float alpha = mpb.GetFloat("_Alpha");
                float fresnel = mpb.GetFloat("_FresnelPower");
                if (fresnel <= 0f && alpha <= 0f)
                {
                    Assert.Inconclusive("Shader da cúpula não expôs _Alpha/_FresnelPower (fallback).");
                    return;
                }
                Assert.LessOrEqual(alpha, 0.35f, $"Alfa da cúpula deve ser sutil (foi {alpha}).");
                Assert.GreaterOrEqual(fresnel, 3.2f, $"Fresnel na borda deve ressaltar o contorno (foi {fresnel}).");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void PersistentStatusAndPotionAuras_Use25PercentTranslucentOpacity()
        {
            Assert.AreEqual(0.25f, AetherStatusVfx3DController.StatusAuraAlphaMultiplier, 0.0001f);
            Assert.AreEqual(0.25f, AetherStatusVfx3DController.BuffVfxAlphaMultiplier, 0.0001f);
            Assert.AreEqual(0.25f, PotionLiquidAuraController.PersistentBuffOpacityMultiplier, 0.0001f);

            var checks = new (StatusEffectType status, string meshName)[]
            {
                (StatusEffectType.Haste, "HasteRibbons"),
                (StatusEffectType.Regen, "RegenSeal"),
                (StatusEffectType.Burn, "BurnFunnel"),
                (StatusEffectType.Poison, "PoisonVortex"),
            };

            foreach (var (status, meshName) in checks)
            {
                var host = AssertStatusRigFollows(status, meshName);
                try
                {
                    var mr = FindNamed<MeshRenderer>(host, meshName);
                    if (mr == null) continue;
                    var mpb = new MaterialPropertyBlock();
                    mr.GetPropertyBlock(mpb);
                    float alpha = mpb.GetFloat("_Alpha");
                    if (alpha <= 0f) continue; // fallback sem Resources
                    Assert.LessOrEqual(alpha, 0.25f, $"{status}/{meshName} deve usar alfa translúcido <= 0.25 (foi {alpha:0.000}).");
                }
                finally
                {
                    if (host != null) Object.DestroyImmediate(host);
                }
            }
        }

        static GameObject AssertStatusRigFollows(StatusEffectType status, string meshName, bool destroyHost = false)
        {
            var host = new GameObject("AuraCenterHost");
            host.transform.position = new Vector3(8f, 0.1f, 12f);
            var ctrl = host.AddComponent<AetherStatusVfx3DController>();
            var unit = new CombatUnitState { UnitId = "aura_test", Name = "Teste", BaseMaxHp = 200, CurrentHp = 200 };
            if (unit.Statuses == null) unit.Statuses = new List<ActiveStatusEffect>();
            unit.Statuses.Add(new ActiveStatusEffect { Type = status, RemainingSeconds = 30f });
            ctrl.BindUnit(unit);
            Assert.GreaterOrEqual(ctrl.ActiveVfxCount, 1, $"{status} deve gerar um rig persistente.");

            AssertXzOnHost(host, meshName, host.transform.position, "no spawn");

            Vector3 moved = host.transform.position + new Vector3(3.5f, 0f, -2.25f);
            host.transform.position = moved;
            AssertXzOnHost(host, meshName, moved, "depois de andar");

            if (destroyHost)
            {
                Object.DestroyImmediate(host);
                return null;
            }
            return host;
        }

        static void AssertXzOnHost(GameObject host, string meshName, Vector3 caster, string when)
        {
            var mf = FindNamed<MeshFilter>(host, meshName);
            Vector3 visual;
            if (mf != null && mf.sharedMesh != null)
                visual = mf.GetComponent<Renderer>() != null ? mf.GetComponent<Renderer>().bounds.center : mf.transform.position;
            else
            {
                // fallback: o root do rig (esfera ou só o transform)
                var named = FindChild(host.transform, meshName);
                visual = named != null ? named.position : host.transform.position;
            }
            float d = VfxMeshBasis.XzDistance(visual, caster);
            Assert.Less(d, CenterMaxXz, $"{meshName} {when}: centro XZ a {d:0.000} m do conjurador (limite {CenterMaxXz}).");
        }

        [Test]
        public void CasterAnchoredArtEffect_FollowsTransformAfterMove()
        {
            var spec = CharacterActionProfileCatalog.GetSkillChoreography("lum_prot");
            Assert.IsNotNull(spec);
            var follow = new GameObject("FollowHero");
            follow.transform.position = new Vector3(1f, 0f, 2f);
            var go = AetherMagicArtEffect3DController.SpawnNow(spec, follow.transform.position, follow.transform.position, follow.transform);
            try
            {
                Assert.IsNotNull(go);
                Assert.Less(VfxMeshBasis.XzDistance(go.transform.position, follow.transform.position), CenterMaxXz);
                var runner = go.GetComponent<MagicArtEffectRunner>();
                Assert.IsNotNull(runner);
                follow.transform.position = new Vector3(5f, 0f, 6f);
                runner.TickForTests(0.05f);
                // o root em si não anda (os filhos usam Followed); o teste cobre o delta nos meshes se existirem
                var renderers = go.GetComponentsInChildren<Renderer>();
                if (renderers != null && renderers.Length > 0)
                {
                    bool anyNear = false;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (VfxMeshBasis.XzDistance(renderers[i].bounds.center, follow.transform.position) < 2.5f)
                            anyNear = true;
                    }
                    Assert.IsTrue(anyNear, "Depois do follow, algum mesh da aura deve acompanhar o herói.");
                }
            }
            finally
            {
                if (go != null) Object.DestroyImmediate(go);
                Object.DestroyImmediate(follow);
            }
        }

        static T FindNamed<T>(GameObject host, string name) where T : Component
        {
            var all = host.GetComponentsInChildren<T>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i].name == name) return all[i];
            return null;
        }

        static Transform FindChild(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = FindChild(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
