using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes de fechamento das pendencias de persistencia, reset de nova campanha,
    /// sincronizacao HTTP offline-safe de habitats/altares e visibilidade publica
    /// de helpers de VFX usados por EditMode.
    /// </summary>
    public sealed class PendingClosurePersistenceAndSyncTests
    {
        private sealed class FakeVpsTransport : IVpsHttpTransport
        {
            public readonly List<VpsHttpRequest> Requests = new List<VpsHttpRequest>();
            public Func<VpsHttpRequest, VpsHttpResponse> Responder;
            public bool ThrowOnSend;
            public bool CompleteAsyncSynchronously = true;

            public VpsHttpResponse SendBlocking(VpsHttpRequest request, int timeoutSeconds)
            {
                Requests.Add(request);
                if (ThrowOnSend)
                    throw new InvalidOperationException("Simulated network failure");
                return Responder != null ? Responder(request) : new VpsHttpResponse { Status = 0, Body = null };
            }

            public void SendAsync(VpsHttpRequest request, int timeoutSeconds, Action<VpsHttpResponse> onDone)
            {
                Requests.Add(request);
                if (ThrowOnSend)
                    throw new InvalidOperationException("Simulated async network failure");
                var response = Responder != null ? Responder(request) : new VpsHttpResponse { Status = 0, Body = null };
                if (CompleteAsyncSynchronously)
                    onDone?.Invoke(response);
            }
        }

        private static string CreateTempSaveDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "pd_pending_closure_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void CleanupTempDir(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            try
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            }
            catch
            {
                // Ignora falha de limpeza em diretorio temporario.
            }
        }

        private static void SeedDirtyCampaignState(GameSession session)
        {
            session.HabitatDiscovery.TryDiscoverHabitat("hab_khar_dun_oasis", out _);
            session.HabitatDiscovery.TryMarkShrineRead("shrine_vael_mora_01", out _);
            session.HabitatDiscovery.TryDiscoverSurfaceHabitat("vael_mora", "CrystalOasis", out _);

            session.SpaceBounties.EnsureInitialized();
            session.SpaceBounties.SeedDayKey = 20261225;
            session.SpaceBounties.ChapterOrder = 8;
            session.SpaceBounties.TotalBountiesCompleted = 4;
            session.SpaceBounties.TotalSovereignsEarned = 1450;
            session.SpaceBounties.CompletedBountyIds.Add("bounty_20261225_ch8_corsair_hunt_0");
            session.SpaceBounties.ExpiredBountyIds.Add("bounty_20261225_ch8_convoy_intercept_2");
            session.SpaceBounties.AvailableBounties.Add(new SpaceBountyContract
            {
                BountyId = "bounty_20261225_ch8_anomaly_scan_3",
                Kind = SpaceBountyKind.AnomalyScan,
                SectorPlanetId = "planet_khardun",
                TargetCount = 2,
                RewardSovereigns = 300,
                Status = SpaceBountyStatus.Available
            });
            session.SpaceBounties.ActiveBounties.Add(new SpaceBountyContract
            {
                BountyId = "bounty_20261225_ch8_distress_beacon_1",
                Kind = SpaceBountyKind.CorsairHunt,
                SectorPlanetId = "planet_oceania",
                TargetCount = 3,
                CurrentProgress = 1,
                RewardSovereigns = 500,
                Status = SpaceBountyStatus.Accepted
            });

            session.CosmicStory.MarkActCompleted("cosmic_act_01_orion_ambush");
            session.CosmicStory.ActiveActId = "cosmic_act_04_leviathan_horizon";
            session.CosmicStory.TotalCosmicBattlesWon = 7;
            session.CosmicStory.TotalEnemyShipsDestroyedInStory = 21;
            session.CosmicStory.EarnedSupremeTitlePt = "Guardiao Estelar";

            session.Journey.Chapter07Completed = true;
            session.Journey.Chapter08Completed = true;
            session.Journey.Chapter09Completed = true;
            session.Journey.Chapter10Completed = true;
            session.Journey.EpilogueCompleted = true;

            session.RestoreFendaDestrocosProgress("v1|intro=1|kieran=1|ba=1|bb=1|bg=1|dil=3|boss=1|map=1|done=1");
            session.RestoreEclipsePerpetuoProgress("v1|intro=1|twins=1|sol=1|shd=1|pen=1|dil=3|boss=1|f7a=1|f7b=1|done=1");
            session.RestoreMarDeNevoaProgress("v1|intro=1|darian=1|ca=1|cb=1|cg=1|mask=1|dil=3|boss=1|sex=1|esc=3|done=1");
            session.RestoreCoracaoAnuProgress("v1|intro=1|ten=1|past=1|pres=1|fut=1|dil=3|boss=1|but=1|mon=mon_brasao_ponte|c10=1|epi=1|chests=|cps=");
        }

        private static void AssertCampaignProgressReset(GameSession session, string context)
        {
            Assert.NotNull(session.HabitatDiscovery, context + ": HabitatDiscovery deve estar inicializado.");
            Assert.NotNull(session.HabitatDiscovery.DiscoveredHabitatIds, context + ": DiscoveredHabitatIds nao pode ser nulo.");
            Assert.NotNull(session.HabitatDiscovery.ReadShrineIds, context + ": ReadShrineIds nao pode ser nulo.");
            Assert.NotNull(session.HabitatDiscovery.DiscoveredSurfaceHabitatKeys, context + ": DiscoveredSurfaceHabitatKeys nao pode ser nulo.");
            Assert.IsEmpty(session.HabitatDiscovery.DiscoveredHabitatIds, context + ": habitats devem ser zerados.");
            Assert.IsEmpty(session.HabitatDiscovery.ReadShrineIds, context + ": santuarios devem ser zerados.");
            Assert.IsEmpty(session.HabitatDiscovery.DiscoveredSurfaceHabitatKeys, context + ": surface habitats devem ser zerados.");

            Assert.NotNull(session.SpaceBounties, context + ": SpaceBounties deve estar inicializado.");
            Assert.NotNull(session.SpaceBounties.AvailableBounties, context + ": AvailableBounties nao pode ser nulo.");
            Assert.NotNull(session.SpaceBounties.ActiveBounties, context + ": ActiveBounties nao pode ser nulo.");
            Assert.NotNull(session.SpaceBounties.CompletedBountyIds, context + ": CompletedBountyIds nao pode ser nulo.");
            Assert.NotNull(session.SpaceBounties.ExpiredBountyIds, context + ": ExpiredBountyIds nao pode ser nulo.");
            Assert.AreEqual(0, session.SpaceBounties.SeedDayKey, context + ": SeedDayKey deve zerar.");
            Assert.AreEqual(0, session.SpaceBounties.ChapterOrder, context + ": ChapterOrder deve zerar.");
            Assert.AreEqual(0, session.SpaceBounties.TotalBountiesCompleted, context + ": TotalBountiesCompleted deve zerar.");
            Assert.AreEqual(0, session.SpaceBounties.TotalSovereignsEarned, context + ": TotalSovereignsEarned deve zerar.");
            Assert.IsEmpty(session.SpaceBounties.AvailableBounties, context + ": AvailableBounties deve zerar.");
            Assert.IsEmpty(session.SpaceBounties.ActiveBounties, context + ": ActiveBounties deve zerar.");
            Assert.IsEmpty(session.SpaceBounties.CompletedBountyIds, context + ": CompletedBountyIds deve zerar.");
            Assert.IsEmpty(session.SpaceBounties.ExpiredBountyIds, context + ": ExpiredBountyIds deve zerar.");

            Assert.NotNull(session.CosmicStory, context + ": CosmicStory deve estar inicializado.");
            Assert.IsEmpty(session.CosmicStory.CompletedActIds, context + ": CompletedActIds deve zerar.");
            Assert.AreEqual("", session.CosmicStory.ActiveActId ?? "", context + ": ActiveActId deve zerar.");
            Assert.AreEqual(0, session.CosmicStory.TotalCosmicBattlesWon, context + ": TotalCosmicBattlesWon deve zerar.");
            Assert.AreEqual(0, session.CosmicStory.TotalEnemyShipsDestroyedInStory, context + ": TotalEnemyShipsDestroyedInStory deve zerar.");
            Assert.AreEqual("", session.CosmicStory.EarnedSupremeTitlePt ?? "", context + ": EarnedSupremeTitlePt deve zerar.");

            Assert.IsFalse(session.Journey.Chapter07Completed, context + ": Chapter07Completed deve zerar.");
            Assert.IsFalse(session.Journey.Chapter08Completed, context + ": Chapter08Completed deve zerar.");
            Assert.IsFalse(session.Journey.Chapter09Completed, context + ": Chapter09Completed deve zerar.");
            Assert.IsFalse(session.Journey.Chapter10Completed, context + ": Chapter10Completed deve zerar.");
            Assert.IsFalse(session.Journey.EpilogueCompleted, context + ": EpilogueCompleted deve zerar.");

            Assert.AreEqual("", session.FendaDestrocosProgressSerialized, context + ": FendaDestrocosProgressSerialized deve zerar.");
            Assert.AreEqual("", session.EclipsePerpetuoProgressSerialized, context + ": EclipsePerpetuoProgressSerialized deve zerar.");
            Assert.AreEqual("", session.MarDeNevoaProgressSerialized, context + ": MarDeNevoaProgressSerialized deve zerar.");
            Assert.AreEqual("", session.CoracaoAnuProgressSerialized, context + ": CoracaoAnuProgressSerialized deve zerar.");
        }

        [Test]
        public void HabitatDiscoveryProgress_SurfaceHabitatKey_Deduplication_AndCaseInsensitive()
        {
            Assert.AreEqual(
                "vael_mora:CrystalOasis",
                HabitatDiscoveryProgress.BuildSurfaceHabitatKey("  Vael_Mora  ", "  CrystalOasis  "));
            Assert.AreEqual(":", HabitatDiscoveryProgress.BuildSurfaceHabitatKey(null, null));

            var progress = new HabitatDiscoveryProgress();
            Assert.IsFalse(progress.HasDiscoveredSurfaceHabitat("vael_mora", "CrystalOasis"));
            Assert.IsFalse(progress.TryDiscoverSurfaceHabitat("vael_mora", "   ", out bool blankFirst));
            Assert.IsFalse(blankFirst);

            Assert.IsTrue(progress.TryDiscoverSurfaceHabitat("Vael_Mora", "CrystalOasis", out bool first));
            Assert.IsTrue(first);
            Assert.IsTrue(progress.HasDiscoveredSurfaceHabitat("vael_mora", "crystaloasis"));
            Assert.IsTrue(progress.HasDiscoveredSurfaceHabitat("VAEL_MORA", "CRYSTALOASIS"));
            Assert.AreEqual(1, progress.DiscoveredSurfaceHabitatKeys.Count);

            Assert.IsFalse(progress.TryDiscoverSurfaceHabitat("vael_mora", "CRYSTALOASIS", out bool second));
            Assert.IsFalse(second);
            Assert.AreEqual(1, progress.DiscoveredSurfaceHabitatKeys.Count);
        }

        [Test]
        public void HabitatDiscoveryProgress_EnsureInitialized_Clone_AndClear_AreIndependent()
        {
            var progress = new HabitatDiscoveryProgress
            {
                DiscoveredHabitatIds = null,
                ReadShrineIds = null,
                DiscoveredSurfaceHabitatKeys = null
            };
            progress.EnsureInitialized();
            Assert.NotNull(progress.DiscoveredHabitatIds);
            Assert.NotNull(progress.ReadShrineIds);
            Assert.NotNull(progress.DiscoveredSurfaceHabitatKeys);

            progress.TryDiscoverHabitat("hab_01", out _);
            progress.TryMarkShrineRead("shrine_01", out _);
            progress.TryDiscoverSurfaceHabitat("khar_dun", "CanyonVent", out _);

            HabitatDiscoveryProgress clone = progress.Clone();
            Assert.AreNotSame(progress, clone);
            Assert.AreNotSame(progress.DiscoveredHabitatIds, clone.DiscoveredHabitatIds);
            Assert.AreNotSame(progress.ReadShrineIds, clone.ReadShrineIds);
            Assert.AreNotSame(progress.DiscoveredSurfaceHabitatKeys, clone.DiscoveredSurfaceHabitatKeys);

            clone.TryDiscoverHabitat("hab_02", out _);
            clone.TryMarkShrineRead("shrine_02", out _);
            clone.TryDiscoverSurfaceHabitat("khar_dun", "RuinedDome", out _);

            Assert.IsFalse(progress.HasDiscovered("hab_02"));
            Assert.IsFalse(progress.HasReadShrine("shrine_02"));
            Assert.IsFalse(progress.HasDiscoveredSurfaceHabitat("khar_dun", "RuinedDome"));

            progress.Clear();
            Assert.IsEmpty(progress.DiscoveredHabitatIds);
            Assert.IsEmpty(progress.ReadShrineIds);
            Assert.IsEmpty(progress.DiscoveredSurfaceHabitatKeys);

            Assert.AreEqual(2, clone.DiscoveredHabitatIds.Count);
            Assert.AreEqual(2, clone.ReadShrineIds.Count);
            Assert.AreEqual(2, clone.DiscoveredSurfaceHabitatKeys.Count);

            clone.DiscoveredHabitatIds = null;
            clone.ReadShrineIds = null;
            clone.DiscoveredSurfaceHabitatKeys = null;
            clone.Clear();
            Assert.NotNull(clone.DiscoveredHabitatIds);
            Assert.NotNull(clone.ReadShrineIds);
            Assert.NotNull(clone.DiscoveredSurfaceHabitatKeys);
        }

        [Test]
        public void SaveRepository_RoundTrip_PreservesHabitatsShrinesSurfaceHabitatsSpaceBountiesAndCh7To10()
        {
            string tempDir = CreateTempSaveDir();
            try
            {
                var repo = new LocalJsonSaveRepository(tempDir);
                var source = new GameSession();
                SeedDirtyCampaignState(source);

                string json = repo.SerializeToJson(source);
                Assert.IsFalse(string.IsNullOrWhiteSpace(json));

                var restored = new GameSession();
                repo.DeserializeFromJson(restored, json);

                Assert.IsTrue(restored.HabitatDiscovery.HasDiscovered("hab_khar_dun_oasis"));
                Assert.IsTrue(restored.HabitatDiscovery.HasReadShrine("shrine_vael_mora_01"));
                Assert.IsTrue(restored.HabitatDiscovery.HasDiscoveredSurfaceHabitat("vael_mora", "CrystalOasis"));

                Assert.AreEqual(20261225, restored.SpaceBounties.SeedDayKey);
                Assert.AreEqual(8, restored.SpaceBounties.ChapterOrder);
                Assert.AreEqual(4, restored.SpaceBounties.TotalBountiesCompleted);
                Assert.AreEqual(1450, restored.SpaceBounties.TotalSovereignsEarned);
                Assert.IsTrue(restored.SpaceBounties.HasClaimed("bounty_20261225_ch8_corsair_hunt_0"));
                Assert.AreEqual(1, restored.SpaceBounties.ExpiredBountyIds.Count);
                Assert.AreEqual(1, restored.SpaceBounties.AvailableBounties.Count);
                Assert.AreEqual("bounty_20261225_ch8_anomaly_scan_3", restored.SpaceBounties.AvailableBounties[0].BountyId);
                Assert.AreEqual(1, restored.SpaceBounties.ActiveBounties.Count);
                Assert.AreEqual("bounty_20261225_ch8_distress_beacon_1", restored.SpaceBounties.ActiveBounties[0].BountyId);
                Assert.AreEqual(1, restored.SpaceBounties.ActiveBounties[0].CurrentProgress);

                Assert.AreEqual("v1|intro=1|kieran=1|ba=1|bb=1|bg=1|dil=3|boss=1|map=1|done=1", restored.FendaDestrocosProgressSerialized);
                Assert.AreEqual("v1|intro=1|twins=1|sol=1|shd=1|pen=1|dil=3|boss=1|f7a=1|f7b=1|done=1", restored.EclipsePerpetuoProgressSerialized);
                Assert.AreEqual("v1|intro=1|darian=1|ca=1|cb=1|cg=1|mask=1|dil=3|boss=1|sex=1|esc=3|done=1", restored.MarDeNevoaProgressSerialized);
                Assert.AreEqual("v1|intro=1|ten=1|past=1|pres=1|fut=1|dil=3|boss=1|but=1|mon=mon_brasao_ponte|c10=1|epi=1|chests=|cps=", restored.CoracaoAnuProgressSerialized);

                Assert.IsTrue(restored.Journey.Chapter07Completed);
                Assert.IsTrue(restored.Journey.Chapter08Completed);
                Assert.IsTrue(restored.Journey.Chapter09Completed);
                Assert.IsTrue(restored.Journey.Chapter10Completed);
                Assert.IsTrue(restored.Journey.EpilogueCompleted);
            }
            finally
            {
                CleanupTempDir(tempDir);
            }
        }

        [Test]
        public void SaveRepository_DeserializeLegacyV8WithoutNewFields_InitializesSafeDefaults()
        {
            string tempDir = CreateTempSaveDir();
            try
            {
                var repo = new LocalJsonSaveRepository(tempDir);
                var clean = new GameSession();
                string legacyJson = repo.SerializeToJson(clean);

                legacyJson = Regex.Replace(legacyJson, "\"Version\"\\s*:\\s*\\d+", "\"Version\": 8");
                legacyJson = Regex.Replace(legacyJson, ",?\\s*\"HabitatDiscovery\"\\s*:\\s*\\{[\\s\\S]*?\\}(?=\\s*[,}])", "");
                legacyJson = Regex.Replace(legacyJson, ",?\\s*\"SpaceBounties\"\\s*:\\s*\\{[\\s\\S]*?\\}(?=\\s*[,}])", "");
                legacyJson = Regex.Replace(legacyJson, ",?\\s*\"FendaDestrocosProgressSerialized\"\\s*:\\s*\"[^\"]*\"", "");
                legacyJson = Regex.Replace(legacyJson, ",?\\s*\"EclipsePerpetuoProgressSerialized\"\\s*:\\s*\"[^\"]*\"", "");
                legacyJson = Regex.Replace(legacyJson, ",?\\s*\"MarDeNevoaProgressSerialized\"\\s*:\\s*\"[^\"]*\"", "");
                legacyJson = Regex.Replace(legacyJson, ",?\\s*\"CoracaoAnuProgressSerialized\"\\s*:\\s*\"[^\"]*\"", "");

                var dirty = new GameSession();
                SeedDirtyCampaignState(dirty);

                Assert.DoesNotThrow(() => repo.DeserializeFromJson(dirty, legacyJson));
                Assert.NotNull(dirty.HabitatDiscovery);
                Assert.IsEmpty(dirty.HabitatDiscovery.DiscoveredHabitatIds);
                Assert.IsEmpty(dirty.HabitatDiscovery.ReadShrineIds);
                Assert.IsEmpty(dirty.HabitatDiscovery.DiscoveredSurfaceHabitatKeys);
                Assert.NotNull(dirty.SpaceBounties);
                Assert.NotNull(dirty.SpaceBounties.AvailableBounties);
                Assert.NotNull(dirty.SpaceBounties.ActiveBounties);
                Assert.NotNull(dirty.SpaceBounties.CompletedBountyIds);
                Assert.NotNull(dirty.SpaceBounties.ExpiredBountyIds);
                Assert.IsEmpty(dirty.SpaceBounties.ActiveBounties);
                Assert.IsEmpty(dirty.SpaceBounties.CompletedBountyIds);
                Assert.AreEqual("", dirty.FendaDestrocosProgressSerialized);
                Assert.AreEqual("", dirty.EclipsePerpetuoProgressSerialized);
                Assert.AreEqual("", dirty.MarDeNevoaProgressSerialized);
                Assert.AreEqual("", dirty.CoracaoAnuProgressSerialized);
            }
            finally
            {
                CleanupTempDir(tempDir);
            }
        }

        [Test]
        public void GameSession_NewCampaignResets_ClearHabitatsSpaceBountiesCosmicStoryAndCh7To10()
        {
            var s1 = new GameSession();
            SeedDirtyCampaignState(s1);
            s1.ResetCampaignIdentityForNewGame();
            AssertCampaignProgressReset(s1, "ResetCampaignIdentityForNewGame");

            var s2 = new GameSession();
            SeedDirtyCampaignState(s2);
            var heroRes = s2.ConfigureNewGameHero("Aelira", true);
            Assert.IsTrue(heroRes.Ok, heroRes.Message);
            AssertCampaignProgressReset(s2, "ConfigureNewGameHero");

            var s3 = new GameSession();
            SeedDirtyCampaignState(s3);
            var avatar = AvatarCustomizationData.CreateLegacyMigrated("Kaelor", false);
            var avatarRes = s3.ConfigureNewGameAvatar(avatar);
            Assert.IsTrue(avatarRes.Ok, avatarRes.Message);
            AssertCampaignProgressReset(s3, "ConfigureNewGameAvatar");
        }

        [Test]
        public void StoryBackendHttpClient_Routes_Dtos_AndBlockingAsyncCalls_MatchContract()
        {
            Assert.AreEqual("/api/world/habitats", StoryBackendApiClient.WorldHabitatsRoute);
            Assert.AreEqual("/api/world/habitats/discover", StoryBackendApiClient.WorldHabitatDiscoverRoute);
            Assert.AreEqual("/api/world/shrines/read", StoryBackendApiClient.WorldShrineReadRoute);

            Assert.AreEqual("/api/world/habitats", StoryBackendHttpClient.BuildWorldHabitatsRoute(null));
            Assert.AreEqual("/api/world/habitats", StoryBackendHttpClient.BuildWorldHabitatsRoute("   "));
            Assert.AreEqual("/api/world/habitats?accountId=acc%2001", StoryBackendHttpClient.BuildWorldHabitatsRoute(" acc 01 "));

            var transport = new FakeVpsTransport
            {
                Responder = req =>
                {
                    if (req.Method == "GET" && req.Url.Contains("/api/world/habitats"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 200,
                            Body = "{\"ok\":true,\"discoveredHabitats\":[{\"planetKey\":\"khar_dun\",\"habitatId\":\"hab_01\",\"xpReward\":120,\"dustReward\":15,\"discoveredAt\":\"2026-12-25T12:00:00Z\"}],\"readShrines\":[{\"planetKey\":\"vael_mora\",\"shrineId\":\"shrine_01\",\"readAt\":\"2026-12-25T12:05:00Z\"}],\"totalHabitatsDiscovered\":1,\"totalShrinesRead\":1}"
                        };
                    }
                    return new VpsHttpResponse
                    {
                        Status = 200,
                        Body = "{\"ok\":true,\"code\":\"OK\",\"isFirst\":true,\"planetKey\":\"khar_dun\",\"habitatId\":\"hab_01\",\"shrineId\":\"shrine_01\",\"totalHabitatsDiscovered\":2,\"totalShrinesRead\":2}"
                    };
                }
            };

            var client = new StoryBackendHttpClient("https://api.example.test/", transport);
            Assert.AreEqual("https://api.example.test", client.BaseUrl);

            VpsResult<WorldHabitatsResponseDto> listResult = null;
            client.GetWorldHabitats("acc 01", " tok123 ", true, r => listResult = r);
            Assert.NotNull(listResult);
            Assert.AreEqual(200, listResult.Status);
            Assert.NotNull(listResult.Body);
            Assert.IsTrue(listResult.Body.ok);
            Assert.AreEqual(1, listResult.Body.totalHabitatsDiscovered);
            Assert.AreEqual(1, listResult.Body.totalShrinesRead);
            Assert.AreEqual(1, listResult.Body.discoveredHabitats.Count);
            Assert.AreEqual("hab_01", listResult.Body.discoveredHabitats[0].habitatId);
            Assert.AreEqual(1, listResult.Body.readShrines.Count);
            Assert.AreEqual("shrine_01", listResult.Body.readShrines[0].shrineId);

            VpsResult<WorldHabitatActionResponseDto> discoverResult = null;
            client.DiscoverHabitat("tok123", new WorldHabitatDiscoverBody
            {
                accountId = "acc01",
                planetKey = "khar_dun",
                habitatId = "hab_02",
                xpReward = 200,
                dustReward = 35
            }, true, r => discoverResult = r);
            Assert.NotNull(discoverResult);
            Assert.AreEqual(200, discoverResult.Status);
            Assert.IsTrue(discoverResult.Body.isFirst);
            Assert.AreEqual(2, discoverResult.Body.totalHabitatsDiscovered);

            VpsResult<WorldHabitatActionResponseDto> shrineResult = null;
            client.ReadLoreShrine("tok123", new WorldShrineReadBody
            {
                accountId = "acc01",
                planetKey = "vael_mora",
                shrineId = "shrine_02"
            }, false, r => shrineResult = r);
            Assert.NotNull(shrineResult);
            Assert.AreEqual(200, shrineResult.Status);
            Assert.IsTrue(shrineResult.Body.ok);

            Assert.AreEqual(3, transport.Requests.Count);
            Assert.AreEqual("GET", transport.Requests[0].Method);
            Assert.AreEqual("https://api.example.test/api/world/habitats?accountId=acc%2001", transport.Requests[0].Url);
            Assert.AreEqual("tok123", transport.Requests[0].BearerToken);

            Assert.AreEqual("POST", transport.Requests[1].Method);
            Assert.AreEqual("https://api.example.test/api/world/habitats/discover", transport.Requests[1].Url);
            StringAssert.Contains("\"habitatId\":\"hab_02\"", transport.Requests[1].JsonBody);
            StringAssert.Contains("\"xpReward\":200", transport.Requests[1].JsonBody);

            Assert.AreEqual("POST", transport.Requests[2].Method);
            Assert.AreEqual("https://api.example.test/api/world/shrines/read", transport.Requests[2].Url);
            StringAssert.Contains("\"shrineId\":\"shrine_02\"", transport.Requests[2].JsonBody);
        }

        [Test]
        public void StoryBackendHttpClient_Dtos_HaveSerializableAttribute()
        {
            Type[] dtos =
            {
                typeof(WorldHabitatDiscoverBody),
                typeof(WorldShrineReadBody),
                typeof(WorldHabitatRecordDto),
                typeof(WorldShrineRecordDto),
                typeof(WorldHabitatsResponseDto),
                typeof(WorldHabitatActionResponseDto),
                typeof(StoryApiAckResponseDto),
                typeof(StoryCrewSceneWatchBody),
                typeof(StoryChapterCompleteBody),
                typeof(StoryEpilogueMonumentBody),
                typeof(StoryRewardsDto),
                typeof(QuestProgressRecordDto),
                typeof(QuestsStateResponseDto),
                typeof(SideQuestAcceptBody),
                typeof(SideQuestClaimBody),
                typeof(PioneerQuestClaimBody),
                typeof(PlanetaryQuestBody),
                typeof(AureaContractClaimBody),
                typeof(QuestActionResponseDto),
                typeof(DailyMissionRecordDto),
                typeof(DailiesTodayResponseDto),
                typeof(DailyProgressBody),
                typeof(DailyClaimBody),
                typeof(DailyChestClaimBody),
                typeof(DailyActionResponseDto),
                typeof(CosmicActCompleteBody),
                typeof(CosmicActCompleteResponseDto)
            };

            foreach (Type dto in dtos)
            {
                Assert.IsTrue(dto.IsSerializable, $"DTO {dto.Name} deve ser [Serializable] para JsonUtility.");
            }
        }

        [Test]
        public void StoryBackendHttpClient_OfflineAndTransportFailures_DoNotThrow()
        {
            var throwingTransport = new FakeVpsTransport { ThrowOnSend = true };
            var client = new StoryBackendHttpClient("https://offline.example.test", throwingTransport);

            VpsResult<WorldHabitatsResponseDto> getRes = null;
            Assert.DoesNotThrow(() => client.GetWorldHabitats("acc01", "tok", true, r => getRes = r));
            Assert.NotNull(getRes);
            Assert.AreEqual(0, getRes.Status);
            Assert.IsNull(getRes.Body);

            VpsResult<WorldHabitatActionResponseDto> discRes = null;
            Assert.DoesNotThrow(() => client.DiscoverHabitat("tok", null, false, r => discRes = r));
            Assert.NotNull(discRes);
            Assert.AreEqual(0, discRes.Status);
            Assert.IsNull(discRes.Body);

            var badJsonTransport = new FakeVpsTransport
            {
                Responder = _ => new VpsHttpResponse { Status = 200, Body = "{not-valid-json" }
            };
            var badJsonClient = new StoryBackendHttpClient("https://offline.example.test", badJsonTransport);
            VpsResult<WorldHabitatActionResponseDto> shrineRes = null;
            Assert.DoesNotThrow(() => badJsonClient.ReadLoreShrine("tok", new WorldShrineReadBody(), true, r => shrineRes = r));
            Assert.NotNull(shrineRes);
            Assert.AreEqual(200, shrineRes.Status);
            Assert.IsNull(shrineRes.Body);

            var nullRespTransport = new FakeVpsTransport { Responder = _ => null };
            var nullRespClient = new StoryBackendHttpClient("https://offline.example.test", nullRespTransport);
            VpsResult<WorldHabitatsResponseDto> nullRes = null;
            Assert.DoesNotThrow(() => nullRespClient.GetWorldHabitats("acc01", null, true, r => nullRes = r));
            Assert.NotNull(nullRes);
            Assert.AreEqual(0, nullRes.Status);
            Assert.IsNull(nullRes.Body);
        }

        [Test]
        public void StoryBackendHttpClient_TwelveNewMethods_RoutesPayloadsAndResponses_MatchContract()
        {
            Assert.AreEqual("/api/quests/state", StoryBackendApiClient.QuestsStateRoute);
            Assert.AreEqual("/api/quests/side/accept", StoryBackendApiClient.QuestsSideAcceptRoute);
            Assert.AreEqual("/api/quests/side/claim", StoryBackendApiClient.QuestsSideClaimRoute);
            Assert.AreEqual("/api/quests/pioneer/claim", StoryBackendApiClient.QuestsPioneerClaimRoute);
            Assert.AreEqual("/api/quests/planetary/progress", StoryBackendApiClient.QuestsPlanetaryProgressRoute);
            Assert.AreEqual("/api/quests/planetary/claim", StoryBackendApiClient.QuestsPlanetaryClaimRoute);
            Assert.AreEqual("/api/quests/aurea/claim", StoryBackendApiClient.QuestsAureaClaimRoute);
            Assert.AreEqual("/api/dailies/today", StoryBackendApiClient.DailiesTodayRoute);
            Assert.AreEqual("/api/dailies/progress", StoryBackendApiClient.DailiesProgressRoute);
            Assert.AreEqual("/api/dailies/claim", StoryBackendApiClient.DailiesClaimRoute);
            Assert.AreEqual("/api/dailies/chest/claim", StoryBackendApiClient.DailiesChestClaimRoute);
            Assert.AreEqual("/api/space/act/complete", StoryBackendApiClient.CosmicActCompleteRoute);
            Assert.AreEqual("/api/space/act/complete", StoryBackendApiClient.SpaceActCompleteRoute);
            Assert.AreEqual("/api/cosmic/act/complete", StoryBackendApiClient.LegacyCosmicActCompleteRoute);

            var transport = new FakeVpsTransport
            {
                Responder = req =>
                {
                    if (req.Method == "GET" && req.Url.EndsWith("/api/quests/state"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"quests\":[{\"kind\":\"side\",\"questId\":\"sq_class_luminar\",\"status\":\"accepted\",\"progress\":1,\"target\":2,\"rewardDust\":45,\"rewardGold\":180,\"chosenOptionId\":\"\",\"updatedAt\":\"2026-12-25T12:00:00Z\"}]}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/quests/side/accept"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"questId\":\"sq_class_luminar\",\"status\":\"accepted\",\"alreadyAccepted\":false}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/quests/side/claim"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"questId\":\"sq_class_luminar\",\"unlockedClassId\":\"luminar\",\"rewards\":{\"gold\":180,\"dust\":45,\"xp\":90,\"jp\":120}}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/quests/pioneer/claim"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"questId\":\"ch1_first_harvest\",\"rewards\":{\"gold\":150,\"xp\":60,\"jp\":60}}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/quests/planetary/progress"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"questId\":\"sq_01_defesa_colonia\",\"planetId\":\"planet_01_terra_nova\",\"status\":\"completed\"}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/quests/planetary/claim"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"questId\":\"hm_01_santuario_solis\",\"planetId\":\"planet_01_terra_nova\",\"unlockedLegendaryId\":\"paladina_solar\",\"rewards\":{\"dust\":220,\"gold\":600}}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/quests/aurea/claim"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"contractId\":\"ctr_aurea_crystal_supply\",\"rewards\":{\"dust\":120,\"gold\":650}}" };
                    if (req.Method == "GET" && req.Url.EndsWith("/api/dailies/today"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"utcDay\":\"2026-12-25\",\"streakDays\":3,\"streakMultiplier\":1.15,\"claimedCount\":1,\"requiredCount\":5,\"chestClaimed\":false,\"chestReady\":false,\"missions\":[{\"templateId\":\"daily_harvest\",\"title\":\"Colheita\",\"progress\":1,\"target\":3,\"claimed\":false,\"rewardDust\":25,\"rewardGold\":100,\"rewardJp\":30}]}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/dailies/progress"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"utcDay\":\"2026-12-25\",\"templateId\":\"daily_harvest\",\"progress\":2,\"target\":3}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/dailies/claim"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"utcDay\":\"2026-12-25\",\"templateId\":\"daily_harvest\",\"rewards\":{\"dust\":29,\"gold\":100,\"jp\":30}}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/dailies/chest/claim"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"utcDay\":\"2026-12-25\",\"streakDays\":4,\"rewards\":{\"dust\":180,\"gold\":500,\"bonusItemId\":\"pot_supreme_anu\"}}" };
                    if (req.Method == "POST" && req.Url.EndsWith("/api/space/act/complete"))
                        return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"actId\":\"cosmic_act_01_orion_ambush\",\"firstClear\":true,\"revealedBodyId\":\"hub_planetary_mothership\",\"rewards\":{\"gold\":1400,\"dust\":45}}" };
                    return new VpsHttpResponse { Status = 404, Body = "{\"ok\":false,\"error\":\"unexpected\"}" };
                }
            };

            var client = new StoryBackendHttpClient("https://api.example.test", transport);

            VpsResult<QuestsStateResponseDto> qState = null;
            client.GetQuestsState("tok", true, r => qState = r);
            Assert.AreEqual(200, qState.Status);
            Assert.IsTrue(qState.Body.ok);
            Assert.AreEqual(1, qState.Body.quests.Count);
            Assert.AreEqual("sq_class_luminar", qState.Body.quests[0].questId);

            VpsResult<QuestActionResponseDto> sideAccept = null;
            client.AcceptSideQuest("tok", new SideQuestAcceptBody { accountId = "a1", questId = "sq_class_luminar" }, true, r => sideAccept = r);
            Assert.AreEqual(200, sideAccept.Status);
            Assert.AreEqual("accepted", sideAccept.Body.status);

            VpsResult<QuestActionResponseDto> sideClaim = null;
            client.ClaimSideQuest("tok", new SideQuestClaimBody { accountId = "a1", questId = "sq_class_luminar", progress = 2 }, true, r => sideClaim = r);
            Assert.AreEqual(200, sideClaim.Status);
            Assert.AreEqual("luminar", sideClaim.Body.unlockedClassId);
            Assert.AreEqual(45, sideClaim.Body.rewards.dust);

            VpsResult<QuestActionResponseDto> pioneer = null;
            client.ClaimPioneerQuest("tok", new PioneerQuestClaimBody { accountId = "a1", questId = "ch1_first_harvest", chosenOptionId = "opt_a" }, false, r => pioneer = r);
            Assert.AreEqual(200, pioneer.Status);
            Assert.AreEqual(150, pioneer.Body.rewards.gold);

            VpsResult<QuestActionResponseDto> planProg = null;
            client.ProgressPlanetaryQuest("tok", new PlanetaryQuestBody { accountId = "a1", questId = "sq_01_defesa_colonia" }, true, r => planProg = r);
            Assert.AreEqual(200, planProg.Status);
            Assert.AreEqual("completed", planProg.Body.status);

            VpsResult<QuestActionResponseDto> planClaim = null;
            client.ClaimPlanetaryQuest("tok", new PlanetaryQuestBody { accountId = "a1", questId = "hm_01_santuario_solis" }, true, r => planClaim = r);
            Assert.AreEqual(200, planClaim.Status);
            Assert.AreEqual("paladina_solar", planClaim.Body.unlockedLegendaryId);

            VpsResult<QuestActionResponseDto> aurea = null;
            client.ClaimAureaContract("tok", new AureaContractClaimBody { accountId = "a1", contractId = "ctr_aurea_crystal_supply" }, true, r => aurea = r);
            Assert.AreEqual(200, aurea.Status);
            Assert.AreEqual(650, aurea.Body.rewards.gold);

            VpsResult<DailiesTodayResponseDto> dailies = null;
            client.GetDailiesToday("tok", true, r => dailies = r);
            Assert.AreEqual(200, dailies.Status);
            Assert.AreEqual("2026-12-25", dailies.Body.utcDay);
            Assert.AreEqual(3, dailies.Body.streakDays);
            Assert.AreEqual(1, dailies.Body.missions.Count);

            VpsResult<DailyActionResponseDto> dailyProg = null;
            client.ProgressDaily("tok", new DailyProgressBody { accountId = "a1", templateId = "daily_harvest", amount = 1 }, true, r => dailyProg = r);
            Assert.AreEqual(200, dailyProg.Status);
            Assert.AreEqual(2, dailyProg.Body.progress);

            VpsResult<DailyActionResponseDto> dailyClaim = null;
            client.ClaimDaily("tok", new DailyClaimBody { accountId = "a1", templateId = "daily_harvest" }, false, r => dailyClaim = r);
            Assert.AreEqual(200, dailyClaim.Status);
            Assert.AreEqual(29, dailyClaim.Body.rewards.dust);

            VpsResult<DailyActionResponseDto> chest = null;
            client.ClaimDailyChest("tok", new DailyChestClaimBody { accountId = "a1" }, true, r => chest = r);
            Assert.AreEqual(200, chest.Status);
            Assert.AreEqual(4, chest.Body.streakDays);
            Assert.AreEqual("pot_supreme_anu", chest.Body.rewards.bonusItemId);

            VpsResult<CosmicActCompleteResponseDto> cosmic = null;
            client.CompleteCosmicAct("tok", new CosmicActCompleteBody { accountId = "a1", actId = "cosmic_act_01_orion_ambush", enemyShipsDestroyed = 7 }, true, r => cosmic = r);
            Assert.AreEqual(200, cosmic.Status);
            Assert.IsTrue(cosmic.Body.firstClear);
            Assert.AreEqual("hub_planetary_mothership", cosmic.Body.revealedBodyId);

            Assert.AreEqual(12, transport.Requests.Count);
            Assert.AreEqual("GET", transport.Requests[0].Method);
            Assert.AreEqual("POST", transport.Requests[1].Method);
            StringAssert.Contains("\"questId\":\"sq_class_luminar\"", transport.Requests[2].JsonBody);
            StringAssert.Contains("\"progress\":2", transport.Requests[2].JsonBody);
            StringAssert.Contains("\"chosenOptionId\":\"opt_a\"", transport.Requests[3].JsonBody);
            StringAssert.Contains("\"contractId\":\"ctr_aurea_crystal_supply\"", transport.Requests[6].JsonBody);
            Assert.AreEqual("GET", transport.Requests[7].Method);
            StringAssert.Contains("\"amount\":1", transport.Requests[8].JsonBody);
            StringAssert.Contains("\"templateId\":\"daily_harvest\"", transport.Requests[9].JsonBody);
            StringAssert.Contains("\"enemyShipsDestroyed\":7", transport.Requests[11].JsonBody);
            for (int i = 0; i < transport.Requests.Count; i++)
            {
                Assert.AreEqual("tok", transport.Requests[i].BearerToken);
            }
        }

        [Test]
        public void StoryBackendHttpClient_TwelveNewMethods_OfflineFailures_DoNotThrow()
        {
            var throwing = new StoryBackendHttpClient("https://offline.example.test", new FakeVpsTransport { ThrowOnSend = true });
            Assert.DoesNotThrow(() => throwing.GetQuestsState("tok", true, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.AcceptSideQuest("tok", null, false, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.ClaimSideQuest("tok", null, true, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.ClaimPioneerQuest("tok", null, true, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.ProgressPlanetaryQuest("tok", null, false, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.ClaimPlanetaryQuest("tok", null, true, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.ClaimAureaContract("tok", null, true, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.GetDailiesToday("tok", false, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.ProgressDaily("tok", null, true, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.ClaimDaily("tok", null, true, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.ClaimDailyChest("tok", null, false, r => Assert.AreEqual(0, r.Status)));
            Assert.DoesNotThrow(() => throwing.CompleteCosmicAct("tok", null, true, r => Assert.AreEqual(0, r.Status)));

            var badJson = new StoryBackendHttpClient("https://offline.example.test", new FakeVpsTransport
            {
                Responder = _ => new VpsHttpResponse { Status = 200, Body = "{invalid" }
            });
            Assert.DoesNotThrow(() => badJson.GetQuestsState("tok", true, r => { Assert.AreEqual(200, r.Status); Assert.IsNull(r.Body); }));
            Assert.DoesNotThrow(() => badJson.GetDailiesToday("tok", true, r => { Assert.AreEqual(200, r.Status); Assert.IsNull(r.Body); }));
            Assert.DoesNotThrow(() => badJson.CompleteCosmicAct("tok", new CosmicActCompleteBody(), true, r => { Assert.AreEqual(200, r.Status); Assert.IsNull(r.Body); }));
        }

        [Test]
        public void GameSession_NewStorySyncHooks_ExecuteCleanlyOfflineWithoutThrowing()
        {
            var session = new GameSession();

            Assert.DoesNotThrow(() => session.SaveVaelMoraProgress(""));
            Assert.DoesNotThrow(() => session.SaveVaelMoraProgress("temple=1;vael=1"));
            Assert.DoesNotThrow(() => session.SaveFerrumIXProgress("grid=1;kargos=1"));
            Assert.DoesNotThrow(() => session.SaveNoZeroProgress("symphony=1;sentinel=1"));
            Assert.DoesNotThrow(() => session.SaveMiragemProgress("chess=1;parasite=1"));
            Assert.DoesNotThrow(() => session.SaveSelvaVyrProgress("breath=1;alchemist=1"));

            Assert.DoesNotThrow(() => session.CompleteChapter02VaelMora());
            Assert.DoesNotThrow(() => session.CompleteChapter03FerrumIX());
            Assert.DoesNotThrow(() => session.CompleteChapter04NoZero());
            Assert.DoesNotThrow(() => session.CompleteChapter05MiragemDeVidro());
            Assert.DoesNotThrow(() => session.CompleteChapter06SelvaVyr());

            Assert.DoesNotThrow(() => session.CompleteFourLayerSecondaryQuest("sq_01_defesa_colonia"));
            Assert.DoesNotThrow(() => session.CompleteFourLayerHiddenMission("hm_01_santuario_solis"));

            Assert.IsTrue(session.MarkAureaNexoContractCompleted("ctr_aurea_crystal_supply"));
            Assert.IsFalse(session.MarkAureaNexoContractCompleted("ctr_aurea_crystal_supply"));

            Assert.DoesNotThrow(() => session.CompleteCosmicStoryAct("cosmic_act_01_orion_ambush", 5));

            Assert.DoesNotThrow(() => session.AcceptSideQuest("sq_world_botanical_supply"));
            var sideDef = SideQuestCatalog.Get("sq_world_botanical_supply");
            if (sideDef != null)
            {
                var entry = session.SideQuests.AcceptedQuests.Find(q => q.QuestId == sideDef.QuestId);
                if (entry != null) entry.Progress = sideDef.RequiredCount;
                Assert.DoesNotThrow(() => session.ClaimSideQuest(sideDef.QuestId));
            }

            DailyMissionSystem.EnsureBoardForDay(session.DailyMissions, session.Clock.Day, session.Galaxy.GalaxySeed);
            Assert.IsNotEmpty(session.DailyMissions.TodayMissions);
            for (int i = 0; i < session.DailyMissions.TodayMissions.Count; i++)
            {
                var dm = session.DailyMissions.TodayMissions[i];
                dm.CurrentCount = dm.TargetCount;
                Assert.DoesNotThrow(() => session.ClaimDailyMission(dm.TemplateId));
            }
            Assert.DoesNotThrow(() => session.ClaimDailyCompletionChest());

            Assert.DoesNotThrow(() => session.WatchCrewDialogueScene("scene_01_hangar_anu"));
            Assert.IsTrue(session.MainStory.WatchedCrewSceneIds.Contains("scene_01_hangar_anu"));
        }

        [Test]
        public void HeroSignatureSkillVfx_FlameFrameQuads4x3_IsPublicStatic()
        {
            Type vfxType = null;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                vfxType = asm.GetType("PlanetDiscover.Presentation.Vfx.HeroSignatureSkillVfx", false);
                if (vfxType != null) break;
            }

            Assert.NotNull(vfxType, "HeroSignatureSkillVfx deve estar carregado no assembly Presentation.");
            MethodInfo method = vfxType.GetMethod(
                "FlameFrameQuads4x3",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(method, "Metodo estatico FlameFrameQuads4x3 deve existir em HeroSignatureSkillVfx.");
            Assert.IsTrue(method.IsPublic, "FlameFrameQuads4x3 deve ser public (nao internal) para compilacao entre asmdefs.");
            Assert.IsTrue(method.IsStatic, "FlameFrameQuads4x3 deve ser static.");
            Assert.IsFalse(method.IsAssembly, "FlameFrameQuads4x3 nao pode ser internal.");
        }
    }
}
