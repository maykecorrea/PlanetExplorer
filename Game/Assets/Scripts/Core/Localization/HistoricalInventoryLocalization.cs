using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core.Localization
{
    /// <summary>
    /// Catálogo completo de localização nos 7 idiomas oficiais (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>,
    /// <see cref="GameLanguage.EN"/>, <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>,
    /// <see cref="GameLanguage.CH"/>, <see cref="GameLanguage.AR"/>) para o compartimento exclusivo de Itens Históricos
    /// e Relíquias (peso zero / zero espaços na mochila e proteção permanente contra venda ou descarte).
    /// 100% C# 9.0 puro em <c>PlanetDiscover.Core.Localization</c> (sem dependências externas, zero emojis/glifos
    /// proibidos e zero Arabic Presentation Forms).
    /// </summary>
    public static class HistoricalInventoryLocalization
    {
        /// <summary>Ordem canônica das 5 sub-abas de categoria do Inventário Histórico.</summary>
        public static readonly IReadOnlyList<HistoricalInventoryCategoryFilter> AllHistoricalCategories = new[]
        {
            HistoricalInventoryCategoryFilter.All,
            HistoricalInventoryCategoryFilter.Crystals,
            HistoricalInventoryCategoryFilter.KeysAndRelics,
            HistoricalInventoryCategoryFilter.Equipment,
            HistoricalInventoryCategoryFilter.Fragments
        };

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
        // 1. Botão do Compartimento na Faixa Superior & Chip de Status
        // =====================================================================

        /// <summary>Rótulo curto da aba do compartimento exclusivo de Itens Históricos.</summary>
        public static string GetHistoricalCompartmentLabel(GameLanguage lang) => Pick(lang,
            "HISTÓRICOS",
            "HISTÓRICOS",
            "HISTORICAL",
            "HISTORIQUES",
            "HISTORISCH",
            "历史遗物",
            "تاريخية");

        /// <summary>Subtítulo compacto do compartimento indicando quantidade e peso zero na mochila.</summary>
        public static string GetHistoricalCompartmentSubtitle(GameLanguage lang, int itemCount)
        {
            int safe = Math.Max(0, itemCount);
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

        /// <summary>Tooltip explicativo do compartimento exclusivo de Itens Históricos.</summary>
        public static string GetHistoricalCompartmentTooltip(GameLanguage lang) => Pick(lang,
            "Inventário exclusivo de cristais, chaves, relíquias, fragmentos e itens únicos da história (0 kg · 0 espaços na mochila)",
            "Inventário exclusivo de cristais, chaves, relíquias, fragmentos e itens únicos da história (0 kg · 0 espaços na mochila)",
            "Exclusive inventory for story crystals, keys, relics, fragments, and unique historical gear (0 kg · 0 bag slots)",
            "Inventaire exclusif pour les cristaux, clés, reliques, fragments et équipements historiques de l'histoire (0 kg · 0 empl. dans le sac)",
            "Exklusives Inventar für Story-Kristalle, Schlüssel, Relikte, Fragmente und einzigartige historische Ausrüstung (0 kg · 0 Taschenplätze)",
            "专属历史遗物仓库：存放剧情水晶、钥匙、圣物、碎片与唯一剧情装备（0 kg · 不占背包格）",
            "مخزن حصري لبلورات القصة والمفاتيح والآثار والشظايا والعتاد التاريخي الفريد (0 kg · 0 خانات في الحقيبة)");

        /// <summary>Selo de status exibido à direita na faixa de compartimentos no modo Históricos.</summary>
        public static string GetHistoricalStatusChipLabel(GameLanguage lang) => Pick(lang,
            "Exclusivo de História · 0 kg · 0 espaços",
            "Exclusivo de História · 0 kg · 0 espaços",
            "Story Exclusive · 0 kg · 0 slots",
            "Exclusif Histoire · 0 kg · 0 empl.",
            "Story-Exklusiv · 0 kg · 0 Plätze",
            "剧情专属 · 0 kg · 0 格",
            "حصري للقصة · 0 kg · 0 خانات");

        // =====================================================================
        // 2. Selos de Peso Zero / Espaço Zero em Tooltips e Cartões
        // =====================================================================

        /// <summary>Sufixo de metadados de tooltip indicando 0,0 kg e 0 espaços na mochila.</summary>
        public static string GetTooltipMetaWeightSpaceSuffix(GameLanguage lang) => Pick(lang,
            "0,0 kg · 0 espaços",
            "0,0 kg · 0 espaços",
            "0.0 kg · 0 slots",
            "0,0 kg · 0 empl.",
            "0,0 kg · 0 Plätze",
            "0.0 kg · 0 格",
            "0.0 كجم · 0 خانات");

        /// <summary>Selo compacto destacando peso zero e zero espaços na mochila.</summary>
        public static string GetZeroWeightZeroSpaceBadge(GameLanguage lang) => Pick(lang,
            "0 kg · 0 espaços",
            "0 kg · 0 espaços",
            "0 kg · 0 slots",
            "0 kg · 0 empl.",
            "0 kg · 0 Plätze",
            "0 kg · 0 格",
            "0 كجم · 0 خانات");

        // =====================================================================
        // 3. Sub-Abas de Categoria (HistoricalInventoryCategoryFilter)
        // =====================================================================

        /// <summary>Rótulo da sub-aba de filtro do Inventário Histórico.</summary>
        public static string GetHistoricalCategoryLabel(GameLanguage lang, HistoricalInventoryCategoryFilter filter)
        {
            switch (filter)
            {
                case HistoricalInventoryCategoryFilter.Crystals:
                    return Pick(lang, "CRISTAIS", "CRISTAIS", "CRYSTALS", "CRISTAUX", "KRISTALLE", "水晶", "البلورات");
                case HistoricalInventoryCategoryFilter.KeysAndRelics:
                    return Pick(lang, "CHAVES & RELÍQUIAS", "CHAVES & RELÍQUIAS", "KEYS & RELICS", "CLÉS & RELIQUES", "SCHLÜSSEL & RELIKTE", "钥匙与圣物", "المفاتيح والآثار");
                case HistoricalInventoryCategoryFilter.Equipment:
                    return Pick(lang, "EQUIPAMENTOS", "EQUIPAMENTOS", "EQUIPMENT", "ÉQUIPEMENTS", "AUSRÜSTUNG", "装备", "العتاد");
                case HistoricalInventoryCategoryFilter.Fragments:
                    return Pick(lang, "FRAGMENTOS", "FRAGMENTOS", "FRAGMENTS", "FRAGMENTS", "FRAGMENTE", "碎片", "الشظايا");
                case HistoricalInventoryCategoryFilter.All:
                default:
                    return Pick(lang, "TODOS", "TODOS", "ALL", "TOUT", "ALLE", "全部", "الكل");
            }
        }

        // =====================================================================
        // 4. Cabeçalho e Pílulas de Telemetria da Visão Histórica
        // =====================================================================

        /// <summary>Título principal do banner do Inventário Histórico.</summary>
        public static string GetHistoricalHeaderTitle(GameLanguage lang) => Pick(lang,
            "INVENTÁRIO HISTÓRICO",
            "INVENTÁRIO HISTÓRICO",
            "HISTORICAL INVENTORY",
            "INVENTAIRE HISTORIQUE",
            "HISTORISCHES INVENTAR",
            "历史遗物仓库",
            "المخزن التاريخي");

        /// <summary>Subtítulo descritivo do banner do Inventário Histórico.</summary>
        public static string GetHistoricalHeaderSubtitle(GameLanguage lang) => Pick(lang,
            "Cristais do Destino, chaves, relíquias, fragmentos e equipamentos únicos guardados à parte da mochila, sem peso, sem consumo de espaços e protegidos contra venda ou descarte.",
            "Cristais do Destino, chaves, relíquias, fragmentos e equipamentos únicos guardados à parte da mochila, sem peso, sem consumo de espaços e protegidos contra venda ou descarte.",
            "Destiny Crystals, keys, relics, fragments, and unique story gear stored apart from your backpack with zero weight, zero slot cost, and permanent protection.",
            "Cristaux du Destin, clés, reliques, fragments et équipements historiques conservés hors du sac à dos, sans poids ni emplacement, et protégés contre la vente ou la suppression.",
            "Schicksalskristalle, Schlüssel, Relikte, Fragmente und einzigartige Story-Ausrüstung getrennt vom Rucksack, ohne Gewicht, ohne Platzverbrauch und unveräußerlich geschützt.",
            "命运水晶、钥匙、圣物、碎片与剧情唯一装备独立存放于此，不占负重与背包格，且永久受保护不可出售或丢弃。",
            "تُحفظ بلورات القدر والمفاتيح والآثار والشظايا والعتاد القصصي الفريد بشكل مستقل عن الحقيبة، دون وزن أو استهلاك خانات وبحماية دائمة ضد البيع أو التخلص.");

        /// <summary>Pílula de contagem de itens únicos e unidades totais no compartimento Histórico.</summary>
        public static string GetTelemetryCountPill(GameLanguage lang, int distinctCount, int totalQty)
        {
            int safeDistinct = Math.Max(0, distinctCount);
            int safeTotal = Math.Max(0, totalQty);
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return safeDistinct == 1 ? $"1 item · {safeTotal} un." : $"{safeDistinct} itens · {safeTotal} un.";
                case GameLanguage.EN:
                    return safeDistinct == 1 ? $"1 item · {safeTotal} pcs" : $"{safeDistinct} items · {safeTotal} pcs";
                case GameLanguage.FR:
                    return safeDistinct == 1 ? $"1 objet · {safeTotal} u." : $"{safeDistinct} objets · {safeTotal} u.";
                case GameLanguage.AL:
                    return safeDistinct == 1 ? $"1 Objekt · {safeTotal} Stk." : $"{safeDistinct} Objekte · {safeTotal} Stk.";
                case GameLanguage.CH:
                    return $"{safeDistinct} 种遗物 · 共 {safeTotal} 件";
                case GameLanguage.AR:
                    return $"{safeDistinct} عنصر · {safeTotal} وحدة";
                default:
                    return safeDistinct == 1 ? $"1 item · {safeTotal} un." : $"{safeDistinct} itens · {safeTotal} un.";
            }
        }

        /// <summary>Pílula de telemetria confirmando peso zero na mochila.</summary>
        public static string GetTelemetryWeightPill(GameLanguage lang) => Pick(lang,
            "0 kg na mochila",
            "0 kg na mochila",
            "0 kg in backpack",
            "0 kg dans le sac",
            "0 kg im Rucksack",
            "背包负重 0 kg",
            "0 kg في الحقيبة");

        /// <summary>Pílula de telemetria confirmando consumo zero de espaços na mochila.</summary>
        public static string GetTelemetrySpacePill(GameLanguage lang) => Pick(lang,
            "0 espaços na mochila",
            "0 espaços na mochila",
            "0 backpack slots",
            "0 empl. dans le sac",
            "0 Plätze im Rucksack",
            "占用背包 0 格",
            "0 خانات في الحقيبة");

        /// <summary>Pílula de telemetria indicando proteção permanente contra venda e descarte.</summary>
        public static string GetTelemetryProtectionPill(GameLanguage lang) => Pick(lang,
            "Proteção Inalienável",
            "Proteção Inalienável",
            "Soulbound Protection",
            "Protection Inaliénable",
            "Unveräußerlich Geschützt",
            "永久保护 · 不可丢弃",
            "حماية دائمة · غير قابل للتخلي");

        // =====================================================================
        // 5. Inspetor Lateral, Ações e Estado Vazio
        // =====================================================================

        /// <summary>Título da seção de peso e espaço no inspetor histórico.</summary>
        public static string GetInspectorSectionWeightSpaceTitle(GameLanguage lang) => Pick(lang,
            "PESO E ESPAÇO",
            "PESO E ESPAÇO",
            "WEIGHT & SLOTS",
            "POIDS ET EMPLACEMENTS",
            "GEWICHT & PLÄTZE",
            "负重与空间",
            "الوزن والخانات");

        /// <summary>Linha descritiva de peso e espaço zero no inspetor histórico.</summary>
        public static string GetInspectorWeightSpaceLine(GameLanguage lang) => Pick(lang,
            "Item Histórico · 0,0 kg · 0 espaços na mochila",
            "Item Histórico · 0,0 kg · 0 espaços na mochila",
            "Historical Item · 0.0 kg · 0 backpack slots",
            "Objet Historique · 0,0 kg · 0 empl. dans le sac",
            "Historischer Gegenstand · 0,0 kg · 0 Plätze im Rucksack",
            "历史遗物 · 0.0 kg · 占用背包 0 格",
            "عنصر تاريخي · 0.0 كجم · 0 خانات في الحقيبة");

        /// <summary>Título da seção de efeitos e papel narrativo no inspetor histórico.</summary>
        public static string GetInspectorEffectsTitle(GameLanguage lang) => Pick(lang,
            "EFEITOS E PAPEL NA HISTÓRIA",
            "EFEITOS E PAPEL NA HISTÓRIA",
            "EFFECTS & STORY ROLE",
            "EFFETS ET RÔLE DANS L'HISTOIRE",
            "EFFEKTE & STORY-ROLLE",
            "效果与剧情作用",
            "التأثيرات والدور في القصة");

        /// <summary>Título da seção de proteção inalienável e armazenamento exclusivo.</summary>
        public static string GetInspectorProtectionTitle(GameLanguage lang) => Pick(lang,
            "PROTEÇÃO E ARMAZENAMENTO",
            "PROTEÇÃO E ARMAZENAMENTO",
            "PROTECTION & STORAGE",
            "PROTECTION ET STOCKAGE",
            "SCHUTZ & LAGERUNG",
            "保护与存储",
            "الحماية والتخزين");

        /// <summary>Rótulo da linha de origem narrativa no inspetor histórico.</summary>
        public static string GetInspectorStoryOriginLabel(GameLanguage lang) => Pick(lang,
            "Origem na História",
            "Origem na História",
            "Story Origin",
            "Origine dans l'Histoire",
            "Story-Herkunft",
            "剧情来源",
            "الأصل في القصة");

        /// <summary>Rótulo do botão de equipar equipamento histórico no herói selecionado.</summary>
        public static string GetEquipActionLabel(GameLanguage lang, bool alreadyEquipped) => alreadyEquipped
            ? Pick(lang, "✓ EQUIPADO", "✓ EQUIPADO", "✓ EQUIPPED", "✓ ÉQUIPÉ", "✓ AUSGERÜSTET", "✓ 已装备", "✓ مجهز")
            : Pick(lang, "EQUIPAR", "EQUIPAR", "EQUIP", "ÉQUIPER", "AUSRÜSTEN", "装备", "تجهيز");

        /// <summary>Rótulo do botão que abre o painel de engastes da Espada do Destino.</summary>
        public static string GetOpenDestinySocketsActionLabel(GameLanguage lang) => Pick(lang,
            "ENCAIXAR NA ESPADA DO DESTINO",
            "ENCAIXAR NA ESPADA DO DESTINO",
            "SOCKET IN SWORD OF DESTINY",
            "SERTIR DANS L'ÉPÉE DU DESTIN",
            "IN SCHWERT DES SCHICKSALS EINSETZEN",
            "镶嵌至命运之剑",
            "تركيب في سيف القدر");

        /// <summary>Título exibido quando não há itens históricos na categoria selecionada.</summary>
        public static string GetEmptyStateTitle(GameLanguage lang) => Pick(lang,
            "Nenhum item histórico nesta categoria",
            "Nenhum item histórico nesta categoria",
            "No historical items in this category",
            "Aucun objet historique dans cette catégorie",
            "Keine historischen Gegenstände in dieser Kategorie",
            "此分类下暂无历史遗物",
            "لا توجد عناصر تاريخية في هذه الفئة");

        /// <summary>Texto explicativo exibido no estado vazio do Inventário Histórico.</summary>
        public static string GetEmptyStateBody(GameLanguage lang) => Pick(lang,
            "Cristais do Destino, chaves ancestrais, relíquias, fragmentos e equipamentos únicos da história aparecem aqui automaticamente ao avançar na campanha, com 0 kg e 0 espaços na mochila.",
            "Cristais do Destino, chaves ancestrais, relíquias, fragmentos e equipamentos únicos da história aparecem aqui automaticamente ao avançar na campanha, com 0 kg e 0 espaços na mochila.",
            "Destiny Crystals, ancient keys, relics, fragments, and unique story gear appear here automatically as you progress through the campaign, with 0 kg weight and 0 backpack slots.",
            "Les Cristaux du Destin, clés anciennes, reliques, fragments et équipements historiques apparaissent ici automatiquement au fil de la campagne, avec 0 kg et 0 emplacement dans le sac.",
            "Schicksalskristalle, uralte Schlüssel, Relikte, Fragmente und einzigartige Story-Ausrüstung erscheinen hier automatisch im Kampagnenverlauf — mit 0 kg Gewicht und 0 Taschenplätzen.",
            "命运水晶、远古钥匙、圣物、碎片与剧情唯一装备会在推进战役时自动收纳于此，占用背包 0 kg 负重与 0 个格位。",
            "تظهر بلورات القدر والمفاتيح القديمة والآثار والشظايا والعتاد القصصي الفريد هنا تلقائياً مع تقدمك في الحملة، بوزن 0 kg ودون استهلاك أي خانة في الحقيبة.");

        // =====================================================================
        // 6. Selos, Menu de Contexto, Pílulas de Atributos e Categorias
        // =====================================================================

        /// <summary>Prefixo compacto do selo de bloqueio contra venda e descarte.</summary>
        public static string GetHistoricalSealLockTag(GameLanguage lang) => Pick(lang,
            "[BLOQ]",
            "[BLOQ]",
            "[LOCKED]",
            "[VERR.]",
            "[GESP.]",
            "[锁定]",
            "[مقفل]");

        /// <summary>Rótulo curto de quantidade no menu de contexto de itens.</summary>
        public static string FormatContextMenuQtyLabel(GameLanguage lang) => Pick(lang,
            "Qtd",
            "Qtd",
            "Qty",
            "Qté",
            "Anz",
            "数量",
            "الكمية");

        /// <summary>Rótulo curto localizado de atributo para pílulas de equipamento nos 7 idiomas.</summary>
        public static string GetStatPillShortLabel(string statCode, GameLanguage lang)
        {
            string code = string.IsNullOrWhiteSpace(statCode)
                ? string.Empty
                : statCode.Trim().ToUpperInvariant();

            switch (code)
            {
                case "ATK":
                case "ATQ":
                    return Pick(lang, "ATQ", "ATQ", "ATK", "ATQ", "ANG", "攻击", "هجوم");
                case "MAG":
                    return Pick(lang, "MAG", "MAG", "MAG", "MAG", "MAG", "魔攻", "سحر");
                case "DEF":
                    return Pick(lang, "DEF", "DEF", "DEF", "DÉF", "VER", "防御", "دفاع");
                case "MDEF":
                case "M.DEF":
                case "M_DEF":
                case "DEF.M":
                    return Pick(lang, "DEF.M", "DEF.M", "M.DEF", "DÉF.M", "M.VER", "魔防", "د.سحري");
                case "CRIT":
                case "CRÍT":
                    return Pick(lang, "CRÍT", "CRÍT", "CRIT", "CRIT", "KRIT", "暴击", "حاسم");
                case "SPD":
                case "VEL":
                case "SPEED":
                    return Pick(lang, "VEL", "VEL", "SPD", "VIT", "TEMPO", "速度", "سرعة");
                case "STR":
                case "FOR":
                    return Pick(lang, "FOR", "FOR", "STR", "FOR", "STK", "力量", "قوة");
                case "INT":
                    return Pick(lang, "INT", "INT", "INT", "INT", "INT", "智力", "ذكاء");
                case "DEX":
                case "DES":
                    return Pick(lang, "DES", "DES", "DEX", "DEX", "GES", "敏捷", "براعة");
                case "VIT":
                case "STA":
                    return Pick(lang, "VIT", "VIT", "VIT", "VIG", "AUS", "体质", "حيوية");
                case "HIT":
                case "ACERTO":
                    return Pick(lang, "ACERTO", "ACERTO", "HIT", "PRÉC.", "TREFF.", "命中", "دقة");
                case "HP":
                    return Pick(lang, "HP", "HP", "HP", "PV", "LP", "生命", "صحة");
                case "MP":
                    return Pick(lang, "MP", "MP", "MP", "PM", "MP", "法力", "مانا");
                case "ASPD":
                case "ATK_SPD":
                case "VEL.ATQ":
                    return Pick(lang, "VEL.ATQ", "VEL.ATQ", "ATK SPD", "VIT.ATQ", "ANG.GSW", "攻速", "سرعة هجوم");
                case "DEBUFF_RES":
                case "DEBUFFRES":
                    return Pick(lang, "RES.DEBUFF", "RES.DEBUFF", "DEBUFF RES", "RÉS.MALUS", "DEBUFF-RES", "减益抗性", "مقاومة اللعنات");
                case "ELEM_RES":
                case "ELEMRES":
                    return Pick(lang, "RES.ELEM", "RES.ELEM", "ELEM RES", "RÉS.ÉLÉM", "ELEM-RES", "元素抗性", "مقاومة عناصر");
                default:
                    return string.IsNullOrEmpty(code)
                        ? Pick(lang, "ATR", "ATR", "STAT", "ATTR", "WERT", "属性", "سمة")
                        : code;
            }
        }

        private static string GetBeverageKindLocalizedLabel(BeverageKind kind, GameLanguage lang)
        {
            switch (kind)
            {
                case BeverageKind.PureWater:
                    return Pick(lang, "Água & Isotônico", "Água & Isotónico", "Pure Water / Isotonic", "Eau & Isotonique", "Wasser & Isotonik", "纯净水 / 等渗饮品", "ماء ومشروب متوازن");
                case BeverageKind.NaturalJuice:
                    return Pick(lang, "Suco & Vitamina", "Sumo & Vitamina", "Juice / Cosmic Dairy", "Jus & Smoothie", "Saft & Milchdrink", "果汁 / 宇宙乳饮", "عصير ومخفوق");
                case BeverageKind.StimulantBrew:
                    return Pick(lang, "Café & Energético", "Café & Energético", "Stimulant Brew", "Café & Énergisant", "Kaffee & Wachmacher", "提神咖啡饮", "قهوة ومشروب طاقة");
                case BeverageKind.ArcaneInfusion:
                    return Pick(lang, "Infusão Arcana", "Infusão Arcana", "Arcane Infusion", "Infusion Arcanique", "Arkaner Aufguss", "奥术灵茶", "نقيع غامض");
                case BeverageKind.TavernElixir:
                    return Pick(lang, "Bebida de Taverna", "Bebida de Taberna", "Cosmic Tavern Brew", "Breuvage de Taverne", "Tavernengebräu", "酒馆特酿", "مشروب الحانة");
                default:
                    return Pick(lang, "Bebida", "Bebida", "Beverage", "Boisson", "Getränk", "饮品", "مشروب");
            }
        }

        private static bool HasIdOrNameToken(ItemDefinition def, params string[] tokens)
        {
            if (def == null || tokens == null) return false;
            string id = string.IsNullOrEmpty(def.Id) ? string.Empty : def.Id.ToLowerInvariant();
            string name = string.IsNullOrEmpty(def.Name) ? string.Empty : def.Name.ToLowerInvariant();
            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i];
                if (id.Contains(tok) || name.Contains(tok))
                    return true;
            }
            return false;
        }

        /// <summary>Formata a categoria ou tipo de equipamento do item em idioma puro nos 7 idiomas oficiais.</summary>
        public static string FormatEquipmentCategoryLabel(ItemDefinition def, GameLanguage lang)
        {
            if (def == null)
                return Pick(lang, "Item", "Item", "Item", "Objet", "Gegenstand", "物品", "عنصر");

            string id = string.IsNullOrWhiteSpace(def.Id)
                ? string.Empty
                : def.Id.Trim().ToLowerInvariant();

            if (DestinyCrystalGems.IsDestinyCrystal(id))
                return Pick(lang, "Cristal do Destino", "Cristal do Destino", "Destiny Crystal", "Cristal du Destin", "Schicksalskristall", "命运水晶", "بلورة القدر");

            if (id.StartsWith("key_", StringComparison.Ordinal))
                return Pick(lang, "Chave de História", "Chave de História", "Story Key", "Clé d'Histoire", "Story-Schlüssel", "剧情钥匙", "مفتاح القصة");

            if (id.StartsWith("frag_", StringComparison.Ordinal))
                return Pick(lang, "Fragmento do Destino", "Fragmento do Destino", "Destiny Fragment", "Fragment du Destin", "Schicksalsfragment", "命运碎片", "شظية القدر");

            if (GemSocketManager.IsGem(def))
                return Pick(lang, "Gema de Encaixe", "Gema de Encaixe", "Socket Gem", "Gemme à sertir", "Sockel-Edelstein", "镶嵌宝石", "جوهرة للتركيب");

            if (EquipmentManager.IsOneHandWeapon(def))
                return Pick(lang, "Arma 1 Mão (Dir. / Esq.)", "Arma 1 Mão (Dir. / Esq.)", "1H Weapon (R / L)", "Arme 1 Main (D / G)", "Einhandwaffe (R / L)", "单手武器（右 / 左）", "سلاح بيد واحدة (يمين / يسار)");

            if (def.EquipSlot == EquipmentSlot.Weapon)
            {
                if (EquipmentManager.OccupiesBothHands(def))
                    return Pick(lang, "Arma 2 Mãos", "Arma 2 Mãos", "2H Weapon", "Arme 2 Mains", "Zweihandwaffe", "双手武器", "سلاح بكلتا اليدين");

                return Pick(lang, "Arma Principal", "Arma Principal", "Main Weapon", "Arme Principale", "Hauptwaffe", "主手武器", "السلاح الرئيسي");
            }

            if (def.EquipSlot == EquipmentSlot.Shield)
            {
                if (EquipmentManager.IsTwoHandedItem(def))
                    return Pick(lang, "Escudo 2 Mãos", "Escudo 2 Mãos", "2H Shield", "Bouclier 2 Mains", "Zweihandschild", "双手盾牌", "درع بكلتا اليدين");

                return Pick(lang, "Escudo / Mão Sec.", "Escudo / Mão Sec.", "Shield / Off-Hand", "Bouclier / Main Sec.", "Schild / Nebenhand", "盾牌 / 副手", "درع / يد ثانوية");
            }

            switch (def.EquipSlot)
            {
                case EquipmentSlot.Armor:
                    return Pick(lang, "Armadura (Corpo)", "Armadura (Corpo)", "Armor (Body)", "Armure (Torse)", "Rüstung (Brust)", "护甲（身体）", "درع (الجسم)");
                case EquipmentSlot.Forearm:
                    return Pick(lang, "Armadura (Antebraço)", "Armadura (Antebraço)", "Armor (Forearm)", "Armure (Avant-bras)", "Rüstung (Unterarm)", "护甲（前臂）", "درع (الساعد)");
                case EquipmentSlot.Arm:
                    return Pick(lang, "Armadura (Braço)", "Armadura (Braço)", "Armor (Arm)", "Armure (Bras)", "Rüstung (Arm)", "护甲（手臂）", "درع (الذراع)");
                case EquipmentSlot.LegShinKnee:
                    return Pick(lang, "Armadura (Pernas)", "Armadura (Pernas)", "Armor (Legs)", "Armure (Jambes)", "Rüstung (Beine)", "护甲（腿部）", "درع (الساقين)");
                case EquipmentSlot.Feet:
                    return Pick(lang, "Armadura (Botas / Pés)", "Armadura (Botas / Pés)", "Armor (Boots / Feet)", "Armure (Bottes / Pieds)", "Rüstung (Stiefel / Füße)", "护甲（靴子 / 足部）", "درع (الأحذية)");
                case EquipmentSlot.Headpiece:
                    return Pick(lang, "Acessório (Cabeça / Elmo)", "Acessório (Cabeça / Elmo)", "Accessory (Head / Helmet)", "Accessoire (Tête / Casque)", "Accessoire (Kopf / Helm)", "饰品（头部 / 头盔）", "إكسسوار (الرأس / خوذة)");
                case EquipmentSlot.Gloves:
                    return Pick(lang, "Armadura (Luvas / Manoplas)", "Armadura (Luvas / Manoplas)", "Armor (Gloves / Gauntlets)", "Armure (Gants / Gantelets)", "Rüstung (Handschuhe)", "护甲（手套 / 护手）", "درع (القفازات)");
                case EquipmentSlot.Ring:
                    return Pick(lang, "Acessório (Anel 1)", "Acessório (Anel 1)", "Accessory (Ring 1)", "Accessoire (Anneau 1)", "Accessoire (Ring 1)", "饰品（戒指 1）", "إكسسوار (الخاتم 1)");
                case EquipmentSlot.Ring2:
                    return Pick(lang, "Acessório (Anel 2)", "Acessório (Anel 2)", "Accessory (Ring 2)", "Accessoire (Anneau 2)", "Accessoire (Ring 2)", "饰品（戒指 2）", "إكسسوار (الخاتم 2)");
                case EquipmentSlot.Necklace:
                    if (HasIdOrNameToken(def, "amu_", "amuleto", "amulet"))
                        return Pick(lang, "Acessório (Amuleto)", "Acessório (Amuleto)", "Accessory (Amulet)", "Accessoire (Amulette)", "Accessoire (Amulett)", "饰品（护符）", "إكسسوار (تميمة)");
                    return Pick(lang, "Acessório (Colar)", "Acessório (Colar)", "Accessory (Necklace)", "Accessoire (Collier)", "Accessoire (Halskette)", "饰品（项链）", "إكسسوار (قلادة)");
                case EquipmentSlot.Accessory:
                    if (HasIdOrNameToken(def, "_wing", "wings", "_asa", "asas"))
                        return Pick(lang, "Acessório (Asas)", "Acessório (Asas)", "Accessory (Wings)", "Accessoire (Ailes)", "Accessoire (Flügel)", "饰品（羽翼）", "إكسسوار (أجنحة)");
                    if (HasIdOrNameToken(def, "amu_", "amuleto", "amulet"))
                        return Pick(lang, "Acessório (Amuleto)", "Acessório (Amuleto)", "Accessory (Amulet)", "Accessoire (Amulette)", "Accessoire (Amulett)", "饰品（护符）", "إكسسوار (تميمة)");
                    return Pick(lang, "Acessório", "Acessório", "Accessory", "Accessoire", "Accessoire", "饰品", "إكسسوار");
                case EquipmentSlot.HiddenWeapon:
                    return Pick(lang, "Acessório (Arma Oculta)", "Acessório (Arma Oculta)", "Accessory (Hidden Weapon)", "Accessoire (Arme Cachée)", "Accessoire (Versteckte Waffe)", "饰品（暗器）", "إكسسوار (سلاح خفي)");
                case EquipmentSlot.Pet:
                    return Pick(lang, "Pet Companheiro", "Pet Companheiro", "Companion Pet", "Familier Compagnon", "Begleiter-Haustier", "伙伴宠物", "مرافق أليف");
                case EquipmentSlot.Backpack:
                    return Pick(lang, "Mochila de Cura", "Mochila de Cura", "Healing Backpack", "Sac de Soins", "Heilrucksack", "医疗背包", "حقيبة علاج");
                case EquipmentSlot.ShipWeapon:
                    return Pick(lang, "Arma da Nave", "Arma da Nave", "Ship Weapon", "Arme de Vaisseau", "Schiffswaffe", "飞船武器", "سلاح السفينة");
                case EquipmentSlot.ShipArmor:
                    return Pick(lang, "Blindagem da Nave", "Blindagem da Nave", "Ship Shielding", "Blindage de Vaisseau", "Schiffspanzerung", "飞船护盾", "درع السفينة");
                case EquipmentSlot.ShipModule:
                    return Pick(lang, "Módulo da Nave", "Módulo da Nave", "Ship Module", "Module de Vaisseau", "Schiffsmodul", "飞船模块", "وحدة السفينة");
                case EquipmentSlot.ShipRegenAi:
                    return Pick(lang, "IA Regenerativa da Nave", "IA Regenerativa da Nave", "Ship Regen AI", "IA Régén. de Vaisseau", "Regenerations-KI", "飞船再生AI", "ذكاء تجديد السفينة");
            }

            if (HasIdOrNameToken(def, "tool_", "ferramenta", "picareta", "pickaxe", "enxada", "regador"))
                return Pick(lang, "Ferramenta", "Ferramenta", "Tool", "Outil", "Werkzeug", "工具", "أداة");

            if (def.IsHistorical || id.StartsWith("relic_", StringComparison.Ordinal))
                return Pick(lang, "Relíquia Histórica", "Relíquia Histórica", "Historical Relic", "Relique Historique", "Historisches Relikt", "历史圣物", "أثر تاريخي");

            if (InventorySystem.IsFarmSupplyConsumable(id) || InventorySystem.IsShipFuelItem(id))
                return FarmInventoryLocalization.GetItemCategoryLabel(def, lang);

            switch (def.Category)
            {
                case ItemCategory.Consumable:
                    return PotionBuffSystem.IsBuffPotion(id)
                        ? Pick(lang, "Elixir / Poção de Buff", "Elixir / Poção de Buff", "Elixir / Buff Potion", "Élixir / Potion de Buff", "Elixier / Buff-Trank", "灵药 / 增益药水", "إكسير / جرعة تعزيز")
                        : Pick(lang, "Poção / Consumível", "Poção / Consumível", "Potion / Consumable", "Potion / Consommable", "Trank / Verbrauchsgut", "药水 / 消耗品", "جرعة / مستهلك");
                case ItemCategory.Food:
                    if (def.IsDrink)
                    {
                        if (def.IsSpecialFood)
                            return Pick(lang, "Bebida Especial", "Bebida Especial", "Special Drink", "Boisson Spéciale", "Spezialgetränk", "特制饮品", "مشروب خاص");

                        string kindLabel = GetBeverageKindLocalizedLabel(def.BeverageKind, lang);
                        return Pick(lang,
                            $"Bebida ({kindLabel})",
                            $"Bebida ({kindLabel})",
                            $"Drink ({kindLabel})",
                            $"Boisson ({kindLabel})",
                            $"Getränk ({kindLabel})",
                            $"饮品（{kindLabel}）",
                            $"مشروب ({kindLabel})");
                    }
                    return def.IsSpecialFood
                        ? Pick(lang, "Refeição Especial", "Refeição Especial", "Special Meal", "Repas Spécial", "Spezialmahlzeit", "特制餐点", "وجبة خاصة")
                        : Pick(lang, "Alimento", "Alimento", "Food", "Nourriture", "Nahrung", "食物", "طعام");
                case ItemCategory.Seed:
                    return FarmInventoryLocalization.GetSeedCategoryLabel(lang);
                case ItemCategory.Crop:
                    return FarmInventoryLocalization.GetCropCategoryLabel(lang);
                case ItemCategory.AnimalProduct:
                    return FarmInventoryLocalization.GetAnimalProductCategoryLabel(lang);
                case ItemCategory.Ore:
                    return Pick(lang, "Minério / Metal", "Minério / Metal", "Ore / Metal", "Minerai / Métal", "Erz / Metall", "矿石 / 金属", "خام / معدن");
                case ItemCategory.MonsterDrop:
                    return Pick(lang, "Espólio de Monstro", "Espólio de Monstro", "Monster Drop", "Butin de Monstre", "Monsterbeute", "怪物战利品", "غنيمة وحش");
                case ItemCategory.ShipPart:
                    return Pick(lang, "Componente de Nave", "Componente de Nave", "Ship Component", "Composant de Vaisseau", "Schiffskomponente", "飞船部件", "مكون سفينة");
                case ItemCategory.Equipment:
                    return Pick(lang, "Equipamento", "Equipamento", "Equipment", "Équipement", "Ausrüstung", "装备", "عتاد");
                default:
                    return Pick(lang, "Recurso", "Recurso", "Resource", "Ressource", "Ressource", "资源", "مورد");
            }
        }

        // =====================================================================
        // 7. Origem Narrativa, Nomes, Descrições & Efeitos dos 25 Itens
        // =====================================================================

        private static string GetCrystalWorldNameLocalized(int fragmentNumber, GameLanguage lang)
        {
            switch (fragmentNumber)
            {
                case 1: return Pick(lang, "Khar-Dûn", "Khar-Dûn", "Khar-Dûn", "Khar-Dûn", "Khar-Dûn", "卡尔敦", "خار-دون");
                case 2: return Pick(lang, "Vael-Mora", "Vael-Mora", "Vael-Mora", "Vael-Mora", "Vael-Mora", "瓦尔莫拉", "فال مورا");
                case 3: return Pick(lang, "Ferrum-IX", "Ferrum-IX", "Ferrum-IX", "Ferrum-IX", "Ferrum-IX", "铁星IX", "فيروم-9");
                case 4: return Pick(lang, "Nó-Zero", "Nó-Zero", "Node-Zero", "Nœud-Zéro", "Knoten-Null", "零号节点", "العقدة صفر");
                case 5: return Pick(lang, "Miragem de Vidro", "Miragem de Vidro", "Glass Mirage", "Mirage de Verre", "Glasfatamorgana", "琉璃幻境", "سراب الزجاج");
                case 6: return Pick(lang, "Selva de Vyr", "Selva de Vyr", "Jungle of Vyr", "Jungle de Vyr", "Vyr-Dschungel", "维尔丛林", "أدغال فير");
                case 7: return Pick(lang, "Santuário do Eclipse", "Santuário do Eclipse", "Eclipse Sanctuary", "Sanctuaire de l'Éclipse", "Heiligtum der Finsternis", "永蚀圣殿", "ملاذ الكسوف");
                default: return string.Empty;
            }
        }

        /// <summary>Origem narrativa localizada nos 7 idiomas para todos os 25 itens históricos.</summary>
        public static string FormatStoryOriginLabel(string itemId, GameLanguage lang)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return HistoricalItemRules.TierLabel(lang);

            string id = itemId.Trim().ToLowerInvariant();
            var crystal = DestinyCrystalCatalog.GetById(id);
            if (crystal != null)
            {
                string world = GetCrystalWorldNameLocalized(crystal.FragmentNumber, lang);
                return Pick(lang,
                    $"Fragmento {crystal.FragmentNumber}/7 · {world}",
                    $"Fragmento {crystal.FragmentNumber}/7 · {world}",
                    $"Fragment {crystal.FragmentNumber}/7 · {world}",
                    $"Fragment {crystal.FragmentNumber}/7 · {world}",
                    $"Fragment {crystal.FragmentNumber}/7 · {world}",
                    $"碎片 {crystal.FragmentNumber}/7 · {world}",
                    $"شظية {crystal.FragmentNumber}/7 · {world}");
            }

            switch (id)
            {
                case "frag_01_materia":
                    return Pick(lang, "Espada do Destino · Fragmento 1 (Khar-Dûn)", "Espada do Destino · Fragmento 1 (Khar-Dûn)", "Sword of Destiny · Shard 1 (Khar-Dûn)", "Épée du Destin · Fragment 1 (Khar-Dûn)", "Schwert des Schicksals · Fragment 1 (Khar-Dûn)", "命运之剑 · 碎片 1（卡尔敦）", "سيف القدر · الشظية 1 (خار-دون)");
                case "frag_02_vida":
                    return Pick(lang, "Espada do Destino · Fragmento 2 (Vael-Mora)", "Espada do Destino · Fragmento 2 (Vael-Mora)", "Sword of Destiny · Shard 2 (Vael-Mora)", "Épée du Destin · Fragment 2 (Vael-Mora)", "Schwert des Schicksals · Fragment 2 (Vael-Mora)", "命运之剑 · 碎片 2（瓦尔莫拉）", "سيف القدر · الشظية 2 (فال مورا)");
                case "frag_03_energia":
                    return Pick(lang, "Espada do Destino · Fragmento 3 (Ferrum-IX)", "Espada do Destino · Fragmento 3 (Ferrum-IX)", "Sword of Destiny · Shard 3 (Ferrum-IX)", "Épée du Destin · Fragment 3 (Ferrum-IX)", "Schwert des Schicksals · Fragment 3 (Ferrum-IX)", "命运之剑 · 碎片 3（铁星IX）", "سيف القدر · الشظية 3 (فيروم-9)");
                case "frag_04_mente":
                    return Pick(lang, "Espada do Destino · Fragmento 4 (Nó-Zero)", "Espada do Destino · Fragmento 4 (Nó-Zero)", "Sword of Destiny · Shard 4 (Node-Zero)", "Épée du Destin · Fragment 4 (Nœud-Zéro)", "Schwert des Schicksals · Fragment 4 (Knoten-Null)", "命运之剑 · 碎片 4（零号节点）", "سيف القدر · الشظية 4 (العقدة صفر)");
                case "frag_05_tempo":
                    return Pick(lang, "Espada do Destino · Fragmento 5 (Miragem de Vidro)", "Espada do Destino · Fragmento 5 (Miragem de Vidro)", "Sword of Destiny · Shard 5 (Glass Mirage)", "Épée du Destin · Fragment 5 (Mirage de Verre)", "Schwert des Schicksals · Fragment 5 (Glasfatamorgana)", "命运之剑 · 碎片 5（琉璃幻境）", "سيف القدر · الشظية 5 (سراب الزجاج)");
                case "frag_06_espaco":
                    return Pick(lang, "Espada do Destino · Fragmento 6 (Selva de Vyr)", "Espada do Destino · Fragmento 6 (Selva de Vyr)", "Sword of Destiny · Shard 6 (Vyr Jungle)", "Épée du Destin · Fragment 6 (Jungle de Vyr)", "Schwert des Schicksals · Fragment 6 (Vyr-Dschungel)", "命运之剑 · 碎片 6（维尔丛林）", "سيف القدر · الشظية 6 (أدغال فير)");
                case "frag_07_convergencia":
                    return Pick(lang, "Espada do Destino · Fragmento 7 (Santuário do Eclipse)", "Espada do Destino · Fragmento 7 (Santuário do Eclipse)", "Sword of Destiny · Shard 7 (Eclipse Sanctuary)", "Épée du Destin · Fragment 7 (Sanctuaire de l'Éclipse)", "Schwert des Schicksals · Fragment 7 (Heiligtum der Finsternis)", "命运之剑 · 碎片 7（永蚀圣殿）", "سيف القدر · الشظية 7 (ملاذ الكسوف)");

                case "key_anel_dimensional":
                case "key_memoria_intacta_anu":
                case "key_vaelmora_chave_1_arvore":
                case "key_vaelmora_chave_2_serpente":
                case "key_vaelmora_chave_3_slime":
                    return Pick(lang,
                        "Vael-Mora · Crônica Principal",
                        "Vael-Mora · Crónica Principal",
                        "Vael-Mora · Main Chronicle",
                        "Vael-Mora · Chronique Principale",
                        "Vael-Mora · Hauptchronik",
                        "瓦尔莫拉 · 主线编年史",
                        "فال مورا · السجل الرئيسي");

                case "relic_cristal_genese_viva":
                    return Pick(lang,
                        "Khar-Dûn · 1º Chefe",
                        "Khar-Dûn · 1º Chefe",
                        "Khar-Dûn · 1st Boss",
                        "Khar-Dûn · 1er Boss",
                        "Khar-Dûn · 1. Boss",
                        "卡尔敦 · 第1首领",
                        "خار-دون · الزعيم الأول");

                case "relic_mapa_eclipse":
                    return Pick(lang,
                        "Fenda dos Destroços · Cap. VII",
                        "Fenda dos Destroços · Cap. VII",
                        "Debris Rift · Ch. VII",
                        "Faille des Débris · Ch. VII",
                        "Trümmerspalt · Kap. VII",
                        "残骸裂隙 · 第七章",
                        "صدع الحطام · الفصل السابع");

                case "relic_sextante_vivo":
                    return Pick(lang,
                        "Mar de Névoa · Cap. IX",
                        "Mar de Névoa · Cap. IX",
                        "Sea of Mist · Ch. IX",
                        "Mer de Brume · Ch. IX",
                        "Nebelmeer · Kap. IX",
                        "迷雾海 · 第九章",
                        "بحر الضباب · الفصل التاسع");

                case "wpn_espada_do_destino":
                    return Pick(lang,
                        "Khar-Dûn · Relíquia do Protagonista",
                        "Khar-Dûn · Relíquia do Protagonista",
                        "Khar-Dûn · Protagonist Relic",
                        "Khar-Dûn · Relique du Protagoniste",
                        "Khar-Dûn · Relikt des Protagonisten",
                        "卡尔敦 · 主角圣物",
                        "خار-دون · أثر البطل");

                case "relic_dimensional_ring":
                    return Pick(lang,
                        "Reino de ANU · Relíquia Real",
                        "Reino de ANU · Relíquia Real",
                        "Kingdom of ANU · Royal Relic",
                        "Royaume d'ANU · Relique Royale",
                        "Königreich ANU · Königliches Relikt",
                        "ANU王国 · 王室圣物",
                        "مملكة أنو · الأثر الملكي");

                case "wpn_leg_grao_arquiteto":
                    return Pick(lang,
                        "Valerius Korr · Grão-Arquiteto",
                        "Valerius Korr · Grão-Arquiteto",
                        "Valerius Korr · Grand Architect",
                        "Valerius Korr · Grand Architecte",
                        "Valerius Korr · Großarchitekt",
                        "瓦莱里乌斯·科尔 · 大建筑师",
                        "فاليريوس كور · المعماري الأعظم");

                default:
                    return HistoricalItemRules.TierLabel(lang);
            }
        }

        private static bool ContainsLatin1AccentExceptKharDun(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string clean = value.Replace("Khar-Dûn", "Khar-Dun");
            for (int i = 0; i < clean.Length; i++)
            {
                char c = clean[i];
                if (c >= '\u00C0' && c <= '\u00FF')
                    return true;
            }
            return false;
        }

        private static bool ContainsPortugueseLeak(string value, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(value)) return false;
            if (lang == GameLanguage.BR || lang == GameLanguage.PT) return false;
            if (lang == GameLanguage.EN || lang == GameLanguage.CH || lang == GameLanguage.AR)
                return ContainsLatin1AccentExceptKharDun(value);

            string clean = value.Replace("Khar-Dûn", "Khar-Dun");
            for (int i = 0; i < clean.Length; i++)
            {
                char c = clean[i];
                if (c == 'ã' || c == 'õ' || c == 'Ã' || c == 'Õ')
                    return true;
                if (lang == GameLanguage.AL)
                {
                    if (c == 'á' || c == 'é' || c == 'í' || c == 'ó' || c == 'ú'
                        || c == 'â' || c == 'ê' || c == 'ô' || c == 'à' || c == 'ç'
                        || c == 'Á' || c == 'É' || c == 'Í' || c == 'Ó' || c == 'Ú'
                        || c == 'Â' || c == 'Ê' || c == 'Ô' || c == 'À' || c == 'Ç')
                        return true;
                }
                else if (lang == GameLanguage.FR)
                {
                    if (c == 'á' || c == 'í' || c == 'ó' || c == 'ú'
                        || c == 'Á' || c == 'Í' || c == 'Ó' || c == 'Ú')
                        return true;
                }
            }
            return false;
        }

        /// <summary>Nome localizado nos 7 idiomas com tradução explícita para os 25 itens históricos e fallback seguro.</summary>
        public static string GetItemName(ItemDefinition def, GameLanguage lang)
        {
            if (def == null) return string.Empty;

            string id = string.IsNullOrWhiteSpace(def.Id)
                ? string.Empty
                : def.Id.Trim().ToLowerInvariant();

            switch (id)
            {
                case "crystal_01_materia":
                    return Pick(lang, "Cristal da Matéria", "Cristal da Matéria", "Matter Crystal", "Cristal de Matière", "Kristall der Materie", "物质水晶", "بلورة المادة");
                case "crystal_02_chama_solar":
                    return Pick(lang, "Cristal da Chama Solar", "Cristal da Chama Solar", "Solar Flame Crystal", "Cristal de la Flamme Solaire", "Kristall der Sonnenflamme", "太阳烈焰水晶", "بلورة اللهب الشمسي");
                case "crystal_03_cinetico":
                    return Pick(lang, "Cristal Cinético", "Cristal Cinético", "Kinetic Crystal", "Cristal Cinétique", "Kinetischer Kristall", "动能水晶", "البلورة الحركية");
                case "crystal_04_passado":
                    return Pick(lang, "Cristal do Passado", "Cristal do Passado", "Crystal of the Past", "Cristal du Passé", "Kristall der Vergangenheit", "过去水晶", "بلورة الماضي");
                case "crystal_05_futuro":
                    return Pick(lang, "Cristal do Futuro", "Cristal do Futuro", "Crystal of the Future", "Cristal du Futur", "Kristall der Zukunft", "未来水晶", "بلورة المستقبل");
                case "crystal_06_vida":
                    return Pick(lang, "Cristal da Vida", "Cristal da Vida", "Crystal of Life", "Cristal de Vie", "Kristall des Lebens", "生命水晶", "بلورة الحياة");
                case "crystal_07_polaridade":
                    return Pick(lang, "Cristais da Polaridade", "Cristais da Polaridade", "Crystals of Polarity", "Cristaux de Polarité", "Kristalle der Polarität", "极性水晶", "بلورات القطبية");

                case "frag_01_materia":
                    return Pick(lang, "Fragmento 1 — Cristal da Matéria (Khar-Dûn)", "Fragmento 1 — Cristal da Matéria (Khar-Dûn)", "Fragment 1 — Crystal of Matter (Khar-Dûn)", "Fragment 1 — Cristal de Matière (Khar-Dûn)", "Fragment 1 — Kristall der Materie (Khar-Dûn)", "碎片 1 — 物质水晶（卡尔敦）", "الشظية 1 — بلورة المادة (خار-دون)");
                case "frag_02_vida":
                    return Pick(lang, "Fragmento 2 — Cristal da Chama Solar (Vael-Mora)", "Fragmento 2 — Cristal da Chama Solar (Vael-Mora)", "Fragment 2 — Crystal of the Solar Flame (Vael-Mora)", "Fragment 2 — Cristal de la Flamme Solaire (Vael-Mora)", "Fragment 2 — Kristall der Sonnenflamme (Vael-Mora)", "碎片 2 — 太阳烈焰水晶（瓦尔莫拉）", "الشظية 2 — بلورة اللهب الشمسي (فال مورا)");
                case "frag_03_energia":
                    return Pick(lang, "Fragmento 3 — Cristal Cinético (Ferrum-IX)", "Fragmento 3 — Cristal Cinético (Ferrum-IX)", "Fragment 3 — Kinetic Crystal (Ferrum-IX)", "Fragment 3 — Cristal Cinétique (Ferrum-IX)", "Fragment 3 — Kinetischer Kristall (Ferrum-IX)", "碎片 3 — 动能水晶（铁星IX）", "الشظية 3 — البلورة الحركية (فيروم-9)");
                case "frag_04_mente":
                    return Pick(lang, "Fragmento 4 — Cristal da Memória (Nó-Zero)", "Fragmento 4 — Cristal da Memória (Nó-Zero)", "Fragment 4 — Crystal of Memory (Node-Zero)", "Fragment 4 — Cristal de la Mémoire (Nœud-Zéro)", "Fragment 4 — Kristall der Erinnerung (Knoten-Null)", "碎片 4 — 记忆水晶（零号节点）", "الشظية 4 — بلورة الذاكرة (العقدة صفر)");
                case "frag_05_tempo":
                    return Pick(lang, "Fragmento 5 — Cristal do Futuro (Miragem de Vidro)", "Fragmento 5 — Cristal do Futuro (Miragem de Vidro)", "Fragment 5 — Crystal of the Future (Glass Mirage)", "Fragment 5 — Cristal du Futur (Mirage de Verre)", "Fragment 5 — Kristall der Zukunft (Glasfatamorgana)", "碎片 5 — 未来水晶（琉璃幻境）", "الشظية 5 — بلورة المستقبل (سراب الزجاج)");
                case "frag_06_espaco":
                    return Pick(lang, "Fragmento 6 — Cristal da Adaptação (Selva de Vyr)", "Fragmento 6 — Cristal da Adaptação (Selva de Vyr)", "Fragment 6 — Crystal of Adaptation (Vyr Jungle)", "Fragment 6 — Cristal d'Adaptation (Jungle de Vyr)", "Fragment 6 — Kristall der Anpassung (Vyr-Dschungel)", "碎片 6 — 适应水晶（维尔丛林）", "الشظية 6 — بلورة التكيف (أدغال فير)");
                case "frag_07_convergencia":
                    return Pick(lang, "Fragmento 7 — Cristal da Penumbra (Santuário do Eclipse)", "Fragmento 7 — Cristal da Penumbra (Santuário do Eclipse)", "Fragment 7 — Crystal of Penumbra (Eclipse Sanctuary)", "Fragment 7 — Cristal de la Pénombre (Sanctuaire de l'Éclipse)", "Fragment 7 — Kristall der Penumbra (Heiligtum der Finsternis)", "碎片 7 — 半影水晶（永蚀圣殿）", "الشظية 7 — بلورة شبه الظل (ملاذ الكسوف)");

                case "key_anel_dimensional":
                    return Pick(lang, "Anel Dimensional (ressonante)", "Anel Dimensional (ressonante)", "Dimensional Ring (resonant)", "Anneau Dimensionnel (résonant)", "Dimensionsring (resonant)", "维度之戒（共鸣）", "خاتم الأبعاد (رنان)");
                case "key_memoria_intacta_anu":
                    return Pick(lang, "Memória Intacta de ANU", "Memória Intacta de ANU", "Intact Memory of ANU", "Mémoire Intacte d'ANU", "Unversehrte Erinnerung von ANU", "ANU的完整记忆", "ذاكرة أنو السليمة");
                case "key_vaelmora_chave_1_arvore":
                    return Pick(lang, "Chave 1 — Seiva do Gigante Árvore", "Chave 1 — Seiva do Gigante Árvore", "Key 1 — Sap of the Tree Giant", "Clé 1 — Sève du Géant Arbre", "Schlüssel 1 — Saft des Baumriesen", "钥匙 1 — 巨树之液", "المفتاح 1 — عصارة العملاق الشجري");
                case "key_vaelmora_chave_2_serpente":
                    return Pick(lang, "Chave 2 — Julgamento da Serpente", "Chave 2 — Julgamento da Serpente", "Key 2 — Judgment of the Serpent", "Clé 2 — Jugement du Serpent", "Schlüssel 2 — Urteil der Schlange", "钥匙 2 — 巨蛇裁决", "المفتاح 2 — حكم الأفعى");
                case "key_vaelmora_chave_3_slime":
                    return Pick(lang, "Chave 3 — Núcleo do Abismo", "Chave 3 — Núcleo do Abismo", "Key 3 — Core of the Abyss", "Clé 3 — Noyau de l'Abysse", "Schlüssel 3 — Kern des Abgrunds", "钥匙 3 — 深渊核心", "المفتاح 3 — نواة الهاوية");

                case "relic_cristal_genese_viva":
                    return Pick(lang, "Cristal da Gênese Viva", "Cristal da Génese Viva", "Living Genesis Crystal", "Cristal de la Genèse Vivante", "Kristall der Lebenden Genesis", "生命创世水晶", "بلورة التكوين الحي");
                case "relic_mapa_eclipse":
                    return Pick(lang, "Mapa do Santuário do Eclipse", "Mapa do Santuário do Eclipse", "Map of the Eclipse Sanctuary", "Carte du Sanctuaire de l'Éclipse", "Karte des Heiligtums der Finsternis", "永蚀圣殿星图", "خريطة ملاذ الكسوف");
                case "relic_sextante_vivo":
                    return Pick(lang, "Sextante Vivo", "Sextante Vivo", "Living Sextant", "Sextant Vivant", "Lebender Sextant", "活体六分仪", "السدس الحي");

                case "wpn_espada_do_destino":
                    return Pick(lang, "Espada do Destino", "Espada do Destino", "Sword of Destiny", "Épée du Destin", "Schwert des Schicksals", "命运之剑", "سيف القدر");
                case "relic_dimensional_ring":
                    return Pick(lang, "Anel que Conecta as Dimensões [Relíquia Real de ANU]", "Anel que Conecta as Dimensões [Relíquia Real de ANU]", "Ring That Binds the Dimensions [Royal Relic of ANU]", "Anneau qui Relie les Dimensions [Relique Royale d'ANU]", "Ring der Dimensionen [Königliches Relikt von ANU]", "连接维度之戒 [ANU王室圣物]", "خاتم يربط الأبعاد [أثر أنو الملكي]");
                case "wpn_leg_grao_arquiteto":
                    return Pick(lang, "Lâmina do Arquiteto Supremo — Asa de ANU [3D · Única]", "Lâmina do Arquiteto Supremo — Asa de ANU [3D · Única]", "Blade of the Supreme Architect — Wing of ANU [3D · Unique]", "Lame de l'Architecte Suprême — Aile d'ANU [3D · Unique]", "Klinge des Obersten Architekten — Schwinge von ANU [3D · Einzigartig]", "至高建筑师之刃 — ANU之翼 [3D · 唯一]", "نصل المعماري الأعلى — جناح أنو [3D · فريد]");
            }

            if (InventorySystem.IsFarmItem(def) || InventorySystem.IsShipFuelItem(id))
                return FarmInventoryLocalization.GetLocalizedItemName(def, lang);

            string raw = string.IsNullOrWhiteSpace(def.Name) ? def.Id : def.Name;
            if (string.IsNullOrWhiteSpace(raw))
                return FormatEquipmentCategoryLabel(def, lang);

            if (lang == GameLanguage.BR)
                return raw;

            string enHint = EnglishTextCatalog.Translate(raw);
            if (lang == GameLanguage.EN)
            {
                if (!string.IsNullOrWhiteSpace(enHint) && !ContainsPortugueseLeak(enHint, lang))
                    return enHint;
                return FormatEquipmentCategoryLabel(def, lang);
            }

            string translated = MultiLanguageTextCatalog.Translate(raw, lang, enHint: enHint);
            if (lang == GameLanguage.PT)
                return !string.IsNullOrWhiteSpace(translated) ? translated : raw;

            if (!string.IsNullOrWhiteSpace(translated) && !ContainsPortugueseLeak(translated, lang))
                return translated;

            return FormatEquipmentCategoryLabel(def, lang);
        }

        private static string FormatCrystalDescription(int fragmentNumber, string crystalId, GameLanguage lang)
        {
            if (lang == GameLanguage.BR || lang == GameLanguage.PT)
                return DestinyCrystalGems.DescriptionOf(crystalId, pt: true);
            if (lang == GameLanguage.EN)
                return DestinyCrystalGems.DescriptionOf(crystalId, pt: false);

            string world = GetCrystalWorldNameLocalized(fragmentNumber, lang);
            string lore = GetCrystalLoreSummary(crystalId, lang);

            switch (lang)
            {
                case GameLanguage.FR:
                    return $"Cristal du Destin · Fragment {fragmentNumber}/7 ({world}). {lore} Sertissez-le dans la châsse du destin correspondante de l'Épée du Destin. Unique : ne se combine pas 2→1, ne peut être ni vendu ni jeté.";
                case GameLanguage.AL:
                    return $"Schicksalskristall · Fragment {fragmentNumber}/7 ({world}). {lore} In den passenden Schicksals-Sockel des Schwerts des Schicksals einsetzen. Einzigartig: nicht 2→1 kombinierbar, unverkäuflich und nicht wegwerfbar.";
                case GameLanguage.CH:
                    return $"命运水晶 · 碎片 {fragmentNumber}/7（{world}）。{lore} 可镶嵌至命运之剑对应的命运镶嵌槽。唯一：不可 2→1 合成，不可出售或丢弃。";
                case GameLanguage.AR:
                    return $"بلورة القدر · شظية {fragmentNumber}/7 ({world}). {lore} ركّبها في مقبس القدر المطابق في سيف القدر. فريد: لا يدمج 2→1 ولا يمكن بيعه أو التخلص منه.";
                default:
                    return DestinyCrystalGems.DescriptionOf(crystalId, pt: true);
            }
        }

        /// <summary>Descrição localizada nos 7 idiomas com tradução explícita para os 25 itens históricos e fallback seguro.</summary>
        public static string GetItemDescription(ItemDefinition def, GameLanguage lang)
        {
            if (def == null) return string.Empty;

            string id = string.IsNullOrWhiteSpace(def.Id)
                ? string.Empty
                : def.Id.Trim().ToLowerInvariant();

            var crystal = DestinyCrystalCatalog.GetById(id);
            if (crystal != null)
                return FormatCrystalDescription(crystal.FragmentNumber, crystal.CrystalId, lang);

            switch (id)
            {
                case "frag_01_materia":
                    return Pick(lang,
                        "Primeiro fragmento da Espada do Destino: obsidiana e ouro com relâmpagos prateados.",
                        "Primeiro fragmento da Espada do Destino: obsidiana e ouro com relâmpagos prateados.",
                        "First fragment of the Sword of Destiny: obsidian and gold with silver lightning.",
                        "Premier fragment de l'Épée du Destin : obsidienne et or parcourus d'éclairs argentés.",
                        "Erstes Fragment des Schwerts des Schicksals: Obsidian und Gold mit silbernen Blitzen.",
                        "命运之剑的第一块碎片：黑曜石与黄金交织着银色闪电。",
                        "الشظية الأولى لسيف القدر: سبج وذهب تتخللهما بروق فضية.");
                case "frag_02_vida":
                    return Pick(lang,
                        "Segundo fragmento da Espada do Destino: núcleo solar rubi em astrolábio octogonal de ouro.",
                        "Segundo fragmento da Espada do Destino: núcleo solar rubi em astrolábio octogonal de ouro.",
                        "Second fragment of the Sword of Destiny: a ruby solar core in a golden octagonal astrolabe.",
                        "Deuxième fragment de l'Épée du Destin : cœur solaire rubis serti dans un astrolabe octogonal d'or.",
                        "Zweites Fragment des Schwerts des Schicksals: ein rubinroter Sonnenkern in einem achteckigen goldenen Astrolabium.",
                        "命运之剑的第二块碎片：嵌于八角黄金星盘中的红宝石太阳核心。",
                        "الشظية الثانية لسيف القدر: نواة شمسية من الياقوت داخل أسطرلاب ذهبي مثمّن.");
                case "frag_03_energia":
                    return Pick(lang,
                        "Terceiro fragmento da Espada do Destino: pilar cinético de cristal ciano sobre base dourada.",
                        "Terceiro fragmento da Espada do Destino: pilar cinético de cristal ciano sobre base dourada.",
                        "Third fragment of the Sword of Destiny: a cyan kinetic crystal pillar on a golden base.",
                        "Troisième fragment de l'Épée du Destin : pilier cinétique de cristal cyan sur socle doré.",
                        "Drittes Fragment des Schwerts des Schicksals: eine kinetische Säule aus cyanfarbenem Kristall auf goldenem Sockel.",
                        "命运之剑的第三块碎片：立于金色底座上的青色动能水晶柱。",
                        "الشظية الثالثة لسيف القدر: عمود حركي من البلور السماوي على قاعدة ذهبية.");
                case "frag_04_mente":
                    return Pick(lang,
                        "Quarto fragmento da Espada do Destino: prisma de cristal suspenso em anéis de ouro, guardião da memória.",
                        "Quarto fragmento da Espada do Destino: prisma de cristal suspenso em anéis de ouro, guardião da memória.",
                        "Fourth fragment of the Sword of Destiny: a crystal prism suspended in golden rings, keeper of memory.",
                        "Quatrième fragment de l'Épée du Destin : prisme de cristal suspendu dans des anneaux d'or, gardien de la mémoire.",
                        "Viertes Fragment des Schwerts des Schicksals: ein in goldenen Ringen schwebendes Kristallprisma, Hüter der Erinnerung.",
                        "命运之剑的第四块碎片：悬浮于金色光环中的水晶棱镜，记忆的守护者。",
                        "الشظية الرابعة لسيف القدر: منشور بلوري معلق داخل حلقات ذهبية، حارس الذاكرة.");
                case "frag_05_tempo":
                    return Pick(lang,
                        "Quinto fragmento da Espada do Destino: obelisco de ametista com constelações e 3º Olho.",
                        "Quinto fragmento da Espada do Destino: obelisco de ametista com constelações e 3º Olho.",
                        "Fifth fragment of the Sword of Destiny: an amethyst obelisk with constellations and the Third Eye.",
                        "Cinquième fragment de l'Épée du Destin : obélisque d'améthyste orné de constellations et du Troisième Œil.",
                        "Fünftes Fragment des Schwerts des Schicksals: ein Amethyst-Obelisk mit Sternbildern und dem Dritten Auge.",
                        "命运之剑的第五块碎片：刻有星图与第三只眼的紫水晶方尖碑。",
                        "الشظية الخامسة لسيف القدر: مسلّة من الجمشت تضم كوكبات نجمية والعين الثالثة.");
                case "frag_06_espaco":
                    return Pick(lang,
                        "Sexto fragmento da Espada do Destino: bio-cristal esmeralda com a Árvore da Vida dourada.",
                        "Sexto fragmento da Espada do Destino: bio-cristal esmeralda com a Árvore da Vida dourada.",
                        "Sixth fragment of the Sword of Destiny: an emerald bio-crystal with the golden Tree of Life.",
                        "Sixième fragment de l'Épée du Destin : bio-cristal émeraude renfermant l'Arbre de Vie doré.",
                        "Sechstes Fragment des Schwerts des Schicksals: ein smaragdgrüner Biokristall mit dem goldenen Baum des Lebens.",
                        "命运之剑的第六块碎片：蕴含金色生命之树的翡翠生物水晶。",
                        "الشظية السادسة لسيف القدر: بلورة حيوية زمردية تحتضن شجرة الحياة الذهبية.");
                case "frag_07_convergencia":
                    return Pick(lang,
                        "Sétimo fragmento da Espada do Destino: crescentes gêmeos de Luz Solar e Vazio Violeta.",
                        "Sétimo fragmento da Espada do Destino: crescentes gémeos de Luz Solar e Vazio Violeta.",
                        "Seventh fragment of the Sword of Destiny: twin crescents of Solar Light and Violet Void.",
                        "Septième fragment de l'Épée du Destin : croissants jumeaux de Lumière Solaire et de Néant Violet.",
                        "Siebtes Fragment des Schwerts des Schicksals: Zwillingshalbmonde aus Sonnenlicht und violetter Leere.",
                        "命运之剑的第七块碎片：交织着太阳光辉与紫罗兰虚空的双生新月。",
                        "الشظية السابعة لسيف القدر: هلالان توأمان من النور الشمسي والعدم البنفسجي.");

                case "key_anel_dimensional":
                    return Pick(lang,
                        "Despertado pelo Núcleo do Pêndulo: libera a Alternância Temporal (Passado ↔ Presente) no Salão Octogonal.",
                        "Despertado pelo Núcleo do Pêndulo: liberta a Alternância Temporal (Passado ↔ Presente) no Salão Octogonal.",
                        "Awakened by the Pendulum Core: unlocks Temporal Shift (Past ↔ Present) in the Octagonal Hall.",
                        "Éveillé par le Noyau du Pendule : libère l'Alternance Temporelle (Passé ↔ Présent) dans la Salle Octogonale.",
                        "Vom Pendelkern erweckt: schaltet den Zeitwechsel (Vergangenheit ↔ Gegenwart) in der Achteckigen Halle frei.",
                        "由摆锤核心唤醒：解锁八角大厅的时间切换（过去 ↔ 现在）。",
                        "أيقظته نواة البندول: يفتح التبديل الزمني (الماضي ↔ الحاضر) في القاعة المثمّنة.");
                case "key_memoria_intacta_anu":
                    return Pick(lang,
                        "Gravada no Anel Dimensional ao estabilizar o Núcleo do Pêndulo. Prova de boa-fé diante da Serpente de 3 Cabeças.",
                        "Gravada no Anel Dimensional ao estabilizar o Núcleo do Pêndulo. Prova de boa-fé diante da Serpente de 3 Cabeças.",
                        "Recorded in the Dimensional Ring when the Pendulum Core was stabilized. Proof of good faith before the Three-Headed Serpent.",
                        "Gravée dans l'Anneau Dimensionnel lors de la stabilisation du Noyau du Pendule. Preuve de bonne foi devant le Serpent à 3 Têtes.",
                        "Bei der Stabilisierung des Pendelkerns in den Dimensionsring geprägt. Beweis guten Willens vor der Dreiköpfigen Schlange.",
                        "在稳定摆锤核心时铭刻于维度之戒。在三头巨蛇面前展现善意的凭证。",
                        "نُقشت في خاتم الأبعاد عند تثبيت نواة البندول. دليل حسن نية أمام الأفعى ذات الرؤوس الثلاثة.");
                case "key_vaelmora_chave_1_arvore":
                    return Pick(lang,
                        "Primeira chave do Portão de Luz de Vael-Mora.",
                        "Primeira chave do Portão de Luz de Vael-Mora.",
                        "First key to Vael-Mora's Gate of Light.",
                        "Première clé de la Porte de Lumière de Vael-Mora.",
                        "Erster Schlüssel zum Lichtertor von Vael-Mora.",
                        "瓦尔莫拉光之门的第一把钥匙。",
                        "المفتاح الأول لبوابة النور في فال مورا.");
                case "key_vaelmora_chave_2_serpente":
                    return Pick(lang,
                        "Segunda chave do Portão de Luz de Vael-Mora.",
                        "Segunda chave do Portão de Luz de Vael-Mora.",
                        "Second key to Vael-Mora's Gate of Light.",
                        "Deuxième clé de la Porte de Lumière de Vael-Mora.",
                        "Zweiter Schlüssel zum Lichtertor von Vael-Mora.",
                        "瓦尔莫拉光之门的第二把钥匙。",
                        "المفتاح الثاني لبوابة النور في فال مورا.");
                case "key_vaelmora_chave_3_slime":
                    return Pick(lang,
                        "Terceira chave do Portão de Luz de Vael-Mora.",
                        "Terceira chave do Portão de Luz de Vael-Mora.",
                        "Third key to Vael-Mora's Gate of Light.",
                        "Troisième clé de la Porte de Lumière de Vael-Mora.",
                        "Dritter Schlüssel zum Lichtertor von Vael-Mora.",
                        "瓦尔莫拉光之门的第三把钥匙。",
                        "المفتاح الثالث لبوابة النور في فال مورا.");

                case "relic_cristal_genese_viva":
                    return Pick(lang,
                        GenesisRootsSkill.RelicDescriptionPt,
                        "Esmeralda translúcida com uma árvore dourada e raízes brancas envolvendo o núcleo, recolhida no Altar do Precipício da Caverna dos 4 Pilares em Khar-Dûn. Desperta na Espada do Destino a habilidade Raízes da Génese. Quando chega perto do receptor da nave, a seiva dourada pulsa na direção de Vael-Mora — como se as raízes reconhecessem um pântano de vidro que ainda não vimos.",
                        GenesisRootsSkill.RelicDescriptionEn,
                        "Émeraude translucide renfermant un arbre doré et des racines blanches autour de son noyau, recueillie à l'Autel du Précipice de la Caverne des 4 Piliers sur Khar-Dûn. Éveille la compétence Racines de la Genèse sur l'Épée du Destin. Près du récepteur du vaisseau, la sève dorée palpite vers Vael-Mora — comme si les racines reconnaissaient un marais de verre encore inexploré.",
                        "Durchscheinender Smaragd mit einem goldenen Baum und weißen Wurzeln um den Kern, geborgen vom Abgrundaltar der Vier-Säulen-Höhle auf Khar-Dûn. Erweckt die Fähigkeit Wurzeln der Genesis im Schwert des Schicksals. Nahe dem Schiffsempfänger pulsiert der goldene Saft Richtung Vael-Mora — als würden die Wurzeln einen Glassumpf erkennen, den wir noch nicht gesehen haben.",
                        "半透明的翡翠晶体，内部缠绕着金色巨树与白色根须，于卡尔敦四柱洞窟的悬崖祭坛寻获。可唤醒命运之剑的技能「创世根须」。靠近飞船接收器时，金色汁液会朝瓦尔莫拉方向搏动——仿佛这些根须认出了那片尚未涉足的玻璃沼泽。",
                        "زمردة شفافة تحتضن شجرة ذهبية وجذوراً بيضاء تلتف حول النواة، تم جمعها من مذبح الهاوية في كهف الأعمدة الأربعة في خار-دون. توقظ مهارة جذور التكوين في سيف القدر. وعند الاقتراب من مستقبل السفينة، تنبض العصارة الذهبية نحو فال مورا — وكأن الجذور تتعرف على مستنقع زجاجي لم نره بعد.");
                case "relic_mapa_eclipse":
                    return Pick(lang,
                        "Mapa estelar cifrado entregue por Kieran Ashvale na Fenda dos Destroços; revela a rota orbital para o Santuário do Eclipse Perpétuo.",
                        "Mapa estelar cifrado entregue por Kieran Ashvale na Fenda dos Destroços; revela a rota orbital para o Santuário do Eclipse Perpétuo.",
                        "Encrypted star map delivered by Kieran Ashvale in the Debris Rift; reveals the orbital route to the Sanctuary of Perpetual Eclipse.",
                        "Carte stellaire chiffrée remise par Kieran Ashvale dans la Faille des Débris ; révèle la route orbitale vers le Sanctuaire de l'Éclipse Perpétuelle.",
                        "Verschlüsselte Sternenkarte, übergeben von Kieran Ashvale im Trümmerspalt; enthüllt die Orbitalroute zum Heiligtum der Ewigen Finsternis.",
                        "基兰·阿什维尔在残骸裂隙交付的加密星图，揭示通往永蚀圣殿的轨道航线。",
                        "خريطة نجمية مشفّرة سلمها كيران أشفيل في صدع الحطام؛ تكشف المسار المداري إلى ملاذ الكسوف الأبدي.");
                case "relic_sextante_vivo":
                    return Pick(lang,
                        "Instrumento gravitacional de Darian Locke forjado no Mar de Névoa Ômega; abre a passagem pela tempestade iônica até o Coração de ANU.",
                        "Instrumento gravitacional de Darian Locke forjado no Mar de Névoa Ômega; abre a passagem pela tempestade iônica até o Coração de ANU.",
                        "Gravitational instrument of Darian Locke forged in the Omega Mist Sea; opens passage through the ionic storm to the Heart of ANU.",
                        "Instrument gravitationnel de Darian Locke forgé dans la Mer de Brume Oméga ; ouvre le passage à travers la tempête ionique jusqu'au Cœur d'ANU.",
                        "Gravitationsinstrument von Darian Locke, geschmiedet im Omega-Nebelmeer; öffnet den Weg durch den Ionensturm zum Herz von ANU.",
                        "达里安·洛克在欧米茄迷雾海铸造的引力仪器，可穿过离子风暴开辟通往ANU之心的航道。",
                        "أداة جاذبية صنعها داريان لوك في بحر ضباب أوميغا؛ تفتح الممر عبر العاصفة الأيونية إلى قلب أنو.");

                case "wpn_espada_do_destino":
                    return Pick(lang,
                        "Lâmina soberana alada de ANU empunhada pelo protagonista desde a queda em Khar-Dûn. Canaliza os 7 Fragmentos dos Cristais do Destino.",
                        "Lâmina soberana alada de ANU empunhada pelo protagonista desde a queda em Khar-Dûn. Canaliza os 7 Fragmentos dos Cristais do Destino.",
                        "Winged sovereign blade of ANU wielded by the protagonist since the fall on Khar-Dûn. Channels the 7 Destiny Crystal Shards.",
                        "Lame souveraine ailée d'ANU brandie par le protagoniste depuis la chute sur Khar-Dûn. Canalise les 7 Fragments des Cristaux du Destin.",
                        "Geflügelte Herrscherklinge von ANU, geführt vom Protagonisten seit dem Absturz auf Khar-Dûn. Bündelt die 7 Fragmente der Schicksalskristalle.",
                        "主角自坠落卡尔敦以来一直持有的ANU带翼君王之剑，可引导 7 枚命运水晶碎片之力。",
                        "نصل أنو الملكي المجنّح الذي يحمله البطل منذ السقوط في خار-دون. يوجّه شظايا بلورات القدر السبع.");
                case "relic_dimensional_ring":
                    return Pick(lang,
                        "Relíquia soberana herdada do Grande Rei de ANU; armazena e sincroniza as 22 Classes Arcanas.",
                        "Relíquia soberana herdada do Grande Rei de ANU; armazena e sincroniza as 22 Classes Arcanas.",
                        "Sovereign relic inherited from the Great King of ANU; stores and synchronizes the 22 Arcane Classes.",
                        "Relique souveraine héritée du Grand Roi d'ANU ; renferme et synchronise les 22 Classes Arcaniques.",
                        "Vom Großen König von ANU geerbtes Herrscherrelikt; speichert und synchronisiert die 22 Arkanen Klassen.",
                        "继承自ANU大王的君王圣物；储存并同步 22 种奥术职业。",
                        "أثر سيادي موروث عن الملك الأعظم لأنو؛ يحفظ ويزامن الفئات الغامضة الـ22.");
                case "wpn_leg_grao_arquiteto":
                    return Pick(lang,
                        "Arma Única (Espada de Fogo/Lava) de Valerius Korr (Grão-Arquiteto): escala com o nível do portador e desperta 0→5 gemas.",
                        "Arma Única (Espada de Fogo/Lava) de Valerius Korr (Grão-Arquiteto): escala com o nível do portador e desperta 0→5 gemas.",
                        "Unique Weapon (Fire/Lava Sword) of Valerius Korr (Grand Architect): scales with the bearer's level and awakens 0→5 gems.",
                        "Arme Unique (Épée de Feu/Lave) de Valerius Korr (Grand Architecte) : évolue avec le niveau du porteur et éveille 0→5 gemmes.",
                        "Einzigartige Waffe (Feuer-/Lavaschwert) von Valerius Korr (Großarchitekt): skaliert mit der Stufe des Trägers und erweckt 0→5 Edelsteine.",
                        "瓦莱里乌斯·科尔（大建筑师）的唯一武器（火焰/熔岩之剑）：随持有者等级成长并可觉醒 0→5 颗宝石。",
                        "السلاح الفريد (سيف النار/الحمم) لفاليريوس كور (المعماري الأعظم): يتصاعد مع مستوى حامله ويوقظ 0→5 جواهر.");
            }

            string raw = def.Description;
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            if (lang == GameLanguage.BR)
                return raw;

            string enHint = EnglishTextCatalog.Translate(raw);
            if (lang == GameLanguage.EN)
            {
                if (!string.IsNullOrWhiteSpace(enHint) && !ContainsPortugueseLeak(enHint, lang))
                    return enHint;
                return FormatEquipmentCategoryLabel(def, lang);
            }

            string translated = MultiLanguageTextCatalog.Translate(raw, lang, enHint: enHint);
            if (lang == GameLanguage.PT)
                return !string.IsNullOrWhiteSpace(translated) ? translated : raw;

            if (!string.IsNullOrWhiteSpace(translated) && !ContainsPortugueseLeak(translated, lang))
                return translated;

            return FormatEquipmentCategoryLabel(def, lang);
        }

        /// <summary>Efeito especial localizado nos 7 idiomas para os itens históricos que possuem passiva/efeito e fallback seguro.</summary>
        public static string GetItemSpecialEffect(ItemDefinition def, GameLanguage lang)
        {
            if (def == null) return string.Empty;

            string id = string.IsNullOrWhiteSpace(def.Id)
                ? string.Empty
                : def.Id.Trim().ToLowerInvariant();

            if (DestinyCrystalGems.IsDestinyCrystal(id))
                return GetCrystalLoreSummary(id, lang);

            switch (id)
            {
                case "wpn_espada_do_destino":
                    return Pick(lang,
                        "Lâmina Real de ANU · +5% Crítico",
                        "Lâmina Real de ANU · +5% Crítico",
                        "Royal Blade of ANU · +5% Critical",
                        "Lame Royale d'ANU · +5% Coup Critique",
                        "Königliche Klinge von ANU · +5% Kritisch",
                        "ANU王室之剑 · +5% 暴击率",
                        "نصل أنو الملكي · +5% ضربة حاسمة");
                case "wpn_leg_grao_arquiteto":
                    return Pick(lang,
                        "Espada de Lava · Escala Lv.1→100 + Gemas 0→5 + Arte Suprema da Lâmina (+45% Skillchain Lv.3/4 e corte AoE).",
                        "Espada de Lava · Escala Lv.1→100 + Gemas 0→5 + Arte Suprema da Lâmina (+45% Skillchain Lv.3/4 e corte AoE).",
                        "Lava Sword · Scales Lv.1→100 + Gems 0→5 + Supreme Blade Art (+45% Skillchain Lv.3/4 and AoE slash).",
                        "Épée de Lave · Évolue Niv.1→100 + Gemmes 0→5 + Art Suprême de la Lame (+45% Skillchain Niv.3/4 et entaille de zone).",
                        "Lavaschwert · Skaliert St.1→100 + Edelsteine 0→5 + Höchste Klingenkunst (+45% Skillchain St.3/4 und Flächenhieb).",
                        "熔岩之剑 · 随 Lv.1→100 成长 + 宝石 0→5 + 极刃奥义（+45% 技能连携 Lv.3/4 与范围斩击）。",
                        "سيف الحمم · يتصاعد من مستوى 1→100 + جواهر 0→5 + فن النصل الأسمى (+45% سلسلة المهارات 3/4 وضربة نطاقية).");
            }

            if (string.IsNullOrWhiteSpace(def.SpecialEffect))
                return string.Empty;

            if (lang == GameLanguage.BR)
                return def.SpecialEffect;

            string enHint = EnglishTextCatalog.Translate(def.SpecialEffect);
            if (lang == GameLanguage.EN)
            {
                if (!string.IsNullOrWhiteSpace(enHint) && !ContainsPortugueseLeak(enHint, lang))
                    return enHint;
                return FormatEquipmentCategoryLabel(def, lang);
            }

            string translated = MultiLanguageTextCatalog.Translate(def.SpecialEffect, lang, enHint: enHint);
            if (lang == GameLanguage.PT)
                return !string.IsNullOrWhiteSpace(translated) ? translated : def.SpecialEffect;

            if (!string.IsNullOrWhiteSpace(translated) && !ContainsPortugueseLeak(translated, lang))
                return translated;

            return FormatEquipmentCategoryLabel(def, lang);
        }

        // =====================================================================
        // 8. Cristais do Destino: Efeitos, Lore e Selo de Encaixe
        // =====================================================================

        /// <summary>Linhas de efeito concretas do Cristal do Destino nos 7 idiomas oficiais.</summary>
        public static string[] GetCrystalEffectLines(string crystalId, GameLanguage lang)
        {
            var cd = DestinyCrystalCatalog.GetById(crystalId);
            if (cd == null)
                return Array.Empty<string>();

            var def = ItemCatalog.Get(cd.CrystalId);
            var m = DestinyCrystalGems.GetModifiers(cd.CrystalId);
            var lines = new List<string>();

            string Pct(float v) => $"+{Math.Round(v * 100f)}%";
            string Dec(float v)
            {
                string inv = v.ToString("0.0", CultureInfo.InvariantCulture);
                return (lang == GameLanguage.BR || lang == GameLanguage.PT || lang == GameLanguage.FR || lang == GameLanguage.AL)
                    ? inv.Replace('.', ',')
                    : inv;
            }

            float atkSpd = def != null && def.BonusAttackSpeedPercent > 0f
                ? def.BonusAttackSpeedPercent
                : (cd.FragmentNumber == 3 ? 0.12f : 0f);
            float debuffRes = def != null && def.BonusDebuffResistPercent > 0f
                ? def.BonusDebuffResistPercent
                : (cd.FragmentNumber == 4 ? 0.15f : 0f);
            float critChance = def != null && def.BonusCritChance > 0f
                ? def.BonusCritChance
                : (cd.FragmentNumber == 5 ? 0.10f : 0f);

            if (m.PhysicalDamagePercent > 0f)
            {
                string p = Pct(m.PhysicalDamagePercent);
                lines.Add(Pick(lang,
                    $"{p} Dano Físico",
                    $"{p} Dano Físico",
                    $"{p} Physical Damage",
                    $"{p} Dégâts Physiques",
                    $"{p} Physischer Schaden",
                    $"{p} 物理伤害",
                    $"{p} ضرر جسدي"));
            }
            if (m.MagicalDamagePercent > 0f)
            {
                string p = Pct(m.MagicalDamagePercent);
                lines.Add(Pick(lang,
                    $"{p} Dano Mágico",
                    $"{p} Dano Mágico",
                    $"{p} Magic Damage",
                    $"{p} Dégâts Magiques",
                    $"{p} Magischer Schaden",
                    $"{p} 魔法伤害",
                    $"{p} ضرر سحري"));
            }
            if (m.FireDamagePercent > 0f)
            {
                string p = Pct(m.FireDamagePercent);
                lines.Add(Pick(lang,
                    $"{p} Dano Ígneo (Fogo)",
                    $"{p} Dano Ígneo (Fogo)",
                    $"{p} Fire Damage",
                    $"{p} Dégâts de Feu",
                    $"{p} Feuerschaden",
                    $"{p} 火焰伤害",
                    $"{p} ضرر ناري"));
            }
            if (m.DefPenetrationPercent > 0f)
            {
                string p = Pct(m.DefPenetrationPercent);
                lines.Add(Pick(lang,
                    $"{p} Quebra de Armadura (ignora DEF)",
                    $"{p} Quebra de Armadura (ignora DEF)",
                    $"{p} Armor Break (ignores DEF)",
                    $"{p} Brise-Armure (ignore DÉF)",
                    $"{p} Rüstungsbruch (ignoriert VER)",
                    $"{p} 破甲（无视防御）",
                    $"{p} اختراق الدرع (يتجاهل الدفاع)"));
            }
            if (m.MDefPenetrationPercent > 0f)
            {
                string p = Pct(m.MDefPenetrationPercent);
                lines.Add(Pick(lang,
                    $"{p} Penetração Mágica",
                    $"{p} Penetração Mágica",
                    $"{p} Magic Penetration",
                    $"{p} Pénétration Magique",
                    $"{p} Magiedurchdringung",
                    $"{p} 魔法穿透",
                    $"{p} اختراق سحري"));
            }
            if (atkSpd > 0f)
            {
                string p = Pct(atkSpd);
                lines.Add(Pick(lang,
                    $"{p} Velocidade de Ataque",
                    $"{p} Velocidade de Ataque",
                    $"{p} Attack Speed",
                    $"{p} Vitesse d'Attaque",
                    $"{p} Angriffsgeschwindigkeit",
                    $"{p} 攻击速度",
                    $"{p} سرعة الهجوم"));
            }
            if (m.KnockbackMeters > 0f)
            {
                string kb = Dec(m.KnockbackMeters);
                lines.Add(Pick(lang,
                    $"+{kb} m de Recuo no crítico",
                    $"+{kb} m de Recuo no crítico",
                    $"+{kb} m Knockback on crit",
                    $"+{kb} m de Recul sur coup critique",
                    $"+{kb} m Rückstoß bei Krit",
                    $"+{kb} m 暴击击退",
                    $"+{kb} م إبعاد عند الضربة الحاسمة"));
            }
            if (debuffRes > 0f)
            {
                string p = Pct(debuffRes);
                lines.Add(Pick(lang,
                    $"{p} Resistência a Debuffs",
                    $"{p} Resistência a Debuffs",
                    $"{p} Debuff Resistance",
                    $"{p} Résistance aux Malus",
                    $"{p} Debuff-Widerstand",
                    $"{p} 减益抗性",
                    $"{p} مقاومة التأثيرات السلبية"));
            }
            if (m.CooldownReductionPercent > 0f)
            {
                string cdr = Math.Round(m.CooldownReductionPercent * 100f).ToString(CultureInfo.InvariantCulture);
                lines.Add(Pick(lang,
                    $"-{cdr}% Tempo de Recarga",
                    $"-{cdr}% Tempo de Recarga",
                    $"-{cdr}% Skill Cooldown",
                    $"-{cdr}% Temps de Recharge",
                    $"-{cdr}% Abklingzeit",
                    $"-{cdr}% 技能冷却",
                    $"-{cdr}% وقت تهدئة المهارات"));
            }
            if (critChance > 0f)
            {
                string p = Pct(critChance);
                lines.Add(Pick(lang,
                    $"{p} Chance de Crítico",
                    $"{p} Chance de Crítico",
                    $"{p} Critical Chance",
                    $"{p} Chances de Coup Critique",
                    $"{p} Kritische Trefferchance",
                    $"{p} 暴击率",
                    $"{p} فرصة الضربة الحاسمة"));
            }
            if (m.HealingBonusPercent > 0f)
            {
                string p = Pct(m.HealingBonusPercent);
                lines.Add(Pick(lang,
                    $"{p} Cura e Regeneração em Combate",
                    $"{p} Cura e Regeneração em Combate",
                    $"{p} Healing and Combat Regeneration",
                    $"{p} Soins et Régénération en Combat",
                    $"{p} Heilung und Kampfregeneration",
                    $"{p} 治疗与战斗再生",
                    $"{p} الشفاء والتجدد في القتال"));
            }
            if (m.AllElementalResistPercent > 0f)
            {
                string p = Pct(m.AllElementalResistPercent);
                lines.Add(Pick(lang,
                    $"{p} Resistência Elemental",
                    $"{p} Resistência Elemental",
                    $"{p} Elemental Resistance",
                    $"{p} Résistance Élémentaire",
                    $"{p} Elementarwiderstand",
                    $"{p} 元素抗性",
                    $"{p} المقاومة العنصرية"));
            }
            if (cd.FragmentNumber == 7)
            {
                string full = Pct(DestinyCrystalGems.FullAwakeningDamageBonus);
                lines.Add(Pick(lang,
                    $"Com os 7 cristais: Despertar Completo ({full} Dano Físico e Mágico)",
                    $"Com os 7 cristais: Despertar Completo ({full} Dano Físico e Mágico)",
                    $"With all 7 crystals: Full Awakening ({full} Physical and Magic Damage)",
                    $"Avec les 7 cristaux : Éveil Complet ({full} Dégâts Physiques et Magiques)",
                    $"Mit allen 7 Kristallen: Vollständiges Erwachen ({full} Physischer und Magischer Schaden)",
                    $"集齐 7 颗水晶：完全觉醒（{full} 物理与魔法伤害）",
                    $"مع البلورات السبع جميعها: الصحوة الكاملة ({full} ضرر جسدي وسحري)"));
            }

            return lines.ToArray();
        }

        /// <summary>Resumo de lore e bônus de aura do Cristal do Destino nos 7 idiomas oficiais.</summary>
        public static string GetCrystalLoreSummary(string crystalId, GameLanguage lang)
        {
            var cd = DestinyCrystalCatalog.GetById(crystalId);
            if (cd == null)
                return string.Empty;

            switch (cd.FragmentNumber)
            {
                case 1:
                    return Pick(lang,
                        "Consolida a lâmina física (+8% Dano Físico e quebra de armadura).",
                        "Consolida a lâmina física (+8% Dano Físico e quebra de armadura).",
                        "Consolidates the physical blade (+8% Physical Damage and armor break).",
                        "Consolide la lame physique (+8% Dégâts Physiques et brise-armure).",
                        "Festigt die physische Klinge (+8% Physischer Schaden und Rüstungsbruch).",
                        "稳固物理剑锋（+8% 物理伤害与破甲）。",
                        "يعزز النصل الجسدي (+8% ضرر جسدي واختراق الدرع).");
                case 2:
                    return Pick(lang,
                        "Imbui a lâmina em núcleo solar (+10% Dano Ígneo e Queimadura).",
                        "Imbui a lâmina em núcleo solar (+10% Dano Ígneo e Queimadura).",
                        "Imbues the blade with a solar core (+10% Fire Damage and Burn).",
                        "Imprègne la lame d'un cœur solaire (+10% Dégâts de Feu et Brûlure).",
                        "Durchdringt die Klinge mit einem Sonnenkern (+10% Feuerschaden und Verbrennung).",
                        "为剑身注入太阳核心（+10% 火焰伤害与灼烧）。",
                        "يشبع النصل بنواة شمسية (+10% ضرر ناري وحرق).");
                case 3:
                    return Pick(lang,
                        "Acelera o pulso cinético (+12% Velocidade de Ataque e Recuo).",
                        "Acelera o pulso cinético (+12% Velocidade de Ataque e Recuo).",
                        "Accelerates the kinetic pulse (+12% Attack Speed and Knockback).",
                        "Accélère l'impulsion cinétique (+12% Vitesse d'Attaque et Recul).",
                        "Beschleunigt den kinetischen Impuls (+12% Angriffsgeschwindigkeit und Rückstoß).",
                        "加速动能脉冲（+12% 攻击速度与击退）。",
                        "يسرّع النبض الحركي (+12% سرعة الهجوم والإبعاد).");
                case 4:
                    return Pick(lang,
                        "Ancora a memória temporal (+15% Resistência a Debuffs e Recarga).",
                        "Ancora a memória temporal (+15% Resistência a Debuffs e Recarga).",
                        "Anchors temporal memory (+15% Debuff Resistance and Cooldown).",
                        "Ancre la mémoire temporelle (+15% Résistance aux Malus et Recharge).",
                        "Verankert das Zeitgedächtnis (+15% Debuff-Widerstand und Abklingzeit).",
                        "锚定时间记忆（+15% 减益抗性与冷却缩减）。",
                        "يرسّخ الذاكرة الزمنية (+15% مقاومة التأثيرات السلبية وتقليل التهدئة).");
                case 5:
                    return Pick(lang,
                        "Prevê falhas inimigas (+10% Crítico e Penetração Mágica).",
                        "Prevê falhas inimigas (+10% Crítico e Penetração Mágica).",
                        "Foresees enemy flaws (+10% Critical and Magic Penetration).",
                        "Prédit les failles ennemies (+10% Coup Critique et Pénétration Magique).",
                        "Sieht gegnerische Schwächen voraus (+10% Kritische Chance und Magiedurchdringung).",
                        "预见敌方破绽（+10% 暴击率与魔法穿透）。",
                        "يتنبأ بثغرات العدو (+10% ضربة حاسمة واختراق سحري).");
                case 6:
                    return Pick(lang,
                        "Pulso vital da Copa-Mãe (+10% Cura e Regeneração em Combate).",
                        "Pulso vital da Copa-Mãe (+10% Cura e Regeneração em Combate).",
                        "Vital pulse of the Mother Canopy (+10% Healing and Regeneration in Combat).",
                        "Pouls vital de la Canopée-Mère (+10% Soins et Régénération en Combat).",
                        "Vitalpuls der Mutterkrone (+10% Heilung und Kampfregeneration).",
                        "母林冠的生命脉动（+10% 治疗与战斗再生）。",
                        "النبض الحيوي للمظلة الأم (+10% الشفاء والتجدد في القتال).");
                case 7:
                    return Pick(lang,
                        "Unifica Luz e Sombra — Despertar Completo da Espada do Destino.",
                        "Unifica Luz e Sombra — Despertar Completo da Espada do Destino.",
                        "Unites Light and Shadow — Full Awakening of the Sword of Destiny.",
                        "Unifie Lumière et Ombre — Éveil Complet de l'Épée du Destin.",
                        "Vereint Licht und Schatten — Vollständiges Erwachen des Schicksalsschwerts.",
                        "统合光明与暗影 — 命运之剑完全觉醒。",
                        "يوحّد النور والظل — الصحوة الكاملة لسيف القدر.");
                default:
                    return string.Empty;
            }
        }

        /// <summary>Selo do encaixe do Cristal do Destino na Espada do Destino nos 7 idiomas oficiais.</summary>
        public static string FormatCrystalSocketedBadge(int socketNumber, int totalSockets, GameLanguage lang)
        {
            int safeTotal = Math.Max(1, totalSockets);
            int safeSocket = Math.Max(1, socketNumber);
            string crystalTitle = Pick(lang,
                "Cristal do Destino",
                "Cristal do Destino",
                "Destiny Crystal",
                "Cristal du Destin",
                "Schicksalskristall",
                "命运水晶",
                "بلورة القدر");
            string slotWord = Pick(lang,
                "encaixe",
                "encaixe",
                "socket",
                "châsse",
                "Sockel",
                "镶嵌槽",
                "مقبس");
            return $"{HistoricalItemRules.TierLabel(lang)} · {crystalTitle} · {slotWord} {safeSocket}/{safeTotal}";
        }
    }
}
