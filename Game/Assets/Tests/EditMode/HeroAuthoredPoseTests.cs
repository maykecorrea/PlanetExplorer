using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Protagonista (Príncipe de ANU): dedos Humanoid mapeados nos dois modelos-base e idle épico posado à mão no Blender
    /// (Hero_HeroicIdle_Sword): coluna ereta, peito aberto, ombros nivelados, cabeça sobre o tronco, pés no chão, espada na palma,
    /// camada procedural desligada enquanto o clip autorado toca, e fallback para o idle de antes se o FBX sumir.
    /// </summary>
    public class HeroAuthoredPoseTests
    {
        const string ClipName = CharacterIdlePersonalityCatalog.HeroicIdleSword;

        private static GameObject SpawnHero(out HeroAnimationController anim, out CharacterIdlePersonalityDriver driver, bool fullLayer = true)
        {
            var prof = CharacterActionProfileCatalog.GetProfile("hero_prince_anu");
            var prefab = Resources.Load<GameObject>(prof.ModelResourcePath);
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            go.transform.position = new Vector3(3f, 0f, -2f);
            go.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            var wc = go.GetComponent<CharacterWeaponAttachmentController>() ?? go.AddComponent<CharacterWeaponAttachmentController>();
            wc.ApplyLoadoutForProfile("hero_prince_anu");
            anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            anim.ApplyProfile("hero_prince_anu", combatStance: false);
            anim.BypassStanceYawCorrection = true;
            Assert.IsTrue(anim.PlayPersonalityIdle("hero_prince_anu", 0.25f, fullLayer));
            driver = anim.IdlePersonalityDriver;
            Assert.IsNotNull(driver);
            for (int i = 0; i < 20; i++) anim.EvaluateGraphStepForBatch(1f / 30f);
            return go;
        }

        [TestCase("Models/Characters/Hero_Male_Base")]
        [TestCase("Models/Characters/Hero_Female_Base")]
        public void HeroBaseModels_HaveAll30FingerBonesMappedInHumanoidAvatar(string path)
        {
            var go = Object.Instantiate(Resources.Load<GameObject>(path));
            try
            {
                var animator = go.GetComponentInChildren<Animator>();
                Assert.IsTrue(animator.avatar != null && animator.avatar.isHuman, path + " precisa de Avatar Humanoid");
                int n = 0;
                for (int b = (int)HumanBodyBones.LeftThumbProximal; b <= (int)HumanBodyBones.RightLittleDistal; b++)
                {
                    Assert.IsNotNull(animator.GetBoneTransform((HumanBodyBones)b), $"{path}: dedo {(HumanBodyBones)b} sem osso mapeado");
                    n++;
                }
                Assert.AreEqual(30, n);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AuthoredClip_IsHumanLoopWithFingerCurves()
        {
            var clip = HeroAnimationController.LoadClipByResourceName(ClipName);
            Assert.IsNotNull(clip, "Hero_HeroicIdle_Sword.fbx em Resources/Animations/Hero");
            Assert.IsTrue(clip.humanMotion, "clip Humanoid");
            Assert.IsTrue(clip.isLooping, "loop");
            Assert.AreEqual(6.77f, clip.length, 0.3f, "204 quadros a 30 fps");
            var names = AnimationUtility.GetCurveBindings(clip).Select(b => b.propertyName).ToList();
            foreach (var f in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
            {
                Assert.IsTrue(names.Any(n => n.Contains("Right") && n.Contains(f) && n.Contains("Stretched")), "dedo direito animado: " + f);
                Assert.IsTrue(names.Any(n => n.Contains("Left") && n.Contains(f) && n.Contains("Stretched")), "dedo esquerdo animado: " + f);
            }
        }

        [Test]
        public void PrinceIdle_IsAuthored_WithProceduralFallback_AndGameplayIdleClip()
        {
            var p = CharacterIdlePersonalityCatalog.Get("hero_prince_anu");
            Assert.IsTrue(p.AuthoredPose);
            Assert.AreEqual(ClipName, p.ClipName);
            Assert.IsNotNull(p.Fallback);
            Assert.IsFalse(p.Fallback.AuthoredPose);
            Assert.IsNull(p.Fallback.Fallback);
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(p.Fallback.ClipName), "o idle de antes continua existindo");
            Assert.AreEqual(IdleWeaponCarry.BladeLowReady, p.Fallback.BladeCarry);
            var prof = CharacterActionProfileCatalog.GetProfile("hero_prince_anu");
            Assert.AreEqual(ClipName, prof.IdleClip);
            Assert.AreEqual(ClipName, prof.AfkClip);
            Assert.IsFalse(string.IsNullOrEmpty(prof.IdleClipFallback));
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(prof.IdleClipFallback));
        }

        [Test]
        public void AuthoredIdle_SkipsProceduralLayer_AndKeepsPoseOfTheClip()
        {
            var go = SpawnHero(out var anim, out var driver);
            try
            {
                Assert.IsTrue(driver.Personality.AuthoredPose);
                Assert.AreEqual(ClipName, anim.ActiveClipResourceName);
                var animator = anim.UnityAnimator;
                var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightIndexProximal };
                var before = bones.Select(b => animator.GetBoneTransform(b).localRotation).ToArray();
                driver.ApplyNow(1.7f); // 1,7 s de respiração/olhar procedurais: com pose autorada nada se mexe
                for (int i = 0; i < bones.Length; i++)
                    Assert.Less(Quaternion.Angle(before[i], animator.GetBoneTransform(bones[i]).localRotation), 0.01f, bones[i] + " não pode ser tocado pela camada procedural");
                Assert.IsTrue(driver.Weight > 0.99f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AuthoredIdle_Pose_IsProudAndUpright()
        {
            var go = SpawnHero(out var anim, out var driver);
            try
            {
                var a = anim.UnityAnimator;
                Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
                Vector3 L(Vector3 w) => go.transform.InverseTransformPoint(w);
                Vector3 D(Vector3 w) => go.transform.InverseTransformDirection(w);
                for (int step = 0; step < 4; step++) // 4 pontos do loop (respiração incluída)
                {
                    for (int i = 0; i < 60; i++) anim.EvaluateGraphStepForBatch(1f / 30f);
                    Vector3 hips = L(B(HumanBodyBones.Hips).position), head = L(B(HumanBodyBones.Head).position), neck = L(B(HumanBodyBones.Neck).position);
                    var upper = B(HumanBodyBones.UpperChest) != null ? B(HumanBodyBones.UpperChest) : B(HumanBodyBones.Chest);
                    Vector3 spine = L(upper.position) - hips;
                    float lean = Mathf.Atan2(spine.z, spine.y) * Mathf.Rad2Deg; // + = inclinado para frente
                    Assert.Less(Mathf.Abs(lean), 9f, "coluna ereta (arco heroico leve, nunca corcunda): " + lean);
                    Assert.Less(lean, 3f, "nunca inclinado para frente");
                    Assert.Less(head.z - hips.z, 0.04f, "cabeça sobre o tronco, não projetada para frente");
                    Assert.Greater(head.y - hips.y, 0.5f, "cabeça bem acima do quadril");
                    Assert.Less(Mathf.Abs(head.x), 0.04f, "cabeça no eixo");
                    Vector3 sh = L(B(HumanBodyBones.LeftUpperArm).position) - L(B(HumanBodyBones.RightUpperArm).position);
                    Assert.Less(Mathf.Abs(Mathf.Atan2(sh.y, Mathf.Abs(sh.x)) * Mathf.Rad2Deg), 3.5f, "linha dos ombros nivelada");
                    float lf = L(B(HumanBodyBones.LeftFoot).position).y, rf = L(B(HumanBodyBones.RightFoot).position).y;
                    Assert.Less(Mathf.Abs(lf - rf), 0.04f, "pés no mesmo nível (base firme)");
                    Assert.Greater(Mathf.Min(lf, rf), -0.03f, "pé não afunda");
                    Assert.Less(Mathf.Min(lf, rf), 0.14f, "pés no chão");
                    float stance = Mathf.Abs(L(B(HumanBodyBones.LeftFoot).position).x - L(B(HumanBodyBones.RightFoot).position).x);
                    Assert.Greater(stance, 0.25f, "base confiante (largura de ombros)");
                    // mãos: ossos sãos (mão perto do antebraço, dedos fechados na direita e na esquerda não em garra aberta)
                    var rh = B(HumanBodyBones.RightHand); var lh = B(HumanBodyBones.LeftHand);
                    Assert.Less(Vector3.Distance(rh.position, B(HumanBodyBones.RightLowerArm).position), 0.40f);
                    Assert.Less(Vector3.Distance(lh.position, B(HumanBodyBones.LeftLowerArm).position), 0.40f);
                    Assert.Greater(L(lh.position).y, 0.75f, "mão livre no alto do quadril (punho na cintura), não pendurada");
                    Assert.Less(L(lh.position).y, 1.25f);
                    // dedo indicador direito fechado em volta do cabo (flexão relevante, sem hiperextensão)
                    float curl = Vector3.Angle(B(HumanBodyBones.RightIndexProximal).up, B(HumanBodyBones.RightIndexDistal).up);
                    Assert.Greater(curl, 40f, "dedos da mão da espada fechados no cabo");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AuthoredIdle_SwordSitsOnPalm_AndLeavingIdleRestoresDefaultGrip()
        {
            var go = SpawnHero(out var anim, out var driver, fullLayer: true);
            try
            {
                var wc = go.GetComponent<CharacterWeaponAttachmentController>();
                var w = wc.RightHandWeapon.transform;
                var hand = anim.UnityAnimator.GetBoneTransform(HumanBodyBones.RightHand);
                Vector3 inHandAuthored = hand.InverseTransformPoint(w.position);
                // encaixe autorado: o pivô do cabo desloca ~5 cm no eixo da mão em relação ao encaixe padrão (-0,010; 0,068; 0,020)
                float scale = hand.lossyScale.y;
                var def = new Vector3(-0.010f, 0.068f, 0.020f);
                float shift = (inHandAuthored * scale - def).magnitude;
                Assert.Greater(shift, 0.03f, "grip autorado ativo");
                Assert.Less(shift, 0.08f);
                Assert.Less(Vector3.Distance(w.position, hand.position), 0.18f, "espada na palma, não flutuando");
                anim.TriggerActionAnimation(HeroMotionState.MagicCast1, 0.6f);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Vector3 inHandCombat = hand.InverseTransformPoint(w.position);
                Assert.Greater((inHandCombat - inHandAuthored).magnitude * scale, 0.03f, "fora do idle a arma volta ao encaixe de combate");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AuthoredIdle_BladePointsLowForward_ClearOfTheLegs()
        {
            var go = SpawnHero(out var anim, out var driver);
            try
            {
                var w = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon.transform;
                float maxY = float.NegativeInfinity; Vector3 tip = w.position;
                foreach (var mf in w.GetComponentsInChildren<MeshFilter>(true))
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var wp = mf.transform.TransformPoint(v); float y = w.InverseTransformPoint(wp).y;
                        if (y > maxY) { maxY = y; tip = wp; }
                    }
                Vector3 grip = go.transform.InverseTransformPoint(w.position), t = go.transform.InverseTransformPoint(tip);
                Assert.Greater(t.z - grip.z, 0.6f, "ponta bem à frente");
                Assert.Less(t.y, grip.y - 0.35f, "ponta abaixo da mão (lâmina baixa)");
                Assert.Greater(t.y, 0.05f, "ponta não atravessa o chão");
                Assert.Greater(t.x, grip.x - 0.03f, "lâmina não cruza para dentro, em direção à perna");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AuthoredIdle_HandIK_MatchesBlenderPose_TipNearTarget()
        {
            var go = SpawnHero(out var anim, out var driver);
            try
            {
                var p = driver.Personality; Assert.IsTrue(p.AuthoredHandIK);
                var a = anim.UnityAnimator; var root = go.transform;
                var rh = a.GetBoneTransform(HumanBodyBones.RightHand); var lh = a.GetBoneTransform(HumanBodyBones.LeftHand);
                Assert.Less(Vector3.Distance(root.InverseTransformPoint(rh.position), p.AuthoredRHandPos), 0.01f, "mão direita no alvo do Blender (±1 cm)");
                Assert.Less(Vector3.Distance(root.InverseTransformPoint(lh.position), p.AuthoredLHandPos), 0.01f, "mão esquerda no quadril como no Blender");
                Assert.Less(Vector3.Angle(root.InverseTransformDirection(rh.up), p.AuthoredRHandUp), 3f);
                var w = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon.transform;
                Assert.Less(Vector3.Angle(root.InverseTransformDirection(w.up), p.AuthoredBladeDir), 8f, "lâmina na direção posada");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void MissingAuthoredClip_FallsBackToProceduralIdle()
        {
            var p = CharacterIdlePersonalityCatalog.Get("hero_prince_anu");
            var fb = p.Fallback;
            Assert.IsNotNull(fb);
            Assert.AreNotEqual(p.Signature, fb.Signature);
            Assert.IsFalse(fb.AuthoredPose);
            Assert.AreEqual(CharacterIdlePersonalityCatalog.UnarmedLook2, fb.ClipName);
        }

        [Test]
        public void LivingAuthoredMotion_ProducesVisibleBreathingSwayAndHeadLook()
        {
            var go = SpawnHero(out var anim, out var driver);
            bool prevFlag = CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests;
            try
            {
                CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = true;
                var a = anim.UnityAnimator;
                var chest = a.GetBoneTransform(HumanBodyBones.Chest);
                var head = a.GetBoneTransform(HumanBodyBones.Head);
                var rh = a.GetBoneTransform(HumanBodyBones.RightHand);

                anim.EvaluateGraphStepForBatch(1f / 30f);
                driver.ApplyNow(0.25f);
                Quaternion headA = head.rotation;
                Quaternion chestA = chest.rotation;
                Vector3 handA = rh.position;

                float maxHeadDelta = 0f, maxChestDelta = 0f, maxHandDelta = 0f;
                for (int i = 0; i < 16; i++)
                {
                    anim.EvaluateGraphStepForBatch(0.25f);
                    driver.ApplyNow(0.25f);
                    maxHeadDelta = Mathf.Max(maxHeadDelta, Quaternion.Angle(headA, head.rotation));
                    maxChestDelta = Mathf.Max(maxChestDelta, Quaternion.Angle(chestA, chest.rotation));
                    maxHandDelta = Mathf.Max(maxHandDelta, Vector3.Distance(handA, rh.position));
                }

                Assert.Greater(maxHeadDelta, 4.0f, "Cabeça deve olhar ao redor de forma claramente visível no idle vivo.");
                Assert.Greater(maxChestDelta, 1.5f, "Peito/coluna deve respirar e balançar suavemente no idle vivo.");
                Assert.Greater(maxHandDelta, 0.008f, "Mão/arma deve acompanhar a respiração em vez de ficar congelada no ar.");
            }
            finally
            {
                CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = prevFlag;
                Object.DestroyImmediate(go);
            }
        }
    }
}
