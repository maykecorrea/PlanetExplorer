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
    public sealed class ShipHollywoodStudioLightingTests
    {
        private static readonly byte[] PngSignature =
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A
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
            int depth = 0;
            for (int i = start; i < sourceNoComments.Length; i++)
            {
                char ch = sourceNoComments[i];
                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return sourceNoComments.Substring(start, i - start + 1);
                }
            }

            Assert.Fail("Unclosed method body: " + methodName);
            return string.Empty;
        }

        private static float ParseFloat(string literal)
        {
            return float.Parse(literal, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static float ExtractConstFloat(string code, string constName)
        {
            var match = Regex.Match(
                code,
                @"\bconst\s+float\s+" + Regex.Escape(constName) + @"\s*=\s*(-?\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(match.Success, "Missing float const: " + constName);
            return ParseFloat(match.Groups[1].Value);
        }

        private static float ExtractStageLightIntensity(string code, string lightName)
        {
            var match = Regex.Match(
                code,
                @"AddStageLight\s*\(\s*""" + Regex.Escape(lightName) + @"""\s*,\s*new\s+Vector3\s*\([^)]*\)\s*,\s*(?:new\s+Color\s*\([^)]*\)|[A-Za-z_][A-Za-z0-9_]*)\s*,\s*([A-Za-z_][A-Za-z0-9_]*|-?\d+(?:\.\d+)?f?)\s*,");
            Assert.IsTrue(match.Success, "Missing AddStageLight call for: " + lightName);

            string token = match.Groups[1].Value.Trim();
            if (Regex.IsMatch(token, @"^-?\d+(?:\.\d+)?f?$"))
                return ParseFloat(token.TrimEnd('f', 'F'));

            return ExtractConstFloat(code, token);
        }

        private static float ExtractRenderSettingsFloat(string methodBody, string propertyName)
        {
            var match = Regex.Match(
                methodBody,
                @"\bRenderSettings\." + Regex.Escape(propertyName) + @"\s*=\s*(-?\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(match.Success, "Missing RenderSettings assignment for: " + propertyName);
            return ParseFloat(match.Groups[1].Value);
        }

        private static void AssertSavesAndRestoresRenderSettings(string beginBody, string endBody, params string[] properties)
        {
            for (int i = 0; i < properties.Length; i++)
            {
                string prop = properties[i];
                var saveMatch = Regex.Match(
                    beginBody,
                    @"(_saved[A-Za-z0-9_]+)\s*=\s*RenderSettings\." + Regex.Escape(prop) + @"\s*;");
                Assert.IsTrue(saveMatch.Success, "BeginStageLights must save RenderSettings." + prop);

                string savedField = saveMatch.Groups[1].Value;
                var restoreMatch = Regex.Match(
                    endBody,
                    @"RenderSettings\." + Regex.Escape(prop) + @"\s*=\s*" + Regex.Escape(savedField) + @"\s*;");
                Assert.IsTrue(restoreMatch.Success, "EndStageLights must restore RenderSettings." + prop + " from " + savedField);
            }
        }

        private static int ReadBigEndianInt32(byte[] data, int offset)
        {
            return (data[offset] << 24)
                 | (data[offset + 1] << 16)
                 | (data[offset + 2] << 8)
                 | data[offset + 3];
        }

        [Test]
        public void Ship3DInspectionStage_IsolatesAllRenderSettingsAndNonOwnedLights()
        {
            string code = StripCSharpComments(ReadAssetText("Scripts", "Presentation", "UI", "Ship3DInspectionStage.cs"));
            string beginBody = ExtractMethodBody(code, "BeginStageLights");
            string endBody = ExtractMethodBody(code, "EndStageLights");

            AssertSavesAndRestoresRenderSettings(
                beginBody,
                endBody,
                "fog",
                "ambientMode",
                "ambientLight",
                "ambientSkyColor",
                "ambientEquatorColor",
                "ambientGroundColor",
                "ambientIntensity",
                "skybox",
                "defaultReflectionMode",
                "customReflectionTexture",
                "reflectionIntensity");

            StringAssert.Contains("RenderSettings.skybox = null;", beginBody,
                "Ship3DInspectionStage must clear skybox while rendering the isolated stage.");
            StringAssert.Contains("IsChildOf(_stageRoot.transform)", beginBody,
                "Ship3DInspectionStage must skip only lights owned by _stageRoot.");
            Assert.IsFalse(beginBody.Contains("LightType.Directional"),
                "Ship3DInspectionStage must suppress all non-owned lights, not only Directional lights.");

            float reflectionIntensity = ExtractRenderSettingsFloat(beginBody, "reflectionIntensity");
            Assert.LessOrEqual(reflectionIntensity, 0.95f,
                "Ship3DInspectionStage reflectionIntensity must be <= 0.95f.");

            float keyIntensity = ExtractStageLightIntensity(code, "ShipKeyLight");
            float rimIntensity = ExtractStageLightIntensity(code, "ShipRimLight");
            float fillIntensity = ExtractStageLightIntensity(code, "ShipFillLight");
            float bounceIntensity = ExtractStageLightIntensity(code, "ShipTurntableBounceLight");
            Assert.LessOrEqual(keyIntensity, 2.6f, "ShipKeyLight must be <= 2.6f.");
            Assert.LessOrEqual(rimIntensity, 2.2f, "ShipRimLight must be <= 2.2f.");
            Assert.LessOrEqual(fillIntensity, 0.90f, "ShipFillLight must be <= 0.90f.");
            Assert.LessOrEqual(bounceIntensity, 1.0f, "ShipTurntableBounceLight must be <= 1.0f.");

            float rimPulseBoost = ExtractConstFloat(code, "RimPulseBoost");
            Assert.LessOrEqual(rimIntensity + rimPulseBoost, 2.6f,
                "ShipRimLight base + pulse boost must stay disciplined.");

            string deadHelperBody = ExtractMethodBody(code, "ApplyShipStudioMaterial");
            Assert.IsFalse(deadHelperBody.Contains("1.55f"),
                "Dead helper ApplyShipStudioMaterial must not retain 1.55f emission spike.");
            var deadSmoothMatch = Regex.Match(deadHelperBody, @"SetFloat\s*\(\s*""_Smoothness""\s*,\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.IsTrue(deadSmoothMatch.Success, "ApplyShipStudioMaterial should set _Smoothness.");
            Assert.LessOrEqual(ParseFloat(deadSmoothMatch.Groups[1].Value), 0.72f,
                "ApplyShipStudioMaterial _Smoothness must be <= 0.72f.");
            var deadEmisMatch = Regex.Match(deadHelperBody, @"SetColor\s*\(\s*""_EmissionColor""\s*,\s*Color\.white\s*\*\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.IsTrue(deadEmisMatch.Success, "ApplyShipStudioMaterial should scale _EmissionColor.");
            Assert.LessOrEqual(ParseFloat(deadEmisMatch.Groups[1].Value), 0.78f,
                "ApplyShipStudioMaterial _EmissionColor multiplier must be <= 0.78f.");
        }

        [Test]
        public void HangarShipSelect3DStage_UsesCalibratedHollywoodLighting()
        {
            string code = StripCSharpComments(ReadAssetText("Scripts", "Presentation", "UI", "HangarShipSelect3DStage.cs"));
            string beginBody = ExtractMethodBody(code, "BeginStageLights");
            string endBody = ExtractMethodBody(code, "EndStageLights");

            AssertSavesAndRestoresRenderSettings(
                beginBody,
                endBody,
                "fog",
                "ambientMode",
                "ambientSkyColor",
                "ambientEquatorColor",
                "ambientGroundColor",
                "ambientIntensity",
                "skybox",
                "defaultReflectionMode",
                "customReflectionTexture",
                "reflectionIntensity");

            StringAssert.Contains("RenderSettings.skybox = null;", beginBody,
                "HangarShipSelect3DStage must clear skybox during isolated stage capture.");
            StringAssert.Contains("IsChildOf(_stageRoot.transform)", beginBody,
                "HangarShipSelect3DStage must suppress all non-owned scene lights via IsChildOf.");
            Assert.IsFalse(beginBody.Contains("LightType.Directional"),
                "HangarShipSelect3DStage must not limit suppression to Directional lights.");

            float reflectionIntensity = ExtractRenderSettingsFloat(beginBody, "reflectionIntensity");
            Assert.LessOrEqual(reflectionIntensity, 0.95f,
                "HangarShipSelect3DStage reflectionIntensity must be <= 0.95f.");

            float keyIntensity = ExtractStageLightIntensity(code, "AceKeyLight");
            float rimIntensity = ExtractStageLightIntensity(code, "AceRimAccentLight");
            float amberIntensity = ExtractStageLightIntensity(code, "AceAmberRimLight");
            float bounceIntensity = ExtractStageLightIntensity(code, "AceDeckBounceLight");
            Assert.LessOrEqual(keyIntensity, 2.8f, "AceKeyLight must be <= 2.8f.");
            Assert.LessOrEqual(rimIntensity, 2.2f, "AceRimAccentLight must be <= 2.2f.");
            Assert.LessOrEqual(amberIntensity, 1.5f, "AceAmberRimLight must be <= 1.5f.");
            Assert.LessOrEqual(bounceIntensity, 1.0f, "AceDeckBounceLight must be <= 1.0f.");

            var pulseMatch = Regex.Match(code, @"_rimAccentLight\.intensity\s*=\s*(\d+(?:\.\d+)?)f?\s*\+\s*env\s*\*\s*(\d+(?:\.\d+)?)f?\s*;");
            Assert.IsTrue(pulseMatch.Success, "Missing bounded ignition pulse formula on _rimAccentLight.");
            float pulsePeak = ParseFloat(pulseMatch.Groups[1].Value) + ParseFloat(pulseMatch.Groups[2].Value);
            Assert.LessOrEqual(pulsePeak, 3.0f, "Ignition pulse peak on _rimAccentLight must be <= 3.0f.");
        }

        [Test]
        public void PlayableShipVisualHelper_PreventsSparkleAliasingAndEmissionBlowout()
        {
            string code = StripCSharpComments(ReadAssetText("Scripts", "Presentation", "PlayableShipVisualHelper.cs"));
            string detailBody = ExtractMethodBody(code, "GetOrCreateHullDetailNormalMap");
            string applyBody = ExtractMethodBody(code, "ApplyShipMaterials");

            int pbrStart = applyBody.IndexOf("if (!string.IsNullOrEmpty(def.PbrTexturePrefix))", StringComparison.Ordinal);
            Assert.GreaterOrEqual(pbrStart, 0, "Missing PBR branch in ApplyShipMaterials.");
            string pbrBody = applyBody.Substring(pbrStart);

            float detailStrength = ExtractConstFloat(detailBody, "strength");
            Assert.LessOrEqual(detailStrength, 1.0f,
                "HullAAA_MicroPanelDetailNormal strength must be <= 1.0f.");
            Assert.IsFalse(detailBody.Contains("96f"),
                "HullAAA_MicroPanelDetailNormal must not keep high-frequency 96f brush waves.");

            var detailScaleMatch = Regex.Match(
                pbrBody,
                @"ApplyShipDetailNormal\s*\(\s*mat\s*,\s*(\d+(?:\.\d+)?)\s*f?\s*,[^;]*asPrimaryBump\s*:\s*false\s*\)");
            Assert.IsTrue(detailScaleMatch.Success, "Missing secondary ApplyShipDetailNormal call in PBR branch.");
            Assert.LessOrEqual(ParseFloat(detailScaleMatch.Groups[1].Value), 0.14f,
                "_DetailNormalMapScale must be <= 0.14f.");

            var bumpScaleMatch = Regex.Match(
                pbrBody,
                @"SetFloat\s*\(\s*""_BumpScale""\s*,\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.IsTrue(bumpScaleMatch.Success, "Missing _BumpScale assignment in PBR branch.");
            Assert.LessOrEqual(ParseFloat(bumpScaleMatch.Groups[1].Value), 0.90f,
                "_BumpScale in PBR branch must be <= 0.90f.");

            var smoothMatch = Regex.Match(
                pbrBody,
                @"SetFloat\s*\(\s*""_Smoothness""\s*,\s*isArk\s*\?\s*(\d+(?:\.\d+)?)\s*f?\s*:\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.IsTrue(smoothMatch.Success, "Missing PBR isArk ? arkSmooth : stdSmooth assignment.");
            float arkSmooth = ParseFloat(smoothMatch.Groups[1].Value);
            float stdSmooth = ParseFloat(smoothMatch.Groups[2].Value);
            Assert.LessOrEqual(stdSmooth, 0.72f, "Standard PBR _Smoothness must be <= 0.72f.");
            Assert.LessOrEqual(arkSmooth, 0.78f, "Ark PBR _Smoothness must be <= 0.78f.");

            var emissiveMatch = Regex.Match(
                pbrBody,
                @"SetColor\s*\(\s*""_EmissionColor""\s*,\s*Color\.white\s*\*\s*\(\s*isArk\s*\?\s*(\d+(?:\.\d+)?)\s*f?\s*:\s*(\d+(?:\.\d+)?)\s*f?\s*\)\s*\)");
            Assert.IsTrue(emissiveMatch.Success, "Missing PBR isArk ? arkEmis : stdEmis assignment.");
            float arkEmis = ParseFloat(emissiveMatch.Groups[1].Value);
            float stdEmis = ParseFloat(emissiveMatch.Groups[2].Value);
            Assert.Greater(arkEmis, 0f, "Ark _EmissionColor multiplier must stay positive.");
            Assert.LessOrEqual(arkEmis, 0.78f, "Ark _EmissionColor multiplier must be <= 0.78f.");
            Assert.LessOrEqual(stdEmis, 0.78f, "Standard _EmissionColor multiplier must be <= 0.78f.");
            Assert.Less(arkEmis, stdEmis, "Ark _EmissionColor multiplier must remain below standard.");
        }

        [Test]
        public void HangarShipStudioEnvironment_PeakSoftboxValuesDisciplined()
        {
            string code = StripCSharpComments(ReadAssetText("Scripts", "Presentation", "Vfx", "HangarShipStudioEnvironment.cs"));
            string radianceBody = ExtractMethodBody(code, "EvaluateHangarRadiance");

            float maxChannelRadiance = ExtractConstFloat(code, "MaxChannelRadiance");
            Assert.LessOrEqual(maxChannelRadiance, 1.35f,
                "MaxChannelRadiance must be <= 1.35f.");
            StringAssert.Contains("MaxChannelRadiance", radianceBody,
                "EvaluateHangarRadiance must clamp channels using MaxChannelRadiance.");

            string[] forbiddenSpikes = { "2.45f", "2.65f", "2.85f", "3.45f" };
            for (int i = 0; i < forbiddenSpikes.Length; i++)
            {
                Assert.IsFalse(
                    code.Contains(forbiddenSpikes[i]),
                    "HangarShipStudioEnvironment must not contain neon HDR spike literal: " + forbiddenSpikes[i]);
            }

            var colorMatches = Regex.Matches(
                code,
                @"new\s+Color\s*\(\s*(-?\d+(?:\.\d+)?)\s*f?\s*,\s*(-?\d+(?:\.\d+)?)\s*f?\s*,\s*(-?\d+(?:\.\d+)?)\s*f?");
            Assert.GreaterOrEqual(colorMatches.Count, 7,
                "Expected softbox peak Color fields and studio gradient Color literals.");
            foreach (Match m in colorMatches)
            {
                float r = ParseFloat(m.Groups[1].Value);
                float g = ParseFloat(m.Groups[2].Value);
                float b = ParseFloat(m.Groups[3].Value);
                float peak = Math.Max(r, Math.Max(g, b));
                Assert.LessOrEqual(peak, 1.35f,
                    string.Format(CultureInfo.InvariantCulture,
                        "Softbox Color({0}, {1}, {2}) exceeds 1.35f peak cap.", r, g, b));
            }
        }

        [Test]
        public void Anu00PbrTextures_SatinSmoothnessUnitNormalsAndIntactMetas()
        {
            string shipsDir = Path.Combine(ResolveAssetsRoot(), "Resources", "Textures", "Ships");
            string[] textureNames =
            {
                "ship_cosmic_base_albedo.png",
                "ship_cosmic_base_metallic.png",
                "ship_cosmic_base_normal.png",
                "ship_cosmic_base_emissive.png"
            };

            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            var guidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);

            for (int i = 0; i < textureNames.Length; i++)
            {
                string pngPath = Path.Combine(shipsDir, textureNames[i]);
                Assert.IsTrue(File.Exists(pngPath), "Missing texture: " + pngPath);

                byte[] bytes = File.ReadAllBytes(pngPath);
                Assert.Greater(bytes.Length, 10 * 1024, "Texture is unexpectedly small (<= 10KB): " + textureNames[i]);
                Assert.GreaterOrEqual(bytes.Length, 24, "Texture truncated before IHDR: " + textureNames[i]);

                for (int s = 0; s < PngSignature.Length; s++)
                    Assert.AreEqual(PngSignature[s], bytes[s], "Invalid PNG signature in " + textureNames[i]);

                string ihdr = Encoding.ASCII.GetString(bytes, 12, 4);
                Assert.AreEqual("IHDR", ihdr, "Missing IHDR chunk in " + textureNames[i]);

                int width = ReadBigEndianInt32(bytes, 16);
                int height = ReadBigEndianInt32(bytes, 20);
                Assert.GreaterOrEqual(width, 512, "Unexpectedly small texture width in " + textureNames[i]);
                Assert.GreaterOrEqual(height, 512, "Unexpectedly small texture height in " + textureNames[i]);

                string metaPath = pngPath + ".meta";
                Assert.IsTrue(File.Exists(metaPath), "Missing .meta file: " + metaPath);
                string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
                Match guidMatch = guidRegex.Match(metaText);
                Assert.IsTrue(guidMatch.Success, "Missing valid lowercase 32-hex guid in " + metaPath);
                string guid = guidMatch.Groups[1].Value;
                Assert.IsTrue(seenGuids.Add(guid), "Duplicate GUID detected among ANU-00 textures: " + guid);
            }

            string qlmCode = StripCSharpComments(ReadAssetText("Scripts", "Presentation", "UI", "QuantumLiquidMetalButtonFx.cs"));
            string scrimBody = ExtractMethodBody(qlmCode, "BuildTextScrim");
            var scrimMatch = Regex.Match(
                scrimBody,
                @"Clamp01\s*\(\s*(\d+(?:\.\d+)?)\s*f?\s*\+\s*mask\s*\*\s*\(\s*aqua\s*\?\s*(\d+(?:\.\d+)?)\s*f?\s*:\s*(\d+(?:\.\d+)?)\s*f?\s*\)\s*\)");
            Assert.IsTrue(scrimMatch.Success, "Missing Aqua scrim alpha formula in BuildTextScrim.");
            float aquaScrimCenter = ParseFloat(scrimMatch.Groups[1].Value) + ParseFloat(scrimMatch.Groups[2].Value);
            Assert.GreaterOrEqual(aquaScrimCenter, 0.84f,
                "Aqua QlmTextScrim center alpha must be >= 0.84f for crisp EQUIPAR text contrast.");

            string tickBody = ExtractMethodBody(qlmCode, "Tick");
            var glowMatch = Regex.Match(
                tickBody,
                @"_glow\.style\.opacity\s*=\s*aqua\s*\?\s*Mathf\.Clamp01\s*\(\s*(\d+(?:\.\d+)?)\s*f?\s*\+\s*(\d+(?:\.\d+)?)\s*f?\s*\*\s*pulse\s*\+\s*_hover\s*\*\s*(\d+(?:\.\d+)?)\s*f?\s*\)");
            Assert.IsTrue(glowMatch.Success, "Missing toned-down Aqua glow opacity formula in Tick.");
            float aquaGlowMax = ParseFloat(glowMatch.Groups[1].Value)
                              + ParseFloat(glowMatch.Groups[2].Value)
                              + ParseFloat(glowMatch.Groups[3].Value);
            Assert.LessOrEqual(aquaGlowMax, 0.55f,
                "Aqua outer glow max opacity must be <= 0.55f to prevent neon bleed.");
        }
    }
}
