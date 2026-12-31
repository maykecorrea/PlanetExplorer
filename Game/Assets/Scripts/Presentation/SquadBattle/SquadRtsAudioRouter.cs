using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    public enum SquadOrderSfxKind
    {
        Move = 0,
        Attack = 1,
        Gather = 2,
        Build = 3,
        Repair = 4,
        Hold = 5,
        Stop = 6,
        Patrol = 7,
        Rally = 8,
        Ability = 9
    }

    public enum SquadSfxCategory
    {
        Ui = 0,
        Order = 1,
        Alert = 2,
        Progression = 3,
        Combat = 4,
        Ability = 5,
        Death = 6,
        Outcome = 7
    }

    /// <summary>
    /// Audio router for SquadBattle RTS mode.
    /// Routes biome-specific ambience loops and a dedicated RTS BGM AudioSource across all conquest planets,
    /// planet_khardun, the 5 secret_* theaters, cosmos_planet_18 (glacial), Terra Nova, and Archon/Void modes,
    /// honoring GameSettingsManager volumes, mute, and pause ducking.
    /// Uses separate SFX AudioSource buses and cooldowns per category with camera-relative stereo panning.
    /// </summary>
    public sealed class SquadRtsAudioRouter : MonoBehaviour
    {
        private const string AmbienceArchonBasePath = "Audio/SFX/ambience/amb_archon_base_loop";
        private const string AmbienceAureaNexoPath = "Audio/SFX/ambience/amb_aurea_nexo_loop";
        private const string AmbienceCavernPath = "Audio/SFX/ambience/amb_cavern_loop";
        private const string AmbienceCoracaoAnuPath = "Audio/SFX/ambience/amb_coracao_anu_loop";
        private const string AmbienceDreamWorldPath = "Audio/SFX/ambience/amb_dream_world_loop";
        private const string AmbienceEclipsePerpetuoPath = "Audio/SFX/ambience/amb_eclipse_perpetuo_loop";
        private const string AmbienceFendaDestrocosPath = "Audio/SFX/ambience/amb_fenda_destrocos_loop";
        private const string AmbienceFerrumIxPath = "Audio/SFX/ambience/amb_ferrum_ix_loop";
        private const string AmbienceGlacialOptionalPath = "Audio/SFX/ambience/amb_glacial_loop";
        private const string AmbienceKhardunCraterPath = "Audio/SFX/ambience/amb_khardun_crater_loop";
        private const string AmbienceMarDeNevoaPath = "Audio/SFX/ambience/amb_mar_de_nevoa_loop";
        private const string AmbienceMiragemVidroPath = "Audio/SFX/ambience/amb_miragem_vidro_loop";
        private const string AmbienceNoZeroPath = "Audio/SFX/ambience/amb_no_zero_loop";
        private const string AmbienceSecretSanctuaryPath = "Audio/SFX/ambience/amb_secret_sanctuary_loop";
        private const string AmbienceSelvaVyrPath = "Audio/SFX/ambience/amb_selva_vyr_loop";
        private const string AmbienceSpaceDeepPath = "Audio/SFX/ambience/amb_space_deep_loop";
        private const string AmbienceVaelmoraSubmergedPath = "Audio/SFX/ambience/amb_vaelmora_submerged_loop";
        private const string AmbienceVaelmoraSurfacePath = "Audio/SFX/ambience/amb_vaelmora_surface_loop";

        private const string BgmAureaNexoPath = "Audio/BGM/bgm_aurea_nexo";
        private const string BgmBossBattleV1Path = "Audio/BGM/bgm_boss_battle_v1";
        private const string BgmBossBattleV3Path = "Audio/BGM/bgm_boss_battle_v3";
        private const string BgmDreamWorldPath = "Audio/BGM/bgm_dream_world";
        private const string BgmFerrumIxPath = "Audio/BGM/bgm_ferrum_ix";
        private const string BgmGlacialOptionalPath = "Audio/BGM/bgm_glacial";
        private const string BgmGroundHangarPath = "Audio/BGM/bgm_ground_hangar_v2";
        private const string BgmKhardunPath = "Audio/BGM/bgm_khardun";
        private const string BgmMainMenuPath = "Audio/BGM/bgm_mainmenu";
        private const string BgmMiragemVidroPath = "Audio/BGM/bgm_miragem_vidro";
        private const string BgmNoZeroPath = "Audio/BGM/bgm_no_zero";
        private const string BgmSelvaVyrPath = "Audio/BGM/bgm_selva_vyr";
        private const string BgmSpaceCombatV4Path = "Audio/BGM/bgm_space_combat_v4";
        private const string BgmSpaceCombatV5Path = "Audio/BGM/bgm_space_combat_v5";
        private const string BgmSpaceExplorationV1Path = "Audio/BGM/bgm_space_exploration_v1";
        private const string BgmSpaceExplorationV2Path = "Audio/BGM/bgm_space_exploration_v2";
        private const string BgmTacticalCombatPath = "Audio/BGM/bgm_tactical_combat";
        private const string BgmTensionDungeonPath = "Audio/BGM/bgm_tension_dungeon_v3";
        private const string BgmVaelmoraPath = "Audio/BGM/bgm_vaelmora";

        private const string UiClickPrimaryPath = "Audio/SFX/mystic_general/gen_ui_click_crystal";
        private const string UiClickFallbackPath = "Audio/SFX/sfx_uiclick";
        private const string OrderAckPath = "Audio/SFX/mystic_general/gen_ui_confirm_chime";
        private const string BuildPlacedPath = "Audio/SFX/ui/sfx_base_build_confirm";
        private const string BuildCompletePath = "Audio/SFX/mystic_general/gen_rts_build_mystic";
        private const string UnitReadyPath = "Audio/SFX/mystic_general/gen_rts_unit_ready";
        private const string WarningHornPath = "Audio/SFX/mystic_general/gen_rts_warning_horn";
        private const string VictoryPrimaryPath = "Audio/SFX/mystic_general/gen_ui_quest_complete";
        private const string VictoryFallbackPath = "Audio/SFX/sfx_levelup";
        private const string DefeatPath = "Audio/SFX/world/sfx_world_death_sting_01";
        private const string ErrorPrimaryPath = "Audio/SFX/mystic_general/gen_ui_error_soft";
        private const string ErrorFallbackPath = "Audio/SFX/ui/sfx_ui_error_01";

        private const string LevelUpPath = "Audio/SFX/mystic_general/gen_level_up_celestial";
        private const string ResearchCompletePath = "Audio/SFX/mystic_general/gen_ui_decode_success";
        private const string StructureUpgradedPath = "Audio/SFX/mystic_general/gen_world_forge_chime";
        private const string HeroRevivedPath = "Audio/SFX/mystic_general/gen_world_checkpoint_bloom";
        private const string MinimapPingPrimaryPath = "Audio/SFX/ui/sfx_ui_notification_01";
        private const string MinimapPingFallbackPath = "Audio/SFX/mystic_general/gen_space_target_lock";

        private const string ExplosionStandardPath = "Audio/SFX/skills/sfx_skills_impact_fire_01";
        private const string ExplosionBigPrimaryPath = "Audio/SFX/boss/sfx_boss_crab_charge_impact_01";
        private const string ExplosionBigFallbackPath = "Audio/SFX/skills/sfx_skills_impact_cosmic_01";

        private static readonly string[] LightHitPaths =
        {
            "Audio/SFX/skills/sfx_skills_impact_physical_01",
            "Audio/SFX/skills/sfx_skills_impact_physical_02",
            "Audio/SFX/skills/sfx_skills_impact_physical_03"
        };

        private static readonly string[] HeavyHitPaths =
        {
            "Audio/SFX/weapons/sfx_weapons_heavy_hit_01",
            "Audio/SFX/weapons/sfx_weapons_heavy_hit_02",
            "Audio/SFX/weapons/sfx_weapons_heavy_hit_03"
        };

        private static readonly string[] GroundDeathLightPaths =
        {
            "Audio/SFX/monsters/sfx_monsters_scout_weak_death_01",
            "Audio/SFX/monsters/sfx_monsters_scout_weak_death_02",
            "Audio/SFX/monsters/sfx_monsters_scout_strong_death_01",
            "Audio/SFX/monsters/sfx_monsters_scout_strong_death_02"
        };

        private static readonly string[] GroundDeathHeavyPaths =
        {
            "Audio/SFX/monsters/sfx_monsters_colosso_pedra_death_01",
            "Audio/SFX/boss/sfx_boss_crab_death_01"
        };

        private static readonly Dictionary<string, string> PlanetAmbienceMap =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Origin planet (Khar-Dun)
                { "planet_khardun", AmbienceKhardunCraterPath },
                { "khar-dun", AmbienceKhardunCraterPath },
                { "khardun", AmbienceKhardunCraterPath },
                // 10 campaign planets
                { "planet_terra_verde", AmbienceVaelmoraSurfacePath },
                { "terra_nova", AmbienceVaelmoraSurfacePath },
                { "terra-nova", AmbienceVaelmoraSurfacePath },
                { "terranova", AmbienceVaelmoraSurfacePath },
                { "planet_oceania", AmbienceVaelmoraSubmergedPath },
                { "planet_ferrum", AmbienceFerrumIxPath },
                { "planet_cristal", AmbienceMiragemVidroPath },
                { "planet_vulcan", AmbienceFerrumIxPath },
                { "planet_duna", AmbienceKhardunCraterPath },
                { "planet_vyr", AmbienceSelvaVyrPath },
                { "planet_fenda", AmbienceFendaDestrocosPath },
                { "planet_eclipse", AmbienceEclipsePerpetuoPath },
                { "planet_anu_core", AmbienceCoracaoAnuPath },
                // All 5 secret planets (canonical PlanetId + secret_* LoadingMapId aliases)
                { SecretPlanetBiomeRegistry.SecretPlanetId, AmbienceSecretSanctuaryPath },
                { "secret_aether", AmbienceSecretSanctuaryPath },
                { "santuario_eter", AmbienceSecretSanctuaryPath },
                { "secret_santuario_eter", AmbienceSecretSanctuaryPath },
                { "secret_orbe_obsidiana", AmbienceFerrumIxPath },
                { "secret_nebula_draconis", AmbienceEclipsePerpetuoPath },
                { "secret_forja_eter", AmbienceFerrumIxPath },
                { "secret_trono_estrelas", AmbienceDreamWorldPath },
                // 15 extra cosmos planets
                { "cosmos_planet_12", AmbienceAureaNexoPath },
                { "cosmos_planet_13", AmbienceMarDeNevoaPath },
                { "cosmos_planet_14", AmbienceFerrumIxPath },
                { "cosmos_planet_15", AmbienceSelvaVyrPath },
                { "cosmos_planet_16", AmbienceMiragemVidroPath },
                { "cosmos_planet_17", AmbienceEclipsePerpetuoPath },
                { "cosmos_planet_18", AmbienceNoZeroPath },
                { "glacial", AmbienceNoZeroPath },
                { "cryo", AmbienceNoZeroPath },
                { "cosmos_planet_19", AmbienceFerrumIxPath },
                { "cosmos_planet_20", AmbienceVaelmoraSurfacePath },
                { "cosmos_planet_21", AmbienceKhardunCraterPath },
                { "cosmos_planet_22", AmbienceDreamWorldPath },
                { "cosmos_planet_23", AmbienceMiragemVidroPath },
                { "cosmos_planet_24", AmbienceCavernPath },
                { "cosmos_planet_25", AmbienceDreamWorldPath },
                { "cosmos_planet_jupiter", AmbienceMarDeNevoaPath },
                // Theater / fortress mode aliases
                { "archon", AmbienceArchonBasePath },
                { "archon_base", AmbienceArchonBasePath },
                { "void", AmbienceArchonBasePath },
                { "void_archon", AmbienceArchonBasePath },
                { "planet_void", AmbienceArchonBasePath },
                { "conquest", AmbienceVaelmoraSurfacePath },
                { "planetary_conquest", AmbienceVaelmoraSurfacePath },
                { "skirmish", AmbienceVaelmoraSurfacePath }
            };

        private static readonly Dictionary<string, string> PlanetBgmMap =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Origin planet (Khar-Dun)
                { "planet_khardun", BgmKhardunPath },
                { "khar-dun", BgmKhardunPath },
                { "khardun", BgmKhardunPath },
                // 10 campaign planets + Terra Nova
                { "planet_terra_verde", BgmGroundHangarPath },
                { "terra_nova", BgmGroundHangarPath },
                { "terra-nova", BgmGroundHangarPath },
                { "terranova", BgmGroundHangarPath },
                { "planet_oceania", BgmVaelmoraPath },
                { "planet_ferrum", BgmFerrumIxPath },
                { "planet_cristal", BgmNoZeroPath },
                { "planet_vulcan", BgmFerrumIxPath },
                { "planet_duna", BgmMiragemVidroPath },
                { "planet_vyr", BgmSelvaVyrPath },
                { "planet_fenda", BgmSpaceExplorationV2Path },
                { "planet_eclipse", BgmTensionDungeonPath },
                { "planet_anu_core", BgmBossBattleV1Path },
                // All 5 secret planets
                { SecretPlanetBiomeRegistry.SecretPlanetId, BgmDreamWorldPath },
                { "secret_aether", BgmDreamWorldPath },
                { "santuario_eter", BgmDreamWorldPath },
                { "secret_santuario_eter", BgmDreamWorldPath },
                { "secret_orbe_obsidiana", BgmFerrumIxPath },
                { "secret_nebula_draconis", BgmBossBattleV3Path },
                { "secret_forja_eter", BgmFerrumIxPath },
                { "secret_trono_estrelas", BgmDreamWorldPath },
                // 15 extra cosmos planets
                { "cosmos_planet_12", BgmAureaNexoPath },
                { "cosmos_planet_13", BgmSpaceCombatV4Path },
                { "cosmos_planet_14", BgmFerrumIxPath },
                { "cosmos_planet_15", BgmSelvaVyrPath },
                { "cosmos_planet_16", BgmMiragemVidroPath },
                { "cosmos_planet_17", BgmBossBattleV3Path },
                { "cosmos_planet_18", BgmNoZeroPath },
                { "glacial", BgmNoZeroPath },
                { "cryo", BgmNoZeroPath },
                { "cosmos_planet_19", BgmFerrumIxPath },
                { "cosmos_planet_20", BgmVaelmoraPath },
                { "cosmos_planet_21", BgmKhardunPath },
                { "cosmos_planet_22", BgmDreamWorldPath },
                { "cosmos_planet_23", BgmMiragemVidroPath },
                { "cosmos_planet_24", BgmTensionDungeonPath },
                { "cosmos_planet_25", BgmDreamWorldPath },
                { "cosmos_planet_jupiter", BgmSpaceCombatV5Path },
                // Theater / mode aliases
                { "archon", BgmTensionDungeonPath },
                { "archon_base", BgmTensionDungeonPath },
                { "void", BgmTensionDungeonPath },
                { "void_archon", BgmTensionDungeonPath },
                { "planet_void", BgmTensionDungeonPath },
                { "citadel_archon", BgmTensionDungeonPath },
                { "conquest", BgmTacticalCombatPath },
                { "planetary_conquest", BgmTacticalCombatPath },
                { "skirmish", BgmTacticalCombatPath },
                { "default", BgmTacticalCombatPath }
            };

        private const float CooldownClick = 0.05f;
        private const float CooldownOrder = 0.09f;
        private const float CooldownLightHit = 0.08f;
        private const float CooldownHeavyHit = 0.09f;
        private const float CooldownExplosion = 0.14f;
        private const float CooldownUnitDeath = 0.10f;
        private const float CooldownAbility = 0.09f;
        private const float CooldownBuild = 0.35f;
        private const float CooldownUnitReady = 0.60f;
        private const float CooldownProgression = 0.25f;
        private const float CooldownPing = 0.22f;
        private const float CooldownWarning = 4.00f;
        private const float CooldownError = 0.25f;
        private const float CooldownOutcome = 1.00f;

        private const float CategoryCooldownUi = 0.04f;
        private const float CategoryCooldownOrder = 0.06f;
        private const float CategoryCooldownAlert = 0.00f;
        private const float CategoryCooldownProgression = 0.12f;
        private const float CategoryCooldownCombat = 0.07f;
        private const float CategoryCooldownAbility = 0.08f;
        private const float CategoryCooldownDeath = 0.09f;
        private const float CategoryCooldownOutcome = 0.50f;

        private const int CategoryCount = 8;
        private const int CombatVoicePoolSize = 4;

        private const float FallbackSfxVolume = 0.70f;
        private const float FallbackAmbienceVolume = 0.40f;
        private const float FallbackMusicVolume = 0.80f;
        // Matches SfxCategoryRules.DefaultGain(SfxCategory.Ambience) = 0.45f.
        private const float AmbienceMixGain = 0.45f;
        // Keeps RTS BGM balanced below high-priority alerts and tactical order cues.
        private const float BgmMixGain = 0.78f;
        private const float CombatMixGain = 0.84f;
        private const float AlertDuckCombatGain = 0.55f;
        private const float AlertDuckDurationSeconds = 1.25f;

        private const float PauseMusicDuckFactor = 0.35f;
        private const float PauseAmbienceDuckFactor = 0.35f;
        private const float PauseWorldSfxDuckFactor = 0.25f;

        private const float FullAudibleDist = 28f;
        private const float MaxHitAudibleDist = 72f;
        private const float MaxLargeEventAudibleDist = 90f;
        private const float MinAudibleAttenuation = 0.08f;
        private const float PanFullWidthDist = 30f;
        private const float MaxStereoPan = 0.85f;

        private readonly Dictionary<string, AudioClip> _clipCache =
            new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private readonly float[] _categoryLastPlayedTime = new float[CategoryCount];
        private readonly AudioSource[] _combatSfxSources = new AudioSource[CombatVoicePoolSize];

        private AudioSource _uiSfxSource;
        private AudioSource _orderSfxSource;
        private AudioSource _alertSfxSource;
        private AudioSource _ambienceSource;
        private AudioSource _bgmSource;
        private Func<Vector3?> _listenerFocusProvider;
        private SquadRtsCamera _cachedRtsCamera;
        private string _activeAmbiencePath = string.Empty;
        private string _activeBgmPath = string.Empty;
        private string _activeTheaterId = string.Empty;
        private bool _muted;
        private bool _musicMuted;
        private bool _paused;
        private bool _subscribed;
        private float _lastObservedMusicVolume = -1f;
        private float _alertDuckUntil = float.NegativeInfinity;
        private int _combatVoiceIndex;
        private int _lightHitIndex;
        private int _heavyHitIndex;
        private int _lightDeathIndex;
        private int _heavyDeathIndex;

        private float _lastClickTime = float.NegativeInfinity;
        private float _lastOrderTime = float.NegativeInfinity;
        private float _lastBuildPlacedTime = float.NegativeInfinity;
        private float _lastBuildCompleteTime = float.NegativeInfinity;
        private float _lastUnitReadyTime = float.NegativeInfinity;
        private float _lastLevelUpTime = float.NegativeInfinity;
        private float _lastResearchCompleteTime = float.NegativeInfinity;
        private float _lastStructureUpgradedTime = float.NegativeInfinity;
        private float _lastHeroRevivedTime = float.NegativeInfinity;
        private float _lastLightHitTime = float.NegativeInfinity;
        private float _lastHeavyHitTime = float.NegativeInfinity;
        private float _lastExplosionTime = float.NegativeInfinity;
        private float _lastDeathTime = float.NegativeInfinity;
        private float _lastAbilityTime = float.NegativeInfinity;
        private float _lastPingTime = float.NegativeInfinity;
        private float _lastWarningTime = float.NegativeInfinity;
        private float _lastErrorTime = float.NegativeInfinity;
        private float _lastOutcomeTime = float.NegativeInfinity;

        public event Action<float> OnMusicVolumeChanged;

        public string ActiveAmbiencePath => _activeAmbiencePath;
        public string ActiveBgmPath => _activeBgmPath;
        public string ActiveTheaterId => _activeTheaterId;
        public bool IsPaused => _paused;
        public float MusicVolume => ReadMusicVolume();
        public bool IsMusicMuted => _muted || _musicMuted || ReadMusicVolume() <= 0.001f;

        public bool Muted
        {
            get { return _muted; }
            set
            {
                if (_muted == value)
                {
                    return;
                }

                _muted = value;
                ApplyMuteAndVolumes();
            }
        }

        public bool MusicMuted
        {
            get { return _musicMuted; }
            set
            {
                if (_musicMuted == value)
                {
                    return;
                }

                _musicMuted = value;
                ApplyMuteAndVolumes();
            }
        }

        public static SquadRtsAudioRouter EnsureOn(GameObject host)
        {
            if (host == null)
            {
                return null;
            }

            var router = host.GetComponent<SquadRtsAudioRouter>();
            if (router == null)
            {
                router = host.AddComponent<SquadRtsAudioRouter>();
            }

            router.EnsureInitialized();
            return router;
        }

        /// <summary>Resolves a verified ambience Resources path for any conquest planet, planet_khardun, secret_*, glacial, or layout fallback.</summary>
        public static string ResolveAmbiencePath(
            string planetId,
            SquadTheaterLayoutKind layout = SquadTheaterLayoutKind.FendaDeAurora,
            bool isArchonBase = false)
        {
            if (isArchonBase)
            {
                return AmbienceArchonBasePath;
            }

            if (!string.IsNullOrWhiteSpace(planetId))
            {
                string clean = planetId.Trim();
                string mapped;
                if (PlanetAmbienceMap.TryGetValue(clean, out mapped) && !string.IsNullOrEmpty(mapped))
                {
                    return mapped;
                }

                if (ContainsIgnoreCase(clean, "archon") || ContainsIgnoreCase(clean, "void"))
                {
                    return AmbienceArchonBasePath;
                }

                if (ContainsIgnoreCase(clean, "khardun") || ContainsIgnoreCase(clean, "khar_dun") || ContainsIgnoreCase(clean, "khar-dun"))
                {
                    return AmbienceKhardunCraterPath;
                }

                if (ContainsIgnoreCase(clean, "glacial") || ContainsIgnoreCase(clean, "cryo") || ContainsIgnoreCase(clean, "gelad"))
                {
                    return AmbienceNoZeroPath;
                }

                if (ContainsIgnoreCase(clean, "secret"))
                {
                    return ResolveSecretAmbiencePath(clean);
                }

                if (ContainsIgnoreCase(clean, "terra_nova") || ContainsIgnoreCase(clean, "terra-nova") || ContainsIgnoreCase(clean, "terranova"))
                {
                    return AmbienceVaelmoraSurfacePath;
                }
            }

            switch (layout)
            {
                case SquadTheaterLayoutKind.ArquipelagoAbissal:
                    return AmbienceMarDeNevoaPath;
                case SquadTheaterLayoutKind.CaldeiraVulcanica:
                    return AmbienceFerrumIxPath;
                case SquadTheaterLayoutKind.LabirintoPrismas:
                    return AmbienceMiragemVidroPath;
                case SquadTheaterLayoutKind.CanyonDunas:
                    return AmbienceKhardunCraterPath;
                case SquadTheaterLayoutKind.CidadelaEclipse:
                    return AmbienceEclipsePerpetuoPath;
                case SquadTheaterLayoutKind.FendaDeAurora:
                default:
                    return AmbienceVaelmoraSurfacePath;
            }
        }

        /// <summary>Resolves a verified BGM Resources path for any theaterId (Conquest, Terra Nova, Glacial, Secret, Void/Archon) or layout fallback.</summary>
        public static string ResolveBgmPath(
            string theaterId,
            SquadTheaterLayoutKind layout = SquadTheaterLayoutKind.FendaDeAurora,
            bool isArchonBase = false)
        {
            if (isArchonBase)
            {
                return BgmTensionDungeonPath;
            }

            if (!string.IsNullOrWhiteSpace(theaterId))
            {
                string clean = theaterId.Trim();
                string mapped;
                if (PlanetBgmMap.TryGetValue(clean, out mapped) && !string.IsNullOrEmpty(mapped))
                {
                    return mapped;
                }

                if (ContainsIgnoreCase(clean, "archon") || ContainsIgnoreCase(clean, "void"))
                {
                    return BgmTensionDungeonPath;
                }

                if (ContainsIgnoreCase(clean, "terra_nova") || ContainsIgnoreCase(clean, "terra-nova") || ContainsIgnoreCase(clean, "terranova"))
                {
                    return BgmGroundHangarPath;
                }

                if (ContainsIgnoreCase(clean, "glacial") || ContainsIgnoreCase(clean, "cryo") || ContainsIgnoreCase(clean, "gelad"))
                {
                    return BgmNoZeroPath;
                }

                if (ContainsIgnoreCase(clean, "khardun") || ContainsIgnoreCase(clean, "khar_dun") || ContainsIgnoreCase(clean, "khar-dun"))
                {
                    return BgmKhardunPath;
                }

                if (ContainsIgnoreCase(clean, "secret"))
                {
                    return ResolveSecretBgmPath(clean);
                }

                if (ContainsIgnoreCase(clean, "conquest") || ContainsIgnoreCase(clean, "skirmish"))
                {
                    return BgmTacticalCombatPath;
                }
            }

            switch (layout)
            {
                case SquadTheaterLayoutKind.ArquipelagoAbissal:
                    return BgmSpaceCombatV4Path;
                case SquadTheaterLayoutKind.CaldeiraVulcanica:
                    return BgmFerrumIxPath;
                case SquadTheaterLayoutKind.LabirintoPrismas:
                    return BgmMiragemVidroPath;
                case SquadTheaterLayoutKind.CanyonDunas:
                    return BgmKhardunPath;
                case SquadTheaterLayoutKind.CidadelaEclipse:
                    return BgmTensionDungeonPath;
                case SquadTheaterLayoutKind.FendaDeAurora:
                default:
                    return BgmTacticalCombatPath;
            }
        }

        private static string ResolveSecretAmbiencePath(string id)
        {
            if (ContainsIgnoreCase(id, "obsid") || ContainsIgnoreCase(id, "forja"))
            {
                return AmbienceFerrumIxPath;
            }

            if (ContainsIgnoreCase(id, "dracon") || ContainsIgnoreCase(id, "nebula"))
            {
                return AmbienceEclipsePerpetuoPath;
            }

            if (ContainsIgnoreCase(id, "trono") || ContainsIgnoreCase(id, "estrela"))
            {
                return AmbienceDreamWorldPath;
            }

            return AmbienceSecretSanctuaryPath;
        }

        private static string ResolveSecretBgmPath(string id)
        {
            if (ContainsIgnoreCase(id, "obsid") || ContainsIgnoreCase(id, "forja"))
            {
                return BgmFerrumIxPath;
            }

            if (ContainsIgnoreCase(id, "dracon") || ContainsIgnoreCase(id, "nebula"))
            {
                return BgmBossBattleV3Path;
            }

            return BgmDreamWorldPath;
        }

        private static bool ContainsIgnoreCase(string value, string token)
        {
            return !string.IsNullOrEmpty(value) && value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsGlacialTheater(string theaterId)
        {
            if (string.IsNullOrWhiteSpace(theaterId))
            {
                return false;
            }

            string clean = theaterId.Trim();
            return string.Equals(clean, "cosmos_planet_18", StringComparison.OrdinalIgnoreCase)
                || ContainsIgnoreCase(clean, "glacial")
                || ContainsIgnoreCase(clean, "cryo")
                || ContainsIgnoreCase(clean, "gelad");
        }

        /// <summary>Returns primary and fallback Resources paths for all 21 SquadAbilityKinds.</summary>
        public static void GetAbilitySfxPaths(SquadAbilityKind kind, out string primaryPath, out string fallbackPath)
        {
            switch (kind)
            {
                case SquadAbilityKind.Damage:
                    primaryPath = "Audio/SFX/mystic_general/gen_space_skill_cast";
                    fallbackPath = "Audio/SFX/sfx_magiccast";
                    break;
                case SquadAbilityKind.AreaDamage:
                    primaryPath = "Audio/SFX/skills/sfx_skills_impact_fire_01";
                    fallbackPath = "Audio/SFX/mystic_general/gen_magic_cast_velvet";
                    break;
                case SquadAbilityKind.Heal:
                    primaryPath = "Audio/SFX/mystic_general/gen_heal_dew_choir";
                    fallbackPath = "Audio/SFX/skills/sfx_skills_support_heal_01";
                    break;
                case SquadAbilityKind.Rally:
                    primaryPath = "Audio/SFX/mystic_general/gen_buff_astral_shimmer";
                    fallbackPath = "Audio/SFX/skills/sfx_skills_support_buff_01";
                    break;
                case SquadAbilityKind.Stun:
                    primaryPath = "Audio/SFX/mystic_general/gen_crit_harmonic_ring";
                    fallbackPath = "Audio/SFX/skills/sfx_skills_impact_lightning_01";
                    break;
                case SquadAbilityKind.Slow:
                    primaryPath = "Audio/SFX/skills/sfx_skills_cast_ice_01";
                    fallbackPath = "Audio/SFX/mystic_general/gen_magic_cast_velvet";
                    break;
                case SquadAbilityKind.ArmorShred:
                    primaryPath = "Audio/SFX/skills/sfx_skills_impact_earth_01";
                    fallbackPath = "Audio/SFX/mystic_general/gen_world_forge_chime";
                    break;
                case SquadAbilityKind.Silence:
                    primaryPath = "Audio/SFX/skills/sfx_skills_cast_dark_01";
                    fallbackPath = "Audio/SFX/mystic_general/gen_magic_cast_velvet";
                    break;
                case SquadAbilityKind.Shield:
                    primaryPath = "Audio/SFX/mystic_general/gen_shield_aether_bloom";
                    fallbackPath = "Audio/SFX/skills/sfx_skills_support_buff_02";
                    break;
                case SquadAbilityKind.Taunt:
                    primaryPath = "Audio/SFX/boss/sfx_boss_crab_roar_01";
                    fallbackPath = "Audio/SFX/mystic_general/gen_rts_warning_horn";
                    break;
                case SquadAbilityKind.Ensnare:
                    primaryPath = "Audio/SFX/skills/sfx_skills_cast_water_01";
                    fallbackPath = "Audio/SFX/mystic_general/gen_magic_cast_velvet";
                    break;
                case SquadAbilityKind.Reveal:
                    primaryPath = "Audio/SFX/mystic_general/gen_space_target_lock";
                    fallbackPath = "Audio/SFX/mystic_general/gen_ui_decode_success";
                    break;
                case SquadAbilityKind.Dispel:
                    primaryPath = "Audio/SFX/mystic_general/gen_ui_decode_success";
                    fallbackPath = "Audio/SFX/mystic_general/gen_buff_astral_shimmer";
                    break;
                case SquadAbilityKind.ManaBurn:
                    primaryPath = "Audio/SFX/skills/sfx_skills_impact_cosmic_01";
                    fallbackPath = "Audio/SFX/mystic_general/gen_magic_cast_velvet";
                    break;
                case SquadAbilityKind.Summon:
                    primaryPath = "Audio/SFX/mystic_general/gen_world_portal_enter";
                    fallbackPath = "Audio/SFX/skills/sfx_skills_support_summon_01";
                    break;
                case SquadAbilityKind.BlinkStrike:
                    primaryPath = "Audio/SFX/mystic_general/gen_space_warp_jump";
                    fallbackPath = "Audio/SFX/skills/sfx_skills_blink_out_01";
                    break;
                case SquadAbilityKind.SuicideDetonate:
                    primaryPath = ExplosionBigPrimaryPath;
                    fallbackPath = ExplosionBigFallbackPath;
                    break;
                case SquadAbilityKind.SiegeToggle:
                    primaryPath = "Audio/SFX/mystic_general/gen_space_dock_latch";
                    fallbackPath = "Audio/SFX/mystic_general/gen_ui_equip_seal";
                    break;
                case SquadAbilityKind.PoisonDoT:
                    primaryPath = "Audio/SFX/skills/sfx_skills_cast_dark_02";
                    fallbackPath = "Audio/SFX/mystic_general/gen_magic_cast_velvet";
                    break;
                case SquadAbilityKind.Stimpack:
                    primaryPath = "Audio/SFX/mystic_general/gen_ui_skill_ready";
                    fallbackPath = "Audio/SFX/mystic_general/gen_buff_astral_shimmer";
                    break;
                case SquadAbilityKind.GravityPull:
                    primaryPath = "Audio/SFX/mystic_general/gen_magic_cast_velvet";
                    fallbackPath = "Audio/SFX/skills/sfx_skills_cast_cosmic_01";
                    break;
                default:
                    primaryPath = "Audio/SFX/mystic_general/gen_magic_cast_velvet";
                    fallbackPath = "Audio/SFX/sfx_magiccast";
                    break;
            }
        }

        public static string GetAbilitySfxPath(SquadAbilityKind kind)
        {
            string primary;
            string fallback;
            GetAbilitySfxPaths(kind, out primary, out fallback);
            return primary;
        }

        public static string GetOrderAckPath(SquadOrderSfxKind kind)
        {
            switch (kind)
            {
                case SquadOrderSfxKind.Attack:
                    return "Audio/SFX/mystic_general/gen_space_target_lock";
                case SquadOrderSfxKind.Gather:
                    return "Audio/SFX/mystic_general/gen_world_item_pickup";
                case SquadOrderSfxKind.Build:
                    return BuildPlacedPath;
                case SquadOrderSfxKind.Repair:
                    return StructureUpgradedPath;
                case SquadOrderSfxKind.Hold:
                    return "Audio/SFX/mystic_general/gen_ui_equip_seal";
                case SquadOrderSfxKind.Stop:
                    return "Audio/SFX/mystic_general/gen_ui_hover_soft";
                case SquadOrderSfxKind.Patrol:
                    return "Audio/SFX/mystic_general/gen_ui_tab_silk";
                case SquadOrderSfxKind.Rally:
                    return UnitReadyPath;
                case SquadOrderSfxKind.Ability:
                    return "Audio/SFX/mystic_general/gen_magic_cast_velvet";
                case SquadOrderSfxKind.Move:
                default:
                    return OrderAckPath;
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            UnsubscribeSettings();

            DestroyManagedSource(ref _ambienceSource, clearClip: true);
            DestroyManagedSource(ref _bgmSource, clearClip: true);
            DestroyManagedSource(ref _uiSfxSource, clearClip: false);
            DestroyManagedSource(ref _orderSfxSource, clearClip: false);
            DestroyManagedSource(ref _alertSfxSource, clearClip: false);

            for (int i = 0; i < _combatSfxSources.Length; i++)
            {
                DestroyManagedSource(ref _combatSfxSources[i], clearClip: false);
            }

            OnMusicVolumeChanged = null;
            _listenerFocusProvider = null;
            _cachedRtsCamera = null;
            _clipCache.Clear();
        }

        public void SetListenerFocusProvider(Func<Vector3?> focusProvider)
        {
            _listenerFocusProvider = focusProvider;
        }

        /// <summary>Helpers for Pause menu sliders persisted via GameSettingsManager.</summary>
        public void SetAmbientVolume(float normalizedVolume)
        {
            GameSettingsManager.EnsureLoaded();
            GameSettingsManager.SetAmbientVolume(Mathf.Clamp01(normalizedVolume));
            ApplyMuteAndVolumes();
        }

        public void SetSfxVolume(float normalizedVolume)
        {
            GameSettingsManager.EnsureLoaded();
            GameSettingsManager.SetSfxVolume(Mathf.Clamp01(normalizedVolume));
            ApplyMuteAndVolumes();
        }

        public void SetMusicVolume(float normalizedVolume)
        {
            float clamped = Mathf.Clamp01(normalizedVolume);
            try
            {
                GameSettingsManager.EnsureLoaded();
                GameSettingsManager.SetMusicVolume(clamped);
            }
            catch
            {
                // Allow isolated hosts without PlayerPrefs backing to update local output safely.
            }

            ApplyMuteAndVolumes();
        }

        /// <summary>Applies pause audio ducking to BGM, ambience, and combat SFX while keeping UI/alerts crisp.</summary>
        public void SetPaused(bool paused)
        {
            if (_paused == paused)
            {
                return;
            }

            _paused = paused;
            ApplyMuteAndVolumes();
        }

        /// <summary>Switches the dedicated RTS BGM track for the given theater/biome ID with graceful fallbacks.</summary>
        public void SetBiomeMusic(string theaterId)
        {
            SetBiomeMusic(theaterId, SquadTheaterLayoutKind.FendaDeAurora, isArchonBase: false);
        }

        public void SetBiomeMusic(SquadPlanetTheaterSpec theater, bool isArchonBase = false)
        {
            if (theater == null)
            {
                SetBiomeMusic(null, SquadTheaterLayoutKind.FendaDeAurora, isArchonBase);
                return;
            }

            SetBiomeMusic(theater.PlanetId, theater.LayoutKind, isArchonBase);
        }

        public void SetBiomeMusic(
            string theaterId,
            SquadTheaterLayoutKind layout,
            bool isArchonBase = false)
        {
            EnsureInitialized();
            if (_bgmSource == null)
            {
                return;
            }

            string chosenPath;
            AudioClip clip = LoadBgmClipWithFallback(theaterId, layout, isArchonBase, out chosenPath);
            if (clip == null)
            {
                return;
            }

            _activeBgmPath = chosenPath;
            _activeTheaterId = isArchonBase
                ? "archon_base"
                : (string.IsNullOrWhiteSpace(theaterId) ? string.Empty : theaterId.Trim());

            bool sameClip = _bgmSource.clip == clip;
            _bgmSource.clip = clip;
            _bgmSource.loop = true;
            ApplyMuteAndVolumes();

            if (Application.isPlaying && (!sameClip || !_bgmSource.isPlaying))
            {
                _bgmSource.Play();
            }
        }

        public void StopMusic()
        {
            if (_bgmSource == null)
            {
                return;
            }

            _activeBgmPath = string.Empty;
            _activeTheaterId = string.Empty;
            _bgmSource.Stop();
            _bgmSource.clip = null;
        }

        public void StartBattleAmbience(bool isArchonBase = false)
        {
            StartBattleAmbience(null, SquadTheaterLayoutKind.FendaDeAurora, isArchonBase);
        }

        public void StartBattleAmbience(SquadPlanetTheaterSpec theater, bool isArchonBase = false)
        {
            if (theater == null)
            {
                StartBattleAmbience(null, SquadTheaterLayoutKind.FendaDeAurora, isArchonBase);
                return;
            }

            StartBattleAmbience(theater.PlanetId, theater.LayoutKind, isArchonBase);
        }

        public void StartBattleAmbience(string planetId, SquadTheaterLayoutKind layout = SquadTheaterLayoutKind.FendaDeAurora, bool isArchonBase = false)
        {
            EnsureInitialized();
            if (_ambienceSource != null)
            {
                string chosenPath;
                AudioClip clip = LoadAmbienceClipWithFallback(planetId, layout, isArchonBase, out chosenPath);
                if (clip != null)
                {
                    _activeAmbiencePath = chosenPath;
                    bool sameClip = _ambienceSource.clip == clip;
                    _ambienceSource.clip = clip;
                    _ambienceSource.loop = true;
                    ApplyMuteAndVolumes();

                    if (Application.isPlaying && (!sameClip || !_ambienceSource.isPlaying))
                    {
                        _ambienceSource.Play();
                    }
                }
            }

            // ArchonBase scene owns global GameAudioManager BGM; avoid dual music playback there unless SetBiomeMusic is called explicitly.
            if (!isArchonBase)
            {
                SetBiomeMusic(planetId, layout, isArchonBase: false);
            }
        }

        public void StopAmbience()
        {
            if (_ambienceSource == null)
            {
                return;
            }

            _activeAmbiencePath = string.Empty;
            _ambienceSource.Stop();
            _ambienceSource.clip = null;
        }

        public void PlayUiClick()
        {
            PlayThrottled(SquadSfxCategory.Ui, UiClickPrimaryPath, UiClickFallbackPath, ref _lastClickTime, CooldownClick, 0.70f, 0f);
        }

        public void PlayOrderAck()
        {
            PlayOrderAck(SquadOrderSfxKind.Move);
        }

        public void PlayOrderAck(SquadOrderSfxKind order)
        {
            string primary = GetOrderAckPath(order);
            PlayThrottled(SquadSfxCategory.Order, primary, OrderAckPath, ref _lastOrderTime, CooldownOrder, order == SquadOrderSfxKind.Stop ? 0.56f : 0.70f, 0f);
        }

        public void PlayBuildPlaced()
        {
            PlayThrottled(SquadSfxCategory.Order, BuildPlacedPath, null, ref _lastBuildPlacedTime, CooldownBuild, 0.85f, 0f);
        }

        public void PlayBuildComplete()
        {
            PlayThrottled(SquadSfxCategory.Order, BuildCompletePath, null, ref _lastBuildCompleteTime, CooldownBuild, 0.90f, 0f);
        }

        public void PlayUnitReady()
        {
            PlayThrottled(SquadSfxCategory.Order, UnitReadyPath, null, ref _lastUnitReadyTime, CooldownUnitReady, 0.85f, 0f);
        }

        public void PlayLevelUp()
        {
            PlayThrottled(SquadSfxCategory.Progression, LevelUpPath, BuildCompletePath, ref _lastLevelUpTime, CooldownProgression, 0.92f, 0f);
        }

        public void PlayResearchComplete()
        {
            PlayThrottled(SquadSfxCategory.Progression, ResearchCompletePath, BuildCompletePath, ref _lastResearchCompleteTime, CooldownProgression, 0.88f, 0f);
        }

        public void PlayStructureUpgraded()
        {
            PlayThrottled(SquadSfxCategory.Progression, StructureUpgradedPath, BuildCompletePath, ref _lastStructureUpgradedTime, CooldownProgression, 0.88f, 0f);
        }

        public void PlayHeroRevived()
        {
            PlayThrottled(SquadSfxCategory.Progression, HeroRevivedPath, UnitReadyPath, ref _lastHeroRevivedTime, CooldownProgression, 0.90f, 0f);
        }

        public void PlayMinimapPing()
        {
            PlayThrottled(SquadSfxCategory.Alert, MinimapPingPrimaryPath, MinimapPingFallbackPath, ref _lastPingTime, CooldownPing, 0.82f, 0f);
        }

        public void PlayAbilityCast(SquadAbilityKind kind)
        {
            string primary;
            string fallback;
            GetAbilitySfxPaths(kind, out primary, out fallback);
            float vol = kind == SquadAbilityKind.SuicideDetonate ? 0.92f : 0.78f;
            PlayThrottled(SquadSfxCategory.Ability, primary, fallback, ref _lastAbilityTime, CooldownAbility, vol, 0f);
        }

        public void PlayAbilityCastAt(SquadAbilityKind kind, Vector3 worldPos)
        {
            float maxDist = kind == SquadAbilityKind.SuicideDetonate || kind == SquadAbilityKind.AreaDamage
                ? MaxLargeEventAudibleDist
                : MaxHitAudibleDist;
            float atten = ComputeDistanceAttenuation(worldPos, FullAudibleDist, maxDist);
            if (atten <= MinAudibleAttenuation)
            {
                return;
            }

            float pan = ComputeStereoPan(worldPos);
            string primary;
            string fallback;
            GetAbilitySfxPaths(kind, out primary, out fallback);
            float vol = (kind == SquadAbilityKind.SuicideDetonate ? 0.92f : 0.78f) * atten;
            PlayThrottled(SquadSfxCategory.Ability, primary, fallback, ref _lastAbilityTime, CooldownAbility, vol, pan);
        }

        public void PlayUnitDeath(bool largeOrMechanical = false)
        {
            string path = largeOrMechanical
                ? NextVariantPath(GroundDeathHeavyPaths, ref _heavyDeathIndex)
                : NextVariantPath(GroundDeathLightPaths, ref _lightDeathIndex);
            PlayThrottled(SquadSfxCategory.Death, path, null, ref _lastDeathTime, CooldownUnitDeath, largeOrMechanical ? 0.78f : 0.56f, 0f);
        }

        public void PlayUnitDeathAt(Vector3 worldPos, bool largeOrMechanical = false)
        {
            float atten = ComputeDistanceAttenuation(worldPos, FullAudibleDist, largeOrMechanical ? MaxLargeEventAudibleDist : MaxHitAudibleDist);
            if (atten <= MinAudibleAttenuation)
            {
                return;
            }

            float pan = ComputeStereoPan(worldPos);
            string path = largeOrMechanical
                ? NextVariantPath(GroundDeathHeavyPaths, ref _heavyDeathIndex)
                : NextVariantPath(GroundDeathLightPaths, ref _lightDeathIndex);
            PlayThrottled(SquadSfxCategory.Death, path, null, ref _lastDeathTime, CooldownUnitDeath, (largeOrMechanical ? 0.78f : 0.56f) * atten, pan);
        }

        public void PlayHit(bool heavy = false)
        {
            if (heavy)
            {
                string path = NextVariantPath(HeavyHitPaths, ref _heavyHitIndex);
                PlayThrottled(SquadSfxCategory.Combat, path, null, ref _lastHeavyHitTime, CooldownHeavyHit, 0.65f, 0f);
            }
            else
            {
                string path = NextVariantPath(LightHitPaths, ref _lightHitIndex);
                PlayThrottled(SquadSfxCategory.Combat, path, null, ref _lastLightHitTime, CooldownLightHit, 0.48f, 0f);
            }
        }

        public void PlayHitAt(Vector3 worldPos, bool heavy = false)
        {
            float atten = ComputeDistanceAttenuation(worldPos, FullAudibleDist, MaxHitAudibleDist);
            if (atten <= MinAudibleAttenuation)
            {
                return;
            }

            float pan = ComputeStereoPan(worldPos);
            if (heavy)
            {
                string path = NextVariantPath(HeavyHitPaths, ref _heavyHitIndex);
                PlayThrottled(SquadSfxCategory.Combat, path, null, ref _lastHeavyHitTime, CooldownHeavyHit, 0.65f * atten, pan);
            }
            else
            {
                string path = NextVariantPath(LightHitPaths, ref _lightHitIndex);
                PlayThrottled(SquadSfxCategory.Combat, path, null, ref _lastLightHitTime, CooldownLightHit, 0.48f * atten, pan);
            }
        }

        public void PlayExplosion(bool big = false)
        {
            if (big)
            {
                PlayThrottled(SquadSfxCategory.Combat, ExplosionBigPrimaryPath, ExplosionBigFallbackPath, ref _lastExplosionTime, CooldownExplosion, 0.90f, 0f);
            }
            else
            {
                PlayThrottled(SquadSfxCategory.Combat, ExplosionStandardPath, null, ref _lastExplosionTime, CooldownExplosion, 0.74f, 0f);
            }
        }

        public void PlayExplosionAt(Vector3 worldPos, bool big = false)
        {
            float atten = ComputeDistanceAttenuation(worldPos, FullAudibleDist, big ? MaxLargeEventAudibleDist : MaxHitAudibleDist);
            if (atten <= MinAudibleAttenuation)
            {
                return;
            }

            float pan = ComputeStereoPan(worldPos);
            if (big)
            {
                PlayThrottled(SquadSfxCategory.Combat, ExplosionBigPrimaryPath, ExplosionBigFallbackPath, ref _lastExplosionTime, CooldownExplosion, 0.90f * atten, pan);
            }
            else
            {
                PlayThrottled(SquadSfxCategory.Combat, ExplosionStandardPath, null, ref _lastExplosionTime, CooldownExplosion, 0.74f * atten, pan);
            }
        }

        public void PlayWarningHorn()
        {
            if (PlayThrottled(SquadSfxCategory.Alert, WarningHornPath, null, ref _lastWarningTime, CooldownWarning, 0.92f, 0f))
            {
                TriggerAlertDuck();
            }
        }

        public void PlayVictory()
        {
            if (PlayThrottled(SquadSfxCategory.Outcome, VictoryPrimaryPath, VictoryFallbackPath, ref _lastOutcomeTime, CooldownOutcome, 0.95f, 0f))
            {
                TriggerAlertDuck();
            }
        }

        public void PlayDefeat()
        {
            if (PlayThrottled(SquadSfxCategory.Outcome, DefeatPath, null, ref _lastOutcomeTime, CooldownOutcome, 0.95f, 0f))
            {
                TriggerAlertDuck();
            }
        }

        public void PlayError()
        {
            PlayThrottled(SquadSfxCategory.Ui, ErrorPrimaryPath, ErrorFallbackPath, ref _lastErrorTime, CooldownError, 0.75f, 0f);
        }

        private AudioClip LoadAmbienceClipWithFallback(
            string planetId,
            SquadTheaterLayoutKind layout,
            bool isArchonBase,
            out string chosenPath)
        {
            if (!isArchonBase && IsGlacialTheater(planetId))
            {
                AudioClip glacialClip = LoadClip(AmbienceGlacialOptionalPath);
                if (glacialClip != null)
                {
                    chosenPath = AmbienceGlacialOptionalPath;
                    return glacialClip;
                }
            }

            string resolved = ResolveAmbiencePath(planetId, layout, isArchonBase);
            AudioClip clip = LoadClip(resolved);
            if (clip != null)
            {
                chosenPath = resolved;
                return clip;
            }

            string fallback = isArchonBase ? AmbienceArchonBasePath : AmbienceKhardunCraterPath;
            clip = LoadClip(fallback);
            if (clip != null)
            {
                chosenPath = fallback;
                return clip;
            }

            clip = LoadClip(AmbienceArchonBasePath);
            chosenPath = clip != null ? AmbienceArchonBasePath : string.Empty;
            return clip;
        }

        private AudioClip LoadBgmClipWithFallback(
            string theaterId,
            SquadTheaterLayoutKind layout,
            bool isArchonBase,
            out string chosenPath)
        {
            if (!isArchonBase && IsGlacialTheater(theaterId))
            {
                AudioClip glacialClip = LoadClip(BgmGlacialOptionalPath);
                if (glacialClip != null)
                {
                    chosenPath = BgmGlacialOptionalPath;
                    return glacialClip;
                }
            }

            string resolved = ResolveBgmPath(theaterId, layout, isArchonBase);
            string[] candidates =
            {
                resolved,
                BgmTacticalCombatPath,
                BgmSpaceExplorationV1Path,
                BgmMainMenuPath
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                string candidate = candidates[i];
                if (string.IsNullOrEmpty(candidate))
                {
                    continue;
                }

                AudioClip clip = LoadClip(candidate);
                if (clip != null)
                {
                    chosenPath = candidate;
                    return clip;
                }
            }

            chosenPath = string.Empty;
            return null;
        }

        private float ComputeDistanceAttenuation(Vector3 worldPos, float fullDist, float maxDist)
        {
            if (!IsFiniteVector(worldPos))
            {
                return 0f;
            }

            Vector3 focus;
            if (!TryGetListenerFocus(out focus) || !IsFiniteVector(focus))
            {
                return 1f;
            }

            float dx = worldPos.x - focus.x;
            float dz = worldPos.z - focus.z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist <= fullDist)
            {
                return 1f;
            }

            if (dist >= maxDist || maxDist <= fullDist)
            {
                return 0f;
            }

            float t = (dist - fullDist) / (maxDist - fullDist);
            float atten = 1f - t;
            return atten * atten;
        }

        private float ComputeStereoPan(Vector3 worldPos)
        {
            if (!IsFiniteVector(worldPos))
            {
                return 0f;
            }

            Vector3 focus;
            if (!TryGetListenerFocus(out focus) || !IsFiniteVector(focus))
            {
                return 0f;
            }

            Vector3 offset = new Vector3(worldPos.x - focus.x, 0f, worldPos.z - focus.z);
            if (offset.sqrMagnitude <= 0.25f)
            {
                return 0f;
            }

            Vector3 listenerRight = GetListenerRightVector();
            float lateral = Vector3.Dot(offset, listenerRight);
            float normalized = lateral / PanFullWidthDist;
            return Mathf.Clamp(normalized * MaxStereoPan, -MaxStereoPan, MaxStereoPan);
        }

        private Vector3 GetListenerRightVector()
        {
            if (_cachedRtsCamera == null)
            {
                _cachedRtsCamera = GetComponentInChildren<SquadRtsCamera>(true);
            }

            Vector3 right = Vector3.right;
            if (_cachedRtsCamera != null && _cachedRtsCamera.Cam != null)
            {
                right = _cachedRtsCamera.Cam.transform.right;
            }
            else if (_cachedRtsCamera != null)
            {
                right = Quaternion.Euler(0f, _cachedRtsCamera.Yaw, 0f) * Vector3.right;
            }
            else if (Camera.main != null)
            {
                right = Camera.main.transform.right;
            }

            right.y = 0f;
            float magSq = right.sqrMagnitude;
            if (magSq <= 0.0001f || float.IsNaN(magSq) || float.IsInfinity(magSq))
            {
                return Vector3.right;
            }

            return right / Mathf.Sqrt(magSq);
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
                && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
                && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }

        private bool TryGetListenerFocus(out Vector3 focus)
        {
            if (_listenerFocusProvider != null)
            {
                Vector3? provided = _listenerFocusProvider();
                if (provided.HasValue)
                {
                    focus = provided.Value;
                    return true;
                }
            }

            if (_cachedRtsCamera == null)
            {
                _cachedRtsCamera = GetComponentInChildren<SquadRtsCamera>(true);
            }

            if (_cachedRtsCamera != null)
            {
                focus = _cachedRtsCamera.Focus;
                return true;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                focus = mainCam.transform.position;
                return true;
            }

            focus = Vector3.zero;
            return false;
        }

        private void EnsureInitialized()
        {
            bool createdAny = false;
            if (_ambienceSource == null)
            {
                // Prefix SFXLoop_/MysticLoop_ plus RegisterAmbientSource prevents GameSettingsManager.ApplyAudio from overwriting router-managed volumes.
                _ambienceSource = CreateManagedSource("SFXLoop_SquadRtsAmbience", loop: true, priority: 160);
                createdAny = true;
            }

            if (_bgmSource == null)
            {
                _bgmSource = CreateManagedSource("MysticLoop_SquadRtsBgm", loop: true, priority: 128);
                createdAny = true;
            }

            if (_uiSfxSource == null)
            {
                _uiSfxSource = CreateManagedSource("MysticLoop_SquadRtsUiSfx", loop: false, priority: 48);
                createdAny = true;
            }

            if (_orderSfxSource == null)
            {
                _orderSfxSource = CreateManagedSource("MysticLoop_SquadRtsOrderSfx", loop: false, priority: 64);
                createdAny = true;
            }

            if (_alertSfxSource == null)
            {
                _alertSfxSource = CreateManagedSource("MysticLoop_SquadRtsAlertSfx", loop: false, priority: 32);
                createdAny = true;
            }

            for (int i = 0; i < _combatSfxSources.Length; i++)
            {
                if (_combatSfxSources[i] == null)
                {
                    _combatSfxSources[i] = CreateManagedSource("MysticLoop_SquadRtsCombatSfx_" + i, loop: false, priority: 112);
                    createdAny = true;
                }
            }

            if (createdAny)
            {
                ResetCategoryCooldownsIfUninitialized();
            }

            if (!_subscribed)
            {
                GameSettingsManager.OnSettingsChanged -= ApplyMuteAndVolumes;
                GameSettingsManager.OnSettingsChanged += ApplyMuteAndVolumes;
                _subscribed = true;
            }

            ApplyMuteAndVolumes();
        }

        private void ResetCategoryCooldownsIfUninitialized()
        {
            for (int i = 0; i < _categoryLastPlayedTime.Length; i++)
            {
                if (_categoryLastPlayedTime[i] == 0f)
                {
                    _categoryLastPlayedTime[i] = float.NegativeInfinity;
                }
            }
        }

        private void UnsubscribeSettings()
        {
            if (!_subscribed)
            {
                return;
            }

            GameSettingsManager.OnSettingsChanged -= ApplyMuteAndVolumes;
            _subscribed = false;
        }

        private AudioSource CreateManagedSource(string childName, bool loop, int priority)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.panStereo = 0f;
            source.priority = priority;
            source.mute = _muted;
            GameSettingsManager.RegisterAmbientSource(source);
            return source;
        }

        private void DestroyManagedSource(ref AudioSource source, bool clearClip)
        {
            if (source == null)
            {
                return;
            }

            GameSettingsManager.UnregisterAmbientSource(source);
            source.Stop();
            if (clearClip)
            {
                source.clip = null;
            }

            DestroyOwnedSourceObject(source);
            source = null;
        }

        private void DestroyOwnedSourceObject(AudioSource source)
        {
            if (source == null || source.gameObject == null || source.gameObject == gameObject)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(source.gameObject);
            }
        }

        private void TriggerAlertDuck()
        {
            _alertDuckUntil = Time.unscaledTime + AlertDuckDurationSeconds;
            ApplyMuteAndVolumes();
        }

        private float GetCombatAlertDuckFactor()
        {
            return Time.unscaledTime < _alertDuckUntil ? AlertDuckCombatGain : 1f;
        }

        private void ApplyMuteAndVolumes()
        {
            float sfxVolume = ReadSfxVolume();
            float ambienceVolume = ReadAmbienceVolume();
            float musicVolume = ReadMusicVolume();

            float musicDuck = _paused ? PauseMusicDuckFactor : 1f;
            float ambienceDuck = _paused ? PauseAmbienceDuckFactor : 1f;
            float worldSfxDuck = _paused ? PauseWorldSfxDuckFactor : 1f;
            float combatEffectiveVol = Mathf.Clamp01(sfxVolume * CombatMixGain * worldSfxDuck * GetCombatAlertDuckFactor());

            if (_ambienceSource != null)
            {
                _ambienceSource.mute = _muted;
                _ambienceSource.volume = _muted ? 0f : Mathf.Clamp01(ambienceVolume * ambienceDuck);
            }

            if (_bgmSource != null)
            {
                bool bgmMuted = _muted || _musicMuted;
                _bgmSource.mute = bgmMuted;
                _bgmSource.volume = bgmMuted ? 0f : Mathf.Clamp01(musicVolume * BgmMixGain * musicDuck);
            }

            if (_uiSfxSource != null)
            {
                _uiSfxSource.mute = _muted;
                _uiSfxSource.volume = _muted ? 0f : sfxVolume;
            }

            if (_alertSfxSource != null)
            {
                _alertSfxSource.mute = _muted;
                _alertSfxSource.volume = _muted ? 0f : sfxVolume;
            }

            if (_orderSfxSource != null)
            {
                _orderSfxSource.mute = _muted;
                _orderSfxSource.volume = _muted ? 0f : Mathf.Clamp01(sfxVolume * worldSfxDuck);
            }

            for (int i = 0; i < _combatSfxSources.Length; i++)
            {
                AudioSource src = _combatSfxSources[i];
                if (src != null)
                {
                    src.mute = _muted;
                    src.volume = _muted ? 0f : combatEffectiveVol;
                }
            }

            if (_lastObservedMusicVolume >= 0f && Mathf.Abs(musicVolume - _lastObservedMusicVolume) > 0.0005f)
            {
                _lastObservedMusicVolume = musicVolume;
                OnMusicVolumeChanged?.Invoke(musicVolume);
            }
            else if (_lastObservedMusicVolume < 0f)
            {
                _lastObservedMusicVolume = musicVolume;
            }
        }

        private AudioSource SelectSourceForCategory(SquadSfxCategory category)
        {
            switch (category)
            {
                case SquadSfxCategory.Ui:
                    return _uiSfxSource;
                case SquadSfxCategory.Order:
                case SquadSfxCategory.Progression:
                    return _orderSfxSource;
                case SquadSfxCategory.Alert:
                case SquadSfxCategory.Outcome:
                    return _alertSfxSource;
                case SquadSfxCategory.Combat:
                case SquadSfxCategory.Ability:
                case SquadSfxCategory.Death:
                default:
                    return SelectCombatVoice();
            }
        }

        private AudioSource SelectCombatVoice()
        {
            int count = _combatSfxSources.Length;
            for (int i = 0; i < count; i++)
            {
                int idx = (_combatVoiceIndex + i) % count;
                AudioSource candidate = _combatSfxSources[idx];
                if (candidate != null && !candidate.isPlaying)
                {
                    _combatVoiceIndex = (idx + 1) % count;
                    return candidate;
                }
            }

            AudioSource fallback = _combatSfxSources[_combatVoiceIndex % count];
            _combatVoiceIndex = (_combatVoiceIndex + 1) % count;
            return fallback;
        }

        private static float GetCategoryCooldown(SquadSfxCategory category)
        {
            switch (category)
            {
                case SquadSfxCategory.Ui:
                    return CategoryCooldownUi;
                case SquadSfxCategory.Order:
                    return CategoryCooldownOrder;
                case SquadSfxCategory.Alert:
                    return CategoryCooldownAlert;
                case SquadSfxCategory.Progression:
                    return CategoryCooldownProgression;
                case SquadSfxCategory.Combat:
                    return CategoryCooldownCombat;
                case SquadSfxCategory.Ability:
                    return CategoryCooldownAbility;
                case SquadSfxCategory.Death:
                    return CategoryCooldownDeath;
                case SquadSfxCategory.Outcome:
                    return CategoryCooldownOutcome;
                default:
                    return CategoryCooldownCombat;
            }
        }

        private float ComputeCategoryEffectiveVolume(SquadSfxCategory category, float sfxVolume)
        {
            switch (category)
            {
                case SquadSfxCategory.Ui:
                case SquadSfxCategory.Alert:
                case SquadSfxCategory.Outcome:
                    return sfxVolume;
                case SquadSfxCategory.Order:
                case SquadSfxCategory.Progression:
                    return Mathf.Clamp01(sfxVolume * (_paused ? PauseWorldSfxDuckFactor : 1f));
                case SquadSfxCategory.Combat:
                case SquadSfxCategory.Ability:
                case SquadSfxCategory.Death:
                default:
                    return Mathf.Clamp01(sfxVolume * CombatMixGain * (_paused ? PauseWorldSfxDuckFactor : 1f) * GetCombatAlertDuckFactor());
            }
        }

        private bool PlayThrottled(
            SquadSfxCategory category,
            string primaryPath,
            string fallbackPath,
            ref float lastPlayedTime,
            float minCooldownSeconds,
            float volumeScale,
            float stereoPan)
        {
            if (_muted || volumeScale <= 0.001f)
            {
                return false;
            }

            EnsureInitialized();
            AudioSource source = SelectSourceForCategory(category);
            if (source == null)
            {
                return false;
            }

            float now = Time.unscaledTime;
            if (now >= lastPlayedTime && (now - lastPlayedTime) < minCooldownSeconds)
            {
                return false;
            }

            int catIdx = (int)category;
            float catCooldown = GetCategoryCooldown(category);
            if (catCooldown > 0f && catIdx >= 0 && catIdx < _categoryLastPlayedTime.Length)
            {
                float lastCat = _categoryLastPlayedTime[catIdx];
                if (now >= lastCat && (now - lastCat) < catCooldown)
                {
                    return false;
                }
            }

            AudioClip clip = string.IsNullOrEmpty(fallbackPath)
                ? LoadClip(primaryPath)
                : LoadClipWithFallback(primaryPath, fallbackPath);

            if (clip == null)
            {
                return false;
            }

            float sfxVolume = ReadSfxVolume();
            float effectiveVol = ComputeCategoryEffectiveVolume(category, sfxVolume);
            if (effectiveVol <= 0.001f)
            {
                return false;
            }

            lastPlayedTime = now;
            if (catIdx >= 0 && catIdx < _categoryLastPlayedTime.Length)
            {
                _categoryLastPlayedTime[catIdx] = now;
            }

            source.mute = false;
            source.volume = effectiveVol;
            source.panStereo = IsSpatialCategory(category)
                ? Mathf.Clamp(stereoPan, -MaxStereoPan, MaxStereoPan)
                : 0f;

            if (Application.isPlaying)
            {
                source.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
            }

            return true;
        }

        private static bool IsSpatialCategory(SquadSfxCategory category)
        {
            return category == SquadSfxCategory.Combat
                || category == SquadSfxCategory.Ability
                || category == SquadSfxCategory.Death;
        }

        private AudioClip LoadClip(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                return null;
            }

            AudioClip cached;
            if (_clipCache.TryGetValue(resourcePath, out cached))
            {
                return cached;
            }

            AudioClip loaded = Resources.Load<AudioClip>(resourcePath);
            _clipCache[resourcePath] = loaded;
            return loaded;
        }

        private AudioClip LoadClipWithFallback(string primaryPath, string fallbackPath)
        {
            AudioClip primary = LoadClip(primaryPath);
            if (primary != null)
            {
                return primary;
            }

            return LoadClip(fallbackPath);
        }

        private static string NextVariantPath(string[] paths, ref int index)
        {
            if (paths == null || paths.Length == 0)
            {
                return null;
            }

            int safeIndex = index % paths.Length;
            if (safeIndex < 0)
            {
                safeIndex = 0;
            }

            index = (safeIndex + 1) % paths.Length;
            return paths[safeIndex];
        }

        private static float ReadSfxVolume()
        {
            try
            {
                GameSettingsManager.EnsureLoaded();
                return Mathf.Clamp01(GameSettingsManager.SfxVolume);
            }
            catch
            {
                return FallbackSfxVolume;
            }
        }

        private static float ReadAmbienceVolume()
        {
            try
            {
                GameSettingsManager.EnsureLoaded();
                return Mathf.Clamp01(GameSettingsManager.AmbientVolume * AmbienceMixGain);
            }
            catch
            {
                return FallbackAmbienceVolume;
            }
        }

        private static float ReadMusicVolume()
        {
            try
            {
                GameSettingsManager.EnsureLoaded();
                return Mathf.Clamp01(GameSettingsManager.MusicVolume);
            }
            catch
            {
                return FallbackMusicVolume;
            }
        }
    }
}
