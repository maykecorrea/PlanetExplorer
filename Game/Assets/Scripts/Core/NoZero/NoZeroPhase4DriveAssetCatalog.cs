using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.NoZero
{
    /// <summary>
    /// Pure C# 9.0 catalog mapping all 16 curated Phase 4 (No-Zero) environment kit assets
    /// (14 Google Drive assets + 2 custom Blender-sculpted hero assets) to Unity Resources paths.
    /// No UnityEngine dependency.
    /// </summary>
    public static class NoZeroPhase4DriveAssetCatalog
    {
        public const string ModelsResourceRoot = "Models/EnvironmentKit/Phase4/";
        public const string TexturesResourceRoot = "Textures/EnvironmentKit/Phase4/";

        private static readonly PlanetaryDriveAssetSpec[] s_all = new PlanetaryDriveAssetSpec[]
        {
            // 1. Master v5 Boss Arena landmarks (2)
            new PlanetaryDriveAssetSpec(
                "nz_boss_metronome_ring_gate",
                ModelsResourceRoot + "nz_boss_metronome_ring_gate",
                "nz_boss_metronome_ring_gate",
                PlanetaryDriveAssetCategory.BossArena,
                11.0f),
            new PlanetaryDriveAssetSpec(
                "nz_boss_loop_server_core",
                ModelsResourceRoot + "nz_boss_loop_server_core",
                "nz_boss_loop_server_core",
                PlanetaryDriveAssetCategory.BossArena,
                8.2f),

            // 2. No-Zero biome architecture, crystal, cascade & flora (6)
            new PlanetaryDriveAssetSpec(
                "nz_cave_obsidian_vault",
                ModelsResourceRoot + "nz_cave_obsidian_vault",
                "nz_cave_obsidian_vault",
                PlanetaryDriveAssetCategory.Architecture,
                9.3f),
            new PlanetaryDriveAssetSpec(
                "nz_crystal_chrono_spire",
                ModelsResourceRoot + "nz_crystal_chrono_spire",
                "nz_crystal_chrono_spire",
                PlanetaryDriveAssetCategory.Crystal,
                6.1f),
            new PlanetaryDriveAssetSpec(
                "nz_data_cascade_fall",
                ModelsResourceRoot + "nz_data_cascade_fall",
                "nz_data_cascade_fall",
                PlanetaryDriveAssetCategory.WaterBridge,
                8.6f),
            new PlanetaryDriveAssetSpec(
                "nz_flower_prism_bloom",
                ModelsResourceRoot + "nz_flower_prism_bloom",
                "nz_flower_prism_bloom",
                PlanetaryDriveAssetCategory.Flora,
                2.35f,
                isCustomSculpt: false,
                isSmallFlora: true),
            new PlanetaryDriveAssetSpec(
                "nz_grass_fiber_blades",
                ModelsResourceRoot + "nz_grass_fiber_blades",
                "nz_grass_fiber_blades",
                PlanetaryDriveAssetCategory.Flora,
                2.1f,
                isCustomSculpt: false,
                isSmallFlora: true),
            new PlanetaryDriveAssetSpec(
                "nz_tree_circuit_bonsai",
                ModelsResourceRoot + "nz_tree_circuit_bonsai",
                "nz_tree_circuit_bonsai",
                PlanetaryDriveAssetCategory.Tree,
                5.3f),

            // 3. Sci-Fi & Technology Drive kit (6)
            new PlanetaryDriveAssetSpec(
                "nz_scifi_server_rack",
                ModelsResourceRoot + "nz_scifi_server_rack",
                "Scifi_Server_Rack",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                2.4f),
            new PlanetaryDriveAssetSpec(
                "nz_scifi_holoboard",
                ModelsResourceRoot + "nz_scifi_holoboard",
                "Scifi_HoloBoard_Tactical",
                PlanetaryDriveAssetCategory.PropClutter,
                2.2f),
            new PlanetaryDriveAssetSpec(
                "nz_scifi_shield_generator",
                ModelsResourceRoot + "nz_scifi_shield_generator",
                "Scifi_Shield_Generator",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                3.2f),
            new PlanetaryDriveAssetSpec(
                "nz_scifi_portal_cyan",
                ModelsResourceRoot + "nz_scifi_portal_cyan",
                "Scifi_Portal_Cyan",
                PlanetaryDriveAssetCategory.Landmark,
                6.0f),
            new PlanetaryDriveAssetSpec(
                "nz_scifi_blast_gate",
                ModelsResourceRoot + "nz_scifi_blast_gate",
                "Scifi_Hydraulic_Blast_Gate",
                PlanetaryDriveAssetCategory.Architecture,
                4.2f),
            new PlanetaryDriveAssetSpec(
                "nz_wall_console",
                ModelsResourceRoot + "nz_wall_console",
                "Wall_Console_Industrial",
                PlanetaryDriveAssetCategory.PropClutter,
                1.8f),

            // 4. Custom Blender-sculpted AAA hero assets (2)
            new PlanetaryDriveAssetSpec(
                "nz_custom_hologram_garden_arch",
                ModelsResourceRoot + "nz_custom_hologram_garden_arch",
                "custom_hologram_garden_arch",
                PlanetaryDriveAssetCategory.CustomHero,
                8.5f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "nz_custom_solenne_acoustic_stage",
                ModelsResourceRoot + "nz_custom_solenne_acoustic_stage",
                "custom_solenne_acoustic_stage",
                PlanetaryDriveAssetCategory.CustomHero,
                5.5f,
                isCustomSculpt: true),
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
            return s_byId.TryGetValue(id, out spec);
        }

        public static PlanetaryDriveAssetSpec Get(string id)
        {
            if (TryGet(id, out PlanetaryDriveAssetSpec spec))
                return spec;
            throw new KeyNotFoundException("Unknown Phase 4 No-Zero DriveAsset id: '" + (id ?? "<null>") + "'.");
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
