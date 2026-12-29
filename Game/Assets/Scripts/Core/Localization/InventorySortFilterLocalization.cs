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

        private static readonly InventoryItemTypeFilter[] BagOrderedFilters =
        {
            InventoryItemTypeFilter.All,
            InventoryItemTypeFilter.Equipment,
            InventoryItemTypeFilter.Potions,
            InventoryItemTypeFilter.Food,
            InventoryItemTypeFilter.Drinks,
            InventoryItemTypeFilter.Gems,
            InventoryItemTypeFilter.Ores,
            InventoryItemTypeFilter.Drops,
            InventoryItemTypeFilter.ShipParts
        };

        /// <summary>Ordem canônica completa dos filtros de tipo (mantida para compatibilidade).</summary>
        public static IReadOnlyList<InventoryItemTypeFilter> AllTypeFilters => OrderedFilters;

        /// <summary>Ordem canônica dos 9 filtros da mochila de aventura (sem itens da Fazenda, que ficam na aba exclusiva).</summary>
        public static IReadOnlyList<InventoryItemTypeFilter> BagTypeFilters => BagOrderedFilters;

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

        /// <summary>Tooltip do botão de ordenação da mochila no idioma ativo.</summary>
        public static string GetSortTooltip(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "Clique para alternar a ordenação da mochila: Manual → Tier (maior/menor) → Tipo + Tier (agrupa Equip., Poções, Comida, Bebidas, Gemas, Minérios, Drops e Nave).";
                case GameLanguage.EN:
                    return "Click to cycle bag sorting: Manual → Tier (high/low) → Type + Tier (groups Equip., Potions, Food, Drinks, Gems, Ores, Drops and Ship).";
                case GameLanguage.FR:
                    return "Cliquez pour changer le tri du sac : Manuel → Tier (haut/bas) → Type + Tier (regroupe Équip., Potions, Nourriture, Boissons, Gemmes, Minerais, Butin et Vaisseau).";
                case GameLanguage.AL:
                    return "Klicken zum Wechseln der Taschensortierung: Manuell → Tier (hoch/tief) → Typ + Tier (gruppiert Ausrüst., Tränke, Essen, Getränke, Edelsteine, Erze, Beute und Schiff).";
                case GameLanguage.CH:
                    return "点击切换背包排序：手动 → 等阶（高/低）→ 类型+等阶（按装备、药水、食物、饮品、宝石、矿石、掉落与飞船分组）。";
                case GameLanguage.AR:
                    return "انقر لتبديل ترتيب الحقيبة: يدوي → الفئة (الأعلى/الأدنى) → النوع + الفئة (يجمع العتاد والجرعات والطعام والمشروبات والأحجار والخامات والغنائم والسفينة).";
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

        /// <summary>Tooltip do botão seletor de tipo da mochila no idioma ativo.</summary>
        public static string GetTypeFilterTooltip(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "Destacar e filtrar itens da mochila por categoria (Equipamento, Poções, Comida, Bebidas, Gemas, Minérios, Drops e Nave). Itens da Fazenda ficam na aba exclusiva. Não move nem remove nenhum item.";
                case GameLanguage.EN:
                    return "Highlight and filter bag items by category (Equipment, Potions, Food, Drinks, Gems, Ores, Drops and Ship). Farm items are kept in the exclusive Farm tab. Never moves or deletes any item.";
                case GameLanguage.FR:
                    return "Mettre en évidence et filtrer les objets du sac par catégorie (Équipement, Potions, Repas, Boissons, Gemmes, Minerais, Butin et Vaisseau). Les objets agricoles ont leur onglet exclusif. Ne déplace ni ne supprime aucun objet.";
                case GameLanguage.AL:
                    return "Taschengegenstände nach Kategorie hervorheben und filtern (Ausrüstung, Tränke, Essen, Getränke, Edelsteine, Erze, Beute und Schiff). Farminhalte befinden sich im eigenen Reiter. Verschiebt oder löscht nichts.";
                case GameLanguage.CH:
                    return "按类型高亮并筛选背包物品（装备、药水、食物、饮品、宝石、矿石、掉落与飞船）。农场物品位于专属农场标签页。不会移动或删除任何物品。";
                case GameLanguage.AR:
                    return "تمييز وتصفية عناصر الحقيبة حسب الفئة (العتاد، الجرعات، الطعام، المشروبات، الأحجار، الخامات، الغنائم والسفينة). عناصر المزرعة محفوظة في تبويب المزرعة المخصص، دون نقل أو حذف أي عنصر.";
                default:
                    return GetTypeFilterTooltip(GameLanguage.BR);
            }
        }

        /// <summary>Rótulo do botão que ativa ou desativa o modo de seleção múltipla (checkbox) no Inventário.</summary>
        public static string GetMultiSelectToggleLabel(bool active, GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return active ? "Sair Seleção" : "Selecionar";
                case GameLanguage.EN: return active ? "Done" : "Select";
                case GameLanguage.FR: return active ? "Terminer" : "Sélection";
                case GameLanguage.AL: return active ? "Fertig" : "Auswahl";
                case GameLanguage.CH: return active ? "完成" : "多选";
                case GameLanguage.AR: return active ? "تم" : "تحديد";
                default:              return GetMultiSelectToggleLabel(active, GameLanguage.BR);
            }
        }

        /// <summary>Tooltip do botão de modo de seleção múltipla (checkbox) no idioma ativo.</summary>
        public static string GetMultiSelectTooltip(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "Ativar modo de seleção múltipla (checkbox) para excluir vários itens ou usar várias poções/consumíveis de uma vez. Itens protegidos/de história nunca são excluídos. (Ctrl+Clique também marca.)";
                case GameLanguage.EN:
                    return "Toggle multi-select checkbox mode to delete multiple items or use multiple potions/consumables at once. Protected/story items are never deleted. (Ctrl+Click also toggles.)";
                case GameLanguage.FR:
                    return "Activer le mode de sélection multiple (cases à cocher) pour supprimer plusieurs objets ou utiliser plusieurs potions/consommables à la fois. Les objets protégés ou d'histoire ne sont jamais supprimés. (Ctrl+Clic bascule aussi.)";
                case GameLanguage.AL:
                    return "Mehrfachauswahl (Kontrollkästchen) umschalten, um mehrere Gegenstände zu löschen oder mehrere Tränke/Verbrauchsgüter auf einmal zu nutzen. Geschützte/Story-Gegenstände werden nie gelöscht. (Strg+Klick schaltet ebenfalls um.)";
                case GameLanguage.CH:
                    return "切换多选复选框模式，一次删除多个物品或使用多瓶药水/消耗品。受保护或剧情物品不会被删除。（Ctrl+点击也可切换选中。）";
                case GameLanguage.AR:
                    return "تبديل وضع التحديد المتعدد (مربعات الاختيار) لحذف عدة عناصر أو استخدام عدة جرعات/مستهلكات دفعة واحدة. العناصر المحمية أو القصصية لا تحذف أبدا. (Ctrl+نقر يبدل التحديد أيضا.)";
                default:
                    return GetMultiSelectTooltip(GameLanguage.BR);
            }
        }

        /// <summary>Rótulo do botão que marca todos os itens visíveis no filtro atual.</summary>
        public static string GetSelectAllVisibleLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Marcar Todos";
                case GameLanguage.EN: return "Select All";
                case GameLanguage.FR: return "Tout cocher";
                case GameLanguage.AL: return "Alle wählen";
                case GameLanguage.CH: return "全选";
                case GameLanguage.AR: return "تحديد الكل";
                default:              return GetSelectAllVisibleLabel(GameLanguage.BR);
            }
        }

        /// <summary>Rótulo do botão que limpa a seleção em lote atual.</summary>
        public static string GetClearSelectionLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "Limpar";
                case GameLanguage.EN: return "Clear";
                case GameLanguage.FR: return "Vider";
                case GameLanguage.AL: return "Leeren";
                case GameLanguage.CH: return "清空";
                case GameLanguage.AR: return "مسح";
                default:              return GetClearSelectionLabel(GameLanguage.BR);
            }
        }

        /// <summary>Contador de itens selecionados na barra de ações em lote, com aviso compacto de protegidos.</summary>
        public static string GetBatchSelectedCountText(int count, int protectedCount, GameLanguage lang)
        {
            int safeCount = count < 0 ? 0 : count;
            int safeProtected = protectedCount < 0 ? 0 : protectedCount;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return safeProtected > 0
                        ? $"{safeCount} selecionado(s) · {safeProtected} proteg."
                        : $"{safeCount} selecionado(s)";
                case GameLanguage.EN:
                    return safeProtected > 0
                        ? $"{safeCount} selected · {safeProtected} prot."
                        : $"{safeCount} selected";
                case GameLanguage.FR:
                    return safeProtected > 0
                        ? $"{safeCount} sélectionné(s) · {safeProtected} prot."
                        : $"{safeCount} sélectionné(s)";
                case GameLanguage.AL:
                    return safeProtected > 0
                        ? $"{safeCount} gewählt · {safeProtected} gesch."
                        : $"{safeCount} gewählt";
                case GameLanguage.CH:
                    return safeProtected > 0
                        ? $"已选 {safeCount} 项 · {safeProtected} 受保护"
                        : $"已选 {safeCount} 项";
                case GameLanguage.AR:
                    return safeProtected > 0
                        ? $"تم تحديد {safeCount} · {safeProtected} محمي"
                        : $"تم تحديد {safeCount}";
                default:
                    return GetBatchSelectedCountText(count, protectedCount, GameLanguage.BR);
            }
        }

        /// <summary>Rótulo do botão de usar consumíveis selecionados em lote.</summary>
        public static string GetBatchUseLabel(int count, GameLanguage lang)
        {
            int safeCount = count < 0 ? 0 : count;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"Usar ({safeCount})";
                case GameLanguage.EN: return $"Use ({safeCount})";
                case GameLanguage.FR: return $"Utiliser ({safeCount})";
                case GameLanguage.AL: return $"Nutzen ({safeCount})";
                case GameLanguage.CH: return $"使用 ({safeCount})";
                case GameLanguage.AR: return $"استخدام ({safeCount})";
                default:              return GetBatchUseLabel(count, GameLanguage.BR);
            }
        }

        /// <summary>Rótulo do botão de excluir pilhas selecionadas em lote.</summary>
        public static string GetBatchDeleteLabel(int count, GameLanguage lang)
        {
            int safeCount = count < 0 ? 0 : count;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"Excluir ({safeCount})";
                case GameLanguage.EN: return $"Delete ({safeCount})";
                case GameLanguage.FR: return $"Supprimer ({safeCount})";
                case GameLanguage.AL: return $"Löschen ({safeCount})";
                case GameLanguage.CH: return $"删除 ({safeCount})";
                case GameLanguage.AR: return $"حذف ({safeCount})";
                default:              return GetBatchDeleteLabel(count, GameLanguage.BR);
            }
        }

        /// <summary>Rótulo armado de confirmação para exclusão em lote.</summary>
        public static string GetBatchDeleteConfirmLabel(int count, GameLanguage lang)
        {
            int safeCount = count < 0 ? 0 : count;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return $"Confirmar? ({safeCount})";
                case GameLanguage.EN: return $"Confirm? ({safeCount})";
                case GameLanguage.FR: return $"Confirmer ? ({safeCount})";
                case GameLanguage.AL: return $"Bestätigen? ({safeCount})";
                case GameLanguage.CH: return $"确认删除？({safeCount})";
                case GameLanguage.AR: return $"تأكيد الحذف؟ ({safeCount})";
                default:              return GetBatchDeleteConfirmLabel(count, GameLanguage.BR);
            }
        }

        /// <summary>Mensagem de toast resumindo o resultado do uso em lote de consumíveis/poções.</summary>
        public static string GetBatchUseResultToast(int used, int skipped, GameLanguage lang)
        {
            int safeUsed = used < 0 ? 0 : used;
            int safeSkipped = skipped < 0 ? 0 : skipped;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    if (safeUsed == 0 && safeSkipped == 0) return "Nenhum consumível utilizável selecionado.";
                    if (safeUsed == 0) return $"Nenhum item usado ({safeSkipped} ignorado(s) ou em recarga).";
                    return safeSkipped > 0
                        ? $"{safeUsed} consumível(is) usado(s) · {safeSkipped} ignorado(s)."
                        : $"{safeUsed} consumível(is) usado(s).";
                case GameLanguage.EN:
                    if (safeUsed == 0 && safeSkipped == 0) return "No usable consumables selected.";
                    if (safeUsed == 0) return $"No items used ({safeSkipped} skipped or already active).";
                    return safeSkipped > 0
                        ? $"Used {safeUsed} consumable(s) · {safeSkipped} skipped."
                        : $"Used {safeUsed} consumable(s).";
                case GameLanguage.FR:
                    if (safeUsed == 0 && safeSkipped == 0) return "Aucun consommable utilisable sélectionné.";
                    if (safeUsed == 0) return $"Aucun objet utilisé ({safeSkipped} ignoré(s) ou actif(s)).";
                    return safeSkipped > 0
                        ? $"{safeUsed} consommable(s) utilisé(s) · {safeSkipped} ignoré(s)."
                        : $"{safeUsed} consommable(s) utilisé(s).";
                case GameLanguage.AL:
                    if (safeUsed == 0 && safeSkipped == 0) return "Keine nutzbaren Verbrauchsgüter gewählt.";
                    if (safeUsed == 0) return $"Kein Gegenstand genutzt ({safeSkipped} übersprungen oder aktiv).";
                    return safeSkipped > 0
                        ? $"{safeUsed} Verbrauchsgut/-güter genutzt · {safeSkipped} übersprungen."
                        : $"{safeUsed} Verbrauchsgut/-güter genutzt.";
                case GameLanguage.CH:
                    if (safeUsed == 0 && safeSkipped == 0) return "未选中可用的消耗品。";
                    if (safeUsed == 0) return $"未使用任何物品（{safeSkipped} 项已跳过或正在生效）。";
                    return safeSkipped > 0
                        ? $"已使用 {safeUsed} 个消耗品 · 跳过 {safeSkipped} 个。"
                        : $"已使用 {safeUsed} 个消耗品。";
                case GameLanguage.AR:
                    if (safeUsed == 0 && safeSkipped == 0) return "لم يتم تحديد مستهلكات قابلة للاستخدام.";
                    if (safeUsed == 0) return $"لم يتم استخدام أي عنصر ({safeSkipped} متجاوز أو نشط).";
                    return safeSkipped > 0
                        ? $"تم استخدام {safeUsed} مستهلك · تم تجاوز {safeSkipped}."
                        : $"تم استخدام {safeUsed} مستهلك.";
                default:
                    return GetBatchUseResultToast(used, skipped, GameLanguage.BR);
            }
        }

        /// <summary>Mensagem de toast resumindo o resultado da exclusão em lote de itens.</summary>
        public static string GetBatchDeleteResultToast(int removedStacks, int removedUnits, int skippedProtected, GameLanguage lang)
        {
            int safeStacks = removedStacks < 0 ? 0 : removedStacks;
            int safeUnits = removedUnits < 0 ? 0 : removedUnits;
            int safeProtected = skippedProtected < 0 ? 0 : skippedProtected;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    if (safeStacks == 0 && safeProtected > 0) return $"Nenhum item excluído · {safeProtected} protegido(s) mantido(s).";
                    if (safeStacks == 0) return "Nenhum item excluído.";
                    return safeProtected > 0
                        ? $"{safeStacks} pilha(s) excluída(s) ({safeUnits} un.) · {safeProtected} proteg. mantido(s)."
                        : $"{safeStacks} pilha(s) excluída(s) ({safeUnits} un.).";
                case GameLanguage.EN:
                    if (safeStacks == 0 && safeProtected > 0) return $"No items deleted · {safeProtected} protected kept.";
                    if (safeStacks == 0) return "No items deleted.";
                    return safeProtected > 0
                        ? $"Deleted {safeStacks} stack(s) ({safeUnits} unit(s)) · {safeProtected} prot. kept."
                        : $"Deleted {safeStacks} stack(s) ({safeUnits} unit(s)).";
                case GameLanguage.FR:
                    if (safeStacks == 0 && safeProtected > 0) return $"Aucun objet supprimé · {safeProtected} protégé(s) conservé(s).";
                    if (safeStacks == 0) return "Aucun objet supprimé.";
                    return safeProtected > 0
                        ? $"{safeStacks} pile(s) supprimée(s) ({safeUnits} u.) · {safeProtected} prot. conservé(s)."
                        : $"{safeStacks} pile(s) supprimée(s) ({safeUnits} u.).";
                case GameLanguage.AL:
                    if (safeStacks == 0 && safeProtected > 0) return $"Nichts gelöscht · {safeProtected} geschützt behalten.";
                    if (safeStacks == 0) return "Keine Gegenstände gelöscht.";
                    return safeProtected > 0
                        ? $"{safeStacks} Stapel gelöscht ({safeUnits} Stk.) · {safeProtected} gesch. behalten."
                        : $"{safeStacks} Stapel gelöscht ({safeUnits} Stk.).";
                case GameLanguage.CH:
                    if (safeStacks == 0 && safeProtected > 0) return $"未删除任何物品 · 保留 {safeProtected} 项受保护物品。";
                    if (safeStacks == 0) return "未删除任何物品。";
                    return safeProtected > 0
                        ? $"已删除 {safeStacks} 组（{safeUnits} 个）· 保留 {safeProtected} 项受保护。"
                        : $"已删除 {safeStacks} 组（{safeUnits} 个）。";
                case GameLanguage.AR:
                    if (safeStacks == 0 && safeProtected > 0) return $"لم يتم حذف أي عنصر · تم حفظ {safeProtected} محمي.";
                    if (safeStacks == 0) return "لم يتم حذف أي عنصر.";
                    return safeProtected > 0
                        ? $"تم حذف {safeStacks} حزمة ({safeUnits} وحدة) · تم حفظ {safeProtected} محمي."
                        : $"تم حذف {safeStacks} حزمة ({safeUnits} وحدة).";
                default:
                    return GetBatchDeleteResultToast(removedStacks, removedUnits, skippedProtected, GameLanguage.BR);
            }
        }
    }
}
