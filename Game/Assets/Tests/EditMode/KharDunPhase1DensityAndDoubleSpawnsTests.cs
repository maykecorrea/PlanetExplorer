using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# EditMode verification suite (zero UnityEngine, Backend, or TestContext dependencies)
    /// guarding Phase 1 (Khar-Dun Cenario A) doubled common enemy density, valid/safe socket placement,
    /// runtime spawning + minimap pool wiring, and Phase 1 map declutter constants.
    /// </summary>
    [TestFixture]
    public sealed class KharDunPhase1DensityAndDoubleSpawnsTests
    {
        [Test]
        public void CenarioA_CommonEnemyCount_IsDoubled_AndAllSocketsAreValidAndSafe()
        {
            var g = KharDunCenarioAGridData.Build();
            var reach = g.ComputeReachableFromSpawn();

            var allEnemies = g.Sockets
                .Where(s => s.Category == KharDunSocketCategory.EncounterEnemy)
                .ToList();
            Assert.GreaterOrEqual(allEnemies.Count, 120,
                "Phase 1 common EncounterEnemy count must be doubled (>= 120, 2x original 62).");

            var zSockets = allEnemies
                .Where(s => !string.IsNullOrEmpty(s.Name) &&
                            s.Name.StartsWith(KharDunCenarioAGridData.ZoneAPackPrefix, StringComparison.Ordinal))
                .ToList();

            foreach (var pk in KharDunCenarioAGridData.ZoneAPacks)
            {
                int placed = zSockets.Count(s =>
                    s.Name.StartsWith(KharDunCenarioAGridData.ZoneAPackPrefix + pk.Id + "_", StringComparison.Ordinal));
                Assert.AreEqual(pk.Count, placed, $"Zone A pack '{pk.Id}' must place exactly {pk.Count} sockets.");
                if (!pk.Loose)
                {
                    Assert.That(pk.Count, Is.InRange(3, 6),
                        $"Non-loose pack '{pk.Id}' must keep Count in [3, 6].");
                }
            }

            var n1Pack = KharDunCenarioAGridData.ZoneAPacks.FirstOrDefault(pk => pk.Id == "N1");
            Assert.IsNotNull(n1Pack, "Pack N1 must remain defined.");
            Assert.AreEqual(4, n1Pack.Count, "Pack N1 must preserve Count == 4.");

            var l3Pack = KharDunCenarioAGridData.ZoneAPacks.FirstOrDefault(pk => pk.Id == "L3");
            Assert.IsNotNull(l3Pack, "Pack L3 must remain defined.");
            Assert.AreEqual(1, l3Pack.Count, "Pack L3 must preserve Count == 1.");

            Assert.AreEqual(
                allEnemies.Count,
                allEnemies.Select(s => (s.GridX, s.GridY)).Distinct().Count(),
                "Every EncounterEnemy socket must occupy a unique (GridX, GridY) tile.");

            foreach (var s in allEnemies)
            {
                Assert.IsTrue(g.Walkable[s.GridX, s.GridY], $"{s.Name} must be on a walkable tile.");
                Assert.IsTrue(reach[s.GridX, s.GridY], $"{s.Name} must be reachable from spawn.");
                Assert.That(
                    s.SuggestedEnemyLevel,
                    Is.InRange(KharDunCenarioAGridData.CenarioAMinEnemyLevel, KharDunCenarioAGridData.CenarioAMaxEnemyLevel),
                    $"{s.Name} SuggestedEnemyLevel must stay in Cenario A band.");
                Assert.IsFalse(
                    string.IsNullOrEmpty(s.SuggestedEnemyAssetId),
                    $"{s.Name} must have a non-empty SuggestedEnemyAssetId.");
            }

            var safeSockets = g.Sockets
                .Where(s => s.Name == "Socket_PlayerSpawn"
                         || s.Category == KharDunSocketCategory.CampProp
                         || s.Category == KharDunSocketCategory.Checkpoint
                         || s.Category == KharDunSocketCategory.CaveTrigger)
                .ToList();
            Assert.Greater(safeSockets.Count, 0, "Expected at least one safe socket.");
            Assert.Greater(zSockets.Count, 0, "Expected Zone A pack sockets to check against safe sockets.");

            foreach (var m in zSockets)
            {
                Assert.IsFalse(g.WaterTiles[m.GridX, m.GridY], $"{m.Name} must be on a dry tile.");
                foreach (var safe in safeSockets)
                {
                    double dx = m.GridX - safe.GridX;
                    double dy = m.GridY - safe.GridY;
                    double distMeters = Math.Sqrt(dx * dx + dy * dy) * KharDunCenarioAGridData.TileSizeMeters;
                    Assert.Greater(distMeters, 15.0,
                        $"{m.Name} must be > 15.0m away from safe socket {safe.Name} (was {distMeters:F2}m).");
                }
            }
        }

        [Test]
        public void SourceGuard_RuntimeSpawnsNewZoneASockets_AndMinimapSupportsDoubledPool()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string monsterSkillsRel = "Scripts/Presentation/KharDunWorldCombatController.MonsterSkills.cs";
            string monsterSkillsSrc = ReadPureLfSource(assetsRoot, monsterSkillsRel);
            Assert.IsTrue(monsterSkillsSrc.Contains("EnsureZoneACommonPackSocketsPresent"),
                monsterSkillsRel + " must contain EnsureZoneACommonPackSocketsPresent.");
            Assert.IsTrue(monsterSkillsSrc.Contains("ZoneAPackPrefix"),
                monsterSkillsRel + " must reference ZoneAPackPrefix.");

            string minimapRel = "Scripts/Presentation/KharDunHudMinimap.cs";
            string minimapSrc = ReadPureLfSource(assetsRoot, minimapRel);
            int markerPool = ParseIntConstant(
                minimapSrc,
                @"const\s+int\s+MarkerPool\s*=\s*(\d+)\s*;",
                minimapRel,
                "MarkerPool");
            Assert.GreaterOrEqual(markerPool, 140,
                minimapRel + " MarkerPool must be >= 140 to display doubled Phase 1 enemies.");
        }

        [Test]
        public void SourceGuard_Phase1MapDeclutter_ReducedPropsAndVegetationDensity()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string propsRel = "Scripts/Presentation/Environment/KharDunZoneAPhase2StoryDresser.Props.cs";
            string propsSrc = ReadPureLfSource(assetsRoot, propsRel);

            int minProps = ParseIntConstant(
                propsSrc,
                @"const\s+int\s+MinScatteredPropCount\s*=\s*(\d+)\s*;",
                propsRel,
                "MinScatteredPropCount");
            int maxProps = ParseIntConstant(
                propsSrc,
                @"const\s+int\s+MaxScatteredPropCount\s*=\s*(\d+)\s*;",
                propsRel,
                "MaxScatteredPropCount");
            int targetProps = ParseIntConstant(
                propsSrc,
                @"const\s+int\s+TargetScatteredPropCount\s*=\s*(\d+)\s*;",
                propsRel,
                "TargetScatteredPropCount");
            float minSpacing = ParseFloatConstant(
                propsSrc,
                @"const\s+float\s+MinPropSpacingMeters\s*=\s*([0-9]+(?:\.[0-9]+)?)f\s*;",
                propsRel,
                "MinPropSpacingMeters");

            Assert.Greater(minProps, 0, "MinScatteredPropCount must be > 0.");
            Assert.LessOrEqual(minProps, 230, "MinScatteredPropCount must be <= 230.");
            Assert.LessOrEqual(maxProps, 320, "MaxScatteredPropCount must be <= 320.");
            Assert.LessOrEqual(minProps, maxProps, "MinScatteredPropCount must be <= MaxScatteredPropCount.");
            Assert.LessOrEqual(targetProps, 280, "TargetScatteredPropCount must be <= 280.");
            Assert.That(targetProps, Is.InRange(minProps, maxProps),
                "TargetScatteredPropCount must stay within [MinScatteredPropCount, MaxScatteredPropCount].");
            Assert.GreaterOrEqual(minSpacing, 2.0f, "MinPropSpacingMeters must be >= 2.0f.");

            string vegRel = "Scripts/Presentation/Environment/KharDunZoneAVegetation.cs";
            string vegSrc = ReadPureLfSource(assetsRoot, vegRel);
            float declutterMult = ParseFloatConstant(
                vegSrc,
                @"const\s+float\s+CenarioADeclutterDensityMultiplier\s*=\s*([0-9]+(?:\.[0-9]+)?)f\s*;",
                vegRel,
                "CenarioADeclutterDensityMultiplier");
            Assert.That(declutterMult, Is.InRange(0.50f, 0.75f),
                "CenarioADeclutterDensityMultiplier must be in [0.50f, 0.75f].");

            string drawBody = ExtractMethodBody(vegSrc, "public void Draw(Camera cam)", vegRel);
            Assert.IsTrue(drawBody.Contains("CenarioADeclutterDensityMultiplier"),
                vegRel + " Draw(Camera cam) must apply CenarioADeclutterDensityMultiplier.");

            string biomesRel = "Scripts/Presentation/Environment/KharDunPhase1BiomeEnvironmentBuilder.cs";
            string biomesSrc = ReadPureLfSource(assetsRoot, biomesRel);
            var gardenLoopMatch = Regex.Match(
                biomesSrc,
                @"for\s*\(\s*int\s+b\s*=\s*0\s*;\s*b\s*<\s*gardenBeds\.Length\s*;\s*b\+\+\s*\)\s*\{[^{}]*?for\s*\(\s*int\s+k\s*=\s*0\s*;\s*k\s*<\s*(\d+)\s*;\s*k\+\+\s*\)");
            Assert.IsTrue(gardenLoopMatch.Success,
                biomesRel + " must contain gardenBeds inner k-loop.");
            int gardenLoopBound = int.Parse(gardenLoopMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual(4, gardenLoopBound,
                biomesRel + " gardenBeds inner loop must use k < 4 (no longer k < 7).");
            Assert.IsTrue(biomesSrc.Contains("private void BuildOasis("),
                biomesRel + " must preserve BuildOasis method definition.");
            Assert.IsTrue(biomesSrc.Contains("BuildOasis(grid);"),
                biomesRel + " must preserve BuildOasis(grid); call.");
        }

        private static string ReadPureLfSource(string assetsRoot, string relativePath)
        {
            string fullPath = Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Missing source file: " + fullPath);
            string content = File.ReadAllText(fullPath);
            Assert.IsFalse(content.Contains("\r"), relativePath + " must use pure LF line endings (found CR).");
            return content;
        }

        private static int ParseIntConstant(string source, string pattern, string relativePath, string name)
        {
            var match = Regex.Match(source, pattern);
            Assert.IsTrue(match.Success, $"{relativePath} must declare constant {name}.");
            return int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        private static float ParseFloatConstant(string source, string pattern, string relativePath, string name)
        {
            var match = Regex.Match(source, pattern);
            Assert.IsTrue(match.Success, $"{relativePath} must declare float constant {name}.");
            return float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string ExtractMethodBody(string source, string signature, string relativePath)
        {
            int sigIdx = source.IndexOf(signature, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"{relativePath} must define '{signature}'.");

            int openIdx = source.IndexOf('{', sigIdx + signature.Length);
            Assert.GreaterOrEqual(openIdx, 0, $"{relativePath} '{signature}' must have an opening brace.");

            int depth = 0;
            for (int i = openIdx; i < source.Length; i++)
            {
                char ch = source[i];
                if (ch == '{')
                {
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openIdx, i - openIdx + 1);
                    }
                }
            }

            Assert.Fail($"{relativePath} '{signature}' has unbalanced braces.");
            return string.Empty;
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
    }
}
