using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class HangarShipSelectRosterWidthTests
    {
        private const string ViewRelativePath = "Scripts/Presentation/UI/HangarShipSelectModalView.cs";
        private const string UssRelativePath = "Resources/UI/HangarShipSelectModal.uss";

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

            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static string ReadAssetFile(string relativePath)
        {
            string assetsRoot = ResolveAssetsRoot();
            string path = Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(path), $"Arquivo ausente: {path}");
            return File.ReadAllText(path);
        }

        private static string StripUssCommentsPreservingLines(string rawUss)
        {
            return Regex.Replace(
                rawUss,
                @"/\*[\s\S]*?\*/",
                match => new string('\n', match.Value.Split('\n').Length - 1));
        }

        private static string ExtractSelectorDeclarations(string ussNoComments, string classSelector)
        {
            var sb = new StringBuilder();
            var blockRegex = new Regex(@"([^{}]+)\{([^{}]*)\}");
            var partRegex = new Regex(
                @"(?:^|\s)[A-Za-z0-9_-]*" + Regex.Escape(classSelector) + @"$",
                RegexOptions.CultureInvariant);

            foreach (Match m in blockRegex.Matches(ussNoComments))
            {
                string[] parts = m.Groups[1].Value.Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    string trimmed = parts[i].Trim();
                    if (string.Equals(trimmed, classSelector, StringComparison.Ordinal) || partRegex.IsMatch(trimmed))
                    {
                        sb.Append(m.Groups[2].Value);
                        sb.Append('\n');
                        break;
                    }
                }
            }

            return sb.ToString();
        }

        private static bool TryGetLastPropertyValue(string declarations, string propertyName, out string value)
        {
            string pattern = @"(?<![A-Za-z0-9_-])" + Regex.Escape(propertyName) + @"\s*:\s*([^;]+?)\s*;";
            var matches = Regex.Matches(declarations, pattern, RegexOptions.IgnoreCase);
            if (matches.Count == 0)
            {
                value = string.Empty;
                return false;
            }

            value = matches[matches.Count - 1].Groups[1].Value.Trim();
            return true;
        }

        private static bool TryParseLengthPx(string rawValue, bool allowUnitlessZero, out float value)
        {
            value = 0f;
            var m = Regex.Match(rawValue.Trim(), @"^(-?\d+(?:\.\d+)?)\s*(px)?$", RegexOptions.IgnoreCase);
            if (!m.Success)
                return false;

            if (!float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return false;

            bool hasPx = m.Groups[2].Success;
            return hasPx || (allowUnitlessZero && Math.Abs(value) < 0.0001f);
        }

        private static void AssertUssSelectorHasProperty(
            string ussNoComments,
            string selector,
            string propertyName,
            string expectedValue)
        {
            string decl = ExtractSelectorDeclarations(ussNoComments, selector);
            Assert.IsFalse(string.IsNullOrWhiteSpace(decl),
                $"HangarShipSelectModal.uss: seletor '{selector}' nao encontrado.");

            Assert.IsTrue(TryGetLastPropertyValue(decl, propertyName, out string actual),
                $"HangarShipSelectModal.uss: seletor '{selector}' deve definir '{propertyName}: {expectedValue};'.");

            Assert.IsTrue(string.Equals(actual, expectedValue, StringComparison.OrdinalIgnoreCase),
                $"HangarShipSelectModal.uss: seletor '{selector}' define '{propertyName}: {actual};' (esperado: '{expectedValue}').");
        }

        private static void ScanCSharpSource(
            string source,
            out string codeWithoutCommentsOrStrings,
            out List<(int line, string body, bool isVerbatim)> stringLiterals)
        {
            var code = new StringBuilder(source.Length);
            stringLiterals = new List<(int line, string body, bool isVerbatim)>();
            int line = 1;
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (ch == '/' && next == '/')
                {
                    code.Append("  ");
                    i += 2;
                    while (i < len && source[i] != '\n')
                    {
                        code.Append(' ');
                        i++;
                    }
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    code.Append("  ");
                    i += 2;
                    while (i < len)
                    {
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            code.Append("  ");
                            i += 2;
                            break;
                        }
                        if (source[i] == '\n')
                        {
                            code.Append('\n');
                            line++;
                        }
                        else
                        {
                            code.Append(' ');
                        }
                        i++;
                    }
                    continue;
                }

                if (ch == '\'')
                {
                    code.Append("''");
                    i++;
                    while (i < len)
                    {
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            if (source[i + 1] == '\n') line++;
                            i += 2;
                            continue;
                        }
                        if (source[i] == '\n') line++;
                        if (source[i] == '\'')
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$') || (source[i - 2] == '$' && source[i - 1] == '@')));
                    int startLine = line;
                    var body = new StringBuilder();
                    code.Append("\"\"");
                    i++;

                    while (i < len)
                    {
                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                body.Append("\"\"");
                                i += 2;
                                continue;
                            }
                            if (source[i] == '"')
                            {
                                i++;
                                break;
                            }
                            if (source[i] == '\n')
                            {
                                code.Append('\n');
                                line++;
                            }
                            body.Append(source[i]);
                            i++;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                body.Append(source[i]);
                                body.Append(source[i + 1]);
                                if (source[i + 1] == '\n')
                                {
                                    code.Append('\n');
                                    line++;
                                }
                                i += 2;
                                continue;
                            }
                            if (source[i] == '"')
                            {
                                i++;
                                break;
                            }
                            if (source[i] == '\n')
                            {
                                code.Append('\n');
                                line++;
                            }
                            body.Append(source[i]);
                            i++;
                        }
                    }

                    stringLiterals.Add((startLine, body.ToString(), isVerbatim));
                    continue;
                }

                if (ch == '\n') line++;
                code.Append(ch);
                i++;
            }

            codeWithoutCommentsOrStrings = code.ToString();
        }

        private static string ExtractTypeBody(string codeWithoutCommentsOrStrings, string typeName)
        {
            var m = Regex.Match(codeWithoutCommentsOrStrings, @"\bclass\s+" + Regex.Escape(typeName) + @"\b");
            if (!m.Success)
                return string.Empty;

            int openIdx = codeWithoutCommentsOrStrings.IndexOf('{', m.Index + m.Length);
            if (openIdx < 0)
                return string.Empty;

            int depth = 0;
            for (int i = openIdx; i < codeWithoutCommentsOrStrings.Length; i++)
            {
                char ch = codeWithoutCommentsOrStrings[i];
                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return codeWithoutCommentsOrStrings.Substring(openIdx, i - openIdx + 1);
                }
            }

            return string.Empty;
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            // Espelha exatamente as regras e excecoes permitidas de NoBrokenUnicodeIconsInUiTests.cs
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true; // mantem U+2605
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true; // mantem U+2713, U+2715, U+2726
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static bool TryFindForbiddenGlyph(string text, bool parseCSharpEscapes, out int codePoint)
        {
            for (int k = 0; k < text.Length; k++)
            {
                if (parseCSharpEscapes && text[k] == '\\' && k + 1 < text.Length)
                {
                    char esc = text[k + 1];
                    if (esc == 'u' && k + 5 < text.Length)
                    {
                        string hex = text.Substring(k + 2, 4);
                        if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int ucp))
                        {
                            if (IsForbiddenIconCodePoint(ucp))
                            {
                                codePoint = ucp;
                                return true;
                            }
                            k += 5;
                            continue;
                        }
                    }
                    else if (esc == 'U' && k + 9 < text.Length)
                    {
                        string hex = text.Substring(k + 2, 8);
                        if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int ucp))
                        {
                            if (IsForbiddenIconCodePoint(ucp))
                            {
                                codePoint = ucp;
                                return true;
                            }
                            k += 9;
                            continue;
                        }
                    }
                    else
                    {
                        k++;
                        continue;
                    }
                }

                int cp = char.IsHighSurrogate(text, k) && k + 1 < text.Length && char.IsLowSurrogate(text, k + 1)
                    ? char.ConvertToUtf32(text, k++)
                    : text[k];
                if (IsForbiddenIconCodePoint(cp))
                {
                    codePoint = cp;
                    return true;
                }
            }

            codePoint = 0;
            return false;
        }

        [Test]
        public void LeftWingAndRightWing_UseWideRosterWidth_AndAlignedBottomMargin()
        {
            string uss = StripUssCommentsPreservingLines(ReadAssetFile(UssRelativePath));

            string leftDecl = ExtractSelectorDeclarations(uss, ".ace-left-wing");
            Assert.IsFalse(string.IsNullOrWhiteSpace(leftDecl),
                "HangarShipSelectModal.uss: seletor '.ace-left-wing' nao encontrado.");
            Assert.IsTrue(TryGetLastPropertyValue(leftDecl, "width", out string leftWidthRaw),
                "HangarShipSelectModal.uss: '.ace-left-wing' deve definir 'width'.");
            Assert.IsTrue(TryParseLengthPx(leftWidthRaw, allowUnitlessZero: false, out float leftWidthPx),
                $"HangarShipSelectModal.uss: '.ace-left-wing' width deve estar em px (encontrado: '{leftWidthRaw}').");
            Assert.GreaterOrEqual(leftWidthPx, 452f,
                $"HangarShipSelectModal.uss: '.ace-left-wing' width deve ser >= 452px (encontrado: {leftWidthPx}px).");

            Assert.IsTrue(TryGetLastPropertyValue(leftDecl, "bottom", out string leftBottomRaw),
                "HangarShipSelectModal.uss: '.ace-left-wing' deve definir 'bottom'.");
            Assert.IsTrue(TryParseLengthPx(leftBottomRaw, allowUnitlessZero: true, out float leftBottomPx),
                $"HangarShipSelectModal.uss: '.ace-left-wing' bottom invalido ('{leftBottomRaw}').");

            string rightDecl = ExtractSelectorDeclarations(uss, ".ace-right-wing");
            Assert.IsFalse(string.IsNullOrWhiteSpace(rightDecl),
                "HangarShipSelectModal.uss: seletor '.ace-right-wing' nao encontrado.");
            Assert.IsTrue(TryGetLastPropertyValue(rightDecl, "bottom", out string rightBottomRaw),
                "HangarShipSelectModal.uss: '.ace-right-wing' deve definir 'bottom'.");
            Assert.IsTrue(TryParseLengthPx(rightBottomRaw, allowUnitlessZero: true, out float rightBottomPx),
                $"HangarShipSelectModal.uss: '.ace-right-wing' bottom invalido ('{rightBottomRaw}').");

            Assert.AreEqual(leftBottomPx, rightBottomPx, 0.001f,
                $"HangarShipSelectModal.uss: '.ace-left-wing' bottom ({leftBottomPx}px) deve alinhar com '.ace-right-wing' bottom ({rightBottomPx}px).");
        }

        [Test]
        public void CallsignBox_FitsLongestCallsign_AndCardLabelsEnforceNoWrapEllipsis()
        {
            string uss = StripUssCommentsPreservingLines(ReadAssetFile(UssRelativePath));

            string callsignBoxDecl = ExtractSelectorDeclarations(uss, ".ace-card-callsign-box");
            Assert.IsFalse(string.IsNullOrWhiteSpace(callsignBoxDecl),
                "HangarShipSelectModal.uss: seletor '.ace-card-callsign-box' nao encontrado.");
            Assert.IsTrue(TryGetLastPropertyValue(callsignBoxDecl, "width", out string csWidthRaw),
                "HangarShipSelectModal.uss: '.ace-card-callsign-box' deve definir 'width'.");
            Assert.IsTrue(TryParseLengthPx(csWidthRaw, allowUnitlessZero: false, out float csWidthPx),
                $"HangarShipSelectModal.uss: '.ace-card-callsign-box' width deve estar em px (encontrado: '{csWidthRaw}').");
            Assert.GreaterOrEqual(csWidthPx, 64f,
                $"HangarShipSelectModal.uss: '.ace-card-callsign-box' width deve ser >= 64px para comportar callsigns como ANU-M3 (encontrado: {csWidthPx}px).");

            string cardBodyDecl = ExtractSelectorDeclarations(uss, ".ace-card-body");
            Assert.IsFalse(string.IsNullOrWhiteSpace(cardBodyDecl),
                "HangarShipSelectModal.uss: seletor '.ace-card-body' nao encontrado.");
            Assert.IsTrue(TryGetLastPropertyValue(cardBodyDecl, "min-width", out string bodyMinWidthRaw),
                "HangarShipSelectModal.uss: '.ace-card-body' deve definir 'min-width: 0;'.");
            Assert.IsTrue(TryParseLengthPx(bodyMinWidthRaw, allowUnitlessZero: true, out float bodyMinWidthPx),
                $"HangarShipSelectModal.uss: '.ace-card-body' min-width invalido ('{bodyMinWidthRaw}').");
            Assert.AreEqual(0f, bodyMinWidthPx, 0.001f,
                $"HangarShipSelectModal.uss: '.ace-card-body' min-width deve ser 0 (encontrado: {bodyMinWidthRaw}).");

            string[] noWrapSelectors =
            {
                ".ace-card-name",
                ".ace-card-role",
                ".ace-card-badge",
                ".ace-filter-chip",
                ".ace-section-meta"
            };
            foreach (string selector in noWrapSelectors)
                AssertUssSelectorHasProperty(uss, selector, "white-space", "nowrap");

            string[] ellipsisSelectors =
            {
                ".ace-card-name",
                ".ace-card-role"
            };
            foreach (string selector in ellipsisSelectors)
            {
                AssertUssSelectorHasProperty(uss, selector, "overflow", "hidden");
                AssertUssSelectorHasProperty(uss, selector, "text-overflow", "ellipsis");
            }
        }

        [Test]
        public void HangarShipSelectView_RemovesCrampedInlineOverrides_AndUpdatesReticleClearance()
        {
            string source = ReadAssetFile(ViewRelativePath);
            ScanCSharpSource(source, out string codeOnly, out _);

            Assert.IsFalse(
                Regex.IsMatch(codeOnly, @"\b[A-Za-z_]\w*\.style\.width\s*=\s*412(?:\.0+)?f?\s*;"),
                "HangarShipSelectModalView.cs nao deve mais sobrescrever inline a largura do painel esquerdo com 412.");
            Assert.IsFalse(
                Regex.IsMatch(codeOnly, @"\b[A-Za-z_]\w*\.style\.width\s*=\s*54(?:\.0+)?f?\s*;"),
                "HangarShipSelectModalView.cs nao deve mais sobrescrever inline a largura de csBox com 54.");
            Assert.IsFalse(
                Regex.IsMatch(codeOnly, @"\b[A-Za-z_]\w*\.style\.whiteSpace\s*=\s*WhiteSpace\.Normal\s*;"),
                "HangarShipSelectModalView.cs nao deve mais forcar inline WhiteSpace.Normal no nome do card.");

            string reticleBody = ExtractTypeBody(codeOnly, "AceTacticalReticleElement");
            Assert.IsFalse(string.IsNullOrWhiteSpace(reticleBody),
                "HangarShipSelectModalView.cs: classe 'AceTacticalReticleElement' nao encontrada.");

            var clearanceMatches = Regex.Matches(reticleBody, @"\br\.width\s*-\s*(\d+(?:\.\d+)?)\s*f?\b");
            Assert.Greater(clearanceMatches.Count, 0,
                "AceTacticalReticleElement deve calcular largura util subtraindo folga lateral de r.width.");

            foreach (Match m in clearanceMatches)
            {
                float subtracted = float.Parse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                Assert.GreaterOrEqual(subtracted, 910f,
                    $"AceTacticalReticleElement deve subtrair >= 910f de r.width para nao invadir as asas laterais (encontrado: {subtracted}f).");
            }
        }

        [Test]
        public void HangarShipSelectFiles_ContainZeroForbiddenUnicodeIconGlyphs()
        {
            var violations = new List<string>();

            string ussNoComments = StripUssCommentsPreservingLines(ReadAssetFile(UssRelativePath));
            string[] ussLines = ussNoComments.Split('\n');
            for (int i = 0; i < ussLines.Length; i++)
            {
                if (TryFindForbiddenGlyph(ussLines[i], parseCSharpEscapes: false, out int cp))
                    violations.Add($"HangarShipSelectModal.uss:{i + 1} U+{cp:X4}");
            }

            string viewSource = ReadAssetFile(ViewRelativePath);
            ScanCSharpSource(viewSource, out _, out var stringLiterals);
            foreach (var (line, body, isVerbatim) in stringLiterals)
            {
                if (TryFindForbiddenGlyph(body, parseCSharpEscapes: !isVerbatim, out int cp))
                    violations.Add($"HangarShipSelectModalView.cs:{line} U+{cp:X4}");
            }

            Assert.IsEmpty(violations,
                "Encontrados glifos/escapes Unicode proibidos em HangarShipSelectModal:\n"
                + string.Join("\n", violations));
        }
    }
}
