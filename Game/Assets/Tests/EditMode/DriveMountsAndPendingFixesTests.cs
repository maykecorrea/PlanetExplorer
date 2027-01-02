using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite (compatible with both run_core_editmode.py and Unity EditMode)
    /// guarding:
    /// 1) All 24 Drive mount 3D models, materials, PBR textures, UI Sprite icons, 12 VFX textures, and unique GUIDs.
    /// 2) Mount VFX profile contracts, MountShowcaseModal.uss zero-blue obsidian rules, showcase/HUD wiring.
    /// 3) Pending fixes: EscudoFornalhaKargos model path, ring prefix mock shapes, PasswordRecoveryService
    ///    failure handling, PvPOnlineClient winner/auth rules, archon scene localization, and starter mounts reset.
    /// Zero UnityEngine references and pure ASCII (zero emojis or forbidden Unicode glyphs).
    /// </summary>
    public sealed class DriveMountsAndPendingFixesTests
    {
        private const int ExpectedMountCount = 24;
        private const int ExpectedVfxTextureCount = 12;

        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.EN,
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.CH,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR
        };

        private static readonly string[] ExpectedVfxTexturePaths =
        {
            MountVfxProfileCatalog.TexSoftGlow,
            MountVfxProfileCatalog.TexStarSpark,
            MountVfxProfileCatalog.TexArcaneRune,
            MountVfxProfileCatalog.TexEclipseHalo,
            MountVfxProfileCatalog.TexFeather,
            MountVfxProfileCatalog.TexPetalSpore,
            MountVfxProfileCatalog.TexFlameWisp,
            MountVfxProfileCatalog.TexAuroraRibbon,
            MountVfxProfileCatalog.TexShockRing,
            MountVfxProfileCatalog.TexCrystalShard,
            MountVfxProfileCatalog.TexClockwork,
            MountVfxProfileCatalog.TexHexCircuit
        };

        private static readonly string[] MountMetaFoldersRelativeToResources =
        {
            "Models/Mounts",
            "Materials/Mounts",
            "Textures/Mounts",
            "Textures/Mounts/Vfx",
            "Textures/UI/Mounts"
        };

        private static readonly Regex MetaGuidRx = new Regex(
            @"(?m)^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private struct CssColor
        {
            public float R;
            public float G;
            public float B;
            public float A;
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

        private static string ResolveResourceFullPath(string resourcesRoot, string relativeWithForwardSlashes)
        {
            return Path.Combine(resourcesRoot, relativeWithForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetText(string assetsRoot, string relativePath)
        {
            string fullPath = Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Expected file missing: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string ExtractValidLowercaseGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), "Meta file missing: " + metaPath);
            string text = File.ReadAllText(metaPath, Encoding.UTF8);
            Match m = MetaGuidRx.Match(text);
            Assert.IsTrue(m.Success, "Meta file missing valid 32-hex lowercase guid: " + metaPath);
            return m.Groups[1].Value;
        }

        private static string StripCssComments(string css)
        {
            return Regex.Replace(css, @"/\*[\s\S]*?\*/", match =>
            {
                int newlines = 0;
                string v = match.Value;
                for (int i = 0; i < v.Length; i++)
                {
                    if (v[i] == '\n') newlines++;
                }

                return newlines > 0 ? new string('\n', newlines) : string.Empty;
            });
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

        private static string ExtractExpressionOrBlockBody(string codeNoComments, string signaturePattern, string label)
        {
            Match m = Regex.Match(codeNoComments, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, label + ": member signature not found: " + signaturePattern);
            int start = m.Index + m.Length;
            int openBrace = codeNoComments.IndexOf('{', start);
            int arrow = codeNoComments.IndexOf("=>", start, StringComparison.Ordinal);

            if (arrow >= 0 && (openBrace < 0 || arrow < openBrace))
            {
                int semi = codeNoComments.IndexOf(';', arrow);
                Assert.Greater(semi, arrow, label + ": expression body missing ';'.");
                return codeNoComments.Substring(arrow, semi - arrow + 1);
            }

            return ExtractBraceBlock(codeNoComments, openBrace, label);
        }

        private static void AssertBalancedBraces(string text, string fileLabel)
        {
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, fileLabel + ": unmatched '}' at index " + i);
                }
            }

            Assert.AreEqual(0, depth, fileLabel + ": unbalanced braces (final depth " + depth + ").");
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

        private static CssColor ParseCssColor(string raw, string context)
        {
            string v = raw.Trim();
            if (string.Equals(v, "transparent", StringComparison.OrdinalIgnoreCase))
            {
                return new CssColor { R = 0f, G = 0f, B = 0f, A = 0f };
            }

            Match rgba = Regex.Match(v,
                @"^rgba?\(\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)(?:\s*,\s*(\d+(?:\.\d+)?))?\s*\)$",
                RegexOptions.IgnoreCase);
            if (rgba.Success)
            {
                return new CssColor
                {
                    R = float.Parse(rgba.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture),
                    G = float.Parse(rgba.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture),
                    B = float.Parse(rgba.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture),
                    A = rgba.Groups[4].Success
                        ? float.Parse(rgba.Groups[4].Value, NumberStyles.Float, CultureInfo.InvariantCulture)
                        : 1f
                };
            }

            if (v.StartsWith("#", StringComparison.Ordinal))
            {
                string hex = v.Substring(1);
                if (hex.Length == 3 || hex.Length == 4)
                {
                    int r = Convert.ToInt32(new string(hex[0], 2), 16);
                    int g = Convert.ToInt32(new string(hex[1], 2), 16);
                    int b = Convert.ToInt32(new string(hex[2], 2), 16);
                    float a = hex.Length == 4 ? Convert.ToInt32(new string(hex[3], 2), 16) / 255f : 1f;
                    return new CssColor { R = r, G = g, B = b, A = a };
                }

                if (hex.Length == 6 || hex.Length == 8)
                {
                    int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                    int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                    int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                    float a = hex.Length == 8 ? Convert.ToInt32(hex.Substring(6, 2), 16) / 255f : 1f;
                    return new CssColor { R = r, G = g, B = b, A = a };
                }
            }

            Assert.Fail(context + ": unsupported CSS color '" + raw + "'.");
            return default(CssColor);
        }

        // =====================================================================
        // 1) 24 Drive Mount 3D Assets on Disk
        // =====================================================================

        [Test]
        public void DriveMounts_AllFourteenCatalogEntries_HaveCompleteModelsMaterialsTexturesIconsAndMetas()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            IReadOnlyList<MountDefinition> all = MountCatalog.All;
            Assert.IsNotNull(all);
            Assert.AreEqual(ExpectedMountCount, all.Count, "MountCatalog must define 24 Drive mounts.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < all.Count; i++)
            {
                MountDefinition def = all[i];
                Assert.IsNotNull(def, "Mount at index " + i + " must not be null.");
                Assert.IsNotEmpty(def.Id, "Mount at index " + i + " must have an Id.");
                Assert.IsTrue(seenIds.Add(def.Id), "Duplicate mount Id: " + def.Id);

                // FBX + meta (bakeAxisConversion: 0, externalObjects: linked to Mat_<id>)
                string fbxPath = ResolveResourceFullPath(resourcesRoot, def.ModelResourcePath + ".fbx");
                Assert.IsTrue(File.Exists(fbxPath), "FBX missing for " + def.Id + ": " + fbxPath);
                Assert.Greater(new FileInfo(fbxPath).Length, 0L, "FBX is empty for " + def.Id);

                string fbxMetaPath = fbxPath + ".meta";
                ExtractValidLowercaseGuid(fbxMetaPath);
                string fbxMeta = File.ReadAllText(fbxMetaPath, Encoding.UTF8);
                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"(?m)^\s*bakeAxisConversion:\s*0\s*$"),
                    "FBX meta must disable bakeAxisConversion (0) for " + def.Id);
                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"(?m)^\s*externalObjects:\s*$"),
                    "FBX meta must remap externalObjects for " + def.Id);

                // Material + meta
                string matPath = ResolveResourceFullPath(resourcesRoot, "Materials/Mounts/Mat_" + def.Id + ".mat");
                Assert.IsTrue(File.Exists(matPath), "Material missing for " + def.Id + ": " + matPath);
                Assert.Greater(new FileInfo(matPath).Length, 0L, "Material is empty for " + def.Id);

                string matGuid = ExtractValidLowercaseGuid(matPath + ".meta");
                StringAssert.Contains(matGuid, fbxMeta,
                    "FBX meta externalObjects must reference Mat_" + def.Id + " GUID.");

                // PBR textures (_albedo, _normal, _metallic + optional _emissive meta check)
                string[] requiredSuffixes = { "_albedo.png", "_normal.png", "_metallic.png" };
                for (int t = 0; t < requiredSuffixes.Length; t++)
                {
                    string texPath = ResolveResourceFullPath(resourcesRoot, "Textures/Mounts/" + def.Id + requiredSuffixes[t]);
                    Assert.IsTrue(File.Exists(texPath), "Texture missing for " + def.Id + ": " + texPath);
                    Assert.Greater(new FileInfo(texPath).Length, 0L, "Texture is empty for " + def.Id + ": " + texPath);
                    ExtractValidLowercaseGuid(texPath + ".meta");
                }

                string emissivePath = ResolveResourceFullPath(resourcesRoot, "Textures/Mounts/" + def.Id + "_emissive.png");
                if (File.Exists(emissivePath))
                {
                    ExtractValidLowercaseGuid(emissivePath + ".meta");
                }

                // UI icon PNG + Sprite meta (textureType: 8, alphaIsTransparency: 1)
                string iconPath = ResolveResourceFullPath(resourcesRoot, def.IconResourcePath + ".png");
                Assert.IsTrue(File.Exists(iconPath), "UI icon missing for " + def.Id + ": " + iconPath);
                Assert.Greater(new FileInfo(iconPath).Length, 0L, "UI icon is empty for " + def.Id);

                string iconMetaPath = iconPath + ".meta";
                ExtractValidLowercaseGuid(iconMetaPath);
                string iconMeta = File.ReadAllText(iconMetaPath, Encoding.UTF8);
                Assert.IsTrue(Regex.IsMatch(iconMeta, @"(?m)^\s*textureType:\s*8\s*$"),
                    "UI icon meta must use Sprite textureType: 8 for " + def.Id);
                Assert.IsTrue(Regex.IsMatch(iconMeta, @"(?m)^\s*alphaIsTransparency:\s*1\s*$"),
                    "UI icon meta must enable alphaIsTransparency: 1 for " + def.Id);
            }
        }

        [Test]
        public void DriveMountVfxTextures_AllTwelveExistWithValidMetas_AndCoverEveryProfile()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            string vfxDir = ResolveResourceFullPath(resourcesRoot, "Textures/Mounts/Vfx");

            Assert.IsTrue(Directory.Exists(vfxDir), "VFX texture directory missing: " + vfxDir);
            string[] diskPngs = Directory.GetFiles(vfxDir, "*.png", SearchOption.TopDirectoryOnly);
            Assert.AreEqual(ExpectedVfxTextureCount, diskPngs.Length,
                "Expected exactly 12 VFX PNG textures under Resources/Textures/Mounts/Vfx/.");

            Assert.AreEqual(ExpectedVfxTextureCount, ExpectedVfxTexturePaths.Length);
            var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < ExpectedVfxTexturePaths.Length; i++)
            {
                string resPath = ExpectedVfxTexturePaths[i];
                Assert.IsTrue(uniquePaths.Add(resPath), "Duplicate VFX texture constant: " + resPath);
                StringAssert.StartsWith("Textures/Mounts/Vfx/", resPath);

                string fullPath = ResolveResourceFullPath(resourcesRoot, resPath + ".png");
                Assert.IsTrue(File.Exists(fullPath), "VFX texture missing: " + fullPath);
                Assert.Greater(new FileInfo(fullPath).Length, 0L, "VFX texture is empty: " + fullPath);
                ExtractValidLowercaseGuid(fullPath + ".meta");
            }

            IReadOnlyList<MountVfxProfile> profiles = MountVfxProfileCatalog.All;
            for (int i = 0; i < profiles.Count; i++)
            {
                MountVfxProfile p = profiles[i];
                string[] refs =
                {
                    p.GroundSigilTexturePath,
                    p.ParticleTexturePath,
                    p.RibbonTexturePath,
                    p.HaloTexturePath
                };
                for (int r = 0; r < refs.Length; r++)
                {
                    string texPath = ResolveResourceFullPath(resourcesRoot, refs[r] + ".png");
                    Assert.IsTrue(File.Exists(texPath),
                        "Profile '" + p.Id + "' references missing VFX texture: " + refs[r]);
                }
            }
        }

        [Test]
        public void DriveMountAndVfxAssets_HaveZeroDuplicateGuidsAcrossMetaFiles()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            var guidOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicates = new List<string>();
            int scannedCount = 0;

            for (int f = 0; f < MountMetaFoldersRelativeToResources.Length; f++)
            {
                string dir = ResolveResourceFullPath(resourcesRoot, MountMetaFoldersRelativeToResources[f]);
                Assert.IsTrue(Directory.Exists(dir), "Expected mount asset directory missing: " + dir);

                string[] metas = Directory.GetFiles(dir, "*.meta", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < metas.Length; i++)
                {
                    string metaPath = metas[i];
                    if (Directory.Exists(metaPath.Substring(0, metaPath.Length - ".meta".Length)))
                    {
                        continue;
                    }

                    scannedCount++;
                    string guid = ExtractValidLowercaseGuid(metaPath);
                    if (guidOwners.TryGetValue(guid, out string existing))
                    {
                        duplicates.Add(guid + ": " + existing + " <-> " + metaPath);
                    }
                    else
                    {
                        guidOwners[guid] = metaPath;
                    }
                }
            }

            Assert.GreaterOrEqual(scannedCount, 100,
                "Expected at least 100 mount/material/texture/VFX/icon .meta files scanned (got " + scannedCount + ").");
            Assert.IsEmpty(duplicates,
                "Duplicate GUIDs found across mount/VFX/icon .meta files:\n" + string.Join("\n", duplicates));
        }

        // =====================================================================
        // 2) Mount VFX & Showcase Contracts
        // =====================================================================

        [Test]
        public void MountVfxProfileCatalog_CoversAllFourteenMounts_WithUniqueStylesTrailsAndWingRules()
        {
            IReadOnlyList<MountVfxProfile> profiles = MountVfxProfileCatalog.All;
            Assert.IsNotNull(profiles);
            Assert.AreEqual(ExpectedMountCount, profiles.Count, "MountVfxProfileCatalog must have 24 profiles.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenStyles = new HashSet<MountVfxStyle>();
            var seenTrails = new HashSet<MountGroundTrailKind>();

            for (int i = 0; i < profiles.Count; i++)
            {
                MountVfxProfile p = profiles[i];
                Assert.IsNotNull(p);
                Assert.IsTrue(seenIds.Add(p.Id), "Duplicate VFX profile Id: " + p.Id);
                Assert.AreNotEqual(MountVfxStyle.None, p.Style, "Profile '" + p.Id + "' must not use None style.");
                Assert.IsTrue(seenStyles.Add(p.Style), "Duplicate VFX style '" + p.Style + "' on profile '" + p.Id + "'.");
                Assert.AreNotEqual(MountGroundTrailKind.None, p.GroundTrailKind,
                    "Profile '" + p.Id + "' must not use None ground trail.");
                Assert.IsTrue(seenTrails.Add(p.GroundTrailKind),
                    "Duplicate ground trail '" + p.GroundTrailKind + "' on profile '" + p.Id + "'.");

                if (!p.HasWings)
                {
                    Assert.IsTrue(p.SpawnSteppingPlatforms,
                        "Wingless mount '" + p.Id + "' must enable SpawnSteppingPlatforms.");
                }
                else
                {
                    Assert.IsTrue(p.SpawnWingtipTrails,
                        "Winged mount '" + p.Id + "' must enable SpawnWingtipTrails.");
                }
            }

            IReadOnlyList<MountDefinition> mounts = MountCatalog.All;
            Assert.AreEqual(ExpectedMountCount, mounts.Count);
            for (int i = 0; i < mounts.Count; i++)
            {
                MountDefinition def = mounts[i];
                MountVfxProfile p = MountVfxProfileCatalog.GetForMount(def.Id);
                Assert.IsNotNull(p, "Missing VFX profile for mount '" + def.Id + "'.");
                Assert.AreEqual(def.Id, p.Id, "VFX profile lookup did not resolve exact match for '" + def.Id + "'.");
                Assert.AreEqual(def.HasWings, p.HasWings, "HasWings mismatch between MountCatalog and VFX profile for '" + def.Id + "'.");
            }
        }

        [Test]
        public void MountShowcaseModalUss_Exists_HasBalancedBraces_ZeroForbiddenUnicode_AndZeroBlueBackgroundCast()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string cssRaw = ReadAssetText(assetsRoot, "Resources/UI/MountShowcaseModal.uss");
            string cssNoComments = StripCssComments(cssRaw);

            AssertBalancedBraces(cssNoComments, "MountShowcaseModal.uss");

            string forbiddenHit = FindFirstForbiddenGlyph(cssNoComments);
            Assert.IsNull(forbiddenHit, "MountShowcaseModal.uss contains forbidden Unicode glyph: " + forbiddenHit);

            MatchCollection bgMatches = Regex.Matches(
                cssNoComments,
                @"(?<![A-Za-z0-9_-])background-color\s*:\s*([^;!}\r\n]+)",
                RegexOptions.IgnoreCase);
            Assert.Greater(bgMatches.Count, 0, "MountShowcaseModal.uss must declare background-color properties.");

            var blueViolations = new List<string>();
            for (int i = 0; i < bgMatches.Count; i++)
            {
                string rawValue = bgMatches[i].Groups[1].Value.Trim();
                CssColor color = ParseCssColor(rawValue, "MountShowcaseModal.uss background-color[" + i + "]");
                if (color.B - color.R > 3f)
                {
                    blueViolations.Add(rawValue + " (b - r = " + (color.B - color.R).ToString("0.##", CultureInfo.InvariantCulture) + ")");
                }
            }

            Assert.IsEmpty(blueViolations,
                "MountShowcaseModal.uss has blue background cast (b - r > 3):\n" + string.Join("\n", blueViolations));
        }

        [Test]
        public void MountShowcaseAndRuntimeScripts_SatisfyWiringContracts()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string showcasePanelPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "MountShowcasePanel.cs");
            string showcaseStagePath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "MountShowcase3DStage.cs");
            string vfxControllerPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "Mounts", "MountVfxController.cs");
            string hudPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "Mounts", "MountHudOverlay.cs");

            Assert.IsTrue(File.Exists(showcasePanelPath), "MountShowcasePanel.cs missing.");
            Assert.IsTrue(File.Exists(showcaseStagePath), "MountShowcase3DStage.cs missing.");
            Assert.IsTrue(File.Exists(vfxControllerPath), "MountVfxController.cs missing.");

            string panelCode = StripCSharpComments(File.ReadAllText(showcasePanelPath, Encoding.UTF8));
            string stageCode = StripCSharpComments(File.ReadAllText(showcaseStagePath, Encoding.UTF8));
            string vfxCode = StripCSharpComments(File.ReadAllText(vfxControllerPath, Encoding.UTF8));

            Assert.IsTrue(Regex.IsMatch(panelCode, @"\bclass\s+MountShowcasePanel\b"), "MountShowcasePanel class missing.");
            StringAssert.Contains("UI/MountShowcaseModal", panelCode, "MountShowcasePanel must reference UI/MountShowcaseModal.");
            Assert.IsTrue(Regex.IsMatch(stageCode, @"\bclass\s+MountShowcase3DStage\b"), "MountShowcase3DStage class missing.");
            Assert.IsTrue(Regex.IsMatch(vfxCode, @"\bclass\s+MountVfxController\b"), "MountVfxController class missing.");

            var glyphViolations = new List<string>();
            glyphViolations.AddRange(ScanSourceFileForForbiddenStringGlyphs(showcasePanelPath));
            glyphViolations.AddRange(ScanSourceFileForForbiddenStringGlyphs(showcaseStagePath));
            glyphViolations.AddRange(ScanSourceFileForForbiddenStringGlyphs(vfxControllerPath));
            glyphViolations.AddRange(ScanSourceFileForForbiddenStringGlyphs(hudPath));
            Assert.IsEmpty(glyphViolations,
                "Forbidden Unicode glyphs found in mount/showcase scripts:\n" + string.Join("\n", glyphViolations));

            // LoginAndMainMenuPanel.cs wiring
            string mainMenuCode = StripCSharpComments(ReadAssetText(assetsRoot, "Scripts/Presentation/UI/LoginAndMainMenuPanel.cs"));
            StringAssert.Contains("OnOpenMountShowcaseClicked", mainMenuCode,
                "LoginAndMainMenuPanel.cs must expose OnOpenMountShowcaseClicked.");
            StringAssert.Contains("\"main_menu_mounts_btn\"", mainMenuCode,
                "LoginAndMainMenuPanel.cs must name the mounts button 'main_menu_mounts_btn'.");

            // ExclusiveUISuiteController.cs stage routing
            string suiteCode = StripCSharpComments(ReadAssetText(assetsRoot, "Scripts/Presentation/UI/ExclusiveUISuiteController.cs"));
            string mountStageBody = ExtractExpressionOrBlockBody(
                suiteCode,
                @"\bbool\s+PanelUsesMountShowcaseStage\s*\([^)]*\)",
                "PanelUsesMountShowcaseStage");
            StringAssert.Contains("ExclusivePanelId.MountShowcase", mountStageBody,
                "PanelUsesMountShowcaseStage must return true for ExclusivePanelId.MountShowcase.");

            string heroStageBody = ExtractExpressionOrBlockBody(
                suiteCode,
                @"\bbool\s+PanelUsesHeroStage\s*\([^)]*\)",
                "PanelUsesHeroStage");
            Assert.IsFalse(heroStageBody.Contains("ExclusivePanelId.MainMenu"),
                "PanelUsesHeroStage must be false for MainMenu.");
            Assert.IsFalse(heroStageBody.Contains("ExclusivePanelId.MountShowcase"),
                "PanelUsesHeroStage must be false for MountShowcase.");

            // UIThemeAndPanelManager.cs enum value
            string themeMgrCode = StripCSharpComments(ReadAssetText(assetsRoot, "Scripts/Presentation/UI/UIThemeAndPanelManager.cs"));
            Assert.IsTrue(Regex.IsMatch(themeMgrCode, @"\bMountShowcase\s*=\s*23\b"),
                "ExclusivePanelId must define MountShowcase = 23 in UIThemeAndPanelManager.cs.");

            // CosmicThemeApplier.cs Deferred set
            string applierCode = StripCSharpComments(ReadAssetText(assetsRoot, "Scripts/Presentation/UI/CosmicTheme/CosmicThemeApplier.cs"));
            Match deferredMatch = Regex.Match(applierCode, @"\bDeferred\s*=\s*new\s+HashSet<ExclusivePanelId>\s*\{", RegexOptions.Singleline);
            Assert.IsTrue(deferredMatch.Success, "CosmicThemeApplier.Deferred initializer not found.");
            string deferredBlock = ExtractBraceBlock(applierCode, applierCode.IndexOf('{', deferredMatch.Index), "CosmicThemeApplier.Deferred");
            StringAssert.Contains("ExclusivePanelId.MountShowcase", deferredBlock,
                "CosmicThemeApplier.Deferred must include ExclusivePanelId.MountShowcase.");

            // GameBootstrapController.cs mount test arena and sandbox allow
            string bootstrapCode = StripCSharpComments(ReadAssetText(assetsRoot, "Scripts/Presentation/GameBootstrapController.cs"));
            Assert.IsTrue(Regex.IsMatch(bootstrapCode, @"\bvoid\s+EnterMountTestArena\s*\("),
                "GameBootstrapController.cs must define EnterMountTestArena.");
            string allowBody = ExtractMethodBody(
                bootstrapCode,
                @"\bbool\s+IsSurfaceMountAllowedNow\s*\(\s*\)\s*\{",
                "IsSurfaceMountAllowedNow");
            StringAssert.Contains("IsWhiteboxSandboxArena", allowBody,
                "IsSurfaceMountAllowedNow must allow mounts inside IsWhiteboxSandboxArena.");
        }

        [Test]
        public void MountHudOverlay_UsesDynamicScrollRectAndIconResourcePath_WithoutHardcodedPopoverHeight()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string hudCode = StripCSharpComments(ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/MountHudOverlay.cs"));

            StringAssert.Contains("ScrollRect", hudCode, "MountHudOverlay.cs must use ScrollRect for dynamic catalog paging.");
            StringAssert.Contains("IconResourcePath", hudCode, "MountHudOverlay.cs must bind IconResourcePath for mount icons.");
            Assert.IsFalse(Regex.IsMatch(hudCode, @"\bPopoverHeight\s*=\s*366f?\b"),
                "MountHudOverlay.cs must not hardcode PopoverHeight = 366f.");
        }

        // =====================================================================
        // 3) Pending Fixes Regression Guards
        // =====================================================================

        [Test]
        public void BossUniqueEscudoFornalhaKargos_ResolvesCanonicalModelPath_AndFbxExists()
        {
            ItemDefinition def = ItemCatalog.Get(BossUniqueItemRules.EscudoFornalhaKargosId);
            Assert.IsNotNull(def, "ItemCatalog must contain BossUniqueItemRules.EscudoFornalhaKargosId.");
            Assert.AreEqual("Models/Weapons/boss_escudo_fornalha_kargos", def.ResourceModelPath,
                "EscudoFornalhaKargosId must resolve canonical shield FBX path.");

            string assetsRoot = ResolveGameAssetsRoot();
            string fbxPath = ResolveResourceFullPath(Path.Combine(assetsRoot, "Resources"), def.ResourceModelPath + ".fbx");
            Assert.IsTrue(File.Exists(fbxPath), "Shield FBX missing: " + fbxPath);
            Assert.Greater(new FileInfo(fbxPath).Length, 0L, "Shield FBX is empty: " + fbxPath);
            ExtractValidLowercaseGuid(fbxPath + ".meta");
        }

        [Test]
        public void Item3DMockCatalog_ResolvesJewelryRing_ForBothAnlAndAnePrefixes()
        {
            Assert.AreEqual(Item3DMockShape.JewelryRing, Item3DMockCatalog.ResolveMockShape(null, "anl_t1_test"),
                "Prefix 'anl_' must resolve to JewelryRing.");
            Assert.AreEqual(Item3DMockShape.JewelryRing, Item3DMockCatalog.ResolveMockShape(null, "ane_t1_test"),
                "Prefix 'ane_' must resolve to JewelryRing.");
        }

        [Test]
        public void PasswordRecoveryService_ReturnsOkFalse_WhenLocalForceResetFails()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string code = StripCSharpComments(ReadAssetText(assetsRoot, "Scripts/Backend/PasswordRecoveryService.cs"));
            string completeBody = ExtractMethodBody(
                code,
                @"\bvoid\s+CompleteLocalReset\s*\([^)]*\)\s*\{",
                "CompleteLocalReset");

            Match ifMatch = Regex.Match(
                completeBody,
                @"\bif\s*\(\s*db\.ForceResetLocalPassword\s*\([^)]*\)\s*\|\|\s*db\.ForceResetLocalPassword\s*\([^)]*\)\s*\)\s*\{",
                RegexOptions.Singleline);
            Assert.IsTrue(ifMatch.Success,
                "CompleteLocalReset must check both ForceResetLocalPassword calls.");

            int successOpen = completeBody.IndexOf('{', ifMatch.Index + ifMatch.Length - 1);
            string successBlock = ExtractBraceBlock(completeBody, successOpen, "CompleteLocalReset.successBlock");
            int failureStart = successOpen + successBlock.Length;
            Assert.Less(failureStart, completeBody.Length,
                "CompleteLocalReset must contain a failure handler after the ForceResetLocalPassword if-block.");

            string failureBlock = completeBody.Substring(failureStart);
            Assert.IsTrue(Regex.IsMatch(failureBlock, @"\bOk\s*=\s*false\b"),
                "CompleteLocalReset failure branch must return Ok = false.");
            Assert.IsFalse(Regex.IsMatch(failureBlock, @"\bOk\s*=\s*true\b"),
                "CompleteLocalReset failure branch must never return Ok = true.");
        }

        [Test]
        public void PvPOnlineClient_HasNoLiteralOpponentWinner_AndAttachesBearerAuthHeader()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string code = StripCSharpComments(ReadAssetText(assetsRoot, "Scripts/Backend/PvPOnlineClient.cs"));

            Assert.IsFalse(Regex.IsMatch(code, "\"opponent\"", RegexOptions.IgnoreCase),
                "PvPOnlineClient.cs must not assign or hardcode literal \"opponent\" winner ID.");

            string attachBody = ExtractMethodBody(
                code,
                @"\bvoid\s+AttachAuthHeader\s*\([^)]*\)\s*\{",
                "AttachAuthHeader");
            Assert.IsTrue(Regex.IsMatch(attachBody, "SetRequestHeader\\s*\\(\\s*\"Authorization\"\\s*,\\s*\"Bearer\\s+\""),
                "AttachAuthHeader must set Authorization Bearer header.");

            string getBody = ExtractMethodBody(code, @"\bUnityWebRequest\s+GetJson\s*\([^)]*\)\s*\{", "GetJson");
            StringAssert.Contains("AttachAuthHeader", getBody, "GetJson must attach Authorization Bearer header.");

            string postBody = ExtractMethodBody(code, @"\bUnityWebRequest\s+PostJson\s*\([^)]*\)\s*\{", "PostJson");
            StringAssert.Contains("AttachAuthHeader", postBody, "PostJson must attach Authorization Bearer header.");
        }

        [Test]
        public void ConquestLocalization_ArchonSceneMissing_AvoidsFalseBuildSettingsClaim_AndModalUsesKey()
        {
            const string key = "conquest.archon_scene_missing";
            string[] falseUnregisteredPhrases =
            {
                "not registered",
                "isn't registered",
                "unregistered",
                "not in buildsettings",
                "nao registrada",
                "n\u00e3o registrada",
                "nao cadastrada",
                "n\u00e3o cadastrada",
                "nao esta no buildsettings",
                "n\u00e3o est\u00e1 no buildsettings",
                "ausente no buildsettings"
            };

            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];
                string val = ConquestLocalization.Get(lang, key, null, null);
                Assert.IsFalse(string.IsNullOrWhiteSpace(val), key + " [" + lang + "] must not be empty.");
                Assert.AreNotEqual(key, val, key + " [" + lang + "] returned raw key.");
                StringAssert.Contains("Scene_ArchonBase", val, key + " [" + lang + "] must name Scene_ArchonBase.");
                Assert.IsNull(FindFirstForbiddenGlyph(val), key + " [" + lang + "] contains forbidden Unicode glyph.");

                string lower = val.ToLowerInvariant();
                for (int p = 0; p < falseUnregisteredPhrases.Length; p++)
                {
                    Assert.IsFalse(lower.Contains(falseUnregisteredPhrases[p]),
                        key + " [" + lang + "] must not falsely claim unregistered in BuildSettings: " + val);
                }
            }

            string assetsRoot = ResolveGameAssetsRoot();
            string modalCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/UI/PlanetaryConquest/PlanetaryConquestBaseUpgradeModalView.cs"));
            Assert.IsTrue(Regex.IsMatch(modalCode, @"\bLoc\s*\(\s*""conquest\.archon_scene_missing"""),
                "PlanetaryConquestBaseUpgradeModalView.cs must pass \"conquest.archon_scene_missing\" to Loc().");
        }

        [Test]
        public void GameSession_ResetCampaignIdentityForNewGame_CallsEnsureStarterMountsOwned()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string sessionCode = StripCSharpComments(ReadAssetText(assetsRoot, "Scripts/Backend/GameSession.cs"));
            string body = ExtractMethodBody(
                sessionCode,
                @"\bvoid\s+ResetCampaignIdentityForNewGame\s*\(\s*\)\s*\{",
                "ResetCampaignIdentityForNewGame");

            int invIdx = body.IndexOf("Inventory = new InventorySystem();", StringComparison.Ordinal);
            Assert.GreaterOrEqual(invIdx, 0, "ResetCampaignIdentityForNewGame must reset Inventory.");

            int starterIdx = body.IndexOf("EnsureStarterMountsOwned();", StringComparison.Ordinal);
            Assert.Greater(starterIdx, invIdx,
                "ResetCampaignIdentityForNewGame must call EnsureStarterMountsOwned() after resetting Inventory.");
        }
    }
}
