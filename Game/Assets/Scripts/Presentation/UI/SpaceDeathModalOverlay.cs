using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal AAA de morte espacial (Astral Cosmic Void / Celestial) construido em UI Toolkit + Painter2D.
    /// Vive em <c>DontDestroyOnLoad</c> com <see cref="SortingOrder"/> 9993 (isolado do modal terrestre 9992),
    /// sem pausar o tempo do mundo. Oferece escolha explicita entre rebobinar o ultimo save espacial
    /// ou regressar em seguranca a Nave-Mae, com re-localizacao ao vivo nos 7 idiomas suportados.
    /// </summary>
    public sealed class SpaceDeathModalOverlay : IDisposable
    {
        public const string LayerName = "SpaceDeathModalLayer";
        public const int SortingOrder = 9993;
        public const string InputGateOwner = "space-death-modal";

        private const string StyleSheetResource = "UI/SpaceDeathModal";
        private const string BackdropResource = "Textures/UI/SpaceDeath/bg_space_death_void_backdrop";
        private const string CrestResource = "Textures/UI/SpaceDeath/space_death_skull_seraphs_crest";
        private const string FrameResource = "Textures/UI/SpaceDeath/frame_space_death_card";
        private const string NovaSigilIconResource = "Textures/UI/SpaceDeath/icon_space_death_nova_sigil";
        private const string MothershipAnchorIconResource = "Textures/UI/SpaceDeath/icon_space_death_mothership_anchor";

        // Aspecto nativo do PNG space_death_skull_seraphs_crest (1280x724 RGBA)
        private const float CrestTextureWidth = 1280f;
        private const float CrestTextureHeight = 724f;
        private const float CrestAspect = CrestTextureWidth / CrestTextureHeight;

        // UVs calibrados diretamente nos nucleos oculares do PNG final 1280x724
        private static readonly Vector2 LeftEyeUv = new Vector2(0.44619f, 0.50369f);
        private static readonly Vector2 RightEyeUv = new Vector2(0.55303f, 0.50292f);

        private const float KeyboardGraceSeconds = 0.60f;
        private const float FrameSliceInsetPx = 11.0f;   // canal ciano interno em frame_space_death_card (24px * 0.46)
        private const float FrameGoldInsetPx = 9.2f;     // filete dourado interno (20px * 0.46)
        private const float FrameCornerClearPx = 36.0f;  // folga limpa dos cantos ornamentados (64px * 0.46 = 29.44px)
        private const int CloseDestroyDelayMs = 235;

        private const int AmbientParticleCount = 56;
        private const int BackgroundStarCount = 44;

        // Paleta oficial Astral Cosmic Void / Celestial (espelha SpaceDeathModal.uss)
        private static readonly Color VoidIndigo = new Color(0.0196f, 0.0275f, 0.0784f, 1f);         // #050714
        private static readonly Color PlatinumSilver = new Color(0.9098f, 0.9451f, 1f, 1f);          // #e8f1ff
        private static readonly Color AstralCyan = new Color(0.3608f, 0.9020f, 1f, 1f);              // #5ce6ff
        private static readonly Color AstralViolet = new Color(0.6078f, 0.4902f, 1f, 1f);            // #9b7dff
        private static readonly Color CelestialPaleGold = new Color(0.8980f, 0.7922f, 0.5294f, 1f);  // #e5ca87
        private static readonly Color SupernovaMagenta = new Color(1f, 0.3686f, 0.6118f, 1f);        // #ff5e9c
        private static readonly Color SupernovaTintSoft = new Color(1f, 0.56f, 0.74f, 1f);
        private static readonly Color IcyWhite = new Color(0.96f, 0.985f, 1f, 1f);

        private struct StardustParticle
        {
            public float X;          // [0..1]
            public float Y;          // [0..1]
            public float SpeedY;     // deslocamento vertical normalizado / s
            public float DriftX;     // amplitude horizontal senoidal
            public float Phase;
            public float Size;
            public float Sparkle;    // > 0.80 recebe cruz sutil de 4 pontas
            public byte Tone;        // 0 = ciano astral, 1 = violeta astral, 2 = prata platinada
        }

        private struct StarPoint
        {
            public float X;
            public float Y;
            public float Radius;
            public float Phase;
            public float Speed;
            public byte Tone;        // 0 = prata, 1 = ciano, 2 = violeta
        }

        private readonly StardustParticle[] _particles = new StardustParticle[AmbientParticleCount];
        private readonly StarPoint[] _stars = new StarPoint[BackgroundStarCount];
        private bool _ambientInitialized;

        private GameObject _docGo;
        private PanelSettings _panelSettings;
        private SpaceDeathModalInputHook _inputHook;

        private VisualElement _root;
        private VisualElement _scrim;
        private VisualElement _backdrop;
        private VisualElement _vignetteFx;
        private VisualElement _starsFx;
        private VisualElement _particlesFx;
        private VisualElement _stage;
        private VisualElement _crestWrap;
        private VisualElement _crestAuraFx;
        private VisualElement _astrolabeFx;
        private VisualElement _crestGlowFx;
        private VisualElement _card;
        private VisualElement _cardRimFx;
        private VisualElement _dividerFx;
        private VisualElement _causeIconFx;
        private VisualElement _xpBox;
        private Image _xpIcon;

        private Label _kickerLbl;
        private Label _titleLbl;
        private Label _causeLbl;
        private Label _bodyLbl;
        private Label _xpLbl;
        private Label _tipLbl;
        private Button _primaryBtn;
        private Label _primaryBtnLbl;
        private Button _secondaryBtn;
        private Label _secondaryBtnLbl;
        private Label _keyHintLbl;

        private IVisualElementScheduledItem _enterSchedule;
        private IVisualElementScheduledItem _animSchedule;
        private IVisualElementScheduledItem _closeSchedule;

        private SpaceDeathReport _report;
        private GameLanguage _activeLanguage = GameLanguage.BR;
        private Action _onPrimaryRewind;
        private Action _onSecondaryReturnMothership;
        private bool _hasSavedCheckpoint;
        private bool _actionTriggered;
        private bool _settingsSubscribed;
        private bool _ownsInputGate;
        private bool _isTearingDown;
        private float _openTime;
        private float _animTime;
        private float _lastAnimRealtime;

        // Reutiliza o delegate de tick para evitar alocacao em chamadas repetidas
        private readonly Action _stepAnimDelegate;
        private readonly Action _destroyAfterCloseDelegate;

        public SpaceDeathModalOverlay()
        {
            _stepAnimDelegate = StepAmbientAnimation;
            _destroyAfterCloseDelegate = DestroyNow;
            InitAmbientFields();
        }

        public bool IsOpen { get; private set; }

        public void Open(SpaceDeathReport report, Action onPrimaryRewind, Action onSecondaryReturnMothership)
        {
            if (IsOpen) return;

            // Cancela qualquer fade de fechamento anterior antes de construir a nova instancia
            DestroyNow();

            _report = report ?? new SpaceDeathReport();
            _hasSavedCheckpoint = _report.HasSavedCheckpoint;
            _onPrimaryRewind = onPrimaryRewind;
            _onSecondaryReturnMothership = onSecondaryReturnMothership;
            _actionTriggered = false;
            _activeLanguage = LocalizationCatalog.ActiveLanguage;

            Build(_report, _activeLanguage);

            IsOpen = true;
            _openTime = Time.realtimeSinceStartup;
            _lastAnimRealtime = _openTime;
            _animTime = 0f;

            _scrim.style.display = DisplayStyle.Flex;
            _root.AddToClassList("pd-sd-root--entering");
            _scrim.AddToClassList("pd-sd-scrim--entering");
            _backdrop.AddToClassList("pd-sd-backdrop--entering");
            _stage.AddToClassList("pd-sd-stage--entering");
            _crestWrap.AddToClassList("pd-sd-crest-wrap--entering");
            _card.AddToClassList("pd-sd-card--entering");

            UpdateResponsiveClasses(_root.resolvedStyle.width, _root.resolvedStyle.height);

            _enterSchedule = _scrim.schedule.Execute(ClearEnteringClasses).StartingIn(20);
            _animSchedule = _scrim.schedule.Execute(_stepAnimDelegate).Every(33);

            SubscribeSettings();
            UIInputBlocker.SetModalOpen(InputGateOwner, true);
            _ownsInputGate = true;
            GameCursorTheme.SetUiPointerRequired(InputGateOwner, true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Nao aciona InvulnerabilityGuard aqui: SpaceFlightWorld3DController ja controla o estado morto,
            // evitando sobrepor o selo de invulnerabilidade sobre o titulo "NAVE DESTRUIDA".
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiOpenModal, 0.78f);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;

            ReleaseGatesAndListeners();
            _onPrimaryRewind = null;
            _onSecondaryReturnMothership = null;

            PauseScheduledItems();

            if (_inputHook != null)
            {
                _inputHook.DetachOwner();
            }

            if (Application.isPlaying && _docGo != null && _docGo.activeInHierarchy && _root != null && !_isTearingDown)
            {
                _root.pickingMode = PickingMode.Ignore;
                if (_scrim != null) _scrim.pickingMode = PickingMode.Ignore;
                if (_card != null) _card.pickingMode = PickingMode.Ignore;
                if (_primaryBtn != null) _primaryBtn.SetEnabled(false);
                if (_secondaryBtn != null) _secondaryBtn.SetEnabled(false);

                _root.AddToClassList("pd-sd-root--closing");
                _scrim?.AddToClassList("pd-sd-scrim--closing");
                _stage?.AddToClassList("pd-sd-stage--closing");
                _card?.AddToClassList("pd-sd-card--closing");

                _closeSchedule = _root.schedule.Execute(_destroyAfterCloseDelegate).StartingIn(CloseDestroyDelayMs);
            }
            else
            {
                DestroyNow();
            }
        }

        public void Dispose()
        {
            if (IsOpen)
            {
                IsOpen = false;
                ReleaseGatesAndListeners();
            }
            _onPrimaryRewind = null;
            _onSecondaryReturnMothership = null;
            _report = null;
            DestroyNow();
        }

        internal void TickRuntimeInputAndLocalization()
        {
            if (!IsOpen) return;

            GameLanguage liveLang = LocalizationCatalog.ActiveLanguage;
            if (liveLang != _activeLanguage)
                ApplyLocalizedContent(liveLang);

            var kb = Keyboard.current;
            if (kb == null) return;

            // [ESC] nunca fecha ou ignora a morte espacial: escolha explicita obrigatoria.
            if (kb.escapeKey.wasPressedThisFrame)
                return;

            if (Time.realtimeSinceStartup - _openTime < KeyboardGraceSeconds)
                return;

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            {
                if (_hasSavedCheckpoint && _onPrimaryRewind != null)
                    TriggerPrimaryRewind();
                else if (_onSecondaryReturnMothership != null)
                    TriggerSecondaryReturnMothership();
            }
        }

        private void ClearEnteringClasses()
        {
            _enterSchedule = null;
            if (_root == null || _scrim == null) return;
            _root.RemoveFromClassList("pd-sd-root--entering");
            _scrim.RemoveFromClassList("pd-sd-scrim--entering");
            _backdrop?.RemoveFromClassList("pd-sd-backdrop--entering");
            _stage?.RemoveFromClassList("pd-sd-stage--entering");
            _crestWrap?.RemoveFromClassList("pd-sd-crest-wrap--entering");
            _card?.RemoveFromClassList("pd-sd-card--entering");
        }

        private void TriggerPrimaryRewind()
        {
            if (!IsOpen || _actionTriggered || !_hasSavedCheckpoint) return;
            Action callback = _onPrimaryRewind;
            if (callback == null) return;

            _actionTriggered = true;
            GameAudioManager.PlaySfxGlobal(GameSfxKind.TimeLoopRewind, 0.88f);
            Close();
            callback.Invoke();
        }

        private void TriggerSecondaryReturnMothership()
        {
            if (!IsOpen || _actionTriggered) return;
            Action callback = _onSecondaryReturnMothership;

            _actionTriggered = true;
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.86f);
            Close();
            callback?.Invoke();
        }

        private void HandleSettingsChanged()
        {
            if (!IsOpen) return;
            GameLanguage liveLang = LocalizationCatalog.ActiveLanguage;
            if (liveLang != _activeLanguage)
                ApplyLocalizedContent(liveLang);
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            if (!IsOpen) return;
            if (evt.keyCode == KeyCode.Escape)
            {
                evt.StopPropagation();
                evt.PreventDefault();
            }
        }

        private void HandleRootGeometryChanged(GeometryChangedEvent evt)
        {
            UpdateResponsiveClasses(evt.newRect.width, evt.newRect.height);
        }

        private void HandleRootDetached(DetachFromPanelEvent evt)
        {
            if (_isTearingDown) return;
            if (IsOpen)
            {
                IsOpen = false;
                ReleaseGatesAndListeners();
                PauseScheduledItems();
            }
        }

        private void UpdateResponsiveClasses(float width, float height)
        {
            if (_root == null) return;
            if (!(width > 1f) || !(height > 1f)) return;

            bool compact = width <= 1360f || height <= 780f;
            bool narrow = width <= 1040f;

            if (compact) _root.AddToClassList("pd-sd-root--compact");
            else _root.RemoveFromClassList("pd-sd-root--compact");

            if (narrow) _root.AddToClassList("pd-sd-root--narrow");
            else _root.RemoveFromClassList("pd-sd-root--narrow");
        }

        private void SubscribeSettings()
        {
            if (_settingsSubscribed) return;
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
            if (_enterSchedule != null)
            {
                _enterSchedule.Pause();
                _enterSchedule = null;
            }
            if (_animSchedule != null)
            {
                _animSchedule.Pause();
                _animSchedule = null;
            }
            if (_closeSchedule != null)
            {
                _closeSchedule.Pause();
                _closeSchedule = null;
            }
        }

        private void DestroyNow()
        {
            if (_isTearingDown) return;
            _isTearingDown = true;

            PauseScheduledItems();

            if (_root != null)
            {
                _root.UnregisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
                _root.UnregisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
                _root.UnregisterCallback<DetachFromPanelEvent>(HandleRootDetached);
                UIInputBlocker.UnregisterPanelRoot(_root);
            }

            if (_inputHook != null)
            {
                _inputHook.DetachOwner();
                _inputHook = null;
            }

            if (_docGo != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_docGo);
                else UnityEngine.Object.DestroyImmediate(_docGo);
                _docGo = null;
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_panelSettings);
                else UnityEngine.Object.DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }

            _root = null;
            _scrim = null;
            _backdrop = null;
            _vignetteFx = null;
            _starsFx = null;
            _particlesFx = null;
            _stage = null;
            _crestWrap = null;
            _crestAuraFx = null;
            _astrolabeFx = null;
            _crestGlowFx = null;
            _card = null;
            _cardRimFx = null;
            _dividerFx = null;
            _causeIconFx = null;
            _xpBox = null;
            _xpIcon = null;
            _kickerLbl = null;
            _titleLbl = null;
            _causeLbl = null;
            _bodyLbl = null;
            _xpLbl = null;
            _tipLbl = null;
            _primaryBtn = null;
            _primaryBtnLbl = null;
            _secondaryBtn = null;
            _secondaryBtnLbl = null;
            _keyHintLbl = null;

            _isTearingDown = false;
        }

        internal void HandleExternalDisable()
        {
            if (IsOpen)
            {
                IsOpen = false;
                ReleaseGatesAndListeners();
                PauseScheduledItems();
            }
            _onPrimaryRewind = null;
            _onSecondaryReturnMothership = null;
            _inputHook = null;
        }

        private void Build(SpaceDeathReport report, GameLanguage lang)
        {
            UguiEventSystemBootstrap.Ensure();
            if (!_ambientInitialized) InitAmbientFields();

            _docGo = new GameObject("SpaceDeathModal_UIDoc");
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(_docGo);
            _docGo.SetActive(false);

            var doc = _docGo.AddComponent<UIDocument>();
            _inputHook = _docGo.AddComponent<SpaceDeathModalInputHook>();
            _inputHook.AttachOwner(this);

            var shared = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = shared != null
                ? UnityEngine.Object.Instantiate(shared)
                : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var theme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (theme != null) _panelSettings.themeStyleSheet = theme;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = SortingOrder;
            doc.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            _root = doc.rootVisualElement;
            _root.Clear();
            _root.pickingMode = PickingMode.Position;
            _root.AddToClassList(CosmicThemeApplier.SkipClass);
            _root.AddToClassList(SolidTextBackdrop.SkipClass);
            _root.AddToClassList("pd-sd-root");

            var uss = Resources.Load<StyleSheet>(StyleSheetResource);
            if (uss != null) _root.styleSheets.Add(uss);

            _root.RegisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
            _root.RegisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
            _root.RegisterCallback<DetachFromPanelEvent>(HandleRootDetached);
            UIInputBlocker.RegisterPanelRoot(_root);

            _scrim = new VisualElement { name = LayerName, pickingMode = PickingMode.Position };
            _scrim.AddToClassList("pd-sd-scrim");
            _scrim.style.display = DisplayStyle.None;
            _root.Add(_scrim);

            // 1. Fundo nebula do vazio cosmico full-screen (zoom / deriva lenta apos fade-in)
            var bgTex = Resources.Load<Texture2D>(BackdropResource);
            _backdrop = new VisualElement { name = "SpaceDeathBackdrop", pickingMode = PickingMode.Ignore };
            _backdrop.AddToClassList("pd-sd-backdrop");
            if (bgTex != null) _backdrop.style.backgroundImage = new StyleBackground(bgTex);
            _scrim.Add(_backdrop);

            // 2. Vinheta radial + halo sutil astral atras do brasao e do card
            _vignetteFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _vignetteFx.AddToClassList("pd-sd-vignette");
            _vignetteFx.generateVisualContent += PaintVignette;
            _scrim.Add(_vignetteFx);

            // 3. Campo de estrelas distantes cintilando em indigo/ciano/violeta
            _starsFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _starsFx.AddToClassList("pd-sd-stars");
            _starsFx.generateVisualContent += PaintStars;
            _scrim.Add(_starsFx);

            // 4. 56 particulas de poeira estelar / fagulhas de casco (ciano, violeta astral, prata platinada)
            _particlesFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _particlesFx.AddToClassList("pd-sd-particles");
            _particlesFx.generateVisualContent += PaintParticles;
            _scrim.Add(_particlesFx);

            // 5. Palco central (column-reverse: card adicionado antes do brasao para o brasao sobrepor o topo!)
            _stage = new VisualElement { name = "SpaceDeathStage", pickingMode = PickingMode.Ignore };
            _stage.AddToClassList("pd-sd-stage");
            _scrim.Add(_stage);

            // 6. Card 9-slice astral chanfrado (512x512 RGBA, slice 64/64/64/64, scale 0.46)
            _card = new VisualElement { name = "SpaceDeathCard", pickingMode = PickingMode.Position };
            _card.AddToClassList("pd-sd-card");
            _card.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            var frameTex = Resources.Load<Texture2D>(FrameResource);
            if (frameTex != null)
            {
                _card.style.backgroundImage = new StyleBackground(frameTex);
                _card.style.unitySliceLeft = 64;
                _card.style.unitySliceRight = 64;
                _card.style.unitySliceTop = 64;
                _card.style.unitySliceBottom = 64;
                _card.style.unitySliceScale = 0.46f;
            }
            _stage.Add(_card);

            // Lavagem interna contida da nebula dentro da moldura
            var cardWash = new VisualElement { pickingMode = PickingMode.Ignore };
            cardWash.AddToClassList("pd-sd-card-bg");
            if (bgTex != null) cardWash.style.backgroundImage = new StyleBackground(bgTex);
            _card.Add(cardWash);

            // Pulso cromatico ciano-violeta alinhado ao trilho exato da moldura 9-slice
            _cardRimFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _cardRimFx.AddToClassList("pd-sd-card-rim-fx");
            _cardRimFx.generateVisualContent += PaintCardRimPulse;
            _card.Add(_cardRimFx);

            // Kicker com filetes laterais ciano astral
            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("pd-sd-kicker-row");
            var lineL = new VisualElement { pickingMode = PickingMode.Ignore };
            lineL.AddToClassList("pd-sd-kicker-line");
            lineL.AddToClassList("pd-sd-kicker-line--left");
            _kickerLbl = CreatePreLocalizedLabel("pd-sd-kicker");
            _kickerLbl.style.textShadow = CosmicUi.Glow(AstralCyan, 9f, 0.65f);
            var lineR = new VisualElement { pickingMode = PickingMode.Ignore };
            lineR.AddToClassList("pd-sd-kicker-line");
            lineR.AddToClassList("pd-sd-kicker-line--right");
            kickerRow.Add(lineL);
            kickerRow.Add(_kickerLbl);
            kickerRow.Add(lineR);
            _card.Add(kickerRow);

            // Titulo principal
            _titleLbl = CreatePreLocalizedLabel("pd-sd-title");
            _titleLbl.name = "SpaceDeathTitle";
            _titleLbl.style.textShadow = CosmicUi.Glow(AstralCyan, 12f, 0.68f);
            _card.Add(_titleLbl);

            // Divisor estelar com diamante radiante animado via Painter2D
            _dividerFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _dividerFx.AddToClassList("pd-sd-divider");
            _dividerFx.generateVisualContent += PaintDivider;
            _card.Add(_dividerFx);

            // Pilula de causa com diamante geometrico astral
            var causeWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            causeWrap.AddToClassList("pd-sd-cause-wrap");
            var causePill = new VisualElement { pickingMode = PickingMode.Ignore };
            causePill.AddToClassList("pd-sd-cause-pill");
            _causeIconFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _causeIconFx.AddToClassList("pd-sd-cause-icon");
            _causeIconFx.generateVisualContent += PaintCauseDiamond;
            _causeLbl = CreatePreLocalizedLabel("pd-sd-cause-text");
            causePill.Add(_causeIconFx);
            causePill.Add(_causeLbl);
            causeWrap.Add(causePill);
            _card.Add(causeWrap);

            // Conteudo rolavel para seguranca em todos os 7 idiomas e resolucoes
            var scroll = new ScrollView(ScrollViewMode.Vertical) { pickingMode = PickingMode.Position };
            scroll.AddToClassList("pd-sd-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _card.Add(scroll);

            _bodyLbl = CreatePreLocalizedLabel("pd-sd-body");
            scroll.Add(_bodyLbl);

            var novaSigilTex = Resources.Load<Texture2D>(NovaSigilIconResource);
            var mothershipAnchorTex = Resources.Load<Texture2D>(MothershipAnchorIconResource);

            // Caixa de XP com icone PNG real
            _xpBox = new VisualElement { pickingMode = PickingMode.Ignore };
            _xpBox.AddToClassList("pd-sd-xp-box");
            if (novaSigilTex != null)
            {
                _xpIcon = new Image
                {
                    image = novaSigilTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                _xpIcon.AddToClassList("pd-sd-xp-icon");
                _xpBox.Add(_xpIcon);
            }
            _xpLbl = CreatePreLocalizedLabel("pd-sd-xp-text");
            _xpBox.Add(_xpLbl);
            scroll.Add(_xpBox);

            // Faixa de dica celestial com icone PNG real (zero emojis/glifos Unicode)
            var tipBox = new VisualElement { pickingMode = PickingMode.Ignore };
            tipBox.AddToClassList("pd-sd-tip");
            if (novaSigilTex != null)
            {
                var tipIcon = new Image
                {
                    image = novaSigilTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                tipIcon.AddToClassList("pd-sd-tip-icon");
                tipBox.Add(tipIcon);
            }
            _tipLbl = CreatePreLocalizedLabel("pd-sd-tip-text");
            tipBox.Add(_tipLbl);
            scroll.Add(tipBox);

            // Linha responsiva de CTAs com icones PNG reais
            var actions = new VisualElement { pickingMode = PickingMode.Position };
            actions.AddToClassList("pd-sd-actions");

            _primaryBtn = new Button(TriggerPrimaryRewind)
            {
                name = "SpaceDeathBtnRewind",
                text = string.Empty,
                focusable = false,
                pickingMode = PickingMode.Position
            };
            _primaryBtn.AddToClassList("pd-sd-btn-primary");
            UIInputBlocker.AllowFreeCursorModifierClicks(_primaryBtn);
            if (novaSigilTex != null)
            {
                var pIcon = new Image
                {
                    image = novaSigilTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                pIcon.AddToClassList("pd-sd-btn-icon");
                _primaryBtn.Add(pIcon);
            }
            _primaryBtnLbl = CreatePreLocalizedLabel("pd-sd-btn-label");
            _primaryBtnLbl.style.textShadow = CosmicUi.Glow(AstralCyan, 8f, 0.65f);
            _primaryBtn.Add(_primaryBtnLbl);
            actions.Add(_primaryBtn);

            _secondaryBtn = new Button(TriggerSecondaryReturnMothership)
            {
                name = "SpaceDeathBtnMothership",
                text = string.Empty,
                focusable = false,
                pickingMode = PickingMode.Position
            };
            _secondaryBtn.AddToClassList("pd-sd-btn-secondary");
            UIInputBlocker.AllowFreeCursorModifierClicks(_secondaryBtn);
            if (mothershipAnchorTex != null)
            {
                var sIcon = new Image
                {
                    image = mothershipAnchorTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                sIcon.AddToClassList("pd-sd-btn-icon");
                _secondaryBtn.Add(sIcon);
            }
            _secondaryBtnLbl = CreatePreLocalizedLabel("pd-sd-btn-label");
            _secondaryBtn.Add(_secondaryBtnLbl);
            actions.Add(_secondaryBtn);

            _card.Add(actions);

            _keyHintLbl = CreatePreLocalizedLabel("pd-sd-keyhint");
            _card.Add(_keyHintLbl);

            // 7. Brasao flutuante acima e a frente da borda superior do card
            _crestWrap = new VisualElement { name = "SpaceDeathCrestWrap", pickingMode = PickingMode.Ignore };
            _crestWrap.AddToClassList("pd-sd-crest-wrap");
            _stage.Add(_crestWrap);

            // Aura atras do astrolabio e do brasao
            _crestAuraFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _crestAuraFx.AddToClassList("pd-sd-crest-aura");
            _crestAuraFx.generateVisualContent += PaintCrestAura;
            _crestWrap.Add(_crestAuraFx);

            // 2 aneis celestiais contra-rotativos atras da caveira e serafins
            _astrolabeFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _astrolabeFx.AddToClassList("pd-sd-astrolabe");
            _astrolabeFx.generateVisualContent += PaintAstrolabe;
            _crestWrap.Add(_astrolabeFx);

            var crestTex = Resources.Load<Texture2D>(CrestResource);
            if (crestTex != null)
            {
                var crestImg = new Image
                {
                    image = crestTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                crestImg.AddToClassList("pd-sd-crest-image");
                _crestWrap.Add(crestImg);
            }

            // Brilhos supernova pulsantes travados nos UVs calibrados dos olhos (1280x724)
            _crestGlowFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _crestGlowFx.AddToClassList("pd-sd-crest-glow-fx");
            _crestGlowFx.generateVisualContent += PaintEyeSupernovaFlares;
            _crestWrap.Add(_crestGlowFx);

            ApplyLocalizedContent(lang);
        }

        private void ApplyLocalizedContent(GameLanguage lang)
        {
            _activeLanguage = lang;
            SpaceDeathNoticeContent c = SpaceDeathNoticeRules.BuildContent(_report, lang);

            if (_kickerLbl != null) _kickerLbl.text = c.Kicker;
            if (_titleLbl != null) _titleLbl.text = c.Title;
            if (_causeLbl != null) _causeLbl.text = c.CauseLine;
            if (_bodyLbl != null) _bodyLbl.text = c.Body;
            if (_xpLbl != null) _xpLbl.text = c.XpLine;
            if (_tipLbl != null) _tipLbl.text = c.Tip;
            if (_primaryBtnLbl != null) _primaryBtnLbl.text = c.PrimaryButtonLabel;
            if (_secondaryBtnLbl != null) _secondaryBtnLbl.text = c.SecondaryButtonLabel;
            if (_keyHintLbl != null) _keyHintLbl.text = c.KeyHint;

            if (_xpBox != null)
            {
                if (c.HighlightLoss)
                {
                    _xpBox.AddToClassList("pd-sd-xp-box--loss");
                    _xpBox.RemoveFromClassList("pd-sd-xp-box--safe");
                }
                else
                {
                    _xpBox.AddToClassList("pd-sd-xp-box--safe");
                    _xpBox.RemoveFromClassList("pd-sd-xp-box--loss");
                }
            }

            if (_xpLbl != null)
            {
                if (c.HighlightLoss)
                {
                    _xpLbl.AddToClassList("pd-sd-xp-text--loss");
                    _xpLbl.RemoveFromClassList("pd-sd-xp-text--safe");
                    _xpLbl.style.textShadow = CosmicUi.Glow(SupernovaMagenta, 8f, 0.62f);
                }
                else
                {
                    _xpLbl.AddToClassList("pd-sd-xp-text--safe");
                    _xpLbl.RemoveFromClassList("pd-sd-xp-text--loss");
                    _xpLbl.style.textShadow = CosmicUi.Glow(AstralCyan, 8f, 0.45f);
                }
            }

            if (_xpIcon != null)
                _xpIcon.tintColor = c.HighlightLoss ? SupernovaTintSoft : PlatinumSilver;

            bool primaryEnabled = _hasSavedCheckpoint && _onPrimaryRewind != null;
            if (_primaryBtn != null)
                _primaryBtn.SetEnabled(primaryEnabled);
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

        private void InitAmbientFields()
        {
            _ambientInitialized = true;
            var rng = new System.Random(741907);

            for (int i = 0; i < AmbientParticleCount; i++)
            {
                double r = rng.NextDouble();
                byte tone = r < 0.36 ? (byte)0 : (r < 0.70 ? (byte)1 : (byte)2);
                _particles[i] = new StardustParticle
                {
                    X = (float)rng.NextDouble(),
                    Y = (float)rng.NextDouble(),
                    SpeedY = 0.015f + (float)rng.NextDouble() * 0.042f,
                    DriftX = 0.006f + (float)rng.NextDouble() * 0.018f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    Size = 0.85f + (float)rng.NextDouble() * 1.65f,
                    Sparkle = (float)rng.NextDouble(),
                    Tone = tone
                };
            }

            for (int i = 0; i < BackgroundStarCount; i++)
            {
                double r = rng.NextDouble();
                byte tone = r < 0.56 ? (byte)0 : (r < 0.82 ? (byte)1 : (byte)2);
                _stars[i] = new StarPoint
                {
                    X = (float)rng.NextDouble(),
                    Y = (float)rng.NextDouble(),
                    Radius = 0.65f + (float)rng.NextDouble() * 1.15f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    Speed = 0.9f + (float)rng.NextDouble() * 1.9f,
                    Tone = tone
                };
            }
        }

        private void StepAmbientAnimation()
        {
            if (!IsOpen || _scrim == null) return;

            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Clamp(now - _lastAnimRealtime, 0f, 0.08f);
            _lastAnimRealtime = now;
            _animTime += dt;

            // Flutuacao suave em gravidade zero (+/- 4.5px), entrando apos o pop-in inicial
            if (_crestWrap != null && _animTime > 0.52f)
            {
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_animTime - 0.52f) / 0.65f));
                float bob = Mathf.Sin((_animTime - 0.52f) * 1.35f) * 4.5f * blend;
                _crestWrap.style.translate = new StyleTranslate(new Translate(0f, bob));
            }

            // Respiracao e deriva sutil do backdrop de nebulosa (inicia apos fade-in de 1.2s)
            if (_backdrop != null && _animTime > 1.25f)
            {
                float t = _animTime - 1.25f;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.85f));
                float sc = 1.0f + (0.036f + Mathf.Sin(t * 0.28f) * 0.018f) * blend;
                float panX = Mathf.Sin(t * 0.17f) * 6.0f * blend;
                float panY = Mathf.Cos(t * 0.13f) * 4.0f * blend;
                _backdrop.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
                _backdrop.style.translate = new StyleTranslate(new Translate(panX, panY));
            }

            // Movimento zero-GC das 56 particulas cosmicas
            for (int i = 0; i < AmbientParticleCount; i++)
            {
                _particles[i].Y -= _particles[i].SpeedY * dt;
                if (_particles[i].Y < -0.04f)
                    _particles[i].Y += 1.08f;
            }

            _starsFx?.MarkDirtyRepaint();
            _particlesFx?.MarkDirtyRepaint();
            _crestAuraFx?.MarkDirtyRepaint();
            _astrolabeFx?.MarkDirtyRepaint();
            _crestGlowFx?.MarkDirtyRepaint();
            _dividerFx?.MarkDirtyRepaint();
            _cardRimFx?.MarkDirtyRepaint();
        }

        private void PaintVignette(MeshGenerationContext mgc)
        {
            float w = _vignetteFx.contentRect.width;
            float h = _vignetteFx.contentRect.height;
            if (w <= 2f || h <= 2f) return;

            var p = mgc.painter2D;
            const int vignetteRings = 28;
            const float vignettePeakAlpha = 0.42f;
            float maxR = Mathf.Sqrt(w * w + h * h) * 0.58f;
            float innerR = maxR * 0.30f;
            float outerEndR = maxR * 0.96f;
            float outerEdge = maxR + 28f;
            Vector2 c = new Vector2(w * 0.5f, h * 0.45f);

            // Aneis Stroke ancorados na borda externa (sem costuras nem dupla sobreposicao)
            // com curva smoothstep e compensacao Porter-Duff exata (zero degraus visiveis).
            float prevAlpha = 0f;
            for (int i = 0; i < vignetteRings; i++)
            {
                float t = (i + 1) / (float)vignetteRings;
                float rIn = Mathf.Lerp(innerR, outerEndR, i / (float)vignetteRings);
                float lineWidth = outerEdge - rIn;
                float rMid = rIn + lineWidth * 0.5f;

                float smooth = t * t * (3f - 2f * t);
                float targetAlpha = vignettePeakAlpha * smooth;
                float layerAlpha = (targetAlpha - prevAlpha) / Mathf.Max(0.0001f, 1f - prevAlpha);
                prevAlpha = targetAlpha;
                if (layerAlpha <= 0.0001f) continue;

                p.strokeColor = new Color(VoidIndigo.r, VoidIndigo.g, VoidIndigo.b, layerAlpha);
                p.lineWidth = lineWidth;
                p.BeginPath();
                p.Arc(c, rMid, 0f, 360f);
                p.Stroke();
            }

            // Bruma sutil astral ciano/violeta sob o eclipse superior (falloff radial multi-camada sem borda dura)
            Vector2 crown = new Vector2(w * 0.5f, h * 0.24f);
            float crownScale = Mathf.Clamp(Mathf.Min(w, h) / 1080f, 0.72f, 1.25f);
            FillSoftRadialDisc(p, crown, 360f * crownScale, AstralViolet, 0.095f, 28);
            FillSoftRadialDisc(p, crown, 235f * crownScale, AstralCyan, 0.062f, 24);
        }

        private void PaintStars(MeshGenerationContext mgc)
        {
            float w = _starsFx.contentRect.width;
            float h = _starsFx.contentRect.height;
            if (w <= 2f || h <= 2f) return;

            var p = mgc.painter2D;
            for (int i = 0; i < BackgroundStarCount; i++)
            {
                ref readonly var s = ref _stars[i];
                float twinkle = 0.28f + 0.72f * (0.5f + 0.5f * Mathf.Sin(_animTime * s.Speed + s.Phase));
                Color c = s.Tone == 0 ? PlatinumSilver : (s.Tone == 1 ? AstralCyan : AstralViolet);
                Vector2 pos = new Vector2(s.X * w, s.Y * h);

                p.fillColor = new Color(c.r, c.g, c.b, twinkle * 0.14f);
                p.BeginPath();
                p.Arc(pos, s.Radius * 3.0f, 0f, 360f);
                p.Fill();

                p.fillColor = new Color(c.r, c.g, c.b, twinkle * 0.62f);
                p.BeginPath();
                p.Arc(pos, s.Radius, 0f, 360f);
                p.Fill();
            }
        }

        private void PaintParticles(MeshGenerationContext mgc)
        {
            float w = _particlesFx.contentRect.width;
            float h = _particlesFx.contentRect.height;
            if (w <= 2f || h <= 2f) return;

            var p = mgc.painter2D;
            for (int i = 0; i < AmbientParticleCount; i++)
            {
                ref readonly var e = ref _particles[i];
                float sway = Mathf.Sin(_animTime * 0.95f + e.Phase) * e.DriftX;
                float px = (e.X + sway) * w;
                float py = e.Y * h;
                float twinkle = 0.42f + 0.58f * Mathf.Sin(_animTime * 2.5f + e.Phase * 1.6f);
                float edgeFade = Mathf.Clamp01(e.Y * 4.5f) * Mathf.Clamp01((1f - e.Y) * 3.5f);
                float alpha = twinkle * edgeFade;
                if (alpha <= 0.01f) continue;

                Vector2 pos = new Vector2(px, py);
                Color core = e.Tone == 0 ? AstralCyan : (e.Tone == 1 ? AstralViolet : PlatinumSilver);

                p.fillColor = new Color(core.r, core.g, core.b, alpha * 0.075f);
                p.BeginPath();
                p.Arc(pos, e.Size * 4.2f, 0f, 360f);
                p.Fill();

                p.fillColor = new Color(core.r, core.g, core.b, alpha * 0.20f);
                p.BeginPath();
                p.Arc(pos, e.Size * 2.0f, 0f, 360f);
                p.Fill();

                p.fillColor = new Color(core.r, core.g, core.b, alpha * 0.86f);
                p.BeginPath();
                p.Arc(pos, e.Size * 0.85f, 0f, 360f);
                p.Fill();

                if (e.Sparkle > 0.82f)
                {
                    float spike = e.Size * (3.6f + 1.8f * twinkle);
                    DrawFourPointSpike(p, pos, spike, spike, e.Size * 0.45f,
                        new Color(IcyWhite.r, IcyWhite.g, IcyWhite.b, alpha * 0.52f));
                }
            }
        }

        private void PaintCrestAura(MeshGenerationContext mgc)
        {
            float w = _crestAuraFx.contentRect.width;
            float h = _crestAuraFx.contentRect.height;
            if (w <= 4f || h <= 4f) return;

            var p = mgc.painter2D;
            Vector2 c = new Vector2(w * 0.5f, h * 0.50f);
            float pulse = 0.78f + 0.22f * Mathf.Sin(_animTime * 1.45f);
            float rBase = Mathf.Min(w, h) * 0.46f;

            FillSoftRadialDisc(p, c, rBase * 1.48f, AstralViolet, 0.110f * pulse, 28);
            FillSoftRadialDisc(p, c, rBase * 1.05f, AstralCyan, 0.090f * pulse, 26);
        }

        private void PaintAstrolabe(MeshGenerationContext mgc)
        {
            float w = _astrolabeFx.contentRect.width;
            float h = _astrolabeFx.contentRect.height;
            if (w <= 4f || h <= 4f) return;

            // Deriva o tamanho exato da imagem 1280x724 em ScaleToFit dentro do crestWrap
            float wrapW = _crestWrap != null && _crestWrap.contentRect.width > 4f ? _crestWrap.contentRect.width : w;
            float wrapH = _crestWrap != null && _crestWrap.contentRect.height > 4f ? _crestWrap.contentRect.height : h;
            ComputeCrestFitRect(wrapW, wrapH, out _, out _, out _, out float imgH);

            var p = mgc.painter2D;
            Vector2 c = new Vector2(w * 0.5f, h * 0.50f);
            float pulse = 0.70f + 0.30f * Mathf.Sin(_animTime * 1.75f);

            // Anel celestial externo (horario) com graduacoes finas e 4 contas estelares
            float rOuter = imgH * 0.455f;
            float rotOuter = _animTime * 7.5f;

            p.strokeColor = new Color(AstralCyan.r, AstralCyan.g, AstralCyan.b, 0.30f * pulse);
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.Arc(c, rOuter, 0f, 360f);
            p.Stroke();

            p.strokeColor = new Color(CelestialPaleGold.r, CelestialPaleGold.g, CelestialPaleGold.b, 0.42f * pulse);
            p.lineWidth = 1.0f;
            for (int i = 0; i < 36; i++)
            {
                float a = (rotOuter + i * 10f) * Mathf.Deg2Rad;
                bool major = (i % 3) == 0;
                bool cardinal = (i % 9) == 0;
                float rIn = cardinal ? rOuter - 10.5f : (major ? rOuter - 6.5f : rOuter - 3.2f);
                float rOut = cardinal ? rOuter + 5.5f : rOuter + 2.5f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                p.BeginPath();
                p.MoveTo(c + dir * rIn);
                p.LineTo(c + dir * rOut);
                p.Stroke();
            }

            // 4 contas estelares orbitando o anel externo
            for (int i = 0; i < 4; i++)
            {
                float a = (rotOuter * 1.25f + i * 90f) * Mathf.Deg2Rad;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rOuter;
                Color beadFill = (i & 1) == 0 ? PlatinumSilver : AstralCyan;
                p.fillColor = new Color(beadFill.r, beadFill.g, beadFill.b, 0.24f * pulse);
                p.BeginPath();
                p.Arc(pt, 5.8f, 0f, 360f);
                p.Fill();
                DrawDiamond(p, pt, 3.6f, beadFill, CelestialPaleGold, 0.85f);
            }

            // Anel celestial interno (anti-horario) com arcos violeta e contas ciano
            float rInner = imgH * 0.375f;
            float rotInner = -_animTime * 12.5f;

            p.strokeColor = new Color(AstralViolet.r, AstralViolet.g, AstralViolet.b, 0.44f * pulse);
            p.lineWidth = 1.35f;
            for (int i = 0; i < 4; i++)
            {
                float start = rotInner + i * 90f + 13f;
                p.BeginPath();
                p.Arc(c, rInner, start, start + 64f);
                p.Stroke();
            }

            p.strokeColor = new Color(PlatinumSilver.r, PlatinumSilver.g, PlatinumSilver.b, 0.28f * pulse);
            p.lineWidth = 0.9f;
            for (int i = 0; i < 24; i++)
            {
                float a = (rotInner + i * 15f) * Mathf.Deg2Rad;
                float rIn = (i % 6 == 0) ? rInner - 6.0f : rInner - 2.6f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                p.BeginPath();
                p.MoveTo(c + dir * rIn);
                p.LineTo(c + dir * (rInner + 2.6f));
                p.Stroke();
            }

            for (int i = 0; i < 4; i++)
            {
                float a = (rotInner * 1.15f + 45f + i * 90f) * Mathf.Deg2Rad;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rInner;
                p.fillColor = new Color(AstralViolet.r, AstralViolet.g, AstralViolet.b, 0.28f * pulse);
                p.BeginPath();
                p.Arc(pt, 4.8f, 0f, 360f);
                p.Fill();
                p.fillColor = new Color(IcyWhite.r, IcyWhite.g, IcyWhite.b, 0.85f * pulse);
                p.BeginPath();
                p.Arc(pt, 1.85f, 0f, 360f);
                p.Fill();
            }
        }

        private void PaintEyeSupernovaFlares(MeshGenerationContext mgc)
        {
            float w = _crestGlowFx.contentRect.width;
            float h = _crestGlowFx.contentRect.height;
            if (w <= 4f || h <= 4f) return;

            // Mapeamento exato dos UVs calibrados no retangulo real ScaleToFit de 1280x724
            ComputeCrestFitRect(w, h, out float offX, out float offY, out float imgW, out float imgH);

            Vector2 eyeL = new Vector2(offX + imgW * LeftEyeUv.x, offY + imgH * LeftEyeUv.y);
            Vector2 eyeR = new Vector2(offX + imgW * RightEyeUv.x, offY + imgH * RightEyeUv.y);

            float pulseL = 0.56f + 0.44f * (0.5f + 0.5f * Mathf.Sin(_animTime * 2.55f));
            float pulseR = 0.56f + 0.44f * (0.5f + 0.5f * Mathf.Sin(_animTime * 2.55f + 0.35f));

            var p = mgc.painter2D;
            PaintSingleSupernovaEye(p, eyeL, imgH, pulseL);
            PaintSingleSupernovaEye(p, eyeR, imgH, pulseR);
        }

        private static void PaintSingleSupernovaEye(Painter2D p, Vector2 pos, float imgH, float pulse)
        {
            // Halo violeta externo
            p.fillColor = new Color(AstralViolet.r, AstralViolet.g, AstralViolet.b, 0.14f * pulse);
            p.BeginPath();
            p.Arc(pos, imgH * (0.072f + 0.016f * pulse), 0f, 360f);
            p.Fill();

            // Halo ciano gelido intermediario
            p.fillColor = new Color(AstralCyan.r, AstralCyan.g, AstralCyan.b, 0.28f * pulse);
            p.BeginPath();
            p.Arc(pos, imgH * (0.036f + 0.008f * pulse), 0f, 360f);
            p.Fill();

            // Espigoes de difracao estelar de 4 pontas (brilho externo ciano + nucleo platinado)
            float armH = imgH * (0.090f + 0.030f * pulse);
            float armV = imgH * (0.068f + 0.022f * pulse);
            DrawFourPointSpike(p, pos, armH, armV, imgH * 0.0085f,
                new Color(AstralCyan.r, AstralCyan.g, AstralCyan.b, 0.46f * pulse));
            DrawFourPointSpike(p, pos, armH * 0.72f, armV * 0.72f, imgH * 0.0040f,
                new Color(IcyWhite.r, IcyWhite.g, IcyWhite.b, 0.80f * pulse));

            // Micro-reflexo diagonal sutil
            float diag = imgH * (0.024f + 0.008f * pulse);
            p.strokeColor = new Color(PlatinumSilver.r, PlatinumSilver.g, PlatinumSilver.b, 0.34f * pulse);
            p.lineWidth = Mathf.Max(0.8f, imgH * 0.003f);
            p.BeginPath();
            p.MoveTo(pos + new Vector2(-diag, -diag));
            p.LineTo(pos + new Vector2(diag, diag));
            p.MoveTo(pos + new Vector2(diag, -diag));
            p.LineTo(pos + new Vector2(-diag, diag));
            p.Stroke();

            // Nucleo supernova branco-gelido
            p.fillColor = new Color(IcyWhite.r, IcyWhite.g, IcyWhite.b, 0.72f + 0.24f * pulse);
            p.BeginPath();
            p.Arc(pos, imgH * (0.012f + 0.003f * pulse), 0f, 360f);
            p.Fill();
        }

        private void PaintDivider(MeshGenerationContext mgc)
        {
            float w = _dividerFx.contentRect.width;
            float h = _dividerFx.contentRect.height;
            if (w <= 16f || h <= 2f) return;

            var p = mgc.painter2D;
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float pulse = 0.65f + 0.35f * Mathf.Sin(_animTime * 2.2f);
            float wingOuter = Mathf.Min(cx - 12f, 260f);
            float beamInner = Mathf.Min(wingOuter * 0.44f, 88f);

            // Asas externas violeta astral
            p.strokeColor = new Color(AstralViolet.r, AstralViolet.g, AstralViolet.b, 0.46f);
            p.lineWidth = 1.1f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx - wingOuter, cy));
            p.LineTo(new Vector2(cx - 14f, cy));
            p.MoveTo(new Vector2(cx + 14f, cy));
            p.LineTo(new Vector2(cx + wingOuter, cy));
            p.Stroke();

            // Feixe central ciano luminoso
            p.strokeColor = new Color(AstralCyan.r, AstralCyan.g, AstralCyan.b, 0.78f * pulse);
            p.lineWidth = 1.8f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx - beamInner, cy));
            p.LineTo(new Vector2(cx - 12f, cy));
            p.MoveTo(new Vector2(cx + 12f, cy));
            p.LineTo(new Vector2(cx + beamInner, cy));
            p.Stroke();

            // Pontos laterais sutilmente dourados
            p.fillColor = new Color(CelestialPaleGold.r, CelestialPaleGold.g, CelestialPaleGold.b, 0.65f * pulse);
            p.BeginPath();
            p.Arc(new Vector2(cx - beamInner, cy), 1.7f, 0f, 360f);
            p.Fill();
            p.BeginPath();
            p.Arc(new Vector2(cx + beamInner, cy), 1.7f, 0f, 360f);
            p.Fill();

            // Diamante-estrela radiante no centro
            Vector2 center = new Vector2(cx, cy);
            p.fillColor = new Color(AstralCyan.r, AstralCyan.g, AstralCyan.b, 0.22f * pulse);
            p.BeginPath();
            p.Arc(center, 9.5f + 2.2f * pulse, 0f, 360f);
            p.Fill();

            DrawFourPointSpike(p, center, 15f + 3f * pulse, 6.2f + 1.2f * pulse, 1.5f,
                new Color(AstralCyan.r, AstralCyan.g, AstralCyan.b, 0.58f * pulse));
            DrawDiamond(p, center, 5.4f, CelestialPaleGold, PlatinumSilver, 1.0f);
            DrawDiamond(p, center, 2.3f, IcyWhite, IcyWhite, 0.6f);
        }

        private void PaintCauseDiamond(MeshGenerationContext mgc)
        {
            float w = _causeIconFx.contentRect.width;
            float h = _causeIconFx.contentRect.height;
            if (w <= 2f || h <= 2f) return;

            var p = mgc.painter2D;
            Vector2 c = new Vector2(w * 0.5f, h * 0.5f);
            float pulse = 0.72f + 0.28f * Mathf.Sin(_animTime * 2.4f);
            p.fillColor = new Color(AstralViolet.r, AstralViolet.g, AstralViolet.b, 0.26f * pulse);
            p.BeginPath();
            p.Arc(c, Mathf.Min(w, h) * 0.44f, 0f, 360f);
            p.Fill();
            DrawDiamond(p, c, Mathf.Min(w, h) * 0.28f, AstralCyan, PlatinumSilver, 0.9f);
        }

        private void PaintCardRimPulse(MeshGenerationContext mgc)
        {
            float w = _cardRimFx.contentRect.width;
            float h = _cardRimFx.contentRect.height;
            if (w <= 110f || h <= 110f) return;

            var p = mgc.painter2D;
            float mix = 0.5f + 0.5f * Mathf.Sin(_animTime * 1.4f);
            Color rimHue = Color.Lerp(AstralCyan, AstralViolet, mix);
            Color rimOpp = Color.Lerp(AstralViolet, AstralCyan, mix);
            float pulse = 0.50f + 0.50f * (0.5f + 0.5f * Mathf.Sin(_animTime * 2.0f));

            float x0 = FrameCornerClearPx;
            float x1 = w - FrameCornerClearPx;
            float y0 = FrameCornerClearPx;
            float y1 = h - FrameCornerClearPx;

            // Brilho cromatico principal no trilho ciano interno da moldura 9-slice
            p.strokeColor = new Color(rimHue.r, rimHue.g, rimHue.b, 0.30f * pulse);
            p.lineWidth = 2.4f;
            p.BeginPath();
            p.MoveTo(new Vector2(x0, FrameSliceInsetPx));
            p.LineTo(new Vector2(x1, FrameSliceInsetPx));
            p.MoveTo(new Vector2(x0, h - FrameSliceInsetPx));
            p.LineTo(new Vector2(x1, h - FrameSliceInsetPx));
            p.Stroke();

            p.strokeColor = new Color(rimOpp.r, rimOpp.g, rimOpp.b, 0.24f * pulse);
            p.lineWidth = 1.9f;
            p.BeginPath();
            p.MoveTo(new Vector2(FrameSliceInsetPx, y0));
            p.LineTo(new Vector2(FrameSliceInsetPx, y1));
            p.MoveTo(new Vector2(w - FrameSliceInsetPx, y0));
            p.LineTo(new Vector2(w - FrameSliceInsetPx, y1));
            p.Stroke();

            // Filete fino dourado/platina alinhado ao trilho de 9.2px
            p.strokeColor = new Color(CelestialPaleGold.r, CelestialPaleGold.g, CelestialPaleGold.b, 0.30f * pulse);
            p.lineWidth = 0.9f;
            p.BeginPath();
            p.MoveTo(new Vector2(x0 + 28f, FrameGoldInsetPx));
            p.LineTo(new Vector2(x1 - 28f, FrameGoldInsetPx));
            p.MoveTo(new Vector2(x0 + 28f, h - FrameGoldInsetPx));
            p.LineTo(new Vector2(x1 - 28f, h - FrameGoldInsetPx));
            p.Stroke();

            // Faisca suave percorrendo os trilhos superior e inferior em sentidos opostos
            float span = x1 - x0;
            if (span > 120f)
            {
                float sparkLen = Mathf.Min(92f, span * 0.20f);
                float uTop = Mathf.Repeat(_animTime * 0.14f, 1f);
                float uBot = 1f - uTop;

                float topCenter = x0 + uTop * span;
                float topA = Mathf.Max(x0, topCenter - sparkLen * 0.5f);
                float topB = Mathf.Min(x1, topCenter + sparkLen * 0.5f);
                p.strokeColor = new Color(IcyWhite.r, IcyWhite.g, IcyWhite.b, 0.42f * Mathf.Sin(uTop * Mathf.PI));
                p.lineWidth = 1.5f;
                p.BeginPath();
                p.MoveTo(new Vector2(topA, FrameSliceInsetPx));
                p.LineTo(new Vector2(topB, FrameSliceInsetPx));
                p.Stroke();

                float botCenter = x0 + uBot * span;
                float botA = Mathf.Max(x0, botCenter - sparkLen * 0.5f);
                float botB = Mathf.Min(x1, botCenter + sparkLen * 0.5f);
                p.strokeColor = new Color(AstralCyan.r, AstralCyan.g, AstralCyan.b, 0.42f * Mathf.Sin(uBot * Mathf.PI));
                p.lineWidth = 1.5f;
                p.BeginPath();
                p.MoveTo(new Vector2(botA, h - FrameSliceInsetPx));
                p.LineTo(new Vector2(botB, h - FrameSliceInsetPx));
                p.Stroke();
            }
        }

        private static void ComputeCrestFitRect(float boxW, float boxH, out float offX, out float offY, out float imgW, out float imgH)
        {
            imgW = boxW;
            imgH = boxW / CrestAspect;
            if (imgH > boxH)
            {
                imgH = boxH;
                imgW = boxH * CrestAspect;
            }
            offX = (boxW - imgW) * 0.5f;
            offY = (boxH - imgH) * 0.5f;
        }

        private static void DrawDiamond(Painter2D p, Vector2 c, float radius, Color fill, Color stroke, float lineWidth)
        {
            p.fillColor = fill;
            p.strokeColor = stroke;
            p.lineWidth = lineWidth;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - radius));
            p.LineTo(new Vector2(c.x + radius * 0.84f, c.y));
            p.LineTo(new Vector2(c.x, c.y + radius));
            p.LineTo(new Vector2(c.x - radius * 0.84f, c.y));
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        private static void DrawFourPointSpike(Painter2D p, Vector2 c, float halfW, float halfH, float waist, Color fill)
        {
            p.fillColor = fill;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - halfH));
            p.LineTo(new Vector2(c.x + waist, c.y - waist));
            p.LineTo(new Vector2(c.x + halfW, c.y));
            p.LineTo(new Vector2(c.x + waist, c.y + waist));
            p.LineTo(new Vector2(c.x, c.y + halfH));
            p.LineTo(new Vector2(c.x - waist, c.y + waist));
            p.LineTo(new Vector2(c.x - halfW, c.y));
            p.LineTo(new Vector2(c.x - waist, c.y - waist));
            p.ClosePath();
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
            if (outerRadius <= 0.5f || peakAlpha <= 0.0001f || layers < 2) return;

            float prevAlpha = 0f;
            float invSteps = 1f / (layers + 1);
            for (int i = 0; i < layers; i++)
            {
                // u percorre de layers/(layers+1) na borda externa ate 1/(layers+1) no nucleo.
                // Curva (1 - u^2)^2 tem derivada zero na borda e no centro; compensacao Porter-Duff
                // garante que o alpha composto final atinja exatamente peakAlpha sem anel duro.
                float u = 1f - (i + 1) * invSteps;
                float s = 1f - u * u;
                float targetAlpha = peakAlpha * s * s;
                float layerAlpha = (targetAlpha - prevAlpha) / Mathf.Max(0.0001f, 1f - prevAlpha);
                prevAlpha = targetAlpha;
                if (layerAlpha <= 0.00005f) continue;

                p.fillColor = new Color(color.r, color.g, color.b, layerAlpha);
                p.BeginPath();
                p.Arc(center, outerRadius * u, 0f, 360f);
                p.Fill();
            }
        }
    }

    /// <summary>
    /// Gancho leve anexado ao GameObject do UIDocument do modal de morte espacial para
    /// capturar [ENTER]/[SPACE] por frame (apos grace de 0,60s), bloquear bypass via [ESC]
    /// e detectar trocas de <see cref="LocalizationCatalog.ActiveLanguage"/> em tempo real.
    /// </summary>
    internal sealed class SpaceDeathModalInputHook : MonoBehaviour
    {
        private SpaceDeathModalOverlay _owner;

        public void AttachOwner(SpaceDeathModalOverlay owner) => _owner = owner;
        public void DetachOwner() => _owner = null;

        private void Update()
        {
            _owner?.TickRuntimeInputAndLocalization();
        }

        private void OnDisable()
        {
            // Se o objeto for desativado/destruido externamente (ex.: troca forcada de cena), libera gates sem Destroy reentrante.
            if (_owner != null)
            {
                var o = _owner;
                _owner = null;
                o.HandleExternalDisable();
            }
        }
    }
}
