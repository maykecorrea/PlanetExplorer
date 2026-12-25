using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Metadata descriptor for a curated Phase 1 (Khar-Dun) AAA environment kit asset
    /// ported from the project Google Drive into Resources.
    /// Pure C# (no UnityEngine dependency).
    /// </summary>
    public sealed class Phase1DriveAssetEntry
    {
        public string Id { get; }
        public string Category { get; }
        public string ResourcesModelPath { get; }
        public string FallbackResourcesPath { get; }
        public bool IsSolidProp { get; }
        public float NominalScale { get; }
        public bool HasTextures { get; }

        public Phase1DriveAssetEntry(
            string id,
            string category,
            string resourcesModelPath,
            string fallbackResourcesPath,
            bool isSolidProp,
            float nominalScale,
            bool hasTextures)
        {
            Id = id ?? string.Empty;
            Category = category ?? string.Empty;
            ResourcesModelPath = resourcesModelPath ?? string.Empty;
            FallbackResourcesPath = fallbackResourcesPath ?? string.Empty;
            IsSolidProp = isSolidProp;
            NominalScale = nominalScale;
            HasTextures = hasTextures;
        }
    }

    /// <summary>
    /// Pure C# catalog mapping all 58 curated Phase 1 (Khar-Dun) Drive environment assets
    /// to Unity Resources paths and verified pre-existing fallback model paths.
    /// </summary>
    public static class KharDunPhase1DriveAssetCatalog
    {
        public const string ModelsResourcesRoot = "Models/EnvironmentKit/Phase1/";
        public const string TexturesResourcesRoot = "Textures/EnvironmentKit/Phase1/";

        private static readonly Phase1DriveAssetEntry[] s_entries = new Phase1DriveAssetEntry[]
        {
            // Pedras (10)
            new Phase1DriveAssetEntry("kd_canyon_cliff_01", "Pedras", ModelsResourcesRoot + "kd_canyon_cliff_01", "Models/ScenarioPhase1/cliff_namaqualand_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_canyon_cliff_02", "Pedras", ModelsResourcesRoot + "kd_canyon_cliff_02", "Models/ScenarioPhase1/cliff_namaqualand_02", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_basalt_column_wall", "Pedras", ModelsResourcesRoot + "kd_basalt_column_wall", "Models/ScenarioPhase1/cliff_coastal_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_cliff_mountainside", "Pedras", ModelsResourcesRoot + "kd_cliff_mountainside", "Models/ScenarioPhase1/cliff_namaqualand_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_layered_rock_01", "Pedras", ModelsResourcesRoot + "kd_layered_rock_01", "Models/ScenarioPhase1/quarry_rock_face_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_layered_rock_02", "Pedras", ModelsResourcesRoot + "kd_layered_rock_02", "Models/ScenarioPhase1/quarry_rock_face_02", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_rock_spire_mesa", "Pedras", ModelsResourcesRoot + "kd_rock_spire_mesa", "Models/ScenarioPhase1/rock_07", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_boulder_namaq_02", "Pedras", ModelsResourcesRoot + "kd_boulder_namaq_02", "Models/ScenarioPhase1/rock_boulder_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_boulder_namaq_05", "Pedras", ModelsResourcesRoot + "kd_boulder_namaq_05", "Models/ScenarioPhase1/rock_boulder_02", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_boulder_mossy", "Pedras", ModelsResourcesRoot + "kd_boulder_mossy", "Models/ScenarioPhase1/shore_rock_moss_set_01", true, 1.0f, true),

            // Cavernas (12)
            new Phase1DriveAssetEntry("kd_cave_arch_wide", "Cavernas", ModelsResourcesRoot + "kd_cave_arch_wide", "Models/ScenarioPhase1/ruin_vm_serpent_wall_arch", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_mountain_cave_entrance", "Cavernas", ModelsResourcesRoot + "kd_mountain_cave_entrance", "Models/ScenarioPhase1/cliff_coastal_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("cav_wall_straight_4m", "Cavernas", ModelsResourcesRoot + "cav_wall_straight_4m", "Models/ScenarioPhase1/ruin_vm_serpent_wall_straight", true, 1.0f, true),
            new Phase1DriveAssetEntry("cav_wall_corner_4m", "Cavernas", ModelsResourcesRoot + "cav_wall_corner_4m", "Models/ScenarioPhase1/ruin_vm_serpent_wall_corner", true, 1.0f, true),
            new Phase1DriveAssetEntry("cav_floor_cracked_4m", "Cavernas", ModelsResourcesRoot + "cav_floor_cracked_4m", "Models/ScenarioPhase1/rock_stone_01", false, 1.0f, true),
            new Phase1DriveAssetEntry("cav_pillar_stalactite_col", "Cavernas", ModelsResourcesRoot + "cav_pillar_stalactite_col", "Models/ScenarioPhase1/ruin_vm_serpent_pillar", true, 1.0f, true),
            new Phase1DriveAssetEntry("cav_rubble_cavein_skirt", "Cavernas", ModelsResourcesRoot + "cav_rubble_cavein_skirt", "Models/ScenarioPhase1/rock_rubble_small_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("cav_crystal_wall_vein", "Cavernas", ModelsResourcesRoot + "cav_crystal_wall_vein", "Models/Props/CrystalCluster", true, 1.0f, true),
            new Phase1DriveAssetEntry("cav_timber_mine_brace", "Cavernas", ModelsResourcesRoot + "cav_timber_mine_brace", "Models/ScenarioPhase1/quarry_wooden_ladder", true, 1.0f, true),
            new Phase1DriveAssetEntry("cav_mine_rail_straight_4m", "Cavernas", ModelsResourcesRoot + "cav_mine_rail_straight_4m", "Models/ScenarioPhase1/rock_stone_01", false, 1.0f, true),
            new Phase1DriveAssetEntry("cav_mine_cart_derailed", "Cavernas", ModelsResourcesRoot + "cav_mine_cart_derailed", "Models/Props/ore_pile_unit", true, 1.0f, true),
            new Phase1DriveAssetEntry("cav_bone_fossil_shrine", "Cavernas", ModelsResourcesRoot + "cav_bone_fossil_shrine", "Models/ScenarioPhase1/ruin_vm_serpent_altar", true, 1.0f, true),

            // Cachoeiras (1)
            new Phase1DriveAssetEntry("kd_magma_cascade_fall", "Cachoeiras", ModelsResourcesRoot + "kd_magma_cascade_fall", "Models/ScenarioPhase1/cliff_coastal_01", false, 1.0f, true),

            // Cristais (4)
            new Phase1DriveAssetEntry("kd_crystal_iridescent", "Cristais", ModelsResourcesRoot + "kd_crystal_iridescent", "Models/Props/CrystalCluster", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_crystal_violet", "Cristais", ModelsResourcesRoot + "kd_crystal_violet", "Models/Crystals/cristal_destino_03", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_crystal_anu_prism", "Cristais", ModelsResourcesRoot + "kd_crystal_anu_prism", "Models/Crystals/cristal_destino_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_crystal_amber", "Cristais", ModelsResourcesRoot + "kd_crystal_amber", "Models/Stage01Props/prop_orange_crystal_01", true, 1.0f, true),

            // Destrocos (3)
            new Phase1DriveAssetEntry("kd_colony_ship_wreck", "Destrocos", ModelsResourcesRoot + "kd_colony_ship_wreck", "Models/Props/resource_source_metals", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_crashed_scout_pod", "Destrocos", ModelsResourcesRoot + "kd_crashed_scout_pod", "Models/Props/resource_source_metals", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_ground_debris_scrap", "Destrocos", ModelsResourcesRoot + "kd_ground_debris_scrap", "Models/ScenarioPhase1/rock_rubble_small_01", false, 1.0f, true),

            // Props (13)
            new Phase1DriveAssetEntry("clt_wall_rubble_skirt_4m", "Props", ModelsResourcesRoot + "clt_wall_rubble_skirt_4m", "Models/ScenarioPhase1/rock_rubble_small_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("clt_cobble_curb_trim_4m", "Props", ModelsResourcesRoot + "clt_cobble_curb_trim_4m", "Models/ScenarioPhase1/rock_stone_01", false, 1.0f, true),
            new Phase1DriveAssetEntry("clt_explorer_camp_tent", "Props", ModelsResourcesRoot + "clt_explorer_camp_tent", "Models/ScenarioPhase1/drive_prop_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("clt_supply_barrels_crates", "Props", ModelsResourcesRoot + "clt_supply_barrels_crates", "Models/Props/treasure_chest_anu", true, 1.0f, true),
            new Phase1DriveAssetEntry("clt_wooden_supply_wagon", "Props", ModelsResourcesRoot + "clt_wooden_supply_wagon", "Models/Props/ore_pile_unit", true, 1.0f, true),
            new Phase1DriveAssetEntry("clt_battlefield_weapon_rack", "Props", ModelsResourcesRoot + "clt_battlefield_weapon_rack", "Models/ScenarioPhase1/drive_prop_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("clt_waystone_signpost", "Props", ModelsResourcesRoot + "clt_waystone_signpost", "Models/ScenarioPhase1/ruin_vm_serpent_pillar", true, 1.0f, true),
            new Phase1DriveAssetEntry("clt_iron_lantern_post", "Props", ModelsResourcesRoot + "clt_iron_lantern_post", "Models/ScenarioPhase1/ruin_vm_serpent_pillar", true, 1.0f, true),
            new Phase1DriveAssetEntry("clt_stone_well_cistern", "Props", ModelsResourcesRoot + "clt_stone_well_cistern", "Models/ScenarioPhase1/ruin_vm_serpent_altar", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_stone_fire_pit", "Props", ModelsResourcesRoot + "kd_stone_fire_pit", "Models/ScenarioPhase1/rock_rubble_small_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_dead_tree_trunk", "Props", ModelsResourcesRoot + "kd_dead_tree_trunk", "Models/Stage01Props/prop_tree_ancient_dead", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_tree_stump", "Props", ModelsResourcesRoot + "kd_tree_stump", "Models/ScenarioPhase1/veg_dead_branch_01", true, 1.0f, true),
            new Phase1DriveAssetEntry("kd_obelisk_xulazar", "Props", ModelsResourcesRoot + "kd_obelisk_xulazar", "Models/ScenarioPhase1/ruin_vm_serpent_pillar", true, 1.0f, true),

            // Ruinas (3)
            new Phase1DriveAssetEntry("eg_cave_sanctuary_arch", "Ruinas", ModelsResourcesRoot + "eg_cave_sanctuary_arch", "Models/ScenarioPhase1/ruin_vm_serpent_wall_arch", true, 1.0f, true),
            new Phase1DriveAssetEntry("eg_rock_celestial_monolith", "Ruinas", ModelsResourcesRoot + "eg_rock_celestial_monolith", "Models/ScenarioPhase1/ruin_vm_serpent_wall_tall", true, 1.0f, true),
            new Phase1DriveAssetEntry("mv_rock_sandstone_arch", "Ruinas", ModelsResourcesRoot + "mv_rock_sandstone_arch", "Models/ScenarioPhase1/ruin_vm_serpent_wall_arch", true, 1.0f, true),

            // Interiores (4)
            new Phase1DriveAssetEntry("int_ritual_altar_dais", "Interiores", ModelsResourcesRoot + "int_ritual_altar_dais", "Models/ScenarioPhase1/ruin_vm_serpent_altar", true, 1.0f, true),
            new Phase1DriveAssetEntry("int_standing_brazier_fire", "Interiores", ModelsResourcesRoot + "int_standing_brazier_fire", "Models/ScenarioPhase1/ruin_vm_serpent_pillar", true, 1.0f, true),
            new Phase1DriveAssetEntry("int_chained_column_sconce", "Interiores", ModelsResourcesRoot + "int_chained_column_sconce", "Models/ScenarioPhase1/ruin_vm_serpent_pillar", true, 1.0f, true),
            new Phase1DriveAssetEntry("int_wall_carved_4m", "Interiores", ModelsResourcesRoot + "int_wall_carved_4m", "Models/ScenarioPhase1/ruin_vm_serpent_wall_straight", true, 1.0f, true),

            // Mistico (2)
            new Phase1DriveAssetEntry("kd_sanctuary_braziers", "Mistico", ModelsResourcesRoot + "kd_sanctuary_braziers", "Models/ScenarioPhase1/ruin_vm_serpent_altar", true, 1.0f, true),
            new Phase1DriveAssetEntry("clt_mystic_amphora_candles", "Mistico", ModelsResourcesRoot + "clt_mystic_amphora_candles", "Models/Props/treasure_chest_anu", true, 1.0f, true),

            // Flora (6)
            new Phase1DriveAssetEntry("kd_grass_dry_tuft", "Flora", ModelsResourcesRoot + "kd_grass_dry_tuft", "Models/ScenarioPhase1/veg_grass_bermuda_01", false, 1.0f, true),
            new Phase1DriveAssetEntry("kd_desert_shrub_thorn", "Flora", ModelsResourcesRoot + "kd_desert_shrub_thorn", "Models/ScenarioPhase1/veg_shrub_02", false, 1.0f, true),
            new Phase1DriveAssetEntry("kd_flower_ember_lotus", "Flora", ModelsResourcesRoot + "kd_flower_ember_lotus", "Models/Stage01Props/prop_flower_alien_01", false, 1.0f, true),
            new Phase1DriveAssetEntry("kd_mushroom_cluster", "Flora", ModelsResourcesRoot + "kd_mushroom_cluster", "Models/Stage01Props/prop_mushroom_bio_01", false, 1.0f, true),
            new Phase1DriveAssetEntry("kd_flower_gazania", "Flora", ModelsResourcesRoot + "kd_flower_gazania", "Models/Stage01Props/prop_flower_alien_01", false, 1.0f, true),
            new Phase1DriveAssetEntry("kd_old_gnarled_tree", "Flora", ModelsResourcesRoot + "kd_old_gnarled_tree", "Models/ScenarioPhase1/veg_quiver_tree_01", true, 1.0f, true),
        };

        private static readonly Dictionary<string, Phase1DriveAssetEntry> s_byId = BuildIndex();
        private static readonly Dictionary<string, IReadOnlyList<Phase1DriveAssetEntry>> s_byCategory = BuildCategoryIndex();
        private static readonly IReadOnlyList<Phase1DriveAssetEntry> s_empty = Array.Empty<Phase1DriveAssetEntry>();

        public static IReadOnlyList<Phase1DriveAssetEntry> AllEntries => s_entries;

        public static bool TryGet(string id, out Phase1DriveAssetEntry entry)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                entry = null;
                return false;
            }

            return s_byId.TryGetValue(id.Trim(), out entry);
        }

        public static string GetResourcesPath(string id)
        {
            return TryGet(id, out Phase1DriveAssetEntry entry) ? entry.ResourcesModelPath : string.Empty;
        }

        public static string GetFallbackResourcesPath(string id)
        {
            return TryGet(id, out Phase1DriveAssetEntry entry) ? entry.FallbackResourcesPath : string.Empty;
        }

        public static IReadOnlyList<Phase1DriveAssetEntry> GetByCategory(string category)
        {
            if (string.IsNullOrWhiteSpace(category))
                return s_empty;

            return s_byCategory.TryGetValue(category.Trim(), out IReadOnlyList<Phase1DriveAssetEntry> list)
                ? list
                : s_empty;
        }

        private static Dictionary<string, Phase1DriveAssetEntry> BuildIndex()
        {
            var map = new Dictionary<string, Phase1DriveAssetEntry>(s_entries.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < s_entries.Length; i++)
            {
                Phase1DriveAssetEntry e = s_entries[i];
                map[e.Id] = e;
            }
            return map;
        }

        private static Dictionary<string, IReadOnlyList<Phase1DriveAssetEntry>> BuildCategoryIndex()
        {
            var buckets = new Dictionary<string, List<Phase1DriveAssetEntry>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < s_entries.Length; i++)
            {
                Phase1DriveAssetEntry e = s_entries[i];
                if (!buckets.TryGetValue(e.Category, out List<Phase1DriveAssetEntry> list))
                {
                    list = new List<Phase1DriveAssetEntry>();
                    buckets[e.Category] = list;
                }
                list.Add(e);
            }

            var result = new Dictionary<string, IReadOnlyList<Phase1DriveAssetEntry>>(buckets.Count, StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, List<Phase1DriveAssetEntry>> kv in buckets)
            {
                result[kv.Key] = kv.Value.ToArray();
            }
            return result;
        }
    }
}
