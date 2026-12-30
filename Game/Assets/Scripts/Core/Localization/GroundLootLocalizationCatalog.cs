using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Catálogo puro de localização nos 7 idiomas oficiais (<see cref="GameLanguage.BR"/>,
    /// <see cref="GameLanguage.PT"/>, <see cref="GameLanguage.EN"/>, <see cref="GameLanguage.FR"/>,
    /// <see cref="GameLanguage.AL"/>, <see cref="GameLanguage.CH"/>, <see cref="GameLanguage.AR"/>)
    /// para o dock lateral de saque próximo no chão.
    /// 100% C# puro sem dependência de UnityEngine, zero emojis/glifos proibidos e zero
    /// Arabic Presentation Forms (U+FB50..U+FEFF).
    /// </summary>
    public static class GroundLootLocalizationCatalog
    {
        private static readonly GameLanguage[] SupportedLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        /// <summary>Todos os 7 idiomas suportados oficialmente pelo dock lateral de saque.</summary>
        public static IReadOnlyList<GameLanguage> AllLanguages => SupportedLanguages;

        /// <summary>Cabeçalho da seção de saque próximo no trilho lateral.</summary>
        public static string SectionHeader(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR: return "SAQUE PRÓXIMO";
                case GameLanguage.PT: return "SAQUE PRÓXIMO";
                case GameLanguage.EN: return "NEARBY LOOT";
                case GameLanguage.FR: return "BUTIN PROCHE";
                case GameLanguage.AL: return "BEUTE IN DER NÄHE";
                case GameLanguage.CH: return "附近战利品";
                case GameLanguage.AR: return "غنيمة قريبة";
                default:              return "SAQUE PRÓXIMO";
            }
        }

        /// <summary>Verbo curto de ação para coletar um item do chão.</summary>
        public static string PickUpVerb(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR: return "Pegar";
                case GameLanguage.PT: return "Apanhar";
                case GameLanguage.EN: return "Pick up";
                case GameLanguage.FR: return "Ramasser";
                case GameLanguage.AL: return "Aufheben";
                case GameLanguage.CH: return "拾取";
                case GameLanguage.AR: return "التقاط";
                default:              return "Pegar";
            }
        }

        /// <summary>Formata a ação principal de coleta (ex.: "Pegar Espada ×2").</summary>
        public static string FormatPickupAction(string translatedItemName, int quantity, GameLanguage lang)
        {
            string name = ResolveItemNameFallback(translatedItemName, lang);
            string qtySuffix = quantity > 1 ? $" ×{quantity}" : string.Empty;
            switch (lang)
            {
                case GameLanguage.BR: return $"{PickUpVerb(GameLanguage.BR)} {name}{qtySuffix}";
                case GameLanguage.PT: return $"{PickUpVerb(GameLanguage.PT)} {name}{qtySuffix}";
                case GameLanguage.EN: return $"{PickUpVerb(GameLanguage.EN)} {name}{qtySuffix}";
                case GameLanguage.FR: return $"{PickUpVerb(GameLanguage.FR)} {name}{qtySuffix}";
                case GameLanguage.AL: return $"{PickUpVerb(GameLanguage.AL)} {name}{qtySuffix}";
                case GameLanguage.CH: return $"{PickUpVerb(GameLanguage.CH)} {name}{qtySuffix}";
                case GameLanguage.AR: return $"{PickUpVerb(GameLanguage.AR)} {name}{qtySuffix}";
                default:              return $"{PickUpVerb(GameLanguage.BR)} {name}{qtySuffix}";
            }
        }

        /// <summary>Formata o aviso de item ainda protegido por janela de dono.</summary>
        public static string FormatProtected(int secondsRemaining, string translatedItemName, GameLanguage lang)
        {
            int secs = Math.Max(0, secondsRemaining);
            string name = ResolveItemNameFallback(translatedItemName, lang);
            switch (lang)
            {
                case GameLanguage.BR: return $"Protegido ({secs}s): {name}";
                case GameLanguage.PT: return $"Protegido ({secs}s): {name}";
                case GameLanguage.EN: return $"Protected ({secs}s): {name}";
                case GameLanguage.FR: return $"Protégé ({secs}s) : {name}";
                case GameLanguage.AL: return $"Geschützt ({secs}s): {name}";
                case GameLanguage.CH: return $"受保护 ({secs}s): {name}";
                case GameLanguage.AR: return $"محمي ({secs}ث): {name}";
                default:              return $"Protegido ({secs}s): {name}";
            }
        }

        /// <summary>Formata o aviso de item privado de outro jogador.</summary>
        public static string FormatPrivate(string translatedItemName, GameLanguage lang)
        {
            string name = ResolveItemNameFallback(translatedItemName, lang);
            switch (lang)
            {
                case GameLanguage.BR: return $"Privado: {name}";
                case GameLanguage.PT: return $"Privado: {name}";
                case GameLanguage.EN: return $"Private: {name}";
                case GameLanguage.FR: return $"Privé : {name}";
                case GameLanguage.AL: return $"Privat: {name}";
                case GameLanguage.CH: return $"私有: {name}";
                case GameLanguage.AR: return $"خاص: {name}";
                default:              return $"Privado: {name}";
            }
        }

        /// <summary>Formata a contagem total de itens próximos no cabeçalho do dock.</summary>
        public static string FormatNearbyCount(int totalCount, GameLanguage lang)
        {
            int n = Math.Max(0, totalCount);
            switch (lang)
            {
                case GameLanguage.BR: return n == 1 ? "1 item" : $"{n} itens";
                case GameLanguage.PT: return n == 1 ? "1 item" : $"{n} itens";
                case GameLanguage.EN: return n == 1 ? "1 item" : $"{n} items";
                case GameLanguage.FR: return n == 1 ? "1 objet" : $"{n} objets";
                case GameLanguage.AL: return n == 1 ? "1 Objekt" : $"{n} Objekte";
                case GameLanguage.CH: return $"{n} 件物品";
                case GameLanguage.AR: return n == 1 ? "1 عنصر" : $"{n} عناصر";
                default:              return n == 1 ? "1 item" : $"{n} itens";
            }
        }

        /// <summary>Formata o indicador de itens extras coletáveis em área (vacuum).</summary>
        public static string FormatVacuumBonus(int extraCount, GameLanguage lang)
        {
            int n = Math.Max(0, extraCount);
            switch (lang)
            {
                case GameLanguage.BR: return $"+{n} ao alcance";
                case GameLanguage.PT: return $"+{n} ao alcance";
                case GameLanguage.EN: return $"+{n} in range";
                case GameLanguage.FR: return $"+{n} à portée";
                case GameLanguage.AL: return $"+{n} in Reichweite";
                case GameLanguage.CH: return $"+{n} 在范围内";
                case GameLanguage.AR: return $"+{n} ضمن النطاق";
                default:              return $"+{n} ao alcance";
            }
        }

        /// <summary>Formata o rodapé de itens excedentes ainda no chão além das linhas visíveis.</summary>
        public static string FormatOverflowMore(int hiddenCount, GameLanguage lang)
        {
            int n = Math.Max(0, hiddenCount);
            switch (lang)
            {
                case GameLanguage.BR: return $"+{n} mais no chão";
                case GameLanguage.PT: return $"+{n} mais no chão";
                case GameLanguage.EN: return $"+{n} more on ground";
                case GameLanguage.FR: return $"+{n} de plus au sol";
                case GameLanguage.AL: return $"+{n} weitere am Boden";
                case GameLanguage.CH: return $"地面还有 +{n} 件";
                case GameLanguage.AR: return $"+{n} إضافية على الأرض";
                default:              return $"+{n} mais no chão";
            }
        }

        /// <summary>Dica em texto puro de interação por tecla ou clique (sem emojis ou estrelas).</summary>
        public static string FormatKeyOrClickHint(string keycap, GameLanguage lang)
        {
            string key = string.IsNullOrWhiteSpace(keycap) ? "F" : keycap.Trim();
            switch (lang)
            {
                case GameLanguage.BR: return $"PRESSIONE [{key}] OU CLIQUE";
                case GameLanguage.PT: return $"PRIMA [{key}] OU CLIQUE";
                case GameLanguage.EN: return $"PRESS [{key}] OR CLICK";
                case GameLanguage.FR: return $"APPUYEZ SUR [{key}] OU CLIQUEZ";
                case GameLanguage.AL: return $"[{key}] DRÜCKEN ODER KLICKEN";
                case GameLanguage.CH: return $"按 [{key}] 或点击";
                case GameLanguage.AR: return $"اضغط [{key}] أو انقر";
                default:              return $"PRESSIONE [{key}] OU CLIQUE";
            }
        }

        /// <summary>
        /// Rótulo localizado da raridade <see cref="EquipmentRarityTier"/> (ou "Histórico" quando
        /// <paramref name="isHistorical"/> é verdadeiro), alinhado ao glossário de
        /// <c>TreasureChestModalTextCatalog</c>.
        /// </summary>
        public static string RarityLabel(EquipmentRarityTier rarity, GameLanguage lang, bool isHistorical = false)
        {
            if (isHistorical)
            {
                switch (lang)
                {
                    case GameLanguage.BR: return "Histórico";
                    case GameLanguage.PT: return "Histórico";
                    case GameLanguage.EN: return "Historical";
                    case GameLanguage.FR: return "Historique";
                    case GameLanguage.AL: return "Historisch";
                    case GameLanguage.CH: return "历史";
                    case GameLanguage.AR: return "تاريخي";
                    default:              return "Histórico";
                }
            }

            switch (lang)
            {
                case GameLanguage.BR:
                    switch (rarity)
                    {
                        case EquipmentRarityTier.Rare:           return "Raro";
                        case EquipmentRarityTier.Epic:           return "Épico";
                        case EquipmentRarityTier.Legendary:      return "Lendário";
                        case EquipmentRarityTier.UltraLegendary: return "Ultralendário";
                        case EquipmentRarityTier.Unique:         return "Único";
                        case EquipmentRarityTier.BossUnique:     return "Único de Chefe";
                        case EquipmentRarityTier.Normal:
                        default:                                 return "Normal";
                    }
                case GameLanguage.PT:
                    switch (rarity)
                    {
                        case EquipmentRarityTier.Rare:           return "Raro";
                        case EquipmentRarityTier.Epic:           return "Épico";
                        case EquipmentRarityTier.Legendary:      return "Lendário";
                        case EquipmentRarityTier.UltraLegendary: return "Ultralendário";
                        case EquipmentRarityTier.Unique:         return "Único";
                        case EquipmentRarityTier.BossUnique:     return "Único de Chefe";
                        case EquipmentRarityTier.Normal:
                        default:                                 return "Normal";
                    }
                case GameLanguage.EN:
                    switch (rarity)
                    {
                        case EquipmentRarityTier.Rare:           return "Rare";
                        case EquipmentRarityTier.Epic:           return "Epic";
                        case EquipmentRarityTier.Legendary:      return "Legendary";
                        case EquipmentRarityTier.UltraLegendary: return "Ultra Legendary";
                        case EquipmentRarityTier.Unique:         return "Unique";
                        case EquipmentRarityTier.BossUnique:     return "Boss Unique";
                        case EquipmentRarityTier.Normal:
                        default:                                 return "Normal";
                    }
                case GameLanguage.FR:
                    switch (rarity)
                    {
                        case EquipmentRarityTier.Rare:           return "Rare";
                        case EquipmentRarityTier.Epic:           return "Épique";
                        case EquipmentRarityTier.Legendary:      return "Légendaire";
                        case EquipmentRarityTier.UltraLegendary: return "Ultralégendaire";
                        case EquipmentRarityTier.Unique:         return "Unique";
                        case EquipmentRarityTier.BossUnique:     return "Unique de Boss";
                        case EquipmentRarityTier.Normal:
                        default:                                 return "Normal";
                    }
                case GameLanguage.AL:
                    switch (rarity)
                    {
                        case EquipmentRarityTier.Rare:           return "Selten";
                        case EquipmentRarityTier.Epic:           return "Episch";
                        case EquipmentRarityTier.Legendary:      return "Legendär";
                        case EquipmentRarityTier.UltraLegendary: return "Ultralegendär";
                        case EquipmentRarityTier.Unique:         return "Einzigartig";
                        case EquipmentRarityTier.BossUnique:     return "Boss-Unikat";
                        case EquipmentRarityTier.Normal:
                        default:                                 return "Normal";
                    }
                case GameLanguage.CH:
                    switch (rarity)
                    {
                        case EquipmentRarityTier.Rare:           return "稀有";
                        case EquipmentRarityTier.Epic:           return "史诗";
                        case EquipmentRarityTier.Legendary:      return "传说";
                        case EquipmentRarityTier.UltraLegendary: return "超传说";
                        case EquipmentRarityTier.Unique:         return "独特";
                        case EquipmentRarityTier.BossUnique:     return "首领专属";
                        case EquipmentRarityTier.Normal:
                        default:                                 return "普通";
                    }
                case GameLanguage.AR:
                    switch (rarity)
                    {
                        case EquipmentRarityTier.Rare:           return "نادر";
                        case EquipmentRarityTier.Epic:           return "ملحمي";
                        case EquipmentRarityTier.Legendary:      return "أسطوري";
                        case EquipmentRarityTier.UltraLegendary: return "فائق الأسطورية";
                        case EquipmentRarityTier.Unique:         return "فريد";
                        case EquipmentRarityTier.BossUnique:     return "فريد للزعيم";
                        case EquipmentRarityTier.Normal:
                        default:                                 return "عادي";
                    }
                default:
                    switch (rarity)
                    {
                        case EquipmentRarityTier.Rare:           return "Raro";
                        case EquipmentRarityTier.Epic:           return "Épico";
                        case EquipmentRarityTier.Legendary:      return "Lendário";
                        case EquipmentRarityTier.UltraLegendary: return "Ultralendário";
                        case EquipmentRarityTier.Unique:         return "Único";
                        case EquipmentRarityTier.BossUnique:     return "Único de Chefe";
                        case EquipmentRarityTier.Normal:
                        default:                                 return "Normal";
                    }
            }
        }

        /// <summary>
        /// Traduz um nome bruto de item apenas para leitura usando os catálogos existentes
        /// (<see cref="EnglishTextCatalog"/> e <see cref="MultiLanguageTextCatalog"/>),
        /// preservando pilhas de moeda SOB intactas.
        /// </summary>
        public static string TranslateItemNameReadOnly(string rawItemName, GameLanguage lang)
        {
            if (string.IsNullOrWhiteSpace(rawItemName))
                return string.Empty;

            if (rawItemName.TrimEnd().EndsWith(" SOB", StringComparison.OrdinalIgnoreCase))
                return rawItemName;

            switch (lang)
            {
                case GameLanguage.BR:
                    return rawItemName;
                case GameLanguage.EN:
                    return EnglishTextCatalog.Translate(rawItemName);
                case GameLanguage.PT:
                case GameLanguage.FR:
                case GameLanguage.AL:
                case GameLanguage.CH:
                case GameLanguage.AR:
                    return MultiLanguageTextCatalog.Translate(rawItemName, lang);
                default:
                    return rawItemName;
            }
        }

        /// <summary>
        /// True para idiomas cujos glifos (CJK / Árabe) exigem fonte Unicode de fallback na UI.
        /// </summary>
        public static bool RequiresUnicodeFallbackFont(GameLanguage lang)
        {
            return lang == GameLanguage.CH || lang == GameLanguage.AR;
        }

        private static string ResolveItemNameFallback(string translatedItemName, GameLanguage lang)
        {
            if (!string.IsNullOrWhiteSpace(translatedItemName))
                return translatedItemName.Trim();

            switch (lang)
            {
                case GameLanguage.BR: return "Item";
                case GameLanguage.PT: return "Item";
                case GameLanguage.EN: return "Item";
                case GameLanguage.FR: return "Objet";
                case GameLanguage.AL: return "Gegenstand";
                case GameLanguage.CH: return "物品";
                case GameLanguage.AR: return "غرض";
                default:              return "Item";
            }
        }
    }
}
