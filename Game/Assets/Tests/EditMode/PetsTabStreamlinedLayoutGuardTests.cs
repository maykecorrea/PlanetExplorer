using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guard tests for the streamlined PETS tab layout in
    /// SplitCharacterModalPanel.PetsTab.cs:
    /// - Removes redundant top headers and inlines status chips into the filter bar;
    /// - Expands the 3D pet stage, rebalances the left/right split, and pins stage + identity
    ///   above a side-by-side details dashboard;
    /// - Enforces visual hygiene (pure LF, trailing newline, zero Truncate, zero forbidden glyphs,
    ///   neutral obsidian palette).
    /// Zero engine, editor, backend, or runtime test-context dependencies.
    /// </summary>
    public sealed class PetsTabStreamlinedLayoutGuardTests
    {
        private const string PetsTabRelativePath = "Scripts/Presentation/UI/SplitCharacterModalPanel.PetsTab.cs";

        private static readonly Regex FlexGrowLeftRegex = new Regex(
            @"\bleftCol\s*\.\s*style\s*\.\s*flexGrow\s*=\s*([0-9]*\.?[0-9]+)\s*f?\s*;",
            RegexOptions.Compiled);

        private static readonly Regex FlexGrowRightRegex = new Regex(
            @"\brightCol\s*\.\s*style\s*\.\s*flexGrow\s*=\s*([0-9]*\.?[0-9]+)\s*f?\s*;",
            RegexOptions.Compiled);

        private static readonly Regex StageMinHeightRegex = new Regex(
            @"\bstage\s*\.\s*style\s*\.\s*minHeight\s*=\s*(?:new\s+StyleLength\s*\(\s*)?([0-9]*\.?[0-9]+)\s*f?\s*\)?\s*;",
            RegexOptions.Compiled);

        private static readonly Regex StageFixedHeightRegex = new Regex(
            @"\bstage\s*\.\s*style\s*\.\s*height\s*=\s*(?:new\s+StyleLength\s*\(\s*)?([0-9]*\.?[0-9]+)\s*f?\s*\)?\s*;",
            RegexOptions.Compiled);

        private static readonly Regex InitialZoomRegex = new Regex(
            @"\bInitialZoomMultiplier\s*=\s*([0-9]*\.?[0-9]+)\s*f?\s*;",
            RegexOptions.Compiled);

        private static readonly Regex DirectStageAddRegex = new Regex(
            @"\b_petsTabInspectorHost\s*\.\s*Add\s*\(\s*BuildPetInspectorStage\s*\(",
            RegexOptions.Compiled);

        private static readonly Regex DirectIdentityAddRegex = new Regex(
            @"\b_petsTabInspectorHost\s*\.\s*Add\s*\(\s*BuildPetInspectorIdentityBar\s*\(",
            RegexOptions.Compiled);

        private static readonly Regex ColorLiteralRegex = new Regex(
            @"new\s+Color\s*\(\s*([0-9]*\.?[0-9]+)f?\s*,\s*([0-9]*\.?[0-9]+)f?\s*,\s*([0-9]*\.?[0-9]+)f?(?:\s*,\s*[0-9]*\.?[0-9]+f?)?\s*\)",
            RegexOptions.Compiled);

        private static string ResolvePetsTabPath()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return Path.Combine(candidate, PetsTabRelativePath.Replace('/', Path.DirectorySeparatorChar));

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return Path.Combine(direct, PetsTabRelativePath.Replace('/', Path.DirectorySeparatorChar));

                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            return Path.Combine(
                Directory.GetCurrentDirectory(),
                "Game",
                "Assets",
                PetsTabRelativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static byte[] ReadPetsTabBytes(out string path)
        {
            path = ResolvePetsTabPath();
            Assert.IsTrue(File.Exists(path), $"Missing target file: {path}");
            return File.ReadAllBytes(path);
        }

        private static string ReadPetsTabCodeStripped(out string path)
        {
            byte[] bytes = ReadPetsTabBytes(out path);
            string raw = Encoding.UTF8.GetString(bytes);
            return StripCSharpComments(raw);
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int n = source.Length;

            while (i < n)
            {
                char c = source[i];
                char next = i + 1 < n ? source[i + 1] : '\0';

                // Single-line comment
                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < n && source[i] != '\n') i++;
                    continue;
                }

                // Multi-line comment (preserve newlines for accurate line numbering)
                if (c == '/' && next == '*')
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

                // Char literal
                if (c == '\'')
                {
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char ch = source[i];
                        sb.Append(ch);
                        i++;
                        if (ch == '\\' && i < n)
                        {
                            sb.Append(source[i]);
                            i++;
                            continue;
                        }
                        if (ch == '\'') break;
                    }
                    continue;
                }

                // String literal (normal, interpolated, verbatim, or interpolated verbatim)
                if (c == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                            || (source[i - 2] == '$' && source[i - 1] == '@')));

                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char ch = source[i];
                        sb.Append(ch);
                        if (isVerbatim)
                        {
                            if (ch == '"')
                            {
                                if (i + 1 < n && source[i + 1] == '"')
                                {
                                    sb.Append('"');
                                    i += 2;
                                    continue;
                                }
                                i++;
                                break;
                            }
                        }
                        else
                        {
                            if (ch == '\\' && i + 1 < n)
                            {
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }
                            if (ch == '"')
                            {
                                i++;
                                break;
                            }
                        }
                        i++;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        private static string ExtractMethodBody(string code, string methodName)
        {
            var declRx = new Regex(
                @"(?:private|public|protected|internal)\s+(?:static\s+)?[A-Za-z0-9_<>,.\[\]\s]+\s+"
                + Regex.Escape(methodName)
                + @"\s*\(",
                RegexOptions.Compiled);

            Match match = declRx.Match(code);
            Assert.IsTrue(match.Success, $"Could not find method declaration for '{methodName}' in SplitCharacterModalPanel.PetsTab.cs.");

            int i = match.Index + match.Length;
            int parenDepth = 1;
            int n = code.Length;
            while (i < n && parenDepth > 0)
            {
                char c = code[i];
                if (c == '\'' || c == '"')
                {
                    i = SkipLiteral(code, i);
                    continue;
                }
                if (c == '(') parenDepth++;
                else if (c == ')') parenDepth--;
                i++;
            }

            int openBrace = -1;
            while (i < n)
            {
                char c = code[i];
                if (c == '{')
                {
                    openBrace = i;
                    break;
                }
                if (c == ';')
                {
                    Assert.Fail($"Method '{methodName}' has no block body.");
                }
                i++;
            }

            Assert.GreaterOrEqual(openBrace, 0, $"Could not find opening '{{' for method '{methodName}'.");

            int braceDepth = 1;
            i = openBrace + 1;
            while (i < n && braceDepth > 0)
            {
                char c = code[i];
                if (c == '\'' || c == '"')
                {
                    i = SkipLiteral(code, i);
                    continue;
                }
                if (c == '{') braceDepth++;
                else if (c == '}') braceDepth--;
                i++;
            }

            Assert.AreEqual(0, braceDepth, $"Unbalanced braces while extracting method '{methodName}'.");
            return code.Substring(openBrace, i - openBrace);
        }

        private static int SkipLiteral(string code, int startIndex)
        {
            int n = code.Length;
            char delim = code[startIndex];
            if (delim == '\'')
            {
                int i = startIndex + 1;
                while (i < n)
                {
                    if (code[i] == '\\' && i + 1 < n) { i += 2; continue; }
                    if (code[i] == '\'') return i + 1;
                    i++;
                }
                return n;
            }

            bool isVerbatim = (startIndex >= 1 && code[startIndex - 1] == '@')
                || (startIndex >= 2 && ((code[startIndex - 2] == '@' && code[startIndex - 1] == '$')
                    || (code[startIndex - 2] == '$' && code[startIndex - 1] == '@')));

            int j = startIndex + 1;
            while (j < n)
            {
                if (isVerbatim)
                {
                    if (code[j] == '"')
                    {
                        if (j + 1 < n && code[j + 1] == '"') { j += 2; continue; }
                        return j + 1;
                    }
                }
                else
                {
                    if (code[j] == '\\' && j + 1 < n) { j += 2; continue; }
                    if (code[j] == '"') return j + 1;
                }
                j++;
            }
            return n;
        }

        // Exact allowlist matching ExclusivePetsTabAndZeroWeightTests:
        // allows ✓ (U+2713), ✕ (U+2715), ✦ (U+2726), ★ (U+2605).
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

        private static void AssertNoForbiddenGlyphsInStringLiterals(string contextName, string commentStrippedCode)
        {
            int line = 1;
            int i = 0;
            int n = commentStrippedCode.Length;

            while (i < n)
            {
                char c = commentStrippedCode[i];
                if (c == '\n')
                {
                    line++;
                    i++;
                    continue;
                }

                if (c == '\'')
                {
                    int end = SkipLiteral(commentStrippedCode, i);
                    for (int k = i; k < end; k++)
                    {
                        if (commentStrippedCode[k] == '\n') line++;
                    }
                    i = end;
                    continue;
                }

                if (c == '"')
                {
                    int literalStartLine = line;
                    int end = SkipLiteral(commentStrippedCode, i);
                    int bodyStart = i + 1;
                    int bodyLen = Math.Max(0, end - bodyStart - 1);
                    string body = bodyLen > 0 ? commentStrippedCode.Substring(bodyStart, bodyLen) : string.Empty;

                    for (int k = 0; k < body.Length; k++)
                    {
                        if (body[k] == '\n') line++;
                        int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                            ? char.ConvertToUtf32(body, k++)
                            : body[k];
                        Assert.IsFalse(
                            IsForbiddenIconCodePoint(cp),
                            $"{contextName}:{literalStartLine} contains forbidden Unicode icon glyph U+{cp:X4}.");
                    }

                    i = end;
                    continue;
                }

                i++;
            }
        }

        [Test]
        public void PetsTab_RemovesRedundantTopHeaders_AndInlinesStatusChipsInFilterBar()
        {
            string code = ReadPetsTabCodeStripped(out _);

            string buildViewBody = ExtractMethodBody(code, "BuildPetsTabView");
            Assert.IsFalse(
                Regex.IsMatch(buildViewBody, @"\bBuildInventoryCompartmentAndFilterRibbon\s*\("),
                "BuildPetsTabView must NOT call BuildInventoryCompartmentAndFilterRibbon(.");
            Assert.IsFalse(
                Regex.IsMatch(buildViewBody, @"\bBuildPetsHeaderStrip\s*\("),
                "BuildPetsTabView must NOT call BuildPetsHeaderStrip(.");

            Assert.IsFalse(
                Regex.IsMatch(code, @"\bBuildPetsHeaderStrip\s*\("),
                "Dead BuildPetsHeaderStrip( method must be removed from SplitCharacterModalPanel.PetsTab.cs.");

            string filterBarBody = ExtractMethodBody(code, "BuildPetsFilterBar");
            StringAssert.Contains(
                "pets_tab_owned_badge",
                filterBarBody,
                "BuildPetsFilterBar must inline 'pets_tab_owned_badge'.");
            StringAssert.Contains(
                "pets_tab_zero_cost_badge",
                filterBarBody,
                "BuildPetsFilterBar must inline 'pets_tab_zero_cost_badge'.");
            StringAssert.Contains(
                "pets_tab_active_hero_chip",
                filterBarBody,
                "BuildPetsFilterBar must inline 'pets_tab_active_hero_chip'.");
        }

        [Test]
        public void PetsTab_Expands3DPetStage_RebalancesSplit_AndUsesSideBySideDetailsDashboard()
        {
            string code = ReadPetsTabCodeStripped(out _);

            // Split rebalance in BuildPetsTabView
            string buildViewBody = ExtractMethodBody(code, "BuildPetsTabView");
            Match leftMatch = FlexGrowLeftRegex.Match(buildViewBody);
            Match rightMatch = FlexGrowRightRegex.Match(buildViewBody);
            Assert.IsTrue(leftMatch.Success, "BuildPetsTabView must assign leftCol.style.flexGrow.");
            Assert.IsTrue(rightMatch.Success, "BuildPetsTabView must assign rightCol.style.flexGrow.");

            float leftGrow = float.Parse(leftMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            float rightGrow = float.Parse(rightMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.Less(leftGrow, rightGrow, $"Expected leftCol.flexGrow ({leftGrow}) < rightCol.flexGrow ({rightGrow}).");
            Assert.GreaterOrEqual(rightGrow, 50f, $"Expected rightCol.flexGrow ({rightGrow}) >= 50f.");

            // Expanded 3D pet stage in BuildPetInspectorStage
            string stageBody = ExtractMethodBody(code, "BuildPetInspectorStage");
            Match minHeightMatch = StageMinHeightRegex.Match(stageBody);
            Assert.IsTrue(minHeightMatch.Success, "BuildPetInspectorStage must define stage.style.minHeight.");
            float stageMinHeight = float.Parse(minHeightMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.GreaterOrEqual(stageMinHeight, 260f, $"Expected stage.style.minHeight ({stageMinHeight}) >= 260f.");

            Match zoomMatch = InitialZoomRegex.Match(stageBody);
            Assert.IsTrue(zoomMatch.Success, "BuildPetInspectorStage must assign InitialZoomMultiplier.");
            float initialZoom = float.Parse(zoomMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.LessOrEqual(initialZoom, 0.82f, $"Expected InitialZoomMultiplier ({initialZoom}) <= 0.82f.");

            foreach (Match fixedHeightMatch in StageFixedHeightRegex.Matches(stageBody))
            {
                float fixedHeight = float.Parse(fixedHeightMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                Assert.Greater(
                    fixedHeight,
                    220f,
                    $"BuildPetInspectorStage must NOT set a fixed stage.style.height <= 220f (found {fixedHeight}f).");
            }

            // Pinned stage + identity bar above scroll, and side-by-side details dashboard in RebuildPetsInspector
            string inspectorBody = ExtractMethodBody(code, "RebuildPetsInspector");
            Match stageAddMatch = DirectStageAddRegex.Match(inspectorBody);
            Match identityAddMatch = DirectIdentityAddRegex.Match(inspectorBody);
            int scrollIdx = inspectorBody.IndexOf("pets_tab_inspector_scroll", StringComparison.Ordinal);

            Assert.IsTrue(
                stageAddMatch.Success,
                "RebuildPetsInspector must call _petsTabInspectorHost.Add(BuildPetInspectorStage(...)) directly.");
            Assert.IsTrue(
                identityAddMatch.Success,
                "RebuildPetsInspector must call _petsTabInspectorHost.Add(BuildPetInspectorIdentityBar(...)) directly.");
            Assert.GreaterOrEqual(
                scrollIdx,
                0,
                "RebuildPetsInspector must create 'pets_tab_inspector_scroll'.");
            Assert.Less(
                stageAddMatch.Index,
                scrollIdx,
                "BuildPetInspectorStage must be added directly to _petsTabInspectorHost BEFORE creating 'pets_tab_inspector_scroll'.");
            Assert.Less(
                identityAddMatch.Index,
                scrollIdx,
                "BuildPetInspectorIdentityBar must be added directly to _petsTabInspectorHost BEFORE creating 'pets_tab_inspector_scroll'.");

            StringAssert.Contains(
                "pets_inspector_details_columns",
                inspectorBody,
                "RebuildPetsInspector must create 'pets_inspector_details_columns'.");
            StringAssert.Contains(
                "pets_inspector_stats_col",
                inspectorBody,
                "RebuildPetsInspector must create 'pets_inspector_stats_col'.");
            StringAssert.Contains(
                "pets_inspector_traits_col",
                inspectorBody,
                "RebuildPetsInspector must create 'pets_inspector_traits_col'.");
        }

        [Test]
        public void PetsTab_VisualHygiene_PureLf_ZeroTruncate_ZeroForbiddenGlyphs_NeutralObsidian()
        {
            byte[] rawBytes = ReadPetsTabBytes(out _);
            Assert.Greater(rawBytes.Length, 0, "SplitCharacterModalPanel.PetsTab.cs must not be empty.");

            int crCount = 0;
            for (int i = 0; i < rawBytes.Length; i++)
            {
                if (rawBytes[i] == (byte)'\r') crCount++;
            }
            Assert.AreEqual(0, crCount, $"SplitCharacterModalPanel.PetsTab.cs must use pure LF (found {crCount} CR bytes).");
            Assert.AreEqual((byte)'\n', rawBytes[rawBytes.Length - 1], "SplitCharacterModalPanel.PetsTab.cs must end with a trailing LF.");

            string code = StripCSharpComments(Encoding.UTF8.GetString(rawBytes));

            Assert.IsFalse(
                code.Contains("HorizontalWrapMode.Truncate"),
                "SplitCharacterModalPanel.PetsTab.cs must have zero HorizontalWrapMode.Truncate occurrences.");

            AssertNoForbiddenGlyphsInStringLiterals("SplitCharacterModalPanel.PetsTab.cs", code);

            string[] codeLines = code.Split('\n');
            for (int lineIdx = 0; lineIdx < codeLines.Length; lineIdx++)
            {
                foreach (Match m in ColorLiteralRegex.Matches(codeLines[lineIdx]))
                {
                    float r = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    float g = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    float b = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    if (r < 0.2f && g < 0.2f && b < 0.2f)
                    {
                        Assert.LessOrEqual(
                            b - r,
                            0.0101f,
                            $"SplitCharacterModalPanel.PetsTab.cs:{lineIdx + 1} has dark blue-cast Color({r}, {g}, {b}).");
                    }
                }
            }
        }
    }
}
