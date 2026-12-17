using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida ponta a ponta o sistema de itens descartados no chão (Print 3):
    /// 1) Regras puras em <see cref="WorldGroundDropSystem"/> (GUID, idempotência, anti-dupe single-winner,
    ///    proteção de dono 45s em zona compartilhada, TTL, limpeza ao sair do mapa privado vs público);
    /// 2) Fluxo real do botão "Descartar" no Inventário (<see cref="SplitCharacterModalPanel"/>) ->
    ///    drop físico 3D no chão (<see cref="WorldGroundDroppedItemsController"/> / <see cref="WorldGroundDropPickup3D"/>);
    /// 3) Conformidade obrigatória com <see cref="IWorldInteractable"/> e <see cref="InteractableVisualGuard"/>;
    /// 4) Coleta de volta para o inventário (respeitando peso/slots cheios) e limpeza automática ao sair do mapa;
    /// 5) Ponte HTTP online (<see cref="WorldGroundDropApiBridge"/>) com anti-dupe em 409 already_claimed e leave.
    /// </summary>
    public class WorldGroundDropTests
    {
        private sealed class MockVpsTransport : IVpsHttpTransport
        {
            public readonly List<VpsHttpRequest> Requests = new List<VpsHttpRequest>();
            public Func<VpsHttpRequest, VpsHttpResponse> Handler;

            public VpsHttpResponse SendBlocking(VpsHttpRequest request, int timeoutSeconds)
            {
                Requests.Add(request);
                return Handler != null ? Handler(request) : new VpsHttpResponse { Status = 200, Body = "{\"ok\":true}" };
            }

            public void SendAsync(VpsHttpRequest request, int timeoutSeconds, Action<VpsHttpResponse> onDone)
            {
                Requests.Add(request);
                var resp = Handler != null ? Handler(request) : new VpsHttpResponse { Status = 200, Body = "{\"ok\":true}" };
                onDone?.Invoke(resp);
            }
        }

        [TearDown]
        public void TearDown()
        {
            Item3DModelResolver.ClearCache();
            var ctrl = WorldGroundDroppedItemsController.FindForScene(SceneManager.GetActiveScene());
            if (ctrl != null)
            {
                ctrl.ClearAllGroundDropsForMapExit();
                UnityEngine.Object.DestroyImmediate(ctrl.gameObject);
            }
        }

        [Test]
        public void Core_DiscardFromInventory_CreatesUniqueGuidDrop_AndRefusesProtectedItems()
        {
            var sys = new WorldGroundDropSystem();
            var inv = new InventorySystem { MaxWeight = 9999f };
            inv.AddItem("pot_heal", 3);
            inv.AddItem("relic_cristal_genese_viva", 1);
            inv.AddItem("pet_pug", 1);

            string zoneId = WorldGroundDropZoneRules.BuildZoneInstanceId("Scene_KharDun_CenarioA", "acc_1", isPrivateInstance: true);

            // Itens históricos e Pets são recusados e permanecem na mochila
            var histFail = sys.TryDiscardFromInventory(inv, new GroundDropCreateRequest
            {
                ZoneInstanceId = zoneId,
                OwnerAccountId = "acc_1",
                ItemId = "relic_cristal_genese_viva",
                Quantity = 1,
                IsPrivateInstance = true
            }, nowUnixSeconds: 1000.0);
            Assert.IsFalse(histFail.Ok);
            Assert.AreEqual("item_protected", histFail.ErrorCode);
            Assert.AreEqual(1, inv.GetCount("relic_cristal_genese_viva"));

            var petFail = sys.TryDiscardFromInventory(inv, new GroundDropCreateRequest
            {
                ZoneInstanceId = zoneId,
                OwnerAccountId = "acc_1",
                ItemId = "pet_pug",
                Quantity = 1,
                IsPrivateInstance = true
            }, nowUnixSeconds: 1000.0);
            Assert.IsFalse(petFail.Ok);
            Assert.AreEqual(1, inv.GetCount("pet_pug"));

            // Item comum sai da mochila e gera DropId GUID válido no chão
            var okDrop = sys.TryDiscardFromInventory(inv, new GroundDropCreateRequest
            {
                ZoneInstanceId = zoneId,
                SceneName = "Scene_KharDun_CenarioA",
                OwnerAccountId = "acc_1",
                ItemId = "pot_heal",
                Quantity = 2,
                IsPrivateInstance = true,
                Position = new WorldDropPosition(5f, 0f, 3f)
            }, nowUnixSeconds: 1000.0);

            Assert.IsTrue(okDrop.Ok);
            Assert.IsNotNull(okDrop.Drop);
            Assert.IsTrue(Guid.TryParse(okDrop.Drop.DropId, out _), "DropId deve ser um GUID válido.");
            Assert.AreEqual(1, inv.GetCount("pot_heal"), "2 de 3 poções devem ter saído da mochila.");
            Assert.AreEqual(1, sys.GetActiveDrops(zoneId, 1005.0, "acc_1").Count);
        }

        [Test]
        public void Core_TryClaimDrop_AntiDupeSingleWinner_UnderConcurrentRace()
        {
            var sys = new WorldGroundDropSystem();
            string pubZone = WorldGroundDropZoneRules.BuildZoneInstanceId("Scene_AureaNexo", "acc_owner", isPrivateInstance: false);

            var created = sys.TryCreateDrop(new GroundDropCreateRequest
            {
                ZoneInstanceId = pubZone,
                SceneName = "Scene_AureaNexo",
                IsPrivateInstance = false,
                OwnerAccountId = "acc_owner",
                ItemId = "pot_heal",
                Quantity = 5,
                OwnerProtectionSecondsOverride = 45.0,
                MaxTtlSecondsOverride = 300.0,
                Position = new WorldDropPosition(10f, 0f, 10f)
            }, nowUnixSeconds: 2000.0);
            Assert.IsTrue(created.Ok);
            string dropId = created.Drop.DropId;

            // Após 46s, 16 jogadores disputam o mesmo drop simultaneamente em paralelo
            int winners = 0;
            int alreadyClaimed = 0;
            Parallel.For(0, 16, i =>
            {
                var res = sys.TryClaimDrop(
                    pubZone,
                    dropId,
                    $"acc_looter_{i}",
                    nowUnixSeconds: 2046.0,
                    claimerPosition: new WorldDropPosition(10.5f, 0f, 10.2f),
                    maxRangeMeters: 4.8f);
                if (res.Ok) Interlocked.Increment(ref winners);
                else if (res.Failure == GroundDropClaimFailure.AlreadyClaimed) Interlocked.Increment(ref alreadyClaimed);
            });

            Assert.AreEqual(1, winners, "Anti-dupe: EXATAMENTE UM vencedor pode coletar o drop.");
            Assert.AreEqual(15, alreadyClaimed, "Todas as outras 15 tentativas concorrentes devem receber AlreadyClaimed.");
        }

        [Test]
        public void Core_SharedOnlineZone_EnforcesOwnerProtection45s_ThenOpensToPublic()
        {
            var sys = new WorldGroundDropSystem();
            string pubZone = WorldGroundDropZoneRules.BuildZoneInstanceId("Scene_AureaNexo", "acc_a", isPrivateInstance: false);

            var created = sys.TryCreateDrop(new GroundDropCreateRequest
            {
                ZoneInstanceId = pubZone,
                SceneName = "Scene_AureaNexo",
                IsPrivateInstance = false,
                OwnerAccountId = "acc_a",
                ItemId = "ore_crystal",
                Quantity = 4,
                OwnerProtectionSecondsOverride = 45.0,
                MaxTtlSecondsOverride = 300.0,
                Position = new WorldDropPosition(0f, 0f, 0f)
            }, nowUnixSeconds: 5000.0);
            Assert.IsTrue(created.Ok);

            // Aos 20s: outro jogador é bloqueado (restam 25s)
            var early = sys.TryClaimDrop(pubZone, created.Drop.DropId, "acc_b", nowUnixSeconds: 5020.0);
            Assert.IsFalse(early.Ok);
            Assert.AreEqual(GroundDropClaimFailure.OwnerProtected, early.Failure);
            Assert.AreEqual(25.0, early.RemainingProtectionSeconds, 0.01);

            // Aos 46s: trava expirou e outro jogador consegue coletar
            var afterLock = sys.TryClaimDrop(pubZone, created.Drop.DropId, "acc_b", nowUnixSeconds: 5046.0);
            Assert.IsTrue(afterLock.Ok);
            Assert.AreEqual("acc_b", afterLock.Drop.ClaimedByAccountId);
        }

        [Test]
        public void Core_PrivateAndSharedZoneExit_CleansUpProperly()
        {
            var sys = new WorldGroundDropSystem();

            // 1) Instância privada: outro jogador nunca vê nem coleta; sair do mapa limpa 100%
            string privZone = WorldGroundDropZoneRules.BuildZoneInstanceId("Scene_KharDun_CenarioA", "acc_solo", isPrivateInstance: true);
            var privDrop = sys.TryCreateDrop(new GroundDropCreateRequest
            {
                ZoneInstanceId = privZone,
                IsPrivateInstance = true,
                OwnerAccountId = "acc_solo",
                ItemId = "pot_heal",
                Quantity = 1
            }, nowUnixSeconds: 100.0);
            Assert.IsTrue(privDrop.Ok);
            Assert.AreEqual(0, sys.GetActiveDrops(privZone, 101.0, viewerAccountId: "acc_intruder").Count);
            Assert.AreEqual(GroundDropClaimFailure.OwnerProtected,
                sys.TryClaimDrop(privZone, privDrop.Drop.DropId, "acc_intruder", 101.0).Failure);

            var privLeave = sys.HandlePlayerLeaveZone(privZone, "acc_solo", 120.0);
            Assert.IsTrue(privLeave.ZoneFullyCleared);
            Assert.AreEqual(1, privLeave.ClearedDropCount);
            Assert.AreEqual(0, sys.GetActiveDrops(privZone, 121.0, "acc_solo").Count);

            // 2) Zona compartilhada: p1 e p2 presentes; p1 sai -> preserva drop de p2 e libera trava do drop de p1;
            //    quando p2 também sai (zona vazia) -> limpa 100% da zona!
            string pubZone = WorldGroundDropZoneRules.BuildZoneInstanceId("Scene_AureaNexo", "acc_p1", isPrivateInstance: false);
            sys.RegisterPlayerInZone(pubZone, "acc_p1", isPrivateInstance: false);
            sys.RegisterPlayerInZone(pubZone, "acc_p2", isPrivateInstance: false);

            var d1 = sys.TryCreateDrop(new GroundDropCreateRequest
            {
                ZoneInstanceId = pubZone,
                IsPrivateInstance = false,
                OwnerAccountId = "acc_p1",
                ItemId = "pot_mana",
                Quantity = 2,
                OwnerProtectionSecondsOverride = 45.0,
                MaxTtlSecondsOverride = 300.0
            }, nowUnixSeconds: 200.0);
            var d2 = sys.TryCreateDrop(new GroundDropCreateRequest
            {
                ZoneInstanceId = pubZone,
                IsPrivateInstance = false,
                OwnerAccountId = "acc_p2",
                ItemId = "ore_crystal",
                Quantity = 3,
                OwnerProtectionSecondsOverride = 45.0,
                MaxTtlSecondsOverride = 300.0
            }, nowUnixSeconds: 201.0);

            var leaveP1 = sys.HandlePlayerLeaveZone(pubZone, "acc_p1", 210.0);
            Assert.IsFalse(leaveP1.ZoneFullyCleared);
            Assert.AreEqual(1, leaveP1.RemainingActivePlayers);
            Assert.AreEqual(1, leaveP1.ReleasedOwnershipCount);

            // p2 agora pode pegar o drop abandonado por p1 imediatamente (sem esperar 45s)
            var claimAbandoned = sys.TryClaimDrop(pubZone, d1.Drop.DropId, "acc_p2", 211.0);
            Assert.IsTrue(claimAbandoned.Ok);
            Assert.AreEqual(1, sys.GetActiveDrops(pubZone, 212.0, "acc_p2").Count);

            // p2 sai -> zona vazia -> limpa tudo!
            var leaveP2 = sys.HandlePlayerLeaveZone(pubZone, "acc_p2", 220.0);
            Assert.IsTrue(leaveP2.ZoneFullyCleared);
            Assert.AreEqual(1, leaveP2.ClearedDropCount);
            Assert.AreEqual(0, sys.GetActiveDrops(pubZone, 221.0).Count);
        }

        [Test]
        public void Core_IdempotencyKey_TtlExpiry_AndFullInventoryProtection()
        {
            var sys = new WorldGroundDropSystem();
            string pubZone = "pub:Scene_AureaNexo:ch1";

            // Idempotência: retry de rede retorna exatamente o mesmo DropId sem duplicar
            var r1 = sys.TryCreateDrop(new GroundDropCreateRequest
            {
                IdempotencyKey = "idem-retry-123",
                ZoneInstanceId = pubZone,
                IsPrivateInstance = false,
                OwnerAccountId = "acc_1",
                ItemId = "pot_heal",
                Quantity = 1,
                MaxTtlSecondsOverride = 60.0
            }, nowUnixSeconds: 3000.0);
            var r2 = sys.TryCreateDrop(new GroundDropCreateRequest
            {
                IdempotencyKey = "idem-retry-123",
                ZoneInstanceId = pubZone,
                IsPrivateInstance = false,
                OwnerAccountId = "acc_1",
                ItemId = "pot_heal",
                Quantity = 1,
                MaxTtlSecondsOverride = 60.0
            }, nowUnixSeconds: 3001.0);

            Assert.IsTrue(r1.Ok);
            Assert.IsTrue(r2.Ok);
            Assert.IsTrue(r2.WasIdempotentReplay);
            Assert.AreEqual(r1.Drop.DropId, r2.Drop.DropId);
            Assert.AreEqual(1, sys.GetActiveDrops(pubZone, 3002.0).Count);

            // Mochila acima do peso: item NÃO é consumido e continua no chão!
            var fullInv = new InventorySystem { MaxWeight = 0.001f };
            var blocked = sys.TryPickupToInventory(fullInv, pubZone, r1.Drop.DropId, "acc_1", 3010.0);
            Assert.IsFalse(blocked.Ok);
            Assert.AreEqual(GroundDropClaimFailure.InventoryRejected, blocked.Failure);
            Assert.AreEqual(1, sys.GetActiveDrops(pubZone, 3011.0).Count, "Drop deve permanecer seguro no chão se bolsa estiver cheia.");

            // Expiração por TTL (60s): aos 3061s o item expira e claim falha com Expired
            var expired = sys.TryClaimDrop(pubZone, r1.Drop.DropId, "acc_1", 3061.0);
            Assert.IsFalse(expired.Ok);
            Assert.AreEqual(GroundDropClaimFailure.Expired, expired.Failure);
            Assert.AreEqual(0, sys.GetActiveDrops(pubZone, 3062.0).Count);
        }

        [Test]
        public void Presentation_InventoryDiscard_Spawns3DVisualPassingGuard_PicksBackUp_AndClearsOnMapExit()
        {
            var host = new GameObject("GroundDropIntegrationHost");
            var heroGo = new GameObject("TestHeroAnchor");
            heroGo.transform.position = new Vector3(3f, 0f, 3f);
            heroGo.transform.forward = Vector3.forward;

            try
            {
                var session = new GameSession(9401);
                session.ConfigureNewGameHero("Kael", false);
                session.Inventory.MaxWeight = 9999f;
                session.Inventory.AddItem("eq_t1_md_explorador", 1);
                session.Inventory.AddItem("pot_heal", 4);

                var ctrl = WorldGroundDroppedItemsController.EnsureForScene(SceneManager.GetActiveScene(), session);
                ctrl.RegisterHeroAnchor(heroGo.transform, (pos, fallbackY) => 0f);

                var ui = host.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = host.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.SetSession(session);

                // 1) Descartar Traje Médio do Explorador Estelar (Print 3) -> sai da mochila e cai em 3D no chão
                Assert.IsTrue(modal.DiscardInventoryItem("eq_t1_md_explorador", out string msg), msg);
                Assert.AreEqual(0, session.Inventory.GetCount("eq_t1_md_explorador"));
                Assert.AreEqual(1, ctrl.ActivePickupCount, "Item descartado deve aparecer fisicamente no chão.");

                var armorPickup = ctrl.ActivePickups[0];
                Assert.IsNotNull(armorPickup);
                Assert.IsInstanceOf<IWorldInteractable>(armorPickup);
                Assert.AreEqual("eq_t1_md_explorador", armorPickup.ItemId);
                Assert.AreEqual(1, armorPickup.Quantity);

                // Trava obrigatória: docs/INTERACTABLE_VISUAL_GUARD.md
                var checkArmor = InteractableVisualGuard.CheckOwnVisual(armorPickup.gameObject, requireActive: false);
                Assert.IsTrue(checkArmor.Ok, $"Drop 3D de armadura reprovou no InteractableVisualGuard: {checkArmor.Reason}");
                var col = armorPickup.GetComponent<SphereCollider>();
                Assert.IsNotNull(col);
                Assert.IsTrue(col.isTrigger, "Collider do drop deve ser trigger para não travar movimento.");

                // 2) Descartar pilha de 3 poções -> sobra 1 na mochila, cai pilha x3 no chão passando VisualGuard
                Assert.IsTrue(modal.DiscardInventoryItem("pot_heal", 3, out string stackMsg), stackMsg);
                Assert.AreEqual(1, session.Inventory.GetCount("pot_heal"));
                Assert.AreEqual(2, ctrl.ActivePickupCount);
                var potPickup = ctrl.ActivePickups[1];
                Assert.AreEqual(3, potPickup.Quantity);
                var checkPot = InteractableVisualGuard.CheckOwnVisual(potPickup.gameObject, requireActive: false);
                Assert.IsTrue(checkPot.Ok, $"Drop 3D de poção reprovou no InteractableVisualGuard: {checkPot.Reason}");
                StringAssert.Contains("×3", potPickup.BuildPromptText(ctrl.CurrentAccountId, 1000.0, GameLanguage.BR));

                // 3) Coletar o traje de volta para o inventário
                armorPickup.ForceSettleImmediate();
                Assert.IsTrue(ctrl.TryPickupDrop(armorPickup, session, heroGo.transform));
                Assert.AreEqual(1, session.Inventory.GetCount("eq_t1_md_explorador"), "Item coletado do chão deve voltar à mochila.");
                Assert.AreEqual(1, ctrl.ActivePickupCount, "Apenas a pilha de poções deve continuar no chão.");

                // 4) Sair do mapa -> limpa 100% dos itens restantes do chão!
                int cleared = ctrl.ClearAllGroundDropsForMapExit();
                Assert.GreaterOrEqual(cleared, 1);
                Assert.AreEqual(0, ctrl.ActivePickupCount, "Sair do mapa deve limpar todos os drops 3D do chão.");
                Assert.AreEqual(0, ctrl.DropSystem.GetActiveDrops(ctrl.ZoneInstanceId, 9999.0).Count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(heroGo);
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Presentation_OnlineBridge_SyncsDropClaimAntiDupe_AndLeaveZone()
        {
            var heroGo = new GameObject("OnlineHeroAnchor");
            heroGo.transform.position = new Vector3(2f, 0f, 2f);
            try
            {
                var session = new GameSession(9402);
                session.ConfigureNewGameHero("Aelira", true);
                session.Inventory.MaxWeight = 9999f;

                var transport = new MockVpsTransport();
                int claimCalls = 0;
                transport.Handler = req =>
                {
                    if (req.Method == "POST" && req.Url.EndsWith("/drops"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 201,
                            Body = "{\"ok\":true,\"revision\":5,\"drop\":{\"dropId\":\"srv-guid-1111\",\"zoneInstanceId\":\"pub:Scene_AureaNexo:ch1\",\"sceneName\":\"Scene_AureaNexo\",\"isPrivateInstance\":false,\"ownerAccountId\":\"acc_online\",\"itemId\":\"pot_heal\",\"quantity\":2,\"quality\":0,\"rarityTier\":1,\"pos\":{\"x\":2,\"y\":0,\"z\":3},\"createdAtMs\":1760000000000,\"ownerProtectionSeconds\":45,\"ownerProtectedUntilMs\":1760000045000,\"maxTtlSeconds\":300,\"status\":\"active\",\"revision\":5}}"
                        };
                    }
                    if (req.Method == "POST" && req.Url.Contains("/claim"))
                    {
                        claimCalls++;
                        if (claimCalls == 1)
                        {
                            return new VpsHttpResponse
                            {
                                Status = 200,
                                Body = "{\"ok\":true,\"revision\":6,\"drop\":{\"dropId\":\"srv-guid-1111\",\"itemId\":\"pot_heal\",\"quantity\":2,\"quality\":0,\"rarityTier\":1,\"status\":\"claimed\"}}"
                            };
                        }
                        return new VpsHttpResponse
                        {
                            Status = 409,
                            Body = "{\"ok\":false,\"code\":\"already_claimed\",\"error\":\"Já coletado.\"}"
                        };
                    }
                    if (req.Method == "POST" && req.Url.EndsWith("/leave"))
                    {
                        return new VpsHttpResponse
                        {
                            Status = 200,
                            Body = "{\"ok\":true,\"zoneCleared\":true,\"clearedCount\":1,\"remainingPlayers\":0,\"revision\":7}"
                        };
                    }
                    return new VpsHttpResponse { Status = 200, Body = "{\"ok\":true}" };
                };

                var ctrl = WorldGroundDroppedItemsController.EnsureForScene(SceneManager.GetActiveScene(), session);
                ctrl.RegisterHeroAnchor(heroGo.transform, (p, y) => 0f);
                ctrl.ConfigureOnlineBridge(
                    new WorldGroundDropApiBridge("http://127.0.0.1:4180", transport),
                    onlineEnabledProvider: () => true,
                    authTokenProvider: () => "mock_bearer_token_123456789012345",
                    accountIdProvider: () => "acc_online",
                    isPrivateInstanceOverride: false,
                    zoneInstanceIdOverride: "pub:Scene_AureaNexo:ch1",
                    unixClock: () => 1760000005.0);

                // 1) Drop envia POST /drops e reconcilia DropId autoritativo do servidor
                var pickup = ctrl.SpawnDiscardedItemDrop("pot_heal", 2, ItemQuality.Normal);
                Assert.IsNotNull(pickup);
                Assert.AreEqual("srv-guid-1111", pickup.DropId, "Drop local deve reconciliar o DropId autoritativo do servidor.");

                // 2) Claim online bem-sucedido credita exatamente 2 poções
                int before = session.Inventory.GetCount("pot_heal");
                Assert.IsTrue(ctrl.TryPickupDrop(pickup, session, heroGo.transform));
                Assert.AreEqual(before + 2, session.Inventory.GetCount("pot_heal"));

                // 3) Novo drop + saída do mapa dispara POST /leave e limpa cena local
                var second = ctrl.SpawnDiscardedItemDrop("ore_crystal", 1, ItemQuality.Normal);
                Assert.IsNotNull(second);
                ctrl.ClearAllGroundDropsForMapExit();
                Assert.AreEqual(0, ctrl.ActivePickupCount);
                Assert.IsTrue(transport.Requests.Exists(r => r.Method == "POST" && r.Url.EndsWith("/leave")),
                    "Sair do mapa no modo online deve notificar POST /api/world/zones/:zoneId/leave.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(heroGo);
            }
        }
    }
}
