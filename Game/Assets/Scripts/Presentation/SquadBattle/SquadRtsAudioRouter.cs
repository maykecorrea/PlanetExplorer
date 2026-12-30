using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Audio router for SquadBattle RTS mode.
    /// Reuses GameSettingsManager SFX/BGM volume levels, caches all Resources.Load clips once,
    /// enforces per-event cooldown throttles against mass-battle clipping, and drives dedicated
    /// SFX and looping ambience AudioSources with clean teardown.
    /// </summary>
    public sealed class SquadRtsAudioRouter : MonoBehaviour
    {
        private const string AmbienceArchonBasePath = "Audio/SFX/ambience/amb_archon_base_loop";
        private const string AmbienceBattlefieldPath = "Audio/SFX/ambience/amb_khardun_crater_loop";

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

        private const float CooldownClick = 0.05f;
        private const float CooldownOrder = 0.09f;
        private const float CooldownHit = 0.08f;
        private const float CooldownExplosion = 0.14f;
        private const float CooldownBuild = 0.35f;
        private const float CooldownUnitReady = 0.60f;
        private const float CooldownWarning = 4.00f;
        private const float CooldownError = 0.25f;
        private const float CooldownOutcome = 1.00f;

        private const float FallbackSfxVolume = 0.70f;
        private const float FallbackAmbienceVolume = 0.35f;
        private const float AmbienceBgmScale = 0.45f;

        private readonly Dictionary<string, AudioClip> _clipCache =
            new Dictionary<string, AudioClip>(StringComparer.Ordinal);

        private AudioSource _sfxSource;
        private AudioSource _ambienceSource;
        private bool _muted;
        private bool _subscribed;
        private int _lightHitIndex;
        private int _heavyHitIndex;

        private float _lastClickTime = float.NegativeInfinity;
        private float _lastOrderTime = float.NegativeInfinity;
        private float _lastBuildPlacedTime = float.NegativeInfinity;
        private float _lastBuildCompleteTime = float.NegativeInfinity;
        private float _lastUnitReadyTime = float.NegativeInfinity;
        private float _lastHitTime = float.NegativeInfinity;
        private float _lastExplosionTime = float.NegativeInfinity;
        private float _lastWarningTime = float.NegativeInfinity;
        private float _lastErrorTime = float.NegativeInfinity;
        private float _lastOutcomeTime = float.NegativeInfinity;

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

            _clipCache.Clear();
        }

        public void StartBattleAmbience(bool isArchonBase = false)
        {
            EnsureInitialized();
            if (_ambienceSource == null)
            {
                return;
            }

            AudioClip clip = isArchonBase
                ? LoadClip(AmbienceArchonBasePath)
                : LoadClipWithFallback(AmbienceBattlefieldPath, AmbienceArchonBasePath);

            if (clip == null)
            {
                return;
            }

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

            _ambienceSource.Stop();
            _ambienceSource.clip = null;
        }

        public void PlayUiClick()
        {
            PlayThrottled(UiClickPrimaryPath, UiClickFallbackPath, ref _lastClickTime, CooldownClick, 0.70f);
        }

        public void PlayOrderAck()
        {
            PlayThrottled(OrderAckPath, null, ref _lastOrderTime, CooldownOrder, 0.72f);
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

        public void PlayHit(bool heavy = false)
        {
            string path = heavy
                ? NextVariantPath(HeavyHitPaths, ref _heavyHitIndex)
                : NextVariantPath(LightHitPaths, ref _lightHitIndex);

            PlayThrottled(path, null, ref _lastHitTime, CooldownHit, heavy ? 0.65f : 0.48f);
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
            if (_muted)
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
                return Mathf.Clamp01(GameSettingsManager.MusicVolume * AmbienceBgmScale);
            }
            catch
            {
                return FallbackAmbienceVolume;
            }
        }
    }
}
