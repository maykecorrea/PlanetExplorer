using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Regra Mayke t419u + t420u: se o nível do jogador for maior ou igual
    /// ao nível do monstro + <see cref="LevelGapNoReward"/>, o monstro comum
    /// ou elite não dá nada ao morrer (XP, loot, Soberanos, materiais, cristais).
    /// Bosses (UniqueBoss) e recompensas de quest/história não entram no corte.
    /// </summary>
    public static class LevelGapRewardPolicy
    {
        public const int LevelGapNoReward = 2;
        public const string NoRewardFloatingText = "Sem recompensa";
        public const string GrayLevelRichTextHex = "9A9AA0";

        public static int LevelGap(int playerLevel, int monsterLevel)
            => playerLevel - monsterLevel;

        public static bool IsBossExempt(bool isBoss, MonsterCombatRank rank)
            => isBoss || rank == MonsterCombatRank.UniqueBoss;

        public static bool IsBossExempt(bool isBoss)
            => isBoss;

        public static bool IsBossExempt(MonsterCombatRank rank)
            => rank == MonsterCombatRank.UniqueBoss;

        /// <summary>
        /// True quando o kill deve conceder XP/loot/ouro/cristais.
        /// Bosses sempre retornam true, independente do gap.
        /// </summary>
        public static bool GrantsKillRewards(int playerLevel, int monsterLevel, bool isBoss)
        {
            if (isBoss) return true;
            return LevelGap(playerLevel, monsterLevel) < LevelGapNoReward;
        }

        public static bool GrantsKillRewards(int playerLevel, int monsterLevel, MonsterCombatRank rank)
            => GrantsKillRewards(playerLevel, monsterLevel, IsBossExempt(rank));

        public static bool GrantsKillRewards(int playerLevel, int monsterLevel, bool isBoss, MonsterCombatRank rank)
            => GrantsKillRewards(playerLevel, monsterLevel, IsBossExempt(isBoss, rank));

        public static bool ShouldGrayOutLevel(int playerLevel, int monsterLevel, bool isBoss)
            => !GrantsKillRewards(playerLevel, monsterLevel, isBoss);

        public static bool ShouldGrayOutLevel(int playerLevel, int monsterLevel, MonsterCombatRank rank)
            => !GrantsKillRewards(playerLevel, monsterLevel, rank);

        public static bool ShouldGrayOutLevel(int playerLevel, int monsterLevel, bool isBoss, MonsterCombatRank rank)
            => !GrantsKillRewards(playerLevel, monsterLevel, isBoss, rank);

        /// <summary>
        /// Nível do líder do esquadrão (primeiro membro do time do jogador).
        /// </summary>
        public static int ResolvePlayerLevel(IList<CombatUnitState> squad)
        {
            if (squad == null) return 1;
            for (int i = 0; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u != null && u.IsPlayerTeam)
                    return u.Level < 1 ? 1 : u.Level;
            }
            return 1;
        }

        public static int ResolvePlayerLevel(CombatUnitState hero)
        {
            if (hero == null) return 1;
            return hero.Level < 1 ? 1 : hero.Level;
        }

        /// <summary>
        /// Texto do nameplate. Quando o monstro não dá recompensa, só o "Nv.X"
        /// vai em cinza (rich text do Unity UI Text).
        /// </summary>
        public static string FormatNameplate(string name, int level, bool grayLevel)
        {
            string label = string.IsNullOrEmpty(name) ? "Inimigo" : name;
            if (grayLevel)
                return $"{label} · <color=#{GrayLevelRichTextHex}>Nv.{level}</color>";
            return $"{label} · Nv.{level}";
        }
    }
}
