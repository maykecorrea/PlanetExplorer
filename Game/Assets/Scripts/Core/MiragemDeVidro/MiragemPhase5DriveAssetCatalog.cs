using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.MiragemDeVidro
{
    /// <summary>
    /// Pure C# 9.0 catalog mapping all 15 Phase 5 (Miragem de Vidro) environment kit assets
    /// (12 Google Drive assets + 2 custom Blender-sculpted hero assets + 1 Phase 1 cross-phase reuse)
    /// to their Unity <c>Resources/</c> paths. Zero UnityEngine dependency.
    /// </summary>
    public static class MiragemPhase5DriveAssetCatalog
    {
        public const string Phase5ModelsResourceRoot = "Models/EnvironmentKit/Phase5/";
        public const string Phase5TexturesResourceRoot = "Textures/EnvironmentKit/Phase5/";
        public const string Phase1ModelsResourceRoot = "Models/EnvironmentKit/Phase1/";

        private static readonly PlanetaryDriveAssetSpec[] s_all = new PlanetaryDriveAssetSpec[]
        {
            // 1. Master v5 Boss Arena FBXs (2)
            new PlanetaryDriveAssetSpec(
                "mv_boss_blindspot_mirror_arch",
                Phase5ModelsResourceRoot + "mv_boss_blindspot_mirror_arch",
                "mv_boss_blindspot_mirror_arch",
                PlanetaryDriveAssetCategory.BossArena,
                9.72f),
            new PlanetaryDriveAssetSpec(
                "mv_boss_oracle_chess_dais",
                Phase5ModelsResourceRoot + "mv_boss_oracle_chess_dais",
                "mv_boss_oracle_chess_dais",
                PlanetaryDriveAssetCategory.BossArena,
                2.50f),

            // 2. Phase 1 Drive biome exclusives mv_* (5)
            new PlanetaryDriveAssetSpec(
                "mv_tree_glass_palm",
                Phase5ModelsResourceRoot + "mv_tree_glass_palm",
                "mv_tree_glass_palm",
                PlanetaryDriveAssetCategory.Tree,
                8.00f),
            new PlanetaryDriveAssetSpec(
                "mv_mirror_oasis_cascade",
                Phase5ModelsResourceRoot + "mv_mirror_oasis_cascade",
                "mv_mirror_oasis_cascade",
                PlanetaryDriveAssetCategory.WaterBridge,
                6.27f),
            new PlanetaryDriveAssetSpec(
                "mv_crystal_turquoise_geode",
                Phase5ModelsResourceRoot + "mv_crystal_turquoise_geode",
                "mv_crystal_turquoise_geode",
                PlanetaryDriveAssetCategory.Crystal,
                4.04f),
            new PlanetaryDriveAssetSpec(
                "mv_flower_quartz_sun",
                Phase5ModelsResourceRoot + "mv_flower_quartz_sun",
                "mv_flower_quartz_sun",
                PlanetaryDriveAssetCategory.Flora,
                1.83f,
                isCustomSculpt: false,
                isSmallFlora: true),
            new PlanetaryDriveAssetSpec(
                "mv_grass_crystal_dune",
                Phase5ModelsResourceRoot + "mv_grass_crystal_dune",
                "mv_grass_crystal_dune",
                PlanetaryDriveAssetCategory.Flora,
                1.13f,
                isCustomSculpt: false,
                isSmallFlora: true),

            // 3. Additional Drive assets (5: 3 GLBs + 2 archive/cartographer FBXs)
            new PlanetaryDriveAssetSpec(
                "mv_iridescent_crystal",
                Phase5ModelsResourceRoot + "mv_iridescent_crystal",
                "Iridescent_Crystal_Cluster",
                PlanetaryDriveAssetCategory.Crystal,
                3.60f),
            new PlanetaryDriveAssetSpec(
                "mv_quiver_tree",
                Phase5ModelsResourceRoot + "mv_quiver_tree",
                "Quiver_Tree_01",
                PlanetaryDriveAssetCategory.Tree,
                6.20f),
            new PlanetaryDriveAssetSpec(
                "mv_palm_pack",
                Phase5ModelsResourceRoot + "mv_palm_pack",
                "Realistic_Palm_Tree_Pack",
                PlanetaryDriveAssetCategory.Tree,
                9.50f),
            new PlanetaryDriveAssetSpec(
                "mv_archive_bookshelf",
                Phase5ModelsResourceRoot + "mv_archive_bookshelf",
                "int_archive_bookshelf_rack",
                PlanetaryDriveAssetCategory.PropClutter,
                3.43f),
            new PlanetaryDriveAssetSpec(
                "mv_cartographer_table",
                Phase5ModelsResourceRoot + "mv_cartographer_table",
                "int_cartographer_war_table",
                PlanetaryDriveAssetCategory.PropClutter,
                1.45f),

            // 4. Custom Blender-sculpted AAA hero assets (2)
            new PlanetaryDriveAssetSpec(
                "mv_custom_liquefied_glass_dune_arch",
                Phase5ModelsResourceRoot + "mv_custom_liquefied_glass_dune_arch",
                "custom_liquefied_glass_dune_arch",
                PlanetaryDriveAssetCategory.CustomHero,
                9.00f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "mv_custom_whispering_quartz_cluster",
                Phase5ModelsResourceRoot + "mv_custom_whispering_quartz_cluster",
                "custom_whispering_quartz_cluster",
                PlanetaryDriveAssetCategory.CustomHero,
                6.50f,
                isCustomSculpt: true),

            // 5. Cross-phase reuse from Phase 1 (1 - referenced directly, NO duplicated FBX)
            new PlanetaryDriveAssetSpec(
                "mv_rock_sandstone_arch",
                Phase1ModelsResourceRoot + "mv_rock_sandstone_arch",
                "mv_rock_sandstone_arch",
                PlanetaryDriveAssetCategory.RockCliff,
                6.50f),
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
            return TryGet(id, out PlanetaryDriveAssetSpec spec) ? spec : default;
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
            return result.Count == 0 ? Array.Empty<PlanetaryDriveAssetSpec>() : result.ToArray();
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
