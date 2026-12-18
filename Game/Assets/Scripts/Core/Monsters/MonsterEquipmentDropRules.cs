using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Regras puras (sem UnityEngine) do drop de EQUIPAMENTO de monstros (t670u + Boss Complete Loot):
    /// - Nível 1 (Soldado): nunca dropa equipamento, só consumíveis/materiais.
    /// - Nível &gt;= 2 (Soldado): rolagem única e previsível de equipamento (~16% no Nv.2, ~30% no teto),
    ///   usando a tabela própria da espécie ou o pool global da faixa de nível.
    /// - General: 1 equipamento garantido (+30% de um segundo).
    /// - Único (BOSS): drops completos, verdadeiramente aleatórios e diversificados por slot —
    ///   2 equipamentos garantidos em slots variados (Arma, Escudo, Armadura Leve/Média/Pesada, Elmo, Luvas,
    ///   Calças, Botas, Anéis, Colares) sorteados de todo o catálogo 6 Tiers compatível com o Boss + até 2
    ///   peças bônus extras (75% para 3ª peça, 35%×sorte para 4ª peça) + rolagem independente dos itens
    ///   exclusivos ÚNICO DE CHEFE (BossUnique) + 1–2 Gemas da faixa do Chefe!
    /// Nunca repete o mesmo item na mesma morte.
    /// </summary>
    public static class MonsterEquipmentDropRules
    {
        public const int MinLevelForEquipment = 2;
        public const float SoldierBaseChance = 0.16f;
        public const float SoldierChancePerLevel = 0.012f;
        public const float SoldierMaxChance = 0.30f;
        public const float GeneralBonusSecondChance = 0.30f;
        public const float BossBonusSecondChance = 1.00f;
        public const float BossBonusThirdChance = 0.75f;
        public const float BossBonusFourthChance = 0.35f;
        public const float BossSecondGemChance = 0.45f;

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

        /// <summary>
        /// Faixa de raridade (1..6) esperada para o nível do monstro quando a espécie não tem tabela própria.
        /// Alinhada a <c>SixTierEquipmentCatalog.RequiredLevel</c> [1, 15, 35, 55, 75, 90] com janela de preview antecipado:
        /// T1: &lt;=12 | T2: 13–31 | T3: 32–51 | T4: 52–71 | T5: 72–85 | T6: 86+.
        /// </summary>
        public static int ResolveTierForLevel(int level)
        {
            if (level <= 12) return 1;
            if (level <= 31) return 2;
            if (level <= 51) return 3;
            if (level <= 71) return 4;
            if (level <= 85) return 5;
            return 6;
        }

        public static int ResolveBossPrimaryTier(BestiaryMonsterEntry entry, int level)
        {
            int byLevel = ResolveTierForLevel(level);
            int byMonsterTier = entry != null ? Math.Max(1, Math.Min(6, (int)entry.Tier)) : byLevel;
            return Math.Max(1, Math.Min(6, Math.Max(byLevel, byMonsterTier)));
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
            var results = new List<RolledDropResult>(rank == MonsterCombatRank.UniqueBoss ? 5 : 2);
            Random r = rng ?? new Random();

            if (rank == MonsterCombatRank.UniqueBoss)
                return RollUniqueBossEquipment(entry, level, r, luckMultiplier);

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

        /// <summary>
        /// Rola o saque completo e diversificado de equipamentos de um Chefe (UniqueBoss):
        /// - 2 peças garantidas + chance de 3ª (75%) e 4ª (35%×sorte), sorteadas aleatoriamente entre TODOS os
        ///   slots (Armas 1M/2M, Escudos, Armaduras Leves/Médias/Pesadas, Elmos, Luvas, Calças, Botas, Anéis e
        ///   Colares) da faixa de Tier do Chefe + peças assinatura do Chefe, evitando repetir o mesmo slot/armadura.
        /// - Rolagem independente dos itens exclusivos ÚNICO DE CHEFE (<see cref="BossUniqueItemRules"/>) cadastrados no Chefe.
        /// </summary>
        private static List<RolledDropResult> RollUniqueBossEquipment(
            BestiaryMonsterEntry entry, int level, Random r, float luckMultiplier)
        {
            EnsureGlobalPool();
            var results = new List<RolledDropResult>(5);
            var pickedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var usedSlots = new HashSet<EquipmentSlot>();
            float safeLuck = Math.Max(0.5f, Math.Min(2.5f, luckMultiplier));
            int primaryTier = ResolveBossPrimaryTier(entry, level);

            // Monta o pool completo elegível para o Chefe (Tier primária + Tier imediatamente anterior para variedade real)
            // mais os equipamentos assinatura não-BossUnique da tabela do Chefe.
            var regularPool = BuildCompleteBossEquipmentPool(entry, primaryTier, includeUpgradeTier: false);
            var upgradePool = primaryTier < 6
                ? BuildCompleteBossEquipmentPool(entry, primaryTier + 1, includeUpgradeTier: true)
                : regularPool;

            // Determina quantas peças de equipamento regular o Chefe vai soltar nesta morte (2 garantidas, até 4!)
            int rollCount = 2;
            if (r.NextDouble() < Math.Min(0.95, BossBonusThirdChance * safeLuck)) rollCount++;
            if (r.NextDouble() < Math.Min(0.85, BossBonusFourthChance * safeLuck)) rollCount++;

            for (int rollIdx = 0; rollIdx < rollCount; rollIdx++)
            {
                bool useUpgradePool = rollIdx >= 1 && primaryTier < 6 && r.NextDouble() < ComputeTierUpgradeChance(MonsterCombatRank.UniqueBoss);
                var sourcePool = (useUpgradePool && upgradePool.Count > 0) ? upgradePool : regularPool;

                string chosen = PickSlotDiverseRandomItem(sourcePool, r, pickedIds, usedSlots);
                if (chosen == null && !ReferenceEquals(sourcePool, regularPool))
                    chosen = PickSlotDiverseRandomItem(regularPool, r, pickedIds, usedSlots);

                if (chosen != null)
                {
                    pickedIds.Add(chosen);
                    var def = ItemCatalog.Get(chosen);
                    if (def != null && def.EquipSlot != EquipmentSlot.None)
                        usedSlots.Add(NormalizeSlotBucket(def.EquipSlot));
                    results.Add(ToResult(chosen, entry));
                }
            }

            // Rolagem independente dos itens ÚNICO DE CHEFE (BossUnique) exclusivos deste Chefe!
            if (entry != null && entry.Drops != null && BossUniqueItemRules.CanDropFromMonster(entry, MonsterCombatRank.UniqueBoss))
            {
                for (int i = 0; i < entry.Drops.Count; i++)
                {
                    var d = entry.Drops[i];
                    if (d == null || string.IsNullOrWhiteSpace(d.ItemId)) continue;
                    if (!IsEquipmentItem(d.ItemId) || !BossUniqueItemRules.IsBossExclusive(d.ItemId)) continue;
                    if (pickedIds.Contains(d.ItemId)) continue;

                    double bossUniqueChance = Math.Min(0.95, Math.Max(0.05, d.DropChance) * safeLuck);
                    if (r.NextDouble() <= bossUniqueChance)
                    {
                        pickedIds.Add(d.ItemId);
                        results.Add(ToResult(d.ItemId, entry));
                    }
                }
            }

            return results;
        }

        /// <summary>
        /// Rola 1–2 Gemas da faixa de Tier do Chefe para completar a recompensa da luta contra Boss.
        /// </summary>
        public static List<RolledDropResult> RollBossBonusGems(
            BestiaryMonsterEntry entry, int level, Random rng, HashSet<string> existingItemIds = null, float luckMultiplier = 1f)
        {
            var results = new List<RolledDropResult>(2);
            Random r = rng ?? new Random();
            int gemTier = Math.Max(1, Math.Min(GemSocketCatalog.TierCount, ResolveBossPrimaryTier(entry, level)));
            var gemPool = new List<string>();
            foreach (string gid in GemSocketCatalog.GetAllGemIdsForTier(gemTier))
            {
                if (ItemCatalog.Get(gid) != null) gemPool.Add(gid);
            }
            if (gemTier > 1)
            {
                foreach (string gid in GemSocketCatalog.GetAllGemIdsForTier(gemTier - 1))
                {
                    if (ItemCatalog.Get(gid) != null) gemPool.Add(gid);
                }
            }
            if (gemPool.Count == 0) return results;

            var used = existingItemIds != null
                ? new HashSet<string>(existingItemIds, StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            int gemCount = 1 + (r.NextDouble() < Math.Min(0.90, BossSecondGemChance * Math.Max(0.5f, luckMultiplier)) ? 1 : 0);
            for (int g = 0; g < gemCount; g++)
            {
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    string gid = gemPool[r.Next(gemPool.Count)];
                    if (!used.Add(gid)) continue;
                    var def = ItemCatalog.Get(gid);
                    results.Add(new RolledDropResult
                    {
                        ItemId = gid,
                        Quantity = 1,
                        RarityTier = def != null && (int)def.RarityTier >= 1 ? def.RarityTier : (EquipmentRarityTier)Math.Max(1, Math.Min(6, gemTier))
                    });
                    break;
                }
            }
            return results;
        }

        private static List<string> BuildCompleteBossEquipmentPool(BestiaryMonsterEntry entry, int targetTier, bool includeUpgradeTier)
        {
            EnsureGlobalPool();
            int clamped = Math.Max(1, Math.Min(6, targetTier));
            var pool = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddFromTier(int t)
            {
                if (!_globalPoolByTier.TryGetValue(t, out var tierItems) || tierItems == null) return;
                for (int i = 0; i < tierItems.Count; i++)
                {
                    string id = tierItems[i];
                    if (seen.Add(id)) pool.Add(id);
                }
            }

            AddFromTier(clamped);
            if (!includeUpgradeTier && clamped > 1)
                AddFromTier(clamped - 1);

            if (!includeUpgradeTier && entry != null && entry.Drops != null)
            {
                for (int i = 0; i < entry.Drops.Count; i++)
                {
                    var d = entry.Drops[i];
                    if (d == null || string.IsNullOrWhiteSpace(d.ItemId)) continue;
                    if (!IsEquipmentItem(d.ItemId) || BossUniqueItemRules.IsBossExclusive(d.ItemId)) continue;
                    var def = ItemCatalog.Get(d.ItemId);
                    if (def == null || string.IsNullOrEmpty(def.ThumbnailResourcePath)) continue;
                    if (seen.Add(d.ItemId)) pool.Add(d.ItemId);
                }
            }

            return pool;
        }

        private static EquipmentSlot NormalizeSlotBucket(EquipmentSlot slot)
        {
            if (slot == EquipmentSlot.Ring2 || slot == EquipmentSlot.Accessory) return EquipmentSlot.Ring;
            if (slot == EquipmentSlot.Arm || slot == EquipmentSlot.Forearm) return EquipmentSlot.Gloves;
            return slot;
        }

        /// <summary>
        /// Seleciona um equipamento aleatório equilibrando entre TODAS as categorias de slot disponíveis
        /// (Arma, Escudo, Peitoral, Elmo, Luvas, Calças, Botas, Anel, Colar) para que nenhuma armadura ou
        /// slot isolado monopolize os drops do Chefe — preferindo slots ainda não sorteados na mesma morte.
        /// </summary>
        private static string PickSlotDiverseRandomItem(
            List<string> pool,
            Random r,
            HashSet<string> excludeIds,
            HashSet<EquipmentSlot> alreadyUsedSlots)
        {
            if (pool == null || pool.Count == 0) return null;

            var byFreshSlot = new Dictionary<EquipmentSlot, List<string>>();
            var byAnySlot = new Dictionary<EquipmentSlot, List<string>>();

            for (int i = 0; i < pool.Count; i++)
            {
                string id = pool[i];
                if (string.IsNullOrWhiteSpace(id) || excludeIds.Contains(id)) continue;
                var def = ItemCatalog.Get(id);
                if (def == null || def.Category != ItemCategory.Equipment) continue;
                var bucket = NormalizeSlotBucket(def.EquipSlot);

                if (!byAnySlot.TryGetValue(bucket, out var anyList))
                    byAnySlot[bucket] = anyList = new List<string>();
                anyList.Add(id);

                if (!alreadyUsedSlots.Contains(bucket))
                {
                    if (!byFreshSlot.TryGetValue(bucket, out var freshList))
                        byFreshSlot[bucket] = freshList = new List<string>();
                    freshList.Add(id);
                }
            }

            var chosenBuckets = byFreshSlot.Count > 0 ? byFreshSlot : byAnySlot;
            if (chosenBuckets.Count == 0) return null;

            // Escolhe aleatoriamente um slot entre os disponíveis (dando chance justa a Armas, Escudos,
            // Armaduras, Elmos, Luvas, Calças, Botas, Anéis e Colares!) e depois um item aleatório desse slot.
            int targetBucketIndex = r.Next(chosenBuckets.Count);
            int idx = 0;
            foreach (var kv in chosenBuckets)
            {
                if (idx++ == targetBucketIndex)
                {
                    var items = kv.Value;
                    return items[r.Next(items.Count)];
                }
            }
            return null;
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
            bool allowBossUnique = BossUniqueItemRules.CanDropFromMonster(entry, rank);
            var own = new List<MonsterDropEntry>();
            if (entry != null && entry.Drops != null)
            {
                for (int i = 0; i < entry.Drops.Count; i++)
                {
                    var d = entry.Drops[i];
                    if (d == null || exclude.Contains(d.ItemId ?? "") || !IsEquipmentItem(d.ItemId)) continue;
                    if (!allowBossUnique && BossUniqueItemRules.IsBossExclusive(d.ItemId)) continue;
                    own.Add(d);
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

            void TryRegister(string id)
            {
                if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) return;
                var def = ItemCatalog.Get(id);
                if (def == null || def.Category != ItemCategory.Equipment) return;
                if (def.EquipSlot == EquipmentSlot.None || def.EquipSlot == EquipmentSlot.Backpack || def.EquipSlot == EquipmentSlot.Pet) return;
                if (string.IsNullOrEmpty(def.ThumbnailResourcePath)) return;
                if (!string.IsNullOrEmpty(def.OwnerHeroOrClassId)) return; // Armas Únicas de Heróis Lendários não entram no pool genérico
                if (BossUniqueItemRules.IsBossExclusive(def)) return;      // Exclusivos de Chefe NUNCA entram no pool global de mobs comuns!
                int tier = Math.Max(1, Math.Min(6, (int)def.RarityTier));
                if (!pool.TryGetValue(tier, out var list)) pool[tier] = list = new List<string>();
                list.Add(id);
            }

            // 1. Inclui 100% do arsenal 6 Tiers (Armas 1M/2M, Escudos, Armaduras Leve/Média/Pesada, Elmos, Luvas, Calças, Botas, Anéis, Colares)
            for (int t = 1; t <= 6; t++)
            {
                var tierGear = SixTierLootAndShopCatalog.GetEquipmentIdsForTier(t, includeHeroBoundUniques: false);
                for (int i = 0; i < tierGear.Count; i++)
                    TryRegister(tierGear[i]);
            }

            // 2. Garante também qualquer equipamento adicional listado no Bestiário
            var all = MonsterBestiaryCodex.AllMonsters;
            for (int i = 0; i < all.Count; i++)
            {
                var drops = all[i].Drops;
                if (drops == null) continue;
                for (int d = 0; d < drops.Count; d++)
                    TryRegister(drops[d] != null ? drops[d].ItemId : null);
            }

            _globalPoolByTier = pool;
        }
    }
}
