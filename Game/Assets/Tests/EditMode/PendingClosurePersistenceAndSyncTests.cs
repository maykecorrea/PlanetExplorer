using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Cosmos;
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
            session.SpaceBounties.CompletedBountyIds.Add("bounty_corsair_01");
            session.SpaceBounties.ExpiredBountyIds.Add("bounty_convoy_02");
            session.SpaceBounties.AvailableBounties.Add(new SpaceBountyContract
            {
                BountyId = "bounty_avail_01",
                Kind = SpaceBountyKind.AnomalyScan,
                SectorPlanetId = "khar_dun",
                TargetCount = 2,
                RewardSovereigns = 300,
                Status = SpaceBountyStatus.Available
            });
            session.SpaceBounties.ActiveBounties.Add(new SpaceBountyContract
            {
                BountyId = "bounty_active_01",
                Kind = SpaceBountyKind.CorsairHunt,
                SectorPlanetId = "vael_mora",
                TargetCount = 3,
                CurrentProgress = 1,
                RewardSovereigns = 500,
                Status = SpaceBountyStatus.Accepted
            });

            session.CosmicStory.MarkActCompleted("act_01");
            session.CosmicStory.ActiveActId = "act_04";
            session.CosmicStory.TotalCosmicBattlesWon = 7;
            session.CosmicStory.TotalEnemyShipsDestroyedInStory = 21;
            session.CosmicStory.EarnedSupremeTitlePt = "Guardiao Estelar";

            session.Journey.Chapter07Completed = true;
            session.Journey.Chapter08Completed = true;
            session.Journey.Chapter09Completed = true;
            session.Journey.Chapter10Completed = true;
            session.Journey.EpilogueCompleted = true;

            session.RestoreFendaDestrocosProgress("fenda:state=done;map=1");
            session.RestoreEclipsePerpetuoProgress("eclipse:state=done;sword=7/7");
            session.RestoreMarDeNevoaProgress("nevoa:state=done;sextant=1");
            session.RestoreCoracaoAnuProgress("coracao:state=done;monument=dawn");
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
                Assert.IsTrue(restored.SpaceBounties.HasClaimed("bounty_corsair_01"));
                Assert.AreEqual(1, restored.SpaceBounties.ExpiredBountyIds.Count);
                Assert.AreEqual(1, restored.SpaceBounties.AvailableBounties.Count);
                Assert.AreEqual("bounty_avail_01", restored.SpaceBounties.AvailableBounties[0].BountyId);
                Assert.AreEqual(1, restored.SpaceBounties.ActiveBounties.Count);
                Assert.AreEqual("bounty_active_01", restored.SpaceBounties.ActiveBounties[0].BountyId);
                Assert.AreEqual(1, restored.SpaceBounties.ActiveBounties[0].CurrentProgress);

                Assert.AreEqual("fenda:state=done;map=1", restored.FendaDestrocosProgressSerialized);
                Assert.AreEqual("eclipse:state=done;sword=7/7", restored.EclipsePerpetuoProgressSerialized);
                Assert.AreEqual("nevoa:state=done;sextant=1", restored.MarDeNevoaProgressSerialized);
                Assert.AreEqual("coracao:state=done;monument=dawn", restored.CoracaoAnuProgressSerialized);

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
                typeof(StoryEpilogueMonumentBody)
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
