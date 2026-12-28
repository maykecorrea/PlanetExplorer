using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class FullCodexStoryAndAllPhasesTests
    {
        [Test]
        public void CanonicalPlanetRegistry_ReconcilesAll12Chapters_AndPreserves11GalaxyPlanets()
        {
            Assert.AreEqual(11, new StarGalaxySystem().Planets.Count,
                "Invariante do projeto: StarGalaxySystem.Planets.Count deve permanecer 11.");

            Assert.AreEqual(12, MainStoryChroniclesCatalog.Chapters.Count);
            var targetIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < MainStoryChroniclesCatalog.Chapters.Count; i++)
            {
                var ch = MainStoryChroniclesCatalog.Chapters[i];
                Assert.IsFalse(string.IsNullOrWhiteSpace(ch.TargetPlanetId), $"TargetPlanetId vazio no capítulo {i}.");
                Assert.IsTrue(targetIds.Add(ch.TargetPlanetId), $"TargetPlanetId duplicado entre capítulos: {ch.TargetPlanetId}");
                Assert.AreEqual(ch.TargetPlanetId, CanonicalPlanetRegistry.GetTargetPlanetIdForChapter(i));
                Assert.IsFalse(string.IsNullOrWhiteSpace(CanonicalPlanetRegistry.GetCheckpointDiscIdForPhase(ch.TargetPlanetId)));
            }

            Assert.AreEqual("planet_eclipse", CanonicalPlanetRegistry.ResolveCanonicalSpacePlanetId("planet_mar_nevoa"));
            Assert.AreEqual("planet_anu_core", CanonicalPlanetRegistry.ResolveCanonicalSpacePlanetId("planet_porto_livre"));
            Assert.AreEqual("planet_09_krypton_locke", CanonicalPlanetRegistry.ResolveFourLayerPlanetId("planet_mar_nevoa"));
        }

        [Test]
        public void CosmicStoryCampaign_Preserves6BaseActs_AndProvides10ExtendedActs()
        {
            Assert.AreEqual(6, CosmicStoryCampaignCatalog.GetAllActs().Count,
                "Invariante legado: GetAllActs() deve continuar com 6 Atos base.");
            Assert.AreEqual(4, CosmicStoryCampaignCatalog.GetExtendedActs().Count);
            Assert.AreEqual(10, CosmicStoryCampaignCatalog.GetAllActsWithExtended().Count);

            var act10 = CosmicStoryCampaignCatalog.GetAct(CosmicStoryCampaignCatalog.Act10Id);
            Assert.IsNotNull(act10);
            Assert.AreEqual(CosmicStoryCampaignCatalog.Act10Id, act10.ActId);
        }

        [Test]
        public void CrewDialogueAndBanterCatalog_Has14Scenes_47Banters_BearerSwap_AndIdempotentReward()
        {
            Assert.AreEqual(14, CrewDialogueAndBanterCatalog.Scenes.Count);
            Assert.AreEqual(47, CrewDialogueAndBanterCatalog.Banters.Count);

            Assert.AreEqual(10, CrewDialogueAndBanterCatalog.Banters.Count(b => b.Category == CrewBanterCategory.CombatStart));
            Assert.AreEqual(7, CrewDialogueAndBanterCatalog.Banters.Count(b => b.Category == CrewBanterCategory.BrutalHorde));
            Assert.AreEqual(7, CrewDialogueAndBanterCatalog.Banters.Count(b => b.Category == CrewBanterCategory.PotionUse));
            Assert.AreEqual(6, CrewDialogueAndBanterCatalog.Banters.Count(b => b.Category == CrewBanterCategory.CriticalHit));
            Assert.AreEqual(4, CrewDialogueAndBanterCatalog.Banters.Count(b => b.Category == CrewBanterCategory.LowHp));
            Assert.AreEqual(7, CrewDialogueAndBanterCatalog.Banters.Count(b => b.Category == CrewBanterCategory.Victory));
            Assert.AreEqual(6, CrewDialogueAndBanterCatalog.Banters.Count(b => b.Category == CrewBanterCategory.Exploration));

            Assert.AreEqual("Angelica Solis olhou o anel.",
                CrewDialogueAndBanterCatalog.FormatLineForBearer("[Portador] olhou o anel.", "Angelica Solis"));

            var first = CrewDialogueAndBanterCatalog.PickBanter(CrewBanterCategory.BrutalHorde, new HashSet<string>(), new HashSet<string>(), seed: 0);
            Assert.IsNotNull(first);
            var second = CrewDialogueAndBanterCatalog.PickBanter(CrewBanterCategory.BrutalHorde, new HashSet<string>(), new HashSet<string> { first.BanterId }, seed: 0);
            Assert.IsNotNull(second);

            var s = new GameSession(7742);
            s.ConfigureNewGameHero("Kael", false);
            int dustBefore = s.CrystalDust;

            var locked = s.WatchCrewDialogueScene("scene_02_cha_ferrugem");
            Assert.IsFalse(locked.Ok);

            var watch1 = s.WatchCrewDialogueScene("scene_01_hangar_anu");
            Assert.IsTrue(watch1.Ok);
            Assert.AreEqual(dustBefore + CrewDialogueAndBanterCatalog.FirstWatchCrystalDustReward, s.CrystalDust);

            var watch2 = s.WatchCrewDialogueScene("scene_01_hangar_anu");
            Assert.IsTrue(watch2.Ok);
            Assert.AreEqual(dustBefore + CrewDialogueAndBanterCatalog.FirstWatchCrystalDustReward, s.CrystalDust,
                "Reassistir cena da tripulação não pode duplicar Pó de Cristal.");
        }

        [Test]
        public void Phases7To11_EnigmasRoundtripAndCompleteChapters_RecruitLegendariesAndFinishChronicles()
        {
            // Enigma Fase 7 — Fenda dos Destroços
            var fendaEnigma = new FendaRealityAnchorEnigma();
            Assert.IsTrue(fendaEnigma.TryAnchorBeacon(0, out _));
            fendaEnigma.TogglePlane();
            Assert.IsTrue(fendaEnigma.TryAnchorBeacon(1, out _));
            fendaEnigma.TogglePlane();
            Assert.IsTrue(fendaEnigma.TryAnchorBeacon(2, out _));
            Assert.IsTrue(fendaEnigma.IsSolved);
            var fendaProg = new FendaDestrocosProgress { DilemmaChoice = FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors };
            fendaEnigma.ApplyToProgress(fendaProg);
            var fendaRT = FendaDestrocosProgress.FromSaveString(fendaProg.ToSaveString());
            Assert.IsTrue(fendaRT.RealityAnchorsSolved);
            Assert.AreEqual(FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors, fendaRT.DilemmaChoice);

            // Enigma Fase 8 — Santuário do Eclipse Perpétuo
            var ecEnigma = new EclipsePolarityBalanceEnigma();
            ecEnigma.PulseSolarReflector(50);
            ecEnigma.PulseShadowAnchor(50);
            Assert.IsTrue(ecEnigma.TryLockPenumbra(out _));
            var ecProg = new EclipsePerpetuoProgress { DilemmaChoice = EclipsePerpetuoDilemmaChoice.ThirdWayStablePenumbra };
            ecEnigma.ApplyToProgress(ecProg);
            var ecRT = EclipsePerpetuoProgress.FromSaveString(ecProg.ToSaveString());
            Assert.IsTrue(ecRT.BalanceEnigmaSolved);

            // Enigma Fase 9 — Mar de Névoa Ômega
            var marEnigma = new MarDeNevoaSextantEnigma();
            marEnigma.AlignCurrent(0);
            marEnigma.AlignCurrent(1);
            marEnigma.AlignCurrent(2);
            Assert.IsTrue(marEnigma.TryActivateEclipseMask(out _));
            var marProg = new MarDeNevoaProgress { DilemmaChoice = MarDeNevoaDilemmaChoice.ThirdWayGravitySextant };
            marEnigma.ApplyToProgress(marProg);
            var marRT = MarDeNevoaProgress.FromSaveString(marProg.ToSaveString());
            Assert.IsTrue(marRT.GravitySextantSolved);

            // Enigma Fase 10 — Coração de ANU
            var caEnigma = new CoracaoAnuThreeVisionsEnigma();
            caEnigma.HarmonizePlane(VisionPlaneId.PastLoops);
            caEnigma.HarmonizePlane(VisionPlaneId.PresentEternalNight);
            caEnigma.HarmonizePlane(VisionPlaneId.FutureFixedSentence);
            Assert.IsTrue(caEnigma.TryTriggerConvergenceStrike(out _));
            var caProg = new CoracaoAnuProgress { DilemmaChoice = CoracaoAnuDilemmaChoice.ThirdWayThreeVisions };
            caEnigma.ApplyToProgress(caProg);
            var caRT = CoracaoAnuProgress.FromSaveString(caProg.ToSaveString());
            Assert.IsTrue(caRT.ThreeVisionsSolved);

            // Execução idempotente em GameSession
            var s = new GameSession(9001);
            s.ConfigureNewGameHero("Aelira", true);

            Assert.IsFalse(s.CompleteChapter07FendaDestrocos(out bool blockedMap).Ok,
                "Anti-skip deve bloquear Cap. VII sem capítulos anteriores.");
            Assert.IsFalse(blockedMap);

            Assert.IsTrue(s.CompleteChapter07FendaDestrocos(out bool map1, devOverride: true).Ok);
            Assert.IsTrue(map1);
            Assert.IsTrue(s.CompleteChapter07FendaDestrocos(out bool map2).Ok);
            Assert.IsFalse(map2);
            Assert.IsTrue(s.MainStory.RecruitedLegendaryIds.Contains("mercenario_dimensional"));
            Assert.IsTrue(s.Inventory.GetCount(FendaDestrocosIds.EclipseMapRelicId) >= 1);

            Assert.IsTrue(s.CompleteChapter08EclipsePerpetuo(out bool c7a).Ok);
            Assert.IsTrue(c7a);
            Assert.IsTrue(s.CompleteChapter08EclipsePerpetuo(out bool c7b).Ok);
            Assert.IsFalse(c7b);
            Assert.IsTrue(s.MainStory.RecruitedLegendaryIds.Contains("gemeos_anomalia"));
            Assert.AreEqual(7, s.MainStory.SwordFragmentsCollected);

            Assert.IsTrue(s.CompleteChapter09MarDeNevoa(out bool sex1).Ok);
            Assert.IsTrue(sex1);
            Assert.IsTrue(s.CompleteChapter09MarDeNevoa(out bool sex2).Ok);
            Assert.IsFalse(sex2);
            Assert.IsTrue(s.MainStory.RecruitedLegendaryIds.Contains("corsario_estelar"));

            Assert.IsTrue(s.CompleteChapter10CoracaoAnu("mon_flor_vyr").Ok);
            Assert.AreEqual("mon_flor_vyr", s.MainStory.EpilogueMonumentId);
            Assert.IsTrue(s.SideQuests.UnlockedArcanaClassIds.Contains(CoracaoAnuIds.NucleoPrimordialClassId));

            Assert.IsTrue(s.CompleteEpiloguePortoLivre().Ok);
            Assert.IsTrue(s.MainStory.ChroniclesCompleted);
            Assert.IsTrue(s.Journey.EpilogueCompleted);
        }

        [Test]
        public void Phases3To6_SyncSelfHealsAnchorsLessonsAndAdvancement()
        {
            var s = new GameSession(5511);
            s.ConfigureNewGameHero("Kael", false);

            var f3 = new FerrumIXProgress
            {
                DanteRecruited = true,
                ManometerAlphaEqualized = true,
                ManometerBetaEqualized = true,
                ManometerGammaEqualized = true,
                KargosDefeated = true,
                KineticCrystalClaimed = true,
                DilemmaChoice = FerrumIXDilemmaChoice.CompassionBrutalHorde,
                Chapter03Completed = true
            };
            var n4 = new NoZeroProgress
            {
                RheaRecruited = true,
                FrequencyLowTuned = true,
                FrequencyMidTuned = true,
                FrequencyHighTuned = true,
                SentinelBossDefeated = true,
                CrystalClaimed = true,
                DilemmaChoice = NoZeroDilemmaChoice.ShortcutBruteCut,
                Chapter04Completed = true
            };
            var m5 = new MiragemProgress
            {
                LucienRecruited = true,
                ChessRookInverted = true,
                ChessBishopInverted = true,
                ChessKingInverted = true,
                ParasiteBossDefeated = true,
                CrystalClaimed = true,
                DilemmaChoice = MiragemDilemmaChoice.ThirdWaySynapticCut,
                Chapter05Completed = true
            };
            var v6 = new SelvaVyrProgress
            {
                NyraRecruited = true,
                MotherFlowerAlphaPollinated = true,
                MotherFlowerBetaPollinated = true,
                MotherFlowerGammaPollinated = true,
                AlchemistBossDefeated = true,
                CrystalClaimed = true,
                DilemmaChoice = SelvaVyrDilemmaChoice.CompassionFragileLife,
                Chapter06Completed = true
            };

            s.RestoreFerrumIXProgress(f3.ToSaveString());
            s.RestoreNoZeroProgress(n4.ToSaveString());
            s.RestoreMiragemProgress(m5.ToSaveString());
            s.RestoreSelvaVyrProgress(v6.ToSaveString());

            s.SynchronizeChronologicalStoryProgress();

            Assert.IsTrue(s.MainStory.RecruitedLegendaryIds.Contains("engenheiro_balistico"));
            Assert.IsTrue(s.MainStory.RecruitedLegendaryIds.Contains("quebradora_sistemas"));
            Assert.IsTrue(s.MainStory.RecruitedLegendaryIds.Contains("inquisidor_psionico"));
            Assert.IsTrue(s.MainStory.RecruitedLegendaryIds.Contains("hibrida_draconica"));
            Assert.IsTrue(s.MainStory.SavedAnchorNpcs.Any(a => a.AnchorNpcId == "npc_neda"));
            Assert.IsTrue(s.MainStory.FallenAnchorMemorial.Any(a => a.AnchorNpcId == "npc_solenne"));
            Assert.IsTrue(s.MainStory.SavedAnchorNpcs.Any(a => a.AnchorNpcId == "npc_elien"));
            Assert.IsTrue(s.MainStory.SavedAnchorNpcs.Any(a => a.AnchorNpcId == "npc_cria_albina"));
            Assert.IsTrue(s.MainStory.UnlockedLifeLessons.Any(l => l.ChapterId == "anu_05_miragem_vidro" && l.AwakenedViaThirdWay));
            Assert.GreaterOrEqual(s.MainStory.CurrentChapterIndex, 7);
        }

        [Test]
        public void FourLayerPlanetaryQuests_SaveRepositoryV8Roundtrip_AndNewGameResetHygiene()
        {
            var s = new GameSession(8822);
            s.ConfigureNewGameHero("Kael", false);

            int dustBefore = s.CrystalDust;
            Assert.IsTrue(s.CompleteFourLayerSecondaryQuest("sq_10_mina_po_cristal").Ok);
            Assert.AreEqual(dustBefore + 2500, s.CrystalDust);
            Assert.IsTrue(s.CompleteFourLayerHiddenMission("hm_01_santuario_solis").Ok);
            Assert.IsTrue(s.MainStory.RecruitedLegendaryIds.Contains("paladina_solar"));

            s.RestoreFendaDestrocosProgress(new FendaDestrocosProgress { KieranRecruited = true }.ToSaveString());
            s.RestoreEclipsePerpetuoProgress(new EclipsePerpetuoProgress { TwinsRecruited = true }.ToSaveString());
            s.RestoreMarDeNevoaProgress(new MarDeNevoaProgress { DarianRecruited = true }.ToSaveString());
            s.RestoreCoracaoAnuProgress(new CoracaoAnuProgress { AllTenHeroesAssembled = true, EpilogueMonumentId = "mon_circulo_dez" }.ToSaveString());
            s.Journey.CosmicAct07Completed = true;
            s.Journey.Chapter08Completed = true;
            s.Journey.DiscoverRadarBody(PlayerJourneyProgressState.PortoLivreRadarId);

            string tmpDir = Path.Combine(Path.GetTempPath(), "pd_codex_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(tmpDir);
                string json = repo.SerializeToJson(s);
                Assert.IsTrue(json.Contains("\"Version\": 8") || json.Contains("\"Version\":8"), "Snapshot precisa ser versão 8.");

                var loaded = new GameSession(8822);
                repo.DeserializeFromJson(loaded, json);
                Assert.IsTrue(FendaDestrocosProgress.FromSaveString(loaded.FendaDestrocosProgressSerialized).KieranRecruited);
                Assert.IsTrue(EclipsePerpetuoProgress.FromSaveString(loaded.EclipsePerpetuoProgressSerialized).TwinsRecruited);
                Assert.IsTrue(MarDeNevoaProgress.FromSaveString(loaded.MarDeNevoaProgressSerialized).DarianRecruited);
                Assert.AreEqual("mon_circulo_dez", CoracaoAnuProgress.FromSaveString(loaded.CoracaoAnuProgressSerialized).EpilogueMonumentId);

                var (secDone, hidDone, total) = loaded.FourLayerCosmos.GetProgressCounts();
                Assert.AreEqual(11, total);
                Assert.AreEqual(1, secDone);
                Assert.AreEqual(1, hidDone);

                // Higiene completa no Novo Jogo (zero vazamento de campanha anterior)
                loaded.ConfigureNewGameHero("Nova", true);
                Assert.IsFalse(loaded.Journey.CosmicAct07Completed);
                Assert.IsFalse(loaded.Journey.Chapter08Completed);
                Assert.IsFalse(loaded.Journey.MotherShipDiscovered);
                Assert.IsFalse(loaded.Journey.IsBodyDiscoveredOnRadar(PlayerJourneyProgressState.PortoLivreRadarId));
                Assert.IsEmpty(loaded.FendaDestrocosProgressSerialized);
                Assert.IsEmpty(loaded.EclipsePerpetuoProgressSerialized);
                Assert.IsEmpty(loaded.MarDeNevoaProgressSerialized);
                Assert.IsEmpty(loaded.CoracaoAnuProgressSerialized);
                var (secReset, hidReset, _) = loaded.FourLayerCosmos.GetProgressCounts();
                Assert.AreEqual(0, secReset);
                Assert.AreEqual(0, hidReset);
            }
            finally
            {
                if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
            }
        }
    }
}
