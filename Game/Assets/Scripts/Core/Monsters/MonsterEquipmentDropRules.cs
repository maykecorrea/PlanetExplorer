using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Regras puras (sem UnityEngine) do drop de EQUIPAMENTO de monstros (t670u).
    /// - Nível 1 (Soldado): nunca dropa equipamento, só consumíveis/materiais.
    /// - Nível &gt;= 2 (Soldado): rolagem única e previsível de equipamento (~16% no Nv.2, ~30% no teto), em vez de
    ///   várias rolagens independentes de 8–14% que quase nunca caíam; a raridade sobe com o nível.
    /// - General: 1 equipamento garantido (+30% de um segundo). Único (Boss): 1 garantido (+65% de um segundo).
    /// - Espécie sem entrada no Bestiário (ex.: slimes/drones do Vael-Mora) usa o pool global por faixa de nível.
    /// Nunca repete o mesmo item na mesma morte.
    /// </summary>
    public static class MonsterEquipmentDropRules
    {
        public const int MinLevelForEquipment = 2;
        public const float SoldierBaseChance = 0.16f;
        public const float SoldierChancePerLevel = 0.012f;
        public const float SoldierMaxChance = 0.30f;
        public const float GeneralBonusSecondChance = 0.30f;
        public const float BossBonusSecondChance = 0.65f;

        private static Dictionary<int, List<string>> _globalPoolByTier;

        public static bool IsEquipmentItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            var def = ItemCatalog.Get(itemId);
            return def != null && def.Category == ItemCategory.Equipment;
        }

        /// <summary>Chance base (0..1) de ao menos 1 equipamento por morte, antes de bônus extra.</summary>
        public static float ComputeEquipmentDropChance(int level, MonsterCombatRank rank, float luckMultiplier = 1f)
        {
            if (rank == MonsterCombatRank.General || rank == MonsterCombatRank.UniqueBoss) return 1f;
            if (level < MinLevelForEquipment) return 0f;
            float baseChance = Math.Min(SoldierMaxChance, SoldierBaseChance + SoldierChancePerLevel * (level - MinLevelForEquipment));
            float luck = Math.Max(0.5f, Math.Min(2f, luckMultiplier));
            return Math.Min(0.45f, baseChance * luck);
        }

        public static float ComputeBonusSecondChance(MonsterCombatRank rank)
        {
            if (rank == MonsterCombatRank.UniqueBoss) return BossBonusSecondChance;
            if (rank == MonsterCombatRank.General) return GeneralBonusSecondChance;
            return 0f;
        }

        /// <summary>Faixa de raridade (1..6) esperada para o nível do monstro quando a espécie não tem tabela própria.</summary>
        public static int ResolveTierForLevel(int level)
        {
            if (level <= 4) return 1;
            if (level <= 19) return 2;
            if (level <= 39) return 3;
            if (level <= 59) return 4;
            if (level <= 79) return 5;
            return 6;
        }

        public static float ComputeTierUpgradeChance(MonsterCombatRank rank)
        {
            if (rank == MonsterCombatRank.UniqueBoss) return 0.35f;
            if (rank == MonsterCombatRank.General) return 0.20f;
            return 0.06f;
        }

        /// <summary>Rola os equipamentos de uma morte. Lista vazia quando o Soldado falha na chance (ou é Nv.1).</summary>
        public static List<RolledDropResult> RollEquipment(
            BestiaryMonsterEntry entry, int level, MonsterCombatRank rank, Random rng, float luckMultiplier = 1f)
        {
            var results = new List<RolledDropResult>(2);
            Random r = rng ?? new Random();
            float chance = ComputeEquipmentDropChance(level, rank, luckMultiplier);
            if (chance <= 0f || r.NextDouble() >= chance) return results;

            var picked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string first = PickOne(entry, level, rank, r, picked);
            if (first != null) { picked.Add(first); results.Add(ToResult(first, entry)); }

            if (first != null && r.NextDouble() < ComputeBonusSecondChance(rank))
            {
                string second = PickOne(entry, level, rank, r, picked);
                if (second != null) results.Add(ToResult(second, entry));
            }
            return results;
        }

        private static RolledDropResult ToResult(string itemId, BestiaryMonsterEntry entry)
        {
            var def = ItemCatalog.Get(itemId);
            return new RolledDropResult
            {
                ItemId = itemId,
                Quantity = 1,
                RarityTier = def != null && (int)def.RarityTier >= 1 ? def.RarityTier : EquipmentRarityTier.Normal
            };
        }

        private static string PickOne(BestiaryMonsterEntry entry, int level, MonsterCombatRank rank, Random r, HashSet<string> exclude)
        {
            var own = new List<MonsterDropEntry>();
            if (entry != null && entry.Drops != null)
            {
                for (int i = 0; i < entry.Drops.Count; i++)
                {
                    var d = entry.Drops[i];
                    if (d != null && !exclude.Contains(d.ItemId ?? "") && IsEquipmentItem(d.ItemId)) own.Add(d);
                }
            }

            if (own.Count > 0)
            {
                // Quanto mais alto o nível dentro da faixa da espécie, mais peso para as peças de raridade maior.
                float span = entry != null ? Math.Max(1, entry.MaxLevel - entry.MinLevel) : 1;
                float lvlT = entry != null ? Math.Max(0f, Math.Min(1f, (level - entry.MinLevel) / span)) : 0f;
                if (rank != MonsterCombatRank.Soldier) lvlT = Math.Max(lvlT, 0.75f);
                double total = 0;
                var weights = new double[own.Count];
                for (int i = 0; i < own.Count; i++)
                {
                    var def = ItemCatalog.Get(own[i].ItemId);
                    int tier = def != null ? Math.Max(1, (int)def.RarityTier) : 1;
                    weights[i] = Math.Max(0.01, own[i].DropChance) * (1.0 + lvlT * (tier - 1));
                    total += weights[i];
                }
                double roll = r.NextDouble() * total;
                for (int i = 0; i < own.Count; i++)
                {
                    roll -= weights[i];
                    if (roll <= 0) return own[i].ItemId;
                }
                return own[own.Count - 1].ItemId;
            }

            return PickFromGlobalPool(level, rank, r, exclude);
        }

        private static string PickFromGlobalPool(int level, MonsterCombatRank rank, Random r, HashSet<string> exclude)
        {
            EnsureGlobalPool();
            int tier = ResolveTierForLevel(level);
            if (r.NextDouble() < ComputeTierUpgradeChance(rank)) tier++;
            tier = Math.Max(1, Math.Min(6, tier));
            for (int t = tier; t >= 1; t--)
            {
                if (!_globalPoolByTier.TryGetValue(t, out var list) || list.Count == 0) continue;
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    string id = list[r.Next(list.Count)];
                    if (!exclude.Contains(id)) return id;
                }
            }
            return null;
        }

        public static IReadOnlyList<string> GetGlobalPool(int tier)
        {
            EnsureGlobalPool();
            return _globalPoolByTier.TryGetValue(tier, out var l) ? l : new List<string>();
        }

        private static void EnsureGlobalPool()
        {
            if (_globalPoolByTier != null) return;
            MonsterBestiaryCodex.EnsureInitialized();
            var pool = new Dictionary<int, List<string>>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var all = MonsterBestiaryCodex.AllMonsters;
            for (int i = 0; i < all.Count; i++)
            {
                var drops = all[i].Drops;
                if (drops == null) continue;
                for (int d = 0; d < drops.Count; d++)
                {
                    string id = drops[d] != null ? drops[d].ItemId : null;
                    if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) continue;
                    var def = ItemCatalog.Get(id);
                    if (def == null || def.Category != ItemCategory.Equipment) continue;
                    int tier = Math.Max(1, Math.Min(6, (int)def.RarityTier));
                    if (!pool.TryGetValue(tier, out var list)) pool[tier] = list = new List<string>();
                    list.Add(id);
                }
            }
            _globalPoolByTier = pool;
        }
    }
}
