using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-C# EditMode regression suite (zero Unity engine or editor assembly references) guarding:
    /// 1) All 24 mount materials disable backface culling (_Cull: 0) for double-sided rendering.
    /// 2) MountBoundsUtility resolves SkinnedMeshRenderer bounds via rootBone/localBounds and all
    ///    three callers (MountShowcase3DStage, MountVfxController, HeroMountRigController) use it
    ///    without pairing transform.localToWorldMatrix with localBounds on a skinned mesh renderer.
    /// 3) MountVfxController orbiting halos use horizontal _xzQuadMesh, spin around local Y, and
    ///    UpdateSteppingPlatforms applies showcase radial pedestal fade/retire logic in slot.LocalMode.
    /// 4) All four touched mount visual scripts contain zero forbidden Unicode emoji/icon glyphs.
    /// </summary>
    public sealed class MountVisualIntegrityTests
    {
        private const int ExpectedMountCount = 24;

        private static readonly string[] ExpectedMountMaterialFiles =
        {
            "Mat_mount_abyssal_eel_serpent.mat",
            "Mat_mount_amethyst_wyvern.mat",
            "Mat_mount_anu_draco_seraph.mat",
            "Mat_mount_anu_khor_lupine.mat",
            "Mat_mount_anu_solaris_skiff.mat",
            "Mat_mount_anu_zephyr_speeder.mat",
            "Mat_mount_astral_kraken_glider.mat",
            "Mat_mount_astral_siren_leviathan.mat",
            "Mat_mount_capy_serafim.mat",
            "Mat_mount_celestial_quadwing_dragon.mat",
            "Mat_mount_chitin_stalker.mat",
            "Mat_mount_chrono_prism_steed.mat",
            "Mat_mount_cosmic_macaw.mat",
            "Mat_mount_crimson_void_drake.mat",
            "Mat_mount_crystal_rhino.mat",
            "Mat_mount_eclipse_strider.mat",
            "Mat_mount_glacial_aegis_bear.mat",
            "Mat_mount_mycelium_stag.mat",
            "Mat_mount_nebula_pegasus.mat",
            "Mat_mount_obsidian_arachnid.mat",
            "Mat_mount_seraphic_sixwing_griffin.mat",
            "Mat_mount_solar_comet_steed.mat",
            "Mat_mount_spectral_aurora_steed.mat",
            "Mat_mount_void_prism_drill.mat"
        };

        private static readonly string[] BoundsCallerRelativePaths =
        {
            "Scripts/Presentation/UI/MountShowcase3DStage.cs",
            "Scripts/Presentation/Mounts/MountVfxController.cs",
            "Scripts/Presentation/Mounts/HeroMountRigController.cs"
        };

        private static readonly string[] TouchedMountVisualScriptPaths =
        {
            "Scripts/Presentation/Mounts/MountBoundsUtility.cs",
            "Scripts/Presentation/UI/MountShowcase3DStage.cs",
            "Scripts/Presentation/Mounts/MountVfxController.cs",
            "Scripts/Presentation/Mounts/HeroMountRigController.cs"
        };

        private static readonly Regex CullZeroRx = new Regex(
            @"(?m)^\s*-\s*_Cull:\s*0\s*$",
            RegexOptions.Compiled);

        private static readonly Regex CullTwoRx = new Regex(
            @"(?m)\b_Cull:\s*2\b",
            RegexOptions.Compiled);

        private static readonly Regex SmrLocalToWorldMatrixRx = new Regex(
            @"\b([A-Za-z_][A-Za-z0-9_]*)\.transform\.localToWorldMatrix\b",
            RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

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

        private static string ResolveAssetPath(string assetsRoot, string relativeWithForwardSlashes)
        {
            return Path.Combine(assetsRoot, relativeWithForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetText(string assetsRoot, string relativeWithForwardSlashes)
        {
            string fullPath = ResolveAssetPath(assetsRoot, relativeWithForwardSlashes);
            Assert.IsTrue(File.Exists(fullPath), "Expected file missing: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string StripCSharpComments(string source)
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
                    while (i < len && source[i] != '\n') i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i < len)
                    {
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            i += 2;
                            break;
                        }

                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }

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
                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                sb.Append("\"\"");
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                sb.Append(source[i]);
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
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
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            sb.Append(source[i]);
                            sb.Append(source[i + 1]);
                            i += 2;
                            continue;
                        }

                        sb.Append(source[i]);
                        if (source[i] == '\'') { i++; break; }
                        i++;
                    }

                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        private static string ExtractBraceBlock(string text, int openBraceIndex, string label)
        {
            Assert.GreaterOrEqual(openBraceIndex, 0, label + ": opening '{' not found.");
            Assert.Less(openBraceIndex, text.Length, label + ": opening '{' out of range.");
            Assert.AreEqual('{', text[openBraceIndex], label + ": expected '{' at start index.");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openBraceIndex; i < text.Length; i++)
            {
                char ch = text[i];
                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"') { i++; continue; }
                        if (ch == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (ch == '\\' && i + 1 < text.Length) { i++; continue; }
                        if (ch == '"') inString = false;
                    }

                    continue;
                }

                if (inChar)
                {
                    if (ch == '\\' && i + 1 < text.Length) { i++; continue; }
                    if (ch == '\'') inChar = false;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = (i >= 1 && text[i - 1] == '@')
                        || (i >= 2 && ((text[i - 2] == '@' && text[i - 1] == '$')
                            || (text[i - 2] == '$' && text[i - 1] == '@')));
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return text.Substring(openBraceIndex, i - openBraceIndex + 1);
                    }
                }
            }

            Assert.Fail(label + ": closing '}' not found.");
            return string.Empty;
        }

        private static string ExtractMethodBody(string codeNoComments, string signaturePattern, string label)
        {
            Match m = Regex.Match(codeNoComments, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, label + ": method signature not found: " + signaturePattern);
            int openIdx = codeNoComments.IndexOf('{', m.Index);
            return ExtractBraceBlock(codeNoComments, openIdx, label);
        }

        private static string ExtractCombinedIfBlocks(string codeNoComments, string ifHeaderPattern, string label)
        {
            MatchCollection matches = Regex.Matches(codeNoComments, ifHeaderPattern, RegexOptions.Singleline);
            Assert.Greater(matches.Count, 0, label + ": no matching conditional block found: " + ifHeaderPattern);

            var sb = new StringBuilder();
            for (int i = 0; i < matches.Count; i++)
            {
                int searchFrom = matches[i].Index + matches[i].Length;
                int openIdx = codeNoComments.IndexOf('{', searchFrom);
                if (openIdx >= 0)
                {
                    sb.AppendLine(ExtractBraceBlock(codeNoComments, openIdx, label + "[" + i + "]"));
                }
            }

            return sb.ToString();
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

        private static string FindFirstForbiddenGlyph(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                if (IsForbiddenIconCodePoint(cp))
                {
                    return "U+" + cp.ToString("X4", CultureInfo.InvariantCulture);
                }
            }

            return null;
        }

        private static List<string> ScanSourceFileForForbiddenStringGlyphs(string fullPath)
        {
            var violations = new List<string>();
            string fileName = Path.GetFileName(fullPath);
            string codeNoComments = StripCSharpComments(File.ReadAllText(fullPath, Encoding.UTF8));
            string[] lines = codeNoComments.Split('\n');

            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (line[i] == '\'')
                    {
                        i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                        continue;
                    }

                    if (line[i] == '"')
                    {
                        bool isVerbatim = (i >= 1 && line[i - 1] == '@')
                            || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$')
                                || (line[i - 2] == '$' && line[i - 1] == '@')));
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
                        string directHit = FindFirstForbiddenGlyph(body);
                        if (directHit != null)
                        {
                            violations.Add(fileName + ":" + (lineIdx + 1) + " " + directHit);
                        }
                        else if (!isVerbatim)
                        {
                            foreach (Match m in UnicodeEscapeRx.Matches(body))
                            {
                                string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                                int cp = Convert.ToInt32(hex, 16);
                                if (IsForbiddenIconCodePoint(cp))
                                {
                                    violations.Add(fileName + ":" + (lineIdx + 1) + " escape U+" + cp.ToString("X4", CultureInfo.InvariantCulture));
                                    break;
                                }
                            }
                        }

                        i = j;
                        continue;
                    }

                    i++;
                }
            }

            return violations;
        }

        [Test]
        public void AllFourteenMountMaterials_DisableBackfaceCulling_ForDoubleSidedRendering()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string matDir = ResolveAssetPath(assetsRoot, "Resources/Materials/Mounts");
            Assert.IsTrue(Directory.Exists(matDir), "Mount materials directory missing: " + matDir);

            string[] diskMaterials = Directory.GetFiles(matDir, "Mat_mount_*.mat", SearchOption.TopDirectoryOnly);
            Assert.AreEqual(ExpectedMountCount, diskMaterials.Length,
                "Expected exactly 24 Mat_mount_*.mat files in Resources/Materials/Mounts/.");

            var failures = new List<string>();
            for (int i = 0; i < ExpectedMountMaterialFiles.Length; i++)
            {
                string fileName = ExpectedMountMaterialFiles[i];
                string matPath = Path.Combine(matDir, fileName);
                if (!File.Exists(matPath))
                {
                    failures.Add(fileName + ": missing file");
                    continue;
                }

                string yaml = File.ReadAllText(matPath, Encoding.UTF8);
                int cullZeroCount = CullZeroRx.Matches(yaml).Count;
                int cullTwoCount = CullTwoRx.Matches(yaml).Count;

                if (cullZeroCount != 1)
                {
                    failures.Add(fileName + ": expected exactly one '- _Cull: 0' entry (found " + cullZeroCount + ")");
                }

                if (cullTwoCount > 0)
                {
                    failures.Add(fileName + ": must not contain '_Cull: 2' (found " + cullTwoCount + ")");
                }
            }

            Assert.IsEmpty(failures,
                "Mount material double-sided culling contract failed:\n" + string.Join("\n", failures));
        }

        [Test]
        public void MountBoundsUtility_UsesSkinnedMeshRootBone_AndAllThreeCallersUseIt()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string utilityCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/MountBoundsUtility.cs"));

            Assert.IsTrue(Regex.IsMatch(utilityCode, @"\bclass\s+MountBoundsUtility\b"),
                "MountBoundsUtility.cs must declare class MountBoundsUtility.");
            Assert.IsTrue(Regex.IsMatch(utilityCode, @"\brootBone\b"),
                "MountBoundsUtility.cs must resolve SkinnedMeshRenderer bounds using rootBone.");
            Assert.IsTrue(Regex.IsMatch(utilityCode, @"\blocalBounds\b"),
                "MountBoundsUtility.cs must measure SkinnedMeshRenderer using localBounds.");

            var failures = new List<string>();
            for (int i = 0; i < BoundsCallerRelativePaths.Length; i++)
            {
                string relPath = BoundsCallerRelativePaths[i];
                string callerCode = StripCSharpComments(ReadAssetText(assetsRoot, relPath));

                if (!Regex.IsMatch(callerCode, @"\bMountBoundsUtility\s*\."))
                {
                    failures.Add(relPath + ": must call MountBoundsUtility.");
                }

                MatchCollection matrixMatches = SmrLocalToWorldMatrixRx.Matches(callerCode);
                var pairedVars = new HashSet<string>(StringComparer.Ordinal);
                for (int m = 0; m < matrixMatches.Count; m++)
                {
                    string varName = matrixMatches[m].Groups[1].Value;
                    string localBoundsPattern = @"\b" + Regex.Escape(varName) + @"\.localBounds\b";
                    if (Regex.IsMatch(callerCode, localBoundsPattern))
                    {
                        pairedVars.Add(varName);
                    }
                }

                if (pairedVars.Count > 0)
                {
                    failures.Add(relPath + ": must not pair <var>.transform.localToWorldMatrix with <var>.localBounds ("
                        + string.Join(", ", pairedVars) + ").");
                }
            }

            Assert.IsEmpty(failures,
                "MountBoundsUtility caller contract failed:\n" + string.Join("\n", failures));
        }

        [Test]
        public void MountVfxController_OrbitingHalos_AreHorizontalAndSpinAroundY()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string vfxCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/MountVfxController.cs"));

            // 1) BuildOrbitingHalos must use horizontal _xzQuadMesh, never vertical _xyQuadMesh.
            string buildHalosBody = ExtractMethodBody(
                vfxCode,
                @"\bvoid\s+BuildOrbitingHalos\s*\(",
                "BuildOrbitingHalos");
            Assert.IsTrue(Regex.IsMatch(buildHalosBody, @"\b_xzQuadMesh\b"),
                "BuildOrbitingHalos must use horizontal _xzQuadMesh.");
            Assert.IsFalse(Regex.IsMatch(buildHalosBody, @"\b_xyQuadMesh\b"),
                "BuildOrbitingHalos must not use vertical _xyQuadMesh.");

            // 2) UpdateOrbitingHalos must rotate around local Y (non-zero Y), never around Z (0, 0, ...).
            string updateHalosBody = ExtractMethodBody(
                vfxCode,
                @"\bvoid\s+UpdateOrbitingHalos\s*\(",
                "UpdateOrbitingHalos");
            Assert.IsTrue(
                Regex.IsMatch(updateHalosBody, @"\bRotate\s*\(\s*0f?\s*,\s*(?!0f?\s*,)[^,]+,\s*0f?\s*(?:,\s*Space\.Self)?\s*\)", RegexOptions.Singleline),
                "UpdateOrbitingHalos must spin rings around local Y with a non-zero Y angle.");
            Assert.IsFalse(
                Regex.IsMatch(updateHalosBody, @"\bRotate\s*\(\s*0f?\s*,\s*0f?\s*,"),
                "UpdateOrbitingHalos must not spin horizontal halos with zero Y (Rotate(0f, 0f, ...)).");

            // 3) UpdateSteppingPlatforms must apply showcase radial pedestal boundary fade/retire inside slot.LocalMode.
            string updateSteppingBody = ExtractMethodBody(
                vfxCode,
                @"\bvoid\s+UpdateSteppingPlatforms\s*\(",
                "UpdateSteppingPlatforms");
            string localModeBlocks = ExtractCombinedIfBlocks(
                updateSteppingBody,
                @"\bif\s*\(\s*slot\.LocalMode\s*\)",
                "UpdateSteppingPlatforms slot.LocalMode");

            Assert.IsTrue(Regex.IsMatch(localModeBlocks, @"\bradialDist\b"),
                "UpdateSteppingPlatforms slot.LocalMode must compute radialDist from pedestal center.");
            Assert.IsTrue(Regex.IsMatch(localModeBlocks, @"\bradialDist\s*>=?\s*2(?:\.0+)?f?\b"),
                "UpdateSteppingPlatforms slot.LocalMode must retire discs beyond radialDist >= 2.00f.");
            Assert.IsTrue(Regex.IsMatch(localModeBlocks, @"\bslot\.Active\s*=\s*false\b"),
                "UpdateSteppingPlatforms slot.LocalMode must set slot.Active = false when retiring beyond pedestal radius.");
            Assert.IsTrue(Regex.IsMatch(localModeBlocks, @"\bedgeFade\b"),
                "UpdateSteppingPlatforms slot.LocalMode must apply edgeFade before discs exit the pedestal.");
            Assert.IsTrue(Regex.IsMatch(localModeBlocks, @"\bSmoothStep01\b"),
                "UpdateSteppingPlatforms slot.LocalMode must smooth the pedestal edge fade with SmoothStep01.");
        }

        [Test]
        public void TouchedMountVisualScripts_HaveZeroForbiddenUnicodeGlyphs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            var glyphViolations = new List<string>();

            for (int i = 0; i < TouchedMountVisualScriptPaths.Length; i++)
            {
                string fullPath = ResolveAssetPath(assetsRoot, TouchedMountVisualScriptPaths[i]);
                Assert.IsTrue(File.Exists(fullPath), "Expected mount visual script missing: " + fullPath);
                glyphViolations.AddRange(ScanSourceFileForForbiddenStringGlyphs(fullPath));
            }

            Assert.IsEmpty(glyphViolations,
                "Forbidden Unicode emoji/icon glyphs found in touched mount visual scripts:\n"
                + string.Join("\n", glyphViolations));
        }
    }
}
