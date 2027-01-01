using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.ConstructionVfx
{
    /// <summary>
    /// Lazy-loaded, polyphony-capped SFX helper for Construction &amp; Upgrade rigs.
    /// Enforces a strict global limit of 3 simultaneous active work loops so multiple
    /// concurrent builds stay lush without clipping or muddiness.
    /// </summary>
    public sealed class ConstructionUpgradeSfxPlayer : IDisposable
    {
        public const int MaxSimultaneousLoops = 3;

        private const string AudioRoot = "Audio/SFX/Construction/";
        private const float BaseLoopVolume = 0.42f;
        private const float BaseStartVolume = 0.62f;
        private const float BaseZapVolume = 0.34f;
        private const float BaseCompleteVolume = 0.72f;
        private const float FallbackSfxVolume = 0.85f;
        private const float MinZapIntervalSeconds = 0.14f;

        private static bool _clipsLoaded;
        private static AudioClip _clipWorkLoop;
        private static AudioClip _clipUpgradeStart;
        private static AudioClip _clipArcZap01;
        private static AudioClip _clipArcZap02;
        private static AudioClip _clipUpgradeComplete;

        private static readonly HashSet<ConstructionUpgradeSfxPlayer> ActiveLoopOwners =
            new HashSet<ConstructionUpgradeSfxPlayer>();

        private static readonly List<ConstructionUpgradeSfxPlayer> PruneScratch =
            new List<ConstructionUpgradeSfxPlayer>(8);

        private static float _globalLastZapTime = -10f;

        private Transform _hostTransform;
        private AudioSource _loopSource;
        private AudioSource _oneShotSource;
        private bool _loopDesired;
        private bool _loopPaused;
        private bool _disposed;
        private float _lastZapTime = -10f;
        private int _zapToggle;

        public static int ActiveLoopCount
        {
            get
            {
                PruneDeadLoopOwners();
                return ActiveLoopOwners.Count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _clipsLoaded = false;
            _clipWorkLoop = null;
            _clipUpgradeStart = null;
            _clipArcZap01 = null;
            _clipArcZap02 = null;
            _clipUpgradeComplete = null;
            ActiveLoopOwners.Clear();
            PruneScratch.Clear();
            _globalLastZapTime = -10f;
        }

        public ConstructionUpgradeSfxPlayer(Transform hostTransform)
        {
            _hostTransform = hostTransform;
        }

        public void SetHost(Transform hostTransform)
        {
            _hostTransform = hostTransform;
        }

        public void PlayStart()
        {
            if (_disposed) return;
            EnsureClipsLoaded();
            if (_clipUpgradeStart == null) return;

            var src = EnsureOneShotSource();
            if (src == null) return;

            float vol = BaseStartVolume * ReadGlobalSfxVolume();
            if (vol <= 0.001f) return;

            src.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
            src.PlayOneShot(_clipUpgradeStart, Mathf.Clamp01(vol));
        }

        public void SetLoopActive(bool active, bool paused)
        {
            if (_disposed) return;
            _loopDesired = active;
            _loopPaused = paused;

            if (!active)
            {
                ReleaseLoopSlot();
                if (_loopSource != null && _loopSource.isPlaying)
                    _loopSource.Stop();
                return;
            }

            EnsureClipsLoaded();
            if (_clipWorkLoop == null) return;

            if (paused)
            {
                if (_loopSource != null && _loopSource.isPlaying)
                    _loopSource.Pause();
                return;
            }

            if (!TryAcquireLoopSlot())
            {
                if (_loopSource != null && _loopSource.isPlaying)
                    _loopSource.Stop();
                return;
            }

            var src = EnsureLoopSource();
            if (src == null)
            {
                ReleaseLoopSlot();
                return;
            }

            if (src.clip != _clipWorkLoop)
                src.clip = _clipWorkLoop;

            src.loop = true;
            src.volume = ComputeLoopVolume();

            if (!src.isPlaying)
            {
                if (src.time > 0.01f && src.time < _clipWorkLoop.length - 0.01f)
                    src.UnPause();
                if (!src.isPlaying)
                {
                    src.time = UnityEngine.Random.Range(0f, Mathf.Max(0f, _clipWorkLoop.length - 0.05f));
                    src.Play();
                }
            }
        }

        public void RefreshVolume(bool paused)
        {
            if (_disposed) return;
            _loopPaused = paused;

            if (!_loopDesired)
            {
                ReleaseLoopSlot();
                if (_loopSource != null && _loopSource.isPlaying)
                    _loopSource.Stop();
                return;
            }

            if (paused)
            {
                if (_loopSource != null && _loopSource.isPlaying)
                    _loopSource.Pause();
                return;
            }

            if (!ActiveLoopOwners.Contains(this))
            {
                SetLoopActive(true, false);
                return;
            }

            if (_loopSource != null)
            {
                _loopSource.volume = ComputeLoopVolume();
                if (!_loopSource.isPlaying && _clipWorkLoop != null)
                {
                    _loopSource.UnPause();
                    if (!_loopSource.isPlaying)
                        _loopSource.Play();
                }
            }
        }

        public void PlayArcZap(float intensity = 1f)
        {
            if (_disposed || _loopPaused) return;
            EnsureClipsLoaded();

            float now = Time.unscaledTime;
            if (now - _lastZapTime < MinZapIntervalSeconds) return;
            if (now - _globalLastZapTime < 0.075f) return;

            AudioClip clip = SelectZapClip();
            if (clip == null) return;

            var src = EnsureOneShotSource();
            if (src == null) return;

            float vol = BaseZapVolume * Mathf.Clamp(intensity, 0.35f, 1.35f) * ReadGlobalSfxVolume();
            if (vol <= 0.001f) return;

            _lastZapTime = now;
            _globalLastZapTime = now;
            src.pitch = UnityEngine.Random.Range(0.92f, 1.12f);
            src.PlayOneShot(clip, Mathf.Clamp01(vol));
        }

        public void PlayComplete()
        {
            if (_disposed) return;
            ReleaseLoopSlot();
            if (_loopSource != null && _loopSource.isPlaying)
                _loopSource.Stop();

            EnsureClipsLoaded();
            if (_clipUpgradeComplete == null) return;

            var src = EnsureOneShotSource();
            if (src == null) return;

            float vol = BaseCompleteVolume * ReadGlobalSfxVolume();
            if (vol <= 0.001f) return;

            src.pitch = 1.0f;
            src.PlayOneShot(_clipUpgradeComplete, Mathf.Clamp01(vol));
        }

        public void StopAll()
        {
            _loopDesired = false;
            _loopPaused = false;
            ReleaseLoopSlot();

            if (_loopSource != null)
                _loopSource.Stop();
            if (_oneShotSource != null)
                _oneShotSource.Stop();
        }

        public void Dispose()
        {
            if (_disposed) return;
            StopAll();
            _disposed = true;
            _loopSource = null;
            _oneShotSource = null;
            _hostTransform = null;
        }

        private AudioClip SelectZapClip()
        {
            if (_clipArcZap01 != null && _clipArcZap02 != null)
            {
                _zapToggle ^= 1;
                return _zapToggle == 0 ? _clipArcZap01 : _clipArcZap02;
            }
            return _clipArcZap01 != null ? _clipArcZap01 : _clipArcZap02;
        }

        private bool TryAcquireLoopSlot()
        {
            PruneDeadLoopOwners();
            if (ActiveLoopOwners.Contains(this))
                return true;
            if (ActiveLoopOwners.Count >= MaxSimultaneousLoops)
                return false;
            ActiveLoopOwners.Add(this);
            return true;
        }

        private void ReleaseLoopSlot()
        {
            ActiveLoopOwners.Remove(this);
        }

        private static void PruneDeadLoopOwners()
        {
            if (ActiveLoopOwners.Count == 0) return;
            PruneScratch.Clear();
            foreach (var owner in ActiveLoopOwners)
            {
                if (owner == null || owner._disposed || owner._hostTransform == null || !owner._loopDesired)
                    PruneScratch.Add(owner);
            }
            for (int i = 0; i < PruneScratch.Count; i++)
                ActiveLoopOwners.Remove(PruneScratch[i]);
        }

        private float ComputeLoopVolume()
        {
            PruneDeadLoopOwners();
            int count = Mathf.Max(1, ActiveLoopOwners.Count);
            float stackAtten = count <= 1 ? 1.0f : (count == 2 ? 0.78f : 0.64f);
            return Mathf.Clamp01(BaseLoopVolume * stackAtten * ReadGlobalSfxVolume());
        }

        private AudioSource EnsureLoopSource()
        {
            if (_loopSource != null) return _loopSource;
            if (_hostTransform == null) return null;

            _loopSource = CreateConfiguredSource(_hostTransform.gameObject, loop: true);
            return _loopSource;
        }

        private AudioSource EnsureOneShotSource()
        {
            if (_oneShotSource != null) return _oneShotSource;
            if (_hostTransform == null) return null;

            _oneShotSource = CreateConfiguredSource(_hostTransform.gameObject, loop: false);
            return _oneShotSource;
        }

        private static AudioSource CreateConfiguredSource(GameObject host, bool loop)
        {
            var src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            // Balanced spatial blend so builds stay audible at both 19m Terra Nova and 47m RTS cameras.
            src.spatialBlend = 0.45f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 18f;
            src.maxDistance = 110f;
            src.dopplerLevel = 0f;
            src.priority = loop ? 148 : 120;
            return src;
        }

        private static void EnsureClipsLoaded()
        {
            if (_clipsLoaded) return;
            _clipsLoaded = true;
            _clipWorkLoop = Resources.Load<AudioClip>(AudioRoot + "sfx_build_work_loop");
            _clipUpgradeStart = Resources.Load<AudioClip>(AudioRoot + "sfx_build_upgrade_start");
            _clipArcZap01 = Resources.Load<AudioClip>(AudioRoot + "sfx_build_arc_zap_01");
            _clipArcZap02 = Resources.Load<AudioClip>(AudioRoot + "sfx_build_arc_zap_02");
            _clipUpgradeComplete = Resources.Load<AudioClip>(AudioRoot + "sfx_build_upgrade_complete");
        }

        private static float ReadGlobalSfxVolume()
        {
            float sfx = FallbackSfxVolume;
            try
            {
                GameSettingsManager.EnsureLoaded();
                sfx = Mathf.Clamp01(GameSettingsManager.SfxVolume);
            }
            catch
            {
                sfx = FallbackSfxVolume;
            }

            float listenerMaster = 1f;
            try
            {
                listenerMaster = Mathf.Clamp01(AudioListener.volume);
            }
            catch
            {
                listenerMaster = 1f;
            }

            return sfx * listenerMaster;
        }
    }
}
