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
    }
}
