using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Presentation
{
    public enum GraphicsResolutionTier
    {
        High = 0,
        Medium = 1,
        Low = 2
    }

    public readonly struct GraphicsQualityProfile
    {
        public readonly int QualityLevelIndex;
        public readonly float RenderScale;
        public readonly int MsaaSamples;
        public readonly int AntiAliasing;
        public readonly AntialiasingMode CameraAaMode;
        public readonly AntialiasingQuality CameraAaQuality;
        public readonly bool SupportsHdr;
        public readonly bool AllowPostProcess;
        public readonly bool HighQualityBloom;
        public readonly int BloomMaxIterations;
        public readonly bool ShadowsEnabled;
        public readonly float ShadowDistance;
        public readonly int ShadowCascades;
        public readonly int MainShadowResolution;
        public readonly int MaxAdditionalLights;
        public readonly bool SoftParticles;
        public readonly bool RealtimeReflectionProbes;
        public readonly AnisotropicFiltering Anisotropic;
        public readonly float LodBias;
        public readonly float FoliageDensityScale;
        public readonly float FoliageDistanceScale;
        public readonly bool DisableSsao;

        public GraphicsQualityProfile(
            int qualityLevelIndex,
            float renderScale,
            int msaaSamples,
            int antiAliasing,
            AntialiasingMode cameraAaMode,
            AntialiasingQuality cameraAaQuality,
            bool supportsHdr,
            bool allowPostProcess,
            bool highQualityBloom,
            int bloomMaxIterations,
            bool shadowsEnabled,
            float shadowDistance,
            int shadowCascades,
            int mainShadowResolution,
            int maxAdditionalLights,
            bool softParticles,
            bool realtimeReflectionProbes,
            AnisotropicFiltering anisotropic,
            float lodBias,
            float foliageDensityScale,
            float foliageDistanceScale,
            bool disableSsao)
        {
            QualityLevelIndex = qualityLevelIndex;
            RenderScale = renderScale;
            MsaaSamples = msaaSamples;
            AntiAliasing = antiAliasing;
            CameraAaMode = cameraAaMode;
            CameraAaQuality = cameraAaQuality;
            SupportsHdr = supportsHdr;
            AllowPostProcess = allowPostProcess;
            HighQualityBloom = highQualityBloom;
            BloomMaxIterations = bloomMaxIterations;
            ShadowsEnabled = shadowsEnabled;
            ShadowDistance = shadowDistance;
            ShadowCascades = shadowCascades;
            MainShadowResolution = mainShadowResolution;
            MaxAdditionalLights = maxAdditionalLights;
            SoftParticles = softParticles;
            RealtimeReflectionProbes = realtimeReflectionProbes;
            Anisotropic = anisotropic;
            LodBias = lodBias;
            FoliageDensityScale = foliageDensityScale;
            FoliageDistanceScale = foliageDistanceScale;
            DisableSsao = disableSsao;
        }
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
        private const string KeyInventoryTypeFilter = "PD_Set_InventoryTypeFilter";
        private const string KeyFullscreen = "PD_Set_Fullscreen";
        private const string KeyVSync = "PD_Set_VSync";
        private const string KeyTargetFps = "PD_Set_TargetFps";
        private const string KeyBloomScale = "PD_Set_BloomScale";
        private const string KeyGamepadRumble = "PD_Set_GamepadRumble";
        private const string KeyCursorManaAura = "PD_Set_CursorManaAura";
        private const string KeyScreenShake = "PD_Set_ScreenShake";
        public const string KeyCameraFollowMode = "PD_Set_CameraFollowMode";
        public const string KeySpaceShipSensitivity = SpaceShipSteeringRules.SensitivityPrefsKey;
        // Bump v2: garante que jogadores com o flag antigo (manual pré-SYRON) recebam o novo tutorial interativo de 8 passos do SYRON após o vídeo de lançamento.
        public const string KeySpaceFlightTutorialSeen = "PD_Set_SpaceFlightTutorialSeen_v2";
        public const string KeyHasSeenMotherShipPropulsionTutorial = "PD_HasSeenMotherShipPropulsionTutorial";
        private const string KeyCombatLogicJson = "PD_Set_CombatLogicJson";
        public const string KeyHideLifeCrystalHint = "PD_Set_HideLifeCrystalHint";
        public const string KeyHideManaCrystalHint = "PD_Set_HideManaCrystalHint";
        public const string KeyHideBaseHealHint = "PD_Set_HideBaseHealHint";
        public const string KeyBaseHealMapRevealed = "PD_Set_BaseHealMapRevealed";
        private const string KeyHideBossBuffWarning = "PD_Set_HideBossBuffWarning";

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
        private static bool _hasSeenSpaceFlightTutorial;
        /// <summary>True depois que o jogador já viu o tutorial introdutório do Modo Nave (exibido na 1ª entrada).</summary>
        public static bool HasSeenSpaceFlightTutorial
        {
            get
            {
                EnsureLoaded();
                _hasSeenSpaceFlightTutorial = UserTutorialPersistence.HasSeen(UserTutorialId.SpaceFlight);
                return _hasSeenSpaceFlightTutorial;
            }
            private set => _hasSeenSpaceFlightTutorial = value;
        }
        private static bool _hasSeenMotherShipPropulsionTutorial;
        /// <summary>True depois que o jogador já concluiu o tutorial introdutório obrigatório de Propulsão/Reator da Nave-Mãe.</summary>
        public static bool HasSeenMotherShipPropulsionTutorial
        {
            get
            {
                EnsureLoaded();
                _hasSeenMotherShipPropulsionTutorial = UserTutorialPersistence.HasSeen(UserTutorialId.MotherShipPropulsion);
                return _hasSeenMotherShipPropulsionTutorial;
            }
            set
            {
                EnsureLoaded();
                _hasSeenMotherShipPropulsionTutorial = value;
                if (value)
                    UserTutorialPersistence.MarkSeen(UserTutorialId.MotherShipPropulsion);
                else
                    UserTutorialPersistence.ClearOneForTests(UserTutorialId.MotherShipPropulsion);
                OnSettingsChanged?.Invoke();
            }
        }
        public static GraphicsResolutionTier ResolutionTier { get; private set; } = GraphicsResolutionTier.High;
        public static GameLanguage CurrentLanguage { get; private set; } = GameLanguage.BR;
        /// <summary>Ordenação da grade do inventário (persistida): Manual / tier / tipo+tier.</summary>
        public static PlanetDiscover.Core.Items.InventorySortMode InventorySort { get; private set; } = PlanetDiscover.Core.Items.InventorySortMode.Manual;
        /// <summary>Filtro visual por tipo/categoria na grade do inventário (persistido).</summary>
        public static PlanetDiscover.Core.Items.InventoryItemTypeFilter InventoryTypeFilter { get; private set; } = PlanetDiscover.Core.Items.InventoryItemTypeFilter.All;
        public static HeroProtagonistGender HeroGender { get; private set; } = HeroProtagonistGender.Male;
        /// <summary>False quando o jogador marca "Não visualizar mais esta dica" (vida). Persiste em PlayerPrefs.</summary>
        public static bool ShowLifeCrystalHint { get; private set; } = true;
        /// <summary>False quando o jogador marca "Não visualizar mais esta dica" (mana). Independente da dica de vida.</summary>
        public static bool ShowManaCrystalHint { get; private set; } = true;
        /// <summary>False quando o jogador marca "Não visualizar mais esta dica" (base no mapa).</summary>
        public static bool ShowBaseHealHint { get; private set; } = true;
        /// <summary>True depois que o aviso único de revelar/marcar a Base no mapa ao ficar com vida baixa já disparou 1x.</summary>
        public static bool BaseHealHintTriggeredOnce { get; private set; } = false;
        /// <summary>False quando o jogador marca "Não mostrar novamente" no aviso de preparo de buffs pré-chefe. Persiste em PlayerPrefs.</summary>
        public static bool ShowBossBuffWarning { get; private set; } = true;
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
            ResolutionTier = (GraphicsResolutionTier)Mathf.Clamp(PlayerPrefs.GetInt(KeyResTier, (int)GraphicsResolutionTier.High), 0, 2);
            CurrentLanguage = (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(KeyLanguage, (int)GameLanguage.BR), 0, 6);
            LocalizationCatalog.ActiveLanguage = CurrentLanguage;
            HeroGender = (HeroProtagonistGender)Mathf.Clamp(PlayerPrefs.GetInt(KeyHeroGender, 0), 0, 1);
            InventorySort = (PlanetDiscover.Core.Items.InventorySortMode)Mathf.Clamp(PlayerPrefs.GetInt(KeyInventorySortMode, 0), 0, 4);
            InventoryTypeFilter = (PlanetDiscover.Core.Items.InventoryItemTypeFilter)Mathf.Clamp(PlayerPrefs.GetInt(KeyInventoryTypeFilter, 0), 0, 9);
            LoadHintPreferences();
            LoadCombatLogicSettings();
            GameInputBindings.LoadForAccount(GameInputBindings.AccountId);
            _hasSeenSpaceFlightTutorial = UserTutorialPersistence.HasSeen(UserTutorialId.SpaceFlight);
            _hasSeenMotherShipPropulsionTutorial = UserTutorialPersistence.HasSeen(UserTutorialId.MotherShipPropulsion);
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
            _hasSeenSpaceFlightTutorial = true;
            UserTutorialPersistence.MarkSeen(UserTutorialId.SpaceFlight);
            OnSettingsChanged?.Invoke();
        }

        public static void ResetSpaceFlightTutorial()
        {
            EnsureLoaded();
            _hasSeenSpaceFlightTutorial = false;
            UserTutorialPersistence.ClearOneForTests(UserTutorialId.SpaceFlight);
            OnSettingsChanged?.Invoke();
        }

        public static void MarkMotherShipPropulsionTutorialSeen()
        {
            EnsureLoaded();
            if (HasSeenMotherShipPropulsionTutorial) return;
            HasSeenMotherShipPropulsionTutorial = true;
        }

        public static void ResetMotherShipPropulsionTutorial()
        {
            EnsureLoaded();
            HasSeenMotherShipPropulsionTutorial = false;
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
                catch (Exception ex)
                {
                    Debug.LogWarning($"[GameSettingsManager] Falha ao ler {KeyCombatLogicJson}; restaurando padrões: {ex.Message}");
                }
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
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSettingsManager] Falha ao salvar {KeyCombatLogicJson}: {ex.Message}");
            }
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

        public static void SetInventoryTypeFilter(PlanetDiscover.Core.Items.InventoryItemTypeFilter filter)
        {
            EnsureLoaded();
            InventoryTypeFilter = filter;
            PlayerPrefs.SetInt(KeyInventoryTypeFilter, (int)filter);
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
            PlayerPrefs.Save();
            ApplyGraphics();
            OnSettingsChanged?.Invoke();
        }

        public static void SetSuperHdEnabled(bool enabled)
        {
            EnsureLoaded();
            SuperHdEnabled = enabled;
            PlayerPrefs.SetInt(KeySuperHd, enabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGraphics();
            OnSettingsChanged?.Invoke();
        }

        public static void SetResolutionTier(GraphicsResolutionTier tier)
        {
            EnsureLoaded();
            ResolutionTier = tier;
            PlayerPrefs.SetInt(KeyResTier, (int)tier);
            PlayerPrefs.Save();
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

        public static void SetShowBossBuffWarning(bool show)
        {
            EnsureLoaded();
            ShowBossBuffWarning = show;
            PlayerPrefs.SetInt(KeyHideBossBuffWarning, show ? 0 : 1);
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
            ShowBossBuffWarning = true;
            PlayerPrefs.DeleteKey(KeyHideLifeCrystalHint);
            PlayerPrefs.DeleteKey(KeyHideManaCrystalHint);
            PlayerPrefs.DeleteKey(KeyHideBaseHealHint);
            PlayerPrefs.DeleteKey(KeyBaseHealMapRevealed);
            PlayerPrefs.DeleteKey(KeyHideBossBuffWarning);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        private static void LoadHintPreferences()
        {
            ShowLifeCrystalHint = PlayerPrefs.GetInt(KeyHideLifeCrystalHint, 0) == 0;
            ShowManaCrystalHint = PlayerPrefs.GetInt(KeyHideManaCrystalHint, 0) == 0;
            ShowBaseHealHint = PlayerPrefs.GetInt(KeyHideBaseHealHint, 0) == 0;
            BaseHealHintTriggeredOnce = PlayerPrefs.GetInt(KeyBaseHealMapRevealed, 0) != 0;
            ShowBossBuffWarning = PlayerPrefs.GetInt(KeyHideBossBuffWarning, 0) == 0;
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
            AmbientSources.RemoveWhere(a => a == null);
            var sources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            for (int i = 0; i < sources.Length; i++)
            {
                var src = sources[i];
                if (src == null) continue;
                if (audioMgr != null && audioMgr.IsManagedSource(src))
                    continue;
                string srcName = src.name;
                if (srcName != null && (
                    srcName.StartsWith("SFXLoop_", StringComparison.Ordinal) ||
                    srcName.StartsWith("Voice_", StringComparison.Ordinal) ||
                    srcName.StartsWith("MysticVoice_", StringComparison.Ordinal) ||
                    srcName.StartsWith("MysticAmb_", StringComparison.Ordinal) ||
                    srcName.StartsWith("MysticLoop_", StringComparison.Ordinal)))
                    continue;
                if (AmbientSources.Contains(src))
                    continue;
                var voiceSvc = src.GetComponent<VoiceLineService>();
                if (voiceSvc != null)
                {
                    voiceSvc.SyncVolumeFromSettings();
                    voiceSvc.RefreshActiveVolume();
                    continue;
                }
                bool isMusic = src.loop || src.name.IndexOf("Music", StringComparison.OrdinalIgnoreCase) >= 0;
                src.volume = isMusic ? MusicVolume : SfxVolume;
            }
            audioMgr?.SyncVolumes();
        }

        public static int ResolveQualityLevelIndex(GraphicsResolutionTier tier, string[] names, int fallbackIndex)
        {
            string wanted = tier switch
            {
                GraphicsResolutionTier.Low => "PC_Low",
                GraphicsResolutionTier.Medium => "PC_Medium",
                _ => "PC_Ultra"
            };
            if (names != null)
            {
                for (int i = 0; i < names.Length; i++)
                {
                    if (string.Equals(names[i], wanted, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }
            if (names != null && names.Length > 0)
                return Mathf.Clamp(fallbackIndex, 0, names.Length - 1);
            return fallbackIndex;
        }

        public static string GetQualityTierSummary(GraphicsResolutionTier tier)
        {
            return tier switch
            {
                GraphicsResolutionTier.Low => "Engine PC_Low: FSR 1.0 (75% nítido) · FXAA · HDR 32-bit + Bloom leve · Sombra 1K (1 cascata) · Sem SSAO.",
                GraphicsResolutionTier.Medium => "Engine PC_Medium: FSR 1.0 (88%) · SMAA · HDR 32-bit + Bloom HQ · Sombra 2K (2 cascatas) · SSAO leve.",
                _ => "Engine PC_Ultra: 100% Nativo · MSAA 2×/4× · HDR 32-bit + Bloom completo · Sombra 2K (4 cascatas) · SSAO + Reflexos."
            };
        }

        /// <summary>Perfil efetivo puro (testável): mapeia DESEMPENHO/EQUILIBRADO/ULTRA AAA para 3 motores URP dedicados e bonitos.</summary>
        public static GraphicsQualityProfile ComputeQualityProfile(
            GraphicsResolutionTier tier,
            bool shadowsEnabled,
            bool superHdEnabled,
            bool isLowSpec)
        {
            if (isLowSpec)
            {
                return new GraphicsQualityProfile(
                    qualityLevelIndex: 1,
                    renderScale: PerformanceProfile.LowSpecRenderScale,
                    msaaSamples: 1,
                    antiAliasing: 0,
                    cameraAaMode: AntialiasingMode.None,
                    cameraAaQuality: AntialiasingQuality.Low,
                    supportsHdr: false,
                    allowPostProcess: false,
                    highQualityBloom: false,
                    bloomMaxIterations: 3,
                    shadowsEnabled: false,
                    shadowDistance: 0f,
                    shadowCascades: 1,
                    mainShadowResolution: 512,
                    maxAdditionalLights: PerformanceProfile.LowSpecMaxExtraLights,
                    softParticles: false,
                    realtimeReflectionProbes: false,
                    anisotropic: AnisotropicFiltering.Disable,
                    lodBias: 0.70f,
                    foliageDensityScale: 0.45f,
                    foliageDistanceScale: 0.55f,
                    disableSsao: true);
            }

            return tier switch
            {
                // DESEMPENHO (PC_Low): ~44% menos pixels com FSR 1.0 + FXAA + 1 sombra 1K + HDR 32b/Bloom leve (zero SSAO) — rápido e bonito!
                GraphicsResolutionTier.Low => new GraphicsQualityProfile(
                    qualityLevelIndex: 1,
                    renderScale: 0.75f,
                    msaaSamples: 1,
                    antiAliasing: 0,
                    cameraAaMode: AntialiasingMode.FastApproximateAntialiasing,
                    cameraAaQuality: AntialiasingQuality.Medium,
                    supportsHdr: true,
                    allowPostProcess: true,
                    highQualityBloom: false,
                    bloomMaxIterations: 4,
                    shadowsEnabled: shadowsEnabled,
                    shadowDistance: shadowsEnabled ? 42f : 0f,
                    shadowCascades: 1,
                    mainShadowResolution: 1024,
                    maxAdditionalLights: 4,
                    softParticles: false,
                    realtimeReflectionProbes: false,
                    anisotropic: AnisotropicFiltering.Enable,
                    lodBias: 0.85f,
                    foliageDensityScale: 0.58f,
                    foliageDistanceScale: 0.68f,
                    disableSsao: true),
                // EQUILIBRADO (PC_Medium): FSR 1.0 88% + SMAA + 2 cascatas 2K + SSAO leve — ponto doce de beleza e FPS.
                GraphicsResolutionTier.Medium => new GraphicsQualityProfile(
                    qualityLevelIndex: 2,
                    renderScale: superHdEnabled ? 0.92f : 0.88f,
                    msaaSamples: superHdEnabled ? 2 : 1,
                    antiAliasing: superHdEnabled ? 2 : 0,
                    cameraAaMode: AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                    cameraAaQuality: superHdEnabled ? AntialiasingQuality.High : AntialiasingQuality.Medium,
                    supportsHdr: true,
                    allowPostProcess: true,
                    highQualityBloom: true,
                    bloomMaxIterations: 5,
                    shadowsEnabled: shadowsEnabled,
                    shadowDistance: shadowsEnabled ? 70f : 0f,
                    shadowCascades: 2,
                    mainShadowResolution: 2048,
                    maxAdditionalLights: 6,
                    softParticles: true,
                    realtimeReflectionProbes: false,
                    anisotropic: AnisotropicFiltering.ForceEnable,
                    lodBias: 1.25f,
                    foliageDensityScale: 0.82f,
                    foliageDistanceScale: 0.88f,
                    disableSsao: false),
                // ULTRA AAA (PC_Ultra): nativo 100% + MSAA 2×/4× + 4 cascatas 2K + SSAO + reflexos em tempo real.
                _ => new GraphicsQualityProfile(
                    qualityLevelIndex: 3,
                    renderScale: 1.00f,
                    msaaSamples: superHdEnabled ? 4 : 2,
                    antiAliasing: superHdEnabled ? 4 : 2,
                    cameraAaMode: superHdEnabled ? AntialiasingMode.None : AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                    cameraAaQuality: AntialiasingQuality.High,
                    supportsHdr: true,
                    allowPostProcess: true,
                    highQualityBloom: true,
                    bloomMaxIterations: 6,
                    shadowsEnabled: shadowsEnabled,
                    shadowDistance: shadowsEnabled ? (superHdEnabled ? 100f : 85f) : 0f,
                    shadowCascades: 4,
                    mainShadowResolution: 2048,
                    maxAdditionalLights: 8,
                    softParticles: true,
                    realtimeReflectionProbes: true,
                    anisotropic: AnisotropicFiltering.ForceEnable,
                    lodBias: superHdEnabled ? 1.80f : 1.65f,
                    foliageDensityScale: 1.00f,
                    foliageDistanceScale: 1.00f,
                    disableSsao: false)
            };
        }

        public static GraphicsQualityProfile ActiveQualityProfile =>
            ComputeQualityProfile(ResolutionTier, ShadowsEnabled, SuperHdEnabled, PerformanceProfile.IsLowSpec);

        private static void ApplyCameraPostAndAa(GraphicsQualityProfile p)
        {
            if (!Application.isPlaying) return;
            var cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cams.Length; i++)
            {
                var cam = cams[i];
                if (cam == null || cam.targetTexture != null) continue;
                bool wantMsaa = p.MsaaSamples > 1;
                if (cam.allowHDR != p.SupportsHdr) cam.allowHDR = p.SupportsHdr;
                if (cam.allowMSAA != wantMsaa) cam.allowMSAA = wantMsaa;
                var data = cam.GetUniversalAdditionalCameraData();
                if (data == null) continue;
                if (data.renderPostProcessing != p.AllowPostProcess) data.renderPostProcessing = p.AllowPostProcess;
                if (data.renderShadows != p.ShadowsEnabled) data.renderShadows = p.ShadowsEnabled;
                if (data.antialiasing != p.CameraAaMode) data.antialiasing = p.CameraAaMode;
                if (data.antialiasingQuality != p.CameraAaQuality) data.antialiasingQuality = p.CameraAaQuality;
            }
        }

        private static Type _ssaoOverrideType;
        private static bool _ssaoTypeResolved;

        private static Type ResolveSsaoOverrideType()
        {
            if (_ssaoTypeResolved) return _ssaoOverrideType;
            _ssaoTypeResolved = true;
            try
            {
                _ssaoOverrideType = Type.GetType(
                    "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusionVolumeOverride, Unity.RenderPipelines.Universal.Runtime",
                    throwOnError: false);
            }
            catch { _ssaoOverrideType = null; }
            return _ssaoOverrideType;
        }

        private static void ApplySsaoOverrideToSceneVolumes(bool disableSsao)
        {
            if (!Application.isPlaying) return;
            var ssaoType = ResolveSsaoOverrideType();
            if (ssaoType == null) return;
            var intensityField = ssaoType.GetField("m_Intensity", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                var vol = volumes[i];
                if (vol == null || !vol.isGlobal) continue;
                var profile = vol.profile;
                if (profile == null) continue;
                try
                {
                    if (disableSsao)
                    {
                        if (!profile.TryGet<VolumeComponent>(ssaoType, out var comp) || comp == null)
                            comp = profile.Add(ssaoType, false);
                        if (comp != null)
                        {
                            comp.active = true;
                            var param = intensityField?.GetValue(comp) as VolumeParameter<float>;
                            if (param != null) param.Override(0f);
                        }
                    }
                    else if (profile.TryGet<VolumeComponent>(ssaoType, out var existing) && existing != null)
                    {
                        // Remove somente o override de intensidade zero criado pelo modo DESEMPENHO.
                        var param = intensityField?.GetValue(existing) as VolumeParameter<float>;
                        if (param != null && param.overrideState && Mathf.Approximately(param.value, 0f))
                            profile.Remove(ssaoType);
                    }
                }
                catch
                {
                    // Perfil de Volume ou override SSAO incompatível com a versão do URP; ignora apenas o ajuste visual.
                }
            }
        }

        /// <summary>Reaplica perfil gráfico/SSAO e sombras aos objetos da cena recém-carregada.</summary>
        public static void ReapplySceneGraphicsOnLoad()
        {
            if (!Application.isPlaying) return;
            EnsureLoaded();
            ApplyGraphics();
        }

        private static void ApplyGraphics()
        {
            var p = ActiveQualityProfile;
            bool runtimeOnly = Application.isPlaying;

            // Troca o pipeline URP completo (PC_Low / PC_Medium / PC_Ultra) antes de ajustar overrides dinâmicos.
            if (runtimeOnly)
            {
                string[] qNames = QualitySettings.names;
                int targetLevel = ResolveQualityLevelIndex(
                    PerformanceProfile.IsLowSpec ? GraphicsResolutionTier.Low : ResolutionTier,
                    qNames,
                    p.QualityLevelIndex);
                if (qNames != null && targetLevel >= 0 && targetLevel < qNames.Length && QualitySettings.GetQualityLevel() != targetLevel)
                    QualitySettings.SetQualityLevel(targetLevel, true);
            }

            QualitySettings.shadows = p.ShadowsEnabled ? UnityEngine.ShadowQuality.All : UnityEngine.ShadowQuality.Disable;
            if (!Mathf.Approximately(QualitySettings.lodBias, p.LodBias))
                QualitySettings.lodBias = p.LodBias;

            // Somente em Play/Player: no Editor parado (testes EditMode/UI) mutar MSAA/HDR/cascades suja o asset URP do projeto.
            if (runtimeOnly)
            {
                if (QualitySettings.antiAliasing != p.AntiAliasing) QualitySettings.antiAliasing = p.AntiAliasing;
                if (QualitySettings.softParticles != p.SoftParticles) QualitySettings.softParticles = p.SoftParticles;
                if (QualitySettings.realtimeReflectionProbes != p.RealtimeReflectionProbes) QualitySettings.realtimeReflectionProbes = p.RealtimeReflectionProbes;
                if (QualitySettings.anisotropicFiltering != p.Anisotropic) QualitySettings.anisotropicFiltering = p.Anisotropic;
                if (QualitySettings.pixelLightCount != p.MaxAdditionalLights) QualitySettings.pixelLightCount = p.MaxAdditionalLights;
            }

            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (l == null) continue;
                if (l.type == LightType.Directional)
                {
                    var wanted = p.ShadowsEnabled ? LightShadows.Soft : LightShadows.None;
                    if (l.shadows != wanted) l.shadows = wanted;
                }
            }

            PerformanceProfile.ApplyFrameRate(VSyncEnabled, TargetFrameRate);

            // Re-lê currentRenderPipeline APÓS QualitySettings.SetQualityLevel para configurar o URP ativo.
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                // Só escreve quando o valor realmente mudou (evita realocação desnecessária de RenderTextures e engasgos).
                if (!Mathf.Approximately(urp.renderScale, p.RenderScale)) urp.renderScale = p.RenderScale;
                if (!Mathf.Approximately(urp.shadowDistance, p.ShadowDistance)) urp.shadowDistance = p.ShadowDistance;
                if (runtimeOnly)
                {
                    if (urp.msaaSampleCount != p.MsaaSamples) urp.msaaSampleCount = p.MsaaSamples;
                    if (urp.supportsHDR != p.SupportsHdr) urp.supportsHDR = p.SupportsHdr;
                    if (urp.shadowCascadeCount != p.ShadowCascades) urp.shadowCascadeCount = p.ShadowCascades;
                    if (urp.mainLightShadowmapResolution != p.MainShadowResolution) urp.mainLightShadowmapResolution = p.MainShadowResolution;
                    if (urp.maxAdditionalLightsCount != p.MaxAdditionalLights) urp.maxAdditionalLightsCount = p.MaxAdditionalLights;
                }
                PerformanceProfile.ApplyLowSpecUrp(urp);
            }

            ApplyCameraPostAndAa(p);
            ApplySsaoOverrideToSceneVolumes(p.DisableSsao);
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
