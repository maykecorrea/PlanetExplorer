using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Distribuidor Unificado de Equipamentos 6 Tiers (T1 Normal .. T6 Único):
    /// Conecta 100% das 36 Armaduras, 30 Anéis, 23+ Armas/Escudos, Elmos/Botas/Luvas/Calças
    /// e Colares de Skills diretamente em:
    ///   1. Baús do Tesouro dos 11 Planetas (cobertura 100% sem itens órfãos)
    ///   2. Lojas Planetárias e Loja/Oficina do Anão na Sala de Máquinas da Nave (T1..T5 por progressão)
    ///   3. Drops de Vitória em Combate (Arena Livre 360°, Combate Tático e ResolveBattleRewards)
    /// </summary>
    public static class SixTierLootAndShopCatalog
    {
        private static readonly string[] OrderedPlanetIds =
        {
            "planet_terra_verde", // T1
            "planet_khardun",     // T1..T2
            "planet_oceania",     // T2
            "planet_ferrum",      // T2..T3
            "planet_cristal",     // T3
            "planet_vulcan",      // T3..T4
            "planet_duna",        // T4
            "planet_vyr",         // T4..T5
            "planet_fenda",       // T5
            "planet_eclipse",     // T5..T6
            "planet_anu_core"     // T6
        };

        private static readonly string[] RepresentativeSkillNecklaceStems =
        {
            "skill_basic_strike",
            "suc_rush",
            "lum_restore",
            "ter_tidal",
            "van_break_armor",
            "ati_focused_shot",
            "alq_acid_flask",
            "arc_fire",
            "arc_bliz",
            "arc_thun",
            "ora_chrono_dart",
            "ora_rollback",
            "cav_abis",
            "psi_petrify",
            "cro_gravity",
            "nuc_big_bang"
        };

        /// <summary>
        /// Retorna a Tier principal (1..6) associada a cada um dos 11 planetas oficiais.
        /// </summary>
        public static int GetPlanetPrimaryTier(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return 1;
            switch (planetId.Trim().ToLowerInvariant())
            {
                case "planet_terra_verde": return 1;
                case "planet_khardun":     return 1;
                case "planet_oceania":     return 2;
                case "planet_ferrum":      return 2;
                case "planet_cristal":     return 3;
                case "planet_vulcan":      return 3;
                case "planet_duna":        return 4;
                case "planet_vyr":         return 4;
                case "planet_fenda":       return 5;
                case "planet_eclipse":     return 5;
                case "planet_anu_core":    return 6;
                default:                   return 1;
            }
        }

        /// <summary>
        /// Enumera todos os equipamentos oficiais 6 Tiers elegíveis para drops/baús/lojas por Tier (1..6).
        /// Armas Únicas T6 vinculadas a Heróis Lendários específicos (OwnerHeroOrClassId) só entram em drops
        /// se includeHeroBoundUniques == true (em jogo normal vêm de Herança Lendária / Chefes).
        /// </summary>
        public static List<string> GetEquipmentIdsForTier(int tier, bool includeHeroBoundUniques = false)
        {
            int clamped = Math.Max(1, Math.Min(6, tier));
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var def in ItemCatalog.All)
            {
                if (!IsEligibleGear(def)) continue;
                if ((int)def.RarityTier != clamped) continue;
                if (!includeHeroBoundUniques && !string.IsNullOrEmpty(def.OwnerHeroOrClassId))
                    continue;

                if (seen.Add(def.Id))
                    result.Add(def.Id);
            }

            // Inclui colares de skill sob demanda daquela Tier
            foreach (string stem in RepresentativeSkillNecklaceStems)
            {
                string neckId = $"neck_{stem}_t{clamped}";
                var neckDef = ItemCatalog.Get(neckId);
                if (IsEligibleGear(neckDef) && seen.Add(neckDef.Id))
                    result.Add(neckDef.Id);
            }

            return result;
        }

        private static bool IsEligibleGear(ItemDefinition def)
        {
            if (def == null || def.Category != ItemCategory.Equipment) return false;
            if (def.EquipSlot == EquipmentSlot.None || def.EquipSlot == EquipmentSlot.Backpack || def.EquipSlot == EquipmentSlot.Pet)
                return false;
            if (HistoricalItemRules.IsProtected(def) || !HistoricalItemRules.CanListInShop(def))
                return false;
            if (def.IsStoryBound || def.IsSellProtected || !def.CanBeSoldByShop)
                return false;
            if (BossUniqueItemRules.IsBossExclusive(def))
                return false;
            return true;
        }

        /// <summary>
        /// Injeta 100% das 36 Armaduras, 30 Anéis e demais equipamentos 6 Tiers nas tabelas de Baú
        /// dos 11 planetas, garantindo que NENHUM equipamento T1..T6 fique impossível de obter jogando.
        /// </summary>
        public static void InjectFullSixTierGearIntoPlanetChests(Dictionary<string, PlanetChestLootTable> planetTables)
        {
            if (planetTables == null || planetTables.Count == 0) return;

            for (int tier = 1; tier <= 6; tier++)
            {
                var tierGear = GetEquipmentIdsForTier(tier, includeHeroBoundUniques: false);
                if (tierGear.Count == 0) continue;

                // Determina quais planetas recebem essa Tier como loot normal/raro/épico e quais recebem como Jackpot Over-Tier
                foreach (string pid in OrderedPlanetIds)
                {
                    if (!planetTables.TryGetValue(pid, out var table) || table == null) continue;
                    int pTier = GetPlanetPrimaryTier(pid);

                    if (tier == pTier)
                    {
                        var bucket = tier <= 1 ? table.NormalItems
                                   : (tier == 2 ? table.RareItems
                                   : (tier <= 4 ? table.EpicItems : table.LegendaryJackpotItems));
                        AddRangeUnique(bucket, tierGear);
                    }
                    else if (tier == pTier + 1)
                    {
                        var bucket = tier <= 2 ? table.RareItems
                                   : (tier <= 4 ? table.EpicItems : table.LegendaryJackpotItems);
                        AddRangeUnique(bucket, tierGear);
                    }
                    else if (tier == pTier + 2 || (pTier >= 5 && tier == 6))
                    {
                        AddRangeUnique(table.LegendaryJackpotItems, tierGear);
                    }
                }
            }
        }

        /// <summary>
        /// Retorna o catálogo oficial de equipamentos 6 Tiers disponíveis na Loja Planetária.
        /// Planetas vendem até T5 (Ultra Lendário em planetas finais); T6 Único permanece exclusivo de Drops/Baús/Chefes.
        /// </summary>
        public static List<string> GetPlanetShopEquipmentIds(string planetId)
        {
            int pTier = GetPlanetPrimaryTier(planetId);
            int maxShopTier = Math.Min(5, pTier);
            int minShopTier = Math.Max(1, maxShopTier - 1);

            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int t = minShopTier; t <= maxShopTier; t++)
            {
                foreach (string id in GetEquipmentIdsForTier(t, includeHeroBoundUniques: false))
                {
                    if (seen.Add(id))
                        list.Add(id);
                }
            }
            return list;
        }

        /// <summary>
        /// Estoque progressivo de equipamentos 6 Tiers do Anão Ferreiro &amp; Mercador na Sala de Máquinas da Nave:
        /// - Início pós-Cap. I: T1 (Normal)
        /// - Cap. 2+ ou Lv. 15+: libera T2 (Raro)
        /// - Cap. 4+ ou Lv. 35+: libera T3 (Épico)
        /// - Cap. 6+ ou Lv. 55+: libera T4 (Lendário — inclui armas/escudo 3D Lendários)
        /// - Cap. 8+ ou Lv. 75+: libera T5 (Ultra Lendário — inclui armas/escudo 3D Ultra Lendários)
        /// </summary>
        public static List<string> GetDwarfShipEquipmentIds(int heroLevel, int highestChapterUnlocked)
        {
            int maxTier = 1;
            if (heroLevel >= 15 || highestChapterUnlocked >= 2) maxTier = 2;
            if (heroLevel >= 35 || highestChapterUnlocked >= 4) maxTier = 3;
            if (heroLevel >= 55 || highestChapterUnlocked >= 6) maxTier = 4;
            if (heroLevel >= 75 || highestChapterUnlocked >= 8) maxTier = 5;

            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int t = 1; t <= maxTier; t++)
            {
                foreach (string id in GetEquipmentIdsForTier(t, includeHeroBoundUniques: false))
                {
                    if (seen.Add(id))
                        list.Add(id);
                }
            }
            return list;
        }

        /// <summary>
        /// Rola drops reais de equipamentos 6 Tiers em vitórias de combate (Arena Livre 360°, Combate Tático e ResolveBattleRewards).
        /// Chefes garantem ao menos 1 equipamento 6 Tiers; batalhas comuns rolam chance escalada por quantidade de inimigos e sorte.
        /// </summary>
        public static List<string> RollBattleSixTierEquipmentDrops(
            string planetId,
            int enemyDangerLevel,
            int defeatedEnemiesCount,
            bool isBossEncounter,
            Random rng,
            float luckMultiplier = 1.0f)
        {
            var drops = new List<string>();
            var safeRng = rng ?? new Random();
            int planetTier = GetPlanetPrimaryTier(planetId);
            int dangerTier = Math.Max(1, Math.Min(6, (enemyDangerLevel + 1) / 2));
            int baseTier = Math.Max(planetTier, dangerTier);

            double dropChance = isBossEncounter
                ? 1.0
                : Math.Min(0.95, (0.28 + Math.Max(1, defeatedEnemiesCount) * 0.12) * Math.Max(0.5f, luckMultiplier));

            int rollAttempts = isBossEncounter ? 2 : 1;
            for (int i = 0; i < rollAttempts; i++)
            {
                if (i == 0 && !isBossEncounter && safeRng.NextDouble() > dropChance)
                    continue;
                if (i > 0 && safeRng.NextDouble() > (0.45 * Math.Max(0.5f, luckMultiplier)))
                    continue;

                // Chance de subir +1 Tier em chefes ou rolagem rara!
                int rolledTier = baseTier;
                double upgradeRoll = safeRng.NextDouble();
                if (isBossEncounter && upgradeRoll < 0.35 * luckMultiplier)
                    rolledTier = Math.Min(6, baseTier + 1);
                else if (!isBossEncounter && upgradeRoll < 0.10 * luckMultiplier)
                    rolledTier = Math.Min(6, baseTier + 1);

                var pool = GetEquipmentIdsForTier(rolledTier, includeHeroBoundUniques: false);
                if (pool.Count == 0)
                    pool = GetEquipmentIdsForTier(Math.Max(1, rolledTier - 1), includeHeroBoundUniques: false);
                if (pool.Count > 0)
                {
                    string picked = pool[safeRng.Next(pool.Count)];
                    drops.Add(picked);
                }
            }

            return drops;
        }

        private static void AddRangeUnique(List<string> target, List<string> items)
        {
            if (target == null || items == null) return;
            var existing = new HashSet<string>(target, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < items.Count; i++)
            {
                if (!string.IsNullOrEmpty(items[i]) && existing.Add(items[i]))
                    target.Add(items[i]);
            }
        }
    }
}
