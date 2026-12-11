using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    public class MidEndgameProgressionBalanceTests
    {
        [Test]
        public void ProgressionCurve_MatchesAll4DifficultyBands_AndPrevents30DayGrindWall()
        {
            Assert.AreEqual(ProgressionDifficultyBand.Band1_Easy, ProgressionBalanceCurve.GetDifficultyBand(1));
            Assert.AreEqual(ProgressionDifficultyBand.Band1_Easy, ProgressionBalanceCurve.GetDifficultyBand(15));
            Assert.AreEqual(ProgressionDifficultyBand.Band2_Hard, ProgressionBalanceCurve.GetDifficultyBand(16));
            Assert.AreEqual(ProgressionDifficultyBand.Band2_Hard, ProgressionBalanceCurve.GetDifficultyBand(35));
            Assert.AreEqual(ProgressionDifficultyBand.Band3_VeryHard, ProgressionBalanceCurve.GetDifficultyBand(36));
            Assert.AreEqual(ProgressionDifficultyBand.Band3_VeryHard, ProgressionBalanceCurve.GetDifficultyBand(75));
            Assert.AreEqual(ProgressionDifficultyBand.Band4_Extreme, ProgressionBalanceCurve.GetDifficultyBand(76));
            Assert.AreEqual(ProgressionDifficultyBand.Band4_Extreme, ProgressionBalanceCurve.GetDifficultyBand(100));

            // 1. Estritamente monotônica de Lv. 1 até Lv. 100 e alinhada com ExperienceSystem
            int prevXp = 0;
            float prevBattles = 0f;
            for (int lv = 1; lv <= 100; lv++)
            {
                int xp = ProgressionBalanceCurve.XpRequiredForLevel(lv);
                Assert.AreEqual(xp, ExperienceSystem.XpForNextLevel(lv), $"ExperienceSystem deve usar ProgressionBalanceCurve no Lv.{lv}.");
                Assert.Greater(xp, prevXp, $"XP deve crescer estritamente no Lv.{lv}.");
                prevXp = xp;

                float battlesNeeded = ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(lv);
                Assert.GreaterOrEqual(battlesNeeded, prevBattles, $"Ritmo de batalhas não deve regredir no Lv.{lv}.");
                prevBattles = battlesNeeded;

                // Garantia anti-parede (nunca 30 dias para 1 nível!): teto <= 46 batalhas normais mesmo no Lv.100!
                Assert.LessOrEqual(battlesNeeded, ProgressionBalanceCurve.MaxAllowedNormalBattlesPerLevel,
                    $"Lv.{lv} estourou o teto justo de batalhas por nível ({battlesNeeded:0.0}).");
            }

            // 2. Checagem exata das 4 faixas de ritmo
            Assert.LessOrEqual(ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(15), 6.5f, "Até Lv.15 deve ser fluido/fácil.");
            Assert.GreaterOrEqual(ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(25), 9.0f);
            Assert.LessOrEqual(ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(35), 14.0f);
            Assert.GreaterOrEqual(ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(55), 20.0f);
            Assert.LessOrEqual(ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(75), 29.0f);
            Assert.GreaterOrEqual(ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(99), 40.0f);
            Assert.LessOrEqual(ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(99), 45.5f);
        }

        [Test]
        public void FourBands_CombatDifficultyScalesProgressively_AndRemainsFairForPreparedPlayers()
        {
            var p10 = ProgressionBalanceCurve.GetDifficultyProfile(10);
            var p25 = ProgressionBalanceCurve.GetDifficultyProfile(25);
            var p55 = ProgressionBalanceCurve.GetDifficultyProfile(55);
            var p90 = ProgressionBalanceCurve.GetDifficultyProfile(90);

            // Escala real de dificuldade entre as 4 faixas
            Assert.Greater(p25.EnemyHpMultiplier, p10.EnemyHpMultiplier);
            Assert.Greater(p55.EnemyHpMultiplier, p25.EnemyHpMultiplier);
            Assert.Greater(p90.EnemyHpMultiplier, p55.EnemyHpMultiplier);
            Assert.Greater(p90.EnemyAtkMultiplier, p55.EnemyAtkMultiplier);
            Assert.Greater(p55.EnemyAtkMultiplier, p25.EnemyAtkMultiplier);
            Assert.Greater(p25.EnemyAtkMultiplier, p10.EnemyAtkMultiplier);

            // Faixa 1 (Lv.10 Fácil): jogador preparado com tática vence mesmo com monstros +150% HP / +50% DEF
            var easyPrepared = ProgressionBalanceCurve.SimulateBandEncounter(10, preparedBuild: true, useTacticalSkillsAndPotions: true);
            Assert.IsTrue(easyPrepared.HeroWon, "Faixa 1 (Lv.10) deve ser vencível por jogador preparado com tática e poção.");

            // Faixa 2 (Lv.25 Difícil): preparado + tática vence com justiça
            var hardPrepared = ProgressionBalanceCurve.SimulateBandEncounter(25, preparedBuild: true, useTacticalSkillsAndPotions: true);
            Assert.IsTrue(hardPrepared.HeroWon, "Faixa 2 (Lv.25 Difícil) deve ser vencível por jogador preparado com tática e poção.");

            // Faixa 3 (Lv.55 Bem Difícil): despreparado/sem tática morre, mas preparado + tática vence!
            var veryHardSloppy = ProgressionBalanceCurve.SimulateBandEncounter(55, preparedBuild: false, useTacticalSkillsAndPotions: false);
            var veryHardPrepared = ProgressionBalanceCurve.SimulateBandEncounter(55, preparedBuild: true, useTacticalSkillsAndPotions: true);
            Assert.IsFalse(veryHardSloppy.HeroWon, "Faixa 3 (Lv.55 Bem Difícil) deve punir quem vai sub-equipado e sem tática!");
            Assert.IsTrue(veryHardPrepared.HeroWon, "Faixa 3 (Lv.55 Bem Difícil) deve ser justa e vencível para build preparada!");

            // Faixa 4 (Lv.90 Extremamente Difícil): despreparado cai rápido, mas build endgame T6 +9/+11 + gemas + tática vence!
            var extremeSloppy = ProgressionBalanceCurve.SimulateBandEncounter(90, preparedBuild: false, useTacticalSkillsAndPotions: false);
            var extremePrepared = ProgressionBalanceCurve.SimulateBandEncounter(90, preparedBuild: true, useTacticalSkillsAndPotions: true);
            Assert.IsFalse(extremeSloppy.HeroWon, "Faixa 4 (Lv.90 Extremamente Difícil) deve esmagar builds despreparadas!");
            Assert.IsTrue(extremePrepared.HeroWon, "Faixa 4 (Lv.90 Extremamente Difícil) deve ser vencível com maestria e build endgame!");
        }

        [Test]
        public void AwardExperience_RespectsLevel100Cap_AndCreatesBalancedMidEndgameEnemies()
        {
            var hero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(99);
            int xpFor100 = ExperienceSystem.XpForNextLevel(99);
            ExperienceSystem.AwardExperience(hero, xpFor100 * 5, 500);
            Assert.AreEqual(ProgressionBalanceCurve.MaxHeroLevel, hero.Level, "Nível máximo oficial deve respeitar o teto Lv. 100.");

            var mobLv25 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(25, isMiniBoss: false);
            var mobLv60 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(60, isMiniBoss: false);
            var mobLv95 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(95, isMiniBoss: true);

            Assert.Greater(mobLv60.BaseMaxHp, mobLv25.BaseMaxHp);
            Assert.Greater(mobLv95.BaseMaxHp, mobLv60.BaseMaxHp * 2);
            Assert.Greater(mobLv95.BaseAtk, mobLv60.BaseAtk);
        }
    }
}
