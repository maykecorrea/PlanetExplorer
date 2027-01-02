using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core simulation and invariant tests for Phase 1 Cenario C smart monster aggro,
    /// clearance-aware obstacle avoidance, 3-stage stuck recovery, waist vision probes,
    /// safe lunge gating, smart 3-way targeting, and relocated catalog prop clearances.
    /// </summary>
    public sealed class MonsterSmartAggroAndObstacleAvoidanceTests
    {
        private static WalkGridNavGraph BuildCenarioCNavGraph(KharDunCenarioCGridData gridData)
        {
            return new WalkGridNavGraph(
                KharDunCenarioCGridData.Width,
                KharDunCenarioCGridData.Height,
                KharDunCenarioCGridData.TileSizeMeters,
                KharDunCenarioCGridData.HeightStepMeters,
                (x, y) => gridData.Walkable[x, y],
                (x, y) => gridData.ElevationSteps[x, y],
                KharDunCenarioCGridData.WorldOriginX,
                KharDunCenarioCGridData.WorldOriginZ);
        }

        private static WalkGridNavGraph BuildOpenRoomNavGraph(int width, int height, float tileSize = 1.6f)
        {
            return new WalkGridNavGraph(
                width,
                height,
                tileSize,
                0.45f,
                (x, y) => x >= 0 && y >= 0 && x < width && y < height,
                (x, y) => 1);
        }

        private static float DistanceXZ(float ax, float az, float bx, float bz)
        {
            float dx = bx - ax;
            float dz = bz - az;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float RayCircleClearFraction01(
            float ox,
            float oz,
            float dirX,
            float dirZ,
            float lookahead,
            float cx,
            float cz,
            float combinedRadius)
        {
            float fx = ox - cx;
            float fz = oz - cz;
            float b = 2f * (fx * dirX + fz * dirZ);
            float c = fx * fx + fz * fz - combinedRadius * combinedRadius;
            if (c <= 0f)
                return 0f;

            float disc = b * b - 4f * c;
            if (disc < 0f)
                return 1f;

            float sqrtD = (float)Math.Sqrt(disc);
            float tHit = (-b - sqrtD) * 0.5f;
            if (tHit < 0f || tHit > lookahead)
                return 1f;

            return Math.Max(0f, Math.Min(1f, tHit / lookahead));
        }

        [Test]
        public void BesouroAlfa_WithMidArenaProps_NavigatesWithClearanceAndReachesTarget()
        {
            var gridData = KharDunCenarioCGridData.Build();
            var nav = BuildCenarioCNavGraph(gridData);

            var alphaSocket = gridData.FindSocket(KharDunCrabRules.CrystalBeetleAlphaSocketName);
            Assert.IsNotNull(alphaSocket, "CrystalBeetleAlpha socket must exist in Cenario C grid.");
            Assert.AreEqual(29, alphaSocket.GridX);
            Assert.AreEqual(36, alphaSocket.GridY);

            // Simulate two flanking mid-arena prop clusters around (29, 36):
            // Prop North covering (29, 33..35) and Prop South covering (29, 37..39) leave a narrow 0.45m
            // clearance slit at (29, 36) and tight 0.45m shoulders at (29, 32)/(29, 40) -- passable for
            // small 0.44m brood, tighter than 1.45m Alpha Beetle.
            for (int y = 33; y <= 35; y++) nav.SetPropBlocked(29, y, true);
            for (int y = 37; y <= 39; y++) nav.SetPropBlocked(29, y, true);
            nav.SetPropClearance(29, 32, 0.45f);
            nav.SetPropClearance(29, 36, 0.45f);
            nav.SetPropClearance(29, 40, 0.45f);

            float propNx = nav.CellCenterX(29);
            float propNz = nav.CellCenterZ(34);
            float propSx = nav.CellCenterX(29);
            float propSz = nav.CellCenterZ(38);
            const float propPhysicalRadius = 2.55f;

            float startX = nav.CellCenterX(25);
            float startZ = nav.CellCenterZ(36);
            float goalX = nav.CellCenterX(33);
            float goalZ = nav.CellCenterZ(36);

            // Small brood beetle (r = 0.44m) string-pulls straight through the 0.45m center slit at (29, 36).
            var smallPath = new List<NavPoint>();
            Assert.IsTrue(
                nav.FindPathWorldWithClearance(startX, startZ, goalX, goalZ, KharDunCrabRules.CrystalBeetleBroodRadiusMeters, smallPath),
                "Small brood beetle should find a clearance path through the narrow 0.45m center slit.");
            Assert.AreEqual(2, smallPath.Count, "Small 0.44m mob should string-pull straight through the 0.45m center slit.");
            for (int i = 0; i < smallPath.Count; i++)
            {
                Assert.AreEqual(36, smallPath[i].GridY, "Small 0.44m path should stay straight on row 36 without detouring.");
            }
            Assert.IsTrue(
                EnemyCrowdSteering.HasWorldLineOfSight(
                    nav, startX, startZ, goalX, goalZ, KharDunCrabRules.CrystalBeetleBroodRadiusMeters, null),
                "Small 0.44m mob should have direct clearance LoS across (29, 36).");

            // Alpha Beetle (r = 1.45m) must avoid the tight 0.45m clearance channel and route wide.
            const float alphaRadius = 1.45f;
            const float alphaClearance = alphaRadius * 0.85f;
            Assert.IsFalse(
                EnemyCrowdSteering.HasWorldLineOfSight(nav, startX, startZ, goalX, goalZ, alphaClearance, null),
                "Alpha 1.45m clearance LoS must reject cutting straight through the 0.45m center slit.");
            var alphaInitialPath = new List<NavPoint>();
            Assert.IsTrue(
                nav.FindPathWorldWithClearance(startX, startZ, goalX, goalZ, alphaRadius, alphaInitialPath),
                "Alpha Beetle should find a wide detour path around mid-arena props.");
            Assert.Greater(alphaInitialPath.Count, 2, "Alpha Beetle path must include detour corner waypoints.");
            bool alphaDetouredWide = false;
            for (int i = 0; i < alphaInitialPath.Count; i++)
            {
                if (Math.Abs(alphaInitialPath[i].GridY - 36) >= 4)
                    alphaDetouredWide = true;
                if (alphaInitialPath[i].GridX == 29)
                {
                    Assert.GreaterOrEqual(Math.Abs(alphaInitialPath[i].GridY - 36), 5,
                        "Alpha 1.45m initial path must steer clear of narrow 0.45m gap cells around (29,36).");
                }
            }
            Assert.IsTrue(alphaDetouredWide, "Alpha 1.45m initial path must detour laterally by >= 4 tiles.");

            // Closed-loop deterministic simulation combining FindPathWorldWithClearance,
            // FurthestVisibleIndex, PickBestDetourDirection, and EvaluateProgress.
            float mx = startX;
            float mz = startZ;
            const float moveSpeed = 4.2f;
            const float dt = 0.05f;
            const float lookahead = 2.6f;
            float[] probeAngles = { 0f, 28f, -28f, 56f, -56f, 84f, -84f, 112f, -112f };

            var path = new List<NavPoint>();
            int pathIdx = 0;
            EnemyProgressState progress = default;
            MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref progress, mx, mz, goalX, goalZ);

            float maxLateralDeviation = 0f;
            float minPropCenterDist = float.MaxValue;
            float centerZ = nav.CellCenterZ(36);
            bool reached = false;
            var probes = new List<DetourRayProbe>(probeAngles.Length);

            for (int tick = 0; tick < 260; tick++)
            {
                float distToGoal = DistanceXZ(mx, mz, goalX, goalZ);
                if (distToGoal <= 1.80f)
                {
                    reached = true;
                    break;
                }

                if (tick == 0 || path.Count == 0 || pathIdx >= path.Count ||
                    progress.LastStage == EnemyStuckRecoveryStage.WideDetourRepath)
                {
                    Assert.IsTrue(
                        nav.FindPathWorldWithClearance(mx, mz, goalX, goalZ, alphaRadius, path),
                        $"Clearance repath failed at tick {tick} ({mx:F2}, {mz:F2}).");
                    pathIdx = path.Count > 1 ? 1 : 0;
                }

                pathIdx = EnemyCrowdSteering.FurthestVisibleIndex(
                    nav, mx, mz, path, pathIdx, 6, alphaClearance, null, true, goalX, goalZ);

                float wpX = pathIdx < path.Count - 1 ? path[pathIdx].X : goalX;
                float wpZ = pathIdx < path.Count - 1 ? path[pathIdx].Z : goalZ;
                if (pathIdx < path.Count - 1 && DistanceXZ(mx, mz, wpX, wpZ) <= 0.85f)
                {
                    pathIdx++;
                    wpX = pathIdx < path.Count - 1 ? path[pathIdx].X : goalX;
                    wpZ = pathIdx < path.Count - 1 ? path[pathIdx].Z : goalZ;
                }

                float toWpX = wpX - mx;
                float toWpZ = wpZ - mz;
                float toWpLen = (float)Math.Sqrt(toWpX * toWpX + toWpZ * toWpZ);
                float baseDirX = toWpLen > 1e-4f ? toWpX / toWpLen : 1f;
                float baseDirZ = toWpLen > 1e-4f ? toWpZ / toWpLen : 0f;

                probes.Clear();
                for (int ai = 0; ai < probeAngles.Length; ai++)
                {
                    float angDeg = probeAngles[ai];
                    double rad = angDeg * Math.PI / 180.0;
                    float cos = (float)Math.Cos(rad);
                    float sin = (float)Math.Sin(rad);
                    float dx = baseDirX * cos - baseDirZ * sin;
                    float dz = baseDirX * sin + baseDirZ * cos;

                    float clearN = RayCircleClearFraction01(mx, mz, dx, dz, lookahead, propNx, propNz, propPhysicalRadius + alphaRadius);
                    float clearS = RayCircleClearFraction01(mx, mz, dx, dz, lookahead, propSx, propSz, propPhysicalRadius + alphaRadius);

                    // Also sample grid walkability along probe ray
                    float gridClear = 1f;
                    for (int s = 1; s <= 4; s++)
                    {
                        float frac = s * 0.25f;
                        float qx = mx + dx * lookahead * frac;
                        float qz = mz + dz * lookahead * frac;
                        if (!nav.WorldToCell(qx, qz, out int qgx, out int qgy) || !nav.IsWalkable(qgx, qgy))
                        {
                            gridClear = (s - 1) * 0.25f;
                            break;
                        }
                    }

                    float clear = Math.Min(gridClear, Math.Min(clearN, clearS));
                    float bonus = clear >= 0.99f ? 0.5f : 0f;
                    probes.Add(new DetourRayProbe(angDeg, dx, dz, clear, bonus));
                }

                MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection(
                    baseDirX, baseDirZ, progress.DetourSide, probes,
                    out float steerX, out float steerZ, out int newSide, out bool foundClear);
                Assert.IsTrue(foundClear, $"Tick {tick} should have at least one clear detour direction.");
                progress.DetourSide = newSide;

                float stepX = steerX * moveSpeed * dt;
                float stepZ = steerZ * moveSpeed * dt;
                bool movedGrid = EnemyCrowdSteering.TryMoveOnGrid(nav, mx, mz, stepX, stepZ, out float nextX, out float nextZ);

                bool blockedThisTick = !movedGrid;
                float minSolidGap = propPhysicalRadius + alphaRadius;
                float distN = DistanceXZ(nextX, nextZ, propNx, propNz);
                if (distN < minSolidGap)
                {
                    blockedThisTick = true;
                    float nx = (nextX - propNx) / Math.Max(1e-4f, distN);
                    float nz = (nextZ - propNz) / Math.Max(1e-4f, distN);
                    nextX = propNx + nx * minSolidGap;
                    nextZ = propNz + nz * minSolidGap;
                }
                float distS = DistanceXZ(nextX, nextZ, propSx, propSz);
                if (distS < minSolidGap)
                {
                    blockedThisTick = true;
                    float nx = (nextX - propSx) / Math.Max(1e-4f, distS);
                    float nz = (nextZ - propSz) / Math.Max(1e-4f, distS);
                    nextX = propSx + nx * minSolidGap;
                    nextZ = propSz + nz * minSolidGap;
                }

                mx = nextX;
                mz = nextZ;
                Assert.IsTrue(nav.WorldToCell(mx, mz, out int curGx, out int curGy) && nav.IsWalkable(curGx, curGy),
                    $"Alpha Beetle stepped onto non-walkable cell at ({mx:F2},{mz:F2}).");

                maxLateralDeviation = Math.Max(maxLateralDeviation, Math.Abs(mz - centerZ));
                minPropCenterDist = Math.Min(minPropCenterDist,
                    Math.Min(DistanceXZ(mx, mz, propNx, propNz), DistanceXZ(mx, mz, propSx, propSz)));

                var stage = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref progress, mx, mz, goalX, goalZ, moveSpeed, blockedThisTick, dt, out _);
                Assert.AreNotEqual(EnemyStuckRecoveryStage.PhysicalDeWedgeSnap, stage,
                    "Alpha Beetle must steer around the mid-arena prop without escalating to PhysicalDeWedgeSnap.");
            }

            Assert.IsTrue(reached, $"Alpha Beetle failed to reach goal within budget (final dist={DistanceXZ(mx, mz, goalX, goalZ):F2}m).");
            Assert.GreaterOrEqual(maxLateralDeviation, 5.0f,
                "Alpha Beetle must visibly flank wide around the mid-arena obstacle cluster.");
            Assert.GreaterOrEqual(minPropCenterDist, propPhysicalRadius + alphaRadius - 0.15f,
                "Alpha Beetle body radius (1.45m) must maintain physical clearance from mid-arena props.");
        }

        [Test]
        public void PackOfSixMixedRadiusMonsters_FlanksWithVantageAndResolvesNonOverlappingSlots()
        {
            var nav = BuildOpenRoomNavGraph(14, 14, 1.6f);

            // Corridor pillar at cells (5..6, 6..7) between the approaching pack (west) and target (east)
            for (int x = 5; x <= 6; x++)
            for (int y = 6; y <= 7; y++)
                nav.SetPropBlocked(x, y, true);

            float pillarX = (nav.CellCenterX(5) + nav.CellCenterX(6)) * 0.5f;
            float pillarZ = (nav.CellCenterZ(6) + nav.CellCenterZ(7)) * 0.5f;
            const float pillarRadius = 1.45f;

            float tx = nav.CellCenterX(9);
            float tz = nav.CellCenterZ(6);

            float[] radii = { 0.44f, 0.55f, 0.78f, 0.95f, 1.15f, 1.45f };
            float[] mx =
            {
                nav.CellCenterX(2) + 0.2f,
                nav.CellCenterX(2) - 0.4f,
                nav.CellCenterX(3) + 0.1f,
                nav.CellCenterX(2) + 0.3f,
                nav.CellCenterX(1) + 0.4f,
                nav.CellCenterX(3) - 0.2f
            };
            float[] mz =
            {
                nav.CellCenterZ(6),
                nav.CellCenterZ(5),
                nav.CellCenterZ(7),
                nav.CellCenterZ(8),
                nav.CellCenterZ(6) - 0.4f,
                nav.CellCenterZ(4)
            };

            // 1. ComputeVantageOffset steers an occluded monster laterally around the pillar
            MonsterIntelligentAggroAndSteeringRules.ComputeVantageOffset(
                nav.CellCenterX(3), nav.CellCenterZ(6), tx, tz, 1, 3.2f, out float vPlusX, out float vPlusZ);
            MonsterIntelligentAggroAndSteeringRules.ComputeVantageOffset(
                nav.CellCenterX(3), nav.CellCenterZ(6), tx, tz, -1, 3.2f, out float vMinusX, out float vMinusZ);

            Assert.Greater(vPlusZ, tz + 2.0f, "Positive side vantage point must flank north around the pillar.");
            Assert.Less(vMinusZ, tz - 2.0f, "Negative side vantage point must flank south around the pillar.");
            Assert.Greater(DistanceXZ(vPlusX, vPlusZ, pillarX, pillarZ), pillarRadius + 0.5f);
            Assert.Greater(DistanceXZ(vMinusX, vMinusZ, pillarX, pillarZ), pillarRadius + 0.5f);
            Assert.IsTrue(nav.WorldToCell(vPlusX, vPlusZ, out int vpx, out int vpz) && nav.IsWalkable(vpx, vpz));
            Assert.IsTrue(nav.WorldToCell(vMinusX, vMinusZ, out int vmx, out int vmz) && nav.IsWalkable(vmx, vmz));

            // 2. AssignSurroundSlots + TryResolveSlot around the corridor pillar
            float baseAngle = EnemyCrowdSteering.ClosestBearing(tx, tz, mx, mz, 6);
            var slotIdx = new int[6];
            var slotAngle = new float[6];
            int slotCount = EnemyCrowdSteering.AssignSurroundSlots(tx, tz, mx, mz, 6, baseAngle, null, 0, slotIdx, slotAngle);
            Assert.AreEqual(6, slotCount);

            var uniqueSlots = new HashSet<int>();
            var slotX = new float[6];
            var slotZ = new float[6];
            const float ringRadius = 3.8f;

            for (int i = 0; i < 6; i++)
            {
                Assert.GreaterOrEqual(slotIdx[i], 0);
                Assert.IsTrue(uniqueSlots.Add(slotIdx[i]), $"Monster {i} got duplicate surround slot {slotIdx[i]}.");

                float mobRadius = radii[i];
                Func<float, float, bool> isPhysBlocked = (px, pz) =>
                    DistanceXZ(px, pz, pillarX, pillarZ) < pillarRadius + mobRadius * 0.70f;

                float clearance = Math.Min(0.85f, mobRadius * 0.65f);
                bool resolved = EnemyCrowdSteering.TryResolveSlot(
                    nav, tx, tz, slotAngle[i], ringRadius, clearance, isPhysBlocked, out slotX[i], out slotZ[i]);
                Assert.IsTrue(resolved, $"Monster {i} (r={mobRadius:F2}) failed to resolve a valid flank slot.");

                Assert.IsTrue(nav.WorldToCell(slotX[i], slotZ[i], out int sgx, out int sgy) && nav.IsWalkable(sgx, sgy));
                Assert.IsFalse(isPhysBlocked(slotX[i], slotZ[i]), $"Resolved slot {i} overlaps the corridor pillar.");
                Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(nav, tx, tz, slotX[i], slotZ[i], clearance),
                    $"Resolved slot {i} must have clear grid LoS from target.");

                var reachPath = new List<NavPoint>();
                Assert.IsTrue(nav.FindPathWorldWithClearance(mx[i], mz[i], slotX[i], slotZ[i], mobRadius, reachPath),
                    $"Monster {i} must have a walkable clearance path to its resolved slot.");
            }

            // 3. Direct SeparationPush sanity check for mixed radii (0.44m vs 1.45m)
            var overlapPair = new List<SteerAgent>
            {
                new SteerAgent(5f, 5f, 0.44f, true),
                new SteerAgent(5.9f, 5f, 1.45f, true)
            };
            EnemyCrowdSteering.SeparationPush(0, overlapPair, 0.25f, out float pushX0, out float pushZ0);
            EnemyCrowdSteering.SeparationPush(1, overlapPair, 0.25f, out float pushX1, out float pushZ1);
            Assert.Less(pushX0, 0f, "Small mob should be pushed away from overlapping Alpha.");
            Assert.Greater(pushX1, 0f, "Alpha should be pushed away from overlapping small mob.");
            Assert.AreEqual(0f, pushZ0, 1e-4f);
            Assert.AreEqual(0f, pushZ1, 1e-4f);

            // 4. Multi-step steering + SeparationPush + ComputeOverlapCorrections settles all 6 with zero overlap
            var agents = new List<SteerAgent>(7);
            for (int i = 0; i < 6; i++)
                agents.Add(new SteerAgent(mx[i], mz[i], radii[i], true));
            agents.Add(new SteerAgent(tx, tz, 0.55f, false)); // immovable target

            var corrDx = new float[7];
            var corrDz = new float[7];
            const float stepDt = 0.05f;
            const float speed = 4.5f;

            for (int tick = 0; tick < 160; tick++)
            {
                for (int i = 0; i < 6; i++)
                {
                    var a = agents[i];
                    float toSx = slotX[i] - a.X;
                    float toSz = slotZ[i] - a.Z;
                    float distS = (float)Math.Sqrt(toSx * toSx + toSz * toSz);
                    float desX = distS > 0.15f ? (toSx / distS) * Math.Min(speed, distS / stepDt) : 0f;
                    float desZ = distS > 0.15f ? (toSz / distS) * Math.Min(speed, distS / stepDt) : 0f;

                    EnemyCrowdSteering.SeparationPush(i, agents, 0.30f, out float sepX, out float sepZ);
                    float moveX = (desX + sepX * speed * 0.90f) * stepDt;
                    float moveZ = (desZ + sepZ * speed * 0.90f) * stepDt;

                    if (EnemyCrowdSteering.TryMoveOnGrid(nav, a.X, a.Z, moveX, moveZ, out float nx, out float nz))
                    {
                        a.X = nx;
                        a.Z = nz;
                    }

                    // Keep clear of physical pillar
                    float dPillar = DistanceXZ(a.X, a.Z, pillarX, pillarZ);
                    float minPillar = pillarRadius + a.Radius * 0.70f;
                    if (dPillar < minPillar)
                    {
                        float ux = (a.X - pillarX) / Math.Max(1e-4f, dPillar);
                        float uz = (a.Z - pillarZ) / Math.Max(1e-4f, dPillar);
                        a.X = pillarX + ux * minPillar;
                        a.Z = pillarZ + uz * minPillar;
                    }
                    agents[i] = a;
                }

                EnemyCrowdSteering.ComputeOverlapCorrections(agents, corrDx, corrDz, 0.35f);
                for (int i = 0; i < 6; i++)
                {
                    var a = agents[i];
                    if (EnemyCrowdSteering.TryMoveOnGrid(nav, a.X, a.Z, corrDx[i], corrDz[i], out float nx, out float nz))
                    {
                        a.X = nx;
                        a.Z = nz;
                    }
                    float dPillar = DistanceXZ(a.X, a.Z, pillarX, pillarZ);
                    float minPillar = pillarRadius + a.Radius * 0.70f;
                    if (dPillar < minPillar)
                    {
                        float ux = (a.X - pillarX) / Math.Max(1e-4f, dPillar);
                        float uz = (a.Z - pillarZ) / Math.Max(1e-4f, dPillar);
                        a.X = pillarX + ux * minPillar;
                        a.Z = pillarZ + uz * minPillar;
                    }
                    agents[i] = a;
                }
            }

            for (int i = 0; i < 6; i++)
            {
                Assert.IsTrue(nav.WorldToCell(agents[i].X, agents[i].Z, out int gx, out int gy) && nav.IsWalkable(gx, gy),
                    $"Agent {i} ended on non-walkable cell.");
                Assert.GreaterOrEqual(DistanceXZ(agents[i].X, agents[i].Z, pillarX, pillarZ),
                    pillarRadius + radii[i] * 0.70f - 0.05f,
                    $"Agent {i} ended inside corridor pillar.");

                for (int j = i + 1; j < 6; j++)
                {
                    float pairDist = DistanceXZ(agents[i].X, agents[i].Z, agents[j].X, agents[j].Z);
                    Assert.GreaterOrEqual(pairDist, radii[i] + radii[j] - 0.05f,
                        $"Mixed-radius monsters {i} (r={radii[i]:F2}) and {j} (r={radii[j]:F2}) overlap: d={pairDist:F3}m.");
                }
            }
        }

        [Test]
        public void ThreeStageStuckRecovery_EscalatesFromTangentBypassToWideDetourToDeWedgeSnap()
        {
            EnemyProgressState state = default;
            MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref state, 10f, 10f, 22f, 10f);
            Assert.AreEqual(EnemyStuckRecoveryStage.None, state.LastStage);
            Assert.AreEqual(1, state.DetourSide);
            Assert.AreEqual(0f, state.RecoveryCooldownSeconds, 1e-6f);

            var transitions = new List<EnemyStuckRecoveryStage>();
            const float dt = 0.05f;
            bool sawCooldownAfterStage3 = false;

            for (int step = 0; step < 60; step++)
            {
                var stage = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref state, 10f, 10f, 22f, 10f, 4.5f, true, dt, out bool changed);

                if (changed)
                    transitions.Add(stage);

                if (stage == EnemyStuckRecoveryStage.PhysicalDeWedgeSnap)
                {
                    Assert.Greater(state.RecoveryCooldownSeconds, 1.0f,
                        "Stage 3 PhysicalDeWedgeSnap must arm RecoveryCooldownSeconds to prevent frame-by-frame snap spam.");

                    // Next immediate tick while still stalled must drop back to WideDetourRepath while cooldown ticks down
                    var nextStage = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                        ref state, 10f, 10f, 22f, 10f, 4.5f, true, dt, out bool nextChanged);
                    Assert.IsTrue(nextChanged);
                    Assert.AreEqual(EnemyStuckRecoveryStage.WideDetourRepath, nextStage);
                    Assert.Greater(state.RecoveryCooldownSeconds, 0.9f);
                    sawCooldownAfterStage3 = true;
                    break;
                }
            }

            Assert.IsTrue(sawCooldownAfterStage3, "Progress evaluator must reach PhysicalDeWedgeSnap and reset cooldown.");
            CollectionAssert.AreEqual(
                new[]
                {
                    EnemyStuckRecoveryStage.LocalTangentBypass,
                    EnemyStuckRecoveryStage.WideDetourRepath,
                    EnemyStuckRecoveryStage.PhysicalDeWedgeSnap
                },
                transitions,
                "Recovery must escalate cleanly in order None -> LocalTangentBypass -> WideDetourRepath -> PhysicalDeWedgeSnap.");

            // Making clean forward movement over a full progress window resets stuck timers back to None
            float progressX = 10f;
            for (int i = 0; i < 8; i++)
            {
                progressX += 0.25f;
                MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref state, progressX, 10f, 22f, 10f, 4.5f, false, dt, out _);
            }
            Assert.AreEqual(EnemyStuckRecoveryStage.None, state.LastStage);
            Assert.AreEqual(0f, state.LowProgressSeconds, 1e-5f);
            Assert.AreEqual(0f, state.TotalStuckSeconds, 1e-5f);

            // TryFindBestEscapePointWorld escapes out of a 3-sided pocket toward the goal
            var nav = BuildOpenRoomNavGraph(9, 9, 1.6f);
            // Block west, north, and south around cell (2, 4), and tighten diagonal neighbors at (3, 3) & (3, 5)
            nav.SetPropBlocked(1, 4, true);
            nav.SetPropBlocked(2, 3, true);
            nav.SetPropBlocked(2, 5, true);
            nav.SetPropClearance(3, 3, 0.40f);
            nav.SetPropClearance(3, 5, 0.40f);

            float wedgedX = nav.CellCenterX(2);
            float wedgedZ = nav.CellCenterZ(4);
            float goalX = nav.CellCenterX(7);
            float goalZ = nav.CellCenterZ(4);

            Func<float, float, bool> isPhysBlocked = (px, pz) =>
                nav.WorldToCell(px, pz, out int cgx, out int cgy) && (cgx == 1 || cgy == 3 || cgy == 5);

            bool foundEscape = EnemyCrowdSteering.TryFindBestEscapePointWorld(
                nav, wedgedX, wedgedZ, 1.45f, isPhysBlocked, goalX, goalZ, out float escX, out float escZ);

            Assert.IsTrue(foundEscape, "Wedged monster must find a valid escape tile out of the pocket.");
            Assert.IsTrue(nav.WorldToCell(escX, escZ, out int ex, out int ey) && nav.IsWalkable(ex, ey));
            Assert.IsFalse(isPhysBlocked(escX, escZ), "Escape point must be physically clear.");
            Assert.GreaterOrEqual(nav.GetPropClearance(ex, ey), 1.45f * 0.7f,
                "Escape point must satisfy wide-body clearance threshold over narrow 0.40m side tiles.");
            Assert.Greater(escX, wedgedX, "Escape point must step out east out of the pocket toward goal.");
            Assert.AreEqual(4, ey, "Escape point should take the wide open center exit (row 4) toward goal.");
        }

        [Test]
        public void WaistVisionProbeAndLungeSafety_PreventsBlindWallRunsAndCornerLunges()
        {
            Assert.AreEqual(0.72f, MonsterPerceptionRules.WaistObstacleProbeHeightMeters, 1e-5f);

            // Tall Besouro Alfa (3.25m): raw eye height (2.60m > 2.2m) is capped to 1.75m while waist probe stays at 0.72m
            float rawAlphaEye = KharDunCrabRules.CrystalBeetleAlphaHeightMeters * MonsterPerceptionRules.EyeHeightFraction;
            Assert.Greater(rawAlphaEye, 2.2f, "Unclamped Alpha eye height exceeds 2.2m.");

            MonsterPerceptionRules.ComputeVisionProbeHeights(
                KharDunCrabRules.CrystalBeetleAlphaHeightMeters, out float waistY, out float eyeY);
            Assert.AreEqual(MonsterPerceptionRules.WaistObstacleProbeHeightMeters, waistY, 1e-5f);
            Assert.AreEqual(0.72f, waistY, 1e-5f);
            Assert.AreEqual(1.75f, eyeY, 1e-5f);
            Assert.Greater(eyeY, waistY);

            // Mid-height and small monsters preserve valid clamped bounds
            MonsterPerceptionRules.ComputeVisionProbeHeights(0.68f, out float broodWaistY, out float broodEyeY);
            Assert.AreEqual(0.72f, broodWaistY, 1e-5f);
            Assert.AreEqual(0.85f, broodEyeY, 1e-5f);

            MonsterPerceptionRules.ComputeVisionProbeHeights(1.55f, out float commonWaistY, out float commonEyeY);
            Assert.AreEqual(0.72f, commonWaistY, 1e-5f);
            Assert.AreEqual(1.55f * 0.8f, commonEyeY, 1e-5f);

            // ResolveDirectChaseVisibility blocks phantom proximity/cone wall-runs when body LoS is false
            Assert.IsFalse(MonsterPerceptionRules.ResolveDirectChaseVisibility(true, true, false),
                "Occluded body LoS must block direct chase even when in proximity and sight cone.");
            Assert.IsFalse(MonsterPerceptionRules.ResolveDirectChaseVisibility(true, false, false),
                "Proximity without clear body LoS must never grant direct chase visibility through walls.");
            Assert.IsFalse(MonsterPerceptionRules.ResolveDirectChaseVisibility(false, true, false),
                "Sight cone without clear body LoS must not grant direct chase visibility.");
            Assert.IsFalse(MonsterPerceptionRules.ResolveDirectChaseVisibility(false, false, true),
                "Clear LoS without perception must remain false.");
            Assert.IsTrue(MonsterPerceptionRules.ResolveDirectChaseVisibility(true, false, true),
                "Proximity with clear body LoS permits direct chase.");
            Assert.IsTrue(MonsterPerceptionRules.ResolveDirectChaseVisibility(false, true, true),
                "Cone sight with clear body LoS permits direct chase.");

            // ShouldLungeSafe prevents corner/prop lunges when body sweep is blocked even in trigger range
            Assert.AreEqual(0.82f, MonsterAggressionRules.LungeSafeBodyRadiusFactor, 1e-5f);
            const float lungeDist = 3.6f; // > attackRange (2.2f) and <= LungeTriggerMeters (4.5f)
            const float attackRange = 2.2f;

            Assert.IsTrue(MonsterAggressionRules.ShouldLunge(lungeDist, attackRange, 0f, 0f));
            Assert.IsFalse(MonsterAggressionRules.ShouldLungeSafe(lungeDist, attackRange, 0f, 0f, hasBodyClearLunge: false),
                "Blocked body sweep must reject lunge even inside LungeTriggerMeters.");
            Assert.IsTrue(MonsterAggressionRules.ShouldLungeSafe(lungeDist, attackRange, 0f, 0f, hasBodyClearLunge: true),
                "Clear body sweep inside LungeTriggerMeters permits lunge.");
            Assert.IsFalse(MonsterAggressionRules.ShouldLungeSafe(1.8f, attackRange, 0f, 0f, hasBodyClearLunge: true),
                "Inside melee attackRange should strike in place rather than lunge.");
            Assert.IsFalse(MonsterAggressionRules.ShouldLungeSafe(lungeDist, attackRange, 0f, 0.4f, hasBodyClearLunge: true),
                "Active lunge cooldown must suppress ShouldLungeSafe.");
        }

        [Test]
        public void SmartCombatTargetAndIdleAwareness_SwitchesOffBlockedAttackerToReachableExtraAlly()
        {
            Assert.AreEqual(3, (int)EnemyPriorityTargetKind.ExtraAlly);

            // 1. Recent attacker (Hero) blocked >= 0.90s loses priority to reachable ExtraAlly
            var candidatesBlockedAttacker = new List<SmartTargetCandidate>
            {
                new SmartTargetCandidate(EnemyPriorityTargetKind.Hero, alive: true, hasPhysicalLos: false, hasNavPath: false, distance: 3.5f, blockedSeconds: 0.95f),
                new SmartTargetCandidate(EnemyPriorityTargetKind.Partner, alive: true, hasPhysicalLos: false, hasNavPath: false, distance: 4.5f, blockedSeconds: 1.10f),
                new SmartTargetCandidate(EnemyPriorityTargetKind.ExtraAlly, alive: true, hasPhysicalLos: true, hasNavPath: true, distance: 7.5f, blockedSeconds: 0f)
            };

            var chosen = MonsterIntelligentAggroAndSteeringRules.SelectSmartCombatTarget(
                EnemyPriorityTargetKind.Hero, 4.0f, candidatesBlockedAttacker);
            Assert.AreEqual(EnemyPriorityTargetKind.ExtraAlly, chosen,
                "Blocked Hero attacker (>= 0.90s, unreachable) must yield priority to reachable ExtraAlly.");

            // 2. While attacker is blocked < 0.90s, recent-attacker hysteresis still holds Hero
            var candidatesBriefBlock = new List<SmartTargetCandidate>
            {
                new SmartTargetCandidate(EnemyPriorityTargetKind.Hero, alive: true, hasPhysicalLos: false, hasNavPath: false, distance: 3.5f, blockedSeconds: 0.45f),
                new SmartTargetCandidate(EnemyPriorityTargetKind.ExtraAlly, alive: true, hasPhysicalLos: true, hasNavPath: true, distance: 7.5f, blockedSeconds: 0f)
            };
            var briefChosen = MonsterIntelligentAggroAndSteeringRules.SelectSmartCombatTarget(
                EnemyPriorityTargetKind.Hero, 4.0f, candidatesBriefBlock);
            Assert.AreEqual(EnemyPriorityTargetKind.Hero, briefChosen,
                "Attacker blocked < 0.90s should briefly keep aggro before switching.");

            // 3. With ExtraAlly dead, blocked Hero yields to nav-reachable Partner
            var candidatesPartnerFallback = new List<SmartTargetCandidate>
            {
                new SmartTargetCandidate(EnemyPriorityTargetKind.Hero, alive: true, hasPhysicalLos: false, hasNavPath: false, distance: 3.0f, blockedSeconds: 1.20f),
                new SmartTargetCandidate(EnemyPriorityTargetKind.Partner, alive: true, hasPhysicalLos: false, hasNavPath: true, distance: 6.2f, blockedSeconds: 0.10f),
                new SmartTargetCandidate(EnemyPriorityTargetKind.ExtraAlly, alive: false, hasPhysicalLos: true, hasNavPath: true, distance: 2.0f, blockedSeconds: 0f)
            };
            var fallbackChosen = MonsterIntelligentAggroAndSteeringRules.SelectSmartCombatTarget(
                EnemyPriorityTargetKind.Hero, 3.0f, candidatesPartnerFallback);
            Assert.AreEqual(EnemyPriorityTargetKind.Partner, fallbackChosen,
                "Blocked Hero must switch to reachable living Partner when ExtraAlly is dead.");

            // 4. Verify 3-target EnemyAggroPriorityRules handles ExtraAlly as attacker & closest target
            Assert.AreEqual(
                EnemyPriorityTargetKind.ExtraAlly,
                EnemyAggroPriorityRules.SelectCombatTarget(
                    EnemyPriorityTargetKind.ExtraAlly, 2.5f,
                    true, 2.0f, true, 3.0f, true, 8.0f));
            Assert.AreEqual(
                EnemyPriorityTargetKind.ExtraAlly,
                EnemyAggroPriorityRules.SelectClosestLivingTarget(
                    true, 8.0f, true, 6.0f, true, 3.5f));

            // 5. SelectIdleAwarenessCandidateIndex picks clear reachable target over wall-blocked closer candidate
            var idleCandidates = new List<SmartTargetCandidate>
            {
                new SmartTargetCandidate(EnemyPriorityTargetKind.Hero, alive: true, hasPhysicalLos: false, hasNavPath: false, distance: 3.2f, blockedSeconds: 0.1f),
                new SmartTargetCandidate(EnemyPriorityTargetKind.Partner, alive: true, hasPhysicalLos: false, hasNavPath: true, distance: 4.1f, blockedSeconds: 0.8f),
                new SmartTargetCandidate(EnemyPriorityTargetKind.ExtraAlly, alive: true, hasPhysicalLos: true, hasNavPath: true, distance: 6.8f, blockedSeconds: 0f)
            };
            int idleIndex = MonsterIntelligentAggroAndSteeringRules.SelectIdleAwarenessCandidateIndex(idleCandidates);
            Assert.AreEqual(2, idleIndex,
                "Idle awareness must choose clear reachable ExtraAlly over closer wall-blocked Hero or stalled Partner.");

            // When all candidates are dead, SelectIdleAwarenessCandidateIndex returns -1
            var allDead = new List<SmartTargetCandidate>
            {
                new SmartTargetCandidate(EnemyPriorityTargetKind.Hero, alive: false, hasPhysicalLos: true, hasNavPath: true, distance: 2f, blockedSeconds: 0f),
                new SmartTargetCandidate(EnemyPriorityTargetKind.Partner, alive: false, hasPhysicalLos: true, hasNavPath: true, distance: 3f, blockedSeconds: 0f)
            };
            Assert.AreEqual(-1, MonsterIntelligentAggroAndSteeringRules.SelectIdleAwarenessCandidateIndex(allDead));
        }

        [Test]
        public void CenarioC_AllGridSockets_AndMainCorridors_HavePositiveClearanceFromRelocatedCatalogProps()
        {
            var grid = KharDunCenarioCGridData.Build();
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            var issues = KharDunCenarioCEpicDressingCatalog.ValidateCatalog(grid);
            Assert.IsEmpty(issues, "Catalog validation issues:\n" + string.Join("\n", issues));

            var byId = new Dictionary<string, KharDunCenarioCEpicPropSpec>(StringComparer.Ordinal);
            var propHalfX = new float[props.Count];
            var propHalfZ = new float[props.Count];
            var propWx = new float[props.Count];
            var propWz = new float[props.Count];

            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                byId[p.Id] = p;
                KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(p, out propHalfX[i], out propHalfZ[i], out _);
                propWx[i] = KharDunCenarioCGridData.GridToWorldX(p.GridX);
                propWz[i] = KharDunCenarioCGridData.GridToWorldZ(p.GridY);
            }

            // 1. Every EncounterEnemy, MiniBoss, FinalBoss, Checkpoint socket must have positive OBB clearance from EVERY prop
            const float socketProbeHalfExtent = 0.44f;
            var socketViolations = new List<string>();
            int checkedSockets = 0;

            for (int sIdx = 0; sIdx < grid.Sockets.Count; sIdx++)
            {
                var sock = grid.Sockets[sIdx];
                if (sock == null) continue;
                if (sock.Category != KharDunCenarioCSocketCategory.EncounterEnemy &&
                    sock.Category != KharDunCenarioCSocketCategory.MiniBoss &&
                    sock.Category != KharDunCenarioCSocketCategory.FinalBoss &&
                    sock.Category != KharDunCenarioCSocketCategory.Checkpoint)
                {
                    continue;
                }

                checkedSockets++;
                float sx = KharDunCenarioCGridData.GridToWorldX(sock.GridX);
                float sz = KharDunCenarioCGridData.GridToWorldZ(sock.GridY);

                for (int i = 0; i < props.Count; i++)
                {
                    var p = props[i];
                    float obbGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                        propWx[i], propWz[i], propHalfX[i], propHalfZ[i], p.YawDegrees,
                        sx, sz, socketProbeHalfExtent, socketProbeHalfExtent, 0f);
                    if (obbGap <= 0f)
                    {
                        socketViolations.Add($"{p.Id} overlaps {sock.Name} ({sock.Category}): obbGap={obbGap:F3}m");
                    }
                }
            }

            Assert.GreaterOrEqual(checkedSockets, 70, "Expected >= 70 combat and checkpoint sockets in Cenario C.");
            Assert.IsEmpty(socketViolations,
                "Catalog props overlapping EncounterEnemy/MiniBoss/FinalBoss/Checkpoint sockets:\n"
                + string.Join("\n", socketViolations));

            // 2. Relocated Z4/Z5/Z6 props must stay clear of corridor centerlines, East mouth, and Boss/Salao checkpoints
            string[] relocatedIds =
            {
                "Z5_Tech_BrassTelescopeN",
                "Z6_Drive_AltarDaisVestibule",
                "Z6_Drive_AmphoraVestibule",
                "Z5_Avenue_SwordRockS",
                "Z4_Pillar_IslandSE",
                "Z5_Tech_HoloPillarChamber",
                "Z5_Drive_CrystalIrid"
            };

            var cpBossEntry = grid.FindSocket("Socket_Checkpoint_BossEntry");
            var cpSalao = grid.FindSocket("Socket_Checkpoint_SalaoAguas");
            var alphaSocket = grid.FindSocket(KharDunCrabRules.CrystalBeetleAlphaSocketName);
            Assert.IsNotNull(cpBossEntry);
            Assert.IsNotNull(cpSalao);
            Assert.IsNotNull(alphaSocket);

            float cpBossX = KharDunCenarioCGridData.GridToWorldX(cpBossEntry.GridX);
            float cpBossZ = KharDunCenarioCGridData.GridToWorldZ(cpBossEntry.GridY);
            float cpSalaoX = KharDunCenarioCGridData.GridToWorldX(cpSalao.GridX);
            float cpSalaoZ = KharDunCenarioCGridData.GridToWorldZ(cpSalao.GridY);
            float alphaX = KharDunCenarioCGridData.GridToWorldX(alphaSocket.GridX);
            float alphaZ = KharDunCenarioCGridData.GridToWorldZ(alphaSocket.GridY);

            // Z5/Z6 central travel corridor centerline (gx 38..68, gy = 36, half-width 1.6m = 3.2m lane)
            float z5CorridorCenterX = (KharDunCenarioCGridData.GridToWorldX(38) + KharDunCenarioCGridData.GridToWorldX(68)) * 0.5f;
            float z5CorridorHalfLenX = (68 - 38) * 0.5f * KharDunCenarioCGridData.TileSizeMeters;
            float z5CorridorCenterZ = KharDunCenarioCGridData.GridToWorldZ(36);
            const float corridorSpineHalfZ = 1.60f;

            // Z5 East mouth (gx 66..68, gy 33..39 -> world box covering entire mouth transit opening)
            float eastMouthCenterX = KharDunCenarioCGridData.GridToWorldX(67);
            float eastMouthHalfX = 1.5f * KharDunCenarioCGridData.TileSizeMeters;
            float eastMouthCenterZ = KharDunCenarioCGridData.GridToWorldZ(36);
            float eastMouthHalfZ = 3.0f * KharDunCenarioCGridData.TileSizeMeters;

            for (int ri = 0; ri < relocatedIds.Length; ri++)
            {
                string id = relocatedIds[ri];
                Assert.IsTrue(byId.TryGetValue(id, out var prop), $"Relocated prop missing from catalog: {id}");
                KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(prop, out float hx, out float hz, out _);
                float px = KharDunCenarioCGridData.GridToWorldX(prop.GridX);
                float pz = KharDunCenarioCGridData.GridToWorldZ(prop.GridY);

                // Must clear central corridor centerline spine (gx 38..68, gy 35..37)
                float corridorGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    px, pz, hx, hz, prop.YawDegrees,
                    z5CorridorCenterX, z5CorridorCenterZ, z5CorridorHalfLenX, corridorSpineHalfZ, 0f);
                Assert.Greater(corridorGap, 0.50f,
                    $"Relocated prop '{id}' encroaches on central Z5/Vestibule corridor spine (gap={corridorGap:F2}m).");

                // Must clear Z5 East mouth transit opening (gx 66..68, gy 33..39)
                float eastMouthGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    px, pz, hx, hz, prop.YawDegrees,
                    eastMouthCenterX, eastMouthCenterZ, eastMouthHalfX, eastMouthHalfZ, 0f);
                Assert.Greater(eastMouthGap, 0.50f,
                    $"Relocated prop '{id}' encroaches on Z5 East mouth (gap={eastMouthGap:F2}m).");

                // Must clear BossEntry Checkpoint, Salao Checkpoint, and Alpha MiniBoss with wide combat/interactable margin
                float cpBossGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    px, pz, hx, hz, prop.YawDegrees, cpBossX, cpBossZ, 1.10f, 1.10f, 0f);
                Assert.Greater(cpBossGap, 2.0f,
                    $"Relocated prop '{id}' too close to Socket_Checkpoint_BossEntry (gap={cpBossGap:F2}m).");

                float cpSalaoGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    px, pz, hx, hz, prop.YawDegrees, cpSalaoX, cpSalaoZ, 1.10f, 1.10f, 0f);
                Assert.Greater(cpSalaoGap, 2.0f,
                    $"Relocated prop '{id}' too close to Socket_Checkpoint_SalaoAguas (gap={cpSalaoGap:F2}m).");

                float alphaGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    px, pz, hx, hz, prop.YawDegrees, alphaX, alphaZ, 1.45f, 1.45f, 0f);
                Assert.Greater(alphaGap, 2.0f,
                    $"Relocated prop '{id}' too close to Besouro de Cristal Alfa (gap={alphaGap:F2}m).");
            }
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static void RotateFromNorth(float angleDeg, out float dirX, out float dirZ)
        {
            double rad = angleDeg * Math.PI / 180.0;
            dirX = -(float)Math.Sin(rad);
            dirZ = (float)Math.Cos(rad);
        }

        [Test]
        public void OscillatingProgress_DoesNotResetStuckTimers_AndEscalatesToDetourOrDeWedge()
        {
            const float dt = 0.05f;
            const float speed = 3.0f;
            const float goalX = 20f;
            const float goalZ = 10f;
            const int ticksPerWindow = 6; // 6 * 0.05s = 0.30s >= ProgressWindowSeconds (0.28s)

            // 1. Pure 1D away-and-back oscillation (0.50m per window >= 0.32m) never shrinks AnchorGoalDist
            //    below -0.12m, so TotalStuckSeconds never resets to 0 and escalates to Stage 2 / Stage 3.
            EnemyProgressState state = default;
            MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref state, 10f, 10f, goalX, goalZ);

            float prevTotalStuck = 0f;
            bool sawStage1 = false;
            bool sawStage2 = false;
            bool sawStage3 = false;

            for (int window = 0; window < 14; window++)
            {
                float startX = (window % 2 == 0) ? 10.0f : 9.5f;
                float endX = (window % 2 == 0) ? 9.5f : 10.0f;

                for (int t = 1; t <= ticksPerWindow; t++)
                {
                    float frac = t / (float)ticksPerWindow;
                    float curX = startX + (endX - startX) * frac;
                    var stage = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                        ref state, curX, 10f, goalX, goalZ, speed, false, dt, out _);

                    Assert.GreaterOrEqual(state.TotalStuckSeconds, prevTotalStuck - 1e-6f,
                        $"Oscillation reset TotalStuckSeconds at window {window}, tick {t}.");
                    prevTotalStuck = state.TotalStuckSeconds;
                    Assert.AreEqual(10f, state.AnchorGoalDist, 1e-4f,
                        "Oscillation without meaningful goal progress must preserve AnchorGoalDist.");

                    if (stage == EnemyStuckRecoveryStage.LocalTangentBypass) sawStage1 = true;
                    if (stage == EnemyStuckRecoveryStage.WideDetourRepath) sawStage2 = true;
                    if (stage == EnemyStuckRecoveryStage.PhysicalDeWedgeSnap) sawStage3 = true;
                }
            }

            Assert.IsTrue(sawStage1, "Oscillation must reach LocalTangentBypass.");
            Assert.IsTrue(sawStage2, "Oscillation must escalate past LocalTangentBypass to WideDetourRepath.");
            Assert.IsTrue(sawStage3, "Sustained away-and-back oscillation must escalate to PhysicalDeWedgeSnap.");
            Assert.GreaterOrEqual(
                state.TotalStuckSeconds,
                MonsterIntelligentAggroAndSteeringRules.Stage3StuckThresholdSeconds,
                "Accumulated TotalStuckSeconds must exceed Stage 3 threshold.");

            // 2. Seeded LowProgressSeconds + TotalStuckSeconds are preserved during >= 0.32m oscillation
            //    even on a slight forward jitter (+0.08m, within the -0.12m progress margin), then reset
            //    once real goal progress (> 0.12m closer) occurs.
            EnemyProgressState seeded = default;
            MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref seeded, 10f, 10f, goalX, goalZ);

            for (int i = 0; i < 4; i++)
            {
                MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref seeded, 10f, 10f, goalX, goalZ, speed, true, dt, out _);
            }
            float lowAfterBlocked = seeded.LowProgressSeconds;
            float totalAfterBlocked = seeded.TotalStuckSeconds;
            Assert.Greater(lowAfterBlocked, MonsterIntelligentAggroAndSteeringRules.Stage1StuckThresholdSeconds);
            Assert.AreEqual(EnemyStuckRecoveryStage.LocalTangentBypass, seeded.LastStage);

            // Finish window by moving 0.50m away (10.0 -> 9.5): timers must NOT reset.
            MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                ref seeded, 9.75f, 10f, goalX, goalZ, speed, false, dt, out _);
            MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                ref seeded, 9.50f, 10f, goalX, goalZ, speed, false, dt, out _);

            Assert.AreEqual(lowAfterBlocked, seeded.LowProgressSeconds, 1e-5f,
                "Away oscillation >= 0.32m must not wipe LowProgressSeconds.");
            Assert.Greater(seeded.TotalStuckSeconds, totalAfterBlocked,
                "Away oscillation must continue accruing TotalStuckSeconds.");
            Assert.AreEqual(10f, seeded.AnchorGoalDist, 1e-4f);
            float totalAfterAway = seeded.TotalStuckSeconds;

            // Next full window moves 0.58m forward (9.50 -> 10.08), only 0.08m closer than AnchorGoalDist=10.0.
            for (int t = 1; t <= ticksPerWindow; t++)
            {
                float frac = t / (float)ticksPerWindow;
                float curX = 9.50f + (10.08f - 9.50f) * frac;
                MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref seeded, curX, 10f, goalX, goalZ, speed, false, dt, out _);
            }
            Assert.AreEqual(lowAfterBlocked, seeded.LowProgressSeconds, 1e-5f,
                "Sub-margin forward jitter (-0.08m vs -0.12m) must not reset LowProgressSeconds.");
            Assert.Greater(seeded.TotalStuckSeconds, totalAfterAway,
                "Sub-margin forward jitter must keep accruing TotalStuckSeconds.");
            Assert.AreNotEqual(EnemyStuckRecoveryStage.None, seeded.LastStage);
            Assert.AreEqual(10f, seeded.AnchorGoalDist, 1e-4f);

            // Real progress past -0.12m (10.08 -> 10.50, goalDist=9.50 <= 9.88) resets cleanly to None.
            for (int t = 1; t <= ticksPerWindow; t++)
            {
                float frac = t / (float)ticksPerWindow;
                float curX = 10.08f + (10.50f - 10.08f) * frac;
                MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref seeded, curX, 10f, goalX, goalZ, speed, false, dt, out _);
            }
            Assert.AreEqual(EnemyStuckRecoveryStage.None, seeded.LastStage);
            Assert.AreEqual(0f, seeded.LowProgressSeconds, 1e-5f);
            Assert.AreEqual(0f, seeded.TotalStuckSeconds, 1e-5f);
            Assert.AreEqual(9.50f, seeded.AnchorGoalDist, 1e-4f);
        }

        [Test]
        public void BlockedTick_DoesNotDoubleCountWindowElapsed()
        {
            const float dt = 0.05f;
            const float speed = 4.5f;

            // 1. Fully blocked ticks across multiple complete windows (20 ticks = 1.00s):
            //    LowProgressSeconds accrues at 1.35x wall time (NOT ~2.35x double-counted).
            EnemyProgressState blocked = default;
            MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref blocked, 10f, 10f, 22f, 10f);

            float wallTime = 0f;
            for (int i = 0; i < 20; i++)
            {
                MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref blocked, 10f, 10f, 22f, 10f, speed, true, dt, out _);
                wallTime += dt;
            }

            Assert.AreEqual(wallTime * 1.35f, blocked.LowProgressSeconds, 1e-4f,
                "Blocked ticks must not double-count WindowElapsed into LowProgressSeconds.");
            Assert.LessOrEqual(blocked.LowProgressSeconds, wallTime * 1.45f,
                "LowProgressSeconds must stay <= 1.45x wall time when blocked.");
            Assert.AreEqual(wallTime, blocked.TotalStuckSeconds, 1e-4f,
                "TotalStuckSeconds must accrue 1.0x wall time when blocked.");

            // 2. Mixed window (2 blocked ticks = 0.10s, 4 unblocked stalled ticks = 0.20s):
            //    only the unblocked portion (0.20s) is added at window close.
            EnemyProgressState mixed = default;
            MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref mixed, 10f, 10f, 22f, 10f);

            float mixedWall = 0f;
            for (int i = 0; i < 6; i++)
            {
                bool isBlocked = i < 2;
                MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref mixed, 10f, 10f, 22f, 10f, speed, isBlocked, dt, out _);
                mixedWall += dt;
            }

            float expectedMixedLow = (2 * dt) * 1.35f + (4 * dt);
            Assert.AreEqual(expectedMixedLow, mixed.LowProgressSeconds, 1e-4f,
                "Mixed window must add only unblocked window time on close.");
            Assert.LessOrEqual(mixed.LowProgressSeconds, mixedWall * 1.45f);
            Assert.AreEqual(mixedWall, mixed.TotalStuckSeconds, 1e-4f);
        }

        [Test]
        public void Stage3ToStage2Cooldown_FlipsDetourSideAndRefreshesLock()
        {
            const float dt = 0.05f;
            const float speed = 4.5f;

            EnemyProgressState state = default;
            MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref state, 10f, 10f, 22f, 10f);
            Assert.AreEqual(1, state.DetourSide);

            bool reachedSnap = false;
            for (int i = 0; i < 40; i++)
            {
                var stage = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref state, 10f, 10f, 22f, 10f, speed, true, dt, out _);
                if (stage == EnemyStuckRecoveryStage.PhysicalDeWedgeSnap)
                {
                    reachedSnap = true;
                    break;
                }
            }

            Assert.IsTrue(reachedSnap, "Precondition: stalled progression must reach PhysicalDeWedgeSnap.");
            Assert.Greater(state.RecoveryCooldownSeconds, 1.0f);
            int sideAtFirstSnap = state.DetourSide;
            Assert.Greater(state.DetourLockSeconds, 0f,
                "DetourLockSeconds should still be active when Stage 3 fires on the first cycle.");

            // Immediate next tick cools down Stage 3 -> Stage 2: must flip DetourSide even with lock > 0
            // and refresh DetourLockSeconds > 0.7f.
            var cooledStage = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                ref state, 10f, 10f, 22f, 10f, speed, true, dt, out bool cooledChanged);
            Assert.IsTrue(cooledChanged);
            Assert.AreEqual(EnemyStuckRecoveryStage.WideDetourRepath, cooledStage);
            Assert.AreEqual(-sideAtFirstSnap, state.DetourSide,
                "Stage 3 -> Stage 2 cooldown must flip DetourSide.");
            Assert.Greater(state.DetourLockSeconds, 0.7f,
                "Stage 3 -> Stage 2 cooldown must refresh DetourLockSeconds > 0.7f.");

            // Wait through cooldown to confirm a second Stage 3 -> Stage 2 cycle flips back and refreshes lock.
            bool reachedSecondSnap = false;
            for (int i = 0; i < 40; i++)
            {
                var stage = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref state, 10f, 10f, 22f, 10f, speed, true, dt, out _);
                if (stage == EnemyStuckRecoveryStage.PhysicalDeWedgeSnap)
                {
                    reachedSecondSnap = true;
                    break;
                }
            }

            Assert.IsTrue(reachedSecondSnap, "Sustained stall must reach a second PhysicalDeWedgeSnap after cooldown.");
            int sideAtSecondSnap = state.DetourSide;
            Assert.AreEqual(-sideAtFirstSnap, sideAtSecondSnap);

            var secondCooled = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                ref state, 10f, 10f, 22f, 10f, speed, true, dt, out bool secondChanged);
            Assert.IsTrue(secondChanged);
            Assert.AreEqual(EnemyStuckRecoveryStage.WideDetourRepath, secondCooled);
            Assert.AreEqual(-sideAtSecondSnap, state.DetourSide);
            Assert.AreEqual(sideAtFirstSnap, state.DetourSide,
                "Second Stage 3 -> Stage 2 cooldown must flip DetourSide back.");
            Assert.Greater(state.DetourLockSeconds, 0.7f);
        }

        [Test]
        public void LowSpeedDecay_UpdatesLastStageAndStageChanged_WithoutArmingFreshSnap()
        {
            const float dt = 0.05f;

            // 1. Decay from PhysicalDeWedgeSnap at speed boundary 0.35f down to None:
            //    LastStage and stageChanged must stay exact on every tick and never re-arm Stage 3.
            EnemyProgressState state = default;
            MonsterIntelligentAggroAndSteeringRules.ResetProgress(ref state, 10f, 10f, 22f, 10f);

            bool reachedSnap = false;
            for (int i = 0; i < 40; i++)
            {
                var s = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref state, 10f, 10f, 22f, 10f, 4.5f, true, dt, out _);
                if (s == EnemyStuckRecoveryStage.PhysicalDeWedgeSnap)
                {
                    reachedSnap = true;
                    break;
                }
            }
            Assert.IsTrue(reachedSnap, "Precondition: must reach PhysicalDeWedgeSnap.");

            var decayTransitions = new List<EnemyStuckRecoveryStage>();
            for (int i = 0; i < 100; i++)
            {
                var prevStage = state.LastStage;
                var stage = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                    ref state, 10f, 10f, 22f, 10f, 0.35f, true, dt, out bool changed);

                Assert.AreNotEqual(EnemyStuckRecoveryStage.PhysicalDeWedgeSnap, stage,
                    "Low-speed decay must never stay in or arm PhysicalDeWedgeSnap.");
                Assert.AreEqual(prevStage != stage, changed,
                    $"stageChanged mismatch at decay tick {i} ({prevStage} -> {stage}).");
                Assert.AreEqual(stage, state.LastStage,
                    $"LastStage must match returned decayed stage at tick {i}.");
                Assert.AreEqual(0f, state.WindowElapsed, 1e-6f);

                if (changed)
                    decayTransitions.Add(stage);
            }

            CollectionAssert.AreEqual(
                new[]
                {
                    EnemyStuckRecoveryStage.WideDetourRepath,
                    EnemyStuckRecoveryStage.LocalTangentBypass,
                    EnemyStuckRecoveryStage.None
                },
                decayTransitions,
                "Low-speed decay must transition cleanly through WideDetourRepath -> LocalTangentBypass -> None.");
            Assert.AreEqual(0f, state.LowProgressSeconds, 1e-5f);
            Assert.AreEqual(0f, state.TotalStuckSeconds, 1e-5f);
            Assert.AreEqual(EnemyStuckRecoveryStage.None, state.LastStage);

            // 2. Even with stuck timers well above Stage3StuckThresholdSeconds and expired cooldown (0f),
            //    speed <= 0.35f must clamp to WideDetourRepath and never arm a fresh snap cooldown.
            var highStuck = new EnemyProgressState
            {
                AnchorX = 10f,
                AnchorZ = 10f,
                AnchorGoalDist = 12f,
                WindowElapsed = 0.20f,
                LowProgressSeconds = 2.5f,
                TotalStuckSeconds = 2.2f,
                DetourSide = 1,
                DetourLockSeconds = 0f,
                RecoveryCooldownSeconds = 0f,
                LastStage = EnemyStuckRecoveryStage.WideDetourRepath
            };

            var clampedAtBoundary = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                ref highStuck, 10f, 10f, 22f, 10f, 0.35f, true, dt, out bool boundaryChanged);
            Assert.AreEqual(EnemyStuckRecoveryStage.WideDetourRepath, clampedAtBoundary);
            Assert.IsFalse(boundaryChanged);
            Assert.AreEqual(EnemyStuckRecoveryStage.WideDetourRepath, highStuck.LastStage);
            Assert.AreEqual(0f, highStuck.RecoveryCooldownSeconds, 1e-6f,
                "Low-speed decay must not arm RecoveryCooldownSeconds for a fresh snap.");
            Assert.AreEqual(0f, highStuck.WindowElapsed, 1e-6f);

            var clampedStopped = MonsterIntelligentAggroAndSteeringRules.EvaluateProgress(
                ref highStuck, 10f, 10f, 22f, 10f, 0.0f, true, dt, out bool stoppedChanged);
            Assert.AreEqual(EnemyStuckRecoveryStage.WideDetourRepath, clampedStopped);
            Assert.IsFalse(stoppedChanged);
            Assert.AreEqual(EnemyStuckRecoveryStage.WideDetourRepath, highStuck.LastStage);
            Assert.AreEqual(0f, highStuck.RecoveryCooldownSeconds, 1e-6f);
        }

        [Test]
        public void PickBestDetourDirection_ClampsStepBonusAndHandlesNonFiniteInputs()
        {
            // 1. Huge / max / infinite StepClearanceBonus on blocked (< 0.45) rays and NaN/Inf probes
            //    must never beat a valid clear (>= 0.99) ray even at a steep opposite-side angle.
            RotateFromNorth(-120f, out float clearX, out float clearZ);
            RotateFromNorth(25f, out float blkAX, out float blkAZ);
            RotateFromNorth(0f, out float blkBX, out float blkBZ);

            var tierProbes = new List<DetourRayProbe>
            {
                new DetourRayProbe(0f, blkBX, blkBZ, 0.40f, float.MaxValue),
                new DetourRayProbe(25f, blkAX, blkAZ, 0.44f, 100000f),
                new DetourRayProbe(10f, 0f, 1f, 0.44f, float.PositiveInfinity),
                new DetourRayProbe(float.NaN, 0f, 1f, 1.0f, 10f),
                new DetourRayProbe(float.PositiveInfinity, 0f, 1f, 1.0f, 10f),
                new DetourRayProbe(0f, float.NaN, 1f, 1.0f, 10f),
                new DetourRayProbe(0f, 0f, float.NegativeInfinity, 1.0f, 10f),
                new DetourRayProbe(0f, 0f, 1f, float.NaN, 10f),
                new DetourRayProbe(0f, 0f, 1f, float.PositiveInfinity, 10f),
                new DetourRayProbe(0f, 0f, 0f, 1.0f, 10f),
                new DetourRayProbe(-120f, clearX, clearZ, 0.99f, 0f)
            };

            MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection(
                0f, 1f, 1, tierProbes,
                out float bestX, out float bestZ, out int newSide, out bool foundClear);

            Assert.IsTrue(foundClear, "Valid >= 0.99 clear ray must win over blocked and non-finite probes.");
            Assert.AreEqual(-1, newSide);
            Assert.IsTrue(IsFinite(bestX) && IsFinite(bestZ));
            Assert.AreEqual(clearX, bestX, 1e-4f);
            Assert.AreEqual(clearZ, bestZ, 1e-4f);

            // 2. Within the same clear tier, StepClearanceBonus is clamped to [0, 1.5] so huge values
            //    cannot override a better angle and negative values cannot sabotage a forward clear ray.
            RotateFromNorth(20f, out float nearX, out float nearZ);
            RotateFromNorth(25f, out float farX, out float farZ);
            var upperClampProbes = new List<DetourRayProbe>
            {
                new DetourRayProbe(25f, farX, farZ, 1.0f, 100000f),
                new DetourRayProbe(20f, nearX, nearZ, 1.0f, 1.5f)
            };
            MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection(
                0f, 1f, 1, upperClampProbes,
                out float upperX, out float upperZ, out _, out bool upperClear);
            Assert.IsTrue(upperClear);
            Assert.AreEqual(nearX, upperX, 1e-4f, "Upper StepClearanceBonus clamp must prevent 25 deg from overriding 20 deg.");
            Assert.AreEqual(nearZ, upperZ, 1e-4f);

            RotateFromNorth(45f, out float side45X, out float side45Z);
            var lowerClampProbes = new List<DetourRayProbe>
            {
                new DetourRayProbe(0f, 0f, 1f, 0.99f, -100f),
                new DetourRayProbe(45f, side45X, side45Z, 0.99f, 0.1f)
            };
            MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection(
                0f, 1f, 1, lowerClampProbes,
                out float lowerX, out float lowerZ, out _, out bool lowerClear);
            Assert.IsTrue(lowerClear);
            Assert.AreEqual(0f, lowerX, 1e-4f, "Negative StepClearanceBonus must clamp to 0f.");
            Assert.AreEqual(1f, lowerZ, 1e-4f);

            // 3. Non-finite StepClearanceBonus sanitizes to 0f instead of propagating NaN or boosting score.
            //    Use preferredSide = -1 so neither probe gets sideCommitmentBonus; only stepBonus decides.
            RotateFromNorth(5f, out float bonus5X, out float bonus5Z);
            var nanBonusProbes = new List<DetourRayProbe>
            {
                new DetourRayProbe(0f, 0f, 1f, 0.80f, float.NaN),
                new DetourRayProbe(5f, bonus5X, bonus5Z, 0.80f, 1.2f)
            };
            MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection(
                0f, 1f, -1, nanBonusProbes,
                out float nanBonusX, out float nanBonusZ, out int nanBonusSide, out bool nanBonusClear);
            Assert.IsTrue(nanBonusClear);
            Assert.IsTrue(IsFinite(nanBonusX) && IsFinite(nanBonusZ));
            Assert.AreEqual(1, nanBonusSide, "Valid StepClearanceBonus (1.2f) at 5 deg must beat NaN bonus sanitized to 0f at 0 deg.");
            Assert.AreEqual(bonus5X, nanBonusX, 1e-4f);
            Assert.AreEqual(bonus5Z, nanBonusZ, 1e-4f);

            // 4. All-non-finite probes and non-finite goalDir return safe finite defaults without NaN.
            var allInvalidProbes = new List<DetourRayProbe>
            {
                new DetourRayProbe(float.NaN, 0f, 1f, 1f, 0f),
                new DetourRayProbe(0f, float.NaN, float.PositiveInfinity, 1f, 0f),
                new DetourRayProbe(0f, 0f, 1f, float.NegativeInfinity, 0f)
            };
            MonsterIntelligentAggroAndSteeringRules.PickBestDetourDirection(
                float.NaN, float.PositiveInfinity, -1, allInvalidProbes,
                out float fallbackX, out float fallbackZ, out int fallbackSide, out bool fallbackClear);
            Assert.IsFalse(fallbackClear);
            Assert.AreEqual(-1, fallbackSide);
            Assert.IsTrue(IsFinite(fallbackX) && IsFinite(fallbackZ));
            Assert.AreEqual(0f, fallbackX, 1e-6f);
            Assert.AreEqual(1f, fallbackZ, 1e-6f);
        }
    }
}
