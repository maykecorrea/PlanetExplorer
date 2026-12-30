using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.MarDeNevoa
{
    /// <summary>
    /// Pure C# 9.0 (zero UnityEngine) terrain sculpting and 6-layer PBR soil blending rules
    /// for <b>Fase 9 -- Mar de Nevoa Omega</b> (2000m x 2000m oceanic ionic storm theater).
    /// </summary>
    public static class MarDeNevoaTerrainSculptRules
    {
        public const int SoilLayerCount = 6;

        // Verified Textures/PBR/ layer indices matching Mat_MarDeNevoa_IonicSea_AAA
        public const int LayerHullSlate = 0;         // _Control0.r: mat_slate_armor (storm slate hull)
        public const int LayerSaltFoamIce = 1;       // _Control0.g: ground_ice (salt-crusted ice/foam)
        public const int LayerWetMudShoal = 2;       // _Control0.b: ground_mud (wet mud shoal)
        public const int LayerBasaltCliff = 3;       // _Control0.a: mat_basalt_ore (dark basalt rock cliff, triplanar)
        public const int LayerAsphaltDeck = 4;       // _Control1.r: ground_asphalt (asphalt deck apron)
        public const int LayerIonicCrystalVein = 5;  // _Control1.g: ground_pbr_03_crystal_vein_bedrock (ionic crystal vein bedrock)

        // Habitat centers matching MarDeNevoaWorldData.GetPlanetaryHabitats()
        private const float ProwX = -350f;
        private const float ProwZ = -310f;
        private const float FreightersX = -250f;
        private const float FreightersZ = 10f;
        private const float SaltReefsX = 70f;
        private const float SaltReefsZ = -310f;
        private const float LighthouseX = MarDeNevoaWorldData.LighthouseCenterX;
        private const float LighthouseZ = MarDeNevoaWorldData.LighthouseCenterZ;
        private const float TurbinesX = 310f;
        private const float TurbinesZ = 10f;
        private const float CorsairsX = -245f;
        private const float CorsairsZ = 290f;
        private const float ArenaX = MarDeNevoaWorldData.ArenaCenterX;
        private const float ArenaZ = MarDeNevoaWorldData.ArenaCenterZ;

        // Deterministic offshore basalt sea-stack shelves (cx, cz, radius, peakHeightMeters)
        // Includes original inner shelves plus outer convoy reef trench (R=460..595m) stacks clear of N/S/E/W causeways
        private static readonly float[] SeaStackShelves =
        {
            -445f,  -75f, 44f, 4.2f,
             -52f, -432f, 52f, 4.5f,
             268f, -418f, 48f, 4.4f,
             442f, -265f, 42f, 3.8f,
             455f,  135f, 46f, 4.1f,
            -448f,  355f, 50f, 4.3f,
             -88f,  438f, 48f, 4.2f,
             392f,  365f, 52f, 4.6f,
             112f, -152f, 36f, 3.2f,
            -210f, -210f, 38f, 3.0f,
            // Outer convoy reef trench shelves (clear of ±26m causeways & inner ship hulls)
            -510f, -150f, 48f, 4.6f,
            -490f,  185f, 46f, 4.4f,
             515f, -165f, 50f, 4.5f,
             510f,  195f, 52f, 4.7f,
            -195f, -495f, 54f, 4.6f,
             210f, -490f, 52f, 4.5f,
            -215f,  495f, 54f, 4.6f,
             355f,  435f, 50f, 4.8f
        };

        private const int SeedStormSwell = 9103;
        private const int SeedReefRidge = 9227;
        private const int SeedSeaStack = 9349;
        private const int SeedSoilMacro = 9473;
        private const int SeedIonicVein = 9619;
        private const int SeedArchipelagoRim = 9733;

        /// <summary>
        /// Wraps <see cref="MarDeNevoaWorldData.SampleTerrainVisualY"/>, sculpting oceanic ionic
        /// storm swells, the Outer Convoy Reef Ring (R = 460..920m) stitched smoothly from the inner
        /// +-480m theater, basalt sea-stack shelves, and broken misty archipelago rim islets near
        /// R = 940..1000m while guaranteeing EXACT delta == 0 on all walkable convoy decks, reefs,
        /// bridges, pier causeways, Lighthouse plateau (20, 20), Corsair deck (-245, 290),
        /// Imperial Dreadnought Arena (180, 340, R=56m), and outer horizon borders/corners.
        /// </summary>
        public static float SampleTerrainSculptedY(float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return 0f;

            float baseY = MarDeNevoaWorldData.SampleTerrainVisualY(x, z);

            // Hard invariant: keep all walkable convoy decks, reefs, bridges, outer ring & pier causeways exact
            MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable)
                return baseY;

            // Hard invariant: protect Lighthouse plateau, Sextant/Corsair deck & Dreadnought broadside/arena
            if (InCircle(x, z, LighthouseX, LighthouseZ, MarDeNevoaWorldData.LighthouseRadius + 4f))
                return baseY;
            if (InCircle(x, z, ArenaX, ArenaZ, MarDeNevoaWorldData.ArenaRadius + 8f))
                return baseY;
            if (x >= -394f && x <= -96f && z >= 206f && z <= 379f)
                return baseY;
            if (x >= -14f && x <= 264f && z >= 221f && z <= 394f)
                return baseY;

            // Hard invariant: keep open storm horizon borders and extreme corners exact for seamless vista skirt
            float absX = Math.Abs(x);
            float absZ = Math.Abs(z);
            if (absX >= 992f || absZ >= 992f)
                return baseY;

            float cornerDist = (float)Math.Sqrt(x * x + z * z);
            if (cornerDist >= 1360f)
                return baseY;

            // Smooth taper masks to avoid clipping ship deck undersides or sharp chunk-edge seams
            float borderFade = 1f - Smoothstep(968f, 992f, Math.Max(absX, absZ));
            float cornerFade = 1f - Smoothstep(1220f, 1360f, cornerDist);
            if (borderFade <= 0.0005f || cornerFade <= 0.0005f)
                return baseY;

            float edgeMargin = 9.0f;
            int clearNeighbors = 0;
            if (!IsProtectedDeckSurface(x + edgeMargin, z)) clearNeighbors++;
            if (!IsProtectedDeckSurface(x - edgeMargin, z)) clearNeighbors++;
            if (!IsProtectedDeckSurface(x, z + edgeMargin)) clearNeighbors++;
            if (!IsProtectedDeckSurface(x, z - edgeMargin)) clearNeighbors++;
            float deckFade = clearNeighbors * 0.25f;
            if (deckFade <= 0.0005f)
                return baseY;

            float lighthouseDist = Dist(x, z, LighthouseX, LighthouseZ);
            float lighthouseFade = Smoothstep(MarDeNevoaWorldData.LighthouseRadius + 4f, MarDeNevoaWorldData.LighthouseRadius + 30f, lighthouseDist);

            float arenaDist = Dist(x, z, ArenaX, ArenaZ);
            float arenaFade = Smoothstep(MarDeNevoaWorldData.ArenaRadius + 8f, MarDeNevoaWorldData.ArenaRadius + 36f, arenaDist);

            float mask = borderFade * cornerFade * deckFade * lighthouseFade * arenaFade;
            if (mask <= 0.0005f)
                return baseY;

            // Calm barometric eye dampens swells right outside the Lighthouse ring
            float eyeCalm = Smoothstep(MarDeNevoaWorldData.LighthouseRadius + 10f, MarDeNevoaWorldData.LighthouseRadius + 95f, lighthouseDist);

            // 1. Oceanic ionic storm swells (directional gale trains + cross-chop harmonics)
            float galeCoord = x * 0.022f - z * 0.016f;
            float crossCoord = x * 0.013f + z * 0.027f;
            float swellNoise = PlanetaryHabitatSystem.SampleFbm2D(x * 0.009f + 3.1f, z * 0.009f - 4.7f, SeedStormSwell, 2);
            float primarySwell = (float)Math.Sin(galeCoord + swellNoise * 2.4f) * 1.95f;
            float chopSwell = (float)Math.Cos(crossCoord - swellNoise * 1.6f) * 0.95f;
            float stormSwellDelta = (primarySwell + chopSwell) * (0.35f + 0.65f * eyeCalm);

            // 2. Salt-reef ridges (ridged FBM crests strongest around southern reefs and Outer Convoy Reef Ring R=460..920m)
            float innerReefInf = EllipseInfluence(x, z, SaltReefsX, SaltReefsZ, 260f, 155f);
            float outerReefBand = Smoothstep(440f, 505f, cornerDist) * (1f - Smoothstep(890f, 940f, cornerDist));
            float reefInfluence = 0.35f + 0.65f * Math.Max(innerReefInf, outerReefBand * 0.88f);
            float ridged = SampleRidged2D(x * 0.016f - 7.4f, z * 0.016f + 5.2f, SeedReefRidge, 3);
            float saltReefDelta = (ridged - 0.32f) * 3.8f * reefInfluence;

            // 3. Sea-stack shelves (stepped basalt/salt shoal plateaus in deep storm basins & outer reef trench)
            float shelfNoise = PlanetaryHabitatSystem.SampleFbm2D(x * 0.012f + 11.7f, z * 0.012f - 8.3f, SeedSeaStack, 3);
            float shelfPhase = shelfNoise * 4.6f;
            float shelfStep = (float)(Math.Floor(shelfPhase) + Math.Tanh((shelfPhase - Math.Floor(shelfPhase) - 0.5) * 4.5) * 0.5 + 0.5);
            float seaStackDelta = (shelfStep / 4.6f - 0.5f) * 2.9f + SampleSeaStackShelves(x, z);

            // 4. Misty archipelago rim (broken basalt barrier islets near R=940..1000m, tapering cleanly before 992m edge)
            float archipelagoBand = Smoothstep(926f, 954f, cornerDist) * (1f - Smoothstep(972f, 992f, cornerDist));
            float archipelagoDelta = 0f;
            if (archipelagoBand > 0.001f)
            {
                float rimRidge = SampleRidged2D(x * 0.0085f + 2.3f, z * 0.0085f - 6.1f, SeedArchipelagoRim, 3);
                float rimBreak = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0052f - 9.2f, z * 0.0052f + 4.4f, SeedArchipelagoRim + 53, 2);
                float isletShape = Smoothstep(0.42f, 0.80f, rimBreak) * Smoothstep(0.28f, 0.86f, rimRidge);
                archipelagoDelta = isletShape * 19.5f * archipelagoBand;
            }

            float rawDelta = (stormSwellDelta + saltReefDelta + seaStackDelta) * mask + archipelagoDelta * mask;
            float clampedDelta = Clamp(rawDelta, -4.2f, archipelagoBand > 0.05f ? 21.0f : 5.2f);
            float y = baseY + clampedDelta;

            // Never push inner/trench off-path terrain above underside clearance of Y=0 ship decks;
            // outer archipelago rim islets (R >= 928m, clear of decks & causeways via deckFade) may crest above sea fog.
            if (cornerDist < 928f)
            {
                const float maxOffDeckHeight = -2.4f;
                if (clampedDelta > 0f && y > maxOffDeckHeight)
                    y = Math.Max(baseY, maxOffDeckHeight);
            }
            else if (y > 6.5f)
            {
                y = 6.5f;
            }

            return IsFinite(y) ? y : baseY;
        }

        /// <summary>
        /// Computes normalized 6-layer PBR soil weights, storm-drenched wetness sheen, and
        /// electric-blue ionic current vein emissivity:
        /// L0 = mat_slate_armor (storm slate hull),
        /// L1 = ground_ice (salt-crusted ice/foam),
        /// L2 = ground_mud (wet mud shoal),
        /// L3 = mat_basalt_ore (dark basalt rock cliff, triplanar),
        /// L4 = ground_asphalt (asphalt deck apron),
        /// L5 = ground_pbr_03_crystal_vein_bedrock (ionic crystal vein bedrock).
        /// </summary>
        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float heightY, float slope01)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);
            float h = SafeFinite(heightY, -10.5f);
            float slope = Clamp01(SafeFinite(slope01, 0f));

            float macro = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.0082f, sz * 0.0082f, SeedSoilMacro, 3);
            float vein = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.023f + 13.7f, sz * 0.023f - 9.4f, SeedIonicVein, 2);

            float radialDist = (float)Math.Sqrt(sx * sx + sz * sz);
            float outerReefBeltMask = Smoothstep(460f, 540f, radialDist) * (1f - Smoothstep(890f, 945f, radialDist));
            float archipelagoMask = Smoothstep(922f, 954f, radialDist) * (1f - Smoothstep(984f, 1000f, radialDist));

            float prowMask = RadialInfluence(sx, sz, ProwX, ProwZ, 45f, 145f);
            float freighterMask = EllipseInfluence(sx, sz, FreightersX, FreightersZ, 165f, 195f);
            float reefMask = Math.Max(
                Math.Max(
                    RadialInfluence(sx, sz, -110f, -315f, 45f, 130f),
                    Math.Max(
                        RadialInfluence(sx, sz, 145f, -315f, 48f, 136f),
                        RadialInfluence(sx, sz, 330f, -180f, 38f, 118f))),
                outerReefBeltMask * 0.52f);
            float lighthouseMask = RadialInfluence(sx, sz, LighthouseX, LighthouseZ, 50f, 148f);
            float turbineMask = RadialInfluence(sx, sz, TurbinesX, TurbinesZ, 55f, 152f);
            float corsairMask = EllipseInfluence(sx, sz, CorsairsX, CorsairsZ, 165f, 115f);
            float arenaMask = RadialInfluence(sx, sz, ArenaX, ArenaZ, 48f, 145f);

            float deckApronMask = Math.Max(
                Math.Max(freighterMask, corsairMask),
                Math.Max(arenaMask, lighthouseMask * 0.72f));

            float seaStackMask = ComputeSeaStackMask(sx, sz);
            float crestFactor = Smoothstep(-11.2f, -5.8f, h);
            float troughFactor = 1f - Smoothstep(-14.5f, -9.2f, h);

            // L0: Storm slate hull (primary deep storm ocean & iron-washed ship shadows)
            float w0 = 0.72f
                     + prowMask * 0.68f
                     + turbineMask * 0.60f
                     + arenaMask * 0.48f
                     + troughFactor * 0.56f
                     + (1f - macro) * 0.30f;

            // L1: Salt-crusted ice/foam (wave crests, Ionic Salt Reefs, outer convoy belt & frothy wakes)
            float foamWave = Smoothstep(0.56f, 0.84f, (float)(0.5 + 0.5 * Math.Sin((sx * 0.022f - sz * 0.016f) + vein * 2.1f)));
            float w1 = reefMask * 1.18f
                     + crestFactor * 0.82f
                     + foamWave * 0.42f
                     + lighthouseMask * 0.25f;

            // L2: Wet mud shoal (shallow storm basins, salt-reef skirts & outer tide flats)
            float w2 = troughFactor * 0.64f
                     + reefMask * 0.36f
                     + macro * 0.48f
                     + Smoothstep(0.32f, 0.72f, 1f - Math.Abs(h + 10.2f) * 0.28f) * 0.35f;

            // L3: Dark basalt rock cliff (strongly slope-driven for shader triplanar projection + archipelago rim)
            float outerCliff = Smoothstep(680f, 950f, Math.Max(Math.Abs(sx), Math.Abs(sz)));
            float w3 = Smoothstep(0.15f, 0.48f, slope) * 2.65f
                     + Smoothstep(0.08f, 0.22f, slope) * 0.46f * (0.5f + macro * 0.5f)
                     + seaStackMask * 0.72f
                     + archipelagoMask * 0.95f
                     + outerCliff * 0.32f;

            // L4: Asphalt deck apron (under Freighters, Sextant/Corsair flank & Dreadnought broadside)
            float w4 = freighterMask * 0.90f
                     + corsairMask * 0.84f
                     + arenaMask * 0.82f
                     + prowMask * 0.42f
                     + turbineMask * 0.46f;

            // L5: Ionic crystal vein bedrock (storm current lines, Lighthouse eye ring, reef fractures & outer belt)
            float currentMask = ComputeIonicCurrentMask(sx, sz, vein);
            float w5 = currentMask * 1.15f
                     + reefMask * 0.58f
                     + lighthouseMask * 0.62f
                     + turbineMask * 0.34f;

            // Suppress flat deck/shoal layers on steep sea-stack faces so L3 basalt cliff reads crisply
            float flatKeep = 1f - Smoothstep(0.28f, 0.60f, slope) * 0.80f;
            w0 *= flatKeep;
            w2 *= flatKeep;
            w4 *= flatKeep;

            // High Wetness01 across storm sea, shoals, wave troughs & rain-lashed decks
            float seaWet = 0.66f + troughFactor * 0.22f + foamWave * 0.12f;
            float deckWet = deckApronMask * 0.82f;
            float cliffDryFactor = 1f - Smoothstep(0.32f, 0.68f, slope) * 0.48f;
            float wetness = Clamp01(Math.Max(seaWet, Math.Max(deckWet, reefMask * 0.86f)) * cliffDryFactor);

            // Electric-blue Emissive01 along ionic storm currents, Lighthouse eye & salt-reef fissures
            float emissive = ComputeIonicEmissive(sx, sz, vein, currentMask, reefMask, lighthouseMask, turbineMask);

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness, emissive);
        }

        private static bool IsProtectedDeckSurface(float x, float z)
        {
            MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable) return true;
            if (InCircle(x, z, LighthouseX, LighthouseZ, MarDeNevoaWorldData.LighthouseRadius + 4f)) return true;
            if (InCircle(x, z, ArenaX, ArenaZ, MarDeNevoaWorldData.ArenaRadius + 8f)) return true;
            if (x >= -394f && x <= -96f && z >= 206f && z <= 379f) return true;
            if (x >= -14f && x <= 264f && z >= 221f && z <= 394f) return true;
            return false;
        }

        private static float SampleSeaStackShelves(float x, float z)
        {
            float lift = 0f;
            for (int i = 0; i < SeaStackShelves.Length; i += 4)
            {
                float cx = SeaStackShelves[i];
                float cz = SeaStackShelves[i + 1];
                float r = SeaStackShelves[i + 2];
                float peak = SeaStackShelves[i + 3];
                float d = Dist(x, z, cx, cz) / r;
                if (d >= 1.15f)
                    continue;
                // Flat-topped coastal sea-stack profile with steep basalt drop-off
                float shelf = 1f - Smoothstep(0.32f, 1.05f, d);
                lift = Math.Max(lift, peak * shelf * shelf);
            }
            return lift;
        }

        private static float ComputeSeaStackMask(float x, float z)
        {
            float mask = 0f;
            for (int i = 0; i < SeaStackShelves.Length; i += 4)
            {
                float d = Dist(x, z, SeaStackShelves[i], SeaStackShelves[i + 1]) / SeaStackShelves[i + 2];
                if (d < 1.25f)
                    mask = Math.Max(mask, 1f - Smoothstep(0.25f, 1.15f, d));
            }
            return mask;
        }

        private static float ComputeIonicCurrentMask(float x, float z, float vein)
        {
            // Sharp ribbon veins running along curved oceanic storm currents
            float streamA = 1f - Smoothstep(0.0f, 0.085f, Math.Abs(vein - 0.50f));
            float streamB = 1f - Smoothstep(0.0f, 0.060f, Math.Abs((float)Math.Sin((x * 0.011f + z * 0.008f) + vein * 3.2f)));

            // Concentric current halo surrounding the Lighthouse eye and outer convoy reef rim
            float dEye = Dist(x, z, LighthouseX, LighthouseZ);
            float eyeRing = 1f - Smoothstep(3f, 22f, Math.Abs(dEye - (MarDeNevoaWorldData.LighthouseRadius + 24f)));
            float dOrigin = (float)Math.Sqrt(x * x + z * z);
            float outerRimRing = 1f - Smoothstep(4f, 28f, Math.Abs(dOrigin - MarDeNevoaWorldData.OuterReefRingOuterRadius));

            return Clamp01(Math.Max(Math.Max(streamA * 0.92f, streamB * 0.55f), Math.Max(eyeRing * 0.85f, outerRimRing * 0.65f)));
        }

        private static float ComputeIonicEmissive(
            float x,
            float z,
            float vein,
            float currentMask,
            float reefMask,
            float lighthouseMask,
            float turbineMask)
        {
            float outerFade = 1f - Smoothstep(880f, 976f, Math.Max(Math.Abs(x), Math.Abs(z)));
            float glow = currentMask * outerFade * 0.78f;

            // Cracking electric-blue veins across the southern salt reefs & outer convoy belt
            glow = Math.Max(glow, reefMask * Smoothstep(0.46f, 0.78f, vein) * 0.88f * outerFade);

            // Residual arc discharges around Turbine Graveyard
            glow = Math.Max(glow, turbineMask * Smoothstep(0.56f, 0.84f, vein) * 0.76f);

            // Eye of the Storm harmonic perimeter ring
            float dEye = Dist(x, z, LighthouseX, LighthouseZ);
            float eyePulse = 1f - Smoothstep(2f, 16f, Math.Abs(dEye - (MarDeNevoaWorldData.LighthouseRadius + 20f)));
            glow = Math.Max(glow, eyePulse * 0.92f);

            // Subtle ambient beacon sheen inside the Lighthouse apron
            glow = Math.Max(glow, lighthouseMask * Smoothstep(0.60f, 0.90f, vein) * 0.45f);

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

        private static float RadialInfluence(float x, float z, float cx, float cz, float innerR, float outerR)
        {
            return 1f - Smoothstep(innerR, outerR, Dist(x, z, cx, cz));
        }

        private static float EllipseInfluence(float x, float z, float cx, float cz, float rx, float rz)
        {
            float dx = (x - cx) / Math.Max(1f, rx);
            float dz = (z - cz) / Math.Max(1f, rz);
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            return 1f - Smoothstep(0.35f, 1.15f, d);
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
