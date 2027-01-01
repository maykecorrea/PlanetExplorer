using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guard (zero UnityEngine, zero Backend, zero Presentation) enforcing that:
    /// - All 61 expanded pet FBXs (pet_t*.fbx) are valid binary FBX v7400, rigged (bones/Skin/Cluster),
    ///   carry all 4 required AnimStacks (Idle, Walk, Run, Action), use UnitScaleFactor == 100.0,
    ///   and stay under 2.5 MB.
    /// - All 61 pet_t*.fbx.meta files import as Legacy (animationType: 1, importAnimation: 1,
    ///   legacyGenerateAnimations: 4) with Idle/Walk/Run looping and Action non-looping.
    /// - Newly added/fixed textures (pet_t1_mola_orvalho_normal.png + linear NormalMap meta,
    ///   pet_t6_kirin_aureo PBR set, and UI/Items/pet_t6_kirin_aureo.png) exist as valid PNGs.
    /// - PetModelImportPostprocessor.cs no longer forces ModelImporterAnimationType.None on pet_t*.
    /// - PetCompanionController.cs routes PbrGround, PbrHover, PbrWinged, and PbrShip to UpdateAnimatedPbrPet.
    /// </summary>
    public sealed class PetRigsAndAnimationsGuardTests
    {
        private const int ExpectedExpandedPetCount = 61;
        private const uint ExpectedFbxVersion = 7400u;
        private const long MaxFbxBytes = 2_500_000L;
        private const double ExpectedUnitScaleFactor = 100.0;
        private const double UnitScaleTolerance = 0.001;

        private static readonly string[] RequiredClips = { "Idle", "Walk", "Run", "Action" };
        private static readonly string[] LoopingClips = { "Idle", "Walk", "Run" };
        private static readonly string[] KirinPbrSuffixes = { "albedo", "normal", "metallic", "emissive" };

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private sealed class FbxRigStats
        {
            public uint Version;
            public bool HasUnitScaleFactor;
            public double UnitScaleFactor;
            public int LimbBoneCount;
            public int SkinDeformerCount;
            public int ClusterDeformerCount;
            public readonly HashSet<string> AnimStackShortNames = new HashSet<string>(StringComparer.Ordinal);
        }

        private sealed class MetaClipEntry
        {
            public string Name = string.Empty;
            public string TakeName = string.Empty;
            public int LoopTime = -1;
        }

        private static string ResolveRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Resources", "Models", "Pets")))
                        return dir;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            Assert.Fail($"Unable to locate repository root from BaseDirectory='{AppContext.BaseDirectory}' or CWD='{Directory.GetCurrentDirectory()}'.");
            return string.Empty;
        }

        private static string ExtractShortClipName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return string.Empty;
            int nul = rawName.IndexOf('\0');
            string cleaned = nul >= 0 ? rawName.Substring(0, nul) : rawName;
            int bar = cleaned.LastIndexOf('|');
            return bar >= 0 ? cleaned.Substring(bar + 1) : cleaned;
        }

        private static FbxRigStats ParseBinaryFbxRigStats(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            Assert.GreaterOrEqual(data.Length, 27, $"Truncated FBX header: {path}");
            string magic = Encoding.ASCII.GetString(data, 0, 21);
            Assert.AreEqual("Kaydara FBX Binary  \0", magic, $"Not a binary FBX file: {path}");

            uint version = BitConverter.ToUInt32(data, 23);
            bool is64 = version >= 7500u;
            int headerSize = is64 ? 25 : 13;

            var stats = new FbxRigStats { Version = version };

            void ReadProps(long offset, long count, List<object> outProps)
            {
                long p = offset;
                for (long i = 0; i < count; i++)
                {
                    Assert.Less(p, data.Length, $"Unexpected EOF reading FBX property in {path}");
                    char tc = (char)data[p++];
                    switch (tc)
                    {
                        case 'Y':
                            Assert.LessOrEqual(p + 2, data.Length, $"Truncated Y prop in {path}");
                            outProps.Add((double)BitConverter.ToInt16(data, (int)p));
                            p += 2;
                            break;
                        case 'C':
                            Assert.LessOrEqual(p + 1, data.Length, $"Truncated C prop in {path}");
                            outProps.Add(data[p] != 0);
                            p += 1;
                            break;
                        case 'I':
                            Assert.LessOrEqual(p + 4, data.Length, $"Truncated I prop in {path}");
                            outProps.Add((double)BitConverter.ToInt32(data, (int)p));
                            p += 4;
                            break;
                        case 'F':
                            Assert.LessOrEqual(p + 4, data.Length, $"Truncated F prop in {path}");
                            outProps.Add((double)BitConverter.ToSingle(data, (int)p));
                            p += 4;
                            break;
                        case 'D':
                            Assert.LessOrEqual(p + 8, data.Length, $"Truncated D prop in {path}");
                            outProps.Add(BitConverter.ToDouble(data, (int)p));
                            p += 8;
                            break;
                        case 'L':
                            Assert.LessOrEqual(p + 8, data.Length, $"Truncated L prop in {path}");
                            outProps.Add((double)BitConverter.ToInt64(data, (int)p));
                            p += 8;
                            break;
                        case 'f':
                        case 'd':
                        case 'l':
                        case 'i':
                        case 'b':
                        {
                            Assert.LessOrEqual(p + 12, data.Length, $"Truncated array header in {path}");
                            uint compLen = BitConverter.ToUInt32(data, (int)p + 8);
                            p += 12 + compLen;
                            Assert.LessOrEqual(p, data.Length, $"Truncated array payload in {path}");
                            outProps.Add(null);
                            break;
                        }
                        case 'S':
                        {
                            Assert.LessOrEqual(p + 4, data.Length, $"Truncated S length in {path}");
                            uint strLen = BitConverter.ToUInt32(data, (int)p);
                            p += 4;
                            Assert.LessOrEqual(p + strLen, data.Length, $"Truncated S payload in {path}");
                            outProps.Add(Encoding.UTF8.GetString(data, (int)p, (int)strLen));
                            p += strLen;
                            break;
                        }
                        case 'R':
                        {
                            Assert.LessOrEqual(p + 4, data.Length, $"Truncated R length in {path}");
                            uint rawLen = BitConverter.ToUInt32(data, (int)p);
                            p += 4 + rawLen;
                            Assert.LessOrEqual(p, data.Length, $"Truncated R payload in {path}");
                            outProps.Add(null);
                            break;
                        }
                        default:
                            throw new InvalidDataException($"Unknown FBX property type '{tc}' in {path}");
                    }
                }
            }

            void Walk(long start, long end, bool insideGlobalSettings)
            {
                long off = start;
                var props = new List<object>(8);
                while (off + headerSize <= end)
                {
                    long endOff;
                    long numProps;
                    long propLen;
                    if (is64)
                    {
                        endOff = BitConverter.ToInt64(data, (int)off);
                        numProps = BitConverter.ToInt64(data, (int)off + 8);
                        propLen = BitConverter.ToInt64(data, (int)off + 16);
                    }
                    else
                    {
                        endOff = BitConverter.ToUInt32(data, (int)off);
                        numProps = BitConverter.ToUInt32(data, (int)off + 4);
                        propLen = BitConverter.ToUInt32(data, (int)off + 8);
                    }
                    if (endOff == 0) break;

                    Assert.GreaterOrEqual(endOff, off + headerSize, $"Invalid FBX node endOffset in {path}");
                    Assert.LessOrEqual(endOff, end, $"FBX node extends past parent boundary in {path}");

                    long nameOff = off + headerSize - 1;
                    byte nameLen = data[nameOff];
                    string name = Encoding.ASCII.GetString(data, (int)nameOff + 1, nameLen);
                    long propsStart = nameOff + 1 + nameLen;
                    long propsEnd = propsStart + propLen;
                    Assert.LessOrEqual(propsEnd, endOff, $"FBX properties extend past node end in {path}");

                    if (name == "Model" && numProps >= 3)
                    {
                        props.Clear();
                        ReadProps(propsStart, numProps, props);
                        string modelType = props[2] as string ?? string.Empty;
                        if (modelType == "LimbNode" || modelType == "Limb")
                            stats.LimbBoneCount++;
                    }
                    else if (name == "Deformer" && numProps >= 3)
                    {
                        props.Clear();
                        ReadProps(propsStart, numProps, props);
                        string deformerType = props[2] as string ?? string.Empty;
                        if (deformerType == "Skin")
                            stats.SkinDeformerCount++;
                        else if (deformerType == "Cluster")
                            stats.ClusterDeformerCount++;
                    }
                    else if (name == "AnimationStack" && numProps >= 2)
                    {
                        props.Clear();
                        ReadProps(propsStart, numProps, props);
                        string stackName = props[1] as string ?? string.Empty;
                        string shortName = ExtractShortClipName(stackName);
                        if (!string.IsNullOrEmpty(shortName))
                            stats.AnimStackShortNames.Add(shortName);
                    }
                    else if (insideGlobalSettings && name == "P" && numProps >= 5)
                    {
                        props.Clear();
                        ReadProps(propsStart, numProps, props);
                        string propName = props[0] as string;
                        if (propName == "UnitScaleFactor" && props[4] is double usf)
                        {
                            stats.UnitScaleFactor = usf;
                            stats.HasUnitScaleFactor = true;
                        }
                    }

                    if (propsEnd < endOff && (name == "GlobalSettings" || name == "Properties70" || name == "Objects"))
                    {
                        bool nextGlobal = insideGlobalSettings || name == "GlobalSettings";
                        Walk(propsEnd, endOff, nextGlobal);
                    }

                    off = endOff;
                }
            }

            Walk(27, data.Length, insideGlobalSettings: false);
            return stats;
        }

        private static List<MetaClipEntry> ParseClipAnimations(string metaContent, string metaPath, out bool isEmptyInline)
        {
            isEmptyInline = false;
            var entries = new List<MetaClipEntry>();
            string[] lines = metaContent.Replace("\r\n", "\n").Split('\n');

            int clipHeaderIdx = -1;
            int headerIndent = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                Match m = Regex.Match(lines[i], @"^(\s*)clipAnimations:\s*(.*)$");
                if (m.Success)
                {
                    clipHeaderIdx = i;
                    headerIndent = m.Groups[1].Value.Length;
                    if (Regex.IsMatch(m.Groups[2].Value.Trim(), @"^\[\s*\]$"))
                    {
                        isEmptyInline = true;
                        return entries;
                    }
                    break;
                }
            }

            Assert.GreaterOrEqual(clipHeaderIdx, 0, $"Missing 'clipAnimations:' section in {metaPath}.");

            MetaClipEntry current = null;
            for (int i = clipHeaderIdx + 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                int indent = 0;
                while (indent < line.Length && line[indent] == ' ') indent++;
                string trimmed = line.Substring(indent);

                bool isItemStart = indent == headerIndent && trimmed.StartsWith("- ", StringComparison.Ordinal);
                if (indent <= headerIndent && !isItemStart)
                    break;

                if (isItemStart)
                {
                    current = new MetaClipEntry { LoopTime = -1 };
                    entries.Add(current);
                    trimmed = trimmed.Substring(2).Trim();
                }

                if (current == null) continue;

                Match kv = Regex.Match(trimmed, @"^([A-Za-z0-9_]+):\s*(.*)$");
                if (!kv.Success) continue;

                string key = kv.Groups[1].Value;
                string val = kv.Groups[2].Value.Trim();
                if (key == "name") current.Name = val;
                else if (key == "takeName") current.TakeName = val;
                else if (key == "loopTime" && int.TryParse(val, out int lt)) current.LoopTime = lt;
            }

            return entries;
        }

        private static string StripComments(string source)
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
                    if (c == '\n') { inLineComment = false; sb.Append(c); }
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/') { inBlockComment = false; i++; }
                    else if (c == '\n') sb.Append(c);
                    continue;
                }
                if (inVerbatimString)
                {
                    sb.Append(c);
                    if (c == '"' && next == '"') { sb.Append(next); i++; continue; }
                    if (c == '"') inVerbatimString = false;
                    continue;
                }
                if (inString)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < source.Length) { sb.Append(next); i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < source.Length) { sb.Append(next); i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '@' && next == '"') { inVerbatimString = true; sb.Append(c).Append(next); i++; continue; }
                if (c == '"') { inString = true; sb.Append(c); continue; }
                if (c == '\'') { inChar = true; sb.Append(c); continue; }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static string ExtractBracedBlock(string source, int openBraceIndex, string contextLabel)
        {
            Assert.GreaterOrEqual(openBraceIndex, 0, $"Opening brace not found for {contextLabel}.");
            Assert.AreEqual('{', source[openBraceIndex], $"Expected '{{' for {contextLabel}.");

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inChar = false;

            for (int i = openBraceIndex; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment) { if (c == '\n') inLineComment = false; continue; }
                if (inBlockComment) { if (c == '*' && next == '/') { inBlockComment = false; i++; } continue; }
                if (inString) { if (c == '\\') { i++; continue; } if (c == '"') inString = false; continue; }
                if (inChar) { if (c == '\\') { i++; continue; } if (c == '\'') inChar = false; continue; }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
            }

            Assert.Fail($"Unbalanced brace block for {contextLabel}.");
            return string.Empty;
        }

        private static void AssertValidPngFile(string path)
        {
            Assert.IsTrue(File.Exists(path), $"Missing PNG file: {path}");
            byte[] header = new byte[PngSignature.Length];
            var info = new FileInfo(path);
            Assert.Greater(info.Length, 24L, $"PNG file is too small or empty: {path} ({info.Length} bytes)");
            using (var fs = File.OpenRead(path))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.AreEqual(PngSignature.Length, read, $"Could not read PNG header: {path}");
            }
            for (int i = 0; i < PngSignature.Length; i++)
                Assert.AreEqual(PngSignature[i], header[i], $"Invalid PNG signature at byte {i}: {path}");
        }

        [Test]
        public void All61ExpandedPetFbxs_AreBinaryV7400_Rigged_Animated_CanonicalScale_AndUnderSizeLimit()
        {
            string root = ResolveRepoRoot();
            string petsDir = Path.Combine(root, "Game", "Assets", "Resources", "Models", "Pets");
            string[] fbxs = Directory.GetFiles(petsDir, "pet_t*.fbx", SearchOption.TopDirectoryOnly);
            Array.Sort(fbxs, StringComparer.Ordinal);

            Assert.AreEqual(ExpectedExpandedPetCount, fbxs.Length,
                $"Expected exactly {ExpectedExpandedPetCount} pet_t*.fbx files in {petsDir}, found {fbxs.Length}.");

            bool foundKirin = false;
            var failures = new List<string>();

            foreach (string fbxPath in fbxs)
            {
                string fileName = Path.GetFileName(fbxPath);
                if (fileName == "pet_t6_kirin_aureo.fbx") foundKirin = true;

                long sizeBytes = new FileInfo(fbxPath).Length;
                if (sizeBytes <= 0 || sizeBytes >= MaxFbxBytes)
                {
                    failures.Add($"{fileName}: size={sizeBytes} bytes (must be > 0 and < {MaxFbxBytes})");
                    continue;
                }

                FbxRigStats stats = ParseBinaryFbxRigStats(fbxPath);
                if (stats.Version != ExpectedFbxVersion)
                    failures.Add($"{fileName}: FBX version={stats.Version} (expected {ExpectedFbxVersion})");
                if (!stats.HasUnitScaleFactor || Math.Abs(stats.UnitScaleFactor - ExpectedUnitScaleFactor) > UnitScaleTolerance)
                    failures.Add($"{fileName}: UnitScaleFactor={(stats.HasUnitScaleFactor ? stats.UnitScaleFactor.ToString("R") : "MISSING")} (expected {ExpectedUnitScaleFactor})");
                if (stats.LimbBoneCount <= 0)
                    failures.Add($"{fileName}: missing LimbNode bones (count={stats.LimbBoneCount})");
                if (stats.SkinDeformerCount <= 0)
                    failures.Add($"{fileName}: missing Skin deformer (count={stats.SkinDeformerCount})");
                if (stats.ClusterDeformerCount <= 0)
                    failures.Add($"{fileName}: missing Cluster deformers (count={stats.ClusterDeformerCount})");

                foreach (string reqClip in RequiredClips)
                {
                    if (!stats.AnimStackShortNames.Contains(reqClip))
                        failures.Add($"{fileName}: missing AnimStack '{reqClip}' (found: [{string.Join(", ", stats.AnimStackShortNames)}])");
                }
            }

            Assert.IsTrue(foundKirin, "Missing pet_t6_kirin_aureo.fbx in Resources/Models/Pets/.");
            Assert.IsEmpty(failures, "Pet FBX rig/animation guard failures:\n" + string.Join("\n", failures));
        }

        [Test]
        public void All61ExpandedPetFbxMetas_AreLegacy_ImportAll4Clips_WithExpectedLoopSettings()
        {
            string root = ResolveRepoRoot();
            string petsDir = Path.Combine(root, "Game", "Assets", "Resources", "Models", "Pets");
            string[] fbxs = Directory.GetFiles(petsDir, "pet_t*.fbx", SearchOption.TopDirectoryOnly);
            string[] metas = Directory.GetFiles(petsDir, "pet_t*.fbx.meta", SearchOption.TopDirectoryOnly);
            Array.Sort(fbxs, StringComparer.Ordinal);
            Array.Sort(metas, StringComparer.Ordinal);

            Assert.AreEqual(ExpectedExpandedPetCount, fbxs.Length, $"Expected {ExpectedExpandedPetCount} pet_t*.fbx files.");
            Assert.AreEqual(ExpectedExpandedPetCount, metas.Length, $"Expected {ExpectedExpandedPetCount} pet_t*.fbx.meta files.");

            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            var failures = new List<string>();

            foreach (string fbxPath in fbxs)
            {
                string metaPath = fbxPath + ".meta";
                string fileName = Path.GetFileName(metaPath);
                if (!File.Exists(metaPath))
                {
                    failures.Add($"{fileName}: missing meta file");
                    continue;
                }

                string text = File.ReadAllText(metaPath).Replace("\r\n", "\n");
                if (!Regex.IsMatch(text, @"(?m)^fileFormatVersion:\s*2\s*$"))
                    failures.Add($"{fileName}: missing fileFormatVersion: 2");

                Match guidMatch = Regex.Match(text, @"(?m)^guid:\s*([0-9a-f]{32})\s*$");
                if (!guidMatch.Success)
                    failures.Add($"{fileName}: invalid or missing lowercase 32-hex guid");
                else if (!seenGuids.Add(guidMatch.Groups[1].Value))
                    failures.Add($"{fileName}: duplicate guid {guidMatch.Groups[1].Value}");

                if (!Regex.IsMatch(text, @"(?m)^  animationType:\s*1\s*$"))
                    failures.Add($"{fileName}: animationType must be 1 (Legacy)");
                if (!Regex.IsMatch(text, @"(?m)^  importAnimation:\s*1\s*$"))
                    failures.Add($"{fileName}: importAnimation must be 1");
                if (!Regex.IsMatch(text, @"(?m)^    legacyGenerateAnimations:\s*4\s*$"))
                    failures.Add($"{fileName}: legacyGenerateAnimations must be 4");

                List<MetaClipEntry> clips = ParseClipAnimations(text, metaPath, out bool isEmptyInline);
                if (isEmptyInline || clips.Count == 0)
                {
                    failures.Add($"{fileName}: clipAnimations is empty");
                    continue;
                }

                var byShortName = new Dictionary<string, MetaClipEntry>(StringComparer.Ordinal);
                foreach (MetaClipEntry entry in clips)
                {
                    string shortName = ExtractShortClipName(entry.Name);
                    if (!string.IsNullOrEmpty(shortName) && !byShortName.ContainsKey(shortName))
                        byShortName[shortName] = entry;
                }

                foreach (string loopClip in LoopingClips)
                {
                    if (!byShortName.TryGetValue(loopClip, out MetaClipEntry entry))
                        failures.Add($"{fileName}: missing clip '{loopClip}'");
                    else if (entry.LoopTime != 1)
                        failures.Add($"{fileName}: clip '{loopClip}' must have loopTime: 1 (got {entry.LoopTime})");
                }

                if (!byShortName.TryGetValue("Action", out MetaClipEntry actionEntry))
                    failures.Add($"{fileName}: missing clip 'Action'");
                else if (actionEntry.LoopTime != 0)
                    failures.Add($"{fileName}: clip 'Action' must have loopTime: 0 (got {actionEntry.LoopTime})");
            }

            Assert.IsEmpty(failures, "Pet FBX .meta guard failures:\n" + string.Join("\n", failures));
        }

        [Test]
        public void NewAndFixedPetTexturesAndKirinIcon_ExistAndAreValidPngs()
        {
            string root = ResolveRepoRoot();
            string pbrDir = Path.Combine(root, "Game", "Assets", "Resources", "Textures", "Pets", "PBR");
            string uiItemsDir = Path.Combine(root, "Game", "Assets", "Resources", "Textures", "UI", "Items");

            string molaNormalPath = Path.Combine(pbrDir, "pet_t1_mola_orvalho_normal.png");
            AssertValidPngFile(molaNormalPath);

            string molaNormalMetaPath = molaNormalPath + ".meta";
            Assert.IsTrue(File.Exists(molaNormalMetaPath), $"Missing normal map meta: {molaNormalMetaPath}");
            string molaMeta = File.ReadAllText(molaNormalMetaPath).Replace("\r\n", "\n");
            Assert.IsTrue(Regex.IsMatch(molaMeta, @"(?m)^fileFormatVersion:\s*2\s*$"), "pet_t1_mola_orvalho_normal.png.meta missing fileFormatVersion: 2.");
            Assert.IsTrue(Regex.IsMatch(molaMeta, @"(?m)^  textureType:\s*1\s*$"), "pet_t1_mola_orvalho_normal.png.meta must have textureType: 1 (NormalMap).");
            Assert.IsTrue(Regex.IsMatch(molaMeta, @"(?m)^    sRGBTexture:\s*0\s*$"), "pet_t1_mola_orvalho_normal.png.meta must have sRGBTexture: 0 (linear).");

            foreach (string suffix in KirinPbrSuffixes)
            {
                string texPath = Path.Combine(pbrDir, $"pet_t6_kirin_aureo_{suffix}.png");
                AssertValidPngFile(texPath);
            }

            string kirinIconPath = Path.Combine(uiItemsDir, "pet_t6_kirin_aureo.png");
            AssertValidPngFile(kirinIconPath);
        }

        [Test]
        public void PetModelImportPostprocessor_ImportsAllPetsAsLegacyAnimated()
        {
            string root = ResolveRepoRoot();
            string path = Path.Combine(root, "Game", "Assets", "Scripts", "Editor", "PetModelImportPostprocessor.cs");
            Assert.IsTrue(File.Exists(path), $"Missing {path}");

            string code = StripComments(File.ReadAllText(path));
            Assert.IsFalse(code.Contains("ModelImporterAnimationType.None"),
                "PetModelImportPostprocessor.cs must not force ModelImporterAnimationType.None on pet_t*.");
            Assert.IsFalse(code.Contains("isStaticPbrPet"),
                "PetModelImportPostprocessor.cs must not treat pet_t* as static PBR pets.");
            Assert.IsFalse(code.Contains("ModelImporterGenerateAnimations.None"),
                "PetModelImportPostprocessor.cs must not disable GenerateAnimations for pet_t*.");

            StringAssert.Contains("ModelImporterAnimationType.Legacy", code);
            Assert.IsTrue(Regex.IsMatch(code, @"importAnimation\s*=\s*true"),
                "PetModelImportPostprocessor.cs must set importAnimation = true.");
            StringAssert.Contains("ModelImporterGenerateAnimations.GenerateAnimations", code);

            Match animMethod = Regex.Match(code, @"void\s+OnPreprocessAnimation\s*\(\s*\)");
            Assert.IsTrue(animMethod.Success, "OnPreprocessAnimation() not found in PetModelImportPostprocessor.cs.");
            string animBody = ExtractBracedBlock(code, code.IndexOf('{', animMethod.Index + animMethod.Length - 1), "OnPreprocessAnimation");
            Assert.IsFalse(animBody.Contains("pet_t"), "OnPreprocessAnimation() must not special-case/skip pet_t*.");

            Match loopArr = Regex.Match(code, @"LoopClips\s*=\s*\{([^}]*)\}");
            Assert.IsTrue(loopArr.Success, "LoopClips array not found in PetModelImportPostprocessor.cs.");
            string loopContents = loopArr.Groups[1].Value;
            foreach (string loopClip in LoopingClips)
                StringAssert.Contains($"\"{loopClip}\"", loopContents, $"LoopClips must include '{loopClip}'.");
            Assert.IsFalse(loopContents.Contains("\"Action\""), "LoopClips must not include one-shot clip 'Action'.");
        }

        [Test]
        public void PetCompanionController_CallsUpdateAnimatedPbrPet_ForAllPbrMotionKinds()
        {
            string root = ResolveRepoRoot();
            string path = Path.Combine(root, "Game", "Assets", "Scripts", "Presentation", "PetCompanionController.cs");
            Assert.IsTrue(File.Exists(path), $"Missing {path}");

            string code = StripComments(File.ReadAllText(path));
            Assert.IsTrue(Regex.IsMatch(code, @"\bvoid\s+UpdateAnimatedPbrPet\s*\("),
                "PetCompanionController.cs must define UpdateAnimatedPbrPet(...).");

            Match switchMatch = Regex.Match(code, @"switch\s*\(\s*def\.Kind\s*\)");
            Assert.IsTrue(switchMatch.Success, "switch (def.Kind) not found in PetCompanionController.cs.");
            string switchBody = ExtractBracedBlock(code, code.IndexOf('{', switchMatch.Index + switchMatch.Length - 1), "switch (def.Kind)");

            string[] requiredKinds =
            {
                "PetMotionKind.PbrGround",
                "PetMotionKind.PbrHover",
                "PetMotionKind.PbrWinged",
                "PetMotionKind.PbrShip"
            };

            string[] blocks = switchBody.Split(new[] { "break;" }, StringSplitOptions.None);
            foreach (string kind in requiredKinds)
            {
                bool matchedAndCallsHelper = false;
                for (int i = 0; i < blocks.Length; i++)
                {
                    if (Regex.IsMatch(blocks[i], @"case\s+" + Regex.Escape(kind) + @"\s*:"))
                    {
                        Assert.IsTrue(blocks[i].Contains("UpdateAnimatedPbrPet("),
                            $"Case '{kind}' in PetCompanionController.StepPet must call UpdateAnimatedPbrPet(...).");
                        matchedAndCallsHelper = true;
                        break;
                    }
                }
                Assert.IsTrue(matchedAndCallsHelper, $"Case '{kind}' not found in switch (def.Kind) of PetCompanionController.cs.");
            }
        }
    }
}
