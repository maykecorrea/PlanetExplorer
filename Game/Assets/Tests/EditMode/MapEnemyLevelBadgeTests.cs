using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Navigation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# EditMode verification suite (zero UnityEngine, Backend, or TestContext dependencies)
    /// guarding MapEnemyLevelRules summarization, threat classification, localized badge/sub-zone
    /// formatting across all 7 GameLanguage values, zero forbidden Unicode icon glyphs, and source
    /// wiring across the minimap partials and enemy marker sources.
    /// </summary>
    [TestFixture]
    public sealed class MapEnemyLevelBadgeTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        [Test]
        public void SummarizeLevels_EmptyOrZeroLevels_HasNoData()
        {
            MapEnemyLevelSummary nullSummary = MapEnemyLevelRules.SummarizeLevels(null);
            Assert.IsFalse(nullSummary.HasData, "Null sample list must produce HasData == false.");
            Assert.AreEqual(0, nullSummary.Count);
            Assert.AreEqual(0, nullSummary.MinLevel);
            Assert.AreEqual(0, nullSummary.MaxLevel);
            Assert.AreEqual(0, nullSummary.AverageLevel);
            Assert.AreEqual(0f, nullSummary.ExactAverage);

            MapEnemyLevelSummary emptySummary = MapEnemyLevelRules.SummarizeLevels(new List<MapEnemyLevelSample>());
            Assert.IsFalse(emptySummary.HasData, "Empty sample list must produce HasData == false.");
            Assert.AreEqual(0, emptySummary.Count);

            var nonPositive = new List<MapEnemyLevelSample>
            {
                new MapEnemyLevelSample(0f, 0f, 0),
                new MapEnemyLevelSample(10f, 5f, -1),
                new MapEnemyLevelSample(-3f, 8f, -42)
            };
            MapEnemyLevelSummary zeroSummary = MapEnemyLevelRules.SummarizeLevels(nonPositive);
            Assert.IsFalse(zeroSummary.HasData, "Samples with only non-positive levels must produce HasData == false.");
            Assert.AreEqual(0, zeroSummary.Count);
            Assert.AreEqual(0, zeroSummary.AverageLevel);
        }

        [Test]
        public void SummarizeLevels_SingleAndUniformLevels_ComputesExactAverageAndRange()
        {
            var single = new List<MapEnemyLevelSample>
            {
                new MapEnemyLevelSample(12f, -4f, 12)
            };
            MapEnemyLevelSummary singleSummary = MapEnemyLevelRules.SummarizeLevels(single);
            Assert.IsTrue(singleSummary.HasData);
            Assert.AreEqual(1, singleSummary.Count);
            Assert.AreEqual(12, singleSummary.MinLevel);
            Assert.AreEqual(12, singleSummary.MaxLevel);
            Assert.AreEqual(12, singleSummary.AverageLevel);
            Assert.AreEqual(12.0, singleSummary.ExactAverage, 1e-5);

            var uniform = new List<MapEnemyLevelSample>
            {
                new MapEnemyLevelSample(0f, 0f, 25),
                new MapEnemyLevelSample(18f, 9f, 25),
                new MapEnemyLevelSample(-22f, 14f, 25)
            };
            MapEnemyLevelSummary uniformSummary = MapEnemyLevelRules.SummarizeLevels(uniform);
            Assert.IsTrue(uniformSummary.HasData);
            Assert.AreEqual(3, uniformSummary.Count);
            Assert.AreEqual(25, uniformSummary.MinLevel);
            Assert.AreEqual(25, uniformSummary.MaxLevel);
            Assert.AreEqual(25, uniformSummary.AverageLevel);
            Assert.AreEqual(25.0, uniformSummary.ExactAverage, 1e-5);
        }

        [Test]
        public void SummarizeLevels_MixedLevels_RoundsHalfAwayFromZeroAndIgnoresNonPositive()
        {
            var halfUpEven = new List<MapEnemyLevelSample>
            {
                new MapEnemyLevelSample(0f, 0f, 10),
                new MapEnemyLevelSample(5f, 0f, 11)
            };
            MapEnemyLevelSummary halfUpEvenSummary = MapEnemyLevelRules.SummarizeLevels(halfUpEven);
            Assert.IsTrue(halfUpEvenSummary.HasData);
            Assert.AreEqual(2, halfUpEvenSummary.Count);
            Assert.AreEqual(10, halfUpEvenSummary.MinLevel);
            Assert.AreEqual(11, halfUpEvenSummary.MaxLevel);
            Assert.AreEqual(10.5, halfUpEvenSummary.ExactAverage, 1e-5);
            Assert.AreEqual(11, halfUpEvenSummary.AverageLevel, "10.5 must round half away from zero to 11.");

            var withInvalid = new List<MapEnemyLevelSample>
            {
                new MapEnemyLevelSample(1f, 2f, 0),
                new MapEnemyLevelSample(3f, 4f, -5),
                new MapEnemyLevelSample(5f, 6f, 12),
                new MapEnemyLevelSample(7f, 8f, 13),
                new MapEnemyLevelSample(9f, 10f, 0)
            };
            MapEnemyLevelSummary filteredSummary = MapEnemyLevelRules.SummarizeLevels(withInvalid);
            Assert.IsTrue(filteredSummary.HasData);
            Assert.AreEqual(2, filteredSummary.Count);
            Assert.AreEqual(12, filteredSummary.MinLevel);
            Assert.AreEqual(13, filteredSummary.MaxLevel);
            Assert.AreEqual(12.5, filteredSummary.ExactAverage, 1e-5);
            Assert.AreEqual(13, filteredSummary.AverageLevel, "12.5 must round half away from zero to 13.");

            var skewedDown = new List<MapEnemyLevelSample>
            {
                new MapEnemyLevelSample(0f, 0f, 10),
                new MapEnemyLevelSample(2f, 0f, 10),
                new MapEnemyLevelSample(4f, 0f, 11)
            };
            MapEnemyLevelSummary skewedDownSummary = MapEnemyLevelRules.SummarizeLevels(skewedDown);
            Assert.AreEqual(3, skewedDownSummary.Count);
            Assert.AreEqual(10, skewedDownSummary.MinLevel);
            Assert.AreEqual(11, skewedDownSummary.MaxLevel);
            Assert.AreEqual(31f / 3f, skewedDownSummary.ExactAverage, 1e-5);
            Assert.AreEqual(10, skewedDownSummary.AverageLevel);
        }

        [Test]
        public void SummarizeRegionalLevels_FiltersByRadiusAroundSubZone()
        {
            const float centerX = 100f;
            const float centerZ = 200f;

            var samples = new List<MapEnemyLevelSample>
            {
                // Inside default radius (44m)
                new MapEnemyLevelSample(100f, 200f, 10),
                new MapEnemyLevelSample(130f, 200f, 14),
                new MapEnemyLevelSample(100f, 244f, 12), // exact boundary: distance == 44m
                // Outside default radius
                new MapEnemyLevelSample(145f, 200f, 99),
                new MapEnemyLevelSample(100f, 244.1f, 88),
                // Ignored invalid entries inside radius
                new MapEnemyLevelSample(100f, 200f, 0),
                new MapEnemyLevelSample(101f, 201f, -3),
                new MapEnemyLevelSample(float.NaN, 200f, 50),
                new MapEnemyLevelSample(100f, float.PositiveInfinity, 50)
            };

            MapEnemyLevelSummary defaultRadiusSummary = MapEnemyLevelRules.SummarizeRegionalLevels(samples, centerX, centerZ);
            Assert.IsTrue(defaultRadiusSummary.HasData);
            Assert.AreEqual(3, defaultRadiusSummary.Count);
            Assert.AreEqual(10, defaultRadiusSummary.MinLevel);
            Assert.AreEqual(14, defaultRadiusSummary.MaxLevel);
            Assert.AreEqual(12, defaultRadiusSummary.AverageLevel);
            Assert.AreEqual(12.0, defaultRadiusSummary.ExactAverage, 1e-5);

            MapEnemyLevelSummary tightSummary = MapEnemyLevelRules.SummarizeRegionalLevels(samples, centerX, centerZ, 10f);
            Assert.IsTrue(tightSummary.HasData);
            Assert.AreEqual(1, tightSummary.Count);
            Assert.AreEqual(10, tightSummary.AverageLevel);

            MapEnemyLevelSummary farSummary = MapEnemyLevelRules.SummarizeRegionalLevels(samples, -500f, -500f, 25f);
            Assert.IsFalse(farSummary.HasData);

            MapEnemyLevelSummary nanCenter = MapEnemyLevelRules.SummarizeRegionalLevels(samples, float.NaN, centerZ);
            Assert.IsFalse(nanCenter.HasData);

            MapEnemyLevelSummary infCenter = MapEnemyLevelRules.SummarizeRegionalLevels(samples, centerX, float.NegativeInfinity);
            Assert.IsFalse(infCenter.HasData);

            MapEnemyLevelSummary nanRadius = MapEnemyLevelRules.SummarizeRegionalLevels(samples, centerX, centerZ, float.NaN);
            Assert.AreEqual(3, nanRadius.Count, "NaN radius must fall back to DefaultRegionalRadiusMeters.");
            Assert.AreEqual(12, nanRadius.AverageLevel);

            MapEnemyLevelSummary zeroRadius = MapEnemyLevelRules.SummarizeRegionalLevels(samples, centerX, centerZ, 0f);
            Assert.AreEqual(1, zeroRadius.Count, "Non-positive radius must clamp to 1m.");
            Assert.AreEqual(10, zeroRadius.AverageLevel);

            Assert.IsFalse(MapEnemyLevelRules.SummarizeRegionalLevels(null, centerX, centerZ).HasData);
        }

        [Test]
        public void ClassifyThreatTier_MapsAllDeltaBandsAndNeutralFallback()
        {
            Assert.AreEqual(MapEnemyThreatTier.Neutral, MapEnemyLevelRules.ClassifyThreatTier(0, 10));
            Assert.AreEqual(MapEnemyThreatTier.Neutral, MapEnemyLevelRules.ClassifyThreatTier(-5, 10));
            Assert.AreEqual(MapEnemyThreatTier.Neutral, MapEnemyLevelRules.ClassifyThreatTier(10, 0));
            Assert.AreEqual(MapEnemyThreatTier.Neutral, MapEnemyLevelRules.ClassifyThreatTier(10, -2));
            Assert.AreEqual(MapEnemyThreatTier.Neutral, MapEnemyLevelRules.ClassifyThreatTier(0, 0));

            Assert.AreEqual(MapEnemyThreatTier.Comfortable, MapEnemyLevelRules.ClassifyThreatTier(7, 10));
            Assert.AreEqual(MapEnemyThreatTier.Comfortable, MapEnemyLevelRules.ClassifyThreatTier(1, 10));

            Assert.AreEqual(MapEnemyThreatTier.Balanced, MapEnemyLevelRules.ClassifyThreatTier(8, 10));
            Assert.AreEqual(MapEnemyThreatTier.Balanced, MapEnemyLevelRules.ClassifyThreatTier(10, 10));
            Assert.AreEqual(MapEnemyThreatTier.Balanced, MapEnemyLevelRules.ClassifyThreatTier(11, 10));

            Assert.AreEqual(MapEnemyThreatTier.Challenging, MapEnemyLevelRules.ClassifyThreatTier(12, 10));
            Assert.AreEqual(MapEnemyThreatTier.Challenging, MapEnemyLevelRules.ClassifyThreatTier(14, 10));

            Assert.AreEqual(MapEnemyThreatTier.Deadly, MapEnemyLevelRules.ClassifyThreatTier(15, 10));
            Assert.AreEqual(MapEnemyThreatTier.Deadly, MapEnemyLevelRules.ClassifyThreatTier(30, 10));

            Assert.AreEqual("#9CE3C2", MapEnemyLevelRules.GetAccentHex(MapEnemyThreatTier.Comfortable));
            Assert.AreEqual("#F8E1A6", MapEnemyLevelRules.GetAccentHex(MapEnemyThreatTier.Balanced));
            Assert.AreEqual("#F8E1A6", MapEnemyLevelRules.GetAccentHex(MapEnemyThreatTier.Neutral));
            Assert.AreEqual("#F6B964", MapEnemyLevelRules.GetAccentHex(MapEnemyThreatTier.Challenging));
            Assert.AreEqual("#F2857E", MapEnemyLevelRules.GetAccentHex(MapEnemyThreatTier.Deadly));
        }

        [Test]
        public void FormatMapBadgeRichText_AndPlainText_AllLanguages_ZeroForbiddenGlyphs()
        {
            var uniform = new MapEnemyLevelSummary(3, 18, 18, 18, 18f);
            var ranged = new MapEnemyLevelSummary(4, 12, 24, 19, 18.75f);

            MapEnemyThreatTier[] tiers =
            {
                MapEnemyThreatTier.Neutral,
                MapEnemyThreatTier.Comfortable,
                MapEnemyThreatTier.Balanced,
                MapEnemyThreatTier.Challenging,
                MapEnemyThreatTier.Deadly
            };

            Assert.AreEqual(string.Empty, MapEnemyLevelRules.FormatMapBadgePlainText(default, GameLanguage.BR));
            Assert.AreEqual(string.Empty, MapEnemyLevelRules.FormatMapBadgeRichText(default, MapEnemyThreatTier.Neutral, GameLanguage.EN));

            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];
                string expectedPrefix = GetExpectedBadgePrefix(lang);
                MapEnemyThreatTier tier = tiers[i % tiers.Length];
                string accentHex = MapEnemyLevelRules.GetAccentHex(tier);

                string uniformPlain = MapEnemyLevelRules.FormatMapBadgePlainText(uniform, lang);
                string uniformRich = MapEnemyLevelRules.FormatMapBadgeRichText(uniform, tier, lang);

                Assert.IsTrue(uniformPlain.Contains(expectedPrefix), "Uniform plain text missing prefix for " + lang);
                Assert.IsTrue(uniformPlain.Contains("18"), "Uniform plain text missing average for " + lang);
                Assert.IsFalse(uniformPlain.Contains("("), "Uniform plain text must not include range parens for " + lang);
                Assert.IsFalse(uniformPlain.Contains("\u00D8"), "Badge plain text must not contain diameter symbol for " + lang);
                AssertZeroForbiddenGlyphs(uniformPlain, "uniformPlain/" + lang);

                Assert.IsTrue(uniformRich.Contains(expectedPrefix), "Uniform rich text missing prefix for " + lang);
                Assert.IsTrue(uniformRich.Contains("<b>18</b>"), "Uniform rich text missing bold average for " + lang);
                Assert.IsTrue(uniformRich.Contains(accentHex), "Uniform rich text missing accent color for " + lang);
                Assert.IsFalse(uniformRich.Contains("(18-18)"), "Uniform rich text must not include redundant range for " + lang);
                AssertZeroForbiddenGlyphs(uniformRich, "uniformRich/" + lang);

                string rangedPlain = MapEnemyLevelRules.FormatMapBadgePlainText(ranged, lang);
                string rangedRich = MapEnemyLevelRules.FormatMapBadgeRichText(ranged, tier, lang);

                Assert.IsTrue(rangedPlain.Contains(expectedPrefix), "Ranged plain text missing prefix for " + lang);
                Assert.IsTrue(rangedPlain.Contains("19 (12-24)"), "Ranged plain text missing average/range for " + lang);
                AssertZeroForbiddenGlyphs(rangedPlain, "rangedPlain/" + lang);

                Assert.IsTrue(rangedRich.Contains(expectedPrefix), "Ranged rich text missing prefix for " + lang);
                Assert.IsTrue(rangedRich.Contains("<b>19</b>"), "Ranged rich text missing bold average for " + lang);
                Assert.IsTrue(rangedRich.Contains(accentHex), "Ranged rich text missing accent color for " + lang);
                Assert.IsTrue(rangedRich.Contains("<color=#95A3B2>(12-24)</color>"), "Ranged rich text missing range span for " + lang);
                AssertZeroForbiddenGlyphs(rangedRich, "rangedRich/" + lang);
            }
        }

        [Test]
        public void FormatSubZoneLevelLineRichText_CoversSingleAndRange_ZeroForbiddenGlyphs()
        {
            Assert.AreEqual(string.Empty, MapEnemyLevelRules.FormatSubZoneLevelLineRichText(default, GameLanguage.BR));
            Assert.AreEqual(string.Empty, MapEnemyLevelRules.FormatSubZoneLevelLineRichText(default, GameLanguage.EN));

            var single = new MapEnemyLevelSummary(1, 15, 15, 15, 15f);
            var ranged = new MapEnemyLevelSummary(5, 10, 20, 15, 14.8f);

            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];
                string expectedPrefix = GetExpectedSubZonePrefix(lang);

                string singleLine = MapEnemyLevelRules.FormatSubZoneLevelLineRichText(single, lang);
                Assert.IsTrue(singleLine.Contains("<size=9>"), "Single line missing size tag for " + lang);
                Assert.IsTrue(singleLine.Contains("<color=#D8BE82B8>"), "Single line missing gold muted color for " + lang);
                Assert.IsTrue(singleLine.Contains(expectedPrefix + " 15"), "Single line missing localized level for " + lang);
                Assert.IsFalse(singleLine.Contains("~"), "Single line must not include tilde for " + lang);
                Assert.IsFalse(singleLine.Contains("("), "Single line must not include range parens for " + lang);
                AssertZeroForbiddenGlyphs(singleLine, "subZoneSingle/" + lang);

                string rangeLine = MapEnemyLevelRules.FormatSubZoneLevelLineRichText(ranged, lang);
                Assert.IsTrue(rangeLine.Contains("<size=9>"), "Range line missing size tag for " + lang);
                Assert.IsTrue(rangeLine.Contains("<color=#D8BE82B8>"), "Range line missing gold muted color for " + lang);
                Assert.IsTrue(rangeLine.Contains(expectedPrefix + " ~15 (10-20)"), "Range line missing localized range for " + lang);
                AssertZeroForbiddenGlyphs(rangeLine, "subZoneRange/" + lang);
            }
        }

        [Test]
        public void SourceGuard_MinimapEnemyLevelBadge_WiredAcrossPartialsAndSources()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            VerifySourceFile(
                assetsRoot,
                "Scripts/Presentation/KharDunHudMinimap.EnemyLevelBadge.cs",
                new[]
                {
                    "BuildAaaEnemyLevelBadge",
                    "RefreshEnemyAvgLevelSnapshot",
                    "ApplyAaaEnemyLevelBadgeMode",
                    "UpdateAaaEnemyLevelBadgeTick",
                    "TryFormatRegionalSubZoneLevelLine",
                    "KharDunMapVisualAssets.EnemyIcon"
                },
                new[]
                {
                    "HorizontalWrapMode.Truncate"
                },
                checkForbiddenGlyphsInStringLiterals: true);

            VerifySourceFile(
                assetsRoot,
                "Scripts/Presentation/KharDunHudMinimap.cs",
                new[]
                {
                    "IKharDunHeroLevelSource",
                    "public int Level;",
                    "RefreshEnemyAvgLevelSnapshot();",
                    "wc.SfxBossLevel"
                },
                null,
                checkForbiddenGlyphsInStringLiterals: false);

            VerifySourceFile(
                assetsRoot,
                "Scripts/Presentation/KharDunHudMinimap.AaaChrome.cs",
                new[]
                {
                    "BuildAaaEnemyLevelBadge();",
                    "ApplyAaaEnemyLevelBadgeMode(expanded);",
                    "UpdateAaaEnemyLevelBadgeTick(tNow, expanded);"
                },
                null,
                checkForbiddenGlyphsInStringLiterals: false);

            VerifySourceFile(
                assetsRoot,
                "Scripts/Presentation/KharDunHudMinimap.AaaOverlays.cs",
                new[]
                {
                    "TryFormatRegionalSubZoneLevelLine",
                    "supportRichText = true"
                },
                null,
                checkForbiddenGlyphsInStringLiterals: false);

            VerifySourceFile(
                assetsRoot,
                "Scripts/Presentation/KharDunWorldCombatController.Sfx.cs",
                new[]
                {
                    "public int Level;",
                    "Level = e.Level",
                    "SfxBossLevel"
                },
                null,
                checkForbiddenGlyphsInStringLiterals: false);

            VerifySourceFile(
                assetsRoot,
                "Scripts/Presentation/KharDunWorldCombatController.StrategicMiniBosses.cs",
                new[]
                {
                    "Level = e.Level"
                },
                null,
                checkForbiddenGlyphsInStringLiterals: false);

            VerifySourceFile(
                assetsRoot,
                "Scripts/Presentation/Combat/PlanetaryMonsterFieldDirector.cs",
                new[]
                {
                    "Level = inst.Level"
                },
                null,
                checkForbiddenGlyphsInStringLiterals: false);
        }

        private static string GetExpectedBadgePrefix(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "NV. M\u00C9DIO";
                case GameLanguage.FR:
                    return "NIV. MOY.";
                case GameLanguage.AL:
                    return "ST. MITTEL";
                case GameLanguage.CH:
                    return "\u5E73\u5747\u7B49\u7EA7";
                case GameLanguage.AR:
                    return "\u0645\u062A\u0648\u0633\u0637 \u0627\u0644\u0645\u0633\u062A\u0648\u0649";
                case GameLanguage.EN:
                default:
                    return "AVG LV.";
            }
        }

        private static string GetExpectedSubZonePrefix(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "NV.";
                case GameLanguage.FR:
                    return "NIV.";
                case GameLanguage.AL:
                    return "ST.";
                case GameLanguage.EN:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return "LV.";
            }
        }

        private static void VerifySourceFile(
            string assetsRoot,
            string relativePath,
            string[] requiredTokens,
            string[] forbiddenTokens,
            bool checkForbiddenGlyphsInStringLiterals)
        {
            string fullPath = Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Missing file: " + fullPath);
            AssertPureLfAndTrailingNewline(fullPath, relativePath);

            string source = File.ReadAllText(fullPath);
            if (requiredTokens != null)
            {
                for (int i = 0; i < requiredTokens.Length; i++)
                {
                    string token = requiredTokens[i];
                    Assert.IsTrue(source.Contains(token),
                        relativePath + " must contain token: " + token);
                }
            }

            if (forbiddenTokens != null)
            {
                for (int i = 0; i < forbiddenTokens.Length; i++)
                {
                    string token = forbiddenTokens[i];
                    Assert.IsFalse(source.Contains(token),
                        relativePath + " must NOT contain token: " + token);
                }
            }

            if (checkForbiddenGlyphsInStringLiterals)
            {
                AssertZeroForbiddenGlyphsInSourceLiterals(source, relativePath);
            }
        }

        private static void AssertPureLfAndTrailingNewline(string fullPath, string label)
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            int crCount = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] == (byte)'\r')
                {
                    crCount++;
                }
            }

            Assert.AreEqual(0, crCount, label + " must use pure LF (found " + crCount + " CR bytes).");
            Assert.IsTrue(bytes.Length > 0 && bytes[bytes.Length - 1] == (byte)'\n',
                label + " must end with a trailing LF newline.");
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
            {
                return true;
            }

            return false;
        }

        private static void AssertZeroForbiddenGlyphs(string text, string label)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            for (int k = 0; k < text.Length; k++)
            {
                int cp = char.IsHighSurrogate(text, k) && k + 1 < text.Length && char.IsLowSurrogate(text, k + 1)
                    ? char.ConvertToUtf32(text, k++)
                    : text[k];
                if (IsForbiddenIconCodePoint(cp))
                {
                    Assert.Fail(label + " contains forbidden Unicode icon codepoint U+" + cp.ToString("X4") + ".");
                }
            }
        }

        private static void AssertZeroForbiddenGlyphsInSourceLiterals(string source, string label)
        {
            string[] lines = source.Split('\n');
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                {
                    continue;
                }

                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (i + 1 < len && line[i] == '/' && line[i + 1] == '/')
                    {
                        break;
                    }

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
                                if (j + 1 < len && line[j] == '"' && line[j + 1] == '"')
                                {
                                    j += 2;
                                    continue;
                                }

                                if (line[j] == '"')
                                {
                                    j++;
                                    break;
                                }
                            }
                            else
                            {
                                if (line[j] == '\\')
                                {
                                    j += 2;
                                    continue;
                                }

                                if (line[j] == '"')
                                {
                                    j++;
                                    break;
                                }
                            }

                            j++;
                        }

                        string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : string.Empty;
                        AssertZeroForbiddenGlyphs(body, label + ":" + (lineIdx + 1));
                        i = j;
                        continue;
                    }

                    i++;
                }
            }
        }

        private static string ResolveGameAssetsRoot()
        {
            string[] startDirs =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < startDirs.Length; s++)
            {
                string dir = startDirs[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                    {
                        return candidate;
                    }

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                    {
                        return direct;
                    }

                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not locate Game/Assets directory from cwd or base directory.");
            return string.Empty;
        }
    }
}
