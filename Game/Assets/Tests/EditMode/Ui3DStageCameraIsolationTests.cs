using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Pure-C# EditMode guard tests verifying that the 7 UI 3D inspection/preview stages
    /// share dedicated Layer 30 isolation via Ui3DStageIsolation (distinct from SquadBattle
    /// Layer 29 and PartnerPortraitRig Layer 31), sit at deep well-separated stage origins,
    /// sync Hero3DInspectionStage layers before every render, and contain zero broken Unicode icons.
    /// </summary>
    public sealed class Ui3DStageCameraIsolationTests
    {
        private const int ExpectedUi3DStageLayer = 30;
        private const int ExpectedSquadBattleWorldLayer = 29;
        private const int ExpectedPartnerPortraitLayer = 31;
        private const float MaxStageOriginY = -5000f;
        private const float MinPairwiseStageDistance = 400f;

        private static readonly string[] SevenStageFileNames =
        {
            "Hero3DInspectionStage.cs",
            "PartyFormation3DStage.cs",
            "Item3DInspectionStage.cs",
            "MountShowcase3DStage.cs",
            "Ship3DInspectionStage.cs",
            "HangarShipSelect3DStage.cs",
            "SpaceStarMapSun3DStage.cs",
        };

        private static readonly Regex StageOriginRegex = new Regex(
            @"\bStageOrigin\s*=\s*new\s+Vector3\s*\(\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*\)",
            RegexOptions.CultureInvariant);

        private static readonly Regex AddLightRegex = new Regex(
            @"\bAddComponent\s*<\s*Light\s*>",
            RegexOptions.CultureInvariant);

        private static readonly Regex StageLayerMaskRegex = new Regex(
            @"\bStageLayerMask\s*=\s*1\s*<<\s*StageLayer\b",
            RegexOptions.CultureInvariant);

        private struct Point3
        {
            public readonly float X;
            public readonly float Y;
            public readonly float Z;

            public Point3(float x, float y, float z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public float DistanceTo(Point3 other)
            {
                double dx = X - other.X;
                double dy = Y - other.Y;
                double dz = Z - other.Z;
                return (float)Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            }
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static int ParseIntConst(string source, string constName, string fileLabel)
        {
            string pattern = @"\bconst\s+int\s+" + Regex.Escape(constName) + @"\s*=\s*(\d+)\b";
            Match m = Regex.Match(source, pattern, RegexOptions.CultureInvariant);
            Assert.IsTrue(m.Success, "Could not find int constant '" + constName + "' in " + fileLabel + ".");

            int value;
            bool parsed = int.TryParse(
                m.Groups[1].Value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out value);
            Assert.IsTrue(parsed, "Could not parse int value '" + m.Groups[1].Value + "' for '" + constName + "' in " + fileLabel + ".");
            return value;
        }

        private static Point3 ParseStageOrigin(string source, string fileLabel)
        {
            Match m = StageOriginRegex.Match(source);
            Assert.IsTrue(m.Success, "Could not find 'StageOrigin = new Vector3(x, y, z)' in " + fileLabel + ".");

            float x = float.Parse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
            float y = float.Parse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
            float z = float.Parse(m.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
            return new Point3(x, y, z);
        }

        private static string ExtractMethodBody(string source, string methodSignaturePattern, string fileLabel)
        {
            Match m = Regex.Match(source, methodSignaturePattern, RegexOptions.CultureInvariant);
            Assert.IsTrue(m.Success, "Could not find method matching '" + methodSignaturePattern + "' in " + fileLabel + ".");

            int openBrace = source.IndexOf('{', m.Index + m.Length - 1);
            Assert.GreaterOrEqual(openBrace, 0, "Could not find opening brace for method in " + fileLabel + ".");

            int depth = 0;
            int i = openBrace;
            int len = source.Length;
            while (i < len)
            {
                char c = source[i];
                if (c == '/' && i + 1 < len && source[i + 1] == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < len && source[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < len && !(source[i] == '*' && source[i + 1] == '/')) i++;
                    i += 2;
                    continue;
                }
                if (c == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$') || (source[i - 2] == '$' && source[i - 1] == '@')));
                    i++;
                    while (i < len)
                    {
                        if (isVerbatim)
                        {
                            if (source[i] == '"')
                            {
                                if (i + 1 < len && source[i + 1] == '"') { i += 2; continue; }
                                i++;
                                break;
                            }
                        }
                        else
                        {
                            if (source[i] == '\\') { i += 2; continue; }
                            if (source[i] == '"') { i++; break; }
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '\'')
                {
                    i += (i + 1 < len && source[i + 1] == '\\') ? 4 : 3;
                    continue;
                }
                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openBrace, (i - openBrace) + 1);
                    }
                }
                i++;
            }

            Assert.Fail("Unclosed method body for '" + methodSignaturePattern + "' in " + fileLabel + ".");
            return string.Empty;
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            // Supplementary-plane emojis.
            if (cp >= 0x1F000) return true;
            // Emoji variation selector.
            if (cp == 0xFE0F) return true;
            // Technical symbols / UI icon glyphs.
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            // Miscellaneous symbols (keeps U+2605 star).
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            // Dingbats (keeps U+2713 check, U+2715 multiplication X, U+2726 sparkle).
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            // Supplemental arrows / symbols.
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            // Specific icon glyphs known to render as tofu boxes in Unity SDF fonts.
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        [Test]
        public void Ui3DStageIsolation_UsesDedicatedFreeLayer30_DistinctFromSquadBattleAndPortraits()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string uiDir = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI");

            string isoPath = Path.Combine(uiDir, "Ui3DStageIsolation.cs");
            Assert.IsTrue(File.Exists(isoPath), "Ui3DStageIsolation.cs missing: " + isoPath);
            string isoSrc = File.ReadAllText(isoPath);

            int stageLayer = ParseIntConst(isoSrc, "StageLayer", "Ui3DStageIsolation.cs");
            Assert.AreEqual(ExpectedUi3DStageLayer, stageLayer,
                "Ui3DStageIsolation.StageLayer must be dedicated Layer 30.");
            Assert.IsTrue(StageLayerMaskRegex.IsMatch(isoSrc),
                "Ui3DStageIsolation.cs must define 'StageLayerMask = 1 << StageLayer'.");
            StringAssert.Contains("IsolateCamera", isoSrc,
                "Ui3DStageIsolation.cs must define IsolateCamera.");
            StringAssert.Contains("IsolateLight", isoSrc,
                "Ui3DStageIsolation.cs must define IsolateLight.");
            StringAssert.Contains("IsolateReflectionProbe", isoSrc,
                "Ui3DStageIsolation.cs must define IsolateReflectionProbe.");
            StringAssert.Contains("SetLayerRecursive", isoSrc,
                "Ui3DStageIsolation.cs must define SetLayerRecursive.");
            StringAssert.Contains("ExcludeStageLayerFromWorldCamera", isoSrc,
                "Ui3DStageIsolation.cs must define ExcludeStageLayerFromWorldCamera.");

            string squadPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadBattleController.cs");
            Assert.IsTrue(File.Exists(squadPath), "SquadBattleController.cs missing: " + squadPath);
            int squadWorldLayer = ParseIntConst(File.ReadAllText(squadPath), "WorldLayer", "SquadBattleController.cs");
            Assert.AreEqual(ExpectedSquadBattleWorldLayer, squadWorldLayer,
                "SquadBattleController.WorldLayer must remain Layer 29.");

            string portraitPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "Party", "PartnerPortraitRig.cs");
            Assert.IsTrue(File.Exists(portraitPath), "PartnerPortraitRig.cs missing: " + portraitPath);
            int portraitLayer = ParseIntConst(File.ReadAllText(portraitPath), "PortraitLayer", "PartnerPortraitRig.cs");
            Assert.AreEqual(ExpectedPartnerPortraitLayer, portraitLayer,
                "PartnerPortraitRig.PortraitLayer must remain Layer 31.");

            Assert.AreNotEqual(stageLayer, squadWorldLayer, "Layer 30 must not collide with SquadBattle WorldLayer.");
            Assert.AreNotEqual(stageLayer, portraitLayer, "Layer 30 must not collide with PartnerPortraitRig PortraitLayer.");
            Assert.AreNotEqual(squadWorldLayer, portraitLayer, "SquadBattle WorldLayer must not collide with PartnerPortraitRig PortraitLayer.");
        }

        [Test]
        public void AllSevenUi3DStages_IsolateCameraLightsAndLayers_AndUseDeepStageOrigin()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string uiDir = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI");

            var origins = new List<KeyValuePair<string, Point3>>(SevenStageFileNames.Length);
            var failures = new List<string>();

            for (int i = 0; i < SevenStageFileNames.Length; i++)
            {
                string fileName = SevenStageFileNames[i];
                string path = Path.Combine(uiDir, fileName);
                if (!File.Exists(path))
                {
                    failures.Add(fileName + ": file missing at " + path);
                    continue;
                }

                string src = File.ReadAllText(path);

                if (src.IndexOf("Ui3DStageIsolation.IsolateCamera", StringComparison.Ordinal) < 0)
                    failures.Add(fileName + ": missing Ui3DStageIsolation.IsolateCamera call");
                if (src.IndexOf("Ui3DStageIsolation.SetLayerRecursive", StringComparison.Ordinal) < 0)
                    failures.Add(fileName + ": missing Ui3DStageIsolation.SetLayerRecursive call");
                if (src.IndexOf("Ui3DStageIsolation.ExcludeStageLayerFromWorldCamera", StringComparison.Ordinal) < 0)
                    failures.Add(fileName + ": missing Ui3DStageIsolation.ExcludeStageLayerFromWorldCamera call");
                if (AddLightRegex.IsMatch(src) && src.IndexOf("Ui3DStageIsolation.IsolateLight", StringComparison.Ordinal) < 0)
                    failures.Add(fileName + ": creates Light(s) but is missing Ui3DStageIsolation.IsolateLight call");

                Point3 origin = ParseStageOrigin(src, fileName);
                if (origin.Y > MaxStageOriginY)
                {
                    failures.Add(fileName + ": StageOrigin.y ("
                        + origin.Y.ToString("F1", CultureInfo.InvariantCulture)
                        + ") must be <= "
                        + MaxStageOriginY.ToString("F1", CultureInfo.InvariantCulture));
                }
                origins.Add(new KeyValuePair<string, Point3>(fileName, origin));
            }

            for (int i = 0; i < origins.Count; i++)
            {
                for (int j = i + 1; j < origins.Count; j++)
                {
                    float dist = origins[i].Value.DistanceTo(origins[j].Value);
                    if (dist < MinPairwiseStageDistance)
                    {
                        failures.Add("StageOrigin distance between " + origins[i].Key + " and " + origins[j].Key
                            + " is " + dist.ToString("F1", CultureInfo.InvariantCulture)
                            + " (< " + MinPairwiseStageDistance.ToString("F1", CultureInfo.InvariantCulture) + ")");
                    }
                }
            }

            Assert.IsEmpty(failures,
                "UI 3D stage isolation verification failures (" + failures.Count + "):\n"
                + string.Join("\n", failures));
        }

        [Test]
        public void Hero3DInspectionStage_SyncsLayerBeforeEveryRender_AndHasZeroBrokenUnicodeIcons()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string uiDir = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI");

            string heroPath = Path.Combine(uiDir, "Hero3DInspectionStage.cs");
            Assert.IsTrue(File.Exists(heroPath), "Hero3DInspectionStage.cs missing: " + heroPath);
            string heroSrc = File.ReadAllText(heroPath);

            string beginLightsBody = ExtractMethodBody(
                heroSrc,
                @"\bbool\s+BeginStageLights\s*\(\s*\)",
                "Hero3DInspectionStage.cs");
            StringAssert.Contains("Ui3DStageIsolation.SetLayerRecursive(_stageRoot)", beginLightsBody,
                "Hero3DInspectionStage.BeginStageLights() must sync _stageRoot layers before every render.");

            var filesToScan = new List<string>(SevenStageFileNames.Length + 1);
            filesToScan.Add("Ui3DStageIsolation.cs");
            for (int i = 0; i < SevenStageFileNames.Length; i++)
                filesToScan.Add(SevenStageFileNames[i]);

            var iconViolations = new List<string>();
            for (int f = 0; f < filesToScan.Count; f++)
            {
                string fileName = filesToScan[f];
                string path = Path.Combine(uiDir, fileName);
                Assert.IsTrue(File.Exists(path), fileName + " missing: " + path);

                string[] lines = File.ReadAllLines(path);
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string line = lines[lineIdx];
                    for (int k = 0; k < line.Length; k++)
                    {
                        int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                            ? char.ConvertToUtf32(line, k++)
                            : line[k];
                        if (IsForbiddenIconCodePoint(cp))
                        {
                            iconViolations.Add(fileName + ":" + (lineIdx + 1) + " U+" + cp.ToString("X4", CultureInfo.InvariantCulture));
                        }
                    }
                }
            }

            Assert.IsEmpty(iconViolations,
                "Forbidden Unicode emoji/icon glyphs found in UI 3D stage isolation files (" + iconViolations.Count + "):\n"
                + string.Join("\n", iconViolations));
        }
    }
}
