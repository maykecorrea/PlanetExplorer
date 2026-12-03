using System;
using PlanetDiscover.Backend;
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
        private bool _isOpen;

        /// <summary>Estado lógico: true apenas enquanto a loja está aberta.</summary>
        public bool IsOpen => _isOpen;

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
            }
        }

        public void Close()
        {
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
        }

        private void Update()
        {
            if (!_isOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();

            if (DesktopInputRouter.WasCloseModalPressed())
            {
                Close();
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
            PanelTransitionAnimator.SetZoomTarget(_overlay, _windowHost);

            _root.Add(_overlay);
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
