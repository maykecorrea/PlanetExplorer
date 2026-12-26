using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.FendaDestrocos
{
    /// <summary>
    /// Pure C# 9.0 catalog mapping all 19 curated Phase 7 (Fenda dos Destrocos) environment kit assets
    /// (16 Google Drive assets + 2 custom Blender-sculpted hero assets + 1 Phase 2 cross-phase reuse)
    /// to Unity <c>Resources/</c> paths. Zero UnityEngine dependency.
    /// </summary>
    public static class FendaDestrocosPhase7DriveAssetCatalog
    {
        public const string ModelsResourceRoot = "Models/EnvironmentKit/Phase7/";
        public const string TexturesResourceRoot = "Textures/EnvironmentKit/Phase7/";
        public const string Phase2ModelsResourceRoot = "Models/EnvironmentKit/Phase2/";

        private static readonly PlanetaryDriveAssetSpec[] s_all = new PlanetaryDriveAssetSpec[]
        {
            // 1. Master v5 Endgame FBXs (3)
            new PlanetaryDriveAssetSpec(
                "f7_broken_deck_walkway_4m",
                ModelsResourceRoot + "f7_broken_deck_walkway_4m",
                "f7_broken_deck_walkway_4m",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                1.15f),
            new PlanetaryDriveAssetSpec(
                "f7_dimensional_anchor_beacon",
                ModelsResourceRoot + "f7_dimensional_anchor_beacon",
                "f7_dimensional_anchor_beacon",
                PlanetaryDriveAssetCategory.Landmark,
                7.61f),
            new PlanetaryDriveAssetSpec(
                "f7_leviathan_hull_arena_arch",
                ModelsResourceRoot + "f7_leviathan_hull_arena_arch",
                "f7_leviathan_hull_arena_arch",
                PlanetaryDriveAssetCategory.BossArena,
                9.53f),

            // 2. Master v5 Secret Aether FBXs (4)
            new PlanetaryDriveAssetSpec(
                "sec_aether_archon_altar",
                ModelsResourceRoot + "sec_aether_archon_altar",
                "sec_aether_archon_altar",
                PlanetaryDriveAssetCategory.BossArena,
                7.85f),
            new PlanetaryDriveAssetSpec(
                "sec_aether_fractured_floor_4m",
                ModelsResourceRoot + "sec_aether_fractured_floor_4m",
                "sec_aether_fractured_floor_4m",
                PlanetaryDriveAssetCategory.Architecture,
                0.93f),
            new PlanetaryDriveAssetSpec(
                "sec_aether_plasma_spire",
                ModelsResourceRoot + "sec_aether_plasma_spire",
                "sec_aether_plasma_spire",
                PlanetaryDriveAssetCategory.Crystal,
                9.93f),
            new PlanetaryDriveAssetSpec(
                "sec_aether_rift_bridge_arch",
                ModelsResourceRoot + "sec_aether_rift_bridge_arch",
                "sec_aether_rift_bridge_arch",
                PlanetaryDriveAssetCategory.WaterBridge,
                6.89f),

            // 3. Phase 1/2 Drive fd_* biome exclusives (6)
            new PlanetaryDriveAssetSpec(
                "fd_crystal_rift_electric",
                ModelsResourceRoot + "fd_crystal_rift_electric",
                "fd_crystal_rift_electric",
                PlanetaryDriveAssetCategory.Crystal,
                5.42f),
            new PlanetaryDriveAssetSpec(
                "fd_ship_hull_wreck_a",
                ModelsResourceRoot + "fd_ship_hull_wreck_a",
                "fd_ship_hull_wreck_a",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                4.88f),
            new PlanetaryDriveAssetSpec(
                "fd_rock_floating_shard",
                ModelsResourceRoot + "fd_rock_floating_shard",
                "fd_rock_floating_shard",
                PlanetaryDriveAssetCategory.RockCliff,
                6.02f),
            new PlanetaryDriveAssetSpec(
                "fd_void_spore_tendril",
                ModelsResourceRoot + "fd_void_spore_tendril",
                "fd_void_spore_tendril",
                PlanetaryDriveAssetCategory.Flora,
                3.89f,
                isCustomSculpt: false,
                isSmallFlora: true),
            new PlanetaryDriveAssetSpec(
                "fd_cave_hull_corridor",
                ModelsResourceRoot + "fd_cave_hull_corridor",
                "fd_cave_hull_corridor",
                PlanetaryDriveAssetCategory.Architecture,
                6.94f),
            new PlanetaryDriveAssetSpec(
                "fd_energy_rift_bridge",
                ModelsResourceRoot + "fd_energy_rift_bridge",
                "fd_energy_rift_bridge",
                PlanetaryDriveAssetCategory.WaterBridge,
                4.82f),

            // 4. Sci-Fi Wreck / Container / Catwalk Drive GLBs (3)
            new PlanetaryDriveAssetSpec(
                "f7_colony_ship_wreck",
                ModelsResourceRoot + "f7_colony_ship_wreck",
                "Ancient_Colony_Ship_Wreck",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                6.84f),
            new PlanetaryDriveAssetSpec(
                "f7_scifi_container_epsilon",
                ModelsResourceRoot + "f7_scifi_container_epsilon",
                "Scifi_Container_Epsilon",
                PlanetaryDriveAssetCategory.PropClutter,
                4.69f),
            new PlanetaryDriveAssetSpec(
                "f7_steel_catwalk",
                ModelsResourceRoot + "f7_steel_catwalk",
                "Modular_Steel_Catwalk",
                PlanetaryDriveAssetCategory.Architecture,
                8.00f),

            // 5. Custom Blender-sculpted AAA hero assets (2)
            new PlanetaryDriveAssetSpec(
                "f7_custom_tugboat_dock_pylon",
                ModelsResourceRoot + "f7_custom_tugboat_dock_pylon",
                "custom_tugboat_dock_pylon",
                PlanetaryDriveAssetCategory.CustomHero,
                10.00f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "f7_custom_split_dreadnought_rib",
                ModelsResourceRoot + "f7_custom_split_dreadnought_rib",
                "custom_split_dreadnought_rib",
                PlanetaryDriveAssetCategory.CustomHero,
                14.00f,
                isCustomSculpt: true),

            // 6. Cross-phase reuse from Phase 2 (1 - referenced directly, NO duplicated FBX)
            new PlanetaryDriveAssetSpec(
                "vm_ship_hull_wreck",
                Phase2ModelsResourceRoot + "vm_ship_hull_wreck",
                "vm_ship_hull_wreck",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                5.00f),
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
            throw new KeyNotFoundException("Unknown Phase 7 FendaDestrocos DriveAsset id: '" + (id ?? "<null>") + "'.");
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
