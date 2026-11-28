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
        public void CenarioC_60x44_CidadeDoKoor_Loops_Chests_MiniBoss_AndBossArena_AreAllReachable()
        {
            var grid = KharDunCenarioCGridData.Build();
            Assert.AreEqual(60, KharDunCenarioCGridData.Width);
            Assert.AreEqual(44, KharDunCenarioCGridData.Height);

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
                "Socket_MiniBoss_C_Gate",
                "Socket_Checkpoint_BossEntry",
                "Socket_Boss_ColossoSubterraneo",
                "Socket_MagmaRift_CrystalDrop",
                "Socket_CollapsingGallery_Korr"
            };

            foreach (string name in requiredSockets)
            {
                var s = grid.Sockets.FirstOrDefault(x => x.Name == name);
                Assert.NotNull(s, $"Socket obrigatório ausente no Cenário C: {name}");
                if (s.Category != KharDunCenarioCSocketCategory.MagmaRiftCrystal)
                {
                    Assert.IsTrue(grid.IsReachable(spawn.GridX, spawn.GridY, s.GridX, s.GridY),
                        $"Socket '{name}' ({s.GridX},{s.GridY}) precisa ser alcançável a partir do Spawn!");
                }
            }

            // 5 encontros comuns × 3 inimigos = 15 sockets de inimigos comuns (Lv. 4..5)
            var encounters = grid.Sockets.Where(s => s.Category == KharDunCenarioCSocketCategory.EncounterEnemy).ToList();
            Assert.AreEqual(15, encounters.Count, "Cenário C deve ter 5 encontros comuns (E1..E5) com 3 inimigos cada.");
            foreach (var e in encounters)
            {
                Assert.GreaterOrEqual(e.SuggestedEnemyLevel, 4);
                Assert.LessOrEqual(e.SuggestedEnemyLevel, 5);
                Assert.IsTrue(grid.IsReachable(spawn.GridX, spawn.GridY, e.GridX, e.GridY));
            }

            var boss = grid.Sockets.First(s => s.Category == KharDunCenarioCSocketCategory.FinalBoss);
            Assert.AreEqual(6, boss.SuggestedEnemyLevel, "Colosso Subterrâneo (BOSS) deve ser Lv. 6.");

            int magmaCount = 0;
            for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
                if (grid.Kinds[x, y] == KharDunCenarioCTileKind.MagmaRift) magmaCount++;
            Assert.GreaterOrEqual(magmaCount, 20, "Fenda de Magma deve existir na câmara do BOSS.");
        }

        [Test]
        public void KoorDwarfMerchant_Enforces50PercentMarkup_5Heal5ManaCap_25PercentSellBack_SavePersistence_AndBossVideoHook()
        {
            var merchant = new KoorDwarfMerchantSystem();
            var inv = new InventorySystem { Gold = 1000 };

            var healDef = ItemCatalog.Get("pot_heal");
            var manaDef = ItemCatalog.Get("pot_mana");
            Assert.NotNull(healDef);
            Assert.NotNull(manaDef);

            // 1. +50% mais caro que o normal!
            int expectedHealPrice = KoorDwarfMerchantSystem.ComputeMarkedUpPrice(healDef.BasePrice);
            int expectedManaPrice = KoorDwarfMerchantSystem.ComputeMarkedUpPrice(manaDef.BasePrice);
            Assert.AreEqual(expectedHealPrice, merchant.GetBuyPrice("pot_heal"));
            Assert.AreEqual(expectedManaPrice, merchant.GetBuyPrice("pot_mana"));
            Assert.Greater(expectedHealPrice, healDef.BasePrice);
            Assert.Greater(expectedManaPrice, manaDef.BasePrice);

            // 2. Limite de 5× Vida e 5× Mana
            Assert.AreEqual(5, merchant.GetRemainingStock("pot_heal"));
            Assert.AreEqual(5, merchant.GetRemainingStock("pot_mana"));

            Assert.IsTrue(merchant.TryBuyItem(inv, "pot_heal", 5, out int healCost, out _));
            Assert.AreEqual(expectedHealPrice * 5, healCost);
            Assert.AreEqual(0, merchant.GetRemainingStock("pot_heal"));
            Assert.IsFalse(merchant.TryBuyItem(inv, "pot_heal", 1, out _, out _), "Não pode comprar 6ª Poção de Vida do Anão!");

            Assert.IsTrue(merchant.TryBuyItem(inv, "pot_mana", 5, out int manaCost, out _));
            Assert.AreEqual(expectedManaPrice * 5, manaCost);
            Assert.AreEqual(0, merchant.GetRemainingStock("pot_mana"));
            Assert.IsFalse(merchant.TryBuyItem(inv, "pot_mana", 1, out _, out _), "Não pode comprar 6ª Poção de Mana do Anão!");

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
                sessionA.Inventory.Gold = 500;
                Assert.IsTrue(sessionA.TryBuyFromKoorDwarf("pot_heal", 3).Ok);
                Assert.AreEqual(2, sessionA.KoorDwarfMerchant.GetRemainingStock("pot_heal"));

                string tempDir = Path.Combine(Path.GetTempPath(), "pd_koor_merchant_test_" + Guid.NewGuid().ToString("N"));
                try
                {
                    var repo = new LocalJsonSaveRepository(tempDir);
                    Assert.IsTrue(repo.Save(sessionA, "slot_koor_test"));
                    Assert.IsTrue(repo.Load(sessionB, "slot_koor_test"));
                    Assert.AreEqual(2, sessionB.KoorDwarfMerchant.GetRemainingStock("pot_heal"),
                        "Estoque restante do Anão deve persistir no Save/Load!");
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

                // 2. Se salvar a Cidade do Koor e voltar para a Nave -> Sala de Máquinas, 0% juros, estoque ilimitado + diálogo de gratidão!
                using (var session = new GameSession())
                using (var restored = new GameSession())
                {
                    var healDef = ItemCatalog.Get("pot_heal");
                    var manaDef = ItemCatalog.Get("pot_mana");

                    // Na caverna: +50% juros e limite 5
                    Assert.AreEqual(DwarfMerchantLocation.KharDunCavern, session.KoorDwarfMerchant.Location);
                    Assert.AreEqual(KoorDwarfMerchantSystem.ComputeMarkedUpPrice(healDef.BasePrice), session.KoorDwarfMerchant.GetBuyPrice("pot_heal"));
                    Assert.AreEqual(5, session.KoorDwarfMerchant.GetRemainingStock("pot_heal"));

                    // Salva a Cidade do Koor e embarca na nave
                    session.EnterCenarioCBossArenaWithAutoCheckpoint(tempDir);
                    session.CompleteCenarioCBossAndPlayTremorVideo();
                    session.BeginCenarioCSlowMoDecision();
                    Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                    Assert.IsTrue(session.CompleteCenarioCBacktrackEscapeToShip().Ok);

                    // Agora está na Sala de Máquinas: 0% de juros e estoque ilimitado (-1)!
                    Assert.IsTrue(session.KoorDwarfMerchant.IsRescuedToShipEngineRoom);
                    Assert.AreEqual(DwarfMerchantLocation.ShipEngineRoom, session.KoorDwarfMerchant.Location);
                    Assert.AreEqual(1.0f, session.KoorDwarfMerchant.BuyMarkupMultiplier, 0.0001f);
                    Assert.AreEqual(healDef.BasePrice, session.KoorDwarfMerchant.GetBuyPrice("pot_heal"), "Na Sala de Máquinas não há juros (+0%).");
                    Assert.AreEqual(manaDef.BasePrice, session.KoorDwarfMerchant.GetBuyPrice("pot_mana"), "Na Sala de Máquinas não há juros (+0%).");
                    Assert.Less(session.KoorDwarfMerchant.GetRemainingStock("pot_heal"), 0, "Estoque de Vida deve ser ilimitado na nave.");
                    Assert.Less(session.KoorDwarfMerchant.GetRemainingStock("pot_mana"), 0, "Estoque de Mana deve ser ilimitado na nave.");

                    // Compra 25× Vida e 25× Mana sem limite!
                    session.Inventory.Gold = 5000;
                    Assert.IsTrue(session.TryBuyFromKoorDwarf("pot_heal", 25).Ok);
                    Assert.IsTrue(session.TryBuyFromKoorDwarf("pot_mana", 25).Ok);
                    Assert.AreEqual(5000 - (healDef.BasePrice * 25 + manaDef.BasePrice * 25), session.Inventory.Gold);

                    // 1ª conversa na Sala de Máquinas dispara diálogo completo de gratidão (7 falas)
                    int eventCount = 0;
                    session.OnDwarfShipGratitudeDialogueTriggered += _ => eventCount++;
                    Assert.IsFalse(session.KoorDwarfMerchant.HasPlayedShipGratitudeDialogue);
                    Assert.IsTrue(session.TalkToDwarfInShipEngineRoom(out var firstLines).Ok);
                    Assert.IsTrue(session.KoorDwarfMerchant.HasPlayedShipGratitudeDialogue);
                    Assert.AreEqual(1, eventCount);
                    Assert.AreEqual(7, firstLines.Count);
                    Assert.IsTrue(firstLines.Any(l => l.Text.Contains("Sala de Máquinas") && l.Text.Contains("Soberano") && l.Text.Contains("acabou o limite")));

                    // 2ª conversa não dispara novamente a cena de introdução
                    Assert.IsTrue(session.TalkToDwarfInShipEngineRoom(out var secondLines).Ok);
                    Assert.AreEqual(1, eventCount);
                    Assert.AreEqual(1, secondLines.Count);

                    // Cena também está registrada no CrewDialogueAndBanterCatalog
                    var catalogScene = CrewDialogueAndBanterCatalog.GetScene(KoorDwarfMerchantSystem.ShipGratitudeSceneId);
                    Assert.NotNull(catalogScene);
                    Assert.AreEqual(7, catalogScene.Turns.Count);

                    // Save/Load preserva Sala de Máquinas, 0% juros, estoque ilimitado e flag do diálogo!
                    Assert.IsTrue(session.SaveToManualSlot(1, "Nave · Sala de Máquinas", tempDir).Ok);
                    Assert.IsTrue(restored.LoadFromManualSlot(1, tempDir).Ok);
                    Assert.IsTrue(restored.KoorDwarfMerchant.IsRescuedToShipEngineRoom);
                    Assert.AreEqual(DwarfMerchantLocation.ShipEngineRoom, restored.KoorDwarfMerchant.Location);
                    Assert.IsTrue(restored.KoorDwarfMerchant.HasPlayedShipGratitudeDialogue);
                    Assert.AreEqual(healDef.BasePrice, restored.KoorDwarfMerchant.GetBuyPrice("pot_heal"));
                    Assert.Less(restored.KoorDwarfMerchant.GetRemainingStock("pot_heal"), 0);
                }
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
