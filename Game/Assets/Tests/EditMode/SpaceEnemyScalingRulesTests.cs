using System;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core (zero UnityEngine, zero Backend) EditMode tests covering
    /// SpaceEnemyScalingRules, SpaceFleetSimulationEngine hostile base hull reduction,
    /// OrbitalBossPartsState reduced floors, and HangarShipInstance player HP invariance.
    /// </summary>
    public sealed class SpaceEnemyScalingRulesTests
    {
        [Test]
        public void BaseConstants_ApplyExact25PercentReduction()
        {
            Assert.AreEqual(0.75f, SpaceEnemyScalingRules.BaseEnemyShipDurabilityMultiplier, 0.0001f);
            Assert.AreEqual(1.425f, SpaceEnemyScalingRules.HostileFleetBaseHullMultiplier, 0.0001f);
            Assert.AreEqual(1.90f * 0.75f, SpaceEnemyScalingRules.HostileFleetBaseHullMultiplier, 0.0001f);
            Assert.AreEqual(1.425f, SpaceFleetSimulationEngine.HostileHullMultiplier, 0.0001f);
        }

        [Test]
        public void GuardDurability_StartsAtMinus25AndScalesMonotonically()
        {
            float lv0 = SpaceEnemyScalingRules.EvaluateGuardDurabilityMultiplier(0);
            float lv1 = SpaceEnemyScalingRules.EvaluateGuardDurabilityMultiplier(1);
            float lv12 = SpaceEnemyScalingRules.EvaluateGuardDurabilityMultiplier(12);
            float lv36 = SpaceEnemyScalingRules.EvaluateGuardDurabilityMultiplier(36);
            float lv90 = SpaceEnemyScalingRules.EvaluateGuardDurabilityMultiplier(90);
            float lv200 = SpaceEnemyScalingRules.EvaluateGuardDurabilityMultiplier(200);

            Assert.AreEqual(0.75f, lv0, 0.0001f);
            Assert.AreEqual(0.75f, lv1, 0.0001f);
            Assert.Greater(lv12, lv1);
            Assert.Greater(lv36, lv12);
            Assert.Greater(lv90, lv36);
            Assert.LessOrEqual(lv200, 3.50f);

            for (int lv = 2; lv <= 105; lv++)
            {
                float prev = SpaceEnemyScalingRules.EvaluateGuardDurabilityMultiplier(lv - 1);
                float current = SpaceEnemyScalingRules.EvaluateGuardDurabilityMultiplier(lv);
                Assert.Greater(current, prev, $"Guard durability must strictly increase at Lv {lv}.");
                Assert.LessOrEqual(current, 3.50f, $"Guard durability must stay clamped at Lv {lv}.");
            }
        }

        [Test]
        public void FleetProgression_StartsAt1AndScalesUp()
        {
            float lv0 = SpaceEnemyScalingRules.EvaluateFleetProgressionHpMult(0);
            float lv1 = SpaceEnemyScalingRules.EvaluateFleetProgressionHpMult(1);
            float lv25 = SpaceEnemyScalingRules.EvaluateFleetProgressionHpMult(25);
            float lv60 = SpaceEnemyScalingRules.EvaluateFleetProgressionHpMult(60);
            float lv105 = SpaceEnemyScalingRules.EvaluateFleetProgressionHpMult(105);
            float lv200 = SpaceEnemyScalingRules.EvaluateFleetProgressionHpMult(200);

            Assert.AreEqual(1.0f, lv0, 0.0001f);
            Assert.AreEqual(1.0f, lv1, 0.0001f);
            Assert.Greater(lv25, lv1);
            Assert.Greater(lv60, lv25);
            Assert.Greater(lv105, lv60);
            Assert.LessOrEqual(lv105, 2.40f);
            Assert.LessOrEqual(lv200, 2.40f);
        }

        [Test]
        public void StoryActCurve_StartsAtExactMinus25InAct1AndGrowsByAct()
        {
            float baseRatio = SpaceFleetSimulationEngine.HostileHullMultiplier / 1.90f;
            float act0 = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(0);
            float act1 = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(1);
            float act7 = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(7);
            float act10 = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(10);
            float act12 = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(12);
            float act30 = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(30);

            Assert.AreEqual(1.00f, act0, 0.0001f);
            Assert.AreEqual(1.00f, act1, 0.0001f);
            Assert.AreEqual(0.75f, act1 * baseRatio, 0.0001f);

            for (int act = 2; act <= 10; act++)
            {
                float prev = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(act - 1);
                float current = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(act);
                Assert.Greater(current, prev, $"Story act curve must strictly increase at Act {act}.");
            }

            Assert.GreaterOrEqual(act7 * baseRatio, 1.0f);
            Assert.AreEqual(1.54f, act10, 0.0001f);
            Assert.Greater(act12, act10);
            Assert.LessOrEqual(act12, 2.20f);
            Assert.LessOrEqual(act30, 2.20f);
        }

        [Test]
        public void OrbitalEnemyDurability_StartsAtMinus25AndScalesByTierAndDanger()
        {
            float t0d0 = SpaceEnemyScalingRules.EvaluateOrbitalEnemyDurabilityMultiplier(0, 0);
            float t1d1 = SpaceEnemyScalingRules.EvaluateOrbitalEnemyDurabilityMultiplier(1, 1);
            float t2d2 = SpaceEnemyScalingRules.EvaluateOrbitalEnemyDurabilityMultiplier(2, 2);
            float t3d3 = SpaceEnemyScalingRules.EvaluateOrbitalEnemyDurabilityMultiplier(3, 3);
            float t1d3 = SpaceEnemyScalingRules.EvaluateOrbitalEnemyDurabilityMultiplier(1, 3);
            float clamped = SpaceEnemyScalingRules.EvaluateOrbitalEnemyDurabilityMultiplier(99, 99);

            Assert.AreEqual(0.75f, t0d0, 0.0001f);
            Assert.AreEqual(0.75f, t1d1, 0.0001f);
            Assert.Greater(t2d2, t1d1);
            Assert.Greater(t3d3, t2d2);
            Assert.Greater(t1d3, t1d1);
            Assert.LessOrEqual(clamped, 2.40f);
        }

        [Test]
        public void SpaceFleetAgent_HostileStartsAtExact75PercentOfLegacyMultiplier()
        {
            var engine = new SpaceFleetSimulationEngine(8, 16);
            int alliedIdx = engine.RegisterCustomAgent(
                SpaceFleetFaction.AlliedAnu,
                SpaceFleetShipClass.Interceptor,
                CosmicVec3.Zero,
                CosmicVec3.Forward,
                1f, 1f, 1f, 1f);
            int hostileIdx = engine.RegisterCustomAgent(
                SpaceFleetFaction.HostileArchon,
                SpaceFleetShipClass.Interceptor,
                new CosmicVec3(200f, 0f, 0f),
                CosmicVec3.Forward,
                1f, 1f, 1f, 1f);

            Assert.IsTrue(engine.TryGetAgentSnapshot(alliedIdx, out SpaceFleetAgent allied));
            Assert.IsTrue(engine.TryGetAgentSnapshot(hostileIdx, out SpaceFleetAgent hostile));
            Assert.Greater(allied.MaxHealth, 0f);
            Assert.AreEqual(1.425f, hostile.MaxHealth / allied.MaxHealth, 0.001f);
            Assert.AreEqual(0.75f, hostile.MaxHealth / (allied.MaxHealth * 1.90f), 0.001f);
        }

        [Test]
        public void OrbitalBossParts_FloorsSupport25PercentReduction()
        {
            var scaledT1 = new OrbitalBossPartsState();
            scaledT1.InitializeForTier(375);

            Assert.IsTrue(scaledT1.HasBossParts);
            Assert.AreEqual(105, scaledT1.ShieldGenMaxHp);
            Assert.AreEqual(105, scaledT1.ShieldGenHp);
            // IEEE-754 float32: 375 * 0.30f == 112.50001f, so Math.Round returns 113.
            Assert.AreEqual(Math.Max(105, (int)Math.Round(375 * 0.30f)), scaledT1.TurretsMaxHp);
            Assert.AreEqual(113, scaledT1.TurretsMaxHp);
            Assert.AreEqual(scaledT1.TurretsMaxHp, scaledT1.TurretsHp);

            var lowFloor = new OrbitalBossPartsState();
            lowFloor.InitializeForTier(100);
            Assert.AreEqual(90, lowFloor.ShieldGenMaxHp);
            Assert.AreEqual(105, lowFloor.TurretsMaxHp);
        }

        [Test]
        public void PlayerHangarShipMaxHp_UnchangedByEnemyNerf()
        {
            var fighter = new HangarShipInstance
            {
                Role = CombatShipRole.InfantryFighter,
                UpgradeTier = 1
            };

            Assert.AreEqual(145, fighter.MaxHp);
        }
    }
}
