using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class AllShipsHollywoodPbrTests
    {
        private static readonly byte[] PngSignature =
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A
        };

        private static readonly string[] AllShipPbrPrefixes =
        {
            "Textures/Ships/ship_cosmic_base",
            "Textures/Ships/enemy_space_fighter",
            "Textures/Ships/enemy_space_heavy",
            "Textures/Ships/enemy_space_sniper",
            "Textures/Ships/Armada/ship_anu_ark_planetary",
            "Textures/Ships/Armada/ship_anu_astrolabe_frigate",
            "Textures/Ships/Armada/ship_anu_missile_cruiser",
            "Textures/Ships/Armada/ship_anu_solar_interceptor",
            "Textures/Ships/Armada/ship_anu_ziggurat_battlecruiser",
            "Textures/Ships/Armada/ship_archon_lightning_lance",
            "Textures/Ships/Armada/ship_archon_siege_dreadnought",
            "Textures/Ships/Armada/ship_archon_singularity_leviathan",
            "Textures/Ships/Armada/ship_archon_world_eater",
            "Textures/Hangar/hangar_prop_starfighter"
        };

        private static readonly string[] PbrSuffixes =
        {
            "albedo",
            "metallic",
            "normal",
            "emissive"
        };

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

            Assert.Fail("Could not locate Game/Assets.");
            return string.Empty;
        }

        private static string ReadAssetText(params string[] relativeParts)
        {
            string fullPath = ResolveAssetsRoot();
            for (int i = 0; i < relativeParts.Length; i++)
                fullPath = Path.Combine(fullPath, relativeParts[i]);

            Assert.IsTrue(File.Exists(fullPath), "Missing file: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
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

        private static string ExtractMethodBody(string sourceNoComments, string methodName)
        {
            var sig = Regex.Match(
                sourceNoComments,
                @"\b" + Regex.Escape(methodName) + @"\s*\([^)]*\)\s*\{");
            Assert.IsTrue(sig.Success, "Method not found: " + methodName);

            int start = sig.Index + sig.Length - 1;
            return ExtractBalancedBlock(sourceNoComments, start, methodName);
        }

        private static string ExtractBalancedBlock(string text, int openBraceIndex, string label)
        {
            Assert.GreaterOrEqual(openBraceIndex, 0, "Missing opening brace for: " + label);
            Assert.AreEqual('{', text[openBraceIndex], "Expected opening brace for: " + label);

            int depth = 0;
            for (int i = openBraceIndex; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return text.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
            }

            Assert.Fail("Unclosed brace block: " + label);
            return string.Empty;
        }

        private static string ExtractBalancedParens(string text, int openParenIndex, string label)
        {
            Assert.GreaterOrEqual(openParenIndex, 0, "Missing opening paren for: " + label);
            Assert.AreEqual('(', text[openParenIndex], "Expected opening paren for: " + label);

            int depth = 0;
            for (int i = openParenIndex; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '(') depth++;
                else if (ch == ')')
                {
                    depth--;
                    if (depth == 0)
                        return text.Substring(openParenIndex + 1, i - openParenIndex - 1);
                }
            }

            Assert.Fail("Unclosed paren list: " + label);
            return string.Empty;
        }

        private static List<string> SplitTopLevelArgs(string argList)
        {
            var args = new List<string>();
            int parenDepth = 0;
            int braceDepth = 0;
            bool inString = false;
            int start = 0;

            for (int i = 0; i < argList.Length; i++)
            {
                char ch = argList[i];
                char next = i + 1 < argList.Length ? argList[i + 1] : '\0';

                if (inString)
                {
                    if (ch == '\\' && next != '\0')
                    {
                        i++;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                }
                else if (ch == '(')
                {
                    parenDepth++;
                }
                else if (ch == ')')
                {
                    parenDepth--;
                }
                else if (ch == '{')
                {
                    braceDepth++;
                }
                else if (ch == '}')
                {
                    braceDepth--;
                }
                else if (ch == ',' && parenDepth == 0 && braceDepth == 0)
                {
                    args.Add(argList.Substring(start, i - start).Trim());
                    start = i + 1;
                }
            }

            if (start <= argList.Length)
                args.Add(argList.Substring(start).Trim());

            return args;
        }

        private static float ParseFloat(string literal)
        {
            return float.Parse(literal.Trim().TrimEnd('f', 'F'), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static float ResolveNumericOrConst(string scopeCode, string fallbackCode, string token, string label)
        {
            string trimmed = token.Trim();
            if (Regex.IsMatch(trimmed, @"^-?\d+(?:\.\d+)?f?$", RegexOptions.IgnoreCase))
                return ParseFloat(trimmed);

            string pattern = @"\bconst\s+float\s+" + Regex.Escape(trimmed) + @"\s*=\s*(-?\d+(?:\.\d+)?)\s*f?\s*;";
            Match match = Regex.Match(scopeCode, pattern);
            if (!match.Success && !string.IsNullOrEmpty(fallbackCode))
                match = Regex.Match(fallbackCode, pattern);

            Assert.IsTrue(match.Success, "Could not resolve float token '" + trimmed + "' for " + label);
            return ParseFloat(match.Groups[1].Value);
        }

        private static int ReadBigEndianInt32(byte[] data, int offset)
        {
            return (data[offset] << 24)
                 | (data[offset + 1] << 16)
                 | (data[offset + 2] << 8)
                 | data[offset + 3];
        }

        private static string CollectCalledRestoreHelpers(string fullCode, string entryMethodName)
        {
            var sb = new StringBuilder();
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<string>();
            queue.Enqueue(entryMethodName);
            visited.Add(entryMethodName);

            while (queue.Count > 0)
            {
                string name = queue.Dequeue();
                string body = ExtractMethodBody(fullCode, name);
                sb.AppendLine(body);

                foreach (Match call in Regex.Matches(body, @"\b(Restore[A-Za-z0-9_]+)\s*\(\s*\)\s*;"))
                {
                    string helperName = call.Groups[1].Value;
                    if (visited.Add(helperName))
                        queue.Enqueue(helperName);
                }
            }

            return sb.ToString();
        }

        private static void AssertSavesAndRestoresRenderSettings(string saveScope, string restoreScope, string context, params string[] properties)
        {
            for (int i = 0; i < properties.Length; i++)
            {
                string prop = properties[i];
                var saveMatch = Regex.Match(
                    saveScope,
                    @"([A-Za-z_][A-Za-z0-9_]*)\s*=\s*RenderSettings\." + Regex.Escape(prop) + @"\s*;");
                Assert.IsTrue(saveMatch.Success, context + " must save RenderSettings." + prop + ".");

                string savedField = saveMatch.Groups[1].Value;
                var restoreMatch = Regex.Match(
                    restoreScope,
                    @"RenderSettings\." + Regex.Escape(prop) + @"\s*=\s*" + Regex.Escape(savedField) + @"\s*;");
                Assert.IsTrue(restoreMatch.Success, context + " must restore RenderSettings." + prop + " from " + savedField + ".");
            }
        }

        [Test]
        public void All14ShipPbrSets_ExistValidPngsAndCompressionQuality100()
        {
            Assert.AreEqual(14, AllShipPbrPrefixes.Length, "Expected exactly 14 ship PBR texture sets.");

            string resourcesRoot = Path.Combine(ResolveAssetsRoot(), "Resources");
            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            var guidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
            var qualityRegex = new Regex(@"^\s*compressionQuality:\s*(\d+)\s*$", RegexOptions.Multiline);

            for (int p = 0; p < AllShipPbrPrefixes.Length; p++)
            {
                string prefix = AllShipPbrPrefixes[p];
                string relDir = prefix.Replace('/', Path.DirectorySeparatorChar);

                for (int s = 0; s < PbrSuffixes.Length; s++)
                {
                    string suffix = PbrSuffixes[s];
                    string pngPath = Path.Combine(resourcesRoot, relDir + "_" + suffix + ".png");
                    string label = prefix + "_" + suffix + ".png";

                    Assert.IsTrue(File.Exists(pngPath), "Missing texture: " + pngPath);

                    byte[] bytes = File.ReadAllBytes(pngPath);
                    Assert.Greater(bytes.Length, 10 * 1024, "Texture is unexpectedly small (<= 10KB): " + label);
                    Assert.GreaterOrEqual(bytes.Length, 24, "Texture truncated before IHDR: " + label);

                    for (int b = 0; b < PngSignature.Length; b++)
                        Assert.AreEqual(PngSignature[b], bytes[b], "Invalid PNG signature in " + label);

                    string ihdr = Encoding.ASCII.GetString(bytes, 12, 4);
                    Assert.AreEqual("IHDR", ihdr, "Missing IHDR chunk in " + label);

                    int width = ReadBigEndianInt32(bytes, 16);
                    int height = ReadBigEndianInt32(bytes, 20);
                    Assert.GreaterOrEqual(width, 512, "Unexpectedly small width in " + label);
                    Assert.GreaterOrEqual(height, 512, "Unexpectedly small height in " + label);

                    string metaPath = pngPath + ".meta";
                    Assert.IsTrue(File.Exists(metaPath), "Missing .meta file: " + metaPath);
                    string metaText = File.ReadAllText(metaPath, Encoding.UTF8);

                    Match guidMatch = guidRegex.Match(metaText);
                    Assert.IsTrue(guidMatch.Success, "Missing valid lowercase 32-hex guid in " + metaPath);
                    string guid = guidMatch.Groups[1].Value;
                    Assert.IsTrue(seenGuids.Add(guid), "Duplicate GUID detected across ship PBR textures: " + guid + " (" + label + ")");

                    MatchCollection qualityMatches = qualityRegex.Matches(metaText);
                    Assert.GreaterOrEqual(qualityMatches.Count, 1, "Missing compressionQuality entries in " + metaPath);
                    foreach (Match qm in qualityMatches)
                    {
                        Assert.AreEqual("100", qm.Groups[1].Value,
                            "Expected compressionQuality: 100 in " + label + ".meta, found " + qm.Groups[1].Value + ".");
                    }
                }
            }

            Assert.AreEqual(56, seenGuids.Count, "Expected 56 unique GUIDs across 14 ship PBR sets (4 maps each).");
        }

        [Test]
        public void SpaceFlightWorld3DController_ClampsCubemapAndSavesReflectionIntensity()
        {
            string code = StripCSharpComments(ReadAssetText("Scripts", "Presentation", "SpaceFlightWorld3DController.cs"));
            string cubeBody = ExtractMethodBody(code, "BuildOrGetSpaceStudioEnvironmentCubemap");

            StringAssert.Contains("SpaceStudioEnvironment_HDR", cubeBody,
                "BuildOrGetSpaceStudioEnvironmentCubemap must build SpaceStudioEnvironment_HDR.");
            Assert.IsFalse(Regex.IsMatch(cubeBody, @"\b8\.5f?\b"),
                "SpaceStudioEnvironment_HDR must not retain the 8.5f sunDisc HDR spike.");
            Assert.IsFalse(Regex.IsMatch(cubeBody, @"\b3\.02f?\b"),
                "SpaceStudioEnvironment_HDR must not retain 3.02 HDR star spikes.");

            MatchCollection sunPowMatches = Regex.Matches(
                cubeBody,
                @"Mathf\.Pow\s*\(\s*sunDot\s*,\s*[^)]+\)\s*\*\s*([A-Za-z_][A-Za-z0-9_]*|\d+(?:\.\d+)?f?)");
            Assert.GreaterOrEqual(sunPowMatches.Count, 2,
                "Expected sunCorona and sunDisc Mathf.Pow(sunDot, ...) terms in SpaceStudioEnvironment_HDR.");
            foreach (Match m in sunPowMatches)
            {
                float mult = ResolveNumericOrConst(cubeBody, code, m.Groups[1].Value, "sunDot term");
                Assert.LessOrEqual(mult, 1.35f,
                    "SpaceStudioEnvironment_HDR sun term exceeds 1.35f cap: " + mult.ToString(CultureInfo.InvariantCulture));
            }

            string[] channels = { "r", "g", "b" };
            for (int i = 0; i < channels.Length; i++)
            {
                string ch = channels[i];
                var clampMatch = Regex.Match(
                    cubeBody,
                    @"Mathf\.(?:Clamp|Min)\s*\(\s*" + ch + @"\s*,(?:\s*\d+(?:\.\d+)?f?\s*,)?\s*([A-Za-z_][A-Za-z0-9_]*|\d+(?:\.\d+)?f?)\s*\)");
                Assert.IsTrue(clampMatch.Success,
                    "SpaceStudioEnvironment_HDR must explicitly clamp channel '" + ch + "' with Mathf.Clamp or Mathf.Min.");
                float cap = ResolveNumericOrConst(cubeBody, code, clampMatch.Groups[1].Value, "channel " + ch + " clamp");
                Assert.LessOrEqual(cap, 1.35f,
                    "SpaceStudioEnvironment_HDR channel '" + ch + "' clamp must be <= 1.35f.");
            }

            string restoreBody = ExtractMethodBody(code, "RestoreSpaceEnvironmentAndCamera");
            AssertSavesAndRestoresRenderSettings(
                code,
                restoreBody,
                "SpaceFlightWorld3DController",
                "reflectionIntensity",
                "ambientIntensity");

            MatchCollection reflSetMatches = Regex.Matches(
                code,
                @"\bRenderSettings\.reflectionIntensity\s*=\s*(\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.GreaterOrEqual(reflSetMatches.Count, 1,
                "SpaceFlightWorld3DController must explicitly assign RenderSettings.reflectionIntensity.");
            foreach (Match m in reflSetMatches)
            {
                float val = ParseFloat(m.Groups[1].Value);
                Assert.Greater(val, 0f, "SpaceFlightWorld3DController reflectionIntensity must stay positive.");
                Assert.LessOrEqual(val, 0.90f,
                    "SpaceFlightWorld3DController reflectionIntensity must be <= 0.90f.");
            }

            string onDisableBody = ExtractMethodBody(code, "OnDisable");
            string onDestroyBody = ExtractMethodBody(code, "OnDestroy");
            StringAssert.Contains("RestoreSpaceEnvironmentAndCamera();", onDisableBody,
                "OnDisable must call RestoreSpaceEnvironmentAndCamera.");
            StringAssert.Contains("RestoreSpaceEnvironmentAndCamera();", onDestroyBody,
                "OnDestroy must call RestoreSpaceEnvironmentAndCamera.");

            string buildLightingBody = ExtractMethodBody(code, "BuildSpaceLighting");
            int dirIdx = buildLightingBody.IndexOf("\"SpaceDirectionalKeyLight\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(dirIdx, 0, "Missing SpaceDirectionalKeyLight in BuildSpaceLighting.");
            string dirSlice = buildLightingBody.Substring(dirIdx);
            int nextDirIdx = dirSlice.IndexOf("\"SpaceDirectionalRimLight\"", StringComparison.Ordinal);
            if (nextDirIdx > 0) dirSlice = dirSlice.Substring(0, nextDirIdx);

            var dirIntensityMatch = Regex.Match(dirSlice, @"\.intensity\s*=\s*(\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(dirIntensityMatch.Success, "Missing intensity assignment for SpaceDirectionalKeyLight.");
            Assert.LessOrEqual(ParseFloat(dirIntensityMatch.Groups[1].Value), 1.4f,
                "SpaceDirectionalKeyLight intensity must be <= 1.4f.");

            int hullIdx = code.IndexOf("\"ShipHullKeyLight\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(hullIdx, 0, "Missing ShipHullKeyLight in SpaceFlightWorld3DController.");
            string hullSlice = code.Substring(hullIdx, Math.Min(600, code.Length - hullIdx));
            int nextGoIdx = hullSlice.IndexOf("new GameObject(", 1, StringComparison.Ordinal);
            if (nextGoIdx > 0) hullSlice = hullSlice.Substring(0, nextGoIdx);

            var hullIntensityMatch = Regex.Match(hullSlice, @"\.intensity\s*=\s*(\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(hullIntensityMatch.Success, "Missing intensity assignment for ShipHullKeyLight.");
            Assert.LessOrEqual(ParseFloat(hullIntensityMatch.Groups[1].Value), 1.4f,
                "ShipHullKeyLight intensity must be <= 1.4f.");
        }

        [Test]
        public void HangarInteriorRuntimeController_RestoresRenderSettingsAndCalibratesPadLights()
        {
            string code = StripCSharpComments(ReadAssetText("Scripts", "Presentation", "HangarInteriorRuntimeController.cs"));
            string ensureLightsBody = ExtractMethodBody(code, "EnsureLightsAndAtmosphereVfx");
            string onDisableRestore = CollectCalledRestoreHelpers(code, "OnDisable");
            string onDestroyRestore = CollectCalledRestoreHelpers(code, "OnDestroy");

            string[] requiredProps =
            {
                "ambientMode",
                "ambientLight",
                "ambientSkyColor",
                "ambientEquatorColor",
                "ambientGroundColor",
                "ambientIntensity",
                "defaultReflectionMode",
                "customReflectionTexture",
                "reflectionIntensity"
            };

            AssertSavesAndRestoresRenderSettings(ensureLightsBody, onDisableRestore, "Hangar OnDisable", requiredProps);
            AssertSavesAndRestoresRenderSettings(ensureLightsBody, onDestroyRestore, "Hangar OnDestroy", requiredProps);

            var reflMatch = Regex.Match(
                ensureLightsBody,
                @"\bRenderSettings\.reflectionIntensity\s*=\s*(\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(reflMatch.Success, "EnsureLightsAndAtmosphereVfx must set RenderSettings.reflectionIntensity.");
            Assert.Greater(ParseFloat(reflMatch.Groups[1].Value), 0f, "Hangar reflectionIntensity must be > 0.");
            Assert.LessOrEqual(ParseFloat(reflMatch.Groups[1].Value), 0.90f,
                "Hangar RenderSettings.reflectionIntensity must be <= 0.90f.");

            var probeMatch = Regex.Match(
                ensureLightsBody,
                @"AttachHangarReflectionProbe\s*\([^;]*?\bintensity\s*:\s*(\d+(?:\.\d+)?)\s*f?",
                RegexOptions.Singleline);
            Assert.IsTrue(probeMatch.Success, "Missing AttachHangarReflectionProbe intensity argument.");
            Assert.LessOrEqual(ParseFloat(probeMatch.Groups[1].Value), 0.95f,
                "AttachHangarReflectionProbe intensity must be <= 0.95f.");

            string rigBody = ExtractMethodBody(code, "BuildHeroShipPadShowcaseRig");
            var keySpotMatch = Regex.Match(
                rigBody,
                @"AddSpotLight\s*\([^;]*?""L_HeroPadKeySpot""[^;]*?\bintensity\s*:\s*(\d+(?:\.\d+)?)\s*f?",
                RegexOptions.Singleline);
            Assert.IsTrue(keySpotMatch.Success, "Missing L_HeroPadKeySpot AddSpotLight intensity argument.");
            Assert.LessOrEqual(ParseFloat(keySpotMatch.Groups[1].Value), 26f,
                "L_HeroPadKeySpot intensity must be <= 26f.");

            string matBody = ExtractMethodBody(code, "ApplyHangarPbrMaterialsFromManifest");
            var sfSmoothMatch = Regex.Match(
                matBody,
                @"float\s+sm\s*=\s*isStarfighterMat\s*\?\s*(\d+(?:\.\d+)?)\s*f?");
            Assert.IsTrue(sfSmoothMatch.Success, "Missing isStarfighterMat _Smoothness assignment.");
            Assert.LessOrEqual(ParseFloat(sfSmoothMatch.Groups[1].Value), 0.68f,
                "isStarfighterMat _Smoothness must be <= 0.68f.");

            var sfEmiMatch = Regex.Match(
                matBody,
                @"float\s+emiScale\s*=\s*isStarfighterMat\s*\?\s*(\d+(?:\.\d+)?)\s*f?");
            Assert.IsTrue(sfEmiMatch.Success, "Missing isStarfighterMat _EmissionColor scale assignment.");
            Assert.LessOrEqual(ParseFloat(sfEmiMatch.Groups[1].Value), 0.78f,
                "isStarfighterMat _EmissionColor multiplier must be <= 0.78f.");
            StringAssert.Contains("SetColor(\"_EmissionColor\", Color.white * emiScale)", matBody,
                "ApplyHangarPbrMaterialsFromManifest must apply emiScale to _EmissionColor.");
        }

        [Test]
        public void EnemyGuardsAndPlanetEntry_ApplyShipPbrTexturesTamed()
        {
            string code = StripCSharpComments(
                ReadAssetText("Scripts", "Presentation", "SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs"));
            string applyBody = ExtractMethodBody(code, "ApplyShipPbrTextures");

            var bumpMatch = Regex.Match(
                applyBody,
                @"SetFloat\s*\(\s*""_BumpScale""\s*,\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.IsTrue(bumpMatch.Success, "Missing _BumpScale assignment in ApplyShipPbrTextures.");
            Assert.LessOrEqual(ParseFloat(bumpMatch.Groups[1].Value), 0.90f,
                "ApplyShipPbrTextures _BumpScale must be <= 0.90f.");

            int metIdx = applyBody.IndexOf("if (metallic != null)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(metIdx, 0, "Missing metallic != null branch in ApplyShipPbrTextures.");
            string metBlock = ExtractBalancedBlock(applyBody, applyBody.IndexOf('{', metIdx), "if (metallic != null)");

            var smoothMatch = Regex.Match(
                metBlock,
                @"SetFloat\s*\(\s*""_Smoothness""\s*,\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.IsTrue(smoothMatch.Success, "Missing _Smoothness assignment in metallic branch of ApplyShipPbrTextures.");
            Assert.LessOrEqual(ParseFloat(smoothMatch.Groups[1].Value), 0.68f,
                "ApplyShipPbrTextures _Smoothness must be <= 0.68f.");

            var emiMatch = Regex.Match(
                applyBody,
                @"SetColor\s*\(\s*""_EmissionColor""\s*,\s*Color\.white\s*\*\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.IsTrue(emiMatch.Success, "Missing _EmissionColor multiplier in ApplyShipPbrTextures.");
            Assert.LessOrEqual(ParseFloat(emiMatch.Groups[1].Value), 0.75f,
                "ApplyShipPbrTextures _EmissionColor multiplier must be <= 0.75f.");

            int fallbackIdx = code.IndexOf("\"EnemyGuardFallback_", StringComparison.Ordinal);
            Assert.GreaterOrEqual(fallbackIdx, 0, "Missing EnemyGuardFallback_ section.");
            string fallbackSlice = code.Substring(fallbackIdx, Math.Min(900, code.Length - fallbackIdx));
            var fbEmiMatch = Regex.Match(
                fallbackSlice,
                @"SetColor\s*\(\s*""_EmissionColor""\s*,[^;]*?\*\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.IsTrue(fbEmiMatch.Success, "Missing fallback enemy guard _EmissionColor multiplier.");
            Assert.LessOrEqual(ParseFloat(fbEmiMatch.Groups[1].Value), 0.85f,
                "Fallback enemy guard _EmissionColor multiplier must be <= 0.85f.");
        }

        [Test]
        public void PlayableShipVisualHelper_MultiMatAndHoloTamed()
        {
            string code = StripCSharpComments(ReadAssetText("Scripts", "Presentation", "PlayableShipVisualHelper.cs"));
            string applyBody = ExtractMethodBody(code, "ApplyShipMaterials");

            int holoIdx = applyBody.IndexOf("if (lockedHologram)", StringComparison.Ordinal);
            int pbrIdx = applyBody.IndexOf("if (!string.IsNullOrEmpty(def.PbrTexturePrefix))", StringComparison.Ordinal);
            Assert.GreaterOrEqual(holoIdx, 0, "Missing lockedHologram branch in ApplyShipMaterials.");
            Assert.Greater(pbrIdx, holoIdx, "Expected PBR branch after lockedHologram branch.");

            string holoBody = applyBody.Substring(holoIdx, pbrIdx - holoIdx);
            MatchCollection holoSmoothMatches = Regex.Matches(
                holoBody,
                @"SetFloat\s*\(\s*""_Smoothness""\s*,\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.GreaterOrEqual(holoSmoothMatches.Count, 2,
                "Expected metallic and fallback _Smoothness assignments in lockedHologram branch.");
            foreach (Match m in holoSmoothMatches)
            {
                Assert.LessOrEqual(ParseFloat(m.Groups[1].Value), 0.68f,
                    "lockedHologram _Smoothness must be <= 0.68f.");
            }

            MatchCollection holoEmiMatches = Regex.Matches(
                holoBody,
                @"SetColor\s*\(\s*""_EmissionColor""\s*,[^;]*?\*\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.GreaterOrEqual(holoEmiMatches.Count, 1,
                "Expected _EmissionColor multiplier in lockedHologram branch.");
            foreach (Match m in holoEmiMatches)
            {
                Assert.LessOrEqual(ParseFloat(m.Groups[1].Value), 0.75f,
                    "lockedHologram _EmissionColor multiplier must be <= 0.75f.");
            }

            int pbrEnd = applyBody.IndexOf("foreach (var r in model.GetComponentsInChildren", pbrIdx, StringComparison.Ordinal);
            Assert.Greater(pbrEnd, pbrIdx, "Missing end of PBR branch in ApplyShipMaterials.");
            string multiMatBody = applyBody.Substring(pbrEnd);

            MatchCollection aceCalls = Regex.Matches(multiMatBody, @"\bMakeAceMat\s*\(");
            Assert.GreaterOrEqual(aceCalls.Count, 15,
                "Expected all multi-material MakeAceMat definitions in ApplyShipMaterials.");

            for (int i = 0; i < aceCalls.Count; i++)
            {
                int openParen = aceCalls[i].Index + aceCalls[i].Length - 1;
                string argText = ExtractBalancedParens(multiMatBody, openParen, "MakeAceMat#" + i);
                List<string> args = SplitTopLevelArgs(argText);
                Assert.GreaterOrEqual(args.Count, 8, "Unexpected MakeAceMat argument count at call #" + i);

                string matLabel = args[1];
                float metallic = ParseFloat(args[3]);
                float smoothness = ParseFloat(args[4]);
                float emission = ParseFloat(args[6]);
                bool isDielectricGlassOrGlow = metallic < 0.30f
                    && (matLabel.IndexOf("Canopy", StringComparison.OrdinalIgnoreCase) >= 0
                        || matLabel.IndexOf("Amethyst", StringComparison.OrdinalIgnoreCase) >= 0
                        || matLabel.IndexOf("Ion", StringComparison.OrdinalIgnoreCase) >= 0
                        || matLabel.IndexOf("CoreGold", StringComparison.OrdinalIgnoreCase) >= 0
                        || matLabel.IndexOf("Corona", StringComparison.OrdinalIgnoreCase) >= 0);

                float maxSmooth = isDielectricGlassOrGlow ? 0.78f : 0.68f;
                Assert.LessOrEqual(smoothness, maxSmooth,
                    string.Format(CultureInfo.InvariantCulture,
                        "MakeAceMat {0} smoothness {1} exceeds {2}.", matLabel, smoothness, maxSmooth));
                Assert.LessOrEqual(emission, 0.75f,
                    string.Format(CultureInfo.InvariantCulture,
                        "MakeAceMat {0} emission {1} exceeds 0.75.", matLabel, emission));
            }
        }
    }
}
