using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite AAA de validação das 22 Classes Arcanas × Sexo (M/F), combos 3-tempos, magias 3-tempos,
    /// proteção contra cajado atravessado (22.png), clamp fisiológico cervical e integridade dos 14 Avatares.
    /// </summary>
    public class ArcanaClassAnimationsAndNeckClampTests
    {
        private const float Dt = 1f / 30f;

        private static readonly string[] All34BespokeClassAnimClips =
        {
            ArcanaClassAnimationProfileCatalog.StanceStaffArcaneM,
            ArcanaClassAnimationProfileCatalog.StanceStaffArcaneF,
            ArcanaClassAnimationProfileCatalog.StanceStaffAlchemistM,
            ArcanaClassAnimationProfileCatalog.StanceStaffAlchemistF,
            ArcanaClassAnimationProfileCatalog.StanceBladeGuardM,
            ArcanaClassAnimationProfileCatalog.StanceBladeGuardF,
            ArcanaClassAnimationProfileCatalog.StanceKatanaIaidoM,
            ArcanaClassAnimationProfileCatalog.StanceKatanaIaidoF,
            ArcanaClassAnimationProfileCatalog.StanceVoidGreatswordM,
            ArcanaClassAnimationProfileCatalog.StanceVoidGreatswordF,
            ArcanaClassAnimationProfileCatalog.StanceDualDaggersM,
            ArcanaClassAnimationProfileCatalog.StanceDualDaggersF,
            ArcanaClassAnimationProfileCatalog.StanceCyberMonkM,
            ArcanaClassAnimationProfileCatalog.StanceCyberMonkF,
            ArcanaClassAnimationProfileCatalog.StancePsionicLevitateM,
            ArcanaClassAnimationProfileCatalog.StancePsionicLevitateF,
            ArcanaClassAnimationProfileCatalog.StanceOrbitalSpearM,
            ArcanaClassAnimationProfileCatalog.StanceOrbitalSpearF,
            ArcanaClassAnimationProfileCatalog.StanceTacticalAimM,
            ArcanaClassAnimationProfileCatalog.StanceTacticalAimF,
            ArcanaClassAnimationProfileCatalog.ComboStaff1,
            ArcanaClassAnimationProfileCatalog.ComboStaff2,
            ArcanaClassAnimationProfileCatalog.ComboStaff3,
            ArcanaClassAnimationProfileCatalog.ComboKatana3,
            ArcanaClassAnimationProfileCatalog.ComboDagger3,
            ArcanaClassAnimationProfileCatalog.ComboPsionic3,
            ArcanaClassAnimationProfileCatalog.ComboOrbital3,
            ArcanaClassAnimationProfileCatalog.SpellAlchemyThrow,
            ArcanaClassAnimationProfileCatalog.SpellSolarSanctuary,
            ArcanaClassAnimationProfileCatalog.SpellPlasmaNova,
            ArcanaClassAnimationProfileCatalog.SpellChronoAstrolabe,
            ArcanaClassAnimationProfileCatalog.SpellPsionicDominion,
            ArcanaClassAnimationProfileCatalog.SpellCosmicSummon,
            ArcanaClassAnimationProfileCatalog.SpellNeonPhantomDance,
        };

        [Test]
        public void Catalog_CoversAll22ArcanaClasses_WithUniqueMaleAndFemalePersonalities()
        {
            var all = ArcanaClassAnimationProfileCatalog.AllProfiles;
            Assert.AreEqual(ArcanaClassAnimationProfileCatalog.ExpectedArcanaClassCount, all.Count,
                "Deve mapear exatamente as 22 Classes Arcanas oficiais.");

            var seenSignatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var profDef in ArcanaProfessionCatalog.AllProfiles)
            {
                var animProf = ArcanaClassAnimationProfileCatalog.GetProfile(profDef.ClassId);
                Assert.IsNotNull(animProf, "Classe Arcana ausente no catálogo de animações: " + profDef.ClassId);
                Assert.IsNotNull(animProf.Male, profDef.ClassId + " precisa de perfil Masculino.");
                Assert.IsNotNull(animProf.Female, profDef.ClassId + " precisa de perfil Feminino.");

                Assert.AreNotEqual(animProf.Male.CombatStanceClip, animProf.Female.CombatStanceClip,
                    profDef.ClassId + ": pose de combate Masculina e Feminina devem ter variante própria (_M vs _F).");

                Assert.IsTrue(seenSignatures.Add(animProf.Male.ComputeSignatureKey(animProf.ClassId)),
                    "Assinatura masculina duplicada: " + animProf.ClassId);
                Assert.IsTrue(seenSignatures.Add(animProf.Female.ComputeSignatureKey(animProf.ClassId)),
                    "Assinatura feminina duplicada: " + animProf.ClassId);
            }

            Assert.AreEqual(44, seenSignatures.Count, "Todas as 22 classes × 2 gêneros devem possuir 44 assinaturas únicas.");
        }

        [Test]
        public void Catalog_ZeroForbiddenClips_InCombatStancesCombosSpellsAndAttitudes()
        {
            foreach (var p in ArcanaClassAnimationProfileCatalog.AllProfiles)
            {
                foreach (var gs in new[] { p.Male, p.Female })
                {
                    Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(gs.ExplorationIdleClip), p.ClassId + " ExplorationIdle");
                    Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(gs.CombatStanceClip), p.ClassId + " CombatStance");
                    Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(gs.AttitudeAggressiveClip), p.ClassId + " Agg");
                    Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(gs.AttitudeDefensiveClip), p.ClassId + " Def");
                    Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(gs.AttitudeBalancedClip), p.ClassId + " Bal");
                    Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(gs.AttitudePassiveClip), p.ClassId + " Pas");
                }

                Assert.IsNotNull(p.ComboSteps, p.ClassId + " ComboSteps");
                Assert.AreEqual(3, p.ComboSteps.Length, p.ClassId + " precisa de combo completo de 3 golpes.");
                foreach (var step in p.ComboSteps)
                {
                    Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(step.ClipName),
                        $"{p.ClassId} combo {step.StepIndex} usa clip proibido: {step.ClipName}");
                    Assert.IsTrue(step.Timing.IsValidThreePhase,
                        $"{p.ClassId} combo {step.StepIndex} precisa de 3 fases válidas (Início/Meio/Fim).");
                    Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(step.ClipName),
                        $"{p.ClassId} combo {step.StepIndex} clip ausente em Resources: {step.ClipName}");
                }
            }

            foreach (var kv in ArcanaClassAnimationProfileCatalog.AllSpellSchools)
            {
                Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(kv.Value.ClipName),
                    "Escola de magia com clip proibido: " + kv.Key);
                Assert.IsTrue(kv.Value.Timing.IsValidThreePhase,
                    "Escola de magia precisa de 3 fases válidas (Antecipação/Canalização/Liberação): " + kv.Key);
                Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(kv.Value.ClipName),
                    "Clip de magia ausente em Resources: " + kv.Value.ClipName);
            }
        }

        [Test]
        public void Catalog_EveryActiveSkillAcrossAll22Classes_ResolvesCleanThreePhaseSpellClip()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            int checkedSkills = 0;
            foreach (var cls in AetherChroniclesCatalog.AllClasses)
            {
                if (!ArcanaClassAnimationProfileCatalog.IsKnownArcanaClass(cls.Id)) continue;
                foreach (var sk in cls.ActiveSkills)
                {
                    var spec = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(sk.Id, cls.Id);
                    Assert.IsNotNull(spec, $"{cls.Id}/{sk.Id} deve resolver especificação de magia.");
                    Assert.IsTrue(spec.Timing.IsValidThreePhase, $"{cls.Id}/{sk.Id} precisa de 3 fases reais.");
                    Assert.IsFalse(ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(spec.ClipName),
                        $"{cls.Id}/{sk.Id} não pode usar clip proibido ({spec.ClipName}).");
                    Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(spec.ClipName),
                        $"{cls.Id}/{sk.Id} clip inexistente: {spec.ClipName}");
                    checkedSkills++;
                }
            }
            Assert.GreaterOrEqual(checkedSkills, 130, "Deve cobrir todas as 130+ skills das 22 Classes Arcanas.");
        }

        [TestCaseSource(nameof(All34BespokeClassAnimClips))]
        public void BespokeClassAnimClip_ExistsAsHumanoid_BoundToMixamoTPoseAvatar(string clipName)
        {
            var clip = HeroAnimationController.LoadClipByResourceName(clipName);
            Assert.IsNotNull(clip, $"Resources/Animations/Hero/{clipName}.fbx ausente.");
            Assert.IsTrue(clip.humanMotion, clipName + " precisa ser Humanoid.");
            Assert.Greater(clip.length, 0.5f, clipName + " precisa ter duração real > 0.5s.");

            bool isStance = clipName.StartsWith("ClassAnim_Stance_", StringComparison.Ordinal);
            Assert.AreEqual(isStance, clip.isLooping, clipName + (isStance ? " deve estar em loop." : " não deve fazer loop."));

            const string mixamoPath = "Assets/Resources/Animations/Hero/Mixamo_TPose_Avatar.fbx";
            var mixamoAvatar = AssetDatabase.LoadAllAssetsAtPath(mixamoPath)
                ?.OfType<Avatar>()
                .FirstOrDefault(a => a != null && a.isHuman && a.isValid);
            Assert.IsNotNull(mixamoAvatar);

            string clipPath = $"Assets/Resources/Animations/Hero/{clipName}.fbx";
            var imp = AssetImporter.GetAtPath(clipPath) as ModelImporter;
            Assert.IsNotNull(imp, clipPath);
            Assert.AreEqual(ModelImporterAnimationType.Human, imp.animationType, clipName);
            Assert.AreEqual(ModelImporterAvatarSetup.CopyFromOther, imp.avatarSetup, clipName);
            Assert.AreSame(mixamoAvatar, imp.sourceAvatar, clipName + " deve usar Mixamo_TPose_Avatar.");
        }

        [Test]
        public void SwitchingArcanaClassAndGender_UpdatesCombatStanceComboAndSpell_AndFixesStaffGuard()
        {
            var malePrefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_M01");
            var femalePrefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_F01");
            Assert.IsNotNull(malePrefab);
            Assert.IsNotNull(femalePrefab);

            var goM = UnityEngine.Object.Instantiate(malePrefab);
            var goF = UnityEngine.Object.Instantiate(femalePrefab);
            try
            {
                var animM = goM.GetComponent<HeroAnimationController>() ?? goM.AddComponent<HeroAnimationController>();
                var animF = goF.GetComponent<HeroAnimationController>() ?? goF.AddComponent<HeroAnimationController>();
                animM.LoadAllClipsFromResources();
                animF.LoadAllClipsFromResources();

                // 1) Bio-Alquimista (M vs F): cajado vertical, NUNCA IdleSOLDADOPARADO!
                Assert.IsTrue(animM.ApplyArcanaClassPersonality("bio_alquimista", isFemale: false));
                Assert.IsTrue(animF.ApplyArcanaClassPersonality("bio_alquimista", isFemale: true));
                animM.SetCombatReadyIdle(true);
                animF.SetCombatReadyIdle(true);
                for (int i = 0; i < 20; i++)
                {
                    animM.EvaluateGraphStepForBatch(Dt);
                    animF.EvaluateGraphStepForBatch(Dt);
                }

                Assert.AreEqual(ArcanaClassAnimationProfileCatalog.StanceStaffAlchemistM, animM.ActiveClipResourceName);
                Assert.AreEqual(ArcanaClassAnimationProfileCatalog.StanceStaffAlchemistF, animF.ActiveClipResourceName);
                Assert.AreNotEqual("IdleSOLDADOPARADO", animM.ActiveClipResourceName);

                // 2) Troca dinâmica para Ronin de Cristal -> muda pose de combate + combo 3 golpes!
                Assert.IsTrue(animM.ApplyArcanaClassPersonality("ronin_cristal", isFemale: false));
                for (int i = 0; i < 20; i++) animM.EvaluateGraphStepForBatch(Dt);
                Assert.AreEqual(ArcanaClassAnimationProfileCatalog.StanceKatanaIaidoM, animM.ActiveClipResourceName);

                var seenComboClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int hit = 0; hit < 3; hit++)
                {
                    int stepNum = animM.TriggerWeaponComboAttack();
                    Assert.AreEqual(hit + 1, stepNum);
                    seenComboClips.Add(animM.CurrentClipName);
                }
                Assert.AreEqual(3, seenComboClips.Count, "Combo de 3 golpes do Ronin deve alternar 3 animações distintas.");

                // 3) Proteção contra clip proibido (blessing ajoelhado) ao conjurar magia de Luminar!
                Assert.IsTrue(animF.ApplyArcanaClassPersonality("luminar", isFemale: true));
                var spellInfo = animF.PlayTimedAction("blessing", HeroMotionState.MagicCast1, 0.45f, "lum_restore");
                Assert.IsTrue(spellInfo.Valid);
                Assert.AreNotEqual("blessing", spellInfo.ClipName, "Magia de Luminar nunca deve ajoelhar em blessing.");
                Assert.AreEqual(ArcanaClassAnimationProfileCatalog.SpellSolarSanctuary, spellInfo.ClipName);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goM);
                UnityEngine.Object.DestroyImmediate(goF);
            }
        }

        [Test]
        public void CervicalClampMath_EnforcesPhysiologicalLimits_AndRedistributesYawToSpine()
        {
            // Dentro dos limites naturais -> zero modificação
            var natural = CervicalClampMath.ComputeClampedCervicalAngles(12f, -8f, 4f, 18f, 6f, -5f);
            Assert.IsFalse(natural.WasClamped);
            Assert.AreEqual(12f, natural.NeckYawDeg, 1e-4f);
            Assert.AreEqual(18f, natural.HeadYawDeg, 1e-4f);
            Assert.AreEqual(0f, natural.TotalSpineAssistYawDeg, 1e-4f);

            // Giro extremo olhando para trás (+55° Neck + +65° Head = 120°!) -> clamp + redistribuição para coluna!
            var extremePos = CervicalClampMath.ComputeClampedCervicalAngles(55f, 45f, 35f, 65f, -50f, -40f);
            Assert.IsTrue(extremePos.WasClamped);
            Assert.LessOrEqual(Mathf.Abs(extremePos.NeckYawDeg), CervicalClampMath.MaxNeckYawDeg + 1e-3f);
            Assert.LessOrEqual(Mathf.Abs(extremePos.HeadYawDeg), CervicalClampMath.MaxHeadYawDeg + 1e-3f);
            Assert.LessOrEqual(Mathf.Abs(extremePos.TotalCervicalYawDeg), CervicalClampMath.MaxCombinedCervicalYawDeg + 1e-3f);
            Assert.LessOrEqual(Mathf.Abs(extremePos.NeckPitchDeg), CervicalClampMath.MaxNeckPitchDeg + 1e-3f);
            Assert.LessOrEqual(Mathf.Abs(extremePos.HeadPitchDeg), CervicalClampMath.MaxHeadPitchDeg + 1e-3f);
            Assert.LessOrEqual(Mathf.Abs(extremePos.NeckRollDeg), CervicalClampMath.MaxNeckRollDeg + 1e-3f);
            Assert.LessOrEqual(Mathf.Abs(extremePos.HeadRollDeg), CervicalClampMath.MaxHeadRollDeg + 1e-3f);
            Assert.Greater(extremePos.TotalSpineAssistYawDeg, 10f);
            Assert.LessOrEqual(extremePos.TotalSpineAssistYawDeg, CervicalClampMath.MaxSpineAssistYawDeg + 1e-3f);

            // Simetria negativa
            var extremeNeg = CervicalClampMath.ComputeClampedCervicalAngles(-55f, 0f, 0f, -65f, 0f, 0f);
            Assert.IsTrue(extremeNeg.WasClamped);
            Assert.Less(extremeNeg.TotalSpineAssistYawDeg, -10f);
            Assert.GreaterOrEqual(extremeNeg.TotalSpineAssistYawDeg, -CervicalClampMath.MaxSpineAssistYawDeg - 1e-3f);
        }

        [TestCase("Models/Characters/Avatars/Avatar_M04")]
        [TestCase("Models/Characters/Avatars/Avatar_F01")]
        public void RuntimeCervicalClamp_PreventsNeckOverRotation_OnRealAvatar(string modelPath)
        {
            var prefab = Resources.Load<GameObject>(modelPath);
            Assert.IsNotNull(prefab, modelPath);
            var go = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                anim.CaptureCervicalBindPose();
                var a = anim.UnityAnimator;
                Assert.IsNotNull(a);
                Assert.IsTrue(a.isHuman);

                var neck = a.GetBoneTransform(HumanBodyBones.Neck);
                var head = a.GetBoneTransform(HumanBodyBones.Head);
                Assert.IsNotNull(neck);
                Assert.IsNotNull(head);

                // Força giro extremo de 50° no pescoço + 55° na cabeça (105° total) em torno de root.up
                Vector3 up = a.transform.up;
                neck.rotation = Quaternion.AngleAxis(50f, up) * neck.rotation;
                head.rotation = Quaternion.AngleAxis(55f, up) * head.rotation;

                anim.ApplyPhysiologicalCervicalClamp();

                Assert.IsTrue(anim.LastFrameCervicalWasClamped, "Clamp cervical deve atuar em giro extremo de 105°.");
                Assert.LessOrEqual(Mathf.Abs(anim.LastClampedNeckYawDeg), CervicalClampMath.MaxNeckYawDeg + 0.1f);
                Assert.LessOrEqual(Mathf.Abs(anim.LastClampedHeadYawDeg), CervicalClampMath.MaxHeadYawDeg + 0.1f);
                Assert.Greater(Mathf.Abs(anim.LastSpineAssistYawDeg), 8f, "Excesso de giro deve ser distribuído na coluna.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void All14AvatarModels_PreserveHumanoidRigHeadHideUV2VertexColorsAndShapeKeys()
        {
            string[] ids =
            {
                "M01", "M02", "M03", "M04", "M05", "M06", "M07",
                "F01", "F02", "F03", "F04", "F05", "F06", "F07"
            };
            foreach (var id in ids)
            {
                string path = "Models/Characters/Avatars/Avatar_" + id;
                var prefab = Resources.Load<GameObject>(path);
                Assert.IsNotNull(prefab, path);
                var go = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    var a = go.GetComponentInChildren<Animator>();
                    Assert.IsNotNull(a, path + " sem Animator");
                    Assert.IsTrue(a.avatar != null && a.avatar.isHuman && a.avatar.isValid, path + " precisa de Avatar Humanoid válido.");
                    Assert.IsNotNull(a.GetBoneTransform(HumanBodyBones.Neck), path + " sem Neck mapeado.");
                    Assert.IsNotNull(a.GetBoneTransform(HumanBodyBones.Head), path + " sem Head mapeado.");

                    var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
                    Assert.IsNotNull(smr, path + " sem SkinnedMeshRenderer.");
                    var mesh = smr.sharedMesh;
                    Assert.IsNotNull(mesh, path + " sem sharedMesh.");
                    Assert.Greater(mesh.vertexCount, 10000, path + " malha íntegra.");
                    Assert.Greater(mesh.uv2.Length, 0, path + " precisa preservar UV2 HeadHide.");
                    Assert.Greater(mesh.colors.Length, 0, path + " precisa preservar vertex colors Col.");
                    Assert.GreaterOrEqual(mesh.blendShapeCount, 7, path + " precisa preservar todos os 7 Shrink_* shape keys.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }
    }
}
