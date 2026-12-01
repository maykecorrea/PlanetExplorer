using System;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Catálogo puro (sem Unity) que vincula o vídeo de abertura 1080p legendado
    /// ao idioma selecionado pelo jogador na abertura do jogo (ou nas Configurações).
    /// - Português do Brasil (BR) EXCLUSIVAMENTE: abertura_planet_discover_v5_PTBR_legendado_1080p.mp4
    /// - Inglês (EN) e TODOS os demais idiomas (PT, FR, AL, CH, AR): abertura_planet_discover_v5_EN_legendado_1080p.mp4
    /// </summary>
    public static class OpeningVideoCatalog
    {
        public const string OpeningVideoPtBrFileName = "abertura_planet_discover_v5_PTBR_legendado_1080p.mp4";
        public const string OpeningVideoEnFileName = "abertura_planet_discover_v5_EN_legendado_1080p.mp4";

        public const string OpeningVideoPtBrRelativePath = "Videos/" + OpeningVideoPtBrFileName;
        public const string OpeningVideoEnRelativePath = "Videos/" + OpeningVideoEnFileName;

        /// <summary>Retorna o caminho relativo em StreamingAssets para o vídeo de abertura do idioma (BR apenas em PT-BR; todos os demais em EN).</summary>
        public static string GetOpeningVideoRelativePath(GameLanguage language)
        {
            return language == GameLanguage.BR
                ? OpeningVideoPtBrRelativePath
                : OpeningVideoEnRelativePath;
        }

        /// <summary>Retorna o vídeo alternativo caso apenas uma das versões esteja presente em disco.</summary>
        public static string GetFallbackOpeningVideoRelativePath(GameLanguage language)
        {
            return language == GameLanguage.BR
                ? OpeningVideoEnRelativePath
                : OpeningVideoPtBrRelativePath;
        }

        /// <summary>
        /// Resolve o caminho relativo existente (prioriza o idioma escolhido; usa o alternativo se só ele existir;
        /// devolve null se nenhum dos dois arquivos estiver presente).
        /// </summary>
        public static string ResolveExistingOpeningVideoRelativePath(GameLanguage language, Func<string, bool> existsPredicate)
        {
            if (existsPredicate == null) return null;

            string primary = GetOpeningVideoRelativePath(language);
            if (existsPredicate(primary)) return primary;

            string fallback = GetFallbackOpeningVideoRelativePath(language);
            if (existsPredicate(fallback)) return fallback;

            return null;
        }

        public static string GetSkipButtonLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "PULAR  \u203A\u203A  ESC";
                case GameLanguage.FR:
                    return "PASSER  \u203A\u203A  ESC";
                case GameLanguage.AL:
                    return "ÜBERSPRINGEN  \u203A\u203A  ESC";
                case GameLanguage.CH:
                    return "跳过  \u203A\u203A  ESC";
                case GameLanguage.AR:
                    return "تخطي  \u203A\u203A  ESC";
                default:
                    return "SKIP  \u203A\u203A  ESC";
            }
        }

        public static string GetLanguageNativeName(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "Português (Brasil)";
                case GameLanguage.PT: return "Português (Portugal)";
                case GameLanguage.EN: return "English";
                case GameLanguage.FR: return "Français";
                case GameLanguage.AL: return "Deutsch";
                case GameLanguage.CH: return "中文";
                case GameLanguage.AR: return "العربية (UAE)";
                default: return "Português (Brasil)";
            }
        }

        public static string GetLanguageBadgeCode(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "PT-BR";
                case GameLanguage.PT: return "PT";
                case GameLanguage.EN: return "EN";
                case GameLanguage.FR: return "FR";
                case GameLanguage.AL: return "DE";
                case GameLanguage.CH: return "ZH";
                case GameLanguage.AR: return "AR";
                default: return "PT-BR";
            }
        }

        public static string GetLanguageVideoSummary(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR:
                    return "Abertura cinematográfica 1080p legendada em Português (BR)";
                case GameLanguage.PT:
                    return "Abertura cinematográfica 1080p (legendas em Inglês)";
                case GameLanguage.EN:
                    return "1080p cinematic opening with English subtitles";
                case GameLanguage.FR:
                    return "Cinématique d'ouverture 1080p (sous-titrée EN)";
                case GameLanguage.AL:
                    return "1080p-Eröffnungsvideo (englische Untertitel)";
                case GameLanguage.CH:
                    return "1080p 开场动画（英文字幕）";
                case GameLanguage.AR:
                    return "فيديو الافتتاحية 1080p (بترجمة إنجليزية)";
                default:
                    return "1080p cinematic opening with English subtitles";
            }
        }

        public static string GetConfirmButtonLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "CONTINUAR  \u25B8";
                case GameLanguage.FR:
                    return "CONTINUER  \u25B8";
                case GameLanguage.AL:
                    return "WEITER  \u25B8";
                case GameLanguage.CH:
                    return "继续  \u25B8";
                case GameLanguage.AR:
                    return "متابعة  \u25B8";
                default:
                    return "CONTINUE  \u25B8";
            }
        }

        public static string GetOpeningLinkedStatus(GameLanguage language)
        {
            if (language == GameLanguage.BR)
                return "Vídeo de abertura vinculado: Português BR (1080p Legendado) · Pressione ESC a qualquer momento para pular";
            if (language == GameLanguage.PT)
                return "Vídeo de abertura vinculado: Inglês (1080p Legendado) · Pressione ESC a qualquer momento para pular";

            switch (language)
            {
                case GameLanguage.FR:
                    return "Vidéo d'ouverture liée : Anglais (1080p sous-titré) · Appuyez sur ESC pour passer";
                case GameLanguage.AL:
                    return "Verknüpftes Intro-Video: Englisch (1080p Untertitel) · ESC zum Überspringen";
                case GameLanguage.CH:
                    return "已关联开场视频：英文 1080p 字幕版 · 按 ESC 可跳过";
                case GameLanguage.AR:
                    return "فيديو الافتتاحية المرتبط: الإنجليزية (1080p مترجم) · اضغط ESC للتخطي";
                default:
                    return "Linked opening video: English (1080p Subtitled) · Press ESC anytime to skip";
            }
        }
    }
}
