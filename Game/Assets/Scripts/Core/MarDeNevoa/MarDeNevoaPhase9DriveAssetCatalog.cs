using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.MarDeNevoa
{
    /// <summary>
    /// Pure C# 9.0 catalog mapping all 19 curated Phase 9 (Mar de Nevoa Omega) environment kit assets
    /// (10 Google Drive assets + 4 custom Blender-sculpted hero assets + 5 Phase 2/7 cross-phase reuses)
    /// to Unity <c>Resources/</c> paths. Zero UnityEngine dependency.
    /// </summary>
    public static class MarDeNevoaPhase9DriveAssetCatalog
    {
        public const string ModelsResourceRoot = "Models/EnvironmentKit/Phase9/";
        public const string TexturesResourceRoot = "Textures/EnvironmentKit/Phase9/";
        public const string Phase2ModelsResourceRoot = "Models/EnvironmentKit/Phase2/";
        public const string Phase7ModelsResourceRoot = "Models/EnvironmentKit/Phase7/";

        private static readonly PlanetaryDriveAssetSpec[] s_all = new PlanetaryDriveAssetSpec[]
        {
            // 1. Master v5 Endgame FBXs (3)
            new PlanetaryDriveAssetSpec(
                "f9_corsair_prow_command_deck",
                ModelsResourceRoot + "f9_corsair_prow_command_deck",
                "f9_corsair_prow_command_deck",
                PlanetaryDriveAssetCategory.BossArena,
                9.50f),
            new PlanetaryDriveAssetSpec(
                "f9_ionic_maelstrom_mast",
                ModelsResourceRoot + "f9_ionic_maelstrom_mast",
                "f9_ionic_maelstrom_mast",
                PlanetaryDriveAssetCategory.Landmark,
                10.50f),
            new PlanetaryDriveAssetSpec(
                "f9_living_sextant_beacon",
                ModelsResourceRoot + "f9_living_sextant_beacon",
                "f9_living_sextant_beacon",
                PlanetaryDriveAssetCategory.Landmark,
                8.00f),

            // 2. Drive industrial / oceanic prop & monolith assets (7)
            new PlanetaryDriveAssetSpec(
                "f9_industrial_flood_lights",
                ModelsResourceRoot + "f9_industrial_flood_lights",
                "Industrial_Flood_Lights",
                PlanetaryDriveAssetCategory.PropClutter,
                3.60f),
            new PlanetaryDriveAssetSpec(
                "f9_industrial_hazard_barrel",
                ModelsResourceRoot + "f9_industrial_hazard_barrel",
                "Industrial_Hazard_Barrel",
                PlanetaryDriveAssetCategory.PropClutter,
                1.30f),
            new PlanetaryDriveAssetSpec(
                "f9_industrial_heavy_compressor",
                ModelsResourceRoot + "f9_industrial_heavy_compressor",
                "Industrial_Heavy_Compressor",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                3.20f),
            new PlanetaryDriveAssetSpec(
                "f9_industrial_overhead_crane",
                ModelsResourceRoot + "f9_industrial_overhead_crane",
                "Industrial_Overhead_Crane",
                PlanetaryDriveAssetCategory.Architecture,
                8.50f),
            new PlanetaryDriveAssetSpec(
                "f9_modular_industrial_pipes",
                ModelsResourceRoot + "f9_modular_industrial_pipes",
                "Modular_Industrial_Pipes",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                5.50f),
            new PlanetaryDriveAssetSpec(
                "f9_obelisk_of_xulazar",
                ModelsResourceRoot + "f9_obelisk_of_xulazar",
                "Obelisk_of_Xulazar",
                PlanetaryDriveAssetCategory.Landmark,
                11.00f),
            new PlanetaryDriveAssetSpec(
                "f9_chained_column_sconce",
                ModelsResourceRoot + "f9_chained_column_sconce",
                "int_chained_column_sconce",
                PlanetaryDriveAssetCategory.PropClutter,
                4.20f),

            // 3. Custom Blender-sculpted AAA hero assets (4)
            new PlanetaryDriveAssetSpec(
                "f9_custom_ionic_salt_reef_spire",
                ModelsResourceRoot + "f9_custom_ionic_salt_reef_spire",
                "custom_ionic_salt_reef_spire",
                PlanetaryDriveAssetCategory.CustomHero,
                11.00f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "f9_custom_wrecked_turbine_hull",
                ModelsResourceRoot + "f9_custom_wrecked_turbine_hull",
                "custom_wrecked_turbine_hull",
                PlanetaryDriveAssetCategory.CustomHero,
                10.00f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "f9_custom_refugee_cargo_pontoon",
                ModelsResourceRoot + "f9_custom_refugee_cargo_pontoon",
                "custom_refugee_cargo_pontoon",
                PlanetaryDriveAssetCategory.CustomHero,
                5.60f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "f9_custom_storm_eye_lighthouse",
                ModelsResourceRoot + "f9_custom_storm_eye_lighthouse",
                "custom_storm_eye_lighthouse",
                PlanetaryDriveAssetCategory.CustomHero,
                16.00f,
                isCustomSculpt: true),

            // 4. Cross-phase reuses from Phase 2 & Phase 7 (5 - referenced in-place, NO duplicated FBX)
            new PlanetaryDriveAssetSpec(
                "vm_ship_hull_wreck",
                Phase2ModelsResourceRoot + "vm_ship_hull_wreck",
                "vm_ship_hull_wreck",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                5.00f),
            new PlanetaryDriveAssetSpec(
                "vm_wooden_pier",
                Phase2ModelsResourceRoot + "vm_wooden_pier",
                "vm_wooden_pier",
                PlanetaryDriveAssetCategory.WaterBridge,
                3.20f),
            new PlanetaryDriveAssetSpec(
                "vm_harbor_lantern",
                Phase2ModelsResourceRoot + "vm_harbor_lantern",
                "vm_harbor_lantern",
                PlanetaryDriveAssetCategory.PropClutter,
                2.80f),
            new PlanetaryDriveAssetSpec(
                "aq_shipwreck_ribs_anchor",
                Phase2ModelsResourceRoot + "aq_shipwreck_ribs_anchor",
                "aq_shipwreck_ribs_anchor",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                4.50f),
            new PlanetaryDriveAssetSpec(
                "f7_broken_deck_walkway_4m",
                Phase7ModelsResourceRoot + "f7_broken_deck_walkway_4m",
                "f7_broken_deck_walkway_4m",
                PlanetaryDriveAssetCategory.WreckIndustrial,
                1.15f),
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
            throw new KeyNotFoundException("Unknown Phase 9 MarDeNevoa DriveAsset id: '" + (id ?? "<null>") + "'.");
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
