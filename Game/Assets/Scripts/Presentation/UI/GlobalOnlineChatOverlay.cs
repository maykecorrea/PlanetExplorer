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
        private const string ChatDraggingOwner = "GlobalOnlineChatDragging";
        private const string PrefCustomPosEnabled = "pd_chat_dock_pos_custom";
        private const string PrefCustomPosX = "pd_chat_dock_pos_x";
        private const string PrefCustomPosY = "pd_chat_dock_pos_y";
        public const float DefaultDockWidth = 556f;
        public const float DefaultDockHeight = 376f;
        public const float WideDockWidth = 740f;
        public const float WideDockHeight = 500f;
        public const float CollapsedDockHeight = 46f;
        public const float DefaultLeftPx = 16f;
        public const float DefaultBottomPx = 88f;
        public const float ScreenMarginPx = 8f;
        private const float ExpandedPollSeconds = 2.6f;
        private const float CollapsedPollSeconds = 6.0f;
        private const float AutoTutorialDelaySeconds = 4f;

        private static GlobalOnlineChatOverlay _instance;
        public static GlobalOnlineChatOverlay Instance => _instance;
        public static bool IsTypingFocused => _instance != null && _instance._isInputFocused;
        public static bool IsAnyDragging => _instance != null && _instance._isDragging;

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;

        private VisualElement _dock;
        private VisualElement _header;
        private VisualElement _dragHandle;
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
        private Button _helpBtn;

        // Guia interativo do chat (GlobalChatTutorial): 1ª vez automático, depois via botão ? ou /ajuda
        private GlobalChatTutorial _tutorial;
        private bool _tutorialAutoHandled;
        private float _tutorialCalmSeconds;

        public const bool DefaultCollapsedOnGameStart = true;

        private OnlineSocialService _service;
        private GameSession _session;
        private string _lastBoundAccountKey = "";

        private bool _built;
        private bool _collapsed = DefaultCollapsedOnGameStart;
        private bool _expandedWide;
        private bool _externallySuppressed;
        private bool _isInputFocused;
        private float _pollTimer;
        private int _pollCursor;

        // Estado de arraste livre da janela do chat pela tela inteira
        private bool _hasCustomPosition;
        private Vector2 _customDockPos;
        private bool _isDragging;
        private int _dragPointerId = -1;
        private VisualElement _dragCaptureTarget;
        private Vector2 _dragStartPointerPanel;
        private Vector2 _dragStartDockPos;

        // Estado do item linkado na aba TRADE
        private string _linkedTradeItemId = "";
        private string _linkedTradeItemName = "";
        private int _linkedTradeCycleIndex = -1;
        private string _loadedClanEmblemPath = "";

        public OnlineChatChannel ActiveChannel => _service != null ? _service.ActiveChannel : OnlineChatChannel.Chat;
        public bool IsCollapsed => _collapsed;
        public bool IsExpandedWide => _expandedWide;
        public bool HasCustomPosition => _hasCustomPosition;
        public Vector2 CustomDockPosition => _customDockPos;
        public bool IsDragging => _isDragging;
        public bool IsTutorialOpen => _tutorial != null && _tutorial.IsOpen;
        public Button CollapseButton => _collapseBtn;

        /// <summary>
        /// Indica se o chat ocupa a zona padrão inferior esquerda (usado pelo card de telemetria espacial
        /// para só subir quando o chat realmente está lá embaixo).
        /// </summary>
        public bool IsOccupyingDefaultBottomLeft
        {
            get
            {
                if (!_hasCustomPosition) return true;
                Vector2 panel = GetCurrentPanelSize();
                return _customDockPos.x < 620f && _customDockPos.y > (panel.y - 540f);
            }
        }

        public static Vector2 GetExpectedDockSize(bool collapsed, bool expandedWide, Vector2 panelSize)
        {
            float baseW = (!collapsed && expandedWide) ? WideDockWidth : DefaultDockWidth;
            float baseH = collapsed ? CollapsedDockHeight : (expandedWide ? WideDockHeight : DefaultDockHeight);
            float maxW = panelSize.x > 1f ? Mathf.Max(220f, panelSize.x * 0.92f) : baseW;
            float maxH = panelSize.y > 1f ? Mathf.Max(CollapsedDockHeight, panelSize.y * 0.76f) : baseH;
            return new Vector2(Mathf.Min(baseW, maxW), Mathf.Min(baseH, maxH));
        }

        public static Vector2 ClampDockPosition(Vector2 desiredTopLeft, Vector2 dockSize, Vector2 panelSize, float margin = ScreenMarginPx)
        {
            float safeMargin = Mathf.Max(0f, margin);
            float pw = panelSize.x > 1f ? panelSize.x : 1920f;
            float ph = panelSize.y > 1f ? panelSize.y : 1080f;
            float dw = Mathf.Max(1f, dockSize.x);
            float dh = Mathf.Max(1f, dockSize.y);
            float maxX = Mathf.Max(safeMargin, pw - dw - safeMargin);
            float maxY = Mathf.Max(safeMargin, ph - dh - safeMargin);
            float x = Mathf.Clamp(desiredTopLeft.x, safeMargin, maxX);
            float y = Mathf.Clamp(desiredTopLeft.y, safeMargin, maxY);
            return new Vector2(x, y);
        }

        public void SetCustomPosition(Vector2 topLeft, bool persist = true)
        {
            Vector2 panel = GetCurrentPanelSize();
            Vector2 dockSize = GetCurrentOrExpectedDockSize(panel);
            _customDockPos = ClampDockPosition(topLeft, dockSize, panel, ScreenMarginPx);
            _hasCustomPosition = true;
            ApplyDockPositionStyle();
            if (persist) SaveCustomPositionToPrefs();
        }

        public void ResetDockPosition(bool persist = true)
        {
            EndDrag(savePosition: false);
            _hasCustomPosition = false;
            _customDockPos = Vector2.zero;
            ApplyDockPositionStyle();
            if (persist) ClearCustomPositionPrefs();
        }

        /// <summary>
        /// Garante o estado padrão minimizado ao iniciar uma sessão de jogo ou trocar de conta
        /// (barra compacta discreta no canto inferior esquerdo, sem janela aberta cobrindo o gameplay).
        /// </summary>
        public void ResetMinimizedForGameStart()
        {
            _expandedWide = false;
            SetCollapsed(DefaultCollapsedOnGameStart);
        }

        public static GlobalOnlineChatOverlay EnsureActive(GameSession session = null, OnlineSocialService service = null)
        {
            if (_instance != null)
            {
                bool isNewSession = session != null && !ReferenceEquals(session, _instance._session);
                if (service != null) _instance.BindService(service);
                if (session != null) _instance.BindSession(session);
                if (isNewSession) _instance.ResetMinimizedForGameStart();
                _instance.SetExternallySuppressed(false);
                return _instance;
            }

            var host = new GameObject("GlobalOnlineChatOverlay_Host");
            if (Application.isPlaying) DontDestroyOnLoad(host);
            _instance = host.AddComponent<GlobalOnlineChatOverlay>();
            _instance._collapsed = DefaultCollapsedOnGameStart;
            _instance._expandedWide = false;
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
            _lastBoundAccountKey = _service != null ? _service.ActiveAccountContextKey : "";
            HookService();
        }

        public void BindSession(GameSession session)
        {
            bool sessionChanged = session != null && !ReferenceEquals(_session, session);
            _session = session;
            _service?.BindSession(session);
            string currentAcc = _service != null ? _service.ActiveAccountContextKey : "";
            bool accountChanged = !string.Equals(_lastBoundAccountKey, currentAcc, StringComparison.Ordinal);
            _lastBoundAccountKey = currentAcc;

            if (sessionChanged || accountChanged)
            {
                ResetMinimizedForGameStart();
                if (_built) RefreshAllVisuals();
            }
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
            if (_collapsed)
            {
                _inputField?.Blur();
                _tradePriceField?.Blur();
                _collapseBtn?.Blur();
                if (_isInputFocused)
                    SetInputFocus(false);
                else
                {
                    UIInputBlocker.SetModalOpen(ChatTypingOwner, false);
                    GameCursorTheme.SetUiPointerRequired(ChatTypingOwner, false);
                }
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

        /// <summary>Abre o guia interativo do chat (primeira vez automática, ou pelo botão ? / comando /ajuda).</summary>
        public void StartChatTutorial()
        {
            if (!_built || _dock == null || _document == null) return;
            if (_isInputFocused)
            {
                _inputField?.Blur();
                SetInputFocus(false);
            }
            if (_isDragging) EndDrag(savePosition: false);
            if (_collapsed) SetCollapsed(false);

            if (_tutorial == null)
            {
                var targets = new GlobalChatTutorialTargets
                {
                    Dock = _dock,
                    DragHandle = _dragHandle,
                    TabChat = _tabChatBtn,
                    TabTrade = _tabTradeBtn,
                    TabClan = _tabClanBtn,
                    ClanButton = _clanModalBtn,
                    OnlinePill = _onlinePill,
                    ResizeButton = _resizeBtn,
                    CollapseButton = _collapseBtn,
                    ChannelStrip = _channelStrip,
                    Feed = _feedScroll,
                    TradeBar = _tradeBar,
                    InputBar = _inputBar,
                    InputField = _inputField,
                    HelpButton = _helpBtn
                };
                _tutorial = new GlobalChatTutorial(
                    _document.rootVisualElement,
                    targets,
                    getChannel: () => ActiveChannel,
                    setChannel: ch => SwitchToChannel(ch, expandIfCollapsed: true),
                    ensureExpanded: () => { if (_collapsed) SetCollapsed(false); });
            }
            _tutorial.Open();
        }

        public void EndChatTutorial() => _tutorial?.Close();

        /// <summary>
        /// Roda o guia (se aberto) e decide o disparo automático da 1ª vez. Devolve true quando o guia é dono do teclado
        /// neste frame (então [ENTER]/[ESC] normais do chat não valem).
        /// </summary>
        private bool TickChatTutorial(bool dockVisible)
        {
            if (_tutorial != null && _tutorial.IsOpen)
            {
                bool otherModal = UIInputBlocker.IsModalOpen && !_isInputFocused && !_isDragging;
                bool suspended = !dockVisible || otherModal;
                bool ownsKeys = !suspended && !_isInputFocused;
                _tutorial.Tick(Time.unscaledDeltaTime, suspended, allowKeys: !_isInputFocused);
                return ownsKeys;
            }

            if (!Application.isPlaying || _tutorialAutoHandled) return false;
            if (GlobalChatTutorial.Seen)
            {
                _tutorialAutoHandled = true;
                return false;
            }
            if (!dockVisible || _dock == null) return false;
            // O chat começa sempre minimizado por padrão: nunca expande automaticamente sem ação do jogador.
            if (_collapsed)
            {
                _tutorialCalmSeconds = 0f;
                return false;
            }

            bool calm = !UIInputBlocker.IsModalOpen
                        && !_isInputFocused
                        && !_isDragging
                        && !PlanetDiscover.Presentation.Party.PartnerAiTutorialOverlay.AnyOpen
                        && _dock.layout.width > 40f;
            _tutorialCalmSeconds = calm ? _tutorialCalmSeconds + Time.unscaledDeltaTime : 0f;
            if (_tutorialCalmSeconds < AutoTutorialDelaySeconds) return false;

            var gameplayTutorial = FindFirstObjectByType<GameplayTutorialOverlay>();
            if (gameplayTutorial != null && gameplayTutorial.IsVisible)
            {
                _tutorialCalmSeconds = 0f; // espera o tutorial de jogabilidade terminar
                return false;
            }
            _tutorialAutoHandled = true;
            StartChatTutorial();
            return false;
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
            EndDrag(savePosition: false);
            SetInputFocus(false);
            GameCursorTheme.SetUiPointerRequired(ChatTypingOwner, false);
            GameCursorTheme.SetUiPointerRequired(ChatDraggingOwner, false);
            if (_tutorial != null && _tutorial.IsOpen) _tutorial.Close();
            GlobalChatTutorial.CancelGuard = false;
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
            if (_service.EnsureAccountContextCurrent())
            {
                _lastBoundAccountKey = _service.ActiveAccountContextKey;
                ResetMinimizedForGameStart();
                RefreshAllVisuals();
            }
            UpdateDockVisibility();

            bool dockVisible = _dock != null && _dock.style.display == DisplayStyle.Flex;
            bool tutorialOwnsKeys = TickChatTutorial(dockVisible);

            // Atalho [ENTER] para abrir/focar o chat rapidamente quando nenhum modal estiver aberto
            var kb = Keyboard.current;
            if (dockVisible && kb != null && !tutorialOwnsKeys)
            {
                if (_isInputFocused)
                {
                    if (kb.escapeKey.wasPressedThisFrame)
                    {
                        _inputField?.Blur();
                        SetInputFocus(false);
                    }
                }
                else if (!UIInputBlocker.IsModalOpen
                         && !ClanManagementModalPanel.IsAnyOpen
                         && !SaveLoadAlertModal.IsAnyOpen
                         && !PotionActivationAlertModal.IsAnyOpen)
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
                || SaveLoadAlertModal.IsAnyOpen
                || PotionActivationAlertModal.IsAnyOpen
                || DwarfMerchantAndBlacksmithModal.IsAnyOpen;
            _dock.style.display = blockedByOverlay ? DisplayStyle.None : DisplayStyle.Flex;
            if (blockedByOverlay)
            {
                if (_isDragging) EndDrag(savePosition: false);
                if (_isInputFocused)
                {
                    _inputField?.Blur();
                    SetInputFocus(false);
                }
            }
        }

        private void SetInputFocus(bool focused)
        {
            if (_isInputFocused == focused) return;
            _isInputFocused = focused;
            UIInputBlocker.SetModalOpen(ChatTypingOwner, focused);
            GameCursorTheme.SetUiPointerRequired(ChatTypingOwner, focused);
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
            root.RegisterCallback<GeometryChangedEvent>(_ => ReclampCustomPositionToViewport());

            _dock = new VisualElement { name = "GlobalOnlineChatDock", pickingMode = PickingMode.Position };
            _dock.AddToClassList("pd-chat-dock");
            root.Add(_dock);

            // Header com alça tátil de arraste + 3 Abas: CHAT · TRADE · CLAN + Online + Botão CLÃ + Ampliar + Minimizar
            _header = new VisualElement { name = "GlobalChatHeader", pickingMode = PickingMode.Position };
            _header.AddToClassList("pd-chat-header");

            var tabs = new VisualElement { pickingMode = PickingMode.Ignore };
            tabs.AddToClassList("pd-chat-tabs");

            _dragHandle = BuildDragGripHandle();
            tabs.Add(_dragHandle);

            _tabChatBtn = CreateTabButton("CHAT", OnlineChatChannel.Chat);
            _tabTradeBtn = CreateTabButton("TRADE", OnlineChatChannel.Trade);
            _tabClanBtn = CreateTabButton("CLAN", OnlineChatChannel.Clan);
            tabs.Add(_tabChatBtn);
            tabs.Add(_tabTradeBtn);
            tabs.Add(_tabClanBtn);
            _header.Add(tabs);

            var rightHeader = new VisualElement { pickingMode = PickingMode.Ignore };
            rightHeader.AddToClassList("pd-chat-header-right");
            _onlinePill = new Label("● LOCAL") { pickingMode = PickingMode.Ignore };
            _onlinePill.AddToClassList("pd-online-pill");
            rightHeader.Add(_onlinePill);

            _clanModalBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                OpenClanModal();
            }) { text = "", focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(_clanModalBtn);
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

            _resizeBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                SetExpandedWide(!_expandedWide);
            }) { text = "", focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(_resizeBtn);
            _resizeBtn.AddToClassList("pd-icon-tool-btn");
            _resizeGlyph = new VisualElement { pickingMode = PickingMode.Ignore };
            _resizeGlyph.AddToClassList("pd-resize-glyph");
            _resizeBtn.Add(_resizeGlyph);
            rightHeader.Add(_resizeBtn);

            _collapseBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                SetCollapsed(!_collapsed);
            }) { name = "GlobalChatCollapseButton", text = "▼", focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(_collapseBtn);
            _collapseBtn.AddToClassList("pd-collapse-btn");
            rightHeader.Add(_collapseBtn);

            _header.Add(rightHeader);
            RegisterDragSurface(_header);
            _dock.Add(_header);

            // Faixa de contexto do canal ativo (subtítulo limpo + dica de atalho — também arrastável!)
            _channelStrip = new VisualElement { name = "GlobalChatChannelStrip", pickingMode = PickingMode.Position };
            _channelStrip.AddToClassList("pd-chat-channel-strip");
            _channelTitleLabel = new Label("") { pickingMode = PickingMode.Ignore };
            _channelTitleLabel.AddToClassList("pd-chat-channel-title");
            _channelHintLabel = new Label("") { pickingMode = PickingMode.Ignore };
            _channelHintLabel.AddToClassList("pd-chat-channel-hint");
            _channelStrip.Add(_channelTitleLabel);
            _channelStrip.Add(_channelHintLabel);
            _channelStrip.Add(BuildHelpButton());
            RegisterDragSurface(_channelStrip);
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
            var linkBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                CycleLinkedInventoryItem();
            }) { text = "+ ITEM", focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(linkBtn);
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

            var unitLbl = new Label(IsPt ? "SOB" : "SOB") { pickingMode = PickingMode.Ignore };
            unitLbl.AddToClassList("pd-chat-trade-unit");
            _tradeBar.Add(unitLbl);

            var clearLinkBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                ClearLinkedTradeItem();
            }) { text = "×", focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(clearLinkBtn);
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

            _sendBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                SubmitCurrentInput();
            }) { text = IsPt ? "ENVIAR" : "SEND", focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(_sendBtn);
            _sendBtn.AddToClassList("pd-chat-send-btn");
            _inputBar.Add(_sendBtn);
            _dock.Add(_inputBar);

            LoadCustomPositionFromPrefs();
            _built = true;

            if (_service != null)
            {
                _service.RefreshMyClan();
                _service.PollChannel(OnlineChatChannel.Chat);
            }
        }

        /// <summary>Botão "?" discreto: reabre o guia do chat (mesmo efeito do comando /ajuda).</summary>
        private Button BuildHelpButton()
        {
            _helpBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                StartChatTutorial();
            }) { name = "GlobalChatHelpButton", text = "?", focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(_helpBtn);
            _helpBtn.userData = PreLocalizedText.Marker;
            _helpBtn.tooltip = IsPt ? "Guia do chat (ou digite /ajuda)" : "Chat guide (or type /ajuda)";
            _helpBtn.focusable = false;
            var s = _helpBtn.style;
            s.width = 20;
            s.height = 18;
            s.minWidth = 20;
            s.flexShrink = 0;
            s.marginLeft = 8;
            s.marginRight = 0;
            s.marginTop = 0;
            s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.fontSize = 11;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.unityTextAlign = TextAnchor.MiddleCenter;
            s.color = new Color(0.62f, 0.90f, 1f, 1f);
            var idleBg = new Color(0.078f, 0.122f, 0.212f, 0.88f);
            var hoverBg = new Color(0.165f, 0.251f, 0.416f, 0.96f);
            s.backgroundColor = idleBg;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            var edge = new Color(0.40f, 0.86f, 1f, 0.50f);
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = edge;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 9;
            _helpBtn.RegisterCallback<MouseEnterEvent>(_ => _helpBtn.style.backgroundColor = hoverBg);
            _helpBtn.RegisterCallback<MouseLeaveEvent>(_ => _helpBtn.style.backgroundColor = idleBg);
            return _helpBtn;
        }

        private VisualElement BuildDragGripHandle()
        {
            var handle = new VisualElement
            {
                name = "GlobalChatDragHandle",
                pickingMode = PickingMode.Position,
                tooltip = IsPt
                    ? "Arraste para mover o chat (duplo clique restaura posição)"
                    : "Drag to move chat (double-click resets position)"
            };
            handle.AddToClassList("pd-chat-drag-handle");
            for (int c = 0; c < 2; c++)
            {
                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                col.AddToClassList("pd-chat-drag-col");
                for (int r = 0; r < 3; r++)
                {
                    var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                    dot.AddToClassList("pd-chat-drag-dot");
                    col.Add(dot);
                }
                handle.Add(col);
            }
            return handle;
        }

        private void RegisterDragSurface(VisualElement surface)
        {
            if (surface == null) return;
            surface.RegisterCallback<PointerDownEvent>(evt => OnDragSurfacePointerDown(surface, evt));
            surface.RegisterCallback<PointerMoveEvent>(OnDragSurfacePointerMove);
            surface.RegisterCallback<PointerUpEvent>(OnDragSurfacePointerUp);
            surface.RegisterCallback<PointerCancelEvent>(OnDragSurfacePointerCancel);
            surface.RegisterCallback<PointerCaptureOutEvent>(OnDragSurfacePointerCaptureOut);
        }

        private static bool IsInteractiveDragExcluded(VisualElement target, VisualElement stopAt)
        {
            VisualElement cur = target;
            while (cur != null && cur != stopAt)
            {
                if (cur is Button || cur is TextField || cur is Scroller)
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private void OnDragSurfacePointerDown(VisualElement surface, PointerDownEvent evt)
        {
            if (evt == null || evt.button != 0 || _dock == null) return;
            var targetEl = evt.target as VisualElement;
            if (IsInteractiveDragExcluded(targetEl, surface)) return;

            if (evt.clickCount >= 2)
            {
                ResetDockPosition(persist: true);
                evt.StopPropagation();
                return;
            }

            _isDragging = true;
            _dragPointerId = evt.pointerId;
            _dragCaptureTarget = surface;
            _dragStartPointerPanel = evt.position;
            _dragStartDockPos = GetCurrentDockTopLeft();
            surface.CapturePointer(evt.pointerId);
            _dock.AddToClassList("pd-chat-dock--dragging");
            UIInputBlocker.SetModalOpen(ChatDraggingOwner, true);
            GameCursorTheme.SetUiPointerRequired(ChatDraggingOwner, true);
            evt.StopPropagation();
        }

        private void OnDragSurfacePointerMove(PointerMoveEvent evt)
        {
            if (!_isDragging || evt == null || evt.pointerId != _dragPointerId || _dock == null) return;
            Vector2 delta = (Vector2)evt.position - _dragStartPointerPanel;
            if (!_hasCustomPosition && delta.sqrMagnitude < 4f)
            {
                evt.StopPropagation();
                return;
            }

            Vector2 panel = GetCurrentPanelSize();
            Vector2 dockSize = GetCurrentOrExpectedDockSize(panel);
            _customDockPos = ClampDockPosition(_dragStartDockPos + delta, dockSize, panel, ScreenMarginPx);
            _hasCustomPosition = true;
            ApplyDockPositionStyle();
            evt.StopPropagation();
        }

        private void OnDragSurfacePointerUp(PointerUpEvent evt)
        {
            if (!_isDragging || evt == null || evt.pointerId != _dragPointerId) return;
            EndDrag(savePosition: _hasCustomPosition);
            evt.StopPropagation();
        }

        private void OnDragSurfacePointerCancel(PointerCancelEvent evt)
        {
            if (!_isDragging || evt == null || evt.pointerId != _dragPointerId) return;
            EndDrag(savePosition: _hasCustomPosition);
        }

        private void OnDragSurfacePointerCaptureOut(PointerCaptureOutEvent evt)
        {
            if (!_isDragging) return;
            EndDrag(savePosition: _hasCustomPosition);
        }

        private void EndDrag(bool savePosition)
        {
            bool wasDragging = _isDragging;
            _isDragging = false;
            int pid = _dragPointerId;
            _dragPointerId = -1;
            var cap = _dragCaptureTarget;
            _dragCaptureTarget = null;
            if (cap != null && pid >= 0 && cap.HasPointerCapture(pid))
                cap.ReleasePointer(pid);
            _dock?.RemoveFromClassList("pd-chat-dock--dragging");
            if (wasDragging)
            {
                UIInputBlocker.SetModalOpen(ChatDraggingOwner, false);
                GameCursorTheme.SetUiPointerRequired(ChatDraggingOwner, false);
            }
            if (savePosition && _hasCustomPosition)
                SaveCustomPositionToPrefs();
        }

        private Vector2 GetCurrentPanelSize()
        {
            var root = _document != null ? _document.rootVisualElement : null;
            if (root != null)
            {
                Rect r = root.layout;
                if (!float.IsNaN(r.width) && !float.IsNaN(r.height) && r.width > 10f && r.height > 10f)
                    return new Vector2(r.width, r.height);
            }
            return new Vector2(1920f, 1080f);
        }

        private Vector2 GetCurrentOrExpectedDockSize(Vector2 panelSize)
        {
            Vector2 expected = GetExpectedDockSize(_collapsed, _expandedWide, panelSize);
            if (_dock != null && !_isDragging)
                return expected;
            if (_dock != null)
            {
                Rect dr = _dock.layout;
                if (!float.IsNaN(dr.width) && !float.IsNaN(dr.height) && dr.width > 40f && dr.height > 20f)
                    return new Vector2(dr.width, dr.height);
            }
            return expected;
        }

        private Vector2 GetCurrentDockTopLeft()
        {
            if (_hasCustomPosition) return _customDockPos;
            if (_dock != null)
            {
                Rect dr = _dock.layout;
                if (!float.IsNaN(dr.x) && !float.IsNaN(dr.y) && dr.width > 40f && dr.height > 20f)
                    return new Vector2(dr.x, dr.y);
            }
            Vector2 panel = GetCurrentPanelSize();
            Vector2 expected = GetExpectedDockSize(_collapsed, _expandedWide, panel);
            return new Vector2(DefaultLeftPx, Mathf.Max(ScreenMarginPx, panel.y - DefaultBottomPx - expected.y));
        }

        private void ReclampCustomPositionToViewport()
        {
            if (!_hasCustomPosition || _dock == null) return;
            Vector2 panel = GetCurrentPanelSize();
            Vector2 expected = GetExpectedDockSize(_collapsed, _expandedWide, panel);
            _customDockPos = ClampDockPosition(_customDockPos, expected, panel, ScreenMarginPx);
            ApplyDockPositionStyle();
        }

        private void ApplyDockPositionStyle()
        {
            if (_dock == null) return;
            if (_hasCustomPosition)
            {
                _dock.style.bottom = StyleKeyword.Auto;
                _dock.style.right = StyleKeyword.Auto;
                _dock.style.left = _customDockPos.x;
                _dock.style.top = _customDockPos.y;
            }
            else
            {
                _dock.style.left = StyleKeyword.Null;
                _dock.style.top = StyleKeyword.Null;
                _dock.style.bottom = StyleKeyword.Null;
                _dock.style.right = StyleKeyword.Null;
            }
        }

        private void LoadCustomPositionFromPrefs()
        {
            if (PlayerPrefs.GetInt(PrefCustomPosEnabled, 0) != 1)
            {
                _hasCustomPosition = false;
                ApplyDockPositionStyle();
                return;
            }
            float x = PlayerPrefs.GetFloat(PrefCustomPosX, DefaultLeftPx);
            float y = PlayerPrefs.GetFloat(PrefCustomPosY, 616f);
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
            {
                _hasCustomPosition = false;
                ApplyDockPositionStyle();
                return;
            }
            Vector2 panel = GetCurrentPanelSize();
            Vector2 expected = GetExpectedDockSize(_collapsed, _expandedWide, panel);
            _customDockPos = ClampDockPosition(new Vector2(x, y), expected, panel, ScreenMarginPx);
            _hasCustomPosition = true;
            ApplyDockPositionStyle();
        }

        private void SaveCustomPositionToPrefs()
        {
            PlayerPrefs.SetInt(PrefCustomPosEnabled, 1);
            PlayerPrefs.SetFloat(PrefCustomPosX, _customDockPos.x);
            PlayerPrefs.SetFloat(PrefCustomPosY, _customDockPos.y);
            PlayerPrefs.Save();
        }

        private static void ClearCustomPositionPrefs()
        {
            PlayerPrefs.DeleteKey(PrefCustomPosEnabled);
            PlayerPrefs.DeleteKey(PrefCustomPosX);
            PlayerPrefs.DeleteKey(PrefCustomPosY);
            PlayerPrefs.Save();
        }

        private Button CreateTabButton(string label, OnlineChatChannel channel)
        {
            var btn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                SwitchToChannel(channel, expandIfCollapsed: true);
            }) { text = label, focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(btn);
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

            // /ajuda (ou /help, /tutorial) reabre o guia em vez de ser enviado como mensagem
            if (GlobalChatTutorialContent.IsHelpCommand(text))
            {
                _inputField.value = "";
                _inputField.Blur();
                SetInputFocus(false);
                UpdateInputPlaceholderVisibility();
                StartChatTutorial();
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

            if (_dragHandle != null)
            {
                _dragHandle.tooltip = IsPt
                    ? "Arraste para mover o chat (duplo clique restaura posição)"
                    : "Drag to move chat (double-click resets position)";
            }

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

            // Re-clampa a posição customizada sempre que o tamanho mudar (expandir/minimizar/ampliar)
            ReclampCustomPositionToViewport();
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

                var btn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    OpenClanModal();
                }) { text = IsPt ? "ABRIR QUARTEL DE CLÃS" : "OPEN CLAN HQ", focusable = false };
                UIInputBlocker.AllowFreeCursorModifierClicks(btn);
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
                    string unit = IsPt ? "SOB" : "SOB";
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
