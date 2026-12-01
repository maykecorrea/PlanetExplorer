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
    }
}
