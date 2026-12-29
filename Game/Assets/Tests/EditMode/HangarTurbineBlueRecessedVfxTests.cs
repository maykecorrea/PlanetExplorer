using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class HangarTurbineBlueRecessedVfxTests
    {
        private const string ControllerRelativePath = "Scripts/Presentation/Vfx/HangarIdleJetTurbineController.cs";
        private const string IdleShaderRelativePath = "Resources/Shaders/VFX/VFX_HangarJetTurbineIdle.shader";
        private const string ParticleShaderRelativePath = "Resources/Shaders/VFX/VFX_HangarJetFlameParticle.shader";

        private struct ParsedColor
        {
            public float R;
            public float G;
            public float B;
            public float A;
        }

        private struct ParsedNozzleSpec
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
            return float.Parse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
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

        private static ParsedColor ParseNamedCSharpColor(string block, string argNamePattern)
        {
            string pattern = @"\b" + argNamePattern + @"\s*:\s*new\s+Color\s*\(\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?(?:\s*,\s*(-?\d+(?:\.\d+)?)f?)?\s*\)";
            Match m = Regex.Match(block, pattern, RegexOptions.IgnoreCase);
            Assert.IsTrue(m.Success, $"Cor '{argNamePattern}' nao encontrada em formato new Color(r, g, b[, a]).");
            return new ParsedColor
            {
                R = ParseInvariantFloat(m.Groups[1].Value),
                G = ParseInvariantFloat(m.Groups[2].Value),
                B = ParseInvariantFloat(m.Groups[3].Value),
                A = m.Groups[4].Success ? ParseInvariantFloat(m.Groups[4].Value) : 1f
            };
        }

        private static ParsedColor ParseShaderDefaultColor(string shaderPropertiesBlock, string propName)
        {
            string pattern = @"\b" + Regex.Escape(propName) + @"\s*\([^)]*,\s*Color\s*\)\s*=\s*\(\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\)";
            Match m = Regex.Match(shaderPropertiesBlock, pattern);
            Assert.IsTrue(m.Success, $"Propriedade Color '{propName}' nao encontrada no bloco Properties do shader.");
            return new ParsedColor
            {
                R = ParseInvariantFloat(m.Groups[1].Value),
                G = ParseInvariantFloat(m.Groups[2].Value),
                B = ParseInvariantFloat(m.Groups[3].Value),
                A = ParseInvariantFloat(m.Groups[4].Value)
            };
        }

        private static void AssertStrictlyBlueDominant(ParsedColor c, string label)
        {
            Assert.Greater(c.B, c.G, $"{label} deve ser estritamente azul-dominante (b > g), obtido r={c.R}, g={c.G}, b={c.B}.");
            Assert.Greater(c.G, c.R, $"{label} deve ser estritamente azul-dominante (g > r), obtido r={c.R}, g={c.G}, b={c.B}.");
        }

        private static List<string> SplitTopLevelArgs(string argList)
        {
            var args = new List<string>();
            int depth = 0;
            int start = 0;
            for (int i = 0; i < argList.Length; i++)
            {
                char ch = argList[i];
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

        private static List<ParsedNozzleSpec> ParseNozzleSpecs(string armText)
        {
            var result = new List<ParsedNozzleSpec>();
            foreach (Match m in Regex.Matches(armText, @"new\s+NozzleSpec\s*\(([^;]*?)\)\s*(?:,|\})", RegexOptions.Singleline))
            {
                var args = SplitTopLevelArgs(m.Groups[1].Value);
                Assert.GreaterOrEqual(args.Count, 5, $"NozzleSpec com argumentos insuficientes: {m.Value}");

                var spec = new ParsedNozzleSpec { PlumeLengthScale = 1f, InnerRecessFrac = 0f };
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

                    string numVal = Regex.Replace(val, @"f$", "", RegexOptions.IgnoreCase);
                    if (name == "nx" || (name == null && idx == 0))
                        spec.Nx = ParseInvariantFloat(numVal);
                    else if (name == "ny" || (name == null && idx == 1))
                        spec.Ny = ParseInvariantFloat(numVal);
                    else if (name == "nz" || (name == null && idx == 2))
                        spec.Nz = ParseInvariantFloat(numVal);
                    else if (name == "radiusFrac" || (name == null && idx == 3))
                        spec.RadiusFrac = ParseInvariantFloat(numVal);
                    else if (name == "plumeLengthScale" || (name == null && idx == 4))
                        spec.PlumeLengthScale = ParseInvariantFloat(numVal);
                    else if (name == "innerRecessFrac" || (name == null && idx == 6))
                        spec.InnerRecessFrac = ParseInvariantFloat(numVal);
                }

                result.Add(spec);
            }

            return result;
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

        private static void AssertBalancedBraces(string text, string fileLabel)
        {
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, $"{fileLabel}: chave '}}' sem abertura correspondente no indice {i}.");
                }
            }

            Assert.AreEqual(0, depth, $"{fileLabel}: chaves '{{}}' desbalanceadas (saldo final {depth}).");
        }

        private static void AssertPositiveRecessZLocalPosition(string codeBlock, string objectName)
        {
            string pattern = @"new\s+GameObject\s*\(\s*""" + Regex.Escape(objectName) + @"""\s*\).*?\.localPosition\s*=\s*new\s+Vector3\s*\(\s*0f?\s*,\s*0f?\s*,\s*([^,\)]+)\s*\)\s*;";
            Match m = Regex.Match(codeBlock, pattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"localPosition de '{objectName}' nao encontrada.");

            string zExpr = m.Groups[1].Value.Trim();
            Assert.IsTrue(
                Regex.IsMatch(zExpr, @"^\+?\s*recessZ\b(?:\s*\*\s*\d+(?:\.\d+)?f?)?$")
                || Regex.IsMatch(zExpr, @"^\+?\s*\d+(?:\.\d+)?f?\s*\*\s*recessZ\b$"),
                $"'{objectName}' deve usar deslocamento positivo '+recessZ' para dentro da cavidade (encontrado z='{zExpr}').");
            Assert.IsFalse(zExpr.StartsWith("-", StringComparison.Ordinal),
                $"'{objectName}' nao pode usar deslocamento negativo em Z (encontrado z='{zExpr}').");
        }

        [Test]
        public void ResolvePropulsionStyle_RoutesSovereignFalconAndDefaultFallbackToIonCryoJet()
        {
            string source = ReadAssetFile(ControllerRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            string methodBody = ExtractMethodBody(codeNoComments, @"\bResolvePropulsionStyle\s*\([^)]*\)\s*\{");

            string sovereignRet = ExtractStackedCaseReturnStatement(methodBody, @"\bcase\s+PlayableShipCatalog\.SovereignShipId\s*:");
            Assert.IsTrue(Regex.IsMatch(sovereignRet, @"\b(?:Jet)?PropulsionStyle\.IonCryoJet\b"),
                $"SovereignShipId (ANU-00) deve usar IonCryoJet (encontrado: '{sovereignRet}').");
            Assert.IsFalse(sovereignRet.Contains("AfterburnerJet"),
                "SovereignShipId (ANU-00) nao deve usar AfterburnerJet.");

            string falconRet = ExtractStackedCaseReturnStatement(methodBody, @"\bcase\s+PlayableShipCatalog\.FalconShipId\s*:");
            Assert.IsTrue(Regex.IsMatch(falconRet, @"\b(?:Jet)?PropulsionStyle\.IonCryoJet\b"),
                $"FalconShipId (XF-01) deve usar IonCryoJet (encontrado: '{falconRet}').");
            Assert.IsFalse(falconRet.Contains("AfterburnerJet"),
                "FalconShipId (XF-01) nao deve usar AfterburnerJet.");

            string defaultArm = ExtractSwitchCaseArm(methodBody, @"\bdefault\s*:");
            Match ternary = Regex.Match(defaultArm, @"ArchonArmada\s*\?\s*([^:]+):\s*([^;]+);");
            Assert.IsTrue(ternary.Success, "Fallback default deve distinguir ArchonArmada do fallback padrao.");
            string nonArchonExpr = ternary.Groups[2].Value.Trim();
            Assert.IsTrue(Regex.IsMatch(nonArchonExpr, @"\b(?:Jet)?PropulsionStyle\.IonCryoJet\b"),
                $"Fallback default nao-Archon deve usar IonCryoJet (encontrado: '{nonArchonExpr}').");
            Assert.IsFalse(nonArchonExpr.Contains("AfterburnerJet"),
                "Fallback default nao-Archon nao deve usar AfterburnerJet.");
        }

        [Test]
        public void IonCryoJetPalette_IsStrictlyBlueDominant_WithAcesAntiWhiteoutAndLowSmokeAlpha()
        {
            string source = ReadAssetFile(ControllerRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            string methodBody = ExtractMethodBody(codeNoComments, @"\bResolvePalette\s*\([^)]*\)\s*\{");
            string switchBody = ExtractMethodBody(methodBody, @"\bswitch\s*\(\s*style\s*\)\s*\{");
            string ionArm = ExtractSwitchCaseArm(switchBody, @"\bcase\s+(?:Jet)?PropulsionStyle\.IonCryoJet\s*:");

            ParsedColor coreHdr = ParseNamedCSharpColor(ionArm, "coreHdr");
            ParsedColor outerHdr = ParseNamedCSharpColor(ionArm, "outerHdr");
            ParsedColor wakeHdr = ParseNamedCSharpColor(ionArm, "wakeHdr");
            ParsedColor machHdr = ParseNamedCSharpColor(ionArm, "machHdr");
            ParsedColor lightColor = ParseNamedCSharpColor(ionArm, "lightColor");
            ParsedColor smokeMid = ParseNamedCSharpColor(ionArm, "smokeMid(?:Color)?");

            AssertStrictlyBlueDominant(coreHdr, "IonCryoJet.CoreHdr");
            AssertStrictlyBlueDominant(outerHdr, "IonCryoJet.OuterHdr");
            AssertStrictlyBlueDominant(wakeHdr, "IonCryoJet.WakeHdr");
            AssertStrictlyBlueDominant(machHdr, "IonCryoJet.MachHdr");
            AssertStrictlyBlueDominant(lightColor, "IonCryoJet.LightColor");
            AssertStrictlyBlueDominant(smokeMid, "IonCryoJet.SmokeMid");

            Assert.LessOrEqual(coreHdr.R, 0.45f,
                $"IonCryoJet.CoreHdr.r deve ser <= 0.45f para evitar whiteout no ACES (encontrado {coreHdr.R}f).");

            Match smokeAlphaMatch = Regex.Match(ionArm, @"\bsmokeAlpha\s*:\s*(\d+(?:\.\d+)?)f?");
            Assert.IsTrue(smokeAlphaMatch.Success, "Parametro smokeAlpha nao encontrado em IonCryoJet.");
            float smokeAlpha = ParseInvariantFloat(smokeAlphaMatch.Groups[1].Value);
            Assert.Greater(smokeAlpha, 0f, "IonCryoJet.SmokeAlpha deve ser > 0f.");
            Assert.LessOrEqual(smokeAlpha, 0.16f,
                $"IonCryoJet.SmokeAlpha deve ser <= 0.16f (encontrado {smokeAlpha}f).");
        }

        [Test]
        public void NozzleSpecs_DefineInnerRecessFrac_WithBlenderMeasuredSovereignAndRecessedFalcon()
        {
            string source = ReadAssetFile(ControllerRelativePath);
            ScanSource(source, out string codeNoComments, out _, out _);

            string specStruct = ExtractMethodBody(codeNoComments, @"\bstruct\s+NozzleSpec\b");
            Assert.IsTrue(Regex.IsMatch(specStruct, @"\bpublic\s+readonly\s+float\s+InnerRecessFrac\s*;"),
                "NozzleSpec deve definir 'public readonly float InnerRecessFrac;'.");

            string resolveBody = ExtractMethodBody(codeNoComments, @"\bResolveNozzleSpecs\s*\([^)]*\)\s*\{");
            string switchBody = ExtractMethodBody(resolveBody, @"\bswitch\s*\(\s*id\s*\)\s*\{");

            string sovereignArm = ExtractSwitchCaseArm(switchBody, @"\bcase\s+PlayableShipCatalog\.SovereignShipId\s*:");
            var sovereignSpecs = ParseNozzleSpecs(sovereignArm);
            Assert.AreEqual(4, sovereignSpecs.Count,
                $"SovereignShipId (ANU-00) deve definir exatamente 4 bocais (encontrados: {sovereignSpecs.Count}).");

            int foundUpper = 0, foundLower = 0, foundPort = 0, foundStarboard = 0;
            ParsedNozzleSpec portSpec = default;
            ParsedNozzleSpec starboardSpec = default;

            foreach (var spec in sovereignSpecs)
            {
                Assert.GreaterOrEqual(spec.InnerRecessFrac, 0.035f,
                    $"ANU-00 nozzle ({spec.Nx},{spec.Ny},{spec.Nz}): InnerRecessFrac deve ser >= 0.035f (encontrado {spec.InnerRecessFrac}f).");
                Assert.LessOrEqual(spec.InnerRecessFrac, 0.064f,
                    $"ANU-00 nozzle ({spec.Nx},{spec.Ny},{spec.Nz}): InnerRecessFrac deve ser <= 0.064f (encontrado {spec.InnerRecessFrac}f).");
                Assert.Greater(spec.RadiusFrac, 0f, "RadiusFrac deve ser positivo.");

                if (Math.Abs(spec.Nx) < 0.05f && spec.Ny > 0.05f)
                {
                    foundUpper++;
                    Assert.Less(spec.InnerRecessFrac, 0.059f,
                        $"CenterUpper InnerRecessFrac ({spec.InnerRecessFrac}f) excede profundidade da parede traseira (0.059f).");
                    Assert.Less(spec.RadiusFrac, 0.084f,
                        $"CenterUpper RadiusFrac ({spec.RadiusFrac}f) deve ficar dentro da abertura interna (0.084f).");
                }
                else if (Math.Abs(spec.Nx) < 0.05f && spec.Ny < 0f)
                {
                    foundLower++;
                    Assert.Less(spec.InnerRecessFrac, 0.046f,
                        $"CenterLower InnerRecessFrac ({spec.InnerRecessFrac}f) excede profundidade da parede traseira (0.046f).");
                    Assert.Less(spec.RadiusFrac, 0.065f,
                        $"CenterLower RadiusFrac ({spec.RadiusFrac}f) deve ficar dentro da abertura interna (0.065f).");
                }
                else if (spec.Nx < -0.2f)
                {
                    foundPort++;
                    portSpec = spec;
                    Assert.Less(spec.InnerRecessFrac, 0.067f,
                        $"PortWing InnerRecessFrac ({spec.InnerRecessFrac}f) excede profundidade da parede traseira (0.067f).");
                    Assert.Less(spec.RadiusFrac, 0.084f,
                        $"PortWing RadiusFrac ({spec.RadiusFrac}f) deve ficar dentro da abertura interna (0.084f).");
                }
                else if (spec.Nx > 0.2f)
                {
                    foundStarboard++;
                    starboardSpec = spec;
                    Assert.Less(spec.InnerRecessFrac, 0.067f,
                        $"StarboardWing InnerRecessFrac ({spec.InnerRecessFrac}f) excede profundidade da parede traseira (0.067f).");
                    Assert.Less(spec.RadiusFrac, 0.0845f,
                        $"StarboardWing RadiusFrac ({spec.RadiusFrac}f) deve ficar dentro da abertura interna (0.0845f).");
                }
            }

            Assert.AreEqual(1, foundUpper, "ANU-00 deve ter exatamente 1 bocal CenterUpper.");
            Assert.AreEqual(1, foundLower, "ANU-00 deve ter exatamente 1 bocal CenterLower.");
            Assert.AreEqual(1, foundPort, "ANU-00 deve ter exatamente 1 bocal PortWing.");
            Assert.AreEqual(1, foundStarboard, "ANU-00 deve ter exatamente 1 bocal StarboardWing.");
            Assert.LessOrEqual(Math.Abs(Math.Abs(portSpec.Nx) - 0.3855f), 0.002f,
                $"PortWing |x| ({Math.Abs(portSpec.Nx)}f) deve estar a <= 0.002f de 0.3855f.");
            Assert.LessOrEqual(Math.Abs(Math.Abs(starboardSpec.Nx) - 0.3855f), 0.002f,
                $"StarboardWing |x| ({Math.Abs(starboardSpec.Nx)}f) deve estar a <= 0.002f de 0.3855f.");

            string falconArm = ExtractSwitchCaseArm(switchBody, @"\bcase\s+PlayableShipCatalog\.FalconShipId\s*:");
            var falconSpecs = ParseNozzleSpecs(falconArm);
            Assert.AreEqual(2, falconSpecs.Count,
                $"FalconShipId (XF-01) deve definir exatamente 2 bocais (encontrados: {falconSpecs.Count}).");

            int foundEast = 0, foundWest = 0;
            for (int i = 0; i < falconSpecs.Count; i++)
            {
                var spec = falconSpecs[i];
                Assert.GreaterOrEqual(spec.InnerRecessFrac, 0.070f,
                    $"FalconShipId bocal [{i}] deve ter InnerRecessFrac >= 0.070f (encontrado {spec.InnerRecessFrac}f).");
                Assert.LessOrEqual(spec.InnerRecessFrac, 0.088f,
                    $"FalconShipId bocal [{i}] deve ter InnerRecessFrac <= 0.088f (encontrado {spec.InnerRecessFrac}f).");
                Assert.Greater(spec.RadiusFrac, 0f, $"FalconShipId bocal [{i}] RadiusFrac deve ser positivo.");
                Assert.LessOrEqual(spec.RadiusFrac, 0.047f,
                    $"FalconShipId bocal [{i}] RadiusFrac deve ser <= 0.047f para caber no fundo do bocal (encontrado {spec.RadiusFrac}f).");

                if (spec.Nx > -0.15f)
                {
                    foundEast++;
                    Assert.Less(spec.InnerRecessFrac, 0.0926f,
                        $"Falcon East InnerRecessFrac ({spec.InnerRecessFrac}f) excede profundidade da cavidade (0.0926f).");
                    Assert.Less(spec.RadiusFrac, 0.0484f,
                        $"Falcon East RadiusFrac ({spec.RadiusFrac}f) excede raio do fundo (0.0484f).");
                    Assert.Less(spec.RadiusFrac, 0.0580f,
                        $"Falcon East RadiusFrac ({spec.RadiusFrac}f) excede abertura interna da borda (0.0580f).");
                }
                else if (spec.Nx < -0.25f)
                {
                    foundWest++;
                    Assert.Less(spec.InnerRecessFrac, 0.0952f,
                        $"Falcon West InnerRecessFrac ({spec.InnerRecessFrac}f) excede profundidade da cavidade (0.0952f).");
                    Assert.Less(spec.RadiusFrac, 0.0480f,
                        $"Falcon West RadiusFrac ({spec.RadiusFrac}f) excede raio do fundo (0.0480f).");
                    Assert.Less(spec.RadiusFrac, 0.0597f,
                        $"Falcon West RadiusFrac ({spec.RadiusFrac}f) excede abertura interna da borda (0.0597f).");
                }
            }

            Assert.AreEqual(1, foundEast, "FalconShipId (XF-01) deve ter exatamente 1 bocal Leste.");
            Assert.AreEqual(1, foundWest, "FalconShipId (XF-01) deve ter exatamente 1 bocal Oeste.");
        }

        [Test]
        public void Controller_RecessesAllCoreLayersInsideThroat_WithNoPrimitivesAndNoForbiddenUnicodeIcons()
        {
            string source = ReadAssetFile(ControllerRelativePath);
            ScanSource(source, out string codeNoComments, out string codeOnly, out var stringLiterals);

            string buildBody = ExtractMethodBody(codeNoComments, @"\bvoid\s+Build\s*\([^)]*\)\s*\{");
            Assert.IsTrue(Regex.IsMatch(buildBody, @"\brecessZ\s*=\s*[A-Za-z_]\w*\.InnerRecessFrac\s*\*\s*fitRadius\s*;"),
                "Build deve calcular recessZ positivo como InnerRecessFrac * fitRadius.");

            AssertPositiveRecessZLocalPosition(buildBody, "TurbineIrisDisc");
            AssertPositiveRecessZLocalPosition(buildBody, "IdleJetPlume");
            AssertPositiveRecessZLocalPosition(buildBody, "InnerPilotCore");
            AssertPositiveRecessZLocalPosition(buildBody, "HeatHazeEnvelope");

            string fireBody = ExtractMethodBody(codeNoComments, @"\bCreateJetFirePs\s*\([^)]*\)\s*\{");
            AssertPositiveRecessZLocalPosition(fireBody, "IdleJetFirePs");

            string embersBody = ExtractMethodBody(codeNoComments, @"\bCreateJetEmbersPs\s*\([^)]*\)\s*\{");
            AssertPositiveRecessZLocalPosition(embersBody, "IdleJetEmbersPs");

            string smokeBody = ExtractMethodBody(codeNoComments, @"\bCreateJetSmokePs\s*\([^)]*\)\s*\{");

            Assert.IsFalse(Regex.IsMatch(buildBody, @"-\s*0*\.012\s*f?\s*\*\s*fitRadius\b|-\s*fitRadius\s*\*\s*0*\.012\s*f?"),
                "Build nao deve mais empurrar disco/pluma para fora com -0.012f * fitRadius.");
            Assert.IsFalse(Regex.IsMatch(fireBody, @"-\s*0*\.22\s*f?\s*\*\s*nozzleRadius\b|-\s*nozzleRadius\s*\*\s*0*\.22\s*f?"),
                "IdleJetFirePs nao deve mais nascer fora da garganta em -0.22f * nozzleRadius.");
            Assert.IsFalse(Regex.IsMatch(embersBody, @"-\s*0*\.20\s*f?\s*\*\s*nozzleRadius\b|-\s*nozzleRadius\s*\*\s*0*\.20\s*f?"),
                "IdleJetEmbersPs nao deve mais nascer fora da garganta em -0.20f * nozzleRadius.");
            Assert.IsFalse(Regex.IsMatch(smokeBody, @"-\s*0*\.85\s*f?\s*\*\s*nozzleRadius\b|-\s*nozzleRadius\s*\*\s*0*\.85\s*f?"),
                "IdleJetSmokePs nao deve mais nascer em -0.85f * nozzleRadius.");

            Assert.IsFalse(Regex.IsMatch(codeOnly, @"\bCreatePrimitive\b|\bPrimitiveType\b"),
                "HangarIdleJetTurbineController nao deve usar CreatePrimitive/PrimitiveType.");

            var violations = new List<string>();
            foreach (var (line, body, isVerbatim) in stringLiterals)
            {
                if (TryFindForbiddenGlyph(body, parseCSharpEscapes: !isVerbatim, out int cp))
                    violations.Add($"HangarIdleJetTurbineController.cs:{line} U+{cp:X4}");
            }

            Assert.IsEmpty(violations,
                "Glifos/escapes Unicode proibidos em HangarIdleJetTurbineController.cs:\n" + string.Join("\n", violations));
        }

        [Test]
        public void Shaders_AreBalancedSrpBatcherBlueDominantParallax_AndPreserveLightShaft()
        {
            string idleRaw = ReadAssetFile(IdleShaderRelativePath);
            string particleRaw = ReadAssetFile(ParticleShaderRelativePath);

            ScanSource(idleRaw, out string idleNoComments, out _, out _);
            ScanSource(particleRaw, out string particleNoComments, out _, out _);

            ValidateCommonShaderInvariants(idleNoComments, "VFX_HangarJetTurbineIdle.shader");
            ValidateCommonShaderInvariants(particleNoComments, "VFX_HangarJetFlameParticle.shader");

            // Idle turbine shader invariants
            string idleProps = ExtractMethodBody(idleNoComments, @"\bProperties\s*\{");
            ParsedColor idleCore = ParseShaderDefaultColor(idleProps, "_CoreColor");
            ParsedColor idleOuter = ParseShaderDefaultColor(idleProps, "_OuterColor");
            ParsedColor idleWake = ParseShaderDefaultColor(idleProps, "_WakeColor");
            ParsedColor idleMach = ParseShaderDefaultColor(idleProps, "_MachColor");

            AssertStrictlyBlueDominant(idleCore, "IdleShader._CoreColor");
            AssertStrictlyBlueDominant(idleOuter, "IdleShader._OuterColor");
            AssertStrictlyBlueDominant(idleWake, "IdleShader._WakeColor");
            AssertStrictlyBlueDominant(idleMach, "IdleShader._MachColor");
            Assert.LessOrEqual(idleCore.R, 0.45f,
                $"IdleShader._CoreColor.r deve ser <= 0.45f (encontrado {idleCore.R}).");

            Assert.IsTrue(Regex.IsMatch(idleProps, @"\b_RecessDepth\b"),
                "VFX_HangarJetTurbineIdle.shader deve expor _RecessDepth em Properties.");
            string idleCbuffer = ExtractCBufferBody(idleNoComments, "VFX_HangarJetTurbineIdle.shader");
            Assert.IsTrue(Regex.IsMatch(idleCbuffer, @"\b_RecessDepth\b"),
                "VFX_HangarJetTurbineIdle.shader deve declarar _RecessDepth dentro de CBUFFER_START(UnityPerMaterial).");

            string irisBody = ExtractMethodBody(idleNoComments, @"\bfragTurbineIris\s*\([^)]*\)\s*\{");
            Assert.IsTrue(Regex.IsMatch(irisBody, @"\b_RecessDepth\b"),
                "fragTurbineIris deve aplicar deslocamento de paralaxe usando _RecessDepth.");
            Assert.IsTrue(Regex.IsMatch(irisBody, @"\bpInner\b") && Regex.IsMatch(irisBody, @"TransformWorldToObjectDir|GetWorldSpaceViewDir|viewDirOS"),
                "fragTurbineIris deve projetar a cavidade interna com paralaxe dependente da direcao da camera.");

            string plumeBody = ExtractMethodBody(idleNoComments, @"\bfragIdlePlume\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(plumeBody, @"smoothstep\s*\(\s*0\.0+h?\s*,\s*0\.14h?\s*,\s*(?:\(\s*half\s*\)\s*)?axial\s*\)"),
                "fragIdlePlume deve suavizar a entrada na garganta com smoothstep(0.0, 0.14, axial).");

            // Particle shader invariants
            string particleProps = ExtractMethodBody(particleNoComments, @"\bProperties\s*\{");
            ParsedColor psCore = ParseShaderDefaultColor(particleProps, "_CoreColor");
            ParsedColor psMid = ParseShaderDefaultColor(particleProps, "_MidColor");
            ParsedColor psTip = ParseShaderDefaultColor(particleProps, "_TipColor");

            AssertStrictlyBlueDominant(psCore, "ParticleShader._CoreColor");
            AssertStrictlyBlueDominant(psMid, "ParticleShader._MidColor");
            AssertStrictlyBlueDominant(psTip, "ParticleShader._TipColor");
            Assert.LessOrEqual(psCore.R, 0.45f,
                $"ParticleShader._CoreColor.r deve ser <= 0.45f (encontrado {psCore.R}).");

            Assert.IsFalse(particleNoComments.Contains("floor(IN.positionWS"),
                "VFX_HangarJetFlameParticle.shader nao deve usar floor(IN.positionWS) que cria saltos em blocos.");

            string fragBody = ExtractMethodBody(particleNoComments, @"\bfrag\s*\([^)]*\)\s*:\s*SV_Target\s*\{");
            Assert.IsTrue(Regex.IsMatch(particleRaw, @"LightShaft"),
                "VFX_HangarJetFlameParticle.shader deve preservar a documentacao/modo LightShaft (_Mode == 3).");
            Match mode25 = Regex.Match(fragBody, @"else\s+if\s*\(\s*_Mode\s*<\s*2\.5\s*\)");
            Assert.IsTrue(mode25.Success, "Branch '_Mode < 2.5' ausente antes do branch LightShaft (_Mode == 3).");
            Match elseAfter25 = Regex.Match(fragBody.Substring(mode25.Index + mode25.Length), @"\}\s*else\s*\{");
            Assert.IsTrue(elseAfter25.Success, "Branch 'else' para _Mode == 3 (LightShaft) ausente.");
            int shaftOpenIdx = mode25.Index + mode25.Length + elseAfter25.Index + elseAfter25.Value.LastIndexOf('{');
            string shaftBlock = ExtractBraceBlock(fragBody, shaftOpenIdx);
            Assert.IsTrue(
                shaftBlock.Contains("topFade") && shaftBlock.Contains("bottomFade")
                && shaftBlock.Contains("sideFade") && shaftBlock.Contains("facing")
                && Regex.IsMatch(shaftBlock, @"smoothstep\s*\(\s*0\.0+h?\s*,\s*0\.14h?\s*,\s*(?:\(\s*half\s*\)\s*)?vCoord\s*\)"),
                "Logica de feixe volumetrico da claraboia (_Mode == 3 / LightShaft) deve permanecer intacta.");
        }

        private static string ExtractCBufferBody(string shaderNoComments, string fileLabel)
        {
            Match start = Regex.Match(shaderNoComments, @"\bCBUFFER_START\s*\(\s*UnityPerMaterial\s*\)");
            Assert.IsTrue(start.Success, $"{fileLabel}: CBUFFER_START(UnityPerMaterial) ausente.");
            Match end = Regex.Match(shaderNoComments.Substring(start.Index), @"\bCBUFFER_END\b");
            Assert.IsTrue(end.Success, $"{fileLabel}: CBUFFER_END ausente.");
            return shaderNoComments.Substring(start.Index, end.Index + end.Length);
        }

        private static void ValidateCommonShaderInvariants(string shaderNoComments, string fileLabel)
        {
            AssertBalancedBraces(shaderNoComments, fileLabel);

            int cbufferCount = Regex.Matches(shaderNoComments, @"\bCBUFFER_START\s*\(\s*UnityPerMaterial\s*\)").Count;
            Assert.AreEqual(1, cbufferCount,
                $"{fileLabel}: esperado exatamente 1 bloco CBUFFER_START(UnityPerMaterial), encontrados {cbufferCount}.");
            int cbufferEndCount = Regex.Matches(shaderNoComments, @"\bCBUFFER_END\b").Count;
            Assert.AreEqual(1, cbufferEndCount,
                $"{fileLabel}: esperado exatamente 1 CBUFFER_END, encontrados {cbufferEndCount}.");

            Assert.IsTrue(Regex.IsMatch(shaderNoComments, @"\bZTest\s+LEqual\b"),
                $"{fileLabel}: deve declarar 'ZTest LEqual' para oclusao fisica pelo bocal metalico.");
            Assert.IsTrue(Regex.IsMatch(shaderNoComments, @"\bZWrite\s+Off\b"),
                $"{fileLabel}: deve declarar 'ZWrite Off'.");

            Assert.IsFalse(TryFindForbiddenGlyph(shaderNoComments, parseCSharpEscapes: false, out int cp),
                $"{fileLabel}: contem glifo/emoji Unicode proibido U+{cp:X4}.");
        }
    }
}
