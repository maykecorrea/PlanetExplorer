using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class SpaceScreenClutterRemovedTests
    {
        private static string ResolveAssetsRoot()
        {
            var seeds = new[]
            {
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory
            };

            foreach (string seed in seeds)
            {
                string dir = seed;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(candidate))
                        return candidate;

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts", "Core")))
                        return direct;

                    dir = Path.GetDirectoryName(dir);
                }
            }

            Assert.Fail("Could not locate Game/Assets directory.");
            return string.Empty;
        }

        private static string ReadAssetFile(params string[] relativeParts)
        {
            string path = ResolveAssetsRoot();
            for (int i = 0; i < relativeParts.Length; i++)
                path = Path.Combine(path, relativeParts[i]);

            Assert.IsTrue(File.Exists(path), $"Missing asset file: {path}");
            return File.ReadAllText(path);
        }

        private static string ReadUssWithoutComments(string fileName)
        {
            string raw = ReadAssetFile("Resources", "UI", fileName);
            return Regex.Replace(raw, @"/\*[\s\S]*?\*/", string.Empty);
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = 0; i < source.Length; i++)
            {
                char ch = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (ch == '\n')
                    {
                        inLineComment = false;
                        sb.Append(ch);
                    }
                    continue;
                }

                if (inBlockComment)
                {
                    if (ch == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (ch == '\n')
                    {
                        sb.Append(ch);
                    }
                    continue;
                }

                if (inVerbatimString)
                {
                    sb.Append(ch);
                    if (ch == '"')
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
                    sb.Append(ch);
                    if (ch == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (inChar)
                {
                    sb.Append(ch);
                    if (ch == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (ch == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (ch == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inVerbatimString = true;
                    sb.Append(ch);
                    sb.Append(next);
                    i++;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    sb.Append(ch);
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    sb.Append(ch);
                    continue;
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }

        private static string ExtractBraceBlock(string code, int openBraceIndex, string label)
        {
            int depth = 0;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = openBraceIndex; i < code.Length; i++)
            {
                char ch = code[i];
                char next = i + 1 < code.Length ? code[i + 1] : '\0';

                if (inVerbatimString)
                {
                    if (ch == '"')
                    {
                        if (next == '"') i++;
                        else inVerbatimString = false;
                    }
                    continue;
                }

                if (inString)
                {
                    if (ch == '\\' && next != '\0') i++;
                    else if (ch == '"') inString = false;
                    continue;
                }

                if (inChar)
                {
                    if (ch == '\\' && next != '\0') i++;
                    else if (ch == '\'') inChar = false;
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inVerbatimString = true;
                    i++;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (ch == '{')
                {
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
            }

            Assert.Fail($"Unclosed brace block for {label}.");
            return string.Empty;
        }

        private static string ExtractClassBody(string sourceNoComments, string className)
        {
            var sig = Regex.Match(
                sourceNoComments,
                @"\bclass\s+" + Regex.Escape(className) + @"\b[^{]*\{");
            Assert.IsTrue(sig.Success, $"Class '{className}' not found.");
            return ExtractBraceBlock(sourceNoComments, sig.Index + sig.Length - 1, $"class {className}");
        }

        private static string ExtractMethodBody(string sourceNoComments, string methodName)
        {
            var sig = Regex.Match(
                sourceNoComments,
                @"\b" + Regex.Escape(methodName) + @"\s*\([^)]*\)\s*\{");
            Assert.IsTrue(sig.Success, $"Method '{methodName}' not found.");
            return ExtractBraceBlock(sourceNoComments, sig.Index + sig.Length - 1, $"method {methodName}");
        }

        private static string ExtractSelectorDeclarations(string ussNoComments, string exactSelector)
        {
            var sb = new StringBuilder();
            var blockRegex = new Regex(@"([^{}]+)\{([^{}]*)\}");
            foreach (Match m in blockRegex.Matches(ussNoComments))
            {
                string[] parts = m.Groups[1].Value.Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (string.Equals(parts[i].Trim(), exactSelector, StringComparison.Ordinal))
                    {
                        sb.Append(m.Groups[2].Value);
                        sb.Append('\n');
                        break;
                    }
                }
            }

            return sb.ToString();
        }

        private static void AssertStartsWithEarlyReturn(string methodBody, string label)
        {
            Assert.IsTrue(
                Regex.IsMatch(methodBody, @"^\{\s*return\s*;"),
                $"{label} must begin with an immediate 'return;' statement.");
        }

        private static void AssertNeverAssignedFlex(string code, string fieldName, string fileLabel)
        {
            string pattern = @"\b" + Regex.Escape(fieldName) + @"\s*\.\s*style\s*\.\s*display\s*=[^;]*\bDisplayStyle\.Flex\b";
            Assert.IsFalse(
                Regex.IsMatch(code, pattern),
                $"{fileLabel}: '{fieldName}.style.display' must never be set to DisplayStyle.Flex.");
        }

        private static void AssertAssignedNone(string code, string fieldName, string fileLabel)
        {
            string pattern = @"\b" + Regex.Escape(fieldName) + @"\s*\.\s*style\s*\.\s*display\s*=\s*DisplayStyle\.None\s*;";
            Assert.IsTrue(
                Regex.IsMatch(code, pattern),
                $"{fileLabel}: '{fieldName}.style.display = DisplayStyle.None;' is required.");
        }

        private static float ParseRequiredFloatAssignment(string block, string identifier, string label)
        {
            var match = Regex.Match(
                block,
                @"\b" + Regex.Escape(identifier) + @"\s*=\s*(\d+(?:\.\d+)?)\s*f?\b");
            Assert.IsTrue(match.Success, $"{label}: numeric assignment for '{identifier}' not found.");
            return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        [Test]
        public void SpaceMonsterSkillUxOverlay_FullscreenCanvasAndCenterSigilDisabled()
        {
            const string label = "SpaceMonsterSkillUxOverlay.cs";
            string code = StripCSharpComments(ReadAssetFile("Scripts", "Presentation", "UI", label));

            string canvasClass = ExtractClassBody(code, "ThreatArchetypeCanvas");
            string canvasCtor = ExtractMethodBody(canvasClass, "ThreatArchetypeCanvas");
            string canvasDraw = ExtractMethodBody(canvasClass, "OnGenerateVisualContent");

            Assert.IsTrue(
                Regex.IsMatch(canvasCtor, @"\bstyle\s*\.\s*display\s*=\s*DisplayStyle\.None\s*;"),
                $"{label}: ThreatArchetypeCanvas constructor must set style.display = DisplayStyle.None.");
            AssertStartsWithEarlyReturn(canvasDraw, $"{label} ThreatArchetypeCanvas.OnGenerateVisualContent");

            AssertNeverAssignedFlex(code, "_threatCanvas", label);
            AssertNeverAssignedFlex(code, "_sigilImg", label);
            AssertAssignedNone(code, "_threatCanvas", label);
            AssertAssignedNone(code, "_sigilImg", label);

            string syncTelegraph = ExtractMethodBody(code, "SyncTelegraph");
            AssertAssignedNone(syncTelegraph, "_threatCanvas", $"{label} SyncTelegraph");
            AssertAssignedNone(syncTelegraph, "_sigilImg", $"{label} SyncTelegraph");

            string uss = ReadUssWithoutComments("SpaceMonsterSkillUx.uss");
            string sigilDecl = ExtractSelectorDeclarations(uss, ".sm-sigil-img");
            Assert.IsFalse(string.IsNullOrWhiteSpace(sigilDecl), "SpaceMonsterSkillUx.uss: .sm-sigil-img selector missing.");
            Assert.IsTrue(
                Regex.IsMatch(sigilDecl, @"(?<![a-zA-Z0-9_-])display\s*:\s*none\s*;", RegexOptions.IgnoreCase),
                "SpaceMonsterSkillUx.uss: .sm-sigil-img must set 'display: none;'.");
        }

        [Test]
        public void SpaceShipSkillUxOverlay_FullscreenArchetypeCanvasDisabled()
        {
            const string label = "SpaceShipSkillUxOverlay.cs";
            string code = StripCSharpComments(ReadAssetFile("Scripts", "Presentation", "UI", label));

            string canvasClass = ExtractClassBody(code, "ArchetypeCanvasElement");
            string canvasCtor = ExtractMethodBody(canvasClass, "ArchetypeCanvasElement");
            string canvasDraw = ExtractMethodBody(canvasClass, "OnGenerateVisualContent");

            Assert.IsTrue(
                Regex.IsMatch(canvasCtor, @"\bstyle\s*\.\s*display\s*=\s*DisplayStyle\.None\s*;"),
                $"{label}: ArchetypeCanvasElement constructor must set style.display = DisplayStyle.None.");
            AssertStartsWithEarlyReturn(canvasDraw, $"{label} ArchetypeCanvasElement.OnGenerateVisualContent");

            var fieldMatches = Regex.Matches(code, @"\bArchetypeCanvasElement\s+([A-Za-z_][A-Za-z0-9_]*)\s*;");
            Assert.GreaterOrEqual(fieldMatches.Count, 1, $"{label}: no ArchetypeCanvasElement field found.");

            string syncBody = ExtractMethodBody(code, "Sync");
            foreach (Match m in fieldMatches)
            {
                string fieldName = m.Groups[1].Value;
                AssertNeverAssignedFlex(code, fieldName, label);
                AssertAssignedNone(syncBody, fieldName, $"{label} Sync");
            }
        }

        [Test]
        public void SpaceFlightHudOverlay_BlindingFullscreenEffectsDisabled()
        {
            const string label = "SpaceFlightHudOverlay.cs";
            string code = StripCSharpComments(ReadAssetFile("Scripts", "Presentation", "UI", label));

            string turboClass = ExtractClassBody(code, "TurboTimeDistortionElement");
            string turboCtor = ExtractMethodBody(turboClass, "TurboTimeDistortionElement");
            string turboDraw = ExtractMethodBody(turboClass, "OnGenerateVisualContent");

            Assert.IsTrue(
                Regex.IsMatch(turboCtor, @"\bstyle\s*\.\s*display\s*=\s*DisplayStyle\.None\s*;"),
                $"{label}: TurboTimeDistortionElement constructor must set style.display = DisplayStyle.None.");
            AssertStartsWithEarlyReturn(turboDraw, $"{label} TurboTimeDistortionElement.OnGenerateVisualContent");

            string[] requiredElementNames =
            {
                "SolarLensFlareBloom",
                "WormholePortalPulse",
                "WormholeLightFlash",
                "SpaceMineBlastRingOuter",
                "SpaceMineBlastRingInner"
            };
            foreach (string elementName in requiredElementNames)
            {
                StringAssert.Contains(
                    $"\"{elementName}\"",
                    code,
                    $"{label}: expected element name \"{elementName}\" not found.");
            }

            string[] disabledFields =
            {
                "_solarLensFlareEl",
                "_wormholePortalPulseEl",
                "_wormholeLightFlashEl",
                "_mineBlastRingOuter",
                "_mineBlastRingInner",
                "_smDebuffScreenFx",
                "_turboTimeCanvas"
            };
            foreach (string fieldName in disabledFields)
            {
                AssertNeverAssignedFlex(code, fieldName, label);
                AssertAssignedNone(code, fieldName, label);
            }
        }

        [Test]
        public void SpaceMonsters3D_CastSigilAndGiantCloudBlobsRemovedOrSubtle()
        {
            const string label = "SpaceFlightWorld3DController.SpaceMonsters.cs";
            string code = StripCSharpComments(ReadAssetFile("Scripts", "Presentation", label));

            Assert.IsFalse(
                Regex.IsMatch(code, @"\bCastSigilGo\s*\.\s*SetActive\s*\(\s*true\s*\)"),
                $"{label}: CastSigilGo must never be activated.");
            Assert.IsFalse(
                Regex.IsMatch(code, @"\bsigilGo\s*\.\s*SetActive\s*\(\s*true\s*\)"),
                $"{label}: sigilGo must never be activated.");

            string zoneMethod = ExtractMethodBody(code, "SpawnSmZoneVfx");
            StringAssert.Contains("\"SmCloudZone\"", zoneMethod, $"{label}: SpawnSmZoneVfx must create SmCloudZone.");

            float outerPeakAlpha = ParseRequiredFloatAssignment(zoneMethod, "OuterPeakAlpha", $"{label} SpawnSmZoneVfx");
            float innerPeakAlpha = ParseRequiredFloatAssignment(zoneMethod, "InnerPeakAlpha", $"{label} SpawnSmZoneVfx");

            Assert.GreaterOrEqual(outerPeakAlpha, 0f, "OuterPeakAlpha must be non-negative.");
            Assert.LessOrEqual(outerPeakAlpha, 0.08f, $"SmCloudZone OuterPeakAlpha ({outerPeakAlpha}) must be <= 0.08.");
            Assert.GreaterOrEqual(innerPeakAlpha, 0f, "InnerPeakAlpha must be non-negative.");
            Assert.LessOrEqual(innerPeakAlpha, 0.08f, $"SmCloudZone InnerPeakAlpha ({innerPeakAlpha}) must be <= 0.08.");
        }

        [Test]
        public void SpaceExplosions_HaveCameraDistanceFadeAndTamedBloom()
        {
            const string vfxLabel = "SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs";
            string vfxCode = StripCSharpComments(ReadAssetFile("Scripts", "Presentation", vfxLabel));
            string tickBody = ExtractMethodBody(vfxCode, "TickTransientSpaceVfx");

            Assert.IsTrue(
                Regex.IsMatch(tickBody, @"\b(?:cam\.transform\.position|camPos)\b"),
                $"{vfxLabel}: TickTransientSpaceVfx must compute camera position for near-camera explosion fade.");
            Assert.IsTrue(
                Regex.IsMatch(tickBody, @"\b(?:Vector3\.Distance|sqrMagnitude)\b"),
                $"{vfxLabel}: TickTransientSpaceVfx must measure distance from camera.");
            Assert.GreaterOrEqual(
                Regex.Matches(tickBody, @"\bMathf\.(?:Clamp01|InverseLerp|SmoothStep)\b").Count,
                2,
                $"{vfxLabel}: TickTransientSpaceVfx must apply a clamped near-camera fade factor.");
            Assert.IsTrue(
                Regex.IsMatch(tickBody, @"\.enabled\s*=|\bSetActive\s*\("),
                $"{vfxLabel}: TickTransientSpaceVfx must cull/disable VFX renderers when faded near the camera.");

            const string bloomLabel = "BiomeVisualPolishUtility.cs";
            string bloomCode = StripCSharpComments(ReadAssetFile("Scripts", "Presentation", "Environment", bloomLabel));
            var caseMatch = Regex.Match(
                bloomCode,
                @"\bcase\s+BiomePostPreset\.SpaceFlight\s*:([\s\S]*?)\bbreak\s*;");
            Assert.IsTrue(caseMatch.Success, $"{bloomLabel}: BiomePostPreset.SpaceFlight case block not found.");

            string spaceCase = caseMatch.Groups[1].Value;
            float bloomThreshold = ParseRequiredFloatAssignment(spaceCase, "bloomThreshold", $"{bloomLabel} SpaceFlight");
            float bloomIntensity = ParseRequiredFloatAssignment(spaceCase, "bloomIntensity", $"{bloomLabel} SpaceFlight");

            Assert.GreaterOrEqual(
                bloomThreshold,
                1.20f,
                $"{bloomLabel}: SpaceFlight bloomThreshold ({bloomThreshold}) must be >= 1.20f.");
            Assert.LessOrEqual(
                bloomIntensity,
                0.25f,
                $"{bloomLabel}: SpaceFlight bloomIntensity ({bloomIntensity}) must be <= 0.25f.");
        }
    }
}
