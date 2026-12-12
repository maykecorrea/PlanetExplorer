using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Online;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Dock persistente AAA do Chat Global Online com 3 abas oficiais:
    /// <c>CHAT</c> (Global) · <c>TRADE</c> (Comércio com vínculo de item da mochila + preço em Soberanos) · <c>CLAN</c> (Privado do Clã),
    /// mais botão rápido <c>⚔ CLÃ</c> que abre o <see cref="ClanManagementModalPanel"/>.
    ///
    /// - Reutiliza o tema global <see cref="GlobalCosmicChatTheme"/> + <c>UI/GlobalOnlineChatAndClans.uss</c>;
    /// - Posicionado no canto inferior esquerdo acima da Barra de EXP Cósmica sem cobrir HP/MP, minimapa ou party;
    /// - Trava teclas de gameplay (<see cref="UIInputBlocker"/>) apenas enquanto o jogador está digitando no campo;
    /// - Oculta-se automaticamente em telas de Login/Idioma, Cutscenes de Vídeo e modais Full Screen.
    /// </summary>
    public sealed class GlobalOnlineChatOverlay : MonoBehaviour
    {
        public const int OverlaySortingOrder = 9840;
        public const string StyleSheetResource = "UI/GlobalOnlineChatAndClans";
        private const string ChatTypingOwner = "GlobalOnlineChatInput";
        private const float ExpandedPollSeconds = 2.6f;
        private const float CollapsedPollSeconds = 6.0f;

        private static GlobalOnlineChatOverlay _instance;
        public static GlobalOnlineChatOverlay Instance => _instance;
        public static bool IsTypingFocused => _instance != null && _instance._isInputFocused;

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;

        private VisualElement _dock;
        private Button _tabChatBtn;
        private Button _tabTradeBtn;
        private Button _tabClanBtn;
        private Label _onlinePill;
        private Button _clanModalBtn;
        private VisualElement _clanBtnIcon;
        private Label _clanBtnLabel;
        private Button _resizeBtn;
        private VisualElement _resizeGlyph;
        private Button _collapseBtn;
        private VisualElement _channelStrip;
        private Label _channelTitleLabel;
        private Label _channelHintLabel;
        private ScrollView _feedScroll;
        private VisualElement _tradeBar;
        private Label _tradeLinkedLabel;
        private TextField _tradePriceField;
        private VisualElement _inputBar;
        private TextField _inputField;
        private Label _inputPlaceholder;
        private Button _sendBtn;

        private OnlineSocialService _service;
        private GameSession _session;

        private bool _built;
        private bool _collapsed;
        private bool _expandedWide;
        private bool _externallySuppressed;
        private bool _isInputFocused;
        private float _pollTimer;
        private int _pollCursor;

        // Estado do item linkado na aba TRADE
        private string _linkedTradeItemId = "";
        private string _linkedTradeItemName = "";
        private int _linkedTradeCycleIndex = -1;
        private string _loadedClanEmblemPath = "";

        public OnlineChatChannel ActiveChannel => _service != null ? _service.ActiveChannel : OnlineChatChannel.Chat;
        public bool IsCollapsed => _collapsed;
        public bool IsExpandedWide => _expandedWide;

        public static GlobalOnlineChatOverlay EnsureActive(GameSession session = null, OnlineSocialService service = null)
        {
            if (_instance != null)
            {
                if (service != null) _instance.BindService(service);
                if (session != null) _instance.BindSession(session);
                _instance.SetExternallySuppressed(false);
                return _instance;
            }

            var host = new GameObject("GlobalOnlineChatOverlay_Host");
            if (Application.isPlaying) DontDestroyOnLoad(host);
            _instance = host.AddComponent<GlobalOnlineChatOverlay>();
            _instance.BindService(service ?? OnlineSocialService.Instance);
            if (session != null) _instance.BindSession(session);
            _instance.EnsureUi();
            _instance.RefreshAllVisuals();
            return _instance;
        }

        public void BindService(OnlineSocialService service)
        {
            if (_service == service) return;
            UnhookService();
            _service = service ?? OnlineSocialService.Instance;
            HookService();
        }

        public void BindSession(GameSession session)
        {
            _session = session;
            _service?.BindSession(session);
        }

        public void SetExternallySuppressed(bool suppressed)
        {
            _externallySuppressed = suppressed;
            UpdateDockVisibility();
        }

        public void SwitchToChannel(OnlineChatChannel channel, bool expandIfCollapsed = true)
        {
            if (_service == null) BindService(OnlineSocialService.Instance);
            _service.SetActiveChannel(channel);
            if (expandIfCollapsed && _collapsed) SetCollapsed(false);
            _service.PollChannel(channel);
            RefreshAllVisuals();
        }

        public void SetCollapsed(bool collapsed)
        {
            _collapsed = collapsed;
            if (_collapsed && _isInputFocused)
            {
                _inputField?.Blur();
                SetInputFocus(false);
            }
            RefreshDockChrome();
        }

        public void SetExpandedWide(bool wide)
        {
            _expandedWide = wide;
            if (_expandedWide && _collapsed)
                _collapsed = false;
            RefreshDockChrome();
        }

        public void OpenClanModal()
        {
            var modal = ClanManagementModalPanel.EnsureInstance(_service);
            modal.Open(_session, onOpenClanChat: () => SwitchToChannel(OnlineChatChannel.Clan, expandIfCollapsed: true));
        }

        private void HookService()
        {
            if (_service == null) return;
            _service.OnChatMessagesUpdated += HandleChatUpdated;
            _service.OnClanStateUpdated += HandleClanUpdated;
        }

        private void UnhookService()
        {
            if (_service == null) return;
            _service.OnChatMessagesUpdated -= HandleChatUpdated;
            _service.OnClanStateUpdated -= HandleClanUpdated;
        }

        private void OnDestroy()
        {
            UnhookService();
            SetInputFocus(false);
            if (_document != null && _document.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_document.rootVisualElement);
            if (_docGo != null)
            {
                if (Application.isPlaying) Destroy(_docGo);
                else DestroyImmediate(_docGo);
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
            }
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (!_built || _service == null) return;
            UpdateDockVisibility();

            bool dockVisible = _dock != null && _dock.style.display == DisplayStyle.Flex;

            // Atalho [ENTER] para abrir/focar o chat rapidamente quando nenhum modal estiver aberto
            var kb = Keyboard.current;
            if (dockVisible && kb != null)
            {
                if (_isInputFocused)
                {
                    if (kb.escapeKey.wasPressedThisFrame)
                    {
                        _inputField?.Blur();
                        SetInputFocus(false);
                    }
                }
                else if (!UIInputBlocker.IsModalOpen && !ClanManagementModalPanel.IsAnyOpen && !SaveLoadAlertModal.IsAnyOpen)
                {
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    {
                        if (_collapsed) SetCollapsed(false);
                        _inputField?.Focus();
                    }
                }
            }

            if (!Application.isPlaying) return;

            _pollTimer -= Time.unscaledDeltaTime;
            if (_pollTimer <= 0f)
            {
                _pollTimer = _collapsed ? CollapsedPollSeconds : ExpandedPollSeconds;
                // Alterna entre canal ativo e background para manter badges de não-lidas sempre vivas
                OnlineChatChannel ch = (_pollCursor++ % 3 == 0)
                    ? (OnlineChatChannel)(_pollCursor % 3)
                    : _service.ActiveChannel;
                _service.PollChannel(ch);
            }
        }

        private void UpdateDockVisibility()
        {
            if (_dock == null) return;
            bool blockedByOverlay = _externallySuppressed
                || CutsceneVideoOverlayController.AnyPlaying
                || ClanManagementModalPanel.IsAnyOpen
                || SaveLoadAlertModal.IsAnyOpen;
            _dock.style.display = blockedByOverlay ? DisplayStyle.None : DisplayStyle.Flex;
            if (blockedByOverlay && _isInputFocused)
            {
                _inputField?.Blur();
                SetInputFocus(false);
            }
        }

        private void SetInputFocus(bool focused)
        {
            if (_isInputFocused == focused) return;
            _isInputFocused = focused;
            UIInputBlocker.SetModalOpen(ChatTypingOwner, focused);
            UpdateInputPlaceholderVisibility();
        }

        private void HandleChatUpdated(OnlineChatChannel ch)
        {
            RefreshTabLabelsAndPresence();
            if (ch == ActiveChannel)
                RebuildFeed();
        }

        private void HandleClanUpdated(ClanDetailState _)
        {
            RefreshTabLabelsAndPresence();
            if (ActiveChannel == OnlineChatChannel.Clan)
                RebuildFeed();
        }

        private bool IsPt => LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

        private void EnsureUi()
        {
            if (_built && _dock != null && _docGo != null) return;

            UguiEventSystemBootstrap.Ensure();
            _sheet = Resources.Load<StyleSheet>(StyleSheetResource);

            _docGo = new GameObject("GlobalOnlineChatOverlay_UIDoc");
            if (Application.isPlaying) DontDestroyOnLoad(_docGo);
            else if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(_docGo, gameObject.scene);

            _docGo.SetActive(false);
            _document = _docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = sharedPs != null ? Instantiate(sharedPs) : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var def = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (def != null) _panelSettings.themeStyleSheet = def;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = OverlaySortingOrder;
            _document.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            var root = _document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("pd-social-root");
            if (_sheet != null) root.styleSheets.Add(_sheet);
            var globalChatSheet = GlobalCosmicChatTheme.LoadStyleSheet();
            if (globalChatSheet != null) root.styleSheets.Add(globalChatSheet);
            UIInputBlocker.RegisterPanelRoot(root);

            _dock = new VisualElement { name = "GlobalOnlineChatDock", pickingMode = PickingMode.Position };
            _dock.AddToClassList("pd-chat-dock");
            root.Add(_dock);

            // Header com as 3 Abas: CHAT · TRADE · CLAN + Online + Botão CLÃ + Minimizar
            var header = new VisualElement();
            header.AddToClassList("pd-chat-header");

            var tabs = new VisualElement();
            tabs.AddToClassList("pd-chat-tabs");
            _tabChatBtn = CreateTabButton("CHAT", OnlineChatChannel.Chat);
            _tabTradeBtn = CreateTabButton("TRADE", OnlineChatChannel.Trade);
            _tabClanBtn = CreateTabButton("CLAN", OnlineChatChannel.Clan);
            tabs.Add(_tabChatBtn);
            tabs.Add(_tabTradeBtn);
            tabs.Add(_tabClanBtn);
            header.Add(tabs);

            var rightHeader = new VisualElement();
            rightHeader.AddToClassList("pd-chat-header-right");
            _onlinePill = new Label("● LOCAL");
            _onlinePill.AddToClassList("pd-online-pill");
            rightHeader.Add(_onlinePill);

            _clanModalBtn = new Button(OpenClanModal) { text = "" };
            _clanModalBtn.AddToClassList("pd-clan-btn");
            _clanBtnIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            _clanBtnIcon.AddToClassList("pd-clan-btn-icon");
            var defaultCrestTex = Resources.Load<Texture2D>(OnlineChatAndClanRules.GetEmblemResourcePath("crest_clan_aether_shield"));
            if (defaultCrestTex != null)
                _clanBtnIcon.style.backgroundImage = new StyleBackground(defaultCrestTex);
            _clanBtnLabel = new Label(IsPt ? "CLÃ" : "CLAN") { pickingMode = PickingMode.Ignore };
            _clanBtnLabel.AddToClassList("pd-clan-btn-label");
            _clanModalBtn.Add(_clanBtnIcon);
            _clanModalBtn.Add(_clanBtnLabel);
            rightHeader.Add(_clanModalBtn);

            _resizeBtn = new Button(() => SetExpandedWide(!_expandedWide)) { text = "" };
            _resizeBtn.AddToClassList("pd-icon-tool-btn");
            _resizeGlyph = new VisualElement { pickingMode = PickingMode.Ignore };
            _resizeGlyph.AddToClassList("pd-resize-glyph");
            _resizeBtn.Add(_resizeGlyph);
            rightHeader.Add(_resizeBtn);

            _collapseBtn = new Button(() => SetCollapsed(!_collapsed)) { text = "▼" };
            _collapseBtn.AddToClassList("pd-collapse-btn");
            rightHeader.Add(_collapseBtn);

            header.Add(rightHeader);
            _dock.Add(header);

            // Faixa de contexto do canal ativo (subtítulo limpo + dica de atalho)
            _channelStrip = new VisualElement { name = "GlobalChatChannelStrip" };
            _channelStrip.AddToClassList("pd-chat-channel-strip");
            _channelTitleLabel = new Label("") { pickingMode = PickingMode.Ignore };
            _channelTitleLabel.AddToClassList("pd-chat-channel-title");
            _channelHintLabel = new Label("") { pickingMode = PickingMode.Ignore };
            _channelHintLabel.AddToClassList("pd-chat-channel-hint");
            _channelStrip.Add(_channelTitleLabel);
            _channelStrip.Add(_channelHintLabel);
            _dock.Add(_channelStrip);

            // Feed de mensagens com scroll vertical limpo e wrap 100% contido (zero corte horizontal)
            _feedScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "GlobalChatFeed",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto,
                mouseWheelScrollSize = 28f
            };
            _feedScroll.AddToClassList("pd-chat-feed");
            _dock.Add(_feedScroll);

            // Barra de Link de Item (visível somente na aba TRADE)
            _tradeBar = new VisualElement { name = "TradeItemLinkBar" };
            _tradeBar.AddToClassList("pd-chat-trade-bar");
            var linkBtn = new Button(CycleLinkedInventoryItem) { text = "+ ITEM" };
            linkBtn.AddToClassList("pd-chat-trade-link-btn");
            _tradeBar.Add(linkBtn);

            _tradeLinkedLabel = new Label(IsPt ? "Nenhum item linkado" : "No item linked");
            _tradeLinkedLabel.AddToClassList("pd-chat-trade-item-label");
            _tradeBar.Add(_tradeLinkedLabel);

            _tradePriceField = new TextField { value = "0", maxLength = 8 };
            _tradePriceField.AddToClassList("pd-chat-price-field");
            _tradePriceField.RegisterCallback<FocusInEvent>(_ => SetInputFocus(true));
            _tradePriceField.RegisterCallback<FocusOutEvent>(_ => SetInputFocus(false));
            _tradeBar.Add(_tradePriceField);

            var unitLbl = new Label(IsPt ? "SOB." : "SOV.") { pickingMode = PickingMode.Ignore };
            unitLbl.AddToClassList("pd-chat-trade-unit");
            _tradeBar.Add(unitLbl);

            var clearLinkBtn = new Button(ClearLinkedTradeItem) { text = "×" };
            clearLinkBtn.AddToClassList("pd-chat-trade-clear-btn");
            clearLinkBtn.tooltip = IsPt ? "Limpar item linkado" : "Clear linked item";
            _tradeBar.Add(clearLinkBtn);
            _dock.Add(_tradeBar);

            // Barra de digitação ampla com placeholder dinâmico por canal
            _inputBar = new VisualElement();
            _inputBar.AddToClassList("pd-chat-input-bar");

            var inputWrap = new VisualElement();
            inputWrap.AddToClassList("pd-chat-input-wrap");

            _inputField = new TextField { maxLength = OnlineChatAndClanRules.MaxMessageLength };
            _inputField.AddToClassList("pd-chat-input");
            _inputField.RegisterValueChangedCallback(_ => UpdateInputPlaceholderVisibility());
            _inputField.RegisterCallback<FocusInEvent>(_ =>
            {
                SetInputFocus(true);
                UpdateInputPlaceholderVisibility();
            });
            _inputField.RegisterCallback<FocusOutEvent>(_ =>
            {
                SetInputFocus(false);
                UpdateInputPlaceholderVisibility();
            });
            _inputField.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopPropagation();
                    SubmitCurrentInput();
                }
                else if (evt.keyCode == KeyCode.Escape)
                {
                    evt.StopPropagation();
                    _inputField.Blur();
                    SetInputFocus(false);
                }
            });
            inputWrap.Add(_inputField);

            _inputPlaceholder = new Label("") { pickingMode = PickingMode.Ignore };
            _inputPlaceholder.AddToClassList("pd-chat-input-placeholder");
            inputWrap.Add(_inputPlaceholder);
            _inputBar.Add(inputWrap);

            _sendBtn = new Button(SubmitCurrentInput) { text = IsPt ? "ENVIAR" : "SEND" };
            _sendBtn.AddToClassList("pd-chat-send-btn");
            _inputBar.Add(_sendBtn);
            _dock.Add(_inputBar);

            _built = true;

            if (_service != null)
            {
                _service.RefreshMyClan();
                _service.PollChannel(OnlineChatChannel.Chat);
            }
        }

        private Button CreateTabButton(string label, OnlineChatChannel channel)
        {
            var btn = new Button(() => SwitchToChannel(channel, expandIfCollapsed: true)) { text = label };
            btn.AddToClassList("pd-chat-tab");
            return btn;
        }

        private void CycleLinkedInventoryItem()
        {
            var stacks = _session?.Inventory?.Stacks;
            if (stacks == null || stacks.Count == 0)
            {
                _linkedTradeItemId = "";
                _linkedTradeItemName = "";
                if (_tradeLinkedLabel != null)
                    _tradeLinkedLabel.text = IsPt ? "Mochila vazia" : "Bag empty";
                return;
            }
            _linkedTradeCycleIndex = (_linkedTradeCycleIndex + 1) % stacks.Count;
            var st = stacks[_linkedTradeCycleIndex];
            var def = ItemCatalog.Get(st.ItemId);
            _linkedTradeItemId = st.ItemId ?? "";
            _linkedTradeItemName = def != null ? def.Name : _linkedTradeItemId;
            if (_tradeLinkedLabel != null)
                _tradeLinkedLabel.text = $"[{_linkedTradeItemName}]";
            if (_tradePriceField != null && (string.IsNullOrWhiteSpace(_tradePriceField.value) || _tradePriceField.value == "0"))
                _tradePriceField.value = def != null && def.BasePrice > 0 ? def.BasePrice.ToString() : "250";
        }

        private void ClearLinkedTradeItem()
        {
            _linkedTradeItemId = "";
            _linkedTradeItemName = "";
            _linkedTradeCycleIndex = -1;
            if (_tradeLinkedLabel != null)
                _tradeLinkedLabel.text = IsPt ? "Nenhum item linkado" : "No item linked";
            if (_tradePriceField != null)
                _tradePriceField.value = "0";
        }

        private void SubmitCurrentInput()
        {
            if (_service == null || _inputField == null) return;
            string text = _inputField.value;
            if (string.IsNullOrWhiteSpace(text))
            {
                _inputField.Blur();
                SetInputFocus(false);
                UpdateInputPlaceholderVisibility();
                return;
            }

            int price = 0;
            if (ActiveChannel == OnlineChatChannel.Trade && _tradePriceField != null)
                int.TryParse(_tradePriceField.value, out price);

            _inputField.value = "";
            UpdateInputPlaceholderVisibility();
            _service.SendChatMessage(
                ActiveChannel,
                text,
                tradeItemId: ActiveChannel == OnlineChatChannel.Trade ? _linkedTradeItemId : "",
                tradeItemName: ActiveChannel == OnlineChatChannel.Trade ? _linkedTradeItemName : "",
                tradePrice: Math.Max(0, price),
                done: (ok, _) =>
                {
                    if (ok && ActiveChannel == OnlineChatChannel.Trade && !string.IsNullOrEmpty(_linkedTradeItemId))
                        ClearLinkedTradeItem();
                });
        }

        private void RefreshAllVisuals()
        {
            RefreshDockChrome();
            RefreshTabLabelsAndPresence();
            RebuildFeed();
        }

        private void RefreshDockChrome()
        {
            if (_dock == null) return;
            _dock.EnableInClassList("pd-chat-dock--collapsed", _collapsed);
            _dock.EnableInClassList("pd-chat-dock--wide", !_collapsed && _expandedWide);
            _dock.EnableInClassList("pd-chat-dock--trade", ActiveChannel == OnlineChatChannel.Trade);
            _dock.EnableInClassList("pd-chat-dock--clan", ActiveChannel == OnlineChatChannel.Clan);

            DisplayStyle bodyDisp = _collapsed ? DisplayStyle.None : DisplayStyle.Flex;
            if (_channelStrip != null) _channelStrip.style.display = bodyDisp;
            if (_feedScroll != null) _feedScroll.style.display = bodyDisp;
            if (_inputBar != null) _inputBar.style.display = bodyDisp;
            if (_tradeBar != null)
                _tradeBar.style.display = (!_collapsed && ActiveChannel == OnlineChatChannel.Trade) ? DisplayStyle.Flex : DisplayStyle.None;

            if (_resizeBtn != null)
            {
                _resizeBtn.EnableInClassList("pd-icon-tool-btn--active", !_collapsed && _expandedWide);
                _resizeBtn.tooltip = _expandedWide
                    ? (IsPt ? "Voltar ao tamanho padrão" : "Restore default size")
                    : (IsPt ? "Ampliar janela do chat" : "Enlarge chat window");
            }
            if (_resizeGlyph != null)
                _resizeGlyph.EnableInClassList("pd-resize-glyph--wide", !_collapsed && _expandedWide);

            if (_collapseBtn != null)
            {
                _collapseBtn.text = _collapsed ? "▲" : "▼";
                _collapseBtn.tooltip = _collapsed
                    ? (IsPt ? "Expandir chat" : "Expand chat")
                    : (IsPt ? "Minimizar chat" : "Minimize chat");
            }

            RefreshChannelStripAndPlaceholder();
        }

        private void RefreshChannelStripAndPlaceholder()
        {
            bool pt = IsPt;
            var ch = ActiveChannel;
            var clanState = _service?.CurrentClanState;
            bool inClan = clanState != null && clanState.InClan && clanState.Clan != null;

            if (_channelTitleLabel != null)
            {
                switch (ch)
                {
                    case OnlineChatChannel.Trade:
                        _channelTitleLabel.text = pt ? "MERCADO CÓSMICO · Compra, venda e trocas" : "COSMIC TRADE · Buy, sell and trade items";
                        break;
                    case OnlineChatChannel.Clan:
                        _channelTitleLabel.text = inClan
                            ? (pt ? $"CANAL DO CLÃ · [{clanState.Clan.Tag}] {clanState.Clan.Name}" : $"CLAN CHANNEL · [{clanState.Clan.Tag}] {clanState.Clan.Name}")
                            : (pt ? "CANAL DO CLÃ · Entre ou funde um Clã" : "CLAN CHANNEL · Join or found a Clan");
                        break;
                    default:
                        _channelTitleLabel.text = pt ? "CHAT GLOBAL · Exploradores da galáxia" : "GLOBAL CHAT · Explorers across the galaxy";
                        break;
                }
            }

            if (_channelHintLabel != null)
            {
                _channelHintLabel.text = ch == OnlineChatChannel.Trade
                    ? (pt ? "Anexe item abaixo" : "Attach item below")
                    : (pt ? "[ENTER] Digitar" : "[ENTER] Type");
            }

            if (_inputPlaceholder != null)
            {
                switch (ch)
                {
                    case OnlineChatChannel.Trade:
                        _inputPlaceholder.text = pt ? "Anuncie sua oferta no TRADE... (/chat, /clan)" : "Post your offer in TRADE... (/chat, /clan)";
                        break;
                    case OnlineChatChannel.Clan:
                        _inputPlaceholder.text = pt ? "Mensagem privada para o Clã... (/chat, /trade)" : "Private message to your Clan... (/chat, /trade)";
                        break;
                    default:
                        _inputPlaceholder.text = pt ? "Digite no chat global... (/trade, /clan)" : "Type in global chat... (/trade, /clan)";
                        break;
                }
            }

            UpdateInputPlaceholderVisibility();
        }

        private void UpdateInputPlaceholderVisibility()
        {
            if (_inputPlaceholder == null || _inputField == null) return;
            bool show = !_isInputFocused && string.IsNullOrEmpty(_inputField.value);
            _inputPlaceholder.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void RefreshTabLabelsAndPresence()
        {
            if (!_built || _service == null) return;
            OnlineChatChannel active = _service.ActiveChannel;

            UpdateTabButton(_tabChatBtn, OnlineChatChannel.Chat, "CHAT", "pd-chat-tab--active-chat", active == OnlineChatChannel.Chat);
            UpdateTabButton(_tabTradeBtn, OnlineChatChannel.Trade, "TRADE", "pd-chat-tab--active-trade", active == OnlineChatChannel.Trade);
            UpdateTabButton(_tabClanBtn, OnlineChatChannel.Clan, "CLAN", "pd-chat-tab--active-clan", active == OnlineChatChannel.Clan);

            if (_onlinePill != null)
            {
                bool online = _service.IsOnlineConnected;
                _onlinePill.text = online ? $"● {_service.OnlinePlayerCount} ON" : "● LOCAL";
                _onlinePill.EnableInClassList("pd-online-pill--local", !online);
            }

            if (_clanBtnLabel != null)
            {
                var st = _service.CurrentClanState;
                bool inClan = st != null && st.InClan && st.Clan != null;
                _clanBtnLabel.text = inClan
                    ? $"[{st.Clan.Tag}]"
                    : (IsPt ? "CLÃ" : "CLAN");

                if (_clanBtnIcon != null)
                {
                    string emblemPath = OnlineChatAndClanRules.GetEmblemResourcePath(
                        inClan && !string.IsNullOrEmpty(st.Clan.EmblemId) ? st.Clan.EmblemId : "crest_clan_aether_shield");
                    if (!string.Equals(_loadedClanEmblemPath, emblemPath, StringComparison.Ordinal))
                    {
                        var tex = Resources.Load<Texture2D>(emblemPath);
                        if (tex != null)
                        {
                            _clanBtnIcon.style.backgroundImage = new StyleBackground(tex);
                            _loadedClanEmblemPath = emblemPath;
                        }
                    }
                }
            }

            RefreshChannelStripAndPlaceholder();
        }

        private void UpdateTabButton(Button btn, OnlineChatChannel ch, string baseLabel, string activeClass, bool isActive)
        {
            if (btn == null) return;
            int unread = _service.GetUnreadCount(ch);
            btn.text = unread > 0 && !isActive ? $"{baseLabel} ({unread})" : baseLabel;
            btn.EnableInClassList(activeClass, isActive);
        }

        private void RebuildFeed()
        {
            if (_feedScroll == null || _service == null) return;
            _feedScroll.Clear();

            var active = _service.ActiveChannel;
            if (active == OnlineChatChannel.Clan && (_service.CurrentClanState == null || !_service.CurrentClanState.InClan))
            {
                var cta = new VisualElement();
                cta.AddToClassList("pd-chat-empty-clan-cta");
                var msg = new Label(IsPt
                    ? "Você ainda não faz parte de um Clã.\nFunde seu próprio Clã ou entre em um para liberar o chat exclusivo!"
                    : "You are not in a Clan yet.\nFound or join a Clan to unlock private Clan Chat!");
                msg.style.fontSize = 13.5f;
                msg.style.color = new Color(0.92f, 0.89f, 1f);
                msg.style.unityTextAlign = TextAnchor.MiddleCenter;
                msg.style.whiteSpace = WhiteSpace.Normal;
                msg.style.marginBottom = 14;
                cta.Add(msg);

                var btn = new Button(OpenClanModal) { text = IsPt ? "ABRIR QUARTEL DE CLÃS" : "OPEN CLAN HQ" };
                btn.AddToClassList("pd-btn-primary");
                cta.Add(btn);
                _feedScroll.Add(cta);
                return;
            }

            var list = _service.GetMessages(active);
            if (list == null || list.Count == 0)
            {
                var empty = new VisualElement();
                empty.AddToClassList("pd-chat-empty-state");
                var t = new Label(IsPt ? "Nenhuma mensagem neste canal ainda." : "No messages in this channel yet.");
                t.AddToClassList("pd-chat-empty-state-title");
                var s = new Label(IsPt
                    ? "Pressione ENTER ou clique abaixo para enviar a primeira mensagem.\nAtalhos: /chat · /trade · /clan"
                    : "Press ENTER or click below to send the first message.\nShortcuts: /chat · /trade · /clan");
                s.AddToClassList("pd-chat-empty-state-sub");
                empty.Add(t);
                empty.Add(s);
                _feedScroll.Add(empty);
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                var row = new VisualElement();
                row.AddToClassList("pd-chat-msg-row");
                if (m.IsSystem)
                    row.AddToClassList("pd-chat-msg-row--system");
                else if (active == OnlineChatChannel.Trade)
                    row.AddToClassList("pd-chat-msg-row--trade");
                else if (active == OnlineChatChannel.Clan)
                    row.AddToClassList("pd-chat-msg-row--clan");

                string hm = OnlineChatAndClanRules.FormatTimestampHm(m.CreatedAtUtc);

                // Cabeçalho limpo da mensagem (horário + tag de clã + autor/sistema)
                var meta = new VisualElement();
                meta.AddToClassList("pd-chat-msg-meta");

                var timeLbl = new Label($"[{hm}]");
                timeLbl.AddToClassList("pd-chat-msg-time");
                meta.Add(timeLbl);

                if (!m.IsSystem && !string.IsNullOrEmpty(m.SenderClanTag))
                {
                    var tagLbl = new Label($"[{m.SenderClanTag}]");
                    tagLbl.AddToClassList("pd-chat-msg-tag");
                    meta.Add(tagLbl);
                }

                var authorLbl = new Label(m.IsSystem
                    ? (IsPt ? "SISTEMA" : "SYSTEM")
                    : (string.IsNullOrWhiteSpace(m.SenderName) ? (IsPt ? "Explorador" : "Explorer") : m.SenderName));
                authorLbl.AddToClassList("pd-chat-msg-author");
                if (m.IsSystem)
                    authorLbl.AddToClassList("pd-chat-msg-author--system");
                else if (active == OnlineChatChannel.Trade)
                    authorLbl.AddToClassList("pd-chat-msg-author--trade");
                else if (active == OnlineChatChannel.Clan)
                    authorLbl.AddToClassList("pd-chat-msg-author--clan");
                meta.Add(authorLbl);
                row.Add(meta);

                // Corpo da mensagem em branco puro com quebra limpa (zero corte lateral ou vertical)
                var bodyLbl = new Label(m.Message ?? string.Empty);
                bodyLbl.AddToClassList("pd-chat-msg-line");
                if (m.IsSystem)
                    bodyLbl.AddToClassList("pd-chat-msg-line--system");
                row.Add(bodyLbl);

                if (!string.IsNullOrEmpty(m.TradeItemName))
                {
                    string unit = IsPt ? "SOB." : "SOV.";
                    string pricePart = m.TradePrice > 0 ? $"  •  {m.TradePrice:N0} {unit}" : "";
                    var chip = new Label($"ITEM: {m.TradeItemName}{pricePart}");
                    chip.AddToClassList("pd-chat-trade-chip");
                    row.Add(chip);
                }

                _feedScroll.Add(row);
            }

            _feedScroll.schedule.Execute(() =>
            {
                if (_feedScroll != null && _feedScroll.verticalScroller != null)
                    _feedScroll.scrollOffset = new Vector2(0f, _feedScroll.verticalScroller.highValue + 200f);
            });
        }
    }
}
