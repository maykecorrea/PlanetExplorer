using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    public enum GraphicsResolutionTier
    {
        High = 0,
        Medium = 1,
        Low = 2
    }

    public enum HeroProtagonistGender
    {
        Male = 0,
        Female = 1
    }

    public enum GameLanguage
    {
        EN = 0,
        BR = 1,
        PT = 2,
        CH = 3,
        FR = 4,
        AL = 5,
        AR = 6
    }

    /// <summary>
    /// Gerenciador central de Configurações do Jogo (Som, Gráficos e 7 Idiomas).
    /// Persiste automaticamente em PlayerPrefs e aplica efeitos reais em Áudio e URP.
    /// </summary>
    public static class GameSettingsManager
    {
        private const string KeyMusicVol = "PD_Set_MusicVol";
        private const string KeySfxVol = "PD_Set_SfxVol";
        private const string KeyShadows = "PD_Set_Shadows";
        private const string KeySuperHd = "PD_Set_SuperHD";
        private const string KeyResTier = "PD_Set_ResTier";
        private const string KeyLanguage = "PD_Set_Language";
        private const string KeyHeroGender = "PD_Set_HeroGender";

        private static bool _loaded;

        public static float MusicVolume { get; private set; } = 0.80f;
        public static float SfxVolume { get; private set; } = 0.90f;
        public static bool ShadowsEnabled { get; private set; } = true;
        public static bool SuperHdEnabled { get; private set; } = true;
        public static GraphicsResolutionTier ResolutionTier { get; private set; } = GraphicsResolutionTier.High;
        public static GameLanguage CurrentLanguage { get; private set; } = GameLanguage.BR;
        public static HeroProtagonistGender HeroGender { get; private set; } = HeroProtagonistGender.Male;

        public static string GetHeroModelResourcePath()
        {
            EnsureLoaded();
            return HeroGender == HeroProtagonistGender.Female
                ? "Models/Characters/Hero_Female_Base"
                : "Models/Characters/Hero_Male_Base";
        }

        public static event Action OnSettingsChanged;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVol, 0.80f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVol, 0.90f));
            ShadowsEnabled = PlayerPrefs.GetInt(KeyShadows, 1) != 0;
            SuperHdEnabled = PlayerPrefs.GetInt(KeySuperHd, 1) != 0;
            ResolutionTier = (GraphicsResolutionTier)Mathf.Clamp(PlayerPrefs.GetInt(KeyResTier, (int)GraphicsResolutionTier.High), 0, 2);
            CurrentLanguage = (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(KeyLanguage, (int)GameLanguage.BR), 0, 6);
            HeroGender = (HeroProtagonistGender)Mathf.Clamp(PlayerPrefs.GetInt(KeyHeroGender, 0), 0, 1);
            ApplyAll();
        }

        public static void SetHeroGender(HeroProtagonistGender gender)
        {
            EnsureLoaded();
            HeroGender = gender;
            PlayerPrefs.SetInt(KeyHeroGender, (int)gender);
            OnSettingsChanged?.Invoke();
        }

        public static void SetMusicVolume(float value)
        {
            EnsureLoaded();
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyMusicVol, MusicVolume);
            ApplyAudio();
            OnSettingsChanged?.Invoke();
        }

        public static void SetSfxVolume(float value)
        {
            EnsureLoaded();
            SfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeySfxVol, SfxVolume);
            ApplyAudio();
            OnSettingsChanged?.Invoke();
        }

        public static void SetShadowsEnabled(bool enabled)
        {
            EnsureLoaded();
            ShadowsEnabled = enabled;
            PlayerPrefs.SetInt(KeyShadows, enabled ? 1 : 0);
            ApplyGraphics();
            OnSettingsChanged?.Invoke();
        }

        public static void SetSuperHdEnabled(bool enabled)
        {
            EnsureLoaded();
            SuperHdEnabled = enabled;
            PlayerPrefs.SetInt(KeySuperHd, enabled ? 1 : 0);
            ApplyGraphics();
            OnSettingsChanged?.Invoke();
        }

        public static void SetResolutionTier(GraphicsResolutionTier tier)
        {
            EnsureLoaded();
            ResolutionTier = tier;
            PlayerPrefs.SetInt(KeyResTier, (int)tier);
            ApplyGraphics();
            OnSettingsChanged?.Invoke();
        }

        public static void SetLanguage(GameLanguage lang)
        {
            EnsureLoaded();
            CurrentLanguage = lang;
            PlayerPrefs.SetInt(KeyLanguage, (int)lang);
            OnSettingsChanged?.Invoke();
        }

        public static void ApplyAll()
        {
            ApplyAudio();
            ApplyGraphics();
        }

        private static void ApplyAudio()
        {
            float master = Mathf.Max(MusicVolume, SfxVolume);
            AudioListener.volume = master;

            var sources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            for (int i = 0; i < sources.Length; i++)
            {
                var src = sources[i];
                if (src == null) continue;
                bool isMusic = src.loop || src.name.IndexOf("Music", StringComparison.OrdinalIgnoreCase) >= 0;
                src.volume = isMusic ? MusicVolume : SfxVolume;
            }
        }

        private static void ApplyGraphics()
        {
            QualitySettings.shadows = ShadowsEnabled ? UnityEngine.ShadowQuality.All : UnityEngine.ShadowQuality.Disable;

            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (l == null) continue;
                if (l.type == LightType.Directional)
                    l.shadows = ShadowsEnabled ? LightShadows.Soft : LightShadows.None;
            }

            float baseScale = ResolutionTier switch
            {
                GraphicsResolutionTier.High => 1.00f,
                GraphicsResolutionTier.Medium => 0.82f,
                GraphicsResolutionTier.Low => 0.65f,
                _ => 1.00f
            };
            float finalScale = SuperHdEnabled ? Mathf.Min(1.25f, baseScale * 1.15f) : baseScale;

            QualitySettings.lodBias = ResolutionTier switch
            {
                GraphicsResolutionTier.High => SuperHdEnabled ? 1.5f : 1.2f,
                GraphicsResolutionTier.Medium => 0.9f,
                GraphicsResolutionTier.Low => 0.65f,
                _ => 1.0f
            };
            QualitySettings.antiAliasing = SuperHdEnabled ? 4 : (ResolutionTier == GraphicsResolutionTier.Low ? 0 : 2);

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = finalScale;
                urp.msaaSampleCount = SuperHdEnabled ? 4 : (ResolutionTier == GraphicsResolutionTier.Low ? 1 : 2);
            }
        }

        public static string GetLanguageButtonLabel(GameLanguage lang)
        {
            return lang switch
            {
                GameLanguage.EN => "EN",
                GameLanguage.BR => "BR",
                GameLanguage.PT => "PT",
                GameLanguage.CH => "CH",
                GameLanguage.FR => "FR",
                GameLanguage.AL => "AL",
                GameLanguage.AR => "AR (UAE)",
                _ => "BR"
            };
        }

        public static string T(string key)
        {
            EnsureLoaded();
            return CurrentLanguage switch
            {
                GameLanguage.EN => key switch
                {
                    "title" => "GAME SETTINGS",
                    "sound" => "SOUND",
                    "music" => "Music",
                    "sfx" => "Effects",
                    "graphics" => "GRAPHICS",
                    "shadows" => "Shadows",
                    "superhd" => "Super HD",
                    "resolution" => "Resolution",
                    "high" => "High",
                    "medium" => "Medium",
                    "low" => "Low",
                    "languages" => "LANGUAGES",
                    "save" => "Save Progress",
                    "load" => "Load Progress",
                    "close" => "Back to Game (ESC)",
                    _ => key
                },
                GameLanguage.PT => key switch
                {
                    "title" => "DEFINIÇÕES DO JOGO",
                    "sound" => "SOM",
                    "music" => "Música",
                    "sfx" => "Efeitos",
                    "graphics" => "GRÁFICOS",
                    "shadows" => "Sombras",
                    "superhd" => "Super HD",
                    "resolution" => "Resolução",
                    "high" => "Alta",
                    "medium" => "Média",
                    "low" => "Baixa",
                    "languages" => "IDIOMAS",
                    "save" => "Guardar Progresso",
                    "load" => "Carregar Progresso",
                    "close" => "Voltar ao Jogo (ESC)",
                    _ => key
                },
                GameLanguage.CH => key switch
                {
                    "title" => "游戏设置",
                    "sound" => "声音",
                    "music" => "音乐",
                    "sfx" => "音效",
                    "graphics" => "画面",
                    "shadows" => "阴影",
                    "superhd" => "超高清",
                    "resolution" => "分辨率",
                    "high" => "高",
                    "medium" => "中",
                    "low" => "低",
                    "languages" => "语言",
                    "save" => "保存进度",
                    "load" => "读取进度",
                    "close" => "返回游戏 (ESC)",
                    _ => key
                },
                GameLanguage.FR => key switch
                {
                    "title" => "PARAMÈTRES DU JEU",
                    "sound" => "SON",
                    "music" => "Musique",
                    "sfx" => "Effets",
                    "graphics" => "GRAPHIQUES",
                    "shadows" => "Ombres",
                    "superhd" => "Super HD",
                    "resolution" => "Résolution",
                    "high" => "Haute",
                    "medium" => "Moyenne",
                    "low" => "Basse",
                    "languages" => "LANGUES",
                    "save" => "Sauvegarder",
                    "load" => "Charger",
                    "close" => "Retour au Jeu (ESC)",
                    _ => key
                },
                GameLanguage.AL => key switch
                {
                    "title" => "SPIELEINSTELLUNGEN",
                    "sound" => "TON",
                    "music" => "Musik",
                    "sfx" => "Effekte",
                    "graphics" => "GRAFIK",
                    "shadows" => "Schatten",
                    "superhd" => "Super HD",
                    "resolution" => "Auflösung",
                    "high" => "Hoch",
                    "medium" => "Mittel",
                    "low" => "Niedrig",
                    "languages" => "SPRACHEN",
                    "save" => "Speichern",
                    "load" => "Laden",
                    "close" => "Zurück zum Spiel (ESC)",
                    _ => key
                },
                GameLanguage.AR => key switch
                {
                    "title" => "إعدادات اللعبة (UAE)",
                    "sound" => "الصوت",
                    "music" => "الموسيقى",
                    "sfx" => "المؤثرات",
                    "graphics" => "الرسوميات",
                    "shadows" => "الظلال",
                    "superhd" => "فائق الدقة HD",
                    "resolution" => "الدقة",
                    "high" => "عالية",
                    "medium" => "متوسطة",
                    "low" => "منخفضة",
                    "languages" => "اللغات",
                    "save" => "حفظ التقدم",
                    "load" => "تحميل التقدم",
                    "close" => "العودة للعبة (ESC)",
                    _ => key
                },
                _ => key switch // BR (Padrão)
                {
                    "title" => "CONFIGURAÇÕES DO GAME",
                    "sound" => "SOM",
                    "music" => "Música",
                    "sfx" => "Efeitos",
                    "graphics" => "GRÁFICOS",
                    "shadows" => "Sombras",
                    "superhd" => "Super HD",
                    "resolution" => "Resolução",
                    "high" => "Alta",
                    "medium" => "Média",
                    "low" => "Baixa",
                    "languages" => "IDIOMAS",
                    "save" => "Salvar Progresso",
                    "load" => "Carregar Progresso",
                    "close" => "Voltar ao Jogo (ESC)",
                    _ => key
                }
            };
        }
    }
}
