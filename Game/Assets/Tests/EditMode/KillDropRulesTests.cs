using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests
{
    /// <summary>Drop por abate: todo personagem que mata gera drop; chance = taxa base × Sorte de quem matou.</summary>
    public sealed class KillDropRulesTests
    {
        private const string Species = "khardun_scout_weak";
        private const int Trials = 4000;

        private static CombatUnitState Unit(string id, bool player = true, int dharma = CombatUnitState.BaseAttributeBaseline)
            => new CombatUnitState { UnitId = id, Name = id, IsPlayerTeam = player, Level = 5, Dharma = dharma };

        private static int CountAnyDrop(CombatUnitState killer, CombatUnitState leader, int seed)
        {
            var rng = new Random(seed);
            int hits = 0;
            for (int i = 0; i < Trials; i++)
                if (KillDropRules.Roll(Species, rng, killer, leader, 1, null).Count > 0) hits++;
            return hits;
        }

        [Test]
        public void EveryPlayerTeamKiller_GeneratesDrops_NotOnlyTheHero()
        {
            var hero = Unit("hero");
            var valerius = Unit("valerius_korr");
            var aurelia = Unit("aurelia_solis");
            foreach (var killer in new[] { hero, valerius, aurelia })
            {
                Assert.IsTrue(KillDropRules.CanGenerateDrops(killer), killer.UnitId);
                Assert.Greater(CountAnyDrop(killer, hero, 7), Trials / 2, killer.UnitId + " deve dropar como o herói");
            }
        }

        [Test]
        public void NoKiller_FallsBackToLeader_AndStillDrops()
        {
            var hero = Unit("hero");
            Assert.IsTrue(KillDropRules.CanGenerateDrops(null));
            Assert.Greater(CountAnyDrop(null, hero, 9), Trials / 2);
            Assert.AreSame(hero, KillDropRules.ResolveCredited(null, hero));
        }

        [Test]
        public void EnemyKiller_GeneratesNoPlayerDrops()
        {
            var foe = Unit("foe", player: false);
            Assert.IsFalse(KillDropRules.CanGenerateDrops(foe));
            Assert.AreEqual(0, CountAnyDrop(foe, Unit("hero"), 3));
        }

        [Test]
        public void Luck_IsTheKillersOwn_NotTheLeaders()
        {
            var luckyHero = Unit("hero", dharma: CombatUnitState.BaseAttributeBaseline + 300); // +30%
            var plainAlly = Unit("valerius_korr");
            Assert.Greater(KillDropRules.ResolveLuckMultiplier(luckyHero, plainAlly), 1.25f);
            Assert.AreEqual(1f, KillDropRules.ResolveLuckMultiplier(plainAlly, luckyHero), 0.0001f, "Sorte do aliado que matou, não a do herói");
            Assert.AreEqual(KillDropRules.ResolveLuckMultiplier(luckyHero, null), KillDropRules.ResolveLuckMultiplier(null, luckyHero), 0.0001f);
        }

        [Test]
        public void EffectiveChance_IsBaseTimesLuck_ClampedAndNeverBelowBase()
        {
            Assert.AreEqual(0.20, KillDropRules.EffectiveChance(0.20f, 1f, MonsterCombatRank.Soldier), 1e-6);
            Assert.AreEqual(0.26, KillDropRules.EffectiveChance(0.20f, 1.30f, MonsterCombatRank.Soldier), 1e-6);
            Assert.AreEqual(1.0, KillDropRules.EffectiveChance(0.80f, 3f, MonsterCombatRank.UniqueBoss), 1e-6, "teto em 100%");
            Assert.AreEqual(0.0, KillDropRules.EffectiveChance(0f, 3f, MonsterCombatRank.General), 1e-6);
            Assert.AreEqual(1f, KillDropRules.ResolveLuckMultiplier(Unit("x", dharma: 0), null), 1e-6, "Sorte nunca reduz a taxa base");
            Assert.AreEqual(KillDropRules.MaxLuckMultiplier, KillDropRules.ResolveLuckMultiplier(Unit("x", dharma: 100000), null), 1e-6);
        }

        [Test]
        public void RankMultiplier_StaysPartOfTheSameFormula()
        {
            float soldier = KillDropRules.ComputeChanceMultiplier(1f, MonsterCombatRank.Soldier);
            float general = KillDropRules.ComputeChanceMultiplier(1f, MonsterCombatRank.General);
            float boss = KillDropRules.ComputeChanceMultiplier(1f, MonsterCombatRank.UniqueBoss);
            Assert.AreEqual(1f, soldier, 1e-6);
            Assert.Greater(general, soldier);
            Assert.Greater(boss, general);
        }

        [Test]
        public void HigherLuckKiller_DropsAtLeastAsOftenAsLowLuck()
        {
            var low = Unit("a");
            var high = Unit("b", dharma: CombatUnitState.BaseAttributeBaseline + 900);
            int lowHits = 0, highHits = 0;
            var r1 = new Random(11); var r2 = new Random(11);
            for (int i = 0; i < Trials; i++)
            {
                lowHits += KillDropRules.Roll("khardun_scout_strong", r1, low, null, 1, null).Count;
                highHits += KillDropRules.Roll("khardun_scout_strong", r2, high, null, 1, null).Count;
            }
            Assert.GreaterOrEqual(highHits, lowHits);
        }
    }
}
