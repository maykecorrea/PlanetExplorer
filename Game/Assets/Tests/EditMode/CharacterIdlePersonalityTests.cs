using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Idle único por personagem: todo herói/classe/companheiro tem um idle próprio (clip existente + camada procedural),
    /// nenhum par compartilha o mesmo idle, e no palco a arma longa fica segura de verdade (haste em pé, base no chão, mão na haste).
    /// </summary>
    public class CharacterIdlePersonalityTests
    {
        [Test]
        public void EveryCatalogCharacter_HasPersonality_WithExistingLoopClip()
        {
            var missing = new System.Text.StringBuilder();
            foreach (var kv in CharacterActionProfileCatalog.AllProfiles)
            {
                var p = CharacterIdlePersonalityCatalog.Get(kv.Key);
                if (p == null) { missing.AppendLine(kv.Key + ": sem personalidade"); continue; }
                string expectedClip = CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(kv.Key);
                Assert.AreEqual(expectedClip, p.ClipName, kv.Key + " deve usar o idle parado oficial do seu gênero");
                Assert.IsTrue(p.PureClipIdle, kv.Key + " deve rodar em modo PureClipIdle");
                var clip = HeroAnimationController.LoadClipByResourceName(p.ClipName);
                if (clip == null) missing.AppendLine(kv.Key + ": clip ausente " + p.ClipName);
                else { Assert.IsTrue(clip.humanMotion, p.ClipName); Assert.IsTrue(clip.isLooping, p.ClipName); }
                Assert.Greater(p.Speed, 0.2f);
                Assert.Greater(p.BreathPeriod, 0.8f);
            }
            Assert.AreEqual("", missing.ToString());
            Assert.GreaterOrEqual(CharacterIdlePersonalityCatalog.All.Count, 48);
        }

        [Test]
        public void AllCharacters_UseUnifiedGenderIdle_WithDistinctPhaseSignatures()
        {
            var bySig = new Dictionary<string, string>();
            int maleCount = 0, femaleCount = 0;
            foreach (var kv in CharacterIdlePersonalityCatalog.All)
            {
                bool isFemale = CharacterIdlePersonalityCatalog.IsFemaleCharacterId(kv.Key);
                string expected = isFemale
                    ? CharacterIdlePersonalityCatalog.IdleParadoFeminino
                    : CharacterIdlePersonalityCatalog.IdleParadoMasculino;
                Assert.AreEqual(expected, kv.Value.ClipName, $"{kv.Key} deve usar {expected}");
                Assert.IsTrue(kv.Value.PureClipIdle, $"{kv.Key} deve usar PureClipIdle");
                string sig = kv.Value.Signature;
                Assert.IsFalse(bySig.ContainsKey(sig), $"{kv.Key} repete a fase/assinatura de {(bySig.TryGetValue(sig, out var o) ? o : "")}");
                bySig[sig] = kv.Key;
                if (isFemale) femaleCount++;
                else maleCount++;
            }
            Assert.GreaterOrEqual(maleCount, 28, "Todos os personagens masculinos (avatares, herói, lendários e classes) devem usar Idle_Parado_Masculino.");
            Assert.GreaterOrEqual(femaleCount, 20, "Todos os personagens femininos (avatares, heroína, lendárias e classes) devem usar Idle_Parado_Feminino.");
        }

        [Test]
        public void NoCharacter_HasHunchedSpineOrChinDown()
        {
            var bad = new System.Text.StringBuilder();
            foreach (var kv in CharacterIdlePersonalityCatalog.All)
            {
                foreach (var m in kv.Value.Posture)
                {
                    if ((m.Key == "Spine Front-Back" || m.Key == "Chest Front-Back" || m.Key == "Head Nod Down-Up" || m.Key == "Neck Nod Down-Up") && m.Value > 0.001f)
                        bad.AppendLine(kv.Key + ": " + m.Key + "=" + m.Value);
                }
                Assert.GreaterOrEqual(kv.Value.BreathPeriod, 3.5f, kv.Key + " respiração deve ser lenta/controlada");
            }
            Assert.AreEqual("", bad.ToString(), "postura limpa: nenhum herói curvado ou com queixo baixo");
        }

        [Test]
        public void Aliases_ResolveToSameCharacter_AndMuscleNamesExist()
        {
            Assert.AreSame(CharacterIdlePersonalityCatalog.Get("grao_arquiteto_lamina"), CharacterIdlePersonalityCatalog.Get("party_valerius"));
            Assert.AreSame(CharacterIdlePersonalityCatalog.Get("hero_prince_anu"), CharacterIdlePersonalityCatalog.Get("kael"));
            Assert.AreSame(CharacterIdlePersonalityCatalog.Get("hero_princess_anu"), CharacterIdlePersonalityCatalog.Get("aelira"));
            Assert.AreEqual(CharacterIdlePersonalityCatalog.Get("terraformador").ClipName, CharacterIdlePersonalityCatalog.GetIdleClip("terraformador"));
            Assert.IsNull(CharacterIdlePersonalityCatalog.Get("npc_desconhecido"));
            var names = new HashSet<string>(HumanTrait.MuscleName);
            foreach (var kv in CharacterIdlePersonalityCatalog.All)
            {
                foreach (var m in kv.Value.Posture)
                    Assert.IsTrue(names.Contains(m.Key), $"{kv.Key}: músculo inexistente '{m.Key}'");
                if (kv.Value.Fallback != null)
                    foreach (var m in kv.Value.Fallback.Posture)
                        Assert.IsTrue(names.Contains(m.Key), $"{kv.Key}.Fallback: músculo inexistente '{m.Key}'");
            }
        }

        [Test]
        public void WeaponFamilies_AreClassifiedFromModelPath()
        {
            Assert.AreEqual(IdleWeaponFamily.Pole, CharacterIdlePersonalityCatalog.ClassifyWeapon("Models/Weapons/wpn_t4_cajado_lendario"));
            Assert.AreEqual(IdleWeaponFamily.Pole, CharacterIdlePersonalityCatalog.ClassifyWeapon("Models/Weapons/wpn_ultra_foice_abissal"));
            Assert.AreEqual(IdleWeaponFamily.GreatBlade, CharacterIdlePersonalityCatalog.ClassifyWeapon("Models/Weapons/void_greatsword"));
            Assert.AreEqual(IdleWeaponFamily.Blade, CharacterIdlePersonalityCatalog.ClassifyWeapon("Models/Weapons/wpn_t4_espada_1m"));
            Assert.AreEqual(IdleWeaponFamily.Rifle, CharacterIdlePersonalityCatalog.ClassifyWeapon("Models/Weapons/wpn_t4_rifle_lendario"));
            Assert.AreEqual(IdleWeaponFamily.None, CharacterIdlePersonalityCatalog.ClassifyWeapon("Models/Weapons/wpn_t4_luva_lendaria"));
            Assert.AreEqual(IdleWeaponFamily.Pole, CharacterIdlePersonalityCatalog.ClassifyWeapon("Models/Weapons/wpn_novo_desconhecido", 1.7f));
        }

        private static GameObject SpawnWithLoadout(string profileId, out HeroAnimationController anim, out CharacterIdlePersonalityDriver driver)
        {
            var prof = CharacterActionProfileCatalog.GetProfile(profileId);
            var prefab = Resources.Load<GameObject>(prof.ModelResourcePath);
            Assert.IsNotNull(prefab, prof.ModelResourcePath);
            var go = Object.Instantiate(prefab);
            go.transform.position = new Vector3(3f, 0f, -2f);
            go.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            var wc = go.GetComponent<CharacterWeaponAttachmentController>() ?? go.AddComponent<CharacterWeaponAttachmentController>();
            wc.ApplyLoadoutForProfile(profileId);
            anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            anim.ApplyProfile(profileId, combatStance: false);
            anim.BypassStanceYawCorrection = true;
            Assert.IsTrue(anim.PlayPersonalityIdle(profileId, 0.25f, fullLayer: true));
            driver = anim.IdlePersonalityDriver;
            Assert.IsNotNull(driver);
            for (int i = 0; i < 20; i++) anim.EvaluateGraphStepForBatch(1f / 30f);
            return go;
        }

        [TestCase("corsario_estelar")]
        public void PoleCarry_ProceduralFallback_StaffStandsUp_BaseOnFloor_HandOnShaft(string profileId)
        {
            var go = SpawnWithLoadout(profileId, out var anim, out var driver);
            try
            {
                var fb = CharacterIdlePersonalityCatalog.Get(profileId).Fallback;
                Assert.IsNotNull(fb);
                driver.Configure(fb, fullLayer: true);
                for (int i = 0; i < 10; i++) anim.EvaluateGraphStepForBatch(1f / 30f);

                Assert.AreEqual(IdleWeaponFamily.Pole, driver.ActiveWeaponFamily);
                var weapon = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon.transform;
                var animator = anim.UnityAnimator;
                Vector3 axis = weapon.up * (CharacterIdlePersonalityCatalog.PoleHeadAtNegativeY(go.GetComponent<CharacterWeaponAttachmentController>().ActiveRightModelPath) ? -1f : 1f);
                Assert.Less(Vector3.Angle(axis, Vector3.up), 20f, "haste em pé (cabeça para cima), não pendurada");
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                Vector3 palm = hand.position + hand.rotation * new Vector3(-0.01f, 0.068f, 0.02f);
                Vector3 rel = palm - ShaftCenterNear(weapon, axis, palm);
                float dist = Vector3.ProjectOnPlane(rel, axis).magnitude;
                Assert.Less(dist, 0.07f, "a mão segura a haste");
                float footY = Mathf.Min(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, animator.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
                Assert.Less(footY - go.transform.position.y, 0.2f);
                Assert.Greater(footY - go.transform.position.y, -0.02f, "pé não afunda no chão");
            }
            finally { Object.DestroyImmediate(go); }
        }

        static Vector3 ShaftCenterNear(Transform weapon, Vector3 axis, Vector3 p)
        {
            Vector3 sum = Vector3.zero; int n = 0; float h = Vector3.Dot(p, axis);
            foreach (var mf in weapon.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; if (m == null) continue;
                foreach (var v in m.vertices)
                {
                    Vector3 w = mf.transform.TransformPoint(v);
                    if (Mathf.Abs(Vector3.Dot(w, axis) - h) < 0.02f) { sum += w; n++; }
                }
            }
            return n >= 6 ? sum / n : weapon.position;
        }

        [Test]
        public void LeavingIdle_DropsDriverWeight_AndRestoresProceduralFallbackWeaponCalibration()
        {
            var go = SpawnWithLoadout("paladina_solar", out var anim, out var driver);
            try
            {
                var wc = go.GetComponent<CharacterWeaponAttachmentController>();
                var w = wc.RightHandWeapon.transform;
                Quaternion pureIdleRot = w.localRotation;

                // Em PureClipIdle, o peso cai a 0 ao sair do idle e a arma já fica na calibração limpa de combate
                anim.TriggerActionAnimation(HeroMotionState.MagicCast1, 0.6f);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Assert.AreEqual(0f, driver.Weight, 1e-4f, "fora do idle a camada desliga");
                Assert.Less(Quaternion.Angle(pureIdleRot, w.localRotation), 0.1f, "PureClipIdle preserva calibração original da arma");

                // No fallback procedural, sair do idle também restaura a calibração de combate
                anim.PlayPersonalityIdle("paladina_solar", 0.1f, fullLayer: true);
                var palFb = CharacterIdlePersonalityCatalog.Get("paladina_solar").Fallback;
                driver.Configure(palFb, true);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Quaternion proceduralIdleRot = w.localRotation;
                anim.TriggerActionAnimation(HeroMotionState.MagicCast1, 0.6f);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Assert.AreEqual(0f, driver.Weight, 1e-4f);
                Assert.Greater(Quaternion.Angle(proceduralIdleRot, w.localRotation), 1f, "fallback procedural restaura arma ao sair do idle");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PrincessIdle_UsesOfficialFemaleStandingIdleClip_GroundedAndLively()
        {
            var p = CharacterIdlePersonalityCatalog.Get("hero_princess_anu");
            Assert.IsNotNull(p);
            Assert.IsTrue(p.PureClipIdle, "Princesa usa o idle parado oficial feminino (PureClipIdle)");
            Assert.IsFalse(p.AuthoredPose);
            Assert.IsFalse(p.AuthoredHandIK);
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoFeminino, p.ClipName);
            Assert.AreEqual(0f, p.LivingMotionScale, 1e-6f);
            Assert.AreEqual(0f, p.MaxArmOutDegrees);

            var prof = CharacterActionProfileCatalog.GetProfile("hero_princess_anu");
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoFeminino, prof.IdleClip);
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoFeminino, prof.AfkClip);

            var go = SpawnWithLoadout("hero_princess_anu", out var anim, out var driver);
            try
            {
                var a = anim.UnityAnimator;
                var root = go.transform;
                var head = a.GetBoneTransform(HumanBodyBones.Head);
                var lFoot = a.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rFoot = a.GetBoneTransform(HumanBodyBones.RightFoot);

                Quaternion headStart = Quaternion.Inverse(root.rotation) * head.rotation;
                float maxHeadDeltaDeg = 0f;
                for (int i = 0; i < 90; i++)
                {
                    anim.EvaluateGraphStepForBatch(1f / 30f);
                    driver.ApplyNow(1f / 30f);
                    Quaternion headNow = Quaternion.Inverse(root.rotation) * head.rotation;
                    maxHeadDeltaDeg = Mathf.Max(maxHeadDeltaDeg, Quaternion.Angle(headStart, headNow));
                }
                Assert.Greater(maxHeadDeltaDeg, 2.0f, "idle feminino oficial precisa ter movimento vivo contínuo");
                float footY = Mathf.Min(root.InverseTransformPoint(lFoot.position).y, root.InverseTransformPoint(rFoot.position).y);
                Assert.Greater(footY, -0.03f, "pé não afunda no chão");
                Assert.Less(footY, 0.22f, "pés no chão");
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static readonly string[] Target21UnarmedClassIds =
        {
            "sucateiro", "bio_alquimista", "luminar", "terraformador", "vanguarda", "emissario",
            "sintetizador", "lancador_orbital", "psionico", "cronomante_estelar", "ronin_cristal",
            "saqueador", "cavaleiro_vazio", "oraculo_quantico", "arcanista_plasma", "atirador_fotons",
            "tecela_neon", "espectro_fase", "invocador_cosmico", "holografico", "nucleo_primordial"
        };

        private static bool IsFiniteFloat(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFiniteVec3(Vector3 v) =>
            IsFiniteFloat(v.x) && IsFiniteFloat(v.y) && IsFiniteFloat(v.z);

        private static bool IsFiniteQuat(Quaternion q) =>
            IsFiniteFloat(q.x) && IsFiniteFloat(q.y) && IsFiniteFloat(q.z) && IsFiniteFloat(q.w);

        [Test]
        public void AllCatalogCharacters_HaveZeroLivingMotionScale_AndAreGroundedOnPrimaryAndFallback()
        {
            foreach (var kv in CharacterIdlePersonalityCatalog.All)
            {
                var p = kv.Value;
                Assert.IsTrue(p.PureClipIdle, kv.Key + ": deve usar PureClipIdle oficial por gênero");
                Assert.AreEqual(0f, p.LivingMotionScale, 1e-6f, kv.Key + ": LivingMotionScale primário deve ser 0");
                Assert.AreEqual(0f, p.LevitateMeters, 1e-6f, kv.Key + ": personagem deve ficar assentado no chão");
                Assert.IsNotNull(p.Fallback, kv.Key + ": Fallback obrigatório");
                Assert.IsFalse(p.Fallback.AuthoredPose, kv.Key + ": Fallback deve ser procedural");
                Assert.IsFalse(p.Fallback.PureClipIdle, kv.Key + ": Fallback não deve ser PureClipIdle");
                Assert.AreEqual(0f, p.Fallback.LivingMotionScale, 1e-6f, kv.Key + ": Fallback LivingMotionScale=0");
                Assert.AreEqual(0f, p.Fallback.LevitateMeters, 1e-6f, kv.Key + ": Fallback assentado no chão");
            }
        }

        [Test]
        public void Target21UnarmedClasses_HaveWeaponFreeGrip_AndValidFallbacks()
        {
            var badFallbackPosture = new System.Text.StringBuilder();
            foreach (var id in Target21UnarmedClassIds)
            {
                Assert.IsTrue(CharacterIdlePersonalityCatalog.All.TryGetValue(id, out var p), id + " ausente no catálogo");
                Assert.IsTrue(p.PureClipIdle, id + ": deve usar PureClipIdle");
                Assert.IsFalse(p.AuthoredHandIK, id + ": PureClipIdle não deve sobrescrever mãos via HandIK");
                Assert.AreEqual(Vector3.zero, p.AuthoredBladeDir, id + ": AuthoredBladeDir deve ser zero");
                Assert.AreEqual(Vector3.zero, p.AuthoredGripOffsetMeters, id + ": AuthoredGripOffsetMeters deve ser zero");
                Assert.AreEqual(0f, p.AuthoredGripTwistDegrees, 1e-5f, id + ": AuthoredGripTwistDegrees deve ser zero");
                Assert.Less(Quaternion.Angle(Quaternion.identity, p.AuthoredGripRotation), 1e-4f, id + ": AuthoredGripRotation deve ser identidade");

                var fb = p.Fallback;
                Assert.IsNotNull(fb, id + ": Fallback obrigatório");
                Assert.IsFalse(fb.AuthoredPose, id + ": Fallback deve ser procedural");
                Assert.GreaterOrEqual(fb.BreathPeriod, 3.5f, id + ": Fallback BreathPeriod >= 3.5s");
                Assert.That(fb.GlitchAmount, Is.InRange(0.0, 0.5), id + ": Fallback GlitchAmount em [0, 0.5]");
                foreach (var m in fb.Posture)
                {
                    if ((m.Key == "Spine Front-Back" || m.Key == "Chest Front-Back" || m.Key == "Head Nod Down-Up" || m.Key == "Neck Nod Down-Up") && m.Value > 0.001f)
                        badFallbackPosture.AppendLine(id + ".Fallback: " + m.Key + "=" + m.Value);
                }
            }
            Assert.AreEqual("", badFallbackPosture.ToString(), "Fallback de nenhuma classe alvo pode ter coluna curvada ou queixo baixo");
        }

        [Test]
        public void Catalog_LookupBoundaries_HandleNullEmptyUnknownCaseAndTrim()
        {
            Assert.IsNull(CharacterIdlePersonalityCatalog.ResolveId(null));
            Assert.IsNull(CharacterIdlePersonalityCatalog.ResolveId(""));
            Assert.IsNull(CharacterIdlePersonalityCatalog.Get(null));
            Assert.IsNull(CharacterIdlePersonalityCatalog.Get(""));
            Assert.IsNull(CharacterIdlePersonalityCatalog.Get("   "));
            Assert.IsNull(CharacterIdlePersonalityCatalog.Get("id_inexistente"));
            Assert.AreSame(CharacterIdlePersonalityCatalog.Get("sucateiro"), CharacterIdlePersonalityCatalog.Get("SUCATEIRO"));
            Assert.AreSame(CharacterIdlePersonalityCatalog.Get("hero_prince_anu"), CharacterIdlePersonalityCatalog.Get("  KAEL  "));
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoFeminino, CharacterIdlePersonalityCatalog.GetGenderIdleClipForId("F04"));
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoMasculino, CharacterIdlePersonalityCatalog.GetGenderIdleClipForId("M01"));
        }

        [Test]
        public void Driver_NonFiniteOrNegativeLivingMotionScale_AndDt_NeverPoisonRig()
        {
            var go = SpawnWithLoadout("hero_prince_anu", out var anim, out var driver);
            var p = driver.Personality;
            float origScale = p.LivingMotionScale;
            float origStart = p.StartNormalized;
            bool prevFlag = CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests;
            try
            {
                var a = anim.UnityAnimator;
                var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                var chest = a.GetBoneTransform(HumanBodyBones.Chest);
                var head = a.GetBoneTransform(HumanBodyBones.Head);

                float[] scales = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, -0.0f, 0f, 0.0001f, 2f, float.MaxValue };
                foreach (float s in scales)
                {
                    CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = false;
                    p.LivingMotionScale = 0f;
                    anim.EvaluateGraphStepForBatch(1f / 30f);
                    Vector3 hipsBefore = hips.position;
                    Quaternion chestBefore = chest.rotation;
                    Quaternion headBefore = head.rotation;

                    CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = true;
                    p.LivingMotionScale = s;
                    driver.ApplyNow(0.25f);

                    Assert.IsTrue(IsFiniteVec3(hips.position), "hips.position finito para scale=" + s);
                    Assert.IsTrue(IsFiniteQuat(hips.rotation), "hips.rotation finito para scale=" + s);
                    Assert.IsTrue(IsFiniteQuat(chest.rotation), "chest.rotation finito para scale=" + s);
                    Assert.IsTrue(IsFiniteQuat(head.rotation), "head.rotation finito para scale=" + s);
                    Assert.Less(Vector3.Distance(hipsBefore, hips.position), 1e-4f, "PureClipIdle sem deslocamento procedural para scale=" + s);
                    Assert.Less(Quaternion.Angle(chestBefore, chest.rotation), 1e-3f, "PureClipIdle sem rotação procedural no peito para scale=" + s);
                    Assert.Less(Quaternion.Angle(headBefore, head.rotation), 1e-3f, "PureClipIdle sem rotação procedural na cabeça para scale=" + s);
                }

                p.LivingMotionScale = origScale;
                CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = true;
                float[] badDts = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f };
                foreach (float badDt in badDts)
                {
                    driver.ApplyNow(badDt);
                    anim.EvaluateGraphStepForBatch(1f / 30f);
                    driver.ApplyNow(0.25f);
                    Assert.IsTrue(IsFiniteVec3(hips.position), "hips.position finito após dt=" + badDt);
                    Assert.IsTrue(IsFiniteQuat(head.rotation), "head.rotation finito após dt=" + badDt);
                    Assert.IsTrue(IsFiniteFloat(driver.Weight) && driver.Weight >= 0f && driver.Weight <= 1f, "Weight finito após dt=" + badDt);
                }

                float[] badStarts = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
                foreach (float bs in badStarts)
                {
                    p.StartNormalized = bs;
                    driver.Configure(p, true);
                    anim.EvaluateGraphStepForBatch(1f / 30f);
                    driver.ApplyNow(0.25f);
                    Assert.IsTrue(IsFiniteVec3(hips.position), "hips.position finito para StartNormalized=" + bs);
                    Assert.IsTrue(IsFiniteQuat(head.rotation), "head.rotation finito para StartNormalized=" + bs);
                }
            }
            finally
            {
                p.LivingMotionScale = origScale;
                p.StartNormalized = origStart;
                CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = prevFlag;
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Driver_ConfigureReuse_ResetsDiagnosticsWeaponAndWroteLast()
        {
            var go = SpawnWithLoadout("paladina_solar", out var anim, out var driver);
            try
            {
                var wc = go.GetComponent<CharacterWeaponAttachmentController>();
                var weapon = wc.RightHandWeapon.transform;
                Quaternion combatRot = weapon.localRotation;
                Vector3 combatPos = weapon.localPosition;

                var palFb = CharacterIdlePersonalityCatalog.Get("paladina_solar").Fallback;
                var vanFb = CharacterIdlePersonalityCatalog.Get("vanguarda").Fallback;
                driver.Configure(palFb, true);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Assert.AreEqual(IdleWeaponCarry.BladeSideRest, driver.ActiveCarry);
                Quaternion proceduralRot = weapon.localRotation;
                Assert.Greater(Quaternion.Angle(proceduralRot, combatRot), 1f, "fallback procedural aplica carry da arma");

                driver.Configure(null, true);
                Assert.AreEqual(0f, driver.Weight, 1e-5f, "Configure(null) zera Weight");
                Assert.AreEqual(IdleWeaponFamily.None, driver.ActiveWeaponFamily, "Configure(null) zera ActiveWeaponFamily");
                Assert.AreEqual(IdleWeaponCarry.None, driver.ActiveCarry, "Configure(null) zera ActiveCarry");
                Assert.Less(Quaternion.Angle(combatRot, weapon.localRotation), 0.1f, "Configure(null) restaura calibração de combate da arma");
                Assert.Less(Vector3.Distance(combatPos, weapon.localPosition), 0.001f, "posição original de combate preservada");

                driver.Configure(vanFb, true);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Assert.AreEqual(IdleWeaponCarry.BladeGuard, driver.ActiveCarry, "ActiveCarry deve atualizar ao trocar personalidade no mesmo driver");

                var suc = CharacterIdlePersonalityCatalog.Get("sucateiro");
                driver.Configure(suc, true);
                Assert.AreEqual(0f, driver.LastGroundShiftMeters, 1e-5f, "Configure deve zerar LastGroundShiftMeters");
                Assert.AreEqual(0f, driver.LastFacingCorrectionDeg, 1e-5f, "Configure deve zerar LastFacingCorrectionDeg");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void GenderIdleResolution_CoversAllNpcsAvatarsAndProfileSwitchWithoutStaleLeak()
        {
            // NPCs femininos e masculinos
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoFeminino, CharacterIdlePersonalityCatalog.GetGenderIdleClipForId("koor_scavenger"));
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoFeminino, CharacterIdlePersonalityCatalog.GetGenderIdleClipForId("npc_koor_scavenger_b"));
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoMasculino, CharacterIdlePersonalityCatalog.GetGenderIdleClipForId("npc_koor_dwarf_merchant"));
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoMasculino, CharacterIdlePersonalityCatalog.GetGenderIdleClipForId("npc_koor_miner_a"));
            Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoMasculino, CharacterIdlePersonalityCatalog.GetGenderIdleClipForId("valeriuskorr"));

            // Avatar feminino com classe masculina -> override aplica Idle_Parado_Feminino;
            // ao trocar de perfil para um personagem masculino sem override -> limpa override antigo (nunca vaza feminino!)
            var prefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            try
            {
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();

                anim.ApplyProfile("sucateiro", combatStance: false, preferredIdleClipOverride: CharacterIdlePersonalityCatalog.IdleParadoFeminino);
                Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoFeminino, HeroAnimationController.GetResourceNameOfClip(anim.GetLoadedClip(HeroMotionState.IdleOrStop)));

                anim.ApplyProfile("grao_arquiteto_lamina", combatStance: false);
                Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoMasculino, HeroAnimationController.GetResourceNameOfClip(anim.GetLoadedClip(HeroMotionState.IdleOrStop)));

                anim.ApplyProfile("paladina_solar", combatStance: false);
                Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoFeminino, HeroAnimationController.GetResourceNameOfClip(anim.GetLoadedClip(HeroMotionState.IdleOrStop)));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
