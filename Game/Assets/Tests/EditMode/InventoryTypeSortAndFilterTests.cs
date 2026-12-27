using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida a separação/ordenação por tipo (Equip, Poções, Comida, Bebidas, Gemas, Minérios, Drops, Nave, Cultivo),
    /// o filtro visual por categoria e a localização nos 7 idiomas oficiais sem glifos quebrados.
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

        private static void AssertNoForbiddenGlyphs(string text, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(text), $"Texto vazio em {context}");
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Glifo proibido U+{cp:X4} encontrado em {context}: '{text}'");
            }
        }

        [Test]
        public void ClassifyItemType_SeparatesAllMajorCategoriesIncludingDrinksAndGems()
        {
            var equip = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Equipment);
            var potion = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Consumable);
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
            Assert.AreEqual(InventoryItemTypeFilter.Food, InventorySystem.ClassifyItemType(food));
            Assert.AreEqual(InventoryItemTypeFilter.Drinks, InventorySystem.ClassifyItemType(drink));
            Assert.AreEqual(InventoryItemTypeFilter.Gems, InventorySystem.ClassifyItemType(gem));
            Assert.AreEqual(InventoryItemTypeFilter.Ores, InventorySystem.ClassifyItemType(ore));
            Assert.AreEqual(InventoryItemTypeFilter.Drops, InventorySystem.ClassifyItemType(drop));
            Assert.AreEqual(InventoryItemTypeFilter.ShipParts, InventorySystem.ClassifyItemType(ship));
            Assert.AreEqual(InventoryItemTypeFilter.Farming, InventorySystem.ClassifyItemType(seed));
            Assert.AreEqual(InventoryItemTypeFilter.Farming, InventorySystem.ClassifyItemType(crop));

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
            var samples = new List<ItemDefinition>();
            void TryAddFirst(Func<ItemDefinition, bool> pred)
            {
                var found = ItemCatalog.All.FirstOrDefault(d => d != null && pred(d) && !samples.Any(s => s.Id == d.Id));
                if (found != null) samples.Add(found);
            }

            // Adiciona intencionalmente fora de ordem (cultivo -> drop -> comida -> equip -> bebida -> gema -> minério -> poção -> nave)
            TryAddFirst(d => d.Category == ItemCategory.Seed);
            TryAddFirst(d => d.Category == ItemCategory.MonsterDrop);
            TryAddFirst(d => d.Category == ItemCategory.Food && !d.IsDrink);
            TryAddFirst(d => d.Category == ItemCategory.Equipment && d.RarityTier == EquipmentRarityTier.Normal);
            TryAddFirst(d => d.Category == ItemCategory.Food && d.IsDrink);
            TryAddFirst(d => GemSocketRules.IsSocketableId(d.Id));
            TryAddFirst(d => d.Category == ItemCategory.Ore && !GemSocketRules.IsSocketableId(d.Id));
            TryAddFirst(d => d.Category == ItemCategory.Consumable);
            TryAddFirst(d => d.Category == ItemCategory.ShipPart);
            TryAddFirst(d => d.Category == ItemCategory.Equipment && d.RarityTier >= EquipmentRarityTier.Epic);
            TryAddFirst(d => d.Category == ItemCategory.Crop);

            Assert.GreaterOrEqual(samples.Count, 8);
            foreach (var s in samples)
                Assert.IsTrue(inv.AddItem(s.Id, s.MaxStack > 1 ? 3 : 1), $"Falha ao adicionar {s.Id}");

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

            // Verifica contagens de filtro por tipo
            Assert.AreEqual(ordered.Count, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.All));
            Assert.AreEqual(2, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Equipment));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Potions));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Food));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Drinks));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Gems));
            Assert.AreEqual(1, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Ores));
            Assert.AreEqual(2, inv.CountPlacementsMatchingType(InventoryItemTypeFilter.Farming));

            // Modo ascendente por tier dentro do tipo
            inv.SortByMode(InventorySortMode.TypeThenTierAsc);
            var orderedAsc = inv.GridPlacements.OrderBy(p => p.GridY).ThenBy(p => p.GridX).ToList();
            var equipsAsc = orderedAsc.Where(p => InventorySystem.ClassifyItemType(p.ItemId) == InventoryItemTypeFilter.Equipment).ToList();
            Assert.AreEqual(2, equipsAsc.Count);
            Assert.LessOrEqual(InventorySystem.SortTierOf(equipsAsc[0].ItemId), InventorySystem.SortTierOf(equipsAsc[1].ItemId));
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
    }
}
