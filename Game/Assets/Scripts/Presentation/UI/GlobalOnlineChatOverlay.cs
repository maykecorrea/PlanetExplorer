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
        private Button _collapseBtn;
        private ScrollView _feedScroll;
        private VisualElement _tradeBar;
        private Label _tradeLinkedLabel;
        private TextField _tradePriceField;
        private VisualElement _inputBar;
        private TextField _inputField;
        private Button _sendBtn;

        private OnlineSocialService _service;
        private GameSession _session;

        private bool _built;
        private bool _collapsed;
        private bool _externallySuppressed;
        private bool _isInputFocused;
        private float _pollTimer;
        private int _pollCursor;

        // Estado do item linkado na aba TRADE
        private string _linkedTradeItemId = "";
        private string _linkedTradeItemName = "";
        private int _linkedTradeCycleIndex = -1;

        public OnlineChatChannel ActiveChannel => _service != null ? _service.ActiveChannel : OnlineChatChannel.Chat;
        public bool IsCollapsed => _collapsed;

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

            _clanModalBtn = new Button(OpenClanModal) { text = IsPt ? "⚔ CLÃ" : "⚔ CLAN" };
            _clanModalBtn.AddToClassList("pd-clan-btn");
            rightHeader.Add(_clanModalBtn);

            _collapseBtn = new Button(() => SetCollapsed(!_collapsed)) { text = "—" };
            _collapseBtn.AddToClassList("pd-collapse-btn");
            rightHeader.Add(_collapseBtn);

            header.Add(rightHeader);
            _dock.Add(header);

            // Feed de mensagens
            _feedScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalChatFeed" };
            _feedScroll.AddToClassList("pd-chat-feed");
            _dock.Add(_feedScroll);

            // Barra de Link de Item (visível somente na aba TRADE)
            _tradeBar = new VisualElement { name = "TradeItemLinkBar" };
            _tradeBar.AddToClassList("pd-chat-trade-bar");
            var linkBtn = new Button(CycleLinkedInventoryItem) { text = IsPt ? "+ ITEM" : "+ ITEM" };
            linkBtn.AddToClassList("pd-clan-btn");
            linkBtn.style.height = 22;
            _tradeBar.Add(linkBtn);

            _tradeLinkedLabel = new Label(IsPt ? "Nenhum item linkado" : "No item linked");
            _tradeLinkedLabel.style.fontSize = 11;
            _tradeLinkedLabel.style.color = new Color(1f, 0.90f, 0.62f);
            _tradeLinkedLabel.style.flexGrow = 1;
            _tradeLinkedLabel.style.marginLeft = 6;
            _tradeLinkedLabel.style.overflow = Overflow.Hidden;
            _tradeBar.Add(_tradeLinkedLabel);

            _tradePriceField = new TextField { value = "0", maxLength = 8 };
            _tradePriceField.AddToClassList("pd-chat-input");
            _tradePriceField.style.width = 76;
            _tradePriceField.style.height = 22;
            _tradePriceField.style.marginRight = 4;
            _tradePriceField.RegisterCallback<FocusInEvent>(_ => SetInputFocus(true));
            _tradePriceField.RegisterCallback<FocusOutEvent>(_ => SetInputFocus(false));
            _tradeBar.Add(_tradePriceField);

            var clearLinkBtn = new Button(ClearLinkedTradeItem) { text = "×" };
            clearLinkBtn.AddToClassList("pd-collapse-btn");
            clearLinkBtn.style.width = 20;
            clearLinkBtn.style.height = 20;
            _tradeBar.Add(clearLinkBtn);
            _dock.Add(_tradeBar);

            // Barra de digitação
            _inputBar = new VisualElement();
            _inputBar.AddToClassList("pd-chat-input-bar");

            _inputField = new TextField { maxLength = OnlineChatAndClanRules.MaxMessageLength };
            _inputField.AddToClassList("pd-chat-input");
            _inputField.RegisterCallback<FocusInEvent>(_ => SetInputFocus(true));
            _inputField.RegisterCallback<FocusOutEvent>(_ => SetInputFocus(false));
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
            _inputBar.Add(_inputField);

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
                _tradeLinkedLabel.text = $"◆ {_linkedTradeItemName}";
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
                return;
            }

            int price = 0;
            if (ActiveChannel == OnlineChatChannel.Trade && _tradePriceField != null)
                int.TryParse(_tradePriceField.value, out price);

            _inputField.value = "";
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
            _dock.EnableInClassList("pd-chat-dock--trade", ActiveChannel == OnlineChatChannel.Trade);
            _dock.EnableInClassList("pd-chat-dock--clan", ActiveChannel == OnlineChatChannel.Clan);

            DisplayStyle bodyDisp = _collapsed ? DisplayStyle.None : DisplayStyle.Flex;
            if (_feedScroll != null) _feedScroll.style.display = bodyDisp;
            if (_inputBar != null) _inputBar.style.display = bodyDisp;
            if (_tradeBar != null)
                _tradeBar.style.display = (!_collapsed && ActiveChannel == OnlineChatChannel.Trade) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_collapseBtn != null) _collapseBtn.text = _collapsed ? "▲" : "—";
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
                _onlinePill.text = online ? $"● {_service.OnlinePlayerCount}" : "● LOCAL";
                _onlinePill.EnableInClassList("pd-online-pill--local", !online);
            }

            if (_clanModalBtn != null)
            {
                var st = _service.CurrentClanState;
                _clanModalBtn.text = st != null && st.InClan && st.Clan != null
                    ? $"⚔ [{st.Clan.Tag}]"
                    : (IsPt ? "⚔ CLÃ" : "⚔ CLAN");
            }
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
                msg.style.fontSize = 12;
                msg.style.color = new Color(0.90f, 0.86f, 1f);
                msg.style.unityTextAlign = TextAnchor.MiddleCenter;
                msg.style.whiteSpace = WhiteSpace.Normal;
                msg.style.marginBottom = 10;
                cta.Add(msg);

                var btn = new Button(OpenClanModal) { text = IsPt ? "⚔ ABRIR QUARTEL DE CLÃS" : "⚔ OPEN CLAN HQ" };
                btn.AddToClassList("pd-btn-primary");
                cta.Add(btn);
                _feedScroll.Add(cta);
                return;
            }

            var list = _service.GetMessages(active);
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                var row = new VisualElement();
                row.AddToClassList("pd-chat-msg-row");
                if (m.IsSystem) row.AddToClassList("pd-chat-msg-row--system");

                string hm = OnlineChatAndClanRules.FormatTimestampHm(m.CreatedAtUtc);
                string tagPart = !string.IsNullOrEmpty(m.SenderClanTag) ? $"<color=#FFD166>[{EscapeRich(m.SenderClanTag)}]</color> " : "";
                string nameCol = m.IsSystem
                    ? "#FFD166"
                    : (active == OnlineChatChannel.Trade ? "#FFE082" : (active == OnlineChatChannel.Clan ? "#D2A6FF" : "#5CEEFF"));
                string lineText = m.IsSystem
                    ? $"<color=#96A8C4>[{hm}]</color> <color=#FFD166>✦ {EscapeRich(m.Message)}</color>"
                    : $"<color=#8EA2BE>[{hm}]</color> {tagPart}<color={nameCol}><b>{EscapeRich(m.SenderName)}</b></color>: {EscapeRich(m.Message)}";

                var lbl = new Label(lineText) { enableRichText = true };
                lbl.AddToClassList("pd-chat-msg-line");
                row.Add(lbl);

                if (!string.IsNullOrEmpty(m.TradeItemName))
                {
                    string pricePart = m.TradePrice > 0 ? $"  ·  {m.TradePrice:N0} SOB." : "";
                    var chip = new Label($"◆ {m.TradeItemName}{pricePart}");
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

        private static string EscapeRich(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }
}
