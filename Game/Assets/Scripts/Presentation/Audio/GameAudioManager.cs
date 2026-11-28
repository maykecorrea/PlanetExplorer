using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.Audio
{
    public enum GameBgmTrack
    {
        None = 0,
        MainMenu = 1,
        TerraNovaBase = 2,
        DarkCavernAbyss = 3,
        TacticalCombat = 4,
        BossBattle = 5,
        CosmicStarMap = 6
    }

    public enum GameSfxKind
    {
        UiClick = 0,
        UiOpenModal = 1,
        UiCloseModal = 2,
        UiSovereignsCoin = 3,
        BlacksmithForgeHit = 4,
        SwordSlash = 5,
        MagicCast = 6,
        CriticalHit = 7,
        Headshot = 8,
        SkillchainBurst = 9,
        PotionDrink = 10,
        LevelUp = 11,
        CheckpointSave = 12,
        TargetLock = 13,
        TimeLoopRewind = 14
    }

    /// <summary>
    /// Gerenciador Oficial de Áudio AAA do Planet Discover (BGM + SFX):
    /// - Plug-and-play: carrega automaticamente arquivos em `Resources/Audio/BGM/bgm_<track>` e `Resources/Audio/SFX/sfx_<kind>`.
    /// - Fallback procedural harmônico estéreo de zero-dependência: garante som e trilha vivos desde o 1º segundo mesmo antes
    ///   de receber as faixas masterizadas externas!
    /// - Crossfade suave entre músicas por zona (Menu, Base, Caverna/Escuridão Eterna, Combate, Chefe, Mapa Cósmico).
    /// - Sincronizado em tempo real com `GameSettingsManager.MusicVolume` e `GameSettingsManager.SfxVolume`.
    /// </summary>
    public sealed class GameAudioManager : MonoBehaviour
    {
        public static GameAudioManager Instance { get; private set; }

        private const int SampleRate = 22050;
        private const float CrossfadeSeconds = 1.25f;

        private AudioSource _bgmSourceA;
        private AudioSource _bgmSourceB;
        private AudioSource _sfxSource;
        private bool _usingSourceA = true;

        private float _crossfadeProgress = 1f;
        private readonly Dictionary<GameBgmTrack, AudioClip> _bgmCache = new Dictionary<GameBgmTrack, AudioClip>();
        private readonly Dictionary<GameSfxKind, AudioClip> _sfxCache = new Dictionary<GameSfxKind, AudioClip>();

        public GameBgmTrack CurrentBgm { get; private set; } = GameBgmTrack.None;
        public bool IsInitialized { get; private set; }

        public void EnsureInitialized()
        {
            if (IsInitialized) return;
            Instance = this;

            _bgmSourceA = CreateSource("BGM_ChannelA", loop: true);
            _bgmSourceB = CreateSource("BGM_ChannelB", loop: true);
            _sfxSource = CreateSource("SFX_OneShotChannel", loop: false);

            GameSettingsManager.EnsureLoaded();
            GameSettingsManager.OnSettingsChanged -= SyncVolumes;
            GameSettingsManager.OnSettingsChanged += SyncVolumes;
            SyncVolumes();

            IsInitialized = true;
        }

        private void OnDestroy()
        {
            GameSettingsManager.OnSettingsChanged -= SyncVolumes;
            if (Instance == this) Instance = null;
        }

        private AudioSource CreateSource(string childName, bool loop)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            return src;
        }

        public void SyncVolumes()
        {
            float mVol = GameSettingsManager.MusicVolume;
            float sVol = GameSettingsManager.SfxVolume;
            if (_sfxSource != null) _sfxSource.volume = sVol;

            if (_bgmSourceA != null && _bgmSourceB != null)
            {
                AudioSource active = _usingSourceA ? _bgmSourceA : _bgmSourceB;
                AudioSource fading = _usingSourceA ? _bgmSourceB : _bgmSourceA;
                active.volume = mVol * _crossfadeProgress;
                fading.volume = mVol * (1f - _crossfadeProgress);
            }
        }

        public void PlayBgm(GameBgmTrack track, bool immediate = false)
        {
            EnsureInitialized();
            if (track == GameBgmTrack.None)
            {
                CurrentBgm = GameBgmTrack.None;
                if (_bgmSourceA != null) _bgmSourceA.Stop();
                if (_bgmSourceB != null) _bgmSourceB.Stop();
                return;
            }
            if (CurrentBgm == track && (_bgmSourceA.isPlaying || _bgmSourceB.isPlaying))
                return;

            CurrentBgm = track;
            AudioClip clip = GetOrCreateBgmClip(track);
            if (clip == null) return;

            _usingSourceA = !_usingSourceA;
            AudioSource next = _usingSourceA ? _bgmSourceA : _bgmSourceB;
            AudioSource prev = _usingSourceA ? _bgmSourceB : _bgmSourceA;

            next.clip = clip;
            next.loop = true;
            if (Application.isPlaying) next.Play();

            if (immediate || !Application.isPlaying)
            {
                _crossfadeProgress = 1f;
                next.volume = GameSettingsManager.MusicVolume;
                prev.volume = 0f;
                prev.Stop();
            }
            else
            {
                _crossfadeProgress = 0f;
                next.volume = 0f;
            }
        }

        public void PlaySfx(GameSfxKind kind, float volumeScale = 1f)
        {
            EnsureInitialized();
            AudioClip clip = GetOrCreateSfxClip(kind);
            if (clip == null || _sfxSource == null) return;
            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * volumeScale);
            if (Application.isPlaying && vol > 0.001f)
                _sfxSource.PlayOneShot(clip, vol);
        }

        public static void PlaySfxGlobal(GameSfxKind kind, float volumeScale = 1f)
        {
            if (Instance != null) Instance.PlaySfx(kind, volumeScale);
        }

        private void Update()
        {
            if (!IsInitialized || _crossfadeProgress >= 1f) return;
            _crossfadeProgress = Mathf.Clamp01(_crossfadeProgress + Time.unscaledDeltaTime / CrossfadeSeconds);
            SyncVolumes();
            if (_crossfadeProgress >= 1f)
            {
                AudioSource prev = _usingSourceA ? _bgmSourceB : _bgmSourceA;
                if (prev != null && prev.isPlaying) prev.Stop();
            }
        }

        public AudioClip GetOrCreateBgmClip(GameBgmTrack track)
        {
            if (_bgmCache.TryGetValue(track, out var cached) && cached != null)
                return cached;

            // 1. Tenta carregar faixa externa plug-and-play em Resources/Audio/BGM/
            string resPath = $"Audio/BGM/bgm_{track.ToString().ToLowerInvariant()}";
            var loaded = Resources.Load<AudioClip>(resPath);
            if (loaded != null)
            {
                _bgmCache[track] = loaded;
                return loaded;
            }

            // 2. Fallback procedural musical limpo (loop perfeito de 6 segundos)
            var synth = SynthesizeProceduralBgm(track);
            _bgmCache[track] = synth;
            return synth;
        }

        public AudioClip GetOrCreateSfxClip(GameSfxKind kind)
        {
            if (_sfxCache.TryGetValue(kind, out var cached) && cached != null)
                return cached;

            // 1. Tenta carregar SFX externo plug-and-play em Resources/Audio/SFX/
            string resPath = $"Audio/SFX/sfx_{kind.ToString().ToLowerInvariant()}";
            var loaded = Resources.Load<AudioClip>(resPath);
            if (loaded != null)
            {
                _sfxCache[kind] = loaded;
                return loaded;
            }

            // 2. Fallback procedural nítido
            var synth = SynthesizeProceduralSfx(kind);
            _sfxCache[kind] = synth;
            return synth;
        }

        private static AudioClip SynthesizeProceduralBgm(GameBgmTrack track)
        {
            float duration = 6.0f;
            int totalSamples = (int)(SampleRate * duration);
            float[] data = new float[totalSamples];

            float rootHz;
            float[] chordRatios;
            float pulseHz;
            float amp;
            bool darkMode = false;

            switch (track)
            {
                case GameBgmTrack.DarkCavernAbyss:
                    rootHz = 73.42f; // D2 sombrio abissal
                    chordRatios = new[] { 1f, 1.189f, 1.498f, 1.888f }; // Dm + b6 tenso
                    pulseHz = 0.5f;
                    amp = 0.22f;
                    darkMode = true;
                    break;
                case GameBgmTrack.BossBattle:
                    rootHz = 110.0f; // A2 épico
                    chordRatios = new[] { 1f, 1.189f, 1.498f, 2.0f };
                    pulseHz = 3.0f;
                    amp = 0.26f;
                    break;
                case GameBgmTrack.TacticalCombat:
                    rootHz = 130.81f; // C3 tático
                    chordRatios = new[] { 1f, 1.189f, 1.498f, 1.782f };
                    pulseHz = 2.0f;
                    amp = 0.22f;
                    break;
                case GameBgmTrack.CosmicStarMap:
                    rootHz = 146.83f; // D3 espacial etéreo
                    chordRatios = new[] { 1f, 1.498f, 2.0f, 2.245f };
                    pulseHz = 0.33f;
                    amp = 0.20f;
                    break;
                case GameBgmTrack.MainMenu:
                    rootHz = 110.0f; // A2 nobre
                    chordRatios = new[] { 1f, 1.498f, 1.782f, 2.378f };
                    pulseHz = 0.5f;
                    amp = 0.21f;
                    break;
                default: // TerraNovaBase
                    rootHz = 130.81f; // C3 calmo
                    chordRatios = new[] { 1f, 1.26f, 1.498f, 1.888f };
                    pulseHz = 0.66f;
                    amp = 0.19f;
                    break;
            }

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float swell = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * pulseHz * t);
                float sample = 0f;
                for (int c = 0; c < chordRatios.Length; c++)
                {
                    float freq = rootHz * chordRatios[c];
                    sample += Mathf.Sin(2f * Mathf.PI * freq * t) * (1f / (c + 1.2f));
                }
                if (darkMode)
                {
                    // Sub-drone profundo para cavernas & planetas da escuridão eterna
                    sample += 0.45f * Mathf.Sin(2f * Mathf.PI * (rootHz * 0.5f) * t);
                }
                // Envelope nas pontas para loop 100% sem clique
                float edgeFade = 1f;
                int fadeSamples = SampleRate / 10;
                if (i < fadeSamples) edgeFade = (float)i / fadeSamples;
                else if (i > totalSamples - fadeSamples) edgeFade = (float)(totalSamples - i) / fadeSamples;

                data[i] = Mathf.Clamp(sample * amp * swell * edgeFade, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create($"SynthBGM_{track}", totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeProceduralSfx(GameSfxKind kind)
        {
            float duration;
            switch (kind)
            {
                case GameSfxKind.TimeLoopRewind:
                    duration = 0.85f;
                    break;
                case GameSfxKind.LevelUp:
                case GameSfxKind.CheckpointSave:
                case GameSfxKind.SkillchainBurst:
                    duration = 0.65f;
                    break;
                case GameSfxKind.BlacksmithForgeHit:
                case GameSfxKind.CriticalHit:
                case GameSfxKind.Headshot:
                case GameSfxKind.MagicCast:
                    duration = 0.34f;
                    break;
                default:
                    duration = 0.18f;
                    break;
            }

            int total = Math.Max(256, (int)(SampleRate * duration));
            float[] data = new float[total];
            var rng = new System.Random((int)kind * 7919 + 13);

            for (int i = 0; i < total; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / total;
                float env = Mathf.Pow(1f - u, 1.8f);
                float s = 0f;

                switch (kind)
                {
                    case GameSfxKind.UiClick:
                    case GameSfxKind.TargetLock:
                        s = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(980f, 620f, u) * t) * 0.42f;
                        break;
                    case GameSfxKind.UiOpenModal:
                        s = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(420f, 880f, u) * t) * 0.35f;
                        break;
                    case GameSfxKind.UiCloseModal:
                        s = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(780f, 340f, u) * t) * 0.35f;
                        break;
                    case GameSfxKind.UiSovereignsCoin:
                        s = (Mathf.Sin(2f * Mathf.PI * 1318f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1975f * t)) * 0.36f;
                        break;
                    case GameSfxKind.BlacksmithForgeHit:
                        s = (Mathf.Sin(2f * Mathf.PI * 1580f * t) + 0.7f * Mathf.Sin(2f * Mathf.PI * 2410f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 220f * t)) * 0.48f;
                        break;
                    case GameSfxKind.SwordSlash:
                        float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                        s = (noise * 0.45f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(540f, 120f, u) * t) * 0.45f) * 0.60f;
                        break;
                    case GameSfxKind.MagicCast:
                        s = (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 1180f, u) * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 740f * t)) * 0.42f;
                        break;
                    case GameSfxKind.CriticalHit:
                    case GameSfxKind.Headshot:
                        float punch = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f;
                        s = (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 55f, u) * t) * 0.75f + Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.35f + punch) * 0.68f;
                        break;
                    case GameSfxKind.SkillchainBurst:
                        float chord = Mathf.Sin(2f * Mathf.PI * 440f * t) + Mathf.Sin(2f * Mathf.PI * 659f * t) + Mathf.Sin(2f * Mathf.PI * 880f * t);
                        s = chord * 0.30f;
                        break;
                    case GameSfxKind.PotionDrink:
                        s = Mathf.Sin(2f * Mathf.PI * (520f + 220f * Mathf.Sin(26f * t)) * t) * 0.40f;
                        break;
                    case GameSfxKind.TimeLoopRewind:
                    {
                        // Whoosh descendente (Éter/Rollback): ouro agudo no ataque, ciano grave na queda.
                        float whoosh = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(1480f, 180f, u * u) * t);
                        float cyan = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(740f, 110f, u) * t);
                        float goldChime = u < 0.22f ? Mathf.Sin(2f * Mathf.PI * 523.25f * t) * (1f - u / 0.22f) : 0f;
                        float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * (1f - u) * 0.18f;
                        s = (whoosh * 0.38f + cyan * 0.28f + goldChime * 0.22f + grit) * 0.72f;
                        break;
                    }
                    case GameSfxKind.LevelUp:
                    case GameSfxKind.CheckpointSave:
                        float noteHz = u < 0.33f ? 523.25f : (u < 0.66f ? 659.25f : 1046.50f);
                        s = (Mathf.Sin(2f * Mathf.PI * noteHz * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * (noteHz * 1.5f) * t)) * 0.40f;
                        break;
                }

                data[i] = Mathf.Clamp(s * env, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create($"SynthSFX_{kind}", total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
