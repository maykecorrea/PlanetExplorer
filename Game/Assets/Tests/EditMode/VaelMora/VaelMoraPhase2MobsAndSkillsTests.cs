using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode.VaelMora
{
    /// <summary>
    /// Valida o pacote AAA dos monstros da Fase 2 (Vael-Mora):
    /// - 8 habilidades telegráficas (2 por espécie) + ícones 256x256 + moldura ui_vm_cast_frame + 6 decals VFX 512x512;
    /// - Biomecânica dedicada por espécie no VaelMoraMobRig (PredatorGallop, MortarCrawler, ColossusBiped, KnuckleGuardian, ArachnidHexapod);
    /// - Materiais PBR anti-plástico (AO no _OcclusionMap, _Smoothness <= 0.55, emissão seletiva nos cristais).
    /// </summary>
    public sealed class VaelMoraPhase2MobsAndSkillsTests
    {
        private static GameObject CreateSyntheticQuadruped(string name, bool withMidLegs)
        {
            var go = new GameObject(name);
            var arm = new GameObject(name + "_rig").transform; arm.SetParent(go.transform, false);
            Transform B(string bn, Transform parent, Vector3 p)
            {
                var t = new GameObject(bn).transform;
                t.SetParent(parent, false);
                t.position = p;
                return t;
            }
            var root = B("root", arm, Vector3.zero);
            var hips = B("hips", root, new Vector3(0f, 0.78f, -0.35f));
            var spine = B("spine", hips, new Vector3(0f, 0.82f, 0f));
            var chest = B("chest", spine, new Vector3(0f, 0.88f, 0.35f));
            var neck = B("neck", chest, new Vector3(0f, 0.84f, 0.56f));
            B("head", neck, new Vector3(0f, 0.80f, 0.85f));
            var t1 = B("tail1", hips, new Vector3(0f, 0.74f, -0.60f));
            B("tail2", t1, new Vector3(0f, 0.66f, -1.05f));

            var flU = B("frontleg_up.L", chest, new Vector3(-0.22f, 0.72f, 0.38f)); B("frontleg_lo.L", flU, new Vector3(-0.22f, 0.38f, 0.42f));
            var frU = B("frontleg_up.R", chest, new Vector3(0.22f, 0.72f, 0.38f));  B("frontleg_lo.R", frU, new Vector3(0.22f, 0.38f, 0.42f));
            var blU = B("backleg_up.L", hips, new Vector3(-0.20f, 0.72f, -0.36f));  B("backleg_lo.L", blU, new Vector3(-0.20f, 0.38f, -0.36f));
            var brU = B("backleg_up.R", hips, new Vector3(0.20f, 0.72f, -0.36f));   B("backleg_lo.R", brU, new Vector3(0.20f, 0.38f, -0.36f));
            if (withMidLegs)
            {
                var mlU = B("midleg_up.L", spine, new Vector3(-0.26f, 0.72f, 0f)); B("midleg_lo.L", mlU, new Vector3(-0.46f, 0.32f, 0f));
                var mrU = B("midleg_up.R", spine, new Vector3(0.26f, 0.72f, 0f));  B("midleg_lo.R", mrU, new Vector3(0.46f, 0.32f, 0f));
            }
            return go;
        }

        [Test]
        public void All8Phase2SurfaceSkills_HaveValidDefs_Icons_CastFrame_AndVfxDecalsInResources()
        {
            Assert.AreEqual(8, VaelMoraMobCombatRules.SurfaceSkills.Length, "Devem existir exatamente 8 habilidades AAA de superfície na Fase 2");

            var species = new[]
            {
                VaelMoraMobKind.SlimeRapido,
                VaelMoraMobKind.SlimeAtirador,
                VaelMoraMobKind.SlimeBruto,
                VaelMoraMobKind.GuardiaoCristalBosque
            };
            foreach (var sp in species)
            {
                var skills = VaelMoraMobCombatRules.GetSkillsForMob(sp);
                Assert.AreEqual(2, skills.Count, sp + " deve possuir 2 habilidades dedicadas");
            }

            Assert.IsNotNull(Resources.Load<Texture2D>(VaelMoraMobCombatRules.VaelMoraCastFrameResource),
                "Moldura AAA ui_vm_cast_frame ausente em Resources");

            foreach (var sk in VaelMoraMobCombatRules.SurfaceSkills)
            {
                Assert.IsFalse(string.IsNullOrEmpty(sk.NamePt), sk.Id + " NamePt");
                Assert.IsFalse(string.IsNullOrEmpty(sk.NameEn), sk.Id + " NameEn");
                Assert.Greater(sk.TelegraphSeconds, 0.2f, sk.Id + " TelegraphSeconds");
                Assert.Greater(sk.CooldownSeconds, 1.0f, sk.Id + " CooldownSeconds");
                Assert.Greater(sk.DamageMultiplier, 0.9f, sk.Id + " DamageMultiplier");
                Assert.AreNotEqual(StatusEffectType.None, sk.StatusEffect, sk.Id + " deve aplicar debuff real");
                Assert.IsNotNull(Resources.Load<Texture2D>(sk.IconResourcePath), "Ícone ausente: " + sk.IconResourcePath);
                Assert.IsNotNull(Resources.Load<Texture2D>(sk.VfxDecalResourcePath), "VFX decal ausente: " + sk.VfxDecalResourcePath);
            }
        }

        [Test]
        public void Rig_AutoDetectsGaitProfiles_SamplesCastAndParabolicLeap_AndProtectsAtiradorBase()
        {
            // 1. Slime Rápido -> PredatorGallop com salto parabólico real
            var goRap = CreateSyntheticQuadruped("vm_mob_slime_rapido", false);
            var goAti = CreateSyntheticQuadruped("vm_mob_slime_atirador", false);
            try
            {
                var rigRap = goRap.AddComponent<VaelMoraMobRig>();
                rigRap.Archetype = MobRigArchetype.Quadruped;
                rigRap.Height = 1.5f;
                rigRap.Stride = 1.0f;
                Assert.IsTrue(rigRap.Bind());
                Assert.AreEqual(VaelMoraMobGaitProfile.PredatorGallop, rigRap.GaitProfile);

                var rootRap = goRap.transform.Find("vm_mob_slime_rapido_rig/root");
                float restRootY = rootRap.position.y;
                rigRap.PlayCast(0.55f, Color.cyan, 0);
                rigRap.Sample(MobAnimState.Cast, 0.35f, 0f, 0.55f);
                Assert.AreEqual(MobAnimState.Cast, rigRap.State);

                rigRap.PlayLeap(0.44f, 1.65f);
                rigRap.Sample(MobAnimState.Leap, 0.22f, 0f, 0.44f);
                Assert.Greater(rootRap.position.y, restRootY + 1.0f, "Salto Predatório deve elevar o corpo no pico parabólico");

                // 2. Slime Atirador -> MortarCrawler (NUNCA gira backleg_up/lo para não rasgar a base única!)
                var rigAti = goAti.AddComponent<VaelMoraMobRig>();
                rigAti.Archetype = MobRigArchetype.Quadruped;
                rigAti.Height = 1.9f;
                rigAti.Stride = 0.9f;
                Assert.IsTrue(rigAti.Bind());
                Assert.AreEqual(VaelMoraMobGaitProfile.MortarCrawler, rigAti.GaitProfile);

                var backL = goAti.transform.Find("vm_mob_slime_atirador_rig/root/hips/backleg_up.L");
                Quaternion backRest = backL.localRotation;
                rigAti.Sample(MobAnimState.Walk, 0.25f, 3.0f);
                Assert.Less(Quaternion.Angle(backRest, backL.localRotation), 0.1f, "MortarCrawler não deve rotacionar backleg_up.L durante o rastejo");
            }
            finally
            {
                Object.DestroyImmediate(goRap);
                Object.DestroyImmediate(goAti);
            }
        }

        [Test]
        public void AntiPlasticPbrMaterials_HaveLowSmoothness_OcclusionMap_AndSelectiveCrystalEmission()
        {
            foreach (var id in new[] { "vm_mob_slime_rapido", "vm_mob_slime_atirador", "vm_mob_slime_bruto", "vm_mob_guardiao_cristal", "vm_mob_criatura_fossa" })
            {
                var prefab = Resources.Load<GameObject>("Models/VaelMora/Mobs/" + id);
                Assert.IsNotNull(prefab, id + " prefab");
                var smr = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault();
                Assert.IsNotNull(smr, id + " SkinnedMeshRenderer");
                var mat = smr.sharedMaterial;
                Assert.IsNotNull(mat, id + " sharedMaterial");
                Assert.LessOrEqual(mat.GetFloat("_Smoothness"), 0.55f, id + " _Smoothness não pode ficar plastificado (>0.55)");
                Assert.IsNotNull(mat.GetTexture("_OcclusionMap"), id + " deve ter _OcclusionMap conectado ao AO do mask");
                var baseMap = mat.GetTexture("_BaseMap");
                var emisMap = mat.GetTexture("_EmissionMap");
                Assert.AreNotSame(baseMap, emisMap, id + " não deve usar o albedo inteiro como _EmissionMap (causa efeito plástico)");
            }
        }

        [Test]
        public void CombatTargetHeaderHud_DisplaysVaelMoraSkillCastBarAndCustomFrame()
        {
            var canvasGo = new GameObject("VM_Test_SurfaceCastHud");
            canvasGo.AddComponent<Canvas>();
            var hud = canvasGo.AddComponent<CombatTargetHeaderHud>();
            try
            {
                hud.Initialize(canvasGo.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                var pounce = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.RapidoPredatorPounce);
                hud.RefreshForWorldTarget(
                    "slime_rapido_01", "Slime Rápido", 11, 240, 320, 5.4f, false,
                    "Herói", 12, 0.95f, null,
                    pounce.NamePt, 0.32f, pounce.TelegraphSeconds,
                    pounce.IconResourcePath,
                    new Color(pounce.AccentR, pounce.AccentG, pounce.AccentB, 0.96f));

                Assert.IsTrue(hud.IsVisible);
                Assert.IsTrue(hud.IsCastBarVisible);
                Assert.IsTrue(hud.IsCastIconVisible);
                StringAssert.Contains("Salto Predatório", hud.DisplayedCastLabel);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
