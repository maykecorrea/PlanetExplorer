using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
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
    /// Organizado em 5 abas (Comprar, Vender, Meus Anuncios, Leiloes, Ordens de Compra),
    /// com filtro por categoria, sub-filtro de slot de equipamentos, busca, compra rapida,
    /// lista de desejos, notificacoes em tempo real (SSE), grafico de precos,
    /// inspetor 2D/3D com comparacao ao equipado, sugestao de preco e correio de resgate.
    /// Zero emojis ou glifos Unicode proibidos; icones PNG reais; paleta obsidiana pura (b - r &lt;= 3).
    /// </summary>
    public sealed partial class GlobalMarketPanel : MonoBehaviour
    {
        private const string StyleSheetResource = "UI/GlobalMarketModal";
        private const string StyledGuardClass = "pd-settings-styled";
        private const string CleanShopGuardClass = "pd-shop-clean";
        private const string InputFocusOwner = "GlobalMarketInput";
        private const string Inspector3DOwnerKey = "GlobalMarketInspector3D";

        private const string IconStall = "Textures/UI/Market/icon_market_stall";
        private const string IconSearch = "Textures/UI/Market/icon_market_search";
        private const string IconMailbox = "Textures/UI/Market/icon_market_mailbox";
        private const string IconSellTag = "Textures/UI/Market/icon_market_tag";
        private const string IconCoin = "Textures/UI/Market/icon_market_sovereign_coin";
        private const string IconMissionMedal = "Textures/UI/Market/icon_market_mission_medal";
        private const string IconDealFlame = "Textures/UI/Market/emblem_market_deal_flame";
        private const string IconSort = "Textures/UI/Market/icon_market_sort";
        private const string IconDealGood = "Textures/UI/Market/icon_market_deal_good";
        private const string IconTrendUp = "Textures/UI/Market/icon_market_trend_up";
        private const string IconTrendDown = "Textures/UI/Market/icon_market_trend_down";
        private const string IconClock = "Textures/UI/Market/icon_market_clock";
        private const string IconCheck = "Textures/UI/Market/icon_market_check";
        private const string IconGavel = "Textures/UI/Market/icon_market_gavel";
        private const string IconOrder = "Textures/UI/Market/icon_market_order";
        private const string IconStarIdle = "Textures/UI/Market/icon_market_star_idle";
        private const string IconStarActive = "Textures/UI/Market/icon_market_star_active";
        private const string IconBell = "Textures/UI/Market/icon_market_bell";
        private const string IconRefresh = "Textures/UI/AureaNexo/icon_aurea_refresh";
        private const string IconClose = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_close";
        private const string IconBuyTab = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_buy";
        private const string IconCatAll = "Textures/UI/Market/icon_market_cat_all";
        private const string IconCatPotions = "Textures/UI/Market/icon_market_cat_potions";
        private const string IconCatMinerals = "Textures/UI/Market/icon_market_cat_minerals";
        private const string IconCatGems = "Textures/UI/Market/icon_market_cat_gems";
        private const string IconCatEquipment = "Textures/UI/Market/icon_market_cat_equipment";
        private const string IconCatFood = "Textures/UI/Market/icon_market_cat_food";
        private const string IconCatMaterials = "Textures/UI/Market/icon_market_cat_materials";
        private const string IconCatBlueprints = "Textures/UI/Market/icon_market_cat_blueprints";
        private const string IconCatOther = "Textures/UI/Market/icon_market_cat_other";
        private const string IconSlotWeapons = "Textures/UI/Market/icon_market_slot_weapons";
        private const string IconSlotShields = "Textures/UI/Market/icon_market_slot_shields";
        private const string IconSlotArmor = "Textures/UI/Market/icon_market_slot_armor";
        private const string IconSlotAccessories = "Textures/UI/Market/icon_market_slot_accessories";
        private const string IconSlotJewelry = "Textures/UI/Market/icon_market_slot_jewelry";
        private const string IconFallbackItem = "Textures/UI/Mocks/item_mock_white";

        private const float ToastDurationSeconds = 3.5f;
        private const float SearchDebounceSeconds = 0.25f;
        private const int BuyPageSize = GlobalMarketRules.DefaultPageSize;

        private const int TabBuy = 0;
        private const int TabSell = 1;
        private const int TabMine = 2;
        private const int TabAuctions = 3;
        private const int TabOrders = 4;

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

        private static readonly MarketEquipSlotFilter[] AllSlotFilters =
        {
            MarketEquipSlotFilter.All,
            MarketEquipSlotFilter.Weapons,
            MarketEquipSlotFilter.Shields,
            MarketEquipSlotFilter.Armor,
            MarketEquipSlotFilter.Accessories,
            MarketEquipSlotFilter.Jewelry
        };

        private static readonly EquipmentSlot[] HeroEquippedSlots =
        {
            EquipmentSlot.Weapon,
            EquipmentSlot.Shield,
            EquipmentSlot.Armor,
            EquipmentSlot.Forearm,
            EquipmentSlot.Arm,
            EquipmentSlot.LegShinKnee,
            EquipmentSlot.Feet,
            EquipmentSlot.Headpiece,
            EquipmentSlot.Necklace,
            EquipmentSlot.Ring,
            EquipmentSlot.Ring2,
            EquipmentSlot.Gloves,
            EquipmentSlot.HiddenWeapon,
            EquipmentSlot.Pet
        };

        private static readonly string[] RarityModifiers =
        {
            "normal",
            "rare",
            "epic",
            "legendary",
            "ultra",
            "unique",
            "boss"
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
        private Button _headerRankCard;
        private VisualElement _headerRankEmblem;
        private Label _headerRankTitleLabel;
        private Label _headerRankStreakPill;
        private VisualElement _headerXpFill;
        private Label _headerXpLabel;
        private Button _missionBtn;
        private Label _missionBtnLabel;
        private Label _missionBtnBadgeLabel;
        private Label _balanceValueLabel;
        private Button _notifBellBtn;
        private Label _notifBellBadge;
        private VisualElement _notificationsPopoverHost;
        private Button _refreshBtn;
        private Button _closeBtn;

        // Tabs & Right KPI Ticker
        private Button _tabBuyBtn;
        private Label _tabBuyLabel;
        private Button _tabSellBtn;
        private Label _tabSellLabel;
        private Button _tabMineBtn;
        private Label _tabMineLabel;
        private Label _tabMineBadgeLabel;
        private Button _tabAuctionsBtn;
        private Label _tabAuctionsLabel;
        private Button _tabOrdersBtn;
        private Label _tabOrdersLabel;
        private Label _kpiActiveLabel;
        private Button _kpiHotDealsBtn;
        private Label _kpiHotDealsLabel;
        private Button _kpiClaimsBtn;
        private Label _kpiClaimsLabel;

        // Views
        private VisualElement _buyView;
        private VisualElement _sellView;
        private VisualElement _mineView;
        private VisualElement _auctionsView;
        private VisualElement _buyOrdersView;

        // Buy Tab
        private Label _buyCatRailTitleLabel;
        private readonly Dictionary<MarketCategory, Button> _buyCatButtons = new Dictionary<MarketCategory, Button>(9);
        private readonly Dictionary<MarketCategory, Label> _buyCatLabels = new Dictionary<MarketCategory, Label>(9);
        private readonly Dictionary<MarketCategory, Label> _buyCatCounts = new Dictionary<MarketCategory, Label>(9);
        private Button _buyHotToggleBtn;
        private Label _buyHotToggleLabel;
        private Button _buyWishlistToggleBtn;
        private VisualElement _buyWishlistToggleIcon;
        private Label _buyWishlistToggleLabel;
        private VisualElement _featuredCard;
        private VisualElement _featuredHalo;
        private VisualElement _featuredIcon;
        private Label _featuredEyebrowLabel;
        private Label _featuredBadgeLabel;
        private VisualElement _featuredDealBadgeHost;
        private Label _featuredTitleLabel;
        private VisualElement _featuredMetaRow;
        private Label _featuredPriceLabel;
        private VisualElement _featuredWishlistHost;
        private Button _featuredInspectBtn;
        private Button _featuredBuyBtn;
        private VisualElement _buySlotBar;
        private readonly Dictionary<MarketEquipSlotFilter, Button> _buySlotButtons = new Dictionary<MarketEquipSlotFilter, Button>(6);
        private readonly Dictionary<MarketEquipSlotFilter, Label> _buySlotLabels = new Dictionary<MarketEquipSlotFilter, Label>(6);
        private TextField _buySearchField;
        private Label _buySearchPlaceholder;
        private Button _buySearchClearBtn;
        private Label _buyActiveCountLabel;
        private Button _buySortBtn;
        private Label _buySortLabel;
        private Label _buyColItemLabel;
        private Label _buyColQtyLabel;
        private Label _buyColUnitLabel;
        private Label _buyColTotalLabel;
        private ScrollView _buyListScroll;
        private VisualElement _buyPaginationBar;
        private Label _buyPageRangeLabel;
        private Button _buyPagePrevBtn;
        private Label _buyPageIndicatorLabel;
        private Button _buyPageNextBtn;

        // Equipment Inspector Popover (2D / 3D + Live Comparison)
        private VisualElement _inspectBackdrop;
        private Label _inspectTitleLabel;
        private VisualElement _inspectVisualFrame;
        private VisualElement _inspectPedestalHalo;
        private VisualElement _inspectVisual2d;
        private VisualElement _inspect3dHost;
        private VisualElement _inspectModeRow;
        private Button _inspectMode2dBtn;
        private Button _inspectMode3dBtn;
        private Label _inspectNameLabel;
        private VisualElement _inspectChipsRow;
        private Label _inspectListingMetaLabel;
        private VisualElement _inspectStatsBox;
        private Label _inspectStatsTitleLabel;
        private VisualElement _inspectStatsList;
        private Label _inspectPassiveLabel;
        private VisualElement _inspectCompareBox;
        private Label _inspectCompareTitleLabel;
        private Label _inspectCompareEquippedLabel;
        private Label _inspectVerdictLabel;
        private VisualElement _inspectCompareLines;
        private VisualElement _inspectWishlistHost;
        private VisualElement _inspectorChartHost;
        private Button _inspectCloseActionBtn;
        private Button _inspectBuyBtn;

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
        private Button _quickBuyQty1Btn;
        private Button _quickBuyQty10Btn;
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
        private readonly Dictionary<MarketCategory, Label> _sellCatChipLabels = new Dictionary<MarketCategory, Label>(9);
        private ScrollView _sellBagScroll;

        private Label _sellFormTitleLabel;
        private VisualElement _sellEmptyBox;
        private Label _sellEmptyTextLabel;
        private Label _sellEmptyHintLabel;
        private VisualElement _sellFormBody;
        private VisualElement _sellPreviewHalo;
        private VisualElement _sellPreviewIconWrap;
        private VisualElement _sellPreviewIcon;
        private Label _sellPreviewNameLabel;
        private Label _sellPreviewQualityChip;
        private Label _sellPreviewOwnedLabel;
        private VisualElement _sellPreviewEquipMetaRow;
        private Label _sellPreviewRarityChip;
        private Label _sellPreviewLevelChip;
        private Label _sellPreviewSlotChip;
        private Label _sellPreviewEquippedHint;
        private Label _sellPreviewStatsLabel;
        private Button _sellInspectBtn;
        private Label _sellDualNoteLabel;
        private Label _sellAvgTitleLabel;
        private Label _sellAvgValueLabel;
        private Label _sellMinTitleLabel;
        private Label _sellMinValueLabel;
        private Label _sellSalesCountLabel;
        private Button _sellUseSuggestedBtn;
        private VisualElement _sellPriceMeterBox;
        private VisualElement _sellPriceMeterIcon;
        private Label _sellPriceMeterLabel;
        private VisualElement _sellPriceMeterFill;
        private VisualElement _sellChartHost;
        private Label _sellQtyLabel;
        private IntegerField _sellQtyField;
        private Button _sellQty1Btn;
        private Button _sellQtyHalfBtn;
        private Button _sellQtyMaxBtn;
        private Label _sellPriceLabel;
        private IntegerField _sellPriceField;
        private Button _sellPriceMinus10Btn;
        private Button _sellPriceMinus1Btn;
        private Button _sellPricePlus1Btn;
        private Button _sellPricePlus10Btn;
        private Label _sellReceiptGrossTitleLabel;
        private Label _sellReceiptGrossValueLabel;
        private Label _sellReceiptTaxTitleLabel;
        private Label _sellReceiptTaxValueLabel;
        private Label _sellReceiptNetTitleLabel;
        private Label _sellReceiptNetValueLabel;
        private Button _sellSubmitBtn;
        private Label _sellExpiryNoteLabel;

        // My Listings & Mailbox Tab
        private Label _mineKpiVolumeVal;
        private Label _mineKpiVolumeLbl;
        private Label _mineKpiSalesVal;
        private Label _mineKpiSalesLbl;
        private Label _mineKpiPurchasesVal;
        private Label _mineKpiPurchasesLbl;
        private Label _mineKpiActiveVal;
        private Label _mineKpiActiveLbl;
        private VisualElement _mineKpiRankIcon;
        private Label _mineKpiRankVal;
        private Label _mineKpiRankLbl;
        private Label _mineListingsTitleLabel;
        private Label _mineSlotsLabel;
        private ScrollView _mineListingsScroll;
        private Label _mineMailboxTitleLabel;
        private Label _minePendingLabel;
        private Button _mineClaimAllBtn;
        private Label _mineClaimAllLabel;
        private ScrollView _mineMailboxScroll;
        private Label _mineSalesTitleLabel;
        private ScrollView _mineSalesScroll;

        // Missions & Rank Popover
        private VisualElement _missionsBackdrop;
        private Label _missionsTitleLabel;
        private VisualElement _missionsHeroEmblem;
        private Label _missionsHeroRankLabel;
        private Label _missionsHeroStreakPill;
        private Label _missionsHeroSubLabel;
        private VisualElement _missionsHeroXpFill;
        private Label _missionsHeroXpLabel;
        private Label _missionsTrackTitleLabel;
        private VisualElement _missionsRankTrackRow;
        private ScrollView _missionsListScroll;
        private Label _missionsNoteLabel;

        // Toast
        private VisualElement _toastRoot;
        private VisualElement _toastIcon;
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
        private MarketEquipSlotFilter _buySlotFilter = MarketEquipSlotFilter.All;
        private MarketSortMode _buySort = MarketSortMode.PriceAsc;
        private bool _hotDealsOnly;
        private MarketListing _featuredListing;
        private string _buySearchText = string.Empty;
        private bool _buySearchPending;
        private float _buySearchDebounceTimer;
        private int _buyPageIndex;

        private ItemDefinition _inspectDef;
        private MarketListing _inspectListing;
        private ItemQuality _inspectQuality;
        private bool _inspectFromSell;
        private bool _inspect3dMode;
        private bool _inspect3dEligible;

        private MarketListing _quickBuyListing;
        private int _quickBuyQty = 1;
        private bool _suppressQuickBuyFieldEvent;
        private bool _missionsOpen;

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
        private bool _lastPublicReadOnline;
        private int _lastPendingCount = -1;
        private int _lastMissionPendingCount = -1;
        private int _lastUnreadNotifCount = -1;
        private bool _sellBagDirty;
        private bool _wishlistOnly;

        private MarketItemPriceStats _inspectPriceStats;
        private int _inspectStatsRequestId;

        private MarketSseClient _sseClient;
        private long _lastSseEventId;
        private string _lastSseBaseUrl = string.Empty;
        private string _lastSseToken = string.Empty;

        // Extension hooks implemented by Wave 4 partial files:
        // GlobalMarketPanel.Auctions.cs, GlobalMarketPanel.BuyOrders.cs,
        // GlobalMarketPanel.PriceChart.cs, GlobalMarketPanel.NotificationsAndWishlist.cs
        partial void BuildAuctionsTabView(VisualElement container);
        partial void RefreshAuctionsTabView();
        partial void BuildBuyOrdersTabView(VisualElement container);
        partial void RefreshBuyOrdersTabView();
        partial void RenderPriceHistoryChart(VisualElement host, string itemId, MarketItemPriceStats stats);
        partial void BuildNotificationsPopover(VisualElement host);
        partial void ToggleNotificationsPopover();
        partial void CloseNotificationsPopover();
        partial void RefreshNotificationsBadge();
        partial void AttachWishlistStarControl(VisualElement host, string itemId, string itemName, int referencePriceSob, bool compact);
        partial void HandleExtendedStateChanged();
        partial void FilterBuyListingsByWishlist(List<MarketListing> working);

        public void Initialize(UIThemeAndPanelManager themeManager, GameSession session = null, bool deferBuild = false)
        {
            _themeManager = themeManager;
            AttachSession(session);

            if (deferBuild)
            {
                _lastBalance = int.MinValue;
                _sellBagDirty = true;
                return;
            }

            EnsurePanelBuiltCore(refreshState: true);
        }

        public void EnsurePanelBuilt()
        {
            EnsurePanelBuiltCore(refreshState: true);
        }

        private void EnsurePanelBuiltCore(bool refreshState)
        {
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

            if (refreshState)
            {
                RefreshLocalizedStaticText();
                UpdateHeaderState();
                UpdateTabVisuals();
                UpdateBuyCategoryVisuals();
                UpdateBuySlotFilterVisuals();
                UpdateSellCategoryChipVisuals();
                UpdateBuySortButtonVisual();
                RefreshSellBag();
                RenderActiveTab();
                SyncOpenRegistry();
            }
        }

        public void SetSession(GameSession session)
        {
            AttachSession(session);
            if (!_isInitialized)
            {
                _lastBalance = int.MinValue;
                _sellBagDirty = true;
                return;
            }

            EnsureService();
            Service?.Configure(_session);
            _lastBalance = int.MinValue;
            RefreshLocalizedStaticText();
            UpdateHeaderState();
            RefreshSellBag();
            if (IsPanelCurrentlyOpen())
            {
                SyncSseClientState();
                RenderActiveTab();
            }
            else
            {
                StopSseClient();
            }
        }

        public void OpenMarket(MarketCategory initialCategory = MarketCategory.All, int initialTab = 0)
        {
            EnsurePanelBuiltCore(refreshState: false);
            Service?.Configure(_session);

            _buyCategory = initialCategory;
            _buySlotFilter = MarketEquipSlotFilter.All;
            _buyPageIndex = 0;
            _activeTab = ClampTab(initialTab);
            CloseInspectorPopover();
            CloseQuickBuyPopover();
            CloseMissionsPopover();
            CloseNotificationsPopover();

            _localOpenState = true;
            _themeManager?.OpenExclusive(ExclusivePanelId.GlobalMarket);
            SyncOpenRegistry();
            SyncSseClientState();

            RefreshLocalizedStaticText();
            UpdateHeaderState();
            UpdateTabVisuals();
            UpdateBuyCategoryVisuals();
            UpdateBuySlotFilterVisuals();
            UpdateWishlistFilterVisual();
            UpdateSellCategoryChipVisuals();
            UpdateBuySortButtonVisual();
            RefreshSellBag();
            RenderActiveTab();
            TriggerFullRefresh(showToast: false);
        }

        public void OpenGlobalMarketForItem(string itemId, string itemName = "", MarketCategory initialCategory = MarketCategory.All)
        {
            string trimmedId = itemId != null ? itemId.Trim() : string.Empty;
            ItemDefinition def = !string.IsNullOrEmpty(trimmedId) ? ItemCatalog.Get(trimmedId) : null;
            string resolvedId = def != null ? def.Id : trimmedId;
            string searchTerm = !string.IsNullOrWhiteSpace(itemName)
                ? itemName.Trim()
                : (def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : resolvedId);

            _hotDealsOnly = false;
            _wishlistOnly = false;
            _buySearchText = searchTerm;
            _buySearchPending = false;
            _buySearchDebounceTimer = 0f;

            OpenMarket(initialCategory, TabBuy);

            if (_buySearchField != null)
                _buySearchField.SetValueWithoutNotify(_buySearchText);
            UpdateSearchOverlay(_buySearchPlaceholder, _buySearchClearBtn, _buySearchText);
            UpdateWishlistFilterVisual();

            GameLanguage lang = ResolveLanguage();
            string openedMsg = GlobalMarketLocalization.Get(
                lang,
                "market.chat.opened_item",
                "Item aberto no Mercado Global.",
                "Opened item in Global Market.");
            if (!string.IsNullOrWhiteSpace(openedMsg))
                ShowToast(openedMsg, false);

            if (def != null)
                OpenInspectorInternal(def, null, ItemQuality.Normal, fromSell: false);
        }

        public static void OpenMarketForItem(string itemId, string itemName = "", MarketCategory initialCategory = MarketCategory.All)
        {
            ExclusiveUISuiteController suite = FindFirstObjectByType<ExclusiveUISuiteController>();
            if (suite != null && suite.GlobalMarket != null)
            {
                suite.GlobalMarket.OpenGlobalMarketForItem(itemId, itemName, initialCategory);
                return;
            }

            GlobalMarketPanel existing = FindFirstObjectByType<GlobalMarketPanel>();
            if (existing != null)
            {
                existing.OpenGlobalMarketForItem(itemId, itemName, initialCategory);
                return;
            }

            UIThemeAndPanelManager themeManager = FindFirstObjectByType<UIThemeAndPanelManager>();
            if (themeManager != null)
            {
                var panel = themeManager.gameObject.AddComponent<GlobalMarketPanel>();
                panel.Initialize(themeManager);
                panel.OpenGlobalMarketForItem(itemId, itemName, initialCategory);
            }
        }

        public void CloseMarket()
        {
            CloseInspectorPopover();
            CloseQuickBuyPopover();
            CloseMissionsPopover();
            CloseNotificationsPopover();
            StopSseClient();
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
                CloseInspectorPopover();
                CloseQuickBuyPopover();
                CloseMissionsPopover();
                CloseNotificationsPopover();
                StopSseClient();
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

            SyncSseClientState();
            _sseClient?.Tick(Time.unscaledDeltaTime);

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (_quickBuyListing != null)
                    CloseQuickBuyPopover();
                else if (_missionsOpen)
                    CloseMissionsPopover();
                else if (_inspectDef != null)
                    CloseInspectorPopover();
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
                if (_inspectDef != null)
                    PopulateInspectorDetails(lang);
                return;
            }

            int balance = GetCurrentSobBalance();
            bool online = Service != null && Service.IsOnlineMode;
            bool publicReadOnline = Service != null && Service.IsPublicReadOnline;
            int pending = Service != null ? Math.Max(0, Service.PendingClaimCount) : 0;
            int pendingMissions = Service != null ? Math.Max(0, Service.PendingMissionClaimCount) : 0;
            int unreadNotifs = Service != null ? Math.Max(0, Service.UnreadNotificationCount) : 0;
            if (balance != _lastBalance || online != _lastOnlineMode || publicReadOnline != _lastPublicReadOnline || pending != _lastPendingCount || pendingMissions != _lastMissionPendingCount || unreadNotifs != _lastUnreadNotifCount)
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
            CloseInspectorPopover();
            CloseQuickBuyPopover();
            CloseMissionsPopover();
            CloseNotificationsPopover();
            StopSseClient();
            ClearAllInputFocus();
            OpenInstances.Remove(this);
            IsAnyOpen = OpenInstances.Count > 0;
        }

        private void OnDestroy()
        {
            CloseInspectorPopover();
            CloseQuickBuyPopover();
            CloseMissionsPopover();
            CloseNotificationsPopover();
            DisposeSseClient();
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
            _subscribedService.OnExtendedStateChanged += OnServiceExtendedStateChanged;
            _subscribedService.OnMerchantProgressChanged += HandleMerchantProgressChanged;
            _subscribedService.OnStatusToast += HandleServiceToast;
        }

        private void DetachService()
        {
            if (_subscribedService == null)
                return;

            _subscribedService.OnMarketUpdated -= HandleMarketUpdated;
            _subscribedService.OnExtendedStateChanged -= OnServiceExtendedStateChanged;
            _subscribedService.OnMerchantProgressChanged -= HandleMerchantProgressChanged;
            _subscribedService.OnStatusToast -= HandleServiceToast;
            _subscribedService = null;
        }

        private void OnServiceExtendedStateChanged()
        {
            if (!_isInitialized)
                return;

            UpdateNotificationBellBadge();
            HandleExtendedStateChanged();

            if (!IsPanelCurrentlyOpen())
                return;

            if (_activeTab == TabAuctions)
                RefreshAuctionsTabView();
            else if (_activeTab == TabOrders)
                RefreshBuyOrdersTabView();
        }

        private void EnsureSseClient()
        {
            if (_sseClient != null)
                return;

            _sseClient = new MarketSseClient();
            _sseClient.OnEventReceived += HandleSseEventReceived;
            _sseClient.OnConnectionStateChanged += HandleSseConnectionStateChanged;
            _sseClient.OnPollFallbackRequested += HandleSsePollFallbackRequested;
        }

        private void DisposeSseClient()
        {
            if (_sseClient == null)
                return;

            _sseClient.OnEventReceived -= HandleSseEventReceived;
            _sseClient.OnConnectionStateChanged -= HandleSseConnectionStateChanged;
            _sseClient.OnPollFallbackRequested -= HandleSsePollFallbackRequested;
            _sseClient.Dispose();
            _sseClient = null;
            _lastSseBaseUrl = string.Empty;
            _lastSseToken = string.Empty;
        }

        private void StopSseClient()
        {
            if (_sseClient != null && _sseClient.IsRunning)
                _sseClient.Stop();
            _lastSseBaseUrl = string.Empty;
            _lastSseToken = string.Empty;
        }

        private void SyncSseClientState()
        {
            bool open = isActiveAndEnabled && _isInitialized && IsPanelCurrentlyOpen();
            bool online = Service != null && Service.IsOnlineMode;
            if (!open || !online)
            {
                StopSseClient();
                return;
            }

            VpsAccountBackend backend = VpsAccountBackend.ActiveBackend;
            string baseUrl = backend != null && !string.IsNullOrWhiteSpace(backend.ActiveApiBaseUrl)
                ? backend.ActiveApiBaseUrl
                : BackendEndpointConfig.ResolveApiBaseUrl();
            baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? string.Empty : baseUrl.Trim().TrimEnd('/');

            string token = backend != null && !string.IsNullOrWhiteSpace(backend.ActivePlayToken)
                ? backend.ActivePlayToken.Trim()
                : string.Empty;

            if (string.IsNullOrEmpty(baseUrl) || string.IsNullOrEmpty(token))
            {
                StopSseClient();
                return;
            }

            EnsureSseClient();
            if (!_sseClient.IsRunning || !string.Equals(_lastSseBaseUrl, baseUrl, StringComparison.Ordinal))
            {
                _lastSseBaseUrl = baseUrl;
                _lastSseToken = token;
                _sseClient.Start(baseUrl, token, _lastSseEventId);
            }
            else if (!string.Equals(_lastSseToken, token, StringComparison.Ordinal))
            {
                _lastSseToken = token;
                _sseClient.UpdateToken(token);
            }
        }

        private void HandleSseEventReceived(MarketSseEvent ev)
        {
            if (ev == null)
                return;

            if (ev.EventId > _lastSseEventId)
                _lastSseEventId = ev.EventId;

            if (Service != null && !string.IsNullOrWhiteSpace(ev.EventType))
            {
                long notifId = ev.NotificationId > 0L ? ev.NotificationId : ev.EventId;
                Service.IngestServerNotification(ev.EventType, ev.PayloadJson, notifId);
            }
        }

        private void HandleSseConnectionStateChanged(bool connected)
        {
            if (!_isInitialized)
                return;

            UpdateNotificationBellBadge();
            HandleExtendedStateChanged();
        }

        private void HandleSsePollFallbackRequested()
        {
            if (!_isInitialized || !IsPanelCurrentlyOpen() || Service == null || !Service.IsOnlineMode)
                return;

            long sinceId = 0L;
            IReadOnlyList<MarketNotificationEntry> list = Service.Notifications;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    MarketNotificationEntry entry = list[i];
                    if (entry != null && entry.Id > sinceId)
                        sinceId = entry.Id;
                }
            }

            Service.RefreshNotifications(sinceId, 30);
        }

        private void HandleMerchantProgressChanged()
        {
            if (!_isInitialized)
                return;

            UpdateMerchantHeaderState();
            if (!IsPanelCurrentlyOpen())
                return;

            if (_activeTab == TabMine)
                UpdateMineKpiStrip();
            if (_missionsOpen)
                RenderMissionsDrawer();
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
            else if (_activeTab == TabAuctions)
                RefreshAuctionsTabView();
            else if (_activeTab == TabOrders)
                RefreshBuyOrdersTabView();

            if (_missionsOpen)
                RenderMissionsDrawer();

            if (_inspectListing != null)
            {
                MarketListing updatedInspect = FindActiveListingById(_inspectListing.Id);
                if (updatedInspect == null || !updatedInspect.IsActive)
                {
                    CloseInspectorPopover();
                }
                else
                {
                    _inspectListing = updatedInspect;
                    PopulateInspectorDetails(ResolveLanguage());
                }
            }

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

            var shellBgArt = new VisualElement { name = "GlobalMarketShellBgArt", pickingMode = PickingMode.Ignore };
            shellBgArt.AddToClassList("gm-shell-bg-art");
            _shell.Add(shellBgArt);

            var shellBgScrim = new VisualElement { name = "GlobalMarketShellBgScrim", pickingMode = PickingMode.Ignore };
            shellBgScrim.AddToClassList("gm-shell-bg-scrim");
            _shell.Add(shellBgScrim);

            var shellFrame = new VisualElement { name = "GlobalMarketShellFrame", pickingMode = PickingMode.Ignore };
            shellFrame.AddToClassList("gm-shell-frame");
            _shell.Add(shellFrame);

            var shellContent = new VisualElement { name = "GlobalMarketShellContent" };
            shellContent.AddToClassList("gm-shell-content");
            _shell.Add(shellContent);

            BuildHeader(shellContent);
            BuildTabBar(shellContent);

            var body = new VisualElement { name = "GlobalMarketBody" };
            body.AddToClassList("gm-body");
            shellContent.Add(body);

            BuildBuyView(body);
            BuildSellView(body);
            BuildMineView(body);

            _auctionsView = CreateTabViewHost("GlobalMarketAuctionsView");
            body.Add(_auctionsView);
            BuildAuctionsTabView(_auctionsView);

            _buyOrdersView = CreateTabViewHost("GlobalMarketBuyOrdersView");
            body.Add(_buyOrdersView);
            BuildBuyOrdersTabView(_buyOrdersView);

            BuildInspectorPopover(_shell);
            BuildQuickBuyPopover(_shell);
            BuildMissionsPopover(_shell);

            _notificationsPopoverHost = new VisualElement
            {
                name = "GlobalMarketNotificationsHost",
                pickingMode = PickingMode.Ignore
            };
            _notificationsPopoverHost.style.position = Position.Absolute;
            _notificationsPopoverHost.style.left = 0f;
            _notificationsPopoverHost.style.top = 0f;
            _notificationsPopoverHost.style.right = 0f;
            _notificationsPopoverHost.style.bottom = 0f;
            _shell.Add(_notificationsPopoverHost);
            BuildNotificationsPopover(_notificationsPopoverHost);

            BuildToastBanner(_shell);
        }

        private static VisualElement CreateTabViewHost(string name)
        {
            var view = new VisualElement { name = name };
            view.style.flexDirection = FlexDirection.Column;
            view.style.alignItems = Align.Stretch;
            view.style.flexGrow = 1f;
            view.style.flexShrink = 1f;
            view.style.minWidth = 0f;
            view.style.minHeight = 0f;
            view.style.width = Length.Percent(100f);
            view.style.display = DisplayStyle.None;
            return view;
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

            // Clickable Merchant Rank XP card opening Missions drawer
            _headerRankCard = new Button(OpenMissionsPopover)
            {
                name = "GlobalMarketRankCard",
                text = string.Empty
            };
            _headerRankCard.AddToClassList("gm-rank-card");
            _headerRankCard.AddToClassList(StyledGuardClass);
            right.Add(_headerRankCard);

            _headerRankEmblem = new VisualElement { name = "GlobalMarketRankEmblem", pickingMode = PickingMode.Ignore };
            _headerRankEmblem.AddToClassList("gm-rank-emblem");
            SetBackgroundIcon(_headerRankEmblem, GlobalMarketGamification.GetRankAssetPath(MerchantRankTier.Bronze));
            _headerRankCard.Add(_headerRankEmblem);

            var rankInfo = new VisualElement { pickingMode = PickingMode.Ignore };
            rankInfo.AddToClassList("gm-rank-info");
            _headerRankCard.Add(rankInfo);

            var rankTop = new VisualElement { pickingMode = PickingMode.Ignore };
            rankTop.AddToClassList("gm-rank-top-row");
            rankInfo.Add(rankTop);

            _headerRankTitleLabel = CreateGuardedLabel(string.Empty, "gm-rank-title", "GlobalMarketRankTitle");
            _headerRankTitleLabel.pickingMode = PickingMode.Ignore;
            rankTop.Add(_headerRankTitleLabel);

            _headerRankStreakPill = CreateGuardedLabel(string.Empty, "gm-rank-streak-pill", "GlobalMarketRankStreak");
            _headerRankStreakPill.pickingMode = PickingMode.Ignore;
            _headerRankStreakPill.style.display = DisplayStyle.None;
            rankTop.Add(_headerRankStreakPill);

            var xpTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            xpTrack.AddToClassList("gm-xp-track");
            _headerXpFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _headerXpFill.AddToClassList("gm-xp-fill");
            xpTrack.Add(_headerXpFill);
            rankInfo.Add(xpTrack);

            _headerXpLabel = CreateGuardedLabel("0 / 150 XP", "gm-xp-label", "GlobalMarketRankXp");
            _headerXpLabel.pickingMode = PickingMode.Ignore;
            rankInfo.Add(_headerXpLabel);

            // Missions button with pending claim badge
            _missionBtn = CreateIconLabelButton(
                "GlobalMarketMissionBtn",
                "gm-mission-btn",
                "gm-btn-icon",
                IconMissionMedal,
                out _missionBtnLabel,
                OpenMissionsPopover);
            _missionBtnBadgeLabel = CreateGuardedLabel("0", "gm-mission-btn-badge", "GlobalMarketMissionBadge");
            _missionBtnBadgeLabel.pickingMode = PickingMode.Ignore;
            _missionBtnBadgeLabel.style.display = DisplayStyle.None;
            _missionBtn.Add(_missionBtnBadgeLabel);
            right.Add(_missionBtn);

            var balanceChip = new VisualElement { name = "GlobalMarketBalanceChip" };
            balanceChip.AddToClassList("gm-balance-chip");
            right.Add(balanceChip);

            var coinIcon = new VisualElement { name = "GlobalMarketCoinIcon", pickingMode = PickingMode.Ignore };
            coinIcon.AddToClassList("gm-balance-icon");
            SetBackgroundIcon(coinIcon, IconCoin);
            balanceChip.Add(coinIcon);

            _balanceValueLabel = CreateGuardedLabel("0 SOB", "gm-balance-value", "GlobalMarketBalanceValue");
            balanceChip.Add(_balanceValueLabel);

            _notifBellBtn = CreateIconButton("GlobalMarketNotifBellBtn", "gm-icon-btn", IconBell, 17f, () =>
            {
                ToggleNotificationsPopover();
            });
            _notifBellBtn.style.position = Position.Relative;
            _notifBellBtn.style.overflow = Overflow.Visible;
            _notifBellBtn.style.marginRight = 6f;

            _notifBellBadge = CreateGuardedLabel("0", "gm-tab-badge", "GlobalMarketNotifBellBadge");
            _notifBellBadge.pickingMode = PickingMode.Ignore;
            _notifBellBadge.style.position = Position.Absolute;
            _notifBellBadge.style.top = -4f;
            _notifBellBadge.style.right = -4f;
            _notifBellBadge.style.marginLeft = 0f;
            _notifBellBadge.style.minWidth = 16f;
            _notifBellBadge.style.height = 16f;
            _notifBellBadge.style.paddingLeft = 4f;
            _notifBellBadge.style.paddingRight = 4f;
            _notifBellBadge.style.display = DisplayStyle.None;
            _notifBellBtn.Add(_notifBellBadge);
            right.Add(_notifBellBtn);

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

            _tabAuctionsBtn = CreateTabButton("GlobalMarketTabAuctions", IconGavel, out _tabAuctionsLabel, () => SwitchTab(TabAuctions));
            bar.Add(_tabAuctionsBtn);

            _tabOrdersBtn = CreateTabButton("GlobalMarketTabOrders", IconOrder, out _tabOrdersLabel, () => SwitchTab(TabOrders));
            bar.Add(_tabOrdersBtn);

            // Right KPI ticker pills
            var kpiRow = new VisualElement { name = "GlobalMarketTabRightKpi" };
            kpiRow.AddToClassList("gm-tab-right-kpi");
            bar.Add(kpiRow);

            var activePill = new VisualElement { name = "GlobalMarketKpiActivePill", pickingMode = PickingMode.Ignore };
            activePill.AddToClassList("gm-kpi-pill");
            var activeIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            activeIcon.AddToClassList("gm-kpi-pill-icon");
            SetBackgroundIcon(activeIcon, IconCatAll);
            activePill.Add(activeIcon);
            _kpiActiveLabel = CreateGuardedLabel("0", "gm-kpi-pill-text", "GlobalMarketKpiActiveText");
            _kpiActiveLabel.pickingMode = PickingMode.Ignore;
            activePill.Add(_kpiActiveLabel);
            kpiRow.Add(activePill);

            _kpiHotDealsBtn = CreateIconLabelButton(
                "GlobalMarketKpiHotPill",
                "gm-kpi-pill",
                "gm-kpi-pill-icon",
                IconDealFlame,
                out _kpiHotDealsLabel,
                () => ToggleHotDealsFilter(forceEnable: false));
            _kpiHotDealsBtn.AddToClassList("gm-kpi-pill--hot");
            _kpiHotDealsLabel.AddToClassList("gm-kpi-pill-text");
            kpiRow.Add(_kpiHotDealsBtn);

            _kpiClaimsBtn = CreateIconLabelButton(
                "GlobalMarketKpiClaimsPill",
                "gm-kpi-pill",
                "gm-kpi-pill-icon",
                IconMailbox,
                out _kpiClaimsLabel,
                () => SwitchTab(TabMine));
            _kpiClaimsBtn.AddToClassList("gm-kpi-pill--claim");
            _kpiClaimsLabel.AddToClassList("gm-kpi-pill-text");
            _kpiClaimsBtn.style.display = DisplayStyle.None;
            kpiRow.Add(_kpiClaimsBtn);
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

            _buyCatRailTitleLabel = CreateGuardedLabel(string.Empty, "gm-cat-rail-title", "GlobalMarketCatRailTitle");
            rail.Add(_buyCatRailTitleLabel);

            _buyCatButtons.Clear();
            _buyCatLabels.Clear();
            _buyCatCounts.Clear();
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

                Label countLbl = CreateGuardedLabel("0", "gm-cat-count", btn.name + "Count");
                countLbl.pickingMode = PickingMode.Ignore;
                btn.Add(countLbl);

                _buyCatButtons[cat] = btn;
                _buyCatLabels[cat] = lbl;
                _buyCatCounts[cat] = countLbl;
                rail.Add(btn);
            }

            var railSpacer = new VisualElement { pickingMode = PickingMode.Ignore };
            railSpacer.style.flexGrow = 1f;
            railSpacer.style.minHeight = 6f;
            rail.Add(railSpacer);

            _buyHotToggleBtn = CreateIconLabelButton(
                "GlobalMarketHotToggleBtn",
                "gm-hot-toggle-btn",
                "gm-btn-icon",
                IconDealFlame,
                out _buyHotToggleLabel,
                () => ToggleHotDealsFilter(forceEnable: false));
            rail.Add(_buyHotToggleBtn);

            // Main column
            var mainCol = new VisualElement { name = "GlobalMarketMainCol" };
            mainCol.AddToClassList("gm-main-col");
            _buyView.Add(mainCol);

            // Featured Spotlight Banner
            _featuredCard = new VisualElement { name = "GlobalMarketFeaturedCard" };
            _featuredCard.AddToClassList("gm-featured-card");
            _featuredCard.style.display = DisplayStyle.None;
            mainCol.Add(_featuredCard);

            var featBg = new VisualElement { pickingMode = PickingMode.Ignore };
            featBg.AddToClassList("gm-featured-bg");
            _featuredCard.Add(featBg);

            var featScrim = new VisualElement { pickingMode = PickingMode.Ignore };
            featScrim.AddToClassList("gm-featured-scrim");
            _featuredCard.Add(featScrim);

            var featFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            featFrame.AddToClassList("gm-featured-frame");
            _featuredCard.Add(featFrame);

            var featContent = new VisualElement { name = "GlobalMarketFeaturedContent" };
            featContent.AddToClassList("gm-featured-content");
            _featuredCard.Add(featContent);

            var featVisual = new VisualElement { pickingMode = PickingMode.Ignore };
            featVisual.AddToClassList("gm-featured-visual");
            _featuredHalo = new VisualElement { name = "GlobalMarketFeaturedHalo", pickingMode = PickingMode.Ignore };
            _featuredHalo.AddToClassList("gm-featured-halo");
            featVisual.Add(_featuredHalo);
            _featuredIcon = new VisualElement { name = "GlobalMarketFeaturedIcon", pickingMode = PickingMode.Ignore };
            _featuredIcon.AddToClassList("gm-featured-icon");
            featVisual.Add(_featuredIcon);
            featContent.Add(featVisual);

            var featInfo = new VisualElement { pickingMode = PickingMode.Ignore };
            featInfo.AddToClassList("gm-featured-info");
            featContent.Add(featInfo);

            var eyebrowRow = new VisualElement { pickingMode = PickingMode.Ignore };
            eyebrowRow.AddToClassList("gm-featured-eyebrow-row");
            var eyebrowIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            eyebrowIcon.AddToClassList("gm-featured-eyebrow-icon");
            SetBackgroundIcon(eyebrowIcon, IconDealFlame);
            eyebrowRow.Add(eyebrowIcon);
            _featuredEyebrowLabel = CreateGuardedLabel(string.Empty, "gm-featured-eyebrow", "GlobalMarketFeaturedEyebrow");
            _featuredEyebrowLabel.pickingMode = PickingMode.Ignore;
            eyebrowRow.Add(_featuredEyebrowLabel);
            _featuredBadgeLabel = CreateGuardedLabel(string.Empty, "gm-quality-chip", "GlobalMarketFeaturedBadge");
            _featuredBadgeLabel.AddToClassList("gm-quality-chip--gold");
            _featuredBadgeLabel.style.marginLeft = 8f;
            _featuredBadgeLabel.style.marginRight = 0f;
            _featuredBadgeLabel.pickingMode = PickingMode.Ignore;
            eyebrowRow.Add(_featuredBadgeLabel);
            _featuredDealBadgeHost = new VisualElement { name = "GlobalMarketFeaturedDealHost", pickingMode = PickingMode.Ignore };
            _featuredDealBadgeHost.style.flexDirection = FlexDirection.Row;
            _featuredDealBadgeHost.style.alignItems = Align.Center;
            eyebrowRow.Add(_featuredDealBadgeHost);
            featInfo.Add(eyebrowRow);

            _featuredTitleLabel = CreateGuardedLabel(string.Empty, "gm-featured-title", "GlobalMarketFeaturedTitle");
            _featuredTitleLabel.pickingMode = PickingMode.Ignore;
            featInfo.Add(_featuredTitleLabel);

            _featuredMetaRow = new VisualElement { name = "GlobalMarketFeaturedMeta", pickingMode = PickingMode.Ignore };
            _featuredMetaRow.AddToClassList("gm-featured-meta");
            featInfo.Add(_featuredMetaRow);

            var featActions = new VisualElement { name = "GlobalMarketFeaturedActions" };
            featActions.AddToClassList("gm-featured-actions");
            featContent.Add(featActions);

            var featPriceRow = new VisualElement { pickingMode = PickingMode.Ignore };
            featPriceRow.AddToClassList("gm-featured-price-row");
            var featCoin = new VisualElement { pickingMode = PickingMode.Ignore };
            featCoin.AddToClassList("gm-price-coin-icon");
            SetBackgroundIcon(featCoin, IconCoin);
            featPriceRow.Add(featCoin);
            _featuredPriceLabel = CreateGuardedLabel(string.Empty, "gm-featured-price", "GlobalMarketFeaturedPrice");
            _featuredPriceLabel.pickingMode = PickingMode.Ignore;
            featPriceRow.Add(_featuredPriceLabel);
            featActions.Add(featPriceRow);

            var featBtnRow = new VisualElement { pickingMode = PickingMode.Ignore };
            featBtnRow.AddToClassList("gm-featured-btn-row");
            _featuredInspectBtn = CreateGuardedButton(string.Empty, "gm-inspect-btn", "GlobalMarketFeaturedInspectBtn", () =>
            {
                if (_featuredListing != null)
                    OpenInspectorForListing(_featuredListing);
            });
            _featuredBuyBtn = CreateGuardedButton(string.Empty, "gm-btn-primary", "GlobalMarketFeaturedBuyBtn", () =>
            {
                if (_featuredListing != null && !IsOwnListing(_featuredListing))
                    OpenQuickBuyPopover(_featuredListing);
            });
            _featuredWishlistHost = new VisualElement { name = "GlobalMarketFeaturedWishlistHost", pickingMode = PickingMode.Position };
            _featuredWishlistHost.style.flexDirection = FlexDirection.Row;
            _featuredWishlistHost.style.alignItems = Align.Center;
            _featuredWishlistHost.style.flexShrink = 0f;
            _featuredWishlistHost.style.marginRight = 6f;
            featBtnRow.Add(_featuredWishlistHost);
            featBtnRow.Add(_featuredInspectBtn);
            featBtnRow.Add(_featuredBuyBtn);
            featActions.Add(featBtnRow);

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
                    _buyPageIndex = 0;
                    UpdateSearchOverlay(_buySearchPlaceholder, _buySearchClearBtn, _buySearchText);
                    RenderBuyListings();
                    _buySearchPending = true;
                    _buySearchDebounceTimer = SearchDebounceSeconds;
                },
                () =>
                {
                    _buySearchField.SetValueWithoutNotify(string.Empty);
                    _buySearchText = string.Empty;
                    _buyPageIndex = 0;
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

            _buyWishlistToggleBtn = CreateIconLabelButton(
                "GlobalMarketWishlistFilterBtn",
                "gm-sell-chip",
                "gm-btn-icon",
                IconStarIdle,
                out _buyWishlistToggleLabel,
                ToggleWishlistFilter,
                out _buyWishlistToggleIcon);
            _buyWishlistToggleBtn.style.marginRight = 6f;
            _buyWishlistToggleBtn.style.marginBottom = 0f;
            _buyWishlistToggleBtn.style.height = 30f;
            _buyWishlistToggleBtn.style.flexShrink = 0f;
            _buyWishlistToggleBtn.style.alignItems = Align.Center;
            _buyWishlistToggleBtn.style.justifyContent = Justify.Center;
            toolbar.Add(_buyWishlistToggleBtn);

            _buySortBtn = CreateIconLabelButton("GlobalMarketSortBtn", "gm-sort-btn", "gm-btn-icon", IconSort, out _buySortLabel, CycleBuySort);
            toolbar.Add(_buySortBtn);

            _buySlotBar = new VisualElement { name = "GlobalMarketSlotBar" };
            _buySlotBar.AddToClassList("gm-slot-bar");
            _buySlotBar.style.display = DisplayStyle.None;
            mainCol.Add(_buySlotBar);

            _buySlotButtons.Clear();
            _buySlotLabels.Clear();
            for (int i = 0; i < AllSlotFilters.Length; i++)
            {
                MarketEquipSlotFilter slotFilter = AllSlotFilters[i];
                Button slotBtn = CreateIconLabelButton(
                    "GlobalMarketSlotBtn_" + GlobalMarketRules.ToServerSlotFilter(slotFilter),
                    "gm-slot-btn",
                    "gm-slot-btn-icon",
                    ResolveSlotFilterIcon(slotFilter),
                    out Label slotLbl,
                    () => SelectBuySlotFilter(slotFilter));
                _buySlotButtons[slotFilter] = slotBtn;
                _buySlotLabels[slotFilter] = slotLbl;
                _buySlotBar.Add(slotBtn);
            }

            var browseColHead = new VisualElement { name = "GlobalMarketBrowseColHead", pickingMode = PickingMode.Ignore };
            browseColHead.AddToClassList("gm-browse-col-head");
            mainCol.Add(browseColHead);

            _buyColItemLabel = CreateGuardedLabel(string.Empty, "gm-browse-col-item", "GlobalMarketColItem");
            _buyColItemLabel.pickingMode = PickingMode.Ignore;
            browseColHead.Add(_buyColItemLabel);

            _buyColQtyLabel = CreateGuardedLabel(string.Empty, "gm-browse-col-qty", "GlobalMarketColQty");
            _buyColQtyLabel.pickingMode = PickingMode.Ignore;
            browseColHead.Add(_buyColQtyLabel);

            _buyColUnitLabel = CreateGuardedLabel(string.Empty, "gm-browse-col-unit", "GlobalMarketColUnit");
            _buyColUnitLabel.pickingMode = PickingMode.Ignore;
            browseColHead.Add(_buyColUnitLabel);

            _buyColTotalLabel = CreateGuardedLabel(string.Empty, "gm-browse-col-total", "GlobalMarketColTotal");
            _buyColTotalLabel.pickingMode = PickingMode.Ignore;
            browseColHead.Add(_buyColTotalLabel);

            var colSpacer = new VisualElement { name = "GlobalMarketColSpacer", pickingMode = PickingMode.Ignore };
            colSpacer.AddToClassList("gm-browse-col-spacer");
            browseColHead.Add(colSpacer);

            _buyListScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketListScroll" };
            _buyListScroll.AddToClassList("gm-list-scroll");
            _buyListScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            mainCol.Add(_buyListScroll);

            _buyPaginationBar = new VisualElement { name = "GlobalMarketPaginationBar" };
            _buyPaginationBar.AddToClassList("gm-pagination-bar");
            mainCol.Add(_buyPaginationBar);

            _buyPageRangeLabel = CreateGuardedLabel(string.Empty, "gm-page-range", "GlobalMarketPageRange");
            _buyPageRangeLabel.pickingMode = PickingMode.Ignore;
            _buyPaginationBar.Add(_buyPageRangeLabel);

            var pageControls = new VisualElement { name = "GlobalMarketPageControls" };
            pageControls.AddToClassList("gm-page-controls");
            _buyPaginationBar.Add(pageControls);

            _buyPagePrevBtn = CreateGuardedButton(string.Empty, "gm-page-btn", "GlobalMarketPagePrevBtn", () => ChangeBuyPage(-1));
            pageControls.Add(_buyPagePrevBtn);

            _buyPageIndicatorLabel = CreateGuardedLabel(string.Empty, "gm-page-indicator", "GlobalMarketPageIndicator");
            _buyPageIndicatorLabel.pickingMode = PickingMode.Ignore;
            pageControls.Add(_buyPageIndicatorLabel);

            _buyPageNextBtn = CreateGuardedButton(string.Empty, "gm-page-btn", "GlobalMarketPageNextBtn", () => ChangeBuyPage(1));
            pageControls.Add(_buyPageNextBtn);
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
            _sellCatChipLabels.Clear();
            for (int i = 0; i < AllCategories.Length; i++)
            {
                MarketCategory cat = AllCategories[i];
                Button chip = CreateIconLabelButton(
                    "GlobalMarketSellChip_" + GlobalMarketRules.ToServerCategory(cat),
                    "gm-sell-chip",
                    "gm-chip-icon",
                    ResolveCategoryIcon(cat),
                    out Label chipLbl,
                    () => SelectSellCategory(cat));
                _sellCatChips[cat] = chip;
                _sellCatChipLabels[cat] = chipLbl;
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

            var sellFormFrame = new VisualElement { name = "GlobalMarketSellFormFrame", pickingMode = PickingMode.Ignore };
            sellFormFrame.AddToClassList("gm-card-frame-overlay");
            formCol.Add(sellFormFrame);

            var formHeader = new VisualElement { name = "GlobalMarketSellFormHeader" };
            formHeader.AddToClassList("gm-section-header");
            formCol.Add(formHeader);

            _sellFormTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GlobalMarketSellFormTitle");
            formHeader.Add(_sellFormTitleLabel);

            _sellEmptyBox = new VisualElement { name = "GlobalMarketSellEmptyBox" };
            _sellEmptyBox.AddToClassList("gm-empty-box");
            var sellEmptyArt = new VisualElement { pickingMode = PickingMode.Ignore };
            sellEmptyArt.AddToClassList("gm-empty-art");
            _sellEmptyBox.Add(sellEmptyArt);
            _sellEmptyTextLabel = CreateGuardedLabel(string.Empty, "gm-empty-text", "GlobalMarketSellEmptyText");
            _sellEmptyBox.Add(_sellEmptyTextLabel);
            _sellEmptyHintLabel = CreateGuardedLabel(string.Empty, "gm-empty-hint", "GlobalMarketSellEmptyHint");
            _sellEmptyBox.Add(_sellEmptyHintLabel);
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

            _sellPreviewHalo = new VisualElement { name = "GlobalMarketSellPreviewHalo", pickingMode = PickingMode.Ignore };
            _sellPreviewHalo.AddToClassList("gm-sell-preview-halo");
            preview.Add(_sellPreviewHalo);

            _sellPreviewIconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            _sellPreviewIconWrap.AddToClassList("gm-listing-icon-wrap");
            _sellPreviewIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            _sellPreviewIcon.AddToClassList("gm-listing-icon");
            _sellPreviewIconWrap.Add(_sellPreviewIcon);
            preview.Add(_sellPreviewIconWrap);

            var previewInfo = new VisualElement { pickingMode = PickingMode.Ignore };
            previewInfo.AddToClassList("gm-listing-info");
            previewInfo.style.marginRight = 8f;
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

            _sellPreviewEquipMetaRow = new VisualElement { name = "GlobalMarketSellEquipMeta", pickingMode = PickingMode.Ignore };
            _sellPreviewEquipMetaRow.AddToClassList("gm-equip-meta-row");
            _sellPreviewEquipMetaRow.style.display = DisplayStyle.None;
            _sellPreviewRarityChip = CreateGuardedLabel(string.Empty, "gm-rarity-chip", "GlobalMarketSellRarity");
            _sellPreviewLevelChip = CreateGuardedLabel(string.Empty, "gm-level-chip", "GlobalMarketSellLevel");
            _sellPreviewSlotChip = CreateGuardedLabel(string.Empty, "gm-level-chip", "GlobalMarketSellSlot");
            _sellPreviewEquippedHint = CreateGuardedLabel(string.Empty, "gm-equipped-hint", "GlobalMarketSellEquippedHint");
            _sellPreviewEquippedHint.style.display = DisplayStyle.None;
            _sellPreviewEquipMetaRow.Add(_sellPreviewRarityChip);
            _sellPreviewEquipMetaRow.Add(_sellPreviewLevelChip);
            _sellPreviewEquipMetaRow.Add(_sellPreviewSlotChip);
            _sellPreviewEquipMetaRow.Add(_sellPreviewEquippedHint);
            previewInfo.Add(_sellPreviewEquipMetaRow);

            _sellPreviewStatsLabel = CreateGuardedLabel(string.Empty, "gm-stat-summary", "GlobalMarketSellStatsSummary");
            _sellPreviewStatsLabel.style.whiteSpace = WhiteSpace.Normal;
            _sellPreviewStatsLabel.style.marginTop = 2f;
            _sellPreviewStatsLabel.style.display = DisplayStyle.None;
            previewInfo.Add(_sellPreviewStatsLabel);

            _sellDualNoteLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketSellDualNote");
            _sellDualNoteLabel.style.color = ColorGold;
            _sellDualNoteLabel.style.marginTop = 3f;
            _sellDualNoteLabel.style.display = DisplayStyle.None;
            previewInfo.Add(_sellDualNoteLabel);

            _sellInspectBtn = CreateGuardedButton(string.Empty, "gm-inspect-btn", "GlobalMarketSellInspectBtn", () =>
            {
                if (_selectedSellEntry != null)
                    OpenInspectorForSellEntry(_selectedSellEntry);
            });
            _sellInspectBtn.style.marginRight = 0f;
            _sellInspectBtn.style.display = DisplayStyle.None;
            preview.Add(_sellInspectBtn);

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

            // Live competitive price meter
            _sellPriceMeterBox = new VisualElement { name = "GlobalMarketSellPriceMeter", pickingMode = PickingMode.Ignore };
            _sellPriceMeterBox.AddToClassList("gm-price-meter");
            _sellPriceMeterBox.style.display = DisplayStyle.None;
            _sellFormBody.Add(_sellPriceMeterBox);

            var meterHead = new VisualElement { pickingMode = PickingMode.Ignore };
            meterHead.AddToClassList("gm-price-meter-header");
            _sellPriceMeterBox.Add(meterHead);

            var meterLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            meterLeft.style.flexDirection = FlexDirection.Row;
            meterLeft.style.alignItems = Align.Center;
            meterLeft.style.flexShrink = 1f;
            meterLeft.style.minWidth = 0f;
            meterHead.Add(meterLeft);

            _sellPriceMeterIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            _sellPriceMeterIcon.AddToClassList("gm-deal-badge-icon");
            SetBackgroundIcon(_sellPriceMeterIcon, IconTrendDown);
            meterLeft.Add(_sellPriceMeterIcon);

            _sellPriceMeterLabel = CreateGuardedLabel(string.Empty, "gm-price-meter-label", "GlobalMarketSellPriceMeterLabel");
            _sellPriceMeterLabel.pickingMode = PickingMode.Ignore;
            meterLeft.Add(_sellPriceMeterLabel);

            var meterTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            meterTrack.AddToClassList("gm-price-meter-track");
            _sellPriceMeterFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _sellPriceMeterFill.AddToClassList("gm-price-meter-fill");
            meterTrack.Add(_sellPriceMeterFill);
            _sellPriceMeterBox.Add(meterTrack);

            _sellChartHost = new VisualElement { name = "GlobalMarketSellChartHost" };
            _sellChartHost.style.flexDirection = FlexDirection.Column;
            _sellChartHost.style.alignItems = Align.Stretch;
            _sellChartHost.style.width = Length.Percent(100f);
            _sellChartHost.style.marginBottom = 8f;
            _sellChartHost.style.flexShrink = 0f;
            _sellFormBody.Add(_sellChartHost);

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

            _sellQty1Btn = CreateGuardedButton("1", "gm-sell-chip", "GlobalMarketSellQty1", () => SetSellQuantity(1));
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
            qtyChipRow.Add(_sellQty1Btn);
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

            _sellPriceMinus10Btn = CreateGuardedButton("-10%", "gm-sell-chip", "GlobalMarketPriceMinus10", () => AdjustSellPricePercent(0.90d));
            _sellPriceMinus1Btn = CreateGuardedButton("-1", "gm-sell-chip", "GlobalMarketPriceMinus1", () => AdjustSellPriceDelta(-1));
            _sellPricePlus1Btn = CreateGuardedButton("+1", "gm-sell-chip", "GlobalMarketPricePlus1", () => AdjustSellPriceDelta(1));
            _sellPricePlus10Btn = CreateGuardedButton("+10%", "gm-sell-chip", "GlobalMarketPricePlus10", () => AdjustSellPricePercent(1.10d));
            priceChipRow.Add(_sellPriceMinus10Btn);
            priceChipRow.Add(_sellPriceMinus1Btn);
            priceChipRow.Add(_sellPricePlus1Btn);
            priceChipRow.Add(_sellPricePlus10Btn);

            // Receipt
            var receipt = new VisualElement { name = "GlobalMarketSellReceipt" };
            receipt.AddToClassList("gm-receipt-box");
            receipt.style.marginBottom = 10f;
            _sellFormBody.Add(receipt);

            receipt.Add(CreateReceiptRow("GlobalMarketSellGross", false, out _sellReceiptGrossTitleLabel, out _sellReceiptGrossValueLabel));
            receipt.Add(CreateReceiptRow("GlobalMarketSellTax", false, out _sellReceiptTaxTitleLabel, out _sellReceiptTaxValueLabel));
            receipt.Add(CreateReceiptRow("GlobalMarketSellNet", true, out _sellReceiptNetTitleLabel, out _sellReceiptNetValueLabel, showTotalCoin: true));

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
            _mineView.style.flexDirection = FlexDirection.Column;
            _mineView.style.alignItems = Align.Stretch;
            _mineView.style.flexGrow = 1f;
            _mineView.style.flexShrink = 1f;
            _mineView.style.minWidth = 0f;
            _mineView.style.minHeight = 0f;
            _mineView.style.width = Length.Percent(100f);
            _mineView.style.display = DisplayStyle.None;
            body.Add(_mineView);

            // Top KPI strip (Volume, Sales, Purchases, Active, Rank/Streak)
            var kpiStrip = new VisualElement { name = "GlobalMarketMineKpiStrip" };
            kpiStrip.AddToClassList("gm-mine-kpi-strip");
            _mineView.Add(kpiStrip);

            kpiStrip.Add(CreateMineKpiCard("GlobalMarketKpiVolume", IconCoin, out _, out _mineKpiVolumeVal, out _mineKpiVolumeLbl));
            kpiStrip.Add(CreateMineKpiCard("GlobalMarketKpiSales", IconTrendUp, out _, out _mineKpiSalesVal, out _mineKpiSalesLbl));
            kpiStrip.Add(CreateMineKpiCard("GlobalMarketKpiPurchases", IconBuyTab, out _, out _mineKpiPurchasesVal, out _mineKpiPurchasesLbl));
            kpiStrip.Add(CreateMineKpiCard("GlobalMarketKpiActive", IconCatAll, out _, out _mineKpiActiveVal, out _mineKpiActiveLbl));
            kpiStrip.Add(CreateMineKpiCard("GlobalMarketKpiRank", GlobalMarketGamification.GetRankAssetPath(MerchantRankTier.Bronze), out _mineKpiRankIcon, out _mineKpiRankVal, out _mineKpiRankLbl));

            var mineCols = new VisualElement { name = "GlobalMarketMineCols" };
            mineCols.AddToClassList("gm-mine-layout");
            _mineView.Add(mineCols);

            // Left column: Active listings
            var leftCol = new VisualElement { name = "GlobalMarketMineListingsCol" };
            leftCol.AddToClassList("gm-mine-col");
            mineCols.Add(leftCol);

            var mineLeftFrame = new VisualElement { name = "GlobalMarketMineListingsFrame", pickingMode = PickingMode.Ignore };
            mineLeftFrame.AddToClassList("gm-card-frame-overlay");
            leftCol.Add(mineLeftFrame);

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
            mineCols.Add(rightCol);

            var mineRightFrame = new VisualElement { name = "GlobalMarketMineRightFrame", pickingMode = PickingMode.Ignore };
            mineRightFrame.AddToClassList("gm-card-frame-overlay");
            rightCol.Add(mineRightFrame);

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

            _mineClaimAllBtn = CreateIconLabelButton("GlobalMarketClaimAllBtn", "gm-claim-all-btn", "gm-btn-icon", IconCheck, out _mineClaimAllLabel, HandleClaimAllMailbox);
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

        private VisualElement CreateMineKpiCard(string name, string iconPath, out VisualElement iconOut, out Label valOut, out Label lblOut)
        {
            var card = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            card.AddToClassList("gm-mine-kpi-card");

            iconOut = new VisualElement { name = name + "Icon", pickingMode = PickingMode.Ignore };
            iconOut.AddToClassList("gm-mine-kpi-icon");
            SetBackgroundIcon(iconOut, iconPath);
            card.Add(iconOut);

            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.AddToClassList("gm-mine-kpi-text");
            card.Add(textCol);

            valOut = CreateGuardedLabel("0", "gm-mine-kpi-value", name + "Val");
            valOut.pickingMode = PickingMode.Ignore;
            lblOut = CreateGuardedLabel(string.Empty, "gm-mine-kpi-label", name + "Lbl");
            lblOut.pickingMode = PickingMode.Ignore;
            textCol.Add(valOut);
            textCol.Add(lblOut);

            return card;
        }

        private void BuildInspectorPopover(VisualElement parent)
        {
            _inspectBackdrop = new VisualElement { name = "GlobalMarketInspectBackdrop" };
            _inspectBackdrop.AddToClassList("gm-inspect-backdrop");
            _inspectBackdrop.style.display = DisplayStyle.None;
            _inspectBackdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _inspectBackdrop)
                    CloseInspectorPopover();
            });
            parent.Add(_inspectBackdrop);

            var card = new VisualElement { name = "GlobalMarketInspectCard" };
            card.AddToClassList("gm-inspect-card");
            _inspectBackdrop.Add(card);

            var inspectFrame = new VisualElement { name = "GlobalMarketInspectFrame", pickingMode = PickingMode.Ignore };
            inspectFrame.AddToClassList("gm-inspect-frame-overlay");
            card.Add(inspectFrame);

            var head = new VisualElement { name = "GlobalMarketInspectHead" };
            head.AddToClassList("gm-quickbuy-head");
            card.Add(head);

            _inspectTitleLabel = CreateGuardedLabel(string.Empty, "gm-quickbuy-title", "GlobalMarketInspectTitle");
            Button closeBtn = CreateIconButton("GlobalMarketInspectClose", "gm-close-btn", IconClose, 14f, CloseInspectorPopover);
            head.Add(_inspectTitleLabel);
            head.Add(closeBtn);

            var body = new VisualElement { name = "GlobalMarketInspectBody" };
            body.AddToClassList("gm-inspect-body");
            card.Add(body);

            // Left column: Obsidian 2D / live 3D preview frame + toggle
            var left = new VisualElement { name = "GlobalMarketInspectLeft" };
            left.AddToClassList("gm-inspect-left");
            body.Add(left);

            _inspectVisualFrame = new VisualElement { name = "GlobalMarketInspectVisualFrame" };
            _inspectVisualFrame.AddToClassList("gm-inspect-visual-frame");
            left.Add(_inspectVisualFrame);

            _inspectPedestalHalo = new VisualElement { name = "GlobalMarketInspectPedestalHalo", pickingMode = PickingMode.Ignore };
            _inspectPedestalHalo.AddToClassList("gm-inspect-pedestal-halo");
            _inspectVisualFrame.Add(_inspectPedestalHalo);

            _inspectVisual2d = new VisualElement { name = "GlobalMarketInspectVisual2D", pickingMode = PickingMode.Ignore };
            _inspectVisual2d.AddToClassList("gm-inspect-visual-2d");
            _inspectVisualFrame.Add(_inspectVisual2d);

            _inspect3dHost = new VisualElement { name = "GlobalMarketInspect3DHost" };
            _inspect3dHost.AddToClassList("gm-inspect-3d-host");
            _inspect3dHost.style.display = DisplayStyle.None;
            _inspectVisualFrame.Add(_inspect3dHost);

            _inspectModeRow = new VisualElement { name = "GlobalMarketInspectModeRow" };
            _inspectModeRow.AddToClassList("gm-inspect-mode-row");
            left.Add(_inspectModeRow);

            _inspectMode2dBtn = CreateGuardedButton(string.Empty, "gm-inspect-mode-btn", "GlobalMarketInspectMode2D", () => SetInspectorViewMode(false));
            _inspectMode3dBtn = CreateGuardedButton(string.Empty, "gm-inspect-mode-btn", "GlobalMarketInspectMode3D", () => SetInspectorViewMode(true));
            _inspectModeRow.Add(_inspectMode2dBtn);
            _inspectModeRow.Add(_inspectMode3dBtn);

            // Right column: metadata chips, stats, passive, live comparison
            var right = new VisualElement { name = "GlobalMarketInspectRight" };
            right.AddToClassList("gm-inspect-right");
            body.Add(right);

            var rightScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketInspectScroll" };
            rightScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            rightScroll.style.flexGrow = 1f;
            rightScroll.style.flexShrink = 1f;
            rightScroll.style.minHeight = 0f;
            right.Add(rightScroll);

            _inspectNameLabel = CreateGuardedLabel(string.Empty, "gm-listing-name", "GlobalMarketInspectName");
            _inspectNameLabel.style.fontSize = 17f;
            _inspectNameLabel.style.whiteSpace = WhiteSpace.Normal;
            _inspectNameLabel.style.marginBottom = 4f;
            rightScroll.Add(_inspectNameLabel);

            _inspectChipsRow = new VisualElement { name = "GlobalMarketInspectChips" };
            _inspectChipsRow.AddToClassList("gm-equip-meta-row");
            _inspectChipsRow.style.marginBottom = 6f;
            rightScroll.Add(_inspectChipsRow);

            _inspectListingMetaLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketInspectListingMeta");
            _inspectListingMetaLabel.style.color = ColorGold;
            _inspectListingMetaLabel.style.marginTop = 0f;
            _inspectListingMetaLabel.style.marginBottom = 8f;
            _inspectListingMetaLabel.style.whiteSpace = WhiteSpace.Normal;
            _inspectListingMetaLabel.style.display = DisplayStyle.None;
            rightScroll.Add(_inspectListingMetaLabel);

            _inspectStatsBox = new VisualElement { name = "GlobalMarketInspectStatsBox" };
            _inspectStatsBox.AddToClassList("gm-inspect-stats-box");
            rightScroll.Add(_inspectStatsBox);

            _inspectStatsTitleLabel = CreateGuardedLabel(string.Empty, "gm-sell-field-label", "GlobalMarketInspectStatsTitle");
            _inspectStatsTitleLabel.style.marginTop = 0f;
            _inspectStatsTitleLabel.style.marginBottom = 6f;
            _inspectStatsBox.Add(_inspectStatsTitleLabel);

            _inspectStatsList = new VisualElement { name = "GlobalMarketInspectStatsList" };
            _inspectStatsList.style.flexDirection = FlexDirection.Column;
            _inspectStatsList.style.alignItems = Align.Stretch;
            _inspectStatsBox.Add(_inspectStatsList);

            _inspectPassiveLabel = CreateGuardedLabel(string.Empty, "gm-inspect-passive", "GlobalMarketInspectPassive");
            _inspectPassiveLabel.style.display = DisplayStyle.None;
            rightScroll.Add(_inspectPassiveLabel);

            _inspectCompareBox = new VisualElement { name = "GlobalMarketInspectCompareBox" };
            _inspectCompareBox.AddToClassList("gm-inspect-compare-box");
            _inspectCompareBox.style.display = DisplayStyle.None;
            rightScroll.Add(_inspectCompareBox);

            _inspectCompareTitleLabel = CreateGuardedLabel(string.Empty, "gm-sell-field-label", "GlobalMarketInspectCompareTitle");
            _inspectCompareTitleLabel.style.marginTop = 0f;
            _inspectCompareTitleLabel.style.marginBottom = 3f;
            _inspectCompareBox.Add(_inspectCompareTitleLabel);

            _inspectCompareEquippedLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketInspectCompareEquipped");
            _inspectCompareEquippedLabel.style.marginTop = 0f;
            _inspectCompareEquippedLabel.style.marginBottom = 6f;
            _inspectCompareEquippedLabel.style.color = ColorMuted;
            _inspectCompareEquippedLabel.style.whiteSpace = WhiteSpace.Normal;
            _inspectCompareBox.Add(_inspectCompareEquippedLabel);

            _inspectVerdictLabel = CreateGuardedLabel(string.Empty, "gm-inspect-verdict", "GlobalMarketInspectVerdict");
            _inspectCompareBox.Add(_inspectVerdictLabel);

            _inspectCompareLines = new VisualElement { name = "GlobalMarketInspectCompareLines" };
            _inspectCompareLines.style.flexDirection = FlexDirection.Column;
            _inspectCompareLines.style.alignItems = Align.Stretch;
            _inspectCompareBox.Add(_inspectCompareLines);

            _inspectorChartHost = new VisualElement { name = "GlobalMarketInspectorChartHost" };
            _inspectorChartHost.style.flexDirection = FlexDirection.Column;
            _inspectorChartHost.style.alignItems = Align.Stretch;
            _inspectorChartHost.style.width = Length.Percent(100f);
            _inspectorChartHost.style.marginTop = 8f;
            _inspectorChartHost.style.flexShrink = 0f;
            rightScroll.Add(_inspectorChartHost);

            // Footer action buttons
            var actions = new VisualElement { name = "GlobalMarketInspectActions" };
            actions.AddToClassList("gm-inspect-actions");
            card.Add(actions);

            _inspectWishlistHost = new VisualElement { name = "GlobalMarketInspectWishlistHost", pickingMode = PickingMode.Position };
            _inspectWishlistHost.style.flexDirection = FlexDirection.Row;
            _inspectWishlistHost.style.alignItems = Align.Center;
            _inspectWishlistHost.style.flexShrink = 0f;
            _inspectWishlistHost.style.marginRight = StyleKeyword.Auto;
            actions.Add(_inspectWishlistHost);

            _inspectCloseActionBtn = CreateGuardedButton(string.Empty, "gm-btn-secondary", "GlobalMarketInspectCloseBtn", CloseInspectorPopover);
            actions.Add(_inspectCloseActionBtn);

            _inspectBuyBtn = CreateGuardedButton(string.Empty, "gm-btn-primary", "GlobalMarketInspectBuyBtn", HandleInspectorBuyClick);
            _inspectBuyBtn.style.marginLeft = 10f;
            _inspectBuyBtn.style.display = DisplayStyle.None;
            actions.Add(_inspectBuyBtn);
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

            var qbFrame = new VisualElement { name = "GlobalMarketQuickBuyFrame", pickingMode = PickingMode.Ignore };
            qbFrame.AddToClassList("gm-quickbuy-frame-overlay");
            card.Add(qbFrame);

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
            _quickBuyQty1Btn = CreateGuardedButton("1", "gm-qty-btn", "GlobalMarketQbOne", () => SetQuickBuyQty(1));
            _quickBuyQty10Btn = CreateGuardedButton("10", "gm-qty-btn", "GlobalMarketQbTen", () => SetQuickBuyQty(10));
            controls.Add(_quickBuyQty1Btn);
            controls.Add(_quickBuyQty10Btn);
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

            receipt.Add(CreateReceiptRow("GlobalMarketQbTotal", true, out _quickBuyTotalTitleLabel, out _quickBuyTotalValueLabel, showTotalCoin: true));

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

        private void BuildMissionsPopover(VisualElement parent)
        {
            _missionsBackdrop = new VisualElement { name = "GlobalMarketMissionsBackdrop" };
            _missionsBackdrop.AddToClassList("gm-missions-backdrop");
            _missionsBackdrop.style.display = DisplayStyle.None;
            _missionsBackdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _missionsBackdrop)
                    CloseMissionsPopover();
            });
            parent.Add(_missionsBackdrop);

            var card = new VisualElement { name = "GlobalMarketMissionsCard" };
            card.AddToClassList("gm-missions-card");
            _missionsBackdrop.Add(card);

            var frame = new VisualElement { name = "GlobalMarketMissionsFrame", pickingMode = PickingMode.Ignore };
            frame.AddToClassList("gm-missions-frame");
            card.Add(frame);

            var content = new VisualElement { name = "GlobalMarketMissionsContent" };
            content.AddToClassList("gm-missions-content");
            card.Add(content);

            var head = new VisualElement { name = "GlobalMarketMissionsHead" };
            head.AddToClassList("gm-quickbuy-head");
            content.Add(head);

            _missionsTitleLabel = CreateGuardedLabel(string.Empty, "gm-quickbuy-title", "GlobalMarketMissionsTitle");
            Button closeBtn = CreateIconButton("GlobalMarketMissionsClose", "gm-close-btn", IconClose, 14f, CloseMissionsPopover);
            head.Add(_missionsTitleLabel);
            head.Add(closeBtn);

            // Hero rank card
            var hero = new VisualElement { name = "GlobalMarketMissionsHero" };
            hero.AddToClassList("gm-missions-hero");
            content.Add(hero);

            _missionsHeroEmblem = new VisualElement { name = "GlobalMarketMissionsHeroEmblem", pickingMode = PickingMode.Ignore };
            _missionsHeroEmblem.AddToClassList("gm-missions-hero-emblem");
            hero.Add(_missionsHeroEmblem);

            var heroInfo = new VisualElement { name = "GlobalMarketMissionsHeroInfo", pickingMode = PickingMode.Ignore };
            heroInfo.AddToClassList("gm-missions-hero-info");
            hero.Add(heroInfo);

            var heroTopRow = new VisualElement { pickingMode = PickingMode.Ignore };
            heroTopRow.AddToClassList("gm-rank-top-row");
            _missionsHeroRankLabel = CreateGuardedLabel(string.Empty, "gm-missions-hero-title", "GlobalMarketMissionsHeroRank");
            _missionsHeroStreakPill = CreateGuardedLabel(string.Empty, "gm-rank-streak-pill", "GlobalMarketMissionsHeroStreak");
            _missionsHeroStreakPill.style.display = DisplayStyle.None;
            heroTopRow.Add(_missionsHeroRankLabel);
            heroTopRow.Add(_missionsHeroStreakPill);
            heroInfo.Add(heroTopRow);

            _missionsHeroSubLabel = CreateGuardedLabel(string.Empty, "gm-missions-hero-sub", "GlobalMarketMissionsHeroSub");
            heroInfo.Add(_missionsHeroSubLabel);

            var xpRow = new VisualElement { pickingMode = PickingMode.Ignore };
            xpRow.AddToClassList("gm-missions-xp-row");
            var xpTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            xpTrack.AddToClassList("gm-xp-track");
            xpTrack.style.flexGrow = 1f;
            xpTrack.style.flexShrink = 1f;
            _missionsHeroXpFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _missionsHeroXpFill.AddToClassList("gm-xp-fill");
            xpTrack.Add(_missionsHeroXpFill);
            xpRow.Add(xpTrack);

            _missionsHeroXpLabel = CreateGuardedLabel(string.Empty, "gm-xp-label", "GlobalMarketMissionsHeroXp");
            _missionsHeroXpLabel.style.marginTop = 0f;
            _missionsHeroXpLabel.style.marginLeft = 10f;
            _missionsHeroXpLabel.style.flexShrink = 0f;
            xpRow.Add(_missionsHeroXpLabel);
            heroInfo.Add(xpRow);

            // 5-Tier Rank progression track
            _missionsTrackTitleLabel = CreateGuardedLabel(string.Empty, "gm-sell-field-label", "GlobalMarketMissionsTrackTitle");
            _missionsTrackTitleLabel.style.marginTop = 0f;
            _missionsTrackTitleLabel.style.marginBottom = 5f;
            content.Add(_missionsTrackTitleLabel);

            _missionsRankTrackRow = new VisualElement { name = "GlobalMarketRankTrackRow" };
            _missionsRankTrackRow.AddToClassList("gm-rank-track-row");
            content.Add(_missionsRankTrackRow);

            // Daily missions list
            _missionsListScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketMissionsList" };
            _missionsListScroll.AddToClassList("gm-missions-list");
            _missionsListScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            content.Add(_missionsListScroll);

            // Note footer
            _missionsNoteLabel = CreateGuardedLabel(string.Empty, "gm-missions-note", "GlobalMarketMissionsNote");
            content.Add(_missionsNoteLabel);
        }

        private void OpenMissionsPopover()
        {
            if (_missionsBackdrop == null)
                return;

            CloseInspectorPopover();
            CloseQuickBuyPopover();
            _missionsOpen = true;
            RenderMissionsDrawer();
            _missionsBackdrop.style.display = DisplayStyle.Flex;
            _missionsBackdrop.BringToFront();
        }

        private void CloseMissionsPopover()
        {
            _missionsOpen = false;
            if (_missionsBackdrop != null)
                _missionsBackdrop.style.display = DisplayStyle.None;
        }

        private void RenderMissionsDrawer()
        {
            if (Service == null || _missionsListScroll == null || _missionsRankTrackRow == null)
                return;

            GameLanguage lang = ResolveLanguage();
            MerchantProfile profile = Service.MerchantProfile;

            if (profile != null)
            {
                if (_missionsHeroEmblem != null)
                    SetBackgroundIcon(_missionsHeroEmblem, GlobalMarketGamification.GetRankAssetPath(profile.Tier));
                if (_missionsHeroRankLabel != null)
                    _missionsHeroRankLabel.text = GlobalMarketLocalization.RankLabel(lang, profile.Tier).ToUpperInvariant();
                if (_missionsHeroStreakPill != null)
                {
                    bool hasStreak = profile.StreakDays > 0;
                    _missionsHeroStreakPill.style.display = hasStreak ? DisplayStyle.Flex : DisplayStyle.None;
                    if (hasStreak)
                        _missionsHeroStreakPill.text = GlobalMarketLocalization.FormatLang(lang, "market.rank.streak_fmt", "{0}d seq.", "{0}d streak", profile.StreakDays);
                }
                if (_missionsHeroXpFill != null)
                    _missionsHeroXpFill.style.width = Length.Percent(Mathf.Clamp01(profile.Progress01) * 100f);
                if (_missionsHeroXpLabel != null)
                {
                    _missionsHeroXpLabel.text = profile.IsMaxTier
                        ? GlobalMarketLocalization.FormatLang(lang, "market.rank.xp_max_fmt", "{0} XP MAX", "{0} XP MAX", profile.Xp)
                        : GlobalMarketLocalization.FormatLang(lang, "market.rank.xp_fmt", "{0} / {1} XP", "{0} / {1} XP", profile.Xp, profile.NextTierXp);
                }
            }

            // Rank track stops (Bronze -> Sovereign)
            _missionsRankTrackRow.Clear();
            MerchantRankTier currentTier = profile != null ? profile.Tier : MerchantRankTier.Bronze;
            for (int t = 0; t <= (int)MerchantRankTier.Sovereign; t++)
            {
                var tier = (MerchantRankTier)t;
                var stop = new VisualElement { name = "GmRankStop_" + tier, pickingMode = PickingMode.Ignore };
                stop.AddToClassList("gm-rank-stop");
                if (t <= (int)currentTier)
                    stop.AddToClassList("gm-rank-stop--reached");
                if (tier == currentTier)
                    stop.AddToClassList("gm-rank-stop--current");

                var emblem = new VisualElement { pickingMode = PickingMode.Ignore };
                emblem.AddToClassList("gm-rank-stop-icon");
                SetBackgroundIcon(emblem, GlobalMarketGamification.GetRankAssetPath(tier));
                stop.Add(emblem);

                Label lbl = CreateGuardedLabel(GlobalMarketLocalization.RankLabel(lang, tier), "gm-rank-stop-label", stop.name + "_Lbl");
                lbl.pickingMode = PickingMode.Ignore;
                stop.Add(lbl);

                _missionsRankTrackRow.Add(stop);
            }

            // 3 Daily Missions
            _missionsListScroll.Clear();
            List<MarketDailyMissionSnapshot> missions = Service.DailyMissions;
            if (missions == null || missions.Count == 0)
            {
                _missionsListScroll.Add(CreateEmptyBox(
                    GlobalMarketLocalization.Get(lang, "market.mission.in_progress", "Em andamento", "In progress")));
                return;
            }

            for (int i = 0; i < missions.Count; i++)
            {
                MarketDailyMissionSnapshot m = missions[i];
                if (m == null)
                    continue;

                var row = new VisualElement { name = "GmMission_" + m.Id };
                row.AddToClassList("gm-mission-row");
                if (m.Claimed)
                    row.AddToClassList("gm-mission-row--claimed");
                else if (m.Completed)
                    row.AddToClassList("gm-mission-row--done");

                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("gm-mission-icon");
                SetBackgroundIcon(icon, m.Claimed ? IconCheck : IconMissionMedal);
                row.Add(icon);

                var mBody = new VisualElement { pickingMode = PickingMode.Ignore };
                mBody.AddToClassList("gm-mission-body");
                row.Add(mBody);

                Label titleLbl = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, m.TitleKey, m.Id, m.Id),
                    "gm-mission-title",
                    row.name + "_Title");
                titleLbl.pickingMode = PickingMode.Ignore;
                mBody.Add(titleLbl);

                Label descLbl = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, m.DescKey, string.Empty, string.Empty),
                    "gm-mission-desc",
                    row.name + "_Desc");
                descLbl.pickingMode = PickingMode.Ignore;
                mBody.Add(descLbl);

                var barTrack = new VisualElement { pickingMode = PickingMode.Ignore };
                barTrack.AddToClassList("gm-mission-bar-track");
                var barFill = new VisualElement { pickingMode = PickingMode.Ignore };
                barFill.AddToClassList("gm-mission-bar-fill");
                barFill.style.width = Length.Percent(Mathf.Clamp01(m.Progress01) * 100f);
                barTrack.Add(barFill);
                mBody.Add(barTrack);

                var metaRow = new VisualElement { pickingMode = PickingMode.Ignore };
                metaRow.AddToClassList("gm-mission-meta-row");
                string progText = GlobalMarketLocalization.FormatLang(lang, "market.mission.progress_fmt", "{0} / {1}", "{0} / {1}", m.Progress, m.Target);
                Label progLbl = CreateGuardedLabel(progText, "gm-subtitle", row.name + "_Prog");
                progLbl.style.marginTop = 0f;
                progLbl.style.fontSize = 10f;
                progLbl.pickingMode = PickingMode.Ignore;
                metaRow.Add(progLbl);
                mBody.Add(metaRow);

                var rewardCol = new VisualElement();
                rewardCol.AddToClassList("gm-mission-reward-col");
                row.Add(rewardCol);

                string xpText = GlobalMarketLocalization.FormatLang(lang, "market.mission.reward_xp_fmt", "+{0} XP", "+{0} XP", m.RewardXp);
                Label xpPill = CreateGuardedLabel(xpText, "gm-mission-xp-pill", row.name + "_Xp");
                xpPill.pickingMode = PickingMode.Ignore;
                rewardCol.Add(xpPill);

                string missionId = m.Id;
                string btnLabel = m.Claimed
                    ? GlobalMarketLocalization.Get(lang, "market.mission.claimed", "Concluida", "Completed").ToUpperInvariant()
                    : (m.Completed
                        ? GlobalMarketLocalization.Get(lang, "market.mission.claim", "Resgatar XP", "Claim XP").ToUpperInvariant()
                        : GlobalMarketLocalization.Get(lang, "market.mission.in_progress", "Em andamento", "In progress").ToUpperInvariant());

                Button claimBtn = CreateGuardedButton(
                    btnLabel,
                    "gm-mission-claim-btn",
                    row.name + "_ClaimBtn",
                    () =>
                    {
                        if (Service != null && Service.ClaimDailyMission(missionId))
                        {
                            UpdateMerchantHeaderState();
                            RenderMissionsDrawer();
                        }
                    });
                claimBtn.SetEnabled(m.Completed && !m.Claimed);
                rewardCol.Add(claimBtn);

                _missionsListScroll.Add(row);
            }
        }

        private void BuildToastBanner(VisualElement parent)
        {
            _toastRoot = new VisualElement { name = "GlobalMarketToast", pickingMode = PickingMode.Ignore };
            _toastRoot.AddToClassList("gm-toast");
            _toastRoot.style.display = DisplayStyle.None;

            var row = new VisualElement { name = "GlobalMarketToastRow", pickingMode = PickingMode.Ignore };
            row.AddToClassList("gm-toast-row");
            _toastRoot.Add(row);

            _toastIcon = new VisualElement { name = "GlobalMarketToastIcon", pickingMode = PickingMode.Ignore };
            _toastIcon.AddToClassList("gm-toast-icon");
            SetBackgroundIcon(_toastIcon, IconCheck);
            row.Add(_toastIcon);

            _toastLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketToastLabel");
            _toastLabel.pickingMode = PickingMode.Ignore;
            _toastLabel.style.marginTop = 0f;
            _toastLabel.style.whiteSpace = WhiteSpace.Normal;
            _toastLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _toastLabel.style.fontSize = 12f;
            _toastLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(_toastLabel);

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

            CloseInspectorPopover();
            CloseQuickBuyPopover();
            CloseMissionsPopover();
            CloseNotificationsPopover();
            _activeTab = next;
            UpdateTabVisuals();
            RenderActiveTab();

            if (_activeTab == TabBuy)
                RequestBuyListingsRefresh();
            else if (_activeTab == TabMine)
                Service?.RefreshMyMarket();
            else if (_activeTab == TabAuctions)
                Service?.RefreshAuctions();
            else if (_activeTab == TabOrders)
                Service?.RefreshBuyOrders();
        }

        private void RenderActiveTab()
        {
            if (_buyView != null) _buyView.style.display = _activeTab == TabBuy ? DisplayStyle.Flex : DisplayStyle.None;
            if (_sellView != null) _sellView.style.display = _activeTab == TabSell ? DisplayStyle.Flex : DisplayStyle.None;
            if (_mineView != null) _mineView.style.display = _activeTab == TabMine ? DisplayStyle.Flex : DisplayStyle.None;
            if (_auctionsView != null) _auctionsView.style.display = _activeTab == TabAuctions ? DisplayStyle.Flex : DisplayStyle.None;
            if (_buyOrdersView != null) _buyOrdersView.style.display = _activeTab == TabOrders ? DisplayStyle.Flex : DisplayStyle.None;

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
            else if (_activeTab == TabMine)
            {
                RenderMyMarketTab();
            }
            else if (_activeTab == TabAuctions)
            {
                RefreshAuctionsTabView();
            }
            else
            {
                RefreshBuyOrdersTabView();
            }
        }

        private void UpdateTabVisuals()
        {
            SetClassEnabled(_tabBuyBtn, "gm-tab-btn--active", _activeTab == TabBuy);
            SetClassEnabled(_tabBuyBtn, "gm-tab-btn--plate", _activeTab == TabBuy);
            SetClassEnabled(_tabSellBtn, "gm-tab-btn--active", _activeTab == TabSell);
            SetClassEnabled(_tabSellBtn, "gm-tab-btn--plate", _activeTab == TabSell);
            SetClassEnabled(_tabMineBtn, "gm-tab-btn--active", _activeTab == TabMine);
            SetClassEnabled(_tabMineBtn, "gm-tab-btn--plate", _activeTab == TabMine);
            SetClassEnabled(_tabAuctionsBtn, "gm-tab-btn--active", _activeTab == TabAuctions);
            SetClassEnabled(_tabAuctionsBtn, "gm-tab-btn--plate", _activeTab == TabAuctions);
            SetClassEnabled(_tabOrdersBtn, "gm-tab-btn--active", _activeTab == TabOrders);
            SetClassEnabled(_tabOrdersBtn, "gm-tab-btn--plate", _activeTab == TabOrders);
        }

        private void UpdateHeaderState()
        {
            int balance = GetCurrentSobBalance();
            bool online = Service != null && Service.IsOnlineMode;
            bool publicReadOnline = Service != null && Service.IsPublicReadOnline;
            int pending = Service != null ? Math.Max(0, Service.PendingClaimCount) : 0;

            _lastBalance = balance;
            _lastOnlineMode = online;
            _lastPublicReadOnline = publicReadOnline;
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
                GameLanguage lang = ResolveLanguage();
                _statusPillLabel.text = online
                    ? GlobalMarketLocalization.Get(lang, "market.status.online", "ONLINE", "ONLINE")
                    : GlobalMarketLocalization.Get(lang, "market.status.local", "LOCAL", "LOCAL");
                SetClassEnabled(_statusPillLabel, "gm-status-pill--online", online);
                SetClassEnabled(_statusPillLabel, "gm-status-pill--local", !online);
                if (online)
                {
                    _statusPillLabel.tooltip = string.Empty;
                }
                else if (publicReadOnline)
                {
                    string onlineWord = GlobalMarketLocalization.Get(lang, "market.status.online", "ONLINE", "ONLINE");
                    string authNote = GlobalMarketLocalization.Get(
                        lang,
                        "market.err.auth_required",
                        "Faca login para negociar online.",
                        "Sign in to trade online.");
                    _statusPillLabel.tooltip = onlineWord + ": " + authNote;
                }
                else
                {
                    _statusPillLabel.tooltip = GlobalMarketLocalization.Get(
                        lang,
                        "market.msg.offline_mode",
                        "Operando em modo de mercado local simulado.",
                        "Running in local simulated market mode.");
                }
            }

            if (_tabMineBadgeLabel != null)
            {
                _tabMineBadgeLabel.text = pending.ToString(CultureInfo.InvariantCulture);
                _tabMineBadgeLabel.style.display = pending > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            UpdateNotificationBellBadge();
            UpdateMerchantHeaderState();
            UpdateTabKpiTicker();
            UpdateSellSlotsLabel();
        }

        private void UpdateNotificationBellBadge()
        {
            int unread = Service != null ? Math.Max(0, Service.UnreadNotificationCount) : 0;
            _lastUnreadNotifCount = unread;

            if (_notifBellBadge != null)
            {
                _notifBellBadge.text = unread > 99 ? "99+" : unread.ToString(CultureInfo.InvariantCulture);
                _notifBellBadge.style.display = unread > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            RefreshNotificationsBadge();
        }

        private void UpdateMerchantHeaderState()
        {
            if (Service == null)
                return;

            GameLanguage lang = ResolveLanguage();
            MerchantProfile profile = Service.MerchantProfile;
            int pendingClaims = Math.Max(0, Service.PendingMissionClaimCount);
            _lastMissionPendingCount = pendingClaims;

            if (profile != null)
            {
                if (_headerRankEmblem != null)
                    SetBackgroundIcon(_headerRankEmblem, GlobalMarketGamification.GetRankAssetPath(profile.Tier));
                if (_headerRankTitleLabel != null)
                    _headerRankTitleLabel.text = GlobalMarketLocalization.RankLabel(lang, profile.Tier);
                if (_headerRankStreakPill != null)
                {
                    bool hasStreak = profile.StreakDays > 0;
                    _headerRankStreakPill.style.display = hasStreak ? DisplayStyle.Flex : DisplayStyle.None;
                    if (hasStreak)
                        _headerRankStreakPill.text = GlobalMarketLocalization.FormatLang(lang, "market.rank.streak_fmt", "{0}d seq.", "{0}d streak", profile.StreakDays);
                }
                if (_headerXpFill != null)
                    _headerXpFill.style.width = Length.Percent(Mathf.Clamp01(profile.Progress01) * 100f);
                if (_headerXpLabel != null)
                {
                    _headerXpLabel.text = profile.IsMaxTier
                        ? GlobalMarketLocalization.FormatLang(lang, "market.rank.xp_max_fmt", "{0} XP MAX", "{0} XP MAX", profile.Xp)
                        : GlobalMarketLocalization.FormatLang(lang, "market.rank.xp_fmt", "{0} / {1} XP", "{0} / {1} XP", profile.Xp, profile.NextTierXp);
                }
            }

            if (_missionBtnBadgeLabel != null)
            {
                _missionBtnBadgeLabel.style.display = pendingClaims > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                _missionBtnBadgeLabel.text = pendingClaims.ToString(CultureInfo.InvariantCulture);
            }
        }

        private void UpdateTabKpiTicker()
        {
            GameLanguage lang = ResolveLanguage();
            int activeListings = Service != null ? Math.Max(0, Service.TotalActiveCount) : 0;
            int hotDeals = Service != null ? Math.Max(0, Service.GlobalHotDealsCount) : 0;
            int pending = Service != null ? Math.Max(0, Service.PendingClaimCount) : 0;

            if (_kpiActiveLabel != null)
                _kpiActiveLabel.text = activeListings.ToString("N0", CultureInfo.InvariantCulture) + " " + GlobalMarketLocalization.Get(lang, "market.kpi.active", "ATIVOS", "ACTIVE").ToUpperInvariant();

            if (_kpiHotDealsLabel != null)
                _kpiHotDealsLabel.text = hotDeals.ToString("N0", CultureInfo.InvariantCulture) + " " + GlobalMarketLocalization.Get(lang, "market.kpi.deals", "OFERTAS", "HOT DEALS").ToUpperInvariant();

            if (_kpiClaimsBtn != null)
                _kpiClaimsBtn.style.display = pending > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (_kpiClaimsLabel != null)
                _kpiClaimsLabel.text = pending.ToString("N0", CultureInfo.InvariantCulture) + " " + GlobalMarketLocalization.Get(lang, "market.kpi.claims", "RESGATES", "CLAIMS").ToUpperInvariant();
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
        // Tab 1: Buy Listings, Slot Sub-Filter, Inspector & Quick-Buy Popover
        // --------------------------------------------------------------------

        private void SelectBuyCategory(MarketCategory cat)
        {
            if (_buyCategory == cat)
                return;

            _buyCategory = cat;
            _buyPageIndex = 0;
            if (_buyCategory != MarketCategory.Equipment)
                _buySlotFilter = MarketEquipSlotFilter.All;

            UpdateBuyCategoryVisuals();
            UpdateBuySlotFilterVisuals();
            RenderBuyListings();
            RequestBuyListingsRefresh();
        }

        private void SelectBuySlotFilter(MarketEquipSlotFilter slotFilter)
        {
            if (_buySlotFilter == slotFilter)
                return;

            _buySlotFilter = slotFilter;
            _buyPageIndex = 0;
            UpdateBuySlotFilterVisuals();
            RenderBuyListings();
            RequestBuyListingsRefresh();
        }

        private void ToggleHotDealsFilter(bool forceEnable = false)
        {
            _buyPageIndex = 0;
            if (_activeTab != TabBuy)
            {
                _hotDealsOnly = true;
                UpdateBuyCategoryVisuals();
                SwitchTab(TabBuy);
                return;
            }

            _hotDealsOnly = forceEnable ? true : !_hotDealsOnly;
            UpdateBuyCategoryVisuals();
            RenderBuyListings();
            RequestBuyListingsRefresh();
        }

        private void ToggleWishlistFilter()
        {
            _buyPageIndex = 0;
            if (_activeTab != TabBuy)
            {
                _wishlistOnly = true;
                UpdateWishlistFilterVisual();
                SwitchTab(TabBuy);
                return;
            }

            _wishlistOnly = !_wishlistOnly;
            UpdateWishlistFilterVisual();
            RenderBuyListings();
        }

        private void UpdateWishlistFilterVisual()
        {
            SetClassEnabled(_buyWishlistToggleBtn, "gm-sell-chip--active", _wishlistOnly);
            if (_buyWishlistToggleIcon != null)
                SetBackgroundIcon(_buyWishlistToggleIcon, _wishlistOnly ? IconStarActive : IconStarIdle);
            if (_buyWishlistToggleLabel != null)
                _buyWishlistToggleLabel.style.color = _wishlistOnly ? ColorGold : ColorMuted;
        }

        private void ClearBuyFilters()
        {
            _buyCategory = MarketCategory.All;
            _buySlotFilter = MarketEquipSlotFilter.All;
            _hotDealsOnly = false;
            _wishlistOnly = false;
            _buySearchText = string.Empty;
            _buySearchPending = false;
            _buyPageIndex = 0;
            if (_buySearchField != null)
                _buySearchField.SetValueWithoutNotify(string.Empty);
            UpdateSearchOverlay(_buySearchPlaceholder, _buySearchClearBtn, _buySearchText);
            UpdateBuyCategoryVisuals();
            UpdateBuySlotFilterVisuals();
            UpdateWishlistFilterVisual();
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

            _buyPageIndex = 0;
            UpdateBuySortButtonVisual();
            RenderBuyListings();
            RequestBuyListingsRefresh();
        }

        private void ChangeBuyPage(int delta)
        {
            if (Service == null)
                return;

            if (delta < 0 && _buyPageIndex <= 0)
                return;
            if (delta > 0 && !Service.HasMorePages)
                return;

            int nextPage = Math.Max(0, _buyPageIndex + delta);
            if (nextPage == _buyPageIndex)
                return;

            _buyPageIndex = nextPage;
            if (_buyListScroll != null)
                _buyListScroll.scrollOffset = Vector2.zero;
            RequestBuyListingsRefresh();
            UpdateBuyPaginationUi(Service.Listings != null ? Service.Listings.Count : 0, ResolveLanguage());
        }

        private void UpdateBuyPaginationUi(int shownCount, GameLanguage lang)
        {
            if (_buyPaginationBar == null)
                return;

            int totalMatching = Service != null ? Math.Max(0, Service.TotalMatchingCount) : 0;
            if (shownCount > 0)
            {
                int minTotal = (_buyPageIndex * BuyPageSize) + shownCount;
                if (totalMatching < minTotal)
                    totalMatching = minTotal;
            }

            int currentPage = Math.Max(1, _buyPageIndex + 1);
            int totalPages = totalMatching > 0 ? ((totalMatching - 1) / BuyPageSize) + 1 : 1;
            if (currentPage > totalPages)
                totalPages = currentPage;

            int start = shownCount > 0 ? (_buyPageIndex * BuyPageSize) + 1 : 0;
            int end = shownCount > 0 ? (_buyPageIndex * BuyPageSize) + shownCount : 0;
            bool hasMore = Service != null && Service.HasMorePages;

            if (_buyPageRangeLabel != null)
            {
                _buyPageRangeLabel.text = GlobalMarketLocalization.FormatLang(
                    lang,
                    "market.page.range_fmt",
                    "{0}-{1} de {2}",
                    "{0}-{1} of {2}",
                    start,
                    end,
                    totalMatching);
            }

            if (_buyPageIndicatorLabel != null)
            {
                _buyPageIndicatorLabel.text = GlobalMarketLocalization.FormatLang(
                    lang,
                    "market.page.indicator_fmt",
                    "Pagina {0} / {1}",
                    "Page {0} / {1}",
                    currentPage,
                    totalPages);
            }

            if (_buyPagePrevBtn != null)
                _buyPagePrevBtn.SetEnabled(_buyPageIndex > 0);
            if (_buyPageNextBtn != null)
                _buyPageNextBtn.SetEnabled(hasMore);
        }

        private void UpdateBuyCategoryVisuals()
        {
            foreach (var kv in _buyCatButtons)
                SetClassEnabled(kv.Value, "gm-cat-btn--active", kv.Key == _buyCategory);

            SetClassEnabled(_buyHotToggleBtn, "gm-hot-toggle-btn--active", _hotDealsOnly);

            if (_buySlotBar != null)
                _buySlotBar.style.display = _buyCategory == MarketCategory.Equipment ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void UpdateBuySlotFilterVisuals()
        {
            foreach (var kv in _buySlotButtons)
                SetClassEnabled(kv.Value, "gm-slot-btn--active", kv.Key == _buySlotFilter);
        }

        private void UpdateBuySortButtonVisual()
        {
            if (_buySortLabel == null)
                return;
            _buySortLabel.text = GlobalMarketLocalization.GetSortLabel(_buySort, ResolveLanguage());
            SetClassEnabled(_buySortBtn, "gm-sort-btn--active", true);
        }

        private void RequestBuyListingsRefresh()
        {
            if (Service == null)
                return;

            if (_buyPageIndex < 0)
                _buyPageIndex = 0;

            var query = new MarketFilterQuery
            {
                Category = _buyCategory,
                SlotFilter = _buyCategory == MarketCategory.Equipment ? _buySlotFilter : MarketEquipSlotFilter.All,
                Search = _buySearchText,
                Sort = _buySort,
                HotDealsOnly = _hotDealsOnly,
                Limit = BuyPageSize,
                Offset = _buyPageIndex * BuyPageSize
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
            Service.RefreshAuctions();
            Service.RefreshBuyOrders();
            Service.RefreshWishlist();
            Service.RefreshNotifications(0L, 30);
        }

        private void RenderBuyListings()
        {
            if (_buyListScroll == null)
                return;

            _buyListScroll.Clear();

            IReadOnlyList<MarketListing> source = Service != null ? Service.Listings : null;
            GameLanguage lang = ResolveLanguage();

            UpdateBuyCategoryCounts();
            UpdateTabKpiTicker();
            RenderFeaturedBanner(source, lang);

            MarketEquipSlotFilter activeSlot = _buyCategory == MarketCategory.Equipment
                ? _buySlotFilter
                : MarketEquipSlotFilter.All;

            // Trust server-paged (online/public read) or service-paged (local) listings directly without re-slicing.
            var activeRows = new List<MarketListing>(source != null ? source.Count : 0);
            if (source != null)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    MarketListing candidate = source[i];
                    if (candidate != null && candidate.IsActive)
                        activeRows.Add(candidate);
                }
            }

            if (_wishlistOnly)
                FilterBuyListingsByWishlist(activeRows);

            if (!_wishlistOnly && activeRows.Count == 0 && _buyPageIndex > 0 && Service != null && !Service.IsBusy)
            {
                int totalForBackstep = Math.Max(0, Service.TotalMatchingCount);
                if (totalForBackstep > 0)
                {
                    int maxPage = Math.Max(0, (totalForBackstep - 1) / BuyPageSize);
                    _buyPageIndex = Math.Min(_buyPageIndex - 1, maxPage);
                    RequestBuyListingsRefresh();
                    return;
                }
                _buyPageIndex = 0;
            }

            int totalMatching = (!_wishlistOnly && Service != null) ? Math.Max(0, Service.TotalMatchingCount) : activeRows.Count;
            if (_buyActiveCountLabel != null)
            {
                _buyActiveCountLabel.text = GlobalMarketLocalization.FormatLang(
                    lang,
                    "market.browse.active_count_fmt",
                    "{0:N0} anuncios ativos",
                    "{0:N0} active listings",
                    totalMatching);
            }

            UpdateBuyPaginationUi(activeRows.Count, lang);

            if (activeRows.Count == 0)
            {
                bool hasFilter = _buyCategory != MarketCategory.All
                                 || activeSlot != MarketEquipSlotFilter.All
                                 || _hotDealsOnly
                                 || _wishlistOnly
                                 || !string.IsNullOrWhiteSpace(_buySearchText);
                string emptyMsg = hasFilter
                    ? GlobalMarketLocalization.Get(lang, "market.empty.listings_filtered", "Nenhum anuncio corresponde ao filtro.", "No listings match this filter.")
                    : GlobalMarketLocalization.Get(lang, "market.empty.listings", "Nenhum anuncio ativo no momento.", "No active listings right now.");
                string emptyHint = GlobalMarketLocalization.Get(lang, "market.empty.hint_browse", "Tente limpar a busca ou trocar de categoria.", "Try clearing search or switching categories.");
                string ctaLabel = hasFilter
                    ? GlobalMarketLocalization.Get(lang, "market.ui.clear_filters", "Limpar Filtros", "Clear Filters").ToUpperInvariant()
                    : null;
                Action ctaAction = hasFilter ? (Action)ClearBuyFilters : null;
                _buyListScroll.Add(CreateEmptyBox(emptyMsg, emptyHint, ctaLabel, ctaAction));
                return;
            }

            for (int i = 0; i < activeRows.Count; i++)
            {
                MarketListing listing = activeRows[i];
                MarketDealEvaluation deal = Service != null ? Service.EvaluateListingDeal(listing, source) : null;
                _buyListScroll.Add(CreateBuyListingRow(listing, deal, lang));
            }
        }

        private void UpdateBuyCategoryCounts()
        {
            if (_buyCatCounts.Count == 0)
                return;

            foreach (var kv in _buyCatCounts)
            {
                int c = Service != null ? Math.Max(0, Service.GetCategoryCount(kv.Key)) : 0;
                if (kv.Value != null)
                    kv.Value.text = c.ToString(CultureInfo.InvariantCulture);
            }
        }

        private void RenderFeaturedBanner(IReadOnlyList<MarketListing> source, GameLanguage lang)
        {
            if (_featuredCard == null)
                return;

            bool showContext = _hotDealsOnly || (string.IsNullOrWhiteSpace(_buySearchText) && _buyCategory == MarketCategory.All);
            if (!showContext || Service == null)
            {
                _featuredListing = null;
                _featuredCard.style.display = DisplayStyle.None;
                return;
            }

            MarketListing listing = Service.GlobalFeaturedListing;
            MarketDealEvaluation deal = null;
            if (listing != null && listing.IsActive)
            {
                int globalAvg = Service.GlobalFeaturedAvgPrice;
                deal = globalAvg > 0
                    ? GlobalMarketGamification.EvaluateDeal(listing.UnitPriceSob, globalAvg)
                    : Service.EvaluateListingDeal(listing, source);
            }
            else if (Service.TotalActiveCount > 0)
            {
                FeaturedListingResult fallback = Service.SelectFeaturedListing(source);
                if (fallback != null && fallback.Listing != null && fallback.Listing.IsActive)
                {
                    listing = fallback.Listing;
                    deal = fallback.Deal;
                }
            }

            if (listing == null || !listing.IsActive)
            {
                _featuredListing = null;
                _featuredCard.style.display = DisplayStyle.None;
                return;
            }

            _featuredListing = listing;
            _featuredCard.style.display = DisplayStyle.Flex;

            ItemDefinition def = ItemCatalog.Get(listing.ItemId);
            bool isEquipment = IsEquipmentItem(def) || !string.IsNullOrEmpty(listing.EquipSlot);
            ItemQuality quality = listing.QualityEnum;
            string qMod = GetQualityModifier(quality);

            if (_featuredHalo != null)
            {
                Color haloTint = isEquipment
                    ? ResolveRarityAccentColor(ResolveEquipmentRarity(def, listing.RarityTier))
                    : ResolveQualityAccentColor(quality);
                _featuredHalo.style.unityBackgroundImageTintColor = haloTint;
            }

            if (_featuredIcon != null)
                SetBackgroundIcon(_featuredIcon, ResolveItemIconPath(listing.ItemId));

            if (_featuredEyebrowLabel != null)
                _featuredEyebrowLabel.text = GlobalMarketLocalization.Get(lang, "market.featured.title", "OFERTA EM DESTAQUE", "SPOTLIGHT OFFER").ToUpperInvariant();

            if (_featuredBadgeLabel != null)
                _featuredBadgeLabel.text = GlobalMarketLocalization.Get(lang, "market.featured.badge", "DESTAQUE", "FEATURED").ToUpperInvariant();

            if (_featuredDealBadgeHost != null)
            {
                _featuredDealBadgeHost.Clear();
                if (deal != null && deal.Signal != MarketDealSignal.None)
                {
                    VisualElement badge = CreateDealBadge(deal, lang, includeSignalLabel: true, "GmFeaturedDealBadge");
                    if (badge != null)
                    {
                        badge.style.marginLeft = 8f;
                        badge.style.marginRight = 0f;
                        _featuredDealBadgeHost.Add(badge);
                    }
                }
            }

            if (_featuredTitleLabel != null)
            {
                _featuredTitleLabel.text = ResolveListingItemName(listing);
                ApplyQualityNameClass(_featuredTitleLabel, qMod);
            }

            if (_featuredMetaRow != null)
            {
                _featuredMetaRow.Clear();

                Label qChip = CreateGuardedLabel(GlobalMarketLocalization.GetQualityLabel(quality, lang), "gm-quality-chip", "GmFeaturedQuality");
                qChip.AddToClassList("gm-quality-chip--" + qMod);
                qChip.pickingMode = PickingMode.Ignore;
                _featuredMetaRow.Add(qChip);

                string sellerFmt = GlobalMarketLocalization.FormatLang(
                    lang,
                    "market.browse.seller_fmt",
                    "Vendedor: {0}",
                    "Seller: {0}",
                    ResolveSellerDisplayName(listing, lang));
                Label sellerLbl = CreateGuardedLabel(sellerFmt, "gm-subtitle", "GmFeaturedSeller");
                sellerLbl.style.marginTop = 0f;
                sellerLbl.style.marginRight = 6f;
                sellerLbl.pickingMode = PickingMode.Ignore;
                _featuredMetaRow.Add(sellerLbl);

                if (isEquipment)
                {
                    EquipmentRarityTier rarity = ResolveEquipmentRarity(def, listing.RarityTier);
                    _featuredMetaRow.Add(CreateRarityChip(rarity, lang, "GmFeaturedRarity"));

                    int reqLv = def != null && def.RequiredLevel > 0 ? def.RequiredLevel : listing.RequiredLevel;
                    if (reqLv > 0)
                        _featuredMetaRow.Add(CreateEquipMetaChip(FormatLevelLabel(lang, reqLv), "GmFeaturedLevel"));

                    EquipmentSlot slot = ResolveEquipmentSlot(def, listing.EquipSlot);
                    if (slot != EquipmentSlot.None)
                        _featuredMetaRow.Add(CreateSlotMetaChip(ResolveSlotLabel(lang, slot), lang, "GmFeaturedSlot"));
                }

                if (deal != null && deal.ReferencePriceSob > 0)
                {
                    string avgText = GlobalMarketLocalization.FormatLang(
                        lang,
                        "market.featured.avg_fmt",
                        "Media {0} SOB",
                        "Avg {0} SOB",
                        deal.ReferencePriceSob);
                    Label avgLbl = CreateGuardedLabel(avgText, "gm-featured-avg", "GmFeaturedAvg");
                    avgLbl.pickingMode = PickingMode.Ignore;
                    _featuredMetaRow.Add(avgLbl);
                }
            }

            if (_featuredPriceLabel != null)
                _featuredPriceLabel.text = FormatSob(listing.UnitPriceSob);

            if (_featuredWishlistHost != null)
            {
                _featuredWishlistHost.Clear();
                AttachWishlistStarControl(_featuredWishlistHost, listing.ItemId, ResolveListingItemName(listing), listing.UnitPriceSob, compact: true);
            }

            if (_featuredInspectBtn != null)
            {
                bool canInspect = isEquipment && def != null;
                _featuredInspectBtn.style.display = canInspect ? DisplayStyle.Flex : DisplayStyle.None;
                _featuredInspectBtn.text = ResolveShortInspectButtonText(lang);
            }

            if (_featuredBuyBtn != null)
            {
                bool own = IsOwnListing(listing);
                _featuredBuyBtn.text = own
                    ? GlobalMarketLocalization.Get(lang, "market.browse.own_tag", "Seu", "Yours").ToUpperInvariant()
                    : GlobalMarketLocalization.Get(lang, "market.browse.btn_buy", "Comprar", "Buy").ToUpperInvariant();
                _featuredBuyBtn.SetEnabled(!own && listing.IsActive);
            }
        }

        private VisualElement CreateBuyListingRow(MarketListing listing, MarketDealEvaluation deal, GameLanguage lang)
        {
            var row = new VisualElement { name = "GmListing_" + listing.Id };
            row.AddToClassList("gm-listing-row");
            if (deal != null && deal.Signal == MarketDealSignal.HotDeal)
                row.AddToClassList("gm-listing-row--hot");

            ItemDefinition def = ItemCatalog.Get(listing.ItemId);
            bool isEquipment = IsEquipmentItem(def) || !string.IsNullOrEmpty(listing.EquipSlot);
            ItemQuality quality = listing.QualityEnum;
            string qMod = GetQualityModifier(quality);

            var stripe = new VisualElement { pickingMode = PickingMode.Ignore };
            stripe.AddToClassList("gm-rarity-stripe");
            stripe.style.backgroundColor = isEquipment
                ? ResolveRarityAccentColor(ResolveEquipmentRarity(def, listing.RarityTier))
                : ResolveQualityAccentColor(quality);
            row.Add(stripe);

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

            if (deal != null && (deal.Signal == MarketDealSignal.HotDeal
                || deal.Signal == MarketDealSignal.GoodPrice
                || deal.Signal == MarketDealSignal.Above))
            {
                VisualElement dealBadge = CreateDealBadge(deal, lang, includeSignalLabel: false, row.name + "_Deal");
                if (dealBadge != null)
                    meta.Add(dealBadge);
            }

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

            if (isEquipment)
            {
                EquipmentRarityTier rarity = ResolveEquipmentRarity(def, listing.RarityTier);
                EquipmentSlot slot = ResolveEquipmentSlot(def, listing.EquipSlot);
                int reqLv = def != null && def.RequiredLevel > 0 ? def.RequiredLevel : listing.RequiredLevel;
                string compactStats = def != null ? GlobalMarketRules.FormatCompactEquipmentStats(def) : string.Empty;

                var equipMeta = new VisualElement { name = row.name + "_EquipMeta", pickingMode = PickingMode.Ignore };
                equipMeta.AddToClassList("gm-equip-meta-row");
                info.Add(equipMeta);

                equipMeta.Add(CreateRarityChip(rarity, lang, row.name + "_Rarity"));

                if (reqLv > 0)
                    equipMeta.Add(CreateEquipMetaChip(FormatLevelLabel(lang, reqLv), row.name + "_Level"));

                if (slot != EquipmentSlot.None)
                    equipMeta.Add(CreateSlotMetaChip(ResolveSlotLabel(lang, slot), lang, row.name + "_Slot"));

                if (!string.IsNullOrEmpty(compactStats))
                {
                    Label statsLbl = CreateGuardedLabel(compactStats, "gm-stat-summary", row.name + "_Stats");
                    statsLbl.pickingMode = PickingMode.Ignore;
                    equipMeta.Add(statsLbl);
                }
            }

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

            var unitRow = new VisualElement { pickingMode = PickingMode.Ignore };
            unitRow.AddToClassList("gm-price-row");
            var unitCoin = new VisualElement { pickingMode = PickingMode.Ignore };
            unitCoin.AddToClassList("gm-price-coin-icon");
            SetBackgroundIcon(unitCoin, IconCoin);
            unitRow.Add(unitCoin);

            string unitText = GlobalMarketLocalization.FormatLang(
                lang,
                "market.browse.unit_fmt",
                "{0:N0} SOB/u",
                "{0:N0} SOB/u",
                listing.UnitPriceSob);
            Label unitLbl = CreateGuardedLabel(unitText, "gm-listing-unit", row.name + "_Unit");
            unitLbl.pickingMode = PickingMode.Ignore;
            unitRow.Add(unitLbl);
            priceCol.Add(unitRow);

            string totalText = GlobalMarketLocalization.FormatLang(
                lang,
                "market.browse.total_fmt",
                "{0:N0} SOB",
                "{0:N0} SOB",
                listing.TotalPriceSob);
            Label totalLbl = CreateGuardedLabel(totalText, "gm-listing-total", row.name + "_Total");
            totalLbl.pickingMode = PickingMode.Ignore;
            priceCol.Add(totalLbl);

            MarketListing captured = listing;
            if (isEquipment && def != null)
            {
                string inspectText = ResolveShortInspectButtonText(lang);
                Button inspectBtn = CreateGuardedButton(
                    inspectText,
                    "gm-inspect-btn",
                    row.name + "_InspectBtn",
                    () => OpenInspectorForListing(captured));
                row.Add(inspectBtn);

                row.RegisterCallback<ClickEvent>(evt =>
                {
                    if (IsClickInsideButton(evt.target as VisualElement, row))
                        return;
                    OpenInspectorForListing(captured);
                });
            }

            bool own = IsOwnListing(listing);
            string btnText = own
                ? GlobalMarketLocalization.Get(lang, "market.browse.own_tag", "Seu", "Yours").ToUpperInvariant()
                : GlobalMarketLocalization.Get(lang, "market.browse.btn_buy", "Comprar", "Buy").ToUpperInvariant();

            var wishHost = new VisualElement { name = row.name + "_WishHost", pickingMode = PickingMode.Position };
            wishHost.style.flexDirection = FlexDirection.Row;
            wishHost.style.alignItems = Align.Center;
            wishHost.style.flexShrink = 0f;
            wishHost.style.marginRight = 6f;
            AttachWishlistStarControl(wishHost, listing.ItemId, ResolveListingItemName(listing), listing.UnitPriceSob, compact: true);
            row.Add(wishHost);

            Button buyBtn = CreateGuardedButton(btnText, "gm-buy-btn", row.name + "_BuyBtn", () =>
            {
                if (!own)
                    OpenQuickBuyPopover(captured);
            });
            buyBtn.SetEnabled(!own && listing.IsActive);
            row.Add(buyBtn);

            return row;
        }

        private void OpenInspectorForListing(MarketListing listing)
        {
            if (listing == null)
                return;

            ItemDefinition def = ItemCatalog.Get(listing.ItemId);
            if (def == null)
                return;

            OpenInspectorInternal(def, listing, listing.QualityEnum, fromSell: false);
        }

        private void OpenInspectorForSellEntry(SellableItemEntry entry)
        {
            if (entry == null || entry.Definition == null)
                return;

            OpenInspectorInternal(entry.Definition, null, entry.Quality, fromSell: true);
        }

        private void OpenInspectorInternal(ItemDefinition def, MarketListing listing, ItemQuality quality, bool fromSell)
        {
            if (def == null || _inspectBackdrop == null)
                return;

            ReleaseInspector3DStage();

            _inspectDef = def;
            _inspectListing = listing;
            _inspectQuality = quality;
            _inspectFromSell = fromSell;
            _inspect3dEligible = Item3DModelResolver.IsEligibleForUi3DPreview(def);
            _inspect3dMode = false;

            SetBackgroundIcon(_inspectVisual2d, def.GetThumbnailResourcePath());
            if (_inspectPedestalHalo != null)
                _inspectPedestalHalo.style.unityBackgroundImageTintColor = ResolveRarityAccentColor(def.RarityTier);
            if (_inspectModeRow != null)
                _inspectModeRow.style.display = _inspect3dEligible ? DisplayStyle.Flex : DisplayStyle.None;

            _inspectPriceStats = null;
            ApplyInspectorViewModeVisuals();
            PopulateInspectorDetails(ResolveLanguage());

            _inspectBackdrop.style.display = DisplayStyle.Flex;
            _inspectBackdrop.BringToFront();

            int inspectReqId = ++_inspectStatsRequestId;
            string inspectItemId = def.Id;
            Service?.GetItemPriceStats(inspectItemId, stats =>
            {
                if (inspectReqId != _inspectStatsRequestId || _inspectDef == null)
                    return;
                if (!string.Equals(_inspectDef.Id, inspectItemId, StringComparison.OrdinalIgnoreCase))
                    return;

                _inspectPriceStats = stats;
                RenderPriceHistoryChart(_inspectorChartHost, inspectItemId, stats);
            });
        }

        private void CloseInspectorPopover()
        {
            ReleaseInspector3DStage();
            _inspectStatsRequestId++;
            _inspectPriceStats = null;
            _inspectDef = null;
            _inspectListing = null;
            _inspectFromSell = false;
            _inspect3dMode = false;
            _inspect3dEligible = false;

            if (_inspectorChartHost != null)
                _inspectorChartHost.Clear();
            if (_inspectWishlistHost != null)
                _inspectWishlistHost.Clear();

            if (_inspectBackdrop != null)
                _inspectBackdrop.style.display = DisplayStyle.None;
        }

        private void SetInspectorViewMode(bool enable3d)
        {
            if (_inspectDef == null)
                return;

            if (!enable3d || !_inspect3dEligible)
            {
                ReleaseInspector3DStage();
                _inspect3dMode = false;
                ApplyInspectorViewModeVisuals();
                return;
            }

            if (_inspect3dMode && _inspect3dHost != null && _inspect3dHost.childCount > 0)
                return;

            ReleaseInspector3DStage();
            var opts = Item3DViewportOptions.CreateDefault(
                Inspector3DOwnerKey,
                ResolveRarityAccentColor(_inspectDef.RarityTier));
            opts.Interactive = true;
            opts.ShowCompactToolbar = true;
            opts.ShowBadge = true;
            opts.ShowStudioBackdrop = true;
            opts.LightingPreset = Item3DLightingPreset.StudioNeutral;
            opts.InitialZoomMultiplier = 0.78f;

            Item3DInspectionStage.UiHolderContext = null;
            VisualElement viewport = Item3DViewportFactory.TryCreateInteractive3DViewport(_inspectDef, opts);
            if (viewport != null && _inspect3dHost != null)
            {
                _inspect3dHost.Add(viewport);
                _inspect3dMode = true;
            }
            else
            {
                _inspect3dEligible = false;
                _inspect3dMode = false;
                if (_inspectModeRow != null)
                    _inspectModeRow.style.display = DisplayStyle.None;
            }

            ApplyInspectorViewModeVisuals();
        }

        private void ApplyInspectorViewModeVisuals()
        {
            if (_inspectPedestalHalo != null)
                _inspectPedestalHalo.style.display = _inspect3dMode ? DisplayStyle.None : DisplayStyle.Flex;
            if (_inspectVisual2d != null)
                _inspectVisual2d.style.display = _inspect3dMode ? DisplayStyle.None : DisplayStyle.Flex;
            if (_inspect3dHost != null)
                _inspect3dHost.style.display = _inspect3dMode ? DisplayStyle.Flex : DisplayStyle.None;

            SetClassEnabled(_inspectMode2dBtn, "gm-inspect-mode-btn--active", !_inspect3dMode);
            SetClassEnabled(_inspectMode3dBtn, "gm-inspect-mode-btn--active", _inspect3dMode);
            if (_inspectMode3dBtn != null)
                _inspectMode3dBtn.SetEnabled(_inspect3dEligible);
        }

        private void ReleaseInspector3DStage()
        {
            if (_inspect3dHost != null)
                _inspect3dHost.Clear();
            Item3DInspectionStage.ReleaseOwnerIfExists(Inspector3DOwnerKey);
        }

        private void PopulateInspectorDetails(GameLanguage lang)
        {
            ItemDefinition def = _inspectDef;
            if (def == null)
                return;

            string qMod = GetQualityModifier(_inspectQuality);
            if (_inspectTitleLabel != null)
                _inspectTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.equip.inspect", "Inspecionar", "Inspect").ToUpperInvariant();
            if (_inspectMode2dBtn != null)
                _inspectMode2dBtn.text = GlobalMarketLocalization.Get(lang, "market.equip.view_2d", "2D", "2D");
            if (_inspectMode3dBtn != null)
                _inspectMode3dBtn.text = GlobalMarketLocalization.Get(lang, "market.equip.view_3d", "3D", "3D");
            if (_inspectCloseActionBtn != null)
                _inspectCloseActionBtn.text = GlobalMarketLocalization.Get(lang, "market.btn.close", "Fechar", "Close").ToUpperInvariant();

            if (_inspectNameLabel != null)
            {
                _inspectNameLabel.text = !string.IsNullOrWhiteSpace(def.Name) ? def.Name : def.Id;
                ApplyQualityNameClass(_inspectNameLabel, qMod);
            }

            if (_inspectChipsRow != null)
            {
                _inspectChipsRow.Clear();
                _inspectChipsRow.Add(CreateRarityChip(def.RarityTier, lang, "GmInspectRarity"));

                Label qChip = CreateGuardedLabel(
                    GlobalMarketLocalization.GetQualityLabel(_inspectQuality, lang),
                    "gm-quality-chip",
                    "GmInspectQuality");
                qChip.AddToClassList("gm-quality-chip--" + qMod);
                qChip.style.marginRight = 6f;
                qChip.style.marginBottom = 2f;
                _inspectChipsRow.Add(qChip);

                if (def.EquipSlot != EquipmentSlot.None)
                    _inspectChipsRow.Add(CreateSlotMetaChip(ResolveSlotLabel(lang, def.EquipSlot), lang, "GmInspectSlot"));

                if (def.RequiredLevel > 0)
                    _inspectChipsRow.Add(CreateEquipMetaChip(FormatLevelLabel(lang, def.RequiredLevel), "GmInspectLevel"));

                if (def.Weight > 0f && !def.IsHistorical && !HistoricalItemRules.IsPet(def))
                {
                    string wtText = GlobalMarketLocalization.FormatLang(
                        lang,
                        "market.equip.weight_fmt",
                        "{0:0.#} kg",
                        "{0:0.#} kg",
                        def.Weight);
                    _inspectChipsRow.Add(CreateEquipMetaChip(wtText, "GmInspectWeight"));
                }

                if (def.IsTwoHanded)
                {
                    _inspectChipsRow.Add(CreateEquipMetaChip(
                        GlobalMarketLocalization.Get(lang, "market.equip.two_handed", "Duas Maos", "Two-Handed"),
                        "GmInspectTwoHanded"));
                }

                if (def.GemSlots > 0)
                {
                    string sockText = GlobalMarketLocalization.FormatLang(
                        lang,
                        "market.equip.sockets_fmt",
                        "{0} engastes",
                        "{0} sockets",
                        def.GemSlots);
                    _inspectChipsRow.Add(CreateEquipMetaChip(sockText, "GmInspectSockets"));
                }

                if (_inspectFromSell && IsEquippedOnHero(ResolveActiveHero(), def.Id))
                    _inspectChipsRow.Add(CreateEquippedHintChip(lang, "GmInspectEquippedHint"));
            }

            if (_inspectListingMetaLabel != null)
            {
                if (_inspectListing != null)
                {
                    string seller = ResolveSellerDisplayName(_inspectListing, lang);
                    string sellerFmt = GlobalMarketLocalization.FormatLang(
                        lang,
                        "market.browse.seller_fmt",
                        "Vendedor: {0}",
                        "Seller: {0}",
                        seller);
                    string stockFmt = GlobalMarketLocalization.FormatLang(
                        lang,
                        "market.browse.stock_fmt",
                        "x{0:N0}",
                        "x{0:N0}",
                        _inspectListing.RemainingQty);
                    _inspectListingMetaLabel.text = sellerFmt + "  |  " + stockFmt + "  |  " + FormatSob(_inspectListing.UnitPriceSob);
                    _inspectListingMetaLabel.style.display = DisplayStyle.Flex;
                }
                else
                {
                    _inspectListingMetaLabel.style.display = DisplayStyle.None;
                }
            }

            PopulateInspectorStats(def, lang);
            PopulateInspectorPassive(def, lang);
            PopulateInspectorComparison(def, lang);

            if (_inspectWishlistHost != null)
            {
                _inspectWishlistHost.Clear();
                int refPrice = _inspectListing != null ? _inspectListing.UnitPriceSob : 0;
                string displayName = !string.IsNullOrWhiteSpace(def.Name) ? def.Name : def.Id;
                AttachWishlistStarControl(_inspectWishlistHost, def.Id, displayName, refPrice, compact: false);
            }

            RenderPriceHistoryChart(_inspectorChartHost, def.Id, _inspectPriceStats);

            if (_inspectBuyBtn != null)
            {
                if (_inspectListing != null)
                {
                    bool own = IsOwnListing(_inspectListing);
                    string ctaText = own
                        ? GlobalMarketLocalization.Get(lang, "market.browse.own_tag", "Seu", "Yours").ToUpperInvariant()
                        : GlobalMarketLocalization.Get(lang, "market.equip.buy_selected", "Comprar Item", "Buy Item").ToUpperInvariant();
                    _inspectBuyBtn.text = ctaText;
                    _inspectBuyBtn.SetEnabled(!own && _inspectListing.IsActive);
                    _inspectBuyBtn.style.display = DisplayStyle.Flex;
                }
                else
                {
                    _inspectBuyBtn.style.display = DisplayStyle.None;
                }
            }
        }

        private void PopulateInspectorStats(ItemDefinition def, GameLanguage lang)
        {
            if (_inspectStatsList == null || _inspectStatsTitleLabel == null)
                return;

            _inspectStatsTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.cat.equipment", "Equipamentos", "Equipment").ToUpperInvariant();
            _inspectStatsList.Clear();

            int holderLevel = ResolveActiveHero()?.Level ?? UniqueWeaponScalingSystem.MaxCharacterLevel;
            int added = 0;
            added += TryAddInspectIntStat(lang, "market.stat.atk", "ATK", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusAtk, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.mag", "MAG", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMag, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.def", "DEF", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDef, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.mdef", "MDEF", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMDef, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.hp", "HP", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxHp, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.mp", "MP", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxMp, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.str", "STR", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusStr, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.int", "INT", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusInt, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.dex", "DEX", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDex, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.sta", "STA", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusSta, holderLevel));
            added += TryAddInspectIntStat(lang, "market.stat.spd", "SPD", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusSpeed, holderLevel));

            added += TryAddInspectPctStat(lang, "market.stat.crit", "CRIT", UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusCritChance, holderLevel));
            added += TryAddInspectPctStat(lang, "market.stat.hit", "HIT", UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusHitChance, holderLevel));
            added += TryAddInspectPctRaw("VEL.ATQ", UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusAttackSpeedPercent, holderLevel));
            added += TryAddInspectPctRaw("RES.ELEM", UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusElementalResistPercent, holderLevel));
            added += TryAddInspectPctRaw("RES.DEB", UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusDebuffResistPercent, holderLevel));
            added += TryAddInspectIntRaw("RNG", def.BonusRange);
            added += TryAddInspectIntRaw("JMP", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusJump, holderLevel));

            if (def.Category == ItemCategory.ShipPart)
            {
                added += TryAddInspectFloatRaw("SHIELD", def.ShipShieldBonus, string.Empty);
                added += TryAddInspectFloatRaw("WARP", def.ShipWarpSpeedBonus, " m/s");
                added += TryAddInspectFloatRaw("HULL REG", def.ShipHullRegenPerSec, "/s");
                added += TryAddInspectFloatRaw("EN REG", def.ShipEnergyRegenPerSec, "/s");
                added += TryAddInspectFloatRaw("ENERGY", def.ShipMaxEnergyBonus, string.Empty);
            }

            if (added == 0)
            {
                Label empty = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, "market.equip.no_stats", "Sem bonus de atributos", "No attribute bonuses"),
                    "gm-inspect-stat-line",
                    "GmInspectNoStats");
                empty.style.color = ColorMuted;
                _inspectStatsList.Add(empty);
            }
        }

        private int TryAddInspectIntStat(GameLanguage lang, string key, string fallback, int val)
        {
            if (val == 0)
                return 0;
            string label = GlobalMarketLocalization.Get(lang, key, fallback, fallback);
            AddInspectStatRow(label, (val > 0 ? "+" : string.Empty) + val.ToString(CultureInfo.InvariantCulture), ColorIvory);
            return 1;
        }

        private int TryAddInspectPctStat(GameLanguage lang, string key, string fallback, float ratio)
        {
            int pct = (int)Math.Round(ratio * 100f);
            if (pct == 0)
                return 0;
            string label = GlobalMarketLocalization.Get(lang, key, fallback, fallback);
            AddInspectStatRow(label, (pct > 0 ? "+" : string.Empty) + pct.ToString(CultureInfo.InvariantCulture) + "%", ColorIvory);
            return 1;
        }

        private int TryAddInspectIntRaw(string label, int val)
        {
            if (val == 0)
                return 0;
            AddInspectStatRow(label, (val > 0 ? "+" : string.Empty) + val.ToString(CultureInfo.InvariantCulture), ColorIvory);
            return 1;
        }

        private int TryAddInspectPctRaw(string label, float ratio)
        {
            int pct = (int)Math.Round(ratio * 100f);
            if (pct == 0)
                return 0;
            AddInspectStatRow(label, (pct > 0 ? "+" : string.Empty) + pct.ToString(CultureInfo.InvariantCulture) + "%", ColorIvory);
            return 1;
        }

        private int TryAddInspectFloatRaw(string label, float val, string unit)
        {
            if (Math.Abs(val) < 0.01f)
                return 0;
            string text = (val > 0f ? "+" : string.Empty) + val.ToString("0.#", CultureInfo.InvariantCulture) + unit;
            AddInspectStatRow(label, text, ColorIvory);
            return 1;
        }

        private void AddInspectStatRow(string label, string value, Color valueColor)
        {
            var line = new VisualElement();
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.justifyContent = Justify.SpaceBetween;
            line.style.width = Length.Percent(100f);
            line.style.marginBottom = 3f;

            Label keyLbl = CreateGuardedLabel(label, "gm-inspect-stat-line", "GmInspectStatKey");
            keyLbl.style.width = StyleKeyword.Auto;
            keyLbl.style.marginBottom = 0f;
            keyLbl.style.color = ColorMuted;

            Label valLbl = CreateGuardedLabel(value, "gm-inspect-stat-line", "GmInspectStatVal");
            valLbl.style.width = StyleKeyword.Auto;
            valLbl.style.marginBottom = 0f;
            valLbl.style.color = valueColor;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.unityTextAlign = TextAnchor.MiddleRight;

            line.Add(keyLbl);
            line.Add(valLbl);
            _inspectStatsList.Add(line);
        }

        private void PopulateInspectorPassive(ItemDefinition def, GameLanguage lang)
        {
            if (_inspectPassiveLabel == null)
                return;

            string passiveTitle = GlobalMarketLocalization.Get(lang, "market.equip.passive_label", "Passiva", "Passive");
            var notes = new List<string>(3);

            if (!string.IsNullOrWhiteSpace(def.UniqueArmorAbilityName))
                notes.Add(passiveTitle + ": " + SanitizeUiText(def.UniqueArmorAbilityName));

            if (!string.IsNullOrWhiteSpace(def.SpecialEffect))
                notes.Add(SanitizeUiText(def.SpecialEffect));

            if (!string.IsNullOrWhiteSpace(def.BoostedSkillId) && def.BoostedSkillPowerBonusPercent > 0f)
            {
                int bonusPct = (int)Math.Round(def.BoostedSkillPowerBonusPercent * 100f);
                notes.Add(passiveTitle + ": " + SanitizeUiText(def.BoostedSkillId) + " (+" + bonusPct.ToString(CultureInfo.InvariantCulture) + "%)");
            }

            if (notes.Count == 0 && !string.IsNullOrWhiteSpace(def.Description))
                notes.Add(SanitizeUiText(def.Description));

            if (notes.Count > 0)
            {
                _inspectPassiveLabel.text = string.Join("\n", notes);
                _inspectPassiveLabel.style.display = DisplayStyle.Flex;
            }
            else
            {
                _inspectPassiveLabel.style.display = DisplayStyle.None;
            }
        }

        private void PopulateInspectorComparison(ItemDefinition def, GameLanguage lang)
        {
            if (_inspectCompareBox == null || _inspectCompareLines == null || _inspectVerdictLabel == null)
                return;

            if (!IsHeroComparableEquipment(def))
            {
                _inspectCompareBox.style.display = DisplayStyle.None;
                return;
            }

            CombatUnitState hero = ResolveActiveHero();
            ItemHoverComparisonReport report = ItemHoverComparisonEngine.BuildComparison(def, hero, 1);
            if (report == null || !report.IsEquippable)
            {
                _inspectCompareBox.style.display = DisplayStyle.None;
                return;
            }

            _inspectCompareBox.style.display = DisplayStyle.Flex;
            if (_inspectCompareTitleLabel != null)
                _inspectCompareTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.equip.compare_title", "Comparar com Equipado", "Compare vs Equipped").ToUpperInvariant();

            if (_inspectCompareEquippedLabel != null)
            {
                string emptySlotTxt = GlobalMarketLocalization.Get(lang, "market.equip.compare_empty_slot", "Slot Vazio", "Empty Slot");
                string slotName = ResolveSlotLabel(lang, report.TargetSlot);
                string equippedText = report.HasEquippedItem
                    ? SanitizeUiText(report.EquippedName)
                    : emptySlotTxt;
                _inspectCompareEquippedLabel.text = slotName + ": " + equippedText;
            }

            _inspectVerdictLabel.RemoveFromClassList("gm-inspect-verdict--better");
            _inspectVerdictLabel.RemoveFromClassList("gm-inspect-verdict--worse");
            _inspectVerdictLabel.RemoveFromClassList("gm-inspect-verdict--equal");

            if (!report.HasEquippedItem)
            {
                _inspectVerdictLabel.text = GlobalMarketLocalization.Get(lang, "market.equip.compare_empty_slot", "Slot Vazio", "Empty Slot").ToUpperInvariant();
                _inspectVerdictLabel.AddToClassList(report.NetScoreDelta > 0.5f ? "gm-inspect-verdict--better" : "gm-inspect-verdict--equal");
            }
            else if (report.Verdict == ItemComparisonVerdict.Upgrade)
            {
                _inspectVerdictLabel.text = GlobalMarketLocalization.Get(lang, "market.equip.compare_better", "Superior", "Upgrade").ToUpperInvariant();
                _inspectVerdictLabel.AddToClassList("gm-inspect-verdict--better");
            }
            else if (report.Verdict == ItemComparisonVerdict.Downgrade)
            {
                _inspectVerdictLabel.text = GlobalMarketLocalization.Get(lang, "market.equip.compare_worse", "Inferior", "Downgrade").ToUpperInvariant();
                _inspectVerdictLabel.AddToClassList("gm-inspect-verdict--worse");
            }
            else
            {
                _inspectVerdictLabel.text = GlobalMarketLocalization.Get(lang, "market.equip.compare_equal", "Equivalente", "Equivalent").ToUpperInvariant();
                _inspectVerdictLabel.AddToClassList("gm-inspect-verdict--equal");
            }

            _inspectCompareLines.Clear();
            for (int i = 0; i < report.StatLines.Count; i++)
            {
                ItemStatDiffLine line = report.StatLines[i];
                if (line == null)
                    continue;

                string suffix = line.IsPercent ? "%" : string.Empty;
                int candInt = (int)Math.Round(line.CandidateValue);
                int deltaInt = (int)Math.Round(line.Delta);
                string valStr = (candInt >= 0 ? "+" : string.Empty) + candInt.ToString(CultureInfo.InvariantCulture) + suffix;
                string diffTag;
                Color diffColor;

                if (line.Direction == ItemStatComparisonDirection.Upgrade)
                {
                    diffTag = "(+" + deltaInt.ToString(CultureInfo.InvariantCulture) + suffix + ")";
                    diffColor = ColorOk;
                }
                else if (line.Direction == ItemStatComparisonDirection.Downgrade)
                {
                    diffTag = "(" + deltaInt.ToString(CultureInfo.InvariantCulture) + suffix + ")";
                    diffColor = ColorErr;
                }
                else
                {
                    diffTag = "(=)";
                    diffColor = ColorMuted;
                }

                AddInspectDiffRow(SanitizeUiText(line.StatLabel), valStr, diffTag, diffColor);
            }
        }

        private void AddInspectDiffRow(string label, string candVal, string diffTag, Color diffColor)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.width = Length.Percent(100f);
            row.style.marginBottom = 3f;

            Label keyLbl = CreateGuardedLabel(label, "gm-inspect-stat-line", "GmCompareKey");
            keyLbl.style.width = StyleKeyword.Auto;
            keyLbl.style.marginBottom = 0f;
            keyLbl.style.color = ColorMuted;

            var right = new VisualElement();
            right.style.flexDirection = FlexDirection.Row;
            right.style.alignItems = Align.Center;

            Label candLbl = CreateGuardedLabel(candVal, "gm-inspect-stat-line", "GmCompareCand");
            candLbl.style.width = StyleKeyword.Auto;
            candLbl.style.marginBottom = 0f;
            candLbl.style.marginRight = 8f;
            candLbl.style.color = ColorIvory;

            Label diffLbl = CreateGuardedLabel(diffTag, "gm-inspect-stat-line", "GmCompareDiff");
            diffLbl.style.width = StyleKeyword.Auto;
            diffLbl.style.marginBottom = 0f;
            diffLbl.style.color = diffColor;
            diffLbl.style.unityFontStyleAndWeight = FontStyle.Bold;

            right.Add(candLbl);
            right.Add(diffLbl);
            row.Add(keyLbl);
            row.Add(right);
            _inspectCompareLines.Add(row);
        }

        private void HandleInspectorBuyClick()
        {
            if (_inspectListing == null || IsOwnListing(_inspectListing) || !_inspectListing.IsActive)
                return;

            MarketListing target = _inspectListing;
            CloseInspectorPopover();
            OpenQuickBuyPopover(target);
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
            {
                bool active = kv.Key == _sellCategory;
                SetClassEnabled(kv.Value, "gm-sell-chip--active", active);
                if (_sellCatChipLabels.TryGetValue(kv.Key, out Label lbl) && lbl != null)
                    lbl.style.color = active ? ColorGold : ColorMuted;
            }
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
                _sellBagScroll.Add(CreateEmptyBox(
                    GlobalMarketLocalization.T(
                        "market.empty.bag_sellable",
                        "Nenhum item negociavel na sua mochila.",
                        "No tradable items in your inventory."),
                    GlobalMarketLocalization.T(
                        "market.empty.hint_sell",
                        "Selecione um item da mochila a esquerda para precificar e anunciar.",
                        "Select an item from your bag on the left to price and list it.")));
                return;
            }

            GameLanguage lang = ResolveLanguage();
            CombatUnitState activeHero = ResolveActiveHero();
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

                if (IsEquipmentItem(entry.Definition))
                {
                    var equipMeta = new VisualElement { name = row.name + "_EquipMeta", pickingMode = PickingMode.Ignore };
                    equipMeta.AddToClassList("gm-equip-meta-row");
                    info.Add(equipMeta);

                    Label rChip = CreateRarityChip(entry.Definition.RarityTier, lang, row.name + "_Rarity");
                    rChip.pickingMode = PickingMode.Ignore;
                    equipMeta.Add(rChip);

                    if (entry.Definition.RequiredLevel > 0)
                    {
                        Label lvChip = CreateEquipMetaChip(FormatLevelLabel(lang, entry.Definition.RequiredLevel), row.name + "_Lv");
                        lvChip.pickingMode = PickingMode.Ignore;
                        equipMeta.Add(lvChip);
                    }

                    if (entry.Definition.EquipSlot != EquipmentSlot.None)
                    {
                        Label slotChip = CreateSlotMetaChip(ResolveSlotLabel(lang, entry.Definition.EquipSlot), lang, row.name + "_Slot");
                        slotChip.pickingMode = PickingMode.Ignore;
                        equipMeta.Add(slotChip);
                    }

                    if (IsEquippedOnHero(activeHero, entry.ItemId))
                    {
                        Label eqHint = CreateEquippedHintChip(lang, row.name + "_Equipped");
                        eqHint.pickingMode = PickingMode.Ignore;
                        equipMeta.Add(eqHint);
                    }

                    string compactStats = GlobalMarketRules.FormatCompactEquipmentStats(entry.Definition);
                    if (!string.IsNullOrEmpty(compactStats))
                    {
                        Label statsLbl = CreateGuardedLabel(compactStats, "gm-stat-summary", row.name + "_Stats");
                        statsLbl.pickingMode = PickingMode.Ignore;
                        equipMeta.Add(statsLbl);
                    }
                }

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
            {
                _sellChartHost?.Clear();
                return;
            }

            SellableItemEntry entry = _selectedSellEntry;
            GameLanguage lang = ResolveLanguage();
            string qMod = GetQualityModifier(entry.Quality);

            _sellPreviewIconWrap.RemoveFromClassList("gm-listing-icon-wrap--normal");
            _sellPreviewIconWrap.RemoveFromClassList("gm-listing-icon-wrap--silver");
            _sellPreviewIconWrap.RemoveFromClassList("gm-listing-icon-wrap--gold");
            _sellPreviewIconWrap.RemoveFromClassList("gm-listing-icon-wrap--cosmic");
            _sellPreviewIconWrap.AddToClassList("gm-listing-icon-wrap--" + qMod);
            SetBackgroundIcon(_sellPreviewIcon, entry.Definition.GetThumbnailResourcePath());

            if (_sellPreviewHalo != null)
            {
                Color haloTint = IsEquipmentItem(entry.Definition)
                    ? ResolveRarityAccentColor(entry.Definition.RarityTier)
                    : ResolveQualityAccentColor(entry.Quality);
                _sellPreviewHalo.style.unityBackgroundImageTintColor = haloTint;
            }

            _sellPreviewNameLabel.text = entry.Definition.Name;
            ApplyQualityNameClass(_sellPreviewNameLabel, qMod);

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

            bool isEquipment = IsEquipmentItem(entry.Definition);
            if (_sellPreviewEquipMetaRow != null)
                _sellPreviewEquipMetaRow.style.display = isEquipment ? DisplayStyle.Flex : DisplayStyle.None;
            if (_sellPreviewStatsLabel != null)
            {
                string compactStats = isEquipment ? GlobalMarketRules.FormatCompactEquipmentStats(entry.Definition) : string.Empty;
                _sellPreviewStatsLabel.text = compactStats;
                _sellPreviewStatsLabel.style.display = !string.IsNullOrEmpty(compactStats) ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_sellInspectBtn != null)
            {
                _sellInspectBtn.style.display = isEquipment ? DisplayStyle.Flex : DisplayStyle.None;
                if (isEquipment)
                {
                    bool has3d = Item3DModelResolver.IsEligibleForUi3DPreview(entry.Definition);
                    _sellInspectBtn.text = has3d
                        ? GlobalMarketLocalization.Get(lang, "market.equip.view_3d", "3D", "3D").ToUpperInvariant()
                        : ResolveShortInspectButtonText(lang);
                }
            }
            if (isEquipment)
            {
                ApplyRarityChipStyle(_sellPreviewRarityChip, entry.Definition.RarityTier, lang);

                if (_sellPreviewLevelChip != null)
                {
                    bool showLv = entry.Definition.RequiredLevel > 0;
                    _sellPreviewLevelChip.style.display = showLv ? DisplayStyle.Flex : DisplayStyle.None;
                    if (showLv)
                        _sellPreviewLevelChip.text = FormatLevelLabel(lang, entry.Definition.RequiredLevel);
                }

                if (_sellPreviewSlotChip != null)
                {
                    bool showSlot = entry.Definition.EquipSlot != EquipmentSlot.None;
                    _sellPreviewSlotChip.style.display = showSlot ? DisplayStyle.Flex : DisplayStyle.None;
                    if (showSlot)
                    {
                        string slotText = ResolveSlotLabel(lang, entry.Definition.EquipSlot);
                        _sellPreviewSlotChip.text = slotText;
                        ApplySlotTooltip(_sellPreviewSlotChip, slotText, lang);
                    }
                }

                if (_sellPreviewEquippedHint != null)
                {
                    bool isEquipped = IsEquippedOnHero(ResolveActiveHero(), entry.ItemId);
                    _sellPreviewEquippedHint.style.display = isEquipped ? DisplayStyle.Flex : DisplayStyle.None;
                    if (isEquipped)
                        _sellPreviewEquippedHint.text = FormatEquippedCopyHint(lang);
                }
            }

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

            RenderPriceHistoryChart(_sellChartHost, entry.ItemId, _selectedSellStats);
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

            UpdateSellPriceMeter();
        }

        private void UpdateSellPriceMeter()
        {
            if (_sellPriceMeterBox == null || _sellPriceMeterFill == null || _sellPriceMeterLabel == null)
                return;

            if (_selectedSellEntry == null)
            {
                _sellPriceMeterBox.style.display = DisplayStyle.None;
                return;
            }

            int refPrice = 0;
            if (_selectedSellStats != null && _selectedSellStats.AvgPrice > 0)
                refPrice = _selectedSellStats.AvgPrice;
            else if (_selectedSellStats != null && _selectedSellStats.ActiveLowest > 0)
                refPrice = _selectedSellStats.ActiveLowest;
            else
                refPrice = GlobalMarketRules.ComputeSuggestedUnitPrice(_selectedSellEntry.Definition, _selectedSellEntry.Quality, _selectedSellStats);

            if (refPrice <= 0)
            {
                _sellPriceMeterBox.style.display = DisplayStyle.None;
                return;
            }

            _sellPriceMeterBox.style.display = DisplayStyle.Flex;
            GameLanguage lang = ResolveLanguage();
            MarketDealEvaluation deal = GlobalMarketGamification.EvaluateDeal(_sellUnitPrice, refPrice);
            MarketDealSignal signal = deal != null ? deal.Signal : MarketDealSignal.Fair;
            string dealWord = GlobalMarketLocalization.DealLabel(lang, signal);
            if (string.IsNullOrEmpty(dealWord))
                dealWord = GlobalMarketLocalization.DealLabel(lang, MarketDealSignal.Fair);

            int discountPct = deal != null ? deal.DiscountPercent : 0;
            string posDetail = discountPct > 0
                ? dealWord + " (" + GlobalMarketLocalization.FormatLang(lang, "market.deal.discount_fmt", "-{0}%", "-{0}%", discountPct) + ")"
                : (discountPct < 0
                    ? dealWord + " (" + GlobalMarketLocalization.FormatLang(lang, "market.deal.markup_fmt", "+{0}%", "+{0}%", -discountPct) + ")"
                    : dealWord);

            _sellPriceMeterLabel.text = GlobalMarketLocalization.FormatLang(
                lang,
                "market.ui.price_pos_fmt",
                "Seu preco vs mercado: {0}",
                "Your price vs market: {0}",
                posDetail);
            _sellPriceMeterLabel.style.color = ResolveDealTextColor(signal);

            if (_sellPriceMeterIcon != null)
            {
                string iconPath = discountPct > 0 ? IconTrendDown : (discountPct < 0 ? IconTrendUp : IconDealGood);
                SetBackgroundIcon(_sellPriceMeterIcon, iconPath);
            }

            _sellPriceMeterFill.RemoveFromClassList("gm-price-meter-fill--hot");
            _sellPriceMeterFill.RemoveFromClassList("gm-price-meter-fill--good");
            _sellPriceMeterFill.RemoveFromClassList("gm-price-meter-fill--fair");
            _sellPriceMeterFill.RemoveFromClassList("gm-price-meter-fill--above");

            string fillMod = signal == MarketDealSignal.HotDeal
                ? "hot"
                : (signal == MarketDealSignal.GoodPrice
                    ? "good"
                    : (signal == MarketDealSignal.Above ? "above" : "fair"));
            _sellPriceMeterFill.AddToClassList("gm-price-meter-fill--" + fillMod);

            float ratio = Mathf.Clamp((float)(_sellUnitPrice / (double)Math.Max(1, refPrice)), 0.1f, 2.0f);
            float fillPct = Mathf.Clamp((ratio - 0.1f) / 1.9f * 100f, 8f, 100f);
            _sellPriceMeterFill.style.width = Length.Percent(fillPct);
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
            UpdateMineKpiStrip();
            RenderMyListingsSection();
            RenderMailboxSection();
            RenderRecentSalesSection();
        }

        private void UpdateMineKpiStrip()
        {
            if (Service == null)
                return;

            GameLanguage lang = ResolveLanguage();
            MerchantProgressState progress = Service.MerchantProgress;
            MerchantProfile profile = Service.MerchantProfile;
            int activeCount = CountMyActiveListings();

            if (_mineKpiVolumeVal != null)
                _mineKpiVolumeVal.text = FormatSob(profile != null ? profile.TotalVolumeSob : 0L);
            if (_mineKpiSalesVal != null)
                _mineKpiSalesVal.text = (progress != null ? Math.Max(0, progress.TotalSales) : 0).ToString("N0", CultureInfo.InvariantCulture);
            if (_mineKpiPurchasesVal != null)
                _mineKpiPurchasesVal.text = (progress != null ? Math.Max(0, progress.TotalPurchases) : 0).ToString("N0", CultureInfo.InvariantCulture);
            if (_mineKpiActiveVal != null)
                _mineKpiActiveVal.text = activeCount.ToString(CultureInfo.InvariantCulture) + "/" + GlobalMarketRules.MaxActiveListingsPerAccount.ToString(CultureInfo.InvariantCulture);

            if (profile != null)
            {
                if (_mineKpiRankIcon != null)
                    SetBackgroundIcon(_mineKpiRankIcon, GlobalMarketGamification.GetRankAssetPath(profile.Tier));
                if (_mineKpiRankVal != null)
                    _mineKpiRankVal.text = GlobalMarketLocalization.RankLabel(lang, profile.Tier);
                if (_mineKpiRankLbl != null)
                {
                    _mineKpiRankLbl.text = profile.StreakDays > 0
                        ? GlobalMarketLocalization.FormatLang(lang, "market.rank.streak_fmt", "{0}d seq.", "{0}d streak", profile.StreakDays).ToUpperInvariant()
                        : GlobalMarketLocalization.Get(lang, "market.rank.label", "PATENTE", "MERCHANT RANK").ToUpperInvariant();
                }
            }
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

            if (listing.ExpiresAtMs > 0L)
            {
                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                long remainingMs = Math.Max(0L, listing.ExpiresAtMs - nowMs);
                float ratio = Mathf.Clamp01((float)(remainingMs / (double)GlobalMarketRules.DefaultExpiryMs));

                var expiryRow = new VisualElement { name = row.name + "_Expiry", pickingMode = PickingMode.Ignore };
                expiryRow.AddToClassList("gm-expiry-row");

                var clockIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                clockIcon.AddToClassList("gm-expiry-icon");
                SetBackgroundIcon(clockIcon, IconClock);
                expiryRow.Add(clockIcon);

                var track = new VisualElement { pickingMode = PickingMode.Ignore };
                track.AddToClassList("gm-expiry-track");
                var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                fill.AddToClassList("gm-expiry-fill");
                fill.style.width = Length.Percent(ratio * 100f);
                if (ratio < 0.15f)
                    fill.style.backgroundColor = ColorErr;
                else if (ratio < 0.35f)
                    fill.style.backgroundColor = new Color(0.910f, 0.608f, 0.208f, 1f);
                track.Add(fill);
                expiryRow.Add(track);

                string expText;
                if (remainingMs >= 86400000L)
                {
                    int days = Math.Max(1, (int)(remainingMs / 86400000L));
                    expText = GlobalMarketLocalization.FormatLang(lang, "market.ui.expires_in_days_fmt", "{0}d rest.", "{0}d left", days);
                }
                else
                {
                    int hours = Math.Max(1, (int)Math.Ceiling(remainingMs / 3600000d));
                    expText = GlobalMarketLocalization.FormatLang(lang, "market.ui.expires_in_hours_fmt", "{0}h rest.", "{0}h left", hours);
                }

                Label expLbl = CreateGuardedLabel(expText, "gm-expiry-label", row.name + "_ExpiryLbl");
                expLbl.pickingMode = PickingMode.Ignore;
                expiryRow.Add(expLbl);

                info.Add(expiryRow);
            }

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
                _mineMailboxScroll.Add(CreateEmptyBox(
                    GlobalMarketLocalization.Get(
                        lang,
                        "market.empty.mailbox",
                        "Seu correio do mercado esta vazio.",
                        "Your market mailbox is empty."),
                    GlobalMarketLocalization.Get(
                        lang,
                        "market.empty.hint_mail",
                        "Ganhos de vendas e devolucoes chegam aqui com seguranca.",
                        "Proceeds from sales and expired returns arrive here safely.")));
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

            if (item.IsClaimed)
            {
                Label claimedPill = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, "market.mine.claimed", "Resgatado", "Claimed").ToUpperInvariant(),
                    "gm-mail-status-pill",
                    row.name + "_ClaimedPill");
                claimedPill.pickingMode = PickingMode.Ignore;
                row.Add(claimedPill);
            }
            else
            {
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
            }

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

                var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
                thumb.AddToClassList("gm-sales-thumb");
                SetBackgroundIcon(thumb, ResolveItemIconPath(sale.ItemId));
                left.Add(thumb);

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

            string safeMsg = message ?? string.Empty;
            _toastLabel.text = safeMsg;
            _toastLabel.style.color = isError ? ColorErr : ColorOk;
            if (_toastIcon != null)
            {
                string iconPath = isError
                    ? IconClose
                    : (safeMsg.IndexOf("XP", StringComparison.OrdinalIgnoreCase) >= 0 ? IconDealFlame : IconCheck);
                SetBackgroundIcon(_toastIcon, iconPath);
            }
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
            if (_refreshBtn != null)
                _refreshBtn.tooltip = GlobalMarketLocalization.Get(lang, "market.btn.refresh", "Atualizar", "Refresh");
            if (_notifBellBtn != null)
                _notifBellBtn.tooltip = GlobalMarketLocalization.Get(lang, "market.notif.title", "Notificacoes", "Notifications");
            if (_closeBtn != null)
                _closeBtn.tooltip = GlobalMarketLocalization.Get(lang, "market.btn.close", "Fechar", "Close");
            if (_missionBtnLabel != null)
                _missionBtnLabel.text = GlobalMarketLocalization.Get(lang, "market.mission.btn", "Missoes", "Missions").ToUpperInvariant();

            if (_tabBuyLabel != null)
                _tabBuyLabel.text = GlobalMarketLocalization.Get(lang, "market.tab.buy", "Comprar", "Buy").ToUpperInvariant();
            if (_tabSellLabel != null)
                _tabSellLabel.text = GlobalMarketLocalization.Get(lang, "market.tab.sell", "Vender", "Sell").ToUpperInvariant();
            if (_tabMineLabel != null)
                _tabMineLabel.text = GlobalMarketLocalization.Get(lang, "market.tab.mine", "Meus Anuncios", "My Listings").ToUpperInvariant();
            if (_tabAuctionsLabel != null)
                _tabAuctionsLabel.text = GlobalMarketLocalization.Get(lang, "market.tab.auctions", "Leiloes", "Auctions").ToUpperInvariant();
            if (_tabOrdersLabel != null)
                _tabOrdersLabel.text = GlobalMarketLocalization.Get(lang, "market.tab.orders", "Ordens", "Buy Orders").ToUpperInvariant();

            if (_buyCatRailTitleLabel != null)
                _buyCatRailTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.ui.categories", "CATEGORIAS", "CATEGORIES").ToUpperInvariant();
            if (_buyHotToggleLabel != null)
                _buyHotToggleLabel.text = GlobalMarketLocalization.Get(lang, "market.deal.filter_hot", "Ofertas", "Hot Deals").ToUpperInvariant();
            if (_buyWishlistToggleLabel != null)
                _buyWishlistToggleLabel.text = GlobalMarketLocalization.Get(lang, "market.wish.filter_chip", "Desejos", "Wishlist").ToUpperInvariant();
            if (_featuredBadgeLabel != null)
                _featuredBadgeLabel.text = GlobalMarketLocalization.Get(lang, "market.featured.badge", "DESTAQUE", "FEATURED").ToUpperInvariant();

            for (int i = 0; i < AllCategories.Length; i++)
            {
                MarketCategory cat = AllCategories[i];
                string catLabel = GlobalMarketLocalization.GetCategoryLabel(cat, lang);
                if (_buyCatLabels.TryGetValue(cat, out Label bLbl) && bLbl != null)
                    bLbl.text = catLabel;
                if (_sellCatChipLabels.TryGetValue(cat, out Label sLbl) && sLbl != null)
                    sLbl.text = catLabel;
            }

            for (int i = 0; i < AllSlotFilters.Length; i++)
            {
                MarketEquipSlotFilter slotFilter = AllSlotFilters[i];
                string slotFilterText = GlobalMarketLocalization.SlotFilterLabel(lang, slotFilter);
                if (_buySlotLabels.TryGetValue(slotFilter, out Label slotLbl) && slotLbl != null)
                    slotLbl.text = slotFilterText;
                if (_buySlotButtons.TryGetValue(slotFilter, out Button slotBtn) && slotBtn != null)
                    ApplySlotTooltip(slotBtn, slotFilterText, lang);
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

            if (_buyColItemLabel != null)
                _buyColItemLabel.text = GlobalMarketLocalization.Get(lang, "market.browse.col_item", "Item", "Item").ToUpperInvariant();
            if (_buyColQtyLabel != null)
                _buyColQtyLabel.text = GlobalMarketLocalization.Get(lang, "market.browse.col_qty", "Qtd", "Qty").ToUpperInvariant();
            if (_buyColUnitLabel != null)
                _buyColUnitLabel.text = GlobalMarketLocalization.Get(lang, "market.browse.col_unit", "Unit.", "Unit").ToUpperInvariant();
            if (_buyColTotalLabel != null)
                _buyColTotalLabel.text = GlobalMarketLocalization.Get(lang, "market.browse.col_total", "Total", "Total").ToUpperInvariant();

            if (_buyPagePrevBtn != null)
                _buyPagePrevBtn.text = GlobalMarketLocalization.Get(lang, "market.page.prev", "Anterior", "Prev");
            if (_buyPageNextBtn != null)
                _buyPageNextBtn.text = GlobalMarketLocalization.Get(lang, "market.page.next", "Proxima", "Next");
            UpdateBuyPaginationUi(Service != null && Service.Listings != null ? Service.Listings.Count : 0, lang);

            UpdateBuySortButtonVisual();

            // Quick-buy popover
            if (_quickBuyTitleLabel != null)
                _quickBuyTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.title", "Compra Rapida", "Quick Purchase").ToUpperInvariant();
            if (_quickBuyQtyTitleLabel != null)
                _quickBuyQtyTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.quantity", "Quantidade", "Quantity").ToUpperInvariant();
            if (_quickBuyQty1Btn != null)
                _quickBuyQty1Btn.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.qty_1", "1", "1");
            if (_quickBuyQty10Btn != null)
                _quickBuyQty10Btn.text = GlobalMarketLocalization.Get(lang, "market.quickbuy.qty_10", "10", "10");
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
            if (_sellEmptyHintLabel != null)
                _sellEmptyHintLabel.text = GlobalMarketLocalization.Get(lang, "market.empty.hint_sell", "Selecione um item da mochila para precificar e anunciar.", "Select an item from your bag on the left to price and list it.");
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
            if (_sellQty1Btn != null)
                _sellQty1Btn.text = GlobalMarketLocalization.Get(lang, "market.sell.qty_1", "1", "1");
            if (_sellQtyHalfBtn != null)
                _sellQtyHalfBtn.text = GlobalMarketLocalization.Get(lang, "market.sell.qty_half", "50%", "50%");
            if (_sellQtyMaxBtn != null)
                _sellQtyMaxBtn.text = GlobalMarketLocalization.Get(lang, "market.sell.qty_max", "Max", "Max").ToUpperInvariant();
            if (_sellPriceLabel != null)
                _sellPriceLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.unit_price", "Preco Unitario (SOB)", "Unit Price (SOB)").ToUpperInvariant();
            if (_sellPriceMinus10Btn != null)
                _sellPriceMinus10Btn.text = GlobalMarketLocalization.Get(lang, "market.sell.price_minus_10", "-10%", "-10%");
            if (_sellPriceMinus1Btn != null)
                _sellPriceMinus1Btn.text = GlobalMarketLocalization.Get(lang, "market.sell.price_minus_1", "-1", "-1");
            if (_sellPricePlus1Btn != null)
                _sellPricePlus1Btn.text = GlobalMarketLocalization.Get(lang, "market.sell.price_plus_1", "+1", "+1");
            if (_sellPricePlus10Btn != null)
                _sellPricePlus10Btn.text = GlobalMarketLocalization.Get(lang, "market.sell.price_plus_10", "+10%", "+10%");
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
            if (_mineClaimAllLabel != null)
                _mineClaimAllLabel.text = GlobalMarketLocalization.Get(lang, "market.mine.claim_all", "Resgatar Tudo", "Claim All").ToUpperInvariant();
            if (_mineSalesTitleLabel != null)
                _mineSalesTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.mine.sales_title", "Vendas Recentes", "Recent Sales").ToUpperInvariant();

            if (_mineKpiVolumeLbl != null)
                _mineKpiVolumeLbl.text = GlobalMarketLocalization.Get(lang, "market.kpi.volume", "VOLUME", "VOLUME").ToUpperInvariant();
            if (_mineKpiSalesLbl != null)
                _mineKpiSalesLbl.text = GlobalMarketLocalization.Get(lang, "market.kpi.sales", "VENDAS", "SALES").ToUpperInvariant();
            if (_mineKpiPurchasesLbl != null)
                _mineKpiPurchasesLbl.text = GlobalMarketLocalization.Get(lang, "market.kpi.purchases", "COMPRAS", "PURCHASES").ToUpperInvariant();
            if (_mineKpiActiveLbl != null)
                _mineKpiActiveLbl.text = GlobalMarketLocalization.Get(lang, "market.kpi.active", "ATIVOS", "ACTIVE").ToUpperInvariant();

            // Missions drawer static headers
            if (_missionsTitleLabel != null)
                _missionsTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.mission.title", "DESAFIOS DIARIOS", "DAILY TRADING CHALLENGES").ToUpperInvariant();
            if (_missionsHeroSubLabel != null)
                _missionsHeroSubLabel.text = GlobalMarketLocalization.Get(lang, "market.mission.subtitle", "Ganhe XP de mercador e insignias", "Earn merchant XP and prestige badges (cosmetic only)");
            if (_missionsTrackTitleLabel != null)
                _missionsTrackTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.mission.track_label", "EVOLUCAO DE PATENTE", "RANK PROGRESSION").ToUpperInvariant();
            if (_missionsNoteLabel != null)
            {
                string resetNote = GlobalMarketLocalization.Get(lang, "market.mission.reset_note", "Renova diariamente as 00:00 UTC", "Resets daily at 00:00 UTC");
                string cosmeticNote = GlobalMarketLocalization.Get(lang, "market.mission.cosmetic_note", "A taxa segue em 5%.", "Market fee stays 5%.");
                _missionsNoteLabel.text = resetNote + "  " + cosmeticNote;
            }

            UpdateHeaderState();
            if (_missionsOpen)
                RenderMissionsDrawer();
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

        private VisualElement CreateReceiptRow(string namePrefix, bool isTotal, out Label titleOut, out Label valueOut, bool showTotalCoin = false)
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
            if (showTotalCoin)
            {
                var valWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                valWrap.AddToClassList("gm-price-row");
                var coinIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                coinIcon.AddToClassList("gm-price-coin-icon");
                SetBackgroundIcon(coinIcon, IconCoin);
                valWrap.Add(coinIcon);
                valWrap.Add(valueOut);
                row.Add(valWrap);
            }
            else
            {
                row.Add(valueOut);
            }
            return row;
        }

        private VisualElement CreateEmptyBox(string title, string hint = null, string ctaLabel = null, Action onCta = null)
        {
            var box = new VisualElement();
            box.AddToClassList("gm-empty-box");

            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("gm-empty-art");
            box.Add(art);

            Label lbl = CreateGuardedLabel(title, "gm-empty-text", "GmEmptyLabel");
            box.Add(lbl);

            if (!string.IsNullOrWhiteSpace(hint))
            {
                Label hintLbl = CreateGuardedLabel(hint, "gm-empty-hint", "GmEmptyHint");
                box.Add(hintLbl);
            }

            if (!string.IsNullOrWhiteSpace(ctaLabel) && onCta != null)
            {
                Button ctaBtn = CreateGuardedButton(ctaLabel, "gm-empty-cta", "GmEmptyCta", onCta);
                box.Add(ctaBtn);
            }

            return box;
        }

        private Button CreateIconLabelButton(
            string name,
            string className,
            string iconClass,
            string iconPath,
            out Label labelOut,
            Action onClick,
            out VisualElement iconOut)
        {
            var btn = new Button(onClick)
            {
                name = name,
                text = string.Empty
            };
            btn.AddToClassList(className);
            btn.AddToClassList(StyledGuardClass);

            iconOut = new VisualElement { pickingMode = PickingMode.Ignore };
            iconOut.AddToClassList(iconClass);
            SetBackgroundIcon(iconOut, iconPath);
            btn.Add(iconOut);

            labelOut = new Label(string.Empty)
            {
                name = name + "Label",
                pickingMode = PickingMode.Ignore
            };
            labelOut.AddToClassList(StyledGuardClass);
            btn.Add(labelOut);

            return btn;
        }

        private Button CreateIconLabelButton(
            string name,
            string className,
            string iconClass,
            string iconPath,
            out Label labelOut,
            Action onClick)
        {
            return CreateIconLabelButton(name, className, iconClass, iconPath, out labelOut, onClick, out _);
        }

        private VisualElement CreateDealBadge(MarketDealEvaluation deal, GameLanguage lang, bool includeSignalLabel, string elementName)
        {
            if (deal == null || deal.Signal == MarketDealSignal.None)
                return null;

            string mod;
            string iconPath;
            string badgeText;
            if (deal.Signal == MarketDealSignal.HotDeal)
            {
                mod = "hot";
                iconPath = IconDealFlame;
                string pctText = deal.DiscountPercent > 0
                    ? GlobalMarketLocalization.FormatLang(lang, "market.deal.discount_fmt", "-{0}%", "-{0}%", deal.DiscountPercent)
                    : string.Empty;
                badgeText = includeSignalLabel
                    ? (string.IsNullOrEmpty(pctText) ? GlobalMarketLocalization.DealLabel(lang, deal.Signal) : GlobalMarketLocalization.DealLabel(lang, deal.Signal) + " " + pctText)
                    : (string.IsNullOrEmpty(pctText) ? GlobalMarketLocalization.DealLabel(lang, deal.Signal) : pctText);
            }
            else if (deal.Signal == MarketDealSignal.GoodPrice)
            {
                mod = "good";
                iconPath = IconDealGood;
                string pctText = deal.DiscountPercent > 0
                    ? GlobalMarketLocalization.FormatLang(lang, "market.deal.discount_fmt", "-{0}%", "-{0}%", deal.DiscountPercent)
                    : string.Empty;
                badgeText = includeSignalLabel
                    ? (string.IsNullOrEmpty(pctText) ? GlobalMarketLocalization.DealLabel(lang, deal.Signal) : GlobalMarketLocalization.DealLabel(lang, deal.Signal) + " " + pctText)
                    : (string.IsNullOrEmpty(pctText) ? GlobalMarketLocalization.DealLabel(lang, deal.Signal) : pctText);
            }
            else if (deal.Signal == MarketDealSignal.Above)
            {
                mod = "above";
                iconPath = IconTrendUp;
                int markup = deal.DiscountPercent < 0 ? -deal.DiscountPercent : 0;
                string pctText = markup > 0
                    ? GlobalMarketLocalization.FormatLang(lang, "market.deal.markup_fmt", "+{0}%", "+{0}%", markup)
                    : string.Empty;
                badgeText = includeSignalLabel
                    ? (string.IsNullOrEmpty(pctText) ? GlobalMarketLocalization.DealLabel(lang, deal.Signal) : GlobalMarketLocalization.DealLabel(lang, deal.Signal) + " " + pctText)
                    : (string.IsNullOrEmpty(pctText) ? GlobalMarketLocalization.DealLabel(lang, deal.Signal) : pctText);
            }
            else
            {
                mod = "fair";
                iconPath = IconDealGood;
                badgeText = GlobalMarketLocalization.DealLabel(lang, deal.Signal);
            }

            var badge = new VisualElement { name = elementName, pickingMode = PickingMode.Ignore };
            badge.AddToClassList("gm-deal-badge");
            badge.AddToClassList("gm-deal-badge--" + mod);

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("gm-deal-badge-icon");
            SetBackgroundIcon(icon, iconPath);
            badge.Add(icon);

            var lbl = new Label(badgeText ?? string.Empty)
            {
                name = elementName + "_Text",
                pickingMode = PickingMode.Ignore
            };
            lbl.AddToClassList(StyledGuardClass);
            lbl.style.color = ResolveDealTextColor(deal.Signal);
            lbl.style.fontSize = 9f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.Add(lbl);

            return badge;
        }

        private static Color ResolveDealTextColor(MarketDealSignal signal)
        {
            switch (signal)
            {
                case MarketDealSignal.HotDeal: return new Color(0.961f, 0.706f, 0.329f, 1f);
                case MarketDealSignal.GoodPrice: return new Color(0.424f, 0.816f, 0.576f, 1f);
                case MarketDealSignal.Above: return new Color(0.910f, 0.439f, 0.439f, 1f);
                default: return new Color(0.847f, 0.706f, 0.424f, 1f);
            }
        }

        private static Color ResolveQualityAccentColor(ItemQuality quality)
        {
            switch (quality)
            {
                case ItemQuality.Silver: return new Color(0.784f, 0.769f, 0.737f, 1f);
                case ItemQuality.Gold: return new Color(0.910f, 0.722f, 0.290f, 1f);
                case ItemQuality.Cosmic: return new Color(0.722f, 0.471f, 0.878f, 1f);
                default: return new Color(0.541f, 0.518f, 0.471f, 1f);
            }
        }

        private static MarketCategory ResolveListingCategory(MarketListing listing)
        {
            if (listing == null)
                return MarketCategory.Other;
            if (!string.IsNullOrWhiteSpace(listing.Category))
            {
                MarketCategory parsed = GlobalMarketRules.ParseServerCategory(listing.Category);
                if (parsed != MarketCategory.All)
                    return parsed;
            }
            ItemDefinition def = ItemCatalog.Get(listing.ItemId);
            return def != null ? GlobalMarketRules.ClassifyItem(def) : MarketCategory.Other;
        }

        private static string ResolveSlotFilterIcon(MarketEquipSlotFilter slotFilter)
        {
            switch (slotFilter)
            {
                case MarketEquipSlotFilter.Weapons: return IconSlotWeapons;
                case MarketEquipSlotFilter.Shields: return IconSlotShields;
                case MarketEquipSlotFilter.Armor: return IconSlotArmor;
                case MarketEquipSlotFilter.Accessories: return IconSlotAccessories;
                case MarketEquipSlotFilter.Jewelry: return IconSlotJewelry;
                default: return IconCatEquipment;
            }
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
                default: return IconCatAll;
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

        private static bool IsEquipmentItem(ItemDefinition def)
        {
            return def != null && (def.Category == ItemCategory.Equipment || def.EquipSlot != EquipmentSlot.None);
        }

        private static bool IsHeroComparableEquipment(ItemDefinition def)
        {
            if (def == null || def.Category != ItemCategory.Equipment)
                return false;

            switch (def.EquipSlot)
            {
                case EquipmentSlot.None:
                case EquipmentSlot.Backpack:
                case EquipmentSlot.Pet:
                case EquipmentSlot.ShipWeapon:
                case EquipmentSlot.ShipArmor:
                case EquipmentSlot.ShipModule:
                case EquipmentSlot.ShipRegenAi:
                    return false;
                default:
                    return true;
            }
        }

        private static bool IsClickInsideButton(VisualElement target, VisualElement boundary)
        {
            VisualElement current = target;
            while (current != null && current != boundary)
            {
                if (current is Button)
                    return true;
                current = current.parent;
            }
            return false;
        }

        private CombatUnitState ResolveActiveHero()
        {
            if (_session == null)
                return null;

            if (!string.IsNullOrEmpty(_session.ArenaLeaderUnitId))
            {
                CombatUnitState leader = _session.FindRosterUnit(_session.ArenaLeaderUnitId);
                if (leader != null)
                    return leader;
            }

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                return _session.PlayerSquad[0];

            return null;
        }

        private static bool IsEquippedOnHero(CombatUnitState hero, string itemId)
        {
            if (hero == null || string.IsNullOrWhiteSpace(itemId))
                return false;

            for (int i = 0; i < HeroEquippedSlots.Length; i++)
            {
                string equippedId = EquipmentManager.GetEquippedItemId(hero, HeroEquippedSlots[i]);
                if (!string.IsNullOrEmpty(equippedId)
                    && string.Equals(equippedId, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static EquipmentRarityTier ResolveEquipmentRarity(ItemDefinition def, int serverRarityTier)
        {
            if (def != null)
                return def.RarityTier;

            if (serverRarityTier < (int)EquipmentRarityTier.Normal)
                return EquipmentRarityTier.Normal;
            if (serverRarityTier > (int)EquipmentRarityTier.BossUnique)
                return EquipmentRarityTier.BossUnique;
            return (EquipmentRarityTier)serverRarityTier;
        }

        private static EquipmentSlot ResolveEquipmentSlot(ItemDefinition def, string serverEquipSlot)
        {
            if (def != null && def.EquipSlot != EquipmentSlot.None)
                return def.EquipSlot;

            if (!string.IsNullOrWhiteSpace(serverEquipSlot)
                && Enum.TryParse(serverEquipSlot.Trim(), ignoreCase: true, out EquipmentSlot parsed))
            {
                return parsed;
            }

            return EquipmentSlot.None;
        }

        private static string GetRarityModifier(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return "rare";
                case EquipmentRarityTier.Epic: return "epic";
                case EquipmentRarityTier.Legendary: return "legendary";
                case EquipmentRarityTier.UltraLegendary: return "ultra";
                case EquipmentRarityTier.Unique: return "unique";
                case EquipmentRarityTier.BossUnique: return "boss";
                default: return "normal";
            }
        }

        private static Color ResolveRarityAccentColor(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return new Color(0.310f, 0.784f, 1.000f, 1f);
                case EquipmentRarityTier.Epic: return new Color(0.761f, 0.482f, 1.000f, 1f);
                case EquipmentRarityTier.Legendary: return new Color(1.000f, 0.769f, 0.290f, 1f);
                case EquipmentRarityTier.UltraLegendary: return new Color(1.000f, 0.541f, 0.235f, 1f);
                case EquipmentRarityTier.Unique: return new Color(1.000f, 0.824f, 0.235f, 1f);
                case EquipmentRarityTier.BossUnique: return new Color(0.961f, 0.239f, 0.361f, 1f);
                default: return new Color(0.784f, 0.784f, 0.784f, 1f);
            }
        }

        private static Label CreateRarityChip(EquipmentRarityTier tier, GameLanguage lang, string elementName)
        {
            Label chip = CreateGuardedLabel(string.Empty, "gm-rarity-chip", elementName);
            ApplyRarityChipStyle(chip, tier, lang);
            return chip;
        }

        private static void ApplyRarityChipStyle(Label chip, EquipmentRarityTier tier, GameLanguage lang)
        {
            if (chip == null)
                return;

            chip.text = GlobalMarketLocalization.RarityTierLabel(lang, tier);
            chip.tooltip = GlobalMarketLocalization.Get(lang, "market.equip.rarity_label", "Raridade", "Rarity") + ": " + chip.text;
            for (int i = 0; i < RarityModifiers.Length; i++)
                chip.RemoveFromClassList("gm-rarity-chip--" + RarityModifiers[i]);
            chip.AddToClassList("gm-rarity-chip--" + GetRarityModifier(tier));
        }

        private static Label CreateEquipMetaChip(string text, string elementName)
        {
            return CreateGuardedLabel(text, "gm-level-chip", elementName);
        }

        private static Label CreateSlotMetaChip(string slotLabel, GameLanguage lang, string elementName)
        {
            Label chip = CreateEquipMetaChip(slotLabel, elementName);
            ApplySlotTooltip(chip, slotLabel, lang);
            return chip;
        }

        private static void ApplySlotTooltip(VisualElement element, string slotLabel, GameLanguage lang)
        {
            if (element == null)
                return;
            string prefix = GlobalMarketLocalization.Get(lang, "market.equip.slot_label", "Slot", "Slot");
            element.tooltip = string.IsNullOrEmpty(slotLabel) ? prefix : (prefix + ": " + slotLabel);
        }

        private static Label CreateEquippedHintChip(GameLanguage lang, string elementName)
        {
            return CreateGuardedLabel(FormatEquippedCopyHint(lang), "gm-equipped-hint", elementName);
        }

        private static string FormatEquippedCopyHint(GameLanguage lang)
        {
            string baseHint = GlobalMarketLocalization.Get(lang, "market.equip.equipped_copy_hint", "Equipado", "Equipped");
            if (lang == GameLanguage.BR || lang == GameLanguage.PT)
                return baseHint + " (copia extra)";
            if (lang == GameLanguage.EN)
                return baseHint + " (spare copy)";
            return baseHint;
        }

        private static string FormatLevelLabel(GameLanguage lang, int requiredLevel)
        {
            return GlobalMarketLocalization.FormatLang(
                lang,
                "market.equip.level_fmt",
                "Nv. {0}",
                "Lv. {0}",
                requiredLevel);
        }

        private static string ResolveSlotLabel(GameLanguage lang, EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.ShipWeapon:
                case EquipmentSlot.ShipArmor:
                case EquipmentSlot.ShipModule:
                case EquipmentSlot.ShipRegenAi:
                    return SanitizeUiText(EquipmentManager.GetSlotDisplayName(slot));
                default:
                    return GlobalMarketLocalization.EquipSlotLabel(lang, slot);
            }
        }

        private static string ResolveShortInspectButtonText(GameLanguage lang)
        {
            return GlobalMarketLocalization.Get(lang, "market.equip.inspect", "Inspecionar", "Inspect").ToUpperInvariant();
        }

        private static void ApplyQualityNameClass(Label label, string qMod)
        {
            if (label == null)
                return;

            label.RemoveFromClassList("gm-listing-name--normal");
            label.RemoveFromClassList("gm-listing-name--silver");
            label.RemoveFromClassList("gm-listing-name--gold");
            label.RemoveFromClassList("gm-listing-name--cosmic");
            label.AddToClassList("gm-listing-name--" + qMod);
        }

        private static string SanitizeUiText(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return string.Empty;

            var sb = new System.Text.StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                int cp = char.IsHighSurrogate(raw, i) && i + 1 < raw.Length && char.IsLowSurrogate(raw, i + 1)
                    ? char.ConvertToUtf32(raw, i++)
                    : raw[i];
                if (cp >= 0x1F000
                    || cp == 0xFE0F
                    || (cp >= 0x2300 && cp <= 0x23FF)
                    || (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605)
                    || (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726)
                    || (cp >= 0x27F0 && cp <= 0x27FF)
                    || (cp >= 0x2900 && cp <= 0x2BFF)
                    || cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                    || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                {
                    continue;
                }
                sb.Append(cp <= 0xFFFF ? ((char)cp).ToString() : char.ConvertFromUtf32(cp));
            }
            return sb.ToString().Trim();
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
            if (tab >= TabOrders) return TabOrders;
            return tab;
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
