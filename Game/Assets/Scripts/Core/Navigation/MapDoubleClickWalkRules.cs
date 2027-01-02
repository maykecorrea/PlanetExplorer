using System;

namespace PlanetDiscover.Core.Navigation
{
    /// <summary>
    /// Regras puras (sem dependencia de UnityEngine) para projecao bidirecional
    /// do mapa expandido, resolucao segura de destino andavel no WalkGridNavGraph
    /// (respeitando gy = 0 no norte), chegada XZ e orientacao do chevron de rota.
    /// </summary>
    public static class MapDoubleClickWalkRules
    {
        public const int DefaultSnapRadiusCells = 4;
        public const float DefaultArrivalDistanceMeters = 0.65f;
        public const float UnreachableFlashSeconds = 1.8f;

        private const float MinPxPerCell = 0.01f;
        private const float MinArrivalDistanceMeters = 0.05f;
        private const double MinChevronDeltaSq = 1e-6;

        public static bool TryProjectExpandedLocalToWorld(
            float originX, float originZ, float tileSize,
            int width, int height,
            float panCellsX, float panCellsY,
            float pxPerCell,
            float localX, float localY,
            out float worldX, out float worldZ)
        {
            worldX = 0f;
            worldZ = 0f;

            if (!IsValidProjectionParams(originX, originZ, tileSize, width, height, panCellsX, panCellsY, pxPerCell)
                || !IsFinite(localX)
                || !IsFinite(localY))
            {
                return false;
            }

            float centerCellX = width * 0.5f + panCellsX;
            float centerCellY = height * 0.5f + panCellsY;
            float wx = originX + (centerCellX + localX / pxPerCell) * tileSize;
            float wz = originZ + (centerCellY + localY / pxPerCell) * tileSize;
            if (!IsFinite(wx) || !IsFinite(wz))
            {
                return false;
            }

            worldX = wx;
            worldZ = wz;
            return true;
        }

        public static bool TryProjectWorldToExpandedLocal(
            float originX, float originZ, float tileSize,
            int width, int height,
            float panCellsX, float panCellsY,
            float pxPerCell,
            float worldX, float worldZ,
            out float localX, out float localY)
        {
            localX = 0f;
            localY = 0f;

            if (!IsValidProjectionParams(originX, originZ, tileSize, width, height, panCellsX, panCellsY, pxPerCell)
                || !IsFinite(worldX)
                || !IsFinite(worldZ))
            {
                return false;
            }

            float centerCellX = width * 0.5f + panCellsX;
            float centerCellY = height * 0.5f + panCellsY;
            float cellX = (worldX - originX) / tileSize;
            float cellY = (worldZ - originZ) / tileSize;
            float lx = (cellX - centerCellX) * pxPerCell;
            float ly = (cellY - centerCellY) * pxPerCell;
            if (!IsFinite(lx) || !IsFinite(ly))
            {
                return false;
            }

            localX = lx;
            localY = ly;
            return true;
        }

        public static bool TryResolveGridDestination(
            WalkGridNavGraph nav,
            float worldX, float worldZ,
            int snapRadiusCells,
            out float resolvedWorldX, out float resolvedWorldZ)
        {
            resolvedWorldX = 0f;
            resolvedWorldZ = 0f;

            if (nav == null
                || !IsFinite(worldX)
                || !IsFinite(worldZ)
                || !IsFinite(nav.OriginX)
                || !IsFinite(nav.OriginZ)
                || !IsFinite(nav.TileSize)
                || nav.TileSize <= 0f
                || nav.Width <= 0
                || nav.Height <= 0)
            {
                return false;
            }

            // Rejeita coordenadas muito fora da grade antes de WorldToCell para evitar overflow em cast (int).
            double rawCellX = ((double)worldX - nav.OriginX) / nav.TileSize;
            double rawCellZ = ((double)worldZ - nav.OriginZ) / nav.TileSize;
            if (double.IsNaN(rawCellX)
                || double.IsInfinity(rawCellX)
                || double.IsNaN(rawCellZ)
                || double.IsInfinity(rawCellZ)
                || rawCellX < -1.0
                || rawCellX > nav.Width + 1.0
                || rawCellZ < -1.0
                || rawCellZ > nav.Height + 1.0)
            {
                return false;
            }

            if (!nav.WorldToCell(worldX, worldZ, out int gx, out int gy))
            {
                return false;
            }

            if (nav.IsWalkable(gx, gy))
            {
                resolvedWorldX = nav.CellCenterX(gx);
                resolvedWorldZ = nav.CellCenterZ(gy);
                return IsFinite(resolvedWorldX) && IsFinite(resolvedWorldZ);
            }

            int maxRadius = Math.Min(Math.Max(0, snapRadiusCells), Math.Max(nav.Width, nav.Height));
            if (maxRadius <= 0)
            {
                return false;
            }

            bool found = false;
            double bestDistSq = double.MaxValue;
            int bestX = gx;
            int bestY = gy;

            for (int r = 1; r <= maxRadius; r++)
            {
                if (found)
                {
                    double minPossibleDist = (r - 0.51) * nav.TileSize;
                    if (minPossibleDist > 0.0 && minPossibleDist * minPossibleDist > bestDistSq)
                    {
                        break;
                    }
                }

                int minX = Math.Max(0, gx - r);
                int maxX = Math.Min(nav.Width - 1, gx + r);
                int minY = Math.Max(0, gy - r);
                int maxY = Math.Min(nav.Height - 1, gy + r);

                for (int cy = minY; cy <= maxY; cy++)
                {
                    bool onYBorder = cy == gy - r || cy == gy + r;
                    for (int cx = minX; cx <= maxX; cx++)
                    {
                        if (!onYBorder && cx != gx - r && cx != gx + r)
                        {
                            continue;
                        }

                        if (!nav.IsWalkable(cx, cy))
                        {
                            continue;
                        }

                        // Usa CellCenterX/CellCenterZ diretamente para respeitar gy = 0 no norte.
                        float cellX = nav.CellCenterX(cx);
                        float cellZ = nav.CellCenterZ(cy);
                        double dx = (double)cellX - worldX;
                        double dz = (double)cellZ - worldZ;
                        double distSq = dx * dx + dz * dz;
                        if (!found || distSq < bestDistSq)
                        {
                            found = true;
                            bestDistSq = distSq;
                            bestX = cx;
                            bestY = cy;
                        }
                    }
                }
            }

            if (!found)
            {
                return false;
            }

            float rx = nav.CellCenterX(bestX);
            float rz = nav.CellCenterZ(bestY);
            if (!IsFinite(rx) || !IsFinite(rz))
            {
                return false;
            }

            resolvedWorldX = rx;
            resolvedWorldZ = rz;
            return true;
        }

        public static bool HasArrivedXZ(
            float heroX, float heroZ,
            float goalX, float goalZ,
            float arrivalDistanceMeters)
        {
            if (!IsFinite(heroX)
                || !IsFinite(heroZ)
                || !IsFinite(goalX)
                || !IsFinite(goalZ)
                || !IsFinite(arrivalDistanceMeters))
            {
                return false;
            }

            float r = Math.Max(MinArrivalDistanceMeters, arrivalDistanceMeters);
            double dx = (double)goalX - heroX;
            double dz = (double)goalZ - heroZ;
            double rDouble = r;
            return dx * dx + dz * dz <= rDouble * rDouble;
        }

        public static float ComputeRouteChevronAngleDeg(
            float fromLocalX, float fromLocalY,
            float toLocalX, float toLocalY)
        {
            if (!IsFinite(fromLocalX)
                || !IsFinite(fromLocalY)
                || !IsFinite(toLocalX)
                || !IsFinite(toLocalY))
            {
                return 0f;
            }

            double dx = (double)toLocalX - fromLocalX;
            double dy = (double)toLocalY - fromLocalY;
            double lenSq = dx * dx + dy * dy;
            if (double.IsNaN(lenSq) || lenSq < MinChevronDeltaSq)
            {
                return 0f;
            }

            return (float)(Math.Atan2(dx, dy) * (180.0 / Math.PI));
        }

        private static bool IsValidProjectionParams(
            float originX, float originZ, float tileSize,
            int width, int height,
            float panCellsX, float panCellsY,
            float pxPerCell)
        {
            return IsFinite(originX)
                && IsFinite(originZ)
                && IsFinite(tileSize)
                && IsFinite(panCellsX)
                && IsFinite(panCellsY)
                && IsFinite(pxPerCell)
                && tileSize > 0f
                && width > 0
                && height > 0
                && pxPerCell >= MinPxPerCell;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
