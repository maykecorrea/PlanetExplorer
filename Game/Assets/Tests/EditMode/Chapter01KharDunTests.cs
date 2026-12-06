using PlanetDiscover.Core;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    public class Chapter01KharDunTests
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

        // Desde o Victory Beat (1.2s + modal "Coletar Despojos"), a vitória não volta ao mapa no mesmo Tick.
        // Simula o fim do beat / clique do jogador para retornar a FarmAndExplore (27/11/2026).
        private static void FinishArenaVictoryBeat(GameSession session)
        {
            if (session.IsArenaVictoryBeatActive)
                session.ConfirmArenaVictoryAndReturn();
        }

        [Test]
        public void Chapter01_Map1_FullFlow_CrashDialogue_Battle1Lv2_Battle2Lv3_ValeriusRecruitAndCaveUnlock()
        {
            var session = new GameSession(4101);
            var start = session.StartChapter01KharDunCampaign();
            Assert.IsTrue(start.Ok);
            Assert.IsTrue(session.IsInChapter01KharDun);
            Assert.AreEqual(Chapter01MapId.Map1_KharDunSurface, session.Chapter01.CurrentMap);
            Assert.AreEqual(Chapter01StoryBeat.IntroCrashDialogue, session.Chapter01.Beat);
            Assert.IsTrue(session.Chapter01.HasActiveDialogue);
            StringAssert.Contains("Senhor do Destino", session.Chapter01.CurrentDialogueLine.Text);

            // Fecha a fala inicial -> libera trilha de destroços
            session.AdvanceChapter01Dialogue();
            Assert.IsFalse(session.Chapter01.HasActiveDialogue);
            Assert.AreEqual(Chapter01StoryBeat.Map1_ExploreToBattle1, session.Chapter01.Beat);

            // Anda até a 1ª batalha (3 batedores fracos)
            session.SetHeroWorldMeters(Chapter01KharDunState.Map1Battle1X, Chapter01KharDunState.Map1Battle1Z);
            var trig1 = session.CheckChapter01WorldTriggers();
            Assert.AreEqual(Chapter01TriggerKind.StartBattle1WeakScouts, trig1);
            Assert.AreEqual(GameModeState.FreeRoamArenaCombat, session.CurrentMode);
            Assert.AreEqual(3, session.ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam).Count);

            // Vence a 1ª batalha -> garante Level 2!
            foreach (var enemy in session.ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam))
                enemy.CurrentHp = 0;
            session.Tick(0.1f);
            FinishArenaVictoryBeat(session);

            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.IsTrue(session.Chapter01.Battle1Won);
            Assert.GreaterOrEqual(session.PlayerSquad[0].Level, 2, "Deve subir ao Nível 2 após a 1ª batalha!");
            Assert.AreEqual(Chapter01StoryBeat.Map1_ExploreToBattle2, session.Chapter01.Beat);

            // Anda até a 2ª batalha (4 batedores fortes -> total 7 batedores citados por Valerius!)
            session.SetHeroWorldMeters(Chapter01KharDunState.Map1Battle2X, Chapter01KharDunState.Map1Battle2Z);
            var trig2 = session.CheckChapter01WorldTriggers();
            Assert.AreEqual(Chapter01TriggerKind.StartBattle2StrongScouts, trig2);
            Assert.AreEqual(4, session.ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam).Count);

            // Vence a 2ª batalha -> garante Level 3!
            foreach (var enemy in session.ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam))
                enemy.CurrentHp = 0;
            session.Tick(0.1f);
            FinishArenaVictoryBeat(session);

            Assert.IsTrue(session.Chapter01.Battle2Won);
            Assert.AreEqual(7, session.Chapter01.TotalHordeScoutsDefeated);
            Assert.GreaterOrEqual(session.PlayerSquad[0].Level, 3, "Deve subir ao Nível 3 após a 2ª batalha!");
            Assert.AreEqual(Chapter01StoryBeat.Map1_ApproachCaveGate, session.Chapter01.Beat);

            // Chega à Entrada da Caverna -> Encontro com Valerius Korr
            session.SetHeroWorldMeters(Chapter01KharDunState.Map1ValeriusX, Chapter01KharDunState.Map1ValeriusZ);
            var trig3 = session.CheckChapter01WorldTriggers();
            Assert.AreEqual(Chapter01TriggerKind.TriggerValeriusKorrEncounter, trig3);
            Assert.IsTrue(session.Chapter01.ValeriusVideoPlayed);
            Assert.IsTrue(session.Chapter01.HasActiveDialogue);
            StringAssert.Contains("sete batedores", session.Chapter01.CurrentDialogueLine.Text);

            // Avança todas as falas até fechar a aliança
            int guard = 0;
            while (session.Chapter01.HasActiveDialogue && guard++ < 20)
                session.AdvanceChapter01Dialogue();

            Assert.IsTrue(session.Chapter01.ValeriusRecruited);
            Assert.IsTrue(session.Chapter01.CaveEntranceUnlocked);
            Assert.IsTrue(session.MainStory.RecruitedLegendaryIds.Contains("grao_arquiteto_lamina"));
            Assert.GreaterOrEqual(session.Party.Count, 2, "Valerius Korr deve entrar na party!");
        }

        [Test]
        public void Chapter01_Map2_Cavern_ChasmBlocksWithoutBridge_WrongOrderDropsStoneMonsters_RightOrderOpensBridge()
        {
            var session = new GameSession(4102);
            session.StartChapter01KharDunCampaign();
            session.Chapter01.CaveEntranceUnlocked = true;
            session.Chapter01.ValeriusRecruited = true;

            var enterRes = session.EnterChapter01CavernMap2();
            Assert.IsTrue(enterRes.Ok);
            Assert.AreEqual(Chapter01MapId.Map2_KharDunCavern, session.Chapter01.CurrentMap);

            // Verifica escadaria (topo elevado > 2.0m descendo para 0.45m na clareira)
            Assert.Greater(session.Chapter01.SampleFloorY(0f, -21.5f), 2.0f);
            Assert.AreEqual(Chapter01KharDunState.BaseFloorY, session.Chapter01.SampleFloorY(0f, 0f), 0.01f);

            // Abismo bloqueia travessia enquanto a ponte está caída
            float testX = 0f, testZ = 15.0f;
            session.Chapter01.ClampPositionForActiveMap(ref testX, ref testZ);
            Assert.LessOrEqual(testZ, Chapter01KharDunState.Map2ChasmSouthEdgeZ + 0.01f);

            // Tentar ativar os pilares na ordem errada -> Monstros de Pedra caem do teto!
            int droppedCount = 0;
            session.OnChapter01StoneAmbushDropped += c => droppedCount = c;
            var wrongRes = session.ActivateChapter01CavernPillarSeal();
            Assert.IsTrue(wrongRes.Ok);
            Assert.AreEqual(1, session.Chapter01.WrongPuzzleAttempts);
            Assert.AreEqual(Chapter01KharDunState.StoneAmbushMonsterCount, droppedCount);
            Assert.AreEqual(GameModeState.FreeRoamArenaCombat, session.CurrentMode);
            Assert.AreEqual(3, session.ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam).Count);

            // Derrota os Monstros de Pedra -> volta à clareira
            foreach (var enemy in session.ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam))
                enemy.CurrentHp = 0;
            session.Tick(0.1f);
            FinishArenaVictoryBeat(session);
            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.AreEqual(1, session.Chapter01.StoneAmbushesCleared);
            Assert.AreEqual(Chapter01StoryBeat.Map2_CavernExploreAndPuzzle, session.Chapter01.Beat);

            // Alinha os 4 pilares na ordem exata DA DIREITA PARA A ESQUERDA: [ArcC, DiamondPrism, DestinyArrow, JaggedC]
            for (int p = 0; p < 4; p++)
            {
                int safety = 0;
                while ((CavernPillarSymbol)session.Chapter01.PillarFaces[p] != Chapter01KharDunState.SolutionRightToLeft[p] && safety++ < 5)
                    session.RotateChapter01CavernPillar(p);
            }

            var solveRes = session.ActivateChapter01CavernPillarSeal();
            Assert.IsTrue(solveRes.Ok);
            Assert.IsTrue(session.Chapter01.PillarPuzzleSolved);
            Assert.IsTrue(session.Chapter01.LightBridgeMaterialized);
            Assert.AreEqual(Chapter01StoryBeat.Map2_BridgeMaterialized, session.Chapter01.Beat);

            // Agora a ponte permite atravessar o abismo!
            float crossX = 0f, crossZ = 14.0f;
            session.Chapter01.ClampPositionForActiveMap(ref crossX, ref crossZ);
            Assert.AreEqual(14.0f, crossZ, 0.01f);

            // Atravessa até o altar e coleta o Fragmento 1 (Cristal da Matéria)
            session.SetHeroWorldMeters(Chapter01KharDunState.Map2FragmentAltarX, Chapter01KharDunState.Map2FragmentAltarZ);
            var fragTrig = session.CheckChapter01WorldTriggers();
            Assert.AreEqual(Chapter01TriggerKind.CollectFragment1Crystal, fragTrig);
            Assert.IsTrue(session.Chapter01.Fragment1Collected);
            Assert.GreaterOrEqual(session.MainStory.SwordFragmentsCollected, 1);
            Assert.AreEqual(Chapter01StoryBeat.Map2_Fragment1Collected, session.Chapter01.Beat);
        }

        [Test]
        public void Chapter01_3DBoards_LoadBothFBXMapsWithSocketsAndCenarioAnchors()
        {
            var host = new GameObject("TestChapter01BoardsHost");
            try
            {
                var ctrl = host.AddComponent<Chapter01KharDunSceneController>();
                Assert.IsTrue(ctrl.EnsureMap1Loaded(), "Mapa 1 FBX (chapter01_map1_khardun_surface.fbx) deve carregar!");
                Assert.IsTrue(ctrl.EnsureMap2Loaded(), "Mapa 2 FBX (chapter01_map2_khardun_cavern.fbx) deve carregar!");

                Assert.GreaterOrEqual(ctrl.Map1SocketCount, 50, "Mapa 1 deve conter todos os sockets e âncoras CENARIO!");
                Assert.GreaterOrEqual(ctrl.Map2SocketCount, 45, "Mapa 2 deve conter todos os sockets de pilares, ponte e âncoras CENARIO!");

                Assert.IsTrue(ctrl.TryGetMap1Socket("Socket_CrashedShip", out _));
                Assert.IsTrue(ctrl.TryGetMap1Socket("Socket_ValeriusKorr_Gate", out _));
                Assert.IsTrue(ctrl.TryGetMap1Socket("Anchor_CENARIO_OrangeCrystal_01", out _));

                Assert.IsTrue(ctrl.TryGetMap2Socket("Socket_Pillar_01_Right", out _));
                Assert.IsTrue(ctrl.TryGetMap2Socket("Socket_Pillar_04_Left", out _));
                Assert.IsTrue(ctrl.TryGetMap2Socket("Socket_FloorInscription_Clue", out _));
                Assert.IsTrue(ctrl.TryGetMap2Socket("Socket_LightBridge", out _));
                Assert.IsTrue(ctrl.TryGetMap2Socket("Socket_Fragment1_Altar", out _));
                Assert.IsTrue(ctrl.TryGetMap2Socket("Anchor_CENARIO_CaveMushroom_01", out _));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
