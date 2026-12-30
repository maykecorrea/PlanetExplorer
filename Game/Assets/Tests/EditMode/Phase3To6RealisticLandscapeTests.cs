using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# 9.0 NUnit EditMode tests covering Wave 0 shared PlanetarySoilSample
    /// and Phases 3-6 (Ferrum-IX, No-Zero, Miragem de Vidro, Selva Venenosa de Vyr)
    /// DriveAsset catalogs, terrain sculpting invariants, and 6-layer PBR soil weights.
    /// Zero UnityEngine / Presentation dependency so pure-Core runners compile and execute it.
    /// </summary>
    public sealed class Phase3To6RealisticLandscapeTests
    {
        private const long MaxDriveFbxBytes = 2_500_000L;
        private const long MaxCustomFbxBytes = 2_000_000L;
        private const float WeightSumTolerance = 1e-4f;

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static string ResolveResourcesRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets", "Resources");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets", "Resources");
                if (Directory.Exists(direct)) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets", "Resources");
        }

        private static void AssertCatalogValid(
            string phaseLabel,
            IReadOnlyList<PlanetaryDriveAssetSpec> all,
            int expectedCount,
            int expectedCustomCount,
            Func<string, (bool found, PlanetaryDriveAssetSpec spec)> tryGet,
            Func<string, PlanetaryDriveAssetSpec> get,
            Func<string[], IReadOnlyList<PlanetaryDriveAssetSpec>> getMany)
        {
            Assert.IsNotNull(all, $"{phaseLabel}: catalog All must not be null.");
            Assert.AreEqual(expectedCount, all.Count, $"{phaseLabel}: unexpected catalog count.");

            int customCount = all.Count(s => s.IsCustomSculpt);
            Assert.AreEqual(expectedCustomCount, customCount, $"{phaseLabel}: unexpected custom sculpt count.");

            string resourcesRoot = ResolveResourcesRoot();
            bool hasResourcesOnDisk = Directory.Exists(resourcesRoot);
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var missingFiles = new List<string>();
            var oversizedFiles = new List<string>();

            for (int i = 0; i < all.Count; i++)
            {
                PlanetaryDriveAssetSpec spec = all[i];
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.Id), $"{phaseLabel}: entry {i} has empty Id.");
                Assert.IsTrue(seenIds.Add(spec.Id), $"{phaseLabel}: duplicate Id '{spec.Id}'.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.ResourcePath), $"{phaseLabel}: '{spec.Id}' has empty ResourcePath.");
                Assert.IsTrue(
                    spec.ResourcePath.StartsWith("Models/EnvironmentKit/", StringComparison.Ordinal),
                    $"{phaseLabel}: '{spec.Id}' ResourcePath should live under Models/EnvironmentKit/: '{spec.ResourcePath}'.");
                Assert.Greater(spec.NominalHeightMeters, 0f, $"{phaseLabel}: '{spec.Id}' NominalHeightMeters must be > 0.");
                Assert.IsTrue(IsFinite(spec.NominalHeightMeters), $"{phaseLabel}: '{spec.Id}' NominalHeightMeters must be finite.");

                var tg = tryGet(spec.Id);
                Assert.IsTrue(tg.found, $"{phaseLabel}: TryGet failed for '{spec.Id}'.");
                Assert.AreEqual(spec.Id, tg.spec.Id, $"{phaseLabel}: TryGet returned wrong Id.");
                Assert.AreEqual(spec.ResourcePath, tg.spec.ResourcePath, $"{phaseLabel}: TryGet returned wrong ResourcePath.");

                PlanetaryDriveAssetSpec fetched = get(spec.Id);
                Assert.AreEqual(spec.Id, fetched.Id, $"{phaseLabel}: Get returned wrong Id.");

                if (hasResourcesOnDisk)
                {
                    string fbxPath = Path.Combine(resourcesRoot, spec.ResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                    if (!File.Exists(fbxPath) || !File.Exists(fbxPath + ".meta"))
                    {
                        missingFiles.Add($"{spec.Id} -> {spec.ResourcePath}.fbx(.meta)");
                    }
                    else
                    {
                        long size = new FileInfo(fbxPath).Length;
                        long limit = spec.IsCustomSculpt ? MaxCustomFbxBytes : MaxDriveFbxBytes;
                        if (size >= limit)
                            oversizedFiles.Add($"{spec.Id} ({size} bytes >= {limit})");
                    }
                }
            }

            // TryGet negative checks
            Assert.IsFalse(tryGet("").found, $"{phaseLabel}: TryGet empty string should return false.");
            Assert.IsFalse(tryGet(null).found, $"{phaseLabel}: TryGet null should return false.");
            Assert.IsFalse(tryGet("__nonexistent_asset_id__").found, $"{phaseLabel}: TryGet unknown id should return false.");

            // GetMany checks (valid subset + unknown ignored + empty/null)
            string[] sampleIds = { all[0].Id, "__nonexistent_asset_id__", all[all.Count - 1].Id };
            var many = getMany(sampleIds);
            Assert.IsNotNull(many, $"{phaseLabel}: GetMany returned null.");
            Assert.AreEqual(2, many.Count, $"{phaseLabel}: GetMany should return only the 2 valid IDs.");
            Assert.AreEqual(all[0].Id, many[0].Id);
            Assert.AreEqual(all[all.Count - 1].Id, many[1].Id);
            Assert.IsEmpty(getMany(Array.Empty<string>()), $"{phaseLabel}: GetMany empty array should return empty.");
            Assert.IsEmpty(getMany(null), $"{phaseLabel}: GetMany null should return empty.");

            if (hasResourcesOnDisk)
            {
                Assert.IsEmpty(missingFiles, $"{phaseLabel} missing FBX/.meta files:\n" + string.Join("\n", missingFiles));
                Assert.IsEmpty(oversizedFiles, $"{phaseLabel} oversized FBX files:\n" + string.Join("\n", oversizedFiles));
            }
        }

        private static void AssertSoilSampleValid(string phaseLabel, PlanetarySoilSample s, float x, float z, float slope)
        {
            float[] w = { s.W0, s.W1, s.W2, s.W3, s.W4, s.W5 };
            float sum = 0f;
            for (int k = 0; k < w.Length; k++)
            {
                Assert.IsTrue(IsFinite(w[k]), $"{phaseLabel}: non-finite W{k} at ({x},{z}), slope={slope}.");
                Assert.GreaterOrEqual(w[k], 0f, $"{phaseLabel}: negative W{k}={w[k]} at ({x},{z}), slope={slope}.");
                Assert.LessOrEqual(w[k], 1f + 1e-5f, $"{phaseLabel}: W{k}={w[k]} > 1 at ({x},{z}), slope={slope}.");
                sum += w[k];
            }

            Assert.AreEqual(1.0f, sum, WeightSumTolerance,
                $"{phaseLabel}: soil weight sum {sum:F6} != 1.0 at ({x},{z}), slope={slope}.");

            Assert.IsTrue(IsFinite(s.Wetness01), $"{phaseLabel}: non-finite Wetness01 at ({x},{z}).");
            Assert.GreaterOrEqual(s.Wetness01, 0f, $"{phaseLabel}: Wetness01 < 0 at ({x},{z}).");
            Assert.LessOrEqual(s.Wetness01, 1f, $"{phaseLabel}: Wetness01 > 1 at ({x},{z}).");

            Assert.IsTrue(IsFinite(s.Emissive01), $"{phaseLabel}: non-finite Emissive01 at ({x},{z}).");
            Assert.GreaterOrEqual(s.Emissive01, 0f, $"{phaseLabel}: Emissive01 < 0 at ({x},{z}).");
            Assert.LessOrEqual(s.Emissive01, 1f, $"{phaseLabel}: Emissive01 > 1 at ({x},{z}).");
        }

        private static void AssertTerrainAndSoilGrid(
            string phaseLabel,
            Func<float, float, float> sampleBaseY,
            Func<float, float, float> sampleSculptedY,
            Func<float, float, (float y, bool walkable)> sampleWalkable,
            Func<float, float, float, float, PlanetarySoilSample> computeSoil,
            (float x, float z, string label)[] keyInvariants,
            float arenaCenterX,
            float arenaCenterZ,
            float arenaRadius,
            float openCornerCoord,
            float openCornerThreshold)
        {
            // Key invariant points (spawn, arena center, habitat hubs) must preserve exact delta == 0
            foreach (var pt in keyInvariants)
            {
                float baseY = sampleBaseY(pt.x, pt.z);
                float sculptY = sampleSculptedY(pt.x, pt.z);
                Assert.IsTrue(IsFinite(sculptY), $"{phaseLabel}: non-finite height at {pt.label} ({pt.x},{pt.z}).");
                Assert.AreEqual(baseY, sculptY, 0f,
                    $"{phaseLabel}: invariant drift at {pt.label} ({pt.x},{pt.z}): base={baseY}, sculpted={sculptY}.");
            }

            // Arena center + interior radial ring must keep exact delta == 0
            for (int deg = 0; deg < 360; deg += 45)
            {
                double rad = deg * Math.PI / 180.0;
                float r = arenaRadius * 0.72f;
                float ax = arenaCenterX + (float)Math.Cos(rad) * r;
                float az = arenaCenterZ + (float)Math.Sin(rad) * r;
                float baseA = sampleBaseY(ax, az);
                float sculptA = sampleSculptedY(ax, az);
                Assert.AreEqual(baseA, sculptA, 0f,
                    $"{phaseLabel}: boss arena floor drift at ({ax:F1},{az:F1}): base={baseA}, sculpted={sculptA}.");
            }

            // Open horizon corners strictly below threshold
            float[] cornerSigns = { -1f, 1f };
            foreach (float sx in cornerSigns)
            {
                foreach (float sz in cornerSigns)
                {
                    float cx = sx * openCornerCoord;
                    float cz = sz * openCornerCoord;
                    float cy = sampleSculptedY(cx, cz);
                    Assert.IsTrue(IsFinite(cy), $"{phaseLabel}: non-finite corner height at ({cx},{cz}).");
                    Assert.Less(cy, openCornerThreshold,
                        $"{phaseLabel}: open horizon corner ({cx},{cz}) height {cy:F2} >= {openCornerThreshold:F2}.");
                }
            }

            // Non-finite input guards
            Assert.IsTrue(IsFinite(sampleSculptedY(float.NaN, 0f)), $"{phaseLabel}: NaN X should return finite height.");
            Assert.IsTrue(IsFinite(sampleSculptedY(0f, float.PositiveInfinity)), $"{phaseLabel}: +Inf Z should return finite height.");
            AssertSoilSampleValid(phaseLabel, computeSoil(float.NaN, float.NegativeInfinity, float.NaN, float.NaN), 0f, 0f, 0f);

            // Grid scan: 25x25 = 625 samples across [-480, 480] x [-480, 480]
            int walkableChecked = 0;
            int offPathModified = 0;
            float[] layerMax = new float[6];
            float[] testSlopes = { 0.04f, 0.22f, 0.65f };

            for (int iz = 0; iz <= 24; iz++)
            {
                float z = -480f + iz * 40f;
                for (int ix = 0; ix <= 24; ix++)
                {
                    float x = -480f + ix * 40f;
                    float baseY = sampleBaseY(x, z);
                    float y1 = sampleSculptedY(x, z);
                    float y2 = sampleSculptedY(x, z);

                    Assert.IsTrue(IsFinite(y1), $"{phaseLabel}: non-finite sculpted Y at ({x},{z}).");
                    Assert.AreEqual(y1, y2, 0f, $"{phaseLabel}: non-deterministic sculpted Y at ({x},{z}).");

                    var wSample = sampleWalkable(x, z);
                    if (wSample.walkable)
                    {
                        Assert.AreEqual(baseY, y1, 0f,
                            $"{phaseLabel}: walkable delta != 0 at ({x},{z}): base={baseY}, sculpted={y1}.");
                        walkableChecked++;
                    }
                    else if (Math.Abs(y1 - baseY) > 1e-4f)
                    {
                        offPathModified++;
                    }

                    float slope = testSlopes[(ix + iz) % testSlopes.Length];
                    PlanetarySoilSample soil = computeSoil(x, z, y1, slope);
                    AssertSoilSampleValid(phaseLabel, soil, x, z, slope);

                    if (soil.W0 > layerMax[0]) layerMax[0] = soil.W0;
                    if (soil.W1 > layerMax[1]) layerMax[1] = soil.W1;
                    if (soil.W2 > layerMax[2]) layerMax[2] = soil.W2;
                    if (soil.W3 > layerMax[3]) layerMax[3] = soil.W3;
                    if (soil.W4 > layerMax[4]) layerMax[4] = soil.W4;
                    if (soil.W5 > layerMax[5]) layerMax[5] = soil.W5;
                }
            }

            Assert.Greater(walkableChecked, 10, $"{phaseLabel}: too few walkable grid samples checked ({walkableChecked}).");
            Assert.Greater(offPathModified, 10, $"{phaseLabel}: off-path terrain sculpting appears inactive ({offPathModified}).");
            for (int k = 0; k < 6; k++)
            {
                Assert.Greater(layerMax[k], 0.05f,
                    $"{phaseLabel}: soil layer L{k} never activated meaningfully (max={layerMax[k]:F4}).");
            }
        }

        [Test]
        public void Wave0_PlanetarySoilSample_CreateNormalized_HandlesEdgeCases()
        {
            var zeroFallback = PlanetarySoilSample.CreateNormalized(0f, 0f, 0f, 0f, 0f, 0f, -0.5f, 1.8f);
            AssertSoilSampleValid("Wave0-Zero", zeroFallback, 0f, 0f, 0f);
            Assert.AreEqual(1f, zeroFallback.W0, 1e-5f);
            Assert.AreEqual(0f, zeroFallback.Wetness01, 1e-5f);
            Assert.AreEqual(1f, zeroFallback.Emissive01, 1e-5f);

            var clamped = PlanetarySoilSample.CreateNormalized(-3f, 2f, float.NaN, 2f, float.PositiveInfinity, 0f, float.NaN, 0.42f);
            AssertSoilSampleValid("Wave0-Clamp", clamped, 0f, 0f, 0f);
            Assert.AreEqual(0.5f, clamped.W1, 1e-5f);
            Assert.AreEqual(0.5f, clamped.W3, 1e-5f);
            Assert.AreEqual(0f, clamped.Wetness01, 1e-5f);
            Assert.AreEqual(0.42f, clamped.Emissive01, 1e-5f);
        }

        [Test]
        public void Catalogs_All4Phases_CountsHelpersAndFilesAreValid()
        {
            AssertCatalogValid(
                "Phase3-FerrumIX",
                FerrumIXPhase3DriveAssetCatalog.All,
                expectedCount: 21,
                expectedCustomCount: 2,
                id => (FerrumIXPhase3DriveAssetCatalog.TryGet(id, out var s), s),
                FerrumIXPhase3DriveAssetCatalog.Get,
                FerrumIXPhase3DriveAssetCatalog.GetMany);

            AssertCatalogValid(
                "Phase4-NoZero",
                NoZeroPhase4DriveAssetCatalog.All,
                expectedCount: 16,
                expectedCustomCount: 2,
                id => (NoZeroPhase4DriveAssetCatalog.TryGet(id, out var s), s),
                NoZeroPhase4DriveAssetCatalog.Get,
                NoZeroPhase4DriveAssetCatalog.GetMany);

            AssertCatalogValid(
                "Phase5-MiragemDeVidro",
                MiragemPhase5DriveAssetCatalog.All,
                expectedCount: 15,
                expectedCustomCount: 2,
                id => (MiragemPhase5DriveAssetCatalog.TryGet(id, out var s), s),
                MiragemPhase5DriveAssetCatalog.Get,
                MiragemPhase5DriveAssetCatalog.GetMany);

            AssertCatalogValid(
                "Phase6-SelvaVyr",
                SelvaVyrPhase6DriveAssetCatalog.All,
                expectedCount: 19,
                expectedCustomCount: 2,
                id => (SelvaVyrPhase6DriveAssetCatalog.TryGet(id, out var s), s),
                SelvaVyrPhase6DriveAssetCatalog.Get,
                SelvaVyrPhase6DriveAssetCatalog.GetMany);

            int totalCustom =
                FerrumIXPhase3DriveAssetCatalog.All.Count(s => s.IsCustomSculpt) +
                NoZeroPhase4DriveAssetCatalog.All.Count(s => s.IsCustomSculpt) +
                MiragemPhase5DriveAssetCatalog.All.Count(s => s.IsCustomSculpt) +
                SelvaVyrPhase6DriveAssetCatalog.All.Count(s => s.IsCustomSculpt);
            Assert.AreEqual(8, totalCustom, "Expected 8 total custom Blender-sculpted assets across Phases 3-6.");
        }

        [Test]
        public void Phase3_FerrumIX_TerrainAndSoil_InvariantsHold()
        {
            AssertTerrainAndSoilGrid(
                "Phase3-FerrumIX",
                FerrumIXWorldData.SampleTerrainVisualY,
                FerrumIXTerrainSculptRules.SampleTerrainSculptedY,
                (x, z) => (FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool w), w),
                FerrumIXTerrainSculptRules.ComputeSoilWeights,
                new[]
                {
                    (FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ, "Spawn"),
                    (FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ, "KargosArenaCenter"),
                    (FerrumIXWorldData.AntechamberCenterX, FerrumIXWorldData.AntechamberCenterZ, "Antechamber"),
                    (-320f, -280f, "SouthCivicDome"),
                    (60f, -360f, "ExcavationPits")
                },
                FerrumIXWorldData.ArenaCenterX,
                FerrumIXWorldData.ArenaCenterZ,
                FerrumIXWorldData.ArenaRadius,
                openCornerCoord: 1015f,
                openCornerThreshold: 0f);
        }

        [Test]
        public void Phase4_NoZero_TerrainAndSoil_InvariantsHold()
        {
            AssertTerrainAndSoilGrid(
                "Phase4-NoZero",
                NoZeroWorldData.SampleTerrainVisualY,
                NoZeroTerrainSculptRules.SampleTerrainSculptedY,
                (x, z) => (NoZeroWorldData.SampleWalkableFloorY(x, z, out bool w), w),
                NoZeroTerrainSculptRules.ComputeSoilWeights,
                new[]
                {
                    (NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ, "SpawnMemoryDock"),
                    (NoZeroWorldData.ArenaCenterX, NoZeroWorldData.ArenaCenterZ, "CentralSanctuaryArena"),
                    (240f, 0f, "SolenneChamber"),
                    (-240f, 0f, "MetronomeAvenue"),
                    (300f, 295f, "ServerArchive")
                },
                NoZeroWorldData.ArenaCenterX,
                NoZeroWorldData.ArenaCenterZ,
                NoZeroWorldData.ArenaRadius,
                openCornerCoord: 1015f,
                openCornerThreshold: -18f);
        }

        [Test]
        public void Phase5_MiragemDeVidro_TerrainAndSoil_InvariantsHold()
        {
            AssertTerrainAndSoilGrid(
                "Phase5-MiragemDeVidro",
                MiragemWorldData.SampleTerrainVisualY,
                MiragemTerrainSculptRules.SampleTerrainSculptedY,
                (x, z) => (MiragemWorldData.SampleWalkableFloorY(x, z, out bool w), w),
                MiragemTerrainSculptRules.ComputeSoilWeights,
                new[]
                {
                    (MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ, "SpawnPier"),
                    (MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ, "BossArenaCenter"),
                    (MiragemWorldData.OasisCenterX, MiragemWorldData.OasisCenterZ, "Oasis"),
                    (MiragemWorldData.CloisterCenterX, MiragemWorldData.CloisterCenterZ, "Cloister"),
                    (MiragemWorldData.ChessboardCenterX, MiragemWorldData.ChessboardCenterZ, "Chessboard"),
                    (MiragemWorldData.QuartzNeedlesCenterX, MiragemWorldData.QuartzNeedlesCenterZ, "QuartzNeedles"),
                    (MiragemWorldData.AntechamberCenterX, MiragemWorldData.AntechamberCenterZ, "Antechamber")
                },
                MiragemWorldData.ArenaCenterX,
                MiragemWorldData.ArenaCenterZ,
                MiragemWorldData.ArenaRadius,
                openCornerCoord: 1015f,
                openCornerThreshold: -2f);
        }

        [Test]
        public void Phase6_SelvaVyr_TerrainAndSoil_InvariantsHold()
        {
            AssertTerrainAndSoilGrid(
                "Phase6-SelvaVyr",
                SelvaVyrWorldData.SampleTerrainVisualY,
                SelvaVyrTerrainSculptRules.SampleTerrainSculptedY,
                (x, z) => (SelvaVyrWorldData.SampleWalkableFloorY(x, z, out bool w), w),
                SelvaVyrTerrainSculptRules.ComputeSoilWeights,
                new[]
                {
                    (SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ, "SpawnDelta"),
                    (SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ, "DredgeArenaCenter"),
                    (SelvaVyrWorldData.MangroveCenterX, SelvaVyrWorldData.MangroveCenterZ, "Mangrove"),
                    (SelvaVyrWorldData.MushroomCenterX, SelvaVyrWorldData.MushroomCenterZ, "Mushroom"),
                    (SelvaVyrWorldData.NurseryCenterX, SelvaVyrWorldData.NurseryCenterZ, "Nursery"),
                    (SelvaVyrWorldData.SpringCenterX, SelvaVyrWorldData.SpringCenterZ, "Spring"),
                    (SelvaVyrWorldData.AntechamberCenterX, SelvaVyrWorldData.AntechamberCenterZ, "Antechamber")
                },
                SelvaVyrWorldData.ArenaCenterX,
                SelvaVyrWorldData.ArenaCenterZ,
                SelvaVyrWorldData.ArenaRadius,
                openCornerCoord: 1015f,
                openCornerThreshold: 0f);
        }
    }
}
