using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.CoracaoAnu
{
    /// <summary>
    /// Pure C# 9.0 (zero UnityEngine) terrain sculpting and 6-layer sunlit coastal PBR soil rules
    /// for <b>Epilogo - Porto Livre de ANU</b> (1000m x 1000m Reborn Coastal Harbor Capital).
    /// Adds soft coastal dunes, terraced harbor gardens, and scenic cliff headlands strictly off
    /// walkable plazas while keeping exact delta == 0 on all 7 habitat centers, plazas, memorial
    /// garden, village, shipyard, checkpoints, cardinal avenues, and coastal sea bed below SeaLevelY.
    /// </summary>
    public static class PortoLivreAnuTerrainSculptRules
    {
        public const int SoilLayerCount = 6;

        // Layer indices matching Mat_PortoLivreAnu_AAA / PD_PlanetaryBiomeTerrainAAA.shader
        public const int LayerCoastalSand = 0;         // _Control0.r: ground_sand
        public const int LayerHarborGrass = 1;         // _Control0.g: ground_grass
        public const int LayerSovereignPlaza = 2;      // _Control0.b: ground_pbr_01_sovereign_plaza
        public const int LayerCliffHeadlandRock = 3;   // _Control0.a: ground_rock (auto triplanar cliff)
        public const int LayerGardenSoil = 4;          // _Control1.r: ground_soil
        public const int LayerSeafoamShore = 5;        // _Control1.g: ground_ice (bright sunlit seafoam sheen)

        // Habitat reference centers matching PortoLivreAnuWorldData.GetPlanetaryHabitats()
        public const float OpenQuayCenterX = 0f;
        public const float OpenQuayCenterZ = -310f;
        public const float CentralPlazaCenterX = 0f;
        public const float CentralPlazaCenterZ = 0f;
        public const float MemorialGardenCenterX = -240f;
        public const float MemorialGardenCenterZ = 225f;
        public const float SurvivorsVillageCenterX = -275f;
        public const float SurvivorsVillageCenterZ = 0f;
        public const float ShipyardCenterX = 280f;
        public const float ShipyardCenterZ = 0f;
        public const float NyraGardenCenterX = -220f;
        public const float NyraGardenCenterZ = -215f;
        public const float AstralPinnacleCenterX = 0f;
        public const float AstralPinnacleCenterZ = 340f;

        // Deterministic noise seeds
        private const int SeedDunes = 10903;
        private const int SeedHeadlands = 10937;
        private const int SeedTerraces = 10973;
        private const int SeedSoilMacro = 10993;

        private struct HeadlandPeak
        {
            public readonly float X;
            public readonly float Z;
            public readonly float Radius;
            public readonly float Height;

            public HeadlandPeak(float x, float z, float radius, float height)
            {
                X = x;
                Z = z;
                Radius = radius;
                Height = height;
            }
        }

        // Diagonal scenic coastal cliff headlands strictly outside walkable plazas & piers
        private static readonly HeadlandPeak[] s_headlands =
        {
            new HeadlandPeak(225f, 245f, 92f, 4.2f),    // NE Golden Cliff Overlook
            new HeadlandPeak(295f, 185f, 74f, 3.4f),    // NE Outer Bluff
            new HeadlandPeak(-315f, 285f, 72f, 3.6f),   // NW Memorial Backdrop Bluff
            new HeadlandPeak(255f, -245f, 88f, 2.8f),   // SE Warm Dune Headland
            new HeadlandPeak(-305f, -265f, 68f, 2.5f)   // SW Garden Ridge Crest
        };

        /// <summary>
        /// Wraps <see cref="PortoLivreAnuWorldData.SampleTerrainVisualY"/> with gentle coastal dunes,
        /// terraced harbor gardens, and scenic cliff headlands strictly off walkable plazas and avenues.
        /// Guarantees exact delta == 0 on all 7 habitat centers, memorial garden, village, shipyard,
        /// checkpoints, cardinal avenues, and the coastal sea bed below SeaLevelY (-2.2f).
        /// </summary>
        public static float SampleTerrainSculptedY(float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return 0f;

            float baseY = PortoLivreAnuWorldData.SampleTerrainVisualY(x, z);

            // Preserve coastal sea bed below SeaLevelY (-2.2f) and outer horizon borders
            if (baseY <= PortoLivreAnuWorldData.SeaLevelY)
                return baseY;

            float maxAbs = Math.Max(Math.Abs(x), Math.Abs(z));
            if (maxAbs >= 468f)
                return baseY;

            // Exact delta == 0 on all 7 habitat flat centers & civic footprints
            if (IsInsideProtectedFlatZone(x, z))
                return baseY;

            // Smooth outer coast attenuation approaching sea level
            float seaFade = Smoothstep(PortoLivreAnuWorldData.SeaLevelY + 0.1f, PortoLivreAnuWorldData.SeaLevelY + 1.85f, baseY);
            if (seaFade <= 0.001f)
                return baseY;

            // Smooth border attenuation
            float borderFade = 1f - Smoothstep(390f, 464f, maxAbs);
            if (borderFade <= 0.001f)
                return baseY;

            // Smooth fade away from the 7 habitat centers, piers, and cardinal avenues
            float clearFade = ComputeClearZoneFade(x, z);
            if (clearFade <= 0.001f)
                return baseY;

            float mask = seaFade * borderFade * clearFade;
            if (mask <= 0.001f)
                return baseY;

            // 1) Soft rolling coastal dunes along sandy harbor coves
            float duneFbm = PlanetaryHabitatSystem.SampleFbm2D(x * 0.011f + 1.7f, z * 0.011f - 2.9f, SeedDunes, octaves: 3);
            float duneRipple = (float)Math.Sin(x * 0.032f + z * 0.024f + duneFbm * 2.2f) * 0.65f + (duneFbm - 0.5f) * 1.45f;
            float dist = (float)Math.Sqrt(x * x + z * z);
            float beachBand = BandMask(dist, 305f, 115f);
            float duneDelta = duneRipple * (0.45f + 0.55f * beachBand);

            // 2) Terraced harbor gardens curving around the outer edges of Nyra's Garden & Memorial
            float gardenMacro = PlanetaryHabitatSystem.SampleFbm2D(x * 0.009f - 3.2f, z * 0.009f + 4.1f, SeedTerraces, octaves: 2);
            float dGarden = Math.Min(
                Distance2(x, z, NyraGardenCenterX, NyraGardenCenterZ),
                Distance2(x, z, MemorialGardenCenterX, MemorialGardenCenterZ));
            float gardenHalo = BandMask(dGarden, 112f, 52f);
            float terracePhase = dGarden * 0.055f + (gardenMacro - 0.5f) * 0.8f;
            float terraceStep = Smoothstep(0.55f, 0.90f, terracePhase - (float)Math.Floor(terracePhase));
            float terraceDelta = (terraceStep * 1.15f - 0.30f) * gardenHalo;

            // 3) Scenic coastal cliff headlands framing the diagonal bay arms
            float headlandDelta = 0f;
            float headlandNoise = PlanetaryHabitatSystem.SampleFbm2D(x * 0.018f + 5.4f, z * 0.018f - 4.8f, SeedHeadlands, octaves: 3);
            for (int i = 0; i < s_headlands.Length; i++)
            {
                HeadlandPeak p = s_headlands[i];
                float d = Distance2(x, z, p.X, p.Z);
                if (d >= p.Radius) continue;
                float dome = 1f - Smoothstep(0.18f, 1.0f, d / p.Radius);
                headlandDelta += dome * dome * p.Height * (0.72f + 0.52f * headlandNoise);
            }

            float delta = Clamp((duneDelta + terraceDelta + headlandDelta) * mask, -0.85f, 4.6f);
            float resultY = baseY + delta;

            // Never push land underneath SeaLevelY inside sculpted masks
            if (resultY < PortoLivreAnuWorldData.SeaLevelY + 0.05f)
                resultY = PortoLivreAnuWorldData.SeaLevelY + 0.05f;

            return IsFinite(resultY) ? resultY : baseY;
        }

        /// <summary>
        /// Computes normalized 6-layer sunlit coastal PBR soil blend weights plus shoreline wetness
        /// and gentle golden harbor shimmer:
        /// L0 = Coastal golden sand,
        /// L1 = Harbor garden grass,
        /// L2 = Sovereign marble plaza,
        /// L3 = Cliff headland rock (auto triplanar in PD_PlanetaryBiomeTerrainAAA.shader),
        /// L4 = Fertile garden soil,
        /// L5 = Bright shoreline seafoam sheen.
        /// </summary>
        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float heightY, float slope01)
        {
            float sx = SafeFinite(x, 0f);
            float sz = SafeFinite(z, 0f);
            float h = SafeFinite(heightY, 0.5f);
            float slope = Clamp01(SafeFinite(slope01, 0f));

            float dist = (float)Math.Sqrt(sx * sx + sz * sz);
            float fbmMacro = PlanetaryHabitatSystem.SampleFbm2D(sx * 0.0095f, sz * 0.0095f, SeedSoilMacro, octaves: 3);

            // Habitat proximity masks
            float plazaMask = RadialInfluence(sx, sz, CentralPlazaCenterX, CentralPlazaCenterZ, 68f, 148f);
            float quayMask = RadialInfluence(sx, sz, OpenQuayCenterX, OpenQuayCenterZ, 56f, 128f);
            float memorialMask = RadialInfluence(sx, sz, MemorialGardenCenterX, MemorialGardenCenterZ, 52f, 132f);
            float villageMask = RadialInfluence(sx, sz, SurvivorsVillageCenterX, SurvivorsVillageCenterZ, 56f, 142f);
            float shipyardMask = RadialInfluence(sx, sz, ShipyardCenterX, ShipyardCenterZ, 68f, 152f);
            float gardenMask = RadialInfluence(sx, sz, NyraGardenCenterX, NyraGardenCenterZ, 58f, 145f);
            float pinnacleMask = RadialInfluence(sx, sz, AstralPinnacleCenterX, AstralPinnacleCenterZ, 58f, 142f);

            // Cardinal avenues keep crisp marble pavement connecting the 4 harbor piers
            float northSouthRoad = (1f - Smoothstep(14f, 34f, Math.Abs(sx))) * (1f - Smoothstep(360f, 425f, Math.Abs(sz)));
            float eastWestRoad = (1f - Smoothstep(14f, 34f, Math.Abs(sz))) * (1f - Smoothstep(360f, 415f, Math.Abs(sx)));
            float roadMask = Math.Max(northSouthRoad, eastWestRoad);

            // Elevation bands relative to golden harbor sea level (-2.2f)
            float shoreZone = BandMask(h, PortoLivreAnuWorldData.SeaLevelY + 1.45f, 1.85f);
            float seafoamZone = 1f - Smoothstep(PortoLivreAnuWorldData.SeaLevelY - 0.1f, PortoLivreAnuWorldData.SeaLevelY + 0.85f, h);

            // L0: Coastal sand (warm shoreline beaches, outer dunes & coves)
            float outerSand = Smoothstep(260f, 395f, dist);
            float w0 = shoreZone * 1.15f
                     + outerSand * (0.68f + fbmMacro * 0.34f)
                     + Smoothstep(-1.4f, 0.2f, h) * (1f - plazaMask) * 0.28f;

            // L1: Harbor grass (Nyra's Mother-Canopy Garden, Village meadows, terraced inland slopes)
            float inlandMask = Smoothstep(PortoLivreAnuWorldData.SeaLevelY + 1.2f, 0.6f, h);
            float w1 = gardenMask * 1.35f
                     + villageMask * 0.88f
                     + memorialMask * 0.72f
                     + inlandMask * (0.44f + fbmMacro * 0.38f) * (1f - plazaMask * 0.85f) * (1f - shipyardMask * 0.80f);

            // L2: Sovereign marble plaza (Central Plaza, Quay, Pinnacle, Shipyard pad & cardinal avenues)
            float w2 = plazaMask * 1.65f
                     + quayMask * 1.15f
                     + pinnacleMask * 1.45f
                     + shipyardMask * 1.12f
                     + roadMask * 1.28f;

            // L3: Cliff headland rock (slope-driven automatic shader triplanar projection)
            float w3 = Smoothstep(0.11f, 0.38f, slope) * 2.95f
                     + Smoothstep(2.1f, 4.4f, h) * (1f - pinnacleMask) * 0.65f;

            // L4: Fertile garden soil (planting beds around Nyra's garden, memorial borders & shipyard skirts)
            float w4 = gardenMask * 0.36f * (1f - fbmMacro)
                     + memorialMask * 0.32f
                     + villageMask * 0.28f
                     + Smoothstep(0.06f, 0.16f, slope) * 0.44f;

            // L5: Bright sunlit seafoam & wet coastal wash band right at SeaLevelY
            float w5 = seafoamZone * 1.55f
                     + (h <= PortoLivreAnuWorldData.SeaLevelY ? 0.90f : 0f);

            // Wetness across sea bed, foam apron, and sunlit morning dew on marble plazas
            float wetness = Clamp01(
                seafoamZone * 0.92f
                + (h <= PortoLivreAnuWorldData.SeaLevelY ? 0.96f : 0f)
                + shoreZone * 0.42f
                + plazaMask * 0.22f
                + quayMask * 0.28f);

            // Subtle golden coastal sunrise shimmer along shoreline arc, central plaza & astral pinnacle
            float plazaRing = BandMask(dist, 58f, 18f);
            float pinnacleRing = BandMask(Distance2(sx, sz, AstralPinnacleCenterX, AstralPinnacleCenterZ), 46f, 16f);
            float emissive = Clamp01(
                seafoamZone * 0.42f * (0.6f + 0.4f * (float)Math.Sin(sx * 0.04f + sz * 0.04f))
                + plazaRing * 0.38f
                + pinnacleRing * 0.46f);

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness, emissive);
        }

        private static bool IsInsideProtectedFlatZone(float x, float z)
        {
            // All 7 habitat cores (CentralPlaza widened 96m -> 112m covering Lyceum NW & Contracts NE)
            if (InCircle(x, z, CentralPlazaCenterX, CentralPlazaCenterZ, 112f)) return true;
            if (InCircle(x, z, OpenQuayCenterX, OpenQuayCenterZ, 76f)) return true;
            if (InCircle(x, z, MemorialGardenCenterX, MemorialGardenCenterZ, 74f)) return true;
            if (InCircle(x, z, SurvivorsVillageCenterX, SurvivorsVillageCenterZ, 82f)) return true;
            if (InCircle(x, z, ShipyardCenterX, ShipyardCenterZ, 86f)) return true;
            if (InCircle(x, z, NyraGardenCenterX, NyraGardenCenterZ, 72f)) return true;
            if (InCircle(x, z, AstralPinnacleCenterX, AstralPinnacleCenterZ, 78f)) return true;

            // Cardinal avenues linking the piers & central monument
            if (Math.Abs(x) <= 30f && z >= -395f && z <= 395f) return true;
            if (Math.Abs(z) <= 30f && x >= -385f && x <= 385f) return true;

            // Explicit checkpoint pads (redundant safety net)
            if (InCircle(x, z, -24f, -312f, 16f)) return true;
            if (InCircle(x, z, -32f, -24f, 16f)) return true;
            if (InCircle(x, z, -238f, 216f, 16f)) return true;
            if (InCircle(x, z, -266f, -12f, 16f)) return true;
            if (InCircle(x, z, 266f, -12f, 16f)) return true;

            return false;
        }

        private static float ComputeClearZoneFade(float x, float z)
        {
            float f = 1f;
            f = Math.Min(f, Smoothstep(112f, 148f, Distance2(x, z, CentralPlazaCenterX, CentralPlazaCenterZ)));
            f = Math.Min(f, Smoothstep(76f, 112f, Distance2(x, z, OpenQuayCenterX, OpenQuayCenterZ)));
            f = Math.Min(f, Smoothstep(74f, 108f, Distance2(x, z, MemorialGardenCenterX, MemorialGardenCenterZ)));
            f = Math.Min(f, Smoothstep(82f, 118f, Distance2(x, z, SurvivorsVillageCenterX, SurvivorsVillageCenterZ)));
            f = Math.Min(f, Smoothstep(86f, 122f, Distance2(x, z, ShipyardCenterX, ShipyardCenterZ)));
            f = Math.Min(f, Smoothstep(72f, 108f, Distance2(x, z, NyraGardenCenterX, NyraGardenCenterZ)));
            f = Math.Min(f, Smoothstep(78f, 114f, Distance2(x, z, AstralPinnacleCenterX, AstralPinnacleCenterZ)));

            if (z >= -410f && z <= 410f)
                f = Math.Min(f, Smoothstep(30f, 54f, Math.Abs(x)));
            if (x >= -400f && x <= 400f)
                f = Math.Min(f, Smoothstep(30f, 54f, Math.Abs(z)));

            return f;
        }

        private static bool InCircle(float x, float z, float cx, float cz, float r)
        {
            float dx = x - cx;
            float dz = z - cz;
            return dx * dx + dz * dz <= r * r;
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
