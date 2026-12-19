using System;

namespace PlanetDiscover.Core.World
{
    public enum GroundCarpetBiome
    {
        KharDunSteppe = 0,
        VaelMoraEmerald = 1,
        FerrumIXAshAndDome = 2,
        NoZeroQuantumMoss = 3,
        MiragemCrystalSteppe = 4,
        SelvaVyrRainforest = 5,
    }

    public enum GroundDetailPropKind
    {
        None = 0,
        LushGrassTuft = 1,
        WildFernPlant = 2,
        SculptedRock = 3,
        ShorePebbleCluster = 4,
    }

    public readonly struct GroundCarpetPalette
    {
        public readonly VistaRgba GrassRootColor;
        public readonly VistaRgba GrassTipColor;
        public readonly VistaRgba FernRootColor;
        public readonly VistaRgba FernTipColor;
        public readonly VistaRgba RockBaseColor;
        public readonly VistaRgba RockTopAccentColor;
        public readonly VistaRgba PebbleColor;
        public readonly float GrassCellSpacingMeters;
        public readonly float GrassCoverageChance;
        public readonly float FernChance;
        public readonly float RockChance;
        public readonly float PebbleChance;
        public readonly float GrassMinScale;
        public readonly float GrassMaxScale;
        public readonly float WindStrength;
        public readonly float WindSpeed;
        public readonly float Translucency;
        public readonly float DrawDistanceMeters;
        public readonly float FullDensityDistanceMeters;
        public readonly string SoilApronTextureResource;
        public readonly string SoilApronNormalResource;

        public GroundCarpetPalette(
            VistaRgba grassRootColor,
            VistaRgba grassTipColor,
            VistaRgba fernRootColor,
            VistaRgba fernTipColor,
            VistaRgba rockBaseColor,
            VistaRgba rockTopAccentColor,
            VistaRgba pebbleColor,
            float grassCellSpacingMeters,
            float grassCoverageChance,
            float fernChance,
            float rockChance,
            float pebbleChance,
            float grassMinScale,
            float grassMaxScale,
            float windStrength,
            float windSpeed,
            float translucency,
            float drawDistanceMeters,
            float fullDensityDistanceMeters,
            string soilApronTextureResource,
            string soilApronNormalResource)
        {
            GrassRootColor = grassRootColor;
            GrassTipColor = grassTipColor;
            FernRootColor = fernRootColor;
            FernTipColor = fernTipColor;
            RockBaseColor = rockBaseColor;
            RockTopAccentColor = rockTopAccentColor;
            PebbleColor = pebbleColor;
            GrassCellSpacingMeters = grassCellSpacingMeters;
            GrassCoverageChance = grassCoverageChance;
            FernChance = fernChance;
            RockChance = rockChance;
            PebbleChance = pebbleChance;
            GrassMinScale = grassMinScale;
            GrassMaxScale = grassMaxScale;
            WindStrength = windStrength;
            WindSpeed = windSpeed;
            Translucency = translucency;
            DrawDistanceMeters = drawDistanceMeters;
            FullDensityDistanceMeters = fullDensityDistanceMeters;
            SoilApronTextureResource = soilApronTextureResource;
            SoilApronNormalResource = soilApronNormalResource;
        }
    }

    public readonly struct GroundDetailSample
    {
        public readonly GroundDetailPropKind Kind;
        public readonly float JitterX;
        public readonly float JitterZ;
        public readonly float YawDegrees;
        public readonly float Scale;

        public GroundDetailSample(GroundDetailPropKind kind, float jitterX, float jitterZ, float yawDegrees, float scale)
        {
            Kind = kind;
            JitterX = jitterX;
            JitterZ = jitterZ;
            YawDegrees = yawDegrees;
            Scale = scale;
        }
    }

    /// <summary>
    /// Regras puras de distribuição orgânica do tapete 3D de grama realista, samambaias, rochas esculpidas e cascalhos.
    /// Evita chão liso com textura plana agrupando gramíneas em manchas naturais de prado e margem úmida.
    /// </summary>
    public static class GroundFoliageAndRockRules
    {
        public const float MaxGrassSlopeDegrees = 36f;
        public const float MaxRockSlopeDegrees = 48f;
        public const float ChunkSizeMeters = 24f;
        public const string WeatheredTimberTextureResource = "Textures/Environment/HorizonAAA/tex_aaa_weathered_timber_planks";
        public const string WeatheredTimberNormalResource = "Textures/Environment/HorizonAAA/tex_aaa_weathered_timber_planks_normal";
        public const string MossyShoreEarthTextureResource = "Textures/Environment/HorizonAAA/tex_aaa_mossy_shore_earth";
        public const string MossyShoreEarthNormalResource = "Textures/Environment/HorizonAAA/tex_aaa_mossy_shore_earth_normal";
        public const string SteppeSandRockTextureResource = "Textures/Environment/HorizonAAA/tex_aaa_steppe_sand_rock";
        public const string SteppeSandRockNormalResource = "Textures/Environment/HorizonAAA/tex_aaa_steppe_sand_rock_normal";
        public const string VolcanicSlagAshTextureResource = "Textures/Environment/HorizonAAA/tex_aaa_volcanic_slag_ash";
        public const string VolcanicSlagAshNormalResource = "Textures/Environment/HorizonAAA/tex_aaa_volcanic_slag_ash_normal";

        public static GroundCarpetPalette GetPalette(GroundCarpetBiome biome)
        {
            switch (biome)
            {
                case GroundCarpetBiome.KharDunSteppe:
                    return new GroundCarpetPalette(
                        grassRootColor: new VistaRgba(0.24f, 0.21f, 0.12f),
                        grassTipColor: new VistaRgba(0.66f, 0.56f, 0.30f),
                        fernRootColor: new VistaRgba(0.20f, 0.23f, 0.14f),
                        fernTipColor: new VistaRgba(0.48f, 0.49f, 0.28f),
                        rockBaseColor: new VistaRgba(0.32f, 0.24f, 0.20f),
                        rockTopAccentColor: new VistaRgba(0.50f, 0.39f, 0.31f),
                        pebbleColor: new VistaRgba(0.42f, 0.34f, 0.27f),
                        grassCellSpacingMeters: 2.35f,
                        grassCoverageChance: 0.44f,
                        fernChance: 0.08f,
                        rockChance: 0.055f,
                        pebbleChance: 0.18f,
                        grassMinScale: 0.78f,
                        grassMaxScale: 1.38f,
                        windStrength: 0.11f,
                        windSpeed: 1.35f,
                        translucency: 0.36f,
                        drawDistanceMeters: 74f,
                        fullDensityDistanceMeters: 34f,
                        soilApronTextureResource: SteppeSandRockTextureResource,
                        soilApronNormalResource: SteppeSandRockNormalResource);

                case GroundCarpetBiome.VaelMoraEmerald:
                    // Fidelidade ao print de referência (Aion 2): grama densa esmeralda-sol + samambaias + pedras musgosas + seixos de margem
                    return new GroundCarpetPalette(
                        grassRootColor: new VistaRgba(0.11f, 0.24f, 0.12f),
                        grassTipColor: new VistaRgba(0.46f, 0.68f, 0.24f),
                        fernRootColor: new VistaRgba(0.08f, 0.26f, 0.18f),
                        fernTipColor: new VistaRgba(0.26f, 0.58f, 0.34f),
                        rockBaseColor: new VistaRgba(0.22f, 0.24f, 0.25f),
                        rockTopAccentColor: new VistaRgba(0.24f, 0.38f, 0.22f),
                        pebbleColor: new VistaRgba(0.34f, 0.35f, 0.33f),
                        grassCellSpacingMeters: 1.95f,
                        grassCoverageChance: 0.74f,
                        fernChance: 0.15f,
                        rockChance: 0.065f,
                        pebbleChance: 0.22f,
                        grassMinScale: 0.85f,
                        grassMaxScale: 1.55f,
                        windStrength: 0.14f,
                        windSpeed: 1.25f,
                        translucency: 0.46f,
                        drawDistanceMeters: 80f,
                        fullDensityDistanceMeters: 38f,
                        soilApronTextureResource: MossyShoreEarthTextureResource,
                        soilApronNormalResource: MossyShoreEarthNormalResource);

                case GroundCarpetBiome.FerrumIXAshAndDome:
                    return new GroundCarpetPalette(
                        grassRootColor: new VistaRgba(0.18f, 0.15f, 0.11f),
                        grassTipColor: new VistaRgba(0.50f, 0.39f, 0.22f),
                        fernRootColor: new VistaRgba(0.12f, 0.26f, 0.18f),
                        fernTipColor: new VistaRgba(0.34f, 0.58f, 0.36f),
                        rockBaseColor: new VistaRgba(0.16f, 0.14f, 0.14f),
                        rockTopAccentColor: new VistaRgba(0.30f, 0.22f, 0.18f),
                        pebbleColor: new VistaRgba(0.24f, 0.20f, 0.19f),
                        grassCellSpacingMeters: 2.55f,
                        grassCoverageChance: 0.26f,
                        fernChance: 0.06f,
                        rockChance: 0.12f,
                        pebbleChance: 0.26f,
                        grassMinScale: 0.75f,
                        grassMaxScale: 1.25f,
                        windStrength: 0.10f,
                        windSpeed: 1.45f,
                        translucency: 0.28f,
                        drawDistanceMeters: 74f,
                        fullDensityDistanceMeters: 34f,
                        soilApronTextureResource: VolcanicSlagAshTextureResource,
                        soilApronNormalResource: VolcanicSlagAshNormalResource);

                case GroundCarpetBiome.NoZeroQuantumMoss:
                    return new GroundCarpetPalette(
                        grassRootColor: new VistaRgba(0.10f, 0.16f, 0.32f),
                        grassTipColor: new VistaRgba(0.32f, 0.68f, 0.88f),
                        fernRootColor: new VistaRgba(0.22f, 0.12f, 0.38f),
                        fernTipColor: new VistaRgba(0.62f, 0.38f, 0.92f),
                        rockBaseColor: new VistaRgba(0.11f, 0.12f, 0.20f),
                        rockTopAccentColor: new VistaRgba(0.26f, 0.32f, 0.52f),
                        pebbleColor: new VistaRgba(0.18f, 0.20f, 0.32f),
                        grassCellSpacingMeters: 2.80f,
                        grassCoverageChance: 0.30f,
                        fernChance: 0.09f,
                        rockChance: 0.10f,
                        pebbleChance: 0.20f,
                        grassMinScale: 0.72f,
                        grassMaxScale: 1.22f,
                        windStrength: 0.09f,
                        windSpeed: 1.10f,
                        translucency: 0.52f,
                        drawDistanceMeters: 74f,
                        fullDensityDistanceMeters: 34f,
                        soilApronTextureResource: VolcanicSlagAshTextureResource,
                        soilApronNormalResource: VolcanicSlagAshNormalResource);

                case GroundCarpetBiome.MiragemCrystalSteppe:
                    return new GroundCarpetPalette(
                        grassRootColor: new VistaRgba(0.26f, 0.34f, 0.32f),
                        grassTipColor: new VistaRgba(0.66f, 0.76f, 0.62f),
                        fernRootColor: new VistaRgba(0.16f, 0.36f, 0.40f),
                        fernTipColor: new VistaRgba(0.42f, 0.78f, 0.82f),
                        rockBaseColor: new VistaRgba(0.44f, 0.46f, 0.48f),
                        rockTopAccentColor: new VistaRgba(0.56f, 0.76f, 0.80f),
                        pebbleColor: new VistaRgba(0.54f, 0.56f, 0.55f),
                        grassCellSpacingMeters: 2.55f,
                        grassCoverageChance: 0.36f,
                        fernChance: 0.08f,
                        rockChance: 0.09f,
                        pebbleChance: 0.22f,
                        grassMinScale: 0.75f,
                        grassMaxScale: 1.30f,
                        windStrength: 0.12f,
                        windSpeed: 1.20f,
                        translucency: 0.44f,
                        drawDistanceMeters: 76f,
                        fullDensityDistanceMeters: 36f,
                        soilApronTextureResource: SteppeSandRockTextureResource,
                        soilApronNormalResource: SteppeSandRockNormalResource);

                case GroundCarpetBiome.SelvaVyrRainforest:
                default:
                    return new GroundCarpetPalette(
                        grassRootColor: new VistaRgba(0.07f, 0.22f, 0.16f),
                        grassTipColor: new VistaRgba(0.28f, 0.68f, 0.44f),
                        fernRootColor: new VistaRgba(0.08f, 0.26f, 0.22f),
                        fernTipColor: new VistaRgba(0.32f, 0.76f, 0.58f),
                        rockBaseColor: new VistaRgba(0.16f, 0.22f, 0.20f),
                        rockTopAccentColor: new VistaRgba(0.20f, 0.42f, 0.30f),
                        pebbleColor: new VistaRgba(0.24f, 0.30f, 0.27f),
                        grassCellSpacingMeters: 2.15f,
                        grassCoverageChance: 0.68f,
                        fernChance: 0.22f,
                        rockChance: 0.08f,
                        pebbleChance: 0.18f,
                        grassMinScale: 0.90f,
                        grassMaxScale: 1.65f,
                        windStrength: 0.14f,
                        windSpeed: 1.15f,
                        translucency: 0.52f,
                        drawDistanceMeters: 78f,
                        fullDensityDistanceMeters: 36f,
                        soilApronTextureResource: MossyShoreEarthTextureResource,
                        soilApronNormalResource: MossyShoreEarthNormalResource);
            }
        }

        /// <summary>Densidade natural de prado em manchas orgânicas (0..1) para evitar tapete robótico uniforme.</summary>
        public static float EvaluateMeadowPatch01(float worldX, float worldZ)
        {
            float macro = EndlessHorizonVistaRules.Noise2(worldX * 0.042f + 13.7f, worldZ * 0.042f - 5.3f);
            float detail = EndlessHorizonVistaRules.Noise2(worldX * 0.135f - 4.1f, worldZ * 0.135f + 9.2f);
            return EndlessHorizonVistaRules.Smooth(0.20f, 0.84f, macro * 0.68f + detail * 0.32f);
        }

        /// <summary>Decisão determinística do que plantar em uma célula (cx, cz) respeitando inclinação e densidade de prado.</summary>
        public static GroundDetailSample EvaluateCell(
            GroundCarpetBiome biome,
            int cellX,
            int cellZ,
            float worldX,
            float worldZ,
            float slopeDegrees,
            float localDensityBoost01 = 1f)
        {
            if (slopeDegrees > MaxRockSlopeDegrees)
                return new GroundDetailSample(GroundDetailPropKind.None, 0f, 0f, 0f, 0f);

            var pal = GetPalette(biome);
            float r0 = CellHash(cellX, cellZ, 11);
            float r1 = CellHash(cellX, cellZ, 29);
            float r2 = CellHash(cellX, cellZ, 47);
            float r3 = CellHash(cellX, cellZ, 71);
            float r4 = CellHash(cellX, cellZ, 97);

            float jitterRange = pal.GrassCellSpacingMeters * 0.42f;
            float jx = (r1 * 2f - 1f) * jitterRange;
            float jz = (r2 * 2f - 1f) * jitterRange;
            float yaw = r3 * 360f;
            float patch = EvaluateMeadowPatch01(worldX + jx, worldZ + jz);
            float boost = Math.Max(0f, Math.Min(2.0f, localDensityBoost01));

            // Pedras esculpidas & seixos preferem áreas mais abertas ou margens inclinadas
            float rockBias = slopeDegrees > MaxGrassSlopeDegrees ? 1.45f : (1.15f - patch * 0.55f);
            float rockThreshold = pal.RockChance * rockBias;
            if (r0 < rockThreshold)
            {
                float rockScale = 0.65f + r4 * 1.15f;
                return new GroundDetailSample(GroundDetailPropKind.SculptedRock, jx, jz, yaw, rockScale);
            }

            float pebbleThreshold = rockThreshold + pal.PebbleChance * (1.10f - patch * 0.45f);
            if (r0 < pebbleThreshold)
            {
                float pebScale = 0.72f + r4 * 0.85f;
                return new GroundDetailSample(GroundDetailPropKind.ShorePebbleCluster, jx, jz, yaw, pebScale);
            }

            if (slopeDegrees > MaxGrassSlopeDegrees)
                return new GroundDetailSample(GroundDetailPropKind.None, 0f, 0f, 0f, 0f);

            float fernThreshold = pebbleThreshold + pal.FernChance * (0.45f + 0.85f * patch) * boost;
            if (r0 < fernThreshold)
            {
                float fernScale = 0.80f + r4 * 0.75f;
                return new GroundDetailSample(GroundDetailPropKind.WildFernPlant, jx, jz, yaw, fernScale);
            }

            float grassThreshold = fernThreshold + pal.GrassCoverageChance * (0.30f + 0.90f * patch) * boost;
            if (r0 < grassThreshold)
            {
                float grassScale = pal.GrassMinScale + r4 * (pal.GrassMaxScale - pal.GrassMinScale);
                grassScale *= 0.82f + 0.34f * patch;
                return new GroundDetailSample(GroundDetailPropKind.LushGrassTuft, jx, jz, yaw, grassScale);
            }

            return new GroundDetailSample(GroundDetailPropKind.None, 0f, 0f, 0f, 0f);
        }

        private static float CellHash(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + salt * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0x00FFFFFFu) / 16777216f;
            }
        }
    }
}
