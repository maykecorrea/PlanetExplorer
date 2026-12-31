using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Market;
using UnityEngine;
using UnityEngine.Networking;

namespace PlanetDiscover.Backend
{
    // =========================================================================
    // DTOs JSON (compativeis com JsonUtility do Unity e Server/global_market.mjs)
    // =========================================================================

    [Serializable]
    public sealed class MarketListingDto
    {
        public string id;
        public string sellerAccountId;
        public string sellerName;
        public bool isNpc;
        public string itemId;
        public string itemName;
        public string category;
        public int quality;
        public int quantity;
        public int remainingQty;
        public int unitPriceSob;
        public long totalRemainingSob;
        public string status;
        public long expiresAt;
        public long createdAt;
        public long updatedAt;
        public string equipSlot;
        public int rarityTier;
        public int requiredLevel;
        public string metaJson;

        public MarketListing ToModel() => new MarketListing
        {
            Id = id ?? string.Empty,
            SellerAccountId = sellerAccountId ?? string.Empty,
            SellerName = sellerName ?? string.Empty,
            ItemId = itemId ?? string.Empty,
            ItemName = !string.IsNullOrEmpty(itemName) ? itemName : (itemId ?? string.Empty),
            Category = string.IsNullOrEmpty(category) ? "other" : category,
            Quality = quality,
            Quantity = Math.Max(0, quantity),
            RemainingQty = Math.Max(0, remainingQty),
            UnitPriceSob = Math.Max(0, unitPriceSob),
            Status = string.IsNullOrEmpty(status) ? "active" : status,
            ExpiresAtMs = expiresAt,
            CreatedAtMs = createdAt,
            UpdatedAtMs = updatedAt,
            EquipSlot = equipSlot ?? string.Empty,
            RarityTier = Math.Max(0, rarityTier),
            RequiredLevel = Math.Max(0, requiredLevel),
            MetaJson = string.IsNullOrWhiteSpace(metaJson) ? "{}" : metaJson
        };
    }

    [Serializable]
    public sealed class MarketSaleDto
    {
        public string id;
        public string listingId;
        public string itemId;
        public string itemName;
        public string category;
        public int quality;
        public int quantity;
        public int unitPriceSob;
        public long totalSob;
        public int feeSob;
        public string sellerAccountId;
        public string sellerName;
        public string buyerAccountId;
        public string buyerName;
        public long soldAt;
        public string equipSlot;
        public int rarityTier;
        public int requiredLevel;
        public string metaJson;

        public MarketSaleRecord ToModel() => new MarketSaleRecord
        {
            Id = id ?? string.Empty,
            ListingId = listingId ?? string.Empty,
            ItemId = itemId ?? string.Empty,
            ItemName = !string.IsNullOrEmpty(itemName) ? itemName : (itemId ?? string.Empty),
            Category = string.IsNullOrEmpty(category) ? "other" : category,
            Quality = quality,
            Quantity = Math.Max(0, quantity),
            UnitPriceSob = Math.Max(0, unitPriceSob),
            TotalSob = Math.Max(0L, totalSob),
            FeeSob = Math.Max(0, feeSob),
            SellerAccountId = sellerAccountId ?? string.Empty,
            SellerName = sellerName ?? string.Empty,
            BuyerAccountId = buyerAccountId ?? string.Empty,
            BuyerName = buyerName ?? string.Empty,
            SoldAtMs = soldAt,
            EquipSlot = equipSlot ?? string.Empty,
            RarityTier = Math.Max(0, rarityTier),
            RequiredLevel = Math.Max(0, requiredLevel),
            MetaJson = string.IsNullOrWhiteSpace(metaJson) ? "{}" : metaJson
        };
    }

    [Serializable]
    public sealed class MarketMailboxDto
    {
        public string id;
        public string accountId;
        public string kind;
        public string listingId;
        public string itemId;
        public string itemName;
        public string category;
        public int quality;
        public int quantity;
        public int sobAmount;
        public string note;
        public long createdAt;
        public long claimedAt;
        public bool claimed;
        public string equipSlot;
        public int rarityTier;
        public int requiredLevel;
        public string metaJson;

        public MarketMailboxItem ToModel()
        {
            long effectiveClaimedAt = claimedAt;
            if (claimed && effectiveClaimedAt <= 0L)
                effectiveClaimedAt = createdAt > 0L ? createdAt : 1L;

            return new MarketMailboxItem
            {
                Id = id ?? string.Empty,
                AccountId = accountId ?? string.Empty,
                Kind = string.IsNullOrEmpty(kind) ? "proceeds" : kind,
                ListingId = listingId ?? string.Empty,
                ItemId = itemId ?? string.Empty,
                ItemName = itemName ?? string.Empty,
                Category = string.IsNullOrEmpty(category) ? "other" : category,
                Quality = quality,
                Quantity = Math.Max(0, quantity),
                SobAmount = Math.Max(0, sobAmount),
                Note = note ?? string.Empty,
                CreatedAtMs = createdAt,
                ClaimedAtMs = effectiveClaimedAt,
                EquipSlot = equipSlot ?? string.Empty,
                RarityTier = Math.Max(0, rarityTier),
                RequiredLevel = Math.Max(0, requiredLevel),
                MetaJson = string.IsNullOrWhiteSpace(metaJson) ? "{}" : metaJson
            };
        }
    }

    [Serializable]
    public sealed class MarketCategoryCountDto
    {
        public string category;
        public int count;

        public MarketCategoryCount ToModel() => new MarketCategoryCount
        {
            Category = string.IsNullOrWhiteSpace(category) ? string.Empty : category.Trim().ToLowerInvariant(),
            Count = Math.Max(0, count)
        };
    }

    [Serializable]
    public sealed class MarketItemAvgPriceDto
    {
        public string itemId;
        public int avgPrice;
        public int salesCount;

        public MarketItemAvgPrice ToModel() => new MarketItemAvgPrice
        {
            ItemId = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim().ToLowerInvariant(),
            AvgPrice = Math.Max(0, avgPrice),
            SalesCount = Math.Max(0, salesCount)
        };
    }

    [Serializable]
    public sealed class MarketMerchantProgressDto
    {
        public int totalListingsCreated;
        public int totalPurchases;
        public int totalSales;
        public long totalVolumeSob;
        public int totalDealsSniped;
        public int bonusMissionXp;
        public int streakDays;
        public string lastTradeDayKeyUtc;
        public string dailyDayKeyUtc;
        public List<string> dailyMissionIds = new List<string>();
        public List<int> dailyMissionProgress = new List<int>();
        public List<bool> dailyMissionClaimed = new List<bool>();
        public List<string> unlockedBadges = new List<string>();
        public long serverUpdatedAtMs;
        public int xp;
        public string tier;

        public MerchantProgressState ToModel()
        {
            var model = new MerchantProgressState
            {
                TotalListingsCreated = Math.Max(0, totalListingsCreated),
                TotalPurchases = Math.Max(0, totalPurchases),
                TotalSales = Math.Max(0, totalSales),
                TotalVolumeSob = Math.Max(0L, totalVolumeSob),
                TotalDealsSniped = Math.Max(0, totalDealsSniped),
                BonusMissionXp = Math.Max(0, bonusMissionXp),
                StreakDays = Math.Max(0, streakDays),
                LastTradeDayKeyUtc = lastTradeDayKeyUtc ?? string.Empty,
                DailyDayKeyUtc = dailyDayKeyUtc ?? string.Empty,
                DailyMissionIds = dailyMissionIds != null ? new List<string>(dailyMissionIds) : new List<string>(),
                DailyMissionProgress = dailyMissionProgress != null ? new List<int>(dailyMissionProgress) : new List<int>(),
                DailyMissionClaimed = dailyMissionClaimed != null ? new List<bool>(dailyMissionClaimed) : new List<bool>(),
                UnlockedBadges = unlockedBadges != null ? new List<string>(unlockedBadges) : new List<string>(),
                ServerSynced = true,
                ServerUpdatedAtMs = Math.Max(0L, serverUpdatedAtMs)
            };
            model.EnsureNormalized();
            return model;
        }
    }

    [Serializable]
    public sealed class MarketMissionClaimResponseDto
    {
        public bool ok;
        public string code;
        public string missionId;
        public int rewardXp;
        public MarketMerchantProgressDto merchantProgress;
        public string error;
        public string message;
        public int retryAfterSec;
    }

    [Serializable]
    public sealed class MarketListingsResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public int total;
        public int activeCount;
        public bool hasMore;
        public int totalActive;
        public List<MarketCategoryCountDto> categoryCounts = new List<MarketCategoryCountDto>();
        public List<MarketItemAvgPriceDto> itemAvgPrices = new List<MarketItemAvgPriceDto>();
        public int hotDealsCount;
        public MarketListingDto featured;
        public int featuredAvgPrice;
        public List<MarketListingDto> listings = new List<MarketListingDto>();
    }

    [Serializable]
    public sealed class MarketItemStatsResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public string itemId;
        public int avgPrice;
        public int minPrice;
        public int maxPrice;
        public int activeLowest;
        public int recentSalesCount;
        public List<MarketSaleDto> recentSales = new List<MarketSaleDto>();

        public MarketItemPriceStats ToModel()
        {
            var stats = new MarketItemPriceStats
            {
                ItemId = itemId ?? string.Empty,
                AvgPrice = Math.Max(0, avgPrice),
                MinPrice = Math.Max(0, minPrice),
                MaxPrice = Math.Max(0, maxPrice),
                ActiveLowest = Math.Max(0, activeLowest),
                RecentSalesCount = Math.Max(0, recentSalesCount)
            };

            if (recentSales != null)
            {
                for (int i = 0; i < recentSales.Count; i++)
                {
                    if (recentSales[i] != null)
                        stats.RecentSales.Add(recentSales[i].ToModel());
                }
            }

            return stats;
        }
    }

    [Serializable]
    public sealed class MarketMyResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public int pendingClaimCount;
        public List<MarketListingDto> listings = new List<MarketListingDto>();
        public List<MarketMailboxDto> mailbox = new List<MarketMailboxDto>();
        public List<MarketSaleDto> recentSales = new List<MarketSaleDto>();
        public MarketMerchantProgressDto merchantProgress;
    }

    [Serializable]
    public sealed class MarketCreateListingResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string reason;
        public string itemId;
        public int retryAfterSec;
        public MarketListingDto listing;
    }

    [Serializable]
    public sealed class MarketBuyListingResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int remainingQty;
        public int retryAfterSec;
        public MarketSaleDto sale;
        public MarketListingDto listing;
        public long totalSob;
        public int feeSob;
        public bool deliveredToMailbox;
    }

    [Serializable]
    public sealed class MarketCancelListingResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public MarketListingDto listing;
        public MarketMailboxDto mail;
    }

    [Serializable]
    public sealed class MarketClaimMailboxResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public MarketMailboxDto claim;
    }

    [Serializable]
    public sealed class MarketClaimAllMailboxResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public List<MarketMailboxDto> claims = new List<MarketMailboxDto>();
    }

    [Serializable]
    internal sealed class CreateMarketListingBody
    {
        public string itemId;
        public string itemName;
        public string category;
        public int quality;
        public int quantity;
        public int unitPriceSob;
        public string sellerName;
        public string equipSlot;
        public int rarityTier;
        public int requiredLevel;
        public string metaJson;
    }

    [Serializable]
    internal sealed class BuyMarketListingBody
    {
        public int quantity;
        public bool deliverToMailboxOnly;
        public string buyerName;
    }

    [Serializable]
    internal sealed class EmptyMarketBody
    {
    }

    /// <summary>
    /// Cliente HTTP assincrono e testavel para as rotas <c>/api/market/*</c> da VPS do Planet Discover.
    /// Compartilha <see cref="IVpsHttpTransport"/> e <see cref="BackendEndpointConfig"/> com a autenticacao de conta.
    /// </summary>
    public sealed partial class GlobalMarketApiClient
    {
        public const int DefaultTimeoutSeconds = 10;

        private readonly string _fixedBaseUrl;
        private readonly IVpsHttpTransport _http;
        private readonly Func<string> _tokenProvider;

        public GlobalMarketApiClient(
            string baseUrl = null,
            IVpsHttpTransport transport = null,
            Func<string> tokenProvider = null)
        {
            _fixedBaseUrl = string.IsNullOrWhiteSpace(baseUrl) ? null : baseUrl.Trim().TrimEnd('/');
            _http = transport ?? new UnityWebRequestVpsTransport();
            _tokenProvider = tokenProvider;
        }

        public string BaseUrl => ResolveBaseUrl();

        private string ResolveBaseUrl()
        {
            if (!string.IsNullOrEmpty(_fixedBaseUrl))
                return _fixedBaseUrl;

            if (VpsAccountBackend.ActiveBackend != null &&
                !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl))
            {
                return VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl.Trim().TrimEnd('/');
            }

            string resolved = BackendEndpointConfig.ResolveApiBaseUrl();
            return (string.IsNullOrWhiteSpace(resolved) ? BackendEndpointConfig.DefaultProductionApiUrl : resolved)
                .Trim()
                .TrimEnd('/');
        }

        private string ResolveToken(string explicitToken)
        {
            if (explicitToken != null)
                return explicitToken;

            if (_tokenProvider != null)
                return _tokenProvider();

            return VpsAccountBackend.ActiveBackend != null
                ? VpsAccountBackend.ActiveBackend.ActivePlayToken
                : null;
        }

        private VpsHttpRequest Req(string method, string path, string explicitToken, object body = null) =>
            new VpsHttpRequest
            {
                Method = method,
                Url = ResolveBaseUrl() + path,
                BearerToken = ResolveToken(explicitToken),
                JsonBody = body != null ? JsonUtility.ToJson(body) : null
            };

        private static VpsResult<T> Parse<T>(VpsHttpResponse r) where T : class
        {
            var res = new VpsResult<T> { Status = r != null ? r.Status : 0 };
            if (r != null && r.Status > 0 && !string.IsNullOrEmpty(r.Body))
            {
                try { res.Body = JsonUtility.FromJson<T>(r.Body); }
                catch { res.Body = null; }
            }
            return res;
        }

        private void Send<T>(VpsHttpRequest req, bool blocking, Action<VpsResult<T>> cb) where T : class
        {
            if (blocking)
            {
                cb?.Invoke(Parse<T>(_http.SendBlocking(req, DefaultTimeoutSeconds)));
                return;
            }
            _http.SendAsync(req, DefaultTimeoutSeconds, r => cb?.Invoke(Parse<T>(r)));
        }

        public void FetchListings(
            MarketFilterQuery query,
            bool blocking,
            Action<VpsResult<MarketListingsResponseDto>> cb,
            string token = null)
        {
            var q = query ?? new MarketFilterQuery();
            string cat = GlobalMarketRules.ToServerCategory(q.Category);
            string sort = GlobalMarketRules.ToServerSort(q.Sort);
            string slot = GlobalMarketRules.ToServerSlotFilter(q.SlotFilter);
            int limit = Math.Max(1, Math.Min(GlobalMarketRules.MaxPageSize, q.Limit > 0 ? q.Limit : GlobalMarketRules.DefaultPageSize));
            int offset = Math.Max(0, q.Offset);

            string path = $"/api/market/listings?category={UnityWebRequest.EscapeURL(cat)}&sort={UnityWebRequest.EscapeURL(sort)}&limit={limit}&offset={offset}";
            if (string.Equals(cat, "equipment", StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(slot) &&
                !string.Equals(slot, "all", StringComparison.Ordinal))
            {
                path += "&slot=" + UnityWebRequest.EscapeURL(slot);
            }
            if (!string.IsNullOrWhiteSpace(q.Search))
                path += "&q=" + UnityWebRequest.EscapeURL(q.Search.Trim());
            if (q.HotDealsOnly)
                path += "&deals=hot";

            Send(Req("GET", path, token), blocking, cb);
        }

        public void FetchItemStats(
            string itemId,
            bool blocking,
            Action<VpsResult<MarketItemStatsResponseDto>> cb,
            string token = null)
        {
            string safeId = UnityWebRequest.EscapeURL((itemId ?? string.Empty).Trim());
            Send(Req("GET", $"/api/market/item-stats/{safeId}", token), blocking, cb);
        }

        public void FetchMyMarket(
            bool blocking,
            Action<VpsResult<MarketMyResponseDto>> cb,
            string token = null)
        {
            Send(Req("GET", "/api/market/my", token), blocking, cb);
        }

        public void CreateListing(
            string itemId,
            string itemName,
            string category,
            int quality,
            int quantity,
            int unitPriceSob,
            string sellerName,
            bool blocking,
            Action<VpsResult<MarketCreateListingResponseDto>> cb,
            string token = null,
            string equipSlot = "",
            int rarityTier = 0,
            int requiredLevel = 0,
            string metaJson = "{}")
        {
            Send(Req("POST", "/api/market/listings", token, new CreateMarketListingBody
            {
                itemId = itemId ?? string.Empty,
                itemName = itemName ?? string.Empty,
                category = string.IsNullOrWhiteSpace(category) ? "other" : category,
                quality = quality,
                quantity = quantity,
                unitPriceSob = unitPriceSob,
                sellerName = sellerName ?? string.Empty,
                equipSlot = equipSlot ?? string.Empty,
                rarityTier = Math.Max(0, rarityTier),
                requiredLevel = Math.Max(0, requiredLevel),
                metaJson = string.IsNullOrWhiteSpace(metaJson) ? "{}" : metaJson
            }), blocking, cb);
        }

        public void BuyListing(
            string listingId,
            int quantity,
            bool deliverToMailboxOnly,
            string buyerName,
            bool blocking,
            Action<VpsResult<MarketBuyListingResponseDto>> cb,
            string token = null)
        {
            string safeId = UnityWebRequest.EscapeURL((listingId ?? string.Empty).Trim());
            Send(Req("POST", $"/api/market/listings/{safeId}/buy", token, new BuyMarketListingBody
            {
                quantity = quantity,
                deliverToMailboxOnly = deliverToMailboxOnly,
                buyerName = buyerName ?? string.Empty
            }), blocking, cb);
        }

        public void CancelListing(
            string listingId,
            bool blocking,
            Action<VpsResult<MarketCancelListingResponseDto>> cb,
            string token = null)
        {
            string safeId = UnityWebRequest.EscapeURL((listingId ?? string.Empty).Trim());
            Send(Req("POST", $"/api/market/listings/{safeId}/cancel", token, new EmptyMarketBody()), blocking, cb);
        }

        public void ClaimMailboxItem(
            string mailId,
            bool blocking,
            Action<VpsResult<MarketClaimMailboxResponseDto>> cb,
            string token = null)
        {
            string safeId = UnityWebRequest.EscapeURL((mailId ?? string.Empty).Trim());
            Send(Req("POST", $"/api/market/mailbox/{safeId}/claim", token, new EmptyMarketBody()), blocking, cb);
        }

        public void ClaimAllMailbox(
            bool blocking,
            Action<VpsResult<MarketClaimAllMailboxResponseDto>> cb,
            string token = null)
        {
            Send(Req("POST", "/api/market/mailbox/claim-all", token, new EmptyMarketBody()), blocking, cb);
        }

        public void ClaimDailyMission(
            string missionId,
            bool blocking,
            Action<VpsResult<MarketMissionClaimResponseDto>> cb,
            string token = null)
        {
            string safeId = Uri.EscapeDataString((missionId ?? string.Empty).Trim());
            Send(Req("POST", $"/api/market/missions/{safeId}/claim", token, new EmptyMarketBody()), blocking, cb);
        }
    }
}
