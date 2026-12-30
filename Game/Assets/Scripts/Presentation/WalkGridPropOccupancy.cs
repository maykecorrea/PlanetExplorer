using System;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Marca na malha de navegação as células ocupadas por props sólidos, para o A* do
    /// clique-para-mover e a IA contornarem em vez de travar.
    /// Células de MeshCollider não-convexo (ex.: arcos e passagens abertas) só bloqueiam
    /// binariamente se a cápsula do herói no <b>centro</b> colidir (ou se um prop cobrir
    /// quase todo o interior de células largas &gt;= 2,2 m); além disso, preenche o mapa
    /// contínuo de folga (<see cref="WalkGridNavGraph.SetPropClearance"/>) via sondagem
    /// concêntrica multi-raio (1,80 m → 1,35 m → 0,90 m → 0,55 m → raio do herói) para
    /// que monstros largos desviem de obstáculos descentrados sem fechar vãos de 1 célula.
    /// </summary>
    public static class WalkGridPropOccupancy
    {
        private const float WideTileThresholdMeters = 2.2f;
        private const float WideTileInnerOffsetFactor = 0.22f;
        private const float ClearanceRadiusMax = 1.80f;
        private const float ClearanceRadiusWide = 1.35f;
        private const float ClearanceRadiusMedium = 0.90f;
        private const float ClearanceRadiusTight = 0.55f;

        public static void Refresh(WalkGridNavGraph nav, params Transform[] ignore)
        {
            Refresh(nav, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                CharacterCollisionSweep.DefaultMaxStepUpMeters, (Func<float, float, float>)null, ignore);
        }

        public static void Refresh(
            WalkGridNavGraph nav, Func<float, float, float> sampleGroundY,
            params Transform[] ignore)
        {
            Refresh(nav, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                CharacterCollisionSweep.DefaultMaxStepUpMeters, sampleGroundY, ignore);
        }

        public static void Refresh(
            WalkGridNavGraph nav, float heroRadius, float heroHeight, float maxStepUp,
            params Transform[] ignore)
        {
            Refresh(nav, heroRadius, heroHeight, maxStepUp, (Func<float, float, float>)null, ignore);
        }

        public static void Refresh(
            WalkGridNavGraph nav, float heroRadius, float heroHeight, float maxStepUp,
            Func<float, float, float> sampleGroundY, params Transform[] ignore)
        {
            if (nav == null) return;
            nav.ClearPropBlocks();
            Physics.SyncTransforms();

            float probeRadius = Mathf.Max(0.05f, heroRadius);
            bool wideTiles = nav.TileSize >= WideTileThresholdMeters;
            bool wideCheckCanSkipWhenMaxClear =
                !wideTiles ||
                (sampleGroundY == null && maxStepUp >= 0.40f &&
                 nav.TileSize * WideTileInnerOffsetFactor + probeRadius <= ClearanceRadiusMax);

            for (int gy = 0; gy < nav.Height; gy++)
            {
                for (int gx = 0; gx < nav.Width; gx++)
                {
                    if (!nav.IsTerrainWalkable(gx, gy)) continue;

                    float cx = nav.CellCenterX(gx);
                    float cz = nav.CellCenterZ(gy);
                    float groundY = ResolveGroundY(nav, gx, gy, cx, cz, sampleGroundY);
                    Vector3 center = new Vector3(cx, groundY, cz);

                    if (CharacterCollisionSweep.IsBlockedAt(
                            center, groundY, probeRadius, heroHeight, maxStepUp, ignore))
                    {
                        nav.SetPropBlocked(gx, gy, true);
                        nav.SetPropClearance(gx, gy, 0f);
                        continue;
                    }

                    bool clearAtMax = probeRadius < ClearanceRadiusMax &&
                        !CharacterCollisionSweep.IsBlockedAt(
                            center, groundY, ClearanceRadiusMax, heroHeight, maxStepUp, ignore);

                    if (wideTiles && !(clearAtMax && wideCheckCanSkipWhenMaxClear) &&
                        IsWideTileInteriorBlocked(
                            nav, gx, gy, cx, cz, probeRadius, heroHeight, maxStepUp, sampleGroundY, ignore))
                    {
                        nav.SetPropBlocked(gx, gy, true);
                        nav.SetPropClearance(gx, gy, 0f);
                        continue;
                    }

                    float clearance;
                    if (probeRadius >= ClearanceRadiusMax)
                    {
                        clearance = probeRadius;
                    }
                    else if (clearAtMax)
                    {
                        clearance = ClearanceRadiusMax;
                    }
                    else if (probeRadius < ClearanceRadiusWide &&
                             !CharacterCollisionSweep.IsBlockedAt(
                                 center, groundY, ClearanceRadiusWide, heroHeight, maxStepUp, ignore))
                    {
                        clearance = ClearanceRadiusWide;
                    }
                    else if (probeRadius < ClearanceRadiusMedium &&
                             !CharacterCollisionSweep.IsBlockedAt(
                                 center, groundY, ClearanceRadiusMedium, heroHeight, maxStepUp, ignore))
                    {
                        clearance = ClearanceRadiusMedium;
                    }
                    else if (probeRadius < ClearanceRadiusTight &&
                             !CharacterCollisionSweep.IsBlockedAt(
                                 center, groundY, ClearanceRadiusTight, heroHeight, maxStepUp, ignore))
                    {
                        clearance = ClearanceRadiusTight;
                    }
                    else
                    {
                        clearance = probeRadius;
                    }

                    nav.SetPropClearance(gx, gy, clearance);
                }
            }
        }

        private static float ResolveGroundY(
            WalkGridNavGraph nav, int gx, int gy, float wx, float wz,
            Func<float, float, float> sampleGroundY)
        {
            float groundY = nav.CellWorldY(gx, gy);
            if (sampleGroundY != null)
            {
                float sampledY = sampleGroundY(wx, wz);
                if (!float.IsNaN(sampledY) && !float.IsInfinity(sampledY))
                    groundY = sampledY;
            }
            return groundY;
        }

        private static bool IsWideTileInteriorBlocked(
            WalkGridNavGraph nav,
            int gx,
            int gy,
            float cx,
            float cz,
            float probeRadius,
            float heroHeight,
            float maxStepUp,
            Func<float, float, float> sampleGroundY,
            Transform[] ignore)
        {
            float offset = nav.TileSize * WideTileInnerOffsetFactor;
            int blockedCount = 0;

            for (int i = 0; i < 4; i++)
            {
                float px = cx;
                float pz = cz;
                if (i == 0) px += offset;
                else if (i == 1) px -= offset;
                else if (i == 2) pz += offset;
                else pz -= offset;

                float subGroundY = ResolveGroundY(nav, gx, gy, px, pz, sampleGroundY);
                Vector3 subCenter = new Vector3(px, subGroundY, pz);
                if (CharacterCollisionSweep.IsBlockedAt(
                        subCenter, subGroundY, probeRadius, heroHeight, maxStepUp, ignore))
                {
                    blockedCount++;
                    if (blockedCount >= 3) return true;
                }
                else
                {
                    int remaining = 3 - i;
                    if (blockedCount + remaining < 3) return false;
                }
            }

            return false;
        }
    }
}
