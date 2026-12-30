using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.EclipsePerpetuo
{
    /// <summary>
    /// Pure C# 9.0 (zero UnityEngine) terrain sculpting and 6-layer PBR soil blending rules
    /// for <b>Fase 8 - Santuario do Eclipse Perpetuo</b> (2000m x 2000m Yin-Yang hemispheres).
    /// Sculpts sweeping stepped marble terraces on the Solar West, jagged frozen basalt ridges
    /// and impact craters on the Obsidian East, and a dramatic S-curve Penumbra Ridge seam along
    /// the center while keeping exact delta == 0 on all walkable courtyards, colonnades, bridges,
    /// the Obsidian Gate viaduct, the North Cathedral Arena (R=58m), the walkable Outer Yin-Yang
    /// Horizon Ring, the 4 outer causeways, chasm floors, and horizon edges.
    /// </summary>
    public static class EclipsePerpetuoTerrainSculptRules
    {
        public const int SoilLayerCount = 6;

        // Layer indices matching Mat_EclipsePerpetuo_AAA / PD_PlanetaryBiomeTerrainAAA.shader
        public const int LayerSolarIvoryPlaza = 0;      // _Control0.r: ground_plaza
        public const int LayerSolarTerracottaTrim = 1;  // _Control0.g: ground_terracotta
        public const int LayerFrozenObsidianBasalt = 2; // _Control0.b: mat_basalt_ore
        public const int LayerSteepCliffRock = 3;       // _Control0.a: ground_rock (auto triplanar steep cliff)
        public const int LayerGlacialFrostIce = 4;      // _Control1.r: ground_ice
        public const int LayerPenumbraCrystalVein = 5;  // _Control1.g: ground_pbr_03_crystal_vein_bedrock

        // Habitat reference centers matching EclipsePerpetuoWorldData.GetPlanetaryHabitats()
        public const float SolarCourtyardCenterX = -240f;
        public const float SolarCourtyardCenterZ = -260f;
        public const float SolarColonnadesCenterX = -335f;
        public const float SolarColonnadesCenterZ = 10f;
        public const float OrlaGardensCenterX = -225f;
        public const float OrlaGardensCenterZ = 250f;
        public const float PenumbraPlazaCenterX = 0f;
        public const float PenumbraPlazaCenterZ = 0f;
        public const float NightGroveCenterX = 240f;
        public const float NightGroveCenterZ = -250f;
        public const float ObsidianCatacombsCenterX = 335f;
        public const float ObsidianCatacombsCenterZ = 25f;
        public const float SouthGateCenterX = 0f;
        public const float SouthGateCenterZ = -390f;
        public const float NorthAntechamberCenterX = 0f;
        public const float NorthAntechamberCenterZ = 245f;

        // Sculpting amplitudes (meters)
        private const float SolarTerraceAmp = 2.60f;
        private const float SolarSweepAmp = 1.15f;
        private const float ObsidianRidgeAmp = 3.25f;
        private const float ObsidianCraterDepth = 1.85f;
        private const float PenumbraSeamCrestAmp = 2.10f;
        private const float OuterRimRidgeAmp = 7.50f;

        // Deterministic noise seeds
        private const int SeedSolarSweep = 8011;
        private const int SeedObsidianRidge = 8123;
        private const int SeedObsidianDetail = 8237;
        private const int SeedPenumbraVein = 8353;
        private const int SeedSoilMacro = 8467;

        private struct ImpactCrater
        {
            public readonly float X;
            public readonly float Z;
            public readonly float Radius;
            public readonly float Depth;

            public ImpactCrater(float x, float z, float radius, float depth)
            {
                X = x;
                Z = z;
                Radius = radius;
                Depth = depth;
            }
        }

        // Fixed obsidian-side basalt craters positioned strictly off walkable plates, bridges, and outer ring paths
        private static readonly ImpactCrater[] s_obsidianCraters =
        {
            new ImpactCrater(378f, -158f, 36f, 1.80f),
            new ImpactCrater(214f, -382f, 28f, 1.40f),
            new ImpactCrater(422f, -110f, 32f, 1.65f),
            new ImpactCrater(436f, 178f, 40f, 1.90f),
            new ImpactCrater(318f, 246f, 34f, 1.55f),
            new ImpactCrater(244f, 336f, 30f, 1.45f),
            new ImpactCrater(148f, -192f, 24f, 1.25f),
            new ImpactCrater(142f, 128f, 26f, 1.35f),
            // Perimeter East basalt rim craters (R = 935..985m, strictly outside walkable ring R <= 920m)
            new ImpactCrater(690f, -660f, 48f, 2.40f),
            new ImpactCrater(760f, 590f, 44f, 2.20f),
            new ImpactCrater(895f, -320f, 38f, 2.10f),
            new ImpactCrater(885f, 345f, 42f, 2.25f)
        };

        /// <summary>
        /// Wraps <see cref="EclipsePerpetuoWorldData.SampleTerrainVisualY"/> with Yin-Yang polarity sculpting:
        /// sweeping stepped marble terraces on the Solar West, jagged frozen basalt ridges and craters on
        /// the Obsidian East, a dramatic S-curve Penumbra Ridge seam along the center, and sculpted cliff
        /// flanks on the outer transition (R = 460..505m) and perimeter basalt/solar rim (R = 920..992m).
        /// Guarantees exact delta == 0 on all walkable floors, bridges, Obsidian Gate viaduct,
        /// North Cathedral Arena (R=58m), Outer Yin-Yang Horizon Ring, 4 causeways, abyss/chasm moats,
        /// hazard discs, and outer horizon skirt edges.
        /// </summary>
        public static float SampleTerrainSculptedY(float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return 0f;

            float baseY = EclipsePerpetuoWorldData.SampleTerrainVisualY(x, z);

            // Hard abyss/moat, hazard disc, and outer horizon skirt invariants
            if (EclipsePerpetuoWorldData.IsEclipseAbyssOrChasm(x, z) ||
                EclipsePerpetuoWorldData.IsSurfacePolarityHazard(x, z))
                return baseY;

            float maxAbs = Math.Max(Math.Abs(x), Math.Abs(z));
            if (maxAbs >= 992f)
                return baseY;

            // Exact delta == 0 on ALL walkable courtyards, colonnades, bridges, gate, Cathedral Arena,
            // Outer Yin-Yang Horizon Ring (R=505..920m), and 4 outer causeways (N/S/E/W to ±980m)
            EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable)
                return baseY;

            float r = (float)Math.Sqrt(x * x + z * z);

            // Smooth outer horizon skirt fade so perimeter connects cleanly into EndlessHorizonVista
            float skirtFade = 1f - Smoothstep(962f, 992f, maxAbs);
            if (skirtFade <= 0.001f)
                return baseY;

            // Inner story core vs outer perimeter rim sculpting weights
            float innerWeight = 1f - Smoothstep(442f, 492f, maxAbs);
            float outerRimWeight = Smoothstep(916f, 948f, r) * skirtFade;
            float ringCliffWeight = BandMask(r, 482f, 24f) * (1f - outerRimWeight);

            // Extra strict collar outside North Cathedral Arena (0, 350, R = 58m)
            float arenaDist = Distance2(x, z, EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ);
            float arenaFade = Smoothstep(EclipsePerpetuoWorldData.ArenaRadius + 2f, EclipsePerpetuoWorldData.ArenaRadius + 18f, arenaDist);
            if (arenaFade <= 0.001f)
                return baseY;

            // Cushion around twin abyss valleys and the cathedral moat so glow slabs never clip
            float chasmMargin = EstimateChasmMargin(x, z);
            float chasmFade = Smoothstep(2f, 20f, chasmMargin);
            if (chasmFade <= 0.001f)
                return baseY;

            // Smooth fade right beside walkable decks/bridges/causeways to prevent seam poking
            float deckMargin = 8.5f;
            int clearNeighbors = 0;
            if (!IsWalkable(x + deckMargin, z)) clearNeighbors++;
            if (!IsWalkable(x - deckMargin, z)) clearNeighbors++;
            if (!IsWalkable(x, z + deckMargin)) clearNeighbors++;
            if (!IsWalkable(x, z - deckMargin)) clearNeighbors++;
            float deckFade = clearNeighbors * 0.25f;
            if (deckFade <= 0.001f)
                return baseY;

            // Collar around the Obsidian Gate throat (0, 280)
            float gateDist = Distance2(x, z, EclipsePerpetuoWorldData.ObsidianGateX, EclipsePerpetuoWorldData.ObsidianGateZ);
            float gateFade = Smoothstep(16f, 34f, gateDist);

            // Keep N/S/E/W outer causeway vistas unobstructed at the perimeter rim
            float causewayWindow = 1f;
            if (r > 880f)
            {
                float dAxis = Math.Min(
                    Math.Min(Math.Abs(x), Math.Abs(z - 10f)),
                    Math.Abs(z - 25f));
                causewayWindow = Smoothstep(38f, 118f, dAxis);
            }

            float innerMask = innerWeight * arenaFade * chasmFade * deckFade * gateFade;
            float outerMask = Math.Max(ringCliffWeight * 0.55f, outerRimWeight * causewayWindow) * deckFade;
            if (innerMask <= 0.001f && outerMask <= 0.001f)
                return baseY;

            float ridgeX = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z);
            float signed = x - ridgeX;
            float absFromRidge = Math.Abs(signed);

            // 1.0 = Solar West, 0.0 = Obsidian East
            float solarSide = Smoothstep(78f, -78f, signed);
            float obsidianSide = 1f - solarSide;

            // --- Solar West: sweeping stepped ivory marble terraces ---
            float solarMacro = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0085f + 3.1f, z * 0.0085f - 2.4f, SeedSolarSweep, octaves: 3);
            float radialWest = (float)Math.Sqrt((x + 280f) * (x + 280f) * 0.65f + z * z * 0.35f);
            float terracePhase = radialWest * 0.042f + (solarMacro - 0.5f) * 1.4f;
            float terraceFloor = (float)Math.Floor(terracePhase);
            float terraceFrac = terracePhase - terraceFloor;
            // Crisp beveled marble step riser with flat broad shelf
            float smoothStep = Smoothstep(0.68f, 0.96f, terraceFrac);
            float steppedVal = (float)Math.Sin((terraceFloor + smoothStep) * 1.05f) * 0.5f + 0.5f;
            float solarTerraces = (steppedVal - 0.45f) * SolarTerraceAmp;
            float solarSweep = (float)Math.Sin(x * 0.018f + z * 0.012f + solarMacro * 1.6f) * SolarSweepAmp;
            float solarDelta = (solarTerraces + solarSweep) * solarSide;

            // --- Obsidian East: jagged frozen basalt ridges & impact craters ---
            float basaltRidged = SampleRidged2D(x * 0.018f - 4.7f, z * 0.018f + 6.2f, SeedObsidianRidge, octaves: 3);
            float basaltDetail = SampleRidged2D(x * 0.041f + 1.9f, z * 0.041f - 3.3f, SeedObsidianDetail, octaves: 2);
            float jaggedRidges = ((basaltRidged - 0.34f) * 0.72f + (basaltDetail - 0.42f) * 0.28f) * ObsidianRidgeAmp;

            float craterDelta = 0f;
            for (int i = 0; i < s_obsidianCraters.Length; i++)
            {
                ImpactCrater c = s_obsidianCraters[i];
                float d = Distance2(x, z, c.X, c.Z);
                if (d >= c.Radius * 1.45f)
                    continue;
                float norm = d / c.Radius;
                if (norm < 1.0f)
                {
                    // Concave frozen crater bowl
                    float bowl = (1f - norm * norm);
                    craterDelta -= bowl * bowl * c.Depth;
                }
                // Sharp basalt ejecta rim around norm ~= 1.0
                float rimT = (norm - 1.02f) / 0.24f;
                float rim = (float)Math.Exp(-(rimT * rimT));
                craterDelta += rim * (c.Depth * 0.58f);
            }
            craterDelta = Clamp(craterDelta, -ObsidianCraterDepth * 1.35f, ObsidianCraterDepth * 1.05f);
            float obsidianDelta = (jaggedRidges + craterDelta) * obsidianSide;

            // --- Dramatic S-curve Penumbra Ridge seam flanking the central spine ---
            // Twin raised lip ridges along +/-56..86m with a crisp carved fissure notch right on the divide
            float seamBand = BandMask(absFromRidge, 68f, 24f);
            float seamNotch = 1f - Smoothstep(18f, 44f, absFromRidge);
            float seamMod = 0.72f + 0.28f * (float)Math.Cos(z * 0.028f + signed * 0.02f);
            float penumbraSeamDelta = (seamBand * PenumbraSeamCrestAmp * seamMod) - (seamNotch * 0.95f);

            float innerDelta = Clamp((solarDelta + obsidianDelta + penumbraSeamDelta) * innerMask, -3.2f, 4.4f);

            // --- Outer perimeter basalt/solar rim crags (R = 916..992m) & transition cliff detail ---
            float outerRidge = SampleRidged2D(x * 0.011f + 3.7f, z * 0.011f - 5.2f, SeedObsidianRidge + 17, octaves: 3);
            float outerSolarStep = (float)Math.Sin((r * 0.055f) + solarMacro * 2.1f) * 0.5f + 0.5f;
            float outerSculpt = (solarSide * (outerSolarStep * 0.85f + 0.25f) + obsidianSide * (outerRidge * 1.15f))
                * OuterRimRidgeAmp * outerMask;
            float outerDelta = Clamp(outerSculpt + craterDelta * outerRimWeight * obsidianSide, -3.0f, 8.8f);

            float resultY = baseY + innerDelta + outerDelta;

            // Keep extreme outer skirt corners cleanly aligned with EndlessHorizonVista
            if (maxAbs > 978f)
                resultY = Math.Min(resultY, -1.5f);

            return IsFinite(resultY) ? resultY : baseY;
        }

        /// <summary>
        /// Computes normalized 6-layer soil blend weights plus wetness and dual Penumbra seam emissive glow:
        /// L0 = Solar ivory plaza marble,
        /// L1 = Warm terracotta marble trim,
        /// L2 = Frozen obsidian basalt,
        /// L3 = Steep cliff rock (auto triplanar in PD_PlanetaryBiomeTerrainAAA.shader),
        /// L4 = Glacial frost ice,
        /// L5 = Crystal vein Penumbra seam bedrock.
        /// </summary>
        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float heightY, float slope01)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);
            float h = SafeFinite(heightY, -6.0f);
            float slope = Clamp01(SafeFinite(slope01, 0f));

            float ridgeX = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(sz);
            float signed = sx - ridgeX;
            float absRidge = Math.Abs(signed);
            float solarSide = Smoothstep(88f, -88f, signed);
            float obsidianSide = 1f - solarSide;
            float r = (float)Math.Sqrt(sx * sx + sz * sz);
            float maxAbs = Math.Max(Math.Abs(sx), Math.Abs(sz));

            float arenaDist = Distance2(sx, sz, EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ);
            bool inChasm = EclipsePerpetuoWorldData.IsEclipseAbyssOrChasm(sx, sz);
            bool inHazard = EclipsePerpetuoWorldData.IsSurfacePolarityHazard(sx, sz);
            bool onOuterCauseway = EclipsePerpetuoWorldData.IsOuterCauseway(sx, sz);

            float fbmMacro = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.0085f, sz * 0.0085f, SeedSoilMacro, octaves: 3);
            float fbmVein = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.024f + 7.3f, sz * 0.024f - 11.8f, SeedPenumbraVein, octaves: 3);

            // Habitat proximity masks matching EclipsePerpetuoWorldData
            float southGateMask = RadialInfluence(sx, sz, SouthGateCenterX, SouthGateCenterZ, 52f, 128f);
            float solarCourtMask = RadialInfluence(sx, sz, SolarCourtyardCenterX, SolarCourtyardCenterZ, 72f, 165f);
            float solarColMask = RadialInfluence(sx, sz, SolarColonnadesCenterX, SolarColonnadesCenterZ, 78f, 175f);
            float orlaMask = RadialInfluence(sx, sz, OrlaGardensCenterX, OrlaGardensCenterZ, 68f, 155f);
            float penumbraMask = RadialInfluence(sx, sz, PenumbraPlazaCenterX, PenumbraPlazaCenterZ, 62f, 155f);
            float nightGroveMask = RadialInfluence(sx, sz, NightGroveCenterX, NightGroveCenterZ, 72f, 165f);
            float catacombsMask = RadialInfluence(sx, sz, ObsidianCatacombsCenterX, ObsidianCatacombsCenterZ, 78f, 175f);
            float antechamberMask = RadialInfluence(sx, sz, NorthAntechamberCenterX, NorthAntechamberCenterZ, 44f, 108f);
            float arenaMask = RadialInfluence(sx, sz, EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ, 54f, 132f);

            // Outer Yin-Yang Horizon Ring, perimeter rim & 4 diagonal landmark masks (R = 460..1000m)
            float outerRingMask = Smoothstep(480f, 540f, r) * (1f - Smoothstep(885f, 940f, r));
            float outerRimMask = Smoothstep(910f, 948f, r) * (1f - Smoothstep(986f, 1000f, maxAbs));
            float swSanctumMask = RadialInfluence(sx, sz, -510f, -490f, 48f, 118f);
            float nwOverlookMask = RadialInfluence(sx, sz, -520f, 500f, 48f, 118f);
            float seNecroMask = RadialInfluence(sx, sz, 520f, -490f, 48f, 118f);
            float neCitadelMask = RadialInfluence(sx, sz, 520f, 510f, 48f, 118f);

            // S-curve Penumbra seam band running south-to-north through the entire sanctuary & outer ring
            float seamCore = 1f - Smoothstep(26f, 88f, absRidge);
            float seamEdge = BandMask(absRidge, 56f, 28f);
            float moatRim = BandMask(arenaDist, EclipsePerpetuoWorldData.ArenaRadius + 24f, 34f);

            // L0: Solar ivory plaza marble (dominant on flat Solar West terraces, South Gate & outer Solar ring)
            float w0 = solarSide * (0.98f + fbmMacro * 0.36f + outerRingMask * 0.24f)
                     + solarCourtMask * 0.72f
                     + solarColMask * 0.85f
                     + orlaMask * 0.78f
                     + swSanctumMask * 0.72f
                     + nwOverlookMask * 0.72f
                     + southGateMask * 0.52f
                     + (onOuterCauseway ? solarSide * 0.35f : 0f);

            // L1: Warm terracotta marble trim (terrace risers, Solar edges, outer rim & architectural borders)
            float terraceRiser = solarSide * Smoothstep(0.06f, 0.22f, slope) * 1.10f;
            float w1 = solarSide * (0.28f + (1f - fbmMacro) * 0.42f + outerRimMask * 0.65f)
                     + terraceRiser
                     + solarCourtMask * 0.28f
                     + swSanctumMask * 0.24f
                     + southGateMask * 0.22f
                     + seamEdge * solarSide * 0.38f;

            // L2: Frozen obsidian basalt (dominant across East hemisphere, catacombs, craters, chasms & outer rim)
            float w2 = obsidianSide * (1.02f + fbmMacro * 0.38f + outerRingMask * 0.24f + outerRimMask * 0.75f)
                     + nightGroveMask * 0.62f
                     + catacombsMask * 0.88f
                     + seNecroMask * 0.72f
                     + neCitadelMask * 0.78f
                     + (inChasm ? 0.90f : 0f)
                     + (inHazard ? 0.40f : 0f)
                     + (onOuterCauseway ? obsidianSide * 0.35f : 0f);

            // L3: Steep cliff rock (strongly slope-driven for automatic shader triplanar projection)
            float w3 = Smoothstep(0.14f, 0.46f, slope) * 2.65f
                     + Smoothstep(0.08f, 0.22f, slope) * 0.42f * obsidianSide
                     + outerRimMask * 0.58f;

            // L4: Glacial frost ice (East frost ridges, Night Grove snow pockets, Cathedral moat rim)
            float frostSideFactor = (0.25f * (1f - outerRingMask)) + (obsidianSide * (0.75f + outerRingMask * 0.25f));
            float frostCrest = Smoothstep(-6.2f, -2.6f, h) * frostSideFactor;
            float w4 = obsidianSide * (0.38f + (1f - fbmMacro) * 0.56f + outerRimMask * 0.42f)
                     + nightGroveMask * 0.68f
                     + seNecroMask * 0.56f
                     + neCitadelMask * 0.48f
                     + moatRim * 0.54f
                     + frostCrest * 0.62f;

            // L5: Crystal vein Penumbra seam bedrock (dramatic S-curve seam, central plaza & Cathedral ring)
            float w5 = seamCore * (0.88f + fbmVein * 0.52f)
                     + penumbraMask * 0.86f
                     + antechamberMask * 0.68f
                     + arenaMask * 0.78f
                     + (onOuterCauseway ? 0.28f : 0f)
                     + (inHazard ? 0.65f : 0f);

            // Keep steep cliff faces cleanly dominated by L3 triplanar rock
            float flatKeep = 1f - Smoothstep(0.28f, 0.62f, slope) * 0.80f;
            w0 *= flatKeep;
            w1 *= flatKeep;
            w2 *= flatKeep;
            w4 *= flatKeep;
            w5 *= flatKeep;

            // Wetness01: high along glacial frost pockets, chasm moats & mirror-polished marble terraces
            float glacialWet = obsidianSide * Smoothstep(0.32f, 0.68f, fbmMacro) * 0.82f;
            float nightFrostWet = (nightGroveMask + seNecroMask * 0.8f) * 0.76f;
            float moatWet = moatRim * 0.92f;
            float chasmWet = inChasm ? 0.94f : 0f;
            float mirrorMarbleWet = solarSide * (0.32f + Smoothstep(0.42f, 0.76f, fbmMacro) * 0.44f);
            float orlaGlaze = (orlaMask + nwOverlookMask * 0.85f) * 0.68f;
            float wetness = Math.Max(
                Math.Max(Math.Max(glacialWet, nightFrostWet), Math.Max(moatWet, chasmWet)),
                Math.Max(mirrorMarbleWet, orlaGlaze));
            wetness = Clamp01(wetness * (1f - Smoothstep(0.24f, 0.56f, slope) * 0.86f));

            // Emissive01: dual golden-amber / violet Penumbra seam veins & Cathedral/chasm/landmark borders
            float veinFilament = Smoothstep(0.60f, 0.86f, fbmVein);
            float seamDualVein = (seamEdge * 0.72f + seamCore * veinFilament * 0.84f);
            float penumbraPulse = penumbraMask * veinFilament * 0.78f;
            float arenaHalo = BandMask(arenaDist, EclipsePerpetuoWorldData.ArenaRadius + 18f, 16f) * 0.70f;
            float chasmRimGlow = inChasm ? 0.62f : 0f;
            float hazardGlow = inHazard ? 0.92f : 0f;
            float wingVein = veinFilament * (solarColMask * 0.30f + catacombsMask * 0.34f
                + swSanctumMask * 0.28f + nwOverlookMask * 0.28f + seNecroMask * 0.32f + neCitadelMask * 0.32f);
            float rimVein = outerRimMask * veinFilament * 0.45f;

            float emissive = Math.Max(
                Math.Max(seamDualVein, penumbraPulse),
                Math.Max(Math.Max(arenaHalo, chasmRimGlow), Math.Max(hazardGlow, Math.Max(wingVein, rimVein))));
            emissive *= 1f - Smoothstep(0.34f, 0.74f, slope) * 0.52f;
            emissive = Clamp01(emissive);

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness, emissive);
        }

        private static bool IsWalkable(float x, float z)
        {
            EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable;
        }

        private static float EstimateChasmMargin(float x, float z)
        {
            // Margin to Cathedral Arena moat ring (R + 2.5 .. R + 36)
            float arenaDist = Distance2(x, z, EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ);
            float moatInner = EclipsePerpetuoWorldData.ArenaRadius + 2.5f;
            float moatOuter = EclipsePerpetuoWorldData.ArenaRadius + 36f;
            float moatMargin;
            if (arenaDist < moatInner) moatMargin = moatInner - arenaDist;
            else if (arenaDist > moatOuter) moatMargin = arenaDist - moatOuter;
            else moatMargin = 0f;

            // Margin to twin S-curve valleys (z in [-210, 185], |z| > 48, distFromRidge in [92, 168])
            float valleyMargin = 1000f;
            float ridgeX = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z);
            float distFromRidge = Math.Abs(x - ridgeX);
            float zOutsideOuter = Math.Max(Math.Max(-210f - z, z - 185f), 0f);
            float zInsideCenterGap = Math.Max(48f - Math.Abs(z), 0f);
            float xMargin;
            if (distFromRidge < 92f) xMargin = 92f - distFromRidge;
            else if (distFromRidge > 168f) xMargin = distFromRidge - 168f;
            else xMargin = 0f;
            valleyMargin = Math.Max(xMargin, Math.Max(zOutsideOuter, zInsideCenterGap));

            return Math.Min(moatMargin, valleyMargin);
        }

        private static float SampleRidged2D(float x, float z, int seed, int octaves)
        {
            float sum = 0f;
            float norm = 0f;
            float amp = 1f;
            float freq = 1f;

            for (int o = 0; o < octaves; o++)
            {
                float n = PlanetaryHabitatSystem.SampleFbm2D(x * freq, z * freq, seed + o * 101, octaves: 1);
                float ridge = 1f - Math.Abs(n * 2f - 1f);
                sum += ridge * ridge * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.04f;
            }

            return norm > 1e-6f ? sum / norm : 0f;
        }

        private static float RadialInfluence(float x, float z, float cx, float cz, float innerR, float outerR)
        {
            float d = Distance2(x, z, cx, cz);
            return 1f - Smoothstep(innerR, outerR, d);
        }

        private static float BandMask(float value, float center, float halfWidth)
        {
            float d = Math.Abs(value - center);
            return 1f - Smoothstep(0f, halfWidth, d);
        }

        private static float Distance2(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float Smoothstep(float edge0, float edge1, float x)
        {
            if (Math.Abs(edge1 - edge0) < 1e-6f)
                return x >= edge1 ? 1f : 0f;
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        private static float SafeFinite(float v, float fallback) => IsFinite(v) ? v : fallback;

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
