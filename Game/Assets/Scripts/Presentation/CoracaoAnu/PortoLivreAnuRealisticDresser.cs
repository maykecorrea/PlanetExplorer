using System;
using System.Collections.Generic;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Presentation.CoracaoAnu
{
    /// <summary>
    /// Strictly idempotent DriveKit environment dresser for <b>Epilogo - Porto Livre de ANU</b>.
    /// Showcases <c>f10_custom_porto_livre_fountain_plaza</c> at the Central Plaza perimeter,
    /// <c>f10_custom_ten_heroes_memorial_arch</c> at the Memorial Garden, and the Phase 2 coastal
    /// harbor kit (<c>vm_wooden_pier</c>, <c>vm_harbor_lantern</c>, <c>vm_ancient_rotunda</c>,
    /// <c>vm_banyan_tree</c>) across the Open Quay, Survivors Village, Dante &amp; Vex Shipyard,
    /// Nyra's Mother-Canopy Garden, and Astral Pinnacle while keeping all NPCs, heroes, checkpoints,
    /// lore shrines, scenic props, avenues, and portals 100% clear with stripped colliders.
    /// </summary>
    public static class PortoLivreAnuRealisticDresser
    {
        public const string DressedRootName = "PortoLivre_DriveKit_Dressed";

        private const float DefaultEmissiveClamp = 1.65f;

        private static readonly PlanetaryDriveAssetSpec s_grassTuftSpec = new PlanetaryDriveAssetSpec(
            "env_grass_tuft_a",
            "Models/EnvironmentKit/Phase11_SharedArenas/env_grass_tuft_a",
            "env_grass_tuft_a",
            PlanetaryDriveAssetCategory.Flora,
            0.85f,
            isCustomSculpt: false,
            isSmallFlora: true);

        private static readonly PlanetaryDriveAssetSpec s_stoneWellSpec = new PlanetaryDriveAssetSpec(
            "clt_stone_well_cistern",
            "Models/EnvironmentKit/Phase11_SharedArenas/clt_stone_well_cistern",
            "clt_stone_well_cistern",
            PlanetaryDriveAssetCategory.Architecture,
            3.10f);

        private static readonly PlanetaryDriveAssetSpec s_supplyWagonSpec = new PlanetaryDriveAssetSpec(
            "clt_wooden_supply_wagon",
            "Models/EnvironmentKit/Phase11_SharedArenas/clt_wooden_supply_wagon",
            "clt_wooden_supply_wagon",
            PlanetaryDriveAssetCategory.PropClutter,
            2.65f);

        private static readonly PlanetaryDriveAssetSpec[] s_grassTuftPool = { s_grassTuftSpec };

        private struct KeepClearPoint
        {
            public float X;
            public float Z;
            public float RadiusSq;

            public KeepClearPoint(float x, float z, float radius)
            {
                X = x;
                Z = z;
                RadiusSq = radius * radius;
            }
        }

        private static KeepClearPoint[] s_keepClearPoints;

        public static void EnsureDressed(Transform worldRoot, Func<float, float, float> sampleGroundY = null)
        {
            if (worldRoot == null)
                return;

            Transform root = PlanetaryDriveKitDresserBase.EnsureChildRoot(
                worldRoot,
                DressedRootName,
                out bool alreadyExists);

            if (alreadyExists || root == null)
                return;

            EnsureKeepClearCache();

            Func<float, float, float> groundY = sampleGroundY ?? PortoLivreAnuTerrainSculptRules.SampleTerrainSculptedY;
            Func<float, float, bool> keepClear = IsKeepClear;

            DressOpenQuay(root, groundY, keepClear);
            DressCentralPlazaPerimeter(root, groundY, keepClear);
            DressMemorialGarden(root, groundY, keepClear);
            DressSurvivorsVillage(root, groundY, keepClear);
            DressShipyard(root, groundY, keepClear);
            DressNyrasMotherCanopyGarden(root, groundY, keepClear);
            DressAstralPinnacle(root, groundY, keepClear);
            DressNorthEastLighthouseHeadland(root, groundY, keepClear);
            DressSouthEastCove(root, groundY, keepClear);
        }

        // Seaward wooden pier elevation: top plank deck ~+0.5m above shoreline while pilings reach seabed (-3.5m)
        private static float HarborWaterPierY(float x, float z) => PortoLivreAnuWorldData.SeaLevelY + 0.25f;

        private static void DressOpenQuay(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_01_OpenQuay");
            if (host == null) return;

            float cx = PortoLivreAnuTerrainSculptRules.OpenQuayCenterX;
            float cz = PortoLivreAnuTerrainSculptRules.OpenQuayCenterZ;

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_wooden_pier", out PlanetaryDriveAssetSpec pier))
            {
                // Pushed seaward past coast (baseY -2.26..-2.60m <= SeaLevelY -2.2m)
                SpawnCleared(host, pier, cx - 58f, -424f, HarborWaterPierY, 180f, 3.8f, 1.55f);
                SpawnCleared(host, pier, cx + 58f, -424f, HarborWaterPierY, 180f, 3.8f, 1.55f);
                SpawnCleared(host, pier, -116f, -408f, HarborWaterPierY, 145f, 3.6f, 1.55f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                SpawnCleared(host, lantern, cx - 34f, cz - 62f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx + 34f, cz - 62f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx - 44f, cz + 18f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx + 44f, cz + 18f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                AddWarmLanternLight(host, "Light_QuayWest", cx - 34f, groundY(cx - 34f, cz - 62f) + 3.2f, cz - 62f, 2.8f, 20f);
                AddWarmLanternLight(host, "Light_QuayEast", cx + 34f, groundY(cx + 34f, cz - 62f) + 3.2f, cz - 62f, 2.8f, 20f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_ancient_rotunda", out PlanetaryDriveAssetSpec rotunda))
                SpawnCleared(host, rotunda, cx - 72f, cz + 12f, groundY, 45f, 12.0f, 0.25f);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_wall_banner_standard", out PlanetaryDriveAssetSpec banner))
            {
                SpawnCleared(host, banner, cx - 42f, cz - 28f, groundY, 0f, 5.2f, 0.05f);
                SpawnCleared(host, banner, cx + 42f, cz - 28f, groundY, 0f, 5.2f, 0.05f);
            }

            SpawnCleared(host, s_supplyWagonSpec, cx - 48f, cz - 38f, groundY, 18f, 2.70f, 0.12f);
            SpawnCleared(host, s_supplyWagonSpec, cx + 52f, cz - 42f, groundY, -22f, 2.65f, 0.12f);

            IReadOnlyList<PlanetaryDriveAssetSpec> quayLanterns = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "vm_harbor_lantern");
            ScatterAnnulusCleared(host, quayLanterns, cx, cz, 52f, 88f, 8, 110101, groundY, keepClear, 0.85f, 1.15f, 0.06f);
        }

        private static void DressCentralPlazaPerimeter(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_02_CentralPlaza");
            if (host == null) return;

            float cx = PortoLivreAnuTerrainSculptRules.CentralPlazaCenterX;
            float cz = PortoLivreAnuTerrainSculptRules.CentralPlazaCenterZ;

            // Hero showcase: f10_custom_porto_livre_fountain_plaza framing the Central Plaza perimeter
            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_porto_livre_fountain_plaza", out PlanetaryDriveAssetSpec fountain))
            {
                SpawnCleared(host, fountain, cx - 64f, cz - 58f, groundY, 45f, 6.8f, 0.14f, DefaultEmissiveClamp);
                SpawnCleared(host, fountain, cx + 64f, cz - 58f, groundY, -45f, 6.8f, 0.14f, DefaultEmissiveClamp);
                SpawnCleared(host, fountain, cx - 66f, cz + 66f, groundY, 135f, 6.5f, 0.14f, DefaultEmissiveClamp);
                SpawnCleared(host, fountain, cx + 66f, cz + 66f, groundY, -135f, 6.5f, 0.14f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_ancient_rotunda", out PlanetaryDriveAssetSpec rotunda))
            {
                SpawnCleared(host, rotunda, cx + 96f, cz - 64f, groundY, -135f, 13.8f, 0.25f);
                SpawnCleared(host, rotunda, cx - 98f, cz - 68f, groundY, 135f, 13.2f, 0.25f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyan))
            {
                // Shifted off the |z|<18m EW avenue corridor (was ±92, +14 -> culled!)
                SpawnCleared(host, banyan, cx - 88f, cz + 28f, groundY, 30f, 12.8f, 0.25f);
                SpawnCleared(host, banyan, cx + 88f, cz + 28f, groundY, -45f, 12.8f, 0.25f);
                SpawnCleared(host, banyan, cx - 44f, cz + 88f, groundY, 120f, 11.6f, 0.25f);
                SpawnCleared(host, banyan, cx + 44f, cz + 88f, groundY, -110f, 11.6f, 0.25f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                float[] angs = { 22f, 68f, 112f, 158f, 202f, 248f, 292f, 338f };
                for (int i = 0; i < angs.Length; i++)
                    SpawnRimCleared(host, lantern, cx, cz, 52f, angs[i], groundY, faceCenter: true, 3.8f, 0.05f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec balustrade))
            {
                SpawnCleared(host, balustrade, cx - 48f, cz - 82f, groundY, 0f, 2.1f, 0.06f);
                SpawnCleared(host, balustrade, cx + 48f, cz - 82f, groundY, 0f, 2.1f, 0.06f);
                SpawnCleared(host, balustrade, cx - 48f, cz + 82f, groundY, 0f, 2.1f, 0.06f);
                SpawnCleared(host, balustrade, cx + 48f, cz + 82f, groundY, 0f, 2.1f, 0.06f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> plazaTrees = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "vm_banyan_tree", "vm_harbor_lantern");
            ScatterAnnulusCleared(host, plazaTrees, cx, cz, 112f, 152f, 12, 110201, groundY, keepClear, 0.85f, 1.25f, 0.20f);
            ScatterAnnulusCleared(host, s_grassTuftPool, cx, cz, 54f, 118f, 26, 110211, groundY, keepClear, 0.75f, 1.35f, 0.06f, new Color(0.92f, 1.00f, 0.88f, 1f));
        }

        private static void DressMemorialGarden(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_03_MemorialGarden");
            if (host == null) return;

            float cx = PortoLivreAnuTerrainSculptRules.MemorialGardenCenterX;
            float cz = PortoLivreAnuTerrainSculptRules.MemorialGardenCenterZ;

            // Hero showcase: f10_custom_ten_heroes_memorial_arch framing the Stone Memorial Garden
            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_ten_heroes_memorial_arch", out PlanetaryDriveAssetSpec memorialArch))
            {
                SpawnCleared(host, memorialArch, cx + 38f, cz - 46f, groundY, -35f, 12.6f, 0.18f, DefaultEmissiveClamp);
                SpawnCleared(host, memorialArch, cx - 46f, cz + 46f, groundY, 135f, 11.8f, 0.18f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyan))
            {
                SpawnCleared(host, banyan, cx - 72f, cz + 26f, groundY, 15f, 14.0f, 0.28f);
                SpawnCleared(host, banyan, cx + 62f, cz + 44f, groundY, -55f, 13.0f, 0.28f);
                SpawnCleared(host, banyan, cx - 68f, cz - 58f, groundY, 85f, 12.5f, 0.28f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_zodiac_floor_4m", out PlanetaryDriveAssetSpec zodiac))
            {
                SpawnCleared(host, zodiac, cx - 22f, cz + 28f, groundY, 0f, 0.5f, 0.08f);
                SpawnCleared(host, zodiac, cx + 22f, cz + 28f, groundY, 0f, 0.5f, 0.08f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                SpawnRimCleared(host, lantern, cx, cz, 48f, 35f, groundY, faceCenter: true, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnRimCleared(host, lantern, cx, cz, 48f, 145f, groundY, faceCenter: true, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnRimCleared(host, lantern, cx, cz, 48f, 235f, groundY, faceCenter: true, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnRimCleared(host, lantern, cx, cz, 48f, 315f, groundY, faceCenter: true, 3.8f, 0.05f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec balustrade))
            {
                SpawnCleared(host, balustrade, cx - 18f, cz + 64f, groundY, 0f, 2.1f, 0.06f);
                SpawnCleared(host, balustrade, cx + 18f, cz + 64f, groundY, 0f, 2.1f, 0.06f);
            }

            ScatterAnnulusCleared(host, s_grassTuftPool, cx, cz, 34f, 86f, 24, 110311, groundY, keepClear, 0.80f, 1.40f, 0.06f, new Color(0.90f, 1.00f, 0.86f, 1f));
        }

        private static void DressSurvivorsVillage(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_04_SurvivorsVillage");
            if (host == null) return;

            float cx = PortoLivreAnuTerrainSculptRules.SurvivorsVillageCenterX;
            float cz = PortoLivreAnuTerrainSculptRules.SurvivorsVillageCenterZ;

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_ancient_rotunda", out PlanetaryDriveAssetSpec rotunda))
                SpawnCleared(host, rotunda, cx + 26f, cz + 72f, groundY, 180f, 12.6f, 0.25f);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_porto_livre_fountain_plaza", out PlanetaryDriveAssetSpec fountain))
                SpawnCleared(host, fountain, cx + 16f, cz - 46f, groundY, 20f, 5.4f, 0.12f, DefaultEmissiveClamp);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_wooden_pier", out PlanetaryDriveAssetSpec pier))
            {
                // Pushed seaward past western coast (baseY -2.40..-2.53m <= SeaLevelY -2.2m) & outside DockedShip_West KeepClear (30.6m)
                SpawnCleared(host, pier, -428f, cz - 56f, HarborWaterPierY, 90f, 3.8f, 1.55f);
                SpawnCleared(host, pier, -428f, cz + 38f, HarborWaterPierY, 90f, 3.8f, 1.55f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyan))
            {
                SpawnCleared(host, banyan, cx - 58f, cz - 72f, groundY, 45f, 13.4f, 0.28f);
                SpawnCleared(host, banyan, cx - 58f, cz + 84f, groundY, 135f, 12.6f, 0.28f);
                SpawnCleared(host, banyan, cx + 48f, cz - 82f, groundY, -30f, 11.8f, 0.28f);
            }

            SpawnRimCleared(host, s_stoneWellSpec, cx, cz, 48f, 42f, groundY, faceCenter: true, 3.15f, 0.14f);
            SpawnRimCleared(host, s_stoneWellSpec, cx, cz, 54f, 228f, groundY, faceCenter: true, 3.10f, 0.14f);
            SpawnCleared(host, s_supplyWagonSpec, cx + 38f, cz + 42f, groundY, 14f, 2.65f, 0.12f);
            SpawnCleared(host, s_supplyWagonSpec, cx - 36f, cz - 48f, groundY, -110f, 2.70f, 0.12f);

            IReadOnlyList<PlanetaryDriveAssetSpec> villageLanterns = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "vm_harbor_lantern");
            ScatterAnnulusCleared(host, villageLanterns, cx, cz, 46f, 92f, 10, 110401, groundY, keepClear, 0.85f, 1.15f, 0.06f);
            ScatterAnnulusCleared(host, s_grassTuftPool, cx, cz, 38f, 92f, 22, 110411, groundY, keepClear, 0.75f, 1.35f, 0.06f, new Color(0.92f, 1.00f, 0.86f, 1f));
        }

        private static void DressShipyard(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_05_DanteVexShipyard");
            if (host == null) return;

            float cx = PortoLivreAnuTerrainSculptRules.ShipyardCenterX;
            float cz = PortoLivreAnuTerrainSculptRules.ShipyardCenterZ;

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_wooden_pier", out PlanetaryDriveAssetSpec pier))
            {
                // Pushed seaward past eastern coast (baseY -2.56..-2.66m <= SeaLevelY -2.2m) & outside DockedShip_East KeepClear (30.6m)
                SpawnCleared(host, pier, 428f, cz - 48f, HarborWaterPierY, -90f, 4.0f, 1.55f);
                SpawnCleared(host, pier, 428f, cz + 48f, HarborWaterPierY, -90f, 4.0f, 1.55f);
                SpawnCleared(host, pier, 418f, -110f, HarborWaterPierY, -115f, 3.8f, 1.55f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                SpawnCleared(host, lantern, cx - 54f, cz - 32f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx - 54f, cz + 32f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx + 82f, cz - 54f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx + 82f, cz + 54f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_wall_banner_standard", out PlanetaryDriveAssetSpec banner))
            {
                SpawnCleared(host, banner, cx - 42f, cz - 58f, groundY, 0f, 5.4f, 0.05f);
                SpawnCleared(host, banner, cx - 42f, cz + 58f, groundY, 180f, 5.4f, 0.05f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec balustrade))
            {
                SpawnCleared(host, balustrade, cx + 22f, cz - 64f, groundY, 0f, 2.2f, 0.06f);
                SpawnCleared(host, balustrade, cx + 22f, cz + 64f, groundY, 0f, 2.2f, 0.06f);
            }

            SpawnCleared(host, s_supplyWagonSpec, cx - 34f, cz - 42f, groundY, 10f, 2.75f, 0.12f);
            SpawnCleared(host, s_supplyWagonSpec, cx + 48f, cz + 44f, groundY, -165f, 2.70f, 0.12f);

            IReadOnlyList<PlanetaryDriveAssetSpec> yardExtras = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "vm_banyan_tree", "vm_harbor_lantern");
            ScatterAnnulusCleared(host, yardExtras, cx, cz, 82f, 126f, 8, 110501, groundY, keepClear, 0.85f, 1.20f, 0.18f);
        }

        private static void DressNyrasMotherCanopyGarden(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_06_NyrasMotherCanopyGarden");
            if (host == null) return;

            float cx = PortoLivreAnuTerrainSculptRules.NyraGardenCenterX;
            float cz = PortoLivreAnuTerrainSculptRules.NyraGardenCenterZ;
            Color lushTint = new Color(0.86f, 1.00f, 0.88f, 1f);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyan))
            {
                SpawnCleared(host, banyan, cx - 54f, cz - 46f, groundY, 12f, 15.6f, 0.30f, -1f, lushTint);
                SpawnCleared(host, banyan, cx + 52f, cz - 38f, groundY, -65f, 14.2f, 0.30f, -1f, lushTint);
                SpawnCleared(host, banyan, cx - 42f, cz + 56f, groundY, 125f, 13.8f, 0.30f, -1f, lushTint);
                SpawnCleared(host, banyan, cx + 58f, cz + 38f, groundY, -145f, 13.2f, 0.30f, -1f, lushTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_porto_livre_fountain_plaza", out PlanetaryDriveAssetSpec fountain))
                SpawnCleared(host, fountain, cx + 16f, cz + 18f, groundY, 0f, 5.8f, 0.12f, DefaultEmissiveClamp, lushTint);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_golden_past_wing_obelisk", out PlanetaryDriveAssetSpec sundial))
                SpawnCleared(host, sundial, cx - 64f, cz + 4f, groundY, 65f, 10.6f, 0.18f, DefaultEmissiveClamp);

            IReadOnlyList<PlanetaryDriveAssetSpec> gardenFlora = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "vm_banyan_tree", "vm_harbor_lantern");
            ScatterAnnulusCleared(host, gardenFlora, cx, cz, 56f, 108f, 10, 110601, groundY, keepClear, 0.80f, 1.25f, 0.18f, lushTint);
            ScatterAnnulusCleared(host, s_grassTuftPool, cx, cz, 32f, 96f, 28, 110611, groundY, keepClear, 0.80f, 1.45f, 0.06f, lushTint);
        }

        private static void DressAstralPinnacle(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_07_AstralPinnacle");
            if (host == null) return;

            float cx = PortoLivreAnuTerrainSculptRules.AstralPinnacleCenterX;
            float cz = PortoLivreAnuTerrainSculptRules.AstralPinnacleCenterZ;

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_cosmic_butterfly_monument", out PlanetaryDriveAssetSpec butterfly))
                SpawnCleared(host, butterfly, cx, cz + 54f, groundY, 180f, 14.2f, 0.35f, DefaultEmissiveClamp);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_crystal_future_conduit", out PlanetaryDriveAssetSpec conduit))
            {
                SpawnCleared(host, conduit, cx - 62f, cz + 18f, groundY, 70f, 11.4f, 0.20f, DefaultEmissiveClamp);
                SpawnCleared(host, conduit, cx + 62f, cz + 18f, groundY, -70f, 11.4f, 0.20f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_constellation_arch", out PlanetaryDriveAssetSpec constArch))
            {
                SpawnCleared(host, constArch, cx - 54f, cz - 26f, groundY, 45f, 11.8f, 0.22f, DefaultEmissiveClamp);
                SpawnCleared(host, constArch, cx + 54f, cz - 26f, groundY, -45f, 11.8f, 0.22f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_star_pillar_tall", out PlanetaryDriveAssetSpec pillar))
            {
                SpawnRimCleared(host, pillar, cx, cz, 72f, 15f, groundY, true, 13.8f, 0.35f, DefaultEmissiveClamp);
                SpawnRimCleared(host, pillar, cx, cz, 72f, 65f, groundY, true, 14.2f, 0.35f, DefaultEmissiveClamp);
                SpawnRimCleared(host, pillar, cx, cz, 72f, 115f, groundY, true, 14.2f, 0.35f, DefaultEmissiveClamp);
                SpawnRimCleared(host, pillar, cx, cz, 72f, 165f, groundY, true, 13.8f, 0.35f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                SpawnCleared(host, lantern, cx - 24f, cz - 46f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx + 24f, cz - 46f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx - 32f, cz + 42f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx + 32f, cz + 42f, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec balustrade))
            {
                SpawnCleared(host, balustrade, cx - 38f, cz - 54f, groundY, 0f, 2.1f, 0.06f);
                SpawnCleared(host, balustrade, cx + 38f, cz - 54f, groundY, 0f, 2.1f, 0.06f);
            }
        }

        /// <summary>
        /// NE headland overlook (225, 245) &amp; outer bluff (295, 185):
        /// Sunset lighthouse beacon tower, overlook pavilion, banyan grove, and warm amber lanterns.
        /// </summary>
        private static void DressNorthEastLighthouseHeadland(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_08_NE_LighthouseHeadland");
            if (host == null) return;

            const float lx = 225f;
            const float lz = 245f;
            Color sunsetTint = new Color(1.00f, 0.88f, 0.72f, 1f);

            // Tall lighthouse / overlook spire crowning the NE headland bluff
            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_golden_past_wing_obelisk", out PlanetaryDriveAssetSpec beacon))
            {
                SpawnCleared(host, beacon, lx, lz, groundY, -135f, 19.5f, 0.45f, DefaultEmissiveClamp, sunsetTint);
                AddWarmLanternLight(host, "Light_NE_LighthouseBeacon", lx, groundY(lx, lz) + 17.5f, lz, 4.6f, 52f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_ancient_rotunda", out PlanetaryDriveAssetSpec rotunda))
                SpawnCleared(host, rotunda, 206f, 202f, groundY, -135f, 11.8f, 0.30f, -1f, sunsetTint);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyan))
            {
                SpawnCleared(host, banyan, 256f, 224f, groundY, 20f, 14.5f, 0.35f, -1f, sunsetTint);
                SpawnCleared(host, banyan, 268f, 262f, groundY, -55f, 13.0f, 0.35f, -1f, sunsetTint);
                SpawnCleared(host, banyan, 294f, 192f, groundY, 95f, 14.2f, 0.35f, -1f, sunsetTint);
                SpawnCleared(host, banyan, 182f, 266f, groundY, 145f, 12.6f, 0.35f, -1f, sunsetTint);
                SpawnCleared(host, banyan, 312f, 162f, groundY, -110f, 12.2f, 0.35f, -1f, sunsetTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec rail))
            {
                SpawnCleared(host, rail, 208f, 262f, groundY, 35f, 2.1f, 0.06f);
                SpawnCleared(host, rail, 242f, 262f, groundY, -35f, 2.1f, 0.06f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                float[,] pts = { { 196f, 222f }, { 246f, 232f }, { 274f, 188f }, { 212f, 266f } };
                for (int i = 0; i < pts.GetLength(0); i++)
                {
                    float px = pts[i, 0];
                    float pz = pts[i, 1];
                    SpawnCleared(host, lantern, px, pz, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp, sunsetTint);
                    if (i < 2)
                        AddWarmLanternLight(host, $"Light_NE_Lantern_{i:00}", px, groundY(px, pz) + 3.2f, pz, 2.8f, 22f);
                }
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_wall_banner_standard", out PlanetaryDriveAssetSpec banner))
            {
                SpawnCleared(host, banner, 212f, 228f, groundY, -135f, 5.4f, 0.06f, -1f, sunsetTint);
                SpawnCleared(host, banner, 238f, 228f, groundY, -135f, 5.4f, 0.06f, -1f, sunsetTint);
            }
        }

        /// <summary>
        /// SE warm dune cove (255, -245):
        /// Seaward fishing piers, stacked harbor crates, warm cove lanterns, gazebo, and coastal banyans.
        /// </summary>
        private static void DressSouthEastCove(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_09_SE_FishingCove");
            if (host == null) return;

            const float cx = 255f;
            const float cz = -245f;
            Color warmCove = new Color(1.00f, 0.86f, 0.68f, 1f);

            // Seaward fishing piers entering sunset water (baseY -2.46..-2.61m <= SeaLevelY -2.2m)
            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_wooden_pier", out PlanetaryDriveAssetSpec pier))
            {
                SpawnCleared(host, pier, 318f, -288f, HarborWaterPierY, -135f, 3.8f, 1.55f, -1f, warmCove);
                SpawnCleared(host, pier, 296f, -310f, HarborWaterPierY, -135f, 3.6f, 1.55f, -1f, warmCove);
            }

            // Harbor cargo crates clustered near the SE fishing cove dock
            if (!IsKeepClear(268f, -256f))
                SpawnResourcePropGrounded(host, "SE_Crate_01", "Models/Hangar/Props/hangar_cargo_crate", 268f, -256f, groundY, 22f, 2.8f);
            if (!IsKeepClear(274f, -252f))
                SpawnResourcePropGrounded(host, "SE_Crate_02", "Models/Hangar/Props/hangar_cargo_crate", 274f, -252f, groundY, -18f, 2.2f);
            if (!IsKeepClear(282f, -264f))
                SpawnResourcePropGrounded(host, "SE_Crate_03", "Models/Hangar/Props/hangar_cargo_crate", 282f, -264f, groundY, 40f, 2.6f);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_ancient_rotunda", out PlanetaryDriveAssetSpec gazebo))
                SpawnCleared(host, gazebo, cx - 22f, cz + 28f, groundY, 135f, 11.2f, 0.25f, -1f, warmCove);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_porto_livre_fountain_plaza", out PlanetaryDriveAssetSpec fountain))
                SpawnCleared(host, fountain, cx + 6f, cz + 10f, groundY, 0f, 5.2f, 0.14f, DefaultEmissiveClamp, warmCove);

            SpawnCleared(host, s_stoneWellSpec, cx - 32f, cz - 14f, groundY, 35f, 3.10f, 0.14f, -1f, warmCove);
            SpawnCleared(host, s_stoneWellSpec, cx - 6f, cz + 46f, groundY, -135f, 3.05f, 0.14f, -1f, warmCove);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyan))
            {
                SpawnCleared(host, banyan, 212f, -256f, groundY, 45f, 13.4f, 0.30f, -1f, warmCove);
                SpawnCleared(host, banyan, 272f, -198f, groundY, -35f, 12.8f, 0.30f, -1f, warmCove);
                SpawnCleared(host, banyan, 222f, -206f, groundY, 115f, 11.8f, 0.30f, -1f, warmCove);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                float[,] pts = { { 286f, -254f }, { 264f, -274f }, { 244f, -234f }, { 296f, -276f } };
                for (int i = 0; i < pts.GetLength(0); i++)
                {
                    float px = pts[i, 0];
                    float pz = pts[i, 1];
                    SpawnCleared(host, lantern, px, pz, groundY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp, warmCove);
                    if (i < 2)
                        AddWarmLanternLight(host, $"Light_SE_Lantern_{i:00}", px, groundY(px, pz) + 3.2f, pz, 2.8f, 22f);
                }
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_wall_banner_standard", out PlanetaryDriveAssetSpec banner))
            {
                SpawnCleared(host, banner, 260f, -234f, groundY, -45f, 5.2f, 0.06f, -1f, warmCove);
                SpawnCleared(host, banner, 236f, -258f, groundY, 45f, 5.2f, 0.06f, -1f, warmCove);
            }
        }

        private static void AddWarmLanternLight(Transform parent, string name, float x, float y, float z, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, y, z);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.00f, 0.72f, 0.36f, 1f);
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void SpawnResourcePropGrounded(
            Transform parent, string name, string resourcePath,
            float x, float z, Func<float, float, float> sampleY,
            float yawDeg, float targetHeightMeters)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return;
            var go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = Vector3.one;
            PlanetaryDriveKitDresserBase.StripColliders(go);

            var rends = go.GetComponentsInChildren<Renderer>(true);
            float gy = sampleY != null ? sampleY(x, z) : 0f;
            if (rends != null && rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                float h = Mathf.Max(0.05f, b.size.y);
                float s = Mathf.Clamp(targetHeightMeters / h, 0.05f, 12f);
                go.transform.localScale = Vector3.one * s;
                go.transform.position = new Vector3(x, gy - b.min.y * s - 0.06f, z);
            }
            else
            {
                go.transform.position = new Vector3(x, gy, z);
            }
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(go, "PortoLivreAnu");
        }

        private static void EnsureKeepClearCache()
        {
            if (s_keepClearPoints != null) return;

            var list = new List<KeepClearPoint>(128);
            list.Add(new KeepClearPoint(PortoLivreAnuWorldData.DefaultSpawnX, PortoLivreAnuWorldData.DefaultSpawnZ, 16f));
            list.Add(new KeepClearPoint(PortoLivreAnuWorldData.MonumentX, PortoLivreAnuWorldData.MonumentZ, 26f));
            list.Add(new KeepClearPoint(-240f, 225f, 18f));  // Stone Memorial
            list.Add(new KeepClearPoint(0f, 360f, 22f));     // 22 Supreme Deities Portal
            list.Add(new KeepClearPoint(0f, -368f, 18f));    // Mothership Return Portal

            var cps = PortoLivreAnuWorldData.GetCheckpoints();
            for (int i = 0; i < cps.Count; i++)
                list.Add(new KeepClearPoint(cps[i].PosX, cps[i].PosZ, 11.5f));

            var heroes = PortoLivreAnuWorldData.GetTenCrewHeroes();
            for (int i = 0; i < heroes.Count; i++)
                list.Add(new KeepClearPoint(heroes[i].PosX, heroes[i].PosZ, 9.5f));

            var anchors = PortoLivreAnuWorldData.GetAnchorVisualCatalog();
            for (int i = 0; i < anchors.Count; i++)
                list.Add(new KeepClearPoint(anchors[i].PosX, anchors[i].PosZ, 9.0f));

            var shrines = PortoLivreAnuWorldData.GetLoreShrines();
            for (int i = 0; i < shrines.Count; i++)
                list.Add(new KeepClearPoint(shrines[i].PosX, shrines[i].PosZ, 10.5f));

            var props = PortoLivreAnuWorldData.GetScenicProps();
            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                float r = Math.Max(8f, Math.Max(p.ExpectedSizeX, p.ExpectedSizeZ) * 0.6f + 3f);
                list.Add(new KeepClearPoint(p.PosX, p.PosZ, r));
            }

            s_keepClearPoints = list.ToArray();
        }

        private static bool IsKeepClear(float x, float z)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                return true;

            // Keep cardinal avenue centerlines completely open for sightlines & smooth movement
            if (Math.Abs(x) < 18f && z >= -385f && z <= 375f)
                return true;
            if (Math.Abs(z) < 18f && x >= -375f && x <= 375f)
                return true;

            if (s_keepClearPoints != null)
            {
                for (int i = 0; i < s_keepClearPoints.Length; i++)
                {
                    KeepClearPoint p = s_keepClearPoints[i];
                    float dx = x - p.X;
                    float dz = z - p.Z;
                    if (dx * dx + dz * dz < p.RadiusSq)
                        return true;
                }
            }

            return false;
        }

        private static Transform EnsureSubGroup(Transform root, string groupName)
        {
            return PlanetaryDriveKitDresserBase.EnsureChildRoot(root, groupName, out _);
        }

        private static void SpawnCleared(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float x,
            float z,
            Func<float, float, float> sampleY,
            float yawDeg,
            float targetHeightMeters,
            float embedMeters,
            float emissiveClamp = -1f,
            Color? tint = null)
        {
            if (parent == null || IsKeepClear(x, z))
                return;

            PlanetaryDriveKitDresserBase.SpawnFitted(
                parent, spec, x, z, sampleY, yawDeg, targetHeightMeters, embedMeters, 0f, 0f, tint, emissiveClamp);
        }

        private static void SpawnRimCleared(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float cx,
            float cz,
            float radius,
            float angleDeg,
            Func<float, float, float> sampleY,
            bool faceCenter,
            float targetHeightMeters,
            float embedMeters,
            float emissiveClamp = -1f,
            Color? tint = null)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float px = cx + Mathf.Cos(rad) * radius;
            float pz = cz + Mathf.Sin(rad) * radius;
            float yaw = faceCenter ? Mathf.Atan2(cx - px, cz - pz) * Mathf.Rad2Deg : angleDeg;
            SpawnCleared(parent, spec, px, pz, sampleY, yaw, targetHeightMeters, embedMeters, emissiveClamp, tint);
        }

        private static void ScatterAnnulusCleared(
            Transform parent,
            IReadOnlyList<PlanetaryDriveAssetSpec> specs,
            float cx,
            float cz,
            float minR,
            float maxR,
            int count,
            int seed,
            Func<float, float, float> sampleY,
            Func<float, float, bool> keepClear,
            float hMin,
            float hMax,
            float embedMeters,
            Color? tint = null)
        {
            if (parent == null || specs == null || specs.Count == 0 || count <= 0)
                return;

            PlanetaryDriveKitDresserBase.ScatterRing(
                parent, specs, cx, cz, minR, maxR, count, seed, sampleY, keepClear, hMin, hMax, embedMeters, 4f, tint);
        }
    }
}
