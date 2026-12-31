using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Market;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Servico cliente unificado do Mercado Global online entre jogadores.
    /// - Em sessao online ativa (<see cref="VpsAccountBackend.ActiveBackend"/>), sincroniza com <c>/api/market/*</c>.
    /// - Em modo local/offline ou falha transitoria (status 0, 5xx ou 404 generico de rota ausente),
    ///   opera em fallback local persistido por conta (FNV-1a em <c>PlayerPrefs</c>), semeado com os
    ///   26 anuncios do Consorcio Aurea.
    /// - Garante seguranca atomica de inventario e Soberanos (SOB), com rollback imediato se o servidor
    ///   rejeitar uma listagem e encaminhamento para <see cref="InventorySystem.OverflowMailbox"/> quando
    ///   a mochila estiver cheia.
    /// </summary>
    public sealed class GlobalMarketService
    {
        public const string ScopedLocalStatePrefsPrefix = "PD_GlobalMarket_AccountState_v1_";
        private const string ScopedMerchantStatePrefsPrefix = "PD_GlobalMarket_MerchantState_v1_";
        private const string LocalListingPrefix = "local_mkt_";
        private const string LocalSoloSellerId = "local_solo";
        private const string NpcArchiveBuyerId = "npc_archive_buyer";
        private const string NpcArchiveBuyerName = "Mercador de Órbita";

        private static GlobalMarketService _instance;
        public static GlobalMarketService Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new GlobalMarketService();
                return _instance;
            }
        }

        [Serializable]
        private sealed class LocalMarketSnapshot
        {
            public string AccountKey = string.Empty;
            public List<MarketListing> Listings = new List<MarketListing>();
            public List<MarketMailboxItem> Mailbox = new List<MarketMailboxItem>();
            public List<MarketSaleRecord> Sales = new List<MarketSaleRecord>();
            public long NextListingSeq = 1;
            public long NextSaleSeq = 1;
            public long NextMailSeq = 1;
        }

        private readonly Func<string> _customTokenProvider;
        private readonly Func<string> _customAccountIdProvider;

        private GlobalMarketApiClient _api;
        private GameSession _session;
        private bool _blockingForTests;
        private int _inFlightCount;

        private readonly List<MarketListing> _listings = new List<MarketListing>(64);
        private readonly List<MarketListing> _myListings = new List<MarketListing>(32);
        private readonly List<MarketMailboxItem> _mailbox = new List<MarketMailboxItem>(32);
        private readonly List<MarketSaleRecord> _recentSales = new List<MarketSaleRecord>(40);
        private readonly List<MarketCategoryCount> _categoryCounts = new List<MarketCategoryCount>(10);
        private readonly List<MarketItemAvgPrice> _itemAvgPrices = new List<MarketItemAvgPrice>(64);
        private readonly Dictionary<string, int> _itemAvgPriceMap = new Dictionary<string, int>(64, StringComparer.OrdinalIgnoreCase);

        private readonly List<MarketListing> _localListings = new List<MarketListing>(64);
        private readonly List<MarketMailboxItem> _localMailbox = new List<MarketMailboxItem>(32);
        private readonly List<MarketSaleRecord> _localSales = new List<MarketSaleRecord>(40);
        private bool _localSeeded;
        private long _localNextListingSeq = 1;
        private long _localNextSaleSeq = 1;
        private long _localNextMailSeq = 1;

        private MerchantProgressState _merchantState = new MerchantProgressState();
        private bool _merchantStateLoaded;
        private bool _merchantStateLoadedFromPrefs;

        private string _activeAccountContextKey = string.Empty;
        private bool _accountContextInitialized;
        private bool _inContextSwitch;

        public GlobalMarketService()
            : this(null, null, null, false)
        {
        }

        public GlobalMarketService(
            GlobalMarketApiClient api,
            Func<string> tokenProvider = null,
            Func<string> accountIdProvider = null,
            bool blockingForTests = false)
        {
            _customTokenProvider = tokenProvider;
            _customAccountIdProvider = accountIdProvider;
            _blockingForTests = blockingForTests;
            _api = api ?? new GlobalMarketApiClient(null, new UnityWebRequestVpsTransport(), ResolveTokenRaw);
            _activeAccountContextKey = ResolveAmbientAccountKey();
            _accountContextInitialized = true;
            LoadMerchantState();
        }

        public bool IsOnlineMode { get; private set; }
        public bool IsPublicReadOnline { get; private set; }
        public bool IsBusy => _inFlightCount > 0;
        public IReadOnlyList<MarketListing> Listings => _listings;
        public IReadOnlyList<MarketListing> MyListings => _myListings;
        public IReadOnlyList<MarketMailboxItem> Mailbox => _mailbox;
        public IReadOnlyList<MarketSaleRecord> RecentSales => _recentSales;
        public IReadOnlyList<MarketCategoryCount> CategoryCounts => _categoryCounts;
        public IReadOnlyList<MarketItemAvgPrice> ItemAvgPrices => _itemAvgPrices;
        public int TotalMatchingCount { get; private set; }
        public int TotalActiveCount { get; private set; }
        public bool HasMorePages { get; private set; }
        public int GlobalHotDealsCount { get; private set; }
        public MarketListing GlobalFeaturedListing { get; private set; }
        public int GlobalFeaturedAvgPrice { get; private set; }
        public int PendingClaimCount { get; private set; }
        public MarketFilterQuery ActiveFilter { get; private set; } = new MarketFilterQuery { Limit = GlobalMarketRules.DefaultPageSize };
        public string ActiveAccountContextKey => ResolveEffectiveAccountKey();
        public string ActiveScopedPrefsKey => BuildScopedLocalStatePrefsKey(ResolveEffectiveAccountKey());

        public int GetCategoryCount(MarketCategory category)
        {
            if (category == MarketCategory.All)
                return TotalActiveCount;

            string key = GlobalMarketRules.ToServerCategory(category);
            for (int i = 0; i < _categoryCounts.Count; i++)
            {
                MarketCategoryCount entry = _categoryCounts[i];
                if (entry != null && string.Equals(entry.Category, key, StringComparison.OrdinalIgnoreCase))
                    return Math.Max(0, entry.Count);
            }

            return 0;
        }

        public int GetItemAvgPrice(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return 0;

            string key = itemId.Trim();
            if (_itemAvgPriceMap.TryGetValue(key, out int cached) && cached > 0)
                return cached;

            if (!IsPublicReadOnline)
                return ComputeLocalSalesAvgPrice(key);

            return 0;
        }

        public MerchantProgressState MerchantProgress
        {
            get
            {
                EnsureAccountContextCurrent();
                return EnsureMerchantStateInstance(NowUnixMs());
            }
        }

        public MerchantProfile MerchantProfile => GlobalMarketGamification.ComputeProfile(MerchantProgress);
        public List<MarketDailyMissionSnapshot> DailyMissions => GlobalMarketGamification.GetDailyMissions(MerchantProgress, NowUnixMs());

        public int PendingMissionClaimCount
        {
            get
            {
                List<MarketDailyMissionSnapshot> missions = DailyMissions;
                int count = 0;
                for (int i = 0; i < missions.Count; i++)
                {
                    MarketDailyMissionSnapshot m = missions[i];
                    if (m != null && m.Completed && !m.Claimed)
                        count++;
                }
                return count;
            }
        }

        /// <summary>Habilita persistencia real em <c>PlayerPrefs</c> tambem em testes EditMode.</summary>
        public bool PersistLocalStateInEditModeForTests { get; set; }
        private bool ShouldUsePlayerPrefs => Application.isPlaying || PersistLocalStateInEditModeForTests;

        public event Action OnMarketUpdated;
        public event Action OnMerchantProgressChanged;
        public event Action<string, bool> OnStatusToast;

        /// <summary>
        /// Configura sessao ativa, transporte HTTP opcional (mocks de teste) e modo sincrono para EditMode.
        /// </summary>
        public void Configure(GameSession session, IVpsHttpTransport transport = null, bool blockingForTests = false)
        {
            _session = session;
            _blockingForTests = blockingForTests;

            if (transport != null)
                _api = new GlobalMarketApiClient(null, transport, ResolveTokenRaw);
            else if (_api == null)
                _api = new GlobalMarketApiClient(null, new UnityWebRequestVpsTransport(), ResolveTokenRaw);

            EnsureAccountContextCurrent();

            if (string.IsNullOrEmpty(ResolveTokenRaw()))
            {
                IsOnlineMode = false;
                IsPublicReadOnline = false;
                EnsureLocalFallbackInitialized();
                SyncPublicViewsFromLocal();
                if (SyncMerchantFromHistory())
                    OnMerchantProgressChanged?.Invoke();
            }
        }

        /// <summary>
        /// Retorna <c>true</c> apenas quando a resposta indica offline/erro de servidor ou rota 404 generica inexistente.
        /// Erros reais de dominio (4xx com codigo especifico) sao propagados ao jogador via toast.
        /// </summary>
        public static bool ShouldFallbackMarketRoute(int status, string code)
        {
            if (status == 0 || status >= 500)
                return true;

            if (status == 404 &&
                (string.IsNullOrEmpty(code) || string.Equals(code, "not_found", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            return false;
        }

        public static string NormalizeAccountContextKey(string rawAccountKey)
        {
            if (string.IsNullOrWhiteSpace(rawAccountKey))
                return string.Empty;

            string trimmed = rawAccountKey.Trim().ToLowerInvariant();
            if (trimmed == "local_player" || trimmed == "default" || trimmed == "default_acc" || trimmed == "guest")
                return string.Empty;

            return trimmed;
        }

        /// <summary>Constroi a chave de <c>PlayerPrefs</c> escopada por conta usando hash FNV-1a 32-bit.</summary>
        public static string BuildScopedLocalStatePrefsKey(string rawAccountKey)
        {
            return BuildScopedPrefsKey(ScopedLocalStatePrefsPrefix, rawAccountKey);
        }

        /// <summary>Constroi a chave irma de <c>PlayerPrefs</c> para progresso de mercador usando FNV-1a 32-bit.</summary>
        public static string BuildScopedMerchantStatePrefsKey(string accountContextKey)
        {
            return BuildScopedPrefsKey(ScopedMerchantStatePrefsPrefix, accountContextKey);
        }

        private static string BuildScopedPrefsKey(string prefix, string rawAccountKey)
        {
            string norm = NormalizeAccountContextKey(rawAccountKey);
            if (string.IsNullOrEmpty(norm))
                return string.Empty;

            var slug = new StringBuilder(Math.Min(32, norm.Length));
            for (int i = 0; i < norm.Length && slug.Length < 32; i++)
            {
                char c = norm[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                    slug.Append(c);
                else
                    slug.Append('_');
            }

            string cleanSlug = slug.ToString().Trim('_');
            if (string.IsNullOrEmpty(cleanSlug))
                cleanSlug = "acc";

            uint hash = 2166136261u;
            for (int i = 0; i < norm.Length; i++)
            {
                hash ^= norm[i];
                hash *= 16777619u;
            }

            return $"{prefix}{cleanSlug}_{hash:x8}";
        }

        public static void ClearLocalStateForAccount(string accountKey)
        {
            string key = BuildScopedLocalStatePrefsKey(accountKey);
            if (!string.IsNullOrEmpty(key))
                PlayerPrefs.DeleteKey(key);

            string merchantKey = BuildScopedMerchantStatePrefsKey(accountKey);
            if (!string.IsNullOrEmpty(merchantKey))
                PlayerPrefs.DeleteKey(merchantKey);

            if (_instance != null)
            {
                string norm = NormalizeAccountContextKey(accountKey);
                if (string.Equals(_instance.ResolveEffectiveAccountKey(), norm, StringComparison.Ordinal))
                {
                    _instance._merchantState = new MerchantProgressState();
                    GlobalMarketGamification.EnsureDailyMissions(_instance._merchantState, NowUnixMs());
                    _instance._merchantStateLoaded = true;
                    _instance._merchantStateLoadedFromPrefs = _instance.ShouldUsePlayerPrefs && !string.IsNullOrEmpty(merchantKey);
                }
            }
        }

        // =========================================================================
        // GAMIFICACAO COSMETICA (REPUTACAO, OFERTAS E MISSOES DIARIAS)
        // =========================================================================

        public bool ClaimDailyMission(string missionId)
        {
            EnsureAccountContextCurrent();
            if (string.IsNullOrWhiteSpace(missionId))
                return false;

            string normalizedId = missionId.Trim();
            string token = ResolveTokenRaw();
            if (IsOnlineMode && !string.IsNullOrEmpty(token) && _api != null && !string.IsNullOrEmpty(ResolveApiBaseUrl()))
            {
                string requestAccountKey = ResolveEffectiveAccountKey();
                BeginRequest();
                _api.ClaimDailyMission(normalizedId, _blockingForTests, res =>
                {
                    EndRequest();

                    if (!string.Equals(requestAccountKey, ResolveEffectiveAccountKey(), StringComparison.Ordinal))
                        return;

                    if (res.Ok && res.Body != null && res.Body.ok)
                    {
                        IsOnlineMode = true;
                        long nowMs = NowUnixMs();
                        int rewardXp = Math.Max(0, res.Body.rewardXp);
                        if (HasMerchantProgressData(res.Body.merchantProgress))
                        {
                            GlobalMarketGamification.ApplyServerSnapshot(
                                EnsureMerchantStateInstance(nowMs),
                                res.Body.merchantProgress.ToModel(),
                                nowMs);
                            SaveMerchantState();
                        }
                        else
                        {
                            RefreshMyMarket();
                        }

                        OnMerchantProgressChanged?.Invoke();
                        OnMarketUpdated?.Invoke();
                        EmitToast(string.Format(GlobalMarketLocalization.T("market.mission.claimed_toast"), rewardXp), false);
                        return;
                    }

                    if (ShouldFallbackMarketRoute(res.Status, res.Body?.code))
                    {
                        if (res.Status == 0 || res.Status >= 500)
                            IsOnlineMode = false;
                        TryClaimDailyMissionLocal(normalizedId, NowUnixMs());
                        return;
                    }

                    string err = MapServerError(res.Status, res.Body?.code, null, !string.IsNullOrWhiteSpace(res.Body?.error) ? res.Body.error : res.Body?.message);
                    EmitToast(err, true);
                }, token);

                return true;
            }

            return TryClaimDailyMissionLocal(normalizedId, NowUnixMs());
        }

        private bool TryClaimDailyMissionLocal(string normalizedId, long nowMs)
        {
            MerchantProgressState state = EnsureMerchantStateInstance(nowMs);
            int rewardXp = 0;
            List<MarketDailyMissionSnapshot> snapshots = GlobalMarketGamification.GetDailyMissions(state, nowMs);
            for (int i = 0; i < snapshots.Count; i++)
            {
                if (snapshots[i] != null && string.Equals(snapshots[i].Id, normalizedId, StringComparison.Ordinal))
                {
                    rewardXp = snapshots[i].RewardXp;
                    break;
                }
            }

            if (!GlobalMarketGamification.TryClaimDailyMission(state, normalizedId, nowMs))
                return false;

            SaveMerchantState();
            OnMerchantProgressChanged?.Invoke();
            OnMarketUpdated?.Invoke();
            EmitToast(string.Format(GlobalMarketLocalization.T("market.mission.claimed_toast"), rewardXp), false);
            return true;
        }

        public MarketDealEvaluation EvaluateListingDeal(MarketListing listing, IReadOnlyList<MarketListing> peerListings = null)
        {
            MarketItemPriceStats stats = null;
            if (listing != null && !string.IsNullOrWhiteSpace(listing.ItemId))
            {
                int avg = GetItemAvgPrice(listing.ItemId);
                if (avg > 0)
                    stats = new MarketItemPriceStats { ItemId = listing.ItemId, AvgPrice = avg };
            }

            return GlobalMarketGamification.EvaluateDeal(
                listing,
                stats,
                peerListings ?? _listings,
                ResolveCatalogSuggestedUnitPrice);
        }

        public FeaturedListingResult SelectFeaturedListing(IReadOnlyList<MarketListing> activeListings = null)
        {
            IReadOnlyList<MarketListing> pool = activeListings ?? _listings;
            return GlobalMarketGamification.SelectFeaturedListing(
                pool,
                CurrentAccountId,
                l => EvaluateListingDeal(l, pool));
        }

        public int CountHotDeals(IReadOnlyList<MarketListing> activeListings = null)
        {
            IReadOnlyList<MarketListing> pool = activeListings ?? _listings;
            if (pool == null || pool.Count == 0)
                return 0;

            int count = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                MarketListing listing = pool[i];
                if (listing == null || !listing.IsActive || listing.UnitPriceSob <= 0)
                    continue;

                MarketDealEvaluation deal = EvaluateListingDeal(listing, pool);
                if (deal != null && deal.Signal == MarketDealSignal.HotDeal)
                    count++;
            }

            return count;
        }

        private static int ResolveCatalogSuggestedUnitPrice(MarketListing listing)
        {
            if (listing == null || string.IsNullOrWhiteSpace(listing.ItemId))
                return 0;

            ItemDefinition def = ItemCatalog.Get(listing.ItemId);
            if (def == null || def.BasePrice <= 0)
                return 0;

            return GlobalMarketRules.ComputeSuggestedUnitPrice(def, listing.QualityEnum, null);
        }

        // =========================================================================
        // CONSULTAS
        // =========================================================================

        public void RefreshListings(MarketFilterQuery query = null, Action<bool> done = null)
        {
            EnsureAccountContextCurrent();

            if (query != null)
                ActiveFilter = CloneFilter(query);
            else if (ActiveFilter == null)
                ActiveFilter = CloneFilter(null);

            MarketFilterQuery effectiveQuery = CloneFilter(ActiveFilter);
            string token = ResolveTokenRaw();
            bool hasToken = !string.IsNullOrEmpty(token);
            bool canTryHttp = _api != null && !string.IsNullOrEmpty(ResolveApiBaseUrl());

            if (!canTryHttp)
            {
                IsOnlineMode = false;
                IsPublicReadOnline = false;
                EnsureLocalFallbackInitialized();
                ExpireStaleLocalListings();
                SyncPublicViewsFromLocal();
                if (SyncMerchantFromHistory())
                    OnMerchantProgressChanged?.Invoke();
                OnMarketUpdated?.Invoke();
                done?.Invoke(true);
                return;
            }

            BeginRequest();
            _api.FetchListings(effectiveQuery, _blockingForTests, res =>
            {
                EndRequest();

                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsPublicReadOnline = true;
                    if (hasToken)
                        IsOnlineMode = true;

                    _listings.Clear();
                    if (res.Body.listings != null)
                    {
                        for (int i = 0; i < res.Body.listings.Count; i++)
                        {
                            if (res.Body.listings[i] != null)
                                _listings.Add(res.Body.listings[i].ToModel());
                        }
                    }

                    int total = Math.Max(0, res.Body.total);
                    if (total == 0 && _listings.Count > 0)
                        total = effectiveQuery.Offset + _listings.Count;
                    TotalMatchingCount = total;
                    TotalActiveCount = res.Body.totalActive > 0 || res.Body.activeCount == 0
                        ? Math.Max(0, res.Body.totalActive)
                        : Math.Max(0, res.Body.activeCount);
                    HasMorePages = res.Body.hasMore || (effectiveQuery.Offset + _listings.Count < TotalMatchingCount);

                    _categoryCounts.Clear();
                    if (res.Body.categoryCounts != null)
                    {
                        for (int i = 0; i < res.Body.categoryCounts.Count; i++)
                        {
                            MarketCategoryCountDto dto = res.Body.categoryCounts[i];
                            if (dto != null && !string.IsNullOrWhiteSpace(dto.category))
                                _categoryCounts.Add(dto.ToModel());
                        }
                    }

                    _itemAvgPrices.Clear();
                    _itemAvgPriceMap.Clear();
                    if (res.Body.itemAvgPrices != null)
                    {
                        for (int i = 0; i < res.Body.itemAvgPrices.Count; i++)
                        {
                            MarketItemAvgPriceDto dto = res.Body.itemAvgPrices[i];
                            if (dto == null || string.IsNullOrWhiteSpace(dto.itemId))
                                continue;
                            MarketItemAvgPrice model = dto.ToModel();
                            _itemAvgPrices.Add(model);
                            if (model.AvgPrice > 0)
                                _itemAvgPriceMap[model.ItemId] = model.AvgPrice;
                        }
                    }

                    GlobalHotDealsCount = Math.Max(0, res.Body.hotDealsCount);
                    bool hasFeatured = res.Body.featured != null
                        && !string.IsNullOrWhiteSpace(res.Body.featured.id)
                        && !string.IsNullOrWhiteSpace(res.Body.featured.itemId);
                    GlobalFeaturedListing = hasFeatured ? res.Body.featured.ToModel() : null;
                    GlobalFeaturedAvgPrice = hasFeatured ? Math.Max(0, res.Body.featuredAvgPrice) : 0;

                    OnMarketUpdated?.Invoke();
                    done?.Invoke(true);
                    return;
                }

                if (ShouldFallbackMarketRoute(res.Status, res.Body?.code))
                {
                    IsOnlineMode = false;
                    IsPublicReadOnline = false;
                    EnsureLocalFallbackInitialized();
                    ExpireStaleLocalListings();
                    SyncPublicViewsFromLocal();
                    if (SyncMerchantFromHistory())
                        OnMerchantProgressChanged?.Invoke();
                    OnMarketUpdated?.Invoke();
                    done?.Invoke(true);
                    return;
                }

                string err = MapServerError(res.Status, res.Body?.code, null, res.Body?.error);
                EmitToast(err, true);
                done?.Invoke(false);
            }, hasToken ? token : string.Empty);
        }

        public void RefreshMyMarket(Action<bool> done = null)
        {
            EnsureAccountContextCurrent();

            string token = ResolveTokenRaw();
            if (string.IsNullOrEmpty(token))
            {
                IsOnlineMode = false;
                EnsureLocalFallbackInitialized();
                ExpireStaleLocalListings();
                if (IsPublicReadOnline)
                    SyncPrivateAccountViewsFromLocal();
                else
                    SyncPublicViewsFromLocal();
                if (SyncMerchantFromHistory())
                    OnMerchantProgressChanged?.Invoke();
                OnMarketUpdated?.Invoke();
                done?.Invoke(true);
                return;
            }

            BeginRequest();
            _api.FetchMyMarket(_blockingForTests, res =>
            {
                EndRequest();

                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineMode = true;
                    ApplyMyMarketDto(res.Body);
                    OnMarketUpdated?.Invoke();
                    done?.Invoke(true);
                    return;
                }

                if (ShouldFallbackMarketRoute(res.Status, res.Body?.code))
                {
                    IsOnlineMode = false;
                    IsPublicReadOnline = false;
                    EnsureLocalFallbackInitialized();
                    ExpireStaleLocalListings();
                    SyncPublicViewsFromLocal();
                    if (SyncMerchantFromHistory())
                        OnMerchantProgressChanged?.Invoke();
                    OnMarketUpdated?.Invoke();
                    done?.Invoke(true);
                    return;
                }

                string err = MapServerError(res.Status, res.Body?.code, null, res.Body?.error);
                EmitToast(err, true);
                done?.Invoke(false);
            }, token);
        }

        public void GetItemPriceStats(string itemId, Action<MarketItemPriceStats> done)
        {
            EnsureAccountContextCurrent();

            string trimmed = (itemId ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                done?.Invoke(new MarketItemPriceStats());
                return;
            }

            string token = ResolveTokenRaw();
            bool hasToken = !string.IsNullOrEmpty(token);
            bool canTryHttp = _api != null && !string.IsNullOrEmpty(ResolveApiBaseUrl());
            if (!canTryHttp)
            {
                IsOnlineMode = false;
                IsPublicReadOnline = false;
                EnsureLocalFallbackInitialized();
                ExpireStaleLocalListings();
                done?.Invoke(ComputeLocalItemStats(trimmed));
                return;
            }

            BeginRequest();
            _api.FetchItemStats(trimmed, _blockingForTests, res =>
            {
                EndRequest();

                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsPublicReadOnline = true;
                    if (hasToken)
                        IsOnlineMode = true;
                    done?.Invoke(res.Body.ToModel());
                    return;
                }

                if (ShouldFallbackMarketRoute(res.Status, res.Body?.code))
                {
                    IsOnlineMode = false;
                    IsPublicReadOnline = false;
                    EnsureLocalFallbackInitialized();
                    ExpireStaleLocalListings();
                    done?.Invoke(ComputeLocalItemStats(trimmed));
                    return;
                }

                done?.Invoke(new MarketItemPriceStats { ItemId = trimmed });
            }, hasToken ? token : string.Empty);
        }

        // =========================================================================
        // ACOES TRANSACIONAIS (SEGURANCA ATOMICA)
        // =========================================================================

        public void ListItem(string itemId, int quantity, ItemQuality quality, int unitPriceSob, Action<bool, string> done = null)
        {
            EnsureAccountContextCurrent();

            if (_session?.Inventory == null)
            {
                Fail("market.err.generic", done);
                return;
            }

            string lookupId = (itemId ?? string.Empty).Trim();
            ItemDefinition def = ItemCatalog.Get(lookupId) ??
                                 (!string.IsNullOrEmpty(lookupId) ? ItemCatalog.Get(lookupId.ToLowerInvariant()) : null);
            if (!GlobalMarketRules.CanListOnMarket(def, out string reasonKey))
            {
                Fail(reasonKey, done);
                return;
            }

            if (quantity < 1 || quantity > GlobalMarketRules.MaxQuantityPerListing)
            {
                Fail("market.err.invalid_quantity", done);
                return;
            }

            if (unitPriceSob < 1 || unitPriceSob > GlobalMarketRules.MaxUnitPriceSob)
            {
                Fail("market.err.invalid_price", done);
                return;
            }

            bool isDualResource = TryGetDualResourceType(def.Id, out PlanetResourceType dualType) &&
                                  _session.ResourceMine != null;
            ItemQuality effectiveQuality = isDualResource ? ItemQuality.Normal : quality;

            string token = ResolveTokenRaw();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                ExpireStaleLocalListings();
                if (CountLocalActiveListingsForCurrentAccount() >= GlobalMarketRules.MaxActiveListingsPerAccount)
                {
                    Fail("market.err.listing_limit", done);
                    return;
                }
            }

            // Snapshot exato para rollback sem perda nem duplicacao caso o servidor rejeite
            int mineBefore = 0;
            int invBefore = 0;
            if (isDualResource)
            {
                mineBefore = _session.ResourceMine.GetResourceAmount(dualType);
                invBefore = _session.Inventory.GetCount(def.Id);
                _session.ResourceMine.SyncFromInventory(_session.Inventory);
                if (_session.ResourceMine.GetResourceAmount(dualType) < quantity)
                {
                    Fail("market.err.insufficient_item", done);
                    return;
                }

                if (!_session.ResourceMine.ConsumeResource(dualType, quantity, _session.Inventory))
                {
                    Fail("market.err.insufficient_item", done);
                    return;
                }
            }
            else
            {
                if (_session.Inventory.GetCount(def.Id, effectiveQuality) < quantity)
                {
                    Fail("market.err.insufficient_item", done);
                    return;
                }

                if (!_session.Inventory.RemoveItem(def.Id, quantity, effectiveQuality))
                {
                    Fail("market.err.insufficient_item", done);
                    return;
                }
            }

            _session.NotifyStateChanged();

            MarketCategory defCat = GlobalMarketRules.ClassifyItem(def);
            string category = GlobalMarketRules.ToServerCategory(defCat);
            string requestAccountKey = ResolveEffectiveAccountKey();
            string itemName = !string.IsNullOrWhiteSpace(def.Name) ? def.Name : def.Id;
            string sellerName = ResolveHeroName();
            string equipSlot = def.EquipSlot != EquipmentSlot.None ? def.EquipSlot.ToString() : string.Empty;
            int rarityTier = (def.Category == ItemCategory.Equipment || def.EquipSlot != EquipmentSlot.None)
                ? Math.Max(0, (int)def.RarityTier)
                : 0;
            int requiredLevel = Math.Max(0, def.RequiredLevel);
            string metaJson = GlobalMarketRules.BuildCompactItemMetaJson(def);

            void RollbackRemovedItem()
            {
                if (_session?.Inventory == null)
                    return;

                if (isDualResource && _session.ResourceMine != null)
                {
                    SetResourceAmountDirect(_session.ResourceMine, dualType, mineBefore);
                    int invAfter = _session.Inventory.GetCount(def.Id);
                    int invDelta = invBefore - invAfter;
                    if (invDelta > 0)
                        AddItemWithOverflowFallback(_session.Inventory, def.Id, invDelta, ItemQuality.Normal, out _);
                }
                else
                {
                    AddItemWithOverflowFallback(_session.Inventory, def.Id, quantity, effectiveQuality, out _);
                }

                _session.NotifyStateChanged();
            }

            if (string.IsNullOrEmpty(token))
            {
                if (!TryCreateListingLocalFallback(
                    def.Id,
                    itemName,
                    category,
                    (int)effectiveQuality,
                    quantity,
                    unitPriceSob,
                    sellerName,
                    equipSlot,
                    rarityTier,
                    requiredLevel,
                    metaJson,
                    out string createdListingId,
                    out string localErr))
                {
                    RollbackRemovedItem();
                    EmitToast(localErr, true);
                    done?.Invoke(false, localErr);
                    return;
                }

                GlobalMarketGamification.RecordListingCreated(
                    EnsureMerchantStateInstance(NowUnixMs()),
                    createdListingId,
                    defCat,
                    NowUnixMs());
                SaveMerchantState();

                string msg = GlobalMarketLocalization.Format(
                    "market.msg.listed",
                    "Anunciado: {0} x{1:N0} por {2:N0} SOB cada.",
                    "Listed {0} x{1:N0} for {2:N0} SOB each.",
                    itemName, quantity, unitPriceSob);
                EmitToast(msg, false);
                OnMerchantProgressChanged?.Invoke();
                OnMarketUpdated?.Invoke();
                done?.Invoke(true, string.Empty);
                return;
            }

            BeginRequest();
            _api.CreateListing(
                def.Id,
                itemName,
                category,
                (int)effectiveQuality,
                quantity,
                unitPriceSob,
                sellerName,
                _blockingForTests,
                res =>
                {
                    EndRequest();

                    if (res.Ok && res.Body != null && res.Body.ok && res.Body.listing != null)
                    {
                        IsOnlineMode = true;
                        string createdListingId = !string.IsNullOrWhiteSpace(res.Body.listing.id)
                            ? res.Body.listing.id.Trim()
                            : string.Empty;
                        bool recorded = false;
                        if (!string.IsNullOrEmpty(createdListingId) &&
                            string.Equals(requestAccountKey, ResolveEffectiveAccountKey(), StringComparison.Ordinal))
                        {
                            long nowMs = NowUnixMs();
                            GlobalMarketGamification.RecordListingCreated(
                                EnsureMerchantStateInstance(nowMs),
                                createdListingId,
                                defCat,
                                nowMs);
                            SaveMerchantState();
                            recorded = true;
                        }

                        string msg = GlobalMarketLocalization.Format(
                            "market.msg.listed",
                            "Anunciado: {0} x{1:N0} por {2:N0} SOB cada.",
                            "Listed {0} x{1:N0} for {2:N0} SOB each.",
                            itemName, quantity, unitPriceSob);
                        if (recorded)
                        {
                            OnMerchantProgressChanged?.Invoke();
                            OnMarketUpdated?.Invoke();
                        }
                        EmitToast(msg, false);
                        RefreshMyMarket();
                        RefreshListings();
                        done?.Invoke(true, string.Empty);
                        return;
                    }

                    if (ShouldFallbackMarketRoute(res.Status, res.Body?.code))
                    {
                        IsOnlineMode = false;
                        EnsureLocalFallbackInitialized();
                        ExpireStaleLocalListings();
                        if (!TryCreateListingLocalFallback(
                            def.Id,
                            itemName,
                            category,
                            (int)effectiveQuality,
                            quantity,
                            unitPriceSob,
                            sellerName,
                            equipSlot,
                            rarityTier,
                            requiredLevel,
                            metaJson,
                            out string createdListingId,
                            out string localErr))
                        {
                            RollbackRemovedItem();
                            EmitToast(localErr, true);
                            done?.Invoke(false, localErr);
                            return;
                        }

                        GlobalMarketGamification.RecordListingCreated(
                            EnsureMerchantStateInstance(NowUnixMs()),
                            createdListingId,
                            defCat,
                            NowUnixMs());
                        SaveMerchantState();

                        string msg = GlobalMarketLocalization.Format(
                            "market.msg.listed",
                            "Anunciado: {0} x{1:N0} por {2:N0} SOB cada.",
                            "Listed {0} x{1:N0} for {2:N0} SOB each.",
                            itemName, quantity, unitPriceSob);
                        EmitToast(msg, false);
                        OnMerchantProgressChanged?.Invoke();
                        OnMarketUpdated?.Invoke();
                        done?.Invoke(true, string.Empty);
                        return;
                    }

                    // Rejeicao real do servidor (4xx): devolve o item imediatamente ao jogador!
                    RollbackRemovedItem();
                    string err = MapServerError(res.Status, res.Body?.code, res.Body?.reason, res.Body?.error);
                    EmitToast(err, true);
                    done?.Invoke(false, err);
                },
                token,
                equipSlot,
                rarityTier,
                requiredLevel,
                metaJson);
        }

        public void BuyListing(MarketListing listing, int quantity, Action<bool, string> done = null)
        {
            EnsureAccountContextCurrent();

            if (_session?.Inventory == null)
            {
                Fail("market.err.generic", done);
                return;
            }

            if (listing == null || string.IsNullOrWhiteSpace(listing.Id) || !listing.IsActive)
            {
                Fail("market.err.listing_not_active", done);
                return;
            }

            if (quantity < 1 || quantity > listing.RemainingQty)
            {
                Fail("market.err.insufficient_quantity", done);
                return;
            }

            if (IsCurrentAccountId(listing.SellerAccountId))
            {
                Fail("market.err.cannot_buy_own", done);
                return;
            }

            long totalSobLong = GlobalMarketRules.ComputeTotalSob(listing.UnitPriceSob, quantity);
            if (totalSobLong <= 0L)
            {
                Fail("market.err.invalid_price", done);
                return;
            }

            if ((long)_session.Inventory.Gold < totalSobLong)
            {
                Fail("market.err.insufficient_sob", done);
                return;
            }

            // Evaluate deal before the listing mutates or leaves _listings.
            MarketDealEvaluation deal = EvaluateListingDeal(listing, _listings);
            MarketDealSignal dealSignal = deal != null ? deal.Signal : MarketDealSignal.None;
            string requestAccountKey = ResolveEffectiveAccountKey();

            string token = ResolveTokenRaw();
            if (string.IsNullOrEmpty(token) || (IsLocalListingId(listing.Id) && !IsOnlineMode))
            {
                BuyListingLocalFallback(listing.Id, quantity, dealSignal, done);
                return;
            }

            if (IsLocalListingId(listing.Id) && IsOnlineMode)
            {
                RefreshListings();
                Fail("market.err.listing_not_active", done);
                return;
            }

            BeginRequest();
            _api.BuyListing(
                listing.Id,
                quantity,
                deliverToMailboxOnly: false,
                ResolveHeroName(),
                _blockingForTests,
                res =>
                {
                    EndRequest();

                    if (res.Ok && res.Body != null && res.Body.ok)
                    {
                        IsOnlineMode = true;
                        long confirmedTotal = res.Body.totalSob > 0L ? res.Body.totalSob : totalSobLong;
                        int deduct = (int)Math.Min((long)_session.Inventory.Gold, Math.Min(int.MaxValue, confirmedTotal));
                        if ((long)_session.Inventory.Gold < confirmedTotal)
                        {
                            Debug.LogWarning($"[GlobalMarketService] Saldo local menor que o total confirmado ({_session.Inventory.Gold} < {confirmedTotal} SOB).");
                        }
                        _session.Inventory.Gold = Math.Max(0, _session.Inventory.Gold - deduct);

                        bool deliveredToOverflow = false;
                        var sale = res.Body.sale;
                        string deliveredItemId = !string.IsNullOrEmpty(sale?.itemId)
                            ? sale.itemId
                            : (!string.IsNullOrEmpty(res.Body.listing?.itemId) ? res.Body.listing.itemId : listing.ItemId);
                        ItemQuality deliveredQuality = sale != null
                            ? GlobalMarketRules.ClampQuality(sale.quality)
                            : (res.Body.listing != null ? GlobalMarketRules.ClampQuality(res.Body.listing.quality) : listing.QualityEnum);
                        int deliveredQty = (sale != null && sale.quantity > 0) ? sale.quantity : quantity;

                        string itemName = !string.IsNullOrEmpty(listing.ItemName) ? listing.ItemName : deliveredItemId;
                        if (sale != null && !string.IsNullOrEmpty(sale.itemName))
                            itemName = sale.itemName;

                        if (res.Body.deliveredToMailbox)
                        {
                            deliveredToOverflow = true;
                        }
                        else
                        {
                            DeliverItemToSession(deliveredItemId, deliveredQty, deliveredQuality, out deliveredToOverflow);
                        }

                        _session.NotifyStateChanged();

                        string saleId = !string.IsNullOrWhiteSpace(sale?.id) ? sale.id.Trim() : string.Empty;
                        bool recorded = false;
                        if (!string.IsNullOrEmpty(saleId) &&
                            string.Equals(requestAccountKey, ResolveEffectiveAccountKey(), StringComparison.Ordinal))
                        {
                            MarketCategory saleCategory = !string.IsNullOrWhiteSpace(sale?.category)
                                ? GlobalMarketRules.ParseServerCategory(sale.category)
                                : (res.Body.listing != null && !string.IsNullOrWhiteSpace(res.Body.listing.category)
                                    ? GlobalMarketRules.ParseServerCategory(res.Body.listing.category)
                                    : listing.CategoryEnum);
                            long nowMs = NowUnixMs();
                            GlobalMarketGamification.RecordPurchase(
                                EnsureMerchantStateInstance(nowMs),
                                saleId,
                                saleCategory,
                                confirmedTotal,
                                dealSignal,
                                nowMs);
                            SaveMerchantState();
                            recorded = true;
                        }

                        if (recorded)
                        {
                            OnMerchantProgressChanged?.Invoke();
                            OnMarketUpdated?.Invoke();
                        }

                        string msg = deliveredToOverflow
                            ? GlobalMarketLocalization.Format(
                                "market.msg.bought_overflow",
                                "Comprou {0} x{1:N0}. Enviado ao correio do mercado.",
                                "Purchased {0} x{1:N0}. Delivered to market mailbox.",
                                itemName, deliveredQty)
                            : GlobalMarketLocalization.Format(
                                "market.msg.bought",
                                "Comprou {0} x{1:N0} por {2:N0} SOB.",
                                "Purchased {0} x{1:N0} for {2:N0} SOB.",
                                itemName, deliveredQty, confirmedTotal);
                        EmitToast(msg, false);

                        RefreshListings();
                        if (res.Body.deliveredToMailbox)
                            RefreshMyMarket();

                        done?.Invoke(true, string.Empty);
                        return;
                    }

                    if (ShouldFallbackMarketRoute(res.Status, res.Body?.code))
                    {
                        IsOnlineMode = false;
                        BuyListingLocalFallback(listing.Id, quantity, dealSignal, done);
                        return;
                    }

                    string err = MapServerError(res.Status, res.Body?.code, null, res.Body?.error);
                    EmitToast(err, true);
                    done?.Invoke(false, err);
                },
                token);
        }

        public void CancelListing(string listingId, Action<bool, string> done = null)
        {
            EnsureAccountContextCurrent();

            string id = (listingId ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(id))
            {
                Fail("market.err.listing_not_found", done);
                return;
            }

            string token = ResolveTokenRaw();
            if (string.IsNullOrEmpty(token) || (IsLocalListingId(id) && !IsOnlineMode))
            {
                CancelListingLocalFallback(id, done);
                return;
            }

            BeginRequest();
            _api.CancelListing(id, _blockingForTests, res =>
            {
                EndRequest();

                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineMode = true;
                    EmitToast(GlobalMarketLocalization.T("market.msg.cancelled", "Anúncio cancelado. Item enviado ao correio.", "Listing cancelled. Item sent to mailbox."), false);
                    RefreshMyMarket();
                    RefreshListings();
                    done?.Invoke(true, string.Empty);
                    return;
                }

                if (ShouldFallbackMarketRoute(res.Status, res.Body?.code))
                {
                    IsOnlineMode = false;
                    CancelListingLocalFallback(id, done);
                    return;
                }

                string err = MapServerError(res.Status, res.Body?.code, null, res.Body?.error);
                EmitToast(err, true);
                done?.Invoke(false, err);
            }, token);
        }

        public void ClaimMailboxItem(string mailId, Action<bool, string> done = null)
        {
            EnsureAccountContextCurrent();

            if (_session?.Inventory == null)
            {
                Fail("market.err.generic", done);
                return;
            }

            string id = (mailId ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(id))
            {
                Fail("market.err.generic", done);
                return;
            }

            string token = ResolveTokenRaw();
            if (string.IsNullOrEmpty(token))
            {
                ClaimMailboxItemLocalFallback(id, done);
                return;
            }

            BeginRequest();
            _api.ClaimMailboxItem(id, _blockingForTests, res =>
            {
                EndRequest();

                if (res.Ok && res.Body != null && res.Body.ok && res.Body.claim != null)
                {
                    IsOnlineMode = true;
                    MarketMailboxItem claim = res.Body.claim.ToModel();
                    ApplySingleClaim(claim, out bool sentToOverflow, out int sobAwarded, out int itemUnits);
                    _session.NotifyStateChanged();

                    string msg = FormatSingleClaimMessage(claim, sentToOverflow, sobAwarded, itemUnits);
                    EmitToast(msg, false);
                    RefreshMyMarket();
                    done?.Invoke(true, string.Empty);
                    return;
                }

                if (ShouldFallbackMarketRoute(res.Status, res.Body?.code))
                {
                    IsOnlineMode = false;
                    ClaimMailboxItemLocalFallback(id, done);
                    return;
                }

                string err = MapServerError(res.Status, res.Body?.code, null, res.Body?.error);
                EmitToast(err, true);
                done?.Invoke(false, err);
            }, token);
        }

        public void ClaimAllMailbox(Action<bool, string> done = null)
        {
            EnsureAccountContextCurrent();

            if (_session?.Inventory == null)
            {
                Fail("market.err.generic", done);
                return;
            }

            string token = ResolveTokenRaw();
            if (string.IsNullOrEmpty(token))
            {
                ClaimAllMailboxLocalFallback(done);
                return;
            }

            BeginRequest();
            _api.ClaimAllMailbox(_blockingForTests, res =>
            {
                EndRequest();

                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineMode = true;
                    var dtoClaims = res.Body.claims;
                    if (dtoClaims == null || dtoClaims.Count == 0)
                    {
                        EmitToast(GlobalMarketLocalization.T("market.msg.nothing_to_claim", "Nada para resgatar no correio.", "Nothing to claim in mailbox."), false);
                        RefreshMyMarket();
                        done?.Invoke(true, string.Empty);
                        return;
                    }

                    bool anyOverflow = false;
                    int claimedCount = 0;
                    for (int i = 0; i < dtoClaims.Count; i++)
                    {
                        if (dtoClaims[i] == null) continue;
                        ApplySingleClaim(dtoClaims[i].ToModel(), out bool overflow, out _, out _);
                        if (overflow) anyOverflow = true;
                        claimedCount++;
                    }

                    _session.NotifyStateChanged();

                    string msg = anyOverflow
                        ? GlobalMarketLocalization.T("market.err.bag_full_mailbox", "Mochila cheia. Item mantido no correio do mercado.", "Bag is full. Item kept in market mailbox.")
                        : GlobalMarketLocalization.Format(
                            "market.msg.claimed_all",
                            "Resgatados {0:N0} itens do correio.",
                            "Claimed {0:N0} mailbox entries.",
                            claimedCount);
                    EmitToast(msg, false);
                    RefreshMyMarket();
                    done?.Invoke(true, string.Empty);
                    return;
                }

                if (ShouldFallbackMarketRoute(res.Status, res.Body?.code))
                {
                    IsOnlineMode = false;
                    ClaimAllMailboxLocalFallback(done);
                    return;
                }

                string err = MapServerError(res.Status, res.Body?.code, null, res.Body?.error);
                EmitToast(err, true);
                done?.Invoke(false, err);
            }, token);
        }

        // =========================================================================
        // FALLBACK LOCAL / OFFLINE (ESCOPADO POR CONTA VIA FNV-1a)
        // =========================================================================

        private void EnsureLocalFallbackInitialized()
        {
            if (!_inContextSwitch)
                EnsureAccountContextCurrent();

            if (_localSeeded)
                return;

            _localSeeded = true;
            string effectiveAccount = ResolveEffectiveAccountKey();
            string scopedKey = BuildScopedLocalStatePrefsKey(effectiveAccount);
            string raw = (ShouldUsePlayerPrefs && !string.IsNullOrEmpty(scopedKey))
                ? PlayerPrefs.GetString(scopedKey, string.Empty)
                : string.Empty;

            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    var snap = JsonUtility.FromJson<LocalMarketSnapshot>(raw);
                    bool accountMatches = snap != null && (
                        string.IsNullOrEmpty(snap.AccountKey) ||
                        string.Equals(NormalizeAccountContextKey(snap.AccountKey), effectiveAccount, StringComparison.Ordinal));

                    if (accountMatches && snap.Listings != null && snap.Listings.Count > 0)
                    {
                        _localListings.Clear();
                        _localListings.AddRange(snap.Listings);
                        _localMailbox.Clear();
                        if (snap.Mailbox != null) _localMailbox.AddRange(snap.Mailbox);
                        _localSales.Clear();
                        if (snap.Sales != null) _localSales.AddRange(snap.Sales);
                        _localNextListingSeq = Math.Max(1L, snap.NextListingSeq);
                        _localNextSaleSeq = Math.Max(1L, snap.NextSaleSeq);
                        _localNextMailSeq = Math.Max(1L, snap.NextMailSeq);
                        if (TopUpMissingEquipmentStarterState())
                            SaveLocalFallback();
                        SyncMerchantFromHistory();
                        return;
                    }
                }
                catch
                {
                    // Estado corrompido: recria semente limpa abaixo.
                }
            }

            SeedLocalStarterState();
            SaveLocalFallback();
        }

        private bool TopUpMissingEquipmentStarterState()
        {
            long nowMs = NowUnixMs();
            bool changed = false;

            int equipStarterCount = 0;
            var existingListingIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _localListings.Count; i++)
            {
                var l = _localListings[i];
                if (l == null || string.IsNullOrEmpty(l.Id))
                    continue;
                if (l.EquipSlot == null) l.EquipSlot = string.Empty;
                if (string.IsNullOrWhiteSpace(l.MetaJson)) l.MetaJson = "{}";
                existingListingIds.Add(l.Id);
                if (l.Id.StartsWith("mkt_seed_", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(l.Category, "equipment", StringComparison.OrdinalIgnoreCase))
                {
                    equipStarterCount++;
                }
            }

            if (equipStarterCount < 1)
            {
                var defaults = GlobalMarketRules.CreateDefaultStarterListings(nowMs);
                for (int i = 0; i < defaults.Count; i++)
                {
                    var d = defaults[i];
                    if (d == null || !string.Equals(d.Category, "equipment", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (existingListingIds.Add(d.Id))
                    {
                        _localListings.Add(d);
                        changed = true;
                    }
                }
            }

            var existingSaleIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _localSales.Count; i++)
            {
                var s = _localSales[i];
                if (s == null || string.IsNullOrEmpty(s.Id))
                    continue;
                if (s.EquipSlot == null) s.EquipSlot = string.Empty;
                if (string.IsNullOrWhiteSpace(s.MetaJson)) s.MetaJson = "{}";
                existingSaleIds.Add(s.Id);
            }

            if (existingSaleIds.Add("mks_seed_05"))
            {
                AddStarterSale("mks_seed_05", "mkt_seed_16", "w1m_t2_sabre_foton", "Sabre de Fótons Safira", "equipment", 1, 1, 675, nowMs - 90L * 60L * 1000L, "Weapon", 2, 15);
                changed = true;
            }
            if (existingSaleIds.Add("mks_seed_06"))
            {
                AddStarterSale("mks_seed_06", "mkt_seed_22", "eq_t2_hv_colosso", "Couraça Pesada do Colosso Safira", "equipment", 2, 1, 840, nowMs - 45L * 60L * 1000L, "Armor", 2, 15);
                changed = true;
            }

            for (int i = 0; i < _localMailbox.Count; i++)
            {
                var m = _localMailbox[i];
                if (m == null) continue;
                if (m.EquipSlot == null) m.EquipSlot = string.Empty;
                if (string.IsNullOrWhiteSpace(m.MetaJson)) m.MetaJson = "{}";
            }

            return changed;
        }

        private void SeedLocalStarterState()
        {
            long nowMs = NowUnixMs();
            _localListings.Clear();
            _localListings.AddRange(GlobalMarketRules.CreateDefaultStarterListings(nowMs));
            _localMailbox.Clear();
            _localSales.Clear();

            AddStarterSale("mks_seed_01", "mkt_seed_01", "pot_heal", "Poção de Vida Inicial (T1)", "potions", 0, 5, 36, nowMs - 12L * 60L * 60L * 1000L);
            AddStarterSale("mks_seed_02", "mkt_seed_04", "ore_iron", "Minério de Ferro", "minerals", 0, 10, 34, nowMs - 8L * 60L * 60L * 1000L);
            AddStarterSale("mks_seed_03", "mkt_seed_05", "ore_crystal", "Cristal Aether", "minerals", 1, 4, 98, nowMs - 5L * 60L * 60L * 1000L);
            AddStarterSale("mks_seed_04", "mkt_seed_12", "gem_rubi_t1", "Gema Rubi Bruta (T1)", "gems", 0, 2, 132, nowMs - 2L * 60L * 60L * 1000L);
            AddStarterSale("mks_seed_05", "mkt_seed_16", "w1m_t2_sabre_foton", "Sabre de Fótons Safira", "equipment", 1, 1, 675, nowMs - 90L * 60L * 1000L, "Weapon", 2, 15);
            AddStarterSale("mks_seed_06", "mkt_seed_22", "eq_t2_hv_colosso", "Couraça Pesada do Colosso Safira", "equipment", 2, 1, 840, nowMs - 45L * 60L * 1000L, "Armor", 2, 15);

            _localNextListingSeq = 1;
            _localNextSaleSeq = 1;
            _localNextMailSeq = 1;
            SyncMerchantFromHistory();
        }

        private void AddStarterSale(
            string id,
            string listingId,
            string itemId,
            string itemName,
            string category,
            int quality,
            int qty,
            int unitPrice,
            long soldAtMs,
            string fallbackEquipSlot = "",
            int fallbackRarityTier = 0,
            int fallbackRequiredLevel = 0)
        {
            ItemDefinition def = ItemCatalog.Get(itemId);
            string resolvedName = (def != null && !string.IsNullOrWhiteSpace(def.Name)) ? def.Name : itemName;
            string equipSlot = def != null
                ? (def.EquipSlot != EquipmentSlot.None ? def.EquipSlot.ToString() : string.Empty)
                : (fallbackEquipSlot ?? string.Empty);
            int rarityTier = def != null
                ? ((def.Category == ItemCategory.Equipment || def.EquipSlot != EquipmentSlot.None) ? Math.Max(0, (int)def.RarityTier) : 0)
                : Math.Max(0, fallbackRarityTier);
            int requiredLevel = def != null ? Math.Max(0, def.RequiredLevel) : Math.Max(0, fallbackRequiredLevel);

            long total = GlobalMarketRules.ComputeTotalSob(unitPrice, qty);
            _localSales.Add(new MarketSaleRecord
            {
                Id = id,
                ListingId = listingId,
                ItemId = itemId,
                ItemName = resolvedName,
                Category = category,
                Quality = quality,
                Quantity = qty,
                UnitPriceSob = unitPrice,
                TotalSob = total,
                FeeSob = GlobalMarketRules.ComputeFeeSob(total),
                SellerAccountId = GlobalMarketRules.NpcSellerId,
                SellerName = GlobalMarketRules.NpcSellerName,
                BuyerAccountId = NpcArchiveBuyerId,
                BuyerName = NpcArchiveBuyerName,
                SoldAtMs = soldAtMs,
                EquipSlot = equipSlot,
                RarityTier = rarityTier,
                RequiredLevel = requiredLevel,
                MetaJson = "{}"
            });
        }

        private void SaveLocalFallback()
        {
            if (!ShouldUsePlayerPrefs)
                return;

            string effectiveAccount = ResolveEffectiveAccountKey();
            string scopedKey = BuildScopedLocalStatePrefsKey(effectiveAccount);
            if (string.IsNullOrEmpty(scopedKey))
                return;

            try
            {
                var snap = new LocalMarketSnapshot
                {
                    AccountKey = effectiveAccount,
                    Listings = new List<MarketListing>(_localListings),
                    Mailbox = new List<MarketMailboxItem>(_localMailbox),
                    Sales = new List<MarketSaleRecord>(_localSales),
                    NextListingSeq = _localNextListingSeq,
                    NextSaleSeq = _localNextSaleSeq,
                    NextMailSeq = _localNextMailSeq
                };
                PlayerPrefs.SetString(scopedKey, JsonUtility.ToJson(snap));
                PlayerPrefs.Save();
            }
            catch
            {
                // Ignora falhas de persistencia em ambientes restritos.
            }
        }

        private void ExpireStaleLocalListings()
        {
            long nowMs = NowUnixMs();
            bool changed = false;

            for (int i = 0; i < _localListings.Count; i++)
            {
                var l = _localListings[i];
                if (l == null || !string.Equals(l.Status, "active", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (l.ExpiresAtMs <= 0L || l.ExpiresAtMs > nowMs)
                    continue;

                l.Status = "expired";
                l.UpdatedAtMs = nowMs;
                changed = true;

                if (l.RemainingQty > 0 && !l.IsNpcListing)
                {
                    _localMailbox.Add(new MarketMailboxItem
                    {
                        Id = NextLocalId("local_mkm_"),
                        AccountId = l.SellerAccountId,
                        Kind = "item_return",
                        ListingId = l.Id,
                        ItemId = l.ItemId,
                        ItemName = l.ItemName,
                        Category = l.Category,
                        Quality = l.Quality,
                        Quantity = l.RemainingQty,
                        SobAmount = 0,
                        Note = GlobalMarketLocalization.T("market.mail.note_expired"),
                        CreatedAtMs = nowMs,
                        ClaimedAtMs = 0L,
                        EquipSlot = l.EquipSlot ?? string.Empty,
                        RarityTier = Math.Max(0, l.RarityTier),
                        RequiredLevel = Math.Max(0, l.RequiredLevel),
                        MetaJson = string.IsNullOrWhiteSpace(l.MetaJson) ? "{}" : l.MetaJson
                    });
                }
            }

            if (changed)
                SaveLocalFallback();
        }

        private bool TryCreateListingLocalFallback(
            string itemId,
            string itemName,
            string category,
            int quality,
            int quantity,
            int unitPriceSob,
            string sellerName,
            string equipSlot,
            int rarityTier,
            int requiredLevel,
            string metaJson,
            out string createdListingId,
            out string errorMessage)
        {
            if (CountLocalActiveListingsForCurrentAccount() >= GlobalMarketRules.MaxActiveListingsPerAccount)
            {
                createdListingId = string.Empty;
                errorMessage = GlobalMarketLocalization.T("market.err.listing_limit", "Limite de anúncios ativos atingido (máx. 30).", "Active listing limit reached (max 30).");
                return false;
            }

            long nowMs = NowUnixMs();
            string sellerId = ResolveLocalActorAccountId();
            createdListingId = NextLocalListingId();
            _localListings.Add(new MarketListing
            {
                Id = createdListingId,
                SellerAccountId = sellerId,
                SellerName = sellerName,
                ItemId = itemId,
                ItemName = itemName,
                Category = category,
                Quality = quality,
                Quantity = quantity,
                RemainingQty = quantity,
                UnitPriceSob = unitPriceSob,
                Status = "active",
                ExpiresAtMs = nowMs + GlobalMarketRules.DefaultExpiryMs,
                CreatedAtMs = nowMs,
                UpdatedAtMs = nowMs,
                EquipSlot = equipSlot ?? string.Empty,
                RarityTier = Math.Max(0, rarityTier),
                RequiredLevel = Math.Max(0, requiredLevel),
                MetaJson = string.IsNullOrWhiteSpace(metaJson) ? "{}" : metaJson
            });

            SaveLocalFallback();
            SyncPublicViewsFromLocal();
            errorMessage = string.Empty;
            return true;
        }

        private void BuyListingLocalFallback(string listingId, int quantity, MarketDealSignal dealSignal, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            ExpireStaleLocalListings();

            MarketListing target = FindLocalListing(listingId);
            if (target == null)
            {
                Fail("market.err.listing_not_found", done);
                return;
            }

            if (!target.IsActive)
            {
                Fail("market.err.listing_not_active", done);
                return;
            }

            if (IsCurrentAccountId(target.SellerAccountId))
            {
                Fail("market.err.cannot_buy_own", done);
                return;
            }

            if (quantity < 1 || quantity > target.RemainingQty)
            {
                Fail("market.err.insufficient_quantity", done);
                return;
            }

            long totalSob = GlobalMarketRules.ComputeTotalSob(target.UnitPriceSob, quantity);
            if ((long)_session.Inventory.Gold < totalSob)
            {
                Fail("market.err.insufficient_sob", done);
                return;
            }

            long nowMs = NowUnixMs();
            int feeSob = GlobalMarketRules.ComputeFeeSob(totalSob);
            int netSob = GlobalMarketRules.ComputeNetProceedsSob(totalSob);

            target.RemainingQty -= quantity;
            if (target.RemainingQty <= 0)
            {
                target.RemainingQty = 0;
                target.Status = "sold";
            }
            target.UpdatedAtMs = nowMs;

            _session.Inventory.Gold = Math.Max(0, _session.Inventory.Gold - (int)Math.Min(int.MaxValue, totalSob));

            string buyerId = ResolveLocalActorAccountId();
            string saleId = NextLocalSaleId();
            _localSales.Add(new MarketSaleRecord
            {
                Id = saleId,
                ListingId = target.Id,
                ItemId = target.ItemId,
                ItemName = target.ItemName,
                Category = target.Category,
                Quality = target.Quality,
                Quantity = quantity,
                UnitPriceSob = target.UnitPriceSob,
                TotalSob = totalSob,
                FeeSob = feeSob,
                SellerAccountId = target.SellerAccountId,
                SellerName = target.SellerName,
                BuyerAccountId = buyerId,
                BuyerName = ResolveHeroName(),
                SoldAtMs = nowMs,
                EquipSlot = target.EquipSlot ?? string.Empty,
                RarityTier = Math.Max(0, target.RarityTier),
                RequiredLevel = Math.Max(0, target.RequiredLevel),
                MetaJson = string.IsNullOrWhiteSpace(target.MetaJson) ? "{}" : target.MetaJson
            });

            if (!target.IsNpcListing)
            {
                _localMailbox.Add(new MarketMailboxItem
                {
                    Id = NextLocalMailId(),
                    AccountId = target.SellerAccountId,
                    Kind = "proceeds",
                    ListingId = target.Id,
                    ItemId = target.ItemId,
                    ItemName = target.ItemName,
                    Category = target.Category,
                    Quality = target.Quality,
                    Quantity = quantity,
                    SobAmount = netSob,
                    Note = feeSob > 0
                        ? GlobalMarketLocalization.Format(
                            "market.mail.note_sold_fee_fmt",
                            "Venda concluida (taxa 5%: {0} SOB).",
                            "Sale complete (5% fee: {0} SOB).",
                            feeSob)
                        : GlobalMarketLocalization.T("market.mail.note_sold_exempt"),
                    CreatedAtMs = nowMs,
                    ClaimedAtMs = 0L,
                    EquipSlot = target.EquipSlot ?? string.Empty,
                    RarityTier = Math.Max(0, target.RarityTier),
                    RequiredLevel = Math.Max(0, target.RequiredLevel),
                    MetaJson = string.IsNullOrWhiteSpace(target.MetaJson) ? "{}" : target.MetaJson
                });
            }

            DeliverItemToSession(target.ItemId, quantity, target.QualityEnum, out bool sentToOverflow);
            _session.NotifyStateChanged();

            // Record purchase with pre-evaluated dealSignal before SyncPublicViewsFromLocal/SyncFromHistory.
            GlobalMarketGamification.RecordPurchase(
                EnsureMerchantStateInstance(nowMs),
                saleId,
                target.CategoryEnum,
                totalSob,
                dealSignal,
                nowMs);
            SaveMerchantState();

            SaveLocalFallback();
            SyncPublicViewsFromLocal();

            string itemName = !string.IsNullOrEmpty(target.ItemName) ? target.ItemName : target.ItemId;
            string msg = sentToOverflow
                ? GlobalMarketLocalization.Format(
                    "market.msg.bought_overflow",
                    "Comprou {0} x{1:N0}. Enviado ao correio do mercado.",
                    "Purchased {0} x{1:N0}. Delivered to market mailbox.",
                    itemName, quantity)
                : GlobalMarketLocalization.Format(
                    "market.msg.bought",
                    "Comprou {0} x{1:N0} por {2:N0} SOB.",
                    "Purchased {0} x{1:N0} for {2:N0} SOB.",
                    itemName, quantity, totalSob);
            EmitToast(msg, false);
            OnMerchantProgressChanged?.Invoke();
            OnMarketUpdated?.Invoke();
            done?.Invoke(true, string.Empty);
        }

        private void CancelListingLocalFallback(string listingId, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            ExpireStaleLocalListings();

            MarketListing target = FindLocalListing(listingId);
            if (target == null)
            {
                Fail("market.err.listing_not_found", done);
                return;
            }

            if (!IsCurrentAccountId(target.SellerAccountId))
            {
                Fail("market.err.not_owner", done);
                return;
            }

            if (!string.Equals(target.Status, "active", StringComparison.OrdinalIgnoreCase))
            {
                Fail("market.err.listing_not_active", done);
                return;
            }

            long nowMs = NowUnixMs();
            target.Status = "cancelled";
            target.UpdatedAtMs = nowMs;

            if (target.RemainingQty > 0)
            {
                _localMailbox.Add(new MarketMailboxItem
                {
                    Id = NextLocalMailId(),
                    AccountId = target.SellerAccountId,
                    Kind = "item_return",
                    ListingId = target.Id,
                    ItemId = target.ItemId,
                    ItemName = target.ItemName,
                    Category = target.Category,
                    Quality = target.Quality,
                    Quantity = target.RemainingQty,
                    SobAmount = 0,
                    Note = GlobalMarketLocalization.T("market.mail.note_cancelled"),
                    CreatedAtMs = nowMs,
                    ClaimedAtMs = 0L,
                    EquipSlot = target.EquipSlot ?? string.Empty,
                    RarityTier = Math.Max(0, target.RarityTier),
                    RequiredLevel = Math.Max(0, target.RequiredLevel),
                    MetaJson = string.IsNullOrWhiteSpace(target.MetaJson) ? "{}" : target.MetaJson
                });
            }

            SaveLocalFallback();
            SyncPublicViewsFromLocal();
            EmitToast(GlobalMarketLocalization.T("market.msg.cancelled", "Anúncio cancelado. Item enviado ao correio.", "Listing cancelled. Item sent to mailbox."), false);
            OnMarketUpdated?.Invoke();
            done?.Invoke(true, string.Empty);
        }

        private void ClaimMailboxItemLocalFallback(string mailId, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();

            MarketMailboxItem target = null;
            for (int i = 0; i < _localMailbox.Count; i++)
            {
                if (_localMailbox[i] != null && string.Equals(_localMailbox[i].Id, mailId, StringComparison.Ordinal))
                {
                    target = _localMailbox[i];
                    break;
                }
            }

            if (target == null)
            {
                Fail("market.err.generic", done);
                return;
            }

            if (!IsCurrentAccountId(target.AccountId))
            {
                Fail("market.err.not_owner", done);
                return;
            }

            if (target.IsClaimed)
            {
                Fail("market.err.already_claimed", done);
                return;
            }

            target.ClaimedAtMs = NowUnixMs();
            ApplySingleClaim(target, out bool sentToOverflow, out int sobAwarded, out int itemUnits);
            _session.NotifyStateChanged();

            SaveLocalFallback();
            SyncPublicViewsFromLocal();
            EmitToast(FormatSingleClaimMessage(target, sentToOverflow, sobAwarded, itemUnits), false);
            OnMarketUpdated?.Invoke();
            done?.Invoke(true, string.Empty);
        }

        private void ClaimAllMailboxLocalFallback(Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();

            long nowMs = NowUnixMs();
            int claimedCount = 0;
            bool anyOverflow = false;

            for (int i = 0; i < _localMailbox.Count; i++)
            {
                var mail = _localMailbox[i];
                if (mail == null || mail.IsClaimed || !IsCurrentAccountId(mail.AccountId))
                    continue;

                mail.ClaimedAtMs = nowMs;
                ApplySingleClaim(mail, out bool overflow, out _, out _);
                if (overflow) anyOverflow = true;
                claimedCount++;
            }

            if (claimedCount == 0)
            {
                EmitToast(GlobalMarketLocalization.T("market.msg.nothing_to_claim", "Nada para resgatar no correio.", "Nothing to claim in mailbox."), false);
                done?.Invoke(true, string.Empty);
                return;
            }

            _session.NotifyStateChanged();
            SaveLocalFallback();
            SyncPublicViewsFromLocal();

            string msg = anyOverflow
                ? GlobalMarketLocalization.T("market.err.bag_full_mailbox", "Mochila cheia. Item mantido no correio do mercado.", "Bag is full. Item kept in market mailbox.")
                : GlobalMarketLocalization.Format(
                    "market.msg.claimed_all",
                    "Resgatados {0:N0} itens do correio.",
                    "Claimed {0:N0} mailbox entries.",
                    claimedCount);
            EmitToast(msg, false);
            OnMarketUpdated?.Invoke();
            done?.Invoke(true, string.Empty);
        }

        private MarketItemPriceStats ComputeLocalItemStats(string itemId)
        {
            var stats = new MarketItemPriceStats { ItemId = itemId.ToLowerInvariant() };
            long sumPrice = 0L;
            int minPrice = int.MaxValue;
            int maxPrice = 0;
            var matchedSales = new List<MarketSaleRecord>();

            for (int i = 0; i < _localSales.Count; i++)
            {
                var s = _localSales[i];
                if (s == null || !string.Equals(s.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    continue;

                matchedSales.Add(s);
                sumPrice += s.UnitPriceSob;
                if (s.UnitPriceSob < minPrice) minPrice = s.UnitPriceSob;
                if (s.UnitPriceSob > maxPrice) maxPrice = s.UnitPriceSob;
            }

            if (matchedSales.Count > 0)
            {
                matchedSales.Sort((a, b) => b.SoldAtMs.CompareTo(a.SoldAtMs));
                stats.RecentSalesCount = matchedSales.Count;
                stats.AvgPrice = (int)Math.Round((double)sumPrice / matchedSales.Count);
                stats.MinPrice = minPrice;
                stats.MaxPrice = maxPrice;
                int copyCount = Math.Min(25, matchedSales.Count);
                for (int i = 0; i < copyCount; i++)
                    stats.RecentSales.Add(matchedSales[i]);
            }

            int lowestActive = int.MaxValue;
            for (int i = 0; i < _localListings.Count; i++)
            {
                var l = _localListings[i];
                if (l == null || !l.IsActive || !string.Equals(l.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (l.UnitPriceSob < lowestActive)
                    lowestActive = l.UnitPriceSob;
            }

            if (lowestActive != int.MaxValue)
                stats.ActiveLowest = lowestActive;

            return stats;
        }

        private void SyncPublicViewsFromLocal()
        {
            SyncPublicBrowseViewsFromLocal();
            SyncPrivateAccountViewsFromLocal();
        }

        private void SyncPublicBrowseViewsFromLocal()
        {
            var avgAccum = new Dictionary<string, PriceAccum>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _localSales.Count; i++)
            {
                MarketSaleRecord s = _localSales[i];
                if (s == null || string.IsNullOrWhiteSpace(s.ItemId) || s.UnitPriceSob <= 0)
                    continue;

                string key = s.ItemId.Trim().ToLowerInvariant();
                if (!avgAccum.TryGetValue(key, out PriceAccum acc))
                    acc = new PriceAccum();
                acc.Sum += s.UnitPriceSob;
                acc.Count++;
                avgAccum[key] = acc;
            }

            _itemAvgPrices.Clear();
            _itemAvgPriceMap.Clear();
            foreach (var kv in avgAccum)
            {
                int avg = (int)Math.Max(
                    1L,
                    Math.Min(
                        GlobalMarketRules.MaxUnitPriceSob,
                        (long)Math.Round((double)kv.Value.Sum / kv.Value.Count, MidpointRounding.AwayFromZero)));
                _itemAvgPrices.Add(new MarketItemAvgPrice
                {
                    ItemId = kv.Key,
                    AvgPrice = avg,
                    SalesCount = kv.Value.Count
                });
                _itemAvgPriceMap[kv.Key] = avg;
            }
            _itemAvgPrices.Sort((a, b) => string.Compare(a.ItemId, b.ItemId, StringComparison.Ordinal));

            var activePool = new List<MarketListing>(_localListings.Count);
            var catCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _localListings.Count; i++)
            {
                MarketListing l = _localListings[i];
                if (l == null || !l.IsActive)
                    continue;

                activePool.Add(l);
                string catKey = GlobalMarketRules.ToServerCategory(l.CategoryEnum);
                catCounts.TryGetValue(catKey, out int prev);
                catCounts[catKey] = prev + 1;
            }

            TotalActiveCount = activePool.Count;
            _categoryCounts.Clear();
            _categoryCounts.Add(new MarketCategoryCount { Category = "all", Count = TotalActiveCount });
            for (int i = 0; i < NonAllCategories.Length; i++)
            {
                string catKey = GlobalMarketRules.ToServerCategory(NonAllCategories[i]);
                catCounts.TryGetValue(catKey, out int cnt);
                _categoryCounts.Add(new MarketCategoryCount { Category = catKey, Count = cnt });
            }

            GlobalHotDealsCount = CountHotDeals(activePool);
            FeaturedListingResult featured = SelectFeaturedListing(activePool);
            if (featured != null && featured.Listing != null)
            {
                GlobalFeaturedListing = featured.Listing;
                GlobalFeaturedAvgPrice = GetItemAvgPrice(featured.Listing.ItemId);
            }
            else
            {
                GlobalFeaturedListing = null;
                GlobalFeaturedAvgPrice = 0;
            }

            MarketFilterQuery effectiveFilter = CloneFilter(ActiveFilter);
            _listings.Clear();
            List<MarketListing> page = FilterLocalListings(_localListings, activePool, effectiveFilter, out int totalMatching);
            _listings.AddRange(page);
            TotalMatchingCount = totalMatching;
            HasMorePages = effectiveFilter.Offset + _listings.Count < TotalMatchingCount;
        }

        private void SyncPrivateAccountViewsFromLocal()
        {
            _myListings.Clear();
            for (int i = 0; i < _localListings.Count; i++)
            {
                var l = _localListings[i];
                if (l != null && IsCurrentAccountId(l.SellerAccountId))
                    _myListings.Add(l);
            }
            _myListings.Sort((a, b) =>
            {
                int aRank = string.Equals(a.Status, "active", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
                int bRank = string.Equals(b.Status, "active", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
                int cmp = aRank.CompareTo(bRank);
                return cmp != 0 ? cmp : b.UpdatedAtMs.CompareTo(a.UpdatedAtMs);
            });

            _mailbox.Clear();
            int pending = 0;
            for (int i = 0; i < _localMailbox.Count; i++)
            {
                var m = _localMailbox[i];
                if (m == null || !IsCurrentAccountId(m.AccountId))
                    continue;
                _mailbox.Add(m);
                if (!m.IsClaimed)
                    pending++;
            }
            _mailbox.Sort((a, b) =>
            {
                int aRank = a.IsClaimed ? 1 : 0;
                int bRank = b.IsClaimed ? 1 : 0;
                int cmp = aRank.CompareTo(bRank);
                return cmp != 0 ? cmp : b.CreatedAtMs.CompareTo(a.CreatedAtMs);
            });
            PendingClaimCount = pending;

            _recentSales.Clear();
            for (int i = 0; i < _localSales.Count; i++)
            {
                var s = _localSales[i];
                if (s != null && (IsCurrentAccountId(s.SellerAccountId) || IsCurrentAccountId(s.BuyerAccountId)))
                    _recentSales.Add(s);
            }
            _recentSales.Sort((a, b) => b.SoldAtMs.CompareTo(a.SoldAtMs));
        }

        private struct PriceAccum
        {
            public long Sum;
            public int Count;
        }

        private static readonly MarketCategory[] NonAllCategories =
        {
            MarketCategory.Equipment,
            MarketCategory.Potions,
            MarketCategory.Minerals,
            MarketCategory.Gems,
            MarketCategory.Food,
            MarketCategory.Materials,
            MarketCategory.Blueprints,
            MarketCategory.Other
        };

        private int ComputeLocalSalesAvgPrice(string itemId)
        {
            long sum = 0L;
            int count = 0;
            for (int i = 0; i < _localSales.Count; i++)
            {
                MarketSaleRecord s = _localSales[i];
                if (s == null || s.UnitPriceSob <= 0 || !string.Equals(s.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    continue;
                sum += s.UnitPriceSob;
                count++;
            }

            if (count <= 0)
                return 0;

            return (int)Math.Max(
                1L,
                Math.Min(
                    GlobalMarketRules.MaxUnitPriceSob,
                    (long)Math.Round((double)sum / count, MidpointRounding.AwayFromZero)));
        }

        private List<MarketListing> FilterLocalListings(
            List<MarketListing> source,
            List<MarketListing> activePool,
            MarketFilterQuery q,
            out int totalMatching)
        {
            var matched = new List<MarketListing>();
            if (source == null || source.Count == 0)
            {
                totalMatching = 0;
                return matched;
            }

            string term = string.IsNullOrWhiteSpace(q.Search) ? string.Empty : q.Search.Trim();
            for (int i = 0; i < source.Count; i++)
            {
                MarketListing listing = source[i];
                if (listing == null)
                    continue;

                if (!q.IncludeInactive && !listing.IsActive)
                    continue;

                if (q.Category != MarketCategory.All)
                {
                    MarketCategory cat = string.IsNullOrWhiteSpace(listing.Category)
                        ? GlobalMarketRules.ClassifyItem(ItemCatalog.Get(listing.ItemId))
                        : listing.CategoryEnum;
                    if (cat != q.Category)
                        continue;
                }

                if (q.Category == MarketCategory.Equipment && q.SlotFilter != MarketEquipSlotFilter.All)
                {
                    string slotName = listing.EquipSlot;
                    if (string.IsNullOrWhiteSpace(slotName))
                    {
                        ItemDefinition def = ItemCatalog.Get(listing.ItemId);
                        if (def != null && def.EquipSlot != EquipmentSlot.None)
                            slotName = def.EquipSlot.ToString();
                    }

                    if (!GlobalMarketRules.MatchesEquipSlotFilter(slotName, q.SlotFilter))
                        continue;
                }

                if (term.Length > 0 && !MatchesLocalSearch(listing, term))
                    continue;

                if (q.HotDealsOnly)
                {
                    MarketDealEvaluation deal = EvaluateListingDeal(listing, activePool);
                    if (deal == null || deal.Signal != MarketDealSignal.HotDeal)
                        continue;
                }

                matched.Add(listing);
            }

            MarketSortMode sortMode = q.Sort;
            matched.Sort((a, b) => CompareLocalListings(a, b, sortMode));
            totalMatching = matched.Count;

            int offset = Math.Max(0, q.Offset);
            if (offset >= matched.Count)
                return new List<MarketListing>();

            int limit = q.Limit > 0 ? Math.Min(q.Limit, GlobalMarketRules.MaxPageSize) : GlobalMarketRules.DefaultPageSize;
            int count = Math.Min(limit, matched.Count - offset);
            if (offset == 0 && count >= matched.Count)
                return matched;

            return matched.GetRange(offset, count);
        }

        private static bool MatchesLocalSearch(MarketListing listing, string term)
        {
            if (ContainsOrdinalIgnoreCase(listing.ItemName, term)) return true;
            if (ContainsOrdinalIgnoreCase(listing.ItemId, term)) return true;
            if (ContainsOrdinalIgnoreCase(listing.SellerName, term)) return true;

            ItemDefinition def = ItemCatalog.Get(listing.ItemId);
            return def != null && ContainsOrdinalIgnoreCase(def.Name, term);
        }

        private static bool ContainsOrdinalIgnoreCase(string text, string value)
        {
            return !string.IsNullOrEmpty(text)
                && text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int CompareLocalListings(MarketListing a, MarketListing b, MarketSortMode sortMode)
        {
            int cmp;
            switch (sortMode)
            {
                case MarketSortMode.PriceDesc:
                    cmp = b.UnitPriceSob.CompareTo(a.UnitPriceSob);
                    if (cmp != 0) return cmp;
                    cmp = b.CreatedAtMs.CompareTo(a.CreatedAtMs);
                    if (cmp != 0) return cmp;
                    break;
                case MarketSortMode.Newest:
                    cmp = b.CreatedAtMs.CompareTo(a.CreatedAtMs);
                    if (cmp != 0) return cmp;
                    cmp = a.UnitPriceSob.CompareTo(b.UnitPriceSob);
                    if (cmp != 0) return cmp;
                    break;
                default:
                    cmp = a.UnitPriceSob.CompareTo(b.UnitPriceSob);
                    if (cmp != 0) return cmp;
                    cmp = b.CreatedAtMs.CompareTo(a.CreatedAtMs);
                    if (cmp != 0) return cmp;
                    break;
            }

            return string.Compare(a.Id ?? string.Empty, b.Id ?? string.Empty, StringComparison.Ordinal);
        }

        private static bool HasMerchantProgressData(MarketMerchantProgressDto dto)
        {
            if (dto == null)
                return false;

            return dto.serverUpdatedAtMs > 0L
                || !string.IsNullOrWhiteSpace(dto.dailyDayKeyUtc)
                || (dto.dailyMissionIds != null && dto.dailyMissionIds.Count > 0)
                || dto.totalListingsCreated > 0
                || dto.totalPurchases > 0
                || dto.totalSales > 0
                || dto.totalVolumeSob > 0L
                || dto.totalDealsSniped > 0
                || dto.bonusMissionXp > 0;
        }

        private string ResolveApiBaseUrl()
        {
            if (_api != null && !string.IsNullOrWhiteSpace(_api.BaseUrl))
                return _api.BaseUrl.Trim().TrimEnd('/');

            if (VpsAccountBackend.ActiveBackend != null &&
                !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl))
            {
                return VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl.Trim().TrimEnd('/');
            }

            string resolved = BackendEndpointConfig.ResolveApiBaseUrl();
            return string.IsNullOrWhiteSpace(resolved) ? string.Empty : resolved.Trim().TrimEnd('/');
        }

        private void ApplyMyMarketDto(MarketMyResponseDto body)
        {
            _myListings.Clear();
            if (body.listings != null)
            {
                for (int i = 0; i < body.listings.Count; i++)
                {
                    if (body.listings[i] != null)
                        _myListings.Add(body.listings[i].ToModel());
                }
            }

            _mailbox.Clear();
            int countedPending = 0;
            if (body.mailbox != null)
            {
                for (int i = 0; i < body.mailbox.Count; i++)
                {
                    if (body.mailbox[i] == null) continue;
                    var model = body.mailbox[i].ToModel();
                    _mailbox.Add(model);
                    if (!model.IsClaimed) countedPending++;
                }
            }

            _recentSales.Clear();
            if (body.recentSales != null)
            {
                for (int i = 0; i < body.recentSales.Count; i++)
                {
                    if (body.recentSales[i] != null)
                        _recentSales.Add(body.recentSales[i].ToModel());
                }
            }

            PendingClaimCount = body.pendingClaimCount > 0 ? body.pendingClaimCount : countedPending;

            if (HasMerchantProgressData(body.merchantProgress))
            {
                long nowMs = NowUnixMs();
                GlobalMarketGamification.ApplyServerSnapshot(
                    EnsureMerchantStateInstance(nowMs),
                    body.merchantProgress.ToModel(),
                    nowMs);
                SaveMerchantState();
                OnMerchantProgressChanged?.Invoke();
                return;
            }

            if (SyncMerchantFromHistory())
                OnMerchantProgressChanged?.Invoke();
        }

        // =========================================================================
        // HELPERS DE INVENTARIO, MOEDA E CONTEXTO DE CONTA
        // =========================================================================

        private void ApplySingleClaim(MarketMailboxItem claim, out bool sentToOverflow, out int sobAwarded, out int itemUnits)
        {
            sentToOverflow = false;
            sobAwarded = 0;
            itemUnits = 0;

            if (claim == null || _session?.Inventory == null)
                return;

            if (claim.KindEnum == MarketMailboxKind.Proceeds || claim.SobAmount > 0)
            {
                long nextGold = (long)_session.Inventory.Gold + Math.Max(0, claim.SobAmount);
                _session.Inventory.Gold = nextGold > int.MaxValue ? int.MaxValue : (int)nextGold;
                sobAwarded = Math.Max(0, claim.SobAmount);
            }

            if ((claim.KindEnum == MarketMailboxKind.ItemReturn || claim.KindEnum == MarketMailboxKind.PurchaseOverflow) &&
                !string.IsNullOrEmpty(claim.ItemId) && claim.Quantity > 0)
            {
                DeliverItemToSession(claim.ItemId, claim.Quantity, claim.QualityEnum, out sentToOverflow);
                itemUnits = claim.Quantity;
            }
        }

        private string FormatSingleClaimMessage(MarketMailboxItem claim, bool sentToOverflow, int sobAwarded, int itemUnits)
        {
            if (sentToOverflow)
            {
                return GlobalMarketLocalization.T(
                    "market.err.bag_full_mailbox",
                    "Mochila cheia. Item mantido no correio do mercado.",
                    "Bag is full. Item kept in market mailbox.");
            }

            if (sobAwarded > 0 && itemUnits <= 0)
            {
                return GlobalMarketLocalization.Format(
                    "market.msg.claimed_sob",
                    "Resgatado: +{0:N0} SOB.",
                    "Claimed +{0:N0} SOB.",
                    sobAwarded);
            }

            string name = claim != null && !string.IsNullOrEmpty(claim.ItemName)
                ? claim.ItemName
                : (claim != null ? claim.ItemId : string.Empty);

            return GlobalMarketLocalization.Format(
                "market.msg.claimed_item",
                "Resgatado: {0} x{1:N0}.",
                "Claimed {0} x{1:N0}.",
                name, itemUnits);
        }

        private bool DeliverItemToSession(string itemId, int quantity, ItemQuality quality, out bool sentToOverflow)
        {
            sentToOverflow = false;
            if (_session?.Inventory == null || string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return false;

            if (TryGetDualResourceType(itemId, out PlanetResourceType resType) && _session.ResourceMine != null)
            {
                int prevOverflow = _session.Inventory.OverflowMailbox != null ? _session.Inventory.OverflowMailbox.Count : 0;
                _session.ResourceMine.AddResource(resType, quantity, _session.Inventory);
                int newOverflow = _session.Inventory.OverflowMailbox != null ? _session.Inventory.OverflowMailbox.Count : 0;
                sentToOverflow = newOverflow > prevOverflow;
                return true;
            }

            AddItemWithOverflowFallback(_session.Inventory, itemId, quantity, quality, out sentToOverflow);
            return true;
        }

        private static void AddItemWithOverflowFallback(
            InventorySystem inv,
            string itemId,
            int quantity,
            ItemQuality quality,
            out bool sentToOverflow)
        {
            sentToOverflow = false;
            if (inv == null || string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return;

            if (inv.TryAddItemWithReason(itemId, quantity, out _, quality))
                return;

            if (inv.OverflowMailbox == null)
                inv.OverflowMailbox = new List<ItemStack>();

            inv.OverflowMailbox.Add(new ItemStack
            {
                ItemId = itemId,
                Quality = quality,
                Quantity = quantity
            });
            sentToOverflow = true;
        }

        private static bool TryGetDualResourceType(string itemId, out PlanetResourceType type)
        {
            if (GlobalMarketRules.IsDualStorageResourceId(itemId))
            {
                if (string.Equals(itemId, "res_metals", StringComparison.OrdinalIgnoreCase))
                {
                    type = PlanetResourceType.Metals;
                    return true;
                }
                if (string.Equals(itemId, "res_organic", StringComparison.OrdinalIgnoreCase))
                {
                    type = PlanetResourceType.OrganicMatter;
                    return true;
                }
                if (string.Equals(itemId, "res_minerals", StringComparison.OrdinalIgnoreCase))
                {
                    type = PlanetResourceType.Minerals;
                    return true;
                }
            }

            type = PlanetResourceType.Metals;
            return false;
        }

        private static void SetResourceAmountDirect(ResourceMineSystem mine, PlanetResourceType type, int amount)
        {
            if (mine == null) return;
            int clamped = Math.Max(0, amount);
            switch (type)
            {
                case PlanetResourceType.Metals: mine.Metals = clamped; break;
                case PlanetResourceType.OrganicMatter: mine.OrganicMatter = clamped; break;
                case PlanetResourceType.Minerals: mine.Minerals = clamped; break;
            }
        }

        private MarketListing FindLocalListing(string listingId)
        {
            for (int i = 0; i < _localListings.Count; i++)
            {
                if (_localListings[i] != null && string.Equals(_localListings[i].Id, listingId, StringComparison.Ordinal))
                    return _localListings[i];
            }
            return null;
        }

        private int CountLocalActiveListingsForCurrentAccount()
        {
            int count = 0;
            for (int i = 0; i < _localListings.Count; i++)
            {
                var l = _localListings[i];
                if (l != null && l.IsActive && IsCurrentAccountId(l.SellerAccountId))
                    count++;
            }
            return count;
        }

        private bool IsCurrentAccountId(string candidateAccountId)
        {
            if (string.IsNullOrWhiteSpace(candidateAccountId))
                return false;

            string actor = ResolveLocalActorAccountId();
            if (string.Equals(candidateAccountId.Trim(), actor, StringComparison.OrdinalIgnoreCase))
                return true;

            if (VpsAccountBackend.ActiveBackend != null &&
                !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId) &&
                string.Equals(candidateAccountId.Trim(), VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private string CurrentAccountId
        {
            get
            {
                if (_customAccountIdProvider == null &&
                    IsOnlineMode &&
                    VpsAccountBackend.ActiveBackend != null &&
                    !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId))
                {
                    return VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId.Trim();
                }

                return ResolveLocalActorAccountId();
            }
        }

        private string ResolveLocalActorAccountId()
        {
            string key = ResolveEffectiveAccountKey();
            return string.IsNullOrEmpty(key) ? LocalSoloSellerId : key;
        }

        private string ResolveTokenRaw()
        {
            if (_customTokenProvider != null)
                return _customTokenProvider();

            return VpsAccountBackend.ActiveBackend != null
                ? VpsAccountBackend.ActiveBackend.ActivePlayToken
                : null;
        }

        private string ResolveAmbientAccountKey()
        {
            if (_customAccountIdProvider != null)
            {
                string custom = NormalizeAccountContextKey(_customAccountIdProvider());
                if (!string.IsNullOrEmpty(custom))
                    return custom;
            }

            string global = NormalizeAccountContextKey(OnlineSocialService.ResolveGlobalActiveAccountIdentity());
            if (!string.IsNullOrEmpty(global))
                return global;

            if (_session != null && !string.IsNullOrWhiteSpace(_session.ActiveAccountId))
            {
                string fromSession = NormalizeAccountContextKey(_session.ActiveAccountId);
                if (!string.IsNullOrEmpty(fromSession))
                    return fromSession;
            }

            return string.Empty;
        }

        private string ResolveEffectiveAccountKey()
        {
            string ambient = ResolveAmbientAccountKey();
            return !string.IsNullOrEmpty(ambient) ? ambient : (_activeAccountContextKey ?? string.Empty);
        }

        private void EnsureAccountContextCurrent()
        {
            string ambient = ResolveAmbientAccountKey();
            if (!_accountContextInitialized)
            {
                _accountContextInitialized = true;
                _activeAccountContextKey = ambient;
                LoadMerchantState();
                return;
            }

            if (!string.Equals(ambient, _activeAccountContextKey, StringComparison.Ordinal))
            {
                ResetForAccountContext(ambient);
                return;
            }

            if (!_merchantStateLoaded ||
                (ShouldUsePlayerPrefs && !_merchantStateLoadedFromPrefs && !string.IsNullOrEmpty(BuildScopedMerchantStatePrefsKey(ambient))))
            {
                LoadMerchantState();
            }
        }

        private void ResetForAccountContext(string normalizedAccountKey)
        {
            if (_inContextSwitch)
                return;

            _inContextSwitch = true;
            try
            {
                _activeAccountContextKey = normalizedAccountKey ?? string.Empty;
                _localSeeded = false;
                IsOnlineMode = false;
                IsPublicReadOnline = false;
                PendingClaimCount = 0;
                TotalMatchingCount = 0;
                TotalActiveCount = 0;
                HasMorePages = false;
                GlobalHotDealsCount = 0;
                GlobalFeaturedListing = null;
                GlobalFeaturedAvgPrice = 0;

                _listings.Clear();
                _myListings.Clear();
                _mailbox.Clear();
                _recentSales.Clear();
                _categoryCounts.Clear();
                _itemAvgPrices.Clear();
                _itemAvgPriceMap.Clear();
                _localListings.Clear();
                _localMailbox.Clear();
                _localSales.Clear();
                _localNextListingSeq = 1;
                _localNextSaleSeq = 1;
                _localNextMailSeq = 1;

                LoadMerchantState();

                if (string.IsNullOrEmpty(ResolveTokenRaw()))
                {
                    EnsureLocalFallbackInitialized();
                    SyncPublicViewsFromLocal();
                    SyncMerchantFromHistory();
                }
            }
            finally
            {
                _inContextSwitch = false;
            }

            OnMerchantProgressChanged?.Invoke();
            OnMarketUpdated?.Invoke();
        }

        private MerchantProgressState EnsureMerchantStateInstance(long nowMs)
        {
            if (_merchantState == null)
                _merchantState = new MerchantProgressState();
            _merchantState.EnsureNormalized();
            GlobalMarketGamification.EnsureDailyMissions(_merchantState, nowMs);
            return _merchantState;
        }

        private void LoadMerchantState()
        {
            _merchantState = new MerchantProgressState();
            _merchantStateLoaded = true;
            _merchantStateLoadedFromPrefs = false;

            if (ShouldUsePlayerPrefs)
            {
                string effectiveAccount = ResolveEffectiveAccountKey();
                string scopedKey = BuildScopedMerchantStatePrefsKey(effectiveAccount);
                if (!string.IsNullOrEmpty(scopedKey))
                {
                    _merchantStateLoadedFromPrefs = true;
                    string raw = PlayerPrefs.GetString(scopedKey, string.Empty);
                    if (!string.IsNullOrEmpty(raw))
                    {
                        try
                        {
                            MerchantProgressState loaded = JsonUtility.FromJson<MerchantProgressState>(raw);
                            if (loaded != null)
                                _merchantState = loaded;
                        }
                        catch
                        {
                            _merchantState = new MerchantProgressState();
                        }
                    }
                }
            }

            EnsureMerchantStateInstance(NowUnixMs());
        }

        private void SaveMerchantState()
        {
            if (_merchantState == null)
                return;

            _merchantState.EnsureNormalized();
            if (!ShouldUsePlayerPrefs)
                return;

            string effectiveAccount = ResolveEffectiveAccountKey();
            string scopedKey = BuildScopedMerchantStatePrefsKey(effectiveAccount);
            if (string.IsNullOrEmpty(scopedKey))
                return;

            try
            {
                PlayerPrefs.SetString(scopedKey, JsonUtility.ToJson(_merchantState));
                PlayerPrefs.Save();
                _merchantStateLoadedFromPrefs = true;
            }
            catch
            {
                // Ignora falhas de persistencia em ambientes restritos.
            }
        }

        private bool SyncMerchantFromHistory()
        {
            long nowMs = NowUnixMs();
            MerchantProgressState state = EnsureMerchantStateInstance(nowMs);
            if (state.ServerSynced)
                return false;

            int listingsBefore = state.TotalListingsCreated;
            int purchasesBefore = state.TotalPurchases;
            int salesBefore = state.TotalSales;
            long volumeBefore = state.TotalVolumeSob;
            int dealsBefore = state.TotalDealsSniped;
            int streakBefore = state.StreakDays;
            string lastTradeBefore = state.LastTradeDayKeyUtc ?? string.Empty;
            int countedListingsBefore = state.CountedListingIds != null ? state.CountedListingIds.Count : 0;
            int countedSalesBefore = state.CountedSaleIds != null ? state.CountedSaleIds.Count : 0;
            string dayBefore = state.DailyDayKeyUtc ?? string.Empty;
            int dailySumBefore = SumDailyProgress(state);
            long lastSaleAtBefore = state.LastCountedSaleAtMs;
            long lastListingAtBefore = state.LastCountedListingAtMs;
            bool serverSyncedBefore = state.ServerSynced;
            long serverUpdatedBefore = state.ServerUpdatedAtMs;

            GlobalMarketGamification.SyncFromHistory(state, _myListings, _recentSales, CurrentAccountId, nowMs);

            bool changed =
                listingsBefore != state.TotalListingsCreated ||
                purchasesBefore != state.TotalPurchases ||
                salesBefore != state.TotalSales ||
                volumeBefore != state.TotalVolumeSob ||
                dealsBefore != state.TotalDealsSniped ||
                streakBefore != state.StreakDays ||
                !string.Equals(lastTradeBefore, state.LastTradeDayKeyUtc ?? string.Empty, StringComparison.Ordinal) ||
                countedListingsBefore != (state.CountedListingIds != null ? state.CountedListingIds.Count : 0) ||
                countedSalesBefore != (state.CountedSaleIds != null ? state.CountedSaleIds.Count : 0) ||
                !string.Equals(dayBefore, state.DailyDayKeyUtc ?? string.Empty, StringComparison.Ordinal) ||
                dailySumBefore != SumDailyProgress(state) ||
                lastSaleAtBefore != state.LastCountedSaleAtMs ||
                lastListingAtBefore != state.LastCountedListingAtMs ||
                serverSyncedBefore != state.ServerSynced ||
                serverUpdatedBefore != state.ServerUpdatedAtMs;

            if (changed)
                SaveMerchantState();

            return changed;
        }

        private static int SumDailyProgress(MerchantProgressState state)
        {
            if (state?.DailyMissionProgress == null)
                return 0;

            int total = 0;
            for (int i = 0; i < state.DailyMissionProgress.Count; i++)
                total += state.DailyMissionProgress[i];
            return total;
        }

        private string ResolveHeroName()
        {
            if (_session?.Journey != null && !string.IsNullOrWhiteSpace(_session.Journey.HeroName))
                return _session.Journey.HeroName.Trim();

            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 &&
                !string.IsNullOrWhiteSpace(_session.PlayerSquad[0]?.Name))
            {
                return _session.PlayerSquad[0].Name.Trim();
            }

            return "Explorador";
        }

        private static bool IsLocalListingId(string id) =>
            !string.IsNullOrEmpty(id) && id.StartsWith(LocalListingPrefix, StringComparison.OrdinalIgnoreCase);

        private string NextLocalListingId() => NextLocalId(LocalListingPrefix, ref _localNextListingSeq);
        private string NextLocalSaleId() => NextLocalId("local_mks_", ref _localNextSaleSeq);
        private string NextLocalMailId() => NextLocalId("local_mkm_", ref _localNextMailSeq);

        private string NextLocalId(string prefix)
        {
            return NextLocalId(prefix, ref _localNextMailSeq);
        }

        private static string NextLocalId(string prefix, ref long seq)
        {
            long id = seq++;
            return $"{prefix}{id}_{NowUnixMs()}";
        }

        private static long NowUnixMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private static MarketFilterQuery CloneFilter(MarketFilterQuery source)
        {
            if (source == null)
            {
                return new MarketFilterQuery
                {
                    Limit = GlobalMarketRules.DefaultPageSize
                };
            }

            int rawLimit = source.Limit > 0 ? source.Limit : GlobalMarketRules.DefaultPageSize;
            int clampedLimit = Math.Max(1, Math.Min(GlobalMarketRules.MaxPageSize, rawLimit));

            return new MarketFilterQuery
            {
                Category = source.Category,
                SlotFilter = source.SlotFilter,
                Search = source.Search ?? string.Empty,
                Sort = source.Sort,
                Limit = clampedLimit,
                Offset = Math.Max(0, source.Offset),
                IncludeInactive = source.IncludeInactive,
                HotDealsOnly = source.HotDealsOnly
            };
        }

        private void BeginRequest()
        {
            _inFlightCount++;
        }

        private void EndRequest()
        {
            if (_inFlightCount > 0)
                _inFlightCount--;
        }

        private void Fail(string localizationKey, Action<bool, string> done)
        {
            string msg = GlobalMarketLocalization.T(localizationKey);
            EmitToast(msg, true);
            done?.Invoke(false, msg);
        }

        private void EmitToast(string message, bool isError)
        {
            if (!string.IsNullOrEmpty(message))
                OnStatusToast?.Invoke(message, isError);
        }

        private static string MapServerError(int status, string code, string reason, string serverMessage)
        {
            if (status == 401)
                return GlobalMarketLocalization.T("market.err.auth_required");
            if (status == 429)
                return GlobalMarketLocalization.T("market.err.rate_limited");

            if (!string.IsNullOrEmpty(code))
            {
                switch (code.Trim().ToLowerInvariant())
                {
                    case "invalid_item_id":
                        return GlobalMarketLocalization.T("market.err.invalid_item");
                    case "item_protected":
                        return string.Equals(reason, "backpack_bound", StringComparison.OrdinalIgnoreCase)
                            ? GlobalMarketLocalization.T("market.err.backpack_bound")
                            : GlobalMarketLocalization.T("market.err.historical_or_pet");
                    case "invalid_quantity":
                        return GlobalMarketLocalization.T("market.err.invalid_quantity");
                    case "invalid_price":
                        return GlobalMarketLocalization.T("market.err.invalid_price");
                    case "listing_limit_reached":
                        return GlobalMarketLocalization.T("market.err.listing_limit");
                    case "listing_not_found":
                        return GlobalMarketLocalization.T("market.err.listing_not_found");
                    case "listing_not_active":
                        return GlobalMarketLocalization.T("market.err.listing_not_active");
                    case "cannot_buy_own_listing":
                        return GlobalMarketLocalization.T("market.err.cannot_buy_own");
                    case "insufficient_quantity":
                        return GlobalMarketLocalization.T("market.err.insufficient_quantity");
                    case "not_owner":
                        return GlobalMarketLocalization.T("market.err.not_owner");
                    case "already_claimed":
                        return GlobalMarketLocalization.T("market.err.already_claimed");
                    case "invalid_session":
                        return GlobalMarketLocalization.T("market.err.auth_required");
                    case "rate_limited":
                        return GlobalMarketLocalization.T("market.err.rate_limited");
                    case "invalid_category":
                        return GlobalMarketLocalization.T("market.err.invalid_category");
                    case "invalid_slot":
                        return GlobalMarketLocalization.T("market.err.invalid_slot");
                    case "invalid_account":
                        return GlobalMarketLocalization.T("market.err.invalid_account");
                    case "invalid_payload":
                        return GlobalMarketLocalization.T("market.err.invalid_payload");
                    case "invalid_quality":
                        return GlobalMarketLocalization.T("market.err.invalid_quality");
                    case "mail_not_found":
                        return GlobalMarketLocalization.T("market.err.mail_not_found");
                    case "too_large":
                        return GlobalMarketLocalization.T("market.err.too_large");
                    case "invalid_json":
                        return GlobalMarketLocalization.T("market.err.invalid_json");
                    case "invalid_id":
                        return GlobalMarketLocalization.T("market.err.invalid_id");
                    case "not_found":
                        return GlobalMarketLocalization.T("market.err.not_found");
                    case "invalid_action":
                        return GlobalMarketLocalization.T("market.err.invalid_action");
                    case "invalid_mission":
                        return GlobalMarketLocalization.T("market.err.invalid_mission");
                    case "mission_not_completed":
                        return GlobalMarketLocalization.T("market.err.mission_not_completed");
                }
            }

            if (!string.IsNullOrWhiteSpace(serverMessage))
                return serverMessage.Trim();

            return GlobalMarketLocalization.T("market.err.generic");
        }
    }
}
