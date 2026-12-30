using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>
    /// Pure C# 9.0 geological terrain sculpting and splat-weight rules for Vael-Mora (1000x1000 m)
    /// and the Aquatic Mode 2.5D Abyss Labyrinth. Zero UnityEngine dependency.
    /// </summary>
    public static class VaelMoraTerrainSculptRules
    {
        public const int SurfaceSoilLayerCount = 6;
        public const int AbyssRockLayerCount = 4;

        // Layer indices matching PD_VaelMoraRealisticTerrain.shader
        public const int LayerMoss = 0;         // _Control0.r: Emerald moss
        public const int LayerSand = 1;         // _Control0.g: Wreckage sand / coastal gravel
        public const int LayerStone = 2;        // _Control0.b: Ancient Anu flagstone / limestone
        public const int LayerBasalt = 3;       // _Control0.a: Wet dark basalt / cliff rock
        public const int LayerAcidMud = 4;      // _Control1.r: Iridescent acid mud / wet shore
        public const int LayerCrystalLeaf = 5;  // _Control1.g: Bioluminescent crystal leaf litter

        // Layer indices matching PD_VaelMoraAbyssRockAAA.shader
        public const int AbyssLayerStone = 0;    // Flooded Anu stone / basalt
        public const int AbyssLayerCoral = 1;    // Calcified reef & coral encrustation
        public const int AbyssLayerSediment = 2; // Fine abyssal silt / sand sediment
        public const int AbyssLayerBioAlgae = 3; // Bioluminescent teal-emerald kelp/algae film

        // Canonical Vael-Mora elevation invariants (matched verbatim with VaelMoraWorldBuilder)
        public const float ChannelFloorY = -1.6f;
        public const float AcidSurfaceY = -0.7f;
        public const float RavineY = -40f;
        public const float GateIslandFlatHeight = 0.15f;
        public const float GiantTreeArenaFlatRadius = 19f;
        public const float GiantTreeArenaBlendOuterRadius = 27f;
        public const float GiantTreeArenaHeight = 0.38f;
        public const float SerpentSanctuaryHeight = 0f;
        public const float SerpentThroneFlatRadius = 28f;
        public const float SerpentThroneBlendWidth = 16f;
        public const float SerpentSanctuaryBlendWidth = 16f;
        public const float OpenHorizonTaperWidth = 32f;
        public const float OpenHorizonRimY = -1.15f;

        private const int SeedSurface = 8821;
        private const int SeedSoil = 12497;
        private const int SeedAbyss = 19387;

        // Habitat ID constants matching VaelMoraLayout.GetPlanetaryHabitats()
        private const string IdMargem = "vaelmora_margem_destrocos";
        private const string IdBosque = "vaelmora_bosque_vidro";
        private const string IdRuinas = "vaelmora_ruinas_afundadas";
        private const string IdTemplo = "vaelmora_templo_pendulo";
        private const string IdClareira = "vaelmora_clareira_ancestral";
        private const string IdCovil = "vaelmora_covil_serpente";
        private const string IdAbismo = "vaelmora_abismo_submerso";
        private const string IdAtol = "vaelmora_atol_cristais";
        private const string IdFiorde = "vaelmora_fiorde_pendulo";
        private const string IdDelta = "vaelmora_delta_bioluminescente";

        // ------------------------------------------------------------------ Surface Height Sculpting

        /// <summary>
        /// Deterministic sculpted elevation for Vael-Mora 1000x1000 m, preserving all gameplay
        /// invariants (SerpentAltar, SerpentBodyBase, IsInsideSerpentSanctuary, GateIsland,
        /// ClearingChasm, GiantTreeArena, IsAcidWater) while adding natural micro-relief across
        /// all 10 planetary habitats.
        /// </summary>
        public static float SampleVaelMoraSurfaceHeight(float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return 0f;

            var p = new VmVec2(x, z);

            // Hard gameplay cutout invariants
            if (VaelMoraLayout.ClearingChasm.Contains(p))
                return RavineY;

            if (VmVec2.Distance(p, VaelMoraLayout.Center) <= VaelMoraLayout.GateIslandRadius + 2f)
                return GateIslandFlatHeight;

            if (VaelMoraLayout.IsAcidWater(p, false) && !VaelMoraLayout.IsOnBridge(p, false))
                return ChannelFloorY;

            // Multi-scale organic base terrain (macro hills + subtle ridges + fine detail)
            float warpX = (SampleFbm(x * 0.0085f, z * 0.0085f, SeedSurface + 3, 3) - 0.5f) * 28f;
            float warpZ = (SampleFbm(x * 0.0085f + 17.3f, z * 0.0085f - 11.9f, SeedSurface + 7, 3) - 0.5f) * 28f;
            float wx = x + warpX;
            float wz = z + warpZ;

            float broad = SampleFbm(wx * 0.011f, wz * 0.011f, SeedSurface + 11, 3);
            float mid = SampleFbm(x * 0.032f, z * 0.032f, SeedSurface + 19, 3);
            float detail = (SampleFbm(x * 0.085f, z * 0.085f, SeedSurface + 29, 2) - 0.5f) * 0.22f;
            float h = broad * 0.85f + mid * 0.28f + detail;

            // Subtle rocky lip bevel outside the ClearingChasm capsule (never enters the chasm)
            float chasmDist = VaelMoraLayout.ClearingChasm.DistanceTo(p);
            float chasmEdge = chasmDist - VaelMoraLayout.ClearingChasm.HalfWidth;
            if (chasmEdge > 0f && chasmEdge < 18f)
            {
                float rootBridgeAtten = 1f;
                var rootBridge = VaelMoraLayout.GetRoute("ponte_raizes_clareira");
                if (rootBridge != null)
                {
                    float db = rootBridge.Shape.DistanceTo(p);
                    rootBridgeAtten = Smoothstep(3.5f, 11.5f, db);
                }

                float lipShape = Gaussian(chasmEdge, 3.8f, 3.6f);
                float lipNoise = 0.65f + 0.55f * SampleRidged(x * 0.09f, z * 0.09f, SeedSurface + 37, 2);
                h += lipShape * lipNoise * 1.15f * rootBridgeAtten;
            }

            // Sculpt micro-relief across all 10 habitats from VaelMoraLayout.GetPlanetaryHabitats()
            IReadOnlyList<PlanetaryHabitatDef> habitats = VaelMoraLayout.GetPlanetaryHabitats();
            if (habitats != null)
            {
                for (int i = 0; i < habitats.Count; i++)
                {
                    var hab = habitats[i];
                    if (hab == null) continue;
                    float w = ComputeHabitatWeight(wx, wz, hab, 1.18f);
                    if (w <= 0.0005f) continue;

                    float targetRelief = EvaluateHabitatRelief(x, z, hab, broad, mid);
                    h = Lerp(h, targetRelief, w * 0.78f);
                }
            }

            // Gentle shoreline bank ramp near river arms, central pool, and AbyssLagoon
            float distWater = DistanceToAcidWaterEdge(p);
            bool inSerpentSafe = VmVec2.Distance(p, VaelMoraLayout.SerpentAltar) <= VaelMoraLayout.SerpentArenaSafeRadius
                                 || VaelMoraLayout.IsInsideSerpentSanctuary(p);
            if (!inSerpentSafe && distWater > 0f && distWater < 18f)
            {
                // Attenuate shoreline dip right at main bridge abutments so bridges sit cleanly above acid
                float bridgeKeep = 1f;
                for (int i = 0; i < VaelMoraLayout.Routes.Length; i++)
                {
                    var r = VaelMoraLayout.Routes[i];
                    if (r.Kind != VmRouteKind.Ponte && r.Kind != VmRouteKind.PassagemPartida) continue;
                    float da = VmVec2.Distance(p, r.Shape.A);
                    float db = VmVec2.Distance(p, r.Shape.B);
                    float endDist = Math.Min(da, db);
                    if (endDist < 12f)
                        bridgeKeep = Math.Min(bridgeKeep, Smoothstep(2.5f, 12f, endDist));
                }

                float bankT = Smoothstep(0f, 16f, distWater);
                float bankY = Lerp(-0.92f, h, bankT);
                h = Lerp(h, bankY, bridgeKeep);
            }

            // Calm bridge abutment pads so decks join terrain smoothly without floating or sinking
            for (int i = 0; i < VaelMoraLayout.Routes.Length; i++)
            {
                var r = VaelMoraLayout.Routes[i];
                if (r.Kind == VmRouteKind.Ponte)
                {
                    float endDist = VmVec2.Distance(p, r.Shape.B);
                    if (endDist < 11f)
                    {
                        float t = Smoothstep(3.0f, 11f, endDist);
                        h = Lerp(0.24f, h, t);
                    }
                }
                else if (r.Kind == VmRouteKind.PonteDeRaizes)
                {
                    float da = VmVec2.Distance(p, r.Shape.A);
                    float db = VmVec2.Distance(p, r.Shape.B);
                    float endDist = Math.Min(da, db);
                    if (endDist < 10f)
                    {
                        float t = Smoothstep(2.5f, 10f, endDist);
                        h = Lerp(0.32f, h, t);
                    }
                }
            }

            // Keep Margem key gameplay landmarks smooth and walkable
            h = FlattenLandmark(p, VaelMoraLayout.LandingShip, 12f, 24f, 0.42f, h);
            h = FlattenLandmark(p, VaelMoraLayout.PlayerSpawn, 8f, 18f, 0.45f, h);
            h = FlattenLandmark(p, VaelMoraLayout.ScannerOutpost, 6f, 14f, 0.48f, h);
            h = FlattenLandmark(p, VaelMoraLayout.RestPoint, 6f, 14f, 0.45f, h);
            h = FlattenLandmark(p, VaelMoraLayout.AureliaEncounterSpot, 7f, 15f, 0.42f, h);

            // Gentle rolling emerald wilds beyond the inner [0..1000] story district (zero impact inside [0..1000])
            float outsideInnerDist = Math.Max(
                Math.Max(-x, x - VaelMoraLayout.Size),
                Math.Max(-z, z - VaelMoraLayout.Size));
            if (outsideInnerDist > 0f)
            {
                float outerW = Smoothstep(0f, 110f, outsideInnerDist);
                float outerRidge = SampleRidged(wx * 0.0065f, wz * 0.0065f, SeedSurface + 271, 3);
                float outerRoll = SampleFbm(wx * 0.0042f - 6.1f, wz * 0.0042f + 3.4f, SeedSurface + 283, 3);
                float outerH = 0.45f + outerRoll * 3.4f + outerRidge * 2.8f + detail;
                h = Lerp(h, outerH, outerW);
            }

            // Open-horizon AAA edge taper down toward distant valley/acid sea (-1.15 m) at outer [-500..+1500] rim
            float edge = Math.Min(
                Math.Min(x - VaelMoraLayout.OuterWorldOrigin, VaelMoraLayout.OuterWorldMax - x),
                Math.Min(z - VaelMoraLayout.OuterWorldOrigin, VaelMoraLayout.OuterWorldMax - z));
            if (edge < OpenHorizonTaperWidth)
            {
                float tEdge = Smoothstep(0f, OpenHorizonTaperWidth, edge);
                h = Lerp(OpenHorizonRimY, h, tEdge);
            }

            // Hard flatness invariant: Clareira Ancestral GiantTreeArena (r <= 19 m -> 0.38 m)
            float dTree = VmVec2.Distance(p, VaelMoraLayout.GiantTreeArena);
            if (dTree < GiantTreeArenaBlendOuterRadius)
            {
                float tFlat = Smoothstep(GiantTreeArenaFlatRadius, GiantTreeArenaBlendOuterRadius, dTree);
                h = Lerp(GiantTreeArenaHeight, h, tFlat);
            }

            // Hard flatness invariant: Serpent Sanctuary (IsInsideSerpentSanctuary -> 0 m) + smooth outer blend
            {
                var loc = VaelMoraLayout.WorldToSerpentLocal(p);
                float ox = Math.Max(0f, Math.Abs(loc.X) - VaelMoraLayout.SerpentSanctuaryHalfWidth);
                float oz = loc.Z < VaelMoraLayout.SerpentSanctuaryMinZ
                    ? (VaelMoraLayout.SerpentSanctuaryMinZ - loc.Z)
                    : (loc.Z > VaelMoraLayout.SerpentSanctuaryMaxZ ? (loc.Z - VaelMoraLayout.SerpentSanctuaryMaxZ) : 0f);
                float dBox = (float)Math.Sqrt(ox * ox + oz * oz);
                if (dBox < SerpentSanctuaryBlendWidth)
                {
                    float tSerp = Smoothstep(0f, SerpentSanctuaryBlendWidth, dBox);
                    h = Lerp(SerpentSanctuaryHeight, h, tSerp);
                }
            }

            // Hard flatness invariant: SerpentBodyBase throne terrace (guaranteed 0 m +/- 0.02 m even at 1000 m scale)
            float dThrone = VmVec2.Distance(p, VaelMoraLayout.SerpentBodyBase);
            if (dThrone < SerpentThroneFlatRadius + SerpentThroneBlendWidth)
            {
                float tThrone = Smoothstep(SerpentThroneFlatRadius, SerpentThroneFlatRadius + SerpentThroneBlendWidth, dThrone);
                h = Lerp(SerpentSanctuaryHeight, h, tThrone);
            }

            return h;
        }

        private static float EvaluateHabitatRelief(float x, float z, PlanetaryHabitatDef hab, float broad, float mid)
        {
            float dx = x - hab.CenterX;
            float dz = z - hab.CenterZ;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            float baseY = hab.PrimaryElevationY;

            switch (hab.Id)
            {
                case IdMargem:
                {
                    // Rocky coastal amphitheater gently rising behind the shore flanks, open toward the central Gate
                    float flank = Smoothstep(32f, 88f, Math.Abs(dx));
                    float rearArc = Smoothstep(25f, 80f, -dz + 22f);
                    float ridge = SampleRidged(x * 0.026f, z * 0.026f, SeedSurface + 101, 2);
                    return baseY + (flank * 0.72f + rearArc * 0.55f) * (0.45f + ridge * 0.95f) + (mid - 0.5f) * 0.35f;
                }

                case IdBosque:
                {
                    // Subtle rolling moss dunes oriented along NE breeze with delicate glass-crystal ridges
                    float u = x * 0.82f + z * 0.57f;
                    float v = -x * 0.57f + z * 0.82f;
                    float dunes = (float)Math.Sin(u * 0.095f + SampleFbm(x * 0.02f, z * 0.02f, SeedSurface + 113, 2) * 2.8f) * 0.28f;
                    float cross = (SampleFbm(v * 0.032f, u * 0.021f, SeedSurface + 127, 2) - 0.5f) * 0.55f;
                    return baseY + dunes + cross;
                }

                case IdRuinas:
                {
                    // Weathered ruin plinth mounds (soft flat-topped low plateaus with ancient erosion)
                    float moundNoise = SampleFbm(x * 0.036f, z * 0.036f, SeedSurface + 139, 3);
                    float plateau = Smoothstep(0.38f, 0.62f, moundNoise) * 0.72f;
                    float cracks = (SampleValueNoise(x * 0.14f, z * 0.14f, SeedSurface + 149) - 0.5f) * 0.12f;
                    return baseY + plateau + cracks + (broad - 0.5f) * 0.28f;
                }

                case IdTemplo:
                {
                    // Terraced concentric rings around TempleHallCenter (inner hall remains calm for puzzle)
                    float dHall = Distance(x, z, VaelMoraLayout.TempleHallCenter.X, VaelMoraLayout.TempleHallCenter.Z);
                    if (dHall <= VaelMoraLayout.TempleHallRadius)
                    {
                        float micro = (SampleValueNoise(x * 0.18f, z * 0.18f, SeedSurface + 157) - 0.5f) * 0.04f;
                        return baseY + micro;
                    }
                    float ringT = Clamp01((dHall - VaelMoraLayout.TempleHallRadius) / 68f);
                    // 3 soft terraced steps descending outward with subtle weathered rock modulation
                    float stepped = ringT * 3f;
                    float stepIdx = (float)Math.Floor(stepped);
                    float stepFrac = Smoothstep(0.18f, 0.52f, stepped - stepIdx);
                    float terrace = (stepIdx + stepFrac) / 3f;
                    float wear = (SampleFbm(x * 0.045f, z * 0.045f, SeedSurface + 163, 2) - 0.5f) * 0.22f;
                    return Lerp(baseY + 0.48f, baseY - 0.62f, terrace) + wear;
                }

                case IdClareira:
                {
                    // Natural amphitheater bowl rising softly outside the flat 19-27 m tree arena
                    float rim = Smoothstep(29f, 76f, dist);
                    float mossRoll = (SampleFbm(x * 0.035f, z * 0.035f, SeedSurface + 173, 3) - 0.45f) * 0.95f;
                    return baseY + rim * 1.15f + mossRoll * (0.35f + 0.65f * rim);
                }

                case IdCovil:
                {
                    // Rugged basaltic outer rim framing the Serpent cavern sanctuary (inner sanctuary overridden to 0f later)
                    float ridge = SampleRidged(x * 0.025f, z * 0.025f, SeedSurface + 181, 3);
                    float crags = SampleFbm(x * 0.055f, z * 0.055f, SeedSurface + 191, 2);
                    return baseY + 0.65f + ridge * 2.15f + (crags - 0.5f) * 0.85f;
                }

                case IdAbismo:
                {
                    // Low sunken lagoon rim gently cradling AbyssLagoon
                    float rimDist = Distance(x, z, VaelMoraLayout.AbyssLagoonCenter.X, VaelMoraLayout.AbyssLagoonCenter.Z);
                    float bank = Smoothstep(VaelMoraLayout.AbyssLagoonRadius - 4f, VaelMoraLayout.AbyssLagoonRadius + 34f, rimDist);
                    float undul = (SampleFbm(x * 0.04f, z * 0.04f, SeedSurface + 199, 2) - 0.5f) * 0.42f;
                    return Lerp(-0.62f, 0.72f, bank) + undul;
                }

                case IdAtol:
                {
                    // Outer coastal Atoll of Singing Crystals: undulating tidal sandbars & prism shelf mounds
                    float bars = (float)Math.Sin((dx * 0.055f + dz * 0.042f) + SampleFbm(x * 0.02f, z * 0.02f, SeedSurface + 211, 2) * 3.1f) * 0.36f;
                    float shelf = SampleRidged(x * 0.028f, z * 0.028f, SeedSurface + 223, 2) * 0.92f;
                    float radial = 1f - Smoothstep(68f, 128f, dist);
                    return baseY + (bars + shelf) * (0.4f + 0.6f * radial) + (mid - 0.5f) * 0.25f;
                }

                case IdFiorde:
                {
                    // Outer coastal Misty Pendulum Fjord: elevated ridged basalt benches and glacial slopes
                    float ridged = SampleRidged(x * 0.022f, z * 0.022f, SeedSurface + 233, 3);
                    float slopeBias = Smoothstep(0f, 120f, dist);
                    float benches = (float)Math.Floor(ridged * 3.2f) * 0.24f;
                    float smoothBench = Lerp(ridged * 0.95f, benches + (ridged * 3.2f - (float)Math.Floor(ridged * 3.2f)) * 0.14f, 0.42f);
                    return baseY + smoothBench * 2.25f + (1f - slopeBias) * 0.85f + (broad - 0.5f) * 0.45f;
                }

                case IdDelta:
                {
                    // Outer coastal Acid Bioluminescent Delta: braided low emerald sandbanks and wet channels
                    float channelWave = Math.Abs((float)Math.Sin(x * 0.068f - z * 0.048f + SampleFbm(x * 0.03f, z * 0.03f, SeedSurface + 241, 2) * 2.6f));
                    float sandbank = Smoothstep(0.22f, 0.72f, channelWave) * 0.82f;
                    float mudDip = (1f - Smoothstep(0.0f, 0.28f, channelWave)) * -0.58f;
                    return baseY + sandbank + mudDip + (mid - 0.5f) * 0.18f;
                }

                default:
                    return baseY + (broad - 0.5f) * 0.4f;
            }
        }

        // ------------------------------------------------------------------ 6-Layer Surface Soil Weights

        /// <summary>
        /// Deterministic 6-layer geological blend summing exactly to 1.0 (clamped &gt;= 0, renormalized)
        /// for PD_VaelMoraRealisticTerrain.shader.
        ///   _Control0: R=Moss, G=Sand, B=Stone, A=Basalt
        ///   _Control1: R=AcidMud, G=CrystalLeaf
        /// </summary>
        public static void ComputeVaelMoraSoilWeights(
            float x,
            float z,
            float heightY,
            float slope01,
            out float wMoss,
            out float wSand,
            out float wStone,
            out float wBasalt,
            out float wAcidMud,
            out float wCrystalLeaf)
        {
            if (!IsFinite(x) || !IsFinite(z))
            {
                wMoss = 1f;
                wSand = 0f;
                wStone = 0f;
                wBasalt = 0f;
                wAcidMud = 0f;
                wCrystalLeaf = 0f;
                return;
            }

            float safeY = IsFinite(heightY) ? heightY : 0f;
            float safeSlope = Clamp01(IsFinite(slope01) ? slope01 : 0f);

            // Domain warp to break circular habitat footprints and avoid tiling bands
            float warpX = (SampleFbm(x * 0.015f, z * 0.015f, SeedSoil + 11, 3) - 0.5f) * 26f
                        + (SampleFbm(x * 0.062f, z * 0.062f, SeedSoil + 17, 2) - 0.5f) * 6.5f;
            float warpZ = (SampleFbm(x * 0.015f + 13.7f, z * 0.015f - 8.4f, SeedSoil + 23, 3) - 0.5f) * 26f
                        + (SampleFbm(x * 0.062f - 4.9f, z * 0.062f + 9.2f, SeedSoil + 29, 2) - 0.5f) * 6.5f;
            float wx = x + warpX;
            float wz = z + warpZ;

            float macroNoise = SampleFbm(wx * 0.018f, wz * 0.018f, SeedSoil + 37, 3);
            float midNoise = SampleFbm(x * 0.065f, z * 0.065f, SeedSoil + 43, 2);
            float crystalPatches = SampleRidged(wx * 0.038f, wz * 0.038f, SeedSoil + 53, 2);

            // Base lush emerald-moss mix with natural sand/stone/basalt undertones
            float moss = 0.52f + 0.22f * macroNoise;
            float sand = 0.14f + 0.10f * (1f - macroNoise);
            float stone = 0.12f + 0.08f * midNoise;
            float basalt = 0.08f + 0.06f * (1f - midNoise);
            float acidMud = 0.02f;
            float crystalLeaf = 0.02f * Smoothstep(0.55f, 0.90f, crystalPatches);

            var p = new VmVec2(x, z);

            // Accumulate habitat-driven geological recipes across all 10 habitats
            IReadOnlyList<PlanetaryHabitatDef> habitats = VaelMoraLayout.GetPlanetaryHabitats();
            if (habitats != null)
            {
                for (int i = 0; i < habitats.Count; i++)
                {
                    var hab = habitats[i];
                    if (hab == null) continue;
                    float hw = ComputeHabitatWeight(wx, wz, hab, 1.15f);
                    if (hw <= 0.0005f) continue;

                    switch (hab.Id)
                    {
                        case IdMargem:
                            sand += hw * (0.78f + 0.25f * midNoise);
                            stone += hw * 0.22f;
                            moss += hw * 0.14f * macroNoise;
                            basalt += hw * 0.16f * (1f - macroNoise);
                            break;

                        case IdBosque:
                            moss += hw * (0.68f + 0.24f * macroNoise);
                            crystalLeaf += hw * (0.62f + 0.35f * crystalPatches);
                            acidMud += hw * 0.08f * (1f - macroNoise);
                            sand *= Lerp(1f, 0.35f, hw);
                            break;

                        case IdRuinas:
                            stone += hw * (0.86f + 0.22f * midNoise);
                            moss += hw * 0.28f * macroNoise;
                            basalt += hw * 0.22f;
                            sand += hw * 0.10f;
                            break;

                        case IdTemplo:
                            stone += hw * (1.05f + 0.18f * (1f - macroNoise));
                            moss += hw * 0.20f * macroNoise;
                            basalt += hw * 0.14f;
                            sand *= Lerp(1f, 0.30f, hw);
                            break;

                        case IdClareira:
                            moss += hw * (0.95f + 0.24f * macroNoise);
                            crystalLeaf += hw * (0.28f * Smoothstep(0.35f, 0.85f, crystalPatches));
                            acidMud += hw * 0.12f * (1f - midNoise);
                            sand *= Lerp(1f, 0.22f, hw);
                            break;

                        case IdCovil:
                            basalt += hw * (0.95f + 0.28f * midNoise);
                            stone += hw * 0.34f;
                            moss *= Lerp(1f, 0.25f, hw);
                            sand *= Lerp(1f, 0.18f, hw);
                            break;

                        case IdAbismo:
                            acidMud += hw * (0.72f + 0.24f * midNoise);
                            basalt += hw * 0.42f;
                            moss += hw * 0.22f * macroNoise;
                            crystalLeaf += hw * 0.14f * crystalPatches;
                            break;

                        case IdAtol:
                            sand += hw * (0.68f + 0.22f * (1f - midNoise));
                            crystalLeaf += hw * (0.64f + 0.36f * crystalPatches);
                            acidMud += hw * 0.18f;
                            moss += hw * 0.12f;
                            break;

                        case IdFiorde:
                            basalt += hw * (0.86f + 0.26f * macroNoise);
                            stone += hw * 0.36f;
                            moss += hw * 0.28f * (1f - midNoise);
                            sand *= Lerp(1f, 0.25f, hw);
                            break;

                        case IdDelta:
                            acidMud += hw * (0.88f + 0.26f * midNoise);
                            sand += hw * (0.44f + 0.18f * macroNoise);
                            moss += hw * 0.22f * macroNoise;
                            crystalLeaf += hw * (0.26f * crystalPatches);
                            break;
                    }
                }
            }

            // GateIsland central sanctum: Anu flagstone ring bordered by wet mossy rim
            float dGate = VmVec2.Distance(p, VaelMoraLayout.Center);
            if (dGate < VaelMoraLayout.GateIslandRadius + 8f)
            {
                float gateW = 1f - Smoothstep(VaelMoraLayout.GateIslandRadius - 4f, VaelMoraLayout.GateIslandRadius + 8f, dGate);
                stone += gateW * 1.45f;
                moss += gateW * 0.18f;
                sand *= Lerp(1f, 0.20f, gateW);
            }

            // Serpent Altar floor: carved ancient flagstone over dark basalt foundation
            if (VaelMoraLayout.IsInsideSerpentSanctuary(p, 4f))
            {
                float dAltar = VmVec2.Distance(p, VaelMoraLayout.SerpentAltar);
                float inner = 1f - Smoothstep(10f, 34f, dAltar);
                stone += inner * 0.95f;
                basalt += (1f - inner) * 0.55f;
            }

            // ClearingChasm rocky basalt lip
            float chasmDist = VaelMoraLayout.ClearingChasm.DistanceTo(p);
            if (chasmDist < VaelMoraLayout.ClearingChasm.HalfWidth + 18f)
            {
                float chasmLip = 1f - Smoothstep(VaelMoraLayout.ClearingChasm.HalfWidth, VaelMoraLayout.ClearingChasm.HalfWidth + 18f, chasmDist);
                basalt += chasmLip * 1.40f;
                moss *= Lerp(1f, 0.22f, chasmLip);
                sand *= Lerp(1f, 0.18f, chasmLip);
            }

            // Low-elevation acid mud & wet shore near rivers, AbyssLagoon, Delta, and submerged beds
            float distWater = DistanceToAcidWaterEdge(p);
            float waterProx = 1f - Smoothstep(-2f, 16f, distWater);
            float lowElevMask = 1f - Smoothstep(-0.85f, 0.48f, safeY);
            float mudMask = Clamp01(Math.Max(lowElevMask * 0.85f, waterProx * 0.92f));
            if (mudMask > 0.001f)
            {
                acidMud += mudMask * (1.35f + 0.35f * midNoise);
                moss += waterProx * (1f - lowElevMask) * 0.24f;
                sand *= Lerp(1f, 0.48f, mudMask);
                stone *= Lerp(1f, 0.40f, mudMask);
            }

            // Outer coastal sand & gravel near open horizon edge [-500..+1500]
            float edge = Math.Min(
                Math.Min(x - VaelMoraLayout.OuterWorldOrigin, VaelMoraLayout.OuterWorldMax - x),
                Math.Min(z - VaelMoraLayout.OuterWorldOrigin, VaelMoraLayout.OuterWorldMax - z));
            if (edge < 46f)
            {
                float edgeT = 1f - Smoothstep(8f, 46f, edge);
                sand += edgeT * 0.55f;
                acidMud += edgeT * 0.32f * (1f - Smoothstep(-0.9f, 0.1f, safeY));
            }

            // Slope exposes wet dark basalt cliffs
            float cliffSlope = Smoothstep(0.20f, 0.58f, safeSlope + (midNoise - 0.5f) * 0.10f);
            if (cliffSlope > 0.001f)
            {
                basalt += cliffSlope * 2.15f;
                moss *= Lerp(1f, 0.14f, cliffSlope);
                sand *= Lerp(1f, 0.16f, cliffSlope);
                acidMud *= Lerp(1f, 0.25f, cliffSlope);
                crystalLeaf *= Lerp(1f, 0.10f, cliffSlope);
            }

            // Clamp >= 0 and renormalize strictly to 1.0
            moss = Math.Max(0f, IsFinite(moss) ? moss : 0f);
            sand = Math.Max(0f, IsFinite(sand) ? sand : 0f);
            stone = Math.Max(0f, IsFinite(stone) ? stone : 0f);
            basalt = Math.Max(0f, IsFinite(basalt) ? basalt : 0f);
            acidMud = Math.Max(0f, IsFinite(acidMud) ? acidMud : 0f);
            crystalLeaf = Math.Max(0f, IsFinite(crystalLeaf) ? crystalLeaf : 0f);

            float sum = moss + sand + stone + basalt + acidMud + crystalLeaf;
            if (sum <= 0.00001f)
            {
                wMoss = 1f;
                wSand = 0f;
                wStone = 0f;
                wBasalt = 0f;
                wAcidMud = 0f;
                wCrystalLeaf = 0f;
                return;
            }

            float inv = 1f / sum;
            wMoss = moss * inv;
            wSand = sand * inv;
            wStone = stone * inv;
            wBasalt = basalt * inv;
            wAcidMud = acidMud * inv;
            wCrystalLeaf = crystalLeaf * inv;
        }

        // ------------------------------------------------------------------ 4-Layer Abyss Rock Weights

        /// <summary>
        /// Deterministic 4-layer geological blend summing to 1.0 for Aquatic Mode 2.5D surfaces
        /// (PD_VaelMoraAbyssRockAAA.shader). In VaelMoraAbyssLabyrinth, Y decreases downward (0 to -80 m).
        /// </summary>
        public static void ComputeAbyssRockWeights(
            float x,
            float y,
            float z,
            out float wStone,
            out float wCoral,
            out float wSediment,
            out float wBioAlgae)
        {
            if (!IsFinite(x) || !IsFinite(y) || !IsFinite(z))
            {
                wStone = 1f;
                wCoral = 0f;
                wSediment = 0f;
                wBioAlgae = 0f;
                return;
            }

            // Use labyrinth depth coordinates (Y downward, normalized over ~0..-80m cavern span)
            float depth01 = Clamp01((-y) / 76f);

            float warpA = (SampleFbm(x * 0.06f, y * 0.06f + z * 0.04f, SeedAbyss + 5, 2) - 0.5f) * 6f;
            float nCoral = SampleFbm((x + warpA) * 0.11f, (y - z * 0.35f) * 0.11f, SeedAbyss + 13, 3);
            float nSilt = SampleFbm(x * 0.08f + 9.2f, (y + z * 0.45f) * 0.08f - 3.7f, SeedAbyss + 23, 3);
            float nVeins = SampleRidged((x - warpA * 0.5f) * 0.13f, (y + z * 0.5f) * 0.13f, SeedAbyss + 37, 2);

            // Base flooded Anu temple stone & dark basalt
            float stone = 0.52f + 0.18f * (1f - nCoral);

            // Calcified coral reef encrustation thrives in upper-to-mid sunlit zones
            float upperZone = 1f - Smoothstep(0.28f, 0.80f, depth01);
            float coral = (0.12f + 0.62f * upperZone) * Smoothstep(0.28f, 0.78f, nCoral);

            // Fine abyssal silt/sediment settles in deeper trenches and basins
            float trenchZone = Smoothstep(0.32f, 0.90f, depth01);
            float sediment = (0.08f + 0.58f * trenchZone) * Smoothstep(0.26f, 0.80f, nSilt);

            // Bioluminescent teal-emerald algae clings to ridged fissures and mid-to-deep currents
            float bioZone = 0.35f + 0.65f * Smoothstep(0.18f, 0.75f, depth01);
            float bioAlgae = (0.14f + 0.68f * bioZone) * Smoothstep(0.42f, 0.88f, nVeins);

            // Subtle boost for thermal/descendant current shafts inside the labyrinth map
            VaelMoraAbyssLabyrinth.WorldToCell(x, y, out int col, out int row);
            if (col >= 0 && col < VaelMoraAbyssLabyrinth.Width && row >= 0 && row < VaelMoraAbyssLabyrinth.Height)
            {
                var cell = VaelMoraAbyssLabyrinth.CellAt(col, row);
                if (cell == AbyssCell.CorrenteTermal || cell == AbyssCell.CorrenteDescendente || cell == AbyssCell.BolsaoSecreto)
                    bioAlgae += 0.35f;
                else if (cell == AbyssCell.Entrada)
                    coral += 0.25f;
            }

            stone = Math.Max(0f, IsFinite(stone) ? stone : 0f);
            coral = Math.Max(0f, IsFinite(coral) ? coral : 0f);
            sediment = Math.Max(0f, IsFinite(sediment) ? sediment : 0f);
            bioAlgae = Math.Max(0f, IsFinite(bioAlgae) ? bioAlgae : 0f);

            float sum = stone + coral + sediment + bioAlgae;
            if (sum <= 0.00001f)
            {
                wStone = 1f;
                wCoral = 0f;
                wSediment = 0f;
                wBioAlgae = 0f;
                return;
            }

            float inv = 1f / sum;
            wStone = stone * inv;
            wCoral = coral * inv;
            wSediment = sediment * inv;
            wBioAlgae = bioAlgae * inv;
        }

        // ------------------------------------------------------------------ Helpers

        private static float ComputeHabitatWeight(float x, float z, PlanetaryHabitatDef hab, float radiusScale)
        {
            float rx = Math.Max(1f, hab.RadiusX * radiusScale);
            float rz = Math.Max(1f, hab.RadiusZ * radiusScale);
            float nx = (x - hab.CenterX) / rx;
            float nz = (z - hab.CenterZ) / rz;
            float d = (float)Math.Sqrt(nx * nx + nz * nz);
            if (d >= 1f) return 0f;
            return 1f - Smoothstep(0.32f, 1.0f, d);
        }

        private static float FlattenLandmark(VmVec2 p, VmVec2 center, float innerR, float outerR, float targetY, float currentY)
        {
            float d = VmVec2.Distance(p, center);
            if (d >= outerR) return currentY;
            float t = Smoothstep(innerR, outerR, d);
            return Lerp(targetY, currentY, t);
        }

        /// <summary>
        /// Signed-like distance outside the nearest acid water body (0 or negative means inside water).
        /// </summary>
        private static float DistanceToAcidWaterEdge(VmVec2 p)
        {
            float best = VmVec2.Distance(p, VaelMoraLayout.Center) - VaelMoraLayout.CentralPoolRadius;
            float dLagoon = VmVec2.Distance(p, VaelMoraLayout.AbyssLagoonCenter) - VaelMoraLayout.AbyssLagoonRadius;
            if (dLagoon < best) best = dLagoon;

            for (int i = 0; i < VaelMoraLayout.RiverArms.Length; i++)
            {
                var arm = VaelMoraLayout.RiverArms[i];
                float dArm = arm.DistanceTo(p) - arm.HalfWidth;
                if (dArm < best) best = dArm;
            }
            return best;
        }

        private static float Hash2D(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777216f;
            }
        }

        private static float SampleValueNoise(float x, float z, int seed)
        {
            int ix = (int)Math.Floor(x);
            int iz = (int)Math.Floor(z);
            float fx = x - ix;
            float fz = z - iz;
            float u = fx * fx * (3f - 2f * fx);
            float v = fz * fz * (3f - 2f * fz);

            float a = Hash2D(ix, iz, seed);
            float b = Hash2D(ix + 1, iz, seed);
            float c = Hash2D(ix, iz + 1, seed);
            float d = Hash2D(ix + 1, iz + 1, seed);
            return Lerp(Lerp(a, b, u), Lerp(c, d, u), v);
        }

        private static float SampleFbm(float x, float z, int seed, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * SampleValueNoise(x * freq, z * freq, seed + i * 31);
                norm += amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return norm > 0f ? sum / norm : 0.5f;
        }

        private static float SampleRidged(float x, float z, int seed, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = 1f - Math.Abs(SampleValueNoise(x * freq, z * freq, seed + i * 47) * 2f - 1f);
                sum += amp * n * n;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.11f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float Gaussian(float x, float center, float sigma)
        {
            float t = (x - center) / sigma;
            return (float)Math.Exp(-0.5f * t * t);
        }

        private static float Distance(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static float Smoothstep(float edge0, float edge1, float x)
        {
            if (Math.Abs(edge1 - edge0) < 1e-6f) return x >= edge1 ? 1f : 0f;
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
