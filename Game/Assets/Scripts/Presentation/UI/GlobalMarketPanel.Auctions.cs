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
        private static readonly int[] AuctionDurationOptionsHours = { 12, 24, 48, 72 };
        private const string AuctionQtyFocusKey = "auction_qty";
        private const string AuctionStartBidFocusKey = "auction_start_bid";
        private const string AuctionMinIncFocusKey = "auction_min_inc";
        private const string AuctionBuyoutFocusKey = "auction_buyout";
        private const string AuctionBidInputFocusKey = "auction_bid_input";

        private sealed class AuctionTimerBinding
        {
            public VisualElement Pill;
            public Label TextLabel;
            public long EndsAtUnixMs;
        }

        private VisualElement _auctionRoot;
        private Label _auctionFormTitleLabel;
        private Label _auctionBagLabel;
        private ScrollView _auctionBagScroll;
        private VisualElement _auctionSelectedStrip;
        private VisualElement _auctionSelectedIcon;
        private Label _auctionSelectedNameLabel;
        private Label _auctionSelectedOwnedLabel;
        private Label _auctionQtyLabel;
        private TextField _auctionQtyField;
        private Label _auctionStartBidLabel;
        private TextField _auctionStartBidField;
        private Label _auctionMinIncLabel;
        private TextField _auctionMinIncField;
        private Label _auctionBuyoutLabel;
        private TextField _auctionBuyoutField;
        private Label _auctionDurationLabel;
        private readonly Dictionary<int, Button> _auctionDurationButtons = new Dictionary<int, Button>(4);
        private Label _auctionSoftCloseNoteLabel;
        private Label _auctionSellerFeeNoteLabel;
        private Button _auctionCreateBtn;
        private Label _auctionCreateBtnLabel;

        private Label _auctionListTitleLabel;
        private Label _auctionCountLabel;
        private Button _auctionRefreshBtn;
        private Label _auctionRefundNoteLabel;
        private ScrollView _auctionListScroll;

        private readonly List<SellableItemEntry> _auctionSellableItems = new List<SellableItemEntry>(32);
        private readonly Dictionary<string, string> _auctionBidDrafts = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<AuctionTimerBinding> _auctionTimerBindings = new List<AuctionTimerBinding>(32);
        private readonly HashSet<string> _auctionActiveIdsScratch = new HashSet<string>(StringComparer.Ordinal);

        private string _auctionSelectedItemId = string.Empty;
        private int _auctionDurationHours = 24;
        private bool _isSubmittingAuctionCreate;
        private bool _isSubmittingAuctionAction;

        partial void BuildAuctionsTabView(VisualElement container)
        {
            if (container == null)
                return;

            container.Clear();
            _auctionDurationButtons.Clear();
            _auctionTimerBindings.Clear();

            _auctionRoot = new VisualElement { name = "GlobalMarketAuctionRoot" };
            _auctionRoot.AddToClassList("gm-auction-root");
            _auctionRoot.AddToClassList(StyledGuardClass);
            container.Add(_auctionRoot);

            var split = new VisualElement { name = "GlobalMarketAuctionSplit" };
            split.AddToClassList("gm-auction-split");
            split.AddToClassList(StyledGuardClass);
            _auctionRoot.Add(split);

            BuildAuctionFormColumn(split);
            BuildAuctionListColumn(split);

            _auctionRoot.schedule.Execute(UpdateAuctionTimers).Every(1000);
            RefreshAuctionsTabView();
        }

        private void BuildAuctionFormColumn(VisualElement split)
        {
            var formCol = new VisualElement { name = "GlobalMarketAuctionFormCol" };
            formCol.AddToClassList("gm-auction-form-col");
            formCol.AddToClassList(StyledGuardClass);
            split.Add(formCol);

            var header = new VisualElement { name = "GmAuctionFormHeader" };
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.flexShrink = 0f;
            header.style.marginBottom = 8f;
            formCol.Add(header);

            header.Add(CreateAuctionInlineIcon(IconGavel, 16f, 7f));

            _auctionFormTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GmAuctionFormTitle");
            _auctionFormTitleLabel.style.marginBottom = 0f;
            header.Add(_auctionFormTitleLabel);

            var formScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GmAuctionFormScroll" };
            formScroll.style.flexGrow = 1f;
            formScroll.style.flexShrink = 1f;
            formScroll.style.minHeight = 0f;
            formScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            formCol.Add(formScroll);

            _auctionBagLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GmAuctionBagLabel");
            _auctionBagLabel.style.marginTop = 0f;
            _auctionBagLabel.style.marginBottom = 4f;
            formScroll.Add(_auctionBagLabel);

            _auctionBagScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GmAuctionBagScroll" };
            _auctionBagScroll.style.height = 122f;
            _auctionBagScroll.style.flexShrink = 0f;
            _auctionBagScroll.style.marginBottom = 7f;
            _auctionBagScroll.style.paddingLeft = 4f;
            _auctionBagScroll.style.paddingRight = 4f;
            _auctionBagScroll.style.paddingTop = 4f;
            _auctionBagScroll.style.paddingBottom = 4f;
            _auctionBagScroll.style.borderTopLeftRadius = 6f;
            _auctionBagScroll.style.borderTopRightRadius = 6f;
            _auctionBagScroll.style.borderBottomLeftRadius = 6f;
            _auctionBagScroll.style.borderBottomRightRadius = 6f;
            _auctionBagScroll.style.backgroundColor = ColorObsidianWell;
            SetElementBorderColor(_auctionBagScroll, ColorObsidianBorder);
            SetElementBorderWidth(_auctionBagScroll, 1f);
            _auctionBagScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            formScroll.Add(_auctionBagScroll);

            _auctionSelectedStrip = new VisualElement { name = "GmAuctionSelectedStrip" };
            _auctionSelectedStrip.style.flexDirection = FlexDirection.Row;
            _auctionSelectedStrip.style.alignItems = Align.Center;
            _auctionSelectedStrip.style.flexShrink = 0f;
            _auctionSelectedStrip.style.minHeight = 36f;
            _auctionSelectedStrip.style.marginBottom = 8f;
            _auctionSelectedStrip.style.paddingLeft = 8f;
            _auctionSelectedStrip.style.paddingRight = 8f;
            _auctionSelectedStrip.style.paddingTop = 4f;
            _auctionSelectedStrip.style.paddingBottom = 4f;
            _auctionSelectedStrip.style.borderTopLeftRadius = 6f;
            _auctionSelectedStrip.style.borderTopRightRadius = 6f;
            _auctionSelectedStrip.style.borderBottomLeftRadius = 6f;
            _auctionSelectedStrip.style.borderBottomRightRadius = 6f;
            _auctionSelectedStrip.style.backgroundColor = ColorObsidianWell;
            SetElementBorderColor(_auctionSelectedStrip, ColorObsidianDivider);
            SetElementBorderWidth(_auctionSelectedStrip, 1f);
            formScroll.Add(_auctionSelectedStrip);

            _auctionSelectedIcon = new VisualElement { name = "GmAuctionSelectedIcon", pickingMode = PickingMode.Ignore };
            _auctionSelectedIcon.style.width = 24f;
            _auctionSelectedIcon.style.height = 24f;
            _auctionSelectedIcon.style.minWidth = 24f;
            _auctionSelectedIcon.style.minHeight = 24f;
            _auctionSelectedIcon.style.marginRight = 8f;
            _auctionSelectedStrip.Add(_auctionSelectedIcon);

            var selInfo = new VisualElement { pickingMode = PickingMode.Ignore };
            selInfo.style.flexGrow = 1f;
            selInfo.style.flexShrink = 1f;
            selInfo.style.minWidth = 0f;
            _auctionSelectedStrip.Add(selInfo);

            _auctionSelectedNameLabel = CreateGuardedLabel(string.Empty, "gm-listing-name", "GmAuctionSelectedName");
            _auctionSelectedNameLabel.style.fontSize = 11.5f;
            selInfo.Add(_auctionSelectedNameLabel);

            _auctionSelectedOwnedLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GmAuctionSelectedOwned");
            _auctionSelectedOwnedLabel.style.marginTop = 0f;
            _auctionSelectedOwnedLabel.style.fontSize = 10f;
            selInfo.Add(_auctionSelectedOwnedLabel);

            var row1 = new VisualElement { name = "GmAuctionFieldRow1" };
            row1.style.flexDirection = FlexDirection.Row;
            row1.style.flexShrink = 0f;
            row1.style.marginBottom = 6f;
            formScroll.Add(row1);

            row1.Add(BuildAuctionInputCell("GmAuctionQtyCell", "GmAuctionQtyLabel", "GmAuctionQtyField", "1", AuctionQtyFocusKey, 6f, out _auctionQtyLabel, out _auctionQtyField));
            row1.Add(BuildAuctionInputCell("GmAuctionStartBidCell", "GmAuctionStartBidLabel", "GmAuctionStartBidField", "10", AuctionStartBidFocusKey, 0f, out _auctionStartBidLabel, out _auctionStartBidField));

            var row2 = new VisualElement { name = "GmAuctionFieldRow2" };
            row2.style.flexDirection = FlexDirection.Row;
            row2.style.flexShrink = 0f;
            row2.style.marginBottom = 7f;
            formScroll.Add(row2);

            row2.Add(BuildAuctionInputCell("GmAuctionMinIncCell", "GmAuctionMinIncLabel", "GmAuctionMinIncField", "1", AuctionMinIncFocusKey, 6f, out _auctionMinIncLabel, out _auctionMinIncField));
            row2.Add(BuildAuctionInputCell("GmAuctionBuyoutCell", "GmAuctionBuyoutLabel", "GmAuctionBuyoutField", "0", AuctionBuyoutFocusKey, 0f, out _auctionBuyoutLabel, out _auctionBuyoutField));

            _auctionDurationLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GmAuctionDurationLabel");
            _auctionDurationLabel.style.marginTop = 0f;
            _auctionDurationLabel.style.marginBottom = 4f;
            formScroll.Add(_auctionDurationLabel);

            var durationRow = new VisualElement { name = "GmAuctionDurationRow" };
            durationRow.AddToClassList("gm-sell-chip-row");
            durationRow.style.marginBottom = 4f;
            formScroll.Add(durationRow);

            for (int i = 0; i < AuctionDurationOptionsHours.Length; i++)
            {
                int hours = AuctionDurationOptionsHours[i];
                var chip = CreateGuardedButton(
                    hours.ToString(CultureInfo.InvariantCulture) + "h",
                    "gm-sell-chip",
                    "GmAuctionDuration_" + hours,
                    () =>
                    {
                        _auctionDurationHours = hours;
                        UpdateAuctionDurationChips();
                    });
                _auctionDurationButtons[hours] = chip;
                durationRow.Add(chip);
            }
            UpdateAuctionDurationChips();

            _auctionSoftCloseNoteLabel = CreateGuardedLabel(string.Empty, "gm-auction-note", "GmAuctionSoftCloseNote");
            formScroll.Add(_auctionSoftCloseNoteLabel);

            _auctionSellerFeeNoteLabel = CreateGuardedLabel(string.Empty, "gm-auction-note", "GmAuctionSellerFeeNote");
            _auctionSellerFeeNoteLabel.style.marginTop = 0f;
            formScroll.Add(_auctionSellerFeeNoteLabel);

            var footer = new VisualElement { name = "GmAuctionFormFooter" };
            footer.style.flexShrink = 0f;
            footer.style.marginTop = 6f;
            formCol.Add(footer);

            _auctionCreateBtn = new Button(HandleCreateAuctionClicked)
            {
                name = "GmAuctionCreateBtn",
                text = string.Empty
            };
            _auctionCreateBtn.AddToClassList("gm-auction-btn-bid");
            _auctionCreateBtn.AddToClassList(StyledGuardClass);
            _auctionCreateBtn.style.width = Length.Percent(100f);
            _auctionCreateBtn.style.height = 34f;
            _auctionCreateBtn.style.marginLeft = 0f;

            _auctionCreateBtn.Add(CreateAuctionInlineIcon(IconGavel, 13f, 6f));
            _auctionCreateBtnLabel = new Label(string.Empty) { name = "GmAuctionCreateBtnLabel", pickingMode = PickingMode.Ignore };
            _auctionCreateBtn.Add(_auctionCreateBtnLabel);
            footer.Add(_auctionCreateBtn);
        }

        private void BuildAuctionListColumn(VisualElement split)
        {
            var listCol = new VisualElement { name = "GlobalMarketAuctionListCol" };
            listCol.AddToClassList("gm-auction-list-col");
            listCol.AddToClassList(StyledGuardClass);
            split.Add(listCol);

            var header = new VisualElement { name = "GmAuctionListHeader" };
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.flexShrink = 0f;
            header.style.marginBottom = 6f;
            listCol.Add(header);

            var titleGroup = new VisualElement { name = "GmAuctionListTitleGroup" };
            titleGroup.style.flexDirection = FlexDirection.Row;
            titleGroup.style.alignItems = Align.Center;
            titleGroup.style.flexShrink = 1f;
            titleGroup.style.minWidth = 0f;
            header.Add(titleGroup);

            titleGroup.Add(CreateAuctionInlineIcon(IconGavel, 16f, 7f));

            _auctionListTitleLabel = CreateGuardedLabel(string.Empty, "gm-section-title", "GmAuctionListTitle");
            _auctionListTitleLabel.style.marginBottom = 0f;
            titleGroup.Add(_auctionListTitleLabel);

            _auctionCountLabel = CreateGuardedLabel("0", "gm-tab-badge", "GmAuctionCountBadge");
            _auctionCountLabel.style.marginLeft = 8f;
            titleGroup.Add(_auctionCountLabel);

            _auctionRefreshBtn = CreateIconButton(
                "GmAuctionRefreshBtn",
                "gm-icon-btn",
                IconRefresh,
                14f,
                () => Service?.RefreshAuctions());
            header.Add(_auctionRefreshBtn);

            _auctionRefundNoteLabel = CreateGuardedLabel(string.Empty, "gm-auction-note", "GmAuctionRefundNote");
            _auctionRefundNoteLabel.style.marginTop = 0f;
            _auctionRefundNoteLabel.style.marginBottom = 8f;
            listCol.Add(_auctionRefundNoteLabel);

            _auctionListScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GmAuctionListScroll" };
            _auctionListScroll.style.flexGrow = 1f;
            _auctionListScroll.style.flexShrink = 1f;
            _auctionListScroll.style.minHeight = 0f;
            _auctionListScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            listCol.Add(_auctionListScroll);
        }

        private VisualElement BuildAuctionInputCell(
            string cellName,
            string labelName,
            string fieldName,
            string initialValue,
            string focusKey,
            float marginRight,
            out Label labelOut,
            out TextField fieldOut)
        {
            var cell = new VisualElement { name = cellName };
            cell.style.flexGrow = 1f;
            cell.style.flexShrink = 1f;
            cell.style.flexBasis = 0f;
            cell.style.minWidth = 0f;
            cell.style.marginRight = marginRight;

            labelOut = CreateGuardedLabel(string.Empty, "gm-subtitle", labelName);
            labelOut.style.marginTop = 0f;
            labelOut.style.marginBottom = 3f;
            labelOut.style.fontSize = 10f;
            cell.Add(labelOut);

            fieldOut = new TextField { name = fieldName, value = initialValue, isDelayed = false };
            fieldOut.AddToClassList(StyledGuardClass);
            fieldOut.maxLength = 10;
            TrackInputFocus(fieldOut, focusKey);
            cell.Add(fieldOut);

            return cell;
        }

        partial void RefreshAuctionsTabView()
        {
            if (_auctionRoot == null)
                return;

            GameLanguage lang = ResolveLanguage();
            ApplyAuctionLocalizedLabels(lang);
            RefreshAuctionBagPicker(lang);
            UpdateAuctionDurationChips();
            UpdateAuctionCreateButtonState();
            RenderAuctionList(lang);
        }

        private void ApplyAuctionLocalizedLabels(GameLanguage lang)
        {
            string createText = GlobalMarketLocalization.Get(lang, "market.auction.create", "Create Auction", "Create Auction");
            if (_auctionFormTitleLabel != null)
                _auctionFormTitleLabel.text = createText;
            if (_auctionCreateBtnLabel != null)
                _auctionCreateBtnLabel.text = createText.ToUpperInvariant();
            if (_auctionBagLabel != null)
                _auctionBagLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.bag_title", "Tradable Items", "Tradable Items");
            if (_auctionQtyLabel != null)
                _auctionQtyLabel.text = GlobalMarketLocalization.Get(lang, "market.sell.quantity", "Quantity", "Quantity");
            if (_auctionStartBidLabel != null)
                _auctionStartBidLabel.text = GlobalMarketLocalization.Get(lang, "market.auction.start_bid", "Starting Bid", "Starting Bid");
            if (_auctionMinIncLabel != null)
                _auctionMinIncLabel.text = GlobalMarketLocalization.Get(lang, "market.auction.min_inc", "Min Increment", "Min Increment");
            if (_auctionBuyoutLabel != null)
                _auctionBuyoutLabel.text = GlobalMarketLocalization.Get(lang, "market.auction.buyout", "Buyout Price", "Buyout Price") + " (0)";
            if (_auctionDurationLabel != null)
                _auctionDurationLabel.text = GlobalMarketLocalization.Get(lang, "market.auction.duration_h", "Duration (h)", "Duration (h)");
            if (_auctionSoftCloseNoteLabel != null)
                _auctionSoftCloseNoteLabel.text = GlobalMarketLocalization.Get(lang, "market.auction.soft_close_note", "Late bids (under 2m) extend the timer by 2m.", "Late bids (under 2m) extend the timer by 2m.");
            if (_auctionSellerFeeNoteLabel != null)
                _auctionSellerFeeNoteLabel.text = GlobalMarketLocalization.Get(lang, "market.auction.seller_fee_note", "5% fee applies to seller upon settlement.", "5% fee applies to seller upon settlement.");
            if (_auctionListTitleLabel != null)
                _auctionListTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.auction.title", "Auctions", "Auctions");
            if (_auctionRefundNoteLabel != null)
                _auctionRefundNoteLabel.text = GlobalMarketLocalization.Get(lang, "market.auction.outbid_refund_note", "Outbid amounts refund to your market mailbox.", "Outbid amounts refund to your market mailbox.");
        }

        private void RefreshAuctionBagPicker(GameLanguage lang)
        {
            if (_auctionBagScroll == null)
                return;

            RefreshSellBag();
            _auctionSellableItems.Clear();

            for (int i = 0; i < _sellableAll.Count; i++)
            {
                SellableItemEntry entry = _sellableAll[i];
                if (entry == null || entry.Definition == null || entry.OwnedQty <= 0)
                    continue;
                if (entry.Quality != ItemQuality.Normal)
                    continue;
                if (!GlobalMarketRules.CanListOnMarket(entry.Definition, out _))
                    continue;
                _auctionSellableItems.Add(entry);
            }

            SellableItemEntry selected = FindSelectedAuctionEntry();
            if (selected == null && _auctionSellableItems.Count > 0)
            {
                selected = _auctionSellableItems[0];
                _auctionSelectedItemId = selected.ItemId;
            }
            else if (selected == null)
            {
                _auctionSelectedItemId = string.Empty;
            }

            _auctionBagScroll.Clear();
            if (_auctionSellableItems.Count == 0)
            {
                Label emptyBag = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, "market.empty.bag_sellable", "No tradable items in your bag.", "No tradable items in your bag."),
                    "gm-subtitle",
                    "GmAuctionBagEmpty");
                emptyBag.style.whiteSpace = WhiteSpace.Normal;
                emptyBag.style.paddingLeft = 6f;
                emptyBag.style.paddingRight = 6f;
                emptyBag.style.paddingTop = 8f;
                emptyBag.style.paddingBottom = 8f;
                _auctionBagScroll.Add(emptyBag);
            }
            else
            {
                for (int i = 0; i < _auctionSellableItems.Count; i++)
                {
                    SellableItemEntry entry = _auctionSellableItems[i];
                    bool isSelected = selected != null && string.Equals(selected.ItemId, entry.ItemId, StringComparison.OrdinalIgnoreCase);

                    var row = new Button(() =>
                    {
                        _auctionSelectedItemId = entry.ItemId;
                        if (_auctionQtyField != null)
                            _auctionQtyField.SetValueWithoutNotify("1");
                        RefreshAuctionBagPicker(ResolveLanguage());
                        UpdateAuctionCreateButtonState();
                    })
                    {
                        name = "GmAuctionBagItem_" + entry.ItemId,
                        text = string.Empty
                    };
                    row.AddToClassList("gm-bag-item-row");
                    row.AddToClassList(StyledGuardClass);
                    if (isSelected)
                        row.AddToClassList("gm-bag-item-row--selected");
                    row.style.minHeight = 32f;
                    row.style.paddingTop = 3f;
                    row.style.paddingBottom = 3f;
                    row.style.paddingLeft = 6f;
                    row.style.paddingRight = 6f;
                    row.style.marginBottom = 3f;

                    var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                    icon.style.width = 22f;
                    icon.style.height = 22f;
                    icon.style.minWidth = 22f;
                    icon.style.minHeight = 22f;
                    icon.style.marginRight = 6f;
                    SetBackgroundIcon(icon, entry.Definition.GetThumbnailResourcePath());
                    row.Add(icon);

                    Label nameLbl = CreateGuardedLabel(entry.Definition.Name, "gm-listing-name", row.name + "_Name");
                    nameLbl.style.fontSize = 11f;
                    nameLbl.style.flexGrow = 1f;
                    nameLbl.style.flexShrink = 1f;
                    nameLbl.style.minWidth = 0f;
                    nameLbl.pickingMode = PickingMode.Ignore;
                    row.Add(nameLbl);

                    Label qtyLbl = CreateGuardedLabel("x" + entry.OwnedQty.ToString("N0", CultureInfo.InvariantCulture), "gm-listing-qty", row.name + "_Qty");
                    qtyLbl.style.fontSize = 10.5f;
                    qtyLbl.style.marginLeft = 6f;
                    qtyLbl.style.marginRight = 0f;
                    qtyLbl.pickingMode = PickingMode.Ignore;
                    row.Add(qtyLbl);

                    _auctionBagScroll.Add(row);
                }
            }

            UpdateAuctionSelectedStrip(selected, lang);
        }

        private void UpdateAuctionSelectedStrip(SellableItemEntry selected, GameLanguage lang)
        {
            if (_auctionSelectedIcon != null)
            {
                if (selected != null && selected.Definition != null)
                    SetBackgroundIcon(_auctionSelectedIcon, selected.Definition.GetThumbnailResourcePath());
                else
                    _auctionSelectedIcon.style.backgroundImage = StyleKeyword.None;
            }

            if (_auctionSelectedNameLabel != null)
            {
                _auctionSelectedNameLabel.text = selected != null && selected.Definition != null
                    ? selected.Definition.Name
                    : GlobalMarketLocalization.Get(lang, "market.empty.select_item", "Select an item", "Select an item");
                _auctionSelectedNameLabel.style.color = selected != null ? ColorIvory : ColorMuted;
            }

            if (_auctionSelectedOwnedLabel != null)
            {
                _auctionSelectedOwnedLabel.text = selected != null
                    ? GlobalMarketLocalization.FormatLang(lang, "market.sell.available_fmt", "Owned: {0:N0}", "Owned: {0:N0}", selected.OwnedQty)
                    : string.Empty;
            }
        }

        private void UpdateAuctionDurationChips()
        {
            foreach (var kv in _auctionDurationButtons)
            {
                bool active = kv.Key == _auctionDurationHours;
                SetClassEnabled(kv.Value, "gm-sell-chip--active", active);
            }
        }

        private void UpdateAuctionCreateButtonState()
        {
            if (_auctionCreateBtn == null)
                return;

            SellableItemEntry selected = FindSelectedAuctionEntry();
            _auctionCreateBtn.SetEnabled(!_isSubmittingAuctionCreate && selected != null);
        }

        private void RenderAuctionList(GameLanguage lang)
        {
            if (_auctionListScroll == null)
                return;

            _auctionListScroll.Clear();
            _auctionTimerBindings.Clear();
            _auctionActiveIdsScratch.Clear();

            IReadOnlyList<MarketAuction> source = Service != null ? Service.Auctions : null;
            var active = new List<MarketAuction>(source != null ? source.Count : 0);
            if (source != null)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    MarketAuction auction = source[i];
                    if (auction != null && auction.IsActive)
                    {
                        active.Add(auction);
                        if (!string.IsNullOrEmpty(auction.Id))
                            _auctionActiveIdsScratch.Add(auction.Id);
                    }
                }
            }

            PruneAuctionBidDrafts();

            if (_auctionCountLabel != null)
                _auctionCountLabel.text = active.Count.ToString(CultureInfo.InvariantCulture);

            if (active.Count == 0)
            {
                Label emptyLbl = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, "market.auction.empty", "No active auctions right now.", "No active auctions right now."),
                    "gm-auction-empty",
                    "GmAuctionEmpty");
                _auctionListScroll.Add(emptyLbl);
                return;
            }

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            for (int i = 0; i < active.Count; i++)
                _auctionListScroll.Add(BuildAuctionRow(active[i], nowMs, lang));
        }

        private VisualElement BuildAuctionRow(MarketAuction auction, long nowMs, GameLanguage lang)
        {
            string rowId = string.IsNullOrEmpty(auction.Id) ? "unknown" : auction.Id;
            bool isOwn = IsOwnAuction(auction);
            bool isHighBidder = IsCurrentAuctionBidder(auction);
            bool isEnded = auction.EndsAtUnixMs > 0L && nowMs >= auction.EndsAtUnixMs;
            int minNext = GlobalMarketExtendedRules.ComputeMinNextBid(auction);
            string displayName = ResolveCatalogName(auction.ItemId, auction.ItemName);
            ItemDefinition def = ItemCatalog.Get(auction.ItemId);

            var row = new VisualElement { name = "GmAuctionRow_" + rowId };
            row.AddToClassList("gm-auction-row");
            row.AddToClassList(StyledGuardClass);

            // Top row: icon + title/badges | wishlist star + timer pill
            var top = new VisualElement { name = row.name + "_Top" };
            top.AddToClassList("gm-auction-row-top");
            row.Add(top);

            var leftGroup = new VisualElement { name = row.name + "_Left" };
            leftGroup.style.flexDirection = FlexDirection.Row;
            leftGroup.style.alignItems = Align.Center;
            leftGroup.style.flexGrow = 1f;
            leftGroup.style.flexShrink = 1f;
            leftGroup.style.minWidth = 0f;
            top.Add(leftGroup);

            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("gm-listing-icon-wrap");
            iconWrap.style.width = 34f;
            iconWrap.style.height = 34f;
            iconWrap.style.minWidth = 34f;
            iconWrap.style.minHeight = 34f;
            iconWrap.style.marginRight = 9f;
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("gm-listing-icon");
            SetBackgroundIcon(icon, ResolveItemIconPath(auction.ItemId));
            iconWrap.Add(icon);
            leftGroup.Add(iconWrap);

            var titleCol = new VisualElement { name = row.name + "_TitleCol" };
            titleCol.style.flexGrow = 1f;
            titleCol.style.flexShrink = 1f;
            titleCol.style.minWidth = 0f;
            leftGroup.Add(titleCol);

            var nameLine = new VisualElement { name = row.name + "_NameLine" };
            nameLine.style.flexDirection = FlexDirection.Row;
            nameLine.style.alignItems = Align.Center;
            nameLine.style.minWidth = 0f;
            titleCol.Add(nameLine);

            Label nameLbl = CreateGuardedLabel(displayName, "gm-listing-name", row.name + "_Name");
            nameLbl.style.flexShrink = 1f;
            nameLbl.style.minWidth = 0f;
            nameLine.Add(nameLbl);

            Label qtyChip = CreateGuardedLabel(
                "x" + Math.Max(1, auction.Quantity).ToString("N0", CultureInfo.InvariantCulture),
                "gm-listing-qty",
                row.name + "_Qty");
            qtyChip.style.marginLeft = 7f;
            qtyChip.style.marginRight = 0f;
            qtyChip.style.flexShrink = 0f;
            nameLine.Add(qtyChip);

            if (IsEquipmentItem(def) || auction.RarityTier > 0 || !string.IsNullOrWhiteSpace(auction.EquipSlot))
            {
                var equipRow = new VisualElement { name = row.name + "_EquipRow" };
                equipRow.AddToClassList("gm-equip-meta-row");
                titleCol.Add(equipRow);

                EquipmentRarityTier rarity = ResolveEquipmentRarity(def, auction.RarityTier);
                equipRow.Add(CreateRarityChip(rarity, lang, row.name + "_Rarity"));

                int reqLv = def != null ? Math.Max(0, def.RequiredLevel) : Math.Max(0, auction.RequiredLevel);
                if (reqLv > 0)
                    equipRow.Add(CreateEquipMetaChip(FormatLevelLabel(lang, reqLv), row.name + "_Lv"));

                EquipmentSlot slot = ResolveEquipmentSlot(def, auction.EquipSlot);
                if (slot != EquipmentSlot.None)
                    equipRow.Add(CreateSlotMetaChip(ResolveSlotLabel(lang, slot), lang, row.name + "_Slot"));
            }

            var rightGroup = new VisualElement { name = row.name + "_Right" };
            rightGroup.style.flexDirection = FlexDirection.Row;
            rightGroup.style.alignItems = Align.Center;
            rightGroup.style.flexShrink = 0f;
            rightGroup.style.marginLeft = 8f;
            top.Add(rightGroup);

            var wishHost = new VisualElement { name = row.name + "_WishHost" };
            wishHost.style.marginRight = 6f;
            wishHost.style.flexShrink = 0f;
            rightGroup.Add(wishHost);
            int refPrice = auction.BidCount > 0 ? auction.CurrentBidSob : auction.StartingBidSob;
            AttachWishlistStarControl(wishHost, auction.ItemId, displayName, Math.Max(0, refPrice), compact: true);

            var timerPill = new VisualElement { name = row.name + "_Timer" };
            timerPill.AddToClassList("gm-auction-timer");
            timerPill.AddToClassList(StyledGuardClass);
            timerPill.Add(CreateAuctionInlineIcon(IconClock, 11f, 4f));
            var timerLbl = new Label(string.Empty) { name = row.name + "_TimerText", pickingMode = PickingMode.Ignore };
            timerPill.Add(timerLbl);
            rightGroup.Add(timerPill);

            var timerBinding = new AuctionTimerBinding
            {
                Pill = timerPill,
                TextLabel = timerLbl,
                EndsAtUnixMs = auction.EndsAtUnixMs
            };
            ApplyAuctionTimerBinding(timerBinding, nowMs, lang);
            _auctionTimerBindings.Add(timerBinding);

            // Metadata line
            var meta = new VisualElement { name = row.name + "_Meta" };
            meta.AddToClassList("gm-auction-meta");
            row.Add(meta);

            if (!string.IsNullOrWhiteSpace(auction.SellerName))
                meta.Add(CreateGuardedLabel(SanitizeUiText(auction.SellerName), "gm-subtitle", row.name + "_Seller"));

            string bidText;
            if (auction.BidCount > 0)
            {
                string currentLbl = GlobalMarketLocalization.Get(lang, "market.auction.current_bid", "Current Bid", "Current Bid");
                bidText = currentLbl + ": " + FormatSob(auction.CurrentBidSob) + " (" + auction.BidCount.ToString(CultureInfo.InvariantCulture) + ")";
                if (isHighBidder)
                    bidText += " - " + GlobalMarketLocalization.Get(lang, "market.auction.your_bid", "Your Bid", "Your Bid");
                else if (!string.IsNullOrWhiteSpace(auction.CurrentBidderName))
                    bidText += " - " + SanitizeUiText(auction.CurrentBidderName);
            }
            else
            {
                string noBids = GlobalMarketLocalization.Get(lang, "market.auction.no_bids", "No bids yet", "No bids yet");
                string startLbl = GlobalMarketLocalization.Get(lang, "market.auction.start_bid", "Starting Bid", "Starting Bid");
                bidText = noBids + "  |  " + startLbl + ": " + FormatSob(auction.StartingBidSob);
            }

            Label currentBidMeta = CreateGuardedLabel(bidText, "gm-subtitle", row.name + "_CurBid");
            currentBidMeta.style.color = auction.BidCount > 0 ? ColorGold : ColorMuted;
            meta.Add(currentBidMeta);

            string incLbl = GlobalMarketLocalization.Get(lang, "market.auction.min_inc", "Min Increment", "Min Increment");
            meta.Add(CreateGuardedLabel(incLbl + ": " + FormatSob(Math.Max(GlobalMarketExtendedRules.DefaultMinBidIncrementSob, auction.MinIncrementSob)), "gm-subtitle", row.name + "_Inc"));

            string hintLbl = GlobalMarketLocalization.Get(lang, "market.auction.bid_hint", "Min next bid", "Min next bid");
            meta.Add(CreateGuardedLabel(hintLbl + ": " + FormatSob(minNext), "gm-subtitle", row.name + "_Hint"));

            if (auction.HasBuyout)
            {
                string buyoutLbl = GlobalMarketLocalization.Get(lang, "market.auction.buyout", "Buyout Price", "Buyout Price");
                Label boMeta = CreateGuardedLabel(buyoutLbl + ": " + FormatSob(auction.BuyoutPriceSob), "gm-subtitle", row.name + "_BuyoutMeta");
                boMeta.style.color = ColorGold;
                meta.Add(boMeta);
            }

            // Action / bid box
            var bidBox = new VisualElement { name = row.name + "_BidBox" };
            bidBox.AddToClassList("gm-auction-bid-box");
            bidBox.AddToClassList(StyledGuardClass);
            row.Add(bidBox);

            var bidLeft = new VisualElement { name = row.name + "_BidLeft" };
            bidLeft.style.flexDirection = FlexDirection.Row;
            bidLeft.style.alignItems = Align.Center;
            bidLeft.style.flexGrow = 1f;
            bidLeft.style.flexShrink = 1f;
            bidLeft.style.minWidth = 100f;
            bidBox.Add(bidLeft);

            var bidActions = new VisualElement { name = row.name + "_BidActions" };
            bidActions.style.flexDirection = FlexDirection.Row;
            bidActions.style.alignItems = Align.Center;
            bidActions.style.flexShrink = 0f;
            bidBox.Add(bidActions);

            if (isOwn)
            {
                string ownStatus = auction.BidCount > 0
                    ? GlobalMarketLocalization.Get(lang, "market.auction.current_bid", "Current Bid", "Current Bid") + ": " + FormatSob(auction.CurrentBidSob)
                    : GlobalMarketLocalization.Get(lang, "market.auction.no_bids", "No bids yet", "No bids yet");
                Label ownLbl = CreateGuardedLabel(ownStatus, "gm-subtitle", row.name + "_OwnStatus");
                ownLbl.style.marginTop = 0f;
                ownLbl.style.color = auction.BidCount > 0 ? ColorOk : ColorMuted;
                bidLeft.Add(ownLbl);

                if (auction.BidCount == 0)
                {
                    var cancelBtn = CreateAuctionActionButton(
                        row.name + "_CancelBtn",
                        "gm-auction-btn-cancel",
                        null,
                        GlobalMarketLocalization.Get(lang, "market.auction.cancel_btn", "Cancel", "Cancel").ToUpperInvariant(),
                        () => HandleCancelAuctionClicked(auction));
                    cancelBtn.SetEnabled(!_isSubmittingAuctionAction);
                    bidActions.Add(cancelBtn);
                }
            }
            else
            {
                bidLeft.Add(CreateAuctionInlineIcon(IconCoin, 14f, 6f));

                string draftValue = ResolveAuctionBidDraft(auction.Id, minNext);
                var bidField = new TextField { name = row.name + "_BidField", value = draftValue, isDelayed = false };
                bidField.AddToClassList(StyledGuardClass);
                bidField.maxLength = 10;
                bidField.style.width = 112f;
                bidField.style.minWidth = 88f;
                bidField.RegisterValueChangedCallback(evt =>
                {
                    if (!string.IsNullOrEmpty(auction.Id))
                        _auctionBidDrafts[auction.Id] = evt.newValue ?? string.Empty;
                });
                TrackInputFocus(bidField, AuctionBidInputFocusKey);
                bidField.RegisterCallback<DetachFromPanelEvent>(_ => ReleaseInputFocus(AuctionBidInputFocusKey));
                bidField.SetEnabled(!isEnded && !_isSubmittingAuctionAction);
                bidLeft.Add(bidField);

                var bidBtn = CreateAuctionActionButton(
                    row.name + "_BidBtn",
                    "gm-auction-btn-bid",
                    IconGavel,
                    GlobalMarketLocalization.Get(lang, "market.auction.bid_btn", "Place Bid", "Place Bid").ToUpperInvariant(),
                    () => HandlePlaceBidClicked(auction, bidField.value));
                bidBtn.SetEnabled(!isEnded && !_isSubmittingAuctionAction);
                bidActions.Add(bidBtn);

                if (auction.HasBuyout)
                {
                    string buyoutText = GlobalMarketLocalization.Get(lang, "market.auction.buyout_btn", "Buyout", "Buyout").ToUpperInvariant()
                                        + " " + FormatSob(auction.BuyoutPriceSob);
                    var buyoutBtn = CreateAuctionActionButton(
                        row.name + "_BuyoutBtn",
                        "gm-auction-btn-buyout",
                        IconCoin,
                        buyoutText,
                        () => HandleBuyoutAuctionClicked(auction));
                    buyoutBtn.SetEnabled(!isEnded && !_isSubmittingAuctionAction);
                    bidActions.Add(buyoutBtn);
                }
            }

            return row;
        }

        private void HandleCreateAuctionClicked()
        {
            if (_isSubmittingAuctionCreate || Service == null)
                return;

            GameLanguage lang = ResolveLanguage();
            SellableItemEntry selected = FindSelectedAuctionEntry();
            if (selected == null || selected.Definition == null)
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_item", "Invalid item.", "Invalid item."), true);
                return;
            }

            if (!GlobalMarketRules.CanListOnMarket(selected.Definition, out string canListErr))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, canListErr, "Invalid item.", "Invalid item."), true);
                return;
            }

            if (!TryParseStrictInt(_auctionQtyField != null ? _auctionQtyField.value : string.Empty, 1, GlobalMarketRules.MaxQuantityPerListing, out int qty))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_quantity", "Enter a valid quantity (1 to 9999).", "Enter a valid quantity (1 to 9999)."), true);
                return;
            }

            if (qty > selected.OwnedQty)
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.insufficient_item", "You do not have enough of this item.", "You do not have enough of this item."), true);
                return;
            }

            if (!TryParseStrictInt(_auctionStartBidField != null ? _auctionStartBidField.value : string.Empty, 1, GlobalMarketRules.MaxUnitPriceSob, out int startBid))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_price", "Enter a valid unit price in SOB.", "Enter a valid unit price in SOB."), true);
                return;
            }

            if (!TryParseStrictInt(_auctionMinIncField != null ? _auctionMinIncField.value : string.Empty, 1, GlobalMarketRules.MaxUnitPriceSob, out int minInc))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_price", "Enter a valid unit price in SOB.", "Enter a valid unit price in SOB."), true);
                return;
            }

            string rawBuyout = _auctionBuyoutField != null ? _auctionBuyoutField.value : "0";
            if (string.IsNullOrWhiteSpace(rawBuyout))
                rawBuyout = "0";
            if (!TryParseStrictInt(rawBuyout, 0, GlobalMarketRules.MaxUnitPriceSob, out int buyout) || (buyout > 0 && buyout < startBid))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_price", "Enter a valid unit price in SOB.", "Enter a valid unit price in SOB."), true);
                return;
            }

            _isSubmittingAuctionCreate = true;
            UpdateAuctionCreateButtonState();

            Service.CreateAuction(
                selected.ItemId,
                qty,
                startBid,
                minInc,
                buyout,
                _auctionDurationHours,
                (ok, _) =>
                {
                    _isSubmittingAuctionCreate = false;
                    if (ok && _auctionQtyField != null)
                        _auctionQtyField.SetValueWithoutNotify("1");
                    RefreshAuctionsTabView();
                });
        }

        private void HandlePlaceBidClicked(MarketAuction auction, string rawAmount)
        {
            if (_isSubmittingAuctionAction || Service == null || auction == null)
                return;

            GameLanguage lang = ResolveLanguage();
            if (!TryParseStrictInt(rawAmount, 1, GlobalMarketRules.MaxUnitPriceSob, out int bidAmount))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.invalid_price", "Enter a valid unit price in SOB.", "Enter a valid unit price in SOB."), true);
                return;
            }

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string actorId = ResolveAuctionActorId();
            if (!GlobalMarketExtendedRules.CanBidOnAuction(auction, actorId, bidAmount, nowMs, out string errKey))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, errKey, "Operation failed.", "Operation failed."), true);
                return;
            }

            if ((long)GetCurrentSobBalance() < bidAmount)
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.insufficient_sob", "Not enough Sovereigns (SOB).", "Not enough Sovereigns (SOB)."), true);
                return;
            }

            _isSubmittingAuctionAction = true;
            RenderAuctionList(lang);

            Service.PlaceAuctionBid(auction.Id, bidAmount, (ok, _) =>
            {
                _isSubmittingAuctionAction = false;
                if (ok && !string.IsNullOrEmpty(auction.Id))
                    _auctionBidDrafts.Remove(auction.Id);
                RefreshAuctionsTabView();
            });
        }

        private void HandleBuyoutAuctionClicked(MarketAuction auction)
        {
            if (_isSubmittingAuctionAction || Service == null || auction == null)
                return;

            GameLanguage lang = ResolveLanguage();
            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string actorId = ResolveAuctionActorId();
            if (!GlobalMarketExtendedRules.CanBuyoutAuction(auction, actorId, nowMs, out string errKey))
            {
                ShowToast(GlobalMarketLocalization.Get(lang, errKey, "Operation failed.", "Operation failed."), true);
                return;
            }

            if ((long)GetCurrentSobBalance() < auction.BuyoutPriceSob)
            {
                ShowToast(GlobalMarketLocalization.Get(lang, "market.err.insufficient_sob", "Not enough Sovereigns (SOB).", "Not enough Sovereigns (SOB)."), true);
                return;
            }

            _isSubmittingAuctionAction = true;
            RenderAuctionList(lang);

            Service.BuyoutAuction(auction.Id, (ok, _) =>
            {
                _isSubmittingAuctionAction = false;
                if (ok && !string.IsNullOrEmpty(auction.Id))
                    _auctionBidDrafts.Remove(auction.Id);
                RefreshAuctionsTabView();
            });
        }

        private void HandleCancelAuctionClicked(MarketAuction auction)
        {
            if (_isSubmittingAuctionAction || Service == null || auction == null)
                return;

            GameLanguage lang = ResolveLanguage();
            if (!IsOwnAuction(auction) || auction.BidCount > 0)
            {
                string key = !IsOwnAuction(auction) ? "market.err.not_owner" : "market.err.auction_has_bids";
                ShowToast(GlobalMarketLocalization.Get(lang, key, "Operation failed.", "Operation failed."), true);
                return;
            }

            _isSubmittingAuctionAction = true;
            RenderAuctionList(lang);

            Service.CancelAuction(auction.Id, (_, __) =>
            {
                _isSubmittingAuctionAction = false;
                RefreshAuctionsTabView();
            });
        }

        private void UpdateAuctionTimers()
        {
            if (_auctionRoot == null || _activeTab != TabAuctions || !IsPanelCurrentlyOpen())
                return;

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            GameLanguage lang = ResolveLanguage();
            for (int i = 0; i < _auctionTimerBindings.Count; i++)
                ApplyAuctionTimerBinding(_auctionTimerBindings[i], nowMs, lang);
        }

        private static void ApplyAuctionTimerBinding(AuctionTimerBinding binding, long nowMs, GameLanguage lang)
        {
            if (binding == null || binding.Pill == null || binding.TextLabel == null)
                return;

            bool isEnded = binding.EndsAtUnixMs > 0L && nowMs >= binding.EndsAtUnixMs;
            long remainingMs = binding.EndsAtUnixMs > nowMs ? binding.EndsAtUnixMs - nowMs : 0L;
            bool isHot = !isEnded && binding.EndsAtUnixMs > 0L && remainingMs <= GlobalMarketExtendedRules.AuctionSoftCloseWindowMs;

            string text;
            if (binding.EndsAtUnixMs <= 0L)
            {
                text = "--";
            }
            else if (isEnded)
            {
                text = GlobalMarketLocalization.Get(lang, "market.auction.ended", "Ended", "Ended");
            }
            else
            {
                string prefix = GlobalMarketLocalization.Get(lang, "market.auction.ends_in", "Ends in", "Ends in");
                text = prefix + " " + GlobalMarketExtendedRules.FormatRemainingDuration(binding.EndsAtUnixMs, nowMs);
            }

            binding.TextLabel.text = text;
            SetClassEnabled(binding.Pill, "gm-auction-timer-hot", isHot);
        }

        private SellableItemEntry FindSelectedAuctionEntry()
        {
            if (string.IsNullOrEmpty(_auctionSelectedItemId))
                return null;

            for (int i = 0; i < _auctionSellableItems.Count; i++)
            {
                SellableItemEntry entry = _auctionSellableItems[i];
                if (entry != null && string.Equals(entry.ItemId, _auctionSelectedItemId, StringComparison.OrdinalIgnoreCase))
                    return entry;
            }
            return null;
        }

        private string ResolveAuctionBidDraft(string auctionId, int minNextBid)
        {
            if (!string.IsNullOrEmpty(auctionId) && _auctionBidDrafts.TryGetValue(auctionId, out string saved))
            {
                if (TryParseStrictInt(saved, minNextBid, GlobalMarketRules.MaxUnitPriceSob, out _))
                    return saved.Trim();
            }
            return minNextBid.ToString(CultureInfo.InvariantCulture);
        }

        private void PruneAuctionBidDrafts()
        {
            if (_auctionBidDrafts.Count == 0)
                return;

            var stale = new List<string>();
            foreach (var kv in _auctionBidDrafts)
            {
                if (!_auctionActiveIdsScratch.Contains(kv.Key))
                    stale.Add(kv.Key);
            }

            for (int i = 0; i < stale.Count; i++)
                _auctionBidDrafts.Remove(stale[i]);
        }

        private string ResolveAuctionActorId()
        {
            if (Service != null && Service.IsOnlineMode &&
                VpsAccountBackend.ActiveBackend != null &&
                !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId))
            {
                return VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId.Trim();
            }

            return ResolveCurrentAccountId();
        }

        private bool IsOwnAuction(MarketAuction auction)
        {
            return auction != null && MatchesCurrentAuctionAccount(auction.SellerAccountId);
        }

        private bool IsCurrentAuctionBidder(MarketAuction auction)
        {
            return auction != null && auction.BidCount > 0 && MatchesCurrentAuctionAccount(auction.CurrentBidderAccountId);
        }

        private bool MatchesCurrentAuctionAccount(string candidateAccountId)
        {
            if (string.IsNullOrWhiteSpace(candidateAccountId))
                return false;

            string trimmed = candidateAccountId.Trim();
            string myAccount = ResolveCurrentAccountId();
            if (!string.IsNullOrWhiteSpace(myAccount) &&
                string.Equals(trimmed, myAccount.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (VpsAccountBackend.ActiveBackend != null &&
                !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId) &&
                string.Equals(trimmed, VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private Image CreateAuctionInlineIcon(string iconPath, float size, float marginRight)
        {
            var img = new Image
            {
                image = LoadIcon(iconPath),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            img.style.width = size;
            img.style.height = size;
            img.style.minWidth = size;
            img.style.minHeight = size;
            img.style.marginRight = marginRight;
            img.style.flexShrink = 0f;
            return img;
        }

        private Button CreateAuctionActionButton(string name, string className, string iconPath, string text, Action onClick)
        {
            var btn = new Button(onClick)
            {
                name = name,
                text = string.Empty
            };
            btn.AddToClassList(className);
            btn.AddToClassList(StyledGuardClass);

            if (!string.IsNullOrEmpty(iconPath))
                btn.Add(CreateAuctionInlineIcon(iconPath, 13f, 5f));

            var lbl = new Label(text ?? string.Empty)
            {
                name = name + "_Lbl",
                pickingMode = PickingMode.Ignore
            };
            btn.Add(lbl);
            return btn;
        }

        private static void SetElementBorderColor(VisualElement el, Color color)
        {
            el.style.borderTopColor = color;
            el.style.borderRightColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
        }

        private static void SetElementBorderWidth(VisualElement el, float width)
        {
            el.style.borderTopWidth = width;
            el.style.borderRightWidth = width;
            el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width;
        }

        private static bool TryParseStrictInt(string raw, int minValue, int maxValue, out int parsed)
        {
            parsed = 0;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string trimmed = raw.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                if (ch < '0' || ch > '9')
                    return false;
            }

            if (!int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                return false;

            if (value < minValue || value > maxValue)
                return false;

            parsed = value;
            return true;
        }
    }
}
