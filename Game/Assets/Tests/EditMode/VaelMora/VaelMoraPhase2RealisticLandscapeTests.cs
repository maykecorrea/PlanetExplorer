using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Pure NUnit EditMode tests for Phase 2 (Vael-Mora 1000x1000m + Aquatic Mode 2.5D Abyss):
    /// - VaelMoraPhase2DriveAssetCatalog (44 assets: 12 aquatic + 32 surface, unique IDs, ResourcePath root, FBX on disk);
    /// - VaelMoraTerrainSculptRules (elevation invariants, all 10 habitats finite/deterministic, 6-layer soil &amp; 4-layer abyss weights sum to 1.0);
    /// - VaelMoraMapPlan (12 chunks including atol/fiorde/delta, 8 anchors, RootTrailCorridorZ == 508f, no SW-only corner bug, deterministic Build()).
    /// Zero UnityEngine dependency.
    /// </summary>
    public sealed class VaelMoraPhase2RealisticLandscapeTests
    {
        private const long MaxFbxBytes = 2_500_000L;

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

        [Test]
        public void DriveAssetCatalog_Has44UniqueAssets_12Aquatic_32Surface_AndValidPaths()
        {
            var all = VaelMoraPhase2DriveAssetCatalog.All;
            Assert.IsNotNull(all);
            Assert.AreEqual(44, all.Count, $"Expected 44 Phase 2 Drive assets, found {all.Count}.");

            int aquaticCount = all.Count(s => s.IsAquatic);
            int surfaceCount = all.Count(s => !s.IsAquatic);
            Assert.AreEqual(12, aquaticCount, $"Expected 12 aquatic assets, found {aquaticCount}.");
            Assert.AreEqual(32, surfaceCount, $"Expected 32 surface assets, found {surfaceCount}.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var resourcesRoot = ResolveResourcesRoot();
            Assert.IsTrue(Directory.Exists(resourcesRoot), $"Resources directory not found: '{resourcesRoot}'.");

            var missingFbx = new List<string>();
            var oversizedFbx = new List<string>();

            foreach (var spec in all)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.Id), "Asset entry with empty ID.");
                Assert.IsTrue(seenIds.Add(spec.Id), $"Duplicate ID in Phase 2 catalog: '{spec.Id}'.");
                Assert.IsTrue(
                    spec.ResourcePath.StartsWith("Models/EnvironmentKit/Phase2/", StringComparison.Ordinal),
                    $"Asset '{spec.Id}' ResourcePath must start with 'Models/EnvironmentKit/Phase2/': '{spec.ResourcePath}'.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.DriveSourceName), $"Asset '{spec.Id}' missing DriveSourceName.");
                Assert.Greater(spec.NominalHeightMeters, 0f, $"Asset '{spec.Id}' must have positive NominalHeightMeters.");

                Assert.IsTrue(VaelMoraPhase2DriveAssetCatalog.IsKnownId(spec.Id));
                Assert.IsTrue(VaelMoraPhase2DriveAssetCatalog.TryGet(spec.Id, out var fetched));
                Assert.AreEqual(spec.Id, fetched.Id);
                Assert.AreEqual(spec.ResourcePath, VaelMoraPhase2DriveAssetCatalog.GetResourcePath(spec.Id));

                string fbxPath = Path.Combine(resourcesRoot, spec.ResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                if (!File.Exists(fbxPath) || !File.Exists(fbxPath + ".meta"))
                {
                    missingFbx.Add(spec.Id + " -> " + spec.ResourcePath + ".fbx");
                }
                else
                {
                    long len = new FileInfo(fbxPath).Length;
                    if (len >= MaxFbxBytes)
                        oversizedFbx.Add($"{spec.Id} ({len} bytes)");
                }
            }

            Assert.IsFalse(VaelMoraPhase2DriveAssetCatalog.IsKnownId(""));
            Assert.IsFalse(VaelMoraPhase2DriveAssetCatalog.TryGet("nonexistent_vm_asset", out _));
            Assert.AreEqual(string.Empty, VaelMoraPhase2DriveAssetCatalog.GetResourcePath(""));

            foreach (VaelMoraDriveAssetCategory cat in Enum.GetValues(typeof(VaelMoraDriveAssetCategory)))
            {
                var bucket = VaelMoraPhase2DriveAssetCatalog.GetByCategory(cat);
                Assert.IsNotEmpty(bucket, $"Category '{cat}' has no assets.");
                Assert.IsTrue(bucket.All(x => x.Category == cat));
            }

            Assert.IsEmpty(missingFbx, "Missing Phase 2 FBX/.meta files:\n" + string.Join("\n", missingFbx));
            Assert.IsEmpty(oversizedFbx, "Oversized Phase 2 FBX files (>= 2.5 MB):\n" + string.Join("\n", oversizedFbx));
        }

        [Test]
        public void TerrainSculptRules_PreservesAllElevationInvariants()
        {
            // SerpentAltar == 0 +/- 0.02
            float altarY = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(
                VaelMoraLayout.SerpentAltar.X, VaelMoraLayout.SerpentAltar.Z);
            Assert.AreEqual(0f, altarY, 0.02f, $"SerpentAltar elevation drift: {altarY}");

            // SerpentBodyBase == 0 +/- 0.02
            float bodyBaseY = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(
                VaelMoraLayout.SerpentBodyBase.X, VaelMoraLayout.SerpentBodyBase.Z);
            Assert.AreEqual(0f, bodyBaseY, 0.02f, $"SerpentBodyBase elevation drift: {bodyBaseY}");

            // GateIsland <= 0.25 across center and inner rings
            var center = VaelMoraLayout.Center;
            for (int deg = 0; deg < 360; deg += 30)
            {
                double rad = deg * Math.PI / 180.0;
                foreach (float r in new[] { 0f, 6f, 12f, 18f, VaelMoraLayout.GateIslandRadius })
                {
                    float gx = center.X + (float)Math.Cos(rad) * r;
                    float gz = center.Z + (float)Math.Sin(rad) * r;
                    float gy = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(gx, gz);
                    Assert.IsTrue(IsFinite(gy));
                    Assert.LessOrEqual(gy, 0.25f, $"GateIsland height > 0.25m at r={r}, deg={deg}: {gy}");
                }
            }

            // ClearingChasm == -40
            foreach (float z in new[] { 150f, 300f, 516f, 700f, 880f })
            {
                var p = new VmVec2(200f, z);
                Assert.IsTrue(VaelMoraLayout.ClearingChasm.Contains(p));
                float cy = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(p.X, p.Z);
                Assert.AreEqual(-40f, cy, 1e-4f, $"ClearingChasm height != -40m at ({p.X},{p.Z}): {cy}");
            }

            // GiantTreeArena == 0.38 for r < 19
            var tree = VaelMoraLayout.GiantTreeArena;
            for (int deg = 0; deg < 360; deg += 30)
            {
                double rad = deg * Math.PI / 180.0;
                foreach (float r in new[] { 0f, 5f, 10f, 15f, 18.9f })
                {
                    float tx = tree.X + (float)Math.Cos(rad) * r;
                    float tz = tree.Z + (float)Math.Sin(rad) * r;
                    var tp = new VmVec2(tx, tz);
                    if (VaelMoraLayout.IsAcidWater(tp, false) || VaelMoraLayout.ClearingChasm.Contains(tp))
                        continue;
                    float ty = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(tx, tz);
                    Assert.AreEqual(0.38f, ty, 1e-4f, $"GiantTreeArena height != 0.38m at r={r}, deg={deg}: {ty}");
                }
            }

            // IsAcidWater (off bridge) == -1.6
            var acidSamples = new[]
            {
                new VmVec2(540f, 540f),
                new VmVec2(VaelMoraLayout.AbyssLagoonCenter.X, VaelMoraLayout.AbyssLagoonCenter.Z),
                VaelMoraLayout.AbyssDivePoint,
                new VmVec2(300f, 300f),
                new VmVec2(700f, 700f),
            };
            foreach (var ap in acidSamples)
            {
                Assert.IsTrue(VaelMoraLayout.IsAcidWater(ap, false), $"Expected acid water at {ap}");
                Assert.IsFalse(VaelMoraLayout.IsOnBridge(ap, false), $"Sample should not be on a bridge: {ap}");
                float ay = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(ap.X, ap.Z);
                Assert.AreEqual(-1.6f, ay, 1e-4f, $"Acid water floor != -1.6m at {ap}: {ay}");
            }

            // Non-finite input guard
            Assert.AreEqual(0f, VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(float.NaN, 100f));
            Assert.AreEqual(0f, VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(100f, float.PositiveInfinity));
        }

        [Test]
        public void TerrainSculptRules_All10Habitats_AreFiniteDeterministic_AndSplatWeightsSumToOne()
        {
            var habitats = VaelMoraLayout.GetPlanetaryHabitats();
            Assert.AreEqual(10, habitats.Count, $"Expected 10 Vael-Mora habitats, found {habitats.Count}.");

            float[] maxSoil = new float[VaelMoraTerrainSculptRules.SurfaceSoilLayerCount];
            var soilDominants = new HashSet<int>();

            foreach (var hab in habitats)
            {
                Assert.IsNotNull(hab);
                float[] ox = { 0f, hab.RadiusX * 0.4f, -hab.RadiusX * 0.4f, 0f, 0f };
                float[] oz = { 0f, 0f, 0f, hab.RadiusZ * 0.4f, -hab.RadiusZ * 0.4f };
                float[] slopes = { 0.05f, 0.15f, 0.35f, 0.55f, 0.12f };

                for (int i = 0; i < ox.Length; i++)
                {
                    float x = hab.CenterX + ox[i];
                    float z = hab.CenterZ + oz[i];
                    float h1 = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(x, z);
                    float h2 = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(x, z);
                    Assert.IsTrue(IsFinite(h1), $"Non-finite height in habitat '{hab.Id}' at ({x},{z}).");
                    Assert.AreEqual(h1, h2, $"Non-deterministic height in habitat '{hab.Id}' at ({x},{z}).");

                    VaelMoraTerrainSculptRules.ComputeVaelMoraSoilWeights(
                        x, z, h1, slopes[i],
                        out float wMoss, out float wSand, out float wStone,
                        out float wBasalt, out float wAcidMud, out float wCrystalLeaf);

                    float[] w = { wMoss, wSand, wStone, wBasalt, wAcidMud, wCrystalLeaf };
                    float sum = 0f;
                    int best = 0;
                    for (int k = 0; k < w.Length; k++)
                    {
                        Assert.IsTrue(IsFinite(w[k]), $"Non-finite soil weight layer {k} in '{hab.Id}'.");
                        Assert.GreaterOrEqual(w[k], 0f, $"Negative soil weight layer {k} in '{hab.Id}'.");
                        sum += w[k];
                        if (w[k] > maxSoil[k]) maxSoil[k] = w[k];
                        if (w[k] > w[best]) best = k;
                    }
                    soilDominants.Add(best);
                    Assert.AreEqual(1.0f, sum, 1e-4f, $"6-layer soil weight sum != 1.0 in '{hab.Id}' at ({x},{z}): {sum:F6}");
                }
            }

            for (int k = 0; k < 6; k++)
                Assert.Greater(maxSoil[k], 0.05f, $"Soil layer {k} never reached meaningful activation (max={maxSoil[k]:F4}).");
            Assert.GreaterOrEqual(soilDominants.Count, 4, $"Expected >= 4 dominant soil layers across 10 habitats, got {soilDominants.Count}.");

            // 4-layer abyss rock weights sum to 1.0 +/- 1e-4 across the full labyrinth depth span
            float[] maxAbyss = new float[VaelMoraTerrainSculptRules.AbyssRockLayerCount];
            int abyssSamples = 0;
            for (int col = 0; col < VaelMoraAbyssLabyrinth.Width; col += 6)
            {
                for (int row = 0; row < VaelMoraAbyssLabyrinth.Height; row += 4)
                {
                    VaelMoraAbyssLabyrinth.CellCenter(col, row, out float x, out float y);
                    VaelMoraTerrainSculptRules.ComputeAbyssRockWeights(
                        x, y, 0f,
                        out float wStone, out float wCoral, out float wSediment, out float wBioAlgae);
                    float[] w = { wStone, wCoral, wSediment, wBioAlgae };
                    float sum = 0f;
                    for (int k = 0; k < w.Length; k++)
                    {
                        Assert.IsTrue(IsFinite(w[k]), $"Non-finite abyss weight layer {k} at ({col},{row}).");
                        Assert.GreaterOrEqual(w[k], 0f, $"Negative abyss weight layer {k} at ({col},{row}).");
                        sum += w[k];
                        if (w[k] > maxAbyss[k]) maxAbyss[k] = w[k];
                    }
                    Assert.AreEqual(1.0f, sum, 1e-4f, $"4-layer abyss weight sum != 1.0 at ({col},{row}): {sum:F6}");
                    abyssSamples++;
                }
            }
            Assert.Greater(abyssSamples, 20);
            for (int k = 0; k < 4; k++)
                Assert.Greater(maxAbyss[k], 0.05f, $"Abyss layer {k} never reached meaningful activation (max={maxAbyss[k]:F4}).");
        }

        [Test]
        public void MapPlan_Has12Chunks_8Anchors_RootTrail508_NoSwCornerBug_AndIsDeterministic()
        {
            Assert.AreEqual(12, VaelMoraMapPlan.Chunks.Length, $"Expected 12 chunks, found {VaelMoraMapPlan.Chunks.Length}.");
            Assert.IsNotNull(VaelMoraMapPlan.GetChunk("atol"), "Missing chunk 'atol'.");
            Assert.IsNotNull(VaelMoraMapPlan.GetChunk("fiorde"), "Missing chunk 'fiorde'.");
            Assert.IsNotNull(VaelMoraMapPlan.GetChunk("delta"), "Missing chunk 'delta'.");

            Assert.AreEqual(8, VaelMoraMapPlan.Anchors.Length, $"Expected 8 anchors, found {VaelMoraMapPlan.Anchors.Length}.");
            Assert.AreEqual(508f, VaelMoraMapPlan.RootTrailCorridorZ, 1e-4f, "RootTrailCorridorZ must be 508f.");

            var a = VaelMoraMapPlan.Build();
            var b = VaelMoraMapPlan.Build();
            Assert.AreEqual(a.Count, b.Count, "VaelMoraMapPlan.Build() count mismatch.");
            Assert.Greater(a.Count, 200, "Expected rich set dressing plan (>200 placements).");

            var countsByChunk = new Dictionary<string, int>(StringComparer.Ordinal);
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;

            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Piece, b[i].Piece, $"Piece mismatch at index {i}");
                Assert.AreEqual(a[i].Chunk, b[i].Chunk, $"Chunk mismatch at index {i}");
                Assert.AreEqual(a[i].Pos.X, b[i].Pos.X, 1e-4f, $"Pos.X mismatch at index {i}");
                Assert.AreEqual(a[i].Pos.Z, b[i].Pos.Z, 1e-4f, $"Pos.Z mismatch at index {i}");
                Assert.AreEqual(a[i].Y, b[i].Y, 1e-4f, $"Y mismatch at index {i}");
                Assert.AreEqual(a[i].Yaw, b[i].Yaw, 1e-4f, $"Yaw mismatch at index {i}");
                Assert.AreEqual(a[i].ScaleX, b[i].ScaleX, 1e-4f, $"ScaleX mismatch at index {i}");
                Assert.AreEqual(a[i].ScaleY, b[i].ScaleY, 1e-4f, $"ScaleY mismatch at index {i}");
                Assert.AreEqual(a[i].ScaleZ, b[i].ScaleZ, 1e-4f, $"ScaleZ mismatch at index {i}");
                Assert.AreEqual(a[i].Collider, b[i].Collider, $"Collider mismatch at index {i}");
                Assert.AreEqual(a[i].Layer, b[i].Layer, $"Layer mismatch at index {i}");

                var chunk = VaelMoraMapPlan.GetChunk(a[i].Chunk);
                Assert.IsNotNull(chunk, $"Unknown chunk '{a[i].Chunk}'.");
                Assert.LessOrEqual(
                    VmVec2.Distance(a[i].Pos, chunk.Center),
                    chunk.Radius + 6f,
                    $"Placement '{a[i].Piece}' escaped chunk '{a[i].Chunk}' at {a[i].Pos} (old SW-only corner bug guard).");

                countsByChunk.TryGetValue(a[i].Chunk, out int c);
                countsByChunk[a[i].Chunk] = c + 1;

                if (a[i].Pos.X < minX) minX = a[i].Pos.X;
                if (a[i].Pos.X > maxX) maxX = a[i].Pos.X;
                if (a[i].Pos.Z < minZ) minZ = a[i].Pos.Z;
                if (a[i].Pos.Z > maxZ) maxZ = a[i].Pos.Z;
            }

            // Every chunk must be populated and non-atol chunks must never collapse into the legacy SW-only corner
            foreach (var chunk in VaelMoraMapPlan.Chunks)
            {
                Assert.IsTrue(countsByChunk.TryGetValue(chunk.Id, out int cnt) && cnt > 0,
                    $"Chunk '{chunk.Id}' has zero placements.");
            }

            // Verify zero non-SW placements fell into the legacy SW-only corner (x < 350 && z < 350)
            foreach (var p in a)
            {
                if (p.Chunk == "atol") continue;
                Assert.IsFalse(p.Pos.X < 350f && p.Pos.Z < 350f,
                    $"Legacy SW-only corner placement detected in chunk '{p.Chunk}': {p.Piece} at {p.Pos}.");
            }

            // Full 1000x1000m world span
            Assert.Greater(maxX - minX, 750f, $"World X span too small: {minX:F1}..{maxX:F1}");
            Assert.Greater(maxZ - minZ, 750f, $"World Z span too small: {minZ:F1}..{maxZ:F1}");
        }
    }
}
