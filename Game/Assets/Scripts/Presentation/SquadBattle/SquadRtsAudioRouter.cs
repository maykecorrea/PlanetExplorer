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

    /// <summary>
    /// Audio router for SquadBattle RTS mode.
    /// Routes biome-specific ambience loops across all 26 planets using GameSettingsManager.AmbientVolume,
    /// caches Resources.Load clips once, maps all 21 SquadAbilityKinds, ground unit deaths and order variants,
    /// and applies camera-distance attenuation/culling so off-screen hits never starve on-screen SFX.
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
        private const string AmbienceKhardunCraterPath = "Audio/SFX/ambience/amb_khardun_crater_loop";
        private const string AmbienceMarDeNevoaPath = "Audio/SFX/ambience/amb_mar_de_nevoa_loop";
        private const string AmbienceMiragemVidroPath = "Audio/SFX/ambience/amb_miragem_vidro_loop";
        private const string AmbienceNoZeroPath = "Audio/SFX/ambience/amb_no_zero_loop";
        private const string AmbienceSecretSanctuaryPath = "Audio/SFX/ambience/amb_secret_sanctuary_loop";
        private const string AmbienceSelvaVyrPath = "Audio/SFX/ambience/amb_selva_vyr_loop";
        private const string AmbienceSpaceDeepPath = "Audio/SFX/ambience/amb_space_deep_loop";
        private const string AmbienceVaelmoraSubmergedPath = "Audio/SFX/ambience/amb_vaelmora_submerged_loop";
        private const string AmbienceVaelmoraSurfacePath = "Audio/SFX/ambience/amb_vaelmora_surface_loop";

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
                // 10 campaign planets
                { "planet_terra_verde", AmbienceVaelmoraSurfacePath },
                { "planet_oceania", AmbienceVaelmoraSubmergedPath },
                { "planet_ferrum", AmbienceFerrumIxPath },
                { "planet_cristal", AmbienceMiragemVidroPath },
                { "planet_vulcan", AmbienceFerrumIxPath },
                { "planet_duna", AmbienceKhardunCraterPath },
                { "planet_vyr", AmbienceSelvaVyrPath },
                { "planet_fenda", AmbienceFendaDestrocosPath },
                { "planet_eclipse", AmbienceEclipsePerpetuoPath },
                { "planet_anu_core", AmbienceCoracaoAnuPath },
                // 1 secret sanctuary planet
                { SecretPlanetBiomeRegistry.SecretPlanetId, AmbienceSecretSanctuaryPath },
                // 15 extra cosmos planets
                { "cosmos_planet_12", AmbienceAureaNexoPath },
                { "cosmos_planet_13", AmbienceMarDeNevoaPath },
                { "cosmos_planet_14", AmbienceFerrumIxPath },
                { "cosmos_planet_15", AmbienceSelvaVyrPath },
                { "cosmos_planet_16", AmbienceMiragemVidroPath },
                { "cosmos_planet_17", AmbienceEclipsePerpetuoPath },
                { "cosmos_planet_18", AmbienceVaelmoraSubmergedPath },
                { "cosmos_planet_19", AmbienceNoZeroPath },
                { "cosmos_planet_20", AmbienceVaelmoraSurfacePath },
                { "cosmos_planet_21", AmbienceKhardunCraterPath },
                { "cosmos_planet_22", AmbienceDreamWorldPath },
                { "cosmos_planet_23", AmbienceMiragemVidroPath },
                { "cosmos_planet_24", AmbienceCavernPath },
                { "cosmos_planet_25", AmbienceSpaceDeepPath },
                { "cosmos_planet_jupiter", AmbienceMarDeNevoaPath }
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
        private const float CooldownEventChime = 0.25f;
        private const float CooldownPing = 0.22f;
        private const float CooldownWarning = 4.00f;
        private const float CooldownError = 0.25f;
        private const float CooldownOutcome = 1.00f;

        private const float FallbackSfxVolume = 0.70f;
        private const float FallbackAmbienceVolume = 0.40f;
        // Matches SfxCategoryRules.DefaultGain(SfxCategory.Ambience) = 0.45f.
        private const float AmbienceMixGain = 0.45f;

        private const float FullAudibleDist = 28f;
        private const float MaxHitAudibleDist = 72f;
        private const float MaxLargeEventAudibleDist = 90f;
        private const float MinAudibleAttenuation = 0.08f;

        private readonly Dictionary<string, AudioClip> _clipCache =
            new Dictionary<string, AudioClip>(StringComparer.Ordinal);

        private AudioSource _sfxSource;
        private AudioSource _ambienceSource;
        private Func<Vector3?> _listenerFocusProvider;
        private SquadRtsCamera _cachedRtsCamera;
        private string _activeAmbiencePath = string.Empty;
        private bool _muted;
        private bool _subscribed;
        private int _lightHitIndex;
        private int _heavyHitIndex;
        private int _lightDeathIndex;
        private int _heavyDeathIndex;

        private float _lastClickTime = float.NegativeInfinity;
        private float _lastOrderTime = float.NegativeInfinity;
        private float _lastBuildPlacedTime = float.NegativeInfinity;
        private float _lastBuildCompleteTime = float.NegativeInfinity;
        private float _lastUnitReadyTime = float.NegativeInfinity;
        private float _lastEventChimeTime = float.NegativeInfinity;
        private float _lastLightHitTime = float.NegativeInfinity;
        private float _lastHeavyHitTime = float.NegativeInfinity;
        private float _lastExplosionTime = float.NegativeInfinity;
        private float _lastDeathTime = float.NegativeInfinity;
        private float _lastAbilityTime = float.NegativeInfinity;
        private float _lastPingTime = float.NegativeInfinity;
        private float _lastWarningTime = float.NegativeInfinity;
        private float _lastErrorTime = float.NegativeInfinity;
        private float _lastOutcomeTime = float.NegativeInfinity;

        public string ActiveAmbiencePath => _activeAmbiencePath;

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

        /// <summary>Resolves a verified ambience Resources path for any of the 26 conquest planets or layout fallback.</summary>
        public static string ResolveAmbiencePath(
            string planetId,
            SquadTheaterLayoutKind layout = SquadTheaterLayoutKind.FendaDeAurora,
            bool isArchonBase = false)
        {
            if (isArchonBase)
            {
                return AmbienceArchonBasePath;
            }

            if (!string.IsNullOrEmpty(planetId))
            {
                string mapped;
                if (PlanetAmbienceMap.TryGetValue(planetId, out mapped) && !string.IsNullOrEmpty(mapped))
                {
                    return mapped;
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

            if (_ambienceSource != null)
            {
                GameSettingsManager.UnregisterAmbientSource(_ambienceSource);
                _ambienceSource.Stop();
                _ambienceSource.clip = null;
                DestroyOwnedSourceObject(_ambienceSource);
                _ambienceSource = null;
            }

            if (_sfxSource != null)
            {
                _sfxSource.Stop();
                DestroyOwnedSourceObject(_sfxSource);
                _sfxSource = null;
            }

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
            GameSettingsManager.EnsureLoaded();
            GameSettingsManager.SetMusicVolume(Mathf.Clamp01(normalizedVolume));
            ApplyMuteAndVolumes();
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
            if (_ambienceSource == null)
            {
                return;
            }

            string path = ResolveAmbiencePath(planetId, layout, isArchonBase);
            AudioClip clip = LoadClipWithFallback(path, isArchonBase ? AmbienceArchonBasePath : AmbienceKhardunCraterPath);
            if (clip == null)
            {
                clip = LoadClip(AmbienceArchonBasePath);
            }

            if (clip == null)
            {
                return;
            }

            _activeAmbiencePath = path;
            bool sameClip = _ambienceSource.clip == clip;
            _ambienceSource.clip = clip;
            _ambienceSource.loop = true;
            ApplyMuteAndVolumes();

            if (Application.isPlaying && (!sameClip || !_ambienceSource.isPlaying))
            {
                _ambienceSource.Play();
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
            PlayThrottled(UiClickPrimaryPath, UiClickFallbackPath, ref _lastClickTime, CooldownClick, 0.70f);
        }

        public void PlayOrderAck()
        {
            PlayOrderAck(SquadOrderSfxKind.Move);
        }

        public void PlayOrderAck(SquadOrderSfxKind order)
        {
            string primary = GetOrderAckPath(order);
            PlayThrottled(primary, OrderAckPath, ref _lastOrderTime, CooldownOrder, order == SquadOrderSfxKind.Stop ? 0.56f : 0.70f);
        }

        public void PlayBuildPlaced()
        {
            PlayThrottled(BuildPlacedPath, null, ref _lastBuildPlacedTime, CooldownBuild, 0.85f);
        }

        public void PlayBuildComplete()
        {
            PlayThrottled(BuildCompletePath, null, ref _lastBuildCompleteTime, CooldownBuild, 0.90f);
        }

        public void PlayUnitReady()
        {
            PlayThrottled(UnitReadyPath, null, ref _lastUnitReadyTime, CooldownUnitReady, 0.85f);
        }

        public void PlayLevelUp()
        {
            PlayThrottled(LevelUpPath, BuildCompletePath, ref _lastEventChimeTime, CooldownEventChime, 0.92f);
        }

        public void PlayResearchComplete()
        {
            PlayThrottled(ResearchCompletePath, BuildCompletePath, ref _lastEventChimeTime, CooldownEventChime, 0.88f);
        }

        public void PlayStructureUpgraded()
        {
            PlayThrottled(StructureUpgradedPath, BuildCompletePath, ref _lastEventChimeTime, CooldownEventChime, 0.88f);
        }

        public void PlayHeroRevived()
        {
            PlayThrottled(HeroRevivedPath, UnitReadyPath, ref _lastEventChimeTime, CooldownEventChime, 0.90f);
        }

        public void PlayMinimapPing()
        {
            PlayThrottled(MinimapPingPrimaryPath, MinimapPingFallbackPath, ref _lastPingTime, CooldownPing, 0.82f);
        }

        public void PlayAbilityCast(SquadAbilityKind kind)
        {
            string primary;
            string fallback;
            GetAbilitySfxPaths(kind, out primary, out fallback);
            float vol = kind == SquadAbilityKind.SuicideDetonate ? 0.92f : 0.78f;
            PlayThrottled(primary, fallback, ref _lastAbilityTime, CooldownAbility, vol);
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

            string primary;
            string fallback;
            GetAbilitySfxPaths(kind, out primary, out fallback);
            float vol = (kind == SquadAbilityKind.SuicideDetonate ? 0.92f : 0.78f) * atten;
            PlayThrottled(primary, fallback, ref _lastAbilityTime, CooldownAbility, vol);
        }

        public void PlayUnitDeath(bool largeOrMechanical = false)
        {
            string path = largeOrMechanical
                ? NextVariantPath(GroundDeathHeavyPaths, ref _heavyDeathIndex)
                : NextVariantPath(GroundDeathLightPaths, ref _lightDeathIndex);
            PlayThrottled(path, null, ref _lastDeathTime, CooldownUnitDeath, largeOrMechanical ? 0.78f : 0.56f);
        }

        public void PlayUnitDeathAt(Vector3 worldPos, bool largeOrMechanical = false)
        {
            float atten = ComputeDistanceAttenuation(worldPos, FullAudibleDist, largeOrMechanical ? MaxLargeEventAudibleDist : MaxHitAudibleDist);
            if (atten <= MinAudibleAttenuation)
            {
                return;
            }

            string path = largeOrMechanical
                ? NextVariantPath(GroundDeathHeavyPaths, ref _heavyDeathIndex)
                : NextVariantPath(GroundDeathLightPaths, ref _lightDeathIndex);
            PlayThrottled(path, null, ref _lastDeathTime, CooldownUnitDeath, (largeOrMechanical ? 0.78f : 0.56f) * atten);
        }

        public void PlayHit(bool heavy = false)
        {
            if (heavy)
            {
                string path = NextVariantPath(HeavyHitPaths, ref _heavyHitIndex);
                PlayThrottled(path, null, ref _lastHeavyHitTime, CooldownHeavyHit, 0.65f);
            }
            else
            {
                string path = NextVariantPath(LightHitPaths, ref _lightHitIndex);
                PlayThrottled(path, null, ref _lastLightHitTime, CooldownLightHit, 0.48f);
            }
        }

        public void PlayHitAt(Vector3 worldPos, bool heavy = false)
        {
            float atten = ComputeDistanceAttenuation(worldPos, FullAudibleDist, MaxHitAudibleDist);
            if (atten <= MinAudibleAttenuation)
            {
                return;
            }

            if (heavy)
            {
                string path = NextVariantPath(HeavyHitPaths, ref _heavyHitIndex);
                PlayThrottled(path, null, ref _lastHeavyHitTime, CooldownHeavyHit, 0.65f * atten);
            }
            else
            {
                string path = NextVariantPath(LightHitPaths, ref _lightHitIndex);
                PlayThrottled(path, null, ref _lastLightHitTime, CooldownLightHit, 0.48f * atten);
            }
        }

        public void PlayExplosion(bool big = false)
        {
            if (big)
            {
                PlayThrottled(ExplosionBigPrimaryPath, ExplosionBigFallbackPath, ref _lastExplosionTime, CooldownExplosion, 0.90f);
            }
            else
            {
                PlayThrottled(ExplosionStandardPath, null, ref _lastExplosionTime, CooldownExplosion, 0.74f);
            }
        }

        public void PlayExplosionAt(Vector3 worldPos, bool big = false)
        {
            float atten = ComputeDistanceAttenuation(worldPos, FullAudibleDist, big ? MaxLargeEventAudibleDist : MaxHitAudibleDist);
            if (atten <= MinAudibleAttenuation)
            {
                return;
            }

            if (big)
            {
                PlayThrottled(ExplosionBigPrimaryPath, ExplosionBigFallbackPath, ref _lastExplosionTime, CooldownExplosion, 0.90f * atten);
            }
            else
            {
                PlayThrottled(ExplosionStandardPath, null, ref _lastExplosionTime, CooldownExplosion, 0.74f * atten);
            }
        }

        public void PlayWarningHorn()
        {
            PlayThrottled(WarningHornPath, null, ref _lastWarningTime, CooldownWarning, 0.92f);
        }

        public void PlayVictory()
        {
            PlayThrottled(VictoryPrimaryPath, VictoryFallbackPath, ref _lastOutcomeTime, CooldownOutcome, 0.95f);
        }

        public void PlayDefeat()
        {
            PlayThrottled(DefeatPath, null, ref _lastOutcomeTime, CooldownOutcome, 0.95f);
        }

        public void PlayError()
        {
            PlayThrottled(ErrorPrimaryPath, ErrorFallbackPath, ref _lastErrorTime, CooldownError, 0.75f);
        }

        private float ComputeDistanceAttenuation(Vector3 worldPos, float fullDist, float maxDist)
        {
            Vector3 focus;
            if (!TryGetListenerFocus(out focus))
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
            if (_sfxSource == null)
            {
                _sfxSource = CreatePooledSource("SquadRtsSfx", loop: false, priority: 96);
            }

            if (_ambienceSource == null)
            {
                // Prefix SFXLoop_ keeps GameSettingsManager.ApplyAudio from overwriting ambience volume.
                _ambienceSource = CreatePooledSource("SFXLoop_SquadRtsAmbience", loop: true, priority: 160);
                GameSettingsManager.RegisterAmbientSource(_ambienceSource);
            }

            if (!_subscribed)
            {
                GameSettingsManager.OnSettingsChanged -= ApplyMuteAndVolumes;
                GameSettingsManager.OnSettingsChanged += ApplyMuteAndVolumes;
                _subscribed = true;
            }

            ApplyMuteAndVolumes();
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

        private AudioSource CreatePooledSource(string childName, bool loop, int priority)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.priority = priority;
            source.mute = _muted;
            return source;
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

        private void ApplyMuteAndVolumes()
        {
            float sfxVolume = ReadSfxVolume();
            float ambienceVolume = ReadAmbienceVolume();

            if (_sfxSource != null)
            {
                _sfxSource.mute = _muted;
                _sfxSource.volume = sfxVolume;
            }

            if (_ambienceSource != null)
            {
                _ambienceSource.mute = _muted;
                _ambienceSource.volume = ambienceVolume;
            }
        }

        private void PlayThrottled(
            string primaryPath,
            string fallbackPath,
            ref float lastPlayedTime,
            float minCooldownSeconds,
            float volumeScale)
        {
            if (_muted || volumeScale <= 0.001f)
            {
                return;
            }

            EnsureInitialized();
            if (_sfxSource == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now >= lastPlayedTime && (now - lastPlayedTime) < minCooldownSeconds)
            {
                return;
            }

            AudioClip clip = string.IsNullOrEmpty(fallbackPath)
                ? LoadClip(primaryPath)
                : LoadClipWithFallback(primaryPath, fallbackPath);

            if (clip == null)
            {
                return;
            }

            float sfxVolume = ReadSfxVolume();
            if (sfxVolume <= 0.001f)
            {
                return;
            }

            lastPlayedTime = now;
            _sfxSource.mute = false;
            _sfxSource.volume = sfxVolume;

            if (Application.isPlaying)
            {
                _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
            }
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
    }
}
