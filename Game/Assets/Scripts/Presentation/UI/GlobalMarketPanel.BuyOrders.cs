using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Market;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed partial class GlobalMarketPanel
    {
        private static readonly int[] OrderDurationOptionsHours = { 24, 48, 72, 168 };
        private const int MaxOrderCatalogDisplayRows = 60;
        private const string OrderSearchFocusKey = "GlobalMarketOrderItemSearch";
        private const string OrderQtyFocusKey = "GlobalMarketOrderQty";
        private const string OrderUnitOfferFocusKey = "GlobalMarketOrderUnitOffer";
        private const string OrderFillFocusPrefix = "GlobalMarketOrderFill_";

        private static readonly Color OrderObsidianRowBg = new Color(0.071f, 0.063f, 0.047f, 1f);
        private static readonly Color OrderObsidianRowSelectedBg = new Color(0.114f, 0.098f, 0.067f, 1f);
        private static readonly Color OrderAmberText = new Color(0.910f, 0.608f, 0.208f, 1f);
        private static readonly Color OrderGoldBorder = new Color(0.847f, 0.706f, 0.424f, 0.78f);

        private bool _orderUiBuilt;
        private GameLanguage _orderLastLanguage = (GameLanguage)(-1);
        private bool _orderCatalogLoaded;
        private readonly List<ItemDefinition> _orderTradableCatalog = new List<ItemDefinition>(256);
        private readonly List<string> _orderRowFocusKeys = new List<string>(32);
        private readonly Dictionary<string, string> _orderFillQtyByOrderId = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _orderBusyOrderIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<int, Button> _orderDurationChips = new Dictionary<int, Button>(4);

        private string _orderSearchText = string.Empty;
        private ItemDefinition _orderSelectedDef;
        private string _orderQtyText = "1";
        private string _orderUnitOfferText = "10";
        private int _orderDurationHours = 168;
        private bool _isSubmittingBuyOrder;

        private Label _orderFormTitleLabel;
        private TextField _orderSearchField;
        private Label _orderSearchPlaceholder;
        private Button _orderSearchClearBtn;
        private ScrollView _orderCatalogScroll;
        private Label _orderCatalogHintLabel;
        private VisualElement _orderSelectedBox;
        private Image _orderSelectedIcon;
        private Label _orderSelectedNameLabel;
        private Label _orderSelectedMetaLabel;
        private VisualElement _orderSelectedWishHost;
        private Label _orderQtyTitleLabel;
        private TextField _orderQtyField;
        private Label _orderUnitOfferTitleLabel;
        private TextField _orderUnitOfferField;
        private Label _orderDurationTitleLabel;
        private VisualElement _orderEscrowBox;
        private Label _orderEscrowTitleLabel;
        private Label _orderEscrowValueLabel;
        private Label _orderEscrowStatusLabel;
        private Label _orderFeeNoteLabel;
        private Button _orderCreateBtn;
        private Label _orderCreateBtnLabel;

        private Label _orderListTitleLabel;
        private Label _orderListCountLabel;
        private Button _orderRefreshBtn;
        private ScrollView _orderListScroll;

        partial void BuildBuyOrdersTabView(VisualElement container)
        {
            if (container == null)
                return;

            ReleaseOrderRowInputFocus();
            container.Clear();
            _orderDurationChips.Clear();

            var root = new VisualElement { name = "GlobalMarketOrdersRoot" };
            root.AddToClassList("gm-order-root");
            container.Add(root);

            var split = new VisualElement { name = "GlobalMarketOrdersSplit" };
            split.AddToClassList("gm-order-split");
            root.Add(split);

            BuildOrderComposerColumn(split);
            BuildOrderListColumn(split);

            _orderUiBuilt = true;
            _orderLastLanguage = (GameLanguage)(-1);
            EnsureOrderTradableCatalog();
            ApplyOrderLocalizedLabels(ResolveLanguage());
            RenderOrderCatalogList();
            SyncOrderSelectedPreview();
            UpdateOrderDurationChipVisuals();
            UpdateOrderEscrowSummary();
        }

        partial void RefreshBuyOrdersTabView()
        {
            if (!_orderUiBuilt || _orderListScroll == null)
                return;

            GameLanguage lang = ResolveLanguage();
            if (_orderLastLanguage != lang)
            {
                ApplyOrderLocalizedLabels(lang);
            }

            EnsureOrderTradableCatalog();
            RenderOrderCatalogList();
            SyncOrderSelectedPreview();
            UpdateOrderDurationChipVisuals();
            UpdateOrderEscrowSummary();
            RenderActiveBuyOrdersList(lang);
        }

        private void BuildOrderComposerColumn(VisualElement split)
        {
            var col = new VisualElement { name = "GlobalMarketOrderFormCol" };
            col.AddToClassList("gm-order-form-col");
            split.Add(col);

            // Header with order PNG icon
            var head = new VisualElement { name = "GlobalMarketOrderFormHead" };
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.flexShrink = 0f;
            head.style.marginBottom = 8f;
            col.Add(head);

            Image headIcon = CreateOrderPngImage(IconOrder, 18f, "GlobalMarketOrderFormIcon");
            headIcon.style.marginRight = 7f;
            head.Add(headIcon);

            _orderFormTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GlobalMarketOrderFormTitle");
            _orderFormTitleLabel.style.marginBottom = 0f;
            _orderFormTitleLabel.style.fontSize = 12f;
            _orderFormTitleLabel.style.color = ColorGold;
            head.Add(_orderFormTitleLabel);

            // Tradable catalog search bar (reuses shell widget + TrackInputFocus)
            VisualElement searchWrap = BuildSearchBar(
                OrderSearchFocusKey,
                out _orderSearchField,
                out _orderSearchPlaceholder,
                out _orderSearchClearBtn,
                OnOrderSearchChanged,
                ClearOrderSearch);
            searchWrap.style.marginBottom = 6f;
            searchWrap.style.flexShrink = 0f;
            col.Add(searchWrap);

            // Compact scrollable tradable item picker
            _orderCatalogScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketOrderCatalogScroll" };
            _orderCatalogScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _orderCatalogScroll.style.flexGrow = 1f;
            _orderCatalogScroll.style.flexShrink = 1f;
            _orderCatalogScroll.style.minHeight = 76f;
            _orderCatalogScroll.style.maxHeight = 170f;
            _orderCatalogScroll.style.marginBottom = 4f;
            _orderCatalogScroll.style.paddingLeft = 4f;
            _orderCatalogScroll.style.paddingRight = 4f;
            _orderCatalogScroll.style.paddingTop = 4f;
            _orderCatalogScroll.style.paddingBottom = 4f;
            _orderCatalogScroll.style.borderTopWidth = 1f;
            _orderCatalogScroll.style.borderRightWidth = 1f;
            _orderCatalogScroll.style.borderBottomWidth = 1f;
            _orderCatalogScroll.style.borderLeftWidth = 1f;
            _orderCatalogScroll.style.borderTopColor = ColorObsidianBorder;
            _orderCatalogScroll.style.borderRightColor = ColorObsidianBorder;
            _orderCatalogScroll.style.borderBottomColor = ColorObsidianBorder;
            _orderCatalogScroll.style.borderLeftColor = ColorObsidianBorder;
            _orderCatalogScroll.style.borderTopLeftRadius = 6f;
            _orderCatalogScroll.style.borderTopRightRadius = 6f;
            _orderCatalogScroll.style.borderBottomLeftRadius = 6f;
            _orderCatalogScroll.style.borderBottomRightRadius = 6f;
            _orderCatalogScroll.style.backgroundColor = ColorObsidianWell;
            col.Add(_orderCatalogScroll);

            _orderCatalogHintLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketOrderCatalogHint");
            _orderCatalogHintLabel.style.flexShrink = 0f;
            _orderCatalogHintLabel.style.fontSize = 9.5f;
            _orderCatalogHintLabel.style.color = ColorSubtle;
            _orderCatalogHintLabel.style.marginBottom = 6f;
            col.Add(_orderCatalogHintLabel);

            // Selected item preview box
            _orderSelectedBox = new VisualElement { name = "GlobalMarketOrderSelectedBox" };
            _orderSelectedBox.style.flexDirection = FlexDirection.Row;
            _orderSelectedBox.style.alignItems = Align.Center;
            _orderSelectedBox.style.flexShrink = 0f;
            _orderSelectedBox.style.paddingLeft = 8f;
            _orderSelectedBox.style.paddingRight = 8f;
            _orderSelectedBox.style.paddingTop = 6f;
            _orderSelectedBox.style.paddingBottom = 6f;
            _orderSelectedBox.style.marginBottom = 8f;
            _orderSelectedBox.style.borderTopWidth = 1f;
            _orderSelectedBox.style.borderRightWidth = 1f;
            _orderSelectedBox.style.borderBottomWidth = 1f;
            _orderSelectedBox.style.borderLeftWidth = 2f;
            _orderSelectedBox.style.borderTopColor = ColorObsidianBorder;
            _orderSelectedBox.style.borderRightColor = ColorObsidianBorder;
            _orderSelectedBox.style.borderBottomColor = ColorObsidianBorder;
            _orderSelectedBox.style.borderLeftColor = ColorGold;
            _orderSelectedBox.style.borderTopLeftRadius = 6f;
            _orderSelectedBox.style.borderTopRightRadius = 6f;
            _orderSelectedBox.style.borderBottomLeftRadius = 6f;
            _orderSelectedBox.style.borderBottomRightRadius = 6f;
            _orderSelectedBox.style.backgroundColor = OrderObsidianRowBg;
            col.Add(_orderSelectedBox);

            _orderSelectedIcon = CreateOrderPngImage(IconFallbackItem, 28f, "GlobalMarketOrderSelectedIcon");
            _orderSelectedIcon.style.marginRight = 8f;
            _orderSelectedBox.Add(_orderSelectedIcon);

            var selInfo = new VisualElement();
            selInfo.style.flexGrow = 1f;
            selInfo.style.flexShrink = 1f;
            selInfo.style.minWidth = 0f;
            _orderSelectedBox.Add(selInfo);

            _orderSelectedNameLabel = CreateGuardedLabel("-", "gm-listing-name", "GlobalMarketOrderSelectedName");
            _orderSelectedNameLabel.style.fontSize = 11.5f;
            _orderSelectedNameLabel.style.color = ColorIvory;
            _orderSelectedNameLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _orderSelectedNameLabel.style.overflow = Overflow.Hidden;
            _orderSelectedNameLabel.style.textOverflow = TextOverflow.Ellipsis;
            selInfo.Add(_orderSelectedNameLabel);

            _orderSelectedMetaLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketOrderSelectedMeta");
            _orderSelectedMetaLabel.style.fontSize = 9.5f;
            _orderSelectedMetaLabel.style.color = ColorMuted;
            selInfo.Add(_orderSelectedMetaLabel);

            _orderSelectedWishHost = new VisualElement { name = "GlobalMarketOrderSelectedWishHost" };
            _orderSelectedWishHost.style.flexShrink = 0f;
            _orderSelectedWishHost.style.marginLeft = 6f;
            _orderSelectedBox.Add(_orderSelectedWishHost);

            // Side-by-side Quantity and Unit Offer (TextField parsed strictly as positive int)
            var inputsRow = new VisualElement { name = "GlobalMarketOrderInputsRow" };
            inputsRow.style.flexDirection = FlexDirection.Row;
            inputsRow.style.alignItems = Align.FlexStart;
            inputsRow.style.flexShrink = 0f;
            inputsRow.style.marginBottom = 8f;
            col.Add(inputsRow);

            var qtyCol = new VisualElement();
            qtyCol.style.flexGrow = 1f;
            qtyCol.style.flexShrink = 1f;
            qtyCol.style.flexBasis = 0f;
            qtyCol.style.minWidth = 0f;
            qtyCol.style.marginRight = 6f;
            inputsRow.Add(qtyCol);

            _orderQtyTitleLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketOrderQtyLabel");
            _orderQtyTitleLabel.style.fontSize = 10f;
            _orderQtyTitleLabel.style.color = ColorMuted;
            _orderQtyTitleLabel.style.marginBottom = 3f;
            qtyCol.Add(_orderQtyTitleLabel);

            _orderQtyField = new TextField { name = "GlobalMarketOrderQtyField", value = _orderQtyText };
            _orderQtyField.isDelayed = false;
            TrackInputFocus(_orderQtyField, OrderQtyFocusKey);
            _orderQtyField.RegisterValueChangedCallback(evt =>
            {
                _orderQtyText = evt.newValue ?? string.Empty;
                UpdateOrderEscrowSummary();
            });
            qtyCol.Add(_orderQtyField);

            var offerCol = new VisualElement();
            offerCol.style.flexGrow = 1f;
            offerCol.style.flexShrink = 1f;
            offerCol.style.flexBasis = 0f;
            offerCol.style.minWidth = 0f;
            inputsRow.Add(offerCol);

            var offerTitleRow = new VisualElement();
            offerTitleRow.style.flexDirection = FlexDirection.Row;
            offerTitleRow.style.alignItems = Align.Center;
            offerTitleRow.style.marginBottom = 3f;
            offerCol.Add(offerTitleRow);

            Image offerCoin = CreateOrderPngImage(IconCoin, 12f, "GlobalMarketOrderOfferCoin");
            offerCoin.style.marginRight = 4f;
            offerTitleRow.Add(offerCoin);

            _orderUnitOfferTitleLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketOrderUnitOfferLabel");
            _orderUnitOfferTitleLabel.style.fontSize = 10f;
            _orderUnitOfferTitleLabel.style.color = ColorMuted;
            offerTitleRow.Add(_orderUnitOfferTitleLabel);

            _orderUnitOfferField = new TextField { name = "GlobalMarketOrderUnitOfferField", value = _orderUnitOfferText };
            _orderUnitOfferField.isDelayed = false;
            TrackInputFocus(_orderUnitOfferField, OrderUnitOfferFocusKey);
            _orderUnitOfferField.RegisterValueChangedCallback(evt =>
            {
                _orderUnitOfferText = evt.newValue ?? string.Empty;
                UpdateOrderEscrowSummary();
            });
            offerCol.Add(_orderUnitOfferField);

            // Duration chips (24h, 48h, 72h, 168h)
            var durTitleRow = new VisualElement();
            durTitleRow.style.flexDirection = FlexDirection.Row;
            durTitleRow.style.alignItems = Align.Center;
            durTitleRow.style.flexShrink = 0f;
            durTitleRow.style.marginBottom = 4f;
            col.Add(durTitleRow);

            Image durClock = CreateOrderPngImage(IconClock, 12f, "GlobalMarketOrderDurationClock");
            durClock.style.marginRight = 4f;
            durTitleRow.Add(durClock);

            _orderDurationTitleLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketOrderDurationLabel");
            _orderDurationTitleLabel.style.fontSize = 10f;
            _orderDurationTitleLabel.style.color = ColorMuted;
            durTitleRow.Add(_orderDurationTitleLabel);

            var chipsRow = new VisualElement { name = "GlobalMarketOrderDurationChips" };
            chipsRow.style.flexDirection = FlexDirection.Row;
            chipsRow.style.flexWrap = Wrap.NoWrap;
            chipsRow.style.alignItems = Align.Center;
            chipsRow.style.flexShrink = 0f;
            chipsRow.style.marginBottom = 8f;
            col.Add(chipsRow);

            for (int i = 0; i < OrderDurationOptionsHours.Length; i++)
            {
                int hours = OrderDurationOptionsHours[i];
                Button chip = CreateGuardedButton(
                    hours + "h",
                    "gm-sell-chip",
                    "GlobalMarketOrderDuration_" + hours + "h",
                    () => SelectOrderDurationHours(hours));
                chip.style.flexGrow = 1f;
                chip.style.flexShrink = 1f;
                chip.style.flexBasis = 0f;
                chip.style.minWidth = 0f;
                chip.style.height = 26f;
                chip.style.marginBottom = 0f;
                chip.style.marginRight = i < OrderDurationOptionsHours.Length - 1 ? 5f : 0f;
                _orderDurationChips[hours] = chip;
                chipsRow.Add(chip);
            }

            // Live escrow summary box (.gm-order-escrow-box)
            _orderEscrowBox = new VisualElement { name = "GlobalMarketOrderEscrowBox" };
            _orderEscrowBox.AddToClassList("gm-order-escrow-box");
            _orderEscrowBox.style.flexDirection = FlexDirection.Column;
            _orderEscrowBox.style.alignItems = Align.Stretch;
            _orderEscrowBox.style.marginBottom = 2f;
            col.Add(_orderEscrowBox);

            var escrowTop = new VisualElement();
            escrowTop.style.flexDirection = FlexDirection.Row;
            escrowTop.style.alignItems = Align.Center;
            escrowTop.style.justifyContent = Justify.SpaceBetween;
            escrowTop.style.width = Length.Percent(100f);
            _orderEscrowBox.Add(escrowTop);

            _orderEscrowTitleLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketOrderEscrowTitle");
            _orderEscrowTitleLabel.style.fontSize = 10.5f;
            _orderEscrowTitleLabel.style.color = ColorMuted;
            escrowTop.Add(_orderEscrowTitleLabel);

            var escrowValWrap = new VisualElement();
            escrowValWrap.style.flexDirection = FlexDirection.Row;
            escrowValWrap.style.alignItems = Align.Center;
            escrowTop.Add(escrowValWrap);

            Image escrowCoin = CreateOrderPngImage(IconCoin, 14f, "GlobalMarketOrderEscrowCoin");
            escrowCoin.style.marginRight = 5f;
            escrowValWrap.Add(escrowCoin);

            _orderEscrowValueLabel = CreateGuardedLabel(FormatSob(0), "gm-listing-name", "GlobalMarketOrderEscrowValue");
            _orderEscrowValueLabel.style.fontSize = 12.5f;
            _orderEscrowValueLabel.style.color = ColorGold;
            escrowValWrap.Add(_orderEscrowValueLabel);

            _orderEscrowStatusLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketOrderEscrowStatus");
            _orderEscrowStatusLabel.style.fontSize = 9.5f;
            _orderEscrowStatusLabel.style.marginTop = 3f;
            _orderEscrowStatusLabel.style.color = ColorSubtle;
            _orderEscrowBox.Add(_orderEscrowStatusLabel);

            // Fee note (.gm-order-note)
            _orderFeeNoteLabel = CreateGuardedLabel(string.Empty, "gm-order-note", "GlobalMarketOrderFeeNote");
            col.Add(_orderFeeNoteLabel);

            // Create Buy Order button
            _orderCreateBtn = new Button(OnClickCreateBuyOrder)
            {
                name = "GlobalMarketOrderCreateBtn",
                text = string.Empty
            };
            _orderCreateBtn.AddToClassList("gm-order-btn-fulfill");
            _orderCreateBtn.AddToClassList(StyledGuardClass);
            _orderCreateBtn.style.marginLeft = 0f;
            _orderCreateBtn.style.marginTop = 2f;
            _orderCreateBtn.style.height = 34f;
            _orderCreateBtn.style.width = Length.Percent(100f);

            _orderCreateBtnLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketOrderCreateBtnLabel");
            _orderCreateBtnLabel.pickingMode = PickingMode.Ignore;
            _orderCreateBtnLabel.style.marginTop = 0f;
            _orderCreateBtnLabel.style.marginBottom = 0f;
            _orderCreateBtnLabel.style.fontSize = 11f;
            _orderCreateBtnLabel.style.color = new Color(0.020f, 0.020f, 0.020f, 1f);
            _orderCreateBtn.Add(_orderCreateBtnLabel);
            col.Add(_orderCreateBtn);
        }

        private void BuildOrderListColumn(VisualElement split)
        {
            var col = new VisualElement { name = "GlobalMarketOrderListCol" };
            col.AddToClassList("gm-order-list-col");
            split.Add(col);

            var head = new VisualElement { name = "GlobalMarketOrderListHead" };
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.flexShrink = 0f;
            head.style.marginBottom = 8f;
            col.Add(head);

            var headLeft = new VisualElement();
            headLeft.style.flexDirection = FlexDirection.Row;
            headLeft.style.alignItems = Align.Center;
            head.Add(headLeft);

            Image headIcon = CreateOrderPngImage(IconOrder, 18f, "GlobalMarketOrderListIcon");
            headIcon.style.marginRight = 7f;
            headLeft.Add(headIcon);

            _orderListTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GlobalMarketOrderListTitle");
            _orderListTitleLabel.style.marginBottom = 0f;
            _orderListTitleLabel.style.fontSize = 12f;
            _orderListTitleLabel.style.color = ColorIvory;
            headLeft.Add(_orderListTitleLabel);

            _orderListCountLabel = CreateGuardedLabel("0", "gm-tab-badge", "GlobalMarketOrderListCount");
            _orderListCountLabel.style.marginLeft = 8f;
            headLeft.Add(_orderListCountLabel);

            _orderRefreshBtn = CreateIconButton(
                "GlobalMarketOrderRefreshBtn",
                "gm-icon-btn",
                IconRefresh,
                14f,
                () => Service?.RefreshBuyOrders());
            _orderRefreshBtn.style.width = 28f;
            _orderRefreshBtn.style.height = 28f;
            head.Add(_orderRefreshBtn);

            _orderListScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalMarketOrderListScroll" };
            _orderListScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _orderListScroll.style.flexGrow = 1f;
            _orderListScroll.style.flexShrink = 1f;
            _orderListScroll.style.minHeight = 0f;
            col.Add(_orderListScroll);
        }

        private void ApplyOrderLocalizedLabels(GameLanguage lang)
        {
            _orderLastLanguage = lang;

            if (_orderFormTitleLabel != null)
                _orderFormTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.order.create", "Criar Ordem", "Place Order").ToUpperInvariant();
            if (_orderSearchPlaceholder != null)
                _orderSearchPlaceholder.text = GlobalMarketLocalization.Get(lang, "market.search.placeholder", "Buscar item...", "Search item...");
            if (_orderSearchClearBtn != null)
                _orderSearchClearBtn.text = GlobalMarketLocalization.Get(lang, "market.search.clear", "Limpar", "Clear");
            if (_orderQtyTitleLabel != null)
                _orderQtyTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.order.qty", "Quantidade", "Quantity");
            if (_orderUnitOfferTitleLabel != null)
                _orderUnitOfferTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.order.unit_offer", "Oferta Unit.", "Unit Offer");
            if (_orderDurationTitleLabel != null)
                _orderDurationTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.auction.duration_h", "Duracao (h)", "Duration (h)");
            if (_orderEscrowTitleLabel != null)
                _orderEscrowTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.order.escrow_total", "Total em Custodia", "Escrow Total");
            if (_orderFeeNoteLabel != null)
                _orderFeeNoteLabel.text = GlobalMarketLocalization.Get(lang, "market.order.fee_note", "Taxa de 5% descontada do vendedor.", "5% fee deducted from seller proceeds.");
            if (_orderCreateBtnLabel != null)
                _orderCreateBtnLabel.text = GlobalMarketLocalization.Get(lang, "market.order.create", "Criar Ordem", "Place Order").ToUpperInvariant();
            if (_orderListTitleLabel != null)
                _orderListTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.order.title", "Ordens de Compra", "Buy Orders").ToUpperInvariant();
        }

        private void EnsureOrderTradableCatalog()
        {
            if (_orderCatalogLoaded && _orderTradableCatalog.Count > 0)
                return;

            _orderTradableCatalog.Clear();
            IEnumerable<ItemDefinition> all = ItemCatalog.All;
            if (all != null)
            {
                foreach (ItemDefinition def in all)
                {
                    if (def == null || string.IsNullOrWhiteSpace(def.Id))
                        continue;
                    if (!GlobalMarketRules.CanListOnMarket(def, out _))
                        continue;
                    _orderTradableCatalog.Add(def);
                }
            }

            _orderTradableCatalog.Sort((a, b) =>
            {
                string na = !string.IsNullOrWhiteSpace(a.Name) ? a.Name : a.Id;
                string nb = !string.IsNullOrWhiteSpace(b.Name) ? b.Name : b.Id;
                int cmp = string.Compare(na, nb, StringComparison.OrdinalIgnoreCase);
                if (cmp != 0)
                    return cmp;
                return string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
            });

            _orderCatalogLoaded = _orderTradableCatalog.Count > 0;
            if (_orderSelectedDef == null && _orderTradableCatalog.Count > 0)
            {
                _orderSelectedDef = _orderTradableCatalog[0];
                int defaultOffer = _orderSelectedDef.BasePrice > 0
                    ? ClampUnitPrice(_orderSelectedDef.BasePrice)
                    : 10;
                _orderUnitOfferText = defaultOffer.ToString(CultureInfo.InvariantCulture);
                if (_orderUnitOfferField != null)
                    _orderUnitOfferField.SetValueWithoutNotify(_orderUnitOfferText);
            }
        }

        private void OnOrderSearchChanged(string value)
        {
            _orderSearchText = value ?? string.Empty;
            UpdateSearchOverlay(_orderSearchPlaceholder, _orderSearchClearBtn, _orderSearchText);
            RenderOrderCatalogList();
        }

        private void ClearOrderSearch()
        {
            _orderSearchText = string.Empty;
            if (_orderSearchField != null)
                _orderSearchField.SetValueWithoutNotify(string.Empty);
            UpdateSearchOverlay(_orderSearchPlaceholder, _orderSearchClearBtn, _orderSearchText);
            RenderOrderCatalogList();
        }

        private void RenderOrderCatalogList()
        {
            if (_orderCatalogScroll == null)
                return;

            _orderCatalogScroll.Clear();
            GameLanguage lang = ResolveLanguage();
            string query = (_orderSearchText ?? string.Empty).Trim();

            int totalMatches = 0;
            int rendered = 0;
            for (int i = 0; i < _orderTradableCatalog.Count; i++)
            {
                ItemDefinition def = _orderTradableCatalog[i];
                if (def == null)
                    continue;

                string displayName = !string.IsNullOrWhiteSpace(def.Name) ? def.Name : def.Id;
                if (!string.IsNullOrEmpty(query))
                {
                    bool matchName = displayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchId = def.Id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchName && !matchId)
                        continue;
                }

                totalMatches++;
                if (rendered >= MaxOrderCatalogDisplayRows)
                    continue;

                rendered++;
                bool selected = _orderSelectedDef != null &&
                                string.Equals(_orderSelectedDef.Id, def.Id, StringComparison.OrdinalIgnoreCase);
                ItemDefinition captured = def;

                var btn = new Button(() => SelectOrderCatalogItem(captured))
                {
                    name = "GlobalMarketOrderPick_" + def.Id,
                    text = string.Empty
                };
                btn.AddToClassList(StyledGuardClass);
                btn.style.flexDirection = FlexDirection.Row;
                btn.style.alignItems = Align.Center;
                btn.style.justifyContent = Justify.FlexStart;
                btn.style.flexShrink = 0f;
                btn.style.height = 28f;
                btn.style.marginBottom = 2f;
                btn.style.paddingLeft = 6f;
                btn.style.paddingRight = 6f;
                btn.style.paddingTop = 2f;
                btn.style.paddingBottom = 2f;
                btn.style.borderTopWidth = 1f;
                btn.style.borderRightWidth = 1f;
                btn.style.borderBottomWidth = 1f;
                btn.style.borderLeftWidth = selected ? 2f : 1f;
                btn.style.borderTopColor = selected ? OrderGoldBorder : ColorObsidianDivider;
                btn.style.borderRightColor = selected ? OrderGoldBorder : ColorObsidianDivider;
                btn.style.borderBottomColor = selected ? OrderGoldBorder : ColorObsidianDivider;
                btn.style.borderLeftColor = selected ? ColorGold : ColorObsidianDivider;
                btn.style.borderTopLeftRadius = 5f;
                btn.style.borderTopRightRadius = 5f;
                btn.style.borderBottomLeftRadius = 5f;
                btn.style.borderBottomRightRadius = 5f;
                btn.style.backgroundColor = selected ? OrderObsidianRowSelectedBg : OrderObsidianRowBg;

                Image icon = CreateOrderPngImage(def.GetThumbnailResourcePath(), 18f, btn.name + "_Icon");
                icon.style.marginRight = 6f;
                btn.Add(icon);

                Label nameLbl = CreateGuardedLabel(SanitizeUiText(displayName), "gm-subtitle", btn.name + "_Name");
                nameLbl.pickingMode = PickingMode.Ignore;
                nameLbl.style.flexGrow = 1f;
                nameLbl.style.flexShrink = 1f;
                nameLbl.style.minWidth = 0f;
                nameLbl.style.marginTop = 0f;
                nameLbl.style.fontSize = 10.5f;
                nameLbl.style.color = selected ? ColorGold : ColorIvory;
                nameLbl.style.whiteSpace = WhiteSpace.NoWrap;
                nameLbl.style.overflow = Overflow.Hidden;
                nameLbl.style.textOverflow = TextOverflow.Ellipsis;
                btn.Add(nameLbl);

                _orderCatalogScroll.Add(btn);
            }

            if (_orderCatalogHintLabel != null)
            {
                if (totalMatches <= 0)
                {
                    _orderCatalogHintLabel.text = GlobalMarketLocalization.Get(lang, "market.err.invalid_item", "Item indisponivel.", "Unavailable item.");
                }
                else if (totalMatches > MaxOrderCatalogDisplayRows)
                {
                    _orderCatalogHintLabel.text = rendered.ToString(CultureInfo.InvariantCulture) + " / " + totalMatches.ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    _orderCatalogHintLabel.text = totalMatches.ToString("N0", CultureInfo.InvariantCulture);
                }
            }
        }

        private void SelectOrderCatalogItem(ItemDefinition def)
        {
            if (def == null)
                return;

            _orderSelectedDef = def;
            if (def.BasePrice > 0)
            {
                int suggested = ClampUnitPrice(def.BasePrice);
                _orderUnitOfferText = suggested.ToString(CultureInfo.InvariantCulture);
                if (_orderUnitOfferField != null)
                    _orderUnitOfferField.SetValueWithoutNotify(_orderUnitOfferText);
            }

            RenderOrderCatalogList();
            SyncOrderSelectedPreview();
            UpdateOrderEscrowSummary();
        }

        private void SyncOrderSelectedPreview()
        {
            if (_orderSelectedBox == null)
                return;

            GameLanguage lang = ResolveLanguage();
            if (_orderSelectedDef == null)
            {
                if (_orderSelectedIcon != null)
                    _orderSelectedIcon.image = LoadIcon(IconFallbackItem);
                if (_orderSelectedNameLabel != null)
                    _orderSelectedNameLabel.text = "-";
                if (_orderSelectedMetaLabel != null)
                    _orderSelectedMetaLabel.text = GlobalMarketLocalization.Get(lang, "market.err.invalid_item", "Item indisponivel.", "Select a tradable item.");
                if (_orderSelectedWishHost != null)
                    _orderSelectedWishHost.Clear();
                return;
            }

            string displayName = !string.IsNullOrWhiteSpace(_orderSelectedDef.Name)
                ? SanitizeUiText(_orderSelectedDef.Name)
                : _orderSelectedDef.Id;
            MarketCategory cat = GlobalMarketRules.ClassifyItem(_orderSelectedDef);
            int owned = GetOrderOwnedNormalQty(_orderSelectedDef.Id);

            if (_orderSelectedIcon != null)
                _orderSelectedIcon.image = LoadIcon(_orderSelectedDef.GetThumbnailResourcePath());
            if (_orderSelectedNameLabel != null)
                _orderSelectedNameLabel.text = displayName;
            if (_orderSelectedMetaLabel != null)
                _orderSelectedMetaLabel.text = GlobalMarketLocalization.GetCategoryLabel(cat, lang) + "  x" + owned.ToString("N0", CultureInfo.InvariantCulture);

            if (_orderSelectedWishHost != null)
            {
                _orderSelectedWishHost.Clear();
                int refPrice = TryParseOrderPositiveInt(_orderUnitOfferText, GlobalMarketRules.MaxUnitPriceSob, out int parsedOffer)
                    ? parsedOffer
                    : Math.Max(0, _orderSelectedDef.BasePrice);
                AttachWishlistStarControl(_orderSelectedWishHost, _orderSelectedDef.Id, displayName, refPrice, compact: true);
            }
        }

        private void SelectOrderDurationHours(int hours)
        {
            _orderDurationHours = hours;
            UpdateOrderDurationChipVisuals();
        }

        private void UpdateOrderDurationChipVisuals()
        {
            foreach (KeyValuePair<int, Button> kv in _orderDurationChips)
            {
                bool active = kv.Key == _orderDurationHours;
                SetClassEnabled(kv.Value, "gm-sell-chip--active", active);
            }
        }

        private void UpdateOrderEscrowSummary()
        {
            if (_orderEscrowValueLabel == null || _orderEscrowStatusLabel == null || _orderCreateBtn == null)
                return;

            GameLanguage lang = ResolveLanguage();
            bool hasItem = _orderSelectedDef != null && GlobalMarketRules.CanListOnMarket(_orderSelectedDef, out _);
            bool validQty = TryParseOrderPositiveInt(_orderQtyText, GlobalMarketRules.MaxQuantityPerListing, out int qty);
            bool validOffer = TryParseOrderPositiveInt(_orderUnitOfferText, GlobalMarketRules.MaxUnitPriceSob, out int unitOffer);
            long escrowSob = (validQty && validOffer)
                ? GlobalMarketExtendedRules.ComputeBuyOrderEscrow(qty, unitOffer)
                : 0L;
            bool validEscrow = validQty && validOffer && escrowSob > 0L && escrowSob <= int.MaxValue;
            long balance = GetCurrentSobBalance();
            bool canAfford = validEscrow && balance >= escrowSob;

            _orderEscrowValueLabel.text = validEscrow ? FormatSob(escrowSob) : "-";

            string statusText;
            Color statusColor;
            Color valueColor;

            if (!hasItem)
            {
                statusText = GlobalMarketLocalization.Get(lang, "market.err.invalid_item", "Item indisponivel.", "Unavailable item.");
                statusColor = ColorErr;
                valueColor = ColorMuted;
            }
            else if (!validQty)
            {
                statusText = GlobalMarketLocalization.Get(lang, "market.err.invalid_quantity", "Quantidade invalida.", "Invalid quantity.");
                statusColor = ColorErr;
                valueColor = ColorMuted;
            }
            else if (!validOffer || !validEscrow)
            {
                statusText = GlobalMarketLocalization.Get(lang, "market.err.invalid_price", "Preco invalido.", "Invalid price.");
                statusColor = ColorErr;
                valueColor = ColorMuted;
            }
            else if (!canAfford)
            {
                statusText = GlobalMarketLocalization.Get(lang, "market.err.insufficient_sob", "SOB insuficiente.", "Insufficient SOB.");
                statusColor = ColorErr;
                valueColor = ColorErr;
            }
            else
            {
                long remainingBalance = balance - escrowSob;
                statusText = qty.ToString("N0", CultureInfo.InvariantCulture) + " x " + FormatSob(unitOffer) +
                             "  |  " + FormatSob(remainingBalance);
                statusColor = ColorOk;
                valueColor = ColorGold;
            }

            _orderEscrowValueLabel.style.color = valueColor;
            _orderEscrowStatusLabel.text = statusText;
            _orderEscrowStatusLabel.style.color = statusColor;

            bool canSubmit = !_isSubmittingBuyOrder && hasItem && validQty && validOffer && validEscrow && canAfford;
            _orderCreateBtn.SetEnabled(canSubmit);
        }

        private void OnClickCreateBuyOrder()
        {
            if (_isSubmittingBuyOrder || Service == null)
                return;

            GameLanguage lang = ResolveLanguage();
            string itemErr = null;
            if (_orderSelectedDef == null || !GlobalMarketRules.CanListOnMarket(_orderSelectedDef, out itemErr))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, string.IsNullOrEmpty(itemErr) ? "market.err.invalid_item" : itemErr), true);
                return;
            }

            if (!TryParseOrderPositiveInt(_orderQtyText, GlobalMarketRules.MaxQuantityPerListing, out int qty))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_quantity"), true);
                return;
            }

            if (!TryParseOrderPositiveInt(_orderUnitOfferText, GlobalMarketRules.MaxUnitPriceSob, out int unitOffer))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_price"), true);
                return;
            }

            long escrowSob = GlobalMarketExtendedRules.ComputeBuyOrderEscrow(qty, unitOffer);
            if (escrowSob <= 0L || escrowSob > int.MaxValue)
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_price"), true);
                return;
            }

            if ((long)GetCurrentSobBalance() < escrowSob)
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.insufficient_sob"), true);
                return;
            }

            int durationHours = Math.Max(
                GlobalMarketExtendedRules.MinAuctionDurationHours,
                Math.Min(GlobalMarketExtendedRules.MaxAuctionDurationHours, _orderDurationHours));

            _isSubmittingBuyOrder = true;
            UpdateOrderEscrowSummary();

            string selectedId = _orderSelectedDef.Id;
            Service.CreateBuyOrder(selectedId, qty, unitOffer, durationHours, (ok, _) =>
            {
                _isSubmittingBuyOrder = false;
                if (ok)
                {
                    _orderQtyText = "1";
                    if (_orderQtyField != null)
                        _orderQtyField.SetValueWithoutNotify(_orderQtyText);
                }
                UpdateHeaderState();
                UpdateOrderEscrowSummary();
                if (IsPanelCurrentlyOpen() && _activeTab == TabOrders)
                    RefreshBuyOrdersTabView();
            });
        }

        private void RenderActiveBuyOrdersList(GameLanguage lang)
        {
            if (_orderListScroll == null)
                return;

            ReleaseOrderRowInputFocus();
            _orderListScroll.Clear();

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            IReadOnlyList<MarketBuyOrder> allOrders = Service != null ? Service.BuyOrders : null;
            int activeCount = 0;

            if (allOrders != null)
            {
                for (int i = 0; i < allOrders.Count; i++)
                {
                    MarketBuyOrder order = allOrders[i];
                    if (order == null || !order.IsActive)
                        continue;
                    if (order.ExpiresAtUnixMs > 0L && nowMs >= order.ExpiresAtUnixMs)
                        continue;

                    activeCount++;
                    _orderListScroll.Add(BuildActiveBuyOrderRow(order, lang, nowMs));
                }
            }

            if (_orderListCountLabel != null)
                _orderListCountLabel.text = activeCount.ToString("N0", CultureInfo.InvariantCulture);

            if (activeCount == 0)
            {
                Label emptyLbl = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, "market.order.empty", "Nenhuma ordem de compra ativa.", "No active buy orders right now."),
                    "gm-order-empty",
                    "GlobalMarketOrderEmptyLabel");
                _orderListScroll.Add(emptyLbl);
            }
        }

        private VisualElement BuildActiveBuyOrderRow(MarketBuyOrder order, GameLanguage lang, long nowMs)
        {
            string orderId = order.Id ?? string.Empty;
            string itemName = SanitizeUiText(ResolveCatalogName(order.ItemId, order.ItemName));
            bool isOwnOrder = IsOwnBuyOrder(order);
            bool isBusy = _orderBusyOrderIds.Contains(orderId);
            int ownedNormalQty = GetOrderOwnedNormalQty(order.ItemId);

            var row = new VisualElement { name = "GlobalMarketOrderRow_" + orderId };
            row.AddToClassList("gm-order-row");

            // Top header row: thumbnail + item title + buyer + wishlist star + duration clock
            var top = new VisualElement { name = row.name + "_Top" };
            top.AddToClassList("gm-order-row-top");
            row.Add(top);

            var topLeft = new VisualElement();
            topLeft.style.flexDirection = FlexDirection.Row;
            topLeft.style.alignItems = Align.Center;
            topLeft.style.flexGrow = 1f;
            topLeft.style.flexShrink = 1f;
            topLeft.style.minWidth = 0f;
            top.Add(topLeft);

            Image itemIcon = CreateOrderPngImage(ResolveItemIconPath(order.ItemId), 30f, row.name + "_Icon");
            itemIcon.style.marginRight = 8f;
            topLeft.Add(itemIcon);

            var titleWrap = new VisualElement();
            titleWrap.style.flexGrow = 1f;
            titleWrap.style.flexShrink = 1f;
            titleWrap.style.minWidth = 0f;
            topLeft.Add(titleWrap);

            Label nameLbl = CreateGuardedLabel(itemName, "gm-listing-name", row.name + "_Name");
            nameLbl.style.fontSize = 12f;
            nameLbl.style.color = ColorIvory;
            nameLbl.style.whiteSpace = WhiteSpace.NoWrap;
            nameLbl.style.overflow = Overflow.Hidden;
            nameLbl.style.textOverflow = TextOverflow.Ellipsis;
            titleWrap.Add(nameLbl);

            string buyerName = !string.IsNullOrWhiteSpace(order.BuyerName) ? SanitizeUiText(order.BuyerName) : "?";
            Label buyerLbl = CreateGuardedLabel(buyerName, "gm-subtitle", row.name + "_Buyer");
            buyerLbl.style.fontSize = 9.5f;
            buyerLbl.style.color = isOwnOrder ? ColorGold : ColorSubtle;
            titleWrap.Add(buyerLbl);

            var topRight = new VisualElement();
            topRight.style.flexDirection = FlexDirection.Row;
            topRight.style.alignItems = Align.Center;
            topRight.style.flexShrink = 0f;
            topRight.style.marginLeft = 8f;
            top.Add(topRight);

            var wishHost = new VisualElement { name = row.name + "_WishHost" };
            wishHost.style.flexShrink = 0f;
            wishHost.style.marginRight = 8f;
            topRight.Add(wishHost);
            AttachWishlistStarControl(wishHost, order.ItemId, itemName, order.UnitOfferSob, compact: true);

            Image clockIcon = CreateOrderPngImage(IconClock, 12f, row.name + "_Clock");
            clockIcon.style.marginRight = 4f;
            topRight.Add(clockIcon);

            string durationText = order.ExpiresAtUnixMs > 0L
                ? (nowMs >= order.ExpiresAtUnixMs
                    ? GlobalMarketLocalization.Get(lang, "market.auction.ended", "Encerrado", "Ended")
                    : GlobalMarketExtendedRules.FormatRemainingDuration(order.ExpiresAtUnixMs, nowMs))
                : "-";
            Label timerLbl = CreateGuardedLabel(durationText, "gm-subtitle", row.name + "_Timer");
            timerLbl.style.marginTop = 0f;
            timerLbl.style.fontSize = 10f;
            timerLbl.style.color = ColorMuted;
            topRight.Add(timerLbl);

            // Metadata line: remaining qty, unit offer, remaining escrow, owned qty
            var meta = new VisualElement { name = row.name + "_Meta" };
            meta.AddToClassList("gm-order-meta");
            row.Add(meta);

            string remPrefix = GlobalMarketLocalization.Get(lang, "market.order.remaining", "Restante", "Remaining");
            Label remLbl = CreateGuardedLabel(
                remPrefix + ": " + order.RemainingQty.ToString("N0", CultureInfo.InvariantCulture) + " / " +
                Math.Max(order.RemainingQty, order.Quantity).ToString("N0", CultureInfo.InvariantCulture),
                "gm-subtitle",
                row.name + "_Remaining");
            remLbl.style.marginTop = 0f;
            remLbl.style.marginRight = 10f;
            meta.Add(remLbl);

            var unitWrap = new VisualElement();
            unitWrap.style.flexDirection = FlexDirection.Row;
            unitWrap.style.alignItems = Align.Center;
            unitWrap.style.marginRight = 10f;
            meta.Add(unitWrap);

            Image unitCoin = CreateOrderPngImage(IconCoin, 12f, row.name + "_UnitCoin");
            unitCoin.style.marginRight = 3f;
            unitWrap.Add(unitCoin);

            string unitPrefix = GlobalMarketLocalization.Get(lang, "market.order.unit_offer", "Oferta Unit.", "Unit Offer");
            Label unitLbl = CreateGuardedLabel(unitPrefix + ": " + FormatSob(order.UnitOfferSob), "gm-subtitle", row.name + "_UnitOffer");
            unitLbl.style.marginTop = 0f;
            unitLbl.style.color = ColorGold;
            unitWrap.Add(unitLbl);

            string escrowPrefix = GlobalMarketLocalization.Get(lang, "market.order.escrow_total", "Total em Custodia", "Escrow Total");
            Label escrowMetaLbl = CreateGuardedLabel(
                escrowPrefix + ": " + FormatSob(order.RemainingEscrowSob),
                "gm-subtitle",
                row.name + "_Escrow");
            escrowMetaLbl.style.marginTop = 0f;
            escrowMetaLbl.style.marginRight = 10f;
            meta.Add(escrowMetaLbl);

            if (!isOwnOrder)
            {
                Label ownedLbl = CreateGuardedLabel(
                    "x" + ownedNormalQty.ToString("N0", CultureInfo.InvariantCulture),
                    "gm-subtitle",
                    row.name + "_Owned");
                ownedLbl.style.marginTop = 0f;
                ownedLbl.style.color = ownedNormalQty > 0 ? ColorOk : ColorSubtle;
                meta.Add(ownedLbl);
            }

            // Action / escrow strip
            var actionBox = new VisualElement { name = row.name + "_ActionBox" };
            actionBox.AddToClassList("gm-order-escrow-box");
            row.Add(actionBox);

            if (isOwnOrder)
            {
                Label refundNote = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, "market.order.mail_refund", "Custodia da ordem devolvida.", "Buy order escrow refunded."),
                    "gm-order-note",
                    row.name + "_RefundNote");
                refundNote.style.flexGrow = 1f;
                refundNote.style.flexShrink = 1f;
                refundNote.style.width = StyleKeyword.Auto;
                refundNote.style.marginTop = 0f;
                refundNote.style.marginBottom = 0f;
                refundNote.style.marginRight = 8f;
                actionBox.Add(refundNote);

                Button cancelBtn = CreateGuardedButton(
                    GlobalMarketLocalization.Get(lang, "market.order.cancel_btn", "Cancelar", "Cancel").ToUpperInvariant(),
                    "gm-order-btn-cancel",
                    row.name + "_CancelBtn",
                    () => OnClickCancelBuyOrder(orderId));
                cancelBtn.SetEnabled(!isBusy);
                actionBox.Add(cancelBtn);
            }
            else
            {
                var fillLeft = new VisualElement();
                fillLeft.style.flexDirection = FlexDirection.Row;
                fillLeft.style.alignItems = Align.Center;
                fillLeft.style.flexGrow = 1f;
                fillLeft.style.flexShrink = 1f;
                fillLeft.style.minWidth = 0f;
                actionBox.Add(fillLeft);

                Label fillTitle = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, "market.order.fulfill_qty", "Qtd. a Vender", "Fill Qty") + ":",
                    "gm-subtitle",
                    row.name + "_FillQtyLabel");
                fillTitle.style.marginTop = 0f;
                fillTitle.style.marginRight = 6f;
                fillTitle.style.fontSize = 10f;
                fillTitle.style.color = ColorMuted;
                fillLeft.Add(fillTitle);

                if (!_orderFillQtyByOrderId.TryGetValue(orderId, out string savedFillQty) || string.IsNullOrEmpty(savedFillQty))
                {
                    savedFillQty = "1";
                    _orderFillQtyByOrderId[orderId] = savedFillQty;
                }

                string focusKey = OrderFillFocusPrefix + orderId;
                _orderRowFocusKeys.Add(focusKey);

                var fillField = new TextField { name = row.name + "_FillQtyField", value = savedFillQty };
                fillField.isDelayed = false;
                fillField.style.width = 64f;
                fillField.style.minWidth = 54f;
                fillField.style.marginRight = 8f;
                TrackInputFocus(fillField, focusKey);
                fillLeft.Add(fillField);

                Label netPreviewLbl = CreateGuardedLabel(string.Empty, "gm-subtitle", row.name + "_NetPreview");
                netPreviewLbl.style.flexGrow = 1f;
                netPreviewLbl.style.flexShrink = 1f;
                netPreviewLbl.style.minWidth = 0f;
                netPreviewLbl.style.marginTop = 0f;
                netPreviewLbl.style.fontSize = 10f;
                fillLeft.Add(netPreviewLbl);

                Button fulfillBtn = CreateGuardedButton(
                    GlobalMarketLocalization.Get(lang, "market.order.fulfill_btn", "Atender", "Fulfill").ToUpperInvariant(),
                    "gm-order-btn-fulfill",
                    row.name + "_FulfillBtn",
                    () => OnClickFulfillBuyOrder(order, fillField.value));
                actionBox.Add(fulfillBtn);

                UpdateRowFillPreview(order, savedFillQty, ownedNormalQty, isBusy, lang, netPreviewLbl, fulfillBtn);

                fillField.RegisterValueChangedCallback(evt =>
                {
                    string nextVal = evt.newValue ?? string.Empty;
                    _orderFillQtyByOrderId[orderId] = nextVal;
                    UpdateRowFillPreview(order, nextVal, GetOrderOwnedNormalQty(order.ItemId), _orderBusyOrderIds.Contains(orderId), ResolveLanguage(), netPreviewLbl, fulfillBtn);
                });
            }

            return row;
        }

        private static void UpdateRowFillPreview(
            MarketBuyOrder order,
            string rawQtyText,
            int ownedNormalQty,
            bool isBusy,
            GameLanguage lang,
            Label previewLbl,
            Button fulfillBtn)
        {
            if (order == null || previewLbl == null || fulfillBtn == null)
                return;

            if (!TryParseOrderPositiveInt(rawQtyText, Math.Max(1, order.RemainingQty), out int fillQty))
            {
                previewLbl.text = GlobalMarketLocalization.Get(lang, "market.err.invalid_quantity", "Quantidade invalida.", "Invalid quantity.");
                previewLbl.style.color = ColorErr;
                fulfillBtn.SetEnabled(false);
                return;
            }

            GlobalMarketExtendedRules.ComputeOrderFillSettlement(fillQty, order.UnitOfferSob, out int grossSob, out int feeSob, out int netSob);
            string netLabel = GlobalMarketLocalization.Get(lang, "market.sell.net", "Voce Recebe", "Net Proceeds");
            string feeText = GlobalMarketLocalization.FormatLang(lang, "market.sell.tax_fmt", "Taxa ({0:0}%)", "Fee ({0:0}%)", GlobalMarketRules.TaxRate * 100f);

            if (ownedNormalQty < fillQty)
            {
                previewLbl.text = netLabel + ": " + FormatSob(netSob) + " (" + feeText + ": -" + FormatSob(feeSob) + ") | " +
                                  GlobalMarketLocalization.Get(lang, "market.err.insufficient_item", "Itens insuficientes.", "Not enough items.");
                previewLbl.style.color = OrderAmberText;
                fulfillBtn.SetEnabled(false);
                return;
            }

            previewLbl.text = FormatSob(grossSob) + "  -" + FormatSob(feeSob) + "  =>  " + netLabel + ": " + FormatSob(netSob);
            previewLbl.style.color = ColorOk;
            fulfillBtn.SetEnabled(!isBusy);
        }

        private void OnClickFulfillBuyOrder(MarketBuyOrder order, string rawQtyText)
        {
            if (order == null || Service == null)
                return;

            string orderId = order.Id ?? string.Empty;
            if (string.IsNullOrEmpty(orderId) || _orderBusyOrderIds.Contains(orderId))
                return;

            GameLanguage lang = ResolveLanguage();
            if (!TryParseOrderPositiveInt(rawQtyText, Math.Max(1, order.RemainingQty), out int fillQty))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_quantity"), true);
                return;
            }

            if (GetOrderOwnedNormalQty(order.ItemId) < fillQty)
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.insufficient_item"), true);
                return;
            }

            _orderBusyOrderIds.Add(orderId);
            if (IsPanelCurrentlyOpen() && _activeTab == TabOrders)
                RefreshBuyOrdersTabView();

            Service.FulfillBuyOrder(orderId, fillQty, (ok, _) =>
            {
                _orderBusyOrderIds.Remove(orderId);
                if (ok)
                {
                    _orderFillQtyByOrderId.Remove(orderId);
                    _sellBagDirty = true;
                }
                UpdateHeaderState();
                if (IsPanelCurrentlyOpen() && _activeTab == TabOrders)
                    RefreshBuyOrdersTabView();
            });
        }

        private void OnClickCancelBuyOrder(string orderId)
        {
            if (Service == null || string.IsNullOrEmpty(orderId) || _orderBusyOrderIds.Contains(orderId))
                return;

            _orderBusyOrderIds.Add(orderId);
            if (IsPanelCurrentlyOpen() && _activeTab == TabOrders)
                RefreshBuyOrdersTabView();

            Service.CancelBuyOrder(orderId, (ok, _) =>
            {
                _orderBusyOrderIds.Remove(orderId);
                if (ok)
                    _orderFillQtyByOrderId.Remove(orderId);
                UpdateHeaderState();
                if (IsPanelCurrentlyOpen() && _activeTab == TabOrders)
                    RefreshBuyOrdersTabView();
            });
        }

        private void ReleaseOrderRowInputFocus()
        {
            for (int i = 0; i < _orderRowFocusKeys.Count; i++)
                ReleaseInputFocus(_orderRowFocusKeys[i]);
            _orderRowFocusKeys.Clear();
        }

        private bool IsOwnBuyOrder(MarketBuyOrder order)
        {
            if (order == null || string.IsNullOrWhiteSpace(order.BuyerAccountId))
                return false;

            string buyerId = order.BuyerAccountId.Trim();
            string myAccount = ResolveCurrentAccountId();
            if (!string.IsNullOrWhiteSpace(myAccount)
                && string.Equals(buyerId, myAccount.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            VpsAccountBackend backend = VpsAccountBackend.ActiveBackend;
            if (backend != null
                && !string.IsNullOrWhiteSpace(backend.ActiveRemoteAccountId)
                && string.Equals(buyerId, backend.ActiveRemoteAccountId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private int GetOrderOwnedNormalQty(string itemId)
        {
            if (_session == null || _session.Inventory == null || string.IsNullOrWhiteSpace(itemId))
                return 0;

            if (_session.ResourceMine != null)
            {
                for (int i = 0; i < DualResources.Length; i++)
                {
                    DualResourceBinding binding = DualResources[i];
                    if (string.Equals(binding.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                        return Math.Max(0, _session.ResourceMine.GetResourceAmount(binding.ResourceType));
                }
            }

            return Math.Max(0, _session.Inventory.GetCount(itemId, ItemQuality.Normal));
        }

        private Image CreateOrderPngImage(string resourcePath, float size, string elementName)
        {
            var img = new Image
            {
                name = elementName,
                image = LoadIcon(resourcePath),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            img.style.width = size;
            img.style.height = size;
            img.style.flexShrink = 0f;
            return img;
        }

        private static bool TryParseOrderPositiveInt(string raw, int maxValue, out int parsed)
        {
            parsed = 0;
            if (string.IsNullOrWhiteSpace(raw) || maxValue < 1)
                return false;

            string trimmed = raw.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (c < '0' || c > '9')
                    return false;
            }

            if (!int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                return false;
            if (value < 1 || value > maxValue)
                return false;

            parsed = value;
            return true;
        }
    }
}
