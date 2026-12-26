using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.CoracaoAnu
{
    /// <summary>
    /// Pure C# 9.0 catalog mapping all 22 curated Phase 10 (Coracao Estilhacado de ANU) &amp;
    /// Epilogue (Porto Livre de ANU) environment kit assets (14 Google Drive assets +
    /// 4 custom Blender-sculpted hero assets + 4 Phase 2 cross-phase reuses) to Unity
    /// <c>Resources/</c> paths. Zero UnityEngine dependency.
    /// </summary>
    public static class CoracaoAnuPhase10DriveAssetCatalog
    {
        public const string ModelsResourceRoot = "Models/EnvironmentKit/Phase10/";
        public const string TexturesResourceRoot = "Textures/EnvironmentKit/Phase10/";
        public const string Phase2ModelsResourceRoot = "Models/EnvironmentKit/Phase2/";

        private static readonly PlanetaryDriveAssetSpec[] s_all = new PlanetaryDriveAssetSpec[]
        {
            // 1. Master v5 Endgame landmarks (3)
            new PlanetaryDriveAssetSpec(
                "f10_convergence_throne_dais",
                ModelsResourceRoot + "f10_convergence_throne_dais",
                "f10_convergence_throne_dais",
                PlanetaryDriveAssetCategory.BossArena,
                9.03f),
            new PlanetaryDriveAssetSpec(
                "f10_cosmic_butterfly_monument",
                ModelsResourceRoot + "f10_cosmic_butterfly_monument",
                "f10_cosmic_butterfly_monument",
                PlanetaryDriveAssetCategory.Landmark,
                8.89f),
            new PlanetaryDriveAssetSpec(
                "f10_tri_vision_temporal_arch",
                ModelsResourceRoot + "f10_tri_vision_temporal_arch",
                "f10_tri_vision_temporal_arch",
                PlanetaryDriveAssetCategory.Architecture,
                9.9f),

            // 2. Master v5 Secret Throne assets (4)
            new PlanetaryDriveAssetSpec(
                "sec_throne_celestial_seat",
                ModelsResourceRoot + "sec_throne_celestial_seat",
                "sec_throne_celestial_seat",
                PlanetaryDriveAssetCategory.Landmark,
                10.12f),
            new PlanetaryDriveAssetSpec(
                "sec_throne_constellation_arch",
                ModelsResourceRoot + "sec_throne_constellation_arch",
                "sec_throne_constellation_arch",
                PlanetaryDriveAssetCategory.Architecture,
                9.83f),
            new PlanetaryDriveAssetSpec(
                "sec_throne_star_pillar_tall",
                ModelsResourceRoot + "sec_throne_star_pillar_tall",
                "sec_throne_star_pillar_tall",
                PlanetaryDriveAssetCategory.Architecture,
                10.22f),
            new PlanetaryDriveAssetSpec(
                "sec_throne_zodiac_floor_4m",
                ModelsResourceRoot + "sec_throne_zodiac_floor_4m",
                "sec_throne_zodiac_floor_4m",
                PlanetaryDriveAssetCategory.Architecture,
                0.74f),

            // 3. Master v5 Secret Draconis assets (4)
            new PlanetaryDriveAssetSpec(
                "sec_drac_floating_scale_mesa",
                ModelsResourceRoot + "sec_drac_floating_scale_mesa",
                "sec_drac_floating_scale_mesa",
                PlanetaryDriveAssetCategory.RockCliff,
                6.49f),
            new PlanetaryDriveAssetSpec(
                "sec_drac_nebula_vent_spire",
                ModelsResourceRoot + "sec_drac_nebula_vent_spire",
                "sec_drac_nebula_vent_spire",
                PlanetaryDriveAssetCategory.Crystal,
                9.53f),
            new PlanetaryDriveAssetSpec(
                "sec_drac_ribcage_cathedral_arch",
                ModelsResourceRoot + "sec_drac_ribcage_cathedral_arch",
                "sec_drac_ribcage_cathedral_arch",
                PlanetaryDriveAssetCategory.Architecture,
                10.4f),
            new PlanetaryDriveAssetSpec(
                "sec_drac_star_egg_nest",
                ModelsResourceRoot + "sec_drac_star_egg_nest",
                "sec_drac_star_egg_nest",
                PlanetaryDriveAssetCategory.Landmark,
                4.66f),

            // 4. Drive Interior assets (3)
            new PlanetaryDriveAssetSpec(
                "f10_ritual_altar_dais",
                ModelsResourceRoot + "f10_ritual_altar_dais",
                "int_ritual_altar_dais",
                PlanetaryDriveAssetCategory.BossArena,
                2.45f),
            new PlanetaryDriveAssetSpec(
                "f10_stairs_balustrade_4m",
                ModelsResourceRoot + "f10_stairs_balustrade_4m",
                "int_stairs_balustrade_4m",
                PlanetaryDriveAssetCategory.Architecture,
                2.0f),
            new PlanetaryDriveAssetSpec(
                "f10_wall_banner_standard",
                ModelsResourceRoot + "f10_wall_banner_standard",
                "int_wall_banner_standard",
                PlanetaryDriveAssetCategory.PropClutter,
                3.81f),

            // 5. Custom Blender-sculpted AAA hero assets (4)
            new PlanetaryDriveAssetSpec(
                "f10_custom_ten_heroes_memorial_arch",
                ModelsResourceRoot + "f10_custom_ten_heroes_memorial_arch",
                "custom_ten_heroes_memorial_arch",
                PlanetaryDriveAssetCategory.CustomHero,
                12.0f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "f10_custom_golden_past_wing_obelisk",
                ModelsResourceRoot + "f10_custom_golden_past_wing_obelisk",
                "custom_golden_past_wing_obelisk",
                PlanetaryDriveAssetCategory.CustomHero,
                11.0f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "f10_custom_crystal_future_conduit",
                ModelsResourceRoot + "f10_custom_crystal_future_conduit",
                "custom_crystal_future_conduit",
                PlanetaryDriveAssetCategory.CustomHero,
                11.0f,
                isCustomSculpt: true),
            new PlanetaryDriveAssetSpec(
                "f10_custom_porto_livre_fountain_plaza",
                ModelsResourceRoot + "f10_custom_porto_livre_fountain_plaza",
                "custom_porto_livre_fountain_plaza",
                PlanetaryDriveAssetCategory.CustomHero,
                6.5f,
                isCustomSculpt: true),

            // 6. Cross-phase reuses from Phase 2 (4 — no duplicated FBX/texture files)
            new PlanetaryDriveAssetSpec(
                "vm_ancient_rotunda",
                Phase2ModelsResourceRoot + "vm_ancient_rotunda",
                "vm_ancient_rotunda",
                PlanetaryDriveAssetCategory.Architecture,
                8.5f),
            new PlanetaryDriveAssetSpec(
                "vm_wooden_pier",
                Phase2ModelsResourceRoot + "vm_wooden_pier",
                "vm_wooden_pier",
                PlanetaryDriveAssetCategory.WaterBridge,
                2.5f),
            new PlanetaryDriveAssetSpec(
                "vm_harbor_lantern",
                Phase2ModelsResourceRoot + "vm_harbor_lantern",
                "vm_harbor_lantern",
                PlanetaryDriveAssetCategory.PropClutter,
                2.8f),
            new PlanetaryDriveAssetSpec(
                "vm_banyan_tree",
                Phase2ModelsResourceRoot + "vm_banyan_tree",
                "vm_banyan_tree",
                PlanetaryDriveAssetCategory.Tree,
                10.5f),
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
            throw new KeyNotFoundException("Unknown Phase 10 CoracaoAnu DriveAsset id: '" + (id ?? "<null>") + "'.");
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
