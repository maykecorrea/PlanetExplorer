using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guard tests for the 5-element obsidian MotherShip Elevator
    /// (Quantum Teleport) modal: Deck 01..04 + 05 Aurea-Nexo, sculpted centered close X,
    /// scoped USS scrollers, keyboard digits 4/5 routing, and 7-language localization.
    /// </summary>
    public sealed class MotherShipElevatorFiveElementsTests
    {
        private const string Deck05TextureRelative = "Resources/Textures/UI/MotherShip/deck_05_aurea_nexo.png";
        private const string CloseIconTextureRelative = "Resources/Textures/UI/MotherShipReactor/anu_close_x.png";
        private const string ElevatorUssRelative = "Resources/UI/MotherShipElevatorModal.uss";
        private const string ElevatorViewRelative = "Scripts/Presentation/UI/MotherShipElevatorModalView.cs";
        private const string DesktopInputRouterRelative = "Scripts/Presentation/DesktopInputRouter.cs";
        private const string MotherShipControllerRelative = "Scripts/Presentation/MotherShipInteriorRuntimeController.cs";

        private static readonly GameLanguage[] ExpectedSevenLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR,
            GameLanguage.CH
        };

        private static readonly string[] RequiredGoldAndScrollSelectors =
        {
            ".elev-deck-card--gold",
            ".elev-card-blade--gold",
            ".elev-deck-thumb-frame--gold",
            ".elev-deck-code--gold",
            ".elev-feature-tag--gold",
            ".elev-cta-pill--gold",
            ".elev-rail-node--gold",
            ".elev-decks-scroll"
        };

        private static readonly Regex Hex32GuidRegex = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Multiline);

        private static readonly Regex StandaloneEcoRegex = new Regex(
            @"(?<![A-Za-z0-9_])ECO(?![A-Za-z0-9_])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly byte[] PngSignature =
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A
        };

        private struct ExtractedStringLiteral
        {
            public int Line;
            public string RawText;
            public string StaticTextWithoutInterpolations;
        }

        private static string ResolveAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate))
                    return candidate;

                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts", "Core")))
                    return direct;

                dir = Path.GetDirectoryName(dir);
            }

            Assert.Fail("Could not locate Game/Assets root directory.");
            return string.Empty;
        }

        private static string ResolveAssetPath(string relativePath)
        {
            return Path.Combine(ResolveAssetsRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetFile(string relativePath)
        {
            string full = ResolveAssetPath(relativePath);
            Assert.IsTrue(File.Exists(full), $"Missing asset file: {full}");
            return File.ReadAllText(full, Encoding.UTF8);
        }

        private static uint ReadBigEndianUInt32(byte[] data, int offset)
        {
            return ((uint)data[offset] << 24)
                | ((uint)data[offset + 1] << 16)
                | ((uint)data[offset + 2] << 8)
                | data[offset + 3];
        }

        private static string ReadMetaGuid(string metaFullPath)
        {
            Assert.IsTrue(File.Exists(metaFullPath), $"Missing .meta file: {metaFullPath}");
            string content = File.ReadAllText(metaFullPath, Encoding.UTF8);
            Match m = Hex32GuidRegex.Match(content);
            Assert.IsTrue(m.Success, $"Missing or invalid lowercase 32-hex GUID in: {metaFullPath}");
            return m.Groups[1].Value;
        }

        private static void AssertValidPng(string relativePath, uint expectedWidth, uint expectedHeight, byte expectedColorType)
        {
            string fullPath = ResolveAssetPath(relativePath);
            Assert.IsTrue(File.Exists(fullPath), $"Missing PNG asset: {fullPath}");

            byte[] bytes = File.ReadAllBytes(fullPath);
            Assert.GreaterOrEqual(bytes.Length, 33, $"Truncated PNG ({bytes.Length} bytes): {relativePath}");

            for (int i = 0; i < PngSignature.Length; i++)
            {
                Assert.AreEqual(PngSignature[i], bytes[i],
                    $"Invalid PNG magic byte at index {i} for {relativePath}.");
            }

            string ihdr = Encoding.ASCII.GetString(bytes, 12, 4);
            Assert.AreEqual("IHDR", ihdr, $"Missing IHDR chunk in {relativePath}.");

            uint width = ReadBigEndianUInt32(bytes, 16);
            uint height = ReadBigEndianUInt32(bytes, 20);
            byte colorType = bytes[25];

            if (expectedWidth > 0u)
                Assert.AreEqual(expectedWidth, width, $"Unexpected PNG width for {relativePath}.");
            else
                Assert.Greater(width, 0u, $"Invalid zero PNG width for {relativePath}.");

            if (expectedHeight > 0u)
                Assert.AreEqual(expectedHeight, height, $"Unexpected PNG height for {relativePath}.");
            else
                Assert.Greater(height, 0u, $"Invalid zero PNG height for {relativePath}.");

            Assert.AreEqual(expectedColorType, colorType,
                $"Unexpected PNG colorType for {relativePath} (expected {expectedColorType}, got {colorType}).");
        }

        private static void AssertMetaGuidUniqueAcrossAssets(string targetMetaFullPath, string targetGuid)
        {
            string assetsRoot = ResolveAssetsRoot();
            string normalizedTarget = Path.GetFullPath(targetMetaFullPath);
            var collisions = new List<string>();

            foreach (string metaPath in Directory.EnumerateFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFullPath(metaPath), normalizedTarget, StringComparison.OrdinalIgnoreCase))
                    continue;

                string content = File.ReadAllText(metaPath, Encoding.UTF8);
                Match m = Hex32GuidRegex.Match(content);
                if (m.Success && string.Equals(m.Groups[1].Value, targetGuid, StringComparison.Ordinal))
                    collisions.Add(metaPath);
            }

            Assert.IsEmpty(collisions,
                $"GUID '{targetGuid}' for {targetMetaFullPath} collides with:\n" + string.Join("\n", collisions));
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

        private static string StripCSharpCommentsPreserveStrings(string source)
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

        private static List<ExtractedStringLiteral> ExtractCSharpStringLiterals(string source)
        {
            var results = new List<ExtractedStringLiteral>();
            int i = 0;
            int len = source.Length;
            int line = 1;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (ch == '\n') { line++; i++; continue; }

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
                        if (source[i] == '\n') line++;
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            i += 2;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (ch == '\'')
                {
                    i++;
                    while (i < len)
                    {
                        if (source[i] == '\n') line++;
                        if (source[i] == '\\' && i + 1 < len) { i += 2; continue; }
                        if (source[i] == '\'') { i++; break; }
                        i++;
                    }
                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                            || (source[i - 2] == '$' && source[i - 1] == '@')));
                    bool isInterpolated = (i >= 1 && source[i - 1] == '$')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                            || (source[i - 2] == '$' && source[i - 1] == '@')));

                    int startLine = line;
                    var raw = new StringBuilder();
                    var staticOnly = new StringBuilder();
                    i++;

                    while (i < len)
                    {
                        char c = source[i];
                        if (c == '\n') line++;

                        if (isInterpolated && c == '{')
                        {
                            if (i + 1 < len && source[i + 1] == '{')
                            {
                                raw.Append("{{");
                                staticOnly.Append('{');
                                i += 2;
                                continue;
                            }

                            int depth = 1;
                            raw.Append('{');
                            i++;
                            while (i < len && depth > 0)
                            {
                                char ic = source[i];
                                if (ic == '\n') line++;
                                if (ic == '"')
                                {
                                    bool innerVerbatim = (i >= 1 && source[i - 1] == '@')
                                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                                            || (source[i - 2] == '$' && source[i - 1] == '@')));
                                    raw.Append(ic);
                                    i++;
                                    while (i < len)
                                    {
                                        char sc = source[i];
                                        if (sc == '\n') line++;
                                        if (innerVerbatim)
                                        {
                                            if (sc == '"' && i + 1 < len && source[i + 1] == '"')
                                            {
                                                raw.Append("\"\"");
                                                i += 2;
                                                continue;
                                            }
                                            raw.Append(sc);
                                            if (sc == '"') { i++; break; }
                                            i++;
                                        }
                                        else
                                        {
                                            if (sc == '\\' && i + 1 < len)
                                            {
                                                raw.Append(sc);
                                                raw.Append(source[i + 1]);
                                                i += 2;
                                                continue;
                                            }
                                            raw.Append(sc);
                                            if (sc == '"') { i++; break; }
                                            i++;
                                        }
                                    }
                                    continue;
                                }
                                if (ic == '{') depth++;
                                else if (ic == '}') depth--;
                                raw.Append(ic);
                                i++;
                            }
                            staticOnly.Append(' ');
                            continue;
                        }

                        if (isInterpolated && c == '}' && i + 1 < len && source[i + 1] == '}')
                        {
                            raw.Append("}}");
                            staticOnly.Append('}');
                            i += 2;
                            continue;
                        }

                        if (isVerbatim)
                        {
                            if (c == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                raw.Append("\"\"");
                                staticOnly.Append('"');
                                i += 2;
                                continue;
                            }
                            if (c == '"') { i++; break; }
                            raw.Append(c);
                            staticOnly.Append(c);
                            i++;
                        }
                        else
                        {
                            if (c == '\\' && i + 1 < len)
                            {
                                char esc = source[i + 1];
                                raw.Append(c);
                                raw.Append(esc);
                                if (esc == 'u' && i + 5 < len)
                                {
                                    string hex = source.Substring(i + 2, 4);
                                    if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int uVal))
                                    {
                                        raw.Append(hex);
                                        staticOnly.Append((char)uVal);
                                        i += 6;
                                        continue;
                                    }
                                }
                                if (esc == 'U' && i + 9 < len)
                                {
                                    string hex = source.Substring(i + 2, 8);
                                    if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int uVal)
                                        && uVal >= 0 && uVal <= 0x10FFFF)
                                    {
                                        raw.Append(hex);
                                        staticOnly.Append(char.ConvertFromUtf32(uVal));
                                        i += 10;
                                        continue;
                                    }
                                }
                                if (esc == 'n' || esc == 'r' || esc == 't')
                                    staticOnly.Append(' ');
                                else
                                    staticOnly.Append(esc);
                                i += 2;
                                continue;
                            }
                            if (c == '"') { i++; break; }
                            raw.Append(c);
                            staticOnly.Append(c);
                            i++;
                        }
                    }

                    results.Add(new ExtractedStringLiteral
                    {
                        Line = startLine,
                        RawText = raw.ToString(),
                        StaticTextWithoutInterpolations = staticOnly.ToString()
                    });
                    continue;
                }

                i++;
            }

            return results;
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
                    Assert.GreaterOrEqual(depth, 0,
                        $"{fileLabel}: unexpected closing brace '}}' at index {i}.");
                }
            }

            Assert.AreEqual(0, depth,
                $"{fileLabel}: unbalanced braces '{{}}' (final depth {depth}).");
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

        private static List<string> FindForbiddenCodePoints(string text, string contextLabel)
        {
            var violations = new List<string>();
            for (int k = 0; k < text.Length; k++)
            {
                int cp = char.IsHighSurrogate(text, k) && k + 1 < text.Length && char.IsLowSurrogate(text, k + 1)
                    ? char.ConvertToUtf32(text, k++)
                    : text[k];
                if (IsForbiddenIconCodePoint(cp))
                    violations.Add($"{contextLabel} U+{cp:X4}");
            }
            return violations;
        }

        private static string ExtractMethodBody(string code, string signaturePattern)
        {
            Match m = Regex.Match(code, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Method not found matching pattern: {signaturePattern}");

            int openIdx = code.IndexOf('{', m.Index + m.Length - 1);
            Assert.GreaterOrEqual(openIdx, 0, $"Missing opening brace for: {signaturePattern}");

            int depth = 0;
            for (int i = openIdx; i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(openIdx, i - openIdx + 1);
                }
            }

            Assert.Fail($"Missing closing brace for: {signaturePattern}");
            return string.Empty;
        }

        private static List<string> ExtractBalancedCallArguments(string code, string callPattern)
        {
            var calls = new List<string>();
            foreach (Match m in Regex.Matches(code, callPattern))
            {
                int openParen = m.Index + m.Length - 1;
                Assert.AreEqual('(', code[openParen], $"Expected '(' for call pattern {callPattern}.");

                int depth = 0;
                int closeParen = -1;
                for (int i = openParen; i < code.Length; i++)
                {
                    if (code[i] == '(') depth++;
                    else if (code[i] == ')')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            closeParen = i;
                            break;
                        }
                    }
                }

                Assert.Greater(closeParen, openParen, $"Unclosed call matching pattern {callPattern}.");
                calls.Add(code.Substring(openParen + 1, closeParen - openParen - 1));
            }
            return calls;
        }

        private static void AssertLocalizedStringValid(string value, string label)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"{label} must be non-empty.");
            List<string> badGlyphs = FindForbiddenCodePoints(value, label);
            Assert.IsEmpty(badGlyphs, $"{label} contains forbidden Unicode glyph(s): " + string.Join(", ", badGlyphs));
            Assert.IsFalse(StandaloneEcoRegex.IsMatch(value), $"{label} must not contain standalone 'ECO': '{value}'.");
        }

        [Test]
        public void Deck05AureaNexoTexture_AndSculptedCloseIcon_ExistWithUniqueMetaGuids()
        {
            AssertValidPng(Deck05TextureRelative, 1024u, 682u, 6);
            AssertValidPng(CloseIconTextureRelative, 0u, 0u, 6);

            string deck05MetaPath = ResolveAssetPath(Deck05TextureRelative + ".meta");
            string closeMetaPath = ResolveAssetPath(CloseIconTextureRelative + ".meta");
            string deck05Guid = ReadMetaGuid(deck05MetaPath);
            string closeGuid = ReadMetaGuid(closeMetaPath);

            Assert.AreNotEqual(deck05Guid, closeGuid,
                "deck_05_aurea_nexo.png.meta and anu_close_x.png.meta must not share the same GUID.");

            AssertMetaGuidUniqueAcrossAssets(deck05MetaPath, deck05Guid);
            AssertMetaGuidUniqueAcrossAssets(closeMetaPath, closeGuid);
        }

        [Test]
        public void MotherShipElevatorModalUss_CenteredCloseBtn_FiveElements_ObsidianAndScopedScrollers()
        {
            string rawCss = ReadAssetFile(ElevatorUssRelative);
            string cssNoComments = StripCssComments(rawCss);

            AssertBalancedBraces(cssNoComments, "MotherShipElevatorModal.uss");

            var unicodeViolations = new List<string>();
            string[] rawLines = rawCss.Split('\n');
            for (int i = 0; i < rawLines.Length; i++)
                unicodeViolations.AddRange(FindForbiddenCodePoints(rawLines[i], $"MotherShipElevatorModal.uss:{i + 1}"));
            Assert.IsEmpty(unicodeViolations,
                "Forbidden Unicode glyphs found in MotherShipElevatorModal.uss:\n" + string.Join("\n", unicodeViolations));

            bool closeHasAlignCenter = false;
            bool closeHasJustifyCenter = false;
            int closeBaseRuleCount = 0;
            int amberThumbSelectorCount = 0;
            var unscopedScrollers = new List<string>();

            var closeBaseSelectorRegex = new Regex(
                @"(?:^|[\s>+~])(?:[A-Za-z_][A-Za-z0-9_-]*)?\.elev-close-btn$",
                RegexOptions.CultureInvariant);
            var amberThumbSelectorRegex = new Regex(
                @"\.elev-deck-thumb-frame--amber(?![A-Za-z0-9_-])",
                RegexOptions.CultureInvariant);

            foreach (Match block in Regex.Matches(cssNoComments, @"([^{}]+)\{([^{}]*)\}"))
            {
                string selectorList = block.Groups[1].Value;
                string body = block.Groups[2].Value;
                string[] selectors = selectorList.Split(',');

                bool matchesCloseBase = false;
                for (int i = 0; i < selectors.Length; i++)
                {
                    string sel = Regex.Replace(selectors[i].Trim(), @"\s+", " ");
                    if (sel.Length == 0) continue;

                    if (closeBaseSelectorRegex.IsMatch(sel))
                        matchesCloseBase = true;

                    if (sel.IndexOf("Scroller.unity-scroller--", StringComparison.Ordinal) >= 0)
                    {
                        if (!Regex.IsMatch(sel, @"^\.elev-backdrop(?:\s|>|\.|#)"))
                            unscopedScrollers.Add(sel);
                    }

                    if (amberThumbSelectorRegex.IsMatch(sel))
                        amberThumbSelectorCount++;
                }

                if (matchesCloseBase)
                {
                    closeBaseRuleCount++;
                    if (Regex.IsMatch(body, @"(?<![A-Za-z0-9_-])align-items\s*:\s*center\s*(?:;|$)", RegexOptions.IgnoreCase))
                        closeHasAlignCenter = true;
                    if (Regex.IsMatch(body, @"(?<![A-Za-z0-9_-])justify-content\s*:\s*center\s*(?:;|$)", RegexOptions.IgnoreCase))
                        closeHasJustifyCenter = true;
                }
            }

            Assert.Greater(closeBaseRuleCount, 0,
                "MotherShipElevatorModal.uss must define a base .elev-close-btn rule.");
            Assert.IsTrue(closeHasAlignCenter,
                "Base .elev-close-btn rule must set 'align-items: center'.");
            Assert.IsTrue(closeHasJustifyCenter,
                "Base .elev-close-btn rule must set 'justify-content: center'.");

            Assert.IsEmpty(unscopedScrollers,
                "All Scroller.unity-scroller-- selectors must be scoped under .elev-backdrop:\n"
                + string.Join("\n", unscopedScrollers));

            Assert.AreEqual(1, amberThumbSelectorCount,
                $"'.elev-deck-thumb-frame--amber' must appear exactly once (found {amberThumbSelectorCount}).");

            Assert.IsFalse(
                Regex.IsMatch(cssNoComments, @"\.elev-emblem-glyph(?![A-Za-z0-9_-])"),
                "Dead selector '.elev-emblem-glyph' must be removed from MotherShipElevatorModal.uss.");

            var legacyBluePatterns = new[]
            {
                ("rgba(8, 34, 62", @"rgba\(\s*8\s*,\s*34\s*,\s*62\b"),
                ("rgba(42, 148, 204", @"rgba\(\s*42\s*,\s*148\s*,\s*204\b"),
                ("rgba(16, 66, 106", @"rgba\(\s*16\s*,\s*66\s*,\s*106\b")
            };
            foreach (var (label, pattern) in legacyBluePatterns)
            {
                Assert.IsFalse(
                    Regex.IsMatch(cssNoComments, pattern, RegexOptions.IgnoreCase),
                    $"Legacy navy/sky-blue color '{label}' must not appear in MotherShipElevatorModal.uss.");
            }

            for (int i = 0; i < RequiredGoldAndScrollSelectors.Length; i++)
            {
                string sel = RequiredGoldAndScrollSelectors[i];
                Assert.IsTrue(
                    Regex.IsMatch(cssNoComments, Regex.Escape(sel) + @"(?![A-Za-z0-9_-])"),
                    $"Required selector missing in MotherShipElevatorModal.uss: '{sel}'.");
            }
        }

        [Test]
        public void MotherShipElevatorModalView_FiveEqualDestinations_SculptedClose_AndCompatContract()
        {
            string rawCode = ReadAssetFile(ElevatorViewRelative);
            string codeNoComments = StripCSharpCommentsPreserveStrings(rawCode);
            List<ExtractedStringLiteral> literals = ExtractCSharpStringLiterals(rawCode);

            var unicodeViolations = new List<string>();
            for (int i = 0; i < literals.Count; i++)
            {
                unicodeViolations.AddRange(
                    FindForbiddenCodePoints(
                        literals[i].StaticTextWithoutInterpolations,
                        $"MotherShipElevatorModalView.cs:{literals[i].Line}"));
            }
            Assert.IsEmpty(unicodeViolations,
                "Forbidden Unicode glyphs found in MotherShipElevatorModalView.cs string literals:\n"
                + string.Join("\n", unicodeViolations));

            Assert.IsTrue(
                Regex.IsMatch(codeNoComments, @"\bpublic\s+const\s+int\s+DeckEntryCount\s*=\s*4\s*;"),
                "MotherShipElevatorModalView must preserve 'public const int DeckEntryCount = 4;'.");
            Assert.IsTrue(
                Regex.IsMatch(codeNoComments, @"\bpublic\s+const\s+int\s+HangarDeckIndex\s*=\s*4\s*;"),
                "MotherShipElevatorModalView must preserve 'public const int HangarDeckIndex = 4;'.");
            Assert.IsTrue(
                Regex.IsMatch(codeNoComments, @"\bpublic\s+const\s+int\s+AureaNexoEntryIndex\s*=\s*5\s*;"),
                "MotherShipElevatorModalView must define 'public const int AureaNexoEntryIndex = 5;'.");
            Assert.IsTrue(
                Regex.IsMatch(codeNoComments, @"\bpublic\s+const\s+int\s+TotalDestinationCount\s*=\s*5\s*;"),
                "MotherShipElevatorModalView must define 'public const int TotalDestinationCount = 5;'.");

            bool usesAnuCloseX = false;
            bool loadsDeck05 = false;
            bool buildsDeckCard = false;
            bool buildsRailNode = false;
            bool buildsAureaBtn = false;

            for (int i = 0; i < literals.Count; i++)
            {
                string raw = literals[i].RawText;
                if (raw.IndexOf("anu_close_x", StringComparison.Ordinal) >= 0) usesAnuCloseX = true;
                if (raw.IndexOf("deck_05_aurea_nexo", StringComparison.Ordinal) >= 0) loadsDeck05 = true;
                if (raw.IndexOf("ElevatorDeckCard_", StringComparison.Ordinal) >= 0) buildsDeckCard = true;
                if (raw.IndexOf("ElevatorRailNode_", StringComparison.Ordinal) >= 0) buildsRailNode = true;
                if (string.Equals(raw, "MotherShipTravelAureaNexoBtn", StringComparison.Ordinal)) buildsAureaBtn = true;
            }

            Assert.IsTrue(usesAnuCloseX, "MotherShipElevatorModalView must load sculpted 'anu_close_x' close icon.");
            Assert.IsFalse(
                codeNoComments.IndexOf("icon_aurea_close", StringComparison.Ordinal) >= 0,
                "MotherShipElevatorModalView must not reference legacy 'icon_aurea_close'.");
            Assert.IsTrue(loadsDeck05, "MotherShipElevatorModalView must load 'deck_05_aurea_nexo'.");
            Assert.IsTrue(buildsDeckCard, "MotherShipElevatorModalView must build 'ElevatorDeckCard_' elements.");
            Assert.IsTrue(buildsRailNode, "MotherShipElevatorModalView must build 'ElevatorRailNode_' elements.");
            Assert.IsTrue(buildsAureaBtn, "MotherShipElevatorModalView must build 'MotherShipTravelAureaNexoBtn'.");
        }

        [Test]
        public void DesktopInputRouter_AndMotherShipController_SupportKeys4And5_AndAureaNexoCallback()
        {
            string routerCode = StripCSharpCommentsPreserveStrings(ReadAssetFile(DesktopInputRouterRelative));
            string wasDigitBody = ExtractMethodBody(
                routerCode,
                @"\bpublic\s+static\s+bool\s+WasDigitPressed\s*\(\s*int\s+[A-Za-z_][A-Za-z0-9_]*\s*\)");

            Assert.IsTrue(
                Regex.IsMatch(wasDigitBody, @"==\s*4\b[\s\S]{0,100}?GameInputAction\.Skill4\b"),
                "DesktopInputRouter.WasDigitPressed must map digit 4 to GameInputAction.Skill4.");
            Assert.IsTrue(
                Regex.IsMatch(wasDigitBody, @"==\s*5\b[\s\S]{0,100}?GameInputAction\.Skill5\b"),
                "DesktopInputRouter.WasDigitPressed must map digit 5 to GameInputAction.Skill5.");

            string controllerCode = StripCSharpCommentsPreserveStrings(ReadAssetFile(MotherShipControllerRelative));
            Assert.IsTrue(
                Regex.IsMatch(controllerCode, @"\bpublic\s+void\s+TravelToAureaNexoFromElevator\s*\(\s*\)"),
                "MotherShipInteriorRuntimeController must define 'public void TravelToAureaNexoFromElevator()'.");

            List<string> initCalls = ExtractBalancedCallArguments(controllerCode, @"\b_elevatorModal\.Initialize\s*\(");
            Assert.IsNotEmpty(initCalls,
                "MotherShipInteriorRuntimeController must initialize _elevatorModal.");
            for (int i = 0; i < initCalls.Count; i++)
            {
                StringAssert.Contains("TravelToAureaNexoFromElevator", initCalls[i],
                    $"_elevatorModal.Initialize call #{i + 1} must pass TravelToAureaNexoFromElevator.");
            }

            Assert.IsTrue(
                Regex.IsMatch(
                    controllerCode,
                    @"DesktopInputRouter\.WasDigitPressed\s*\(\s*MotherShipElevatorModalView\.AureaNexoEntryIndex\s*\)"),
                "MotherShipInteriorRuntimeController must poll DesktopInputRouter.WasDigitPressed(MotherShipElevatorModalView.AureaNexoEntryIndex).");
        }

        [Test]
        public void AureaNexoLocalizationCatalog_SevenLanguages_ElevatorFiveElementsComplete()
        {
            Assert.AreEqual(7, AureaNexoLocalizationCatalog.AllLanguages.Count,
                "AureaNexoLocalizationCatalog must expose all 7 official languages.");

            for (int i = 0; i < ExpectedSevenLanguages.Length; i++)
            {
                GameLanguage lang = ExpectedSevenLanguages[i];
                string prefix = $"[{lang}] ";

                AssertLocalizedStringValid(
                    AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaKicker(lang),
                    prefix + "GetMotherShipElevatorAureaKicker");
                AssertLocalizedStringValid(
                    AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaCardTitle(lang),
                    prefix + "GetMotherShipElevatorAureaCardTitle");
                AssertLocalizedStringValid(
                    AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaBadge(lang),
                    prefix + "GetMotherShipElevatorAureaBadge");

                string shortCode = AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaShortCode(lang);
                AssertLocalizedStringValid(shortCode, prefix + "GetMotherShipElevatorAureaShortCode");
                Assert.AreEqual("ANX", shortCode, prefix + "Short code should match compact 'ANX' rail badge.");

                AssertLocalizedStringValid(
                    AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaActionLabel(lang),
                    prefix + "GetMotherShipElevatorAureaActionLabel");
                AssertLocalizedStringValid(
                    AureaNexoLocalizationCatalog.GetMotherShipElevatorFooterSelectHint(lang),
                    prefix + "GetMotherShipElevatorFooterSelectHint");

                string[] tags = AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaTags(lang);
                Assert.IsNotNull(tags, prefix + "GetMotherShipElevatorAureaTags returned null.");
                Assert.AreEqual(3, tags.Length, prefix + "GetMotherShipElevatorAureaTags must return exactly 3 tags.");
                for (int t = 0; t < tags.Length; t++)
                    AssertLocalizedStringValid(tags[t], $"{prefix}GetMotherShipElevatorAureaTags[{t}]");

                string hint = AureaNexoLocalizationCatalog.GetMotherShipTravelToAureaNexoHint(lang);
                AssertLocalizedStringValid(hint, prefix + "GetMotherShipTravelToAureaNexoHint");
                StringAssert.Contains("13", hint, prefix + "Hint must reflect 13 interiors.");

                switch (lang)
                {
                    case GameLanguage.BR:
                    case GameLanguage.PT:
                        StringAssert.Contains("9", hint, prefix + "Hint must mention 9 districts.");
                        StringAssert.Contains("Forja", hint, prefix + "Hint must mention Aether Forge.");
                        StringAssert.Contains("Emp", hint, prefix + "Hint must mention Grand Emporium.");
                        break;
                    case GameLanguage.EN:
                        StringAssert.Contains("9", hint, prefix + "Hint must mention 9 districts.");
                        StringAssert.Contains("Forge", hint, prefix + "Hint must mention Aether Forge.");
                        StringAssert.Contains("Emporium", hint, prefix + "Hint must mention Grand Emporium.");
                        break;
                    case GameLanguage.FR:
                        StringAssert.Contains("9", hint, prefix + "Hint must mention 9 districts.");
                        StringAssert.Contains("Forge", hint, prefix + "Hint must mention Aether Forge.");
                        StringAssert.Contains("Emporium", hint, prefix + "Hint must mention Grand Emporium.");
                        break;
                    case GameLanguage.AL:
                        StringAssert.Contains("9", hint, prefix + "Hint must mention 9 districts.");
                        StringAssert.Contains("Schmiede", hint, prefix + "Hint must mention Aether Forge.");
                        Assert.IsTrue(hint.IndexOf("emporium", StringComparison.OrdinalIgnoreCase) >= 0,
                            prefix + "Hint must mention Grand Emporium.");
                        break;
                    case GameLanguage.CH:
                        StringAssert.Contains("\u4E5D", hint, prefix + "Hint must mention 9 districts.");
                        StringAssert.Contains("\u953B\u7089", hint, prefix + "Hint must mention Aether Forge.");
                        StringAssert.Contains("\u5546\u884C", hint, prefix + "Hint must mention Grand Emporium.");
                        break;
                    case GameLanguage.AR:
                        StringAssert.Contains("9", hint, prefix + "Hint must mention 9 districts.");
                        StringAssert.Contains("\u0645\u0633\u0628\u0643", hint, prefix + "Hint must mention Aether Forge.");
                        StringAssert.Contains("\u0627\u0644\u0633\u0648\u0642", hint, prefix + "Hint must mention Grand Emporium.");
                        break;
                }
            }
        }
    }
}
