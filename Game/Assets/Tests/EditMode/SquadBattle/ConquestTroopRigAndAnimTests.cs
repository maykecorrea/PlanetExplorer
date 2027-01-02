using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Pure-Core EditMode validation for all 47 Conquest troop, general, and monster FBX rigs,
    /// their Generic Unity ModelImporter .meta files (8 clip animations + unique GUIDs),
    /// and runtime animation hooks in SquadEntityView and ArchonBaseRuntimeController.
    /// </summary>
    public sealed class ConquestTroopRigAndAnimTests
    {
        private const long MinRiggedFbxBytes = 512000L; // 500 KB

        private static readonly string[] ExpectedClipNames =
        {
            "Spawn",
            "Idle",
            "Walk",
            "Attack",
            "Skill",
            "Skill2",
            "Hit",
            "Death",
        };

        private static readonly HashSet<string> LoopingClips = new HashSet<string>(StringComparer.Ordinal)
        {
            "Idle",
            "Walk",
        };

        // Canonical list of all 47 Conquest FBXs matching /tmp/conquista_rig_work/manifest_47.json.
        private static readonly string[] All47ModelPaths =
        {
            // GENERALS (6)
            "Models/ArchonBase/Generals/gen_archon_kralox",
            "Models/ArchonBase/Generals/gen_archon_malakor_avatar",
            "Models/ArchonBase/Generals/gen_archon_morthael",
            "Models/ArchonBase/Generals/gen_archon_nyxara",
            "Models/ArchonBase/Generals/gen_archon_vorath",
            "Models/ArchonBase/Generals/gen_archon_zephyra",

            // ARCHON_UNITS (18)
            "Models/ArchonBase/Units/arc_inf_acolyte",
            "Models/ArchonBase/Units/arc_inf_bombardier",
            "Models/ArchonBase/Units/arc_inf_marksman",
            "Models/ArchonBase/Units/arc_inf_stalker",
            "Models/ArchonBase/Units/arc_inf_templar",
            "Models/ArchonBase/Units/arc_inf_warlock",
            "Models/ArchonBase/Units/archon_aa_orbital_flak",
            "Models/ArchonBase/Units/archon_air_siphon_frigate",
            "Models/ArchonBase/Units/archon_cosmic_harpoon_corvette",
            "Models/ArchonBase/Units/archon_cosmic_wraith_fighter",
            "Models/ArchonBase/Units/archon_harvester_golem",
            "Models/ArchonBase/Units/archon_sw_volatile_spore",
            "Models/ArchonBase/Units/void_arcanista",
            "Models/ArchonBase/Units/void_drone",
            "Models/ArchonBase/Units/void_espectro",
            "Models/ArchonBase/Units/void_holografico",
            "Models/ArchonBase/Units/void_saqueador",
            "Models/ArchonBase/Units/void_tecela",

            // ANU_UNITS (5)
            "Models/SquadBattle/Units/anu_det_probe",
            "Models/SquadBattle/Units/anu_inf_stealth",
            "Models/SquadBattle/Units/exp_coletor",
            "Models/SquadBattle/Units/exp_coletor_drone",
            "Models/SquadBattle/Units/exp_coletor_golem",

            // CONQUEST_MONSTERS (18)
            "Models/ConquestMonsters/cq01_lebre_farpa_quartzo",
            "Models/ConquestMonsters/cq02_acaro_ferreiro",
            "Models/ConquestMonsters/cq03_morcego_lodo_fosforico",
            "Models/ConquestMonsters/cq04_andarilho_fungico",
            "Models/ConquestMonsters/cq05_hiena_escoria",
            "Models/ConquestMonsters/cq06_camaleao_lamina",
            "Models/ConquestMonsters/cq07_vigia_mil_olhos",
            "Models/ConquestMonsters/cq08_bisao_basalto",
            "Models/ConquestMonsters/cq09_rato_garimpeiro",
            "Models/ConquestMonsters/cq10_serpe_tempestade_ionica",
            "Models/ConquestMonsters/cq11_colosso_luloide_pantano",
            "Models/ConquestMonsters/cq12_centauro_aranha_obsidiana",
            "Models/ConquestMonsters/cq13_ogro_ferro_fundido",
            "Models/ConquestMonsters/cq14_manticora_alada_elemental",
            "Models/ConquestMonsters/cq15_tita_escavador_ancestral",
            "Models/ConquestMonsters/cq16_raia_vazio_abissal",
            "Models/ConquestMonsters/cq17_arauto_cefalopode_eclipse",
            "Models/ConquestMonsters/cq18_serpente_dragao_estelar",
        };

        private static readonly Regex FileFormatVersion2Regex =
            new Regex(@"^fileFormatVersion:\s*2\s*$", RegexOptions.Multiline);
        private static readonly Regex GuidRegex =
            new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex AnimationType2Regex =
            new Regex(@"^\s*animationType:\s*2\s*$", RegexOptions.Multiline);
        private static readonly Regex ImportAnimation1Regex =
            new Regex(@"^\s*importAnimation:\s*1\s*$", RegexOptions.Multiline);
        private static readonly Regex LegacyGenerateAnimations4Regex =
            new Regex(@"^\s*legacyGenerateAnimations:\s*4\s*$", RegexOptions.Multiline);
        private static readonly Regex MeshCompressionZeroRegex =
            new Regex(@"^\s*meshCompression:\s*0\s*$", RegexOptions.Multiline);
        private static readonly Regex BakeAxisConversionZeroRegex =
            new Regex(@"^\s*bakeAxisConversion:\s*0\s*$", RegexOptions.Multiline);
        private static readonly Regex MaterialLocation1Regex =
            new Regex(@"^\s*materialLocation:\s*1\s*$", RegexOptions.Multiline);
        private static readonly Regex ExternalObjectsEmptyRegex =
            new Regex(@"^\s*externalObjects:\s*\{\s*\}\s*$", RegexOptions.Multiline);
        private static readonly Regex ClipAnimationsHeaderRegex =
            new Regex(@"^(\s*)clipAnimations:\s*$", RegexOptions.None);
        private static readonly Regex ClipNameRegex =
            new Regex(@"^\s*(?:-\s*)?name:\s*['""]?([^'""\r\n]+?)['""]?\s*$", RegexOptions.None);
        private static readonly Regex ClipTakeNameRegex =
            new Regex(@"^\s*takeName:\s*['""]?([^'""\r\n]+?)['""]?\s*$", RegexOptions.None);
        private static readonly Regex ClipLoopTimeRegex =
            new Regex(@"^\s*loopTime:\s*(\d+)\s*$", RegexOptions.None);
        private static readonly Regex ClipWrapModeRegex =
            new Regex(@"^\s*wrapMode:\s*(\d+)\s*$", RegexOptions.None);

        private sealed class ParsedClip
        {
            public string Name;
            public string TakeName;
            public int LoopTime = -1;
            public int WrapMode = -1;
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ResolveResourcesPath(string resourcesRoot, string relNoExt, string ext)
        {
            return Path.Combine(resourcesRoot, relNoExt.Replace('/', Path.DirectorySeparatorChar) + ext);
        }

        private static int LeadingSpaces(string line)
        {
            int count = 0;
            while (count < line.Length && line[count] == ' ')
                count++;
            return count;
        }

        private static bool ContainsAsciiToken(byte[] data, string token, bool rejectTrailingDigit)
        {
            byte[] needle = Encoding.ASCII.GetBytes(token);
            int nLen = needle.Length;
            int limit = data.Length - nLen;
            for (int i = 0; i <= limit; i++)
            {
                if (data[i] != needle[0]) continue;
                bool matched = true;
                for (int j = 1; j < nLen; j++)
                {
                    if (data[i + j] != needle[j])
                    {
                        matched = false;
                        break;
                    }
                }
                if (!matched) continue;
                if (rejectTrailingDigit && i + nLen < data.Length)
                {
                    byte next = data[i + nLen];
                    if (next >= (byte)'0' && next <= (byte)'9')
                        continue;
                }
                return true;
            }
            return false;
        }

        private static List<ParsedClip> ParseClipAnimations(string metaText)
        {
            var clips = new List<ParsedClip>();
            string[] lines = metaText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            int headerIndex = -1;
            int baseIndent = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                Match m = ClipAnimationsHeaderRegex.Match(lines[i]);
                if (m.Success)
                {
                    headerIndex = i;
                    baseIndent = m.Groups[1].Value.Length;
                    break;
                }
            }

            if (headerIndex < 0)
                return null;

            int itemIndent = -1;
            ParsedClip current = null;

            for (int i = headerIndex + 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                int indent = LeadingSpaces(line);
                string trimmed = line.TrimStart(' ');

                // Unity YAML allows list items at the same indent as clipAnimations: or indented +2 spaces.
                bool isListStart = trimmed.StartsWith("- ", StringComparison.Ordinal);
                if (indent < baseIndent)
                    break;
                if (indent == baseIndent && !isListStart)
                    break;

                if (isListStart && (itemIndent < 0 || indent == itemIndent))
                {
                    itemIndent = indent;
                    current = new ParsedClip();
                    clips.Add(current);
                    Match inlineName = ClipNameRegex.Match(line);
                    if (inlineName.Success)
                        current.Name = inlineName.Groups[1].Value.Trim();
                    continue;
                }

                if (current == null)
                    continue;

                Match nameMatch = ClipNameRegex.Match(line);
                if (nameMatch.Success && string.IsNullOrEmpty(current.Name))
                {
                    current.Name = nameMatch.Groups[1].Value.Trim();
                    continue;
                }

                Match takeNameMatch = ClipTakeNameRegex.Match(line);
                if (takeNameMatch.Success && string.IsNullOrEmpty(current.TakeName))
                {
                    current.TakeName = takeNameMatch.Groups[1].Value.Trim();
                    continue;
                }

                Match loopMatch = ClipLoopTimeRegex.Match(line);
                if (loopMatch.Success)
                {
                    int.TryParse(loopMatch.Groups[1].Value, out current.LoopTime);
                    continue;
                }

                Match wrapMatch = ClipWrapModeRegex.Match(line);
                if (wrapMatch.Success)
                {
                    int.TryParse(wrapMatch.Groups[1].Value, out current.WrapMode);
                }
            }

            return clips;
        }

        private static readonly byte[] BinaryFbxMagic = Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0");

        private static uint ReadUInt32LE(byte[] data, int offset)
        {
            return (uint)data[offset]
                | ((uint)data[offset + 1] << 8)
                | ((uint)data[offset + 2] << 16)
                | ((uint)data[offset + 3] << 24);
        }

        private static ulong ReadUInt64LE(byte[] data, int offset)
        {
            return (ulong)ReadUInt32LE(data, offset)
                | ((ulong)ReadUInt32LE(data, offset + 4) << 32);
        }

        private static void ReadFbxNodeHeader(
            byte[] data,
            int offset,
            bool is64Bit,
            out ulong endOffset,
            out ulong numProperties,
            out ulong propertyListLen,
            out byte nameLen)
        {
            if (is64Bit)
            {
                endOffset = ReadUInt64LE(data, offset);
                numProperties = ReadUInt64LE(data, offset + 8);
                propertyListLen = ReadUInt64LE(data, offset + 16);
                nameLen = data[offset + 24];
            }
            else
            {
                endOffset = ReadUInt32LE(data, offset);
                numProperties = ReadUInt32LE(data, offset + 4);
                propertyListLen = ReadUInt32LE(data, offset + 8);
                nameLen = data[offset + 12];
            }
        }

        private static HashSet<string> ParseBinaryFbxAnimationStacks(byte[] data, out string error)
        {
            error = null;
            if (data == null || data.Length < 27)
            {
                error = "file too short to be a valid binary FBX (< 27 bytes)";
                return null;
            }

            for (int i = 0; i < BinaryFbxMagic.Length; i++)
            {
                if (data[i] != BinaryFbxMagic[i])
                {
                    error = "invalid binary FBX magic header (expected 'Kaydara FBX Binary  \\0')";
                    return null;
                }
            }

            uint version = ReadUInt32LE(data, 23);
            bool is64Bit = version >= 7500u;
            int headerSize = is64Bit ? 25 : 13;
            ulong fileLen = (ulong)data.Length;

            var stacks = new HashSet<string>(StringComparer.Ordinal);
            bool foundObjectsNode = false;
            ulong pos = 27UL;

            while (pos + (ulong)headerSize <= fileLen)
            {
                ReadFbxNodeHeader(
                    data,
                    (int)pos,
                    is64Bit,
                    out ulong endOffset,
                    out ulong _,
                    out ulong propertyListLen,
                    out byte nameLen);

                if (endOffset == 0UL)
                    break;

                ulong nameStart = pos + (ulong)headerSize;
                ulong propsStart = nameStart + nameLen;
                if (endOffset <= pos || endOffset > fileLen || propsStart > endOffset || propsStart + propertyListLen > endOffset)
                {
                    error = "corrupt top-level FBX node bounds at offset " + pos;
                    return null;
                }

                string nodeName = Encoding.UTF8.GetString(data, (int)nameStart, nameLen);
                if (string.Equals(nodeName, "Objects", StringComparison.Ordinal))
                {
                    foundObjectsNode = true;
                    ulong childPos = propsStart + propertyListLen;
                    while (childPos + (ulong)headerSize <= endOffset)
                    {
                        ReadFbxNodeHeader(
                            data,
                            (int)childPos,
                            is64Bit,
                            out ulong childEnd,
                            out ulong childProps,
                            out ulong childPropListLen,
                            out byte childNameLen);

                        if (childEnd == 0UL)
                            break;

                        ulong childNameStart = childPos + (ulong)headerSize;
                        ulong childPropsStart = childNameStart + childNameLen;
                        if (childEnd <= childPos || childEnd > endOffset || childPropsStart > childEnd || childPropsStart + childPropListLen > childEnd)
                        {
                            error = "corrupt Objects child node bounds at offset " + childPos;
                            return null;
                        }

                        string childName = Encoding.UTF8.GetString(data, (int)childNameStart, childNameLen);
                        if (string.Equals(childName, "AnimationStack", StringComparison.Ordinal) && childProps >= 2UL)
                        {
                            ulong propEnd = childPropsStart + childPropListLen;
                            ulong pPos = childPropsStart;
                            if (pPos >= propEnd)
                            {
                                error = "truncated AnimationStack property 0 at offset " + childPos;
                                return null;
                            }

                            byte t0 = data[(int)pPos++];
                            if (t0 == (byte)'L')
                                pPos += 8UL;
                            else if (t0 == (byte)'I')
                                pPos += 4UL;
                            else
                            {
                                error = "unexpected AnimationStack property 0 type '" + (char)t0 + "' at offset " + childPos;
                                return null;
                            }

                            if (pPos + 5UL > propEnd)
                            {
                                error = "truncated AnimationStack property 1 header at offset " + childPos;
                                return null;
                            }

                            byte t1 = data[(int)pPos++];
                            if (t1 != (byte)'S')
                            {
                                error = "unexpected AnimationStack property 1 type '" + (char)t1 + "' at offset " + childPos;
                                return null;
                            }

                            uint strLen = ReadUInt32LE(data, (int)pPos);
                            pPos += 4UL;
                            if (pPos + strLen > propEnd)
                            {
                                error = "truncated AnimationStack name string at offset " + childPos;
                                return null;
                            }

                            string rawName = Encoding.UTF8.GetString(data, (int)pPos, (int)strLen);
                            int sepIdx = rawName.IndexOf("\0\x01", StringComparison.Ordinal);
                            string cleanName = sepIdx >= 0 ? rawName.Substring(0, sepIdx) : rawName;
                            stacks.Add(cleanName);
                        }

                        childPos = childEnd;
                    }
                }

                pos = endOffset;
            }

            if (!foundObjectsNode)
            {
                error = "binary FBX missing top-level Objects node";
                return null;
            }

            return stacks;
        }

        private static string ExtractBraceBlock(string source, int openBraceIndex)
        {
            if (openBraceIndex < 0 || openBraceIndex >= source.Length || source[openBraceIndex] != '{')
                return string.Empty;

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = openBraceIndex; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    continue;
                }
                if (inVerbatimString)
                {
                    if (c == '"')
                    {
                        if (next == '"') i++;
                        else inVerbatimString = false;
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
                    i++;
                    continue;
                }
                if (c == '"')
                {
                    inString = true;
                    continue;
                }
                if (c == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
            }

            return string.Empty;
        }

        [Test]
        public void All47ConquestFbxs_ExistWithValidSize_AndContainRigAndEightAnimationStacks()
        {
            Assert.AreEqual(47, All47ModelPaths.Length, "Expected exactly 47 canonical Conquest FBX paths.");

            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < All47ModelPaths.Length; i++)
                Assert.IsTrue(seenPaths.Add(All47ModelPaths[i]), "Duplicate canonical model path: " + All47ModelPaths[i]);

            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            var failures = new List<string>();

            for (int i = 0; i < All47ModelPaths.Length; i++)
            {
                string rel = All47ModelPaths[i];
                string fbxPath = ResolveResourcesPath(resourcesRoot, rel, ".fbx");

                if (!File.Exists(fbxPath))
                {
                    failures.Add(rel + ": FBX file missing on disk -> " + fbxPath);
                    continue;
                }

                long sizeBytes = new FileInfo(fbxPath).Length;
                if (sizeBytes < MinRiggedFbxBytes)
                {
                    failures.Add(rel + ": FBX smaller than 500 KB (" + sizeBytes + " bytes)");
                    continue;
                }

                byte[] data = File.ReadAllBytes(fbxPath);

                bool hasRigNode = ContainsAsciiToken(data, "Armature", false)
                    || ContainsAsciiToken(data, "LimbNode", false);
                bool hasDeformer = ContainsAsciiToken(data, "Deformer", false)
                    || ContainsAsciiToken(data, "SubDeformer", false)
                    || ContainsAsciiToken(data, "Cluster", false);
                bool hasAnimStack = ContainsAsciiToken(data, "AnimationStack", false)
                    || ContainsAsciiToken(data, "AnimStack", false);
                bool hasAnimCurveNode = ContainsAsciiToken(data, "AnimationCurveNode", false)
                    || ContainsAsciiToken(data, "AnimCurveNode", false);

                if (!hasRigNode)
                    failures.Add(rel + ": missing rig node marker (Armature or LimbNode)");
                if (!hasDeformer)
                    failures.Add(rel + ": missing skin deformer marker (Deformer/SubDeformer/Cluster)");
                if (!hasAnimStack)
                    failures.Add(rel + ": missing animation stack marker (AnimationStack/AnimStack)");
                if (!hasAnimCurveNode)
                    failures.Add(rel + ": missing animation curve node marker (AnimationCurveNode/AnimCurveNode)");

                for (int c = 0; c < ExpectedClipNames.Length; c++)
                {
                    string clip = ExpectedClipNames[c];
                    bool rejectDigit = string.Equals(clip, "Skill", StringComparison.Ordinal);
                    if (!ContainsAsciiToken(data, clip, rejectDigit))
                        failures.Add(rel + ": missing clip stack name '" + clip + "'");
                }
            }

            Assert.IsEmpty(failures,
                "Conquest 47 FBX rig/animation validation failures (" + failures.Count + "):\n"
                + string.Join("\n", failures));
        }

        [Test]
        public void All47ConquestFbxMetas_HaveGenericRig_EightClipAnimations_AndUniqueGuids()
        {
            Assert.AreEqual(47, All47ModelPaths.Length, "Expected exactly 47 canonical Conquest FBX paths.");

            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            var failures = new List<string>();
            var targetGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var expectedClipSet = new HashSet<string>(ExpectedClipNames, StringComparer.Ordinal);

            for (int i = 0; i < All47ModelPaths.Length; i++)
            {
                string rel = All47ModelPaths[i];
                string metaPath = ResolveResourcesPath(resourcesRoot, rel, ".fbx.meta");

                if (!File.Exists(metaPath))
                {
                    failures.Add(rel + ": missing .fbx.meta -> " + metaPath);
                    continue;
                }

                string metaText = File.ReadAllText(metaPath);

                if (!FileFormatVersion2Regex.IsMatch(metaText))
                    failures.Add(rel + ": missing fileFormatVersion: 2");

                Match guidMatch = GuidRegex.Match(metaText);
                if (!guidMatch.Success)
                {
                    failures.Add(rel + ": invalid or missing lowercase 32-hex guid");
                }
                else
                {
                    string guid = guidMatch.Groups[1].Value;
                    if (targetGuids.TryGetValue(guid, out string existingRel))
                        failures.Add(rel + ": duplicate guid " + guid + " (collides with " + existingRel + ")");
                    else
                        targetGuids[guid] = rel;
                }

                if (!AnimationType2Regex.IsMatch(metaText))
                    failures.Add(rel + ": expected animationType: 2 (Generic)");
                if (!ImportAnimation1Regex.IsMatch(metaText))
                    failures.Add(rel + ": expected importAnimation: 1");
                if (!LegacyGenerateAnimations4Regex.IsMatch(metaText))
                    failures.Add(rel + ": expected legacyGenerateAnimations: 4");
                if (!MeshCompressionZeroRegex.IsMatch(metaText))
                    failures.Add(rel + ": expected meshCompression: 0");
                if (!BakeAxisConversionZeroRegex.IsMatch(metaText))
                    failures.Add(rel + ": expected bakeAxisConversion: 0");
                if (!MaterialLocation1Regex.IsMatch(metaText))
                    failures.Add(rel + ": expected materialLocation: 1");
                if (!ExternalObjectsEmptyRegex.IsMatch(metaText))
                    failures.Add(rel + ": expected externalObjects: {}");

                List<ParsedClip> clips = ParseClipAnimations(metaText);
                if (clips == null)
                {
                    failures.Add(rel + ": clipAnimations block missing or empty ([])");
                    continue;
                }

                if (clips.Count != 8)
                {
                    failures.Add(rel + ": expected exact 8 clipAnimations entries, found " + clips.Count);
                }

                var seenClipNames = new HashSet<string>(StringComparer.Ordinal);
                for (int c = 0; c < clips.Count; c++)
                {
                    ParsedClip clip = clips[c];
                    if (string.IsNullOrEmpty(clip.Name))
                    {
                        failures.Add(rel + ": clipAnimations[" + c + "] missing name");
                        continue;
                    }
                    if (!seenClipNames.Add(clip.Name))
                        failures.Add(rel + ": duplicate clipAnimations entry '" + clip.Name + "'");
                    if (!expectedClipSet.Contains(clip.Name))
                        failures.Add(rel + ": unexpected clipAnimations entry '" + clip.Name + "'");

                    bool shouldLoop = LoopingClips.Contains(clip.Name);
                    int expectedLoopTime = shouldLoop ? 1 : 0;
                    int expectedWrapMode = shouldLoop ? 2 : 1;

                    if (clip.LoopTime != expectedLoopTime)
                    {
                        failures.Add(rel + ": clip '" + clip.Name + "' expected loopTime: "
                            + expectedLoopTime + ", found " + clip.LoopTime);
                    }
                    if (clip.WrapMode != expectedWrapMode)
                    {
                        failures.Add(rel + ": clip '" + clip.Name + "' expected wrapMode: "
                            + expectedWrapMode + ", found " + clip.WrapMode);
                    }
                }

                for (int c = 0; c < ExpectedClipNames.Length; c++)
                {
                    if (!seenClipNames.Contains(ExpectedClipNames[c]))
                        failures.Add(rel + ": missing clipAnimations entry '" + ExpectedClipNames[c] + "'");
                }
            }

            string[] scanFolders =
            {
                Path.Combine(resourcesRoot, "Models", "ConquestMonsters"),
                Path.Combine(resourcesRoot, "Models", "ArchonBase"),
                Path.Combine(resourcesRoot, "Models", "SquadBattle"),
            };

            var guidOccurrences = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            for (int f = 0; f < scanFolders.Length; f++)
            {
                string folder = scanFolders[f];
                if (!Directory.Exists(folder))
                {
                    failures.Add("Missing folder during GUID uniqueness scan: " + folder);
                    continue;
                }

                string[] metas = Directory.GetFiles(folder, "*.meta", SearchOption.AllDirectories);
                for (int mIdx = 0; mIdx < metas.Length; mIdx++)
                {
                    Match m = GuidRegex.Match(File.ReadAllText(metas[mIdx]));
                    if (!m.Success) continue;
                    string guid = m.Groups[1].Value;
                    if (!targetGuids.ContainsKey(guid)) continue;
                    if (!guidOccurrences.TryGetValue(guid, out List<string> list))
                    {
                        list = new List<string>();
                        guidOccurrences[guid] = list;
                    }
                    list.Add(metas[mIdx]);
                }
            }

            foreach (var kv in targetGuids)
            {
                int count = guidOccurrences.TryGetValue(kv.Key, out List<string> list) ? list.Count : 0;
                if (count != 1)
                {
                    string paths = list != null ? string.Join(", ", list) : "none";
                    failures.Add(kv.Value + " (guid=" + kv.Key + "): expected 1 occurrence across scanned trees, found "
                        + count + " [" + paths + "]");
                }
            }

            Assert.IsEmpty(failures,
                "Conquest 47 FBX .meta validation failures (" + failures.Count + "):\n"
                + string.Join("\n", failures));
        }

        [Test]
        public void All47ConquestFbxMetas_TakeNames_MatchBinaryFbxAnimationStacks()
        {
            Assert.AreEqual(47, All47ModelPaths.Length, "Expected exactly 47 canonical Conquest FBX paths.");

            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            var failures = new List<string>();
            int totalVerifiedTakes = 0;

            for (int i = 0; i < All47ModelPaths.Length; i++)
            {
                string rel = All47ModelPaths[i];
                string fbxPath = ResolveResourcesPath(resourcesRoot, rel, ".fbx");
                string metaPath = ResolveResourcesPath(resourcesRoot, rel, ".fbx.meta");

                if (!File.Exists(fbxPath))
                {
                    failures.Add(rel + ": FBX file missing on disk -> " + fbxPath);
                    continue;
                }
                if (!File.Exists(metaPath))
                {
                    failures.Add(rel + ": missing .fbx.meta -> " + metaPath);
                    continue;
                }

                byte[] fbxData = File.ReadAllBytes(fbxPath);
                HashSet<string> fbxStacks = ParseBinaryFbxAnimationStacks(fbxData, out string parseError);
                if (fbxStacks == null)
                {
                    failures.Add(rel + ": failed to parse binary FBX AnimationStacks (" + parseError + ")");
                    continue;
                }

                if (fbxStacks.Count < ExpectedClipNames.Length)
                {
                    failures.Add(rel + ": expected >= " + ExpectedClipNames.Length
                        + " binary AnimationStack nodes, found " + fbxStacks.Count
                        + " [" + string.Join(", ", fbxStacks) + "]");
                }

                List<ParsedClip> clips = ParseClipAnimations(File.ReadAllText(metaPath));
                if (clips == null || clips.Count != ExpectedClipNames.Length)
                {
                    failures.Add(rel + ": expected " + ExpectedClipNames.Length
                        + " clipAnimations entries, found " + (clips == null ? 0 : clips.Count));
                    continue;
                }

                var seenTakes = new HashSet<string>(StringComparer.Ordinal);
                for (int c = 0; c < clips.Count; c++)
                {
                    ParsedClip clip = clips[c];
                    string clipLabel = string.IsNullOrEmpty(clip.Name) ? ("[" + c + "]") : clip.Name;
                    if (string.IsNullOrEmpty(clip.TakeName))
                    {
                        failures.Add(rel + ": clip '" + clipLabel + "' missing or empty takeName");
                        continue;
                    }

                    if (!seenTakes.Add(clip.TakeName))
                    {
                        failures.Add(rel + ": duplicate takeName '" + clip.TakeName + "' on clip '" + clipLabel + "'");
                    }

                    if (!fbxStacks.Contains(clip.TakeName))
                    {
                        failures.Add(rel + ": clip '" + clipLabel + "' takeName '" + clip.TakeName
                            + "' does not match any binary FBX AnimationStack ["
                            + string.Join(", ", fbxStacks) + "]");
                        continue;
                    }

                    totalVerifiedTakes++;
                }
            }

            Assert.IsEmpty(failures,
                "Conquest 47 FBX takeName vs binary AnimationStack failures (" + failures.Count + "):\n"
                + string.Join("\n", failures));
            Assert.AreEqual(All47ModelPaths.Length * ExpectedClipNames.Length, totalVerifiedTakes,
                "Expected all 376 (47 x 8) clip takeNames to match real binary FBX AnimationStacks.");
        }

        [Test]
        public void RuntimeAnimHooks_AreWiredInSquadEntityViewAndArchonBase()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string squadEntityViewPath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadEntityView.cs");
            Assert.IsTrue(File.Exists(squadEntityViewPath), "SquadEntityView.cs missing: " + squadEntityViewPath);
            string squadSrc = File.ReadAllText(squadEntityViewPath);

            StringAssert.Contains("ShouldUseSecondSkillClip", squadSrc,
                "SquadEntityView.cs must define/use ShouldUseSecondSkillClip.");
            StringAssert.Contains("_monsterAnim.PlaySkill(ShouldUseSecondSkillClip", squadSrc,
                "SquadEntityView.cs must wire _monsterAnim.PlaySkill(ShouldUseSecondSkillClip(...)).");
            StringAssert.Contains("_monsterAnim.PlaySpawn()", squadSrc,
                "SquadEntityView.cs must call _monsterAnim.PlaySpawn().");

            int monsterBranchIdx = squadSrc.IndexOf("else if (_monsterAnim != null)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(monsterBranchIdx, 0,
                "SquadEntityView.cs must contain an 'else if (_monsterAnim != null)' locomotion branch.");
            int monsterBranchBrace = squadSrc.IndexOf('{', monsterBranchIdx);
            string monsterBranchBody = ExtractBraceBlock(squadSrc, monsterBranchBrace);
            Assert.IsNotEmpty(monsterBranchBody,
                "Failed to extract brace block for _monsterAnim branch in SquadEntityView.cs.");
            StringAssert.Contains("yawRate", monsterBranchBody,
                "SquadEntityView.cs _monsterAnim branch must apply flying banking roll driven by yawRate.");

            string archonBasePath = Path.Combine(
                assetsRoot, "Scripts", "Presentation", "ArchonBase", "ArchonBaseRuntimeController.cs");
            Assert.IsTrue(File.Exists(archonBasePath), "ArchonBaseRuntimeController.cs missing: " + archonBasePath);
            string archonSrc = File.ReadAllText(archonBasePath);

            int pedestalMethodIdx = archonSrc.IndexOf("private void BuildGeneralCouncilPedestals(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(pedestalMethodIdx, 0,
                "ArchonBaseRuntimeController.cs must declare private void BuildGeneralCouncilPedestals.");
            int pedestalBrace = archonSrc.IndexOf('{', pedestalMethodIdx);
            string pedestalBody = ExtractBraceBlock(archonSrc, pedestalBrace);
            Assert.IsNotEmpty(pedestalBody,
                "Failed to extract brace block for BuildGeneralCouncilPedestals in ArchonBaseRuntimeController.cs.");
            StringAssert.Contains("UniversalMonsterIdleAndCombatAnimator.Attach(", pedestalBody,
                "ArchonBaseRuntimeController.cs BuildGeneralCouncilPedestals must wire UniversalMonsterIdleAndCombatAnimator.Attach(...).");
        }
    }
}
