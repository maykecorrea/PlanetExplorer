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
                if (HeroAnimationController.LoadClipByResourceName(p.ClipName) == null) missing.AppendLine(kv.Key + ": clip ausente " + p.ClipName);
                Assert.Greater(p.Speed, 0.2f);
                Assert.Greater(p.BreathPeriod, 0.8f);
            }
            Assert.AreEqual("", missing.ToString());
            Assert.GreaterOrEqual(CharacterIdlePersonalityCatalog.All.Count, 34);
        }

        [Test]
        public void NoTwoCharacters_ShareTheSameIdle()
        {
            var bySig = new Dictionary<string, string>();
            var byClipSpeed = new Dictionary<string, string>();
            foreach (var kv in CharacterIdlePersonalityCatalog.All)
            {
                string sig = kv.Value.Signature;
                Assert.IsFalse(bySig.ContainsKey(sig), $"{kv.Key} repete o idle de {(bySig.TryGetValue(sig, out var o) ? o : "")}");
                bySig[sig] = kv.Key;
                string cs = kv.Value.ClipName + "@" + kv.Value.Speed.ToString("0.00");
                Assert.IsFalse(byClipSpeed.ContainsKey(cs), $"{kv.Key} e {(byClipSpeed.TryGetValue(cs, out var o2) ? o2 : "")} tocam o mesmo clip na mesma velocidade");
                byClipSpeed[cs] = kv.Key;
            }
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
            Assert.AreEqual("", bad.ToString(), "postura épica: nenhum herói curvado ou com queixo baixo");
        }

        [Test]
        public void Aliases_ResolveToSameCharacter_AndMuscleNamesExist()
        {
            Assert.AreSame(CharacterIdlePersonalityCatalog.Get("grao_arquiteto_lamina"), CharacterIdlePersonalityCatalog.Get("party_valerius"));
            Assert.AreSame(CharacterIdlePersonalityCatalog.Get("hero_prince_anu"), CharacterIdlePersonalityCatalog.Get("kael"));
            Assert.AreEqual(CharacterIdlePersonalityCatalog.Get("terraformador").ClipName, CharacterIdlePersonalityCatalog.GetIdleClip("terraformador"));
            Assert.IsNull(CharacterIdlePersonalityCatalog.Get("npc_desconhecido"));
            var names = new HashSet<string>(HumanTrait.MuscleName);
            foreach (var kv in CharacterIdlePersonalityCatalog.All)
                foreach (var m in kv.Value.Posture)
                    Assert.IsTrue(names.Contains(m.Key), $"{kv.Key}: músculo inexistente '{m.Key}'");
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
        public void PoleCarry_StaffStandsUp_BaseOnFloor_HandOnShaft(string profileId)
        {
            var go = SpawnWithLoadout(profileId, out var anim, out var driver);
            try
            {
                Assert.AreEqual(IdleWeaponFamily.Pole, driver.ActiveWeaponFamily);
                var weapon = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon.transform;
                var animator = anim.UnityAnimator;
                Vector3 axis = weapon.up * (CharacterIdlePersonalityCatalog.PoleHeadAtNegativeY(go.GetComponent<CharacterWeaponAttachmentController>().ActiveRightModelPath) ? -1f : 1f);
                Assert.Less(Vector3.Angle(axis, Vector3.up), 20f, "haste em pé (cabeça para cima), não pendurada");
                // mão direita encostada na haste (distância do centro da palma até a reta da haste)
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                Vector3 palm = hand.position + hand.rotation * new Vector3(-0.01f, 0.068f, 0.02f);
                // eixo real da haste: centro da malha da arma na altura da palma (a haste pode não passar pela origem do modelo)
                Vector3 rel = palm - ShaftCenterNear(weapon, axis, palm);
                float dist = Vector3.ProjectOnPlane(rel, axis).magnitude;
                Assert.Less(dist, 0.07f, "a mão segura a haste");
                // pés no chão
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
        public void LeavingIdle_RestoresCombatWeaponCalibration()
        {
            var go = SpawnWithLoadout("paladina_solar", out var anim, out var driver);
            try
            {
                var wc = go.GetComponent<CharacterWeaponAttachmentController>();
                var w = wc.RightHandWeapon.transform;
                Quaternion idleLocal = w.localRotation;
                anim.TriggerActionAnimation(HeroMotionState.MagicCast1, 0.6f);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Assert.AreEqual(0f, driver.Weight, 1e-4f, "fora do idle a camada desliga");
                Assert.Greater(Quaternion.Angle(idleLocal, w.localRotation), 1f, "arma volta à calibração do combate");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PrincessIdle_UsesLivelyLoopingClip_WithoutTwistedLegacyAuthoredHandIK()
        {
            var p = CharacterIdlePersonalityCatalog.Get("hero_princess_anu");
            Assert.IsNotNull(p);
            Assert.IsTrue(p.AuthoredPose, "princesa V2 usa o novo idle épico reto autorado no Blender (204 frames Foot-IK)");
            Assert.IsTrue(p.AuthoredHandIK, "expõe HandTargets exatos do Blender");
            Assert.AreEqual("Idle_Authored_hero_princess_anu", p.ClipName);
            Assert.AreEqual(0f, p.LivingMotionScale, 1e-6f, "usa 100% o loop vivo de 204 frames Foot-IK sem drift procedural");
            Assert.AreEqual(Vector3.zero, p.AuthoredBladeDir, "pose desarmada limpa no palco e preserva empunhadura real em combate");
            Assert.AreEqual(IdleWeaponCarry.BladeLowReady, p.BladeCarry);
            Assert.AreEqual(0f, p.MaxArmOutDegrees, "braços não devem ser esmagados contra a saia");

            var prof = CharacterActionProfileCatalog.GetProfile("hero_princess_anu");
            Assert.AreEqual("Idle_Authored_hero_princess_anu", prof.IdleClip);
            Assert.AreEqual("Idle_Authored_hero_princess_anu", prof.AfkClip);

            var go = SpawnWithLoadout("hero_princess_anu", out var anim, out var driver);
            try
            {
                var a = anim.UnityAnimator;
                var root = go.transform;
                var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                var neck = a.GetBoneTransform(HumanBodyBones.Neck) ?? a.GetBoneTransform(HumanBodyBones.UpperChest) ?? a.GetBoneTransform(HumanBodyBones.Chest);
                var head = a.GetBoneTransform(HumanBodyBones.Head);
                var rHand = a.GetBoneTransform(HumanBodyBones.RightHand);
                var weapon = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon.transform;

                // Postura reta épica: coluna nunca curvada para frente!
                Vector3 hipsLocal = root.InverseTransformPoint(hips.position);
                Vector3 neckLocal = root.InverseTransformPoint(neck.position);
                Vector3 torsoDelta = neckLocal - hipsLocal;
                float torsoFwdLeanDeg = Mathf.Atan2(torsoDelta.z, Mathf.Max(0.05f, torsoDelta.y)) * Mathf.Rad2Deg;
                Assert.That(torsoFwdLeanDeg, Is.InRange(-6f, 6f), $"coluna da Princesa deve ser reta e altiva (medido {torsoFwdLeanDeg:F1}°)");

                Quaternion headStart = Quaternion.Inverse(root.rotation) * head.rotation;
                float maxHeadDeltaDeg = 0f;
                for (int i = 0; i < 90; i++) // 3 segundos de idle vivo
                {
                    anim.EvaluateGraphStepForBatch(1f / 30f);
                    driver.ApplyNow(1f / 30f);
                    Quaternion headNow = Quaternion.Inverse(root.rotation) * head.rotation;
                    maxHeadDeltaDeg = Mathf.Max(maxHeadDeltaDeg, Quaternion.Angle(headStart, headNow));
                }
                Assert.Greater(maxHeadDeltaDeg, 5f, "idle da princesa precisa ter movimento vivo contínuo");

                Vector3 rHandLocal = root.InverseTransformPoint(rHand.position);
                Assert.Greater(rHandLocal.x, 0.14f, "mão direita fica ao lado direito do corpo, nunca escondida atrás das costas");
                Assert.Greater(rHandLocal.z, -0.05f, "mão direita não torcida para trás das costas");

                Vector3 bladeDirLocal = root.InverseTransformDirection(weapon.up).normalized;
                Assert.Greater(bladeDirLocal.z, 0.35f, "lâmina da espada aponta à frente (não crava para baixo através da saia/coxa)");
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
        public void Target21UnarmedClasses_HaveZeroLivingMotionScale_AndNonTargetsPreserveDefault()
        {
            var targetSet = new HashSet<string>(Target21UnarmedClassIds, System.StringComparer.OrdinalIgnoreCase);
            Assert.AreEqual(21, targetSet.Count, "devem existir exatamente 21 classes alvo desarmadas");

            foreach (var id in Target21UnarmedClassIds)
            {
                Assert.IsTrue(CharacterIdlePersonalityCatalog.All.TryGetValue(id, out var p), id + " ausente no catálogo");
                Assert.AreEqual(0f, p.LivingMotionScale, 1e-6f, id + ": LivingMotionScale primário deve ser 0");
                Assert.IsNotNull(p.Fallback, id + ": Fallback obrigatório");
                Assert.AreEqual(0f, p.Fallback.LivingMotionScale, 1e-6f, id + ": LivingMotionScale no Fallback deve ser 0");
            }

            // hero_princess_anu também foi re-autorada no pipeline de 204 frames Foot-IK (LivingMotionScale = 0)
            Assert.IsTrue(CharacterIdlePersonalityCatalog.All.TryGetValue("hero_princess_anu", out var princess), "hero_princess_anu ausente");
            Assert.AreEqual(0f, princess.LivingMotionScale, 1e-6f, "hero_princess_anu usa loop Foot-IK puro (LivingMotionScale=0)");

            int nonTargetCount = 0;
            foreach (var kv in CharacterIdlePersonalityCatalog.All)
            {
                if (targetSet.Contains(kv.Key) || string.Equals(kv.Key, "hero_princess_anu", System.StringComparison.OrdinalIgnoreCase)) continue;
                nonTargetCount++;
                Assert.AreEqual(1f, kv.Value.LivingMotionScale, 1e-6f, kv.Key + ": classe não-alvo deve preservar LivingMotionScale=1");
                if (kv.Value.Fallback != null)
                    Assert.AreEqual(1f, kv.Value.Fallback.LivingMotionScale, 1e-6f, kv.Key + ": Fallback não-alvo deve preservar LivingMotionScale=1");
            }
            Assert.GreaterOrEqual(nonTargetCount, 12, "todas as 12 personalidades legadas não-alvo devem ser verificadas");
        }

        [Test]
        public void Target21UnarmedClasses_AreGrounded_OnPrimaryAndFallback()
        {
            foreach (var id in Target21UnarmedClassIds)
            {
                Assert.IsTrue(CharacterIdlePersonalityCatalog.All.TryGetValue(id, out var p), id + " ausente no catálogo");
                Assert.AreEqual(0f, p.LevitateMeters, 1e-6f, id + ": classe desarmada deve ficar assentada no chão");
                Assert.IsNotNull(p.Fallback, id + ": Fallback obrigatório");
                Assert.AreEqual(0f, p.Fallback.LevitateMeters, 1e-6f, id + ": Fallback também deve ficar assentado no chão");
            }

            var celeste = CharacterIdlePersonalityCatalog.Get("gemea_celeste");
            Assert.IsNotNull(celeste);
            Assert.AreEqual(0.05f, celeste.LevitateMeters, 1e-5f, "gemea_celeste preserva levitação mística");
            Assert.IsNotNull(celeste.Fallback);
            Assert.AreEqual(0.05f, celeste.Fallback.LevitateMeters, 1e-5f, "gemea_celeste.Fallback preserva levitação mística");
        }

        [Test]
        public void Target21UnarmedClasses_HaveWeaponFreeGrip_AndOrthonormalHandTargets()
        {
            var badFallbackPosture = new System.Text.StringBuilder();
            foreach (var id in Target21UnarmedClassIds)
            {
                Assert.IsTrue(CharacterIdlePersonalityCatalog.All.TryGetValue(id, out var p), id + " ausente no catálogo");
                Assert.IsTrue(p.AuthoredPose, id + ": deve usar pose autorada");
                Assert.IsTrue(p.AuthoredHandIK, id + ": deve expor HandTargets autorados");
                Assert.AreEqual(Vector3.zero, p.AuthoredBladeDir, id + ": AuthoredBladeDir deve ser zero (sem arma)");
                Assert.AreEqual(Vector3.zero, p.AuthoredGripOffsetMeters, id + ": AuthoredGripOffsetMeters deve ser zero");
                Assert.AreEqual(0f, p.AuthoredGripTwistDegrees, 1e-5f, id + ": AuthoredGripTwistDegrees deve ser zero");
                Assert.Less(Quaternion.Angle(Quaternion.identity, p.AuthoredGripRotation), 1e-4f, id + ": AuthoredGripRotation deve ser identidade");

                Assert.That(p.AuthoredRHandUp.magnitude, Is.InRange(0.98, 1.02), id + ": RHandUp unitário");
                Assert.That(p.AuthoredRHandFwd.magnitude, Is.InRange(0.98, 1.02), id + ": RHandFwd unitário");
                Assert.Less(Mathf.Abs(Vector3.Dot(p.AuthoredRHandUp, p.AuthoredRHandFwd)), 0.02f, id + ": RHand ortogonal");
                Assert.Greater(Vector3.Cross(p.AuthoredRHandUp, p.AuthoredRHandFwd).magnitude, 0.98f, id + ": RHand base ortonormal");

                Assert.That(p.AuthoredLHandUp.magnitude, Is.InRange(0.98, 1.02), id + ": LHandUp unitário");
                Assert.That(p.AuthoredLHandFwd.magnitude, Is.InRange(0.98, 1.02), id + ": LHandFwd unitário");
                Assert.Less(Mathf.Abs(Vector3.Dot(p.AuthoredLHandUp, p.AuthoredLHandFwd)), 0.02f, id + ": LHand ortogonal");
                Assert.Greater(Vector3.Cross(p.AuthoredLHandUp, p.AuthoredLHandFwd).magnitude, 0.98f, id + ": LHand base ortonormal");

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
        public void Target21UnarmedClasses_PrimaryAndFallbackMoods_AreDistinctAndWeaponLevitationFree()
        {
            var forbidden = new System.Text.RegularExpressions.Regex(
                @"\b(espada|espadas|foice|foices|escudo|escudos|lâmina|lâminas|lança|lanças|cajado|cajados|rifle|rifles|orbe|haste\s+atravessada|empunha|empunhadura|montante|katana|leque|leques|bainha|bainhas|tridente|machado|adaga|arma|armas|levita|levitando|levitação|flutua|flutuando|flutuação|paira|pairando|suspenso|suspensa|no\s+ar)\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            var primaryMoods = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var fallbackMoods = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

            foreach (var id in Target21UnarmedClassIds)
            {
                Assert.IsTrue(CharacterIdlePersonalityCatalog.All.TryGetValue(id, out var p), id + " ausente no catálogo");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.Mood), id + ": Mood primário vazio");
                Assert.IsTrue(primaryMoods.Add(p.Mood.Trim()), id + ": Mood primário duplicado");
                var mPrimary = forbidden.Match(p.Mood);
                Assert.IsFalse(mPrimary.Success, $"{id}: Mood primário cita arma/levitação ('{mPrimary.Value}'): {p.Mood}");

                Assert.IsNotNull(p.Fallback, id + ": Fallback obrigatório");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.Fallback.Mood), id + ": Fallback.Mood vazio");
                Assert.IsTrue(fallbackMoods.Add(p.Fallback.Mood.Trim()), id + ": Fallback.Mood duplicado");
                var mFb = forbidden.Match(p.Fallback.Mood);
                Assert.IsFalse(mFb.Success, $"{id}.Fallback: Mood cita arma/levitação ('{mFb.Value}'): {p.Fallback.Mood}");
            }

            Assert.AreEqual(21, primaryMoods.Count);
            Assert.AreEqual(21, fallbackMoods.Count);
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

                    if (float.IsNaN(s) || float.IsInfinity(s) || s <= 0.0001f)
                    {
                        Assert.Less(Vector3.Distance(hipsBefore, hips.position), 1e-4f, "sem deslocamento para scale=" + s);
                        Assert.Less(Quaternion.Angle(chestBefore, chest.rotation), 1e-3f, "sem rotação no peito para scale=" + s);
                        Assert.Less(Quaternion.Angle(headBefore, head.rotation), 1e-3f, "sem rotação na cabeça para scale=" + s);
                    }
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
                Quaternion idleRot = weapon.localRotation;

                driver.Configure(null, true);
                Assert.AreEqual(0f, driver.Weight, 1e-5f, "Configure(null) zera Weight");
                Assert.AreEqual(IdleWeaponFamily.None, driver.ActiveWeaponFamily, "Configure(null) zera ActiveWeaponFamily");
                Assert.AreEqual(IdleWeaponCarry.None, driver.ActiveCarry, "Configure(null) zera ActiveCarry");
                Quaternion combatRot = weapon.localRotation;
                Vector3 combatPos = weapon.localPosition;
                Assert.Greater(Quaternion.Angle(idleRot, combatRot), 1f, "Configure(null) restaura calibração de combate da arma");

                var palFb = CharacterIdlePersonalityCatalog.Get("paladina_solar").Fallback;
                var vanFb = CharacterIdlePersonalityCatalog.Get("vanguarda").Fallback;
                driver.Configure(palFb, true);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Assert.AreEqual(IdleWeaponCarry.BladeSideRest, driver.ActiveCarry);

                driver.Configure(vanFb, true);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Assert.AreEqual(IdleWeaponCarry.BladeGuard, driver.ActiveCarry, "ActiveCarry deve atualizar ao trocar personalidade no mesmo driver");

                driver.Configure(null, true);
                Assert.Less(Quaternion.Angle(combatRot, weapon.localRotation), 0.1f, "calibração original de combate preservada");
                Assert.Less(Vector3.Distance(combatPos, weapon.localPosition), 0.001f, "posição original de combate preservada");

                var gemFb = CharacterIdlePersonalityCatalog.Get("gemea_celeste").Fallback;
                var suc = CharacterIdlePersonalityCatalog.Get("sucateiro");
                driver.Configure(gemFb, true);
                anim.EvaluateGraphStepForBatch(1f / 30f);
                Assert.Greater(driver.LastGroundShiftMeters, 0.02f);

                driver.Configure(suc, true);
                Assert.AreEqual(0f, driver.LastGroundShiftMeters, 1e-5f, "Configure deve zerar LastGroundShiftMeters");
                Assert.AreEqual(0f, driver.LastFacingCorrectionDeg, 1e-5f, "Configure deve zerar LastFacingCorrectionDeg");

                var princessFb = CharacterIdlePersonalityCatalog.Get("hero_princess_anu").Fallback;
                driver.Configure(princessFb, true);
                driver.ApplyNow(0.05f);
                driver.Configure(gemFb, true);
                driver.ApplyNow(0f);
                Assert.Greater(driver.LastGroundShiftMeters, 0.02f, "Configure deve resetar _wroteLast para ApplyNow(0f) aplicar nova personalidade");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
