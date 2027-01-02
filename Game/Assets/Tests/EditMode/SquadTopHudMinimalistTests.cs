using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode tests validating the minimalist Conquest/RTS top HUD rules,
    /// vertical space savings and zero-overlap layout across 9 resolutions, and
    /// structural source guards for SquadHud.cs and SquadBattleController.cs.
    /// Zero engine or editor assembly references.
    /// </summary>
    public sealed class SquadTopHudMinimalistTests
    {
        private const float LegacyTopBarWidth = 1716f;
        private const float LegacyTerraNovaEnemyBarTop = 92f;
        private const float MinReclaimedTopBattlefieldPx = 36f;

        private static readonly (float w, float h)[] TargetResolutions =
        {
            (1024f, 768f),
            (1280f, 720f),
            (1280f, 1024f),
            (1920f, 1080f),
            (2560f, 1080f),
            (2560f, 1440f),
            (3440f, 1440f),
            (3840f, 2160f),
            (5120f, 1440f)
        };

        private static readonly int[] RelayCounts = { 0, 1, 2, 3, 4 };
        private static readonly int[] HeroCounts = { 0, 1, 3, 5 };

        private static readonly Regex MetaGuidRegex = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex StandaloneTruncateRegex = new Regex(
            @"\bTruncate\b",
            RegexOptions.Compiled);

        private static string FindRepoRoot()
        {
            string[] seeds =
            {
                AppContext.BaseDirectory,
                Directory.GetCurrentDirectory()
            };

            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed))
                    continue;

                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "Assets", "Scripts", "Core", "SquadBattle", "SquadTopHudRules.cs")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Could not locate repository root from AppContext.BaseDirectory or current directory.");
            return string.Empty;
        }

        private static string ReadRepoFile(params string[] relativeParts)
        {
            string fullPath = Path.Combine(new[] { FindRepoRoot() }.Concat(relativeParts).ToArray());
            Assert.IsTrue(File.Exists(fullPath), "Expected file to exist: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string StripCSharpCommentsPreserveStrings(string source)
        {
            var sb = new StringBuilder(source.Length);
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n')
                    {
                        inLineComment = false;
                        sb.Append(c);
                    }
                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (c == '\n')
                    {
                        sb.Append(c);
                    }
                    continue;
                }

                if (inVerbatimString)
                {
                    sb.Append(c);
                    if (c == '"')
                    {
                        if (next == '"')
                        {
                            sb.Append(next);
                            i++;
                        }
                        else
                        {
                            inVerbatimString = false;
                        }
                    }
                    continue;
                }

                if (inString)
                {
                    sb.Append(c);
                    if (c == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (inChar)
                {
                    sb.Append(c);
                    if (c == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    inVerbatimString = true;
                    sb.Append(c);
                    sb.Append(next);
                    i++;
                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                    sb.Append(c);
                    continue;
                }

                if (c == '\'')
                {
                    inChar = true;
                    sb.Append(c);
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static string ExtractStatementOrBraceBlockAfterCondition(string code, int afterParenIndex)
        {
            int pos = afterParenIndex;
            while (pos < code.Length && char.IsWhiteSpace(code[pos]))
                pos++;

            if (pos >= code.Length)
                return string.Empty;

            if (code[pos] == '{')
            {
                int depth = 0;
                bool inString = false;
                bool inChar = false;
                for (int i = pos; i < code.Length; i++)
                {
                    char c = code[i];
                    if (inString)
                    {
                        if (c == '\\') { i++; continue; }
                        if (c == '"') inString = false;
                        continue;
                    }
                    if (inChar)
                    {
                        if (c == '\\') { i++; continue; }
                        if (c == '\'') inChar = false;
                        continue;
                    }
                    if (c == '"') { inString = true; continue; }
                    if (c == '\'') { inChar = true; continue; }
                    if (c == '{') depth++;
                    else if (c == '}')
                    {
                        depth--;
                        if (depth == 0)
                            return code.Substring(pos, i - pos + 1);
                    }
                }
                return string.Empty;
            }

            bool inStr = false;
            bool inCh = false;
            for (int i = pos; i < code.Length; i++)
            {
                char c = code[i];
                if (inStr)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inStr = false;
                    continue;
                }
                if (inCh)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inCh = false;
                    continue;
                }
                if (c == '"') { inStr = true; continue; }
                if (c == '\'') { inCh = true; continue; }
                if (c == ';')
                    return code.Substring(pos, i - pos + 1);
            }

            return string.Empty;
        }

        private static (string Name, HudRect Rect)[] CollectAll11Rects(SquadHudLayoutResult r)
        {
            return new[]
            {
                ("TopBar", r.TopBar),
                ("TacticalBar", r.TacticalBar),
                ("MinimapIsland", r.MinimapIsland),
                ("SelectionIsland", r.SelectionIsland),
                ("CommandIsland", r.CommandIsland),
                ("HeroStrip", r.HeroStrip),
                ("GlobalQueue", r.GlobalQueue),
                ("TerraNovaDock", r.TerraNovaDock),
                ("TerraNovaBuildStrip", r.TerraNovaBuildStrip),
                ("TerraNovaEnemyBar", r.TerraNovaEnemyBar),
                ("CenterHint", r.CenterHint)
            };
        }

        // ---------------------------------------------------------------------
        // 1. SquadTopHudRules unit tests
        // ---------------------------------------------------------------------

        [Test]
        public void SquadTopHudRules_ClutterFlagsDisabledAndCoreBoundsValid()
        {
            Assert.IsFalse(SquadTopHudRules.ShowTacticalBar, "ShowTacticalBar must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowSubRatesInTopBar, "ShowSubRatesInTopBar must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowUpkeepBadge, "ShowUpkeepBadge must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowClockInTopBar, "ShowClockInTopBar must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowManualWaveBadge, "ShowManualWaveBadge must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowZeroIdleWorkers, "ShowZeroIdleWorkers must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowSelectArmyButton, "ShowSelectArmyButton must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowPauseButton, "ShowPauseButton must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowMusicVolumeButton, "ShowMusicVolumeButton must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowPopCapWarnChip, "ShowPopCapWarnChip must be false.");
            Assert.IsFalse(SquadTopHudRules.ShowStartupShortcutsAlert, "ShowStartupShortcutsAlert must be false.");

            Assert.AreEqual(2, SquadTopHudRules.MaxVisibleAlerts, "MaxVisibleAlerts must equal 2.");
            Assert.GreaterOrEqual(SquadTopHudRules.CenterHintAutoFadeSeconds, 2f);
            Assert.LessOrEqual(SquadTopHudRules.CenterHintAutoFadeSeconds, 5f);
            Assert.Greater(SquadTopHudRules.TopBarMaxWidth, 0f);
            Assert.LessOrEqual(SquadTopHudRules.TopBarMaxWidth, 820f);
            Assert.Greater(SquadTopHudRules.TopBarHeight, 0f);
            Assert.LessOrEqual(SquadTopHudRules.TopBarHeight, 44f);
        }

        [Test]
        public void SquadTopHudRules_ShouldShowWaveBadge_OnlyWhenAutoWavesEnabled()
        {
            Assert.IsFalse(SquadTopHudRules.ShouldShowWaveBadge(false, 0, 0f));
            Assert.IsFalse(SquadTopHudRules.ShouldShowWaveBadge(false, 1, 45f));
            Assert.IsFalse(SquadTopHudRules.ShouldShowWaveBadge(false, 5, 12.5f));

            Assert.IsTrue(SquadTopHudRules.ShouldShowWaveBadge(true, 1, 30f));
            Assert.IsTrue(SquadTopHudRules.ShouldShowWaveBadge(true, 2, 0f));
            Assert.IsTrue(SquadTopHudRules.ShouldShowWaveBadge(true, 10, 5.2f));
        }

        [Test]
        public void SquadTopHudRules_ShouldShowIdleWorkersChip_OnlyWhenCountPositive()
        {
            Assert.IsFalse(SquadTopHudRules.ShouldShowIdleWorkersChip(0));
            Assert.IsFalse(SquadTopHudRules.ShouldShowIdleWorkersChip(-1));
            Assert.IsFalse(SquadTopHudRules.ShouldShowIdleWorkersChip(-42));

            Assert.IsTrue(SquadTopHudRules.ShouldShowIdleWorkersChip(1));
            Assert.IsTrue(SquadTopHudRules.ShouldShowIdleWorkersChip(2));
            Assert.IsTrue(SquadTopHudRules.ShouldShowIdleWorkersChip(25));
        }

        [Test]
        public void SquadTopHudRules_ComputeTopBarContentWidth_CompactMonotonicAndCapped()
        {
            float baseW = SquadTopHudRules.ComputeTopBarContentWidth(false, false);
            float idleOnlyW = SquadTopHudRules.ComputeTopBarContentWidth(false, true);
            float waveOnlyW = SquadTopHudRules.ComputeTopBarContentWidth(true, false);
            float bothW = SquadTopHudRules.ComputeTopBarContentWidth(true, true);

            Assert.Greater(baseW, 0f);
            Assert.Less(baseW, 650f, "Base minimalist TopBar width must be < 650px.");
            Assert.Greater(
                1f - (baseW / LegacyTopBarWidth),
                0.60f,
                "Base minimalist TopBar must be >60% narrower than legacy 1716px.");

            Assert.Greater(idleOnlyW, baseW, "Width must grow when idle-worker chip is shown.");
            Assert.Greater(waveOnlyW, baseW, "Width must grow when wave badge is shown.");
            Assert.Greater(bothW, idleOnlyW, "Width with both chips must exceed idle-only width.");
            Assert.Greater(bothW, waveOnlyW, "Width with both chips must exceed wave-only width.");

            Assert.LessOrEqual(baseW, SquadTopHudRules.TopBarMaxWidth);
            Assert.LessOrEqual(idleOnlyW, SquadTopHudRules.TopBarMaxWidth);
            Assert.LessOrEqual(waveOnlyW, SquadTopHudRules.TopBarMaxWidth);
            Assert.LessOrEqual(bothW, SquadTopHudRules.TopBarMaxWidth);
        }

        [Test]
        public void SquadTopHudRules_ComputeAlertStackTopY_ShiftsCleanlyWithoutOverlap()
        {
            float[] bases = { 54f, 98f };
            foreach (float baseY in bases)
            {
                float none = SquadTopHudRules.ComputeAlertStackTopY(baseY, false, false);
                float hazardOnly = SquadTopHudRules.ComputeAlertStackTopY(baseY, true, false);
                float hintOnly = SquadTopHudRules.ComputeAlertStackTopY(baseY, false, true);
                float both = SquadTopHudRules.ComputeAlertStackTopY(baseY, true, true);

                Assert.AreEqual(baseY, none, 0.001f, "No active hazard/hint should preserve baseY.");
                Assert.Greater(hazardOnly, none, "Active hazard banner must shift alerts downward.");
                Assert.Greater(hintOnly, none, "Active center hint pill must shift alerts downward.");
                Assert.Greater(both, hazardOnly, "Both hazard and hint must shift past hazard-only.");
                Assert.Greater(both, hintOnly, "Both hazard and hint must shift past hint-only.");
                Assert.GreaterOrEqual(
                    both - none,
                    (hazardOnly - none) + (hintOnly - none) - 0.01f,
                    "Combined shift must reserve room for both hazard banner and center hint.");
            }
        }

        // ---------------------------------------------------------------------
        // 2. SquadHudLayoutMetrics tests across all 9 target resolutions
        // ---------------------------------------------------------------------

        [Test]
        public void SquadHudLayoutMetrics_All9Resolutions_TacticalBarEmptyCompactTopBarAndReclaimedEnemyBar()
        {
            Assert.AreEqual(SquadTopHudRules.TopBarMaxWidth, SquadHudLayoutMetrics.TopBarMaxWidth, 0.001f);
            Assert.AreEqual(SquadTopHudRules.TopBarHeight, SquadHudLayoutMetrics.TopBarHeight, 0.001f);

            foreach ((float sw, float sh) in TargetResolutions)
            {
                HudCanvasSize canvas = SquadHudLayoutMetrics.ComputeCanvasSize(sw, sh);
                foreach (int relays in RelayCounts)
                {
                    SquadHudLayoutResult normal = SquadHudLayoutMetrics.Compute(
                        canvas.Width, canvas.Height, relays, 5, true, false, false);
                    SquadHudLayoutResult terraNova = SquadHudLayoutMetrics.Compute(
                        canvas.Width, canvas.Height, relays, 5, true, true, true);

                    string ctx = $"{sw}x{sh} relays={relays} (canvas {canvas.Width:0.#}x{canvas.Height:0.#})";

                    Assert.IsTrue(normal.TacticalBar.IsEmpty, ctx + " normal: TacticalBar must be empty.");
                    Assert.IsTrue(terraNova.TacticalBar.IsEmpty, ctx + " terraNova: TacticalBar must be empty.");

                    Assert.IsFalse(normal.TopBar.IsEmpty, ctx + ": TopBar must not be empty.");
                    Assert.LessOrEqual(normal.TopBar.Width, 820.05f, ctx + ": TopBar width must be <= 820.05.");
                    Assert.LessOrEqual(normal.TopBar.Bottom, 48.05f, ctx + ": TopBar bottom must be <= 48.05.");
                    Assert.LessOrEqual(terraNova.TopBar.Width, 820.05f, ctx + " terraNova: TopBar width must be <= 820.05.");
                    Assert.LessOrEqual(terraNova.TopBar.Bottom, 48.05f, ctx + " terraNova: TopBar bottom must be <= 48.05.");

                    Assert.IsTrue(normal.TerraNovaEnemyBar.IsEmpty, ctx + " normal: TerraNovaEnemyBar must be empty.");
                    Assert.IsFalse(terraNova.TerraNovaEnemyBar.IsEmpty, ctx + " terraNova: TerraNovaEnemyBar must be visible.");
                    Assert.Less(terraNova.TerraNovaEnemyBar.Top, 70f, ctx + ": TerraNovaEnemyBar.Top must be < 70f.");
                    Assert.GreaterOrEqual(
                        LegacyTerraNovaEnemyBarTop - terraNova.TerraNovaEnemyBar.Top,
                        MinReclaimedTopBattlefieldPx,
                        ctx + ": Must reclaim >= 36px of top battlefield vs legacy y=92.");
                }
            }
        }

        [Test]
        public void SquadHudLayoutMetrics_All9Resolutions_ZeroOverlapsAcrossAll11Rects()
        {
            foreach ((float sw, float sh) in TargetResolutions)
            {
                HudCanvasSize canvas = SquadHudLayoutMetrics.ComputeCanvasSize(sw, sh);
                foreach (int relays in RelayCounts)
                {
                    foreach (int heroes in HeroCounts)
                    {
                        foreach (bool hasQueue in new[] { false, true })
                        {
                            foreach (bool isTerraNova in new[] { false, true })
                            {
                                foreach (bool isBuildOpen in new[] { false, true })
                                {
                                    SquadHudLayoutResult result = SquadHudLayoutMetrics.Compute(
                                        canvas.Width, canvas.Height, relays, heroes, hasQueue, isTerraNova, isBuildOpen);
                                    var rects = CollectAll11Rects(result);
                                    Assert.AreEqual(11, rects.Length, "Expected exactly 11 layout rects.");

                                    string ctx = $"{sw}x{sh} r={relays} h={heroes} q={hasQueue} tn={isTerraNova} b={isBuildOpen}";

                                    for (int i = 0; i < rects.Length; i++)
                                    {
                                        Assert.IsTrue(
                                            rects[i].Rect.IsInsideCanvas(canvas.Width, canvas.Height, 0.05f),
                                            $"{ctx}: {rects[i].Name} {rects[i].Rect} out of canvas {canvas.Width:0.#}x{canvas.Height:0.#}.");
                                    }

                                    for (int i = 0; i < rects.Length; i++)
                                    {
                                        for (int j = i + 1; j < rects.Length; j++)
                                        {
                                            Assert.IsFalse(
                                                SquadHudLayoutMetrics.Overlaps(rects[i].Rect, rects[j].Rect, 0.05f),
                                                $"{ctx}: Overlap between {rects[i].Name} {rects[i].Rect} and {rects[j].Name} {rects[j].Rect}.");
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        // ---------------------------------------------------------------------
        // 3. Structural source guards
        // ---------------------------------------------------------------------

        [Test]
        public void SquadTopHudRules_SourceAndMetaExistWithValidGuid()
        {
            string repo = FindRepoRoot();
            string csPath = Path.Combine(repo, "Game", "Assets", "Scripts", "Core", "SquadBattle", "SquadTopHudRules.cs");
            string metaPath = csPath + ".meta";

            Assert.IsTrue(File.Exists(csPath), "SquadTopHudRules.cs must exist.");
            Assert.IsTrue(File.Exists(metaPath), "SquadTopHudRules.cs.meta must exist.");
            Assert.IsTrue(MetaGuidRegex.IsMatch(File.ReadAllText(metaPath, Encoding.UTF8)),
                "SquadTopHudRules.cs.meta missing valid 32-hex lowercase GUID.");
        }

        [Test]
        public void SquadHud_SourceGuards_ReferencesMinimalistRulesAndZeroTruncate()
        {
            string source = ReadRepoFile("Game", "Assets", "Scripts", "Presentation", "SquadBattle", "SquadHud.cs");
            string codeOnly = StripCSharpCommentsPreserveStrings(source);

            string[] requiredSymbols =
            {
                "SquadTopHudRules",
                "ShowTacticalBar",
                "ShowPopCapWarnChip",
                "ShouldShowWaveBadge",
                "ShouldShowIdleWorkersChip",
                "ComputeTopBarContentWidth",
                "CenterHintAutoFadeSeconds",
                "MaxVisibleAlerts",
                "ComputeAlertStackTopY"
            };

            foreach (string symbol in requiredSymbols)
            {
                StringAssert.Contains(symbol, codeOnly, "SquadHud.cs must reference " + symbol + ".");
            }

            Assert.IsFalse(
                StandaloneTruncateRegex.IsMatch(codeOnly),
                "SquadHud.cs must have zero Truncate usage.");
        }

        [Test]
        public void SquadBattleController_GatesShortcutsBannerBehindSquadTopHudRules()
        {
            string source = ReadRepoFile("Game", "Assets", "Scripts", "Presentation", "SquadBattle", "SquadBattleController.cs");
            string codeOnly = StripCSharpCommentsPreserveStrings(source);

            int bannerIdx = codeOnly.IndexOf("\"ctrl.shortcuts_banner\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(bannerIdx, 0, "ctrl.shortcuts_banner call must remain present in SquadBattleController.cs.");

            MatchCollection gates = Regex.Matches(
                codeOnly,
                @"if\s*\(\s*SquadTopHudRules\.ShowStartupShortcutsAlert\s*\)");
            Assert.GreaterOrEqual(
                gates.Count,
                1,
                "SquadBattleController.cs must gate ctrl.shortcuts_banner behind if (SquadTopHudRules.ShowStartupShortcutsAlert).");

            bool guarded = false;
            foreach (Match m in gates)
            {
                int afterParen = m.Index + m.Length;
                string body = ExtractStatementOrBraceBlockAfterCondition(codeOnly, afterParen);
                if (body.Contains("\"ctrl.shortcuts_banner\""))
                {
                    guarded = true;
                    break;
                }
            }

            Assert.IsTrue(
                guarded,
                "ctrl.shortcuts_banner PushAlert must be inside the body of if (SquadTopHudRules.ShowStartupShortcutsAlert).");
        }
    }
}
