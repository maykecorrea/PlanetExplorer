using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Idles autorados no Blender por personagem (pipeline docs/hero_pose_pipeline): cada perfil da lista toca o SEU clip Humanoid em loop,
    /// com a personalidade procedural de antes como fallback, e o IK de mão leva mão/arma aos alvos medidos no Blender.
    /// Acrescente o id aqui a cada lote.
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
            Assert.IsTrue(p.AuthoredPose, id + " autorado");
            var clip = HeroAnimationController.LoadClipByResourceName(p.ClipName);
            Assert.IsNotNull(clip, p.ClipName + ".fbx em Resources/Animations/Hero");
            Assert.IsTrue(clip.humanMotion); Assert.IsTrue(clip.isLooping);
            Assert.IsNotNull(p.Fallback); Assert.IsFalse(p.Fallback.AuthoredPose);
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(p.Fallback.ClipName), "fallback procedural existe");
            var prof = CharacterActionProfileCatalog.GetProfile(id);
            Assert.AreEqual(p.ClipName, prof.IdleClip, "idle de gameplay = clip autorado");
            Assert.IsFalse(string.IsNullOrEmpty(prof.IdleClipFallback));
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(prof.IdleClipFallback));
        }

        [Test]
        public void EveryAuthoredCharacter_HasItsOwnClip()
        {
            var clips = AuthoredIds.Select(i => CharacterIdlePersonalityCatalog.Get(i).ClipName).ToList();
            Assert.AreEqual(clips.Count, clips.Distinct().Count(), "proibido o mesmo idle para dois personagens: " + string.Join(",", clips));
        }

        [TestCaseSource(nameof(AuthoredIds))]
        public void AuthoredIdle_HandIK_MatchesBlender(string id)
        {
            var go = Spawn(id, out var anim, out var driver);
            try
            {
                var p = driver.Personality; Assert.IsTrue(p.AuthoredPose); Assert.IsTrue(p.AuthoredHandIK);
                Assert.AreEqual(p.ClipName, anim.ActiveClipResourceName);
                var a = anim.UnityAnimator; var root = go.transform;
                var rh = a.GetBoneTransform(HumanBodyBones.RightHand); var lh = a.GetBoneTransform(HumanBodyBones.LeftHand);
                Assert.Less(Vector3.Distance(root.InverseTransformPoint(rh.position), p.AuthoredRHandPos), 0.015f, id + ": mão direita no alvo do Blender");
                Assert.Less(Vector3.Distance(root.InverseTransformPoint(lh.position), p.AuthoredLHandPos), 0.015f, id + ": mão esquerda no alvo do Blender");
                Assert.Less(Vector3.Angle(root.InverseTransformDirection(rh.up), p.AuthoredRHandUp), 4f, id + ": orientação da mão");
                var w = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon;
                if (w != null && p.AuthoredBladeDir != Vector3.zero)
                    Assert.Less(Vector3.Angle(root.InverseTransformDirection(w.transform.up), p.AuthoredBladeDir), 8f, id + ": arma na direção posada");
                // pés no chão (nada afundado/flutuando)
                float lf = root.InverseTransformPoint(a.GetBoneTransform(HumanBodyBones.LeftFoot).position).y;
                float rf = root.InverseTransformPoint(a.GetBoneTransform(HumanBodyBones.RightFoot).position).y;
                Assert.Less(Mathf.Abs(lf - rf), 0.06f, id + ": pés nivelados");
                Assert.Greater(Mathf.Min(lf, rf), 0.03f, id + ": tornozelo acima do chão (pé não afunda; retarget com o avatar do próprio modelo)");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
