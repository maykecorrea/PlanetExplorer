using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valerius Korr meditando no topo do morro (Cenário A de Khar-Dûn): grid/escada, gatilho de ~5 m,
    /// vídeo único por save (flag no JSON) e entrada na party logo após o vídeo (também sem arquivo).
    /// </summary>
    public class ValeriusMeditationHillAndCutsceneTests
    {
        private static KharDunCenarioAGridData Grid() => KharDunCenarioAGridData.Build();

        [Test]
        public void Hill_PlateauIsWalkableAt4_5m_AndValeriusSocketSitsOnIt()
        {
            var g = Grid();
            var s = g.Sockets.Find(k => k.Name == "Socket_Personagem_Leste");
            Assert.IsNotNull(s);
            Assert.IsTrue(KharDunCenarioAGridData.IsMeditationPlateauCell(s.GridX, s.GridY), "Valerius continua no mesmo ponto, agora no platô");
            Assert.IsTrue(g.Walkable[s.GridX, s.GridY]);
            Assert.AreEqual(4.5f, g.GetWorldYAt(s.GridX, s.GridY), 0.001f);
            float floorAround = g.GetWorldYAt(62, 27);
            Assert.That(g.GetWorldYAt(s.GridX, s.GridY) - floorAround, Is.InRange(3.5f, 4.2f), "morro de ~4 m acima do chão vizinho");
        }

        [Test]
        public void Hill_StairClimbsOneStepPerTile_AndRestOfHillIsRock()
        {
            var g = Grid();
            var stairs = KharDunCenarioAGridData.MeditationStairCells;
            int prev = g.ElevationSteps[62, 30];
            foreach (var c in stairs)
            {
                Assert.IsTrue(g.Walkable[c.x, c.y], $"degrau ({c.x},{c.y}) andável");
                Assert.AreEqual(1, g.ElevationSteps[c.x, c.y] - prev, $"degrau ({c.x},{c.y}) sobe exatamente 1");
                prev = g.ElevationSteps[c.x, c.y];
            }
            Assert.AreEqual(KharDunCenarioAGridData.MeditationPlateauElevation - 1, prev, "último degrau encosta no platô");

            int walk = 0;
            for (int x = KharDunCenarioAGridData.MeditationHillMinX; x <= KharDunCenarioAGridData.MeditationHillMaxX; x++)
            for (int y = KharDunCenarioAGridData.MeditationHillMinY; y <= KharDunCenarioAGridData.MeditationHillMaxY; y++)
                if (g.Walkable[x, y]) walk++;
            Assert.AreEqual(12 + 6, walk, "só platô 4×3 + 6 degraus dentro do retângulo do morro são andáveis");
        }

        [Test]
        public void Hill_ClickToMoveAStar_ClimbsFromJunctionToPlateau()
        {
            var g = Grid();
            var nav = new WalkGridNavGraph(KharDunCenarioAGridData.Width, KharDunCenarioAGridData.Height,
                KharDunCenarioAGridData.TileSizeMeters, KharDunCenarioAGridData.HeightStepMeters,
                (x, y) => g.Walkable[x, y], (x, y) => g.ElevationSteps[x, y]);
            var path = new List<NavPoint>();
            Assert.IsTrue(nav.FindPath(60, 21, 67, 27, path), "A* acha caminho da junção até o platô");
            Assert.Greater(path.Count, 8);
            bool usedStair = false;
            for (int i = 1; i < path.Count; i++)
            {
                Assert.LessOrEqual(Math.Abs(g.ElevationSteps[path[i].GridX, path[i].GridY] - g.ElevationSteps[path[i - 1].GridX, path[i - 1].GridY]), 1);
                foreach (var c in KharDunCenarioAGridData.MeditationStairCells)
                    if (c.x == path[i].GridX && c.y == path[i].GridY) usedStair = true;
            }
            Assert.IsTrue(usedStair, "o caminho sobe pela escadaria");
            var reached = g.ComputeReachableFromSpawn(1);
            Assert.IsTrue(reached[66, 27], "platô alcançável a pé desde o spawn");
        }

        [Test]
        public void Hill_WalkSurface_FollowsGridWithinStepTolerance()
        {
            var g = Grid();
            foreach (var c in KharDunCenarioAGridData.MeditationStairCells)
            {
                Vector3 p = ValeriusMeditationHill.CellCenter(c.x, c.y, 0f);
                float y = ValeriusMeditationHill.WalkSurfaceY(p.x, p.z);
                Assert.IsFalse(float.IsNaN(y), $"degrau ({c.x},{c.y}) tem piso");
                Assert.AreEqual(g.GetWorldYAt(c.x, c.y), y, 0.3f, $"piso real do degrau ({c.x},{c.y}) perto do grid (raycast aceita +0,6/-1,6)");
            }
            Vector3 seat = ValeriusMeditationHill.CellCenter(66, 27, 0f);
            Assert.AreEqual(4.5f, ValeriusMeditationHill.WalkSurfaceY(seat.x, seat.z), 0.001f);
            // Subida contínua: nenhum salto > 0,25 m a cada 10 cm do trecho A
            float last = ValeriusMeditationHill.WalkSurfaceY(ValeriusMeditationHill.CellMinX(63) + 0.01f, ValeriusMeditationHill.CellMinZ(30) + 0.8f);
            for (float x = ValeriusMeditationHill.CellMinX(63) + 0.1f; x < ValeriusMeditationHill.CellMinX(69); x += 0.1f)
            {
                float y = ValeriusMeditationHill.WalkSurfaceY(x, ValeriusMeditationHill.CellMinZ(30) + 0.8f);
                Assert.IsFalse(float.IsNaN(y));
                Assert.Less(Mathf.Abs(y - last), 0.25f);
                last = y;
            }
        }

        [Test]
        public void Rules_VideoPathAndId_AreTheDocumentedOnes()
        {
            Assert.AreEqual("Cutscenes/valerius_korr_intro.mp4", MeditatingMentorCutsceneRules.ValeriusIntroVideoRelativePath);
            Assert.AreEqual("valerius_korr_intro", MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId);
            Assert.AreEqual("Cutscenes/dante_ferros_intro.mp4", MeditatingMentorCutsceneRules.IntroVideoRelativePath("Dante_Ferros"));
        }

        [Test]
        public void Rules_TriggerAt5m_OnlyOnTheSameLevel()
        {
            // Mestre no platô (y 4,5). Herói no último degrau (y 4,05, 3,2 m de distância): dispara
            Assert.IsTrue(MeditatingMentorCutsceneRules.IsWithinTrigger(109.6f, 4.05f, 23.2f, 106.4f, 4.5f, 26.4f), "último degrau (4,55 m)");
            Assert.IsTrue(MeditatingMentorCutsceneRules.IsWithinTrigger(108.0f, 4.5f, 26.4f, 106.4f, 4.5f, 26.4f));
            Assert.IsFalse(MeditatingMentorCutsceneRules.IsWithinTrigger(112.0f, 4.5f, 26.4f, 106.4f, 4.5f, 26.4f), "5,6 m: fora");
            // Ao pé do morro, 3 m na horizontal mas 3,6 m abaixo: não dispara
            Assert.IsFalse(MeditatingMentorCutsceneRules.IsWithinTrigger(106.4f, 0.9f, 23.4f, 106.4f, 4.5f, 26.4f));
        }

        [Test]
        public void Rules_PlaysOncePerSave_NeverWhilePlayingOrAfterJoin()
        {
            Assert.IsTrue(MeditatingMentorCutsceneRules.ShouldTriggerIntro(true, false, false, false, false));
            Assert.IsTrue(MeditatingMentorCutsceneRules.ShouldTriggerIntro(false, true, false, false, false), "interagir também dispara");
            Assert.IsFalse(MeditatingMentorCutsceneRules.ShouldTriggerIntro(false, false, false, false, false));
            Assert.IsFalse(MeditatingMentorCutsceneRules.ShouldTriggerIntro(true, false, true, false, false), "já visto");
            Assert.IsFalse(MeditatingMentorCutsceneRules.ShouldTriggerIntro(true, false, false, true, false), "já na party");
            Assert.IsFalse(MeditatingMentorCutsceneRules.ShouldTriggerIntro(true, false, false, false, true), "já tocando");
        }

        [Test]
        public void Rules_FlagOnlyWhenPlayedOrSkipped_JoinAlwaysOpensRightAfter()
        {
            foreach (StoryCutsceneOutcome o in Enum.GetValues(typeof(StoryCutsceneOutcome)))
            {
                var prog = new Chapter01TrilogyProgressState();
                bool join = MeditatingMentorCutsceneRules.ApplyOutcome(prog, o);
                bool expectFlag = o == StoryCutsceneOutcome.Played || o == StoryCutsceneOutcome.Skipped;
                Assert.AreEqual(expectFlag, prog.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId), $"flag em {o}");
                Assert.IsTrue(join, $"entrada na party abre logo após {o}");
                Assert.IsFalse(prog.ValeriusKorrRecruited, "quem recruta é a entrada na party (modal), não a regra");
            }
            var already = new Chapter01TrilogyProgressState();
            already.RecruitValeriusKorrAtEastGate();
            Assert.IsFalse(MeditatingMentorCutsceneRules.ApplyOutcome(already, StoryCutsceneOutcome.Played), "já no grupo: não abre de novo");
        }

        [Test]
        public void Save_WatchedFlag_SurvivesJsonRoundTrip()
        {
            var prog = new Chapter01TrilogyProgressState();
            Assert.IsTrue(prog.MarkCutsceneWatched("valerius_korr_intro"));
            Assert.IsFalse(prog.MarkCutsceneWatched("valerius_korr_intro"), "não duplica");
            string json = JsonUtility.ToJson(prog);
            StringAssert.Contains("valerius_korr_intro", json);
            var back = JsonUtility.FromJson<Chapter01TrilogyProgressState>(json);
            Assert.IsTrue(back.HasWatchedCutscene("valerius_korr_intro"));

            // Save antigo (sem o campo) carrega sem erro e sem flag
            var old = JsonUtility.FromJson<Chapter01TrilogyProgressState>("{\"ValeriusKorrRecruited\":false}");
            Assert.IsFalse(old.HasWatchedCutscene("valerius_korr_intro"));
            Assert.IsTrue(old.MarkCutsceneWatched("valerius_korr_intro"));
        }

        [Test]
        public void Overlay_MissingFile_CompletesImmediately_WithoutErrorOrFlag()
        {
            var go = new GameObject("_test_cutscene_overlay");
            try
            {
                var overlay = go.AddComponent<CutsceneVideoOverlayController>();
                var outcomes = new List<StoryCutsceneOutcome>();
                StoryCutsceneOutcome? evt = null;
                overlay.Completed += o => evt = o;
                bool started = overlay.TryPlayStoryCutscene("Cutscenes/__nao_existe_intro.mp4", outcomes.Add);
                Assert.IsFalse(started);
                Assert.AreEqual(1, outcomes.Count);
                Assert.AreEqual(StoryCutsceneOutcome.MissingFile, outcomes[0]);
                Assert.AreEqual(StoryCutsceneOutcome.MissingFile, evt, "Completed dispara no mesmo frame");
                Assert.IsFalse(overlay.IsPlaying);
                Assert.IsFalse(CutsceneVideoOverlayController.AnyPlaying);
                // Sem Debug.LogError: o Test Runner reprova qualquer erro de log inesperado

                var prog = new Chapter01TrilogyProgressState();
                Assert.IsTrue(MeditatingMentorCutsceneRules.ApplyOutcome(prog, outcomes[0]));
                Assert.IsFalse(prog.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Pose_LotusMuscleNames_AllExistOnTheHumanoidRig()
        {
            foreach (var m in MeditationPoseDriver.LotusPose)
                Assert.GreaterOrEqual(Array.IndexOf(HumanTrait.MuscleName, m.muscle), 0, $"músculo '{m.muscle}'");
            foreach (var m in MeditationPoseDriver.BreathDelta)
                Assert.GreaterOrEqual(Array.IndexOf(HumanTrait.MuscleName, m.muscle), 0, $"músculo '{m.muscle}'");
        }
    }
}
