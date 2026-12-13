using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Validação em lote dos idles parados oficiais por gênero para TODOS os 34 heróis, lendários e classes:
    /// - Todos os personagens masculinos usam <see cref="CharacterIdlePersonalityCatalog.IdleParadoMasculino"/>;
    /// - Todos os personagens femininos usam <see cref="CharacterIdlePersonalityCatalog.IdleParadoFeminino"/>;
    /// - Ambos os clips são Humanoid em loop, reproduzidos puros (<see cref="IdlePersonality.PureClipIdle"/>) com pés assentados no chão.
    /// </summary>
    public class HeroAuthoredBatchTests
    {
        public static readonly string[] AuthoredIds = { "hero_prince_anu", "hero_princess_anu", "paladina_solar", "grao_arquiteto_lamina", "engenheiro_balistico", "inquisidor_psionico", "hibrida_draconica", "quebradora_sistemas", "mercenario_dimensional", "gemea_celeste", "gemeo_abissal", "corsario_estelar",
            "sucateiro", "bio_alquimista", "luminar", "terraformador", "vanguarda", "emissario",
            "sintetizador", "lancador_orbital", "cibermonge", "psionico", "cronomante_estelar", "ronin_cristal",
            "saqueador", "cavaleiro_vazio", "oraculo_quantico", "arcanista_plasma", "atirador_fotons", "tecela_neon",
            "espectro_fase", "invocador_cosmico", "holografico", "nucleo_primordial" };

        static GameObject Spawn(string id, out HeroAnimationController anim, out CharacterIdlePersonalityDriver driver)
        {
            var prof = CharacterActionProfileCatalog.GetProfile(id);
            var prefab = Resources.Load<GameObject>(prof.ModelResourcePath);
            Assert.IsNotNull(prefab, prof.ModelResourcePath);
            var go = Object.Instantiate(prefab);
            go.transform.position = new Vector3(3f, 0f, -2f);
            go.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            var wc = go.GetComponent<CharacterWeaponAttachmentController>() ?? go.AddComponent<CharacterWeaponAttachmentController>();
            wc.ApplyLoadoutForProfile(id);
            anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            anim.ApplyProfile(id, combatStance: false);
            anim.BypassStanceYawCorrection = true;
            Assert.IsTrue(anim.PlayPersonalityIdle(id, 0.25f, true));
            driver = anim.IdlePersonalityDriver;
            Assert.IsNotNull(driver);
            for (int i = 0; i < 20; i++) anim.EvaluateGraphStepForBatch(1f / 30f);
            return go;
        }

        [TestCaseSource(nameof(AuthoredIds))]
        public void AuthoredClip_IsHumanLoop_AndWiredWithFallback(string id)
        {
            var p = CharacterIdlePersonalityCatalog.Get(id);
            Assert.IsNotNull(p, id + " ausente no catálogo");
            Assert.IsTrue(p.PureClipIdle, id + " deve tocar o idle parado oficial puro por gênero");
            Assert.IsFalse(p.AuthoredPose, id + " não deve sobrescrever o clip oficial com pose autorada legada");

            string expectedClip = CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(id);
            Assert.AreEqual(expectedClip, p.ClipName, id + " deve usar o clip oficial do seu gênero");

            var clip = HeroAnimationController.LoadClipByResourceName(p.ClipName);
            Assert.IsNotNull(clip, p.ClipName + ".fbx em Resources/Animations/Hero");
            Assert.IsTrue(clip.humanMotion, p.ClipName + " precisa ser Humanoid");
            Assert.IsTrue(clip.isLooping, p.ClipName + " precisa estar em loop");

            Assert.IsNotNull(p.Fallback, id + " precisa de fallback procedural");
            Assert.IsFalse(p.Fallback.AuthoredPose);
            Assert.IsFalse(p.Fallback.PureClipIdle);
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(p.Fallback.ClipName), "fallback procedural existe");

            var prof = CharacterActionProfileCatalog.GetProfile(id);
            Assert.AreEqual(expectedClip, prof.IdleClip, "idle de gameplay = clip oficial por gênero");
            Assert.AreEqual(expectedClip, prof.AfkClip, "afk de gameplay = clip oficial por gênero");
            Assert.IsFalse(string.IsNullOrEmpty(prof.IdleClipFallback));
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(prof.IdleClipFallback));
        }

        [Test]
        public void EveryAuthoredCharacter_UsesOfficialGenderIdleClip()
        {
            int maleCount = 0;
            int femaleCount = 0;
            foreach (var id in AuthoredIds)
            {
                bool isFemale = CharacterIdlePersonalityCatalog.IsFemaleCharacterId(id);
                string expected = isFemale
                    ? CharacterIdlePersonalityCatalog.IdleParadoFeminino
                    : CharacterIdlePersonalityCatalog.IdleParadoMasculino;
                var p = CharacterIdlePersonalityCatalog.Get(id);
                Assert.AreEqual(expected, p.ClipName, id + " deve usar " + expected);
                if (isFemale) femaleCount++;
                else maleCount++;
            }
            Assert.Greater(maleCount, 0, "Deve haver personagens masculinos verificados.");
            Assert.Greater(femaleCount, 0, "Deve haver personagens femininos verificados.");
        }

        [TestCaseSource(nameof(AuthoredIds))]
        public void GenderIdle_PlaysCleanly_WithGroundedFeet(string id)
        {
            var go = Spawn(id, out var anim, out var driver);
            try
            {
                var p = driver.Personality;
                Assert.IsTrue(p.PureClipIdle);
                Assert.AreEqual(CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(id), anim.ActiveClipResourceName);
                var a = anim.UnityAnimator;
                var root = go.transform;
                float lf = root.InverseTransformPoint(a.GetBoneTransform(HumanBodyBones.LeftFoot).position).y;
                float rf = root.InverseTransformPoint(a.GetBoneTransform(HumanBodyBones.RightFoot).position).y;
                Assert.Less(Mathf.Abs(lf - rf), 0.12f, id + ": pés nivelados no chão");
                Assert.Greater(Mathf.Min(lf, rf), -0.02f, id + ": pé não afunda abaixo do chão");
                Assert.Less(Mathf.Min(lf, rf), 0.22f, id + ": pé não flutua acima do chão");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
