using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Catalogo puro C# das lojas persistentes de Aurea-Nexo:
    /// Botica Cosmica (Alquimista Lyria), Grande Emporio (Mercador da Praca da Estrela)
    /// e Forja Aether (Artifice Solon).
    /// </summary>
    public static class AureaNexoShopCatalog
    {
        public const string ApothecaryShopId = "aurea_cosmic_apothecary";
        public const string ApothecaryDisplayName = "Alquimista Lyria — Botica Cósmica";

        public const string GrandEmporiumShopId = "aurea_grand_emporium";
        public const string GrandEmporiumDisplayName = "Mercador da Praça da Estrela — Grande Empório";

        public const string AetherForgeShopId = "aurea_aether_forge";
        public const string AetherForgeNpcId = "npc_aurea_artifice_solon";
        public const string AetherForgeDisplayName = "ARTÍFICE SOLON";

        public const int UnlimitedStock = -1;

        public const string NpcFirstConversationKeyPrefix = "aurea_nexo:";

        private struct StockSpec
        {
            public readonly string ItemId;
            public readonly int UnitPriceSob;

            public StockSpec(string itemId, int unitPriceSob = 0)
            {
                ItemId = itemId;
                UnitPriceSob = unitPriceSob;
            }
        }

        // 18 itens verificados em ItemCatalog.cs (ASCII IDs, zero Pets/Mochilas/Historicos/BossUnique).
        // Commodities tambem listadas na Bolsa Prismatica usam piso >= Max(BasePrice, ceil(maxSellSob / 0.80))
        // considerando o pico maximo da Bolsa (trendPct = +26%, sell = round(baseSob * 1.26 * 0.92))
        // para impedir arbitragem mesmo em Afinidade Lv.5 (-20% desconto):
        // - item_warp_fuel    (base 60,  Bolsa base 210, maxSell 243, minRaw 304) -> 305 SOB (Lv.5 = 244)
        // - ore_iron          (base 35,  Bolsa base 85,  maxSell 99,  minRaw 124) -> 125 SOB (Lv.5 = 100)
        // - ore_crystal       (base 95,  Bolsa base 180, maxSell 209, minRaw 262) -> 265 SOB (Lv.5 = 212)
        // - ore_meteor        (base 180, Bolsa base 260, maxSell 301, minRaw 377) -> 380 SOB (Lv.5 = 304)
        // - crop_crystalberry (base 220, Bolsa base 140, maxSell 162, minRaw 203) -> 220 SOB (Lv.5 = 176)
        private static readonly StockSpec[] GrandEmporiumSpecs =
        {
            // Equipamentos T1-T3 (armas, armadura, elmo, luvas, calcas, botas, anel e amuleto)
            new StockSpec("w1m_t2_sabre_foton"),
            new StockSpec("w1m_t3_katana_prisma"),
            new StockSpec("arm_t2_couraca_safira"),
            new StockSpec("elm_t2_md_vanguarda"),
            new StockSpec("luv_t2_manoplas_titanio"),
            new StockSpec("cal_t2_grevas_obsidiana"),
            new StockSpec("bot_t1_md_explorador"),
            new StockSpec("anl_t1_anel_quartzo"),
            new StockSpec("col_t3_amuleto_constelacao"),

            // Consumiveis, pocoes de uso diario e provisoes/bebidas do bazar (sem sobrepor os 9 itens da Botica)
            new StockSpec("pot_heal"),
            new StockSpec("pot_mana"),
            new StockSpec("food_travel_ration"),
            new StockSpec("drink_nebula_cider"),

            // Materiais e combustivel de dobra (precos blindados contra arbitragem na Bolsa Prismatica)
            new StockSpec("item_warp_fuel", 305),
            new StockSpec("ore_iron", 125),
            new StockSpec("ore_crystal", 265),
            new StockSpec("ore_meteor", 380),
            new StockSpec("crop_crystalberry", 220)
        };

        // 18 itens verificados em ItemCatalog.cs / GemSocketSystem.cs / SixTierEquipmentCatalog.cs
        // (ASCII IDs, zero Pets/Mochilas/Historicos/BossUnique, zero arbitragem vs 0.25f e Bolsa Prismatica em Lv.5 -20%):
        // - ore_iron       (base 35,  Bolsa maxSell 99,  minRaw 124) -> 125 SOB (Lv.5 = 100)
        // - ore_crystal    (base 95,  Bolsa maxSell 209, minRaw 262) -> 265 SOB (Lv.5 = 212)
        // - ore_meteor     (base 180, Bolsa maxSell 301, minRaw 377) -> 380 SOB (Lv.5 = 304)
        // - item_warp_fuel (base 60,  Bolsa maxSell 243, minRaw 304) -> 305 SOB (Lv.5 = 244)
        private static readonly StockSpec[] AetherForgeSpecs =
        {
            // Minerios, metais e materiais de forja/refinamento
            new StockSpec("ore_iron", 125),
            new StockSpec("ore_crystal", 265),
            new StockSpec("ore_meteor", 380),
            new StockSpec("res_metals"),
            new StockSpec("res_minerals"),
            new StockSpec("drop_magma"),
            new StockSpec("item_warp_fuel", 305),

            // Gemas brutas T1 de engaste e fusao na forja
            new StockSpec("gem_rubi_t1"),
            new StockSpec("gem_safira_t1"),
            new StockSpec("gem_esmeralda_t1"),
            new StockSpec("gem_diamante_t1"),

            // Equipamentos basicos T1-T2 da Forja Aether
            new StockSpec("w1m_t1_lamina_titanio"),
            new StockSpec("w2m_t1_marreta_forja_solar"),
            new StockSpec("esc_t1_broquel_titanio"),
            new StockSpec("esc_t2_escudo_safira"),
            new StockSpec("arm_t1_traje_orbital"),
            new StockSpec("elm_t1_visor_explorador"),
            new StockSpec("luv_t1_luvas_taticas")
        };

        public static NpcMerchantShop CreateApothecaryShop()
        {
            var shop = new NpcMerchantShop
            {
                NpcId = ApothecaryShopId,
                DisplayName = ApothecaryDisplayName,
                BuyMarkupMultiplier = 1.0f
            };
            SyncApothecaryStock(shop);
            return shop;
        }

        public static void SyncApothecaryStock(NpcMerchantShop shop)
        {
            if (shop == null) return;
            shop.NpcId = ApothecaryShopId;
            if (string.IsNullOrWhiteSpace(shop.DisplayName))
                shop.DisplayName = ApothecaryDisplayName;
            shop.BuyMarkupMultiplier = 1.0f;

            var offers = AureaNexoHubRules.BuildCosmicApothecaryCatalog();
            var specs = new List<StockSpec>(offers.Count);
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                if (offer == null || string.IsNullOrWhiteSpace(offer.ItemId)) continue;
                specs.Add(new StockSpec(offer.ItemId, offer.PriceSob));
            }

            SyncUnlimitedStockEntries(shop, specs);
        }

        public static NpcMerchantShop CreateGrandEmporiumShop()
        {
            var shop = new NpcMerchantShop
            {
                NpcId = GrandEmporiumShopId,
                DisplayName = GrandEmporiumDisplayName,
                BuyMarkupMultiplier = 1.0f
            };
            SyncGrandEmporiumStock(shop);
            return shop;
        }

        public static void SyncGrandEmporiumStock(NpcMerchantShop shop)
        {
            if (shop == null) return;
            shop.NpcId = GrandEmporiumShopId;
            if (string.IsNullOrWhiteSpace(shop.DisplayName))
                shop.DisplayName = GrandEmporiumDisplayName;
            shop.BuyMarkupMultiplier = 1.0f;

            var specs = new List<StockSpec>(GrandEmporiumSpecs.Length);
            for (int i = 0; i < GrandEmporiumSpecs.Length; i++)
                specs.Add(GrandEmporiumSpecs[i]);

            SyncUnlimitedStockEntries(shop, specs);
        }

        public static NpcMerchantShop CreateAetherForgeShop()
        {
            var shop = new NpcMerchantShop
            {
                NpcId = AetherForgeShopId,
                DisplayName = AetherForgeDisplayName,
                BuyMarkupMultiplier = 1.0f
            };
            SyncAetherForgeStock(shop);
            return shop;
        }

        public static void SyncAetherForgeStock(NpcMerchantShop shop)
        {
            if (shop == null) return;
            shop.NpcId = AetherForgeShopId;
            if (string.IsNullOrWhiteSpace(shop.DisplayName))
                shop.DisplayName = AetherForgeDisplayName;
            shop.BuyMarkupMultiplier = 1.0f;

            var specs = new List<StockSpec>(AetherForgeSpecs.Length);
            for (int i = 0; i < AetherForgeSpecs.Length; i++)
                specs.Add(AetherForgeSpecs[i]);

            SyncUnlimitedStockEntries(shop, specs);
        }

        public static NpcMerchantShop GetOrCreateShop(List<NpcMerchantShop> store, string npcId)
        {
            if (string.IsNullOrWhiteSpace(npcId)) return null;

            string trimmedId = npcId.Trim();
            NpcMerchantShop found = FindShop(store, trimmedId);

            if (string.Equals(trimmedId, ApothecaryShopId, StringComparison.OrdinalIgnoreCase))
            {
                if (found == null)
                {
                    found = CreateApothecaryShop();
                    if (store != null) store.Add(found);
                }
                else
                {
                    SyncApothecaryStock(found);
                }
                return found;
            }

            if (string.Equals(trimmedId, GrandEmporiumShopId, StringComparison.OrdinalIgnoreCase))
            {
                if (found == null)
                {
                    found = CreateGrandEmporiumShop();
                    if (store != null) store.Add(found);
                }
                else
                {
                    SyncGrandEmporiumStock(found);
                }
                return found;
            }

            if (string.Equals(trimmedId, AetherForgeShopId, StringComparison.OrdinalIgnoreCase))
            {
                if (found == null)
                {
                    found = CreateAetherForgeShop();
                    if (store != null) store.Add(found);
                }
                else
                {
                    SyncAetherForgeStock(found);
                }
                return found;
            }

            return found;
        }

        public static string GetNpcFirstConversationKey(string slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId)) return string.Empty;
            return NpcFirstConversationKeyPrefix + slotId.Trim().ToLowerInvariant();
        }

        public static bool IsQuickServiceStation(AureaNexoStationKind kind)
        {
            switch (kind)
            {
                case AureaNexoStationKind.CosmicApothecary:
                case AureaNexoStationKind.GrandEmporiumShop:
                case AureaNexoStationKind.PrismaticExchangeMarket:
                case AureaNexoStationKind.QuantumBankExchange:
                case AureaNexoStationKind.ImperialForgeWorkshop:
                case AureaNexoStationKind.ImperialTavernKitchen:
                case AureaNexoStationKind.ContractsBoard:
                case AureaNexoStationKind.ImperialDocksLaunchSpace:
                case AureaNexoStationKind.AstralLyceumCodex:
                case AureaNexoStationKind.ConclaveDiplomacy:
                case AureaNexoStationKind.ClanCitadelHall:
                    return true;
                default:
                    return false;
            }
        }

        private static NpcMerchantShop FindShop(List<NpcMerchantShop> store, string npcId)
        {
            if (store == null) return null;
            for (int i = 0; i < store.Count; i++)
            {
                var candidate = store[i];
                if (candidate != null && string.Equals(candidate.NpcId, npcId, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
            return null;
        }

        private static bool IsEligibleForAureaShop(ItemDefinition def)
        {
            if (def == null) return false;
            if (def.IsStoryBound) return false;
            if (def.EquipSlot == EquipmentSlot.Pet || def.EquipSlot == EquipmentSlot.Backpack) return false;
            if (!HistoricalItemRules.CanListInShop(def)) return false;
            if (!BossUniqueItemRules.CanAppearInShopForSale(def)) return false;
            return true;
        }

        private static void SyncUnlimitedStockEntries(NpcMerchantShop shop, List<StockSpec> specs)
        {
            if (shop.Stock == null) shop.Stock = new List<MerchantStockEntry>();
            if (shop.BuybackItems == null) shop.BuybackItems = new List<MerchantBuybackEntry>();

            var existingById = new Dictionary<string, MerchantStockEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < shop.Stock.Count; i++)
            {
                var existing = shop.Stock[i];
                if (existing == null || string.IsNullOrWhiteSpace(existing.ItemId)) continue;
                if (!existingById.ContainsKey(existing.ItemId))
                    existingById[existing.ItemId] = existing;
            }

            var synced = new List<MerchantStockEntry>(specs.Count);
            shop.Stock = synced;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (string.IsNullOrWhiteSpace(spec.ItemId)) continue;

                var def = ItemCatalog.Get(spec.ItemId);
                if (!IsEligibleForAureaShop(def)) continue;
                if (!seen.Add(def.Id)) continue;

                int basePrice = Math.Max(1, def.BasePrice);
                int unitPrice = Math.Max(1, spec.UnitPriceSob > 0 ? spec.UnitPriceSob : basePrice);

                if (existingById.TryGetValue(def.Id, out var entry))
                {
                    entry.ItemId = def.Id;
                    entry.DisplayName = def.Name;
                    entry.MaxStock = UnlimitedStock;
                    entry.RemainingStock = UnlimitedStock;
                    entry.NormalBasePrice = basePrice;
                    entry.MerchantUnitPrice = unitPrice;
                    synced.Add(entry);
                }
                else
                {
                    int beforeCount = synced.Count;
                    shop.AddStockEntry(def.Id, UnlimitedStock);
                    if (synced.Count > beforeCount)
                    {
                        var added = synced[synced.Count - 1];
                        added.ItemId = def.Id;
                        added.DisplayName = def.Name;
                        added.MaxStock = UnlimitedStock;
                        added.RemainingStock = UnlimitedStock;
                        added.NormalBasePrice = basePrice;
                        added.MerchantUnitPrice = unitPrice;
                    }
                }
            }
        }
    }
}
