using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Market
{
    /// <summary>
    /// Categorias oficiais de navegacao e filtragem do Mercado Global.
    /// </summary>
    public enum MarketCategory
    {
        All = 0,
        Equipment = 1,
        Potions = 2,
        Minerals = 3,
        Gems = 4,
        Food = 5,
        Materials = 6,
        Blueprints = 7,
        Other = 8
    }

    /// <summary>
    /// Sub-filtros de slot para a categoria Equipamentos no Mercado Global.
    /// </summary>
    public enum MarketEquipSlotFilter
    {
        All = 0,
        Weapons = 1,
        Shields = 2,
        Armor = 3,
        Accessories = 4,
        Jewelry = 5
    }

    /// <summary>
    /// Modos de ordenacao dos anuncios ativos no Mercado Global.
    /// </summary>
    public enum MarketSortMode
    {
        PriceAsc = 0,
        PriceDesc = 1,
        Newest = 2
    }

    /// <summary>
    /// Ciclo de vida de um anuncio no Mercado Global.
    /// </summary>
    public enum MarketListingStatus
    {
        Active = 0,
        Sold = 1,
        Cancelled = 2,
        Expired = 3
    }

    /// <summary>
    /// Tipos de entrega pendente no correio do Mercado Global.
    /// </summary>
    public enum MarketMailboxKind
    {
        Proceeds = 0,
        ItemReturn = 1,
        PurchaseOverflow = 2,
        BidRefund = 3,
        AuctionWon = 4,
        OrderRefund = 5
    }

    /// <summary>
    /// DTO puro de um anuncio do Mercado Global (compativel com JsonUtility).
    /// </summary>
    [Serializable]
    public sealed class MarketListing
    {
        public string Id = "";
        public string SellerAccountId = "";
        public string SellerName = "";
        public string ItemId = "";
        public string ItemName = "";
        public string Category = "other";
        public int Quality;
        public int Quantity;
        public int RemainingQty;
        public int UnitPriceSob;
        public string Status = "active";
        public long ExpiresAtMs;
        public long CreatedAtMs;
        public long UpdatedAtMs;
        public string EquipSlot = "";
        public int RarityTier;
        public int RequiredLevel;
        public string MetaJson = "{}";

        public bool IsActive =>
            string.Equals(Status, "active", StringComparison.OrdinalIgnoreCase) && RemainingQty > 0;

        public bool IsNpcListing =>
            string.Equals(SellerAccountId, GlobalMarketRules.NpcSellerId, StringComparison.OrdinalIgnoreCase);

        public MarketCategory CategoryEnum => GlobalMarketRules.ParseServerCategory(Category, fallbackOther: true);

        public MarketListingStatus StatusEnum => GlobalMarketRules.ParseServerStatus(Status);

        public ItemQuality QualityEnum => GlobalMarketRules.ClampQuality(Quality);

        public long TotalPriceSob => GlobalMarketRules.ComputeTotalSob(UnitPriceSob, RemainingQty);
    }

    /// <summary>
    /// Registro historico de uma venda concluida no Mercado Global.
    /// </summary>
    [Serializable]
    public sealed class MarketSaleRecord
    {
        public string Id = "";
        public string ListingId = "";
        public string ItemId = "";
        public string ItemName = "";
        public string Category = "other";
        public int Quality;
        public int Quantity;
        public int UnitPriceSob;
        public long TotalSob;
        public int FeeSob;
        public string SellerAccountId = "";
        public string SellerName = "";
        public string BuyerAccountId = "";
        public string BuyerName = "";
        public long SoldAtMs;
        public string EquipSlot = "";
        public int RarityTier;
        public int RequiredLevel;
        public string MetaJson = "{}";

        public MarketCategory CategoryEnum => GlobalMarketRules.ParseServerCategory(Category, fallbackOther: true);

        public ItemQuality QualityEnum => GlobalMarketRules.ClampQuality(Quality);
    }

    /// <summary>
    /// Item ou pagamento em Soberanos (SOB) aguardando resgate no correio do mercado.
    /// </summary>
    [Serializable]
    public sealed class MarketMailboxItem
    {
        public string Id = "";
        public string AccountId = "";
        public string Kind = "proceeds";
        public string ListingId = "";
        public string ItemId = "";
        public string ItemName = "";
        public string Category = "other";
        public int Quality;
        public int Quantity;
        public int SobAmount;
        public string Note = "";
        public long CreatedAtMs;
        public long ClaimedAtMs;
        public string EquipSlot = "";
        public int RarityTier;
        public int RequiredLevel;
        public string MetaJson = "{}";

        public bool IsClaimed => ClaimedAtMs > 0;

        public MarketMailboxKind KindEnum => GlobalMarketRules.ParseMailboxKind(Kind);

        public ItemQuality QualityEnum => GlobalMarketRules.ClampQuality(Quality);
    }

    /// <summary>
    /// Estatisticas recentes de preco de um item especifico no Mercado Global.
    /// </summary>
    [Serializable]
    public sealed class MarketItemPriceStats
    {
        public string ItemId = "";
        public int AvgPrice;
        public int MinPrice;
        public int MaxPrice;
        public int ActiveLowest;
        public int RecentSalesCount;
        public List<MarketSaleRecord> RecentSales = new List<MarketSaleRecord>();
    }

    /// <summary>
    /// Contagem de anuncios ativos por categoria para resumos do Mercado Global (compativel com JsonUtility).
    /// </summary>
    [Serializable]
    public sealed class MarketCategoryCount
    {
        public string Category = string.Empty;
        public int Count;
    }

    /// <summary>
    /// Preco medio historico agregado por item no Mercado Global (compativel com JsonUtility).
    /// </summary>
    [Serializable]
    public sealed class MarketItemAvgPrice
    {
        public string ItemId = string.Empty;
        public int AvgPrice;
        public int SalesCount;
    }

    /// <summary>
    /// Consulta de filtro, busca e ordenacao para listagens do Mercado Global.
    /// </summary>
    [Serializable]
    public sealed class MarketFilterQuery
    {
        public MarketCategory Category = MarketCategory.All;
        public MarketEquipSlotFilter SlotFilter = MarketEquipSlotFilter.All;
        public string Search = "";
        public MarketSortMode Sort = MarketSortMode.PriceAsc;
        public int Limit = 100;
        public int Offset;
        public bool IncludeInactive;
        public bool HotDealsOnly;
    }

    /// <summary>
    /// Regras puras (zero UnityEngine/Backend) do Mercado Global entre jogadores.
    /// </summary>
    public static class GlobalMarketRules
    {
        public const float TaxRate = 0.05f;
        public const int MaxActiveListingsPerAccount = 30;
        public const int MaxQuantityPerListing = 9999;
        public const int MaxUnitPriceSob = 99999999;
        public const int DefaultPageSize = 50;
        public const int MaxPageSize = 100;
        public const int MaxMetaJsonLength = 2048;
        public const long DefaultExpiryMs = 7L * 24L * 60L * 60L * 1000L;
        public const string NpcSellerId = "npc_global_exchange";
        public const string NpcSellerName = "Consórcio Áurea";

        private static readonly HashSet<string> DualStorageResourceIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "res_metals",
                "res_organic",
                "res_minerals"
            };

        private static readonly HashSet<string> BlockedBackpackIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "eq_backpack_t1",
                "eq_backpack_t2",
                "eq_backpack_t3"
            };

        // Starter shield blocked on Global Market to match server MARKET_BLOCKED_ITEM_IDS
        // without moving it into HistoricalItemRules (preserves the 25-historical-items invariant).
        private static readonly HashSet<string> BlockedStarterShieldIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "eq_escudo_do_destino"
            };

        private struct StarterSeedSpec
        {
            public readonly string SeedId;
            public readonly string ItemId;
            public readonly string FallbackName;
            public readonly int Quality;
            public readonly int Quantity;
            public readonly int UnitPriceSob;
            public readonly string FallbackEquipSlot;
            public readonly int FallbackRarityTier;
            public readonly int FallbackRequiredLevel;

            public StarterSeedSpec(
                string seedId,
                string itemId,
                string fallbackName,
                int quality,
                int quantity,
                int unitPriceSob,
                string fallbackEquipSlot = "",
                int fallbackRarityTier = 0,
                int fallbackRequiredLevel = 0)
            {
                SeedId = seedId;
                ItemId = itemId;
                FallbackName = fallbackName;
                Quality = quality;
                Quantity = quantity;
                UnitPriceSob = unitPriceSob;
                FallbackEquipSlot = fallbackEquipSlot ?? string.Empty;
                FallbackRarityTier = fallbackRarityTier;
                FallbackRequiredLevel = fallbackRequiredLevel;
            }
        }

        private static readonly StarterSeedSpec[] StarterSeeds =
        {
            new StarterSeedSpec("mkt_seed_01", "pot_heal", "Poção de Vida Inicial (T1)", 0, 25, 38),
            new StarterSeedSpec("mkt_seed_02", "pot_mana", "Poção de Mana Inicial (T1)", 0, 20, 48),
            new StarterSeedSpec("mkt_seed_03", "pot_heal_t2", "Poção de Vida Refinada (T2)", 1, 12, 105),
            new StarterSeedSpec("mkt_seed_04", "ore_iron", "Minério de Ferro", 0, 40, 36),
            new StarterSeedSpec("mkt_seed_05", "ore_crystal", "Cristal Aether", 1, 18, 102),
            new StarterSeedSpec("mkt_seed_06", "ore_meteor", "Fragmento Meteórico", 2, 8, 195),
            new StarterSeedSpec("mkt_seed_07", "res_metals", "Metais", 0, 50, 52),
            new StarterSeedSpec("mkt_seed_08", "res_minerals", "Minerais", 0, 45, 64),
            new StarterSeedSpec("mkt_seed_09", "res_organic", "Matéria Orgânica", 0, 50, 46),
            new StarterSeedSpec("mkt_seed_10", "item_warp_fuel", "Célula de Dobra", 0, 16, 68),
            new StarterSeedSpec("mkt_seed_11", "food_travel_ration", "Ração de Viagem Comum", 0, 30, 24),
            new StarterSeedSpec("mkt_seed_12", "gem_rubi_t1", "Gema Rubi Bruta (T1)", 0, 6, 135),
            new StarterSeedSpec("mkt_seed_13", "gem_safira_t1", "Gema Safira Bruta (T1)", 0, 6, 130),
            new StarterSeedSpec("mkt_seed_14", "gem_diamante_t1", "Gema Diamante Bruta (T1)", 0, 5, 140),
            new StarterSeedSpec("mkt_seed_15", "w1m_t1_lamina_titanio", "Lâmina Cinética de Titânio", 0, 1, 220, "Weapon", 1, 1),
            new StarterSeedSpec("mkt_seed_16", "w1m_t2_sabre_foton", "Sabre de Fótons Safira", 1, 1, 690, "Weapon", 2, 15),
            new StarterSeedSpec("mkt_seed_17", "w2r_t1_arco_composto", "Arco Composto Estelar", 0, 1, 210, "Weapon", 1, 1),
            new StarterSeedSpec("mkt_seed_18", "w2r_t2_cajado_eter", "Cajado de Éter Orbital", 1, 1, 720, "Weapon", 2, 15),
            new StarterSeedSpec("mkt_seed_19", "w1r_t1_pistola_pulso", "Pistola de Pulso Compacta", 0, 1, 205, "Weapon", 1, 1),
            new StarterSeedSpec("mkt_seed_20", "esc_t2_escudo_safira", "Escudo Hexagonal Safira", 1, 1, 580, "Shield", 2, 15),
            new StarterSeedSpec("mkt_seed_21", "eq_t1_md_explorador", "Traje Médio do Explorador Estelar", 0, 1, 195, "Armor", 1, 1),
            new StarterSeedSpec("mkt_seed_22", "eq_t2_hv_colosso", "Couraça Pesada do Colosso Safira", 2, 1, 860, "Armor", 2, 15),
            new StarterSeedSpec("mkt_seed_23", "elm_t2_md_vanguarda", "Capacete da Vanguarda", 1, 1, 440, "Headpiece", 2, 15),
            new StarterSeedSpec("mkt_seed_24", "bot_t2_botas_cineticas", "Botas Cinéticas de Propulsão", 0, 1, 360, "Feet", 2, 15),
            new StarterSeedSpec("mkt_seed_25", "anl_t2_anel_foco_ciano", "Anel de Foco Ciano", 1, 1, 420, "Ring", 2, 15),
            new StarterSeedSpec("mkt_seed_26", "col_t2_colar_prisma_azul", "Colar Prisma Safira", 2, 1, 640, "Necklace", 2, 15)
        };

        /// <summary>
        /// Calcula a taxa de 5% do Mercado Global, cobrando 0 SOB abaixo de 20 SOB e minimo de 1 SOB a partir de 20 SOB.
        /// </summary>
        public static int ComputeFeeSob(long totalSob)
        {
            if (totalSob < 20L)
                return 0;

            long fee = Math.Max(1L, (long)Math.Floor(totalSob * 0.05d));
            return fee > int.MaxValue ? int.MaxValue : (int)fee;
        }

        /// <summary>
        /// Multiplica preco unitario por quantidade sem overflow de inteiro de 32 bits.
        /// </summary>
        public static long ComputeTotalSob(int unitPriceSob, int quantity)
        {
            if (unitPriceSob <= 0 || quantity <= 0)
                return 0L;

            long price = unitPriceSob;
            long qty = quantity;
            if (price > long.MaxValue / qty)
                return long.MaxValue;

            return price * qty;
        }

        /// <summary>
        /// Calcula o valor liquido recebido pelo vendedor apos a taxa de 5%.
        /// </summary>
        public static int ComputeNetProceedsSob(long totalSob)
        {
            if (totalSob <= 0L)
                return 0;

            long net = Math.Max(0L, totalSob - ComputeFeeSob(totalSob));
            return net > int.MaxValue ? int.MaxValue : (int)net;
        }

        /// <summary>
        /// Classifica um item na categoria canonica do Mercado Global.
        /// </summary>
        public static MarketCategory ClassifyItem(ItemDefinition def)
        {
            if (def == null)
                return MarketCategory.Other;

            string id = def.Id ?? string.Empty;

            if (IsDualStorageResourceId(id) || id.StartsWith("ore_", StringComparison.OrdinalIgnoreCase))
                return MarketCategory.Minerals;

            if (GemSocketManager.IsGem(id) || GemSocketRules.IsSocketableId(id))
                return MarketCategory.Gems;

            if (id.StartsWith("bp_ship_", StringComparison.OrdinalIgnoreCase)
                || def.Category == ItemCategory.ShipPart
                || InventorySystem.IsShipFuelItem(id))
                return MarketCategory.Blueprints;

            switch (def.Category)
            {
                case ItemCategory.Equipment:
                    return MarketCategory.Equipment;
                case ItemCategory.Consumable:
                    return MarketCategory.Potions;
                case ItemCategory.Food:
                    return MarketCategory.Food;
                case ItemCategory.Ore:
                    if (id.StartsWith("frag_", StringComparison.OrdinalIgnoreCase)
                        || id.StartsWith("relic_", StringComparison.OrdinalIgnoreCase))
                        return MarketCategory.Other;
                    return MarketCategory.Minerals;
                case ItemCategory.MonsterDrop:
                case ItemCategory.Seed:
                case ItemCategory.Crop:
                case ItemCategory.AnimalProduct:
                    return MarketCategory.Materials;
                default:
                    return MarketCategory.Other;
            }
        }

        public static string ToServerCategory(MarketCategory cat)
        {
            switch (cat)
            {
                case MarketCategory.All: return "all";
                case MarketCategory.Equipment: return "equipment";
                case MarketCategory.Potions: return "potions";
                case MarketCategory.Minerals: return "minerals";
                case MarketCategory.Gems: return "gems";
                case MarketCategory.Food: return "food";
                case MarketCategory.Materials: return "materials";
                case MarketCategory.Blueprints: return "blueprints";
                case MarketCategory.Other: return "other";
                default: return "other";
            }
        }

        public static MarketCategory ParseServerCategory(string raw)
        {
            return ParseServerCategory(raw, fallbackOther: false);
        }

        internal static MarketCategory ParseServerCategory(string raw, bool fallbackOther)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return fallbackOther ? MarketCategory.Other : MarketCategory.All;

            switch (raw.Trim().ToLowerInvariant())
            {
                case "all": return MarketCategory.All;
                case "equipment": return MarketCategory.Equipment;
                case "potions": return MarketCategory.Potions;
                case "minerals": return MarketCategory.Minerals;
                case "gems": return MarketCategory.Gems;
                case "food": return MarketCategory.Food;
                case "materials": return MarketCategory.Materials;
                case "blueprints": return MarketCategory.Blueprints;
                case "other": return MarketCategory.Other;
                default: return MarketCategory.Other;
            }
        }

        public static string ToServerSlotFilter(MarketEquipSlotFilter filter)
        {
            switch (filter)
            {
                case MarketEquipSlotFilter.Weapons: return "weapons";
                case MarketEquipSlotFilter.Shields: return "shields";
                case MarketEquipSlotFilter.Armor: return "armor";
                case MarketEquipSlotFilter.Accessories: return "accessories";
                case MarketEquipSlotFilter.Jewelry: return "jewelry";
                default: return "all";
            }
        }

        public static MarketEquipSlotFilter ParseServerSlotFilter(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return MarketEquipSlotFilter.All;

            switch (raw.Trim().ToLowerInvariant())
            {
                case "weapons": return MarketEquipSlotFilter.Weapons;
                case "shields": return MarketEquipSlotFilter.Shields;
                case "armor": return MarketEquipSlotFilter.Armor;
                case "accessories": return MarketEquipSlotFilter.Accessories;
                case "jewelry": return MarketEquipSlotFilter.Jewelry;
                default: return MarketEquipSlotFilter.All;
            }
        }

        public static bool MatchesEquipSlotFilter(string equipSlotName, MarketEquipSlotFilter filter)
        {
            if (filter == MarketEquipSlotFilter.All)
                return true;

            if (string.IsNullOrWhiteSpace(equipSlotName))
                return false;

            string slot = equipSlotName.Trim();
            switch (filter)
            {
                case MarketEquipSlotFilter.Weapons:
                    return string.Equals(slot, "Weapon", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(slot, "HiddenWeapon", StringComparison.OrdinalIgnoreCase);
                case MarketEquipSlotFilter.Shields:
                    return string.Equals(slot, "Shield", StringComparison.OrdinalIgnoreCase);
                case MarketEquipSlotFilter.Armor:
                    return string.Equals(slot, "Armor", StringComparison.OrdinalIgnoreCase);
                case MarketEquipSlotFilter.Accessories:
                    return string.Equals(slot, "Headpiece", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(slot, "Gloves", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(slot, "LegShinKnee", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(slot, "Feet", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(slot, "Forearm", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(slot, "Arm", StringComparison.OrdinalIgnoreCase);
                case MarketEquipSlotFilter.Jewelry:
                    return string.Equals(slot, "Ring", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(slot, "Necklace", StringComparison.OrdinalIgnoreCase);
                default:
                    return true;
            }
        }

        /// <summary>
        /// Formata um resumo compacto dos bonus de equipamento em texto puro (zero emojis/glifos proibidos).
        /// Ex.: "+18 ATK  +4% CRIT  2 Gemas"
        /// </summary>
        public static string FormatCompactEquipmentStats(ItemDefinition def)
        {
            if (def == null)
                return string.Empty;

            var parts = new List<string>(14);
            AppendSignedStat(parts, def.BonusAtk, "ATK");
            AppendSignedStat(parts, def.BonusMag, "MAG");
            AppendSignedStat(parts, def.BonusDef, "DEF");
            AppendSignedStat(parts, def.BonusMDef, "MDEF");
            AppendSignedStat(parts, def.BonusMaxHp, "HP");
            AppendSignedStat(parts, def.BonusMaxMp, "MP");
            AppendSignedStat(parts, def.BonusStr, "STR");
            AppendSignedStat(parts, def.BonusInt, "INT");
            AppendSignedStat(parts, def.BonusDex, "DEX");
            AppendSignedStat(parts, def.BonusSta, "STA");
            AppendSignedStat(parts, def.BonusSpeed, "SPD");

            int critPct = (int)Math.Round(def.BonusCritChance * 100f);
            if (critPct != 0)
                parts.Add((critPct > 0 ? "+" : string.Empty) + critPct + "% CRIT");

            int hitPct = (int)Math.Round(def.BonusHitChance * 100f);
            if (hitPct != 0)
                parts.Add((hitPct > 0 ? "+" : string.Empty) + hitPct + "% HIT");

            if (def.GemSlots > 0)
                parts.Add(def.GemSlots == 1 ? "1 Gema" : def.GemSlots + " Gemas");

            return parts.Count == 0 ? string.Empty : string.Join("  ", parts);
        }

        private static void AppendSignedStat(List<string> parts, int value, string label)
        {
            if (value == 0)
                return;

            parts.Add((value > 0 ? "+" : string.Empty) + value + " " + label);
        }

        public static string ToServerSort(MarketSortMode sort)
        {
            switch (sort)
            {
                case MarketSortMode.PriceDesc: return "price_desc";
                case MarketSortMode.Newest: return "newest";
                default: return "price_asc";
            }
        }

        public static MarketSortMode ParseServerSort(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return MarketSortMode.PriceAsc;

            switch (raw.Trim().ToLowerInvariant())
            {
                case "price_desc": return MarketSortMode.PriceDesc;
                case "newest": return MarketSortMode.Newest;
                default: return MarketSortMode.PriceAsc;
            }
        }

        public static string ToServerStatus(MarketListingStatus status)
        {
            switch (status)
            {
                case MarketListingStatus.Sold: return "sold";
                case MarketListingStatus.Cancelled: return "cancelled";
                case MarketListingStatus.Expired: return "expired";
                default: return "active";
            }
        }

        public static MarketListingStatus ParseServerStatus(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return MarketListingStatus.Active;

            switch (raw.Trim().ToLowerInvariant())
            {
                case "sold": return MarketListingStatus.Sold;
                case "cancelled": return MarketListingStatus.Cancelled;
                case "expired": return MarketListingStatus.Expired;
                default: return MarketListingStatus.Active;
            }
        }

        public static string ToServerMailboxKind(MarketMailboxKind kind)
        {
            switch (kind)
            {
                case MarketMailboxKind.ItemReturn: return "item_return";
                case MarketMailboxKind.PurchaseOverflow: return "purchase_overflow";
                case MarketMailboxKind.BidRefund: return "bid_refund";
                case MarketMailboxKind.AuctionWon: return "auction_won";
                case MarketMailboxKind.OrderRefund: return "order_refund";
                default: return "proceeds";
            }
        }

        public static MarketMailboxKind ParseMailboxKind(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return MarketMailboxKind.Proceeds;

            switch (raw.Trim().ToLowerInvariant())
            {
                case "item_return": return MarketMailboxKind.ItemReturn;
                case "purchase_overflow": return MarketMailboxKind.PurchaseOverflow;
                case "bid_refund": return MarketMailboxKind.BidRefund;
                case "auction_won": return MarketMailboxKind.AuctionWon;
                case "order_refund": return MarketMailboxKind.OrderRefund;
                default: return MarketMailboxKind.Proceeds;
            }
        }

        public static ItemQuality ClampQuality(int quality)
        {
            if (quality <= (int)ItemQuality.Normal) return ItemQuality.Normal;
            if (quality >= (int)ItemQuality.Cosmic) return ItemQuality.Cosmic;
            return (ItemQuality)quality;
        }

        /// <summary>
        /// Verifica se um item pode ser anunciado no Mercado Global entre jogadores.
        /// Bloqueia itens invalidos, historicos/story-bound, pets e mochilas (eq_backpack_t1..t3).
        /// Permite todos os demais itens, inclusive drops exclusivos de Chefes (BossUnique).
        /// </summary>
        public static bool CanListOnMarket(ItemDefinition def, out string reasonKey)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.Id))
            {
                reasonKey = "market.err.invalid_item";
                return false;
            }

            if (def.IsHistorical || def.IsStoryBound || HistoricalItemRules.IsProtected(def))
            {
                reasonKey = "market.err.historical_or_pet";
                return false;
            }

            if (BlockedStarterShieldIds.Contains(def.Id))
            {
                reasonKey = "market.err.historical_or_pet";
                return false;
            }

            if (def.EquipSlot == EquipmentSlot.Backpack || BlockedBackpackIds.Contains(def.Id))
            {
                reasonKey = "market.err.backpack_bound";
                return false;
            }

            reasonKey = string.Empty;
            return true;
        }

        public static bool CanListOnMarket(string itemId, out string reasonKey)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                reasonKey = "market.err.invalid_item";
                return false;
            }

            return CanListOnMarket(ItemCatalog.Get(itemId), out reasonKey);
        }

        /// <summary>
        /// Recursos com armazenamento duplo (ResourceMineSystem + pilha no Inventario).
        /// </summary>
        public static bool IsDualStorageResourceId(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && DualStorageResourceIds.Contains(itemId);
        }

        /// <summary>
        /// Sugere preco unitario preferindo media historica, depois menor anuncio ativo, e por fim BasePrice x qualidade.
        /// </summary>
        public static int ComputeSuggestedUnitPrice(ItemDefinition def, ItemQuality quality, MarketItemPriceStats stats = null)
        {
            if (stats != null)
            {
                if (stats.AvgPrice > 0)
                    return Math.Min(MaxUnitPriceSob, stats.AvgPrice);
                if (stats.ActiveLowest > 0)
                    return Math.Min(MaxUnitPriceSob, stats.ActiveLowest);
            }

            if (def == null)
                return 1;

            int basePrice = Math.Max(1, def.BasePrice);
            long computed = Math.Max(1L, (long)Math.Round(basePrice * (double)ItemCatalog.QualityPriceMultiplier(quality)));
            return computed > MaxUnitPriceSob ? MaxUnitPriceSob : (int)computed;
        }

        /// <summary>
        /// Aplica filtro de categoria, sub-filtro de slot de equipamento, busca textual, ordenacao e paginacao sobre uma sequencia de anuncios.
        /// </summary>
        public static List<MarketListing> FilterAndSort(IEnumerable<MarketListing> source, MarketFilterQuery query)
        {
            var result = new List<MarketListing>();
            if (source == null)
                return result;

            var q = query ?? new MarketFilterQuery();
            string term = string.IsNullOrWhiteSpace(q.Search) ? string.Empty : q.Search.Trim();

            IEnumerable<MarketListing> iterSource = source;
            List<MarketListing> activePool = null;
            if (q.HotDealsOnly)
            {
                var buffered = new List<MarketListing>();
                activePool = new List<MarketListing>();
                foreach (var item in source)
                {
                    if (item == null)
                        continue;

                    buffered.Add(item);
                    if (item.IsActive)
                        activePool.Add(item);
                }

                iterSource = buffered;
            }

            foreach (var listing in iterSource)
            {
                if (listing == null)
                    continue;

                if (!q.IncludeInactive && !listing.IsActive)
                    continue;

                if (q.Category != MarketCategory.All)
                {
                    MarketCategory cat = string.IsNullOrWhiteSpace(listing.Category)
                        ? ClassifyItem(ItemCatalog.Get(listing.ItemId))
                        : listing.CategoryEnum;
                    if (cat != q.Category)
                        continue;
                }

                if (q.Category == MarketCategory.Equipment && q.SlotFilter != MarketEquipSlotFilter.All)
                {
                    string slotName = listing.EquipSlot;
                    if (string.IsNullOrWhiteSpace(slotName))
                    {
                        ItemDefinition def = ItemCatalog.Get(listing.ItemId);
                        if (def != null && def.EquipSlot != EquipmentSlot.None)
                            slotName = def.EquipSlot.ToString();
                    }

                    if (!MatchesEquipSlotFilter(slotName, q.SlotFilter))
                        continue;
                }

                if (term.Length > 0 && !MatchesSearch(listing, term))
                    continue;

                if (q.HotDealsOnly)
                {
                    MarketDealEvaluation deal = GlobalMarketGamification.EvaluateDeal(listing, null, activePool);
                    if (deal == null || deal.Signal != MarketDealSignal.HotDeal)
                        continue;
                }

                result.Add(listing);
            }

            MarketSortMode sortMode = q.Sort;
            result.Sort((a, b) => CompareListings(a, b, sortMode));

            int offset = Math.Max(0, q.Offset);
            if (offset >= result.Count)
                return new List<MarketListing>();

            int limit = q.Limit > 0 ? Math.Min(q.Limit, MaxPageSize) : DefaultPageSize;
            int count = Math.Min(limit, result.Count - offset);
            if (offset == 0 && count >= result.Count)
                return result;

            return result.GetRange(offset, count);
        }

        private static bool MatchesSearch(MarketListing listing, string term)
        {
            if (ContainsOrdinalIgnoreCase(listing.ItemName, term)) return true;
            if (ContainsOrdinalIgnoreCase(listing.ItemId, term)) return true;
            if (ContainsOrdinalIgnoreCase(listing.SellerName, term)) return true;

            var def = ItemCatalog.Get(listing.ItemId);
            if (def != null && ContainsOrdinalIgnoreCase(def.Name, term))
                return true;

            return false;
        }

        private static bool ContainsOrdinalIgnoreCase(string text, string value)
        {
            return !string.IsNullOrEmpty(text)
                && text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int CompareListings(MarketListing a, MarketListing b, MarketSortMode sortMode)
        {
            int cmp;
            switch (sortMode)
            {
                case MarketSortMode.PriceDesc:
                    cmp = b.UnitPriceSob.CompareTo(a.UnitPriceSob);
                    if (cmp != 0) return cmp;
                    cmp = b.CreatedAtMs.CompareTo(a.CreatedAtMs);
                    if (cmp != 0) return cmp;
                    break;
                case MarketSortMode.Newest:
                    cmp = b.CreatedAtMs.CompareTo(a.CreatedAtMs);
                    if (cmp != 0) return cmp;
                    cmp = a.UnitPriceSob.CompareTo(b.UnitPriceSob);
                    if (cmp != 0) return cmp;
                    break;
                default:
                    cmp = a.UnitPriceSob.CompareTo(b.UnitPriceSob);
                    if (cmp != 0) return cmp;
                    cmp = b.CreatedAtMs.CompareTo(a.CreatedAtMs);
                    if (cmp != 0) return cmp;
                    break;
            }

            return string.Compare(a.Id ?? string.Empty, b.Id ?? string.Empty, StringComparison.Ordinal);
        }

        /// <summary>
        /// Builds a deterministic compact JSON object (&lt;= 2048 chars) containing only verified non-zero
        /// catalog fields from ItemDefinition using a pure StringBuilder (zero external dependencies).
        /// </summary>
        public static string BuildCompactItemMetaJson(ItemDefinition def)
        {
            if (def == null)
                return "{}";

            var sb = new StringBuilder(192);
            sb.Append('{');
            bool hasField = false;

            if (def.EquipSlot != EquipmentSlot.None)
                AppendJsonStringField(sb, ref hasField, "slot", def.EquipSlot.ToString());
            if ((int)def.RarityTier != 0)
                AppendJsonIntField(sb, ref hasField, "rarity", (int)def.RarityTier);
            if (def.RequiredLevel > 0)
                AppendJsonIntField(sb, ref hasField, "reqLv", def.RequiredLevel);
            AppendJsonFloatField(sb, ref hasField, "weight", def.Weight, 3, "0.###");

            if (def.BonusAtk != 0) AppendJsonIntField(sb, ref hasField, "atk", def.BonusAtk);
            if (def.BonusMag != 0) AppendJsonIntField(sb, ref hasField, "mag", def.BonusMag);
            if (def.BonusDef != 0) AppendJsonIntField(sb, ref hasField, "def", def.BonusDef);
            if (def.BonusMDef != 0) AppendJsonIntField(sb, ref hasField, "mdef", def.BonusMDef);
            if (def.BonusMaxHp != 0) AppendJsonIntField(sb, ref hasField, "hp", def.BonusMaxHp);
            if (def.BonusMaxMp != 0) AppendJsonIntField(sb, ref hasField, "mp", def.BonusMaxMp);
            if (def.BonusStr != 0) AppendJsonIntField(sb, ref hasField, "str", def.BonusStr);
            if (def.BonusInt != 0) AppendJsonIntField(sb, ref hasField, "int", def.BonusInt);
            if (def.BonusDex != 0) AppendJsonIntField(sb, ref hasField, "dex", def.BonusDex);
            if (def.BonusSta != 0) AppendJsonIntField(sb, ref hasField, "sta", def.BonusSta);
            if (def.BonusSpeed != 0) AppendJsonIntField(sb, ref hasField, "spd", def.BonusSpeed);

            AppendJsonFloatField(sb, ref hasField, "crit", def.BonusCritChance, 4, "0.####");
            AppendJsonFloatField(sb, ref hasField, "hit", def.BonusHitChance, 4, "0.####");

            if (def.BonusRange != 0) AppendJsonIntField(sb, ref hasField, "rng", def.BonusRange);
            if (def.BonusJump != 0) AppendJsonIntField(sb, ref hasField, "jmp", def.BonusJump);
            if (def.GemSlots > 0) AppendJsonIntField(sb, ref hasField, "sockets", def.GemSlots);
            if (def.IsTwoHanded) AppendJsonBoolField(sb, ref hasField, "twoHanded", true);
            if (!string.IsNullOrWhiteSpace(def.ArmorSetId))
                AppendJsonStringField(sb, ref hasField, "set", def.ArmorSetId.Trim());

            if (def.HealHp != 0) AppendJsonIntField(sb, ref hasField, "healHp", def.HealHp);
            if (def.RestoreMp != 0) AppendJsonIntField(sb, ref hasField, "restoreMp", def.RestoreMp);
            AppendJsonFloatField(sb, ref hasField, "shield", def.ShipShieldBonus, 2, "0.##");
            AppendJsonFloatField(sb, ref hasField, "warp", def.ShipWarpSpeedBonus, 2, "0.##");

            if (!hasField)
                return "{}";

            sb.Append('}');
            return sb.Length <= MaxMetaJsonLength ? sb.ToString() : "{}";
        }

        private static void AppendJsonFieldPrefix(StringBuilder sb, ref bool hasField, string key)
        {
            if (hasField)
                sb.Append(',');
            AppendJsonEscapedString(sb, key);
            sb.Append(':');
            hasField = true;
        }

        private static void AppendJsonIntField(StringBuilder sb, ref bool hasField, string key, int value)
        {
            int savedLen = sb.Length;
            bool savedHasField = hasField;
            AppendJsonFieldPrefix(sb, ref hasField, key);
            sb.Append(value.ToString(CultureInfo.InvariantCulture));
            if (sb.Length + 1 > MaxMetaJsonLength)
            {
                sb.Length = savedLen;
                hasField = savedHasField;
            }
        }

        private static void AppendJsonBoolField(StringBuilder sb, ref bool hasField, string key, bool value)
        {
            int savedLen = sb.Length;
            bool savedHasField = hasField;
            AppendJsonFieldPrefix(sb, ref hasField, key);
            sb.Append(value ? "true" : "false");
            if (sb.Length + 1 > MaxMetaJsonLength)
            {
                sb.Length = savedLen;
                hasField = savedHasField;
            }
        }

        private static void AppendJsonFloatField(
            StringBuilder sb,
            ref bool hasField,
            string key,
            float value,
            int decimals,
            string format)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return;

            double rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
            if (rounded == 0d)
                return;

            int savedLen = sb.Length;
            bool savedHasField = hasField;
            AppendJsonFieldPrefix(sb, ref hasField, key);
            sb.Append(rounded.ToString(format, CultureInfo.InvariantCulture));
            if (sb.Length + 1 > MaxMetaJsonLength)
            {
                sb.Length = savedLen;
                hasField = savedHasField;
            }
        }

        private static void AppendJsonStringField(StringBuilder sb, ref bool hasField, string key, string value)
        {
            if (string.IsNullOrEmpty(value))
                return;

            int savedLen = sb.Length;
            bool savedHasField = hasField;
            AppendJsonFieldPrefix(sb, ref hasField, key);
            AppendJsonEscapedString(sb, value);
            if (sb.Length + 1 > MaxMetaJsonLength)
            {
                sb.Length = savedLen;
                hasField = savedHasField;
            }
        }

        private static void AppendJsonEscapedString(StringBuilder sb, string value)
        {
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20)
                            sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(ch);
                        break;
                }
            }
            sb.Append('"');
        }

        /// <summary>
        /// Cria os 26 anuncios iniciais do Consorcio Aurea usando exclusivamente IDs reais do ItemCatalog.
        /// Espelha a semente inicial de Server/global_market.mjs para o modo local/offline.
        /// </summary>
        public static List<MarketListing> CreateDefaultStarterListings(long nowMs)
        {
            long baseNow = nowMs > 0 ? nowMs : 1700000000000L;
            var list = new List<MarketListing>(StarterSeeds.Length);

            for (int i = 0; i < StarterSeeds.Length; i++)
            {
                StarterSeedSpec spec = StarterSeeds[i];
                ItemDefinition def = ItemCatalog.Get(spec.ItemId);
                string itemName = def != null && !string.IsNullOrWhiteSpace(def.Name)
                    ? def.Name
                    : spec.FallbackName;
                MarketCategory category = def != null
                    ? ClassifyItem(def)
                    : (!string.IsNullOrEmpty(spec.FallbackEquipSlot) ? MarketCategory.Equipment : MarketCategory.Other);
                bool isEquipment = def != null && def.Category == ItemCategory.Equipment && def.EquipSlot != EquipmentSlot.None;
                string equipSlot = isEquipment ? def.EquipSlot.ToString() : spec.FallbackEquipSlot;
                int rarityTier = isEquipment ? (int)def.RarityTier : spec.FallbackRarityTier;
                int requiredLevel = isEquipment ? def.RequiredLevel : spec.FallbackRequiredLevel;
                long createdAt = baseNow - (StarterSeeds.Length - i) * 60L * 1000L;

                list.Add(new MarketListing
                {
                    Id = spec.SeedId,
                    SellerAccountId = NpcSellerId,
                    SellerName = NpcSellerName,
                    ItemId = def != null ? def.Id : spec.ItemId,
                    ItemName = itemName,
                    Category = ToServerCategory(category),
                    Quality = spec.Quality,
                    Quantity = spec.Quantity,
                    RemainingQty = spec.Quantity,
                    UnitPriceSob = spec.UnitPriceSob,
                    Status = "active",
                    ExpiresAtMs = baseNow + DefaultExpiryMs * 4L,
                    CreatedAtMs = createdAt,
                    UpdatedAtMs = createdAt,
                    EquipSlot = equipSlot,
                    RarityTier = rarityTier,
                    RequiredLevel = requiredLevel,
                    MetaJson = "{}"
                });
            }

            return list;
        }
    }
}
