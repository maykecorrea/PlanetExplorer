using PlanetDiscover.Core;
using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.World;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class CenarioCCollapseAndEvacuationTests
    {
        // Os textos esperados são PT-BR; o idioma persistido (PlayerPrefs compartilhado entre execuções/capturas EN) não pode vazar.
        private GameLanguage _savedLanguageForPtAssertions;

        [SetUp]
        public void PinPortugueseLanguage()
        {
            GameSettingsManager.EnsureLoaded();
            _savedLanguageForPtAssertions = GameSettingsManager.CurrentLanguage;
            GameSettingsManager.SetLanguage(GameLanguage.BR);
        }

        [TearDown]
        public void RestoreLanguage()
        {
            GameSettingsManager.SetLanguage(_savedLanguageForPtAssertions);
        }

        [Test]
        public void CenarioC_PostBossCollapse_DoorDilemma_SaveKoor_DwarfTalk_25sEscape_AndMinimapTargets()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pd_cenarioC_collapse_" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var session = new GameSession())
                {
                    session.Inventory.Gold = 555;
                    Assert.IsTrue(session.EnterCenarioCBossArenaWithAutoCheckpoint(tempDir).Ok);

                    // 1. Derrota do Boss -> vídeo da derrota -> inicia desabamento até a porta
                    session.CompleteCenarioCBossAndPlayTremorVideo();
                    session.BeginCenarioCCavernCollapseToDoor();
                    Assert.AreEqual(CenarioCBossSequencePhase.CavernCollapsingToDoor, session.CenarioCBossDilemma.Phase);
                    Assert.IsTrue(session.CenarioCBossDilemma.IsCavernCollapsing);

                    Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                        KharDunSceneKind.CenarioC_CidadeDoKoorEColosso,
                        session.Chapter01Trilogy,
                        session.CenarioCBossDilemma,
                        out string sock, out _, out string lbl));
                    Assert.AreEqual("Socket_CollapsingGallery_Korr", sock);
                    Assert.AreEqual("PORTA DE SAÍDA", lbl);

                    // 2. Chega na porta -> abre dilema -> escolhe Salvar todos da Vila de Koor
                    session.BeginCenarioCSlowMoDecision();
                    Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                    Assert.IsTrue(session.CenarioCBossDilemma.DirectExitSealed);
                    Assert.IsTrue(session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk);
                    Assert.IsFalse(session.CenarioCBossDilemma.EvacuationCountdownActive);

                    Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                        KharDunSceneKind.CenarioC_CidadeDoKoorEColosso,
                        session.Chapter01Trilogy,
                        session.CenarioCBossDilemma,
                        out sock, out _, out lbl));
                    Assert.AreEqual("Socket_NPC_DwarfMerchant", sock);
                    Assert.AreEqual("FALAR COM O ANÃO", lbl);

                    // 3. Conversa com O Anão -> inicia contagem regressiva de 25s e minimapa aponta para a entrada original!
                    Assert.IsTrue(session.TalkToDwarfForCenarioCEvacuation().Ok);
                    Assert.IsFalse(session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk);
                    Assert.IsTrue(session.CenarioCBossDilemma.DwarfEvacuationTalked);
                    Assert.IsTrue(session.CenarioCBossDilemma.EvacuationCountdownActive);
                    Assert.AreEqual(25.0f, session.CenarioCBossDilemma.RemainingEvacuationSeconds, 0.001f);

                    Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                        KharDunSceneKind.CenarioC_CidadeDoKoorEColosso,
                        session.Chapter01Trilogy,
                        session.CenarioCBossDilemma,
                        out sock, out _, out lbl));
                    Assert.AreEqual("Socket_EntryPortal_FromCenarioB", sock);
                    StringAssert.Contains("SAIR DA CAVERNA", lbl);

                    // 4. Se demorar 24.5s ainda está vivo; mais 0.6s -> morre e precisa matar o Boss de novo!
                    Assert.IsFalse(session.TickCenarioCEvacuationEscape(24.5f, tempDir));
                    Assert.IsTrue(session.CenarioCBossDilemma.EvacuationCountdownActive);

                    bool diedEvent = false;
                    session.OnCenarioCDilemmaTimedOutDeath += _ => diedEvent = true;
                    session.Inventory.Gold = 999;
                    Assert.IsTrue(session.TickCenarioCEvacuationEscape(0.6f, tempDir));
                    Assert.IsTrue(diedEvent);
                    Assert.IsFalse(session.CenarioCBossDilemma.BossDefeated, "Ao estourar 25s, o jogador precisa matar o Boss novamente.");
                    Assert.IsFalse(session.CenarioCBossDilemma.EvacuationCountdownActive);
                    Assert.AreEqual(555, session.Inventory.Gold, "Checkpoint pré-Boss deve restaurar o estado antes da luta.");

                    // 5. Segunda tentativa: vence dentro dos 25s -> escapa e salva O Anão na Nave-Mãe!
                    session.CompleteCenarioCBossAndPlayTremorVideo();
                    session.BeginCenarioCCavernCollapseToDoor();
                    session.BeginCenarioCSlowMoDecision();
                    Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                    Assert.IsTrue(session.TalkToDwarfForCenarioCEvacuation().Ok);
                    Assert.IsFalse(session.TickCenarioCEvacuationEscape(12.0f, tempDir));
                    Assert.IsTrue(session.CompleteCenarioCBacktrackEscapeToShip().Ok);
                    Assert.IsTrue(session.CenarioCBossDilemma.BacktrackEscapeCompleted);
                    Assert.IsFalse(session.CenarioCBossDilemma.IsCavernCollapsing);
                    Assert.IsTrue(session.KoorDwarfMerchant.IsRescuedToShipEngineRoom);
                }
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void CutsceneVideoOverlay_ResolvesBossDefeatAndKoorFallsVideoPaths()
        {
            string bossPath = CutsceneVideoOverlayController.ResolveVideoAbsolutePath(KharDunCenarioCBossDilemmaState.TremorVideoCueId);
            string koorFallsPath = CutsceneVideoOverlayController.ResolveVideoAbsolutePath(KharDunCenarioCBossDilemmaState.KoorFallsVideoCueId);

            StringAssert.EndsWith("khardun_cenarioC_ending.mp4", bossPath.Replace('\\', '/'));
            StringAssert.EndsWith("khardun_cenarioC_koor_falls.mp4", koorFallsPath.Replace('\\', '/'));
            Assert.IsTrue(CutsceneVideoOverlayController.IsChapter01BossVictoryVideo(KharDunCenarioCBossDilemmaState.TremorVideoCueId));
            Assert.IsTrue(CutsceneVideoOverlayController.IsChapter01BossVictoryVideo(CutsceneVideoOverlayController.Chapter01EndingVideoRelativePath));
            Assert.IsFalse(CutsceneVideoOverlayController.IsChapter01BossVictoryVideo(KharDunCenarioCBossDilemmaState.KoorFallsVideoCueId));
        }

        [Test]
        public void CavernCollapseFallingRocks_SpawnsInLoopAndCleansUpOnStop()
        {
            var host = new GameObject("CollapseRocksTestHost");
            try
            {
                var ctrl = host.AddComponent<CavernCollapseFallingRocksController>();
                ctrl.SetCollapseActive(true, host.transform, _ => 0f);
                Assert.IsTrue(ctrl.IsCollapsing);
                Assert.Greater(ctrl.ActiveRockCount, 0, "Deve disparar pedras imediatamente ao iniciar o desabamento.");

                // Simula queda até o chão e fade out + novas pedras entrando em loop
                for (int i = 0; i < 60; i++)
                    ctrl.SimulateStepForTests(0.05f);
                Assert.Greater(ctrl.ActiveRockCount, 0, "Pedras devem continuar caindo em loop enquanto desabamento estiver ativo.");

                ctrl.SetCollapseActive(false);
                Assert.IsFalse(ctrl.IsCollapsing);
                Assert.AreEqual(0, ctrl.ActiveRockCount, "Ao encerrar o desabamento, todas as pedras devem sumir.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void BossSuperChest_SpawnsIn3DOnSampledFloorY_EvenWhenSessionFlagIsFalse()
        {
            var host = new GameObject("BossSuperChestTestHost");
            try
            {
                var session = new GameSession();
                bool dropped = session.TryRollAndSpawnSuperChestFromKill(
                    PlanetDiscover.Core.Monsters.MonsterCombatRank.UniqueBoss,
                    "Colosso Caranguejo Cósmico",
                    12.5f,
                    34.0f,
                    out var node,
                    "planet_khardun");
                Assert.IsTrue(dropped, "Chefe (UniqueBoss) tem 100% de chance de dropar o Super Baú.");
                Assert.IsNotNull(node);

                var chestCtrl = host.AddComponent<TreasureChestWorldController>();
                chestCtrl.SyncWithSession(
                    session,
                    visible: true,
                    planetIdOverride: "planet_khardun",
                    includeStaticPlanetChests: false,
                    groundYSampler: (_, __) => 0.90f,
                    playSkyDropOnNewDynamic: true);

                var inter = chestCtrl.GetInteractable(node.ChestId);
                Assert.IsNotNull(inter, "Super Baú precisa instanciar em 3D imediatamente após o Boss morrer.");
                Assert.AreEqual(0.90f, inter.transform.position.y, 0.01f, "Super Baú deve pousar no piso real da arena (0,90 m), nunca enterrado em 0,45 m.");
                Assert.IsTrue(inter.CanShowInteractPrompt);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void DilemmaOverlay_BothChoiceButtonsUseExactSameNeutralColor_NoGreenOrRed()
        {
            var host = new GameObject("DilemmaColorTestHost");
            try
            {
                var session = new GameSession();
                var overlay = host.AddComponent<CenarioCSlowMoDilemmaOverlay>();
                overlay.BeginSlowMoDecision(session);

                var btn1 = host.transform.Find("CenarioCSlowMoDilemmaCanvas/DecisionPanel/BtnSaveCidadeDoKoor");
                var btn2 = host.transform.Find("CenarioCSlowMoDilemmaCanvas/DecisionPanel/BtnAbandonGoDirect");
                Assert.IsNotNull(btn1);
                Assert.IsNotNull(btn2);

                Color c1 = btn1.GetComponent<UnityEngine.UI.Image>().color;
                Color c2 = btn2.GetComponent<UnityEngine.UI.Image>().color;
                Assert.AreEqual(c1, c2, "As duas escolhas do dilema devem ter exatamente a MESMA cor (sem verde e sem vermelho).");
                Assert.AreEqual(CenarioCSlowMoDilemmaOverlay.UnifiedChoiceFillColor, c1);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                Time.timeScale = 1f;
            }
        }

        [Test]
        public void CenarioC_EscapeWithin25s_StopsTimer_RoutesBackThroughCenarioBAndA_ToCrashedShipDialogueAndVideo()
        {
            using (var session = new GameSession())
            {
                session.CompleteCenarioCBossAndPlayTremorVideo();
                session.BeginCenarioCCavernCollapseToDoor();
                session.BeginCenarioCSlowMoDecision();
                Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                Assert.IsTrue(session.TalkToDwarfForCenarioCEvacuation().Ok);
                Assert.IsTrue(session.CenarioCBossDilemma.EvacuationCountdownActive);

                // Saiu da caverna do Cenário C dentro dos 25s -> encerra o cronômetro e inicia retorno pelos mapas!
                session.CenarioCBossDilemma.BeginReturnJourneyToCrashedShip();
                session.Chapter01Trilogy.UpdateObjectiveAfterCenarioCDilemma(session.CenarioCBossDilemma);

                Assert.IsFalse(session.CenarioCBossDilemma.EvacuationCountdownActive, "Timer de 25s deve encerrar assim que sair da caverna.");
                Assert.IsFalse(session.CenarioCBossDilemma.IsCavernCollapsing);
                Assert.IsTrue(session.CenarioCBossDilemma.PendingReturnToCrashedShip);
                Assert.IsFalse(session.CenarioCBossDilemma.DwarfShipRepairCutsceneCompleted);

                // Minimapa no Cenário B aponta para a escada de volta à Cratera (Cenário A)
                Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                    KharDunSceneKind.CenarioB_CavernaDos4Pilares,
                    session.Chapter01Trilogy,
                    session.CenarioCBossDilemma,
                    out string sockB, out _, out string lblB));
                Assert.AreEqual("Socket_EntryStairs_CenarioB", sockB);
                Assert.AreEqual("SAIR P/ CRATERA", lblB);

                // Minimapa no Cenário A aponta direto para a Nave Acidentada
                Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                    KharDunSceneKind.CenarioA_CrateraDaNave,
                    session.Chapter01Trilogy,
                    session.CenarioCBossDilemma,
                    out string sockA, out _, out string lblA));
                Assert.AreEqual("Socket_CrashedShip", sockA);
                Assert.AreEqual("NAVE ACIDENTADA", lblA);

                // Diálogo emocional antes do vídeo: herói agradece e O Anão responde "Nada disso! Agora você é da família!"
                var lines = KharDunSceneRuntimeController.BuildCrashedShipDwarfFamilyDialogueLines("Kael");
                Assert.GreaterOrEqual(lines.Count, 3);
                Assert.AreEqual(EncounterSpeakerRole.Hero, ValeriusEncounterDialogue.RoleOf(lines[0]));
                Assert.AreEqual(EncounterSpeakerRole.Mentor, ValeriusEncounterDialogue.RoleOf(lines[1]));
                StringAssert.Contains("família", lines[1].Text.ToLowerInvariant());

                // Vídeo de conserto da nave resolvido e presente em StreamingAssets/Videos/
                string repairVideoPath = CutsceneVideoOverlayController.ResolveVideoAbsolutePath(
                    KharDunCenarioCBossDilemmaState.DwarfShipRepairVideoCueId);
                StringAssert.EndsWith("khardun_dwarf_ship_repair.mp4", repairVideoPath.Replace('\\', '/'));
                Assert.IsTrue(File.Exists(repairVideoPath), $"Vídeo de conserto ausente em: {repairVideoPath}");

                // Ao terminar o vídeo na Nave Acidentada -> conclui jornada de retorno e embarca na Nave-Mãe
                session.CenarioCBossDilemma.CompleteReturnToCrashedShipAndRepair();
                Assert.IsFalse(session.CenarioCBossDilemma.PendingReturnToCrashedShip);
                Assert.IsTrue(session.CenarioCBossDilemma.DwarfShipRepairCutsceneCompleted);
                Assert.IsTrue(session.CenarioCBossDilemma.BacktrackEscapeCompleted);
            }
        }
    }
}
