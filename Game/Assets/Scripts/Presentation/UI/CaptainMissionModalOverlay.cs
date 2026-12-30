using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal AAA unificado de conclusao / falha de missao espacial e conversa interativa
    /// com o Capitao Alden Vance (Ponte da Nave-Mae ANU).
    /// Vive em <c>DontDestroyOnLoad</c> com <see cref="SortingOrder"/> 9992 (abaixo de
    /// <see cref="SpaceDeathModalOverlay.SortingOrder"/> = 9993), sem pausar o relogio do mundo,
    /// com relocalizacao ao vivo nos 7 idiomas (BR/PT/EN/FR/AL/CH/AR), zero emojis e zero bordas duplas.
    /// </summary>
    public sealed class CaptainMissionModalOverlay : MonoBehaviour
    {
        public const string LayerName = "CaptainMissionModalLayer";
        public const int SortingOrder = 9992;
        public const string InputGateOwner = "captain-mission-modal";

        private const string StyleSheetResource = "UI/CaptainMissionModal";
        private const string FrameResource = "Textures/UI/Tutorial/frame_tut_modal_clean_9s";

        private const string IconCloseResource = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";
        private const string IconCheckResource = "Textures/UI/Tutorial/icon_tut_check_ok";
        private const string IconDockResource = "Textures/UI/SpaceCombat/Icons/icon_space_docking";
        private const string IconLaunchResource = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string IconRetryResource = "Textures/UI/Skills/tec_cycle_reset";
        private const string IconRadarResource = "Textures/UI/SpaceCombat/Icons/icon_space_radar_scan";
        private const string IconFactionAnuResource = "Textures/UI/SpaceCombat/Icons/icon_faction_anu";
        private const string IconWarningResource = "Textures/UI/Icons/icon_ui_warning_overload";
        private const string IconTargetLockResource = "Textures/UI/SpaceCombat/Icons/icon_space_target_lock";
        private const string IconProtectResource = "Textures/UI/SpaceCombat/Icons/icon_orbit_posture_protect";
        private const string IconDurationResource = "Textures/UI/Icons/icon_ui_orbit_spin";
        private const string IconShipCapitalResource = "Textures/UI/SpaceCombat/Icons/icon_ship_class_capital";
        private const string IconMetalsResource = "Textures/UI/Items/res_metals";
        private const string IconMineralsResource = "Textures/UI/Items/res_minerals";
        private const string IconOrganicResource = "Textures/UI/Items/res_organic";

        private const float TypewriterCharsPerSec = 68f;
        private const float KeyboardGraceSeconds = 0.50f;
        private const float StepInputCooldownSeconds = 0.16f;
        private const float PortraitBobAmplitudePx = 3.5f;
        private const float FrameSliceInsetPx = 10.5f;
        private const float FrameCornerClearPx = 30.0f;
        private const int CloseDestroyDelayMs = 210;
        private const int VoiceBarCount = 9;
        private const int AmbientParticleCount = 34;

        // Paleta oficial Navy / Ivory / Champagne-Gold / Tactical-Cyan
        private static readonly Color CosmicNavy = new Color(0f, 0f, 0f, 1f);        // #000000
        private static readonly Color Ivory = new Color(0.9490f, 0.9373f, 0.9020f, 1f);             // #f2efe6
        private static readonly Color ChampagneGold = new Color(0.8784f, 0.7725f, 0.5333f, 1f);     // #e0c588
        private static readonly Color TacticalCyan = new Color(0.2863f, 0.8706f, 0.9725f, 1f);      // #49def8
        private static readonly Color VictoryMint = new Color(0.3020f, 0.9020f, 0.7098f, 1f);       // #4de6b5
        private static readonly Color DefeatCoral = new Color(1.0000f, 0.4314f, 0.3843f, 1f);       // #ff6e62
        private static readonly Color BrightWhite = new Color(0.96f, 0.98f, 1.0f, 1f);

        private static CaptainMissionModalOverlay _instance;

        private struct DustMote
        {
            public float X;
            public float Y;
            public float SpeedY;
            public float DriftX;
            public float Phase;
            public float Size;
            public byte Tone;
        }

        private readonly DustMote[] _particles = new DustMote[AmbientParticleCount];
        private readonly Dictionary<string, Texture2D> _texCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly VisualElement[] _voiceBars = new VisualElement[VoiceBarCount];
        private readonly List<VisualElement> _stepPips = new List<VisualElement>(4);

        private UIDocument _doc;
        private PanelSettings _panelSettings;

        private VisualElement _root;
        private VisualElement _scrim;
        private VisualElement _backdropFx;
        private VisualElement _particlesFx;
        private VisualElement _card;
        private VisualElement _cardRimFx;
        private VisualElement _portraitHaloFx;
        private VisualElement _portraitAstrolabeFx;
        private Image _portraitImg;
        private VisualElement _dividerFx;
        private VisualElement _statusPill;
        private Image _statusPillIcon;
        private Label _kickerLbl;
        private Label _actCodeLbl;
        private Label _titleLbl;
        private Label _radioBadgeLbl;
        private Label _captainNameLbl;
        private Label _captainRoleLbl;
        private VisualElement _dialogueBox;
        private Label _dialogueSpeakerLbl;
        private VisualElement _pipsHost;
        private Label _lineCounterLbl;
        private Label _dialogueTextLbl;
        private Label _dialogueHintLbl;
        private VisualElement _telemetryRow;
        private Label _rewardsHeaderLbl;
        private VisualElement _rewardsRow;
        private Label _replayNoteLbl;
        private VisualElement _unlockBar;
        private Label _unlockKickerLbl;
        private Label _unlockNamesLbl;
        private VisualElement _nextBar;
        private Label _nextKickerLbl;
        private Label _nextTextLbl;
        private VisualElement _actionsRow;
        private Button _closeIconBtn;

        private IVisualElementScheduledItem _enterSchedule;
        private IVisualElementScheduledItem _animSchedule;
        private IVisualElementScheduledItem _closeSchedule;
        private IVisualElementScheduledItem _portraitSwapSchedule;

        private readonly Action _stepAnimDelegate;
        private readonly Action _finishCloseDelegate;

        private CosmicMissionCompletionEvent _event;
        private CaptainDialogueLine[] _lines = Array.Empty<CaptainDialogueLine>();
        private CaptainExpressionKind _shownExpression = CaptainExpressionKind.Idle;
        private bool _hasShownExpression;
        private int _lineIndex;
        private float _typedChars;
        private string _fullLineText = string.Empty;

        private Action _onBoardMothership;
        private Action _onNextAct;
        private Action _onClose;
        private Action _onRetry;
        private Action _onFlyToMothership;
        private Action _onAbortOnClose;
        private bool _closeCallbackInvoked;
        private bool _actionChosen;
        private bool _settingsSubscribed;
        private bool _ownsInputGate;
        private bool _isDestroying;
        private bool _ambientInitialized;

        private GameLanguage _activeLanguage = GameLanguage.BR;
        private float _openTime;
        private float _lastStepInputTime;
        private float _animTime;
        private float _lastAnimRealtime;

        public static bool IsAnyOpen => _instance != null && _instance.IsOpen;

        public bool IsOpen { get; private set; }

        public CaptainMissionModalOverlay()
        {
            _stepAnimDelegate = StepAmbientAnimation;
            _finishCloseDelegate = TeardownUiAfterClose;
        }

        public static CaptainMissionModalOverlay EnsureInstance()
        {
            if (_instance != null)
                return _instance;

            var existing = FindFirstObjectByType<CaptainMissionModalOverlay>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            var go = new GameObject("CaptainMissionModal_UIDoc");
            if (Application.isPlaying)
                DontDestroyOnLoad(go);
            go.SetActive(false);

            var doc = go.AddComponent<UIDocument>();
            var ctrl = go.AddComponent<CaptainMissionModalOverlay>();
            ctrl._doc = doc;
            ctrl.InitPanelSettings();

            _instance = ctrl;
            go.SetActive(true);
            return _instance;
        }

        public void Open(
            CosmicMissionCompletionEvent evt,
            Action onBoardMothership,
            Action onNextAct,
            Action onClose,
            Action onRetry = null,
            Action onFlyToMothership = null,
            Action onAbortOnClose = null)
        {
            if (evt == null)
                return;

            EnsureInstance();
            PauseScheduledItems();
            TeardownUiVisualTree();

            _event = evt;
            _lines = Array.Empty<CaptainDialogueLine>();
            _onBoardMothership = onBoardMothership;
            _onNextAct = onNextAct;
            _onClose = onClose;
            _onRetry = onRetry;
            _onFlyToMothership = onFlyToMothership;
            _onAbortOnClose = onAbortOnClose;
            _closeCallbackInvoked = false;
            _actionChosen = false;
            _lineIndex = 0;
            _typedChars = 0f;
            _hasShownExpression = false;
            _activeLanguage = LocalizationCatalog.ActiveLanguage;

            RebuildDialogueLines(_activeLanguage);
            BuildUi();

            IsOpen = true;
            _openTime = Time.realtimeSinceStartup;
            _lastStepInputTime = _openTime;
            _lastAnimRealtime = _openTime;
            _animTime = 0f;

            ApplyStaticLocalizedContent(_activeLanguage);
            ShowDialogueLine(0, instantType: false);

            _scrim.style.display = DisplayStyle.Flex;
            _root.AddToClassList("pd-cm-root--entering");
            _scrim.AddToClassList("pd-cm-scrim--entering");
            _card.AddToClassList("pd-cm-card--entering");

            UpdateResponsiveClasses(_root.resolvedStyle.width, _root.resolvedStyle.height);

            _enterSchedule = _scrim.schedule.Execute(ClearEnteringClasses).StartingIn(20);
            _animSchedule = _scrim.schedule.Execute(_stepAnimDelegate).Every(33);

            SubscribeSettings();
            UIInputBlocker.SetModalOpen(InputGateOwner, true);
            _ownsInputGate = true;
            GameCursorTheme.SetUiPointerRequired(InputGateOwner, true);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiOpenModal, 0.80f);
        }

        public void Close()
        {
            if (!IsOpen)
                return;

            IsOpen = false;
            ReleaseGatesAndListeners();
            PauseScheduledItems();

            Action closeCb = null;
            Action abortCb = null;
            if (!_closeCallbackInvoked)
            {
                _closeCallbackInvoked = true;
                closeCb = _onClose;
                if (!_actionChosen)
                    abortCb = _onAbortOnClose;
            }

            _onBoardMothership = null;
            _onNextAct = null;
            _onClose = null;
            _onRetry = null;
            _onFlyToMothership = null;
            _onAbortOnClose = null;

            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.72f);

            if (Application.isPlaying && gameObject.activeInHierarchy && _root != null && !_isDestroying)
            {
                _root.pickingMode = PickingMode.Ignore;
                if (_scrim != null) _scrim.pickingMode = PickingMode.Ignore;
                if (_card != null) _card.pickingMode = PickingMode.Ignore;
                if (_closeIconBtn != null) _closeIconBtn.SetEnabled(false);

                _root.AddToClassList("pd-cm-root--closing");
                _scrim?.AddToClassList("pd-cm-scrim--closing");
                _card?.AddToClassList("pd-cm-card--closing");

                _closeSchedule = _root.schedule.Execute(_finishCloseDelegate).StartingIn(CloseDestroyDelayMs);
            }
            else
            {
                TeardownUiVisualTree();
            }

            closeCb?.Invoke();
            abortCb?.Invoke();
        }

        private void Awake()
        {
            if (_instance == null)
                _instance = this;
            if (_doc == null)
                _doc = GetComponent<UIDocument>();
            if (!_ambientInitialized)
                InitAmbientParticles();
        }

        private void Update()
        {
            if (!IsOpen)
                return;

            GameLanguage liveLang = LocalizationCatalog.ActiveLanguage;
            if (liveLang != _activeLanguage)
                ApplyLiveLanguageSwitch(liveLang);

            var kb = Keyboard.current;
            if (kb == null)
                return;

            float now = Time.realtimeSinceStartup;
            if (now - _openTime < KeyboardGraceSeconds)
                return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (now - _lastStepInputTime < StepInputCooldownSeconds)
                return;

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            {
                _lastStepInputTime = now;
                HandleAdvanceOrPrimaryAction();
            }
        }

        private void OnDisable()
        {
            if (!IsOpen)
                return;

            IsOpen = false;
            ReleaseGatesAndListeners();
            PauseScheduledItems();
            _onBoardMothership = null;
            _onNextAct = null;
            _onClose = null;
            _onRetry = null;
            _onFlyToMothership = null;
            _onAbortOnClose = null;
        }

        private void OnDestroy()
        {
            _isDestroying = true;
            if (IsOpen)
            {
                IsOpen = false;
                ReleaseGatesAndListeners();
            }
            PauseScheduledItems();
            TeardownUiVisualTree();

            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }

            _onBoardMothership = null;
            _onNextAct = null;
            _onClose = null;
            _onRetry = null;
            _onFlyToMothership = null;
            _onAbortOnClose = null;
            _event = null;
            _lines = Array.Empty<CaptainDialogueLine>();
            _texCache.Clear();

            if (_instance == this)
                _instance = null;
        }

        private void InitPanelSettings()
        {
            if (_doc == null)
                return;

            var shared = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = shared != null
                ? Instantiate(shared)
                : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var theme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (theme != null)
                    _panelSettings.themeStyleSheet = theme;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = SortingOrder;
            _doc.panelSettings = _panelSettings;
        }

        private void InitAmbientParticles()
        {
            _ambientInitialized = true;
            var rng = new System.Random(284619);
            for (int i = 0; i < AmbientParticleCount; i++)
            {
                double r = rng.NextDouble();
                byte tone = r < 0.42 ? (byte)0 : (r < 0.78 ? (byte)1 : (byte)2);
                _particles[i] = new DustMote
                {
                    X = (float)rng.NextDouble(),
                    Y = (float)rng.NextDouble(),
                    SpeedY = 0.010f + (float)rng.NextDouble() * 0.028f,
                    DriftX = 0.005f + (float)rng.NextDouble() * 0.014f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    Size = 0.9f + (float)rng.NextDouble() * 1.45f,
                    Tone = tone
                };
            }
        }

        private void BuildUi()
        {
            UguiEventSystemBootstrap.Ensure();
            if (!_ambientInitialized)
                InitAmbientParticles();
            if (_doc == null)
                _doc = GetComponent<UIDocument>();
            if (_panelSettings == null)
                InitPanelSettings();

            _root = _doc.rootVisualElement;
            _root.Clear();
            _root.pickingMode = PickingMode.Position;
            _root.RemoveFromClassList("pd-cm-root--entering");
            _root.RemoveFromClassList("pd-cm-root--closing");
            _root.AddToClassList(CosmicThemeApplier.SkipClass);
            _root.AddToClassList(SolidTextBackdrop.SkipClass);
            _root.AddToClassList("pd-cm-root");

            var uss = Resources.Load<StyleSheet>(StyleSheetResource);
            if (uss != null && !_root.styleSheets.Contains(uss))
                _root.styleSheets.Add(uss);

            _root.RegisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
            _root.RegisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
            _root.RegisterCallback<DetachFromPanelEvent>(HandleRootDetached);
            UIInputBlocker.RegisterPanelRoot(_root);

            _scrim = new VisualElement { name = LayerName, pickingMode = PickingMode.Position };
            _scrim.AddToClassList("pd-cm-scrim");
            _scrim.style.display = DisplayStyle.None;
            _root.Add(_scrim);

            // Halo cosmico suave e particulas flutuantes atras do card
            _backdropFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _backdropFx.AddToClassList("pd-cm-backdrop-fx");
            _backdropFx.generateVisualContent += PaintBackdropAura;
            _scrim.Add(_backdropFx);

            _particlesFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _particlesFx.AddToClassList("pd-cm-particles-fx");
            _particlesFx.generateVisualContent += PaintParticles;
            _scrim.Add(_particlesFx);

            // Card principal 9-slice limpo (sem borda CSS dupla)
            _card = new VisualElement { name = "CaptainMissionCard", pickingMode = PickingMode.Position };
            _card.AddToClassList("pd-cm-card");
            _card.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            var frameTex = LoadTex(FrameResource);
            if (frameTex != null)
            {
                _card.style.backgroundImage = new StyleBackground(frameTex);
                _card.style.unitySliceLeft = 64;
                _card.style.unitySliceRight = 64;
                _card.style.unitySliceTop = 64;
                _card.style.unitySliceBottom = 64;
                _card.style.unitySliceScale = 0.45f;
            }
            _scrim.Add(_card);

            _cardRimFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _cardRimFx.AddToClassList("pd-cm-card-rim-fx");
            _cardRimFx.generateVisualContent += PaintCardRimGlow;
            _card.Add(_cardRimFx);

            // Grade principal duas colunas
            var layout = new VisualElement { pickingMode = PickingMode.Position };
            layout.AddToClassList("pd-cm-layout");
            _card.Add(layout);

            BuildLeftPortraitColumn(layout);
            BuildRightContentColumn(layout);

            // Botao [X] PNG real no canto superior direito
            _closeIconBtn = new Button(Close)
            {
                name = "CaptainMissionCloseBtn",
                text = string.Empty,
                focusable = false,
                pickingMode = PickingMode.Position
            };
            _closeIconBtn.AddToClassList("pd-cm-close-btn");
            UIInputBlocker.AllowFreeCursorModifierClicks(_closeIconBtn);
            var closeTex = LoadTex(IconCloseResource);
            if (closeTex != null)
            {
                var closeIcon = new Image
                {
                    image = closeTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                closeIcon.AddToClassList("pd-cm-close-icon");
                _closeIconBtn.Add(closeIcon);
            }
            _card.Add(_closeIconBtn);
        }

        private void BuildLeftPortraitColumn(VisualElement parent)
        {
            var left = new VisualElement { name = "CaptainPortraitColumn", pickingMode = PickingMode.Ignore };
            left.AddToClassList("pd-cm-left");
            parent.Add(left);

            var stage = new VisualElement { name = "CaptainPortraitStage", pickingMode = PickingMode.Ignore };
            stage.AddToClassList("pd-cm-portrait-stage");
            left.Add(stage);

            _portraitHaloFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _portraitHaloFx.AddToClassList("pd-cm-portrait-halo-fx");
            _portraitHaloFx.generateVisualContent += PaintPortraitHalo;
            stage.Add(_portraitHaloFx);

            _portraitAstrolabeFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _portraitAstrolabeFx.AddToClassList("pd-cm-portrait-astrolabe-fx");
            _portraitAstrolabeFx.generateVisualContent += PaintPortraitAstrolabe;
            stage.Add(_portraitAstrolabeFx);

            _portraitImg = new Image
            {
                name = "CaptainPortraitImage",
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            _portraitImg.AddToClassList("pd-cm-portrait-img");
            stage.RegisterCallback<GeometryChangedEvent>(evt => FitPortraitImageToStage(evt.newRect.width, evt.newRect.height));
            stage.Add(_portraitImg);

            // Equalizador animado de transmissao (9 barras)
            var eqStrip = new VisualElement { name = "CaptainVoiceEqualizer", pickingMode = PickingMode.Ignore };
            eqStrip.AddToClassList("pd-cm-eq-strip");
            for (int i = 0; i < VoiceBarCount; i++)
            {
                var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.AddToClassList("pd-cm-eq-bar");
                _voiceBars[i] = bar;
                eqStrip.Add(bar);
            }
            left.Add(eqStrip);

            // Plaqueta de patente e funcao
            var nameplate = new VisualElement { name = "CaptainNameplate", pickingMode = PickingMode.Ignore };
            nameplate.AddToClassList("pd-cm-nameplate");
            left.Add(nameplate);

            var badgeRow = new VisualElement { pickingMode = PickingMode.Ignore };
            badgeRow.AddToClassList("pd-cm-radio-badge-row");
            var radarTex = LoadTex(IconRadarResource);
            if (radarTex != null)
            {
                var bIcon = new Image
                {
                    image = radarTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                bIcon.AddToClassList("pd-cm-radio-badge-icon");
                badgeRow.Add(bIcon);
            }
            _radioBadgeLbl = CreatePreLocalizedLabel("pd-cm-radio-badge-text");
            badgeRow.Add(_radioBadgeLbl);
            nameplate.Add(badgeRow);

            _captainNameLbl = CreatePreLocalizedLabel("pd-cm-captain-name");
            _captainNameLbl.style.textShadow = CosmicUi.Glow(ChampagneGold, 6f, 0.42f);
            nameplate.Add(_captainNameLbl);

            _captainRoleLbl = CreatePreLocalizedLabel("pd-cm-captain-role");
            nameplate.Add(_captainRoleLbl);
        }

        private void BuildRightContentColumn(VisualElement parent)
        {
            var right = new VisualElement { name = "CaptainContentColumn", pickingMode = PickingMode.Position };
            right.AddToClassList("pd-cm-right");
            parent.Add(right);

            // 1. Cabecalho
            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.AddToClassList("pd-cm-header");
            right.Add(header);

            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("pd-cm-kicker-row");
            header.Add(kickerRow);

            _statusPill = new VisualElement { name = "CaptainStatusPill", pickingMode = PickingMode.Ignore };
            _statusPill.AddToClassList("pd-cm-status-pill");
            _statusPillIcon = new Image
            {
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            _statusPillIcon.AddToClassList("pd-cm-status-pill-icon");
            _statusPill.Add(_statusPillIcon);
            _kickerLbl = CreatePreLocalizedLabel("pd-cm-kicker");
            _statusPill.Add(_kickerLbl);
            kickerRow.Add(_statusPill);

            _actCodeLbl = CreatePreLocalizedLabel("pd-cm-act-code");
            kickerRow.Add(_actCodeLbl);

            _titleLbl = CreatePreLocalizedLabel("pd-cm-title");
            _titleLbl.name = "CaptainMissionTitle";
            header.Add(_titleLbl);

            _dividerFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _dividerFx.AddToClassList("pd-cm-divider-fx");
            _dividerFx.generateVisualContent += PaintHeaderDivider;
            header.Add(_dividerFx);

            // 2. Caixa de dialogo interativa (click-to-skip-typing / avancar)
            _dialogueBox = new VisualElement { name = "CaptainDialogueBox", pickingMode = PickingMode.Position };
            _dialogueBox.AddToClassList("pd-cm-dialogue-box");
            _dialogueBox.RegisterCallback<ClickEvent>(HandleDialogueBoxClicked);
            right.Add(_dialogueBox);

            var metaRow = new VisualElement { pickingMode = PickingMode.Ignore };
            metaRow.AddToClassList("pd-cm-dialogue-meta");
            _dialogueBox.Add(metaRow);

            _dialogueSpeakerLbl = CreatePreLocalizedLabel("pd-cm-dialogue-speaker");
            metaRow.Add(_dialogueSpeakerLbl);

            var counterRow = new VisualElement { pickingMode = PickingMode.Position };
            counterRow.AddToClassList("pd-cm-counter-row");
            metaRow.Add(counterRow);

            _pipsHost = new VisualElement { pickingMode = PickingMode.Position };
            _pipsHost.style.flexDirection = FlexDirection.Row;
            _pipsHost.style.alignItems = Align.Center;
            counterRow.Add(_pipsHost);

            _lineCounterLbl = CreatePreLocalizedLabel("pd-cm-line-counter");
            counterRow.Add(_lineCounterLbl);

            _dialogueTextLbl = CreatePreLocalizedLabel("pd-cm-dialogue-text");
            _dialogueBox.Add(_dialogueTextLbl);

            _dialogueHintLbl = CreatePreLocalizedLabel("pd-cm-dialogue-hint");
            _dialogueBox.Add(_dialogueHintLbl);

            // 3. Scroll de telemetria, recompensas, naves desbloqueadas e proximo destino
            var scroll = new ScrollView(ScrollViewMode.Vertical) { pickingMode = PickingMode.Position };
            scroll.AddToClassList("pd-cm-summary-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            right.Add(scroll);

            _telemetryRow = new VisualElement { name = "CaptainTelemetryRow", pickingMode = PickingMode.Ignore };
            _telemetryRow.AddToClassList("pd-cm-telemetry-row");
            scroll.Add(_telemetryRow);

            _rewardsHeaderLbl = CreatePreLocalizedLabel("pd-cm-section-kicker");
            scroll.Add(_rewardsHeaderLbl);

            _rewardsRow = new VisualElement { name = "CaptainRewardsRow", pickingMode = PickingMode.Ignore };
            _rewardsRow.AddToClassList("pd-cm-rewards-row");
            scroll.Add(_rewardsRow);

            _replayNoteLbl = CreatePreLocalizedLabel("pd-cm-replay-note");
            scroll.Add(_replayNoteLbl);

            _unlockBar = new VisualElement { name = "CaptainUnlockedShipsBar", pickingMode = PickingMode.Ignore };
            _unlockBar.AddToClassList("pd-cm-unlock-bar");
            var shipTex = LoadTex(IconShipCapitalResource);
            if (shipTex != null)
            {
                var uIcon = new Image
                {
                    image = shipTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                uIcon.AddToClassList("pd-cm-unlock-icon");
                _unlockBar.Add(uIcon);
            }
            var unlockCol = new VisualElement { pickingMode = PickingMode.Ignore };
            unlockCol.AddToClassList("pd-cm-unlock-col");
            _unlockKickerLbl = CreatePreLocalizedLabel("pd-cm-unlock-kicker");
            _unlockNamesLbl = CreatePreLocalizedLabel("pd-cm-unlock-names");
            unlockCol.Add(_unlockKickerLbl);
            unlockCol.Add(_unlockNamesLbl);
            _unlockBar.Add(unlockCol);
            scroll.Add(_unlockBar);

            _nextBar = new VisualElement { name = "CaptainNextDestinationBar", pickingMode = PickingMode.Ignore };
            _nextBar.AddToClassList("pd-cm-next-bar");
            var nextTex = LoadTex(IconRadarResource);
            if (nextTex != null)
            {
                var nIcon = new Image
                {
                    image = nextTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                nIcon.AddToClassList("pd-cm-next-icon");
                _nextBar.Add(nIcon);
            }
            var nextCol = new VisualElement { pickingMode = PickingMode.Ignore };
            nextCol.AddToClassList("pd-cm-next-col");
            _nextKickerLbl = CreatePreLocalizedLabel("pd-cm-next-kicker");
            _nextTextLbl = CreatePreLocalizedLabel("pd-cm-next-text");
            nextCol.Add(_nextKickerLbl);
            nextCol.Add(_nextTextLbl);
            _nextBar.Add(nextCol);
            scroll.Add(_nextBar);

            // 4. Botoes de acao
            _actionsRow = new VisualElement { name = "CaptainActionsRow", pickingMode = PickingMode.Position };
            _actionsRow.AddToClassList("pd-cm-actions");
            right.Add(_actionsRow);
        }

        private void RebuildDialogueLines(GameLanguage lang)
        {
            string code = ToLangCode(lang);
            if (_event == null)
            {
                _lines = Array.Empty<CaptainDialogueLine>();
                return;
            }

            if (_event.CaptainDialogue != null && _event.CaptainDialogue.Length > 0 && lang == _activeLanguage && _lines.Length == 0)
            {
                _lines = _event.CaptainDialogue;
                return;
            }

            bool unlockedMotherShip = (_event.ActNumber == 1 && _event.IsVictory)
                || HasUnlockedShip(_event, "ship_anu_ark_planetary");
            _lines = CaptainAldenVanceCatalog.BuildMissionCompleteDialogue(
                _event.ActNumber,
                _event.IsVictory,
                _event.PlayerKills,
                _event.RequiredPlayerKills,
                _event.EnemiesDestroyed,
                _event.ObjectiveIntegrity01,
                unlockedMotherShip,
                code);
        }

        private void ApplyLiveLanguageSwitch(GameLanguage newLang)
        {
            bool wasTypingComplete = _typedChars >= _fullLineText.Length;
            _activeLanguage = newLang;
            RebuildDialogueLines(newLang);
            ApplyStaticLocalizedContent(newLang);

            int clamped = Mathf.Clamp(_lineIndex, 0, Math.Max(0, _lines.Length - 1));
            ShowDialogueLine(clamped, instantType: wasTypingComplete);
        }

        private void ApplyStaticLocalizedContent(GameLanguage lang)
        {
            if (_event == null)
                return;

            string code = ToLangCode(lang);
            bool isVictory = _event.IsVictory;

            if (_radioBadgeLbl != null)
                _radioBadgeLbl.text = CaptainAldenVanceCatalog.ResolveUiLabel("radio_badge", code);
            if (_captainNameLbl != null)
                _captainNameLbl.text = CaptainAldenVanceCatalog.ResolveDisplayName(code);
            if (_captainRoleLbl != null)
                _captainRoleLbl.text = CaptainAldenVanceCatalog.ResolveRoleSubtitle(code);

            if (_statusPill != null)
            {
                _statusPill.EnableInClassList("pd-cm-status-pill--victory", isVictory);
                _statusPill.EnableInClassList("pd-cm-status-pill--defeat", !isVictory);
            }
            if (_statusPillIcon != null)
            {
                var pTex = LoadTex(isVictory ? IconFactionAnuResource : IconWarningResource);
                _statusPillIcon.image = pTex;
                _statusPillIcon.style.display = pTex != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_kickerLbl != null)
            {
                _kickerLbl.text = CaptainAldenVanceCatalog.ResolveUiLabel(
                    isVictory ? "mission_complete" : "mission_failed",
                    code);
                _kickerLbl.EnableInClassList("pd-cm-kicker--defeat", !isVictory);
            }

            if (_actCodeLbl != null)
            {
                string actCode = !string.IsNullOrWhiteSpace(_event.CodeLabel)
                    ? LocalizationCatalog.TranslateText(_event.CodeLabel, lang)
                    : ResolveActFallbackCode(_event.ActNumber, code);
                _actCodeLbl.text = actCode;
            }

            if (_titleLbl != null)
            {
                string title = ResolveActTitle(_event, lang);
                _titleLbl.text = title;
                _titleLbl.style.textShadow = CosmicUi.Glow(
                    isVictory ? ChampagneGold : DefeatCoral,
                    7f,
                    0.46f);
            }

            UpdateDialogueHint(code);

            BuildTelemetryChips(code);
            BuildRewardChips(code);
            BuildUnlockedShipsBar(code);
            BuildNextDestinationBar(code);
            RebuildStepPips();
            RebuildActionButtons(code);
        }

        private void BuildTelemetryChips(string langCode)
        {
            if (_telemetryRow == null || _event == null)
                return;

            _telemetryRow.Clear();

            string killsLabel = CaptainAldenVanceCatalog.ResolveUiLabel("kills_label", langCode);
            string killsValue = _event.RequiredPlayerKills > 0
                ? $"{_event.PlayerKills}/{_event.RequiredPlayerKills}"
                : _event.EnemiesDestroyed.ToString();
            AddTelemetryChip(
                IconTargetLockResource,
                killsLabel,
                killsValue,
                _event.IsVictory ? "pd-cm-telemetry-chip--gold" : "pd-cm-telemetry-chip--defeat");

            string integrityLabel = CaptainAldenVanceCatalog.ResolveUiLabel("integrity_label", langCode);
            int integrityPct = Mathf.RoundToInt(Mathf.Clamp01(_event.ObjectiveIntegrity01) * 100f);
            AddTelemetryChip(
                IconProtectResource,
                integrityLabel,
                $"{integrityPct}%",
                integrityPct >= 50 ? string.Empty : "pd-cm-telemetry-chip--defeat");

            if (_event.DurationSeconds > 0.1f)
            {
                string durationLabel = CaptainAldenVanceCatalog.ResolveUiLabel("duration_label", langCode);
                AddTelemetryChip(
                    IconDurationResource,
                    durationLabel,
                    FormatDuration(_event.DurationSeconds),
                    string.Empty);
            }
        }

        private void AddTelemetryChip(string iconResource, string label, string value, string modifierClass)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("pd-cm-telemetry-chip");
            if (!string.IsNullOrEmpty(modifierClass))
                chip.AddToClassList(modifierClass);

            var tex = LoadTex(iconResource);
            if (tex != null)
            {
                var icon = new Image
                {
                    image = tex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                icon.AddToClassList("pd-cm-telemetry-icon");
                chip.Add(icon);
            }

            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.AddToClassList("pd-cm-telemetry-col");

            var lbl = CreatePreLocalizedLabel("pd-cm-telemetry-label");
            lbl.text = label;
            var val = CreatePreLocalizedLabel("pd-cm-telemetry-val");
            val.text = value;
            col.Add(lbl);
            col.Add(val);
            chip.Add(col);

            _telemetryRow.Add(chip);
        }

        private void BuildRewardChips(string langCode)
        {
            if (_rewardsRow == null || _event == null)
                return;

            _rewardsRow.Clear();

            bool anyReward = _event.RewardSovereigns > 0
                || _event.RewardMetals > 0
                || _event.RewardMinerals > 0
                || _event.RewardOrganic > 0
                || _event.RewardCrystalDust > 0;

            if (_rewardsHeaderLbl != null)
            {
                _rewardsHeaderLbl.text = CaptainAldenVanceCatalog.ResolveUiLabel("rewards_header", langCode);
                _rewardsHeaderLbl.style.display = (_event.IsVictory || anyReward) ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_event.RewardSovereigns > 0)
                AddRewardChip(CosmicTheme.IconSovereignCoin3D, $"+{_event.RewardSovereigns:N0} SOB", isCyan: false);
            if (_event.RewardMetals > 0)
                AddRewardChip(IconMetalsResource, $"+{_event.RewardMetals:N0} {ResolveMaterialShort("metals", langCode)}", isCyan: false);
            if (_event.RewardMinerals > 0)
                AddRewardChip(IconMineralsResource, $"+{_event.RewardMinerals:N0} {ResolveMaterialShort("minerals", langCode)}", isCyan: true);
            if (_event.RewardOrganic > 0)
                AddRewardChip(IconOrganicResource, $"+{_event.RewardOrganic:N0} {ResolveMaterialShort("organic", langCode)}", isCyan: true);
            if (_event.RewardCrystalDust > 0)
                AddRewardChip(CosmicTheme.IconCrystalDust, $"+{_event.RewardCrystalDust:N0} {ResolveMaterialShort("dust", langCode)}", isCyan: true, isOpaqueMedallion: true);

            _rewardsRow.style.display = anyReward ? DisplayStyle.Flex : DisplayStyle.None;

            if (_replayNoteLbl != null)
            {
                bool showReplay = _event.IsVictory && !_event.FirstTimeClear && !anyReward;
                _replayNoteLbl.text = showReplay
                    ? CaptainAldenVanceCatalog.ResolveUiLabel("replay_note", langCode)
                    : string.Empty;
                _replayNoteLbl.style.display = showReplay ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void AddRewardChip(string iconResource, string text, bool isCyan, bool isOpaqueMedallion = false)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("pd-cm-reward-chip");
            if (isCyan)
                chip.AddToClassList("pd-cm-reward-chip--cyan");

            if (isOpaqueMedallion)
            {
                var medal = CosmicUi.ResourceIcon(iconResource, 18f, TacticalCyan);
                medal.style.marginRight = 7f;
                chip.Add(medal);
            }
            else
            {
                var tex = LoadTex(iconResource);
                if (tex != null)
                {
                    var icon = new Image
                    {
                        image = tex,
                        scaleMode = ScaleMode.ScaleToFit,
                        pickingMode = PickingMode.Ignore
                    };
                    icon.AddToClassList("pd-cm-reward-icon");
                    chip.Add(icon);
                }
            }

            var lbl = CreatePreLocalizedLabel("pd-cm-reward-val");
            lbl.text = text;
            chip.Add(lbl);
            _rewardsRow.Add(chip);
        }

        private void BuildUnlockedShipsBar(string langCode)
        {
            if (_unlockBar == null || _event == null)
                return;

            bool hasShips = _event.UnlockedShipIds != null && _event.UnlockedShipIds.Length > 0;
            _unlockBar.style.display = hasShips ? DisplayStyle.Flex : DisplayStyle.None;
            if (!hasShips)
                return;

            if (_unlockKickerLbl != null)
                _unlockKickerLbl.text = CaptainAldenVanceCatalog.ResolveUiLabel("unlocked_ships", langCode);

            if (_unlockNamesLbl != null)
            {
                bool useEn = !LocalizationCatalog.IsPortuguese(_activeLanguage);
                var names = new List<string>(_event.UnlockedShipIds.Length);
                for (int i = 0; i < _event.UnlockedShipIds.Length; i++)
                {
                    string shipId = _event.UnlockedShipIds[i];
                    if (string.IsNullOrWhiteSpace(shipId))
                        continue;

                    var def = PlayableShipCatalog.TryGetExact(shipId);
                    if (def != null)
                    {
                        string rawName = useEn && !string.IsNullOrEmpty(def.NameEn) ? def.NameEn : def.NamePt;
                        if (_activeLanguage != GameLanguage.BR && _activeLanguage != GameLanguage.PT && _activeLanguage != GameLanguage.EN)
                            rawName = LocalizationCatalog.TranslateText(def.NamePt ?? rawName, _activeLanguage);
                        names.Add(rawName);
                    }
                    else
                    {
                        names.Add(shipId);
                    }
                }
                _unlockNamesLbl.text = string.Join("  /  ", names);
            }
        }

        private void BuildNextDestinationBar(string langCode)
        {
            if (_nextBar == null || _event == null)
                return;

            bool hasDest = !string.IsNullOrWhiteSpace(_event.NextDestinationLabel);
            _nextBar.style.display = hasDest ? DisplayStyle.Flex : DisplayStyle.None;
            if (!hasDest)
                return;

            if (_nextKickerLbl != null)
                _nextKickerLbl.text = CaptainAldenVanceCatalog.ResolveUiLabel("next_objective", langCode);
            if (_nextTextLbl != null)
                _nextTextLbl.text = LocalizationCatalog.TranslateText(_event.NextDestinationLabel, _activeLanguage);
        }

        private void RebuildStepPips()
        {
            if (_pipsHost == null)
                return;

            _pipsHost.Clear();
            _stepPips.Clear();

            for (int i = 0; i < _lines.Length; i++)
            {
                int capturedIndex = i;
                var pip = new VisualElement { pickingMode = PickingMode.Position };
                pip.AddToClassList("pd-cm-step-pip");
                pip.RegisterCallback<ClickEvent>(e =>
                {
                    e.StopPropagation();
                    ShowDialogueLine(capturedIndex, instantType: false);
                });
                _stepPips.Add(pip);
                _pipsHost.Add(pip);
            }

            UpdateStepPipsAndCounter();
        }

        private void UpdateStepPipsAndCounter()
        {
            int count = _lines.Length;
            bool isDefeat = _event != null && !_event.IsVictory;

            for (int i = 0; i < _stepPips.Count; i++)
            {
                var pip = _stepPips[i];
                bool isActive = i == _lineIndex;
                bool isDone = i < _lineIndex;
                pip.EnableInClassList("pd-cm-step-pip--done", isDone);
                pip.EnableInClassList("pd-cm-step-pip--active", isActive && !isDefeat);
                pip.EnableInClassList("pd-cm-step-pip--active-defeat", isActive && isDefeat);
            }

            if (_lineCounterLbl != null)
                _lineCounterLbl.text = count > 0 ? $"{_lineIndex + 1} / {count}" : string.Empty;
        }

        private void ShowDialogueLine(int index, bool instantType)
        {
            if (_lines == null || _lines.Length == 0)
            {
                _lineIndex = 0;
                _fullLineText = string.Empty;
                _typedChars = 0f;
                if (_dialogueTextLbl != null) _dialogueTextLbl.text = string.Empty;
                UpdateStepPipsAndCounter();
                ApplyPortraitExpression(CaptainExpressionKind.Idle);
                UpdateDialogueHint(ToLangCode(_activeLanguage));
                RebuildActionButtons(ToLangCode(_activeLanguage));
                return;
            }

            _lineIndex = Mathf.Clamp(index, 0, _lines.Length - 1);
            var line = _lines[_lineIndex];
            string langCode = ToLangCode(_activeLanguage);

            _fullLineText = line != null && line.Text != null ? line.Text : string.Empty;
            _typedChars = instantType ? _fullLineText.Length : 0f;

            if (_dialogueTextLbl != null)
                _dialogueTextLbl.text = instantType ? _fullLineText : string.Empty;

            bool isDefeat = _event != null && !_event.IsVictory;
            bool isProud = line != null && line.Expression == CaptainExpressionKind.Proud;

            if (_dialogueSpeakerLbl != null)
            {
                string sp = line != null && !string.IsNullOrWhiteSpace(line.SpeakerName)
                    ? line.SpeakerName
                    : CaptainAldenVanceCatalog.ResolveDisplayName(langCode);
                _dialogueSpeakerLbl.text = sp;
                _dialogueSpeakerLbl.EnableInClassList("pd-cm-dialogue-speaker--defeat", isDefeat);
                _dialogueSpeakerLbl.EnableInClassList("pd-cm-dialogue-speaker--proud", !isDefeat && isProud);
            }

            if (_dialogueBox != null)
            {
                _dialogueBox.EnableInClassList("pd-cm-dialogue-box--defeat", isDefeat);
                _dialogueBox.EnableInClassList("pd-cm-dialogue-box--proud", !isDefeat && isProud);
            }

            ApplyPortraitExpression(line != null ? line.Expression : CaptainExpressionKind.Idle);
            UpdateStepPipsAndCounter();
            UpdateDialogueHint(langCode);
            RebuildActionButtons(langCode);
        }

        private void ApplyPortraitExpression(CaptainExpressionKind expression)
        {
            if (_portraitImg == null)
                return;

            string resPath = CaptainAldenVanceCatalog.ResolvePortraitResource(expression);
            var tex = LoadTex(resPath);
            if (tex == null)
                tex = LoadTex(CaptainAldenVanceCatalog.PortraitIdleResource);

            bool changed = _hasShownExpression && _shownExpression != expression;
            _shownExpression = expression;
            _hasShownExpression = true;

            _portraitImg.image = tex;
            FitPortraitImageToStage();

            if (changed)
            {
                _portraitImg.AddToClassList("pd-cm-portrait-img--swap");
                if (_portraitSwapSchedule != null)
                {
                    _portraitSwapSchedule.Pause();
                    _portraitSwapSchedule = null;
                }
                _portraitSwapSchedule = _portraitImg.schedule.Execute(() =>
                {
                    _portraitSwapSchedule = null;
                    _portraitImg?.RemoveFromClassList("pd-cm-portrait-img--swap");
                }).StartingIn(45);
            }
            else
            {
                _portraitImg.RemoveFromClassList("pd-cm-portrait-img--swap");
            }
        }

        private void FitPortraitImageToStage()
        {
            if (_portraitImg == null || _portraitImg.parent == null)
                return;
            Rect r = _portraitImg.parent.contentRect;
            FitPortraitImageToStage(r.width, r.height);
        }

        private void FitPortraitImageToStage(float stageW, float stageH)
        {
            if (_portraitImg == null || _portraitImg.image == null)
                return;
            if (!(stageW > 8f) || !(stageH > 8f))
                return;

            Texture tex = _portraitImg.image;
            if (tex.width <= 0 || tex.height <= 0)
                return;

            const float sideInset = 4f;
            const float topInset = 10f;
            const float bottomOverflow = 4f;

            float availW = Mathf.Max(1f, stageW - sideInset * 2f);
            float availH = Mathf.Max(1f, stageH - topInset + bottomOverflow);
            float aspect = (float)tex.width / tex.height;
            float fitW = availH * aspect;
            float drawH = fitW > availW ? (availW / aspect) : availH;
            float drawW = drawH * aspect;

            _portraitImg.style.position = Position.Absolute;
            _portraitImg.style.top = new StyleLength(StyleKeyword.Auto);
            _portraitImg.style.bottom = -bottomOverflow;
            _portraitImg.style.left = (stageW - drawW) * 0.5f;
            _portraitImg.style.right = new StyleLength(StyleKeyword.Auto);
            _portraitImg.style.width = drawW;
            _portraitImg.style.height = drawH;
            _portraitImg.style.marginTop = new StyleLength(StyleKeyword.Auto);
        }

        private void UpdateDialogueHint(string langCode)
        {
            if (_dialogueHintLbl == null)
                return;

            bool onFinalLine = _lines == null || _lines.Length <= 1 || _lineIndex >= _lines.Length - 1;
            if (!onFinalLine)
            {
                _dialogueHintLbl.text = CaptainAldenVanceCatalog.ResolveUiLabel("hint_enter", langCode);
                return;
            }

            string actionLabel = _onRetry != null && _event != null && !_event.IsVictory
                ? ResolveRetryButtonLabel(langCode)
                : (_onBoardMothership != null
                    ? CaptainAldenVanceCatalog.ResolveUiLabel("btn_board_mothership", langCode)
                    : (_onFlyToMothership != null
                        ? ResolveFlyToButtonLabel(langCode)
                        : (_onNextAct != null
                            ? CaptainAldenVanceCatalog.ResolveUiLabel("btn_next_act", langCode)
                            : CaptainAldenVanceCatalog.ResolveUiLabel("btn_finish", langCode))));
            _dialogueHintLbl.text = ResolveConfirmHintPrefix(langCode) + actionLabel;
        }

        private static string ResolveRetryButtonLabel(string langCode)
        {
            switch (langCode)
            {
                case "EN": return "RETRY MISSION";
                case "FR": return "REJOUER";
                case "AL": return "WIEDERHOLEN";
                case "CH": return "重新挑战";
                case "AR": return "إعادة المحاولة";
                default: return "TENTAR NOVAMENTE";
            }
        }

        private static string ResolveFlyToButtonLabel(string langCode)
        {
            switch (langCode)
            {
                case "EN": return "FLY TO MOTHERSHIP";
                case "FR": return "VOLER VERS VAISSEAU-MÈRE";
                case "AL": return "ZUM MUTTERSCHIFF FLIEGEN";
                case "CH": return "飞往母舰";
                case "AR": return "الطيران إلى السفينة الأم";
                default: return "VOAR ATÉ A NAVE-MÃE";
            }
        }

        private static string ResolveActFallbackCode(int actNumber, string langCode)
        {
            switch (langCode)
            {
                case "EN": return $"ACT {actNumber}";
                case "FR": return $"ACTE {actNumber}";
                case "AL": return $"AKT {actNumber}";
                case "CH": return $"第{actNumber}幕";
                case "AR": return $"الفصل {actNumber}";
                default: return $"ATO {actNumber}";
            }
        }

        private static string ResolveConfirmHintPrefix(string langCode)
        {
            switch (langCode)
            {
                case "BR":
                case "PT":
                    return "[ENTER] / [ESPAÇO] ";
                case "FR":
                    return "[ENTRÉE] / [ESPACE] ";
                case "AL":
                    return "[ENTER] / [LEERTASTE] ";
                case "CH":
                    return "[ENTER] / [空格] ";
                default:
                    return "[ENTER] / [SPACE] ";
            }
        }

        private void RebuildActionButtons(string langCode)
        {
            if (_actionsRow == null)
                return;

            _actionsRow.Clear();

            bool onFinalLine = _lines.Length <= 1 || _lineIndex >= _lines.Length - 1;

            if (!onFinalLine)
            {
                AddActionButton(
                    "CaptainBtnFinishEarly",
                    CaptainAldenVanceCatalog.ResolveUiLabel("btn_finish", langCode),
                    IconCloseResource,
                    "pd-cm-btn-slate",
                    darkInk: false,
                    Close);

                AddActionButton(
                    "CaptainBtnContinue",
                    CaptainAldenVanceCatalog.ResolveUiLabel("btn_continue", langCode),
                    IconCheckResource,
                    "pd-cm-btn-gold",
                    darkInk: true,
                    HandleAdvanceOrPrimaryAction);
                return;
            }

            // Linha final: oferece FECHAR, TENTAR NOVAMENTE (se derrota), VOAR ATE A NAVE-MAE, PROXIMO ATO e ENTRAR NA NAVE-MAE
            bool hasRetry = _onRetry != null;
            bool hasFlyTo = _onFlyToMothership != null;
            bool hasBoard = _onBoardMothership != null;
            bool hasNext = _onNextAct != null;
            bool anyAction = hasRetry || hasFlyTo || hasBoard || hasNext;

            AddActionButton(
                "CaptainBtnClose",
                CaptainAldenVanceCatalog.ResolveUiLabel("btn_finish", langCode),
                anyAction ? IconCloseResource : IconCheckResource,
                anyAction ? "pd-cm-btn-slate" : "pd-cm-btn-gold",
                darkInk: !anyAction,
                Close);

            if (hasRetry)
            {
                bool retryIsPrimary = _event != null && !_event.IsVictory;
                AddActionButton(
                    "CaptainBtnRetry",
                    ResolveRetryButtonLabel(langCode),
                    IconRetryResource,
                    retryIsPrimary ? "pd-cm-btn-gold" : "pd-cm-btn-cyan",
                    darkInk: retryIsPrimary,
                    TriggerRetry);
            }

            if (hasFlyTo)
            {
                AddActionButton(
                    "CaptainBtnFlyToMothership",
                    ResolveFlyToButtonLabel(langCode),
                    IconRadarResource,
                    "pd-cm-btn-cyan",
                    darkInk: false,
                    TriggerFlyToMothership);
            }

            if (hasNext)
            {
                AddActionButton(
                    "CaptainBtnNextAct",
                    CaptainAldenVanceCatalog.ResolveUiLabel("btn_next_act", langCode),
                    IconLaunchResource,
                    hasBoard ? "pd-cm-btn-cyan" : "pd-cm-btn-gold",
                    darkInk: !hasBoard,
                    TriggerNextAct);
            }

            if (hasBoard)
            {
                AddActionButton(
                    "CaptainBtnBoardMothership",
                    CaptainAldenVanceCatalog.ResolveUiLabel("btn_board_mothership", langCode),
                    IconDockResource,
                    "pd-cm-btn-gold",
                    darkInk: true,
                    TriggerBoardMothership);
            }
        }

        private void AddActionButton(
            string name,
            string label,
            string iconResource,
            string styleClass,
            bool darkInk,
            Action onClick)
        {
            var btn = new Button(onClick)
            {
                name = name,
                text = string.Empty,
                focusable = false,
                pickingMode = PickingMode.Position
            };
            btn.AddToClassList("pd-cm-btn");
            btn.AddToClassList(styleClass);
            UIInputBlocker.AllowFreeCursorModifierClicks(btn);

            var tex = LoadTex(iconResource);
            if (tex != null)
            {
                var icon = new Image
                {
                    image = tex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                icon.AddToClassList("pd-cm-btn-icon");
                if (darkInk)
                    icon.tintColor = new Color(0.06f, 0.10f, 0.18f, 1f);
                btn.Add(icon);
            }

            var lbl = CreatePreLocalizedLabel("pd-cm-btn-label");
            lbl.text = label;
            if (darkInk)
                lbl.AddToClassList("pd-cm-btn-label--dark");
            btn.Add(lbl);

            _actionsRow.Add(btn);
        }

        private void HandleDialogueBoxClicked(ClickEvent evt)
        {
            evt.StopPropagation();
            if (!IsOpen)
                return;

            if (_typedChars < _fullLineText.Length)
            {
                _typedChars = _fullLineText.Length;
                if (_dialogueTextLbl != null)
                    _dialogueTextLbl.text = _fullLineText;
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.45f);
                return;
            }

            if (_lineIndex < _lines.Length - 1)
            {
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.62f);
                ShowDialogueLine(_lineIndex + 1, instantType: false);
            }
        }

        private void HandleAdvanceOrPrimaryAction()
        {
            if (!IsOpen)
                return;

            if (_typedChars < _fullLineText.Length)
            {
                _typedChars = _fullLineText.Length;
                if (_dialogueTextLbl != null)
                    _dialogueTextLbl.text = _fullLineText;
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.45f);
                return;
            }

            if (_lineIndex < _lines.Length - 1)
            {
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.65f);
                ShowDialogueLine(_lineIndex + 1, instantType: false);
                return;
            }

            if (_onRetry != null && _event != null && !_event.IsVictory)
                TriggerRetry();
            else if (_onBoardMothership != null)
                TriggerBoardMothership();
            else if (_onFlyToMothership != null)
                TriggerFlyToMothership();
            else if (_onNextAct != null)
                TriggerNextAct();
            else
                Close();
        }

        private void TriggerRetry()
        {
            if (!IsOpen)
                return;
            _actionChosen = true;
            var cb = _onRetry;
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.85f);
            Close();
            cb?.Invoke();
        }

        private void TriggerFlyToMothership()
        {
            if (!IsOpen)
                return;
            _actionChosen = true;
            var cb = _onFlyToMothership;
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.85f);
            Close();
            cb?.Invoke();
        }

        private void TriggerBoardMothership()
        {
            if (!IsOpen)
                return;
            _actionChosen = true;
            var cb = _onBoardMothership;
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.85f);
            Close();
            cb?.Invoke();
        }

        private void TriggerNextAct()
        {
            if (!IsOpen)
                return;
            _actionChosen = true;
            var cb = _onNextAct;
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.85f);
            Close();
            cb?.Invoke();
        }

        private void StepAmbientAnimation()
        {
            if (!IsOpen || _scrim == null)
                return;

            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Clamp(now - _lastAnimRealtime, 0f, 0.08f);
            _lastAnimRealtime = now;
            _animTime += dt;

            // Efeito maquina de escrever suave (68 chars/s)
            bool speaking = _typedChars < _fullLineText.Length;
            if (speaking)
            {
                int prevLen = Mathf.FloorToInt(_typedChars);
                _typedChars = Mathf.Min(_fullLineText.Length, _typedChars + TypewriterCharsPerSec * dt);
                int newLen = Mathf.FloorToInt(_typedChars);
                if (newLen != prevLen && _dialogueTextLbl != null)
                    _dialogueTextLbl.text = _fullLineText.Substring(0, newLen);
            }

            // Respiracao sutil do retrato (0..+3.5px mantem o torso atras da plaqueta sem folga!)
            if (_portraitImg != null)
            {
                float bobY = (0.5f + 0.5f * Mathf.Sin(_animTime * 1.55f)) * PortraitBobAmplitudePx;
                _portraitImg.style.translate = new Translate(0f, bobY);
            }

            // Equalizador animado de 9 barras
            bool isDefeat = _event != null && !_event.IsVictory;
            Color activeBar = isDefeat ? DefeatCoral : TacticalCyan;
            Color idleBar = new Color(ChampagneGold.r, ChampagneGold.g, ChampagneGold.b, 0.52f);
            for (int i = 0; i < _voiceBars.Length; i++)
            {
                var bar = _voiceBars[i];
                if (bar == null)
                    continue;
                float centerWeight = 1f - Mathf.Abs(i - 4f) / 4.8f;
                float amp = speaking
                    ? (4.0f + (16.5f * centerWeight) * (0.28f + 0.72f * Mathf.Abs(Mathf.Sin(_animTime * (7.2f + i * 1.65f) + i * 0.95f))))
                    : (3.0f + (4.2f * centerWeight) * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(_animTime * 2.0f + i * 0.65f))));
                bar.style.height = amp;
                bar.style.backgroundColor = speaking ? activeBar : idleBar;
            }

            // Movimento zero-GC das particulas
            for (int i = 0; i < AmbientParticleCount; i++)
            {
                _particles[i].Y -= _particles[i].SpeedY * dt;
                if (_particles[i].Y < -0.04f)
                    _particles[i].Y += 1.08f;
            }

            _particlesFx?.MarkDirtyRepaint();
            _portraitHaloFx?.MarkDirtyRepaint();
            _portraitAstrolabeFx?.MarkDirtyRepaint();
            _cardRimFx?.MarkDirtyRepaint();
            _dividerFx?.MarkDirtyRepaint();
        }

        private void PaintBackdropAura(MeshGenerationContext mgc)
        {
            float w = _backdropFx.contentRect.width;
            float h = _backdropFx.contentRect.height;
            if (w <= 4f || h <= 4f)
                return;

            var p = mgc.painter2D;
            bool isVictory = _event == null || _event.IsVictory;
            Color leftGlow = isVictory ? TacticalCyan : DefeatCoral;
            Color rightGlow = isVictory ? ChampagneGold : CosmicNavy;
            float minDim = Mathf.Min(w, h);

            FillSoftRadialDisc(p, new Vector2(w * 0.28f, h * 0.48f), minDim * 0.56f, leftGlow, 0.085f, 26);
            if (isVictory)
                FillSoftRadialDisc(p, new Vector2(w * 0.72f, h * 0.44f), minDim * 0.50f, rightGlow, 0.060f, 24);
        }

        private void PaintParticles(MeshGenerationContext mgc)
        {
            float w = _particlesFx.contentRect.width;
            float h = _particlesFx.contentRect.height;
            if (w <= 4f || h <= 4f)
                return;

            var p = mgc.painter2D;
            bool isVictory = _event == null || _event.IsVictory;
            for (int i = 0; i < AmbientParticleCount; i++)
            {
                ref readonly var m = ref _particles[i];
                float sway = Mathf.Sin(_animTime * 0.85f + m.Phase) * m.DriftX;
                Vector2 pos = new Vector2((m.X + sway) * w, m.Y * h);
                float twinkle = 0.38f + 0.62f * Mathf.Sin(_animTime * 2.1f + m.Phase * 1.4f);
                float fade = Mathf.Clamp01(m.Y * 4.5f) * Mathf.Clamp01((1f - m.Y) * 4.0f);
                float alpha = twinkle * fade;
                if (alpha <= 0.01f)
                    continue;

                Color c = m.Tone == 0
                    ? (isVictory ? TacticalCyan : DefeatCoral)
                    : (m.Tone == 1 ? ChampagneGold : Ivory);

                p.fillColor = new Color(c.r, c.g, c.b, alpha * 0.09f);
                p.BeginPath();
                p.Arc(pos, m.Size * 3.6f, 0f, 360f);
                p.Fill();

                p.fillColor = new Color(c.r, c.g, c.b, alpha * 0.65f);
                p.BeginPath();
                p.Arc(pos, m.Size * 0.85f, 0f, 360f);
                p.Fill();
            }
        }

        private void PaintPortraitHalo(MeshGenerationContext mgc)
        {
            float w = _portraitHaloFx.contentRect.width;
            float h = _portraitHaloFx.contentRect.height;
            if (w <= 4f || h <= 4f)
                return;

            var p = mgc.painter2D;
            bool isVictory = _event == null || _event.IsVictory;
            float pulse = 0.82f + 0.18f * Mathf.Sin(_animTime * 1.5f);
            float baseR = Mathf.Min(w, h) * 0.56f;
            Vector2 center = new Vector2(w * 0.50f, h * 0.44f);

            // Halo radial suave multi-camada (zero disco duro)
            FillSoftRadialDisc(p, center, baseR * 1.25f, isVictory ? TacticalCyan : DefeatCoral, 0.135f * pulse, 28);
            FillSoftRadialDisc(p, center + new Vector2(0f, -baseR * 0.12f), baseR * 0.82f, ChampagneGold, 0.095f * pulse, 24);
        }

        private void PaintPortraitAstrolabe(MeshGenerationContext mgc)
        {
            float w = _portraitAstrolabeFx.contentRect.width;
            float h = _portraitAstrolabeFx.contentRect.height;
            if (w <= 8f || h <= 8f)
                return;

            var p = mgc.painter2D;
            bool isVictory = _event == null || _event.IsVictory;
            Color accent = isVictory ? TacticalCyan : DefeatCoral;
            float pulse = 0.72f + 0.28f * Mathf.Sin(_animTime * 1.7f);
            Vector2 c = new Vector2(w * 0.50f, h * 0.44f);
            float rOuter = Mathf.Min(w, h) * 0.43f;
            float rInner = rOuter * 0.80f;
            float rotOuter = _animTime * 5.2f;
            float rotInner = -_animTime * 8.4f;

            // Anel externo sutil com graduacoes de ponte
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.20f * pulse);
            p.lineWidth = 1.15f;
            p.BeginPath();
            p.Arc(c, rOuter, 0f, 360f);
            p.Stroke();

            p.strokeColor = new Color(ChampagneGold.r, ChampagneGold.g, ChampagneGold.b, 0.28f * pulse);
            p.lineWidth = 0.9f;
            for (int i = 0; i < 24; i++)
            {
                float a = (rotOuter + i * 15f) * Mathf.Deg2Rad;
                bool major = (i % 6) == 0;
                float len = major ? 7.5f : 3.5f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                p.BeginPath();
                p.MoveTo(c + dir * (rOuter - len));
                p.LineTo(c + dir * (rOuter + 2.0f));
                p.Stroke();
            }

            // Arcos internos contra-rotativos
            p.strokeColor = new Color(ChampagneGold.r, ChampagneGold.g, ChampagneGold.b, 0.22f * pulse);
            p.lineWidth = 1.2f;
            for (int i = 0; i < 4; i++)
            {
                float start = rotInner + i * 90f + 16f;
                p.BeginPath();
                p.Arc(c, rInner, start, start + 58f);
                p.Stroke();
            }

            // 4 pequenos marcadores orbitais
            for (int i = 0; i < 4; i++)
            {
                float a = (rotOuter * 1.2f + i * 90f) * Mathf.Deg2Rad;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rOuter;
                p.fillColor = new Color(Ivory.r, Ivory.g, Ivory.b, 0.62f * pulse);
                p.BeginPath();
                p.Arc(pt, 2.0f, 0f, 360f);
                p.Fill();
            }
        }

        private void PaintCardRimGlow(MeshGenerationContext mgc)
        {
            float w = _cardRimFx.contentRect.width;
            float h = _cardRimFx.contentRect.height;
            if (w <= 120f || h <= 120f)
                return;

            var p = mgc.painter2D;
            bool isVictory = _event == null || _event.IsVictory;
            Color accent = isVictory ? TacticalCyan : DefeatCoral;
            float pulse = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(_animTime * 1.9f));

            float x0 = FrameCornerClearPx;
            float x1 = w - FrameCornerClearPx;
            float span = x1 - x0;
            if (span <= 100f)
                return;

            float sparkLen = Mathf.Min(110f, span * 0.20f);
            float uTop = Mathf.Repeat(_animTime * 0.13f, 1f);
            float uBot = 1f - uTop;

            float topC = x0 + uTop * span;
            p.strokeColor = new Color(BrightWhite.r, BrightWhite.g, BrightWhite.b, 0.34f * Mathf.Sin(uTop * Mathf.PI) * pulse);
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.MoveTo(new Vector2(Mathf.Max(x0, topC - sparkLen * 0.5f), FrameSliceInsetPx));
            p.LineTo(new Vector2(Mathf.Min(x1, topC + sparkLen * 0.5f), FrameSliceInsetPx));
            p.Stroke();

            float botC = x0 + uBot * span;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.38f * Mathf.Sin(uBot * Mathf.PI) * pulse);
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.MoveTo(new Vector2(Mathf.Max(x0, botC - sparkLen * 0.5f), h - FrameSliceInsetPx));
            p.LineTo(new Vector2(Mathf.Min(x1, botC + sparkLen * 0.5f), h - FrameSliceInsetPx));
            p.Stroke();
        }

        private void PaintHeaderDivider(MeshGenerationContext mgc)
        {
            float w = _dividerFx.contentRect.width;
            float h = _dividerFx.contentRect.height;
            if (w <= 20f || h <= 2f)
                return;

            var p = mgc.painter2D;
            bool isVictory = _event == null || _event.IsVictory;
            Color accent = isVictory ? TacticalCyan : DefeatCoral;
            float cy = h * 0.5f;
            float pulse = 0.72f + 0.28f * Mathf.Sin(_animTime * 2.2f);
            float goldSpan = Mathf.Min(w * 0.36f, 220f);

            p.strokeColor = new Color(ChampagneGold.r, ChampagneGold.g, ChampagneGold.b, 0.34f);
            p.lineWidth = 1.0f;
            p.BeginPath();
            p.MoveTo(new Vector2(0f, cy));
            p.LineTo(new Vector2(w, cy));
            p.Stroke();

            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.80f * pulse);
            p.lineWidth = 1.8f;
            p.BeginPath();
            p.MoveTo(new Vector2(0f, cy));
            p.LineTo(new Vector2(goldSpan, cy));
            p.Stroke();

            p.fillColor = new Color(ChampagneGold.r, ChampagneGold.g, ChampagneGold.b, 0.90f * pulse);
            p.BeginPath();
            p.Arc(new Vector2(goldSpan, cy), 2.4f, 0f, 360f);
            p.Fill();
        }

        private static void FillSoftRadialDisc(
            Painter2D p,
            Vector2 center,
            float outerRadius,
            Color color,
            float peakAlpha,
            int layers)
        {
            if (outerRadius <= 0.5f || peakAlpha <= 0.0001f || layers < 2)
                return;

            float prevAlpha = 0f;
            float invSteps = 1f / (layers + 1);
            for (int i = 0; i < layers; i++)
            {
                float u = 1f - (i + 1) * invSteps;
                float s = 1f - u * u;
                float targetAlpha = peakAlpha * s * s;
                float layerAlpha = (targetAlpha - prevAlpha) / Mathf.Max(0.0001f, 1f - prevAlpha);
                prevAlpha = targetAlpha;
                if (layerAlpha <= 0.00005f)
                    continue;

                p.fillColor = new Color(color.r, color.g, color.b, layerAlpha);
                p.BeginPath();
                p.Arc(center, outerRadius * u, 0f, 360f);
                p.Fill();
            }
        }

        private void ClearEnteringClasses()
        {
            _enterSchedule = null;
            if (_root == null || _scrim == null)
                return;
            _root.RemoveFromClassList("pd-cm-root--entering");
            _scrim.RemoveFromClassList("pd-cm-scrim--entering");
            _card?.RemoveFromClassList("pd-cm-card--entering");
        }

        private void HandleSettingsChanged()
        {
            if (!IsOpen)
                return;
            GameLanguage liveLang = LocalizationCatalog.ActiveLanguage;
            if (liveLang != _activeLanguage)
                ApplyLiveLanguageSwitch(liveLang);
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            if (!IsOpen)
                return;
            if (evt.keyCode == KeyCode.Escape)
            {
                evt.StopPropagation();
                if (Time.realtimeSinceStartup - _openTime >= KeyboardGraceSeconds)
                    Close();
            }
        }

        private void HandleRootGeometryChanged(GeometryChangedEvent evt)
        {
            UpdateResponsiveClasses(evt.newRect.width, evt.newRect.height);
        }

        private void HandleRootDetached(DetachFromPanelEvent evt)
        {
            if (_isDestroying || !IsOpen)
                return;
            IsOpen = false;
            ReleaseGatesAndListeners();
            PauseScheduledItems();
        }

        private void UpdateResponsiveClasses(float width, float height)
        {
            if (_root == null || !(width > 1f) || !(height > 1f))
                return;

            bool compact = width <= 1360f || height <= 780f;
            bool narrow = width <= 1040f;
            _root.EnableInClassList("pd-cm-root--compact", compact);
            _root.EnableInClassList("pd-cm-root--narrow", narrow);
        }

        private void SubscribeSettings()
        {
            if (_settingsSubscribed)
                return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            _settingsSubscribed = true;
        }

        private void ReleaseGatesAndListeners()
        {
            if (_settingsSubscribed)
            {
                GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
                _settingsSubscribed = false;
            }
            if (_root != null)
            {
                _root.UnregisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
                _root.UnregisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
                _root.UnregisterCallback<DetachFromPanelEvent>(HandleRootDetached);
                UIInputBlocker.UnregisterPanelRoot(_root);
            }
            if (_ownsInputGate)
            {
                _ownsInputGate = false;
                UIInputBlocker.SetModalOpen(InputGateOwner, false);
                UIInputBlocker.SwallowPointer();
                GameCursorTheme.SetUiPointerRequired(InputGateOwner, false);
            }
        }

        private void PauseScheduledItems()
        {
            if (_enterSchedule != null) { _enterSchedule.Pause(); _enterSchedule = null; }
            if (_animSchedule != null) { _animSchedule.Pause(); _animSchedule = null; }
            if (_closeSchedule != null) { _closeSchedule.Pause(); _closeSchedule = null; }
            if (_portraitSwapSchedule != null) { _portraitSwapSchedule.Pause(); _portraitSwapSchedule = null; }
        }

        private void TeardownUiAfterClose()
        {
            _closeSchedule = null;
            if (!IsOpen)
                TeardownUiVisualTree();
        }

        private void TeardownUiVisualTree()
        {
            if (_root != null)
            {
                _root.UnregisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
                _root.UnregisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
                _root.UnregisterCallback<DetachFromPanelEvent>(HandleRootDetached);
                UIInputBlocker.UnregisterPanelRoot(_root);
                _root.Clear();
            }

            _scrim = null;
            _backdropFx = null;
            _particlesFx = null;
            _card = null;
            _cardRimFx = null;
            _portraitHaloFx = null;
            _portraitAstrolabeFx = null;
            _portraitImg = null;
            _dividerFx = null;
            _statusPill = null;
            _statusPillIcon = null;
            _kickerLbl = null;
            _actCodeLbl = null;
            _titleLbl = null;
            _radioBadgeLbl = null;
            _captainNameLbl = null;
            _captainRoleLbl = null;
            _dialogueBox = null;
            _dialogueSpeakerLbl = null;
            _pipsHost = null;
            _lineCounterLbl = null;
            _dialogueTextLbl = null;
            _dialogueHintLbl = null;
            _telemetryRow = null;
            _rewardsHeaderLbl = null;
            _rewardsRow = null;
            _replayNoteLbl = null;
            _unlockBar = null;
            _unlockKickerLbl = null;
            _unlockNamesLbl = null;
            _nextBar = null;
            _nextKickerLbl = null;
            _nextTextLbl = null;
            _actionsRow = null;
            _closeIconBtn = null;
            _stepPips.Clear();
            Array.Clear(_voiceBars, 0, _voiceBars.Length);
        }

        private Texture2D LoadTex(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
                return null;
            if (_texCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded != null)
                _texCache[resourcePath] = loaded;
            return loaded;
        }

        private static Label CreatePreLocalizedLabel(string className)
        {
            var lbl = new Label(string.Empty)
            {
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            lbl.AddToClassList(className);
            return lbl;
        }

        private static string ResolveActTitle(CosmicMissionCompletionEvent evt, GameLanguage lang)
        {
            if (evt == null)
                return string.Empty;

            if (!string.IsNullOrEmpty(evt.ActId) && CosmicStoryCampaignCatalog.TryGetAct(evt.ActId, out var act) && act != null)
            {
                if (LocalizationCatalog.IsPortuguese(lang) && !string.IsNullOrWhiteSpace(act.TitlePt))
                    return act.TitlePt;
                if (lang == GameLanguage.EN && !string.IsNullOrWhiteSpace(act.TitleEn))
                    return act.TitleEn;
                if (!string.IsNullOrWhiteSpace(act.TitlePt))
                {
                    string translated = LocalizationCatalog.TranslateText(act.TitlePt, lang);
                    if (!string.Equals(translated, act.TitlePt, StringComparison.Ordinal))
                        return translated;
                }
                if (!string.IsNullOrWhiteSpace(act.TitleEn))
                    return LocalizationCatalog.TranslateText(act.TitleEn, lang);
                if (!string.IsNullOrWhiteSpace(act.TitlePt))
                    return act.TitlePt;
            }

            if (!string.IsNullOrWhiteSpace(evt.StatusSummary))
                return LocalizationCatalog.TranslateText(evt.StatusSummary, lang);

            return !string.IsNullOrWhiteSpace(evt.CodeLabel)
                ? LocalizationCatalog.TranslateText(evt.CodeLabel, lang)
                : ResolveActFallbackCode(evt.ActNumber, ToLangCode(lang));
        }

        private static string ResolveMaterialShort(string key, string langCode)
        {
            switch (key)
            {
                case "metals":
                    return langCode == "EN" ? "Metals" : langCode == "FR" ? "Métaux" : langCode == "AL" ? "Metalle" : langCode == "CH" ? "金属" : langCode == "AR" ? "معادن" : "Metais";
                case "minerals":
                    return langCode == "EN" ? "Minerals" : langCode == "FR" ? "Minéraux" : langCode == "AL" ? "Minerale" : langCode == "CH" ? "矿物" : langCode == "AR" ? "خامات" : "Minerais";
                case "organic":
                    return langCode == "EN" ? "Organic" : langCode == "FR" ? "Organique" : langCode == "AL" ? "Organisch" : langCode == "CH" ? "有机物" : langCode == "AR" ? "عضوي" : "Orgânicos";
                default:
                    return langCode == "EN" ? "Stardust" : langCode == "FR" ? "Poussière" : langCode == "AL" ? "Sternenstaub" : langCode == "CH" ? "星尘" : langCode == "AR" ? "غبار نجمي" : "Pó Estelar";
            }
        }

        private static bool HasUnlockedShip(CosmicMissionCompletionEvent evt, string shipId)
        {
            if (evt == null || evt.UnlockedShipIds == null || string.IsNullOrEmpty(shipId))
                return false;
            for (int i = 0; i < evt.UnlockedShipIds.Length; i++)
            {
                if (string.Equals(evt.UnlockedShipIds[i], shipId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static string FormatDuration(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:D2}:{secs:D2}";
        }

        private static string ToLangCode(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.PT: return "PT";
                case GameLanguage.EN: return "EN";
                case GameLanguage.FR: return "FR";
                case GameLanguage.AL: return "AL";
                case GameLanguage.CH: return "CH";
                case GameLanguage.AR: return "AR";
                default: return "BR";
            }
        }
    }
}
