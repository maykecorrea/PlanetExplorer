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
            public string ItemId;
            public int Quantity;
            public bool IsPotion;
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
            var result = new BatchUseResult();
            if (selectedIds == null || selectedIds.Count == 0 || inv == null || inv.GridPlacements == null || tryUseOne == null)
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

                snapshots.Add(new UsePlacementSnapshot
                {
                    ItemId = p.ItemId,
                    Quantity = p.Quantity,
                    IsPotion = IsPotionOrMedicalItem(def)
                });
            }

            for (int i = 0; i < snapshots.Count; i++)
            {
                var entry = snapshots[i];
                result.StacksAttempted++;

                for (int n = 0; n < entry.Quantity; n++)
                {
                    var outcome = tryUseOne(entry.ItemId);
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
