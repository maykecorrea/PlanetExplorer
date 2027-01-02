using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class XpGainPopupTests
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

        private static void AssertNoForbiddenUnicodeCodePoints(string text, string label)
        {
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                Assert.IsFalse(
                    IsForbiddenIconCodePoint(cp),
                    label + " contains forbidden icon code point U+" + cp.ToString("X4", CultureInfo.InvariantCulture));
            }
        }

        private static void AssertNoForbiddenUnicodeInCSharpStringLiterals(string source, string label)
        {
            var escapeRx = new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})");
            string[] lines = source.Split('\n');
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                    continue;

                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (i + 1 < len && line[i] == '/' && line[i + 1] == '/')
                        break;
                    if (line[i] == '\'')
                    {
                        i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                        continue;
                    }
                    if (line[i] == '"')
                    {
                        bool isVerbatim = (i >= 1 && line[i - 1] == '@')
                            || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                        int j = i + 1;
                        while (j < len)
                        {
                            if (isVerbatim)
                            {
                                if (j + 1 < len && line[j] == '"' && line[j + 1] == '"') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            else
                            {
                                if (line[j] == '\\') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            j++;
                        }

                        string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : string.Empty;
                        AssertNoForbiddenUnicodeCodePoints(body, label + ":" + (lineIdx + 1));

                        if (!isVerbatim)
                        {
                            foreach (Match m in escapeRx.Matches(body))
                            {
                                string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                                int cp = Convert.ToInt32(hex, 16);
                                Assert.IsFalse(
                                    IsForbiddenIconCodePoint(cp),
                                    label + ":" + (lineIdx + 1) + " contains forbidden escaped icon U+" + cp.ToString("X4", CultureInfo.InvariantCulture));
                            }
                        }

                        i = j;
                        continue;
                    }
                    i++;
                }
            }
        }

        private static void AssertPureAscii(string text, string label)
        {
            for (int i = 0; i < text.Length; i++)
            {
                Assert.LessOrEqual(
                    text[i],
                    (char)0x7F,
                    label + " must be pure ASCII, found char code 0x" + ((int)text[i]).ToString("X4", CultureInfo.InvariantCulture));
            }
        }

        [Test]
        public void TryAccumulate_IgnoresNonPositiveXp_AndStacksRapidKills()
        {
            var state = default(XpGainPopupRules.AccumulatorState);

            Assert.IsFalse(XpGainPopupRules.TryAccumulate(ref state, 0, 25, false, out bool isFreshZero));
            Assert.IsFalse(isFreshZero);
            Assert.IsFalse(state.IsActive);
            Assert.AreEqual(0, state.TotalXp);
            Assert.AreEqual(0, state.KillCount);

            Assert.IsFalse(XpGainPopupRules.TryAccumulate(ref state, -40, 10, true, out bool isFreshNeg));
            Assert.IsFalse(isFreshNeg);
            Assert.IsFalse(state.IsActive);
            Assert.AreEqual(0, state.TotalXp);

            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref state, 145, 40, false, out bool isFresh1));
            Assert.IsTrue(isFresh1);
            Assert.IsTrue(state.IsActive);
            Assert.AreEqual(145, state.TotalXp);
            Assert.AreEqual(40, state.TotalJp);
            Assert.AreEqual(1, state.KillCount);
            Assert.IsFalse(state.LeveledUp);
            Assert.AreEqual(0f, state.Age, 0.0001f);
            Assert.AreEqual(0f, state.PulseAge, 0.0001f);
            Assert.AreEqual(XpGainPopupRules.DefaultDuration, state.Duration, 0.0001f);

            state.Age = 0.50f;
            state.PulseAge = 0.50f;
            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref state, 120, -10, false, out bool isFresh2));
            Assert.IsFalse(isFresh2);
            Assert.AreEqual(265, state.TotalXp);
            Assert.AreEqual(40, state.TotalJp);
            Assert.AreEqual(2, state.KillCount);
            Assert.IsFalse(state.LeveledUp);
            Assert.AreEqual(0.26f, state.Age, 0.0001f);
            Assert.AreEqual(0f, state.PulseAge, 0.0001f);
            Assert.AreEqual(XpGainPopupRules.DefaultDuration, state.Duration, 0.0001f);

            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref state, 170, 80, true, out bool isFresh3));
            Assert.IsFalse(isFresh3);
            Assert.AreEqual(435, state.TotalXp);
            Assert.AreEqual(120, state.TotalJp);
            Assert.AreEqual(3, state.KillCount);
            Assert.IsTrue(state.LeveledUp);
            Assert.AreEqual(0.26f, state.Age, 0.0001f);
            Assert.AreEqual(0f, state.PulseAge, 0.0001f);
            Assert.AreEqual(
                Math.Min(XpGainPopupRules.MaxTotalHold, XpGainPopupRules.DefaultDuration + XpGainPopupRules.LevelUpBonusDuration),
                state.Duration,
                0.0001f);

            // Saturation guard against integer overflow on extreme XP/JP accumulation.
            var overflowState = default(XpGainPopupRules.AccumulatorState);
            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref overflowState, int.MaxValue - 5, int.MaxValue - 3, false, out _));
            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref overflowState, 100, 100, false, out bool overflowFresh));
            Assert.IsFalse(overflowFresh);
            Assert.AreEqual(int.MaxValue, overflowState.TotalXp);
            Assert.AreEqual(int.MaxValue, overflowState.TotalJp);
        }

        [Test]
        public void TryAccumulate_StartsFreshAfterWindowOrExpiry()
        {
            var state = default(XpGainPopupRules.AccumulatorState);
            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref state, 100, 25, true, out bool isFresh1));
            Assert.IsTrue(isFresh1);
            Assert.AreEqual(XpGainPopupRules.DefaultDuration + XpGainPopupRules.LevelUpBonusDuration, state.Duration, 0.0001f);

            state.Age = XpGainPopupRules.AccumulateWindow + 0.05f;
            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref state, 50, 10, false, out bool isFreshAfterWindow));
            Assert.IsTrue(isFreshAfterWindow);
            Assert.AreEqual(50, state.TotalXp);
            Assert.AreEqual(10, state.TotalJp);
            Assert.AreEqual(1, state.KillCount);
            Assert.IsFalse(state.LeveledUp);
            Assert.AreEqual(0f, state.Age, 0.0001f);
            Assert.AreEqual(XpGainPopupRules.DefaultDuration, state.Duration, 0.0001f);

            state.Age = state.Duration;
            Assert.IsFalse(state.IsActive);
            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref state, 80, 15, false, out bool isFreshAfterExpiry));
            Assert.IsTrue(isFreshAfterExpiry);
            Assert.AreEqual(80, state.TotalXp);
            Assert.AreEqual(15, state.TotalJp);
            Assert.AreEqual(1, state.KillCount);
            Assert.AreEqual(0f, state.Age, 0.0001f);

            state.Age = float.NaN;
            Assert.IsFalse(state.IsActive);
            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref state, 60, 0, false, out bool isFreshAfterNaN));
            Assert.IsTrue(isFreshAfterNaN);
            Assert.AreEqual(60, state.TotalXp);
            Assert.AreEqual(0, state.TotalJp);
            Assert.AreEqual(1, state.KillCount);
            Assert.AreEqual(0f, state.Age, 0.0001f);
        }

        [Test]
        public void StepAccumulator_AdvancesAndExpiresCleanly()
        {
            var empty = default(XpGainPopupRules.AccumulatorState);
            Assert.IsFalse(XpGainPopupRules.StepAccumulator(ref empty, 0.016f));
            Assert.IsFalse(empty.IsActive);

            var state = default(XpGainPopupRules.AccumulatorState);
            Assert.IsTrue(XpGainPopupRules.TryAccumulate(ref state, 145, 40, false, out _));

            Assert.IsTrue(XpGainPopupRules.StepAccumulator(ref state, 0.03f));
            Assert.AreEqual(0.03f, state.Age, 0.0001f);
            Assert.AreEqual(0.03f, state.PulseAge, 0.0001f);

            // Large delta times are clamped to 0.05s to survive hitch frames cleanly.
            Assert.IsTrue(XpGainPopupRules.StepAccumulator(ref state, 2.0f));
            Assert.AreEqual(0.08f, state.Age, 0.0001f);
            Assert.AreEqual(0.08f, state.PulseAge, 0.0001f);

            // Negative and NaN delta times advance by zero without corrupting state.
            Assert.IsTrue(XpGainPopupRules.StepAccumulator(ref state, -1.0f));
            Assert.IsTrue(XpGainPopupRules.StepAccumulator(ref state, float.NaN));
            Assert.AreEqual(0.08f, state.Age, 0.0001f);
            Assert.AreEqual(0.08f, state.PulseAge, 0.0001f);

            bool expired = false;
            for (int step = 0; step < 100; step++)
            {
                if (!XpGainPopupRules.StepAccumulator(ref state, 0.05f))
                {
                    expired = true;
                    break;
                }
            }

            Assert.IsTrue(expired, "Accumulator must expire once Age reaches Duration.");
            Assert.IsFalse(state.IsActive);
            Assert.AreEqual(0, state.TotalXp);
            Assert.AreEqual(0, state.TotalJp);
            Assert.AreEqual(0, state.KillCount);
            Assert.AreEqual(0f, state.Age, 0.0001f);
        }

        [Test]
        public void EvaluateAnimation_HasCleanEnterHoldExitAndPulseBounds()
        {
            float dur = XpGainPopupRules.DefaultDuration;

            var start = XpGainPopupRules.EvaluateAnimation(0f, dur, 1f, false);
            Assert.AreEqual(0f, start.Opacity, 0.001f);
            Assert.AreEqual(0.72f, start.Scale, 0.001f);
            Assert.AreEqual(20f, start.TranslateY, 0.001f);
            Assert.AreEqual(0f, start.WingsScaleX, 0.001f);
            Assert.AreEqual(0f, start.ShimmerProgress, 0.001f);
            Assert.AreEqual(0f, start.StarAngleDeg, 0.001f);

            var peakEnter = XpGainPopupRules.EvaluateAnimation(XpGainPopupRules.EnterDuration * 0.68f, dur, 1f, false);
            Assert.Greater(peakEnter.Opacity, 0.90f);
            Assert.LessOrEqual(peakEnter.Opacity, 1f);
            Assert.AreEqual(1.08f, peakEnter.Scale, 0.01f);
            Assert.Greater(peakEnter.WingsScaleX, 0.90f);

            // Fresh spawn must not double-stack merge pulse on top of enter overshoot.
            var freshEnter = XpGainPopupRules.EvaluateAnimation(0.16f, dur, 0.16f, false);
            var noPulseEnter = XpGainPopupRules.EvaluateAnimation(0.16f, dur, 1f, false);
            Assert.AreEqual(noPulseEnter.Scale, freshEnter.Scale, 0.0001f);

            var hold = XpGainPopupRules.EvaluateAnimation(1.0f, dur, 1f, false);
            Assert.AreEqual(1f, hold.Opacity, 0.001f);
            Assert.AreEqual(1f, hold.Scale, 0.001f);
            Assert.AreEqual(1f, hold.WingsScaleX, 0.001f);
            Assert.Less(hold.TranslateY, 0f);
            Assert.Greater(hold.TranslateY, -16f);
            Assert.AreEqual(1f, hold.ShimmerProgress, 0.001f);

            var mergePulse = XpGainPopupRules.EvaluateAnimation(0.26f, dur, XpGainPopupRules.PulseDuration * 0.5f, false);
            Assert.AreEqual(1f, mergePulse.Opacity, 0.001f);
            Assert.AreEqual(1.16f, mergePulse.Scale, 0.005f);

            var midExit = XpGainPopupRules.EvaluateAnimation(dur - 0.15f, dur, 1f, false);
            Assert.Greater(midExit.Opacity, 0f);
            Assert.Less(midExit.Opacity, 1f);
            Assert.Less(midExit.TranslateY, -16f);
            Assert.Less(midExit.Scale, 1f);
            Assert.Less(midExit.WingsScaleX, 1f);

            var end = XpGainPopupRules.EvaluateAnimation(dur, dur, 1f, false);
            Assert.AreEqual(0f, end.Opacity, 0.001f);
            Assert.AreEqual(-38f, end.TranslateY, 0.001f);
            Assert.AreEqual(0.94f, end.Scale, 0.001f);
            Assert.AreEqual(0.35f, end.WingsScaleX, 0.001f);
            Assert.AreEqual(32f, end.StarAngleDeg, 0.001f);

            var levelUpStar = XpGainPopupRules.EvaluateAnimation(0f, dur, 1f, true);
            Assert.Greater(levelUpStar.StarScale, start.StarScale);

            for (int i = 0; i <= 40; i++)
            {
                float age = (dur * i) / 40f;
                var sample = XpGainPopupRules.EvaluateAnimation(age, dur, 0.08f, true);
                Assert.GreaterOrEqual(sample.Opacity, 0f);
                Assert.LessOrEqual(sample.Opacity, 1f);
                Assert.GreaterOrEqual(sample.ShimmerProgress, 0f);
                Assert.LessOrEqual(sample.ShimmerProgress, 1f);
                Assert.IsFalse(float.IsNaN(sample.Scale) || float.IsInfinity(sample.Scale));
                Assert.IsFalse(float.IsNaN(sample.TranslateY) || float.IsInfinity(sample.TranslateY));
            }

            var nanSample = XpGainPopupRules.EvaluateAnimation(float.NaN, float.NaN, float.PositiveInfinity, false);
            Assert.GreaterOrEqual(nanSample.Opacity, 0f);
            Assert.LessOrEqual(nanSample.Opacity, 1f);
        }

        [Test]
        public void ClampSafeAnchor_AvoidsXpBarNoticesSkillDockAndMinimap()
        {
            const float w = 1920f;
            const float h = 1080f;

            var def = XpGainPopupRules.ComputeDefaultScreenAnchor(w, h);
            Assert.AreEqual(w * 0.50f, def.X, 0.01f);
            Assert.AreEqual(h * 0.21f, def.Y, 0.01f);
            var clampedDef = XpGainPopupRules.ClampSafeAnchor(def.X, def.Y, w, h);
            Assert.AreEqual(def.X, clampedDef.X, 0.01f);
            Assert.AreEqual(def.Y, clampedDef.Y, 0.01f);

            // Top target header reserve.
            var topHit = XpGainPopupRules.ClampSafeAnchor(960f, 15f, w, h);
            Assert.GreaterOrEqual(topHit.Y, Math.Max(128f, h * 0.13f));

            // Bottom central skill dock reserve.
            var dockHit = XpGainPopupRules.ClampSafeAnchor(960f, 1060f, w, h);
            Assert.LessOrEqual(dockHit.Y, h - 220f);

            // Bottom-left XP bar + PR #116 notice strip reserve.
            var xpNoticeHit = XpGainPopupRules.ClampSafeAnchor(240f, 1000f, w, h);
            Assert.LessOrEqual(xpNoticeHit.Y, h - 250f);
            var noticeMarginHit = XpGainPopupRules.ClampSafeAnchor(500f, 845f, w, h);
            Assert.LessOrEqual(noticeMarginHit.Y, h - 250f);

            // Top-right minimap and quest rail reserve.
            var minimapHit = XpGainPopupRules.ClampSafeAnchor(1850f, 200f, w, h);
            Assert.LessOrEqual(minimapHit.X, w - 390f);

            // Horizontal edges outside top-right rail height.
            var leftEdge = XpGainPopupRules.ClampSafeAnchor(0f, 500f, w, h);
            Assert.GreaterOrEqual(leftEdge.X, 150f);
            var rightEdge = XpGainPopupRules.ClampSafeAnchor(2050f, 800f, w, h);
            Assert.LessOrEqual(rightEdge.X, w - 150f);

            // Invalid and compact viewports stay finite and inside bounds.
            var invalid = XpGainPopupRules.ClampSafeAnchor(float.NaN, float.PositiveInfinity, 0f, -50f);
            Assert.IsFalse(float.IsNaN(invalid.X) || float.IsInfinity(invalid.X));
            Assert.IsFalse(float.IsNaN(invalid.Y) || float.IsInfinity(invalid.Y));

            var compact = XpGainPopupRules.ClampSafeAnchor(5f, 5f, 320f, 240f);
            Assert.GreaterOrEqual(compact.X, 0f);
            Assert.LessOrEqual(compact.X, 320f);
            Assert.GreaterOrEqual(compact.Y, 0f);
            Assert.LessOrEqual(compact.Y, 240f);
        }

        [Test]
        public void Formatting_OutputsCleanAsciiXpJpAndStreak()
        {
            Assert.AreEqual("+0", XpGainPopupRules.FormatXpAmount(0));
            Assert.AreEqual("+0", XpGainPopupRules.FormatXpAmount(-15));
            Assert.AreEqual("+145", XpGainPopupRules.FormatXpAmount(145));
            Assert.AreEqual("+1 250", XpGainPopupRules.FormatXpAmount(1250));
            Assert.AreEqual("+1 234 567", XpGainPopupRules.FormatXpAmount(1234567));
            Assert.AreEqual("+145 XP", XpGainPopupRules.FormatXpLabel(145));
            Assert.AreEqual("+1 250 XP", XpGainPopupRules.FormatXpLabel(1250));

            Assert.AreEqual(string.Empty, XpGainPopupRules.FormatJpText(0));
            Assert.AreEqual(string.Empty, XpGainPopupRules.FormatJpText(-5));
            Assert.AreEqual("+40 JP", XpGainPopupRules.FormatJpText(40));
            Assert.AreEqual("+1 250 JP", XpGainPopupRules.FormatJpText(1250));

            AssertPureAscii(XpGainPopupRules.FormatXpAmount(1250), "FormatXpAmount");
            AssertPureAscii(XpGainPopupRules.FormatXpLabel(1250), "FormatXpLabel");
            AssertPureAscii(XpGainPopupRules.FormatJpText(1250), "FormatJpText");

            Assert.AreEqual(string.Empty, XpGainPopupRules.FormatStreakBadge(0));
            Assert.AreEqual(string.Empty, XpGainPopupRules.FormatStreakBadge(1));
            Assert.AreEqual("\u00D72", XpGainPopupRules.FormatStreakBadge(2));
            Assert.AreEqual("\u00D73", XpGainPopupRules.FormatStreakBadge(3));
            AssertNoForbiddenUnicodeCodePoints(XpGainPopupRules.FormatStreakBadge(3), "FormatStreakBadge");
        }

        [Test]
        public void ExperienceSystem_FiresOnExperienceAwarded_WhenXpPositive()
        {
            var unit = new CombatUnitState
            {
                UnitId = "test_xp_popup_hero",
                Name = "Ronan",
                IsPlayerTeam = true,
                Level = 1,
                CurrentHp = 110,
                AutoLevelUpEnabled = false
            };

            int callCount = 0;
            CombatUnitState capturedUnit = null;
            int capturedXp = -1;
            int capturedJp = -1;
            int capturedLevels = -1;

            void Handler(CombatUnitState u, int xp, int jp, int levelsGained)
            {
                if (!ReferenceEquals(u, unit))
                    return;

                callCount++;
                capturedUnit = u;
                capturedXp = xp;
                capturedJp = jp;
                capturedLevels = levelsGained;
            }

            ExperienceSystem.OnExperienceAwarded += Handler;
            try
            {
                var result = ExperienceSystem.AwardExperience(unit, 145, 40);
                Assert.AreEqual(1, callCount, "OnExperienceAwarded must fire exactly once for positive XP.");
                Assert.AreSame(unit, capturedUnit);
                Assert.AreEqual(145, capturedXp);
                Assert.AreEqual(result.xpAwarded, capturedXp);
                Assert.AreEqual(result.jpAwarded, capturedJp);
                Assert.AreEqual(result.levelsGained, capturedLevels);

                ExperienceSystem.AwardExperience(unit, 0, 25);
                Assert.AreEqual(1, callCount, "OnExperienceAwarded must not fire when xpAmount == 0.");

                ExperienceSystem.AwardExperience(unit, -10, 0);
                Assert.AreEqual(1, callCount, "OnExperienceAwarded must not fire when xpAmount < 0.");
            }
            finally
            {
                ExperienceSystem.OnExperienceAwarded -= Handler;
            }
        }

        [Test]
        public void XpGainPopupUss_AndController_MeetZeroBlueSkipClassAndAssetGuards()
        {
            string repoRoot = FindRepoRoot();

            // 1. Validate XpGainPopup.uss structure, zero var(), zero dark-blue cast, zero forbidden Unicode.
            string rawUss = ReadRepoFile("Game/Assets/Resources/UI/XpGainPopup.uss");
            string css = StripCStyleComments(rawUss);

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
                    Assert.GreaterOrEqual(depth, 0, "Unbalanced closing brace in XpGainPopup.uss.");
                }
            }
            Assert.Greater(openCount, 0, "Expected CSS rule blocks in XpGainPopup.uss.");
            Assert.AreEqual(0, depth, "Unbalanced braces in XpGainPopup.uss.");
            StringAssert.DoesNotContain("var(", css, "XpGainPopup.uss must not use CSS var().");
            AssertNoForbiddenUnicodeCodePoints(css, "XpGainPopup.uss");

            MatchCollection rgbaMatches = Regex.Matches(
                css,
                @"rgba?\(\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)(?:\s*,\s*(\d+(?:\.\d+)?))?\s*\)",
                RegexOptions.IgnoreCase);
            foreach (Match m in rgbaMatches)
            {
                float r = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                float g = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                float b = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                float a = m.Groups[4].Success
                    ? float.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture)
                    : 1f;
                float max = Math.Max(r, Math.Max(g, b));
                Assert.IsFalse(
                    max <= 130f && a > 0f && (b - r) > 3f,
                    "Dark-blue cast forbidden in XpGainPopup.uss: " + m.Value);
            }

            MatchCollection hexMatches = Regex.Matches(css, @"#([0-9a-fA-F]{6})([0-9a-fA-F]{2})?\b");
            foreach (Match m in hexMatches)
            {
                int r = int.Parse(m.Groups[1].Value.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                int g = int.Parse(m.Groups[1].Value.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                int b = int.Parse(m.Groups[1].Value.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                int a = m.Groups[2].Success
                    ? int.Parse(m.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                    : 255;
                int max = Math.Max(r, Math.Max(g, b));
                Assert.IsFalse(
                    max <= 130 && a > 0 && (b - r) > 3,
                    "Dark-blue cast forbidden in XpGainPopup.uss: " + m.Value);
            }

            // 2. Verify required PNG icon assets exist on disk.
            string[] requiredAssets =
            {
                "Game/Assets/Resources/Textures/UI/panels/icon_xp.png",
                "Game/Assets/Resources/Textures/UI/Common/icon_ui_star_ornament.png"
            };
            foreach (string rel in requiredAssets)
            {
                string full = Path.Combine(repoRoot, rel);
                Assert.IsTrue(File.Exists(full), "Missing required PNG asset: " + rel);
                Assert.IsTrue(File.Exists(full + ".meta"), "Missing .meta for required PNG asset: " + rel + ".meta");
            }

            // 3. Verify XpGainPopupController.cs required markers and zero forbidden Unicode icons.
            string ctrlPath = "Game/Assets/Scripts/Presentation/UI/XpGainPopupController.cs";
            string ctrlRaw = ReadRepoFile(ctrlPath);
            string ctrlCode = StripCStyleComments(ctrlRaw);
            StringAssert.Contains("SolidTextBackdrop.SkipClass", ctrlCode);
            StringAssert.Contains("PickingMode.Ignore", ctrlCode);
            StringAssert.Contains("OnExperienceAwarded", ctrlCode);
            StringAssert.Contains("XpGainPopupRules.ClampSafeAnchor", ctrlCode);
            StringAssert.Contains("NotifyKillWorldPosition", ctrlCode);
            StringAssert.Contains("SuppressAutoPopup", ctrlCode);
            AssertNoForbiddenUnicodeInCSharpStringLiterals(ctrlRaw, ctrlPath);

            // 4. Verify ground kill world-position hooks.
            string[] notifyFiles =
            {
                "Game/Assets/Scripts/Presentation/KharDunWorldCombatController.cs",
                "Game/Assets/Scripts/Presentation/Combat/UnifiedWorldCombatService.cs",
                "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.Guardians.cs"
            };
            foreach (string rel in notifyFiles)
            {
                string code = StripCStyleComments(ReadRepoFile(rel));
                StringAssert.Contains("NotifyKillWorldPosition(", code, rel + " must call NotifyKillWorldPosition.");
            }

            // 5. Verify SpaceFlight auto-popup suppression hooks.
            string[] suppressFiles =
            {
                "Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.SpaceMonsters.cs",
                "Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs",
                "Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.CosmicActMechanics.cs"
            };
            foreach (string rel in suppressFiles)
            {
                string code = StripCStyleComments(ReadRepoFile(rel));
                StringAssert.Contains("SuppressAutoPopup(", code, rel + " must call SuppressAutoPopup.");
            }
        }
    }
}
