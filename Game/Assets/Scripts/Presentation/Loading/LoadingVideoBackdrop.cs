using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Loading;
using UnityEngine;
using UnityEngine.Video;

namespace PlanetDiscover.Presentation.Loading
{
    /// <summary>
    /// Fundo animado de TODAS as telas de loading (t545u/t546u): vídeo MP4 em loop (StreamingAssets/Videos/Loading/)
    /// renderizado num RenderTexture, com fallback procedural (nebulosa cósmica viva) enquanto o arquivo não existir
    /// ou enquanto o 1º frame do vídeo não chegou. Mantém até 2 vídeos PREPARADOS e pausados no 1º frame (t547u)
    /// para a tela abrir instantânea, sem travar.
    /// Persistente (DontDestroyOnLoad) — vive no mesmo objeto do <see cref="LoadingPreloadDirector"/>.
    /// </summary>
    public sealed class LoadingVideoBackdrop : MonoBehaviour
    {
        public const int VideoWidth = 1920, VideoHeight = 1080;
        public const int NebulaWidth = 960, NebulaHeight = 540;

        private enum SlotState { Empty, Preparing, Warming, Ready, Playing, Failed }

        private sealed class Slot
        {
            public string Key;          // caminho relativo resolvido (Videos/Loading/x.mp4)
            public VideoPlayer Player;
            public RenderTexture Rt;
            public SlotState State;
            public float LastUsed;
            public float PrepareStarted;
            public bool PlayWhenReady;
        }

        private static LoadingVideoBackdrop _instance;
        public static LoadingVideoBackdrop Instance => _instance;

        /// <summary>Resolve se um caminho relativo a StreamingAssets existe (testes podem trocar).</summary>
        public static Func<string, bool> RelativeExists = rel =>
        {
            try { return File.Exists(Path.Combine(Application.streamingAssetsPath, rel)); } catch { return false; }
        };

        private readonly List<Slot> _slots = new List<Slot>(ScenePreloadRules.MaxPreparedVideos + 1);
        private Material _nebulaMat;
        private RenderTexture _nebulaRt;
        private Slot _active;
        private bool _showing;
        private int _nebulaMode;
        private Color _accent = new Color(0.3f, 0.8f, 1f), _accent2 = new Color(0.6f, 0.3f, 1f);
        private float _videoAlpha;

        public bool IsShowing => _showing;
        /// <summary>Redesenhar a nebulosa a cada frame mesmo com vídeo a caminho (antes de t564u: sim).</summary>
        public static bool AnimateNebulaUnderVideo = false;
        public Texture NebulaTexture => _nebulaRt;
        public Texture VideoTexture => _active != null ? _active.Rt : null;
        /// <summary>0..1 — opacidade do vídeo sobre a nebulosa (sobe quando o 1º frame do vídeo chega).</summary>
        public float VideoAlpha => _videoAlpha;
        public string ActiveVideoRelativePath => _active?.Key;
        public int PreparedCount { get { int n = 0; foreach (var s in _slots) if (s.State == SlotState.Ready) n++; return n; } }

        public static LoadingVideoBackdrop Ensure()
        {
            if (_instance != null) return _instance;
            var dir = LoadingPreloadDirector.Ensure();
            _instance = dir.GetComponent<LoadingVideoBackdrop>() ?? dir.gameObject.AddComponent<LoadingVideoBackdrop>();
            return _instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; }

        private void Awake() { if (_instance == null) _instance = this; }
        private void Start() { if (Application.isPlaying) StartCoroutine(WarmNebulaRoutine()); }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            foreach (var s in _slots) DisposeSlot(s);
            _slots.Clear();
            if (_nebulaRt != null) { _nebulaRt.Release(); Destroy(_nebulaRt); }
            if (_nebulaMat != null) Destroy(_nebulaMat);
        }

        // ------------------------------------------------------------------ API

        /// <summary>Modo do fallback procedural (0 mapa, 1 errante, 2 lúcido, 3 pesadelo, 4 despertar) pelo mapId.</summary>
        public static int NebulaModeForMap(string mapId)
        {
            if (string.IsNullOrEmpty(mapId)) return 0;
            switch (mapId.ToLowerInvariant())
            {
                case "dream_errante": return 1;
                case "dream_lucido": return 2;
                case "dream_pesadelo": return 3;
                case "dream_wake": return 4;
                default: return 0;
            }
        }

        /// <summary>Resolve o arquivo do vídeo desta tela (ou null = fallback procedural).</summary>
        public static string ResolveVideo(string mapId, string backgroundResourcePath, string sceneName) =>
            LoadingVideoRules.ResolveRelativePath(mapId, backgroundResourcePath, sceneName, RelativeExists);

        /// <summary>Pré-prepara (assíncrono) o vídeo desta tela e deixa pausado no 1º frame. Seguro chamar todo tick.</summary>
        public bool Prewarm(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath) || _showing && _active != null && _active.Key == relativePath) return false;
            var s = Find(relativePath);
            if (s != null) { s.LastUsed = Time.unscaledTime; return false; }
            // um Prepare por vez (espalha o trabalho do decodificador)
            foreach (var x in _slots) if (x.State == SlotState.Preparing || x.State == SlotState.Warming) return false;
            s = AllocateSlot(relativePath);
            if (s == null) return false;
            BeginPrepare(s, playWhenReady: false);
            return true;
        }

        /// <summary>Mantém preparados só estes caminhos (libera o resto, exceto o que está na tela).</summary>
        public void TrimPreparedTo(ICollection<string> keep)
        {
            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                var s = _slots[i];
                if (s == _active) continue;
                if (keep != null && keep.Contains(s.Key)) continue;
                if (s.State == SlotState.Preparing) continue; // termina o Prepare antes (evita stall do decodificador)
                DisposeSlot(s); _slots.RemoveAt(i);
            }
        }

        /// <summary>Começa a mostrar: nebulosa já no 1º frame; vídeo entra em crossfade quando o 1º frame estiver no RT.</summary>
        public void Show(string mapId, string backgroundResourcePath, string sceneName, Color accent)
        {
            _showing = true;
            _nebulaMode = NebulaModeForMap(mapId);
            _accent = accent;
            _accent2 = new Color(accent.b * 0.7f + 0.25f, accent.r * 0.35f + 0.15f, Mathf.Clamp01(accent.g * 0.5f + 0.55f), 1f);
            EnsureNebula();
            RenderNebula();
            _videoAlpha = 0f;
            string rel = ResolveVideo(mapId, backgroundResourcePath, sceneName);
            _active = null;
            if (rel == null) return;
            var s = Find(rel) ?? AllocateSlot(rel);
            if (s == null) return;
            _active = s;
            s.LastUsed = Time.unscaledTime;
            if (s.State == SlotState.Ready || s.State == SlotState.Playing)
            {
                s.Player.Play(); s.State = SlotState.Playing; _videoAlpha = 1f; // já estava no 1º frame: entra sem fade
            }
            else if (s.State == SlotState.Empty || s.State == SlotState.Failed) BeginPrepare(s, playWhenReady: true);
            else s.PlayWhenReady = true;
        }

        public void Hide()
        {
            _showing = false;
            if (_active != null && _active.Player != null && _active.State == SlotState.Playing)
            {
                _active.Player.Pause();
                _active.Player.frame = 0;   // volta para o 1º frame: próxima abertura é instantânea
                _active.State = SlotState.Ready;
            }
            _active = null;
            _videoAlpha = 0f;
        }

        // ------------------------------------------------------------------ interno

        private Slot Find(string key)
        {
            foreach (var s in _slots) if (s.Key == key) return s;
            return null;
        }

        private Slot AllocateSlot(string key)
        {
            int max = ScenePreloadRules.MaxPreparedVideos + 1; // +1: o que está na tela
            if (_slots.Count >= max)
            {
                Slot lru = null;
                foreach (var s in _slots)
                {
                    if (s == _active || s.State == SlotState.Preparing) continue;
                    if (lru == null || s.LastUsed < lru.LastUsed) lru = s;
                }
                if (lru == null) return null;
                DisposeSlot(lru); _slots.Remove(lru);
            }
            var slot = new Slot { Key = key, State = SlotState.Empty, LastUsed = Time.unscaledTime };
            _slots.Add(slot);
            return slot;
        }

        private void BeginPrepare(Slot s, bool playWhenReady)
        {
            if (s.Rt == null)
            {
                s.Rt = new RenderTexture(VideoWidth, VideoHeight, 0, RenderTextureFormat.ARGB32) { name = "LoadingVideoRT_" + Path.GetFileNameWithoutExtension(s.Key) };
                s.Rt.Create();
            }
            if (s.Player == null)
            {
                var go = new GameObject("LoadingVideo_" + Path.GetFileNameWithoutExtension(s.Key));
                go.transform.SetParent(transform, false);
                var vp = go.AddComponent<VideoPlayer>();
                vp.playOnAwake = false;
                vp.isLooping = true;
                vp.skipOnDrop = true;
                vp.waitForFirstFrame = true;
                vp.audioOutputMode = VideoAudioOutputMode.None; // o áudio do jogo (AudioMixer) manda no som
                vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                vp.renderMode = VideoRenderMode.RenderTexture;
                vp.aspectRatio = VideoAspectRatio.FitOutside;
                vp.source = VideoSource.Url;
                vp.errorReceived += (p, msg) => { Debug.LogWarning("[LoadingVideo] " + s.Key + ": " + msg); s.State = SlotState.Failed; if (_active == s) _videoAlpha = 0f; };
                vp.prepareCompleted += p =>
                {
                    if (s.State != SlotState.Preparing) return;
                    // decodifica 1 frame para o RT e pausa: abrir a tela depois é instantâneo
                    s.State = SlotState.Warming;
                    p.Play();
                };
                s.Player = vp;
            }
            s.Player.targetTexture = s.Rt;
            s.Player.url = new Uri(Path.Combine(Application.streamingAssetsPath, s.Key)).AbsoluteUri;
            s.PlayWhenReady = playWhenReady;
            s.State = SlotState.Preparing;
            s.PrepareStarted = Time.unscaledTime;
            s.Player.Prepare();
        }

        private void DisposeSlot(Slot s)
        {
            if (s == null) return;
            if (s.Player != null) { s.Player.Stop(); Destroy(s.Player.gameObject); s.Player = null; }
            if (s.Rt != null) { s.Rt.Release(); Destroy(s.Rt); s.Rt = null; }
            s.State = SlotState.Empty;
        }

        public const string NebulaShaderPath = "Shaders/Loading/PD_LoadingCosmicNebula";
        private static Shader _nebulaShader;
        private bool _nebulaWarming;
        /// <summary>Quantas vezes o shader da nebulosa precisou de carga síncrona (meta: 0 — o warm-up assíncrono chega antes).</summary>
        public static int SyncNebulaLoads { get; private set; }

        /// <summary>
        /// Warm-up espalhado: LoadAsync do shader da nebulosa assim que o backdrop nasce (bem antes de qualquer
        /// transição/pré-load), e um Blit 1×1 no frame seguinte para compilar a variante — sem pico no início do loading.
        /// </summary>
        private System.Collections.IEnumerator WarmNebulaRoutine()
        {
            if (_nebulaShader != null || _nebulaWarming) yield break;
            _nebulaWarming = true;
            var rq = Resources.LoadAsync<Shader>(NebulaShaderPath);
            while (!rq.isDone) yield return null;
            _nebulaShader = rq.asset as Shader;
            yield return null;
            if (_nebulaShader != null && _nebulaMat == null)
            {
                _nebulaMat = new Material(_nebulaShader) { name = "LoadingCosmicNebula", hideFlags = HideFlags.DontSave };
                yield return null;
                var tiny = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(null, tiny, _nebulaMat);
                RenderTexture.ReleaseTemporary(tiny);
                // t563u: também cria o RT real e faz 1 Blit no tamanho final antes de o backdrop aparecer (o 1º Blit
                // em tamanho cheio custava 134 ms no editor/xvfb dentro do loading).
                yield return null;
                if (_nebulaRt == null)
                {
                    _nebulaRt = new RenderTexture(NebulaWidth, NebulaHeight, 0, RenderTextureFormat.ARGB32) { name = "LoadingNebulaRT" };
                    _nebulaRt.Create();
                }
                yield return null;
                if (_nebulaRt != null) Graphics.Blit(null, _nebulaRt, _nebulaMat);
            }
            _nebulaWarming = false;
        }

        private void EnsureNebula()
        {
            if (_nebulaMat == null)
            {
                var sh = _nebulaShader;
                if (sh == null)
                {
                    SyncNebulaLoads++; // só se a transição vier antes do warm-up terminar
                    sh = Resources.Load<Shader>(NebulaShaderPath) ?? Shader.Find("Hidden/PlanetDiscover/LoadingCosmicNebula");
                    _nebulaShader = sh;
                }
                if (sh != null) _nebulaMat = new Material(sh) { name = "LoadingCosmicNebula", hideFlags = HideFlags.DontSave };
            }
            if (_nebulaRt == null)
            {
                _nebulaRt = new RenderTexture(NebulaWidth, NebulaHeight, 0, RenderTextureFormat.ARGB32) { name = "LoadingNebulaRT" };
                _nebulaRt.Create();
            }
        }

        private void RenderNebula()
        {
            if (_nebulaMat == null || _nebulaRt == null) return;
            _nebulaMat.SetColor("_Accent", _accent);
            _nebulaMat.SetColor("_Accent2", _accent2);
            _nebulaMat.SetFloat("_Mode", _nebulaMode);
            _nebulaMat.SetFloat("_T", Time.realtimeSinceStartup);
            _nebulaMat.SetFloat("_Aspect", (float)NebulaWidth / NebulaHeight);
            Graphics.Blit(null, _nebulaRt, _nebulaMat);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.Player == null) continue;
                if (s.State == SlotState.Preparing && now - s.PrepareStarted > 20f) { s.State = SlotState.Failed; s.Player.Stop(); }
                if (s.State == SlotState.Warming && s.Player.frame >= 1)
                {
                    if (s.PlayWhenReady && s == _active && _showing) s.State = SlotState.Playing;
                    else { s.Player.Pause(); s.State = SlotState.Ready; }
                }
                if (s.State == SlotState.Ready && s.PlayWhenReady && s == _active && _showing) { s.Player.Play(); s.State = SlotState.Playing; }
            }
            if (!_showing) return;
            // nebulosa só é desenhada enquanto visível e enquanto o vídeo não cobre 100%. t564u: com um vídeo desta
            // tela a caminho, ela fica no quadro pré-renderizado no Show (sem Blit por frame por baixo do vídeo); só
            // anima quando ela É o loading (sem arquivo de vídeo, ou o vídeo falhou).
            bool videoComing = _active != null && _active.State != SlotState.Failed;
            if (_videoAlpha < 0.999f && (!videoComing || AnimateNebulaUnderVideo)) RenderNebula();
            bool videoLive = _active != null && _active.State == SlotState.Playing && _active.Player != null && _active.Player.frame >= 1;
            _videoAlpha = Mathf.MoveTowards(_videoAlpha, videoLive ? 1f : 0f, Time.unscaledDeltaTime / 0.45f);
        }
    }
}
