using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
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
        private Label _tutorialStepBadge;
        private Label _tutorialTitle;
        private Label _tutorialBody;
        private Label _tutorialTip;
        private Button _tutorialPrevBtn;
        private Button _tutorialNextBtn;
        private Button _tutorialSkipBtn;
        private int _tutorialStepIndex;
        private bool _isTutorialOpen;
        private bool _suppressShopEventAdvance;
        private VisualElement _pendingTutorialGeoTarget;
        private bool _tutorialResyncScheduled;
        private const float StatusToastDurationSeconds = 2.8f;
        private VisualElement _toastHost;
        private VisualElement _toastPill;
        private Label _toastLabel;
        private float _toastRemainingSeconds;
        private bool _isOpen;

        public event Action<bool> OnShopTutorialCompleted;
        public event Action OnTradeCompleted;
        public event Action<string, bool> OnStatusToast;

        private enum ShopTutorialTarget
        {
            FirstItemOrBuy = 0,
            SellMedallion = 1,
            SellJunkButton = 2,
            BalanceAndAffinity = 3
        }

        private readonly struct ShopTutorialStep
        {
            public readonly ShopTutorialTarget Target;
            public readonly string TitlePt, TitleEn;
            public readonly string BodyPt, BodyEn;
            public readonly string ActionPt, ActionEn;
            public ShopTutorialStep(
                ShopTutorialTarget target,
                string tPt, string tEn,
                string bPt, string bEn,
                string actPt, string actEn)
            {
                Target = target;
                TitlePt = tPt; TitleEn = tEn;
                BodyPt = bPt; BodyEn = bEn;
                ActionPt = actPt; ActionEn = actEn;
            }
        }

        // 4 passos curtos e PRÁTICOS (padrão AAA: pouco texto, foco com desfoque e ação real na UI)
        private static readonly ShopTutorialStep[] ShopTutorialSteps =
        {
            new ShopTutorialStep(
                ShopTutorialTarget.FirstItemOrBuy,
                "Inspecionar & Comprar",
                "Inspect & Buy",
                "Clique no item destacado para ver os atributos à direita ou compre direto aqui.",
                "Click the highlighted item to inspect its stats or buy it directly here.",
                "> PRATIQUE: Clique no item ou em COMPRAR",
                "> TRY IT: Click the item or BUY"
            ),
            new ShopTutorialStep(
                ShopTutorialTarget.SellMedallion,
                "Trocar para Vender",
                "Switch to Sell",
                "Converta equipamentos sobrando e espólios da mochila em SOB.",
                "Turn spare gear and loot from your backpack into SOB.",
                "> PRATIQUE: Clique em VENDER (ou aperte E)",
                "> TRY IT: Click SELL (or press E)"
            ),
            new ShopTutorialStep(
                ShopTutorialTarget.SellJunkButton,
                "Vender Sucata em 1 Clique",
                "Sell Junk in 1 Click",
                "Limpe todos os itens descartáveis de uma vez para manter a mochila leve.",
                "Clear all disposable junk at once to keep your backpack light.",
                "> PRATIQUE: Clique em VENDER SUCATA",
                "> TRY IT: Click SELL JUNK"
            ),
            new ShopTutorialStep(
                ShopTutorialTarget.BalanceAndAffinity,
                "Saldo & Afinidade",
                "Balance & Affinity",
                "Cada negócio sobe sua Afinidade com Gurim Korr e libera descontos permanentes.",
                "Every trade raises your Affinity with Gurim Korr for permanent discounts.",
                "> Tudo pronto! Equipe-se para o Colosso Subterrâneo.",
                "> All set! Gear up for the Subterranean Colossus."
            )
        };

        /// <summary>Estado lógico: true apenas enquanto a loja está aberta.</summary>
        public bool IsOpen => _isOpen;

        /// <summary>True enquanto o overlay do tutorial do shopping está aberto sobre a loja.</summary>
        public bool IsShopTutorialOpen => _isTutorialOpen;

        /// <summary>Índice atual do passo do tutorial prático (0..3).</summary>
        public int CurrentTutorialStepIndex => _tutorialStepIndex;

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

            EnsureUi();
            _isOpen = true;
            if (_overlay != null)
            {
                RebuildShopView();
                PanelTransitionAnimator.Show(_overlay);
                bool shouldShowTutorial = _overrideShop == null &&
                                          _session?.Chapter01Trilogy != null &&
                                          !_session.Chapter01Trilogy.KoorDwarfShopTutorialCompleted &&
                                          (_session.CenarioCBossDilemma == null || !_session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk);
                if (shouldShowTutorial)
                    OpenShopTutorial();
                else
                    HideShopTutorialVisual();
            }
        }

        public void Close()
        {
            HideStatusToast();
            HideShopTutorialVisual();
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            bool wasOpen = _isOpen;
            _isOpen = false;
            if (_overlay != null)
                PanelTransitionAnimator.Hide(_overlay);

            if (wasOpen)
                PlanetDiscover.Presentation.Input.UIInputBlocker.SwallowPointer();

            var cb = _onClosed;
            _onClosed = null;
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
            _tutorialStepBadge = null;
            _tutorialTitle = null;
            _tutorialBody = null;
            _tutorialTip = null;
            _tutorialPrevBtn = null;
            _tutorialNextBtn = null;
            _tutorialSkipBtn = null;
            _toastHost = null;
            _toastPill = null;
            _toastLabel = null;
            _toastRemainingSeconds = 0f;
            _isTutorialOpen = false;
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
                    CompleteShopTutorial();
                    return;
                }
                Close();
                return;
            }

            if (_isTutorialOpen)
            {
                // Permite praticar Q/E diretamente no passo "Trocar para Vender"!
                if (_shopView != null && !_shopView.IsSearchFocused &&
                    _tutorialStepIndex == 1 &&
                    (DesktopInputRouter.WasTabPrevPressed() || DesktopInputRouter.WasTabNextPressed()))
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
            _overlay.style.backgroundColor = new Color(0.015f, 0.02f, 0.03f, 0.84f);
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
            if (_tutorialOverlay == null) BuildShopTutorialOverlay();
            if (_tutorialOverlay == null) return;
            _tutorialStepIndex = 0;
            _isTutorialOpen = true;
            _tutorialOverlay.style.display = DisplayStyle.Flex;
            _tutorialOverlay.BringToFront();
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.Tutorial);
            RefreshShopTutorialContent();
        }

        public void AdvanceShopTutorial()
        {
            if (!_isTutorialOpen) return;
            if (_tutorialStepIndex + 1 < ShopTutorialSteps.Length)
            {
                _tutorialStepIndex++;
                RefreshShopTutorialContent();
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
            RefreshShopTutorialContent();
        }

        public void CompleteShopTutorial()
        {
            HideShopTutorialVisual();
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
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
            bool newlyCompleted = _session?.Chapter01Trilogy != null &&
                                  _session.Chapter01Trilogy.CompleteKoorDwarfShopTutorial();
            OnShopTutorialCompleted?.Invoke(newlyCompleted);
        }

        private void HideShopTutorialVisual()
        {
            _isTutorialOpen = false;
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            DetachPendingTutorialGeoTarget();
            _tutorialCoach?.ClearFocus();
            if (_tutorialOverlay != null)
                _tutorialOverlay.style.display = DisplayStyle.None;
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

            // Cartão compacto flutuante AAA (376px, obsidiana limpa com fluxo sutil — acoplado ao lado do foco!)
            _tutorialCard = new VisualElement
            {
                name = "KoorShopTutorialCard",
                pickingMode = PickingMode.Position
            };
            _tutorialCard.style.position = Position.Absolute;
            _tutorialCard.style.width = 376;
            _tutorialCard.style.maxWidth = Length.Percent(90);
            _tutorialCard.style.maxHeight = Length.Percent(90);
            _tutorialCard.style.overflow = Overflow.Hidden;
            _tutorialCard.style.paddingLeft = 20;
            _tutorialCard.style.paddingRight = 20;
            _tutorialCard.style.paddingTop = 16;
            _tutorialCard.style.paddingBottom = 16;
            _tutorialCard.style.flexDirection = FlexDirection.Column;
            _tutorialCard.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            var cardSkin = CosmicSkin.Attach(_tutorialCard, CosmicSurface.Panel, CosmicTheme.Gold);
            cardSkin.DeepObsidianFill = true;
            cardSkin.Chamfer = 10f;
            cardSkin.GlowPad = 8f;

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 8;

            var kicker = new Label("GUIA DA LOJA") { name = "KoorShopTutorialKicker", pickingMode = PickingMode.Ignore };
            kicker.style.fontSize = 11;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.letterSpacing = 1.6f;
            kicker.style.color = CosmicTheme.Cyan;
            topRow.Add(kicker);

            var stepCluster = new VisualElement { pickingMode = PickingMode.Ignore };
            stepCluster.style.flexDirection = FlexDirection.Row;
            stepCluster.style.alignItems = Align.Center;

            _tutorialDotsRow = new VisualElement { name = "KoorShopTutorialDots", pickingMode = PickingMode.Ignore };
            _tutorialDotsRow.style.flexDirection = FlexDirection.Row;
            _tutorialDotsRow.style.alignItems = Align.Center;
            _tutorialDotsRow.style.marginRight = 8;
            stepCluster.Add(_tutorialDotsRow);

            _tutorialStepBadge = new Label("1 / 4") { name = "KoorShopTutorialStepBadge", pickingMode = PickingMode.Ignore };
            _tutorialStepBadge.style.fontSize = 11;
            _tutorialStepBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialStepBadge.style.color = CosmicTheme.Gold;
            stepCluster.Add(_tutorialStepBadge);
            topRow.Add(stepCluster);
            _tutorialCard.Add(topRow);

            _tutorialTitle = new Label { name = "KoorShopTutorialTitle", pickingMode = PickingMode.Ignore };
            _tutorialTitle.style.fontSize = 19;
            _tutorialTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialTitle.style.color = new Color(0.96f, 0.92f, 0.80f, 1f);
            _tutorialTitle.style.whiteSpace = WhiteSpace.Normal;
            _tutorialTitle.style.marginBottom = 6;
            _tutorialCard.Add(_tutorialTitle);

            _tutorialBody = new Label { name = "KoorShopTutorialBody", pickingMode = PickingMode.Ignore };
            _tutorialBody.style.fontSize = 13.5f;
            _tutorialBody.style.color = new Color(0.82f, 0.88f, 0.96f, 1f);
            _tutorialBody.style.whiteSpace = WhiteSpace.Normal;
            _tutorialBody.style.marginBottom = 12;
            _tutorialCard.Add(_tutorialBody);

            // Pílula de ação prática (objetivo imediato em 1 linha)
            var tipBox = new VisualElement { pickingMode = PickingMode.Ignore };
            tipBox.style.backgroundColor = new Color(0.035f, 0.085f, 0.135f, 0.92f);
            tipBox.style.borderLeftWidth = 2.5f;
            tipBox.style.borderLeftColor = CosmicTheme.Cyan;
            tipBox.style.paddingLeft = 10;
            tipBox.style.paddingRight = 10;
            tipBox.style.paddingTop = 7;
            tipBox.style.paddingBottom = 7;
            tipBox.style.borderTopRightRadius = 5;
            tipBox.style.borderBottomRightRadius = 5;
            tipBox.style.marginBottom = 14;

            _tutorialTip = new Label { name = "KoorShopTutorialTip", pickingMode = PickingMode.Ignore };
            _tutorialTip.style.fontSize = 12;
            _tutorialTip.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialTip.style.color = new Color(0.54f, 0.92f, 1f, 1f);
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
                text = "Pular"
            };
            _tutorialSkipBtn.AddToClassList("pd-tw-btn");
            _tutorialSkipBtn.AddToClassList("pd-tw-btn-slate");
            _tutorialSkipBtn.style.height = 34;
            _tutorialSkipBtn.style.fontSize = 11.5f;
            _tutorialSkipBtn.style.paddingLeft = 10;
            _tutorialSkipBtn.style.paddingRight = 10;
            btnRow.Add(_tutorialSkipBtn);

            var navGroup = new VisualElement();
            navGroup.style.flexDirection = FlexDirection.Row;
            navGroup.style.alignItems = Align.Center;

            _tutorialPrevBtn = new Button(PreviousShopTutorial)
            {
                name = "KoorShopTutorialPrevBtn",
                text = "Voltar"
            };
            _tutorialPrevBtn.AddToClassList("pd-tw-btn");
            _tutorialPrevBtn.AddToClassList("pd-tw-btn-cyan");
            _tutorialPrevBtn.style.height = 34;
            _tutorialPrevBtn.style.fontSize = 11.5f;
            _tutorialPrevBtn.style.paddingLeft = 10;
            _tutorialPrevBtn.style.paddingRight = 10;
            _tutorialPrevBtn.style.marginRight = 6;
            navGroup.Add(_tutorialPrevBtn);

            _tutorialNextBtn = new Button(AdvanceShopTutorial)
            {
                name = "KoorShopTutorialNextBtn",
                text = "Próximo"
            };
            _tutorialNextBtn.AddToClassList("pd-tw-btn");
            _tutorialNextBtn.AddToClassList("pd-tw-btn-gold");
            _tutorialNextBtn.style.height = 34;
            _tutorialNextBtn.style.fontSize = 12;
            _tutorialNextBtn.style.minWidth = 108;
            _tutorialNextBtn.style.paddingLeft = 14;
            _tutorialNextBtn.style.paddingRight = 14;
            navGroup.Add(_tutorialNextBtn);

            btnRow.Add(navGroup);
            _tutorialCard.Add(btnRow);

            _tutorialOverlay.Add(_tutorialCard);
            _tutorialCoach.BindCalloutCard(_tutorialCard, 376f);
            _overlay.Add(_tutorialOverlay);
        }

        private static bool IsElementVisibleForSpotlight(VisualElement el)
        {
            return el != null
                   && el.style.display != DisplayStyle.None
                   && el.resolvedStyle.display != DisplayStyle.None;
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

        private VisualElement ResolveShopTutorialTargetElement(ShopTutorialTarget target)
        {
            if (_shopView == null) return _windowHost;
            switch (target)
            {
                case ShopTutorialTarget.FirstItemOrBuy:
                    return _shopView.FirstItemCardElement
                           ?? _shopView.ListScrollElement
                           ?? _shopView.BuyMedallionElement
                           ?? _shopView.CategoryTabsElement;
                case ShopTutorialTarget.SellMedallion:
                    return _shopView.SellMedallionElement ?? _shopView.BuyMedallionElement;
                case ShopTutorialTarget.SellJunkButton:
                    return IsElementVisibleForSpotlight(_shopView.SellJunkButtonElement)
                        ? _shopView.SellJunkButtonElement
                        : (_shopView.SellMedallionElement ?? _shopView.ListScrollElement);
                case ShopTutorialTarget.BalanceAndAffinity:
                    return _shopView.BalanceAndAffinityElement ?? _shopView.InspectorElement;
                default:
                    return _windowHost;
            }
        }

        private void RefreshShopTutorialContent()
        {
            if (_tutorialOverlay == null) return;
            int idx = Mathf.Clamp(_tutorialStepIndex, 0, ShopTutorialSteps.Length - 1);
            EnsureRequiredShopModeForStep(idx);
            var step = ShopTutorialSteps[idx];
            bool last = idx >= ShopTutorialSteps.Length - 1;

            var kicker = _tutorialOverlay.Q<Label>("KoorShopTutorialKicker");
            if (kicker != null)
            {
                kicker.userData = PreLocalizedText.Marker;
                kicker.text = LocalizationCatalog.T("GUIA DA LOJA", "SHOP GUIDE");
            }
            if (_tutorialStepBadge != null)
            {
                _tutorialStepBadge.userData = PreLocalizedText.Marker;
                _tutorialStepBadge.text = $"{idx + 1}/{ShopTutorialSteps.Length}";
            }
            if (_tutorialTitle != null)
            {
                _tutorialTitle.userData = PreLocalizedText.Marker;
                _tutorialTitle.text = LocalizationCatalog.T(step.TitlePt, step.TitleEn);
            }
            if (_tutorialBody != null)
            {
                _tutorialBody.userData = PreLocalizedText.Marker;
                _tutorialBody.text = LocalizationCatalog.T(step.BodyPt, step.BodyEn);
            }
            if (_tutorialTip != null)
            {
                _tutorialTip.userData = PreLocalizedText.Marker;
                _tutorialTip.text = LocalizationCatalog.T(step.ActionPt, step.ActionEn);
            }
            if (_tutorialSkipBtn != null)
            {
                _tutorialSkipBtn.userData = PreLocalizedText.Marker;
                _tutorialSkipBtn.text = LocalizationCatalog.T("Pular", "Skip");
            }
            if (_tutorialPrevBtn != null)
            {
                _tutorialPrevBtn.userData = PreLocalizedText.Marker;
                _tutorialPrevBtn.text = LocalizationCatalog.T("Voltar", "Back");
                _tutorialPrevBtn.style.display = idx > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_tutorialNextBtn != null)
            {
                _tutorialNextBtn.userData = PreLocalizedText.Marker;
                _tutorialNextBtn.text = last
                    ? LocalizationCatalog.T("COMEÇAR!", "LET'S SHOP!")
                    : LocalizationCatalog.T("Próximo", "Next");
            }

            if (_tutorialDotsRow != null)
            {
                _tutorialDotsRow.Clear();
                for (int i = 0; i < ShopTutorialSteps.Length; i++)
                {
                    bool active = i == _tutorialStepIndex;
                    bool done = i < _tutorialStepIndex;
                    var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                    dot.style.width = active ? 16 : 6;
                    dot.style.height = 6;
                    dot.style.marginRight = 4;
                    dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius =
                        dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 3;
                    dot.style.backgroundColor = active
                        ? CosmicTheme.Gold
                        : (done ? new Color(0.24f, 0.88f, 0.66f, 0.85f) : new Color(0.45f, 0.56f, 0.72f, 0.35f));
                    _tutorialDotsRow.Add(dot);
                }
            }

            if (_tutorialCoach != null)
            {
                var targetEl = ResolveShopTutorialTargetElement(step.Target);
                Color accent = step.Target == ShopTutorialTarget.SellMedallion || step.Target == ShopTutorialTarget.BalanceAndAffinity
                    ? CosmicTheme.Gold
                    : CosmicTheme.Cyan;
                _tutorialCoach.FocusElement(targetEl, padding: 8f, accent: accent);
                ScheduleTutorialSpotlightSync(targetEl);
            }
        }

        private void BindShopTutorialEvents()
        {
            if (_shopView == null) return;
            _shopView.OnRowSelected += HandleShopRowSelected;
            _shopView.OnCategoryChanged += HandleShopCategoryChanged;
            _shopView.OnModeChanged += HandleShopModeChanged;
            _shopView.OnTradeActionPerformed += HandleShopTradeAction;
            _shopView.OnSellJunkPerformed += HandleShopSellJunk;
        }

        private void UnbindShopTutorialEvents()
        {
            if (_shopView == null) return;
            _shopView.OnRowSelected -= HandleShopRowSelected;
            _shopView.OnCategoryChanged -= HandleShopCategoryChanged;
            _shopView.OnModeChanged -= HandleShopModeChanged;
            _shopView.OnTradeActionPerformed -= HandleShopTradeAction;
            _shopView.OnSellJunkPerformed -= HandleShopSellJunk;
        }

        private void HandleShopRowSelected(UniversalShopRowModel _) => CompleteStepByPractice(0);
        private void HandleShopCategoryChanged(ShopCategoryFilter _) => CompleteStepByPractice(0);
        private void HandleShopModeChanged(ShopModeTab mode)
        {
            if (mode == ShopModeTab.Sell)
                CompleteStepByPractice(1);
        }
        private void HandleShopTradeAction(ShopModeTab mode, UniversalShopRowModel _, bool __)
        {
            if (mode == ShopModeTab.Buy) CompleteStepByPractice(0);
            else if (mode == ShopModeTab.Sell) CompleteStepByPractice(2);
        }
        private void HandleShopSellJunk(bool _) => CompleteStepByPractice(2);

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
                shopProvider: () => _overrideShop ?? _session?.KoorDwarfMerchant,
                theme: _theme ?? UniversalShopThemeSpec.CreateKoorCavernDwarf(),
                onCloseOrBack: Close,
                onTradeCompleted: HandleShopTradeCompleted,
                onStatusToast: ShowStatusToast);
            BindShopTutorialEvents();
            if (_isTutorialOpen)
                RefreshShopTutorialContent();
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
