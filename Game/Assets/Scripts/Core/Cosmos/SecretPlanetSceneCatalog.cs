using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Cosmos
{
    public enum SecretPlanetAtmosphereKind
    {
        AetherSanctum = 0,
        VolcanicCaldera = 1,
        DraconicCitadel = 2,
        EtherForge = 3,
        CelestialThrone = 4,
        GlacialSanctum = 5
    }

    public readonly struct SecretPlanetRgb
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float A;

        public SecretPlanetRgb(float r, float g, float b, float a = 1f)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }
    }

    public readonly struct SecretPlanetPropPlacement
    {
        public readonly string PropId;
        public readonly string PrimaryModelPath;
        public readonly string FallbackModelPath;
        public readonly float PosX;
        public readonly float PosZ;
        public readonly float YawDegrees;
        public readonly float TargetHeightMeters;
        public readonly bool SolidCollider;

        public SecretPlanetPropPlacement(
            string propId,
            string primaryModelPath,
            string fallbackModelPath,
            float posX,
            float posZ,
            float yawDegrees,
            float targetHeightMeters,
            bool solidCollider = false)
        {
            PropId = propId ?? "";
            PrimaryModelPath = primaryModelPath ?? "";
            FallbackModelPath = fallbackModelPath ?? "";
            PosX = posX;
            PosZ = posZ;
            YawDegrees = yawDegrees;
            TargetHeightMeters = targetHeightMeters;
            SolidCollider = solidCollider;
        }
    }

    /// <summary>
    /// Especificação canônica pura C# de uma cena dedicada de Planeta Secreto.
    /// Todas as referências de modelos e texturas apontam para caminhos relativos a <c>Game/Assets/Resources/</c>
    /// (sem extensão), verificados em disco por <c>SecretPlanetsDedicatedScenesTests</c>.
    /// </summary>
    public sealed class SecretPlanetSceneSpec
    {
        public string PlanetId = "";
        public string SceneName = "";
        public string SceneAssetPath = "";
        public string LoadingMapId = "";
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public string SubtitlePt = "";
        public string SubtitleEn = "";
        public string LocationLabelPt = "";
        public SecretPlanetAtmosphereKind Atmosphere;
        public PlanetBiome Biome = PlanetBiome.Crystalline;
        public SquadBiomeHazardKind Hazard = SquadBiomeHazardKind.None;
        public int RequiredMinLevel = 1;
        public int PlanetTier = 3;
        public bool SupportsPlanetaryConquestRts;
        public bool UsesSharedAetherExteriorInteriorTextures;
        public EndlessHorizonBiome HorizonBiome;
        public string BgmTrackKey = "DreamWorld";

        // Exterior orbital e regra EXTERIOR = INTERIOR
        public string ExteriorPlanetModelPath = "";
        public string ExteriorPlanetFallbackModelPath = "";
        public string[] SharedTexturePaths = Array.Empty<string>();
        public string ExteriorCavityMaskPath = "";

        // Camadas de terreno AAA (6 albedos + 6 normais + tints + escalas)
        public string[] TerrainLayerAlbedoPaths = Array.Empty<string>();
        public string[] TerrainLayerNormalPaths = Array.Empty<string>();
        public SecretPlanetRgb[] TerrainLayerTints = Array.Empty<SecretPlanetRgb>();
        public float[] TerrainLayerScales = Array.Empty<float>();
        public float[] TerrainLayerSmoothness = Array.Empty<float>();

        // Iluminação, neblina e paleta
        public SecretPlanetRgb FogColor;
        public float FogDensity = 0.0022f;
        public SecretPlanetRgb SkyColor;
        public SecretPlanetRgb AmbientSkyColor;
        public SecretPlanetRgb AmbientEquatorColor;
        public SecretPlanetRgb AmbientGroundColor;
        public SecretPlanetRgb SunColor;
        public float SunIntensity = 1.6f;
        public float SunPitchDeg = 38f;
        public float SunYawDeg = -32f;
        public SecretPlanetRgb AccentColor;
        public SecretPlanetRgb SecondaryAccentColor;
        public SecretPlanetRgb SeaOrLavaColor;
        public float SeaOrLavaLevelY = -4.2f;
        public bool HasSeaOrLavaPlane;

        // Dimensões jogáveis e coordenadas de pontos-chave
        public float WorldHalfExtentMeters = 120f;
        public float SpawnX = 0f;
        public float SpawnZ = -26f;
        public float AltarX = 0f;
        public float AltarZ = 0f;
        public float AltarHeightMeters = 4.2f;
        public float GuardianX = 0f;
        public float GuardianZ = 9.5f;
        public float GuardianHeightMeters = 4.8f;
        public float OrbitalPortalX = 0f;
        public float OrbitalPortalZ = -42f;
        public float OrbitalPortalHeightMeters = 6.8f;
        public float ConquestGateX = 22f;
        public float ConquestGateZ = -8f;
        public float ConquestGateHeightMeters = 7.4f;

        // Altar / Relíquia [F]
        public string AltarModelPath = "";
        public string AltarFallbackModelPath = "";
        public string AltarTitlePt = "";
        public string AltarTitleEn = "";
        public string AltarDescriptionPt = "";
        public string AltarDescriptionEn = "";

        // Guardião Chefe
        public string GuardianModelPath = "";
        public string GuardianFallbackModelPath = "";
        public string GuardianNamePt = "";
        public string GuardianNameEn = "";
        public int GuardianRecommendedLevel = 16;
        public int GuardianMaxHpBase = 520;
        public int GuardianAtkBase = 24;

        // Portais [F]
        public string OrbitalPortalModelPath = "";
        public string OrbitalPortalFallbackModelPath = "";
        public string ConquestGateModelPath = "";
        public string ConquestGateFallbackModelPath = "";

        // Recompensas e desbloqueios
        public string UnlocksArcanaClassId = "";
        public int RewardSovereigns = 1800;
        public int RewardCrystalDust = 120;
        public int RewardMetals = 160;
        public int RewardMinerals = 180;
        public int RewardOrganicMatter = 60;
        public int RewardXp = 900;
        public int RewardJobPoints = 180;
        public string RewardTitlePt = "";
        public string RewardTitleEn = "";

        // Props cênicos reais (todos verificados em disco)
        public IReadOnlyList<SecretPlanetPropPlacement> ScenicProps = Array.Empty<SecretPlanetPropPlacement>();
    }

    /// <summary>
    /// Catálogo puro C# das 6 cenas <c>.unity</c> dedicadas de Planetas Secretos:
    /// <list type="bullet">
    /// <item><c>planet_secret_aether</c> -> <c>Scene_Secret_SantuarioEter</c></item>
    /// <item><c>cosmos_planet_14</c> -> <c>Scene_Secret_OrbeObsidiana</c></item>
    /// <item><c>cosmos_planet_17</c> -> <c>Scene_Secret_NebulaDraconis</c></item>
    /// <item><c>cosmos_planet_18</c> -> <c>Scene_Secret_TalassaGelada</c></item>
    /// <item><c>cosmos_planet_19</c> -> <c>Scene_Secret_ForjaEter</c></item>
    /// <item><c>cosmos_planet_25</c> -> <c>Scene_Secret_TronoEstrelas</c></item>
    /// </list>
    /// Zero dependências de <c>UnityEngine</c>.
    /// </summary>
    public static class SecretPlanetSceneCatalog
    {
        public const int SecretPlanetCount = 6;

        public const string SanctuaryPlanetId = SecretPlanetBiomeRegistry.SecretPlanetId;
        public const string ObsidianOrbPlanetId = "cosmos_planet_14";
        public const string NebulaDraconisPlanetId = "cosmos_planet_17";
        public const string TalassaGeladaPlanetId = "cosmos_planet_18";
        public const string EtherForgePlanetId = "cosmos_planet_19";
        public const string ThroneOfStarsPlanetId = "cosmos_planet_25";

        public const string SanctuarySceneName = "Scene_Secret_SantuarioEter";
        public const string ObsidianOrbSceneName = "Scene_Secret_OrbeObsidiana";
        public const string NebulaDraconisSceneName = "Scene_Secret_NebulaDraconis";
        public const string TalassaGeladaSceneName = "Scene_Secret_TalassaGelada";
        public const string EtherForgeSceneName = "Scene_Secret_ForjaEter";
        public const string ThroneOfStarsSceneName = "Scene_Secret_TronoEstrelas";

        private static readonly SecretPlanetSceneSpec[] AllSpecs = BuildSpecs();
        private static readonly Dictionary<string, SecretPlanetSceneSpec> ByPlanetId = IndexByPlanetId(AllSpecs);
        private static readonly Dictionary<string, SecretPlanetSceneSpec> BySceneName = IndexBySceneName(AllSpecs);

        public static IReadOnlyList<SecretPlanetSceneSpec> GetAll() => AllSpecs;

        public static bool TryGetByPlanetId(string planetId, out SecretPlanetSceneSpec spec)
        {
            spec = null;
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            return ByPlanetId.TryGetValue(planetId.Trim(), out spec);
        }

        public static bool TryGetBySceneName(string sceneName, out SecretPlanetSceneSpec spec)
        {
            spec = null;
            if (string.IsNullOrWhiteSpace(sceneName)) return false;
            string clean = sceneName.Trim();
            if (clean.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                clean = clean.Substring(0, clean.Length - 6);
            int slash = clean.LastIndexOfAny(new[] { '/', '\\' });
            if (slash >= 0) clean = clean.Substring(slash + 1);
            return BySceneName.TryGetValue(clean, out spec);
        }

        public static bool IsSecretPlanetSceneName(string sceneName)
        {
            return TryGetBySceneName(sceneName, out _);
        }

        public static string ResolveSceneNameForPlanetId(string planetId)
        {
            return TryGetByPlanetId(planetId, out var spec) ? spec.SceneName : string.Empty;
        }

        public static float ClampToPlayableBounds(SecretPlanetSceneSpec spec, float coord)
        {
            float half = spec != null ? Math.Max(30f, spec.WorldHalfExtentMeters - 12f) : 108f;
            if (coord < -half) return -half;
            if (coord > half) return half;
            return coord;
        }

        /// <summary>
        /// Amostrador determinístico puro C# de relevo para as 6 cenas secretas.
        /// Mantém platôs nivelados nos pontos de spawn, altar, guardião e portais.
        /// </summary>
        public static float SampleFloorY(SecretPlanetSceneSpec spec, float x, float z)
        {
            if (spec == null) return 0f;

            float r = (float)Math.Sqrt(x * x + z * z);
            float rimStart = Math.Max(92f, spec.WorldHalfExtentMeters - 24f);
            float warp = (float)(Math.Sin(x * 0.037 + z * 0.029) * Math.Cos(x * 0.023 - z * 0.041));
            float baseUndulation;
            switch (spec.Atmosphere)
            {
                case SecretPlanetAtmosphereKind.AetherSanctum:
                    baseUndulation = (float)(Math.Sin(x * 0.055) * Math.Cos(z * 0.055)) * 1.15f + warp * 0.65f;
                    if (r > 52f) baseUndulation += (r - 52f) * 0.085f;
                    if (r > rimStart) baseUndulation -= (r - rimStart) * 0.28f;
                    break;
                case SecretPlanetAtmosphereKind.VolcanicCaldera:
                    baseUndulation = (float)(Math.Sin(x * 0.07 + 0.4) * Math.Cos(z * 0.065)) * 1.55f + warp * 1.1f;
                    if (r > 46f && r < rimStart - 4f) baseUndulation += (float)Math.Sin((r - 46f) / Math.Max(10f, rimStart - 50f) * Math.PI) * 8.4f;
                    else if (r >= rimStart - 4f) baseUndulation -= (r - (rimStart - 4f)) * 0.26f;
                    break;
                case SecretPlanetAtmosphereKind.DraconicCitadel:
                    baseUndulation = (float)(Math.Sin(x * 0.05) * Math.Sin(z * 0.06)) * 1.6f + warp * 1.25f;
                    if (r > 50f) baseUndulation += (r - 50f) * 0.11f;
                    if (r > rimStart + 2f) baseUndulation -= (r - (rimStart + 2f)) * 0.30f;
                    break;
                case SecretPlanetAtmosphereKind.EtherForge:
                    // Terraços industriais suaves em degraus
                    float radialTerrace = (r > 32f && r < 68f) ? 1.8f : (r >= 68f ? 3.8f : 0f);
                    baseUndulation = radialTerrace + (float)(Math.Cos(x * 0.08) * Math.Sin(z * 0.08)) * 0.45f + warp * 0.38f;
                    if (r > rimStart + 4f) baseUndulation -= (r - (rimStart + 4f)) * 0.25f;
                    break;
                case SecretPlanetAtmosphereKind.CelestialThrone:
                    baseUndulation = (float)(Math.Sin(x * 0.045) * Math.Cos(z * 0.045)) * 0.72f + warp * 0.52f;
                    if (r > 48f) baseUndulation += (float)Math.Sin((r - 48f) * 0.05) * 2.4f;
                    if (r > rimStart) baseUndulation -= (r - rimStart) * 0.22f;
                    break;
                case SecretPlanetAtmosphereKind.GlacialSanctum:
                    // Terraços glaciais amplos com cristas congeladas suaves na borda
                    baseUndulation = (float)(Math.Sin(x * 0.052 + 0.3) * Math.Cos(z * 0.048 - 0.2)) * 1.05f + warp * 0.75f;
                    if (r > 48f && r < rimStart) baseUndulation += (float)Math.Sin((r - 48f) / Math.Max(12f, rimStart - 48f) * Math.PI) * 5.4f;
                    else if (r >= rimStart) baseUndulation -= (r - rimStart) * 0.24f;
                    break;
                default:
                    baseUndulation = 0f;
                    break;
            }

            // Nivelar suavemente a arena central e o corredor até o portal/portão
            float centerDist = Dist2D(x, z, spec.AltarX, spec.AltarZ);
            float flatten = SmoothStep01(24f, 52f, centerDist);
            float portalDist = Dist2D(x, z, spec.OrbitalPortalX, spec.OrbitalPortalZ);
            float gateDist = spec.SupportsPlanetaryConquestRts ? Dist2D(x, z, spec.ConquestGateX, spec.ConquestGateZ) : 999f;
            float spawnDist = Dist2D(x, z, spec.SpawnX, spec.SpawnZ);
            flatten = Math.Min(flatten, SmoothStep01(8f, 18f, portalDist));
            flatten = Math.Min(flatten, SmoothStep01(8f, 18f, gateDist));
            flatten = Math.Min(flatten, SmoothStep01(7f, 16f, spawnDist));

            return baseUndulation * flatten;
        }

        public static PlanetarySoilSample ComputeSoilWeights(SecretPlanetSceneSpec spec, float x, float z, float y, float slope)
        {
            float dx = spec != null ? x - spec.AltarX : x;
            float dz = spec != null ? z - spec.AltarZ : z;
            int seed = spec != null ? (int)spec.Atmosphere * 13 + 7 : 7;
            float fbmA = (float)(Math.Sin(x * 0.061 + seed) * Math.Cos(z * 0.053 - seed * 0.7)) * 0.5f +
                         (float)(Math.Sin((x + z) * 0.029 + seed * 1.3)) * 0.5f;
            float fbmB = (float)(Math.Cos(x * 0.044 - z * 0.039 + seed * 0.5)) * 0.5f + 0.5f;
            float warpRadius = (float)Math.Sqrt(dx * dx + dz * dz) + fbmA * 11.5f;

            float innerR = 20f;
            float midR = 52f;
            if (spec != null)
            {
                switch (spec.Atmosphere)
                {
                    case SecretPlanetAtmosphereKind.VolcanicCaldera: innerR = 17f; midR = 46f; break;
                    case SecretPlanetAtmosphereKind.DraconicCitadel: innerR = 24f; midR = 60f; break;
                    case SecretPlanetAtmosphereKind.EtherForge: innerR = 19f; midR = 56f; break;
                    case SecretPlanetAtmosphereKind.CelestialThrone: innerR = 26f; midR = 58f; break;
                    case SecretPlanetAtmosphereKind.GlacialSanctum: innerR = 22f; midR = 54f; break;
                }
            }

            float w0 = 0f, w1 = 0f, w2 = 0f, w3 = 0f, w4 = 0f, w5 = 0f;
            float em = 0f;
            float wet = 0f;

            if (warpRadius < innerR)
            {
                float t = Math.Max(0f, warpRadius / Math.Max(1f, innerR));
                w2 = 0.78f + 0.22f * (1f - t);
                w0 = fbmB * 0.28f;
                em = (spec != null && spec.Atmosphere == SecretPlanetAtmosphereKind.VolcanicCaldera ? 0.36f : 0.26f) * (1f - t * 0.7f);
            }
            else if (warpRadius < midR)
            {
                float t = (warpRadius - innerR) / Math.Max(1f, midR - innerR);
                w0 = 0.45f * (1f - t) + 0.22f * fbmB;
                w1 = 0.42f * t + 0.24f * (1f - fbmB);
                w2 = 0.24f * (1f - t);
                w4 = fbmA > 0.25f ? 0.26f : 0f;
                em = spec != null && (spec.Atmosphere == SecretPlanetAtmosphereKind.EtherForge || spec.Atmosphere == SecretPlanetAtmosphereKind.VolcanicCaldera)
                    ? 0.30f * (0.4f + 0.6f * fbmB)
                    : 0.12f * (1f - t * 0.5f);
            }
            else
            {
                w3 = 0.46f + Math.Min(0.45f, slope) + 0.18f * (1f - fbmB);
                w4 = 0.26f + 0.22f * fbmB;
                w5 = y < -1.2f ? 0.52f : (fbmA > 0.38f ? 0.22f : 0.06f);
                if (y < 0.2f) wet = Math.Min(1f, Math.Max(0f, (0.2f - y) * 0.30f));
            }

            if (slope > 0.30f)
                w3 += (slope - 0.30f) * 2.4f;

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wet, em);
        }

        private static float Dist2D(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float SmoothStep01(float edge0, float edge1, float value)
        {
            if (edge1 <= edge0) return value >= edge1 ? 1f : 0f;
            float t = (value - edge0) / (edge1 - edge0);
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            return t * t * (3f - 2f * t);
        }

        private static Dictionary<string, SecretPlanetSceneSpec> IndexByPlanetId(SecretPlanetSceneSpec[] specs)
        {
            var dict = new Dictionary<string, SecretPlanetSceneSpec>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < specs.Length; i++)
                dict[specs[i].PlanetId] = specs[i];
            return dict;
        }

        private static Dictionary<string, SecretPlanetSceneSpec> IndexBySceneName(SecretPlanetSceneSpec[] specs)
        {
            var dict = new Dictionary<string, SecretPlanetSceneSpec>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < specs.Length; i++)
                dict[specs[i].SceneName] = specs[i];
            return dict;
        }

        private static SecretPlanetPropPlacement[] BuildRingProps(
            string prefix,
            string primaryModel,
            string fallbackModel,
            int count,
            float radius,
            float targetHeight,
            float angleOffsetDeg,
            bool solidCollider)
        {
            var list = new SecretPlanetPropPlacement[count];
            for (int i = 0; i < count; i++)
            {
                float deg = angleOffsetDeg + (360f / count) * i;
                float rad = deg * (float)(Math.PI / 180.0);
                float px = (float)Math.Cos(rad) * radius;
                float pz = (float)Math.Sin(rad) * radius;
                list[i] = new SecretPlanetPropPlacement(
                    $"{prefix}_{i + 1:00}",
                    primaryModel,
                    fallbackModel,
                    px,
                    pz,
                    -deg + 90f,
                    targetHeight,
                    solidCollider);
            }
            return list;
        }

        private static SecretPlanetPropPlacement[] BuildPerimeterClusterProps(
            string prefix,
            string[] modelPaths,
            int count,
            float minRadius,
            float maxRadius,
            float minHeight,
            float maxHeight,
            int seed,
            float excludeX = 0f,
            float excludeZ = -38f)
        {
            var list = new List<SecretPlanetPropPlacement>(count);
            for (int i = 0; i < count; i++)
            {
                float h1 = Hash01(i * 17 + seed * 31);
                float h2 = Hash01(i * 29 + seed * 47 + 13);
                float h3 = Hash01(i * 43 + seed * 19 + 7);
                float angle = (i / (float)Math.Max(1, count)) * (float)(Math.PI * 2.0) + (h1 - 0.5f) * 0.45f;
                float r = minRadius + (maxRadius - minRadius) * h2;
                float px = (float)Math.Cos(angle) * r;
                float pz = (float)Math.Sin(angle) * r;
                if (Dist2D(px, pz, excludeX, excludeZ) < 10f)
                {
                    px += (px >= 0f ? 12f : -12f);
                }
                string model = modelPaths[(i + seed) % modelPaths.Length];
                string fallback = modelPaths[(i + seed + 1) % modelPaths.Length];
                float targetH = minHeight + (maxHeight - minHeight) * h3;
                float yaw = h1 * 360f;
                list.Add(new SecretPlanetPropPlacement(
                    $"{prefix}_{i + 1:00}",
                    model,
                    fallback,
                    px,
                    pz,
                    yaw,
                    targetH,
                    solidCollider: false));
            }
            return list.ToArray();
        }

        private static float Hash01(int n)
        {
            unchecked
            {
                uint x = (uint)(n * 747796405 + 2891336453u);
                x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u;
                x ^= x >> 22;
                return (x & 0xFFFFFFu) / (float)0x1000000u;
            }
        }

        private static SecretPlanetPropPlacement[] ConcatProps(params SecretPlanetPropPlacement[][] groups)
        {
            int total = 0;
            for (int i = 0; i < groups.Length; i++) total += groups[i].Length;
            var res = new SecretPlanetPropPlacement[total];
            int idx = 0;
            for (int i = 0; i < groups.Length; i++)
            {
                Array.Copy(groups[i], 0, res, idx, groups[i].Length);
                idx += groups[i].Length;
            }
            return res;
        }

        private static SecretPlanetSceneSpec[] BuildSpecs()
        {
            return new[]
            {
                BuildSantuarioEter(),
                BuildOrbeObsidiana(),
                BuildNebulaDraconis(),
                BuildTalassaGelada(),
                BuildForjaEter(),
                BuildTronoEstrelas()
            };
        }

        private static SecretPlanetSceneSpec BuildSantuarioEter()
        {
            var pillars = BuildRingProps(
                "AetherPillar",
                "Models/SpaceProps/space_sanctum_crystal_pillar",
                "Models/EnvironmentKit/Phase7/sec_aether_plasma_spire",
                6, 20.5f, 10.5f, 12f, true);
            var outerSpires = BuildRingProps(
                "AetherOuterSpire",
                "Models/EnvironmentKit/Phase7/sec_aether_plasma_spire",
                "Models/SpaceProps/space_sanctum_crystal_pillar",
                6, 46f, 15.2f, 28f, false);
            var perimeterFlora = BuildPerimeterClusterProps(
                "AetherPerimeter",
                new[]
                {
                    "Models/EnvironmentKit/Phase1/kd_crystal_violet",
                    "Models/EnvironmentKit/Phase2/vm_flower_glass_lily",
                    "Models/EnvironmentKit/Phase7/fd_rock_floating_shard",
                    "Models/EnvironmentKit/Phase2/vm_lupine_bush",
                    "Models/EnvironmentKit/Phase8/eg_crystal_anu_prism"
                },
                14, 28f, 68f, 2.2f, 6.2f, seed: 11, excludeX: 0f, excludeZ: -38f);
            var extras = new[]
            {
                new SecretPlanetPropPlacement("AetherPlatform", "Models/SpaceProps/space_sanctum_platform", "Models/EnvironmentKit/Phase7/sec_aether_fractured_floor_4m", 0f, 0f, 0f, 2.0f, false),
                new SecretPlanetPropPlacement("AetherRiftBridge", "Models/EnvironmentKit/Phase7/sec_aether_rift_bridge_arch", "Models/AureaNexo/Architecture/door_cosmic_portal_arch", 0f, 26f, 0f, 12.0f, false),
                new SecretPlanetPropPlacement("AetherFracturedFloor_N", "Models/EnvironmentKit/Phase7/sec_aether_fractured_floor_4m", "Models/SpaceProps/space_sanctum_platform", -14f, -18f, 15f, 1.4f, false),
                new SecretPlanetPropPlacement("AetherFracturedFloor_S", "Models/EnvironmentKit/Phase7/sec_aether_fractured_floor_4m", "Models/SpaceProps/space_sanctum_platform", 14f, -18f, -15f, 1.4f, false)
            };

            return new SecretPlanetSceneSpec
            {
                PlanetId = SanctuaryPlanetId,
                SceneName = SanctuarySceneName,
                SceneAssetPath = "Assets/Scenes/" + SanctuarySceneName + ".unity",
                LoadingMapId = "secret_santuario_eter",
                DisplayNamePt = "Santuário do Éter",
                DisplayNameEn = "Aether Sanctuary",
                SubtitlePt = "Planeta Secreto · Ordem do Arconte do Éter",
                SubtitleEn = "Secret Planet · Order of the Aether Archon",
                LocationLabelPt = "Santuário do Éter - Planeta Secreto",
                Atmosphere = SecretPlanetAtmosphereKind.AetherSanctum,
                Biome = PlanetBiome.Crystalline,
                Hazard = SquadBiomeHazardKind.None,
                RequiredMinLevel = 1,
                PlanetTier = 4,
                SupportsPlanetaryConquestRts = false,
                UsesSharedAetherExteriorInteriorTextures = true,
                HorizonBiome = EndlessHorizonBiome.Phase10_CoracaoAnuFracturedHorizon,
                BgmTrackKey = "DreamWorld",

                ExteriorPlanetModelPath = SecretPlanetBiomeRegistry.ModelResourcePath,
                ExteriorPlanetFallbackModelPath = "Models/SpaceProps/space_target_planet_beacon",
                SharedTexturePaths = (string[])SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths.Clone(),
                ExteriorCavityMaskPath = SecretPlanetBiomeRegistry.ExteriorCavityMaskPath,

                TerrainLayerAlbedoPaths = new[]
                {
                    SecretPlanetBiomeRegistry.CrustAlbedoPath,
                    SecretPlanetBiomeRegistry.PlasmaCorePath,
                    SecretPlanetBiomeRegistry.CrustAlbedoPath,
                    SecretPlanetBiomeRegistry.CrustAlbedoPath,
                    SecretPlanetBiomeRegistry.FlowEnergyPath,
                    SecretPlanetBiomeRegistry.PlasmaCorePath
                },
                TerrainLayerNormalPaths = new[]
                {
                    SecretPlanetBiomeRegistry.CrustNormalPath,
                    SecretPlanetBiomeRegistry.CrustNormalPath,
                    SecretPlanetBiomeRegistry.CrustNormalPath,
                    SecretPlanetBiomeRegistry.CrustNormalPath,
                    SecretPlanetBiomeRegistry.CrustNormalPath,
                    SecretPlanetBiomeRegistry.CrustNormalPath
                },
                TerrainLayerTints = new[]
                {
                    new SecretPlanetRgb(0.88f, 0.80f, 0.98f),
                    new SecretPlanetRgb(0.96f, 0.62f, 1.00f),
                    new SecretPlanetRgb(0.98f, 0.86f, 0.56f),
                    new SecretPlanetRgb(0.46f, 0.36f, 0.58f),
                    new SecretPlanetRgb(0.68f, 0.44f, 0.94f),
                    new SecretPlanetRgb(0.96f, 0.72f, 0.44f)
                },
                TerrainLayerScales = new[] { 12f, 10f, 11f, 16f, 9f, 10f },
                TerrainLayerSmoothness = new[] { 0.42f, 0.76f, 0.68f, 0.34f, 0.82f, 0.86f },

                FogColor = new SecretPlanetRgb(0.14f, 0.08f, 0.25f),
                FogDensity = 0.0019f,
                SkyColor = new SecretPlanetRgb(0.06f, 0.03f, 0.14f),
                AmbientSkyColor = new SecretPlanetRgb(0.50f, 0.34f, 0.72f),
                AmbientEquatorColor = new SecretPlanetRgb(0.32f, 0.20f, 0.42f),
                AmbientGroundColor = new SecretPlanetRgb(0.09f, 0.06f, 0.15f),
                SunColor = new SecretPlanetRgb(1.00f, 0.86f, 1.00f),
                SunIntensity = 2.05f,
                SunPitchDeg = 38f,
                SunYawDeg = -34f,
                AccentColor = new SecretPlanetRgb(0.84f, 0.44f, 1.00f),
                SecondaryAccentColor = new SecretPlanetRgb(1.00f, 0.84f, 0.38f),
                SeaOrLavaColor = new SecretPlanetRgb(0.28f, 0.10f, 0.46f),
                SeaOrLavaLevelY = -4.6f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 120f,
                SpawnX = 0f,
                SpawnZ = -24f,
                AltarX = 0f,
                AltarZ = 0f,
                AltarHeightMeters = 4.6f,
                GuardianX = 0f,
                GuardianZ = 10f,
                GuardianHeightMeters = 5.4f,
                OrbitalPortalX = 0f,
                OrbitalPortalZ = -38f,
                OrbitalPortalHeightMeters = 7.2f,
                ConquestGateX = 0f,
                ConquestGateZ = 0f,
                ConquestGateHeightMeters = 0f,

                AltarModelPath = "Models/SpaceProps/space_sanctum_altar",
                AltarFallbackModelPath = "Models/EnvironmentKit/Phase7/sec_aether_archon_altar",
                AltarTitlePt = "Altar do Arconte do Éter",
                AltarTitleEn = "Aether Archon Altar",
                AltarDescriptionPt = "Sintonize o Altar após derrotar o Sentinela Guardião do Éter para despertar a classe secreta Arconte do Éter (arconte_eter).",
                AltarDescriptionEn = "Attune the Altar after defeating the Aether Guardian Sentinel to awaken the secret Aether Archon class (arconte_eter).",

                GuardianModelPath = "Models/SpaceProps/space_sanctum_guardian",
                GuardianFallbackModelPath = "Models/Monsters/monster_abyssal_paladin",
                GuardianNamePt = "Sentinela Guardião do Éter",
                GuardianNameEn = "Aether Guardian Sentinel",
                GuardianRecommendedLevel = 14,
                GuardianMaxHpBase = 520,
                GuardianAtkBase = 24,

                OrbitalPortalModelPath = "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                OrbitalPortalFallbackModelPath = "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                ConquestGateModelPath = "",
                ConquestGateFallbackModelPath = "",

                UnlocksArcanaClassId = SpecialCosmicMageClassSystem.ClassId,
                RewardSovereigns = 2500,
                RewardCrystalDust = 180,
                RewardMetals = 120,
                RewardMinerals = 240,
                RewardOrganicMatter = 80,
                RewardXp = 1200,
                RewardJobPoints = 220,
                RewardTitlePt = "Classe Secreta: Arconte do Éter (arconte_eter)",
                RewardTitleEn = "Secret Class: Aether Archon (arconte_eter)",

                ScenicProps = ConcatProps(pillars, outerSpires, extras, perimeterFlora)
            };
        }

        private static SecretPlanetSceneSpec BuildOrbeObsidiana()
        {
            var shards = BuildRingProps(
                "ObsShard",
                "Models/EnvironmentKit/Phase8/sec_obs_shard_cluster_hero",
                "Models/Stage01Props/prop_basalt_boulder",
                6, 23f, 9.6f, 22f, true);
            var boulders = BuildRingProps(
                "ObsBoulder",
                "Models/Stage01Props/prop_basalt_boulder",
                "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster",
                8, 45f, 7.2f, 38f, false);
            var perimeterVolcanic = BuildPerimeterClusterProps(
                "ObsPerimeter",
                new[]
                {
                    "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster",
                    "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02",
                    "Models/EnvironmentKit/Phase1/kd_flower_ember_lotus",
                    "Models/EnvironmentKit/Phase3/fx_plant_ash_fern",
                    "Models/EnvironmentKit/Phase1/kd_crystal_amber"
                },
                16, 28f, 72f, 2.0f, 6.8f, seed: 23, excludeX: -12f, excludeZ: -40f);
            var extras = new[]
            {
                new SecretPlanetPropPlacement("ObsCraterCenter", "Models/EnvironmentKit/Phase8/sec_obs_crater_floor_4m", "Models/Stage01Props/prop_basalt_boulder", 0f, 0f, 0f, 1.5f, false),
                new SecretPlanetPropPlacement("ObsSlagNorth", "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster", "Models/Stage01Props/prop_basalt_boulder", -18f, 28f, 45f, 5.2f, false),
                new SecretPlanetPropPlacement("ObsSlagEast", "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster", "Models/Stage01Props/prop_basalt_boulder", 28f, 22f, -30f, 5.8f, false)
            };

            return new SecretPlanetSceneSpec
            {
                PlanetId = ObsidianOrbPlanetId,
                SceneName = ObsidianOrbSceneName,
                SceneAssetPath = "Assets/Scenes/" + ObsidianOrbSceneName + ".unity",
                LoadingMapId = "secret_orbe_obsidiana",
                DisplayNamePt = "Orbe de Obsidiana",
                DisplayNameEn = "Obsidian Orb",
                SubtitlePt = "Caldeira Vulcânica · Forja de Basalto",
                SubtitleEn = "Volcanic Caldera · Basalt Forge",
                LocationLabelPt = "Orbe de Obsidiana - Caldeira Secreta",
                Atmosphere = SecretPlanetAtmosphereKind.VolcanicCaldera,
                Biome = PlanetBiome.Volcanic,
                Hazard = SquadBiomeHazardKind.MagmaPulse,
                RequiredMinLevel = 45,
                PlanetTier = 3,
                SupportsPlanetaryConquestRts = true,
                UsesSharedAetherExteriorInteriorTextures = false,
                HorizonBiome = EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon,
                BgmTrackKey = "FerrumIX",

                ExteriorPlanetModelPath = "Models/Planets/Cosmos/planet_cosmos_14",
                ExteriorPlanetFallbackModelPath = "Models/SpaceProps/space_target_planet_beacon",
                SharedTexturePaths = new[]
                {
                    "Textures/Planets/Cosmos/planet_cosmos_14_albedo",
                    "Textures/Planets/Cosmos/planet_cosmos_14_normal",
                    "Textures/Planets/Cosmos/planet_cosmos_14_emissive"
                },
                ExteriorCavityMaskPath = "",

                TerrainLayerAlbedoPaths = new[]
                {
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/ground_terracotta",
                    "Textures/PBR/ground_asphalt",
                    "Textures/PBR/mat_slate_armor",
                    "Textures/PBR/mat_gunmetal_steel"
                },
                TerrainLayerNormalPaths = new[]
                {
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/ground_terracotta_normal",
                    "Textures/PBR/ground_asphalt_normal",
                    "Textures/PBR/mat_slate_armor_normal",
                    "Textures/PBR/mat_gunmetal_steel_normal"
                },
                TerrainLayerTints = new[]
                {
                    new SecretPlanetRgb(0.24f, 0.20f, 0.22f),
                    new SecretPlanetRgb(0.32f, 0.26f, 0.24f),
                    new SecretPlanetRgb(0.76f, 0.30f, 0.14f),
                    new SecretPlanetRgb(0.18f, 0.16f, 0.18f),
                    new SecretPlanetRgb(0.30f, 0.24f, 0.26f),
                    new SecretPlanetRgb(0.92f, 0.36f, 0.12f)
                },
                TerrainLayerScales = new[] { 12f, 14f, 10f, 12f, 15f, 9f },
                TerrainLayerSmoothness = new[] { 0.38f, 0.24f, 0.56f, 0.30f, 0.44f, 0.80f },

                FogColor = new SecretPlanetRgb(0.26f, 0.08f, 0.04f),
                FogDensity = 0.0023f,
                SkyColor = new SecretPlanetRgb(0.12f, 0.03f, 0.02f),
                AmbientSkyColor = new SecretPlanetRgb(0.56f, 0.22f, 0.14f),
                AmbientEquatorColor = new SecretPlanetRgb(0.42f, 0.16f, 0.09f),
                AmbientGroundColor = new SecretPlanetRgb(0.10f, 0.04f, 0.03f),
                SunColor = new SecretPlanetRgb(1.00f, 0.58f, 0.30f),
                SunIntensity = 2.25f,
                SunPitchDeg = 28f,
                SunYawDeg = -56f,
                AccentColor = new SecretPlanetRgb(1.00f, 0.36f, 0.12f),
                SecondaryAccentColor = new SecretPlanetRgb(1.00f, 0.72f, 0.24f),
                SeaOrLavaColor = new SecretPlanetRgb(0.92f, 0.26f, 0.06f),
                SeaOrLavaLevelY = -3.8f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 128f,
                SpawnX = -3f,
                SpawnZ = -26f,
                AltarX = -2f,
                AltarZ = 2f,
                AltarHeightMeters = 4.6f,
                GuardianX = 3f,
                GuardianZ = 11f,
                GuardianHeightMeters = 4.8f,
                OrbitalPortalX = -13f,
                OrbitalPortalZ = -40f,
                OrbitalPortalHeightMeters = 7.0f,
                ConquestGateX = 21f,
                ConquestGateZ = -16f,
                ConquestGateHeightMeters = 7.8f,

                AltarModelPath = "Models/EnvironmentKit/Phase8/sec_obs_hex_basalt_throne",
                AltarFallbackModelPath = "Models/EnvironmentKit/Phase3/fx_boss_kargos_smelter_throne",
                AltarTitlePt = "Forja de Obsidiana",
                AltarTitleEn = "Obsidian Forge",
                AltarDescriptionPt = "A caldeira do Orbe de Obsidiana guarda núcleos de basalto incandescente. Derrote o Guardião para reclamar as ligas vulcânicas.",
                AltarDescriptionEn = "The caldera of the Obsidian Orb guards molten basalt cores. Defeat the Guardian to claim its volcanic alloys.",

                GuardianModelPath = "Models/Monsters/monster_obsidian_hound",
                GuardianFallbackModelPath = "Models/StrategicMiniBosses/mb_cao_basalto_magma",
                GuardianNamePt = "Guardião de Obsidiana",
                GuardianNameEn = "Obsidian Guardian",
                GuardianRecommendedLevel = 24,
                GuardianMaxHpBase = 780,
                GuardianAtkBase = 34,

                OrbitalPortalModelPath = "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                OrbitalPortalFallbackModelPath = "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                ConquestGateModelPath = "Models/EnvironmentKit/Phase8/sec_obs_monolith_gate",
                ConquestGateFallbackModelPath = "Models/TerraNova/tn_rts_archon_bastion",

                UnlocksArcanaClassId = "",
                RewardSovereigns = 3200,
                RewardCrystalDust = 160,
                RewardMetals = 320,
                RewardMinerals = 240,
                RewardOrganicMatter = 50,
                RewardXp = 1500,
                RewardJobPoints = 240,
                RewardTitlePt = "Núcleo de Obsidiana (+320 Metais · +240 Minerais)",
                RewardTitleEn = "Obsidian Core (+320 Metals · +240 Minerals)",

                ScenicProps = ConcatProps(shards, boulders, extras, perimeterVolcanic)
            };
        }

        private static SecretPlanetSceneSpec BuildNebulaDraconis()
        {
            var vents = BuildRingProps(
                "DracVentSpire",
                "Models/EnvironmentKit/Phase10/sec_drac_nebula_vent_spire",
                "Models/EnvironmentKit/Phase8/f8_eclipse_abyssal_wing_pillar",
                6, 25f, 13.4f, -18f, true);
            var mesas = BuildRingProps(
                "DracScaleMesa",
                "Models/EnvironmentKit/Phase10/sec_drac_floating_scale_mesa",
                "Models/Stage01Props/prop_basalt_boulder",
                5, 49f, 10.2f, 34f, false);
            var perimeterDrac = BuildPerimeterClusterProps(
                "DracPerimeter",
                new[]
                {
                    "Models/EnvironmentKit/Phase1/kd_crystal_iridescent",
                    "Models/EnvironmentKit/Phase7/fd_void_spore_tendril",
                    "Models/EnvironmentKit/Phase8/eg_flower_starlight_lotus",
                    "Models/EnvironmentKit/Phase7/fd_rock_floating_shard",
                    "Models/EnvironmentKit/Phase1/kd_old_gnarled_tree"
                },
                16, 30f, 76f, 2.4f, 7.6f, seed: 37, excludeX: -12f, excludeZ: -41f);
            var extras = new[]
            {
                new SecretPlanetPropPlacement("DracCathedralArch", "Models/EnvironmentKit/Phase10/sec_drac_ribcage_cathedral_arch", "Models/AureaNexo/Architecture/door_cosmic_portal_arch", 0f, 26f, 8f, 14.8f, false),
                new SecretPlanetPropPlacement("DracCompanionStatue", "Models/Monsters/monster_mechanical_dragon", "Models/Monsters/monster_crystal_wyvern", -17f, 16f, 145f, 5.6f, false),
                new SecretPlanetPropPlacement("DracEggCluster_E", "Models/EnvironmentKit/Phase10/sec_drac_star_egg_nest", "Models/EnvironmentKit/Phase10/f10_ritual_altar_dais", 16f, 12f, -35f, 3.2f, false)
            };

            return new SecretPlanetSceneSpec
            {
                PlanetId = NebulaDraconisPlanetId,
                SceneName = NebulaDraconisSceneName,
                SceneAssetPath = "Assets/Scenes/" + NebulaDraconisSceneName + ".unity",
                LoadingMapId = "secret_nebula_draconis",
                DisplayNamePt = "Nébula Draconis",
                DisplayNameEn = "Draconis Nebula",
                SubtitlePt = "Cidadela Dracônica · Domínio Lendário",
                SubtitleEn = "Draconic Citadel · Legendary Domain",
                LocationLabelPt = "Nébula Draconis - Cidadela Lendária",
                Atmosphere = SecretPlanetAtmosphereKind.DraconicCitadel,
                Biome = PlanetBiome.Volcanic,
                Hazard = SquadBiomeHazardKind.MagmaPulse,
                RequiredMinLevel = 68,
                PlanetTier = 4,
                SupportsPlanetaryConquestRts = true,
                UsesSharedAetherExteriorInteriorTextures = false,
                HorizonBiome = EndlessHorizonBiome.Phase8_EclipsePerpetuoTwinSunHorizon,
                BgmTrackKey = "BossBattle",

                ExteriorPlanetModelPath = "Models/Planets/Cosmos/planet_cosmos_17",
                ExteriorPlanetFallbackModelPath = "Models/SpaceProps/space_target_planet_beacon",
                SharedTexturePaths = new[]
                {
                    "Textures/Planets/Cosmos/planet_cosmos_17_albedo",
                    "Textures/Planets/Cosmos/planet_cosmos_17_normal",
                    "Textures/Planets/Cosmos/planet_cosmos_17_emissive"
                },
                ExteriorCavityMaskPath = "",

                TerrainLayerAlbedoPaths = new[]
                {
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/ground_terracotta",
                    "Textures/PBR/ground_crystal",
                    "Textures/PBR/mat_slate_armor",
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/mat_crystal_energy"
                },
                TerrainLayerNormalPaths = new[]
                {
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/ground_terracotta_normal",
                    "Textures/PBR/ground_crystal_normal",
                    "Textures/PBR/mat_slate_armor_normal",
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/mat_crystal_energy_normal"
                },
                TerrainLayerTints = new[]
                {
                    new SecretPlanetRgb(0.28f, 0.16f, 0.24f),
                    new SecretPlanetRgb(0.68f, 0.22f, 0.34f),
                    new SecretPlanetRgb(0.84f, 0.42f, 0.96f),
                    new SecretPlanetRgb(0.26f, 0.18f, 0.30f),
                    new SecretPlanetRgb(0.36f, 0.22f, 0.28f),
                    new SecretPlanetRgb(1.00f, 0.48f, 0.54f)
                },
                TerrainLayerScales = new[] { 12f, 11f, 10f, 14f, 15f, 9f },
                TerrainLayerSmoothness = new[] { 0.40f, 0.48f, 0.72f, 0.36f, 0.28f, 0.84f },

                FogColor = new SecretPlanetRgb(0.25f, 0.08f, 0.19f),
                FogDensity = 0.0020f,
                SkyColor = new SecretPlanetRgb(0.12f, 0.03f, 0.11f),
                AmbientSkyColor = new SecretPlanetRgb(0.64f, 0.28f, 0.46f),
                AmbientEquatorColor = new SecretPlanetRgb(0.44f, 0.19f, 0.30f),
                AmbientGroundColor = new SecretPlanetRgb(0.10f, 0.04f, 0.09f),
                SunColor = new SecretPlanetRgb(1.00f, 0.68f, 0.54f),
                SunIntensity = 2.18f,
                SunPitchDeg = 34f,
                SunYawDeg = -22f,
                AccentColor = new SecretPlanetRgb(1.00f, 0.28f, 0.46f),
                SecondaryAccentColor = new SecretPlanetRgb(1.00f, 0.78f, 0.34f),
                SeaOrLavaColor = new SecretPlanetRgb(0.56f, 0.10f, 0.28f),
                SeaOrLavaLevelY = -4.0f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 136f,
                SpawnX = 2f,
                SpawnZ = -27f,
                AltarX = 2f,
                AltarZ = 2f,
                AltarHeightMeters = 4.4f,
                GuardianX = -3f,
                GuardianZ = 12f,
                GuardianHeightMeters = 6.2f,
                OrbitalPortalX = -12f,
                OrbitalPortalZ = -41f,
                OrbitalPortalHeightMeters = 7.2f,
                ConquestGateX = 22f,
                ConquestGateZ = -19f,
                ConquestGateHeightMeters = 8.4f,

                AltarModelPath = "Models/EnvironmentKit/Phase10/sec_drac_star_egg_nest",
                AltarFallbackModelPath = "Models/EnvironmentKit/Phase10/f10_ritual_altar_dais",
                AltarTitlePt = "Altar Draconis",
                AltarTitleEn = "Draconis Altar",
                AltarDescriptionPt = "O Ninho das Estrelas da Nébula Draconis guarda a essência dos dragões cósmicos. Derrote o Wyvern Guardião para reclamar sua relíquia.",
                AltarDescriptionEn = "The Star Nest of Draconis Nebula holds the essence of cosmic dragons. Defeat the Wyvern Guardian to claim its relic.",

                GuardianModelPath = "Models/Monsters/monster_crystal_wyvern",
                GuardianFallbackModelPath = "Models/Monsters/monster_mechanical_dragon",
                GuardianNamePt = "Wyvern Guardião de Draconis",
                GuardianNameEn = "Draconis Wyvern Guardian",
                GuardianRecommendedLevel = 38,
                GuardianMaxHpBase = 1250,
                GuardianAtkBase = 48,

                OrbitalPortalModelPath = "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                OrbitalPortalFallbackModelPath = "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                ConquestGateModelPath = "Models/EnvironmentKit/Phase10/sec_drac_ribcage_cathedral_arch",
                ConquestGateFallbackModelPath = "Models/TerraNova/tn_rts_archon_bastion",

                UnlocksArcanaClassId = "",
                RewardSovereigns = 5200,
                RewardCrystalDust = 300,
                RewardMetals = 340,
                RewardMinerals = 380,
                RewardOrganicMatter = 220,
                RewardXp = 2400,
                RewardJobPoints = 360,
                RewardTitlePt = "Relíquia Draconis (+5200 Soberanos · +300 Poeira)",
                RewardTitleEn = "Draconis Relic (+5200 Sovereigns · +300 Dust)",

                ScenicProps = ConcatProps(vents, mesas, extras, perimeterDrac)
            };
        }

        private static SecretPlanetSceneSpec BuildTalassaGelada()
        {
            var obelisks = BuildRingProps(
                "IceAuroraObelisk",
                "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon",
                "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster",
                6, 24f, 11.5f, 18f, true);
            var spires = BuildRingProps(
                "IceCrystalSpire",
                "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster",
                "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon",
                6, 46f, 12.8f, 34f, false);
            var perimeterGlacial = BuildPerimeterClusterProps(
                "IcePerimeter",
                new[]
                {
                    "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster",
                    "Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode",
                    "Models/EnvironmentKit/Phase5/mv_iridescent_crystal",
                    "Models/ScenarioPhase1/veg_iceplant",
                    "Models/EnvironmentKit/Phase7/fd_rock_floating_shard"
                },
                16, 30f, 74f, 2.2f, 7.2f, seed: 41, excludeX: -12f, excludeZ: -40f);
            var extras = new[]
            {
                new SecretPlanetPropPlacement("IceSanctumDeck", "Models/SpaceProps/space_sanctum_platform", "Models/EnvironmentKit/Phase8/ice_frozen_temple_ruin", 0f, 0f, 0f, 1.4f, false),
                new SecretPlanetPropPlacement("IceTempleRuins_W", "Models/EnvironmentKit/Phase8/ice_frozen_temple_ruin", "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster", -19f, 18f, 38f, 7.6f, true),
                new SecretPlanetPropPlacement("IceGlacierArch_N", "Models/EnvironmentKit/Phase8/ice_glacier_arch_cavern", "Models/AureaNexo/Architecture/door_cosmic_portal_arch", 0f, 28f, 0f, 13.4f, false)
            };

            return new SecretPlanetSceneSpec
            {
                PlanetId = TalassaGeladaPlanetId,
                SceneName = TalassaGeladaSceneName,
                SceneAssetPath = "Assets/Scenes/" + TalassaGeladaSceneName + ".unity",
                LoadingMapId = "secret_talassa_gelada",
                DisplayNamePt = "Tálassa Gelada",
                DisplayNameEn = "Frozen Thalassa",
                SubtitlePt = "Santuário Glacial · Mar de Auroras",
                SubtitleEn = "Glacial Sanctuary · Sea of Auroras",
                LocationLabelPt = "Tálassa Gelada - Santuário Glacial",
                Atmosphere = SecretPlanetAtmosphereKind.GlacialSanctum,
                Biome = PlanetBiome.Glacial,
                Hazard = SquadBiomeHazardKind.CryoStorm,
                RequiredMinLevel = 48,
                PlanetTier = 3,
                SupportsPlanetaryConquestRts = true,
                UsesSharedAetherExteriorInteriorTextures = false,
                HorizonBiome = EndlessHorizonBiome.DreamWorld_AstralHorizon,
                BgmTrackKey = "SecretPlanets",

                ExteriorPlanetModelPath = "Models/Planets/Cosmos/planet_cosmos_18",
                ExteriorPlanetFallbackModelPath = "Models/SpaceProps/space_target_planet_beacon",
                SharedTexturePaths = new[]
                {
                    "Textures/Planets/Cosmos/planet_cosmos_18_albedo",
                    "Textures/Planets/Cosmos/planet_cosmos_18_normal",
                    "Textures/Planets/Cosmos/planet_cosmos_18_emissive"
                },
                ExteriorCavityMaskPath = "",

                TerrainLayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_ice",
                    "Textures/PBR/ground_snow",
                    "Textures/PBR/ground_crystal",
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/ground_pbr_06_liquid_aether_shallows"
                },
                TerrainLayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_ice_normal",
                    "Textures/PBR/ground_snow_normal",
                    "Textures/PBR/ground_crystal_normal",
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/ground_pbr_06_liquid_aether_shallows_normal"
                },
                TerrainLayerTints = new[]
                {
                    new SecretPlanetRgb(0.76f, 0.90f, 1.00f),
                    new SecretPlanetRgb(0.92f, 0.96f, 1.00f),
                    new SecretPlanetRgb(0.50f, 0.88f, 1.00f),
                    new SecretPlanetRgb(0.32f, 0.42f, 0.56f),
                    new SecretPlanetRgb(0.28f, 0.54f, 0.76f),
                    new SecretPlanetRgb(0.40f, 0.92f, 0.98f)
                },
                TerrainLayerScales = new[] { 11f, 12f, 10f, 14f, 13f, 10f },
                TerrainLayerSmoothness = new[] { 0.78f, 0.34f, 0.74f, 0.28f, 0.56f, 0.88f },

                FogColor = new SecretPlanetRgb(0.16f, 0.28f, 0.42f),
                FogDensity = 0.0022f,
                SkyColor = new SecretPlanetRgb(0.05f, 0.12f, 0.24f),
                AmbientSkyColor = new SecretPlanetRgb(0.56f, 0.78f, 0.96f),
                AmbientEquatorColor = new SecretPlanetRgb(0.36f, 0.56f, 0.72f),
                AmbientGroundColor = new SecretPlanetRgb(0.12f, 0.20f, 0.30f),
                SunColor = new SecretPlanetRgb(0.88f, 0.96f, 1.00f),
                SunIntensity = 2.22f,
                SunPitchDeg = 32f,
                SunYawDeg = -28f,
                AccentColor = new SecretPlanetRgb(0.42f, 0.92f, 1.00f),
                SecondaryAccentColor = new SecretPlanetRgb(0.58f, 0.82f, 1.00f),
                SeaOrLavaColor = new SecretPlanetRgb(0.18f, 0.48f, 0.68f),
                SeaOrLavaLevelY = -4.0f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 132f,
                SpawnX = 0f,
                SpawnZ = -26f,
                AltarX = 0f,
                AltarZ = 2f,
                AltarHeightMeters = 5.4f,
                GuardianX = 0f,
                GuardianZ = 12f,
                GuardianHeightMeters = 5.6f,
                OrbitalPortalX = -12f,
                OrbitalPortalZ = -40f,
                OrbitalPortalHeightMeters = 7.2f,
                ConquestGateX = 21f,
                ConquestGateZ = -17f,
                ConquestGateHeightMeters = 8.2f,

                AltarModelPath = "Models/EnvironmentKit/Phase8/ice_frozen_temple_ruin",
                AltarFallbackModelPath = "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon",
                AltarTitlePt = "Santuário Congelado de Tálassa",
                AltarTitleEn = "Frozen Sanctuary of Thalassa",
                AltarDescriptionPt = "Sob as tempestades criogênicas de Tálassa Gelada, o templo preserva relíquias aurorais. Derrote o Guardião Criogênico para reclamar a carga glacial.",
                AltarDescriptionEn = "Beneath the cryo storms of Frozen Thalassa, the temple preserves aurora relics. Defeat the Cryo Guardian to claim its glacial cache.",

                GuardianModelPath = "Models/Monsters/monster_crystal_wyvern",
                GuardianFallbackModelPath = "Models/Monsters/monster_abyssal_paladin",
                GuardianNamePt = "Guardião Criogênico de Tálassa",
                GuardianNameEn = "Thalassa Cryo Guardian",
                GuardianRecommendedLevel = 28,
                GuardianMaxHpBase = 880,
                GuardianAtkBase = 37,

                OrbitalPortalModelPath = "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                OrbitalPortalFallbackModelPath = "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                ConquestGateModelPath = "Models/EnvironmentKit/Phase8/ice_glacier_arch_cavern",
                ConquestGateFallbackModelPath = "Models/TerraNova/tn_rts_archon_bastion",

                UnlocksArcanaClassId = "",
                RewardSovereigns = 3600,
                RewardCrystalDust = 190,
                RewardMetals = 200,
                RewardMinerals = 340,
                RewardOrganicMatter = 200,
                RewardXp = 1700,
                RewardJobPoints = 260,
                RewardTitlePt = "Relíquia Criogênica (+340 Minerais · +200 Orgânico)",
                RewardTitleEn = "Cryo Relic (+340 Minerals · +200 Organic)",

                ScenicProps = ConcatProps(obelisks, spires, extras, perimeterGlacial)
            };
        }

        private static SecretPlanetSceneSpec BuildForjaEter()
        {
            var arches = BuildRingProps(
                "ForgeConduitArch",
                "Models/EnvironmentKit/Phase3/sec_forge_conduit_arch_4m",
                "Models/TerraNova/tn_rts_ascension_pillar",
                6, 23.5f, 9.5f, 30f, true);
            var tanks = BuildRingProps(
                "ForgeTank",
                "Models/EnvironmentKit/Phase3/fx_industrial_tanks_kit",
                "Models/EnvironmentKit/Phase3/fx_crystal_sulfur_amber",
                4, 44f, 8.8f, 18f, false);
            var perimeterForge = BuildPerimeterClusterProps(
                "ForgePerimeter",
                new[]
                {
                    "Models/EnvironmentKit/Phase3/fx_crystal_sulfur_amber",
                    "Models/EnvironmentKit/Phase3/fx_plant_ash_fern",
                    "Models/EnvironmentKit/Phase3/fx_custom_magnetic_ash_spire",
                    "Models/EnvironmentKit/Phase1/kd_boulder_namaq_05",
                    "Models/EnvironmentKit/Phase7/fd_crystal_rift_electric"
                },
                15, 29f, 70f, 2.2f, 7.2f, seed: 53, excludeX: -11f, excludeZ: -39f);
            var extras = new[]
            {
                new SecretPlanetPropPlacement("ForgeAnvilHero", "Models/EnvironmentKit/Phase3/sec_forge_ether_anvil_hero", "Models/EnvironmentKit/Phase3/sec_forge_plasma_crucible", -9f, 4f, 35f, 4.4f, true),
                new SecretPlanetPropPlacement("ForgeDeck_S", "Models/EnvironmentKit/Phase3/sec_forge_grated_deck_4m", "Models/EnvironmentKit/Phase3/sec_forge_conduit_arch_4m", 0f, -14f, 0f, 1.2f, false),
                new SecretPlanetPropPlacement("ForgeSulfur_E", "Models/EnvironmentKit/Phase3/fx_crystal_sulfur_amber", "Models/Stage01Props/prop_orange_crystal_01", 18f, 12f, -20f, 6.0f, false),
                new SecretPlanetPropPlacement("ForgeSulfur_W", "Models/EnvironmentKit/Phase3/fx_crystal_sulfur_amber", "Models/Stage01Props/prop_orange_crystal_02", -18f, 12f, 25f, 5.4f, false)
            };

            return new SecretPlanetSceneSpec
            {
                PlanetId = EtherForgePlanetId,
                SceneName = EtherForgeSceneName,
                SceneAssetPath = "Assets/Scenes/" + EtherForgeSceneName + ".unity",
                LoadingMapId = "secret_forja_eter",
                DisplayNamePt = "Forja de Éter",
                DisplayNameEn = "Aether Forge",
                SubtitlePt = "Terraços Vulcânicos-Etéreos · Cadinho Estelar",
                SubtitleEn = "Volcanic-Ethereal Terraces · Star Crucible",
                LocationLabelPt = "Forja de Éter - Cadinho Secreto",
                Atmosphere = SecretPlanetAtmosphereKind.EtherForge,
                Biome = PlanetBiome.Volcanic,
                Hazard = SquadBiomeHazardKind.MagmaPulse,
                RequiredMinLevel = 72,
                PlanetTier = 3,
                SupportsPlanetaryConquestRts = true,
                UsesSharedAetherExteriorInteriorTextures = false,
                HorizonBiome = EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon,
                BgmTrackKey = "NoZero",

                ExteriorPlanetModelPath = "Models/Planets/Cosmos/planet_cosmos_19",
                ExteriorPlanetFallbackModelPath = "Models/SpaceProps/space_target_planet_beacon",
                SharedTexturePaths = new[]
                {
                    "Textures/Planets/Cosmos/planet_cosmos_19_albedo",
                    "Textures/Planets/Cosmos/planet_cosmos_19_normal",
                    "Textures/Planets/Cosmos/planet_cosmos_19_emissive"
                },
                ExteriorCavityMaskPath = "",

                TerrainLayerAlbedoPaths = new[]
                {
                    "Textures/PBR/mat_gunmetal_steel",
                    "Textures/PBR/ground_asphalt",
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/mat_crystal_energy",
                    "Textures/PBR/ground_pbr_06_liquid_aether_shallows"
                },
                TerrainLayerNormalPaths = new[]
                {
                    "Textures/PBR/mat_gunmetal_steel_normal",
                    "Textures/PBR/ground_asphalt_normal",
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/mat_crystal_energy_normal",
                    "Textures/PBR/ground_pbr_06_liquid_aether_shallows_normal"
                },
                TerrainLayerTints = new[]
                {
                    new SecretPlanetRgb(0.46f, 0.44f, 0.50f),
                    new SecretPlanetRgb(0.28f, 0.24f, 0.30f),
                    new SecretPlanetRgb(0.88f, 0.48f, 0.22f),
                    new SecretPlanetRgb(0.32f, 0.42f, 0.62f),
                    new SecretPlanetRgb(0.30f, 0.86f, 1.00f),
                    new SecretPlanetRgb(0.42f, 0.90f, 1.00f)
                },
                TerrainLayerScales = new[] { 10f, 12f, 11f, 13f, 9f, 10f },
                TerrainLayerSmoothness = new[] { 0.62f, 0.38f, 0.42f, 0.56f, 0.78f, 0.86f },

                FogColor = new SecretPlanetRgb(0.13f, 0.11f, 0.22f),
                FogDensity = 0.0021f,
                SkyColor = new SecretPlanetRgb(0.06f, 0.05f, 0.13f),
                AmbientSkyColor = new SecretPlanetRgb(0.36f, 0.46f, 0.68f),
                AmbientEquatorColor = new SecretPlanetRgb(0.42f, 0.24f, 0.19f),
                AmbientGroundColor = new SecretPlanetRgb(0.09f, 0.06f, 0.12f),
                SunColor = new SecretPlanetRgb(1.00f, 0.76f, 0.52f),
                SunIntensity = 2.15f,
                SunPitchDeg = 35f,
                SunYawDeg = -46f,
                AccentColor = new SecretPlanetRgb(0.24f, 0.88f, 1.00f),
                SecondaryAccentColor = new SecretPlanetRgb(1.00f, 0.56f, 0.20f),
                SeaOrLavaColor = new SecretPlanetRgb(0.18f, 0.62f, 0.82f),
                SeaOrLavaLevelY = -4.2f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 128f,
                SpawnX = -2f,
                SpawnZ = -25f,
                AltarX = -1f,
                AltarZ = -1f,
                AltarHeightMeters = 4.8f,
                GuardianX = 2f,
                GuardianZ = 10f,
                GuardianHeightMeters = 5.0f,
                OrbitalPortalX = -11f,
                OrbitalPortalZ = -39f,
                OrbitalPortalHeightMeters = 7.0f,
                ConquestGateX = 20f,
                ConquestGateZ = -17f,
                ConquestGateHeightMeters = 7.6f,

                AltarModelPath = "Models/EnvironmentKit/Phase3/sec_forge_plasma_crucible",
                AltarFallbackModelPath = "Models/EnvironmentKit/Phase3/sec_forge_ether_anvil_hero",
                AltarTitlePt = "Cadinho do Éter",
                AltarTitleEn = "Aether Crucible",
                AltarDescriptionPt = "O Cadinho funde plasma estelar e ferro vulcânico em ligas de alta densidade. Vença o Guardião Autômato para resgatar a carga.",
                AltarDescriptionEn = "The Crucible tempers star plasma and volcanic iron into dense alloys. Defeat the Automaton Guardian to claim its yield.",

                GuardianModelPath = "Models/Monsters/monster_iron_general",
                GuardianFallbackModelPath = "Models/Monsters/monster_abyssal_paladin",
                GuardianNamePt = "Guardião Autômato da Forja",
                GuardianNameEn = "Forge Automaton Guardian",
                GuardianRecommendedLevel = 30,
                GuardianMaxHpBase = 980,
                GuardianAtkBase = 40,

                OrbitalPortalModelPath = "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                OrbitalPortalFallbackModelPath = "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                ConquestGateModelPath = "Models/EnvironmentKit/Phase3/sec_forge_conduit_arch_4m",
                ConquestGateFallbackModelPath = "Models/TerraNova/tn_rts_archon_bastion",

                UnlocksArcanaClassId = "",
                RewardSovereigns = 4000,
                RewardCrystalDust = 220,
                RewardMetals = 420,
                RewardMinerals = 280,
                RewardOrganicMatter = 60,
                RewardXp = 1900,
                RewardJobPoints = 290,
                RewardTitlePt = "Ligas do Cadinho (+420 Metais · +220 Poeira)",
                RewardTitleEn = "Crucible Alloys (+420 Metals · +220 Dust)",

                ScenicProps = ConcatProps(arches, tanks, extras, perimeterForge)
            };
        }

        private static SecretPlanetSceneSpec BuildTronoEstrelas()
        {
            var pillars = BuildRingProps(
                "ThroneStarPillar",
                "Models/EnvironmentKit/Phase10/sec_throne_star_pillar_tall",
                "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                6, 24f, 14.0f, 15f, true);
            var obelisks = BuildRingProps(
                "ThroneCrystalObelisk",
                "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                "Models/EnvironmentKit/Phase10/sec_throne_star_pillar_tall",
                6, 48f, 11.8f, -15f, false);
            var perimeterThrone = BuildPerimeterClusterProps(
                "ThronePerimeter",
                new[]
                {
                    "Models/EnvironmentKit/Phase8/eg_flower_starlight_lotus",
                    "Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode",
                    "Models/EnvironmentKit/Phase5/mv_iridescent_crystal",
                    "Models/EnvironmentKit/Phase2/vm_tree_willow_glass",
                    "Models/EnvironmentKit/Phase8/eg_crystal_anu_prism"
                },
                16, 30f, 78f, 2.5f, 8.2f, seed: 71, excludeX: -12f, excludeZ: -42f);
            var extras = new[]
            {
                new SecretPlanetPropPlacement("ThroneZodiacFloor", "Models/EnvironmentKit/Phase10/sec_throne_zodiac_floor_4m", "Models/SpaceProps/space_sanctum_platform", 0f, 0f, 0f, 1.3f, false),
                new SecretPlanetPropPlacement("ThroneWingedGuard_W", "Models/AureaNexo/Props/prop_winged_guardian_statue", "Models/EnvironmentKit/Phase10/sec_throne_star_pillar_tall", -10f, 8f, 145f, 6.2f, true),
                new SecretPlanetPropPlacement("ThroneWingedGuard_E", "Models/AureaNexo/Props/prop_winged_guardian_statue", "Models/EnvironmentKit/Phase10/sec_throne_star_pillar_tall", 10f, 8f, -145f, 6.2f, true),
                new SecretPlanetPropPlacement("ThroneNorthArch", "Models/EnvironmentKit/Phase10/sec_throne_constellation_arch", "Models/AureaNexo/Architecture/door_cosmic_portal_arch", 0f, 26f, 0f, 13.8f, false)
            };

            return new SecretPlanetSceneSpec
            {
                PlanetId = ThroneOfStarsPlanetId,
                SceneName = ThroneOfStarsSceneName,
                SceneAssetPath = "Assets/Scenes/" + ThroneOfStarsSceneName + ".unity",
                LoadingMapId = "secret_trono_estrelas",
                DisplayNamePt = "Trono das Estrelas",
                DisplayNameEn = "Throne of Stars",
                SubtitlePt = "Cidadela Cristalina Celestial · Mundo Lendário",
                SubtitleEn = "Celestial Crystalline Citadel · Legendary World",
                LocationLabelPt = "Trono das Estrelas - Cidadela Celestial",
                Atmosphere = SecretPlanetAtmosphereKind.CelestialThrone,
                Biome = PlanetBiome.Crystalline,
                Hazard = SquadBiomeHazardKind.AetherFissure,
                RequiredMinLevel = 88,
                PlanetTier = 4,
                SupportsPlanetaryConquestRts = true,
                UsesSharedAetherExteriorInteriorTextures = false,
                HorizonBiome = EndlessHorizonBiome.DreamWorld_AstralHorizon,
                BgmTrackKey = "AureaNexo",

                ExteriorPlanetModelPath = "Models/Planets/Cosmos/planet_cosmos_25",
                ExteriorPlanetFallbackModelPath = "Models/SpaceProps/space_target_planet_beacon",
                SharedTexturePaths = new[]
                {
                    "Textures/Planets/Cosmos/planet_cosmos_25_albedo",
                    "Textures/Planets/Cosmos/planet_cosmos_25_normal",
                    "Textures/Planets/Cosmos/planet_cosmos_25_emissive"
                },
                ExteriorCavityMaskPath = "",

                TerrainLayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_pbr_01_sovereign_plaza",
                    "Textures/PBR/ground_crystal",
                    "Textures/PBR/ground_ice",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/ground_pbr_06_liquid_aether_shallows",
                    "Textures/PBR/mat_crystal_energy"
                },
                TerrainLayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_pbr_01_sovereign_plaza_normal",
                    "Textures/PBR/ground_crystal_normal",
                    "Textures/PBR/ground_ice_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/ground_pbr_06_liquid_aether_shallows_normal",
                    "Textures/PBR/mat_crystal_energy_normal"
                },
                TerrainLayerTints = new[]
                {
                    new SecretPlanetRgb(0.84f, 0.90f, 1.00f),
                    new SecretPlanetRgb(0.56f, 0.84f, 1.00f),
                    new SecretPlanetRgb(0.90f, 0.94f, 1.00f),
                    new SecretPlanetRgb(0.28f, 0.36f, 0.62f),
                    new SecretPlanetRgb(0.42f, 0.78f, 1.00f),
                    new SecretPlanetRgb(1.00f, 0.88f, 0.52f)
                },
                TerrainLayerScales = new[] { 12f, 11f, 10f, 14f, 10f, 9f },
                TerrainLayerSmoothness = new[] { 0.68f, 0.76f, 0.82f, 0.52f, 0.88f, 0.85f },

                FogColor = new SecretPlanetRgb(0.07f, 0.13f, 0.29f),
                FogDensity = 0.0016f,
                SkyColor = new SecretPlanetRgb(0.03f, 0.07f, 0.20f),
                AmbientSkyColor = new SecretPlanetRgb(0.50f, 0.68f, 0.98f),
                AmbientEquatorColor = new SecretPlanetRgb(0.50f, 0.56f, 0.76f),
                AmbientGroundColor = new SecretPlanetRgb(0.11f, 0.14f, 0.28f),
                SunColor = new SecretPlanetRgb(0.96f, 0.97f, 1.00f),
                SunIntensity = 2.28f,
                SunPitchDeg = 44f,
                SunYawDeg = -18f,
                AccentColor = new SecretPlanetRgb(0.48f, 0.88f, 1.00f),
                SecondaryAccentColor = new SecretPlanetRgb(1.00f, 0.88f, 0.46f),
                SeaOrLavaColor = new SecretPlanetRgb(0.18f, 0.46f, 0.78f),
                SeaOrLavaLevelY = -4.2f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 140f,
                SpawnX = 0f,
                SpawnZ = -28f,
                AltarX = 0f,
                AltarZ = 2f,
                AltarHeightMeters = 5.4f,
                GuardianX = 0f,
                GuardianZ = 12.5f,
                GuardianHeightMeters = 5.6f,
                OrbitalPortalX = -12f,
                OrbitalPortalZ = -42f,
                OrbitalPortalHeightMeters = 7.2f,
                ConquestGateX = 21f,
                ConquestGateZ = -20f,
                ConquestGateHeightMeters = 8.4f,

                AltarModelPath = "Models/EnvironmentKit/Phase10/sec_throne_celestial_seat",
                AltarFallbackModelPath = "Models/EnvironmentKit/Phase10/f10_convergence_throne_dais",
                AltarTitlePt = "Trono Estelar",
                AltarTitleEn = "Stellar Throne",
                AltarDescriptionPt = "O Trono das Estrelas irradia luz astral pura acima das constelações. Derrote o Sentinela Celestial para receber sua bênção.",
                AltarDescriptionEn = "The Throne of Stars radiates pure astral light above the constellations. Defeat the Celestial Sentinel to receive its blessing.",

                GuardianModelPath = "Models/Monsters/monster_eclipse_hollow_knight",
                GuardianFallbackModelPath = "Models/Monsters/monster_anu_titan",
                GuardianNamePt = "Sentinela Celestial",
                GuardianNameEn = "Celestial Sentinel",
                GuardianRecommendedLevel = 46,
                GuardianMaxHpBase = 1620,
                GuardianAtkBase = 58,

                OrbitalPortalModelPath = "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                OrbitalPortalFallbackModelPath = "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                ConquestGateModelPath = "Models/EnvironmentKit/Phase10/sec_throne_constellation_arch",
                ConquestGateFallbackModelPath = "Models/TerraNova/tn_rts_archon_bastion",

                UnlocksArcanaClassId = "",
                RewardSovereigns = 6800,
                RewardCrystalDust = 420,
                RewardMetals = 360,
                RewardMinerals = 480,
                RewardOrganicMatter = 180,
                RewardXp = 3200,
                RewardJobPoints = 480,
                RewardTitlePt = "Bênção Estelar (+6800 Soberanos · +420 Poeira)",
                RewardTitleEn = "Stellar Blessing (+6800 Sovereigns · +420 Dust)",

                ScenicProps = ConcatProps(pillars, obelisks, extras, perimeterThrone)
            };
        }
    }
}
