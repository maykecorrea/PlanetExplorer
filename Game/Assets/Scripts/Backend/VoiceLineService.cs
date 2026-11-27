using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core;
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
        public string ServerBaseUrl = BackendEndpointConfig.DefaultProductionApiUrl;

        private float _sfxVolumeOverride = 0.90f;
        private bool _hasSfxVolumeOverride;

        public float SfxVolume
        {
            get => _hasSfxVolumeOverride
                ? _sfxVolumeOverride
                : Mathf.Clamp01(PlayerPrefs.GetFloat("PD_Set_SfxVol", 0.90f));
            set => SetSfxVolume(value);
        }

        public string LastPlayedResourceKey { get; private set; }
        public string LastPlayedText { get; private set; }
        public AudioClip LastLoadedClip { get; private set; }
        public float LastAppliedVolume { get; private set; }

        public event Action<GameLanguage, string, string> OnVoiceLineTriggered;

        private AudioSource _voiceSource;
        private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>();

        private void Awake()
        {
            if (string.IsNullOrWhiteSpace(ServerBaseUrl) || ServerBaseUrl == BackendEndpointConfig.DefaultProductionApiUrl)
                ServerBaseUrl = BackendEndpointConfig.ResolveApiBaseUrl();
            EnsureAudioSource();
        }

        private void EnsureAudioSource()
        {
            if (_voiceSource != null) return;
            _voiceSource = GetComponent<AudioSource>();
            if (_voiceSource == null)
                _voiceSource = gameObject.AddComponent<AudioSource>();
            _voiceSource.playOnAwake = false;
            _voiceSource.spatialBlend = 0f;
        }

        public void SetSfxVolume(float volume)
        {
            _hasSfxVolumeOverride = true;
            _sfxVolumeOverride = Mathf.Clamp01(volume);
            if (_voiceSource != null)
                _voiceSource.volume = _sfxVolumeOverride;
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
            PlayLine("hero_captain", text, clipKey, onComplete);
        }

        public void PlayLine(string characterId, string text, string resourceClipKey = null, Action<bool, string> onComplete = null)
        {
            EnsureAudioSource();
            if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(resourceClipKey))
            {
                onComplete?.Invoke(false, "Texto vazio.");
                return;
            }

            if (!string.IsNullOrWhiteSpace(resourceClipKey))
            {
                LastPlayedResourceKey = resourceClipKey;
                LastPlayedText = text;
                var localClip = Resources.Load<AudioClip>("Audio/Voices/" + resourceClipKey);
                if (localClip != null)
                {
                    PlayClip(localClip);
                    onComplete?.Invoke(true, "Resources");
                    return;
                }
            }

            string cacheKey = $"{characterId}::{text}";
            if (_clipCache.TryGetValue(cacheKey, out var cached) && cached != null)
            {
                PlayClip(cached);
                onComplete?.Invoke(true, "MemoryCache");
                return;
            }

            if (!Application.isPlaying)
            {
                onComplete?.Invoke(false, "OfflineEditMode");
                return;
            }

            StartCoroutine(RequestAndPlayCoroutine(characterId, text, cacheKey, onComplete));
        }

        private void PlayClip(AudioClip clip)
        {
            EnsureAudioSource();
            if (_voiceSource == null || clip == null) return;
            _voiceSource.Stop();
            _voiceSource.volume = Mathf.Clamp01(SfxVolume);
            _voiceSource.clip = clip;
            LastLoadedClip = clip;
            LastAppliedVolume = _voiceSource.volume;
            _voiceSource.Play();
        }

        private IEnumerator RequestAndPlayCoroutine(string characterId, string text, string cacheKey, Action<bool, string> onComplete)
        {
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
                req.uploadHandler = new UploadHandlerRaw(bodyRaw);
                req.downloadHandler = new DownloadHandlerAudioClip(req.url, AudioType.MPEG);
                req.SetRequestHeader("Content-Type", "application/json");

                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    onComplete?.Invoke(false, req.error);
                    yield break;
                }

                var clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null)
                {
                    onComplete?.Invoke(false, "AudioClip inválido.");
                    yield break;
                }

                _clipCache[cacheKey] = clip;
                PlayClip(clip);
                onComplete?.Invoke(true, "ElevenLabsServer");
            }
        }
    }
}
