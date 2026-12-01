using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador Plug & Play de Vídeos de Cutscene Desktop (MP4 em StreamingAssets/Videos/).
    /// - Pré-configurado para o vídeo final do Cenário C de Khar-Dûn (após derrotar o Colosso Subterrâneo):
    ///   StreamingAssets/Videos/khardun_cenarioC_ending.mp4
    /// - Assim que o Mayke enviar o arquivo .mp4, basta copiá-lo para essa pasta que toca em tela cheia
    ///   com áudio nativo e botão "PULAR / CONTINUAR [ESC / ESPAÇO]".
    /// - Se o arquivo ainda não existir em disco, conclui com segurança chamando o callback onFinished sem travar o jogo.
    /// </summary>
    public sealed class CutsceneVideoOverlayController : MonoBehaviour
    {
        public const string Chapter01EndingCueId = "cenarioC_colosso_tremor";
        public const string Chapter01EndingCueIdLegacy = "cenarioC_colosso_ending";
        public const string Chapter01EndingVideoRelativePath = "Videos/khardun_cenarioC_ending.mp4";
        public const string Chapter01KoorFallsCueId = "cenarioC_koor_falls";
        public const string Chapter01KoorFallsVideoRelativePath = "Videos/khardun_cenarioC_koor_falls.mp4";
        public const string Chapter01CenarioBCrystalVideoRelativePath = "Videos/khardun_cenarioB_crystal_green.mp4";
        public const bool MuteVideoKeepGameBgm = true; // Som do vídeo removido: mantém sempre a trilha/som de fundo do próprio game!

        private Canvas _canvas;
        private RawImage _screenImage;
        private Text _skipButtonLabel;
        private VideoPlayer _videoPlayer;
        private AudioSource _videoAudioSource;
        private RenderTexture _renderTexture;
        private Action _onFinished;
        private Action<StoryCutsceneOutcome> _onStoryCompleted;
        private bool _isPlaying;
        private bool _playVideoAudio;
        private bool _suspendedBgmForVideo;
        private bool _reachedEnd;
        private bool _errored;
        private float _prepareTimeout;
        private float _fadeIn; // 0 → 1: a imagem do vídeo entra suave sobre o fundo preto (sem corte seco)
        public const float VideoFadeInSeconds = 0.4f;
        private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
        private bool _savedCursorVisible;
        private CursorLockMode _savedCursorLock;

        public bool IsPlaying => _isPlaying;
        public string CurrentSkipButtonText => _skipButtonLabel != null ? _skipButtonLabel.text : string.Empty;

        /// <summary>Algum vídeo de cutscene em tela cheia está tocando (HUD, prompt flutuante e input do herói ficam travados).</summary>
        public static bool AnyPlaying { get; private set; }

        /// <summary>Disparado no instante em que o vídeo acaba, é pulado (Esc/botão), falha ou não existe.</summary>
        public event Action<StoryCutsceneOutcome> Completed;

        public static string ResolveOpeningVideoAbsolutePath(GameLanguage language)
        {
            string resolvedRel = OpeningVideoCatalog.ResolveExistingOpeningVideoRelativePath(
                language,
                rel => File.Exists(Path.Combine(Application.streamingAssetsPath, rel)));

            string finalRel = !string.IsNullOrEmpty(resolvedRel)
                ? resolvedRel
                : OpeningVideoCatalog.GetOpeningVideoRelativePath(language);

            return Path.Combine(Application.streamingAssetsPath, finalRel);
        }

        /// <summary>
        /// Toca o vídeo de abertura 1080p vinculado ao idioma selecionado pelo jogador (PT-BR para BR/PT; EN para demais).
        /// Reproduz a trilha de áudio do vídeo (pausando a BGM do menu durante a exibição e restaurando ao terminar/pular).
        /// Se o arquivo não existir em disco, conclui imediatamente com MissingFile sem travar a abertura.
        /// </summary>
        public bool TryPlayOpeningVideo(GameLanguage language, Action<StoryCutsceneOutcome> onCompleted, bool hideHud = true)
        {
            if (_isPlaying) return false;
            string fullPath = ResolveOpeningVideoAbsolutePath(language);
            if (!File.Exists(fullPath))
            {
                Debug.Log($"[CutsceneVideoOverlay] Vídeo de abertura '{fullPath}' não encontrado — seguindo para o Login.");
                onCompleted?.Invoke(StoryCutsceneOutcome.MissingFile);
                Completed?.Invoke(StoryCutsceneOutcome.MissingFile);
                return false;
            }

            EnsureOverlayUi();
            if (_skipButtonLabel != null)
                _skipButtonLabel.text = OpeningVideoCatalog.GetSkipButtonLabel(language);
            _onFinished = null;
            _onStoryCompleted = onCompleted;
            BeginPlayback(fullPath, hideHud, playVideoAudio: true);
            return true;
        }

        /// <summary>
        /// Vídeo de história em tela cheia a partir de StreamingAssets/&lt;relativePath&gt; (ex.: "Cutscenes/valerius_korr_intro.mp4").
        /// Esconde HUD e prompts enquanto toca, restaura HUD e cursor no fim. Arquivo ausente: não trava, sem erro,
        /// e chama onCompleted(MissingFile) no mesmo frame. Retorna true se começou a tocar.
        /// </summary>
        public bool TryPlayStoryCutscene(string relativePath, Action<StoryCutsceneOutcome> onCompleted, bool hideHud = true)
        {
            if (_isPlaying) return false;
            string fullPath = Path.Combine(Application.streamingAssetsPath, relativePath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(relativePath) || !File.Exists(fullPath))
            {
                Debug.Log($"[CutsceneVideoOverlay] Vídeo de história '{fullPath}' ainda não entregue — seguindo sem vídeo.");
                onCompleted?.Invoke(StoryCutsceneOutcome.MissingFile);
                Completed?.Invoke(StoryCutsceneOutcome.MissingFile);
                return false;
            }

            EnsureOverlayUi();
            if (_skipButtonLabel != null)
                _skipButtonLabel.text = OpeningVideoCatalog.GetSkipButtonLabel(GameSettingsManager.CurrentLanguage);
            _onFinished = null;
            _onStoryCompleted = onCompleted;
            BeginPlayback(fullPath, hideHud, playVideoAudio: false);
            return true;
        }

        private void BeginPlayback(string fullPath, bool hideHud, bool playVideoAudio = false)
        {
            _isPlaying = true;
            AnyPlaying = true;
            _playVideoAudio = playVideoAudio;
            _reachedEnd = false;
            _errored = false;
            _prepareTimeout = 15f;
            _fadeIn = 0f;
            if (_screenImage != null) _screenImage.color = new Color(1f, 1f, 1f, 0f);
            if (hideHud) HideOtherCanvases();
            _savedCursorVisible = Cursor.visible;
            _savedCursorLock = Cursor.lockState;
            Cursor.visible = true;              // o botão PULAR precisa de cursor
            Cursor.lockState = CursorLockMode.None;
            _canvas.gameObject.SetActive(true);

            ConfigureVideoAudioRouting(playVideoAudio);

            _videoPlayer.source = VideoSource.Url;
            _videoPlayer.url = new Uri(fullPath).AbsoluteUri;
            _videoPlayer.Prepare();
        }

        private void ConfigureVideoAudioRouting(bool playVideoAudio)
        {
            if (_videoPlayer == null) return;
            if (playVideoAudio && _videoAudioSource != null)
            {
                _videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                _videoPlayer.controlledAudioTrackCount = 1;
                _videoPlayer.EnableAudioTrack(0, true);
                _videoPlayer.SetTargetAudioSource(0, _videoAudioSource);
                float vol = Mathf.Clamp01(Mathf.Max(GameSettingsManager.MusicVolume, GameSettingsManager.VoiceVolume));
                _videoAudioSource.volume = vol > 0.001f ? vol : 0.85f;
                if (GameAudioManager.Instance != null)
                {
                    GameAudioManager.Instance.SetBgmSuspended(true);
                    _suspendedBgmForVideo = true;
                }
            }
            else
            {
                _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
                RestoreBgmIfSuspended();
            }
        }

        private void RestoreBgmIfSuspended()
        {
            if (!_suspendedBgmForVideo) return;
            _suspendedBgmForVideo = false;
            GameAudioManager.Instance?.SetBgmSuspended(false);
        }

        private void HideOtherCanvases()
        {
            _hiddenCanvases.Clear();
            var all = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i];
                // Preserva o cursor celestial (sortingOrder >= 30000) para permitir clicar em PULAR
                if (c == null || !c.enabled || !c.isRootCanvas || c == _canvas || c.sortingOrder >= 30000) continue;
                c.enabled = false;
                _hiddenCanvases.Add(c);
            }
        }

        private void RestoreHudAndCursor()
        {
            for (int i = 0; i < _hiddenCanvases.Count; i++)
                if (_hiddenCanvases[i] != null) _hiddenCanvases[i].enabled = true;
            _hiddenCanvases.Clear();
            Cursor.visible = _savedCursorVisible;
            Cursor.lockState = _savedCursorLock;
        }

        public static string ResolveVideoAbsolutePath(string cueIdOrRelativePath)
        {
            bool isCenarioCEnding =
                string.IsNullOrWhiteSpace(cueIdOrRelativePath) ||
                string.Equals(cueIdOrRelativePath, Chapter01EndingCueId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cueIdOrRelativePath, Chapter01EndingCueIdLegacy, StringComparison.OrdinalIgnoreCase);

            bool isKoorFalls =
                string.Equals(cueIdOrRelativePath, Chapter01KoorFallsCueId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cueIdOrRelativePath, KharDunCenarioCBossDilemmaState.KoorFallsVideoCueId, StringComparison.OrdinalIgnoreCase);

            string rel = isCenarioCEnding
                ? Chapter01EndingVideoRelativePath
                : (isKoorFalls
                    ? Chapter01KoorFallsVideoRelativePath
                    : (cueIdOrRelativePath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)
                        ? cueIdOrRelativePath
                        : $"Videos/{cueIdOrRelativePath}.mp4"));

            return Path.Combine(Application.streamingAssetsPath, rel);
        }

        public bool TryPlayCutscene(string cueIdOrRelativePath, Action onFinished = null)
        {
            string fullPath = ResolveVideoAbsolutePath(cueIdOrRelativePath);
            if (!File.Exists(fullPath))
            {
                Debug.Log($"[CutsceneVideoOverlay] Vídeo '{fullPath}' ainda não instalado em StreamingAssets — prosseguindo sem bloquear.");
                onFinished?.Invoke();
                return false;
            }

            EnsureOverlayUi();
            if (_skipButtonLabel != null)
                _skipButtonLabel.text = OpeningVideoCatalog.GetSkipButtonLabel(GameSettingsManager.CurrentLanguage);
            _onFinished = onFinished;
            _onStoryCompleted = null;
            BeginPlayback(fullPath, hideHud: false, playVideoAudio: false);
            return true;
        }

        public void StopAndComplete()
        {
            if (!_isPlaying) return;
            _isPlaying = false;
            AnyPlaying = false;
            var outcome = _errored ? StoryCutsceneOutcome.PlaybackError
                : (_reachedEnd ? StoryCutsceneOutcome.Played : StoryCutsceneOutcome.Skipped);

            if (_videoPlayer != null && _videoPlayer.isPlaying)
                _videoPlayer.Stop();
            if (_videoAudioSource != null && _videoAudioSource.isPlaying)
                _videoAudioSource.Stop();
            RestoreBgmIfSuspended();
            if (_canvas != null)
                _canvas.gameObject.SetActive(false);
            RestoreHudAndCursor();

            var cb = _onFinished;
            _onFinished = null;
            var storyCb = _onStoryCompleted;
            _onStoryCompleted = null;
            cb?.Invoke();
            storyCb?.Invoke(outcome);
            Completed?.Invoke(outcome);
        }

        private void Update()
        {
            if (!_isPlaying) return;
            if (DesktopInputRouter.WasCancelOrSkipPressed())
            {
                StopAndComplete();
                return;
            }
            if (_videoPlayer != null && _videoPlayer.isPrepared && _fadeIn < 1f && _screenImage != null)
            {
                _fadeIn = Mathf.Min(1f, _fadeIn + Time.unscaledDeltaTime / VideoFadeInSeconds);
                _screenImage.color = new Color(1f, 1f, 1f, _fadeIn * _fadeIn * (3f - 2f * _fadeIn));
            }
            // Arquivo corrompido/codec ausente: o Prepare nunca termina — não prende o jogador
            if (_videoPlayer != null && !_videoPlayer.isPrepared)
            {
                _prepareTimeout -= Time.unscaledDeltaTime;
                if (_prepareTimeout <= 0f)
                {
                    Debug.LogWarning("[CutsceneVideoOverlay] Vídeo não ficou pronto a tempo — seguindo sem vídeo.");
                    _errored = true;
                    StopAndComplete();
                }
            }
        }

        private void OnDisable()
        {
            // Troca de cena no meio do vídeo: devolve HUD/cursor sem chamar callbacks de objetos que estão sumindo
            if (!_isPlaying) return;
            _isPlaying = false;
            AnyPlaying = false;
            RestoreBgmIfSuspended();
            RestoreHudAndCursor();
            _onFinished = null;
            _onStoryCompleted = null;
        }

        private void EnsureOverlayUi()
        {
            if (_canvas != null) return;

            var canvasGo = new GameObject("CutsceneVideoCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9990;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();

            var bgGo = new GameObject("BlackBackdrop");
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = Color.black;
            StretchFull(bgGo.GetComponent<RectTransform>());

            var screenGo = new GameObject("VideoRawImage");
            screenGo.transform.SetParent(canvasGo.transform, false);
            _screenImage = screenGo.AddComponent<RawImage>();
            _screenImage.color = Color.white;
            StretchFull(screenGo.GetComponent<RectTransform>());

            _renderTexture = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
            _screenImage.texture = _renderTexture;

            var audioGo = new GameObject("OpeningVideoAudio");
            audioGo.transform.SetParent(transform, false);
            _videoAudioSource = audioGo.AddComponent<AudioSource>();
            _videoAudioSource.playOnAwake = false;
            _videoAudioSource.loop = false;
            _videoAudioSource.spatialBlend = 0f;

            _videoPlayer = gameObject.AddComponent<VideoPlayer>();
            _videoPlayer.playOnAwake = false;
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            _videoPlayer.targetTexture = _renderTexture;
            // Por padrão desativado (cutscenes in-game mantêm a BGM do jogo); abertura ativa via ConfigureVideoAudioRouting(true).
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            _videoPlayer.prepareCompleted += vp =>
            {
                if (_playVideoAudio && vp.audioTrackCount == 0)
                    RestoreBgmIfSuspended();
                vp.Play();
            };
            _videoPlayer.loopPointReached += _ => { _reachedEnd = true; StopAndComplete(); };
            _videoPlayer.errorReceived += (_, msg) =>
            {
                Debug.LogWarning($"[CutsceneVideoOverlay] Erro de reprodução: {msg}");
                _errored = true;
                StopAndComplete();
            };

            // Botão PULAR (canto inferior direito): moldura neon cósmica (ciano + ouro), nada de caixa quadrada crua.
            var btnGo = new GameObject("BtnSkipCutscene");
            btnGo.transform.SetParent(canvasGo.transform, false);
            var btnRt = btnGo.AddComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 0f);
            btnRt.anchorMax = new Vector2(1f, 0f);
            btnRt.pivot = new Vector2(1f, 0f);
            btnRt.anchoredPosition = new Vector2(-32f, 28f);
            btnRt.sizeDelta = new Vector2(232f, 44f);
            var btnImg = btnGo.AddComponent<Image>();
            btnImg.color = new Color(0.03f, 0.04f, 0.10f, 0.72f);
            var glow = btnGo.AddComponent<Outline>();
            glow.effectColor = new Color(0.35f, 0.85f, 1f, 0.85f);
            glow.effectDistance = new Vector2(1.5f, -1.5f);
            var halo = btnGo.AddComponent<Shadow>();
            halo.effectColor = new Color(0.45f, 0.30f, 1f, 0.45f);
            halo.effectDistance = new Vector2(0f, -4f);
            var btn = btnGo.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.75f, 0.95f, 1f, 1f);
            cb.pressedColor = new Color(1f, 0.85f, 0.5f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(StopAndComplete);

            // filete dourado interno (moldura dupla)
            var inner = new GameObject("GoldInlay");
            inner.transform.SetParent(btnGo.transform, false);
            var innerRt = inner.AddComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero; innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(4f, 4f); innerRt.offsetMax = new Vector2(-4f, -4f);
            var innerImg = inner.AddComponent<Image>();
            innerImg.color = new Color(0f, 0f, 0f, 0f);
            innerImg.raycastTarget = false;
            var innerLine = inner.AddComponent<Outline>();
            innerLine.effectColor = new Color(1f, 0.78f, 0.36f, 0.55f);
            innerLine.effectDistance = new Vector2(1f, -1f);

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(btnGo.transform, false);
            var lbl = lblGo.AddComponent<Text>();
            _skipButtonLabel = lbl;
            lbl.text = "PULAR  \u203A\u203A  ESC";
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = new Color(1f, 0.90f, 0.62f);
            lbl.fontSize = 16;
            lbl.fontStyle = FontStyle.Bold;
            lbl.raycastTarget = false;
            lbl.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var lblGlow = lblGo.AddComponent<Shadow>();
            lblGlow.effectColor = new Color(1f, 0.55f, 0.15f, 0.6f);
            lblGlow.effectDistance = new Vector2(0f, -1.5f);
            StretchFull(lblGo.GetComponent<RectTransform>());
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            if (_isPlaying) AnyPlaying = false;
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
            }
        }
    }
}
