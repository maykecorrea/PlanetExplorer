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
        public void Hill_PlateauIsWalkableAt6_3m_AndValeriusSocketSitsOnIt()
        {
            var g = Grid();
            var s = g.Sockets.Find(k => k.Name == "Socket_Personagem_Leste");
            Assert.IsNotNull(s);
            Assert.IsTrue(KharDunCenarioAGridData.IsMeditationPlateauCell(s.GridX, s.GridY), "Valerius continua no mesmo ponto, agora no platô");
            Assert.IsTrue(g.Walkable[s.GridX, s.GridY]);
            Assert.AreEqual(6.3f, g.GetWorldYAt(s.GridX, s.GridY), 0.001f);
            float floorAround = g.GetWorldYAt(62, 27);
            Assert.That(g.GetWorldYAt(s.GridX, s.GridY) - floorAround, Is.InRange(5.0f, 6.0f), "platô ~5,4 m acima do chão (pico de 6–8 m com o cume)");
        }

        [Test]
        public void Hill_StairClimbsOneStepPerTile_AndRestOfHillIsRock()
        {
            var g = Grid();
            var stairs = KharDunCenarioAGridData.MeditationStairCells;
            int prev = g.ElevationSteps[62, 32];
            Assert.IsTrue(g.Walkable[62, 32], "pé da trilha encosta no chão da clareira");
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
            int shoulderInsideHill = 0;
            foreach (var c in KharDunCenarioAGridData.MeditationStairShoulderCells)
                if (c.x >= KharDunCenarioAGridData.MeditationHillMinX && c.x <= KharDunCenarioAGridData.MeditationHillMaxX &&
                    c.y >= KharDunCenarioAGridData.MeditationHillMinY && c.y <= KharDunCenarioAGridData.MeditationHillMaxY)
                    shoulderInsideHill++;
            Assert.AreEqual(KharDunCenarioAGridData.MeditationPlateauCells.Length + 10 + shoulderInsideHill, walk, "só platô (9) + trilha alargada (2 tiles de largura) dentro do retângulo do pico são andáveis");
            // trilha sinuosa: muda de direção pelo menos 2 vezes (não é uma escada reta)
            int turns = 0;
            for (int i = 2; i < stairs.Length; i++)
            {
                int dx0 = stairs[i - 1].x - stairs[i - 2].x, dy0 = stairs[i - 1].y - stairs[i - 2].y;
                int dx1 = stairs[i].x - stairs[i - 1].x, dy1 = stairs[i].y - stairs[i - 1].y;
                Assert.AreEqual(1, Math.Abs(dx1) + Math.Abs(dy1), "trilha contínua, 4-vizinhos");
                if (dx0 != dx1 || dy0 != dy1) turns++;
            }
            Assert.GreaterOrEqual(turns, 2);
        }

        private static bool SegmentTouchesCell(NavPoint a, NavPoint b, int cx, int cy)
        {
            for (int k = 0; k <= 40; k++)
            {
                float t = k / 40f;
                int gx = (int)Math.Round(a.GridX + (b.GridX - a.GridX) * t);
                int gy = (int)Math.Round(a.GridY + (b.GridY - a.GridY) * t);
                if (gx == cx && gy == cy) return true;
            }
            return false;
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
            // FindPath devolve waypoints já suavizados (string-pulling): cada trecho tem de ser um segmento livre
            Assert.GreaterOrEqual(path.Count, 3, "sobe em mais de um trecho (trilha sinuosa)");
            for (int i = 1; i < path.Count; i++)
                Assert.IsTrue(nav.HasClearSegment(path[i - 1].GridX, path[i - 1].GridY, path[i].GridX, path[i].GridY),
                    $"trecho {i - 1}->{i} livre e com degraus ≤ 1");
            var last = path[path.Count - 1];
            Assert.AreEqual(KharDunCenarioAGridData.MeditationPlateauElevation, g.ElevationSteps[last.GridX, last.GridY]);
            // A rocha em volta não é andável: o único acesso é pela escadaria
            bool usedStair = false;
            foreach (var c in KharDunCenarioAGridData.MeditationStairCells)
                for (int i = 1; i < path.Count; i++)
                    if (SegmentTouchesCell(path[i - 1], path[i], c.x, c.y)) usedStair = true;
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
            Assert.AreEqual(6.3f, ValeriusMeditationHill.WalkSurfaceY(seat.x, seat.z), 0.001f);
            // Subida contínua: anda pela linha central (célula a célula) a cada 5 cm; nenhum salto > 0,06 m
            var cells = KharDunCenarioAGridData.MeditationStairCells;
            var pts = new List<Vector3>();
            Vector3 c0 = ValeriusMeditationHill.CellCenter(cells[0].x, cells[0].y, 0f);
            pts.Add(c0 + new Vector3(-(KharDunCenarioAGridData.TileSizeMeters * 0.5f - 0.01f), 0f, 0f)); // borda oeste da 1ª célula (escala com o tile)
            foreach (var c in cells) pts.Add(ValeriusMeditationHill.CellCenter(c.x, c.y, 0f));
            pts.Add(ValeriusMeditationHill.CellCenter(68, 28, 0f));
            float last = 0.9f;
            for (int i = 1; i < pts.Count; i++)
            for (float t = 0f; t <= 1f; t += 0.05f / Vector3.Distance(pts[i - 1], pts[i]))
            {
                Vector3 q = Vector3.Lerp(pts[i - 1], pts[i], t);
                float y = ValeriusMeditationHill.WalkSurfaceY(q.x, q.z);
                Assert.IsFalse(float.IsNaN(y), $"piso em {q}");
                Assert.Less(Mathf.Abs(y - last), 0.06f, $"sem degrau duro em {q}");
                last = y;
            }
            Assert.AreEqual(6.3f, last, 0.001f, "chega no nível do platô");
            // Fora da trilha/platô (rocha do pico) não há piso andável
            Assert.IsTrue(float.IsNaN(ValeriusMeditationHill.WalkSurfaceY(ValeriusMeditationHill.CellCenter(66, 30, 0f).x, ValeriusMeditationHill.CellCenter(66, 30, 0f).z)));
        }

        [Test]
        public void Hill_WalkSurface_ZeroSeam_AndNeverExceedsSampleGroundStepUpAcrossAllCells()
        {
            var g = Grid();
            float T = KharDunCenarioAGridData.TileSizeMeters;
            var allCells = new HashSet<(int x, int y)>();
            var cellsWithElev = new List<(int x, int y, int elev)>();
            foreach (var c in KharDunCenarioAGridData.MeditationStairCells) { allCells.Add((c.x, c.y)); cellsWithElev.Add(c); }
            foreach (var c in KharDunCenarioAGridData.MeditationStairShoulderCells) { allCells.Add((c.x, c.y)); cellsWithElev.Add(c); }
            foreach (var p in KharDunCenarioAGridData.MeditationPlateauCells)
            {
                allCells.Add((p.x, p.y));
                cellsWithElev.Add((p.x, p.y, KharDunCenarioAGridData.MeditationPlateauElevation));
            }

            // 1) Em todo ponto de toda célula andável (escada, acostamento e platô), o piso nunca excede gridY + 0,58 m
            //    (limite de SampleGroundY = +0,60 m), impedindo rejeição do raycast e afundamento do herói no chão.
            foreach (var c in cellsWithElev)
            {
                float gridY = g.GetWorldYAt(c.x, c.y);
                float x0 = ValeriusMeditationHill.CellMinX(c.x);
                float z0 = ValeriusMeditationHill.CellMinZ(c.y);
                for (int ix = 0; ix <= 4; ix++)
                for (int iz = 0; iz <= 4; iz++)
                {
                    float fx = Mathf.Clamp(ix / 4f, 0.001f, 0.999f);
                    float fz = Mathf.Clamp(iz / 4f, 0.001f, 0.999f);
                    float y = ValeriusMeditationHill.WalkSurfaceY(x0 + fx * T, z0 + fz * T);
                    Assert.IsFalse(float.IsNaN(y), $"piso NaN em ({c.x},{c.y}) ({fx:F2},{fz:F2})");
                    Assert.LessOrEqual(y - gridY, 0.58f, $"salto acima de +0,58 m em ({c.x},{c.y}) ({fx:F2},{fz:F2}): y={y:F2} gridY={gridY:F2}");
                    Assert.GreaterOrEqual(y - gridY, -1.50f, $"buraco abaixo de -1,50 m em ({c.x},{c.y}) ({fx:F2},{fz:F2}): y={y:F2} gridY={gridY:F2}");
                }
            }

            // 2) Continuidade C0 exata entre toda dupla de células vizinhas compartilhando borda (sem degrau/fenda).
            foreach (var (gx, gy) in allCells)
            {
                float x0 = ValeriusMeditationHill.CellMinX(gx);
                float z0 = ValeriusMeditationHill.CellMinZ(gy);
                if (allCells.Contains((gx + 1, gy)))
                {
                    for (int k = 1; k < 10; k++)
                    {
                        float z = z0 + (k / 10f) * T;
                        float a = ValeriusMeditationHill.WalkSurfaceY(x0 + T - 0.001f, z);
                        float b = ValeriusMeditationHill.WalkSurfaceY(x0 + T + 0.001f, z);
                        Assert.AreEqual(a, b, 0.01f, $"degrau na borda leste de ({gx},{gy}) z={z:F2}");
                    }
                }
                if (allCells.Contains((gx, gy + 1)))
                {
                    for (int k = 1; k < 10; k++)
                    {
                        float x = x0 + (k / 10f) * T;
                        float a = ValeriusMeditationHill.WalkSurfaceY(x, z0 + 0.001f);
                        float b = ValeriusMeditationHill.WalkSurfaceY(x, z0 - 0.001f);
                        Assert.AreEqual(a, b, 0.01f, $"degrau na borda sul de ({gx},{gy}) x={x:F2}");
                    }
                }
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
            // Mestre no platô (y 6,3). Herói no último trecho da trilha (68,29) (y 6,05, 4,5 m de distância): dispara
            Assert.IsTrue(MeditatingMentorCutsceneRules.IsWithinTrigger(109.6f, 6.05f, 23.2f, 106.4f, 6.3f, 26.4f), "fim da trilha (4,5 m)");
            Assert.IsTrue(MeditatingMentorCutsceneRules.IsWithinTrigger(108.0f, 6.3f, 26.4f, 106.4f, 6.3f, 26.4f));
            Assert.IsFalse(MeditatingMentorCutsceneRules.IsWithinTrigger(111.2f, 5.6f, 21.6f, 106.4f, 6.3f, 26.4f), "trilha (69,30): 6,8 m, fora");
            // Ao pé do pico, 3 m na horizontal mas 5,4 m abaixo: não dispara
            Assert.IsFalse(MeditatingMentorCutsceneRules.IsWithinTrigger(106.4f, 0.9f, 23.4f, 106.4f, 6.3f, 26.4f));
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
    
        // ===================== Diálogo em balões depois do vídeo =====================
        [Test]
        public void Dialogue_UsesCanonicalLines_HeroNameAndRoles()
        {
            var lines = ValeriusEncounterDialogue.BuildLines("Aurel");
            Assert.GreaterOrEqual(lines.Count, 5);
            Assert.AreEqual(EncounterSpeakerRole.Mentor, ValeriusEncounterDialogue.RoleOf(lines[0]));
            StringAssert.Contains("sete batedores", lines[0].Text);
            Assert.AreEqual("Aurel", lines[1].Speaker);
            Assert.AreEqual(EncounterSpeakerRole.Hero, ValeriusEncounterDialogue.RoleOf(lines[1]));
            Assert.AreEqual(EncounterSpeakerRole.Narrator, ValeriusEncounterDialogue.RoleOf(lines[lines.Count - 1]));
            foreach (var l in lines) Assert.IsFalse(l.Text.Contains("*"), "balão sem asteriscos de rubrica");
            Assert.AreEqual("Kael", ValeriusEncounterDialogue.BuildLines(null)[1].Speaker);
        }

        [Test]
        public void Dialogue_Sequence_TypewriterAdvanceAndSkip()
        {
            var seq = new SpeechBalloonSequence(ValeriusEncounterDialogue.BuildLines("Kael"));
            seq.Start();
            Assert.AreEqual(0, seq.VisibleChars);
            seq.Tick(0.1f);
            Assert.Greater(seq.VisibleChars, 0);
            Assert.IsFalse(seq.IsLineFullyRevealed);
            Assert.IsFalse(seq.Advance(), "1º confirmar completa a linha");
            Assert.IsTrue(seq.IsLineFullyRevealed);
            Assert.AreEqual(0, seq.Index);
            seq.Advance();
            Assert.AreEqual(1, seq.Index, "2º confirmar vai para a próxima");
            Assert.IsTrue(seq.Skip());
            Assert.IsTrue(seq.IsFinished && seq.WasSkipped);
            Assert.IsFalse(seq.Skip(), "termina uma vez só");

            var all = new SpeechBalloonSequence(ValeriusEncounterDialogue.BuildLines("Kael"));
            all.Start();
            bool finished = false;
            for (int i = 0; i < 40 && !finished; i++) { all.Tick(30f); finished = all.Advance(); }
            Assert.IsTrue(finished && all.IsFinished && !all.WasSkipped);
        }

        [Test]
        public void Dialogue_PlaysOncePerSave_AndNotAfterRecruit()
        {
            var prog = new Chapter01TrilogyProgressState();
            Assert.IsTrue(MeditatingMentorCutsceneRules.ShouldPlayEncounterDialogue(prog));
            prog.MarkCutsceneWatched(ValeriusEncounterDialogue.DialogueSeenId);
            Assert.IsFalse(MeditatingMentorCutsceneRules.ShouldPlayEncounterDialogue(prog));
            var p2 = new Chapter01TrilogyProgressState();
            p2.RecruitValeriusKorrAtEastGate();
            Assert.IsFalse(MeditatingMentorCutsceneRules.ShouldPlayEncounterDialogue(p2));
            Assert.IsFalse(MeditatingMentorCutsceneRules.ShouldPlayEncounterDialogue(null));
        }

        [Test]
        public void Dialogue_Overlay_FinishesOnce_WithSkipFlag()
        {
            var go = new GameObject("BalloonTest");
            try
            {
                var ov = SpeechBalloonDialogueOverlay.Ensure(go.transform);
                int calls = 0, evts = 0; bool skippedArg = false;
                ov.Finished += sk => evts++;
                ov.Begin(ValeriusEncounterDialogue.BuildLines("Kael"), r => null, null, sk => { calls++; skippedArg = sk; });
                Assert.IsTrue(ov.IsActive);
                Assert.IsTrue(SpeechBalloonDialogueOverlay.AnyActive);
                ov.Simulate(0.2f);
                ov.AdvanceLine();
                ov.SkipAll();
                ov.SkipAll();
                Assert.AreEqual(1, calls);
                Assert.AreEqual(1, evts);
                Assert.IsTrue(skippedArg);
                Assert.IsFalse(ov.IsActive);
                Assert.IsFalse(SpeechBalloonDialogueOverlay.AnyActive);

                // lista vazia: termina na hora (o jogo segue para a party)
                int empty = 0;
                ov.Begin(new List<Chapter01DialogueLine>(), r => null, null, sk => empty++);
                Assert.AreEqual(1, empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
}
}
