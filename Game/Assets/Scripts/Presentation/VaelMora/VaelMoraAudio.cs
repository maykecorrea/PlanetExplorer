using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Áudio procedural de Vael-Mora (placeholders até os sons finais entrarem nos slots de áudio).
    /// "Snapshots" Superfície/Submerso implementados em código sobre o AudioListener (não há AudioMixer no projeto):
    /// Superfície = LP 22 kHz sem reverb; Submerso = LP ~750 Hz + reverb "Underwater"; transição 0,45 s.
    /// Templo: AudioReverbZone trocando Passado (catedral: Concerthall) ↔ Presente (ruína: StoneCorridor).
    /// </summary>
    public sealed class VaelMoraAudio : MonoBehaviour
    {
        public const float SurfaceCutoff = 22000f;
        public const float UnderwaterCutoff = 750f;
        public const float SnapshotSeconds = 0.45f;

        private const int VoicePoolSize = 8;
        private AudioSource _sfx, _ambient;
        private AudioSource[] _voicePool;
        private float[] _voiceStartTime;
        private AudioLowPassFilter _lp;
        private AudioReverbFilter _reverb;
        private AudioReverbZone _templeZone;
        private float _target = SurfaceCutoff, _from = SurfaceCutoff, _blendT = 1f;
        private bool _bgmDucking;
        public float CurrentCutoff => _lp != null ? _lp.cutoffFrequency : SurfaceCutoff;
        public bool Underwater { get; private set; }

        public AudioClip VacuumThump, SwimStroke, DeepImpact, Impact, Deny, Chime, AcidHiss, AmbientDrone, SlimeBass;

        public static VaelMoraAudio Create(Transform listenerHost, Vector3 templeCenter)
        {
            var a = listenerHost.gameObject.AddComponent<VaelMoraAudio>();
            a._lp = listenerHost.gameObject.GetComponent<AudioLowPassFilter>(); if (a._lp == null) a._lp = listenerHost.gameObject.AddComponent<AudioLowPassFilter>();
            a._lp.cutoffFrequency = SurfaceCutoff;
            a._reverb = listenerHost.gameObject.GetComponent<AudioReverbFilter>(); if (a._reverb == null) a._reverb = listenerHost.gameObject.AddComponent<AudioReverbFilter>();
            a._reverb.reverbPreset = AudioReverbPreset.Underwater; a._reverb.enabled = false;
            a._sfx = listenerHost.gameObject.AddComponent<AudioSource>(); a._sfx.playOnAwake = false; a._sfx.spatialBlend = 0f; a._sfx.pitch = 1f;
            a._voicePool = new AudioSource[VoicePoolSize];
            a._voiceStartTime = new float[VoicePoolSize];
            for (int i = 0; i < VoicePoolSize; i++)
            {
                var vGo = new GameObject("Voice_VaelMora_" + i.ToString("00"));
                vGo.transform.SetParent(listenerHost, false);
                var vs = vGo.AddComponent<AudioSource>();
                vs.playOnAwake = false;
                vs.loop = false;
                vs.spatialBlend = 0f;
                vs.pitch = 1f;
                a._voicePool[i] = vs;
            }
            a._ambient = listenerHost.gameObject.AddComponent<AudioSource>(); PlanetDiscover.Presentation.GameSettingsManager.RegisterAmbientSource(a._ambient); a._ambient.loop = true; a._ambient.volume = 0.18f; a._ambient.spatialBlend = 0f;
            var zoneGo = new GameObject("Temple_ReverbZone");
            zoneGo.transform.position = templeCenter;
            if (listenerHost.gameObject.scene.IsValid() &&
                listenerHost.gameObject.scene.isLoaded &&
                listenerHost.gameObject.scene.name != "DontDestroyOnLoad" &&
                zoneGo.scene != listenerHost.gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(zoneGo, listenerHost.gameObject.scene);
            a._templeZone = zoneGo.AddComponent<AudioReverbZone>(); a._templeZone.minDistance = 30f; a._templeZone.maxDistance = 40f;
            a._templeZone.reverbPreset = AudioReverbPreset.StoneCorridor;
            a.BuildClips();
            a._ambient.clip = a.AmbientDrone; if (Application.isPlaying) a._ambient.Play();
            return a;
        }

        private float _bossLpCutoff = SurfaceCutoff;
        private bool _bossLpActive;

        public void SetBossLowPassOverride(bool active, float cutoffFrequency = SurfaceCutoff)
        {
            _bossLpActive = active;
            _bossLpCutoff = Mathf.Clamp(cutoffFrequency, 100f, SurfaceCutoff);
        }

        public void ClearBossLowPassOverride()
        {
            _bossLpActive = false;
            _bossLpCutoff = SurfaceCutoff;
        }

        private void OnEnable() { PlanetDiscover.Presentation.GameSettingsManager.OnSettingsChanged += RefreshAmbientVolume; RefreshAmbientVolume(); }
        private void OnDisable()
        {
            PlanetDiscover.Presentation.GameSettingsManager.OnSettingsChanged -= RefreshAmbientVolume;
            if (_ambient != null) PlanetDiscover.Presentation.GameSettingsManager.UnregisterAmbientSource(_ambient);
        }
        private void OnDestroy()
        {
            if (_lp != null)
            {
                _lp.cutoffFrequency = SurfaceCutoff;
                _lp.enabled = false;
            }
            if (_reverb != null)
                _reverb.enabled = false;
            if (_templeZone != null)
            {
                if (Application.isPlaying) Destroy(_templeZone.gameObject);
                else DestroyImmediate(_templeZone.gameObject);
                _templeZone = null;
            }
            if (_voicePool != null)
            {
                for (int i = 0; i < _voicePool.Length; i++)
                {
                    if (_voicePool[i] != null)
                    {
                        if (Application.isPlaying) Destroy(_voicePool[i].gameObject);
                        else DestroyImmediate(_voicePool[i].gameObject);
                    }
                }
                _voicePool = null;
            }
        }

        public void SetTempleLayerPast(bool past) { if (_templeZone != null) _templeZone.reverbPreset = past ? AudioReverbPreset.Concerthall : AudioReverbPreset.StoneCorridor; }
        public AudioReverbPreset TemplePreset => _templeZone != null ? _templeZone.reverbPreset : AudioReverbPreset.Off;

        public void SetUnderwater(bool on)
        {
            if (Underwater == on) return;
            Underwater = on;
            _from = _lp.cutoffFrequency; _target = on ? UnderwaterCutoff : SurfaceCutoff; _blendT = 0f;
            _reverb.enabled = on;
            PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.Instance?.ApplyEnvironment(
                on ? PlanetDiscover.Core.Audio.MysticAcousticEnvironment.VaelMoraSubmerged
                   : PlanetDiscover.Core.Audio.MysticAcousticEnvironment.VaelMoraSurface);
            RefreshAmbientVolume();
        }

        /// <summary>Atenua o drone ambiente procedural quando a BGM oficial do GameAudioManager está tocando.</summary>
        public void SetBgmDucking(bool realBgmPlaying)
        {
            _bgmDucking = realBgmPlaying;
            RefreshAmbientVolume();
        }

        private void RefreshAmbientVolume()
        {
            if (_ambient == null) return;
            float ambVol = PlanetDiscover.Presentation.GameSettingsManager.AmbientVolume;
            if (_bgmDucking)
                _ambient.volume = (Underwater ? 0.11f : 0.045f) * ambVol;
            else
                _ambient.volume = (Underwater ? 0.22f : 0.18f) * ambVol;
        }

        public void Play(AudioClip c, float vol = 1f, float pitch = 1f)
        {
            if (c == null) return;
            float scaledVol = Mathf.Clamp01(vol * PlanetDiscover.Presentation.GameSettingsManager.SfxVolume);
            if (scaledVol <= 0.001f) return;

            if (Application.isPlaying && _voicePool != null && _voicePool.Length > 0)
            {
                int chosen = 0;
                float oldestTime = float.MaxValue;
                for (int i = 0; i < _voicePool.Length; i++)
                {
                    var vs = _voicePool[i];
                    if (vs == null) continue;
                    if (!vs.isPlaying) { chosen = i; break; }
                    if (_voiceStartTime[i] < oldestTime)
                    {
                        oldestTime = _voiceStartTime[i];
                        chosen = i;
                    }
                }
                var voice = _voicePool[chosen];
                if (voice != null)
                {
                    voice.Stop();
                    voice.clip = c;
                    voice.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
                    voice.volume = scaledVol;
                    voice.Play();
                    _voiceStartTime[chosen] = Time.unscaledTime;
                    return;
                }
            }

            if (_sfx == null) return;
            _sfx.pitch = 1f;
            _sfx.PlayOneShot(c, scaledVol);
        }

        private void Update()
        {
            if (_lp == null) return;
            float desiredTarget = _bossLpActive ? Mathf.Min(_target, _bossLpCutoff) : _target;
            float dt = Mathf.Max(0f, Time.unscaledDeltaTime);
            if (_blendT < 1f)
            {
                _blendT = Mathf.Min(1f, _blendT + dt / SnapshotSeconds);
                // interpolação em escala log (soa linear ao ouvido)
                _lp.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(100f, _from)), Mathf.Log(Mathf.Max(100f, desiredTarget)), _blendT));
            }
            else if (Mathf.Abs(_lp.cutoffFrequency - desiredTarget) > 10f)
            {
                float k = 1f - Mathf.Exp(-10f * dt);
                _lp.cutoffFrequency = Mathf.Lerp(_lp.cutoffFrequency, desiredTarget, k);
            }
            _lp.enabled = _lp.cutoffFrequency < 21000f || _bossLpActive || Underwater;
        }

        /// <summary>Carrega áudio drop-in de Resources/Audio/VaelMora/&lt;slot&gt; ou Audio/Voices/&lt;slot&gt;; senão gera síntese.</summary>
        public static AudioClip LoadDropInOrSynth(string slotId, System.Func<AudioClip> synth)
        {
            if (!string.IsNullOrEmpty(slotId))
            {
                var dropIn = Resources.Load<AudioClip>("Audio/VaelMora/" + slotId)
                    ?? Resources.Load<AudioClip>("Audio/Voices/" + slotId);
                if (dropIn != null) return dropIn;
            }
            return synth != null ? synth() : null;
        }

        // ------------------------------------------------------------ drop-in + síntese fallback
        private void BuildClips()
        {
            // "Vácuo": sucção (ruído com volume subindo) + baque grave (seno 90→35 Hz)
            VacuumThump = LoadDropInOrSynth("sfx_estalo_vacuo", () => Synth("vm_vacuum_thump", 0.5f, (t, d) =>
            {
                float suck = t < 0.22f ? (t / 0.22f) * (t / 0.22f) * Noise() * 0.35f : 0f;
                float th = t >= 0.2f ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(90f, 35f, (t - 0.2f) / 0.3f) * t) * Mathf.Exp(-(t - 0.2f) * 12f) : 0f;
                return suck + th * 0.9f;
            }));
            SwimStroke = LoadDropInOrSynth("sfx_bracada", () => Synth("vm_swim_stroke", 0.38f, (t, d) => LowNoise(0.08f) * Mathf.Sin(Mathf.PI * t / d) * 0.5f));
            DeepImpact = LoadDropInOrSynth("sfx_impact_deep", () => Synth("vm_impact_deep", 0.35f, (t, d) => (Mathf.Sin(2f * Mathf.PI * 55f * t) + LowNoise(0.2f) * 0.4f) * Mathf.Exp(-t * 10f)));
            Impact = LoadDropInOrSynth("sfx_impact", () => Synth("vm_impact", 0.22f, (t, d) => (Mathf.Sin(2f * Mathf.PI * 140f * t) * 0.6f + Noise() * 0.4f) * Mathf.Exp(-t * 18f)));
            Deny = LoadDropInOrSynth("sfx_ring_deny", () => Synth("vm_ring_deny", 0.3f, (t, d) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 180f * t)) * 0.25f * (t < 0.12f || t > 0.18f ? 1f : 0f) * Mathf.Exp(-t * 4f)));
            Chime = LoadDropInOrSynth("sfx_chime", () => Synth("vm_chime", 1.2f, (t, d) => (Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1320f * t)) * Mathf.Exp(-t * 3f) * 0.4f));
            AcidHiss = LoadDropInOrSynth("sfx_acid_hiss", () => Synth("vm_acid_hiss", 0.9f, (t, d) => Noise() * 0.3f * Mathf.Exp(-t * 2.5f)));
            AmbientDrone = LoadDropInOrSynth("amb_subaquatico", () => Synth("vm_ambient_drone", 6f, (t, d) => (Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.3f) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / d))));
            SlimeBass = LoadDropInOrSynth("vo_slime_graves", () => Synth("vm_slime_bass", 1.1f, (t, d) => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(62f, 36f, t / d) * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * 94f * t) * 0.2f) * Mathf.Sin(Mathf.PI * t / d)));
        }

        private static System.Random _rng = new System.Random(11);
        private static float _lowState;
        private static float Noise() => (float)(_rng.NextDouble() * 2.0 - 1.0);
        private static float LowNoise(float k) { _lowState += (Noise() - _lowState) * k; return _lowState * 3f; }

        private static AudioClip Synth(string name, float seconds, System.Func<float, float, float> f)
        {
            const int rate = 22050;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)rate, seconds), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
