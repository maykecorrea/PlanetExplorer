using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    public enum VaelMoraDriveAssetCategory
    {
        AquaticArch,
        AquaticProp,
        Tree,
        RockCliff,
        WaterBridge,
        Flora,
        NauticalRuin
    }

    public readonly struct VaelMoraDriveAssetSpec
    {
        public readonly string Id;
        public readonly string ResourcePath;
        public readonly string DriveSourceName;
        public readonly VaelMoraDriveAssetCategory Category;
        public readonly float NominalHeightMeters;
        public readonly bool IsAquatic;

        public VaelMoraDriveAssetSpec(
            string id,
            string resourcePath,
            string driveSourceName,
            VaelMoraDriveAssetCategory category,
            float nominalHeightMeters,
            bool isAquatic)
        {
            Id = id ?? string.Empty;
            ResourcePath = resourcePath ?? string.Empty;
            DriveSourceName = driveSourceName ?? string.Empty;
            Category = category;
            NominalHeightMeters = nominalHeightMeters;
            IsAquatic = isAquatic;
        }
    }

    /// <summary>
    /// Pure C# 9.0 catalog mapping all 44 curated Phase 2 (Vael-Mora + Aquatic Mode)
    /// Google Drive 3D environment assets to Unity Resources paths.
    /// No UnityEngine dependency.
    /// </summary>
    public static class VaelMoraPhase2DriveAssetCatalog
    {
        public const string ModelsResourceRoot = "Models/EnvironmentKit/Phase2/";
        public const string TexturesResourceRoot = "Textures/EnvironmentKit/Phase2/";

        private static readonly VaelMoraDriveAssetSpec[] s_all = new VaelMoraDriveAssetSpec[]
        {
            // 1. Fase Aquatica (12)
            new VaelMoraDriveAssetSpec("aq_abyssal_hydro_pylon",     ModelsResourceRoot + "aq_abyssal_hydro_pylon",     "aq_abyssal_hydro_pylon",     VaelMoraDriveAssetCategory.AquaticProp, 4.2f,  true),
            new VaelMoraDriveAssetSpec("aq_amphora_shells_clutter",  ModelsResourceRoot + "aq_amphora_shells_clutter",  "aq_amphora_shells_clutter",  VaelMoraDriveAssetCategory.AquaticProp, 1.1f,  true),
            new VaelMoraDriveAssetSpec("aq_arch_flooded_vault",      ModelsResourceRoot + "aq_arch_flooded_vault",      "aq_arch_flooded_vault",      VaelMoraDriveAssetCategory.AquaticArch, 6.5f,  true),
            new VaelMoraDriveAssetSpec("aq_coral_reef_cluster_hero", ModelsResourceRoot + "aq_coral_reef_cluster_hero", "aq_coral_reef_cluster_hero", VaelMoraDriveAssetCategory.AquaticProp, 3.2f,  true),
            new VaelMoraDriveAssetSpec("aq_floor_coral_tile_4m",     ModelsResourceRoot + "aq_floor_coral_tile_4m",     "aq_floor_coral_tile_4m",     VaelMoraDriveAssetCategory.AquaticArch, 0.6f,  true),
            new VaelMoraDriveAssetSpec("aq_giant_clam_pearl_altar",  ModelsResourceRoot + "aq_giant_clam_pearl_altar",  "aq_giant_clam_pearl_altar",  VaelMoraDriveAssetCategory.AquaticProp, 2.4f,  true),
            new VaelMoraDriveAssetSpec("aq_hydrothermal_vent",       ModelsResourceRoot + "aq_hydrothermal_vent",       "aq_hydrothermal_vent",       VaelMoraDriveAssetCategory.AquaticProp, 3.8f,  true),
            new VaelMoraDriveAssetSpec("aq_kelp_anemone_column",     ModelsResourceRoot + "aq_kelp_anemone_column",     "aq_kelp_anemone_column",     VaelMoraDriveAssetCategory.AquaticProp, 5.5f,  true),
            new VaelMoraDriveAssetSpec("aq_shipwreck_ribs_anchor",   ModelsResourceRoot + "aq_shipwreck_ribs_anchor",   "aq_shipwreck_ribs_anchor",   VaelMoraDriveAssetCategory.AquaticProp, 3.6f,  true),
            new VaelMoraDriveAssetSpec("aq_sunken_stairs_4m",        ModelsResourceRoot + "aq_sunken_stairs_4m",        "aq_sunken_stairs_4m",        VaelMoraDriveAssetCategory.AquaticArch, 2.2f,  true),
            new VaelMoraDriveAssetSpec("aq_wall_corner_reef_4m",     ModelsResourceRoot + "aq_wall_corner_reef_4m",     "aq_wall_corner_reef_4m",     VaelMoraDriveAssetCategory.AquaticArch, 4.5f,  true),
            new VaelMoraDriveAssetSpec("aq_wall_sunken_temple_4m",   ModelsResourceRoot + "aq_wall_sunken_temple_4m",   "aq_wall_sunken_temple_4m",   VaelMoraDriveAssetCategory.AquaticArch, 4.5f,  true),

            // 2. Exclusivos Vael-Mora (6)
            new VaelMoraDriveAssetSpec("vm_cave_grotto_arch",        ModelsResourceRoot + "vm_cave_grotto_arch",        "vm_cave_grotto_arch",        VaelMoraDriveAssetCategory.RockCliff,   6.0f,  false),
            new VaelMoraDriveAssetSpec("vm_acid_waterfall_a",        ModelsResourceRoot + "vm_acid_waterfall_a",        "vm_acid_waterfall_a",        VaelMoraDriveAssetCategory.WaterBridge, 8.0f,  false),
            new VaelMoraDriveAssetSpec("vm_crystal_cluster_teal",    ModelsResourceRoot + "vm_crystal_cluster_teal",    "vm_crystal_cluster_teal",    VaelMoraDriveAssetCategory.RockCliff,   2.8f,  false),
            new VaelMoraDriveAssetSpec("vm_tree_willow_glass",       ModelsResourceRoot + "vm_tree_willow_glass",       "vm_tree_willow_glass",       VaelMoraDriveAssetCategory.Tree,        9.0f,  false),
            new VaelMoraDriveAssetSpec("vm_flower_glass_lily",       ModelsResourceRoot + "vm_flower_glass_lily",       "vm_flower_glass_lily",       VaelMoraDriveAssetCategory.Flora,       1.1f,  false),
            new VaelMoraDriveAssetSpec("vm_grass_acid_reed",         ModelsResourceRoot + "vm_grass_acid_reed",         "vm_grass_acid_reed",         VaelMoraDriveAssetCategory.Flora,       1.3f,  false),

            // 3. Arvores (4)
            new VaelMoraDriveAssetSpec("vm_willow_tree",             ModelsResourceRoot + "vm_willow_tree",             "Weeping_Willow_Tree",        VaelMoraDriveAssetCategory.Tree,        11.0f, false),
            new VaelMoraDriveAssetSpec("vm_banyan_tree",             ModelsResourceRoot + "vm_banyan_tree",             "Chinese_Banyan_Tree",        VaelMoraDriveAssetCategory.Tree,        10.5f, false),
            new VaelMoraDriveAssetSpec("vm_jacaranda_tree",          ModelsResourceRoot + "vm_jacaranda_tree",          "Jacaranda_Tree",             VaelMoraDriveAssetCategory.Tree,        9.5f,  false),
            new VaelMoraDriveAssetSpec("vm_island_tree_01",          ModelsResourceRoot + "vm_island_tree_01",          "Island_Tree_01",             VaelMoraDriveAssetCategory.Tree,        8.5f,  false),

            // 4. Falesias, Rochas, Ponte & Cachoeira (6)
            new VaelMoraDriveAssetSpec("vm_mossy_cliff_wall",        ModelsResourceRoot + "vm_mossy_cliff_wall",        "Modular_Mossy_Cliff_Wall",   VaelMoraDriveAssetCategory.RockCliff,   7.5f,  false),
            new VaelMoraDriveAssetSpec("vm_rock_moss_set",           ModelsResourceRoot + "vm_rock_moss_set",           "Rock_Moss_Set_01",           VaelMoraDriveAssetCategory.RockCliff,   2.6f,  false),
            new VaelMoraDriveAssetSpec("vm_rock_07",                 ModelsResourceRoot + "vm_rock_07",                 "Rock_07",                    VaelMoraDriveAssetCategory.RockCliff,   2.2f,  false),
            new VaelMoraDriveAssetSpec("vm_rock_09",                 ModelsResourceRoot + "vm_rock_09",                 "Rock_09",                    VaelMoraDriveAssetCategory.RockCliff,   2.4f,  false),
            new VaelMoraDriveAssetSpec("vm_mossy_arch_bridge",       ModelsResourceRoot + "vm_mossy_arch_bridge",       "Mossy_Stone_Arch_Bridge",    VaelMoraDriveAssetCategory.WaterBridge, 5.0f,  false),
            new VaelMoraDriveAssetSpec("vm_waterfall_cascade",       ModelsResourceRoot + "vm_waterfall_cascade",       "env_waterfall_cascade_a",    VaelMoraDriveAssetCategory.WaterBridge, 9.0f,  false),

            // 5. Flora & Gramineas (8)
            new VaelMoraDriveAssetSpec("vm_fern_02",                 ModelsResourceRoot + "vm_fern_02",                 "Fern_02",                    VaelMoraDriveAssetCategory.Flora,       1.0f,  false),
            new VaelMoraDriveAssetSpec("vm_fern_clump",              ModelsResourceRoot + "vm_fern_clump",              "env_grass_fern_clump",       VaelMoraDriveAssetCategory.Flora,       0.9f,  false),
            new VaelMoraDriveAssetSpec("vm_vine_hanging",            ModelsResourceRoot + "vm_vine_hanging",            "env_vine_hanging_cluster",   VaelMoraDriveAssetCategory.Flora,       3.5f,  false),
            new VaelMoraDriveAssetSpec("vm_moss_carpet",             ModelsResourceRoot + "vm_moss_carpet",             "Moss_01",                    VaelMoraDriveAssetCategory.Flora,       0.25f, false),
            new VaelMoraDriveAssetSpec("vm_flower_bio",              ModelsResourceRoot + "vm_flower_bio",              "env_flower_cluster_bio",     VaelMoraDriveAssetCategory.Flora,       0.9f,  false),
            new VaelMoraDriveAssetSpec("vm_flower_periwinkle",       ModelsResourceRoot + "vm_flower_periwinkle",       "Periwinkle_Plant",           VaelMoraDriveAssetCategory.Flora,       0.7f,  false),
            new VaelMoraDriveAssetSpec("vm_lupine_bush",             ModelsResourceRoot + "vm_lupine_bush",             "Lupine_Dense_Bush",          VaelMoraDriveAssetCategory.Flora,       1.2f,  false),
            new VaelMoraDriveAssetSpec("vm_grass_medium_01",         ModelsResourceRoot + "vm_grass_medium_01",         "Grass_Medium_01",            VaelMoraDriveAssetCategory.Flora,       0.6f,  false),

            // 6. Nautico, Ruinas & Props (8)
            new VaelMoraDriveAssetSpec("vm_wooden_pier",             ModelsResourceRoot + "vm_wooden_pier",             "Modular_Wooden_Pier",        VaelMoraDriveAssetCategory.NauticalRuin, 2.5f, false),
            new VaelMoraDriveAssetSpec("vm_sailboat_wreck",          ModelsResourceRoot + "vm_sailboat_wreck",          "Wooden_Sailboat_Gislinge",   VaelMoraDriveAssetCategory.NauticalRuin, 4.0f, false),
            new VaelMoraDriveAssetSpec("vm_harbor_lantern",          ModelsResourceRoot + "vm_harbor_lantern",          "Harbor_Ornate_Lantern",      VaelMoraDriveAssetCategory.NauticalRuin, 2.8f, false),
            new VaelMoraDriveAssetSpec("vm_rustic_lantern",          ModelsResourceRoot + "vm_rustic_lantern",          "Rustic_Harbor_Lantern",      VaelMoraDriveAssetCategory.NauticalRuin, 1.4f, false),
            new VaelMoraDriveAssetSpec("vm_ship_hull_wreck",         ModelsResourceRoot + "vm_ship_hull_wreck",         "fd_ship_hull_wreck_a",       VaelMoraDriveAssetCategory.NauticalRuin, 5.0f, false),
            new VaelMoraDriveAssetSpec("vm_astrolabe_pedestal",      ModelsResourceRoot + "vm_astrolabe_pedestal",      "clt_mystic_astrolabe_pedestal", VaelMoraDriveAssetCategory.NauticalRuin, 2.6f, false),
            new VaelMoraDriveAssetSpec("vm_drain_grate",             ModelsResourceRoot + "vm_drain_grate",             "clt_drain_grate_gutter",     VaelMoraDriveAssetCategory.NauticalRuin, 0.3f, false),
            new VaelMoraDriveAssetSpec("vm_ancient_rotunda",         ModelsResourceRoot + "vm_ancient_rotunda",         "Ancient_Marble_Rotunda",     VaelMoraDriveAssetCategory.NauticalRuin, 8.5f, false),
        };

        private static readonly Dictionary<string, VaelMoraDriveAssetSpec> s_byId = BuildIndex();
        private static readonly Dictionary<VaelMoraDriveAssetCategory, IReadOnlyList<VaelMoraDriveAssetSpec>> s_byCategory = BuildCategoryIndex();
        private static readonly IReadOnlyList<VaelMoraDriveAssetSpec> s_empty = Array.Empty<VaelMoraDriveAssetSpec>();

        public static IReadOnlyList<VaelMoraDriveAssetSpec> All => s_all;

        public static bool IsKnownId(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return false;

            return s_byId.ContainsKey(id.Trim());
        }

        public static bool TryGet(string id, out VaelMoraDriveAssetSpec spec)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                spec = default;
                return false;
            }

            return s_byId.TryGetValue(id.Trim(), out spec);
        }

        public static string GetResourcePath(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return string.Empty;

            string trimmed = id.Trim();
            if (s_byId.TryGetValue(trimmed, out VaelMoraDriveAssetSpec spec))
                return spec.ResourcePath;

            return ModelsResourceRoot + trimmed;
        }

        public static IReadOnlyList<VaelMoraDriveAssetSpec> GetByCategory(VaelMoraDriveAssetCategory category)
        {
            return s_byCategory.TryGetValue(category, out IReadOnlyList<VaelMoraDriveAssetSpec> list)
                ? list
                : s_empty;
        }

        private static Dictionary<string, VaelMoraDriveAssetSpec> BuildIndex()
        {
            var map = new Dictionary<string, VaelMoraDriveAssetSpec>(s_all.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < s_all.Length; i++)
            {
                map[s_all[i].Id] = s_all[i];
            }
            return map;
        }

        private static Dictionary<VaelMoraDriveAssetCategory, IReadOnlyList<VaelMoraDriveAssetSpec>> BuildCategoryIndex()
        {
            var buckets = new Dictionary<VaelMoraDriveAssetCategory, List<VaelMoraDriveAssetSpec>>();
            for (int i = 0; i < s_all.Length; i++)
            {
                VaelMoraDriveAssetSpec spec = s_all[i];
                if (!buckets.TryGetValue(spec.Category, out List<VaelMoraDriveAssetSpec> list))
                {
                    list = new List<VaelMoraDriveAssetSpec>();
                    buckets[spec.Category] = list;
                }
                list.Add(spec);
            }

            var result = new Dictionary<VaelMoraDriveAssetCategory, IReadOnlyList<VaelMoraDriveAssetSpec>>(buckets.Count);
            foreach (KeyValuePair<VaelMoraDriveAssetCategory, List<VaelMoraDriveAssetSpec>> kv in buckets)
            {
                result[kv.Key] = kv.Value.ToArray();
            }
            return result;
        }
    }
}
