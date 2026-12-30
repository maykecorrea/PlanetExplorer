using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.FendaDestrocos
{
    /// <summary>
    /// Pure C# 9.0 (zero UnityEngine) terrain sculpting and 6-layer PBR soil blending rules
    /// for <b>Fase 7 -- Fenda dos Destrocos</b> (2000m x 2000m fractured zero-G derelict graveyard).
    /// </summary>
    public static class FendaDestrocosTerrainSculptRules
    {
        public const int SoilLayerCount = 6;

        // Verified Textures/PBR/ layer indices matching Mat_FendaDestrocos_RiftGraveyard_AAA
        public const int LayerHullSlate = 0;    // _Control0.r: mat_slate_armor
        public const int LayerBasaltOre = 1;    // _Control0.g: mat_basalt_ore
        public const int LayerAsphaltDeck = 2;  // _Control0.b: ground_asphalt
        public const int LayerCliffRock = 3;    // _Control0.a: ground_rock (auto triplanar on steep slopes)
        public const int LayerCrystalVein = 4;  // _Control1.r: ground_pbr_03_crystal_vein_bedrock
        public const int LayerVoidMud = 5;      // _Control1.g: ground_mud

        // Habitat centers matching FendaDestrocosWorldData.GetPlanetaryHabitats()
        private const float TugDocksX = -380f;
        private const float TugDocksZ = -360f;
        private const float FrigatesX = -60f;
        private const float FrigatesZ = -340f;
        private const float CargoDriftX = 310f;
        private const float CargoDriftZ = -240f;
        private const float SpineX = 0f;
        private const float SpineZ = 0f;
        private const float VexCatwalkX = -335f;
        private const float VexCatwalkZ = 30f;
        private const float RealityAnchorsX = -110f;
        private const float RealityAnchorsZ = 290f;
        private const float AirlockX = 210f;
        private const float AirlockZ = 290f;

        // Deterministic off-path impact craters (cx, cz, radius, depthMeters, rimHeightMeters)
        // First 6 preserve the inner +/-480m story core; remaining 9 sculpt the Outer Derelict Fleet Ring
        // strictly clear of the walkable ring deck (R=700..850m) and 4 cardinal causeways.
        private static readonly float[] ImpactCraters =
        {
            -250f, -110f, 52f, 6.2f, 3.8f,
             185f, -385f, 46f, 5.6f, 3.4f,
             395f,  -40f, 58f, 6.8f, 4.2f,
            -395f,  235f, 54f, 6.0f, 3.6f,
             110f,  405f, 44f, 5.0f, 3.1f,
             410f,  155f, 48f, 5.5f, 3.3f,
            // Outer Derelict Fleet inner bay craters (R ~ 580..635m)
            -585f, -225f, 52f, 7.2f, 4.6f,
             560f, -290f, 50f, 6.8f, 4.3f,
             585f,  205f, 48f, 6.6f, 4.1f,
            -520f,  310f, 54f, 7.4f, 4.8f,
             255f, -565f, 50f, 6.8f, 4.4f,
            // Outer perimeter rim craters (R ~ 920..975m)
            -330f, -895f, 54f, 7.8f, 5.2f,
             895f,  380f, 50f, 7.2f, 4.8f,
            -880f, -340f, 52f, 7.5f, 5.0f,
             360f,  890f, 50f, 7.4f, 4.8f
        };

        private const int SeedPlates = 7103;
        private const int SeedShelves = 7219;
        private const int SeedSoilMacro = 7331;
        private const int SeedRiftVein = 7487;
        private const int SeedCanyonWalls = 7621;
        private const int SeedPerimeterRidge = 7853;

        /// <summary>
        /// Wraps <see cref="FendaDestrocosWorldData.SampleTerrainVisualY"/>, adding monumental
        /// fractured asteroid-plate ridges, deep impact craters, jagged rift shelves, soaring
        /// outer canyon walls across the Outer Derelict Fleet Ring (R = 460..920m), and a debris/crater
        /// perimeter ridge near 940..1000m while guaranteeing EXACT delta == 0 on all walkable docks,
        /// decks, catwalks, spine, outer fleet ring, 4 cardinal causeways, airlock antechamber,
        /// boss arena (R = 58m), abyssal chasm beds, and open horizon skirt borders (992m+).
        /// </summary>
        public static float SampleTerrainSculptedY(float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return 0f;

            float sx = x;
            float sz = z;
            float baseY = FendaDestrocosWorldData.SampleTerrainVisualY(sx, sz);

            // Hard invariant: keep all walkable decks, docks, spine, catwalks, bridges, outer ring & causeways exact
            FendaDestrocosWorldData.SampleWalkableFloorY(sx, sz, out bool walkable);
            if (walkable)
                return baseY;

            // Hard invariant: keep abyssal chasm beds exact so glowing chasm slabs stay clean
            if (FendaDestrocosWorldData.IsAbyssalRiftChasm(sx, sz))
                return baseY;

            // Hard invariant: keep open horizon skirt borders (EndlessHorizonVistaRules.VisualSkirtInnerRadiusMeters = 992m) exact
            float absX = Math.Abs(sx);
            float absZ = Math.Abs(sz);
            if (absX >= 992f || absZ >= 992f)
                return baseY;

            float cornerDist = (float)Math.Sqrt(sx * sx + sz * sz);
            if (cornerDist >= 1360f)
                return baseY;

            // Hard invariant: protect Dark Cruiser Boss Arena & Airlock Antechamber + Gate
            if (InCircle(sx, sz, FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ, FendaDestrocosWorldData.ArenaRadius + 8f))
                return baseY;
            if (InCircle(sx, sz, AirlockX, AirlockZ, 60f))
                return baseY;
            if (InCircle(sx, sz, FendaDestrocosWorldData.AirlockGateX, FendaDestrocosWorldData.AirlockGateZ, 24f))
                return baseY;

            // Smooth taper masks to avoid clipping deck undersides or creating horizon edge spikes
            float maxAbs = Math.Max(absX, absZ);
            float borderFade = 1f - Smoothstep(935f, 992f, maxAbs);
            float cornerFade = 1f - Smoothstep(1220f, 1360f, cornerDist);
            if (borderFade <= 0.0005f || cornerFade <= 0.0005f)
                return baseY;

            float deckFade = ClearNeighborsFactor(sx, sz, 9.0f);
            if (deckFade <= 0.0005f)
                return baseY;

            float arenaDist = Dist(sx, sz, FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ);
            float arenaFade = Smoothstep(FendaDestrocosWorldData.ArenaRadius + 8f, FendaDestrocosWorldData.ArenaRadius + 34f, arenaDist);

            float airlockDist = Dist(sx, sz, AirlockX, AirlockZ);
            float airlockFade = Smoothstep(60f, 84f, airlockDist);

            float mask = borderFade * cornerFade * deckFade * arenaFade * airlockFade;
            if (mask <= 0.0005f)
                return baseY;

            // 1. Deepened fractured asteroid-plate ridges
            float ridged = SampleRidged2D(sx * 0.015f + 4.3f, sz * 0.015f - 2.7f, SeedPlates, 3);
            float plateRidgeDelta = (ridged - 0.36f) * 10.5f;

            // 2. Jagged rift shelves (quantized stepped basalt strata)
            float shelfNoise = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.011f - 9.1f, sz * 0.011f + 5.8f, SeedShelves, 3);
            float shelfPhase = shelfNoise * 5.2f;
            float shelfStep = (float)(Math.Floor(shelfPhase) + Math.Tanh((shelfPhase - Math.Floor(shelfPhase) - 0.5) * 4.2) * 0.5 + 0.5);
            float shelfDelta = (shelfStep / 5.2f - 0.5f) * 6.8f;

            // 3. Off-path impact craters with raised fractured ejecta rims (inner + outer fleet ring)
            float craterDelta = SampleImpactCraters(sx, sz);

            // 4. Inner canyon walls (preserved) smoothly stitched into the Outer Derelict Fleet Ring (R = 460..920m)
            float canyonClear = ClearNeighborsFactor(sx, sz, 22.0f);
            float innerOuterBand = Smoothstep(135f, 305f, maxAbs) * (1f - Smoothstep(440f, 520f, maxAbs));
            float fleetRingBand = Smoothstep(440f, 515f, cornerDist) * (1f - Smoothstep(885f, 945f, cornerDist));
            float combinedBand = Math.Max(innerOuterBand, fleetRingBand * 0.92f);
            float farWallFactor = canyonClear * combinedBand * Smoothstep(FendaDestrocosWorldData.ArenaRadius + 24f, FendaDestrocosWorldData.ArenaRadius + 64f, arenaDist);
            float wallRidge = SampleRidged2D(sx * 0.0095f - 6.2f, sz * 0.0095f + 8.4f, SeedCanyonWalls, 3);
            float wallNoise = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.006f + 2.1f, sz * 0.006f - 5.7f, SeedCanyonWalls + 41, 2);
            float canyonWallDelta = farWallFactor * (Smoothstep(0.28f, 0.85f, wallRidge) * 23.5f + (wallNoise - 0.35f) * 8.0f);

            // 5. Crater/debris perimeter ridge framing 940..1000m (open at N/S/E/W causeway termini, fades cleanly to skirt at 992m)
            float perimRingMask = Smoothstep(932f, 956f, maxAbs) * (1f - Smoothstep(974f, 992f, maxAbs));
            float perimNoise = SampleRidged2D(sx * 0.012f + 1.9f, sz * 0.012f - 4.4f, SeedPerimeterRidge, 3);
            float perimDelta = canyonClear * perimRingMask * cornerFade * (Smoothstep(0.20f, 0.82f, perimNoise) * 24.0f + 6.5f);

            // Near-deck terrain stays strictly below deck elevation; far canyon & outer perimeter ridge rise monumentally
            float rawDelta = (plateRidgeDelta + shelfDelta + craterDelta) * mask
                           + (canyonWallDelta + perimDelta) * borderFade * cornerFade;
            float ridgeLift = Clamp01(Math.Max(farWallFactor * 1.35f, perimRingMask * canyonClear * 1.4f));
            float upperClamp = 3.6f + 26.4f * ridgeLift;
            float clampedDelta = Clamp(rawDelta, -12.5f, upperClamp);
            float y = baseY + clampedDelta;

            // Keep terrain safely below OuterFleetRing & cardinal causeways underside (deck Y >= 1.0m)
            if (IsNearWalkableRingOrCauseway(sx, sz, 12.0f))
                y = Math.Min(y, -2.5f);

            return IsFinite(y) ? y : baseY;
        }

        /// <summary>
        /// Computes normalized 6-layer PBR soil weights, metallic apron wetness sheen, and
        /// electric-cyan rift fissure emissivity:
        /// L0 = mat_slate_armor (Dark hull slate),
        /// L1 = mat_basalt_ore (Fractured basalt ore),
        /// L2 = ground_asphalt (Asphalt deck aprons),
        /// L3 = ground_rock (Steep cliff rock, triplanar),
        /// L4 = ground_pbr_03_crystal_vein_bedrock (Electric crystal vein bedrock),
        /// L5 = ground_mud (Void dust / mud).
        /// </summary>
        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float heightY, float slope01)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);
            float h = SafeFinite(heightY, -7.5f);
            float slope = Clamp01(SafeFinite(slope01, 0f));

            float macro = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.0085f, sz * 0.0085f, SeedSoilMacro, 3);
            float vein = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.024f + 17.3f, sz * 0.024f - 11.9f, SeedRiftVein, 2);

            float tugMask = RadialInfluence(sx, sz, TugDocksX, TugDocksZ, 42f, 138f);
            float frigateMask = RadialInfluence(sx, sz, FrigatesX, FrigatesZ, 46f, 152f);
            float cargoMask = RadialInfluence(sx, sz, CargoDriftX, CargoDriftZ, 45f, 146f);
            float spineMask = RadialInfluence(sx, sz, SpineX, SpineZ, 48f, 148f);
            float vexMask = RadialInfluence(sx, sz, VexCatwalkX, VexCatwalkZ, 42f, 140f);
            float beltMask = RadialInfluence(sx, sz, RealityAnchorsX, RealityAnchorsZ, 50f, 165f);
            float airlockMask = RadialInfluence(sx, sz, AirlockX, AirlockZ, 30f, 92f);
            float arenaMask = RadialInfluence(sx, sz, FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ, 48f, 132f);

            float hullApron = Math.Max(
                Math.Max(tugMask, spineMask),
                Math.Max(airlockMask, arenaMask));

            bool inChasm = FendaDestrocosWorldData.IsAbyssalRiftChasm(sx, sz);
            float chasmDist = DistanceToChasmBand(sx, sz);
            float chasmMargin = 1f - Smoothstep(0f, 34f, chasmDist);
            float craterBasin = ComputeCraterBasinMask(sx, sz);
            float craterRim = ComputeCraterRimMask(sx, sz);

            // L0: Dark hull slate (primary derelict deck-shadow floor)
            float w0 = 0.68f
                     + tugMask * 0.62f
                     + frigateMask * 0.54f
                     + spineMask * 0.72f
                     + (1f - macro) * 0.34f;

            // L1: Basalt ore (fractured asteroid plates, outer fleet ring & crater rims)
            float maxAbs = Math.Max(Math.Abs(sx), Math.Abs(sz));
            float distOrigin = (float)Math.Sqrt(sx * sx + sz * sz);
            float outerRidge = Smoothstep(460f, 920f, distOrigin);
            float perimRidge = Smoothstep(928f, 978f, maxAbs);
            float w1 = 0.28f
                     + macro * 0.56f
                     + outerRidge * 0.68f
                     + perimRidge * 0.85f
                     + craterRim * 0.92f;

            // L2: Asphalt deck (industrial cargo aprons, airlock, cruiser bridge & cardinal causeway aprons)
            float northApron = sz >= 360f ? (1f - Smoothstep(14f, 34f, Math.Abs(sx - FendaDestrocosWorldData.NorthCausewayX))) : 0f;
            float southApron = sz <= -390f ? (1f - Smoothstep(14f, 34f, Math.Abs(sx - FendaDestrocosWorldData.SouthCausewayX))) : 0f;
            float westApron = sx <= -420f ? (1f - Smoothstep(14f, 34f, Math.Abs(sz - FendaDestrocosWorldData.WestCausewayZ))) : 0f;
            float eastApron = sx >= 90f ? (1f - Smoothstep(14f, 34f, Math.Abs(sz - FendaDestrocosWorldData.EastCausewayZ))) : 0f;
            float causewayApron = Math.Max(Math.Max(northApron, southApron), Math.Max(westApron, eastApron));
            float outerRingApron = 1f - Smoothstep(18f, 44f, BandSignedDistance(
                distOrigin,
                FendaDestrocosWorldData.OuterFleetRingInnerRadius,
                FendaDestrocosWorldData.OuterFleetRingOuterRadius));
            float w2 = cargoMask * 0.88f
                     + airlockMask * 0.94f
                     + arenaMask * 0.78f
                     + tugMask * 0.36f
                     + causewayApron * 0.52f
                     + outerRingApron * 0.42f;

            // L3: Steep rock cliff (strongly slope-driven for shader triplanar projection)
            float w3 = Smoothstep(0.16f, 0.50f, slope) * 2.55f
                     + Smoothstep(0.08f, 0.24f, slope) * 0.42f * macro;

            // L4: Electric crystal vein bedrock (Reality Anchors belt, rift chasms & fracture seams)
            float seamMask = Smoothstep(0.50f, 0.78f, vein);
            float w4 = beltMask * 1.15f
                     + (inChasm ? 0.85f : 0f)
                     + chasmMargin * 0.72f
                     + seamMask * 0.58f;

            // L5: Void dust / mud (low troughs, crater basins & Vex rust-dust shelves)
            float lowTrough = 1f - Smoothstep(-19.0f, -6.0f, h);
            float w5 = craterBasin * 1.05f
                     + vexMask * 0.74f
                     + lowTrough * 0.52f
                     + frigateMask * 0.28f;

            // Suppress flat metallic/asphalt layers on steep rock faces so L3 triplanar reads crisply
            float flatKeep = 1f - Smoothstep(0.30f, 0.62f, slope) * 0.78f;
            w0 *= flatKeep;
            w2 *= flatKeep;
            w5 *= flatKeep;

            // Emissive01: electric-cyan rift fissures along chasms, anomalies, Reality Anchors & tectonic veins
            float emissive = ComputeRiftEmissive(sx, sz, inChasm, chasmMargin, beltMask, vein);

            // Wetness01: metallic sheen on hull aprons, Tug Docks, Battleship Spine, Airlock & Cruiser bridge
            float apronWet = Math.Max(hullApron * 0.78f, cargoMask * 0.54f);
            float beltWet = beltMask * 0.48f;
            float microWet = Smoothstep(0.58f, 0.82f, macro) * 0.22f;
            float wetness = Clamp01(Math.Max(apronWet, Math.Max(beltWet, microWet)) + emissive * 0.30f);
            wetness *= 1f - Smoothstep(0.26f, 0.60f, slope) * 0.84f;

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness, emissive);
        }

        private static bool IsNearWalkableRingOrCauseway(float sx, float sz, float margin)
        {
            float r = (float)Math.Sqrt(sx * sx + sz * sz);
            if (r >= FendaDestrocosWorldData.OuterFleetRingInnerRadius - margin
                && r <= FendaDestrocosWorldData.OuterFleetRingOuterRadius + margin)
                return true;

            float hw = FendaDestrocosWorldData.OuterCausewayHalfWidth + margin;
            float end = FendaDestrocosWorldData.OuterCausewayEndAbs + margin;
            if (sz >= 380f - margin && sz <= end && Math.Abs(sx - FendaDestrocosWorldData.NorthCausewayX) <= hw) return true;
            if (sz <= -408f + margin && sz >= -end && Math.Abs(sx - FendaDestrocosWorldData.SouthCausewayX) <= hw) return true;
            if (sx <= -435f + margin && sx >= -end && Math.Abs(sz - FendaDestrocosWorldData.WestCausewayZ) <= hw) return true;
            if (sx >= 108f - margin && sx <= end && Math.Abs(sz - FendaDestrocosWorldData.EastCausewayZ) <= hw) return true;
            return false;
        }

        private static float ClearNeighborsFactor(float sx, float sz, float margin)
        {
            int clearNeighbors = 0;
            if (!IsProtectedDeckOrChasm(sx + margin, sz)) clearNeighbors++;
            if (!IsProtectedDeckOrChasm(sx - margin, sz)) clearNeighbors++;
            if (!IsProtectedDeckOrChasm(sx, sz + margin)) clearNeighbors++;
            if (!IsProtectedDeckOrChasm(sx, sz - margin)) clearNeighbors++;
            return clearNeighbors * 0.25f;
        }

        private static bool IsProtectedDeckOrChasm(float x, float z)
        {
            FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable || FendaDestrocosWorldData.IsAbyssalRiftChasm(x, z);
        }

        private static float SampleImpactCraters(float x, float z)
        {
            float delta = 0f;
            for (int i = 0; i < ImpactCraters.Length; i += 5)
            {
                float cx = ImpactCraters[i];
                float cz = ImpactCraters[i + 1];
                float r = ImpactCraters[i + 2];
                float depth = ImpactCraters[i + 3];
                float rim = ImpactCraters[i + 4];

                float d = Dist(x, z, cx, cz) / r;
                if (d >= 1.45f)
                    continue;

                if (d < 0.85f)
                {
                    float t = d / 0.85f;
                    delta -= depth * (1f - t * t);
                }

                float rimDist = Math.Abs(d - 0.96f);
                if (rimDist < 0.48f)
                {
                    float rt = 1f - rimDist / 0.48f;
                    delta += rim * rt * rt;
                }
            }
            return delta;
        }

        private static float ComputeCraterBasinMask(float x, float z)
        {
            float mask = 0f;
            for (int i = 0; i < ImpactCraters.Length; i += 5)
            {
                float d = Dist(x, z, ImpactCraters[i], ImpactCraters[i + 1]) / ImpactCraters[i + 2];
                if (d < 0.92f)
                    mask = Math.Max(mask, 1f - Smoothstep(0.20f, 0.92f, d));
            }
            return mask;
        }

        private static float ComputeCraterRimMask(float x, float z)
        {
            float mask = 0f;
            for (int i = 0; i < ImpactCraters.Length; i += 5)
            {
                float d = Dist(x, z, ImpactCraters[i], ImpactCraters[i + 1]) / ImpactCraters[i + 2];
                float rimBand = 1f - Smoothstep(0.05f, 0.36f, Math.Abs(d - 0.96f));
                mask = Math.Max(mask, rimBand);
            }
            return mask;
        }

        private static float DistanceToChasmBand(float x, float z)
        {
            // Approximate distance to the three canonical chasm zones in FendaDestrocosWorldData.IsAbyssalRiftChasm
            float dArena = Dist(x, z, FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ);
            float arenaMoatDist = BandSignedDistance(
                dArena,
                FendaDestrocosWorldData.ArenaRadius + 2.5f,
                FendaDestrocosWorldData.ArenaRadius + 38f);

            float southDist = RectSignedDistance(x, z, -420f, 140f, -245f, -185f);
            float northDist = RectSignedDistance(x, z, -220f, 90f, 120f, 178f);
            return Math.Min(arenaMoatDist, Math.Min(southDist, northDist));
        }

        private static float ComputeRiftEmissive(
            float x,
            float z,
            bool inChasm,
            float chasmMargin,
            float beltMask,
            float vein)
        {
            float glow = inChasm ? 0.88f : 0f;

            // Electric-cyan fissure glow hugging rift chasm lips
            glow = Math.Max(glow, chasmMargin * Smoothstep(0.38f, 0.72f, vein) * 0.92f);

            // Surface rift anomaly glow pockets
            if (FendaDestrocosWorldData.IsSurfaceRiftAnomaly(x, z))
                glow = Math.Max(glow, 0.95f);

            // Reality Anchor resonance ring glow
            float beltDist = Dist(x, z, RealityAnchorsX, RealityAnchorsZ);
            float beltRing = 1f - Smoothstep(2f, 14f, Math.Abs(beltDist - 62f));
            glow = Math.Max(glow, beltRing * 0.78f);
            glow = Math.Max(glow, beltMask * Smoothstep(0.62f, 0.88f, vein) * 0.65f);

            // Sharp fractured tectonic cyan fissures across off-path void terrain & outer fleet ring
            float fissure = 1f - Smoothstep(0.0f, 0.065f, Math.Abs(vein - 0.50f));
            float outerFade = 1f - Smoothstep(880f, 985f, Math.Max(Math.Abs(x), Math.Abs(z)));
            glow = Math.Max(glow, fissure * outerFade * 0.52f);

            return Clamp01(glow);
        }

        private static float SampleRidged2D(float x, float z, int seed, int octaves)
        {
            float amp = 0.55f;
            float freq = 1.0f;
            float sum = 0f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = PlanetaryHabitatSystem.SampleFbm2D(x * freq, z * freq, seed + i * 97, 1);
                float ridge = 1f - Math.Abs(n * 2f - 1f);
                sum += ridge * ridge * amp;
                norm += amp;
                freq *= 2.05f;
                amp *= 0.48f;
            }
            return norm > 1e-6f ? sum / norm : 0f;
        }

        private static float BandSignedDistance(float value, float min, float max)
        {
            if (value < min) return min - value;
            if (value > max) return value - max;
            return 0f;
        }

        private static float RectSignedDistance(float x, float z, float minX, float maxX, float minZ, float maxZ)
        {
            float dx = BandSignedDistance(x, minX, maxX);
            float dz = BandSignedDistance(z, minZ, maxZ);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float RadialInfluence(float x, float z, float cx, float cz, float innerR, float outerR)
        {
            return 1f - Smoothstep(innerR, outerR, Dist(x, z, cx, cz));
        }

        private static bool InCircle(float x, float z, float cx, float cz, float r)
        {
            float dx = x - cx;
            float dz = z - cz;
            return (dx * dx + dz * dz) <= (r * r);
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

        private static float Clamp(float v, float min, float max)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return 0f;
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
