using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public class ChronologicalMissionsAndCheckpointSaveTests
    {
        [Test]
        public void ChronologicalSequence_PrologueToChapter01ToMotherShipToVaelMoraToChapter03_AdvancesMonotonically()
        {
            var session = new GameSession(7742);
            session.ConfigureNewGameHero("Vespera", isFemale: true);
            Assert.AreEqual(0, session.MainStory.CurrentChapterIndex, "Novo jogo inicia no Prólogo (índice 0).");

            // 1. Prólogo -> Capítulo I (Khar-Dûn)
            var launchRes = session.CompletePrologueAndLaunchChapter01();
            Assert.IsTrue(launchRes.Ok);
            Assert.AreEqual(1, session.MainStory.CurrentChapterIndex, "Após o Prólogo, Crônica Principal deve avançar para Capítulo I (Khar-Dûn).");
            Assert.AreEqual("anu_01_khar_dun", MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory).ChapterId);
            Assert.IsTrue(session.MainStory.CompletedChapterIds.Contains("anu_00_prologo"));
            Assert.IsTrue(session.SideQuests.IsClassUnlocked("vanguarda"), "Conclusão do Prólogo deve liberar classe Vanguarda.");

            // 2. Marcos da Trilogia de Khar-Dûn (A -> B -> C -> Nave-Mãe)
            session.Chapter01Trilogy.RecruitValeriusKorrAtEastGate();
            Assert.IsTrue(session.Chapter01Trilogy.EnterCenarioB());
            session.Chapter01Trilogy.InspectCenarioBTablet();
            session.Chapter01Trilogy.CenarioBPillarPuzzleSolved = true;
            session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized = true;
            session.RecordCenarioBFloatingCrystalCollected();
            Assert.IsTrue(session.Chapter01Trilogy.CenarioBFloatingCrystalCollected);
            Assert.IsTrue(session.Chapter01Trilogy.CenarioBHiddenPortalActive);
            Assert.IsTrue(session.MainStory.ChapterPuzzleSolved);
            Assert.GreaterOrEqual(session.MainStory.SwordFragmentsCollected, 1, "Cristal Flutuante deve registrar o 1º Fragmento da Espada.");

            Assert.IsTrue(session.Chapter01Trilogy.EnterCenarioC());
            Assert.IsTrue(session.Chapter01Trilogy.CompleteKoorDwarfShopTutorial());

            var boardRes = session.CompleteChapter01AndBoardMotherShip(MotherShipDeckLevel.Level1_Cockpit);
            Assert.IsTrue(boardRes.Ok);
            Assert.IsTrue(session.Journey.Chapter01Completed);
            Assert.IsTrue(session.Chapter01Trilogy.Phase1Completed, "Embarque na Nave-Mãe deve marcar Phase1Completed = true.");
            Assert.AreEqual(2, session.MainStory.CurrentChapterIndex, "Após concluir Khar-Dûn, Crônica deve avançar para Capítulo II (Vael-Mora).");
            Assert.AreEqual("anu_02_vael_mora", MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory).ChapterId);
            Assert.IsTrue(session.MainStory.CompletedChapterIds.Contains("anu_01_khar_dun"));
            Assert.IsTrue(session.MainStory.RecruitedLegendaryIds.Contains("grao_arquiteto_lamina"));

            // 3. Capítulo II (Vael-Mora) -> Capítulo III + Missão Oficina do Anão
            var vm = new VaelMoraProgress
            {
                ArrivalCutsceneSeen = true,
                ScannerOutpostActivated = true,
                AureliaRecruited = true,
                GateArrivalDialogueSeen = true,
                GateOpened = true,
                TempleSolved = true,
                VaelDefeated = true
            };
            session.SaveVaelMoraProgress(vm.ToSaveString());
            Assert.IsTrue(session.MainStory.RecruitedLegendaryIds.Contains("paladina_solar"), "Aurelia recrutada em Vael-Mora deve espelhar no MainStory.");
            Assert.IsFalse(session.Journey.Chapter02Completed, "SaveVaelMoraProgress não deve antecipar Chapter02Completed antes de CompleteChapter02VaelMora.");

            var ch2Res = session.CompleteChapter02VaelMora(out bool newlyGranted);
            Assert.IsTrue(ch2Res.Ok);
            Assert.IsTrue(newlyGranted);
            Assert.IsTrue(session.Journey.Chapter02Completed);
            Assert.AreEqual(3, session.MainStory.CurrentChapterIndex, "Após concluir Vael-Mora, Crônica deve avançar para Capítulo III (Ferrum-IX).");
            Assert.AreEqual("anu_03_ferrum_ix", MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory).ChapterId);
            Assert.IsTrue(session.MainStory.CompletedChapterIds.Contains("anu_02_vael_mora"));
            Assert.GreaterOrEqual(session.MainStory.SwordFragmentsCollected, 2);
            Assert.IsTrue(session.Journey.IsDwarfForgeMissionActive, "Missão da Forja do Anão deve ativar logo após Vael-Mora.");
        }

        [Test]
        public void LegacyStuckSave_AtChapterIndexZero_AutoHealsChronologicallyOnLoad()
        {
            string dir = Path.Combine(Path.GetTempPath(), "pd_chrono_heal_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(dir);
                var stuck = new GameSession(9101);
                stuck.ConfigureSaveRepository(repo);
                stuck.Journey.PrologueCompleted = true;
                stuck.Journey.Chapter01Completed = true;
                stuck.Journey.Chapter02Completed = true;
                stuck.Journey.CurrentStage = PlayerJourneyStage.MotherShipHub;
                // Simula save antigo travado no índice 0 (Prólogo) com Phase1Completed ainda false
                stuck.MainStory.CurrentChapterIndex = 0;
                stuck.MainStory.CompletedChapterIds.Clear();
                stuck.Chapter01Trilogy.Phase1Completed = false;

                Assert.IsTrue(repo.SaveToSlot(stuck, 1, "Nave-Mãe · Ponte de Comando"));

                var loaded = new GameSession(9101);
                loaded.ConfigureSaveRepository(repo);
                Assert.IsTrue(loaded.LoadFromManualSlot(1).Ok);

                Assert.AreEqual(3, loaded.MainStory.CurrentChapterIndex, "Load deve curar automaticamente save travado no índice 0 para o Capítulo III.");
                Assert.IsTrue(loaded.MainStory.CompletedChapterIds.Contains("anu_00_prologo"));
                Assert.IsTrue(loaded.MainStory.CompletedChapterIds.Contains("anu_01_khar_dun"));
                Assert.IsTrue(loaded.MainStory.CompletedChapterIds.Contains("anu_02_vael_mora"));
                Assert.IsTrue(loaded.Chapter01Trilogy.Phase1Completed, "Phase1Completed deve ser reconciliado com Journey.Chapter01Completed.");

                var tracker = PlanetDiscover.Presentation.UI.HudQuestTrackerModel.Build(loaded);
                Assert.Greater(tracker.Count, 0);
                StringAssert.DoesNotContain("Khar-Dûn", tracker[0].Title, "HUD não deve mais exibir missão de Khar-Dûn após Cap. I e II concluídos.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ConfigureNewGameHero_ResetsAllMissionAndTrilogyProgress_NoCrossCampaignLeak()
        {
            var session = new GameSession(3141);
            session.CompletePrologueAndLaunchChapter01();
            session.Chapter01Trilogy.RecruitValeriusKorrAtEastGate();
            session.CompleteChapter01AndBoardMotherShip();
            session.CompleteChapter02VaelMora(out _);
            session.MarkPendingRestoreExactSavedPose();

            Assert.AreEqual(3, session.MainStory.CurrentChapterIndex);
            Assert.IsTrue(session.Chapter01Trilogy.Phase1Completed);

            session.ConfigureNewGameHero("AeliraNova", isFemale: true);

            Assert.AreEqual(0, session.MainStory.CurrentChapterIndex, "Novo Jogo deve zerar MainStory para Prólogo.");
            Assert.AreEqual(0, session.MainStory.CompletedChapterIds.Count);
            Assert.AreEqual(0, session.MainStory.RecruitedLegendaryIds.Count);
            Assert.IsFalse(session.Chapter01Trilogy.Phase1Completed);
            Assert.IsFalse(session.Chapter01Trilogy.ValeriusKorrRecruited);
            Assert.IsFalse(session.Journey.Chapter01Completed);
            Assert.IsFalse(session.Journey.Chapter02Completed);
            Assert.IsFalse(session.PendingRestoreExactSavedPose);
        }

        [Test]
        public void CheckpointProximity_PersistsRealFullSaveGame_WithExactWorldPoseAndDeck_AndRestoresOnLoadMostRecentSave()
        {
            string dir = Path.Combine(Path.GetTempPath(), "pd_cp_fullsave_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(dir);
                var session = new GameSession(4420);
                session.ConfigureSaveRepository(repo);
                session.ConfigureNewGameHero("KaelTest", isFemale: false);
                session.CompletePrologueAndLaunchChapter01();
                session.Inventory.Gold = 12345;
                session.RestoreActiveMotherShipDeck(MotherShipDeckLevel.Level2_EngineRoom);

                var res = session.ActivateAndPersistCheckpoint(
                    socketName: "Socket_Checkpoint_Cratera",
                    locationLabel: "Khar-Dûn · Cratera da Nave — Checkpoint",
                    sceneName: "Scene_KharDun_CenarioA",
                    out int persistedSlot,
                    worldX: 42.75f,
                    worldZ: -18.50f,
                    yawDegrees: 135f);

                Assert.IsTrue(res.Ok);
                Assert.AreEqual(1, persistedSlot, "1ª campanha deve gravar Save Game completo no Slot 1.");
                Assert.IsTrue(repo.Exists("save_slot_1"));
                Assert.IsTrue(repo.Exists(LocalJsonSaveRepository.GetCampaignCheckpointSlotName(session.CampaignId)));

                var reloaded = new GameSession(4420);
                reloaded.ConfigureSaveRepository(repo);
                Assert.IsTrue(reloaded.HasAnySavedGame());

                var loadRes = reloaded.LoadMostRecentSave(out int loadedSlot, out SaveSlotSummary summary);
                Assert.IsTrue(loadRes.Ok);
                Assert.AreEqual(1, loadedSlot);
                Assert.IsNotNull(summary);
                Assert.AreEqual(12345, reloaded.Inventory.Gold);
                Assert.AreEqual("Scene_KharDun_CenarioA", reloaded.CurrentSaveSceneName);
                Assert.AreEqual("Socket_Checkpoint_Cratera", reloaded.LastCheckpointSocketName);
                Assert.AreEqual(42.75f, reloaded.HeroWorldX, 0.01f);
                Assert.AreEqual(-18.50f, reloaded.HeroWorldZ, 0.01f);
                Assert.AreEqual(135f, reloaded.HeroYawDegrees, 0.01f);
                Assert.AreEqual(MotherShipDeckLevel.Level2_EngineRoom, reloaded.ActiveMotherShipDeck);
                Assert.IsTrue(reloaded.PendingRestoreExactSavedPose);
                Assert.IsTrue(reloaded.ConsumePendingRestoreExactSavedPose());
                Assert.IsFalse(reloaded.ConsumePendingRestoreExactSavedPose(), "Flag de restauração exata deve ser consumida 1 única vez.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void CheckpointSave_WhenAllFourSlotsOwnedByOtherCampaigns_DoesNotOverwrite_AndLoadMostRecentSaveStillLoadsCampaignCheckpoint()
        {
            string dir = Path.Combine(Path.GetTempPath(), "pd_cp_4full_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(dir);

                for (int slot = 1; slot <= 4; slot++)
                {
                    var other = new GameSession(1000 + slot);
                    other.ConfigureSaveRepository(repo);
                    other.ConfigureNewGameHero($"HeroSlot{slot}", isFemale: false);
                    other.Inventory.Gold = 100 * slot;
                    Assert.IsTrue(other.SaveToManualSlot(slot, $"Campanha {slot}").Ok);
                }

                // Garante timestamp estritamente posterior para a 5ª campanha
                System.Threading.Thread.Sleep(25);

                var camp5 = new GameSession(5005);
                camp5.ConfigureSaveRepository(repo);
                camp5.ConfigureNewGameHero("VesperaCamp5", isFemale: true);
                camp5.Inventory.Gold = 7777;

                var cpRes = camp5.ActivateAndPersistCheckpoint(
                    socketName: "Socket_L2_ShipCheckpoint",
                    locationLabel: "Nave-Mãe · Sala de Máquinas — Checkpoint",
                    sceneName: "Scene_MotherShip_Base",
                    out int persistedSlot,
                    worldX: 11.25f,
                    worldZ: 6.50f,
                    yawDegrees: 210f);

                Assert.IsTrue(cpRes.Ok);
                Assert.AreEqual(0, persistedSlot, "Com os 4 slots ocupados por outras campanhas, não pode sobrescrever nenhum slot.");

                // Verifica que os 4 slots continuam íntegros
                for (int slot = 1; slot <= 4; slot++)
                {
                    var check = new GameSession(1000 + slot);
                    check.ConfigureSaveRepository(repo);
                    Assert.IsTrue(check.LoadFromManualSlot(slot).Ok);
                    Assert.AreEqual(100 * slot, check.Inventory.Gold);
                }

                // Mas o Continuar (LoadMostRecentSave) encontra e carrega o Save Game da 5ª campanha!
                var continued = new GameSession(5005);
                continued.ConfigureSaveRepository(repo);
                var contRes = continued.LoadMostRecentSave(out int loadedManualSlot, out _);
                Assert.IsTrue(contRes.Ok);
                Assert.AreEqual(0, loadedManualSlot);
                Assert.AreEqual(7777, continued.Inventory.Gold);
                Assert.AreEqual("Scene_MotherShip_Base", continued.CurrentSaveSceneName);
                Assert.AreEqual(11.25f, continued.HeroWorldX, 0.01f);
                Assert.AreEqual(6.50f, continued.HeroWorldZ, 0.01f);
                Assert.AreEqual(210f, continued.HeroYawDegrees, 0.01f);
                Assert.IsTrue(continued.PendingRestoreExactSavedPose);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
