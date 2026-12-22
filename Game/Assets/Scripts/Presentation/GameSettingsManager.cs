using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PlanetDiscover.Presentation.Input;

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

    /// <summary>
    /// Gerenciador central de Configurações do Jogo (Som, Gráficos, Controles/Sensibilidade da Nave e 7 Idiomas).
    /// Persiste automaticamente em PlayerPrefs e aplica efeitos reais em Áudio, Nave e URP.
    /// </summary>
    public static class GameSettingsManager
    {
        private const string KeyMusicVol = "PD_Set_MusicVol";
        private const string KeySfxVol = "PD_Set_SfxVol";
        public const string KeyAmbientVol = "PD_Set_AmbientVol";
        public const string KeyVoiceVol = VoiceLineService.VoiceVolumePrefKey;
        private const string KeyShadows = "PD_Set_Shadows";
        private const string KeySuperHd = "PD_Set_SuperHD";
        private const string KeyResTier = "PD_Set_ResTier";
        private const string KeyLanguage = "PD_Set_Language";
        private const string KeyHeroGender = "PD_Set_HeroGender";
        private const string KeyInventorySortMode = "PD_Set_InventorySortMode";
        private const string KeyFullscreen = "PD_Set_Fullscreen";
        private const string KeyVSync = "PD_Set_VSync";
        private const string KeyTargetFps = "PD_Set_TargetFps";
        private const string KeyBloomScale = "PD_Set_BloomScale";
        private const string KeyGamepadRumble = "PD_Set_GamepadRumble";
        private const string KeyCursorManaAura = "PD_Set_CursorManaAura";
        private const string KeyScreenShake = "PD_Set_ScreenShake";
        public const string KeyCameraFollowMode = "PD_Set_CameraFollowMode";
        public const string KeySpaceShipSensitivity = SpaceShipSteeringRules.SensitivityPrefsKey;
        public const string KeySpaceFlightTutorialSeen = "PD_Set_SpaceFlightTutorialSeen";
        private const string KeyCombatLogicJson = "PD_Set_CombatLogicJson";
        public const string KeyHideLifeCrystalHint = "PD_Set_HideLifeCrystalHint";
        public const string KeyHideManaCrystalHint = "PD_Set_HideManaCrystalHint";
        public const string KeyHideBaseHealHint = "PD_Set_HideBaseHealHint";
        public const string KeyBaseHealMapRevealed = "PD_Set_BaseHealMapRevealed";

        private static bool _loaded;

        public static float MusicVolume { get; private set; } = 0.80f;
        public static float SfxVolume { get; private set; } = 0.90f;
        /// <summary>Volume independente do canal Ambiente (vento, deserto, fogueira, caverna, chuva, loops de bioma/espaço).</summary>
        public static float AmbientVolume { get; private set; } = 0.90f;
        private static readonly HashSet<AudioSource> AmbientSources = new HashSet<AudioSource>();
        public static float VoiceVolume { get; private set; } = VoiceLineService.DefaultVoiceVolume;
        public static bool ShadowsEnabled { get; private set; } = true;
        public static bool SuperHdEnabled { get; private set; } = true;
        public static bool FullscreenEnabled { get; private set; } = true;
        public static bool VSyncEnabled { get; private set; } = true;
        public static int TargetFrameRate { get; private set; } = 120;
        /// <summary>
        /// Escala global harmonizada do Bloom HDR (0.0 = Desligado, 0.35 = Suave, 0.55 = Equilibrado AAA, 0.85 = Vibrante).
        /// Evita gráficos "estourados" de brilho!
        /// </summary>
        public static float BloomIntensityScale { get; private set; } = 0.55f;
        public static bool GamepadRumbleEnabled { get; private set; } = true;
        /// <summary>Aura azul de mana celestial no cursor de espada. Ligada por padrão.</summary>
        public static bool CursorManaAuraEnabled { get; private set; } = true;
        /// <summary>Balanço/tremor da tela (Camera Shake) ao acertar golpes, habilidades e impactos. Ligado por padrão.</summary>
        public static bool ScreenShakeEnabled { get; private set; } = true;
        /// <summary>Modo de câmera: Fluida Automática (rotação suave acompanhando o herói) ou Livre (controle manual total).</summary>
        public static CameraFollowMode CameraMode { get; private set; } = CameraFollowMode.FluidAutoFollow;
        public static event Action<CameraFollowMode> OnCameraFollowModeChanged;
        /// <summary>Sensibilidade de pilotagem da Nave-Mãe no Espaço 3D (0,3×..3,0×; padrão 1,0×).</summary>
        public static float SpaceShipSensitivity { get; private set; } = SpaceShipSteeringRules.DefaultSensitivity;
        /// <summary>True depois que o jogador já viu o tutorial introdutório do Modo Nave (exibido na 1ª entrada).</summary>
        public static bool HasSeenSpaceFlightTutorial { get; private set; } = false;
        public static GraphicsResolutionTier ResolutionTier { get; private set; } = GraphicsResolutionTier.High;
        public static GameLanguage CurrentLanguage { get; private set; } = GameLanguage.BR;
        /// <summary>Ordenação da grade do inventário (persistida): Manual / tier maior→menor / tier menor→maior.</summary>
        public static PlanetDiscover.Core.Items.InventorySortMode InventorySort { get; private set; } = PlanetDiscover.Core.Items.InventorySortMode.Manual;
        public static HeroProtagonistGender HeroGender { get; private set; } = HeroProtagonistGender.Male;
        /// <summary>False quando o jogador marca "Não visualizar mais esta dica" (vida). Persiste em PlayerPrefs.</summary>
        public static bool ShowLifeCrystalHint { get; private set; } = true;
        /// <summary>False quando o jogador marca "Não visualizar mais esta dica" (mana). Independente da dica de vida.</summary>
        public static bool ShowManaCrystalHint { get; private set; } = true;
        /// <summary>False quando o jogador marca "Não visualizar mais esta dica" (base no mapa).</summary>
        public static bool ShowBaseHealHint { get; private set; } = true;
        /// <summary>True depois que o aviso único de revelar/marcar a Base no mapa ao ficar com vida baixa já disparou 1x.</summary>
        public static bool BaseHealHintTriggeredOnce { get; private set; } = false;
        public static string ActiveCharacterProfileOverrideId { get; private set; } = string.Empty;

        public static string GetActiveHeroProfileId()
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(ActiveCharacterProfileOverrideId))
                return ActiveCharacterProfileOverrideId;
            return HeroGender == HeroProtagonistGender.Female ? "hero_princess_anu" : "hero_prince_anu";
        }

        public static string GetHeroModelResourcePath()
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(ActiveCharacterProfileOverrideId))
            {
                var profile = CharacterActionProfileCatalog.GetProfile(ActiveCharacterProfileOverrideId);
                if (profile != null && !string.IsNullOrEmpty(profile.ModelResourcePath))
                    return profile.ModelResourcePath;
            }
            return HeroGender == HeroProtagonistGender.Female
                ? "Models/Characters/Hero_Female_Base"
                : "Models/Characters/Hero_Male_Base";
        }

        public static void SetActiveCharacterProfileOverride(string profileId)
        {
            EnsureLoaded();
            ActiveCharacterProfileOverrideId = profileId ?? string.Empty;
            if (ActiveCharacterProfileOverrideId == "hero_princess_anu")
                HeroGender = HeroProtagonistGender.Female;
            else if (ActiveCharacterProfileOverrideId == "hero_prince_anu")
                HeroGender = HeroProtagonistGender.Male;
            OnSettingsChanged?.Invoke();
        }

        public static event Action OnSettingsChanged;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVol, 0.80f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVol, 0.90f));
            AmbientVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyAmbientVol, 0.90f));
            VoiceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVoiceVol, VoiceLineService.DefaultVoiceVolume));
            ShadowsEnabled = PlayerPrefs.GetInt(KeyShadows, 1) != 0;
            SuperHdEnabled = PlayerPrefs.GetInt(KeySuperHd, 1) != 0;
            FullscreenEnabled = PlayerPrefs.GetInt(KeyFullscreen, 1) != 0;
            VSyncEnabled = PlayerPrefs.GetInt(KeyVSync, 1) != 0;
            TargetFrameRate = Mathf.Clamp(PlayerPrefs.GetInt(KeyTargetFps, 120), 30, 240);
            BloomIntensityScale = Mathf.Clamp(PlayerPrefs.GetFloat(KeyBloomScale, 0.55f), 0f, 1f);
            GamepadRumbleEnabled = PlayerPrefs.GetInt(KeyGamepadRumble, 1) != 0;
            CursorManaAuraEnabled = PlayerPrefs.GetInt(KeyCursorManaAura, 1) != 0;
            ScreenShakeEnabled = PlayerPrefs.GetInt(KeyScreenShake, 1) != 0;
            CameraMode = (CameraFollowMode)Mathf.Clamp(PlayerPrefs.GetInt(KeyCameraFollowMode, (int)CameraFollowMode.FluidAutoFollow), 0, 1);
            SpaceShipSensitivity = SpaceShipSteeringRules.ClampSensitivity(
                PlayerPrefs.GetFloat(KeySpaceShipSensitivity, SpaceShipSteeringRules.DefaultSensitivity));
            HasSeenSpaceFlightTutorial = PlayerPrefs.GetInt(KeySpaceFlightTutorialSeen, 0) != 0;
            ResolutionTier = (GraphicsResolutionTier)Mathf.Clamp(PlayerPrefs.GetInt(KeyResTier, (int)GraphicsResolutionTier.High), 0, 2);
            CurrentLanguage = (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(KeyLanguage, (int)GameLanguage.BR), 0, 6);
            LocalizationCatalog.ActiveLanguage = CurrentLanguage;
            HeroGender = (HeroProtagonistGender)Mathf.Clamp(PlayerPrefs.GetInt(KeyHeroGender, 0), 0, 1);
            InventorySort = (PlanetDiscover.Core.Items.InventorySortMode)Mathf.Clamp(PlayerPrefs.GetInt(KeyInventorySortMode, 0), 0, 2);
            LoadHintPreferences();
            LoadCombatLogicSettings();
            GameInputBindings.LoadForAccount(GameInputBindings.AccountId);
            ApplyAll();
        }

        public static void SetCameraFollowMode(CameraFollowMode mode)
        {
            EnsureLoaded();
            CameraMode = mode;
            PlayerPrefs.SetInt(KeyCameraFollowMode, (int)CameraMode);
            PlayerPrefs.Save();
            OnCameraFollowModeChanged?.Invoke(CameraMode);
            OnSettingsChanged?.Invoke();
        }

        public static CameraFollowMode ToggleCameraFollowMode()
        {
            EnsureLoaded();
            var next = CameraMode == CameraFollowMode.FluidAutoFollow
                ? CameraFollowMode.FreeManual
                : CameraFollowMode.FluidAutoFollow;
            SetCameraFollowMode(next);
            return next;
        }

        public static void SetSpaceShipSensitivity(float value)
        {
            EnsureLoaded();
            SpaceShipSensitivity = SpaceShipSteeringRules.ClampSensitivity(value);
            PlayerPrefs.SetFloat(KeySpaceShipSensitivity, SpaceShipSensitivity);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void MarkSpaceFlightTutorialSeen()
        {
            EnsureLoaded();
            if (HasSeenSpaceFlightTutorial) return;
            HasSeenSpaceFlightTutorial = true;
            PlayerPrefs.SetInt(KeySpaceFlightTutorialSeen, 1);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void ResetSpaceFlightTutorial()
        {
            EnsureLoaded();
            HasSeenSpaceFlightTutorial = false;
            PlayerPrefs.DeleteKey(KeySpaceFlightTutorialSeen);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        private static void LoadCombatLogicSettings()
        {
            string raw = PlayerPrefs.GetString(KeyCombatLogicJson, "");
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    var loaded = JsonUtility.FromJson<CombatLogicSettings>(raw);
                    if (loaded != null)
                    {
                        CombatLogicSettings.Active.CopyFrom(loaded);
                        return;
                    }
                }
                catch { }
            }
            CombatLogicSettings.Active.ResetToDefaults();
        }

        public static void SaveCombatLogicSettings()
        {
            EnsureLoaded();
            try
            {
                string json = JsonUtility.ToJson(CombatLogicSettings.Active);
                PlayerPrefs.SetString(KeyCombatLogicJson, json);
                PlayerPrefs.Save();
            }
            catch { }
            CombatLogicSettings.NotifyChanged();
            OnSettingsChanged?.Invoke();
        }

        public static void SetBloomIntensityScale(float scale01)
        {
            EnsureLoaded();
            BloomIntensityScale = Mathf.Clamp01(scale01);
            PlayerPrefs.SetFloat(KeyBloomScale, BloomIntensityScale);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void SetGamepadRumbleEnabled(bool enabled)
        {
            EnsureLoaded();
            GamepadRumbleEnabled = enabled;
            PlayerPrefs.SetInt(KeyGamepadRumble, enabled ? 1 : 0);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void SetInventorySortMode(PlanetDiscover.Core.Items.InventorySortMode mode)
        {
            EnsureLoaded();
            InventorySort = mode;
            PlayerPrefs.SetInt(KeyInventorySortMode, (int)mode);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void SetCursorManaAuraEnabled(bool enabled)
        {
            EnsureLoaded();
            CursorManaAuraEnabled = enabled;
            PlayerPrefs.SetInt(KeyCursorManaAura, enabled ? 1 : 0);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void SetScreenShakeEnabled(bool enabled)
        {
            EnsureLoaded();
            ScreenShakeEnabled = enabled;
            PlayerPrefs.SetInt(KeyScreenShake, enabled ? 1 : 0);
            PlayerPrefs.Save();
            if (!enabled)
            {
                HD2DCameraRig.CancelGlobalShake();
                CombatCameraFeel.CancelShake();
            }
            OnSettingsChanged?.Invoke();
        }

        public static void ResetToDefaults()
        {
            EnsureLoaded();
            MusicVolume = 0.80f;
            SfxVolume = 0.90f;
            AmbientVolume = 0.90f;
            VoiceVolume = VoiceLineService.DefaultVoiceVolume;
            ShadowsEnabled = true;
            SuperHdEnabled = true;
            FullscreenEnabled = true;
            VSyncEnabled = true;
            TargetFrameRate = 120;
            BloomIntensityScale = 0.55f;
            GamepadRumbleEnabled = true;
            CursorManaAuraEnabled = true;
            ScreenShakeEnabled = true;
            CameraMode = CameraFollowMode.FluidAutoFollow;
            SpaceShipSensitivity = SpaceShipSteeringRules.DefaultSensitivity;
            ResolutionTier = GraphicsResolutionTier.High;
            CurrentLanguage = GameLanguage.BR;
            PlayerPrefs.SetFloat(KeyMusicVol, MusicVolume);
            PlayerPrefs.SetFloat(KeySfxVol, SfxVolume);
            PlayerPrefs.SetFloat(KeyAmbientVol, AmbientVolume);
            PlayerPrefs.SetFloat(KeyVoiceVol, VoiceVolume);
            PlayerPrefs.SetInt(KeyShadows, 1);
            PlayerPrefs.SetInt(KeySuperHd, 1);
            PlayerPrefs.SetInt(KeyFullscreen, 1);
            PlayerPrefs.SetInt(KeyVSync, 1);
            PlayerPrefs.SetInt(KeyTargetFps, TargetFrameRate);
            PlayerPrefs.SetFloat(KeyBloomScale, BloomIntensityScale);
            PlayerPrefs.SetInt(KeyGamepadRumble, 1);
            PlayerPrefs.SetInt(KeyCursorManaAura, 1);
            PlayerPrefs.SetInt(KeyScreenShake, 1);
            PlayerPrefs.SetInt(KeyCameraFollowMode, (int)CameraMode);
            PlayerPrefs.SetFloat(KeySpaceShipSensitivity, SpaceShipSensitivity);
            PlayerPrefs.SetInt(KeyResTier, (int)ResolutionTier);
            PlayerPrefs.SetInt(KeyLanguage, (int)CurrentLanguage);
            CombatLogicSettings.Active.ResetToDefaults();
            PlayerPrefs.DeleteKey(KeyCombatLogicJson);
            ResetHintPreferencesToDefaults();
            PlayerPrefs.Save();
            ApplyAll();
            OnCameraFollowModeChanged?.Invoke(CameraMode);
            OnSettingsChanged?.Invoke();
        }

        public static void SetFullscreenEnabled(bool enabled)
        {
            EnsureLoaded();
            FullscreenEnabled = enabled;
            PlayerPrefs.SetInt(KeyFullscreen, enabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyDisplayMode();
            OnSettingsChanged?.Invoke();
        }

        public static void SetVSyncEnabled(bool enabled)
        {
            EnsureLoaded();
            VSyncEnabled = enabled;
            PlayerPrefs.SetInt(KeyVSync, enabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGraphics();
            OnSettingsChanged?.Invoke();
        }

        public static void SetTargetFrameRate(int fps)
        {
            EnsureLoaded();
            TargetFrameRate = Mathf.Clamp(fps, 30, 240);
            PlayerPrefs.SetInt(KeyTargetFps, TargetFrameRate);
            PlayerPrefs.Save();
            ApplyGraphics();
            OnSettingsChanged?.Invoke();
        }

        public static void QuitGameSafely()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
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

        public static void SetAmbientVolume(float value)
        {
            EnsureLoaded();
            AmbientVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyAmbientVol, AmbientVolume);
            ApplyAudio();
            OnSettingsChanged?.Invoke();
        }

        /// <summary>Marca um AudioSource como som de ambiente: o ApplyAll não o sobrescreve; o dono aplica AmbientVolume.</summary>
        public static void RegisterAmbientSource(AudioSource src)
        {
            if (src != null) AmbientSources.Add(src);
        }

        public static void UnregisterAmbientSource(AudioSource src)
        {
            if (src != null) AmbientSources.Remove(src);
        }

        public static void SetVoiceVolume(float value)
        {
            EnsureLoaded();
            VoiceVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyVoiceVol, VoiceVolume);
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
            LocalizationCatalog.ActiveLanguage = lang;
            PlayerPrefs.SetInt(KeyLanguage, (int)lang);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void SetShowLifeCrystalHint(bool show)
        {
            EnsureLoaded();
            ShowLifeCrystalHint = show;
            if (show) PlayerPrefs.DeleteKey(KeyHideLifeCrystalHint);
            else PlayerPrefs.SetInt(KeyHideLifeCrystalHint, 1);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void SetShowManaCrystalHint(bool show)
        {
            EnsureLoaded();
            ShowManaCrystalHint = show;
            if (show) PlayerPrefs.DeleteKey(KeyHideManaCrystalHint);
            else PlayerPrefs.SetInt(KeyHideManaCrystalHint, 1);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void SetShowBaseHealHint(bool show)
        {
            EnsureLoaded();
            ShowBaseHealHint = show;
            if (show) PlayerPrefs.DeleteKey(KeyHideBaseHealHint);
            else PlayerPrefs.SetInt(KeyHideBaseHealHint, 1);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void MarkBaseHealHintTriggeredOnce()
        {
            EnsureLoaded();
            if (BaseHealHintTriggeredOnce) return;
            BaseHealHintTriggeredOnce = true;
            PlayerPrefs.SetInt(KeyBaseHealMapRevealed, 1);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void ReloadHintPreferences()
        {
            LoadHintPreferences();
        }

        public static void ResetHintPreferencesToDefaults()
        {
            ShowLifeCrystalHint = true;
            ShowManaCrystalHint = true;
            ShowBaseHealHint = true;
            BaseHealHintTriggeredOnce = false;
            PlayerPrefs.DeleteKey(KeyHideLifeCrystalHint);
            PlayerPrefs.DeleteKey(KeyHideManaCrystalHint);
            PlayerPrefs.DeleteKey(KeyHideBaseHealHint);
            PlayerPrefs.DeleteKey(KeyBaseHealMapRevealed);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        private static void LoadHintPreferences()
        {
            ShowLifeCrystalHint = PlayerPrefs.GetInt(KeyHideLifeCrystalHint, 0) == 0;
            ShowManaCrystalHint = PlayerPrefs.GetInt(KeyHideManaCrystalHint, 0) == 0;
            ShowBaseHealHint = PlayerPrefs.GetInt(KeyHideBaseHealHint, 0) == 0;
            BaseHealHintTriggeredOnce = PlayerPrefs.GetInt(KeyBaseHealMapRevealed, 0) != 0;
        }

        public static void ApplyAll()
        {
            ApplyAudio();
            ApplyGraphics();
        }

        private static void ApplyAudio()
        {
            float master = Mathf.Max(AmbientVolume, Mathf.Max(MusicVolume, Mathf.Max(SfxVolume, VoiceVolume)));
            // Cada canal (BGM, SFX, Vozes) aplica seu próprio volume 0..1; evitar atenuação quadrática no Listener.
            AudioListener.volume = master > 0.001f ? 1f : 0f;

            var audioMgr = PlanetDiscover.Presentation.Audio.GameAudioManager.Instance;
            var sources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            for (int i = 0; i < sources.Length; i++)
            {
                var src = sources[i];
                if (src == null) continue;
                if (audioMgr != null && audioMgr.IsManagedSource(src))
                    continue;
                if (src.name != null && src.name.StartsWith("SFXLoop_", StringComparison.Ordinal))
                    continue;
                AmbientSources.RemoveWhere(a => a == null);
                if (AmbientSources.Contains(src))
                    continue;
                var voiceSvc = src.GetComponent<VoiceLineService>();
                if (voiceSvc != null)
                {
                    voiceSvc.SyncVolumeFromSettings();
                    src.volume = VoiceVolume;
                    continue;
                }
                bool isMusic = src.loop || src.name.IndexOf("Music", StringComparison.OrdinalIgnoreCase) >= 0;
                src.volume = isMusic ? MusicVolume : SfxVolume;
            }
            audioMgr?.SyncVolumes();
        }

        private static void ApplyGraphics()
        {
            bool shadowsOn = ShadowsEnabled && !PerformanceProfile.IsLowSpec;
            QualitySettings.shadows = shadowsOn ? UnityEngine.ShadowQuality.All : UnityEngine.ShadowQuality.Disable;

            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (l == null) continue;
                if (l.type == LightType.Directional)
                    l.shadows = shadowsOn ? LightShadows.Soft : LightShadows.None;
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
                GraphicsResolutionTier.High => SuperHdEnabled ? 2.0f : 1.5f,
                GraphicsResolutionTier.Medium => 1.0f,
                GraphicsResolutionTier.Low => 0.70f,
                _ => 1.5f
            };
            // MSAA só em Play/Player: no Editor parado (testes EditMode/UI) trocar o MSAA invalida o backbuffer já criado
            // ("BlitFinalToBackBuffer: Attachment 0 was created with 4 samples but 2...") e suja o asset URP do projeto.
            bool applyMsaa = Application.isPlaying;
            if (applyMsaa) QualitySettings.antiAliasing = SuperHdEnabled ? 4 : (ResolutionTier == GraphicsResolutionTier.Low ? 0 : 2);
            PerformanceProfile.ApplyFrameRate(VSyncEnabled, TargetFrameRate);

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = finalScale;
                if (applyMsaa) urp.msaaSampleCount = SuperHdEnabled ? 4 : (ResolutionTier == GraphicsResolutionTier.Low ? 1 : 2);
                urp.shadowDistance = ShadowsEnabled
                    ? (ResolutionTier == GraphicsResolutionTier.High ? (SuperHdEnabled ? 120f : 95f) : (ResolutionTier == GraphicsResolutionTier.Medium ? 70f : 45f))
                    : 0f;
                PerformanceProfile.ApplyLowSpecUrp(urp);
            }
        }

        private static void ApplyDisplayMode()
        {
            if (Application.isBatchMode || !Application.isPlaying) return;
            if (FullscreenEnabled)
            {
                Resolution nativeRes = Screen.currentResolution;
                int w = nativeRes.width >= 1280 ? nativeRes.width : 1920;
                int h = nativeRes.height >= 720 ? nativeRes.height : 1080;
                Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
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
            return LocalizationCatalog.Get(key, CurrentLanguage);
        }
    }
}
