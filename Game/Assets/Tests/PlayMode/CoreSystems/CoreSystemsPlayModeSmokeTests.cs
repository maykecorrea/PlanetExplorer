using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Market;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.PvP;
using PlanetDiscover.Presentation.Mounts;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetDiscover.Tests.CoreSystems.PlayMode
{
    /// <summary>
    /// Isolated PlayMode smoke tests for Global Market local catalog and extended rules,
    /// Mount catalog models/audio resources, Frontier planet surface specs, and PvP WebSocket
    /// offline fallback/dispose safety.
    /// </summary>
    public sealed class CoreSystemsPlayModeSmokeTests
    {
        private sealed class OfflineStubTransport : IVpsHttpTransport
        {
            public VpsHttpResponse SendBlocking(VpsHttpRequest request, int timeoutSeconds)
            {
                return new VpsHttpResponse
                {
                    Status = 0,
                    Body = string.Empty,
                    Error = "offline_test_stub"
                };
            }

            public void SendAsync(VpsHttpRequest request, int timeoutSeconds, Action<VpsHttpResponse> onDone)
            {
                onDone?.Invoke(SendBlocking(request, timeoutSeconds));
            }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator GlobalMarketService_LocalCatalogAndExtendedRules_InitializeWithoutExceptions()
        {
            string accountKey = "playmode_smoke_" + Guid.NewGuid().ToString("N");
            var transport = new OfflineStubTransport();
            var api = new GlobalMarketApiClient("http://127.0.0.1:1", transport, () => string.Empty);
            var service = new GlobalMarketService(api, () => string.Empty, () => accountKey, blockingForTests: true);

            try
            {
                service.Configure(null, transport, blockingForTests: true);
                yield return null;

                Assert.IsFalse(service.IsOnlineMode, "Service must stay offline without a session token.");
                Assert.IsFalse(service.IsPublicReadOnline, "Public read must fall back offline with stub transport.");
                Assert.IsNotNull(service.Listings);
                Assert.GreaterOrEqual(service.Listings.Count, 26, "Local starter catalog should seed 26 listings.");
                Assert.IsNotNull(service.RecentSales);
                Assert.GreaterOrEqual(service.RecentSales.Count, 6, "Local starter catalog should seed 6 sales.");
                Assert.GreaterOrEqual(service.TotalActiveCount, 26, "Active listing count should match seeded listings.");

                bool auctionsDone = false;
                bool ordersDone = false;
                service.RefreshAuctions(done: ok => auctionsDone = ok);
                service.RefreshBuyOrders(done: ok => ordersDone = ok);
                yield return null;

                Assert.IsTrue(auctionsDone, "RefreshAuctions should succeed via local fallback when offline.");
                Assert.IsTrue(ordersDone, "RefreshBuyOrders should succeed via local fallback when offline.");
                Assert.IsNotNull(service.Auctions);
                Assert.IsNotNull(service.BuyOrders);

                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var auction = new MarketAuction
                {
                    Id = "auc_smoke",
                    SellerAccountId = "seller_a",
                    StartingBidSob = 100,
                    MinIncrementSob = 25,
                    BuyoutPriceSob = 500,
                    BidCount = 0,
                    Status = "active",
                    EndsAtUnixMs = nowMs + 3600000L
                };

                Assert.AreEqual(100, GlobalMarketExtendedRules.ComputeMinNextBid(auction));
                Assert.IsTrue(GlobalMarketExtendedRules.CanBidOnAuction(auction, "bidder_b", 100, nowMs, out string bidErr), bidErr);
                Assert.IsFalse(GlobalMarketExtendedRules.CanBidOnAuction(auction, "seller_a", 100, nowMs, out string selfBidErr));
                Assert.AreEqual("market.err.own_auction", selfBidErr);
                Assert.IsTrue(GlobalMarketExtendedRules.CanBuyoutAuction(auction, "bidder_b", nowMs, out string buyoutErr), buyoutErr);
                Assert.IsTrue(GlobalMarketExtendedRules.CanCancelAuction(auction, "seller_a", out string cancelErr), cancelErr);

                Assert.AreEqual(500L, GlobalMarketExtendedRules.ComputeBuyOrderEscrow(10, 50));
                GlobalMarketExtendedRules.ComputeOrderFillSettlement(4, 100, out int grossSob, out int feeSob, out int netSob);
                Assert.AreEqual(400, grossSob);
                Assert.AreEqual(20, feeSob);
                Assert.AreEqual(380, netSob);

                var order = new MarketBuyOrder
                {
                    Id = "mbo_smoke",
                    BuyerAccountId = "buyer_a",
                    Quantity = 5,
                    RemainingQty = 5,
                    UnitOfferSob = 40,
                    Status = "active",
                    ExpiresAtUnixMs = nowMs + 3600000L
                };
                Assert.IsTrue(GlobalMarketExtendedRules.CanFulfillBuyOrder(order, "seller_b", 2, nowMs, out string fulfillErr), fulfillErr);
            }
            finally
            {
                GlobalMarketService.ClearLocalStateForAccount(accountKey);
            }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator MountCatalog_AllFourteenMountsAndAudioResources_LoadInPlayMode()
        {
            Assert.IsNotNull(MountCatalog.All);
            Assert.AreEqual(24, MountCatalog.All.Count, "Expected exactly 24 mount definitions.");
            Assert.AreEqual(16, MountAudioCatalog.AllClipPaths.Count, "Expected exactly 16 mount audio clip paths.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < MountCatalog.All.Count; i++)
            {
                MountDefinition def = MountCatalog.All[i];
                Assert.IsNotNull(def, "Mount definition at index " + i + " must not be null.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.Id), "Mount Id must not be empty.");
                Assert.IsTrue(seenIds.Add(def.Id), "Duplicate mount Id: " + def.Id);
                Assert.Greater(def.GroundSpeedMetersPerSec, 0f, def.Id + " ground speed");
                Assert.Greater(def.FlightSpeedMetersPerSec, 0f, def.Id + " flight speed");
                Assert.Greater(def.FlightAltitudeMeters, 0f, def.Id + " flight altitude");
                Assert.Greater(def.TransitionSeconds, 0f, def.Id + " transition seconds");

                Assert.IsFalse(string.IsNullOrWhiteSpace(def.ModelResourcePath), def.Id + " model path");
                GameObject model = Resources.Load<GameObject>(def.ModelResourcePath);
                Assert.IsNotNull(model, "Missing mount model resource: " + def.ModelResourcePath);

                Assert.IsFalse(string.IsNullOrWhiteSpace(def.IconResourcePath), def.Id + " icon path");
                Texture2D icon = Resources.Load<Texture2D>(def.IconResourcePath);
                Assert.IsNotNull(icon, "Missing mount icon resource: " + def.IconResourcePath);

                Assert.IsTrue(MountAudioCatalog.TryGetProfile(def.Id, out MountAudioProfile profile), "Missing audio profile for " + def.Id);
                Assert.IsNotNull(profile, "Audio profile null for " + def.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(profile.SignatureResourcePath), def.Id + " signature SFX path");
                Assert.IsFalse(string.IsNullOrWhiteSpace(profile.LoopResourcePath), def.Id + " loop SFX path");

                if ((i % 4) == 3)
                    yield return null;
            }

            for (int i = 0; i < MountAudioCatalog.AllClipPaths.Count; i++)
            {
                string clipPath = MountAudioCatalog.AllClipPaths[i];
                Assert.IsFalse(string.IsNullOrWhiteSpace(clipPath), "Mount audio clip path at index " + i);
                AudioClip clip = Resources.Load<AudioClip>(clipPath);
                Assert.IsNotNull(clip, "Missing mount audio clip resource: " + clipPath);
            }

            yield return Resources.UnloadUnusedAssets();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator FrontierPlanetSurfaceCatalog_AllElevenSpecs_HaveValidSurfaceConfigurations()
        {
            Assert.AreEqual(11, FrontierPlanetSurfaceCatalog.FrontierPlanetCount, "Expected FrontierPlanetCount == 11.");
            Assert.IsNotNull(FrontierPlanetSurfaceCatalog.AllSpecs);
            Assert.AreEqual(11, FrontierPlanetSurfaceCatalog.AllSpecs.Count, "Expected 11 frontier planet surface specs.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < FrontierPlanetSurfaceCatalog.AllSpecs.Count; i++)
            {
                FrontierPlanetSurfaceSpec spec = FrontierPlanetSurfaceCatalog.AllSpecs[i];
                Assert.IsNotNull(spec, "Frontier spec at index " + i + " must not be null.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.PlanetId), "PlanetId must not be empty.");
                Assert.IsTrue(seenIds.Add(spec.PlanetId), "Duplicate PlanetId: " + spec.PlanetId);
                Assert.IsTrue(FrontierPlanetSurfaceCatalog.IsFrontierSurfacePlanet(spec.PlanetId), spec.PlanetId);
                Assert.IsTrue(FrontierPlanetSurfaceCatalog.TryGetSpec(spec.PlanetId, out FrontierPlanetSurfaceSpec fetched), spec.PlanetId);
                Assert.AreSame(spec, fetched, spec.PlanetId);

                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.DisplayName), spec.PlanetId + " DisplayName");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.AltarTitlePt), spec.PlanetId + " AltarTitlePt");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.AltarTitleEn), spec.PlanetId + " AltarTitleEn");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.BossCreepId), spec.PlanetId + " BossCreepId");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.BossTitle), spec.PlanetId + " BossTitle");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.RelicRewardTag), spec.PlanetId + " RelicRewardTag");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.PrimaryGeneralId), spec.PlanetId + " PrimaryGeneralId");
                Assert.IsNotNull(spec.SecondaryGeneralId, spec.PlanetId + " SecondaryGeneralId");

                Assert.Greater(spec.MinLevel, 0, spec.PlanetId + " MinLevel");
                Assert.Greater(spec.DangerTier, 0, spec.PlanetId + " DangerTier");
                Assert.Greater(spec.RadiusMeters, 0f, spec.PlanetId + " RadiusMeters");
                Assert.Greater(spec.HeightAmplitude, 0f, spec.PlanetId + " HeightAmplitude");
                Assert.Greater(spec.TerrainNoiseFreq, 0f, spec.PlanetId + " TerrainNoiseFreq");
                Assert.Greater(spec.SunIntensity, 0f, spec.PlanetId + " SunIntensity");
                Assert.GreaterOrEqual(spec.FogDensity, 0f, spec.PlanetId + " FogDensity");

                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.GetLocalizedTitle(GameLanguage.EN)), spec.PlanetId + " EN title");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.GetLocalizedTitle(GameLanguage.BR)), spec.PlanetId + " BR title");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.GetLocalizedPrompt(GameLanguage.EN)), spec.PlanetId + " EN prompt");

                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.OrbitalPropModelPath), spec.PlanetId + " OrbitalPropModelPath");
                Assert.IsNotNull(Resources.Load<GameObject>(spec.OrbitalPropModelPath), spec.PlanetId + " missing orbital model: " + spec.OrbitalPropModelPath);

                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.BossModelFallbackPath), spec.PlanetId + " BossModelFallbackPath");
                Assert.IsNotNull(Resources.Load<GameObject>(spec.BossModelFallbackPath), spec.PlanetId + " missing boss model: " + spec.BossModelFallbackPath);

                Assert.IsNotNull(spec.SurfacePropPaths, spec.PlanetId + " SurfacePropPaths");
                Assert.Greater(spec.SurfacePropPaths.Length, 0, spec.PlanetId + " must declare surface props.");
                for (int p = 0; p < spec.SurfacePropPaths.Length; p++)
                {
                    string propPath = spec.SurfacePropPaths[p];
                    Assert.IsFalse(string.IsNullOrWhiteSpace(propPath), spec.PlanetId + " empty surface prop path at " + p);
                    Assert.IsNotNull(Resources.Load<GameObject>(propPath), spec.PlanetId + " missing surface prop: " + propPath);
                }

                if ((i % 3) == 2)
                    yield return null;
            }

            yield return Resources.UnloadUnusedAssets();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator PvPWebSocketClient_FallbackStateAndDispose_SafeInPlayMode()
        {
            var client = new PvPWebSocketClient();
            try
            {
                Assert.IsFalse(client.IsConnected);
                Assert.IsFalse(client.IsConnecting);
                Assert.IsFalse(client.IsRunning);
                Assert.IsFalse(client.AuthRejected);
                Assert.IsTrue(client.ShouldPollFallback, "Disconnected client must enable HTTP polling fallback.");
                Assert.AreEqual(0, client.ConsecutiveFailures);
                Assert.AreEqual(0, client.LastSeq);

                Assert.AreEqual(PvPWebSocketClient.MinReconnectBackoffSeconds, PvPWebSocketClient.ComputeBackoffSeconds(1));
                Assert.AreEqual(PvPWebSocketClient.MaxReconnectBackoffSeconds, PvPWebSocketClient.ComputeBackoffSeconds(20));

                // Invalid URL guarantees no background socket or network connection is opened.
                client.Connect("invalid-url", string.Empty);
                Assert.IsFalse(client.IsConnected);
                Assert.IsFalse(client.IsRunning);
                Assert.IsTrue(client.ShouldPollFallback);
                Assert.IsFalse(string.IsNullOrEmpty(client.LastError), "Invalid URL should record LastError.");

                Assert.IsFalse(client.Subscribe("match_smoke", "player_smoke", 3));
                Assert.AreEqual(3, client.LastSeq);
                Assert.IsFalse(client.SendAction("match_smoke", "player_smoke", "attack", "{}"));
                Assert.IsFalse(client.SendPing());
                Assert.IsFalse(client.Unsubscribe("match_smoke"));
                Assert.AreEqual(0, client.LastSeq);

                client.UpdateAuthToken("   ");
                client.Tick(PvPRealtimeProtocol.FallbackPollIntervalSeconds + 0.05f);
                yield return null;

                Assert.IsTrue(client.ShouldPollFallback);
                Assert.IsFalse(client.IsConnected);

                client.Disconnect();
                client.Tick(0.1f);
                client.Dispose();

                // Post-dispose calls must remain safe no-ops.
                client.Tick(0.1f);
                client.Connect("invalid-url", string.Empty);
                Assert.IsFalse(client.Subscribe("match_smoke", "player_smoke", 1));
                Assert.IsFalse(client.SendPing());
                client.Dispose();
            }
            finally
            {
                client.Dispose();
            }
        }
    }
}
