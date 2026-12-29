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
    /// Pure-Core EditMode guards for the Aurea-Nexo door-frame aura VFX migration.
    /// Ensures the legacy cyan Voronoi threshold cylinder stays removed, the new
    /// DoorFrameAuraVfxController obeys VFX/shader/collider/Unicode rules, and every
    /// referenced Shaders/VFX resource exists on disk with zero reversed smoothstep literals.
    /// </summary>
    public sealed class DoorFrameAuraVfxTests
    {
        private const string ControllerRelPath = "Scripts/Presentation/Vfx/DoorFrameAuraVfxController.cs";
        private const string CosmicPortalVfxRelPath = "Scripts/Presentation/Vfx/CosmicPortalArchVfx.cs";
        private const string CosmicPortalShaderRelPath = "Resources/Shaders/VFX/VFX_CosmicPortalVortex.shader";
        private const string RealisticPlanetShaderRelPath = "Resources/Shaders/Environment/PD_RealisticPlanet.shader";
        private const string SlotLoaderRelPath = "Scripts/Presentation/AureaNexo/AureaNexoAssetSlotLoader.cs";
        private const string VfxDirRelPath = "Scripts/Presentation/Vfx";

        private static readonly Regex MetaGuidRegex = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        private static readonly Regex ResourceShaderRegex = new Regex(
            @"""(Shaders/VFX/[^""\s]+)""",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRegex = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private static readonly Regex SmoothstepCallRegex = new Regex(
            @"\bsmoothstep\s*\(",
            RegexOptions.Compiled);

        private static readonly Regex PowCallRegex = new Regex(
            @"\bpow\s*\(",
            RegexOptions.Compiled);

        private static readonly Regex FallBackOffRegex = new Regex(
            @"(?m)^\s*FallBack\s+Off\b",
            RegexOptions.Compiled);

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

        private static string ReadAssetFile(string relativePath)
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string fullPath = Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Required file not found: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char c = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                // Single-line comment
                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n') i++;
                    continue;
                }

                // Multi-line comment (preserve line breaks)
                if (c == '/' && next == '*')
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

                // Char literal
                if (c == '\'')
                {
                    sb.Append(c);
                    i++;
                    while (i < len)
                    {
                        sb.Append(source[i]);
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            i++;
                            sb.Append(source[i]);
                        }
                        else if (source[i] == '\'')
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                // String literal (normal, interpolated, verbatim, interpolated verbatim)
                if (c == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                            || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(c);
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
                            if (source[i] == '"')
                            {
                                i++;
                                break;
                            }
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
                            if (source[i] == '"')
                            {
                                i++;
                                break;
                            }
                            i++;
                        }
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        private static string StripShaderComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char c = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && next == '*')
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
                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        private static int FindMatchingBraceEnd(string code, int openBraceIndex)
        {
            int depth = 0;
            int i = openBraceIndex;
            int len = code.Length;

            while (i < len)
            {
                char c = code[i];
                if (c == '\'')
                {
                    i++;
                    while (i < len)
                    {
                        if (code[i] == '\\') { i += 2; continue; }
                        if (code[i] == '\'') { i++; break; }
                        i++;
                    }
                    continue;
                }
                if (c == '"')
                {
                    bool isVerbatim = (i >= 1 && code[i - 1] == '@')
                        || (i >= 2 && ((code[i - 2] == '@' && code[i - 1] == '$')
                            || (code[i - 2] == '$' && code[i - 1] == '@')));
                    i++;
                    while (i < len)
                    {
                        if (isVerbatim)
                        {
                            if (code[i] == '"' && i + 1 < len && code[i + 1] == '"') { i += 2; continue; }
                            if (code[i] == '"') { i++; break; }
                        }
                        else
                        {
                            if (code[i] == '\\') { i += 2; continue; }
                            if (code[i] == '"') { i++; break; }
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
                i++;
            }

            return -1;
        }

        private static List<string> ExtractMemberBodies(string code, Regex signatureRegex)
        {
            var bodies = new List<string>();
            foreach (Match m in signatureRegex.Matches(code))
            {
                int pos = m.Index + m.Length;
                while (pos < code.Length && char.IsWhiteSpace(code[pos])) pos++;
                if (pos >= code.Length) continue;

                if (code[pos] == '{')
                {
                    int end = FindMatchingBraceEnd(code, pos);
                    if (end > pos)
                        bodies.Add(code.Substring(pos, end - pos + 1));
                }
                else if (pos + 1 < code.Length && code[pos] == '=' && code[pos + 1] == '>')
                {
                    int semi = code.IndexOf(';', pos + 2);
                    if (semi > pos)
                        bodies.Add(code.Substring(pos, semi - pos + 1));
                }
            }
            return bodies;
        }

        private static void ScanForForbiddenUnicode(string rawSource, string label, List<string> violations)
        {
            string[] rawLines = rawSource.Split('\n');
            for (int lineIdx = 0; lineIdx < rawLines.Length; lineIdx++)
            {
                string line = rawLines[lineIdx];
                for (int k = 0; k < line.Length; k++)
                {
                    int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                        ? char.ConvertToUtf32(line, k++)
                        : line[k];
                    if (IsForbiddenIconCodePoint(cp))
                    {
                        violations.Add(string.Format(CultureInfo.InvariantCulture,
                            "{0}:{1} raw U+{2:X4}", label, lineIdx + 1, cp));
                        break;
                    }
                }
            }

            string codeOnly = StripCSharpComments(rawSource);
            string[] codeLines = codeOnly.Split('\n');
            for (int lineIdx = 0; lineIdx < codeLines.Length; lineIdx++)
            {
                foreach (Match m in UnicodeEscapeRegex.Matches(codeLines[lineIdx]))
                {
                    string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                    int cp = Convert.ToInt32(hex, 16);
                    if (IsForbiddenIconCodePoint(cp))
                    {
                        violations.Add(string.Format(CultureInfo.InvariantCulture,
                            "{0}:{1} escape U+{2:X4}", label, lineIdx + 1, cp));
                        break;
                    }
                }
            }
        }

        private static bool TryParseHlslFloatLiteral(string token, out double value)
        {
            value = 0.0;
            if (string.IsNullOrWhiteSpace(token)) return false;
            string s = token.Trim();
            char last = s[s.Length - 1];
            if (last == 'f' || last == 'F' || last == 'h' || last == 'H')
                s = s.Substring(0, s.Length - 1);
            if (s.Length == 0) return false;
            if (!Regex.IsMatch(s, @"^[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?$"))
                return false;
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return false;
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static bool TryExtractFirstTwoCallArgs(string src, int openParenIndex, out string arg0, out string arg1)
        {
            arg0 = null;
            arg1 = null;
            int depth = 0;
            int argStart = openParenIndex + 1;
            var args = new List<string>(2);

            for (int i = openParenIndex + 1; i < src.Length; i++)
            {
                char c = src[i];
                if (c == '(') depth++;
                else if (c == ')')
                {
                    if (depth == 0) break;
                    depth--;
                }
                else if (c == ',' && depth == 0)
                {
                    args.Add(src.Substring(argStart, i - argStart));
                    argStart = i + 1;
                    if (args.Count == 2)
                    {
                        arg0 = args[0];
                        arg1 = args[1];
                        return true;
                    }
                }
            }
            return false;
        }

        private static int CountLineNumber(string text, int index)
        {
            int line = 1;
            for (int i = 0; i < index && i < text.Length; i++)
            {
                if (text[i] == '\n') line++;
            }
            return line;
        }

        [Test]
        public void DoorFrameAuraVfxController_ExistsWithMetaAndValidGuid()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string csPath = Path.Combine(assetsRoot, ControllerRelPath.Replace('/', Path.DirectorySeparatorChar));
            string metaPath = csPath + ".meta";

            Assert.IsTrue(File.Exists(csPath), "Missing DoorFrameAuraVfxController.cs at " + csPath);
            Assert.Greater(new FileInfo(csPath).Length, 200, "DoorFrameAuraVfxController.cs is unexpectedly empty.");
            Assert.IsTrue(File.Exists(metaPath), "Missing DoorFrameAuraVfxController.cs.meta at " + metaPath);

            string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
            StringAssert.Contains("fileFormatVersion: 2", metaText, "Invalid .meta header format.");
            StringAssert.Contains("MonoImporter:", metaText, "Expected MonoImporter section in .cs.meta.");

            Match guidMatch = MetaGuidRegex.Match(metaText);
            Assert.IsTrue(guidMatch.Success, "Valid lowercase 32-hex GUID not found in " + metaPath);
            string guid = guidMatch.Groups[1].Value;
            Assert.AreNotEqual(new string('0', 32), guid, "GUID must not be all zeros.");

            string vfxDir = Path.Combine(assetsRoot, VfxDirRelPath.Replace('/', Path.DirectorySeparatorChar));
            string normalizedTarget = Path.GetFullPath(metaPath);
            foreach (string otherMeta in Directory.GetFiles(vfxDir, "*.meta", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFullPath(otherMeta), normalizedTarget, StringComparison.OrdinalIgnoreCase))
                    continue;
                Match otherMatch = MetaGuidRegex.Match(File.ReadAllText(otherMeta, Encoding.UTF8));
                if (otherMatch.Success)
                {
                    Assert.AreNotEqual(guid, otherMatch.Groups[1].Value,
                        "Duplicate GUID in Presentation/Vfx shared with " + Path.GetFileName(otherMeta));
                }
            }
        }

        [Test]
        public void AureaNexoAssetSlotLoader_NoLongerCreatesCyanVoronoiCylinderOrOverwritesScale()
        {
            string code = StripCSharpComments(ReadAssetFile(SlotLoaderRelPath));

            var attachSig = new Regex(
                @"\bAttachEntrancePortalVfx\s*\(\s*GameObject\s+\w+(?:\s*,\s*[^)]*)?\)",
                RegexOptions.Compiled);
            List<string> attachBodies = ExtractMemberBodies(code, attachSig);
            Assert.IsNotEmpty(attachBodies, "Could not find AttachEntrancePortalVfx method definition.");

            string combinedAttach = string.Join("\n", attachBodies);
            Assert.IsTrue(
                Regex.IsMatch(combinedAttach, @"\bDoorFrameAuraVfxController\s*\.\s*Attach\s*\("),
                "AttachEntrancePortalVfx must delegate to DoorFrameAuraVfxController.Attach.");

            Assert.IsFalse(
                Regex.IsMatch(combinedAttach, @"\b(?:CreatePrimitive|Prim)\s*\(|\bPrimitiveType\s*\.\s*Cylinder\b"),
                "AttachEntrancePortalVfx must not create primitive cylinder geometry.");

            Assert.IsFalse(
                Regex.IsMatch(code, @"\bPortalThresholdRing\b"),
                "AureaNexoAssetSlotLoader must not reference or instantiate legacy PortalThresholdRing.");
            Assert.IsFalse(
                Regex.IsMatch(code, @"\bPortalGoldRim\b"),
                "AureaNexoAssetSlotLoader must not reference or instantiate legacy PortalGoldRim.");

            var beaconSig = new Regex(@"\bclass\s+AureaNexoEntrancePortalBeacon\b[^{]*", RegexOptions.Compiled);
            List<string> beaconBodies = ExtractMemberBodies(code, beaconSig);
            Assert.IsNotEmpty(beaconBodies, "Could not find AureaNexoEntrancePortalBeacon class definition.");
            string beaconBody = beaconBodies[0];

            Assert.IsFalse(
                Regex.IsMatch(beaconBody, @"new\s+Vector3\s*\(\s*([A-Za-z_]\w*)\s*,\s*1(?:\.0+)?[fFdDmM]?\s*,\s*\1\s*\)"),
                "AureaNexoEntrancePortalBeacon must not overwrite scale with new Vector3(s, 1f, s).");
            Assert.IsFalse(
                Regex.IsMatch(beaconBody, @"\.\s*localScale\s*=\s*new\s+Vector3\s*\(\s*[^,]+\s*,\s*1(?:\.0+)?[fFdDmM]?\s*,\s*[^)]+\)"),
                "AureaNexoEntrancePortalBeacon must not hardcode Y=1f when updating localScale.");
        }

        private static bool BodyCallsDestroyTransitively(string sourceCode, string entryBody, int maxDepth)
        {
            var ignoredKeywords = new HashSet<string>(StringComparer.Ordinal)
            {
                "if", "for", "foreach", "while", "switch", "catch", "using",
                "lock", "fixed", "sizeof", "typeof", "nameof", "new", "return"
            };
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<KeyValuePair<string, int>>();
            queue.Enqueue(new KeyValuePair<string, int>(entryBody, 0));

            var destroyRx = new Regex(@"\bDestroy(?:Immediate)?\s*\(", RegexOptions.Compiled);
            var callRx = new Regex(@"\b([A-Za-z_]\w*)\s*\(", RegexOptions.Compiled);

            while (queue.Count > 0)
            {
                KeyValuePair<string, int> current = queue.Dequeue();
                if (destroyRx.IsMatch(current.Key))
                    return true;
                if (current.Value >= maxDepth)
                    continue;

                foreach (Match call in callRx.Matches(current.Key))
                {
                    string callee = call.Groups[1].Value;
                    if (ignoredKeywords.Contains(callee) || !visited.Add(callee))
                        continue;
                    var calleeSig = new Regex(
                        @"(?m)^\s*(?:(?:private|protected|internal|public|static|virtual|override|sealed|async)\s+)+[A-Za-z_][\w<>\.\[\]\?]*\s+"
                        + Regex.Escape(callee) + @"\s*\([^)]*\)",
                        RegexOptions.Compiled);
                    foreach (string calleeBody in ExtractMemberBodies(sourceCode, calleeSig))
                    {
                        queue.Enqueue(new KeyValuePair<string, int>(calleeBody, current.Value + 1));
                    }
                }
            }
            return false;
        }

        [Test]
        public void DoorFrameAuraVfxController_FollowsAllVfxAndGuardConstraints()
        {
            string code = StripCSharpComments(ReadAssetFile(ControllerRelPath));

            var forbiddenPatterns = new KeyValuePair<string, string>[]
            {
                new KeyValuePair<string, string>(@"\bCreatePrimitive\b", "CreatePrimitive is forbidden."),
                new KeyValuePair<string, string>(@"\bPrimitiveType\b", "PrimitiveType is forbidden."),
                new KeyValuePair<string, string>(@"\bEnableKeyword\s*\(\s*""_BLENDMODE_ADD""\s*\)", "EnableKeyword(\"_BLENDMODE_ADD\") is forbidden."),
                new KeyValuePair<string, string>(@"\bShader\s*\.\s*Find\s*\(\s*""(?:Unlit/Transparent|Unlit/Color|Standard|Particles/Standard Unlit)""\s*\)", "Forbidden Built-In shader lookup."),
                new KeyValuePair<string, string>(@"\bAddComponent\s*(?:<[^>]*Collider[^>]*>|\([^)]*Collider[^)]*\))", "Aura VFX must never attach any Collider."),
                new KeyValuePair<string, string>(@"tex_energy_crystal_cyan_veins", "Legacy cyan Voronoi vein texture is forbidden."),
                new KeyValuePair<string, string>(@"vfx_02_voronoi_energy", "Legacy Voronoi energy texture is forbidden.")
            };

            var violations = new List<string>();
            foreach (KeyValuePair<string, string> rule in forbiddenPatterns)
            {
                Match m = Regex.Match(code, rule.Key);
                if (m.Success)
                    violations.Add(rule.Value + " Matched: " + m.Value);
            }
            Assert.IsEmpty(violations, "Forbidden VFX/guard pattern(s) found:\n" + string.Join("\n", violations));

            Assert.IsTrue(
                Regex.IsMatch(code, @"\bShadowCastingMode\s*\.\s*Off\b"),
                "DoorFrameAuraVfxController must disable shadows via ShadowCastingMode.Off.");

            var onDestroySig = new Regex(@"\bvoid\s+OnDestroy\s*\(\s*\)", RegexOptions.Compiled);
            List<string> onDestroyBodies = ExtractMemberBodies(code, onDestroySig);
            Assert.IsNotEmpty(onDestroyBodies, "DoorFrameAuraVfxController must implement OnDestroy().");
            Assert.IsTrue(
                BodyCallsDestroyTransitively(code, onDestroyBodies[0], 4),
                "OnDestroy() must destroy owned runtime materials/resources.");

            Assert.IsTrue(
                Regex.IsMatch(code, @"\.isSupported\b"),
                "DoorFrameAuraVfxController must validate shader.isSupported before creating renderers.");
            StringAssert.Contains(
                "\"Hidden/InternalErrorShader\"",
                code,
                "DoorFrameAuraVfxController must guard against Hidden/InternalErrorShader.");
            Assert.IsTrue(
                Regex.IsMatch(code, @"\bStepSimulation\s*\("),
                "DoorFrameAuraVfxController must expose StepSimulation for EditMode verification.");

            // Match canonical model suffixes so both full names (door_*) and substring matchers pass cleanly.
            string[] requiredDoorModelTokens =
            {
                "stained_glass_arch",
                "gothic_arched_portal",
                "imperial_double_gate",
                "cosmic_portal_arch"
            };
            foreach (string modelToken in requiredDoorModelTokens)
            {
                Assert.IsTrue(
                    code.IndexOf(modelToken, StringComparison.OrdinalIgnoreCase) >= 0,
                    "DoorFrameAuraVfxController must handle door model profile: door_" + modelToken);
            }
        }

        [Test]
        public void DoorFrameAuraVfxController_HasZeroBrokenUnicodeOrEmojiChars()
        {
            var violations = new List<string>();
            ScanForForbiddenUnicode(ReadAssetFile(ControllerRelPath), "DoorFrameAuraVfxController.cs", violations);
            ScanForForbiddenUnicode(ReadAssetFile(SlotLoaderRelPath), "AureaNexoAssetSlotLoader.cs", violations);

            Assert.IsEmpty(
                violations,
                "Forbidden emoji/tofu Unicode icon glyph(s) found:\n" + string.Join("\n", violations));
        }

        [Test]
        public void DoorFrameAuraVfxController_UsesOnlyExistingResourceShadersAndZeroReversedSmoothstep()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            string code = StripCSharpComments(ReadAssetFile(ControllerRelPath));

            var shaderRelPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in ResourceShaderRegex.Matches(code))
            {
                string raw = m.Groups[1].Value.Replace('\\', '/').Trim();
                if (raw.EndsWith(".shader", StringComparison.OrdinalIgnoreCase))
                    raw = raw.Substring(0, raw.Length - ".shader".Length);
                shaderRelPaths.Add(raw);
            }

            Assert.IsNotEmpty(
                shaderRelPaths,
                "DoorFrameAuraVfxController must reference at least one shader under Resources/Shaders/VFX/.");

            var violations = new List<string>();
            foreach (string relPath in shaderRelPaths)
            {
                string shaderFile = Path.Combine(resourcesRoot, relPath.Replace('/', Path.DirectorySeparatorChar) + ".shader");
                if (!File.Exists(shaderFile))
                {
                    violations.Add("Missing shader resource: " + relPath + ".shader");
                    continue;
                }
                if (!File.Exists(shaderFile + ".meta"))
                    violations.Add("Missing shader .meta: " + relPath + ".shader.meta");

                string strippedShader = StripShaderComments(File.ReadAllText(shaderFile, Encoding.UTF8));
                FindReversedSmoothstepViolations(strippedShader, relPath + ".shader", violations);
            }

            Assert.IsEmpty(
                violations,
                "Shader resource validation failed:\n" + string.Join("\n", violations));
        }

        private static void FindReversedSmoothstepViolations(string strippedShader, string label, List<string> violations)
        {
            foreach (Match call in SmoothstepCallRegex.Matches(strippedShader))
            {
                int openParen = call.Index + call.Length - 1;
                string arg0;
                string arg1;
                if (!TryExtractFirstTwoCallArgs(strippedShader, openParen, out arg0, out arg1))
                    continue;

                double edge0;
                double edge1;
                bool hasEdge0 = TryParseHlslFloatLiteral(arg0, out edge0);
                bool hasEdge1 = TryParseHlslFloatLiteral(arg1, out edge1);
                string trim1 = arg1.TrimStart();

                bool reversedLiteralPair = hasEdge0 && hasEdge1 && edge0 > edge1;
                bool reversedPositiveToNegVar = hasEdge0 && !hasEdge1 && edge0 > 0.0 && trim1.StartsWith("-", StringComparison.Ordinal);

                if (reversedLiteralPair || reversedPositiveToNegVar)
                {
                    int line = CountLineNumber(strippedShader, call.Index);
                    violations.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}:{1} reversed smoothstep({2}, {3}, ...)",
                        label, line, arg0.Trim(), arg1.Trim()));
                }
            }
        }

        private static bool TryExtractTwoCallArgs(string src, int openParenIndex, out string arg0, out string arg1)
        {
            arg0 = null;
            arg1 = null;
            int depth = 0;
            int argStart = openParenIndex + 1;
            var args = new List<string>(2);

            for (int i = openParenIndex + 1; i < src.Length; i++)
            {
                char c = src[i];
                if (c == '(') depth++;
                else if (c == ')')
                {
                    if (depth == 0)
                    {
                        args.Add(src.Substring(argStart, i - argStart));
                        if (args.Count >= 2)
                        {
                            arg0 = args[0];
                            arg1 = args[1];
                            return true;
                        }
                        return false;
                    }
                    depth--;
                }
                else if (c == ',' && depth == 0)
                {
                    args.Add(src.Substring(argStart, i - argStart));
                    argStart = i + 1;
                    if (args.Count == 2)
                    {
                        arg0 = args[0];
                        arg1 = args[1];
                        return true;
                    }
                }
            }
            return false;
        }

        private static void FindUnguardedPowBaseViolations(string strippedShader, string label, List<string> violations)
        {
            foreach (Match call in PowCallRegex.Matches(strippedShader))
            {
                int openParen = call.Index + call.Length - 1;
                string arg0;
                string arg1;
                if (!TryExtractTwoCallArgs(strippedShader, openParen, out arg0, out arg1))
                {
                    int errLine = CountLineNumber(strippedShader, call.Index);
                    violations.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}:{1} could not parse pow(...) arguments",
                        label, errLine));
                    continue;
                }

                string baseTrim = arg0.Trim();
                double lit;
                bool isPositiveLiteral = TryParseHlslFloatLiteral(baseTrim, out lit) && lit > 0.0;
                bool isGuarded = Regex.IsMatch(baseTrim, @"^(?:max|abs)\s*\(");

                if (!isPositiveLiteral && !isGuarded)
                {
                    int line = CountLineNumber(strippedShader, call.Index);
                    violations.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}:{1} unguarded pow base (risk of negative/zero NaN): pow({2}, {3})",
                        label, line, baseTrim, arg1.Trim()));
                }
            }
        }

        [Test]
        public void CosmicPortalVortexShader_HasZeroReversedSmoothstep_SafePow_AndFallBackOff()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string shaderPath = Path.Combine(assetsRoot, CosmicPortalShaderRelPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(shaderPath), "Missing shader: " + shaderPath);
            Assert.IsTrue(File.Exists(shaderPath + ".meta"), "Missing shader .meta: " + shaderPath + ".meta");

            string stripped = StripShaderComments(File.ReadAllText(shaderPath, Encoding.UTF8));
            var violations = new List<string>();

            FindReversedSmoothstepViolations(stripped, "VFX_CosmicPortalVortex.shader", violations);
            FindUnguardedPowBaseViolations(stripped, "VFX_CosmicPortalVortex.shader", violations);

            Assert.IsTrue(
                FallBackOffRegex.IsMatch(stripped),
                "VFX_CosmicPortalVortex.shader must declare 'FallBack Off' after SubShader.");

            Assert.IsEmpty(
                violations,
                "VFX_CosmicPortalVortex.shader validation failed:\n" + string.Join("\n", violations));
        }

        [Test]
        public void CosmicPortalArchVfx_FollowsShaderScaleAndCleanupGuards()
        {
            string raw = ReadAssetFile(CosmicPortalVfxRelPath);
            string code = StripCSharpComments(raw);

            Assert.IsTrue(
                Regex.IsMatch(code, @"\.isSupported\b"),
                "CosmicPortalArchVfx.cs must validate shader.isSupported.");
            StringAssert.Contains(
                "\"Hidden/InternalError",
                code,
                "CosmicPortalArchVfx.cs must guard against Hidden/InternalError shaders.");

            Assert.IsTrue(
                Regex.IsMatch(code, @"\blossyScale\b"),
                "CosmicPortalArchVfx.cs must read transform.lossyScale to compensate non-unit FBX scales.");
            Assert.IsTrue(
                Regex.IsMatch(code, @"_vfxRoot[\s\S]{0,1600}\blocalScale\s*=") || Regex.IsMatch(code, @"localScale\s*=\s*wideAlongX\s*\?[\s\S]{0,200}1f\s*/\s*"),
                "CosmicPortalArchVfx.cs must compensate root localScale by dividing by lossyScale components.");
            Assert.IsTrue(
                Regex.IsMatch(code, @"\b1f\s*/\s*s[xyz]\b"),
                "CosmicPortalArchVfx.cs must divide _vfxRoot.localScale by sanitized lossyScale components.");
            StringAssert.Contains(
                "PortalInnerHorizonHalo",
                code,
                "CosmicPortalArchVfx.cs must exclude PortalInnerHorizonHalo when computing arch bounds.");

            var onDestroySig = new Regex(@"\bvoid\s+OnDestroy\s*\(\s*\)", RegexOptions.Compiled);
            List<string> onDestroyBodies = ExtractMemberBodies(code, onDestroySig);
            Assert.IsNotEmpty(onDestroyBodies, "CosmicPortalArchVfx.cs must implement OnDestroy().");
            Assert.IsTrue(
                BodyCallsDestroyTransitively(code, onDestroyBodies[0], 4),
                "CosmicPortalArchVfx.OnDestroy() must destroy owned runtime materials.");

            var unicodeViolations = new List<string>();
            ScanForForbiddenUnicode(raw, "CosmicPortalArchVfx.cs", unicodeViolations);
            Assert.IsEmpty(
                unicodeViolations,
                "Forbidden emoji/tofu Unicode icon glyph(s) found:\n" + string.Join("\n", unicodeViolations));
        }

        [Test]
        public void RealisticPlanetShader_HasZeroReversedLiteralSmoothstep()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string shaderPath = Path.Combine(assetsRoot, RealisticPlanetShaderRelPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(shaderPath), "Missing shader: " + shaderPath);
            Assert.IsTrue(File.Exists(shaderPath + ".meta"), "Missing shader .meta: " + shaderPath + ".meta");

            string stripped = StripShaderComments(File.ReadAllText(shaderPath, Encoding.UTF8));
            var violations = new List<string>();
            FindReversedSmoothstepViolations(stripped, "PD_RealisticPlanet.shader", violations);

            Assert.IsEmpty(
                violations,
                "PD_RealisticPlanet.shader validation failed:\n" + string.Join("\n", violations));
        }
    }
}
