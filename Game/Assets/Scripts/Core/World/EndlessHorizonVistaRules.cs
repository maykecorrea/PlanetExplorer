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
        Phase7_FendaDestrocosRiftHorizon = 7,
        Phase8_EclipsePerpetuoTwinSunHorizon = 8,
        Phase9_MarDeNevoaIonicHorizon = 9,
        Phase10_CoracaoAnuFracturedHorizon = 10,
        Epilogue_PortoLivreGoldenHorizon = 11,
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

    public readonly struct VistaPanoramaSet
    {
        public readonly string FarPath;
        public readonly string MidPath;
        public readonly string NearPath;
        public readonly string DriftVeilPath;
        public readonly float EmberGlow;
        public readonly float TileU;

        public VistaPanoramaSet(
            string farPath,
            string midPath,
            string nearPath,
            string driftVeilPath,
            float emberGlow,
            float tileU)
        {
            FarPath = farPath;
            MidPath = midPath;
            NearPath = nearPath;
            DriftVeilPath = driftVeilPath;
            EmberGlow = emberGlow;
            TileU = tileU;
        }
    }

    /// <summary>
    /// Regras puras e determinísticas do motor de Horizonte Sem Fim AAA (ilusão de ótica 360° em camadas).
    /// Garante abertura visual sem paredões, perspectiva aérea progressiva, parallax ordenado e recorte seguro de câmera.
    /// </summary>
    public static class EndlessHorizonVistaRules
    {
        public const float MinFarClipMeters = 6400f;
        public const float VisualSkirtInnerRadiusMeters = 992f;
        public const float MaxGroundMistOpacity = 0.42f;
        public const float MaxCloudVeilOpacity = 0.62f;
        public const string PanoramicCloudsTextureResource = "Textures/Environment/HorizonAAA/tex_aaa_ethereal_horizon_clouds";
        public const string HorizonPanoramaDirectory = "Textures/Environment/HorizonAAA/";
        public const string HorizonPanoramaDriftVeilResource = "Textures/Environment/HorizonAAA/tex_khardun_horizon_drift_veil";
        public const string SoftGroundTransitionShaderResource = "Shaders/Environment/PD_SoftGroundTransition";
        public const float ReferenceViewportAspect = 16f / 9f;
        public const float ReferenceVerticalFovDegrees = 52f;

        /// <summary>
        /// Retorna o conjunto de texturas panorâmicas 360° em camadas para os 11 biomas abertos
        /// (Fases 1-10 e Epílogo Porto Livre de ANU). <see cref="EndlessHorizonBiome.DreamWorld_AstralHorizon"/>
        /// retorna <c>false</c> para preservar seu horizonte astral procedural.
        /// </summary>
        public static bool TryGetPanoramaSet(EndlessHorizonBiome biome, out VistaPanoramaSet set)
        {
            const string dir = HorizonPanoramaDirectory;
            const string veil = HorizonPanoramaDriftVeilResource;

            switch (biome)
            {
                case EndlessHorizonBiome.Phase1_KharDunSteppe:
                    set = new VistaPanoramaSet(
                        dir + "tex_khardun_horizon_far_peaks",
                        dir + "tex_khardun_horizon_mid_mesas",
                        dir + "tex_khardun_horizon_near_dunes",
                        veil,
                        emberGlow: 0.72f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Phase2_VaelMoraEmeraldValley:
                    set = new VistaPanoramaSet(
                        dir + "tex_p2_vaelmora_horizon_far",
                        dir + "tex_p2_vaelmora_horizon_mid",
                        dir + "tex_p2_vaelmora_horizon_near",
                        veil,
                        emberGlow: 0f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon:
                    set = new VistaPanoramaSet(
                        dir + "tex_p3_ferrum_horizon_far",
                        dir + "tex_p3_ferrum_horizon_mid",
                        dir + "tex_p3_ferrum_horizon_near",
                        veil,
                        emberGlow: 0.85f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Phase4_NoZeroChronoHorizon:
                    set = new VistaPanoramaSet(
                        dir + "tex_p4_nozero_horizon_far",
                        dir + "tex_p4_nozero_horizon_mid",
                        dir + "tex_p4_nozero_horizon_near",
                        veil,
                        emberGlow: 0f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Phase5_MiragemMirrorHorizon:
                    set = new VistaPanoramaSet(
                        dir + "tex_p5_miragem_horizon_far",
                        dir + "tex_p5_miragem_horizon_mid",
                        dir + "tex_p5_miragem_horizon_near",
                        veil,
                        emberGlow: 0f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Phase6_SelvaVyrCanopyHorizon:
                    set = new VistaPanoramaSet(
                        dir + "tex_p6_selvavyr_horizon_far",
                        dir + "tex_p6_selvavyr_horizon_mid",
                        dir + "tex_p6_selvavyr_horizon_near",
                        veil,
                        emberGlow: 0f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Phase7_FendaDestrocosRiftHorizon:
                    set = new VistaPanoramaSet(
                        dir + "tex_p7_fenda_horizon_far",
                        dir + "tex_p7_fenda_horizon_mid",
                        dir + "tex_p7_fenda_horizon_near",
                        veil,
                        emberGlow: 0.45f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Phase8_EclipsePerpetuoTwinSunHorizon:
                    set = new VistaPanoramaSet(
                        dir + "tex_p8_eclipse_horizon_far",
                        dir + "tex_p8_eclipse_horizon_mid",
                        dir + "tex_p8_eclipse_horizon_near",
                        veil,
                        emberGlow: 0.55f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Phase9_MarDeNevoaIonicHorizon:
                    set = new VistaPanoramaSet(
                        dir + "tex_p9_mardenevoa_horizon_far",
                        dir + "tex_p9_mardenevoa_horizon_mid",
                        dir + "tex_p9_mardenevoa_horizon_near",
                        veil,
                        emberGlow: 0f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Phase10_CoracaoAnuFracturedHorizon:
                    set = new VistaPanoramaSet(
                        dir + "tex_p10_coracaoanu_horizon_far",
                        dir + "tex_p10_coracaoanu_horizon_mid",
                        dir + "tex_p10_coracaoanu_horizon_near",
                        veil,
                        emberGlow: 0.35f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.Epilogue_PortoLivreGoldenHorizon:
                    set = new VistaPanoramaSet(
                        dir + "tex_ep_portolivre_horizon_far",
                        dir + "tex_ep_portolivre_horizon_mid",
                        dir + "tex_ep_portolivre_horizon_near",
                        veil,
                        emberGlow: 0f,
                        tileU: 6f);
                    return true;
                case EndlessHorizonBiome.DreamWorld_AstralHorizon:
                default:
                    set = default;
                    return false;
            }
        }

        public static float ComputeProportionalTileU(
            float radiusMeters,
            float bandHeightMeters,
            float textureAspect,
            float minTileU = 5f,
            float maxTileU = 10f)
        {
            float r = radiusMeters > 1f ? radiusMeters : 1f;
            float h = bandHeightMeters > 1f ? bandHeightMeters : 1f;
            float a = textureAspect > 0.5f ? textureAspect : 2.7f;
            float raw = (2f * (float)Math.PI * r) / (h * a);
            float rounded = (float)Math.Round(raw);
            if (rounded < minTileU) return minTileU;
            if (rounded > maxTileU) return maxTileU;
            return rounded;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public static float ComputeResponsiveVerticalScale(float cameraAspect, float verticalFovDegrees)
        {
            if (!IsFinite(cameraAspect) || !IsFinite(verticalFovDegrees)) return 1f;
            float clampedAspect = cameraAspect < 1.15f ? 1.15f : (cameraAspect > 2.65f ? 2.65f : cameraAspect);
            float clampedFov = verticalFovDegrees < 32f ? 32f : (verticalFovDegrees > 78f ? 78f : verticalFovDegrees);
            float aspectRatio = clampedAspect / ReferenceViewportAspect;
            float fovRatio = clampedFov / ReferenceVerticalFovDegrees;
            float scale = (float)Math.Pow(aspectRatio, 0.22) * (float)Math.Pow(fovRatio, 0.35);
            if (!IsFinite(scale)) return 1f;
            if (scale < 0.86f) return 0.86f;
            if (scale > 1.18f) return 1.18f;
            return scale;
        }

        public static float ComputeResponsiveHorizonOffsetY(float cameraY, float worldBaseY, float parallaxFactor)
        {
            if (!IsFinite(cameraY) || !IsFinite(worldBaseY) || !IsFinite(parallaxFactor)) return 0f;
            float p = parallaxFactor < 0f ? 0f : (parallaxFactor > 1f ? 1f : parallaxFactor);
            float offset = (cameraY - worldBaseY) * p * 0.22f;
            if (float.IsNaN(offset)) return 0f;
            if (offset < -12f) return -12f;
            if (offset > 28f) return 28f;
            return offset;
        }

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
                case EndlessHorizonBiome.Phase7_FendaDestrocosRiftHorizon:
                    return BuildPhase7FendaDestrocos();
                case EndlessHorizonBiome.Phase8_EclipsePerpetuoTwinSunHorizon:
                    return BuildPhase8EclipsePerpetuo();
                case EndlessHorizonBiome.Phase9_MarDeNevoaIonicHorizon:
                    return BuildPhase9MarDeNevoa();
                case EndlessHorizonBiome.Phase10_CoracaoAnuFracturedHorizon:
                    return BuildPhase10CoracaoAnu();
                case EndlessHorizonBiome.Epilogue_PortoLivreGoldenHorizon:
                    return BuildEpiloguePortoLivre();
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
                ? 0.0000025f
                : 0.0000045f;
            return baseY - 0.12f - curvature * d * d;
        }

        // ------------------------------------------------------------------ Perfis dos 12 biomas (2000m x 2000m+)
        private static VistaBiomeSpec BuildPhase1KharDun() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase1_KharDunSteppe,
            ExpanseStyle = VistaExpanseStyle.DrySteppePlain,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5600f,
            ExpanseBaseYOffsetMeters = -0.35f,
            ExpanseColor = new VistaRgba(0.28f, 0.22f, 0.18f),
            SkyZenith = new VistaRgba(0.15f, 0.30f, 0.56f),
            SkyHorizonCool = new VistaRgba(0.68f, 0.74f, 0.84f),
            SkyHorizonWarm = new VistaRgba(1.18f, 0.90f, 0.66f),
            SkyBelow = new VistaRgba(0.52f, 0.50f, 0.52f),
            CloudLit = new VistaRgba(1.26f, 1.14f, 0.98f),
            CloudShadow = new VistaRgba(0.50f, 0.50f, 0.62f),
            MoonTint = new VistaRgba(0.86f, 0.84f, 0.96f),
            EmberAccent = new VistaRgba(2.20f, 0.72f, 0.19f),
            SkyFillColor = new VistaRgba(0.58f, 0.70f, 1.0f),
            SkyFillIntensity = 0.24f,
            CloudCover = 0.42f,
            SkyExposure = 1.02f,
            LandmarkAngleRad = 0.62f,
            Layers = new[]
            {
                new VistaLayerProfile("KD_Vista_1_Foothills", VistaSilhouetteStyle.RollingHills, 1520f, 24f, 104f, 1.6f, new VistaRgba(0.22f, 0.16f, 0.14f), 0.22f, 0.36f, 320, 1.3f),
                new VistaLayerProfile("KD_Vista_2_Mesas", VistaSilhouetteStyle.MesaPlateaus, 2360f, 44f, 256f, 0.60f, new VistaRgba(0.28f, 0.19f, 0.17f), 0.42f, 0.52f, 420, 7.9f),
                new VistaLayerProfile("KD_Vista_3_Peaks", VistaSilhouetteStyle.AlpinePeaks, 3480f, 136f, 520f, 0.95f, new VistaRgba(0.27f, 0.24f, 0.29f), 0.56f, 0.68f, 520, 3.1f),
                new VistaLayerProfile("KD_Vista_4_VolcanoRidge", VistaSilhouetteStyle.VolcanicCaldera, 4680f, 236f, 770f, 1.15f, new VistaRgba(0.32f, 0.34f, 0.44f), 0.72f, 0.82f, 560, 5.5f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(1920f, 136f, 0.46f, 0.011f),
                new VistaMistBandSpec(2900f, 230f, 0.40f, 0.016f),
                new VistaMistBandSpec(4120f, 336f, 0.34f, 0.020f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(980f, 2440f, 1.2f, 0.26f, 0.012f, new VistaRgba(0.74f, 0.78f, 0.86f), new VistaRgba(1.12f, 0.88f, 0.68f)),
            CloudVeil = new VistaCloudVeilSpec(5240f, -58f, 1080f, 0.44f, 0.004f, 3f, new VistaRgba(0.76f, 0.80f, 0.90f), new VistaRgba(1.18f, 0.94f, 0.74f)),
        };

        private static VistaBiomeSpec BuildPhase2VaelMora() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase2_VaelMoraEmeraldValley,
            ExpanseStyle = VistaExpanseStyle.ShimmeringLakeValley,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5720f,
            ExpanseBaseYOffsetMeters = -1.15f, // Continua o espelho d'agua turquesa-esmeralda alem das margens
            ExpanseColor = new VistaRgba(0.20f, 0.36f, 0.38f),
            SkyZenith = new VistaRgba(0.18f, 0.25f, 0.48f),
            SkyHorizonCool = new VistaRgba(0.56f, 0.68f, 0.78f),
            SkyHorizonWarm = new VistaRgba(1.06f, 0.86f, 0.92f),
            SkyBelow = new VistaRgba(0.32f, 0.44f, 0.48f),
            CloudLit = new VistaRgba(1.18f, 1.06f, 1.14f),
            CloudShadow = new VistaRgba(0.40f, 0.46f, 0.60f),
            MoonTint = new VistaRgba(0.78f, 0.94f, 0.98f),
            EmberAccent = new VistaRgba(0.45f, 1.95f, 1.65f),
            SkyFillColor = new VistaRgba(0.62f, 0.82f, 0.88f),
            SkyFillIntensity = 0.28f,
            CloudCover = 0.50f,
            SkyExposure = 1.04f,
            LandmarkAngleRad = 1.15f,
            Layers = new[]
            {
                new VistaLayerProfile("VM_Vista_1_MossBluffs", VistaSilhouetteStyle.RollingHills, 1600f, 40f, 136f, 1.55f, new VistaRgba(0.16f, 0.26f, 0.24f), 0.24f, 0.36f, 320, 2.1f),
                new VistaLayerProfile("VM_Vista_2_EmeraldRidge", VistaSilhouetteStyle.GiantCanopyRidges, 2480f, 68f, 300f, 1.15f, new VistaRgba(0.18f, 0.30f, 0.32f), 0.44f, 0.52f, 400, 6.4f),
                new VistaLayerProfile("VM_Vista_3_GlassPeaks", VistaSilhouetteStyle.AlpinePeaks, 3640f, 164f, 580f, 0.90f, new VistaRgba(0.24f, 0.32f, 0.42f), 0.60f, 0.68f, 480, 9.2f),
                new VistaLayerProfile("VM_Vista_4_DistantSanctuaryRange", VistaSilhouetteStyle.CrystalSpires, 4840f, 260f, 840f, 1.05f, new VistaRgba(0.34f, 0.38f, 0.52f), 0.76f, 0.82f, 520, 4.7f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(2020f, 152f, 0.50f, 0.010f),
                new VistaMistBandSpec(3040f, 248f, 0.44f, 0.015f),
                new VistaMistBandSpec(4320f, 364f, 0.38f, 0.020f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(1000f, 2680f, 0.75f, 0.32f, 0.014f, new VistaRgba(0.62f, 0.78f, 0.84f), new VistaRgba(0.98f, 0.84f, 0.94f)),
            CloudVeil = new VistaCloudVeilSpec(5440f, -68f, 1200f, 0.52f, 0.005f, 3f, new VistaRgba(0.72f, 0.82f, 0.94f), new VistaRgba(1.12f, 0.94f, 1.02f)),
        };

        private static VistaBiomeSpec BuildPhase3FerrumIX() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon,
            ExpanseStyle = VistaExpanseStyle.MoltenAshSea,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5680f,
            ExpanseBaseYOffsetMeters = -3.6f,
            ExpanseColor = new VistaRgba(0.22f, 0.13f, 0.10f),
            SkyZenith = new VistaRgba(0.14f, 0.12f, 0.19f),
            SkyHorizonCool = new VistaRgba(0.48f, 0.32f, 0.26f),
            SkyHorizonWarm = new VistaRgba(1.28f, 0.68f, 0.32f),
            SkyBelow = new VistaRgba(0.32f, 0.16f, 0.10f),
            CloudLit = new VistaRgba(1.24f, 0.76f, 0.46f),
            CloudShadow = new VistaRgba(0.28f, 0.18f, 0.20f),
            MoonTint = new VistaRgba(0.96f, 0.74f, 0.58f),
            EmberAccent = new VistaRgba(2.20f, 0.71f, 0.15f),
            SkyFillColor = new VistaRgba(0.96f, 0.56f, 0.34f),
            SkyFillIntensity = 0.24f,
            CloudCover = 0.52f,
            SkyExposure = 1.00f,
            LandmarkAngleRad = 0.82f,
            Layers = new[]
            {
                new VistaLayerProfile("FX_Vista_1_SlagRidges", VistaSilhouetteStyle.MesaPlateaus, 1560f, 44f, 164f, 0.85f, new VistaRgba(0.18f, 0.12f, 0.11f), 0.22f, 0.36f, 320, 3.3f),
                new VistaLayerProfile("FX_Vista_2_FoundryTowers", VistaSilhouetteStyle.MegaSpireArray, 2400f, 80f, 356f, 0.45f, new VistaRgba(0.22f, 0.14f, 0.13f), 0.42f, 0.52f, 420, 8.7f),
                new VistaLayerProfile("FX_Vista_3_CalderaCrags", VistaSilhouetteStyle.AlpinePeaks, 3560f, 160f, 610f, 0.90f, new VistaRgba(0.28f, 0.18f, 0.18f), 0.58f, 0.68f, 480, 1.9f),
                new VistaLayerProfile("FX_Vista_4_SuperVolcanoes", VistaSilhouetteStyle.VolcanicCaldera, 4760f, 264f, 880f, 1.10f, new VistaRgba(0.34f, 0.22f, 0.22f), 0.74f, 0.82f, 520, 6.2f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(1960f, 148f, 0.48f, 0.012f),
                new VistaMistBandSpec(2960f, 252f, 0.42f, 0.017f),
                new VistaMistBandSpec(4220f, 376f, 0.36f, 0.022f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(980f, 2600f, -1.8f, 0.32f, 0.016f, new VistaRgba(0.46f, 0.28f, 0.22f), new VistaRgba(1.18f, 0.58f, 0.26f)),
            CloudVeil = new VistaCloudVeilSpec(5320f, -62f, 1160f, 0.48f, 0.005f, 3f, new VistaRgba(0.56f, 0.36f, 0.30f), new VistaRgba(1.22f, 0.74f, 0.42f)),
        };

        private static VistaBiomeSpec BuildPhase4NoZero() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase4_NoZeroChronoHorizon,
            ExpanseStyle = VistaExpanseStyle.ChronoCloudAbyss,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5720f,
            ExpanseBaseYOffsetMeters = -8.0f,
            ExpanseColor = new VistaRgba(0.08f, 0.07f, 0.18f),
            SkyZenith = new VistaRgba(0.05f, 0.05f, 0.16f),
            SkyHorizonCool = new VistaRgba(0.24f, 0.28f, 0.56f),
            SkyHorizonWarm = new VistaRgba(0.68f, 0.42f, 0.96f),
            SkyBelow = new VistaRgba(0.08f, 0.09f, 0.22f),
            CloudLit = new VistaRgba(0.76f, 0.66f, 1.18f),
            CloudShadow = new VistaRgba(0.16f, 0.14f, 0.34f),
            MoonTint = new VistaRgba(0.56f, 0.90f, 1.00f),
            EmberAccent = new VistaRgba(0.28f, 1.73f, 2.20f),
            SkyFillColor = new VistaRgba(0.52f, 0.68f, 1.00f),
            SkyFillIntensity = 0.26f,
            CloudCover = 0.46f,
            SkyExposure = 0.96f,
            LandmarkAngleRad = 1.57f,
            Layers = new[]
            {
                new VistaLayerProfile("NZ_Vista_1_DataPylons", VistaSilhouetteStyle.MegaSpireArray, 1580f, 56f, 236f, 0.30f, new VistaRgba(0.10f, 0.10f, 0.22f), 0.24f, 0.37f, 320, 4.1f),
                new VistaLayerProfile("NZ_Vista_2_ChronoArches", VistaSilhouetteStyle.MesaPlateaus, 2500f, 104f, 410f, 0.45f, new VistaRgba(0.14f, 0.14f, 0.30f), 0.44f, 0.53f, 400, 9.5f),
                new VistaLayerProfile("NZ_Vista_3_ObsidianCitadel", VistaSilhouetteStyle.MegaSpireArray, 3680f, 176f, 660f, 0.38f, new VistaRgba(0.18f, 0.19f, 0.38f), 0.60f, 0.69f, 480, 2.7f),
                new VistaLayerProfile("NZ_Vista_4_LoopHorizon", VistaSilhouetteStyle.CrystalSpires, 4860f, 264f, 890f, 0.85f, new VistaRgba(0.24f, 0.26f, 0.50f), 0.76f, 0.83f, 520, 7.2f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(2020f, 164f, 0.44f, 0.012f),
                new VistaMistBandSpec(3080f, 276f, 0.40f, 0.018f),
                new VistaMistBandSpec(4360f, 396f, 0.34f, 0.022f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(980f, 2680f, -3.5f, 0.34f, 0.018f, new VistaRgba(0.26f, 0.44f, 0.72f), new VistaRgba(0.76f, 0.44f, 1.00f)),
            CloudVeil = new VistaCloudVeilSpec(5480f, -80f, 1240f, 0.52f, 0.006f, 3f, new VistaRgba(0.42f, 0.48f, 0.82f), new VistaRgba(0.84f, 0.58f, 1.12f)),
        };

        private static VistaBiomeSpec BuildPhase5Miragem() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase5_MiragemMirrorHorizon,
            ExpanseStyle = VistaExpanseStyle.MirrorGlassDesert,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5700f,
            ExpanseBaseYOffsetMeters = -2.2f,
            ExpanseColor = new VistaRgba(0.32f, 0.54f, 0.60f),
            SkyZenith = new VistaRgba(0.14f, 0.34f, 0.50f),
            SkyHorizonCool = new VistaRgba(0.48f, 0.78f, 0.84f),
            SkyHorizonWarm = new VistaRgba(1.16f, 0.92f, 0.72f),
            SkyBelow = new VistaRgba(0.34f, 0.56f, 0.64f),
            CloudLit = new VistaRgba(1.22f, 1.12f, 1.02f),
            CloudShadow = new VistaRgba(0.38f, 0.56f, 0.68f),
            MoonTint = new VistaRgba(0.74f, 0.98f, 1.00f),
            EmberAccent = new VistaRgba(0.49f, 2.20f, 2.10f),
            SkyFillColor = new VistaRgba(0.56f, 0.88f, 0.92f),
            SkyFillIntensity = 0.28f,
            CloudCover = 0.44f,
            SkyExposure = 1.05f,
            LandmarkAngleRad = 2.10f,
            Layers = new[]
            {
                new VistaLayerProfile("MV_Vista_1_GlassDunes", VistaSilhouetteStyle.RollingHills, 1560f, 32f, 120f, 1.70f, new VistaRgba(0.38f, 0.46f, 0.48f), 0.24f, 0.36f, 320, 5.2f),
                new VistaLayerProfile("MV_Vista_2_QuartzNeedles", VistaSilhouetteStyle.CrystalSpires, 2440f, 68f, 320f, 0.65f, new VistaRgba(0.32f, 0.52f, 0.58f), 0.44f, 0.52f, 420, 1.8f),
                new VistaLayerProfile("MV_Vista_3_MirageCitadels", VistaSilhouetteStyle.MesaPlateaus, 3600f, 140f, 550f, 0.60f, new VistaRgba(0.40f, 0.54f, 0.62f), 0.60f, 0.68f, 480, 8.3f),
                new VistaLayerProfile("MV_Vista_4_PrismRange", VistaSilhouetteStyle.AlpinePeaks, 4780f, 236f, 810f, 0.95f, new VistaRgba(0.46f, 0.60f, 0.72f), 0.76f, 0.82f, 520, 3.6f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(1980f, 144f, 0.46f, 0.011f),
                new VistaMistBandSpec(3000f, 244f, 0.40f, 0.015f),
                new VistaMistBandSpec(4280f, 356f, 0.34f, 0.019f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(980f, 2640f, -0.5f, 0.30f, 0.014f, new VistaRgba(0.56f, 0.84f, 0.88f), new VistaRgba(1.14f, 0.94f, 0.76f)),
            CloudVeil = new VistaCloudVeilSpec(5400f, -66f, 1180f, 0.48f, 0.005f, 3f, new VistaRgba(0.62f, 0.86f, 0.92f), new VistaRgba(1.18f, 0.98f, 0.82f)),
        };

        private static VistaBiomeSpec BuildPhase6SelvaVyr() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase6_SelvaVyrCanopyHorizon,
            ExpanseStyle = VistaExpanseStyle.MistyRainforestBasin,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5680f,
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
                new VistaLayerProfile("SV_Vista_1_JungleCanopy", VistaSilhouetteStyle.GiantCanopyRidges, 1540f, 48f, 184f, 1.25f, new VistaRgba(0.11f, 0.24f, 0.19f), 0.24f, 0.36f, 320, 2.4f),
                new VistaLayerProfile("SV_Vista_2_MotherTrees", VistaSilhouetteStyle.GiantCanopyRidges, 2420f, 96f, 368f, 1.05f, new VistaRgba(0.13f, 0.29f, 0.26f), 0.44f, 0.52f, 400, 7.6f),
                new VistaLayerProfile("SV_Vista_3_MistKarsts", VistaSilhouetteStyle.AlpinePeaks, 3580f, 168f, 620f, 0.85f, new VistaRgba(0.18f, 0.34f, 0.35f), 0.60f, 0.68f, 480, 4.3f),
                new VistaLayerProfile("SV_Vista_4_ElderCanopy", VistaSilhouetteStyle.GiantCanopyRidges, 4760f, 256f, 840f, 1.00f, new VistaRgba(0.24f, 0.40f, 0.44f), 0.76f, 0.82f, 520, 9.1f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(1960f, 156f, 0.52f, 0.011f),
                new VistaMistBandSpec(2980f, 260f, 0.44f, 0.016f),
                new VistaMistBandSpec(4240f, 380f, 0.38f, 0.020f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(980f, 2600f, -0.6f, 0.34f, 0.015f, new VistaRgba(0.32f, 0.66f, 0.58f), new VistaRgba(0.92f, 0.84f, 0.54f)),
            CloudVeil = new VistaCloudVeilSpec(5360f, -68f, 1200f, 0.50f, 0.005f, 3f, new VistaRgba(0.42f, 0.72f, 0.68f), new VistaRgba(0.96f, 0.90f, 0.68f)),
        };

        private static VistaBiomeSpec BuildDreamWorldAstral() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.DreamWorld_AstralHorizon,
            ExpanseStyle = VistaExpanseStyle.AstralMistSea,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5600f,
            ExpanseBaseYOffsetMeters = -3.0f,
            ExpanseColor = new VistaRgba(0.20f, 0.24f, 0.38f),
            SkyZenith = new VistaRgba(0.14f, 0.20f, 0.42f),
            SkyHorizonCool = new VistaRgba(0.56f, 0.66f, 0.86f),
            SkyHorizonWarm = new VistaRgba(1.12f, 0.90f, 0.82f),
            SkyBelow = new VistaRgba(0.34f, 0.40f, 0.58f),
            CloudLit = new VistaRgba(1.22f, 1.10f, 1.16f),
            CloudShadow = new VistaRgba(0.36f, 0.40f, 0.60f),
            MoonTint = new VistaRgba(0.84f, 0.90f, 1.00f),
            EmberAccent = new VistaRgba(0.83f, 1.42f, 2.20f),
            SkyFillColor = new VistaRgba(0.66f, 0.78f, 1.00f),
            SkyFillIntensity = 0.28f,
            CloudCover = 0.55f,
            SkyExposure = 1.04f,
            LandmarkAngleRad = 0.95f,
            Layers = new[]
            {
                new VistaLayerProfile("DW_Vista_1_CloudRidges", VistaSilhouetteStyle.RollingHills, 1520f, 36f, 140f, 1.50f, new VistaRgba(0.22f, 0.26f, 0.40f), 0.30f, 0.38f, 320, 1.7f),
                new VistaLayerProfile("DW_Vista_2_AstralSpire", VistaSilhouetteStyle.CrystalSpires, 2380f, 80f, 330f, 0.90f, new VistaRgba(0.28f, 0.32f, 0.48f), 0.48f, 0.54f, 400, 5.9f),
                new VistaLayerProfile("DW_Vista_3_DreamPeaks", VistaSilhouetteStyle.AlpinePeaks, 3520f, 160f, 584f, 0.95f, new VistaRgba(0.34f, 0.38f, 0.56f), 0.64f, 0.70f, 480, 8.4f),
                new VistaLayerProfile("DW_Vista_4_CelestialHorizon", VistaSilhouetteStyle.AlpinePeaks, 4700f, 248f, 830f, 1.10f, new VistaRgba(0.42f, 0.46f, 0.64f), 0.78f, 0.84f, 520, 3.2f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(1940f, 152f, 0.50f, 0.011f),
                new VistaMistBandSpec(2930f, 256f, 0.44f, 0.016f),
                new VistaMistBandSpec(4180f, 376f, 0.38f, 0.021f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(980f, 2520f, -0.4f, 0.36f, 0.015f, new VistaRgba(0.68f, 0.76f, 0.94f), new VistaRgba(1.14f, 0.90f, 0.86f)),
            CloudVeil = new VistaCloudVeilSpec(5240f, -76f, 1220f, 0.56f, 0.005f, 3f, new VistaRgba(0.76f, 0.82f, 0.98f), new VistaRgba(1.18f, 0.96f, 0.90f)),
        };

        private static VistaBiomeSpec BuildPhase7FendaDestrocos() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase7_FendaDestrocosRiftHorizon,
            ExpanseStyle = VistaExpanseStyle.ChronoCloudAbyss,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5760f,
            ExpanseBaseYOffsetMeters = -9.5f,
            ExpanseColor = new VistaRgba(0.05f, 0.09f, 0.17f),
            SkyZenith = new VistaRgba(0.04f, 0.07f, 0.16f),
            SkyHorizonCool = new VistaRgba(0.20f, 0.36f, 0.56f),
            SkyHorizonWarm = new VistaRgba(0.58f, 0.78f, 1.04f),
            SkyBelow = new VistaRgba(0.07f, 0.10f, 0.18f),
            CloudLit = new VistaRgba(0.72f, 0.88f, 1.12f),
            CloudShadow = new VistaRgba(0.10f, 0.18f, 0.32f),
            MoonTint = new VistaRgba(0.74f, 0.90f, 1.00f),
            EmberAccent = new VistaRgba(0.30f, 1.57f, 2.20f),
            SkyFillColor = new VistaRgba(0.52f, 0.74f, 1.00f),
            SkyFillIntensity = 0.24f,
            CloudCover = 0.48f,
            SkyExposure = 0.98f,
            LandmarkAngleRad = 0.48f,
            Layers = new[]
            {
                new VistaLayerProfile("FD_Vista_1_HullDebris", VistaSilhouetteStyle.MegaSpireArray, 1580f, 52f, 228f, 0.42f, new VistaRgba(0.11f, 0.16f, 0.26f), 0.24f, 0.37f, 320, 2.9f),
                new VistaLayerProfile("FD_Vista_2_BrokenPylons", VistaSilhouetteStyle.MesaPlateaus, 2480f, 96f, 396f, 0.55f, new VistaRgba(0.15f, 0.22f, 0.34f), 0.44f, 0.53f, 400, 6.7f),
                new VistaLayerProfile("FD_Vista_3_RiftCrags", VistaSilhouetteStyle.CrystalSpires, 3680f, 172f, 650f, 0.78f, new VistaRgba(0.20f, 0.30f, 0.46f), 0.60f, 0.69f, 480, 1.4f),
                new VistaLayerProfile("FD_Vista_4_ShatteredArmada", VistaSilhouetteStyle.MegaSpireArray, 4860f, 268f, 890f, 0.50f, new VistaRgba(0.26f, 0.38f, 0.58f), 0.76f, 0.83f, 520, 8.8f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(2020f, 160f, 0.46f, 0.011f),
                new VistaMistBandSpec(3070f, 268f, 0.40f, 0.016f),
                new VistaMistBandSpec(4360f, 388f, 0.34f, 0.021f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(980f, 2680f, -4.0f, 0.32f, 0.015f, new VistaRgba(0.18f, 0.34f, 0.54f), new VistaRgba(0.58f, 0.80f, 1.04f)),
            CloudVeil = new VistaCloudVeilSpec(5480f, -76f, 1220f, 0.48f, 0.005f, 3f, new VistaRgba(0.28f, 0.44f, 0.68f), new VistaRgba(0.74f, 0.90f, 1.12f)),
        };

        private static VistaBiomeSpec BuildPhase8EclipsePerpetuo() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase8_EclipsePerpetuoTwinSunHorizon,
            ExpanseStyle = VistaExpanseStyle.AstralMistSea,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5800f,
            ExpanseBaseYOffsetMeters = -4.2f,
            ExpanseColor = new VistaRgba(0.14f, 0.12f, 0.22f),
            SkyZenith = new VistaRgba(0.09f, 0.06f, 0.18f),
            SkyHorizonCool = new VistaRgba(0.42f, 0.28f, 0.64f),
            SkyHorizonWarm = new VistaRgba(1.26f, 0.90f, 0.44f),
            SkyBelow = new VistaRgba(0.14f, 0.10f, 0.20f),
            CloudLit = new VistaRgba(1.22f, 0.92f, 0.64f),
            CloudShadow = new VistaRgba(0.22f, 0.14f, 0.34f),
            MoonTint = new VistaRgba(0.88f, 0.72f, 1.00f),
            EmberAccent = new VistaRgba(2.20f, 1.16f, 0.29f),
            SkyFillColor = new VistaRgba(0.74f, 0.58f, 0.92f),
            SkyFillIntensity = 0.26f,
            CloudCover = 0.48f,
            SkyExposure = 1.02f,
            LandmarkAngleRad = 1.28f,
            Layers = new[]
            {
                new VistaLayerProfile("EP_Vista_1_UmbralMonoliths", VistaSilhouetteStyle.MesaPlateaus, 1600f, 48f, 192f, 0.62f, new VistaRgba(0.16f, 0.13f, 0.24f), 0.24f, 0.37f, 320, 3.7f),
                new VistaLayerProfile("EP_Vista_2_TwinSunRidges", VistaSilhouetteStyle.AlpinePeaks, 2520f, 96f, 384f, 0.92f, new VistaRgba(0.26f, 0.20f, 0.36f), 0.44f, 0.53f, 420, 7.1f),
                new VistaLayerProfile("EP_Vista_3_PenumbraSpires", VistaSilhouetteStyle.CrystalSpires, 3720f, 176f, 660f, 0.85f, new VistaRgba(0.38f, 0.28f, 0.48f), 0.60f, 0.69f, 480, 2.3f),
                new VistaLayerProfile("EP_Vista_4_CoronaCitadels", VistaSilhouetteStyle.MegaSpireArray, 4900f, 272f, 900f, 0.48f, new VistaRgba(0.48f, 0.38f, 0.56f), 0.76f, 0.83f, 520, 9.4f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(2040f, 156f, 0.48f, 0.011f),
                new VistaMistBandSpec(3100f, 264f, 0.42f, 0.016f),
                new VistaMistBandSpec(4400f, 384f, 0.36f, 0.021f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(990f, 2700f, -1.6f, 0.34f, 0.014f, new VistaRgba(0.42f, 0.26f, 0.64f), new VistaRgba(1.18f, 0.86f, 0.44f)),
            CloudVeil = new VistaCloudVeilSpec(5520f, -74f, 1220f, 0.52f, 0.005f, 3f, new VistaRgba(0.48f, 0.32f, 0.68f), new VistaRgba(1.26f, 0.94f, 0.54f)),
        };

        private static VistaBiomeSpec BuildPhase9MarDeNevoa() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase9_MarDeNevoaIonicHorizon,
            ExpanseStyle = VistaExpanseStyle.ShimmeringLakeValley,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5760f,
            ExpanseBaseYOffsetMeters = -2.4f,
            ExpanseColor = new VistaRgba(0.08f, 0.18f, 0.26f),
            SkyZenith = new VistaRgba(0.06f, 0.14f, 0.22f),
            SkyHorizonCool = new VistaRgba(0.24f, 0.52f, 0.62f),
            SkyHorizonWarm = new VistaRgba(0.76f, 0.92f, 1.04f),
            SkyBelow = new VistaRgba(0.10f, 0.22f, 0.30f),
            CloudLit = new VistaRgba(0.84f, 1.04f, 1.12f),
            CloudShadow = new VistaRgba(0.14f, 0.28f, 0.38f),
            MoonTint = new VistaRgba(0.66f, 0.96f, 1.00f),
            EmberAccent = new VistaRgba(0.36f, 2.11f, 2.20f),
            SkyFillColor = new VistaRgba(0.42f, 0.78f, 0.88f),
            SkyFillIntensity = 0.26f,
            CloudCover = 0.58f,
            SkyExposure = 0.98f,
            LandmarkAngleRad = 1.88f,
            Layers = new[]
            {
                new VistaLayerProfile("MN_Vista_1_ReefStacks", VistaSilhouetteStyle.RollingHills, 1560f, 36f, 132f, 1.45f, new VistaRgba(0.10f, 0.22f, 0.28f), 0.26f, 0.36f, 320, 4.6f),
                new VistaLayerProfile("MN_Vista_2_FogKarsts", VistaSilhouetteStyle.AlpinePeaks, 2460f, 88f, 356f, 0.95f, new VistaRgba(0.14f, 0.30f, 0.38f), 0.46f, 0.52f, 420, 8.1f),
                new VistaLayerProfile("MN_Vista_3_WreckBeacons", VistaSilhouetteStyle.MegaSpireArray, 3640f, 164f, 610f, 0.44f, new VistaRgba(0.18f, 0.38f, 0.46f), 0.62f, 0.68f, 480, 1.6f),
                new VistaLayerProfile("MN_Vista_4_StormWallPeaks", VistaSilhouetteStyle.AlpinePeaks, 4840f, 256f, 860f, 1.05f, new VistaRgba(0.24f, 0.46f, 0.56f), 0.78f, 0.82f, 520, 6.9f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(2000f, 168f, 0.54f, 0.013f),
                new VistaMistBandSpec(3040f, 276f, 0.46f, 0.018f),
                new VistaMistBandSpec(4320f, 400f, 0.40f, 0.024f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(980f, 2680f, -0.4f, 0.38f, 0.018f, new VistaRgba(0.18f, 0.44f, 0.56f), new VistaRgba(0.68f, 0.92f, 1.00f)),
            CloudVeil = new VistaCloudVeilSpec(5480f, -74f, 1260f, 0.56f, 0.006f, 3f, new VistaRgba(0.24f, 0.50f, 0.62f), new VistaRgba(0.84f, 0.98f, 1.08f)),
        };

        private static VistaBiomeSpec BuildPhase10CoracaoAnu() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Phase10_CoracaoAnuFracturedHorizon,
            ExpanseStyle = VistaExpanseStyle.ChronoCloudAbyss,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5800f,
            ExpanseBaseYOffsetMeters = -7.5f,
            ExpanseColor = new VistaRgba(0.16f, 0.12f, 0.24f),
            SkyZenith = new VistaRgba(0.10f, 0.06f, 0.18f),
            SkyHorizonCool = new VistaRgba(0.46f, 0.30f, 0.66f),
            SkyHorizonWarm = new VistaRgba(1.22f, 0.92f, 0.46f),
            SkyBelow = new VistaRgba(0.18f, 0.12f, 0.24f),
            CloudLit = new VistaRgba(1.18f, 0.96f, 0.72f),
            CloudShadow = new VistaRgba(0.26f, 0.16f, 0.38f),
            MoonTint = new VistaRgba(0.96f, 0.84f, 1.00f),
            EmberAccent = new VistaRgba(2.20f, 1.34f, 0.34f),
            SkyFillColor = new VistaRgba(0.76f, 0.62f, 0.94f),
            SkyFillIntensity = 0.28f,
            CloudCover = 0.52f,
            SkyExposure = 1.04f,
            LandmarkAngleRad = 1.57f,
            Layers = new[]
            {
                new VistaLayerProfile("CA_Vista_1_FracturedShards", VistaSilhouetteStyle.CrystalSpires, 1600f, 52f, 224f, 0.82f, new VistaRgba(0.20f, 0.14f, 0.30f), 0.24f, 0.37f, 320, 5.4f),
                new VistaLayerProfile("CA_Vista_2_LivingMonoliths", VistaSilhouetteStyle.MegaSpireArray, 2520f, 100f, 416f, 0.42f, new VistaRgba(0.28f, 0.20f, 0.40f), 0.44f, 0.53f, 420, 2.8f),
                new VistaLayerProfile("CA_Vista_3_CosmicRidges", VistaSilhouetteStyle.AlpinePeaks, 3720f, 184f, 680f, 0.92f, new VistaRgba(0.38f, 0.28f, 0.50f), 0.60f, 0.69f, 480, 7.5f),
                new VistaLayerProfile("CA_Vista_4_SanctumCrown", VistaSilhouetteStyle.CrystalSpires, 4900f, 276f, 910f, 0.95f, new VistaRgba(0.50f, 0.40f, 0.58f), 0.76f, 0.83f, 520, 3.9f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(2040f, 164f, 0.48f, 0.012f),
                new VistaMistBandSpec(3100f, 272f, 0.42f, 0.017f),
                new VistaMistBandSpec(4400f, 396f, 0.36f, 0.022f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(990f, 2700f, -2.5f, 0.35f, 0.015f, new VistaRgba(0.46f, 0.28f, 0.66f), new VistaRgba(1.18f, 0.90f, 0.48f)),
            CloudVeil = new VistaCloudVeilSpec(5520f, -76f, 1240f, 0.52f, 0.005f, 3f, new VistaRgba(0.52f, 0.36f, 0.72f), new VistaRgba(1.24f, 0.96f, 0.58f)),
        };

        private static VistaBiomeSpec BuildEpiloguePortoLivre() => new VistaBiomeSpec
        {
            Biome = EndlessHorizonBiome.Epilogue_PortoLivreGoldenHorizon,
            ExpanseStyle = VistaExpanseStyle.ShimmeringLakeValley,
            ExpanseInnerRadiusMeters = 1040f,
            ExpanseOuterRadiusMeters = 5800f,
            ExpanseBaseYOffsetMeters = -2.2f,
            ExpanseColor = new VistaRgba(0.32f, 0.30f, 0.38f),
            SkyZenith = new VistaRgba(0.18f, 0.24f, 0.48f),
            SkyHorizonCool = new VistaRgba(0.76f, 0.56f, 0.52f),
            SkyHorizonWarm = new VistaRgba(1.24f, 0.78f, 0.44f),
            SkyBelow = new VistaRgba(0.44f, 0.32f, 0.34f),
            CloudLit = new VistaRgba(1.26f, 0.90f, 0.62f),
            CloudShadow = new VistaRgba(0.42f, 0.34f, 0.46f),
            MoonTint = new VistaRgba(1.00f, 0.86f, 0.66f),
            EmberAccent = new VistaRgba(2.20f, 1.38f, 0.56f),
            SkyFillColor = new VistaRgba(0.96f, 0.72f, 0.56f),
            SkyFillIntensity = 0.30f,
            CloudCover = 0.42f,
            SkyExposure = 1.04f,
            LandmarkAngleRad = 0.74f,
            Layers = new[]
            {
                new VistaLayerProfile("PL_Vista_1_CoastalHeadlands", VistaSilhouetteStyle.RollingHills, 1580f, 32f, 128f, 1.50f, new VistaRgba(0.24f, 0.24f, 0.22f), 0.22f, 0.36f, 320, 1.9f),
                new VistaLayerProfile("PL_Vista_2_EmeraldTerraces", VistaSilhouetteStyle.GiantCanopyRidges, 2480f, 72f, 296f, 1.10f, new VistaRgba(0.30f, 0.28f, 0.30f), 0.42f, 0.52f, 400, 5.8f),
                new VistaLayerProfile("PL_Vista_3_HarborMesas", VistaSilhouetteStyle.MesaPlateaus, 3660f, 140f, 530f, 0.68f, new VistaRgba(0.44f, 0.34f, 0.36f), 0.58f, 0.68f, 480, 9.0f),
                new VistaLayerProfile("PL_Vista_4_DawnPeaks", VistaSilhouetteStyle.AlpinePeaks, 4860f, 236f, 800f, 0.98f, new VistaRgba(0.56f, 0.42f, 0.44f), 0.74f, 0.82f, 520, 4.2f),
            },
            MistBands = new[]
            {
                new VistaMistBandSpec(2020f, 144f, 0.42f, 0.010f),
                new VistaMistBandSpec(3060f, 236f, 0.38f, 0.014f),
                new VistaMistBandSpec(4360f, 348f, 0.32f, 0.018f),
            },
            GroundMist = new VistaGroundMistBlanketSpec(990f, 2680f, 0.4f, 0.26f, 0.012f, new VistaRgba(0.78f, 0.58f, 0.50f), new VistaRgba(1.20f, 0.82f, 0.48f)),
            CloudVeil = new VistaCloudVeilSpec(5520f, -62f, 1160f, 0.48f, 0.004f, 3f, new VistaRgba(0.72f, 0.54f, 0.56f), new VistaRgba(1.22f, 0.84f, 0.52f)),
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
