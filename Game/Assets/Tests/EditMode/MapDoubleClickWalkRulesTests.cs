using System;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# EditMode verification suite (zero UnityEngine, Backend, or TestContext dependencies)
    /// covering MapDoubleClickWalkRules projection round-trips, input guards, WalkGridNavGraph
    /// destination snapping with gy = 0 north orientation, XZ arrival checks, and route chevron angles.
    /// </summary>
    [TestFixture]
    public sealed class MapDoubleClickWalkRulesTests
    {
        [Test]
        public void Constants_MatchExpectedDefaults()
        {
            Assert.AreEqual(4, MapDoubleClickWalkRules.DefaultSnapRadiusCells);
            Assert.AreEqual(0.65, MapDoubleClickWalkRules.DefaultArrivalDistanceMeters, 1e-6);
            Assert.AreEqual(1.8, MapDoubleClickWalkRules.UnreachableFlashSeconds, 1e-6);
        }

        [Test]
        public void ProjectionRoundTrip_Zoom1To6_Pan_AsymmetricMap_AndFlippedGy()
        {
            const float originX = -120f;
            const float originZ = 45f;
            const float tileSize = 3.2f;
            const int width = 160;
            const int height = 96;
            const float baseFitPxPerCell = 6.25f;

            float[] zooms = { 1f, 1.5f, 2f, 3f, 4.5f, 6f };
            float[] panXs = { 0f, -12.5f, 23.75f };
            float[] panYs = { 0f, 8.25f, -19.5f };
            float[] localXs = { 0f, -240f, 185.5f, -12.25f };
            float[] localYs = { 0f, 140f, -95.75f, 33.5f };

            for (int zi = 0; zi < zooms.Length; zi++)
            {
                float ppc = baseFitPxPerCell * zooms[zi];
                for (int pi = 0; pi < panXs.Length; pi++)
                {
                    float panX = panXs[pi];
                    float panY = panYs[pi];
                    for (int li = 0; li < localXs.Length; li++)
                    {
                        float lx = localXs[li];
                        float ly = localYs[li];

                        bool toWorldOk = MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(
                            originX, originZ, tileSize, width, height, panX, panY, ppc,
                            lx, ly, out float wx, out float wz);
                        Assert.IsTrue(toWorldOk, "Local->World must succeed for valid zoom/pan/local inputs.");

                        // Exact match with KharDunHudMinimap.AaaOverlays.cs:517-521
                        float expectedWx = originX + (width * 0.5f + panX + lx / ppc) * tileSize;
                        float expectedWz = originZ + (height * 0.5f + panY + ly / ppc) * tileSize;
                        Assert.AreEqual(expectedWx, wx, 1e-4);
                        Assert.AreEqual(expectedWz, wz, 1e-4);

                        bool toLocalOk = MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(
                            originX, originZ, tileSize, width, height, panX, panY, ppc,
                            wx, wz, out float roundTripLx, out float roundTripLy);
                        Assert.IsTrue(toLocalOk, "World->Local must succeed for valid projected world inputs.");
                        Assert.AreEqual(lx, roundTripLx, 1e-2);
                        Assert.AreEqual(ly, roundTripLy, 1e-2);
                    }
                }
            }

            // Verify flipped gy orientation: gy = 0 is north (positive localY), gy = height - 1 is south (negative localY).
            var nav = new WalkGridNavGraph(width, height, tileSize, 1f, (x, y) => true, (x, y) => 0, originX, originZ);
            float northCellX = nav.CellCenterX(0);
            float northCellZ = nav.CellCenterZ(0);
            float southCellX = nav.CellCenterX(width - 1);
            float southCellZ = nav.CellCenterZ(height - 1);

            Assert.IsTrue(northCellZ > southCellZ, "WalkGridNavGraph must place gy = 0 north of gy = height - 1.");
            Assert.IsTrue(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(
                originX, originZ, tileSize, width, height, 0f, 0f, baseFitPxPerCell,
                northCellX, northCellZ, out float northLx, out float northLy));
            Assert.IsTrue(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(
                originX, originZ, tileSize, width, height, 0f, 0f, baseFitPxPerCell,
                southCellX, southCellZ, out float southLx, out float southLy));

            Assert.IsTrue(northLx < 0f && northLy > 0f, "North-west cell (gy=0, gx=0) must project to (-X, +Y).");
            Assert.IsTrue(southLx > 0f && southLy < 0f, "South-east cell (gy=H-1, gx=W-1) must project to (+X, -Y).");

            Assert.IsTrue(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(
                originX, originZ, tileSize, width, height, 0f, 0f, baseFitPxPerCell,
                northLx, northLy, out float rtNorthX, out float rtNorthZ));
            Assert.AreEqual(northCellX, rtNorthX, 1e-3);
            Assert.AreEqual(northCellZ, rtNorthZ, 1e-3);
        }

        [Test]
        public void Projection_RejectsNonFiniteAndDegenerateInputs()
        {
            float[] badFloats = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };

            // Exact minimum valid pxPerCell boundary
            Assert.IsTrue(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(
                0f, 0f, 1f, 10, 10, 0f, 0f, 0.01f, 1f, 1f, out float validWx, out float validWz));
            Assert.IsTrue(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(
                0f, 0f, 1f, 10, 10, 0f, 0f, 0.01f, validWx, validWz, out float validLx, out float validLy));
            Assert.AreEqual(1f, validLx, 1e-3);
            Assert.AreEqual(1f, validLy, 1e-3);

            // Degenerate dimensions / tileSize / pxPerCell
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 0f, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, -2f, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 0, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, -4, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, 0, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, -1, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, 10, 0f, 0f, 0f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, 10, 0f, 0f, 0.0099f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, 10, 0f, 0f, -3f, 0f, 0f, out _, out _));

            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 0f, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, -2f, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 0, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 10, 0, 0f, 0f, 1f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 10, 10, 0f, 0f, 0f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 10, 10, 0f, 0f, 0.0099f, 0f, 0f, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 10, 10, 0f, 0f, -3f, 0f, 0f, out _, out _));

            // Non-finite inputs across every float argument
            for (int i = 0; i < badFloats.Length; i++)
            {
                float b = badFloats[i];
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(b, 0f, 1f, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, b, 1f, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, b, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, 10, b, 0f, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, 10, 0f, b, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, 10, 0f, 0f, b, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, 10, 0f, 0f, 1f, b, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(0f, 0f, 1f, 10, 10, 0f, 0f, 1f, 0f, b, out _, out _));

                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(b, 0f, 1f, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, b, 1f, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, b, 10, 10, 0f, 0f, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 10, 10, b, 0f, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 10, 10, 0f, b, 1f, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 10, 10, 0f, 0f, b, 0f, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 10, 10, 0f, 0f, 1f, b, 0f, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(0f, 0f, 1f, 10, 10, 0f, 0f, 1f, 0f, b, out _, out _));
            }

            // Overflowing finite calculation must fail cleanly and leave out params zeroed
            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectExpandedLocalToWorld(
                0f, 0f, 10f, 10, 10, 0f, 0f, 0.01f, float.MaxValue, 0f, out float ovWx, out float ovWz));
            Assert.AreEqual(0f, ovWx);
            Assert.AreEqual(0f, ovWz);

            Assert.IsFalse(MapDoubleClickWalkRules.TryProjectWorldToExpandedLocal(
                0f, 0f, 0.01f, 10, 10, 0f, 0f, 100f, float.MaxValue, 0f, out float ovLx, out float ovLy));
            Assert.AreEqual(0f, ovLx);
            Assert.AreEqual(0f, ovLy);
        }

        [Test]
        public void TryResolveGridDestination_WalkableHit_ReturnsCellCenterAndRespectsFlippedGy()
        {
            var nav = new WalkGridNavGraph(12, 8, 2.5f, 1f, (x, y) => true, (x, y) => 0, -10f, 20f);

            int[] testGx = { 0, 11, 5 };
            int[] testGy = { 0, 7, 2 };
            for (int i = 0; i < testGx.Length; i++)
            {
                int gx = testGx[i];
                int gy = testGy[i];
                float clickX = nav.CellCenterX(gx) + 0.7f;
                float clickZ = nav.CellCenterZ(gy) - 0.6f;

                Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav, clickX, clickZ, MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                    out float rx, out float rz));
                Assert.AreEqual(nav.CellCenterX(gx), rx, 1e-4);
                Assert.AreEqual(nav.CellCenterZ(gy), rz, 1e-4);
            }
        }

        [Test]
        public void TryResolveGridDestination_ObstacleSnapsToClosestEuclideanCellCenter()
        {
            const int w = 12;
            const int h = 10;
            const float tileSize = 2f;

            // Case 1: Blocked (5, 4) with all neighbors walkable; off-center click near east edge picks (6, 4) over (4, 3).
            var navOpen = new WalkGridNavGraph(w, h, tileSize, 1f, (x, y) => !(x == 5 && y == 4), (x, y) => 0, -4f, 10f);
            float eastEdgeX = navOpen.CellCenterX(5) + tileSize * 0.42f;
            float eastEdgeZ = navOpen.CellCenterZ(4) - tileSize * 0.05f;
            Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(navOpen, eastEdgeX, eastEdgeZ, 4, out float rx1, out float rz1));
            Assert.AreEqual(navOpen.CellCenterX(6), rx1, 1e-4);
            Assert.AreEqual(navOpen.CellCenterZ(4), rz1, 1e-4);

            // Case 2: Flipped gy check: click near north edge of blocked (5, 4) picks north (5, 3), not west (4, 4) or south (5, 5).
            float northEdgeX = navOpen.CellCenterX(5);
            float northEdgeZ = navOpen.CellCenterZ(4) + tileSize * 0.45f;
            Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(navOpen, northEdgeX, northEdgeZ, 4, out float rx2, out float rz2));
            Assert.AreEqual(navOpen.CellCenterX(5), rx2, 1e-4);
            Assert.AreEqual(navOpen.CellCenterZ(3), rz2, 1e-4);

            // Case 3: Diagonal (4, 3) vs orthogonal (5, 5) from center of blocked (5, 4): orthogonal is strictly closer.
            var navDiagVsOrtho = new WalkGridNavGraph(
                w, h, tileSize, 1f,
                (x, y) => (x == 4 && y == 3) || (x == 5 && y == 5),
                (x, y) => 0);
            Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(
                navDiagVsOrtho, navDiagVsOrtho.CellCenterX(5), navDiagVsOrtho.CellCenterZ(4), 2, out float rx3, out float rz3));
            Assert.AreEqual(navDiagVsOrtho.CellCenterX(5), rx3, 1e-4);
            Assert.AreEqual(navDiagVsOrtho.CellCenterZ(5), rz3, 1e-4);

            // Case 4: Ring 1 completely blocked, ring 2 north cell (5, 2) walkable.
            var navRing2 = new WalkGridNavGraph(
                w, h, tileSize, 1f,
                (x, y) => x == 5 && y == 2,
                (x, y) => 0);
            Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(
                navRing2, navRing2.CellCenterX(5), navRing2.CellCenterZ(4), 2, out float rx4, out float rz4));
            Assert.AreEqual(navRing2.CellCenterX(5), rx4, 1e-4);
            Assert.AreEqual(navRing2.CellCenterZ(2), rz4, 1e-4);

            // Case 5: Prop-blocked cell snaps to closest unblocked neighbor.
            var navProp = new WalkGridNavGraph(w, h, tileSize, 1f, (x, y) => true, (x, y) => 0);
            navProp.SetPropBlocked(5, 4, true);
            Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(
                navProp, navProp.CellCenterX(5) - 0.8f, navProp.CellCenterZ(4), 2, out float rx5, out float rz5));
            Assert.AreEqual(navProp.CellCenterX(4), rx5, 1e-4);
            Assert.AreEqual(navProp.CellCenterZ(4), rz5, 1e-4);

            // Case 6: Cross-ring true Euclidean nearest cell center.
            // Click near east-north corner of blocked (5, 4).
            // Ring-1 walkable cell (4, 5) is far SW; ring-2 walkable cell (7, 4) is strictly closer in world XZ.
            var navCrossRing = new WalkGridNavGraph(
                w, h, tileSize, 1f,
                (x, y) => (x == 4 && y == 5) || (x == 7 && y == 4),
                (x, y) => 0);
            float clickCrossX = navCrossRing.CellCenterX(5) + tileSize * 0.48f;
            float clickCrossZ = navCrossRing.CellCenterZ(4) + tileSize * 0.48f;
            Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(
                navCrossRing, clickCrossX, clickCrossZ, 3, out float rx6, out float rz6));
            Assert.AreEqual(navCrossRing.CellCenterX(7), rx6, 1e-4);
            Assert.AreEqual(navCrossRing.CellCenterZ(4), rz6, 1e-4);
        }

        [Test]
        public void TryResolveGridDestination_ObstacleTooFarOrZeroRadius_ReturnsFalse()
        {
            var nav = new WalkGridNavGraph(15, 15, 2f, 1f, (x, y) => x == 6 && y == 1, (x, y) => 0);
            float blockedX = nav.CellCenterX(6);
            float blockedZ = nav.CellCenterZ(6);

            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, blockedX, blockedZ, 4, out float outX, out float outZ));
            Assert.AreEqual(0f, outX);
            Assert.AreEqual(0f, outZ);

            Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(nav, blockedX, blockedZ, 5, out float foundX, out float foundZ));
            Assert.AreEqual(nav.CellCenterX(6), foundX, 1e-4);
            Assert.AreEqual(nav.CellCenterZ(1), foundZ, 1e-4);

            // Walkable hit still succeeds with snapRadiusCells == 0, blocked cell fails for 0 and negative radius.
            Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(nav, foundX, foundZ, 0, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, blockedX, blockedZ, 0, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, blockedX, blockedZ, -3, out _, out _));

            // Very large snapRadiusCells must stay bounded and resolve cleanly.
            Assert.IsTrue(MapDoubleClickWalkRules.TryResolveGridDestination(nav, blockedX, blockedZ, int.MaxValue, out float maxRx, out float maxRz));
            Assert.AreEqual(nav.CellCenterX(6), maxRx, 1e-4);
            Assert.AreEqual(nav.CellCenterZ(1), maxRz, 1e-4);
        }

        [Test]
        public void TryResolveGridDestination_OutOfBoundsNullAndInvalidInputs_ReturnFalse()
        {
            const float originX = -10f;
            const float originZ = 5f;
            const float tileSize = 2f;
            const int w = 10;
            const int h = 8;
            var nav = new WalkGridNavGraph(w, h, tileSize, 1f, (x, y) => true, (x, y) => 0, originX, originZ);

            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(null, 0f, 10f, 4, out _, out _));

            // Just outside all four grid borders (must NOT clamp to walkable border cells)
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, originX - 0.01f, originZ + tileSize, 4, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, originX + w * tileSize + 0.01f, originZ + tileSize, 4, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, originX + tileSize, originZ - 0.01f, 4, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, originX + tileSize, originZ + h * tileSize + 0.01f, 4, out _, out _));

            // Far out-of-bounds and huge finite values
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, -10000f, 10000f, 4, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, 1e30f, 10f, 4, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, 0f, -1e30f, 4, out _, out _));

            // Non-finite world coordinates
            float[] bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < bad.Length; i++)
            {
                Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, bad[i], originZ + tileSize, 4, out _, out _));
                Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nav, originX + tileSize, bad[i], 4, out _, out _));
            }

            // Degenerate nav graphs
            var zeroTile = new WalkGridNavGraph(4, 4, 0f, 1f, (x, y) => true, (x, y) => 0);
            var negTile = new WalkGridNavGraph(4, 4, -2f, 1f, (x, y) => true, (x, y) => 0);
            var nanTile = new WalkGridNavGraph(4, 4, float.NaN, 1f, (x, y) => true, (x, y) => 0);
            var infOrigin = new WalkGridNavGraph(4, 4, 2f, 1f, (x, y) => true, (x, y) => 0, float.PositiveInfinity, 0f);
            var zeroDim = new WalkGridNavGraph(0, 4, 2f, 1f, (x, y) => true, (x, y) => 0);
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(zeroTile, 1f, 1f, 4, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(negTile, 1f, 1f, 4, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(nanTile, 1f, 1f, 4, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(infOrigin, 1f, 1f, 4, out _, out _));
            Assert.IsFalse(MapDoubleClickWalkRules.TryResolveGridDestination(zeroDim, 1f, 1f, 4, out _, out _));
        }

        [Test]
        public void HasArrivedXZ_ThresholdEdgeCasesAndNonFiniteGuards()
        {
            float d = MapDoubleClickWalkRules.DefaultArrivalDistanceMeters;

            Assert.IsTrue(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, 0f, 0f, d));
            Assert.IsTrue(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, d, 0f, d));
            Assert.IsTrue(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, 0.39f, 0.52f, d)); // 3-4-5 right triangle == 0.65m
            Assert.IsTrue(MapDoubleClickWalkRules.HasArrivedXZ(120f, -80f, 120f + 0.64f, -80f, d));
            Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, 0.66f, 0f, d));
            Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(120f, -80f, 120f, -80f - 0.651f, d));

            // Minimum radius clamp (0.05m)
            Assert.IsTrue(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, 0.04f, 0f, 0f));
            Assert.IsTrue(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, 0.05f, 0f, -2f));
            Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, 0.051f, 0f, 0f));
            Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, 0.06f, 0f, -1f));

            // Large identical finite coords stay accurate without float32 overflow
            Assert.IsTrue(MapDoubleClickWalkRules.HasArrivedXZ(1e20f, -1e20f, 1e20f, -1e20f, d));
            Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(1e20f, 0f, 0f, 0f, d));

            // Non-finite guards on every parameter
            float[] bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < bad.Length; i++)
            {
                float b = bad[i];
                Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(b, 0f, 0f, 0f, d));
                Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(0f, b, 0f, 0f, d));
                Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, b, 0f, d));
                Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, 0f, b, d));
                Assert.IsFalse(MapDoubleClickWalkRules.HasArrivedXZ(0f, 0f, 0f, 0f, b));
            }
        }

        [Test]
        public void ComputeRouteChevronAngleDeg_CardinalDiagonalZeroLenAndNonFinite()
        {
            Assert.AreEqual(0.0, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, 0f, 10f), 1e-4);
            Assert.AreEqual(45.0, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, 10f, 10f), 1e-4);
            Assert.AreEqual(90.0, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, 10f, 0f), 1e-4);
            Assert.AreEqual(135.0, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, 10f, -10f), 1e-4);
            Assert.AreEqual(180.0, Math.Abs(MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, 0f, -10f)), 1e-4);
            Assert.AreEqual(-135.0, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, -10f, -10f), 1e-4);
            Assert.AreEqual(-90.0, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, -10f, 0f), 1e-4);
            Assert.AreEqual(-45.0, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, -10f, 10f), 1e-4);

            // Offset origin
            Assert.AreEqual(90.0, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(100f, -50f, 110f, -50f), 1e-4);

            // Zero-length and sub-threshold deltas
            Assert.AreEqual(0f, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(5f, 5f, 5f, 5f));
            Assert.AreEqual(0f, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, 0.0005f, 0.0005f));
            Assert.AreEqual(90.0, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, 0.002f, 0f), 1e-4);

            // Non-finite guards on every parameter
            float[] bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < bad.Length; i++)
            {
                float b = bad[i];
                Assert.AreEqual(0f, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(b, 0f, 1f, 0f));
                Assert.AreEqual(0f, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, b, 1f, 0f));
                Assert.AreEqual(0f, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, b, 0f));
                Assert.AreEqual(0f, MapDoubleClickWalkRules.ComputeRouteChevronAngleDeg(0f, 0f, 1f, b));
            }
        }
    }
}
