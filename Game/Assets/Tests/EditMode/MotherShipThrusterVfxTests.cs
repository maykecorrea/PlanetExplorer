using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class MotherShipThrusterVfxTests
    {
        private const string MothershipVfxRelativePath = "Scripts/Presentation/Vfx/MotherShipThrusterVfxController.cs";
        private const string SpaceFlightControllerRelativePath = "Scripts/Presentation/SpaceFlightWorld3DController.cs";
        private const string HangarControllerRelativePath = "Scripts/Presentation/Vfx/HangarIdleJetTurbineController.cs";

        private struct ParsedColor
        {
            public float R;
            public float G;
            public float B;
            public float A;
        }

        private struct ParsedArkNozzleSpec
        {
            public string Name;
            public float X;
            public float Y;
            public float Z;
            public float InnerLipRadiusFrac;
            public float PlugDepthFrac;
            public float PlumeLengthMult;
        }

        private struct ParsedHangarNozzleSpec
        {
            public float Nx;
            public float Ny;
            public float Nz;
            public float RadiusFrac;
            public float PlumeLengthScale;
            public float InnerRecessFrac;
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

        private static string ReadAssetFile(string relativePath)
        {
            string assetsRoot = ResolveAssetsRoot();
            string path = Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(path), $"Arquivo ausente: {path}");
            return File.ReadAllText(path);
        }

        private static float ParseInvariantFloat(string raw)
        {
            string cleaned = Regex.Replace(raw.Trim(), @"f$", string.Empty, RegexOptions.IgnoreCase);
            return float.Parse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static void ScanSource(
            string source,
            out string codeWithoutComments,
            out string codeWithoutCommentsOrStrings,
            out List<(int line, string body, bool isVerbatim)> stringLiterals)
        {
            var noComments = new StringBuilder(source.Length);
            var codeOnly = new StringBuilder(source.Length);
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
                    noComments.Append("  ");
                    codeOnly.Append("  ");
                    i += 2;
                    while (i < len && source[i] != '\n')
                    {
                        noComments.Append(' ');
                        codeOnly.Append(' ');
                        i++;
                    }
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    noComments.Append("  ");
                    codeOnly.Append("  ");
                    i += 2;
                    while (i < len)
                    {
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            noComments.Append("  ");
                            codeOnly.Append("  ");
                            i += 2;
                            break;
                        }
                        if (source[i] == '\n')
                        {
                            noComments.Append('\n');
                            codeOnly.Append('\n');
                            line++;
                        }
                        else
                        {
                            noComments.Append(' ');
                            codeOnly.Append(' ');
                        }
                        i++;
                    }
                    continue;
                }

                if (ch == '\'')
                {
                    noComments.Append('\'');
                    codeOnly.Append("''");
                    i++;
                    while (i < len)
                    {
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            noComments.Append(source[i]);
                            noComments.Append(source[i + 1]);
                            if (source[i + 1] == '\n')
                            {
                                codeOnly.Append('\n');
                                line++;
                            }
                            i += 2;
                            continue;
                        }
                        noComments.Append(source[i]);
                        if (source[i] == '\n')
                        {
                            codeOnly.Append('\n');
                            line++;
                        }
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
                    noComments.Append('"');
                    codeOnly.Append("\"\"");
                    i++;

                    while (i < len)
                    {
                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                noComments.Append("\"\"");
                                body.Append("\"\"");
                                i += 2;
                                continue;
                            }
                            if (source[i] == '"')
                            {
                                noComments.Append('"');
                                i++;
                                break;
                            }
                            if (source[i] == '\n')
                            {
                                codeOnly.Append('\n');
                                line++;
                            }
                            noComments.Append(source[i]);
                            body.Append(source[i]);
                            i++;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                noComments.Append(source[i]);
                                noComments.Append(source[i + 1]);
                                body.Append(source[i]);
                                body.Append(source[i + 1]);
                                if (source[i + 1] == '\n')
                                {
                                    codeOnly.Append('\n');
                                    line++;
                                }
                                i += 2;
                                continue;
                            }
                            if (source[i] == '"')
                            {
                                noComments.Append('"');
                                i++;
                                break;
                            }
                            if (source[i] == '\n')
                            {
                                codeOnly.Append('\n');
                                line++;
                            }
                            noComments.Append(source[i]);
                            body.Append(source[i]);
                            i++;
                        }
                    }

                    stringLiterals.Add((startLine, body.ToString(), isVerbatim));
                    continue;
                }

                if (ch == '\n') line++;
                noComments.Append(ch);
                codeOnly.Append(ch);
                i++;
            }

            codeWithoutComments = noComments.ToString();
            codeWithoutCommentsOrStrings = codeOnly.ToString();
        }

        private static string ExtractBraceBlock(string text, int openBraceIndex)
        {
            Assert.GreaterOrEqual(openBraceIndex, 0, "Indice de '{' invalido.");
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

            Assert.Fail("Chave de fechamento '}' nao encontrada.");
            return string.Empty;
        }

        private static string ExtractMethodBody(string text, string signaturePattern)
        {
            Match m = Regex.Match(text, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Bloco/metodo nao encontrado para o padrao: {signaturePattern}");
            int openIdx = text.IndexOf('{', m.Index);
            return ExtractBraceBlock(text, openIdx);
        }

        private static string ExtractParenArgs(string text, int openParenIndex)
        {
            Assert.GreaterOrEqual(openParenIndex, 0, "Indice de '(' invalido.");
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

            Assert.Fail("Parentese de fechamento ')' nao encontrado.");
            return string.Empty;
        }

        private static string ExtractSwitchCaseArm(string switchBody, string caseHeaderPattern)
        {
            Match m = Regex.Match(switchBody, caseHeaderPattern);
            Assert.IsTrue(m.Success, $"Case nao encontrado: {caseHeaderPattern}");
            int start = m.Index;
            Match next = Regex.Match(
                switchBody.Substring(m.Index + m.Length),
                @"(?m)^\s*(?:case\s+[^:]+:|default\s*:)");
            int end = next.Success ? (m.Index + m.Length + next.Index) : switchBody.Length - 1;
            return switchBody.Substring(start, end - start);
        }

        private static string ExtractStackedCaseReturnStatement(string switchBody, string caseLabelPattern)
        {
            Match m = Regex.Match(switchBody, caseLabelPattern);
            Assert.IsTrue(m.Success, $"Case label nao encontrado: {caseLabelPattern}");
            string tail = switchBody.Substring(m.Index + m.Length);
            Match ret = Regex.Match(tail, @"\breturn\s+([^;]+);");
            Assert.IsTrue(ret.Success, $"Statement 'return' nao encontrado para: {caseLabelPattern}");

            string between = tail.Substring(0, ret.Index);
            Assert.IsFalse(Regex.IsMatch(between, @"\bdefault\s*:"),
                $"Case '{caseLabelPattern}' caiu em default sem return proprio.");
            return ret.Groups[1].Value.Trim();
        }

        private static List<string> SplitTopLevelArgs(string argList)
        {
            var args = new List<string>();
            int depth = 0;
            bool inString = false;
            int start = 0;
            for (int i = 0; i < argList.Length; i++)
            {
                char ch = argList[i];
                if (ch == '"' && (i == 0 || argList[i - 1] != '\\'))
                    inString = !inString;
                if (inString) continue;

                if (ch == '(') depth++;
                else if (ch == ')') depth--;
                else if (ch == ',' && depth == 0)
                {
                    args.Add(argList.Substring(start, i - start).Trim());
                    start = i + 1;
                }
            }
            string last = argList.Substring(start).Trim();
            if (last.Length > 0)
                args.Add(last);
            return args;
        }

        private static ParsedColor ParseColorInitializer(string text, string identifierPattern)
        {
            string pattern = @"\b" + identifierPattern + @"\s*=\s*new\s+Color\s*\(\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?(?:\s*,\s*(-?\d+(?:\.\d+)?)f?)?\s*\)";
            Match m = Regex.Match(text, pattern);
            Assert.IsTrue(m.Success, $"Cor '{identifierPattern}' nao encontrada como new Color(r, g, b[, a]).");
            return new ParsedColor
            {
                R = ParseInvariantFloat(m.Groups[1].Value),
                G = ParseInvariantFloat(m.Groups[2].Value),
                B = ParseInvariantFloat(m.Groups[3].Value),
                A = m.Groups[4].Success ? ParseInvariantFloat(m.Groups[4].Value) : 1f
            };
        }

        private static void AssertStrictlyBlueDominant(ParsedColor c, string label)
        {
            Assert.Greater(c.B, c.G, $"{label} deve ser estritamente azul-dominante (b > g), obtido r={c.R}, g={c.G}, b={c.B}.");
            Assert.Greater(c.G, c.R, $"{label} deve ser estritamente azul-dominante (g > r), obtido r={c.R}, g={c.G}, b={c.B}.");
        }

        private static List<ParsedArkNozzleSpec> ParseArkNozzleSpecs(string codeNoComments)
        {
            var result = new List<ParsedArkNozzleSpec>();
            foreach (Match m in Regex.Matches(codeNoComments, @"new\s+ArkNozzleSpec\s*\("))
            {
                int openParen = m.Index + m.Length - 1;
                var args = SplitTopLevelArgs(ExtractParenArgs(codeNoComments, openParen));
                Assert.GreaterOrEqual(args.Count, 5, $"ArkNozzleSpec com argumentos insuficientes: {m.Value}");

                var spec = new ParsedArkNozzleSpec();
                for (int idx = 0; idx < args.Count; idx++)
                {
                    string a = args[idx];
                    string name = null;
                    string val = a;
                    int colon = a.IndexOf(':');
                    if (colon > 0 && !a.StartsWith("\"", StringComparison.Ordinal))
                    {
                        name = a.Substring(0, colon).Trim();
                        val = a.Substring(colon + 1).Trim();
                    }

                    if (name == "name" || (name == null && idx == 0))
                    {
                        spec.Name = val.Trim().Trim('"');
                    }
                    else if (name == "normalizedLipPos" || (name == null && idx == 1))
                    {
                        Match vm = Regex.Match(val, @"new\s+Vector3\s*\(\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*\)");
                        Assert.IsTrue(vm.Success, $"Vector3 invalido em ArkNozzleSpec '{spec.Name}': {val}");
                        spec.X = ParseInvariantFloat(vm.Groups[1].Value);
                        spec.Y = ParseInvariantFloat(vm.Groups[2].Value);
                        spec.Z = ParseInvariantFloat(vm.Groups[3].Value);
                    }
                    else if (name == "innerLipRadiusFrac" || (name == null && idx == 2))
                    {
                        spec.InnerLipRadiusFrac = ParseInvariantFloat(val);
                    }
                    else if (name == "plugDepthFrac" || (name == null && idx == 3))
                    {
                        spec.PlugDepthFrac = ParseInvariantFloat(val);
                    }
                    else if (name == "plumeLengthMult" || (name == null && idx == 4))
                    {
                        spec.PlumeLengthMult = ParseInvariantFloat(val);
                    }
                }

                result.Add(spec);
            }

            return result;
        }

        private static List<ParsedHangarNozzleSpec> ParseHangarNozzleSpecs(string armText)
        {
            var result = new List<ParsedHangarNozzleSpec>();
            foreach (Match m in Regex.Matches(armText, @"new\s+NozzleSpec\s*\("))
            {
                int openParen = m.Index + m.Length - 1;
                var args = SplitTopLevelArgs(ExtractParenArgs(armText, openParen));
                Assert.GreaterOrEqual(args.Count, 7, $"NozzleSpec do Ark sem innerRecessFrac: {ExtractParenArgs(armText, openParen)}");

                var spec = new ParsedHangarNozzleSpec();
                for (int idx = 0; idx < args.Count; idx++)
                {
                    string a = args[idx];
                    string name = null;
                    string val = a;
                    int colon = a.IndexOf(':');
                    if (colon > 0)
                    {
                        name = a.Substring(0, colon).Trim();
                        val = a.Substring(colon + 1).Trim();
                    }

                    if (name == "nx" || (name == null && idx == 0))
                        spec.Nx = ParseInvariantFloat(val);
                    else if (name == "ny" || (name == null && idx == 1))
                        spec.Ny = ParseInvariantFloat(val);
                    else if (name == "nz" || (name == null && idx == 2))
                        spec.Nz = ParseInvariantFloat(val);
                    else if (name == "radiusFrac" || (name == null && idx == 3))
                        spec.RadiusFrac = ParseInvariantFloat(val);
                    else if (name == "plumeLengthScale" || (name == null && idx == 4))
                        spec.PlumeLengthScale = ParseInvariantFloat(val);
                    else if (name == "innerRecessFrac" || (name == null && idx == 6))
                        spec.InnerRecessFrac = ParseInvariantFloat(val);
                }

                result.Add(spec);
            }

            return result;
        }

        private static int ParseLayerRenderQueue(string codeNoComments, string constPattern, string inlineAssignPattern, string label)
        {
            Match constMatch = Regex.Match(codeNoComments, constPattern, RegexOptions.IgnoreCase);
            if (constMatch.Success)
            {
                for (int g = 1; g < constMatch.Groups.Count; g++)
                {
                    if (constMatch.Groups[g].Success)
                        return int.Parse(constMatch.Groups[g].Value, CultureInfo.InvariantCulture);
                }
            }

            Match inlineMatch = Regex.Match(codeNoComments, inlineAssignPattern, RegexOptions.IgnoreCase);
            Assert.IsTrue(inlineMatch.Success, $"renderQueue nao encontrado para camada '{label}'.");
            for (int g = 1; g < inlineMatch.Groups.Count; g++)
            {
                if (inlineMatch.Groups[g].Success)
                    return int.Parse(inlineMatch.Groups[g].Value, CultureInfo.InvariantCulture);
            }

            Assert.Fail($"Valor numerico de renderQueue nao encontrado para camada '{label}'.");
            return -1;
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

        private static bool TryFindForbiddenGlyph(string text, bool parseCSharpEscapes, out int codePoint)
        {
            for (int k = 0; k < text.Length; k++)
            {
                if (parseCSharpEscapes && text[k] == '\\' && k + 1 < text.Length)
                {
                    char esc = text[k + 1];
                    if (esc == 'u' && k + 5 < text.Length)
                    {
                        if (int.TryParse(text.Substring(k + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int ucp))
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
                        if (int.TryParse(text.Substring(k + 2, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int ucp))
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

        private static void AssertSymmetricPair(string label, float pX, float pY, float pZ, float sX, float sY, float sZ)
        {
            Assert.Less(pX, 0f, $"{label} Port X deve ser negativo (encontrado {pX}).");
            Assert.Greater(sX, 0f, $"{label} Stbd X deve ser positivo (encontrado {sX}).");
            Assert.LessOrEqual(Math.Abs(Math.Abs(pX) - Math.Abs(sX)), 0.001f,
                $"{label} assimetrico em X: Port={pX}, Stbd={sX}.");
            Assert.LessOrEqual(Math.Abs(pY - sY), 0.001f,
                $"{label} assimetrico em Y: Port={pY}, Stbd={sY}.");
            Assert.LessOrEqual(Math.Abs(pZ - sZ), 0.001f,
                $"{label} assimetrico em Z: Port={pZ}, Stbd={sZ}.");
        }

        [Test]
        public void MotherShipThrusterVfxController_DefinesEightSymmetricBlenderMeasuredArkNozzles_WithShallowRecess()
        {
            string source = ReadAssetFile(MothershipVfxRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            var specs = ParseArkNozzleSpecs(codeNoComments);
            Assert.AreEqual(8, specs.Count,
                $"MotherShipThrusterVfxController deve definir exatamente 8 bocais traseiros (encontrados: {specs.Count}).");

            var names = new HashSet<string>(StringComparer.Ordinal);
            var bySlot = new Dictionary<string, ParsedArkNozzleSpec>(StringComparer.Ordinal);

            foreach (var s in specs)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Name), "Todo ArkNozzleSpec deve ter um nome.");
                Assert.IsTrue(names.Add(s.Name), $"Nome de bocal duplicado: {s.Name}");
                Assert.Less(s.Z, -0.90f, $"{s.Name}: bocal traseiro deve apontar em -Z (z={s.Z}).");
                Assert.Greater(s.InnerLipRadiusFrac, 0f, $"{s.Name}: InnerLipRadiusFrac deve ser positivo.");
                Assert.GreaterOrEqual(s.PlugDepthFrac, 0.0054f,
                    $"{s.Name}: PlugDepthFrac ({s.PlugDepthFrac}) abaixo do medido no Blender (0.0054..0.0086).");
                Assert.LessOrEqual(s.PlugDepthFrac, 0.0086f,
                    $"{s.Name}: PlugDepthFrac ({s.PlugDepthFrac}) acima do medido no Blender (0.0054..0.0086).");
                Assert.Greater(s.PlumeLengthMult, 0f, $"{s.Name}: PlumeLengthMult deve ser positivo.");

                string side = s.X < 0f ? "Port" : "Stbd";
                string row = s.Y > -0.10f ? "Upper" : "Lower";
                string col = Math.Abs(s.X) < 0.20f ? "Inner" : "Outer";
                string key = $"{side}_{row}_{col}";
                Assert.IsFalse(bySlot.ContainsKey(key), $"Quadrante de bocal duplicado: {key} ({s.Name}).");
                bySlot[key] = s;
            }

            string[] requiredSlots =
            {
                "Port_Upper_Inner", "Stbd_Upper_Inner",
                "Port_Upper_Outer", "Stbd_Upper_Outer",
                "Port_Lower_Inner", "Stbd_Lower_Inner",
                "Port_Lower_Outer", "Stbd_Lower_Outer"
            };
            foreach (string slot in requiredSlots)
                Assert.IsTrue(bySlot.ContainsKey(slot), $"Slot de bocal ausente: {slot}.");

            AssertSymmetricPair("Upper_Inner",
                bySlot["Port_Upper_Inner"].X, bySlot["Port_Upper_Inner"].Y, bySlot["Port_Upper_Inner"].Z,
                bySlot["Stbd_Upper_Inner"].X, bySlot["Stbd_Upper_Inner"].Y, bySlot["Stbd_Upper_Inner"].Z);
            AssertSymmetricPair("Upper_Outer",
                bySlot["Port_Upper_Outer"].X, bySlot["Port_Upper_Outer"].Y, bySlot["Port_Upper_Outer"].Z,
                bySlot["Stbd_Upper_Outer"].X, bySlot["Stbd_Upper_Outer"].Y, bySlot["Stbd_Upper_Outer"].Z);
            AssertSymmetricPair("Lower_Inner",
                bySlot["Port_Lower_Inner"].X, bySlot["Port_Lower_Inner"].Y, bySlot["Port_Lower_Inner"].Z,
                bySlot["Stbd_Lower_Inner"].X, bySlot["Stbd_Lower_Inner"].Y, bySlot["Stbd_Lower_Inner"].Z);
            AssertSymmetricPair("Lower_Outer",
                bySlot["Port_Lower_Outer"].X, bySlot["Port_Lower_Outer"].Y, bySlot["Port_Lower_Outer"].Z,
                bySlot["Stbd_Lower_Outer"].X, bySlot["Stbd_Lower_Outer"].Y, bySlot["Stbd_Lower_Outer"].Z);

            // InnerLipRadiusFrac strictly inside Blender peak lips (0.0399 / 0.0353 / 0.0396 / 0.0318)
            Assert.Less(bySlot["Port_Upper_Inner"].InnerLipRadiusFrac, 0.0399f);
            Assert.Less(bySlot["Stbd_Upper_Inner"].InnerLipRadiusFrac, 0.0399f);
            Assert.Less(bySlot["Port_Upper_Outer"].InnerLipRadiusFrac, 0.0353f);
            Assert.Less(bySlot["Stbd_Upper_Outer"].InnerLipRadiusFrac, 0.0353f);
            Assert.Less(bySlot["Port_Lower_Inner"].InnerLipRadiusFrac, 0.0396f);
            Assert.Less(bySlot["Stbd_Lower_Inner"].InnerLipRadiusFrac, 0.0396f);
            Assert.Less(bySlot["Port_Lower_Outer"].InnerLipRadiusFrac, 0.0318f);
            Assert.Less(bySlot["Stbd_Lower_Outer"].InnerLipRadiusFrac, 0.0318f);

            // Recess strictly shallower than PlugDepthFrac so zero clipping into dome plug
            Match recessAssign = Regex.Match(codeNoComments, @"\brecessZ\s*=\s*([^;]+);");
            Assert.IsTrue(recessAssign.Success, "Calculo de recessZ nao encontrado em MotherShipThrusterVfxController.cs.");
            string recessExpr = recessAssign.Groups[1].Value;
            StringAssert.Contains("PlugDepthFrac", recessExpr, "recessZ deve derivar de PlugDepthFrac.");
            MatchCollection factors = Regex.Matches(recessExpr, @"(?<![A-Za-z0-9_])(\d+(?:\.\d+)?)f?(?![A-Za-z0-9_])");
            Assert.GreaterOrEqual(factors.Count, 1, $"Fator numerico de recesso nao encontrado em: {recessExpr}");
            float combinedFactor = 1f;
            foreach (Match f in factors)
                combinedFactor *= ParseInvariantFloat(f.Groups[1].Value);
            Assert.Greater(combinedFactor, 0f, $"Fator de recessZ deve ser > 0 (expr: {recessExpr}).");
            Assert.Less(combinedFactor, 1.0f, $"Fator de recessZ deve ser < 1.0f para nao atravessar o plugue (expr: {recessExpr}).");
            Assert.LessOrEqual(Math.Abs(combinedFactor - 0.52f), 0.05f,
                $"Fator de recessZ ({combinedFactor}f) deve permanecer calibrado perto de 0.52f.");
        }

        [Test]
        public void MotherShipThrusterVfxController_EnforcesStrictAscendingRenderQueueOrdering()
        {
            string source = ReadAssetFile(MothershipVfxRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            int qIris = ParseLayerRenderQueue(codeNoComments, @"\b(?:Render)?QueueIris\s*=\s*(\d+)|\bIris\w*Queue\s*=\s*(\d+)", @"\biris\w*\.renderQueue\s*=\s*(\d+)", "Iris");
            int qPlume = ParseLayerRenderQueue(codeNoComments, @"\b(?:Render)?QueuePlume\s*=\s*(\d+)|\bPlume\w*Queue\s*=\s*(\d+)", @"\bplume\w*\.renderQueue\s*=\s*(\d+)", "Plume");
            int qCore = ParseLayerRenderQueue(codeNoComments, @"\b(?:Render)?QueueCore\s*=\s*(\d+)|\bCore\w*Queue\s*=\s*(\d+)", @"\bcore\w*\.renderQueue\s*=\s*(\d+)", "Core");
            int qHaze = ParseLayerRenderQueue(codeNoComments, @"\b(?:Render)?QueueHaze\s*=\s*(\d+)|\bHaze\w*Queue\s*=\s*(\d+)", @"\bhaze\w*\.renderQueue\s*=\s*(\d+)", "Haze");
            int qMach = ParseLayerRenderQueue(codeNoComments, @"\b(?:Render)?QueueMach\w*\s*=\s*(\d+)|\bMach\w*Queue\s*=\s*(\d+)", @"\bmach\w*\.renderQueue\s*=\s*(\d+)", "MachRing");
            int qWisps = ParseLayerRenderQueue(codeNoComments, @"\b(?:Render)?Queue(?:Ion)?Wisps?\s*=\s*(\d+)|\bWisps?\w*Queue\s*=\s*(\d+)", @"\bwisp\w*\.renderQueue\s*=\s*(\d+)", "Wisps");
            int qSparks = ParseLayerRenderQueue(codeNoComments, @"\b(?:Render)?Queue(?:Ion)?Sparks?\s*=\s*(\d+)|\bSparks?\w*Queue\s*=\s*(\d+)", @"\bspark\w*\.renderQueue\s*=\s*(\d+)", "Sparks");

            Assert.AreEqual(3014, qIris, "Iris renderQueue deve ser 3014.");
            Assert.AreEqual(3018, qPlume, "Plume renderQueue deve ser 3018.");
            Assert.AreEqual(3019, qCore, "Core renderQueue deve ser 3019.");
            Assert.AreEqual(3020, qHaze, "Haze renderQueue deve ser 3020.");
            Assert.AreEqual(3021, qMach, "MachRing renderQueue deve ser 3021.");
            Assert.AreEqual(3022, qWisps, "Wisps renderQueue deve ser 3022.");
            Assert.AreEqual(3023, qSparks, "Sparks renderQueue deve ser 3023.");

            Assert.IsTrue(qIris < qPlume && qPlume < qCore && qCore < qHaze && qHaze < qMach && qMach < qWisps && qWisps < qSparks,
                $"renderQueues fora de ordem crescente: Iris={qIris}, Plume={qPlume}, Core={qCore}, Haze={qHaze}, Mach={qMach}, Wisps={qWisps}, Sparks={qSparks}.");

            string[] requiredQueueUses =
            {
                "RenderQueueIris", "RenderQueuePlume", "RenderQueueCore",
                "RenderQueueHaze", "RenderQueueMachRings", "RenderQueueIonWisps", "RenderQueueIonSparks"
            };
            foreach (string queueConst in requiredQueueUses)
            {
                int refs = Regex.Matches(codeNoComments, @"\b" + queueConst + @"\b").Count;
                Assert.GreaterOrEqual(refs, 2,
                    $"Constante {queueConst} deve ser declarada E efetivamente aplicada a um material (refs={refs}).");
            }
        }

        [Test]
        public void MotherShipThrusterVfxController_UsesAcesElectricBluePalette_WithBloomThreshold()
        {
            string source = ReadAssetFile(MothershipVfxRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            ParsedColor coreHdr = ParseColorInitializer(codeNoComments, "CoreHdr");
            ParsedColor outerHdr = ParseColorInitializer(codeNoComments, "OuterHdr");
            ParsedColor wakeHdr = ParseColorInitializer(codeNoComments, "WakeHdr");
            ParsedColor machHdr = ParseColorInitializer(codeNoComments, "MachHdr");
            ParsedColor lightColor = ParseColorInitializer(codeNoComments, "LightColor");

            AssertStrictlyBlueDominant(coreHdr, "CoreHdr");
            AssertStrictlyBlueDominant(outerHdr, "OuterHdr");
            AssertStrictlyBlueDominant(wakeHdr, "WakeHdr");
            AssertStrictlyBlueDominant(machHdr, "MachHdr");
            AssertStrictlyBlueDominant(lightColor, "LightColor");

            Assert.LessOrEqual(coreHdr.R, 0.45f,
                $"CoreHdr.r deve ser <= 0.45f para evitar whiteout no ACES (encontrado {coreHdr.R}f).");
            Assert.Greater(coreHdr.B, 1.40f,
                $"CoreHdr.b deve ser > 1.40f para acionar Bloom (encontrado {coreHdr.B}f).");
        }

        [Test]
        public void MotherShipThrusterVfxController_UsesAtMostTwoSharedClusterPointLights_AndFullCleanup()
        {
            string source = ReadAssetFile(MothershipVfxRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            Assert.IsTrue(codeNoComments.Contains("LightType.Point"),
                "Luzes de cluster dos motores devem usar LightType.Point.");
            Assert.IsTrue(codeNoComments.Contains("LightShadows.None"),
                "Luzes de cluster devem desabilitar sombras (LightShadows.None).");

            MatchCollection addLightMatches = Regex.Matches(codeNoComments, @"\bAddComponent\s*<\s*Light\s*>\s*\(");
            Assert.GreaterOrEqual(addLightMatches.Count, 1, "Deve criar ao menos 1 luz de cluster.");
            Assert.LessOrEqual(addLightMatches.Count, 2,
                $"Maximo de 2 chamadas AddComponent<Light>() esperadas (encontradas: {addLightMatches.Count}).");

            StringAssert.Contains("PortClusterIonLight", codeNoComments, "Luz de cluster PortClusterIonLight esperada.");
            StringAssert.Contains("StbdClusterIonLight", codeNoComments, "Luz de cluster StbdClusterIonLight esperada.");

            // If a helper method creates the Light, ensure it is called at most twice
            foreach (Match addLight in addLightMatches)
            {
                int lookback = Math.Max(0, addLight.Index - 600);
                string preceding = codeNoComments.Substring(lookback, addLight.Index - lookback);
                MatchCollection methodHeaders = Regex.Matches(preceding, @"\b(?:private|internal|public)\s+(?:static\s+)?Light\s+([A-Za-z_]\w*)\s*\(");
                if (methodHeaders.Count > 0)
                {
                    string helperName = methodHeaders[methodHeaders.Count - 1].Groups[1].Value;
                    int totalRefs = Regex.Matches(codeNoComments, @"\b" + Regex.Escape(helperName) + @"\s*\(").Count;
                    int callCount = totalRefs - 1;
                    Assert.GreaterOrEqual(callCount, 1, $"Helper '{helperName}' nao e chamado.");
                    Assert.LessOrEqual(callCount, 2,
                        $"Helper de luz '{helperName}' deve ser chamado no maximo 2 vezes (encontrado: {callCount}).");
                }
            }

            string disposeBody = ExtractMethodBody(codeNoComments, @"\bpublic\s+void\s+DisposeRuntimeResources\s*\(\s*\)\s*\{");
            Assert.IsTrue(Regex.IsMatch(disposeBody, @"SafeDestroy|DestroyImmediate"),
                "DisposeRuntimeResources deve destruir recursos via SafeDestroy/DestroyImmediate.");

            string onDestroyBody = ExtractMethodBody(codeNoComments, @"\bvoid\s+OnDestroy\s*\(\s*\)\s*\{");
            Assert.IsTrue(Regex.IsMatch(onDestroyBody, @"\bDisposeRuntimeResources\s*\(\s*\)\s*;"),
                "OnDestroy deve chamar DisposeRuntimeResources().");
        }

        [Test]
        public void MotherShipThrusterVfxController_UsesNoPrimitives_AndNoForbiddenUnicodeIcons()
        {
            string source = ReadAssetFile(MothershipVfxRelativePath);
            ScanSource(source, out _, out string codeOnly, out var stringLiterals);

            Assert.IsFalse(Regex.IsMatch(codeOnly, @"\bCreatePrimitive\b|\bPrimitiveType\b"),
                "MotherShipThrusterVfxController nao deve usar CreatePrimitive/PrimitiveType.");

            var violations = new List<string>();
            foreach (var (line, body, isVerbatim) in stringLiterals)
            {
                if (TryFindForbiddenGlyph(body, parseCSharpEscapes: !isVerbatim, out int cp))
                    violations.Add($"MotherShipThrusterVfxController.cs:{line} U+{cp:X4}");
            }

            Assert.IsEmpty(violations,
                "Glifos/escapes Unicode proibidos em MotherShipThrusterVfxController.cs:\n" + string.Join("\n", violations));
        }

        [Test]
        public void SpaceFlightWorld3DController_AttachesMotherShipThrustersToArk_PreservesMaterials_AndDisposesCleanly()
        {
            string source = ReadAssetFile(SpaceFlightControllerRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            string hubsBody = ExtractMethodBody(codeNoComments, @"\bvoid\s+BuildAllOrbitalHubs\s*\(\s*\)\s*\{");
            Match attachMatch = Regex.Match(hubsBody,
                @"\bMotherShipThrusterVfxController\.AttachToPlanetaryMothership\s*\(\s*arkVisual\b");
            Assert.IsTrue(attachMatch.Success,
                "BuildAllOrbitalHubs deve anexar MotherShipThrusterVfxController.AttachToPlanetaryMothership(arkVisual, ...).");

            int arkNameIdx = hubsBody.IndexOf("\"PlanetaryMothership_CentralBase_3D\"", StringComparison.Ordinal);
            Assert.Greater(arkNameIdx, 0, "Nome PlanetaryMothership_CentralBase_3D nao encontrado em BuildAllOrbitalHubs.");
            int spawnStart = hubsBody.LastIndexOf("InstantiateFittedShip(", arkNameIdx, StringComparison.Ordinal);
            Assert.GreaterOrEqual(spawnStart, 0, "InstantiateFittedShip do Ark nao encontrado.");
            string spawnSpan = hubsBody.Substring(spawnStart, arkNameIdx - spawnStart);
            StringAssert.Contains("createdMaterialsOut: _mothershipRuntimeMats", spawnSpan,
                "Spawn do Ark deve preservar createdMaterialsOut: _mothershipRuntimeMats.");
            StringAssert.DoesNotContain("_playerShipRuntimeMats", spawnSpan,
                "Spawn do Ark nao pode compartilhar _playerShipRuntimeMats.");

            Assert.IsFalse(Regex.IsMatch(codeNoComments,
                    @"MotherShipThrusterVfxController\.AttachToPlanetaryMothership\s*\(\s*(?:player|ship|PlayerShipObject)",
                    RegexOptions.IgnoreCase),
                "MotherShipThrusterVfxController nao deve ser anexado ao PlayerShipObject.");

            string clearBody = ExtractMethodBody(codeNoComments, @"\bvoid\s+ClearMothershipRuntimeMaterials\s*\(\s*\)\s*\{");
            Assert.IsTrue(Regex.IsMatch(clearBody, @"_mothershipThrusters\?\.\s*DisposeRuntimeResources\s*\(\s*\)\s*;"),
                "ClearMothershipRuntimeMaterials deve chamar _mothershipThrusters?.DisposeRuntimeResources();");
        }

        [Test]
        public void SpaceFlightWorld3DController_UpdatesReactorAndThreatState_AndMovesEngineLightAftInElectricBlue()
        {
            string source = ReadAssetFile(SpaceFlightControllerRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            Assert.IsTrue(Regex.IsMatch(codeNoComments, @"\bApplyReactorAndThreatState\s*\("),
                "SpaceFlightWorld3DController deve chamar ApplyReactorAndThreatState(...).");

            string hubsBody = ExtractMethodBody(codeNoComments, @"\bvoid\s+BuildAllOrbitalHubs\s*\(\s*\)\s*\{");
            int lightIdx = hubsBody.IndexOf("\"CentralBaseEngineLight\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(lightIdx, 0, "CentralBaseEngineLight nao encontrada em BuildAllOrbitalHubs.");
            int endIdx = hubsBody.IndexOf("BuildRingLine(", lightIdx, StringComparison.Ordinal);
            if (endIdx < 0) endIdx = hubsBody.Length;
            string lightBlock = hubsBody.Substring(lightIdx, endIdx - lightIdx);

            Match posMatch = Regex.Match(lightBlock,
                @"\.localPosition\s*=\s*new\s+Vector3\s*\(\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*\)");
            Assert.IsTrue(posMatch.Success, "localPosition de CentralBaseEngineLight nao encontrada.");
            float lightZ = ParseInvariantFloat(posMatch.Groups[3].Value);
            Assert.Less(lightZ, -175f,
                $"CentralBaseEngineLight deve ficar atras do casco (z < -175f), encontrado z={lightZ}f.");

            Match inlineColor = Regex.Match(lightBlock,
                @"\.color\s*=\s*new\s+Color\s*\(\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?");
            ParsedColor lightColor;
            if (inlineColor.Success)
            {
                lightColor = new ParsedColor
                {
                    R = ParseInvariantFloat(inlineColor.Groups[1].Value),
                    G = ParseInvariantFloat(inlineColor.Groups[2].Value),
                    B = ParseInvariantFloat(inlineColor.Groups[3].Value),
                    A = 1f
                };
            }
            else
            {
                Match colorVar = Regex.Match(lightBlock, @"\.color\s*=\s*([A-Za-z_]\w*)\s*;");
                Assert.IsTrue(colorVar.Success, "Atribuicao de cor de CentralBaseEngineLight nao encontrada.");
                lightColor = ParseColorInitializer(codeNoComments, Regex.Escape(colorVar.Groups[1].Value));
            }

            AssertStrictlyBlueDominant(lightColor, "CentralBaseEngineLight.color");
        }

        [Test]
        public void HangarIdleJetTurbineController_RoutesArkPlanetaryToIonCryoJet()
        {
            string source = ReadAssetFile(HangarControllerRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            string methodBody = ExtractMethodBody(codeNoComments, @"\bResolvePropulsionStyle\s*\([^)]*\)\s*\{");
            string arkRet = ExtractStackedCaseReturnStatement(methodBody, @"\bcase\s+""ship_anu_ark_planetary""\s*:");

            Assert.IsTrue(Regex.IsMatch(arkRet, @"\b(?:Jet)?PropulsionStyle\.IonCryoJet\b"),
                $"ship_anu_ark_planetary deve usar IonCryoJet (encontrado: '{arkRet}').");
            Assert.IsFalse(arkRet.Contains("SolarPlasmaJet"),
                "ship_anu_ark_planetary nao deve mais usar SolarPlasmaJet.");
            Assert.IsFalse(arkRet.Contains("AfterburnerJet"),
                "ship_anu_ark_planetary nao deve usar AfterburnerJet.");
        }

        [Test]
        public void HangarIdleJetTurbineController_DefinesEightSymmetricArkNozzles_InsideLipAndPlugDepth()
        {
            string source = ReadAssetFile(HangarControllerRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            string resolveBody = ExtractMethodBody(codeNoComments, @"\bResolveNozzleSpecs\s*\([^)]*\)\s*\{");
            string switchBody = ExtractMethodBody(resolveBody, @"\bswitch\s*\(\s*id\s*\)\s*\{");
            string arkArm = ExtractSwitchCaseArm(switchBody, @"\bcase\s+""ship_anu_ark_planetary""\s*:");

            var specs = ParseHangarNozzleSpecs(arkArm);
            Assert.AreEqual(8, specs.Count,
                $"ship_anu_ark_planetary no hangar deve definir exatamente 8 bocais (encontrados: {specs.Count}).");

            var bySlot = new Dictionary<string, ParsedHangarNozzleSpec>(StringComparer.Ordinal);
            foreach (var s in specs)
            {
                Assert.Less(s.Nz, -0.90f, $"Bocal Ark ({s.Nx},{s.Ny},{s.Nz}) deve apontar em -Z.");
                Assert.Greater(s.RadiusFrac, 0f, "RadiusFrac deve ser positivo.");
                Assert.Greater(s.InnerRecessFrac, 0f, "InnerRecessFrac deve ser positivo.");

                string side = s.Nx < 0f ? "Port" : "Stbd";
                string row = s.Ny > -0.10f ? "Upper" : "Lower";
                string col = Math.Abs(s.Nx) < 0.20f ? "Inner" : "Outer";
                string key = $"{side}_{row}_{col}";
                Assert.IsFalse(bySlot.ContainsKey(key), $"Slot duplicado no hangar: {key}.");
                bySlot[key] = s;
            }

            AssertSymmetricPair("Hangar.Upper_Inner",
                bySlot["Port_Upper_Inner"].Nx, bySlot["Port_Upper_Inner"].Ny, bySlot["Port_Upper_Inner"].Nz,
                bySlot["Stbd_Upper_Inner"].Nx, bySlot["Stbd_Upper_Inner"].Ny, bySlot["Stbd_Upper_Inner"].Nz);
            AssertSymmetricPair("Hangar.Upper_Outer",
                bySlot["Port_Upper_Outer"].Nx, bySlot["Port_Upper_Outer"].Ny, bySlot["Port_Upper_Outer"].Nz,
                bySlot["Stbd_Upper_Outer"].Nx, bySlot["Stbd_Upper_Outer"].Ny, bySlot["Stbd_Upper_Outer"].Nz);
            AssertSymmetricPair("Hangar.Lower_Inner",
                bySlot["Port_Lower_Inner"].Nx, bySlot["Port_Lower_Inner"].Ny, bySlot["Port_Lower_Inner"].Nz,
                bySlot["Stbd_Lower_Inner"].Nx, bySlot["Stbd_Lower_Inner"].Ny, bySlot["Stbd_Lower_Inner"].Nz);
            AssertSymmetricPair("Hangar.Lower_Outer",
                bySlot["Port_Lower_Outer"].Nx, bySlot["Port_Lower_Outer"].Ny, bySlot["Port_Lower_Outer"].Nz,
                bySlot["Stbd_Lower_Outer"].Nx, bySlot["Stbd_Lower_Outer"].Ny, bySlot["Stbd_Lower_Outer"].Nz);

            // InnerRecessFrac strictly shallower than Blender plug depths (0.00658 / 0.00857 / 0.00549 / 0.00620)
            Assert.Less(bySlot["Port_Upper_Inner"].InnerRecessFrac, 0.00658f);
            Assert.Less(bySlot["Stbd_Upper_Inner"].InnerRecessFrac, 0.00658f);
            Assert.Less(bySlot["Port_Upper_Outer"].InnerRecessFrac, 0.00857f);
            Assert.Less(bySlot["Stbd_Upper_Outer"].InnerRecessFrac, 0.00857f);
            Assert.Less(bySlot["Port_Lower_Inner"].InnerRecessFrac, 0.00549f);
            Assert.Less(bySlot["Stbd_Lower_Inner"].InnerRecessFrac, 0.00549f);
            Assert.Less(bySlot["Port_Lower_Outer"].InnerRecessFrac, 0.00620f);
            Assert.Less(bySlot["Stbd_Lower_Outer"].InnerRecessFrac, 0.00620f);

            // RadiusFrac strictly inside each Blender innerLipAp (mid: 0.03553 / 0.03144 / 0.03528 / 0.02821)
            Assert.Less(bySlot["Port_Upper_Inner"].RadiusFrac, 0.03553f);
            Assert.Less(bySlot["Stbd_Upper_Inner"].RadiusFrac, 0.03553f);
            Assert.Less(bySlot["Port_Upper_Outer"].RadiusFrac, 0.03144f);
            Assert.Less(bySlot["Stbd_Upper_Outer"].RadiusFrac, 0.03144f);
            Assert.Less(bySlot["Port_Lower_Inner"].RadiusFrac, 0.03528f);
            Assert.Less(bySlot["Stbd_Lower_Inner"].RadiusFrac, 0.03528f);
            Assert.Less(bySlot["Port_Lower_Outer"].RadiusFrac, 0.02821f);
            Assert.Less(bySlot["Stbd_Lower_Outer"].RadiusFrac, 0.02821f);
        }

        [Test]
        public void ThrusterShaders_DefineAftConeRearViewSurvivalTerm()
        {
            string hangarRaw = ReadAssetFile("Resources/Shaders/VFX/VFX_HangarJetTurbineIdle.shader");
            ScanSource(hangarRaw, out string hangarShader, out _, out _);

            string idleBody = ExtractMethodBody(hangarShader, @"\bhalf4\s+fragIdlePlume\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(idleBody, @"TransformObjectToWorldDir\s*\(\s*float3\s*\(\s*0\.0\s*,\s*0\.0\s*,\s*-1\.0\s*\)\s*,\s*true\s*\)"),
                "fragIdlePlume deve projetar o eixo de exaustao -Z para world space.");
            Assert.IsTrue(
                Regex.IsMatch(idleBody, @"\bhalf\s+aftCone\s*=\s*\(half\)\s*smoothstep\s*\(\s*0\.18\s*,\s*0\.92\s*,\s*axisAlign\s*\)\s*;"),
                "fragIdlePlume deve calcular aftCone = smoothstep(0.18, 0.92, axisAlign).");
            Assert.IsTrue(Regex.IsMatch(idleBody, @"\baxialFill\s*=\s*aftCone\b"),
                "fragIdlePlume deve alimentar axialFill com aftCone.");
            Assert.IsTrue(Regex.IsMatch(idleBody, @"\bfacingEff\s*=\s*max\s*\(\s*facing\s*,\s*aftCone\b"),
                "fragIdlePlume deve sustentar facingEff com aftCone em visao traseira.");

            string hazeBody = ExtractMethodBody(hangarShader, @"\bhalf4\s+fragHeatHaze\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(hazeBody, @"\bhalf\s+aftCone\s*=\s*\(half\)\s*smoothstep\s*\(\s*0\.18\s*,\s*0\.92\s*,\s*axisAlign\s*\)\s*;"),
                "fragHeatHaze deve calcular aftCone = smoothstep(0.18, 0.92, axisAlign).");
            Assert.IsTrue(Regex.IsMatch(hazeBody, @"\baxialHaze\s*=\s*aftCone\b"),
                "fragHeatHaze deve alimentar axialHaze com aftCone.");

            string spaceRaw = ReadAssetFile("Resources/Shaders/VFX/VFX_SpaceThrusterPlume.shader");
            ScanSource(spaceRaw, out string spaceShader, out _, out _);

            string spaceFragBody = ExtractMethodBody(spaceShader, @"\bhalf4\s+frag\s*\([^)]*\)\s*:\s*SV_Target\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(spaceFragBody, @"TransformObjectToWorldDir\s*\(\s*float3\s*\(\s*0\.0\s*,\s*-1\.0\s*,\s*0\.0\s*\)\s*,\s*true\s*\)"),
                "VFX_SpaceThrusterPlume.frag deve projetar o eixo de exaustao do cone para world space.");
            Assert.IsTrue(
                Regex.IsMatch(spaceFragBody, @"\bhalf\s+aftCone\s*=\s*\(half\)\s*smoothstep\s*\(\s*0\.18\s*,\s*0\.92\s*,\s*axisAlign\s*\)\s*;"),
                "VFX_SpaceThrusterPlume.frag deve calcular aftCone = smoothstep(0.18, 0.92, axisAlign).");
            Assert.IsTrue(Regex.IsMatch(spaceFragBody, @"\baxialFill\s*=\s*aftCone\b"),
                "VFX_SpaceThrusterPlume.frag deve alimentar axialFill com aftCone.");
            Assert.IsTrue(Regex.IsMatch(spaceFragBody, @"\bfacingEff\s*=\s*max\s*\(\s*facing\s*,\s*aftCone\b"),
                "VFX_SpaceThrusterPlume.frag deve sustentar facingEff com aftCone em visao traseira.");
        }

        [Test]
        public void FleetBattle_AttachesMotherShipThrustersToArk_AndDrivesExternally()
        {
            string raw = ReadAssetFile("Scripts/Presentation/SpaceFlightWorld3DController.FleetBattle.cs");
            ScanSource(raw, out string codeNoComments, out _, out _);

            string spawnBody = ExtractMethodBody(codeNoComments, @"\bint\s+SpawnArmadaFleetShip\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(spawnBody, @"SpaceFlightPhysicsWorld\.PlanetaryMothershipShipId"),
                "SpawnArmadaFleetShip deve identificar a Arca via SpaceFlightPhysicsWorld.PlanetaryMothershipShipId.");
            Assert.IsTrue(
                Regex.IsMatch(spawnBody, @"arkThrusters\s*=\s*MotherShipThrusterVfxController\.AttachToPlanetaryMothership\s*\(\s*fitted\s*,\s*visualRadius\s*\)\s*;"),
                "SpawnArmadaFleetShip deve anexar MotherShipThrusterVfxController.AttachToPlanetaryMothership(fitted, visualRadius).");
            Assert.IsTrue(
                Regex.IsMatch(spawnBody, @"arkThrusters\.ExternalStepDriven\s*=\s*true\s*;"),
                "SpawnArmadaFleetShip deve marcar arkThrusters.ExternalStepDriven = true.");
        }

        [Test]
        public void SpaceFlightWorld3DController_SyncsPlayerArkEightNozzles_AndPreservesCosmicBaseMeasuredOffsets()
        {
            string raw = ReadAssetFile(SpaceFlightControllerRelativePath);
            ScanSource(raw, out string codeNoComments, out _, out _);

            string recalBody = ExtractMethodBody(codeNoComments, @"\bvoid\s+RecalibrateShipMuzzlesAndThrustersToBounds\s*\([^)]*\)\s*\{");
            Assert.IsTrue(Regex.IsMatch(recalBody, @"\bbool\s+isMeasuredCosmicBase\b"),
                "RecalibrateShipMuzzlesAndThrustersToBounds deve preservar flag isMeasuredCosmicBase.");
            StringAssert.Contains("\"ship_cosmic_base\"", recalBody,
                "isMeasuredCosmicBase deve detectar ship_cosmic_base.");
            StringAssert.Contains("CenterMainNozzleOffset * measuredScale", recalBody,
                "Offsets medidos de ship_cosmic_base devem preservar CenterMainNozzleOffset.");
            StringAssert.Contains("CenterLowerNozzleOffset * measuredScale", recalBody,
                "Offsets medidos de ship_cosmic_base devem preservar CenterLowerNozzleOffset.");
            StringAssert.Contains("PortRearNozzleOffset * measuredScale", recalBody,
                "Offsets medidos de ship_cosmic_base devem preservar PortRearNozzleOffset.");
            StringAssert.Contains("StarboardRearNozzleOffset * measuredScale", recalBody,
                "Offsets medidos de ship_cosmic_base devem preservar StarboardRearNozzleOffset.");

            int syncCalls = Regex.Matches(recalBody, @"\bSyncPlayerArkThrusterMode\s*\(\s*activeShipId\s*,\s*activeDef\s*\)\s*;").Count;
            Assert.GreaterOrEqual(syncCalls, 2,
                $"RecalibrateShipMuzzlesAndThrustersToBounds deve invocar SyncPlayerArkThrusterMode no fallback e no caminho normal (encontrado: {syncCalls}).");

            string syncBody = ExtractMethodBody(codeNoComments, @"\bvoid\s+SyncPlayerArkThrusterMode\s*\([^)]*\)\s*\{");
            StringAssert.Contains("SpaceFlightPhysicsWorld.PlanetaryMothershipShipId", syncBody,
                "SyncPlayerArkThrusterMode deve detectar a Arca do jogador.");
            Assert.IsTrue(
                Regex.IsMatch(syncBody, @"_playerArkThrusters\s*=\s*MotherShipThrusterVfxController\.AttachToPlanetaryMothership\s*\(\s*arkVisualGo\s*,\s*arkRadius\s*\)\s*;"),
                "SyncPlayerArkThrusterMode deve anexar o conjunto de 8 bocais na Arca do jogador.");
            Assert.IsTrue(
                Regex.IsMatch(syncBody, @"_playerArkThrusters\.ExternalStepDriven\s*=\s*true\s*;"),
                "SyncPlayerArkThrusterMode deve marcar _playerArkThrusters.ExternalStepDriven = true.");
            Assert.IsTrue(
                Regex.IsMatch(syncBody, @"_shipThruster\.gameObject\.SetActive\s*\(\s*false\s*\)") &&
                Regex.IsMatch(syncBody, @"SetPlayerTrailEnabled\s*\(\s*_shipTrail\s*,\s*false\s*\)") &&
                Regex.IsMatch(syncBody, @"_shipEngineLight\.enabled\s*=\s*false\s*;"),
                "SyncPlayerArkThrusterMode deve desligar os 4 propulsores/trilhas/luz legados ao pilotar a Arca.");
            Assert.IsTrue(
                Regex.IsMatch(syncBody, @"_playerArkThrusters\.DisposeRuntimeResources\s*\(\s*\)\s*;") &&
                Regex.IsMatch(syncBody, @"_shipThruster\.gameObject\.SetActive\s*\(\s*true\s*\)") &&
                Regex.IsMatch(syncBody, @"SetPlayerTrailEnabled\s*\(\s*_shipTrail\s*,\s*true\s*\)") &&
                Regex.IsMatch(syncBody, @"_shipEngineLight\.enabled\s*=\s*true\s*;"),
                "SyncPlayerArkThrusterMode deve descartar _playerArkThrusters e reativar os propulsores legados nas demais naves.");
        }

        [Test]
        public void PlayableShipVisualHelper_LowersArkEmissiveOverdrive_To078()
        {
            string raw = ReadAssetFile("Scripts/Presentation/PlayableShipVisualHelper.cs");
            ScanSource(raw, out string codeNoComments, out _, out _);

            string applyBody = ExtractMethodBody(codeNoComments, @"\bvoid\s+ApplyShipMaterials\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(applyBody, @"\bbool\s+isArk\s*=\s*string\.Equals\s*\(\s*def\.ShipId\s*,\s*""ship_anu_ark_planetary"""),
                "ApplyShipMaterials deve identificar ship_anu_ark_planetary via isArk.");

            Match emMatch = Regex.Match(
                applyBody,
                @"mat\.SetColor\s*\(\s*""_EmissionColor""\s*,\s*Color\.white\s*\*\s*\(\s*isArk\s*\?\s*(\d+(?:\.\d+)?)\s*f?\s*:\s*(\d+(?:\.\d+)?)\s*f?\s*\)\s*\)\s*;");
            Assert.IsTrue(emMatch.Success,
                "ApplyShipMaterials deve calibrar _EmissionColor com multiplicador especifico para isArk.");

            float arkMult = ParseInvariantFloat(emMatch.Groups[1].Value);
            float standardMult = ParseInvariantFloat(emMatch.Groups[2].Value);
            Assert.Greater(arkMult, 0f, "Multiplicador emissivo da Arca deve permanecer > 0.");
            Assert.LessOrEqual(arkMult, 0.78f + 0.0001f,
                $"Multiplicador emissivo da Arca deve permanecer <= 0.78f (encontrado {arkMult}f).");
            Assert.Less(arkMult, standardMult,
                $"Multiplicador emissivo da Arca ({arkMult}f) deve ser menor que o padrao ({standardMult}f).");
        }
    }
}
