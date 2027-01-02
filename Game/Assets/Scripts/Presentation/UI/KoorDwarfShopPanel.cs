using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel UI AAA de Loja NPC standalone (padrão oficial 3 colunas do <see cref="UniversalNpcShopView"/>).
    /// - Usado pelo Anão Mercador (Gurim Korr) na Cidade do Koor (Cenário C) e reutilizável por qualquer
    ///   vendedor de planeta/estação trocando apenas o <see cref="UniversalShopThemeSpec"/>.
    /// - Totalmente compatível com <see cref="KharDunSceneRuntimeController"/> e testes EditMode.
    /// </summary>
    public sealed class KoorDwarfShopPanel : MonoBehaviour
    {
        private const string InvulnerableOwnerId = "koor-dwarf-shop-tutorial";
        private GameSession _session;
        private NpcMerchantShop _overrideShop;
        private UniversalShopThemeSpec _theme;
        private Action _onClosed;

        private GameObject _docGo;
        private PanelSettings _panelSettings;
        private UIDocument _uiDocument;
        private VisualElement _root;
        private VisualElement _overlay;
        private VisualElement _windowHost;
        private UniversalNpcShopView _shopView;
        private VisualElement _tutorialOverlay;
        private TutorialSpotlightCoach _tutorialCoach;
        private VisualElement _tutorialCard;
        private VisualElement _tutorialDotsRow;
        private Label _tutorialKicker;
        private Label _tutorialStepBadge;
        private VisualElement _tutorialSpeakerStrip;
        private VisualElement _tutorialPortraitFrame;
        private VisualElement _tutorialPortraitImg;
        private Label _tutorialSpeakerLabel;
        private Label _tutorialVoiceQuote;
        private Button _tutorialReplayBtn;
        private VisualElement[] _tutorialVoiceBars;
        private Label _tutorialTitle;
        private Label _tutorialBody;
        private VisualElement _tutorialTipIcon;
        private Label _tutorialTip;
        private Button _tutorialPrevBtn;
        private Button _tutorialNextBtn;
        private Button _tutorialSkipBtn;
        private int _tutorialStepIndex;
        private bool _isTutorialOpen;
        private bool _tutorialCompletedThisOpen;
        private bool _suppressShopEventAdvance;
        private VisualElement _pendingTutorialGeoTarget;
        private bool _tutorialResyncScheduled;
        private string _lastTutorialVoiceKey;
        private bool _hasSpokenTutorialVoice;
        private int _tutVoiceRequestGen;
        private float _voiceAnimPhase;
        private const float StatusToastDurationSeconds = 2.8f;
        private static readonly Dictionary<string, Texture2D> CachedTextures =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static Font _cachedCjkFont;
        private static Font _cachedArabicFont;
        private VisualElement _toastHost;
        private VisualElement _toastPill;
        private Label _toastLabel;
        private float _toastRemainingSeconds;
        private bool _isOpen;

        /// <summary>True somente se o tutorial da loja foi explicitamente concluido/pulado nesta abertura.</summary>
        public bool TutorialCompletedDuringLastOpen => _tutorialCompletedThisOpen;

        public event Action<bool> OnShopTutorialCompleted;
        public event Action OnTradeCompleted;
        public event Action<string, bool> OnStatusToast;

        /// <summary>Estado lógico: true apenas enquanto a loja está aberta.</summary>
        public bool IsOpen => _isOpen;

        /// <summary>Frame (Time.frameCount) em que a loja ou seu tutorial foi fechado pela última vez.</summary>
        public int LastClosedFrame { get; private set; } = -1;

        /// <summary>True enquanto o overlay do tutorial do shopping está aberto sobre a loja.</summary>
        public bool IsShopTutorialOpen => _isTutorialOpen;

        /// <summary>Índice atual do passo do tutorial prático (0..3).</summary>
        public int CurrentTutorialStepIndex => _tutorialStepIndex;

        /// <summary>ID do último clipe de voz solicitado pelo tutorial da loja nesta abertura.</summary>
        public string LastPlayedTutorialAudioId { get; private set; }

        /// <summary>Coach visual de spotlight + setinha (para inspeção e testes).</summary>
        public TutorialSpotlightCoach TutorialCoach => _tutorialCoach;

        /// <summary>Aberto ou ainda em transição de saída: bloqueia input de mundo/câmera.</summary>
        public bool IsVisibleOrClosing => _isOpen || (_overlay != null && PanelTransitionAnimator.IsVisibleOrClosing(_overlay));

        /// <summary>Acesso direto à view universal para inspeção ou testes.</summary>
        public UniversalNpcShopView ShopView => _shopView;

        /// <summary>GameObject raiz independente do UIDocument da loja (nunca aninhado sob outro UIDocument).</summary>
        public GameObject UiDocumentHost => _docGo;

        public void Open(GameSession session, Action onClosed = null)
        {
            Open(session, onClosed, themeOverride: null, shopOverride: null);
        }

        public void Open(
            GameSession session,
            Action onClosed,
            UniversalShopThemeSpec themeOverride,
            NpcMerchantShop shopOverride = null)
        {
            if (session == null) return;
            _session = session;
            _overrideShop = shopOverride;
            _theme = themeOverride ?? UniversalShopThemeSpec.CreateKoorCavernDwarf();
            _onClosed = onClosed;
            _tutorialCompletedThisOpen = false;

            EnsureUi();
            _isOpen = true;
            if (_overlay != null)
            {
                RebuildShopView();
                PanelTransitionAnimator.Show(_overlay);
                bool shouldShowTutorial = _overrideShop == null &&
                                          UniversalShopThemeSpec.IsDwarfTheme(_theme) &&
                                          _session?.Chapter01Trilogy != null &&
                                          !_session.Chapter01Trilogy.KoorDwarfShopTutorialCompleted &&
                                          (_session.CenarioCBossDilemma == null || !_session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk);
                if (shouldShowTutorial)
                {
                    if (UserTutorialPersistence.HasSeen(UserTutorialId.KoorDwarfShop, _session.ActiveAccountId))
                    {
                        HideShopTutorialVisual();
                        bool newlyCompleted = _session.Chapter01Trilogy.CompleteKoorDwarfShopTutorial();
                        _tutorialCompletedThisOpen = true;
                        OnShopTutorialCompleted?.Invoke(newlyCompleted);
                    }
                    else
                    {
                        UserTutorialPersistence.MarkSeen(UserTutorialId.KoorDwarfShop, _session.ActiveAccountId);
                        OpenShopTutorial();
                    }
                }
                else
                    HideShopTutorialVisual();
            }
        }

        public void Close()
        {
            HideStatusToast();
            HideShopTutorialVisual();
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            Item3DInspectionStage.ReleaseOwnerIfExists("UniversalShopInspector");
            bool wasOpen = _isOpen;
            _isOpen = false;
            if (_overlay != null)
                PanelTransitionAnimator.Hide(_overlay);

            if (wasOpen)
            {
                LastClosedFrame = Time.frameCount;
                PlanetDiscover.Presentation.Input.UIInputBlocker.SwallowPointer();
            }

            var cb = _onClosed;
            _onClosed = null;
            _overrideShop = null;
            if (wasOpen)
                cb?.Invoke();
        }

        private void OnDisable()
        {
            HideStatusToast();
            HideShopTutorialVisual();
        }

        private void OnDestroy()
        {
            StopShopTutorialVoice();
            LastPlayedTutorialAudioId = null;
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            DetachPendingTutorialGeoTarget();
            UnbindShopTutorialEvents();

            if (_root != null)
                PlanetDiscover.Presentation.Input.UIInputBlocker.UnregisterPanelRoot(_root);

            if (_docGo != null)
            {
                if (Application.isPlaying) Destroy(_docGo);
                else DestroyImmediate(_docGo);
                _docGo = null;
            }

            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }

            _uiDocument = null;
            _root = null;
            _overlay = null;
            _windowHost = null;
            _shopView = null;
            _tutorialOverlay = null;
            _tutorialCoach = null;
            _tutorialCard = null;
            _tutorialDotsRow = null;
            _tutorialKicker = null;
            _tutorialStepBadge = null;
            _tutorialSpeakerStrip = null;
            _tutorialPortraitFrame = null;
            _tutorialPortraitImg = null;
            _tutorialSpeakerLabel = null;
            _tutorialVoiceQuote = null;
            _tutorialReplayBtn = null;
            _tutorialVoiceBars = null;
            _tutorialTitle = null;
            _tutorialBody = null;
            _tutorialTipIcon = null;
            _tutorialTip = null;
            _tutorialPrevBtn = null;
            _tutorialNextBtn = null;
            _tutorialSkipBtn = null;
            _toastHost = null;
            _toastPill = null;
            _toastLabel = null;
            _toastRemainingSeconds = 0f;
            _isTutorialOpen = false;
            _tutorialCompletedThisOpen = false;
        }

        private void Update()
        {
            if (!_isOpen) return;
            if (_toastRemainingSeconds > 0f)
            {
                _toastRemainingSeconds -= Time.unscaledDeltaTime;
                if (_toastRemainingSeconds <= 0f)
                    HideStatusToast();
            }
            DesktopInputRouter.PollActiveDeviceAndRumble();

            if (DesktopInputRouter.WasCloseModalPressed())
            {
                if (_isTutorialOpen)
                {
                    HideShopTutorialVisual();
                    LastClosedFrame = Time.frameCount;
                    return;
                }
                Close();
                return;
            }

            if (_isTutorialOpen)
            {
                UpdateTutorialVoiceBars(Time.unscaledDeltaTime);

                // Permite praticar E diretamente no passo "Trocar para Vender"!
                if (_shopView != null && !_shopView.IsSearchFocused &&
                    _tutorialStepIndex == 1 &&
                    DesktopInputRouter.WasTabNextPressed())
                {
                    _shopView.SetMode(ShopModeTab.Sell);
                    return;
                }

                if (DesktopInputRouter.WasInteractOrConfirmPressed())
                    AdvanceShopTutorial();
                return;
            }

            if (_shopView != null && !_shopView.IsSearchFocused)
            {
                if (DesktopInputRouter.WasTabPrevPressed()
                    || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.CameraLeft))
                    _shopView.CycleMode(-1);
                else if (DesktopInputRouter.WasTabNextPressed()
                    || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.CameraRight))
                    _shopView.CycleMode(+1);
            }
        }

        private void LateUpdate()
        {
            if (_root != null && _root.panel?.visualTree != null)
            {
                var vt = _root.panel.visualTree;
                if (vt.layout.width > 10f && vt.layout.height > 10f &&
                    (Mathf.Abs(_root.layout.width - vt.layout.width) > 1f ||
                     Mathf.Abs(_root.layout.height - vt.layout.height) > 1f))
                {
                    SyncRootToViewport(vt);
                }
            }
        }

        private void EnsureUi()
        {
            if (_overlay != null) return;

            if (_docGo == null)
            {
                // IMPORTANTE (Unity 6 UI Toolkit): nunca parentar este UIDocument sob `transform`!
                // O GameObject hospedeiro (ex.: KharDunSceneRuntimeController) já possui um UIDocument
                // do UIThemeAndPanelManager; um UIDocument filho com PanelSettings diferente lança
                // AssertionException em UIDocument.set_panelSettings (parentUI.panelSettings == value).
                _docGo = new GameObject("KoorDwarfShopUIDocument");
                if (gameObject.scene.IsValid() && _docGo.scene != gameObject.scene)
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_docGo, gameObject.scene);

                _docGo.SetActive(false);
                _uiDocument = _docGo.AddComponent<UIDocument>();

                _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null)
                    _panelSettings.themeStyleSheet = defaultTheme;
                _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
                _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                _panelSettings.match = 0.5f;
                _panelSettings.sortingOrder = 9950;
                _uiDocument.panelSettings = _panelSettings;

                _docGo.SetActive(true);
            }

            _root = _uiDocument != null ? _uiDocument.rootVisualElement : null;
            if (_root == null) return; // EditMode headless seguro

            _root.AddToClassList("pd-root");
            PlanetDiscover.Presentation.Input.UIInputBlocker.RegisterPanelRoot(_root);

            _root.style.position = Position.Relative;
            _root.style.flexGrow = 1;
            _root.style.flexShrink = 0;
            _root.style.width = Length.Percent(100);
            _root.style.height = Length.Percent(100);

            _root.RegisterCallback<AttachToPanelEvent>(evt =>
            {
                if (evt.destinationPanel?.visualTree != null)
                {
                    var vt = evt.destinationPanel.visualTree;
                    vt.RegisterCallback<GeometryChangedEvent>(_ => SyncRootToViewport(vt));
                    SyncRootToViewport(vt);
                }
            });

            var commonStyle = Resources.Load<StyleSheet>("UI/CommonPanels");
            if (commonStyle != null && !_root.styleSheets.Contains(commonStyle))
                _root.styleSheets.Add(commonStyle);
            var dsStyle = Resources.Load<StyleSheet>("UI/PlanetDiscoverDesignSystem");
            if (dsStyle != null && !_root.styleSheets.Contains(dsStyle))
                _root.styleSheets.Add(dsStyle);
            var cosmicStyle = Resources.Load<StyleSheet>(CosmicTheme.UssResource);
            if (cosmicStyle != null && !_root.styleSheets.Contains(cosmicStyle))
                _root.styleSheets.Add(cosmicStyle);

            _overlay = new VisualElement();
            _overlay.name = "KoorDwarfShopOverlay";
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0;
            _overlay.style.top = 0;
            _overlay.style.right = 0;
            _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = new Color(0.01f, 0.01f, 0.01f, 0.90f);
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.Center;
            _overlay.style.display = DisplayStyle.None;

            // Clicar fora da janela da loja fecha com segurança
            _overlay.RegisterCallback<ClickEvent>(evt =>
            {
                if (_isTutorialOpen) return;
                if (evt.target == _overlay)
                    Close();
            });

            _windowHost = new VisualElement();
            _windowHost.name = "KoorDwarfShopWindowHost";
            _windowHost.style.width = Length.Percent(96);
            _windowHost.style.height = Length.Percent(92);
            _windowHost.style.maxWidth = 1580;
            _windowHost.style.maxHeight = 900;
            _windowHost.style.flexDirection = FlexDirection.Column;
            _overlay.Add(_windowHost);
            BuildShopTutorialOverlay();
            BuildStatusToastOverlay();
            PanelTransitionAnimator.SetZoomTarget(_overlay, _windowHost);

            _root.Add(_overlay);
        }

        public void OpenShopTutorial()
        {
            if (_overrideShop != null || !UniversalShopThemeSpec.IsDwarfTheme(_theme)) return;
            if (_tutorialOverlay == null) BuildShopTutorialOverlay();
            if (_tutorialOverlay == null) return;
            _tutorialStepIndex = 0;
            _isTutorialOpen = true;
            _lastTutorialVoiceKey = null;
            LastPlayedTutorialAudioId = null;
            _tutorialOverlay.style.display = DisplayStyle.Flex;
            _tutorialOverlay.BringToFront();
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.Tutorial);
            RefreshShopTutorialContent(playVoice: true);
        }

        public void AdvanceShopTutorial()
        {
            if (!_isTutorialOpen) return;
            if (_tutorialStepIndex + 1 < KoorDwarfShopTutorialCatalog.StepCount)
            {
                _tutorialStepIndex++;
                RefreshShopTutorialContent(playVoice: true);
            }
            else
            {
                CompleteShopTutorial();
            }
        }

        public void PreviousShopTutorial()
        {
            if (!_isTutorialOpen || _tutorialStepIndex <= 0) return;
            _tutorialStepIndex--;
            RefreshShopTutorialContent(playVoice: true);
        }

        /// <summary>Reproduz novamente a fala atual de Gurim Korr no tutorial da loja.</summary>
        public void ReplayCurrentTutorialVoice()
        {
            if (!_isTutorialOpen || _overrideShop != null || !UniversalShopThemeSpec.IsDwarfTheme(_theme)) return;
            _lastTutorialVoiceKey = null;
            RefreshShopTutorialContent(playVoice: true);
        }

        public void CompleteShopTutorial()
        {
            bool wasTutorialOpen = _isTutorialOpen;
            HideShopTutorialVisual();
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            if (wasTutorialOpen)
                LastClosedFrame = Time.frameCount;
            if (_overrideShop != null || !UniversalShopThemeSpec.IsDwarfTheme(_theme)) return;
            if (_shopView != null && _shopView.ActiveMode != ShopModeTab.Buy)
            {
                _suppressShopEventAdvance = true;
                try
                {
                    _shopView.SetMode(ShopModeTab.Buy);
                }
                finally
                {
                    _suppressShopEventAdvance = false;
                }
            }
            UserTutorialPersistence.MarkSeen(UserTutorialId.KoorDwarfShop, _session?.ActiveAccountId);
            bool newlyCompleted = _session?.Chapter01Trilogy != null &&
                                  _session.Chapter01Trilogy.CompleteKoorDwarfShopTutorial();
            if (_session?.Chapter01Trilogy != null && _session.Chapter01Trilogy.KoorDwarfShopTutorialCompleted)
                _tutorialCompletedThisOpen = true;
            OnShopTutorialCompleted?.Invoke(newlyCompleted);
        }

        private void HideShopTutorialVisual()
        {
            _isTutorialOpen = false;
            StopShopTutorialVoice();
            UpdateTutorialVoiceBars(0f);
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            DetachPendingTutorialGeoTarget();
            _tutorialCoach?.ClearFocus();
            if (_tutorialOverlay != null)
                _tutorialOverlay.style.display = DisplayStyle.None;
        }

        private void StopShopTutorialVoice()
        {
            _tutVoiceRequestGen++;
            _lastTutorialVoiceKey = string.Empty;
            _voiceAnimPhase = 0f;
            if (_hasSpokenTutorialVoice)
            {
                _hasSpokenTutorialVoice = false;
                VoiceLineService.Instance?.Stop();
            }
        }

        private void CompleteStepByPractice(int expectedStepIndex)
        {
            if (!_isTutorialOpen || _suppressShopEventAdvance) return;
            if (_tutorialStepIndex != expectedStepIndex) return;
            _tutorialCoach?.FlashSuccess();
            AdvanceShopTutorial();
        }

        private void BuildShopTutorialOverlay()
        {
            if (_overlay == null || _tutorialOverlay != null) return;

            // Camada transparente e pass-through: o recorte de foco (TutorialSpotlightCoach) bloqueia apenas
            // FORA do elemento destacado, deixando o botão real 100% clicável para prática imediata!
            _tutorialOverlay = new VisualElement
            {
                name = "KoorShopTutorialOverlay",
                pickingMode = PickingMode.Ignore
            };
            _tutorialOverlay.style.position = Position.Absolute;
            _tutorialOverlay.style.left = 0;
            _tutorialOverlay.style.top = 0;
            _tutorialOverlay.style.right = 0;
            _tutorialOverlay.style.bottom = 0;
            _tutorialOverlay.style.display = DisplayStyle.None;
            _tutorialOverlay.RegisterCallback<DetachFromPanelEvent>(_ => HideShopTutorialVisual());

            _tutorialCoach = new TutorialSpotlightCoach(blockOutside: true, dimAlpha: 0.72f);
            _tutorialOverlay.Add(_tutorialCoach);

            // Cartão compacto flutuante AAA (420px, moldura obsidiana-ouro 9-slice — acoplado ao lado do foco!)
            var initialLang = LocalizationCatalog.ActiveLanguage;
            var antiqueGold = new Color(0.92f, 0.76f, 0.38f, 1f);
            var burnishedGold = new Color(0.96f, 0.78f, 0.34f, 1f);
            var champagneGold = new Color(0.98f, 0.86f, 0.52f, 1f);
            _tutorialCard = new VisualElement
            {
                name = "KoorShopTutorialCard",
                pickingMode = PickingMode.Position
            };
            _tutorialCard.style.position = Position.Absolute;
            _tutorialCard.style.width = 420;
            _tutorialCard.style.maxWidth = Length.Percent(92);
            _tutorialCard.style.maxHeight = Length.Percent(90);
            _tutorialCard.style.flexDirection = FlexDirection.Column;
            _tutorialCard.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            TutorialAaaTheme.ApplyModalFrame(_tutorialCard, burnishedGold, compact: true);
            _tutorialCard.style.paddingLeft = 24;
            _tutorialCard.style.paddingRight = 24;
            _tutorialCard.style.paddingTop = 24;
            _tutorialCard.style.paddingBottom = 20;
            _tutorialCard.style.overflow = Overflow.Visible;

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 10;

            _tutorialKicker = new Label(KoorDwarfShopTutorialCatalog.GetKicker(initialLang))
            {
                name = "KoorShopTutorialKicker",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _tutorialKicker.style.fontSize = 11;
            _tutorialKicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialKicker.style.letterSpacing = 1.6f;
            _tutorialKicker.style.color = antiqueGold;
            topRow.Add(_tutorialKicker);

            var stepCluster = new VisualElement { pickingMode = PickingMode.Ignore };
            stepCluster.style.flexDirection = FlexDirection.Row;
            stepCluster.style.alignItems = Align.Center;

            _tutorialDotsRow = new VisualElement { name = "KoorShopTutorialDots", pickingMode = PickingMode.Ignore };
            _tutorialDotsRow.style.flexDirection = FlexDirection.Row;
            _tutorialDotsRow.style.alignItems = Align.Center;
            _tutorialDotsRow.style.marginRight = 8;
            stepCluster.Add(_tutorialDotsRow);

            var stepPill = new VisualElement { name = "KoorShopTutorialStepPill", pickingMode = PickingMode.Ignore };
            stepPill.style.backgroundColor = new Color(0.04f, 0.036f, 0.028f, 0.96f);
            stepPill.style.borderTopWidth = stepPill.style.borderBottomWidth =
                stepPill.style.borderLeftWidth = stepPill.style.borderRightWidth = 1f;
            stepPill.style.borderTopColor = stepPill.style.borderBottomColor =
                stepPill.style.borderLeftColor = stepPill.style.borderRightColor = new Color(0.88f, 0.72f, 0.34f, 0.58f);
            stepPill.style.borderTopLeftRadius = stepPill.style.borderTopRightRadius =
                stepPill.style.borderBottomLeftRadius = stepPill.style.borderBottomRightRadius = 10f;
            stepPill.style.paddingLeft = 8;
            stepPill.style.paddingRight = 8;
            stepPill.style.paddingTop = 2;
            stepPill.style.paddingBottom = 2;
            stepPill.style.alignItems = Align.Center;
            stepPill.style.justifyContent = Justify.Center;

            _tutorialStepBadge = new Label($"1 / {KoorDwarfShopTutorialCatalog.StepCount}")
            {
                name = "KoorShopTutorialStepBadge",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _tutorialStepBadge.style.fontSize = 10.5f;
            _tutorialStepBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialStepBadge.style.color = champagneGold;
            _tutorialStepBadge.style.marginLeft = 0;
            _tutorialStepBadge.style.marginRight = 0;
            _tutorialStepBadge.style.marginTop = 0;
            _tutorialStepBadge.style.marginBottom = 0;
            _tutorialStepBadge.style.paddingLeft = 0;
            _tutorialStepBadge.style.paddingRight = 0;
            _tutorialStepBadge.style.paddingTop = 0;
            _tutorialStepBadge.style.paddingBottom = 0;
            stepPill.Add(_tutorialStepBadge);
            stepCluster.Add(stepPill);
            topRow.Add(stepCluster);
            _tutorialCard.Add(topRow);

            // Faixa compacta de voz e retrato de Gurim Korr (obsidiana fosca com destaque dourado)
            _tutorialSpeakerStrip = new VisualElement
            {
                name = "KoorShopTutorialSpeakerStrip",
                pickingMode = PickingMode.Ignore
            };
            _tutorialSpeakerStrip.style.flexDirection = FlexDirection.Row;
            _tutorialSpeakerStrip.style.alignItems = Align.Center;
            _tutorialSpeakerStrip.style.backgroundColor = new Color(0.038f, 0.034f, 0.028f, 0.95f);
            _tutorialSpeakerStrip.style.borderTopWidth = _tutorialSpeakerStrip.style.borderBottomWidth =
                _tutorialSpeakerStrip.style.borderRightWidth = 1f;
            _tutorialSpeakerStrip.style.borderLeftWidth = 2.5f;
            _tutorialSpeakerStrip.style.borderTopColor = _tutorialSpeakerStrip.style.borderBottomColor =
                _tutorialSpeakerStrip.style.borderRightColor = new Color(0.88f, 0.72f, 0.34f, 0.28f);
            _tutorialSpeakerStrip.style.borderLeftColor = new Color(0.96f, 0.78f, 0.34f, 0.88f);
            _tutorialSpeakerStrip.style.borderTopLeftRadius = _tutorialSpeakerStrip.style.borderTopRightRadius =
                _tutorialSpeakerStrip.style.borderBottomLeftRadius = _tutorialSpeakerStrip.style.borderBottomRightRadius = 6f;
            _tutorialSpeakerStrip.style.paddingLeft = 8f;
            _tutorialSpeakerStrip.style.paddingRight = 9f;
            _tutorialSpeakerStrip.style.paddingTop = 7f;
            _tutorialSpeakerStrip.style.paddingBottom = 7f;
            _tutorialSpeakerStrip.style.marginBottom = 12f;
            _tutorialSpeakerStrip.style.flexShrink = 0f;

            string replayTooltip = KoorDwarfShopTutorialCatalog.GetReplayTooltip(initialLang);

            _tutorialPortraitFrame = new VisualElement
            {
                name = "KoorShopTutorialPortraitFrame",
                pickingMode = PickingMode.Position,
                tooltip = replayTooltip,
                userData = PreLocalizedText.Marker
            };
            _tutorialPortraitFrame.style.width = 42f;
            _tutorialPortraitFrame.style.height = 46f;
            _tutorialPortraitFrame.style.flexShrink = 0f;
            _tutorialPortraitFrame.style.marginRight = 9f;
            _tutorialPortraitFrame.style.overflow = Overflow.Hidden;
            _tutorialPortraitFrame.style.backgroundColor = new Color(0.025f, 0.022f, 0.018f, 0.98f);
            _tutorialPortraitFrame.style.borderTopWidth = _tutorialPortraitFrame.style.borderBottomWidth =
                _tutorialPortraitFrame.style.borderLeftWidth = _tutorialPortraitFrame.style.borderRightWidth = 1.2f;
            _tutorialPortraitFrame.style.borderTopColor = _tutorialPortraitFrame.style.borderBottomColor =
                _tutorialPortraitFrame.style.borderLeftColor = _tutorialPortraitFrame.style.borderRightColor = new Color(0.94f, 0.78f, 0.34f, 0.72f);
            _tutorialPortraitFrame.style.borderTopLeftRadius = _tutorialPortraitFrame.style.borderTopRightRadius =
                _tutorialPortraitFrame.style.borderBottomLeftRadius = _tutorialPortraitFrame.style.borderBottomRightRadius = 6f;
            _tutorialPortraitFrame.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                ReplayCurrentTutorialVoice();
            });
            _tutorialPortraitFrame.RegisterCallback<MouseEnterEvent>(_ =>
            {
                var hoverGold = new Color(0.98f, 0.86f, 0.50f, 0.98f);
                _tutorialPortraitFrame.style.borderTopColor = _tutorialPortraitFrame.style.borderBottomColor =
                    _tutorialPortraitFrame.style.borderLeftColor = _tutorialPortraitFrame.style.borderRightColor = hoverGold;
            });
            _tutorialPortraitFrame.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                var restGold = new Color(0.94f, 0.78f, 0.34f, 0.72f);
                _tutorialPortraitFrame.style.borderTopColor = _tutorialPortraitFrame.style.borderBottomColor =
                    _tutorialPortraitFrame.style.borderLeftColor = _tutorialPortraitFrame.style.borderRightColor = restGold;
            });

            _tutorialPortraitImg = new VisualElement
            {
                name = "KoorShopTutorialPortraitImg",
                pickingMode = PickingMode.Ignore
            };
            _tutorialPortraitImg.style.width = Length.Percent(100);
            _tutorialPortraitImg.style.height = Length.Percent(100);
            _tutorialPortraitImg.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            var portraitTex = LoadUiTexture(KoorDwarfShopTutorialCatalog.PortraitResourcePath);
            if (portraitTex != null)
                _tutorialPortraitImg.style.backgroundImage = new StyleBackground(portraitTex);
            _tutorialPortraitFrame.Add(_tutorialPortraitImg);
            _tutorialSpeakerStrip.Add(_tutorialPortraitFrame);

            var speakerTextCol = new VisualElement { pickingMode = PickingMode.Ignore };
            speakerTextCol.style.flexDirection = FlexDirection.Column;
            speakerTextCol.style.flexGrow = 1f;
            speakerTextCol.style.minWidth = 0f;
            speakerTextCol.style.marginRight = 8f;

            _tutorialSpeakerLabel = new Label
            {
                name = "KoorShopTutorialSpeakerLabel",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _tutorialSpeakerLabel.style.fontSize = 10f;
            _tutorialSpeakerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialSpeakerLabel.style.letterSpacing = 1.0f;
            _tutorialSpeakerLabel.style.color = burnishedGold;
            _tutorialSpeakerLabel.style.whiteSpace = WhiteSpace.Normal;
            _tutorialSpeakerLabel.style.marginBottom = 2f;
            speakerTextCol.Add(_tutorialSpeakerLabel);

            _tutorialVoiceQuote = new Label
            {
                name = "KoorShopTutorialVoiceQuote",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _tutorialVoiceQuote.style.fontSize = 11.2f;
            _tutorialVoiceQuote.style.color = new Color(0.92f, 0.89f, 0.82f, 0.96f);
            _tutorialVoiceQuote.style.whiteSpace = WhiteSpace.Normal;
            speakerTextCol.Add(_tutorialVoiceQuote);
            _tutorialSpeakerStrip.Add(speakerTextCol);

            var replayCol = new VisualElement { pickingMode = PickingMode.Ignore };
            replayCol.style.flexDirection = FlexDirection.Column;
            replayCol.style.alignItems = Align.Center;
            replayCol.style.justifyContent = Justify.Center;
            replayCol.style.flexShrink = 0f;

            _tutorialReplayBtn = new Button(ReplayCurrentTutorialVoice)
            {
                name = "KoorShopTutorialReplayBtn",
                text = string.Empty,
                tooltip = replayTooltip,
                userData = PreLocalizedText.Marker
            };
            _tutorialReplayBtn.style.width = 30f;
            _tutorialReplayBtn.style.height = 30f;
            _tutorialReplayBtn.style.paddingLeft = _tutorialReplayBtn.style.paddingRight =
                _tutorialReplayBtn.style.paddingTop = _tutorialReplayBtn.style.paddingBottom = 0f;
            _tutorialReplayBtn.style.marginLeft = _tutorialReplayBtn.style.marginRight =
                _tutorialReplayBtn.style.marginTop = _tutorialReplayBtn.style.marginBottom = 0f;
            _tutorialReplayBtn.style.alignItems = Align.Center;
            _tutorialReplayBtn.style.justifyContent = Justify.Center;
            _tutorialReplayBtn.style.backgroundColor = new Color(0.048f, 0.044f, 0.035f, 0.96f);
            _tutorialReplayBtn.style.borderTopWidth = _tutorialReplayBtn.style.borderBottomWidth =
                _tutorialReplayBtn.style.borderLeftWidth = _tutorialReplayBtn.style.borderRightWidth = 1f;
            _tutorialReplayBtn.style.borderTopColor = _tutorialReplayBtn.style.borderBottomColor =
                _tutorialReplayBtn.style.borderLeftColor = _tutorialReplayBtn.style.borderRightColor = new Color(0.90f, 0.74f, 0.34f, 0.58f);
            _tutorialReplayBtn.style.borderTopLeftRadius = _tutorialReplayBtn.style.borderTopRightRadius =
                _tutorialReplayBtn.style.borderBottomLeftRadius = _tutorialReplayBtn.style.borderBottomRightRadius = 6f;
            _tutorialReplayBtn.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            _tutorialReplayBtn.RegisterCallback<MouseEnterEvent>(_ =>
            {
                _tutorialReplayBtn.style.backgroundColor = new Color(0.11f, 0.095f, 0.065f, 0.98f);
                var hoverGold = new Color(0.98f, 0.86f, 0.50f, 0.96f);
                _tutorialReplayBtn.style.borderTopColor = _tutorialReplayBtn.style.borderBottomColor =
                    _tutorialReplayBtn.style.borderLeftColor = _tutorialReplayBtn.style.borderRightColor = hoverGold;
            });
            _tutorialReplayBtn.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                _tutorialReplayBtn.style.backgroundColor = new Color(0.048f, 0.044f, 0.035f, 0.96f);
                var restGold = new Color(0.90f, 0.74f, 0.34f, 0.58f);
                _tutorialReplayBtn.style.borderTopColor = _tutorialReplayBtn.style.borderBottomColor =
                    _tutorialReplayBtn.style.borderLeftColor = _tutorialReplayBtn.style.borderRightColor = restGold;
            });

            var replayTex = LoadUiTexture(KoorDwarfShopTutorialCatalog.ReplayIconResourcePath);
            if (replayTex != null)
            {
                var replayIcon = new VisualElement
                {
                    name = "KoorShopTutorialReplayIcon",
                    pickingMode = PickingMode.Ignore
                };
                replayIcon.style.width = 16f;
                replayIcon.style.height = 16f;
                replayIcon.style.backgroundImage = new StyleBackground(replayTex);
                replayIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                _tutorialReplayBtn.Add(replayIcon);
            }
            replayCol.Add(_tutorialReplayBtn);

            var barsRow = new VisualElement
            {
                name = "KoorShopTutorialVoiceBars",
                pickingMode = PickingMode.Ignore
            };
            barsRow.style.flexDirection = FlexDirection.Row;
            barsRow.style.alignItems = Align.FlexEnd;
            barsRow.style.justifyContent = Justify.Center;
            barsRow.style.height = 11f;
            barsRow.style.marginTop = 4f;

            _tutorialVoiceBars = new VisualElement[3];
            for (int i = 0; i < _tutorialVoiceBars.Length; i++)
            {
                var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.style.width = 3f;
                bar.style.height = 3f;
                bar.style.marginLeft = 1.5f;
                bar.style.marginRight = 1.5f;
                bar.style.borderTopLeftRadius = bar.style.borderTopRightRadius =
                    bar.style.borderBottomLeftRadius = bar.style.borderBottomRightRadius = 1.5f;
                bar.style.backgroundColor = new Color(0.94f, 0.78f, 0.34f, 0.38f);
                _tutorialVoiceBars[i] = bar;
                barsRow.Add(bar);
            }
            replayCol.Add(barsRow);
            _tutorialSpeakerStrip.Add(replayCol);
            _tutorialCard.Add(_tutorialSpeakerStrip);

            _tutorialTitle = new Label
            {
                name = "KoorShopTutorialTitle",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _tutorialTitle.style.fontSize = 18;
            _tutorialTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialTitle.style.color = new Color(0.98f, 0.93f, 0.80f, 1f);
            _tutorialTitle.style.whiteSpace = WhiteSpace.Normal;
            _tutorialTitle.style.marginBottom = 6;
            _tutorialCard.Add(_tutorialTitle);

            _tutorialBody = new Label
            {
                name = "KoorShopTutorialBody",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _tutorialBody.style.fontSize = 13f;
            _tutorialBody.style.color = new Color(0.918f, 0.898f, 0.855f, 1f);
            _tutorialBody.style.whiteSpace = WhiteSpace.Normal;
            _tutorialBody.style.marginBottom = 14;
            _tutorialCard.Add(_tutorialBody);

            // Caixa de ação prática em obsidiana-ouro rebaixada com ícone PNG transparente real
            var tipBox = new VisualElement
            {
                name = "KoorShopTutorialTipBox",
                pickingMode = PickingMode.Ignore
            };
            tipBox.style.flexDirection = FlexDirection.Row;
            tipBox.style.alignItems = Align.Center;
            tipBox.style.backgroundColor = new Color(0.045f, 0.040f, 0.032f, 0.96f);
            tipBox.style.borderTopWidth = 1f;
            tipBox.style.borderRightWidth = 1f;
            tipBox.style.borderBottomWidth = 1f;
            tipBox.style.borderLeftWidth = 2.5f;
            tipBox.style.borderTopColor = tipBox.style.borderRightColor =
                tipBox.style.borderBottomColor = new Color(0.86f, 0.70f, 0.32f, 0.38f);
            tipBox.style.borderLeftColor = new Color(0.96f, 0.78f, 0.34f, 0.96f);
            tipBox.style.borderTopLeftRadius = 2;
            tipBox.style.borderBottomLeftRadius = 2;
            tipBox.style.borderTopRightRadius = 5;
            tipBox.style.borderBottomRightRadius = 5;
            tipBox.style.paddingLeft = 12;
            tipBox.style.paddingRight = 12;
            tipBox.style.paddingTop = 9;
            tipBox.style.paddingBottom = 9;
            tipBox.style.marginBottom = 16;

            _tutorialTipIcon = new VisualElement
            {
                name = "KoorShopTutorialTipIcon",
                pickingMode = PickingMode.Ignore
            };
            _tutorialTipIcon.style.width = 16f;
            _tutorialTipIcon.style.height = 16f;
            _tutorialTipIcon.style.minWidth = 16f;
            _tutorialTipIcon.style.flexShrink = 0f;
            _tutorialTipIcon.style.marginRight = 8f;
            _tutorialTipIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            var sparkTex = LoadUiTexture(TutorialAaaTheme.ActionSparkIconPath);
            if (sparkTex != null)
                _tutorialTipIcon.style.backgroundImage = new StyleBackground(sparkTex);
            tipBox.Add(_tutorialTipIcon);

            _tutorialTip = new Label
            {
                name = "KoorShopTutorialTip",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _tutorialTip.style.fontSize = 12f;
            _tutorialTip.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialTip.style.color = new Color(0.96f, 0.82f, 0.42f, 1f);
            _tutorialTip.style.flexGrow = 1f;
            _tutorialTip.style.flexShrink = 1f;
            _tutorialTip.style.minWidth = 0f;
            _tutorialTip.style.whiteSpace = WhiteSpace.Normal;
            tipBox.Add(_tutorialTip);
            _tutorialCard.Add(tipBox);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.SpaceBetween;
            btnRow.style.alignItems = Align.Center;

            _tutorialSkipBtn = new Button(CompleteShopTutorial)
            {
                name = "KoorShopTutorialSkipBtn",
                text = KoorDwarfShopTutorialCatalog.GetSkipLabel(initialLang),
                userData = PreLocalizedText.Marker
            };
            TutorialAaaTheme.ApplySecondaryButton(_tutorialSkipBtn, height: 40f, minWidth: 82f, cyanTint: false);
            _tutorialSkipBtn.style.fontSize = 11.5f;
            _tutorialSkipBtn.style.paddingLeft = 16;
            _tutorialSkipBtn.style.paddingRight = 16;
            _tutorialSkipBtn.style.marginLeft = 0;
            _tutorialSkipBtn.style.marginRight = 0;
            _tutorialSkipBtn.style.marginTop = 0;
            _tutorialSkipBtn.style.marginBottom = 0;
            _tutorialSkipBtn.style.flexShrink = 1;
            btnRow.Add(_tutorialSkipBtn);

            var navGroup = new VisualElement();
            navGroup.style.flexDirection = FlexDirection.Row;
            navGroup.style.alignItems = Align.Center;

            _tutorialPrevBtn = new Button(PreviousShopTutorial)
            {
                name = "KoorShopTutorialPrevBtn",
                text = KoorDwarfShopTutorialCatalog.GetBackLabel(initialLang),
                userData = PreLocalizedText.Marker
            };
            TutorialAaaTheme.ApplySecondaryButton(_tutorialPrevBtn, height: 40f, minWidth: 84f, cyanTint: false);
            _tutorialPrevBtn.style.fontSize = 11.5f;
            _tutorialPrevBtn.style.paddingLeft = 16;
            _tutorialPrevBtn.style.paddingRight = 16;
            _tutorialPrevBtn.style.marginLeft = 0;
            _tutorialPrevBtn.style.marginRight = 8;
            _tutorialPrevBtn.style.marginTop = 0;
            _tutorialPrevBtn.style.marginBottom = 0;
            _tutorialPrevBtn.style.flexShrink = 1;
            navGroup.Add(_tutorialPrevBtn);

            _tutorialNextBtn = new Button(AdvanceShopTutorial)
            {
                name = "KoorShopTutorialNextBtn",
                text = KoorDwarfShopTutorialCatalog.GetNextLabel(initialLang),
                userData = PreLocalizedText.Marker
            };
            TutorialAaaTheme.ApplyPrimaryButton(_tutorialNextBtn, height: 40f, minWidth: 120f);
            _tutorialNextBtn.style.fontSize = 12f;
            _tutorialNextBtn.style.paddingLeft = 20;
            _tutorialNextBtn.style.paddingRight = 20;
            _tutorialNextBtn.style.marginLeft = 0;
            _tutorialNextBtn.style.marginRight = 0;
            _tutorialNextBtn.style.marginTop = 0;
            _tutorialNextBtn.style.marginBottom = 0;
            _tutorialNextBtn.style.flexShrink = 0;
            navGroup.Add(_tutorialNextBtn);

            btnRow.Add(navGroup);
            _tutorialCard.Add(btnRow);

            _tutorialOverlay.Add(_tutorialCard);
            _tutorialCoach.BindCalloutCard(_tutorialCard, 420f);
            _overlay.Add(_tutorialOverlay);
        }

        private static bool IsElementVisibleForSpotlight(VisualElement el)
        {
            return el != null
                   && el.style.display != DisplayStyle.None
                   && el.resolvedStyle.display != DisplayStyle.None
                   && el.enabledInHierarchy
                   && el.resolvedStyle.opacity > 0.45f;
        }

        private bool IsSellJunkButtonActionable()
        {
            var sellJunkEl = _shopView?.SellJunkButtonElement;
            if (!IsElementVisibleForSpotlight(sellJunkEl) || !sellJunkEl.enabledInHierarchy)
                return false;
            if (sellJunkEl is ShopPressable pressable && !pressable.Interactive)
                return false;
            return true;
        }

        private static string GetSellJunkDisabledActionTip(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR: return "Sem sucata agora: avance ou venda um item comum";
                case GameLanguage.PT: return "Sem sucata agora: avança ou vende um item comum";
                case GameLanguage.EN: return "No junk right now: continue or sell a spare item";
                case GameLanguage.FR: return "Aucune ferraille : continuez ou vendez un objet";
                case GameLanguage.AL: return "Kein Plunder da: weiter oder Gegenstand verkaufen";
                case GameLanguage.CH: return "当前无杂物：可继续或出售普通物品";
                case GameLanguage.AR: return "لا توجد خردة الآن: تابع أو بع غرضا عاديا";
                default: return "No junk right now: continue or sell a spare item";
            }
        }

        private void EnsureRequiredShopModeForStep(int stepIndex)
        {
            if (_shopView == null) return;
            ShopModeTab? requiredMode = stepIndex switch
            {
                0 => ShopModeTab.Buy,
                2 => ShopModeTab.Sell,
                _ => null
            };
            if (requiredMode.HasValue && _shopView.ActiveMode != requiredMode.Value)
            {
                _suppressShopEventAdvance = true;
                try
                {
                    _shopView.SetMode(requiredMode.Value);
                }
                finally
                {
                    _suppressShopEventAdvance = false;
                }
            }
        }

        private void DetachPendingTutorialGeoTarget()
        {
            if (_pendingTutorialGeoTarget != null)
            {
                _pendingTutorialGeoTarget.UnregisterCallback<GeometryChangedEvent>(OnPendingTutorialTargetGeometryChanged);
                _pendingTutorialGeoTarget = null;
            }
        }

        private void OnPendingTutorialTargetGeometryChanged(GeometryChangedEvent evt)
        {
            if (!_isTutorialOpen || _tutorialCoach == null) return;
            if (evt.newRect.width < 4f || evt.newRect.height < 4f) return;
            DetachPendingTutorialGeoTarget();
            _tutorialCoach.SyncImmediate();
        }

        private void ScheduleTutorialSpotlightSync(VisualElement targetEl)
        {
            if (!_isTutorialOpen || _tutorialOverlay == null || _tutorialCoach == null) return;
            if (targetEl != null && targetEl != _pendingTutorialGeoTarget)
            {
                DetachPendingTutorialGeoTarget();
                _pendingTutorialGeoTarget = targetEl;
                _pendingTutorialGeoTarget.RegisterCallback<GeometryChangedEvent>(OnPendingTutorialTargetGeometryChanged);
            }
            if (_tutorialResyncScheduled) return;
            _tutorialResyncScheduled = true;
            _tutorialOverlay.schedule.Execute(() =>
            {
                _tutorialResyncScheduled = false;
                if (!_isTutorialOpen || _tutorialCoach == null) return;
                _tutorialCoach.SyncImmediate();
            });
        }

        private VisualElement ResolveShopTutorialTargetElement(KoorDwarfShopTutorialTarget target)
        {
            if (_shopView == null) return _windowHost;
            switch (target)
            {
                case KoorDwarfShopTutorialTarget.FirstItemOrBuy:
                    return _shopView.FirstItemCardElement
                           ?? _shopView.ListScrollElement
                           ?? _shopView.BuyMedallionElement
                           ?? _shopView.CategoryTabsElement;
                case KoorDwarfShopTutorialTarget.SellMedallion:
                    return _shopView.SellMedallionElement ?? _shopView.BuyMedallionElement;
                case KoorDwarfShopTutorialTarget.SellJunkButton:
                    return IsSellJunkButtonActionable()
                        ? _shopView.SellJunkButtonElement
                        : (_shopView.SellMedallionElement ?? _shopView.ListScrollElement);
                case KoorDwarfShopTutorialTarget.BalanceAndAffinity:
                    return _shopView.BalanceAndAffinityElement ?? _shopView.InspectorElement;
                default:
                    return _windowHost;
            }
        }

        private void RefreshShopTutorialContent(bool playVoice = false)
        {
            if (_tutorialOverlay == null) return;
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            int idx = Mathf.Clamp(_tutorialStepIndex, 0, KoorDwarfShopTutorialCatalog.StepCount - 1);
            EnsureRequiredShopModeForStep(idx);
            KoorDwarfShopTutorialStepInfo step = KoorDwarfShopTutorialCatalog.GetStep(idx, lang);
            bool sellJunkActionable = step.Target != KoorDwarfShopTutorialTarget.SellJunkButton || IsSellJunkButtonActionable();
            bool last = idx >= KoorDwarfShopTutorialCatalog.StepCount - 1;
            bool nonLatin = lang == GameLanguage.CH || lang == GameLanguage.AR;
            Font tutFont = ResolveTutorialFont(lang);
            string replayTooltip = KoorDwarfShopTutorialCatalog.GetReplayTooltip(lang);

            if (_tutorialKicker == null)
                _tutorialKicker = _tutorialOverlay.Q<Label>("KoorShopTutorialKicker");
            if (_tutorialKicker != null)
            {
                _tutorialKicker.userData = PreLocalizedText.Marker;
                _tutorialKicker.text = KoorDwarfShopTutorialCatalog.GetKicker(lang);
                _tutorialKicker.style.letterSpacing = nonLatin ? 0f : 1.6f;
                ApplyTutorialFont(_tutorialKicker, tutFont);
            }
            if (_tutorialStepBadge != null)
            {
                _tutorialStepBadge.userData = PreLocalizedText.Marker;
                _tutorialStepBadge.text = $"{idx + 1} / {KoorDwarfShopTutorialCatalog.StepCount}";
            }
            if (_tutorialPortraitFrame != null)
            {
                _tutorialPortraitFrame.userData = PreLocalizedText.Marker;
                _tutorialPortraitFrame.tooltip = replayTooltip;
            }
            if (_tutorialPortraitImg != null && _tutorialPortraitImg.style.backgroundImage.value.texture == null)
            {
                var portraitTex = LoadUiTexture(KoorDwarfShopTutorialCatalog.PortraitResourcePath);
                if (portraitTex != null)
                    _tutorialPortraitImg.style.backgroundImage = new StyleBackground(portraitTex);
            }
            if (_tutorialSpeakerLabel != null)
            {
                _tutorialSpeakerLabel.userData = PreLocalizedText.Marker;
                _tutorialSpeakerLabel.text = $"{KoorDwarfShopTutorialCatalog.SpeakerName} · {KoorDwarfShopTutorialCatalog.GetSpeakerRole(lang)}";
                _tutorialSpeakerLabel.style.letterSpacing = nonLatin ? 0f : 1.0f;
                ApplyTutorialFont(_tutorialSpeakerLabel, tutFont);
            }
            if (_tutorialVoiceQuote != null)
            {
                _tutorialVoiceQuote.userData = PreLocalizedText.Marker;
                _tutorialVoiceQuote.text = string.IsNullOrEmpty(step.SpokenLine)
                    ? string.Empty
                    : $"\"{step.SpokenLine}\"";
                _tutorialVoiceQuote.style.unityFontStyleAndWeight = nonLatin ? FontStyle.Normal : FontStyle.Italic;
                ApplyTutorialFont(_tutorialVoiceQuote, tutFont);
            }
            if (_tutorialReplayBtn != null)
            {
                _tutorialReplayBtn.userData = PreLocalizedText.Marker;
                _tutorialReplayBtn.tooltip = replayTooltip;
            }
            if (_tutorialTitle != null)
            {
                _tutorialTitle.userData = PreLocalizedText.Marker;
                _tutorialTitle.text = step.Title;
                ApplyTutorialFont(_tutorialTitle, tutFont);
            }
            if (_tutorialBody != null)
            {
                _tutorialBody.userData = PreLocalizedText.Marker;
                _tutorialBody.text = step.Body;
                ApplyTutorialFont(_tutorialBody, tutFont);
            }
            if (_tutorialTipIcon != null && _tutorialTipIcon.style.backgroundImage.value.texture == null)
            {
                var sparkTex = LoadUiTexture(TutorialAaaTheme.ActionSparkIconPath);
                if (sparkTex != null)
                    _tutorialTipIcon.style.backgroundImage = new StyleBackground(sparkTex);
            }
            if (_tutorialTip != null)
            {
                string actionTipText = sellJunkActionable
                    ? (step.ActionTip ?? string.Empty)
                    : GetSellJunkDisabledActionTip(lang);
                if (actionTipText.StartsWith("> ", StringComparison.Ordinal))
                    actionTipText = actionTipText.Substring(2);
                _tutorialTip.userData = PreLocalizedText.Marker;
                _tutorialTip.text = actionTipText;
                ApplyTutorialFont(_tutorialTip, tutFont);
            }
            if (_tutorialSkipBtn != null)
            {
                _tutorialSkipBtn.userData = PreLocalizedText.Marker;
                _tutorialSkipBtn.text = KoorDwarfShopTutorialCatalog.GetSkipLabel(lang);
                ApplyTutorialFont(_tutorialSkipBtn, tutFont);
            }
            if (_tutorialPrevBtn != null)
            {
                _tutorialPrevBtn.userData = PreLocalizedText.Marker;
                _tutorialPrevBtn.text = KoorDwarfShopTutorialCatalog.GetBackLabel(lang);
                _tutorialPrevBtn.style.display = idx > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                ApplyTutorialFont(_tutorialPrevBtn, tutFont);
            }
            if (_tutorialNextBtn != null)
            {
                _tutorialNextBtn.userData = PreLocalizedText.Marker;
                _tutorialNextBtn.text = last
                    ? KoorDwarfShopTutorialCatalog.GetStartLabel(lang)
                    : KoorDwarfShopTutorialCatalog.GetNextLabel(lang);
                ApplyTutorialFont(_tutorialNextBtn, tutFont);
            }

            if (_tutorialDotsRow != null)
            {
                _tutorialDotsRow.Clear();
                for (int i = 0; i < KoorDwarfShopTutorialCatalog.StepCount; i++)
                {
                    bool active = i == _tutorialStepIndex;
                    bool done = i < _tutorialStepIndex;
                    var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                    dot.style.width = active ? 18 : (done ? 7 : 6);
                    dot.style.height = 6;
                    dot.style.marginRight = i < KoorDwarfShopTutorialCatalog.StepCount - 1 ? 5 : 0;
                    dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius =
                        dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 3;
                    if (active)
                    {
                        dot.style.backgroundColor = new Color(0.96f, 0.78f, 0.34f, 1f);
                        dot.style.borderTopWidth = dot.style.borderBottomWidth =
                            dot.style.borderLeftWidth = dot.style.borderRightWidth = 0f;
                    }
                    else if (done)
                    {
                        dot.style.backgroundColor = new Color(0.56f, 0.80f, 0.56f, 0.86f);
                        dot.style.borderTopWidth = dot.style.borderBottomWidth =
                            dot.style.borderLeftWidth = dot.style.borderRightWidth = 0f;
                    }
                    else
                    {
                        dot.style.backgroundColor = new Color(0.06f, 0.055f, 0.045f, 0.96f);
                        dot.style.borderTopWidth = dot.style.borderBottomWidth =
                            dot.style.borderLeftWidth = dot.style.borderRightWidth = 1f;
                        dot.style.borderTopColor = dot.style.borderBottomColor =
                            dot.style.borderLeftColor = dot.style.borderRightColor = new Color(0.84f, 0.68f, 0.34f, 0.34f);
                    }
                    _tutorialDotsRow.Add(dot);
                }
            }

            if (_tutorialCoach != null)
            {
                var targetEl = ResolveShopTutorialTargetElement(step.Target);
                Color accent = step.Target == KoorDwarfShopTutorialTarget.SellMedallion ||
                               step.Target == KoorDwarfShopTutorialTarget.BalanceAndAffinity
                    ? new Color(0.96f, 0.78f, 0.34f, 1f)
                    : new Color(0.98f, 0.86f, 0.52f, 1f);
                _tutorialCoach.FocusElement(targetEl, padding: 8f, accent: accent);
                ScheduleTutorialSpotlightSync(targetEl);
            }

            if (playVoice && _overrideShop == null && UniversalShopThemeSpec.IsDwarfTheme(_theme))
            {
                string voiceKey = $"{lang}:{step.AudioId}";
                if (!string.Equals(_lastTutorialVoiceKey, voiceKey, StringComparison.Ordinal))
                {
                    var voiceSvc = VoiceLineService.EnsureGlobal();
                    if (voiceSvc != null)
                    {
                        _lastTutorialVoiceKey = voiceKey;
                        _hasSpokenTutorialVoice = true;
                        LastPlayedTutorialAudioId = step.AudioId;
                        int reqGen = ++_tutVoiceRequestGen;
                        string expectedKey = voiceKey;
                        voiceSvc.PlayLine(
                            KoorDwarfShopTutorialCatalog.VoiceCharacterId,
                            step.SpokenLine,
                            step.AudioId,
                            onComplete: (ok, err) =>
                            {
                                if (reqGen != _tutVoiceRequestGen) return;
                                if (!ok && VoicePlaybackRules.ShouldResetLatchOnFailure(
                                        _lastTutorialVoiceKey,
                                        expectedKey,
                                        _tutVoiceRequestGen,
                                        reqGen,
                                        VoicePlaybackRules.IsIntentionalCancelReason(err)))
                                {
                                    _lastTutorialVoiceKey = string.Empty;
                                    _hasSpokenTutorialVoice = false;
                                }
                            });
                    }
                }
            }
        }

        private void UpdateTutorialVoiceBars(float deltaTime)
        {
            if (_tutorialVoiceBars == null) return;
            bool playing = _isTutorialOpen && VoiceLineService.Instance != null && VoiceLineService.Instance.IsPlaying;
            if (playing)
                _voiceAnimPhase += Mathf.Max(0f, deltaTime) * 11.5f;
            else
                _voiceAnimPhase = 0f;

            for (int i = 0; i < _tutorialVoiceBars.Length; i++)
            {
                var bar = _tutorialVoiceBars[i];
                if (bar == null) continue;
                if (playing)
                {
                    float wave = 0.5f + 0.5f * Mathf.Sin(_voiceAnimPhase + i * 1.45f);
                    bar.style.height = Mathf.Lerp(3f, 10.5f, wave);
                    bar.style.backgroundColor = new Color(0.96f, 0.82f, 0.36f, Mathf.Lerp(0.68f, 1f, wave));
                }
                else
                {
                    bar.style.height = 3f;
                    bar.style.backgroundColor = new Color(0.94f, 0.78f, 0.34f, 0.38f);
                }
            }
        }

        private static Texture2D LoadUiTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (CachedTextures.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
                CachedTextures[resourcePath] = tex;
            return tex;
        }

        private static Font ResolveTutorialFont(GameLanguage lang)
        {
            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkFont == null)
                    _cachedCjkFont = TryCreateDynamicOsFont(
                        new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" },
                        24);
                return _cachedCjkFont;
            }
            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicFont == null)
                    _cachedArabicFont = TryCreateDynamicOsFont(
                        new[] { "Segoe UI", "Tahoma", "Noto Sans Arabic", "DejaVu Sans", "Arial" },
                        24);
                return _cachedArabicFont;
            }
            return null;
        }

        private static Font TryCreateDynamicOsFont(string[] candidates, int size)
        {
            try
            {
                return Font.CreateDynamicFontFromOSFont(candidates, size);
            }
            catch
            {
                // Ambiente headless/EditMode sem fontes OS registradas mantém o fallback padrão do UI Toolkit.
                return null;
            }
        }

        private static void ApplyTutorialFont(VisualElement el, Font font)
        {
            if (el == null) return;
            el.style.unityFontDefinition = font != null
                ? new StyleFontDefinition(FontDefinition.FromFont(font))
                : new StyleFontDefinition(StyleKeyword.Null);
        }

        private void BindShopTutorialEvents()
        {
            if (_shopView == null) return;
            _shopView.OnRowSelected += HandleShopRowSelected;
            _shopView.OnModeChanged += HandleShopModeChanged;
            _shopView.OnTradeActionPerformed += HandleShopTradeAction;
            _shopView.OnSellJunkPerformed += HandleShopSellJunk;
        }

        private void UnbindShopTutorialEvents()
        {
            if (_shopView == null) return;
            _shopView.OnRowSelected -= HandleShopRowSelected;
            _shopView.OnModeChanged -= HandleShopModeChanged;
            _shopView.OnTradeActionPerformed -= HandleShopTradeAction;
            _shopView.OnSellJunkPerformed -= HandleShopSellJunk;
        }

        private void HandleShopRowSelected(UniversalShopRowModel _) => CompleteStepByPractice(0);
        private void HandleShopModeChanged(ShopModeTab mode)
        {
            if (mode == ShopModeTab.Sell)
                CompleteStepByPractice(1);
        }
        private void HandleShopTradeAction(ShopModeTab mode, UniversalShopRowModel _, bool ok)
        {
            if (!ok) return;
            if (mode == ShopModeTab.Buy) CompleteStepByPractice(0);
            else if (mode == ShopModeTab.Sell) CompleteStepByPractice(2);
        }
        private void HandleShopSellJunk(bool ok)
        {
            if (!ok) return;
            CompleteStepByPractice(2);
        }

        private void HandleShopTradeCompleted()
        {
            OnTradeCompleted?.Invoke();
        }

        private void BuildStatusToastOverlay()
        {
            if (_overlay == null || _toastHost != null) return;

            _toastHost = new VisualElement
            {
                name = "KoorDwarfShopToastHost",
                pickingMode = PickingMode.Ignore
            };
            _toastHost.style.position = Position.Absolute;
            _toastHost.style.left = 0;
            _toastHost.style.right = 0;
            _toastHost.style.top = 22;
            _toastHost.style.alignItems = Align.Center;
            _toastHost.style.justifyContent = Justify.Center;
            _toastHost.style.display = DisplayStyle.None;

            _toastPill = new VisualElement
            {
                name = "KoorDwarfShopToastPill",
                pickingMode = PickingMode.Ignore
            };
            _toastPill.style.maxWidth = Length.Percent(82);
            _toastPill.style.paddingLeft = 18;
            _toastPill.style.paddingRight = 18;
            _toastPill.style.paddingTop = 9;
            _toastPill.style.paddingBottom = 9;
            _toastPill.style.borderTopLeftRadius = 6;
            _toastPill.style.borderTopRightRadius = 6;
            _toastPill.style.borderBottomLeftRadius = 6;
            _toastPill.style.borderBottomRightRadius = 6;
            _toastPill.style.borderTopWidth = 1.4f;
            _toastPill.style.borderRightWidth = 1.4f;
            _toastPill.style.borderBottomWidth = 1.4f;
            _toastPill.style.borderLeftWidth = 4f;

            _toastLabel = new Label
            {
                name = "KoorDwarfShopToastLabel",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _toastLabel.style.fontSize = 13.5f;
            _toastLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _toastLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _toastLabel.style.whiteSpace = WhiteSpace.Normal;
            _toastPill.Add(_toastLabel);
            _toastHost.Add(_toastPill);
            _overlay.Add(_toastHost);
        }

        private void ShowStatusToast(string message, bool ok)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            string localized = LocalizationCatalog.TranslateText(message);
            if (string.IsNullOrWhiteSpace(localized))
                localized = message;

            OnStatusToast?.Invoke(localized, ok);

            if (_toastHost == null)
                BuildStatusToastOverlay();
            if (_toastHost == null || _toastPill == null || _toastLabel == null)
                return;

            Color bg = ok
                ? new Color(0.03f, 0.12f, 0.10f, 0.96f)
                : new Color(0.14f, 0.04f, 0.05f, 0.96f);
            Color border = ok
                ? new Color(0.32f, 0.90f, 0.62f, 0.92f)
                : new Color(0.96f, 0.40f, 0.38f, 0.92f);
            Color textColor = ok
                ? new Color(0.86f, 0.99f, 0.92f, 1f)
                : new Color(1f, 0.88f, 0.86f, 1f);

            _toastPill.style.backgroundColor = bg;
            _toastPill.style.borderTopColor = border;
            _toastPill.style.borderRightColor = border;
            _toastPill.style.borderBottomColor = border;
            _toastPill.style.borderLeftColor = border;
            _toastLabel.style.color = textColor;
            _toastLabel.userData = PreLocalizedText.Marker;
            _toastLabel.text = localized;

            _toastRemainingSeconds = StatusToastDurationSeconds;
            _toastHost.style.display = DisplayStyle.Flex;
            _toastHost.BringToFront();
        }

        private void HideStatusToast()
        {
            _toastRemainingSeconds = 0f;
            if (_toastHost != null)
                _toastHost.style.display = DisplayStyle.None;
        }

        private void RebuildShopView()
        {
            if (_windowHost == null) return;
            UnbindShopTutorialEvents();
            _shopView = new UniversalNpcShopView(
                host: _windowHost,
                sessionProvider: () => _session,
                shopProvider: () => _overrideShop != null
                    ? _overrideShop
                    : (UniversalShopThemeSpec.IsDwarfTheme(_theme) ? _session?.KoorDwarfMerchant : null),
                theme: _theme ?? UniversalShopThemeSpec.CreateKoorCavernDwarf(),
                onCloseOrBack: Close,
                onTradeCompleted: HandleShopTradeCompleted,
                onStatusToast: ShowStatusToast);
            BindShopTutorialEvents();
            if (_isTutorialOpen)
                RefreshShopTutorialContent(playVoice: false);
        }

        private void SyncRootToViewport(VisualElement visualTree)
        {
            if (_root == null || visualTree == null) return;
            float w = visualTree.layout.width;
            float h = visualTree.layout.height;
            if (w > 10f && h > 10f)
            {
                _root.style.minWidth = w;
                _root.style.minHeight = h;
                _root.style.width = w;
                _root.style.height = h;
            }
        }
    }
}
