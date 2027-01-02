using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class KharDunCenarioCAndMerchantTests
    {
        [Test]
        public void CenarioC_5xExpanded_CidadeDoKoor_DeepWings_Chests_Generals_AndFarEndBossArena_AreAllReachable()
        {
            var grid = KharDunCenarioCGridData.Build();
            Assert.AreEqual(180, KharDunCenarioCGridData.Width);
            Assert.AreEqual(74, KharDunCenarioCGridData.Height);
            float areaRatio = (float)(KharDunCenarioCGridData.Width * KharDunCenarioCGridData.Height)
                              / (KharDunCenarioCGridData.LegacyWidth * KharDunCenarioCGridData.LegacyHeight);
            Assert.GreaterOrEqual(areaRatio, 5.0f, "Cenário C deve ter pelo menos 5× a área original 60×44.");

            var spawn = grid.Sockets.FirstOrDefault(s => s.Name == "Socket_PlayerSpawn_CenarioC");
            Assert.NotNull(spawn);
            Assert.IsTrue(grid.Walkable[spawn.GridX, spawn.GridY], "Spawn do Cenário C deve ser andável.");

            string[] requiredSockets =
            {
                "Socket_EntryPortal_FromCenarioB",
                "Socket_PlayerSpawn_CenarioC",
                "Socket_PartnerSpawn_CenarioC",
                "Socket_NPC_DwarfMerchant",
                "Socket_Checkpoint_CidadeKoor",
                "Socket_KorrShelter_CriasEFeridos",
                "Socket_Chest_C_North",
                "Socket_Chest_C_South",
                "Socket_Chest_C_DeepNorth",
                "Socket_Chest_C_DeepSouth",
                "Socket_Chest_C_AbyssNorth",
                "Socket_Chest_C_AbyssSouth",
                "Socket_MiniBoss_C_Gate",
                "Socket_MiniBoss_C_DeepGolem",
                "Socket_MiniBoss_C_AbyssScarab",
                "Socket_Checkpoint_BossEntry",
                "Socket_Boss_ColossoSubterraneo",
                "Socket_MagmaRift_CrystalDrop",
                "Socket_CollapsingGallery_Korr"
            };

            foreach (string name in requiredSockets)
            {
                var s = grid.Sockets.FirstOrDefault(x => x.Name == name);
                Assert.NotNull(s, $"Socket obrigatório ausente no Cenário C 5×: {name}");
                if (s.Category != KharDunCenarioCSocketCategory.MagmaRiftCrystal)
                {
                    Assert.IsTrue(grid.IsReachable(spawn.GridX, spawn.GridY, s.GridX, s.GridY),
                        $"Socket '{name}' ({s.GridX},{s.GridY}) precisa ser alcançável a partir do Spawn!");
                }
            }

            // 15 encontros comuns (E1..E15) × 3 inimigos = 45 sockets regulares + 23 filhotes do Besouro de Cristal Alfa (Lv. 12..13)
            var allEncounters = grid.Sockets.Where(s => s.Category == KharDunCenarioCSocketCategory.EncounterEnemy).ToList();
            var broodEncounters = allEncounters.Where(s => KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(s.Name)).ToList();
            var regularEncounters = allEncounters.Except(broodEncounters).ToList();
            var bossEntry = grid.FindSocket("Socket_Checkpoint_BossEntry");

            Assert.AreEqual(45, regularEncounters.Count, "Cenário C 5× deve ter 15 encontros comuns (E1..E15) com 3 inimigos cada.");
            foreach (var e in regularEncounters)
            {
                Assert.GreaterOrEqual(e.SuggestedEnemyLevel, KharDunCenarioCGridData.MinEnemyLevel);
                Assert.LessOrEqual(e.SuggestedEnemyLevel, KharDunCenarioCGridData.MaxNormalEnemyLevel);
                Assert.IsTrue(grid.IsReachable(spawn.GridX, spawn.GridY, e.GridX, e.GridY));
            }

            Assert.AreEqual(KharDunCrabRules.CrystalBeetleBroodCount, broodEncounters.Count,
                "Arena do Besouro de Cristal Alfa deve ter exatamente 23 filhotes menores.");
            foreach (var b in broodEncounters)
            {
                Assert.GreaterOrEqual(b.SuggestedEnemyLevel, KharDunCrabRules.CrystalBeetleBroodMinLevel);
                Assert.LessOrEqual(b.SuggestedEnemyLevel, KharDunCrabRules.CrystalBeetleBroodMaxLevel);
                Assert.IsTrue(grid.IsReachable(spawn.GridX, spawn.GridY, b.GridX, b.GridY));
                float distCp = Vector2.Distance(
                    new Vector2(KharDunCenarioCGridData.GridToWorldX(b.GridX), KharDunCenarioCGridData.GridToWorldZ(b.GridY)),
                    new Vector2(KharDunCenarioCGridData.GridToWorldX(bossEntry.GridX), KharDunCenarioCGridData.GridToWorldZ(bossEntry.GridY)));
                Assert.GreaterOrEqual(distCp, 17.0f, $"Filhote '{b.Name}' está perto demais do Checkpoint ({distCp:F1}m).");
            }

            // Boss removido do antigo ponto curto (LegacyOffsetX + 8) e relocado lá no extremo final Oeste (gx < 20)
            var boss = grid.Sockets.First(s => s.Category == KharDunCenarioCSocketCategory.FinalBoss);
            Assert.AreEqual(KharDunCenarioCGridData.BossEnemyLevel, boss.SuggestedEnemyLevel, "Colosso Subterrâneo (BOSS) deve ser Lv. 15.");
            Assert.Less(boss.GridX, 20, "Colosso Subterrâneo deve estar no extremo final oeste do mapa 5×.");
            Assert.IsFalse(grid.IsBossArenaTile(KharDunCenarioCGridData.LegacyOffsetX + 8, KharDunCenarioCGridData.LegacyOffsetY + 21),
                "Antigo ponto curto do Boss não pode mais ser BossArena.");

            int magmaCount = 0;
            for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
                if (grid.Kinds[x, y] == KharDunCenarioCTileKind.MagmaRift) magmaCount++;
            Assert.GreaterOrEqual(magmaCount, 20, "Fenda de Magma deve existir na câmara final do BOSS.");
        }

        [Test]
        public void KharDun_5xBossMap_SeamlessCavernWalls_AndCrystalPbrGlow_ResourcesArePresent()
        {
            // Verifica preservação exata das coordenadas-mundo do setor legado assado (0.00 m de desvio)
            Assert.AreEqual(84.0f, KharDunCenarioCGridData.GridToWorldX(KharDunCenarioCGridData.LegacyOffsetX + 52), 0.01f);
            Assert.AreEqual(42.4f, KharDunCenarioCGridData.GridToWorldZ(KharDunCenarioCGridData.LegacyOffsetY + 17), 0.01f);

            // Todas as novas texturas PBR seamless de paredes rochosas, piso e cristais luminosos precisam existir em Resources
            string[] requiredTextures =
            {
                "Textures/KharDun/khardun_cavern_wall_strata_albedo",
                "Textures/KharDun/khardun_cavern_wall_strata_normal",
                "Textures/KharDun/khardun_cavern_wall_strata_emissive",
                "Textures/KharDun/khardun_cavern_floor_stone_albedo",
                "Textures/KharDun/khardun_cavern_floor_stone_normal",
                "Textures/KharDun/khardun_crystal_gem_albedo",
                "Textures/KharDun/khardun_crystal_gem_normal",
                "Textures/KharDun/khardun_crystal_gem_emissive",
                "Textures/KharDun/prop_crystal_cluster_emissive",
                "Textures/KharDun/prop_crystal_lantern_emissive",
                "Textures/KharDun/cristal_destino_01_emissive"
            };
            foreach (string texPath in requiredTextures)
                Assert.NotNull(Resources.Load<Texture2D>(texPath), $"Textura PBR obrigatória ausente em Resources: {texPath}");

            // Materiais PBR dos cristais (Parte 1 e Parte 2/3) devem ter textura + normal + emissão HDR ativa
            foreach (string variant in new[] { "cyan", "amber", "violet" })
            {
                var clusterMat = KharDunSceneRuntimeController.ResolveCrystalClusterPbrMaterial(variant);
                Assert.NotNull(clusterMat, $"Cluster material ({variant}) nulo");
                Assert.IsTrue(clusterMat.IsKeywordEnabled("_EMISSION"), $"Cluster ({variant}) sem _EMISSION");
                Assert.NotNull(clusterMat.GetTexture("_BaseMap"), $"Cluster ({variant}) sem _BaseMap");

                var gemMat = KharDunSceneRuntimeController.ResolveFacetedCrystalGemPbrMaterial(variant);
                Assert.NotNull(gemMat, $"Gem material ({variant}) nulo");
                Assert.IsTrue(gemMat.IsKeywordEnabled("_EMISSION"), $"Gem ({variant}) sem _EMISSION");
                Assert.NotNull(gemMat.GetTexture("_BaseMap"), $"Gem ({variant}) sem _BaseMap");
                Assert.NotNull(gemMat.GetTexture("_BumpMap"), $"Gem ({variant}) sem _BumpMap");
            }
        }

        [Test]
        public void KoorDwarfMerchant_Enforces50PercentMarkup_Curated1xCap_25PercentSellBack_SavePersistence_AndBossVideoHook()
        {
            var merchant = new KoorDwarfMerchantSystem();
            var inv = new InventorySystem { Gold = 5000 };

            Assert.IsTrue(merchant.IsCurrentStockValidCuratedRotation(), "Vitrine inicial do Anão deve respeitar a curadoria 3..5 por tipo, low-lvl, máx 1 raro e 1×/item.");
            var firstEntry = merchant.Stock.Find(e => e.MaxStock > 0);
            var firstDef = ItemCatalog.Get(firstEntry.ItemId);
            Assert.NotNull(firstDef);

            // 1. +50% mais caro na caverna!
            int expectedMarkedUp = KoorDwarfMerchantSystem.ComputeMarkedUpPrice(firstDef.BasePrice);
            Assert.AreEqual(expectedMarkedUp, merchant.GetBuyPrice(firstEntry.ItemId));
            Assert.Greater(expectedMarkedUp, firstDef.BasePrice);

            // 2. Limite estrito de 1× compra por item na rotação de 24h
            Assert.AreEqual(1, merchant.GetRemainingStock(firstEntry.ItemId));
            Assert.IsTrue(merchant.TryBuyItem(inv, firstEntry.ItemId, 1, out int buyCost, out _));
            Assert.AreEqual(expectedMarkedUp, buyCost);
            Assert.AreEqual(0, merchant.GetRemainingStock(firstEntry.ItemId));
            Assert.IsFalse(merchant.TryBuyItem(inv, firstEntry.ItemId, 1, out _, out _), "Não pode comprar 2× o mesmo item na mesma rotação 24h!");

            // 3. Regra global de Venda ao Vendedor: SEMPRE compra por 25% do preço normal de compra (BasePrice)!
            Assert.AreEqual(0.25f, NpcMerchantShop.GlobalSellBackRatio, 0.0001f);
            var highPot = ItemCatalog.Get("pot_heal_high"); // BasePrice = 160 -> 25% = 40G exatos!
            Assert.NotNull(highPot);
            Assert.AreEqual(Math.Max(1, (int)Math.Floor(highPot.BasePrice * 0.25f)), NpcMerchantShop.ComputeSellValue(highPot.BasePrice));

            inv.AddItem("pot_heal_high", 2);
            int goldBeforeSell = inv.Gold;
            Assert.IsTrue(merchant.TrySellItem(inv, "pot_heal_high", 2, out int earned, out _));
            Assert.AreEqual(NpcMerchantShop.ComputeSellValue(highPot.BasePrice) * 2, earned,
                "Vendedor deve pagar exatamente 25% do preço normal de compra!");
            Assert.AreEqual(goldBeforeSell + earned, inv.Gold);
            Assert.AreEqual(0, inv.GetCount("pot_heal_high"));

            // 4. Persistência do estoque do Anão via GameSession + LocalJsonSaveRepository + Gancho do Vídeo Pós-Boss
            using (var sessionA = new GameSession())
            using (var sessionB = new GameSession())
            {
                sessionA.Inventory.Gold = 5000;
                string buyId = sessionA.KoorDwarfMerchant.Stock.Find(e => e.MaxStock > 0).ItemId;
                Assert.IsTrue(sessionA.TryBuyFromKoorDwarf(buyId, 1).Ok);
                Assert.AreEqual(0, sessionA.KoorDwarfMerchant.GetRemainingStock(buyId));

                string tempDir = Path.Combine(Path.GetTempPath(), "pd_koor_merchant_test_" + Guid.NewGuid().ToString("N"));
                try
                {
                    var repo = new LocalJsonSaveRepository(tempDir);
                    Assert.IsTrue(repo.Save(sessionA, "slot_koor_test"));
                    Assert.IsTrue(repo.Load(sessionB, "slot_koor_test"));
                    Assert.AreEqual(0, sessionB.KoorDwarfMerchant.GetRemainingStock(buyId),
                        "Estoque esgotado (0/1) do Anão deve persistir no Save/Load!");
                }
                finally
                {
                    if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                }

                // Gancho do vídeo pós-batalha do Colosso Subterrâneo
                string receivedCue = null;
                sessionA.OnChapter01VideoCue += cue => receivedCue = cue;
                sessionA.TriggerChapter01BossEndingCutscene();
                Assert.AreEqual(CutsceneVideoOverlayController.Chapter01EndingCueId, receivedCue);
                string resolvedVideoPath = CutsceneVideoOverlayController.ResolveVideoAbsolutePath(receivedCue);
                Assert.IsTrue(resolvedVideoPath.Replace('\\', '/').EndsWith("Videos/khardun_cenarioC_ending.mp4"));
            }
        }

        [Test]
        public void FourSaveSlots_BossAutoCheckpoint_7sSlowMoDecision_TimeoutDeath_AndKorrLoyaltyConsequences()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pd_cenarioC_dilemma_slots_" + Guid.NewGuid().ToString("N"));
            try
            {
                // 1. 4 Slots independentes de save (salvar em um slot NÃO sobrescreve os anteriores!)
                using (var s1 = new GameSession())
                using (var s2 = new GameSession())
                using (var loader = new GameSession())
                {
                    s1.Inventory.Gold = 111;
                    Assert.IsTrue(s1.SaveToManualSlot(1, "Khar-Dûn · Acampamento (Cenário A)", tempDir).Ok);

                    s2.Inventory.Gold = 222;
                    Assert.IsTrue(s2.SaveToManualSlot(2, "Khar-Dûn · Cidade do Koor (Cenário C)", tempDir).Ok);

                    // Slot inválido rejeitado (apenas 1..4)
                    Assert.IsFalse(s2.SaveToManualSlot(5, "Invalido", tempDir).Ok);

                    var slots = loader.ListManualSaveSlots(tempDir);
                    Assert.AreEqual(4, slots.Length, "Devem existir exatamente 4 slots manuais de save.");
                    Assert.IsTrue(slots[0].Exists);
                    Assert.IsTrue(slots[1].Exists);
                    Assert.IsFalse(slots[2].Exists);
                    Assert.IsFalse(slots[3].Exists);
                    Assert.AreEqual("Khar-Dûn · Acampamento (Cenário A)", slots[0].LocationLabel);
                    Assert.AreEqual("Khar-Dûn · Cidade do Koor (Cenário C)", slots[1].LocationLabel);

                    // Carregar Slot 1 intacto mesmo após salvar Slot 2!
                    Assert.IsTrue(loader.LoadFromManualSlot(1, tempDir).Ok);
                    Assert.AreEqual(111, loader.Inventory.Gold);
                    Assert.IsTrue(loader.LoadFromManualSlot(2, tempDir).Ok);
                    Assert.AreEqual(222, loader.Inventory.Gold);
                }

                // 2. Fluxo completo Pós-Boss: Auto-Checkpoint -> Derrota Boss -> Vídeo -> Câmera Lenta 7s -> Estouro de Tempo (Morte -> Refazer Boss!)
                using (var session = new GameSession())
                {
                    session.Inventory.Gold = 777;
                    Assert.IsTrue(session.EnterCenarioCBossArenaWithAutoCheckpoint(tempDir).Ok);
                    Assert.AreEqual(CenarioCBossSequencePhase.BossAutoCheckpointSaved, session.CenarioCBossDilemma.Phase);

                    string firedCue = null;
                    session.OnChapter01VideoCue += cue => firedCue = cue;
                    session.CompleteCenarioCBossAndPlayTremorVideo();
                    Assert.AreEqual(KharDunCenarioCBossDilemmaState.TremorVideoCueId, firedCue);
                    Assert.AreEqual(CenarioCBossSequencePhase.PlayingTremorVideo, session.CenarioCBossDilemma.Phase);

                    bool slowMoStarted = false;
                    session.OnCenarioCSlowMoDilemmaStarted += _ => slowMoStarted = true;
                    session.BeginCenarioCSlowMoDecision();
                    Assert.IsTrue(slowMoStarted);
                    Assert.IsTrue(session.CenarioCBossDilemma.IsSlowMoActive);
                    Assert.AreEqual(7.0f, session.CenarioCBossDilemma.RemainingDecisionSeconds, 0.001f);

                    // Passam 6.5s -> ainda vivo!
                    Assert.IsFalse(session.TickCenarioCSlowMoDecision(6.5f, tempDir));
                    Assert.IsTrue(session.CenarioCBossDilemma.IsSlowMoActive);

                    // Mais 0.6s -> estoura 7s -> MORRE e volta ao Auto-Checkpoint da entrada do Boss (BossDefeated = false!)
                    bool diedEventFired = false;
                    session.OnCenarioCDilemmaTimedOutDeath += _ => diedEventFired = true;
                    session.Inventory.Gold = 999; // ouro pós-boss deve ser revertido ao checkpoint da entrada do Boss!
                    Assert.IsTrue(session.TickCenarioCSlowMoDecision(0.6f, tempDir));
                    Assert.IsTrue(diedEventFired);
                    Assert.IsFalse(session.CenarioCBossDilemma.BossDefeated, "Ao morrer nos 7s, precisa matar o Boss de novo!");
                    Assert.AreEqual(777, session.Inventory.Gold, "Auto-Checkpoint da entrada do Boss deve restaurar o estado pré-Boss!");

                    // 3. Opção 1 (< 7s): Ajudar Korr a salvar a Cidade do Koor -> Saída fecha, volta pela entrada, GANHA LEALDADE DE KORR!
                    session.CompleteCenarioCBossAndPlayTremorVideo();
                    session.BeginCenarioCSlowMoDecision();
                    Assert.IsFalse(session.TickCenarioCSlowMoDecision(3.2f, tempDir));
                    var opt1 = session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor);
                    Assert.IsTrue(opt1.Ok);
                    Assert.IsTrue(session.CenarioCBossDilemma.DirectExitSealed, "Saída direta deve fechar ao salvar a Cidade do Koor!");
                    Assert.IsTrue(session.CenarioCBossDilemma.MustBacktrackThroughEntry, "Jogador deve voltar tudo pela mesma entrada!");
                    Assert.IsTrue(session.CenarioCBossDilemma.KorrLoyaltyEarned, "Deve ganhar a Lealdade de Korr!");
                    Assert.IsFalse(session.CenarioCBossDilemma.KorrCityAbandoned);
                    Assert.AreEqual(KharDunCenarioCBossDilemmaState.ConsequenceKorrLoyal, session.CenarioCBossDilemma.FutureKorrConsequenceTag);

                    Assert.IsTrue(session.SaveToManualSlot(3, "Pós-Boss · Lealdade Korr", tempDir).Ok);
                    var slotsAfterOpt1 = session.ListManualSaveSlots(tempDir);
                    Assert.IsTrue(slotsAfterOpt1[2].KorrLoyaltyEarned);
                    // Confirma que o Auto-Checkpoint do Boss NÃO sobrescreveu os slots 1 e 2!
                    Assert.IsTrue(slotsAfterOpt1[0].Exists);
                    Assert.IsTrue(slotsAfterOpt1[1].Exists);
                }

                // 4. Opção 2 (< 7s): Não salvar a cidade e ir direto -> Sem volta, SEM lealdade, cicatriz futura gravada no Slot 4!
                using (var session2 = new GameSession())
                using (var verifySlot4 = new GameSession())
                {
                    session2.EnterCenarioCBossArenaWithAutoCheckpoint(tempDir);
                    session2.CompleteCenarioCBossAndPlayTremorVideo();
                    session2.BeginCenarioCSlowMoDecision();
                    Assert.IsFalse(session2.TickCenarioCSlowMoDecision(2.0f, tempDir));
                    var opt2 = session2.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.AbandonCityGoDirect);
                    Assert.IsTrue(opt2.Ok);
                    Assert.IsFalse(session2.CenarioCBossDilemma.DirectExitSealed);
                    Assert.IsFalse(session2.CenarioCBossDilemma.MustBacktrackThroughEntry);
                    Assert.IsFalse(session2.CenarioCBossDilemma.KorrLoyaltyEarned);
                    Assert.IsTrue(session2.CenarioCBossDilemma.KorrCityAbandoned);
                    Assert.AreEqual(KharDunCenarioCBossDilemmaState.ConsequenceKorrAbandonedFuture, session2.CenarioCBossDilemma.FutureKorrConsequenceTag);

                    Assert.IsTrue(session2.SaveToManualSlot(4, "Pós-Boss · Cidade Abandonada", tempDir).Ok);
                    Assert.IsTrue(verifySlot4.LoadFromManualSlot(4, tempDir).Ok);
                    Assert.IsTrue(verifySlot4.CenarioCBossDilemma.KorrCityAbandoned);
                    Assert.AreEqual(KharDunCenarioCBossDilemmaState.ConsequenceKorrAbandonedFuture, verifySlot4.CenarioCBossDilemma.FutureKorrConsequenceTag);
                }
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void PlugAndPlayBase_BuildSettingsRegistered_AssetSlotHotSwap_AndRuntimeControllerRules()
        {
            // 1. Todas as 3 cenas de Khar-Dûn devem estar registradas e habilitadas no EditorBuildSettings!
            var buildScenes = UnityEditor.EditorBuildSettings.scenes;
            string[] expectedPaths =
            {
                "Assets/Scenes/Scene_KharDun_CenarioA.unity",
                "Assets/Scenes/Scene_KharDun_CenarioB.unity",
                "Assets/Scenes/Scene_KharDun_CenarioC.unity"
            };
            foreach (string path in expectedPaths)
            {
                Assert.IsTrue(
                    buildScenes.Any(s => s.enabled && string.Equals(s.path, path, StringComparison.OrdinalIgnoreCase)),
                    $"Cena obrigatória ausente ou desabilitada em EditorBuildSettings: {path}");
            }

            // 2. KharDunPlugAndPlayAssetSlot troca o placeholder pelo modelo 3D real e oculta o cubo automaticamente!
            var root = new GameObject("TestSlotRoot");
            var ph = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ph.transform.SetParent(root.transform, false);
            var fakeReal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            try
            {
                var slot = root.AddComponent<KharDunPlugAndPlayAssetSlot>();
                slot.AssetKey = "treasure_chest_anu";
                slot.ResourcesModelPath = "Models/KharDun/treasure_chest_anu";
                slot.TargetHeightMeters = 1.1f;
                slot.PlaceholderVisual = ph;

                Assert.IsFalse(slot.HasRealModelMounted);
                Assert.IsTrue(ph.activeSelf);

                Assert.IsTrue(slot.MountPrefabInstance(fakeReal));
                Assert.IsTrue(slot.HasRealModelMounted);
                Assert.IsFalse(ph.activeSelf, "Ao montar o modelo 3D real, o cubo placeholder deve ser desativado!");

                // 3. KharDunSceneRuntimeController: Portal Oculto (Cenário B), Baú 1×, Mini-Chefe permanente e Checkpoint!
                var ctrlGo = new GameObject("TestRuntimeCtrl");
                var portalLight = new GameObject("PortalStrongLight");
                portalLight.SetActive(false);
                try
                {
                    var ctrl = ctrlGo.AddComponent<KharDunSceneRuntimeController>();
                    ctrl.SceneKind = KharDunSceneKind.CenarioB_CavernaDos4Pilares;
                    ctrl.HiddenPortalStrongLight = portalLight;

                    Assert.IsFalse(ctrl.IsHiddenPortalActive);
                    Assert.IsFalse(ctrl.TryEnterNextCenario(), "Portal Oculto não pode liberar Cenário C antes de pegar o Cristal!");

                    ctrl.ActivateCenarioBHiddenPortalAfterCrystalPickup();
                    Assert.IsTrue(ctrl.IsHiddenPortalActive);
                    Assert.IsTrue(portalLight.activeSelf, "Luz bem forte do Portal Oculto deve acender ao pegar o Cristal!");

                    Assert.IsTrue(ctrl.TryOpenChestOnce("Socket_Chest_C_North"));
                    Assert.IsFalse(ctrl.TryOpenChestOnce("Socket_Chest_C_North"), "Baú só pode abrir uma vez!");

                    Assert.IsFalse(ctrl.IsMiniBossDefeated("Socket_MiniBoss_C_Gate"));
                    ctrl.MarkMiniBossDefeatedPermanent("Socket_MiniBoss_C_Gate");
                    Assert.IsTrue(ctrl.IsMiniBossDefeated("Socket_MiniBoss_C_Gate"), "A 1ª derrota do General fica gravada no save (recompensa/objetivo).");
                    Assert.IsTrue(ctrl.ShouldSpawnEnemyOnMapLoad("Socket_MiniBoss_C_Gate"), "Generais sempre voltam a nascer no carregamento do mapa.");
                    Assert.IsTrue(ctrl.ShouldSpawnEnemyOnMapLoad("Socket_Encounter_M1"), "Encontros comuns sempre voltam a nascer no carregamento do mapa.");
                    Assert.IsFalse(ctrl.ShouldSpawnEnemyOnMapLoad("Socket_Boss_ColossoSubterraneo"), "O Boss não entra nesta regra.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(portalLight);
                    UnityEngine.Object.DestroyImmediate(ctrlGo);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fakeReal);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FullPhase1Trilogy_AtoBtoC_RecruitKorr_4Pillars_Bridge_HiddenPortal_BossBacktrack_PersistsIn4Slots()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pd_phase1_trilogy_full_" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var s = new GameSession())
                using (var loaded = new GameSession())
                {
                    var p = s.Chapter01Trilogy;
                    Assert.AreEqual(Chapter01MapId.Map1_KharDunSurface, p.ActiveMap);
                    Assert.IsFalse(p.EnterCenarioB(), "Não pode entrar no Cenário B antes de recrutar Valerius Korr!");

                    // Cenário A: encontros, baú 1x, mini-chefe permanente e recrutamento de Valerius Korr
                    Assert.IsTrue(p.MarkEncounterCleared("Socket_Encounter_M1"));
                    Assert.IsTrue(p.TryOpenChestOnce("Socket_Chest_M"));
                    Assert.IsFalse(p.TryOpenChestOnce("Socket_Chest_M"));
                    Assert.IsTrue(p.MarkMiniBossDefeated("Socket_MiniBoss_M"));
                    p.RecruitValeriusKorrAtEastGate();
                    Assert.IsTrue(p.ValeriusKorrRecruited);
                    Assert.IsTrue(p.EnterCenarioB());
                    Assert.AreEqual(Chapter01MapId.Map2_KharDunCavern, p.ActiveMap);

                    // Cenário B: Placa, erro nos 4 pilares dispara emboscada, acerto materializa ponte, cristal ativa portal oculto!
                    p.InspectCenarioBTablet();
                    Assert.IsFalse(p.VerifyCenarioBPillars(out bool ambush));
                    Assert.IsTrue(ambush);
                    Assert.IsFalse(p.CollectCenarioBFloatingCrystal(), "Não pode pegar cristal antes da Ponte materializar!");

                    p.CenarioBPillarFaces = new[] { 0, 1, 2, 3 };
                    Assert.IsTrue(p.VerifyCenarioBPillars(out ambush));
                    Assert.IsFalse(ambush);
                    Assert.IsTrue(p.CenarioBCrystalBridgeMaterialized);
                    Assert.IsTrue(p.CollectCenarioBFloatingCrystal());
                    Assert.IsTrue(p.CenarioBHiddenPortalActive);
                    Assert.IsTrue(p.EnterCenarioC());
                    Assert.AreEqual(Chapter01MapId.Map3_KharDunCenarioC, p.ActiveMap);

                    // Cenário C: Boss + 7s Dilema (Opção 1: Salvar Cidade do Koor) + Retorno pela Entrada -> Fase 1 Concluída!
                    s.EnterCenarioCBossArenaWithAutoCheckpoint(tempDir);
                    s.CompleteCenarioCBossAndPlayTremorVideo();
                    s.BeginCenarioCSlowMoDecision();
                    Assert.IsTrue(s.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                    Assert.IsFalse(p.Phase1Completed, "Na Opção 1, Fase 1 só termina ao completar o retorno pela entrada!");
                    Assert.IsTrue(p.CompleteBacktrackAndFinishPhase1(s.CenarioCBossDilemma));
                    Assert.IsTrue(p.Phase1Completed);
                    Assert.IsTrue(s.CenarioCBossDilemma.KorrLoyaltyEarned);

                    // Persiste todo o estado da Trilogia Fase 1 no Slot 2 sem tocar nos outros slots!
                    Assert.IsTrue(s.SaveToManualSlot(2, "Khar-Dûn · Fase 1 Completa", tempDir).Ok);
                    Assert.IsTrue(loaded.LoadFromManualSlot(2, tempDir).Ok);
                    Assert.IsTrue(loaded.Chapter01Trilogy.Phase1Completed);
                    Assert.IsTrue(loaded.Chapter01Trilogy.ValeriusKorrRecruited);
                    Assert.IsTrue(loaded.Chapter01Trilogy.CenarioBHiddenPortalActive);
                    Assert.IsTrue(loaded.Chapter01Trilogy.IsMiniBossDefeated("Socket_MiniBoss_M"));
                    Assert.IsTrue(loaded.Chapter01Trilogy.IsChestOpened("Socket_Chest_M"));
                    Assert.IsTrue(loaded.CenarioCBossDilemma.KorrLoyaltyEarned);
                }
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void MonsterRanks_SoldierGeneralUnique_StoneColossusIsGeneral_HarderFightAndBetterDrops()
        {
            MonsterBestiaryCodex.EnsureInitialized();

            var soldier = MonsterBestiaryCodex.GetMonster("khardun_scout_weak");
            var general = MonsterBestiaryCodex.GetMonster("monster_colosso_pedra_general");
            var boss = MonsterBestiaryCodex.GetMonster("khardun_crust_devourer");

            Assert.NotNull(soldier);
            Assert.NotNull(general);
            Assert.NotNull(boss);

            Assert.AreEqual(MonsterCombatRank.Soldier, soldier.Rank);
            Assert.AreEqual(MonsterCombatRank.General, general.Rank);
            Assert.AreEqual(MonsterCombatRank.UniqueBoss, boss.Rank);
            Assert.IsTrue(boss.IsBoss);
            Assert.IsFalse(general.IsBoss);

            var pSoldier = CombatEarlyGameBalanceSystem.GetRankCombatProfile(MonsterCombatRank.Soldier);
            var pGeneral = CombatEarlyGameBalanceSystem.GetRankCombatProfile(MonsterCombatRank.General);
            var pBoss = CombatEarlyGameBalanceSystem.GetRankCombatProfile(MonsterCombatRank.UniqueBoss);

            // General é bem mais hard que Soldado; Único (BOSS) é mais forte que General
            Assert.Greater(pGeneral.HpMultiplier, pSoldier.HpMultiplier * 1.8f);
            Assert.Greater(pGeneral.AtkMultiplier, pSoldier.AtkMultiplier * 1.25f);
            Assert.Greater(pGeneral.DropChanceMultiplier, pSoldier.DropChanceMultiplier * 1.5f);
            Assert.Greater(pBoss.HpMultiplier, pGeneral.HpMultiplier * 1.5f);
            Assert.Greater(pBoss.DropChanceMultiplier, pGeneral.DropChanceMultiplier);

            // Valida estatisticamente que o General dropa bem mais/melhor que o Soldado em 200 abates
            var rng = new System.Random(4242);
            int soldierDrops = 0;
            int generalDrops = 0;
            for (int i = 0; i < 200; i++)
            {
                soldierDrops += MonsterBestiaryCodex.RollMonsterDrops("khardun_scout_weak", rng).Count;
                generalDrops += MonsterBestiaryCodex.RollMonsterDrops("monster_colosso_pedra_general", rng).Count;
            }
            Assert.Greater(generalDrops, soldierDrops, "Monstro General deve render bem mais drops que Soldado!");
        }

        [Test]
        public void Scene_KharDun_CenarioC_ExistsOnDisk()
        {
            string fullPath = Path.Combine(Application.dataPath, "Scenes", "Scene_KharDun_CenarioC.unity");
            Assert.IsTrue(File.Exists(fullPath), $"Cena não encontrada em: {fullPath}");
        }

        [Test]
        public void DwarfMerchant_RescuedToShipEngineRoom_RemovesMarkup_RemovesCap_PlaysFirstGratitudeDialogue_AndPersistsInSave()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pd_dwarf_ship_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                // 1. Se abandonar a cidade, O Anão NÃO vai para a Sala de Máquinas da Nave!
                using (var abandoned = new GameSession())
                {
                    abandoned.EnterCenarioCBossArenaWithAutoCheckpoint(tempDir);
                    abandoned.CompleteCenarioCBossAndPlayTremorVideo();
                    abandoned.BeginCenarioCSlowMoDecision();
                    Assert.IsTrue(abandoned.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.AbandonCityGoDirect).Ok);
                    abandoned.CompleteCenarioCBacktrackEscapeToShip();
                    Assert.IsFalse(abandoned.KoorDwarfMerchant.IsRescuedToShipEngineRoom);
                    Assert.IsFalse(abandoned.TalkToDwarfInShipEngineRoom(out _).Ok);
                }

                // 2. Se salvar a Cidade do Koor e voltar para a Nave -> Sala de Máquinas, 0% juros, vitrine curada 24h (1×/item) + diálogo de gratidão!
                using (var session = new GameSession())
                using (var restored = new GameSession())
                {
                    var sampleEntry = session.KoorDwarfMerchant.Stock.Find(e => e.MaxStock > 0);
                    var sampleDef = ItemCatalog.Get(sampleEntry.ItemId);

                    // Na caverna: +50% juros e limite 1×
                    Assert.AreEqual(DwarfMerchantLocation.KharDunCavern, session.KoorDwarfMerchant.Location);
                    Assert.AreEqual(KoorDwarfMerchantSystem.ComputeMarkedUpPrice(sampleDef.BasePrice), session.KoorDwarfMerchant.GetBuyPrice(sampleEntry.ItemId));
                    Assert.AreEqual(1, session.KoorDwarfMerchant.GetRemainingStock(sampleEntry.ItemId));

                    // Salva a Cidade do Koor e embarca na nave
                    session.EnterCenarioCBossArenaWithAutoCheckpoint(tempDir);
                    session.CompleteCenarioCBossAndPlayTremorVideo();
                    session.BeginCenarioCSlowMoDecision();
                    Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                    Assert.IsTrue(session.CompleteCenarioCBacktrackEscapeToShip().Ok);

                    // Agora está na Sala de Máquinas: 0% de juros e estoque curado (1× por item)!
                    Assert.IsTrue(session.KoorDwarfMerchant.IsRescuedToShipEngineRoom);
                    Assert.AreEqual(DwarfMerchantLocation.ShipEngineRoom, session.KoorDwarfMerchant.Location);
                    Assert.AreEqual(1.0f, session.KoorDwarfMerchant.BuyMarkupMultiplier, 0.0001f);
                    Assert.IsTrue(session.KoorDwarfMerchant.IsCurrentStockValidCuratedRotation());

                    var shipEntry = session.KoorDwarfMerchant.Stock.Find(e => e.MaxStock > 0);
                    var shipDef = ItemCatalog.Get(shipEntry.ItemId);
                    Assert.AreEqual(shipDef.BasePrice, session.KoorDwarfMerchant.GetBuyPrice(shipEntry.ItemId), "Na Sala de Máquinas não há juros (+0%).");
                    Assert.AreEqual(1, session.KoorDwarfMerchant.GetRemainingStock(shipEntry.ItemId), "Limite 1× de compra por item na rotação 24h.");

                    // Compra 1× sem juros e bloqueia 2ª compra no mesmo dia
                    session.Inventory.Gold = 5000;
                    Assert.IsTrue(session.TryBuyFromKoorDwarf(shipEntry.ItemId, 1).Ok);
                    Assert.AreEqual(5000 - shipDef.BasePrice, session.Inventory.Gold);
                    Assert.IsFalse(session.TryBuyFromKoorDwarf(shipEntry.ItemId, 1).Ok, "Limite 1× bloqueia 2ª compra na mesma rotação.");

                    // 1ª conversa na Sala de Máquinas dispara diálogo completo de gratidão (7 falas)
                    int eventCount = 0;
                    session.OnDwarfShipGratitudeDialogueTriggered += _ => eventCount++;
                    Assert.IsFalse(session.KoorDwarfMerchant.HasPlayedShipGratitudeDialogue);
                    Assert.IsTrue(session.TalkToDwarfInShipEngineRoom(out var firstLines).Ok);
                    Assert.IsTrue(session.KoorDwarfMerchant.HasPlayedShipGratitudeDialogue);
                    Assert.AreEqual(1, eventCount);
                    Assert.AreEqual(7, firstLines.Count);
                    Assert.IsTrue(firstLines.Any(l => l.Text.Contains("Sala de Máquinas") && l.Text.Contains("SOB") && l.Text.Contains("acabou o limite")));

                    // 2ª conversa não dispara novamente a cena de introdução
                    Assert.IsTrue(session.TalkToDwarfInShipEngineRoom(out var secondLines).Ok);
                    Assert.AreEqual(1, eventCount);
                    Assert.AreEqual(1, secondLines.Count);

                    // Save/Load preserva Sala de Máquinas, 0% juros, limite esgotado (0/1) e flag do diálogo!
                    Assert.IsTrue(session.SaveToManualSlot(1, "Nave · Sala de Máquinas", tempDir).Ok);
                    Assert.IsTrue(restored.LoadFromManualSlot(1, tempDir).Ok);
                    Assert.IsTrue(restored.KoorDwarfMerchant.IsRescuedToShipEngineRoom);
                    Assert.AreEqual(DwarfMerchantLocation.ShipEngineRoom, restored.KoorDwarfMerchant.Location);
                    Assert.IsTrue(restored.KoorDwarfMerchant.HasPlayedShipGratitudeDialogue);
                    Assert.AreEqual(shipDef.BasePrice, restored.KoorDwarfMerchant.GetBuyPrice(shipEntry.ItemId));
                    Assert.AreEqual(0, restored.KoorDwarfMerchant.GetRemainingStock(shipEntry.ItemId));
                }
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void CrystalBeetle_DeepCavern_Assets_MiniBossAlpha_AndGuaranteedSuperChestDrop()
        {
            var grid = KharDunCenarioCGridData.Build();
            var spawn = grid.Sockets.First(s => s.Name == "Socket_PlayerSpawn_CenarioC");
            var alpha = grid.FindSocket(KharDunCrabRules.CrystalBeetleAlphaSocketName);
            var boss = grid.Sockets.First(s => s.Category == KharDunCenarioCSocketCategory.FinalBoss);
            var bossEntry = grid.FindSocket("Socket_Checkpoint_BossEntry");

            Assert.NotNull(alpha, "Socket do Mini-Chefe Besouro de Cristal Alfa deve existir no fundo da caverna.");
            Assert.IsTrue(grid.IsReachable(spawn.GridX, spawn.GridY, alpha.GridX, alpha.GridY), "Mini-Chefe deve ser alcançável a partir do spawn.");
            Assert.Less(alpha.GridX, bossEntry.GridX, "Checkpoint deve ficar ANTES do Mini-Chefe no caminho Leste→Oeste.");
            float distAlphaToCheckpoint = Vector2.Distance(
                new Vector2(KharDunCenarioCGridData.GridToWorldX(alpha.GridX), KharDunCenarioCGridData.GridToWorldZ(alpha.GridY)),
                new Vector2(KharDunCenarioCGridData.GridToWorldX(bossEntry.GridX), KharDunCenarioCGridData.GridToWorldZ(bossEntry.GridY)));
            Assert.GreaterOrEqual(distAlphaToCheckpoint, 20.0f,
                $"Checkpoint deve ficar bem fora do alcance de combate do Mini-Chefe ({distAlphaToCheckpoint:F1}m < 20m; SightRange=13m).");
            Assert.Greater(alpha.GridX, boss.GridX, "Mini-Chefe deve ficar antes da Cidadela do Boss.");
            Assert.AreEqual(KharDunCenarioCGridData.MaxNormalEnemyLevel + KharDunCrabRules.CrystalBeetleMiniBossLevelBonus, alpha.SuggestedEnemyLevel,
                "Mini-Chefe Besouro de Cristal Alfa deve usar CrystalBeetleMiniBossLevelBonus acima dos monstros das profundezas (13 + 1 = 14).");
            Assert.Less(alpha.SuggestedEnemyLevel, boss.SuggestedEnemyLevel,
                "Mini-Chefe Besouro de Cristal Alfa deve ficar abaixo do Boss final da caverna (15).");
            Assert.GreaterOrEqual(KharDunCrabRules.CrystalBeetleAlphaHeightMeters, KharDunCrabRules.CrystalBeetleCommonHeightMeters * 2.0f,
                "Mini-Chefe Besouro de Cristal Alfa deve ser pelo menos 2x maior que os besouros comuns.");
            Assert.LessOrEqual(KharDunCrabRules.CrystalBeetleBroodHeightMeters, KharDunCrabRules.CrystalBeetleCommonHeightMeters * 0.6f,
                "Filhotes devem ser claramente menores que os besouros comuns.");

            int miniBossArenaTiles = 0;
            for (int x = 21; x <= 38; x++)
            for (int y = 25; y <= 47; y++)
                if (grid.Kinds[x, y] == KharDunCenarioCTileKind.MiniBossArena && grid.Walkable[x, y]) miniBossArenaTiles++;
            Assert.GreaterOrEqual(miniBossArenaTiles, 380, "Arena ampliada do Mini-Chefe deve ocupar gx 21..38, gy 25..47.");

            // Os 3 grupos profundos E13, E14 e E15 abrigam 9 Besouros comuns + 23 filhotes rondando a arena do Alfa
            var regularDeepBeetles = grid.Sockets.Where(s =>
                s.Category == KharDunCenarioCSocketCategory.EncounterEnemy &&
                !KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(s.Name) &&
                KharDunCrabRules.IsCrystalBeetleName(s.SuggestedAssetId)).ToList();
            Assert.AreEqual(9, regularDeepBeetles.Count, "E13, E14 e E15 no fundo da caverna devem abrigar 9 Besouros de Cristal comuns.");
            var broodBeetles = grid.Sockets.Where(s =>
                s.Category == KharDunCenarioCSocketCategory.EncounterEnemy &&
                KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(s.Name)).ToList();
            Assert.AreEqual(KharDunCrabRules.CrystalBeetleBroodCount, broodBeetles.Count, "Devem existir exatamente 23 Besouros de Cristal Filhote.");

            // Modelo 3D FBX + 4 texturas PBR (incluindo emissivo roxo) + retrato no Bestiário presentes em Resources
            Assert.NotNull(Resources.Load<GameObject>("Models/KharDun/" + KharDunCrabRules.CrystalBeetleAssetId), "FBX monster_besouro_cristal ausente.");
            Assert.NotNull(Resources.Load<Texture2D>("Textures/KharDun/monster_besouro_cristal_albedo"), "Albedo do Besouro de Cristal ausente.");
            Assert.NotNull(Resources.Load<Texture2D>("Textures/KharDun/monster_besouro_cristal_normal"), "Normal do Besouro de Cristal ausente.");
            Assert.NotNull(Resources.Load<Texture2D>("Textures/KharDun/monster_besouro_cristal_metallic_smoothness"), "MetallicSmoothness ausente.");
            Assert.NotNull(Resources.Load<Texture2D>("Textures/KharDun/monster_besouro_cristal_emissive"), "Emissive do Besouro de Cristal ausente.");
            Assert.NotNull(Resources.Load<Texture2D>("Textures/UI/Bestiary/monster_besouro_cristal"), "Retrato de Bestiário ausente.");

            // Drop 100% garantido de Super Baú do Tesouro ao derrotar o Mini-Chefe Alfa
            var session = new GameSession();
            bool dropped = session.TryRollAndSpawnSuperChestFromKill(
                MonsterCombatRank.General,
                $"{KharDunCrabRules.CrystalBeetleAlphaDisplayName} (MINI-CHEFE)",
                KharDunCenarioCGridData.GridToWorldX(alpha.GridX),
                KharDunCenarioCGridData.GridToWorldZ(alpha.GridY),
                out var chestNode,
                "planet_khardun",
                deterministicRoll01: 0.0);
            Assert.IsTrue(dropped, "Derrotar o Mini-Chefe Besouro de Cristal Alfa deve sempre dropar um Baú.");
            Assert.NotNull(chestNode);
            Assert.AreEqual(TreasureChestKind.Super, chestNode.Kind);
            StringAssert.Contains(KharDunCrabRules.CrystalBeetleAlphaDisplayName, chestNode.SourceEnemyName);
        }
    }
}
