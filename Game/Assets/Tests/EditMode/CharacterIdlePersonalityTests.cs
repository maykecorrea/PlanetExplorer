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

        [TestCase("luminar")]
        [TestCase("terraformador")]
        [TestCase("lancador_orbital")]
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
            var go = SpawnWithLoadout("luminar", out var anim, out var driver);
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
            Assert.IsFalse(p.AuthoredPose, "princesa V2 não usa mais Idle_Authored A-pose congelado");
            Assert.IsFalse(p.AuthoredHandIK, "sem IK legado puxando o braço para trás das costas");
            Assert.AreEqual(CharacterIdlePersonalityCatalog.UnarmedLook1, p.ClipName);
            Assert.AreEqual(IdleWeaponCarry.BladeLowReady, p.BladeCarry);
            Assert.AreEqual(0f, p.MaxArmOutDegrees, "braços não devem ser esmagados contra a saia");

            var prof = CharacterActionProfileCatalog.GetProfile("hero_princess_anu");
            Assert.AreEqual(CharacterIdlePersonalityCatalog.UnarmedLook1, prof.IdleClip);
            Assert.AreEqual(CharacterIdlePersonalityCatalog.UnarmedLook1, prof.AfkClip);

            var go = SpawnWithLoadout("hero_princess_anu", out var anim, out var driver);
            try
            {
                var a = anim.UnityAnimator;
                var root = go.transform;
                var head = a.GetBoneTransform(HumanBodyBones.Head);
                var rHand = a.GetBoneTransform(HumanBodyBones.RightHand);
                var weapon = go.GetComponent<CharacterWeaponAttachmentController>().RightHandWeapon.transform;

                Quaternion headStart = head.localRotation;
                float maxHeadDeltaDeg = 0f;
                for (int i = 0; i < 90; i++) // 3 segundos de idle vivo
                {
                    anim.EvaluateGraphStepForBatch(1f / 30f);
                    driver.ApplyNow(1f / 30f);
                    maxHeadDeltaDeg = Mathf.Max(maxHeadDeltaDeg, Quaternion.Angle(headStart, head.localRotation));
                }
                Assert.Greater(maxHeadDeltaDeg, 5f, "idle da princesa precisa ter movimento vivo contínuo");

                Vector3 rHandLocal = root.InverseTransformPoint(rHand.position);
                Assert.Greater(rHandLocal.x, 0.14f, "mão direita fica ao lado direito do corpo, nunca escondida atrás das costas");
                Assert.Greater(rHandLocal.z, -0.15f, "mão direita não torcida para trás das costas");

                Vector3 bladeDirLocal = root.InverseTransformDirection(weapon.up).normalized;
                Assert.Greater(bladeDirLocal.z, 0.35f, "lâmina da espada aponta à frente (não crava para baixo através da saia/coxa)");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
