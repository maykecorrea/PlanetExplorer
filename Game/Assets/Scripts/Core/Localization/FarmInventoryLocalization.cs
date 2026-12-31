using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Localization
{
    /// <summary>
    /// Catálogo completo de localização nos 7 idiomas oficiais (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>,
    /// <see cref="GameLanguage.EN"/>, <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>,
    /// <see cref="GameLanguage.CH"/>, <see cref="GameLanguage.AR"/>) para os compartimentos de Inventário
    /// (Mochila, Fazenda exclusiva de 0 kg, atalho Pets), filtros rápidos, inspetor agronômico e descarte seguro.
    /// 100% C# puro em <c>PlanetDiscover.Core.Localization</c> (sem dependências externas, zero emojis/glifos proibidos,
    /// zero Arabic Presentation Forms).
    /// </summary>
    public static class FarmInventoryLocalization
    {
        private static readonly FarmInventoryCategoryFilter[] OrderedFarmCategories =
        {
            FarmInventoryCategoryFilter.All,
            FarmInventoryCategoryFilter.Seeds,
            FarmInventoryCategoryFilter.Crops,
            FarmInventoryCategoryFilter.Livestock,
            FarmInventoryCategoryFilter.Supplies
        };

        /// <summary>Ordem canônica das 5 sub-abas de categoria do Inventário da Fazenda.</summary>
        public static IReadOnlyList<FarmInventoryCategoryFilter> AllFarmCategories => OrderedFarmCategories;

        private static string Pick(
            GameLanguage lang,
            string br,
            string pt,
            string en,
            string fr,
            string al,
            string ch,
            string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default:              return br;
            }
        }

        // =====================================================================
        // 1. Faixa de Compartimentos do Inventário (Mochila / Fazenda / Pets)
        // =====================================================================

        /// <summary>Rótulo da aba do compartimento Mochila.</summary>
        public static string GetBagCompartmentLabel(GameLanguage lang) => Pick(lang,
            "MOCHILA",
            "MOCHILA",
            "BACKPACK",
            "SAC À DOS",
            "RUCKSACK",
            "背包",
            "الحقيبة");

        /// <summary>Subtítulo compacto de contagem de itens do compartimento Mochila.</summary>
        public static string GetBagCompartmentSubtitle(GameLanguage lang, int itemCount)
        {
            int safe = itemCount < 0 ? 0 : itemCount;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return safe == 1 ? "1 item" : $"{safe} itens";
                case GameLanguage.EN: return safe == 1 ? "1 item" : $"{safe} items";
                case GameLanguage.FR: return safe == 1 ? "1 objet" : $"{safe} objets";
                case GameLanguage.AL: return $"{safe} Stk.";
                case GameLanguage.CH: return $"{safe} 件";
                case GameLanguage.AR: return $"{safe} عنصر";
                default:              return safe == 1 ? "1 item" : $"{safe} itens";
            }
        }

        /// <summary>Subtítulo compacto com peso atual e máximo da Mochila.</summary>
        public static string GetBagCompartmentWeightSubtitle(
            GameLanguage lang,
            float currentWeightKg,
            float maxWeightKg,
            bool infiniteBackpack)
        {
            float safeCur = currentWeightKg < 0f ? 0f : currentWeightKg;
            float safeMax = maxWeightKg < 0f ? 0f : maxWeightKg;
            if (infiniteBackpack)
                return $"{safeCur:0.#} kg";
            return $"{safeCur:0.#} / {safeMax:0} kg";
        }

        /// <summary>Tooltip explicativo do compartimento Mochila.</summary>
        public static string GetBagCompartmentTooltip(GameLanguage lang) => Pick(lang,
            "Itens de aventura, combate, poções e nave (Fazenda, Históricos e Pets ficam em abas exclusivas de 0 kg)",
            "Itens de aventura, combate, poções e nave (Fazenda, Históricos e Pets ficam em separadores exclusivos de 0 kg)",
            "Adventure, combat, potion, and ship items (Farm, Historical, and Pet items stay in exclusive 0 kg tabs)",
            "Objets d'aventure, de combat, potions et vaisseau (Ferme, Historiques et Familiers ont leurs onglets exclusifs à 0 kg)",
            "Abenteuer-, Kampf-, Trank- und Schiffsgegenstände (Farm, Historisch und Begleiter bleiben in eigenen 0-kg-Reitern)",
            "冒险、战斗、药水与飞船物品（农场、历史遗物与宠物存放在专属 0 kg 标签页）",
            "عناصر المغامرة والقتال والجرعات والسفينة (تُحفظ عناصر المزرعة والتاريخية والمرافقين في تبويبات حصرية بوزن 0 kg)");

        /// <summary>Rótulo da aba do compartimento exclusivo Fazenda.</summary>
        public static string GetFarmCompartmentLabel(GameLanguage lang) => Pick(lang,
            "FAZENDA",
            "FAZENDA",
            "FARM",
            "FERME",
            "FARM",
            "农场",
            "المزرعة");

        /// <summary>Subtítulo compacto da Fazenda indicando quantidade total e peso zero na mochila.</summary>
        public static string GetFarmCompartmentSubtitle(GameLanguage lang, int itemCount)
        {
            int safe = itemCount < 0 ? 0 : itemCount;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                case GameLanguage.EN:
                case GameLanguage.FR:
                case GameLanguage.AL:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return $"{safe} · 0 kg";
            }
        }

        /// <summary>Tooltip explicativo do compartimento exclusivo Fazenda.</summary>
        public static string GetFarmCompartmentTooltip(GameLanguage lang) => Pick(lang,
            "Inventário exclusivo de sementes, colheitas, pecuária e insumos",
            "Inventário exclusivo de sementes, colheitas, pecuária e insumos",
            "Exclusive inventory for seeds, crops, livestock, and supplies",
            "Inventaire exclusif de graines, récoltes, élevage et intrants",
            "Exklusives Inventar für Saatgut, Ernte, Viehzucht und Bedarf",
            "专属农场仓库：存放种子、作物、畜牧产物与农资",
            "مخزن حصري للبذور والمحاصيل والثروة الحيوانية والمستلزمات");

        /// <summary>Rótulo do atalho rápido para a coleção exclusiva de Pets.</summary>
        public static string GetPetsCompartmentLabel(GameLanguage lang) => Pick(lang,
            "PETS",
            "PETS",
            "PETS",
            "FAMILIERS",
            "PETS",
            "宠物",
            "مرافقون");

        /// <summary>Subtítulo compacto do atalho de Pets indicando quantidade obtida e peso zero.</summary>
        public static string GetPetsCompartmentSubtitle(GameLanguage lang, int ownedCount)
        {
            int safe = ownedCount < 0 ? 0 : ownedCount;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                case GameLanguage.EN:
                case GameLanguage.FR:
                case GameLanguage.AL:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return $"{safe} · 0 kg";
            }
        }

        /// <summary>Tooltip do botão de atalho para abrir a coleção exclusiva de Pets.</summary>
        public static string GetPetsCompartmentTooltip(GameLanguage lang) => Pick(lang,
            "Abrir coleção exclusiva de Pets",
            "Abrir coleção exclusiva de Pets",
            "Open exclusive Pets collection",
            "Ouvrir la collection exclusive de familiers",
            "Exklusive Begleiter-Sammlung öffnen",
            "打开专属宠物收藏",
            "فتح مجموعة المرافقين الحصرية");

        /// <summary>Selo de status à direita na faixa de compartimentos para o modo Mochila.</summary>
        public static string GetBagStatusChipLabel(GameLanguage lang) => Pick(lang,
            "Mochila de Expedição",
            "Mochila de Expedição",
            "Expedition Backpack",
            "Sac d'Expédition",
            "Expeditionsrucksack",
            "探险背包",
            "حقيبة الاستكشاف");

        // =====================================================================
        // 2. Filtros Rápidos de Categoria da Mochila (9 categorias não-fazenda)
        // =====================================================================

        /// <summary>Rótulo curto em pílula para filtro rápido de categoria na Mochila.</summary>
        public static string GetBagCategoryShortLabel(InventoryItemTypeFilter filter, GameLanguage lang)
        {
            switch (filter)
            {
                case InventoryItemTypeFilter.Equipment:
                    return Pick(lang, "Equip.", "Equip.", "Equip.", "Équip.", "Ausrüst.", "装备", "العتاد");
                case InventoryItemTypeFilter.Potions:
                    return Pick(lang, "Poções", "Poções", "Potions", "Potions", "Tränke", "药水", "الجرعات");
                case InventoryItemTypeFilter.Food:
                    return Pick(lang, "Comida", "Comida", "Food", "Repas", "Essen", "食物", "الطعام");
                case InventoryItemTypeFilter.Drinks:
                    return Pick(lang, "Bebidas", "Bebidas", "Drinks", "Boissons", "Getränke", "饮品", "المشروبات");
                case InventoryItemTypeFilter.Gems:
                    return Pick(lang, "Gemas", "Gemas", "Gems", "Gemmes", "Edelst.", "宝石", "الأحجار");
                case InventoryItemTypeFilter.Ores:
                    return Pick(lang, "Minérios", "Minérios", "Ores", "Minerais", "Erze", "矿石", "الخامات");
                case InventoryItemTypeFilter.Drops:
                    return Pick(lang, "Drops", "Drops", "Drops", "Butin", "Beute", "掉落", "الغنائم");
                case InventoryItemTypeFilter.ShipParts:
                    return Pick(lang, "Nave", "Nave", "Ship", "Vaisseau", "Schiff", "飞船", "السفينة");
                case InventoryItemTypeFilter.Farming:
                    return Pick(lang, "Fazenda", "Fazenda", "Farm", "Ferme", "Farm", "农场", "المزرعة");
                case InventoryItemTypeFilter.All:
                default:
                    return Pick(lang, "Tudo", "Tudo", "All", "Tout", "Alle", "全部", "الكل");
            }
        }

        // =====================================================================
        // 3. Sub-Abas de Categoria da Fazenda (FarmInventoryCategoryFilter)
        // =====================================================================

        /// <summary>Rótulo da sub-aba de filtro do Inventário da Fazenda.</summary>
        public static string GetFarmCategoryLabel(FarmInventoryCategoryFilter filter, GameLanguage lang)
        {
            switch (filter)
            {
                case FarmInventoryCategoryFilter.Seeds:
                    return Pick(lang, "SEMENTES", "SEMENTES", "SEEDS", "GRAINES", "SAAT", "种子", "البذور");
                case FarmInventoryCategoryFilter.Crops:
                    return Pick(lang, "COLHEITAS", "COLHEITAS", "CROPS", "RÉCOLTES", "ERNTE", "作物", "المحاصيل");
                case FarmInventoryCategoryFilter.Livestock:
                    return Pick(lang, "PECUÁRIA", "PECUÁRIA", "LIVESTOCK", "ÉLEVAGE", "VIEHZUCHT", "畜牧", "الثروة الحيوانية");
                case FarmInventoryCategoryFilter.Supplies:
                    return Pick(lang, "INSUMOS", "INSUMOS", "SUPPLIES", "INTRANTS", "BEDARF", "农资", "المستلزمات");
                case FarmInventoryCategoryFilter.All:
                default:
                    return Pick(lang, "TODOS", "TODOS", "ALL", "TOUT", "ALLE", "全部", "الكل");
            }
        }

        /// <summary>Etiqueta curta de categoria exibida nos cartões da grade da Fazenda.</summary>
        public static string GetFarmCategoryShortTag(FarmInventoryCategoryFilter filter, GameLanguage lang)
        {
            switch (filter)
            {
                case FarmInventoryCategoryFilter.Seeds:
                    return Pick(lang, "Semente", "Semente", "Seed", "Graine", "Saat", "种子", "بذور");
                case FarmInventoryCategoryFilter.Crops:
                    return Pick(lang, "Colheita", "Colheita", "Crop", "Récolte", "Ernte", "作物", "محصول");
                case FarmInventoryCategoryFilter.Livestock:
                    return Pick(lang, "Pecuária", "Pecuária", "Livestock", "Élevage", "Tierprodukt", "畜牧", "حيواني");
                case FarmInventoryCategoryFilter.Supplies:
                    return Pick(lang, "Insumo", "Insumo", "Supply", "Intrant", "Bedarf", "农资", "مستلزم");
                case FarmInventoryCategoryFilter.All:
                default:
                    return Pick(lang, "Fazenda", "Fazenda", "Farm", "Ferme", "Farm", "农场", "المزرعة");
            }
        }

        // =====================================================================
        // 4. Cabeçalho, Selos de Peso Zero e Pílulas de Estruturas da Base
        // =====================================================================

        /// <summary>Selo destacando armazenamento exclusivo na Fazenda com peso zero na mochila.</summary>
        public static string GetExclusiveStorageBadge(GameLanguage lang) => Pick(lang,
            "Exclusivo da Fazenda · 0 kg na mochila",
            "Exclusivo da Fazenda · 0 kg na mochila",
            "Farm Exclusive · 0 kg in backpack",
            "Exclusif à la Ferme · 0 kg dans le sac",
            "Exklusiv für die Farm · 0 kg im Rucksack",
            "农场专属存储 · 背包负重 0 kg",
            "حصري للمزرعة · 0 kg في الحقيبة");

        /// <summary>Pílula formatada com o nível atual da Estufa Climática.</summary>
        public static string GetGreenhouseLevelPill(GameLanguage lang, int level)
        {
            int lv = level < 0 ? 0 : level;
            return Pick(lang,
                $"Estufa Nv.{lv}",
                $"Estufa Nv.{lv}",
                $"Greenhouse Lv.{lv}",
                $"Serre Niv.{lv}",
                $"Gewächshaus St.{lv}",
                $"温室 Lv.{lv}",
                $"الدفيئة مستوى {lv}");
        }

        /// <summary>Pílula formatada com o nível atual do Celeiro.</summary>
        public static string GetBarnLevelPill(GameLanguage lang, int level)
        {
            int lv = level < 0 ? 0 : level;
            return Pick(lang,
                $"Celeiro Nv.{lv}",
                $"Celeiro Nv.{lv}",
                $"Barn Lv.{lv}",
                $"Étable Niv.{lv}",
                $"Stall St.{lv}",
                $"畜棚 Lv.{lv}",
                $"الحظيرة مستوى {lv}");
        }

        /// <summary>Pílula formatada com o nível atual do Silo.</summary>
        public static string GetSiloLevelPill(GameLanguage lang, int level)
        {
            int lv = level < 0 ? 0 : level;
            return Pick(lang,
                $"Silo Nv.{lv}",
                $"Silo Nv.{lv}",
                $"Silo Lv.{lv}",
                $"Silo Niv.{lv}",
                $"Silo St.{lv}",
                $"筒仓 Lv.{lv}",
                $"الصومعة مستوى {lv}");
        }

        /// <summary>Título principal do banner do Inventário da Fazenda.</summary>
        public static string GetHeaderTitle(GameLanguage lang) => Pick(lang,
            "INVENTÁRIO DA FAZENDA",
            "INVENTÁRIO DA FAZENDA",
            "FARM INVENTORY",
            "INVENTAIRE DE LA FERME",
            "FARMINVENTAR",
            "农场仓库",
            "مخزن المزرعة");

        /// <summary>Subtítulo descritivo do banner do Inventário da Fazenda.</summary>
        public static string GetHeaderSubtitle(GameLanguage lang) => Pick(lang,
            "Sementes, colheitas, produtos do celeiro e insumos separados da mochila, sem peso nem consumo de espaços.",
            "Sementes, colheitas, produtos do celeiro e insumos separados da mochila, sem peso nem consumo de espaços.",
            "Seeds, crops, barn goods, and supplies kept apart from your backpack with zero weight or slot cost.",
            "Graines, récoltes, produits de l'étable et intrants stockés hors du sac à dos, sans poids ni emplacement.",
            "Saatgut, Ernte, Stallprodukte und Hofbedarf getrennt vom Rucksack, ohne Gewicht oder Platzverbrauch.",
            "种子、作物、畜牧产物与农资独立存放于此，不占用背包空间与负重。",
            "تُحفظ البذور والمحاصيل ومنتجات الحظيرة والمستلزمات بشكل مستقل عن الحقيبة دون وزن أو استهلاك خانات.");

        /// <summary>Selo resumido de variedades e unidades totais estocadas na Fazenda.</summary>
        public static string GetStockSummaryBadge(GameLanguage lang, int distinctVarieties, int totalUnits)
        {
            int safeVar = distinctVarieties < 0 ? 0 : distinctVarieties;
            int safeUnits = totalUnits < 0 ? 0 : totalUnits;
            return Pick(lang,
                $"{safeVar} tipos · {safeUnits} un.",
                $"{safeVar} tipos · {safeUnits} un.",
                $"{safeVar} types · {safeUnits} pcs",
                $"{safeVar} types · {safeUnits} u.",
                $"{safeVar} Arten · {safeUnits} Stk.",
                $"{safeVar} 种 · {safeUnits} 件",
                $"{safeVar} أنواع · {safeUnits} وحدة");
        }

        // =====================================================================
        // 5. Rótulos Precisos de Categoria (Fazenda, Insumos & Combustível)
        // =====================================================================

        /// <summary>Rótulo de categoria para adubo/insumo agrícola ("Insumo Agrícola").</summary>
        public static string GetAgriculturalSupplyLabel(GameLanguage lang) => Pick(lang,
            "Insumo Agrícola",
            "Insumo Agrícola",
            "Agricultural Supply",
            "Intrant Agricole",
            "Agrarbedarf",
            "农业物资",
            "مستلزم زراعي");

        /// <summary>Rótulo de categoria para ração/tônico animal ("Insumo Pecuário").</summary>
        public static string GetLivestockSupplyLabel(GameLanguage lang) => Pick(lang,
            "Insumo Pecuário",
            "Insumo Pecuário",
            "Livestock Supply",
            "Intrant d'Élevage",
            "Viehbedarf",
            "畜牧物资",
            "مستلزم حيواني");

        /// <summary>Rótulo de categoria para célula de dobra ("Combustível de Nave").</summary>
        public static string GetShipFuelLabel(GameLanguage lang) => Pick(lang,
            "Combustível de Nave",
            "Combustível de Nave",
            "Ship Warp Fuel",
            "Carburant de Vaisseau",
            "Schiffstreibstoff",
            "飞船跃迁燃料",
            "وقود السفينة");

        /// <summary>Rótulo de categoria para sementes ("Semente Agrícola").</summary>
        public static string GetSeedCategoryLabel(GameLanguage lang) => Pick(lang,
            "Semente Agrícola",
            "Semente Agrícola",
            "Farming Seed",
            "Graine Agricole",
            "Pflanzensamen",
            "农作物种子",
            "بذور زراعية");

        /// <summary>Rótulo de categoria para colheitas ("Colheita Orgânica").</summary>
        public static string GetCropCategoryLabel(GameLanguage lang) => Pick(lang,
            "Colheita Orgânica",
            "Colheita Orgânica",
            "Organic Harvest",
            "Récolte Organique",
            "Organische Ernte",
            "有机作物",
            "محصول عضوي");

        /// <summary>Rótulo de categoria para produtos animais ("Produto Animal").</summary>
        public static string GetAnimalProductCategoryLabel(GameLanguage lang) => Pick(lang,
            "Produto Animal",
            "Produto Animal",
            "Animal Product",
            "Produit Animal",
            "Tierprodukt",
            "畜牧产物",
            "منتج حيواني");

        /// <summary>Resolve o rótulo preciso de categoria para qualquer item agrícola, insumo ou combustível de nave.</summary>
        public static string GetItemCategoryLabel(ItemDefinition def, GameLanguage lang)
        {
            if (def == null)
                return GetCropCategoryLabel(lang);

            if (string.Equals(def.Id, "item_fertilizer", StringComparison.OrdinalIgnoreCase))
                return GetAgriculturalSupplyLabel(lang);
            if (string.Equals(def.Id, "item_medkit", StringComparison.OrdinalIgnoreCase)
                || string.Equals(def.Id, "item_animal_feed", StringComparison.OrdinalIgnoreCase))
                return GetLivestockSupplyLabel(lang);
            if (string.Equals(def.Id, "item_warp_fuel", StringComparison.OrdinalIgnoreCase))
                return GetShipFuelLabel(lang);

            switch (def.Category)
            {
                case ItemCategory.Seed:          return GetSeedCategoryLabel(lang);
                case ItemCategory.Crop:          return GetCropCategoryLabel(lang);
                case ItemCategory.AnimalProduct: return GetAnimalProductCategoryLabel(lang);
                default:                         return GetAgriculturalSupplyLabel(lang);
            }
        }

        // =====================================================================
        // 6. Rótulos Agronômicos, Inspetor e Ações de Descarte Seguro
        // =====================================================================

        /// <summary>Rótulo do campo de estação ideal da semente/colheita.</summary>
        public static string GetIdealSeasonLabel(GameLanguage lang) => Pick(lang,
            "Estação Ideal",
            "Estação Ideal",
            "Ideal Season",
            "Saison Idéale",
            "Ideale Jahreszeit",
            "适宜季节",
            "الموسم المثالي");

        /// <summary>Rótulo do campo de tempo de crescimento da plantação.</summary>
        public static string GetGrowthDurationLabel(GameLanguage lang) => Pick(lang,
            "Crescimento",
            "Crescimento",
            "Growth",
            "Croissance",
            "Wachstum",
            "生长周期",
            "فترة النمو");

        /// <summary>Formata quantidade de dias de crescimento de forma natural nos 7 idiomas.</summary>
        public static string FormatDaysCount(GameLanguage lang, int days)
        {
            int safeDays = days < 0 ? 0 : days;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return safeDays == 1 ? "1 dia" : $"{safeDays} dias";
                case GameLanguage.EN: return safeDays == 1 ? "1 day" : $"{safeDays} days";
                case GameLanguage.FR: return safeDays == 1 ? "1 jour" : $"{safeDays} jours";
                case GameLanguage.AL: return safeDays == 1 ? "1 Tag" : $"{safeDays} Tage";
                case GameLanguage.CH: return $"{safeDays} 天";
                case GameLanguage.AR:
                    if (safeDays == 1) return "يوم واحد";
                    if (safeDays == 2) return "يومان";
                    return safeDays <= 10 ? $"{safeDays} أيام" : $"{safeDays} يوما";
                default:
                    return safeDays == 1 ? "1 dia" : $"{safeDays} dias";
            }
        }

        /// <summary>Selo/valor para culturas com rebrota contínua após a primeira colheita.</summary>
        public static string GetContinuousRegrowthLabel(GameLanguage lang) => Pick(lang,
            "Rebrota Contínua",
            "Rebrota Contínua",
            "Continuous Regrowth",
            "Repousse Continue",
            "Wächst nach",
            "可连续再生",
            "إعادة نمو مستمرة");

        /// <summary>Selo/valor para culturas de colheita única.</summary>
        public static string GetSingleHarvestLabel(GameLanguage lang) => Pick(lang,
            "Colheita Única",
            "Colheita Única",
            "Single Harvest",
            "Récolte Unique",
            "Einmalige Ernte",
            "单次收获",
            "حصاد لمرة واحدة");

        /// <summary>Rótulo da linha de uso principal no inspetor da Fazenda.</summary>
        public static string GetPrimaryUseLabel(GameLanguage lang) => Pick(lang,
            "Uso Principal",
            "Uso Principal",
            "Primary Use",
            "Usage Principal",
            "Hauptzweck",
            "主要用途",
            "الاستخدام الرئيسي");

        /// <summary>Rótulo da linha de valor de venda em SOB.</summary>
        public static string GetSellValueLabel(GameLanguage lang) => Pick(lang,
            "Valor de Venda",
            "Valor de Venda",
            "Sell Value",
            "Valeur de Vente",
            "Verkaufswert",
            "出售价值",
            "قيمة البيع");

        /// <summary>Rótulo da linha de estoque atual da pilha selecionada.</summary>
        public static string GetCurrentStockLabel(GameLanguage lang) => Pick(lang,
            "Estoque Atual",
            "Estoque Atual",
            "Current Stock",
            "Stock Actuel",
            "Aktueller Bestand",
            "当前库存",
            "المخزون الحالي");

        /// <summary>Rótulo do bioma ideal da cultura.</summary>
        public static string GetPreferredBiomeLabel(GameLanguage lang) => Pick(lang,
            "Bioma Ideal",
            "Bioma Ideal",
            "Ideal Biome",
            "Biome Idéal",
            "Ideales Biom",
            "适宜群落",
            "البيئة المثالية");

        /// <summary>Rótulo da linha de rendimento por colheita.</summary>
        public static string GetYieldLabel(GameLanguage lang) => Pick(lang,
            "Rendimento",
            "Rendimento",
            "Yield",
            "Rendement",
            "Ertrag",
            "单次产量",
            "الإنتاجية");

        /// <summary>Rótulo da linha de qualidade do item agrícola.</summary>
        public static string GetQualitySectionLabel(GameLanguage lang) => Pick(lang,
            "Qualidade",
            "Qualidade",
            "Quality",
            "Qualité",
            "Qualität",
            "品质",
            "الجودة");

        /// <summary>Rótulo da linha de impacto de peso na mochila.</summary>
        public static string GetBackpackWeightLabel(GameLanguage lang) => Pick(lang,
            "Peso na Mochila",
            "Peso na Mochila",
            "Backpack Weight",
            "Poids dans le Sac",
            "Rucksackgewicht",
            "背包负重",
            "الوزن في الحقيبة");

        /// <summary>Valor exibido destacando 0 kg de impacto na mochila.</summary>
        public static string GetZeroBagWeightLabel(GameLanguage lang) => Pick(lang,
            "0 kg na mochila",
            "0 kg na mochila",
            "0 kg in backpack",
            "0 kg dans le sac",
            "0 kg im Rucksack",
            "背包负重 0 kg",
            "0 kg في الحقيبة");

        /// <summary>Rótulo do peso unitário de referência do item.</summary>
        public static string GetUnitRefWeightLabel(GameLanguage lang) => Pick(lang,
            "Peso Unitário",
            "Peso Unitário",
            "Unit Weight",
            "Poids Unitaire",
            "Einzelgewicht",
            "单位重量",
            "وزن الوحدة");

        /// <summary>Nome localizado da estação cósmica.</summary>
        public static string GetSeasonLabel(Season season, GameLanguage lang)
        {
            switch (season)
            {
                case Season.Spring:
                    return Pick(lang, "Primavera", "Primavera", "Spring", "Printemps", "Frühling", "春季", "الربيع");
                case Season.Summer:
                    return Pick(lang, "Verão", "Verão", "Summer", "Été", "Sommer", "夏季", "الصيف");
                case Season.Autumn:
                    return Pick(lang, "Outono", "Outono", "Autumn", "Automne", "Herbst", "秋季", "الخريف");
                case Season.Winter:
                    return Pick(lang, "Inverno", "Inverno", "Winter", "Hiver", "Winter", "冬季", "الشتاء");
                default:
                    return Pick(lang, "Primavera", "Primavera", "Spring", "Printemps", "Frühling", "春季", "الربيع");
            }
        }

        /// <summary>Nome localizado do bioma planetário.</summary>
        public static string GetBiomeLabel(PlanetBiome biome, GameLanguage lang)
        {
            switch (biome)
            {
                case PlanetBiome.Temperate:
                    return Pick(lang, "Temperado", "Temperado", "Temperate", "Tempéré", "Gemäßigt", "温带", "معتدل");
                case PlanetBiome.Oceanic:
                    return Pick(lang, "Oceânico", "Oceânico", "Oceanic", "Océanique", "Ozeanisch", "海洋", "محيطي");
                case PlanetBiome.Volcanic:
                    return Pick(lang, "Vulcânico", "Vulcânico", "Volcanic", "Volcanique", "Vulkanisch", "火山", "بركاني");
                case PlanetBiome.Crystalline:
                    return Pick(lang, "Cristalino", "Cristalino", "Crystalline", "Cristallin", "Kristallin", "晶体", "بلوري");
                case PlanetBiome.Arid:
                    return Pick(lang, "Árido", "Árido", "Arid", "Aride", "Trocken", "干旱", "قاحل");
                case PlanetBiome.Glacial:
                    return Pick(lang, "Glacial", "Glacial", "Glacial", "Glaciaire", "Glazial", "冰川", "جليدي");
                default:
                    return Pick(lang, "Temperado", "Temperado", "Temperate", "Tempéré", "Gemäßigt", "温带", "معتدل");
            }
        }

        /// <summary>Nome localizado da qualidade da colheita ou produto.</summary>
        public static string GetQualityLabel(ItemQuality quality, GameLanguage lang)
        {
            switch (quality)
            {
                case ItemQuality.Silver:
                    return Pick(lang, "Prata", "Prata", "Silver", "Argent", "Silber", "白银", "فضي");
                case ItemQuality.Gold:
                    return Pick(lang, "Ouro", "Ouro", "Gold", "Or", "Gold", "黄金", "ذهبي");
                case ItemQuality.Cosmic:
                    return Pick(lang, "Cósmico", "Cósmico", "Cosmic", "Cosmique", "Kosmisch", "宇宙", "كوني");
                case ItemQuality.Normal:
                default:
                    return Pick(lang, "Normal", "Normal", "Normal", "Normal", "Normal", "普通", "عادي");
            }
        }

        /// <summary>Resumo do uso principal de cada item no inspetor da Fazenda.</summary>
        public static string GetPrimaryUseSummary(ItemDefinition def, GameLanguage lang)
        {
            if (def == null)
                return GetEmptyStateTitle(lang);

            if (string.Equals(def.Id, "item_fertilizer", StringComparison.OrdinalIgnoreCase))
            {
                return Pick(lang,
                    "Fertilizar canteiros da Fazenda (+qualidade e ritmo da colheita)",
                    "Fertilizar canteiros da Fazenda (+qualidade e ritmo da colheita)",
                    "Fertilize Farm plots (+harvest quality and growth speed)",
                    "Fertiliser les parcelles de la Ferme (+qualité et croissance)",
                    "Farmbeete düngen (+Erntequalität und Wachstum)",
                    "为农场耕地施肥（提升作物品质与生长速度）",
                    "تسميد أحواض المزرعة (رفع الجودة وسرعة النمو)");
            }
            if (string.Equals(def.Id, "item_animal_feed", StringComparison.OrdinalIgnoreCase))
            {
                return Pick(lang,
                    "Alimentar animais no Celeiro e abastecer a colônia",
                    "Alimentar animais no Celeiro e abastecer a colônia",
                    "Feed Barn livestock and supply the colony",
                    "Nourrir les animaux de l'Étable et ravitailler la colonie",
                    "Stalltiere füttern und die Kolonie versorgen",
                    "喂养畜棚动物并补给殖民地",
                    "إطعام حيوانات الحظيرة وإمداد المستعمرة");
            }
            if (string.Equals(def.Id, "item_medkit", StringComparison.OrdinalIgnoreCase))
            {
                return Pick(lang,
                    "Tratar animais doentes no Celeiro da Fazenda",
                    "Tratar animais doentes no Celeiro da Fazenda",
                    "Treat sick animals in the Farm Barn",
                    "Soigner les animaux malades à l'Étable de la Ferme",
                    "Kranke Tiere im Farmstall behandeln",
                    "在农场畜棚治疗生病动物",
                    "علاج الحيوانات المريضة في حظيرة المزرعة");
            }
            if (string.Equals(def.Id, "item_warp_fuel", StringComparison.OrdinalIgnoreCase))
            {
                return Pick(lang,
                    "Propulsão e saltos espaciais da Nave-Mãe",
                    "Propulsão e saltos espaciais da Nave-Mãe",
                    "Mothership propulsion and warp jumps",
                    "Propulsion et sauts spatiaux du Vaisseau-Mère",
                    "Antrieb und Warpsprünge des Mutterschiffs",
                    "母舰跃迁与星际推进燃料",
                    "دفع وقفزات السفينة الأم الفضائية");
            }

            switch (def.Category)
            {
                case ItemCategory.Seed:
                    return Pick(lang,
                        "Plantio nos canteiros de Terra Nova e Estufa",
                        "Plantio nos canteiros de Terra Nova e Estufa",
                        "Planting in Terra Nova plots and Greenhouse",
                        "Plantation dans les parcelles de Terra Nova et la Serre",
                        "Anpflanzung in den Beeten von Terra Nova und im Gewächshaus",
                        "在新地球耕地与温室中种植",
                        "الزراعة في أحواض تيرا نوفا والدفيئة");
                case ItemCategory.Crop:
                    return Pick(lang,
                        "Culinária da Cozinha, Alquimia, Missões e Comércio em SOB",
                        "Culinária da Cozinha, Alquimia, Missões e Comércio em SOB",
                        "Kitchen Cooking, Alchemy, Quests, and SOB Trading",
                        "Cuisine, Alchimie, Quêtes et Commerce en SOB",
                        "Küche, Alchemie, Quests und SOB-Handel",
                        "用于厨房烹饪、炼金、任务交付及 SOB 贸易",
                        "للطهي والخيمياء والمهام والتجارة بعملة SOB");
                case ItemCategory.AnimalProduct:
                    return Pick(lang,
                        "Receitas da Cozinha, Criação, Contratos e Venda em SOB",
                        "Receitas da Cozinha, Criação, Contratos e Venda em SOB",
                        "Kitchen Recipes, Crafting, Contracts, and SOB Sales",
                        "Recettes de Cuisine, Artisanat, Contrats et Vente en SOB",
                        "Küchenrezepte, Handwerk, Aufträge und SOB-Verkauf",
                        "用于厨房食谱、制作、委托及 SOB 出售",
                        "لوصفات المطبخ والتصنيع والعقود والبيع مقابل SOB");
                default:
                    return Pick(lang,
                        "Uso exclusivo nas operações da Fazenda e Base Planetária",
                        "Uso exclusivo nas operações da Fazenda e Base Planetária",
                        "Exclusive use in Farm and Planetary Base operations",
                        "Usage exclusif pour les opérations de la Ferme et de la Base",
                        "Exklusive Verwendung für Farm- und Planetenbasis-Aufgaben",
                        "专用于农场与行星基地运作",
                        "للاستخدام الحصري في عمليات المزرعة والقاعدة الكوكبية");
            }
        }

        private static bool ContainsLatin1Accent(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c >= '\u00C0' && c <= '\u00FF')
                    return true;
            }
            return false;
        }

        private static string GetNeutralItemFallbackLabel(GameLanguage lang) => Pick(lang,
            "Item",
            "Item",
            "Item",
            "Objet",
            "Gegenstand",
            "物品",
            "عنصر");

        /// <summary>
        /// Resolve o nome localizado do item agrícola, insumo ou combustível de nave nos 7 idiomas oficiais
        /// (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>, <see cref="GameLanguage.EN"/>,
        /// <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>, <see cref="GameLanguage.CH"/>,
        /// <see cref="GameLanguage.AR"/>), evitando vazamento de acentos ou texto cru em PT-BR.
        /// </summary>
        public static string GetLocalizedItemName(ItemDefinition def, GameLanguage lang)
        {
            if (def == null)
                return string.Empty;

            string id = string.IsNullOrWhiteSpace(def.Id)
                ? string.Empty
                : def.Id.Trim().ToLowerInvariant();

            switch (id)
            {
                case "item_fertilizer":
                    return Pick(lang,
                        "Adubo Bio-Ativo",
                        "Adubo Bio-Ativo",
                        "Bio-Active Fertilizer",
                        "Engrais Bio-Actif",
                        "Bio-Aktiver Dünger",
                        "生物活性肥料",
                        "سماد حيوي نشط");
                case "item_animal_feed":
                    return Pick(lang,
                        "Ração Espacial",
                        "Ração Espacial",
                        "Space Feed",
                        "Ration Spatiale",
                        "Weltraum-Tierfutter",
                        "太空饲料",
                        "علف فضائي");
                case "item_medkit":
                    return Pick(lang,
                        "Tônico Animal",
                        "Tónico Animal",
                        "Animal Tonic",
                        "Tonique Animal",
                        "Tiertonikum",
                        "动物补剂",
                        "منشط حيواني");
                case "item_warp_fuel":
                    return Pick(lang,
                        "Célula de Dobra",
                        "Célula de Dobra",
                        "Warp Cell",
                        "Cellule de Distorsion",
                        "Warp-Zelle",
                        "跃迁电池",
                        "خلية طي");
                case "seed_turnip":
                    return Pick(lang,
                        "Semente de Nabo",
                        "Semente de Nabo",
                        "Turnip Seed",
                        "Graine de Navet",
                        "Rübensamen",
                        "萝卜种子",
                        "بذور اللفت");
                case "crop_turnip":
                    return Pick(lang,
                        "Nabo Estelar",
                        "Nabo Estelar",
                        "Stellar Turnip",
                        "Navet Stellaire",
                        "Sternenrübe",
                        "星际萝卜",
                        "لفت نجمي");
                case "seed_moonwheat":
                    return Pick(lang,
                        "Semente de Trigo Lunar",
                        "Semente de Trigo Lunar",
                        "Moonwheat Seed",
                        "Graine de Blé Lunaire",
                        "Mondweizen-Samen",
                        "月麦种子",
                        "بذور قمح القمر");
                case "crop_moonwheat":
                    return Pick(lang,
                        "Trigo Lunar",
                        "Trigo Lunar",
                        "Moonwheat",
                        "Blé Lunaire",
                        "Mondweizen",
                        "月麦",
                        "قمح القمر");
                case "seed_solarpepper":
                    return Pick(lang,
                        "Semente de Pimenta Solar",
                        "Semente de Pimenta Solar",
                        "Solar Pepper Seed",
                        "Graine de Piment Solaire",
                        "Sonnenpfeffer-Samen",
                        "太阳椒种子",
                        "بذور الفلفل الشمسي");
                case "crop_solarpepper":
                    return Pick(lang,
                        "Pimenta Solar",
                        "Pimenta Solar",
                        "Solar Pepper",
                        "Piment Solaire",
                        "Sonnenpfeffer",
                        "太阳椒",
                        "فلفل شمسي");
                case "seed_crystalberry":
                    return Pick(lang,
                        "Semente de Fruta-Cristal",
                        "Semente de Fruta-Cristal",
                        "Crystal Fruit Seed",
                        "Graine de Fruit-Cristal",
                        "Kristallfrucht-Samen",
                        "水晶果种子",
                        "بذور ثمرة البلور");
                case "crop_crystalberry":
                    return Pick(lang,
                        "Fruta-Cristal",
                        "Fruta-Cristal",
                        "Crystal Fruit",
                        "Fruit-Cristal",
                        "Kristallfrucht",
                        "水晶果",
                        "ثمرة البلور");
                case "prod_milk":
                    return Pick(lang,
                        "Leite Galáctico",
                        "Leite Galáctico",
                        "Galactic Milk",
                        "Lait Galactique",
                        "Galaktische Milch",
                        "星系牛奶",
                        "حليب مجري");
                case "prod_egg":
                    return Pick(lang,
                        "Ovo de Cristal",
                        "Ovo de Cristal",
                        "Crystal Egg",
                        "Œuf de Cristal",
                        "Kristallei",
                        "水晶蛋",
                        "بيضة بلورية");
                case "prod_wool":
                    return Pick(lang,
                        "Bio-Lã Nebulosa",
                        "Bio-Lã Nebulosa",
                        "Nebula Bio-Wool",
                        "Bio-Laine Nébuleuse",
                        "Nebel-Biowolle",
                        "星云生物毛",
                        "صوف سديمي حيوي");
            }

            bool isFarmOrFuel = InventorySystem.IsFarmItem(def)
                || InventorySystem.IsShipFuelItem(id)
                || id.StartsWith("seed_", StringComparison.Ordinal)
                || id.StartsWith("crop_", StringComparison.Ordinal)
                || id.StartsWith("prod_", StringComparison.Ordinal);

            string rawName = string.IsNullOrWhiteSpace(def.Name) ? def.Id : def.Name;
            if (string.IsNullOrWhiteSpace(rawName))
            {
                if (lang == GameLanguage.BR)
                    return string.Empty;
                return isFarmOrFuel ? GetItemCategoryLabel(def, lang) : GetNeutralItemFallbackLabel(lang);
            }

            if (lang == GameLanguage.BR)
                return rawName;

            if (lang == GameLanguage.EN)
            {
                string enTranslated = EnglishTextCatalog.Translate(rawName);
                if (!string.IsNullOrWhiteSpace(enTranslated) && !ContainsLatin1Accent(enTranslated))
                    return enTranslated;

                return isFarmOrFuel ? GetItemCategoryLabel(def, lang) : GetNeutralItemFallbackLabel(lang);
            }

            string translated = LocalizationCatalog.TranslateText(rawName, lang);
            if (lang == GameLanguage.PT)
                return !string.IsNullOrWhiteSpace(translated) ? translated : rawName;

            if (!string.IsNullOrWhiteSpace(translated)
                && (!string.Equals(translated, rawName, StringComparison.Ordinal) || !ContainsLatin1Accent(rawName)))
            {
                return translated;
            }

            string enFallback = EnglishTextCatalog.Translate(rawName);
            if (!string.IsNullOrWhiteSpace(enFallback)
                && !string.Equals(enFallback, rawName, StringComparison.Ordinal)
                && !ContainsLatin1Accent(enFallback))
            {
                return enFallback;
            }

            return isFarmOrFuel ? GetItemCategoryLabel(def, lang) : GetNeutralItemFallbackLabel(lang);
        }

        /// <summary>Dica localizada quando um item especializado não é consumível direto na mochila.</summary>
        public static string GetSpecializedNonUsableHint(ItemDefinition def, GameLanguage lang)
        {
            if (def == null)
            {
                return Pick(lang,
                    "Este item não pode ser usado diretamente da mochila.",
                    "Este item não pode ser usado diretamente da mochila.",
                    "This item cannot be used directly from the backpack.",
                    "Cet objet ne peut pas être utilisé directement depuis le sac.",
                    "Dieser Gegenstand kann nicht direkt aus dem Rucksack genutzt werden.",
                    "该物品无法直接从背包中使用。",
                    "لا يمكن استخدام هذا العنصر مباشرة من الحقيبة.");
            }

            string itemName = GetLocalizedItemName(def, lang);
            if (string.IsNullOrWhiteSpace(itemName))
                itemName = GetItemCategoryLabel(def, lang);

            if (string.Equals(def.Id, "item_fertilizer", StringComparison.OrdinalIgnoreCase))
            {
                return Pick(lang,
                    $"{itemName} é um Insumo Agrícola — use nos canteiros da Fazenda ou venda no comércio.",
                    $"{itemName} é um Insumo Agrícola — use nos canteiros da Fazenda ou venda no comércio.",
                    $"{itemName} is an Agricultural Supply — apply on Farm plots or sell at shops.",
                    $"{itemName} est un Intrant Agricole — utilisez-le sur vos parcelles ou vendez-le.",
                    $"{itemName} ist Agrarbedarf — auf Farmbeeten nutzen oder verkaufen.",
                    $"{itemName} 是农业物资 — 用于农场耕地施肥或在商店出售。",
                    $"{itemName} مستلزم زراعي — استخدمه في أحواض المزرعة أو بِعه في المتاجر.");
            }
            if (string.Equals(def.Id, "item_animal_feed", StringComparison.OrdinalIgnoreCase))
            {
                return Pick(lang,
                    $"{itemName} é um Insumo Pecuário — alimente animais no Celeiro ou venda no comércio.",
                    $"{itemName} é um Insumo Pecuário — alimente animais no Celeiro ou venda no comércio.",
                    $"{itemName} is a Livestock Supply — feed Barn animals or sell at shops.",
                    $"{itemName} est un Intrant d'Élevage — nourrissez les bêtes à l'Étable ou vendez-le.",
                    $"{itemName} ist Viehbedarf — füttere Tiere im Stall oder verkaufe es.",
                    $"{itemName} 是畜牧物资 — 用于喂养畜棚动物或在商店出售。",
                    $"{itemName} مستلزم حيواني — أطعم به حيوانات الحظيرة أو بِعه في المتاجر.");
            }
            if (string.Equals(def.Id, "item_medkit", StringComparison.OrdinalIgnoreCase))
            {
                return Pick(lang,
                    $"{itemName} é um Insumo Pecuário — trate animais doentes no Celeiro da Fazenda.",
                    $"{itemName} é um Insumo Pecuário — trate animais doentes no Celeiro da Fazenda.",
                    $"{itemName} is a Livestock Supply — treat sick animals in the Farm Barn.",
                    $"{itemName} est un Intrant d'Élevage — soignez les animaux malades à l'Étable.",
                    $"{itemName} ist Viehbedarf — behandle kranke Tiere im Farmstall.",
                    $"{itemName} 是畜牧物资 — 用于治疗农场畜棚中的生病动物。",
                    $"{itemName} مستلزم حيواني — عالج به الحيوانات المريضة في حظيرة المزرعة.");
            }
            if (string.Equals(def.Id, "item_warp_fuel", StringComparison.OrdinalIgnoreCase))
            {
                return Pick(lang,
                    $"{itemName} é Combustível de Nave — use no Console da Nave-Mãe para saltos espaciais.",
                    $"{itemName} é Combustível de Nave — use no Console da Nave-Mãe para saltos espaciais.",
                    $"{itemName} is Ship Warp Fuel — use at the Mothership Console for warp jumps.",
                    $"{itemName} est du Carburant de Vaisseau — utilisez-le à la console du Vaisseau-Mère.",
                    $"{itemName} ist Schiffstreibstoff — an der Mutterschiff-Konsole für Warpsprünge nutzen.",
                    $"{itemName} 是飞船跃迁燃料 — 在母舰控制台用于星际跃迁。",
                    $"{itemName} وقود سفينة — استخدمه من لوحة تحكم السفينة الأم للقفز الفضائي.");
            }

            return GetPrimaryUseSummary(def, lang);
        }

        /// <summary>Rótulo do botão de descartar 1 unidade da pilha selecionada.</summary>
        public static string GetDiscardOneLabel(GameLanguage lang) => Pick(lang,
            "Descartar 1x",
            "Descartar 1x",
            "Discard 1x",
            "Jeter 1x",
            "1x verwerfen",
            "丢弃 1 个",
            "تخلص من 1x");

        /// <summary>Rótulo do botão de descartar a pilha inteira selecionada.</summary>
        public static string GetDiscardStackLabel(GameLanguage lang) => Pick(lang,
            "Descartar Pilha",
            "Descartar Pilha",
            "Discard Stack",
            "Jeter la Pile",
            "Stapel verwerfen",
            "丢弃整组",
            "تخلص من الحزمة");

        /// <summary>Texto de confirmação exibido antes de concluir o descarte na Fazenda.</summary>
        public static string GetConfirmDiscardPrompt(GameLanguage lang) => Pick(lang,
            "Confirmar Descarte?",
            "Confirmar Descarte?",
            "Confirm Discard?",
            "Confirmer la Suppression ?",
            "Verwerfen bestätigen?",
            "确认丢弃？",
            "تأكيد التخلص؟");

        /// <summary>Rótulo do botão de confirmar descarte.</summary>
        public static string GetConfirmButtonLabel(GameLanguage lang) => Pick(lang,
            "Confirmar",
            "Confirmar",
            "Confirm",
            "Confirmer",
            "Bestätigen",
            "确认",
            "تأكيد");

        /// <summary>Rótulo do botão de cancelar confirmação de descarte.</summary>
        public static string GetCancelButtonLabel(GameLanguage lang) => Pick(lang,
            "Cancelar",
            "Cancelar",
            "Cancel",
            "Annuler",
            "Abbrechen",
            "取消",
            "إلغاء");

        /// <summary>Mensagem de toast após descartar itens do Inventário da Fazenda.</summary>
        public static string GetDiscardSuccessToast(GameLanguage lang, string itemName, int removedQty)
        {
            string safeName = string.IsNullOrWhiteSpace(itemName) ? "-" : itemName.Trim();
            int safeQty = removedQty < 0 ? 0 : removedQty;
            return Pick(lang,
                $"{safeQty}x {safeName} descartado(s) da Fazenda.",
                $"{safeQty}x {safeName} descartado(s) da Fazenda.",
                $"Discarded {safeQty}x {safeName} from Farm storage.",
                $"{safeQty}x {safeName} jeté(s) de la Ferme.",
                $"{safeQty}x {safeName} aus dem Farminventar verworfen.",
                $"已从农场仓库丢弃 {safeQty} 个 {safeName}。",
                $"تم التخلص من {safeQty}x {safeName} من مخزن المزرعة.");
        }

        // =====================================================================
        // 7. Estado Vazio e Inspetor sem Seleção
        // =====================================================================

        /// <summary>Título do estado vazio quando não há itens na categoria selecionada.</summary>
        public static string GetEmptyStateTitle(GameLanguage lang) => Pick(lang,
            "Nenhum item agrícola nesta categoria",
            "Nenhum item agrícola nesta categoria",
            "No farm items in this category",
            "Aucun objet agricole dans cette catégorie",
            "Keine Farmgegenstände in dieser Kategorie",
            "此分类下暂无农场物品",
            "لا توجد عناصر مزرعة في هذه الفئة");

        /// <summary>Texto explicativo do estado vazio indicando onde obter sementes, colheitas e produtos.</summary>
        public static string GetEmptyStateHint(GameLanguage lang) => Pick(lang,
            "Obtenha sementes, colheitas, insumos e produtos animais explorando Terra Nova, negociando no Comércio, derrotando monstros ou abrindo baús. Tudo fica guardado aqui com 0 kg na mochila.",
            "Obtenha sementes, colheitas, insumos e produtos animais explorando Terra Nova, negociando no Comércio, derrotando monstros ou abrindo baús. Tudo fica guardado aqui com 0 kg na mochila.",
            "Get seeds, crops, supplies, and animal products by exploring Terra Nova, trading at Commerce, defeating monsters, or opening chests. Everything stays here at 0 kg backpack weight.",
            "Obtenez graines, récoltes, intrants et produits animaux en explorant Terra Nova, via le Commerce, les monstres ou les coffres. Tout reste stocké ici avec 0 kg dans le sac.",
            "Erhalte Saatgut, Ernte, Bedarf und Tierprodukte durch Erkundung auf Terra Nova, im Handel, durch Monster oder Truhen. Alles lagert hier mit 0 kg im Rucksack.",
            "通过探索新地球、商业贸易、击败怪物或开启宝箱获取种子、作物、农资与畜牧产物。所有物品都存放在此处，背包负重为 0 kg。",
            "احصل على البذور والمحاصيل والمستلزمات والمنتجات الحيوانية عبر استكشاف تيرا نوفا، والتجارة، وهزيمة الوحوش، وفتح الصناديق. يُحفظ كل شيء هنا بوزن 0 kg في الحقيبة.");

        /// <summary>Título exibido no inspetor quando nenhum item agrícola está selecionado.</summary>
        public static string GetNoSelectionTitle(GameLanguage lang) => Pick(lang,
            "Inspetor da Fazenda",
            "Inspetor da Fazenda",
            "Farm Inspector",
            "Inspecteur de la Ferme",
            "Farminspektor",
            "农场物品详情",
            "فاحص المزرعة");

        /// <summary>Instrução exibida no inspetor quando nenhum item agrícola está selecionado.</summary>
        public static string GetNoSelectionHint(GameLanguage lang) => Pick(lang,
            "Selecione qualquer semente, colheita, produto animal ou insumo na grade ao lado para ver detalhes e ações.",
            "Selecione qualquer semente, colheita, produto animal ou insumo na grade ao lado para ver detalhes e ações.",
            "Select any seed, crop, animal product, or supply on the left grid to inspect details and actions.",
            "Sélectionnez une graine, récolte, produit animal ou intrant dans la grille pour voir les détails.",
            "Wähle links Saatgut, Ernte, Tierprodukt oder Bedarf aus, um Details und Aktionen anzuzeigen.",
            "在左侧列表中选择任意种子、作物、畜牧产物或农资以查看详情与操作。",
            "اختر أي بذور أو محصول أو منتج حيواني أو مستلزم من الشبكة لعرض التفاصيل والإجراءات.");
    }
}
