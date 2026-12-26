using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.EclipsePerpetuo
{
    /// <summary>
    /// Pure C# 9.0 catalog mapping all 22 curated Phase 8 (Santuario do Eclipse Perpetuo) environment kit assets
    /// (19 Google Drive assets + 2 custom Blender-sculpted hero assets + 1 Phase 1 cross-phase reuse)
    /// to Unity <c>Resources/</c> paths. Zero UnityEngine dependency.
    /// </summary>
    public static class EclipsePerpetuoPhase8DriveAssetCatalog
    {
        public const string ModelsResourceRoot = "Models/EnvironmentKit/Phase8/";
        public const string TexturesResourceRoot = "Textures/EnvironmentKit/Phase8/";
        public const string Phase1ModelsResourceRoot = "Models/EnvironmentKit/Phase1/";

        private static readonly PlanetaryDriveAssetSpec[] s_all = new PlanetaryDriveAssetSpec[]
        {
            // 1. Master v5 Endgame landmarks & pillars (3)
            new PlanetaryDriveAssetSpec(
                "f8_eclipse_abyssal_wing_pillar",
                ModelsResourceRoot + "f8_eclipse_abyssal_wing_pillar",
                "f8_eclipse_abyssal_wing_pillar",
                PlanetaryDriveAssetCategory.Architecture,
                10.2f),
            new PlanetaryDriveAssetSpec(
                "f8_eclipse_solar_wing_pillar",
                ModelsResourceRoot + "f8_eclipse_solar_wing_pillar",
                "f8_eclipse_solar_wing_pillar",
                PlanetaryDriveAssetCategory.Architecture,
                10.1f),
            new PlanetaryDriveAssetSpec(
                "f8_penumbra_engine_altar",
                ModelsResourceRoot + "f8_penumbra_engine_altar",
                "f8_penumbra_engine_altar",
                PlanetaryDriveAssetCategory.BossArena,
                8.7f),

            // 2. Master v5 Secret Obsidian assets (4)
            new PlanetaryDriveAssetSpec(
                "sec_obs_crater_floor_4m",
                ModelsResourceRoot + "sec_obs_crater_floor_4m",
                "sec_obs_crater_floor_4m",
                PlanetaryDriveAssetCategory.RockCliff,
                0.87f),
            new PlanetaryDriveAssetSpec(
                "sec_obs_hex_basalt_throne",
                ModelsResourceRoot + "sec_obs_hex_basalt_throne",
                "sec_obs_hex_basalt_throne",
                PlanetaryDriveAssetCategory.Landmark,
                6.2f),
            new PlanetaryDriveAssetSpec(
                "sec_obs_monolith_gate",
                ModelsResourceRoot + "sec_obs_monolith_gate",
                "sec_obs_monolith_gate",
                PlanetaryDriveAssetCategory.Architecture,
                9.8f),
            new PlanetaryDriveAssetSpec(
                "sec_obs_shard_cluster_hero",
                ModelsResourceRoot + "sec_obs_shard_cluster_hero",
                "sec_obs_shard_cluster_hero",
                PlanetaryDriveAssetCategory.Crystal,
                7.1f),

            // 3. Master v5 Secret Glacial assets (4)
            new PlanetaryDriveAssetSpec(
                "ice_aurora_obelisk_beacon",
                ModelsResourceRoot + "ice_aurora_obelisk_beacon",
                "ice_aurora_obelisk_beacon",
                PlanetaryDriveAssetCategory.Landmark,
                9.4f),
            new PlanetaryDriveAssetSpec(
                "ice_crystal_spire_cluster",
                ModelsResourceRoot + "ice_crystal_spire_cluster",
                "ice_crystal_spire_cluster",
                PlanetaryDriveAssetCategory.Crystal,
                7.2f),
            new PlanetaryDriveAssetSpec(
                "ice_frozen_temple_ruin",
                ModelsResourceRoot + "ice_frozen_temple_ruin",
                "ice_frozen_temple_ruin",
                PlanetaryDriveAssetCategory.Architecture,
                7.4f),
            new PlanetaryDriveAssetSpec(
                "ice_glacier_arch_cavern",
                ModelsResourceRoot + "ice_glacier_arch_cavern",
                "ice_glacier_arch_cavern",
                PlanetaryDriveAssetCategory.RockCliff,
                8.6f),

            // 4. Phase 1 eg_* Drive biome exclusives & Eclipse Drive altars/braziers (8)
            new PlanetaryDriveAssetSpec(
                "eg_tree_eclipse_silhouette",
                ModelsResourceRoot + "eg_tree_eclipse_silhouette",
                "eg_tree_eclipse_silhouette",
                PlanetaryDriveAssetCategory.Tree,
                7.9f),
            new PlanetaryDriveAssetSpec(
                "eg_nebula_waterfall_a",
                ModelsResourceRoot + "eg_nebula_waterfall_a",
                "eg_nebula_waterfall_a",
                PlanetaryDriveAssetCategory.WaterBridge,
                8.4f),
            new PlanetaryDriveAssetSpec(
                "eg_crystal_anu_prism",
                ModelsResourceRoot + "eg_crystal_anu_prism",
                "eg_crystal_anu_prism",
                PlanetaryDriveAssetCategory.Crystal,
                6.4f),
            new PlanetaryDriveAssetSpec(
                "eg_flower_starlight_lotus",
                ModelsResourceRoot + "eg_flower_starlight_lotus",
                "eg_flower_starlight_lotus",
                PlanetaryDriveAssetCategory.Flora,
                2.4f,
                isCustomSculpt: false,
                isSmallFlora: true),
            new PlanetaryDriveAssetSpec(
                "eg_cave_sanctuary_arch",
                ModelsResourceRoot + "eg_cave_sanctuary_arch",
                "eg_cave_sanctuary_arch",
                PlanetaryDriveAssetCategory.RockCliff,
                9.7f),
            new PlanetaryDriveAssetSpec(
                "f8_eclipse_ritual_altar",
                ModelsResourceRoot + "f8_eclipse_ritual_altar",
                "Eclipse_Ritual_Altar",
                PlanetaryDriveAssetCategory.BossArena,
                7.6f),
            // NOTE: Eclipse_Boss_Arena folder (1MlWo-s-7vTX8yasXB8mdPKLGuQVo7res) lacked any mesh (preview.png only);
            // substituted Sanctuary_Stone_Braziers (1qGch8auNE5EcFqcIf6CXKq6tFo233q9i).
            new PlanetaryDriveAssetSpec(
                "f8_sanctuary_stone_braziers",
                ModelsResourceRoot + "f8_sanctuary_stone_braziers",
                "Sanctuary_Stone_Braziers",
                PlanetaryDriveAssetCategory.PropClutter,
                2.4f),
            new PlanetaryDriveAssetSpec(
                "f8_eclipse_demon_altar",
                ModelsResourceRoot + "f8_eclipse_demon_altar",
                "Eclipse_Demon_Altar",
                PlanetaryDriveAssetCategory.Landmark,
                5.2f),

            // 5. Custom Blender-sculpted AAA hero assets (2)
            new PlanetaryDriveAssetSpec(
                "f8_custom_solar_garden_colonnade",
                ModelsResourceRoot + "f8_custom_solar_garden_colonnade",
                "custom_solar_garden_colonnade",
                PlanetaryDriveAssetCategory.CustomHero,
                9.5f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "f8_custom_penumbra_ridge_obelisk",
                ModelsResourceRoot + "f8_custom_penumbra_ridge_obelisk",
                "custom_penumbra_ridge_obelisk",
                PlanetaryDriveAssetCategory.CustomHero,
                12.0f,
                isCustomSculpt: true),

            // 6. Cross-phase reuse from Phase 1 (1 — no duplicated FBX/texture files)
            new PlanetaryDriveAssetSpec(
                "eg_rock_celestial_monolith",
                Phase1ModelsResourceRoot + "eg_rock_celestial_monolith",
                "eg_rock_celestial_monolith",
                PlanetaryDriveAssetCategory.RockCliff,
                6.5f),
        };

        private static readonly Dictionary<string, PlanetaryDriveAssetSpec> s_byId = BuildIndex();

        public static IReadOnlyList<PlanetaryDriveAssetSpec> All => s_all;

        public static bool TryGet(string id, out PlanetaryDriveAssetSpec spec)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                spec = default;
                return false;
            }
            return s_byId.TryGetValue(id.Trim(), out spec);
        }

        public static PlanetaryDriveAssetSpec Get(string id)
        {
            if (TryGet(id, out PlanetaryDriveAssetSpec spec))
                return spec;
            throw new KeyNotFoundException("Unknown Phase 8 EclipsePerpetuo DriveAsset id: '" + (id ?? "<null>") + "'.");
        }

        public static IReadOnlyList<PlanetaryDriveAssetSpec> GetMany(params string[] ids)
        {
            if (ids == null || ids.Length == 0)
                return Array.Empty<PlanetaryDriveAssetSpec>();

            var result = new List<PlanetaryDriveAssetSpec>(ids.Length);
            for (int i = 0; i < ids.Length; i++)
            {
                if (TryGet(ids[i], out PlanetaryDriveAssetSpec spec))
                    result.Add(spec);
            }
            return result;
        }

        private static Dictionary<string, PlanetaryDriveAssetSpec> BuildIndex()
        {
            var dict = new Dictionary<string, PlanetaryDriveAssetSpec>(s_all.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < s_all.Length; i++)
            {
                PlanetaryDriveAssetSpec spec = s_all[i];
                dict[spec.Id] = spec;
            }
            return dict;
        }
    }
}
