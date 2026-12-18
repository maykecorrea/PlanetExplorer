using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Catálogo dedicado de localização nos 7 idiomas oficiais do Planet Discover
    /// (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>, <see cref="GameLanguage.EN"/>,
    /// <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>, <see cref="GameLanguage.CH"/>,
    /// <see cref="GameLanguage.AR"/>) para o botão AAA da Espada Cósmica de Ataque Automático no HUD.
    /// 100% C# puro em <c>PlanetDiscover.Core</c> (sem dependência de UnityEngine).
    /// </summary>
    public static class AutoAttackLocalizationCatalog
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

        /// <summary>Todos os 7 idiomas suportados oficialmente pelo botão de Ataque Automático.</summary>
        public static IReadOnlyList<GameLanguage> AllLanguages => SupportedLanguages;

        /// <summary>
        /// Rótulo principal exibido na pílula sob o medalhão da espada cósmica no idioma ativo.
        /// Nunca retorna placeholders fixos como "AUTO" ou "AUTO ON".
        /// </summary>
        public static string GetButtonLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "AUTO ATAQUE";
                case GameLanguage.PT: return "AUTO ATAQUE";
                case GameLanguage.EN: return "AUTO ATTACK";
                case GameLanguage.FR: return "ATTAQUE AUTO";
                case GameLanguage.AL: return "AUTO-ANGRIFF";
                case GameLanguage.CH: return "自动攻击";
                case GameLanguage.AR: return "هجوم تلقائي";
                default:              return "AUTO ATAQUE";
            }
        }

        /// <summary>
        /// Texto base do tooltip com atalho de teclado localizado nos 7 idiomas.
        /// </summary>
        public static string GetTooltipBase(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "Ataque Automático [Espaço]";
                case GameLanguage.PT: return "Ataque Automático [Espaço]";
                case GameLanguage.EN: return "Auto-Attack [Space]";
                case GameLanguage.FR: return "Attaque Automatique [Espace]";
                case GameLanguage.AL: return "Auto-Angriff [Leertaste]";
                case GameLanguage.CH: return "自动攻击 [空格]";
                case GameLanguage.AR: return "هجوم تلقائي [مسافة]";
                default:              return "Ataque Automático [Espaço]";
            }
        }

        /// <summary>
        /// Indicador curto de estado (Ligado / Desligado) localizado nos 7 idiomas.
        /// </summary>
        public static string GetStateWord(GameLanguage language, bool enabled)
        {
            switch (language)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return enabled ? "ATIVO" : "DESATIVADO";
                case GameLanguage.EN: return enabled ? "ON" : "OFF";
                case GameLanguage.FR: return enabled ? "ACTIVÉ" : "DÉSACTIVÉ";
                case GameLanguage.AL: return enabled ? "AKTIV" : "AUS";
                case GameLanguage.CH: return enabled ? "已开启" : "已关闭";
                case GameLanguage.AR: return enabled ? "مفعل" : "متوقف";
                default:              return enabled ? "ATIVO" : "DESATIVADO";
            }
        }

        /// <summary>
        /// Tooltip completo exibido no hover do medalhão de Ataque Automático.
        /// </summary>
        public static string GetTooltip(GameLanguage language, bool enabled)
        {
            return GetTooltipBase(language) + " · " + GetStateWord(language, enabled);
        }

        /// <summary>
        /// True para idiomas cujos glifos (CJK / Árabe) exigem fonte Unicode de fallback no uGUI Text
        /// (pois a fonte estilizada latina PlanetDiscoverCosmicTitle não contém glifos CH/AR).
        /// </summary>
        public static bool RequiresUnicodeFallbackFont(GameLanguage language)
        {
            return language == GameLanguage.CH || language == GameLanguage.AR;
        }

        /// <summary>
        /// Largura recomendada (px lógicos) da pílula de rótulo sob o medalhão (74×74) para caber
        /// confortavelmente sem corte e sem ultrapassar a margem direita da tela 1920×1080.
        /// </summary>
        public static float GetPreferredPillWidth(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.CH: return 82f;
                case GameLanguage.AR: return 90f;
                case GameLanguage.FR:
                case GameLanguage.AL: return 94f;
                default:              return 92f;
            }
        }

        /// <summary>
        /// Tamanho de fonte calibrado (px) para leitura nítida em linha única dentro da pílula em todos os 7 idiomas.
        /// </summary>
        public static int GetPreferredPillFontSize(GameLanguage language)
        {
            return language == GameLanguage.CH ? 11 : 10;
        }

        /// <summary>
        /// Largura recomendada (px lógicos) do balão de tooltip lateral para evitar quebra ou corte.
        /// </summary>
        public static float GetPreferredTooltipWidth(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.FR: return 296f;
                case GameLanguage.BR:
                case GameLanguage.PT: return 284f;
                case GameLanguage.AL: return 268f;
                case GameLanguage.CH: return 212f;
                case GameLanguage.AR: return 236f;
                default:              return 232f;
            }
        }
    }
}
