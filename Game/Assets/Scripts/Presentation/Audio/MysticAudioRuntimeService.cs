using System.Collections.Generic;
using PlanetDiscover.Core.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>
    /// Serviço runtime global (DontDestroyOnLoad) da Biblioteca Mística &amp; Suave do Planet Discover:
    /// - Crossfada automaticamente o ambiente estéreo sem costura (18 perfis) ao entrar em qualquer uma das 26 cenas.
    /// - Aplica acústica sutil de suavidade (low-pass) e reverb de cena (quando não há override submerso de Vael-Mora).
    /// - Reproduz sons únicos para TODAS as 100 espécies de monstros (60 pm_*, 11 sm_*, 5 mb_*/Hidra, 14 kd_*/monster_*,
    ///   5 Vael-Mora e 5 Guardiões Secretos) + 37 SFX místicos gerais com pool, variação ±4% e anti-spam.
    /// - Respeita GameSettingsManager.AmbientVolume / SfxVolume e limpa loops em troca de cena / OnDestroy.
    /// </summary>
    public sealed class MysticAudioRuntimeService : MonoBehaviour
    {
        public static MysticAudioRuntimeService Instance { get; private set; }

        private const int PoolSize = 24;
        private const float AmbientCrossfadeSeconds = 1.6f;

        private sealed class MonsterCooldownEntry
        {
            public float LastPlayedUnscaled;
        }

        private sealed class TrackedLoop
        {
            public AudioSource Source;
            public float VolumeScale;
        }

        private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>(128);
        private readonly Dictionary<string, MonsterCooldownEntry> _cooldowns = new Dictionary<string, MonsterCooldownEntry>(64);
        private readonly List<AudioSource> _oneShotPool = new List<AudioSource>(PoolSize);
        private readonly List<float> _oneShotStartTimes = new List<float>(PoolSize);
        private readonly List<TrackedLoop> _activeLoops = new List<TrackedLoop>(16);

        private AudioSource _ambA;
        private AudioSource _ambB;
        private bool _usingAmbA = true;
        private float _ambFadeT = 1f;
        private MysticAcousticEnvironment _currentEnv = MysticAcousticEnvironment.SpaceDeep;
        private bool _envInitialized;
        private bool _sceneHooked;
        private float _bgmDuckFactor = 1f;
        private float _targetAmbientGain = 0.34f;
        private float _prevAmbientGain = 0f;
        private float _lastAppliedAmbientVolume = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            Ensure();
        }

        public static MysticAudioRuntimeService Ensure()
        {
            if (Instance != null) return Instance;
            if (!Application.isPlaying) return null;
            var existing = FindFirstObjectByType<MysticAudioRuntimeService>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var go = new GameObject("PD_MysticAudioService");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<MysticAudioRuntimeService>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;

            _ambA = CreateChildSource("MysticAmb_A", loop: true, spatial: 0f, priority: 210);
            _ambB = CreateChildSource("MysticAmb_B", loop: true, spatial: 0f, priority: 210);

            for (int i = 0; i < PoolSize; i++)
            {
                _oneShotPool.Add(CreateChildSource("MysticVoice_" + i.ToString("00"), loop: false, spatial: 1f, priority: 118));
                _oneShotStartTimes.Add(-1f);
            }

            GameSettingsManager.EnsureLoaded();
            GameSettingsManager.OnSettingsChanged += OnSettingsChanged;

            if (!_sceneHooked)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                _sceneHooked = true;
            }

            ApplySceneEnvironment(SceneManager.GetActiveScene().name, immediate: true);
        }

        private void OnDestroy()
        {
            GameSettingsManager.OnSettingsChanged -= OnSettingsChanged;
            if (_sceneHooked)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                _sceneHooked = false;
            }
            StopAllTrackedLoops();
            if (Instance == this) Instance = null;
        }

        private AudioSource CreateChildSource(string childName, bool loop, float spatial, int priority)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = spatial;
            src.dopplerLevel = 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 5f;
            src.maxDistance = 65f;
            src.priority = priority;
            src.volume = 0f;
            return src;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                StopAllTrackedLoops();
            ApplySceneEnvironment(scene.name, immediate: false);
        }

        private void Update()
        {
            // Atenua suavemente o ambiente estéreo quando a BGM/Rádio estiver tocando (mix limpa e suave!).
            bool bgmActive = GameAudioManager.Instance != null
                && GameAudioManager.Instance.HasActiveAudioOrVideoBgm;
            float desiredDuck = bgmActive ? 0.42f : 1.0f;
            _bgmDuckFactor = Mathf.MoveTowards(_bgmDuckFactor, desiredDuck, Time.unscaledDeltaTime * 1.1f);

            if (_ambFadeT < 1f)
                _ambFadeT = Mathf.Min(1f, _ambFadeT + Time.unscaledDeltaTime / AmbientCrossfadeSeconds);

            RefreshAmbientVolumes();

            for (int i = _activeLoops.Count - 1; i >= 0; i--)
                if (_activeLoops[i] == null || _activeLoops[i].Source == null) _activeLoops.RemoveAt(i);
        }

        private void OnSettingsChanged()
        {
            _lastAppliedAmbientVolume = -1f;
            RefreshAmbientVolumes();
        }

        private void RefreshAmbientVolumes()
        {
            float rawAmb = GameSettingsManager.AmbientVolume;
            float ambSetting = rawAmb * _bgmDuckFactor;
            var active = _usingAmbA ? _ambA : _ambB;
            var fading = _usingAmbA ? _ambB : _ambA;
            if (active != null) active.volume = Mathf.Clamp01(ambSetting * _targetAmbientGain * _ambFadeT);
            if (fading != null)
            {
                float fadeVol = Mathf.Clamp01(ambSetting * _prevAmbientGain * (1f - _ambFadeT));
                fading.volume = fadeVol;
                if (_ambFadeT >= 1f && fading.isPlaying) fading.Stop();
            }

            if (!Mathf.Approximately(rawAmb, _lastAppliedAmbientVolume))
            {
                _lastAppliedAmbientVolume = rawAmb;
                for (int i = _activeLoops.Count - 1; i >= 0; i--)
                {
                    var entry = _activeLoops[i];
                    if (entry == null || entry.Source == null)
                    {
                        _activeLoops.RemoveAt(i);
                        continue;
                    }
                    entry.Source.volume = Mathf.Clamp01(rawAmb * entry.VolumeScale);
                }
            }
        }

        /// <summary>Aplica ambiente estéreo contínuo + perfil acústico para o nome da cena atual.</summary>
        public void ApplySceneEnvironment(string sceneName, bool immediate = false)
        {
            var env = MysticAudioCatalog.ResolveEnvironmentForSceneName(sceneName);
            ApplyEnvironment(env, immediate);
        }

        /// <summary>Permite trocar o ambiente manualmente (ex.: Vael-Mora superfície ↔ submerso).</summary>
        public void ApplyEnvironment(MysticAcousticEnvironment env, bool immediate = false)
        {
            if (_envInitialized && env == _currentEnv) return;
            _envInitialized = true;
            _currentEnv = env;

            var profile = MysticAudioCatalog.GetEnvironmentProfile(env);
            var clip = LoadClip(profile.AmbientLoopResourcePath);
            if (clip == null)
            {
                _prevAmbientGain = _targetAmbientGain * _ambFadeT;
                _targetAmbientGain = 0f;
                _usingAmbA = !_usingAmbA;
                var silentNext = _usingAmbA ? _ambA : _ambB;
                if (silentNext != null)
                {
                    if (silentNext.isPlaying) silentNext.Stop();
                    silentNext.clip = null;
                    silentNext.volume = 0f;
                }
                _ambFadeT = immediate ? 1f : 0f;
                RefreshAmbientVolumes();
                return;
            }

            var prev = _usingAmbA ? _ambA : _ambB;
            if (prev != null && prev.clip == clip && prev.isPlaying) return;

            _prevAmbientGain = _targetAmbientGain * _ambFadeT;
            _targetAmbientGain = profile.DefaultAmbientVolume;
            _usingAmbA = !_usingAmbA;
            var next = _usingAmbA ? _ambA : _ambB;
            if (next != null)
            {
                next.clip = clip;
                next.loop = true;
                next.spatialBlend = 0f;
                next.time = 0f;
                next.Play();
            }
            _ambFadeT = immediate ? 1f : 0f;
            RefreshAmbientVolumes();
        }

        public AudioClip LoadClip(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_clipCache.TryGetValue(resourcePath, out var cached)) return cached;
            var clip = Resources.Load<AudioClip>(resourcePath);
            _clipCache[resourcePath] = clip;
            return clip;
        }

        private bool CheckCooldown(string key, float minGapSec)
        {
            float now = Time.unscaledTime;
            if (!_cooldowns.TryGetValue(key, out var entry))
            {
                entry = new MonsterCooldownEntry { LastPlayedUnscaled = -99f };
                _cooldowns[key] = entry;
            }
            if (now - entry.LastPlayedUnscaled < minGapSec) return false;
            entry.LastPlayedUnscaled = now;
            return true;
        }

        private AudioSource TakeFreeSource()
        {
            int oldestIdx = -1;
            float oldestStart = float.PositiveInfinity;
            for (int i = 0; i < _oneShotPool.Count; i++)
            {
                var s = _oneShotPool[i];
                if (s == null) continue;
                if (!s.isPlaying)
                {
                    if (i < _oneShotStartTimes.Count) _oneShotStartTimes[i] = Time.unscaledTime;
                    return s;
                }
                float start = i < _oneShotStartTimes.Count ? _oneShotStartTimes[i] : 0f;
                if (start < oldestStart)
                {
                    oldestStart = start;
                    oldestIdx = i;
                }
            }
            if (oldestIdx >= 0)
            {
                _oneShotStartTimes[oldestIdx] = Time.unscaledTime;
                return _oneShotPool[oldestIdx];
            }
            return null;
        }

        /// <summary>Toca a ação de qualquer uma das 100 espécies com volume, distância 3D/2D e cooldown suaves.</summary>
        public static AudioSource PlayMonster(string speciesId, MysticMonsterAction action, Vector3 worldPos, float volumeScale = 1f, float minCooldownSec = -1f)
        {
            var svc = Ensure();
            if (svc == null || string.IsNullOrEmpty(speciesId)) return null;
            return svc.PlayMonsterInternal(speciesId, action, worldPos, volumeScale, minCooldownSec);
        }

        private AudioSource PlayMonsterInternal(string speciesId, MysticMonsterAction action, Vector3 worldPos, float volumeScale, float minCooldownSec)
        {
            string path = MysticAudioCatalog.ResolveMonsterActionPath(speciesId, action);
            if (string.IsNullOrEmpty(path)) return null;

            float cd = minCooldownSec >= 0f ? minCooldownSec
                : (action == MysticMonsterAction.Hurt ? 0.28f
                : action == MysticMonsterAction.Idle ? 4.5f
                : action == MysticMonsterAction.Attack ? 0.22f
                : action == MysticMonsterAction.Skill ? 0.40f : 0.14f);
            if (!CheckCooldown("m:" + speciesId + ":" + action, cd)) return null;

            var clip = LoadClip(path);
            if (clip == null) return null;

            float sfxVol = Mathf.Clamp01(GameSettingsManager.SfxVolume * volumeScale * (action == MysticMonsterAction.Idle ? 0.65f : 0.88f));
            if (sfxVol <= 0.002f) return null;

            var src = TakeFreeSource();
            if (src == null) return null;

            bool isSpace = speciesId.StartsWith("sm_", System.StringComparison.OrdinalIgnoreCase);
            src.Stop();
            src.clip = clip;
            src.loop = false;
            src.pitch = 1f + Random.Range(-0.04f, 0.04f);
            src.volume = sfxVol;
            src.spatialBlend = isSpace ? 0.45f : 0.90f;
            src.minDistance = isSpace ? 120f : 5f;
            src.maxDistance = isSpace ? 1400f : 55f;
            src.transform.position = worldPos;
            src.Play();
            return src;
        }

        /// <summary>Loop contínuo suave para Bosses / Mini-Bosses / Guardiões Secretos.</summary>
        public static AudioSource StartMonsterIdleLoop(string speciesId, Transform parent, float volumeScale = 0.55f)
        {
            var svc = Ensure();
            if (svc == null || parent == null || string.IsNullOrEmpty(speciesId)) return null;
            string path = MysticAudioCatalog.ResolveMonsterActionPath(speciesId, MysticMonsterAction.IdleLoop);
            if (string.IsNullOrEmpty(path)) return null;
            var clip = svc.LoadClip(path);
            if (clip == null) return null;

            var go = new GameObject("MysticLoop_" + speciesId);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.clip = clip;
            src.loop = true;
            bool isStereo = MysticAudioCatalog.IsStereoMonsterBank(speciesId);
            src.spatialBlend = isStereo ? 0.6f : 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = isStereo ? 120f : 6f;
            src.maxDistance = isStereo ? 1400f : 42f;
            src.dopplerLevel = 0f;
            src.volume = Mathf.Clamp01(GameSettingsManager.AmbientVolume * volumeScale);
            src.time = Random.Range(0f, clip.length * 0.85f);
            src.Play();
            svc._activeLoops.Add(new TrackedLoop { Source = src, VolumeScale = volumeScale });
            return src;
        }

        public static void StopLoop(AudioSource src)
        {
            if (src == null) return;
            if (Instance != null)
            {
                var loops = Instance._activeLoops;
                for (int i = loops.Count - 1; i >= 0; i--)
                {
                    if (loops[i] == null || loops[i].Source == null || loops[i].Source == src)
                        loops.RemoveAt(i);
                }
            }
            Destroy(src.gameObject);
        }

        /// <summary>Toca um dos 37 efeitos místicos gerais (UI, recompensa, cura, espaço, RTS, passos).</summary>
        public static AudioSource PlayGeneral(string generalKey, Vector3 worldPos, float volumeScale = 1f, bool is2D = true, float pitchJitter = 0.03f)
        {
            var svc = Ensure();
            if (svc == null || string.IsNullOrEmpty(generalKey)) return null;
            if (!svc.CheckCooldown("g:" + generalKey, 0.06f)) return null;

            var clip = svc.LoadClip(MysticAudioCatalog.GeneralResourcePath(generalKey));
            if (clip == null) return null;

            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * volumeScale * 0.88f);
            if (vol <= 0.002f) return null;

            var src = svc.TakeFreeSource();
            if (src == null) return null;

            src.Stop();
            src.clip = clip;
            src.loop = false;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.volume = vol;
            src.spatialBlend = is2D ? 0f : 0.85f;
            src.minDistance = 4f;
            src.maxDistance = 45f;
            src.transform.position = is2D ? svc.transform.position : worldPos;
            src.Play();
            return src;
        }

        public static AudioSource PlayBiomeFootstep(Vector3 worldPos, float volumeScale = 0.45f)
        {
            var svc = Ensure();
            if (svc == null) return null;
            var profile = MysticAudioCatalog.GetEnvironmentProfile(svc._currentEnv);
            return PlayGeneral(profile.DefaultFootstepKey, worldPos, volumeScale, is2D: false, pitchJitter: 0.06f);
        }

        private void StopAllTrackedLoops()
        {
            for (int i = 0; i < _activeLoops.Count; i++)
            {
                var entry = _activeLoops[i];
                if (entry != null && entry.Source != null)
                    Destroy(entry.Source.gameObject);
            }
            _activeLoops.Clear();
        }
    }
}
