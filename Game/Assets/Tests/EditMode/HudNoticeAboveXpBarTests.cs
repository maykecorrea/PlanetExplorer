using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class HudNoticeAboveXpBarTests
    {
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
            return Regex.Replace(
                source,
                @"//[^\r\n]*|/\*[\s\S]*?\*/",
                string.Empty);
        }

        private static string SliceBetween(string source, string startMarker, string endMarker, string label)
        {
            int start = source.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "Start marker not found for " + label + ": " + startMarker);
            int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
            Assert.Greater(end, start, "End marker not found for " + label + ": " + endMarker);
            return source.Substring(start, end - start);
        }

        private static string ExtractCssBlock(string cssNoComments, string selector)
        {
            string pattern = Regex.Escape(selector) + @"\s*\{([^}]*)\}";
            Match match = Regex.Match(cssNoComments, pattern, RegexOptions.Singleline);
            Assert.IsTrue(match.Success, "CSS block not found for selector: " + selector);
            return match.Groups[1].Value;
        }

        [Test]
        public void AnchorBottomY_IsStrictlyAboveBottomLeftXpBar()
        {
            float expected = HudNoticeLayoutRules.ExpBarBottomMargin
                + HudNoticeLayoutRules.ExpBarTotalHeight
                + HudNoticeLayoutRules.GapAboveExpBar;

            Assert.AreEqual(expected, HudNoticeLayoutRules.AnchorBottomY, 0.001f);
            Assert.AreEqual(98f, HudNoticeLayoutRules.AnchorBottomY, 0.001f);
            Assert.Greater(
                HudNoticeLayoutRules.AnchorBottomY,
                HudNoticeLayoutRules.ExpBarBottomMargin + HudNoticeLayoutRules.ExpBarTotalHeight);
            Assert.AreEqual(18f, HudNoticeLayoutRules.BottomLeftMarginX, 0.001f);
            Assert.AreEqual(16f, HudNoticeLayoutRules.ExpBarBottomMargin, 0.001f);
            Assert.AreEqual(72f, HudNoticeLayoutRules.ExpBarTotalHeight, 0.001f);
            Assert.AreEqual(10f, HudNoticeLayoutRules.GapAboveExpBar, 0.001f);
        }

        [Test]
        public void IsBorderlessTranslucentBackdrop_AcceptsObsidianTranslucent_RejectsOpaqueBlueOrInvisible()
        {
            Assert.IsTrue(HudNoticeLayoutRules.IsBorderlessTranslucentBackdrop(8, 8, 9, 0.36f));
            Assert.IsTrue(HudNoticeLayoutRules.IsBorderlessTranslucentBackdrop(
                HudNoticeLayoutRules.BackdropR,
                HudNoticeLayoutRules.BackdropG,
                HudNoticeLayoutRules.BackdropB,
                HudNoticeLayoutRules.TranslucentBackdropAlpha));

            Assert.IsFalse(HudNoticeLayoutRules.IsBorderlessTranslucentBackdrop(8, 8, 9, 0.95f));
            Assert.IsFalse(HudNoticeLayoutRules.IsBorderlessTranslucentBackdrop(8, 12, 24, 0.36f));
            Assert.IsFalse(HudNoticeLayoutRules.IsBorderlessTranslucentBackdrop(8, 8, 9, 0.05f));
            Assert.IsFalse(HudNoticeLayoutRules.IsBorderlessTranslucentBackdrop(40, 40, 40, 0.36f));
        }

        [Test]
        public void ComputeNoticeWidth_ClampsToExpectedRange_AndHandlesNonPositiveFallback()
        {
            Assert.AreEqual(320f, HudNoticeLayoutRules.MinNoticeWidth, 0.001f);
            Assert.AreEqual(540f, HudNoticeLayoutRules.MaxNoticeWidth, 0.001f);

            Assert.AreEqual(HudNoticeLayoutRules.MaxNoticeWidth, HudNoticeLayoutRules.ComputeNoticeWidth(0f), 0.001f);
            Assert.AreEqual(HudNoticeLayoutRules.MaxNoticeWidth, HudNoticeLayoutRules.ComputeNoticeWidth(-150f), 0.001f);
            Assert.AreEqual(HudNoticeLayoutRules.MaxNoticeWidth, HudNoticeLayoutRules.ComputeNoticeWidth(1f), 0.001f);
            Assert.AreEqual(HudNoticeLayoutRules.MinNoticeWidth, HudNoticeLayoutRules.ComputeNoticeWidth(120f), 0.001f);
            Assert.AreEqual(430f, HudNoticeLayoutRules.ComputeNoticeWidth(430f), 0.001f);
            Assert.AreEqual(HudNoticeLayoutRules.MaxNoticeWidth, HudNoticeLayoutRules.ComputeNoticeWidth(920f), 0.001f);
        }

        [Test]
        public void KharDunToastBuilder_UsesBorderlessBottomLeftStripAboveXpBar()
        {
            string raw = ReadRepoFile("Game/Assets/Scripts/Presentation/KharDunSceneRuntimeController.cs");
            string builderCode = StripCStyleComments(
                SliceBetween(raw, "new GameObject(\"ToastText\"", "toastGo.SetActive(false);", "KharDun toast builder"));
            string lifecycleCode = StripCStyleComments(
                SliceBetween(raw, "private void ShowToast(string msg)", "private static Text CreateHudText", "KharDun toast lifecycle"));
            string combined = builderCode + "\n" + lifecycleCode;

            StringAssert.DoesNotContain("GlobalCosmicChatTheme.ApplyToUguiBox", builderCode);
            StringAssert.DoesNotContain("ApplyTopCenterSafeArea", builderCode);
            StringAssert.DoesNotContain("ApplyTopCenterSafeArea", lifecycleCode);
            StringAssert.DoesNotContain("Truncate", builderCode);
            StringAssert.DoesNotContain("Truncate", lifecycleCode);

            StringAssert.Contains("HudNoticeLayoutRules.BottomLeftMarginX", combined);
            StringAssert.Contains("HudNoticeLayoutRules.AnchorBottomY", combined);
            StringAssert.Contains("HudNoticeLayoutRules.TranslucentBackdropAlpha", combined);
            StringAssert.Contains("new Vector2(0f, 0f)", combined);
            StringAssert.Contains("Shadow", combined);
        }

        [Test]
        public void CosmicMiniToastModalUss_IsBottomLeftBorderlessTranslucent_AndBalanced()
        {
            string raw = ReadRepoFile("Game/Assets/Resources/UI/CosmicMiniToastModal.uss");
            string css = StripCStyleComments(raw);

            int depth = 0;
            int openCount = 0;
            for (int i = 0; i < css.Length; i++)
            {
                char ch = css[i];
                if (ch == '{')
                {
                    depth++;
                    openCount++;
                }
                else if (ch == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, "Unbalanced closing brace in CosmicMiniToastModal.uss.");
                }
            }
            Assert.Greater(openCount, 0, "Expected CSS rule blocks in CosmicMiniToastModal.uss.");
            Assert.AreEqual(0, depth, "Unbalanced braces in CosmicMiniToastModal.uss.");

            StringAssert.Contains("#CosmicMiniToastHost .cmt-card", css);
            StringAssert.Contains("Label.cmt-title", css);
            StringAssert.Contains("Label.cmt-chip", css);
            StringAssert.Contains(".cmt-life-fill", css);

            string hostBlock = ExtractCssBlock(css, "#CosmicMiniToastHost");
            Assert.IsTrue(
                Regex.IsMatch(hostBlock, @"(?<![A-Za-z0-9_-])bottom\s*:\s*98px\s*;"),
                "#CosmicMiniToastHost must anchor at bottom: 98px above the XP bar.");
            Assert.IsTrue(
                Regex.IsMatch(hostBlock, @"(?<![A-Za-z0-9_-])left\s*:\s*18px\s*;"),
                "#CosmicMiniToastHost must anchor at left: 18px.");

            string cardBlock = ExtractCssBlock(css, "#CosmicMiniToastHost .cmt-card");
            Assert.IsTrue(
                Regex.IsMatch(cardBlock, @"(?<![A-Za-z0-9_-])border-width\s*:\s*0(?:px)?\s*;"),
                "#CosmicMiniToastHost .cmt-card must be borderless (border-width: 0px).");
            Assert.IsTrue(
                Regex.IsMatch(cardBlock, @"background-color\s*:\s*rgba\(\s*8\s*,\s*8\s*,\s*9\s*,\s*0\.36\s*\)\s*;"),
                "#CosmicMiniToastHost .cmt-card must use translucent obsidian rgba(8, 8, 9, 0.36).");

            MatchCollection bgMatches = Regex.Matches(
                css,
                @"(?<![A-Za-z0-9_-])background-color\s*:\s*([^;!}]+)",
                RegexOptions.IgnoreCase);
            Assert.Greater(bgMatches.Count, 0, "Expected background-color declarations in CosmicMiniToastModal.uss.");

            foreach (Match bg in bgMatches)
            {
                string val = bg.Groups[1].Value.Trim();
                Match rgba = Regex.Match(
                    val,
                    @"^rgba\(\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)\s*\)$",
                    RegexOptions.IgnoreCase);
                if (rgba.Success)
                {
                    float r = float.Parse(rgba.Groups[1].Value, CultureInfo.InvariantCulture);
                    float g = float.Parse(rgba.Groups[2].Value, CultureInfo.InvariantCulture);
                    float b = float.Parse(rgba.Groups[3].Value, CultureInfo.InvariantCulture);
                    float a = float.Parse(rgba.Groups[4].Value, CultureInfo.InvariantCulture);
                    float max = Math.Max(r, Math.Max(g, b));
                    Assert.IsFalse(
                        max <= 130f && a > 0f && (b - r) > 3f,
                        "Dark-blue background-color forbidden in CosmicMiniToastModal.uss: " + val);
                    continue;
                }

                Match hex = Regex.Match(val, @"^#([0-9a-fA-F]{6})([0-9a-fA-F]{2})?$");
                if (hex.Success)
                {
                    int r = int.Parse(hex.Groups[1].Value.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int g = int.Parse(hex.Groups[1].Value.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int b = int.Parse(hex.Groups[1].Value.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int max = Math.Max(r, Math.Max(g, b));
                    Assert.IsFalse(
                        max <= 130 && (b - r) > 3,
                        "Dark-blue background-color forbidden in CosmicMiniToastModal.uss: " + val);
                }
            }
        }

        [Test]
        public void CombatFloatingFeedbackController_SkipsSolidTextBackdrop_AndPreservesMiniToastMarkers()
        {
            string source = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/CombatFloatingFeedbackController.cs");

            StringAssert.Contains("SolidTextBackdrop.SkipClass", source);
            StringAssert.Contains("CosmicMiniToastHost", source);
            StringAssert.Contains("CosmicNotificationToastModel.Parse", source);
            StringAssert.Contains("CosmicMiniToastChromeElement", source);
            StringAssert.Contains("PickingMode.Ignore", source);
        }
    }
}
