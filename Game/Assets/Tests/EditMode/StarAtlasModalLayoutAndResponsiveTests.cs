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
    /// Pure-Core source-contract guard suite for the expanded Star Atlas (Atlas Estelar) modal:
    /// slim responsive frame, USS hygiene, button alignment/truncation, sidebar 2-line rows,
    /// sleek map legend/tooltip/hub label gates, and zero forbidden Unicode icon glyphs.
    /// </summary>
    public sealed class StarAtlasModalLayoutAndResponsiveTests
    {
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

            Assert.Fail("Could not locate Game/Assets directory.");
            return string.Empty;
        }

        private static string ReadAssetsFile(params string[] relativeParts)
        {
            string path = ResolveAssetsRoot();
            for (int i = 0; i < relativeParts.Length; i++)
                path = Path.Combine(path, relativeParts[i]);

            Assert.IsTrue(File.Exists(path), $"Required file not found: {path}");
            return File.ReadAllText(path);
        }

        private static string StripUssComments(string raw)
        {
            return Regex.Replace(
                raw,
                @"/\*[\s\S]*?\*/",
                m => new string('\n', m.Value.Split('\n').Length - 1));
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int n = source.Length;
            while (i < n)
            {
                char c = source[i];
                if (c == '/' && i + 1 < n && source[i + 1] == '/')
                {
                    while (i < n && source[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < n && source[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }
                if ((c == '@' && i + 1 < n && source[i + 1] == '"')
                    || (c == '@' && i + 2 < n && source[i + 1] == '$' && source[i + 2] == '"'))
                {
                    int prefixLen = source[i + 1] == '$' ? 3 : 2;
                    for (int p = 0; p < prefixLen; p++) sb.Append(source[i++]);
                    while (i < n)
                    {
                        sb.Append(source[i]);
                        if (source[i] == '"')
                        {
                            if (i + 1 < n && source[i + 1] == '"')
                            {
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '"')
                {
                    sb.Append(source[i++]);
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (sc == '\\' && i < n)
                        {
                            sb.Append(source[i++]);
                            continue;
                        }
                        if (sc == '"') break;
                    }
                    continue;
                }
                if (c == '\'')
                {
                    sb.Append(source[i++]);
                    while (i < n)
                    {
                        char ch = source[i];
                        sb.Append(ch);
                        i++;
                        if (ch == '\\' && i < n)
                        {
                            sb.Append(source[i++]);
                            continue;
                        }
                        if (ch == '\'') break;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        private static string ExtractBalancedBlock(string code, int openBraceIndex)
        {
            if (openBraceIndex < 0 || openBraceIndex >= code.Length || code[openBraceIndex] != '{')
                return string.Empty;

            int depth = 0;
            int i = openBraceIndex;
            int n = code.Length;
            while (i < n)
            {
                char c = code[i];
                if ((c == '@' && i + 1 < n && code[i + 1] == '"')
                    || (c == '@' && i + 2 < n && code[i + 1] == '$' && code[i + 2] == '"'))
                {
                    i += code[i + 1] == '$' ? 3 : 2;
                    while (i < n)
                    {
                        if (code[i] == '"')
                        {
                            if (i + 1 < n && code[i + 1] == '"') { i += 2; continue; }
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '"')
                {
                    i++;
                    while (i < n)
                    {
                        if (code[i] == '\\') { i += 2; continue; }
                        if (code[i] == '"') { i++; break; }
                        i++;
                    }
                    continue;
                }
                if (c == '\'')
                {
                    i++;
                    while (i < n)
                    {
                        if (code[i] == '\\') { i += 2; continue; }
                        if (code[i] == '\'') { i++; break; }
                        i++;
                    }
                    continue;
                }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
                i++;
            }

            return string.Empty;
        }

        private static string ExtractMethodBody(string codeNoComments, string methodName, out string paramList)
        {
            paramList = string.Empty;
            string pattern = @"\b" + Regex.Escape(methodName) + @"\s*\(([^;{}]*)\)\s*\{";
            foreach (Match m in Regex.Matches(codeNoComments, pattern, RegexOptions.Singleline))
            {
                int openBrace = m.Index + m.Length - 1;
                string body = ExtractBalancedBlock(codeNoComments, openBrace);
                if (!string.IsNullOrEmpty(body))
                {
                    paramList = m.Groups[1].Value;
                    return body;
                }
            }

            return string.Empty;
        }

        private static string ExtractMethodBody(string codeNoComments, string methodName)
        {
            return ExtractMethodBody(codeNoComments, methodName, out _);
        }

        private static List<float> ExtractStyleFloatValues(string source, string memberPath)
        {
            var values = new List<float>();
            string pattern = Regex.Escape(memberPath) + @"\s*=\s*(-?\d+(?:\.\d+)?)\s*f?\s*;";
            foreach (Match m in Regex.Matches(source, pattern))
            {
                if (float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                    values.Add(v);
            }

            return values;
        }

        private static string ExtractUssDeclarationsMatching(string ussNoComments, Func<string, bool> selectorPredicate)
        {
            var sb = new StringBuilder();
            var blockRegex = new Regex(@"([^{}]+)\{([^{}]*)\}");
            foreach (Match m in blockRegex.Matches(ussNoComments))
            {
                string[] selectors = m.Groups[1].Value.Split(',');
                for (int i = 0; i < selectors.Length; i++)
                {
                    if (selectorPredicate(selectors[i].Trim()))
                    {
                        sb.Append(m.Groups[2].Value);
                        sb.Append('\n');
                        break;
                    }
                }
            }

            return sb.ToString();
        }

        private static bool HasClassListAssignment(string code, string className)
        {
            string pattern = @"(?:AddToClassList|EnableInClassList)\s*\(\s*""" + Regex.Escape(className) + @"""";
            return Regex.IsMatch(code, pattern);
        }

        private static string GetFirstParameterName(string paramList)
        {
            string first = paramList.Split(',')[0].Trim();
            Match m = Regex.Match(first, @"([A-Za-z_][A-Za-z0-9_]*)\s*$");
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        private static void AssertButtonContract(
            string source,
            string fieldName,
            string optionalHelperName = null)
        {
            string helperBody = string.Empty;
            string helperParam = string.Empty;
            bool calledHelper = false;
            if (!string.IsNullOrEmpty(optionalHelperName))
            {
                helperBody = ExtractMethodBody(source, optionalHelperName, out string paramList);
                helperParam = GetFirstParameterName(paramList);
                calledHelper = !string.IsNullOrEmpty(helperBody)
                    && !string.IsNullOrEmpty(helperParam)
                    && Regex.IsMatch(source, @"\b" + Regex.Escape(optionalHelperName) + @"\s*\(\s*" + Regex.Escape(fieldName) + @"\s*,");
            }

            bool MatchesStyle(string styleProperty, string valuePattern)
            {
                string directRx = Regex.Escape(fieldName) + @"\s*\.\s*style\s*\.\s*" + styleProperty + @"\s*=\s*" + valuePattern + @"\s*;";
                if (Regex.IsMatch(source, directRx))
                    return true;
                if (calledHelper)
                {
                    string helperRx = Regex.Escape(helperParam) + @"\s*\.\s*style\s*\.\s*" + styleProperty + @"\s*=\s*" + valuePattern + @"\s*;";
                    if (Regex.IsMatch(helperBody, helperRx))
                        return true;
                }
                return false;
            }

            Assert.IsTrue(
                MatchesStyle("unityTextAlign", @"(?:UnityEngine\.)?TextAnchor\.MiddleCenter"),
                $"{fieldName} must set style.unityTextAlign = TextAnchor.MiddleCenter.");
            Assert.IsTrue(
                MatchesStyle("whiteSpace", @"(?:UnityEngine\.UIElements\.)?WhiteSpace\.NoWrap"),
                $"{fieldName} must set style.whiteSpace = WhiteSpace.NoWrap.");
            Assert.IsTrue(
                MatchesStyle("textOverflow", @"(?:UnityEngine\.UIElements\.)?TextOverflow\.Ellipsis"),
                $"{fieldName} must set style.textOverflow = TextOverflow.Ellipsis.");

            bool hasArtClass =
                Regex.IsMatch(source, Regex.Escape(fieldName) + @"\s*\.\s*(?:AddToClassList|EnableInClassList)\s*\(\s*""pd-has-art-bg""")
                || (calledHelper && Regex.IsMatch(helperBody, Regex.Escape(helperParam) + @"\s*\.\s*(?:AddToClassList|EnableInClassList)\s*\(\s*""pd-has-art-bg"""));
            Assert.IsTrue(hasArtClass, $"{fieldName} must apply the \"pd-has-art-bg\" class.");
        }

        private static bool HasZeroPaddingReset(string declarations)
        {
            if (Regex.IsMatch(
                declarations,
                @"\bpadding\s*:\s*0(?:\.0+)?(?:px)?(?:\s+0(?:\.0+)?(?:px)?){0,3}\s*;",
                RegexOptions.IgnoreCase))
            {
                return true;
            }

            bool top = Regex.IsMatch(declarations, @"\bpadding-top\s*:\s*0(?:\.0+)?(?:px)?\s*;", RegexOptions.IgnoreCase);
            bool bottom = Regex.IsMatch(declarations, @"\bpadding-bottom\s*:\s*0(?:\.0+)?(?:px)?\s*;", RegexOptions.IgnoreCase);
            bool left = Regex.IsMatch(declarations, @"\bpadding-left\s*:\s*0(?:\.0+)?(?:px)?\s*;", RegexOptions.IgnoreCase);
            bool right = Regex.IsMatch(declarations, @"\bpadding-right\s*:\s*0(?:\.0+)?(?:px)?\s*;", RegexOptions.IgnoreCase);
            return top && bottom && left && right;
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

        private static void ScanCSharpForForbiddenIcons(string fileName, string raw, List<string> violations)
        {
            string[] lines = raw.Replace("\r\n", "\n").Split('\n');
            var escapeRx = new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})");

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
                    if (i + 1 < len && line[i] == '/' && line[i + 1] == '/') break;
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
                        for (int k = 0; k < body.Length; k++)
                        {
                            int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                ? char.ConvertToUtf32(body, k++)
                                : body[k];
                            if (IsForbiddenIconCodePoint(cp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} literal U+{cp:X4}");
                                break;
                            }
                        }

                        if (!isVerbatim)
                        {
                            foreach (Match m in escapeRx.Matches(body))
                            {
                                string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                                int cp = Convert.ToInt32(hex, 16);
                                if (IsForbiddenIconCodePoint(cp))
                                {
                                    violations.Add($"{fileName}:{lineIdx + 1} escape U+{cp:X4}");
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
        }

        private static void ScanUssForForbiddenIcons(string fileName, string raw, List<string> violations)
        {
            string ussNoComments = StripUssComments(raw).Replace("\r\n", "\n");
            string[] lines = ussNoComments.Split('\n');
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
                        violations.Add($"{fileName}:{lineIdx + 1} U+{cp:X4}");
                        break;
                    }
                }
            }
        }

        private static int FindEnclosingOpenBrace(string code, int index)
        {
            int depth = 0;
            for (int i = index - 1; i >= 0; i--)
            {
                char ch = code[i];
                if (ch == '}') depth++;
                else if (ch == '{')
                {
                    if (depth == 0) return i;
                    depth--;
                }
            }

            return -1;
        }

        private static bool HasAddOccCallForRegion(string methodBody, string keywordPattern)
        {
            var callRx = new Regex(@"(?:AddOcc|_occupied\.Add)\s*\(");
            foreach (Match m in callRx.Matches(methodBody))
            {
                int cursor = m.Index;
                for (int level = 0; level < 2; level++)
                {
                    int openBrace = FindEnclosingOpenBrace(methodBody, cursor);
                    if (openBrace <= 0) break;

                    string block = ExtractBalancedBlock(methodBody, openBrace);
                    int headerStart = Math.Max(0, openBrace - 140);
                    string header = methodBody.Substring(headerStart, openBrace - headerStart);
                    if (Regex.IsMatch(header + "\n" + block, keywordPattern))
                        return true;

                    cursor = openBrace;
                }
            }

            return false;
        }

        [Test]
        public void SpaceStarAtlasModalUss_Exists_AndContainsRequiredClassesAndNoUnsupportedFeatures()
        {
            string ussRaw = ReadAssetsFile("Resources", "UI", "SpaceStarAtlasModal.uss");
            string uss = StripUssComments(ussRaw);

            // Balanced braces check (ignoring quoted strings).
            int depth = 0;
            int blockCount = 0;
            bool inDouble = false;
            bool inSingle = false;
            for (int i = 0; i < uss.Length; i++)
            {
                char c = uss[i];
                if (inDouble)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inDouble = false;
                    continue;
                }
                if (inSingle)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inSingle = false;
                    continue;
                }
                if (c == '"') { inDouble = true; continue; }
                if (c == '\'') { inSingle = true; continue; }

                if (c == '{') { depth++; blockCount++; }
                else if (c == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, $"SpaceStarAtlasModal.uss has an unexpected closing brace near index {i}.");
                }
            }
            Assert.AreEqual(0, depth, "SpaceStarAtlasModal.uss must have balanced braces.");
            Assert.Greater(blockCount, 0, "SpaceStarAtlasModal.uss must contain at least one rule block.");

            string[] requiredClasses =
            {
                ".sa-overlay",
                ".sa-panel",
                ".sa-content",
                ".sa-header",
                ".sa-tool-btn",
                ".sa-close-btn",
                ".sa-side",
                ".sa-search",
                ".sa-chip",
                ".sa-details-card",
                ".sa-btn-gold",
                ".sa-btn-dark",
                ".sa-row-btn",
                ".sa-compact"
            };

            foreach (string cls in requiredClasses)
            {
                Assert.IsTrue(
                    Regex.IsMatch(uss, Regex.Escape(cls) + @"(?![a-zA-Z0-9_-])"),
                    $"SpaceStarAtlasModal.uss must define selector '{cls}'.");
            }

            string buttonResetDecl = ExtractUssDeclarationsMatching(
                uss,
                sel => sel.Contains(".sa-overlay") && Regex.IsMatch(sel, @"\bButton\b"));
            Assert.IsFalse(string.IsNullOrWhiteSpace(buttonResetDecl),
                "SpaceStarAtlasModal.uss must include a '.sa-overlay Button' reset rule to override '.pd-root Button'.");
            Assert.IsTrue(HasZeroPaddingReset(buttonResetDecl),
                "'.sa-overlay Button' must reset padding to 0 to defeat '.pd-root Button' padding.");

            string searchDecl = ExtractUssDeclarationsMatching(uss, sel => sel.Contains(".sa-search"));
            Assert.IsFalse(string.IsNullOrWhiteSpace(searchDecl),
                "SpaceStarAtlasModal.uss must include '.sa-search' declarations.");
            Assert.IsTrue(
                Regex.IsMatch(searchDecl, @"\bmin-height\s*:\s*34(?:\.0+)?px\s*;", RegexOptions.IgnoreCase),
                "'.sa-search' rules must set 'min-height: 34px;' to defeat '.pd-root TextField' min-height.");

            var unsupportedChecks = new (string Label, string Pattern)[]
            {
                ("clamp(", @"\bclamp\s*\("),
                ("calc(", @"\bcalc\s*\("),
                ("var(", @"\bvar\s*\("),
                ("!important", @"!\s*important\b"),
                ("gap:", @"(?<![a-zA-Z0-9_-])(?:row-|column-)?gap\s*:"),
                ("grid-", @"(?<![a-zA-Z0-9_-])grid-[a-z-]+"),
                ("z-index", @"(?<![a-zA-Z0-9_-])z-index\s*:"),
                ("box-shadow", @"(?<![a-zA-Z0-9_-])box-shadow\s*:"),
                ("vh/vw/rem/em units", @"(?<![a-zA-Z0-9_-])(?:\d+(?:\.\d+)?|\.\d+)\s*(?:vh|vw|rem|em)\b")
            };

            foreach (var (label, pattern) in unsupportedChecks)
            {
                Assert.IsFalse(
                    Regex.IsMatch(uss, pattern, RegexOptions.IgnoreCase),
                    $"SpaceStarAtlasModal.uss must not use unsupported USS feature '{label}'.");
            }
        }

        [Test]
        public void ExpandedStarMap_UsesSlimResponsivePanel_WithoutThickOuterFrameInsets()
        {
            string hud = StripCSharpComments(
                ReadAssetsFile("Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.cs"));

            Assert.IsTrue(
                Regex.IsMatch(hud, @"Resources\s*\.\s*Load\s*<\s*StyleSheet\s*>\s*\(\s*""UI/SpaceStarAtlasModal""\s*\)"),
                "SpaceFlightHudOverlay.cs must load stylesheet \"UI/SpaceStarAtlasModal\".");

            var maxWidths = ExtractStyleFloatValues(hud, "_expandedMapPanel.style.maxWidth");
            Assert.IsNotEmpty(maxWidths, "_expandedMapPanel must assign a numeric style.maxWidth.");
            Assert.GreaterOrEqual(maxWidths[maxWidths.Count - 1], 1900f,
                "_expandedMapPanel.style.maxWidth must be >= 1900 for wide/21:9 displays.");

            string buildBody = ExtractMethodBody(hud, "BuildExpandedStarMap");
            Assert.IsFalse(string.IsNullOrWhiteSpace(buildBody),
                "Could not locate BuildExpandedStarMap() body in SpaceFlightHudOverlay.cs.");

            Assert.IsFalse(
                Regex.IsMatch(buildBody, @"contentHost\s*\.\s*style\s*\.\s*(?:left|right|top|bottom)\s*=\s*[^;]*Length\s*\.\s*Percent\s*\(\s*(?:14\.8|9\.4|5\.4)\s*f?\s*\)"),
                "contentHost must not use thick legacy Length.Percent(14.8 / 9.4 / 5.4) outer frame insets.");
            Assert.IsFalse(
                Regex.IsMatch(buildBody, @"sideFooter\s*\.\s*style\s*\.\s*paddingRight\s*=\s*[^;]*\b54(?:\.0+)?f?\b"),
                "sideFooter must not set legacy paddingRight = 54.");

            string responsiveBody = ExtractMethodBody(hud, "ApplyExpandedModalResponsiveLayout");
            Assert.IsFalse(string.IsNullOrWhiteSpace(responsiveBody),
                "SpaceFlightHudOverlay.cs must define ApplyExpandedModalResponsiveLayout().");
            Assert.IsTrue(
                Regex.IsMatch(responsiveBody, @"""sa-compact"""),
                "ApplyExpandedModalResponsiveLayout() must toggle the \"sa-compact\" class.");
            Assert.IsTrue(
                Regex.Matches(hud, @"\bApplyExpandedModalResponsiveLayout\s*\(").Count >= 2,
                "ApplyExpandedModalResponsiveLayout() must be invoked from layout/open hooks.");
        }

        [Test]
        public void ExpandedStarMapButtons_EnforceMiddleCenterNoWrapEllipsis_AndLocalizedWarpLabel()
        {
            string hud = StripCSharpComments(
                ReadAssetsFile("Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.cs"));
            string starAtlas = StripCSharpComments(
                ReadAssetsFile("Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.StarAtlas.cs"));

            AssertButtonContract(hud, "_expandedWarpBtn");
            AssertButtonContract(hud, "_expandedAutopilotBtn");
            AssertButtonContract(starAtlas, "_atlasTravelBtn", "ApplyCosmicButtonArt");

            Assert.IsTrue(
                Regex.IsMatch(hud, @"LocalizationCatalog\s*\.\s*T\s*\(\s*""\[TAB\]\s*DOBRA""\s*,\s*""\[TAB\]\s*WARP""\s*\)"),
                "SpaceFlightHudOverlay.cs must localize the expanded warp button via LocalizationCatalog.T(\"[TAB] DOBRA\", \"[TAB] WARP\").");
        }

        [Test]
        public void StarAtlasSidebar_EnforcesCleanSearchChipsDetailsAnd2LineRows()
        {
            string starAtlas = StripCSharpComments(
                ReadAssetsFile("Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.StarAtlas.cs"));

            string[] requiredClasses =
            {
                "sa-search",
                "sa-chip",
                "sa-details-card",
                "sa-btn-gold",
                "sa-row-btn"
            };
            foreach (string cls in requiredClasses)
            {
                Assert.IsTrue(
                    HasClassListAssignment(starAtlas, cls),
                    $"SpaceFlightHudOverlay.StarAtlas.cs must apply USS class '{cls}'.");
            }

            Assert.IsTrue(
                Regex.IsMatch(starAtlas, @"_atlasDetailsBadge\s*\.\s*style\s*\.\s*width\s*=\s*(?:UnityEngine\.UIElements\.)?StyleKeyword\.Auto\s*;"),
                "_atlasDetailsBadge must use StyleKeyword.Auto for width.");

            string badgeBody = ExtractMethodBody(starAtlas, "AtlasBadge");
            Assert.IsFalse(string.IsNullOrWhiteSpace(badgeBody), "Could not locate AtlasBadge() body.");
            Assert.IsTrue(
                Regex.IsMatch(badgeBody, @"\.\s*style\s*\.\s*width\s*=\s*(?:UnityEngine\.UIElements\.)?StyleKeyword\.Auto\s*;"),
                "AtlasBadge() must use StyleKeyword.Auto for badge width.");

            string distBody = ExtractMethodBody(starAtlas, "AtlasDistLabel");
            Assert.IsFalse(string.IsNullOrWhiteSpace(distBody), "Could not locate AtlasDistLabel() body.");
            Assert.IsTrue(
                Regex.IsMatch(distBody, @"\.\s*style\s*\.\s*whiteSpace\s*=\s*(?:UnityEngine\.UIElements\.)?WhiteSpace\.NoWrap\s*;"),
                "AtlasDistLabel() must set WhiteSpace.NoWrap.");
            Assert.IsTrue(
                Regex.IsMatch(distBody, @"\.\s*style\s*\.\s*textOverflow\s*=\s*(?:UnityEngine\.UIElements\.)?TextOverflow\.Ellipsis\s*;"),
                "AtlasDistLabel() must set TextOverflow.Ellipsis.");

            // Singular/plural checks for hostiles (PT/EN) and ships (PT/EN).
            Assert.IsTrue(
                Regex.IsMatch(starAtlas, @"\bhostil\b", RegexOptions.IgnoreCase)
                && Regex.IsMatch(starAtlas, @"\bhostis\b", RegexOptions.IgnoreCase),
                "SpaceFlightHudOverlay.StarAtlas.cs must handle Portuguese singular/plural ('hostil' / 'hostis').");
            Assert.IsTrue(
                Regex.IsMatch(starAtlas, @"\bhostile\b", RegexOptions.IgnoreCase)
                && Regex.IsMatch(starAtlas, @"\bhostiles\b", RegexOptions.IgnoreCase),
                "SpaceFlightHudOverlay.StarAtlas.cs must handle English singular/plural ('hostile' / 'hostiles').");
            Assert.IsTrue(
                Regex.IsMatch(starAtlas, @"\bnave\b", RegexOptions.IgnoreCase)
                && Regex.IsMatch(starAtlas, @"\bnaves\b", RegexOptions.IgnoreCase),
                "SpaceFlightHudOverlay.StarAtlas.cs must handle Portuguese singular/plural ('nave' / 'naves').");
            Assert.IsTrue(
                Regex.IsMatch(starAtlas, @"\bship\b", RegexOptions.IgnoreCase)
                && Regex.IsMatch(starAtlas, @"\bships\b", RegexOptions.IgnoreCase),
                "SpaceFlightHudOverlay.StarAtlas.cs must handle English singular/plural ('ship' / 'ships').");

            Assert.IsTrue(
                Regex.IsMatch(starAtlas, @"(?:==\s*1|!=\s*1|>\s*1)[\s\S]{0,120}\b(?:hostil|hostile)\b", RegexOptions.IgnoreCase)
                && Regex.IsMatch(starAtlas, @"(?:==\s*1|!=\s*1|>\s*1)[\s\S]{0,120}\b(?:nave|ship)\b", RegexOptions.IgnoreCase),
                "SpaceFlightHudOverlay.StarAtlas.cs must branch on count (== 1 / != 1 / > 1) for singular vs plural hostiles and ships.");

            Assert.IsFalse(
                Regex.IsMatch(starAtlas, @"en\s*\?\s*\$""<color=#FF7A82>\{enemies\}\s+ships\s+in\s+orbit</color>""", RegexOptions.IgnoreCase)
                || Regex.IsMatch(starAtlas, @"en\s*\?\s*\$""\{n\}\s+hostile""\s*:\s*\$""\{n\}\s+hostis"""),
                "SpaceFlightHudOverlay.StarAtlas.cs must not keep unconditional plural/singular strings for hostiles or ships.");

            string applyArtBody = ExtractMethodBody(starAtlas, "ApplyCosmicButtonArt");
            Assert.IsFalse(string.IsNullOrWhiteSpace(applyArtBody), "Could not locate ApplyCosmicButtonArt() body.");
            Assert.IsFalse(
                Regex.IsMatch(applyArtBody, @"\bStretchToFill\b"),
                "ApplyCosmicButtonArt() must not use StretchToFill.");
        }

        [Test]
        public void StarMapCanvas_UsesSleekLegendTooltipAndVisibleHubLabels()
        {
            string canvas = StripCSharpComments(
                ReadAssetsFile("Scripts", "Presentation", "UI", "SpaceUniverseStarMapView.cs"));

            string legendBody = ExtractMethodBody(canvas, "BuildLegend");
            Assert.IsFalse(string.IsNullOrWhiteSpace(legendBody), "Could not locate BuildLegend() body.");
            Assert.IsTrue(
                Regex.IsMatch(legendBody, @"\.\s*style\s*\.\s*left\s*=\s*16(?:\.0+)?f?\s*;"),
                "BuildLegend() must place StarMapLegend at left = 16.");
            Assert.IsFalse(
                Regex.IsMatch(legendBody, @"\.\s*style\s*\.\s*left\s*=\s*54(?:\.0+)?f?\s*;"),
                "BuildLegend() must not keep legacy left = 54 inset.");

            string legendRowBody = ExtractMethodBody(canvas, "LegendRow");
            Assert.IsTrue(
                Regex.IsMatch(legendBody + "\n" + legendRowBody, @"\.\s*style\s*\.\s*flexWrap\s*=\s*(?:UnityEngine\.UIElements\.)?Wrap\.Wrap\s*;"),
                "StarMapLegend rows must enable Wrap.Wrap so items wrap on narrow viewports.");

            string tooltipBody = ExtractMethodBody(canvas, "RefreshTooltip");
            Assert.IsFalse(string.IsNullOrWhiteSpace(tooltipBody), "Could not locate RefreshTooltip() body.");
            Assert.IsTrue(
                Regex.IsMatch(tooltipBody, @"\btipW\s*=\s*IsExpanded\s*\?\s*340(?:\.0+)?f?\s*:\s*256(?:\.0+)?f?\s*;"),
                "RefreshTooltip() must update tipW to 340f (expanded) / 256f (compact).");

            string prioBody = ExtractMethodBody(canvas, "LabelPriority");
            Assert.IsFalse(string.IsNullOrWhiteSpace(prioBody), "Could not locate LabelPriority() body.");
            Match hubCaseMatch = Regex.Match(
                prioBody,
                @"case\s+KindHub\s*:[\s\S]*?IsExpanded\s*&&\s*upx\s*>\s*(\d+(?:\.\d+)?)\s*f?",
                RegexOptions.Singleline);
            Assert.IsTrue(hubCaseMatch.Success, "Could not locate expanded KindHub visibility gate in LabelPriority().");
            float hubGate = float.Parse(hubCaseMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.Greater(hubGate, 0f, "KindHub visibility gate must be > 0.");
            Assert.LessOrEqual(hubGate, 56f, $"KindHub visibility gate must be <= 56f (found {hubGate}f).");

            string labelsBody = ExtractMethodBody(canvas, "RefreshLabels");
            Assert.IsFalse(string.IsNullOrWhiteSpace(labelsBody), "Could not locate RefreshLabels() body.");
            Assert.IsTrue(
                HasAddOccCallForRegion(labelsBody, @"(?:GetCountLabel|_countLabels|m\.Enemies|countLbl)"),
                "RefreshLabels() must register _countLabels bounding rects via AddOcc / _occupied.Add.");
            Assert.IsTrue(
                HasAddOccCallForRegion(labelsBody, @"(?:_secretRingCaption|_hiddenSecrets|SecretRing)"),
                "RefreshLabels() must register _secretRingCaption bounding rect via AddOcc / _occupied.Add.");
        }

        [Test]
        public void StarAtlasFiles_ContainZeroForbiddenUnicodeIconGlyphs()
        {
            var violations = new List<string>();

            string ussRaw = ReadAssetsFile("Resources", "UI", "SpaceStarAtlasModal.uss");
            ScanUssForForbiddenIcons("SpaceStarAtlasModal.uss", ussRaw, violations);

            string starAtlasRaw = ReadAssetsFile("Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.StarAtlas.cs");
            ScanCSharpForForbiddenIcons("SpaceFlightHudOverlay.StarAtlas.cs", starAtlasRaw, violations);

            string starMapRaw = ReadAssetsFile("Scripts", "Presentation", "UI", "SpaceUniverseStarMapView.cs");
            ScanCSharpForForbiddenIcons("SpaceUniverseStarMapView.cs", starMapRaw, violations);

            Assert.IsEmpty(
                violations,
                "Forbidden Unicode icon/emoji glyphs found in Star Atlas files (use transparent PNG icons instead):\n"
                + string.Join("\n", violations));
        }
    }
}
