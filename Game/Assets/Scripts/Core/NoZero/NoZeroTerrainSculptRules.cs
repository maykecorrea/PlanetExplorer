using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.NoZero
{
    /// <summary>
    /// Pure C# 9.0 (zero UnityEngine) terrain sculpting and 6-layer PBR soil blending rules
    /// for <b>Fase 4 -- No-Zero</b> (2000m x 2000m concentric orbital gyroscope rings).
    /// </summary>
    public static class NoZeroTerrainSculptRules
    {
        // Off-path concentric orbital terrace parameters (steep dramatic basalt cliffs)
        private const float AbyssTerraceAmp = 6.50f;
        private const float AbyssFbmAmp = 2.00f;
        private const float AbyssSpokeRibAmp = 1.00f;

        // Habitat centers matching NoZeroWorldData.GetPlanetaryHabitats()
        private const float MemoryDockX = -300f;
        private const float MemoryDockZ = -295f;
        private const float Loop1100X = -300f;
        private const float Loop1100Z = 295f;
        private const float HologramGardensX = 300f;
        private const float HologramGardensZ = -295f;
        private const float ServerArchiveX = 300f;
        private const float ServerArchiveZ = 295f;
        private const float MetronomeAveX = -240f;
        private const float MetronomeAveZ = 0f;
        private const float SolenneChamberX = 240f;
        private const float SolenneChamberZ = 0f;

        /// <summary>
        /// Wraps <see cref="NoZeroWorldData.SampleTerrainVisualY"/> adding subtle concentric orbital
        /// terrace undulations in off-path abyss regions while preserving EXACTLY all walkable
        /// gyroscopic rings (including the 4th Outer Orbital Patrol Ring), cardinal ramps/bridges,
        /// Memory Dock, and Central Sanctuary / Sentinel arena.
        /// </summary>
        public static float SampleTerrainSculptedY(float x, float z)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);

            float baseY = NoZeroWorldData.SampleTerrainVisualY(sx, sz);
            float offPathMask = ComputeOffPathSculptMask(sx, sz);
            if (offPathMask <= 0.0001f)
                return baseY;

            float r = (float)Math.Sqrt(sx * sx + sz * sz);
            double angle = Math.Atan2(sz, sx);

            // Steep stepped concentric orbital basalt terraces across the abyss floor
            double phase = r * 0.068;
            float ringWave = (float)Math.Sin(phase);
            float terracedWave = (float)Math.Tanh(ringWave * 3.4f) * 0.78f + ringWave * 0.22f;

            // Organic/quantum bedrock cliff relief using deterministic FBM
            float fbm = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.014f, sz * 0.014f, seed: 4049, octaves: 3);
            float fbmDelta = (fbm - 0.5f) * 2.0f * AbyssFbmAmp;

            // 8-spoke gyroscopic sub-structure ribs radiating between rings
            float spokeRib = (float)Math.Cos(angle * 8.0) * AbyssSpokeRibAmp * Smoothstep(78f, 128f, r) * (1f - Smoothstep(820f, 890f, r));

            // Keep outer horizon abyss strictly open (< -21m) beyond R = 900m; sculpt fades cleanly 880..976m
            float outerAtten = 1f - Smoothstep(880f, 976f, r);
            float sculptDelta = (terracedWave * AbyssTerraceAmp + fbmDelta + spokeRib) * offPathMask * outerAtten;

            float y = baseY + sculptDelta;
            if (r < 470f)
                y = Math.Min(y, -2.5f); // Stay safely below OuterRing underside (Y = -1.4m)
            else if (r < 900f)
                y = Math.Min(y, -4.2f); // Stay safely below PatrolRing underside (Y = -3.4m)
            else
            {
                float borderT = Smoothstep(900f, 985f, r);
                float borderDrop = borderT * 28f + Math.Max(0f, r - 985f) * 0.08f;
                y = Math.Min(y, -21.0f - borderDrop * 0.65f);
            }

            return SafeFinite(y, baseY);
        }

        /// <summary>
        /// Computes normalized 6-layer cyber-obsidian soil blend weights plus mirror wetness and
        /// pulsing cyan optic-fiber vein emissivity:
        /// L0 = Dark Obsidian Asphalt,
        /// L1 = Slate Armor Plating,
        /// L2 = Sovereign Plaza Marble,
        /// L3 = Basalt Cliff Ore (slopes / triplanar),
        /// L4 = Crystal Vein Bedrock,
        /// L5 = Quantum Ice / Glass Shards.
        /// </summary>
        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float heightY, float slope01)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);
            float h = SafeFinite(heightY, -14.5f);
            float slope = Clamp01(SafeFinite(slope01, 0f));

            float r = (float)Math.Sqrt(sx * sx + sz * sz);
            float fbmMacro = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.009f, sz * 0.009f, seed: 4101, octaves: 3);
            float fbmVein = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.026f + 13.7f, sz * 0.026f - 7.3f, seed: 4219, octaves: 2);

            // Habitat proximity masks
            float dockMask = RadialInfluence(sx, sz, MemoryDockX, MemoryDockZ, 35f, 130f);
            float loopMask = RadialInfluence(sx, sz, Loop1100X, Loop1100Z, 35f, 135f);
            float gardenMask = RadialInfluence(sx, sz, HologramGardensX, HologramGardensZ, 35f, 140f);
            float archiveMask = RadialInfluence(sx, sz, ServerArchiveX, ServerArchiveZ, 35f, 145f);
            float metronomeMask = RadialInfluence(sx, sz, MetronomeAveX, MetronomeAveZ, 30f, 128f);
            float solenneMask = RadialInfluence(sx, sz, SolenneChamberX, SolenneChamberZ, 32f, 132f);
            float sanctuaryMask = 1f - Smoothstep(62f, 122f, r);

            // Concentric armor plating bands beneath decks and cardinal data conduits
            float innerArmorBand = Math.Max(
                BandMask(r, 74f, 18f),
                Math.Max(
                    BandMask(r, 142f, 14f),
                    Math.Max(
                        Math.Max(BandMask(r, 216f, 22f), BandMask(r, 266f, 22f)),
                        Math.Max(BandMask(r, 326f, 16f), Math.Max(BandMask(r, 388f, 24f), BandMask(r, 446f, 20f))))));
            float outerArmorBand = Math.Max(
                BandMask(r, 533f, 16f),
                Math.Max(BandMask(r, NoZeroWorldData.PatrolRingInnerRadius, 24f), BandMask(r, NoZeroWorldData.PatrolRingOuterRadius, 24f)));
            float armorBand = Math.Max(innerArmorBand, outerArmorBand);
            float cardinalAxisMask = Math.Max(
                1f - Smoothstep(14f, 34f, Math.Abs(sx)),
                1f - Smoothstep(14f, 34f, Math.Abs(sz)));
            cardinalAxisMask *= 1f - Smoothstep(820f, 890f, r);

            // L0: Dark Obsidian Asphalt (deep charcoal basalt abyss base)
            float w0 = 0.78f + (1f - fbmMacro) * 0.58f + Smoothstep(820f, 980f, r) * 0.85f;

            // L1: Wet Slate Armor Plating (structural rings, spokes, dock & server sub-decks)
            float w1 = armorBand * 0.98f
                     + cardinalAxisMask * 0.58f
                     + dockMask * 0.52f
                     + loopMask * 0.34f
                     + metronomeMask * 0.48f;

            // L2: Pale Warm Marble (prestigious sanctuary, Solenne, dock & plaza accents)
            float w2 = sanctuaryMask * 1.45f
                     + solenneMask * 1.05f
                     + dockMask * 0.46f
                     + gardenMask * 0.22f;

            // L3: Basalt Cliff Ore (strongly slope-driven for shader triplanar projection starting near 0.14)
            float w3 = Smoothstep(0.09f, 0.34f, slope) * 3.40f
                     + Smoothstep(0.05f, 0.16f, slope) * 0.55f * fbmMacro;

            // L4: Magenta Rift Crystal Bedrock (temporal rifts, loop district, hologram edges, quantum seams)
            float riftMask = NoZeroWorldData.IsTemporalRiftVoid(sx, sz) ? 1f : 0f;
            float seamMask = Smoothstep(0.48f, 0.76f, fbmVein);
            float w4 = riftMask * 0.82f
                     + loopMask * 0.48f
                     + gardenMask * 0.34f
                     + seamMask * 0.78f
                     + archiveMask * 0.40f;

            // L5: Icy Cyan Glass Shards (Server Archive NE, crests, hologram refraction, mirrored scatter)
            float crestMask = Smoothstep(-13.8f, -8.5f, h);
            float w5 = archiveMask * 0.96f
                     + gardenMask * 0.58f
                     + solenneMask * 0.30f
                     + crestMask * 0.82f * fbmVein;

            // Suppress flat marble/armor/glass sharply on basalt cliff faces so triplanar basalt stays crisp
            float flatKeep = 1f - Smoothstep(0.14f, 0.42f, slope) * 0.88f;
            w0 *= flatKeep;
            w1 *= flatKeep;
            w2 *= flatKeep;
            w5 *= flatKeep;

            // Emissive01: glowing cyan optic-fiber veins along canonical trenches + abyssal data conduits
            float trenchGlow = ComputeOpticFiberGlow(sx, sz, r, fbmVein);

            // Wetness01: mirror sheen across plaza/sanctuary/archive and near optic-fiber trenches
            float plazaWet = Math.Max(sanctuaryMask * 0.78f, Math.Max(archiveMask * 0.86f, Math.Max(solenneMask * 0.68f, dockMask * 0.62f)));
            float districtWet = Math.Max(loopMask * 0.46f, Math.Max(gardenMask * 0.54f, metronomeMask * 0.44f));
            float puddleWet = Smoothstep(0.52f, 0.78f, fbmMacro) * 0.28f;
            float wetness = Clamp01(Math.Max(plazaWet, Math.Max(districtWet, puddleWet)) + trenchGlow * 0.35f);
            wetness *= 1f - Smoothstep(0.26f, 0.62f, slope) * 0.82f;

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness, trenchGlow);
        }

        private static float ComputeOffPathSculptMask(float x, float z)
        {
            NoZeroWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable)
                return 0f;

            float r = (float)Math.Sqrt(x * x + z * z);

            // Strictly protect Central Sanctuary disc + Sentinel arena
            float discClear = Smoothstep(NoZeroWorldData.CentralDiscRadius + 6f, NoZeroWorldData.CentralDiscRadius + 24f, r);
            if (discClear <= 0f)
                return 0f;

            // Strictly protect 4th Outer Orbital Patrol Ring deck footprint (R = 620..820m)
            float patrolBand = BandSignedDistance(r, NoZeroWorldData.PatrolRingInnerRadius, NoZeroWorldData.PatrolRingOuterRadius);
            float patrolClear = Smoothstep(2f, 18f, patrolBand);

            // Strictly protect Outer Ring deck footprint
            float outerBand = BandSignedDistance(r, NoZeroWorldData.OuterRingInnerRadius, NoZeroWorldData.OuterRingOuterRadius);
            float outerClear = Smoothstep(2f, 18f, outerBand);

            // Strictly protect Middle Ring deck footprint
            float midBand = BandSignedDistance(r, NoZeroWorldData.MiddleRingInnerRadius, NoZeroWorldData.MiddleRingOuterRadius);
            float midClear = Smoothstep(2f, 18f, midBand);

            // Strictly protect Memory Dock quadrant around (-300, -295)
            float dockDist = Dist(x, z, MemoryDockX, MemoryDockZ);
            float dockClear = Smoothstep(48f, 76f, dockDist);

            // Strictly protect cardinal ramps, golden bridges, and outer patrol bridges
            float rampClear = ComputeCardinalCorridorClearMask(x, z);

            return Clamp01(discClear * patrolClear * outerClear * midClear * dockClear * rampClear);
        }

        private static float ComputeCardinalCorridorClearMask(float x, float z)
        {
            float ax = Math.Abs(x);
            float az = Math.Abs(z);
            float r = (float)Math.Sqrt(x * x + z * z);
            if (r > NoZeroWorldData.PatrolRingInnerRadius + 10f)
                return 1f;

            float corridorClear = Smoothstep(NoZeroWorldData.RampHalfWidth + 4f, NoZeroWorldData.RampHalfWidth + 18f, Math.Min(ax, az));
            return corridorClear;
        }

        private static float ComputeOpticFiberGlow(float x, float z, float r, float fbmVein)
        {
            float glow = NoZeroWorldData.IsOpticFiberTrench(x, z) ? 0.92f : 0f;

            // Feathered optic-fiber trench glow matching NoZeroWorldData.IsOpticFiberTrench radii
            glow = Math.Max(glow, BandMask(r, NoZeroWorldData.OuterRingInnerRadius - 2f, 10f) * 0.96f);
            glow = Math.Max(glow, BandMask(r, NoZeroWorldData.MiddleRingInnerRadius - 2f, 10f) * 0.96f);
            glow = Math.Max(glow, BandMask(r, NoZeroWorldData.CentralDiscRadius + 4f, 9f) * 0.98f);
            glow = Math.Max(glow, BandMask(r, NoZeroWorldData.PatrolRingInnerRadius - 2f, 10f) * 0.96f);
            glow = Math.Max(glow, BandMask(r, NoZeroWorldData.PatrolRingOuterRadius + 4f, 11f) * 0.92f);

            // Secondary abyssal data stream rings directly beneath the floating neon rings
            glow = Math.Max(glow, BandMask(r, 142f, 8f) * 0.72f);
            glow = Math.Max(glow, BandMask(r, 326f, 9f) * 0.72f);
            glow = Math.Max(glow, BandMask(r, 533f, 10f) * 0.74f);

            // Fine cardinal fiber bus lines across the abyss floor
            float axisDist = Math.Min(Math.Abs(x), Math.Abs(z));
            float radialWindow = Smoothstep(68f, 86f, r) * (1f - Smoothstep(825f, 890f, r));
            float busGlow = (1f - Smoothstep(2.0f, 6.5f, axisDist)) * radialWindow * 0.62f;
            glow = Math.Max(glow, busGlow);

            // Subtle fractured crystal data micro-veins inside Server Archive & deep rifts
            float microVein = Smoothstep(0.76f, 0.90f, fbmVein) * Smoothstep(860f, 740f, r) * 0.28f;
            return Clamp01(Math.Max(glow, microVein));
        }

        private static float BandSignedDistance(float value, float min, float max)
        {
            if (value < min) return min - value;
            if (value > max) return value - max;
            return 0f;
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
