using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Items
{
    public struct InventoryBatchSummary
    {
        public int SelectedSlots;
        public int DeletableSlots;
        public int DeletableUnits;
        public int ProtectedSlots;
        public int UsableSlots;
        public int UsableUnits;
    }

    public struct RemovedBatchItemEntry
    {
        public string ItemId;
        public ItemQuality Quality;
        public int Quantity;
    }

    public struct BatchDeleteResult
    {
        public int RemovedStacks;
        public int RemovedUnits;
        public int SkippedProtected;
        public List<RemovedBatchItemEntry> RemovedItems;
    }

    public struct BatchUseResult
    {
        public int TotalUsed;
        public int TotalSkipped;
        public int StacksAttempted;
        public int PotionsUsed;
        public string LastBlockReason;
    }

    /// <summary>
    /// Regras puras (Core) para selecao multipla por checkbox no inventario:
    /// resumo, exclusao segura em lote por PlacementId exato e uso em lote com parada imediata ao bloquear.
    /// </summary>
    public static class InventoryMultiSelectRules
    {
        private struct DeletePlacementSnapshot
        {
            public string PlacementId;
            public string ItemId;
            public ItemQuality Quality;
            public int Quantity;
        }

        private struct UsePlacementSnapshot
        {
            public string PlacementId;
            public string ItemId;
            public int Quantity;
            public bool IsPotion;
            public int OriginalIndex;
            public string ConflictGroupKey;
            public int PrimaryRank;
            public int SecondaryRank;
            public float Magnitude;
            public float DurationSeconds;
        }

        private static int CompareFloatDescending(float a, float b)
        {
            if (b > a + 0.01f) return 1;
            if (a > b + 0.01f) return -1;
            return 0;
        }

        private static float ComputePotionBuffMagnitude(PotionBuffDefinition buffDef)
        {
            return buffDef.BonusAtkFlat * 12f
                   + buffDef.BonusAtkPercent * 500f
                   + buffDef.BonusMagFlat * 12f
                   + buffDef.BonusMagPercent * 500f
                   + buffDef.BonusDefFlat * 10f
                   + buffDef.DamageReductionPct * 500f
                   + buffDef.BonusSpeedFlat * 16f
                   + buffDef.BonusHastePct * 400f
                   + buffDef.BonusMoveRange * 40f
                   + buffDef.BonusMaxHp * 1.2f
                   + buffDef.BonusMaxMp * 1.5f
                   + buffDef.BonusCritChance * 400f
                   + buffDef.BonusCritDamage * 200f
                   + buffDef.BonusHitChance * 200f
                   + buffDef.RegenHpPerSecond * 15f
                   + buffDef.RegenHpPercentPerSecond * 2500f
                   + buffDef.InstantHealHp * 1.0f
                   + buffDef.InstantRestoreMp * 1.5f
                   + buffDef.InstantCtBoost * 2.0f
                   + (buffDef.CanReviveDowned ? 300f : 0f)
                   + (buffDef.CleanseAllDebuffs ? 200f : 0f)
                   + (buffDef.GrantsDebuffImmunity ? 250f : 0f)
                   + buffDef.XpMultiplierBonus * 300f
                   + buffDef.JpMultiplierBonus * 300f
                   + buffDef.GoldMultiplierBonus * 250f
                   + buffDef.CrystalDustMultiplierBonus * 250f;
        }

        private static void PopulateUseSortMetadata(ItemDefinition def, ref UsePlacementSnapshot snapshot)
        {
            if (def == null)
            {
                snapshot.ConflictGroupKey = string.Empty;
                return;
            }

            if (def.Category == ItemCategory.Food)
            {
                string familyId = ItemCatalog.GetBaseFoodFamilyId(def.Id);
                snapshot.ConflictGroupKey = def.IsSpecialFood
                    ? (def.IsDrink ? "special_drink" : "special_food")
                    : $"food:{familyId.ToLowerInvariant()}";
                snapshot.PrimaryRank = (def.IsSuperiorQuality || ItemCatalog.IsSuperiorFoodId(def.Id)) ? 1 : 0;
                snapshot.SecondaryRank = (int)def.RarityTier;
                snapshot.Magnitude = ConsumableAndFoodRules.ComputeFoodBuffMagnitude(
                    def.BuffAtk, def.BuffMag, def.BuffDef, def.BuffSpeed,
                    def.BuffMaxHp, def.BuffMaxMp, def.BuffCritChance, def.BuffHitChance);
                snapshot.DurationSeconds = def.BuffDurationSeconds > 0f
                    ? def.BuffDurationSeconds
                    : (def.IsSpecialFood ? 1200f : 600f);
                return;
            }

            var buffDef = PotionBuffSystem.Get(def.Id);
            if (buffDef != null)
            {
                snapshot.ConflictGroupKey = $"potion:{(int)buffDef.Category}";
                snapshot.PrimaryRank = buffDef.Tier;
                snapshot.SecondaryRank = (int)def.RarityTier;
                snapshot.Magnitude = ComputePotionBuffMagnitude(buffDef);
                snapshot.DurationSeconds = buffDef.DurationSeconds;
                return;
            }

            var healSpec = Combat.CombatEarlyGameBalanceSystem.GetHealingPotionSpec(def.Id);
            if (healSpec != null)
            {
                snapshot.ConflictGroupKey = $"potion:{(int)PotionBuffCategory.VitalityRegen}";
                snapshot.PrimaryRank = healSpec.Tier;
                snapshot.SecondaryRank = (int)def.RarityTier;
                snapshot.Magnitude = (healSpec.TotalPercentRestored + healSpec.TotalManaPercentRestored) * 1000f;
                snapshot.DurationSeconds = Math.Max(healSpec.DurationSeconds, healSpec.ManaDurationSeconds);
                return;
            }

            var manaSpec = Combat.CombatEarlyGameBalanceSystem.GetManaPotionSpec(def.Id);
            if (manaSpec != null)
            {
                snapshot.ConflictGroupKey = $"potion:{(int)PotionBuffCategory.ManaRegen}";
                snapshot.PrimaryRank = manaSpec.Tier;
                snapshot.SecondaryRank = (int)def.RarityTier;
                snapshot.Magnitude = manaSpec.TotalManaPercentRestored * 1000f;
                snapshot.DurationSeconds = manaSpec.DurationSeconds;
                return;
            }

            snapshot.ConflictGroupKey = $"item:{def.Id.ToLowerInvariant()}";
            snapshot.PrimaryRank = 0;
            snapshot.SecondaryRank = (int)def.RarityTier;
            snapshot.Magnitude = def.HealHp + def.RestoreMp * 1.5f + def.CtBoost * 2f;
            snapshot.DurationSeconds = 0f;
        }

        private static void SortStrongestFirstPerGroup(List<UsePlacementSnapshot> snapshots)
        {
            if (snapshots == null || snapshots.Count < 2) return;

            var groups = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < snapshots.Count; i++)
            {
                string key = snapshots[i].ConflictGroupKey;
                if (string.IsNullOrEmpty(key)) continue;
                if (!groups.TryGetValue(key, out var indices))
                {
                    indices = new List<int>(2);
                    groups[key] = indices;
                }
                indices.Add(i);
            }

            foreach (var kvp in groups)
            {
                var indices = kvp.Value;
                if (indices.Count < 2) continue;

                var groupItems = new List<UsePlacementSnapshot>(indices.Count);
                for (int i = 0; i < indices.Count; i++)
                    groupItems.Add(snapshots[indices[i]]);

                groupItems.Sort((a, b) =>
                {
                    int cmp = b.PrimaryRank.CompareTo(a.PrimaryRank);
                    if (cmp != 0) return cmp;
                    cmp = b.SecondaryRank.CompareTo(a.SecondaryRank);
                    if (cmp != 0) return cmp;
                    cmp = CompareFloatDescending(a.Magnitude, b.Magnitude);
                    if (cmp != 0) return cmp;
                    cmp = CompareFloatDescending(a.DurationSeconds, b.DurationSeconds);
                    if (cmp != 0) return cmp;
                    return a.OriginalIndex.CompareTo(b.OriginalIndex);
                });

                for (int i = 0; i < indices.Count; i++)
                    snapshots[indices[i]] = groupItems[i];
            }
        }

        public static bool IsBatchUsableItem(ItemDefinition def)
        {
            return def != null && ConsumableAndFoodRules.IsDirectDoubleClickConsumable(def);
        }

        public static bool IsBatchDeletableItem(ItemDefinition def)
        {
            return def != null && def.CanDiscard && !def.IsStoryBound && !HistoricalItemRules.IsProtected(def);
        }

        private static bool IsPotionOrMedicalItem(ItemDefinition def)
        {
            return def != null && (PotionBuffSystem.IsBuffPotion(def.Id) || def.IsMedicalSupply);
        }

        private static bool IsValidPlacement(InventoryGridPlacement placement)
        {
            return placement != null
                   && !string.IsNullOrWhiteSpace(placement.PlacementId)
                   && !string.IsNullOrEmpty(placement.ItemId)
                   && placement.Quantity > 0;
        }

        private static HashSet<string> BuildCaseInsensitiveLookup(HashSet<string> selectedIds)
        {
            var lookup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in selectedIds)
            {
                if (!string.IsNullOrWhiteSpace(id))
                    lookup.Add(id);
            }
            return lookup;
        }

        public static void PruneMissingPlacements(HashSet<string> selectedIds, InventorySystem inv)
        {
            if (selectedIds == null || selectedIds.Count == 0) return;
            if (inv == null || inv.GridPlacements == null || inv.GridPlacements.Count == 0)
            {
                selectedIds.Clear();
                return;
            }

            var liveIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < inv.GridPlacements.Count; i++)
            {
                var p = inv.GridPlacements[i];
                if (IsValidPlacement(p))
                    liveIds.Add(p.PlacementId);
            }

            selectedIds.RemoveWhere(id => string.IsNullOrWhiteSpace(id) || !liveIds.Contains(id));
        }

        public static InventoryBatchSummary SummarizeSelection(HashSet<string> selectedIds, InventorySystem inv)
        {
            var summary = new InventoryBatchSummary();
            if (selectedIds == null || selectedIds.Count == 0 || inv == null || inv.GridPlacements == null)
                return summary;

            var lookup = BuildCaseInsensitiveLookup(selectedIds);
            if (lookup.Count == 0) return summary;

            for (int i = 0; i < inv.GridPlacements.Count; i++)
            {
                var p = inv.GridPlacements[i];
                if (!IsValidPlacement(p) || !lookup.Remove(p.PlacementId))
                    continue;

                summary.SelectedSlots++;
                var def = ItemCatalog.Get(p.ItemId);

                if (IsBatchDeletableItem(def))
                {
                    summary.DeletableSlots++;
                    summary.DeletableUnits += p.Quantity;
                }
                else
                {
                    summary.ProtectedSlots++;
                }

                if (IsBatchUsableItem(def))
                {
                    summary.UsableSlots++;
                    summary.UsableUnits += p.Quantity;
                }
            }

            return summary;
        }

        public static BatchDeleteResult ExecuteBatchDelete(HashSet<string> selectedIds, InventorySystem inv)
        {
            var result = new BatchDeleteResult
            {
                RemovedItems = new List<RemovedBatchItemEntry>()
            };

            if (selectedIds == null || selectedIds.Count == 0 || inv == null || inv.GridPlacements == null)
                return result;

            inv.EnsureGridSynchronized();

            var lookup = BuildCaseInsensitiveLookup(selectedIds);
            if (lookup.Count == 0)
            {
                PruneMissingPlacements(selectedIds, inv);
                return result;
            }

            var snapshots = new List<DeletePlacementSnapshot>();
            for (int i = 0; i < inv.GridPlacements.Count; i++)
            {
                var p = inv.GridPlacements[i];
                if (!IsValidPlacement(p) || !lookup.Remove(p.PlacementId))
                    continue;

                snapshots.Add(new DeletePlacementSnapshot
                {
                    PlacementId = p.PlacementId,
                    ItemId = p.ItemId,
                    Quality = p.Quality,
                    Quantity = p.Quantity
                });
            }

            for (int i = 0; i < snapshots.Count; i++)
            {
                var entry = snapshots[i];
                var def = ItemCatalog.Get(entry.ItemId);
                if (!IsBatchDeletableItem(def))
                {
                    result.SkippedProtected++;
                    continue;
                }

                if (inv.RemovePlacement(entry.PlacementId, -1))
                {
                    result.RemovedStacks++;
                    result.RemovedUnits += entry.Quantity;
                    result.RemovedItems.Add(new RemovedBatchItemEntry
                    {
                        ItemId = entry.ItemId,
                        Quality = entry.Quality,
                        Quantity = entry.Quantity
                    });
                }
            }

            inv.EnsureGridSynchronized();
            PruneMissingPlacements(selectedIds, inv);
            return result;
        }

        public static BatchUseResult ExecuteBatchUse(
            HashSet<string> selectedIds,
            InventorySystem inv,
            Func<string, (bool used, string reason)> tryUseOne)
        {
            if (tryUseOne == null)
                return new BatchUseResult();

            return ExecuteBatchUse(selectedIds, inv, (itemId, _) => tryUseOne(itemId));
        }

        /// <summary>
        /// Executa uso em lote entregando (itemId, placementId) para permitir consumo exato do slot marcado,
        /// ordenando buffs da mesma categoria do mais forte para o mais fraco e preservando a ordem relativa nos demais.
        /// </summary>
        public static BatchUseResult ExecuteBatchUse(
            HashSet<string> selectedIds,
            InventorySystem inv,
            Func<string, string, (bool used, string reason)> tryUseOnePlacement)
        {
            var result = new BatchUseResult();
            if (selectedIds == null || selectedIds.Count == 0 || inv == null || inv.GridPlacements == null || tryUseOnePlacement == null)
                return result;

            inv.EnsureGridSynchronized();

            var lookup = BuildCaseInsensitiveLookup(selectedIds);
            if (lookup.Count == 0)
            {
                PruneMissingPlacements(selectedIds, inv);
                return result;
            }

            var snapshots = new List<UsePlacementSnapshot>();
            for (int i = 0; i < inv.GridPlacements.Count; i++)
            {
                var p = inv.GridPlacements[i];
                if (!IsValidPlacement(p) || !lookup.Remove(p.PlacementId))
                    continue;

                var def = ItemCatalog.Get(p.ItemId);
                if (!IsBatchUsableItem(def))
                    continue;

                var snapshot = new UsePlacementSnapshot
                {
                    PlacementId = p.PlacementId,
                    ItemId = p.ItemId,
                    Quantity = p.Quantity,
                    IsPotion = IsPotionOrMedicalItem(def),
                    OriginalIndex = snapshots.Count
                };
                PopulateUseSortMetadata(def, ref snapshot);
                snapshots.Add(snapshot);
            }

            SortStrongestFirstPerGroup(snapshots);

            for (int i = 0; i < snapshots.Count; i++)
            {
                var entry = snapshots[i];
                result.StacksAttempted++;

                for (int n = 0; n < entry.Quantity; n++)
                {
                    var outcome = tryUseOnePlacement(entry.ItemId, entry.PlacementId);
                    if (outcome.used)
                    {
                        result.TotalUsed++;
                        if (entry.IsPotion)
                            result.PotionsUsed++;
                    }
                    else
                    {
                        result.LastBlockReason = outcome.reason;
                        result.TotalSkipped += entry.Quantity - n;
                        break;
                    }
                }
            }

            inv.EnsureGridSynchronized();
            PruneMissingPlacements(selectedIds, inv);
            return result;
        }
    }
}
