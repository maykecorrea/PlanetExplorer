using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public class LeapOfFaithRulesTests
    {
        [Test]
        public void DefaultValeriusLeap_StartsOnPlateauAndLandsOnOpenValley()
        {
            var cfg = LeapOfFaithRules.CreateDefaultValeriusWestEdge(groundLandingY: 0.90f);
            Assert.Greater(cfg.StartY, cfg.EndY + 4.5f, "Drop must be dramatic (~5.4m vertical)");
            Assert.Greater(cfg.StartX - cfg.EndX, 6.0f, "Horizontal jump must clear the steep cliff slope");
            Assert.Greater(cfg.TotalDurationSeconds, 1.8f);
        }

        [Test]
        public void CanShowPrompt_OnlyTriggersOnPlateauEdgeNotFromValleyBelow()
        {
            Assert.IsTrue(LeapOfFaithRules.CanShowPrompt(
                heroX: 208.5f, heroY: 6.30f, heroZ: 54.4f,
                perchX: LeapOfFaithRules.DefaultPerchX,
                perchY: LeapOfFaithRules.DefaultPerchY,
                perchZ: LeapOfFaithRules.DefaultPerchZ));

            Assert.IsFalse(LeapOfFaithRules.CanShowPrompt(
                heroX: 208.0f, heroY: 0.90f, heroZ: 54.4f,
                perchX: LeapOfFaithRules.DefaultPerchX,
                perchY: LeapOfFaithRules.DefaultPerchY,
                perchZ: LeapOfFaithRules.DefaultPerchZ),
                "Prompt must never show from the valley floor below the cliff!");

            Assert.IsFalse(LeapOfFaithRules.CanShowPrompt(
                heroX: 212.8f, heroY: 6.30f, heroZ: 52.8f,
                perchX: LeapOfFaithRules.DefaultPerchX,
                perchY: LeapOfFaithRules.DefaultPerchY,
                perchZ: LeapOfFaithRules.DefaultPerchZ),
                "Valerius Korr standing position must stay clear of the leap perch prompt radius!");
        }

        [Test]
        public void Trajectory_IsFinite_ReachesApex_AndLandsExactAtEnd()
        {
            var cfg = LeapOfFaithRules.CreateDefaultValeriusWestEdge(groundLandingY: 0.90f);
            LeapOfFaithRules.EvaluatePosition(cfg, 0f, out float sx, out float sy, out float sz);
            Assert.AreEqual(cfg.StartX, sx, 0.001f);
            Assert.AreEqual(cfg.StartY, sy, 0.001f);
            Assert.AreEqual(cfg.StartZ, sz, 0.001f);

            float maxY = sy;
            float prevX = sx;
            for (int i = 0; i <= 100; i++)
            {
                float u = i / 100f;
                LeapOfFaithRules.EvaluatePosition(cfg, u, out float x, out float y, out float z);
                Assert.IsFalse(float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z));
                Assert.IsFalse(float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z));
                Assert.LessOrEqual(x, prevX + 0.001f, "Westward jump must progress smoothly west without backtracking");
                Assert.GreaterOrEqual(y, cfg.EndY - 0.001f, "Hero must never dip below the landing floor");
                if (y > maxY) maxY = y;
                prevX = x;

                float ts = LeapOfFaithRules.EvaluateTimeScale(u);
                Assert.That(ts, Is.InRange(0.55f, 1.01f));
                float fov = LeapOfFaithRules.EvaluateFovDelta(u);
                Assert.That(fov, Is.InRange(-0.01f, 15.0f));
                LeapOfFaithRules.EvaluateCameraPose(cfg, u, x, y, z, out float cx, out float cy, out float cz, out float lx, out float ly, out float lz);
                Assert.IsFalse(float.IsNaN(cx) || float.IsNaN(cy) || float.IsNaN(cz) || float.IsNaN(lx) || float.IsNaN(ly) || float.IsNaN(lz));
                Assert.GreaterOrEqual(cy, cfg.EndY + 0.8f, "Camera must stay safely above ground");
            }

            Assert.GreaterOrEqual(maxY, cfg.StartY + cfg.ApexHeightAboveStart - 0.05f, "Must reach heroic soaring apex");

            LeapOfFaithRules.EvaluatePosition(cfg, 1f, out float ex, out float ey, out float ez);
            Assert.AreEqual(cfg.EndX, ex, 0.001f);
            Assert.AreEqual(cfg.EndY, ey, 0.001f);
            Assert.AreEqual(cfg.EndZ, ez, 0.001f);
            Assert.AreEqual(1.0f, LeapOfFaithRules.EvaluateTimeScale(0f), 0.001f);
            Assert.AreEqual(1.0f, LeapOfFaithRules.EvaluateTimeScale(1f), 0.001f);
            Assert.AreEqual(0.0f, LeapOfFaithRules.EvaluateFovDelta(1f), 0.001f);
        }

        [Test]
        public void CameraShake_ZeroBeforeTouchdown_PositiveRightAfter_ZeroAtEnd()
        {
            Assert.AreEqual(0f, LeapOfFaithRules.EvaluateCameraShake(0.4f), 0.0001f);
            Assert.Greater(LeapOfFaithRules.EvaluateCameraShake(0.73f), 0.1f);
            Assert.AreEqual(0f, LeapOfFaithRules.EvaluateCameraShake(1.0f), 0.0001f);
        }

        [Test]
        public void LeapOfFaithController_ParticleMaterials_EnableUrpTransparencyKeywords()
        {
            string[] candidates =
            {
                System.IO.Path.Combine("Game", "Assets", "Scripts", "Presentation", "LeapOfFaithController.cs"),
                System.IO.Path.Combine("Assets", "Scripts", "Presentation", "LeapOfFaithController.cs"),
            };
            string path = null;
            foreach (string c in candidates)
            {
                if (System.IO.File.Exists(c)) { path = c; break; }
            }
            Assert.IsNotNull(path, "LeapOfFaithController.cs not found.");
            string src = System.IO.File.ReadAllText(path);
            StringAssert.Contains("_SURFACE_TYPE_TRANSPARENT", src, "URP Particles/Unlit requires _SURFACE_TYPE_TRANSPARENT or quads render as opaque yellow squares.");
            StringAssert.Contains("DisableKeyword(\"_ALPHATEST_ON\")", src);
            StringAssert.Contains("SetOverrideTag(\"RenderType\", \"Transparent\")", src);
            StringAssert.Contains("VFX/SkillVfxAdditive", src, "Must prefer in-build SkillVfxAdditive template shader to prevent variant stripping.");
            StringAssert.DoesNotContain("Mathf.SmoothStep(", src, "Use GLSL-style SmoothRange(edge0, edge1, x), not Mathf.SmoothStep(from, to, t).");
        }

        private static string ResolveScriptPath(string relativeUnderScripts)
        {
            string rel = relativeUnderScripts.Replace('/', Path.DirectorySeparatorChar);
            string[] candidates =
            {
                Path.Combine("Game", "Assets", "Scripts", rel),
                Path.Combine("Assets", "Scripts", rel),
            };
            foreach (string c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            Assert.Fail($"Script not found: {relativeUnderScripts}");
            return null;
        }

        private static string ExtractMethodBlock(string src, string marker, int maxLength)
        {
            int idx = src.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(idx, 0, $"Marker not found: {marker}");
            int len = Math.Min(maxLength, src.Length - idx);
            return src.Substring(idx, len);
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static void AssertNoForbiddenUnicodeGlyphs(string snippet, string context)
        {
            for (int i = 0; i < snippet.Length; i++)
            {
                int cp = char.IsHighSurrogate(snippet[i]) && i + 1 < snippet.Length && char.IsLowSurrogate(snippet[i + 1])
                    ? char.ConvertToUtf32(snippet[i], snippet[i + 1])
                    : snippet[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Forbidden Unicode emoji/glyph U+{cp:X4} detected in {context}.");
                if (cp > 0xFFFF) i++;
            }
        }

        [Test]
        public void NeedsValeriusLeapOfFaith_TracksRecruitAndCompletion()
        {
            var prog = new Chapter01TrilogyProgressState();
            Assert.IsFalse(prog.NeedsValeriusLeapOfFaith, "Before recruiting Valerius, leap is not required yet.");
            Assert.IsFalse(prog.ValeriusLeapOfFaithCompleted);

            prog.RecruitValeriusKorrAtEastGate();
            Assert.IsTrue(prog.NeedsValeriusLeapOfFaith, "Right after recruiting Valerius on surface, leap is required.");
            Assert.AreEqual(Chapter01TrilogyProgressState.ValeriusLeapOfFaithObjectiveText, prog.ActiveObjectiveText);

            bool firstTime = prog.CompleteValeriusLeapOfFaith();
            Assert.IsTrue(firstTime, "First completion must return true.");
            Assert.IsTrue(prog.ValeriusLeapOfFaithCompleted);
            Assert.IsFalse(prog.NeedsValeriusLeapOfFaith, "After completing the leap, objective moves on to the cave entrance.");
            Assert.AreEqual(Chapter01TrilogyProgressState.ValeriusNextObjectiveText, prog.ActiveObjectiveText);

            bool secondTime = prog.CompleteValeriusLeapOfFaith();
            Assert.IsFalse(secondTime, "CompleteValeriusLeapOfFaith must be idempotent.");
            Assert.IsTrue(prog.ValeriusLeapOfFaithCompleted);
            Assert.IsFalse(prog.NeedsValeriusLeapOfFaith);
            Assert.AreEqual(Chapter01TrilogyProgressState.ValeriusNextObjectiveText, prog.ActiveObjectiveText);
        }

        [Test]
        public void CompleteValeriusLeapOfFaith_DoesNotOverwriteObjectiveOutsideSurfaceOrAfterPhase1()
        {
            var progC = new Chapter01TrilogyProgressState
            {
                ActiveMap = Chapter01MapId.Map3_KharDunCenarioC,
                ActiveObjectiveText = Chapter01TrilogyProgressState.CenarioCTalkToDwarfObjectiveText
            };
            Assert.IsTrue(progC.CompleteValeriusLeapOfFaith());
            Assert.IsTrue(progC.ValeriusLeapOfFaithCompleted);
            Assert.AreEqual(Chapter01TrilogyProgressState.CenarioCTalkToDwarfObjectiveText, progC.ActiveObjectiveText);

            var progDone = new Chapter01TrilogyProgressState
            {
                Phase1Completed = true,
                ActiveObjectiveText = "DONE"
            };
            Assert.IsTrue(progDone.CompleteValeriusLeapOfFaith());
            Assert.AreEqual("DONE", progDone.ActiveObjectiveText);
        }

        [Test]
        public void CompleteValeriusLeapOfFaith_BeforeRecruitingValerius_MarksLeapWithoutChangingObjective()
        {
            var prog = new Chapter01TrilogyProgressState
            {
                ActiveMap = Chapter01MapId.Map1_KharDunSurface,
                ActiveObjectiveText = Chapter01TrilogyProgressState.DefaultCrateraObjectiveText
            };

            Assert.IsFalse(prog.ValeriusKorrRecruited);
            Assert.IsFalse(prog.CenarioBCaveUnlocked);
            Assert.IsFalse(prog.NeedsValeriusLeapOfFaith);

            Assert.IsTrue(prog.CompleteValeriusLeapOfFaith(), "First leap before recruitment must return true.");
            Assert.IsTrue(prog.ValeriusLeapOfFaithCompleted, "Pre-recruitment leap must still be recorded as completed.");
            Assert.IsFalse(prog.CenarioBCaveUnlocked, "Pre-recruitment leap must not unlock the cave.");
            Assert.IsFalse(prog.NeedsValeriusLeapOfFaith);
            Assert.AreEqual(Chapter01TrilogyProgressState.DefaultCrateraObjectiveText, prog.ActiveObjectiveText,
                "Pre-recruitment leap must not overwrite ActiveObjectiveText with ValeriusNextObjectiveText.");
            Assert.AreNotEqual(Chapter01TrilogyProgressState.ValeriusNextObjectiveText, prog.ActiveObjectiveText);

            prog.ReconcileChronologicalState();
            Assert.IsTrue(prog.ValeriusLeapOfFaithCompleted);
            Assert.IsFalse(prog.CenarioBCaveUnlocked);
            Assert.AreEqual(Chapter01TrilogyProgressState.DefaultCrateraObjectiveText, prog.ActiveObjectiveText);

            Assert.IsFalse(prog.CompleteValeriusLeapOfFaith(), "Second call must remain idempotent.");

            prog.RecruitValeriusKorrAtEastGate();
            Assert.IsTrue(prog.ValeriusKorrRecruited);
            Assert.IsTrue(prog.CenarioBCaveUnlocked);
            Assert.IsFalse(prog.NeedsValeriusLeapOfFaith, "After recruiting Valerius with leap already done, leap must not be required again.");
            Assert.AreEqual(Chapter01TrilogyProgressState.ValeriusNextObjectiveText, prog.ActiveObjectiveText,
                "After recruiting Valerius, objective must advance straight to the cave entrance.");

            var progPartyOnly = new Chapter01TrilogyProgressState
            {
                ActiveMap = Chapter01MapId.Map1_KharDunSurface,
                ActiveObjectiveText = Chapter01TrilogyProgressState.ValeriusLeapOfFaithObjectiveText
            };
            progPartyOnly.PartyMemberIds.Add(PartyCompanionIds.ValeriusKorr);
            Assert.IsTrue(progPartyOnly.CompleteValeriusLeapOfFaith());
            Assert.IsTrue(progPartyOnly.CenarioBCaveUnlocked);
            Assert.AreEqual(Chapter01TrilogyProgressState.ValeriusNextObjectiveText, progPartyOnly.ActiveObjectiveText);
        }

        [Test]
        public void EnterCenarioB_MarksValeriusLeapOfFaithCompleted()
        {
            var prog = new Chapter01TrilogyProgressState();
            prog.RecruitValeriusKorrAtEastGate();
            Assert.IsTrue(prog.NeedsValeriusLeapOfFaith);

            Assert.IsTrue(prog.EnterCenarioB());
            Assert.IsTrue(prog.ValeriusLeapOfFaithCompleted, "Entering Cenario B must mark the leap as completed.");
            Assert.IsFalse(prog.NeedsValeriusLeapOfFaith);
            Assert.AreEqual(Chapter01MapId.Map2_KharDunCavern, prog.ActiveMap);
        }

        [Test]
        public void ReconcileChronologicalState_PreservesPendingLeapOnSurface_AndCompletesInAdvancedSaves()
        {
            // Surface save with Valerius recruited and leap not yet performed
            var pending = new Chapter01TrilogyProgressState
            {
                ActiveMap = Chapter01MapId.Map1_KharDunSurface,
                ValeriusKorrRecruited = true,
                ValeriusLeapOfFaithCompleted = false,
                ActiveObjectiveText = Chapter01TrilogyProgressState.ValeriusNextObjectiveText
            };
            pending.ReconcileChronologicalState();
            Assert.IsFalse(pending.ValeriusLeapOfFaithCompleted);
            Assert.IsTrue(pending.NeedsValeriusLeapOfFaith);
            Assert.AreEqual(Chapter01TrilogyProgressState.ValeriusLeapOfFaithObjectiveText, pending.ActiveObjectiveText);

            // Surface save with Valerius recruited and leap already done
            var leaped = new Chapter01TrilogyProgressState
            {
                ActiveMap = Chapter01MapId.Map1_KharDunSurface,
                ValeriusKorrRecruited = true,
                ValeriusLeapOfFaithCompleted = true,
                ActiveObjectiveText = Chapter01TrilogyProgressState.ValeriusLeapOfFaithObjectiveText
            };
            leaped.ReconcileChronologicalState();
            Assert.IsTrue(leaped.ValeriusLeapOfFaithCompleted);
            Assert.IsFalse(leaped.NeedsValeriusLeapOfFaith);
            Assert.AreEqual(Chapter01TrilogyProgressState.ValeriusNextObjectiveText, leaped.ActiveObjectiveText);

            // Advanced saves across Cenario B (tablet/pillar/bridge/crystal/portal), Cenario C, and Phase1Completed
            Chapter01TrilogyProgressState[] advancedStates =
            {
                new Chapter01TrilogyProgressState { ActiveMap = Chapter01MapId.Map2_KharDunCavern },
                new Chapter01TrilogyProgressState { CenarioBTabletRead = true },
                new Chapter01TrilogyProgressState { CenarioBPillarPuzzleSolved = true },
                new Chapter01TrilogyProgressState { CenarioBCrystalBridgeMaterialized = true },
                new Chapter01TrilogyProgressState { CenarioBFloatingCrystalCollected = true },
                new Chapter01TrilogyProgressState { CenarioBHiddenPortalActive = true },
                new Chapter01TrilogyProgressState { ActiveMap = Chapter01MapId.Map3_KharDunCenarioC },
                new Chapter01TrilogyProgressState { Phase1Completed = true },
            };

            for (int i = 0; i < advancedStates.Length; i++)
            {
                var st = advancedStates[i];
                st.ReconcileChronologicalState();
                Assert.IsTrue(st.ValeriusLeapOfFaithCompleted, $"Advanced state index {i} must mark ValeriusLeapOfFaithCompleted = true.");
                Assert.IsFalse(st.NeedsValeriusLeapOfFaith, $"Advanced state index {i} must not require the leap again.");
            }
        }

        [Test]
        public void LeapMissionGuide_SourceContractsAndNoForbiddenGlyphs()
        {
            string partyDirSrc = File.ReadAllText(ResolveScriptPath("Presentation/Party/PartyCompanionDirector.cs"));
            string sceneCtrlSrc = File.ReadAllText(ResolveScriptPath("Presentation/KharDunSceneRuntimeController.cs"));
            string minimapSrc = File.ReadAllText(ResolveScriptPath("Presentation/KharDunHudMinimap.cs"));
            string leapCtrlSrc = File.ReadAllText(ResolveScriptPath("Presentation/LeapOfFaithController.cs"));
            string progressSrc = File.ReadAllText(ResolveScriptPath("Core/Story/Chapter01TrilogyProgressState.cs"));

            // PartyCompanionDirector hooks on tutorial finish & skip
            string tutorialNextBlock = ExtractMethodBlock(partyDirSrc, "private void OnTutorialNext()", 900);
            string tutorialSkipBlock = ExtractMethodBlock(partyDirSrc, "private void OnTutorialSkip()", 400);
            StringAssert.Contains("NotifyPartyTutorialClosedForMissionGuide", tutorialNextBlock);
            StringAssert.Contains("NotifyPartyTutorialClosedForMissionGuide", tutorialSkipBlock);
            StringAssert.Contains("ValeriusLeapOfFaithObjectiveText", partyDirSrc);

            // KharDunSceneRuntimeController exposes perch transform, tutorial hook, highlight sync and leap completion
            StringAssert.Contains("LeapOfFaithPerchTransform", sceneCtrlSrc);
            string notifyBlock = ExtractMethodBlock(sceneCtrlSrc, "public void NotifyPartyTutorialClosedForMissionGuide()", 800);
            string startLeapBlock = ExtractMethodBlock(sceneCtrlSrc, "private void StartValeriusLeapOfFaith()", 2800);
            StringAssert.Contains("NeedsValeriusLeapOfFaith", notifyBlock);
            StringAssert.Contains("CompleteValeriusLeapOfFaith", startLeapBlock);
            StringAssert.Contains("SetMissionHighlight(needsLeap)", sceneCtrlSrc);

            // KharDunHudMinimap resolves perch target and live transform
            StringAssert.Contains("LeapOfFaithPerchTransform", minimapSrc);
            StringAssert.Contains("NeedsValeriusLeapOfFaith", minimapSrc);
            StringAssert.Contains("SALTO DA FÉ", minimapSrc);
            string resolveLiveBlock = ExtractMethodBlock(minimapSrc, "if (string.Equals(primary, LeapOfFaithPerchInteractable.PerchObjectName", 600);
            StringAssert.Contains("LeapOfFaithPerchTransform", resolveLiveBlock);
            StringAssert.Contains("LeapOfFaithRules.DefaultPerchX", resolveLiveBlock);

            // LeapOfFaithController perch mission highlight API
            StringAssert.Contains("public bool IsMissionHighlightActive", leapCtrlSrc);
            StringAssert.Contains("public void SetMissionHighlight(bool active)", leapCtrlSrc);

            // Zero forbidden Unicode emojis / tofu glyphs in the checked slices
            string leapConstBlock = ExtractMethodBlock(progressSrc, "public const string ValeriusLeapOfFaithObjectiveText", 300);
            string missionResolveBlock = ExtractMethodBlock(minimapSrc, "else if (prog != null && prog.NeedsValeriusLeapOfFaith)", 450);
            string perchHighlightBlock = ExtractMethodBlock(leapCtrlSrc, "public bool IsMissionHighlightActive", 1500);

            AssertNoForbiddenUnicodeGlyphs(tutorialNextBlock, "PartyCompanionDirector.OnTutorialNext");
            AssertNoForbiddenUnicodeGlyphs(tutorialSkipBlock, "PartyCompanionDirector.OnTutorialSkip");
            AssertNoForbiddenUnicodeGlyphs(notifyBlock, "KharDunSceneRuntimeController.NotifyPartyTutorialClosedForMissionGuide");
            AssertNoForbiddenUnicodeGlyphs(startLeapBlock, "KharDunSceneRuntimeController.StartValeriusLeapOfFaith");
            AssertNoForbiddenUnicodeGlyphs(missionResolveBlock, "KharDunHudMinimap.TryResolveMissionTarget(SaltoDaFe)");
            AssertNoForbiddenUnicodeGlyphs(resolveLiveBlock, "KharDunHudMinimap.TryResolveLiveMissionWorldTarget(SaltoDaFe)");
            AssertNoForbiddenUnicodeGlyphs(perchHighlightBlock, "LeapOfFaithPerchInteractable.SetMissionHighlight/TickAmbient");
            AssertNoForbiddenUnicodeGlyphs(leapConstBlock, "Chapter01TrilogyProgressState.ValeriusLeapOfFaithObjectiveText");
        }
    }
}
