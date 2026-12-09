using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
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
        private readonly List<VisualElement> _tutorialProgressSegments = new List<VisualElement>();
        private Label _tutorialStepBadge;
        private Label _tutorialTitle;
        private Label _tutorialBody;
        private Label _tutorialTip;
        private Button _tutorialPrevBtn;
        private Button _tutorialNextBtn;
        private Button _tutorialSkipBtn;
        private int _tutorialStepIndex;
        private bool _isTutorialOpen;
        private bool _isOpen;

        public event Action<bool> OnShopTutorialCompleted;

        private readonly struct ShopTutorialStep
        {
            public readonly string TitlePt, TitleEn;
            public readonly string BodyPt, BodyEn;
            public readonly string TipPt, TipEn;
            public ShopTutorialStep(string tPt, string tEn, string bPt, string bEn, string tipPt, string tipEn)
            {
                TitlePt = tPt; TitleEn = tEn; BodyPt = bPt; BodyEn = bEn; TipPt = tipPt; TipEn = tipEn;
            }
        }

        private static readonly ShopTutorialStep[] ShopTutorialSteps =
        {
            new ShopTutorialStep(
                "Bem-vindo ao Shopping do Anão!",
                "Welcome to the Dwarf's Shop!",
                "Aqui na Cidade do Koor você negocia com Gurim Korr usando Soberanos. Na coluna esquerda você alterna entre COMPRAR, VENDER e BUY BACK (Recompra). No topo direito ficam o retrato do mercador, seu saldo de Soberanos e a lotação da sua mochila.",
                "Here in Koor City you trade with Gurim Korr using Sovereigns. On the left column you switch between BUY, SELL, and BUY BACK. On the top right you see the merchant portrait, your Sovereigns balance, and your backpack capacity.",
                "Dica: use [Q] e [E] (ou LB/RB no controle) para alternar rapidamente entre Comprar, Vender e Buy Back.",
                "Tip: press [Q] and [E] (or LB/RB on controller) to quickly switch between Buy, Sell, and Buy Back."
            ),
            new ShopTutorialStep(
                "Comprando Itens, Filtros & Inspeção",
                "Buying Items, Filters & Inspector",
                "Use as abas no topo (TODOS, CONSUMÍVEIS, MATERIAIS, EQUIPAMENTOS, OUTROS) e a barra de busca/ordenação para encontrar poções, anéis e recursos. Escolha a quantidade com [-], [+] ou [MÁX] e clique em um item para comparar seus atributos no Painel de Inspeção à direita antes de clicar em COMPRAR.",
                "Use the top category tabs (ALL, CONSUMABLES, MATERIALS, EQUIPMENT, OTHER) and the search/sort bar to find potions, rings, and materials. Pick quantity with [-], [+], or [MAX] and click any item to inspect its stats on the right panel before clicking BUY.",
                "Dica: estoque Poções de Vida e Mana antes de encarar o Colosso Subterrâneo!",
                "Tip: stock up on Health and Mana Potions before facing the Subterranean Colossus!"
            ),
            new ShopTutorialStep(
                "Vendendo Itens & Botão Vender Sucata",
                "Selling Items & Sell Junk Button",
                "Na aba VENDER você transforma equipamentos extras e espólios da mochila em Soberanos. Se a mochila estiver pesada, clique no botão [VENDER SUCATA] na barra inferior para vender automaticamente todos os itens descartáveis de uma só vez.",
                "In the SELL tab you convert spare gear and loot from your backpack into Sovereigns. If your backpack is getting heavy, click the [SELL JUNK] button at the bottom bar to automatically sell all disposable junk items at once.",
                "Dica: manter a mochila abaixo do limite de peso evita penalidade de velocidade em combate.",
                "Tip: keeping your backpack under the weight limit avoids movement speed penalties in combat."
            ),
            new ShopTutorialStep(
                "Recompra (Buy Back) — Proteção Total",
                "Buy Back — Mistake Protection",
                "Vendeu um equipamento ou consumível sem querer? Abra a aba BUY BACK (+5%) na coluna esquerda! Os itens vendidos recentemente ficam guardados lá para você recomprar antes de deixar a área.",
                "Accidentally sold an item or piece of gear? Open the BUY BACK (+5%) tab on the left column! Recently sold items stay listed there so you can buy them back before leaving the area.",
                "Dica: o histórico de Recompra é limpo quando você muda de grande região ou sai da Nave-Mãe.",
                "Tip: Buy Back history clears when you travel to another major region or leave the Mothership."
            ),
            new ShopTutorialStep(
                "Preços, Afinidade & Descontos Permanentes",
                "Pricing, Affinity & Permanent Discounts",
                "Cada compra e venda aumenta sua barra de AFINIDADE com o mercador (abaixo do seu saldo de Soberanos), desbloqueando descontos permanentes a cada novo nível! Na caverna os itens têm taxa de expedição, enquanto na Nave-Mãe o Anão opera com 0% de taxa e libera a Oficina do Ferreiro (Forja +0→+11, Gemas e Desmontar).",
                "Every purchase and sale raises your merchant AFFINITY bar (below your Sovereigns balance), unlocking permanent discounts at each level! Cavern expedition prices include a small markup, whereas on the Mothership the Dwarf charges 0% markup and unlocks the Blacksmith Workshop (Forge +0→+11, Gems & Dismantle).",
                "Pronto! Agora você já domina o Shopping — equipe-se bem e siga para o BOSS Colosso Subterrâneo!",
                "All set! Now you know everything about the Shop — gear up and head to the Subterranean Colossus BOSS!"
            )
        };

        /// <summary>Estado lógico: true apenas enquanto a loja está aberta.</summary>
        public bool IsOpen => _isOpen;

        /// <summary>True enquanto o overlay do tutorial do shopping está aberto sobre a loja.</summary>
        public bool IsShopTutorialOpen => _isTutorialOpen;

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
            HideShopTutorialVisual();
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

        private void OnDestroy()
        {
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
            _tutorialStepBadge = null;
            _tutorialTitle = null;
            _tutorialBody = null;
            _tutorialTip = null;
            _tutorialPrevBtn = null;
            _tutorialNextBtn = null;
            _tutorialSkipBtn = null;
            _isTutorialOpen = false;
        }

        private void Update()
        {
            if (!_isOpen) return;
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
            bool newlyCompleted = _session?.Chapter01Trilogy != null &&
                                  _session.Chapter01Trilogy.CompleteKoorDwarfShopTutorial();
            OnShopTutorialCompleted?.Invoke(newlyCompleted);
        }

        private void HideShopTutorialVisual()
        {
            _isTutorialOpen = false;
            if (_tutorialOverlay != null)
                _tutorialOverlay.style.display = DisplayStyle.None;
        }

        private void BuildShopTutorialOverlay()
        {
            if (_overlay == null || _tutorialOverlay != null) return;

            _tutorialOverlay = new VisualElement { name = "KoorShopTutorialOverlay" };
            _tutorialOverlay.style.position = Position.Absolute;
            _tutorialOverlay.style.left = 0;
            _tutorialOverlay.style.top = 0;
            _tutorialOverlay.style.right = 0;
            _tutorialOverlay.style.bottom = 0;
            _tutorialOverlay.style.backgroundColor = new Color(0.01f, 0.016f, 0.032f, 0.80f);
            _tutorialOverlay.style.alignItems = Align.Center;
            _tutorialOverlay.style.justifyContent = Justify.Center;
            _tutorialOverlay.style.display = DisplayStyle.None;
            _tutorialOverlay.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());

            var card = new VisualElement { name = "KoorShopTutorialCard" };
            card.AddToClassList("pd-tut-card");
            card.style.position = Position.Relative;
            card.style.width = 740;
            card.style.maxWidth = Length.Percent(90);
            card.style.backgroundColor = new Color(0.031f, 0.047f, 0.086f, 0.96f);
            card.style.borderTopWidth = 2.5f;
            card.style.borderBottomWidth = 1f;
            card.style.borderLeftWidth = 1f;
            card.style.borderRightWidth = 1f;
            card.style.borderTopColor = new Color(0.22f, 0.74f, 0.97f, 0.90f);
            Color subtleSlate = new Color(0.58f, 0.64f, 0.72f, 0.24f);
            card.style.borderBottomColor = subtleSlate;
            card.style.borderLeftColor = subtleSlate;
            card.style.borderRightColor = subtleSlate;
            card.style.borderTopLeftRadius = 16;
            card.style.borderTopRightRadius = 16;
            card.style.borderBottomLeftRadius = 16;
            card.style.borderBottomRightRadius = 16;
            card.style.paddingLeft = 28;
            card.style.paddingRight = 28;
            card.style.paddingTop = 22;
            card.style.paddingBottom = 20;
            card.style.flexDirection = FlexDirection.Column;

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 10;

            var kicker = new Label("TUTORIAL DO SHOPPING") { name = "KoorShopTutorialKicker" };
            kicker.AddToClassList("pd-tut-kicker");
            topRow.Add(kicker);

            _tutorialStepBadge = new Label("PASSO 1 DE 5") { name = "KoorShopTutorialStepBadge" };
            _tutorialStepBadge.style.fontSize = 11;
            _tutorialStepBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialStepBadge.style.letterSpacing = 1f;
            _tutorialStepBadge.style.color = new Color(0.96f, 0.80f, 0.42f, 1f);
            _tutorialStepBadge.style.backgroundColor = new Color(0.96f, 0.78f, 0.32f, 0.12f);
            _tutorialStepBadge.style.borderTopLeftRadius = 999;
            _tutorialStepBadge.style.borderTopRightRadius = 999;
            _tutorialStepBadge.style.borderBottomLeftRadius = 999;
            _tutorialStepBadge.style.borderBottomRightRadius = 999;
            _tutorialStepBadge.style.paddingLeft = 10;
            _tutorialStepBadge.style.paddingRight = 10;
            _tutorialStepBadge.style.paddingTop = 3;
            _tutorialStepBadge.style.paddingBottom = 3;
            topRow.Add(_tutorialStepBadge);
            card.Add(topRow);

            // Barra segmentada de progresso (5 passos)
            var progressBar = new VisualElement { name = "KoorShopTutorialProgress" };
            progressBar.AddToClassList("pd-tut-progress");
            _tutorialProgressSegments.Clear();
            for (int i = 0; i < ShopTutorialSteps.Length; i++)
            {
                var seg = new VisualElement { name = "KoorShopTutorialProgressSeg_" + i };
                seg.AddToClassList("pd-tut-progress-seg");
                progressBar.Add(seg);
                _tutorialProgressSegments.Add(seg);
            }
            card.Add(progressBar);

            _tutorialTitle = new Label { name = "KoorShopTutorialTitle" };
            _tutorialTitle.AddToClassList("pd-tut-title");
            _tutorialTitle.style.fontSize = 23;
            _tutorialTitle.style.marginBottom = 10;
            card.Add(_tutorialTitle);

            var divider = new VisualElement();
            divider.AddToClassList("pd-tut-divider");
            card.Add(divider);

            _tutorialBody = new Label { name = "KoorShopTutorialBody" };
            _tutorialBody.AddToClassList("pd-tut-body");
            _tutorialBody.style.fontSize = 15;
            _tutorialBody.style.marginBottom = 14;
            card.Add(_tutorialBody);

            var tipBox = new VisualElement();
            tipBox.AddToClassList("pd-tut-footer");
            tipBox.style.marginTop = 0;
            tipBox.style.marginBottom = 20;

            _tutorialTip = new Label { name = "KoorShopTutorialTip" };
            _tutorialTip.style.fontSize = 13.5f;
            _tutorialTip.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialTip.style.color = new Color(0.66f, 0.93f, 1f, 1f);
            _tutorialTip.style.whiteSpace = WhiteSpace.Normal;
            tipBox.Add(_tutorialTip);
            card.Add(tipBox);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.SpaceBetween;
            btnRow.style.alignItems = Align.Center;

            _tutorialSkipBtn = new Button(CompleteShopTutorial)
            {
                name = "KoorShopTutorialSkipBtn",
                text = "PULAR TUTORIAL"
            };
            _tutorialSkipBtn.AddToClassList("pd-tw-btn");
            _tutorialSkipBtn.AddToClassList("pd-tw-btn-slate");
            _tutorialSkipBtn.style.minWidth = 148;
            _tutorialSkipBtn.style.height = 40;
            btnRow.Add(_tutorialSkipBtn);

            var navGroup = new VisualElement();
            navGroup.style.flexDirection = FlexDirection.Row;
            navGroup.style.alignItems = Align.Center;

            _tutorialPrevBtn = new Button(PreviousShopTutorial)
            {
                name = "KoorShopTutorialPrevBtn",
                text = "ANTERIOR"
            };
            _tutorialPrevBtn.AddToClassList("pd-tw-btn");
            _tutorialPrevBtn.AddToClassList("pd-tw-btn-cyan");
            _tutorialPrevBtn.style.minWidth = 122;
            _tutorialPrevBtn.style.height = 40;
            _tutorialPrevBtn.style.marginRight = 8;
            navGroup.Add(_tutorialPrevBtn);

            _tutorialNextBtn = new Button(AdvanceShopTutorial)
            {
                name = "KoorShopTutorialNextBtn",
                text = "PRÓXIMO"
            };
            _tutorialNextBtn.AddToClassList("pd-tw-btn");
            _tutorialNextBtn.AddToClassList("pd-tw-btn-gold");
            _tutorialNextBtn.style.minWidth = 172;
            _tutorialNextBtn.style.height = 40;
            navGroup.Add(_tutorialNextBtn);

            btnRow.Add(navGroup);
            card.Add(btnRow);

            _tutorialOverlay.Add(card);
            _overlay.Add(_tutorialOverlay);
        }

        private void RefreshShopTutorialContent()
        {
            if (_tutorialOverlay == null) return;
            int idx = Mathf.Clamp(_tutorialStepIndex, 0, ShopTutorialSteps.Length - 1);
            var step = ShopTutorialSteps[idx];
            bool last = idx >= ShopTutorialSteps.Length - 1;
            var kicker = _tutorialOverlay.Q<Label>("KoorShopTutorialKicker");
            if (kicker != null)
            {
                kicker.userData = PreLocalizedText.Marker;
                kicker.text = LocalizationCatalog.T("TUTORIAL DO SHOPPING", "SHOP TUTORIAL");
            }
            if (_tutorialStepBadge != null)
            {
                _tutorialStepBadge.userData = PreLocalizedText.Marker;
                _tutorialStepBadge.text = LocalizationCatalog.T(
                    $"PASSO {idx + 1} DE {ShopTutorialSteps.Length}",
                    $"STEP {idx + 1} OF {ShopTutorialSteps.Length}");
            }
            for (int i = 0; i < _tutorialProgressSegments.Count; i++)
            {
                var seg = _tutorialProgressSegments[i];
                seg.EnableInClassList("pd-tut-progress-seg--done", i < idx);
                seg.EnableInClassList("pd-tut-progress-seg--active", i == idx);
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
                _tutorialTip.text = LocalizationCatalog.T(step.TipPt, step.TipEn);
            }
            if (_tutorialSkipBtn != null)
            {
                _tutorialSkipBtn.userData = PreLocalizedText.Marker;
                _tutorialSkipBtn.text = LocalizationCatalog.T("PULAR TUTORIAL", "SKIP TUTORIAL");
            }
            if (_tutorialPrevBtn != null)
            {
                _tutorialPrevBtn.userData = PreLocalizedText.Marker;
                _tutorialPrevBtn.text = LocalizationCatalog.T("ANTERIOR", "BACK");
                _tutorialPrevBtn.style.display = idx > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_tutorialNextBtn != null)
            {
                _tutorialNextBtn.userData = PreLocalizedText.Marker;
                _tutorialNextBtn.text = last
                    ? LocalizationCatalog.T("ENTENDI, COMEÇAR!", "GOT IT, LET'S SHOP!")
                    : LocalizationCatalog.T("PRÓXIMO", "NEXT");
            }
        }

        private void RebuildShopView()
        {
            if (_windowHost == null) return;
            _shopView = new UniversalNpcShopView(
                host: _windowHost,
                sessionProvider: () => _session,
                shopProvider: () => _overrideShop ?? _session?.KoorDwarfMerchant,
                theme: _theme ?? UniversalShopThemeSpec.CreateKoorCavernDwarf(),
                onCloseOrBack: Close,
                onTradeCompleted: null,
                onStatusToast: null);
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
