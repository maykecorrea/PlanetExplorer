using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Modo Ataque Automático (botão da espada cósmica, t812u): escolha de alvo, raio, coleira e pausa.</summary>
    public class AutoAttackToggleRulesTests
    {
        private static AutoAttackCandidate C(int i, float x, float z, float r = 0.5f, bool ok = true) => new AutoAttackCandidate(i, x, z, r, ok);

        [Test]
        public void PickNearest_ChoosesClosestHostileInsideAggroRadius()
        {
            var list = new List<AutoAttackCandidate> { C(0, 7f, 0f), C(1, 3f, 0f), C(2, 5f, 1f) };
            Assert.AreEqual(1, AutoAttackToggleRules.PickNearest(0f, 0f, list, AutoAttackToggleRules.AggroRadiusMeters));
        }

        [Test]
        public void PickNearest_IgnoresHostilesOutsideRadius_AndUntargetable()
        {
            var list = new List<AutoAttackCandidate> { C(0, AutoAttackToggleRules.AggroRadiusMeters + 3f, 0f), C(1, 2f, 0f, 0.5f, false) };
            Assert.AreEqual(-1, AutoAttackToggleRules.PickNearest(0f, 0f, list, AutoAttackToggleRules.AggroRadiusMeters));
        }

        [Test]
        public void PickNearest_MeasuresToBodySurface()
        {
            // Boss grande: pivô a 10 m mas corpo de 2,2 m => 7,8 m da superfície (dentro de 9 m)
            var list = new List<AutoAttackCandidate> { C(0, 10f, 0f, 2.2f), C(1, 8.5f, 0f, 0.3f) };
            Assert.AreEqual(0, AutoAttackToggleRules.PickNearest(0f, 0f, list, AutoAttackToggleRules.AggroRadiusMeters));
        }

        [Test]
        public void Leash_DropsTargetBeyondLeash_OrDead()
        {
            Assert.IsTrue(AutoAttackToggleRules.KeepCurrentTarget(true, AutoAttackToggleRules.LeashMeters - 0.1f));
            Assert.IsFalse(AutoAttackToggleRules.KeepCurrentTarget(true, AutoAttackToggleRules.LeashMeters + 0.1f));
            Assert.IsFalse(AutoAttackToggleRules.KeepCurrentTarget(false, 1f));
            Assert.Greater(AutoAttackToggleRules.LeashMeters, AutoAttackToggleRules.AggroRadiusMeters);
        }

        [Test]
        public void ManualMove_Pauses_AndResumesAfterIdle()
        {
            float idle = 5f;
            Assert.IsTrue(AutoAttackToggleRules.UpdatePause(true, 0.016f, ref idle));
            Assert.IsTrue(AutoAttackToggleRules.UpdatePause(false, 0.1f, ref idle));
            Assert.IsFalse(AutoAttackToggleRules.UpdatePause(false, AutoAttackToggleRules.ResumeIdleSeconds, ref idle));
        }

        [Test]
        public void Decide_RespectsToggleDeathAndPause_AndKeepsOrAcquires()
        {
            var list = new List<AutoAttackCandidate> { C(4, 4f, 0f) };
            int pick;
            Assert.AreEqual(AutoAttackDecision.Inactive, AutoAttackToggleRules.Decide(AutoAttackToggleRules.CanAct(false, false, false, false, false), false, 0f, 0f, 0f, list, out pick));
            Assert.AreEqual(AutoAttackDecision.Inactive, AutoAttackToggleRules.Decide(AutoAttackToggleRules.CanAct(true, true, false, false, false), false, 0f, 0f, 0f, list, out pick));
            Assert.AreEqual(AutoAttackDecision.Inactive, AutoAttackToggleRules.Decide(AutoAttackToggleRules.CanAct(true, false, false, true, false), false, 0f, 0f, 0f, list, out pick));
            Assert.AreEqual(AutoAttackDecision.KeepTarget, AutoAttackToggleRules.Decide(true, true, 3f, 0f, 0f, list, out pick));
            Assert.AreEqual(AutoAttackDecision.Acquire, AutoAttackToggleRules.Decide(true, true, AutoAttackToggleRules.LeashMeters + 2f, 0f, 0f, list, out pick));
            Assert.AreEqual(4, pick);
            Assert.AreEqual(AutoAttackDecision.Acquire, AutoAttackToggleRules.Decide(true, false, 0f, 0f, 0f, list, out pick));
            Assert.AreEqual(AutoAttackDecision.Wait, AutoAttackToggleRules.Decide(true, false, 0f, 50f, 50f, list, out pick));
        }
    }
}
