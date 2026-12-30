using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Cosmos
{
    public enum SpaceLootSourceKind
    {
        EnemyGuardShip = 0,
        HostileFleetAgent = 1,
        SpaceMonster = 2,
        CosmicGravityMine = 3,
        CosmicSubObjective = 4,
        SanctuaryGuardian = 5,
        BountyBonus = 6
    }

    public sealed class SpaceLootCandidate
    {
        public string ItemId;
        public int Quantity;
        public ItemQuality Quality = ItemQuality.Normal;
        public bool IsBlueprint;
        public bool IsBossUnique;

        public SpaceLootCandidate() { }

        public SpaceLootCandidate(
            string id,
            int qty,
            ItemQuality q = ItemQuality.Normal,
            bool isBp = false,
            bool isBossUnique = false)
        {
            ItemId = id;
            Quantity = qty;
            Quality = q;
            IsBlueprint = isBp;
            IsBossUnique = isBossUnique;
        }
    }

    public sealed class SpaceLootGrantEntry
    {
        public string ItemId;
        public int Quantity;
        public ItemQuality Quality;
        public int AddedToBackpack;
        public int RoutedToOverflow;
        public InventoryRejectReason RejectReason;
        public bool IsBlueprint;
        public bool IsBossUnique;
    }

    public sealed class SpaceLootGrantResult
    {
        public readonly List<SpaceLootGrantEntry> Entries = new List<SpaceLootGrantEntry>();
        public int TotalAddedToBackpack;
        public int TotalRoutedToOverflow;
        public bool AnyCapacityIssue { get { return TotalRoutedToOverflow > 0; } }
    }

    /// <summary>
    /// Sistema puro (zero dependencias de engine) de rolagem e entrega direta de saque espacial
    /// na mochila do jogador, com fallback parcial unidade-a-unidade e transbordo seguro em OverflowMailbox.
    /// </summary>
    public static class SpaceLootDropSystem
    {
        private static readonly string[] NormalPotionPool =
        {
            "pot_heal",
            "pot_mana",
            "pot_iron_t1"
        };

        private static readonly string[] ElitePotionPool =
        {
            "pot_heal_high",
            "pot_mana_rare",
            "pot_aegis_t2",
            "pot_vital_regen",
            "pot_panacea",
            "pot_ct"
        };

        private static readonly string[] BossPotionPool =
        {
            "pot_heal_high",
            "pot_mana_rare",
            "pot_aegis_t2",
            "pot_vital_regen",
            "pot_panacea",
            "pot_phoenix_serum"
        };

        /// <summary>
        /// Entrega itens diretamente na mochila. Se a insercao em lote falhar por capacidade
        /// (<see cref="InventoryRejectReason.GridFull"/> ou <see cref="InventoryRejectReason.WeightExceeded"/>),
        /// tenta unidade por unidade para encaixe parcial e envia todo o restante para
        /// <see cref="InventorySystem.OverflowMailbox"/> (mesclando pilhas de mesmo ItemId + Quality).
        /// </summary>
        public static SpaceLootGrantResult GrantItemsDirectToBackpack(
            InventorySystem inv,
            IEnumerable<SpaceLootCandidate> drops)
        {
            var result = new SpaceLootGrantResult();
            if (inv == null || drops == null)
                return result;

            foreach (var candidate in drops)
            {
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.ItemId) || candidate.Quantity <= 0)
                    continue;

                string rawId = candidate.ItemId.Trim();
                var def = ItemCatalog.Get(rawId) ?? ItemCatalog.Get(rawId.ToLowerInvariant());
                string itemId = def != null && !string.IsNullOrEmpty(def.Id) ? def.Id : rawId;

                int requested = candidate.Quantity;
                int added = 0;
                InventoryRejectReason lastReason = InventoryRejectReason.None;

                if (inv.TryAddItemWithReason(itemId, requested, out InventoryRejectReason bulkReason, candidate.Quality))
                {
                    added = requested;
                }
                else
                {
                    lastReason = bulkReason;
                    if (requested > 1 && IsCapacityRejectReason(bulkReason))
                    {
                        for (int u = 0; u < requested; u++)
                        {
                            if (inv.TryAddItemWithReason(itemId, 1, out InventoryRejectReason unitReason, candidate.Quality))
                            {
                                added++;
                            }
                            else
                            {
                                lastReason = unitReason;
                                break;
                            }
                        }
                    }
                }

                int remaining = requested - added;
                int overflowed = 0;
                if (remaining > 0 && lastReason != InventoryRejectReason.InvalidItem)
                {
                    MergeIntoOverflowMailbox(inv, itemId, candidate.Quality, remaining);
                    overflowed = remaining;
                }

                bool isBlueprint = candidate.IsBlueprint
                    || itemId.StartsWith("bp_ship_", StringComparison.OrdinalIgnoreCase);
                bool isBossUnique = candidate.IsBossUnique
                    || (def != null ? BossUniqueItemRules.IsBossExclusive(def) : BossUniqueItemRules.IsBossExclusive(itemId));

                var entry = new SpaceLootGrantEntry
                {
                    ItemId = itemId,
                    Quantity = requested,
                    Quality = candidate.Quality,
                    AddedToBackpack = added,
                    RoutedToOverflow = overflowed,
                    RejectReason = remaining > 0 ? lastReason : InventoryRejectReason.None,
                    IsBlueprint = isBlueprint,
                    IsBossUnique = isBossUnique
                };
                result.Entries.Add(entry);
                result.TotalAddedToBackpack = SaturatingAdd(result.TotalAddedToBackpack, added);
                result.TotalRoutedToOverflow = SaturatingAdd(result.TotalRoutedToOverflow, overflowed);
            }

            return result;
        }

        /// <summary>
        /// Rola saque tematico deterministico via <paramref name="rng"/> para abates e objetivos espaciais.
        /// Todos os IDs retornados existem em <see cref="ItemCatalog"/> e itens exclusivos de Chefe
        /// so podem sair quando o alvo e efetivamente Boss / ApexBoss.
        /// </summary>
        public static List<SpaceLootCandidate> RollSpaceKillLoot(
            SpaceLootSourceKind sourceKind,
            string speciesId,
            string planetId,
            int level,
            bool isElite,
            bool isBoss,
            Random rng,
            double luckMultiplier = 1.0)
        {
            var drops = new List<SpaceLootCandidate>();
            Random safeRng = rng ?? new Random();
            int safeLevel = Math.Max(1, Math.Min(100, level));
            double safeLuck = (double.IsNaN(luckMultiplier) || double.IsInfinity(luckMultiplier))
                ? 1.0
                : Math.Max(0.5, Math.Min(2.5, luckMultiplier));
            float luckF = (float)safeLuck;
            int dangerTier = ResolveDangerTier(planetId, safeLevel);

            switch (sourceKind)
            {
                case SpaceLootSourceKind.EnemyGuardShip:
                    RollEnemyGuardShipLoot(drops, planetId, safeLevel, dangerTier, isElite, isBoss, safeRng, safeLuck, luckF);
                    break;

                case SpaceLootSourceKind.HostileFleetAgent:
                    RollHostileFleetAgentLoot(drops, planetId, safeLevel, dangerTier, isElite, isBoss, safeRng, safeLuck, luckF);
                    break;

                case SpaceLootSourceKind.SpaceMonster:
                    RollSpaceMonsterLoot(drops, speciesId, planetId, safeLevel, dangerTier, isElite, isBoss, safeRng, safeLuck, luckF);
                    break;

                case SpaceLootSourceKind.CosmicGravityMine:
                    TryAddCandidate(drops, "res_metals", safeRng.Next(1, 3), false);
                    if (safeRng.NextDouble() < ClampChance(0.50 * safeLuck))
                        TryAddCandidate(drops, "ore_meteor", 1, false);
                    break;

                case SpaceLootSourceKind.CosmicSubObjective:
                    TryAddCandidate(drops, "res_metals", safeRng.Next(1, 4), false);
                    TryAddCandidate(drops, "ore_meteor", safeRng.Next(1, 3), false);
                    if (safeRng.NextDouble() < ClampChance(0.35 * safeLuck))
                        TryAddCandidate(drops, "res_minerals", safeRng.Next(1, 3), false);
                    break;

                case SpaceLootSourceKind.SanctuaryGuardian:
                    RollSanctuaryGuardianLoot(drops, planetId, safeLevel, dangerTier, isBoss, safeRng, safeLuck, luckF);
                    break;

                case SpaceLootSourceKind.BountyBonus:
                    RollBountyBonusLoot(drops, dangerTier, safeLevel, isElite, isBoss, safeRng, safeLuck, luckF);
                    break;
            }

            return drops;
        }

        private static void RollEnemyGuardShipLoot(
            List<SpaceLootCandidate> drops,
            string planetId,
            int level,
            int dangerTier,
            bool isElite,
            bool isBoss,
            Random rng,
            double luck,
            float luckF)
        {
            int metalQty = (isBoss ? rng.Next(6, 11) : (isElite ? rng.Next(3, 7) : rng.Next(2, 5))) + dangerTier;
            int mineralQty = (isBoss ? rng.Next(4, 8) : (isElite ? rng.Next(2, 5) : rng.Next(1, 4))) + (dangerTier / 2);
            TryAddCandidate(drops, "res_metals", metalQty, isBoss);
            TryAddCandidate(drops, "res_minerals", mineralQty, isBoss);

            double oreChance = isBoss ? 1.0 : (isElite ? 0.80 : 0.55);
            if (rng.NextDouble() < ClampChance(oreChance * (isBoss ? 1.0 : luck)))
            {
                string oreId = (isBoss || rng.NextDouble() < 0.45) ? "ore_meteor" : "ore_iron";
                int oreQty = isBoss ? rng.Next(2, 5) : (isElite ? rng.Next(1, 4) : rng.Next(1, 3));
                TryAddCandidate(drops, oreId, oreQty, isBoss);
            }

            double potChance = isBoss ? 0.85 : (isElite ? 0.45 : 0.22);
            if (rng.NextDouble() < ClampChance(potChance * luck))
                TryAddCandidate(drops, PickPotionId(isElite, isBoss, rng), 1, isBoss);

            if (isBoss && rng.NextDouble() < ClampChance(0.55 * luck))
                TryAddCandidate(drops, PickGemId(level, true, true, rng), 1, true);
            else if (isElite && rng.NextDouble() < ClampChance(0.12 * luck))
                TryAddCandidate(drops, PickGemId(level, true, false, rng), 1, false);

            if (isBoss)
            {
                AddSixTierEquipmentDrops(drops, planetId, level, 3, true, true, rng, luck, luckF);
            }
            else if (isElite && rng.NextDouble() < ClampChance(0.45 * luck))
            {
                AddSixTierEquipmentDrops(drops, planetId, level, 2, true, false, rng, luck, luckF);
            }

            TryRollOrbitalBlueprint(drops, isBoss, isElite, dangerTier, rng, luckF);
        }

        private static void RollHostileFleetAgentLoot(
            List<SpaceLootCandidate> drops,
            string planetId,
            int level,
            int dangerTier,
            bool isElite,
            bool isBoss,
            Random rng,
            double luck,
            float luckF)
        {
            int metalQty = (isBoss ? rng.Next(5, 9) : (isElite ? rng.Next(3, 6) : rng.Next(1, 4))) + dangerTier;
            int meteorQty = isBoss ? rng.Next(3, 6) : (isElite ? rng.Next(2, 4) : rng.Next(1, 3));
            TryAddCandidate(drops, "res_metals", metalQty, isBoss);
            TryAddCandidate(drops, "ore_meteor", meteorQty, isBoss);

            double minChance = (isBoss || isElite) ? 0.90 : 0.60;
            if (rng.NextDouble() < ClampChance(minChance * (isBoss ? 1.0 : luck)))
            {
                int minQty = (isBoss ? rng.Next(3, 7) : (isElite ? rng.Next(2, 5) : rng.Next(1, 4))) + (dangerTier / 2);
                TryAddCandidate(drops, "res_minerals", minQty, isBoss);
            }

            double potChance = isBoss ? 0.80 : (isElite ? 0.40 : 0.18);
            if (rng.NextDouble() < ClampChance(potChance * luck))
                TryAddCandidate(drops, PickPotionId(isElite, isBoss, rng), 1, isBoss);

            if (isBoss && rng.NextDouble() < ClampChance(0.65 * luck))
                TryAddCandidate(drops, PickGemId(level, true, true, rng), 1, true);
            else if (isElite && rng.NextDouble() < ClampChance(0.20 * luck))
                TryAddCandidate(drops, PickGemId(level, true, false, rng), 1, false);

            if (isBoss)
            {
                AddSixTierEquipmentDrops(drops, planetId, level, 3, true, true, rng, luck, luckF);
            }
            else if (isElite && rng.NextDouble() < ClampChance(0.40 * luck))
            {
                AddSixTierEquipmentDrops(drops, planetId, level, 2, true, false, rng, luck, luckF);
            }

            TryRollOrbitalBlueprint(drops, isBoss, isElite, dangerTier, rng, luckF);
        }

        private static void RollSpaceMonsterLoot(
            List<SpaceLootCandidate> drops,
            string speciesId,
            string planetId,
            int level,
            int dangerTier,
            bool isElite,
            bool isBoss,
            Random rng,
            double luck,
            float luckF)
        {
            var species = SpaceMonsterCatalog.GetSpecies(speciesId);
            bool effectiveBoss = isBoss || (species != null && species.ThreatTier == SpaceMonsterThreatTier.ApexBoss);
            bool effectiveElite = isElite || (species != null && species.ThreatTier == SpaceMonsterThreatTier.Elite);
            int effectiveLevel = species != null ? Math.Max(level, species.MinLevel) : level;

            ResolveSpaceMonsterProfile(
                speciesId,
                out string primaryDropId,
                out string secondaryOreId,
                out string primaryResourceId,
                out string bonusDropId);

            int dropQty = effectiveBoss ? rng.Next(4, 8) : (effectiveElite ? rng.Next(2, 5) : rng.Next(1, 4));
            int oreQty = effectiveBoss ? rng.Next(3, 6) : (effectiveElite ? rng.Next(2, 4) : rng.Next(1, 3));
            int resQty = (effectiveBoss ? rng.Next(4, 8) : (effectiveElite ? rng.Next(2, 5) : rng.Next(1, 4))) + (dangerTier / 2);

            TryAddCandidate(drops, primaryDropId, dropQty, effectiveBoss);
            TryAddCandidate(drops, secondaryOreId, oreQty, effectiveBoss);
            TryAddCandidate(drops, primaryResourceId, resQty, effectiveBoss);

            if (!string.IsNullOrEmpty(bonusDropId)
                && (effectiveBoss || rng.NextDouble() < ClampChance((effectiveElite ? 0.65 : 0.35) * luck)))
            {
                int bonusQty = effectiveBoss ? rng.Next(2, 5) : rng.Next(1, 3);
                TryAddCandidate(drops, bonusDropId, bonusQty, effectiveBoss);
            }

            // Recurso complementar (garante cobertura equilibrada de res_metals / res_minerals)
            string otherResId = string.Equals(primaryResourceId, "res_metals", StringComparison.OrdinalIgnoreCase)
                ? "res_minerals"
                : "res_metals";
            if (effectiveBoss || rng.NextDouble() < ClampChance((effectiveElite ? 0.70 : 0.45) * luck))
                TryAddCandidate(drops, otherResId, effectiveBoss ? rng.Next(2, 5) : rng.Next(1, 3), effectiveBoss);

            // Gemas T1..T6 escaladas pelo nivel e patente
            double gemChance = effectiveBoss ? 1.0 : (effectiveElite ? 0.55 : 0.25);
            if (effectiveBoss || rng.NextDouble() < ClampChance(gemChance * luck))
            {
                int gemCount = effectiveBoss && rng.NextDouble() < ClampChance(0.45 * luck) ? 2 : 1;
                for (int g = 0; g < gemCount; g++)
                    TryAddCandidate(drops, PickGemId(effectiveLevel, effectiveElite, effectiveBoss, rng), 1, effectiveBoss);
            }

            // Pocoes tematicas (somente IDs reais do ItemCatalog)
            double potChance = effectiveBoss ? 1.0 : (effectiveElite ? 0.50 : 0.25);
            if (effectiveBoss || rng.NextDouble() < ClampChance(potChance * luck))
                TryAddCandidate(drops, PickPotionId(effectiveElite, effectiveBoss, rng), 1, effectiveBoss);

            // Equipamentos 6 Tiers em Elite / ApexBoss
            if (effectiveBoss)
            {
                AddSixTierEquipmentDrops(drops, planetId, effectiveLevel, 3, true, true, rng, luck, luckF);
            }
            else if (effectiveElite && rng.NextDouble() < ClampChance(0.50 * luck))
            {
                AddSixTierEquipmentDrops(drops, planetId, effectiveLevel, 2, true, false, rng, luck, luckF);
            }

            // Blueprint: preserva escala exata de -59% (species.BlueprintDropChance x RollOrbitalShipBlueprintDrop)
            float speciesBpChance = species != null
                ? Math.Max(0f, Math.Min(1f, species.BlueprintDropChance))
                : (effectiveBoss ? 0.45f : (effectiveElite ? 0.16f : 0.05f));

            if (speciesBpChance > 0f && rng.NextDouble() < speciesBpChance)
                TryRollOrbitalBlueprint(drops, effectiveBoss, effectiveElite, dangerTier, rng, luckF);
        }

        private static void RollSanctuaryGuardianLoot(
            List<SpaceLootCandidate> drops,
            string planetId,
            int level,
            int dangerTier,
            bool isBoss,
            Random rng,
            double luck,
            float luckF)
        {
            TryAddCandidate(drops, "ore_crystal", rng.Next(2, 5) + (dangerTier / 2), isBoss);
            TryAddCandidate(drops, "res_minerals", rng.Next(3, 7) + dangerTier, isBoss);
            TryAddCandidate(drops, "res_metals", rng.Next(2, 6) + dangerTier, isBoss);
            TryAddCandidate(drops, PickGemId(level, true, isBoss, rng), 1, isBoss);
            TryAddCandidate(drops, PickPotionId(true, isBoss, rng), 1, isBoss);

            if (isBoss || rng.NextDouble() < ClampChance(0.55 * luck))
                AddSixTierEquipmentDrops(drops, planetId, level, isBoss ? 3 : 2, true, isBoss, rng, luck, luckF);

            TryRollOrbitalBlueprint(drops, isBoss, true, dangerTier, rng, luckF);
        }

        private static void RollBountyBonusLoot(
            List<SpaceLootCandidate> drops,
            int dangerTier,
            int level,
            bool isElite,
            bool isBoss,
            Random rng,
            double luck,
            float luckF)
        {
            TryAddCandidate(drops, "res_metals", rng.Next(2, 5) + dangerTier, isBoss);
            TryAddCandidate(drops, "res_minerals", rng.Next(1, 4) + (dangerTier / 2), isBoss);
            TryAddCandidate(drops, "ore_meteor", rng.Next(1, 3), isBoss);

            if (isBoss || rng.NextDouble() < ClampChance(0.30 * luck))
                TryAddCandidate(drops, PickGemId(level, isElite, isBoss, rng), 1, isBoss);

            if (rng.NextDouble() < ClampChance(0.40 * luck))
                TryAddCandidate(drops, PickPotionId(isElite, isBoss, rng), 1, isBoss);

            TryRollOrbitalBlueprint(drops, isBoss, isElite, dangerTier, rng, luckF);
        }

        private static void ResolveSpaceMonsterProfile(
            string speciesId,
            out string primaryDropId,
            out string secondaryOreId,
            out string primaryResourceId,
            out string bonusDropId)
        {
            string key = string.IsNullOrWhiteSpace(speciesId) ? string.Empty : speciesId.Trim().ToLowerInvariant();
            switch (key)
            {
                case "sm_alien_fish":
                    primaryDropId = "drop_slime";
                    secondaryOreId = "ore_crystal";
                    primaryResourceId = "res_organic";
                    bonusDropId = "res_minerals";
                    break;
                case "sm_phantom_jellyfish":
                    primaryDropId = "drop_slime";
                    secondaryOreId = "ore_crystal";
                    primaryResourceId = "res_minerals";
                    bonusDropId = "drop_void";
                    break;
                case "sm_space_cephalopod":
                    primaryDropId = "drop_slime";
                    secondaryOreId = "ore_crystal";
                    primaryResourceId = "res_minerals";
                    bonusDropId = "drop_void";
                    break;
                case "sm_celestial_bird":
                    primaryDropId = "drop_magma";
                    secondaryOreId = "ore_crystal";
                    primaryResourceId = "res_minerals";
                    bonusDropId = "ore_meteor";
                    break;
                case "sm_thalassodraco":
                    primaryDropId = "drop_magma";
                    secondaryOreId = "ore_meteor";
                    primaryResourceId = "res_metals";
                    bonusDropId = "ore_crystal";
                    break;
                case "sm_whale_veil":
                    primaryDropId = "drop_slime";
                    secondaryOreId = "ore_crystal";
                    primaryResourceId = "res_minerals";
                    bonusDropId = "res_organic";
                    break;
                case "sm_leviathan_evo":
                    primaryDropId = "drop_void";
                    secondaryOreId = "ore_crystal";
                    primaryResourceId = "res_metals";
                    bonusDropId = "ore_meteor";
                    break;
                case "sm_draco_obsidianus":
                    primaryDropId = "drop_magma";
                    secondaryOreId = "ore_meteor";
                    primaryResourceId = "res_metals";
                    bonusDropId = "drop_void";
                    break;
                case "sm_sakura_dragon":
                    primaryDropId = "drop_void";
                    secondaryOreId = "ore_crystal";
                    primaryResourceId = "res_minerals";
                    bonusDropId = "drop_magma";
                    break;
                case "sm_void_hierophant":
                    primaryDropId = "drop_void";
                    secondaryOreId = "ore_meteor";
                    primaryResourceId = "res_metals";
                    bonusDropId = "ore_crystal";
                    break;
                case "sm_cosmic_dragon":
                    primaryDropId = "drop_void";
                    secondaryOreId = "ore_meteor";
                    primaryResourceId = "res_metals";
                    bonusDropId = "drop_magma";
                    break;
                default:
                    primaryDropId = "drop_void";
                    secondaryOreId = "ore_crystal";
                    primaryResourceId = "res_metals";
                    bonusDropId = "res_minerals";
                    break;
            }
        }

        private static void AddSixTierEquipmentDrops(
            List<SpaceLootCandidate> drops,
            string planetId,
            int level,
            int defeatedCount,
            bool isElite,
            bool isBoss,
            Random rng,
            double luck,
            float luckF)
        {
            var gearIds = SixTierLootAndShopCatalog.RollBattleSixTierEquipmentDrops(
                planetId,
                level,
                defeatedCount,
                isBoss,
                rng,
                luckF);
            if (gearIds == null) return;

            for (int i = 0; i < gearIds.Count; i++)
            {
                string gearId = gearIds[i];
                if (string.IsNullOrWhiteSpace(gearId)) continue;
                ItemQuality quality = RollEquipmentQuality(isBoss, isElite, rng, luck);
                TryAddCandidate(drops, gearId, 1, isBoss, quality, false);
            }
        }

        private static void TryRollOrbitalBlueprint(
            List<SpaceLootCandidate> drops,
            bool isBoss,
            bool isElite,
            int dangerTier,
            Random rng,
            float luckF)
        {
            RolledDropResult bp = ShipBlueprintDropRules.RollOrbitalShipBlueprintDrop(
                isBoss,
                isElite,
                dangerTier,
                rng,
                luckF);
            if (bp == null || string.IsNullOrWhiteSpace(bp.ItemId) || bp.Quantity <= 0)
                return;

            TryAddCandidate(drops, bp.ItemId, bp.Quantity, isBoss, ItemQuality.Normal, true);
        }

        private static void TryAddCandidate(
            List<SpaceLootCandidate> list,
            string itemId,
            int qty,
            bool effectiveBoss,
            ItemQuality quality = ItemQuality.Normal,
            bool isBp = false)
        {
            if (list == null || string.IsNullOrWhiteSpace(itemId) || qty <= 0)
                return;

            var def = ItemCatalog.Get(itemId);
            if (def == null)
                return;

            bool isBossUnique = BossUniqueItemRules.IsBossExclusive(def);
            if (isBossUnique && !effectiveBoss)
                return;

            string canonicalId = string.IsNullOrEmpty(def.Id) ? itemId : def.Id;
            bool blueprintFlag = isBp || canonicalId.StartsWith("bp_ship_", StringComparison.OrdinalIgnoreCase);

            for (int i = 0; i < list.Count; i++)
            {
                var existing = list[i];
                if (existing == null) continue;
                if (string.Equals(existing.ItemId, canonicalId, StringComparison.OrdinalIgnoreCase)
                    && existing.Quality == quality)
                {
                    existing.Quantity = SaturatingAdd(existing.Quantity, qty);
                    existing.IsBlueprint = existing.IsBlueprint || blueprintFlag;
                    existing.IsBossUnique = existing.IsBossUnique || isBossUnique;
                    return;
                }
            }

            list.Add(new SpaceLootCandidate(canonicalId, qty, quality, blueprintFlag, isBossUnique));
        }

        private static string PickPotionId(bool isElite, bool isBoss, Random rng)
        {
            string[] pool = isBoss ? BossPotionPool : (isElite ? ElitePotionPool : NormalPotionPool);
            return pool[rng.Next(pool.Length)];
        }

        private static string PickGemId(int level, bool isElite, bool isBoss, Random rng)
        {
            int tier = 1 + (Math.Max(1, level) - 1) / 10;
            if (isBoss) tier += 1;
            else if (isElite && rng.NextDouble() < 0.25) tier += 1;
            tier = Math.Max(1, Math.Min(GemSocketCatalog.TierCount, tier));

            IReadOnlyList<string> ids = GemSocketCatalog.GetAllGemIdsForTier(tier);
            return ids[rng.Next(ids.Count)];
        }

        private static ItemQuality RollEquipmentQuality(bool isBoss, bool isElite, Random rng, double luck)
        {
            double roll = rng.NextDouble();
            if (isBoss)
            {
                if (roll < ClampChance(0.18 * luck)) return ItemQuality.Cosmic;
                if (roll < ClampChance(0.55 * luck)) return ItemQuality.Gold;
                return ItemQuality.Silver;
            }
            if (isElite)
            {
                if (roll < ClampChance(0.05 * luck)) return ItemQuality.Cosmic;
                if (roll < ClampChance(0.24 * luck)) return ItemQuality.Gold;
                if (roll < ClampChance(0.62 * luck)) return ItemQuality.Silver;
                return ItemQuality.Normal;
            }
            if (roll < ClampChance(0.18 * luck)) return ItemQuality.Silver;
            return ItemQuality.Normal;
        }

        private static int ResolveDangerTier(string planetId, int level)
        {
            int planetTier = SixTierLootAndShopCatalog.GetPlanetPrimaryTier(planetId);
            int levelTier = Math.Max(1, Math.Min(6, (level + 7) / 8));
            return Math.Max(1, Math.Min(6, Math.Max(planetTier, levelTier)));
        }

        private static bool IsCapacityRejectReason(InventoryRejectReason reason)
        {
            return reason == InventoryRejectReason.GridFull
                || reason == InventoryRejectReason.WeightExceeded;
        }

        private static void MergeIntoOverflowMailbox(
            InventorySystem inv,
            string itemId,
            ItemQuality quality,
            int quantity)
        {
            if (inv == null || string.IsNullOrEmpty(itemId) || quantity <= 0)
                return;
            if (inv.OverflowMailbox == null)
                inv.OverflowMailbox = new List<ItemStack>();

            int remaining = quantity;
            for (int i = 0; i < inv.OverflowMailbox.Count && remaining > 0; i++)
            {
                var existing = inv.OverflowMailbox[i];
                if (existing == null || existing.Quantity <= 0) continue;
                if (!string.Equals(existing.ItemId, itemId, StringComparison.OrdinalIgnoreCase)) continue;
                if (existing.Quality != quality) continue;
                if (existing.Quantity == int.MaxValue) continue;

                long room = (long)int.MaxValue - existing.Quantity;
                int add = (int)Math.Min(remaining, room);
                existing.Quantity += add;
                remaining -= add;
            }

            if (remaining > 0)
            {
                inv.OverflowMailbox.Add(new ItemStack
                {
                    ItemId = itemId,
                    Quality = quality,
                    Quantity = remaining
                });
            }
        }

        private static double ClampChance(double value)
        {
            if (double.IsNaN(value) || value <= 0.0) return 0.0;
            return value >= 1.0 ? 1.0 : value;
        }

        private static int SaturatingAdd(int current, int delta)
        {
            long sum = (long)current + delta;
            if (sum >= int.MaxValue) return int.MaxValue;
            if (sum <= 0) return 0;
            return (int)sum;
        }
    }
}
