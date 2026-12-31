using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core.Items
{
    public enum ShopModeTab
    {
        Buy = 0,
        Sell = 1,
        BuyBack = 2
    }

    public enum ShopCategoryFilter
    {
        All = 0,
        Consumables = 1,
        Materials = 2,
        Equipment = 3,
        Other = 4
    }

    public enum ShopSortMode
    {
        Name = 0,
        PriceAsc = 1,
        PriceDesc = 2,
        RarityDesc = 3
    }

    /// <summary>
    /// Item projetado de forma unificada para renderização em qualquer Loja NPC do jogo
    /// (Compra, Venda 25% ou Buy Back +5%). Toda loja do Planet Discover usa exatamente esta lógica.
    /// </summary>
    public sealed class UniversalShopRowModel
    {
        public ShopModeTab Mode;
        public string ItemId;
        public string DisplayName;
        public string Description;
        public ItemDefinition Definition;
        public ShopCategoryFilter Category;
        public EquipmentRarityTier Rarity;
        public ItemQuality Quality = ItemQuality.Normal;
        public int NormalBasePrice;
        public int EffectiveUnitPrice;
        public int MaxStock;           // <= 0 = ilimitado (na Compra)
        public int AvailableQuantity;  // estoque restante (Compra) ou quantidade na bolsa (Venda/BuyBack)
        public int BuybackIndex;       // índice em shop.BuybackItems quando Mode == BuyBack
        public bool HasPriceMarkup;    // true quando EffectiveUnitPrice > NormalBasePrice (exibe preço original riscado)
        public bool HasPriceDiscount;  // true quando EffectiveUnitPrice < NormalBasePrice (desconto de afinidade)
        public int MarkupOrDiscountPercent;
    }

    /// <summary>
    /// Motor universal puro (PlanetDiscover.Core · zero Unity) compartilhado por TODAS as lojas NPC:
    /// - Categorização (Todos / Consumíveis / Materiais / Equipamentos / Outros)
    /// - Busca textual em tempo real (PT-BR e EN)
    /// - Ordenação (Nome / Menor Preço / Maior Preço / Raridade)
    /// - Cálculo seguro de quantidade MÁX (respeitando Soberanos, Estoque e Peso da mochila)
    /// - Venda rápida de sucata / excedentes comuns ("VENDER SUCATA")
    /// - Cálculo de ocupação da mochila ("Mochila: X/Y")
    /// </summary>
    public static class UniversalShopLogic
    {
        public static ShopCategoryFilter ClassifyCategory(ItemDefinition def)
        {
            if (def == null) return ShopCategoryFilter.Other;
            switch (def.Category)
            {
                case ItemCategory.Consumable:
                case ItemCategory.Food:
                case ItemCategory.Seed:
                case ItemCategory.Crop:
                    return ShopCategoryFilter.Consumables;
                case ItemCategory.Ore:
                case ItemCategory.MonsterDrop:
                case ItemCategory.AnimalProduct:
                    return ShopCategoryFilter.Materials;
                case ItemCategory.Equipment:
                    return ShopCategoryFilter.Equipment;
                case ItemCategory.ShipPart:
                default:
                    return ShopCategoryFilter.Other;
            }
        }

        public static bool MatchesFilterAndSearch(
            ShopCategoryFilter itemCategory,
            string displayName,
            string description,
            ShopCategoryFilter activeFilter,
            string searchQuery)
        {
            if (activeFilter != ShopCategoryFilter.All && itemCategory != activeFilter)
                return false;

            if (string.IsNullOrWhiteSpace(searchQuery))
                return true;

            string q = searchQuery.Trim();
            if (!string.IsNullOrEmpty(displayName) &&
                displayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(description) &&
                description.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        public static List<UniversalShopRowModel> BuildRows(
            NpcMerchantShop shop,
            InventorySystem inventory,
            ShopModeTab mode,
            ShopCategoryFilter filter,
            ShopSortMode sortMode,
            string searchQuery,
            Func<string, string> textTranslator = null)
        {
            var rows = new List<UniversalShopRowModel>();
            string Tr(string s) => textTranslator != null && !string.IsNullOrEmpty(s) ? textTranslator(s) : (s ?? string.Empty);

            if (mode == ShopModeTab.Buy)
            {
                if (shop?.Stock != null)
                {
                    for (int i = 0; i < shop.Stock.Count; i++)
                    {
                        var entry = shop.Stock[i];
                        if (entry == null || string.IsNullOrEmpty(entry.ItemId)) continue;
                        if (!BossUniqueItemRules.CanAppearInShopForSale(entry.ItemId)) continue; // Únicos de Chefe NUNCA à venda em lojas
                        var def = ItemCatalog.Get(entry.ItemId);
                        if (def == null) continue; // ignora itens removidos/legados (ex.: eq_shoulder_pauldron de saves antigos)
                        if (!HistoricalItemRules.CanListInShop(def) || !BossUniqueItemRules.CanAppearInShopForSale(def)) continue; // históricos/Pets/BossUnique nunca à venda
                        var cat = ClassifyCategory(def);
                        string rawName = (def != null && !string.IsNullOrEmpty(def.Name))
                            ? def.Name
                            : (!string.IsNullOrEmpty(entry.DisplayName) ? entry.DisplayName : entry.ItemId);
                        string name = Tr(rawName);
                        string desc = Tr(def?.Description ?? string.Empty);

                        if (!MatchesFilterAndSearch(cat, name, desc, filter, searchQuery) &&
                            !MatchesFilterAndSearch(cat, rawName, def?.Description, filter, searchQuery))
                            continue;

                        int effPrice = shop.GetEffectiveBuyUnitPrice(entry);
                        int basePrice = Math.Max(1, entry.NormalBasePrice);
                        int pctDelta = (int)Math.Round(((effPrice - basePrice) / (double)basePrice) * 100.0);

                        rows.Add(new UniversalShopRowModel
                        {
                            Mode = ShopModeTab.Buy,
                            ItemId = entry.ItemId,
                            DisplayName = name,
                            Description = desc,
                            Definition = def,
                            Category = cat,
                            Rarity = def != null ? def.RarityTier : EquipmentRarityTier.Normal,
                            NormalBasePrice = basePrice,
                            EffectiveUnitPrice = effPrice,
                            MaxStock = entry.MaxStock,
                            AvailableQuantity = entry.MaxStock > 0 ? Math.Max(0, entry.RemainingStock) : 99,
                            BuybackIndex = -1,
                            HasPriceMarkup = effPrice > basePrice,
                            HasPriceDiscount = effPrice < basePrice,
                            MarkupOrDiscountPercent = pctDelta
                        });
                    }
                }
            }
            else if (mode == ShopModeTab.Sell)
            {
                if (inventory != null)
                {
                    inventory.EnsureGridSynchronized();
                    // Alinha comparação de IDs em OrdinalIgnoreCase e canonicaliza por def.Id para evitar divergir de InventorySystem.GetCount/RemoveItem
                    var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    if (inventory.GridPlacements != null && inventory.GridPlacements.Count > 0)
                    {
                        for (int i = 0; i < inventory.GridPlacements.Count; i++)
                        {
                            var p = inventory.GridPlacements[i];
                            if (p == null || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0) continue;
                            var pDef = ItemCatalog.Get(p.ItemId);
                            if (pDef == null) continue;
                            long sum = (counts.TryGetValue(pDef.Id, out int cur) ? (long)cur : 0L) + p.Quantity;
                            counts[pDef.Id] = sum > int.MaxValue ? int.MaxValue : (int)sum;
                        }
                    }
                    else if (inventory.Stacks != null)
                    {
                        for (int i = 0; i < inventory.Stacks.Count; i++)
                        {
                            var st = inventory.Stacks[i];
                            if (st == null || string.IsNullOrEmpty(st.ItemId) || st.Quantity <= 0) continue;
                            var stDef = ItemCatalog.Get(st.ItemId);
                            if (stDef == null) continue;
                            long sum = (counts.TryGetValue(stDef.Id, out int cur) ? (long)cur : 0L) + st.Quantity;
                            counts[stDef.Id] = sum > int.MaxValue ? int.MaxValue : (int)sum;
                        }
                    }

                    if (inventory.FarmStacks != null)
                    {
                        for (int i = 0; i < inventory.FarmStacks.Count; i++)
                        {
                            var fst = inventory.FarmStacks[i];
                            if (fst == null || string.IsNullOrEmpty(fst.ItemId) || fst.Quantity <= 0) continue;
                            var fstDef = ItemCatalog.Get(fst.ItemId) ?? ItemCatalog.Get(fst.ItemId.ToLowerInvariant());
                            if (fstDef == null) continue;
                            long sum = (counts.TryGetValue(fstDef.Id, out int cur) ? (long)cur : 0L) + fst.Quantity;
                            counts[fstDef.Id] = sum > int.MaxValue ? int.MaxValue : (int)sum;
                        }
                    }

                    foreach (var kv in counts)
                    {
                        var def = ItemCatalog.Get(kv.Key);
                        if (def == null || !HistoricalItemRules.CanListInShop(def) || !def.CanSell) continue; // históricos/Pets/Mochilas fora da lista de venda
                        var cat = ClassifyCategory(def);
                        string name = Tr(def.Name);
                        string desc = Tr(def.Description ?? string.Empty);

                        if (!MatchesFilterAndSearch(cat, name, desc, filter, searchQuery) &&
                            !MatchesFilterAndSearch(cat, def.Name, def.Description, filter, searchQuery))
                            continue;

                        int sellUnit = NpcMerchantShop.ComputeSellValue(def.BasePrice);
                        rows.Add(new UniversalShopRowModel
                        {
                            Mode = ShopModeTab.Sell,
                            ItemId = kv.Key,
                            DisplayName = name,
                            Description = desc,
                            Definition = def,
                            Category = cat,
                            Rarity = def.RarityTier,
                            NormalBasePrice = def.BasePrice,
                            EffectiveUnitPrice = sellUnit,
                            MaxStock = kv.Value,
                            AvailableQuantity = kv.Value,
                            BuybackIndex = -1,
                            HasPriceMarkup = false,
                            HasPriceDiscount = false,
                            MarkupOrDiscountPercent = -75
                        });
                    }
                }
            }
            else if (mode == ShopModeTab.BuyBack)
            {
                if (shop?.BuybackItems != null)
                {
                    for (int i = 0; i < shop.BuybackItems.Count; i++)
                    {
                        var bb = shop.BuybackItems[i];
                        if (bb == null || bb.Quantity <= 0) continue;
                        var def = ItemCatalog.Get(bb.ItemId);
                        if (def == null || !HistoricalItemRules.CanListInShop(def)) continue;
                        var cat = ClassifyCategory(def);
                        string rawName = (def != null && !string.IsNullOrEmpty(def.Name))
                            ? def.Name
                            : (!string.IsNullOrEmpty(bb.DisplayName) ? bb.DisplayName : bb.ItemId);
                        string name = Tr(rawName);
                        string desc = Tr(def.Description ?? string.Empty);

                        if (!MatchesFilterAndSearch(cat, name, desc, filter, searchQuery) &&
                            !MatchesFilterAndSearch(cat, rawName, def.Description, filter, searchQuery))
                            continue;

                        ItemQuality bbQuality = Enum.IsDefined(typeof(ItemQuality), bb.Quality) ? bb.Quality : ItemQuality.Normal;

                        rows.Add(new UniversalShopRowModel
                        {
                            Mode = ShopModeTab.BuyBack,
                            ItemId = bb.ItemId,
                            DisplayName = name,
                            Description = desc,
                            Definition = def,
                            Category = cat,
                            Rarity = def.RarityTier,
                            Quality = bbQuality,
                            NormalBasePrice = bb.SoldUnitSovereigns,
                            EffectiveUnitPrice = bb.BuybackUnitSovereigns,
                            MaxStock = bb.Quantity,
                            AvailableQuantity = bb.Quantity,
                            BuybackIndex = i,
                            HasPriceMarkup = bb.BuybackUnitSovereigns > bb.SoldUnitSovereigns,
                            HasPriceDiscount = false,
                            MarkupOrDiscountPercent = 5
                        });
                    }
                }
            }

            SortRows(rows, sortMode);
            return rows;
        }

        public static void SortRows(List<UniversalShopRowModel> rows, ShopSortMode sortMode)
        {
            if (rows == null || rows.Count <= 1) return;
            rows.Sort((a, b) =>
            {
                switch (sortMode)
                {
                    case ShopSortMode.PriceAsc:
                        int pa = a.EffectiveUnitPrice.CompareTo(b.EffectiveUnitPrice);
                        return pa != 0 ? pa : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                    case ShopSortMode.PriceDesc:
                        int pd = b.EffectiveUnitPrice.CompareTo(a.EffectiveUnitPrice);
                        return pd != 0 ? pd : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                    case ShopSortMode.RarityDesc:
                        int rd = ((int)b.Rarity).CompareTo((int)a.Rarity);
                        return rd != 0 ? rd : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                    default:
                        return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                }
            });
        }

        /// <summary>Teto técnico para compras de estoque ilimitado (evita overflow); na prática ouro/mochila limitam antes.</summary>
        public const int UnlimitedBuyCap = 9999;

        public static int ComputeMaxActionQuantity(UniversalShopRowModel row, InventorySystem inventory)
        {
            if (row == null) return 0;
            if (row.Mode == ShopModeTab.Sell)
                return Math.Max(0, row.AvailableQuantity);

            bool isBuyBack = row.Mode == ShopModeTab.BuyBack;
            bool unlimited = !isBuyBack && row.MaxStock <= 0;
            int maxByStock = isBuyBack
                ? Math.Max(0, row.AvailableQuantity)
                : (row.MaxStock > 0 ? Math.Max(0, row.AvailableQuantity) : UnlimitedBuyCap);
            if (maxByStock <= 0) return 0;

            int unitPrice = Math.Max(1, row.EffectiveUnitPrice);
            int maxByGold = inventory != null ? Math.Max(0, inventory.Gold / unitPrice) : maxByStock;
            if (maxByGold <= 0) return 0;

            bool skipsBackpackLimits = row.Definition != null
                && (InventorySystem.IsFarmItem(row.Definition)
                    || HistoricalItemRules.IsPet(row.Definition)
                    || HistoricalItemRules.IsHistorical(row.Definition));

            int maxByWeight = maxByStock;
            if (!skipsBackpackLimits && inventory != null && !inventory.InfiniteBackpack && row.Definition != null && row.Definition.Weight > 0.0001f)
            {
                float freeWeight = Math.Max(0f, inventory.MaxWeight - inventory.CurrentWeight);
                double rawWeightFit = ((double)freeWeight + 0.0001) / row.Definition.Weight;
                maxByWeight = rawWeightFit >= maxByStock ? maxByStock : Math.Max(0, (int)Math.Floor(rawWeightFit));
            }
            if (maxByWeight <= 0) return 0;

            int maxBySpace = maxByStock;
            if (!skipsBackpackLimits && inventory != null && !inventory.InfiniteBackpack && row.Definition != null)
            {
                int maxStack = Math.Max(1, row.Definition.MaxStack);
                int itemW = Math.Max(1, row.Definition.GridWidth);
                int itemH = Math.Max(1, row.Definition.GridHeight);
                int rows = Math.Max(1, inventory.EffectiveGridRows);
                int cols = InventorySystem.GridColumns;

                ItemQuality targetQuality = isBuyBack && Enum.IsDefined(typeof(ItemQuality), row.Quality)
                    ? row.Quality
                    : ItemQuality.Normal;
                long mergeRoom = 0;
                int usedSlots = 0;
                if (inventory.Stacks != null)
                {
                    for (int i = 0; i < inventory.Stacks.Count; i++)
                    {
                        var s = inventory.Stacks[i];
                        if (s == null || string.IsNullOrEmpty(s.ItemId) || s.Quantity <= 0) continue;
                        if (IsZeroSpaceCompartmentItem(s.ItemId)) continue;
                        usedSlots++;
                        if (s.ItemId == row.ItemId && s.Quality == targetQuality && s.Quantity < maxStack)
                            mergeRoom += maxStack - s.Quantity;
                    }
                }

                if (mergeRoom < maxByStock)
                {
                    int freeSlots = Math.Max(0, inventory.MaxSlots - usedSlots);
                    long neededExtraStacks = ((long)maxByStock - mergeRoom + maxStack - 1) / maxStack;
                    int maxNewStacksToTry = (int)Math.Min(freeSlots, neededExtraStacks);

                    int fitNewStacks = 0;
                    if (maxNewStacksToTry > 0)
                    {
                        bool[,] occupied = new bool[cols, rows];
                        if (inventory.GridPlacements != null && inventory.GridPlacements.Count > 0)
                        {
                            for (int i = 0; i < inventory.GridPlacements.Count; i++)
                            {
                                var p = inventory.GridPlacements[i];
                                if (p == null || p.Quantity <= 0) continue;
                                if (IsZeroSpaceCompartmentItem(p.ItemId)) continue;
                                int pw = Math.Max(1, p.Width);
                                int ph = Math.Max(1, p.Height);
                                for (int dy = 0; dy < ph; dy++)
                                {
                                    int py = p.GridY + dy;
                                    if (py < 0 || py >= rows) continue;
                                    for (int dx = 0; dx < pw; dx++)
                                    {
                                        int px = p.GridX + dx;
                                        if (px >= 0 && px < cols)
                                            occupied[px, py] = true;
                                    }
                                }
                            }
                        }
                        else if (inventory.Stacks != null)
                        {
                            for (int i = 0; i < inventory.Stacks.Count; i++)
                            {
                                var s = inventory.Stacks[i];
                                if (s == null || string.IsNullOrEmpty(s.ItemId) || s.Quantity <= 0) continue;
                                if (IsZeroSpaceCompartmentItem(s.ItemId)) continue;
                                string cleanId = s.ItemId.Trim();
                                var sd = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
                                int sw = sd != null ? Math.Max(1, sd.GridWidth) : 1;
                                int sh = sd != null ? Math.Max(1, sd.GridHeight) : 1;
                                TryOccupyFirstOpenSlot(occupied, cols, rows, sw, sh);
                            }
                        }

                        for (int k = 0; k < maxNewStacksToTry; k++)
                        {
                            if (!TryOccupyFirstOpenSlot(occupied, cols, rows, itemW, itemH))
                                break;
                            fitNewStacks++;
                        }
                    }

                    long totalFit = mergeRoom + (long)fitNewStacks * maxStack;
                    maxBySpace = totalFit >= maxByStock ? maxByStock : (int)Math.Max(0L, totalFit);
                }
            }

            int limit = Math.Min(maxByStock, Math.Min(maxByGold, Math.Min(maxByWeight, maxBySpace)));
            if (limit <= 0) return 0;
            // Estoque ilimitado já está limitado por UnlimitedBuyCap; BuyBack e estoque limitado usam a quantidade real (sem teto 99).
            return unlimited ? Math.Min(UnlimitedBuyCap, limit) : limit;
        }

        private static bool IsZeroSpaceCompartmentItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            string clean = itemId.Trim();
            var def = ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
            if (def != null)
            {
                return InventorySystem.IsFarmItem(def)
                    || HistoricalItemRules.IsPet(def)
                    || HistoricalItemRules.IsHistorical(def);
            }
            return InventorySystem.IsPetItem(clean)
                || InventorySystem.IsFarmItem(clean)
                || InventorySystem.IsHistoricalItem(clean);
        }

        private static bool TryOccupyFirstOpenSlot(bool[,] occupied, int cols, int rows, int w, int h)
        {
            for (int gy = 0; gy <= rows - h; gy++)
            {
                for (int gx = 0; gx <= cols - w; gx++)
                {
                    bool free = true;
                    for (int dy = 0; dy < h && free; dy++)
                    {
                        for (int dx = 0; dx < w; dx++)
                        {
                            if (occupied[gx + dx, gy + dy])
                            {
                                free = false;
                                break;
                            }
                        }
                    }
                    if (!free) continue;
                    for (int dy = 0; dy < h; dy++)
                    {
                        for (int dx = 0; dx < w; dx++)
                            occupied[gx + dx, gy + dy] = true;
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Identifica itens de sucata / espólios comuns vendáveis rapidamente pelo botão "VENDER SUCATA"
        /// (nunca vende poções médicas, gemas, cristais do destino nem equipamentos Raros/Épicos/Lendários/Únicos).
        /// </summary>
        public static bool IsQuickSellJunk(ItemDefinition def)
        {
            if (def == null || !def.CanSell) return false;
            if (HistoricalItemRules.IsProtected(def)) return false; // históricos/Pets nunca são sucata
            if (BossUniqueItemRules.IsBossExclusive(def)) return false; // Únicos de Chefe nunca são sucata
            if (def.RarityTier > EquipmentRarityTier.Normal) return false; // Raro/Épico/Lendário/Ultra/Único/Único de Chefe nunca são sucata
            if (GemSocketManager.IsGem(def.Id)) return false;
            if (InventorySystem.IsFarmItem(def)) return false;
            if (InventorySystem.IsShipFuelItem(def.Id)) return false;
            if (def.Category == ItemCategory.Consumable || def.Category == ItemCategory.Food) return false;
            if (def.Category == ItemCategory.Seed || def.Category == ItemCategory.Crop || def.Category == ItemCategory.AnimalProduct) return false;
            if (def.Category == ItemCategory.ShipPart) return false;
            if (def.EquipSlot == EquipmentSlot.Backpack) return false;

            string idLow = (def.Id ?? string.Empty).ToLowerInvariant();
            if (idLow.Contains("crystal") || idLow.Contains("relic") || idLow.Contains("key") || idLow.Contains("quest"))
                return false;
            if (idLow.Contains("scrap") || idLow.Contains("sucata") || idLow.Contains("junk") || idLow.Contains("fragment") || idLow.Contains("shard"))
                return true;

            if (def.Category == ItemCategory.MonsterDrop && def.RarityTier == EquipmentRarityTier.Normal)
                return true;

            if (def.Category == ItemCategory.Equipment && def.RarityTier == EquipmentRarityTier.Normal)
                return true;

            return false;
        }

        public static int CountQuickSellJunkItems(InventorySystem inventory, out int estimatedSovereigns)
        {
            estimatedSovereigns = 0;
            if (inventory == null) return 0;
            inventory.EnsureGridSynchronized();
            long totalQty = 0;
            long est = 0;
            var stacks = inventory.Stacks;
            if (stacks == null) return 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                var st = stacks[i];
                if (st == null || string.IsNullOrEmpty(st.ItemId) || st.Quantity <= 0) continue;
                var def = ItemCatalog.Get(st.ItemId);
                if (!IsQuickSellJunk(def)) continue;
                totalQty += st.Quantity;
                est += (long)NpcMerchantShop.ComputeSellValue(def.BasePrice) * st.Quantity;
            }
            estimatedSovereigns = est > int.MaxValue ? int.MaxValue : (int)Math.Max(0L, est);
            return totalQty > int.MaxValue ? int.MaxValue : (int)totalQty;
        }

        public static bool TrySellAllJunk(
            NpcMerchantShop shop,
            InventorySystem inventory,
            out int itemsSold,
            out int totalSovereigns,
            out string message)
        {
            itemsSold = 0;
            totalSovereigns = 0;
            if (shop == null || inventory == null)
            {
                message = "Loja ou mochila indisponível.";
                return false;
            }

            inventory.EnsureGridSynchronized();
            var toSell = new List<(string Id, int Qty)>();
            if (inventory.Stacks != null)
            {
                for (int i = 0; i < inventory.Stacks.Count; i++)
                {
                    var st = inventory.Stacks[i];
                    if (st == null || string.IsNullOrEmpty(st.ItemId) || st.Quantity <= 0) continue;
                    var def = ItemCatalog.Get(st.ItemId);
                    if (IsQuickSellJunk(def))
                        toSell.Add((st.ItemId, st.Quantity));
                }
            }

            if (toSell.Count == 0)
            {
                message = "Nenhuma sucata ou equipamento comum sobrando na mochila.";
                return false;
            }

            // Afinidade: o lote inteiro conta como UMA transação (retorno decrescente + tetos) — não dá pra farmar com sucata.
            var affinityUnits = new List<KeyValuePair<EquipmentRarityTier, int>>();
            for (int i = 0; i < toSell.Count; i++)
            {
                if (shop.TrySellItem(inventory, toSell[i].Id, toSell[i].Qty, false, out int earned, out _))
                {
                    itemsSold += toSell[i].Qty;
                    totalSovereigns += earned;
                    var soldDef = ItemCatalog.Get(toSell[i].Id);
                    affinityUnits.Add(new KeyValuePair<EquipmentRarityTier, int>(
                        soldDef != null ? soldDef.RarityTier : EquipmentRarityTier.Normal, toSell[i].Qty));
                }
            }
            shop.RecordSellAffinity(affinityUnits);

            if (itemsSold <= 0)
            {
                message = "Não foi possível vender a sucata.";
                return false;
            }

            message = $"Sucata vendida: {itemsSold}x itens por +{totalSovereigns:N0} SOB!";
            return true;
        }

        public static void ComputeBackpackCellUsage(InventorySystem inventory, out int usedCells, out int totalCells)
        {
            int rows = inventory != null ? inventory.EffectiveGridRows : InventorySystem.GridRows;
            totalCells = InventorySystem.GridColumns * rows;
            usedCells = 0;
            if (inventory?.GridPlacements == null) return;
            for (int i = 0; i < inventory.GridPlacements.Count; i++)
            {
                var p = inventory.GridPlacements[i];
                if (p == null || p.Quantity <= 0) continue;
                if (IsZeroSpaceCompartmentItem(p.ItemId)) continue;
                usedCells += Math.Max(1, p.Width) * Math.Max(1, p.Height);
            }
            if (usedCells > totalCells) usedCells = totalCells;
        }

        public static string FormatRarityLabel(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return "RARO";
                case EquipmentRarityTier.Epic: return "ÉPICO";
                case EquipmentRarityTier.Legendary: return "LENDÁRIO";
                case EquipmentRarityTier.UltraLegendary: return "ULTRA LENDÁRIO";
                case EquipmentRarityTier.Unique: return "ÚNICO";
                case EquipmentRarityTier.BossUnique: return BossUniqueItemRules.TierLabelPt;
                default: return "COMUM";
            }
        }
    }
}
