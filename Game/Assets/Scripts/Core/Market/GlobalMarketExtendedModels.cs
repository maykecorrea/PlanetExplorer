using System;

namespace PlanetDiscover.Core.Market
{
    /// <summary>
    /// Flat JsonUtility-safe DTO representing a Global Market auction listing.
    /// </summary>
    [Serializable]
    public sealed class MarketAuction
    {
        public string Id = "";
        public string SellerAccountId = "";
        public string SellerName = "";
        public string ItemId = "";
        public string ItemName = "";
        public string Category = "other";
        public int Quantity;
        public int StartingBidSob;
        public int MinIncrementSob = GlobalMarketExtendedRules.DefaultMinBidIncrementSob;
        public int BuyoutPriceSob;
        public int CurrentBidSob;
        public string CurrentBidderAccountId = "";
        public string CurrentBidderName = "";
        public int BidCount;
        public string EquipSlot = "";
        public int RarityTier;
        public int RequiredLevel;
        public string MetaJson = "{}";
        public string Status = "active";
        public long EndsAtUnixMs;
        public long CreatedAtUnixMs;
        public long UpdatedAtUnixMs;

        public bool IsActive =>
            string.Equals(Status, "active", StringComparison.OrdinalIgnoreCase);

        public bool HasBuyout => BuyoutPriceSob > 0;

        public MarketCategory CategoryEnum =>
            GlobalMarketRules.ParseServerCategory(Category, fallbackOther: true);

        public int MinNextBidSob => GlobalMarketExtendedRules.ComputeMinNextBid(this);
    }

    /// <summary>
    /// Flat JsonUtility-safe DTO representing a Global Market buy order.
    /// </summary>
    [Serializable]
    public sealed class MarketBuyOrder
    {
        public string Id = "";
        public string BuyerAccountId = "";
        public string BuyerName = "";
        public string ItemId = "";
        public string ItemName = "";
        public string Category = "other";
        public int Quantity;
        public int RemainingQty;
        public int UnitOfferSob;
        public string EquipSlot = "";
        public int RarityTier;
        public int RequiredLevel;
        public string Status = "active";
        public long ExpiresAtUnixMs;
        public long CreatedAtUnixMs;
        public long UpdatedAtUnixMs;

        public bool IsActive =>
            string.Equals(Status, "active", StringComparison.OrdinalIgnoreCase) && RemainingQty > 0;

        public MarketCategory CategoryEnum =>
            GlobalMarketRules.ParseServerCategory(Category, fallbackOther: true);

        public long RemainingEscrowSob =>
            GlobalMarketExtendedRules.ComputeBuyOrderEscrow(RemainingQty, UnitOfferSob);
    }

    /// <summary>
    /// Flat JsonUtility-safe DTO representing a player's wishlist entry and active match state.
    /// </summary>
    [Serializable]
    public sealed class MarketWishlistEntry
    {
        public string ItemId = "";
        public string ItemName = "";
        public int TargetMaxPriceSob;
        public long CreatedAtUnixMs;
        public int ActiveLowestPriceSob;
        public bool HasMatch;
    }

    /// <summary>
    /// Flat JsonUtility-safe DTO representing a persisted Global Market notification.
    /// Id matches the server SQLite INTEGER PRIMARY KEY AUTOINCREMENT sequence (sinceId / latestId / upToId).
    /// </summary>
    [Serializable]
    public sealed class MarketNotificationEntry
    {
        public long Id;
        public string Kind = "";
        public string PayloadJson = "{}";
        public bool IsRead;
        public long CreatedAtUnixMs;
    }

    /// <summary>
    /// Pure rules and limits (zero UnityEngine/Backend) for Global Market auctions, buy orders,
    /// wishlists, and duration formatting.
    /// </summary>
    public static class GlobalMarketExtendedRules
    {
        public const int MaxWishlistItems = 50;
        public const int MaxActiveAuctionsPerAccount = 20;
        public const int MaxActiveBuyOrdersPerAccount = 20;
        public const long AuctionSoftCloseWindowMs = 120_000L;
        public const int DefaultMinBidIncrementSob = 1;
        public const int MinAuctionDurationHours = 1;
        public const int MaxAuctionDurationHours = 168;

        /// <summary>
        /// Returns StartingBidSob (clamped >= 1) when there are no bids yet, otherwise
        /// CurrentBidSob + max(1, MinIncrementSob) clamped against int.MaxValue overflow.
        /// </summary>
        public static int ComputeMinNextBid(MarketAuction auction)
        {
            if (auction == null)
                return 1;

            if (auction.BidCount <= 0)
                return Math.Max(1, auction.StartingBidSob);

            long inc = Math.Max(DefaultMinBidIncrementSob, auction.MinIncrementSob);
            long next = (long)Math.Max(0, auction.CurrentBidSob) + inc;
            if (next < 1L)
                return 1;

            return next > int.MaxValue ? int.MaxValue : (int)next;
        }

        /// <summary>
        /// Computes total SOB escrow for a buy order without 32-bit overflow.
        /// </summary>
        public static long ComputeBuyOrderEscrow(int quantity, int unitOfferSob)
        {
            return GlobalMarketRules.ComputeTotalSob(unitOfferSob, quantity);
        }

        /// <summary>
        /// Computes gross, 5% fee, and seller net payout for a buy-order fill using GlobalMarketRules.
        /// </summary>
        public static void ComputeOrderFillSettlement(
            int filledQty,
            int unitOfferSob,
            out int grossSob,
            out int feeSob,
            out int netSob)
        {
            long gross = GlobalMarketRules.ComputeTotalSob(unitOfferSob, filledQty);
            if (gross <= 0L)
            {
                grossSob = 0;
                feeSob = 0;
                netSob = 0;
                return;
            }

            int fee = GlobalMarketRules.ComputeFeeSob(gross);
            int net = GlobalMarketRules.ComputeNetProceedsSob(gross);
            grossSob = gross > int.MaxValue ? int.MaxValue : (int)gross;
            feeSob = fee;
            netSob = net;
        }

        public static bool CanBidOnAuction(
            MarketAuction auction,
            string bidderAccountId,
            int bidAmountSob,
            long nowUnixMs,
            out string errorKey)
        {
            if (auction == null)
            {
                errorKey = "market.err.auction_not_found";
                return false;
            }

            if (!auction.IsActive || (auction.EndsAtUnixMs > 0L && nowUnixMs >= auction.EndsAtUnixMs))
            {
                errorKey = "market.err.auction_ended";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(bidderAccountId)
                && !string.IsNullOrWhiteSpace(auction.SellerAccountId)
                && string.Equals(auction.SellerAccountId, bidderAccountId, StringComparison.OrdinalIgnoreCase))
            {
                errorKey = "market.err.own_auction";
                return false;
            }

            if (bidAmountSob < ComputeMinNextBid(auction))
            {
                errorKey = "market.err.bid_too_low";
                return false;
            }

            errorKey = string.Empty;
            return true;
        }

        public static bool CanBuyoutAuction(
            MarketAuction auction,
            string buyerAccountId,
            long nowUnixMs,
            out string errorKey)
        {
            if (auction == null)
            {
                errorKey = "market.err.auction_not_found";
                return false;
            }

            if (!auction.IsActive || (auction.EndsAtUnixMs > 0L && nowUnixMs >= auction.EndsAtUnixMs))
            {
                errorKey = "market.err.auction_ended";
                return false;
            }

            if (auction.BuyoutPriceSob <= 0)
            {
                errorKey = "market.err.buyout_disabled";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(buyerAccountId)
                && !string.IsNullOrWhiteSpace(auction.SellerAccountId)
                && string.Equals(auction.SellerAccountId, buyerAccountId, StringComparison.OrdinalIgnoreCase))
            {
                errorKey = "market.err.own_auction";
                return false;
            }

            errorKey = string.Empty;
            return true;
        }

        public static bool CanCancelAuction(
            MarketAuction auction,
            string sellerAccountId,
            out string errorKey)
        {
            if (auction == null)
            {
                errorKey = "market.err.auction_not_found";
                return false;
            }

            if (!auction.IsActive)
            {
                errorKey = "market.err.auction_ended";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(auction.SellerAccountId)
                && !string.Equals(auction.SellerAccountId, sellerAccountId, StringComparison.OrdinalIgnoreCase))
            {
                errorKey = "market.err.not_owner";
                return false;
            }

            if (auction.BidCount > 0)
            {
                errorKey = "market.err.auction_has_bids";
                return false;
            }

            errorKey = string.Empty;
            return true;
        }

        public static bool CanFulfillBuyOrder(
            MarketBuyOrder order,
            string sellerAccountId,
            int quantity,
            long nowUnixMs,
            out string errorKey)
        {
            if (order == null)
            {
                errorKey = "market.err.order_not_found";
                return false;
            }

            if (!order.IsActive || (order.ExpiresAtUnixMs > 0L && nowUnixMs >= order.ExpiresAtUnixMs))
            {
                errorKey = "market.err.order_closed";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(sellerAccountId)
                && !string.IsNullOrWhiteSpace(order.BuyerAccountId)
                && string.Equals(order.BuyerAccountId, sellerAccountId, StringComparison.OrdinalIgnoreCase))
            {
                errorKey = "market.err.own_order";
                return false;
            }

            if (quantity < 1)
            {
                errorKey = "market.err.invalid_quantity";
                return false;
            }

            if (quantity > order.RemainingQty)
            {
                errorKey = "market.err.insufficient_quantity";
                return false;
            }

            errorKey = string.Empty;
            return true;
        }

        public static bool CanAddWishlistEntry(
            int currentCount,
            string itemId,
            bool alreadyPresent,
            out string errorKey)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                errorKey = "market.err.invalid_item";
                return false;
            }

            if (!alreadyPresent && currentCount >= MaxWishlistItems)
            {
                errorKey = "market.err.wishlist_full";
                return false;
            }

            errorKey = string.Empty;
            return true;
        }

        /// <summary>
        /// Formats remaining duration in compact ASCII form (e.g. "3d 4h", "2h 15m", "45m", "12s", "Ended").
        /// </summary>
        public static string FormatRemainingDuration(long endsAtMs, long nowMs)
        {
            if (endsAtMs <= nowMs)
                return "Ended";

            long diffMs;
            if (nowMs < 0L && endsAtMs > long.MaxValue + nowMs)
                diffMs = long.MaxValue;
            else
                diffMs = endsAtMs - nowMs;

            if (diffMs <= 0L)
                return "Ended";

            long totalSeconds = diffMs > long.MaxValue - 999L
                ? long.MaxValue / 1000L
                : (diffMs + 999L) / 1000L;

            if (totalSeconds >= 86400L)
            {
                long days = totalSeconds / 86400L;
                long hours = (totalSeconds % 86400L) / 3600L;
                return hours > 0L ? days + "d " + hours + "h" : days + "d";
            }

            if (totalSeconds >= 3600L)
            {
                long hours = totalSeconds / 3600L;
                long minutes = (totalSeconds % 3600L) / 60L;
                return minutes > 0L ? hours + "h " + minutes + "m" : hours + "h";
            }

            if (totalSeconds >= 60L)
            {
                long minutes = totalSeconds / 60L;
                return minutes + "m";
            }

            return totalSeconds + "s";
        }
    }
}
