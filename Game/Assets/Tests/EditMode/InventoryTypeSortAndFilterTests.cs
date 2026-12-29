using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida a separação/ordenação por tipo (Equip, Poções, Comida, Bebidas, Gemas, Minérios, Drops, Nave, Cultivo),
    /// o roteamento exclusivo de Fazenda em FarmStacks (0 kg / 0 espaços), migração e venda em lojas,
    /// e a localização nos 7 idiomas oficiais sem glifos quebrados nem Arabic Presentation Forms.
    /// </summary>
    public sealed class InventoryTypeSortAndFilterTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            return cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8;
        }

        private static bool IsArabicPresentationForm(int cp)
        {
            return (cp >= 0xFB50 && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF);
        }

        private static void AssertNoForbiddenGlyphs(string text, string context, bool checkArabicPresForms = true)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(text), $"Texto vazio em {context}");
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Glifo proibido U+{cp:X4} encontrado em {context}: '{text}'");
                if (checkArabicPresForms)
                {
                    Assert.IsFalse(IsArabicPresentationForm(cp),
                        $"Arabic Presentation Form U+{cp:X4} encontrado em {context}: '{text}'");
                }
            }
        }

        [Test]
        public void ClassifyItemType_SeparatesAllMajorCategoriesIncludingDrinksAndGems()
        {
            var equip = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Equipment);
            var potion = ItemCatalog.All.FirstOrDefault(d =>
                d != null &&
                d.Category == ItemCategory.Consumable &&
                !InventorySystem.IsFarmItem(d) &&
                !InventorySystem.IsShipFuelItem(d.Id));
            var food = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Food && !d.IsDrink);
            var drink = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Food && d.IsDrink);
            var gem = ItemCatalog.All.FirstOrDefault(d => d != null && GemSocketRules.IsSocketableId(d.Id));
            var ore = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Ore && !GemSocketRules.IsSocketableId(d.Id));
            var drop = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.MonsterDrop);
            var ship = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.ShipPart);
            var seed = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Seed);
            var crop = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Crop);

            Assert.IsNotNull(equip, "Catálogo precisa ter equipamento");
            Assert.IsNotNull(potion, "Catálogo precisa ter poção/consumível");
            Assert.IsNotNull(food, "Catálogo precisa ter alimento");
            Assert.IsNotNull(drink, "Catálogo precisa ter bebida");
            Assert.IsNotNull(gem, "Catálogo precisa ter gema de encaixe");
            Assert.IsNotNull(ore, "Catálogo precisa ter minério");
            Assert.IsNotNull(drop, "Catálogo precisa ter drop de monstro");
            Assert.IsNotNull(ship, "Catálogo precisa ter componente de nave");
            Assert.IsNotNull(seed, "Catálogo precisa ter semente");
            Assert.IsNotNull(crop, "Catálogo precisa ter colheita");

            Assert.AreEqual(InventoryItemTypeFilter.Equipment, InventorySystem.ClassifyItemType(equip));
            Assert.AreEqual(InventoryItemTypeFilter.Potions, InventorySystem.ClassifyItemType(potion));
            Assert.AreEqual(InventoryItemTypeFilter.Potions, InventorySystem.ClassifyItemType("pot_heal"));
            Assert.AreEqual(InventoryItemTypeFilter.Food, InventorySystem.ClassifyItemType(food));
            Assert.AreEqual(InventoryItemTypeFilter.Drinks, InventorySystem.ClassifyItemType(drink));
            Assert.AreEqual(InventoryItemTypeFilter.Gems, InventorySystem.ClassifyItemType(gem));
            Assert.AreEqual(InventoryItemTypeFilter.Ores, InventorySystem.ClassifyItemType(ore));
            Assert.AreEqual(InventoryItemTypeFilter.Drops, InventorySystem.ClassifyItemType(drop));
            Assert.AreEqual(InventoryItemTypeFilter.ShipParts, InventorySystem.ClassifyItemType(ship));
            Assert.AreEqual(InventoryItemTypeFilter.Farming, InventorySystem.ClassifyItemType(seed));
            Assert.AreEqual(InventoryItemTypeFilter.Farming, InventorySystem.ClassifyItemType(crop));

            // Insumos agrícolas/pecuários (item_fertilizer, item_animal_feed, item_medkit) devem ir para Farming e NUNCA Potions
            string[] farmSupplyIds = { "item_fertilizer", "item_animal_feed", "item_medkit" };
            for (int i = 0; i < farmSupplyIds.Length; i++)
            {
                string id = farmSupplyIds[i];
                var supplyDef = ItemCatalog.Get(id);
                Assert.IsNotNull(supplyDef, $"Definição ausente para '{id}'");
                Assert.IsTrue(InventorySystem.IsFarmSupplyConsumable(id), $"IsFarmSupplyConsumable('{id}') deve ser true");
                Assert.IsTrue(InventorySystem.IsFarmItem(supplyDef), $"IsFarmItem('{id}') deve ser true");
                Assert.AreEqual(InventoryItemTypeFilter.Farming, InventorySystem.ClassifyItemType(supplyDef),
                    $"'{id}' deve classificar como Farming, não Potions");
                Assert.AreNotEqual(InventoryItemTypeFilter.Potions, InventorySystem.ClassifyItemType(supplyDef));
                Assert.IsFalse(InventorySystem.MatchesTypeFilter(supplyDef, InventoryItemTypeFilter.Potions));
                Assert.IsTrue(InventorySystem.MatchesTypeFilter(supplyDef, InventoryItemTypeFilter.Farming));
                Assert.AreEqual(FarmInventoryCategoryFilter.Supplies, InventorySystem.ClassifyFarmCategory(supplyDef));
            }

            // Todas as sementes (seed_*), colheitas (crop_*) e produtos animais (prod_*) devem classificar como Farming
            var allFarmCatalogItems = ItemCatalog.All.Where(d =>
                d != null && (d.Category == ItemCategory.Seed || d.Category == ItemCategory.Crop || d.Category == ItemCategory.AnimalProduct)).ToList();
            Assert.GreaterOrEqual(allFarmCatalogItems.Count, 11);
            foreach (var fDef in allFarmCatalogItems)
            {
                Assert.IsTrue(InventorySystem.IsFarmItem(fDef), fDef.Id);
                Assert.AreEqual(InventoryItemTypeFilter.Farming, InventorySystem.ClassifyItemType(fDef), fDef.Id);
                Assert.AreNotEqual(InventoryItemTypeFilter.Potions, InventorySystem.ClassifyItemType(fDef), fDef.Id);
            }

            Assert.AreEqual(FarmInventoryCategoryFilter.Seeds, InventorySystem.ClassifyFarmCategory(ItemCatalog.Get("seed_turnip")));
            Assert.AreEqual(FarmInventoryCategoryFilter.Crops, InventorySystem.ClassifyFarmCategory(ItemCatalog.Get("crop_moonwheat")));
            Assert.AreEqual(FarmInventoryCategoryFilter.Livestock, InventorySystem.ClassifyFarmCategory(ItemCatalog.Get("prod_milk")));

            // item_warp_fuel é combustível de nave -> ShipParts (não Potions, não Farming)
            var warpFuel = ItemCatalog.Get("item_warp_fuel");
            Assert.IsNotNull(warpFuel, "Catálogo precisa ter item_warp_fuel");
            Assert.IsTrue(InventorySystem.IsShipFuelItem("item_warp_fuel"));
            Assert.IsFalse(InventorySystem.IsFarmItem(warpFuel));
            Assert.AreEqual(InventoryItemTypeFilter.ShipParts, InventorySystem.ClassifyItemType(warpFuel));
            Assert.AreNotEqual(InventoryItemTypeFilter.Potions, InventorySystem.ClassifyItemType(warpFuel));
            Assert.IsFalse(InventorySystem.MatchesTypeFilter(warpFuel, InventoryItemTypeFilter.Potions));
            Assert.IsTrue(InventorySystem.MatchesTypeFilter(warpFuel, InventoryItemTypeFilter.ShipParts));

            Assert.IsTrue(InventorySystem.MatchesTypeFilter(potion.Id, InventoryItemTypeFilter.All));
            Assert.IsTrue(InventorySystem.MatchesTypeFilter(potion.Id, InventoryItemTypeFilter.Potions));
            Assert.IsFalse(InventorySystem.MatchesTypeFilter(potion.Id, InventoryItemTypeFilter.Food));
            Assert.IsFalse(InventorySystem.MatchesTypeFilter(gem.Id, InventoryItemTypeFilter.Ores),
                "Gemas de encaixe devem ir para o grupo Gems e não Ores");
            Assert.IsFalse(InventorySystem.MatchesTypeFilter(drink.Id, InventoryItemTypeFilter.Food),
                "Bebidas devem ir para o grupo Drinks e não Food");
        }

        [Test]
        public void SortByTypeAndTier_GroupsContiguouslyByType_WithoutLosingOrOverlappingItems()
        {
            var inv = new InventorySystem();

            // 1) Itens agrícolas (seed_*, crop_*, item_fertilizer) roteiam automaticamente para FarmStacks:
            //    0 slots em GridPlacements, 0 entradas em Stacks e 0 kg em CurrentWeight.
            var seedDef = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Seed);
            var cropDef = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Crop);
            var fertDef = ItemCatalog.Get("item_fertilizer");
            Assert.IsNotNull(seedDef);
            Assert.IsNotNull(cropDef);
            Assert.IsNotNull(fertDef);

            Assert.IsTrue(inv.AddItem(seedDef.Id, 3));
            Assert.IsTrue(inv.AddItem(cropDef.Id, 3));
            Assert.IsTrue(inv.AddItem(fertDef.Id, 3));

            Assert.AreEqual(3, inv.FarmStacks.Count, "Semente, colheita e adubo devem ir para FarmStacks");
            Assert.AreEqual(0, inv.GridPlacements.Count, "Itens de Fazenda não ocupam slots da grade 10x8");
            Assert.AreEqual(0, inv.Stacks.Count, "Itens de Fazenda não entram em Stacks da mochila");
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f, "Itens de Fazenda adicionam 0 kg à mochila");
            Assert.AreEqual(3, inv.GetFarmCount(seedDef.Id));
            Assert.AreEqual(3, inv.GetCount(seedDef.Id));
            Assert.AreEqual(3, inv.GetFarmCount(cropDef.Id));
            Assert.AreEqual(3, inv.GetCount(cropDef.Id));
            Assert.AreEqual(3, inv.GetFarmCount(fertDef.Id));
            Assert.AreEqual(3, inv.GetCount(fertDef.Id));

            // 2) Adiciona itens da mochila fora de ordem (drop -> comida -> equip -> bebida -> gema -> minério -> poção -> nave -> equip épico)
            var samples = new List<ItemDefinition>();
            void TryAddFirst(Func<ItemDefinition, bool> pred)
            {
                var found = ItemCatalog.All.FirstOrDefault(d => d != null && pred(d) && !samples.Any(s => s.Id == d.Id));
                if (found != null) samples.Add(found);
            }

            TryAddFirst(d => d.Category == ItemCategory.MonsterDrop);
            TryAddFirst(d => d.Category == ItemCategory.Food && !d.IsDrink);
            TryAddFirst(d => d.Category == ItemCategory.Equipment && d.RarityTier == EquipmentRarityTier.Normal);
            TryAddFirst(d => d.Category == ItemCategory.Food && d.IsDrink);
            TryAddFirst(d => GemSocketRules.IsSocketableId(d.Id));
            TryAddFirst(d => d.Category == ItemCategory.Ore && !GemSocketRules.IsSocketableId(d.Id));
            TryAddFirst(d => d.Category == ItemCategory.Consumable && !InventorySystem.IsFarmItem(d) && !InventorySystem.IsShipFuelItem(d.Id));
            TryAddFirst(d => d.Category == ItemCategory.ShipPart);
            TryAddFirst(d => d.Category == ItemCategory.Equipment && d.RarityTier >= EquipmentRarityTier.Epic);

            Assert.AreEqual(9, samples.Count);
            double expectedNonFarmWeight = 0d;
            foreach (var s in samples)
            {
                int qty = s.MaxStack > 1 ? 3 : 1;
                Assert.IsTrue(inv.AddItem(s.Id, qty), $"Falha ao adicionar {s.Id}");
                expectedNonFarmWeight += Math.Max(0d, (double)s.Weight) * qty;
            }

            Assert.AreEqual((float)Math.Round(expectedNonFarmWeight, 2), inv.CurrentWeight, 0.001f,
                "Peso da mochila deve contar apenas os itens não-fazenda (0 kg adicionados pela Fazenda)");

            var qtyBefore = inv.Stacks.ToDictionary(s => s.ItemId, s => s.Quantity);
            var idsBefore = inv.GridPlacements.Select(p => p.ItemId).ToList();

            Assert.IsTrue(inv.SortByMode(InventorySortMode.TypeThenTierDesc));

            var ordered = inv.GridPlacements.OrderBy(p => p.GridY).ThenBy(p => p.GridX).ToList();
            CollectionAssert.AreEquivalent(idsBefore, ordered.Select(p => p.ItemId).ToList(), "Ordenação não pode perder/duplicar itens");
            foreach (var kv in qtyBefore)
                Assert.AreEqual(kv.Value, inv.GetCount(kv.Key), $"Quantidade alterada para {kv.Key}");

            // Sem sobreposição de células
            var cells = new HashSet<(int, int)>();
            foreach (var p in ordered)
                for (int dx = 0; dx < Math.Max(1, p.Width); dx++)
                    for (int dy = 0; dy < Math.Max(1, p.Height); dy++)
                        Assert.IsTrue(cells.Add((p.GridX + dx, p.GridY + dy)), $"Sobreposição em ({p.GridX + dx},{p.GridY + dy})");

            // Verifica blocos estritamente monotônicos por tipo (e tier desc dentro do mesmo tipo)
            for (int i = 1; i < ordered.Count; i++)
            {
                int prevRank = InventorySystem.SortTypeRankOf(ordered[i - 1].ItemId);
                int curRank = InventorySystem.SortTypeRankOf(ordered[i].ItemId);
                Assert.LessOrEqual(prevRank, curRank,
                    $"Item {ordered[i - 1].ItemId} (rank {prevRank}) veio antes de {ordered[i].ItemId} (rank {curRank})");
                if (prevRank == curRank)
                {
                    int prevTier = InventorySystem.SortTierOf(ordered[i - 1].ItemId);
                    int curTier = InventorySystem.SortTierOf(ordered[i].ItemId);
                    Assert.GreaterOrEqual(prevTier, curTier,
                        $"Dentro do mesmo tipo, tier deve ser maior→menor ({ordered[i - 1].ItemId} vs {ordered[i].ItemId})");
                }
            }

            // Verifica contagens de filtro por tipo na grade (0 Farming porque tudo de fazenda está em FarmStacks)
            Assert.AreEqual(ordered.Count, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.All));
            Assert.AreEqual(2, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Equipment));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Potions));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Food));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Drinks));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Gems));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Ores));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Drops));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.ShipParts));
            Assert.AreEqual(0, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Farming));

            // RemoveItem e GetFarmCount funcionam na Fazenda sem quebrar os blocos contíguos da mochila
            Assert.IsTrue(inv.RemoveItem(seedDef.Id, 2));
            Assert.IsTrue(inv.RemoveItem(fertDef.Id, 3));
            Assert.AreEqual(1, inv.GetFarmCount(seedDef.Id));
            Assert.AreEqual(1, inv.GetCount(seedDef.Id));
            Assert.AreEqual(3, inv.GetFarmCount(cropDef.Id));
            Assert.AreEqual(0, inv.GetFarmCount(fertDef.Id));
            Assert.AreEqual(0, inv.GetCount(fertDef.Id));

            // Modo ascendente por tier dentro do tipo
            inv.SortByMode(InventorySortMode.TypeThenTierAsc);
            var orderedAsc = inv.GridPlacements.OrderBy(p => p.GridY).ThenBy(p => p.GridX).ToList();
            var equipsAsc = orderedAsc.Where(p => InventorySystem.ClassifyItemType(p.ItemId) == InventoryItemTypeFilter.Equipment).ToList();
            Assert.AreEqual(2, equipsAsc.Count);
            Assert.LessOrEqual(InventorySystem.SortTierOf(equipsAsc[0].ItemId), InventorySystem.SortTierOf(equipsAsc[1].ItemId));
        }

        [Test]
        public void FarmItems_RouteToExclusiveFarmStorage_WithZeroBagWeight_AndMigrateCleanlyFromLegacyBags()
        {
            // 1) Starter + Loot/Recompensas com mochila totalmente bloqueada (MaxSlots = 0, MaxWeight = 0)
            var starterInv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            starterInv.SeedStarterItems();
            Assert.AreEqual(5, starterInv.GetFarmCount("seed_turnip"));
            Assert.AreEqual(5, starterInv.GetCount("seed_turnip"));
            Assert.AreEqual(0, starterInv.Stacks.Count);
            Assert.AreEqual(0, starterInv.GridPlacements.Count);
            Assert.AreEqual(0f, starterInv.CurrentWeight, 0.0001f);

            // Item não-fazenda respeita limites da mochila; itens agrícolas/pecuários passam direto para FarmStacks
            Assert.IsFalse(starterInv.TryAddItemWithReason("ore_iron", 1, out InventoryRejectReason oreReject));
            Assert.AreNotEqual(InventoryRejectReason.None, oreReject);

            string[] farmLootIds = { "seed_moonwheat", "item_fertilizer", "item_animal_feed", "item_medkit", "prod_milk" };
            for (int i = 0; i < farmLootIds.Length; i++)
            {
                Assert.IsTrue(starterInv.TryAddItemWithReason(farmLootIds[i], 2, out InventoryRejectReason farmReject),
                    $"Item de Fazenda '{farmLootIds[i]}' deve entrar mesmo com mochila cheia");
                Assert.AreEqual(InventoryRejectReason.None, farmReject);
            }
            Assert.AreEqual(0, starterInv.Stacks.Count);
            Assert.AreEqual(0, starterInv.GridPlacements.Count);
            Assert.AreEqual(0f, starterInv.CurrentWeight, 0.0001f);
            Assert.AreEqual(15, starterInv.TotalFarmItemQuantity);
            Assert.AreEqual(6, starterInv.DistinctFarmVarietyCount);

            // 2) Colheita via FarmingEngine + coleta pecuária via LivestockSystem + preservação de ItemQuality
            var farmGrid = new WorldGrid3D(42, PlanetBiome.Oceanic);
            var harvestInv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            Assert.IsTrue(harvestInv.AddItem("item_fertilizer", 1));
            Assert.IsTrue(harvestInv.AddItem("seed_moonwheat", 1));

            Assert.IsTrue(FarmingEngine.TillSoil(farmGrid, 0, 0, out _));
            Assert.IsTrue(FarmingEngine.FertilizePlot(farmGrid, 0, 0, harvestInv, out _));
            Assert.IsTrue(FarmingEngine.PlantSeed(farmGrid, 0, 0, "seed_moonwheat", harvestInv, out _));
            Assert.AreEqual(0, harvestInv.GetFarmCount("item_fertilizer"));
            Assert.AreEqual(0, harvestInv.GetFarmCount("seed_moonwheat"));

            var plotCell = farmGrid.GetTile(0, 0);
            plotCell.Crop.GrowthProgress = 1f;
            Assert.IsTrue(FarmingEngine.Harvest(
                farmGrid,
                0,
                0,
                harvestInv,
                greenhouseLevel: 3,
                rng: new Random(123),
                out string harvestedId,
                out int harvestedAmount,
                out ItemQuality harvestedQuality,
                out string harvestMsg), harvestMsg);

            Assert.AreEqual("crop_moonwheat", harvestedId);
            Assert.GreaterOrEqual(harvestedAmount, 2);
            Assert.AreEqual(harvestedAmount, harvestInv.GetFarmCount("crop_moonwheat", harvestedQuality));
            Assert.AreEqual(0, harvestInv.Stacks.Count);
            Assert.AreEqual(0, harvestInv.GridPlacements.Count);
            Assert.AreEqual(0f, harvestInv.CurrentWeight, 0.0001f);

            var barn = new LivestockSystem();
            var hen = new AnimalInstance
            {
                InstanceId = "hen_1",
                Name = "Cristalina",
                Species = AnimalSpecies.CrystalHen,
                IsSick = true,
                FedToday = false,
                HasProductReady = true,
                PendingProductItemId = "prod_egg",
                PendingProductQuality = ItemQuality.Cosmic
            };
            barn.Animals.Add(hen);
            Assert.IsTrue(harvestInv.AddItem("item_medkit", 1));
            Assert.IsTrue(harvestInv.AddItem("item_animal_feed", 1));
            Assert.IsTrue(barn.TreatSickAnimal("hen_1", harvestInv, out _));
            Assert.IsTrue(barn.FeedAnimal("hen_1", harvestInv, out _));
            Assert.IsTrue(barn.CollectProduct("hen_1", harvestInv, out _));
            Assert.AreEqual(1, harvestInv.GetFarmCount("prod_egg", ItemQuality.Cosmic));
            Assert.AreEqual(0, harvestInv.GetFarmCount("item_medkit"));
            Assert.AreEqual(0, harvestInv.GetFarmCount("item_animal_feed"));
            Assert.AreEqual(0, harvestInv.Stacks.Count);
            Assert.AreEqual(0f, harvestInv.CurrentWeight, 0.0001f);

            // Preservação de múltiplas qualidades + GetFilteredFarmStacks + RemoveFarmItem por qualidade
            var qualityInv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            Assert.IsTrue(qualityInv.AddItem("crop_crystalberry", 2, ItemQuality.Normal));
            Assert.IsTrue(qualityInv.AddItem("crop_crystalberry", 3, ItemQuality.Silver));
            Assert.IsTrue(qualityInv.AddItem("crop_crystalberry", 1, ItemQuality.Gold));
            Assert.IsTrue(qualityInv.AddItem("crop_crystalberry", 4, ItemQuality.Cosmic));
            Assert.IsTrue(qualityInv.AddItem("seed_turnip", 3));
            Assert.IsTrue(qualityInv.AddItem("prod_wool", 2, ItemQuality.Gold));
            Assert.IsTrue(qualityInv.AddItem("item_fertilizer", 2));

            Assert.AreEqual(10, qualityInv.GetFarmCount("crop_crystalberry"));
            Assert.AreEqual(2, qualityInv.GetFarmCount("crop_crystalberry", ItemQuality.Normal));
            Assert.AreEqual(3, qualityInv.GetFarmCount("crop_crystalberry", ItemQuality.Silver));
            Assert.AreEqual(1, qualityInv.GetFarmCount("crop_crystalberry", ItemQuality.Gold));
            Assert.AreEqual(4, qualityInv.GetFarmCount("crop_crystalberry", ItemQuality.Cosmic));

            var cropFiltered = qualityInv.GetFilteredFarmStacks(FarmInventoryCategoryFilter.Crops);
            Assert.AreEqual(4, cropFiltered.Count);
            Assert.IsTrue(cropFiltered.All(st => st.ItemId == "crop_crystalberry"));
            Assert.AreEqual(1, qualityInv.GetFilteredFarmStacks(FarmInventoryCategoryFilter.Seeds).Count);
            Assert.AreEqual(1, qualityInv.GetFilteredFarmStacks(FarmInventoryCategoryFilter.Livestock).Count);
            Assert.AreEqual(1, qualityInv.GetFilteredFarmStacks(FarmInventoryCategoryFilter.Supplies).Count);
            Assert.AreEqual(7, qualityInv.GetFilteredFarmStacks(FarmInventoryCategoryFilter.All).Count);

            Assert.IsTrue(qualityInv.RemoveFarmItem("crop_crystalberry", 2, ItemQuality.Silver));
            Assert.AreEqual(1, qualityInv.GetFarmCount("crop_crystalberry", ItemQuality.Silver));
            Assert.AreEqual(4, qualityInv.GetFarmCount("crop_crystalberry", ItemQuality.Cosmic));
            Assert.AreEqual(8, qualityInv.GetFarmCount("crop_crystalberry"));

            // 3) Migração de saves legados (Stacks + GridPlacements em lockstep 1:1 + OverflowMailbox)
            var potDef = ItemCatalog.Get("pot_heal");
            var swordDef = ItemCatalog.Get("eq_sword_iron");
            var warpDef = ItemCatalog.Get("item_warp_fuel");
            Assert.IsNotNull(potDef);
            Assert.IsNotNull(swordDef);
            Assert.IsNotNull(warpDef);

            var legacyInv = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            void InjectLegacyBagEntry(string pid, string id, ItemQuality q, int qty, int gx, int gy, int w, int h)
            {
                legacyInv.Stacks.Add(new ItemStack { ItemId = id, Quality = q, Quantity = qty });
                legacyInv.GridPlacements.Add(new InventoryGridPlacement
                {
                    PlacementId = pid,
                    ItemId = id,
                    Quality = q,
                    Quantity = qty,
                    GridX = gx,
                    GridY = gy,
                    Width = w,
                    Height = h
                });
            }

            InjectLegacyBagEntry("leg_seed", "seed_turnip", ItemQuality.Normal, 8, 0, 0, 1, 1);
            InjectLegacyBagEntry("leg_pot", "pot_heal", ItemQuality.Normal, 3, 1, 0, Math.Max(1, potDef.GridWidth), Math.Max(1, potDef.GridHeight));
            InjectLegacyBagEntry("leg_crop", "crop_moonwheat", ItemQuality.Gold, 5, 2, 0, 1, 1);
            InjectLegacyBagEntry("leg_sword", "eq_sword_iron", ItemQuality.Silver, 1, 3, 0, Math.Max(1, swordDef.GridWidth), Math.Max(1, swordDef.GridHeight));
            InjectLegacyBagEntry("leg_fert", "item_fertilizer", ItemQuality.Normal, 2, 5, 0, 1, 1);
            InjectLegacyBagEntry("leg_warp", "item_warp_fuel", ItemQuality.Normal, 2, 6, 0, Math.Max(1, warpDef.GridWidth), Math.Max(1, warpDef.GridHeight));
            InjectLegacyBagEntry("leg_milk", "prod_milk", ItemQuality.Cosmic, 4, 7, 0, 1, 1);

            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "item_animal_feed", Quality = ItemQuality.Normal, Quantity = 6 });
            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "item_medkit", Quality = ItemQuality.Normal, Quantity = 2 });
            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "ore_iron", Quality = ItemQuality.Normal, Quantity = 3 });

            int moved = legacyInv.MigrateFarmItemsFromBag();
            Assert.AreEqual(27, moved, "Esperado 8+5+2+4 na mochila + 6+2 no OverflowMailbox");

            Assert.AreEqual(3, legacyInv.Stacks.Count, "Apenas itens não-fazenda devem restar em Stacks");
            Assert.AreEqual(legacyInv.Stacks.Count, legacyInv.GridPlacements.Count, "Lockstep 1:1 deve permanecer intacto");
            for (int i = 0; i < legacyInv.Stacks.Count; i++)
            {
                var st = legacyInv.Stacks[i];
                var pl = legacyInv.GridPlacements[i];
                Assert.IsFalse(InventorySystem.IsFarmItem(st.ItemId), $"Item de fazenda '{st.ItemId}' restou em Stacks");
                Assert.IsFalse(InventorySystem.IsFarmItem(pl.ItemId), $"Item de fazenda '{pl.ItemId}' restou em GridPlacements");
                Assert.AreEqual(st.ItemId, pl.ItemId);
                Assert.AreEqual(st.Quality, pl.Quality);
                Assert.AreEqual(st.Quantity, pl.Quantity);
            }

            Assert.AreEqual(1, legacyInv.GridPlacements[0].GridX);
            Assert.AreEqual(3, legacyInv.GridPlacements[1].GridX);
            Assert.AreEqual(6, legacyInv.GridPlacements[2].GridX);

            Assert.AreEqual(1, legacyInv.OverflowMailbox.Count, "Apenas ore_iron não-fazenda deve restar no OverflowMailbox");
            Assert.AreEqual("ore_iron", legacyInv.OverflowMailbox[0].ItemId);
            Assert.AreEqual(3, legacyInv.OverflowMailbox[0].Quantity);

            Assert.AreEqual(8, legacyInv.GetFarmCount("seed_turnip", ItemQuality.Normal));
            Assert.AreEqual(5, legacyInv.GetFarmCount("crop_moonwheat", ItemQuality.Gold));
            Assert.AreEqual(2, legacyInv.GetFarmCount("item_fertilizer", ItemQuality.Normal));
            Assert.AreEqual(4, legacyInv.GetFarmCount("prod_milk", ItemQuality.Cosmic));
            Assert.AreEqual(6, legacyInv.GetFarmCount("item_animal_feed", ItemQuality.Normal));
            Assert.AreEqual(2, legacyInv.GetFarmCount("item_medkit", ItemQuality.Normal));

            float expectedLegacyBagWeight = (float)Math.Round(potDef.Weight * 3d + swordDef.Weight * 1d + warpDef.Weight * 2d, 2);
            Assert.AreEqual(expectedLegacyBagWeight, legacyInv.CurrentWeight, 0.001f);

            // Migração fora de lockstep também deve zerar itens de Fazenda em Stacks e GridPlacements
            var brokenLockstepInv = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            brokenLockstepInv.Stacks.Add(new ItemStack { ItemId = "crop_turnip", Quality = ItemQuality.Gold, Quantity = 3 });
            brokenLockstepInv.Stacks.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 2 });
            int movedBroken = brokenLockstepInv.MigrateFarmItemsFromBag();
            Assert.AreEqual(3, movedBroken);
            Assert.AreEqual(3, brokenLockstepInv.GetFarmCount("crop_turnip", ItemQuality.Gold));
            Assert.IsFalse(brokenLockstepInv.Stacks.Any(s => InventorySystem.IsFarmItem(s.ItemId)));
            Assert.IsFalse(brokenLockstepInv.GridPlacements.Any(p => InventorySystem.IsFarmItem(p.ItemId)));
            Assert.AreEqual(brokenLockstepInv.Stacks.Count, brokenLockstepInv.GridPlacements.Count);

            // 4) Venda em loja NPC via UniversalShopLogic & NpcMerchantShop a partir de FarmStacks
            var shopInv = new InventorySystem { Gold = 1000, MaxSlots = 48, MaxWeight = 175f };
            Assert.IsTrue(shopInv.AddItem("crop_moonwheat", 3, ItemQuality.Normal));
            Assert.IsTrue(shopInv.AddItem("crop_moonwheat", 2, ItemQuality.Gold));
            Assert.IsTrue(shopInv.AddItem("prod_milk", 2, ItemQuality.Silver));
            Assert.IsTrue(shopInv.AddItem("item_fertilizer", 4, ItemQuality.Normal));
            Assert.IsTrue(shopInv.AddItem("seed_turnip", 5, ItemQuality.Normal));
            Assert.IsTrue(shopInv.AddItem("drop_slime", 2, ItemQuality.Normal));
            Assert.IsTrue(shopInv.AddItem("item_warp_fuel", 1, ItemQuality.Normal));

            Assert.IsFalse(shopInv.Stacks.Any(s => InventorySystem.IsFarmItem(s.ItemId)), "Zero itens de Fazenda em Stacks");
            Assert.IsFalse(shopInv.GridPlacements.Any(p => InventorySystem.IsFarmItem(p.ItemId)), "Zero itens de Fazenda em GridPlacements");

            var shop = new NpcMerchantShop { NpcId = "npc_farm_shop_test", DisplayName = "Mercador" };
            var sellRows = UniversalShopLogic.BuildRows(shop, shopInv, ShopModeTab.Sell, ShopCategoryFilter.All, ShopSortMode.Name, string.Empty);
            Assert.AreEqual(5, sellRows.First(r => r.ItemId == "crop_moonwheat").AvailableQuantity);
            Assert.AreEqual(2, sellRows.First(r => r.ItemId == "prod_milk").AvailableQuantity);
            Assert.AreEqual(4, sellRows.First(r => r.ItemId == "item_fertilizer").AvailableQuantity);
            Assert.AreEqual(5, sellRows.First(r => r.ItemId == "seed_turnip").AvailableQuantity);

            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(ItemCatalog.Get("crop_moonwheat")));
            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(ItemCatalog.Get("prod_milk")));
            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(ItemCatalog.Get("item_fertilizer")));
            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(ItemCatalog.Get("item_animal_feed")));
            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(ItemCatalog.Get("item_medkit")));
            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(ItemCatalog.Get("item_warp_fuel")));
            Assert.AreEqual(2, UniversalShopLogic.CountQuickSellJunkItems(shopInv, out _), "Somente drop_slime conta como sucata");

            int unitSell = NpcMerchantShop.ComputeSellValue(ItemCatalog.Get("crop_moonwheat").BasePrice);
            Assert.IsTrue(shop.TrySellItem(shopInv, "crop_moonwheat", 3, out int goldReceived, out string sellMsg), sellMsg);
            Assert.AreEqual(unitSell * 3, goldReceived);
            Assert.AreEqual(1000 + goldReceived, shopInv.Gold);
            Assert.AreEqual(0, shopInv.GetFarmCount("crop_moonwheat", ItemQuality.Gold), "Remoção fim->início consome Gold primeiro");
            Assert.AreEqual(2, shopInv.GetFarmCount("crop_moonwheat", ItemQuality.Normal));
            Assert.AreEqual(2, shopInv.GetCount("crop_moonwheat"));
            Assert.AreEqual(2, shop.BuybackItems.First(b => b.ItemId == "crop_moonwheat" && b.Quality == ItemQuality.Gold).Quantity);
            Assert.AreEqual(1, shop.BuybackItems.First(b => b.ItemId == "crop_moonwheat" && b.Quality == ItemQuality.Normal).Quantity);

            Assert.IsTrue(UniversalShopLogic.TrySellAllJunk(shop, shopInv, out int junkSold, out _, out string junkMsg), junkMsg);
            Assert.AreEqual(2, junkSold);
            Assert.AreEqual(2, shopInv.GetFarmCount("crop_moonwheat"));
            Assert.AreEqual(2, shopInv.GetFarmCount("prod_milk"));
            Assert.AreEqual(4, shopInv.GetFarmCount("item_fertilizer"));
            Assert.AreEqual(5, shopInv.GetFarmCount("seed_turnip"));
            Assert.AreEqual(1, shopInv.GetCount("item_warp_fuel"));
            Assert.IsFalse(shopInv.Stacks.Any(s => InventorySystem.IsFarmItem(s.ItemId)));
            Assert.IsFalse(shopInv.GridPlacements.Any(p => InventorySystem.IsFarmItem(p.ItemId)));
        }

        [Test]
        public void InventorySortFilterLocalization_SupportsAll7Languages_WithZeroForbiddenGlyphs()
        {
            var sortModes = (InventorySortMode[])Enum.GetValues(typeof(InventorySortMode));
            var filters = InventorySortFilterLocalization.AllTypeFilters;

            Assert.AreEqual(10, filters.Count);

            foreach (var lang in AllLanguages)
            {
                AssertNoForbiddenGlyphs(InventorySortFilterLocalization.GetSortTooltip(lang), $"SortTooltip/{lang}");
                AssertNoForbiddenGlyphs(InventorySortFilterLocalization.GetTypeFilterTooltip(lang), $"FilterTooltip/{lang}");
                AssertNoForbiddenGlyphs(InventorySortFilterLocalization.GetTypeFilterDropdownTitle(lang), $"DropdownTitle/{lang}");

                var seenSortLabels = new HashSet<string>();
                foreach (var mode in sortModes)
                {
                    string lbl = InventorySortFilterLocalization.GetSortButtonLabel(mode, lang);
                    AssertNoForbiddenGlyphs(lbl, $"SortLabel/{lang}/{mode}");
                    Assert.IsTrue(seenSortLabels.Add(lbl), $"Rótulo duplicado em {lang} para modo {mode}: '{lbl}'");
                }

                var seenFilterLabels = new HashSet<string>();
                foreach (var f in filters)
                {
                    string lbl = InventorySortFilterLocalization.GetTypeFilterLabel(f, lang);
                    string btn = InventorySortFilterLocalization.GetTypeFilterButtonLabel(f, lang);
                    AssertNoForbiddenGlyphs(lbl, $"FilterLabel/{lang}/{f}");
                    AssertNoForbiddenGlyphs(btn, $"FilterBtn/{lang}/{f}");
                    Assert.IsTrue(seenFilterLabels.Add(lbl), $"Rótulo duplicado em {lang} para filtro {f}: '{lbl}'");
                }
            }

            // Checa tradução distinta real nos principais idiomas
            Assert.AreEqual("POÇÕES", InventorySortFilterLocalization.GetTypeFilterLabel(InventoryItemTypeFilter.Potions, GameLanguage.BR));
            Assert.AreEqual("POTIONS", InventorySortFilterLocalization.GetTypeFilterLabel(InventoryItemTypeFilter.Potions, GameLanguage.EN));
            Assert.AreEqual("COMIDA", InventorySortFilterLocalization.GetTypeFilterLabel(InventoryItemTypeFilter.Food, GameLanguage.BR));
            Assert.AreEqual("FOOD", InventorySortFilterLocalization.GetTypeFilterLabel(InventoryItemTypeFilter.Food, GameLanguage.EN));
            Assert.AreEqual("TRÄNKE", InventorySortFilterLocalization.GetTypeFilterLabel(InventoryItemTypeFilter.Potions, GameLanguage.AL));
            Assert.AreEqual("药水", InventorySortFilterLocalization.GetTypeFilterLabel(InventoryItemTypeFilter.Potions, GameLanguage.CH));
            Assert.AreEqual("الجرعات", InventorySortFilterLocalization.GetTypeFilterLabel(InventoryItemTypeFilter.Potions, GameLanguage.AR));
        }

        [Test]
        public void FarmInventoryLocalization_AndBagFilters_SupportAll7Languages_ZeroEmojis()
        {
            var allFilters = InventorySortFilterLocalization.AllTypeFilters;
            var bagFilters = InventorySortFilterLocalization.BagTypeFilters;
            Assert.AreEqual(10, allFilters.Count, "AllTypeFilters deve preservar os 10 filtros originais");
            Assert.AreEqual(9, bagFilters.Count, "BagTypeFilters deve omitir Farming e manter os 9 filtros da mochila");
            CollectionAssert.Contains(allFilters, InventoryItemTypeFilter.Farming);
            CollectionAssert.DoesNotContain(bagFilters, InventoryItemTypeFilter.Farming);
            Assert.AreEqual(9, new HashSet<InventoryItemTypeFilter>(bagFilters).Count);

            var farmCategories = FarmInventoryLocalization.AllFarmCategories;
            Assert.AreEqual(5, farmCategories.Count);
            Assert.AreEqual(7, Enum.GetValues(typeof(GameLanguage)).Length);

            var probeItems = new[]
            {
                ItemCatalog.Get("seed_turnip"),
                ItemCatalog.Get("crop_moonwheat"),
                ItemCatalog.Get("prod_milk"),
                ItemCatalog.Get("item_fertilizer"),
                ItemCatalog.Get("item_animal_feed"),
                ItemCatalog.Get("item_medkit"),
                ItemCatalog.Get("item_warp_fuel")
            };
            foreach (var pDef in probeItems)
                Assert.IsNotNull(pDef);

            var seasons = (Season[])Enum.GetValues(typeof(Season));
            var biomes = (PlanetBiome[])Enum.GetValues(typeof(PlanetBiome));
            var qualities = (ItemQuality[])Enum.GetValues(typeof(ItemQuality));

            foreach (var lang in AllLanguages)
            {
                var entries = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("GetBagCompartmentLabel", FarmInventoryLocalization.GetBagCompartmentLabel(lang)),
                    new KeyValuePair<string, string>("GetBagCompartmentSubtitle(1)", FarmInventoryLocalization.GetBagCompartmentSubtitle(lang, 1)),
                    new KeyValuePair<string, string>("GetBagCompartmentSubtitle(12)", FarmInventoryLocalization.GetBagCompartmentSubtitle(lang, 12)),
                    new KeyValuePair<string, string>("GetBagCompartmentWeightSubtitle(std)", FarmInventoryLocalization.GetBagCompartmentWeightSubtitle(lang, 14.5f, 175f, false)),
                    new KeyValuePair<string, string>("GetBagCompartmentWeightSubtitle(inf)", FarmInventoryLocalization.GetBagCompartmentWeightSubtitle(lang, 14.5f, 175f, true)),
                    new KeyValuePair<string, string>("GetBagCompartmentTooltip", FarmInventoryLocalization.GetBagCompartmentTooltip(lang)),
                    new KeyValuePair<string, string>("GetFarmCompartmentLabel", FarmInventoryLocalization.GetFarmCompartmentLabel(lang)),
                    new KeyValuePair<string, string>("GetFarmCompartmentSubtitle", FarmInventoryLocalization.GetFarmCompartmentSubtitle(lang, 24)),
                    new KeyValuePair<string, string>("GetFarmCompartmentTooltip", FarmInventoryLocalization.GetFarmCompartmentTooltip(lang)),
                    new KeyValuePair<string, string>("GetPetsCompartmentLabel", FarmInventoryLocalization.GetPetsCompartmentLabel(lang)),
                    new KeyValuePair<string, string>("GetPetsCompartmentSubtitle", FarmInventoryLocalization.GetPetsCompartmentSubtitle(lang, 8)),
                    new KeyValuePair<string, string>("GetPetsCompartmentTooltip", FarmInventoryLocalization.GetPetsCompartmentTooltip(lang)),
                    new KeyValuePair<string, string>("GetBagStatusChipLabel", FarmInventoryLocalization.GetBagStatusChipLabel(lang)),
                    new KeyValuePair<string, string>("GetExclusiveStorageBadge", FarmInventoryLocalization.GetExclusiveStorageBadge(lang)),
                    new KeyValuePair<string, string>("GetGreenhouseLevelPill", FarmInventoryLocalization.GetGreenhouseLevelPill(lang, 2)),
                    new KeyValuePair<string, string>("GetBarnLevelPill", FarmInventoryLocalization.GetBarnLevelPill(lang, 3)),
                    new KeyValuePair<string, string>("GetSiloLevelPill", FarmInventoryLocalization.GetSiloLevelPill(lang, 1)),
                    new KeyValuePair<string, string>("GetHeaderTitle", FarmInventoryLocalization.GetHeaderTitle(lang)),
                    new KeyValuePair<string, string>("GetHeaderSubtitle", FarmInventoryLocalization.GetHeaderSubtitle(lang)),
                    new KeyValuePair<string, string>("GetStockSummaryBadge", FarmInventoryLocalization.GetStockSummaryBadge(lang, 4, 15)),
                    new KeyValuePair<string, string>("GetAgriculturalSupplyLabel", FarmInventoryLocalization.GetAgriculturalSupplyLabel(lang)),
                    new KeyValuePair<string, string>("GetLivestockSupplyLabel", FarmInventoryLocalization.GetLivestockSupplyLabel(lang)),
                    new KeyValuePair<string, string>("GetShipFuelLabel", FarmInventoryLocalization.GetShipFuelLabel(lang)),
                    new KeyValuePair<string, string>("GetSeedCategoryLabel", FarmInventoryLocalization.GetSeedCategoryLabel(lang)),
                    new KeyValuePair<string, string>("GetCropCategoryLabel", FarmInventoryLocalization.GetCropCategoryLabel(lang)),
                    new KeyValuePair<string, string>("GetAnimalProductCategoryLabel", FarmInventoryLocalization.GetAnimalProductCategoryLabel(lang)),
                    new KeyValuePair<string, string>("GetIdealSeasonLabel", FarmInventoryLocalization.GetIdealSeasonLabel(lang)),
                    new KeyValuePair<string, string>("GetGrowthDurationLabel", FarmInventoryLocalization.GetGrowthDurationLabel(lang)),
                    new KeyValuePair<string, string>("FormatDaysCount(1)", FarmInventoryLocalization.FormatDaysCount(lang, 1)),
                    new KeyValuePair<string, string>("FormatDaysCount(3)", FarmInventoryLocalization.FormatDaysCount(lang, 3)),
                    new KeyValuePair<string, string>("GetContinuousRegrowthLabel", FarmInventoryLocalization.GetContinuousRegrowthLabel(lang)),
                    new KeyValuePair<string, string>("GetSingleHarvestLabel", FarmInventoryLocalization.GetSingleHarvestLabel(lang)),
                    new KeyValuePair<string, string>("GetPrimaryUseLabel", FarmInventoryLocalization.GetPrimaryUseLabel(lang)),
                    new KeyValuePair<string, string>("GetSellValueLabel", FarmInventoryLocalization.GetSellValueLabel(lang)),
                    new KeyValuePair<string, string>("GetCurrentStockLabel", FarmInventoryLocalization.GetCurrentStockLabel(lang)),
                    new KeyValuePair<string, string>("GetPreferredBiomeLabel", FarmInventoryLocalization.GetPreferredBiomeLabel(lang)),
                    new KeyValuePair<string, string>("GetYieldLabel", FarmInventoryLocalization.GetYieldLabel(lang)),
                    new KeyValuePair<string, string>("GetQualitySectionLabel", FarmInventoryLocalization.GetQualitySectionLabel(lang)),
                    new KeyValuePair<string, string>("GetBackpackWeightLabel", FarmInventoryLocalization.GetBackpackWeightLabel(lang)),
                    new KeyValuePair<string, string>("GetZeroBagWeightLabel", FarmInventoryLocalization.GetZeroBagWeightLabel(lang)),
                    new KeyValuePair<string, string>("GetUnitRefWeightLabel", FarmInventoryLocalization.GetUnitRefWeightLabel(lang)),
                    new KeyValuePair<string, string>("GetDiscardOneLabel", FarmInventoryLocalization.GetDiscardOneLabel(lang)),
                    new KeyValuePair<string, string>("GetDiscardStackLabel", FarmInventoryLocalization.GetDiscardStackLabel(lang)),
                    new KeyValuePair<string, string>("GetConfirmDiscardPrompt", FarmInventoryLocalization.GetConfirmDiscardPrompt(lang)),
                    new KeyValuePair<string, string>("GetConfirmButtonLabel", FarmInventoryLocalization.GetConfirmButtonLabel(lang)),
                    new KeyValuePair<string, string>("GetCancelButtonLabel", FarmInventoryLocalization.GetCancelButtonLabel(lang)),
                    new KeyValuePair<string, string>("GetDiscardSuccessToast", FarmInventoryLocalization.GetDiscardSuccessToast(lang, "Nabo Estelar", 3)),
                    new KeyValuePair<string, string>("GetEmptyStateTitle", FarmInventoryLocalization.GetEmptyStateTitle(lang)),
                    new KeyValuePair<string, string>("GetEmptyStateHint", FarmInventoryLocalization.GetEmptyStateHint(lang)),
                    new KeyValuePair<string, string>("GetNoSelectionTitle", FarmInventoryLocalization.GetNoSelectionTitle(lang)),
                    new KeyValuePair<string, string>("GetNoSelectionHint", FarmInventoryLocalization.GetNoSelectionHint(lang))
                };

                foreach (var bf in allFilters)
                    entries.Add(new KeyValuePair<string, string>($"GetBagCategoryShortLabel({bf})", FarmInventoryLocalization.GetBagCategoryShortLabel(bf, lang)));

                var seenFarmCatLabels = new HashSet<string>();
                foreach (var fc in farmCategories)
                {
                    string catLbl = FarmInventoryLocalization.GetFarmCategoryLabel(fc, lang);
                    string shortTag = FarmInventoryLocalization.GetFarmCategoryShortTag(fc, lang);
                    entries.Add(new KeyValuePair<string, string>($"GetFarmCategoryLabel({fc})", catLbl));
                    entries.Add(new KeyValuePair<string, string>($"GetFarmCategoryShortTag({fc})", shortTag));
                    Assert.IsTrue(seenFarmCatLabels.Add(catLbl), $"Rótulo duplicado em {lang} para categoria agrícola {fc}: '{catLbl}'");
                }

                foreach (var itemDef in probeItems)
                {
                    entries.Add(new KeyValuePair<string, string>($"GetItemCategoryLabel({itemDef.Id})", FarmInventoryLocalization.GetItemCategoryLabel(itemDef, lang)));
                    entries.Add(new KeyValuePair<string, string>($"GetPrimaryUseSummary({itemDef.Id})", FarmInventoryLocalization.GetPrimaryUseSummary(itemDef, lang)));
                    entries.Add(new KeyValuePair<string, string>($"GetSpecializedNonUsableHint({itemDef.Id})", FarmInventoryLocalization.GetSpecializedNonUsableHint(itemDef, lang)));
                }

                foreach (var season in seasons)
                    entries.Add(new KeyValuePair<string, string>($"GetSeasonLabel({season})", FarmInventoryLocalization.GetSeasonLabel(season, lang)));

                foreach (var biome in biomes)
                    entries.Add(new KeyValuePair<string, string>($"GetBiomeLabel({biome})", FarmInventoryLocalization.GetBiomeLabel(biome, lang)));

                foreach (var quality in qualities)
                    entries.Add(new KeyValuePair<string, string>($"GetQualityLabel({quality})", FarmInventoryLocalization.GetQualityLabel(quality, lang)));

                foreach (var kv in entries)
                    AssertNoForbiddenGlyphs(kv.Value, $"FarmInventoryLocalization.{kv.Key}/{lang}", checkArabicPresForms: true);

                StringAssert.Contains("0 kg", FarmInventoryLocalization.GetFarmCompartmentSubtitle(lang, 24));
            }

            Assert.AreEqual("INVENTÁRIO DA FAZENDA", FarmInventoryLocalization.GetHeaderTitle(GameLanguage.BR));
            Assert.AreEqual("FARM INVENTORY", FarmInventoryLocalization.GetHeaderTitle(GameLanguage.EN));
            Assert.AreEqual("INVENTAIRE DE LA FERME", FarmInventoryLocalization.GetHeaderTitle(GameLanguage.FR));
            Assert.AreEqual("FARMINVENTAR", FarmInventoryLocalization.GetHeaderTitle(GameLanguage.AL));
            Assert.AreEqual("农场仓库", FarmInventoryLocalization.GetHeaderTitle(GameLanguage.CH));
            Assert.AreEqual("مخزن المزرعة", FarmInventoryLocalization.GetHeaderTitle(GameLanguage.AR));
        }
    }
}
