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
        public void CenarioC_PostBossCollapse_DoorDilemma_SaveKoor_DwarfTalk_2MinEscape_AndMinimapTargets()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pd_cenarioC_collapse_" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var session = new GameSession())
                {
                    session.Inventory.Gold = 555;
                    Assert.IsTrue(session.EnterCenarioCBossArenaWithAutoCheckpoint(tempDir).Ok);

                    Assert.AreEqual(5.0f, KharDunCenarioCBossDilemmaState.PostBossCollapseDelaySeconds, 0.001f);
                    Assert.AreEqual(120.0f, KharDunCenarioCBossDilemmaState.EvacuationEscapeTimeLimitSeconds, 0.001f);

                    // 1. Derrota do Boss -> após 5s inicia desabamento -> abre dilema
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

                    // 2. Abre dilema -> escolhe Salvar todos da Vila de Koor -> timer de 2 minutos (120s) inicia IMEDIATAMENTE!
                    session.BeginCenarioCSlowMoDecision();
                    Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                    Assert.IsTrue(session.CenarioCBossDilemma.DirectExitSealed);
                    Assert.IsTrue(session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk);
                    Assert.IsTrue(session.CenarioCBossDilemma.EvacuationCountdownActive);
                    Assert.AreEqual(120.0f, session.CenarioCBossDilemma.RemainingEvacuationSeconds, 0.001f);
                    Assert.AreEqual("02:00", CenarioCSlowMoDilemmaOverlay.FormatCountdownTimer(120.0f));

                    Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                        KharDunSceneKind.CenarioC_CidadeDoKoorEColosso,
                        session.Chapter01Trilogy,
                        session.CenarioCBossDilemma,
                        out sock, out _, out lbl));
                    Assert.AreEqual("Socket_NPC_DwarfMerchant", sock);
                    Assert.AreEqual("FALAR COM O ANÃO", lbl);

                    // 3. Corre 10s até O Anão e conversa -> contagem de 2 minutos continua correndo e minimapa aponta para a entrada original!
                    Assert.IsFalse(session.TickCenarioCEvacuationEscape(10.0f, tempDir));
                    Assert.IsTrue(session.TalkToDwarfForCenarioCEvacuation().Ok);
                    Assert.IsFalse(session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk);
                    Assert.IsTrue(session.CenarioCBossDilemma.DwarfEvacuationTalked);
                    Assert.IsTrue(session.CenarioCBossDilemma.EvacuationCountdownActive);
                    Assert.AreEqual(110.0f, session.CenarioCBossDilemma.RemainingEvacuationSeconds, 0.001f);

                    Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                        KharDunSceneKind.CenarioC_CidadeDoKoorEColosso,
                        session.Chapter01Trilogy,
                        session.CenarioCBossDilemma,
                        out sock, out _, out lbl));
                    Assert.AreEqual("Socket_EntryPortal_FromCenarioB", sock);
                    StringAssert.Contains("SAIR DA CAVERNA", lbl);

                    // 4. Se demorar 109.5s ainda está vivo; mais 0.6s -> morre e precisa matar o Boss de novo!
                    Assert.IsFalse(session.TickCenarioCEvacuationEscape(109.5f, tempDir));
                    Assert.IsTrue(session.CenarioCBossDilemma.EvacuationCountdownActive);

                    bool diedEvent = false;
                    session.OnCenarioCDilemmaTimedOutDeath += _ => diedEvent = true;
                    session.Inventory.Gold = 999;
                    Assert.IsTrue(session.TickCenarioCEvacuationEscape(0.6f, tempDir));
                    Assert.IsTrue(diedEvent);
                    Assert.IsFalse(session.CenarioCBossDilemma.BossDefeated, "Ao estourar 2 minutos, o jogador precisa matar o Boss novamente.");
                    Assert.IsFalse(session.CenarioCBossDilemma.EvacuationCountdownActive);
                    Assert.AreEqual(555, session.Inventory.Gold, "Checkpoint pré-Boss deve restaurar o estado antes da luta.");

                    // 5. Segunda tentativa: vence dentro dos 2 minutos -> escapa e salva O Anão na Nave-Mãe!
                    session.CompleteCenarioCBossAndPlayTremorVideo();
                    session.BeginCenarioCCavernCollapseToDoor();
                    session.BeginCenarioCSlowMoDecision();
                    Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                    Assert.IsTrue(session.TalkToDwarfForCenarioCEvacuation().Ok);
                    Assert.IsFalse(session.TickCenarioCEvacuationEscape(45.0f, tempDir));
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

                // Valida que a malha do Super Baú está em pé (preservando rotação do FBX) e com a base apoiada no chão (Y = 0 local do pivô).
                Vector3 euler = inter.transform.eulerAngles;
                Assert.AreEqual(0f, Mathf.DeltaAngle(0f, euler.x), 0.1f, "Super Baú não pode ter pitch/inclinação em X.");
                Assert.AreEqual(0f, Mathf.DeltaAngle(0f, euler.z), 0.1f, "Super Baú não pode ter roll/inclinação em Z.");
                if (inter.ClosedModelRoot != null && TreasureChestModelFit.TryGetMeshBoundsIn(inter.ClosedModelRoot, inter.VisualRoot, out var localBounds))
                {
                    Assert.AreEqual(0f, localBounds.min.y, 0.03f, "Base da malha do Super Baú deve apoiar rente ao chão (nunca enfiada em -0,64 m).");
                    Assert.Greater(localBounds.size.y, 1.35f, "Super Baú deve ficar em pé (~1,63 m de altura), nunca tombado de lado.");
                }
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
        public void CenarioC_EscapeWithin2Min_StopsTimer_RoutesBackThroughCenarioBAndA_ToCrashedShipDialogueAndVideo()
        {
            using (var session = new GameSession())
            {
                session.CompleteCenarioCBossAndPlayTremorVideo();
                session.BeginCenarioCCavernCollapseToDoor();
                session.BeginCenarioCSlowMoDecision();
                Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                Assert.IsTrue(session.TalkToDwarfForCenarioCEvacuation().Ok);
                Assert.IsTrue(session.CenarioCBossDilemma.EvacuationCountdownActive);

                // Saiu da caverna do Cenário C dentro dos 2 minutos (02:00) -> encerra o cronômetro e inicia retorno pelos mapas!
                session.CenarioCBossDilemma.BeginReturnJourneyToCrashedShip();
                session.Chapter01Trilogy.UpdateObjectiveAfterCenarioCDilemma(session.CenarioCBossDilemma);

                Assert.IsFalse(session.CenarioCBossDilemma.EvacuationCountdownActive, "Timer de 2 minutos deve encerrar assim que sair da caverna.");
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

        [Test]
        public void CenarioC_AbandonEveryone_PlacesPartyAtCaveExit_CancelsTimers_AndKeepsConsequenceFlags()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pd_cenarioC_abandon_exit_" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var session = new GameSession())
                {
                    session.Inventory.Gold = 640;
                    Assert.IsTrue(session.EnterCenarioCBossArenaWithAutoCheckpoint(tempDir).Ok);
                    session.CompleteCenarioCBossAndPlayTremorVideo();
                    session.BeginCenarioCCavernCollapseToDoor();
                    session.BeginCenarioCSlowMoDecision();

                    Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.AbandonCityGoDirect).Ok);

                    var dilemma = session.CenarioCBossDilemma;
                    Assert.AreEqual(CenarioCDilemmaChoice.AbandonCityGoDirect, dilemma.ChosenOption);
                    Assert.AreEqual(CenarioCBossSequencePhase.DecisionResolved, dilemma.Phase);
                    Assert.IsTrue(dilemma.KorrCityAbandoned, "A cicatriz de abandono com Korr precisa permanecer.");
                    Assert.IsFalse(dilemma.KorrLoyaltyEarned);
                    Assert.AreEqual(KharDunCenarioCBossDilemmaState.ConsequenceKorrAbandonedFuture, dilemma.FutureKorrConsequenceTag);
                    Assert.IsFalse(dilemma.DirectExitSealed);
                    Assert.IsFalse(dilemma.MustBacktrackThroughEntry);
                    Assert.IsFalse(dilemma.AwaitingDwarfEvacuationTalk);
                    Assert.IsFalse(dilemma.EvacuationCountdownActive, "Nenhum timer de evacuação pode ficar pendente após abandonar.");
                    Assert.IsFalse(dilemma.IsCavernCollapsing);
                    Assert.IsTrue(dilemma.PendingReturnToCrashedShip, "O fluxo segue como se o herói já tivesse saído da caverna.");
                    Assert.AreEqual(0f, dilemma.RemainingEvacuationSeconds, 0.001f);
                    Assert.IsFalse(session.TickCenarioCEvacuationEscape(25f, tempDir), "Tick de evacuação não deve matar nem rebobinar após o abandono.");
                    Assert.IsTrue(dilemma.BossDefeated, "O abandono não pode devolver o jogador à luta do Boss.");
                    Assert.AreEqual(640, session.Inventory.Gold);

                    Assert.AreEqual(Chapter01MapId.Map1_KharDunSurface, session.Chapter01Trilogy.ActiveMap);
                    if (session.Chapter01 != null)
                        Assert.AreEqual(Chapter01MapId.Map1_KharDunSurface, session.Chapter01.CurrentMap);
                    Assert.AreEqual(CenarioCAbandonEscapeRules.CaveExitSocketId, session.LastCheckpointSocketName);
                    Assert.AreEqual(CenarioCAbandonEscapeRules.CaveExitCheckpointLabel, session.CurrentSaveLocationLabel);
                    Assert.IsTrue(
                        CenarioCAbandonEscapeRules.IsNearCaveExit(session.HeroWorldX, session.HeroWorldZ),
                        $"Herói deveria estar na saída da caverna, não em ({session.HeroWorldX:0.00}, {session.HeroWorldZ:0.00}).");

                    Assert.IsTrue(KharDunMinimapSceneSource.TryResolveMissionTarget(
                        KharDunSceneKind.CenarioA_CrateraDaNave,
                        session.Chapter01Trilogy,
                        dilemma,
                        out string sockA, out _, out string lblA));
                    Assert.AreEqual("Socket_CrashedShip", sockA);
                    Assert.AreEqual("NAVE ACIDENTADA", lblA);

                    Assert.AreEqual(CenarioCAbandonEscapeRules.CaveExitSceneName, KharDunSceneRuntimeController.SceneNameA);
                    Assert.AreEqual("Socket_CaveEntrance_Arch", CenarioCAbandonEscapeRules.CaveExitSocketId);

                    // Recompensas / flags persistem no save; O Anão NÃO é resgatado.
                    Assert.IsTrue(session.SaveToManualSlot(1, session.CurrentSaveLocationLabel, tempDir).Ok);
                    using (var loaded = new GameSession())
                    {
                        Assert.IsTrue(loaded.LoadFromManualSlot(1, tempDir).Ok);
                        Assert.IsTrue(loaded.CenarioCBossDilemma.KorrCityAbandoned);
                        Assert.AreEqual(KharDunCenarioCBossDilemmaState.ConsequenceKorrAbandonedFuture, loaded.CenarioCBossDilemma.FutureKorrConsequenceTag);
                        Assert.IsTrue(loaded.CenarioCBossDilemma.PendingReturnToCrashedShip);
                        Assert.IsFalse(loaded.CenarioCBossDilemma.EvacuationCountdownActive);
                        Assert.AreEqual(CenarioCAbandonEscapeRules.CaveExitSocketId, loaded.LastCheckpointSocketName);
                        Assert.IsTrue(CenarioCAbandonEscapeRules.IsNearCaveExit(loaded.HeroWorldX, loaded.HeroWorldZ));
                    }

                    session.CompleteCenarioCBacktrackEscapeToShip();
                    Assert.IsFalse(session.KoorDwarfMerchant.IsRescuedToShipEngineRoom);
                }
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void CenarioC_SaveKoorChoice_StillRequiresEvacuation_DoesNotTeleportToCaveExit()
        {
            using (var session = new GameSession())
            {
                session.CompleteCenarioCBossAndPlayTremorVideo();
                session.BeginCenarioCCavernCollapseToDoor();
                session.BeginCenarioCSlowMoDecision();
                Assert.IsTrue(session.ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice.SaveCidadeDoKoor).Ok);
                Assert.IsTrue(session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk);
                Assert.IsTrue(session.CenarioCBossDilemma.IsCavernCollapsing);
                Assert.IsFalse(session.CenarioCBossDilemma.PendingReturnToCrashedShip);
                Assert.IsFalse(CenarioCAbandonEscapeRules.IsNearCaveExit(session.HeroWorldX, session.HeroWorldZ));
                Assert.AreNotEqual(CenarioCAbandonEscapeRules.CaveExitSocketId, session.LastCheckpointSocketName);
            }
        }

        [Test]
        public void AbandonEscapeRules_ResolvesCaveExitInFrontOfArch_TowardCrashedShip()
        {
            Assert.IsTrue(CenarioCAbandonEscapeRules.TryResolveCaveExitWorldPosition(out float x, out float y, out float z, out float yaw));
            var grid = KharDunCenarioAGridData.Build();
            var arch = grid.Sockets.Find(s => s.Name == "Socket_CaveEntrance_Arch");
            Assert.IsNotNull(arch);
            float archX = KharDunCenarioAGridData.GridToWorldX(arch.GridX);
            float archZ = KharDunCenarioAGridData.GridToWorldZ(arch.GridY);
            float dist = Mathf.Sqrt((x - archX) * (x - archX) + (z - archZ) * (z - archZ));
            Assert.AreEqual(CenarioCAbandonEscapeRules.CaveExitStandoffMeters, dist, 0.05f);
            Assert.GreaterOrEqual(y, 0f);
            Assert.GreaterOrEqual(yaw, 0f);
            Assert.Less(yaw, 360.001f);
            Assert.IsTrue(CenarioCAbandonEscapeRules.IsNearCaveExit(x, z, 0.1f));
        }

        [Test]
        public void AbandonEscapeTransition_CompletesImmediatelyInEditMode_WithFlashAndNoRaycast()
        {
            var host = new GameObject("AbandonEscapeTransitionTestHost");
            try
            {
                var fx = host.AddComponent<CenarioCAbandonEscapeTransition>();
                bool done = false;
                fx.Play(() => done = true);
                Assert.IsTrue(done, "Em Edit Mode a transição precisa completar no mesmo instante.");
                Assert.IsTrue(fx.Completed);
                Assert.IsFalse(fx.IsPlaying);
                Assert.Greater(fx.PeakFlashAlpha, 0.5f);
                Assert.AreEqual(1f, fx.CurrentAlpha, 0.001f);

                var veil = host.GetComponentInChildren<UnityEngine.UI.Image>(true);
                Assert.IsNotNull(veil);
                Assert.IsFalse(veil.raycastTarget, "O véu da transição não pode bloquear cliques.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                Time.timeScale = 1f;
            }
        }
    }
}
