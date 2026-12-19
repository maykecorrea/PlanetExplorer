using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Idle novo dos masculinos (Drive do Mayke) e guarda de combate do herói em campo (t653u).</summary>
    public class HeroCombatReadyTests
    {
        private const float Dt = 1f / 30f;

        [Test]
        public void Step_EntersImmediately_AndLingersThenLeaves()
        {
            float timer = 0f;
            Assert.IsTrue(HeroCombatReadyRules.Step(true, ref timer, Dt));
            Assert.IsTrue(HeroCombatReadyRules.Step(false, ref timer, HeroCombatReadyRules.LingerSeconds - 0.5f));
            Assert.IsFalse(HeroCombatReadyRules.Step(false, ref timer, 1f));
            Assert.AreEqual(0f, timer, 1e-5f);
            Assert.IsTrue(HeroCombatReadyRules.Step(true, ref timer, Dt));
            Assert.AreEqual(HeroCombatReadyRules.LingerSeconds, timer, 1e-5f);
        }

        [Test]
        public void ResolveClipName_UsesWeaponOwnGuard_ElseDefaultGuard()
        {
            Assert.AreEqual("A", HeroCombatReadyRules.ResolveClipName(WeaponMotionStyle.SwordAndShield, "A"));
            Assert.AreEqual("B", HeroCombatReadyRules.ResolveClipName(WeaponMotionStyle.TwoHandHeavy, "B"));
            Assert.AreEqual("C", HeroCombatReadyRules.ResolveClipName(WeaponMotionStyle.RangedRifleOrBow, "C"));
            Assert.AreEqual(HeroCombatReadyRules.GuardClipName, HeroCombatReadyRules.ResolveClipName(WeaponMotionStyle.UnarmedOrFist, "A"));
            Assert.AreEqual("D", HeroCombatReadyRules.ResolveClipName(WeaponMotionStyle.OneHandBlade, "D"));
            Assert.AreEqual("E", HeroCombatReadyRules.ResolveClipName(WeaponMotionStyle.DualFansOrChakram, "E"));
            Assert.AreEqual("F", HeroCombatReadyRules.ResolveClipName(WeaponMotionStyle.ArcaneStaffOrOrb, "F"));
            Assert.AreEqual("G", HeroCombatReadyRules.ResolveClipName(WeaponMotionStyle.TridentOrPolearm, "G"));
            Assert.AreEqual(HeroCombatReadyRules.GuardClipName, HeroCombatReadyRules.ResolveClipName(WeaponMotionStyle.SwordAndShield, null));
        }

        [Test]
        public void GuardClip_ExistsLoops_AndIsStanceYawCorrected()
        {
            var clip = HeroAnimationController.LoadClipByResourceName(HeroCombatReadyRules.GuardClipName);
            Assert.IsNotNull(clip, "Resources/Animations/Hero/Idle_Combate_Guarda.fbx");
            Assert.IsTrue(clip.isHumanMotion);
            Assert.IsTrue(clip.isLooping);
            Assert.AreEqual(100f / 30f, clip.length, 0.1f);
            Assert.IsTrue(HeroAnimationController.IsStanceYawCorrectedClip(clip));
        }

        [Test]
        public void MaleIdle_IsTheLivelyDriveClip_Looping()
        {
            var clip = HeroAnimationController.LoadClipByResourceName(CharacterIdlePersonalityCatalog.IdleParadoMasculino);
            Assert.IsNotNull(clip);
            Assert.IsTrue(clip.isHumanMotion);
            Assert.IsTrue(clip.isLooping);
            Assert.AreEqual(345f / 30f, clip.length, 0.1f); // "IDLE PRINCIPAL PERSONAGENS MASCULINOS"
        }

        [Test]
        public void CombatReady_SwapsIdleClip_AndRestoresRelaxedIdle()
        {
            var prefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            try
            {
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();
                anim.ApplyProfile("vanguarda", combatStance: false);
                anim.PlayMenuShowcaseIdle(CharacterIdlePersonalityCatalog.IdleParadoMasculino, 0.1f);
                string relaxed = anim.ActiveClipResourceName;

                anim.SetCombatReadyIdle(true);
                for (int i = 0; i < 30; i++) anim.EvaluateGraphStepForBatch(Dt);
                Assert.IsTrue(anim.CombatReadyIdleActive);
                Assert.AreEqual(HeroMotionState.IdleOrStop, anim.CurrentState);
                Assert.AreNotEqual(relaxed, anim.ActiveClipResourceName);

                anim.SetCombatReadyIdle(false);
                for (int i = 0; i < 30; i++) anim.EvaluateGraphStepForBatch(Dt);
                Assert.IsFalse(anim.CombatReadyIdleActive);
                Assert.AreEqual(relaxed, anim.ActiveClipResourceName);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void EquippedWeapon_DrivesCombatReadyStanceAndBasicCombo_WhileSpellsFollowSkill()
        {
            var prefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_M01");
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            try
            {
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();
                anim.ApplyProfile("hero_prince_anu", combatStance: false);
                Assert.IsTrue(anim.ApplyArcanaClassPersonality("psionico", isFemale: false));

                // Equipa espada 2M: a guarda de combate e o combo básico devem seguir a ARMA, NÃO a pose psiônica de mãos na cabeça!
                anim.ApplyWeaponMotionStyle(WeaponMotionStyle.TwoHandHeavy, refreshCurrentClip: false);
                Assert.IsTrue(anim.HasEquippedWeapon);
                Assert.IsTrue(anim.PreferWeaponCombo);

                string weaponStance = anim.ResolveWeaponBoundCombatStanceClipName();
                Assert.AreEqual(
                    WeaponMotionStyleCatalog.GetPreset(WeaponMotionStyle.TwoHandHeavy).CombatIdleClip,
                    weaponStance,
                    "Com arma equipada, guarda de combate deve seguir a arma e nunca a pose desarmada da classe Arcana.");

                anim.SetCombatReadyIdle(true);
                for (int i = 0; i < 20; i++) anim.EvaluateGraphStepForBatch(Dt);
                Assert.AreEqual(weaponStance, anim.ActiveClipResourceName);

                // Fora de combate volta para o idle de exploração exclusivo da classe Arcana
                anim.SetCombatReadyIdle(false);
                for (int i = 0; i < 20; i++) anim.EvaluateGraphStepForBatch(Dt);
                Assert.AreEqual("Idle_Authored_psionico", anim.ActiveClipResourceName);

                // Já nas magias/skills, cada skill continua usando sua animação de SPELL única!
                string spellA = anim.ResolveArcanaSpellClipForSkill("psi_mind_lance", out _);
                string spellB = anim.ResolveArcanaSpellClipForSkill("psi_void_collapse", out _);
                Assert.IsNotEmpty(spellA);
                Assert.IsNotEmpty(spellB);
                Assert.AreNotEqual(spellA, spellB, "Skills diferentes devem possuir animações de spell próprias!");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PostBattle_NeverStaysInRifleOrCombatIdle_WhenLeavingCombatWhileMovingOrSwappingWeapon()
        {
            var prefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_F01");
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            try
            {
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();
                anim.ApplyProfile("hero_princess_anu", combatStance: false);
                Assert.IsTrue(anim.ApplyArcanaClassPersonality("luminar", isFemale: true));

                // Entra em combate com rifle equipado (simula troca de arma ou classe tática em luta)
                anim.SetEquippedWeaponModelPath("Models/Weapons/rifle_laser", "wpn_rifle_test", "Rifle Laser", false);
                anim.ApplyWeaponMotionStyle(WeaponMotionStyle.RangedRifleOrBow, refreshCurrentClip: true);
                anim.SetCombatReadyIdle(true);
                for (int i = 0; i < 15; i++) anim.EvaluateGraphStepForBatch(Dt);
                Assert.AreEqual(GunAnimationRules.RifleCombatIdleClip, anim.ActiveClipResourceName);

                // Durante o combate, troca para desarmado / reaplica personalidade Arcana e sai de combate ENQUANTO corre
                anim.SetEquippedWeaponModelPath(null, null, null, false);
                anim.ApplyWeaponMotionStyle(WeaponMotionStyle.UnarmedOrFist, refreshCurrentClip: false);
                anim.ApplyArcanaClassPersonality("luminar", isFemale: true, refreshCurrentClip: false);
                for (int i = 0; i < 6; i++)
                {
                    anim.UpdateArenaCombatLocomotion(new Vector3(0f, 0f, 5.5f), 0f, 0f, Dt);
                    anim.EvaluateGraphStepForBatch(Dt);
                }
                anim.SetCombatReadyIdle(false);

                // Para de correr após a batalha -> DEVE restaurar o idle relaxado da classe, JAMAIS o idle da metralhadora!
                for (int i = 0; i < 20; i++)
                {
                    anim.UpdateArenaCombatLocomotion(Vector3.zero, 0f, 0f, Dt);
                    anim.EvaluateGraphStepForBatch(Dt);
                }
                Assert.IsFalse(anim.CombatReadyIdleActive);
                Assert.AreEqual(HeroMotionState.IdleOrStop, anim.CurrentState);
                Assert.AreNotEqual(GunAnimationRules.RifleCombatIdleClip, anim.ActiveClipResourceName);
                Assert.AreNotEqual(HeroCombatReadyRules.GuardClipName, anim.ActiveClipResourceName);
                Assert.AreEqual("Idle_Authored_luminar", anim.ActiveClipResourceName);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
