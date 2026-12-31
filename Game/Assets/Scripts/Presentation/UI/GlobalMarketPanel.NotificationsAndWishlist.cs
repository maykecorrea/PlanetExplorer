using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Market;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Notifications popover (live SSE / polling / offline status, mark all read,
    /// flat JSON payload summary) and Wishlist star / filter wiring for GlobalMarketPanel.
    /// Zero Unicode emojis or icon glyphs; pure obsidian/gold palette; real PNG icons.
    /// </summary>
    public sealed partial class GlobalMarketPanel
    {
        private const int NotifStatusOffline = 0;
        private const int NotifStatusPolling = 1;
        private const int NotifStatusLive = 2;

        private const float NotifOpenRefreshCooldownSeconds = 10f;

        private static readonly Color ColorNotifLive = new Color(0.424f, 0.816f, 0.576f, 1f);
        private static readonly Color ColorNotifPoll = new Color(0.961f, 0.706f, 0.329f, 1f);

        private sealed class WishlistStarBinding
        {
            public Button Button;
            public VisualElement Icon;
            public Label MatchBadge;
            public string ItemId;
            public string ItemName;
            public int ReferencePriceSob;
            public bool Compact;
            public bool Pending;
        }

        private bool _notifPopoverOpen;
        private bool _notifMarkReadPending;
        private bool _notifChromeHooked;
        private float _lastNotifOpenRefreshTime = -999f;
        private string _lastNotifRenderSignature = string.Empty;

        private VisualElement _notifClickOutsideCatcher;
        private VisualElement _notifPopoverCard;
        private Label _notifTitleLabel;
        private VisualElement _notifStatusDot;
        private Label _notifStatusLabel;
        private Button _notifMarkReadBtn;
        private ScrollView _notifListScroll;

        private readonly List<WishlistStarBinding> _wishlistStarBindings = new List<WishlistStarBinding>(64);
        private readonly List<string> _lastWishlistIds = new List<string>(32);

        partial void BuildNotificationsPopover(VisualElement host)
        {
            if (host == null)
                return;

            host.Clear();
            host.pickingMode = PickingMode.Ignore;

            _notifClickOutsideCatcher = new VisualElement
            {
                name = "GlobalMarketNotifCatcher",
                pickingMode = PickingMode.Position
            };
            _notifClickOutsideCatcher.style.position = Position.Absolute;
            _notifClickOutsideCatcher.style.left = 0f;
            _notifClickOutsideCatcher.style.top = 0f;
            _notifClickOutsideCatcher.style.right = 0f;
            _notifClickOutsideCatcher.style.bottom = 0f;
            _notifClickOutsideCatcher.style.backgroundColor = Color.clear;
            _notifClickOutsideCatcher.style.display = DisplayStyle.None;
            _notifClickOutsideCatcher.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _notifClickOutsideCatcher)
                {
                    CloseNotificationsPopover();
                    evt.StopPropagation();
                }
            });
            host.Add(_notifClickOutsideCatcher);

            _notifPopoverCard = new VisualElement
            {
                name = "GlobalMarketNotifPopover",
                pickingMode = PickingMode.Position
            };
            _notifPopoverCard.AddToClassList("gm-notif-popover");
            _notifPopoverCard.style.display = DisplayStyle.None;
            _notifPopoverCard.RegisterCallback<PointerDownEvent>(evt =>
            {
                evt.StopPropagation();
            });
            host.Add(_notifPopoverCard);

            var head = new VisualElement { name = "GlobalMarketNotifHead" };
            head.AddToClassList("gm-notif-head");
            _notifPopoverCard.Add(head);

            var headLeft = new VisualElement { name = "GlobalMarketNotifHeadLeft", pickingMode = PickingMode.Ignore };
            headLeft.style.flexDirection = FlexDirection.Row;
            headLeft.style.alignItems = Align.Center;
            headLeft.style.flexGrow = 1f;
            headLeft.style.flexShrink = 1f;
            headLeft.style.minWidth = 0f;
            headLeft.style.marginRight = 8f;
            head.Add(headLeft);

            _notifTitleLabel = CreateGuardedLabel(string.Empty, "gm-subtitle", "GlobalMarketNotifTitle");
            _notifTitleLabel.pickingMode = PickingMode.Ignore;
            _notifTitleLabel.style.color = ColorIvory;
            _notifTitleLabel.style.fontSize = 11.5f;
            _notifTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _notifTitleLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _notifTitleLabel.style.overflow = Overflow.Hidden;
            _notifTitleLabel.style.textOverflow = TextOverflow.Ellipsis;
            _notifTitleLabel.style.flexShrink = 1f;
            headLeft.Add(_notifTitleLabel);

            var statusWrap = new VisualElement { name = "GlobalMarketNotifStatusWrap", pickingMode = PickingMode.Ignore };
            statusWrap.style.flexDirection = FlexDirection.Row;
            statusWrap.style.alignItems = Align.Center;
            statusWrap.style.flexShrink = 0f;
            statusWrap.style.marginLeft = 8f;
            headLeft.Add(statusWrap);

            _notifStatusDot = new VisualElement { name = "GlobalMarketNotifStatusDot", pickingMode = PickingMode.Ignore };
            _notifStatusDot.AddToClassList("gm-notif-status-dot");
            _notifStatusDot.AddToClassList("gm-notif-status-off");
            statusWrap.Add(_notifStatusDot);

            _notifStatusLabel = CreateGuardedLabel(string.Empty, "gm-notif-time", "GlobalMarketNotifStatusLabel");
            _notifStatusLabel.pickingMode = PickingMode.Ignore;
            _notifStatusLabel.style.marginLeft = 0f;
            _notifStatusLabel.style.fontSize = 9f;
            _notifStatusLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            statusWrap.Add(_notifStatusLabel);

            _notifMarkReadBtn = CreateGuardedButton(string.Empty, "gm-notif-mark-btn", "GlobalMarketNotifMarkReadBtn", OnMarkAllNotificationsReadClicked);
            _notifMarkReadBtn.focusable = false;
            head.Add(_notifMarkReadBtn);

            _notifListScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "GlobalMarketNotifList",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden
            };
            _notifListScroll.AddToClassList("gm-notif-list");
            _notifPopoverCard.Add(_notifListScroll);

            HookExtendedChromeEventsOnce();
            ApplyExtendedChromeClasses();
            SnapshotWishlistIds();
            RefreshNotificationsStatusAndHeader(ResolveLanguage());
        }

        partial void ToggleNotificationsPopover()
        {
            if (_notifPopoverOpen)
            {
                CloseNotificationsPopover();
                return;
            }

            if (_notifPopoverCard == null && _notificationsPopoverHost != null)
                BuildNotificationsPopover(_notificationsPopoverHost);

            if (_notifPopoverCard == null)
                return;

            _notifPopoverOpen = true;
            if (_notifClickOutsideCatcher != null)
                _notifClickOutsideCatcher.style.display = DisplayStyle.Flex;
            _notifPopoverCard.style.display = DisplayStyle.Flex;

            ApplyExtendedChromeClasses();
            RefreshNotificationsPopoverView(force: true);

            if (Service != null)
            {
                IReadOnlyList<MarketNotificationEntry> current = Service.Notifications;
                bool empty = current == null || current.Count == 0;
                if (empty || (Time.unscaledTime - _lastNotifOpenRefreshTime) >= NotifOpenRefreshCooldownSeconds)
                {
                    _lastNotifOpenRefreshTime = Time.unscaledTime;
                    long sinceId = empty ? 0L : GetMaxCachedNotificationId(current);
                    Service.RefreshNotifications(sinceId, 30);
                }
            }
        }

        partial void CloseNotificationsPopover()
        {
            _notifPopoverOpen = false;
            if (_notifClickOutsideCatcher != null)
                _notifClickOutsideCatcher.style.display = DisplayStyle.None;
            if (_notifPopoverCard != null)
                _notifPopoverCard.style.display = DisplayStyle.None;
            ApplyExtendedChromeClasses();
        }

        partial void RefreshNotificationsBadge()
        {
            ApplyExtendedChromeClasses();
            RefreshNotificationsStatusAndHeader(ResolveLanguage());
            if (_notifPopoverOpen)
                RefreshNotificationsPopoverView(force: false);
        }

        partial void AttachWishlistStarControl(VisualElement host, string itemId, string itemName, int referencePriceSob, bool compact)
        {
            if (host == null)
                return;

            string normalizedItemId = NormalizeWishlistItemId(itemId);
            if (string.IsNullOrEmpty(normalizedItemId))
                return;

            int safeRefPrice = Math.Max(0, Math.Min(referencePriceSob, GlobalMarketRules.MaxUnitPriceSob));
            string resolvedName = !string.IsNullOrWhiteSpace(itemName) ? itemName.Trim() : normalizedItemId;

            var btn = new Button
            {
                name = "GlobalMarketWishBtn_" + normalizedItemId,
                text = string.Empty,
                focusable = false
            };
            btn.AddToClassList("gm-wish-btn");
            btn.AddToClassList(StyledGuardClass);
            if (compact)
                btn.AddToClassList("gm-wish-btn-compact");

            var icon = new VisualElement
            {
                name = btn.name + "_Icon",
                pickingMode = PickingMode.Ignore
            };
            icon.AddToClassList("gm-wish-icon");
            btn.Add(icon);

            Label matchBadge = null;
            if (!compact)
            {
                matchBadge = CreateGuardedLabel(string.Empty, "gm-wish-match-badge", btn.name + "_MatchBadge");
                matchBadge.pickingMode = PickingMode.Ignore;
                matchBadge.style.display = DisplayStyle.None;
            }

            var binding = new WishlistStarBinding
            {
                Button = btn,
                Icon = icon,
                MatchBadge = matchBadge,
                ItemId = normalizedItemId,
                ItemName = resolvedName,
                ReferencePriceSob = safeRefPrice,
                Compact = compact,
                Pending = false
            };

            btn.clicked += () => OnWishlistStarClicked(binding);

            UpdateWishlistStarBindingVisual(binding, ResolveLanguage());
            _wishlistStarBindings.Add(binding);

            host.Add(btn);
            if (matchBadge != null)
                host.Add(matchBadge);
        }

        partial void HandleExtendedStateChanged()
        {
            ApplyExtendedChromeClasses();
            RefreshNotificationsStatusAndHeader(ResolveLanguage());

            if (_notifPopoverOpen)
                RefreshNotificationsPopoverView(force: false);

            RefreshAllWishlistStarBindings();

            bool wishlistChanged = HasWishlistMembershipChanged();
            if (wishlistChanged && _activeTab == TabBuy && _wishlistOnly && IsPanelCurrentlyOpen())
                RenderBuyListings();
        }

        partial void FilterBuyListingsByWishlist(List<MarketListing> working)
        {
            ApplyExtendedChromeClasses();

            if (!_wishlistOnly || working == null || working.Count == 0)
                return;

            if (Service == null)
            {
                working.Clear();
                return;
            }

            int write = 0;
            for (int i = 0; i < working.Count; i++)
            {
                MarketListing candidate = working[i];
                if (candidate != null && !string.IsNullOrWhiteSpace(candidate.ItemId) && Service.IsWishlisted(candidate.ItemId))
                    working[write++] = candidate;
            }

            if (write < working.Count)
                working.RemoveRange(write, working.Count - write);
        }

        private void HookExtendedChromeEventsOnce()
        {
            if (_notifChromeHooked)
                return;

            _notifChromeHooked = true;

            if (_buyWishlistToggleBtn != null)
            {
                _buyWishlistToggleBtn.clicked += ApplyExtendedChromeClasses;
            }

            if (_buyListScroll != null)
            {
                _buyListScroll.RegisterCallback<ClickEvent>(_ =>
                {
                    if (_buyWishlistToggleBtn != null && _buyWishlistToggleBtn.ClassListContains("gm-wish-chip-active") != _wishlistOnly)
                        ApplyExtendedChromeClasses();
                });
            }
        }

        private void ApplyExtendedChromeClasses()
        {
            int unread = Service != null ? Math.Max(0, Service.UnreadNotificationCount) : 0;

            if (_notifBellBtn != null)
                _notifBellBtn.AddToClassList("gm-notif-bell-btn");

            if (_notifBellBadge != null)
            {
                _notifBellBadge.AddToClassList("gm-notif-badge");
                SetClassEnabled(_notifBellBadge, "gm-notif-badge-hidden", unread <= 0);
            }

            if (_buyWishlistToggleBtn != null)
            {
                _buyWishlistToggleBtn.AddToClassList("gm-wish-chip");
                SetClassEnabled(_buyWishlistToggleBtn, "gm-wish-chip-active", _wishlistOnly);
            }
        }

        private void OnMarkAllNotificationsReadClicked()
        {
            if (_notifMarkReadPending || Service == null)
                return;

            if (Service.UnreadNotificationCount <= 0 && !HasAnyUnreadNotificationRow(Service.Notifications))
                return;

            _notifMarkReadPending = true;
            if (_notifMarkReadBtn != null)
                _notifMarkReadBtn.SetEnabled(false);

            Service.MarkNotificationsRead(0L, _ =>
            {
                _notifMarkReadPending = false;
                RefreshNotificationsStatusAndHeader(ResolveLanguage());
                if (_notifPopoverOpen)
                    RefreshNotificationsPopoverView(force: true);
            });
        }

        private void RefreshNotificationsStatusAndHeader(GameLanguage lang)
        {
            if (_notifTitleLabel != null)
                _notifTitleLabel.text = GlobalMarketLocalization.Get(lang, "market.notif.title", "Notificacoes", "Notifications").ToUpperInvariant();

            int statusMode = ResolveNotificationStatusMode();
            if (_notifStatusDot != null)
            {
                SetClassEnabled(_notifStatusDot, "gm-notif-status-live", statusMode == NotifStatusLive);
                SetClassEnabled(_notifStatusDot, "gm-notif-status-poll", statusMode == NotifStatusPolling);
                SetClassEnabled(_notifStatusDot, "gm-notif-status-off", statusMode == NotifStatusOffline);
            }

            if (_notifStatusLabel != null)
            {
                if (statusMode == NotifStatusLive)
                {
                    _notifStatusLabel.text = GlobalMarketLocalization.Get(lang, "market.notif.live_sse", "AO VIVO", "LIVE").ToUpperInvariant();
                    _notifStatusLabel.style.color = ColorNotifLive;
                }
                else if (statusMode == NotifStatusPolling)
                {
                    _notifStatusLabel.text = GlobalMarketLocalization.Get(lang, "market.notif.polling", "SYNC", "SYNC").ToUpperInvariant();
                    _notifStatusLabel.style.color = ColorNotifPoll;
                }
                else
                {
                    _notifStatusLabel.text = GlobalMarketLocalization.Get(lang, "market.notif.offline", "LOCAL", "LOCAL").ToUpperInvariant();
                    _notifStatusLabel.style.color = ColorMuted;
                }
            }

            if (_notifMarkReadBtn != null)
            {
                _notifMarkReadBtn.text = GlobalMarketLocalization.Get(lang, "market.notif.mark_read", "Marcar Lidas", "Mark Read");
                bool canMark = !_notifMarkReadPending
                               && Service != null
                               && (Service.UnreadNotificationCount > 0 || HasAnyUnreadNotificationRow(Service.Notifications));
                _notifMarkReadBtn.SetEnabled(canMark);
            }
        }

        private void RefreshNotificationsPopoverView(bool force)
        {
            if (_notifListScroll == null)
                return;

            GameLanguage lang = ResolveLanguage();
            int statusMode = ResolveNotificationStatusMode();
            RefreshNotificationsStatusAndHeader(lang);

            IReadOnlyList<MarketNotificationEntry> entries = Service != null ? Service.Notifications : null;
            int unreadCount = Service != null ? Math.Max(0, Service.UnreadNotificationCount) : 0;
            string signature = BuildNotificationsRenderSignature(lang, statusMode, unreadCount, entries);

            if (!force && string.Equals(signature, _lastNotifRenderSignature, StringComparison.Ordinal))
                return;

            _lastNotifRenderSignature = signature;
            _notifListScroll.Clear();

            if (entries == null || entries.Count == 0)
            {
                Label emptyLbl = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, "market.notif.empty", "Sem notificacoes no momento.", "No notifications yet."),
                    "gm-notif-empty",
                    "GlobalMarketNotifEmpty");
                _notifListScroll.Add(emptyLbl);
                return;
            }

            int rendered = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                MarketNotificationEntry entry = entries[i];
                if (entry == null)
                    continue;

                var row = new VisualElement { name = "GlobalMarketNotifRow_" + entry.Id.ToString(CultureInfo.InvariantCulture) };
                row.AddToClassList("gm-notif-row");
                if (!entry.IsRead)
                    row.AddToClassList("gm-notif-row-unread");

                var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
                topRow.style.flexDirection = FlexDirection.Row;
                topRow.style.alignItems = Align.Center;
                topRow.style.justifyContent = Justify.SpaceBetween;
                topRow.style.marginBottom = 3f;
                row.Add(topRow);

                Label kindLbl = CreateGuardedLabel(
                    ResolveNotificationKindLabel(entry.Kind, lang).ToUpperInvariant(),
                    "gm-notif-kind",
                    row.name + "_Kind");
                kindLbl.pickingMode = PickingMode.Ignore;
                kindLbl.style.flexShrink = 1f;
                kindLbl.style.overflow = Overflow.Hidden;
                kindLbl.style.textOverflow = TextOverflow.Ellipsis;
                topRow.Add(kindLbl);

                string tsText = FormatNotificationTimestamp(entry.CreatedAtUnixMs);
                if (!string.IsNullOrEmpty(tsText))
                {
                    Label timeLbl = CreateGuardedLabel(tsText, "gm-notif-time", row.name + "_Time");
                    timeLbl.pickingMode = PickingMode.Ignore;
                    topRow.Add(timeLbl);
                }

                string summary = FormatNotificationSummary(entry, lang);
                if (!string.IsNullOrEmpty(summary))
                {
                    Label bodyLbl = CreateGuardedLabel(summary, "gm-subtitle", row.name + "_Body");
                    bodyLbl.pickingMode = PickingMode.Ignore;
                    bodyLbl.style.fontSize = 10.5f;
                    bodyLbl.style.whiteSpace = WhiteSpace.Normal;
                    bodyLbl.style.color = entry.IsRead ? ColorMuted : ColorIvory;
                    row.Add(bodyLbl);
                }

                _notifListScroll.Add(row);
                rendered++;
            }

            if (rendered == 0)
            {
                Label emptyLbl = CreateGuardedLabel(
                    GlobalMarketLocalization.Get(lang, "market.notif.empty", "Sem notificacoes no momento.", "No notifications yet."),
                    "gm-notif-empty",
                    "GlobalMarketNotifEmpty");
                _notifListScroll.Add(emptyLbl);
            }
        }

        private int ResolveNotificationStatusMode()
        {
            if (Service == null || !Service.IsOnlineMode)
                return NotifStatusOffline;

            if (_sseClient != null && _sseClient.IsLiveSseConnected)
                return NotifStatusLive;

            return NotifStatusPolling;
        }

        private static string ResolveNotificationKindLabel(string kind, GameLanguage lang)
        {
            string normalized = string.IsNullOrWhiteSpace(kind) ? string.Empty : kind.Trim().ToLowerInvariant();
            switch (normalized)
            {
                case "sale":
                case "listing_sold":
                    return GlobalMarketLocalization.Get(lang, "market.notif.sale", "Anuncio vendido", "Listing sold");
                case "auction_bid":
                    return GlobalMarketLocalization.Get(lang, "market.notif.bid", "Novo lance no leilao", "New auction bid");
                case "auction_outbid":
                    return GlobalMarketLocalization.Get(lang, "market.notif.outbid", "Seu lance foi superado", "You were outbid");
                case "order_filled":
                    return GlobalMarketLocalization.Get(lang, "market.notif.order_filled", "Ordem atendida", "Buy order filled");
                case "wishlist_match":
                    return GlobalMarketLocalization.Get(lang, "market.notif.wish_match", "Item desejado disponivel", "Wishlist match");
                case "auction_won":
                    return GlobalMarketLocalization.Get(lang, "market.mail.kind.auction_won", "Leilao Vencido", "Auction Won");
                default:
                    return GlobalMarketLocalization.Get(lang, "market.notif.title", "Notificacao", "Notification");
            }
        }

        private static string FormatNotificationSummary(MarketNotificationEntry entry, GameLanguage lang)
        {
            if (entry == null)
                return string.Empty;

            string json = entry.PayloadJson;
            string kind = string.IsNullOrWhiteSpace(entry.Kind) ? string.Empty : entry.Kind.Trim().ToLowerInvariant();

            string itemName = string.Empty;
            if (!TryReadFlatJsonString(json, "itemName", out itemName) || string.IsNullOrWhiteSpace(itemName))
                TryReadFlatJsonString(json, "itemId", out itemName);

            long qty = 0L;
            if (!TryReadFlatJsonLong(json, "quantity", out qty))
                TryReadFlatJsonLong(json, "filledQty", out qty);

            long remainingQty = 0L;
            bool hasRemaining = TryReadFlatJsonLong(json, "remainingQty", out remainingQty);

            long amountSob = 0L;
            bool hasAmount = false;
            if (kind == "sale" || kind == "listing_sold")
                hasAmount = TryReadFlatJsonLong(json, "netSob", out amountSob) || TryReadFlatJsonLong(json, "totalSob", out amountSob);
            else if (kind == "auction_outbid")
                hasAmount = TryReadFlatJsonLong(json, "newBidSob", out amountSob);
            else if (kind == "order_filled")
                hasAmount = TryReadFlatJsonLong(json, "grossSob", out amountSob) || TryReadFlatJsonLong(json, "totalSob", out amountSob);
            else if (kind == "wishlist_match")
                hasAmount = TryReadFlatJsonLong(json, "unitPriceSob", out amountSob);
            else
                hasAmount = TryReadFlatJsonLong(json, "amountSob", out amountSob)
                            || TryReadFlatJsonLong(json, "totalSob", out amountSob)
                            || TryReadFlatJsonLong(json, "unitPriceSob", out amountSob);

            long refundSob = 0L;
            bool hasRefund = TryReadFlatJsonLong(json, "refundSob", out refundSob) && refundSob > 0L;

            bool isBuyout = false;
            TryReadFlatJsonBool(json, "buyout", out isBuyout);

            string actor = string.Empty;
            if (!TryReadFlatJsonString(json, "outbidBy", out actor)
                && !TryReadFlatJsonString(json, "bidderName", out actor)
                && !TryReadFlatJsonString(json, "buyerName", out actor))
            {
                TryReadFlatJsonString(json, "sellerName", out actor);
            }

            var sb = new StringBuilder(96);

            if (!string.IsNullOrWhiteSpace(itemName))
            {
                sb.Append(itemName.Trim());
                if (qty > 0L)
                {
                    sb.Append(" x");
                    sb.Append(qty.ToString("N0", CultureInfo.InvariantCulture));
                }
            }

            if (isBuyout && kind == "auction_outbid")
            {
                if (sb.Length > 0)
                    sb.Append(" - ");
                sb.Append(GlobalMarketLocalization.Get(lang, "market.auction.buyout_btn", "Comprar Ja", "Buyout"));
            }
            else if (hasAmount && amountSob > 0L)
            {
                if (sb.Length > 0)
                    sb.Append(" - ");
                if (kind == "sale" || kind == "listing_sold")
                    sb.Append('+');
                sb.Append(FormatSob(amountSob));
            }

            if (!string.IsNullOrWhiteSpace(actor))
            {
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append('(');
                sb.Append(actor.Trim());
                sb.Append(')');
            }

            if (hasRefund)
            {
                if (sb.Length > 0)
                    sb.Append(" | ");
                sb.Append(GlobalMarketLocalization.Get(lang, "market.mail.kind.bid_refund", "Estorno", "Refund"));
                sb.Append(": ");
                sb.Append(FormatSob(refundSob));
            }
            else if (kind == "order_filled" && hasRemaining)
            {
                if (sb.Length > 0)
                    sb.Append(" | ");
                sb.Append(GlobalMarketLocalization.Get(lang, "market.order.remaining", "Restante", "Remaining"));
                sb.Append(": ");
                sb.Append(Math.Max(0L, remainingQty).ToString("N0", CultureInfo.InvariantCulture));
            }

            if (sb.Length == 0 && entry.Id > 0L)
            {
                sb.Append('#');
                sb.Append(entry.Id.ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        private static string FormatNotificationTimestamp(long createdAtUnixMs)
        {
            if (createdAtUnixMs <= 0L)
                return string.Empty;

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            long diffSec = (nowMs - createdAtUnixMs) / 1000L;

            if (diffSec < 60L)
                return Math.Max(1L, diffSec).ToString(CultureInfo.InvariantCulture) + "s";

            long diffMin = diffSec / 60L;
            if (diffMin < 60L)
                return diffMin.ToString(CultureInfo.InvariantCulture) + "m";

            long diffHr = diffMin / 60L;
            if (diffHr < 24L)
                return diffHr.ToString(CultureInfo.InvariantCulture) + "h";

            long diffDays = diffHr / 24L;
            if (diffDays < 7L)
                return diffDays.ToString(CultureInfo.InvariantCulture) + "d";

            try
            {
                DateTimeOffset local = DateTimeOffset.FromUnixTimeMilliseconds(createdAtUnixMs).ToLocalTime();
                return local.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string BuildNotificationsRenderSignature(
            GameLanguage lang,
            int statusMode,
            int unreadCount,
            IReadOnlyList<MarketNotificationEntry> entries)
        {
            int count = entries != null ? entries.Count : 0;
            long firstId = 0L;
            long lastId = 0L;
            int readHash = 17;

            if (entries != null)
            {
                for (int i = 0; i < count; i++)
                {
                    MarketNotificationEntry entry = entries[i];
                    if (entry == null)
                        continue;
                    if (firstId == 0L)
                        firstId = entry.Id;
                    lastId = entry.Id;
                    unchecked
                    {
                        readHash = (readHash * 31) + (entry.IsRead ? 1 : 2);
                        readHash = (readHash * 31) + (int)(entry.Id ^ (entry.Id >> 32));
                    }
                }
            }

            return ((int)lang).ToString(CultureInfo.InvariantCulture)
                   + "|" + statusMode.ToString(CultureInfo.InvariantCulture)
                   + "|" + unreadCount.ToString(CultureInfo.InvariantCulture)
                   + "|" + count.ToString(CultureInfo.InvariantCulture)
                   + "|" + firstId.ToString(CultureInfo.InvariantCulture)
                   + "|" + lastId.ToString(CultureInfo.InvariantCulture)
                   + "|" + readHash.ToString(CultureInfo.InvariantCulture);
        }

        private static long GetMaxCachedNotificationId(IReadOnlyList<MarketNotificationEntry> entries)
        {
            if (entries == null)
                return 0L;

            long maxId = 0L;
            for (int i = 0; i < entries.Count; i++)
            {
                MarketNotificationEntry entry = entries[i];
                if (entry != null && entry.Id > maxId)
                    maxId = entry.Id;
            }
            return maxId;
        }

        private static bool HasAnyUnreadNotificationRow(IReadOnlyList<MarketNotificationEntry> entries)
        {
            if (entries == null)
                return false;

            for (int i = 0; i < entries.Count; i++)
            {
                MarketNotificationEntry entry = entries[i];
                if (entry != null && !entry.IsRead)
                    return true;
            }
            return false;
        }

        private void OnWishlistStarClicked(WishlistStarBinding binding)
        {
            if (binding == null || binding.Pending || Service == null)
                return;

            binding.Pending = true;
            if (binding.Button != null)
                binding.Button.SetEnabled(false);

            Service.ToggleWishlist(
                binding.ItemId,
                binding.ItemName,
                binding.ReferencePriceSob,
                (_, __) =>
                {
                    binding.Pending = false;
                    if (binding.Button != null)
                        binding.Button.SetEnabled(true);
                    UpdateWishlistStarBindingVisual(binding, ResolveLanguage());
                });
        }

        private void RefreshAllWishlistStarBindings()
        {
            GameLanguage lang = ResolveLanguage();
            for (int i = _wishlistStarBindings.Count - 1; i >= 0; i--)
            {
                WishlistStarBinding binding = _wishlistStarBindings[i];
                if (binding == null || binding.Button == null || binding.Button.parent == null)
                {
                    _wishlistStarBindings.RemoveAt(i);
                    continue;
                }

                UpdateWishlistStarBindingVisual(binding, lang);
            }
        }

        private void UpdateWishlistStarBindingVisual(WishlistStarBinding binding, GameLanguage lang)
        {
            if (binding == null || binding.Button == null)
                return;

            bool wishlisted = Service != null && Service.IsWishlisted(binding.ItemId);
            SetClassEnabled(binding.Button, "gm-wish-btn-active", wishlisted);
            binding.Button.tooltip = wishlisted
                ? GlobalMarketLocalization.Get(lang, "market.wish.remove", "Remover dos Desejos", "Remove from Wishlist")
                : GlobalMarketLocalization.Get(lang, "market.wish.add", "Adicionar aos Desejos", "Add to Wishlist");

            if (binding.Icon != null)
                SetBackgroundIcon(binding.Icon, wishlisted ? IconStarActive : IconStarIdle);

            if (binding.MatchBadge != null)
            {
                bool hasMatch = false;
                if (wishlisted && Service != null && Service.TryGetWishlistEntry(binding.ItemId, out MarketWishlistEntry entry) && entry != null)
                    hasMatch = entry.HasMatch;

                binding.MatchBadge.style.display = hasMatch ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasMatch)
                    binding.MatchBadge.text = GlobalMarketLocalization.Get(lang, "market.wish.match_badge", "NO ALVO", "MATCH").ToUpperInvariant();
            }
        }

        private void SnapshotWishlistIds()
        {
            _lastWishlistIds.Clear();
            IReadOnlyList<MarketWishlistEntry> wishlist = Service != null ? Service.Wishlist : null;
            if (wishlist == null)
                return;

            for (int i = 0; i < wishlist.Count; i++)
            {
                MarketWishlistEntry entry = wishlist[i];
                string id = entry != null ? NormalizeWishlistItemId(entry.ItemId) : string.Empty;
                if (!string.IsNullOrEmpty(id))
                    _lastWishlistIds.Add(id);
            }
        }

        private bool HasWishlistMembershipChanged()
        {
            IReadOnlyList<MarketWishlistEntry> wishlist = Service != null ? Service.Wishlist : null;
            int currentCount = 0;
            if (wishlist != null)
            {
                for (int i = 0; i < wishlist.Count; i++)
                {
                    MarketWishlistEntry entry = wishlist[i];
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.ItemId))
                        currentCount++;
                }
            }

            if (currentCount != _lastWishlistIds.Count)
            {
                SnapshotWishlistIds();
                return true;
            }

            if (wishlist != null)
            {
                int idx = 0;
                for (int i = 0; i < wishlist.Count; i++)
                {
                    MarketWishlistEntry entry = wishlist[i];
                    string id = entry != null ? NormalizeWishlistItemId(entry.ItemId) : string.Empty;
                    if (string.IsNullOrEmpty(id))
                        continue;

                    if (idx >= _lastWishlistIds.Count || !string.Equals(_lastWishlistIds[idx], id, StringComparison.Ordinal))
                    {
                        SnapshotWishlistIds();
                        return true;
                    }
                    idx++;
                }
            }

            return false;
        }

        private static string NormalizeWishlistItemId(string itemId)
        {
            return string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim().ToLowerInvariant();
        }

        // Flat JsonUtility-free scanner for server notification payloads (zero Dictionary).
        private static bool TryReadFlatJsonString(string json, string targetKey, out string value)
        {
            value = string.Empty;
            if (!TryLocateFlatJsonValue(json, targetKey, out int valStart, out int valEnd, out bool isQuoted))
                return false;

            if (!isQuoted)
                return false;

            value = UnescapeJsonRange(json, valStart, valEnd);
            return true;
        }

        private static bool TryReadFlatJsonLong(string json, string targetKey, out long value)
        {
            value = 0L;
            if (!TryLocateFlatJsonValue(json, targetKey, out int valStart, out int valEnd, out bool isQuoted))
                return false;

            if (valEnd <= valStart)
                return false;

            string token = isQuoted ? UnescapeJsonRange(json, valStart, valEnd) : json.Substring(valStart, valEnd - valStart).Trim();
            if (long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                return true;

            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                && !double.IsNaN(d)
                && !double.IsInfinity(d)
                && d >= long.MinValue
                && d <= long.MaxValue)
            {
                value = (long)Math.Round(d);
                return true;
            }

            return false;
        }

        private static bool TryReadFlatJsonBool(string json, string targetKey, out bool value)
        {
            value = false;
            if (!TryLocateFlatJsonValue(json, targetKey, out int valStart, out int valEnd, out bool isQuoted))
                return false;

            if (isQuoted || valEnd <= valStart)
                return false;

            string token = json.Substring(valStart, valEnd - valStart).Trim();
            if (string.Equals(token, "true", StringComparison.OrdinalIgnoreCase))
            {
                value = true;
                return true;
            }

            if (string.Equals(token, "false", StringComparison.OrdinalIgnoreCase))
            {
                value = false;
                return true;
            }

            return false;
        }

        private static bool TryLocateFlatJsonValue(
            string json,
            string targetKey,
            out int valueStart,
            out int valueEnd,
            out bool isQuoted)
        {
            valueStart = 0;
            valueEnd = 0;
            isQuoted = false;

            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(targetKey))
                return false;

            int len = json.Length;
            int i = 0;
            SkipJsonWhitespace(json, ref i, len);
            if (i >= len || json[i] != '{')
                return false;

            i++;
            while (i < len)
            {
                SkipJsonWhitespace(json, ref i, len);
                if (i >= len || json[i] == '}')
                    return false;

                if (json[i] == ',')
                {
                    i++;
                    continue;
                }

                if (json[i] != '"')
                    return false;

                int keyStart = i + 1;
                if (!TryScanJsonStringEnd(json, i, out int keyClose))
                    return false;

                string key = UnescapeJsonRange(json, keyStart, keyClose);
                i = keyClose + 1;
                SkipJsonWhitespace(json, ref i, len);
                if (i >= len || json[i] != ':')
                    return false;

                i++;
                SkipJsonWhitespace(json, ref i, len);
                if (i >= len)
                    return false;

                bool keyMatch = string.Equals(key, targetKey, StringComparison.Ordinal);
                char ch = json[i];
                if (ch == '"')
                {
                    int strStart = i + 1;
                    if (!TryScanJsonStringEnd(json, i, out int strClose))
                        return false;

                    if (keyMatch)
                    {
                        valueStart = strStart;
                        valueEnd = strClose;
                        isQuoted = true;
                        return true;
                    }

                    i = strClose + 1;
                }
                else if (ch == '{' || ch == '[')
                {
                    if (!TrySkipJsonContainer(json, ref i, len))
                        return false;
                }
                else
                {
                    int tokStart = i;
                    while (i < len)
                    {
                        char c = json[i];
                        if (c == ',' || c == '}')
                            break;
                        i++;
                    }

                    if (keyMatch)
                    {
                        valueStart = tokStart;
                        valueEnd = i;
                        isQuoted = false;
                        return true;
                    }
                }
            }

            return false;
        }

        private static void SkipJsonWhitespace(string json, ref int index, int len)
        {
            while (index < len)
            {
                char c = json[index];
                if (c != ' ' && c != '\t' && c != '\r' && c != '\n')
                    break;
                index++;
            }
        }

        private static bool TryScanJsonStringEnd(string json, int openQuoteIndex, out int closeQuoteIndex)
        {
            closeQuoteIndex = -1;
            int len = json.Length;
            int i = openQuoteIndex + 1;
            while (i < len)
            {
                char c = json[i];
                if (c == '\\')
                {
                    i += 2;
                    continue;
                }
                if (c == '"')
                {
                    closeQuoteIndex = i;
                    return true;
                }
                i++;
            }
            return false;
        }

        private static bool TrySkipJsonContainer(string json, ref int index, int len)
        {
            int depth = 0;
            bool inString = false;
            while (index < len)
            {
                char c = json[index];
                if (inString)
                {
                    if (c == '\\')
                    {
                        index += 2;
                        continue;
                    }
                    if (c == '"')
                        inString = false;
                    index++;
                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                }
                else if (c == '{' || c == '[')
                {
                    depth++;
                }
                else if (c == '}' || c == ']')
                {
                    depth--;
                    if (depth == 0)
                    {
                        index++;
                        return true;
                    }
                }

                index++;
            }
            return false;
        }

        private static string UnescapeJsonRange(string json, int start, int end)
        {
            if (end <= start)
                return string.Empty;

            bool hasBackslash = false;
            for (int i = start; i < end; i++)
            {
                if (json[i] == '\\')
                {
                    hasBackslash = true;
                    break;
                }
            }

            if (!hasBackslash)
                return json.Substring(start, end - start);

            var sb = new StringBuilder(end - start);
            for (int i = start; i < end; i++)
            {
                char c = json[i];
                if (c != '\\' || i + 1 >= end)
                {
                    sb.Append(c);
                    continue;
                }

                char next = json[++i];
                switch (next)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append(' '); break;
                    case 'r': break;
                    case 't': sb.Append(' '); break;
                    case 'u':
                        if (i + 4 < end
                            && int.TryParse(json.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codeUnit))
                        {
                            sb.Append((char)codeUnit);
                            i += 4;
                        }
                        break;
                    default:
                        sb.Append(next);
                        break;
                }
            }

            return sb.ToString();
        }
    }
}
