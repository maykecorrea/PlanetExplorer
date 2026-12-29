using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode tests covering Khar-Dun Phase 1 navigation, crowd steering,
    /// non-zero grid origins, oasis dry-tile anchor math, mini-boss hit radii, and >64-body pinning.
    /// </summary>
    public sealed class KharDunPhase1CollisionAndSteeringTests
    {
        private const float Tile = 1.6f;

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static WalkGridNavGraph BuildAsciiGrid(float originX, float originZ, params string[] rows)
        {
            int h = rows.Length;
            int w = rows[0].Length;
            return new WalkGridNavGraph(
                w,
                h,
                Tile,
                0.45f,
                (x, y) => x >= 0 && y >= 0 && x < w && y < h && rows[y][x] == '1',
                (x, y) => 0,
                originX,
                originZ);
        }

        [Test]
        public void FindNearestWalkableWorld_RespectsNonZeroGridOrigin()
        {
            // Synthetic negative offset grid
            var neg = BuildAsciiGrid(
                -192f, -24f,
                "11111",
                "10001",
                "10001",
                "11111");

            float negWalkX = neg.CellCenterX(0);
            float negWalkZ = neg.CellCenterZ(0);
            Assert.IsTrue(EnemyCrowdSteering.FindNearestWalkableWorld(neg, negWalkX, negWalkZ, 4, out float outX, out float outZ));
            Assert.AreEqual(negWalkX, outX, 1e-4f, "Walkable point on negative-origin grid should stay unchanged.");
            Assert.AreEqual(negWalkZ, outZ, 1e-4f, "Walkable point on negative-origin grid should stay unchanged.");

            float negBlockedX = neg.CellCenterX(2);
            float negBlockedZ = neg.CellCenterZ(1);
            Assert.IsTrue(neg.WorldToCell(negBlockedX, negBlockedZ, out int nbx, out int nby) && !neg.IsWalkable(nbx, nby));
            Assert.IsTrue(EnemyCrowdSteering.FindNearestWalkableWorld(neg, negBlockedX, negBlockedZ, 4, out float snapNegX, out float snapNegZ));
            Assert.IsTrue(neg.WorldToCell(snapNegX, snapNegZ, out int snx, out int sny) && neg.IsWalkable(snx, sny),
                "Blocked point on negative-origin grid must snap to a walkable cell.");
            Assert.LessOrEqual(Math.Max(Math.Abs(snx - nbx), Math.Abs(sny - nby)), 1,
                "Nearest walkable ring around (2,1) should be distance 1.");

            // Synthetic positive offset grid
            var pos = BuildAsciiGrid(
                250f, 140f,
                "11111",
                "10001",
                "11111");
            float posBlockedX = pos.CellCenterX(2);
            float posBlockedZ = pos.CellCenterZ(1);
            Assert.IsTrue(EnemyCrowdSteering.FindNearestWalkableWorld(pos, posBlockedX, posBlockedZ, 4, out float snapPosX, out float snapPosZ));
            Assert.IsTrue(pos.WorldToCell(snapPosX, snapPosZ, out int spx, out int spy) && pos.IsWalkable(spx, spy),
                "Blocked point on positive-origin grid must snap to a walkable cell.");
            Assert.Greater(snapPosX, 250f);
            Assert.Greater(snapPosZ, 140f);

            // Real Khar-Dun Cenario C grid with WorldOriginX = -192, WorldOriginZ = -24
            var gridC = KharDunCenarioCGridData.Build();
            Assert.AreEqual(-192f, KharDunCenarioCGridData.WorldOriginX, 1e-4f);
            Assert.AreEqual(-24f, KharDunCenarioCGridData.WorldOriginZ, 1e-4f);
            var navC = new WalkGridNavGraph(
                KharDunCenarioCGridData.Width,
                KharDunCenarioCGridData.Height,
                KharDunCenarioCGridData.TileSizeMeters,
                KharDunCenarioCGridData.HeightStepMeters,
                (x, y) => gridC.Walkable[x, y],
                (x, y) => gridC.ElevationSteps[x, y],
                KharDunCenarioCGridData.WorldOriginX,
                KharDunCenarioCGridData.WorldOriginZ);

            // Negative X walkable cell inside BossArena
            Assert.IsTrue(gridC.Walkable[12, 36]);
            float bossWalkX = navC.CellCenterX(12);
            float bossWalkZ = navC.CellCenterZ(36);
            Assert.Less(bossWalkX, 0f);
            Assert.IsTrue(EnemyCrowdSteering.FindNearestWalkableWorld(navC, bossWalkX, bossWalkZ, 4, out float bwOutX, out float bwOutZ));
            Assert.AreEqual(bossWalkX, bwOutX, 1e-4f);
            Assert.AreEqual(bossWalkZ, bwOutZ, 1e-4f);

            // Negative X blocked CavernRock cell (20, 30) between BossArena (19,30) and MiniBossArena (21,30)
            Assert.IsFalse(gridC.Walkable[20, 30]);
            float gateWallX = navC.CellCenterX(20);
            float gateWallZ = navC.CellCenterZ(30);
            Assert.Less(gateWallX, 0f);
            Assert.IsTrue(EnemyCrowdSteering.FindNearestWalkableWorld(navC, gateWallX, gateWallZ, 4, out float gwOutX, out float gwOutZ));
            Assert.IsTrue(navC.WorldToCell(gwOutX, gwOutZ, out int gwx, out int gwy) && navC.IsWalkable(gwx, gwy),
                "Cenario C blocked cell at negative X must snap to an adjacent walkable cell.");
            Assert.LessOrEqual(Math.Max(Math.Abs(gwx - 20), Math.Abs(gwy - 30)), 1);

            // Negative X AND negative Z blocked border cell (95, 72) near south ChestPocket (95, 70)
            Assert.IsFalse(gridC.Walkable[95, 72]);
            float southWallX = navC.CellCenterX(95);
            float southWallZ = navC.CellCenterZ(72);
            Assert.Less(southWallX, 0f);
            Assert.Less(southWallZ, 0f);
            Assert.IsTrue(EnemyCrowdSteering.FindNearestWalkableWorld(navC, southWallX, southWallZ, 5, out float swOutX, out float swOutZ));
            Assert.IsTrue(navC.WorldToCell(swOutX, swOutZ, out int swx, out int swy) && navC.IsWalkable(swx, swy),
                "Cenario C blocked cell at negative X and negative Z must snap to walkable ChestPocket.");

            // Fully blocked grid returns false
            var solid = BuildAsciiGrid(-64f, -32f, "000", "000", "000");
            Assert.IsFalse(EnemyCrowdSteering.FindNearestWalkableWorld(solid, solid.CellCenterX(1), solid.CellCenterZ(1), 5, out _, out _));
        }

        [Test]
        public void TryMoveOnGrid_BlockedOriginOnlyStepsTowardCloserWalkableCell()
        {
            float[] originXs = { 0f, -192f };
            float[] originZs = { 0f, -24f };

            for (int oi = 0; oi < originXs.Length; oi++)
            {
                float ox = originXs[oi];
                float oz = originZs[oi];

                // Single walkable cell at (0, 2); all other cells blocked
                var single = BuildAsciiGrid(
                    ox, oz,
                    "00000",
                    "00000",
                    "10000",
                    "00000",
                    "00000");

                float bx = single.CellCenterX(1);
                float bz = single.CellCenterZ(2);
                float wx = single.CellCenterX(0);
                float wz = single.CellCenterZ(2);
                float d0 = (bx - wx) * (bx - wx) + (bz - wz) * (bz - wz);

                // Moving deeper into blocked cells must be rejected
                Assert.IsFalse(
                    EnemyCrowdSteering.TryMoveOnGrid(single, bx, bz, 0.35f, 0f, out float deeperX, out float deeperZ),
                    "Blocked origin must reject steps deeper into blocked cells.");
                Assert.AreEqual(bx, deeperX, 1e-5f);
                Assert.AreEqual(bz, deeperZ, 1e-5f);

                // Moving sideways away from the sole walkable cell must be rejected
                Assert.IsFalse(
                    EnemyCrowdSteering.TryMoveOnGrid(single, bx, bz, 0f, 0.35f, out float sideX, out float sideZ),
                    "Blocked origin must reject sideways steps that increase distance to the nearest walkable cell.");
                Assert.AreEqual(bx, sideX, 1e-5f);
                Assert.AreEqual(bz, sideZ, 1e-5f);

                // Small step toward the walkable cell is allowed and strictly reduces distance
                Assert.IsTrue(
                    EnemyCrowdSteering.TryMoveOnGrid(single, bx, bz, -0.35f, 0f, out float towardX, out float towardZ),
                    "Blocked origin must allow small escape steps closer to the nearest walkable cell.");
                float d1 = (towardX - wx) * (towardX - wx) + (towardZ - wz) * (towardZ - wz);
                Assert.Less(d1, d0 - 1e-4f);

                // Full step into the walkable cell succeeds
                Assert.IsTrue(
                    EnemyCrowdSteering.TryMoveOnGrid(single, bx, bz, -Tile, 0f, out float escapeX, out float escapeZ),
                    "Blocked origin must allow escaping directly into a walkable cell.");
                Assert.IsTrue(single.WorldToCell(escapeX, escapeZ, out int ex, out int ey) && single.IsWalkable(ex, ey));

                // Multi-row wall: stepping deeper or parallel at equidistant cell must fail
                var wall = BuildAsciiGrid(
                    ox, oz,
                    "1000",
                    "1000",
                    "1000");
                float wbx = wall.CellCenterX(2);
                float wbz = wall.CellCenterZ(1);
                Assert.IsFalse(EnemyCrowdSteering.TryMoveOnGrid(wall, wbx, wbz, 0.35f, 0f, out float wdX, out float wdZ));
                Assert.AreEqual(wbx, wdX, 1e-5f);
                Assert.AreEqual(wbz, wdZ, 1e-5f);

                Assert.IsFalse(EnemyCrowdSteering.TryMoveOnGrid(wall, wbx, wbz, 0f, 0.35f, out float wpX, out float wpZ));
                Assert.AreEqual(wbx, wpX, 1e-5f);
                Assert.AreEqual(wbz, wpZ, 1e-5f);

                // All-blocked grid never accepts any step
                var allBlocked = BuildAsciiGrid(
                    ox, oz,
                    "00000",
                    "00000",
                    "00000");
                float abx = allBlocked.CellCenterX(2);
                float abz = allBlocked.CellCenterZ(1);
                Assert.IsFalse(EnemyCrowdSteering.TryMoveOnGrid(allBlocked, abx, abz, 0.5f, 0f, out float abnx, out float abnz));
                Assert.AreEqual(abx, abnx, 1e-5f);
                Assert.AreEqual(abz, abnz, 1e-5f);

                // Walkable cell beyond search radius (5 cells): must not wander blindly
                var distant = BuildAsciiGrid(
                    ox, oz,
                    "00000000000",
                    "00000000000",
                    "10000000000",
                    "00000000000",
                    "00000000000");
                float farX = distant.CellCenterX(8);
                float farZ = distant.CellCenterZ(2);
                Assert.IsFalse(EnemyCrowdSteering.TryMoveOnGrid(distant, farX, farZ, -0.5f, 0f, out float fOutX, out float fOutZ),
                    "Blocked origin with no walkable cell in search radius must reject steps.");
                Assert.AreEqual(farX, fOutX, 1e-5f);
                Assert.AreEqual(farZ, fOutZ, 1e-5f);
            }
        }

        [Test]
        public void KharDunPhase1_AllStrategicMiniBossesHavePositiveHitRadiusAboveDefault()
        {
            StrategicMiniBossCatalog.EnsureInitialized();

            var corePlacements = StrategicMiniBossCatalog.AllPlacements;
            Assert.IsNotNull(corePlacements);
            Assert.AreEqual(4, corePlacements.Count, "Expected 4 Drive strategic mini-boss placements.");

            var allPlacements = StrategicMiniBossCatalog.AllCenarioAMiniBosses;
            Assert.IsNotNull(allPlacements);
            Assert.AreEqual(5, allPlacements.Count, "Expected 5 total Cenario A strategic mini-bosses including Quarry Hydra.");

            Assert.IsNotNull(StrategicMiniBossCatalog.QuarryHydraPlacement);

            for (int i = 0; i < allPlacements.Count; i++)
            {
                var p = allPlacements[i];
                Assert.IsNotNull(p, $"Placement {i} must not be null.");
                Assert.IsNotNull(p.Species, $"Placement '{p.SpeciesId}' must have Species metadata.");
                Assert.IsTrue(IsFinite(p.Species.HitRadiusMeters), $"HitRadiusMeters not finite for '{p.SpeciesId}'.");
                Assert.Greater(p.Species.HitRadiusMeters, 1.0f,
                    $"Mini-boss '{p.SpeciesId}' HitRadiusMeters ({p.Species.HitRadiusMeters:F2}m) must exceed 1.0m (above 0.7m default).");
                Assert.IsTrue(IsFinite(p.Species.SeparationRadiusMeters), $"SeparationRadiusMeters not finite for '{p.SpeciesId}'.");
                Assert.GreaterOrEqual(p.Species.SeparationRadiusMeters, p.Species.HitRadiusMeters,
                    $"Mini-boss '{p.SpeciesId}' SeparationRadiusMeters must be >= HitRadiusMeters.");
                Assert.IsTrue(IsFinite(p.Species.ScaleMeters) && p.Species.ScaleMeters > 0f,
                    $"Mini-boss '{p.SpeciesId}' ScaleMeters must be positive and finite.");

                var lookup = StrategicMiniBossCatalog.GetBySpeciesId(p.SpeciesId);
                Assert.IsNotNull(lookup);
                Assert.AreEqual(p.Species.HitRadiusMeters, lookup.Species.HitRadiusMeters, 1e-5f);
            }
        }

        [Test]
        public void KharDunCenarioA_OasisCrackAnchorDryTileCheck()
        {
            var gridA = KharDunCenarioAGridData.Build();

            Assert.IsTrue(gridA.Walkable[24, 7], "Oasis center (24,7) should be walkable.");
            Assert.IsTrue(gridA.WaterTiles[24, 7], "Oasis center (24,7) should be shallow water.");
            Assert.AreEqual(KharDunBiomeZone.Oasis, gridA.Biomes[24, 7]);

            Assert.IsTrue(gridA.Walkable[26, 7], "Oasis tile (26,7) should be walkable.");
            Assert.IsTrue(gridA.WaterTiles[26, 7], "Oasis tile (26,7) should be water (d2 = 4 <= 8.5).");
            Assert.AreEqual(KharDunBiomeZone.Oasis, gridA.Biomes[26, 7]);

            Assert.IsTrue(gridA.Walkable[28, 7], "Oasis dry shore tile (28,7) should be walkable.");
            Assert.IsFalse(gridA.WaterTiles[28, 7], "Oasis shore tile (28,7) should be dry (d2 = 16 > 8.5).");
            Assert.AreEqual(KharDunBiomeZone.Oasis, gridA.Biomes[28, 7]);

            var navA = new WalkGridNavGraph(
                KharDunCenarioAGridData.Width,
                KharDunCenarioAGridData.Height,
                KharDunCenarioAGridData.TileSizeMeters,
                KharDunCenarioAGridData.HeightStepMeters,
                (x, y) => gridA.Walkable[x, y],
                (x, y) => gridA.ElevationSteps[x, y]);

            Assert.IsTrue(navA.WorldToCell(KharDunCenarioAGridData.GridToWorldX(26), KharDunCenarioAGridData.GridToWorldZ(7), out int wx, out int wy));
            Assert.AreEqual(26, wx);
            Assert.AreEqual(7, wy);
            Assert.IsTrue(navA.WorldToCell(KharDunCenarioAGridData.GridToWorldX(28), KharDunCenarioAGridData.GridToWorldZ(7), out int dx, out int dy));
            Assert.AreEqual(28, dx);
            Assert.AreEqual(7, dy);
            Assert.IsTrue(navA.CanStep(26, 7, 27, 7) && navA.CanStep(27, 7, 28, 7),
                "Path from oasis water tile (26,7) to dry anchor tile (28,7) must be step-walkable.");
        }

        [Test]
        public void KharDunCenarioB_AbyssSnapAndCrystalBridgeWalkability()
        {
            var gridB = KharDunCenarioBGridData.Build();
            Assert.AreEqual(KharDunCenarioBTileKind.CrystalBridge, gridB.Kinds[30, 15]);
            Assert.AreEqual(KharDunCenarioBTileKind.AbyssPrecipice, gridB.Kinds[30, 12]);

            var navBefore = new WalkGridNavGraph(
                KharDunCenarioBGridData.Width,
                KharDunCenarioBGridData.Height,
                KharDunCenarioBGridData.TileSizeMeters,
                KharDunCenarioBGridData.HeightStepMeters,
                (x, y) => gridB.IsWalkable(x, y, bridgeMaterialized: false),
                (x, y) => gridB.ElevationSteps[x, y]);

            var navAfter = new WalkGridNavGraph(
                KharDunCenarioBGridData.Width,
                KharDunCenarioBGridData.Height,
                KharDunCenarioBGridData.TileSizeMeters,
                KharDunCenarioBGridData.HeightStepMeters,
                (x, y) => gridB.IsWalkable(x, y, bridgeMaterialized: true),
                (x, y) => gridB.ElevationSteps[x, y]);

            Assert.IsFalse(navBefore.IsWalkable(30, 15), "Crystal bridge must be blocked before puzzle completion.");
            Assert.IsTrue(navAfter.IsWalkable(30, 15), "Crystal bridge must become walkable once materialized.");

            float abyssX = navBefore.CellCenterX(30);
            float abyssZ = navBefore.CellCenterZ(12);
            Assert.IsFalse(navBefore.IsWalkable(30, 12));
            Assert.IsFalse(navAfter.IsWalkable(30, 12));
            Assert.IsTrue(EnemyCrowdSteering.FindNearestWalkableWorld(navBefore, abyssX, abyssZ, 5, out float sbx, out float sbz));
            Assert.IsTrue(navBefore.WorldToCell(sbx, sbz, out int sbgx, out int sbgy) && navBefore.IsWalkable(sbgx, sbgy));
            Assert.IsTrue(EnemyCrowdSteering.FindNearestWalkableWorld(navAfter, abyssX, abyssZ, 5, out float sax, out float saz));
            Assert.IsTrue(navAfter.WorldToCell(sax, saz, out int sagx, out int sagy) && navAfter.IsWalkable(sagx, sagy));
        }

        [Test]
        public void CharacterBodyConflictRules_HandleMoreThan64BodiesWithoutSkippingPinning()
        {
            const int count = 80;
            var bodies = new List<SolidBodyCircle>(count);
            for (int i = 0; i < count; i++)
            {
                // Spread first 64 cleanly apart (zero overlap) and keep upper indices separated by cluster
                bodies.Add(new SolidBodyCircle(i * 3.0f, 0f, 0.44f, movable: true, weight: 1.0f));
            }

            // Cluster 1 past index 64: pinned body 70 vs movable body 71
            bodies[70] = new SolidBodyCircle(500f, 0f, CharacterBodyConflictRules.NpcBodyRadius, movable: false, weight: 0f);
            bodies[71] = new SolidBodyCircle(500.12f, 0f, CharacterBodyConflictRules.HeroBodyRadius, movable: true, weight: 1.0f);

            // Cluster 2 past index 64: two movable actors 75 & 76 (simulates pass-2 pin transfer on 75)
            bodies[75] = new SolidBodyCircle(520f, 0f, CharacterBodyConflictRules.HeroBodyRadius, movable: true, weight: 1.0f);
            bodies[76] = new SolidBodyCircle(520.15f, 0f, CharacterBodyConflictRules.CompanionBodyRadius, movable: true, weight: 1.0f);

            // Cluster 3 at end of array (78 & 79): pinned body 79 vs movable body 78
            bodies[78] = new SolidBodyCircle(540.10f, 0f, CharacterBodyConflictRules.HeroBodyRadius, movable: true, weight: 1.0f);
            bodies[79] = new SolidBodyCircle(540f, 0f, CharacterBodyConflictRules.ArmoredCompanionBodyRadius, movable: false, weight: 0f);

            var dx = new float[count];
            var dz = new float[count];

            Assert.IsTrue(CharacterBodyConflictRules.ComputeMutualSeparationPass(bodies, dx, dz, maxPushPerActor: 1.5f, iterations: 4));

            for (int i = 0; i < count; i++)
            {
                Assert.IsTrue(IsFinite(dx[i]) && IsFinite(dz[i]), $"Non-finite separation delta at index {i}.");
            }
            for (int i = 0; i < 64; i++)
            {
                Assert.AreEqual(0f, dx[i], 1e-6f);
                Assert.AreEqual(0f, dz[i], 1e-6f);
            }

            // Pinned bodies past index 64 must not move, and their movable neighbors clear full radius
            Assert.AreEqual(0f, dx[70], 1e-6f, "Pinned body at index 70 must not move.");
            Assert.AreEqual(0f, dz[70], 1e-6f, "Pinned body at index 70 must not move.");
            float sep70_71 = Distance(bodies[70], dx[70], dz[70], bodies[71], dx[71], dz[71]);
            Assert.GreaterOrEqual(sep70_71, bodies[70].Radius + bodies[71].Radius - 1e-3f);

            Assert.AreEqual(0f, dx[79], 1e-6f, "Pinned body at index 79 must not move.");
            Assert.AreEqual(0f, dz[79], 1e-6f, "Pinned body at index 79 must not move.");
            float sep78_79 = Distance(bodies[78], dx[78], dz[78], bodies[79], dx[79], dz[79]);
            Assert.GreaterOrEqual(sep78_79, bodies[78].Radius + bodies[79].Radius - 1e-3f);

            // Both movable actors 75 & 76 separate cleanly on pass 1
            float sep75_76_pass1 = Distance(bodies[75], dx[75], dz[75], bodies[76], dx[76], dz[76]);
            Assert.GreaterOrEqual(sep75_76_pass1, bodies[75].Radius + bodies[76].Radius - 1e-3f);

            // Pass 2 simulation: actor 75 becomes pinned against a wall; 100% separation transfers to actor 76
            bodies[75] = new SolidBodyCircle(bodies[75].X, bodies[75].Z, bodies[75].Radius, movable: false, weight: 0f);
            Assert.IsTrue(CharacterBodyConflictRules.ComputeMutualSeparationPass(bodies, dx, dz, maxPushPerActor: 1.5f, iterations: 4));
            Assert.AreEqual(0f, dx[75], 1e-6f, "Newly pinned body at index 75 must stay stationary in pass 2.");
            Assert.AreEqual(0f, dz[75], 1e-6f, "Newly pinned body at index 75 must stay stationary in pass 2.");
            float sep75_76_pass2 = Distance(bodies[75], dx[75], dz[75], bodies[76], dx[76], dz[76]);
            Assert.GreaterOrEqual(sep75_76_pass2, bodies[75].Radius + bodies[76].Radius - 1e-3f,
                "100% of separation must transfer to movable actor 76 when actor 75 is pinned.");
        }

        private static float Distance(SolidBodyCircle a, float adx, float adz, SolidBodyCircle b, float bdx, float bdz)
        {
            float dx = (a.X + adx) - (b.X + bdx);
            float dz = (a.Z + adz) - (b.Z + bdz);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
