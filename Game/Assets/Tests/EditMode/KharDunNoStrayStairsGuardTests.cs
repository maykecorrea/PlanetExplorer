using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core guard test ensuring the stray decorative Phase 1 stair blocks (drive_prop_08)
    /// and wooden ladders (quarry_wooden_ladder) are not reintroduced into Khar-Dun, while
    /// preserving collider classifier rules and the two gameplay-functional staircases.
    /// </summary>
    public sealed class KharDunNoStrayStairsGuardTests
    {
        private const string BuilderPath = "Game/Assets/Scripts/Presentation/Environment/KharDunPhase1BiomeEnvironmentBuilder.cs";
        private const string CenarioAGridDataPath = "Game/Assets/Scripts/Core/Story/KharDunCenarioAGridData.cs";
        private const string SceneCenarioAPath = "Game/Assets/Scenes/Scene_KharDun_CenarioA.unity";
        private const string SceneCenarioBPath = "Game/Assets/Scenes/Scene_KharDun_CenarioB.unity";
        private const string SceneCenarioCPath = "Game/Assets/Scenes/Scene_KharDun_CenarioC.unity";

        private const string PropStoneStairsGuid = "ef92ffc5fd8fc3742b0efbe3168c6c91";
        private const string DriveProp08Guid = "e1915bf3dbf7d034fbca231fbb24cab7";

        private static string FindRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed))
                    continue;

                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Could not locate repository root from AppContext.BaseDirectory or current directory.");
            return null;
        }

        private static string ReadRepoFile(string relativePath)
        {
            string fullPath = Path.Combine(FindRepoRoot(), relativePath);
            Assert.IsTrue(File.Exists(fullPath), "Missing file: " + relativePath);
            return File.ReadAllText(fullPath);
        }

        private static bool ContainsIgnoreCase(string haystack, string needle)
        {
            return haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string SliceBetween(string source, string startMarker, string endMarker, string label)
        {
            int start = source.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "Start marker not found for " + label + ": " + startMarker);
            int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
            Assert.Greater(end, start, "End marker not found for " + label + ": " + endMarker);
            return source.Substring(start, end - start);
        }

        private static string StripCStyleComments(string source)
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
                    while (i < len && source[i] != '\n' && source[i] != '\r')
                        i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < len && !(source[i] == '*' && source[i + 1] == '/'))
                        i++;
                    i = i + 1 < len ? i + 2 : len;
                    sb.Append(' ');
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
                        char s = source[i];
                        sb.Append(s);
                        i++;
                        if (isVerbatim)
                        {
                            if (s == '"')
                            {
                                if (i < len && source[i] == '"')
                                {
                                    sb.Append(source[i]);
                                    i++;
                                    continue;
                                }
                                break;
                            }
                        }
                        else
                        {
                            if (s == '\\' && i < len)
                            {
                                sb.Append(source[i]);
                                i++;
                                continue;
                            }
                            if (s == '"')
                                break;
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
                        char s = source[i];
                        sb.Append(s);
                        i++;
                        if (s == '\\' && i < len)
                        {
                            sb.Append(source[i]);
                            i++;
                            continue;
                        }
                        if (s == '\'')
                            break;
                    }
                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        [Test]
        public void KharDunPhase1BiomeEnvironmentBuilder_HasNoStrayStairsOrLadders()
        {
            string code = StripCStyleComments(ReadRepoFile(BuilderPath));

            string[] forbiddenTokens =
            {
                "DriveWalkableStair",
                "Pinaculos_Degraus",
                "Ruinas_Degraus_Sul",
                "Bastiao_DegrausSul",
                "Quarry_Degraus_O",
                "Bastiao_Escada_E",
                "Bastiao_Escada_NW"
            };

            foreach (string token in forbiddenTokens)
            {
                StringAssert.DoesNotContain(
                    token,
                    code,
                    "KharDunPhase1BiomeEnvironmentBuilder must not reintroduce stray stair/ladder token: " + token);
            }

            Assert.IsFalse(
                Regex.IsMatch(
                    code,
                    @"\bPlaceGrounded\s*\([^;]*?""quarry_wooden_ladder""",
                    RegexOptions.Singleline | RegexOptions.IgnoreCase),
                "KharDunPhase1BiomeEnvironmentBuilder must not spawn quarry_wooden_ladder via PlaceGrounded.");

            Assert.IsFalse(
                Regex.IsMatch(
                    code,
                    @"\bDriveProp\s*\(\s*[^,;]+,\s*0*8\s*,",
                    RegexOptions.Singleline),
                "KharDunPhase1BiomeEnvironmentBuilder must not spawn drive_prop_08 via DriveProp(..., 8, ...).");

            Assert.IsFalse(
                Regex.IsMatch(
                    code,
                    @"\bDriveSlabFlush\s*\(\s*[^,;]+,\s*0*8\s*,",
                    RegexOptions.Singleline),
                "KharDunPhase1BiomeEnvironmentBuilder must not spawn drive_prop_08 via DriveSlabFlush(..., 8, ...).");

            // Keep classifier and masonry rules intact so VegetationNoColliderAndSolidPropTests stays green.
            string classifyBody = SliceBetween(
                code,
                "public static BiomeColliderKind ClassifyBiomeModelCollider(",
                "private static bool IsFinite(",
                "ClassifyBiomeModelCollider");

            string noneBlock = SliceBetween(
                classifyBody,
                "string m = modelName.ToLowerInvariant();",
                "if (m.StartsWith(\"palm_\"",
                "ClassifyBiomeModelCollider None branch");
            StringAssert.Contains(
                "m.Contains(\"wooden_ladder\")",
                noneBlock,
                "wooden_ladder must remain in ClassifyBiomeModelCollider None branch.");
            StringAssert.Contains(
                "return BiomeColliderKind.None;",
                noneBlock,
                "ClassifyBiomeModelCollider None branch must return BiomeColliderKind.None.");

            string solidBoxBlock = SliceBetween(
                classifyBody,
                "return BiomeColliderKind.OpenArchJambs;",
                "return BiomeColliderKind.SolidBox;",
                "ClassifyBiomeModelCollider SolidBox branch");
            StringAssert.Contains(
                "m == \"drive_prop_08\"",
                solidBoxBlock,
                "drive_prop_08 must remain in ClassifyBiomeModelCollider SolidBox branch.");

            string masonryBody = SliceBetween(
                code,
                "private static bool IsMasonryOrSolidStructure(",
                "private static bool TryComputeYawLocalBounds(",
                "IsMasonryOrSolidStructure");
            StringAssert.Contains(
                "m == \"drive_prop_08\"",
                masonryBody,
                "drive_prop_08 must remain in IsMasonryOrSolidStructure.");
        }

        [Test]
        public void SceneKharDunCenarioA_AndC_HaveNoStaticStoneStairs()
        {
            string[] scenePaths =
            {
                SceneCenarioAPath,
                SceneCenarioCPath
            };

            string[] forbiddenRefs =
            {
                "prop_stone_stairs",
                PropStoneStairsGuid,
                DriveProp08Guid
            };

            foreach (string scenePath in scenePaths)
            {
                string sceneYaml = ReadRepoFile(scenePath);
                foreach (string forbidden in forbiddenRefs)
                {
                    Assert.IsFalse(
                        ContainsIgnoreCase(sceneYaml, forbidden),
                        scenePath + " must not reference stray stair asset/GUID: " + forbidden);
                }
            }
        }

        [Test]
        public void FunctionalPhase1Staircases_RemainPreserved()
        {
            string gridCode = StripCStyleComments(ReadRepoFile(CenarioAGridDataPath));
            StringAssert.Contains(
                "MeditationStairCells",
                gridCode,
                "Valerius hill staircase (MeditationStairCells) must remain preserved in KharDunCenarioAGridData.cs.");

            string sceneB = ReadRepoFile(SceneCenarioBPath);
            StringAssert.Contains(
                "Socket_EntryStairs_CenarioB",
                sceneB,
                "Functional cavern entry socket Socket_EntryStairs_CenarioB must remain preserved in Scene_KharDun_CenarioB.unity.");
            StringAssert.Contains(
                "prop_stone_stairs",
                sceneB,
                "Functional cavern entry bridge prop_stone_stairs must remain preserved in Scene_KharDun_CenarioB.unity.");
        }
    }
}
