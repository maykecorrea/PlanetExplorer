using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public class LevelGapRewardPolicyTests
    {
        [Test]
        public void Constant_LevelGapNoReward_IsTwo()
        {
            Assert.AreEqual(2, LevelGapRewardPolicy.LevelGapNoReward);
            Assert.AreEqual("Sem recompensa", LevelGapRewardPolicy.NoRewardFloatingText);
        }

        [Test]
        public void CommonAndElite_Gaps0And1_StillGrantRewards()
        {
            // Jogador 5, monstro 5 (gap 0) e monstro 4 (gap 1): recompensa normal.
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(5, 5, false));
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(5, 4, false));
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(5, 5, MonsterCombatRank.Soldier));
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(5, 4, MonsterCombatRank.General));
            Assert.IsFalse(LevelGapRewardPolicy.ShouldGrayOutLevel(5, 5, false));
            Assert.IsFalse(LevelGapRewardPolicy.ShouldGrayOutLevel(5, 4, MonsterCombatRank.General));
        }

        [Test]
        public void CommonAndElite_Gaps2And3_GrantNothing()
        {
            // Jogador 5, monstro 3 (gap 2) e monstro 2 (gap 3): zero recompensa.
            Assert.IsFalse(LevelGapRewardPolicy.GrantsKillRewards(5, 3, false));
            Assert.IsFalse(LevelGapRewardPolicy.GrantsKillRewards(5, 2, false));
            Assert.IsFalse(LevelGapRewardPolicy.GrantsKillRewards(5, 3, MonsterCombatRank.Soldier));
            Assert.IsFalse(LevelGapRewardPolicy.GrantsKillRewards(5, 2, MonsterCombatRank.General));
            Assert.IsTrue(LevelGapRewardPolicy.ShouldGrayOutLevel(5, 3, false));
            Assert.IsTrue(LevelGapRewardPolicy.ShouldGrayOutLevel(5, 2, MonsterCombatRank.General));
        }

        [Test]
        public void GapTable_CoversExactThresholds_AtSeveralLevels()
        {
            // player, monster, expected grant for common/elite
            var rows = new[]
            {
                (player: 1, monster: 1, grant: true),  // gap 0
                (player: 2, monster: 1, grant: true),  // gap 1
                (player: 3, monster: 1, grant: false), // gap 2
                (player: 4, monster: 1, grant: false), // gap 3
                (player: 8, monster: 8, grant: true),
                (player: 8, monster: 7, grant: true),
                (player: 8, monster: 6, grant: false),
                (player: 8, monster: 5, grant: false)
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                Assert.AreEqual(r.grant, LevelGapRewardPolicy.GrantsKillRewards(r.player, r.monster, false),
                    $"comum gap {r.player - r.monster} (Lv.{r.player} vs Lv.{r.monster})");
                Assert.AreEqual(r.grant, LevelGapRewardPolicy.GrantsKillRewards(r.player, r.monster, MonsterCombatRank.General),
                    $"elite gap {r.player - r.monster} (Lv.{r.player} vs Lv.{r.monster})");
                Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(r.player, r.monster, MonsterCombatRank.UniqueBoss),
                    "boss nunca entra no corte");
            }
        }

        [Test]
        public void Boss_UniqueBoss_AlwaysGrantsRewards_EvenAtGaps2And3()
        {
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(10, 8, true));
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(10, 7, true));
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(10, 8, MonsterCombatRank.UniqueBoss));
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(10, 7, MonsterCombatRank.UniqueBoss));
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(10, 1, isBoss: true, rank: MonsterCombatRank.Soldier));
            Assert.IsFalse(LevelGapRewardPolicy.ShouldGrayOutLevel(10, 7, true));
            Assert.IsFalse(LevelGapRewardPolicy.ShouldGrayOutLevel(10, 7, MonsterCombatRank.UniqueBoss));
        }

        [Test]
        public void PlayerBelowMonster_AlwaysGrantsRewards()
        {
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(1, 5, false));
            Assert.IsTrue(LevelGapRewardPolicy.GrantsKillRewards(3, 5, MonsterCombatRank.General));
        }

        [Test]
        public void FormatNameplate_GraysOnlyTheLevel_WhenNoReward()
        {
            Assert.AreEqual("Caranguejo · Nv.3", LevelGapRewardPolicy.FormatNameplate("Caranguejo", 3, grayLevel: false));
            string gray = LevelGapRewardPolicy.FormatNameplate("Caranguejo", 3, grayLevel: true);
            Assert.AreEqual($"Caranguejo · <color=#{LevelGapRewardPolicy.GrayLevelRichTextHex}>Nv.3</color>", gray);
            Assert.That(gray, Does.Contain("Nv.3"));
            Assert.That(gray, Does.Contain("<color="));
        }

        [Test]
        public void ResolvePlayerLevel_UsesFirstPlayerTeamMember()
        {
            var squad = new System.Collections.Generic.List<CombatUnitState>
            {
                new CombatUnitState { Name = "Hero", IsPlayerTeam = true, Level = 7 },
                new CombatUnitState { Name = "Ally", IsPlayerTeam = true, Level = 12 }
            };
            Assert.AreEqual(7, LevelGapRewardPolicy.ResolvePlayerLevel(squad));
            Assert.AreEqual(7, LevelGapRewardPolicy.ResolvePlayerLevel(squad[0]));
            Assert.AreEqual(1, LevelGapRewardPolicy.ResolvePlayerLevel((CombatUnitState)null));
        }

        [Test]
        public void TacticalKill_Soldier_AwardsXpOnlyWhenGapBelowTwo()
        {
            AssertXpOnSoldierKill(playerLevel: 5, monsterLevel: 5, expectXp: true); // gap 0
            AssertXpOnSoldierKill(playerLevel: 5, monsterLevel: 4, expectXp: true); // gap 1
            AssertXpOnSoldierKill(playerLevel: 5, monsterLevel: 3, expectXp: false); // gap 2
            AssertXpOnSoldierKill(playerLevel: 5, monsterLevel: 2, expectXp: false); // gap 3
        }

        [Test]
        public void TacticalKill_UniqueBoss_AwardsXp_AtGapThree()
        {
            var session = new GameSession(8801);
            var grid = session.ActiveGrid;
            grid.EnsureChunk(0, 0);
            var hero = session.PlayerSquad[0];
            hero.Level = 10;
            hero.Experience = 0;
            hero.Position = new TileCoord(0, 0);
            hero.ChargeTime = 100f;
            hero.CurrentHp = Math.Max(hero.CurrentHp, 200);
            hero.BaseMaxHp = Math.Max(hero.BaseMaxHp, 200);

            var boss = MonsterCatalog.SpawnMonster("boss_colosso", "khardun_crust_devourer", 7, new TileCoord(0, 1));
            Assert.AreEqual(MonsterCombatRank.UniqueBoss, MonsterBestiaryCodex.GetMonster(boss.MonsterSpeciesId).Rank);
            boss.BaseMaxHp = 1;
            boss.CurrentHp = 1;

            var combat = new TacticalCombatEngine(grid, new Random(8801));
            combat.StartEncounter(new[] { hero, boss });
            // StartEncounter zera o CT do time do jogador para 65%.
            hero.ChargeTime = 100f;
            hero.CurrentHp = Math.Max(hero.CurrentHp, 200);
            hero.CurrentMp = Math.Max(hero.CurrentMp, 20);
            boss.BaseMaxHp = 1;
            boss.CurrentHp = 1;
            var hits = combat.ExecuteSkill(hero, "skill_basic_strike", boss.Position, out string reason);
            Assert.IsTrue(hits.Count > 0 && hits[0].TargetDefeated, "O boss de 1 HP deve cair no golpe básico. " + reason);
            Assert.Greater(hero.Experience, 0, "Boss UniqueBoss continua dando XP mesmo com gap 3.");
        }

        [Test]
        public void TacticalVictory_CutsGoldAndDust_WhenPlayerIsTwoLevelsAbove_ButStoryBossStillPays()
        {
            // Controle: gap 0 ainda paga ouro e pó (prova que o Tick fecha a vitória neste caminho).
            var farmPay = new GameSession(8804);
            var startedPay = farmPay.StartTacticalSkirmish();
            Assert.IsTrue(startedPay.Ok, startedPay.Message);
            // A 2ª chamada falharia porque já está em combate; o Ok acima já iniciou.
            int payGold = farmPay.Inventory.Gold;
            int payDust = farmPay.CrystalDust;
            int heroLv = farmPay.PlayerSquad[0].Level;
            foreach (var u in farmPay.Combat.Units)
            {
                if (u.IsPlayerTeam) continue;
                u.Level = heroLv; // gap 0
                u.CurrentHp = 0;
                u.IsDowned = true;
            }
            farmPay.Tick(0.1f);
            Assert.AreEqual(GameModeState.FarmAndExplore, farmPay.CurrentMode);
            Assert.Greater(farmPay.Inventory.Gold, payGold, "Gap 0 deve pagar Soberanos na vitória tática.");
            Assert.Greater(farmPay.CrystalDust, payDust, "Gap 0 deve pagar Pó de Cristal na vitória tática.");

            // Corte: gap 2 zera ouro e pó, independente da fórmula de nível da escaramuça.
            var farm = new GameSession(8802);
            var started = farm.StartTacticalSkirmish();
            Assert.IsTrue(started.Ok, started.Message);
            int goldBefore = farm.Inventory.Gold;
            int dustBefore = farm.CrystalDust;
            farm.PlayerSquad[0].Level = 5;
            foreach (var u in farm.Combat.Units)
            {
                if (u.IsPlayerTeam) continue;
                u.Level = 3; // gap 2
                u.CurrentHp = 0;
                u.IsDowned = true;
            }
            farm.Tick(0.1f);
            Assert.AreEqual(GameModeState.FarmAndExplore, farm.CurrentMode);
            Assert.AreEqual(goldBefore, farm.Inventory.Gold, "Escaramuça comum com gap >= 2 não deve pagar Soberanos.");
            Assert.AreEqual(dustBefore, farm.CrystalDust, "Escaramuça comum com gap >= 2 não deve pagar Pó de Cristal.");

            // História: o encontro inteiro fica de fora do corte, mesmo com herói bem acima.
            var story = new GameSession(8803);
            story.PlayerSquad[0].Level = 20;
            int storyGold = story.Inventory.Gold;
            int storyDust = story.CrystalDust;
            Assert.IsTrue(story.StartStoryBossEncounter().Ok);
            foreach (var u in story.Combat.Units)
            {
                if (u.IsPlayerTeam) continue;
                u.CurrentHp = 0;
                u.IsDowned = true;
            }
            story.Tick(0.1f);
            Assert.AreEqual(GameModeState.FarmAndExplore, story.CurrentMode);
            Assert.Greater(story.Inventory.Gold, storyGold, "Recompensa de história/chefe não entra no corte de gap.");
            Assert.Greater(story.CrystalDust, storyDust, "Pó de Cristal da história/chefe não entra no corte de gap.");
        }

        private static void AssertXpOnSoldierKill(int playerLevel, int monsterLevel, bool expectXp)
        {
            var session = new GameSession(9000 + playerLevel * 10 + monsterLevel);
            var grid = session.ActiveGrid;
            grid.EnsureChunk(0, 0);
            var hero = session.PlayerSquad[0];
            hero.Level = playerLevel;
            hero.Experience = 0;
            hero.Position = new TileCoord(0, 0);
            hero.ChargeTime = 100f;
            hero.CurrentHp = Math.Max(hero.CurrentHp, 200);
            hero.BaseMaxHp = Math.Max(hero.BaseMaxHp, 200);

            var foe = MonsterCatalog.SpawnMonster("fodder", "slime_sprout", monsterLevel, new TileCoord(0, 1));
            foe.BaseMaxHp = 1;
            foe.CurrentHp = 1;

            var combat = new TacticalCombatEngine(grid, new Random(17));
            combat.StartEncounter(new[] { hero, foe });
            hero.ChargeTime = 100f;
            hero.CurrentHp = Math.Max(hero.CurrentHp, 200);
            hero.CurrentMp = Math.Max(hero.CurrentMp, 20);
            foe.BaseMaxHp = 1;
            foe.CurrentHp = 1;
            var hits = combat.ExecuteSkill(hero, "skill_basic_strike", foe.Position, out string reason);
            Assert.IsTrue(hits.Count > 0 && hits[0].TargetDefeated,
                $"O monstro Lv.{monsterLevel} de 1 HP deve cair no golpe básico (gap {playerLevel - monsterLevel}). {reason}");
            if (expectXp)
                Assert.Greater(hero.Experience, 0, $"Gap {playerLevel - monsterLevel} deveria conceder XP.");
            else
                Assert.AreEqual(0, hero.Experience, $"Gap {playerLevel - monsterLevel} não deveria conceder XP.");
        }
    }
}
