using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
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
    /// Cliente de Vozes dos Personagens (ElevenLabs via Backend Node.js).
    /// A chave da ElevenLabs permanece 100% protegida no servidor (Server/.env).
    /// Prioriza falas pré-geradas em Resources/Audio/Voices/ e faz fallback para /api/voice/speak.
    /// </summary>
    public class VoiceLineService : MonoBehaviour
    {
        public string ServerBaseUrl = "http://127.0.0.1:4180";
        private AudioSource _voiceSource;
        private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>();

        private void Awake()
        {
            _voiceSource = GetComponent<AudioSource>();
            if (_voiceSource == null)
                _voiceSource = gameObject.AddComponent<AudioSource>();
            _voiceSource.playOnAwake = false;
            _voiceSource.spatialBlend = 0f;
        }

        public void PlayLine(string characterId, string text, string resourceClipKey = null, Action<bool, string> onComplete = null)
        {
            if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(resourceClipKey))
            {
                onComplete?.Invoke(false, "Texto vazio.");
                return;
            }

            if (!string.IsNullOrWhiteSpace(resourceClipKey))
            {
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

            StartCoroutine(RequestAndPlayCoroutine(characterId, text, cacheKey, onComplete));
        }

        private void PlayClip(AudioClip clip)
        {
            if (_voiceSource == null || clip == null) return;
            _voiceSource.Stop();
            _voiceSource.clip = clip;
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
