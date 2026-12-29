using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class FlyingFaunaRigAndAnimationTests
    {
        private sealed class FaunaSpec
        {
            public readonly string AssetName;
            public readonly string ExpectedClipName;
            public readonly string ExpectedGuid;

            public FaunaSpec(string assetName, string expectedClipName, string expectedGuid)
            {
                AssetName = assetName;
                ExpectedClipName = expectedClipName;
                ExpectedGuid = expectedGuid;
            }
        }

        private static readonly FaunaSpec[] AureaNexoFauna =
        {
            new FaunaSpec("fauna_ether_manta_ray", "Fly", "6962c7f9286e471a8455dafa76ee9067"),
            new FaunaSpec("fauna_prism_imperial_owl", "Fly", "ca050bb179b741cd834d297cb3eb95f2"),
            new FaunaSpec("fauna_cosmic_koi_carp", "Swim", "9ca5199181d94d1f819a3851d29ac908")
        };

        private static readonly string[] RequiredFbxTokens =
        {
            "AnimationStack",
            "AnimationCurve",
            "Deformer",
            "Skin",
            "LimbNode"
        };

        private static readonly Regex LowerHex32GuidRegex =
            new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex UnicodeEscapeRegex =
            new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})", RegexOptions.Compiled);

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

        private static void AssertNoForbiddenUnicode(string text, string context)
        {
            Assert.IsNotNull(text, $"Null text in {context}.");
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                Assert.IsFalse(
                    IsForbiddenIconCodePoint(cp),
                    $"Forbidden glyph/emoji U+{cp:X4} found in {context}.");
            }

            foreach (Match match in UnicodeEscapeRegex.Matches(text))
            {
                string hex = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp))
                {
                    Assert.IsFalse(
                        IsForbiddenIconCodePoint(cp),
                        $"Forbidden escaped glyph/emoji U+{cp:X4} ({match.Value}) found in {context}.");
                }
            }
        }

        private static string RequireRepoRoot()
        {
            string[] seeds =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Resources")))
                        return dir;
                    var parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Ignore("Repository root not accessible from current test directory.");
            return string.Empty;
        }

        private static bool ContainsAsciiSequence(byte[] haystack, string asciiNeedle)
        {
            byte[] needle = Encoding.ASCII.GetBytes(asciiNeedle);
            int limit = haystack.Length - needle.Length;
            for (int i = 0; i <= limit; i++)
            {
                if (haystack[i] != needle[0]) continue;
                bool matched = true;
                for (int j = 1; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j])
                    {
                        matched = false;
                        break;
                    }
                }
                if (matched) return true;
            }
            return false;
        }

        private static string ExtractClipEntry(string metaText, string clipName, string context)
        {
            int clipsIdx = metaText.IndexOf("clipAnimations:", StringComparison.Ordinal);
            Assert.GreaterOrEqual(clipsIdx, 0, $"Missing clipAnimations block in {context}.");

            string tail = metaText.Substring(clipsIdx);
            Match nameMatch = Regex.Match(
                tail,
                @"^\s+name:\s*" + Regex.Escape(clipName) + @"\s*$",
                RegexOptions.Multiline);
            Assert.IsTrue(nameMatch.Success, $"Missing clip '{clipName}' in clipAnimations of {context}.");

            int entryStart = nameMatch.Index;
            int nextEntry = Regex.Match(
                tail.Substring(entryStart + nameMatch.Length),
                @"^\s*-\s+serializedVersion:",
                RegexOptions.Multiline).Index;
            if (nextEntry > 0)
                return tail.Substring(entryStart, nameMatch.Length + nextEntry);

            Match nextSection = Regex.Match(
                tail.Substring(entryStart + nameMatch.Length),
                @"^\s{4}[a-zA-Z]|^\s{2}[a-zA-Z]",
                RegexOptions.Multiline);
            if (nextSection.Success)
                return tail.Substring(entryStart, nameMatch.Length + nextSection.Index);

            return tail.Substring(entryStart);
        }

        private static int SkipCommentOrLiteral(string s, int i)
        {
            int n = s.Length;
            char c = s[i];

            if (c == '/' && i + 1 < n && s[i + 1] == '/')
            {
                int nl = s.IndexOf('\n', i + 2);
                return nl < 0 ? n : nl + 1;
            }
            if (c == '/' && i + 1 < n && s[i + 1] == '*')
            {
                int end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                return end < 0 ? n : end + 2;
            }
            if (c == '@' && i + 1 < n && s[i + 1] == '"')
            {
                int j = i + 2;
                while (j < n)
                {
                    if (s[j] == '"')
                    {
                        if (j + 1 < n && s[j + 1] == '"') { j += 2; continue; }
                        return j + 1;
                    }
                    j++;
                }
                return n;
            }
            if (c == '"' || c == '\'')
            {
                char quote = c;
                int j = i + 1;
                while (j < n)
                {
                    if (s[j] == '\\') { j += 2; continue; }
                    if (s[j] == quote) return j + 1;
                    j++;
                }
                return n;
            }
            return i;
        }

        private static string ExtractBracedBlock(string source, string marker, string context)
        {
            int start = source.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, $"Marker not found in {context}: {marker}");

            int braceOpen = -1;
            for (int i = start + marker.Length; i < source.Length; i++)
            {
                int next = SkipCommentOrLiteral(source, i);
                if (next > i)
                {
                    i = next - 1;
                    continue;
                }
                if (source[i] == '{')
                {
                    braceOpen = i;
                    break;
                }
            }

            Assert.GreaterOrEqual(braceOpen, 0, $"Opening brace not found for {marker} in {context}.");

            int depth = 0;
            for (int i = braceOpen; i < source.Length; i++)
            {
                int next = SkipCommentOrLiteral(source, i);
                if (next > i)
                {
                    i = next - 1;
                    continue;
                }
                char c = source[i];
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(braceOpen, i - braceOpen + 1);
                }
            }

            Assert.Fail($"Unbalanced braces while extracting {marker} in {context}.");
            return string.Empty;
        }

        [Test]
        public void AureaNexoFaunaFbxs_All3AreRiggedGenericWithLoopingClips_AndMeshCompressionZero()
        {
            string repoRoot = RequireRepoRoot();
            string assetsDir = Path.Combine(repoRoot, "Game", "Assets");
            string faunaDir = Path.Combine(assetsDir, "Resources", "Models", "AureaNexo", "Fauna");
            Assert.IsTrue(Directory.Exists(faunaDir), $"Missing fauna directory: {faunaDir}");

            var guidOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string metaPath in Directory.GetFiles(assetsDir, "*.meta", SearchOption.AllDirectories))
            {
                string content = File.ReadAllText(metaPath);
                Match m = LowerHex32GuidRegex.Match(content);
                if (!m.Success) continue;
                string guid = m.Groups[1].Value;
                if (guidOwners.TryGetValue(guid, out string existingOwner))
                {
                    Assert.Fail($"Duplicate GUID {guid} shared between '{existingOwner}' and '{metaPath}'.");
                }
                guidOwners[guid] = metaPath;
            }

            var seenFaunaGuids = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < AureaNexoFauna.Length; i++)
            {
                FaunaSpec spec = AureaNexoFauna[i];
                string fbxPath = Path.Combine(faunaDir, spec.AssetName + ".fbx");
                string metaPath = fbxPath + ".meta";

                Assert.IsTrue(File.Exists(fbxPath), $"Missing FBX: {fbxPath}");
                Assert.IsTrue(File.Exists(metaPath), $"Missing FBX meta: {metaPath}");

                byte[] bytes = File.ReadAllBytes(fbxPath);
                Assert.Greater(bytes.Length, 1024, $"FBX unexpectedly small: {fbxPath}");
                for (int t = 0; t < RequiredFbxTokens.Length; t++)
                {
                    string token = RequiredFbxTokens[t];
                    Assert.IsTrue(
                        ContainsAsciiSequence(bytes, token),
                        $"FBX '{spec.AssetName}.fbx' missing required skeletal/animation token '{token}'.");
                }

                string meta = File.ReadAllText(metaPath);
                Match guidMatch = LowerHex32GuidRegex.Match(meta);
                Assert.IsTrue(guidMatch.Success, $"Invalid or missing lowercase 32-hex GUID in {spec.AssetName}.fbx.meta.");
                string guid = guidMatch.Groups[1].Value;
                Assert.AreEqual(spec.ExpectedGuid, guid, $"GUID changed unexpectedly in {spec.AssetName}.fbx.meta.");
                Assert.IsTrue(seenFaunaGuids.Add(guid), $"Duplicate fauna GUID: {guid}");

                Assert.IsTrue(
                    Regex.IsMatch(meta, @"^\s*animationType:\s*2\s*$", RegexOptions.Multiline),
                    $"{spec.AssetName}.fbx.meta must set animationType: 2 (Generic).");
                Assert.IsTrue(
                    Regex.IsMatch(meta, @"^\s*importAnimation:\s*1\s*$", RegexOptions.Multiline),
                    $"{spec.AssetName}.fbx.meta must set importAnimation: 1.");
                Assert.IsTrue(
                    Regex.IsMatch(meta, @"^\s*meshCompression:\s*0\s*$", RegexOptions.Multiline),
                    $"{spec.AssetName}.fbx.meta must keep meshCompression: 0.");

                string clipBlock = ExtractClipEntry(meta, spec.ExpectedClipName, spec.AssetName + ".fbx.meta");
                Assert.IsTrue(
                    Regex.IsMatch(clipBlock, @"^\s*loopTime:\s*1\s*$", RegexOptions.Multiline),
                    $"Clip '{spec.ExpectedClipName}' in {spec.AssetName}.fbx.meta must set loopTime: 1.");
            }
        }

        [Test]
        public void StaticGuards_AureaNexoAndMiragem_WirePlayableGraphLoopAndDropScaleFake()
        {
            string repoRoot = RequireRepoRoot();
            string presDir = "Present" + "ation";
            string aureaPath = Path.Combine(
                repoRoot, "Game", "Assets", "Scripts", presDir, "AureaNexo", "AureaNexoAssetSlotLoader.cs");
            string miragemPath = Path.Combine(
                repoRoot, "Game", "Assets", "Scripts", presDir, "MiragemDeVidro", "MiragemRuntimeController.cs");

            Assert.IsTrue(File.Exists(aureaPath), $"Missing file: {aureaPath}");
            Assert.IsTrue(File.Exists(miragemPath), $"Missing file: {miragemPath}");

            string aureaSrc = File.ReadAllText(aureaPath);
            AssertNoForbiddenUnicode(aureaSrc, "AureaNexoAssetSlotLoader.cs");

            StringAssert.Contains("class AureaNexoFaunaClipPlayer", aureaSrc);
            StringAssert.Contains("AttachLoop(", aureaSrc);
            StringAssert.Contains("PlayableGraph", aureaSrc);

            string orbitBlock = ExtractBracedBlock(aureaSrc, "class AureaNexoOrbitMover", "AureaNexoAssetSlotLoader.cs");
            Assert.IsFalse(orbitBlock.Contains("CreatePrimitive", StringComparison.Ordinal), "AureaNexoOrbitMover must not call CreatePrimitive.");

            string playerBlock = ExtractBracedBlock(aureaSrc, "class AureaNexoFaunaClipPlayer", "AureaNexoAssetSlotLoader.cs");
            Assert.IsFalse(playerBlock.Contains("CreatePrimitive", StringComparison.Ordinal), "AureaNexoFaunaClipPlayer must not call CreatePrimitive.");
            string onDestroyBlock = ExtractBracedBlock(playerBlock, "private void OnDestroy()", "AureaNexoFaunaClipPlayer");
            StringAssert.Contains("_graph.IsValid()", onDestroyBlock);
            StringAssert.Contains("_graph.Destroy()", onDestroyBlock);

            string populateBlock = ExtractBracedBlock(aureaSrc, "public AureaNexoAssetLoadReport PopulateSlots(", "AureaNexoAssetSlotLoader.cs");
            Assert.IsFalse(populateBlock.Contains("CreatePrimitive", StringComparison.Ordinal), "PopulateSlots must not call CreatePrimitive.");
            StringAssert.Contains("AureaNexoFaunaClipPlayer.AttachLoop(", populateBlock);

            Assert.IsFalse(aureaSrc.Contains("wingFlex", StringComparison.Ordinal), "Old fake wingFlex scale wobble must be removed from AureaNexoAssetSlotLoader.cs.");
            Assert.IsFalse(
                aureaSrc.Contains("transform.localScale = new Vector3(_baseScale.x * wingFlex", StringComparison.Ordinal),
                "Old fake localScale wingFlex wobble must be removed from AureaNexoAssetSlotLoader.cs.");

            string miragemSrc = File.ReadAllText(miragemPath);
            AssertNoForbiddenUnicode(miragemSrc, "MiragemRuntimeController.cs");
            Assert.IsFalse(miragemSrc.Contains("CreatePrimitive", StringComparison.Ordinal), "MiragemRuntimeController.cs must not call CreatePrimitive.");
            StringAssert.Contains("AureaNexoFaunaClipPlayer.AttachLoop", miragemSrc);
        }
    }
}
