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
    }
}
