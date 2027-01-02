using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Mounts;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# EditMode verification suite (zero UnityEngine or Backend dependencies) guarding:
    /// 1) MountHandGripIkSolver.SolveTwoBoneArmIk accuracy (< 1 mm), unit bone directions, bone length preservation,
    ///    and pole-hint half-space consistency across left and right 3D targets.
    /// 2) Safe handling of out-of-reach targets, collinear pole hints, ultra-close targets, and NaN/Infinity inputs.
    /// 3) Zephyr Speeder handlebar grip target calibration, MountCatalog sync, and reachability simulation for
    ///    Kael/Ronan, Valerius, and Aelira rigs (including ~4 cm clavicle protraction when required).
    /// 4) Source guards confirming HandGrip IK wiring after ApplyRiderSeatOffset (no early return in Case A),
    ///    ApplyRiderHandGripIk, ApplyMountedHandGripIk, finger curl preservation, pure LF, and zero forbidden glyphs.
    /// </summary>
    [TestFixture]
    public sealed class MountHandlebarHandGripIkTests
    {
        private const float OneMillimeterMeters = 0.001f;
        private const float DirectionUnitTolerance = 1e-4f;
        private const float LengthToleranceMeters = 1e-4f;
        private const float CatalogSyncTolerance = 0.005f;
        private const float MaxAllowedSpineLeanDeg = 44f;

        private static readonly string[] CheckedSourceRelativePaths =
        {
            "Scripts/Core/Mounts/MountHandGripIkSolver.cs",
            "Scripts/Core/Mounts/MountSeatCatalog.cs",
            "Scripts/Core/Mounts/MountCatalog.cs",
            "Scripts/Presentation/Mounts/HeroMountRigController.cs",
            "Scripts/Presentation/HeroAnimationController.Mount.cs",
            "Tests/EditMode/MountHandlebarHandGripIkTests.cs"
        };

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private readonly struct ArmTestCase
        {
            public readonly string Label;
            public readonly MountVec3 Shoulder;
            public readonly MountVec3 Target;
            public readonly float UpperArmLength;
            public readonly float ForeArmLength;
            public readonly MountVec3 PoleHint;

            public ArmTestCase(
                string label,
                MountVec3 shoulder,
                MountVec3 target,
                float upperArmLength,
                float foreArmLength,
                MountVec3 poleHint)
            {
                Label = label;
                Shoulder = shoulder;
                Target = target;
                UpperArmLength = upperArmLength;
                ForeArmLength = foreArmLength;
                PoleHint = poleHint;
            }
        }

        private readonly struct HeroRigSpec
        {
            public readonly string Name;
            public readonly float HipsToUpLegMeters;
            public readonly float ThighLengthMeters;
            public readonly float HipsToShoulderHeightMeters;
            public readonly float ShoulderHalfWidthMeters;
            public readonly float UpperArmLengthMeters;
            public readonly float ForeArmLengthMeters;
            public readonly float PalmOffsetMeters;
            public readonly float MaxClavicleProtractionMeters;

            public HeroRigSpec(
                string name,
                float hipsToUpLegMeters,
                float thighLengthMeters,
                float hipsToShoulderHeightMeters,
                float shoulderHalfWidthMeters,
                float upperArmLengthMeters,
                float foreArmLengthMeters,
                float palmOffsetMeters,
                float maxClavicleProtractionMeters)
            {
                Name = name;
                HipsToUpLegMeters = hipsToUpLegMeters;
                ThighLengthMeters = thighLengthMeters;
                HipsToShoulderHeightMeters = hipsToShoulderHeightMeters;
                ShoulderHalfWidthMeters = shoulderHalfWidthMeters;
                UpperArmLengthMeters = upperArmLengthMeters;
                ForeArmLengthMeters = foreArmLengthMeters;
                PalmOffsetMeters = palmOffsetMeters;
                MaxClavicleProtractionMeters = maxClavicleProtractionMeters;
            }
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static MountVec3 ComputeHandFingersLocalDir(float sideSign, float handGripPitchDeg)
        {
            float hr = handGripPitchDeg * (float)(Math.PI / 180.0);
            float inwardX = -sideSign * 0.15f;
            float xzScale = (float)Math.Sqrt(Math.Max(0.01f, 1f - inwardX * inwardX));
            return new MountVec3(
                inwardX,
                (float)Math.Sin(hr),
                (float)Math.Cos(hr) * xzScale).Normalized(new MountVec3(inwardX, -0.17f, 0.97f));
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

        private static string ResolveAssetPath(string assetsRoot, string relativeWithForwardSlashes)
        {
            return Path.Combine(assetsRoot, relativeWithForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetText(string assetsRoot, string relativeWithForwardSlashes)
        {
            string fullPath = ResolveAssetPath(assetsRoot, relativeWithForwardSlashes);
            Assert.IsTrue(File.Exists(fullPath), "Expected file missing: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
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

        private static int FindMatchingBraceIndex(string text, int openBraceIndex, string label)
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
                        return i;
                    }
                }
            }

            Assert.Fail(label + ": closing '}' not found.");
            return -1;
        }

        private static string ExtractBraceBlock(string text, int openBraceIndex, string label)
        {
            int closeIdx = FindMatchingBraceIndex(text, openBraceIndex, label);
            return text.Substring(openBraceIndex, closeIdx - openBraceIndex + 1);
        }

        private static string ExtractMethodBody(string codeNoComments, string signaturePattern, string label)
        {
            Match m = Regex.Match(codeNoComments, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, label + ": method signature not found: " + signaturePattern);
            int openIdx = codeNoComments.IndexOf('{', m.Index);
            return ExtractBraceBlock(codeNoComments, openIdx, label);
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

        private static List<string> ScanFileForForbiddenUnicodeAndEscapes(string fullPath)
        {
            var violations = new List<string>();
            string fileName = Path.GetFileName(fullPath);
            string raw = File.ReadAllText(fullPath, Encoding.UTF8);
            string[] rawLines = raw.Split('\n');

            for (int lineIdx = 0; lineIdx < rawLines.Length; lineIdx++)
            {
                string directHit = FindFirstForbiddenGlyph(rawLines[lineIdx]);
                if (directHit != null)
                {
                    violations.Add(fileName + ":" + (lineIdx + 1) + " " + directHit);
                }
            }

            string codeNoComments = StripCSharpComments(raw);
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

                        if (!isVerbatim && j > i + 1)
                        {
                            string body = line.Substring(i + 1, Math.Max(0, j - i - 2));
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

        [Test]
        public void SolveTwoBoneArmIk_HitsReachableTargetWithinOneMillimeter_AndPreservesBoneLengths()
        {
            var cases = new[]
            {
                new ArmTestCase(
                    "Left_StandardForward",
                    new MountVec3(-0.20f, 1.45f, -0.05f),
                    new MountVec3(-0.42f, 1.15f, 0.25f),
                    0.244f,
                    0.292f,
                    new MountVec3(-0.55f, -0.78f, -0.28f)),
                new ArmTestCase(
                    "Right_StandardForward",
                    new MountVec3(0.20f, 1.45f, -0.05f),
                    new MountVec3(0.42f, 1.15f, 0.25f),
                    0.244f,
                    0.292f,
                    new MountVec3(0.55f, -0.78f, -0.28f)),
                new ArmTestCase(
                    "Left_HighWideGrip",
                    new MountVec3(-0.18f, 1.38f, -0.10f),
                    new MountVec3(-0.48f, 1.32f, 0.22f),
                    0.275f,
                    0.264f,
                    new MountVec3(-0.60f, -0.75f, -0.20f)),
                new ArmTestCase(
                    "Right_LowCloseGrip",
                    new MountVec3(0.22f, 1.50f, 0.00f),
                    new MountVec3(0.32f, 1.18f, 0.14f),
                    0.260f,
                    0.240f,
                    new MountVec3(0.50f, -0.80f, -0.32f)),
                new ArmTestCase(
                    "Left_ElevatedPoleHint",
                    new MountVec3(-0.19f, 1.42f, -0.08f),
                    new MountVec3(-0.36f, 1.24f, 0.30f),
                    0.250f,
                    0.280f,
                    new MountVec3(-0.80f, 0.50f, -0.15f)),
                new ArmTestCase(
                    "Right_SymmetricMidReach",
                    new MountVec3(0.16f, 1.32f, -0.06f),
                    new MountVec3(0.34f, 1.10f, 0.19f),
                    0.210f,
                    0.210f,
                    new MountVec3(0.55f, -0.78f, -0.28f))
            };

            for (int i = 0; i < cases.Length; i++)
            {
                ArmTestCase tc = cases[i];
                TwoBoneArmIkResult res = MountHandGripIkSolver.SolveTwoBoneArmIk(
                    tc.Shoulder,
                    tc.Target,
                    tc.UpperArmLength,
                    tc.ForeArmLength,
                    tc.PoleHint);

                Assert.IsTrue(res.Solved, tc.Label + ": expected Solved == true.");
                Assert.IsTrue(res.ElbowPosition.IsFinite, tc.Label + ": ElbowPosition must be finite.");
                Assert.IsTrue(res.UpperArmDirection.IsFinite, tc.Label + ": UpperArmDirection must be finite.");
                Assert.IsTrue(res.ForeArmDirection.IsFinite, tc.Label + ": ForeArmDirection must be finite.");
                Assert.IsTrue(IsFinite(res.ResidualErrorMeters), tc.Label + ": ResidualErrorMeters must be finite.");

                Assert.Less(res.ResidualErrorMeters, OneMillimeterMeters,
                    tc.Label + ": residual error must be < 1 mm.");
                Assert.AreEqual(1f, res.UpperArmDirection.Magnitude, DirectionUnitTolerance,
                    tc.Label + ": UpperArmDirection must be unit length.");
                Assert.AreEqual(1f, res.ForeArmDirection.Magnitude, DirectionUnitTolerance,
                    tc.Label + ": ForeArmDirection must be unit length.");

                float actualUpperLen = (res.ElbowPosition - tc.Shoulder).Magnitude;
                Assert.AreEqual(tc.UpperArmLength, actualUpperLen, LengthToleranceMeters,
                    tc.Label + ": shoulder-to-elbow length must match upperArmLength.");

                MountVec3 solvedHand = res.ElbowPosition + res.ForeArmDirection * tc.ForeArmLength;
                float actualForeLen = (solvedHand - res.ElbowPosition).Magnitude;
                Assert.AreEqual(tc.ForeArmLength, actualForeLen, LengthToleranceMeters,
                    tc.Label + ": elbow-to-hand length must match foreArmLength.");
                Assert.Less((tc.Target - solvedHand).Magnitude, OneMillimeterMeters,
                    tc.Label + ": reconstructed hand position must hit target within 1 mm.");

                MountVec3 targetDir = (tc.Target - tc.Shoulder).Normalized(new MountVec3(0f, 0f, 1f));
                MountVec3 elbowFromShoulder = res.ElbowPosition - tc.Shoulder;
                MountVec3 elbowPerp = elbowFromShoulder - targetDir * MountVec3.Dot(elbowFromShoulder, targetDir);
                MountVec3 polePerp = tc.PoleHint - targetDir * MountVec3.Dot(tc.PoleHint, targetDir);
                Assert.Greater(MountVec3.Dot(elbowPerp, polePerp), 0f,
                    tc.Label + ": elbow must lie in the same half-space as the projected poleHintDir.");
            }
        }

        [Test]
        public void SolveTwoBoneArmIk_HandlesOutOfReachAndInvalidInputsSafely()
        {
            MountVec3 shoulder = new MountVec3(0.20f, 1.40f, -0.10f);
            MountVec3 pole = new MountVec3(0.55f, -0.78f, -0.28f);
            const float l1 = 0.244f;
            const float l2 = 0.292f;
            float maxExpectedD = (l1 + l2) * 0.998f;
            float minExpectedD = Math.Abs(l1 - l2) + 0.005f;

            // Out-of-reach target: stretches toward target safely without NaN.
            MountVec3 farTarget = new MountVec3(0.60f, 1.20f, 2.00f);
            TwoBoneArmIkResult farRes = MountHandGripIkSolver.SolveTwoBoneArmIk(shoulder, farTarget, l1, l2, pole);
            Assert.IsTrue(farRes.Solved, "Out-of-reach target should return clamped Solved == true.");
            Assert.IsTrue(farRes.ElbowPosition.IsFinite, "Out-of-reach ElbowPosition must be finite.");
            Assert.IsTrue(farRes.UpperArmDirection.IsFinite, "Out-of-reach UpperArmDirection must be finite.");
            Assert.IsTrue(farRes.ForeArmDirection.IsFinite, "Out-of-reach ForeArmDirection must be finite.");
            Assert.IsTrue(IsFinite(farRes.ResidualErrorMeters), "Out-of-reach residual must be finite.");
            Assert.AreEqual(maxExpectedD, farRes.ClampedTargetDistance, 1e-4f,
                "Out-of-reach target distance must clamp to (l1 + l2) * 0.998f.");
            Assert.AreEqual(1f, farRes.UpperArmDirection.Magnitude, DirectionUnitTolerance);
            Assert.AreEqual(1f, farRes.ForeArmDirection.Magnitude, DirectionUnitTolerance);
            MountVec3 farDir = (farTarget - shoulder).Normalized(new MountVec3(0f, 0f, 1f));
            Assert.Greater(MountVec3.Dot(farRes.UpperArmDirection, farDir), 0.90f,
                "Out-of-reach upper arm must point toward the target.");
            Assert.Greater(MountVec3.Dot(farRes.ForeArmDirection, farDir), 0.90f,
                "Out-of-reach forearm must point toward the target.");

            // Collinear pole hint parallel to target direction: deterministic perpendicular fallback.
            MountVec3 midTarget = shoulder + new MountVec3(0f, 0f, 0.35f);
            TwoBoneArmIkResult collinearRes = MountHandGripIkSolver.SolveTwoBoneArmIk(
                shoulder, midTarget, l1, l2, new MountVec3(0f, 0f, 1f));
            Assert.IsTrue(collinearRes.Solved, "Collinear pole hint must still solve cleanly.");
            Assert.IsTrue(collinearRes.ElbowPosition.IsFinite);
            Assert.IsTrue(collinearRes.UpperArmDirection.IsFinite);
            Assert.IsTrue(collinearRes.ForeArmDirection.IsFinite);
            Assert.Less(collinearRes.ResidualErrorMeters, OneMillimeterMeters,
                "Collinear pole fallback must still hit reachable target within 1 mm.");

            // Very close / coincident target: clamps safely to minD without NaN or division by zero.
            TwoBoneArmIkResult closeRes = MountHandGripIkSolver.SolveTwoBoneArmIk(
                shoulder, shoulder + new MountVec3(0.001f, 0f, 0f), l1, l2, pole);
            Assert.IsTrue(closeRes.Solved, "Ultra-close target should return safely clamped Solved == true.");
            Assert.IsTrue(closeRes.ElbowPosition.IsFinite);
            Assert.IsTrue(closeRes.UpperArmDirection.IsFinite);
            Assert.IsTrue(closeRes.ForeArmDirection.IsFinite);
            Assert.AreEqual(minExpectedD, closeRes.ClampedTargetDistance, 1e-4f);

            TwoBoneArmIkResult zeroDistRes = MountHandGripIkSolver.SolveTwoBoneArmIk(shoulder, shoulder, l1, l2, pole);
            Assert.IsTrue(zeroDistRes.Solved, "Zero-distance target should clamp cleanly without NaN.");
            Assert.IsTrue(zeroDistRes.ElbowPosition.IsFinite);
            Assert.AreEqual(minExpectedD, zeroDistRes.ClampedTargetDistance, 1e-4f);

            // Invalid inputs (NaN / Infinity / zero or negative bone lengths): Solved == false, no exception.
            var invalidInputs = new[]
            {
                MountHandGripIkSolver.SolveTwoBoneArmIk(new MountVec3(float.NaN, 1f, 0f), midTarget, l1, l2, pole),
                MountHandGripIkSolver.SolveTwoBoneArmIk(new MountVec3(0f, float.PositiveInfinity, 0f), midTarget, l1, l2, pole),
                MountHandGripIkSolver.SolveTwoBoneArmIk(shoulder, new MountVec3(0f, 1f, float.NaN), l1, l2, pole),
                MountHandGripIkSolver.SolveTwoBoneArmIk(shoulder, new MountVec3(float.NegativeInfinity, 1f, 0f), l1, l2, pole),
                MountHandGripIkSolver.SolveTwoBoneArmIk(shoulder, midTarget, float.NaN, l2, pole),
                MountHandGripIkSolver.SolveTwoBoneArmIk(shoulder, midTarget, l1, float.PositiveInfinity, pole),
                MountHandGripIkSolver.SolveTwoBoneArmIk(shoulder, midTarget, 0f, l2, pole),
                MountHandGripIkSolver.SolveTwoBoneArmIk(shoulder, midTarget, l1, -0.25f, pole)
            };

            for (int i = 0; i < invalidInputs.Length; i++)
            {
                TwoBoneArmIkResult r = invalidInputs[i];
                Assert.IsFalse(r.Solved, "Invalid input case " + i + " must return Solved == false.");
                Assert.IsTrue(r.ElbowPosition.IsFinite, "Invalid input case " + i + " ElbowPosition must be finite.");
                Assert.IsTrue(r.UpperArmDirection.IsFinite, "Invalid input case " + i + " UpperArmDirection must be finite.");
                Assert.IsTrue(r.ForeArmDirection.IsFinite, "Invalid input case " + i + " ForeArmDirection must be finite.");
                Assert.IsTrue(IsFinite(r.ResidualErrorMeters), "Invalid input case " + i + " ResidualErrorMeters must be finite.");
            }

            // NaN pole hint still solves safely using perpendicular fallback.
            TwoBoneArmIkResult nanPoleRes = MountHandGripIkSolver.SolveTwoBoneArmIk(
                shoulder, midTarget, l1, l2, new MountVec3(float.NaN, float.PositiveInfinity, 0f));
            Assert.IsTrue(nanPoleRes.Solved, "Non-finite pole hint must fall back safely.");
            Assert.Less(nanPoleRes.ResidualErrorMeters, OneMillimeterMeters);

            // Extra lean and wrist target invalid-input guards.
            Assert.AreEqual(0f, MountHandGripIkSolver.ComputeExtraForwardLeanDeg(
                float.NaN, 44f, 0.50f, 0.19f, 0.10f, 0.60f, 0.44f, 0.53f));
            Assert.AreEqual(0f, MountHandGripIkSolver.ComputeExtraForwardLeanDeg(
                30f, 44f, 0f, 0.19f, 0.10f, 0.60f, 0.44f, 0.53f));
            Assert.AreEqual(0f, MountHandGripIkSolver.ComputeExtraForwardLeanDeg(
                30f, 44f, 0.50f, 0.19f, 0.10f, 0.60f, 0.44f, float.PositiveInfinity));
            Assert.AreEqual(0f, MountHandGripIkSolver.ComputeExtraForwardLeanDeg(
                44f, 30f, 0.50f, 0.19f, 0.10f, 0.60f, 0.44f, 0.53f));

            MountVec3 nanPalmWrist = MountHandGripIkSolver.ComputeWristTargetFromPalmGrip(
                new MountVec3(0.4f, 1.1f, 0.3f),
                new MountVec3(0f, 0f, 1f),
                float.NaN);
            Assert.IsTrue(nanPalmWrist.IsFinite);
            Assert.AreEqual(0.255f, nanPalmWrist.Z, 1e-4f, "NaN palm offset must fall back to 0.045 m.");
        }

        [Test]
        public void ZephyrSpeeder_HasVerifiedHandlebarGripTargets_AndReachableByAllHeroRigs()
        {
            const string mountId = "mount_anu_zephyr_speeder";
            MountSeatProfile zephyr = MountSeatCatalog.GetForMount(mountId);
            MountDefinition def = MountCatalog.Get(mountId);

            Assert.IsNotNull(zephyr);
            Assert.IsNotNull(def);
            Assert.AreEqual(mountId, zephyr.MountId);
            Assert.IsTrue(zephyr.HasHandGripTargets, "Zephyr Speeder must define verified handlebar grip targets.");
            Assert.GreaterOrEqual(zephyr.HandGripLocalX, 0.38f, "HandGripLocalX out of calibrated range.");
            Assert.LessOrEqual(zephyr.HandGripLocalX, 0.50f, "HandGripLocalX out of calibrated range.");
            Assert.GreaterOrEqual(zephyr.HandGripLocalY, 1.08f, "HandGripLocalY out of calibrated range.");
            Assert.LessOrEqual(zephyr.HandGripLocalY, 1.18f, "HandGripLocalY out of calibrated range.");
            Assert.GreaterOrEqual(zephyr.HandGripLocalZ, 0.22f, "HandGripLocalZ out of calibrated range.");
            Assert.LessOrEqual(zephyr.HandGripLocalZ, 0.36f, "HandGripLocalZ out of calibrated range.");

            Assert.AreEqual(def.SeatOffsetY, zephyr.SeatLocalY, CatalogSyncTolerance,
                "Zephyr SeatLocalY must stay synchronized with MountCatalog.SeatOffsetY.");
            Assert.AreEqual(def.SeatOffsetZ, zephyr.SeatLocalZ, CatalogSyncTolerance,
                "Zephyr SeatLocalZ must stay synchronized with MountCatalog.SeatOffsetZ.");

            // Proportions grounded in Hero_Male_Base.fbx.meta and MountRiderSeatFitTests hero thigh ratios.
            const float valeriusScale = 0.431f / 0.420f;
            const float aeliraScale = 0.345f / 0.420f;

            var rigs = new[]
            {
                new HeroRigSpec(
                    "Kael/Ronan",
                    hipsToUpLegMeters: 0.064f,
                    thighLengthMeters: 0.420f,
                    hipsToShoulderHeightMeters: 0.506f,
                    shoulderHalfWidthMeters: 0.199f,
                    upperArmLengthMeters: 0.244f,
                    foreArmLengthMeters: 0.292f,
                    palmOffsetMeters: 0.054f,
                    maxClavicleProtractionMeters: 0.000f),
                new HeroRigSpec(
                    "Valerius",
                    hipsToUpLegMeters: 0.066f,
                    thighLengthMeters: 0.431f,
                    hipsToShoulderHeightMeters: 0.506f * valeriusScale,
                    shoulderHalfWidthMeters: 0.199f * valeriusScale,
                    upperArmLengthMeters: 0.244f * valeriusScale,
                    foreArmLengthMeters: 0.292f * valeriusScale,
                    palmOffsetMeters: 0.054f * valeriusScale,
                    maxClavicleProtractionMeters: 0.000f),
                new HeroRigSpec(
                    "Aelira",
                    hipsToUpLegMeters: 0.053f,
                    thighLengthMeters: 0.345f,
                    hipsToShoulderHeightMeters: 0.506f * aeliraScale,
                    shoulderHalfWidthMeters: 0.199f * aeliraScale,
                    upperArmLengthMeters: 0.244f * aeliraScale,
                    foreArmLengthMeters: 0.292f * aeliraScale,
                    palmOffsetMeters: 0.054f * aeliraScale,
                    maxClavicleProtractionMeters: 0.040f)
            };

            for (int r = 0; r < rigs.Length; r++)
            {
                HeroRigSpec rig = rigs[r];
                float hipsY = zephyr.SeatLocalY + zephyr.ComputeTargetHipsAboveSeat(rig.HipsToUpLegMeters, rig.ThighLengthMeters);
                float hipsZ = zephyr.SeatLocalZ;
                float maxArm = rig.UpperArmLengthMeters + rig.ForeArmLengthMeters;

                for (int side = 0; side < 2; side++)
                {
                    float sideSign = side == 0 ? -1f : 1f;
                    string sideLabel = rig.Name + (side == 0 ? " Left" : " Right");

                    MountVec3 palmGrip = new MountVec3(
                        sideSign * zephyr.HandGripLocalX,
                        zephyr.HandGripLocalY,
                        zephyr.HandGripLocalZ);
                    MountVec3 handFwd = ComputeHandFingersLocalDir(sideSign, zephyr.HandGripPitchDeg);
                    MountVec3 wristTarget = MountHandGripIkSolver.ComputeWristTargetFromPalmGrip(
                        palmGrip,
                        handFwd,
                        rig.PalmOffsetMeters);

                    float baseLean = zephyr.SpineLeanGroundDeg;
                    float extraLean = MountHandGripIkSolver.ComputeExtraForwardLeanDeg(
                        baseLean,
                        MaxAllowedSpineLeanDeg,
                        rig.HipsToShoulderHeightMeters,
                        rig.ShoulderHalfWidthMeters,
                        wristTarget.Y - hipsY,
                        wristTarget.Z - hipsZ,
                        Math.Abs(wristTarget.X),
                        maxArm,
                        0.94f);

                    Assert.GreaterOrEqual(extraLean, 0f, sideLabel + ": extra forward lean must be non-negative.");
                    float totalLean = baseLean + extraLean;
                    Assert.LessOrEqual(totalLean, MaxAllowedSpineLeanDeg + 1e-4f,
                        sideLabel + ": total spine lean must stay within max allowed lean.");

                    double leanRad = totalLean * (Math.PI / 180.0);
                    MountVec3 shoulder = new MountVec3(
                        sideSign * rig.ShoulderHalfWidthMeters,
                        hipsY + rig.HipsToShoulderHeightMeters * (float)Math.Cos(leanRad),
                        hipsZ + rig.HipsToShoulderHeightMeters * (float)Math.Sin(leanRad));

                    float initialDist = (wristTarget - shoulder).Magnitude;
                    if (initialDist > maxArm * 0.90f && rig.MaxClavicleProtractionMeters > 0f)
                    {
                        MountVec3 towardWrist = (wristTarget - shoulder).Normalized(new MountVec3(0f, 0f, 1f));
                        shoulder = shoulder + towardWrist * rig.MaxClavicleProtractionMeters;
                    }

                    MountVec3 poleHint = new MountVec3(sideSign * 0.55f, -0.78f, -0.28f);
                    TwoBoneArmIkResult ik = MountHandGripIkSolver.SolveTwoBoneArmIk(
                        shoulder,
                        wristTarget,
                        rig.UpperArmLengthMeters,
                        rig.ForeArmLengthMeters,
                        poleHint);

                    Assert.IsTrue(ik.Solved, sideLabel + ": IK must solve.");
                    Assert.Less(ik.ResidualErrorMeters, OneMillimeterMeters,
                        sideLabel + ": final IK residual error must be < 1 mm (got "
                        + ik.ResidualErrorMeters.ToString("F5", CultureInfo.InvariantCulture) + " m).");

                    // Natural elbow bend: cos(flexion) strictly inside (-0.5, 0.95) => ~18..120 deg bend.
                    float dirDot = MountVec3.Dot(ik.UpperArmDirection, ik.ForeArmDirection);
                    Assert.Greater(dirDot, -0.50f, sideLabel + ": elbow folded excessively.");
                    Assert.Less(dirDot, 0.95f, sideLabel + ": elbow locked too straight without natural bend.");

                    MountVec3 targetDir = (wristTarget - shoulder).Normalized(new MountVec3(0f, 0f, 1f));
                    MountVec3 elbowRel = ik.ElbowPosition - shoulder;
                    MountVec3 elbowPerp = elbowRel - targetDir * MountVec3.Dot(elbowRel, targetDir);
                    Assert.Less(elbowPerp.Y, 0f, sideLabel + ": elbow should bend naturally downward.");
                }
            }
        }

        [Test]
        public void SourceGuards_HandGripIkWiredAfterSeatOffset_AndFingerCurlPreserved()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            // 1) HeroMountRigController.cs wiring guards
            string rigCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/HeroMountRigController.cs"));
            string applySeatBody = ExtractMethodBody(
                rigCode,
                @"\bvoid\s+ApplyRiderSeatOffset\s*\(",
                "ApplyRiderSeatOffset");

            Match caseAMatch = Regex.Match(
                applySeatBody,
                @"\bif\s*\(\s*_hasWrappedVisual\s*&&\s*_riderOffsetPivot\s*!=\s*null\s*\)\s*\{");
            Assert.IsTrue(caseAMatch.Success,
                "ApplyRiderSeatOffset must contain the Case A (_hasWrappedVisual && _riderOffsetPivot != null) branch.");
            int caseAOpenIdx = applySeatBody.IndexOf('{', caseAMatch.Index);
            int caseACloseIdx = FindMatchingBraceIndex(applySeatBody, caseAOpenIdx, "ApplyRiderSeatOffset Case A");
            string caseABody = applySeatBody.Substring(caseAOpenIdx, caseACloseIdx - caseAOpenIdx + 1);
            Assert.IsFalse(Regex.IsMatch(caseABody, @"\breturn\s*;"),
                "ApplyRiderSeatOffset Case A must not return early before invoking ApplyRiderHandGripIk.");

            Match ikCallMatch = Regex.Match(
                applySeatBody,
                @"\bApplyRiderHandGripIk\s*\(\s*seatProfile\s*,\s*clampedBoneDelta\s*\)\s*;");
            Assert.IsTrue(ikCallMatch.Success,
                "ApplyRiderSeatOffset must call ApplyRiderHandGripIk(seatProfile, clampedBoneDelta);.");
            Assert.Greater(ikCallMatch.Index, caseACloseIdx,
                "ApplyRiderHandGripIk must execute after the Case A/B seat positioning block.");

            string applyIkBody = ExtractMethodBody(
                rigCode,
                @"\bvoid\s+ApplyRiderHandGripIk\s*\(",
                "ApplyRiderHandGripIk");
            Assert.IsTrue(Regex.IsMatch(applyIkBody, @"\bHasHandGripTargets\b"),
                "ApplyRiderHandGripIk must guard on seatProfile.HasHandGripTargets.");
            Assert.IsTrue(Regex.IsMatch(applyIkBody, @"\b_heroAnim\.ApplyMountedHandGripIk\s*\("),
                "ApplyRiderHandGripIk must call _heroAnim.ApplyMountedHandGripIk(...).");

            // 2) HeroAnimationController.Mount.cs guards
            string animMountCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/HeroAnimationController.Mount.cs"));
            string applyAnimIkBody = ExtractMethodBody(
                animMountCode,
                @"\bvoid\s+ApplyMountedHandGripIk\s*\(",
                "ApplyMountedHandGripIk");

            string[] requiredCalls =
            {
                "MountHandGripIkSolver.SolveTwoBoneArmIk",
                "MountHandGripIkSolver.ComputeWristTargetFromPalmGrip",
                "MountHandGripIkSolver.ComputeExtraForwardLeanDeg",
                "OrientHandWithAxes",
                "AimBoneToward"
            };

            for (int i = 0; i < requiredCalls.Length; i++)
            {
                string token = requiredCalls[i];
                Assert.IsTrue(applyAnimIkBody.Contains(token),
                    "ApplyMountedHandGripIk must call " + token + ".");
            }

            // 3) Pure LF, trailing LF, and zero forbidden Unicode glyphs across all created/edited files
            var hygieneViolations = new List<string>();
            for (int i = 0; i < CheckedSourceRelativePaths.Length; i++)
            {
                string rel = CheckedSourceRelativePaths[i];
                string fullPath = ResolveAssetPath(assetsRoot, rel);
                Assert.IsTrue(File.Exists(fullPath), "Expected file missing: " + fullPath);

                byte[] bytes = File.ReadAllBytes(fullPath);
                int crCount = 0;
                for (int b = 0; b < bytes.Length; b++)
                {
                    if (bytes[b] == (byte)'\r') crCount++;
                }

                if (crCount > 0)
                {
                    hygieneViolations.Add(rel + ": contains " + crCount + " CR bytes (must be pure LF).");
                }

                if (bytes.Length == 0 || bytes[bytes.Length - 1] != (byte)'\n')
                {
                    hygieneViolations.Add(rel + ": missing trailing LF newline.");
                }

                List<string> glyphHits = ScanFileForForbiddenUnicodeAndEscapes(fullPath);
                for (int g = 0; g < glyphHits.Count; g++)
                {
                    hygieneViolations.Add(rel + ": forbidden glyph " + glyphHits[g]);
                }
            }

            Assert.IsEmpty(hygieneViolations,
                "Mount handlebar hand-grip IK hygiene checks failed:\n" + string.Join("\n", hygieneViolations));
        }
    }
}
