using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Vídeo de boss em tela cheia (StreamingAssets/Videos/Bosses) com crossfade nos últimos 0,4 s para o jogo ao vivo.
    /// Usado na intro da Árvore (Video_Tree_Intro) e na passagem do Glob para a forma 12x (Video_04_GlobForma12x).
    /// Sem arquivo (ou em editor sem play) → placeholder: cartão escuro com título por <see cref="PlaceholderSeconds"/>.
    /// </summary>
    public sealed class BossVideoHook : MonoBehaviour
    {
        public const string Folder = "Videos/Bosses/";
        public const string TreeIntro = "Video_Tree_Intro.mp4", GlobForm12x = "Video_04_GlobForma12x.mp4", SerpentIntro = "Video_Serpent_Intro.mp4";
        /// <summary>Chegada à Árvore Ancestral (personagem de costas andando até a árvore): toca no 1º contato, antes do diálogo. A intro atual (TreeIntro) continua antes da luta.</summary>
        public const string TreeArrival = "Video_Tree_Apresentacao.mp4";
        /// <summary>Banquete do Glob (rota pacífica): o Glob recebe os itens e libera a chave/baú. Toca antes das falas de desfecho da paz.</summary>
        public const string GlobDelivery = "Video_Glob_Entrega_Itens.mp4";
        public const float Crossfade = 0.4f, PlaceholderSeconds = 3f;
        public static readonly float[] KnownLengths = { 10.03f, 10.03f, 10.03f, 8.55f, 10.03f }; // TreeIntro, GlobForm12x, SerpentIntro, TreeArrival, GlobDelivery

        public bool Playing { get; private set; }
        public bool IsPlaceholder { get; private set; }
        public float Length { get; private set; }
        public float T { get; private set; }
        public bool CrossfadeStarted { get; private set; }
        private Action _onCrossfade, _onDone;
        private VideoPlayer _vp; private RawImage _img; private Text _title; private CanvasGroup _group; private RenderTexture _rt;

        public static string PathOf(string file) => System.IO.Path.Combine(Application.streamingAssetsPath, Folder + file);
        public static bool Exists(string file) => File.Exists(PathOf(file));
        public static float KnownLength(string file) => file == TreeIntro ? KnownLengths[0] : file == GlobForm12x ? KnownLengths[1] : file == SerpentIntro ? KnownLengths[2] : file == TreeArrival ? KnownLengths[3] : file == GlobDelivery ? KnownLengths[4] : PlaceholderSeconds;

        public static BossVideoHook Create()
        {
            var go = new GameObject("BossVideoHook");
            var h = go.AddComponent<BossVideoHook>(); h.Build(); return h;
        }

        private void Build()
        {
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 300;
            gameObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _group = gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0f; _group.blocksRaycasts = false;
            var go = new GameObject("Video", typeof(RectTransform)); go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            _img = go.AddComponent<RawImage>(); _img.color = Color.black; _img.raycastTarget = false;
            var tg = new GameObject("Title", typeof(RectTransform)); tg.transform.SetParent(transform, false);
            var tr = (RectTransform)tg.transform; tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f); tr.sizeDelta = new Vector2(1400f, 120f);
            _title = tg.AddComponent<Text>(); _title.font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont; _title.fontSize = 44; _title.alignment = TextAnchor.MiddleCenter;
            _title.color = new Color(0.85f, 1f, 0.95f); _title.raycastTarget = false; _title.horizontalOverflow = HorizontalWrapMode.Overflow;
            _vp = gameObject.AddComponent<VideoPlayer>(); _vp.playOnAwake = false; _vp.isLooping = false; _vp.audioOutputMode = VideoAudioOutputMode.Direct;
            _vp.controlledAudioTrackCount = 1;
            _vp.EnableAudioTrack(0, true);
            _vp.renderMode = VideoRenderMode.RenderTexture;
        }

        private bool _bgmSuspended;

        private static float ResolveVideoVolume()
        {
            GameSettingsManager.EnsureLoaded();
            float configured = Mathf.Max(GameSettingsManager.MusicVolume, GameSettingsManager.VoiceVolume);
            return configured > 0.001f ? Mathf.Clamp01(configured) : 0.90f;
        }

        private void SuspendBgmIfNeeded()
        {
            if (_bgmSuspended) return;
            var audio = PlanetDiscover.Presentation.Audio.GameAudioManager.Instance;
            if (audio != null)
            {
                audio.SetBgmSuspended(true);
                _bgmSuspended = true;
            }
        }

        private void RestoreBgmIfNeeded()
        {
            if (!_bgmSuspended) return;
            _bgmSuspended = false;
            PlanetDiscover.Presentation.Audio.GameAudioManager.Instance?.SetBgmSuspended(false);
        }

        /// <param name="placeholderTitle">texto do cartão quando o vídeo não existe.</param>
        public void Play(string file, string placeholderTitle, Action onCrossfade, Action onDone)
        {
            _onCrossfade = onCrossfade; _onDone = onDone; T = 0f; CrossfadeStarted = false; Playing = true; _group.alpha = 1f;
            IsPlaceholder = !Exists(file) || !Application.isPlaying;
            if (!IsPlaceholder)
            {
                if (_rt == null) _rt = new RenderTexture(1280, 720, 0);
                _vp.targetTexture = _rt; _vp.url = new Uri(PathOf(file)).AbsoluteUri;
                float vol = ResolveVideoVolume();
                _vp.SetDirectAudioMute(0, false);
                _vp.SetDirectAudioVolume(0, vol);
                SuspendBgmIfNeeded();
                _vp.Play();
                _vp.SetDirectAudioMute(0, false);
                _vp.SetDirectAudioVolume(0, vol);
                _img.texture = _rt; _img.color = Color.white; _title.text = "";
                Length = KnownLength(file);
            }
            else { _img.texture = null; _img.color = new Color(0.01f, 0.03f, 0.04f); _title.text = placeholderTitle ?? ""; Length = PlaceholderSeconds; }
        }

        /// <summary>Avança o relógio (Update em jogo; chamado à mão em captura/teste).</summary>
        public void Step(float dt)
        {
            if (!Playing) return;
            if (!IsPlaceholder && _vp.isPrepared && _vp.length > 0.5)
            {
                Length = (float)_vp.length;
                if (_vp.audioTrackCount == 0) RestoreBgmIfNeeded();
            }
            T += dt;
            if (!CrossfadeStarted && T >= Length - Crossfade) { CrossfadeStarted = true; _onCrossfade?.Invoke(); }
            if (CrossfadeStarted) _group.alpha = Mathf.Clamp01((Length - T) / Crossfade);
            if (T >= Length) { Playing = false; _group.alpha = 0f; if (_vp.isPlaying) _vp.Stop(); RestoreBgmIfNeeded(); var d = _onDone; _onDone = null; d?.Invoke(); }
        }

        private void Update() { if (Application.isPlaying) Step(Time.unscaledDeltaTime); }
        private void OnDestroy()
        {
            RestoreBgmIfNeeded();
            if (_vp != null && _vp.targetTexture == _rt) _vp.targetTexture = null;
            if (_rt != null) { _rt.Release(); Destroy(_rt); _rt = null; }
        }
    }
}
