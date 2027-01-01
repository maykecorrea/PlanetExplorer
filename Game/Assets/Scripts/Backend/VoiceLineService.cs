using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using UnityEngine;
using UnityEngine.Networking;

namespace PlanetDiscover.Backend
{
    [Serializable]
    public class VoiceSpeakRequest
    {
        public string characterId;
        public string text;
        public string voiceId;
    }

    /// <summary>
    /// Cliente de Vozes dos Personagens (ElevenLabs via Backend Node.js + Clipes Offline em Resources).
    /// A chave da ElevenLabs permanece 100% protegida no servidor (Server/.env).
    /// Prioriza falas pré-geradas em Resources/Audio/Voices/ e faz fallback para /api/voice/speak.
    /// </summary>
    public class VoiceLineService : MonoBehaviour
    {
        public const string VoiceVolumePrefKey = "PD_Set_VoiceVol";
        public const float DefaultVoiceVolume = 1.00f;
        public const int RequestTimeoutSeconds = VoicePlaybackRules.DefaultRequestTimeoutSeconds;

        public static VoiceLineService Instance { get; private set; }

        public string ServerBaseUrl = BackendEndpointConfig.DefaultProductionApiUrl;

        private float _sfxVolumeOverride = 0.90f;
        private bool _hasSfxVolumeOverride;
        private float _voiceVolumeOverride = DefaultVoiceVolume;
        private bool _hasVoiceVolumeOverride;
        private int _playbackGeneration;
        private bool _currentClipUsesSfxVolume;
        private float? _currentClipVolumeOverride;

        public bool LastClipUsesSfxVolume => _currentClipUsesSfxVolume;

        public float SfxVolume
        {
            get => _hasSfxVolumeOverride
                ? _sfxVolumeOverride
                : Mathf.Clamp01(PlayerPrefs.GetFloat("PD_Set_SfxVol", 0.90f));
            set => SetSfxVolume(value);
        }

        public float VoiceVolume
        {
            get => _hasVoiceVolumeOverride
                ? _voiceVolumeOverride
                : Mathf.Clamp01(PlayerPrefs.GetFloat(VoiceVolumePrefKey, DefaultVoiceVolume));
            set => SetVoiceVolume(value);
        }

        public string LastPlayedResourceKey { get; private set; }
        public string LastPlayedText { get; private set; }
        public string LastResolvedCharacterId { get; private set; }
        public AudioClip LastLoadedClip { get; private set; }
        public float LastAppliedVolume { get; private set; }
        public bool IsPlaying => _voiceSource != null && _voiceSource.isPlaying;

        public event Action<GameLanguage, string, string> OnVoiceLineTriggered;

        private AudioSource _voiceSource;
        private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>();

        public static VoiceLineService EnsureGlobal()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<VoiceLineService>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            if (!Application.isPlaying) return null;
            var go = new GameObject("PD_VoiceLineService");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<VoiceLineService>();
            return Instance;
        }

        /// <summary>
        /// Normaliza speaker/portraitKey de diálogos para um perfil de voz canônico no backend ElevenLabs
        /// (hero_captain, hero_aria, narrator, marshal, merchant, enemy_boss).
        /// </summary>
        public static string ResolveCharacterId(string speaker, string portraitKey = null, bool heroIsFemale = false)
        {
            string key = (portraitKey ?? string.Empty).Trim().ToLowerInvariant();
            string name = (speaker ?? string.Empty).Trim().ToLowerInvariant();

            if (key == "hero" || key == "protagonist" || key == "player")
                return heroIsFemale ? "hero_aria" : "hero_captain";

            if (key == "narrator" || key == "cronicas_de_anu" ||
                name.Contains("crônicas") || name.Contains("cronicas") || name.Contains("narrador"))
                return "narrator";

            if (key == "marshal" || key == "valerius_korr" || key == "leg_valerius" || key == "party_valerius" ||
                name.Contains("valerius") || name.Contains("marechal"))
                return "marshal";

            if (key.Contains("koor") || key.Contains("gurim") || key.Contains("dwarf") ||
                key.Contains("blacksmith") || key.Contains("merchant") ||
                key.Contains("anao") || key.Contains("anão") ||
                name.Contains("koor") || name.Contains("gurim") || name.Contains("dwarf") ||
                name.Contains("blacksmith") || name.Contains("merchant") ||
                name.Contains("anao") || name.Contains("anão") ||
                name.Contains("ferreiro") || name.Contains("mercador"))
                return "merchant";

            if (key == "enemy_boss" || key.Contains("boss") || key.Contains("malakor") || key.Contains("colosso") ||
                key.Contains("vael") || key.Contains("arvore") || key.Contains("serpente") || key.Contains("glob") ||
                key.Contains("devorador") ||
                name.Contains("malakor") || name.Contains("colosso") || name.Contains("arquiteto") ||
                name.Contains("devorador") || name.Contains("crust devourer") ||
                name.Contains("árvore") || name.Contains("arvore") || name.Contains("ancestral tree") || name.Contains("giant tree") ||
                name.Contains("serpente") || name.Contains("serpent") || name.Contains("cabeça") || name.Contains("cabeca") ||
                name.Contains("central head") || name.Contains("left head") || name.Contains("right head") ||
                name.Contains("glob") || name.Contains("vael"))
                return "enemy_boss";

            if (key == "syraa_anu_ai" || key == "syraa" || key == "syron_anu_ai" || key == "syron" ||
                key == "anu_ai_guide" || key == "tutorial" || key == "guide" ||
                name == "syraa_anu_ai" || name == "syron_anu_ai" || name == "anu_ai_guide" ||
                name == "tutorial" || name == "guide" ||
                name.Contains("syraa") || name.Contains("syron"))
                return "syraa_anu_ai";

            if (key == "hero_aria" || key == "hero_princess_anu" || name.Contains("aelira") || name.Contains("aria") || name.Contains("princesa"))
                return "hero_aria";

            if (key == "hero_captain" || key == "hero_prince_anu" || name.Contains("kael") || name.Contains("príncipe") || name.Contains("principe"))
                return heroIsFemale && key == "hero" ? "hero_aria" : "hero_captain";

            if (key == "hero" || string.IsNullOrEmpty(key))
                return heroIsFemale ? "hero_aria" : "hero_captain";

            return heroIsFemale ? "hero_aria" : "hero_captain";
        }

        private static readonly Regex LeadingGuidePrefixRegex = new Regex(@"^(?:syraa|syron)\s*[:\uFF1A]\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ArrowOrMiddleDotRegex = new Regex(@"\s*[\u2192\u00B7]\s*", RegexOptions.Compiled);
        private static readonly Regex RepeatedCommaRegex = new Regex(@"(?:\s*,\s*){2,}", RegexOptions.Compiled);
        private static readonly Regex SpaceBeforeCommaRegex = new Regex(@"\s+,", RegexOptions.Compiled);
        private static readonly Regex CommaBeforePunctuationRegex = new Regex(@",\s*([.!?])", RegexOptions.Compiled);
        private static readonly Regex LeadingCommaOrSpaceRegex = new Regex(@"^[,\s]+", RegexOptions.Compiled);
        private static readonly Regex MultiWhitespaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        /// <summary>
        /// Higieniza texto antes de enviar ao TTS (remove prefixo "SYRON:" / "SYRAA:", colchetes de tecla,
        /// converte setas/pontos médios em pausas e colapsa espaços redundantes sem truncar palavras).
        /// </summary>
        public static string SanitizeTextForSpeech(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText)) return string.Empty;

            string cleaned = rawText.Trim();
            cleaned = LeadingGuidePrefixRegex.Replace(cleaned, string.Empty);
            cleaned = cleaned.Replace("[", string.Empty).Replace("]", string.Empty);
            cleaned = ArrowOrMiddleDotRegex.Replace(cleaned, ", ");
            cleaned = RepeatedCommaRegex.Replace(cleaned, ", ");
            cleaned = SpaceBeforeCommaRegex.Replace(cleaned, ",");
            cleaned = CommaBeforePunctuationRegex.Replace(cleaned, "$1");
            cleaned = LeadingCommaOrSpaceRegex.Replace(cleaned, string.Empty);
            cleaned = MultiWhitespaceRegex.Replace(cleaned, " ").Trim();
            return cleaned;
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            if (string.IsNullOrWhiteSpace(ServerBaseUrl) || ServerBaseUrl == BackendEndpointConfig.DefaultProductionApiUrl)
                ServerBaseUrl = BackendEndpointConfig.ResolveApiBaseUrl();
            EnsureAudioSource();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void EnsureAudioSource()
        {
            if (_voiceSource == null)
            {
                _voiceSource = GetComponent<AudioSource>();
                if (_voiceSource == null)
                    _voiceSource = gameObject.AddComponent<AudioSource>();
            }
            _voiceSource.playOnAwake = false;
            _voiceSource.spatialBlend = 0f;
            _voiceSource.ignoreListenerPause = true;
            _voiceSource.mute = false;
        }

        public void SetSfxVolume(float volume)
        {
            _hasSfxVolumeOverride = true;
            _sfxVolumeOverride = Mathf.Clamp01(volume);
            if (_voiceSource != null && _currentClipUsesSfxVolume && _voiceSource.isPlaying)
                _voiceSource.volume = _sfxVolumeOverride;
        }

        public void SetVoiceVolume(float volume)
        {
            _hasVoiceVolumeOverride = true;
            _voiceVolumeOverride = Mathf.Clamp01(volume);
            if (_voiceSource != null && !(_currentClipUsesSfxVolume && _voiceSource.isPlaying))
                _voiceSource.volume = _voiceVolumeOverride;
        }

        public void SyncVolumeFromSettings()
        {
            _hasVoiceVolumeOverride = false;
            if (_voiceSource != null && !(_currentClipUsesSfxVolume && _voiceSource.isPlaying))
                _voiceSource.volume = VoiceVolume;
        }

        public void RefreshActiveVolume()
        {
            EnsureAudioSource();
            if (_voiceSource == null) return;
            float effectiveVolume = VoicePlaybackRules.ResolveEffectiveVolume(
                _currentClipUsesSfxVolume,
                VoiceVolume,
                SfxVolume,
                _currentClipVolumeOverride);
            _voiceSource.volume = effectiveVolume;
            LastAppliedVolume = effectiveVolume;
        }

        public void Stop()
        {
            _playbackGeneration++;
            _currentClipUsesSfxVolume = false;
            _currentClipVolumeOverride = null;
            if (_voiceSource != null && _voiceSource.isPlaying)
                _voiceSource.Stop();
        }

        public static string GetOverweightClipKey(GameLanguage language) =>
            LocalizationCatalog.IsPortuguese(language)
                ? "voice_overweight_pt"
                : "voice_overweight_en";

        public void PlayLocalizedOverweightLine(GameLanguage language)
        {
            TriggerLocalizedOverweightLine(language, null);
        }

        public void PlayLocalizedOverweightLine(GameLanguage language, float sfxVolume, Action<bool, string> onComplete = null)
        {
            SetSfxVolume(sfxVolume);
            TriggerLocalizedOverweightLine(language, onComplete);
        }

        private void TriggerLocalizedOverweightLine(GameLanguage language, Action<bool, string> onComplete)
        {
            string clipKey = GetOverweightClipKey(language);
            string text = LocalizationCatalog.GetOverweightVoiceLine(language);
            LastPlayedResourceKey = clipKey;
            LastPlayedText = text;
            OnVoiceLineTriggered?.Invoke(language, clipKey, text);
            PlayLineInternal("hero_captain", text, clipKey, SfxVolume, onComplete, usesSfxVolume: true, heroIsFemale: false);
        }

        public void PlayLine(string characterId, string text, string resourceClipKey = null, Action<bool, string> onComplete = null)
        {
            PlayLineInternal(characterId, text, resourceClipKey, VoiceVolume, onComplete, usesSfxVolume: false, heroIsFemale: false);
        }

        public void PlayLineWithGender(string characterId, string text, string audioResourceKey, bool heroIsFemale, Action<bool, string> onComplete = null)
        {
            PlayLineInternal(characterId, text, audioResourceKey, VoiceVolume, onComplete, usesSfxVolume: false, heroIsFemale: heroIsFemale);
        }

        /// <summary>
        /// Reproduz apenas um clipe drop-in em Resources (sem acionar TTS) — ideal para vocalizações monstruosas/SFX (ex.: VO_KharDun_Crab_*).
        /// </summary>
        public bool PlayDropInClipIfPresent(string resourceClipKey, float? volumeOverride = null)
        {
            if (string.IsNullOrWhiteSpace(resourceClipKey)) return false;
            EnsureAudioSource();
            var localClip = LoadDropInVoiceClip(resourceClipKey);
            if (localClip == null) return false;
            if (localClip.length < VoicePlaybackRules.MinValidClipLengthSeconds)
            {
                Debug.LogWarning($"[VoiceLineService] Drop-in clip '{resourceClipKey}' has invalid length ({localClip.length:0.####}s).");
                return false;
            }
            _playbackGeneration++;
            LastPlayedResourceKey = resourceClipKey;
            LastResolvedCharacterId = "enemy_boss";
            _currentClipUsesSfxVolume = false;
            _currentClipVolumeOverride = volumeOverride.HasValue ? Mathf.Clamp01(volumeOverride.Value) : (float?)null;
            float effectiveVolume = VoicePlaybackRules.ResolveEffectiveVolume(false, VoiceVolume, SfxVolume, _currentClipVolumeOverride);
            PlayClip(localClip, effectiveVolume);
            return true;
        }

        private static string GetLanguageClipSuffix(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "_br";
                case GameLanguage.PT: return "_pt";
                case GameLanguage.EN: return "_en";
                case GameLanguage.FR: return "_fr";
                case GameLanguage.AL: return "_al";
                case GameLanguage.CH: return "_ch";
                case GameLanguage.AR: return "_ar";
                default: return "_en";
            }
        }

        public static AudioClip LoadDropInVoiceClip(string resourceClipKey)
        {
            if (string.IsNullOrWhiteSpace(resourceClipKey)) return null;
            var lang = LocalizationCatalog.ActiveLanguage;
            string suffix = GetLanguageClipSuffix(lang);
            if (!resourceClipKey.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                var exactLangClip = LoadDropInVoiceClipExact(resourceClipKey + suffix);
                if (exactLangClip != null) return exactLangClip;
            }
            if (LocalizationCatalog.IsPortuguese(lang))
            {
                var ptBase = LoadDropInVoiceClipExact(resourceClipKey);
                if (ptBase != null) return ptBase;
            }
            if (!resourceClipKey.EndsWith("_en", StringComparison.OrdinalIgnoreCase))
            {
                var enClip = LoadDropInVoiceClipExact(resourceClipKey + "_en");
                if (enClip != null) return enClip;
            }
            return LoadDropInVoiceClipExact(resourceClipKey);
        }

        private static AudioClip LoadDropInVoiceClipExact(string key)
        {
            return Resources.Load<AudioClip>("Audio/Voices/" + key)
                ?? Resources.Load<AudioClip>("Audio/Bosses/" + key)
                ?? Resources.Load<AudioClip>("Audio/VaelMora/" + key)
                ?? Resources.Load<AudioClip>("Audio/KharDun/" + key);
        }

        private static AudioType MapToUnityAudioType(VoiceAudioFormat format)
        {
            switch (format)
            {
                case VoiceAudioFormat.Wav: return AudioType.WAV;
                case VoiceAudioFormat.Ogg: return AudioType.OGGVORBIS;
                default: return AudioType.MPEG;
            }
        }

        private void HandleMutedPlayback(string resolvedId, float volume, Action<bool, string> onComplete)
        {
            if (_voiceSource != null && _voiceSource.isPlaying) _voiceSource.Stop();
            _currentClipUsesSfxVolume = false;
            _currentClipVolumeOverride = null;
            LastAppliedVolume = 0f;
            Debug.LogWarning($"[VoiceLineService] Voice playback muted for '{resolvedId}' (volume={volume:0.###}).");
            onComplete?.Invoke(false, "Muted");
        }

        private void PlayLineInternal(string characterId, string text, string resourceClipKey, float volume, Action<bool, string> onComplete, bool usesSfxVolume = false, bool heroIsFemale = false)
        {
            EnsureAudioSource();
            int generation = ++_playbackGeneration;
            if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(resourceClipKey))
            {
                Debug.LogWarning($"[VoiceLineService] Empty text and resourceClipKey for '{characterId}'.");
                onComplete?.Invoke(false, "Texto vazio.");
                return;
            }

            string resolvedId = ResolveCharacterId(null, characterId, heroIsFemale);
            LastResolvedCharacterId = resolvedId;
            LastPlayedText = text;
            float resolvedVolume = VoicePlaybackRules.ResolveEffectiveVolume(usesSfxVolume, VoiceVolume, SfxVolume, null);

            if (!string.IsNullOrWhiteSpace(resourceClipKey))
            {
                LastPlayedResourceKey = resourceClipKey;
                var localClip = LoadDropInVoiceClip(resourceClipKey);
                if (localClip != null)
                {
                    if (localClip.length < VoicePlaybackRules.MinValidClipLengthSeconds)
                    {
                        Debug.LogWarning($"[VoiceLineService] Drop-in clip '{resourceClipKey}' for '{resolvedId}' has invalid length ({localClip.length:0.####}s).");
                    }
                    else
                    {
                        if (resolvedVolume <= 0.001f)
                        {
                            HandleMutedPlayback(resolvedId, resolvedVolume, onComplete);
                            return;
                        }
                        _currentClipUsesSfxVolume = usesSfxVolume;
                        _currentClipVolumeOverride = null;
                        PlayClip(localClip, resolvedVolume);
                        onComplete?.Invoke(true, "Resources");
                        return;
                    }
                }
            }

            string spokenText = SanitizeTextForSpeech(text);
            if (string.IsNullOrWhiteSpace(spokenText))
            {
                Debug.LogWarning($"[VoiceLineService] Text became empty after sanitize for '{resolvedId}' (resourceClipKey='{resourceClipKey}').");
                onComplete?.Invoke(false, "Texto vazio.");
                return;
            }

            string cacheKey = VoicePlaybackRules.BuildCacheKey(resolvedId, spokenText);
            if (_clipCache.TryGetValue(cacheKey, out var cached))
            {
                if (cached == null || cached.length < VoicePlaybackRules.MinValidClipLengthSeconds)
                {
                    _clipCache.Remove(cacheKey);
                }
                else
                {
                    if (resolvedVolume <= 0.001f)
                    {
                        HandleMutedPlayback(resolvedId, resolvedVolume, onComplete);
                        return;
                    }
                    _currentClipUsesSfxVolume = usesSfxVolume;
                    _currentClipVolumeOverride = null;
                    PlayClip(cached, resolvedVolume);
                    onComplete?.Invoke(true, "MemoryCache");
                    return;
                }
            }

            if (resolvedVolume <= 0.001f)
            {
                HandleMutedPlayback(resolvedId, resolvedVolume, onComplete);
                return;
            }

            if (!Application.isPlaying)
            {
                onComplete?.Invoke(false, "OfflineEditMode");
                return;
            }

            _currentClipUsesSfxVolume = usesSfxVolume;
            _currentClipVolumeOverride = null;
            StartCoroutine(RequestAndPlayCoroutine(resolvedId, spokenText, cacheKey, resolvedVolume, generation, usesSfxVolume, onComplete));
        }

        private void PlayClip(AudioClip clip, float volume)
        {
            EnsureAudioSource();
            if (_voiceSource == null || clip == null) return;
            _voiceSource.ignoreListenerPause = true;
            _voiceSource.mute = false;
            _voiceSource.Stop();
            float clamped = Mathf.Clamp01(volume);
            _voiceSource.volume = clamped;
            _voiceSource.clip = clip;
            LastLoadedClip = clip;
            LastAppliedVolume = clamped;
            _voiceSource.Play();
        }

        private IEnumerator RequestAndPlayCoroutine(string characterId, string text, string cacheKey, float volume, int generation, bool usesSfxVolume, Action<bool, string> onComplete)
        {
            if (string.IsNullOrWhiteSpace(ServerBaseUrl))
            {
                Debug.LogWarning($"[VoiceLineService] ServerBaseUrl is empty for '{characterId}'.");
                onComplete?.Invoke(false, "ServerBaseUrl vazio.");
                yield break;
            }

            var payload = new VoiceSpeakRequest
            {
                characterId = string.IsNullOrWhiteSpace(characterId) ? "hero_captain" : characterId,
                text = text,
                voiceId = ""
            };

            string json = JsonUtility.ToJson(payload);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);

            using (var req = new UnityWebRequest($"{ServerBaseUrl.TrimEnd('/')}/api/voice/speak", UnityWebRequest.kHttpVerbPOST))
            {
                req.timeout = RequestTimeoutSeconds;
                req.uploadHandler = new UploadHandlerRaw(bodyRaw);
                req.downloadHandler = new DownloadHandlerAudioClip(req.url, AudioType.MPEG);
                req.SetRequestHeader("Content-Type", "application/json");

                yield return req.SendWebRequest();

                if (generation != _playbackGeneration)
                {
                    onComplete?.Invoke(false, "Superseded");
                    yield break;
                }

                if (req.result != UnityWebRequest.Result.Success || req.responseCode >= 400)
                {
                    string rawBody = null;
                    try
                    {
                        rawBody = req.downloadHandler != null ? req.downloadHandler.text : null;
                    }
                    catch (Exception)
                    {
                        rawBody = null;
                    }
                    string errorDetail = VoicePlaybackRules.ExtractServerErrorMessage(rawBody, (int)req.responseCode, req.error);
                    Debug.LogWarning($"[VoiceLineService] Voice HTTP request failed for '{characterId}' ({ServerBaseUrl}) status={req.responseCode} error={errorDetail}");
                    onComplete?.Invoke(false, errorDetail);
                    yield break;
                }

                string contentType = req.GetResponseHeader("Content-Type");
                VoiceAudioFormat detectedFormat = VoicePlaybackRules.ResolveAudioFormatFromContentType(contentType);
                AudioType detectedAudioType = MapToUnityAudioType(detectedFormat);
                if (detectedAudioType != AudioType.MPEG)
                {
                    Debug.LogWarning($"[VoiceLineService] AudioFormat mismatch for '{characterId}': Content-Type='{contentType}' resolved to {detectedFormat} ({detectedAudioType}), expected {AudioType.MPEG}.");
                }

                AudioClip clip;
                try
                {
                    clip = DownloadHandlerAudioClip.GetContent(req);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[VoiceLineService] Exception decoding AudioClip for '{characterId}' ({ServerBaseUrl}) Content-Type='{contentType}': {ex.Message}");
                    onComplete?.Invoke(false, $"AudioClip decode error: {ex.Message}");
                    yield break;
                }

                if (clip == null || clip.length < VoicePlaybackRules.MinValidClipLengthSeconds)
                {
                    float clipLength = clip != null ? clip.length : 0f;
                    if (clip != null) Destroy(clip);
                    Debug.LogWarning($"[VoiceLineService] Invalid AudioClip for '{characterId}' ({ServerBaseUrl}) Content-Type='{contentType}' length={clipLength:0.####}s.");
                    onComplete?.Invoke(false, "AudioClip inválido.");
                    yield break;
                }

                _clipCache[cacheKey] = clip;
                if (generation != _playbackGeneration)
                {
                    onComplete?.Invoke(false, "Superseded");
                    yield break;
                }

                volume = VoicePlaybackRules.ResolveEffectiveVolume(usesSfxVolume, VoiceVolume, SfxVolume, _currentClipVolumeOverride);
                if (volume <= 0.001f)
                {
                    HandleMutedPlayback(characterId, volume, onComplete);
                    yield break;
                }

                _currentClipUsesSfxVolume = usesSfxVolume;
                _currentClipVolumeOverride = null;
                PlayClip(clip, volume);
                onComplete?.Invoke(true, "ElevenLabsServer");
            }
        }
    }
}
