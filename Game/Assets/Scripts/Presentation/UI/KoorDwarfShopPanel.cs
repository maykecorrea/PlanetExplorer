using System;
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
                "Aqui na Cidade do Koor você negocia com Gurim Korr usando Soberanos. Na coluna esquerda você alterna entre COMPRAR, VENDER e RECOMPRAR (Buy Back). No canto superior direito ficam seu retrato do mercador, seu saldo de Soberanos e a lotação da sua mochila.",
                "Here in Koor City you trade with Gurim Korr using Sovereigns. On the left column you switch between BUY, SELL, and BUY BACK. On the top right you see the merchant portrait, your Sovereigns balance, and your backpack capacity.",
                "Dica: use [Q] e [E] para alternar rapidamente entre Comprar, Vender e Recomprar.",
                "Tip: press [Q] and [E] to quickly switch between Buy, Sell, and Buy Back."
            ),
            new ShopTutorialStep(
                "Comprando Itens, Filtros & Inspeção",
                "Buying Items, Filters & Inspector",
                "Use as abas no topo (TODOS, CONSUMÍVEIS, MATERIAIS, EQUIPAMENTOS, OUTROS) e a barra de busca/ordenação para encontrar poções, anéis e recursos. Escolha a quantidade com [-], [+] ou [MAX] e clique em um item para comparar seus atributos no Painel de Inspeção à direita antes de clicar em COMPRAR.",
                "Use the top category tabs (ALL, CONSUMABLES, MATERIALS, EQUIPMENT, OTHER) and the search/sort bar to find potions, rings, and materials. Pick quantity with [-], [+], or [MAX] and click any item to inspect its stats on the right panel before clicking BUY.",
                "Dica: estoque de Poções de Vida e Mana antes de encarar o Colosso Subterrâneo!",
                "Tip: stock up on Health and Mana Potions before facing the Subterranean Colossus!"
            ),
            new ShopTutorialStep(
                "Vendendo Itens & Botão Vender Lixo",
                "Selling Items & Sell Junk Button",
                "Na aba VENDER você transforma equipamentos extras e espólios da mochila em Soberanos. Se a mochila estiver pesada, clique no botão [VENDER LIXO] na barra inferior para vender automaticamente todos os itens descartáveis de uma só vez.",
                "In the SELL tab you convert spare gear and loot from your backpack into Sovereigns. If your backpack is getting heavy, click the [SELL JUNK] button at the bottom bar to automatically sell all disposable junk items at once.",
                "Dica: manter a mochila abaixo do limite de peso evita penalidade de velocidade em combate.",
                "Tip: keeping your backpack under the weight limit avoids movement speed penalties in combat."
            ),
            new ShopTutorialStep(
                "Recompra (Buy Back) — Proteção Total",
                "Buy Back — Mistake Protection",
                "Vendeu um equipamento ou consumível sem querer? Abra a aba BUY BACK (+5%) na coluna esquerda! Os itens vendidos recentemente ficam guardados lá para você recomprar antes de deixar a área.",
                "Accidentally sold an item or piece of gear? Open the BUY BACK (+5%) tab on the left column! Recently sold items stay listed there so you can buy them back before leaving the area.",
                "Dica: o histórico de Recompra é limpo quando você muda de grande região/nave.",
                "Tip: Buy Back history clears when you travel to another major region or ship."
            ),
            new ShopTutorialStep(
                "Preços, Afinidade & Descontos Permanentes",
                "Pricing, Affinity & Permanent Discounts",
                "Cada compra e venda aumenta sua barra de AFINIDADE com o mercador (abaixo do seu saldo de Soberanos), desbloqueando descontos permanentes a cada novo nível! Na caverna os itens têm taxa de expedição, enquanto na Nave-Mãe o Anão opera com 0% de taxa e libera a Oficina do Ferreiro (Forja +0→+11 e Gemas).",
                "Every purchase and sale raises your merchant AFFINITY bar (below your Sovereigns balance), unlocking permanent discounts at each level! Cavern expedition prices include a small markup, whereas on the Mothership the Dwarf charges 0% markup and unlocks the Blacksmith Forge (+0→+11 & Gems).",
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
                if (DesktopInputRouter.WasTabPrevPressed())
                    _shopView.CycleMode(-1);
                else if (DesktopInputRouter.WasTabNextPressed())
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
            _tutorialOverlay.style.backgroundColor = new Color(0.01f, 0.015f, 0.03f, 0.78f);
            _tutorialOverlay.style.alignItems = Align.Center;
            _tutorialOverlay.style.justifyContent = Justify.Center;
            _tutorialOverlay.style.display = DisplayStyle.None;
            _tutorialOverlay.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());

            var card = new VisualElement { name = "KoorShopTutorialCard" };
            card.style.width = 760;
            card.style.maxWidth = Length.Percent(90);
            card.style.backgroundColor = new Color(0.055f, 0.075f, 0.12f, 0.98f);
            card.style.borderTopWidth = 2;
            card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2;
            card.style.borderRightWidth = 2;
            Color goldBorder = new Color(0.88f, 0.72f, 0.34f, 0.95f);
            card.style.borderTopColor = goldBorder;
            card.style.borderBottomColor = goldBorder;
            card.style.borderLeftColor = goldBorder;
            card.style.borderRightColor = goldBorder;
            card.style.borderTopLeftRadius = 12;
            card.style.borderTopRightRadius = 12;
            card.style.borderBottomLeftRadius = 12;
            card.style.borderBottomRightRadius = 12;
            card.style.paddingLeft = 28;
            card.style.paddingRight = 28;
            card.style.paddingTop = 24;
            card.style.paddingBottom = 22;
            card.style.flexDirection = FlexDirection.Column;

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 10;

            var kicker = new Label("TUTORIAL DO SHOPPING") { name = "KoorShopTutorialKicker" };
            kicker.style.fontSize = 12;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.color = new Color(0.42f, 0.86f, 1.0f, 1f);
            topRow.Add(kicker);

            _tutorialStepBadge = new Label("1 / 5") { name = "KoorShopTutorialStepBadge" };
            _tutorialStepBadge.style.fontSize = 12;
            _tutorialStepBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialStepBadge.style.color = new Color(0.95f, 0.80f, 0.42f, 1f);
            topRow.Add(_tutorialStepBadge);
            card.Add(topRow);

            _tutorialTitle = new Label { name = "KoorShopTutorialTitle" };
            _tutorialTitle.style.fontSize = 24;
            _tutorialTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialTitle.style.color = new Color(0.98f, 0.93f, 0.80f, 1f);
            _tutorialTitle.style.whiteSpace = WhiteSpace.Normal;
            _tutorialTitle.style.marginBottom = 14;
            card.Add(_tutorialTitle);

            _tutorialBody = new Label { name = "KoorShopTutorialBody" };
            _tutorialBody.style.fontSize = 16;
            _tutorialBody.style.color = new Color(0.88f, 0.92f, 0.98f, 1f);
            _tutorialBody.style.whiteSpace = WhiteSpace.Normal;
            _tutorialBody.style.marginBottom = 16;
            card.Add(_tutorialBody);

            var tipBox = new VisualElement();
            tipBox.style.backgroundColor = new Color(0.08f, 0.14f, 0.22f, 0.92f);
            tipBox.style.borderLeftWidth = 3;
            tipBox.style.borderLeftColor = new Color(0.32f, 0.86f, 1f, 0.95f);
            tipBox.style.paddingLeft = 14;
            tipBox.style.paddingRight = 14;
            tipBox.style.paddingTop = 10;
            tipBox.style.paddingBottom = 10;
            tipBox.style.borderTopRightRadius = 6;
            tipBox.style.borderBottomRightRadius = 6;
            tipBox.style.marginBottom = 22;

            _tutorialTip = new Label { name = "KoorShopTutorialTip" };
            _tutorialTip.style.fontSize = 14;
            _tutorialTip.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tutorialTip.style.color = new Color(0.55f, 0.92f, 1f, 1f);
            _tutorialTip.style.whiteSpace = WhiteSpace.Normal;
            tipBox.Add(_tutorialTip);
            card.Add(tipBox);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.SpaceBetween;
            btnRow.style.alignItems = Align.Center;

            _tutorialSkipBtn = PDDesignSystem.CreateButton("PULAR TUTORIAL", PDButtonStyle.Ghost, CompleteShopTutorial, 44);
            _tutorialSkipBtn.name = "KoorShopTutorialSkipBtn";
            _tutorialSkipBtn.style.minWidth = 155;
            btnRow.Add(_tutorialSkipBtn);

            var navGroup = new VisualElement();
            navGroup.style.flexDirection = FlexDirection.Row;
            navGroup.style.alignItems = Align.Center;

            _tutorialPrevBtn = PDDesignSystem.CreateButton("ANTERIOR", PDButtonStyle.Ghost, PreviousShopTutorial, 44);
            _tutorialPrevBtn.name = "KoorShopTutorialPrevBtn";
            _tutorialPrevBtn.style.minWidth = 130;
            _tutorialPrevBtn.style.marginRight = 10;
            navGroup.Add(_tutorialPrevBtn);

            _tutorialNextBtn = PDDesignSystem.CreateButton("PRÓXIMO", PDButtonStyle.Gold, AdvanceShopTutorial, 44);
            _tutorialNextBtn.name = "KoorShopTutorialNextBtn";
            _tutorialNextBtn.style.minWidth = 175;
            navGroup.Add(_tutorialNextBtn);

            btnRow.Add(navGroup);
            card.Add(btnRow);

            _tutorialOverlay.Add(card);
            _overlay.Add(_tutorialOverlay);
        }

        private void RefreshShopTutorialContent()
        {
            if (_tutorialOverlay == null) return;
            var step = ShopTutorialSteps[Mathf.Clamp(_tutorialStepIndex, 0, ShopTutorialSteps.Length - 1)];
            bool last = _tutorialStepIndex >= ShopTutorialSteps.Length - 1;
            var kicker = _tutorialOverlay.Q<Label>("KoorShopTutorialKicker");
            if (kicker != null)
                kicker.text = LocalizationCatalog.T("TUTORIAL DO SHOPPING", "SHOP TUTORIAL");
            if (_tutorialStepBadge != null)
                _tutorialStepBadge.text = LocalizationCatalog.T(
                    $"PASSO {_tutorialStepIndex + 1} DE {ShopTutorialSteps.Length}",
                    $"STEP {_tutorialStepIndex + 1} OF {ShopTutorialSteps.Length}");
            if (_tutorialTitle != null)
                _tutorialTitle.text = LocalizationCatalog.T(step.TitlePt, step.TitleEn);
            if (_tutorialBody != null)
                _tutorialBody.text = LocalizationCatalog.T(step.BodyPt, step.BodyEn);
            if (_tutorialTip != null)
                _tutorialTip.text = LocalizationCatalog.T(step.TipPt, step.TipEn);
            if (_tutorialSkipBtn != null)
                _tutorialSkipBtn.text = LocalizationCatalog.T("PULAR TUTORIAL", "SKIP TUTORIAL");
            if (_tutorialPrevBtn != null)
            {
                _tutorialPrevBtn.text = LocalizationCatalog.T("ANTERIOR", "BACK");
                _tutorialPrevBtn.style.display = _tutorialStepIndex > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_tutorialNextBtn != null)
            {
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
