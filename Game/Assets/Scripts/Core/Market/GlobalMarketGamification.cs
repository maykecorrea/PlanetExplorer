using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Market
{
    /// <summary>
    /// Cosmetic merchant reputation rank tiers earned via Global Market activity.
    /// Tiers never modify TaxRate or mint SOB/items.
    /// </summary>
    public enum MerchantRankTier
    {
        Bronze = 0,
        Silver = 1,
        Gold = 2,
        Platinum = 3,
        Sovereign = 4
    }

    /// <summary>
    /// Price competitiveness signal computed against a listing's reference price.
    /// </summary>
    public enum MarketDealSignal
    {
        None = 0,
        HotDeal = 1,
        GoodPrice = 2,
        Fair = 3,
        Above = 4
    }

    /// <summary>
    /// Persisted merchant progress state (JsonUtility-safe, no maps/dictionaries).
    /// </summary>
    [Serializable]
    public sealed class MerchantProgressState
    {
        public int TotalListingsCreated;
        public int TotalPurchases;
        public int TotalSales;
        public long TotalVolumeSob;
        public int TotalDealsSniped;
        public int BonusMissionXp;
        public string DailyDayKeyUtc = "";
        public List<string> DailyMissionIds = new List<string>();
        public List<int> DailyMissionProgress = new List<int>();
        public List<bool> DailyMissionClaimed = new List<bool>();
        public int StreakDays;
        public string LastTradeDayKeyUtc = "";
        public List<string> CountedSaleIds = new List<string>();
        public List<string> CountedListingIds = new List<string>();
        public List<string> UnlockedBadges = new List<string>();
        public long LastCountedSaleAtMs;
        public long LastCountedListingAtMs;
        public bool ServerSynced;
        public long ServerUpdatedAtMs;

        public void EnsureNormalized()
        {
            if (TotalListingsCreated < 0) TotalListingsCreated = 0;
            if (TotalPurchases < 0) TotalPurchases = 0;
            if (TotalSales < 0) TotalSales = 0;
            if (TotalVolumeSob < 0L) TotalVolumeSob = 0L;
            if (TotalDealsSniped < 0) TotalDealsSniped = 0;
            if (BonusMissionXp < 0) BonusMissionXp = 0;
            if (StreakDays < 0) StreakDays = 0;
            if (LastCountedSaleAtMs < 0L) LastCountedSaleAtMs = 0L;
            if (LastCountedListingAtMs < 0L) LastCountedListingAtMs = 0L;
            if (ServerUpdatedAtMs < 0L) ServerUpdatedAtMs = 0L;

            if (DailyDayKeyUtc == null) DailyDayKeyUtc = string.Empty;
            if (LastTradeDayKeyUtc == null) LastTradeDayKeyUtc = string.Empty;

            if (DailyMissionIds == null) DailyMissionIds = new List<string>();
            if (DailyMissionProgress == null) DailyMissionProgress = new List<int>();
            if (DailyMissionClaimed == null) DailyMissionClaimed = new List<bool>();
            if (CountedSaleIds == null) CountedSaleIds = new List<string>();
            if (CountedListingIds == null) CountedListingIds = new List<string>();
            if (UnlockedBadges == null) UnlockedBadges = new List<string>();

            while (DailyMissionProgress.Count < DailyMissionIds.Count)
                DailyMissionProgress.Add(0);
            if (DailyMissionProgress.Count > DailyMissionIds.Count)
                DailyMissionProgress.RemoveRange(DailyMissionIds.Count, DailyMissionProgress.Count - DailyMissionIds.Count);

            while (DailyMissionClaimed.Count < DailyMissionIds.Count)
                DailyMissionClaimed.Add(false);
            if (DailyMissionClaimed.Count > DailyMissionIds.Count)
                DailyMissionClaimed.RemoveRange(DailyMissionIds.Count, DailyMissionClaimed.Count - DailyMissionIds.Count);

            for (int i = 0; i < DailyMissionProgress.Count; i++)
            {
                if (DailyMissionProgress[i] < 0)
                    DailyMissionProgress[i] = 0;
            }

            TrimHistoryIds(CountedSaleIds, GlobalMarketGamification.MaxTrackedHistoryIds);
            TrimHistoryIds(CountedListingIds, GlobalMarketGamification.MaxTrackedHistoryIds);
            RemoveNullOrEmptyEntries(UnlockedBadges);
        }

        private static void TrimHistoryIds(List<string> ids, int maxCount)
        {
            RemoveNullOrEmptyEntries(ids);
            if (ids.Count > maxCount)
                ids.RemoveRange(0, ids.Count - maxCount);
        }

        private static void RemoveNullOrEmptyEntries(List<string> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrWhiteSpace(list[i]))
                    list.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Derived cosmetic reputation summary for UI display.
    /// </summary>
    [Serializable]
    public sealed class MerchantProfile
    {
        public int Xp;
        public MerchantRankTier Tier;
        public int CurrentTierMinXp;
        public int NextTierXp;
        public float Progress01;
        public bool IsMaxTier;
        public string TitleKey = "";
        public string NextTitleKey = "";
        public int TotalTrades;
        public int StreakDays;
        public long TotalVolumeSob;
        public int TotalDealsSniped;
    }

    /// <summary>
    /// Result of comparing a listing unit price against its resolved reference price.
    /// </summary>
    [Serializable]
    public sealed class MarketDealEvaluation
    {
        public MarketDealSignal Signal;
        public int ReferencePriceSob;
        public int DiscountPercent;
    }

    /// <summary>
    /// Selected spotlight listing for the Global Market featured banner.
    /// </summary>
    [Serializable]
    public sealed class FeaturedListingResult
    {
        public MarketListing Listing;
        public MarketDealEvaluation Deal = new MarketDealEvaluation();
        public int Score;
    }

    /// <summary>
    /// Template definition for a deterministic daily Global Market mission.
    /// </summary>
    [Serializable]
    public sealed class MarketDailyMissionDefinition
    {
        public string Id = "";
        public string TitleKey = "";
        public string DescKey = "";
        public string Kind = "";
        public int Target;
        public int RewardXp;
        public string BadgeId = "";
    }

    /// <summary>
    /// Player-facing daily mission state snapshot ready for UI binding.
    /// </summary>
    [Serializable]
    public sealed class MarketDailyMissionSnapshot
    {
        public string Id = "";
        public string TitleKey = "";
        public string DescKey = "";
        public int Progress;
        public int Target;
        public int RewardXp;
        public bool Completed;
        public bool Claimed;
        public float Progress01;
    }

    /// <summary>
    /// Pure deterministic gamification rules for the Global Market.
    /// Cosmetic reputation, deal signals, featured spotlight, and daily missions only;
    /// never alters GlobalMarketRules.TaxRate or mints SOB/items.
    /// </summary>
    public static class GlobalMarketGamification
    {
        public const int XpPerListing = 15;
        public const int XpPerPurchase = 40;
        public const int XpPerSale = 55;
        public const int XpPerDealSnipedBonus = 25;
        public const int MaxVolumeXpPerTrade = 60;
        public const int SobPerVolumeXp = 50;
        public const int MaxTrackedHistoryIds = 120;
        public const int DailyMissionCount = 3;

        public const int BronzeMinXp = 0;
        public const int SilverMinXp = 150;
        public const int GoldMinXp = 450;
        public const int PlatinumMinXp = 1050;
        public const int SovereignMinXp = 2200;

        private const long MinUnixMs = -62135596800000L;
        private const long MaxUnixMs = 253402300799999L;
        private const long MsPerHour = 3600000L;

        private static readonly MarketDailyMissionDefinition[] MissionPool =
        {
            CreateMission("list_2", "list", 2, 45, "badge_market_list_2"),
            CreateMission("buy_1", "buy", 1, 40, "badge_market_buy_1"),
            CreateMission("buy_deal", "deal", 1, 60, "badge_market_buy_deal"),
            CreateMission("sell_1", "sell", 1, 65, "badge_market_sell_1"),
            CreateMission("equip_trade", "equip", 1, 55, "badge_market_equip_trade"),
            CreateMission("volume_500", "volume", 500, 70, "badge_market_volume_500"),
            CreateMission("list_3", "list", 3, 65, "badge_market_list_3"),
            CreateMission("trade_2", "trade", 2, 55, "badge_market_trade_2")
        };

        private static MarketDailyMissionDefinition CreateMission(
            string id,
            string kind,
            int target,
            int rewardXp,
            string badgeId)
        {
            return new MarketDailyMissionDefinition
            {
                Id = id,
                TitleKey = "market.mission." + id + ".title",
                DescKey = "market.mission." + id + ".desc",
                Kind = kind,
                Target = target,
                RewardXp = rewardXp,
                BadgeId = badgeId
            };
        }

        public static List<MarketDailyMissionDefinition> GetDailyMissionPool()
        {
            var result = new List<MarketDailyMissionDefinition>(MissionPool.Length);
            for (int i = 0; i < MissionPool.Length; i++)
            {
                MarketDailyMissionDefinition src = MissionPool[i];
                result.Add(new MarketDailyMissionDefinition
                {
                    Id = src.Id,
                    TitleKey = src.TitleKey,
                    DescKey = src.DescKey,
                    Kind = src.Kind,
                    Target = src.Target,
                    RewardXp = src.RewardXp,
                    BadgeId = src.BadgeId
                });
            }
            return result;
        }

        public static string GetUtcDayKey(long nowMs)
        {
            long clamped = nowMs;
            if (clamped < MinUnixMs) clamped = MinUnixMs;
            else if (clamped > MaxUnixMs) clamped = MaxUnixMs;
            return DateTimeOffset.FromUnixTimeMilliseconds(clamped)
                .UtcDateTime
                .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static MerchantProfile ComputeProfile(MerchantProgressState state)
        {
            if (state == null)
            {
                return BuildProfile(0, 0, 0, 0L, 0);
            }

            state.EnsureNormalized();
            long totalTradesLong = (long)state.TotalPurchases + state.TotalSales;
            int totalTrades = totalTradesLong > int.MaxValue ? int.MaxValue : (int)totalTradesLong;

            long rawVolumeXp = state.TotalVolumeSob > 0L ? state.TotalVolumeSob / SobPerVolumeXp : 0L;
            long maxVolumeXp = totalTradesLong > 0L ? totalTradesLong * MaxVolumeXpPerTrade : 0L;
            long volumeXp = Math.Min(rawVolumeXp, maxVolumeXp);

            long totalXpLong = (long)state.TotalListingsCreated * XpPerListing
                + (long)state.TotalPurchases * XpPerPurchase
                + (long)state.TotalSales * XpPerSale
                + (long)state.TotalDealsSniped * XpPerDealSnipedBonus
                + volumeXp
                + state.BonusMissionXp;

            int xp = totalXpLong <= 0L ? 0 : (totalXpLong > int.MaxValue ? int.MaxValue : (int)totalXpLong);
            return BuildProfile(xp, totalTrades, state.StreakDays, state.TotalVolumeSob, state.TotalDealsSniped);
        }

        private static MerchantProfile BuildProfile(
            int xp,
            int totalTrades,
            int streakDays,
            long totalVolumeSob,
            int totalDealsSniped)
        {
            MerchantRankTier tier;
            int minXp;
            int nextXp;
            bool isMaxTier = false;
            string nextTitleKey = string.Empty;

            if (xp >= SovereignMinXp)
            {
                tier = MerchantRankTier.Sovereign;
                minXp = SovereignMinXp;
                nextXp = SovereignMinXp;
                isMaxTier = true;
            }
            else if (xp >= PlatinumMinXp)
            {
                tier = MerchantRankTier.Platinum;
                minXp = PlatinumMinXp;
                nextXp = SovereignMinXp;
                nextTitleKey = GetRankTitleKey(MerchantRankTier.Sovereign);
            }
            else if (xp >= GoldMinXp)
            {
                tier = MerchantRankTier.Gold;
                minXp = GoldMinXp;
                nextXp = PlatinumMinXp;
                nextTitleKey = GetRankTitleKey(MerchantRankTier.Platinum);
            }
            else if (xp >= SilverMinXp)
            {
                tier = MerchantRankTier.Silver;
                minXp = SilverMinXp;
                nextXp = GoldMinXp;
                nextTitleKey = GetRankTitleKey(MerchantRankTier.Gold);
            }
            else
            {
                tier = MerchantRankTier.Bronze;
                minXp = BronzeMinXp;
                nextXp = SilverMinXp;
                nextTitleKey = GetRankTitleKey(MerchantRankTier.Silver);
            }

            float progress01;
            if (isMaxTier || nextXp <= minXp)
            {
                progress01 = 1f;
            }
            else
            {
                progress01 = Clamp01((float)(xp - minXp) / (float)(nextXp - minXp));
            }

            return new MerchantProfile
            {
                Xp = xp,
                Tier = tier,
                CurrentTierMinXp = minXp,
                NextTierXp = nextXp,
                Progress01 = progress01,
                IsMaxTier = isMaxTier,
                TitleKey = GetRankTitleKey(tier),
                NextTitleKey = nextTitleKey,
                TotalTrades = totalTrades,
                StreakDays = streakDays,
                TotalVolumeSob = totalVolumeSob,
                TotalDealsSniped = totalDealsSniped
            };
        }

        public static string GetRankTitleKey(MerchantRankTier tier)
        {
            switch (tier)
            {
                case MerchantRankTier.Silver: return "market.rank.silver";
                case MerchantRankTier.Gold: return "market.rank.gold";
                case MerchantRankTier.Platinum: return "market.rank.platinum";
                case MerchantRankTier.Sovereign: return "market.rank.sovereign";
                default: return "market.rank.bronze";
            }
        }

        public static string GetRankAssetPath(MerchantRankTier tier)
        {
            switch (tier)
            {
                case MerchantRankTier.Silver: return "Textures/UI/Market/emblem_market_rank_tier_2_silver";
                case MerchantRankTier.Gold: return "Textures/UI/Market/emblem_market_rank_tier_3_gold";
                case MerchantRankTier.Platinum: return "Textures/UI/Market/emblem_market_rank_tier_4_platinum";
                case MerchantRankTier.Sovereign: return "Textures/UI/Market/emblem_market_rank_tier_5_sovereign";
                default: return "Textures/UI/Market/emblem_market_rank_tier_1_bronze";
            }
        }

        public static bool IsGoodDeal(MarketDealSignal signal)
        {
            return signal == MarketDealSignal.HotDeal || signal == MarketDealSignal.GoodPrice;
        }

        public static MarketDealEvaluation EvaluateDeal(int unitPriceSob, int referenceUnitPriceSob)
        {
            if (referenceUnitPriceSob <= 0)
            {
                return new MarketDealEvaluation
                {
                    Signal = MarketDealSignal.None,
                    ReferencePriceSob = 0,
                    DiscountPercent = 0
                };
            }

            if (unitPriceSob <= 0)
            {
                return new MarketDealEvaluation
                {
                    Signal = MarketDealSignal.None,
                    ReferencePriceSob = referenceUnitPriceSob,
                    DiscountPercent = 0
                };
            }

            long u = unitPriceSob;
            long r = referenceUnitPriceSob;
            MarketDealSignal signal;
            if (u * 100L <= r * 80L)
                signal = MarketDealSignal.HotDeal;
            else if (u * 100L <= r * 95L)
                signal = MarketDealSignal.GoodPrice;
            else if (u * 100L <= r * 112L)
                signal = MarketDealSignal.Fair;
            else
                signal = MarketDealSignal.Above;

            double rawDiscount = ((double)(r - u) * 100.0d) / (double)r;
            double rounded = Math.Round(rawDiscount, MidpointRounding.AwayFromZero);
            int discountPercent;
            if (rounded > int.MaxValue) discountPercent = int.MaxValue;
            else if (rounded < int.MinValue) discountPercent = int.MinValue;
            else discountPercent = (int)rounded;

            return new MarketDealEvaluation
            {
                Signal = signal,
                ReferencePriceSob = referenceUnitPriceSob,
                DiscountPercent = discountPercent
            };
        }

        /// <summary>
        /// Precedence: stats.AvgPrice -> average of other active listings with same ItemId -> catalog fallback.
        /// </summary>
        public static int ResolveReferencePrice(
            MarketListing listing,
            MarketItemPriceStats stats,
            IReadOnlyList<MarketListing> peerListings,
            Func<MarketListing, int> catalogFallbackResolver = null)
        {
            if (listing == null)
                return 0;

            if (stats != null && stats.AvgPrice > 0)
                return Math.Min(GlobalMarketRules.MaxUnitPriceSob, stats.AvgPrice);

            if (peerListings != null && !string.IsNullOrWhiteSpace(listing.ItemId))
            {
                long sum = 0L;
                int count = 0;
                for (int i = 0; i < peerListings.Count; i++)
                {
                    MarketListing peer = peerListings[i];
                    if (peer == null || !peer.IsActive || peer.UnitPriceSob <= 0)
                        continue;

                    if (!string.IsNullOrEmpty(listing.Id)
                        && string.Equals(peer.Id, listing.Id, StringComparison.Ordinal))
                        continue;

                    if (!string.Equals(peer.ItemId, listing.ItemId, StringComparison.OrdinalIgnoreCase))
                        continue;

                    sum += peer.UnitPriceSob;
                    count++;
                }

                if (count > 0)
                {
                    long avg = Math.Max(1L, (long)Math.Round((double)sum / count, MidpointRounding.AwayFromZero));
                    return avg > GlobalMarketRules.MaxUnitPriceSob ? GlobalMarketRules.MaxUnitPriceSob : (int)avg;
                }
            }

            if (catalogFallbackResolver != null)
            {
                int resolved = catalogFallbackResolver(listing);
                return resolved > 0 ? Math.Min(GlobalMarketRules.MaxUnitPriceSob, resolved) : 0;
            }

            if (!string.IsNullOrWhiteSpace(listing.ItemId))
            {
                ItemDefinition def = ItemCatalog.Get(listing.ItemId);
                if (def != null && def.BasePrice > 0)
                    return GlobalMarketRules.ComputeSuggestedUnitPrice(def, listing.QualityEnum, null);
            }

            return 0;
        }

        public static MarketDealEvaluation EvaluateDeal(
            MarketListing listing,
            MarketItemPriceStats stats,
            IReadOnlyList<MarketListing> peerListings,
            Func<MarketListing, int> catalogFallbackResolver = null)
        {
            if (listing == null)
                return new MarketDealEvaluation();

            int refPrice = ResolveReferencePrice(listing, stats, peerListings, catalogFallbackResolver);
            return EvaluateDeal(listing.UnitPriceSob, refPrice);
        }

        public static FeaturedListingResult SelectFeaturedListing(
            IReadOnlyList<MarketListing> activeListings,
            string currentAccountId,
            Func<MarketListing, MarketDealEvaluation> dealResolver)
        {
            if (activeListings == null || activeListings.Count == 0)
                return null;

            long newestCreatedAtMs = 0L;
            bool hasNonOwn = false;
            for (int i = 0; i < activeListings.Count; i++)
            {
                MarketListing candidate = activeListings[i];
                if (candidate == null || !candidate.IsActive || candidate.UnitPriceSob <= 0)
                    continue;

                if (candidate.CreatedAtMs > newestCreatedAtMs)
                    newestCreatedAtMs = candidate.CreatedAtMs;

                if (!IsOwnListing(candidate, currentAccountId))
                    hasNonOwn = true;
            }

            FeaturedListingResult best = null;
            for (int i = 0; i < activeListings.Count; i++)
            {
                MarketListing candidate = activeListings[i];
                if (candidate == null || !candidate.IsActive || candidate.UnitPriceSob <= 0)
                    continue;

                if (hasNonOwn && IsOwnListing(candidate, currentAccountId))
                    continue;

                MarketDealEvaluation deal = dealResolver != null
                    ? (dealResolver(candidate) ?? new MarketDealEvaluation())
                    : EvaluateDeal(candidate, null, activeListings);

                int score = ComputeFeaturedScore(candidate, deal, newestCreatedAtMs);
                if (best == null || CompareFeaturedCandidates(candidate, deal, score, best) > 0)
                {
                    best = new FeaturedListingResult
                    {
                        Listing = candidate,
                        Deal = deal,
                        Score = score
                    };
                }
            }

            return best;
        }

        private static bool IsOwnListing(MarketListing listing, string currentAccountId)
        {
            return !string.IsNullOrWhiteSpace(currentAccountId)
                && !string.IsNullOrWhiteSpace(listing.SellerAccountId)
                && string.Equals(listing.SellerAccountId, currentAccountId, StringComparison.OrdinalIgnoreCase);
        }

        private static int ComputeFeaturedScore(
            MarketListing listing,
            MarketDealEvaluation deal,
            long newestCreatedAtMs)
        {
            int score = 0;

            switch (deal.Signal)
            {
                case MarketDealSignal.HotDeal:
                    score += 60 + Math.Max(0, Math.Min(60, deal.DiscountPercent * 2));
                    break;
                case MarketDealSignal.GoodPrice:
                    score += 35 + Math.Max(0, Math.Min(30, deal.DiscountPercent * 2));
                    break;
                case MarketDealSignal.Fair:
                    score += 10;
                    break;
                case MarketDealSignal.Above:
                    score -= 20;
                    break;
            }

            score += Math.Max(0, listing.RarityTier) * 20;
            score += Math.Max(0, (int)listing.QualityEnum) * 10;

            bool isEquipment = listing.CategoryEnum == MarketCategory.Equipment
                || !string.IsNullOrWhiteSpace(listing.EquipSlot);
            if (isEquipment)
                score += 15;

            if (newestCreatedAtMs > 0L && listing.CreatedAtMs > 0L && listing.CreatedAtMs <= newestCreatedAtMs)
            {
                long ageHours = (newestCreatedAtMs - listing.CreatedAtMs) / MsPerHour;
                int recencyBonus = 10 - (int)Math.Min(10L, ageHours / 16L);
                score += Math.Max(0, recencyBonus);
            }

            return score;
        }

        private static int CompareFeaturedCandidates(
            MarketListing candidate,
            MarketDealEvaluation candidateDeal,
            int candidateScore,
            FeaturedListingResult currentBest)
        {
            int cmp = candidateScore.CompareTo(currentBest.Score);
            if (cmp != 0) return cmp;

            cmp = candidate.CreatedAtMs.CompareTo(currentBest.Listing.CreatedAtMs);
            if (cmp != 0) return cmp;

            cmp = candidateDeal.DiscountPercent.CompareTo(currentBest.Deal.DiscountPercent);
            if (cmp != 0) return cmp;

            return string.Compare(
                currentBest.Listing.Id ?? string.Empty,
                candidate.Id ?? string.Empty,
                StringComparison.Ordinal);
        }

        public static void EnsureDailyMissions(MerchantProgressState state, long nowMs)
        {
            if (state == null)
                return;

            state.EnsureNormalized();
            string dayKey = GetUtcDayKey(nowMs);
            if (HasValidDailySet(state, dayKey))
                return;

            state.DailyDayKeyUtc = dayKey;
            state.DailyMissionIds.Clear();
            state.DailyMissionProgress.Clear();
            state.DailyMissionClaimed.Clear();

            var poolIndices = new List<int>(MissionPool.Length);
            for (int i = 0; i < MissionPool.Length; i++)
                poolIndices.Add(i);

            uint seed = ComputeFnv1a32("pd_market_daily_v1:" + dayKey);
            int targetCount = Math.Min(DailyMissionCount, poolIndices.Count);
            for (int pick = 0; pick < targetCount; pick++)
            {
                seed = ComputeFnv1a32(
                    seed.ToString(CultureInfo.InvariantCulture)
                    + ":"
                    + pick.ToString(CultureInfo.InvariantCulture));
                int pickIdx = (int)(seed % (uint)poolIndices.Count);
                int poolIdx = poolIndices[pickIdx];
                poolIndices.RemoveAt(pickIdx);

                state.DailyMissionIds.Add(MissionPool[poolIdx].Id);
                state.DailyMissionProgress.Add(0);
                state.DailyMissionClaimed.Add(false);
            }
        }

        private static bool HasValidDailySet(MerchantProgressState state, string dayKey)
        {
            if (!string.Equals(state.DailyDayKeyUtc, dayKey, StringComparison.Ordinal))
                return false;

            if (state.DailyMissionIds.Count != DailyMissionCount)
                return false;

            for (int i = 0; i < state.DailyMissionIds.Count; i++)
            {
                string id = state.DailyMissionIds[i];
                if (FindMissionDefinition(id) == null)
                    return false;

                for (int j = i + 1; j < state.DailyMissionIds.Count; j++)
                {
                    if (string.Equals(id, state.DailyMissionIds[j], StringComparison.Ordinal))
                        return false;
                }
            }

            return true;
        }

        public static List<MarketDailyMissionSnapshot> GetDailyMissions(MerchantProgressState state, long nowMs)
        {
            MerchantProgressState working = state ?? new MerchantProgressState();
            EnsureDailyMissions(working, nowMs);

            var snapshots = new List<MarketDailyMissionSnapshot>(working.DailyMissionIds.Count);
            for (int i = 0; i < working.DailyMissionIds.Count; i++)
            {
                MarketDailyMissionDefinition def = FindMissionDefinition(working.DailyMissionIds[i]);
                if (def == null)
                    continue;

                int rawProgress = i < working.DailyMissionProgress.Count ? working.DailyMissionProgress[i] : 0;
                int clampedProgress = Math.Max(0, Math.Min(def.Target, rawProgress));
                bool claimed = i < working.DailyMissionClaimed.Count && working.DailyMissionClaimed[i];
                bool completed = clampedProgress >= def.Target;
                float progress01 = def.Target > 0 ? Clamp01((float)clampedProgress / (float)def.Target) : 0f;

                snapshots.Add(new MarketDailyMissionSnapshot
                {
                    Id = def.Id,
                    TitleKey = def.TitleKey,
                    DescKey = def.DescKey,
                    Progress = clampedProgress,
                    Target = def.Target,
                    RewardXp = def.RewardXp,
                    Completed = completed,
                    Claimed = claimed,
                    Progress01 = progress01
                });
            }

            return snapshots;
        }

        /// <summary>
        /// Claims cosmetic XP and badge credit for a completed daily mission.
        /// Never grants SOB or items.
        /// </summary>
        public static bool TryClaimDailyMission(MerchantProgressState state, string missionId, long nowMs)
        {
            if (state == null || string.IsNullOrWhiteSpace(missionId))
                return false;

            EnsureDailyMissions(state, nowMs);
            string normalizedId = missionId.Trim();

            for (int i = 0; i < state.DailyMissionIds.Count; i++)
            {
                if (!string.Equals(state.DailyMissionIds[i], normalizedId, StringComparison.Ordinal))
                    continue;

                MarketDailyMissionDefinition def = FindMissionDefinition(normalizedId);
                if (def == null)
                    return false;

                if (state.DailyMissionClaimed[i])
                    return false;

                if (state.DailyMissionProgress[i] < def.Target)
                    return false;

                state.DailyMissionClaimed[i] = true;
                state.BonusMissionXp = AddIntClamped(state.BonusMissionXp, Math.Max(0, def.RewardXp));

                if (!string.IsNullOrWhiteSpace(def.BadgeId) && !ContainsId(state.UnlockedBadges, def.BadgeId))
                    state.UnlockedBadges.Add(def.BadgeId);

                return true;
            }

            return false;
        }

        public static void TouchTradeStreak(MerchantProgressState state, long nowMs)
        {
            if (state == null)
                return;

            state.EnsureNormalized();
            string todayKey = GetUtcDayKey(nowMs);
            if (string.IsNullOrEmpty(state.LastTradeDayKeyUtc))
            {
                state.StreakDays = 1;
                state.LastTradeDayKeyUtc = todayKey;
                return;
            }

            if (string.Equals(state.LastTradeDayKeyUtc, todayKey, StringComparison.Ordinal))
            {
                if (state.StreakDays < 1)
                    state.StreakDays = 1;
                return;
            }

            DateTime lastDate;
            DateTime todayDate;
            bool parsedLast = TryParseDayKey(state.LastTradeDayKeyUtc, out lastDate);
            bool parsedToday = TryParseDayKey(todayKey, out todayDate);
            if (!parsedLast || !parsedToday)
            {
                state.StreakDays = 1;
                state.LastTradeDayKeyUtc = todayKey;
                return;
            }

            int diffDays = (int)(todayDate.Date - lastDate.Date).TotalDays;
            if (diffDays == 1)
            {
                state.StreakDays = AddIntClamped(Math.Max(1, state.StreakDays), 1);
                state.LastTradeDayKeyUtc = todayKey;
            }
            else if (diffDays > 1)
            {
                state.StreakDays = 1;
                state.LastTradeDayKeyUtc = todayKey;
            }
        }

        public static void RecordListingCreated(
            MerchantProgressState state,
            string listingId,
            MarketCategory category,
            long nowMs)
        {
            RecordListingCreatedInternal(state, listingId, category, nowMs, advanceDaily: true);
        }

        private static void RecordListingCreatedInternal(
            MerchantProgressState state,
            string listingId,
            MarketCategory category,
            long nowMs,
            bool advanceDaily)
        {
            if (state == null)
                return;

            EnsureDailyMissions(state, nowMs);
            if (!TryTrackId(state.CountedListingIds, listingId))
                return;

            state.TotalListingsCreated = AddIntClamped(state.TotalListingsCreated, 1);
            if (advanceDaily)
            {
                AdvanceDailyProgress(state, "list", 1);
                if (category == MarketCategory.Equipment)
                    AdvanceDailyProgress(state, "equip", 1);
            }
        }

        public static void RecordPurchase(
            MerchantProgressState state,
            string saleId,
            MarketCategory category,
            long totalSob,
            MarketDealSignal signal,
            long nowMs)
        {
            RecordPurchaseInternal(state, saleId, category, totalSob, signal, nowMs, nowMs, advanceDaily: true);
        }

        private static void RecordPurchaseInternal(
            MerchantProgressState state,
            string saleId,
            MarketCategory category,
            long totalSob,
            MarketDealSignal signal,
            long streakTimeMs,
            long dailyNowMs,
            bool advanceDaily)
        {
            if (state == null)
                return;

            EnsureDailyMissions(state, dailyNowMs);
            if (!TryTrackId(state.CountedSaleIds, saleId))
                return;

            long safeVolume = totalSob > 0L ? totalSob : 0L;
            state.TotalPurchases = AddIntClamped(state.TotalPurchases, 1);
            state.TotalVolumeSob = AddLongClamped(state.TotalVolumeSob, safeVolume);
            if (IsGoodDeal(signal))
                state.TotalDealsSniped = AddIntClamped(state.TotalDealsSniped, 1);

            TouchTradeStreak(state, streakTimeMs);

            if (advanceDaily)
            {
                AdvanceDailyProgress(state, "buy", 1);
                AdvanceDailyProgress(state, "trade", 1);
                if (IsGoodDeal(signal))
                    AdvanceDailyProgress(state, "deal", 1);
                if (category == MarketCategory.Equipment)
                    AdvanceDailyProgress(state, "equip", 1);
                if (safeVolume > 0L)
                    AdvanceDailyProgress(state, "volume", safeVolume > int.MaxValue ? int.MaxValue : (int)safeVolume);
            }
        }

        public static void RecordSale(
            MerchantProgressState state,
            string saleId,
            MarketCategory category,
            long totalSob,
            long nowMs)
        {
            RecordSaleInternal(state, saleId, category, totalSob, nowMs, nowMs, advanceDaily: true);
        }

        private static void RecordSaleInternal(
            MerchantProgressState state,
            string saleId,
            MarketCategory category,
            long totalSob,
            long streakTimeMs,
            long dailyNowMs,
            bool advanceDaily)
        {
            if (state == null)
                return;

            EnsureDailyMissions(state, dailyNowMs);
            if (!TryTrackId(state.CountedSaleIds, saleId))
                return;

            long safeVolume = totalSob > 0L ? totalSob : 0L;
            state.TotalSales = AddIntClamped(state.TotalSales, 1);
            state.TotalVolumeSob = AddLongClamped(state.TotalVolumeSob, safeVolume);

            TouchTradeStreak(state, streakTimeMs);

            if (advanceDaily)
            {
                AdvanceDailyProgress(state, "sell", 1);
                AdvanceDailyProgress(state, "trade", 1);
                if (category == MarketCategory.Equipment)
                    AdvanceDailyProgress(state, "equip", 1);
                if (safeVolume > 0L)
                    AdvanceDailyProgress(state, "volume", safeVolume > int.MaxValue ? int.MaxValue : (int)safeVolume);
            }
        }

        public static void SyncFromHistory(
            MerchantProgressState state,
            IReadOnlyList<MarketListing> myListings,
            IReadOnlyList<MarketSaleRecord> recentSales,
            string currentAccountId,
            long nowMs)
        {
            if (state == null)
                return;

            EnsureDailyMissions(state, nowMs);
            string todayKey = GetUtcDayKey(nowMs);

            if (myListings != null && myListings.Count > 0)
            {
                var orderedListings = new List<MarketListing>(myListings.Count);
                for (int i = 0; i < myListings.Count; i++)
                {
                    if (myListings[i] != null)
                        orderedListings.Add(myListings[i]);
                }

                orderedListings.Sort((a, b) =>
                {
                    int cmp = a.CreatedAtMs.CompareTo(b.CreatedAtMs);
                    if (cmp != 0) return cmp;
                    return string.Compare(a.Id ?? string.Empty, b.Id ?? string.Empty, StringComparison.Ordinal);
                });

                for (int i = 0; i < orderedListings.Count; i++)
                {
                    MarketListing listing = orderedListings[i];
                    if (string.IsNullOrWhiteSpace(listing.Id))
                        continue;

                    if (!string.IsNullOrWhiteSpace(currentAccountId)
                        && !string.IsNullOrWhiteSpace(listing.SellerAccountId)
                        && !string.Equals(listing.SellerAccountId, currentAccountId, StringComparison.OrdinalIgnoreCase))
                        continue;

                    // Events strictly older than the watermark were already counted even if evicted past MaxTrackedHistoryIds.
                    if (listing.CreatedAtMs > 0L && listing.CreatedAtMs < state.LastCountedListingAtMs)
                        continue;

                    bool isToday = listing.CreatedAtMs > 0L
                        && string.Equals(GetUtcDayKey(listing.CreatedAtMs), todayKey, StringComparison.Ordinal);
                    RecordListingCreatedInternal(state, listing.Id, listing.CategoryEnum, nowMs, advanceDaily: isToday);

                    if (listing.CreatedAtMs > state.LastCountedListingAtMs)
                        state.LastCountedListingAtMs = listing.CreatedAtMs;
                }
            }

            if (recentSales != null && recentSales.Count > 0 && !string.IsNullOrWhiteSpace(currentAccountId))
            {
                var orderedSales = new List<MarketSaleRecord>(recentSales.Count);
                for (int i = 0; i < recentSales.Count; i++)
                {
                    if (recentSales[i] != null)
                        orderedSales.Add(recentSales[i]);
                }

                orderedSales.Sort((a, b) =>
                {
                    int cmp = a.SoldAtMs.CompareTo(b.SoldAtMs);
                    if (cmp != 0) return cmp;
                    return string.Compare(a.Id ?? string.Empty, b.Id ?? string.Empty, StringComparison.Ordinal);
                });

                for (int i = 0; i < orderedSales.Count; i++)
                {
                    MarketSaleRecord sale = orderedSales[i];
                    if (string.IsNullOrWhiteSpace(sale.Id))
                        continue;

                    bool isBuyer = !string.IsNullOrWhiteSpace(sale.BuyerAccountId)
                        && string.Equals(sale.BuyerAccountId, currentAccountId, StringComparison.OrdinalIgnoreCase);
                    bool isSeller = !string.IsNullOrWhiteSpace(sale.SellerAccountId)
                        && string.Equals(sale.SellerAccountId, currentAccountId, StringComparison.OrdinalIgnoreCase);

                    if (!isBuyer && !isSeller)
                        continue;

                    // Events strictly older than the watermark were already counted even if evicted past MaxTrackedHistoryIds.
                    if (sale.SoldAtMs > 0L && sale.SoldAtMs < state.LastCountedSaleAtMs)
                        continue;

                    long saleTotal = sale.TotalSob > 0L
                        ? sale.TotalSob
                        : GlobalMarketRules.ComputeTotalSob(sale.UnitPriceSob, sale.Quantity);
                    long streakMs = sale.SoldAtMs > 0L ? sale.SoldAtMs : nowMs;
                    bool isToday = sale.SoldAtMs > 0L
                        && string.Equals(GetUtcDayKey(sale.SoldAtMs), todayKey, StringComparison.Ordinal);

                    if (isBuyer)
                    {
                        RecordPurchaseInternal(
                            state,
                            sale.Id,
                            sale.CategoryEnum,
                            saleTotal,
                            MarketDealSignal.None,
                            streakMs,
                            nowMs,
                            advanceDaily: isToday);
                    }
                    else
                    {
                        RecordSaleInternal(
                            state,
                            sale.Id,
                            sale.CategoryEnum,
                            saleTotal,
                            streakMs,
                            nowMs,
                            advanceDaily: isToday);
                    }

                    if (sale.SoldAtMs > state.LastCountedSaleAtMs)
                        state.LastCountedSaleAtMs = sale.SoldAtMs;
                }
            }
        }

        /// <summary>
        /// Applies an authoritative server merchant progress snapshot onto target without list aliasing.
        /// Keeps local watermarks monotonic and trims tracked IDs to MaxTrackedHistoryIds.
        /// </summary>
        public static void ApplyServerSnapshot(MerchantProgressState target, MerchantProgressState snapshot, long nowMs)
        {
            if (target == null || snapshot == null)
                return;

            snapshot.EnsureNormalized();
            target.EnsureNormalized();

            target.TotalListingsCreated = snapshot.TotalListingsCreated;
            target.TotalPurchases = snapshot.TotalPurchases;
            target.TotalSales = snapshot.TotalSales;
            target.TotalVolumeSob = snapshot.TotalVolumeSob;
            target.TotalDealsSniped = snapshot.TotalDealsSniped;
            target.BonusMissionXp = snapshot.BonusMissionXp;
            target.StreakDays = snapshot.StreakDays;
            target.LastTradeDayKeyUtc = snapshot.LastTradeDayKeyUtc ?? string.Empty;
            target.DailyDayKeyUtc = snapshot.DailyDayKeyUtc ?? string.Empty;

            target.DailyMissionIds = new List<string>(snapshot.DailyMissionIds);
            target.DailyMissionProgress = new List<int>(snapshot.DailyMissionProgress);
            target.DailyMissionClaimed = new List<bool>(snapshot.DailyMissionClaimed);
            target.UnlockedBadges = new List<string>(snapshot.UnlockedBadges);

            target.LastCountedSaleAtMs = Math.Max(target.LastCountedSaleAtMs, snapshot.LastCountedSaleAtMs);
            target.LastCountedListingAtMs = Math.Max(target.LastCountedListingAtMs, snapshot.LastCountedListingAtMs);

            if (snapshot.CountedSaleIds != null && snapshot.CountedSaleIds.Count > 0)
                target.CountedSaleIds = new List<string>(snapshot.CountedSaleIds);
            if (snapshot.CountedListingIds != null && snapshot.CountedListingIds.Count > 0)
                target.CountedListingIds = new List<string>(snapshot.CountedListingIds);

            target.ServerSynced = true;
            target.ServerUpdatedAtMs = snapshot.ServerUpdatedAtMs;

            if (nowMs > 0L || string.IsNullOrEmpty(target.DailyDayKeyUtc) || target.DailyMissionIds.Count != DailyMissionCount)
                EnsureDailyMissions(target, nowMs);

            target.EnsureNormalized();
        }

        private static void AdvanceDailyProgress(MerchantProgressState state, string kind, int delta)
        {
            if (delta <= 0)
                return;

            for (int i = 0; i < state.DailyMissionIds.Count; i++)
            {
                MarketDailyMissionDefinition def = FindMissionDefinition(state.DailyMissionIds[i]);
                if (def == null)
                    continue;

                if (!string.Equals(def.Kind, kind, StringComparison.Ordinal))
                    continue;

                int updated = AddIntClamped(state.DailyMissionProgress[i], delta);
                state.DailyMissionProgress[i] = Math.Min(def.Target, updated);
            }
        }

        private static MarketDailyMissionDefinition FindMissionDefinition(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            for (int i = 0; i < MissionPool.Length; i++)
            {
                if (string.Equals(MissionPool[i].Id, id, StringComparison.Ordinal))
                    return MissionPool[i];
            }

            return null;
        }

        private static bool TryTrackId(List<string> trackedIds, string rawId)
        {
            if (string.IsNullOrWhiteSpace(rawId))
                return false;

            string id = rawId.Trim();
            if (ContainsId(trackedIds, id))
                return false;

            trackedIds.Add(id);
            if (trackedIds.Count > MaxTrackedHistoryIds)
                trackedIds.RemoveRange(0, trackedIds.Count - MaxTrackedHistoryIds);

            return true;
        }

        private static bool ContainsId(List<string> ids, string target)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                if (string.Equals(ids[i], target, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static bool TryParseDayKey(string dayKey, out DateTime parsed)
        {
            return DateTime.TryParseExact(
                dayKey,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out parsed);
        }

        private static uint ComputeFnv1a32(string text)
        {
            const uint offsetBasis = 2166136261u;
            const uint prime = 16777619u;
            uint hash = offsetBasis;
            if (!string.IsNullOrEmpty(text))
            {
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= prime;
                }
            }
            return hash;
        }

        private static int AddIntClamped(int a, int b)
        {
            long sum = (long)a + b;
            if (sum <= 0L) return 0;
            return sum > int.MaxValue ? int.MaxValue : (int)sum;
        }

        private static long AddLongClamped(long a, long b)
        {
            if (a <= 0L) return b > 0L ? b : 0L;
            if (b <= 0L) return a;
            if (a > long.MaxValue - b) return long.MaxValue;
            return a + b;
        }

        private static float Clamp01(float value)
        {
            if (value <= 0f) return 0f;
            if (value >= 1f) return 1f;
            return value;
        }
    }
}
