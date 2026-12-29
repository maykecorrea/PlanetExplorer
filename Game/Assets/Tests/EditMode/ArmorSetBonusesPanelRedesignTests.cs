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
    /// Trava permanente (pure-Core EditMode) para o redesign obsidian do painel de Conjuntos de Armadura:
    /// valida os 8 icones PNG RGBA transparentes e seus GUIDs unicos, o USS preto puro sem propriedades
    /// nao suportadas pelo Unity UI Toolkit, e o view C# sem glifos Unicode legados, sem duplicacao
    /// quando expandido e sem vazamento de ingles na UI em PT-BR.
    /// </summary>
    public sealed class ArmorSetBonusesPanelRedesignTests
    {
        private const string SetPanelFolderRelative = "Resources/Textures/UI/Equipment/SetPanel";
        private const string SetPanelUssRelative = "Resources/UI/ArmorSetBonusesPanel.uss";
        private const string SetPanelViewRelative = "Scripts/Presentation/UI/ArmorSetBonusesPanelView.cs";
        private const string EquipmentPanelRelative = "Scripts/Presentation/UI/SplitCharacterModalPanel.Equipment.cs";

        private static readonly string[] RequiredIconKeys =
        {
            "icon_set_crest_gold",
            "icon_set_crown_complete",
            "icon_set_crest_slate",
            "icon_set_check_emerald",
            "icon_set_dot_hollow",
            "icon_set_chevron_right",
            "icon_set_arrow_up",
            "icon_set_arrow_down"
        };

        private static readonly string[] RequiredElementNames =
        {
            "equip_set_header_row",
            "equip_set_title_label",
            "equip_set_slot_pips",
            "equip_set_milestone_pills",
            "equip_set_expand_arrow",
            "equip_set_active_summary",
            "equip_set_inspector_body"
        };

        private static readonly string[] RequiredUssClasses =
        {
            ".asb-card--single",
            ".asb-card--pair",
            ".asb-card--multi",
            ".asb-inspector-grid",
            ".asb-header"
        };

        // Apenas micro-indicadores LED de pip/segmento podem ter background-color de destaque;
        // todo container, card, header, pill e linha deve permanecer estritamente preto/cinza neutro.
        private static readonly Regex AccentIndicatorSelectorRegex = new Regex(
            @"^(?:\.asb-root\s+)?(?:(?:\.asb-pip)?\.asb-pip--(?:gold|cyan|candidate)|(?:\.asb-seg)?\.asb-seg--(?:gold|cyan|candidate))$",
            RegexOptions.CultureInvariant);

        private static readonly Regex ForbiddenPtUiEnglish = new Regex(
            @"\b(Strength|Intelligence|Dexterity|Stamina|Points?|Remaining|Rank|Level|Name|Req'd|Details|Next|Power|Max|Buffs|Skill|Swap|SLOTS?|Shield|Protect|Shell|Reraise|Haste|Immune|Knockback|Melee|ATK|SPD|MDEF|ASPD|CRIT|ResElem|ResDebuff|Off)\b");

        private static readonly Regex Hex32GuidRegex = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Multiline);

        private static readonly byte[] PngSignature =
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A
        };

        private struct CssColor
        {
            public float R;
            public float G;
            public float B;
            public float A;
        }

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

            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static string ResolveAssetPath(string relativePath)
        {
            return Path.Combine(ResolveAssetsRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetFile(string relativePath)
        {
            string full = ResolveAssetPath(relativePath);
            Assert.IsTrue(File.Exists(full), $"Arquivo ausente: {full}");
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
            Assert.IsTrue(File.Exists(metaFullPath), $"Arquivo .meta ausente: {metaFullPath}");
            string content = File.ReadAllText(metaFullPath, Encoding.UTF8);
            Match m = Hex32GuidRegex.Match(content);
            Assert.IsTrue(m.Success, $"GUID de 32 hex minusculos ausente ou invalido em: {metaFullPath}");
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
                        $"{fileLabel}: chave '}}' sem abertura correspondente no indice {i}.");
                }
            }

            Assert.AreEqual(0, depth,
                $"{fileLabel}: chaves '{{}}' desbalanceadas (saldo final {depth}).");
        }

        private static bool IsForbiddenSetPanelIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp == 0x25C6 || cp == 0x25CB || cp == 0x2713 || cp == 0x25A1
                || cp == 0x25A0 || cp == 0x25BE || cp == 0x25B8 || cp == 0x25B2
                || cp == 0x25BC || cp == 0x2605)
                return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2715 && cp != 0x2726) return true;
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
                if (IsForbiddenSetPanelIconCodePoint(cp))
                    violations.Add($"{contextLabel} U+{cp:X4}");
            }
            return violations;
        }

        private static float ParseFloat(string raw)
        {
            return float.Parse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static CssColor ParseCssColor(string raw, string context)
        {
            string v = raw.Trim();
            if (string.Equals(v, "transparent", StringComparison.OrdinalIgnoreCase))
                return new CssColor { R = 0f, G = 0f, B = 0f, A = 0f };

            Match rgba = Regex.Match(v,
                @"^rgba?\(\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)(?:\s*,\s*(\d+(?:\.\d+)?))?\s*\)$",
                RegexOptions.IgnoreCase);
            if (rgba.Success)
            {
                return new CssColor
                {
                    R = ParseFloat(rgba.Groups[1].Value),
                    G = ParseFloat(rgba.Groups[2].Value),
                    B = ParseFloat(rgba.Groups[3].Value),
                    A = rgba.Groups[4].Success ? ParseFloat(rgba.Groups[4].Value) : 1f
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

            Assert.Fail($"{context}: cor CSS nao suportada ou invalida: '{raw}'.");
            return default;
        }

        private static bool IsPureAccentIndicatorRule(string selectorList)
        {
            string[] parts = selectorList.Split(',');
            bool sawAny = false;
            for (int i = 0; i < parts.Length; i++)
            {
                string s = Regex.Replace(parts[i].Trim(), @"\s+", " ");
                if (s.Length == 0) continue;
                sawAny = true;

                if (!AccentIndicatorSelectorRegex.IsMatch(s))
                    return false;
            }
            return sawAny;
        }

        private static bool IsCodeOrAssetTokenLiteral(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return true;

            string t = text.Trim();
            if (t.StartsWith("Textures/", StringComparison.Ordinal)
                || t.StartsWith("UI/", StringComparison.Ordinal)
                || t.StartsWith("asb-", StringComparison.Ordinal)
                || t.StartsWith("equip_set_", StringComparison.Ordinal)
                || t.StartsWith("icon_set_", StringComparison.Ordinal)
                || t.StartsWith("set_", StringComparison.Ordinal)
                || t.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                || t.EndsWith(".uss", StringComparison.OrdinalIgnoreCase))
                return true;

            if (Regex.IsMatch(t, @"^[a-z0-9]+(?:_[a-z0-9]+)+$"))
                return true;

            if (Regex.IsMatch(t, @"^asb-[a-z0-9-]+(?:\s+asb-[a-z0-9-]+)*$"))
                return true;

            return false;
        }

        private static string ExtractMethodBody(string code, string signaturePattern)
        {
            Match m = Regex.Match(code, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Metodo nao encontrado para o padrao: {signaturePattern}");

            int openIdx = code.IndexOf('{', m.Index + m.Length - 1);
            Assert.GreaterOrEqual(openIdx, 0, $"Chave '{{' ausente para: {signaturePattern}");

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

            Assert.Fail($"Chave '}}' ausente para: {signaturePattern}");
            return string.Empty;
        }

        [Test]
        public void SetPanelIcons_AllEightTransparentRgbaPngsExist_WithUniqueMetaGuids()
        {
            string folderMetaPath = ResolveAssetPath(SetPanelFolderRelative + ".meta");
            Assert.IsTrue(File.Exists(folderMetaPath), $"Folder meta ausente: {folderMetaPath}");
            string folderMetaContent = File.ReadAllText(folderMetaPath, Encoding.UTF8);
            Assert.IsTrue(
                folderMetaContent.IndexOf("folderAsset: yes", StringComparison.OrdinalIgnoreCase) >= 0,
                $"SetPanel.meta deve declarar 'folderAsset: yes': {folderMetaPath}");

            var uniqueGuids = new HashSet<string>(StringComparer.Ordinal);
            string folderGuid = ReadMetaGuid(folderMetaPath);
            Assert.IsTrue(uniqueGuids.Add(folderGuid), $"GUID duplicado em SetPanel.meta: {folderGuid}");

            for (int i = 0; i < RequiredIconKeys.Length; i++)
            {
                string fileName = RequiredIconKeys[i] + ".png";
                string fullPng = ResolveAssetPath(SetPanelFolderRelative + "/" + fileName);
                Assert.IsTrue(File.Exists(fullPng), $"Icone PNG ausente: {fullPng}");

                byte[] bytes = File.ReadAllBytes(fullPng);
                Assert.GreaterOrEqual(bytes.Length, 33, $"PNG truncado ({bytes.Length} bytes): {fileName}");

                for (int b = 0; b < PngSignature.Length; b++)
                {
                    Assert.AreEqual(PngSignature[b], bytes[b],
                        $"Assinatura magica PNG invalida no byte {b} de {fileName}.");
                }

                string ihdr = Encoding.ASCII.GetString(bytes, 12, 4);
                Assert.AreEqual("IHDR", ihdr, $"Chunk IHDR ausente em {fileName}.");

                uint width = ReadBigEndianUInt32(bytes, 16);
                uint height = ReadBigEndianUInt32(bytes, 20);
                byte colorType = bytes[25];

                Assert.Greater(width, 0u, $"Largura invalida em {fileName}.");
                Assert.Greater(height, 0u, $"Altura invalida em {fileName}.");
                Assert.AreEqual(6, colorType,
                    $"PNG {fileName} deve usar color type 6 (RGBA com transparencia), obtido {colorType}.");

                string pngGuid = ReadMetaGuid(fullPng + ".meta");
                Assert.IsTrue(uniqueGuids.Add(pngGuid),
                    $"GUID duplicado entre icones/pasta SetPanel ({fileName}.meta): {pngGuid}");
            }

            Assert.AreEqual(9, uniqueGuids.Count,
                "Devem existir exatamente 9 GUIDs unicos (1 SetPanel.meta + 8 icones .png.meta).");
        }

        [Test]
        public void ArmorSetBonusesPanelUss_ObsidianPureBlack_BalancedBraces_ValidUnityProperties()
        {
            string rawCss = ReadAssetFile(SetPanelUssRelative);
            string cssNoComments = StripCssComments(rawCss);

            AssertBalancedBraces(cssNoComments, "ArmorSetBonusesPanel.uss");

            // Zero glifos Unicode de icone proibidos (verifica arquivo bruto, incl. comentarios).
            var unicodeViolations = new List<string>();
            string[] rawLines = rawCss.Split('\n');
            for (int lineIdx = 0; lineIdx < rawLines.Length; lineIdx++)
            {
                unicodeViolations.AddRange(
                    FindForbiddenCodePoints(rawLines[lineIdx], $"ArmorSetBonusesPanel.uss:{lineIdx + 1}"));
            }
            Assert.IsEmpty(unicodeViolations,
                "Glifos/emojis Unicode proibidos encontrados em ArmorSetBonusesPanel.uss:\n"
                + string.Join("\n", unicodeViolations));

            // Propriedades CSS nao suportadas pelo Unity UI Toolkit.
            var forbiddenCssPatterns = new[]
            {
                ("gap:", @"(?<![A-Za-z0-9_-])(?:row-|column-)?gap\s*:"),
                ("display: grid", @"\bdisplay\s*:\s*grid\b"),
                ("calc(", @"\bcalc\s*\("),
                ("backdrop-filter", @"(?<![A-Za-z0-9_-])backdrop-filter\s*:"),
                ("box-shadow", @"(?<![A-Za-z0-9_-])box-shadow\s*:"),
                ("linear-gradient", @"(?<![A-Za-z0-9_-])linear-gradient\s*\(")
            };
            foreach (var (label, pattern) in forbiddenCssPatterns)
            {
                Match m = Regex.Match(cssNoComments, pattern, RegexOptions.IgnoreCase);
                Assert.IsFalse(m.Success,
                    $"ArmorSetBonusesPanel.uss contem propriedade/funcao CSS nao suportada '{label}' ('{m.Value}').");
            }

            // Todos os background-color devem ser estritamente preto/cinza neutro (zero dominante azulada).
            // Excecao restrita apenas aos 6 micro-indicadores LED de pip/segmento (.asb-pip--* / .asb-seg--*).
            var bgPropRegex = new Regex(
                @"(?<![A-Za-z0-9_-])background-color\s*:\s*([^;!}]+)",
                RegexOptions.IgnoreCase);
            int checkedBgCount = 0;
            foreach (Match block in Regex.Matches(cssNoComments, @"([^{}]+)\{([^{}]*)\}"))
            {
                string selectorList = Regex.Replace(block.Groups[1].Value.Trim(), @"\s+", " ");
                if (IsPureAccentIndicatorRule(selectorList))
                    continue;

                foreach (Match prop in bgPropRegex.Matches(block.Groups[2].Value))
                {
                    string rawColor = prop.Groups[1].Value.Trim();
                    CssColor c = ParseCssColor(rawColor, $"ArmorSetBonusesPanel.uss [{selectorList}] background-color");
                    if (c.A <= 0.001f)
                        continue;

                    checkedBgCount++;
                    float rg = Math.Abs(c.R - c.G);
                    float gb = Math.Abs(c.G - c.B);
                    float rb = Math.Abs(c.R - c.B);
                    Assert.IsTrue(rg <= 2f && gb <= 2f && rb <= 2f,
                        $"ArmorSetBonusesPanel.uss [{selectorList}] background-color='{rawColor}' nao e cinza/preto neutro (|R-G|={rg:0.##}, |G-B|={gb:0.##}, |R-B|={rb:0.##}).");
                }
            }
            Assert.Greater(checkedBgCount, 0,
                "ArmorSetBonusesPanel.uss deve declarar pelo menos um background-color neutro verificavel.");

            // Classes estruturais obrigatorias do contrato USS.
            for (int i = 0; i < RequiredUssClasses.Length; i++)
            {
                string cls = RequiredUssClasses[i];
                Assert.IsTrue(
                    Regex.IsMatch(cssNoComments, Regex.Escape(cls) + @"(?![A-Za-z0-9_-])"),
                    $"Classe USS obrigatoria ausente em ArmorSetBonusesPanel.uss: '{cls}'.");
            }
        }

        [Test]
        public void ArmorSetBonusesPanelView_ZeroForbiddenUnicode_PreservesContract_NoDuplicateSummaryWhenExpanded()
        {
            string rawCode = ReadAssetFile(SetPanelViewRelative);
            string codeNoComments = StripCSharpCommentsPreserveStrings(rawCode);
            List<ExtractedStringLiteral> literals = ExtractCSharpStringLiterals(rawCode);

            // Zero glifos Unicode legados/quebrados em literais de string (incl. escapes \uXXXX / \UXXXXXXXX).
            var unicodeViolations = new List<string>();
            for (int i = 0; i < literals.Count; i++)
            {
                unicodeViolations.AddRange(
                    FindForbiddenCodePoints(
                        literals[i].StaticTextWithoutInterpolations,
                        $"ArmorSetBonusesPanelView.cs:{literals[i].Line}"));
            }
            Assert.IsEmpty(unicodeViolations,
                "Glifos Unicode legados/proibidos encontrados em literais de ArmorSetBonusesPanelView.cs:\n"
                + string.Join("\n", unicodeViolations));

            // Todos os 7 nomes de elementos obrigatorios preservados.
            for (int i = 0; i < RequiredElementNames.Length; i++)
            {
                string elemName = RequiredElementNames[i];
                bool found = false;
                for (int j = 0; j < literals.Count; j++)
                {
                    if (string.Equals(literals[j].RawText, elemName, StringComparison.Ordinal))
                    {
                        found = true;
                        break;
                    }
                }
                Assert.IsTrue(found,
                    $"Elemento obrigatorio '{elemName}' ausente em ArmorSetBonusesPanelView.cs.");
            }

            // Helpers publicos obrigatorios.
            Assert.IsTrue(
                Regex.IsMatch(codeNoComments, @"\bpublic\s+static\s+bool\s+ShouldShowSummaryRow\s*\("),
                "Helper publico 'ShouldShowSummaryRow' ausente em ArmorSetBonusesPanelView.cs.");
            string summaryHelperBody = ExtractMethodBody(
                codeNoComments,
                @"\bpublic\s+static\s+bool\s+ShouldShowSummaryRow\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                summaryHelperBody.Contains("!expanded") && summaryHelperBody.Contains("!= null"),
                "ShouldShowSummaryRow deve ocultar o resumo quando expandido sem candidato em hover (!expanded || candidatePreview != null).");

            Assert.IsTrue(
                Regex.IsMatch(codeNoComments, @"\bpublic\s+static\s+string\s+ResolveCardLayoutClass\s*\("),
                "Helper publico 'ResolveCardLayoutClass' ausente em ArmorSetBonusesPanelView.cs.");
            StringAssert.Contains("\"asb-card--single\"", codeNoComments);
            StringAssert.Contains("\"asb-card--pair\"", codeNoComments);
            StringAssert.Contains("\"asb-card--multi\"", codeNoComments);

            Assert.IsTrue(
                Regex.IsMatch(codeNoComments, @"\bpublic\s+static\s+string\s+ResolveHeaderDisplayTitle\s*\("),
                "Helper publico 'ResolveHeaderDisplayTitle' ausente em ArmorSetBonusesPanelView.cs.");

            // SetPanelArtRoot e carregamento de todas as 8 chaves de icone PNG.
            Assert.IsTrue(
                Regex.IsMatch(codeNoComments, @"\bSetPanelArtRoot\s*=\s*""Textures/UI/Equipment/SetPanel/"""),
                "Constante SetPanelArtRoot deve apontar para \"Textures/UI/Equipment/SetPanel/\".");
            StringAssert.Contains("SetPanelArtRoot", codeNoComments);

            for (int i = 0; i < RequiredIconKeys.Length; i++)
            {
                string key = RequiredIconKeys[i];
                bool referenced = false;
                for (int j = 0; j < literals.Count; j++)
                {
                    if (literals[j].RawText.IndexOf(key, StringComparison.Ordinal) >= 0)
                    {
                        referenced = true;
                        break;
                    }
                }
                Assert.IsTrue(referenced,
                    $"Chave de icone PNG '{key}' nao encontrada em ArmorSetBonusesPanelView.cs.");
            }
        }

        [Test]
        public void ArmorSetBonusesPanelView_NoForbiddenEnglishLeak_InUiLabels()
        {
            string rawCode = ReadAssetFile(SetPanelViewRelative);
            List<ExtractedStringLiteral> literals = ExtractCSharpStringLiterals(rawCode);

            var violations = new List<string>();
            for (int i = 0; i < literals.Count; i++)
            {
                string text = literals[i].StaticTextWithoutInterpolations;
                if (IsCodeOrAssetTokenLiteral(text))
                    continue;

                Match m = ForbiddenPtUiEnglish.Match(text);
                if (m.Success)
                {
                    violations.Add(
                        $"ArmorSetBonusesPanelView.cs:{literals[i].Line} palavra='{m.Value}' texto='{text}'");
                }
            }

            Assert.IsEmpty(violations,
                "Vazamento de palavras proibidas em ingles encontrado em ArmorSetBonusesPanelView.cs:\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void SplitCharacterModalPanelEquipment_DelegatesToArmorSetBonusesPanelView_ObsidianFooter_NoLegacyHelpers()
        {
            string rawCode = ReadAssetFile(EquipmentPanelRelative);
            string codeNoComments = StripCSharpCommentsPreserveStrings(rawCode);

            StringAssert.Contains("ArmorSetBonusesPanelView.Rebuild(", codeNoComments,
                "SplitCharacterModalPanel.Equipment.cs deve delegar a construcao do painel de conjuntos para ArmorSetBonusesPanelView.Rebuild(...).");
            StringAssert.DoesNotContain("AddSetMilestonePill", codeNoComments,
                "Helper legado AddSetMilestonePill deve ter sido removido de SplitCharacterModalPanel.Equipment.cs.");
            StringAssert.DoesNotContain("AddExpandedThresholdLine", codeNoComments,
                "Helper legado AddExpandedThresholdLine deve ter sido removido de SplitCharacterModalPanel.Equipment.cs.");

            int footerStart = codeNoComments.IndexOf(
                "private VisualElement BuildCompactSetAndResistancesFooter()",
                StringComparison.Ordinal);
            Assert.GreaterOrEqual(footerStart, 0,
                "Declaracao BuildCompactSetAndResistancesFooter() nao encontrada em SplitCharacterModalPanel.Equipment.cs.");

            int footerEnd = codeNoComments.IndexOf(
                "CountEquippableBagMatchesForSlot(",
                footerStart,
                StringComparison.Ordinal);
            Assert.Greater(footerEnd, footerStart,
                "Delimitador CountEquippableBagMatchesForSlot( nao encontrado apos BuildCompactSetAndResistancesFooter().");

            string footerSlice = codeNoComments.Substring(footerStart, footerEnd - footerStart);

            StringAssert.Contains("new Color(0f, 0f, 0f, 0.96f)", footerSlice,
                "Rodape de equipamentos deve usar preto obsidian puro new Color(0f, 0f, 0f, 0.96f).");
            Assert.IsTrue(
                Regex.IsMatch(footerSlice, @"backgroundColor\s*=\s*new\s+Color\s*\(\s*0f\s*,\s*0f\s*,\s*0f\s*,\s*0\.96f\s*\)"),
                "Barra do rodape de equipamentos deve atribuir backgroundColor = new Color(0f, 0f, 0f, 0.96f).");

            StringAssert.DoesNotContain("0.28f, 0.56f, 0.86f", footerSlice,
                "Borda azul legada (0.28f, 0.56f, 0.86f) nao pode permanecer no rodape.");
            StringAssert.DoesNotContain("0.26f, 0.52f, 0.80f", footerSlice,
                "Divisor azul legado (0.26f, 0.52f, 0.80f) nao pode permanecer no rodape.");
            StringAssert.DoesNotContain("0.56f, 0.76f, 0.94f", footerSlice,
                "Titulo azul legado (0.56f, 0.76f, 0.94f) nao pode permanecer no rodape.");

            char[] legacyGlyphs =
            {
                '\u25C6',
                '\u25CB',
                '\u2713',
                '\u25BE',
                '\u25B8',
                '\u25B2',
                '\u25BC',
                '\u2605'
            };
            var glyphViolations = new List<string>();
            for (int i = 0; i < legacyGlyphs.Length; i++)
            {
                char glyph = legacyGlyphs[i];
                string escapeHex = $"\\u{(int)glyph:X4}";
                if (footerSlice.IndexOf(glyph) >= 0
                    || footerSlice.IndexOf(escapeHex, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    glyphViolations.Add($"U+{(int)glyph:X4}");
                }
            }

            Assert.IsEmpty(glyphViolations,
                "Glifos inline legados encontrados no rodape de SplitCharacterModalPanel.Equipment.cs: "
                + string.Join(", ", glyphViolations));
        }
    }
}
