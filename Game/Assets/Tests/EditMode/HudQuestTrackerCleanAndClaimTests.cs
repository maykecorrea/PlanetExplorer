using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Quests;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guard tests for the Crônicas de ANU HUD quest tracker:
    /// - Full-screen overlay roots ignore picking so underlying uGUI buttons remain clickable;
    /// - Neutral obsidian palette without dark-blue background/shadow casts;
    /// - Preserved tracker contracts, session fallback, and visible claim error feedback;
    /// - Null tolerance in DailyMissionSystem / DailyMissionBoardState;
    /// - Claim flag ordering, OrdinalIgnoreCase matching, auto-persist, and potion board sync in GameSession.
    /// </summary>
    public sealed class HudQuestTrackerCleanAndClaimTests
    {
        private const string UiPanelManagerPath = "Game/Assets/Scripts/Presentation/UI/UIThemeAndPanelManager.cs";
        private const string BossWarningModalPath = "Game/Assets/Scripts/Presentation/UI/BossBuffWarningModalOverlay.cs";
        private const string TrackerCardPath = "Game/Assets/Scripts/Presentation/UI/HudQuestTrackerCard.cs";
        private const string TrackerModelPath = "Game/Assets/Scripts/Presentation/UI/HudQuestTrackerModel.cs";
        private const string GameSessionPath = "Game/Assets/Scripts/Backend/GameSession.cs";

        private struct ColorRgba
        {
            public float R;
            public float G;
            public float B;
            public float A;

            public ColorRgba(float r, float g, float b, float a)
            {
                R = r;
                G = g;
                B = b;
                A = a;
            }
        }

        private static string FindRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed))
                    continue;

                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Could not locate repository root from AppContext.BaseDirectory or current directory.");
            return null;
        }

        private static string ReadRepoFile(string relativePath)
        {
            string fullPath = Path.Combine(FindRepoRoot(), relativePath);
            Assert.IsTrue(File.Exists(fullPath), "Missing file: " + relativePath);
            return File.ReadAllText(fullPath);
        }

        private static string StripCStyleComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (ch == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n' && source[i] != '\r')
                        i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < len && !(source[i] == '*' && source[i + 1] == '/'))
                        i++;
                    i = i + 1 < len ? i + 2 : len;
                    sb.Append(' ');
                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                                       || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        char s = source[i];
                        sb.Append(s);
                        i++;
                        if (isVerbatim)
                        {
                            if (s == '"')
                            {
                                if (i < len && source[i] == '"')
                                {
                                    sb.Append(source[i]);
                                    i++;
                                    continue;
                                }
                                break;
                            }
                        }
                        else
                        {
                            if (s == '\\' && i < len)
                            {
                                sb.Append(source[i]);
                                i++;
                                continue;
                            }
                            if (s == '"')
                                break;
                        }
                    }
                    continue;
                }

                if (ch == '\'')
                {
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        char s = source[i];
                        sb.Append(s);
                        i++;
                        if (s == '\\' && i < len)
                        {
                            sb.Append(source[i]);
                            i++;
                            continue;
                        }
                        if (s == '\'')
                            break;
                    }
                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        private static string SliceMethodBody(string code, string signatureMarker, string label)
        {
            int sigIdx = code.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, "Method signature not found for " + label + ": " + signatureMarker);

            int braceOpen = code.IndexOf('{', sigIdx);
            Assert.Greater(braceOpen, sigIdx, "Opening brace not found for " + label);

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = braceOpen; i < code.Length; i++)
            {
                char ch = code[i];

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"')
                        {
                            if (i + 1 < code.Length && code[i + 1] == '"')
                            {
                                i++;
                                continue;
                            }
                            inString = false;
                            inVerbatim = false;
                        }
                    }
                    else
                    {
                        if (ch == '\\')
                        {
                            i++;
                            continue;
                        }
                        if (ch == '"')
                            inString = false;
                    }
                    continue;
                }

                if (inChar)
                {
                    if (ch == '\\')
                    {
                        i++;
                        continue;
                    }
                    if (ch == '\'')
                        inChar = false;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = (i >= 1 && code[i - 1] == '@')
                        || (i >= 2 && ((code[i - 2] == '@' && code[i - 1] == '$')
                                       || (code[i - 2] == '$' && code[i - 1] == '@')));
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (ch == '{')
                    depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(braceOpen, i - braceOpen + 1);
                }
            }

            Assert.Fail("Closing brace not found for " + label);
            return string.Empty;
        }

        private static bool IsDarkBlueCast(ColorRgba c)
        {
            float max = Math.Max(c.R, Math.Max(c.G, c.B));
            return max <= 0.55f && c.A > 0f && (c.B - c.R) > 0.02f;
        }

        private static void AssertNotDarkBlue(string label, ColorRgba c)
        {
            Assert.IsFalse(
                IsDarkBlueCast(c),
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} has a dark-blue cast: Color({1:0.###}f, {2:0.###}f, {3:0.###}f, {4:0.###}f) [b - r = {5:0.###}].",
                    label, c.R, c.G, c.B, c.A, c.B - c.R));
        }

        private static float ParseFloatLiteral(string token)
        {
            string cleaned = token.Trim().TrimEnd('f', 'F');
            return float.Parse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static Dictionary<string, ColorRgba> ExtractNamedColorFields(string code)
        {
            var dict = new Dictionary<string, ColorRgba>(StringComparer.Ordinal);
            var rx = new Regex(
                @"\bstatic\s+readonly\s+Color\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*new\s+Color\s*\(\s*([0-9]*\.?[0-9]+[fF]?)\s*,\s*([0-9]*\.?[0-9]+[fF]?)\s*,\s*([0-9]*\.?[0-9]+[fF]?)(?:\s*,\s*([0-9]*\.?[0-9]+[fF]?))?\s*\)",
                RegexOptions.Multiline);

            foreach (Match m in rx.Matches(code))
            {
                string name = m.Groups[1].Value;
                float r = ParseFloatLiteral(m.Groups[2].Value);
                float g = ParseFloatLiteral(m.Groups[3].Value);
                float b = ParseFloatLiteral(m.Groups[4].Value);
                float a = m.Groups[5].Success ? ParseFloatLiteral(m.Groups[5].Value) : 1f;
                dict[name] = new ColorRgba(r, g, b, a);
            }

            return dict;
        }

        private static int CheckExpressionColors(
            string label,
            string expression,
            Dictionary<string, ColorRgba> namedColors)
        {
            int checkedCount = 0;

            var inlineRx = new Regex(
                @"new\s+Color\s*\(\s*([0-9]*\.?[0-9]+[fF]?)\s*,\s*([0-9]*\.?[0-9]+[fF]?)\s*,\s*([0-9]*\.?[0-9]+[fF]?)(?:\s*,\s*([0-9]*\.?[0-9]+[fF]?))?\s*\)");
            foreach (Match m in inlineRx.Matches(expression))
            {
                float r = ParseFloatLiteral(m.Groups[1].Value);
                float g = ParseFloatLiteral(m.Groups[2].Value);
                float b = ParseFloatLiteral(m.Groups[3].Value);
                float a = m.Groups[4].Success ? ParseFloatLiteral(m.Groups[4].Value) : 1f;
                AssertNotDarkBlue(label + " inline", new ColorRgba(r, g, b, a));
                checkedCount++;
            }

            var identRx = new Regex(@"\b([A-Za-z_][A-Za-z0-9_]*)\b");
            foreach (Match m in identRx.Matches(expression))
            {
                string ident = m.Groups[1].Value;
                if (namedColors.TryGetValue(ident, out ColorRgba named))
                {
                    AssertNotDarkBlue(label + " (" + ident + ")", named);
                    checkedCount++;
                }
            }

            return checkedCount;
        }

        private static int CheckAssignmentsInScope(
            string scopeCode,
            string targetFieldPattern,
            string label,
            Dictionary<string, ColorRgba> namedColors)
        {
            var rx = new Regex(targetFieldPattern + @"\s*=\s*([^;]+);", RegexOptions.Singleline);
            int totalColorsChecked = 0;
            foreach (Match m in rx.Matches(scopeCode))
                totalColorsChecked += CheckExpressionColors(label, m.Groups[1].Value, namedColors);
            return totalColorsChecked;
        }

        private static List<string> SplitTopLevelArgs(string argsText)
        {
            var args = new List<string>();
            int parenDepth = 0;
            int braceDepth = 0;
            bool inString = false;
            int start = 0;

            for (int i = 0; i < argsText.Length; i++)
            {
                char ch = argsText[i];
                if (inString)
                {
                    if (ch == '\\')
                    {
                        i++;
                        continue;
                    }
                    if (ch == '"')
                        inString = false;
                    continue;
                }

                if (ch == '"')
                    inString = true;
                else if (ch == '(')
                    parenDepth++;
                else if (ch == ')')
                    parenDepth--;
                else if (ch == '{')
                    braceDepth++;
                else if (ch == '}')
                    braceDepth--;
                else if (ch == ',' && parenDepth == 0 && braceDepth == 0)
                {
                    args.Add(argsText.Substring(start, i - start).Trim());
                    start = i + 1;
                }
            }

            if (start < argsText.Length)
                args.Add(argsText.Substring(start).Trim());
            return args;
        }

        private static string ExtractHeaderPillButtonBgArg(string headerBody, string buttonName)
        {
            var markerRx = new Regex(@"CreateHeaderPillButton\s*\(");
            foreach (Match m in markerRx.Matches(headerBody))
            {
                int openIdx = m.Index + m.Length - 1;
                int depth = 0;
                bool inString = false;
                int closeIdx = -1;

                for (int i = openIdx; i < headerBody.Length; i++)
                {
                    char ch = headerBody[i];
                    if (inString)
                    {
                        if (ch == '\\')
                        {
                            i++;
                            continue;
                        }
                        if (ch == '"')
                            inString = false;
                        continue;
                    }

                    if (ch == '"')
                        inString = true;
                    else if (ch == '(')
                        depth++;
                    else if (ch == ')')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            closeIdx = i;
                            break;
                        }
                    }
                }

                if (closeIdx <= openIdx)
                    continue;

                string argsText = headerBody.Substring(openIdx + 1, closeIdx - openIdx - 1);
                List<string> args = SplitTopLevelArgs(argsText);
                if (args.Count > 5 && args[1].Contains("\"" + buttonName + "\""))
                    return args[5];
            }

            Assert.Fail("Could not locate CreateHeaderPillButton bgCol argument for: " + buttonName);
            return string.Empty;
        }

        [Test]
        public void UIThemeAndPanelManager_AndBossWarningModal_DoNotBlockUnderlyingHudClicks()
        {
            string panelManagerCode = StripCStyleComments(ReadRepoFile(UiPanelManagerPath));
            string ensureInitBody = SliceMethodBody(panelManagerCode, "public void EnsureInitialized()", "UIThemeAndPanelManager.EnsureInitialized");

            StringAssert.Contains(
                "_root.pickingMode = PickingMode.Ignore;",
                ensureInitBody,
                "UIThemeAndPanelManager.EnsureInitialized must set _root.pickingMode = PickingMode.Ignore; so empty screen space does not swallow clicks on uGUI HUD.");
            Assert.IsFalse(
                Regex.IsMatch(panelManagerCode, @"_root\.pickingMode\s*=\s*PickingMode\.Position\s*;"),
                "UIThemeAndPanelManager must never set _root.pickingMode = PickingMode.Position.");

            string bossModalCode = StripCStyleComments(ReadRepoFile(BossWarningModalPath));
            string buildTreeBody = SliceMethodBody(bossModalCode, "private void BuildUiTree()", "BossBuffWarningModalOverlay.BuildUiTree");

            StringAssert.Contains(
                "_root.pickingMode = PickingMode.Ignore;",
                buildTreeBody,
                "BossBuffWarningModalOverlay.BuildUiTree must set _root.pickingMode = PickingMode.Ignore; so the hidden modal root does not block clicks on uGUI HUD.");
            Assert.IsFalse(
                Regex.IsMatch(bossModalCode, @"_root\.pickingMode\s*=\s*PickingMode\.Position\s*;"),
                "BossBuffWarningModalOverlay must never set _root.pickingMode = PickingMode.Position.");
        }

        [Test]
        public void HudQuestTrackerCard_UsesCleanNeutralObsidianPalette_ZeroDarkBlueCasts()
        {
            string cardCode = StripCStyleComments(ReadRepoFile(TrackerCardPath));
            string modelCode = StripCStyleComments(ReadRepoFile(TrackerModelPath));

            Dictionary<string, ColorRgba> cardColors = ExtractNamedColorFields(cardCode);
            Dictionary<string, ColorRgba> modelColors = ExtractNamedColorFields(modelCode);

            string backdropBody = SliceMethodBody(cardCode, "private void BuildCosmicBackdrop()", "BuildCosmicBackdrop");
            string headerBody = SliceMethodBody(cardCode, "private void BuildHeaderBar()", "BuildHeaderBar");
            string scrollHintBody = SliceMethodBody(cardCode, "private void BuildScrollHintBar()", "BuildScrollHintBar");
            string toastBody = SliceMethodBody(cardCode, "private void BuildInlineToastBanner()", "BuildInlineToastBanner");
            string badgeUpdateBody = SliceMethodBody(cardCode, "private void UpdateHeaderStatusBadge(", "UpdateHeaderStatusBadge");
            string createLabelBody = SliceMethodBody(cardCode, "private Text CreateLabel(", "CreateLabel");

            Assert.Greater(
                CheckAssignmentsInScope(backdropBody, @"\bbgImg\.color", "ObsidianBackdrop", cardColors),
                0,
                "Expected at least one color assignment for ObsidianBackdrop.");
            Assert.Greater(
                CheckAssignmentsInScope(backdropBody, @"\bauraImg\.color", "TopCosmicAura", cardColors),
                0,
                "Expected at least one color assignment for TopCosmicAura.");
            Assert.Greater(
                CheckAssignmentsInScope(headerBody, @"\bbarImg\.color", "HeaderRibbonArt", cardColors),
                0,
                "Expected at least one color assignment for HeaderRibbonArt.");

            string journalBg = ExtractHeaderPillButtonBgArg(headerBody, "JournalBtn");
            Assert.Greater(
                CheckExpressionColors("JournalBtn", journalBg, cardColors),
                0,
                "Expected a color expression for JournalBtn background.");

            string collapseBg = ExtractHeaderPillButtonBgArg(headerBody, "CollapseBtn");
            Assert.Greater(
                CheckExpressionColors("CollapseBtn", collapseBg, cardColors),
                0,
                "Expected a color expression for CollapseBtn background.");

            Assert.Greater(
                CheckAssignmentsInScope(scrollHintBody, @"\bhbg\.color", "ScrollHintPill", cardColors),
                0,
                "Expected at least one color assignment for ScrollHintPill.");
            Assert.Greater(
                CheckAssignmentsInScope(toastBody, @"\bbg\.color", "InlineClaimToast", cardColors),
                0,
                "Expected at least one color assignment for InlineClaimToast.");

            Assert.IsTrue(
                modelColors.TryGetValue("ReadyCardBg", out ColorRgba readyCardBg),
                "Expected HudQuestChrome.ReadyCardBg Color declaration in HudQuestTrackerModel.cs.");
            AssertNotDarkBlue("ReadyCardBg", readyCardBg);

            int badgeChecked = CheckAssignmentsInScope(headerBody, @"\b_headerBadgeBg\.color", "_headerBadgeBg (init)", cardColors)
                + CheckAssignmentsInScope(badgeUpdateBody, @"\b_headerBadgeBg\.color", "_headerBadgeBg (update)", cardColors);
            Assert.GreaterOrEqual(badgeChecked, 2, "Expected _headerBadgeBg color assignments in BuildHeaderBar and UpdateHeaderStatusBadge.");

            Assert.Greater(
                CheckAssignmentsInScope(createLabelBody, @"\bsh\.effectColor", "Shadow", cardColors),
                0,
                "Expected at least one color assignment for label Shadow.");
        }

        [Test]
        public void HudQuestTrackerCard_PreservesRequiredContracts_AndSafeClaimFeedback()
        {
            string cardCode = StripCStyleComments(ReadRepoFile(TrackerCardPath));

            string[] requiredTokens =
            {
                "\"CRÔNICAS DE ANU\"",
                "\"JournalBtn\"",
                "\"CollapseBtn\"",
                "\"ClaimBtn\"",
                "TexChroniclesTrackerFrame",
                "TexChroniclesHeaderBar"
            };

            foreach (string token in requiredTokens)
            {
                StringAssert.Contains(
                    token,
                    cardCode,
                    "HudQuestTrackerCard.cs must preserve required contract token: " + token);
            }

            string claimHandlerBody = SliceMethodBody(cardCode, "private void HandleClaimRowClicked(", "HandleClaimRowClicked");

            Assert.IsTrue(
                Regex.IsMatch(claimHandlerBody, @"_boundSession")
                && Regex.IsMatch(claimHandlerBody, @"(?:_boundSession|session)\s*==\s*null")
                && Regex.IsMatch(claimHandlerBody, @"GameBootstrapController")
                && Regex.IsMatch(claimHandlerBody, @"\.Session"),
                "HandleClaimRowClicked must include a fallback session lookup via GameBootstrapController.Session when _boundSession is null.");

            StringAssert.Contains(
                "ShowClaimNotice(",
                claimHandlerBody,
                "HandleClaimRowClicked must invoke ShowClaimNotice to show feedback.");
            StringAssert.Contains(
                "_onClaimFeedback",
                claimHandlerBody,
                "HandleClaimRowClicked must invoke _onClaimFeedback to notify the HUD.");

            int claimedIfIdx = claimHandlerBody.IndexOf("if (claimed)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(claimedIfIdx, 0, "Expected 'if (claimed)' branch in HandleClaimRowClicked.");
            string afterClaimedIf = claimHandlerBody.Substring(claimedIfIdx);
            int elseIdx = afterClaimedIf.IndexOf("else", StringComparison.Ordinal);
            Assert.Greater(elseIdx, 0, "Expected 'else' failure feedback branch in HandleClaimRowClicked.");

            string failureBranch = afterClaimedIf.Substring(elseIdx);
            StringAssert.Contains(
                "ShowClaimNotice(",
                failureBranch,
                "HandleClaimRowClicked must display ShowClaimNotice even when claim fails.");
            StringAssert.Contains(
                "_onClaimFeedback",
                failureBranch,
                "HandleClaimRowClicked must invoke _onClaimFeedback even when claim fails.");
        }

        [Test]
        public void DailyMissionSystem_ToleratesNullEntries_WithoutThrowing()
        {
            var state = new DailyMissionBoardState();
            Assert.IsTrue(DailyMissionSystem.EnsureBoardForDay(state, 1, 7742));
            Assert.AreEqual(DailyMissionSystem.MissionsPerDay, state.TodayMissions.Count);

            DailyMissionInstance sample = state.TodayMissions[0];
            sample.CurrentCount = 0;
            sample.TargetCount = 1;
            sample.Claimed = false;

            state.TodayMissions.Insert(0, null);
            state.TodayMissions.Add(null);

            Assert.DoesNotThrow(() =>
            {
                Assert.AreEqual(0, state.ClaimedCountToday);
                Assert.IsFalse(state.IsFullChestReady);

                int newlyReady = DailyMissionSystem.NotifyProgress(state, sample.TaskType, 1);
                Assert.GreaterOrEqual(newlyReady, 1);
                Assert.IsTrue(sample.IsReadyToClaim);

                sample.Claimed = true;
                Assert.AreEqual(1, state.ClaimedCountToday);
                Assert.IsFalse(state.IsFullChestReady);

                // Count is 7 (!= MissionsPerDay), so EnsureBoardForDay heals the board back to 5 non-null entries.
                Assert.IsTrue(DailyMissionSystem.EnsureBoardForDay(state, 1, 7742));
                Assert.AreEqual(DailyMissionSystem.MissionsPerDay, state.TodayMissions.Count);

                // Count == MissionsPerDay with a null slot: all readers/notifiers still tolerate null without throwing.
                state.TodayMissions[0] = null;
                Assert.AreEqual(0, state.ClaimedCountToday);
                Assert.IsFalse(state.IsFullChestReady);
                Assert.GreaterOrEqual(DailyMissionSystem.NotifyProgress(state, state.TodayMissions[1].TaskType, 1), 0);
                Assert.IsFalse(DailyMissionSystem.EnsureBoardForDay(state, 1, 7742));
            });

            state.TodayMissions = null;
            Assert.DoesNotThrow(() =>
            {
                Assert.AreEqual(0, state.ClaimedCountToday);
                Assert.IsFalse(state.IsFullChestReady);
                Assert.AreEqual(0, DailyMissionSystem.NotifyProgress(state, DailyTaskType.DrinkOrUsePotions, 1));
                Assert.IsTrue(DailyMissionSystem.EnsureBoardForDay(state, 2, 7742));
                Assert.AreEqual(DailyMissionSystem.MissionsPerDay, state.TodayMissions.Count);
            });
        }

        [Test]
        public void GameSession_ClaimOrderingAndAutoPersist_SourceContract()
        {
            string sessionCode = StripCStyleComments(ReadRepoFile(GameSessionPath));

            string claimDailyBody = SliceMethodBody(sessionCode, "public ActionResult ClaimDailyMission(", "ClaimDailyMission");
            int dailyFlagIdx = claimDailyBody.IndexOf("m.Claimed = true;", StringComparison.Ordinal);
            int dailyAddItemIdx = claimDailyBody.IndexOf("TryAddItemOrOverflow(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(dailyFlagIdx, 0, "ClaimDailyMission must set m.Claimed = true;.");
            Assert.GreaterOrEqual(dailyAddItemIdx, 0, "ClaimDailyMission must call TryAddItemOrOverflow(.");
            Assert.Less(
                dailyFlagIdx,
                dailyAddItemIdx,
                "ClaimDailyMission must set m.Claimed = true; strictly BEFORE TryAddItemOrOverflow( to prevent re-entrancy.");
            StringAssert.Contains(
                "StringComparison.OrdinalIgnoreCase",
                claimDailyBody,
                "ClaimDailyMission must match templateId using OrdinalIgnoreCase.");
            StringAssert.Contains(
                "TryAutoPersistActiveCampaignSlot();",
                claimDailyBody,
                "ClaimDailyMission must call TryAutoPersistActiveCampaignSlot();.");

            string claimSideBody = SliceMethodBody(sessionCode, "public ActionResult ClaimSideQuest(", "ClaimSideQuest");
            int sideFlagIdx = claimSideBody.IndexOf("Completed = true", StringComparison.Ordinal);
            int sideAddItemIdx = claimSideBody.IndexOf("TryAddItemOrOverflow(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(sideFlagIdx, 0, "ClaimSideQuest must set Completed = true.");
            Assert.GreaterOrEqual(sideAddItemIdx, 0, "ClaimSideQuest must call TryAddItemOrOverflow(.");
            Assert.Less(
                sideFlagIdx,
                sideAddItemIdx,
                "ClaimSideQuest must flip Completed = true strictly BEFORE TryAddItemOrOverflow( to prevent re-entrancy.");

            string useMedBody = SliceMethodBody(sessionCode, "public ActionResult UseMedicalItem(", "UseMedicalItem");
            StringAssert.Contains(
                "EnsureDailyBoardUpToDate();",
                useMedBody,
                "UseMedicalItem must call EnsureDailyBoardUpToDate(); before recording potion progress.");

            string drinkBuffBody = SliceMethodBody(sessionCode, "public ActionResult DrinkBuffPotion(", "DrinkBuffPotion");
            StringAssert.Contains(
                "EnsureDailyBoardUpToDate();",
                drinkBuffBody,
                "DrinkBuffPotion must call EnsureDailyBoardUpToDate(); before recording potion progress.");
        }
    }
}
