using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.FerrumIX
{
    /// <summary>
    /// Pure C# 9.0 volcanic caldera terrain sculpting and 6-layer soil splat rules
    /// for Fase 3 - Ferrum-IX (2000m x 2000m). Zero UnityEngine dependency.
    /// Preserves all walkable steel decks/roads, outer caldera frontier ring, lava/acid channels,
    /// South Civic Dome, Kargos Boss Arena, and negative open horizon borders.
    /// </summary>
    public static class FerrumIXTerrainSculptRules
    {
        public const int SoilLayerCount = 6;

        // Layer indices matching Mat_FerrumIX_VolcanicCaldera_AAA / PD_PlanetaryBiomeTerrainAAA.shader
        public const int LayerBasaltOre = 0;     // _Control0.r: mat_basalt_ore
        public const int LayerAshSoil = 1;       // _Control0.g: ground_soil
        public const int LayerScorchedPlaza = 2; // _Control0.b: mat_slate_armor
        public const int LayerCliffRock = 3;     // _Control0.a: ground_rock (auto triplanar on steep slopes)
        public const int LayerSulfuricMud = 4;   // _Control1.r: ground_mud
        public const int LayerSlagCrust = 5;     // _Control1.g: ground_terracotta

        // Habitat centers matching FerrumIXWorldData.GetPlanetaryHabitats()
        private const float SmokeX = -360f;
        private const float SmokeZ = 340f;
        private const float AshX = 20f;
        private const float AshZ = 380f;
        private const float GridX = 300f;
        private const float GridZ = 260f;
        private const float AqueductX = -160f;
        private const float AqueductZ = 40f;
        private const float DomeX = -320f;
        private const float DomeZ = -280f;
        private const float PitsX = 60f;
        private const float PitsZ = -360f;

        private const int SeedRidge = 3109;
        private const int SeedDune = 3517;
        private const int SeedSoil = 3877;
        private const int SeedVein = 4211;

        /// <summary>
        /// Wraps <see cref="FerrumIXWorldData.SampleTerrainVisualY"/> with subtle volcanic ridge
        /// and ash-dune micro-relief on non-walkable terrain while preserving all walkable decks,
        /// spiral roads, viaducts, outer frontier ring, lava/acid channels, South Dome plateau, Kargos Arena, and open borders.
        /// </summary>
        public static float SampleTerrainSculptedY(float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return 0f;

            float baseY = FerrumIXWorldData.SampleTerrainVisualY(x, z);

            // Hard channel and open-border invariants
            if (FerrumIXWorldData.IsMoltenLavaChannel(x, z) || FerrumIXWorldData.IsAcidTrench(x, z))
                return baseY;

            float absX = Math.Abs(x);
            float absZ = Math.Abs(z);
            if (absX >= 976f || absZ >= 976f)
                return baseY;

            // Preserve Kargos Arena + surrounding moat lip and South Civic Dome plateau
            if (PlanetaryHabitatSystem.InEllipse(
                x, z,
                FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ,
                FerrumIXWorldData.ArenaRadius + 24f, FerrumIXWorldData.ArenaRadius + 24f))
            {
                return baseY;
            }

            if (PlanetaryHabitatSystem.InEllipse(x, z, DomeX, DomeZ, 108f, 108f))
                return baseY;

            // Preserve Excavation Pits base clearance so terrain never clips the pit steel deck
            if (PlanetaryHabitatSystem.InEllipse(x, z, PitsX, PitsZ, 128f, 92f))
                return baseY;

            // Preserve all walkable steel decks, spiral roads, viaducts, and outer caldera frontier ring verbatim
            FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable)
                return baseY;

            // Smoothly taper relief down to zero near borders, channels, and protected plateaus
            float borderFade = 1f - Smoothstep(880f, 976f, Math.Max(absX, absZ));
            if (borderFade <= 0.001f)
                return baseY;

            float lavaEdge = DistanceToMoltenLavaEdge(x, z);
            float acidEdge = DistanceToAcidTrenchEdge(x, z);
            float channelFade = Smoothstep(2f, 20f, Math.Min(lavaEdge, acidEdge));
            if (channelFade <= 0.001f)
                return baseY;

            // Attenuate right beside walkable deck/road edges to prevent jagged clipping seams
            float edgeMargin = 8.5f;
            int clearNeighbors = 0;
            if (!IsWalkable(x + edgeMargin, z)) clearNeighbors++;
            if (!IsWalkable(x - edgeMargin, z)) clearNeighbors++;
            if (!IsWalkable(x, z + edgeMargin)) clearNeighbors++;
            if (!IsWalkable(x, z - edgeMargin)) clearNeighbors++;
            float deckFade = clearNeighbors * 0.25f;
            if (deckFade <= 0.001f)
                return baseY;

            // Smooth fade outside South Dome and Kargos moat apron
            float domeDist = EllipseNormalizedRadius(x, z, DomeX, DomeZ, 108f, 108f);
            float domeFade = Smoothstep(1.0f, 1.24f, domeDist);
            float arenaDist = Distance2(x, z, FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ);
            float arenaFade = Smoothstep(FerrumIXWorldData.ArenaRadius + 24f, FerrumIXWorldData.ArenaRadius + 46f, arenaDist);
            float pitDist = EllipseNormalizedRadius(x, z, PitsX, PitsZ, 128f, 92f);
            float pitFade = Smoothstep(1.0f, 1.22f, pitDist);

            float mask = borderFade * channelFade * deckFade * domeFade * arenaFade * pitFade;
            if (mask <= 0.001f)
                return baseY;

            // Volcanic basalt ridges + subtle directional magnetic ash dunes
            float ridged = SampleRidged2D(x * 0.017f, z * 0.017f, SeedRidge, 3);
            float microRock = (PlanetaryHabitatSystem.SampleFbm2D(x * 0.052f, z * 0.052f, SeedRidge + 41, 2) - 0.5f) * 1.15f;

            // Directional ash dunes strongest in the northern Magnetic Ash Desert
            float ashMask = Gaussian2D(x, z, AshX, AshZ, 185f, 130f);
            float dunePhase = (x * 0.048f + z * 0.088f)
                            + PlanetaryHabitatSystem.SampleFbm2D(x * 0.016f, z * 0.016f, SeedDune, 2) * 3.1f;
            float duneWave = (float)Math.Sin(dunePhase) * 0.5f + 0.5f;
            float ashDune = (duneWave * duneWave - 0.32f) * 2.2f * ashMask;

            float relief = (ridged * 2.9f - 0.7f + microRock) * (1f - ashMask * 0.45f) + ashDune;
            relief = Clamp(relief, -1.8f, 3.8f);

            float result = baseY + relief * mask;

            // Guarantee negative open border rim stays negative
            if (absX >= 965f || absZ >= 965f)
                result = Math.Min(result, -3.5f);

            return result;
        }

        /// <summary>
        /// Computes normalized 6-layer volcanic caldera splat weights plus acid wetness
        /// and molten iron fissure emissive mask.
        /// L0: Dark Basalt Ore | L1: Volcanic Ash Soil | L2: Scorched Steel/Gravel Plaza
        /// L3: Cliff Basalt Rock | L4: Sulfuric Wet Mud | L5: Scorched Terracotta Slag Crust
        /// </summary>
        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float heightY, float slope01)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return PlanetarySoilSample.CreateNormalized(1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);

            float h = IsFinite(heightY) ? heightY : 0f;
            float slope = Clamp01(IsFinite(slope01) ? slope01 : 0f);

            float lavaDist = DistanceToMoltenLavaEdge(x, z);
            float acidDist = DistanceToAcidTrenchEdge(x, z);
            bool inLava = lavaDist <= 0f;
            bool inAcid = acidDist <= 0f;

            float macroNoise = PlanetaryHabitatSystem.SampleFbm2D(x * 0.011f, z * 0.011f, SeedSoil, 3);
            float detailNoise = PlanetaryHabitatSystem.SampleFbm2D(x * 0.037f, z * 0.037f, SeedSoil + 19, 2);

            // Base Layer 0: Dark Basalt Ore across the caldera
            float w0 = 0.55f + macroNoise * 0.35f;

            // Layer 1: Volcanic Ash Soil (strong in north ash desert, upper NW slopes, and dune flats)
            float ashBelt = Gaussian2D(x, z, AshX, AshZ, 195f, 125f);
            float northHighland = Smoothstep(10f, 22f, h) * 0.65f;
            float w1 = (ashBelt * 1.45f + northHighland + Math.Max(0f, detailNoise - 0.35f) * 0.65f)
                     * (1f - Smoothstep(0.32f, 0.62f, slope));

            // Layer 2: Scorched Steel/Gravel Plaza aprons around all 7 industrial habitats, roads & causeways
            // (Keep the raw Outer Caldera Frontier Ring primarily basalt, ash & slag instead of uniform plaza slate.)
            bool onInnerPlaza = FerrumIXWorldData.IsOnInnerDeckOrRoad(x, z) || FerrumIXWorldData.IsOnOuterCauseway(x, z);
            float habApron = ComputeIndustrialApronFactor(x, z);
            float w2 = (onInnerPlaza ? 1.15f : habApron * 0.92f)
                     * (1f - Smoothstep(0.28f, 0.52f, slope));
            // Keep civic dome floor slightly cleaner slate/gravel
            float domeInterior = 1f - Smoothstep(0.65f, 1.15f, EllipseNormalizedRadius(x, z, DomeX, DomeZ, 94f, 94f));
            w2 += domeInterior * 0.72f;

            // Layer 3: Cliff Basalt Rock (automatic triplanar projection on steep slopes)
            float slopeMask = Smoothstep(0.16f, 0.48f, slope);
            float w3 = slopeMask * 2.85f + Smoothstep(0.45f, 0.72f, slope) * 1.4f;

            // Layer 4: Sulfuric Wet Mud around acid trenches & South Excavation Pit floor
            float acidBank = 1f - Smoothstep(-2f, 28f, acidDist);
            float pitBasin = Gaussian2D(x, z, PitsX, PitsZ, 118f, 76f) * 0.42f;
            float w4 = (inAcid ? 2.4f : acidBank * 1.75f + pitBasin * (0.65f + detailNoise * 0.5f));

            // Layer 5: Scorched Terracotta Slag Crust near molten iron rivers & Kargos Caldera
            float lavaBank = 1f - Smoothstep(-2f, 34f, lavaDist);
            float calderaHeat = Gaussian2D(
                x, z,
                FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ,
                148f, 148f);
            float aqueductHeat = Gaussian2D(x, z, AqueductX, AqueductZ, 145f, 105f);
            float w5 = (inLava ? 2.6f : lavaBank * 1.85f)
                     + calderaHeat * 0.95f
                     + aqueductHeat * 0.52f
                     + Math.Max(0f, macroNoise - 0.52f) * 0.45f;

            // Inside lava channel emphasize slag crust; inside acid trench emphasize sulfuric mud
            if (inLava)
            {
                w1 *= 0.08f;
                w2 *= 0.05f;
                w4 *= 0.12f;
            }
            if (inAcid)
            {
                w1 *= 0.10f;
                w2 *= 0.08f;
                w5 *= 0.12f;
            }

            // Wetness mask: wet glistening mud along acid trenches, damp condensate near South Dome
            float acidWet = inAcid ? 0.95f : (1f - Smoothstep(0f, 22f, acidDist)) * 0.78f;
            float pitWet = Gaussian2D(x, z, PitsX, PitsZ, 95f, 65f) * 0.24f;
            float domeCondensate = Gaussian2D(x, z, DomeX, DomeZ, 96f, 96f) * 0.14f;
            float heatDry = inLava ? 1f : (1f - Smoothstep(0f, 24f, lavaDist)) * 0.9f;
            float wetness01 = Clamp01((acidWet + pitWet + domeCondensate) * (1f - heatDry));

            // Emissive mask: fiery molten iron veins inside lava channels and cracking out along banks
            float veinRidge = SampleRidged2D(x * 0.055f, z * 0.055f, SeedVein, 3);
            float veinFine = SampleRidged2D(x * 0.115f + 7.4f, z * 0.115f - 4.2f, SeedVein + 13, 2);
            float crispVein = Smoothstep(0.56f, 0.88f, veinRidge * 0.72f + veinFine * 0.28f);

            float emissive01 = 0f;
            if (inLava)
            {
                emissive01 = 0.68f + crispVein * 0.32f;
            }
            else if (!inAcid)
            {
                float bankGlow = (1f - Smoothstep(0f, 26f, lavaDist)) * (0.28f + crispVein * 0.72f);
                float calderaCracks = calderaHeat * crispVein * 0.62f;
                float pressureSparks = Gaussian2D(x, z, GridX, GridZ, 98f, 98f)
                                     * Smoothstep(0.76f, 0.94f, veinFine) * 0.28f;
                emissive01 = Clamp01(Math.Max(bankGlow * 0.92f, calderaCracks) + pressureSparks);
            }

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness01, emissive01);
        }

        private static float ComputeIndustrialApronFactor(float x, float z)
        {
            float d = 0f;
            d = Math.Max(d, 1f - Smoothstep(0.85f, 1.32f, EllipseNormalizedRadius(x, z, SmokeX, SmokeZ, 82f, 82f)));
            d = Math.Max(d, 1f - Smoothstep(0.85f, 1.28f, EllipseNormalizedRadius(x, z, GridX, GridZ, 102f, 102f)));
            d = Math.Max(d, 1f - Smoothstep(0.85f, 1.28f, EllipseNormalizedRadius(x, z, AqueductX, AqueductZ, 114f, 88f)));
            d = Math.Max(d, 1f - Smoothstep(0.85f, 1.28f, EllipseNormalizedRadius(x, z, PitsX, PitsZ, 118f, 82f)));
            d = Math.Max(d, 1f - Smoothstep(0.85f, 1.30f, EllipseNormalizedRadius(x, z,
                FerrumIXWorldData.AntechamberCenterX, FerrumIXWorldData.AntechamberCenterZ, 52f, 48f)));
            d = Math.Max(d, 1f - Smoothstep(0.90f, 1.25f, EllipseNormalizedRadius(x, z,
                FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ,
                FerrumIXWorldData.ArenaRadius + 4f, FerrumIXWorldData.ArenaRadius + 4f)));
            return d;
        }

        private static float DistanceToMoltenLavaEdge(float x, float z)
        {
            // Circular moat ring around Kargos Caldera (ArenaRadius + 2 .. ArenaRadius + 46)
            float distA = Distance2(x, z, FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ);
            float innerR = FerrumIXWorldData.ArenaRadius + 2f;
            float outerR = FerrumIXWorldData.ArenaRadius + 46f;
            float dMoat;
            if (distA < innerR) dMoat = innerR - distA;
            else if (distA > outerR) dMoat = distA - outerR;
            else dMoat = -Math.Min(distA - innerR, outerR - distA);

            float dMain1 = PlanetaryHabitatSystem.DistanceToSegment(x, z, -260f, 215f, 185f, 65f) - 28f;
            float dMain2 = PlanetaryHabitatSystem.DistanceToSegment(x, z, 185f, 65f, 390f, -60f) - 26f;
            float dSouth = PlanetaryHabitatSystem.DistanceToSegment(x, z, -120f, -150f, 210f, -195f) - 32f;

            return Math.Min(Math.Min(dMoat, dMain1), Math.Min(dMain2, dSouth));
        }

        private static float DistanceToAcidTrenchEdge(float x, float z)
        {
            float dNorth = PlanetaryHabitatSystem.DistanceToSegment(x, z, -445f, -185f, -205f, -165f) - 18f;
            float dSouth = PlanetaryHabitatSystem.DistanceToSegment(x, z, -445f, -370f, -185f, -395f) - 18f;
            float dPit = SignedDistanceToEllipse(x, z, -40f, -430f, 75f, 22f);

            return Math.Min(Math.Min(dNorth, dSouth), dPit);
        }

        private static bool IsWalkable(float x, float z)
        {
            FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable;
        }

        private static float SampleRidged2D(float x, float z, int seed, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = PlanetaryHabitatSystem.SampleFbm2D(x * freq, z * freq, seed + i * 31, 1);
                float r = 1f - Math.Abs(n * 2f - 1f);
                sum += r * r * amp;
                norm += amp;
                freq *= 2.04f;
                amp *= 0.5f;
            }
            return norm > 1e-6f ? sum / norm : 0f;
        }

        private static float SignedDistanceToEllipse(float x, float z, float cx, float cz, float rx, float rz)
        {
            float dx = x - cx;
            float dz = z - cz;
            float nx = dx / rx;
            float nz = dz / rz;
            float k0 = (float)Math.Sqrt(nx * nx + nz * nz);
            if (k0 < 1e-5f) return -Math.Min(rx, rz);
            float gx = dx / (rx * rx);
            float gz = dz / (rz * rz);
            float gradLen = (float)Math.Sqrt(gx * gx + gz * gz);
            if (gradLen < 1e-6f) return (k0 - 1f) * Math.Min(rx, rz);
            return (k0 * (k0 - 1f)) / gradLen;
        }

        private static float EllipseNormalizedRadius(float x, float z, float cx, float cz, float rx, float rz)
        {
            float nx = (x - cx) / rx;
            float nz = (z - cz) / rz;
            return (float)Math.Sqrt(nx * nx + nz * nz);
        }

        private static float Gaussian2D(float x, float z, float cx, float cz, float sx, float sz)
        {
            float dx = (x - cx) / sx;
            float dz = (z - cz) / sz;
            return (float)Math.Exp(-(dx * dx + dz * dz));
        }

        private static float Distance2(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float Smoothstep(float edge0, float edge1, float value)
        {
            float span = edge1 - edge0;
            if (Math.Abs(span) < 1e-6f) return value >= edge1 ? 1f : 0f;
            float t = Clamp01((value - edge0) / span);
            return t * t * (3f - 2f * t);
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static float Clamp01(float value) => value < 0f ? 0f : (value > 1f ? 1f : value);

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
