using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.SelvaVyr
{
    /// <summary>
    /// Pure C# 9.0 (zero UnityEngine) terrain sculpting and 6-layer PBR soil blending rules
    /// for <b>Fase 6 -- Selva Venenosa de Vyr</b> (2000m x 2000m two-tier wetland delta, canopy, and outer jungle ring).
    /// </summary>
    public static class SelvaVyrTerrainSculptRules
    {
        // Off-path wetland sculpt amplitudes
        private const float HummockAmp = 1.65f;
        private const float KnollAmp = 1.85f;
        private const float RootRidgeAmp = 0.95f;

        // Island footprints matching SelvaVyrWorldData.SampleWalkableFloorY exactly
        private const float DeltaRadius = 94f;
        private const float MangroveRadius = 96f;
        private const float MushroomRadiusX = 92f;
        private const float MushroomRadiusZ = 108f;
        private const float NurseryRadiusX = 92f;
        private const float NurseryRadiusZ = 108f;
        private const float SpringRadius = 90f;
        private const float AntechamberRadius = 48f;

        private const float SculptFadeMargin = 16f;

        private struct BridgeSegment
        {
            public readonly float Ax;
            public readonly float Az;
            public readonly float Bx;
            public readonly float Bz;
            public readonly float HalfWidth;

            public BridgeSegment(float ax, float az, float bx, float bz, float halfWidth)
            {
                Ax = ax;
                Az = az;
                Bx = bx;
                Bz = bz;
                HalfWidth = halfWidth;
            }
        }

        // All 7 Level-1 perimeter root bridges + 6 SkyRamps + 4 broad outer N/S/E/W root trails (+ NW Spring connector)
        private static readonly BridgeSegment[] s_protectedCorridors = new BridgeSegment[]
        {
            // Level-1 perimeter root bridges
            new BridgeSegment(-238f, -342f, 196f, -300f, 17f), // SW Delta <-> SE Mangrove
            new BridgeSegment(-330f, -276f, -348f, -54f, 17f), // SW Delta <-> W Mushrooms
            new BridgeSegment(298f, -204f, 336f, -18f, 17f),   // SE Mangrove <-> E Nursery
            new BridgeSegment(-342f, 134f, -296f, 228f, 17f),  // W Mushrooms <-> NW Spring
            new BridgeSegment(-198f, 298f, 22f, 264f, 17f),    // NW Spring <-> N Antechamber
            new BridgeSegment(266f, 138f, 96f, 238f, 17f),     // E Nursery <-> N Antechamber
            new BridgeSegment(60f, 296f, 60f, 326f, 19f),      // N Antechamber <-> Arena (barrier gate)

            // 6 SkyRamps connecting Level 1 -> Level 2 (Canopy at Y=+18m)
            new BridgeSegment(-246f, -298f, -72f, -68f, 16f),  // SW Delta -> Canopy
            new BridgeSegment(206f, -220f, 72f, -68f, 15f),    // SE Mangrove -> Canopy
            new BridgeSegment(-266f, 26f, -98f, 10f, 15f),     // W Mushrooms -> Canopy
            new BridgeSegment(258f, 60f, 98f, 22f, 15f),       // E Nursery -> Canopy
            new BridgeSegment(-212f, 244f, -66f, 76f, 15f),    // NW Spring -> Canopy
            new BridgeSegment(44f, 218f, 22f, 96f, 16f),       // N Antechamber -> Canopy

            // Outer 2000m broad root highways (N/S/E/W out to +-980m) + NW Spring connector
            new BridgeSegment(
                SelvaVyrWorldData.TrailNorthConnectorAx, SelvaVyrWorldData.TrailNorthConnectorAz,
                SelvaVyrWorldData.TrailNorthConnectorBx, SelvaVyrWorldData.TrailNorthConnectorBz,
                SelvaVyrWorldData.TrailNorthConnectorHalfWidth),
            new BridgeSegment(
                SelvaVyrWorldData.TrailNorthAx, SelvaVyrWorldData.TrailNorthAz,
                SelvaVyrWorldData.TrailNorthBx, SelvaVyrWorldData.TrailNorthBz,
                SelvaVyrWorldData.OuterTrailHalfWidth),
            new BridgeSegment(
                SelvaVyrWorldData.TrailSouthAx, SelvaVyrWorldData.TrailSouthAz,
                SelvaVyrWorldData.TrailSouthBx, SelvaVyrWorldData.TrailSouthBz,
                SelvaVyrWorldData.OuterTrailHalfWidth),
            new BridgeSegment(
                SelvaVyrWorldData.TrailEastAx, SelvaVyrWorldData.TrailEastAz,
                SelvaVyrWorldData.TrailEastBx, SelvaVyrWorldData.TrailEastBz,
                SelvaVyrWorldData.OuterTrailHalfWidth),
            new BridgeSegment(
                SelvaVyrWorldData.TrailWestAx, SelvaVyrWorldData.TrailWestAz,
                SelvaVyrWorldData.TrailWestBx, SelvaVyrWorldData.TrailWestBz,
                SelvaVyrWorldData.OuterTrailHalfWidth),
        };

        /// <summary>
        /// Wraps <see cref="SelvaVyrWorldData.SampleTerrainVisualY"/>, adding organic wetland bank
        /// hummocks, mossy knolls, and stepped root-delta ridges off walkable paths while keeping
        /// <b>exact delta == 0</b> on all walkable islands, bridges, canopy ramps, outer canopy ring,
        /// outer N/S/E/W root trails, boss arena, and preserving acid water channel depths.
        /// </summary>
        public static float SampleTerrainSculptedY(float x, float z)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);

            float baseY = SelvaVyrWorldData.SampleTerrainVisualY(sx, sz);

            // Preserve acid water river/lagoon channel depths verbatim
            if (SelvaVyrWorldData.IsVenomLagoonOrGorge(sx, sz))
                return baseY;

            // Preserve exact base elevation on every walkable surface (inner + outer canopy ring + 4 outer root trails)
            float offPathMask = ComputeOffPathSculptMask(sx, sz);
            if (offPathMask <= 0.0001f)
                return baseY;

            float r = (float)Math.Sqrt(sx * sx + sz * sz);

            // 1. Organic wetland bank hummocks (mid-wavelength rounded peat mounds)
            float fbmHummock = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.017f + 5.1f, sz * 0.017f - 3.7f, seed: 6011, octaves: 3);
            float hummock = (float)Math.Sin(sx * 0.042 + fbmHummock * 2.4) * (float)Math.Cos(sz * 0.039 - fbmHummock * 1.9);
            float hummockDelta = hummock * HummockAmp * (0.55f + 0.45f * fbmHummock);

            // 2. Mossy forest knolls rising gently away from acid lagoons
            float fbmKnoll = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.0095f - 11.4f, sz * 0.0095f + 8.3f, seed: 6067, octaves: 4);
            float knollPeak = Smoothstep(0.46f, 0.86f, fbmKnoll);
            float knollDelta = knollPeak * knollPeak * KnollAmp * 1.45f - (1f - knollPeak) * 0.25f;

            // 3. Stepped root-delta ridges radiating outward across the outer jungle floor
            double angle = Math.Atan2(sz, sx);
            double ridgeWave = Math.Sin(r * 0.052 + Math.Sin(angle * 5.0) * 1.35 + (fbmKnoll - 0.5) * 2.0);
            float steppedRidge = ((float)Math.Tanh(ridgeWave * 2.25) * 0.72f + (float)ridgeWave * 0.28f) * RootRidgeAmp;

            // Fade smoothly before the open 2000m horizon drop past +-910..992m
            float maxAbs = Math.Max(Math.Abs(sx), Math.Abs(sz));
            float outerAtten = 1f - Smoothstep(910f, 992f, maxAbs);

            float delta = (hummockDelta + knollDelta + steppedRidge) * offPathMask * outerAtten;
            float y = baseY + delta;

            // Ensure outer corners stay strictly open (< 0m) matching SelvaVyr 2000m open-border invariant
            if (maxAbs > 980f)
                y = Math.Min(y, baseY);

            return SafeFinite(y, baseY);
        }

        /// <summary>
        /// Computes normalized 6-layer tropical-wetland soil blend weights plus acid-shore wetness
        /// and bioluminescent jade-amber spore vein emissivity:
        /// L0 = Rich Jungle Mud (<c>ground_mud</c>),
        /// L1 = Mossy Forest Floor (<c>ground_grass</c>),
        /// L2 = Root-Soil (<c>ground_soil</c>),
        /// L3 = Steep Rocky Cliff (<c>ground_rock</c>, triplanar),
        /// L4 = Bioluminescent Spore-Vein Stone (<c>ground_pbr_03_crystal_vein_bedrock</c>),
        /// L5 = Sandy Delta Bank (<c>ground_sand</c>).
        /// </summary>
        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float heightY, float slope01)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);
            float h = SafeFinite(heightY, -2.6f);
            float slope = Clamp01(SafeFinite(slope01, 0f));

            float r = (float)Math.Sqrt(sx * sx + sz * sz);
            float fbmMacro = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.0085f, sz * 0.0085f, seed: 6101, octaves: 3);
            float fbmDetail = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.024f + 19.3f, sz * 0.024f - 14.7f, seed: 6173, octaves: 3);
            float fbmVein = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.032f - 7.1f, sz * 0.032f + 22.9f, seed: 6229, octaves: 2);

            bool inLagoon = SelvaVyrWorldData.IsVenomLagoonOrGorge(sx, sz);
            bool inAcidPool = SelvaVyrWorldData.IsSurfaceAcidVenomPool(sx, sz);
            float shoreMask = ComputeAcidShoreMask(sx, sz, r);

            // Habitat proximity weights
            float deltaMask = RadialInfluence(sx, sz, SelvaVyrWorldData.DeltaCenterX, SelvaVyrWorldData.DeltaCenterZ, 60f, 145f);
            float mangroveMask = RadialInfluence(sx, sz, SelvaVyrWorldData.MangroveCenterX, SelvaVyrWorldData.MangroveCenterZ, 62f, 150f);
            float mushroomMask = RadialInfluence(sx, sz, SelvaVyrWorldData.MushroomCenterX, SelvaVyrWorldData.MushroomCenterZ, 66f, 156f);
            float nurseryMask = RadialInfluence(sx, sz, SelvaVyrWorldData.NurseryCenterX, SelvaVyrWorldData.NurseryCenterZ, 66f, 158f);
            float springMask = RadialInfluence(sx, sz, SelvaVyrWorldData.SpringCenterX, SelvaVyrWorldData.SpringCenterZ, 60f, 142f);
            float arenaMask = RadialInfluence(sx, sz, SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ, 48f, 138f);
            float canopyRingMask = BandMask(r, 98f, 38f);

            // L0: Rich Jungle Mud (low wetlands, lagoon beds, mangrove floor, outer damp canopy floor)
            float lowWet = 1f - Smoothstep(-4.8f, -1.2f, h);
            float outerRingMask = BandMask(r, 720f, 220f);
            float w0 = 0.45f
                     + lowWet * 0.85f
                     + mangroveMask * 0.65f
                     + (inLagoon ? 0.55f : 0f)
                     + outerRingMask * 0.25f
                     + (1f - fbmMacro) * 0.35f;

            // L1: Mossy Forest Floor (dominant lush knolls, mushrooms, spring, delta uplands, outer canopy ring)
            float knollMoss = Smoothstep(-2.4f, 0.4f, h);
            float w1 = 0.42f
                     + knollMoss * 0.90f
                     + mushroomMask * 0.72f
                     + springMask * 0.60f
                     + outerRingMask * 0.42f
                     + fbmMacro * 0.45f;

            // L2: Root-Soil (bridge abutments, canopy projection, root ridges, dredge approach, outer root highways)
            float corridorProximity = ComputeCorridorProximityMask(sx, sz, 28f);
            float ridgeCrest = Smoothstep(0.54f, 0.82f, fbmDetail);
            float w2 = 0.16f
                     + corridorProximity * 0.88f
                     + canopyRingMask * 0.68f
                     + ridgeCrest * 0.48f
                     + arenaMask * 0.38f;

            // L3: Steep Rocky Cliff (strongly slope-driven for shader triplanar projection + outer ridge rim 940..1000m)
            float outerCliff = Smoothstep(895f, 985f, Math.Max(Math.Abs(sx), Math.Abs(sz)));
            float ridgeRimCliff = Smoothstep(SelvaVyrWorldData.OuterRingOuterRadius, 962f, r);
            float w3 = Smoothstep(0.14f, 0.48f, slope) * 2.55f
                     + Smoothstep(0.06f, 0.22f, slope) * 0.42f * fbmDetail
                     + outerCliff * 0.35f
                     + ridgeRimCliff * 0.65f;

            // L4: Bioluminescent Spore-Vein Stone (nursery, acid pools, spore seams, arena moat rim, outer canopy veins)
            float veinPocket = Smoothstep(0.52f, 0.80f, fbmVein);
            float w4 = nurseryMask * 0.82f
                     + arenaMask * 0.62f
                     + (inAcidPool ? 0.95f : 0f)
                     + veinPocket * (0.68f + outerRingMask * 0.22f)
                     + (inLagoon ? 0.35f : 0f);

            // L5: Sandy Delta Bank (acid river margins, central lagoon shore, spore delta SW banks)
            float w5 = shoreMask * 1.15f
                     + deltaMask * 0.65f * (1f - Smoothstep(0.20f, 0.50f, slope))
                     + springMask * 0.28f * shoreMask;

            // Keep steep cliff rock crisp via triplanar L3
            float flatKeep = 1f - Smoothstep(0.30f, 0.62f, slope) * 0.78f;
            w0 *= flatKeep;
            w1 *= flatKeep;
            w2 *= flatKeep;
            w5 *= flatKeep;

            // Wetness01: high along acid water rivers, central lagoon, spore delta shores & acid pools
            float elevationWet = 1f - Smoothstep(-5.6f, -1.6f, h);
            float wetRaw = Math.Max(
                inLagoon ? 0.95f : 0f,
                Math.Max(
                    inAcidPool ? 0.98f : 0f,
                    Math.Max(
                        shoreMask * 0.88f,
                        Math.Max(
                            elevationWet * 0.74f,
                            Math.Max(mangroveMask * 0.48f, deltaMask * 0.44f)))));
            float puddleWet = Smoothstep(0.56f, 0.82f, fbmMacro) * 0.34f;
            float wetness = Clamp01(Math.Max(wetRaw, puddleWet)) * (1f - Smoothstep(0.24f, 0.58f, slope) * 0.82f);

            // Emissive01: bioluminescent jade-amber spore veins along shores, nursery, mushrooms & pools
            float veinFilament = Smoothstep(0.68f, 0.90f, fbmVein);
            float habitatBio = Math.Max(nurseryMask * 0.52f, Math.Max(mushroomMask * 0.38f, Math.Max(deltaMask * 0.35f, springMask * 0.32f)));
            float lagoonRimGlow = shoreMask * (0.45f + 0.55f * veinFilament) * 0.82f;
            float deepLagoonGlow = inLagoon ? (0.40f + 0.45f * veinFilament) : 0f;
            float acidGlow = inAcidPool ? 0.96f : 0f;
            float arenaSporeGlow = arenaMask * veinFilament * 0.52f;
            float emissive = Clamp01(Math.Max(
                acidGlow,
                Math.Max(
                    Math.Max(lagoonRimGlow, deepLagoonGlow),
                    Math.Max(habitatBio * veinFilament * 0.85f, arenaSporeGlow))));

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness, emissive);
        }

        private static float ComputeOffPathSculptMask(float x, float z)
        {
            SelvaVyrWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable)
                return 0f;

            // 7 walkable islands + Boss Arena (exact delta == 0 inside footprint, smooth blend beyond)
            float dDelta = Math.Max(0f, Dist(x, z, SelvaVyrWorldData.DeltaCenterX, SelvaVyrWorldData.DeltaCenterZ) - DeltaRadius);
            float dMangrove = Math.Max(0f, Dist(x, z, SelvaVyrWorldData.MangroveCenterX, SelvaVyrWorldData.MangroveCenterZ) - MangroveRadius);
            float dMushroom = EllipseMargin(x, z, SelvaVyrWorldData.MushroomCenterX, SelvaVyrWorldData.MushroomCenterZ, MushroomRadiusX, MushroomRadiusZ);
            float dNursery = EllipseMargin(x, z, SelvaVyrWorldData.NurseryCenterX, SelvaVyrWorldData.NurseryCenterZ, NurseryRadiusX, NurseryRadiusZ);
            float dSpring = Math.Max(0f, Dist(x, z, SelvaVyrWorldData.SpringCenterX, SelvaVyrWorldData.SpringCenterZ) - SpringRadius);
            float dAntechamber = Math.Max(0f, Dist(x, z, SelvaVyrWorldData.AntechamberCenterX, SelvaVyrWorldData.AntechamberCenterZ) - AntechamberRadius);
            float dArena = Math.Max(0f, Dist(x, z, SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ) - SelvaVyrWorldData.ArenaRadius);

            float minIslandMargin = Math.Min(
                Math.Min(dDelta, dMangrove),
                Math.Min(Math.Min(dMushroom, dNursery), Math.Min(dSpring, Math.Min(dAntechamber, dArena))));

            if (minIslandMargin <= 0f)
                return 0f;

            float islandMask = Smoothstep(2f, SculptFadeMargin + 2f, minIslandMargin);

            // All bridges & SkyRamps to the elevated Canopy keep delta == 0 directly underneath/beside
            float minCorridorMargin = float.MaxValue;
            for (int i = 0; i < s_protectedCorridors.Length; i++)
            {
                BridgeSegment seg = s_protectedCorridors[i];
                float dSeg = PlanetaryHabitatSystem.DistanceToSegment(x, z, seg.Ax, seg.Az, seg.Bx, seg.Bz) - seg.HalfWidth;
                if (dSeg < minCorridorMargin)
                    minCorridorMargin = dSeg;
            }

            if (minCorridorMargin <= 0f)
                return 0f;

            float corridorMask = Smoothstep(2f, SculptFadeMargin, minCorridorMargin);
            return Clamp01(islandMask * corridorMask);
        }

        private static float ComputeAcidShoreMask(float x, float z, float r)
        {
            // Central lagoon shoreline ring around R = 228m
            float centralShore = BandMask(r, 228f, 34f);

            // South acid river banks (distance to segment (-20,-490)-(0,-180), river halfW=42)
            float dSouth = PlanetaryHabitatSystem.DistanceToSegment(x, z, -20f, -490f, 0f, -180f);
            float southShore = BandMask(dSouth, 42f, 24f);

            // East acid channel banks (halfW=28)
            float dEast = PlanetaryHabitatSystem.DistanceToSegment(x, z, 195f, -135f, 470f, -110f);
            float eastShore = BandMask(dEast, 28f, 22f);

            // West acid channel banks (halfW=26)
            float dWest = PlanetaryHabitatSystem.DistanceToSegment(x, z, -470f, 180f, -195f, 175f);
            float westShore = BandMask(dWest, 26f, 22f);

            // Boss arena toxic moat rim (ArenaRadius+2 .. ArenaRadius+34)
            float dArena = Dist(x, z, SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ);
            float moatShore = Math.Max(
                BandMask(dArena, SelvaVyrWorldData.ArenaRadius + 4f, 16f),
                BandMask(dArena, SelvaVyrWorldData.ArenaRadius + 34f, 18f));

            return Clamp01(Math.Max(
                centralShore,
                Math.Max(southShore, Math.Max(eastShore, Math.Max(westShore, moatShore)))));
        }

        private static float ComputeCorridorProximityMask(float x, float z, float feather)
        {
            float best = 0f;
            for (int i = 0; i < s_protectedCorridors.Length; i++)
            {
                BridgeSegment seg = s_protectedCorridors[i];
                float d = PlanetaryHabitatSystem.DistanceToSegment(x, z, seg.Ax, seg.Az, seg.Bx, seg.Bz);
                float w = 1f - Smoothstep(seg.HalfWidth * 0.6f, seg.HalfWidth + feather, d);
                if (w > best) best = w;
            }
            return Clamp01(best);
        }

        private static float EllipseMargin(float x, float z, float cx, float cz, float rx, float rz)
        {
            float nx = (x - cx) / rx;
            float nz = (z - cz) / rz;
            float normDist = (float)Math.Sqrt(nx * nx + nz * nz);
            if (normDist <= 1f)
                return 0f;
            float avgRadius = (rx + rz) * 0.5f;
            return (normDist - 1f) * avgRadius;
        }

        private static float BandMask(float value, float center, float halfWidth)
        {
            if (halfWidth <= 0.0001f) return 0f;
            float t = Clamp01(Math.Abs(value - center) / halfWidth);
            return 1f - t * t * (3f - 2f * t);
        }

        private static float RadialInfluence(float x, float z, float cx, float cz, float innerR, float outerR)
        {
            float d = Dist(x, z, cx, cz);
            return 1f - Smoothstep(innerR, outerR, d);
        }

        private static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float Smoothstep(float edge0, float edge1, float x)
        {
            float span = edge1 - edge0;
            if (Math.Abs(span) < 1e-6f)
                return x >= edge1 ? 1f : 0f;
            float t = Clamp01((x - edge0) / span);
            return t * t * (3f - 2f * t);
        }

        private static float Clamp01(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v) || v <= 0f) return 0f;
            if (v >= 1f) return 1f;
            return v;
        }

        private static float SafeFinite(float v, float fallback)
        {
            return (float.IsNaN(v) || float.IsInfinity(v)) ? fallback : v;
        }
    }
}
