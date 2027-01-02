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
    /// non-zero grid origins, oasis dry-tile anchor math, mini-boss hit radii, >64-body pinning,
    /// swept segment anti-tunneling, altar alcove escape, and NaN/Infinity body isolation.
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

        [Test]
        public void CharacterBodyConflictRules_SegmentPenetratesBody_BlocksTunnelingAndAllowsExit()
        {
            var obstacle = new SolidBodyCircle(0f, 0f, CharacterBodyConflictRules.DefaultEnemyBodyRadius, movable: false, weight: 0f);
            float moverRadius = CharacterBodyConflictRules.HeroBodyRadius;
            // Combined radius = 0.44 + 0.45 + 0.004 = 0.894m

            // Fast step / dash straight across the 0.45m obstacle must be blocked even though both endpoints are far outside.
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-3.0f, 0f, 3.0f, 0f, obstacle, moverRadius),
                "Straight fast segment across a 0.45m obstacle must be flagged as penetrating to prevent tunneling.");
            Assert.IsFalse(
                CharacterBodyConflictRules.StepPenetratesBody(-3.0f, 0f, 3.0f, 0f, obstacle.X, obstacle.Z, moverRadius + obstacle.Radius),
                "Endpoint-only check misses fast tunneling, proving swept segment validation is required.");

            // Diagonal and grazing chords inside combined radius must be blocked.
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-2.0f, -2.0f, 2.0f, 2.0f, obstacle, moverRadius),
                "Diagonal fast segment through obstacle must be blocked.");
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-3.0f, 0.70f, 3.0f, 0.70f, obstacle, moverRadius),
                "Grazing chord passing inside combined radius (0.70m < 0.894m) must be blocked.");

            // Clear chord passing outside combined radius and safe approach outside radius must pass.
            Assert.IsFalse(
                CharacterBodyConflictRules.SegmentPenetratesBody(-3.0f, 0.95f, 3.0f, 0.95f, obstacle, moverRadius),
                "Chord staying outside combined radius (0.95m >= 0.894m) must be allowed.");
            Assert.IsFalse(
                CharacterBodyConflictRules.SegmentPenetratesBody(-3.0f, 0f, -1.5f, 0f, obstacle, moverRadius),
                "Approach stopping outside combined radius must be allowed.");

            // Already overlapping: moving strictly outward (both partial and full exit) must be allowed.
            Assert.IsFalse(
                CharacterBodyConflictRules.SegmentPenetratesBody(-0.40f, 0f, -1.20f, 0f, obstacle, moverRadius),
                "Full outward exit from overlap must be allowed.");
            Assert.IsFalse(
                CharacterBodyConflictRules.SegmentPenetratesBody(-0.40f, 0f, -0.70f, 0f, obstacle, moverRadius),
                "Partial outward exit increasing radial distance must be allowed.");

            // Already overlapping: sinking deeper or crossing through the obstacle center to exit must be blocked.
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-0.60f, 0f, -0.25f, 0f, obstacle, moverRadius),
                "Moving deeper into an existing overlap must be blocked.");
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-0.40f, 0f, 0.80f, 0f, obstacle, moverRadius),
                "Exiting an overlap by tunneling through the obstacle center must be blocked.");

            // Non-finite inputs must fail closed.
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(float.NaN, 0f, 1.0f, 0f, obstacle, moverRadius),
                "NaN mover coordinate must fail closed.");
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-2.0f, 0f, float.PositiveInfinity, 0f, obstacle, moverRadius),
                "Infinite destination coordinate must fail closed.");
            var corruptObstacle = new SolidBodyCircle(float.NaN, 0f, 0.45f, movable: false, weight: 0f);
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-2.0f, 0f, 2.0f, 0f, corruptObstacle, moverRadius),
                "NaN obstacle coordinate must fail closed.");
        }

        [Test]
        public void KharDunCenarioA_TryFindBestEscapePointWorld_EscapesAltarAlcoveWithoutCrossingWalls()
        {
            var gridA = KharDunCenarioAGridData.Build();
            var navA = new WalkGridNavGraph(
                KharDunCenarioAGridData.Width,
                KharDunCenarioAGridData.Height,
                KharDunCenarioAGridData.TileSizeMeters,
                KharDunCenarioAGridData.HeightStepMeters,
                (x, y) => gridA.Walkable[x, y],
                (x, y) => gridA.ElevationSteps[x, y]);

            // Pinaculos de Cristal plateau centered around (35, 21) where Pinaculos_AltarCentral sits north of the center.
            const int pocketX = 35;
            const int pocketY = 20;
            Assert.IsTrue(navA.IsWalkable(pocketX, pocketY), "Alcove center tile (35,20) must be walkable in Cenario A.");
            Assert.IsTrue(navA.IsWalkable(pocketX, pocketY + 1), "South exit mouth (35,21) must be walkable in Cenario A.");
            Assert.AreEqual(KharDunBiomeZone.CrystalSpires, gridA.Biomes[pocketX, pocketY]);

            // Surround (35,20) with a 3-sided altar/pedestal alcove (north, west, east + north corner flanks).
            int[,] alcoveWalls =
            {
                { 34, 19 }, { 35, 19 }, { 36, 19 },
                { 34, 20 },             { 36, 20 }
            };
            for (int i = 0; i < alcoveWalls.GetLength(0); i++)
            {
                navA.SetPropBlocked(alcoveWalls[i, 0], alcoveWalls[i, 1], true);
            }

            bool IsAltarWall(float wx, float wz)
            {
                if (!navA.WorldToCell(wx, wz, out int cx, out int cy))
                    return true;
                for (int i = 0; i < alcoveWalls.GetLength(0); i++)
                {
                    if (cx == alcoveWalls[i, 0] && cy == alcoveWalls[i, 1])
                        return true;
                }
                return false;
            }

            float startX = navA.CellCenterX(pocketX);
            float startZ = navA.CellCenterZ(pocketY);
            // Goal sits directly north behind the solid altar wall (worst-case chase direction).
            float goalX = navA.CellCenterX(pocketX);
            float goalZ = navA.CellCenterZ(17);

            Assert.IsTrue(
                EnemyCrowdSteering.TryFindBestEscapePointWorld(
                    navA,
                    startX,
                    startZ,
                    CharacterBodyConflictRules.HeroBodyRadius,
                    IsAltarWall,
                    goalX,
                    goalZ,
                    out float escX,
                    out float escZ),
                "Agent inside 3-sided Cenario A altar alcove must find a valid escape tile.");

            Assert.IsTrue(IsFinite(escX) && IsFinite(escZ), "Escape coordinates must be finite.");
            Assert.IsTrue(navA.WorldToCell(escX, escZ, out int ex, out int ey) && navA.IsWalkable(ex, ey),
                "Escape point must lie on a walkable, unblocked Cenario A tile.");
            Assert.IsFalse(IsAltarWall(escX, escZ), "Escape point must not land inside an altar wall.");
            Assert.IsFalse(IsAltarWall((startX + escX) * 0.5f, (startZ + escZ) * 0.5f),
                "Midpoint of escape segment must not cross an altar wall.");
            Assert.IsTrue(
                EnemyCrowdSteering.HasWorldLineOfSight(navA, startX, startZ, escX, escZ, 0f),
                "Escape path must have clear grid line of sight without stepping through solid walls.");
            Assert.GreaterOrEqual(ey, pocketY + 1,
                "Escape from a north/west/east enclosed alcove must exit south through the open mouth (gy >= 21).");
            Assert.Less(escZ, startZ,
                "South escape in WalkGridNavGraph coordinates must move toward smaller world Z.");

            // Also verify synthetic non-zero-origin 3-sided pocket with tight corner flanking blocks.
            var pocket = BuildAsciiGrid(
                -48f, -16f,
                "11111",
                "10001",
                "10101",
                "11111",
                "11111");
            float synStartX = pocket.CellCenterX(2);
            float synStartZ = pocket.CellCenterZ(2);
            float synGoalX = pocket.CellCenterX(2);
            float synGoalZ = pocket.CellCenterZ(0);

            Assert.IsTrue(
                EnemyCrowdSteering.TryFindBestEscapePointWorld(
                    pocket,
                    synStartX,
                    synStartZ,
                    CharacterBodyConflictRules.DefaultEnemyBodyRadius,
                    null,
                    synGoalX,
                    synGoalZ,
                    out float synEscX,
                    out float synEscZ),
                "Synthetic negative-origin alcove must resolve a valid escape point.");
            Assert.IsTrue(pocket.WorldToCell(synEscX, synEscZ, out int sex, out int sey) && pocket.IsWalkable(sex, sey));
            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(pocket, synStartX, synStartZ, synEscX, synEscZ, 0f));
            Assert.GreaterOrEqual(sey, 3, "Synthetic alcove escape must leave through the south opening (gy >= 3).");
        }

        [Test]
        public void CharacterBodyConflictRules_ComputeMutualSeparationPass_IsolatesNaNAndInfinityBodies()
        {
            var corruptWeightNaN = new SolidBodyCircle(20.0f, 0f, CharacterBodyConflictRules.HeroBodyRadius, movable: true, weight: 1.0f);
            corruptWeightNaN.Weight = float.NaN;
            var corruptWeightInf = new SolidBodyCircle(40.0f, 0f, CharacterBodyConflictRules.HeroBodyRadius, movable: true, weight: 1.0f);
            corruptWeightInf.Weight = float.PositiveInfinity;

            var bodies = new List<SolidBodyCircle>
            {
                // Corrupt entries sitting right on top of healthy neighbors at (0, 0).
                new SolidBodyCircle(float.NaN, 0f, 0.45f, movable: true, weight: 1.0f),
                new SolidBodyCircle(0f, float.PositiveInfinity, 0.45f, movable: true, weight: 1.0f),
                new SolidBodyCircle(0f, 0f, float.NaN, movable: true, weight: 1.0f),
                new SolidBodyCircle(0f, 0f, float.PositiveInfinity, movable: true, weight: 1.0f),
                new SolidBodyCircle(float.NegativeInfinity, float.NaN, 0.45f, movable: false, weight: 0f),

                // Healthy overlapping movable pair right at (0, 0).
                new SolidBodyCircle(0f, 0f, CharacterBodyConflictRules.HeroBodyRadius, movable: true, weight: 1.0f),
                new SolidBodyCircle(0.10f, 0f, CharacterBodyConflictRules.DefaultEnemyBodyRadius, movable: true, weight: 1.0f),

                // Healthy pair where movable body has mutated NaN weight vs pinned NPC.
                corruptWeightNaN,
                new SolidBodyCircle(20.12f, 0f, CharacterBodyConflictRules.NpcBodyRadius, movable: false, weight: 0f),

                // Healthy movable pair where one body has mutated +Infinity weight.
                corruptWeightInf,
                new SolidBodyCircle(40.15f, 0f, CharacterBodyConflictRules.CompanionBodyRadius, movable: true, weight: 1.0f)
            };

            var dx = new float[bodies.Count];
            var dz = new float[bodies.Count];

            Assert.IsTrue(
                CharacterBodyConflictRules.ComputeMutualSeparationPass(bodies, dx, dz, maxPushPerActor: 1.5f, iterations: 4),
                "Healthy overlapping pairs must still separate when corrupt NaN/Infinity entries are present.");

            for (int i = 0; i < bodies.Count; i++)
            {
                Assert.IsTrue(IsFinite(dx[i]) && IsFinite(dz[i]), $"Separation delta at index {i} must remain finite.");
            }

            // Corrupt entries must remain untouched at zero delta.
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(0f, dx[i], 1e-6f, $"Corrupt entry {i} must produce zero X delta.");
                Assert.AreEqual(0f, dz[i], 1e-6f, $"Corrupt entry {i} must produce zero Z delta.");
            }

            // Healthy pair at (0, 0) must achieve full separation without NaN pollution.
            float sep5_6 = Distance(bodies[5], dx[5], dz[5], bodies[6], dx[6], dz[6]);
            Assert.GreaterOrEqual(sep5_6, bodies[5].Radius + bodies[6].Radius - 1e-3f,
                "Healthy overlapping pair (5, 6) must separate cleanly despite corrupt entries at origin.");

            // Pinned NPC at index 8 stays stationary; NaN-weight movable actor 7 absorbs 100% separation cleanly.
            Assert.AreEqual(0f, dx[8], 1e-6f, "Pinned NPC at index 8 must stay stationary.");
            Assert.AreEqual(0f, dz[8], 1e-6f, "Pinned NPC at index 8 must stay stationary.");
            float sep7_8 = Distance(bodies[7], dx[7], dz[7], bodies[8], dx[8], dz[8]);
            Assert.GreaterOrEqual(sep7_8, bodies[7].Radius + bodies[8].Radius - 1e-3f,
                "Movable actor with corrupted NaN weight must still separate cleanly from pinned NPC.");

            // +Infinity-weight movable pair (9, 10) must separate cleanly with finite deltas.
            float sep9_10 = Distance(bodies[9], dx[9], dz[9], bodies[10], dx[10], dz[10]);
            Assert.GreaterOrEqual(sep9_10, bodies[9].Radius + bodies[10].Radius - 1e-3f,
                "Movable pair with mutated +Infinity weight must separate cleanly with finite deltas.");

            // Non-finite maxPushPerActor must fall back safely without corrupting healthy outputs.
            Assert.IsTrue(
                CharacterBodyConflictRules.ComputeMutualSeparationPass(bodies, dx, dz, maxPushPerActor: float.NaN, iterations: 4));
            for (int i = 0; i < bodies.Count; i++)
            {
                Assert.IsTrue(IsFinite(dx[i]) && IsFinite(dz[i]),
                    $"Delta at index {i} must remain finite when maxPushPerActor is NaN.");
            }
            Assert.GreaterOrEqual(
                Distance(bodies[5], dx[5], dz[5], bodies[6], dx[6], dz[6]),
                bodies[5].Radius + bodies[6].Radius - 1e-3f,
                "Healthy pair must still separate when maxPushPerActor is NaN.");
        }

        private static float Distance(SolidBodyCircle a, float adx, float adz, SolidBodyCircle b, float bdx, float bdz)
        {
            float dx = (a.X + adx) - (b.X + bdx);
            float dz = (a.Z + adz) - (b.Z + bdz);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
