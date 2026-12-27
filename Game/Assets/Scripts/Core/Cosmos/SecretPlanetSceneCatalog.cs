using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Cosmos
{
    public enum SecretPlanetAtmosphereKind
    {
        AetherSanctum = 0,
        VolcanicCaldera = 1,
        DraconicCitadel = 2,
        EtherForge = 3,
        CelestialThrone = 4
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
    /// Catálogo puro C# das 5 cenas <c>.unity</c> dedicadas de Planetas Secretos:
    /// <list type="bullet">
    /// <item><c>planet_secret_aether</c> -> <c>Scene_Secret_SantuarioEter</c></item>
    /// <item><c>cosmos_planet_14</c> -> <c>Scene_Secret_OrbeObsidiana</c></item>
    /// <item><c>cosmos_planet_17</c> -> <c>Scene_Secret_NebulaDraconis</c></item>
    /// <item><c>cosmos_planet_19</c> -> <c>Scene_Secret_ForjaEter</c></item>
    /// <item><c>cosmos_planet_25</c> -> <c>Scene_Secret_TronoEstrelas</c></item>
    /// </list>
    /// Zero dependências de <c>UnityEngine</c>.
    /// </summary>
    public static class SecretPlanetSceneCatalog
    {
        public const int SecretPlanetCount = 5;

        public const string SanctuaryPlanetId = SecretPlanetBiomeRegistry.SecretPlanetId;
        public const string ObsidianOrbPlanetId = "cosmos_planet_14";
        public const string NebulaDraconisPlanetId = "cosmos_planet_17";
        public const string EtherForgePlanetId = "cosmos_planet_19";
        public const string ThroneOfStarsPlanetId = "cosmos_planet_25";

        public const string SanctuarySceneName = "Scene_Secret_SantuarioEter";
        public const string ObsidianOrbSceneName = "Scene_Secret_OrbeObsidiana";
        public const string NebulaDraconisSceneName = "Scene_Secret_NebulaDraconis";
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
        /// Amostrador determinístico puro C# de relevo para as 5 cenas secretas.
        /// Mantém platôs nivelados nos pontos de spawn, altar, guardião e portais.
        /// </summary>
        public static float SampleFloorY(SecretPlanetSceneSpec spec, float x, float z)
        {
            if (spec == null) return 0f;

            float r = (float)Math.Sqrt(x * x + z * z);
            float baseUndulation;
            switch (spec.Atmosphere)
            {
                case SecretPlanetAtmosphereKind.AetherSanctum:
                    baseUndulation = (float)(Math.Sin(x * 0.055) * Math.Cos(z * 0.055)) * 1.15f;
                    if (r > 52f) baseUndulation += (r - 52f) * 0.085f;
                    if (r > 96f) baseUndulation -= (r - 96f) * 0.28f;
                    break;
                case SecretPlanetAtmosphereKind.VolcanicCaldera:
                    baseUndulation = (float)(Math.Sin(x * 0.07 + 0.4) * Math.Cos(z * 0.065)) * 1.55f;
                    if (r > 46f && r < 92f) baseUndulation += (float)Math.Sin((r - 46f) / 46f * Math.PI) * 8.2f;
                    else if (r >= 92f) baseUndulation -= (r - 92f) * 0.26f;
                    break;
                case SecretPlanetAtmosphereKind.DraconicCitadel:
                    baseUndulation = (float)(Math.Sin(x * 0.05) * Math.Sin(z * 0.06)) * 1.6f;
                    if (r > 50f) baseUndulation += (r - 50f) * 0.11f;
                    if (r > 98f) baseUndulation -= (r - 98f) * 0.30f;
                    break;
                case SecretPlanetAtmosphereKind.EtherForge:
                    // Terraços industriais suaves em degraus
                    float radialTerrace = (r > 32f && r < 68f) ? 1.8f : (r >= 68f ? 3.8f : 0f);
                    baseUndulation = radialTerrace + (float)(Math.Cos(x * 0.08) * Math.Sin(z * 0.08)) * 0.42f;
                    if (r > 100f) baseUndulation -= (r - 100f) * 0.25f;
                    break;
                case SecretPlanetAtmosphereKind.CelestialThrone:
                    baseUndulation = (float)(Math.Sin(x * 0.045) * Math.Cos(z * 0.045)) * 0.72f;
                    if (r > 48f) baseUndulation += (float)Math.Sin((r - 48f) * 0.05) * 2.4f;
                    if (r > 96f) baseUndulation -= (r - 96f) * 0.22f;
                    break;
                default:
                    baseUndulation = 0f;
                    break;
            }

            // Nivelar suavemente a arena central e o corredor até o portal/portão
            float flatten = SmoothStep01(24f, 52f, r);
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
            float r = (float)Math.Sqrt(x * x + z * z);
            float w0 = 0f, w1 = 0f, w2 = 0f, w3 = 0f, w4 = 0f, w5 = 0f;
            float em = 0f;
            float wet = 0f;

            if (r < 22f)
            {
                w2 = 1.0f;
                em = 0.28f * (1f - r / 22f);
            }
            else if (r < 54f)
            {
                float t = (r - 22f) / 32f;
                w0 = 0.55f * (1f - t) + 0.25f;
                w1 = 0.35f * t + 0.15f;
                w2 = 0.25f * (1f - t);
                em = spec != null && spec.Atmosphere == SecretPlanetAtmosphereKind.EtherForge ? 0.32f : 0.10f;
            }
            else
            {
                w3 = 0.55f + Math.Min(0.4f, slope);
                w4 = 0.30f;
                w5 = y < -1.5f ? 0.45f : 0.08f;
                if (y < 0f) wet = Math.Min(1f, -y * 0.25f);
            }

            if (slope > 0.32f)
                w3 += (slope - 0.32f) * 2.2f;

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
                6, 20f, 10.5f, 0f, true);
            var outerSpires = BuildRingProps(
                "AetherOuterSpire",
                "Models/EnvironmentKit/Phase7/sec_aether_plasma_spire",
                "Models/SpaceProps/space_sanctum_crystal_pillar",
                6, 44f, 14.5f, 0f, false);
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

                FogColor = new SecretPlanetRgb(0.14f, 0.08f, 0.24f),
                FogDensity = 0.0020f,
                SkyColor = new SecretPlanetRgb(0.08f, 0.04f, 0.16f),
                AmbientSkyColor = new SecretPlanetRgb(0.48f, 0.32f, 0.68f),
                AmbientEquatorColor = new SecretPlanetRgb(0.36f, 0.24f, 0.44f),
                AmbientGroundColor = new SecretPlanetRgb(0.14f, 0.10f, 0.22f),
                SunColor = new SecretPlanetRgb(0.98f, 0.86f, 1.00f),
                SunIntensity = 1.68f,
                SunPitchDeg = 42f,
                SunYawDeg = -32f,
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

                ScenicProps = ConcatProps(pillars, outerSpires, extras)
            };
        }

        private static SecretPlanetSceneSpec BuildOrbeObsidiana()
        {
            var shards = BuildRingProps(
                "ObsShard",
                "Models/EnvironmentKit/Phase8/sec_obs_shard_cluster_hero",
                "Models/Stage01Props/prop_basalt_boulder",
                6, 22f, 9.2f, 0f, true);
            var boulders = BuildRingProps(
                "ObsBoulder",
                "Models/Stage01Props/prop_basalt_boulder",
                "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster",
                8, 42f, 6.8f, 15f, false);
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

                FogColor = new SecretPlanetRgb(0.24f, 0.08f, 0.05f),
                FogDensity = 0.0024f,
                SkyColor = new SecretPlanetRgb(0.14f, 0.04f, 0.03f),
                AmbientSkyColor = new SecretPlanetRgb(0.56f, 0.24f, 0.16f),
                AmbientEquatorColor = new SecretPlanetRgb(0.46f, 0.20f, 0.12f),
                AmbientGroundColor = new SecretPlanetRgb(0.18f, 0.08f, 0.06f),
                SunColor = new SecretPlanetRgb(1.00f, 0.62f, 0.36f),
                SunIntensity = 1.85f,
                SunPitchDeg = 32f,
                SunYawDeg = -48f,
                AccentColor = new SecretPlanetRgb(1.00f, 0.36f, 0.12f),
                SecondaryAccentColor = new SecretPlanetRgb(1.00f, 0.72f, 0.24f),
                SeaOrLavaColor = new SecretPlanetRgb(0.92f, 0.26f, 0.06f),
                SeaOrLavaLevelY = -3.8f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 120f,
                SpawnX = 0f,
                SpawnZ = -24f,
                AltarX = 0f,
                AltarZ = 0f,
                AltarHeightMeters = 4.6f,
                GuardianX = 0f,
                GuardianZ = 10f,
                GuardianHeightMeters = 4.8f,
                OrbitalPortalX = -10f,
                OrbitalPortalZ = -38f,
                OrbitalPortalHeightMeters = 7.0f,
                ConquestGateX = 18f,
                ConquestGateZ = -18f,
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

                ScenicProps = ConcatProps(shards, boulders, extras)
            };
        }

        private static SecretPlanetSceneSpec BuildNebulaDraconis()
        {
            var vents = BuildRingProps(
                "DracVentSpire",
                "Models/EnvironmentKit/Phase10/sec_drac_nebula_vent_spire",
                "Models/EnvironmentKit/Phase8/f8_eclipse_abyssal_wing_pillar",
                6, 23f, 12.8f, 0f, true);
            var mesas = BuildRingProps(
                "DracScaleMesa",
                "Models/EnvironmentKit/Phase10/sec_drac_floating_scale_mesa",
                "Models/Stage01Props/prop_basalt_boulder",
                5, 46f, 9.5f, 18f, false);
            var extras = new[]
            {
                new SecretPlanetPropPlacement("DracCathedralArch", "Models/EnvironmentKit/Phase10/sec_drac_ribcage_cathedral_arch", "Models/AureaNexo/Architecture/door_cosmic_portal_arch", 0f, 24f, 0f, 14.5f, false),
                new SecretPlanetPropPlacement("DracCompanionStatue", "Models/Monsters/monster_mechanical_dragon", "Models/Monsters/monster_crystal_wyvern", -16f, 16f, 145f, 5.6f, false),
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

                FogColor = new SecretPlanetRgb(0.24f, 0.09f, 0.18f),
                FogDensity = 0.0021f,
                SkyColor = new SecretPlanetRgb(0.14f, 0.04f, 0.12f),
                AmbientSkyColor = new SecretPlanetRgb(0.62f, 0.28f, 0.42f),
                AmbientEquatorColor = new SecretPlanetRgb(0.48f, 0.22f, 0.32f),
                AmbientGroundColor = new SecretPlanetRgb(0.18f, 0.08f, 0.14f),
                SunColor = new SecretPlanetRgb(1.00f, 0.70f, 0.58f),
                SunIntensity = 1.82f,
                SunPitchDeg = 35f,
                SunYawDeg = -40f,
                AccentColor = new SecretPlanetRgb(1.00f, 0.28f, 0.46f),
                SecondaryAccentColor = new SecretPlanetRgb(1.00f, 0.78f, 0.34f),
                SeaOrLavaColor = new SecretPlanetRgb(0.56f, 0.10f, 0.28f),
                SeaOrLavaLevelY = -4.0f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 120f,
                SpawnX = 0f,
                SpawnZ = -24f,
                AltarX = 0f,
                AltarZ = 0f,
                AltarHeightMeters = 4.4f,
                GuardianX = 0f,
                GuardianZ = 10.5f,
                GuardianHeightMeters = 6.2f,
                OrbitalPortalX = -10f,
                OrbitalPortalZ = -38f,
                OrbitalPortalHeightMeters = 7.2f,
                ConquestGateX = 18f,
                ConquestGateZ = -18f,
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

                ScenicProps = ConcatProps(vents, mesas, extras)
            };
        }

        private static SecretPlanetSceneSpec BuildForjaEter()
        {
            var arches = BuildRingProps(
                "ForgeConduitArch",
                "Models/EnvironmentKit/Phase3/sec_forge_conduit_arch_4m",
                "Models/TerraNova/tn_rts_ascension_pillar",
                6, 22f, 9.5f, 0f, true);
            var tanks = BuildRingProps(
                "ForgeTank",
                "Models/EnvironmentKit/Phase3/fx_industrial_tanks_kit",
                "Models/EnvironmentKit/Phase3/fx_crystal_sulfur_amber",
                4, 42f, 8.6f, 45f, false);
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

                FogColor = new SecretPlanetRgb(0.14f, 0.11f, 0.22f),
                FogDensity = 0.0022f,
                SkyColor = new SecretPlanetRgb(0.08f, 0.06f, 0.14f),
                AmbientSkyColor = new SecretPlanetRgb(0.36f, 0.44f, 0.64f),
                AmbientEquatorColor = new SecretPlanetRgb(0.44f, 0.28f, 0.24f),
                AmbientGroundColor = new SecretPlanetRgb(0.16f, 0.12f, 0.18f),
                SunColor = new SecretPlanetRgb(0.98f, 0.78f, 0.58f),
                SunIntensity = 1.76f,
                SunPitchDeg = 36f,
                SunYawDeg = -28f,
                AccentColor = new SecretPlanetRgb(0.24f, 0.88f, 1.00f),
                SecondaryAccentColor = new SecretPlanetRgb(1.00f, 0.56f, 0.20f),
                SeaOrLavaColor = new SecretPlanetRgb(0.18f, 0.62f, 0.82f),
                SeaOrLavaLevelY = -4.2f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 120f,
                SpawnX = 0f,
                SpawnZ = -24f,
                AltarX = 0f,
                AltarZ = 0f,
                AltarHeightMeters = 4.8f,
                GuardianX = 0f,
                GuardianZ = 10f,
                GuardianHeightMeters = 5.0f,
                OrbitalPortalX = -10f,
                OrbitalPortalZ = -38f,
                OrbitalPortalHeightMeters = 7.0f,
                ConquestGateX = 18f,
                ConquestGateZ = -18f,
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

                ScenicProps = ConcatProps(arches, tanks, extras)
            };
        }

        private static SecretPlanetSceneSpec BuildTronoEstrelas()
        {
            var pillars = BuildRingProps(
                "ThroneStarPillar",
                "Models/EnvironmentKit/Phase10/sec_throne_star_pillar_tall",
                "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                6, 22f, 13.5f, 0f, true);
            var obelisks = BuildRingProps(
                "ThroneCrystalObelisk",
                "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                "Models/EnvironmentKit/Phase10/sec_throne_star_pillar_tall",
                6, 44f, 11.2f, 0f, false);
            var extras = new[]
            {
                new SecretPlanetPropPlacement("ThroneZodiacFloor", "Models/EnvironmentKit/Phase10/sec_throne_zodiac_floor_4m", "Models/SpaceProps/space_sanctum_platform", 0f, 0f, 0f, 1.3f, false),
                new SecretPlanetPropPlacement("ThroneWingedGuard_W", "Models/AureaNexo/Props/prop_winged_guardian_statue", "Models/EnvironmentKit/Phase10/sec_throne_star_pillar_tall", -10f, 8f, 145f, 6.2f, true),
                new SecretPlanetPropPlacement("ThroneWingedGuard_E", "Models/AureaNexo/Props/prop_winged_guardian_statue", "Models/EnvironmentKit/Phase10/sec_throne_star_pillar_tall", 10f, 8f, -145f, 6.2f, true),
                new SecretPlanetPropPlacement("ThroneNorthArch", "Models/EnvironmentKit/Phase10/sec_throne_constellation_arch", "Models/AureaNexo/Architecture/door_cosmic_portal_arch", 0f, 24f, 0f, 13.8f, false)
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

                FogColor = new SecretPlanetRgb(0.08f, 0.14f, 0.30f),
                FogDensity = 0.0017f,
                SkyColor = new SecretPlanetRgb(0.04f, 0.08f, 0.22f),
                AmbientSkyColor = new SecretPlanetRgb(0.48f, 0.64f, 0.94f),
                AmbientEquatorColor = new SecretPlanetRgb(0.56f, 0.60f, 0.78f),
                AmbientGroundColor = new SecretPlanetRgb(0.18f, 0.22f, 0.38f),
                SunColor = new SecretPlanetRgb(0.94f, 0.96f, 1.00f),
                SunIntensity = 1.90f,
                SunPitchDeg = 46f,
                SunYawDeg = -22f,
                AccentColor = new SecretPlanetRgb(0.48f, 0.88f, 1.00f),
                SecondaryAccentColor = new SecretPlanetRgb(1.00f, 0.88f, 0.46f),
                SeaOrLavaColor = new SecretPlanetRgb(0.18f, 0.46f, 0.78f),
                SeaOrLavaLevelY = -4.2f,
                HasSeaOrLavaPlane = true,

                WorldHalfExtentMeters = 120f,
                SpawnX = 0f,
                SpawnZ = -24f,
                AltarX = 0f,
                AltarZ = 0f,
                AltarHeightMeters = 5.4f,
                GuardianX = 0f,
                GuardianZ = 10.5f,
                GuardianHeightMeters = 5.6f,
                OrbitalPortalX = -10f,
                OrbitalPortalZ = -38f,
                OrbitalPortalHeightMeters = 7.2f,
                ConquestGateX = 18f,
                ConquestGateZ = -18f,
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

                ScenicProps = ConcatProps(pillars, obelisks, extras)
            };
        }
    }
}
