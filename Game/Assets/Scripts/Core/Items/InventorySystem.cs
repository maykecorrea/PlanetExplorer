using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Items
{
    public enum InventoryRejectReason
    {
        None = 0,
        InvalidItem = 1,
        WeightExceeded = 2,
        GridFull = 3
    }

    /// <summary>Modo de ordenação da grade do inventário (persistido nas configurações).</summary>
    public enum InventorySortMode
    {
        Manual = 0,
        TierDescending = 1,     // Maior tier/raridade primeiro
        TierAscending = 2,      // Menor tier/raridade primeiro
        TypeThenTierDesc = 3,   // Agrupado por tipo (Equip, Poção, Comida, Bebida, Gema, Minério, Drops, Nave, Cultivo) + tier maior→menor
        TypeThenTierAsc = 4     // Agrupado por tipo + tier menor→maior
    }

    /// <summary>Filtro/agrupamento visual por categoria/tipo de item na grade do inventário.</summary>
    public enum InventoryItemTypeFilter
    {
        All = 0,
        Equipment = 1,
        Potions = 2,
        Food = 3,
        Drinks = 4,
        Gems = 5,
        Ores = 6,
        Drops = 7,
        ShipParts = 8,
        Farming = 9
    }

    /// <summary>Filtro de subcategoria para o inventário exclusivo da Fazenda.</summary>
    public enum FarmInventoryCategoryFilter
    {
        All = 0,
        Seeds = 1,
        Crops = 2,
        Livestock = 3,
        Supplies = 4
    }

    /// <summary>Filtro de subcategoria para o inventário exclusivo de Itens Históricos / Missão.</summary>
    public enum HistoricalInventoryCategoryFilter
    {
        All = 0,
        Crystals = 1,
        KeysAndRelics = 2,
        Equipment = 3,
        Fragments = 4
    }

    [Serializable]
    public class ItemStack
    {
        public string ItemId;
        public ItemQuality Quality;
        public int Quantity;
    }

    [Serializable]
    public class InventoryGridPlacement
    {
        public string PlacementId;
        public string ItemId;
        public ItemQuality Quality;
        public int Quantity;
        public int GridX;
        public int GridY;
        public int Width = 1;
        public int Height = 1;
    }

    [Serializable]
    public sealed class UnitMountAssignment
    {
        public string UnitId = "";
        public string MountId = "";
    }

    /// <summary>
    /// Inventário em Grade Tetris 10x8 com Peso Máximo (R10), sincronização 1:1 com Stacks,
    /// serialização compatível com JsonUtility e disparo de evento bilíngue ao exceder capacidade.
    /// </summary>
    [Serializable]
    public class InventorySystem
    {
        public const int GridColumns = 10;
        public const int GridRows = 8;
        public const float BaseMaxWeight = 175f;

        public int Gold = 400;
        public int MaxSlots = 48;
        public float MaxWeight = BaseMaxWeight;
        /// <summary>Modo mochila infinita (QA/ADM): remove limites de peso, slots e altura fixa 10×8, expandindo linhas dinamicamente.</summary>
        public bool InfiniteBackpack;
        public GameLanguage PreferredLanguage = GameLanguage.BR;
        public List<ItemStack> Stacks = new List<ItemStack>();
        public List<InventoryGridPlacement> GridPlacements = new List<InventoryGridPlacement>();
        /// <summary>Itens que não couberam na grade após migrar pilhas ilegais (ex.: equipamento com Quantity &gt; MaxStack em save antigo). Persistido no save; sem perda.</summary>
        public List<ItemStack> OverflowMailbox = new List<ItemStack>();
        /// <summary>Coleção exclusiva de Pets Companheiros (0 kg, 0 espaço na grade Tetris e fora de MaxSlots). Persistida no save e compatível com v1..v8.</summary>
        public List<string> OwnedPetIds = new List<string>();
        /// <summary>Coleção exclusiva de Montarias (0 kg, 0 espaço na grade Tetris e fora de MaxSlots). Persistida no save e compatível com v1..v8.</summary>
        public List<string> OwnedMountIds = new List<string>();
        /// <summary>ID da montaria atualmente equipada (vazio quando nenhuma estiver selecionada). Persistido no save e compatível com v1..v8.</summary>
        public string EquippedMountId = "";
        /// <summary>Montaria equipada individualmente por personagem da PT (UnitId -> MountId). Persistido no save via JsonUtility.</summary>
        public List<UnitMountAssignment> EquippedMountsByUnit = new List<UnitMountAssignment>();
        /// <summary>Armazenamento exclusivo da Fazenda (sementes, colheitas, produtos animais e insumos agrícolas/pecuários; 0 kg e 0 espaço na grade Tetris). Persistido no save e compatível com saves antigos.</summary>
        public List<ItemStack> FarmStacks = new List<ItemStack>();
        /// <summary>Armazenamento exclusivo de Itens Históricos / Missão (Cristais do Destino, Chaves, Relíquias, Equipamentos Históricos e Fragmentos; 0 kg e 0 espaço na grade Tetris). Persistido no save e compatível com saves antigos.</summary>
        public List<ItemStack> HistoricalStacks = new List<ItemStack>();

        /// <summary>Número efetivo de linhas da grade (8 no modo padrão; expande automaticamente quando InfiniteBackpack está ativo).</summary>
        public int EffectiveGridRows
        {
            get
            {
                if (!InfiniteBackpack) return GridRows;
                int maxRow = GridRows;
                if (GridPlacements != null)
                {
                    for (int i = 0; i < GridPlacements.Count; i++)
                    {
                        var p = GridPlacements[i];
                        if (p == null || p.Quantity <= 0) continue;
                        int endY = p.GridY + Math.Max(1, p.Height);
                        if (endY + 4 > maxRow) maxRow = endY + 4;
                    }
                }
                return maxRow;
            }
        }

        public event Action<InventoryRejectReason, string> OnInventoryCapacityExceeded;

        public InventorySystem() { }

        public InventorySystem(float maxWeight)
        {
            MaxWeight = maxWeight;
        }

        public string GetUnitEquippedMountId(string unitId)
        {
            if (string.IsNullOrWhiteSpace(unitId) || EquippedMountsByUnit == null)
                return string.Empty;
            string clean = unitId.Trim();
            for (int i = 0; i < EquippedMountsByUnit.Count; i++)
            {
                var entry = EquippedMountsByUnit[i];
                if (entry != null && string.Equals(entry.UnitId, clean, StringComparison.OrdinalIgnoreCase))
                    return entry.MountId ?? string.Empty;
            }
            return string.Empty;
        }

        public void SetUnitEquippedMountId(string unitId, string mountId)
        {
            if (string.IsNullOrWhiteSpace(unitId))
                return;
            if (EquippedMountsByUnit == null)
                EquippedMountsByUnit = new List<UnitMountAssignment>();
            string cleanUnit = unitId.Trim();
            string cleanMount = mountId != null ? mountId.Trim() : string.Empty;
            for (int i = 0; i < EquippedMountsByUnit.Count; i++)
            {
                var entry = EquippedMountsByUnit[i];
                if (entry != null && string.Equals(entry.UnitId, cleanUnit, StringComparison.OrdinalIgnoreCase))
                {
                    entry.UnitId = cleanUnit;
                    entry.MountId = cleanMount;
                    return;
                }
            }
            EquippedMountsByUnit.Add(new UnitMountAssignment { UnitId = cleanUnit, MountId = cleanMount });
        }

        public bool IsCellOccupied(int x, int y)
        {
            if (GridPlacements == null) return false;
            for (int i = 0; i < GridPlacements.Count; i++)
            {
                var p = GridPlacements[i];
                if (p == null || p.Quantity <= 0) continue;
                if (IsZeroSpaceCompartmentId(p.ItemId)) continue;
                int pw = Math.Max(1, p.Width);
                int ph = Math.Max(1, p.Height);
                if (x >= p.GridX && x < p.GridX + pw && y >= p.GridY && y < p.GridY + ph)
                    return true;
            }
            return false;
        }

        public void SeedStarterItems()
        {
            TryAddItemWithReason("seed_turnip", 5, out _);
        }

        public float CurrentWeight
        {
            get
            {
                if (Stacks == null) return 0f;
                double total = 0d;
                for (int i = 0; i < Stacks.Count; i++)
                {
                    var s = Stacks[i];
                    if (s == null || s.Quantity <= 0) continue;
                    var def = ResolveCatalogItem(s.ItemId);
                    if (HistoricalItemRules.IsPet(def)) continue;
                    if (IsFarmItem(def)) continue;
                    if (HistoricalItemRules.IsHistorical(def)) continue;
                    double unitW = def != null ? Math.Max(0d, (double)def.Weight) : 0.25d;
                    total += unitW * (long)s.Quantity;
                }
                return (float)Math.Round(total, 2);
            }
        }

        public int UsedGridCells
        {
            get
            {
                EnsureGridSynchronized();
                long cells = 0;
                for (int i = 0; i < GridPlacements.Count; i++)
                {
                    var p = GridPlacements[i];
                    if (p == null || p.Quantity <= 0) continue;
                    if (IsPetItem(p.ItemId) || IsFarmItem(p.ItemId) || IsHistoricalItem(p.ItemId)) continue;
                    cells += (long)Math.Max(1, p.Width) * Math.Max(1, p.Height);
                }
                return cells > int.MaxValue ? int.MaxValue : (int)cells;
            }
        }

        public static float ComputeMaxWeight(int strength, int stamina, int backpackTier, int siloLevel = 1)
        {
            int strDelta = Math.Max(0, strength - 10);
            int staDelta = Math.Max(0, stamina - 10);
            int packBonus = Math.Max(0, backpackTier - 1) * 25;
            int siloBonus = Math.Max(0, siloLevel - 1) * 15;
            return BaseMaxWeight + strDelta * 2.5f + staDelta * 1.5f + packBonus + siloBonus;
        }

        private static ItemDefinition ResolveCatalogItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            string cleanId = itemId.Trim();
            return ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
        }

        private static string CanonicalizeCatalogItemId(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            string cleanId = itemId.Trim();
            var def = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
            return def != null && !string.IsNullOrEmpty(def.Id) ? def.Id : cleanId;
        }

        private static bool IsZeroSpaceCompartmentId(string itemId) =>
            IsPetItem(itemId) || IsFarmItem(itemId) || IsHistoricalItem(itemId);

        private int CountBagStacksForCapacity()
        {
            if (Stacks == null || Stacks.Count == 0) return 0;
            int count = 0;
            for (int i = 0; i < Stacks.Count; i++)
            {
                var s = Stacks[i];
                if (s != null && s.Quantity > 0 && !IsZeroSpaceCompartmentId(s.ItemId))
                    count++;
            }
            return count;
        }

        public static bool IsPetItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            string cleanId = itemId.Trim();
            var def = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
            return def != null && HistoricalItemRules.IsPet(def);
        }

        public int TotalOwnedPetsCount
        {
            get
            {
                if (OwnedPetIds == null || OwnedPetIds.Count == 0) return 0;
                int count = 0;
                for (int i = 0; i < OwnedPetIds.Count; i++)
                {
                    if (IsPetItem(OwnedPetIds[i]))
                        count++;
                }
                return count;
            }
        }

        public int GetOwnedPetCount(string itemId)
        {
            if (OwnedPetIds == null || string.IsNullOrWhiteSpace(itemId)) return 0;
            string cleanId = itemId.Trim();
            int count = 0;
            for (int i = 0; i < OwnedPetIds.Count; i++)
            {
                string owned = OwnedPetIds[i];
                if (string.IsNullOrWhiteSpace(owned)) continue;
                if (string.Equals(owned.Trim(), cleanId, StringComparison.OrdinalIgnoreCase))
                    count++;
            }
            return count;
        }

        public List<string> GetDistinctOwnedPetIds()
        {
            var result = new List<string>();
            if (OwnedPetIds == null || OwnedPetIds.Count == 0) return result;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < OwnedPetIds.Count; i++)
            {
                string id = OwnedPetIds[i];
                if (!IsPetItem(id)) continue;
                string canonicalId = CanonicalizeCatalogItemId(id);
                if (string.IsNullOrEmpty(canonicalId)) continue;
                if (seen.Add(canonicalId))
                    result.Add(canonicalId);
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        public bool TryAddPetToCollection(string itemId, int quantity = 1)
        {
            if (quantity <= 0 || !IsPetItem(itemId)) return false;
            return AppendPetCopies(itemId, quantity) > 0;
        }

        private int AppendPetCopies(string itemId, int quantity)
        {
            if (quantity <= 0 || string.IsNullOrWhiteSpace(itemId)) return 0;
            string cleanId = itemId.Trim();
            var def = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
            if (def == null || !HistoricalItemRules.IsPet(def)) return 0;
            if (OwnedPetIds == null) OwnedPetIds = new List<string>();
            string canonicalId = !string.IsNullOrEmpty(def.Id) ? def.Id : cleanId;
            for (int q = 0; q < quantity; q++)
                OwnedPetIds.Add(canonicalId);
            return quantity;
        }

        /// <summary>
        /// Migra qualquer Pet encontrado em <see cref="Stacks"/>, <see cref="GridPlacements"/> ou <see cref="OverflowMailbox"/>
        /// para <see cref="OwnedPetIds"/>, preservando o lockstep 1:1 e as coordenadas dos demais itens.
        /// Não é chamado por <see cref="EnsureGridSynchronized"/> (os chamadores executam explicitamente ao carregar ou sincronizar).
        /// </summary>
        public int MigratePetsFromBag()
        {
            if (Stacks == null) Stacks = new List<ItemStack>();
            if (GridPlacements == null) GridPlacements = new List<InventoryGridPlacement>();
            if (OverflowMailbox == null) OverflowMailbox = new List<ItemStack>();
            if (OwnedPetIds == null) OwnedPetIds = new List<string>();

            bool inLockstep = Stacks.Count == GridPlacements.Count;
            if (inLockstep)
            {
                for (int i = 0; i < Stacks.Count; i++)
                {
                    var s = Stacks[i];
                    var p = GridPlacements[i];
                    if (s == null || p == null || s.ItemId != p.ItemId || s.Quality != p.Quality || s.Quantity != p.Quantity)
                    {
                        inLockstep = false;
                        break;
                    }
                }
            }

            int moved = 0;
            if (inLockstep)
            {
                for (int i = Stacks.Count - 1; i >= 0; i--)
                {
                    var s = Stacks[i];
                    if (s == null || !IsPetItem(s.ItemId)) continue;
                    if (s.Quantity > 0)
                        moved += AppendPetCopies(s.ItemId, s.Quantity);
                    Stacks.RemoveAt(i);
                    GridPlacements.RemoveAt(i);
                }
            }
            else
            {
                var stackPetQtyById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = Stacks.Count - 1; i >= 0; i--)
                {
                    var s = Stacks[i];
                    if (s == null || !IsPetItem(s.ItemId)) continue;
                    string canonicalId = CanonicalizeCatalogItemId(s.ItemId);
                    if (s.Quantity > 0 && !string.IsNullOrEmpty(canonicalId))
                    {
                        int added = AppendPetCopies(canonicalId, s.Quantity);
                        if (added > 0)
                        {
                            moved += added;
                            stackPetQtyById.TryGetValue(canonicalId, out int currentQty);
                            long sumQty = (long)currentQty + added;
                            stackPetQtyById[canonicalId] = sumQty > int.MaxValue ? int.MaxValue : (int)sumQty;
                        }
                    }
                    Stacks.RemoveAt(i);
                }

                for (int i = GridPlacements.Count - 1; i >= 0; i--)
                {
                    var p = GridPlacements[i];
                    if (p == null || !IsPetItem(p.ItemId)) continue;
                    string canonicalId = CanonicalizeCatalogItemId(p.ItemId);
                    if (p.Quantity > 0 && !string.IsNullOrEmpty(canonicalId))
                    {
                        stackPetQtyById.TryGetValue(canonicalId, out int remainingFromStacks);
                        if (remainingFromStacks > 0)
                        {
                            int matched = Math.Min(remainingFromStacks, p.Quantity);
                            stackPetQtyById[canonicalId] = remainingFromStacks - matched;
                            int orphanQty = p.Quantity - matched;
                            if (orphanQty > 0)
                                moved += AppendPetCopies(canonicalId, orphanQty);
                        }
                        else
                        {
                            moved += AppendPetCopies(canonicalId, p.Quantity);
                        }
                    }
                    GridPlacements.RemoveAt(i);
                }
            }

            for (int i = OverflowMailbox.Count - 1; i >= 0; i--)
            {
                var st = OverflowMailbox[i];
                if (st == null || !IsPetItem(st.ItemId)) continue;
                if (st.Quantity > 0)
                    moved += AppendPetCopies(st.ItemId, st.Quantity);
                OverflowMailbox.RemoveAt(i);
            }

            if (!inLockstep)
                EnsureGridSynchronized();

            return moved;
        }

        public static bool IsFarmSupplyConsumable(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            return string.Equals(itemId, "item_fertilizer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(itemId, "item_animal_feed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(itemId, "item_medkit", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsShipFuelItem(string itemId)
        {
            return !string.IsNullOrEmpty(itemId)
                && string.Equals(itemId, "item_warp_fuel", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsFarmItem(string itemId)
        {
            var def = ResolveCatalogItem(itemId);
            return IsFarmItem(def);
        }

        public static bool IsFarmItem(ItemDefinition def)
        {
            return def != null && (
                def.Category == ItemCategory.Seed ||
                def.Category == ItemCategory.Crop ||
                def.Category == ItemCategory.AnimalProduct ||
                IsFarmSupplyConsumable(def.Id));
        }

        public static FarmInventoryCategoryFilter ClassifyFarmCategory(ItemDefinition def)
        {
            if (def == null) return FarmInventoryCategoryFilter.All;
            switch (def.Category)
            {
                case ItemCategory.Seed:          return FarmInventoryCategoryFilter.Seeds;
                case ItemCategory.Crop:          return FarmInventoryCategoryFilter.Crops;
                case ItemCategory.AnimalProduct: return FarmInventoryCategoryFilter.Livestock;
                default:
                    return IsFarmSupplyConsumable(def.Id)
                        ? FarmInventoryCategoryFilter.Supplies
                        : FarmInventoryCategoryFilter.All;
            }
        }

        public int TotalFarmItemQuantity
        {
            get
            {
                if (FarmStacks == null || FarmStacks.Count == 0) return 0;
                long total = 0;
                for (int i = 0; i < FarmStacks.Count; i++)
                {
                    var s = FarmStacks[i];
                    if (s == null || s.Quantity <= 0 || string.IsNullOrEmpty(s.ItemId)) continue;
                    total += s.Quantity;
                }
                return total > int.MaxValue ? int.MaxValue : (int)total;
            }
        }

        public int DistinctFarmVarietyCount
        {
            get
            {
                if (FarmStacks == null || FarmStacks.Count == 0) return 0;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < FarmStacks.Count; i++)
                {
                    var s = FarmStacks[i];
                    if (s == null || s.Quantity <= 0 || string.IsNullOrEmpty(s.ItemId)) continue;
                    seen.Add(s.ItemId);
                }
                return seen.Count;
            }
        }

        public int GetFarmCount(string itemId, ItemQuality? qualityFilter = null)
        {
            if (FarmStacks == null || FarmStacks.Count == 0 || string.IsNullOrWhiteSpace(itemId)) return 0;
            string cleanId = itemId.Trim();
            long total = 0;
            for (int i = 0; i < FarmStacks.Count; i++)
            {
                var s = FarmStacks[i];
                if (s == null || s.Quantity <= 0 || string.IsNullOrWhiteSpace(s.ItemId)) continue;
                if (!string.Equals(s.ItemId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase)) continue;
                if (qualityFilter.HasValue && s.Quality != qualityFilter.Value) continue;
                total += s.Quantity;
            }
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        public List<ItemStack> GetFilteredFarmStacks(FarmInventoryCategoryFilter filter = FarmInventoryCategoryFilter.All)
        {
            var result = new List<ItemStack>();
            if (FarmStacks == null || FarmStacks.Count == 0) return result;

            for (int i = 0; i < FarmStacks.Count; i++)
            {
                var s = FarmStacks[i];
                if (s == null || s.Quantity <= 0 || string.IsNullOrEmpty(s.ItemId)) continue;
                var def = ItemCatalog.Get(s.ItemId) ?? ItemCatalog.Get(s.ItemId.ToLowerInvariant());
                if (filter != FarmInventoryCategoryFilter.All)
                {
                    if (def == null || ClassifyFarmCategory(def) != filter)
                        continue;
                }
                result.Add(new ItemStack
                {
                    ItemId = def != null ? def.Id : s.ItemId,
                    Quality = s.Quality,
                    Quantity = s.Quantity
                });
            }

            result.Sort((a, b) =>
            {
                var da = ItemCatalog.Get(a.ItemId) ?? ItemCatalog.Get((a.ItemId ?? string.Empty).ToLowerInvariant());
                var db = ItemCatalog.Get(b.ItemId) ?? ItemCatalog.Get((b.ItemId ?? string.Empty).ToLowerInvariant());
                var ca = ClassifyFarmCategory(da);
                var cb = ClassifyFarmCategory(db);
                int ra = ca == FarmInventoryCategoryFilter.All ? 99 : (int)ca;
                int rb = cb == FarmInventoryCategoryFilter.All ? 99 : (int)cb;
                if (ra != rb) return ra.CompareTo(rb);

                int ta = da != null ? (int)da.RarityTier : (int)EquipmentRarityTier.Normal;
                int tb = db != null ? (int)db.RarityTier : (int)EquipmentRarityTier.Normal;
                if (ta != tb) return tb.CompareTo(ta);

                string na = da != null && !string.IsNullOrEmpty(da.Name) ? da.Name : (a.ItemId ?? string.Empty);
                string nb = db != null && !string.IsNullOrEmpty(db.Name) ? db.Name : (b.ItemId ?? string.Empty);
                int nc = string.Compare(na, nb, StringComparison.OrdinalIgnoreCase);
                if (nc != 0) return nc;

                int qc = ((int)b.Quality).CompareTo((int)a.Quality);
                if (qc != 0) return qc;

                return b.Quantity.CompareTo(a.Quantity);
            });

            return result;
        }

        public bool AddFarmItem(string itemId, int quantity, ItemQuality quality = ItemQuality.Normal)
        {
            if (quantity <= 0) return false;
            var def = ResolveCatalogItem(itemId);
            if (def == null || !IsFarmItem(def)) return false;
            if (FarmStacks == null) FarmStacks = new List<ItemStack>();

            string canonicalId = def.Id;
            int maxStack = Math.Max(1, def.MaxStack);
            long remaining = quantity;

            for (int i = 0; i < FarmStacks.Count && remaining > 0; i++)
            {
                var s = FarmStacks[i];
                if (s == null || s.Quantity <= 0) continue;
                if (string.Equals(s.ItemId, canonicalId, StringComparison.OrdinalIgnoreCase) &&
                    s.Quality == quality &&
                    s.Quantity < maxStack)
                {
                    long room = (long)maxStack - s.Quantity;
                    int add = (int)Math.Min(remaining, room);
                    s.Quantity += add;
                    remaining -= add;
                }
            }

            while (remaining > 0)
            {
                int chunk = (int)Math.Min(remaining, (long)maxStack);
                FarmStacks.Add(new ItemStack
                {
                    ItemId = canonicalId,
                    Quality = quality,
                    Quantity = chunk
                });
                remaining -= chunk;
            }

            return true;
        }

        public bool RemoveFarmItem(string itemId, int quantity, ItemQuality? exactQuality = null)
        {
            if (quantity <= 0 || string.IsNullOrWhiteSpace(itemId) || FarmStacks == null) return false;
            string cleanId = itemId.Trim();
            if (GetFarmCount(cleanId, exactQuality) < quantity) return false;

            int remaining = quantity;
            for (int i = FarmStacks.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var s = FarmStacks[i];
                if (s == null || s.Quantity <= 0 || string.IsNullOrWhiteSpace(s.ItemId)) continue;
                if (!string.Equals(s.ItemId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase)) continue;
                if (exactQuality.HasValue && s.Quality != exactQuality.Value) continue;

                int take = Math.Min(remaining, s.Quantity);
                s.Quantity -= take;
                remaining -= take;
                if (s.Quantity <= 0)
                    FarmStacks.RemoveAt(i);
            }

            return remaining == 0;
        }

        /// <summary>
        /// Migra qualquer item da Fazenda encontrado em <see cref="Stacks"/>, <see cref="GridPlacements"/> ou <see cref="OverflowMailbox"/>
        /// para <see cref="FarmStacks"/> (preservando <see cref="ItemQuality"/>), mantendo o lockstep 1:1 e as coordenadas dos demais itens.
        /// Não é chamado por <see cref="EnsureGridSynchronized"/> (os chamadores executam explicitamente ao carregar ou sincronizar).
        /// </summary>
        public int MigrateFarmItemsFromBag()
        {
            if (Stacks == null) Stacks = new List<ItemStack>();
            if (GridPlacements == null) GridPlacements = new List<InventoryGridPlacement>();
            if (OverflowMailbox == null) OverflowMailbox = new List<ItemStack>();
            if (FarmStacks == null) FarmStacks = new List<ItemStack>();

            bool inLockstep = Stacks.Count == GridPlacements.Count;
            if (inLockstep)
            {
                for (int i = 0; i < Stacks.Count; i++)
                {
                    var s = Stacks[i];
                    var p = GridPlacements[i];
                    if (s == null || p == null || s.ItemId != p.ItemId || s.Quality != p.Quality || s.Quantity != p.Quantity)
                    {
                        inLockstep = false;
                        break;
                    }
                }
            }

            int moved = 0;
            if (inLockstep)
            {
                for (int i = Stacks.Count - 1; i >= 0; i--)
                {
                    var s = Stacks[i];
                    if (s == null || !IsFarmItem(s.ItemId)) continue;
                    if (s.Quantity > 0 && AddFarmItem(s.ItemId, s.Quantity, s.Quality))
                        moved += s.Quantity;
                    Stacks.RemoveAt(i);
                    GridPlacements.RemoveAt(i);
                }
            }
            else
            {
                var movedFarmIdsFromStacks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = Stacks.Count - 1; i >= 0; i--)
                {
                    var s = Stacks[i];
                    if (s == null || !IsFarmItem(s.ItemId)) continue;
                    if (s.Quantity > 0 && AddFarmItem(s.ItemId, s.Quantity, s.Quality))
                    {
                        moved += s.Quantity;
                        movedFarmIdsFromStacks.Add(s.ItemId);
                    }
                    Stacks.RemoveAt(i);
                }

                for (int i = GridPlacements.Count - 1; i >= 0; i--)
                {
                    var p = GridPlacements[i];
                    if (p == null || !IsFarmItem(p.ItemId)) continue;
                    if (p.Quantity > 0 && !movedFarmIdsFromStacks.Contains(p.ItemId))
                    {
                        if (AddFarmItem(p.ItemId, p.Quantity, p.Quality))
                            moved += p.Quantity;
                    }
                    GridPlacements.RemoveAt(i);
                }
            }

            for (int i = OverflowMailbox.Count - 1; i >= 0; i--)
            {
                var st = OverflowMailbox[i];
                if (st == null || !IsFarmItem(st.ItemId)) continue;
                if (st.Quantity > 0 && AddFarmItem(st.ItemId, st.Quantity, st.Quality))
                    moved += st.Quantity;
                OverflowMailbox.RemoveAt(i);
            }

            if (!inLockstep)
                EnsureGridSynchronized();

            return moved;
        }

        public static bool IsHistoricalItem(ItemDefinition def) => HistoricalItemRules.IsHistorical(def);

        public static bool IsHistoricalItem(string itemId)
        {
            var def = ResolveCatalogItem(itemId);
            return HistoricalItemRules.IsHistorical(def);
        }

        public static HistoricalInventoryCategoryFilter ClassifyHistoricalCategory(ItemDefinition def)
        {
            if (def == null) return HistoricalInventoryCategoryFilter.All;
            if (def.Category == ItemCategory.Equipment || def.EquipSlot != EquipmentSlot.None)
                return HistoricalInventoryCategoryFilter.Equipment;
            if (!string.IsNullOrEmpty(def.Id) && DestinyCrystalGems.IsDestinyCrystal(def.Id))
                return HistoricalInventoryCategoryFilter.Crystals;
            if (!string.IsNullOrEmpty(def.Id) && def.Id.StartsWith("frag_", StringComparison.OrdinalIgnoreCase))
                return HistoricalInventoryCategoryFilter.Fragments;
            return HistoricalInventoryCategoryFilter.KeysAndRelics;
        }

        public static HistoricalInventoryCategoryFilter ClassifyHistoricalCategory(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return HistoricalInventoryCategoryFilter.All;
            return ClassifyHistoricalCategory(ItemCatalog.Get(itemId) ?? ItemCatalog.Get(itemId.ToLowerInvariant()));
        }

        public int TotalHistoricalItemQuantity
        {
            get
            {
                if (HistoricalStacks == null || HistoricalStacks.Count == 0) return 0;
                long total = 0;
                for (int i = 0; i < HistoricalStacks.Count; i++)
                {
                    var s = HistoricalStacks[i];
                    if (s == null || s.Quantity <= 0 || string.IsNullOrEmpty(s.ItemId)) continue;
                    total += s.Quantity;
                }
                return total > int.MaxValue ? int.MaxValue : (int)total;
            }
        }

        public int DistinctHistoricalItemCount
        {
            get
            {
                if (HistoricalStacks == null || HistoricalStacks.Count == 0) return 0;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < HistoricalStacks.Count; i++)
                {
                    var s = HistoricalStacks[i];
                    if (s == null || s.Quantity <= 0 || string.IsNullOrEmpty(s.ItemId)) continue;
                    seen.Add(s.ItemId);
                }
                return seen.Count;
            }
        }

        public int GetHistoricalCount(string itemId, ItemQuality? qualityFilter = null)
        {
            if (HistoricalStacks == null || HistoricalStacks.Count == 0 || string.IsNullOrWhiteSpace(itemId)) return 0;
            string cleanId = itemId.Trim();
            long total = 0;
            for (int i = 0; i < HistoricalStacks.Count; i++)
            {
                var s = HistoricalStacks[i];
                if (s == null || s.Quantity <= 0 || string.IsNullOrWhiteSpace(s.ItemId)) continue;
                if (!string.Equals(s.ItemId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase)) continue;
                if (qualityFilter.HasValue && s.Quality != qualityFilter.Value) continue;
                total += s.Quantity;
            }
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        public List<ItemStack> GetFilteredHistoricalStacks(HistoricalInventoryCategoryFilter filter = HistoricalInventoryCategoryFilter.All)
        {
            var result = new List<ItemStack>();
            if (HistoricalStacks == null || HistoricalStacks.Count == 0) return result;

            for (int i = 0; i < HistoricalStacks.Count; i++)
            {
                var s = HistoricalStacks[i];
                if (s == null || s.Quantity <= 0 || string.IsNullOrEmpty(s.ItemId)) continue;
                var def = ItemCatalog.Get(s.ItemId) ?? ItemCatalog.Get(s.ItemId.ToLowerInvariant());
                if (filter != HistoricalInventoryCategoryFilter.All)
                {
                    if (def == null || ClassifyHistoricalCategory(def) != filter)
                        continue;
                }
                result.Add(new ItemStack
                {
                    ItemId = def != null ? def.Id : s.ItemId,
                    Quality = s.Quality,
                    Quantity = s.Quantity
                });
            }

            result.Sort((a, b) =>
            {
                var da = ItemCatalog.Get(a.ItemId) ?? ItemCatalog.Get((a.ItemId ?? string.Empty).ToLowerInvariant());
                var db = ItemCatalog.Get(b.ItemId) ?? ItemCatalog.Get((b.ItemId ?? string.Empty).ToLowerInvariant());
                var ca = ClassifyHistoricalCategory(da);
                var cb = ClassifyHistoricalCategory(db);
                int ra = ca == HistoricalInventoryCategoryFilter.All ? 99 : (int)ca;
                int rb = cb == HistoricalInventoryCategoryFilter.All ? 99 : (int)cb;
                if (ra != rb) return ra.CompareTo(rb);

                string na = da != null && !string.IsNullOrEmpty(da.Name) ? da.Name : (a.ItemId ?? string.Empty);
                string nb = db != null && !string.IsNullOrEmpty(db.Name) ? db.Name : (b.ItemId ?? string.Empty);
                int nc = string.Compare(na, nb, StringComparison.OrdinalIgnoreCase);
                if (nc != 0) return nc;

                int ic = string.Compare(a.ItemId ?? string.Empty, b.ItemId ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                if (ic != 0) return ic;

                int qc = ((int)b.Quality).CompareTo((int)a.Quality);
                if (qc != 0) return qc;

                return b.Quantity.CompareTo(a.Quantity);
            });

            return result;
        }

        public bool AddHistoricalItem(string itemId, int quantity, ItemQuality quality = ItemQuality.Normal)
        {
            if (quantity <= 0) return false;
            var def = ResolveCatalogItem(itemId);
            if (def == null || !IsHistoricalItem(def)) return false;
            if (HistoricalStacks == null) HistoricalStacks = new List<ItemStack>();

            string canonicalId = def.Id;
            int maxStack = Math.Max(1, def.MaxStack);
            long remaining = quantity;

            for (int i = 0; i < HistoricalStacks.Count && remaining > 0; i++)
            {
                var s = HistoricalStacks[i];
                if (s == null || s.Quantity <= 0) continue;
                if (string.Equals(s.ItemId, canonicalId, StringComparison.OrdinalIgnoreCase) &&
                    s.Quality == quality &&
                    s.Quantity < maxStack)
                {
                    long room = (long)maxStack - s.Quantity;
                    int add = (int)Math.Min(remaining, room);
                    s.Quantity += add;
                    remaining -= add;
                }
            }

            while (remaining > 0)
            {
                int chunk = (int)Math.Min(remaining, (long)maxStack);
                HistoricalStacks.Add(new ItemStack
                {
                    ItemId = canonicalId,
                    Quality = quality,
                    Quantity = chunk
                });
                remaining -= chunk;
            }

            return true;
        }

        public bool RemoveHistoricalItem(string itemId, int quantity, ItemQuality? exactQuality = null)
        {
            if (quantity <= 0 || string.IsNullOrWhiteSpace(itemId) || HistoricalStacks == null) return false;
            string cleanId = itemId.Trim();
            if (GetHistoricalCount(cleanId, exactQuality) < quantity) return false;

            int remaining = quantity;
            for (int i = HistoricalStacks.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var s = HistoricalStacks[i];
                if (s == null || s.Quantity <= 0 || string.IsNullOrWhiteSpace(s.ItemId)) continue;
                if (!string.Equals(s.ItemId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase)) continue;
                if (exactQuality.HasValue && s.Quality != exactQuality.Value) continue;

                int take = Math.Min(remaining, s.Quantity);
                s.Quantity -= take;
                remaining -= take;
                if (s.Quantity <= 0)
                    HistoricalStacks.RemoveAt(i);
            }

            return remaining == 0;
        }

        /// <summary>
        /// Migra qualquer item Histórico / de Missão encontrado em <see cref="Stacks"/>, <see cref="GridPlacements"/> ou <see cref="OverflowMailbox"/>
        /// para <see cref="HistoricalStacks"/> (preservando <see cref="ItemQuality"/>), mantendo o lockstep 1:1 e as coordenadas dos demais itens.
        /// Não é chamado por <see cref="EnsureGridSynchronized"/> (os chamadores executam explicitamente ao carregar ou sincronizar).
        /// </summary>
        public int MigrateHistoricalItemsFromBag()
        {
            if (Stacks == null) Stacks = new List<ItemStack>();
            if (GridPlacements == null) GridPlacements = new List<InventoryGridPlacement>();
            if (OverflowMailbox == null) OverflowMailbox = new List<ItemStack>();
            if (HistoricalStacks == null) HistoricalStacks = new List<ItemStack>();

            bool inLockstep = Stacks.Count == GridPlacements.Count;
            if (inLockstep)
            {
                for (int i = 0; i < Stacks.Count; i++)
                {
                    var s = Stacks[i];
                    var p = GridPlacements[i];
                    if (s == null || p == null || s.ItemId != p.ItemId || s.Quality != p.Quality || s.Quantity != p.Quantity)
                    {
                        inLockstep = false;
                        break;
                    }
                }
            }

            int moved = 0;
            if (inLockstep)
            {
                for (int i = Stacks.Count - 1; i >= 0; i--)
                {
                    var s = Stacks[i];
                    if (s == null || !IsHistoricalItem(s.ItemId)) continue;
                    if (s.Quantity > 0 && AddHistoricalItem(s.ItemId, s.Quantity, s.Quality))
                        moved += s.Quantity;
                    Stacks.RemoveAt(i);
                    GridPlacements.RemoveAt(i);
                }
            }
            else
            {
                var movedHistoricalIdsFromStacks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = Stacks.Count - 1; i >= 0; i--)
                {
                    var s = Stacks[i];
                    if (s == null || !IsHistoricalItem(s.ItemId)) continue;
                    if (s.Quantity > 0 && AddHistoricalItem(s.ItemId, s.Quantity, s.Quality))
                    {
                        moved += s.Quantity;
                        movedHistoricalIdsFromStacks.Add(s.ItemId);
                    }
                    Stacks.RemoveAt(i);
                }

                for (int i = GridPlacements.Count - 1; i >= 0; i--)
                {
                    var p = GridPlacements[i];
                    if (p == null || !IsHistoricalItem(p.ItemId)) continue;
                    if (p.Quantity > 0 && !movedHistoricalIdsFromStacks.Contains(p.ItemId))
                    {
                        if (AddHistoricalItem(p.ItemId, p.Quantity, p.Quality))
                            moved += p.Quantity;
                    }
                    GridPlacements.RemoveAt(i);
                }
            }

            for (int i = OverflowMailbox.Count - 1; i >= 0; i--)
            {
                var st = OverflowMailbox[i];
                if (st == null || !IsHistoricalItem(st.ItemId)) continue;
                if (st.Quantity > 0 && AddHistoricalItem(st.ItemId, st.Quantity, st.Quality))
                    moved += st.Quantity;
                OverflowMailbox.RemoveAt(i);
            }

            if (!inLockstep)
                EnsureGridSynchronized();

            return moved;
        }

        public int GetCount(string itemId, ItemQuality? qualityFilter = null)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return 0;
            string cleanId = itemId.Trim();
            long total = 0;
            if (IsPetItem(cleanId) && (!qualityFilter.HasValue || qualityFilter.Value == ItemQuality.Normal))
                total += GetOwnedPetCount(cleanId);

            if (IsFarmItem(cleanId))
                total += GetFarmCount(cleanId, qualityFilter);

            if (IsHistoricalItem(cleanId))
                total += GetHistoricalCount(cleanId, qualityFilter);

            if (Stacks != null)
            {
                for (int i = 0; i < Stacks.Count; i++)
                {
                    var s = Stacks[i];
                    if (s == null || s.Quantity <= 0 || string.IsNullOrWhiteSpace(s.ItemId)) continue;
                    if (!string.Equals(s.ItemId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase)) continue;
                    if (qualityFilter.HasValue && s.Quality != qualityFilter.Value) continue;
                    total += s.Quantity;
                }
            }
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        public bool CanPlaceAt(string itemId, int x, int y, string ignorePlacementId = null)
        {
            var def = ItemCatalog.Get(itemId);
            if (def == null) return false;
            return CanPlaceAt(Math.Max(1, def.GridWidth), Math.Max(1, def.GridHeight), x, y, ignorePlacementId);
        }

        public bool CanPlaceAt(int width, int height, int x, int y, string ignorePlacementId = null)
        {
            if (width < 1 || height < 1 || x < 0 || y < 0) return false;
            int rows = EffectiveGridRows;
            if (x + width > GridColumns || (!InfiniteBackpack && y + height > rows)) return false;
            if (InfiniteBackpack && y + height > rows + 16) return false;
            if (GridPlacements == null) return true;

            for (int i = 0; i < GridPlacements.Count; i++)
            {
                var p = GridPlacements[i];
                if (p == null || p.Quantity <= 0) continue;
                if (!string.IsNullOrEmpty(ignorePlacementId) && p.PlacementId == ignorePlacementId) continue;
                if (IsZeroSpaceCompartmentId(p.ItemId)) continue;

                int pw = Math.Max(1, p.Width);
                int ph = Math.Max(1, p.Height);
                bool overlapX = x < p.GridX + pw && x + width > p.GridX;
                bool overlapY = y < p.GridY + ph && y + height > p.GridY;
                if (overlapX && overlapY)
                    return false;
            }
            return true;
        }

        public bool TryFindOpenCell(int width, int height, out int x, out int y)
        {
            width = Math.Max(1, width);
            height = Math.Max(1, height);
            int rows = EffectiveGridRows;
            for (int gy = 0; gy <= rows - height; gy++)
            {
                for (int gx = 0; gx <= GridColumns - width; gx++)
                {
                    if (CanPlaceAt(width, height, gx, gy))
                    {
                        x = gx;
                        y = gy;
                        return true;
                    }
                }
            }
            if (InfiniteBackpack)
            {
                x = 0;
                y = rows;
                return true;
            }
            x = -1;
            y = -1;
            return false;
        }

        /// <summary>Tier/raridade usado na ordenação (EquipmentRarityTier do catálogo; desconhecido = Normal).</summary>
        public static int SortTierOf(string itemId)
        {
            var def = string.IsNullOrEmpty(itemId) ? null : ItemCatalog.Get(itemId);
            return def != null ? (int)def.RarityTier : (int)EquipmentRarityTier.Normal;
        }

        /// <summary>
        /// Reempacota a grade por tier/raridade. Estável dentro do mesmo tier (mantém a ordem de leitura atual:
        /// linha, depois coluna). Só muda as posições (GridX/GridY): a ordem das listas Stacks/GridPlacements é preservada.
        /// Retorna true se alguma posição mudou; se não couber tudo, restaura e retorna false.
        /// </summary>
        public bool SortByRarityTier(bool descending)
        {
            EnsureGridSynchronized();
            if (GridPlacements.Count < 2) return false;
            var order = new List<InventoryGridPlacement>(GridPlacements);
            var reading = new Dictionary<InventoryGridPlacement, int>();
            var byReading = new List<InventoryGridPlacement>(order);
            byReading.Sort((a, b) => a.GridY != b.GridY ? a.GridY.CompareTo(b.GridY) : a.GridX.CompareTo(b.GridX));
            for (int i = 0; i < byReading.Count; i++) reading[byReading[i]] = i;
            order.Sort((a, b) =>
            {
                int ta = SortTierOf(a.ItemId), tb = SortTierOf(b.ItemId);
                int c = descending ? tb.CompareTo(ta) : ta.CompareTo(tb);
                return c != 0 ? c : reading[a].CompareTo(reading[b]);   // desempate = posição atual => estável
            });

            var oldX = new int[GridPlacements.Count];
            var oldY = new int[GridPlacements.Count];
            for (int i = 0; i < GridPlacements.Count; i++) { oldX[i] = GridPlacements[i].GridX; oldY[i] = GridPlacements[i].GridY; }

            // 1ª tentativa: cursor monotônico em ordem de leitura => a grade fica EXATAMENTE na ordem (tier, posição anterior):
            // item de tier menor nunca ocupa um buraco antes de um de tier maior. 2ª (se não couber): first-fit compacto.
            bool ok = TryRepack(order, monotonic: true);
            if (!ok) ok = TryRepack(order, monotonic: false);
            if (!ok)
            {
                for (int i = 0; i < GridPlacements.Count; i++) { GridPlacements[i].GridX = oldX[i]; GridPlacements[i].GridY = oldY[i]; }
                return false;
            }
            for (int i = 0; i < GridPlacements.Count; i++)
                if (GridPlacements[i].GridX != oldX[i] || GridPlacements[i].GridY != oldY[i]) return true;
            return false;
        }

        /// <summary>Classifica um item no grupo de tipo usado para separação e filtro da mochila.</summary>
        public static InventoryItemTypeFilter ClassifyItemType(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return InventoryItemTypeFilter.All;
            var def = ItemCatalog.Get(itemId);
            return ClassifyItemType(def);
        }

        /// <summary>Classifica uma definição de item no grupo de tipo usado para separação e filtro da mochila.</summary>
        public static InventoryItemTypeFilter ClassifyItemType(ItemDefinition def)
        {
            if (def == null) return InventoryItemTypeFilter.All;
            if (GemSocketRules.IsSocketableId(def.Id)) return InventoryItemTypeFilter.Gems;
            if (IsFarmItem(def)) return InventoryItemTypeFilter.Farming;
            if (IsShipFuelItem(def.Id)) return InventoryItemTypeFilter.ShipParts;

            switch (def.Category)
            {
                case ItemCategory.Equipment:
                    return InventoryItemTypeFilter.Equipment;
                case ItemCategory.Consumable:
                    return InventoryItemTypeFilter.Potions;
                case ItemCategory.Food:
                    return def.IsDrink ? InventoryItemTypeFilter.Drinks : InventoryItemTypeFilter.Food;
                case ItemCategory.Ore:
                    return InventoryItemTypeFilter.Ores;
                case ItemCategory.MonsterDrop:
                    return InventoryItemTypeFilter.Drops;
                case ItemCategory.ShipPart:
                    return InventoryItemTypeFilter.ShipParts;
                case ItemCategory.Seed:
                case ItemCategory.Crop:
                case ItemCategory.AnimalProduct:
                    return InventoryItemTypeFilter.Farming;
                default:
                    return InventoryItemTypeFilter.All;
            }
        }

        /// <summary>Verifica se o item corresponde ao filtro de tipo selecionado (All aceita tudo).</summary>
        public static bool MatchesTypeFilter(string itemId, InventoryItemTypeFilter filter)
        {
            if (filter == InventoryItemTypeFilter.All) return true;
            return ClassifyItemType(itemId) == filter;
        }

        /// <summary>Verifica se a definição do item corresponde ao filtro de tipo selecionado (All aceita tudo).</summary>
        public static bool MatchesTypeFilter(ItemDefinition def, InventoryItemTypeFilter filter)
        {
            if (filter == InventoryItemTypeFilter.All) return true;
            return def != null && ClassifyItemType(def) == filter;
        }

        /// <summary>Ordem canônica dos blocos de tipo ao agrupar a mochila (menor = aparece primeiro).</summary>
        public static int SortTypeRankOf(string itemId)
        {
            var type = ClassifyItemType(itemId);
            return type == InventoryItemTypeFilter.All ? 99 : (int)type;
        }

        /// <summary>Retorna quantos slots/pilhas na grade correspondem ao filtro de tipo informado.</summary>
        public int CountPlacementsMatchingType(InventoryItemTypeFilter filter)
        {
            EnsureGridSynchronized();
            if (GridPlacements == null || GridPlacements.Count == 0) return 0;
            int count = 0;
            for (int i = 0; i < GridPlacements.Count; i++)
            {
                var p = GridPlacements[i];
                if (p == null || p.Quantity <= 0 || string.IsNullOrEmpty(p.ItemId)) continue;
                if (MatchesTypeFilter(p.ItemId, filter)) count++;
            }
            return count;
        }

        /// <summary>
        /// Reempacota a grade agrupando todos os itens por TIPO (Equipamento → Poções → Comida → Bebidas → Gemas →
        /// Minérios → Drops → Nave → Cultivo) e, dentro de cada tipo, por tier/raridade. Estável dentro do mesmo
        /// par (tipo, tier). Preserva 100% dos itens, pilhas e quantidades; faz rollback se não couber.
        /// </summary>
        public bool SortByTypeAndTier(bool tierDescending = true)
        {
            EnsureGridSynchronized();
            if (GridPlacements.Count < 2) return false;
            var order = new List<InventoryGridPlacement>(GridPlacements);
            var reading = new Dictionary<InventoryGridPlacement, int>();
            var byReading = new List<InventoryGridPlacement>(order);
            byReading.Sort((a, b) => a.GridY != b.GridY ? a.GridY.CompareTo(b.GridY) : a.GridX.CompareTo(b.GridX));
            for (int i = 0; i < byReading.Count; i++) reading[byReading[i]] = i;

            order.Sort((a, b) =>
            {
                int ra = SortTypeRankOf(a.ItemId), rb = SortTypeRankOf(b.ItemId);
                if (ra != rb) return ra.CompareTo(rb);
                int ta = SortTierOf(a.ItemId), tb = SortTierOf(b.ItemId);
                int tc = tierDescending ? tb.CompareTo(ta) : ta.CompareTo(tb);
                if (tc != 0) return tc;
                string na = ItemCatalog.Get(a.ItemId)?.Name ?? a.ItemId ?? string.Empty;
                string nb = ItemCatalog.Get(b.ItemId)?.Name ?? b.ItemId ?? string.Empty;
                int nc = string.Compare(na, nb, StringComparison.OrdinalIgnoreCase);
                return nc != 0 ? nc : reading[a].CompareTo(reading[b]);
            });

            var oldX = new int[GridPlacements.Count];
            var oldY = new int[GridPlacements.Count];
            for (int i = 0; i < GridPlacements.Count; i++) { oldX[i] = GridPlacements[i].GridX; oldY[i] = GridPlacements[i].GridY; }

            bool ok = TryRepack(order, monotonic: true);
            if (!ok) ok = TryRepack(order, monotonic: false);
            if (!ok)
            {
                for (int i = 0; i < GridPlacements.Count; i++) { GridPlacements[i].GridX = oldX[i]; GridPlacements[i].GridY = oldY[i]; }
                return false;
            }
            for (int i = 0; i < GridPlacements.Count; i++)
                if (GridPlacements[i].GridX != oldX[i] || GridPlacements[i].GridY != oldY[i]) return true;
            return false;
        }

        /// <summary>Despacha a ordenação conforme o modo selecionado.</summary>
        public bool SortByMode(InventorySortMode mode)
        {
            switch (mode)
            {
                case InventorySortMode.TierDescending:   return SortByRarityTier(true);
                case InventorySortMode.TierAscending:    return SortByRarityTier(false);
                case InventorySortMode.TypeThenTierDesc: return SortByTypeAndTier(true);
                case InventorySortMode.TypeThenTierAsc:  return SortByTypeAndTier(false);
                default:                                 return false;
            }
        }

        private bool TryRepack(List<InventoryGridPlacement> order, bool monotonic)
        {
            int rows = EffectiveGridRows;
            if (InfiniteBackpack)
            {
                int neededCells = 0;
                for (int i = 0; i < order.Count; i++)
                    neededCells += Math.Max(1, order[i].Width) * Math.Max(1, order[i].Height);
                rows = Math.Max(rows, (neededCells / GridColumns) + 16);
            }

            foreach (var pl in GridPlacements) { pl.GridX = -1000; pl.GridY = -1000; }
            int cursor = 0;   // índice de leitura (gy * colunas + gx) do último item posto
            foreach (var pl in order)
            {
                int w = Math.Max(1, pl.Width), h = Math.Max(1, pl.Height);
                int px = -1, py = -1;
                if (monotonic)
                {
                    for (int idx = cursor; idx < rows * GridColumns && px < 0; idx++)
                    {
                        int gy = idx / GridColumns, gx = idx % GridColumns;
                        if (gx + w > GridColumns || gy + h > rows) continue;
                        if (CanPlaceAt(w, h, gx, gy)) { px = gx; py = gy; cursor = idx; }
                    }
                }
                else if (!TryFindOpenCell(w, h, out px, out py)) px = -1;
                if (px < 0) return false;
                pl.GridX = px; pl.GridY = py;
            }
            return true;
        }

        public bool TryMovePlacement(string placementId, int newX, int newY)
        {
            EnsureGridSynchronized();
            if (string.IsNullOrEmpty(placementId)) return false;
            var p = GridPlacements.Find(x => x.PlacementId == placementId);
            if (p == null) return false;
            if (!CanPlaceAt(Math.Max(1, p.Width), Math.Max(1, p.Height), newX, newY, placementId))
                return false;

            p.GridX = newX;
            p.GridY = newY;
            return true;
        }

        /// <summary>
        /// Verifica em tempo real (durante o Drag-and-Drop na grade 10×N) se soltar o item em (newX, newY)
        /// resulta em movimento livre, troca 1-para-1 (Swap) com outro item, ou bloqueio.
        /// </summary>
        public bool CanMoveOrSwapPreview(string placementId, int newX, int newY, out bool willSwap)
        {
            willSwap = false;
            EnsureGridSynchronized();
            if (string.IsNullOrEmpty(placementId)) return false;
            var p = GridPlacements.Find(x => x.PlacementId == placementId);
            if (p == null) return false;

            int pw = Math.Max(1, p.Width);
            int ph = Math.Max(1, p.Height);
            int rows = EffectiveGridRows;
            if (newX < 0 || newY < 0 || newX + pw > GridColumns || newY + ph > rows)
                return false;

            var overlapping = FindOverlappingPlacements(pw, ph, newX, newY, placementId);
            if (overlapping.Count == 0)
                return true;

            if (overlapping.Count == 1)
            {
                var other = overlapping[0];
                int ow = Math.Max(1, other.Width);
                int oh = Math.Max(1, other.Height);
                bool otherFitsOldPos = CanPlaceAtIgnoringTwo(ow, oh, p.GridX, p.GridY, placementId, other.PlacementId);
                bool pFitsNewPos = CanPlaceAtIgnoringTwo(pw, ph, newX, newY, placementId, other.PlacementId);
                if (otherFitsOldPos && pFitsNewPos)
                {
                    willSwap = true;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Executa Drag-and-Drop atômico na grade 10×N:
        /// - Se o destino estiver livre, move o item diretamente.
        /// - Se sobrepor exatamente 1 item que caiba na posição antiga, executa troca 1-para-1 (Swap)!
        /// </summary>
        public bool TryMoveOrSwapPlacement(string placementId, int newX, int newY, out string swappedPlacementId)
        {
            swappedPlacementId = null;
            EnsureGridSynchronized();
            if (string.IsNullOrEmpty(placementId)) return false;
            var p = GridPlacements.Find(x => x.PlacementId == placementId);
            if (p == null) return false;

            int pw = Math.Max(1, p.Width);
            int ph = Math.Max(1, p.Height);
            int rows = EffectiveGridRows;
            if (newX < 0 || newY < 0 || newX + pw > GridColumns || newY + ph > rows)
                return false;

            var overlapping = FindOverlappingPlacements(pw, ph, newX, newY, placementId);
            if (overlapping.Count == 0)
            {
                p.GridX = newX;
                p.GridY = newY;
                return true;
            }

            if (overlapping.Count == 1)
            {
                var other = overlapping[0];
                int ow = Math.Max(1, other.Width);
                int oh = Math.Max(1, other.Height);
                if (CanPlaceAtIgnoringTwo(ow, oh, p.GridX, p.GridY, placementId, other.PlacementId) &&
                    CanPlaceAtIgnoringTwo(pw, ph, newX, newY, placementId, other.PlacementId))
                {
                    int oldX = p.GridX;
                    int oldY = p.GridY;
                    p.GridX = newX;
                    p.GridY = newY;
                    other.GridX = oldX;
                    other.GridY = oldY;
                    swappedPlacementId = other.PlacementId;
                    return true;
                }
            }

            return false;
        }

        private List<InventoryGridPlacement> FindOverlappingPlacements(int width, int height, int x, int y, string ignorePlacementId)
        {
            var result = new List<InventoryGridPlacement>();
            for (int i = 0; i < GridPlacements.Count; i++)
            {
                var other = GridPlacements[i];
                if (other == null || other.PlacementId == ignorePlacementId) continue;
                int ow = Math.Max(1, other.Width);
                int oh = Math.Max(1, other.Height);
                bool overlapX = x < other.GridX + ow && x + width > other.GridX;
                bool overlapY = y < other.GridY + oh && y + height > other.GridY;
                if (overlapX && overlapY)
                    result.Add(other);
            }
            return result;
        }

        private bool CanPlaceAtIgnoringTwo(int width, int height, int x, int y, string ignoreIdA, string ignoreIdB)
        {
            int rows = EffectiveGridRows;
            if (x < 0 || y < 0 || x + width > GridColumns || y + height > rows)
                return false;
            for (int i = 0; i < GridPlacements.Count; i++)
            {
                var p = GridPlacements[i];
                if (p == null || p.PlacementId == ignoreIdA || p.PlacementId == ignoreIdB) continue;
                int pw = Math.Max(1, p.Width);
                int ph = Math.Max(1, p.Height);
                bool overlapX = x < p.GridX + pw && x + width > p.GridX;
                bool overlapY = y < p.GridY + ph && y + height > p.GridY;
                if (overlapX && overlapY)
                    return false;
            }
            return true;
        }

        public bool RemovePlacement(string placementId, int quantity = -1)
        {
            EnsureGridSynchronized();
            if (string.IsNullOrEmpty(placementId)) return false;
            int idx = GridPlacements.FindIndex(x => x.PlacementId == placementId);
            if (idx < 0) return false;

            var p = GridPlacements[idx];
            int removeQty = quantity <= 0 ? p.Quantity : Math.Min(quantity, p.Quantity);
            if (idx < Stacks.Count &&
                Stacks[idx].ItemId == p.ItemId &&
                Stacks[idx].Quality == p.Quality &&
                Stacks[idx].Quantity >= removeQty)
            {
                Stacks[idx].Quantity -= removeQty;
                p.Quantity -= removeQty;
                if (Stacks[idx].Quantity <= 0) Stacks.RemoveAt(idx);
                if (p.Quantity <= 0) GridPlacements.RemoveAt(idx);
                return true;
            }

            return RemoveItem(p.ItemId, removeQty, p.Quality);
        }

        public bool AddItem(string itemId, int quantity, ItemQuality quality = ItemQuality.Normal)
        {
            return TryAddItemWithReason(itemId, quantity, out _, quality);
        }

        public bool TryAddItemWithReason(string itemId, int quantity, out InventoryRejectReason reason, ItemQuality quality = ItemQuality.Normal)
        {
            var def = ItemCatalog.Get(itemId)
                ?? (!string.IsNullOrEmpty(itemId) ? ItemCatalog.Get(itemId.Trim().ToLowerInvariant()) : null);
            if (quantity <= 0 || def == null)
            {
                reason = InventoryRejectReason.InvalidItem;
                return false;
            }
            if (!string.IsNullOrEmpty(def.Id))
                itemId = def.Id;

            if (HistoricalItemRules.IsPet(def))
            {
                TryAddPetToCollection(def.Id, quantity);
                reason = InventoryRejectReason.None;
                return true;
            }

            if (IsFarmItem(def))
            {
                AddFarmItem(def.Id, quantity, quality);
                reason = InventoryRejectReason.None;
                return true;
            }

            if (IsHistoricalItem(def))
            {
                bool added = AddHistoricalItem(def.Id, quantity, quality);
                reason = added ? InventoryRejectReason.None : InventoryRejectReason.InvalidItem;
                return added;
            }

            EnsureGridSynchronized();

            if (!InfiniteBackpack)
            {
                double addedWeight = (double)Math.Max(0f, def.Weight) * (long)quantity;
                if ((double)CurrentWeight + addedWeight > (double)MaxWeight + 0.0001d)
                {
                    reason = InventoryRejectReason.WeightExceeded;
                    EmitCapacityExceeded(reason);
                    return false;
                }
            }

            int itemW = Math.Max(1, def.GridWidth);
            int itemH = Math.Max(1, def.GridHeight);
            int maxStack = Math.Max(1, def.MaxStack);

            // Simulação atômica (peso + merges em stacks existentes + células livres) antes de mutar qualquer lista
            long remaining = quantity;
            for (int i = 0; i < Stacks.Count && remaining > 0; i++)
            {
                var s = Stacks[i];
                if (s == null || s.Quantity <= 0) continue;
                if (s.ItemId == itemId && s.Quality == quality && s.Quantity < maxStack)
                {
                    long room = (long)maxStack - s.Quantity;
                    long add = Math.Min(remaining, room);
                    remaining -= add;
                }
            }

            var plannedCoords = new List<(int x, int y, int qty)>();

            if (remaining > 0)
            {
                long stacksNeeded = (remaining + (long)maxStack - 1L) / maxStack;
                if (!InfiniteBackpack && (long)CountBagStacksForCapacity() + stacksNeeded > MaxSlots)
                {
                    reason = InventoryRejectReason.GridFull;
                    EmitCapacityExceeded(reason);
                    return false;
                }

                bool[,] occupied = BuildOccupancyMatrix();
                long simRem = remaining;
                while (simRem > 0)
                {
                    int add = (int)Math.Min(simRem, (long)maxStack);
                    if (!TryFindOpenCellOnMatrix(occupied, itemW, itemH, out int gx, out int gy))
                    {
                        if (!InfiniteBackpack)
                        {
                            reason = InventoryRejectReason.GridFull;
                            EmitCapacityExceeded(reason);
                            return false;
                        }
                        occupied = GrowOccupancyMatrix(occupied, occupied.GetLength(1) + Math.Max(8, itemH + 4));
                        if (!TryFindOpenCellOnMatrix(occupied, itemW, itemH, out gx, out gy))
                        {
                            reason = InventoryRejectReason.GridFull;
                            EmitCapacityExceeded(reason);
                            return false;
                        }
                    }
                    MarkMatrix(occupied, gx, gy, itemW, itemH, true);
                    plannedCoords.Add((gx, gy, add));
                    simRem -= add;
                }
            }

            // Commit: 1) Merge em Stacks e GridPlacements existentes em lockstep 1:1
            long commitRem = quantity;
            for (int i = 0; i < Stacks.Count && commitRem > 0; i++)
            {
                var s = Stacks[i];
                if (s == null || s.Quantity <= 0) continue;
                if (s.ItemId == itemId && s.Quality == quality && s.Quantity < maxStack)
                {
                    long room = (long)maxStack - s.Quantity;
                    int add = (int)Math.Min(commitRem, room);
                    s.Quantity += add;
                    commitRem -= add;

                    // Espelha incremento no GridPlacement do mesmo índice (1:1 garantido por EnsureGridSynchronized)
                    var gp = GridPlacements[i];
                    if (gp != null && gp.ItemId == itemId && gp.Quality == quality)
                        gp.Quantity = s.Quantity;
                }
            }

            // Commit: 2) Adiciona novos Stacks + GridPlacements nas coordenadas planejadas
            for (int i = 0; i < plannedCoords.Count; i++)
            {
                var (gx, gy, addQty) = plannedCoords[i];
                Stacks.Add(new ItemStack { ItemId = itemId, Quality = quality, Quantity = addQty });
                GridPlacements.Add(new InventoryGridPlacement
                {
                    PlacementId = Guid.NewGuid().ToString("N").Substring(0, 10),
                    ItemId = itemId,
                    Quality = quality,
                    Quantity = addQty,
                    GridX = gx,
                    GridY = gy,
                    Width = itemW,
                    Height = itemH
                });
            }

            reason = InventoryRejectReason.None;
            return true;
        }

        public bool RemoveItem(string itemId, int quantity, ItemQuality? exactQuality = null)
        {
            if (quantity <= 0 || string.IsNullOrWhiteSpace(itemId))
                return false;

            string cleanId = itemId.Trim();
            int remaining = quantity;
            if (IsPetItem(cleanId))
            {
                if (GetCount(cleanId, exactQuality) < quantity)
                    return false;

                if ((!exactQuality.HasValue || exactQuality.Value == ItemQuality.Normal) && OwnedPetIds != null)
                {
                    for (int i = OwnedPetIds.Count - 1; i >= 0 && remaining > 0; i--)
                    {
                        string owned = OwnedPetIds[i];
                        if (!string.IsNullOrWhiteSpace(owned)
                            && string.Equals(owned.Trim(), cleanId, StringComparison.OrdinalIgnoreCase))
                        {
                            OwnedPetIds.RemoveAt(i);
                            remaining--;
                        }
                    }
                }

                if (remaining <= 0)
                    return true;

                EnsureGridSynchronized();
            }
            else if (IsFarmItem(cleanId))
            {
                if (GetCount(cleanId, exactQuality) < quantity)
                    return false;

                if (FarmStacks != null)
                {
                    for (int i = FarmStacks.Count - 1; i >= 0 && remaining > 0; i--)
                    {
                        var fs = FarmStacks[i];
                        if (fs == null || fs.Quantity <= 0 || string.IsNullOrWhiteSpace(fs.ItemId)) continue;
                        if (!string.Equals(fs.ItemId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase)) continue;
                        if (exactQuality.HasValue && fs.Quality != exactQuality.Value) continue;

                        int take = Math.Min(remaining, fs.Quantity);
                        fs.Quantity -= take;
                        remaining -= take;
                        if (fs.Quantity <= 0)
                            FarmStacks.RemoveAt(i);
                    }
                }

                if (remaining <= 0)
                    return true;

                EnsureGridSynchronized();
            }
            else if (IsHistoricalItem(cleanId))
            {
                if (GetCount(cleanId, exactQuality) < quantity)
                    return false;

                if (HistoricalStacks != null)
                {
                    for (int i = HistoricalStacks.Count - 1; i >= 0 && remaining > 0; i--)
                    {
                        var hs = HistoricalStacks[i];
                        if (hs == null || hs.Quantity <= 0 || string.IsNullOrWhiteSpace(hs.ItemId)) continue;
                        if (!string.Equals(hs.ItemId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase)) continue;
                        if (exactQuality.HasValue && hs.Quality != exactQuality.Value) continue;

                        int take = Math.Min(remaining, hs.Quantity);
                        hs.Quantity -= take;
                        remaining -= take;
                        if (hs.Quantity <= 0)
                            HistoricalStacks.RemoveAt(i);
                    }
                }

                if (remaining <= 0)
                    return true;

                EnsureGridSynchronized();
            }
            else
            {
                EnsureGridSynchronized();
                if (GetCount(cleanId, exactQuality) < quantity)
                    return false;
            }

            for (int i = Stacks.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var s = Stacks[i];
                if (s == null || !string.Equals(s.ItemId?.Trim(), cleanId, StringComparison.OrdinalIgnoreCase)) continue;
                if (exactQuality.HasValue && s.Quality != exactQuality.Value) continue;

                int take = Math.Min(remaining, s.Quantity);
                s.Quantity -= take;
                remaining -= take;
                if (i < GridPlacements.Count)
                {
                    var p = GridPlacements[i];
                    if (p != null)
                        p.Quantity = s.Quantity;
                    if (s.Quantity <= 0)
                        GridPlacements.RemoveAt(i);
                }
                if (s.Quantity <= 0)
                    Stacks.RemoveAt(i);
            }

            TryClaimOverflowMailbox();
            return remaining <= 0;
        }

        public void EnsureGridSynchronized()
        {
            if (Stacks == null) Stacks = new List<ItemStack>();
            if (GridPlacements == null) GridPlacements = new List<InventoryGridPlacement>();
            if (OverflowMailbox == null) OverflowMailbox = new List<ItemStack>();
            SplitOversizedStacks();

            for (int i = Stacks.Count - 1; i >= 0; i--)
            {
                if (Stacks[i] == null || Stacks[i].Quantity <= 0 || string.IsNullOrEmpty(Stacks[i].ItemId))
                    Stacks.RemoveAt(i);
            }

            int allowedRows = EffectiveGridRows;
            bool needsRebuild = GridPlacements.Count != Stacks.Count;
            if (!needsRebuild)
            {
                bool[,] matrix = new bool[GridColumns, allowedRows];
                for (int i = 0; i < GridPlacements.Count; i++)
                {
                    var p = GridPlacements[i];
                    var s = Stacks[i];
                    if (p == null || s == null || p.ItemId != s.ItemId || p.Quality != s.Quality || p.Quantity != s.Quantity)
                    {
                        needsRebuild = true;
                        break;
                    }
                    if (IsZeroSpaceCompartmentId(p.ItemId)) continue;
                    int w = Math.Max(1, p.Width);
                    int h = Math.Max(1, p.Height);
                    if (p.GridX < 0 || p.GridY < 0 || (long)p.GridX + w > GridColumns || (long)p.GridY + h > allowedRows)
                    {
                        needsRebuild = true;
                        break;
                    }
                    for (int dy = 0; dy < h && !needsRebuild; dy++)
                    {
                        for (int dx = 0; dx < w; dx++)
                        {
                            if (matrix[p.GridX + dx, p.GridY + dy])
                            {
                                needsRebuild = true;
                                break;
                            }
                            matrix[p.GridX + dx, p.GridY + dy] = true;
                        }
                    }
                    if (needsRebuild) break;
                }
            }

            if (!needsRebuild)
            {
                TryClaimOverflowMailbox();
                return;
            }

            GridPlacements.Clear();
            bool[,] rebuilt = new bool[GridColumns, allowedRows];
            var kept = new List<ItemStack>();
            for (int i = 0; i < Stacks.Count; i++)
            {
                var st = Stacks[i];
                if (IsZeroSpaceCompartmentId(st.ItemId))
                {
                    kept.Add(st);
                    GridPlacements.Add(new InventoryGridPlacement
                    {
                        PlacementId = Guid.NewGuid().ToString("N").Substring(0, 10),
                        ItemId = st.ItemId,
                        Quality = st.Quality,
                        Quantity = st.Quantity,
                        GridX = 0,
                        GridY = 0,
                        Width = 1,
                        Height = 1
                    });
                    continue;
                }
                var def = ItemCatalog.Get(st.ItemId);
                int w = def != null ? Math.Max(1, def.GridWidth) : 1;
                int h = def != null ? Math.Max(1, def.GridHeight) : 1;
                if (!TryFindOpenCellOnMatrix(rebuilt, w, h, out int gx, out int gy))
                {
                    if (InfiniteBackpack)
                    {
                        rebuilt = GrowOccupancyMatrix(rebuilt, rebuilt.GetLength(1) + Math.Max(8, h + 4));
                        if (!TryFindOpenCellOnMatrix(rebuilt, w, h, out gx, out gy))
                        {
                            if (OverflowMailbox == null) OverflowMailbox = new List<ItemStack>();
                            OverflowMailbox.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = st.Quantity });
                            continue;
                        }
                    }
                    else
                    {
                        if (OverflowMailbox == null) OverflowMailbox = new List<ItemStack>();
                        OverflowMailbox.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = st.Quantity });
                        continue;
                    }
                }
                MarkMatrix(rebuilt, gx, gy, w, h, true);
                kept.Add(st);
                GridPlacements.Add(new InventoryGridPlacement
                {
                    PlacementId = Guid.NewGuid().ToString("N").Substring(0, 10),
                    ItemId = st.ItemId,
                    Quality = st.Quality,
                    Quantity = st.Quantity,
                    GridX = gx,
                    GridY = gy,
                    Width = w,
                    Height = h
                });
            }
            Stacks = kept;
            TryClaimOverflowMailbox();
        }

        /// <summary>
        /// Saves antigos podiam ter equipamento (e qualquer item) com Quantity &gt; MaxStack.
        /// Parte em entradas legais; o que não cabe na grade vai para <see cref="OverflowMailbox"/> (sem perda de item).
        /// </summary>
        public int SplitOversizedStacks()
        {
            if (Stacks == null) Stacks = new List<ItemStack>();
            int extraStacks = 0;
            for (int i = 0; i < Stacks.Count; i++)
            {
                var st = Stacks[i];
                if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                var def = ItemCatalog.Get(st.ItemId);
                int max = def != null ? Math.Max(1, def.MaxStack) : Math.Max(1, st.Quantity);
                if (st.Quantity <= max) continue;
                int extra = st.Quantity - max;
                st.Quantity = max;
                while (extra > 0)
                {
                    int chunk = Math.Min(max, extra);
                    Stacks.Insert(i + 1, new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = chunk });
                    extra -= chunk;
                    extraStacks++;
                    i++;
                }
            }
            return extraStacks;
        }

        /// <summary>Tenta devolver itens da caixa de transbordo à grade quando houver espaço e peso livre.</summary>
        public int TryClaimOverflowMailbox()
        {
            if (OverflowMailbox == null || OverflowMailbox.Count == 0) return 0;
            if (Stacks == null) Stacks = new List<ItemStack>();
            if (GridPlacements == null) GridPlacements = new List<InventoryGridPlacement>();

            int claimed = 0;
            var still = new List<ItemStack>();
            bool[,] matrix = BuildOccupancyMatrix();
            double currentWeight = CurrentWeight;
            double maxWeightLimit = (double)MaxWeight + 0.0001d;
            for (int i = 0; i < OverflowMailbox.Count; i++)
            {
                var st = OverflowMailbox[i];
                if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                var def = ItemCatalog.Get(st.ItemId)
                    ?? (!string.IsNullOrEmpty(st.ItemId) ? ItemCatalog.Get(st.ItemId.Trim().ToLowerInvariant()) : null);
                if (HistoricalItemRules.IsPet(def))
                {
                    if (TryAddPetToCollection(def.Id, st.Quantity))
                        claimed += st.Quantity;
                    else
                        still.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = st.Quantity });
                    continue;
                }
                if (IsFarmItem(def))
                {
                    if (AddFarmItem(def.Id, st.Quantity, st.Quality))
                        claimed += st.Quantity;
                    else
                        still.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = st.Quantity });
                    continue;
                }
                if (IsHistoricalItem(def))
                {
                    if (AddHistoricalItem(def.Id, st.Quantity, st.Quality))
                        claimed += st.Quantity;
                    else
                        still.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = st.Quantity });
                    continue;
                }

                string placedItemId = def != null && !string.IsNullOrEmpty(def.Id) ? def.Id : st.ItemId;
                int w = def != null ? Math.Max(1, def.GridWidth) : 1;
                int h = def != null ? Math.Max(1, def.GridHeight) : 1;
                int max = def != null ? Math.Max(1, def.MaxStack) : Math.Max(1, st.Quantity);
                double unitW = def != null ? Math.Max(0d, (double)def.Weight) : 0.25d;
                int remaining = st.Quantity;

                // 1) Tenta mesclar primeiro em pilhas existentes (nao consome slot adicional, mas respeita MaxWeight).
                if (GridPlacements.Count == Stacks.Count)
                {
                    for (int sIdx = 0; sIdx < Stacks.Count && remaining > 0; sIdx++)
                    {
                        var existing = Stacks[sIdx];
                        if (existing == null || existing.Quantity <= 0) continue;
                        if (!string.Equals(existing.ItemId, placedItemId, StringComparison.Ordinal)) continue;
                        if (existing.Quality != st.Quality || existing.Quantity >= max) continue;
                        var gp = GridPlacements[sIdx];
                        if (gp == null || !string.Equals(gp.ItemId, placedItemId, StringComparison.Ordinal) || gp.Quality != st.Quality)
                            continue;

                        long room = (long)max - existing.Quantity;
                        int mergeQty = (int)Math.Min(remaining, room);
                        if (!InfiniteBackpack && unitW > 0d)
                        {
                            double freeWeight = maxWeightLimit - currentWeight;
                            if (freeWeight <= 0d) break;
                            long fitByWeight = (long)Math.Floor(freeWeight / unitW);
                            if (fitByWeight <= 0) break;
                            mergeQty = (int)Math.Min(mergeQty, fitByWeight);
                            while (mergeQty > 0 && currentWeight + unitW * mergeQty > maxWeightLimit)
                                mergeQty--;
                            if (mergeQty <= 0) break;
                        }

                        existing.Quantity += mergeQty;
                        gp.Quantity = existing.Quantity;
                        currentWeight += unitW * mergeQty;
                        claimed += mergeQty;
                        remaining -= mergeQty;
                    }
                }

                // 2) Abre novos stacks respeitando MaxSlots, MaxWeight e grade ocupada (salvo InfiniteBackpack).
                while (remaining > 0)
                {
                    if (!InfiniteBackpack && CountBagStacksForCapacity() >= MaxSlots)
                    {
                        still.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = remaining });
                        remaining = 0;
                        break;
                    }

                    int chunk = Math.Min(max, remaining);
                    if (!InfiniteBackpack && unitW > 0d)
                    {
                        double freeWeight = maxWeightLimit - currentWeight;
                        if (freeWeight <= 0d)
                        {
                            still.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = remaining });
                            remaining = 0;
                            break;
                        }
                        long fitByWeight = (long)Math.Floor(freeWeight / unitW);
                        if (fitByWeight <= 0)
                        {
                            still.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = remaining });
                            remaining = 0;
                            break;
                        }
                        chunk = (int)Math.Min(chunk, fitByWeight);
                        while (chunk > 0 && currentWeight + unitW * chunk > maxWeightLimit)
                            chunk--;
                        if (chunk <= 0)
                        {
                            still.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = remaining });
                            remaining = 0;
                            break;
                        }
                    }

                    if (!TryFindOpenCellOnMatrix(matrix, w, h, out int gx, out int gy))
                    {
                        if (InfiniteBackpack)
                        {
                            matrix = GrowOccupancyMatrix(matrix, matrix.GetLength(1) + Math.Max(8, h + 4));
                            if (!TryFindOpenCellOnMatrix(matrix, w, h, out gx, out gy))
                            {
                                still.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = remaining });
                                remaining = 0;
                                break;
                            }
                        }
                        else
                        {
                            still.Add(new ItemStack { ItemId = st.ItemId, Quality = st.Quality, Quantity = remaining });
                            remaining = 0;
                            break;
                        }
                    }
                    MarkMatrix(matrix, gx, gy, w, h, true);
                    var placed = new ItemStack { ItemId = placedItemId, Quality = st.Quality, Quantity = chunk };
                    Stacks.Add(placed);
                    GridPlacements.Add(new InventoryGridPlacement
                    {
                        PlacementId = Guid.NewGuid().ToString("N").Substring(0, 10),
                        ItemId = placed.ItemId,
                        Quality = placed.Quality,
                        Quantity = placed.Quantity,
                        GridX = gx,
                        GridY = gy,
                        Width = w,
                        Height = h
                    });
                    currentWeight += unitW * chunk;
                    claimed += chunk;
                    remaining -= chunk;
                }
            }
            OverflowMailbox = still;
            return claimed;
        }

        public int GetOverflowQuantity(string itemId = null)
        {
            if (OverflowMailbox == null) return 0;
            long n = 0;
            for (int i = 0; i < OverflowMailbox.Count; i++)
            {
                var st = OverflowMailbox[i];
                if (st == null || st.Quantity <= 0) continue;
                if (itemId != null && st.ItemId != itemId) continue;
                n += st.Quantity;
            }
            return n > int.MaxValue ? int.MaxValue : (int)n;
        }

        private void EmitCapacityExceeded(InventoryRejectReason reason)
        {
            string voiceMsg = LocalizationCatalog.GetOverweightVoiceLine(PreferredLanguage);
            OnInventoryCapacityExceeded?.Invoke(reason, voiceMsg);
        }

        private bool[,] BuildOccupancyMatrix()
        {
            int rows = EffectiveGridRows;
            bool[,] matrix = new bool[GridColumns, rows];
            for (int i = 0; i < GridPlacements.Count; i++)
            {
                var p = GridPlacements[i];
                if (p == null || p.Quantity <= 0) continue;
                if (IsZeroSpaceCompartmentId(p.ItemId)) continue;
                MarkMatrix(matrix, p.GridX, p.GridY, Math.Max(1, p.Width), Math.Max(1, p.Height), true);
            }
            return matrix;
        }

        private static bool[,] GrowOccupancyMatrix(bool[,] source, int newRows)
        {
            int cols = source != null ? source.GetLength(0) : GridColumns;
            int oldRows = source != null ? source.GetLength(1) : GridRows;
            int targetRows = Math.Max(oldRows, newRows);
            bool[,] grown = new bool[cols, targetRows];
            if (source != null)
            {
                for (int x = 0; x < cols; x++)
                {
                    for (int y = 0; y < oldRows; y++)
                        grown[x, y] = source[x, y];
                }
            }
            return grown;
        }

        private static bool TryFindOpenCellOnMatrix(bool[,] matrix, int w, int h, out int x, out int y)
        {
            int cols = matrix.GetLength(0);
            int rows = matrix.GetLength(1);
            for (int gy = 0; gy <= rows - h; gy++)
            {
                for (int gx = 0; gx <= cols - w; gx++)
                {
                    bool free = true;
                    for (int dy = 0; dy < h && free; dy++)
                    {
                        for (int dx = 0; dx < w; dx++)
                        {
                            if (matrix[gx + dx, gy + dy])
                            {
                                free = false;
                                break;
                            }
                        }
                    }
                    if (free)
                    {
                        x = gx;
                        y = gy;
                        return true;
                    }
                }
            }
            x = -1;
            y = -1;
            return false;
        }

        private static void MarkMatrix(bool[,] matrix, int gx, int gy, int w, int h, bool value)
        {
            int cols = matrix.GetLength(0);
            int rows = matrix.GetLength(1);
            for (int dy = 0; dy < h; dy++)
            {
                int py = gy + dy;
                if (py < 0 || py >= rows) continue;
                for (int dx = 0; dx < w; dx++)
                {
                    int px = gx + dx;
                    if (px < 0 || px >= cols) continue;
                    matrix[px, py] = value;
                }
            }
        }
    }
}
