using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>
    /// Mixer AAA dos SFX: pool de AudioSources, pitch/volume ±5 % sem repetir a variação, limite de vozes por som,
    /// cooldown anti-spam, 3D com rolloff linear (monstros/mundo/Boss) e 2D (UI/ambiente), volume por categoria
    /// multiplicado pelo slider de Efeitos de Combate (GameSettingsManager.SfxVolume) ou, na categoria Ambiente e loops de fogueira/checkpoint, pelo slider Ambiente (GameSettingsManager.AmbientVolume); loops reajustam no OnSettingsChanged.
    /// Persistente (DontDestroyOnLoad); nasce sob demanda via Ensure().
    /// </summary>
    public sealed class SfxMixer : MonoBehaviour
    {
        public const int PoolSize = 40;

        private static SfxMixer _instance;
        public static SfxMixer Instance => _instance;

        private static readonly float[] Gains = BuildDefaultGains();

        private static float[] BuildDefaultGains()
        {
            var g = new float[SfxCategoryRules.CategoryCount];
            for (int i = 0; i < g.Length; i++) g[i] = SfxCategoryRules.DefaultGain((SfxCategory)i);
            return g;
        }

        public static float GetCategoryGain(SfxCategory c) => Gains[(int)c];

        public static void SetCategoryGain(SfxCategory c, float gain)
        {
            Gains[(int)c] = Mathf.Clamp01(gain);
            if (_instance != null) _instance.RefreshLoopVolumes();
        }

        /// <summary>Volume final da categoria = slider de Efeitos × ganho da categoria.</summary>
        public static float EffectiveVolume(SfxCategory c) => EffectiveVolume(c, null);

        /// <summary>Ambiente (amb_*, fogueira, hum do checkpoint) usa o slider Ambiente; o resto usa Efeitos de Combate (SFX).</summary>
        public static bool IsAmbientSound(SfxCategory c, string name)
        {
            if (c == SfxCategory.Ambience) return true;
            if (string.IsNullOrEmpty(name)) return false;
            int slash = name.LastIndexOf('/');
            string leaf = slash >= 0 && slash < name.Length - 1 ? name.Substring(slash + 1) : name;
            return leaf.StartsWith("campfire", System.StringComparison.Ordinal)
                || leaf.StartsWith("checkpoint_hum", System.StringComparison.Ordinal);
        }

        public static float EffectiveVolume(SfxCategory c, string name) =>
            Mathf.Clamp01((IsAmbientSound(c, name) ? GameSettingsManager.AmbientVolume : GameSettingsManager.SfxVolume) * Gains[(int)c]);

        public static SfxMixer Ensure()
        {
            if (_instance != null) return _instance;
            if (!Application.isPlaying) return null;
            var go = new GameObject("PD_SfxMixer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SfxMixer>();
            return _instance;
        }

        private sealed class Voice
        {
            public AudioSource Src;
            public string Key;
            public double End;
        }

        private sealed class LoopVoice
        {
            public AudioSource Src;
            public SfxCategory Cat;
            public string Name;
            public float BaseVolume;
        }

        private readonly SfxVariationPicker _variation = new SfxVariationPicker();
        private readonly SfxVoiceLimiter _limiter = new SfxVoiceLimiter();
        private readonly List<Voice> _voices = new List<Voice>(PoolSize);
        private readonly List<LoopVoice> _loops = new List<LoopVoice>();

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(this); return; }
            _instance = this;
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Voice_" + i.ToString("00"));
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.dopplerLevel = 0f;
                src.rolloffMode = AudioRolloffMode.Linear;
                _voices.Add(new Voice { Src = src });
            }
            GameSettingsManager.OnSettingsChanged += RefreshLoopVolumes;
        }

        private void OnDestroy()
        {
            GameSettingsManager.OnSettingsChanged -= RefreshLoopVolumes;
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            for (int i = _loops.Count - 1; i >= 0; i--)
                if (_loops[i].Src == null) _loops.RemoveAt(i); // dono destruído (troca de cena)
        }

        // ================================================================ ONE-SHOTS

        public AudioSource Play(string folder, string name, Vector3 pos, float volume = 1f) =>
            Play(SfxCategoryRules.FromFolder(folder, name), folder, name, pos, volume);

        public AudioSource Play(SfxCategory cat, string folder, string name, Vector3 pos, float volume = 1f)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(name)) return null;
            var clip = SfxLibrary.Pick(folder, name);
            if (clip == null) return null;
            return PlayClip(cat, folder + "/" + name, clip, pos, volume);
        }

        /// <summary>"skills/impact_fire" (formato do SKILL_SFX_MAP.csv).</summary>
        public AudioSource PlayRef(string reference, Vector3 pos, float volume = 1f) =>
            SfxRef.TrySplit(reference, out var f, out var n) ? Play(f, n, pos, volume) : null;

        /// <summary>Toca o primeiro nome que existir (ex.: cone_ice, senão impact_ice).</summary>
        public AudioSource PlayFirst(string folder, string[] names, Vector3 pos, float volume = 1f)
        {
            if (names == null) return null;
            for (int i = 0; i < names.Length; i++)
                if (SfxLibrary.Exists(folder, names[i])) return Play(folder, names[i], pos, volume);
            return null;
        }

        /// <summary>Os GameSfxKind (Resources/Audio/SFX/sfx_&lt;kind&gt;.wav) passando pela mesma mixagem.</summary>
        public AudioSource PlayGameSfx(SfxCategory cat, GameSfxKind kind, Vector3 pos, float volume = 1f, bool force2D = false)
        {
            AudioClip clip = GameAudioManager.Instance != null ? GameAudioManager.Instance.GetOrCreateSfxClip(kind) : null;
            if (clip == null) clip = Resources.Load<AudioClip>("Audio/SFX/sfx_" + kind.ToString().ToLowerInvariant());
            if (clip == null) return null;
            return PlayClip(cat, "kind/" + kind, clip, pos, volume, force2D);
        }

        /// <summary>Toca um AudioClip externo passando por cooldown, limite de vozes e variação ±5 %.</summary>
        public AudioSource PlayExternalClip(SfxCategory cat, string key, AudioClip clip, Vector3 pos, float volume = 1f, bool force2D = false) =>
            PlayClip(cat, key, clip, pos, volume, force2D);

        private AudioSource PlayClip(SfxCategory cat, string key, AudioClip clip, Vector3 pos, float volume, bool force2D = false)
        {
            if (!Application.isPlaying || clip == null) return null;
            float baseVol = EffectiveVolume(cat, key) * Mathf.Max(0f, volume);
            if (baseVol <= 0.001f) return null;

            double now = Time.unscaledTimeAsDouble;
            float pitch = _variation.NextPitch(key);
            double dur = clip.length / Mathf.Max(0.5f, pitch);
            if (!_limiter.TryAcquire(key, now, dur, SfxCategoryRules.MaxVoicesPerSound(cat), SfxCategoryRules.CooldownSeconds(cat)))
                return null;

            var v = TakeVoice(now);
            var src = v.Src;
            src.Stop();
            src.clip = clip;
            src.loop = false;
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(baseVol * _variation.NextVolume(key));
            ConfigureSpatial(src, cat);
            if (force2D)
            {
                src.spatialBlend = 0f;
                src.transform.position = transform.position;
            }
            else
            {
                src.transform.position = SfxCategoryRules.Is3D(cat) ? pos : transform.position;
            }
            src.Play();
            v.Key = key;
            v.End = now + dur;
            return src;
        }

        /// <summary>Voz livre; sem livre, rouba a que termina primeiro (e devolve a vaga dela no limitador).</summary>
        private Voice TakeVoice(double now)
        {
            Voice oldest = null;
            for (int i = 0; i < _voices.Count; i++)
            {
                var v = _voices[i];
                if (v.Src == null) continue;
                if (!v.Src.isPlaying) { v.Key = null; return v; }
                if (oldest == null || v.End < oldest.End) oldest = v;
            }
            if (oldest == null)
            {
                // pool destruído por fora: recria uma voz
                var go = new GameObject("Voice_extra");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                oldest = new Voice { Src = src };
                _voices.Add(oldest);
                return oldest;
            }
            if (oldest.Key != null) _limiter.Release(oldest.Key, now);
            oldest.Key = null;
            return oldest;
        }

        private static void ConfigureSpatial(AudioSource src, SfxCategory cat)
        {
            src.spatialBlend = SfxCategoryRules.SpatialBlend(cat);
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = SfxCategoryRules.MinDistance(cat);
            src.maxDistance = SfxCategoryRules.MaxDistance(cat);
            src.dopplerLevel = 0f;
            src.priority = cat == SfxCategory.Ui ? 32 : cat == SfxCategory.Ambience ? 200 : cat == SfxCategory.Boss ? 64 : 128;
        }

        // ================================================================ LOOPS

        /// <summary>
        /// Loop (projétil, feixe, orbe, fogueira, disco, ambiente). Com follow: filho dele (morre junto);
        /// sem follow: parado em pos (2D fica no mixer). Quem chama para com StopLoop.
        /// </summary>
        public AudioSource StartLoop(string folder, string name, Transform follow, Vector3 pos, float volume = 1f)
        {
            if (!Application.isPlaying) return null;
            var clip = SfxLibrary.Pick(folder, name);
            if (clip == null) return null;
            var cat = SfxCategoryRules.FromFolder(folder, name);
            var go = new GameObject("SFXLoop_" + name);
            if (follow != null) go.transform.SetParent(follow, false);
            else if (!SfxCategoryRules.Is3D(cat)) go.transform.SetParent(transform, false);
            else go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.clip = clip;
            src.loop = true;
            src.pitch = 1f;
            ConfigureSpatial(src, cat);
            if (cat != SfxCategory.Ambience) src.maxDistance = Mathf.Min(src.maxDistance, 35f);
            src.volume = EffectiveVolume(cat, name) * Mathf.Max(0f, volume);
            src.time = Random.Range(0f, clip.length * 0.9f); // loops iguais lado a lado não ficam em fase
            src.Play();
            _loops.Add(new LoopVoice { Src = src, Cat = cat, Name = name, BaseVolume = Mathf.Max(0f, volume) });
            return src;
        }

        public void StopLoop(AudioSource src)
        {
            if (src == null) return;
            for (int i = _loops.Count - 1; i >= 0; i--)
                if (_loops[i].Src == src) _loops.RemoveAt(i);
            Destroy(src.gameObject);
        }

        public int ActiveLoopCount => _loops.Count;

        private void RefreshLoopVolumes()
        {
            for (int i = _loops.Count - 1; i >= 0; i--)
            {
                var l = _loops[i];
                if (l.Src == null) { _loops.RemoveAt(i); continue; }
                l.Src.volume = EffectiveVolume(l.Cat, l.Name) * l.BaseVolume;
            }
        }
    }
}
