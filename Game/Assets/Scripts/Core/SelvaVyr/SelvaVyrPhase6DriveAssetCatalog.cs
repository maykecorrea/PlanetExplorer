using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.SelvaVyr
{
    /// <summary>
    /// Pure C# 9.0 catalog mapping all 19 curated Phase 6 (Selva Venenosa de Vyr) environment kit assets
    /// (14 Google Drive assets + 2 custom Blender-sculpted hero assets + 3 Phase 2 cross-phase reuses)
    /// to Unity <c>Resources/</c> paths. Zero UnityEngine dependency.
    /// </summary>
    public static class SelvaVyrPhase6DriveAssetCatalog
    {
        public const string ModelsResourceRoot = "Models/EnvironmentKit/Phase6/";
        public const string TexturesResourceRoot = "Textures/EnvironmentKit/Phase6/";
        public const string Phase2ModelsResourceRoot = "Models/EnvironmentKit/Phase2/";

        private static readonly PlanetaryDriveAssetSpec[] s_all = new PlanetaryDriveAssetSpec[]
        {
            // 1. Master v5 Boss Arena landmarks (2)
            new PlanetaryDriveAssetSpec(
                "vy_boss_alchemist_dredge_rig",
                ModelsResourceRoot + "vy_boss_alchemist_dredge_rig",
                "vy_boss_alchemist_dredge_rig",
                PlanetaryDriveAssetCategory.BossArena,
                6.8f),
            new PlanetaryDriveAssetSpec(
                "vy_boss_mother_canopy_hearth",
                ModelsResourceRoot + "vy_boss_mother_canopy_hearth",
                "vy_boss_mother_canopy_hearth",
                PlanetaryDriveAssetCategory.BossArena,
                8.9f),

            // 2. Phase 1 Drive vy_* biome exclusives (6)
            new PlanetaryDriveAssetSpec(
                "vy_venom_waterfall_a",
                ModelsResourceRoot + "vy_venom_waterfall_a",
                "vy_venom_waterfall_a",
                PlanetaryDriveAssetCategory.WaterBridge,
                6.9f),
            new PlanetaryDriveAssetSpec(
                "vy_cave_root_tunnel",
                ModelsResourceRoot + "vy_cave_root_tunnel",
                "vy_cave_root_tunnel",
                PlanetaryDriveAssetCategory.RockCliff,
                6.0f),
            new PlanetaryDriveAssetSpec(
                "vy_crystal_amber_sap",
                ModelsResourceRoot + "vy_crystal_amber_sap",
                "vy_crystal_amber_sap",
                PlanetaryDriveAssetCategory.Crystal,
                5.2f),
            new PlanetaryDriveAssetSpec(
                "vy_flower_spore_lantern",
                ModelsResourceRoot + "vy_flower_spore_lantern",
                "vy_flower_spore_lantern",
                PlanetaryDriveAssetCategory.Flora,
                3.0f,
                isCustomSculpt: false,
                isSmallFlora: true),
            new PlanetaryDriveAssetSpec(
                "vy_grass_jungle_fern",
                ModelsResourceRoot + "vy_grass_jungle_fern",
                "vy_grass_jungle_fern",
                PlanetaryDriveAssetCategory.Flora,
                2.0f,
                isCustomSculpt: false,
                isSmallFlora: true),
            new PlanetaryDriveAssetSpec(
                "vy_mushroom_shelf_cluster",
                ModelsResourceRoot + "vy_mushroom_shelf_cluster",
                "vy_mushroom_shelf_cluster",
                PlanetaryDriveAssetCategory.Flora,
                3.5f,
                isCustomSculpt: false,
                isSmallFlora: true),

            // 3. Tropical & Jungle Drive assets (6)
            new PlanetaryDriveAssetSpec(
                "vy_aetheris_feathertree",
                ModelsResourceRoot + "vy_aetheris_feathertree",
                "Aetheris_Alien_Feathertree",
                PlanetaryDriveAssetCategory.Tree,
                11.0f),
            new PlanetaryDriveAssetSpec(
                "vy_tropical_plants_pack",
                ModelsResourceRoot + "vy_tropical_plants_pack",
                "Tropical_Plants_Pack_M02P",
                PlanetaryDriveAssetCategory.Flora,
                7.3f),
            new PlanetaryDriveAssetSpec(
                "vy_rock_boulder_mossy",
                ModelsResourceRoot + "vy_rock_boulder_mossy",
                "env_rock_boulder_mossy",
                PlanetaryDriveAssetCategory.RockCliff,
                2.3f),
            new PlanetaryDriveAssetSpec(
                "vy_moss_01",
                ModelsResourceRoot + "vy_moss_01",
                "Moss_01",
                PlanetaryDriveAssetCategory.Flora,
                0.45f,
                isCustomSculpt: false,
                isSmallFlora: true),
            new PlanetaryDriveAssetSpec(
                "vy_flower_cluster_bio",
                ModelsResourceRoot + "vy_flower_cluster_bio",
                "env_flower_cluster_bio",
                PlanetaryDriveAssetCategory.Flora,
                1.9f,
                isCustomSculpt: false,
                isSmallFlora: true),
            new PlanetaryDriveAssetSpec(
                "vy_mossy_stone_arch_bridge",
                ModelsResourceRoot + "vy_mossy_stone_arch_bridge",
                "Mossy_Stone_Arch_Bridge",
                PlanetaryDriveAssetCategory.WaterBridge,
                6.4f),

            // 4. Custom Blender-sculpted AAA hero assets (2)
            new PlanetaryDriveAssetSpec(
                "vy_custom_stained_glass_nursery_egg",
                ModelsResourceRoot + "vy_custom_stained_glass_nursery_egg",
                "custom_stained_glass_nursery_egg",
                PlanetaryDriveAssetCategory.CustomHero,
                6.0f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "vy_custom_canopy_root_bridge_span",
                ModelsResourceRoot + "vy_custom_canopy_root_bridge_span",
                "custom_canopy_root_bridge_span",
                PlanetaryDriveAssetCategory.CustomHero,
                5.8f,
                isCustomSculpt: true),

            // 5. Cross-phase reuse from Phase 2 (3 — no duplicated FBX/texture files)
            new PlanetaryDriveAssetSpec(
                "vm_banyan_tree",
                Phase2ModelsResourceRoot + "vm_banyan_tree",
                "vm_banyan_tree",
                PlanetaryDriveAssetCategory.Tree,
                9.5f),
            new PlanetaryDriveAssetSpec(
                "vm_vine_hanging",
                Phase2ModelsResourceRoot + "vm_vine_hanging",
                "vm_vine_hanging",
                PlanetaryDriveAssetCategory.Flora,
                4.2f),
            new PlanetaryDriveAssetSpec(
                "vm_fern_02",
                Phase2ModelsResourceRoot + "vm_fern_02",
                "vm_fern_02",
                PlanetaryDriveAssetCategory.Flora,
                1.2f,
                isCustomSculpt: false,
                isSmallFlora: true),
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
            throw new KeyNotFoundException("Unknown Phase 6 SelvaVyr DriveAsset id: '" + (id ?? "<null>") + "'.");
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
