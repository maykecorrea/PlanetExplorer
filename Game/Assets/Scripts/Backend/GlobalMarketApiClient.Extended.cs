using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Market;
using UnityEngine.Networking;

namespace PlanetDiscover.Backend
{
    // =========================================================================
    // Extended DTOs (JsonUtility-safe, no Dictionary) for auctions, buy orders,
    // wishlist, and notifications matching Server/global_market.mjs.
    // =========================================================================

    [Serializable]
    public sealed class MarketAuctionDto
    {
        public string id;
        public string sellerAccountId;
        public string sellerName;
        public string itemId;
        public string itemName;
        public string category;
        public int quantity;
        public int startingBidSob;
        public int minIncrementSob;
        public int buyoutPriceSob;
        public int currentBidSob;
        public string currentBidderAccountId;
        public string currentBidderName;
        public int bidCount;
        public int minNextBidSob;
        public string equipSlot;
        public int rarityTier;
        public int requiredLevel;
        public string metaJson;
        public string status;
        public long endsAt;
        public long createdAt;
        public long updatedAt;

        public MarketAuction ToModel() => new MarketAuction
        {
            Id = id ?? string.Empty,
            SellerAccountId = sellerAccountId ?? string.Empty,
            SellerName = sellerName ?? string.Empty,
            ItemId = itemId ?? string.Empty,
            ItemName = !string.IsNullOrEmpty(itemName) ? itemName : (itemId ?? string.Empty),
            Category = string.IsNullOrEmpty(category) ? "other" : category,
            Quantity = Math.Max(0, quantity),
            StartingBidSob = Math.Max(0, startingBidSob),
            MinIncrementSob = Math.Max(GlobalMarketExtendedRules.DefaultMinBidIncrementSob, minIncrementSob),
            BuyoutPriceSob = Math.Max(0, buyoutPriceSob),
            CurrentBidSob = Math.Max(0, currentBidSob),
            CurrentBidderAccountId = currentBidderAccountId ?? string.Empty,
            CurrentBidderName = currentBidderName ?? string.Empty,
            BidCount = Math.Max(0, bidCount),
            EquipSlot = equipSlot ?? string.Empty,
            RarityTier = Math.Max(0, rarityTier),
            RequiredLevel = Math.Max(0, requiredLevel),
            MetaJson = string.IsNullOrWhiteSpace(metaJson) ? "{}" : metaJson,
            Status = string.IsNullOrEmpty(status) ? "active" : status,
            EndsAtUnixMs = endsAt,
            CreatedAtUnixMs = createdAt,
            UpdatedAtUnixMs = updatedAt
        };
    }

    [Serializable]
    public sealed class MarketAuctionsResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public int total;
        public int activeCount;
        public List<MarketAuctionDto> auctions = new List<MarketAuctionDto>();
    }

    [Serializable]
    public sealed class MarketAuctionMutationResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string reason;
        public int retryAfterSec;
        public MarketAuctionDto auction;
        public int minNextBid;
        public bool outbidRefundQueued;
        public bool softCloseExtended;
        public int feeSob;
        public int sellerNetSob;
        public MarketMailboxDto mail;
    }

    [Serializable]
    public sealed class MarketBuyOrderDto
    {
        public string id;
        public string buyerAccountId;
        public string buyerName;
        public string itemId;
        public string itemName;
        public string category;
        public int quantity;
        public int remainingQty;
        public int unitOfferSob;
        public long escrowRemainingSob;
        public string equipSlot;
        public int rarityTier;
        public int requiredLevel;
        public string status;
        public long expiresAt;
        public long createdAt;
        public long updatedAt;

        public MarketBuyOrder ToModel() => new MarketBuyOrder
        {
            Id = id ?? string.Empty,
            BuyerAccountId = buyerAccountId ?? string.Empty,
            BuyerName = buyerName ?? string.Empty,
            ItemId = itemId ?? string.Empty,
            ItemName = !string.IsNullOrEmpty(itemName) ? itemName : (itemId ?? string.Empty),
            Category = string.IsNullOrEmpty(category) ? "other" : category,
            Quantity = Math.Max(0, quantity),
            RemainingQty = Math.Max(0, remainingQty),
            UnitOfferSob = Math.Max(0, unitOfferSob),
            EquipSlot = equipSlot ?? string.Empty,
            RarityTier = Math.Max(0, rarityTier),
            RequiredLevel = Math.Max(0, requiredLevel),
            Status = string.IsNullOrEmpty(status) ? "active" : status,
            ExpiresAtUnixMs = expiresAt,
            CreatedAtUnixMs = createdAt,
            UpdatedAtUnixMs = updatedAt
        };
    }

    [Serializable]
    public sealed class MarketBuyOrdersResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public int total;
        public int activeCount;
        public List<MarketBuyOrderDto> orders = new List<MarketBuyOrderDto>();
    }

    [Serializable]
    public sealed class MarketBuyOrderMutationResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string reason;
        public int retryAfterSec;
        public MarketBuyOrderDto order;
        public long escrowSob;
        public int filledQty;
        public int remainingQty;
        public long grossSob;
        public int feeSob;
        public int netSob;
        public int refundSob;
    }

    [Serializable]
    public sealed class MarketWishlistEntryDto
    {
        public string itemId;
        public string itemName;
        public int targetMaxPriceSob;
        public long createdAt;
        public int activeLowestPriceSob;
        public int activeListingCount;
        public bool hasMatch;

        public MarketWishlistEntry ToModel() => new MarketWishlistEntry
        {
            ItemId = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim().ToLowerInvariant(),
            ItemName = !string.IsNullOrEmpty(itemName) ? itemName : (itemId ?? string.Empty),
            TargetMaxPriceSob = Math.Max(0, targetMaxPriceSob),
            CreatedAtUnixMs = createdAt,
            ActiveLowestPriceSob = Math.Max(0, activeLowestPriceSob),
            HasMatch = hasMatch
        };
    }

    [Serializable]
    public sealed class MarketWishlistResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public List<MarketWishlistEntryDto> items = new List<MarketWishlistEntryDto>();
        public List<MarketWishlistEntryDto> matches = new List<MarketWishlistEntryDto>();
    }

    [Serializable]
    public sealed class MarketWishlistUpsertResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public MarketWishlistEntryDto entry;
        public int total;
    }

    [Serializable]
    public sealed class MarketWishlistDeleteResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public bool removed;
    }

    [Serializable]
    public sealed class MarketNotificationDto
    {
        public long id;
        public string kind;
        public string payloadJson;
        public long readAt;
        public bool isRead;
        public long createdAt;

        public MarketNotificationEntry ToModel() => new MarketNotificationEntry
        {
            Id = Math.Max(0L, id),
            Kind = kind ?? string.Empty,
            PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson,
            IsRead = isRead || readAt > 0L,
            CreatedAtUnixMs = createdAt
        };
    }

    [Serializable]
    public sealed class MarketNotificationsResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public List<MarketNotificationDto> notifications = new List<MarketNotificationDto>();
        public int unreadCount;
        public long latestId;
    }

    [Serializable]
    public sealed class MarketNotificationsReadResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public int updated;
        public int unreadCount;
    }

    [Serializable]
    internal sealed class CreateMarketAuctionBody
    {
        public string itemId;
        public string itemName;
        public string category;
        public int quantity;
        public int startingBidSob;
        public int minIncrementSob;
        public int buyoutPriceSob;
        public int durationHours;
        public string sellerName;
        public string equipSlot;
        public int rarityTier;
        public int requiredLevel;
        public string metaJson;
    }

    [Serializable]
    internal sealed class PlaceAuctionBidBody
    {
        public int amountSob;
        public string bidderName;
    }

    [Serializable]
    internal sealed class BuyoutAuctionBody
    {
        public string buyerName;
    }

    [Serializable]
    internal sealed class CreateBuyOrderBody
    {
        public string itemId;
        public string itemName;
        public string category;
        public int quantity;
        public int unitOfferSob;
        public int durationHours;
        public string buyerName;
        public string equipSlot;
        public int rarityTier;
        public int requiredLevel;
    }

    [Serializable]
    internal sealed class FulfillBuyOrderBody
    {
        public int quantity;
        public string sellerName;
    }

    [Serializable]
    internal sealed class UpsertWishlistBody
    {
        public string itemId;
        public string itemName;
        public int targetMaxPriceSob;
    }

    [Serializable]
    internal sealed class MarkNotificationsReadUpToBody
    {
        public long upToId;
    }

    [Serializable]
    internal sealed class MarkNotificationsReadIdsBody
    {
        public List<long> ids = new List<long>();
    }

    public sealed partial class GlobalMarketApiClient
    {
        public void FetchAuctions(
            MarketCategory category,
            string search,
            string status,
            int limit,
            int offset,
            bool blocking,
            Action<VpsResult<MarketAuctionsResponseDto>> cb,
            string token = null)
        {
            string cat = GlobalMarketRules.ToServerCategory(category);
            string st = string.IsNullOrWhiteSpace(status) ? "active" : status.Trim().ToLowerInvariant();
            int clampedLimit = Math.Max(1, Math.Min(GlobalMarketRules.MaxPageSize, limit > 0 ? limit : GlobalMarketRules.DefaultPageSize));
            int clampedOffset = Math.Max(0, offset);

            string path = $"/api/market/auctions?category={UnityWebRequest.EscapeURL(cat)}&status={UnityWebRequest.EscapeURL(st)}&limit={clampedLimit}&offset={clampedOffset}";
            if (!string.IsNullOrWhiteSpace(search))
                path += "&q=" + UnityWebRequest.EscapeURL(search.Trim());

            Send(Req("GET", path, token), blocking, cb);
        }

        public void CreateAuction(
            string itemId,
            string itemName,
            string category,
            int quantity,
            int startingBidSob,
            int minIncrementSob,
            int buyoutPriceSob,
            int durationHours,
            string sellerName,
            bool blocking,
            Action<VpsResult<MarketAuctionMutationResponseDto>> cb,
            string token = null,
            string equipSlot = "",
            int rarityTier = 0,
            int requiredLevel = 0,
            string metaJson = "{}")
        {
            Send(Req("POST", "/api/market/auctions", token, new CreateMarketAuctionBody
            {
                itemId = itemId ?? string.Empty,
                itemName = itemName ?? string.Empty,
                category = string.IsNullOrWhiteSpace(category) ? "other" : category,
                quantity = quantity,
                startingBidSob = startingBidSob,
                minIncrementSob = Math.Max(GlobalMarketExtendedRules.DefaultMinBidIncrementSob, minIncrementSob),
                buyoutPriceSob = Math.Max(0, buyoutPriceSob),
                durationHours = durationHours,
                sellerName = sellerName ?? string.Empty,
                equipSlot = equipSlot ?? string.Empty,
                rarityTier = Math.Max(0, rarityTier),
                requiredLevel = Math.Max(0, requiredLevel),
                metaJson = string.IsNullOrWhiteSpace(metaJson) ? "{}" : metaJson
            }), blocking, cb);
        }

        public void PlaceAuctionBid(
            string auctionId,
            int amountSob,
            string bidderName,
            bool blocking,
            Action<VpsResult<MarketAuctionMutationResponseDto>> cb,
            string token = null)
        {
            string safeId = Uri.EscapeDataString((auctionId ?? string.Empty).Trim());
            Send(Req("POST", $"/api/market/auctions/{safeId}/bid", token, new PlaceAuctionBidBody
            {
                amountSob = amountSob,
                bidderName = bidderName ?? string.Empty
            }), blocking, cb);
        }

        public void BuyoutAuction(
            string auctionId,
            string buyerName,
            bool blocking,
            Action<VpsResult<MarketAuctionMutationResponseDto>> cb,
            string token = null)
        {
            string safeId = Uri.EscapeDataString((auctionId ?? string.Empty).Trim());
            Send(Req("POST", $"/api/market/auctions/{safeId}/buyout", token, new BuyoutAuctionBody
            {
                buyerName = buyerName ?? string.Empty
            }), blocking, cb);
        }

        public void CancelAuction(
            string auctionId,
            bool blocking,
            Action<VpsResult<MarketAuctionMutationResponseDto>> cb,
            string token = null)
        {
            string safeId = Uri.EscapeDataString((auctionId ?? string.Empty).Trim());
            Send(Req("POST", $"/api/market/auctions/{safeId}/cancel", token, new EmptyMarketBody()), blocking, cb);
        }

        public void FetchBuyOrders(
            MarketCategory category,
            string search,
            string status,
            int limit,
            int offset,
            bool blocking,
            Action<VpsResult<MarketBuyOrdersResponseDto>> cb,
            string token = null)
        {
            string cat = GlobalMarketRules.ToServerCategory(category);
            string st = string.IsNullOrWhiteSpace(status) ? "active" : status.Trim().ToLowerInvariant();
            int clampedLimit = Math.Max(1, Math.Min(GlobalMarketRules.MaxPageSize, limit > 0 ? limit : GlobalMarketRules.DefaultPageSize));
            int clampedOffset = Math.Max(0, offset);

            string path = $"/api/market/buy-orders?category={UnityWebRequest.EscapeURL(cat)}&status={UnityWebRequest.EscapeURL(st)}&limit={clampedLimit}&offset={clampedOffset}";
            if (!string.IsNullOrWhiteSpace(search))
                path += "&q=" + UnityWebRequest.EscapeURL(search.Trim());

            Send(Req("GET", path, token), blocking, cb);
        }

        public void CreateBuyOrder(
            string itemId,
            string itemName,
            string category,
            int quantity,
            int unitOfferSob,
            int durationHours,
            string buyerName,
            bool blocking,
            Action<VpsResult<MarketBuyOrderMutationResponseDto>> cb,
            string token = null,
            string equipSlot = "",
            int rarityTier = 0,
            int requiredLevel = 0)
        {
            Send(Req("POST", "/api/market/buy-orders", token, new CreateBuyOrderBody
            {
                itemId = itemId ?? string.Empty,
                itemName = itemName ?? string.Empty,
                category = string.IsNullOrWhiteSpace(category) ? "other" : category,
                quantity = quantity,
                unitOfferSob = unitOfferSob,
                durationHours = durationHours,
                buyerName = buyerName ?? string.Empty,
                equipSlot = equipSlot ?? string.Empty,
                rarityTier = Math.Max(0, rarityTier),
                requiredLevel = Math.Max(0, requiredLevel)
            }), blocking, cb);
        }

        public void FulfillBuyOrder(
            string orderId,
            int quantity,
            string sellerName,
            bool blocking,
            Action<VpsResult<MarketBuyOrderMutationResponseDto>> cb,
            string token = null)
        {
            string safeId = Uri.EscapeDataString((orderId ?? string.Empty).Trim());
            Send(Req("POST", $"/api/market/buy-orders/{safeId}/fulfill", token, new FulfillBuyOrderBody
            {
                quantity = quantity,
                sellerName = sellerName ?? string.Empty
            }), blocking, cb);
        }

        public void CancelBuyOrder(
            string orderId,
            bool blocking,
            Action<VpsResult<MarketBuyOrderMutationResponseDto>> cb,
            string token = null)
        {
            string safeId = Uri.EscapeDataString((orderId ?? string.Empty).Trim());
            Send(Req("POST", $"/api/market/buy-orders/{safeId}/cancel", token, new EmptyMarketBody()), blocking, cb);
        }

        public void FetchWishlist(
            bool blocking,
            Action<VpsResult<MarketWishlistResponseDto>> cb,
            string token = null)
        {
            Send(Req("GET", "/api/market/wishlist", token), blocking, cb);
        }

        public void UpsertWishlist(
            string itemId,
            string itemName,
            int targetMaxPriceSob,
            bool blocking,
            Action<VpsResult<MarketWishlistUpsertResponseDto>> cb,
            string token = null)
        {
            Send(Req("POST", "/api/market/wishlist", token, new UpsertWishlistBody
            {
                itemId = itemId ?? string.Empty,
                itemName = itemName ?? string.Empty,
                targetMaxPriceSob = Math.Max(0, targetMaxPriceSob)
            }), blocking, cb);
        }

        public void DeleteWishlist(
            string itemId,
            bool blocking,
            Action<VpsResult<MarketWishlistDeleteResponseDto>> cb,
            string token = null)
        {
            string safeId = Uri.EscapeDataString((itemId ?? string.Empty).Trim());
            Send(Req("DELETE", $"/api/market/wishlist/{safeId}", token), blocking, cb);
        }

        public void FetchNotifications(
            long sinceId,
            int limit,
            bool blocking,
            Action<VpsResult<MarketNotificationsResponseDto>> cb,
            string token = null)
        {
            long safeSince = Math.Max(0L, sinceId);
            int safeLimit = Math.Max(1, Math.Min(100, limit > 0 ? limit : 30));
            Send(Req("GET", $"/api/market/notifications?sinceId={safeSince}&limit={safeLimit}", token), blocking, cb);
        }

        public void MarkNotificationsReadUpTo(
            long upToId,
            bool blocking,
            Action<VpsResult<MarketNotificationsReadResponseDto>> cb,
            string token = null)
        {
            Send(Req("POST", "/api/market/notifications/read", token, new MarkNotificationsReadUpToBody
            {
                upToId = Math.Max(0L, upToId)
            }), blocking, cb);
        }

        public void MarkNotificationsReadIds(
            IList<long> ids,
            bool blocking,
            Action<VpsResult<MarketNotificationsReadResponseDto>> cb,
            string token = null)
        {
            var body = new MarkNotificationsReadIdsBody();
            if (ids != null)
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    if (ids[i] > 0L)
                        body.ids.Add(ids[i]);
                }
            }
            Send(Req("POST", "/api/market/notifications/read", token, body), blocking, cb);
        }

        public string BuildStreamUrl(long lastEventId = 0L, string queryToken = null)
        {
            string url = ResolveBaseUrl() + "/api/market/stream";
            bool hasQuery = false;
            if (lastEventId > 0L)
            {
                url += "?lastEventId=" + lastEventId;
                hasQuery = true;
            }
            if (!string.IsNullOrEmpty(queryToken))
            {
                url += (hasQuery ? "&" : "?") + "token=" + Uri.EscapeDataString(queryToken);
            }
            return url;
        }
    }
}
