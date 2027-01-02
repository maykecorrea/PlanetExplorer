using System;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Regras geometricas puras (sem UnityEngine) para validacao de oclusao de linha de visao
    /// entre a camera inteligente e o ponto de mira do heroi.
    /// </summary>
    public static class SmartCameraOccluderMath
    {
        public const float HeroClearanceMeters = 0.65f;
        public const float MinForwardProjectionMeters = 0.45f;
        public const float ForwardCastRadiusMeters = 0.22f;
        public const float ReverseCastRadiusMeters = 0.20f;
        public const float BoundsPadMeters = 0.24f;
        public const float SkirtOverlapRadiusMeters = 2.4f;
        public const float MinValidHitDistanceMeters = 0.001f;

        private const float MinCameraDistanceMeters = 0.08f;
        private const float MaxDistanceToleranceMeters = 0.01f;
        private const float CameraBackfaceEpsilonMeters = 0.02f;
        private const float BoundsClearanceMarginMeters = 0.05f;
        private const float RayAxisParallelEpsilon = 1e-8f;

        public static float ComputeEffectiveHeroClearance(float camToHeroDistance)
        {
            if (camToHeroDistance <= MinCameraDistanceMeters || !IsFinite(camToHeroDistance))
            {
                return 0f;
            }

            return Math.Min(HeroClearanceMeters, camToHeroDistance * 0.45f);
        }

        public static float ComputeEffectiveMinForwardProjection(float camToHeroDistance)
        {
            if (camToHeroDistance <= MinCameraDistanceMeters || !IsFinite(camToHeroDistance))
            {
                return 0f;
            }

            return Math.Min(MinForwardProjectionMeters, camToHeroDistance * 0.35f);
        }

        public static bool IsValidSightlineHit(
            float heroAimX,
            float heroAimY,
            float heroAimZ,
            float camX,
            float camY,
            float camZ,
            float hitX,
            float hitY,
            float hitZ,
            float hitDistance,
            float castMaxDistance)
        {
            if (!IsFinite(heroAimX) || !IsFinite(heroAimY) || !IsFinite(heroAimZ) ||
                !IsFinite(camX) || !IsFinite(camY) || !IsFinite(camZ) ||
                !IsFinite(hitX) || !IsFinite(hitY) || !IsFinite(hitZ) ||
                !IsFinite(hitDistance) || !IsFinite(castMaxDistance))
            {
                return false;
            }

            if (hitDistance <= MinValidHitDistanceMeters || hitDistance > castMaxDistance + MaxDistanceToleranceMeters)
            {
                return false;
            }

            float toCamX = camX - heroAimX;
            float toCamY = camY - heroAimY;
            float toCamZ = camZ - heroAimZ;
            double distSq = (double)toCamX * toCamX + (double)toCamY * toCamY + (double)toCamZ * toCamZ;
            float dist = (float)Math.Sqrt(distSq);
            if (!IsFinite(dist) || dist <= MinCameraDistanceMeters)
            {
                return false;
            }

            float dirX = toCamX / dist;
            float dirY = toCamY / dist;
            float dirZ = toCamZ / dist;

            float forwardProj =
                (hitX - heroAimX) * dirX +
                (hitY - heroAimY) * dirY +
                (hitZ - heroAimZ) * dirZ;
            if (!IsFinite(forwardProj))
            {
                return false;
            }

            float minProj = ComputeEffectiveMinForwardProjection(dist);
            return forwardProj >= minProj && forwardProj <= dist - CameraBackfaceEpsilonMeters;
        }

        public static bool DoesBoundsOccludeSightline(
            float bMinX,
            float bMinY,
            float bMinZ,
            float bMaxX,
            float bMaxY,
            float bMaxZ,
            float boundsPad,
            float heroAimX,
            float heroAimY,
            float heroAimZ,
            float camX,
            float camY,
            float camZ)
        {
            if (!IsFinite(bMinX) || !IsFinite(bMinY) || !IsFinite(bMinZ) ||
                !IsFinite(bMaxX) || !IsFinite(bMaxY) || !IsFinite(bMaxZ) ||
                !IsFinite(boundsPad) ||
                !IsFinite(heroAimX) || !IsFinite(heroAimY) || !IsFinite(heroAimZ) ||
                !IsFinite(camX) || !IsFinite(camY) || !IsFinite(camZ))
            {
                return false;
            }

            float pad = Math.Max(0f, boundsPad);
            float minX = Math.Min(bMinX, bMaxX) - pad;
            float minY = Math.Min(bMinY, bMaxY) - pad;
            float minZ = Math.Min(bMinZ, bMaxZ) - pad;
            float maxX = Math.Max(bMinX, bMaxX) + pad;
            float maxY = Math.Max(bMinY, bMaxY) + pad;
            float maxZ = Math.Max(bMinZ, bMaxZ) + pad;

            if (!IsFinite(minX) || !IsFinite(minY) || !IsFinite(minZ) ||
                !IsFinite(maxX) || !IsFinite(maxY) || !IsFinite(maxZ))
            {
                return false;
            }

            if (camX >= minX && camX <= maxX &&
                camY >= minY && camY <= maxY &&
                camZ >= minZ && camZ <= maxZ)
            {
                return true;
            }

            float toHeroX = heroAimX - camX;
            float toHeroY = heroAimY - camY;
            float toHeroZ = heroAimZ - camZ;
            double distSq = (double)toHeroX * toHeroX + (double)toHeroY * toHeroY + (double)toHeroZ * toHeroZ;
            float dist = (float)Math.Sqrt(distSq);
            if (!IsFinite(dist))
            {
                return false;
            }

            float clearance = ComputeEffectiveHeroClearance(dist);
            if (dist <= clearance + BoundsClearanceMarginMeters)
            {
                return false;
            }

            float dirX = toHeroX / dist;
            float dirY = toHeroY / dist;
            float dirZ = toHeroZ / dist;

            float tMin = float.NegativeInfinity;
            float tMax = float.PositiveInfinity;

            if (!IntersectSlab(camX, dirX, minX, maxX, ref tMin, ref tMax) ||
                !IntersectSlab(camY, dirY, minY, maxY, ref tMin, ref tMax) ||
                !IntersectSlab(camZ, dirZ, minZ, maxZ, ref tMin, ref tMax))
            {
                return false;
            }

            if (tMax < 0f)
            {
                return false;
            }

            float hitFromCam = tMin >= 0f ? tMin : 0f;
            float distFromHero = dist - hitFromCam;
            return distFromHero >= clearance;
        }

        private static bool IntersectSlab(
            float origin,
            float dir,
            float min,
            float max,
            ref float tMin,
            ref float tMax)
        {
            if (Math.Abs(dir) < RayAxisParallelEpsilon)
            {
                return origin >= min && origin <= max;
            }

            float t1 = (min - origin) / dir;
            float t2 = (max - origin) / dir;
            if (t1 > t2)
            {
                float tmp = t1;
                t1 = t2;
                t2 = tmp;
            }

            tMin = Math.Max(tMin, t1);
            tMax = Math.Min(tMax, t2);
            return tMin <= tMax;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
