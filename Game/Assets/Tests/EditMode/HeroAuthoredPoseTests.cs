using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Protagonistas (Príncipe e Princesa de ANU): dedos Humanoid mapeados nos dois modelos-base e idles oficiais por gênero
    /// (<see cref="CharacterIdlePersonalityCatalog.IdleParadoMasculino"/> e <see cref="CharacterIdlePersonalityCatalog.IdleParadoFeminino"/>):
    /// clips Humanoid em loop com curvas de dedos, camada procedural desligada em PureClipIdle, pés no chão e fallback preservado.
    /// </summary>
    public class HeroAuthoredPoseTests
    {
        const string MaleClipName = CharacterIdlePersonalityCatalog.IdleParadoMasculino;
        const string FemaleClipName = CharacterIdlePersonalityCatalog.IdleParadoFeminino;

        private static GameObject SpawnHero(string profileId, out HeroAnimationController anim, out CharacterIdlePersonalityDriver driver, bool fullLayer = true)
        {
            var prof = CharacterActionProfileCatalog.GetProfile(profileId);
            var prefab = Resources.Load<GameObject>(prof.ModelResourcePath);
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            go.transform.position = new Vector3(3f, 0f, -2f);
            go.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            var wc = go.GetComponent<CharacterWeaponAttachmentController>() ?? go.AddComponent<CharacterWeaponAttachmentController>();
            wc.ApplyLoadoutForProfile(profileId);
            anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            anim.ApplyProfile(profileId, combatStance: false);
            anim.BypassStanceYawCorrection = true;
            Assert.IsTrue(anim.PlayPersonalityIdle(profileId, 0.25f, fullLayer));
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

        [TestCase(MaleClipName, 6.9f)]
        [TestCase(FemaleClipName, 16.6f)]
        public void OfficialGenderIdleClip_IsHumanLoopWithFingerCurves(string clipName, float expectedMinLengthSec)
        {
            var clip = HeroAnimationController.LoadClipByResourceName(clipName);
            Assert.IsNotNull(clip, clipName + ".fbx em Resources/Animations/Hero");
            Assert.IsTrue(clip.humanMotion, clipName + ": clip Humanoid");
            Assert.IsTrue(clip.isLooping, clipName + ": loop");
            Assert.Greater(clip.length, expectedMinLengthSec * 0.85f, clipName + ": duração compatível");
            var names = AnimationUtility.GetCurveBindings(clip).Select(b => b.propertyName).ToList();
            foreach (var f in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
            {
                Assert.IsTrue(names.Any(n => n.Contains("Right") && n.Contains(f) && n.Contains("Stretched")), clipName + " dedo direito animado: " + f);
                Assert.IsTrue(names.Any(n => n.Contains("Left") && n.Contains(f) && n.Contains("Stretched")), clipName + " dedo esquerdo animado: " + f);
            }
        }

        [TestCase("hero_prince_anu", CharacterIdlePersonalityCatalog.IdleAuthoredHeroPrinceAnu)]
        [TestCase("hero_princess_anu", "Idle_Authored_hero_princess_anu")]
        public void ProtagonistIdle_IsPureGenderClip_WithProceduralFallback_AndGameplayIdleClip(string profileId, string expectedClip)
        {
            var p = CharacterIdlePersonalityCatalog.Get(profileId);
            Assert.IsNotNull(p);
            Assert.IsTrue(p.PureClipIdle);
            Assert.IsFalse(p.AuthoredPose);
            Assert.AreEqual(expectedClip, p.ClipName);
            Assert.IsNotNull(p.Fallback);
            Assert.IsFalse(p.Fallback.AuthoredPose);
            Assert.IsFalse(p.Fallback.PureClipIdle);
            Assert.IsNull(p.Fallback.Fallback);
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(p.Fallback.ClipName), "fallback procedural existe");

            var prof = CharacterActionProfileCatalog.GetProfile(profileId);
            Assert.AreEqual(expectedClip, prof.IdleClip);
            Assert.AreEqual(expectedClip, prof.AfkClip);
            Assert.IsFalse(string.IsNullOrEmpty(prof.IdleClipFallback));
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(prof.IdleClipFallback));
        }

        [TestCase("hero_prince_anu", CharacterIdlePersonalityCatalog.IdleAuthoredHeroPrinceAnu)]
        [TestCase("hero_princess_anu", "Idle_Authored_hero_princess_anu")]
        public void PureGenderIdle_SkipsProceduralLayer_AndKeepsPoseOfTheClip(string profileId, string expectedClip)
        {
            var go = SpawnHero(profileId, out var anim, out var driver);
            try
            {
                Assert.IsTrue(driver.Personality.PureClipIdle);
                Assert.AreEqual(expectedClip, anim.ActiveClipResourceName);
                var animator = anim.UnityAnimator;
                var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightIndexProximal };
                var before = bones.Select(b => animator.GetBoneTransform(b).localRotation).ToArray();
                driver.ApplyNow(1.7f); // PureClipIdle nunca distorce ossos com camada procedural
                for (int i = 0; i < bones.Length; i++)
                    Assert.Less(Quaternion.Angle(before[i], animator.GetBoneTransform(bones[i]).localRotation), 0.01f, bones[i] + " não pode ser tocado pela camada procedural em PureClipIdle");
                Assert.IsTrue(driver.Weight > 0.99f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("hero_prince_anu")]
        [TestCase("hero_princess_anu")]
        public void OfficialGenderIdle_HasGroundedFeet_AndContinuousMotion(string profileId)
        {
            var go = SpawnHero(profileId, out var anim, out var driver);
            try
            {
                var a = anim.UnityAnimator;
                Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
                Vector3 L(Vector3 w) => go.transform.InverseTransformPoint(w);

                Quaternion headStart = Quaternion.Inverse(go.transform.rotation) * B(HumanBodyBones.Head).rotation;
                float maxHeadDelta = 0f;

                for (int step = 0; step < 6; step++)
                {
                    for (int i = 0; i < 30; i++) anim.EvaluateGraphStepForBatch(1f / 30f);
                    Quaternion headNow = Quaternion.Inverse(go.transform.rotation) * B(HumanBodyBones.Head).rotation;
                    maxHeadDelta = Mathf.Max(maxHeadDelta, Quaternion.Angle(headStart, headNow));

                    Vector3 hips = L(B(HumanBodyBones.Hips).position), head = L(B(HumanBodyBones.Head).position);
                    Assert.Greater(head.y - hips.y, 0.45f, "cabeça bem acima do quadril");
                    float lf = L(B(HumanBodyBones.LeftFoot).position).y, rf = L(B(HumanBodyBones.RightFoot).position).y;
                    Assert.Greater(Mathf.Min(lf, rf), -0.03f, "pé não afunda");
                    Assert.Less(Mathf.Min(lf, rf), 0.22f, "pés no chão");
                }

                Assert.Greater(maxHeadDelta, 2.0f, "Idle oficial deve apresentar movimento vivo contínuo ao longo do loop.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void MissingIdleClip_FallsBackToProceduralIdle()
        {
            var p = CharacterIdlePersonalityCatalog.Get("hero_prince_anu");
            var fb = p.Fallback;
            Assert.IsNotNull(fb);
            Assert.AreNotEqual(p.Signature, fb.Signature);
            Assert.IsFalse(fb.AuthoredPose);
            Assert.IsFalse(fb.PureClipIdle);
            Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(fb.ClipName));
        }

        [Test]
        public void OfficialGenderIdles_BindToPure65BoneMixamoTPoseAvatar_NotHeroTPoseAvatar()
        {
            const string mixamoPath = "Assets/Resources/Animations/Hero/Mixamo_TPose_Avatar.fbx";
            var mixamoAssets = AssetDatabase.LoadAllAssetsAtPath(mixamoPath);
            var mixamoAvatar = mixamoAssets?.OfType<Avatar>().FirstOrDefault(a => a != null && a.isHuman && a.isValid);
            Assert.IsNotNull(mixamoAvatar, "Mixamo_TPose_Avatar.fbx precisa gerar Avatar Humanoid válido.");

            var mixamoImp = AssetImporter.GetAtPath(mixamoPath) as ModelImporter;
            Assert.IsNotNull(mixamoImp);
            Assert.AreEqual(ModelImporterAnimationType.Human, mixamoImp.animationType);
            Assert.AreEqual(ModelImporterAvatarSetup.CreateFromThisModel, mixamoImp.avatarSetup);
            int mappedFingers = mixamoImp.humanDescription.human.Count(h =>
                h.humanName.Contains("Thumb") || h.humanName.Contains("Index") || h.humanName.Contains("Middle") || h.humanName.Contains("Ring") || h.humanName.Contains("Little"));
            Assert.AreEqual(30, mappedFingers, "Mixamo_TPose_Avatar precisa mapear todas as 30 falanges Mixamo.");

            foreach (var clipName in new[] { MaleClipName, FemaleClipName })
            {
                string clipPath = $"Assets/Resources/Animations/Hero/{clipName}.fbx";
                var imp = AssetImporter.GetAtPath(clipPath) as ModelImporter;
                Assert.IsNotNull(imp, clipPath + " precisa existir");
                Assert.AreEqual(ModelImporterAnimationType.Human, imp.animationType, clipName);
                Assert.AreEqual(ModelImporterAvatarSetup.CopyFromOther, imp.avatarSetup, clipName);
                Assert.AreSame(mixamoAvatar, imp.sourceAvatar, clipName + " deve copiar Mixamo_TPose_Avatar (0° T-Pose puro), nunca Hero_TPose_Avatar (-18° A-pose).");
            }
        }

        [TestCase("avatar_m01", "Models/Characters/Avatars/Avatar_M01", MaleClipName)]
        [TestCase("avatar_f01", "Models/Characters/Avatars/Avatar_F01", FemaleClipName)]
        public void UnarmedOfficialGenderIdle_PreservesNativeForearmsWristsAndFingers(string avatarId, string modelPath, string expectedClip)
        {
            var prefab = Resources.Load<GameObject>(modelPath);
            Assert.IsNotNull(prefab, modelPath);
            var go = Object.Instantiate(prefab);
            try
            {
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();
                anim.ApplyProfile("sucateiro", combatStance: false, preferredIdleClipOverride: expectedClip);
                Assert.IsTrue(anim.PlayPersonalityIdle(avatarId, 0.25f, fullLayer: true));
                anim.EvaluateGraphStepForBatch(1f / 30f);

                Assert.IsTrue(anim.IsPlayingOfficialGenderIdle(), avatarId + " deve reportar idle oficial por gênero");
                Assert.AreEqual(expectedClip, anim.ActiveClipResourceName);

                var a = anim.UnityAnimator;
                var handPose = new HumanoidAnatomicalHandAndArmPose(a, null);
                handPose.EnsureInitialized();

                var bones = new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };
                var before = bones.Select(b => a.GetBoneTransform(b)?.localRotation ?? Quaternion.identity).ToArray();
                handPose.ApplyLateUpdate(isFreeSwingAction: false, isDead: false, dt: 1f / 30f, preserveUnarmedHands: true);
                for (int i = 0; i < bones.Length; i++)
                {
                    var tr = a.GetBoneTransform(bones[i]);
                    if (tr == null) continue;
                    Assert.Less(Quaternion.Angle(before[i], tr.localRotation), 0.01f, $"{avatarId} {bones[i]} não deve ser torcido em idle desarmado puro");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("grao_arquiteto_lamina", "Models/Characters/Legendaries/Legendary_02_ValeriusKorr", "Idle_Authored_grao_arquiteto_lamina")]
        [TestCase("hero_prince_anu", "Models/Characters/Hero_Male_Base", CharacterIdlePersonalityCatalog.IdleAuthoredHeroPrinceAnu)]
        public void UnarmedPureAuthoredIdle_PreservesNativeForearmsWristsAndFingers(string profileId, string modelPath, string expectedClip)
        {
            var prefab = Resources.Load<GameObject>(modelPath);
            Assert.IsNotNull(prefab, modelPath);
            var go = Object.Instantiate(prefab);
            try
            {
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();
                anim.ApplyProfile(profileId, combatStance: false);
                Assert.IsTrue(anim.PlayPersonalityIdle(profileId, 0.25f, fullLayer: true));
                anim.EvaluateGraphStepForBatch(1f / 30f);

                Assert.IsTrue(anim.IsPlayingOfficialGenderIdle(),
                    $"{profileId} em PureClipIdle ({expectedClip}) deve preservar mãos/pulsos desarmados em LateUpdate");
                Assert.AreEqual(expectedClip, anim.ActiveClipResourceName);

                var a = anim.UnityAnimator;
                var handPose = new HumanoidAnatomicalHandAndArmPose(a, null);
                handPose.EnsureInitialized();

                var bones = new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };
                var before = bones.Select(b => a.GetBoneTransform(b)?.localRotation ?? Quaternion.identity).ToArray();
                handPose.ApplyLateUpdate(isFreeSwingAction: false, isDead: false, dt: 1f / 30f, preserveUnarmedHands: anim.IsPlayingOfficialGenderIdle());
                for (int i = 0; i < bones.Length; i++)
                {
                    var tr = a.GetBoneTransform(bones[i]);
                    if (tr == null) continue;
                    Assert.Less(Quaternion.Angle(before[i], tr.localRotation), 0.01f,
                        $"{profileId} {bones[i]} não deve ser torcido em idle autorado desarmado ({expectedClip})");
                }

                // Mesmo quando tocado diretamente via PlayMenuShowcaseIdle sem driver ativo (ex.: Formação de Grupo / Nave-Mãe)
                if (anim.IdlePersonalityDriver != null) anim.IdlePersonalityDriver.enabled = false;
                anim.PlayMenuShowcaseIdle(expectedClip, 0.25f);
                Assert.IsTrue(anim.IsPlayingOfficialGenderIdle(),
                    $"{profileId} tocando {expectedClip} via PlayMenuShowcaseIdle deve preservar mãos/pulsos desarmados");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PureClipIdleHandPreservationRule_PreservesUnarmedPureIdles_AndAllowsCombatAndArmedStates()
        {
            Assert.IsTrue(HeroAnimationController.IsAuthoredPureIdleClipName("Idle_Authored_grao_arquiteto_lamina"));
            Assert.IsFalse(HeroAnimationController.IsAuthoredPureIdleClipName("Pro_Rifle_Pack_rifle idle"));

            // Idle autorado de Valerius Korr fora de combate -> preserva mãos desarmadas
            Assert.IsTrue(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                isDead: false, isInCombatStance: false, combatReadyIdleActive: false, isCastAnimationActive: false,
                actionOverrideTimer: 0f, isTimedActionActive: false, currentState: HeroMotionState.IdleOrStop,
                activeClipName: "Idle_Authored_grao_arquiteto_lamina", hasActivePureClipIdleDriver: true,
                driverClipName: "Idle_Authored_grao_arquiteto_lamina"));

            // Idle oficial por gênero -> preserva mãos desarmadas mesmo sem driver
            Assert.IsTrue(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                isDead: false, isInCombatStance: false, combatReadyIdleActive: false, isCastAnimationActive: false,
                actionOverrideTimer: 0f, isTimedActionActive: false, currentState: HeroMotionState.IdleOrStop,
                activeClipName: MaleClipName, hasActivePureClipIdleDriver: false));

            // PureClipIdle via driver no próprio clip -> preserva
            Assert.IsTrue(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                isDead: false, isInCombatStance: false, combatReadyIdleActive: false, isCastAnimationActive: false,
                actionOverrideTimer: 0f, isTimedActionActive: false, currentState: HeroMotionState.IdleOrStop,
                activeClipName: "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1", hasActivePureClipIdleDriver: true,
                driverClipName: "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1"));

            // Se outro clip de arma estiver tocando apesar do driver PureClipIdle -> NÃO bloqueia ergonomia
            Assert.IsFalse(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                isDead: false, isInCombatStance: false, combatReadyIdleActive: false, isCastAnimationActive: false,
                actionOverrideTimer: 0f, isTimedActionActive: false, currentState: HeroMotionState.IdleOrStop,
                activeClipName: "Pro_Rifle_Pack_rifle idle", hasActivePureClipIdleDriver: true,
                driverClipName: "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1"));

            // Combate, guarda armada, conjuração, ação, locomoção ou morte -> sempre libera ergonomia de mão/punho
            Assert.IsFalse(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                false, true, false, false, 0f, false, HeroMotionState.IdleOrStop, "Idle_Authored_grao_arquiteto_lamina", true));
            Assert.IsFalse(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                false, false, true, false, 0f, false, HeroMotionState.IdleOrStop, "Idle_Authored_grao_arquiteto_lamina", true));
            Assert.IsFalse(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                false, false, false, true, 0f, false, HeroMotionState.IdleOrStop, "Idle_Authored_grao_arquiteto_lamina", true));
            Assert.IsFalse(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                false, false, false, false, 0.35f, false, HeroMotionState.IdleOrStop, "Idle_Authored_grao_arquiteto_lamina", true));
            Assert.IsFalse(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                false, false, false, false, 0f, true, HeroMotionState.IdleOrStop, "Idle_Authored_grao_arquiteto_lamina", true));
            Assert.IsFalse(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                false, false, false, false, 0f, false, HeroMotionState.RunForward, "Idle_Authored_grao_arquiteto_lamina", true));
            Assert.IsFalse(HeroAnimationController.ShouldPreserveUnarmedHandsForIdle(
                true, false, false, false, 0f, false, HeroMotionState.IdleOrStop, "Idle_Authored_grao_arquiteto_lamina", true));
        }
    }
}
