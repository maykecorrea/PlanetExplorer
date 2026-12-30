using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# 9.0 NUnit EditMode tests covering Phases 7-10 &amp; Epilogue
    /// (Fenda dos Destrocos, Santuario do Eclipse Perpetuo, Mar de Nevoa Omega,
    /// Coracao Estilhacado de ANU, and Porto Livre de ANU) DriveAsset catalogs,
    /// terrain sculpting invariants, open horizon borders, and 6-layer PBR soil weights.
    /// Zero UnityEngine / Presentation dependency so pure-Core runners compile and execute it.
    /// </summary>
    public sealed class Phase7To10RealisticLandscapeTests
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
            IReadOnlyList<PlanetaryDriveAssetSpec> many = getMany(sampleIds);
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
            bool hasBossArena,
            float openCornerCoord,
            float openCornerThreshold,
            float maxSeaBedY = float.NaN,
            int minWalkableSamples = 10,
            int minOffPathModified = 10,
            bool checkFullWalkableMask = true)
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

            // Boss arena center + interior radial ring must keep exact delta == 0
            if (hasBossArena)
            {
                float baseC = sampleBaseY(arenaCenterX, arenaCenterZ);
                float sculptC = sampleSculptedY(arenaCenterX, arenaCenterZ);
                Assert.AreEqual(baseC, sculptC, 0f,
                    $"{phaseLabel}: arena center drift at ({arenaCenterX:F1},{arenaCenterZ:F1}): base={baseC}, sculpted={sculptC}.");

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
            }

            // Open horizon corners: exact delta == 0 (unmodified border) and strictly below threshold
            float[] cornerSigns = { -1f, 1f };
            foreach (float sx in cornerSigns)
            {
                foreach (float sz in cornerSigns)
                {
                    float cx = sx * openCornerCoord;
                    float cz = sz * openCornerCoord;
                    float baseC = sampleBaseY(cx, cz);
                    float cy = sampleSculptedY(cx, cz);
                    Assert.IsTrue(IsFinite(cy), $"{phaseLabel}: non-finite corner height at ({cx},{cz}).");
                    Assert.AreEqual(baseC, cy, 0f,
                        $"{phaseLabel}: open horizon corner ({cx},{cz}) drifted from base: base={baseC:F2}, sculpted={cy:F2}.");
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
            int seaBedChecked = 0;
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

                    if (!float.IsNaN(maxSeaBedY) && baseY <= maxSeaBedY)
                    {
                        Assert.AreEqual(baseY, y1, 0f,
                            $"{phaseLabel}: sea bed delta != 0 at ({x},{z}): base={baseY}, sculpted={y1}.");
                        seaBedChecked++;
                    }

                    if (checkFullWalkableMask)
                    {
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

            if (checkFullWalkableMask)
            {
                Assert.GreaterOrEqual(walkableChecked, minWalkableSamples,
                    $"{phaseLabel}: too few walkable grid samples checked ({walkableChecked}).");
            }
            Assert.GreaterOrEqual(offPathModified, minOffPathModified,
                $"{phaseLabel}: off-path terrain sculpting appears inactive ({offPathModified}).");
            if (!float.IsNaN(maxSeaBedY))
            {
                Assert.Greater(seaBedChecked, 10,
                    $"{phaseLabel}: too few sea bed samples checked ({seaBedChecked}).");
            }

            for (int k = 0; k < 6; k++)
            {
                Assert.Greater(layerMax[k], 0.05f,
                    $"{phaseLabel}: soil layer L{k} never activated meaningfully (max={layerMax[k]:F4}).");
            }
        }

        [Test]
        public void Catalogs_All4Phases_CountsHelpersAndFilesAreValid()
        {
            AssertCatalogValid(
                "Phase7-FendaDestrocos",
                FendaDestrocosPhase7DriveAssetCatalog.All,
                expectedCount: 17,
                expectedCustomCount: 2,
                id => (FendaDestrocosPhase7DriveAssetCatalog.TryGet(id, out var s), s),
                FendaDestrocosPhase7DriveAssetCatalog.Get,
                FendaDestrocosPhase7DriveAssetCatalog.GetMany);

            AssertCatalogValid(
                "Phase8-EclipsePerpetuo",
                EclipsePerpetuoPhase8DriveAssetCatalog.All,
                expectedCount: 22,
                expectedCustomCount: 2,
                id => (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet(id, out var s), s),
                EclipsePerpetuoPhase8DriveAssetCatalog.Get,
                EclipsePerpetuoPhase8DriveAssetCatalog.GetMany);

            AssertCatalogValid(
                "Phase9-MarDeNevoa",
                MarDeNevoaPhase9DriveAssetCatalog.All,
                expectedCount: 18,
                expectedCustomCount: 4,
                id => (MarDeNevoaPhase9DriveAssetCatalog.TryGet(id, out var s), s),
                MarDeNevoaPhase9DriveAssetCatalog.Get,
                MarDeNevoaPhase9DriveAssetCatalog.GetMany);

            AssertCatalogValid(
                "Phase10-CoracaoAnu",
                CoracaoAnuPhase10DriveAssetCatalog.All,
                expectedCount: 22,
                expectedCustomCount: 4,
                id => (CoracaoAnuPhase10DriveAssetCatalog.TryGet(id, out var s), s),
                CoracaoAnuPhase10DriveAssetCatalog.Get,
                CoracaoAnuPhase10DriveAssetCatalog.GetMany);

            int totalCustom =
                FendaDestrocosPhase7DriveAssetCatalog.All.Count(s => s.IsCustomSculpt) +
                EclipsePerpetuoPhase8DriveAssetCatalog.All.Count(s => s.IsCustomSculpt) +
                MarDeNevoaPhase9DriveAssetCatalog.All.Count(s => s.IsCustomSculpt) +
                CoracaoAnuPhase10DriveAssetCatalog.All.Count(s => s.IsCustomSculpt);
            Assert.AreEqual(12, totalCustom, "Expected 12 total custom Blender-sculpted assets across Phases 7-10 (2+2+4+4).");
        }

        [Test]
        public void Phase7_FendaDestrocos_TerrainAndSoil_InvariantsHold()
        {
            AssertTerrainAndSoilGrid(
                "Phase7-FendaDestrocos",
                FendaDestrocosWorldData.SampleTerrainVisualY,
                FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY,
                (x, z) => (FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out bool w), w),
                FendaDestrocosTerrainSculptRules.ComputeSoilWeights,
                new[]
                {
                    (FendaDestrocosWorldData.DefaultSpawnX, FendaDestrocosWorldData.DefaultSpawnZ, "SpawnTugDock"),
                    (FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ, "ArenaCenter")
                },
                FendaDestrocosWorldData.ArenaCenterX,
                FendaDestrocosWorldData.ArenaCenterZ,
                FendaDestrocosWorldData.ArenaRadius,
                hasBossArena: true,
                openCornerCoord: 1015f,
                openCornerThreshold: 0f);
        }

        [Test]
        public void Phase8_EclipsePerpetuo_TerrainAndSoil_InvariantsHold()
        {
            AssertTerrainAndSoilGrid(
                "Phase8-EclipsePerpetuo",
                EclipsePerpetuoWorldData.SampleTerrainVisualY,
                EclipsePerpetuoTerrainSculptRules.SampleTerrainSculptedY,
                (x, z) => (EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out bool w), w),
                EclipsePerpetuoTerrainSculptRules.ComputeSoilWeights,
                new[]
                {
                    (EclipsePerpetuoWorldData.DefaultSpawnX, EclipsePerpetuoWorldData.DefaultSpawnZ, "SpawnSouthGate"),
                    (EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ, "NorthCathedralArena"),
                    (EclipsePerpetuoTerrainSculptRules.SolarCourtyardCenterX, EclipsePerpetuoTerrainSculptRules.SolarCourtyardCenterZ, "SolarCourtyard"),
                    (EclipsePerpetuoTerrainSculptRules.SolarColonnadesCenterX, EclipsePerpetuoTerrainSculptRules.SolarColonnadesCenterZ, "SolarColonnades"),
                    (EclipsePerpetuoTerrainSculptRules.OrlaGardensCenterX, EclipsePerpetuoTerrainSculptRules.OrlaGardensCenterZ, "OrlaGardens"),
                    (EclipsePerpetuoTerrainSculptRules.PenumbraPlazaCenterX, EclipsePerpetuoTerrainSculptRules.PenumbraPlazaCenterZ, "PenumbraPlaza"),
                    (EclipsePerpetuoTerrainSculptRules.NightGroveCenterX, EclipsePerpetuoTerrainSculptRules.NightGroveCenterZ, "NightGrove"),
                    (EclipsePerpetuoTerrainSculptRules.ObsidianCatacombsCenterX, EclipsePerpetuoTerrainSculptRules.ObsidianCatacombsCenterZ, "ObsidianCatacombs"),
                    (EclipsePerpetuoTerrainSculptRules.NorthAntechamberCenterX, EclipsePerpetuoTerrainSculptRules.NorthAntechamberCenterZ, "NorthAntechamber")
                },
                EclipsePerpetuoWorldData.ArenaCenterX,
                EclipsePerpetuoWorldData.ArenaCenterZ,
                EclipsePerpetuoWorldData.ArenaRadius,
                hasBossArena: true,
                openCornerCoord: 1015f,
                openCornerThreshold: 0f);
        }

        [Test]
        public void Phase9_MarDeNevoa_TerrainAndSoil_InvariantsHold()
        {
            AssertTerrainAndSoilGrid(
                "Phase9-MarDeNevoa",
                MarDeNevoaWorldData.SampleTerrainVisualY,
                MarDeNevoaTerrainSculptRules.SampleTerrainSculptedY,
                (x, z) => (MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool w), w),
                MarDeNevoaTerrainSculptRules.ComputeSoilWeights,
                new[]
                {
                    (MarDeNevoaWorldData.DefaultSpawnX, MarDeNevoaWorldData.DefaultSpawnZ, "SpawnProw"),
                    (MarDeNevoaWorldData.LighthouseCenterX, MarDeNevoaWorldData.LighthouseCenterZ, "LighthousePlateau"),
                    (MarDeNevoaWorldData.ArenaCenterX, MarDeNevoaWorldData.ArenaCenterZ, "DreadnoughtArena")
                },
                MarDeNevoaWorldData.ArenaCenterX,
                MarDeNevoaWorldData.ArenaCenterZ,
                MarDeNevoaWorldData.ArenaRadius,
                hasBossArena: true,
                openCornerCoord: 1015f,
                openCornerThreshold: 0f);
        }

        [Test]
        public void Phase10_CoracaoAnu_TerrainAndSoil_InvariantsHold()
        {
            AssertTerrainAndSoilGrid(
                "Phase10-CoracaoAnu",
                CoracaoAnuWorldData.SampleTerrainVisualY,
                CoracaoAnuTerrainSculptRules.SampleTerrainSculptedY,
                (x, z) => (CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out bool w), w),
                CoracaoAnuTerrainSculptRules.ComputeSoilWeights,
                new[]
                {
                    (CoracaoAnuWorldData.DefaultSpawnX, CoracaoAnuWorldData.DefaultSpawnZ, "Spawn"),
                    (CoracaoAnuWorldData.ArenaCenterX, CoracaoAnuWorldData.ArenaCenterZ, "NorthThroneArena"),
                    (CoracaoAnuTerrainSculptRules.FracturedHallCenterX, CoracaoAnuTerrainSculptRules.FracturedHallCenterZ, "FracturedHall"),
                    (CoracaoAnuTerrainSculptRules.OrbitalBastionCenterX, CoracaoAnuTerrainSculptRules.OrbitalBastionCenterZ, "OrbitalBastion"),
                    (CoracaoAnuTerrainSculptRules.EternalCanyonCenterX, CoracaoAnuTerrainSculptRules.EternalCanyonCenterZ, "EternalCanyon"),
                    (CoracaoAnuTerrainSculptRules.GoldenPastWingCenterX, CoracaoAnuTerrainSculptRules.GoldenPastWingCenterZ, "GoldenPastWing"),
                    (CoracaoAnuTerrainSculptRules.GoldenPastLobeCenterX, CoracaoAnuTerrainSculptRules.GoldenPastLobeCenterZ, "GoldenPastLobe"),
                    (CoracaoAnuTerrainSculptRules.PresentSpineCenterX, CoracaoAnuTerrainSculptRules.PresentSpineCenterZ, "PresentSpine"),
                    (CoracaoAnuTerrainSculptRules.FreeWillThresholdCenterX, CoracaoAnuTerrainSculptRules.FreeWillThresholdCenterZ, "FreeWillThreshold"),
                    (CoracaoAnuTerrainSculptRules.CrystalFutureWingCenterX, CoracaoAnuTerrainSculptRules.CrystalFutureWingCenterZ, "CrystalFutureWing"),
                    (CoracaoAnuTerrainSculptRules.CrystalFutureLobeCenterX, CoracaoAnuTerrainSculptRules.CrystalFutureLobeCenterZ, "CrystalFutureLobe")
                },
                CoracaoAnuWorldData.ArenaCenterX,
                CoracaoAnuWorldData.ArenaCenterZ,
                CoracaoAnuWorldData.ArenaRadius,
                hasBossArena: true,
                openCornerCoord: 1015f,
                openCornerThreshold: 0f);
        }

        [Test]
        public void Epilogue_PortoLivreAnu_TerrainAndSoil_InvariantsHold()
        {
            // PortoLivreAnuWorldData.SampleWalkableFloorY marks the entire dist<=375m island + 4 piers walkable,
            // while PortoLivreAnuTerrainSculptRules preserves exact delta==0 on all 7 habitat cores, 5 checkpoints,
            // cardinal avenues, sea bed <= SeaLevelY (-2.2f), and outer horizon borders (maxAbs >= 468f).
            AssertTerrainAndSoilGrid(
                "Epilogue-PortoLivreAnu",
                PortoLivreAnuWorldData.SampleTerrainVisualY,
                PortoLivreAnuTerrainSculptRules.SampleTerrainSculptedY,
                (x, z) => (PortoLivreAnuWorldData.SampleWalkableFloorY(x, z, out bool w), w),
                PortoLivreAnuTerrainSculptRules.ComputeSoilWeights,
                new[]
                {
                    (PortoLivreAnuWorldData.DefaultSpawnX, PortoLivreAnuWorldData.DefaultSpawnZ, "SpawnOpenQuay"),
                    (PortoLivreAnuTerrainSculptRules.OpenQuayCenterX, PortoLivreAnuTerrainSculptRules.OpenQuayCenterZ, "OpenQuay"),
                    (PortoLivreAnuTerrainSculptRules.CentralPlazaCenterX, PortoLivreAnuTerrainSculptRules.CentralPlazaCenterZ, "CentralPlaza"),
                    (PortoLivreAnuTerrainSculptRules.MemorialGardenCenterX, PortoLivreAnuTerrainSculptRules.MemorialGardenCenterZ, "MemorialGarden"),
                    (PortoLivreAnuTerrainSculptRules.SurvivorsVillageCenterX, PortoLivreAnuTerrainSculptRules.SurvivorsVillageCenterZ, "SurvivorsVillage"),
                    (PortoLivreAnuTerrainSculptRules.ShipyardCenterX, PortoLivreAnuTerrainSculptRules.ShipyardCenterZ, "Shipyard"),
                    (PortoLivreAnuTerrainSculptRules.NyraGardenCenterX, PortoLivreAnuTerrainSculptRules.NyraGardenCenterZ, "NyraGarden"),
                    (PortoLivreAnuTerrainSculptRules.AstralPinnacleCenterX, PortoLivreAnuTerrainSculptRules.AstralPinnacleCenterZ, "AstralPinnacle"),
                    (-24f, -312f, "CheckpointOpenQuay"),
                    (-32f, -24f, "CheckpointCentralPlaza"),
                    (-238f, 216f, "CheckpointMemorial"),
                    (-266f, -12f, "CheckpointVillage"),
                    (266f, -12f, "CheckpointShipyard"),
                    (0f, -180f, "SouthCardinalAvenue"),
                    (0f, 180f, "NorthCardinalAvenue"),
                    (-180f, 0f, "WestCardinalAvenue"),
                    (180f, 0f, "EastCardinalAvenue")
                },
                arenaCenterX: 0f,
                arenaCenterZ: 0f,
                arenaRadius: 0f,
                hasBossArena: false,
                openCornerCoord: 515f,
                openCornerThreshold: 0f,
                maxSeaBedY: PortoLivreAnuWorldData.SeaLevelY,
                checkFullWalkableMask: false);
        }
    }
}
