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
    /// Pure C# EditMode verification suite (zero Unity engine or editor dependencies) guarding:
    /// 1) MountSeatCatalog covers all 14 mounts with valid geometry, finite angles, follow factors,
    ///    and hero-scale-invariant ComputeTargetHipsAboveSeat behavior with NaN/Inf/negative guards.
    /// 2) MountCatalog SeatOffsetY/SeatOffsetZ/SeatYawOffsetDegrees stay synchronized with MountSeatCatalog.
    /// 3) Hover vehicles and key creatures clear hull/fairing/crest/barrel geometry.
    /// 4) Source guards confirm unified Hips anchoring, SetMountedPoseProfile, hero-scale neutralization,
    ///    LateUpdate IsMountedPoseActive safety guards, pure LF, and zero forbidden Unicode glyphs.
    /// 5) All 14 SaddleAnchorBoneName entries exist as actual LimbNode bones inside each binary FBX.
    /// </summary>
    [TestFixture]
    public sealed class MountRiderSeatFitTests
    {
        private const int ExpectedMountCount = 14;
        private const float CatalogSyncTolerance = 0.02f;
        private const float FallbackHipsToUpLegMeters = 0.06f;
        private const float FallbackThighLengthMeters = 0.39f;

        private static readonly byte[] FbxBinaryMagic = Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0");
        private static readonly byte[] FbxModelMarker = Encoding.ASCII.GetBytes("\0\u0001Model");
        private static readonly byte[] FbxLimbNodeBytes = Encoding.ASCII.GetBytes("LimbNode");

        private static readonly string[] MountSeatingSourceRelativePaths =
        {
            "Scripts/Core/Mounts/MountSeatCatalog.cs",
            "Scripts/Core/Mounts/MountCatalog.cs",
            "Scripts/Presentation/Mounts/HeroMountRigController.cs",
            "Scripts/Presentation/HeroAnimationController.Mount.cs",
            "Scripts/Presentation/HeroRuntimeSpawnAndLocomotion.cs",
            "Scripts/Presentation/PlanetSurfaceRenderer.cs",
            "Scripts/Presentation/KharDunSceneRuntimeController.cs",
            "Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.cs",
            "Scripts/Presentation/CharacterIdlePersonalityDriver.cs",
            "Scripts/Presentation/VaelMora/VaelMoraSwimPoseLayer.cs",
            "Scripts/Presentation/HeroAnimationController.DirectionalBlend.cs",
            "Tests/EditMode/MountRiderSeatFitTests.cs"
        };

        private static readonly string[] IsMountedGuardRelativePaths =
        {
            "Scripts/Presentation/HeroRuntimeSpawnAndLocomotion.cs",
            "Scripts/Presentation/PlanetSurfaceRenderer.cs",
            "Scripts/Presentation/KharDunSceneRuntimeController.cs",
            "Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.cs",
            "Scripts/Presentation/CharacterIdlePersonalityDriver.cs",
            "Scripts/Presentation/VaelMora/VaelMoraSwimPoseLayer.cs",
            "Scripts/Presentation/HeroAnimationController.DirectionalBlend.cs"
        };

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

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

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static void AssertProfileFiniteAndValid(MountSeatProfile p, string label)
        {
            Assert.IsNotNull(p, label + ": profile must not be null.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(p.MountId), label + ": MountId must not be empty.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(p.SaddleAnchorBoneName), label + ": SaddleAnchorBoneName must not be empty.");
            Assert.IsTrue(Enum.IsDefined(typeof(MountRiderPoseKind), p.PoseKind), label + ": invalid PoseKind " + p.PoseKind);

            Assert.IsTrue(IsFinite(p.SeatLocalX), label + ": SeatLocalX not finite");
            Assert.IsTrue(IsFinite(p.SeatLocalY), label + ": SeatLocalY not finite");
            Assert.IsTrue(IsFinite(p.SeatLocalZ), label + ": SeatLocalZ not finite");
            Assert.IsTrue(IsFinite(p.SeatYawOffsetDegrees), label + ": SeatYawOffsetDegrees not finite");
            Assert.IsTrue(IsFinite(p.ExtraPelvisClearanceMeters), label + ": ExtraPelvisClearanceMeters not finite");
            Assert.IsTrue(IsFinite(p.ThighAbductionDeg), label + ": ThighAbductionDeg not finite");
            Assert.IsTrue(IsFinite(p.ThighForwardPitchGroundDeg), label + ": ThighForwardPitchGroundDeg not finite");
            Assert.IsTrue(IsFinite(p.ThighForwardPitchFlightDeg), label + ": ThighForwardPitchFlightDeg not finite");
            Assert.IsTrue(IsFinite(p.KneeBendGroundDeg), label + ": KneeBendGroundDeg not finite");
            Assert.IsTrue(IsFinite(p.KneeBendFlightDeg), label + ": KneeBendFlightDeg not finite");
            Assert.IsTrue(IsFinite(p.AnklePitchGroundDeg), label + ": AnklePitchGroundDeg not finite");
            Assert.IsTrue(IsFinite(p.AnklePitchFlightDeg), label + ": AnklePitchFlightDeg not finite");
            Assert.IsTrue(IsFinite(p.SpineLeanGroundDeg), label + ": SpineLeanGroundDeg not finite");
            Assert.IsTrue(IsFinite(p.SpineLeanFlightDeg), label + ": SpineLeanFlightDeg not finite");
            Assert.IsTrue(IsFinite(p.ArmForwardPitchDeg), label + ": ArmForwardPitchDeg not finite");
            Assert.IsTrue(IsFinite(p.ArmSpreadDeg), label + ": ArmSpreadDeg not finite");
            Assert.IsTrue(IsFinite(p.ElbowBendDeg), label + ": ElbowBendDeg not finite");
            Assert.IsTrue(IsFinite(p.HandGripPitchDeg), label + ": HandGripPitchDeg not finite");
            Assert.IsTrue(IsFinite(p.PitchFollowFactor), label + ": PitchFollowFactor not finite");
            Assert.IsTrue(IsFinite(p.RollFollowFactor), label + ": RollFollowFactor not finite");
            Assert.IsTrue(IsFinite(p.ReferenceWidthMeters), label + ": ReferenceWidthMeters not finite");
            Assert.IsTrue(IsFinite(p.ReferenceHeightMeters), label + ": ReferenceHeightMeters not finite");
            Assert.IsTrue(IsFinite(p.ReferenceLengthMeters), label + ": ReferenceLengthMeters not finite");
            Assert.IsTrue(IsFinite(p.MaxFlankHalfWidthMeters), label + ": MaxFlankHalfWidthMeters not finite");

            Assert.Greater(p.ReferenceWidthMeters, 0f, label + ": ReferenceWidthMeters must be > 0.");
            Assert.Greater(p.ReferenceHeightMeters, 0f, label + ": ReferenceHeightMeters must be > 0.");
            Assert.Greater(p.ReferenceLengthMeters, 0f, label + ": ReferenceLengthMeters must be > 0.");
            Assert.Greater(p.MaxFlankHalfWidthMeters, 0f, label + ": MaxFlankHalfWidthMeters must be > 0.");
            Assert.GreaterOrEqual(p.ExtraPelvisClearanceMeters, 0f, label + ": ExtraPelvisClearanceMeters must be >= 0.");

            Assert.Greater(p.SeatLocalY, 0.4f, label + ": SeatLocalY must be > 0.4f.");
            Assert.Less(p.SeatLocalY, p.ReferenceHeightMeters, label + ": SeatLocalY must be < ReferenceHeightMeters.");

            float halfLen = 0.5f * p.ReferenceLengthMeters;
            Assert.Greater(p.SeatLocalZ, -halfLen, label + ": SeatLocalZ must be > -0.5 * ReferenceLengthMeters.");
            Assert.Less(p.SeatLocalZ, halfLen, label + ": SeatLocalZ must be < 0.5 * ReferenceLengthMeters.");

            Assert.GreaterOrEqual(p.ThighAbductionDeg, 5f, label + ": ThighAbductionDeg must be >= 5.");
            Assert.LessOrEqual(p.ThighAbductionDeg, 65f, label + ": ThighAbductionDeg must be <= 65.");

            Assert.Greater(p.PitchFollowFactor, 0f, label + ": PitchFollowFactor must be > 0.");
            Assert.LessOrEqual(p.PitchFollowFactor, 1f, label + ": PitchFollowFactor must be <= 1.");
            Assert.Greater(p.RollFollowFactor, 0f, label + ": RollFollowFactor must be > 0.");
            Assert.LessOrEqual(p.RollFollowFactor, 1f, label + ": RollFollowFactor must be <= 1.");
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

        private static string ExtractBraceBlock(string text, int openBraceIndex, string label)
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
                        return text.Substring(openBraceIndex, i - openBraceIndex + 1);
                    }
                }
            }

            Assert.Fail(label + ": closing '}' not found.");
            return string.Empty;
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

        private static bool StartsWithBytes(byte[] buffer, byte[] prefix)
        {
            if (buffer == null || prefix == null || buffer.Length < prefix.Length)
            {
                return false;
            }

            for (int i = 0; i < prefix.Length; i++)
            {
                if (buffer[i] != prefix[i]) return false;
            }

            return true;
        }

        private static int IndexOfBytes(byte[] haystack, byte[] needle, int startIndex)
        {
            int limit = haystack.Length - needle.Length;
            for (int i = startIndex; i <= limit; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j])
                    {
                        match = false;
                        break;
                    }
                }

                if (match) return i;
            }

            return -1;
        }

        private static bool BytesEqualAt(byte[] buffer, int offset, byte[] expected)
        {
            if (offset < 0 || offset + expected.Length > buffer.Length)
            {
                return false;
            }

            for (int i = 0; i < expected.Length; i++)
            {
                if (buffer[offset + i] != expected[i]) return false;
            }

            return true;
        }

        private static uint ReadUInt32LE(byte[] buffer, int offset)
        {
            return (uint)(buffer[offset]
                | (buffer[offset + 1] << 8)
                | (buffer[offset + 2] << 16)
                | (buffer[offset + 3] << 24));
        }

        private static HashSet<string> ReadFbxLimbNodeBoneNames(string fbxPath)
        {
            byte[] data = File.ReadAllBytes(fbxPath);
            Assert.IsTrue(StartsWithBytes(data, FbxBinaryMagic),
                "Not a valid binary FBX file: " + fbxPath);

            var bones = new HashSet<string>(StringComparer.Ordinal);
            int idx = 0;
            while (idx < data.Length)
            {
                int pos = IndexOfBytes(data, FbxModelMarker, idx);
                if (pos < 0)
                {
                    break;
                }

                // FBX binary string property layout: 'S' (0x53), uint32 little-endian length, UTF-8 bytes.
                for (int nameLen = 1; nameLen < 128; nameLen++)
                {
                    int strStart = pos - nameLen;
                    if (strStart < 5)
                    {
                        break;
                    }

                    if (data[strStart - 5] != (byte)'S')
                    {
                        continue;
                    }

                    uint recLen = ReadUInt32LE(data, strStart - 4);
                    if (recLen != (uint)(nameLen + FbxModelMarker.Length))
                    {
                        continue;
                    }

                    int typeTagOffset = pos + FbxModelMarker.Length;
                    if (typeTagOffset + 5 <= data.Length && data[typeTagOffset] == (byte)'S')
                    {
                        uint typeLen = ReadUInt32LE(data, typeTagOffset + 1);
                        if (typeLen == (uint)FbxLimbNodeBytes.Length
                            && BytesEqualAt(data, typeTagOffset + 5, FbxLimbNodeBytes))
                        {
                            string boneName = Encoding.UTF8.GetString(data, strStart, nameLen);
                            bones.Add(boneName);
                        }
                    }

                    break;
                }

                idx = pos + FbxModelMarker.Length;
            }

            return bones;
        }

        [Test]
        public void All14Mounts_HaveExactSeatProfile_WithValidGeometry()
        {
            Assert.AreEqual(ExpectedMountCount, MountSeatCatalog.ExpectedMountCount,
                "MountSeatCatalog.ExpectedMountCount must be 14.");
            Assert.AreEqual(ExpectedMountCount, MountSeatCatalog.All.Count,
                "MountSeatCatalog.All must contain exactly 14 mount seat profiles.");
            Assert.AreEqual(ExpectedMountCount, MountCatalog.All.Count,
                "MountCatalog.All must contain exactly 14 mount definitions.");

            var seatIds = new HashSet<string>(StringComparer.Ordinal);
            var seatIdsIgnoreCase = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < MountSeatCatalog.All.Count; i++)
            {
                MountSeatProfile p = MountSeatCatalog.All[i];
                AssertProfileFiniteAndValid(p, "MountSeatCatalog.All[" + i + "] (" + (p != null ? p.MountId : "null") + ")");

                Assert.IsTrue(seatIds.Add(p.MountId), "Duplicate mount ID in MountSeatCatalog: " + p.MountId);
                Assert.IsTrue(seatIdsIgnoreCase.Add(p.MountId), "Case-insensitive duplicate mount ID in MountSeatCatalog: " + p.MountId);

                MountSeatProfile lookedUp = MountSeatCatalog.GetForMount(p.MountId);
                Assert.IsNotNull(lookedUp, "GetForMount returned null for " + p.MountId);
                Assert.AreEqual(p.MountId, lookedUp.MountId, "GetForMount mismatch for " + p.MountId);

                float kael = p.ComputeTargetHipsAboveSeat(0.064f, 0.420f);
                float aelira = p.ComputeTargetHipsAboveSeat(0.053f, 0.345f);
                float valerius = p.ComputeTargetHipsAboveSeat(0.066f, 0.431f);
                float luminar = p.ComputeTargetHipsAboveSeat(0.051f, 0.332f);

                Assert.AreEqual(0.064f + 0.22f * 0.420f + p.ExtraPelvisClearanceMeters, kael, 0.0001f, p.MountId + " Kael");
                Assert.AreEqual(0.053f + 0.22f * 0.345f + p.ExtraPelvisClearanceMeters, aelira, 0.0001f, p.MountId + " Aelira");
                Assert.AreEqual(0.066f + 0.22f * 0.431f + p.ExtraPelvisClearanceMeters, valerius, 0.0001f, p.MountId + " Valerius");
                Assert.AreEqual(0.051f + 0.22f * 0.332f + p.ExtraPelvisClearanceMeters, luminar, 0.0001f, p.MountId + " Luminar");

                Assert.IsTrue(luminar > 0f && luminar < aelira && aelira < kael && kael < valerius,
                    p.MountId + ": hero hips-above-seat must order Luminar < Aelira < Kael < Valerius.");

                float expectedFallback = FallbackHipsToUpLegMeters + 0.22f * FallbackThighLengthMeters + p.ExtraPelvisClearanceMeters;
                float[] invalidCases =
                {
                    p.ComputeTargetHipsAboveSeat(float.NaN, 0.420f),
                    p.ComputeTargetHipsAboveSeat(0.064f, float.NaN),
                    p.ComputeTargetHipsAboveSeat(float.PositiveInfinity, 0.420f),
                    p.ComputeTargetHipsAboveSeat(0.064f, float.NegativeInfinity),
                    p.ComputeTargetHipsAboveSeat(-0.10f, 0.420f),
                    p.ComputeTargetHipsAboveSeat(0.064f, -0.50f),
                    p.ComputeTargetHipsAboveSeat(float.NaN, float.PositiveInfinity),
                    p.ComputeTargetHipsAboveSeat(-1f, -1f)
                };

                for (int c = 0; c < invalidCases.Length; c++)
                {
                    Assert.IsTrue(IsFinite(invalidCases[c]), p.MountId + ": invalid input produced non-finite value at case " + c);
                    Assert.Greater(invalidCases[c], 0f, p.MountId + ": invalid input must stay positive at case " + c);
                }

                Assert.AreEqual(expectedFallback, invalidCases[6], 0.0005f, p.MountId + ": NaN/Inf must use safe fallback.");
                Assert.AreEqual(expectedFallback, invalidCases[7], 0.0005f, p.MountId + ": negative inputs must use safe fallback.");
            }

            var catalogIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < MountCatalog.All.Count; i++)
            {
                string id = MountCatalog.All[i].Id;
                Assert.IsTrue(catalogIds.Add(id), "Duplicate mount ID in MountCatalog: " + id);
                Assert.IsTrue(seatIds.Contains(id), "MountCatalog ID missing from MountSeatCatalog: " + id);
            }

            Assert.IsTrue(seatIds.SetEquals(catalogIds),
                "MountSeatCatalog and MountCatalog must contain the exact same 14 mount IDs.");

            MountSeatProfile starter = MountSeatCatalog.GetForMount(MountCatalog.DefaultStarterMountId);
            Assert.AreEqual(MountCatalog.DefaultStarterMountId, starter.MountId);
            Assert.AreEqual(starter.MountId, MountSeatCatalog.GetForMount(null).MountId);
            Assert.AreEqual(starter.MountId, MountSeatCatalog.GetForMount(string.Empty).MountId);
            Assert.AreEqual(starter.MountId, MountSeatCatalog.GetForMount("   ").MountId);
            Assert.AreEqual(starter.MountId, MountSeatCatalog.GetForMount("mount_unknown_xyz").MountId);

            MountSeatProfile fallback = MountSeatCatalog.CreateDefaultFallback();
            AssertProfileFiniteAndValid(fallback, "CreateDefaultFallback");
        }

        [Test]
        public void MountCatalog_SeatOffsets_MatchMountSeatCatalog()
        {
            Assert.AreEqual(ExpectedMountCount, MountCatalog.All.Count);
            var drift = new List<string>();

            for (int i = 0; i < MountCatalog.All.Count; i++)
            {
                MountDefinition def = MountCatalog.All[i];
                MountSeatProfile seat = MountSeatCatalog.GetForMount(def.Id);
                Assert.AreEqual(def.Id, seat.MountId, "Missing exact seat profile for " + def.Id);

                float dy = Math.Abs(def.SeatOffsetY - seat.SeatLocalY);
                float dz = Math.Abs(def.SeatOffsetZ - seat.SeatLocalZ);
                float dyaw = Math.Abs(def.SeatYawOffsetDegrees - seat.SeatYawOffsetDegrees);

                if (dy > CatalogSyncTolerance)
                {
                    drift.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}: SeatOffsetY={1:F3} vs SeatLocalY={2:F3} (diff {3:F3})",
                        def.Id, def.SeatOffsetY, seat.SeatLocalY, dy));
                }

                if (dz > CatalogSyncTolerance)
                {
                    drift.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}: SeatOffsetZ={1:F3} vs SeatLocalZ={2:F3} (diff {3:F3})",
                        def.Id, def.SeatOffsetZ, seat.SeatLocalZ, dz));
                }

                if (dyaw > CatalogSyncTolerance)
                {
                    drift.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}: SeatYawOffsetDegrees={1:F3} vs SeatYawOffsetDegrees={2:F3} (diff {3:F3})",
                        def.Id, def.SeatYawOffsetDegrees, seat.SeatYawOffsetDegrees, dyaw));
                }
            }

            Assert.IsEmpty(drift,
                "MountCatalog and MountSeatCatalog seat offsets drifted beyond " + CatalogSyncTolerance + ":\n"
                + string.Join("\n", drift));
        }

        [Test]
        public void HoverVehiclesAndKeyCreatures_ClearHullAndCrest()
        {
            MountSeatProfile skiff = MountSeatCatalog.GetForMount("mount_anu_solaris_skiff");
            Assert.AreEqual("mount_anu_solaris_skiff", skiff.MountId);
            Assert.AreEqual(MountRiderPoseKind.HoverPilotDeck, skiff.PoseKind);
            Assert.LessOrEqual(skiff.SeatLocalZ, -0.12f, "Solaris Skiff seat must clear front arch at z=+0.04.");
            Assert.GreaterOrEqual(skiff.SeatLocalY, 0.80f, "Solaris Skiff seat must clear solid deck so boots stay above deck (>= 0.80m).");
            Assert.LessOrEqual(skiff.SeatLocalY, 0.90f, "Solaris Skiff seat must not float excessively above the deck (<= 0.90m).");
            Assert.LessOrEqual(skiff.SpineLeanGroundDeg, 8f, "Solaris Skiff pilot posture must remain upright (<= 8 deg).");
            Assert.LessOrEqual(skiff.ThighAbductionDeg, 22f, "Solaris Skiff pilot legs must stay on deck, not straddle pontoon (<= 22 deg).");

            MountSeatProfile zephyr = MountSeatCatalog.GetForMount("mount_anu_zephyr_speeder");
            Assert.AreEqual("mount_anu_zephyr_speeder", zephyr.MountId);
            Assert.AreEqual(MountRiderPoseKind.HoverStraddleBike, zephyr.PoseKind);
            Assert.LessOrEqual(zephyr.SeatLocalZ, -0.35f, "Zephyr Speeder seat must clear rising front fairing.");
            Assert.GreaterOrEqual(zephyr.SeatLocalY, 0.82f, "Zephyr Speeder seat must clear the saddle trough (>= 0.82m).");

            MountSeatProfile drill = MountSeatCatalog.GetForMount("mount_void_prism_drill");
            Assert.AreEqual("mount_void_prism_drill", drill.MountId);
            Assert.AreEqual(MountRiderPoseKind.HoverPilotPod, drill.PoseKind);
            Assert.GreaterOrEqual(drill.SeatLocalY, 1.65f, "Void Prism Drill seat must clear 1.70m solid prism hull.");
            Assert.LessOrEqual(drill.SeatLocalZ, -0.05f, "Void Prism Drill seat must sit behind forward ridge.");

            MountSeatProfile draco = MountSeatCatalog.GetForMount("mount_anu_draco_seraph");
            Assert.AreEqual("mount_anu_draco_seraph", draco.MountId);
            Assert.GreaterOrEqual(draco.SeatLocalY, 1.52f, "Draco-Seraph seat must clear dorsal ridge at z=+0.25 (>= 1.52m).");

            MountSeatProfile khor = MountSeatCatalog.GetForMount("mount_anu_khor_lupine");
            Assert.AreEqual("mount_anu_khor_lupine", khor.MountId);
            Assert.GreaterOrEqual(khor.SeatLocalY, 1.55f, "Khor-Lupine seat must sit on top of spine crest (>= 1.55m).");

            MountSeatProfile siren = MountSeatCatalog.GetForMount("mount_astral_siren_leviathan");
            Assert.AreEqual("mount_astral_siren_leviathan", siren.MountId);
            Assert.GreaterOrEqual(siren.SeatLocalY, 2.70f, "Astral Siren Leviathan seat must sit atop coiled shelf (>= 2.70m).");
            Assert.GreaterOrEqual(siren.SeatLocalX, 0.04f, "Astral Siren Leviathan seat must track +X shifted coil (>= 0.04m).");

            MountSeatProfile comet = MountSeatCatalog.GetForMount("mount_solar_comet_steed");
            Assert.AreEqual("mount_solar_comet_steed", comet.MountId);
            Assert.GreaterOrEqual(comet.SeatLocalX, 0.10f, "Solar Comet Steed seat must track S-curved +X spine (>= 0.10m).");

            MountSeatProfile capy = MountSeatCatalog.GetForMount("mount_capy_serafim");
            Assert.AreEqual("mount_capy_serafim", capy.MountId);
            Assert.GreaterOrEqual(capy.ThighAbductionDeg, 50f, "Capy-Serafim requires wide thigh abduction (>= 50 deg).");

            MountSeatProfile aurora = MountSeatCatalog.GetForMount("mount_spectral_aurora_steed");
            Assert.AreEqual("mount_spectral_aurora_steed", aurora.MountId);
            Assert.GreaterOrEqual(aurora.ThighAbductionDeg, 50f, "Spectral Aurora Steed requires wide thigh abduction (>= 50 deg).");
        }

        [Test]
        public void SourceGuards_UnifiedHipsAnchoring_PoseProfile_AndLateUpdateSafety()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            // 1) HeroMountRigController.cs guards
            string rigCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/HeroMountRigController.cs"));
            Assert.IsTrue(Regex.IsMatch(rigCode, @"\bMountSeatCatalog\b"),
                "HeroMountRigController.cs must reference MountSeatCatalog.");
            Assert.IsTrue(Regex.IsMatch(rigCode, @"\b_saddleTrackBone\b"),
                "HeroMountRigController.cs must track _saddleTrackBone.");
            Assert.IsTrue(Regex.IsMatch(rigCode, @"\bSetMountedPoseProfile\s*\("),
                "HeroMountRigController.cs must call SetMountedPoseProfile.");
            Assert.IsTrue(Regex.IsMatch(rigCode, @"\b_mountVisualPivot\.localScale\s*=\s*new\s+Vector3\s*\(\s*1f?\s*/"),
                "HeroMountRigController.cs must neutralize hero scale on _mountVisualPivot.localScale.");
            Assert.IsTrue(Regex.IsMatch(rigCode, @"\bMountBoundsUtility\s*\."),
                "HeroMountRigController.cs must keep using MountBoundsUtility.");

            string applySeatBody = ExtractMethodBody(
                rigCode,
                @"\bvoid\s+ApplyRiderSeatOffset\s*\(",
                "ApplyRiderSeatOffset");
            Assert.IsTrue(Regex.IsMatch(applySeatBody, @"\b_riderOffsetPivot\b"),
                "ApplyRiderSeatOffset must handle Case A (_riderOffsetPivot).");
            Assert.IsTrue(Regex.IsMatch(applySeatBody, @"\b_fallbackHipsBone\b"),
                "ApplyRiderSeatOffset must handle Case B (_fallbackHipsBone).");
            Assert.IsTrue(Regex.IsMatch(applySeatBody, @"\bhipsWorldPos\b")
                || Regex.Matches(applySeatBody, @"\b[A-Za-z0-9_]*[Hh]ips[A-Za-z0-9_]*\.position\b").Count >= 2,
                "ApplyRiderSeatOffset must anchor Hips world position in both Case A and Case B.");

            // 2) HeroAnimationController.Mount.cs guards
            string animMountCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/HeroAnimationController.Mount.cs"));
            Assert.IsTrue(Regex.IsMatch(animMountCode, @"(?m)^\s*using\s+UnityEngine\.Playables\s*;"),
                "HeroAnimationController.Mount.cs must keep using UnityEngine.Playables;.");
            Assert.IsTrue(Regex.IsMatch(animMountCode, @"\bvoid\s+SetMountedPoseProfile\s*\(\s*MountSeatProfile\b"),
                "HeroAnimationController.Mount.cs must define SetMountedPoseProfile(MountSeatProfile ...).");
            string applyPoseBody = ExtractMethodBody(
                animMountCode,
                @"\bvoid\s+ApplyMountedPoseLateUpdate\s*\(",
                "ApplyMountedPoseLateUpdate");
            Assert.IsTrue(
                Regex.IsMatch(applyPoseBody, @"\bAimBoneToward\s*\(\s*_mountLeftFoot\b")
                && Regex.IsMatch(applyPoseBody, @"\bAimBoneToward\s*\(\s*_mountRightFoot\b"),
                "ApplyMountedPoseLateUpdate must actively rotate Left/Right Foot bones via AimBoneToward.");
            Assert.IsTrue(
                Regex.IsMatch(applyPoseBody, @"\b(?:OrientHandWithAxes|AimBoneToward)\s*\(\s*_mountLeftHand\b")
                && Regex.IsMatch(applyPoseBody, @"\b(?:OrientHandWithAxes|AimBoneToward)\s*\(\s*_mountRightHand\b"),
                "ApplyMountedPoseLateUpdate must actively rotate Left/Right Hand bones.");

            // 3) All 7 runtime/LateUpdate/foot-offset scripts must guard IsMountedPoseActive
            var missingGuard = new List<string>();
            for (int i = 0; i < IsMountedGuardRelativePaths.Length; i++)
            {
                string rel = IsMountedGuardRelativePaths[i];
                string code = StripCSharpComments(ReadAssetText(assetsRoot, rel));
                if (!Regex.IsMatch(code, @"\bIsMountedPoseActive\b"))
                {
                    missingGuard.Add(rel);
                }
            }

            Assert.IsEmpty(missingGuard,
                "Scripts missing IsMountedPoseActive safety guard:\n" + string.Join("\n", missingGuard));

            string spawnCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/HeroRuntimeSpawnAndLocomotion.cs"));
            string excludeBoundsBody = ExtractMethodBody(
                spawnCode,
                @"\bprivate\s+static\s+bool\s+ShouldExcludeFromCharacterBounds\s*\(",
                "ShouldExcludeFromCharacterBounds");
            Assert.IsTrue(excludeBoundsBody.Contains("\"MountVisualPivot\""),
                "ShouldExcludeFromCharacterBounds must exclude MountVisualPivot.");

            // 4) Pure LF, trailing LF, and zero forbidden Unicode across all mount seating scripts
            var hygieneViolations = new List<string>();
            for (int i = 0; i < MountSeatingSourceRelativePaths.Length; i++)
            {
                string rel = MountSeatingSourceRelativePaths[i];
                string fullPath = ResolveAssetPath(assetsRoot, rel);
                Assert.IsTrue(File.Exists(fullPath), "Expected mount seating script missing: " + fullPath);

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
                "Mount seating script hygiene checks failed:\n" + string.Join("\n", hygieneViolations));
        }

        [Test]
        public void All14SaddleAnchorBones_ExistInBinaryFbx()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            Assert.AreEqual(ExpectedMountCount, MountSeatCatalog.All.Count,
                "MountSeatCatalog.All must contain 14 mount profiles.");

            var failures = new List<string>();
            for (int i = 0; i < MountSeatCatalog.All.Count; i++)
            {
                MountSeatProfile seat = MountSeatCatalog.All[i];
                MountDefinition def = MountCatalog.Get(seat.MountId);
                if (def == null)
                {
                    failures.Add(seat.MountId + ": missing in MountCatalog.");
                    continue;
                }

                string fbxRel = "Resources/" + def.ModelResourcePath + ".fbx";
                string fbxPath = ResolveAssetPath(assetsRoot, fbxRel);
                if (!File.Exists(fbxPath))
                {
                    failures.Add(seat.MountId + ": missing FBX file " + fbxRel);
                    continue;
                }

                HashSet<string> bones = ReadFbxLimbNodeBoneNames(fbxPath);
                if (!bones.Contains(seat.SaddleAnchorBoneName))
                {
                    failures.Add(seat.MountId + ": SaddleAnchorBoneName '" + seat.SaddleAnchorBoneName
                        + "' not found as LimbNode in " + Path.GetFileName(fbxPath)
                        + " (found: " + string.Join(", ", bones) + ")");
                }
            }

            Assert.IsEmpty(failures,
                "One or more mount SaddleAnchorBoneName entries were missing from their binary FBX:\n"
                + string.Join("\n", failures));
        }
    }
}
