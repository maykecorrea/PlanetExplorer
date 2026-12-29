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
            // Boss grande: pivô a 7,6 m mas corpo de 2,2 m => 5,4 m da superfície (dentro de 6,5 m)
            var list = new List<AutoAttackCandidate> { C(0, 7.6f, 0f, 2.2f), C(1, 6.2f, 0f, 0.3f) };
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
        public void RangeIsTightAndTactical_6_5mAggro_10mLeash()
        {
            Assert.LessOrEqual(AutoAttackToggleRules.AggroRadiusMeters, 7.0f);
            Assert.LessOrEqual(AutoAttackToggleRules.LeashMeters, 11.0f);
            Assert.LessOrEqual(AutoAttackToggleRules.MaxVerticalDeltaMeters, 3.5f);
            Assert.Greater(AutoAttackToggleRules.LeashMeters, AutoAttackToggleRules.AggroRadiusMeters);
            Assert.GreaterOrEqual(AutoAttackToggleRules.ResumeIdleSeconds, 0.5f);
            Assert.GreaterOrEqual(AutoAttackToggleRules.UnreachableCooldownSeconds, 4f);
        }

        [Test]
        public void PickNearest_IgnoresUnreachableAndPassiveNeutral_AndPrioritizesEngaged()
        {
            var list = new List<AutoAttackCandidate>
            {
                // Mais perto (2 m superfície), porém atrás de abismo/parede (inalcançável)
                new AutoAttackCandidate(10, 2.5f, 0f, 0.5f, targetable: true, reachable: false, engaged: true, passiveNeutral: false),
                // Mais perto (3 m superfície), porém NPC neutro passivo
                new AutoAttackCandidate(11, 3.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: true),
                // Patrulha parada a 4 m superfície
                new AutoAttackCandidate(12, 4.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false),
                // Hostil já atacando o herói a 5,5 m superfície (score 3,0 < 4,0 pelo bônus Engaged)
                new AutoAttackCandidate(13, 6.0f, 0f, 0.5f, targetable: true, reachable: true, engaged: true, passiveNeutral: false)
            };
            Assert.AreEqual(13, AutoAttackToggleRules.PickNearest(0f, 0f, list, AutoAttackToggleRules.AggroRadiusMeters));
        }

        [Test]
        public void PickNearest_GoldenGoblinBeatsIdle_WhileCloserEngagedStillWins()
        {
            var vsIdle = new List<AutoAttackCandidate>
            {
                // Mob parado mais perto (3 m superfície, score 3,0)
                new AutoAttackCandidate(20, 3.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false),
                // Coletor Dourado / Golden Goblin (5 m superfície, score 5,0 - 3,0 = 2,0)
                new AutoAttackCandidate(21, 5.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false, isPriorityTarget: true)
            };
            Assert.AreEqual(21, AutoAttackToggleRules.PickNearest(0f, 0f, vsIdle, AutoAttackToggleRules.AggroRadiusMeters));

            var vsSameRangeIdle = new List<AutoAttackCandidate>
            {
                new AutoAttackCandidate(20, 4.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false),
                new AutoAttackCandidate(21, 4.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false, isPriorityTarget: true)
            };
            Assert.AreEqual(21, AutoAttackToggleRules.PickNearest(0f, 0f, vsSameRangeIdle, AutoAttackToggleRules.AggroRadiusMeters));

            // Inimigo engajado em corpo a corpo (2,0 m superfície, score -0,5) vence Golden Goblin mais distante (5,0 m, score 2,0)
            var vsMeleeEngaged = new List<AutoAttackCandidate>
            {
                new AutoAttackCandidate(21, 5.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false, isPriorityTarget: true),
                new AutoAttackCandidate(22, 2.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: true, passiveNeutral: false, isPriorityTarget: false)
            };
            Assert.AreEqual(22, AutoAttackToggleRules.PickNearest(0f, 0f, vsMeleeEngaged, AutoAttackToggleRules.AggroRadiusMeters));

            // Empate exato de score (engajado listado primeiro em 4,5 m => 2,0 vs Golden Goblin em 5,0 m => 2,0): mantém o engajado
            var scoreTie = new List<AutoAttackCandidate>
            {
                new AutoAttackCandidate(22, 5.0f, 0f, 0.5f, targetable: true, reachable: true, engaged: true, passiveNeutral: false, isPriorityTarget: false),
                new AutoAttackCandidate(21, 5.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false, isPriorityTarget: true)
            };
            Assert.AreEqual(22, AutoAttackToggleRules.PickNearest(0f, 0f, scoreTie, AutoAttackToggleRules.AggroRadiusMeters));
        }

        [Test]
        public void PickNearest_UnclampedScoring_OrdersEngagedEnemiesByExactDistance()
        {
            var list = new List<AutoAttackCandidate>
            {
                // Sem clamp: 2,0 - 2,5 = -0,5 (mais distante, listado primeiro)
                new AutoAttackCandidate(30, 2.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: true, passiveNeutral: false),
                // Sem clamp: 1,0 - 2,5 = -1,5 (mais perto, deve vencer!)
                new AutoAttackCandidate(31, 1.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: true, passiveNeutral: false)
            };
            Assert.AreEqual(31, AutoAttackToggleRules.PickNearest(0f, 0f, list, AutoAttackToggleRules.AggroRadiusMeters));
        }

        [Test]
        public void Decide_8Arg_DropsUnreachableCurrentTarget_AndPicksSecondClosestValid()
        {
            var list = new List<AutoAttackCandidate>
            {
                new AutoAttackCandidate(40, 2.0f, 0f, 0.5f, targetable: true, reachable: false, engaged: false, passiveNeutral: false),
                new AutoAttackCandidate(41, 4.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false)
            };
            int pick;
            Assert.AreEqual(AutoAttackDecision.Acquire, AutoAttackToggleRules.Decide(
                canAct: true, currentAliveAndTargetable: true, currentReachable: false, currentSurfaceDistance: 3f,
                heroX: 0f, heroZ: 0f, candidates: list, out pick));
            Assert.AreEqual(41, pick);

            Assert.AreEqual(AutoAttackDecision.KeepTarget, AutoAttackToggleRules.Decide(
                canAct: true, currentAliveAndTargetable: true, currentReachable: true, currentSurfaceDistance: 3f,
                heroX: 0f, heroZ: 0f, candidates: list, out pick));
            Assert.AreEqual(-1, pick);
        }

        [Test]
        public void HasVerticalDeltaOk_RejectsLedgesAboveMaxVerticalDelta()
        {
            Assert.IsTrue(AutoAttackToggleRules.HasVerticalDeltaOk(0f, AutoAttackToggleRules.MaxVerticalDeltaMeters));
            Assert.IsTrue(AutoAttackToggleRules.HasVerticalDeltaOk(5f, 5f - AutoAttackToggleRules.MaxVerticalDeltaMeters));
            Assert.IsFalse(AutoAttackToggleRules.HasVerticalDeltaOk(0f, AutoAttackToggleRules.MaxVerticalDeltaMeters + 0.01f));
            Assert.IsFalse(AutoAttackToggleRules.HasVerticalDeltaOk(0f, -(AutoAttackToggleRules.MaxVerticalDeltaMeters + 0.01f)));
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
