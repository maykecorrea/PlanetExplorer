using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.MiragemDeVidro
{
    /// <summary>
    /// Pure C# 9.0 (zero UnityEngine) terrain sculpting and 6-layer PBR soil blending rules
    /// for <b>Fase 5 - Miragem de Vidro</b> (2000m x 2000m vitrified desert &amp; diagonal Mirror Sea).
    /// Preserves exact height on all walkable piers, bridges, outer causeways, habitats, chessboard,
    /// and Boss Arena, as well as Mirror Sea channels, Psychic Rifts, and open horizon borders.
    /// </summary>
    public static class MiragemTerrainSculptRules
    {
        public const int SoilLayerCount = 6;

        // Layer indices matching Mat_MiragemDeVidro_AAA / PD_PlanetaryBiomeTerrainAAA.shader
        public const int LayerGoldMirrorSand = 0;     // _Control0.r: ground_pbr_04_quartz_singing_sand
        public const int LayerCrystalVeinBedrock = 1; // _Control0.g: ground_pbr_03_crystal_vein_bedrock
        public const int LayerSovereignPlaza = 2;     // _Control0.b: ground_pbr_01_sovereign_plaza
        public const int LayerSandstoneCliff = 3;     // _Control0.a: ground_terracotta (auto triplanar steep cliff)
        public const int LayerSaltFlatIce = 4;        // _Control1.r: ground_ice
        public const int LayerWetOasisSoil = 5;       // _Control1.g: ground_irrigated

        // Sculpting amplitudes (meters)
        private const float WindRippleAmp = 1.65f;
        private const float SaltRidgeAmp = 2.35f;
        private const float DuneFbmAmp = 1.15f;
        private const float OuterDuneSwellAmp = 2.45f;
        private const float OuterRimAmp = 3.20f;

        private const int SeedDuneFbm = 5077;
        private const int SeedSaltRidge = 5189;
        private const int SeedSoilMacro = 5297;
        private const int SeedQuartzVein = 5413;
        private const int SeedOuterRim = 5531;

        /// <summary>
        /// Wraps <see cref="MiragemWorldData.SampleTerrainVisualY"/>, adding sweeping wind-carved
        /// glass-dune ripples (SW warm dunes) and crystalline salt-ridge formations (NE quartz flats)
        /// across both the inner core (+/-480m) and Outer Glass Dune Frontier (R = 460..920m), plus
        /// a subtle perimeter dune rim around 940..1000m, while keeping exact delta == 0 on all
        /// walkable decks/bridges/causeways/habitats/chessboard/boss arena, Mirror Sea channels,
        /// Psychic Rifts, and outer horizon borders (+/-992..1000m).
        /// </summary>
        public static float SampleTerrainSculptedY(float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return 0f;

            float baseY = MiragemWorldData.SampleTerrainVisualY(x, z);

            // Hard channel and open-border invariants
            if (MiragemWorldData.IsMirrorAbyssChannel(x, z) || MiragemWorldData.IsPsychicMirageRift(x, z))
                return baseY;

            float maxAbs = Math.Max(Math.Abs(x), Math.Abs(z));
            float outerLimit = MiragemWorldData.HalfExtentMeters - 2f;
            if (maxAbs >= outerLimit)
                return Math.Min(baseY, -2.2f);

            // Exact delta == 0 on all walkable piers, bridges, causeways, oasis, cloister, chessboard, quartz & arena
            MiragemWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable)
                return baseY;

            // Smooth outer horizon fade so the outer 2km edge joins EndlessHorizonVistaRules skirt (-2.2m @ 992m)
            float borderFade = 1f - Smoothstep(MiragemWorldData.OuterCausewayEndMeters - 4f, outerLimit, maxAbs);
            if (borderFade <= 0.001f)
                return Math.Min(baseY, -2.2f);

            // Smoothly cushion around Mirror Sea channel, Arena moat, and Psychic Rifts
            float mirrorEdge = EstimateMirrorSeaMargin(x, z);
            float mirrorFade = Smoothstep(2f, 22f, mirrorEdge);
            if (mirrorFade <= 0.001f)
                return baseY;

            float riftEdge = EstimatePsychicRiftMargin(x, z);
            float riftFade = Smoothstep(2f, 18f, riftEdge);
            if (riftFade <= 0.001f)
                return baseY;

            // Smooth fade right beside walkable piers/decks/bridges/causeways to prevent seam clipping
            float deckMargin = 8.0f;
            int clearNeighbors = 0;
            if (!IsWalkable(x + deckMargin, z)) clearNeighbors++;
            if (!IsWalkable(x - deckMargin, z)) clearNeighbors++;
            if (!IsWalkable(x, z + deckMargin)) clearNeighbors++;
            if (!IsWalkable(x, z - deckMargin)) clearNeighbors++;
            float deckFade = clearNeighbors * 0.25f;
            if (deckFade <= 0.001f)
                return baseY;

            // Additional broad shoulder cushion along the 4 N/S/E/W desert causeways
            float causewayFade = EstimateOuterCausewayFade(x, z);

            // Extra strict collar outside Boss Arena (R = 56m)
            float arenaDist = Distance2(x, z, MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ);
            float arenaFade = Smoothstep(MiragemWorldData.ArenaRadius + 2f, MiragemWorldData.ArenaRadius + 16f, arenaDist);

            float mask = borderFade * mirrorFade * riftFade * deckFade * causewayFade * arenaFade;
            if (mask <= 0.001f)
                return maxAbs >= 992f ? Math.Min(baseY, -2.2f) : baseY;

            float distCenter = (float)Math.Sqrt(x * x + z * z);

            // Diagonal side bias: 0 = SW golden glass dunes, 1 = NE turquoise salt flats & quartz ridges
            float diagSide = Smoothstep(-130f, 130f, x + z);

            // Anisotropic wind-carved glass-dune ripples aligned with prevailing SW -> NE mirror winds
            double uWind = x * 0.042 + z * 0.022;
            double vWind = -x * 0.015 + z * 0.036;
            float ripplePrimary = (float)Math.Sin(uWind + Math.Sin(vWind) * 0.65);
            float rippleSharpened = (float)Math.Tanh(ripplePrimary * 1.85f) * 0.58f + ripplePrimary * 0.42f;
            float rippleFine = (float)Math.Sin(uWind * 2.15 - vWind * 0.55) * 0.32f;
            float duneWaves = (rippleSharpened + rippleFine) * WindRippleAmp * (1.05f - diagSide * 0.35f);

            // Crystalline salt-ridge formations stronger on the NE turquoise quartz terrace
            float ridged = SampleRidged2D(x * 0.016f, z * 0.016f, SeedSaltRidge, 3);
            float ridgeHeight = (ridged - 0.36f) * SaltRidgeAmp * (0.35f + diagSide * 0.90f);

            // Broad organic vitrified drift modulation
            float fbm = PlanetaryHabitatSystem.SampleFbm2D(x * 0.011f, z * 0.011f, SeedDuneFbm, octaves: 3);
            float drift = (fbm - 0.5f) * 2.0f * DuneFbmAmp;

            // Outer Glass Dune Frontier (R = 460..920m) broader wind-swept dunes stitched smoothly from +/-480m
            float outerBlend = Smoothstep(MiragemWorldData.OuterFrontierInnerRadiusMeters, 600f, distCenter)
                * (1f - Smoothstep(MiragemWorldData.OuterFrontierOuterRadiusMeters - 30f, MiragemWorldData.OuterFrontierOuterRadiusMeters + 35f, maxAbs));
            float outerMacro = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0048f, z * 0.0048f, SeedOuterRim, octaves: 3);
            float outerWave = (float)Math.Sin(x * 0.012 + z * 0.009) * 0.55f + (outerMacro - 0.5f) * 1.8f;
            float outerDelta = outerWave * OuterDuneSwellAmp * outerBlend;

            // Subtle perimeter dune rim around 940..1000m (parts smoothly at causeways & Mirror Sea)
            float rimBell = Smoothstep(MiragemWorldData.OuterRimStartMeters - 6f, 962f, maxAbs)
                * (1f - Smoothstep(974f, 995f, maxAbs));
            float rimNoise = SampleRidged2D(x * 0.012f, z * 0.012f, SeedOuterRim + 41, 2);
            float rimDelta = (0.45f + rimNoise * 0.75f) * OuterRimAmp * rimBell;

            float delta = (duneWaves + ridgeHeight + drift + outerDelta + rimDelta) * mask;
            // Inner core keeps original clamp beneath deck caps; outer frontier allows slightly taller sweeps
            float minClamp = Lerp(-2.6f, -3.2f, outerBlend);
            float maxClamp = Lerp(3.8f, 5.2f, Math.Max(outerBlend, rimBell));
            delta = Clamp(delta, minClamp, maxClamp);
            float resultY = baseY + delta;

            // Seamlessly join EndlessHorizonVistaRules skirt (-2.2m @ 992m) at the outer perimeter
            if (maxAbs > 984f)
            {
                float edgeT = Smoothstep(984f, 994f, maxAbs);
                resultY = Lerp(resultY, Math.Min(resultY, -2.2f), edgeT);
            }

            return IsFinite(resultY) ? resultY : baseY;
        }

        /// <summary>
        /// Computes normalized 6-layer soil blend weights plus Mirror Sea / Oasis wetness and
        /// subtle turquoise-gold crystal vein emissive glow:
        /// L0 = Golden Mirror-Sand (quartz singing sand),
        /// L1 = Turquoise Quartz Crystal Vein Bedrock,
        /// L2 = Sovereign Plaza Medallion Marble,
        /// L3 = Warm Sandstone/Terracotta Cliff (triplanar steep slopes),
        /// L4 = White Salt Flat / Vitrified Ice,
        /// L5 = Wet Oasis Soil.
        /// </summary>
        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float heightY, float slope01)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);
            float h = SafeFinite(heightY, -4.0f);
            float slope = Clamp01(SafeFinite(slope01, 0f));

            float diagSide = Smoothstep(-145f, 145f, sx + sz);
            float diagDist = Math.Abs(sx + sz) * 0.70710678f;
            float distCenter = (float)Math.Sqrt(sx * sx + sz * sz);
            float maxAbs = Math.Max(Math.Abs(sx), Math.Abs(sz));
            float arenaDist = Distance2(sx, sz, MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ);

            float fbmMacro = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.0085f, sz * 0.0085f, SeedSoilMacro, octaves: 3);
            float fbmVein = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.025f + 11.4f, sz * 0.025f - 9.2f, SeedQuartzVein, octaves: 3);

            // Habitat proximity masks matching MiragemWorldData centers
            float pierMask = RadialInfluence(sx, sz, MiragemWorldData.PierCenterX, MiragemWorldData.PierCenterZ, 55f, 132f);
            float dunesMask = RadialInfluence(sx, sz, MiragemWorldData.DunesCenterX, MiragemWorldData.DunesCenterZ, 68f, 155f);
            float oasisMask = RadialInfluence(sx, sz, MiragemWorldData.OasisCenterX, MiragemWorldData.OasisCenterZ, 42f, 128f);
            float cloisterMask = RadialInfluence(sx, sz, MiragemWorldData.CloisterCenterX, MiragemWorldData.CloisterCenterZ, 54f, 135f);
            float boardMask = RadialInfluence(sx, sz, MiragemWorldData.ChessboardCenterX, MiragemWorldData.ChessboardCenterZ, 62f, 148f);
            float quartzMask = RadialInfluence(sx, sz, MiragemWorldData.QuartzNeedlesCenterX, MiragemWorldData.QuartzNeedlesCenterZ, 60f, 148f);
            float antechamberMask = RadialInfluence(sx, sz, MiragemWorldData.AntechamberCenterX, MiragemWorldData.AntechamberCenterZ, 34f, 92f);
            float arenaMask = RadialInfluence(sx, sz, MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ, 52f, 122f);

            // Outer Glass Dune Frontier band & cardinal causeway marble apron fade
            float outerBand = Smoothstep(MiragemWorldData.OuterFrontierInnerRadiusMeters, 640f, distCenter);
            float causewayApron = 1f - EstimateOuterCausewayFade(sx, sz);
            float rimSandstone = Smoothstep(MiragemWorldData.OuterRimStartMeters - 10f, 972f, maxAbs) * (1f - Smoothstep(986f, 998f, maxAbs));

            bool inMirror = MiragemWorldData.IsMirrorAbyssChannel(sx, sz);
            bool inRift = MiragemWorldData.IsPsychicMirageRift(sx, sz);

            // Shoreline bands flanking the diagonal Mirror Sea (NW-SE) & Arena moat
            float diagShore = (1f - Smoothstep(86f, 142f, diagDist)) * Smoothstep(68f, 96f, distCenter);
            float moatShore = BandMask(arenaDist, MiragemWorldData.ArenaRadius + 20f, 34f);
            float mirrorBank = Math.Max(diagShore, moatShore);

            // L0: Golden mirror-sand (dominant across SW warm dunes, pier approaches, soft outer desert)
            float w0 = (1f - diagSide) * (0.95f + fbmMacro * 0.45f + outerBand * 0.25f)
                     + dunesMask * 0.85f
                     + pierMask * 0.32f
                     + (1f - fbmVein) * 0.18f;

            // L1: Turquoise quartz crystal vein bedrock (dominant across NE quartz & crypt terraces)
            float w1 = diagSide * (0.62f + fbmVein * 0.55f + outerBand * 0.20f)
                     + quartzMask * 0.92f
                     + arenaMask * 0.68f
                     + (inRift ? 0.85f : 0f)
                     + (inMirror ? 0.45f : 0f);

            // L2: Sovereign plaza medallion (marble monastic aprons near Cloister, Board, Pier, Antechamber & causeways)
            float w2 = cloisterMask * 0.92f
                     + boardMask * 0.72f
                     + antechamberMask * 0.64f
                     + pierMask * 0.42f
                     + causewayApron * 0.52f;

            // L3: Warm sandstone / terracotta cliff rock (strongly slope-driven for shader triplanar projection)
            float w3 = Smoothstep(0.14f, 0.48f, slope) * 2.55f
                     + Smoothstep(0.07f, 0.22f, slope) * 0.48f * (1f - diagSide * 0.35f)
                     + dunesMask * Smoothstep(0.10f, 0.30f, slope) * 0.60f
                     + rimSandstone * (0.45f + Smoothstep(0.06f, 0.22f, slope) * 0.85f);

            // L4: White salt flat / vitrified ice (NE salt flats, high crests, shimmering mirror borders)
            float crestSalt = Smoothstep(-3.6f, -0.8f, h) * (0.35f + diagSide * 0.65f);
            float w4 = diagSide * (0.58f + (1f - fbmMacro) * 0.38f + outerBand * 0.22f)
                     + mirrorBank * 0.42f
                     + quartzMask * 0.48f
                     + crestSalt * 0.55f;

            // L5: Wet oasis soil (central Oasis calm pool banks & shallow shoreline mud)
            float w5 = oasisMask * 1.15f
                     + (inMirror ? 0.52f : 0f)
                     + mirrorBank * 0.46f * (1f - Smoothstep(0.12f, 0.32f, slope));

            // Keep steep cliff faces cleanly dominated by L3 triplanar sandstone
            float flatKeep = 1f - Smoothstep(0.28f, 0.62f, slope) * 0.78f;
            w0 *= flatKeep;
            w1 *= flatKeep;
            w2 *= flatKeep;
            w4 *= flatKeep;
            w5 *= flatKeep;

            // Wetness01: high along diagonal Mirror Sea (NW-SE), Arena moat, and central Oasis calm pool
            float mirrorWet = inMirror ? 0.96f : diagShore * 0.88f;
            float moatWet = BandMask(arenaDist, MiragemWorldData.ArenaRadius + 20f, 26f) * 0.90f;
            float oasisWet = RadialInfluence(sx, sz, MiragemWorldData.OasisCenterX, MiragemWorldData.OasisCenterZ, 28f, 108f) * 0.92f;
            float riftWet = inRift ? 0.62f : 0f;
            float wetness = Math.Max(Math.Max(mirrorWet, moatWet), Math.Max(oasisWet, riftWet));
            // Gentle specular mirage glaze on very flat salt flats
            float saltGlaze = diagSide * Smoothstep(0.45f, 0.75f, fbmMacro) * 0.24f;
            wetness = Clamp01(Math.Max(wetness, saltGlaze));
            wetness *= 1f - Smoothstep(0.24f, 0.58f, slope) * 0.85f;

            // Emissive01: subtle turquoise-gold crystal veins along NE salt cracks, rifts & mirror shores
            float veinFilament = Smoothstep(0.66f, 0.88f, fbmVein);
            float crystalVeinEm = veinFilament * (0.18f + diagSide * 0.46f + quartzMask * 0.32f + arenaMask * 0.25f);
            float shoreRefraction = BandMask(diagDist, 94f, 14f) * Smoothstep(72f, 104f, distCenter) * 0.54f;
            float riftGlow = inRift ? 0.82f : 0f;
            float oasisShimmer = BandMask(distCenter, 72f, 16f) * 0.38f;
            float boardGlyphVein = boardMask * veinFilament * 0.28f;
            float emissive = Math.Max(
                Math.Max(crystalVeinEm, shoreRefraction),
                Math.Max(riftGlow, Math.Max(oasisShimmer, boardGlyphVein)));
            // Keep open golden dunes softly grounded rather than overly emissive
            emissive *= 1f - Smoothstep(0.32f, 0.72f, slope) * 0.55f;
            emissive = Clamp01(emissive);

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness, emissive);
        }

        private static bool IsWalkable(float x, float z)
        {
            MiragemWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable;
        }

        private static float EstimateMirrorSeaMargin(float x, float z)
        {
            float diagDist = Math.Abs(x + z) * 0.70710678f;
            float distCenter = (float)Math.Sqrt(x * x + z * z);

            float diagMargin = distCenter > 92f ? Math.Abs(diagDist - 94f) : Math.Max(92f - distCenter, Math.Abs(diagDist - 94f));

            float arenaDist = Distance2(x, z, MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ);
            float innerMoat = MiragemWorldData.ArenaRadius + 3f;
            float outerMoat = MiragemWorldData.ArenaRadius + 36f;
            float moatMargin;
            if (arenaDist < innerMoat)
                moatMargin = innerMoat - arenaDist;
            else if (arenaDist > outerMoat)
                moatMargin = arenaDist - outerMoat;
            else
                moatMargin = 0f;

            return Math.Min(diagMargin, moatMargin);
        }

        private static float EstimatePsychicRiftMargin(float x, float z)
        {
            float d1 = Math.Max(0f, PlanetaryHabitatSystem.DistanceToSegment(x, z, -245f, -120f, -135f, -210f) - 16f);
            float d2 = Math.Max(0f, PlanetaryHabitatSystem.DistanceToSegment(x, z, 110f, 200f, 210f, 100f) - 15f);
            float d3 = 999f;
            if (x > -226f && x < 116f)
            {
                float dxBox = 0f;
                if (x < -210f) dxBox = -210f - x;
                else if (x > 100f) dxBox = x - 100f;

                float dzBox = 0f;
                if (z < 448f) dzBox = 448f - z;
                else if (z > 476f) dzBox = z - 476f;

                d3 = (float)Math.Sqrt(dxBox * dxBox + dzBox * dzBox);
            }
            return Math.Min(d1, Math.Min(d2, d3));
        }

        private static float EstimateOuterCausewayFade(float x, float z)
        {
            float halfW = MiragemWorldData.OuterCausewayHalfWidthMeters;
            float marginEnd = MiragemWorldData.OuterCausewayEndMeters + 16f;
            float minDist = 999f;

            if (Math.Abs(x) <= halfW + 24f && Math.Abs(z) <= marginEnd)
            {
                if (z <= -400f)
                {
                    float d = PlanetaryHabitatSystem.DistanceToSegment(x, z, 0f, -410f, 0f, -MiragemWorldData.OuterCausewayEndMeters);
                    minDist = Math.Min(minDist, Math.Max(0f, d - halfW));
                }
                else if (z >= 405f)
                {
                    float d = PlanetaryHabitatSystem.DistanceToSegment(x, z, 0f, 415f, 0f, MiragemWorldData.OuterCausewayEndMeters);
                    minDist = Math.Min(minDist, Math.Max(0f, d - halfW));
                }
            }

            if (Math.Abs(z) <= halfW + 24f && Math.Abs(x) <= marginEnd)
            {
                if (x <= -375f)
                {
                    float d = PlanetaryHabitatSystem.DistanceToSegment(x, z, -385f, 0f, -MiragemWorldData.OuterCausewayEndMeters, 0f);
                    minDist = Math.Min(minDist, Math.Max(0f, d - halfW));
                }
                else if (x >= 402f)
                {
                    float d = PlanetaryHabitatSystem.DistanceToSegment(x, z, 412f, 0f, MiragemWorldData.OuterCausewayEndMeters, 0f);
                    minDist = Math.Min(minDist, Math.Max(0f, d - halfW));
                }
            }

            return Smoothstep(2f, 20f, minDist);
        }

        private static float SampleRidged2D(float x, float z, int seed, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = PlanetaryHabitatSystem.SampleFbm2D(x * freq, z * freq, seed + i * 97, octaves: 1);
                float r = 1f - Math.Abs(n * 2f - 1f);
                sum += r * r * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.05f;
            }
            return norm > 1e-6f ? sum / norm : 0f;
        }

        private static float BandMask(float value, float center, float halfWidth)
        {
            if (halfWidth <= 0.0001f) return 0f;
            float t = Clamp01(Math.Abs(value - center) / halfWidth);
            return 1f - t * t * (3f - 2f * t);
        }

        private static float RadialInfluence(float x, float z, float cx, float cz, float innerR, float outerR)
        {
            return 1f - Smoothstep(innerR, outerR, Distance2(x, z, cx, cz));
        }

        private static float Distance2(float ax, float az, float bx, float bz)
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

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * Clamp01(t);
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static float Clamp01(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v) || v <= 0f) return 0f;
            if (v >= 1f) return 1f;
            return v;
        }

        private static float SafeFinite(float v, float fallback)
        {
            return IsFinite(v) ? v : fallback;
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }
    }
}
