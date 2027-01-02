using System;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression guards for global balance adjustments:
    /// monster/boss HP scale (3.0x), player-exclusive attack speed (0.75x with monsters unchanged at 1.5x),
    /// Jackpot Goblin spawn rate (0.002f) and scaled HP, and XP progression curve (3.5x).
    /// Zero UnityEngine dependency so this suite runs inside PureCoreEditMode.dll.
    /// </summary>
    public sealed class BalanceAdjustmentGuardTests
    {
        private const float FloatDelta = 0.0001f;

        [Test]
        public void GlobalMonsterHpMultipliers_MatchThreeTimesScale()
        {
            Assert.AreEqual(3.0f, ProgressionBalanceCurve.MonsterHpScaleMultiplier, FloatDelta);
            Assert.AreEqual(7.50f, CombatEarlyGameBalanceSystem.GlobalMonsterHpMultiplier, FloatDelta);
        }

        [Test]
        public void MonsterAndBossCatalogs_ApplyThreeTimesHpScalingExactly()
        {
            // DriveMonsterPackCatalog: min raw literal 1350f (dm_060_cao_ciber), mid 12350f (dm_029_tartaruga_mordedora), max 19400f (dm_077_dragao_brasa)
            Assert.AreEqual(100, DriveMonsterPackCatalog.AllMonsters.Count);
            DriveMonsterDef cyberHound = DriveMonsterPackCatalog.FindById("dm_060_cao_ciber");
            DriveMonsterDef snappingTurtle = DriveMonsterPackCatalog.FindById("dm_029_tartaruga_mordedora");
            DriveMonsterDef emberDragon = DriveMonsterPackCatalog.FindById("dm_077_dragao_brasa");
            Assert.IsNotNull(cyberHound);
            Assert.IsNotNull(snappingTurtle);
            Assert.IsNotNull(emberDragon);
            Assert.AreEqual(4050f, cyberHound.MaxHp, FloatDelta);
            Assert.AreEqual(37050f, snappingTurtle.MaxHp, FloatDelta);
            Assert.AreEqual(58200f, emberDragon.MaxHp, FloatDelta);
            for (int i = 0; i < DriveMonsterPackCatalog.AllMonsters.Count; i++)
            {
                Assert.GreaterOrEqual(DriveMonsterPackCatalog.AllMonsters[i].MaxHp, 4050f,
                    $"DriveMonster {DriveMonsterPackCatalog.AllMonsters[i].MonsterId} HP fell below 3x floor");
            }

            // DriveBossPackCatalog: raw literal 72000f (db_110_capitao_nevoa), min raw literal 14500f
            Assert.AreEqual(19, DriveBossPackCatalog.AllBosses.Count);
            DriveBossDef mistCaptain = DriveBossPackCatalog.FindById(DriveBossPackCatalog.IdCapitaoNevoa);
            Assert.IsNotNull(mistCaptain);
            Assert.AreEqual(216000f, mistCaptain.MaxHp, FloatDelta);
            for (int i = 0; i < DriveBossPackCatalog.AllBosses.Count; i++)
            {
                Assert.GreaterOrEqual(DriveBossPackCatalog.AllBosses[i].MaxHp, 43500f,
                    $"DriveBoss {DriveBossPackCatalog.AllBosses[i].BossId} HP fell below 3x floor");
            }

            // PlanetaryMonsterCatalog: raw literal 1180f (pm_sapo_caldeira), min raw literal 1050f
            Assert.AreEqual(60, PlanetaryMonsterCatalog.AllSpecies.Count);
            PlanetaryMonsterSpeciesDef calderaToad = PlanetaryMonsterCatalog.GetSpecies("pm_sapo_caldeira");
            Assert.IsNotNull(calderaToad);
            Assert.AreEqual(3540f, calderaToad.MaxHp, FloatDelta);
            for (int i = 0; i < PlanetaryMonsterCatalog.AllSpecies.Count; i++)
            {
                Assert.GreaterOrEqual(PlanetaryMonsterCatalog.AllSpecies[i].MaxHp, 3150f,
                    $"PlanetaryMonster {PlanetaryMonsterCatalog.AllSpecies[i].SpeciesId} HP fell below 3x floor");
            }

            // StrategicMiniBossCatalog: UniqueBoss curve (Lv.5 = 1544f mb_devorador_fauces; Lv.3 floor = 848f mb_cerbero_ossario)
            Assert.AreEqual(5, StrategicMiniBossCatalog.AllCenarioAMiniBosses.Count);
            StrategicMiniBossPlacementDef devourer = StrategicMiniBossCatalog.GetBySpeciesId(StrategicMiniBossCatalog.IdDevoradorFauces);
            Assert.IsNotNull(devourer);
            Assert.IsNotNull(devourer.Species);
            Assert.AreEqual(1544f, devourer.Species.MaxHp, FloatDelta);
            for (int i = 0; i < StrategicMiniBossCatalog.AllCenarioAMiniBosses.Count; i++)
            {
                StrategicMiniBossPlacementDef placement = StrategicMiniBossCatalog.AllCenarioAMiniBosses[i];
                Assert.IsNotNull(placement.Species);
                Assert.GreaterOrEqual(placement.Species.MaxHp, 848f,
                    $"StrategicMiniBoss {placement.SpeciesId} HP fell below UniqueBoss Lv.3 floor");
            }

            // SpaceMonsterCatalog: raw literal 1650f (sm_alien_fish), which is also min raw literal
            Assert.AreEqual(11, SpaceMonsterCatalog.AllSpecies.Count);
            SpaceMonsterSpeciesDef angler = SpaceMonsterCatalog.GetSpecies("sm_alien_fish");
            Assert.IsNotNull(angler);
            Assert.AreEqual(4950f, angler.MaxHp, FloatDelta);
            for (int i = 0; i < SpaceMonsterCatalog.AllSpecies.Count; i++)
            {
                Assert.GreaterOrEqual(SpaceMonsterCatalog.AllSpecies[i].MaxHp, 4950f,
                    $"SpaceMonster {SpaceMonsterCatalog.AllSpecies[i].SpeciesId} HP fell below 3x floor");
            }
        }

        [Test]
        public void VaelMoraEncountersAndBosses_UseThreeTimesDefaultMaxHp()
        {
            Assert.AreEqual(105000, VaelBossFight.BaseMaxHp);
            var vaelFight = new VaelBossFight(VaelArenaGeometry.Default(new VmVec2(0f, 0f)));
            Assert.AreEqual(105000, vaelFight.MaxHp);

            Assert.AreEqual(39000, CrystalGuardianFight.BaseMaxHp);
            Assert.AreEqual(900, CrystalGuardianFight.ShieldMaxValue);
            Assert.AreEqual(39000, new CrystalGuardianFight(null).MaxHp);

            Assert.AreEqual(39000, new GiantTreeEncounter().MaxHp);
            Assert.AreEqual(48000, new CosmicSlimeEncounter().MaxHp);
            Assert.AreEqual(81000, new SerpentBossFight().MaxHp);
            Assert.AreEqual(81000, new CosmicSerpentFight().MaxHp);
            Assert.AreEqual(162000, new CosmicSerpentFight(rematch: true).MaxHp);
            Assert.AreEqual(67500, new GlobKingFight().MaxHp);
        }

        [Test]
        public void AttackSpeedTuning_SlowsOnlyPlayersAndLeavesMonstersUnchanged()
        {
            Assert.AreEqual(1.5f, CombatTuning.BaseAttackSpeedMultiplier, FloatDelta);
            Assert.AreEqual(0.75f, CombatTuning.PlayerAttackSpeedMultiplier, FloatDelta);
            Assert.AreEqual(2.0f / 0.75f, CombatTuning.PlayerAdjustedSeconds(2.0f), FloatDelta);
            Assert.AreEqual(0.75f, CombatTuning.PlayerAdjustedPlayback(1.0f), FloatDelta);

            Assert.AreEqual((1.5f * 0.75f) / 2.20f, AttackSpeedRules.BaseAttacksPerSecond, FloatDelta);
            Assert.AreEqual(0.1875f, CombatEarlyGameBalanceSystem.GlobalHeroAttackSpeedMultiplier, FloatDelta);
            Assert.AreEqual(4.00f / 0.75f, CombatEarlyGameBalanceSystem.GlobalHeroAttackIntervalMultiplier, FloatDelta);

            // Monsters stay anchored strictly to BaseAttackSpeedMultiplier (1.5f)
            Assert.AreEqual(1.9f * 1.5f, MonsterAttackRules.CommonCrabAttackRate, FloatDelta);
            Assert.AreEqual(2.2f * 1.5f, MonsterAttackRules.CommonCrabComboRate, FloatDelta);
            Assert.AreEqual(0.95f / 1.5f, MonsterAttackRules.RegularAttackIntervalSeconds, FloatDelta);
        }

        [Test]
        public void JackpotGoblinRules_HalvedSpawnChanceAndThreeTimesHp()
        {
            Assert.AreEqual(0.002f, JackpotGoblinRules.SpawnChancePerCheck, 0.00001f);
            Assert.AreEqual(3600.0f, JackpotGoblinRules.MinSpawnCooldownSeconds, FloatDelta);
            Assert.AreEqual(666, JackpotGoblinRules.ComputeMaxHpForLevel(1));
            Assert.AreEqual(1422, JackpotGoblinRules.ComputeMaxHpForLevel(7));
        }

        [Test]
        public void XpProgressionCurve_AppliesThreePointFiveMultiplierMonotonically()
        {
            Assert.AreEqual(3.5f, ProgressionBalanceCurve.XpRequirementMultiplier, FloatDelta);
            Assert.AreEqual(315, ProgressionBalanceCurve.XpRequiredForLevel(1));
            Assert.AreEqual(1085, ProgressionBalanceCurve.XpRequiredForLevel(2));
            Assert.AreEqual(2380, ProgressionBalanceCurve.XpRequiredForLevel(3));

            int prev = 0;
            for (int lv = 1; lv <= 100; lv++)
            {
                int current = ProgressionBalanceCurve.XpRequiredForLevel(lv);
                Assert.Greater(current, prev, $"XpRequiredForLevel must be strictly monotonic at Lv.{lv}");
                prev = current;
            }

            int[] sampledLevels = { 10, 25, 50, 75, 99, 100 };
            for (int i = 0; i < sampledLevels.Length; i++)
            {
                int lv = sampledLevels[i];
                int battleXp = ProgressionBalanceCurve.ComputeNormalEnemyKillXp(lv) * ProgressionBalanceCurve.NormalBattleEnemyCount;
                float targetBattles = ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(lv);
                int baseReq = Math.Max(750, (int)Math.Round(battleXp * targetBattles));
                int expected = Math.Max(1, (int)Math.Round(baseReq * 3.5f));
                Assert.AreEqual(expected, ProgressionBalanceCurve.XpRequiredForLevel(lv),
                    $"XpRequiredForLevel({lv}) drifted from Round(baseReq * 3.5f)");
            }
        }
    }
}
