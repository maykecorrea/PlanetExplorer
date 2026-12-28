using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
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
        public const string Chapter01DwarfShipRepairCueId = "cenarioA_dwarf_ship_repair";
        public const string Chapter01DwarfShipRepairVideoRelativePath = "Videos/khardun_dwarf_ship_repair.mp4";
        public const string VaelMoraAureliaIntroVideoRelativePath = "Cutscenes/aurelia_solis_intro.mp4";
        /// <summary>Vídeo cinematográfico de saída da Nave-Mãe exibido após o loading sempre que o jogador escolhe ir para o Modo Nave (SpaceFlight3D).</summary>
        public const string SpaceFlightLaunchVideoRelativePath = "Videos/mothership_launch_space_flight.mp4";
        /// <summary>Vídeo de entrada do Ato I Cósmico: nossa nave chegando para proteger a Nave-Mãe sob ataque.</summary>
        public const string CosmicAct1IntroVideoRelativePath = "Videos/cosmic_act1_protect_mothership_intro.mp4";
        /// <summary>Vídeo de encerramento do Ato I Cósmico: vitória na defesa e atracagem na Nave-Mãe Planetária.</summary>
        public const string CosmicAct1VictoryDockingVideoRelativePath = "Videos/cosmic_act1_victory_docking.mp4";
        /// <summary>
        /// Padrão das cutscenes in-game (Koor Falls, etc.): o vídeo fica mudo e a BGM do jogo continua.
        /// Exceções com áudio nativo e BGM suspensa: abertura, conserto da nave e a derrota do Colosso.
        /// </summary>
        public const bool MuteVideoKeepGameBgm = true;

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
        private float _playbackElapsed;
        private float _stallTimer;
        private double _lastPlaybackTime;
        public const float PostPrepareStallTimeoutSeconds = 15f;
        private float _fadeIn; // 0 → 1: a imagem do vídeo entra suave sobre o fundo preto (sem corte seco)
        public const float VideoFadeInSeconds = 0.4f;
        private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
        private bool _savedCursorVisible;
        private CursorLockMode _savedCursorLock;
        private string _invulnerableOwnerId;
        private string InvulnerableOwnerId => _invulnerableOwnerId ??= $"cutscene-video-{Unity67IdCompat.LegacyInstanceId(this)}";

        public bool IsPlaying => _isPlaying;
        public string CurrentSkipButtonText => _skipButtonLabel != null ? _skipButtonLabel.text : string.Empty;

        /// <summary>Algum vídeo de cutscene em tela cheia está tocando (HUD, prompt flutuante e input do herói ficam travados).</summary>
        public static bool AnyPlaying { get; private set; }

        /// <summary>Disparado no instante em que o vídeo acaba, é pulado (Esc/botão), falha ou não existe.</summary>
        public event Action<StoryCutsceneOutcome> Completed;

        public static CutsceneVideoOverlayController EnsureGlobal()
        {
            var existing = FindFirstObjectByType<CutsceneVideoOverlayController>();
            if (existing != null) return existing;
            var go = new GameObject("CutsceneVideoOverlayController");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            return go.AddComponent<CutsceneVideoOverlayController>();
        }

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
        public bool TryPlayStoryCutscene(string relativePath, Action<StoryCutsceneOutcome> onCompleted, bool hideHud = true, bool playVideoAudio = false)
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
            BeginPlayback(fullPath, hideHud, playVideoAudio: playVideoAudio);
            return true;
        }

        private void BeginPlayback(string fullPath, bool hideHud, bool playVideoAudio = false)
        {
            _savedCursorVisible = Cursor.visible;
            _savedCursorLock = Cursor.lockState;
            _isPlaying = true;
            AnyPlaying = true;
            _playVideoAudio = playVideoAudio;
            _reachedEnd = false;
            _errored = false;
            _prepareTimeout = 15f;
            _playbackElapsed = 0f;
            _stallTimer = 0f;
            _lastPlaybackTime = -1.0;
            _fadeIn = 0f;
            try
            {
                InvulnerabilityGuard.SetActive(
                    InvulnerableOwnerId,
                    true,
                    InvulnerabilityReason.VideoCutscene,
                    persistAcrossScenes: gameObject.scene.name == "DontDestroyOnLoad");
                if (_screenImage != null) _screenImage.color = new Color(1f, 1f, 1f, 0f);
                if (hideHud) HideOtherCanvases();
                Cursor.visible = true;              // o botão PULAR precisa de cursor
                Cursor.lockState = CursorLockMode.None;
                _canvas.gameObject.SetActive(true);

                _videoPlayer.source = VideoSource.Url;
                _videoPlayer.url = new Uri(fullPath).AbsoluteUri;
                ConfigureVideoAudioRouting(playVideoAudio);
                _videoPlayer.Prepare();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CutsceneVideoOverlay] Falha ao iniciar vídeo '{fullPath}': {ex.Message}");
                _errored = true;
                StopAndComplete();
            }
        }

        private static float ResolveOpeningVideoVolume()
        {
            GameSettingsManager.EnsureLoaded();
            float configured = Mathf.Max(GameSettingsManager.MusicVolume, GameSettingsManager.VoiceVolume);
            return configured > 0.001f ? Mathf.Clamp01(configured) : 0.90f;
        }

        private void ConfigureVideoAudioRouting(bool playVideoAudio)
        {
            if (_videoPlayer == null) return;
            if (playVideoAudio)
            {
                // Garante AudioListener ativo/despausado e usa VideoAudioOutputMode.Direct (WMF nativo no Windows)
                // para evitar silêncio do bridge AudioSource/FMOD quando o URL muda antes do Prepare().
                GameAudioManager.EnsureGlobal();
                AudioListener.pause = false;

                _videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
                _videoPlayer.controlledAudioTrackCount = 1;
                _videoPlayer.EnableAudioTrack(0, true);
                _videoPlayer.SetDirectAudioMute(0, false);
                _videoPlayer.SetDirectAudioVolume(0, ResolveOpeningVideoVolume());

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

            bool isDwarfShipRepair =
                string.Equals(cueIdOrRelativePath, Chapter01DwarfShipRepairCueId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cueIdOrRelativePath, KharDunCenarioCBossDilemmaState.DwarfShipRepairVideoCueId, StringComparison.OrdinalIgnoreCase);

            string rel = isCenarioCEnding
                ? Chapter01EndingVideoRelativePath
                : (isKoorFalls
                    ? Chapter01KoorFallsVideoRelativePath
                    : (isDwarfShipRepair
                        ? Chapter01DwarfShipRepairVideoRelativePath
                        : (cueIdOrRelativePath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)
                            ? cueIdOrRelativePath
                            : $"Videos/{cueIdOrRelativePath}.mp4")));

            return Path.Combine(Application.streamingAssetsPath, rel);
        }

        public static bool IsChapter01BossVictoryVideo(string cueIdOrRelativePath)
        {
            if (string.IsNullOrWhiteSpace(cueIdOrRelativePath)) return false;
            string normalized = cueIdOrRelativePath.Replace('\\', '/');
            return string.Equals(cueIdOrRelativePath, Chapter01EndingCueId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(cueIdOrRelativePath, Chapter01EndingCueIdLegacy, StringComparison.OrdinalIgnoreCase)
                || string.Equals(cueIdOrRelativePath, KharDunCenarioCBossDilemmaState.TremorVideoCueId, StringComparison.OrdinalIgnoreCase)
                || normalized.EndsWith(Chapter01EndingVideoRelativePath, StringComparison.OrdinalIgnoreCase)
                || normalized.EndsWith("khardun_cenarioC_ending.mp4", StringComparison.OrdinalIgnoreCase);
        }

        public bool TryPlayCutscene(string cueIdOrRelativePath, Action onFinished = null, bool? playVideoAudio = null)
        {
            if (_isPlaying) return false;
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
            bool audio = playVideoAudio ?? IsChapter01BossVictoryVideo(cueIdOrRelativePath);
            BeginPlayback(fullPath, hideHud: false, playVideoAudio: audio);
            return true;
        }

        public void StopAndComplete()
        {
            if (!_isPlaying) return;
            _isPlaying = false;
            AnyPlaying = false;
            var outcome = _errored ? StoryCutsceneOutcome.PlaybackError
                : (_reachedEnd ? StoryCutsceneOutcome.Played : StoryCutsceneOutcome.Skipped);

            try
            {
                try
                {
                    if (_videoPlayer != null && _videoPlayer.isPlaying)
                        _videoPlayer.Stop();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CutsceneVideoOverlay] Erro ao parar VideoPlayer: {ex.Message}");
                }
                try
                {
                    if (_videoAudioSource != null && _videoAudioSource.isPlaying)
                        _videoAudioSource.Stop();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CutsceneVideoOverlay] Erro ao parar AudioSource: {ex.Message}");
                }
                try
                {
                    RestoreBgmIfSuspended();
                }
                finally
                {
                    if (_canvas != null)
                        _canvas.gameObject.SetActive(false);
                    RestoreHudAndCursor();
                }
            }
            finally
            {
                if (_invulnerableOwnerId != null)
                    InvulnerabilityGuard.Release(_invulnerableOwnerId);
            }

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
            if (_videoPlayer == null)
            {
                Debug.LogWarning("[CutsceneVideoOverlay] VideoPlayer ausente durante reprodução — seguindo sem vídeo.");
                _errored = true;
                StopAndComplete();
                return;
            }
            if (_videoPlayer.isPrepared && _fadeIn < 1f && _screenImage != null)
            {
                _fadeIn = Mathf.Min(1f, _fadeIn + Time.unscaledDeltaTime / VideoFadeInSeconds);
                _screenImage.color = new Color(1f, 1f, 1f, _fadeIn * _fadeIn * (3f - 2f * _fadeIn));
            }
            // Arquivo corrompido/codec ausente: o Prepare nunca termina — não prende o jogador
            if (!_videoPlayer.isPrepared)
            {
                _prepareTimeout -= Time.unscaledDeltaTime;
                if (_prepareTimeout <= 0f)
                {
                    Debug.LogWarning("[CutsceneVideoOverlay] Vídeo não ficou pronto a tempo — seguindo sem vídeo.");
                    _errored = true;
                    StopAndComplete();
                }
            }
            else
            {
                // Segurança pós-prepare baseada em progresso + duração real (sem teto fixo de 90s: abertura tem ~521s)
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.5f);
                _playbackElapsed += dt;
                double curTime = _videoPlayer.time;
                if (!double.IsNaN(curTime) && !double.IsInfinity(curTime) && Math.Abs(curTime - _lastPlaybackTime) > 0.01)
                {
                    _lastPlaybackTime = curTime;
                    _stallTimer = 0f;
                }
                else
                {
                    // Avança mesmo sem foco para evitar deadlock permanente (ex.: OnAct1VictoryVideoFinished nunca chamado).
                    _stallTimer += dt;
                }

                double len = _videoPlayer.length;
                bool validLen = !double.IsNaN(len) && !double.IsInfinity(len) && len > 0.1;
                bool exceededMax = validLen && _playbackElapsed >= Math.Max(len + 15.0, len * 1.25);
                if (exceededMax || _stallTimer >= PostPrepareStallTimeoutSeconds)
                {
                    bool nearEnd = validLen && !double.IsNaN(curTime) && !double.IsInfinity(curTime) && curTime >= len - 0.5;
                    Debug.LogWarning($"[CutsceneVideoOverlay] Timeout de segurança pós-prepare (elapsed={_playbackElapsed:0.0}s, stall={_stallTimer:0.0}s, time={curTime:0.0}s, len={len:0.0}s) — seguindo sem travar.");
                    if (nearEnd) _reachedEnd = true;
                    else _errored = true;
                    StopAndComplete();
                }
            }
        }

        private void OnDisable()
        {
            if (_invulnerableOwnerId != null)
                InvulnerabilityGuard.Release(_invulnerableOwnerId);
            // Troca de cena ou desativação no meio do vídeo: devolve HUD/cursor e conclui callback pendente
            // para evitar flags presas (ex.: IsAct1CutscenePlaying == true com HUD oculta).
            bool wasPlaying = _isPlaying;
            _isPlaying = false;
            if (wasPlaying)
            {
                AnyPlaying = false;
                try
                {
                    RestoreBgmIfSuspended();
                }
                finally
                {
                    RestoreHudAndCursor();
                }
            }
            _onFinished = null;
            if (_onStoryCompleted != null)
            {
                var cb = _onStoryCompleted;
                _onStoryCompleted = null;
                try
                {
                    cb?.Invoke(StoryCutsceneOutcome.PlaybackError);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CutsceneVideoOverlay] Erro ao invocar callback de história em OnDisable: {ex.Message}");
                }
            }
        }

        private void EnsureOverlayUi()
        {
            if (_canvas != null) return;

            var canvasGo = new GameObject("CutsceneVideoCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9990;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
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
                if (!_isPlaying) return;
                if (_playVideoAudio)
                {
                    if (vp.audioTrackCount > 0)
                    {
                        float vol = ResolveOpeningVideoVolume();
                        vp.SetDirectAudioMute(0, false);
                        vp.SetDirectAudioVolume(0, vol);
                        vp.Play();
                        // Reafirma mute/volume logo após Play() para o backend WMF no Windows
                        vp.SetDirectAudioMute(0, false);
                        vp.SetDirectAudioVolume(0, vol);
                        return;
                    }
                    else
                    {
                        RestoreBgmIfSuspended();
                    }
                }
                vp.Play();
            };
            _videoPlayer.loopPointReached += _ => { if (!_isPlaying) return; _reachedEnd = true; StopAndComplete(); };
            _videoPlayer.errorReceived += (_, msg) =>
            {
                if (!_isPlaying) return;
                Debug.LogWarning($"[CutsceneVideoOverlay] Erro de reprodução: {msg}");
                _errored = true;
                StopAndComplete();
            };

            // Botão PULAR discreto e sutil no canto SUPERIOR DIREITO (não tampa legendas nem o centro do vídeo).
            var btnGo = new GameObject("BtnSkipCutscene");
            btnGo.transform.SetParent(canvasGo.transform, false);
            var btnRt = btnGo.AddComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 1f);
            btnRt.anchorMax = new Vector2(1f, 1f);
            btnRt.pivot = new Vector2(1f, 1f);
            btnRt.anchoredPosition = new Vector2(-22f, -18f);
            btnRt.sizeDelta = new Vector2(134f, 30f);

            var btnGroup = btnGo.AddComponent<CanvasGroup>();
            btnGroup.alpha = 0.62f;

            var btnImg = btnGo.AddComponent<Image>();
            btnImg.color = new Color(0.04f, 0.06f, 0.11f, 0.50f);
            var hairline = btnGo.AddComponent<Outline>();
            hairline.effectColor = new Color(0.88f, 0.91f, 0.96f, 0.24f);
            hairline.effectDistance = new Vector2(0.8f, -0.8f);

            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 1f, 1f, 1f);
            cb.pressedColor = new Color(0.85f, 0.88f, 0.94f, 1f);
            cb.selectedColor = Color.white;
            btn.colors = cb;
            btn.onClick.AddListener(StopAndComplete);

            // Realce suave ao passar o mouse (permanece discreto durante o vídeo)
            var trigger = btnGo.AddComponent<EventTrigger>();
            var enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(_ =>
            {
                btnGroup.alpha = 0.96f;
                btnImg.color = new Color(0.08f, 0.11f, 0.19f, 0.78f);
                hairline.effectColor = new Color(0.95f, 0.86f, 0.62f, 0.55f);
            });
            var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ =>
            {
                btnGroup.alpha = 0.62f;
                btnImg.color = new Color(0.04f, 0.06f, 0.11f, 0.50f);
                hairline.effectColor = new Color(0.88f, 0.91f, 0.96f, 0.24f);
            });
            trigger.triggers.Add(enterEntry);
            trigger.triggers.Add(exitEntry);

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(btnGo.transform, false);
            var lbl = lblGo.AddComponent<Text>();
            _skipButtonLabel = lbl;
            lbl.text = "PULAR  \u203A\u203A  ESC";
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = new Color(0.92f, 0.94f, 0.98f, 0.92f);
            lbl.fontSize = 12;
            lbl.fontStyle = FontStyle.Bold;
            lbl.raycastTarget = false;
            lbl.font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            var lblShadow = lblGo.AddComponent<Shadow>();
            lblShadow.effectColor = new Color(0f, 0f, 0f, 0.80f);
            lblShadow.effectDistance = new Vector2(0f, -1f);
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
            _isPlaying = false;
            if (_invulnerableOwnerId != null)
                InvulnerabilityGuard.Release(_invulnerableOwnerId);
            if (_videoPlayer != null && _videoPlayer.targetTexture == _renderTexture)
                _videoPlayer.targetTexture = null;
            if (_screenImage != null && _screenImage.texture == _renderTexture)
                _screenImage.texture = null;
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
            _onFinished = null;
            if (_onStoryCompleted != null)
            {
                var cb = _onStoryCompleted;
                _onStoryCompleted = null;
                try
                {
                    cb?.Invoke(StoryCutsceneOutcome.PlaybackError);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CutsceneVideoOverlay] Erro ao invocar callback de história em OnDestroy: {ex.Message}");
                }
            }
        }
    }
}
