using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;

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
    }
}
