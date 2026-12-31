using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Market;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel modal Obsidian AAA do Mercado Global online entre jogadores.
    /// Organizado em 3 abas simples e intuitivas (Comprar, Vender, Meus Anuncios),
    /// com filtro por categoria, busca, compra rapida, sugestao de preco e correio de resgate.
    /// Zero emojis ou glifos Unicode proibidos; icones PNG reais; paleta obsidiana pura (b - r &lt;= 3).
    /// </summary>
    public sealed class GlobalMarketPanel : MonoBehaviour
    {
        private const string StyleSheetResource = "UI/GlobalMarketModal";
        private const string StyledGuardClass = "pd-settings-styled";
        private const string CleanShopGuardClass = "pd-shop-clean";
        private const string InputFocusOwner = "GlobalMarketInput";

        private const string IconStall = "Textures/UI/Market/icon_market_stall";
        private const string IconSearch = "Textures/UI/Market/icon_market_search";
        private const string IconMailbox = "Textures/UI/Market/icon_market_mailbox";
        private const string IconSellTag = "Textures/UI/Market/icon_market_tag";
        private const string IconCoin = "Textures/UI/panels/icon_sovereign_coin_3d";
        private const string IconRefresh = "Textures/UI/AureaNexo/icon_aurea_refresh";
        private const string IconClose = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_close";
        private const string IconBuyTab = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_buy";
        private const string IconCatPotions = "Textures/UI/Shop/shop_icon_buy_potion";
        private const string IconCatMinerals = "Textures/UI/panels/icon_resource_mineral";
        private const string IconCatGems = "Textures/UI/panels/icon_crystal_dust";
        private const string IconCatEquipment = "Textures/UI/Tabs/tab_equipment_icon";
        private const string IconCatFood = "Textures/UI/Items/food_travel_ration";
        private const string IconCatMaterials = "Textures/UI/Shop/shop_icon_sell_pouch";
        private const string IconCatBlueprints = "Textures/UI/AureaNexo/icon_aurea_exchange";
        private const string IconCatOther = "Textures/UI/Tabs/tab_inventory_icon";
        private const string IconFallbackItem = "Textures/UI/Mocks/item_mock_white";

        private const float ToastDurationSeconds = 3.5f;
        private const float SearchDebounceSeconds = 0.25f;

        private const int TabBuy = 0;
        private const int TabSell = 1;
        private const int TabMine = 2;

        private static readonly MarketCategory[] AllCategories =
        {
            MarketCategory.All,
            MarketCategory.Potions,
            MarketCategory.Minerals,
            MarketCategory.Gems,
            MarketCategory.Equipment,
            MarketCategory.Food,
            MarketCategory.Materials,
            MarketCategory.Blueprints,
            MarketCategory.Other
        };

        private static readonly HashSet<GlobalMarketPanel> OpenInstances = new HashSet<GlobalMarketPanel>();

        private sealed class SellableItemEntry
        {
            public string ItemId;
            public ItemDefinition Definition;
            public ItemQuality Quality;
            public MarketCategory Category;
            public int OwnedQty;
        }

        private readonly struct ItemQualityKey : IEquatable<ItemQualityKey>
        {
            public readonly string ItemId;
            public readonly ItemQuality Quality;

            public ItemQualityKey(string itemId, ItemQuality quality)
            {
                ItemId = itemId ?? string.Empty;
                Quality = quality;
            }

            public bool Equals(ItemQualityKey other)
            {
                return Quality == other.Quality
                       && string.Equals(ItemId, other.ItemId, StringComparison.OrdinalIgnoreCase);
            }

            public override bool Equals(object obj)
            {
                return obj is ItemQualityKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = StringComparer.OrdinalIgnoreCase.GetHashCode(ItemId);
                    return (hash * 397) ^ (int)Quality;
                }
            }
        }

        private sealed class DualResourceBinding
        {
            public readonly string ItemId;
            public readonly PlanetResourceType ResourceType;

            public DualResourceBinding(string itemId, PlanetResourceType resourceType)
            {
                ItemId = itemId;
                ResourceType = resourceType;
            }
        }

        private static readonly DualResourceBinding[] DualResources =
        {
            new DualResourceBinding("res_metals", PlanetResourceType.Metals),
            new DualResourceBinding("res_organic", PlanetResourceType.OrganicMatter),
            new DualResourceBinding("res_minerals", PlanetResourceType.Minerals)
        };

        private static readonly Color ColorOk = new Color(0.322f, 0.722f, 0.478f, 1f);
        private static readonly Color ColorErr = new Color(0.851f, 0.345f, 0.290f, 1f);
        private static readonly Color ColorGold = new Color(0.898f, 0.773f, 0.392f, 1f);
        private static readonly Color ColorMuted = new Color(0.651f, 0.635f, 0.604f, 1f);
        private static readonly Color ColorSubtle = new Color(0.541f, 0.541f, 0.541f, 1f);
        private static readonly Color ColorIvory = new Color(0.941f, 0.922f, 0.882f, 1f);
        private static readonly Color ColorObsidianDivider = new Color(0.118f, 0.118f, 0.118f, 1f);
        private static readonly Color ColorObsidianWell = new Color(0.051f, 0.051f, 0.051f, 1f);
        private static readonly Color ColorObsidianBorder = new Color(0.157f, 0.157f, 0.157f, 1f);

        /// <summary>Indica se qualquer instancia do Mercado Global esta aberta (usado para ocultar chat flutuante).</summary>
        public static bool IsAnyOpen { get; private set; }

        /// <summary>Servico subjacente de consulta e transacoes do Mercado Global.</summary>
        public GlobalMarketService Service { get; private set; }

        /// <summary>Disparado quando o jogador solicita fechar o painel.</summary>
        public event Action OnCloseRequested;

        private UIThemeAndPanelManager _themeManager;
        private GameSession _session;
        private GlobalMarketService _subscribedService;

        private VisualElement _root;
        private VisualElement _shell;

        // Header
        private Label _titleLabel;
        private Label _subtitleLabel;
        private Label _statusPillLabel;
        private Label _balanceValueLabel;
        private Button _refreshBtn;
        private Button _closeBtn;

        // Tabs
        private Button _tabBuyBtn;
        private Label _tabBuyLabel;
        private Button _tabSellBtn;
        private Label _tabSellLabel;
        private Button _tabMineBtn;
        private Label _tabMineLabel;
        private Label _tabMineBadgeLabel;

        // Views
        private VisualElement _buyView;
        private VisualElement _sellView;
        private VisualElement _mineView;

        // Buy Tab
        private readonly Dictionary<MarketCategory, Button> _buyCatButtons = new Dictionary<MarketCategory, Button>(9);
        private readonly Dictionary<MarketCategory, Label> _buyCatLabels = new Dictionary<MarketCategory, Label>(9);
        private TextField _buySearchField;
        private Label _buySearchPlaceholder;
        private Button _buySearchClearBtn;
        private Label _buyActiveCountLabel;
        private Button _buySortBtn;
        private ScrollView _buyListScroll;

        // Quick-Buy Popover
        private VisualElement _quickBuyBackdrop;
        private Label _quickBuyTitleLabel;
        private VisualElement _quickBuyIconWrap;
        private VisualElement _quickBuyIcon;
        private Label _quickBuyItemNameLabel;
        private Label _quickBuyQualityChip;
        private Label _quickBuySellerLabel;
        private Label _quickBuyStockLabel;
        private Label _quickBuyQtyTitleLabel;
        private IntegerField _quickBuyQtyField;
        private Button _quickBuyQtyMaxBtn;
        private Label _quickBuyUnitTitleLabel;
        private Label _quickBuyUnitValueLabel;
        private Label _quickBuySubtotalTitleLabel;
        private Label _quickBuySubtotalValueLabel;
        private Label _quickBuyFeeNoteLabel;
        private Label _quickBuyTotalTitleLabel;
        private Label _quickBuyTotalValueLabel;
        private Label _quickBuyAfterTitleLabel;
        private Label _quickBuyAfterValueLabel;
        private Label _quickBuyOverflowNoteLabel;
        private Button _quickBuyCancelBtn;
        private Button _quickBuyConfirmBtn;

        // Sell Tab
        private Label _sellBagTitleLabel;
        private Label _sellSlotsLabel;
        private TextField _sellSearchField;
        private Label _sellSearchPlaceholder;
        private Button _sellSearchClearBtn;
        private readonly Dictionary<MarketCategory, Button> _sellCatChips = new Dictionary<MarketCategory, Button>(9);
        private ScrollView _sellBagScroll;

        private Label _sellFormTitleLabel;
        private VisualElement _sellEmptyBox;
        private Label _sellEmptyTextLabel;
        private VisualElement _sellFormBody;
        private VisualElement _sellPreviewIconWrap;
        private VisualElement _sellPreviewIcon;
        private Label _sellPreviewNameLabel;
        private Label _sellPreviewQualityChip;
        private Label _sellPreviewOwnedLabel;
        private Label _sellDualNoteLabel;
        private Label _sellAvgTitleLabel;
        private Label _sellAvgValueLabel;
        private Label _sellMinTitleLabel;
        private Label _sellMinValueLabel;
        private Label _sellSalesCountLabel;
        private Button _sellUseSuggestedBtn;
        private Label _sellQtyLabel;
        private IntegerField _sellQtyField;
        private Button _sellQtyHalfBtn;
        private Button _sellQtyMaxBtn;
        private Label _sellPriceLabel;
        private IntegerField _sellPriceField;
        private Label _sellReceiptGrossTitleLabel;
        private Label _sellReceiptGrossValueLabel;
        private Label _sellReceiptTaxTitleLabel;
        private Label _sellReceiptTaxValueLabel;
        private Label _sellReceiptNetTitleLabel;
        private Label _sellReceiptNetValueLabel;
        private Button _sellSubmitBtn;
        private Label _sellExpiryNoteLabel;

        // My Listings & Mailbox Tab
        private Label _mineListingsTitleLabel;
        private Label _mineSlotsLabel;
        private ScrollView _mineListingsScroll;
        private Label _mineMailboxTitleLabel;
        private Label _minePendingLabel;
        private Button _mineClaimAllBtn;
        private ScrollView _mineMailboxScroll;
        private Label _mineSalesTitleLabel;
        private ScrollView _mineSalesScroll;

        // Toast
        private VisualElement _toastRoot;
        private Label _toastLabel;
        private float _toastTimer;

        // State
        private readonly Dictionary<string, Texture2D> _iconCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly List<SellableItemEntry> _sellableAll = new List<SellableItemEntry>(64);
        private readonly List<SellableItemEntry> _sellableFiltered = new List<SellableItemEntry>(64);
        private readonly HashSet<string> _focusedInputs = new HashSet<string>(StringComparer.Ordinal);

        private bool _isInitialized;
        private bool _localOpenState;
        private bool _wasOpenLastFrame;
        private int _activeTab = TabBuy;
        private MarketCategory _buyCategory = MarketCategory.All;
        private MarketSortMode _buySort = MarketSortMode.PriceAsc;
        private string _buySearchText = string.Empty;
        private bool _buySearchPending;
        private float _buySearchDebounceTimer;

        private MarketListing _quickBuyListing;
        private int _quickBuyQty = 1;
        private bool _suppressQuickBuyFieldEvent;

        private MarketCategory _sellCategory = MarketCategory.All;
        private string _sellSearchText = string.Empty;
        private SellableItemEntry _selectedSellEntry;
        private MarketItemPriceStats _selectedSellStats;
        private int _sellQty = 1;
        private int _sellUnitPrice = 1;
        private bool _sellPriceManuallyEdited;
        private bool _suppressSellFieldEvents;
        private int _sellStatsRequestId;
        private bool _isSubmittingSell;
        private bool _isSubmittingBuy;

        private GameLanguage _lastLanguage = (GameLanguage)(-1);
        private int _lastBalance = int.MinValue;
        private bool _lastOnlineMode;
        private int _lastPendingCount = -1;
        private bool _sellBagDirty;

        public void Initialize(UIThemeAndPanelManager themeManager, GameSession session = null)
        {
            _themeManager = themeManager;
            AttachSession(session);
            EnsureService();

            if (!_isInitialized)
            {
                BuildUi();
                _isInitialized = true;
            }

            if (_themeManager != null && _root != null)
            {
                _themeManager.RegisterPanel(ExclusivePanelId.GlobalMarket, _root);
            }

            RefreshLocalizedStaticText();
            UpdateHeaderState();
            UpdateTabVisuals();
            UpdateBuyCategoryVisuals();
            UpdateSellCategoryChipVisuals();
            UpdateBuySortButtonVisual();
            RefreshSellBag();
            RenderActiveTab();
            SyncOpenRegistry();
        }

        public void SetSession(GameSession session)
        {
            AttachSession(session);
            EnsureService();
            Service?.Configure(_session);
            _lastBalance = int.MinValue;
            RefreshLocalizedStaticText();
            UpdateHeaderState();
            RefreshSellBag();
            if (IsPanelCurrentlyOpen())
                RenderActiveTab();
        }

        public void OpenMarket(MarketCategory initialCategory = MarketCategory.All, int initialTab = 0)
        {
            if (!_isInitialized)
            {
                BuildUi();
                _isInitialized = true;
                if (_themeManager != null && _root != null)
                    _themeManager.RegisterPanel(ExclusivePanelId.GlobalMarket, _root);
            }

            EnsureService();
            Service?.Configure(_session);

            _buyCategory = initialCategory;
            _activeTab = ClampTab(initialTab);
            CloseQuickBuyPopover();

            _localOpenState = true;
            _themeManager?.OpenExclusive(ExclusivePanelId.GlobalMarket);
            SyncOpenRegistry();

            RefreshLocalizedStaticText();
            UpdateHeaderState();
            UpdateTabVisuals();
            UpdateBuyCategoryVisuals();
            UpdateSellCategoryChipVisuals();
            UpdateBuySortButtonVisual();
            RefreshSellBag();
            RenderActiveTab();
            TriggerFullRefresh(showToast: false);
        }

        public void CloseMarket()
        {
            CloseQuickBuyPopover();
            ClearAllInputFocus();
            _localOpenState = false;

            if (_themeManager != null && _themeManager.IsPanelOpen(ExclusivePanelId.GlobalMarket))
                _themeManager.CloseAll();

            SyncOpenRegistry();
            OnCloseRequested?.Invoke();
        }

        private void Update()
        {
            if (!_isInitialized || _root == null)
                return;

            SyncOpenRegistry();
            bool open = IsPanelCurrentlyOpen();

            if (_wasOpenLastFrame && !open)
            {
                _localOpenState = false;
                CloseQuickBuyPopover();
                ClearAllInputFocus();
            }
            _wasOpenLastFrame = open;

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f)
                    HideToast();
            }

            if (!open)
                return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (_quickBuyListing != null)
                    CloseQuickBuyPopover();
                else
                    CloseMarket();
                return;
            }

            if (_buySearchPending)
            {
                _buySearchDebounceTimer -= Time.unscaledDeltaTime;
                if (_buySearchDebounceTimer <= 0f)
                {
                    _buySearchPending = false;
                    RequestBuyListingsRefresh();
                }
            }

            GameLanguage lang = ResolveLanguage();
            if (lang != _lastLanguage)
            {
                RefreshLocalizedStaticText();
                RefreshSellBag();
                RenderActiveTab();
                return;
            }

            int balance = GetCurrentSobBalance();
            bool online = Service != null && Service.IsOnlineMode;
            int pending = Service != null ? Math.Max(0, Service.PendingClaimCount) : 0;
            if (balance != _lastBalance || online != _lastOnlineMode || pending != _lastPendingCount)
            {
                UpdateHeaderState();
                if (_quickBuyListing != null)
                    UpdateQuickBuyReceipt();
            }

            if (_sellBagDirty)
            {
                _sellBagDirty = false;
                if (_activeTab == TabSell)
                {
                    RefreshSellBag();
                    RenderSellBagRows();
                    SyncSellComposer();
                }
            }
        }

        private void OnDisable()
        {
            _localOpenState = false;
            _wasOpenLastFrame = false;
            ClearAllInputFocus();
            OpenInstances.Remove(this);
            IsAnyOpen = OpenInstances.Count > 0;
        }

        private void OnDestroy()
        {
            DetachSession();
            DetachService();
            ClearAllInputFocus();
            OpenInstances.Remove(this);
            IsAnyOpen = OpenInstances.Count > 0;
        }

        private void EnsureService()
        {
            if (Service == null)
            {
                Service = new GlobalMarketService();
                Service.Configure(_session);
            }

            if (_subscribedService == Service)
                return;

            DetachService();
            _subscribedService = Service;
            _subscribedService.OnMarketUpdated += HandleMarketUpdated;
            _subscribedService.OnStatusToast += HandleServiceToast;
        }

        private void DetachService()
        {
            if (_subscribedService == null)
                return;

            _subscribedService.OnMarketUpdated -= HandleMarketUpdated;
            _subscribedService.OnStatusToast -= HandleServiceToast;
            _subscribedService = null;
        }

        private void AttachSession(GameSession session)
        {
            if (_session == session)
                return;

            DetachSession();
            _session = session;
            if (_session != null)
                _session.OnStateChanged += HandleSessionStateChanged;
        }

        private void DetachSession()
        {
            if (_session == null)
                return;

            _session.OnStateChanged -= HandleSessionStateChanged;
            _session = null;
        }

        private void HandleSessionStateChanged()
        {
            _sellBagDirty = true;
            _lastBalance = int.MinValue;
        }

        private void HandleMarketUpdated()
        {
            if (!_isInitialized)
                return;

            UpdateHeaderState();
            UpdateSellSlotsLabel();

            if (!IsPanelCurrentlyOpen())
                return;

            if (_activeTab == TabBuy)
                RenderBuyListings();
            else if (_activeTab == TabSell)
            {
                RefreshSellBag();
                RenderSellBagRows();
                SyncSellComposer();
            }
            else if (_activeTab == TabMine)
                RenderMyMarketTab();

            if (_quickBuyListing != null)
            {
                MarketListing updated = FindActiveListingById(_quickBuyListing.Id);
                if (updated == null || !updated.IsActive)
                {
                    CloseQuickBuyPopover();
                }
                else
                {
                    _quickBuyListing = updated;
                    ClampAndRefreshQuickBuyQty();
                }
            }
        }

        private void HandleServiceToast(string message, bool isError)
        {
            if (!string.IsNullOrWhiteSpace(message))
                ShowToast(message, isError);
        }

        private bool IsPanelCurrentlyOpen()
        {
            if (_themeManager != null)
                return _themeManager.IsPanelOpen(ExclusivePanelId.GlobalMarket);
            return _localOpenState;
        }

        private void SyncOpenRegistry()
        {
            bool open = isActiveAndEnabled && _isInitialized && IsPanelCurrentlyOpen();
            if (open)
                OpenInstances.Add(this);
            else
                OpenInstances.Remove(this);
            IsAnyOpen = OpenInstances.Count > 0;
        }

        // --------------------------------------------------------------------
        // UI Construction
        // --------------------------------------------------------------------

        private void BuildUi()
        {
            _root = new VisualElement { name = "GlobalMarketOverlay" };
            _root.AddToClassList("gm-overlay");
            _root.AddToClassList(CleanShopGuardClass);

            StyleSheet sheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (sheet != null && !_root.styleSheets.Contains(sheet))
                _root.styleSheets.Add(sheet);

            _root.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _root)
                    CloseMarket();
            });

            _shell = new VisualElement { name = "GlobalMarketShell" };
            _shell.AddToClassList("gm-shell");
            _root.Add(_shell);

            BuildHeader(_shell);
            BuildTabBar(_shell);

            var body = new VisualElement { name = "GlobalMarketBody" };
            body.AddToClassList("gm-body");
            _shell.Add(body);

            BuildBuyView(body);
            BuildSellView(body);
            BuildMineView(body);

            BuildQuickBuyPopover(_shell);
            BuildToastBanner(_shell);
        }

        private void BuildHeader(VisualElement parent)
        {
            var header = new VisualElement { name = "GlobalMarketHeader" };
            header.AddToClassList("gm-header");
            parent.Add(header);

            var left = new VisualElement { name = "GlobalMarketHeaderLeft" };
            left.AddToClassList("gm-header-left");
            header.Add(left);

            var titleIcon = new VisualElement { name = "GlobalMarketTitleIcon", pickingMode = PickingMode.Ignore };
            titleIcon.AddToClassList("gm-title-icon");
            SetBackgroundIcon(titleIcon, IconStall);
            left.Add(titleIcon);

            var titleCol = new VisualElement { name = "GlobalMarketTitleCol" };
            titleCol.AddToClassList("gm-title-col");
            left.Add(titleCol);

            _titleLabel = CreateGuardedLabel(string.Empty, "gm-title", "GlobalMarketTitle");
            _subtitleLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketSubtitle");
            titleCol.Add(_titleLabel);
            titleCol.Add(_subtitleLabel);

            _statusPillLabel = CreateGuardedLabel(string.Empty, "gm-status-pill", "GlobalMarketStatusPill");
            left.Add(_statusPillLabel);

            var right = new VisualElement { name = "GlobalMarketHeaderRight" };
            right.AddToClassList("gm-header-right");
            header.Add(right);

            var balanceChip = new VisualElement { name = "GlobalMarketBalanceChip" };
            balanceChip.AddToClassList("gm-balance-chip");
            right.Add(balanceChip);

            var coinIcon = new VisualElement { name = "GlobalMarketCoinIcon", pickingMode = PickingMode.Ignore };
            coinIcon.AddToClassList("gm-balance-icon");
            SetBackgroundIcon(coinIcon, IconCoin);
            balanceChip.Add(coinIcon);

            _balanceValueLabel = CreateGuardedLabel("0 SOB", "gm-balance-value", "GlobalMarketBalanceValue");
            balanceChip.Add(_balanceValueLabel);

            _refreshBtn = CreateIconButton("GlobalMarketRefreshBtn", "gm-icon-btn", IconRefresh, 17f, () =>
            {
                TriggerFullRefresh(showToast: true);
            });
            right.Add(_refreshBtn);

            _closeBtn = CreateIconButton("GlobalMarketCloseBtn", "gm-close-btn", IconClose, 15f, CloseMarket);
            right.Add(_closeBtn);
        }

        private void BuildTabBar(VisualElement parent)
        {
            var bar = new VisualElement { name = "GlobalMarketTabBar" };
            bar.AddToClassList("gm-tab-bar");
            parent.Add(bar);

            _tabBuyBtn = CreateTabButton("GlobalMarketTabBuy", IconBuyTab, out _tabBuyLabel, () => SwitchTab(TabBuy));
            bar.Add(_tabBuyBtn);

            _tabSellBtn = CreateTabButton("GlobalMarketTabSell", IconSellTag, out _tabSellLabel, () => SwitchTab(TabSell));
            bar.Add(_tabSellBtn);

            _tabMineBtn = CreateTabButton("GlobalMarketTabMine", IconMailbox, out _tabMineLabel, () => SwitchTab(TabMine));
            _tabMineBadgeLabel = CreateGuardedLabel("0", "gm-tab-badge", "GlobalMarketMineBadge");
            _tabMineBadgeLabel.pickingMode = PickingMode.Ignore;
            _tabMineBadgeLabel.style.display = DisplayStyle.None;
            _tabMineBtn.Add(_tabMineBadgeLabel);
            bar.Add(_tabMineBtn);
        }

        private Button CreateTabButton(string name, string iconPath, out Label labelOut, Action onClick)
        {
            var btn = new Button(onClick)
            {
                name = name,
                text = string.Empty
            };
            btn.AddToClassList("gm-tab-btn");
            btn.AddToClassList(StyledGuardClass);

            var icon = new Image
            {
                image = LoadIcon(iconPath),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            icon.style.width = 16f;
            icon.style.height = 16f;
            icon.style.marginRight = 8f;
            icon.style.flexShrink = 0f;
            btn.Add(icon);

            labelOut = new Label(string.Empty) { name = name + "Label" };
            labelOut.AddToClassList(StyledGuardClass);
            labelOut.pickingMode = PickingMode.Ignore;
            btn.Add(labelOut);

            return btn;
        }

        private void BuildBuyView(VisualElement body)
        {
            _buyView = new VisualElement { name = "GlobalMarketBuyView" };
            _buyView.style.flexDirection = FlexDirection.Row;
            _buyView.style.alignItems = Align.Stretch;
            _buyView.style.flexGrow = 1f;
            _buyView.style.flexShrink = 1f;
            _buyView.style.minWidth = 0f;
            _buyView.style.minHeight = 0f;
            _buyView.style.width = Length.Percent(100f);
            body.Add(_buyView);

            // Category rail
            var rail = new VisualElement { name = "GlobalMarketCatRail" };
            rail.AddToClassList("gm-cat-rail");
            _buyView.Add(rail);

            _buyCatButtons.Clear();
            _buyCatLabels.Clear();
            for (int i = 0; i < AllCategories.Length; i++)
            {
                MarketCategory cat = AllCategories[i];
                var btn = new Button(() => SelectBuyCategory(cat))
                {
                    name = "GlobalMarketCat_" + GlobalMarketRules.ToServerCategory(cat),
                    text = string.Empty
                };
                btn.AddToClassList("gm-cat-btn");
                btn.AddToClassList(StyledGuardClass);

                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("gm-cat-icon");
                SetBackgroundIcon(icon, ResolveCategoryIcon(cat));
                btn.Add(icon);

                Label lbl = CreateGuardedLabel(string.Empty, "gm-cat-label", btn.name + "Label");
                lbl.pickingMode = PickingMode.Ignore;
                btn.Add(lbl);

                _buyCatButtons[cat] = btn;
                _buyCatLabels[cat] = lbl;
                rail.Add(btn);
            }

            // Main column
            var mainCol = new VisualElement { name = "GlobalMarketMainCol" };
            mainCol.AddToClassList("gm-main-col");
            _buyView.Add(mainCol);

            var toolbar = new VisualElement { name = "GlobalMarketToolbar" };
            toolbar.AddToClassList("gm-toolbar");
            mainCol.Add(toolbar);

            VisualElement searchWrap = BuildSearchBar(
                "GlobalMarketBuySearch",
                out _buySearchField,
                out _buySearchPlaceholder,
                out _buySearchClearBtn,
                val =>
                {
                    _buySearchText = val ?? string.Empty;
                    UpdateSearchOverlay(_buySearchPlaceholder, _buySearchClearBtn, _buySearchText);
                    RenderBuyListings();
                    _buySearchPending = true;
                    _buySearchDebounceTimer = SearchDebounceSeconds;
                },
                () =>
                {
                    _buySearchField.SetValueWithoutNotify(string.Empty);
                    _buySearchText = string.Empty;
                    UpdateSearchOverlay(_buySearchPlaceholder, _buySearchClearBtn, _buySearchText);
                    _buySearchPending = false;
                    RenderBuyListings();
                    RequestBuyListingsRefresh();
                });
            toolbar.Add(searchWrap);

            _buyActiveCountLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketActiveCount");
            _buyActiveCountLabel.style.marginLeft = 4f;
            _buyActiveCountLabel.style.marginRight = 6f;
            _buyActiveCountLabel.style.flexShrink = 0f;
            _buyActiveCountLabel.style.color = ColorMuted;
            toolbar.Add(_buyActiveCountLabel);

            _buySortBtn = CreateGuardedButton(string.Empty, "gm-sort-btn", "GlobalMarketSortBtn", CycleBuySort);
            toolbar.Add(_buySortBtn);

            _buyListScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketListScroll" };
            _buyListScroll.AddToClassList("gm-list-scroll");
            _buyListScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            mainCol.Add(_buyListScroll);
        }

        private void BuildSellView(VisualElement body)
        {
            _sellView = new VisualElement { name = "GlobalMarketSellView" };
            _sellView.AddToClassList("gm-sell-layout");
            _sellView.style.display = DisplayStyle.None;
            body.Add(_sellView);

            // Left: tradable bag column
            var bagCol = new VisualElement { name = "GlobalMarketSellBagCol" };
            bagCol.AddToClassList("gm-sell-bag-col");
            _sellView.Add(bagCol);

            var bagHeader = new VisualElement { name = "GlobalMarketSellBagHeader" };
            bagHeader.AddToClassList("gm-section-header");
            bagCol.Add(bagHeader);

            _sellBagTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GlobalMarketSellBagTitle");
            _sellSlotsLabel = CreateGuardedLabel("0/30", "gm-status-pill", "GlobalMarketSellSlots");
            bagHeader.Add(_sellBagTitleLabel);
            bagHeader.Add(_sellSlotsLabel);

            VisualElement sellSearchWrap = BuildSearchBar(
                "GlobalMarketSellSearch",
                out _sellSearchField,
                out _sellSearchPlaceholder,
                out _sellSearchClearBtn,
                val =>
                {
                    _sellSearchText = val ?? string.Empty;
                    UpdateSearchOverlay(_sellSearchPlaceholder, _sellSearchClearBtn, _sellSearchText);
                    FilterSellableItems();
                    RenderSellBagRows();
                },
                () =>
                {
                    _sellSearchField.SetValueWithoutNotify(string.Empty);
                    _sellSearchText = string.Empty;
                    UpdateSearchOverlay(_sellSearchPlaceholder, _sellSearchClearBtn, _sellSearchText);
                    FilterSellableItems();
                    RenderSellBagRows();
                });
            sellSearchWrap.style.marginRight = 0f;
            sellSearchWrap.style.marginBottom = 8f;
            sellSearchWrap.style.flexGrow = 0f;
            sellSearchWrap.style.flexShrink = 0f;
            bagCol.Add(sellSearchWrap);

            var chipRow = new VisualElement { name = "GlobalMarketSellCatChips" };
            chipRow.AddToClassList("gm-sell-chip-row");
            bagCol.Add(chipRow);

            _sellCatChips.Clear();
            for (int i = 0; i < AllCategories.Length; i++)
            {
                MarketCategory cat = AllCategories[i];
                Button chip = CreateGuardedButton(
                    string.Empty,
                    "gm-sell-chip",
                    "GlobalMarketSellChip_" + GlobalMarketRules.ToServerCategory(cat),
                    () => SelectSellCategory(cat));
                _sellCatChips[cat] = chip;
                chipRow.Add(chip);
            }

            _sellBagScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketSellBagScroll" };
            _sellBagScroll.AddToClassList("gm-sell-bag-scroll");
            _sellBagScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            bagCol.Add(_sellBagScroll);

            // Right: composer card
            var formCol = new VisualElement { name = "GlobalMarketSellFormCol" };
            formCol.AddToClassList("gm-sell-form-col");
            _sellView.Add(formCol);

            var formHeader = new VisualElement { name = "GlobalMarketSellFormHeader" };
            formHeader.AddToClassList("gm-section-header");
            formCol.Add(formHeader);

            _sellFormTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GlobalMarketSellFormTitle");
            formHeader.Add(_sellFormTitleLabel);

            _sellEmptyBox = new VisualElement { name = "GlobalMarketSellEmptyBox" };
            _sellEmptyBox.AddToClassList("gm-empty-box");
            _sellEmptyTextLabel = CreateGuardedLabel(string.Empty, "gm-empty-text", "GlobalMarketSellEmptyText");
            _sellEmptyBox.Add(_sellEmptyTextLabel);
            formCol.Add(_sellEmptyBox);

            var formScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketSellFormScroll" };
            formScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            formScroll.style.flexGrow = 1f;
            formScroll.style.flexShrink = 1f;
            formScroll.style.minHeight = 0f;
            formCol.Add(formScroll);

            _sellFormBody = new VisualElement { name = "GlobalMarketSellFormBody" };
            _sellFormBody.style.flexDirection = FlexDirection.Column;
            _sellFormBody.style.alignItems = Align.Stretch;
            formScroll.Add(_sellFormBody);

            // Preview card
            var preview = new VisualElement { name = "GlobalMarketSellPreview" };
            preview.AddToClassList("gm-sell-preview");
            _sellFormBody.Add(preview);

            _sellPreviewIconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            _sellPreviewIconWrap.AddToClassList("gm-listing-icon-wrap");
            _sellPreviewIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            _sellPreviewIcon.AddToClassList("gm-listing-icon");
            _sellPreviewIconWrap.Add(_sellPreviewIcon);
            preview.Add(_sellPreviewIconWrap);

            var previewInfo = new VisualElement { pickingMode = PickingMode.Ignore };
            previewInfo.AddToClassList("gm-listing-info");
            previewInfo.style.marginRight = 0f;
            preview.Add(previewInfo);

            _sellPreviewNameLabel = CreateGuardedLabel(string.Empty, "gm-listing-name", "GlobalMarketSellPreviewName");
            previewInfo.Add(_sellPreviewNameLabel);

            var previewMeta = new VisualElement { pickingMode = PickingMode.Ignore };
            previewMeta.AddToClassList("gm-listing-meta");
            _sellPreviewQualityChip = CreateGuardedLabel(string.Empty, "gm-quality-chip", "GlobalMarketSellPreviewQuality");
            _sellPreviewOwnedLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketSellPreviewOwned");
            _sellPreviewOwnedLabel.style.marginTop = 0f;
            previewMeta.Add(_sellPreviewQualityChip);
            previewMeta.Add(_sellPreviewOwnedLabel);
            previewInfo.Add(previewMeta);

            _sellDualNoteLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketSellDualNote");
            _sellDualNoteLabel.style.color = ColorGold;
            _sellDualNoteLabel.style.marginTop = 3f;
            _sellDualNoteLabel.style.display = DisplayStyle.None;
            previewInfo.Add(_sellDualNoteLabel);

            // Market price stats strip
            var statsStrip = new VisualElement { name = "GlobalMarketSellStatsStrip" };
            statsStrip.AddToClassList("gm-sell-stats-strip");
            _sellFormBody.Add(statsStrip);

            var statsLeft = new VisualElement();
            statsLeft.style.flexDirection = FlexDirection.Row;
            statsLeft.style.alignItems = Align.Center;
            statsLeft.style.flexShrink = 1f;
            statsLeft.style.minWidth = 0f;
            statsStrip.Add(statsLeft);

            var avgCol = CreateMiniStatCol("GlobalMarketSellAvg", out _sellAvgTitleLabel, out _sellAvgValueLabel);
            avgCol.style.marginRight = 14f;
            statsLeft.Add(avgCol);

            var minCol = CreateMiniStatCol("GlobalMarketSellMin", out _sellMinTitleLabel, out _sellMinValueLabel);
            statsLeft.Add(minCol);

            var statsRight = new VisualElement();
            statsRight.style.flexDirection = FlexDirection.Column;
            statsRight.style.alignItems = Align.FlexEnd;
            statsRight.style.flexShrink = 0f;
            statsStrip.Add(statsRight);

            _sellUseSuggestedBtn = CreateGuardedButton(string.Empty, "gm-sell-chip", "GlobalMarketUseSuggestedBtn", ApplySuggestedSellPrice);
            _sellUseSuggestedBtn.style.marginRight = 0f;
            _sellUseSuggestedBtn.style.marginBottom = 2f;
            statsRight.Add(_sellUseSuggestedBtn);

            _sellSalesCountLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketSellSalesCount");
            _sellSalesCountLabel.style.fontSize = 9.5f;
            _sellSalesCountLabel.style.color = ColorSubtle;
            statsRight.Add(_sellSalesCountLabel);

            // Quantity
            _sellQtyLabel = CreateGuardedLabel(string.Empty, "gm-sell-field-label", "GlobalMarketSellQtyLabel");
            _sellFormBody.Add(_sellQtyLabel);

            _sellQtyField = CreateTrackedIntegerField("GlobalMarketSellQtyField", "gm-sell-input", 1, val =>
            {
                if (_suppressSellFieldEvents)
                    return;
                _sellQty = ClampSellQuantity(val);
                if (_sellQty != val)
                {
                    _suppressSellFieldEvents = true;
                    _sellQtyField.SetValueWithoutNotify(_sellQty);
                    _suppressSellFieldEvents = false;
                }
                UpdateSellReceipt();
            });
            _sellFormBody.Add(_sellQtyField);

            var qtyChipRow = new VisualElement { name = "GlobalMarketSellQtyChips" };
            qtyChipRow.AddToClassList("gm-sell-chip-row");
            qtyChipRow.style.marginBottom = 4f;
            _sellFormBody.Add(qtyChipRow);

            Button qty1Btn = CreateGuardedButton("1", "gm-sell-chip", "GlobalMarketSellQty1", () => SetSellQuantity(1));
            _sellQtyHalfBtn = CreateGuardedButton("50%", "gm-sell-chip", "GlobalMarketSellQtyHalf", () =>
            {
                if (_selectedSellEntry != null)
                    SetSellQuantity(Math.Max(1, GetMaxListableQty(_selectedSellEntry) / 2));
            });
            _sellQtyMaxBtn = CreateGuardedButton("MAX", "gm-sell-chip", "GlobalMarketSellQtyMax", () =>
            {
                if (_selectedSellEntry != null)
                    SetSellQuantity(GetMaxListableQty(_selectedSellEntry));
            });
            qtyChipRow.Add(qty1Btn);
            qtyChipRow.Add(_sellQtyHalfBtn);
            qtyChipRow.Add(_sellQtyMaxBtn);

            // Price
            _sellPriceLabel = CreateGuardedLabel(string.Empty, "gm-sell-field-label", "GlobalMarketSellPriceLabel");
            _sellFormBody.Add(_sellPriceLabel);

            _sellPriceField = CreateTrackedIntegerField("GlobalMarketSellPriceField", "gm-sell-input", 1, val =>
            {
                if (_suppressSellFieldEvents)
                    return;
                _sellPriceManuallyEdited = true;
                _sellUnitPrice = ClampUnitPrice(val);
                if (_sellUnitPrice != val)
                {
                    _suppressSellFieldEvents = true;
                    _sellPriceField.SetValueWithoutNotify(_sellUnitPrice);
                    _suppressSellFieldEvents = false;
                }
                UpdateSellReceipt();
            });
            _sellFormBody.Add(_sellPriceField);

            var priceChipRow = new VisualElement { name = "GlobalMarketSellPriceChips" };
            priceChipRow.AddToClassList("gm-sell-chip-row");
            priceChipRow.style.marginBottom = 8f;
            _sellFormBody.Add(priceChipRow);

            priceChipRow.Add(CreateGuardedButton("-10%", "gm-sell-chip", "GlobalMarketPriceMinus10", () => AdjustSellPricePercent(0.90d)));
            priceChipRow.Add(CreateGuardedButton("-1", "gm-sell-chip", "GlobalMarketPriceMinus1", () => AdjustSellPriceDelta(-1)));
            priceChipRow.Add(CreateGuardedButton("+1", "gm-sell-chip", "GlobalMarketPricePlus1", () => AdjustSellPriceDelta(1)));
            priceChipRow.Add(CreateGuardedButton("+10%", "gm-sell-chip", "GlobalMarketPricePlus10", () => AdjustSellPricePercent(1.10d)));

            // Receipt
            var receipt = new VisualElement { name = "GlobalMarketSellReceipt" };
            receipt.AddToClassList("gm-receipt-box");
            receipt.style.marginBottom = 10f;
            _sellFormBody.Add(receipt);

            receipt.Add(CreateReceiptRow("GlobalMarketSellGross", false, out _sellReceiptGrossTitleLabel, out _sellReceiptGrossValueLabel));
            receipt.Add(CreateReceiptRow("GlobalMarketSellTax", false, out _sellReceiptTaxTitleLabel, out _sellReceiptTaxValueLabel));
            receipt.Add(CreateReceiptRow("GlobalMarketSellNet", true, out _sellReceiptNetTitleLabel, out _sellReceiptNetValueLabel));

            _sellSubmitBtn = CreateGuardedButton(string.Empty, "gm-btn-primary", "GlobalMarketSellSubmitBtn", HandleSubmitListing);
            _sellSubmitBtn.style.width = Length.Percent(100f);
            _sellFormBody.Add(_sellSubmitBtn);

            _sellExpiryNoteLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketSellExpiryNote");
            _sellExpiryNoteLabel.style.marginTop = 6f;
            _sellExpiryNoteLabel.style.color = ColorSubtle;
            _sellExpiryNoteLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _sellExpiryNoteLabel.style.fontSize = 10f;
            _sellFormBody.Add(_sellExpiryNoteLabel);
        }

        private void BuildMineView(VisualElement body)
        {
            _mineView = new VisualElement { name = "GlobalMarketMineView" };
            _mineView.AddToClassList("gm-mine-layout");
            _mineView.style.display = DisplayStyle.None;
            body.Add(_mineView);

            // Left column: Active listings
            var leftCol = new VisualElement { name = "GlobalMarketMineListingsCol" };
            leftCol.AddToClassList("gm-mine-col");
            _mineView.Add(leftCol);

            var leftHeader = new VisualElement { name = "GlobalMarketMineListingsHeader" };
            leftHeader.AddToClassList("gm-section-header");
            leftCol.Add(leftHeader);

            _mineListingsTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GlobalMarketMineListingsTitle");
            _mineSlotsLabel = CreateGuardedLabel("0/30", "gm-status-pill", "GlobalMarketMineSlots");
            leftHeader.Add(_mineListingsTitleLabel);
            leftHeader.Add(_mineSlotsLabel);

            _mineListingsScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketMineListingsScroll" };
            _mineListingsScroll.AddToClassList("gm-mine-scroll");
            _mineListingsScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            leftCol.Add(_mineListingsScroll);

            // Right column: Mailbox (top) + Recent Sales (bottom)
            var rightCol = new VisualElement { name = "GlobalMarketMineRightCol" };
            rightCol.AddToClassList("gm-mine-col");
            _mineView.Add(rightCol);

            var mailWrap = new VisualElement { name = "GlobalMarketMailboxSection" };
            mailWrap.style.flexDirection = FlexDirection.Column;
            mailWrap.style.alignItems = Align.Stretch;
            mailWrap.style.flexGrow = 1.2f;
            mailWrap.style.flexShrink = 1f;
            mailWrap.style.flexBasis = 0f;
            mailWrap.style.minHeight = 0f;
            rightCol.Add(mailWrap);

            var mailHeader = new VisualElement { name = "GlobalMarketMailboxHeader" };
            mailHeader.AddToClassList("gm-section-header");
            mailWrap.Add(mailHeader);

            var mailTitleGroup = new VisualElement();
            mailTitleGroup.style.flexDirection = FlexDirection.Row;
            mailTitleGroup.style.alignItems = Align.Center;
            mailTitleGroup.style.flexShrink = 1f;
            mailTitleGroup.style.minWidth = 0f;
            mailHeader.Add(mailTitleGroup);

            _mineMailboxTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GlobalMarketMailboxTitle");
            _minePendingLabel = CreateGuardedLabel(string.Empty, "gm-status-pill", "GlobalMarketMailboxPending");
            _minePendingLabel.style.marginLeft = 8f;
            mailTitleGroup.Add(_mineMailboxTitleLabel);
            mailTitleGroup.Add(_minePendingLabel);

            _mineClaimAllBtn = CreateGuardedButton(string.Empty, "gm-claim-all-btn", "GlobalMarketClaimAllBtn", HandleClaimAllMailbox);
            mailHeader.Add(_mineClaimAllBtn);

            _mineMailboxScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketMailboxScroll" };
            _mineMailboxScroll.AddToClassList("gm-mine-scroll");
            _mineMailboxScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            mailWrap.Add(_mineMailboxScroll);

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.style.height = 1f;
            divider.style.flexShrink = 0f;
            divider.style.marginTop = 10f;
            divider.style.marginBottom = 10f;
            divider.style.backgroundColor = ColorObsidianDivider;
            rightCol.Add(divider);

            var salesWrap = new VisualElement { name = "GlobalMarketSalesSection" };
            salesWrap.style.flexDirection = FlexDirection.Column;
            salesWrap.style.alignItems = Align.Stretch;
            salesWrap.style.flexGrow = 0.85f;
            salesWrap.style.flexShrink = 1f;
            salesWrap.style.flexBasis = 0f;
            salesWrap.style.minHeight = 0f;
            rightCol.Add(salesWrap);

            var salesHeader = new VisualElement { name = "GlobalMarketSalesHeader" };
            salesHeader.AddToClassList("gm-section-header");
            salesWrap.Add(salesHeader);

            _mineSalesTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GlobalMarketSalesTitle");
            salesHeader.Add(_mineSalesTitleLabel);

            _mineSalesScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketSalesScroll" };
            _mineSalesScroll.AddToClassList("gm-mine-scroll");
            _mineSalesScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            salesWrap.Add(_mineSalesScroll);
        }

        private void BuildQuickBuyPopover(VisualElement parent)
        {
            _quickBuyBackdrop = new VisualElement { name = "GlobalMarketQuickBuyBackdrop" };
            _quickBuyBackdrop.AddToClassList("gm-quickbuy-backdrop");
            _quickBuyBackdrop.style.display = DisplayStyle.None;
            _quickBuyBackdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _quickBuyBackdrop)
                    CloseQuickBuyPopover();
            });
            parent.Add(_quickBuyBackdrop);

            var card = new VisualElement { name = "GlobalMarketQuickBuyCard" };
            card.AddToClassList("gm-quickbuy-card");
            _quickBuyBackdrop.Add(card);

            var head = new VisualElement { name = "GlobalMarketQuickBuyHead" };
            head.AddToClassList("gm-quickbuy-head");
            card.Add(head);

            _quickBuyTitleLabel = CreateGuardedLabel(string.Empty, "gm-quickbuy-title", "GlobalMarketQuickBuyTitle");
            Button qbClose = CreateIconButton("GlobalMarketQuickBuyClose", "gm-close-btn", IconClose, 14f, CloseQuickBuyPopover);
            head.Add(_quickBuyTitleLabel);
            head.Add(qbClose);

            // Preview
            var preview = new VisualElement { name = "GlobalMarketQuickBuyPreview" };
            preview.AddToClassList("gm-sell-preview");
            card.Add(preview);

            _quickBuyIconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            _quickBuyIconWrap.AddToClassList("gm-listing-icon-wrap");
            _quickBuyIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            _quickBuyIcon.AddToClassList("gm-listing-icon");
            _quickBuyIconWrap.Add(_quickBuyIcon);
            preview.Add(_quickBuyIconWrap);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("gm-listing-info");
            info.style.marginRight = 8f;
            preview.Add(info);

            _quickBuyItemNameLabel = CreateGuardedLabel(string.Empty, "gm-listing-name", "GlobalMarketQuickBuyItemName");
            info.Add(_quickBuyItemNameLabel);

            var meta = new VisualElement { pickingMode = PickingMode.Ignore };
            meta.AddToClassList("gm-listing-meta");
            _quickBuyQualityChip = CreateGuardedLabel(string.Empty, "gm-quality-chip", "GlobalMarketQuickBuyQuality");
            _quickBuySellerLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketQuickBuySeller");
            _quickBuySellerLabel.style.marginTop = 0f;
            meta.Add(_quickBuyQualityChip);
            meta.Add(_quickBuySellerLabel);
            info.Add(meta);

            _quickBuyStockLabel = CreateGuardedLabel("x0", "gm-listing-qty", "GlobalMarketQuickBuyStock");
            _quickBuyStockLabel.style.marginRight = 0f;
            preview.Add(_quickBuyStockLabel);

            // Quantity controls
            var qtyRow = new VisualElement { name = "GlobalMarketQuickBuyQtyRow" };
            qtyRow.AddToClassList("gm-quickbuy-row");
            card.Add(qtyRow);

            _quickBuyQtyTitleLabel = CreateGuardedLabel(string.Empty, "gm-sell-field-label", "GlobalMarketQuickBuyQtyTitle");
            _quickBuyQtyTitleLabel.style.marginTop = 0f;
            _quickBuyQtyTitleLabel.style.marginBottom = 0f;
            qtyRow.Add(_quickBuyQtyTitleLabel);

            var controls = new VisualElement { name = "GlobalMarketQuickBuyControls" };
            controls.AddToClassList("gm-qty-controls");
            qtyRow.Add(controls);

            controls.Add(CreateGuardedButton("-", "gm-qty-btn", "GlobalMarketQbMinus", () => SetQuickBuyQty(_quickBuyQty - 1)));
            _quickBuyQtyField = CreateTrackedIntegerField("GlobalMarketQbInput", "gm-qty-input", 1, val =>
            {
                if (_suppressQuickBuyFieldEvent)
                    return;
                SetQuickBuyQty(val);
            });
            controls.Add(_quickBuyQtyField);
            controls.Add(CreateGuardedButton("+", "gm-qty-btn", "GlobalMarketQbPlus", () => SetQuickBuyQty(_quickBuyQty + 1)));
            controls.Add(CreateGuardedButton("1", "gm-qty-btn", "GlobalMarketQbOne", () => SetQuickBuyQty(1)));
            controls.Add(CreateGuardedButton("10", "gm-qty-btn", "GlobalMarketQbTen", () => SetQuickBuyQty(10)));
            _quickBuyQtyMaxBtn = CreateGuardedButton("MAX", "gm-qty-btn", "GlobalMarketQbMax", () =>
            {
                if (_quickBuyListing != null)
                    SetQuickBuyQty(_quickBuyListing.RemainingQty);
            });
            controls.Add(_quickBuyQtyMaxBtn);

            // Receipt
            var receipt = new VisualElement { name = "GlobalMarketQuickBuyReceipt" };
            receipt.AddToClassList("gm-receipt-box");
            card.Add(receipt);

            receipt.Add(CreateReceiptRow("GlobalMarketQbUnit", false, out _quickBuyUnitTitleLabel, out _quickBuyUnitValueLabel));
            receipt.Add(CreateReceiptRow("GlobalMarketQbSubtotal", false, out _quickBuySubtotalTitleLabel, out _quickBuySubtotalValueLabel));

            _quickBuyFeeNoteLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketQbFeeNote");
            _quickBuyFeeNoteLabel.style.fontSize = 10f;
            _quickBuyFeeNoteLabel.style.color = ColorSubtle;
            _quickBuyFeeNoteLabel.style.marginBottom = 4f;
            receipt.Add(_quickBuyFeeNoteLabel);

            receipt.Add(CreateReceiptRow("GlobalMarketQbTotal", true, out _quickBuyTotalTitleLabel, out _quickBuyTotalValueLabel));

            var afterRow = CreateReceiptRow("GlobalMarketQbAfter", false, out _quickBuyAfterTitleLabel, out _quickBuyAfterValueLabel);
            afterRow.style.marginTop = 6f;
            afterRow.style.marginBottom = 0f;
            receipt.Add(afterRow);

            _quickBuyOverflowNoteLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketQbOverflow");
            _quickBuyOverflowNoteLabel.style.whiteSpace = WhiteSpace.Normal;
            _quickBuyOverflowNoteLabel.style.fontSize = 10f;
            _quickBuyOverflowNoteLabel.style.color = ColorSubtle;
            _quickBuyOverflowNoteLabel.style.marginBottom = 12f;
            card.Add(_quickBuyOverflowNoteLabel);

            var actionRow = new VisualElement { name = "GlobalMarketQbActions" };
            actionRow.style.flexDirection = FlexDirection.Row;
            actionRow.style.alignItems = Align.Center;
            actionRow.style.justifyContent = Justify.SpaceBetween;
            card.Add(actionRow);

            _quickBuyCancelBtn = CreateGuardedButton(string.Empty, "gm-btn-secondary", "GlobalMarketQbCancelBtn", CloseQuickBuyPopover);
            _quickBuyCancelBtn.style.marginRight = 10f;
            _quickBuyConfirmBtn = CreateGuardedButton(string.Empty, "gm-btn-primary", "GlobalMarketQbConfirmBtn", HandleConfirmQuickBuy);
            _quickBuyConfirmBtn.style.flexGrow = 1f;
            actionRow.Add(_quickBuyCancelBtn);
            actionRow.Add(_quickBuyConfirmBtn);
        }

        private void BuildToastBanner(VisualElement parent)
        {
            _toastRoot = new VisualElement { name = "GlobalMarketToast", pickingMode = PickingMode.Ignore };
            _toastRoot.AddToClassList("gm-toast");
            _toastRoot.style.display = DisplayStyle.None;

            _toastLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketToastLabel");
            _toastLabel.pickingMode = PickingMode.Ignore;
            _toastLabel.style.marginTop = 0f;
            _toastLabel.style.whiteSpace = WhiteSpace.Normal;
            _toastLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _toastLabel.style.fontSize = 12f;
            _toastLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _toastRoot.Add(_toastLabel);

            parent.Add(_toastRoot);
        }

        // --------------------------------------------------------------------
        // Tab Switching & Header State
        // --------------------------------------------------------------------

        private void SwitchTab(int tab)
        {
            int next = ClampTab(tab);
            if (_activeTab == next)
                return;

            CloseQuickBuyPopover();
            _activeTab = next;
            UpdateTabVisuals();
            RenderActiveTab();

            if (_activeTab == TabBuy)
                RequestBuyListingsRefresh();
            else if (_activeTab == TabMine)
                Service?.RefreshMyMarket();
        }

        private void RenderActiveTab()
        {
            if (_buyView != null) _buyView.style.display = _activeTab == TabBuy ? DisplayStyle.Flex : DisplayStyle.None;
            if (_sellView != null) _sellView.style.display = _activeTab == TabSell ? DisplayStyle.Flex : DisplayStyle.None;
            if (_mineView != null) _mineView.style.display = _activeTab == TabMine ? DisplayStyle.Flex : DisplayStyle.None;

            if (_activeTab == TabBuy)
            {
                RenderBuyListings();
            }
            else if (_activeTab == TabSell)
            {
                RefreshSellBag();
                RenderSellBagRows();
                SyncSellComposer();
            }
            else
            {
                RenderMyMarketTab();
            }
        }

        private void UpdateTabVisuals()
        {
            SetClassEnabled(_tabBuyBtn, "gm-tab-btn--active", _activeTab == TabBuy);
            SetClassEnabled(_tabSellBtn, "gm-tab-btn--active", _activeTab == TabSell);
            SetClassEnabled(_tabMineBtn, "gm-tab-btn--active", _activeTab == TabMine);
        }

        private void UpdateHeaderState()
        {
            int balance = GetCurrentSobBalance();
            bool online = Service != null && Service.IsOnlineMode;
            int pending = Service != null ? Math.Max(0, Service.PendingClaimCount) : 0;

            _lastBalance = balance;
            _lastOnlineMode = online;
            _lastPendingCount = pending;

            if (_balanceValueLabel != null)
            {
                _balanceValueLabel.text = GlobalMarketLocalization.Format(
                    "market.balance.fmt",
                    "{0:N0} SOB",
                    "{0:N0} SOB",
                    balance);
            }

            if (_statusPillLabel != null)
            {
                _statusPillLabel.text = online
                    ? GlobalMarketLocalization.T("market.status.online", "ONLINE", "ONLINE")
                    : GlobalMarketLocalization.T("market.status.local", "LOCAL", "LOCAL");
                SetClassEnabled(_statusPillLabel, "gm-status-pill--online", online);
                SetClassEnabled(_statusPillLabel, "gm-status-pill--local", !online);
            }

            if (_tabMineBadgeLabel != null)
            {
                _tabMineBadgeLabel.text = pending.ToString(CultureInfo.InvariantCulture);
                _tabMineBadgeLabel.style.display = pending > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            UpdateSellSlotsLabel();
        }

        private void UpdateSellSlotsLabel()
        {
            int activeCount = CountMyActiveListings();
            string text = GlobalMarketLocalization.Format(
                "market.sell.active_slots_fmt",
                "Vagas: {0}/{1}",
                "Slots: {0}/{1}",
                activeCount,
                GlobalMarketRules.MaxActiveListingsPerAccount);

            if (_sellSlotsLabel != null)
                _sellSlotsLabel.text = text;
            if (_mineSlotsLabel != null)
                _mineSlotsLabel.text = text;
        }

        // --------------------------------------------------------------------
        // Tab 1: Buy Listings & Quick-Buy Popover
        // --------------------------------------------------------------------

        private void SelectBuyCategory(MarketCategory cat)
        {
            if (_buyCategory == cat)
                return;

            _buyCategory = cat;
            UpdateBuyCategoryVisuals();
            RenderBuyListings();
            RequestBuyListingsRefresh();
        }

        private void CycleBuySort()
        {
            switch (_buySort)
            {
                case MarketSortMode.PriceAsc:
                    _buySort = MarketSortMode.PriceDesc;
                    break;
                case MarketSortMode.PriceDesc:
                    _buySort = MarketSortMode.Newest;
                    break;
                default:
                    _buySort = MarketSortMode.PriceAsc;
                    break;
            }

            UpdateBuySortButtonVisual();
            RenderBuyListings();
            RequestBuyListingsRefresh();
        }

        private void UpdateBuyCategoryVisuals()
        {
            foreach (var kv in _buyCatButtons)
                SetClassEnabled(kv.Value, "gm-cat-btn--active", kv.Key == _buyCategory);
        }

        private void UpdateBuySortButtonVisual()
        {
            if (_buySortBtn == null)
                return;
            _buySortBtn.text = GlobalMarketLocalization.GetSortLabel(_buySort, ResolveLanguage());
            SetClassEnabled(_buySortBtn, "gm-sort-btn--active", true);
        }

        private void RequestBuyListingsRefresh()
        {
            if (Service == null)
                return;

            var query = new MarketFilterQuery
            {
                Category = _buyCategory,
                Search = _buySearchText,
                Sort = _buySort,
                Limit = 100,
                Offset = 0
            };
            Service.RefreshListings(query);
        }

        private void TriggerFullRefresh(bool showToast)
        {
            if (Service == null)
                return;

            RequestBuyListingsRefresh();
            Service.RefreshMyMarket(ok =>
            {
                if (showToast && ok)
                    ShowToast(GlobalMarketLocalization.T("market.msg.refreshed", "Mercado atualizado.", "Market refreshed."), false);
            });
        }

        private void RenderBuyListings()
        {
            if (_buyListScroll == null)
                return;

            _buyListScroll.Clear();

            IReadOnlyList<MarketListing> source = Service != null ? Service.Listings : null;
            var query = new MarketFilterQuery
            {
                Category = _buyCategory,
                Search = _buySearchText,
                Sort = _buySort,
                Limit = 120,
                Offset = 0
            };
            List<MarketListing> filtered = GlobalMarketRules.FilterAndSort(source, query);

            if (_buyActiveCountLabel != null)
            {
                _buyActiveCountLabel.text = GlobalMarketLocalization.Format(
                    "market.browse.active_count_fmt",
                    "{0:N0} anuncios ativos",
                    "{0:N0} active listings",
                    filtered.Count);
            }

            if (filtered.Count == 0)
            {
                bool hasFilter = _buyCategory != MarketCategory.All || !string.IsNullOrWhiteSpace(_buySearchText);
                string emptyMsg = hasFilter
                    ? GlobalMarketLocalization.T("market.empty.listings_filtered", "Nenhum anuncio corresponde ao filtro.", "No listings match this filter.")
                    : GlobalMarketLocalization.T("market.empty.listings", "Nenhum anuncio ativo no momento.", "No active listings right now.");
                _buyListScroll.Add(CreateEmptyBox(emptyMsg));
                return;
            }

            GameLanguage lang = ResolveLanguage();
            for (int i = 0; i < filtered.Count; i++)
                _buyListScroll.Add(CreateBuyListingRow(filtered[i], lang));
        }

        private VisualElement CreateBuyListingRow(MarketListing listing, GameLanguage lang)
        {
            var row = new VisualElement { name = "GmListing_" + listing.Id };
            row.AddToClassList("gm-listing-row");

            ItemQuality quality = listing.QualityEnum;
            string qMod = GetQualityModifier(quality);

            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("gm-listing-icon-wrap");
            iconWrap.AddToClassList("gm-listing-icon-wrap--" + qMod);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("gm-listing-icon");
            SetBackgroundIcon(icon, ResolveItemIconPath(listing.ItemId));
            iconWrap.Add(icon);
            row.Add(iconWrap);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("gm-listing-info");
            row.Add(info);

            Label nameLbl = CreateGuardedLabel(ResolveListingItemName(listing), "gm-listing-name", row.name + "_Name");
            nameLbl.AddToClassList("gm-listing-name--" + qMod);
            nameLbl.pickingMode = PickingMode.Ignore;
            info.Add(nameLbl);

            var meta = new VisualElement { pickingMode = PickingMode.Ignore };
            meta.AddToClassList("gm-listing-meta");
            info.Add(meta);

            Label qChip = CreateGuardedLabel(
                GlobalMarketLocalization.GetQualityLabel(quality, lang),
                "gm-quality-chip",
                row.name + "_Quality");
            qChip.AddToClassList("gm-quality-chip--" + qMod);
            qChip.pickingMode = PickingMode.Ignore;
            meta.Add(qChip);

            string sellerDisplay = ResolveSellerDisplayName(listing, lang);
            string sellerFmt = GlobalMarketLocalization.FormatLang(
                lang,
                "market.browse.seller_fmt",
                "Vendedor: {0}",
                "Seller: {0}",
                sellerDisplay);
            Label sellerLbl = CreateGuardedLabel(sellerFmt, "gm-subtitle", row.name + "_Seller");
            sellerLbl.style.marginTop = 0f;
            sellerLbl.pickingMode = PickingMode.Ignore;
            meta.Add(sellerLbl);

            string stockText = GlobalMarketLocalization.FormatLang(
                lang,
                "market.browse.stock_fmt",
                "x{0:N0}",
                "x{0:N0}",
                listing.RemainingQty);
            Label qtyLbl = CreateGuardedLabel(stockText, "gm-listing-qty", row.name + "_Qty");
            qtyLbl.pickingMode = PickingMode.Ignore;
            row.Add(qtyLbl);

            var priceCol = new VisualElement { pickingMode = PickingMode.Ignore };
            priceCol.AddToClassList("gm-listing-price-col");
            row.Add(priceCol);

            string unitText = GlobalMarketLocalization.FormatLang(
                lang,
                "market.browse.unit_fmt",
                "{0:N0} SOB/u",
                "{0:N0} SOB/u",
                listing.UnitPriceSob);
            Label unitLbl = CreateGuardedLabel(unitText, "gm-listing-unit", row.name + "_Unit");
            unitLbl.pickingMode = PickingMode.Ignore;
            priceCol.Add(unitLbl);

            string totalText = GlobalMarketLocalization.FormatLang(
                lang,
                "market.browse.total_fmt",
                "{0:N0} SOB",
                "{0:N0} SOB",
                listing.TotalPriceSob);
            Label totalLbl = CreateGuardedLabel(totalText, "gm-listing-total", row.name + "_Total");
            totalLbl.pickingMode = PickingMode.Ignore;
            priceCol.Add(totalLbl);

            bool own = IsOwnListing(listing);
            string btnText = own
                ? GlobalMarketLocalization.Get(lang, "market.browse.own_tag", "Seu", "Yours").ToUpperInvariant()
                : GlobalMarketLocalization.Get(lang, "market.browse.btn_buy", "Comprar", "Buy").ToUpperInvariant();

            MarketListing captured = listing;
            Button buyBtn = CreateGuardedButton(btnText, "gm-buy-btn", row.name + "_BuyBtn", () =>
            {
                if (!own)
                    OpenQuickBuyPopover(captured);
            });
            buyBtn.SetEnabled(!own && listing.IsActive);
            row.Add(buyBtn);

            return row;
        }

        private void OpenQuickBuyPopover(MarketListing listing)
        {
            if (listing == null || !listing.IsActive)
                return;

            _quickBuyListing = listing;
            _quickBuyQty = 1;

            ItemQuality quality = listing.QualityEnum;
            string qMod = GetQualityModifier(quality);

            _quickBuyIconWrap.RemoveFromClassList("gm-listing-icon-wrap--normal");
            _quickBuyIconWrap.RemoveFromClassList("gm-listing-icon-wrap--silver");
            _quickBuyIconWrap.RemoveFromClassList("gm-listing-icon-wrap--gold");
            _quickBuyIconWrap.RemoveFromClassList("gm-listing-icon-wrap--cosmic");
            _quickBuyIconWrap.AddToClassList("gm-listing-icon-wrap--" + qMod);
            SetBackgroundIcon(_quickBuyIcon, ResolveItemIconPath(listing.ItemId));

            _quickBuyItemNameLabel.text = ResolveListingItemName(listing);
            _quickBuyItemNameLabel.RemoveFromClassList("gm-listing-name--normal");
            _quickBuyItemNameLabel.RemoveFromClassList("gm-listing-name--silver");
            _quickBuyItemNameLabel.RemoveFromClassList("gm-listing-name--gold");
            _quickBuyItemNameLabel.RemoveFromClassList("gm-listing-name--cosmic");
            _quickBuyItemNameLabel.AddToClassList("gm-listing-name--" + qMod);

            GameLanguage lang = ResolveLanguage();
            _quickBuyQualityChip.text = GlobalMarketLocalization.GetQualityLabel(quality, lang);
            _quickBuyQualityChip.RemoveFromClassList("gm-quality-chip--normal");
            _quickBuyQualityChip.RemoveFromClassList("gm-quality-chip--silver");
            _quickBuyQualityChip.RemoveFromClassList("gm-quality-chip--gold");
            _quickBuyQualityChip.RemoveFromClassList("gm-quality-chip--cosmic");
            _quickBuyQualityChip.AddToClassList("gm-quality-chip--" + qMod);

            _quickBuySellerLabel.text = GlobalMarketLocalization.FormatLang(
                lang,
                "market.browse.seller_fmt",
                "Vendedor: {0}",
                "Seller: {0}",
                ResolveSellerDisplayName(listing, lang));

            ClampAndRefreshQuickBuyQty();
            _quickBuyBackdrop.style.display = DisplayStyle.Flex;
        }

        private void CloseQuickBuyPopover()
        {
            _quickBuyListing = null;
            _isSubmittingBuy = false;
            if (_quickBuyBackdrop != null)
                _quickBuyBackdrop.style.display = DisplayStyle.None;
            ReleaseInputFocus("GlobalMarketQbInput");
        }

        private void SetQuickBuyQty(int qty)
        {
            if (_quickBuyListing == null)
                return;

            int max = Math.Max(1, _quickBuyListing.RemainingQty);
            _quickBuyQty = Mathf.Clamp(qty, 1, max);
            ClampAndRefreshQuickBuyQty();
        }

        private void ClampAndRefreshQuickBuyQty()
        {
            if (_quickBuyListing == null)
                return;

            int max = Math.Max(1, _quickBuyListing.RemainingQty);
            _quickBuyQty = Mathf.Clamp(_quickBuyQty, 1, max);

            if (_quickBuyStockLabel != null)
            {
                _quickBuyStockLabel.text = GlobalMarketLocalization.Format(
                    "market.browse.stock_fmt",
                    "x{0:N0}",
                    "x{0:N0}",
                    _quickBuyListing.RemainingQty);
            }

            if (_quickBuyQtyField != null)
            {
                _suppressQuickBuyFieldEvent = true;
                _quickBuyQtyField.SetValueWithoutNotify(_quickBuyQty);
                _suppressQuickBuyFieldEvent = false;
            }

            UpdateQuickBuyReceipt();
        }

        private void UpdateQuickBuyReceipt()
        {
            if (_quickBuyListing == null)
                return;

            long total = GlobalMarketRules.ComputeTotalSob(_quickBuyListing.UnitPriceSob, _quickBuyQty);
            int balance = GetCurrentSobBalance();
            long after = balance - total;
            bool affordable = after >= 0L;

            if (_quickBuyUnitValueLabel != null)
                _quickBuyUnitValueLabel.text = FormatSob(_quickBuyListing.UnitPriceSob);
            if (_quickBuySubtotalValueLabel != null)
                _quickBuySubtotalValueLabel.text = FormatSob(total);
            if (_quickBuyTotalValueLabel != null)
                _quickBuyTotalValueLabel.text = FormatSob(total);
            if (_quickBuyAfterValueLabel != null)
            {
                _quickBuyAfterValueLabel.text = FormatSob(after);
                _quickBuyAfterValueLabel.style.color = affordable ? ColorOk : ColorErr;
            }

            bool busy = _isSubmittingBuy || (Service != null && Service.IsBusy);
            if (_quickBuyConfirmBtn != null)
                _quickBuyConfirmBtn.SetEnabled(affordable && !busy && _quickBuyQty >= 1 && _quickBuyQty <= _quickBuyListing.RemainingQty);
        }

        private void HandleConfirmQuickBuy()
        {
            if (_quickBuyListing == null || Service == null || _isSubmittingBuy)
                return;

            MarketListing target = _quickBuyListing;
            int qty = _quickBuyQty;
            _isSubmittingBuy = true;
            UpdateQuickBuyReceipt();

            Service.BuyListing(target, qty, (ok, message) =>
            {
                _isSubmittingBuy = false;
                if (ok)
                {
                    CloseQuickBuyPopover();
                    RefreshSellBag();
                    UpdateHeaderState();
                    RenderBuyListings();
                }
                else
                {
                    UpdateQuickBuyReceipt();
                }
            });
        }

        // --------------------------------------------------------------------
        // Tab 2: Sell Composer
        // --------------------------------------------------------------------

        private void SelectSellCategory(MarketCategory cat)
        {
            if (_sellCategory == cat)
                return;

            _sellCategory = cat;
            UpdateSellCategoryChipVisuals();
            FilterSellableItems();
            RenderSellBagRows();
        }

        private void UpdateSellCategoryChipVisuals()
        {
            foreach (var kv in _sellCatChips)
                SetClassEnabled(kv.Value, "gm-sell-chip--active", kv.Key == _sellCategory);
        }

        private void RefreshSellBag()
        {
            _sellableAll.Clear();
            if (_session != null && _session.Inventory != null)
            {
                var aggregated = new Dictionary<ItemQualityKey, SellableItemEntry>();
                List<ItemStack> stacks = _session.Inventory.Stacks;
                if (stacks != null)
                {
                    for (int i = 0; i < stacks.Count; i++)
                    {
                        ItemStack stack = stacks[i];
                        if (stack == null || stack.Quantity <= 0 || string.IsNullOrWhiteSpace(stack.ItemId))
                            continue;

                        ItemDefinition def = ItemCatalog.Get(stack.ItemId);
                        if (def == null || !GlobalMarketRules.CanListOnMarket(def, out _))
                            continue;

                        var key = new ItemQualityKey(def.Id, stack.Quality);
                        if (aggregated.TryGetValue(key, out SellableItemEntry existing))
                        {
                            existing.OwnedQty = AddClampedInt(existing.OwnedQty, stack.Quantity);
                        }
                        else
                        {
                            aggregated[key] = new SellableItemEntry
                            {
                                ItemId = def.Id,
                                Definition = def,
                                Quality = stack.Quality,
                                Category = GlobalMarketRules.ClassifyItem(def),
                                OwnedQty = stack.Quantity
                            };
                        }
                    }
                }

                // Dual-storage resources read authoritative quantity from ResourceMineSystem.
                if (_session.ResourceMine != null)
                {
                    for (int i = 0; i < DualResources.Length; i++)
                    {
                        DualResourceBinding binding = DualResources[i];
                        ItemDefinition def = ItemCatalog.Get(binding.ItemId);
                        if (def == null || !GlobalMarketRules.CanListOnMarket(def, out _))
                            continue;

                        int amount = Math.Max(0, _session.ResourceMine.GetResourceAmount(binding.ResourceType));
                        var key = new ItemQualityKey(def.Id, ItemQuality.Normal);
                        if (amount > 0)
                        {
                            aggregated[key] = new SellableItemEntry
                            {
                                ItemId = def.Id,
                                Definition = def,
                                Quality = ItemQuality.Normal,
                                Category = GlobalMarketRules.ClassifyItem(def),
                                OwnedQty = amount
                            };
                        }
                        else
                        {
                            aggregated.Remove(key);
                        }
                    }
                }

                foreach (var kv in aggregated)
                {
                    if (kv.Value.OwnedQty > 0)
                        _sellableAll.Add(kv.Value);
                }

                _sellableAll.Sort((a, b) =>
                {
                    int cmp = string.Compare(a.Definition.Name, b.Definition.Name, StringComparison.OrdinalIgnoreCase);
                    if (cmp != 0)
                        return cmp;
                    return ((int)b.Quality).CompareTo((int)a.Quality);
                });
            }

            // Re-bind currently selected item against updated quantities.
            if (_selectedSellEntry != null)
            {
                SellableItemEntry match = null;
                for (int i = 0; i < _sellableAll.Count; i++)
                {
                    SellableItemEntry candidate = _sellableAll[i];
                    if (candidate.Quality == _selectedSellEntry.Quality
                        && string.Equals(candidate.ItemId, _selectedSellEntry.ItemId, StringComparison.OrdinalIgnoreCase))
                    {
                        match = candidate;
                        break;
                    }
                }
                _selectedSellEntry = match;
            }

            FilterSellableItems();
        }

        private void FilterSellableItems()
        {
            _sellableFiltered.Clear();
            string term = string.IsNullOrWhiteSpace(_sellSearchText) ? string.Empty : _sellSearchText.Trim();

            for (int i = 0; i < _sellableAll.Count; i++)
            {
                SellableItemEntry entry = _sellableAll[i];
                if (_sellCategory != MarketCategory.All && entry.Category != _sellCategory)
                    continue;

                if (term.Length > 0)
                {
                    bool nameMatch = !string.IsNullOrEmpty(entry.Definition.Name)
                                     && entry.Definition.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool idMatch = entry.ItemId.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!nameMatch && !idMatch)
                        continue;
                }

                _sellableFiltered.Add(entry);
            }
        }

        private void RenderSellBagRows()
        {
            if (_sellBagScroll == null)
                return;

            _sellBagScroll.Clear();

            if (_sellableFiltered.Count == 0)
            {
                _sellBagScroll.Add(CreateEmptyBox(GlobalMarketLocalization.T(
                    "market.empty.bag_sellable",
                    "Nenhum item negociavel na sua mochila.",
                    "No tradable items in your inventory.")));
                return;
            }

            GameLanguage lang = ResolveLanguage();
            for (int i = 0; i < _sellableFiltered.Count; i++)
            {
                SellableItemEntry entry = _sellableFiltered[i];
                bool selected = _selectedSellEntry != null
                                && _selectedSellEntry.Quality == entry.Quality
                                && string.Equals(_selectedSellEntry.ItemId, entry.ItemId, StringComparison.OrdinalIgnoreCase);

                string qMod = GetQualityModifier(entry.Quality);
                var row = new Button(() => SelectSellItem(entry))
                {
                    name = "GmBagItem_" + entry.ItemId + "_" + (int)entry.Quality,
                    text = string.Empty
                };
                row.AddToClassList("gm-bag-item-row");
                row.AddToClassList(StyledGuardClass);
                if (selected)
                    row.AddToClassList("gm-bag-item-row--selected");

                var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                iconWrap.AddToClassList("gm-listing-icon-wrap");
                iconWrap.AddToClassList("gm-listing-icon-wrap--" + qMod);
                iconWrap.style.width = 38f;
                iconWrap.style.height = 38f;
                iconWrap.style.minWidth = 38f;
                iconWrap.style.minHeight = 38f;
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("gm-listing-icon");
                SetBackgroundIcon(icon, entry.Definition.GetThumbnailResourcePath());
                iconWrap.Add(icon);
                row.Add(iconWrap);

                var info = new VisualElement { pickingMode = PickingMode.Ignore };
                info.AddToClassList("gm-listing-info");
                info.style.marginRight = 8f;
                row.Add(info);

                Label nameLbl = CreateGuardedLabel(entry.Definition.Name, "gm-listing-name", row.name + "_Name");
                nameLbl.AddToClassList("gm-listing-name--" + qMod);
                nameLbl.pickingMode = PickingMode.Ignore;
                info.Add(nameLbl);

                var meta = new VisualElement { pickingMode = PickingMode.Ignore };
                meta.AddToClassList("gm-listing-meta");
                info.Add(meta);

                Label qChip = CreateGuardedLabel(
                    GlobalMarketLocalization.GetQualityLabel(entry.Quality, lang),
                    "gm-quality-chip",
                    row.name + "_Q");
                qChip.AddToClassList("gm-quality-chip--" + qMod);
                qChip.pickingMode = PickingMode.Ignore;
                meta.Add(qChip);

                Label catLbl = CreateGuardedLabel(
                    GlobalMarketLocalization.GetCategoryLabel(entry.Category, lang),
                    "gm-subtitle",
                    row.name + "_Cat");
                catLbl.style.marginTop = 0f;
                catLbl.pickingMode = PickingMode.Ignore;
                meta.Add(catLbl);

                Label qtyLbl = CreateGuardedLabel("x" + entry.OwnedQty.ToString("N0", CultureInfo.InvariantCulture), "gm-listing-qty", row.name + "_Qty");
                qtyLbl.style.marginRight = 0f;
                qtyLbl.pickingMode = PickingMode.Ignore;
                row.Add(qtyLbl);

                _sellBagScroll.Add(row);
            }
        }

        private void SelectSellItem(SellableItemEntry entry)
        {
            if (entry == null)
                return;

            _selectedSellEntry = entry;
            _selectedSellStats = null;
            _sellPriceManuallyEdited = false;
            _sellQty = 1;
            _sellUnitPrice = GlobalMarketRules.ComputeSuggestedUnitPrice(entry.Definition, entry.Quality, null);

            RenderSellBagRows();
            SyncSellComposer();

            int reqId = ++_sellStatsRequestId;
            string itemId = entry.ItemId;
            ItemQuality quality = entry.Quality;

            Service?.GetItemPriceStats(itemId, stats =>
            {
                if (reqId != _sellStatsRequestId || _selectedSellEntry == null)
                    return;
                if (!string.Equals(_selectedSellEntry.ItemId, itemId, StringComparison.OrdinalIgnoreCase)
                    || _selectedSellEntry.Quality != quality)
                    return;

                _selectedSellStats = stats;
                if (!_sellPriceManuallyEdited)
                {
                    _sellUnitPrice = GlobalMarketRules.ComputeSuggestedUnitPrice(
                        _selectedSellEntry.Definition,
                        _selectedSellEntry.Quality,
                        stats);
                }
                SyncSellComposer();
            });
        }

        private void SyncSellComposer()
        {
            bool hasItem = _selectedSellEntry != null;
            if (_sellEmptyBox != null)
                _sellEmptyBox.style.display = hasItem ? DisplayStyle.None : DisplayStyle.Flex;
            if (_sellFormBody != null)
                _sellFormBody.style.display = hasItem ? DisplayStyle.Flex : DisplayStyle.None;

            if (!hasItem)
                return;

            SellableItemEntry entry = _selectedSellEntry;
            GameLanguage lang = ResolveLanguage();
            string qMod = GetQualityModifier(entry.Quality);

            _sellPreviewIconWrap.RemoveFromClassList("gm-listing-icon-wrap--normal");
            _sellPreviewIconWrap.RemoveFromClassList("gm-listing-icon-wrap--silver");
            _sellPreviewIconWrap.RemoveFromClassList("gm-listing-icon-wrap--gold");
            _sellPreviewIconWrap.RemoveFromClassList("gm-listing-icon-wrap--cosmic");
            _sellPreviewIconWrap.AddToClassList("gm-listing-icon-wrap--" + qMod);
            SetBackgroundIcon(_sellPreviewIcon, entry.Definition.GetThumbnailResourcePath());

            _sellPreviewNameLabel.text = entry.Definition.Name;
            _sellPreviewNameLabel.RemoveFromClassList("gm-listing-name--normal");
            _sellPreviewNameLabel.RemoveFromClassList("gm-listing-name--silver");
            _sellPreviewNameLabel.RemoveFromClassList("gm-listing-name--gold");
            _sellPreviewNameLabel.RemoveFromClassList("gm-listing-name--cosmic");
            _sellPreviewNameLabel.AddToClassList("gm-listing-name--" + qMod);

            _sellPreviewQualityChip.text = GlobalMarketLocalization.GetQualityLabel(entry.Quality, lang);
            _sellPreviewQualityChip.RemoveFromClassList("gm-quality-chip--normal");
            _sellPreviewQualityChip.RemoveFromClassList("gm-quality-chip--silver");
            _sellPreviewQualityChip.RemoveFromClassList("gm-quality-chip--gold");
            _sellPreviewQualityChip.RemoveFromClassList("gm-quality-chip--cosmic");
            _sellPreviewQualityChip.AddToClassList("gm-quality-chip--" + qMod);

            _sellPreviewOwnedLabel.text = GlobalMarketLocalization.FormatLang(
                lang,
                "market.sell.available_fmt",
                "Disponivel: {0:N0}",
                "Owned: {0:N0}",
                entry.OwnedQty);

            bool isDual = GlobalMarketRules.IsDualStorageResourceId(entry.ItemId);
            _sellDualNoteLabel.style.display = isDual ? DisplayStyle.Flex : DisplayStyle.None;

            if (_selectedSellStats != null && _selectedSellStats.AvgPrice > 0)
                _sellAvgValueLabel.text = FormatSob(_selectedSellStats.AvgPrice);
            else
                _sellAvgValueLabel.text = "-";

            if (_selectedSellStats != null && _selectedSellStats.ActiveLowest > 0)
                _sellMinValueLabel.text = FormatSob(_selectedSellStats.ActiveLowest);
            else
                _sellMinValueLabel.text = "-";

            if (_selectedSellStats != null && _selectedSellStats.RecentSalesCount > 0)
            {
                _sellSalesCountLabel.text = GlobalMarketLocalization.FormatLang(
                    lang,
                    "market.sell.recent_sales_fmt",
                    "{0:N0} vendas",
                    "{0:N0} sales",
                    _selectedSellStats.RecentSalesCount);
            }
            else
            {
                _sellSalesCountLabel.text = GlobalMarketLocalization.Get(
                    lang,
                    "market.sell.no_stats",
                    "Sem historico de vendas ainda",
                    "No market history yet");
            }

            _sellQty = ClampSellQuantity(_sellQty);
            _sellUnitPrice = ClampUnitPrice(_sellUnitPrice);

            _suppressSellFieldEvents = true;
            _sellQtyField.SetValueWithoutNotify(_sellQty);
            _sellPriceField.SetValueWithoutNotify(_sellUnitPrice);
            _suppressSellFieldEvents = false;

            UpdateSellReceipt();
        }

        private void ApplySuggestedSellPrice()
        {
            if (_selectedSellEntry == null)
                return;

            _sellPriceManuallyEdited = true;
            _sellUnitPrice = GlobalMarketRules.ComputeSuggestedUnitPrice(
                _selectedSellEntry.Definition,
                _selectedSellEntry.Quality,
                _selectedSellStats);

            _suppressSellFieldEvents = true;
            _sellPriceField.SetValueWithoutNotify(_sellUnitPrice);
            _suppressSellFieldEvents = false;
            UpdateSellReceipt();
        }

        private void SetSellQuantity(int qty)
        {
            if (_selectedSellEntry == null)
                return;

            _sellQty = ClampSellQuantity(qty);
            _suppressSellFieldEvents = true;
            _sellQtyField.SetValueWithoutNotify(_sellQty);
            _suppressSellFieldEvents = false;
            UpdateSellReceipt();
        }

        private void AdjustSellPricePercent(double multiplier)
        {
            if (_selectedSellEntry == null)
                return;

            _sellPriceManuallyEdited = true;
            long next = (long)Math.Round(_sellUnitPrice * multiplier);
            if (multiplier < 1d && next >= _sellUnitPrice)
                next = _sellUnitPrice - 1L;
            if (multiplier > 1d && next <= _sellUnitPrice)
                next = _sellUnitPrice + 1L;

            _sellUnitPrice = ClampUnitPrice(next);
            _suppressSellFieldEvents = true;
            _sellPriceField.SetValueWithoutNotify(_sellUnitPrice);
            _suppressSellFieldEvents = false;
            UpdateSellReceipt();
        }

        private void AdjustSellPriceDelta(int delta)
        {
            if (_selectedSellEntry == null)
                return;

            _sellPriceManuallyEdited = true;
            _sellUnitPrice = ClampUnitPrice((long)_sellUnitPrice + delta);
            _suppressSellFieldEvents = true;
            _sellPriceField.SetValueWithoutNotify(_sellUnitPrice);
            _suppressSellFieldEvents = false;
            UpdateSellReceipt();
        }

        private void UpdateSellReceipt()
        {
            long gross = GlobalMarketRules.ComputeTotalSob(_sellUnitPrice, _sellQty);
            int fee = GlobalMarketRules.ComputeFeeSob(gross);
            int net = GlobalMarketRules.ComputeNetProceedsSob(gross);

            if (_sellReceiptGrossValueLabel != null)
                _sellReceiptGrossValueLabel.text = FormatSob(gross);
            if (_sellReceiptTaxValueLabel != null)
                _sellReceiptTaxValueLabel.text = fee > 0 ? "-" + FormatSob(fee) : FormatSob(0);
            if (_sellReceiptNetValueLabel != null)
            {
                _sellReceiptNetValueLabel.text = FormatSob(net);
                _sellReceiptNetValueLabel.style.color = ColorGold;
            }

            bool hasSlots = CountMyActiveListings() < GlobalMarketRules.MaxActiveListingsPerAccount;
            bool busy = _isSubmittingSell || (Service != null && Service.IsBusy);
            bool validQty = _selectedSellEntry != null && _sellQty >= 1 && _sellQty <= GetMaxListableQty(_selectedSellEntry);
            bool validPrice = _sellUnitPrice >= 1 && _sellUnitPrice <= GlobalMarketRules.MaxUnitPriceSob;

            if (_sellSubmitBtn != null)
                _sellSubmitBtn.SetEnabled(!busy && hasSlots && validQty && validPrice);
        }

        private void HandleSubmitListing()
        {
            if (_selectedSellEntry == null || Service == null || _isSubmittingSell)
                return;

            string itemId = _selectedSellEntry.ItemId;
            ItemQuality quality = _selectedSellEntry.Quality;
            int qty = _sellQty;
            int unitPrice = _sellUnitPrice;

            _isSubmittingSell = true;
            UpdateSellReceipt();

            Service.ListItem(itemId, qty, quality, unitPrice, (ok, message) =>
            {
                _isSubmittingSell = false;
                RefreshSellBag();
                RenderSellBagRows();
                UpdateHeaderState();
                SyncSellComposer();
            });
        }

        // --------------------------------------------------------------------
        // Tab 3: My Listings, Mailbox & Recent Sales
        // --------------------------------------------------------------------

        private void RenderMyMarketTab()
        {
            UpdateSellSlotsLabel();
            RenderMyListingsSection();
            RenderMailboxSection();
            RenderRecentSalesSection();
        }

        private void RenderMyListingsSection()
        {
            if (_mineListingsScroll == null)
                return;

            _mineListingsScroll.Clear();
            IReadOnlyList<MarketListing> myListings = Service != null ? Service.MyListings : null;
            GameLanguage lang = ResolveLanguage();

            int shown = 0;
            if (myListings != null)
            {
                for (int i = 0; i < myListings.Count; i++)
                {
                    MarketListing listing = myListings[i];
                    if (listing == null || !listing.IsActive)
                        continue;

                    _mineListingsScroll.Add(CreateMyListingRow(listing, lang));
                    shown++;
                }
            }

            if (shown == 0)
            {
                _mineListingsScroll.Add(CreateEmptyBox(GlobalMarketLocalization.Get(
                    lang,
                    "market.empty.my_listings",
                    "Voce nao possui anuncios ativos.",
                    "You have no active listings.")));
            }
        }

        private VisualElement CreateMyListingRow(MarketListing listing, GameLanguage lang)
        {
            var row = new VisualElement { name = "GmMyListing_" + listing.Id };
            row.AddToClassList("gm-mine-row");

            ItemQuality quality = listing.QualityEnum;
            string qMod = GetQualityModifier(quality);

            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("gm-listing-icon-wrap");
            iconWrap.AddToClassList("gm-listing-icon-wrap--" + qMod);
            iconWrap.style.width = 40f;
            iconWrap.style.height = 40f;
            iconWrap.style.minWidth = 40f;
            iconWrap.style.minHeight = 40f;
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("gm-listing-icon");
            SetBackgroundIcon(icon, ResolveItemIconPath(listing.ItemId));
            iconWrap.Add(icon);
            row.Add(iconWrap);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("gm-listing-info");
            info.style.marginRight = 8f;
            row.Add(info);

            Label nameLbl = CreateGuardedLabel(ResolveListingItemName(listing), "gm-listing-name", row.name + "_Name");
            nameLbl.AddToClassList("gm-listing-name--" + qMod);
            nameLbl.pickingMode = PickingMode.Ignore;
            info.Add(nameLbl);

            var meta = new VisualElement { pickingMode = PickingMode.Ignore };
            meta.AddToClassList("gm-listing-meta");
            info.Add(meta);

            Label qChip = CreateGuardedLabel(GlobalMarketLocalization.GetQualityLabel(quality, lang), "gm-quality-chip", row.name + "_Q");
            qChip.AddToClassList("gm-quality-chip--" + qMod);
            qChip.pickingMode = PickingMode.Ignore;
            meta.Add(qChip);

            string rem = GlobalMarketLocalization.FormatLang(
                lang,
                "market.mine.remaining_fmt",
                "{0:N0} / {1:N0} rest.",
                "{0:N0} / {1:N0} left",
                listing.RemainingQty,
                listing.Quantity);
            Label remLbl = CreateGuardedLabel(rem + "  |  " + FormatSob(listing.UnitPriceSob) + "/u", "gm-subtitle", row.name + "_Rem");
            remLbl.style.marginTop = 0f;
            remLbl.pickingMode = PickingMode.Ignore;
            meta.Add(remLbl);

            string listingId = listing.Id;
            Button cancelBtn = CreateGuardedButton(
                GlobalMarketLocalization.Get(lang, "market.mine.cancel", "Cancelar", "Cancel").ToUpperInvariant(),
                "gm-btn-danger",
                row.name + "_CancelBtn",
                () =>
                {
                    if (Service == null)
                        return;
                    Service.CancelListing(listingId, (ok, msg) =>
                    {
                        if (ok)
                        {
                            UpdateHeaderState();
                            RenderMyMarketTab();
                        }
                    });
                });
            cancelBtn.SetEnabled(Service == null || !Service.IsBusy);
            row.Add(cancelBtn);

            return row;
        }

        private void RenderMailboxSection()
        {
            if (_mineMailboxScroll == null)
                return;

            _mineMailboxScroll.Clear();
            IReadOnlyList<MarketMailboxItem> mailbox = Service != null ? Service.Mailbox : null;
            GameLanguage lang = ResolveLanguage();

            int unclaimedCount = 0;
            if (mailbox != null)
            {
                for (int i = 0; i < mailbox.Count; i++)
                {
                    MarketMailboxItem item = mailbox[i];
                    if (item == null || item.IsClaimed)
                        continue;

                    unclaimedCount++;
                    _mineMailboxScroll.Add(CreateMailboxRow(item, lang));
                }
            }

            if (_minePendingLabel != null)
            {
                _minePendingLabel.text = GlobalMarketLocalization.FormatLang(
                    lang,
                    "market.mine.pending_fmt",
                    "{0:N0} pendentes",
                    "{0:N0} pending",
                    unclaimedCount);
                SetClassEnabled(_minePendingLabel, "gm-status-pill--online", unclaimedCount > 0);
            }

            if (_mineClaimAllBtn != null)
            {
                _mineClaimAllBtn.style.display = unclaimedCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                _mineClaimAllBtn.SetEnabled(unclaimedCount > 0 && (Service == null || !Service.IsBusy));
            }

            if (unclaimedCount == 0)
            {
                _mineMailboxScroll.Add(CreateEmptyBox(GlobalMarketLocalization.Get(
                    lang,
                    "market.empty.mailbox",
                    "Seu correio do mercado esta vazio.",
                    "Your market mailbox is empty.")));
            }
        }

        private VisualElement CreateMailboxRow(MarketMailboxItem item, GameLanguage lang)
        {
            var row = new VisualElement { name = "GmMail_" + item.Id };
            row.AddToClassList("gm-mail-row");

            MarketMailboxKind kind = item.KindEnum;
            bool isProceeds = kind == MarketMailboxKind.Proceeds;

            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("gm-listing-icon-wrap");
            iconWrap.style.width = 36f;
            iconWrap.style.height = 36f;
            iconWrap.style.minWidth = 36f;
            iconWrap.style.minHeight = 36f;
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("gm-listing-icon");
            SetBackgroundIcon(icon, isProceeds ? IconCoin : ResolveItemIconPath(item.ItemId));
            iconWrap.Add(icon);
            row.Add(iconWrap);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("gm-listing-info");
            info.style.marginRight = 8f;
            row.Add(info);

            string valueText = isProceeds
                ? GlobalMarketLocalization.FormatLang(lang, "market.mail.proceeds_fmt", "+{0:N0} SOB", "+{0:N0} SOB", item.SobAmount)
                : GlobalMarketLocalization.FormatLang(lang, "market.mail.item_fmt", "{0} x{1:N0}", "{0} x{1:N0}", ResolveMailItemName(item), Math.Max(1, item.Quantity));

            Label valueLbl = CreateGuardedLabel(valueText, "gm-listing-name", row.name + "_Val");
            valueLbl.style.color = isProceeds ? ColorOk : ColorGold;
            valueLbl.pickingMode = PickingMode.Ignore;
            info.Add(valueLbl);

            Label kindLbl = CreateGuardedLabel(GlobalMarketLocalization.GetMailboxKindLabel(kind, lang), "gm-subtitle", row.name + "_Kind");
            kindLbl.style.marginTop = 1f;
            kindLbl.pickingMode = PickingMode.Ignore;
            info.Add(kindLbl);

            string mailId = item.Id;
            Button claimBtn = CreateGuardedButton(
                GlobalMarketLocalization.Get(lang, "market.mine.claim", "Resgatar", "Claim").ToUpperInvariant(),
                "gm-claim-all-btn",
                row.name + "_ClaimBtn",
                () =>
                {
                    if (Service == null)
                        return;
                    Service.ClaimMailboxItem(mailId, (ok, msg) =>
                    {
                        if (ok)
                        {
                            UpdateHeaderState();
                            RefreshSellBag();
                            RenderMyMarketTab();
                        }
                    });
                });
            claimBtn.SetEnabled(Service == null || !Service.IsBusy);
            row.Add(claimBtn);

            return row;
        }

        private void HandleClaimAllMailbox()
        {
            if (Service == null)
                return;

            Service.ClaimAllMailbox((ok, msg) =>
            {
                if (ok)
                {
                    UpdateHeaderState();
                    RefreshSellBag();
                    RenderMyMarketTab();
                }
            });
        }

        private void RenderRecentSalesSection()
        {
            if (_mineSalesScroll == null)
                return;

            _mineSalesScroll.Clear();
            IReadOnlyList<MarketSaleRecord> sales = Service != null ? Service.RecentSales : null;
            GameLanguage lang = ResolveLanguage();

            if (sales == null || sales.Count == 0)
            {
                _mineSalesScroll.Add(CreateEmptyBox(GlobalMarketLocalization.Get(
                    lang,
                    "market.empty.sales",
                    "Nenhuma venda recente registrada.",
                    "No recent sales recorded yet.")));
                return;
            }

            string myAccountId = ResolveCurrentAccountId();
            for (int i = 0; i < sales.Count; i++)
            {
                MarketSaleRecord sale = sales[i];
                if (sale == null)
                    continue;

                bool isSeller = !string.IsNullOrEmpty(myAccountId)
                                && string.Equals(sale.SellerAccountId, myAccountId, StringComparison.OrdinalIgnoreCase);

                var row = new VisualElement { name = "GmSale_" + sale.Id };
                row.AddToClassList("gm-sales-row");

                var left = new VisualElement { pickingMode = PickingMode.Ignore };
                left.style.flexDirection = FlexDirection.Row;
                left.style.alignItems = Align.Center;
                left.style.flexShrink = 1f;
                left.style.minWidth = 0f;
                left.style.marginRight = 8f;
                row.Add(left);

                string tag = isSeller
                    ? GlobalMarketLocalization.Get(lang, "market.mine.sold_label", "Vendeu", "Sold")
                    : GlobalMarketLocalization.Get(lang, "market.mine.bought_label", "Comprou", "Bought");

                Label tagLbl = CreateGuardedLabel(tag.ToUpperInvariant(), "gm-quality-chip", row.name + "_Tag");
                tagLbl.style.color = isSeller ? ColorOk : ColorGold;
                tagLbl.style.borderTopColor = isSeller ? ColorOk : ColorGold;
                tagLbl.style.borderBottomColor = isSeller ? ColorOk : ColorGold;
                tagLbl.style.borderLeftColor = isSeller ? ColorOk : ColorGold;
                tagLbl.style.borderRightColor = isSeller ? ColorOk : ColorGold;
                tagLbl.pickingMode = PickingMode.Ignore;
                left.Add(tagLbl);

                string itemName = ResolveCatalogName(sale.ItemId, sale.ItemName);
                Label descLbl = CreateGuardedLabel(
                    string.Format(CultureInfo.InvariantCulture, "{0} x{1:N0}", itemName, sale.Quantity),
                    "gm-subtitle",
                    row.name + "_Desc");
                descLbl.style.marginTop = 0f;
                descLbl.style.color = ColorIvory;
                descLbl.pickingMode = PickingMode.Ignore;
                left.Add(descLbl);

                long amountShown = isSeller ? Math.Max(0L, sale.TotalSob - sale.FeeSob) : sale.TotalSob;
                string prefix = isSeller ? "+" : "-";
                Label valLbl = CreateGuardedLabel(prefix + FormatSob(amountShown), "gm-listing-unit", row.name + "_Val");
                valLbl.style.color = isSeller ? ColorOk : ColorGold;
                valLbl.style.fontSize = 11.5f;
                valLbl.style.flexShrink = 0f;
                valLbl.pickingMode = PickingMode.Ignore;
                row.Add(valLbl);

                _mineSalesScroll.Add(row);
            }
        }

        // --------------------------------------------------------------------
        // Toast
        // --------------------------------------------------------------------

        private void ShowToast(string message, bool isError)
        {
            if (_toastRoot == null || _toastLabel == null)
                return;

            _toastLabel.text = message ?? string.Empty;
            _toastLabel.style.color = isError ? ColorErr : ColorOk;
            SetClassEnabled(_toastRoot, "gm-toast--ok", !isError);
            SetClassEnabled(_toastRoot, "gm-toast--err", isError);
            _toastRoot.style.display = DisplayStyle.Flex;
            _toastRoot.BringToFront();
            _toastTimer = ToastDurationSeconds;
        }

        private void HideToast()
        {
            if (_toastRoot != null)
                _toastRoot.style.display = DisplayStyle.None;
            _toastTimer = 0f;
        }

        // --------------------------------------------------------------------
        // Localization Refresh
        // --------------------------------------------------------------------

        private void RefreshLocalizedStaticText()
        {
            GameLanguage lang = ResolveLanguage();
            _lastLanguage = lang;

            if (_titleLabel != null)
                _titleLabel.text = GlobalMarketLocalization.Get(lang, "market.title", "Mercado Global", "Global Market").ToUpperInvariant();
            if (_subtitleLabel != null)
                _subtitleLabel.text = GlobalMarketLocalization.Get(lang, "market.subtitle", "Bolsa Interestelar - Taxa 5%", "Interstellar Exchange - 5% Fee");

            if (_tabBuyLabel != null)
                _tabBuyLabel.text = GlobalMarketLocalization.Get(lang, "market.tab.buy", "Comprar", "Buy").ToUpperInvariant();
            if (_tabSellLabel != null)
                _tabSellLabel.text = GlobalMarketLocalization.Get(lang, "market.tab.sell", "Vender", "Sell").ToUpperInvariant();
            if (_tabMineLabel != null)
                _tabMineLabel.text = GlobalMarketLocalization.Get(lang, "market.tab.mine", "Meus Anuncios", "My Listings").ToUpperInvariant();

            for (int i = 0; i < AllCategories.Length; i++)
            {
                MarketCategory cat = AllCategories[i];
                string catLabel = GlobalMarketLocalization.GetCategoryLabel(cat, lang);
                if (_buyCatLabels.TryGetValue(cat, out Label bLbl) && bLbl != null)
                    bLbl.text = catLabel;
                if (_sellCatChips.TryGetValue(cat, out Button sBtn) && sBtn != null)
                    sBtn.text = catLabel;
            }

            string searchPlaceholder = GlobalMarketLocalization.Get(lang, "market.search.placeholder", "Buscar item ou vendedor...", "Search item or seller...");
            if (_buySearchPlaceholder != null)
                _buySearchPlaceholder.text = searchPlaceholder;
            if (_sellSearchPlaceholder != null)
                _sellSearchPlaceholder.text = searchPlaceholder;

            string clearLabel = GlobalMarketLocalization.Get(lang, "market.search.clear", "Limpar", "Clear");
            if (_buySearchClearBtn != null)
                _buySearchClearBtn.text = clearLabel;
            if (_sellSearchClearBtn != null)
                _sellSearchClearBtn.text = clearLabel;

            UpdateBuySortButtonVisual();

            // Quick-buy popover
            if (_quickBuyTitleLabel != null)
                _quickBuyTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.title", "Compra Rapida", "Quick Purchase").ToUpperInvariant();
            if (_quickBuyQtyTitleLabel != null)
                _quickBuyQtyTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.quantity", "Quantidade", "Quantity").ToUpperInvariant();
            if (_quickBuyQtyMaxBtn != null)
                _quickBuyQtyMaxBtn.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.qty_max", "Max", "Max").ToUpperInvariant();
            if (_quickBuyUnitTitleLabel != null)
                _quickBuyUnitTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.unit_price", "Preco Unitario", "Unit Price");
            if (_quickBuySubtotalTitleLabel != null)
                _quickBuySubtotalTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.subtotal", "Subtotal", "Subtotal");
            if (_quickBuyFeeNoteLabel != null)
                _quickBuyFeeNoteLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.fee_note", "Taxa paga pelo vendedor (5%)", "Fee paid by seller (5%)");
            if (_quickBuyTotalTitleLabel != null)
                _quickBuyTotalTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.total", "Total a Pagar", "Total Due");
            if (_quickBuyAfterTitleLabel != null)
                _quickBuyAfterTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.balance_after", "Saldo Restante", "Balance After");
            if (_quickBuyOverflowNoteLabel != null)
                _quickBuyOverflowNoteLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.overflow_note", "Se a mochila estiver cheia, o item vai para o correio do mercado.", "If your bag is full, items go to the market mailbox.");
            if (_quickBuyCancelBtn != null)
                _quickBuyCancelBtn.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.cancel", "Cancelar", "Cancel").ToUpperInvariant();
            if (_quickBuyConfirmBtn != null)
                _quickBuyConfirmBtn.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.confirm", "Confirmar Compra", "Confirm Buy").ToUpperInvariant();

            // Sell composer
            if (_sellBagTitleLabel != null)
                _sellBagTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.bag_title", "Itens Negociaveis", "Tradable Items").ToUpperInvariant();
            if (_sellFormTitleLabel != null)
                _sellFormTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.form_title", "Criar Anuncio", "Create Listing").ToUpperInvariant();
            if (_sellEmptyTextLabel != null)
                _sellEmptyTextLabel.text = GlobalMarketLocalization.Get(lang, "market.empty.select_item", "Selecione um item da mochila para anunciar.", "Select an item from your bag to create a listing.");
            if (_sellDualNoteLabel != null)
                _sellDualNoteLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.dual_resource_note", "Sincronizado com as reservas da Mina da Base.", "Synced with Base Mine reserves.");
            if (_sellAvgTitleLabel != null)
                _sellAvgTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.avg_price", "Preco Medio", "Avg Price").ToUpperInvariant();
            if (_sellMinTitleLabel != null)
                _sellMinTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.min_active", "Menor Ativo", "Lowest Active").ToUpperInvariant();
            if (_sellUseSuggestedBtn != null)
                _sellUseSuggestedBtn.text = GlobalMarketLocalization.Get(lang, "market.sell.use_suggested", "Usar Sugerido", "Use Suggested").ToUpperInvariant();
            if (_sellQtyLabel != null)
                _sellQtyLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.quantity", "Quantidade", "Quantity").ToUpperInvariant();
            if (_sellQtyHalfBtn != null)
                _sellQtyHalfBtn.text = GlobalMarketLocalization.Get(lang, "market.sell.qty_half", "50%", "50%");
            if (_sellQtyMaxBtn != null)
                _sellQtyMaxBtn.text = GlobalMarketLocalization.Get(lang, "market.sell.qty_max", "Max", "Max").ToUpperInvariant();
            if (_sellPriceLabel != null)
                _sellPriceLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.unit_price", "Preco Unitario (SOB)", "Unit Price (SOB)").ToUpperInvariant();
            if (_sellReceiptGrossTitleLabel != null)
                _sellReceiptGrossTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.subtotal", "Subtotal Bruto", "Gross Subtotal");
            if (_sellReceiptTaxTitleLabel != null)
                _sellReceiptTaxTitleLabel.text = GlobalMarketLocalization.FormatLang(lang, "market.sell.tax_fmt", "Taxa do Mercado ({0:0}%)", "Market Fee ({0:0}%)", 5);
            if (_sellReceiptNetTitleLabel != null)
                _sellReceiptNetTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.net", "Voce Recebe", "Net Proceeds");
            if (_sellSubmitBtn != null)
                _sellSubmitBtn.text = GlobalMarketLocalization.Get(lang, "market.sell.btn_list", "Anunciar no Mercado", "List on Market").ToUpperInvariant();
            if (_sellExpiryNoteLabel != null)
                _sellExpiryNoteLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.expiry_note", "Anuncios permanecem ativos por 7 dias.", "Listings stay active for 7 days.");

            // My listings & mailbox
            if (_mineListingsTitleLabel != null)
                _mineListingsTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.mine.listings_title", "Anuncios Ativos", "Active Listings").ToUpperInvariant();
            if (_mineMailboxTitleLabel != null)
                _mineMailboxTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.mine.mailbox_title", "Correio do Mercado", "Market Mailbox").ToUpperInvariant();
            if (_mineClaimAllBtn != null)
                _mineClaimAllBtn.text = GlobalMarketLocalization.Get(lang, "market.mine.claim_all", "Resgatar Tudo", "Claim All").ToUpperInvariant();
            if (_mineSalesTitleLabel != null)
                _mineSalesTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.mine.sales_title", "Vendas Recentes", "Recent Sales").ToUpperInvariant();

            UpdateHeaderState();
        }

        // --------------------------------------------------------------------
        // Input Focus Helpers
        // --------------------------------------------------------------------

        private void TrackInputFocus(VisualElement field, string key)
        {
            field.RegisterCallback<FocusInEvent>(_ =>
            {
                _focusedInputs.Add(key);
                UIInputBlocker.SetModalOpen(InputFocusOwner, true);
            });
            field.RegisterCallback<FocusOutEvent>(_ =>
            {
                ReleaseInputFocus(key);
            });
        }

        private void ReleaseInputFocus(string key)
        {
            _focusedInputs.Remove(key);
            if (_focusedInputs.Count == 0)
                UIInputBlocker.SetModalOpen(InputFocusOwner, false);
        }

        private void ClearAllInputFocus()
        {
            _focusedInputs.Clear();
            UIInputBlocker.SetModalOpen(InputFocusOwner, false);
        }

        // --------------------------------------------------------------------
        // Widget Builders & Utilities
        // --------------------------------------------------------------------

        private VisualElement BuildSearchBar(
            string name,
            out TextField fieldOut,
            out Label placeholderOut,
            out Button clearBtnOut,
            Action<string> onChanged,
            Action onClear)
        {
            var wrap = new VisualElement { name = name + "Wrap" };
            wrap.AddToClassList("gm-search-wrap");

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("gm-search-icon");
            SetBackgroundIcon(icon, IconSearch);
            wrap.Add(icon);

            var inputContainer = new VisualElement();
            inputContainer.style.position = Position.Relative;
            inputContainer.style.flexGrow = 1f;
            inputContainer.style.flexShrink = 1f;
            inputContainer.style.minWidth = 0f;
            inputContainer.style.justifyContent = Justify.Center;
            wrap.Add(inputContainer);

            fieldOut = new TextField { name = name, value = string.Empty };
            fieldOut.AddToClassList("gm-search-input");
            fieldOut.isDelayed = false;
            TrackInputFocus(fieldOut, name);
            fieldOut.RegisterValueChangedCallback(evt => onChanged?.Invoke(evt.newValue));
            inputContainer.Add(fieldOut);

            placeholderOut = CreateGuardedLabel(string.Empty, "gm-subtitle", name + "Placeholder");
            placeholderOut.pickingMode = PickingMode.Ignore;
            placeholderOut.style.position = Position.Absolute;
            placeholderOut.style.left = 4f;
            placeholderOut.style.right = 4f;
            placeholderOut.style.marginTop = 0f;
            placeholderOut.style.color = ColorSubtle;
            inputContainer.Add(placeholderOut);

            clearBtnOut = CreateGuardedButton(string.Empty, "gm-sell-chip", name + "ClearBtn", onClear);
            clearBtnOut.style.height = 22f;
            clearBtnOut.style.minHeight = 20f;
            clearBtnOut.style.marginRight = 0f;
            clearBtnOut.style.marginBottom = 0f;
            clearBtnOut.style.paddingLeft = 8f;
            clearBtnOut.style.paddingRight = 8f;
            clearBtnOut.style.display = DisplayStyle.None;
            wrap.Add(clearBtnOut);

            return wrap;
        }

        private static void UpdateSearchOverlay(Label placeholder, Button clearBtn, string text)
        {
            bool empty = string.IsNullOrEmpty(text);
            if (placeholder != null)
                placeholder.style.display = empty ? DisplayStyle.Flex : DisplayStyle.None;
            if (clearBtn != null)
                clearBtn.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private IntegerField CreateTrackedIntegerField(string name, string className, int initialValue, Action<int> onChanged)
        {
            var field = new IntegerField
            {
                name = name,
                value = initialValue,
                isDelayed = false
            };
            field.AddToClassList(className);
            TrackInputFocus(field, name);
            field.RegisterValueChangedCallback(evt => onChanged?.Invoke(evt.newValue));
            return field;
        }

        private VisualElement CreateMiniStatCol(string namePrefix, out Label titleOut, out Label valueOut)
        {
            var col = new VisualElement { name = namePrefix + "Col" };
            col.style.flexDirection = FlexDirection.Column;
            col.style.alignItems = Align.FlexStart;
            col.style.justifyContent = Justify.Center;

            titleOut = CreateGuardedLabel(string.Empty, "gm-subtitle", namePrefix + "Title");
            titleOut.style.fontSize = 9.5f;
            titleOut.style.color = ColorSubtle;
            titleOut.style.marginTop = 0f;

            valueOut = CreateGuardedLabel("-", "gm-listing-unit", namePrefix + "Val");
            valueOut.style.fontSize = 12f;
            valueOut.style.color = ColorGold;
            valueOut.style.marginTop = 1f;
            valueOut.style.unityTextAlign = TextAnchor.MiddleLeft;

            col.Add(titleOut);
            col.Add(valueOut);
            return col;
        }

        private VisualElement CreateReceiptRow(string namePrefix, bool isTotal, out Label titleOut, out Label valueOut)
        {
            var row = new VisualElement { name = namePrefix + "Row" };
            row.AddToClassList(isTotal ? "gm-receipt-total" : "gm-receipt-line");

            titleOut = CreateGuardedLabel(string.Empty, "gm-subtitle", namePrefix + "Title");
            titleOut.style.marginTop = 0f;
            titleOut.style.color = isTotal ? ColorGold : ColorMuted;
            if (isTotal)
            {
                titleOut.style.fontSize = 13f;
                titleOut.style.unityFontStyleAndWeight = FontStyle.Bold;
            }

            valueOut = CreateGuardedLabel("0 SOB", "gm-subtitle", namePrefix + "Val");
            valueOut.style.marginTop = 0f;
            valueOut.style.color = isTotal ? ColorGold : ColorIvory;
            valueOut.style.unityTextAlign = TextAnchor.MiddleRight;
            valueOut.style.unityFontStyleAndWeight = FontStyle.Bold;
            if (isTotal)
                valueOut.style.fontSize = 13.5f;

            row.Add(titleOut);
            row.Add(valueOut);
            return row;
        }

        private VisualElement CreateEmptyBox(string message)
        {
            var box = new VisualElement();
            box.AddToClassList("gm-empty-box");
            Label lbl = CreateGuardedLabel(message, "gm-empty-text", "GmEmptyLabel");
            box.Add(lbl);
            return box;
        }

        private Button CreateIconButton(string name, string className, string iconPath, float iconSize, Action onClick)
        {
            var btn = new Button(onClick)
            {
                name = name,
                text = string.Empty
            };
            btn.AddToClassList(className);
            btn.AddToClassList(StyledGuardClass);

            var img = new Image
            {
                image = LoadIcon(iconPath),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            img.style.width = iconSize;
            img.style.height = iconSize;
            btn.Add(img);
            return btn;
        }

        private static Label CreateGuardedLabel(string text, string className, string elementName)
        {
            var lbl = new Label(text ?? string.Empty) { name = elementName };
            lbl.AddToClassList(className);
            lbl.AddToClassList(StyledGuardClass);
            return lbl;
        }

        private static Button CreateGuardedButton(string text, string className, string elementName, Action onClick)
        {
            var btn = new Button(onClick)
            {
                name = elementName,
                text = text ?? string.Empty
            };
            btn.AddToClassList(className);
            btn.AddToClassList(StyledGuardClass);
            return btn;
        }

        private static void SetClassEnabled(VisualElement el, string className, bool enabled)
        {
            if (el == null)
                return;
            if (enabled)
                el.AddToClassList(className);
            else
                el.RemoveFromClassList(className);
        }

        private void SetBackgroundIcon(VisualElement el, string resourcePath)
        {
            if (el == null)
                return;
            Texture2D tex = LoadIcon(resourcePath);
            el.style.backgroundImage = tex != null ? new StyleBackground(tex) : StyleKeyword.None;
        }

        private Texture2D LoadIcon(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
                resourcePath = IconFallbackItem;

            if (_iconCache.TryGetValue(resourcePath, out Texture2D cached) && cached != null)
                return cached;

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null && !string.Equals(resourcePath, IconFallbackItem, StringComparison.Ordinal))
                tex = Resources.Load<Texture2D>(IconFallbackItem);

            if (tex != null)
                _iconCache[resourcePath] = tex;
            return tex;
        }

        private static string ResolveCategoryIcon(MarketCategory cat)
        {
            switch (cat)
            {
                case MarketCategory.Potions: return IconCatPotions;
                case MarketCategory.Minerals: return IconCatMinerals;
                case MarketCategory.Gems: return IconCatGems;
                case MarketCategory.Equipment: return IconCatEquipment;
                case MarketCategory.Food: return IconCatFood;
                case MarketCategory.Materials: return IconCatMaterials;
                case MarketCategory.Blueprints: return IconCatBlueprints;
                case MarketCategory.Other: return IconCatOther;
                default: return IconStall;
            }
        }

        private static string ResolveItemIconPath(string itemId)
        {
            ItemDefinition def = ItemCatalog.Get(itemId);
            return def != null ? def.GetThumbnailResourcePath() : IconFallbackItem;
        }

        private static string ResolveListingItemName(MarketListing listing)
        {
            return ResolveCatalogName(listing.ItemId, listing.ItemName);
        }

        private static string ResolveMailItemName(MarketMailboxItem item)
        {
            return ResolveCatalogName(item.ItemId, item.ItemName);
        }

        private static string ResolveCatalogName(string itemId, string fallbackName)
        {
            ItemDefinition def = ItemCatalog.Get(itemId);
            if (def != null && !string.IsNullOrWhiteSpace(def.Name))
                return def.Name;
            return !string.IsNullOrWhiteSpace(fallbackName) ? fallbackName : (itemId ?? "?");
        }

        private static string ResolveSellerDisplayName(MarketListing listing, GameLanguage lang)
        {
            if (listing.IsNpcListing)
                return GlobalMarketLocalization.Get(lang, "market.seller.npc", GlobalMarketRules.NpcSellerName, "Aurea Consortium");
            return !string.IsNullOrWhiteSpace(listing.SellerName) ? listing.SellerName : "?";
        }

        private static string GetQualityModifier(ItemQuality quality)
        {
            switch (quality)
            {
                case ItemQuality.Silver: return "silver";
                case ItemQuality.Gold: return "gold";
                case ItemQuality.Cosmic: return "cosmic";
                default: return "normal";
            }
        }

        private GameLanguage ResolveLanguage()
        {
            return _session != null ? _session.ActiveLanguage : LocalizationCatalog.ActiveLanguage;
        }

        private int GetCurrentSobBalance()
        {
            return _session != null && _session.Inventory != null
                ? Math.Max(0, _session.Inventory.Gold)
                : 0;
        }

        private string ResolveCurrentAccountId()
        {
            if (Service != null && !string.IsNullOrEmpty(Service.ActiveAccountContextKey))
                return Service.ActiveAccountContextKey;

            string remote = GlobalMarketService.NormalizeAccountContextKey(
                OnlineSocialService.ResolveGlobalActiveAccountIdentity());
            if (!string.IsNullOrEmpty(remote))
                return remote;

            if (_session != null)
            {
                string local = GlobalMarketService.NormalizeAccountContextKey(_session.ActiveAccountId);
                if (!string.IsNullOrEmpty(local))
                    return local;
            }

            return "local_solo";
        }

        private bool IsOwnListing(MarketListing listing)
        {
            if (listing == null || listing.IsNpcListing)
                return false;

            IReadOnlyList<MarketListing> myListings = Service != null ? Service.MyListings : null;
            if (myListings != null && !string.IsNullOrEmpty(listing.Id))
            {
                for (int i = 0; i < myListings.Count; i++)
                {
                    MarketListing mine = myListings[i];
                    if (mine != null && string.Equals(mine.Id, listing.Id, StringComparison.Ordinal))
                        return true;
                }
            }

            string myAccount = ResolveCurrentAccountId();
            if (string.IsNullOrWhiteSpace(myAccount) || string.IsNullOrWhiteSpace(listing.SellerAccountId))
                return false;

            return string.Equals(listing.SellerAccountId.Trim(), myAccount, StringComparison.OrdinalIgnoreCase);
        }

        private int CountMyActiveListings()
        {
            IReadOnlyList<MarketListing> myListings = Service != null ? Service.MyListings : null;
            if (myListings == null)
                return 0;

            int count = 0;
            for (int i = 0; i < myListings.Count; i++)
            {
                if (myListings[i] != null && myListings[i].IsActive)
                    count++;
            }
            return count;
        }

        private MarketListing FindActiveListingById(string listingId)
        {
            if (string.IsNullOrEmpty(listingId) || Service == null || Service.Listings == null)
                return null;

            for (int i = 0; i < Service.Listings.Count; i++)
            {
                MarketListing candidate = Service.Listings[i];
                if (candidate != null && string.Equals(candidate.Id, listingId, StringComparison.Ordinal))
                    return candidate;
            }
            return null;
        }

        private int ClampSellQuantity(int qty)
        {
            int max = _selectedSellEntry != null ? GetMaxListableQty(_selectedSellEntry) : 1;
            return Mathf.Clamp(qty, 1, Math.Max(1, max));
        }

        private static int GetMaxListableQty(SellableItemEntry entry)
        {
            if (entry == null)
                return 1;
            return Math.Max(1, Math.Min(entry.OwnedQty, GlobalMarketRules.MaxQuantityPerListing));
        }

        private static int ClampUnitPrice(long raw)
        {
            if (raw < 1L) return 1;
            if (raw > GlobalMarketRules.MaxUnitPriceSob) return GlobalMarketRules.MaxUnitPriceSob;
            return (int)raw;
        }

        private static int AddClampedInt(int a, int b)
        {
            long sum = (long)a + b;
            return sum > int.MaxValue ? int.MaxValue : (int)sum;
        }

        private static int ClampTab(int tab)
        {
            if (tab <= TabBuy) return TabBuy;
            if (tab >= TabMine) return TabMine;
            return TabSell;
        }

        private static string FormatSob(long amount)
        {
            return GlobalMarketLocalization.Format(
                "market.balance.fmt",
                "{0:N0} SOB",
                "{0:N0} SOB",
                amount);
        }
    }
}
