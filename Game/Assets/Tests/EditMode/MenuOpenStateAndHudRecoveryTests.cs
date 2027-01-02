using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# EditMode guard tests verifying MenuOpenState stale-owner cleanup,
    /// UIThemeAndPanelManager lifecycle hooks, frontend close / transition reset calls,
    /// BgmMusicPlayerOverlay space-suppression recovery on ground scenes, and
    /// bottom-right Mount HUD vs. Radio pill non-overlapping geometry.
    /// </summary>
    public sealed class MenuOpenStateAndHudRecoveryTests
    {
        private static string ResolveScriptsRoot()
        {
            string[] starts =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < starts.Length; s++)
            {
                string dir = starts[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets", "Scripts");
                    if (Directory.Exists(candidate))
                    {
                        return candidate;
                    }

                    string direct = Path.Combine(dir, "Assets", "Scripts");
                    if (Directory.Exists(direct))
                    {
                        return direct;
                    }

                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not locate Game/Assets/Scripts from current directory or BaseDirectory.");
            return null;
        }

        private static string ReadScript(params string[] relativeParts)
        {
            string path = ResolveScriptsRoot();
            for (int i = 0; i < relativeParts.Length; i++)
            {
                path = Path.Combine(path, relativeParts[i]);
            }

            Assert.IsTrue(File.Exists(path), "Missing expected source file: " + path);
            return File.ReadAllText(path);
        }

        private static string ExtractMethodBody(string source, string methodName)
        {
            var sigPattern = new Regex(
                @"\b(?:public|private|internal|protected)\s+(?:static\s+)?[A-Za-z0-9_<>,\.\[\]\s]+?\b" +
                Regex.Escape(methodName) +
                @"\s*\([^)]*\)\s*(?:\{|=>)",
                RegexOptions.Multiline);

            Match match = sigPattern.Match(source);
            Assert.IsTrue(match.Success, "Method signature not found: " + methodName);

            int tokenEnd = match.Index + match.Length;
            string matchedText = match.Value;

            if (matchedText.EndsWith("=>", StringComparison.Ordinal))
            {
                int semi = FindTopLevelSemicolon(source, tokenEnd);
                Assert.IsTrue(semi > tokenEnd, "Could not find end of expression-bodied method: " + methodName);
                return source.Substring(tokenEnd, semi - tokenEnd + 1);
            }

            int openBrace = tokenEnd - 1;
            int closeBrace = FindMatchingBrace(source, openBrace);
            Assert.IsTrue(closeBrace > openBrace, "Could not find closing brace for method: " + methodName);
            return source.Substring(openBrace, closeBrace - openBrace + 1);
        }

        private static int SkipCommentOrLiteral(string src, int i)
        {
            int len = src.Length;
            char c = src[i];

            // Line comment
            if (c == '/' && i + 1 < len && src[i + 1] == '/')
            {
                i += 2;
                while (i < len && src[i] != '\n') i++;
                return i;
            }

            // Block comment
            if (c == '/' && i + 1 < len && src[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < len && !(src[i] == '*' && src[i + 1] == '/')) i++;
                return Math.Min(i + 2, len);
            }

            // Verbatim string (@"..." or $@"..." or @$"...")
            if (c == '"')
            {
                bool isVerbatim = (i >= 1 && src[i - 1] == '@') ||
                                  (i >= 2 && ((src[i - 2] == '@' && src[i - 1] == '$') ||
                                              (src[i - 2] == '$' && src[i - 1] == '@')));
                i++;
                while (i < len)
                {
                    if (isVerbatim)
                    {
                        if (src[i] == '"' && i + 1 < len && src[i + 1] == '"') { i += 2; continue; }
                        if (src[i] == '"') { return i + 1; }
                    }
                    else
                    {
                        if (src[i] == '\\') { i += 2; continue; }
                        if (src[i] == '"') { return i + 1; }
                    }
                    i++;
                }
                return len;
            }

            // Char literal
            if (c == '\'')
            {
                i++;
                while (i < len)
                {
                    if (src[i] == '\\') { i += 2; continue; }
                    if (src[i] == '\'') { return i + 1; }
                    i++;
                }
                return len;
            }

            return i;
        }

        private static int FindMatchingBrace(string src, int openBraceIndex)
        {
            int depth = 0;
            int len = src.Length;
            for (int i = openBraceIndex; i < len; )
            {
                int next = SkipCommentOrLiteral(src, i);
                if (next != i)
                {
                    i = next;
                    continue;
                }

                char c = src[i];
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
                i++;
            }
            return -1;
        }

        private static int FindTopLevelSemicolon(string src, int startIndex)
        {
            int parenDepth = 0;
            int braceDepth = 0;
            int len = src.Length;
            for (int i = startIndex; i < len; )
            {
                int next = SkipCommentOrLiteral(src, i);
                if (next != i)
                {
                    i = next;
                    continue;
                }

                char c = src[i];
                if (c == '(') parenDepth++;
                else if (c == ')' && parenDepth > 0) parenDepth--;
                else if (c == '{') braceDepth++;
                else if (c == '}' && braceDepth > 0) braceDepth--;
                else if (c == ';' && parenDepth == 0 && braceDepth == 0) return i;
                i++;
            }
            return -1;
        }

        private static float ParseFloatConst(string source, string constName)
        {
            var regex = new Regex(
                @"\bconst\s+float\s+" + Regex.Escape(constName) + @"\s*=\s*(-?\d+(?:\.\d+)?)f\s*;");
            Match match = regex.Match(source);
            Assert.IsTrue(match.Success, "Float constant not found: " + constName);
            return float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void MenuOpenState_PrunesDestroyedDisabledAndUnloadedOwners_AndHooksSceneUnloaded()
        {
            string src = ReadScript("Presentation", "UI", "MenuOpenState.cs");

            StringAssert.Contains("PruneStaleOwner", src,
                "MenuOpenState.cs must define/use PruneStaleOwner to release stale panel owners.");
            StringAssert.Contains("ClearForSceneTransition", src,
                "MenuOpenState.cs must expose ClearForSceneTransition().");
            StringAssert.Contains("SceneManager.sceneUnloaded", src,
                "MenuOpenState.cs must hook SceneManager.sceneUnloaded.");
            StringAssert.Contains("isActiveAndEnabled", src,
                "MenuOpenState.cs must check isActiveAndEnabled when pruning Behaviour owners.");
            StringAssert.Contains("UnityEngine.Object", src,
                "MenuOpenState.cs must check UnityEngine.Object lifetime when pruning destroyed owners.");
            StringAssert.Contains("SubsystemRegistration", src,
                "MenuOpenState.cs must keep its SubsystemRegistration reset guard.");

            Assert.IsTrue(
                Regex.IsMatch(src, @"SubsystemRegistration[\s\S]{0,200}ResetForTests\s*\("),
                "MenuOpenState.cs SubsystemRegistration guard must call ResetForTests().");
        }

        [Test]
        public void UIThemeAndPanelManager_ReleasesMenuOpenStateOnDisableAndDestroy()
        {
            string src = ReadScript("Presentation", "UI", "UIThemeAndPanelManager.cs");

            string onDisableBody = ExtractMethodBody(src, "OnDisable");
            Assert.IsTrue(
                Regex.IsMatch(onDisableBody, @"MenuOpenState\.ReleaseExclusivePanel\s*\(\s*this\s*\)"),
                "UIThemeAndPanelManager.OnDisable must call MenuOpenState.ReleaseExclusivePanel(this).");

            string onDestroyBody = ExtractMethodBody(src, "OnDestroy");
            Assert.IsTrue(
                Regex.IsMatch(onDestroyBody, @"MenuOpenState\.ReleaseExclusivePanel\s*\(\s*this\s*\)"),
                "UIThemeAndPanelManager.OnDestroy must call MenuOpenState.ReleaseExclusivePanel(this).");

            string onEnableBody = ExtractMethodBody(src, "OnEnable");
            Assert.IsTrue(
                Regex.IsMatch(onEnableBody, @"MenuOpenState\.ReportExclusivePanel\s*\(\s*this\b"),
                "UIThemeAndPanelManager.OnEnable must call MenuOpenState.ReportExclusivePanel(this, ...).");
        }

        [Test]
        public void BootstrapAndTransition_CloseFrontendPanelsAndClearMenuState()
        {
            string bootstrapSrc = ReadScript("Presentation", "GameBootstrapController.cs");

            string prologueBody = ExtractMethodBody(bootstrapSrc, "CompletePrologueAndStartChapter01");
            Assert.IsTrue(
                Regex.IsMatch(prologueBody, @"\bCloseAll\s*\(\s*\)"),
                "CompletePrologueAndStartChapter01 must call CloseAll() before transitioning out of frontend.");

            string continueBody = ExtractMethodBody(bootstrapSrc, "ContinueSavedJourney");
            Assert.IsTrue(
                Regex.IsMatch(continueBody, @"\bCloseAll\s*\(\s*\)"),
                "ContinueSavedJourney must call CloseAll() before leaving frontend.");

            string routeBody = ExtractMethodBody(bootstrapSrc, "RouteAfterContinueLoaded");
            Assert.IsTrue(
                Regex.IsMatch(routeBody, @"\bCloseAll\s*\(\s*\)"),
                "RouteAfterContinueLoaded must call CloseAll() when routing loaded journey.");

            string transitionSrc = ReadScript("Presentation", "UI", "MapTransitionLoadingController.cs");
            Assert.IsTrue(
                Regex.IsMatch(transitionSrc, @"MenuOpenState\.ClearForSceneTransition\s*\(\s*\)"),
                "MapTransitionLoadingController.cs must call MenuOpenState.ClearForSceneTransition().");
        }

        [Test]
        public void BgmMusicPlayerOverlay_ClearsSpaceSuppressionOnGroundSceneLoad()
        {
            string src = ReadScript("Presentation", "UI", "BgmMusicPlayerOverlay.cs");

            Match hookMatch = Regex.Match(src, @"SceneManager\.sceneLoaded\s*\+=\s*([A-Za-z0-9_]+)");
            Assert.IsTrue(hookMatch.Success,
                "BgmMusicPlayerOverlay.cs must hook SceneManager.sceneLoaded += <handler>.");

            string handlerName = hookMatch.Groups[1].Value;
            string handlerBody = ExtractMethodBody(src, handlerName);

            Assert.IsTrue(
                handlerBody.IndexOf("PlanetDiscover", StringComparison.OrdinalIgnoreCase) >= 0,
                "BgmMusicPlayerOverlay sceneLoaded handler must check against PlanetDiscover scene.");

            bool clearsStarMap =
                Regex.IsMatch(handlerBody, @"_spaceStarMapSuppressed\s*=\s*false") ||
                Regex.IsMatch(handlerBody, @"ApplySpaceFlightRightRailMode\s*\(\s*false\b") ||
                Regex.IsMatch(handlerBody, @"SetSpaceFlightRightRailMode\s*\(\s*false\b") ||
                Regex.IsMatch(handlerBody, @"ApplySpaceStarMapSuppressed\s*\(\s*false\b");
            Assert.IsTrue(clearsStarMap,
                "BgmMusicPlayerOverlay sceneLoaded handler must clear _spaceStarMapSuppressed on non-PlanetDiscover scenes.");

            bool clearsRightRail =
                Regex.IsMatch(handlerBody, @"_spaceFlightRightRailMode\s*=\s*false") ||
                Regex.IsMatch(handlerBody, @"ApplySpaceFlightRightRailMode\s*\(\s*false\b") ||
                Regex.IsMatch(handlerBody, @"SetSpaceFlightRightRailMode\s*\(\s*false\b");
            Assert.IsTrue(clearsRightRail,
                "BgmMusicPlayerOverlay sceneLoaded handler must clear _spaceFlightRightRailMode on non-PlanetDiscover scenes.");

            Assert.IsTrue(
                Regex.IsMatch(src, @"_spaceStarMapSuppressed\s*=\s*false"),
                "BgmMusicPlayerOverlay.cs must contain _spaceStarMapSuppressed = false.");
            Assert.IsTrue(
                Regex.IsMatch(src, @"_spaceFlightRightRailMode\s*=\s*(?:false|active)\b"),
                "BgmMusicPlayerOverlay.cs must clear _spaceFlightRightRailMode.");
        }

        [Test]
        public void MountHudAndRadioPill_IntactAndNonOverlappingBottomRight()
        {
            string mountHudSrc = ReadScript("Presentation", "Mounts", "MountHudOverlay.cs");
            float mountPillBottom = ParseFloatConst(mountHudSrc, "PillBottomOffset");
            float mountPillRight = ParseFloatConst(mountHudSrc, "PillRightOffset");
            Assert.Greater(mountPillRight, 0f, "MountHudOverlay.PillRightOffset must be positive.");
            StringAssert.Contains("MountToggleBtn", mountHudSrc);
            StringAssert.Contains("MountModeBtn", mountHudSrc);
            StringAssert.Contains("MountPickerToggleBtn", mountHudSrc);

            string mountRigSrc = ReadScript("Presentation", "Mounts", "HeroMountRigController.cs");
            StringAssert.Contains("f7Key", mountRigSrc);
            StringAssert.Contains("f8Key", mountRigSrc);
            StringAssert.Contains("ToggleMount", mountRigSrc);
            StringAssert.Contains("ToggleTravelMode", mountRigSrc);

            string radioSrc = ReadScript("Presentation", "UI", "BgmMusicPlayerOverlay.cs");
            float radioRightX = ParseFloatConst(radioSrc, "DefaultRightOffsetX");
            float radioBottom = ParseFloatConst(radioSrc, "DefaultBottomOffsetY");
            float radioHeight = ParseFloatConst(radioSrc, "DefaultPillHeight");
            Assert.Less(radioRightX, 0f, "BgmMusicPlayerOverlay.DefaultRightOffsetX must be negative (inset from right edge).");
            StringAssert.Contains("BgmPlayerCollapsedPill", radioSrc);
            Assert.AreEqual(44f, radioHeight, 0.01f, "BgmMusicPlayerOverlay.DefaultPillHeight must remain 44f.");

            Assert.Less(
                radioBottom + radioHeight,
                mountPillBottom,
                "Radio collapsed pill top (" + (radioBottom + radioHeight) + ") must sit strictly below Mount HUD pill bottom (" + mountPillBottom + ").");
        }
    }
}
