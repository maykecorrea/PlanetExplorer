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

        [Test]
        public void RangeIsTightAndTactical_9mAggro_14mLeash()
        {
            Assert.LessOrEqual(AutoAttackToggleRules.AggroRadiusMeters, 9.5f);
            Assert.LessOrEqual(AutoAttackToggleRules.LeashMeters, 15f);
            Assert.Greater(AutoAttackToggleRules.LeashMeters, AutoAttackToggleRules.AggroRadiusMeters);
            Assert.GreaterOrEqual(AutoAttackToggleRules.ResumeIdleSeconds, 0.5f);
            Assert.GreaterOrEqual(AutoAttackToggleRules.UnreachableCooldownSeconds, 4f);
        }

        [Test]
        public void PickNearest_IgnoresUnreachableAndPassiveNeutral_AndPrioritizesEngaged()
        {
            var list = new List<AutoAttackCandidate>
            {
                // Mais perto (3 m), porém atrás de abismo/parede (inalcançável)
                new AutoAttackCandidate(10, 3f, 0f, 0.5f, targetable: true, reachable: false, engaged: true, passiveNeutral: false),
                // Mais perto (4 m), porém Coletor Dourado passivo aguardando golpe
                new AutoAttackCandidate(11, 4f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: true),
                // Patrulha parada a 6 m
                new AutoAttackCandidate(12, 6f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false),
                // Hostil já atacando o herói a 7.5 m (ganha prioridade pelo bônus Engaged)
                new AutoAttackCandidate(13, 7.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: true, passiveNeutral: false)
            };
            Assert.AreEqual(13, AutoAttackToggleRules.PickNearest(0f, 0f, list, AutoAttackToggleRules.AggroRadiusMeters));
        }

        [Test]
        public void ManualMoveDropsAutoTarget_AndUnreachableCurrentTargetIsDropped()
        {
            Assert.IsTrue(AutoAttackToggleRules.ShouldDropTargetOnManualMove(manualMove: true, explicitClickedTarget: false));
            Assert.IsFalse(AutoAttackToggleRules.ShouldDropTargetOnManualMove(manualMove: true, explicitClickedTarget: true));
            Assert.IsFalse(AutoAttackToggleRules.ShouldDropTargetOnManualMove(manualMove: false, explicitClickedTarget: false));
            Assert.IsFalse(AutoAttackToggleRules.KeepCurrentTarget(currentAliveAndTargetable: true, currentReachable: false, currentSurfaceDistance: 3f));
            Assert.IsTrue(AutoAttackToggleRules.KeepCurrentTarget(currentAliveAndTargetable: true, currentReachable: true, currentSurfaceDistance: 3f));
        }
    }
}
