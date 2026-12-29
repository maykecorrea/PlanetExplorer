using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guard tests (ZERO UnityEngine / TestContext dependencies so
    /// run_core_editmode.py executes every test directly) locking in the anatomical arm,
    /// forearm twist, wrist deviation, and authored hero idle invariants.
    /// </summary>
    public sealed class HeroArmsAndIdlesAnatomicalGuardTests
    {
        private const int ExpectedAuthoredIdleCount = 35;

        private static readonly Regex ReMetaGuid = new Regex(
            @"^guid:\s*([0-9a-fA-F]{32})\s*$",
            RegexOptions.Multiline);

        private static readonly Regex ReAnimationType = new Regex(
            @"^\s*animationType:\s*(\d+)\s*$",
            RegexOptions.Multiline);

        private static readonly Regex ReMaxWristTwist = new Regex(
            @"\bmaxWristTwist\s*=\s*isFreeSwingAction\s*\?\s*([\d.]+)f\s*:\s*([\d.]+)f\s*;",
            RegexOptions.CultureInvariant);

        private static readonly Regex ReMaxWristSwing = new Regex(
            @"\bmaxWristSwing\s*=\s*isFreeSwingAction\s*\?\s*([\d.]+)f\s*:\s*([\d.]+)f\s*;",
            RegexOptions.CultureInvariant);

        private static string ResolveRepoRoot()
        {
            string[] seeds =
            {
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory,
            };

            foreach (string seed in seeds)
            {
                string dir = seed;
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets"))
                        && Directory.Exists(Path.Combine(dir, "Game", "BlenderSource")))
                    {
                        return dir;
                    }
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            Assert.Fail(
                $"Could not locate repository root containing Game/Assets and Game/BlenderSource. " +
                $"CWD='{Directory.GetCurrentDirectory()}', BaseDirectory='{AppContext.BaseDirectory}'.");
            return string.Empty;
        }

        private static string ReadRepoFile(params string[] relativeParts)
        {
            string[] allParts = new string[relativeParts.Length + 1];
            allParts[0] = ResolveRepoRoot();
            Array.Copy(relativeParts, 0, allParts, 1, relativeParts.Length);
            string fullPath = Path.Combine(allParts);
            Assert.IsTrue(File.Exists(fullPath), $"Required file not found: {fullPath}");
            return File.ReadAllText(fullPath);
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n')
                    {
                        inLineComment = false;
                        sb.Append(c);
                    }
                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (c == '\n')
                    {
                        sb.Append(c);
                    }
                    continue;
                }

                if (inVerbatimString)
                {
                    sb.Append(c);
                    if (c == '"')
                    {
                        if (next == '"')
                        {
                            sb.Append(next);
                            i++;
                        }
                        else
                        {
                            inVerbatimString = false;
                        }
                    }
                    continue;
                }

                if (inString)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < source.Length)
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (inChar)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < source.Length)
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    inVerbatimString = true;
                    sb.Append(c);
                    sb.Append(next);
                    i++;
                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                    sb.Append(c);
                    continue;
                }

                if (c == '\'')
                {
                    inChar = true;
                    sb.Append(c);
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static string ExtractCSharpBlockBody(string codeNoComments, string headerPattern, string label)
        {
            Match match = Regex.Match(codeNoComments, headerPattern, RegexOptions.Multiline);
            Assert.IsTrue(match.Success, $"Could not find C# block header for '{label}'.");

            int openBrace = codeNoComments.IndexOf('{', match.Index + match.Length - 1);
            Assert.GreaterOrEqual(openBrace, 0, $"Opening brace not found for '{label}'.");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openBrace; i < codeNoComments.Length; i++)
            {
                char c = codeNoComments[i];
                char next = i + 1 < codeNoComments.Length ? codeNoComments[i + 1] : '\0';

                if (inVerbatim)
                {
                    if (c == '"')
                    {
                        if (next == '"') i++;
                        else inVerbatim = false;
                    }
                    continue;
                }
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    inVerbatim = true;
                    i++;
                    continue;
                }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return codeNoComments.Substring(openBrace + 1, i - openBrace - 1);
                    }
                }
            }

            Assert.Fail($"Closing brace not found for '{label}'.");
            return string.Empty;
        }

        private static string StripPythonCommentsAndDocstrings(string source, bool stripDocstrings)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int n = source.Length;
            char stringQuote = '\0';
            bool isTriple = false;
            bool lineStartBeforeToken = true;
            bool suppressingDocstring = false;

            while (i < n)
            {
                char c = source[i];
                char next = i + 1 < n ? source[i + 1] : '\0';
                char next2 = i + 2 < n ? source[i + 2] : '\0';

                if (stringQuote != '\0')
                {
                    if (isTriple)
                    {
                        if (c == '\\' && i + 1 < n)
                        {
                            if (!suppressingDocstring)
                            {
                                sb.Append(c);
                                sb.Append(next);
                            }
                            else if (next == '\n')
                            {
                                sb.Append('\n');
                            }
                            i += 2;
                            continue;
                        }
                        if (c == stringQuote && next == stringQuote && next2 == stringQuote)
                        {
                            if (!suppressingDocstring)
                            {
                                sb.Append(stringQuote, 3);
                            }
                            stringQuote = '\0';
                            isTriple = false;
                            suppressingDocstring = false;
                            i += 3;
                            continue;
                        }
                        if (!suppressingDocstring || c == '\n')
                        {
                            sb.Append(c);
                        }
                        i++;
                        continue;
                    }

                    if (c == '\\' && i + 1 < n)
                    {
                        sb.Append(c);
                        sb.Append(next);
                        i += 2;
                        continue;
                    }
                    sb.Append(c);
                    if (c == stringQuote)
                    {
                        stringQuote = '\0';
                    }
                    if (c == '\n')
                    {
                        stringQuote = '\0';
                        lineStartBeforeToken = true;
                    }
                    i++;
                    continue;
                }

                if (c == '#')
                {
                    while (i < n && source[i] != '\n') i++;
                    continue;
                }

                if ((c == '"' || c == '\'') && next == c && next2 == c)
                {
                    stringQuote = c;
                    isTriple = true;
                    suppressingDocstring = stripDocstrings && lineStartBeforeToken;
                    if (!suppressingDocstring)
                    {
                        sb.Append(c, 3);
                    }
                    i += 3;
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    stringQuote = c;
                    isTriple = false;
                    lineStartBeforeToken = false;
                    sb.Append(c);
                    i++;
                    continue;
                }

                if (c == '\n')
                {
                    lineStartBeforeToken = true;
                }
                else if (c != ' ' && c != '\t' && c != '\r')
                {
                    lineStartBeforeToken = false;
                }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        private static Dictionary<string, string> ExtractPythonTopLevelFunctions(string pyCodeNoComments)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] lines = pyCodeNoComments.Split('\n');
            var defRegex = new Regex(@"^def\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(");

            string currentName = null;
            var currentBody = new StringBuilder();

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                Match m = defRegex.Match(line);
                if (m.Success)
                {
                    if (currentName != null)
                    {
                        result[currentName] = currentBody.ToString();
                    }
                    currentName = m.Groups[1].Value;
                    currentBody.Clear();
                    currentBody.AppendLine(line);
                    continue;
                }

                if (currentName != null)
                {
                    bool isTopLevelCode = line.Length > 0
                        && line[0] != ' '
                        && line[0] != '\t'
                        && line[0] != '\r';
                    if (isTopLevelCode)
                    {
                        result[currentName] = currentBody.ToString();
                        currentName = null;
                        currentBody.Clear();
                    }
                    else
                    {
                        currentBody.AppendLine(line);
                    }
                }
            }

            if (currentName != null)
            {
                result[currentName] = currentBody.ToString();
            }

            return result;
        }

        private static string ExtractPythonDictBlockById(string pyCodeNoComments, string idValue)
        {
            string pattern = $@"[""']id[""']\s*:\s*[""']{Regex.Escape(idValue)}[""']";
            Match idMatch = Regex.Match(pyCodeNoComments, pattern);
            Assert.IsTrue(idMatch.Success, $"Could not find Python dict entry with id='{idValue}'.");

            // Walk backward to the enclosing '{' of this dict entry.
            int depth = 0;
            int openBrace = -1;
            for (int i = idMatch.Index; i >= 0; i--)
            {
                char c = pyCodeNoComments[i];
                if (c == '}') depth++;
                else if (c == '{')
                {
                    if (depth == 0)
                    {
                        openBrace = i;
                        break;
                    }
                    depth--;
                }
            }
            Assert.GreaterOrEqual(openBrace, 0, $"Could not find opening brace for id='{idValue}'.");

            // Walk forward respecting strings to find matching '}'.
            depth = 0;
            char quote = '\0';
            for (int i = openBrace; i < pyCodeNoComments.Length; i++)
            {
                char c = pyCodeNoComments[i];
                if (quote != '\0')
                {
                    if (c == '\\') i++;
                    else if (c == quote) quote = '\0';
                    continue;
                }
                if (c == '"' || c == '\'')
                {
                    quote = c;
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return pyCodeNoComments.Substring(openBrace, i - openBrace + 1);
                    }
                }
            }

            Assert.Fail($"Could not find closing brace for id='{idValue}'.");
            return string.Empty;
        }

        private static double[] ParsePythonTuple3(string dictBlock, string key)
        {
            string pattern = $@"[""']{Regex.Escape(key)}[""']\s*:\s*\(\s*([-+]?\d+(?:\.\d+)?)\s*,\s*([-+]?\d+(?:\.\d+)?)\s*,\s*([-+]?\d+(?:\.\d+)?)\s*\)";
            Match m = Regex.Match(dictBlock, pattern, RegexOptions.CultureInvariant);
            Assert.IsTrue(m.Success, $"Could not parse 3-tuple '{key}' in Python dict block.");
            return new[]
            {
                double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
            };
        }

        private static int CountExactOccurrences(string text, string needle)
        {
            int count = 0;
            int idx = 0;
            while ((idx = text.IndexOf(needle, idx, StringComparison.Ordinal)) >= 0)
            {
                count++;
                idx += needle.Length;
            }
            return count;
        }

        private static bool TryResolvePythonNumericExpr(
            string expr,
            string localScope,
            string globalScope,
            out double value)
        {
            string trimmed = expr.Trim();
            if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }

            if (Regex.IsMatch(trimmed, @"^[A-Za-z_][A-Za-z0-9_]*$"))
            {
                string assignPattern = $@"^\s*{Regex.Escape(trimmed)}\s*=\s*([-+]?\d+(?:\.\d+)?)\b";
                Match localMatch = Regex.Match(localScope, assignPattern, RegexOptions.Multiline | RegexOptions.CultureInvariant);
                if (localMatch.Success)
                {
                    value = double.Parse(localMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                    return true;
                }
                Match globalMatch = Regex.Match(globalScope, assignPattern, RegexOptions.Multiline | RegexOptions.CultureInvariant);
                if (globalMatch.Success)
                {
                    value = double.Parse(globalMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                    return true;
                }
                Match headerMatch = Regex.Match(localScope, @"^def\s+[A-Za-z_][A-Za-z0-9_]*\s*\(([^)]*)\)", RegexOptions.Singleline);
                if (headerMatch.Success)
                {
                    string defaultArgPattern = $@"\b{Regex.Escape(trimmed)}\s*=\s*([-+]?\d+(?:\.\d+)?)\b";
                    Match argMatch = Regex.Match(headerMatch.Groups[1].Value, defaultArgPattern, RegexOptions.CultureInvariant);
                    if (argMatch.Success)
                    {
                        value = double.Parse(argMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                        return true;
                    }
                }
            }

            value = double.NaN;
            return false;
        }

        [Test]
        public void HeroModelAndAnimationImporter_IsPureMixamoGenderIdle_IncludesMaleAndFemale()
        {
            string raw = ReadRepoFile("Game", "Assets", "Scripts", "Editor", "HeroModelAndAnimationImporter.cs");
            string code = StripCSharpComments(raw);
            string body = ExtractCSharpBlockBody(
                code,
                @"\bbool\s+IsPureMixamoGenderIdle\s*\(\s*string\s+\w+\s*\)",
                "IsPureMixamoGenderIdle");

            Assert.AreEqual(
                1,
                CountExactOccurrences(body, "\"Idle_Parado_Masculino.fbx\""),
                "IsPureMixamoGenderIdle must match \"Idle_Parado_Masculino.fbx\" exactly once.");

            Assert.AreEqual(
                1,
                CountExactOccurrences(body, "\"Idle_Parado_Feminino.fbx\""),
                "IsPureMixamoGenderIdle must match \"Idle_Parado_Feminino.fbx\" exactly once (no duplicate check).");

            Assert.AreEqual(
                1,
                CountExactOccurrences(body, "\"Idle_Combate_Guarda.fbx\""),
                "IsPureMixamoGenderIdle must match \"Idle_Combate_Guarda.fbx\" exactly once.");
        }

        [Test]
        public void HumanoidAnatomicalHandAndArmPose_UsesBindInvariantAxes_AndTightIdleLimits()
        {
            string raw = ReadRepoFile("Game", "Assets", "Scripts", "Presentation", "HumanoidAnatomicalHandAndArmPose.cs");
            string code = StripCSharpComments(raw);

            string resolveBody = ExtractCSharpBlockBody(
                code,
                @"\bvoid\s+ResolveArmRig\s*\(\s*ArmRig\s+\w+\s*,\s*bool\s+\w+\s*\)",
                "ResolveArmRig");

            Assert.IsTrue(
                Regex.IsMatch(resolveBody, @"if\s*\(\s*middle1\s*==\s*null\s*&&\s*rig\.Hand\.parent\s*==\s*rig\.ForeArm\s*\)"),
                "ResolveArmRig must take a dedicated bind-invariant branch when middle1 == null && rig.Hand.parent == rig.ForeArm instead of using live (rig.Hand.position - rig.ForeArm.position) as primary fingerless fallback.");

            StringAssert.Contains(
                "Hand.localPosition",
                resolveBody,
                "ResolveArmRig must derive bind-invariant arm/hand axis using Hand.localPosition.");

            Assert.IsTrue(
                Regex.IsMatch(resolveBody, @"Quaternion\.Inverse\s*\(\s*rig\.HandBindRot\s*\)"),
                "ResolveArmRig must transform the bind-space ForeArm->Hand axis via Quaternion.Inverse(rig.HandBindRot).");

            if (Regex.IsMatch(resolveBody, @"rig\.Hand\.position\s*-\s*rig\.ForeArm\.position"))
            {
                Assert.IsTrue(
                    Regex.IsMatch(resolveBody, @"rig\.Hand\.parent\s*==\s*rig\.ForeArm"),
                    "Any live (rig.Hand.position - rig.ForeArm.position) fallback in ResolveArmRig must be guarded by a rig.Hand.parent == rig.ForeArm check.");
            }

            string ergoBody = ExtractCSharpBlockBody(
                code,
                @"\bvoid\s+ApplyArmErgonomics\s*\(\s*ArmRig\s+\w+\s*,\s*bool\s+\w+\s*\)",
                "ApplyArmErgonomics");

            Match swingMatch = ReMaxWristSwing.Match(ergoBody);
            Assert.IsTrue(swingMatch.Success, "Could not parse maxWristSwing clamp in ApplyArmErgonomics.");
            float idleSwing = float.Parse(swingMatch.Groups[2].Value, CultureInfo.InvariantCulture);
            Assert.Greater(idleSwing, 0f, "Unarmed idle maxWristSwing must be positive.");
            Assert.LessOrEqual(
                idleSwing,
                32f,
                $"Unarmed idle maxWristSwing must be tightened to <= 32f (got {idleSwing.ToString(CultureInfo.InvariantCulture)}f).");

            Match twistMatch = ReMaxWristTwist.Match(ergoBody);
            Assert.IsTrue(twistMatch.Success, "Could not parse maxWristTwist clamp in ApplyArmErgonomics.");
            float idleTwist = float.Parse(twistMatch.Groups[2].Value, CultureInfo.InvariantCulture);
            Assert.Greater(idleTwist, 0f, "Unarmed idle maxWristTwist must be positive.");
            Assert.LessOrEqual(
                idleTwist,
                28f,
                $"Unarmed idle maxWristTwist must be tightened to <= 28f (got {idleTwist.ToString(CultureInfo.InvariantCulture)}f).");
        }

        [Test]
        public void AuthorKaelAndLegendaryIdles_TightensValeriusArmsAndBackwardElbowPoles()
        {
            string raw = ReadRepoFile("Game", "BlenderSource", "Scripts", "author_kael_and_legendary_idles_aaa.py");
            string py = StripPythonCommentsAndDocstrings(raw, stripDocstrings: false);
            string valeriusDict = ExtractPythonDictBlockById(py, "grao_arquiteto_lamina");

            double[] lHandRel = ParsePythonTuple3(valeriusDict, "l_hand_rel");
            double[] rHandRel = ParsePythonTuple3(valeriusDict, "r_hand_rel");
            double[] lElbowPole = ParsePythonTuple3(valeriusDict, "l_elbow_pole");
            double[] rElbowPole = ParsePythonTuple3(valeriusDict, "r_elbow_pole");

            Assert.LessOrEqual(
                Math.Abs(lHandRel[0]),
                0.36,
                $"Valerius l_hand_rel[0] must be within +-0.36 to prevent wide flared arms (got {lHandRel[0]:F3}).");
            Assert.LessOrEqual(
                Math.Abs(rHandRel[0]),
                0.36,
                $"Valerius r_hand_rel[0] must be within +-0.36 to prevent wide flared arms (got {rHandRel[0]:F3}).");
            Assert.GreaterOrEqual(
                lElbowPole[1],
                0.80,
                $"Valerius l_elbow_pole[1] must point backward (>= 0.80) to avoid T-Rex bowing (got {lElbowPole[1]:F3}).");
            Assert.GreaterOrEqual(
                rElbowPole[1],
                0.80,
                $"Valerius r_elbow_pole[1] must point backward (>= 0.80) to avoid T-Rex bowing (got {rElbowPole[1]:F3}).");
        }

        [Test]
        public void Overhaul23ClassIdles_DistributesForeArmTwist_AndCapsWristDeviation()
        {
            string raw = ReadRepoFile("Game", "BlenderSource", "Scripts", "overhaul_23_class_idles_aaa.py");
            string pyCode = StripPythonCommentsAndDocstrings(raw, stripDocstrings: true);
            Dictionary<string, string> funcs = ExtractPythonTopLevelFunctions(pyCode);

            Assert.IsTrue(
                funcs.TryGetValue("_orient_hand_world", out string orientBody),
                "Could not find top-level function _orient_hand_world in overhaul_23_class_idles_aaa.py.");

            Assert.IsFalse(
                Regex.IsMatch(orientBody, @"\b42(?:\.0)?\b"),
                "_orient_hand_world must no longer clamp wrist deviation at 42.0 degrees.");

            Match angCheck = Regex.Match(orientBody, @"\bif\s+ang\s*>\s*([A-Za-z_][A-Za-z0-9_]*|\d+(?:\.\d+)?)\s*:");
            Assert.IsTrue(angCheck.Success, "Could not find wrist deviation angle check (if ang > ...) in _orient_hand_world.");
            Assert.IsTrue(
                TryResolvePythonNumericExpr(angCheck.Groups[1].Value, orientBody, pyCode, out double wristThresholdDeg),
                $"Could not resolve numeric value of wrist deviation threshold '{angCheck.Groups[1].Value}'.");
            Assert.Greater(wristThresholdDeg, 0.0, "Wrist deviation threshold must be positive.");
            Assert.LessOrEqual(
                wristThresholdDeg,
                14.0,
                $"Wrist deviation clamp in _orient_hand_world must be <= 14.0 deg (got {wristThresholdDeg.ToString(CultureInfo.InvariantCulture)}).");

            Match radClamp = Regex.Match(orientBody, @"math\.radians\s*\(\s*([A-Za-z_][A-Za-z0-9_]*|\d+(?:\.\d+)?)\s*\)");
            Assert.IsTrue(radClamp.Success, "Could not find math.radians(...) wrist clamp in _orient_hand_world.");
            Assert.IsTrue(
                TryResolvePythonNumericExpr(radClamp.Groups[1].Value, orientBody, pyCode, out double clampedDeg),
                $"Could not resolve numeric value of math.radians argument '{radClamp.Groups[1].Value}'.");
            Assert.LessOrEqual(
                clampedDeg,
                14.0,
                $"Wrist deviation math.radians clamp in _orient_hand_world must be <= 14.0 deg (got {clampedDeg.ToString(CultureInfo.InvariantCulture)}).");

            var ignoredHelpers = new HashSet<string>(StringComparer.Ordinal)
            {
                "_detect_limb_rest_hints",
                "_measure_rest_lengths",
            };

            bool hasForeArmTwistDistribution = funcs.Any(kvp =>
            {
                if (ignoredHelpers.Contains(kvp.Key)) return false;
                string body = kvp.Value;
                bool touchesForeArm = body.IndexOf("ForeArm", StringComparison.Ordinal) >= 0;
                bool handlesTwist = body.IndexOf("twist", StringComparison.OrdinalIgnoreCase) >= 0;
                bool appliesRotation = Regex.IsMatch(
                    body,
                    @"(\.matrix\s*=|\.rotation_quaternion\s*=|\.matrix_basis\s*=|Matrix\.Rotation|Quaternion\s*\()");
                return touchesForeArm && handlesTwist && appliesRotation;
            });

            Assert.IsTrue(
                hasForeArmTwistDistribution,
                "overhaul_23_class_idles_aaa.py must distribute axial twist onto mixamorig:{side}ForeArm (not keep ForeArm twist locked at 0.0 deg).");
        }

        [Test]
        public void All35AuthoredHeroIdles_ExistWithValidMetaAndGuids()
        {
            string heroAnimDir = Path.Combine(ResolveRepoRoot(), "Game", "Assets", "Resources", "Animations", "Hero");
            Assert.IsTrue(Directory.Exists(heroAnimDir), $"Hero animations directory not found: {heroAnimDir}");

            string[] fbxFiles = Directory.GetFiles(heroAnimDir, "Idle_Authored_*.fbx")
                .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .ToArray();

            Assert.AreEqual(
                ExpectedAuthoredIdleCount,
                fbxFiles.Length,
                $"Expected exactly {ExpectedAuthoredIdleCount} Idle_Authored_*.fbx files in {heroAnimDir}, found {fbxFiles.Length}.");

            var seenGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var issues = new List<string>();

            foreach (string fbxPath in fbxFiles)
            {
                string fileName = Path.GetFileName(fbxPath);
                var info = new FileInfo(fbxPath);
                if (info.Length <= 0)
                {
                    issues.Add($"{fileName}: empty FBX file.");
                }

                string metaPath = fbxPath + ".meta";
                if (!File.Exists(metaPath))
                {
                    issues.Add($"{fileName}: missing matching .meta file.");
                    continue;
                }

                string metaText = File.ReadAllText(metaPath);
                Match guidMatch = ReMetaGuid.Match(metaText);
                if (!guidMatch.Success)
                {
                    issues.Add($"{fileName}: missing or invalid 32-hex guid in .meta.");
                }
                else
                {
                    string guid = guidMatch.Groups[1].Value.ToLowerInvariant();
                    if (seenGuids.TryGetValue(guid, out string otherFile))
                    {
                        issues.Add($"{fileName}: duplicate guid {guid} already used by {otherFile}.");
                    }
                    else
                    {
                        seenGuids[guid] = fileName;
                    }
                }

                Match animTypeMatch = ReAnimationType.Match(metaText);
                if (!animTypeMatch.Success || animTypeMatch.Groups[1].Value != "3")
                {
                    string found = animTypeMatch.Success ? animTypeMatch.Groups[1].Value : "<missing>";
                    issues.Add($"{fileName}: expected animationType: 3 (Humanoid), found {found}.");
                }
            }

            Assert.IsEmpty(
                issues,
                "Authored hero idle asset/meta integrity errors:\n - " + string.Join("\n - ", issues));
        }
    }
}
