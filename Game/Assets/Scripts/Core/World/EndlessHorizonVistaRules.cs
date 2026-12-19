using System;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Biomas suportados pelo sistema universal de Horizonte Sem Fim (<see cref="EndlessHorizonVistaRules"/>).
    /// Cada bioma substitui paredões fechados por uma ilusão de ótica em camadas com perspectiva aérea,
    /// neblina rasteira, planície/lago/mar distante e anel panorâmico de nuvens contraluminadas.
    /// </summary>
    public enum EndlessHorizonBiome
    {
        Phase1_KharDunSteppe = 0,
        Phase2_VaelMoraEmeraldValley = 1,
        Phase3_FerrumIXVolcanicHorizon = 2,
        Phase4_NoZeroChronoHorizon = 3,
        Phase5_MiragemMirrorHorizon = 4,
        Phase6_SelvaVyrCanopyHorizon = 5,
        DreamWorld_AstralHorizon = 6,
    }

    public enum VistaSilhouetteStyle
    {
        RollingHills = 0,
        MesaPlateaus = 1,
        AlpinePeaks = 2,
        VolcanicCaldera = 3,
        MegaSpireArray = 4,
        CrystalSpires = 5,
        GiantCanopyRidges = 6,
    }

    public enum VistaExpanseStyle
    {
        DrySteppePlain = 0,
        ShimmeringLakeValley = 1,
        MoltenAshSea = 2,
        ChronoCloudAbyss = 3,
        MirrorGlassDesert = 4,
        MistyRainforestBasin = 5,
        AstralMistSea = 6,
    }

    public readonly struct VistaRgba
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float A;

        public VistaRgba(float r, float g, float b, float a = 1f)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }
    }

    public readonly struct VistaLayerProfile
    {
        public readonly string Name;
        public readonly VistaSilhouetteStyle Style;
        public readonly float RadiusMeters;
        public readonly float MinHeightMeters;
        public readonly float MaxHeightMeters;
        public readonly float SlopeLean;
        public readonly VistaRgba Albedo;
        public readonly float AerialHaze01;
        public readonly float ParallaxFactor;
        public readonly int Segments;
        public readonly float Seed;

        public VistaLayerProfile(
            string name,
            VistaSilhouetteStyle style,
            float radiusMeters,
            float minHeightMeters,
            float maxHeightMeters,
            float slopeLean,
            VistaRgba albedo,
            float aerialHaze01,
            float parallaxFactor,
            int segments,
            float seed)
        {
            Name = name;
            Style = style;
            RadiusMeters = radiusMeters;
            MinHeightMeters = minHeightMeters;
            MaxHeightMeters = maxHeightMeters;
            SlopeLean = slopeLean;
            Albedo = albedo;
            AerialHaze01 = aerialHaze01;
            ParallaxFactor = parallaxFactor;
            Segments = segments;
            Seed = seed;
        }
    }

    public readonly struct VistaMistBandSpec
    {
        public readonly float RadiusMeters;
        public readonly float HeightMeters;
        public readonly float Opacity01;
        public readonly float DriftSpeed;

        public VistaMistBandSpec(float radiusMeters, float heightMeters, float opacity01, float driftSpeed)
        {
            RadiusMeters = radiusMeters;
            HeightMeters = heightMeters;
            Opacity01 = opacity01;
            DriftSpeed = driftSpeed;
        }
    }

    public readonly struct VistaGroundMistBlanketSpec
    {
        public readonly float InnerRadiusMeters;
        public readonly float OuterRadiusMeters;
        public readonly float BaseYOffsetMeters;
        public readonly float Opacity01;
        public readonly float DriftSpeed;
        public readonly VistaRgba CoolColor;
        public readonly VistaRgba WarmRimColor;

        public VistaGroundMistBlanketSpec(
            float innerRadiusMeters,
            float outerRadiusMeters,
            float baseYOffsetMeters,
            float opacity01,
            float driftSpeed,
            VistaRgba coolColor,
            VistaRgba warmRimColor)
        {
            InnerRadiusMeters = innerRadiusMeters;
            OuterRadiusMeters = outerRadiusMeters;
            BaseYOffsetMeters = baseYOffsetMeters;
            Opacity01 = opacity01;
            DriftSpeed = driftSpeed;
            CoolColor = coolColor;
            WarmRimColor = warmRimColor;
        }
    }

    public readonly struct VistaCloudVeilSpec
    {
        public readonly float RadiusMeters;
        public readonly float BaseYOffsetMeters;
        public readonly float HeightMeters;
        public readonly float Opacity01;
        public readonly float DriftSpeed;
        public readonly float HorizontalRepeats;
        public readonly VistaRgba CoolTint;
        public readonly VistaRgba WarmTint;

        public VistaCloudVeilSpec(
            float radiusMeters,
            float baseYOffsetMeters,
            float heightMeters,
            float opacity01,
            float driftSpeed,
            float horizontalRepeats,
            VistaRgba coolTint,
            VistaRgba warmTint)
        {
            RadiusMeters = radiusMeters;
            BaseYOffsetMeters = baseYOffsetMeters;
            HeightMeters = heightMeters;
            Opacity01 = opacity01;
            DriftSpeed = driftSpeed;
            HorizontalRepeats = horizontalRepeats;
            CoolTint = coolTint;
            WarmTint = warmTint;
        }
    }

    public sealed class VistaBiomeSpec
    {
        public EndlessHorizonBiome Biome;
        public VistaExpanseStyle ExpanseStyle;
        public float ExpanseInnerRadiusMeters;
        public float ExpanseOuterRadiusMeters;
        public float ExpanseBaseYOffsetMeters;
        public VistaRgba ExpanseColor;
        public VistaRgba SkyZenith;
        public VistaRgba SkyHorizonCool;
        public VistaRgba SkyHorizonWarm;
        public VistaRgba SkyBelow;
        public VistaRgba CloudLit;
        public VistaRgba CloudShadow;
        public VistaRgba MoonTint;
        public VistaRgba EmberAccent;
        public VistaRgba SkyFillColor;
        public float SkyFillIntensity;
        public float CloudCover;
        public float SkyExposure;
        public float LandmarkAngleRad;
        public VistaLayerProfile[] Layers;
        public VistaMistBandSpec[] MistBands;
        public VistaGroundMistBlanketSpec GroundMist;
        public VistaCloudVeilSpec CloudVeil;
    }

    /// <summary>
    /// Regras puras e determinísticas do motor de Horizonte Sem Fim AAA (ilusão de ótica 360° em camadas).
    /// Garante abertura visual sem paredões, perspectiva aérea progressiva, parallax ordenado e recorte seguro de câmera.
    /// </summary>
    public static class EndlessHorizonVistaRules
    {
        public const float MinFarClipMeters = 2600f;
        public const float MaxGroundMistOpacity = 0.42f;
        public const float MaxCloudVeilOpacity = 0.62f;
        public const string PanoramicCloudsTextureResource = "Textures/Environment/HorizonAAA/tex_aaa_ethereal_horizon_clouds";
        public const string SoftGroundTransitionShaderResource = "Shaders/Environment/PD_SoftGroundTransition";

        public static VistaBiomeSpec GetSpec(EndlessHorizonBiome biome)
        {
            switch (biome)
            {
                case EndlessHorizonBiome.Phase1_KharDunSteppe:
                    return BuildPhase1KharDun();
                case EndlessHorizonBiome.Phase2_VaelMoraEmeraldValley:
                    return BuildPhase2VaelMora();
                case EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon:
                    return BuildPhase3FerrumIX();
                case EndlessHorizonBiome.Phase4_NoZeroChronoHorizon:
                    return BuildPhase4NoZero();
                case EndlessHorizonBiome.Phase5_MiragemMirrorHorizon:
                    return BuildPhase5Miragem();
                case EndlessHorizonBiome.Phase6_SelvaVyrCanopyHorizon:
                    return BuildPhase6SelvaVyr();
                case EndlessHorizonBiome.DreamWorld_AstralHorizon:
                default:
                    return BuildDreamWorldAstral();
            }
        }

        /// <summary>Avalia a altura normalizada (0..1 entre MinHeight e MaxHeight) de uma silhueta periódica em 2π.</summary>
        public static float EvaluateSilhouetteHeight01(VistaLayerProfile layer, float angleRad, float landmarkAngleRad, out float emberGlow01)
        {
            emberGlow01 = 0f;
            float cx = (float)Math.Cos(angleRad);
            float cz = (float)Math.Sin(angleRad);

            float Sample(float freq, float off) =>
                Noise2(cx * freq + layer.Seed * 13.1f + off, cz * freq - layer.Seed * 7.7f - off);

            float Fbm(float freq, int oct)
            {
                float sum = 0f, amp = 0.5f, f = freq, norm = 0f;
                for (int i = 0; i < oct; i++)
                {
                    sum += amp * Sample(f, i * 3.17f);
                    norm += amp;
                    amp *= 0.5f;
                    f *= 2.07f;
                }
                return sum / norm;
            }

            switch (layer.Style)
            {
                case VistaSilhouetteStyle.RollingHills:
                {
                    float valley = Smooth(0.18f, 0.88f, Fbm(2.1f, 4));
                    float openGap = Smooth(0.26f, 0.68f, Sample(1.2f, 4.4f));
                    return Clamp01(valley * (0.35f + 0.65f * openGap));
                }
                case VistaSilhouetteStyle.MesaPlateaus:
                {
                    float n = Fbm(3.4f, 3);
                    float plateau = Smooth(0.55f, 0.61f, n);
                    float detail = Fbm(10.5f, 3);
                    float valley = Smooth(0.22f, 0.85f, Fbm(2.2f, 3));
                    return Clamp01(0.06f + 0.20f * valley + 0.74f * plateau * (0.85f + 0.15f * detail));
                }
                case VistaSilhouetteStyle.AlpinePeaks:
                {
                    float v = 0f, amp = 0.55f, f = 3.1f;
                    for (int i = 0; i < 5; i++)
                    {
                        float r = 1f - Math.Abs(2f * Sample(f, i * 5.3f) - 1f);
                        v += amp * r * r;
                        amp *= 0.5f;
                        f *= 2.1f;
                    }
                    // Mantém vales abertos entre cadeias para enxergar o horizonte luminoso
                    float corridor = Smooth(0.18f, 0.78f, Fbm(1.35f, 3));
                    return Clamp01(Smooth(0.24f, 0.94f, v) * (0.28f + 0.72f * corridor));
                }
                case VistaSilhouetteStyle.VolcanicCaldera:
                {
                    float broad = Smooth(0.16f, 0.88f, Fbm(1.8f, 4));
                    float da = DeltaAngleRad(angleRad, landmarkAngleRad);
                    float cone = (float)Math.Pow(Clamp01(1f - Math.Abs(da) / 0.17f), 1.25f);
                    float crater = Smooth(0.05f, 0.0f, Math.Abs(da) - 0.014f);
                    // Chaminés secundárias ao longo da bacia vulcânica
                    float furnacePeak = Smooth(0.68f, 0.78f, Fbm(4.6f, 3));
                    emberGlow01 = Clamp01(Math.Max(crater, furnacePeak * 0.45f));
                    float h = Math.Max(broad * 0.58f, Math.Min(1f, cone * 1.06f) - crater * 0.07f);
                    return Clamp01(Math.Max(h, furnacePeak * 0.72f));
                }
                case VistaSilhouetteStyle.MegaSpireArray:
                {
                    float skyline = Fbm(2.5f, 3);
                    float towerStep = Smooth(0.54f, 0.58f, Fbm(7.8f, 2));
                    float needles = (float)Math.Pow(Smooth(0.64f, 0.86f, Sample(12.4f, 1.9f)), 1.6f);
                    emberGlow01 = Clamp01(needles * 0.65f);
                    return Clamp01(0.08f + skyline * 0.24f + towerStep * 0.42f + needles * 0.28f);
                }
                case VistaSilhouetteStyle.CrystalSpires:
                {
                    float ridge = 1f - Math.Abs(2f * Sample(4.2f, 2.1f) - 1f);
                    float shards = (float)Math.Pow(Clamp01(ridge), 2.4f);
                    float dunes = Smooth(0.15f, 0.85f, Fbm(1.7f, 3));
                    emberGlow01 = Clamp01(Smooth(0.72f, 0.96f, shards) * 0.55f);
                    return Clamp01(0.08f + dunes * 0.28f + shards * 0.64f);
                }
                case VistaSilhouetteStyle.GiantCanopyRidges:
                default:
                {
                    float canopyDomes = Smooth(0.20f, 0.84f, Fbm(2.6f, 4));
                    float crownBumps = Smooth(0.45f, 0.85f, Fbm(6.5f, 3));
                    float mistGap = Smooth(0.20f, 0.62f, Sample(1.4f, 7.1f));
                    emberGlow01 = Clamp01(Smooth(0.78f, 0.96f, crownBumps) * 0.30f);
                    return Clamp01((canopyDomes * 0.68f + crownBumps * 0.32f) * (0.34f + 0.66f * mistGap));
                }
            }
        }

        public static float EvaluateFacetAngleRad(VistaLayerProfile layer, float angleRad, float heightFrac01)
        {
            float c = (float)Math.Cos(angleRad);
            float s = (float)Math.Sin(angleRad);
            return (Noise2(c * 3.0f + layer.Seed * 3f + heightFrac01 * 0.9f, s * 3.0f - layer.Seed) - 0.5f) * 0.78f
                 + (Noise2(c * 9.0f - layer.Seed, s * 9.0f + heightFrac01 * 1.7f) - 0.5f) * 0.42f;
        }

        public static float EvaluateRockTone(VistaLayerProfile layer, float angleRad, float heightFrac01)
        {
            float c = (float)Math.Cos(angleRad);
            float s = (float)Math.Sin(angleRad);
            return 0.88f + 0.24f * Noise2(c * 7f + layer.Seed, s * 7f + heightFrac01 * 2.3f);
        }

        /// <summary>Curvatura suave do solo/lago/planície além da borda jogável (evita corte reto no horizonte).</summary>
        public static float EvaluateSkirtDropY(float baseY, float distanceBeyondInnerMeters, VistaExpanseStyle style)
        {
            float d = Math.Max(0f, distanceBeyondInnerMeters);
            float curvature = style == VistaExpanseStyle.ShimmeringLakeValley || style == VistaExpanseStyle.MirrorGlassDesert
                ? 0.000010f
                : 0.000018f;
            return baseY - 0.12f - curvature * d * d;
        }

        // ------------------------------------------------------------------ Perfis dos 7 biomas
        private static VistaBiomeSpec BuildPhase1KharDun() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase1_KharDunSteppe,
            ExpanseStyle = VistaExpanseStyle.DrySteppePlain,
            ExpanseInnerRadiusMeters = 190f,
            ExpanseOuterRadiusMeters = 1650f,
            ExpanseBaseYOffsetMeters = -0.35f,
            ExpanseColor = new VistaRgba(0.28f, 0.22f, 0.18f),
            SkyZenith = new VistaRgba(0.15f, 0.30f, 0.56f),
            SkyHorizonCool = new VistaRgba(0.68f, 0.74f, 0.84f),
            SkyHorizonWarm = new VistaRgba(1.18f, 0.90f, 0.66f),
            SkyBelow = new VistaRgba(0.52f, 0.50f, 0.52f),
            CloudLit = new VistaRgba(1.26f, 1.14f, 0.98f),
            CloudShadow = new VistaRgba(0.50f, 0.50f, 0.62f),
            MoonTint = new VistaRgba(0.86f, 0.84f, 0.96f),
            EmberAccent = new VistaRgba(4.0f, 1.3f, 0.35f),
            SkyFillColor = new VistaRgba(0.58f, 0.70f, 1.0f),
            SkyFillIntensity = 0.24f,
            CloudCover = 0.42f,
            SkyExposure = 1.02f,
            LandmarkAngleRad = 0.62f,
            Layers = new[]
            {
                new VistaLayerProfile("KD_Vista_1_Foothills", VistaSilhouetteStyle.RollingHills, 320f, 6f, 24f, 1.6f, new VistaRgba(0.22f, 0.16f, 0.14f), 0.22f, 0.14f, 320, 1.3f),
                new VistaLayerProfile("KD_Vista_2_Mesas", VistaSilhouetteStyle.MesaPlateaus, 520f, 10f, 60f, 0.60f, new VistaRgba(0.28f, 0.19f, 0.17f), 0.42f, 0.34f, 420, 7.9f),
                new VistaLayerProfile("KD_Vista_3_Peaks", VistaSilhouetteStyle.AlpinePeaks, 780f, 34f, 130f, 0.95f, new VistaRgba(0.27f, 0.24f, 0.29f), 0.56f, 0.54f, 520, 3.1f),
                new VistaLayerProfile("KD_Vista_4_VolcanoRidge", VistaSilhouetteStyle.VolcanicCaldera, 1120f, 62f, 195f, 1.15f, new VistaRgba(0.32f, 0.34f, 0.44f), 0.72f, 0.74f, 560, 5.5f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(410f, 32f, 0.48f, 0.011f),
                new VistaMistBandSpec(640f, 58f, 0.42f, 0.016f),
                new VistaMistBandSpec(930f, 88f, 0.36f, 0.020f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(110f, 520f, 1.1f, 0.26f, 0.012f, new VistaRgba(0.74f, 0.78f, 0.86f), new VistaRgba(1.12f, 0.88f, 0.68f)),
            CloudVeil = new VistaCloudVeilSpec(1320f, -15f, 320f, 0.44f, 0.004f, 3f, new VistaRgba(0.76f, 0.80f, 0.90f), new VistaRgba(1.18f, 0.94f, 0.74f)),
        };

        private static VistaBiomeSpec BuildPhase2VaelMora() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase2_VaelMoraEmeraldValley,
            ExpanseStyle = VistaExpanseStyle.ShimmeringLakeValley,
            ExpanseInnerRadiusMeters = 232f,
            ExpanseOuterRadiusMeters = 1750f,
            ExpanseBaseYOffsetMeters = -1.15f, // Continua o espelho d'água turquesa-esmeralda além das margens!
            ExpanseColor = new VistaRgba(0.20f, 0.36f, 0.38f),
            SkyZenith = new VistaRgba(0.18f, 0.25f, 0.48f),
            SkyHorizonCool = new VistaRgba(0.56f, 0.68f, 0.78f),
            SkyHorizonWarm = new VistaRgba(1.06f, 0.86f, 0.92f), // Crepúsculo perolado/violeta + névoa ciano (ref. Aion 2 + Vael-Mora)
            SkyBelow = new VistaRgba(0.32f, 0.44f, 0.48f),
            CloudLit = new VistaRgba(1.18f, 1.06f, 1.14f),
            CloudShadow = new VistaRgba(0.40f, 0.46f, 0.60f),
            MoonTint = new VistaRgba(0.78f, 0.94f, 0.98f),
            EmberAccent = new VistaRgba(0.45f, 1.95f, 1.65f), // Brilho etéreo cristalino nos picos distantes
            SkyFillColor = new VistaRgba(0.62f, 0.82f, 0.88f),
            SkyFillIntensity = 0.28f,
            CloudCover = 0.50f,
            SkyExposure = 1.04f,
            LandmarkAngleRad = 1.15f,
            Layers = new[]
            {
                new VistaLayerProfile("VM_Vista_1_MossBluffs", VistaSilhouetteStyle.RollingHills, 370f, 10f, 34f, 1.55f, new VistaRgba(0.16f, 0.26f, 0.24f), 0.24f, 0.14f, 320, 2.1f),
                new VistaLayerProfile("VM_Vista_2_EmeraldRidge", VistaSilhouetteStyle.GiantCanopyRidges, 580f, 18f, 76f, 1.15f, new VistaRgba(0.18f, 0.30f, 0.32f), 0.44f, 0.34f, 400, 6.4f),
                new VistaLayerProfile("VM_Vista_3_GlassPeaks", VistaSilhouetteStyle.AlpinePeaks, 880f, 44f, 152f, 0.90f, new VistaRgba(0.24f, 0.32f, 0.42f), 0.60f, 0.54f, 480, 9.2f),
                new VistaLayerProfile("VM_Vista_4_DistantSanctuaryRange", VistaSilhouetteStyle.CrystalSpires, 1260f, 70f, 220f, 1.05f, new VistaRgba(0.34f, 0.38f, 0.52f), 0.76f, 0.74f, 520, 4.7f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(465f, 38f, 0.52f, 0.010f),
                new VistaMistBandSpec(725f, 64f, 0.46f, 0.015f),
                new VistaMistBandSpec(1060f, 96f, 0.40f, 0.020f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(165f, 680f, 0.65f, 0.32f, 0.014f, new VistaRgba(0.62f, 0.78f, 0.84f), new VistaRgba(0.98f, 0.84f, 0.94f)),
            CloudVeil = new VistaCloudVeilSpec(1450f, -20f, 360f, 0.52f, 0.005f, 3f, new VistaRgba(0.72f, 0.82f, 0.94f), new VistaRgba(1.12f, 0.94f, 1.02f)),
        };

        private static VistaBiomeSpec BuildPhase3FerrumIX() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon,
            ExpanseStyle = VistaExpanseStyle.MoltenAshSea,
            ExpanseInnerRadiusMeters = 205f,
            ExpanseOuterRadiusMeters = 1750f,
            ExpanseBaseYOffsetMeters = -3.6f,
            ExpanseColor = new VistaRgba(0.22f, 0.13f, 0.10f),
            SkyZenith = new VistaRgba(0.14f, 0.12f, 0.19f),
            SkyHorizonCool = new VistaRgba(0.48f, 0.32f, 0.26f),
            SkyHorizonWarm = new VistaRgba(1.28f, 0.68f, 0.32f),
            SkyBelow = new VistaRgba(0.32f, 0.16f, 0.10f),
            CloudLit = new VistaRgba(1.24f, 0.76f, 0.46f),
            CloudShadow = new VistaRgba(0.28f, 0.18f, 0.20f),
            MoonTint = new VistaRgba(0.96f, 0.74f, 0.58f),
            EmberAccent = new VistaRgba(4.2f, 1.35f, 0.28f),
            SkyFillColor = new VistaRgba(0.96f, 0.56f, 0.34f),
            SkyFillIntensity = 0.24f,
            CloudCover = 0.52f,
            SkyExposure = 1.00f,
            LandmarkAngleRad = 0.82f,
            Layers = new[]
            {
                new VistaLayerProfile("FX_Vista_1_SlagRidges", VistaSilhouetteStyle.MesaPlateaus, 340f, 12f, 42f, 0.85f, new VistaRgba(0.18f, 0.12f, 0.11f), 0.22f, 0.14f, 320, 3.3f),
                new VistaLayerProfile("FX_Vista_2_FoundryTowers", VistaSilhouetteStyle.MegaSpireArray, 540f, 22f, 92f, 0.45f, new VistaRgba(0.22f, 0.14f, 0.13f), 0.42f, 0.34f, 420, 8.7f),
                new VistaLayerProfile("FX_Vista_3_CalderaCrags", VistaSilhouetteStyle.AlpinePeaks, 840f, 44f, 165f, 0.90f, new VistaRgba(0.28f, 0.18f, 0.18f), 0.58f, 0.54f, 480, 1.9f),
                new VistaLayerProfile("FX_Vista_4_SuperVolcanoes", VistaSilhouetteStyle.VolcanicCaldera, 1220f, 75f, 240f, 1.10f, new VistaRgba(0.34f, 0.22f, 0.22f), 0.74f, 0.74f, 520, 6.2f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(435f, 38f, 0.50f, 0.012f),
                new VistaMistBandSpec(685f, 66f, 0.44f, 0.017f),
                new VistaMistBandSpec(1020f, 102f, 0.38f, 0.022f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(155f, 640f, -1.8f, 0.32f, 0.016f, new VistaRgba(0.46f, 0.28f, 0.22f), new VistaRgba(1.18f, 0.58f, 0.26f)),
            CloudVeil = new VistaCloudVeilSpec(1420f, -18f, 350f, 0.48f, 0.005f, 3f, new VistaRgba(0.56f, 0.36f, 0.30f), new VistaRgba(1.22f, 0.74f, 0.42f)),
        };

        private static VistaBiomeSpec BuildPhase4NoZero() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase4_NoZeroChronoHorizon,
            ExpanseStyle = VistaExpanseStyle.ChronoCloudAbyss,
            ExpanseInnerRadiusMeters = 205f,
            ExpanseOuterRadiusMeters = 1750f,
            ExpanseBaseYOffsetMeters = -8.0f,
            ExpanseColor = new VistaRgba(0.08f, 0.07f, 0.18f),
            SkyZenith = new VistaRgba(0.05f, 0.05f, 0.16f),
            SkyHorizonCool = new VistaRgba(0.24f, 0.28f, 0.56f),
            SkyHorizonWarm = new VistaRgba(0.68f, 0.42f, 0.96f),
            SkyBelow = new VistaRgba(0.08f, 0.09f, 0.22f),
            CloudLit = new VistaRgba(0.76f, 0.66f, 1.18f),
            CloudShadow = new VistaRgba(0.16f, 0.14f, 0.34f),
            MoonTint = new VistaRgba(0.56f, 0.90f, 1.00f),
            EmberAccent = new VistaRgba(0.35f, 2.2f, 2.8f),
            SkyFillColor = new VistaRgba(0.52f, 0.68f, 1.00f),
            SkyFillIntensity = 0.26f,
            CloudCover = 0.46f,
            SkyExposure = 0.96f,
            LandmarkAngleRad = 1.57f,
            Layers = new[]
            {
                new VistaLayerProfile("NZ_Vista_1_DataPylons", VistaSilhouetteStyle.MegaSpireArray, 360f, 16f, 64f, 0.30f, new VistaRgba(0.10f, 0.10f, 0.22f), 0.24f, 0.15f, 320, 4.1f),
                new VistaLayerProfile("NZ_Vista_2_ChronoArches", VistaSilhouetteStyle.MesaPlateaus, 590f, 28f, 110f, 0.45f, new VistaRgba(0.14f, 0.14f, 0.30f), 0.44f, 0.35f, 400, 9.5f),
                new VistaLayerProfile("NZ_Vista_3_ObsidianCitadel", VistaSilhouetteStyle.MegaSpireArray, 900f, 48f, 185f, 0.38f, new VistaRgba(0.18f, 0.19f, 0.38f), 0.60f, 0.55f, 480, 2.7f),
                new VistaLayerProfile("NZ_Vista_4_LoopHorizon", VistaSilhouetteStyle.CrystalSpires, 1280f, 75f, 250f, 0.85f, new VistaRgba(0.24f, 0.26f, 0.50f), 0.76f, 0.75f, 520, 7.2f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(470f, 44f, 0.46f, 0.012f),
                new VistaMistBandSpec(740f, 76f, 0.42f, 0.018f),
                new VistaMistBandSpec(1090f, 110f, 0.36f, 0.022f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(160f, 680f, -3.5f, 0.34f, 0.018f, new VistaRgba(0.26f, 0.44f, 0.72f), new VistaRgba(0.76f, 0.44f, 1.00f)),
            CloudVeil = new VistaCloudVeilSpec(1460f, -25f, 390f, 0.52f, 0.006f, 3f, new VistaRgba(0.42f, 0.48f, 0.82f), new VistaRgba(0.84f, 0.58f, 1.12f)),
        };

        private static VistaBiomeSpec BuildPhase5Miragem() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase5_MiragemMirrorHorizon,
            ExpanseStyle = VistaExpanseStyle.MirrorGlassDesert,
            ExpanseInnerRadiusMeters = 205f,
            ExpanseOuterRadiusMeters = 1750f,
            ExpanseBaseYOffsetMeters = -2.2f,
            ExpanseColor = new VistaRgba(0.32f, 0.54f, 0.60f),
            SkyZenith = new VistaRgba(0.14f, 0.34f, 0.50f),
            SkyHorizonCool = new VistaRgba(0.48f, 0.78f, 0.84f),
            SkyHorizonWarm = new VistaRgba(1.16f, 0.92f, 0.72f),
            SkyBelow = new VistaRgba(0.34f, 0.56f, 0.64f),
            CloudLit = new VistaRgba(1.22f, 1.12f, 1.02f),
            CloudShadow = new VistaRgba(0.38f, 0.56f, 0.68f),
            MoonTint = new VistaRgba(0.74f, 0.98f, 1.00f),
            EmberAccent = new VistaRgba(0.50f, 2.25f, 2.15f),
            SkyFillColor = new VistaRgba(0.56f, 0.88f, 0.92f),
            SkyFillIntensity = 0.28f,
            CloudCover = 0.44f,
            SkyExposure = 1.05f,
            LandmarkAngleRad = 2.10f,
            Layers = new[]
            {
                new VistaLayerProfile("MV_Vista_1_GlassDunes", VistaSilhouetteStyle.RollingHills, 350f, 8f, 30f, 1.70f, new VistaRgba(0.38f, 0.46f, 0.48f), 0.24f, 0.14f, 320, 5.2f),
                new VistaLayerProfile("MV_Vista_2_QuartzNeedles", VistaSilhouetteStyle.CrystalSpires, 570f, 18f, 84f, 0.65f, new VistaRgba(0.32f, 0.52f, 0.58f), 0.44f, 0.34f, 420, 1.8f),
                new VistaLayerProfile("MV_Vista_3_MirageCitadels", VistaSilhouetteStyle.MesaPlateaus, 870f, 38f, 148f, 0.60f, new VistaRgba(0.40f, 0.54f, 0.62f), 0.60f, 0.54f, 480, 8.3f),
                new VistaLayerProfile("MV_Vista_4_PrismRange", VistaSilhouetteStyle.AlpinePeaks, 1250f, 65f, 215f, 0.95f, new VistaRgba(0.46f, 0.60f, 0.72f), 0.76f, 0.74f, 520, 3.6f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(460f, 36f, 0.48f, 0.011f),
                new VistaMistBandSpec(720f, 64f, 0.42f, 0.015f),
                new VistaMistBandSpec(1050f, 96f, 0.36f, 0.019f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(160f, 660f, -0.5f, 0.30f, 0.014f, new VistaRgba(0.56f, 0.84f, 0.88f), new VistaRgba(1.14f, 0.94f, 0.76f)),
            CloudVeil = new VistaCloudVeilSpec(1450f, -18f, 360f, 0.48f, 0.005f, 3f, new VistaRgba(0.62f, 0.86f, 0.92f), new VistaRgba(1.18f, 0.98f, 0.82f)),
        };

        private static VistaBiomeSpec BuildPhase6SelvaVyr() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase6_SelvaVyrCanopyHorizon,
            ExpanseStyle = VistaExpanseStyle.MistyRainforestBasin,
            ExpanseInnerRadiusMeters = 205f,
            ExpanseOuterRadiusMeters = 1750f,
            ExpanseBaseYOffsetMeters = -3.0f,
            ExpanseColor = new VistaRgba(0.10f, 0.24f, 0.20f),
            SkyZenith = new VistaRgba(0.08f, 0.20f, 0.28f),
            SkyHorizonCool = new VistaRgba(0.28f, 0.56f, 0.52f),
            SkyHorizonWarm = new VistaRgba(0.90f, 0.82f, 0.56f),
            SkyBelow = new VistaRgba(0.12f, 0.28f, 0.24f),
            CloudLit = new VistaRgba(0.86f, 1.06f, 0.92f),
            CloudShadow = new VistaRgba(0.18f, 0.34f, 0.36f),
            MoonTint = new VistaRgba(0.64f, 0.98f, 0.86f),
            EmberAccent = new VistaRgba(0.45f, 2.15f, 1.35f),
            SkyFillColor = new VistaRgba(0.46f, 0.86f, 0.74f),
            SkyFillIntensity = 0.26f,
            CloudCover = 0.54f,
            SkyExposure = 1.00f,
            LandmarkAngleRad = 1.42f,
            Layers = new[]
            {
                new VistaLayerProfile("SV_Vista_1_JungleCanopy", VistaSilhouetteStyle.GiantCanopyRidges, 340f, 14f, 48f, 1.25f, new VistaRgba(0.11f, 0.24f, 0.19f), 0.24f, 0.14f, 320, 2.4f),
                new VistaLayerProfile("SV_Vista_2_MotherTrees", VistaSilhouetteStyle.GiantCanopyRidges, 560f, 26f, 98f, 1.05f, new VistaRgba(0.13f, 0.29f, 0.26f), 0.44f, 0.34f, 400, 7.6f),
                new VistaLayerProfile("SV_Vista_3_MistKarsts", VistaSilhouetteStyle.AlpinePeaks, 860f, 46f, 168f, 0.85f, new VistaRgba(0.18f, 0.34f, 0.35f), 0.60f, 0.54f, 480, 4.3f),
                new VistaLayerProfile("SV_Vista_4_ElderCanopy", VistaSilhouetteStyle.GiantCanopyRidges, 1240f, 70f, 225f, 1.00f, new VistaRgba(0.24f, 0.40f, 0.44f), 0.76f, 0.74f, 520, 9.1f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(450f, 42f, 0.54f, 0.011f),
                new VistaMistBandSpec(710f, 70f, 0.46f, 0.016f),
                new VistaMistBandSpec(1050f, 104f, 0.40f, 0.020f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(155f, 650f, -0.6f, 0.34f, 0.015f, new VistaRgba(0.32f, 0.66f, 0.58f), new VistaRgba(0.92f, 0.84f, 0.54f)),
            CloudVeil = new VistaCloudVeilSpec(1430f, -20f, 360f, 0.50f, 0.005f, 3f, new VistaRgba(0.42f, 0.72f, 0.68f), new VistaRgba(0.96f, 0.90f, 0.68f)),
        };

        private static VistaBiomeSpec BuildDreamWorldAstral() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.DreamWorld_AstralHorizon,
            ExpanseStyle = VistaExpanseStyle.AstralMistSea,
            ExpanseInnerRadiusMeters = 140f,
            ExpanseOuterRadiusMeters = 1700f,
            ExpanseBaseYOffsetMeters = -3.0f,
            ExpanseColor = new VistaRgba(0.20f, 0.24f, 0.38f),
            SkyZenith = new VistaRgba(0.14f, 0.20f, 0.42f),
            SkyHorizonCool = new VistaRgba(0.56f, 0.66f, 0.86f),
            SkyHorizonWarm = new VistaRgba(1.12f, 0.90f, 0.82f),
            SkyBelow = new VistaRgba(0.34f, 0.40f, 0.58f),
            CloudLit = new VistaRgba(1.22f, 1.10f, 1.16f),
            CloudShadow = new VistaRgba(0.36f, 0.40f, 0.60f),
            MoonTint = new VistaRgba(0.84f, 0.90f, 1.00f),
            EmberAccent = new VistaRgba(0.90f, 1.55f, 2.40f),
            SkyFillColor = new VistaRgba(0.66f, 0.78f, 1.00f),
            SkyFillIntensity = 0.28f,
            CloudCover = 0.55f,
            SkyExposure = 1.04f,
            LandmarkAngleRad = 0.95f,
            Layers = new[]
            {
                new VistaLayerProfile("DW_Vista_1_CloudRidges", VistaSilhouetteStyle.RollingHills, 320f, 10f, 36f, 1.50f, new VistaRgba(0.22f, 0.26f, 0.40f), 0.30f, 0.16f, 320, 1.7f),
                new VistaLayerProfile("DW_Vista_2_AstralSpire", VistaSilhouetteStyle.CrystalSpires, 540f, 22f, 86f, 0.90f, new VistaRgba(0.28f, 0.32f, 0.48f), 0.48f, 0.36f, 400, 5.9f),
                new VistaLayerProfile("DW_Vista_3_DreamPeaks", VistaSilhouetteStyle.AlpinePeaks, 840f, 44f, 158f, 0.95f, new VistaRgba(0.34f, 0.38f, 0.56f), 0.64f, 0.56f, 480, 8.4f),
                new VistaLayerProfile("DW_Vista_4_CelestialHorizon", VistaSilhouetteStyle.AlpinePeaks, 1220f, 68f, 220f, 1.10f, new VistaRgba(0.42f, 0.46f, 0.64f), 0.78f, 0.76f, 520, 3.2f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(430f, 42f, 0.52f, 0.011f),
                new VistaMistBandSpec(690f, 70f, 0.46f, 0.016f),
                new VistaMistBandSpec(1030f, 104f, 0.40f, 0.021f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(90f, 620f, -0.4f, 0.36f, 0.015f, new VistaRgba(0.68f, 0.76f, 0.94f), new VistaRgba(1.14f, 0.90f, 0.86f)),
            CloudVeil = new VistaCloudVeilSpec(1400f, -24f, 390f, 0.56f, 0.005f, 3f, new VistaRgba(0.76f, 0.82f, 0.98f), new VistaRgba(1.18f, 0.96f, 0.90f)),
        };

        // ------------------------------------------------------------------ Matemática determinística pura
        public static float Clamp01(float x) => x < 0f ? 0f : (x > 1f ? 1f : x);

        public static float Smooth(float e0, float e1, float x)
        {
            float d = e1 - e0;
            if (Math.Abs(d) < 1e-6f) return x >= e1 ? 1f : 0f;
            float t = Clamp01((x - e0) / d);
            return t * t * (3f - 2f * t);
        }

        private static float DeltaAngleRad(float a, float b)
        {
            float d = (a - b) % ((float)Math.PI * 2f);
            if (d > (float)Math.PI) d -= (float)Math.PI * 2f;
            if (d < -(float)Math.PI) d += (float)Math.PI * 2f;
            return d;
        }

        private static float Hash2(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0x00FFFFFFu) / 16777216f;
            }
        }

        public static float Noise2(float x, float y)
        {
            int ix = (int)Math.Floor(x);
            int iy = (int)Math.Floor(y);
            float fx = x - ix;
            float fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash2(ix, iy);
            float b = Hash2(ix + 1, iy);
            float c = Hash2(ix, iy + 1);
            float d = Hash2(ix + 1, iy + 1);
            return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fy;
        }
    }
}
