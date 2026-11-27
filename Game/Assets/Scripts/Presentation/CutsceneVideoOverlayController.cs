using System;
using System.IO;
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
        public const bool MuteVideoKeepGameBgm = true; // Som do vídeo removido: mantém sempre a trilha/som de fundo do próprio game!

        private Canvas _canvas;
        private RawImage _screenImage;
        private VideoPlayer _videoPlayer;
        private RenderTexture _renderTexture;
        private Action _onFinished;
        private bool _isPlaying;

        public bool IsPlaying => _isPlaying;

        public static string ResolveVideoAbsolutePath(string cueIdOrRelativePath)
        {
            bool isCenarioCEnding =
                string.IsNullOrWhiteSpace(cueIdOrRelativePath) ||
                string.Equals(cueIdOrRelativePath, Chapter01EndingCueId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cueIdOrRelativePath, Chapter01EndingCueIdLegacy, StringComparison.OrdinalIgnoreCase);

            string rel = isCenarioCEnding
                ? Chapter01EndingVideoRelativePath
                : (cueIdOrRelativePath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)
                    ? cueIdOrRelativePath
                    : $"Videos/{cueIdOrRelativePath}.mp4");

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
            _onFinished = onFinished;
            _isPlaying = true;
            _canvas.gameObject.SetActive(true);

            _videoPlayer.source = VideoSource.Url;
            _videoPlayer.url = new Uri(fullPath).AbsoluteUri;
            _videoPlayer.Prepare();
            return true;
        }

        public void StopAndComplete()
        {
            if (!_isPlaying) return;
            _isPlaying = false;

            if (_videoPlayer != null && _videoPlayer.isPlaying)
                _videoPlayer.Stop();
            if (_canvas != null)
                _canvas.gameObject.SetActive(false);

            var cb = _onFinished;
            _onFinished = null;
            cb?.Invoke();
        }

        private void Update()
        {
            if (!_isPlaying) return;
            if (DesktopInputRouter.WasCancelOrSkipPressed())
                StopAndComplete();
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

            _videoPlayer = gameObject.AddComponent<VideoPlayer>();
            _videoPlayer.playOnAwake = false;
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            _videoPlayer.targetTexture = _renderTexture;
            // Áudio do vídeo desativado permanentemente — mantém o som de fundo/música do próprio jogo tocando!
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            _videoPlayer.prepareCompleted += vp => vp.Play();
            _videoPlayer.loopPointReached += _ => StopAndComplete();
            _videoPlayer.errorReceived += (_, msg) =>
            {
                Debug.LogWarning($"[CutsceneVideoOverlay] Erro de reprodução: {msg}");
                StopAndComplete();
            };

            // Botão discreto de Pular / Continuar no canto inferior direito
            var btnGo = new GameObject("BtnSkipCutscene");
            btnGo.transform.SetParent(canvasGo.transform, false);
            var btnRt = btnGo.AddComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 0f);
            btnRt.anchorMax = new Vector2(1f, 0f);
            btnRt.pivot = new Vector2(1f, 0f);
            btnRt.anchoredPosition = new Vector2(-28f, 24f);
            btnRt.sizeDelta = new Vector2(260f, 44f);
            var btnImg = btnGo.AddComponent<Image>();
            btnImg.color = new Color(0.06f, 0.08f, 0.14f, 0.82f);
            var btn = btnGo.AddComponent<Button>();
            btn.onClick.AddListener(StopAndComplete);

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(btnGo.transform, false);
            var lbl = lblGo.AddComponent<Text>();
            lbl.text = "PULAR / CONTINUAR [ESC]";
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = new Color(0.95f, 0.88f, 0.62f);
            lbl.fontSize = 15;
            lbl.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
            }
        }
    }
}
