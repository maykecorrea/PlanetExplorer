using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.FerrumIX
{
    /// <summary>
    /// Pure C# 9.0 catalog mapping all 21 Phase 3 (Ferrum-IX) environment kit assets
    /// (16 Drive assets + 2 custom Blender-sculpted hero assets + 3 Phase 1 cross-phase reuses)
    /// to their Unity <c>Resources/</c> paths. Zero UnityEngine dependency.
    /// </summary>
    public static class FerrumIXPhase3DriveAssetCatalog
    {
        public const string Phase3ModelsResourceRoot = "Models/EnvironmentKit/Phase3/";
        public const string Phase3TexturesResourceRoot = "Textures/EnvironmentKit/Phase3/";
        public const string Phase1ModelsResourceRoot = "Models/EnvironmentKit/Phase1/";

        private static readonly PlanetaryDriveAssetSpec[] s_all = new PlanetaryDriveAssetSpec[]
        {
            // 1. Boss Arena & Secret Forge Master v5 FBXs (6)
            new PlanetaryDriveAssetSpec("fx_boss_kargos_smelter_throne",    Phase3ModelsResourceRoot + "fx_boss_kargos_smelter_throne",    "fx_boss_kargos_smelter_throne",  PlanetaryDriveAssetCategory.BossArena,       7.5f, false, false),
            new PlanetaryDriveAssetSpec("fx_boss_slag_lift_platform",       Phase3ModelsResourceRoot + "fx_boss_slag_lift_platform",       "fx_boss_slag_lift_platform",     PlanetaryDriveAssetCategory.BossArena,       4.5f, false, false),
            new PlanetaryDriveAssetSpec("sec_forge_ether_anvil_hero",       Phase3ModelsResourceRoot + "sec_forge_ether_anvil_hero",       "sec_forge_ether_anvil_hero",     PlanetaryDriveAssetCategory.Landmark,        4.8f, false, false),
            new PlanetaryDriveAssetSpec("sec_forge_plasma_crucible",        Phase3ModelsResourceRoot + "sec_forge_plasma_crucible",        "sec_forge_plasma_crucible",      PlanetaryDriveAssetCategory.WreckIndustrial, 5.2f, false, false),
            new PlanetaryDriveAssetSpec("sec_forge_conduit_arch_4m",        Phase3ModelsResourceRoot + "sec_forge_conduit_arch_4m",        "sec_forge_conduit_arch_4m",      PlanetaryDriveAssetCategory.Architecture,    4.5f, false, false),
            new PlanetaryDriveAssetSpec("sec_forge_grated_deck_4m",         Phase3ModelsResourceRoot + "sec_forge_grated_deck_4m",         "sec_forge_grated_deck_4m",       PlanetaryDriveAssetCategory.Architecture,    0.5f, false, false),

            // 2. Phase 1 & Wave 4 Drive biome exclusives (6)
            new PlanetaryDriveAssetSpec("fx_cave_mine_tunnel",              Phase3ModelsResourceRoot + "fx_cave_mine_tunnel",              "fx_cave_mine_tunnel",            PlanetaryDriveAssetCategory.RockCliff,       6.2f, false, false),
            new PlanetaryDriveAssetSpec("fx_crystal_sulfur_amber",          Phase3ModelsResourceRoot + "fx_crystal_sulfur_amber",          "fx_crystal_sulfur_amber",        PlanetaryDriveAssetCategory.Crystal,         3.0f, false, false),
            new PlanetaryDriveAssetSpec("fx_pipe_slag_waterfall",           Phase3ModelsResourceRoot + "fx_pipe_slag_waterfall",           "fx_pipe_slag_waterfall",         PlanetaryDriveAssetCategory.WaterBridge,     7.8f, false, false),
            new PlanetaryDriveAssetSpec("fx_plant_ash_fern",                Phase3ModelsResourceRoot + "fx_plant_ash_fern",                "fx_plant_ash_fern",              PlanetaryDriveAssetCategory.Flora,           1.8f, false, true),
            new PlanetaryDriveAssetSpec("fx_rock_slag_cluster",             Phase3ModelsResourceRoot + "fx_rock_slag_cluster",             "fx_rock_slag_cluster",           PlanetaryDriveAssetCategory.RockCliff,       2.8f, false, false),
            new PlanetaryDriveAssetSpec("fx_ground_debris_scrap",           Phase3ModelsResourceRoot + "fx_ground_debris_scrap",           "fx_ground_debris_scrap",         PlanetaryDriveAssetCategory.PropClutter,     1.6f, false, false),

            // 3. Industrial structures & tanks from Drive GLBs (4)
            new PlanetaryDriveAssetSpec("fx_industrial_silo",               Phase3ModelsResourceRoot + "fx_industrial_silo",               "Ferrum_Industrial_Silo",         PlanetaryDriveAssetCategory.WreckIndustrial, 12.0f, false, false),
            new PlanetaryDriveAssetSpec("fx_industrial_tanks_kit",          Phase3ModelsResourceRoot + "fx_industrial_tanks_kit",          "Rusted_Industrial_Water_Tank",   PlanetaryDriveAssetCategory.WreckIndustrial, 6.8f,  false, false),
            new PlanetaryDriveAssetSpec("fx_spherical_refinery_tank",       Phase3ModelsResourceRoot + "fx_spherical_refinery_tank",       "Ferrum_Spherical_Refinery_Tank", PlanetaryDriveAssetCategory.WreckIndustrial, 10.5f, false, false),
            new PlanetaryDriveAssetSpec("fx_factory_pipe_kit",              Phase3ModelsResourceRoot + "fx_factory_pipe_kit",              "Factory_Pipe_Kit",               PlanetaryDriveAssetCategory.WreckIndustrial, 4.2f,  false, false),

            // 4. Custom Blender-sculpted AAA hero assets (2)
            new PlanetaryDriveAssetSpec("fx_custom_magnetic_ash_spire",     Phase3ModelsResourceRoot + "fx_custom_magnetic_ash_spire",     "custom_magnetic_ash_spire",      PlanetaryDriveAssetCategory.CustomHero,      10.5f, true, false),
            new PlanetaryDriveAssetSpec("fx_custom_pressure_valve_manifold", Phase3ModelsResourceRoot + "fx_custom_pressure_valve_manifold", "custom_pressure_valve_manifold", PlanetaryDriveAssetCategory.CustomHero,      7.5f,  true, false),

            // 5. Cross-phase reuse from Phase 1 (3 - no duplicated FBX/texture files)
            new PlanetaryDriveAssetSpec("kd_magma_cascade_fall",            Phase1ModelsResourceRoot + "kd_magma_cascade_fall",            "kd_magma_cascade_fall",          PlanetaryDriveAssetCategory.WaterBridge,     8.5f,  false, false),
            new PlanetaryDriveAssetSpec("kd_canyon_cliff_01",               Phase1ModelsResourceRoot + "kd_canyon_cliff_01",               "KharDun_Canyon_Cliff_01",        PlanetaryDriveAssetCategory.RockCliff,       9.0f,  false, false),
            new PlanetaryDriveAssetSpec("kd_rock_spire_mesa",               Phase1ModelsResourceRoot + "kd_rock_spire_mesa",               "kd_rock_spire_mesa",             PlanetaryDriveAssetCategory.RockCliff,       8.0f,  false, false),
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

            var list = new List<PlanetaryDriveAssetSpec>(ids.Length);
            for (int i = 0; i < ids.Length; i++)
            {
                if (TryGet(ids[i], out PlanetaryDriveAssetSpec spec))
                    list.Add(spec);
            }
            return list.Count == 0 ? Array.Empty<PlanetaryDriveAssetSpec>() : list.ToArray();
        }

        private static Dictionary<string, PlanetaryDriveAssetSpec> BuildIndex()
        {
            var map = new Dictionary<string, PlanetaryDriveAssetSpec>(s_all.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < s_all.Length; i++)
            {
                map[s_all[i].Id] = s_all[i];
            }
            return map;
        }
    }
}
