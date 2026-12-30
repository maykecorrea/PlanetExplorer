using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;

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

            // Faixa 1 (Lv.10 Fácil): jogador preparado com tática vence mesmo com monstros +200% HP (3.0x) na curva unificada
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

        [Test]
        public void UnifiedEnemyCurve_IsStrictlyMonotonicLv1To105_HitsArpgTtkBands_AndScalesJpAndRewards()
        {
            float heroAttackInterval = 2.20f / (CombatTuning.BaseAttackSpeedMultiplier * CombatTuning.PlayerAttackSpeedMultiplier);
            const float arpgRotationMult = 1.40f;

            var ranks = new[] { MonsterCombatRank.Soldier, MonsterCombatRank.General, MonsterCombatRank.UniqueBoss };
            for (int r = 0; r < ranks.Length; r++)
            {
                var rank = ranks[r];
                var profile = CombatEarlyGameBalanceSystem.GetRankCombatProfile(rank);

                int prevHp = 0, prevAtk = 0, prevMag = 0, prevDef = 0, prevMDef = 0, prevXp = 0, prevSov = 0;
                int prevJp = 0, prevDust = 0;

                for (int lv = 1; lv <= 105; lv++)
                {
                    var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, rank);
                    var legacySnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(
                        lv,
                        isBoss: rank == MonsterCombatRank.UniqueBoss,
                        isElite: rank == MonsterCombatRank.General);

                    Assert.AreEqual(rank, snap.Rank);
                    Assert.AreEqual(snap.MaxHp, legacySnap.MaxHp, $"Sobrecarga legada bool deve bater com Rank no Lv.{lv} ({rank}).");
                    Assert.AreEqual(snap.JobPointsReward, legacySnap.JobPointsReward);
                    Assert.AreEqual(snap.JobPointsReward, snap.JpReward, "Alias JpReward deve espelhar JobPointsReward.");

                    int expectedJp = Math.Max(15, (int)Math.Round(12.0 + lv * 1.8 * profile.XpMultiplier));
                    Assert.AreEqual(expectedJp, snap.JobPointsReward, $"JP canônico divergente no Lv.{lv} ({rank}).");
                    Assert.AreEqual(expectedJp, ProgressionBalanceCurve.ComputeEnemyKillJobPoints(lv, rank));

                    // Monotonicidade estrita Lv.1 → 105 (elimina o degrau Lv.10 → 11 e Lv.10 → 15!)
                    Assert.Greater(snap.MaxHp, prevHp, $"HP deve crescer estritamente no Lv.{lv} ({rank}).");
                    Assert.Greater(snap.Atk, prevAtk, $"ATK deve crescer estritamente no Lv.{lv} ({rank}).");
                    Assert.Greater(snap.Mag, prevMag, $"MAG deve crescer estritamente no Lv.{lv} ({rank}).");
                    Assert.Greater(snap.Def, prevDef, $"DEF deve crescer estritamente no Lv.{lv} ({rank}).");
                    Assert.Greater(snap.MDef, prevMDef, $"MDEF deve crescer estritamente no Lv.{lv} ({rank}).");
                    Assert.Greater(snap.XpReward, prevXp, $"XP deve crescer estritamente no Lv.{lv} ({rank}).");
                    Assert.Greater(snap.SovereignsReward, prevSov, $"SOB deve crescer estritamente no Lv.{lv} ({rank}).");
                    Assert.GreaterOrEqual(snap.JobPointsReward, prevJp, $"JP não pode regredir no Lv.{lv} ({rank}).");
                    Assert.GreaterOrEqual(snap.CrystalDustReward, prevDust, $"CrystalDust não pode regredir no Lv.{lv} ({rank}).");
                    Assert.GreaterOrEqual(snap.CrystalDustReward, 1);

                    prevHp = snap.MaxHp;
                    prevAtk = snap.Atk;
                    prevMag = snap.Mag;
                    prevDef = snap.Def;
                    prevMDef = snap.MDef;
                    prevXp = snap.XpReward;
                    prevSov = snap.SovereignsReward;
                    prevJp = snap.JobPointsReward;
                    prevDust = snap.CrystalDustReward;

                    if (rank == MonsterCombatRank.Soldier)
                    {
                        var unit = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(lv, isMiniBoss: false);
                        Assert.AreEqual(snap.MaxHp, unit.BaseMaxHp, $"CreateBalancedEnemyForLevel(Soldier) deve delegar à curva unificada no Lv.{lv}.");
                        Assert.AreEqual(snap.Atk, unit.BaseAtk);
                        Assert.AreEqual(snap.Mag, unit.BaseMag);
                        Assert.AreEqual(snap.Def, unit.BaseDef);
                    }
                    else if (rank == MonsterCombatRank.General)
                    {
                        var unit = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(lv, isMiniBoss: true);
                        Assert.AreEqual(snap.MaxHp, unit.BaseMaxHp, $"CreateBalancedEnemyForLevel(General) deve delegar à curva unificada no Lv.{lv}.");
                    }
                }
            }

            // Proporções General (~2.2x) e Boss (~6-10x) + janelas oficiais de TTK ARPG escaladas por HP/AS em todos os 100 níveis (Lv.1..100)
            float ttkScale = ProgressionBalanceCurve.MonsterHpScaleMultiplier / CombatTuning.PlayerAttackSpeedMultiplier;
            float band1Min = 6.0f * ttkScale, band1Max = 14.0f * ttkScale;
            float band2Min = 10.0f * ttkScale, band2Max = 18.0f * ttkScale;
            float band3Min = 14.0f * ttkScale, band3Max = 24.0f * ttkScale;
            float band4Min = 18.0f * ttkScale, band4Max = 30.0f * ttkScale;
            for (int lv = 1; lv <= 100; lv++)
            {
                var soldier = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, MonsterCombatRank.Soldier);
                var general = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, MonsterCombatRank.General);
                var boss = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, MonsterCombatRank.UniqueBoss);

                Assert.Greater(general.MaxHp, soldier.MaxHp);
                Assert.Greater(boss.MaxHp, general.MaxHp);
                float genRatio = general.MaxHp / (float)soldier.MaxHp;
                float bossRatio = boss.MaxHp / (float)soldier.MaxHp;
                Assert.That(genRatio, Is.InRange(2.05f, 2.35f), $"Razão General/Soldado HP fora de ~2.2x no Lv.{lv}: {genRatio:0.00}");
                Assert.That(bossRatio, Is.InRange(6.0f, 10.0f), $"Razão Boss/Soldado HP fora de 6–10x no Lv.{lv}: {bossRatio:0.00}");

                var hero = ProgressionBalanceCurve.CreateBenchmarkHeroForLevel(lv, preparedBuild: true);
                int hit = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(lv, lv, hero.BaseAtk, soldier.Def);
                float ttk = (soldier.MaxHp / (hit * arpgRotationMult)) * heroAttackInterval;

                if (lv <= 15)
                    Assert.That(ttk, Is.InRange(band1Min, band1Max), $"Faixa 1 TTK fora de {band1Min:0}–{band1Max:0}s no Lv.{lv}: {ttk:0.00}s");
                else if (lv <= 35)
                    Assert.That(ttk, Is.InRange(band2Min, band2Max), $"Faixa 2 TTK fora de {band2Min:0}–{band2Max:0}s no Lv.{lv}: {ttk:0.00}s");
                else if (lv <= 75)
                    Assert.That(ttk, Is.InRange(band3Min, band3Max), $"Faixa 3 TTK fora de {band3Min:0}–{band3Max:0}s no Lv.{lv}: {ttk:0.00}s");
                else
                    Assert.That(ttk, Is.InRange(band4Min, band4Max), $"Faixa 4 TTK fora de {band4Min:0}–{band4Max:0}s no Lv.{lv}: {ttk:0.00}s");
            }

            // M3a FIX-6: casts inválidos de MonsterCombatRank normalizam de forma limpa para MonsterCombatRank.Soldier
            var invalidHigh = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(10, (MonsterCombatRank)99);
            var invalidLow = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(10, (MonsterCombatRank)(-1));
            var soldierLv10 = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(10, MonsterCombatRank.Soldier);
            Assert.AreEqual(MonsterCombatRank.Soldier, invalidHigh.Rank);
            Assert.AreEqual(MonsterCombatRank.Soldier, invalidLow.Rank);
            Assert.IsFalse(invalidHigh.IsBoss);
            Assert.IsFalse(invalidHigh.IsElite);
            Assert.IsFalse(invalidLow.IsBoss);
            Assert.IsFalse(invalidLow.IsElite);
            Assert.AreEqual(soldierLv10.MaxHp, invalidHigh.MaxHp);
            Assert.AreEqual(soldierLv10.MaxHp, invalidLow.MaxHp);
        }
    }
}
