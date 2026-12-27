using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Catálogo de localização nos 7 idiomas oficiais (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>,
    /// <see cref="GameLanguage.EN"/>, <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>,
    /// <see cref="GameLanguage.CH"/>, <see cref="GameLanguage.AR"/>) para ordenação e filtro por tipo no Inventário.
    /// Zero emojis/glifos proibidos (compatível com NoBrokenUnicodeIconsInUiTests).
    /// </summary>
    public static class InventorySortFilterLocalization
    {
        private static readonly InventoryItemTypeFilter[] OrderedFilters =
        {
            InventoryItemTypeFilter.All,
            InventoryItemTypeFilter.Equipment,
            InventoryItemTypeFilter.Potions,
            InventoryItemTypeFilter.Food,
            InventoryItemTypeFilter.Drinks,
            InventoryItemTypeFilter.Gems,
            InventoryItemTypeFilter.Ores,
            InventoryItemTypeFilter.Drops,
            InventoryItemTypeFilter.ShipParts,
            InventoryItemTypeFilter.Farming
        };

        /// <summary>Ordem canônica dos filtros exibidos no seletor da mochila.</summary>
        public static IReadOnlyList<InventoryItemTypeFilter> AllTypeFilters => OrderedFilters;

        /// <summary>Rótulo principal do botão de ordenação da grade no idioma ativo.</summary>
        public static string GetSortButtonLabel(InventorySortMode mode, GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    switch (mode)
                    {
                        case InventorySortMode.TierDescending:   return "▼ TIER: MAIOR → MENOR";
                        case InventorySortMode.TierAscending:    return "▲ TIER: MENOR → MAIOR";
                        case InventorySortMode.TypeThenTierDesc: return "▼ TIPO + TIER";
                        case InventorySortMode.TypeThenTierAsc:  return "▲ TIPO + TIER";
                        default:                                 return "ORDEM: MANUAL";
                    }
                case GameLanguage.EN:
                    switch (mode)
                    {
                        case InventorySortMode.TierDescending:   return "▼ TIER: HIGH → LOW";
                        case InventorySortMode.TierAscending:    return "▲ TIER: LOW → HIGH";
                        case InventorySortMode.TypeThenTierDesc: return "▼ TYPE + TIER";
                        case InventorySortMode.TypeThenTierAsc:  return "▲ TYPE + TIER";
                        default:                                 return "ORDER: MANUAL";
                    }
                case GameLanguage.FR:
                    switch (mode)
                    {
                        case InventorySortMode.TierDescending:   return "▼ TIER : HAUT → BAS";
                        case InventorySortMode.TierAscending:    return "▲ TIER : BAS → HAUT";
                        case InventorySortMode.TypeThenTierDesc: return "▼ TYPE + TIER";
                        case InventorySortMode.TypeThenTierAsc:  return "▲ TYPE + TIER";
                        default:                                 return "TRI : MANUEL";
                    }
                case GameLanguage.AL:
                    switch (mode)
                    {
                        case InventorySortMode.TierDescending:   return "▼ TIER: HOCH → TIEF";
                        case InventorySortMode.TierAscending:    return "▲ TIER: TIEF → HOCH";
                        case InventorySortMode.TypeThenTierDesc: return "▼ TYP + TIER";
                        case InventorySortMode.TypeThenTierAsc:  return "▲ TYP + TIER";
                        default:                                 return "SORT.: MANUELL";
                    }
                case GameLanguage.CH:
                    switch (mode)
                    {
                        case InventorySortMode.TierDescending:   return "▼ 等阶: 高 → 低";
                        case InventorySortMode.TierAscending:    return "▲ 等阶: 低 → 高";
                        case InventorySortMode.TypeThenTierDesc: return "▼ 类型 + 等阶";
                        case InventorySortMode.TypeThenTierAsc:  return "▲ 类型 + 等阶";
                        default:                                 return "排序: 手动";
                    }
                case GameLanguage.AR:
                    switch (mode)
                    {
                        case InventorySortMode.TierDescending:   return "▼ الفئة: الأعلى → الأدنى";
                        case InventorySortMode.TierAscending:    return "▲ الفئة: الأدنى → الأعلى";
                        case InventorySortMode.TypeThenTierDesc: return "▼ النوع + الفئة";
                        case InventorySortMode.TypeThenTierAsc:  return "▲ النوع + الفئة";
                        default:                                 return "الترتيب: يدوي";
                    }
                default:
                    return GetSortButtonLabel(mode, GameLanguage.BR);
            }
        }

        /// <summary>Tooltip do botão de ordenação no idioma ativo.</summary>
        public static string GetSortTooltip(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "Clique para alternar a ordenação da mochila: Manual → Tier (maior/menor) → Tipo + Tier (agrupa Equip., Poções, Comida, Bebidas, Gemas, Minérios, Drops, Nave e Cultivo).";
                case GameLanguage.EN:
                    return "Click to cycle bag sorting: Manual → Tier (high/low) → Type + Tier (groups Equip., Potions, Food, Drinks, Gems, Ores, Drops, Ship and Farming).";
                case GameLanguage.FR:
                    return "Cliquez pour changer le tri du sac : Manuel → Tier (haut/bas) → Type + Tier (regroupe Équip., Potions, Nourriture, Boissons, Gemmes, Minerais, Butin, Vaisseau et Culture).";
                case GameLanguage.AL:
                    return "Klicken zum Wechseln der Taschensortierung: Manuell → Tier (hoch/tief) → Typ + Tier (gruppiert Ausrüst., Tränke, Essen, Getränke, Edelsteine, Erze, Beute, Schiff und Anbau).";
                case GameLanguage.CH:
                    return "点击切换背包排序：手动 → 等阶（高/低）→ 类型+等阶（按装备、药水、食物、饮品、宝石、矿石、掉落、飞船与种植分组）。";
                case GameLanguage.AR:
                    return "انقر لتبديل ترتيب الحقيبة: يدوي → الفئة (الأعلى/الأدنى) → النوع + الفئة (يجمع العتاد والجرعات والطعام والمشروبات والأحجار والخامات والغنائم والسفينة والزراعة).";
                default:
                    return GetSortTooltip(GameLanguage.BR);
            }
        }

        /// <summary>Nome curto localizado de cada filtro de tipo de item.</summary>
        public static string GetTypeFilterLabel(InventoryItemTypeFilter filter, GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    switch (filter)
                    {
                        case InventoryItemTypeFilter.Equipment: return "EQUIP.";
                        case InventoryItemTypeFilter.Potions:   return "POÇÕES";
                        case InventoryItemTypeFilter.Food:      return "COMIDA";
                        case InventoryItemTypeFilter.Drinks:    return "BEBIDAS";
                        case InventoryItemTypeFilter.Gems:      return "GEMAS";
                        case InventoryItemTypeFilter.Ores:      return "MINÉRIOS";
                        case InventoryItemTypeFilter.Drops:     return "DROPS";
                        case InventoryItemTypeFilter.ShipParts: return "NAVE";
                        case InventoryItemTypeFilter.Farming:   return "CULTIVO";
                        default:                                return "TODOS";
                    }
                case GameLanguage.EN:
                    switch (filter)
                    {
                        case InventoryItemTypeFilter.Equipment: return "EQUIP.";
                        case InventoryItemTypeFilter.Potions:   return "POTIONS";
                        case InventoryItemTypeFilter.Food:      return "FOOD";
                        case InventoryItemTypeFilter.Drinks:    return "DRINKS";
                        case InventoryItemTypeFilter.Gems:      return "GEMS";
                        case InventoryItemTypeFilter.Ores:      return "ORES";
                        case InventoryItemTypeFilter.Drops:     return "DROPS";
                        case InventoryItemTypeFilter.ShipParts: return "SHIP";
                        case InventoryItemTypeFilter.Farming:   return "FARMING";
                        default:                                return "ALL";
                    }
                case GameLanguage.FR:
                    switch (filter)
                    {
                        case InventoryItemTypeFilter.Equipment: return "ÉQUIP.";
                        case InventoryItemTypeFilter.Potions:   return "POTIONS";
                        case InventoryItemTypeFilter.Food:      return "REPAS";
                        case InventoryItemTypeFilter.Drinks:    return "BOISSONS";
                        case InventoryItemTypeFilter.Gems:      return "GEMMES";
                        case InventoryItemTypeFilter.Ores:      return "MINERAIS";
                        case InventoryItemTypeFilter.Drops:     return "BUTIN";
                        case InventoryItemTypeFilter.ShipParts: return "VAISSEAU";
                        case InventoryItemTypeFilter.Farming:   return "CULTURE";
                        default:                                return "TOUS";
                    }
                case GameLanguage.AL:
                    switch (filter)
                    {
                        case InventoryItemTypeFilter.Equipment: return "AUSRÜST.";
                        case InventoryItemTypeFilter.Potions:   return "TRÄNKE";
                        case InventoryItemTypeFilter.Food:      return "ESSEN";
                        case InventoryItemTypeFilter.Drinks:    return "GETRÄNKE";
                        case InventoryItemTypeFilter.Gems:      return "EDELST.";
                        case InventoryItemTypeFilter.Ores:      return "ERZE";
                        case InventoryItemTypeFilter.Drops:     return "BEUTE";
                        case InventoryItemTypeFilter.ShipParts: return "SCHIFF";
                        case InventoryItemTypeFilter.Farming:   return "ANBAU";
                        default:                                return "ALLE";
                    }
                case GameLanguage.CH:
                    switch (filter)
                    {
                        case InventoryItemTypeFilter.Equipment: return "装备";
                        case InventoryItemTypeFilter.Potions:   return "药水";
                        case InventoryItemTypeFilter.Food:      return "食物";
                        case InventoryItemTypeFilter.Drinks:    return "饮品";
                        case InventoryItemTypeFilter.Gems:      return "宝石";
                        case InventoryItemTypeFilter.Ores:      return "矿石";
                        case InventoryItemTypeFilter.Drops:     return "掉落";
                        case InventoryItemTypeFilter.ShipParts: return "飞船";
                        case InventoryItemTypeFilter.Farming:   return "种植";
                        default:                                return "全部";
                    }
                case GameLanguage.AR:
                    switch (filter)
                    {
                        case InventoryItemTypeFilter.Equipment: return "العتاد";
                        case InventoryItemTypeFilter.Potions:   return "الجرعات";
                        case InventoryItemTypeFilter.Food:      return "الطعام";
                        case InventoryItemTypeFilter.Drinks:    return "المشروبات";
                        case InventoryItemTypeFilter.Gems:      return "الأحجار";
                        case InventoryItemTypeFilter.Ores:      return "الخامات";
                        case InventoryItemTypeFilter.Drops:     return "الغنائم";
                        case InventoryItemTypeFilter.ShipParts: return "السفينة";
                        case InventoryItemTypeFilter.Farming:   return "الزراعة";
                        default:                                return "الكل";
                    }
                default:
                    return GetTypeFilterLabel(filter, GameLanguage.BR);
            }
        }

        /// <summary>Rótulo do botão seletor de filtro de tipo exibido na barra superior da mochila.</summary>
        public static string GetTypeFilterButtonLabel(InventoryItemTypeFilter filter, GameLanguage lang)
        {
            string prefix;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: prefix = "TIPO: "; break;
                case GameLanguage.EN: prefix = "TYPE: "; break;
                case GameLanguage.FR: prefix = "TYPE : "; break;
                case GameLanguage.AL: prefix = "TYP: "; break;
                case GameLanguage.CH: prefix = "类型: "; break;
                case GameLanguage.AR: prefix = "النوع: "; break;
                default:              prefix = "TIPO: "; break;
            }
            return prefix + GetTypeFilterLabel(filter, lang);
        }

        /// <summary>Título do menu suspenso de filtro por tipo no idioma ativo.</summary>
        public static string GetTypeFilterDropdownTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "SEPARAR / FILTRAR POR TIPO";
                case GameLanguage.EN: return "SEPARATE / FILTER BY TYPE";
                case GameLanguage.FR: return "SÉPARER / FILTRER PAR TYPE";
                case GameLanguage.AL: return "NACH TYP TRENNEN / FILTERN";
                case GameLanguage.CH: return "按类型分类 / 筛选";
                case GameLanguage.AR: return "فصل / تصفية حسب النوع";
                default:              return "SEPARAR / FILTRAR POR TIPO";
            }
        }

        /// <summary>Tooltip do botão seletor de tipo no idioma ativo.</summary>
        public static string GetTypeFilterTooltip(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "Destacar e filtrar itens da mochila por categoria (Equipamento, Poções, Comida, Bebidas, Gemas, Minérios, Drops, Nave e Cultivo). Não move nem remove nenhum item.";
                case GameLanguage.EN:
                    return "Highlight and filter bag items by category (Equipment, Potions, Food, Drinks, Gems, Ores, Drops, Ship and Farming). Never moves or deletes any item.";
                case GameLanguage.FR:
                    return "Mettre en évidence et filtrer les objets par catégorie (Équipement, Potions, Repas, Boissons, Gemmes, Minerais, Butin, Vaisseau et Culture). Ne déplace ni ne supprime aucun objet.";
                case GameLanguage.AL:
                    return "Taschengegenstände nach Kategorie hervorheben und filtern (Ausrüstung, Tränke, Essen, Getränke, Edelsteine, Erze, Beute, Schiff und Anbau). Verschiebt oder löscht nichts.";
                case GameLanguage.CH:
                    return "按类型高亮并筛选背包物品（装备、药水、食物、饮品、宝石、矿石、掉落、飞船与种植），不会移动或删除任何物品。";
                case GameLanguage.AR:
                    return "تمييز وتصفية عناصر الحقيبة حسب الفئة (العتاد، الجرعات، الطعام، المشروبات، الأحجار، الخامات، الغنائم، السفينة والزراعة) دون نقل أو حذف أي عنصر.";
                default:
                    return GetTypeFilterTooltip(GameLanguage.BR);
            }
        }
    }
}
