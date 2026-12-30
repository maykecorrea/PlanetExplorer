using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.CoracaoAnu
{
    /// <summary>
    /// Pure C# 9.0 (zero UnityEngine) terrain sculpting and 6-layer PBR soil blending rules
    /// for <b>Fase 10 - Coracao Estilhacado de ANU</b> (2000m x 2000m Three-Wing Cosmic Butterfly).
    /// Sculpts radiant stepped terraces flanking the Golden Past Wing (-330, 40), crisp faceted
    /// crystalline mesas flanking the Cyan Future Wing (330, 40), fractured canyon drama in
    /// the SE Eternal Canyon (300, -240), and a luminous perimeter terrace rim (R = 940..1000m),
    /// while keeping exact delta == 0 on all walkable halls, wings, upper lobes, bridges,
    /// Threshold of Free Will, North Throne Arena (0, 360, R=62m), Outer Astral Terrace Ring
    /// (R = 460..920m), and 4 cardinal astral causeways (+/-980m).
    /// </summary>
    public static class CoracaoAnuTerrainSculptRules
    {
        public const int SoilLayerCount = 6;

        // Layer indices matching Mat_CoracaoAnu_AAA / PD_PlanetaryBiomeTerrainAAA.shader
        public const int LayerCosmicPlaza = 0;         // _Control0.r: ground_plaza
        public const int LayerGoldenTerracotta = 1;    // _Control0.g: ground_terracotta (Golden Past Wing)
        public const int LayerCrystalVeinBedrock = 2;  // _Control0.b: ground_pbr_03_crystal_vein_bedrock (Cyan Future Wing)
        public const int LayerSteepCliffRock = 3;      // _Control0.a: ground_rock (auto triplanar cliff)
        public const int LayerMirrorFrostIce = 4;      // _Control1.r: ground_ice (crystalline specular sheen)
        public const int LayerEternalCanyonSlate = 5;  // _Control1.g: mat_slate_armor (fractured SE canyon & abyss)

        // Habitat reference centers matching CoracaoAnuWorldData.GetPlanetaryHabitats()
        public const float FracturedHallCenterX = 0f;
        public const float FracturedHallCenterZ = -350f;
        public const float OrbitalBastionCenterX = -300f;
        public const float OrbitalBastionCenterZ = -240f;
        public const float EternalCanyonCenterX = 300f;
        public const float EternalCanyonCenterZ = -240f;
        public const float GoldenPastWingCenterX = -330f;
        public const float GoldenPastWingCenterZ = 40f;
        public const float GoldenPastLobeCenterX = -336f;
        public const float GoldenPastLobeCenterZ = 218f;
        public const float PresentSpineCenterX = 0f;
        public const float PresentSpineCenterZ = 20f;
        public const float FreeWillThresholdCenterX = 0f;
        public const float FreeWillThresholdCenterZ = 208f;
        public const float CrystalFutureWingCenterX = 330f;
        public const float CrystalFutureWingCenterZ = 40f;
        public const float CrystalFutureLobeCenterX = 336f;
        public const float CrystalFutureLobeCenterZ = 218f;

        // Sculpting bounds keeping abyss features dramatic yet strictly beneath the 0.0m lowest deck
        private const float AbyssCeilingY = -2.6f;
        private const float MaxSculptUp = 8.4f;
        private const float MaxSculptDown = -5.6f;

        // Deterministic noise seeds
        private const int SeedPastTerrace = 10007;
        private const int SeedFutureMesa = 10111;
        private const int SeedFutureFacet = 10223;
        private const int SeedCanyonRift = 10337;
        private const int SeedConvergenceVein = 10453;
        private const int SeedSoilMacro = 10567;

        private struct FractureCrater
        {
            public readonly float X;
            public readonly float Z;
            public readonly float Radius;
            public readonly float Depth;

            public FractureCrater(float x, float z, float radius, float depth)
            {
                X = x;
                Z = z;
                Radius = radius;
                Depth = depth;
            }
        }

        // Fixed tectonic fracture bowls placed strictly off walkable plates in SE Eternal Canyon & flanks
        private static readonly FractureCrater[] s_canyonCraters =
        {
            new FractureCrater(178f, -158f, 38f, 3.2f),
            new FractureCrater(204f, -382f, 34f, 2.8f),
            new FractureCrater(428f, -172f, 36f, 3.0f),
            new FractureCrater(432f, -318f, 32f, 2.6f),
            new FractureCrater(-176f, -162f, 30f, 2.0f)
        };

        /// <summary>
        /// Wraps <see cref="CoracaoAnuWorldData.SampleTerrainVisualY"/> with Three-Wing Cosmic Butterfly
        /// abyss sculpting: radiant stepped terraces on the Golden Past Wing, crisp faceted crystalline
        /// mesas on the Cyan Future Wing, and fractured canyon drama in SE Eternal Canyon.
        /// Guarantees exact delta == 0 on ALL walkable halls, wings, upper lobes, bridges,
        /// Threshold of Free Will, North Throne Arena (0, 360, R=62m), and outer horizon edges.
        /// </summary>
        public static float SampleTerrainSculptedY(float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return -14.0f;

            float baseY = CoracaoAnuWorldData.SampleTerrainVisualY(x, z);

            // Outer cosmic void boundary stays strictly unperturbed
            float maxAbs = Math.Max(Math.Abs(x), Math.Abs(z));
            if (maxAbs >= 994f)
                return baseY;

            // Exact delta == 0 on ALL walkable floors, wings, bridges, Threshold, Throne Arena,
            // Outer Astral Terrace Ring (R=460..920m), and 4 cardinal astral causeways (+/-980m)
            CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable)
                return baseY;

            float distFromOrigin = Distance2(x, z, 0f, 0f);

            // Luminous perimeter terrace rim sculpt (R = 928..992m) framing the 2000x2000m horizon
            if (distFromOrigin >= CoracaoAnuWorldData.OuterRingOuterRadius + 6f)
            {
                float rimMask = Smoothstep(CoracaoAnuWorldData.OuterRingOuterRadius + 8f, CoracaoAnuWorldData.OuterPerimeterRimInnerRadius + 10f, distFromOrigin)
                              * (1f - Smoothstep(984f, 996f, distFromOrigin))
                              * (1f - Smoothstep(960f, 992f, maxAbs));
                if (rimMask <= 0.001f)
                    return baseY;

                float ang = (float)Math.Atan2(z, x);
                float ridge = SampleRidged2D(x * 0.016f + 1.7f, z * 0.016f - 2.9f, SeedConvergenceVein, octaves: 3);
                float crownWave = (float)Math.Cos(ang * 16.0) * 0.45f + (float)Math.Sin(ang * 8.0) * 0.30f;
                float rimDelta = Clamp((ridge * 2.1f + crownWave - 0.35f) * rimMask, -2.4f, 2.2f);
                float rimY = baseY + rimDelta;
                if (rimY > AbyssCeilingY) rimY = AbyssCeilingY;
                if (distFromOrigin > 1020f) rimY = Math.Min(rimY, -12.0f);
                return IsFinite(rimY) ? rimY : baseY;
            }

            // Extra strict collar outside North Throne Arena (0, 360, R = 62m)
            float arenaDist = Distance2(x, z, CoracaoAnuWorldData.ArenaCenterX, CoracaoAnuWorldData.ArenaCenterZ);
            float arenaFade = Smoothstep(CoracaoAnuWorldData.ArenaRadius + 2f, CoracaoAnuWorldData.ArenaRadius + 20f, arenaDist);
            if (arenaFade <= 0.001f)
                return baseY;

            // Smooth fade stitching inner abyss sculpting cleanly into the Outer Astral Terrace Ring seam
            float borderFade = 1f - Smoothstep(426f, CoracaoAnuWorldData.OuterRingInnerRadius - 2f, distFromOrigin);
            if (borderFade <= 0.001f)
                return baseY;

            // Gentle collar beside walkable butterfly plates so risers never clip thin deck trims
            float deckMargin = 9.0f;
            int clearNeighbors = 0;
            if (!IsWalkable(x + deckMargin, z)) clearNeighbors++;
            if (!IsWalkable(x - deckMargin, z)) clearNeighbors++;
            if (!IsWalkable(x, z + deckMargin)) clearNeighbors++;
            if (!IsWalkable(x, z - deckMargin)) clearNeighbors++;
            float deckFade = clearNeighbors * 0.25f;
            if (deckFade <= 0.001f)
                return baseY;

            float mask = borderFade * arenaFade * deckFade;
            if (mask <= 0.001f)
                return baseY;

            // Polarity masks: West Golden Past vs East Cyan Future vs SE Eternal Canyon
            float pastSide = Smoothstep(48f, -92f, x);
            float futureSide = Smoothstep(-48f, 92f, x);
            float canyonInfluence = RadialInfluence(x, z, EternalCanyonCenterX, EternalCanyonCenterZ, 95f, 245f);
            float bastionInfluence = RadialInfluence(x, z, OrbitalBastionCenterX, OrbitalBastionCenterZ, 95f, 225f);

            // 1) Golden Past Wing (-330, 40) & Upper Lobe (-336, 218): radiant stepped terraces
            float pastMacro = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0078f + 2.3f, z * 0.0078f - 1.9f, SeedPastTerrace, octaves: 3);
            float dPast = Math.Min(
                Distance2(x, z, GoldenPastWingCenterX, GoldenPastWingCenterZ),
                Distance2(x, z, GoldenPastLobeCenterX, GoldenPastLobeCenterZ) * 1.12f);
            float pastPhase = dPast * 0.036f + (pastMacro - 0.5f) * 1.35f;
            float pastFloor = (float)Math.Floor(pastPhase);
            float pastFrac = pastPhase - pastFloor;
            float pastStep = Smoothstep(0.62f, 0.94f, pastFrac);
            float pastTerraceBand = (float)Math.Cos((pastFloor + pastStep) * 0.92f) * 0.5f + 0.5f;
            float pastHalo = 1f - Smoothstep(130f, 340f, dPast);
            float pastDelta = (pastTerraceBand * 5.2f - 1.4f) * (0.45f + 0.55f * pastHalo)
                            + (bastionInfluence * 2.2f * (pastTerraceBand - 0.35f));
            pastDelta *= pastSide;

            // 2) Cyan Future Wing (330, 40) & Upper Lobe (336, 218): crisp faceted crystalline mesas
            float futureRidge = SampleRidged2D(x * 0.0145f - 3.7f, z * 0.0145f + 4.4f, SeedFutureMesa, octaves: 3);
            float futureFacet = SampleFacetedCrystal(x, z);
            float dFuture = Math.Min(
                Distance2(x, z, CrystalFutureWingCenterX, CrystalFutureWingCenterZ),
                Distance2(x, z, CrystalFutureLobeCenterX, CrystalFutureLobeCenterZ) * 1.12f);
            float futureNorthMask = Smoothstep(-145f, -45f, z);
            // Crisp quantized crystalline plateaus with razor-edged facets
            float mesaHeight = futureRidge * 0.58f + futureFacet * 0.42f;
            float mesaQuant = (float)Math.Floor(mesaHeight * 5.0f) / 5.0f;
            float mesaFrac = mesaHeight * 5.0f - (float)Math.Floor(mesaHeight * 5.0f);
            float crispMesa = mesaQuant + Smoothstep(0.76f, 0.95f, mesaFrac) * 0.2f;
            float futureHalo = 1f - Smoothstep(135f, 340f, dFuture);
            float futureDelta = (crispMesa * 7.6f - 1.8f) * (0.42f + 0.58f * futureHalo) * futureNorthMask;
            futureDelta *= futureSide;

            // 3) SE Eternal Canyon (300, -240): fractured tectonic rift drama & craters
            float canyonRidged = SampleRidged2D(x * 0.021f + 5.1f, z * 0.021f - 6.8f, SeedCanyonRift, octaves: 3);
            float riftGroove = Math.Abs((float)Math.Sin((x * 0.022f - z * 0.019f) + canyonRidged * 1.8f));
            float canyonTrough = -Smoothstep(0.45f, 0.08f, riftGroove) * 4.2f + (canyonRidged - 0.38f) * 5.6f;

            float craterDelta = 0f;
            for (int i = 0; i < s_canyonCraters.Length; i++)
            {
                FractureCrater c = s_canyonCraters[i];
                float d = Distance2(x, z, c.X, c.Z);
                if (d >= c.Radius * 1.48f) continue;
                float norm = d / c.Radius;
                if (norm < 1.0f)
                {
                    float bowl = 1f - norm * norm;
                    craterDelta -= bowl * bowl * c.Depth;
                }
                float rimT = (norm - 1.03f) / 0.22f;
                craterDelta += (float)Math.Exp(-(rimT * rimT)) * (c.Depth * 0.62f);
            }
            craterDelta = Clamp(craterDelta, -3.8f, 2.8f);
            float canyonDelta = canyonTrough * canyonInfluence + craterDelta;

            // 4) Central Spine harmonic ribs cradling the cosmic butterfly axis
            float absX = Math.Abs(x);
            float spineCrest = BandMask(absX, 118f, 44f) * (0.65f + 0.35f * (float)Math.Cos(z * 0.026f));
            float spineNotch = 1f - Smoothstep(26f, 68f, absX);
            float spineDelta = spineCrest * 3.1f - spineNotch * 1.4f;

            float rawDelta = (pastDelta + futureDelta + canyonDelta + spineDelta) * mask;
            float delta = Clamp(rawDelta, MaxSculptDown, MaxSculptUp);

            float resultY = baseY + delta;

            // Guarantee sculpted abyss rises never pierce above lowest deck floor (0.0m)
            if (resultY > AbyssCeilingY)
                resultY = AbyssCeilingY;

            // Keep outer corner horizon deep in the cosmic void
            if (distFromOrigin > 1020f)
                resultY = Math.Min(resultY, -12.0f);

            return IsFinite(resultY) ? resultY : baseY;
        }

        /// <summary>
        /// Computes normalized 6-layer soil blend weights plus radiant mirror wetness and
        /// gold-cyan convergence vein emission across the Three-Wing Cosmic Butterfly, Outer
        /// Astral Terrace Ring (R=460..920m), 4 astral causeways (+/-980m), and luminous
        /// perimeter rim (R=940..1000m):
        /// L0 = Cosmic sovereign plaza,
        /// L1 = Golden Past terracotta terraces,
        /// L2 = Cyan Future crystal vein bedrock,
        /// L3 = Steep cliff rock (auto triplanar in PD_PlanetaryBiomeTerrainAAA.shader),
        /// L4 = Mirror frost ice sheen,
        /// L5 = SE Eternal Canyon fractured slate.
        /// </summary>
        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float heightY, float slope01)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);
            float h = SafeFinite(heightY, -14.0f);
            float slope = Clamp01(SafeFinite(slope01, 0f));

            float pastSide = Smoothstep(85f, -95f, sx);
            float futureSide = Smoothstep(-85f, 95f, sx);
            float absX = Math.Abs(sx);
            float distFromOrigin = (float)Math.Sqrt(sx * sx + sz * sz);

            float fbmMacro = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.0085f, sz * 0.0085f, SeedSoilMacro, octaves: 3);
            float fbmVein = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.025f + 4.1f, sz * 0.025f - 8.6f, SeedConvergenceVein, octaves: 3);

            // Habitat proximity masks
            float hallMask = RadialInfluence(sx, sz, FracturedHallCenterX, FracturedHallCenterZ, 78f, 168f);
            float bastionMask = RadialInfluence(sx, sz, OrbitalBastionCenterX, OrbitalBastionCenterZ, 72f, 165f);
            float canyonMask = RadialInfluence(sx, sz, EternalCanyonCenterX, EternalCanyonCenterZ, 78f, 185f);
            float pastWingMask = Math.Max(
                RadialInfluence(sx, sz, GoldenPastWingCenterX, GoldenPastWingCenterZ, 95f, 210f),
                RadialInfluence(sx, sz, GoldenPastLobeCenterX, GoldenPastLobeCenterZ, 68f, 155f));
            float futureWingMask = Math.Max(
                RadialInfluence(sx, sz, CrystalFutureWingCenterX, CrystalFutureWingCenterZ, 95f, 210f),
                RadialInfluence(sx, sz, CrystalFutureLobeCenterX, CrystalFutureLobeCenterZ, 68f, 155f));
            float spineMask = 1f - Smoothstep(42f, 138f, absX);
            float thresholdMask = RadialInfluence(sx, sz, FreeWillThresholdCenterX, FreeWillThresholdCenterZ, 52f, 130f);
            float throneMask = RadialInfluence(sx, sz, CoracaoAnuWorldData.ArenaCenterX, CoracaoAnuWorldData.ArenaCenterZ, 66f, 165f);

            // Outer Astral Terrace Ring (R = 460..920m), 4 cardinal causeways, and luminous perimeter rim (940..1000m)
            float outerRingMask = Smoothstep(442f, CoracaoAnuWorldData.OuterRingInnerRadius + 16f, distFromOrigin)
                                * (1f - Smoothstep(CoracaoAnuWorldData.OuterRingOuterRadius - 12f, CoracaoAnuWorldData.OuterPerimeterRimInnerRadius - 4f, distFromOrigin));
            float rimHaloMask = BandMask(distFromOrigin, 968f, 32f);
            float nsCausewayMask = BandMask(absX, 0f, CoracaoAnuWorldData.OuterCausewayHalfWidth + 16f)
                                 * Smoothstep(420f, 460f, Math.Abs(sz))
                                 * (1f - Smoothstep(960f, 1005f, Math.Abs(sz)));
            float ewCausewayMask = BandMask(sz, 40f, CoracaoAnuWorldData.OuterCausewayHalfWidth + 16f)
                                 * Smoothstep(420f, 460f, absX)
                                 * (1f - Smoothstep(960f, 1005f, absX));
            float causewayMask = Math.Max(nsCausewayMask, ewCausewayMask);
            float outerSouthEastMask = outerRingMask * futureSide * Smoothstep(0f, -320f, sz);

            float futureNorthMask = futureSide * Smoothstep(-165f, -45f, sz);

            // L0: Cosmic sovereign plaza (Spine, Hall, Threshold, Throne Sanctuary rim & 4 astral causeways)
            float w0 = spineMask * 0.78f
                     + hallMask * 0.88f
                     + thresholdMask * 0.82f
                     + throneMask * 0.94f
                     + causewayMask * 0.85f
                     + outerRingMask * 0.24f
                     + (1f - fbmMacro) * 0.16f;

            // L1: Golden Past terracotta (West wing stepped terraces, SW Bastion & West outer astral ring)
            float w1 = pastSide * (0.58f + fbmMacro * 0.42f)
                     + pastWingMask * 0.92f
                     + bastionMask * 0.84f
                     + outerRingMask * pastSide * (0.76f + fbmMacro * 0.30f)
                     + hallMask * 0.24f * pastSide;

            // L2: Cyan Future crystal vein bedrock (East wing mesas, East outer astral ring & convergence seams)
            float convergenceArc = BandMask(absX, 118f, 38f) * Smoothstep(-290f, 310f, sz);
            float w2 = futureNorthMask * (0.86f + fbmVein * 0.44f)
                     + futureWingMask * 0.95f
                     + outerRingMask * futureSide * (0.68f + fbmVein * 0.38f)
                     + convergenceArc * 0.54f
                     + spineMask * 0.34f;

            // L3: Steep cliff rock (strong slope-driven automatic triplanar cliff projection)
            float w3 = Smoothstep(0.14f, 0.44f, slope) * 2.85f
                     + Smoothstep(0.07f, 0.20f, slope) * 0.38f * (canyonMask + futureNorthMask * 0.5f);

            // L4: Mirror frost ice sheen (crystalline mesa caps, outer terrace concentric bands & luminous perimeter rim)
            float elevatedShelf = Smoothstep(-11.5f, -4.5f, h) * (1f - Smoothstep(0.12f, 0.30f, slope));
            float outerBandSheen = outerRingMask * (BandMask(distFromOrigin, 476f, 22f) + BandMask(distFromOrigin, 690f, 28f) + BandMask(distFromOrigin, 904f, 22f));
            float w4 = elevatedShelf * (0.38f + futureNorthMask * 0.56f)
                     + futureWingMask * 0.48f
                     + throneMask * 0.36f
                     + outerBandSheen * 0.55f
                     + rimHaloMask * 0.92f
                     + BandMask(absX, 76f, 26f) * 0.26f;

            // L5: SE Eternal Canyon fractured slate (dark tectonic contrast & deep outer abyss border)
            float edgeAbyss = Smoothstep(925f, 1020f, distFromOrigin);
            float w5 = canyonMask * (1.28f + fbmMacro * 0.36f)
                     + outerSouthEastMask * 0.72f
                     + edgeAbyss * 0.96f
                     + Smoothstep(-13.5f, -20.0f, h) * 0.72f;

            // Radiant mirror wetness on crystalline wing shelves, outer terrace ring, rim & flat terraces
            float flatMirror = 1f - Smoothstep(0.06f, 0.26f, slope);
            float mirrorBasin = Smoothstep(-16.5f, -11.0f, h) * flatMirror;
            float wetness = Clamp01(
                0.26f
                + futureWingMask * 0.48f * flatMirror
                + pastWingMask * 0.30f * flatMirror
                + throneMask * 0.38f * flatMirror
                + spineMask * 0.32f * flatMirror
                + outerRingMask * 0.36f * flatMirror
                + rimHaloMask * 0.55f
                + mirrorBasin * 0.28f
                - canyonMask * 0.22f);

            // Gold-cyan convergence vein emission along butterfly spine, wing contours, outer rings & perimeter rim
            float veinPattern = Math.Abs((float)Math.Sin(sx * 0.048f + fbmVein * 4.2f) * (float)Math.Cos(sz * 0.048f - fbmVein * 3.4f));
            float fineVein = Smoothstep(0.20f, 0.02f, veinPattern);
            float throneRing = BandMask(Distance2(sx, sz, CoracaoAnuWorldData.ArenaCenterX, CoracaoAnuWorldData.ArenaCenterZ), CoracaoAnuWorldData.ArenaRadius + 16f, 22f);
            float pastRing = BandMask(Distance2(sx, sz, GoldenPastWingCenterX, GoldenPastWingCenterZ), 146f, 28f);
            float futureRing = BandMask(Distance2(sx, sz, CrystalFutureWingCenterX, CrystalFutureWingCenterZ), 146f, 28f);
            float spineVein = BandMask(absX, 52f, 24f) * (1f - Smoothstep(380f, 960f, Math.Abs(sz)));
            float outerConcentricVeins = BandMask(distFromOrigin, 470f, 18f) * 0.65f
                                       + BandMask(distFromOrigin, 690f, 20f) * 0.48f
                                       + BandMask(distFromOrigin, 912f, 18f) * 0.62f;

            float emissive = Clamp01(
                fineVein * (0.28f + 0.56f * (futureWingMask + pastWingMask * 0.72f + spineMask * 0.65f + outerRingMask * 0.50f))
                + throneRing * 0.64f
                + pastRing * 0.48f
                + futureRing * 0.58f
                + spineVein * 0.46f
                + outerConcentricVeins
                + rimHaloMask * 0.88f
                + causewayMask * 0.34f
                + canyonMask * fineVein * 0.25f);

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness, emissive);
        }

        private static float SampleFacetedCrystal(float x, float z)
        {
            // Tri-axial angular crystal plane interference creating crisp hexagonal facets
            float a = (float)Math.Abs(Math.Sin(x * 0.028f + z * 0.016f));
            float b = (float)Math.Abs(Math.Sin(-x * 0.014f + z * 0.030f));
            float c = (float)Math.Abs(Math.Sin(x * 0.016f - z * 0.026f));
            float noise = PlanetaryHabitatSystem.SampleFbm2D(x * 0.022f, z * 0.022f, SeedFutureFacet, octaves: 2);
            return Clamp01((Math.Max(a, Math.Max(b, c)) * 0.72f + noise * 0.28f));
        }

        private static bool IsWalkable(float x, float z)
        {
            CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out bool ok);
            return ok;
        }

        private static float SampleRidged2D(float x, float z, int seed, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = PlanetaryHabitatSystem.SampleValueNoise2D(x * freq, z * freq, seed + i * 197);
                float r = 1f - Math.Abs(n * 2f - 1f);
                sum += r * r * amp;
                norm += amp;
                freq *= 2.04f;
                amp *= 0.5f;
            }
            return norm > 0f ? Clamp01(sum / norm) : 0f;
        }

        private static float RadialInfluence(float x, float z, float cx, float cz, float innerR, float outerR)
        {
            float d = Distance2(x, z, cx, cz);
            return 1f - Smoothstep(innerR, outerR, d);
        }

        private static float BandMask(float value, float center, float halfWidth)
        {
            float t = Math.Abs(value - center) / Math.Max(0.001f, halfWidth);
            return 1f - Smoothstep(0f, 1f, t);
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

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static float SafeFinite(float v, float fallback) => IsFinite(v) ? v : fallback;
    }
}
