using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Online;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Valida de ponta a ponta o Chat Global Online (abas Chat · Trade · Clan) e o Sistema de Clãs:
    /// regras puras do Core, cliente HTTP assíncrono/mockado, economia de Soberanos (fundação e doações),
    /// fallback local/offline e integridade dos 4 brasões AAA + folha USS.
    /// </summary>
    public sealed class OnlineChatAndClanSystemTests
    {
        private sealed class FakeTransport : IVpsHttpTransport
        {
            public readonly List<VpsHttpRequest> Requests = new List<VpsHttpRequest>();
            public Func<VpsHttpRequest, VpsHttpResponse> Responder;

            public VpsHttpResponse SendBlocking(VpsHttpRequest request, int timeoutSeconds)
            {
                Requests.Add(request);
                return Responder != null ? Responder(request) : new VpsHttpResponse { Status = 0, Error = "offline" };
            }

            public void SendAsync(VpsHttpRequest request, int timeoutSeconds, Action<VpsHttpResponse> onDone)
            {
                onDone?.Invoke(SendBlocking(request, timeoutSeconds));
            }
        }

        [Test]
        public void ClanRules_ValidateNameTagProgressionPermissionsAndSlashCommands()
        {
            Assert.IsNull(OnlineChatAndClanRules.ValidateClanName("Guardiões de Anu"));
            Assert.IsNotNull(OnlineChatAndClanRules.ValidateClanName("AB"));
            Assert.IsNull(OnlineChatAndClanRules.ValidateClanTag("ANU"));
            Assert.IsNull(OnlineChatAndClanRules.ValidateClanTag("NV99"));
            Assert.IsNotNull(OnlineChatAndClanRules.ValidateClanTag("A"));
            Assert.IsNotNull(OnlineChatAndClanRules.ValidateClanTag("TOOLONG"));

            Assert.AreEqual(1, OnlineChatAndClanRules.ComputeClanLevelFromXp(0));
            Assert.AreEqual(2, OnlineChatAndClanRules.ComputeClanLevelFromXp(1000));
            Assert.AreEqual(3, OnlineChatAndClanRules.ComputeClanLevelFromXp(5000));
            Assert.AreEqual(30, OnlineChatAndClanRules.MaxMembersForLevel(1));
            Assert.AreEqual(34, OnlineChatAndClanRules.MaxMembersForLevel(3));

            Assert.IsTrue(OnlineChatAndClanRules.CanManageRoles(ClanRole.Leader));
            Assert.IsFalse(OnlineChatAndClanRules.CanManageRoles(ClanRole.Officer));
            Assert.IsTrue(OnlineChatAndClanRules.CanInvite(ClanRole.Officer));
            Assert.IsTrue(OnlineChatAndClanRules.CanKick(ClanRole.Officer, ClanRole.Member));
            Assert.IsFalse(OnlineChatAndClanRules.CanKick(ClanRole.Officer, ClanRole.Officer));
            Assert.IsTrue(OnlineChatAndClanRules.CanDisband(ClanRole.Leader));
            Assert.IsFalse(OnlineChatAndClanRules.CanDisband(ClanRole.Officer));

            Assert.IsTrue(OnlineChatAndClanRules.TryParseChannelSlashCommand("/trade Vendo Katana", out var ch1, out string r1));
            Assert.AreEqual(OnlineChatChannel.Trade, ch1);
            Assert.AreEqual("Vendo Katana", r1);

            Assert.IsTrue(OnlineChatAndClanRules.TryParseChannelSlashCommand("/clan Bora raid!", out var ch2, out string r2));
            Assert.AreEqual(OnlineChatChannel.Clan, ch2);
            Assert.AreEqual("Bora raid!", r2);

            Assert.IsTrue(OnlineChatAndClanRules.TryParseChannelSlashCommand("/chat Olá universo", out var ch3, out string r3));
            Assert.AreEqual(OnlineChatChannel.Chat, ch3);
            Assert.AreEqual("Olá universo", r3);
        }

        [Test]
        public void ClanEmblemsAndStyleSheet_LoadCleanlyFromResources()
        {
            var sheet = Resources.Load<StyleSheet>(GlobalOnlineChatOverlay.StyleSheetResource);
            Assert.IsNotNull(sheet, "UI/GlobalOnlineChatAndClans.uss precisa existir em Resources/UI/.");

            Assert.AreEqual(4, OnlineChatAndClanRules.EmblemCatalog.Length);
            for (int i = 0; i < OnlineChatAndClanRules.EmblemCatalog.Length; i++)
            {
                var opt = OnlineChatAndClanRules.EmblemCatalog[i];
                var tex = Resources.Load<Texture2D>(opt.ResourcePath);
                Assert.IsNotNull(tex, $"Brasão 2D ausente em Resources/{opt.ResourcePath}.png");
                Assert.GreaterOrEqual(tex.width, 256);
            }
        }

        [Test]
        public void OnlineSocialService_CommunicatesOverHttpForChatTradeAndClans()
        {
            var http = new FakeTransport
            {
                Responder = req =>
                {
                    Assert.AreEqual("tok_valid_bearer_1234567890", req.BearerToken);
                    if (req.Url.Contains("/api/chat/send"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 201,
                            Body = "{\"ok\":true,\"onlineCount\":14,\"message\":{\"id\":42,\"channel\":\"trade\",\"senderAccountId\":\"acc_1\",\"senderName\":\"Aether\",\"senderClanTag\":\"ANU\",\"senderLevel\":25,\"message\":\"Vendo Sabre\",\"tradeItemId\":\"w1m_t2_sabre_foton\",\"tradeItemName\":\"Sabre de Fótons Safira\",\"tradePrice\":1800,\"isSystem\":false,\"createdAt\":\"2026-12-11T17:00:00Z\"}}"
                        };
                    }
                    if (req.Url.EndsWith("/api/clans", StringComparison.Ordinal) && req.Method == "POST")
                    {
                        return new VpsHttpResponse
                        {
                            Status = 201,
                            Body = "{\"ok\":true,\"inClan\":true,\"myRole\":\"leader\",\"onlineCount\":14,\"clan\":{\"clanId\":\"clan_1\",\"name\":\"Ordem Solar\",\"tag\":\"SOL\",\"emblemId\":\"crest_clan_solar_crown\",\"accentHex\":\"#FFD166\",\"level\":1,\"xp\":0,\"nextLevelXp\":1000,\"treasurySovereigns\":0,\"maxMembers\":30,\"memberCount\":1,\"onlineCount\":1,\"leaderAccountId\":\"acc_1\"},\"members\":[{\"accountId\":\"acc_1\",\"username\":\"aether\",\"heroName\":\"Aether\",\"role\":\"leader\",\"heroLevel\":25,\"powerScore\":1500,\"isOnline\":true}]}"
                        };
                    }
                    if (req.Url.Contains("/api/clans/donate"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 200,
                            Body = "{\"ok\":true,\"inClan\":true,\"myRole\":\"leader\",\"leveledUp\":true,\"newLevel\":2,\"donatedAmount\":1000,\"onlineCount\":14,\"clan\":{\"clanId\":\"clan_1\",\"name\":\"Ordem Solar\",\"tag\":\"SOL\",\"emblemId\":\"crest_clan_solar_crown\",\"accentHex\":\"#FFD166\",\"level\":2,\"xp\":1000,\"nextLevelXp\":4000,\"treasurySovereigns\":1000,\"maxMembers\":32,\"memberCount\":1,\"onlineCount\":1,\"leaderAccountId\":\"acc_1\"},\"members\":[{\"accountId\":\"acc_1\",\"username\":\"aether\",\"heroName\":\"Aether\",\"role\":\"leader\",\"heroLevel\":25,\"powerScore\":1500,\"contributionXp\":1000,\"donatedSovereigns\":1000,\"isOnline\":true}]}"
                        };
                    }
                    return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"onlineCount\":14,\"messages\":[]}" };
                }
            };

            var api = new OnlineSocialApiClient("https://api.planetdiscover.test", http);
            var svc = new OnlineSocialService(api, () => "tok_valid_bearer_1234567890", () => "acc_1", blockingForTests: true);

            bool tradeSent = false;
            svc.SendChatMessage(OnlineChatChannel.Trade, "Vendo Sabre", "w1m_t2_sabre_foton", "Sabre de Fótons Safira", 1800, (ok, _) => tradeSent = ok);
            Assert.IsTrue(tradeSent);
            Assert.IsTrue(svc.IsOnlineConnected);
            Assert.AreEqual(14, svc.OnlinePlayerCount);
            Assert.AreEqual(1, svc.GetMessages(OnlineChatChannel.Trade).Count);
            Assert.AreEqual(1800, svc.GetMessages(OnlineChatChannel.Trade)[0].TradePrice);

            bool created = false;
            svc.CreateClan("Ordem Solar", "SOL", "crest_clan_solar_crown", "#FFD166", "Clã estelar", ClanRecruitmentMode.Open, (ok, _) => created = ok);
            Assert.IsTrue(created);
            Assert.IsTrue(svc.CurrentClanState.InClan);
            Assert.AreEqual("SOL", svc.CurrentClanState.Clan.Tag);
            Assert.AreEqual(ClanRole.Leader, svc.CurrentClanState.MyRole);

            bool donated = false;
            svc.DonateToClan(1000, (ok, _) => donated = ok);
            Assert.IsTrue(donated);
            Assert.AreEqual(2, svc.CurrentClanState.Clan.Level);
            Assert.AreEqual(1000, svc.CurrentClanState.Clan.TreasurySovereigns);
        }

        [Test]
        public void OfflineFallback_SupportsLocalClanCreationDonationAndAllThreeChatTabs()
        {
            var http = new FakeTransport(); // Status 0 = offline
            var api = new OnlineSocialApiClient("https://offline.test", http);
            var svc = new OnlineSocialService(api, () => null, () => "local_tester", blockingForTests: true);

            bool chatOk = false, tradeOk = false, clanBlockedOk = true, clanCreated = false, clanMsgOk = false;
            svc.SendChatMessage(OnlineChatChannel.Chat, "Teste global local", done: (ok, _) => chatOk = ok);
            svc.SendChatMessage(OnlineChatChannel.Trade, "Vendo Poção", "pot_heal", "Poção de Vida", 50, (ok, _) => tradeOk = ok);
            svc.SendChatMessage(OnlineChatChannel.Clan, "Sem clã ainda", done: (ok, _) => clanBlockedOk = ok);

            Assert.IsTrue(chatOk);
            Assert.IsTrue(tradeOk);
            Assert.IsFalse(clanBlockedOk, "Canal CLAN deve exigir vínculo a um Clã.");

            svc.CreateClan("Aliança Local", "LOC", "crest_clan_aether_shield", "#38E8FF", "Teste", ClanRecruitmentMode.Open, (ok, _) => clanCreated = ok);
            Assert.IsTrue(clanCreated);
            Assert.IsTrue(svc.CurrentClanState.InClan);

            svc.SendChatMessage(OnlineChatChannel.Clan, "Agora temos clã!", done: (ok, _) => clanMsgOk = ok);
            Assert.IsTrue(clanMsgOk);
            Assert.GreaterOrEqual(svc.GetMessages(OnlineChatChannel.Clan).Count, 2);
        }

        [Test]
        public void GlobalOnlineChatOverlay_CollapseToggle_MaintainsCleanState()
        {
            var http = new FakeTransport();
            var api = new OnlineSocialApiClient("https://offline.test", http);
            var svc = new OnlineSocialService(api, () => null, () => "ui_tester", blockingForTests: true);
            var overlay = GlobalOnlineChatOverlay.EnsureActive(null, svc);
            try
            {
                Assert.IsTrue(overlay.IsCollapsed, "Chat Global deve iniciar minimizado por padrão ao começar o jogo.");
                Assert.IsFalse(overlay.IsExpandedWide);
                overlay.SetExpandedWide(true);
                Assert.IsFalse(overlay.IsCollapsed);
                Assert.IsTrue(overlay.IsExpandedWide);
                overlay.SetCollapsed(true);
                Assert.IsTrue(overlay.IsCollapsed);
                overlay.SwitchToChannel(OnlineChatChannel.Trade, expandIfCollapsed: true);
                Assert.IsFalse(overlay.IsCollapsed);
                Assert.AreEqual(OnlineChatChannel.Trade, overlay.ActiveChannel);
                overlay.SetExpandedWide(false);
                Assert.IsFalse(overlay.IsExpandedWide);
            }
            finally
            {
                if (overlay != null)
                    UnityEngine.Object.DestroyImmediate(overlay.gameObject);
            }
        }

        [Test]
        public void FactionConflictRules_ComputesRanksSynergyAndDefaultSectorsCleanly()
        {
            Assert.AreEqual(5, FactionConflictRules.Factions.Length);
            Assert.AreEqual("terran_union", FactionConflictRules.NormalizeFactionId("TerranUnion"));
            Assert.AreEqual("aqua_guild", FactionConflictRules.NormalizeFactionId("AquaGuild"));
            Assert.AreEqual("pyro_forge", FactionConflictRules.NormalizeFactionId("PyroForge"));
            Assert.AreEqual("crystal_conclave", FactionConflictRules.NormalizeFactionId("CrystalConclave"));
            Assert.AreEqual("nomad_freefolk", FactionConflictRules.NormalizeFactionId("NomadFreefolk"));

            var r0 = FactionConflictRules.ComputeWarRank(0, out int next0);
            Assert.AreEqual("recruit", r0.RankId);
            Assert.AreEqual(300, next0);

            var rMax = FactionConflictRules.ComputeWarRank(15000, out _);
            Assert.AreEqual("war_sovereign", rMax.RankId);

            FactionConflictRules.ComputeContributionRewards(
                FactionContributionActionType.Skirmish, 0, clanSynergy: false,
                out int infBase, out int meritBase, out int warPts);
            FactionConflictRules.ComputeContributionRewards(
                FactionContributionActionType.Skirmish, 0, clanSynergy: true,
                out int infSyn, out int meritSyn, out _);

            Assert.AreEqual(60, infBase);
            Assert.AreEqual(40, meritBase);
            Assert.AreEqual(35, warPts);
            Assert.AreEqual(75, infSyn, "Sinergia Clã+Facção deve aplicar +25%.");
            Assert.AreEqual(50, meritSyn);

            var ov = FactionConflictRules.CreateDefaultLocalOverview();
            Assert.AreEqual(6, ov.Sectors.Count);
            Assert.AreEqual(5, ov.Factions.Count);
        }

        [Test]
        public void OnlineSocialService_RecoversFrom404RouteNotFoundWithoutBreakingClanJoin()
        {
            // Simula VPS desatualizada respondendo 404 genérico {"ok":false,"error":"Rota não encontrada"}
            var http = new FakeTransport
            {
                Responder = _ => new VpsHttpResponse
                {
                    Status = 404,
                    Body = "{\"ok\":false,\"error\":\"Rota não encontrada\"}"
                }
            };

            var api = new OnlineSocialApiClient("https://legacy-vps.planetdiscover.test", http);
            var svc = new OnlineSocialService(api, () => "tok_valid_bearer_1234567890", () => "acc_legacy", blockingForTests: true);

            string lastToast = "";
            bool lastToastError = false;
            svc.OnStatusToast += (msg, isErr) => { lastToast = msg; lastToastError = isErr; };

            svc.SearchClans("");
            Assert.IsFalse(svc.IsOnlineConnected);
            Assert.GreaterOrEqual(svc.BrowsedClans.Count, 5);

            bool joined = false;
            svc.JoinClan("local_clan_nova", done: (ok, _) => joined = ok);
            Assert.IsTrue(joined, "Entrar em clã local após 404 genérico da VPS não pode falhar com 'Rota não encontrada'.");
            Assert.IsFalse(lastToastError);
            Assert.IsFalse(lastToast.Contains("Rota não encontrada"));
            Assert.IsTrue(svc.CurrentClanState.InClan);
            Assert.AreEqual("NOVA", svc.CurrentClanState.Clan.Tag);
        }

        [Test]
        public void OnlineSocialService_CommunicatesOverHttpForFactionConflictAndClanWars()
        {
            var http = new FakeTransport
            {
                Responder = req =>
                {
                    Assert.AreEqual("tok_valid_bearer_1234567890", req.BearerToken);
                    if (req.Url.Contains("/api/factions/pledge"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 200,
                            Body = "{\"ok\":true,\"message\":\"Lealdade jurada!\",\"season\":{\"seasonId\":\"season_1\",\"seasonNumber\":1,\"title\":\"Temporada I\"},\"playerProfile\":{\"hasPledged\":true,\"factionId\":\"pyro_forge\",\"factionName\":\"Forja Vulcânica de Pyros\",\"seasonMerit\":0,\"rankId\":\"recruit\",\"rankLabel\":\"Recruta\",\"nextRankMerit\":300},\"factions\":[],\"sectors\":[]}"
                        };
                    }
                    if (req.Url.Contains("/api/factions/sectors/sector_aether_citadel/contribute"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 200,
                            Body = "{\"ok\":true,\"message\":\"Contribuição registrada!\",\"season\":{\"seasonId\":\"season_1\",\"seasonNumber\":1,\"title\":\"Temporada I\"},\"playerProfile\":{\"hasPledged\":true,\"factionId\":\"pyro_forge\",\"factionName\":\"Forja Vulcânica de Pyros\",\"seasonMerit\":120,\"rankId\":\"recruit\",\"rankLabel\":\"Recruta\",\"nextRankMerit\":300,\"hasClanSynergy\":true},\"factions\":[],\"sectors\":[]}"
                        };
                    }
                    if (req.Url.EndsWith("/api/clans", StringComparison.Ordinal) && req.Method == "POST")
                    {
                        return new VpsHttpResponse
                        {
                            Status = 201,
                            Body = "{\"ok\":true,\"inClan\":true,\"myRole\":\"leader\",\"onlineCount\":8,\"clan\":{\"clanId\":\"clan_pyro_1\",\"name\":\"Forja Suprema\",\"tag\":\"FSP\",\"factionId\":\"pyro_forge\",\"level\":1,\"xp\":0,\"nextLevelXp\":1000,\"treasurySovereigns\":2000,\"maxMembers\":30,\"memberCount\":1,\"onlineCount\":1,\"leaderAccountId\":\"acc_1\"},\"members\":[]}"
                        };
                    }
                    if (req.Url.Contains("/api/clans/wars/declare"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 201,
                            Body = "{\"ok\":true,\"message\":\"Desafio enviado!\",\"war\":{\"warId\":77,\"status\":\"pending\",\"attackerClanId\":\"clan_pyro_1\",\"attackerTag\":\"FSP\",\"defenderClanId\":\"clan_rival\",\"defenderTag\":\"RIV\",\"wagerSovereigns\":500,\"targetScore\":300}}"
                        };
                    }
                    if (req.Url.Contains("/api/clans/wars/77/score"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 200,
                            Body = "{\"ok\":true,\"pointsAdded\":85,\"warFinished\":false,\"war\":{\"warId\":77,\"status\":\"active\",\"attackerClanId\":\"clan_pyro_1\",\"attackerTag\":\"FSP\",\"defenderClanId\":\"clan_rival\",\"defenderTag\":\"RIV\",\"attackerScore\":85,\"defenderScore\":0,\"targetScore\":300}}"
                        };
                    }
                    if (req.Url.Contains("/api/clans/faction"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 200,
                            Body = "{\"ok\":true,\"clanId\":\"clan_pyro_1\",\"factionId\":\"aqua_guild\",\"factionName\":\"Guilda Oceânica de Vael-Mora\"}"
                        };
                    }
                    return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true,\"wars\":[],\"clans\":[],\"activities\":[],\"messages\":[]}" };
                }
            };

            var api = new OnlineSocialApiClient("https://api.planetdiscover.test", http);
            var svc = new OnlineSocialService(api, () => "tok_valid_bearer_1234567890", () => "acc_1", blockingForTests: true);

            bool pledged = false;
            svc.PledgeFaction("pyro_forge", (ok, _) => pledged = ok);
            Assert.IsTrue(pledged);
            Assert.AreEqual("pyro_forge", svc.CurrentFactionOverview.PlayerProfile.FactionId);

            bool contribOk = false;
            svc.ContributeToSector("sector_aether_citadel", FactionContributionActionType.Skirmish, 0, (ok, _) => contribOk = ok);
            Assert.IsTrue(contribOk);
            Assert.AreEqual(120, svc.CurrentFactionOverview.PlayerProfile.SeasonMerit);

            bool clanOk = false;
            svc.CreateClan("Forja Suprema", "FSP", "crest_clan_aether_shield", "#FF6B35", "Teste", ClanRecruitmentMode.Open, (ok, _) => clanOk = ok, "pyro_forge");
            Assert.IsTrue(clanOk);
            Assert.AreEqual("pyro_forge", svc.CurrentClanState.Clan.FactionId);

            bool warDeclared = false;
            svc.DeclareClanWar("clan_rival", 500, 300, 24, (ok, _) => warDeclared = ok);
            Assert.IsTrue(warDeclared);
            Assert.AreEqual(1, svc.ClanWars.Count);
            Assert.AreEqual(77L, svc.ClanWars[0].WarId);

            bool scored = false;
            svc.SubmitClanWarScore(77L, FactionContributionActionType.Raid, (ok, _) => scored = ok);
            Assert.IsTrue(scored);
            Assert.AreEqual(85, svc.ClanWars[0].AttackerScore);

            bool facSwitched = false;
            svc.SetClanFaction("aqua_guild", (ok, _) => facSwitched = ok);
            Assert.IsTrue(facSwitched);
            Assert.AreEqual("aqua_guild", svc.CurrentClanState.Clan.FactionId);
        }

        [Test]
        public void OfflineFallback_SupportsFullFactionConflictSectorCaptureAndClanWarLifecycle()
        {
            var http = new FakeTransport();
            var api = new OnlineSocialApiClient("https://offline.test", http);
            var svc = new OnlineSocialService(api, () => null, () => "local_warlord", blockingForTests: true);

            bool pledged = false;
            svc.PledgeFaction("crystal_conclave", (ok, _) => pledged = ok);
            Assert.IsTrue(pledged);

            bool created = false;
            svc.CreateClan("Conclave Local", "CNCL", "crest_clan_aether_shield", "#B983FF", "Guerra local", ClanRecruitmentMode.Open, (ok, _) => created = ok, "crystal_conclave");
            Assert.IsTrue(created);
            Assert.IsTrue(svc.CurrentFactionOverview.PlayerProfile.HasClanSynergy);

            // 3 envios de suprimentos de 2000 Sob. na Cidadela Neutra (meta 1200) -> 3 * 438 = 1314 -> Captura!
            for (int i = 0; i < 3; i++)
                svc.ContributeToSector("sector_aether_citadel", FactionContributionActionType.SupplyDrop, 2000);

            var citadel = svc.CurrentFactionOverview.Sectors.Find(s => s.SectorId == "sector_aether_citadel");
            Assert.IsNotNull(citadel);
            Assert.AreEqual("crystal_conclave", citadel.ControllingFactionId);
            Assert.AreEqual("CNCL", citadel.ControllingClanTag);
            Assert.AreEqual(1, svc.CurrentClanState.Clan.TerritoriesHeld);

            // Doar para o cofre e declarar Guerra contra local_clan_anu com aposta de 500
            svc.DonateToClan(1000);
            bool warOk = false;
            svc.DeclareClanWar("local_clan_anu", 500, 150, 24, (ok, _) => warOk = ok);
            Assert.IsTrue(warOk);
            Assert.AreEqual(1, svc.ClanWars.Count);
            long wid = svc.ClanWars[0].WarId;

            // Marcar 2 raids (2 * 85 = 170 >= 150) -> Vitória!
            svc.SubmitClanWarScore(wid, FactionContributionActionType.Raid);
            svc.SubmitClanWarScore(wid, FactionContributionActionType.Raid);

            Assert.AreEqual(ClanWarStatus.Finished, svc.ClanWars[0].Status);
            Assert.AreEqual(svc.CurrentClanState.Clan.ClanId, svc.ClanWars[0].WinnerClanId);
            Assert.AreEqual(1, svc.CurrentClanState.Clan.WarWins);
            Assert.AreEqual(1500, svc.CurrentClanState.Clan.TreasurySovereigns);
            Assert.GreaterOrEqual(svc.ClanActivityLog.Count, 3);
        }

        [Test]
        public void GlobalOnlineChatOverlay_ClampDockPosition_KeepsChatInsideScreenInAllModes()
        {
            var panel1080 = new Vector2(1920f, 1080f);
            Vector2 normalSize = GlobalOnlineChatOverlay.GetExpectedDockSize(collapsed: false, expandedWide: false, panel1080);
            Assert.AreEqual(GlobalOnlineChatOverlay.DefaultDockWidth, normalSize.x, 0.01f);
            Assert.AreEqual(GlobalOnlineChatOverlay.DefaultDockHeight, normalSize.y, 0.01f);

            Vector2 wideSize = GlobalOnlineChatOverlay.GetExpectedDockSize(collapsed: false, expandedWide: true, panel1080);
            Assert.AreEqual(GlobalOnlineChatOverlay.WideDockWidth, wideSize.x, 0.01f);
            Assert.AreEqual(GlobalOnlineChatOverlay.WideDockHeight, wideSize.y, 0.01f);

            Vector2 collapsedSize = GlobalOnlineChatOverlay.GetExpectedDockSize(collapsed: true, expandedWide: true, panel1080);
            Assert.AreEqual(GlobalOnlineChatOverlay.CollapsedDockWidth, collapsedSize.x, 0.01f);
            Assert.AreEqual(GlobalOnlineChatOverlay.CollapsedDockHeight, collapsedSize.y, 0.01f);

            Vector2 clampedNeg = GlobalOnlineChatOverlay.ClampDockPosition(new Vector2(-240f, -90f), normalSize, panel1080);
            Assert.AreEqual(GlobalOnlineChatOverlay.ScreenMarginPx, clampedNeg.x, 0.01f);
            Assert.AreEqual(GlobalOnlineChatOverlay.ScreenMarginPx, clampedNeg.y, 0.01f);

            Vector2 clampedOverflow = GlobalOnlineChatOverlay.ClampDockPosition(new Vector2(3000f, 2000f), wideSize, panel1080);
            Assert.AreEqual(panel1080.x - wideSize.x - GlobalOnlineChatOverlay.ScreenMarginPx, clampedOverflow.x, 0.01f);
            Assert.AreEqual(panel1080.y - wideSize.y - GlobalOnlineChatOverlay.ScreenMarginPx, clampedOverflow.y, 0.01f);

            Vector2 centerPos = GlobalOnlineChatOverlay.ClampDockPosition(new Vector2(700f, 180f), normalSize, panel1080);
            Assert.AreEqual(700f, centerPos.x, 0.01f);
            Assert.AreEqual(180f, centerPos.y, 0.01f);

            // Também limita o tamanho esperado proporcionalmente em viewports reduzidos
            var smallPanel = new Vector2(640f, 480f);
            Vector2 smallWide = GlobalOnlineChatOverlay.GetExpectedDockSize(collapsed: false, expandedWide: true, smallPanel);
            Assert.LessOrEqual(smallWide.x, smallPanel.x * 0.92f + 0.01f);
            Assert.LessOrEqual(smallWide.y, smallPanel.y * 0.76f + 0.01f);
        }

        [Test]
        public void GlobalOnlineChatOverlay_FreeRepositioning_ReclampsOnExpandAndResetsCleanly()
        {
            var http = new FakeTransport();
            var api = new OnlineSocialApiClient("https://offline.test", http);
            var svc = new OnlineSocialService(api, () => null, () => "drag_tester", blockingForTests: true);
            var overlay = GlobalOnlineChatOverlay.EnsureActive(null, svc);
            try
            {
                overlay.ResetDockPosition(persist: false);
                Assert.IsFalse(overlay.HasCustomPosition);
                Assert.IsTrue(overlay.IsOccupyingDefaultBottomLeft);

                // Move o ícone compacto escondido para o canto superior direito (fora da área inferior esquerda)
                overlay.SetCustomPosition(new Vector2(1880f, 24f), persist: false);
                Assert.IsTrue(overlay.HasCustomPosition);
                Assert.IsFalse(overlay.IsOccupyingDefaultBottomLeft);
                Assert.LessOrEqual(overlay.CustomDockPosition.x, 1920f - GlobalOnlineChatOverlay.CollapsedDockWidth - GlobalOnlineChatOverlay.ScreenMarginPx + 0.01f);
                Assert.AreEqual(24f, overlay.CustomDockPosition.y, 0.01f);

                // Ao abrir o chat no tamanho padrão, deve re-clampar automaticamente sem sair da borda direita
                overlay.SetCollapsed(false);
                Assert.LessOrEqual(overlay.CustomDockPosition.x, 1920f - GlobalOnlineChatOverlay.DefaultDockWidth - GlobalOnlineChatOverlay.ScreenMarginPx + 0.01f);

                // Ao ampliar (modo wide), deve re-clampar automaticamente sem sair da borda direita
                overlay.SetExpandedWide(true);
                Assert.LessOrEqual(overlay.CustomDockPosition.x, 1920f - GlobalOnlineChatOverlay.WideDockWidth - GlobalOnlineChatOverlay.ScreenMarginPx + 0.01f);

                // Esconde no ícone compacto, encosta no rodapé direito e reexpande: deve subir automaticamente para caber inteiro
                overlay.SetCollapsed(true);
                overlay.SetCustomPosition(new Vector2(1870f, 1060f), persist: false);
                Assert.LessOrEqual(overlay.CustomDockPosition.y, 1080f - GlobalOnlineChatOverlay.CollapsedDockHeight - GlobalOnlineChatOverlay.ScreenMarginPx + 0.01f);

                overlay.SetCollapsed(false);
                Assert.LessOrEqual(overlay.CustomDockPosition.y, 1080f - GlobalOnlineChatOverlay.WideDockHeight - GlobalOnlineChatOverlay.ScreenMarginPx + 0.01f);

                // Reset retorna ao padrão inferior esquerdo
                overlay.ResetDockPosition(persist: false);
                Assert.IsFalse(overlay.HasCustomPosition);
                Assert.IsTrue(overlay.IsOccupyingDefaultBottomLeft);
            }
            finally
            {
                if (overlay != null)
                    UnityEngine.Object.DestroyImmediate(overlay.gameObject);
            }
        }

        [Test]
        public void SplitCharacterModal_ClanTab_ReplacesItemsTabWithExclusiveArtUssAndLiveOrganization()
        {
            // 1. Todas as 5 artes exclusivas da aba CLÃ + folha USS dedicada devem carregar via Resources
            var tabIcon = Resources.Load<Texture2D>(SplitCharacterModalPanel.ClanTabIconResource);
            Assert.IsNotNull(tabIcon, "Ícone exclusivo da aba CLÃ (tab_clan_icon) deve existir em Resources.");
            Assert.AreEqual(tabIcon.width, tabIcon.height, "Ícone da aba CLÃ deve ser quadrado.");

            Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ClanBackdropResource),
                "Fundo exclusivo do Santuário dos Clãs (bg_clan_citadel_sanctuary) deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ClanMedallionFrameResource),
                "Moldura octogonal do medalhão (frame_clan_crest_medallion) deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ClanBannerHeaderFrameResource),
                "Moldura do estandarte oficial (frame_clan_banner_header) deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ClanOrnateCardFrameResource),
                "Moldura 9-slice dos cards do Clã (frame_clan_card_ornate) deve existir.");

            var clanUss = Resources.Load<StyleSheet>(SplitCharacterModalPanel.ClanStylesheetResource);
            Assert.IsNotNull(clanUss, "Folha de estilos exclusiva UI/ClanOrganizationTab.uss deve existir em Resources.");

            // 2. A 3ª aba da Ficha (CharacterModalTab.Clan == 2) substitui ITENS e monta toda a UI do Clã
            var holder = new GameObject("SplitClanTabTestHost");
            try
            {
                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui);

                modal.Open(CharacterModalTab.Clan);
                Assert.AreEqual(CharacterModalTab.Clan, modal.ActiveTab);

                // Verifica rótulo da 3ª aba na barra superior: CLÃ / Organização (nunca ITENS)
                var tabsBar = ui.Root.Q("character_sidebar_tabs");
                Assert.IsNotNull(tabsBar);
                Assert.GreaterOrEqual(tabsBar.childCount, 3);
                var thirdTab = tabsBar.ElementAt(2);
                Assert.AreEqual("CLÃ", thirdTab.Q<Label>("character_tab_label")?.text);
                Assert.AreEqual("Organização", thirdTab.Q<Label>("character_tab_subtitle")?.text);

                // Estrutura exclusiva montada e antiga aba ITENS ausente
                var root = ui.Root.Q("clan_organization_root");
                Assert.IsNotNull(root, "Raiz exclusiva clan_organization_root deve estar montada.");
                Assert.IsNotNull(root.Q("clan_tab_backdrop"), "Fundo santuário do clã deve estar montado.");
                Assert.IsNotNull(root.Q("clan_hero_banner"), "Cabeçalho monumental do clã deve estar montado.");
                Assert.IsNotNull(root.Q("clan_subnav_bar"), "Barra de sub-navegação exclusiva deve estar montada.");
                Assert.IsNotNull(root.Q("clan_tab_content_scroll"), "Área de conteúdo rolável do clã deve estar montada.");
                Assert.IsNull(ui.Root.Q("consumables_title_row"), "Título antigo da aba ITENS não deve existir.");
                Assert.IsNull(ui.Root.Q("consumables_vitals_bar"), "Barra antiga de vitais de ITENS não deve existir.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void GlobalOnlineChatOverlay_CollapseButton_SupportsShiftAndAltModifierClicks_AndIsNonFocusable()
        {
            var http = new FakeTransport();
            var api = new OnlineSocialApiClient("https://offline.test", http);
            var svc = new OnlineSocialService(api, () => null, () => "space_chat_tester", blockingForTests: true);
            var overlay = GlobalOnlineChatOverlay.EnsureActive(null, svc);
            try
            {
                var btn = overlay.CollapseButton;
                var mini = overlay.MiniLauncherButton;
                Assert.IsNotNull(btn, "Botão de esconder do chat precisa existir.");
                Assert.IsNotNull(mini, "Pequeno ícone móvel de reabrir o chat precisa existir.");
                Assert.IsFalse(btn.focusable, "Botão de esconder não pode manter foco para [ESPAÇO] no Voo Espacial não reabrir o chat.");
                Assert.IsFalse(mini.focusable, "Ícone móvel de abrir chat não pode manter foco para [ESPAÇO].");

                foreach (var targetBtn in new[] { btn, mini })
                {
                    bool hasShift = false;
                    bool hasAlt = false;
                    bool hasShiftAlt = false;
                    foreach (var act in targetBtn.clickable.activators)
                    {
                        if (act.button != UnityEngine.UIElements.MouseButton.LeftMouse) continue;
                        if (act.modifiers == EventModifiers.Shift) hasShift = true;
                        if (act.modifiers == EventModifiers.Alt) hasAlt = true;
                        if (act.modifiers == (EventModifiers.Shift | EventModifiers.Alt)) hasShiftAlt = true;
                    }

                    Assert.IsTrue(hasShift, $"{targetBtn.name} precisa aceitar SHIFT+Clique (modo cursor livre da nave).");
                    Assert.IsTrue(hasAlt, $"{targetBtn.name} precisa aceitar ALT+Clique (modo cursor livre da nave).");
                    Assert.IsTrue(hasShiftAlt, $"{targetBtn.name} precisa aceitar SHIFT+ALT+Clique.");
                }

                // Escondido: apenas o pequeno ícone móvel fica visível
                overlay.SetCollapsed(true);
                Assert.IsTrue(overlay.IsCollapsed);
                Assert.AreEqual("", btn.text, "Botão esconder deve usar ícone PNG real (sem seta Unicode crua).");
                Assert.AreEqual(DisplayStyle.Flex, mini.style.display.value);

                // Aberto: ícone móvel some e auto fade-out atua progressivamente quando inativo
                overlay.SetCollapsed(false);
                Assert.IsFalse(overlay.IsCollapsed);
                Assert.AreEqual(DisplayStyle.None, mini.style.display.value);
                Assert.AreEqual(1f, overlay.CurrentChromeAlpha, 0.01f);
                Assert.AreEqual(1f, overlay.CurrentFeedAlpha, 0.01f);

                // Após ChromeIdleFadeDelaySeconds + ~1s: chrome some, feed limpo continua legível
                overlay.StepAutoFadeForTests(GlobalOnlineChatOverlay.ChromeIdleFadeDelaySeconds + 1.5f);
                Assert.Less(overlay.CurrentChromeAlpha, 0.05f, "Cabeçalho e barra de entrada devem fazer fade-out quando o chat não está em uso.");
                Assert.Greater(overlay.CurrentFeedAlpha, 0.90f, "Mensagens flutuantes devem continuar legíveis antes do fade-out final.");

                // Após FeedIdleFadeDelaySeconds + ~1s: feed também faz fade-out completo
                overlay.StepAutoFadeForTests(GlobalOnlineChatOverlay.FeedIdleFadeDelaySeconds);
                Assert.IsTrue(overlay.IsIdleFaded, "Chat aberto sem uso deve fazer fade-out completo automaticamente.");

                // Atividade do jogador acorda imediatamente chrome e feed
                overlay.NotifyUserActivity(includeChrome: true);
                overlay.StepAutoFadeForTests(0.5f);
                Assert.Greater(overlay.CurrentChromeAlpha, 0.95f);
                Assert.Greater(overlay.CurrentFeedAlpha, 0.95f);
            }
            finally
            {
                if (overlay != null)
                    UnityEngine.Object.DestroyImmediate(overlay.gameObject);
            }
        }
    }
}
