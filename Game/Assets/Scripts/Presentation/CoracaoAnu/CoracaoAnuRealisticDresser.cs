using System;
using System.Collections.Generic;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Presentation.CoracaoAnu
{
    /// <summary>
    /// Strictly idempotent DriveKit environment dresser for <b>Fase 10 - Coracao Estilhacado de ANU</b>.
    /// Explicitly places all 22 assets from <see cref="CoracaoAnuPhase10DriveAssetCatalog"/> across
    /// all 7 habitats (Fractured Hall of the Ten, SW Orbital Garrison Bastion, SE Canyon of Eternal Night,
    /// Golden Wing of the Past + Upper Lobe, Spine of the Living Present + Threshold of Free Will,
    /// Crystal Wing of the Future + Upper Lobe, and North Throne of Convergence strictly outside R=62m),
    /// plus an outer cosmic horizon silhouette ring. Keeps walkable centerlines, spawn, extraction,
    /// 10 United Heroes, NPCs, interactables, checkpoints, chests, shrines, and enemy patrols clear.
    /// </summary>
    public static class CoracaoAnuRealisticDresser
    {
        public const string DressedRootName = "CoracaoAnu_DriveKit_Dressed";

        private const float DefaultEmissiveClamp = 1.95f;
        private const float ArenaClearRadius = CoracaoAnuWorldData.ArenaRadius + 3.5f;

        private static readonly PlanetaryDriveAssetSpec s_brokenSarcophagusSpec = new PlanetaryDriveAssetSpec(
            "int_sarcophagus_broken",
            "Models/EnvironmentKit/Phase11_SharedArenas/int_sarcophagus_broken",
            "int_sarcophagus_broken",
            PlanetaryDriveAssetCategory.PropClutter,
            1.85f);

        private static readonly PlanetaryDriveAssetSpec s_weaponRackSpec = new PlanetaryDriveAssetSpec(
            "clt_battlefield_weapon_rack",
            "Models/EnvironmentKit/Phase11_SharedArenas/clt_battlefield_weapon_rack",
            "clt_battlefield_weapon_rack",
            PlanetaryDriveAssetCategory.PropClutter,
            2.05f);

        private static readonly PlanetaryDriveAssetSpec[] s_sarcophagusPool = { s_brokenSarcophagusSpec };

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

        private struct BridgeCorridor
        {
            public float Ax;
            public float Az;
            public float Bx;
            public float Bz;
            public float HalfWidth;

            public BridgeCorridor(float ax, float az, float bx, float bz, float halfWidth)
            {
                Ax = ax;
                Az = az;
                Bx = bx;
                Bz = bz;
                HalfWidth = halfWidth;
            }
        }

        // Mirrors walkable butterfly bridge centerlines in CoracaoAnuWorldData.SampleWalkableFloorY
        private static readonly BridgeCorridor[] s_bridgeCorridors =
        {
            new BridgeCorridor(-102f, -290f, -245f, -240f, 18f), // Hall -> SW Bastion
            new BridgeCorridor(102f, -290f, 245f, -240f, 18f),   // Hall -> SE Canyon
            new BridgeCorridor(0f, -245f, 0f, -78f, 22f),        // Hall -> Present Spine
            new BridgeCorridor(0f, 80f, 0f, 164f, 22f),          // Present -> Threshold
            new BridgeCorridor(0f, 252f, 0f, 308f, 24f),         // Threshold -> Throne
            new BridgeCorridor(-305f, -155f, -325f, -75f, 20f),  // Bastion -> Past Wing
            new BridgeCorridor(-84f, 18f, -225f, 28f, 18f),      // Present -> Past Wing
            new BridgeCorridor(-332f, 150f, -336f, 210f, 22f),   // Past Wing -> Upper Lobe
            new BridgeCorridor(-280f, 265f, -54f, 345f, 18f),    // Past Arc -> Throne
            new BridgeCorridor(305f, -155f, 325f, -75f, 20f),    // Canyon -> Future Wing
            new BridgeCorridor(84f, 18f, 225f, 28f, 18f),        // Present -> Future Wing
            new BridgeCorridor(332f, 150f, 336f, 210f, 22f),     // Future Wing -> Upper Lobe
            new BridgeCorridor(280f, 265f, 54f, 345f, 18f),      // Future Arc -> Throne
            // 4 Outer Astral Causeways (width 68m + 6m lateral clearance margin)
            new BridgeCorridor(0f, -440f, 0f, -CoracaoAnuWorldData.OuterCausewayEndExtent, CoracaoAnuWorldData.OuterCausewayHalfWidth + 6f),
            new BridgeCorridor(0f, 442f, 0f, CoracaoAnuWorldData.OuterCausewayEndExtent, CoracaoAnuWorldData.OuterCausewayHalfWidth + 6f),
            new BridgeCorridor(-440f, 40f, -CoracaoAnuWorldData.OuterCausewayEndExtent, 40f, CoracaoAnuWorldData.OuterCausewayHalfWidth + 6f),
            new BridgeCorridor(440f, 40f, CoracaoAnuWorldData.OuterCausewayEndExtent, 40f, CoracaoAnuWorldData.OuterCausewayHalfWidth + 6f)
        };

        private static KeepClearPoint[] s_keepClearPoints;

        public static void EnsureDressed(CoracaoAnuBuiltWorld world)
        {
            if (world == null || world.WorldRoot == null)
                return;

            Transform root = PlanetaryDriveKitDresserBase.EnsureChildRoot(
                world.WorldRoot.transform,
                DressedRootName,
                out bool alreadyExists);

            if (alreadyExists || root == null)
                return;

            EnsureKeepClearCache();

            Func<float, float, float> deckY = SampleDeckOrSculptedY;
            Func<float, float, float> groundY = CoracaoAnuTerrainSculptRules.SampleTerrainSculptedY;
            Func<float, float, bool> keepClear = IsKeepClear;

            DressFracturedHall(root, deckY, groundY, keepClear);
            DressOrbitalBastion(root, deckY, groundY, keepClear);
            DressEternalNightCanyon(root, deckY, groundY, keepClear);
            DressGoldenPastWing(root, deckY, groundY, keepClear);
            DressPresentSpineAndThreshold(root, deckY, groundY, keepClear);
            DressCrystalFutureWing(root, deckY, groundY, keepClear);
            DressConvergenceThronePerimeter(root, deckY, groundY, keepClear);
            DressOuterAstralTerraceRing(root, deckY, groundY, keepClear);
            DressOuterCosmicHorizonRing(root, groundY, keepClear);
        }

        /// <summary>
        /// Habitat 1 - Salao Fraturado dos Dez (0, -350, Y = 0.0m).
        /// Grand memorial entry honoring the 10 united heroes.
        /// </summary>
        private static void DressFracturedHall(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_01_FracturedHall");
            if (host == null) return;

            float cx = CoracaoAnuTerrainSculptRules.FracturedHallCenterX;
            float cz = CoracaoAnuTerrainSculptRules.FracturedHallCenterZ;

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_ten_heroes_memorial_arch", out PlanetaryDriveAssetSpec heroArch))
            {
                SpawnCleared(host, heroArch, cx - 76f, cz - 72f, deckY, 24f, 13.5f, 0.20f);
                SpawnCleared(host, heroArch, cx + 76f, cz - 72f, deckY, -24f, 13.5f, 0.20f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_ancient_rotunda", out PlanetaryDriveAssetSpec rotunda))
            {
                SpawnCleared(host, rotunda, cx - 98f, cz + 18f, deckY, 90f, 14.5f, 0.25f);
                SpawnCleared(host, rotunda, cx + 98f, cz + 18f, deckY, -90f, 14.5f, 0.25f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_star_pillar_tall", out PlanetaryDriveAssetSpec starPillar))
            {
                SpawnCleared(host, starPillar, cx - 54f, cz - 86f, deckY, 0f, 15.0f, 0.20f);
                SpawnCleared(host, starPillar, cx + 54f, cz - 86f, deckY, 0f, 15.0f, 0.20f);
                SpawnCleared(host, starPillar, cx - 96f, cz + 88f, deckY, 25f, 14.0f, 0.20f);
                SpawnCleared(host, starPillar, cx + 96f, cz + 88f, deckY, -25f, 14.0f, 0.20f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_zodiac_floor_4m", out PlanetaryDriveAssetSpec zodiacTile))
            {
                SpawnCleared(host, zodiacTile, cx - 32f, cz - 84f, deckY, 0f, 0.6f, 0.08f);
                SpawnCleared(host, zodiacTile, cx + 32f, cz - 84f, deckY, 0f, 0.6f, 0.08f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec balustrade))
            {
                SpawnCleared(host, balustrade, cx - 56f, cz - 46f, deckY, 90f, 2.2f, 0.06f);
                SpawnCleared(host, balustrade, cx + 56f, cz - 46f, deckY, -90f, 2.2f, 0.06f);
                SpawnCleared(host, balustrade, cx - 56f, cz + 72f, deckY, 0f, 2.2f, 0.06f);
                SpawnCleared(host, balustrade, cx + 56f, cz + 72f, deckY, 0f, 2.2f, 0.06f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_wall_banner_standard", out PlanetaryDriveAssetSpec banner))
            {
                SpawnCleared(host, banner, cx - 42f, cz - 72f, deckY, 15f, 5.4f, 0.06f);
                SpawnCleared(host, banner, cx + 42f, cz - 72f, deckY, -15f, 5.4f, 0.06f);
                SpawnCleared(host, banner, cx - 86f, cz - 14f, deckY, 90f, 5.6f, 0.06f);
                SpawnCleared(host, banner, cx + 86f, cz - 14f, deckY, -90f, 5.6f, 0.06f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                SpawnCleared(host, lantern, cx - 18f, cz - 90f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx + 18f, cz - 90f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx - 22f, cz + 92f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx + 22f, cz + 92f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
            }

            SpawnCleared(host, s_brokenSarcophagusSpec, cx - 102f, cz + 66f, deckY, 68f, 2.15f, 0.14f, DefaultEmissiveClamp);
            SpawnCleared(host, s_brokenSarcophagusSpec, cx + 102f, cz + 66f, deckY, -68f, 2.15f, 0.14f, DefaultEmissiveClamp);

            IReadOnlyList<PlanetaryDriveAssetSpec> hallAccents = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "sec_throne_star_pillar_tall", "f10_wall_banner_standard");
            ScatterAnnulusCleared(host, hallAccents, cx, cz, 126f, 168f, 10, 100101, groundY, keepClear, 0.85f, 1.35f, 0.55f);
            ScatterAnnulusCleared(host, s_sarcophagusPool, cx, cz, 126f, 168f, 6, 100111, groundY, keepClear, 0.95f, 1.35f, 0.30f);
        }

        /// <summary>
        /// Habitat 2 - Bastiao da Guarnicao Orbital (-300, -240, R = 96m, Y = 1.6m).
        /// Golden southwest fortress anchoring the fleet shield.
        /// </summary>
        private static void DressOrbitalBastion(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_02_OrbitalBastion");
            if (host == null) return;

            float cx = CoracaoAnuTerrainSculptRules.OrbitalBastionCenterX;
            float cz = CoracaoAnuTerrainSculptRules.OrbitalBastionCenterZ;
            Color warmGold = new Color(1.00f, 0.90f, 0.70f, 1f);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_golden_past_wing_obelisk", out PlanetaryDriveAssetSpec goldObelisk))
            {
                SpawnRimCleared(host, goldObelisk, cx, cz, 86f, 145f, deckY, faceCenter: true, 12.6f, 0.18f, DefaultEmissiveClamp);
                SpawnRimCleared(host, goldObelisk, cx, cz, 86f, 235f, deckY, faceCenter: true, 12.2f, 0.18f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_ritual_altar_dais", out PlanetaryDriveAssetSpec ritualAltar))
                SpawnCleared(host, ritualAltar, cx - 58f, cz + 26f, deckY, 120f, 4.6f, 0.12f);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_star_pillar_tall", out PlanetaryDriveAssetSpec pillar))
            {
                float[] angs = { 45f, 115f, 185f, 265f, 315f };
                for (int i = 0; i < angs.Length; i++)
                    SpawnRimCleared(host, pillar, cx, cz, 90f, angs[i], deckY, faceCenter: true, 13.5f, 0.22f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec balustrade))
            {
                SpawnRimCleared(host, balustrade, cx, cz, 92f, 20f, deckY, faceCenter: true, 2.2f, 0.06f);
                SpawnRimCleared(host, balustrade, cx, cz, 92f, 200f, deckY, faceCenter: true, 2.2f, 0.06f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_wall_banner_standard", out PlanetaryDriveAssetSpec banner))
            {
                SpawnRimCleared(host, banner, cx, cz, 82f, 165f, deckY, faceCenter: true, 5.4f, 0.06f);
                SpawnRimCleared(host, banner, cx, cz, 82f, 285f, deckY, faceCenter: true, 5.4f, 0.06f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                SpawnRimCleared(host, lantern, cx, cz, 76f, 90f, deckY, faceCenter: true, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnRimCleared(host, lantern, cx, cz, 76f, 210f, deckY, faceCenter: true, 3.8f, 0.05f, DefaultEmissiveClamp);
            }

            SpawnRimCleared(host, s_weaponRackSpec, cx, cz, 82f, 68f, deckY, faceCenter: true, 2.15f, 0.10f, DefaultEmissiveClamp, warmGold);
            SpawnRimCleared(host, s_weaponRackSpec, cx, cz, 84f, 130f, deckY, faceCenter: true, 2.15f, 0.10f, DefaultEmissiveClamp, warmGold);
            SpawnRimCleared(host, s_weaponRackSpec, cx, cz, 82f, 250f, deckY, faceCenter: true, 2.15f, 0.10f, DefaultEmissiveClamp, warmGold);
            SpawnRimCleared(host, s_weaponRackSpec, cx, cz, 84f, 338f, deckY, faceCenter: true, 2.15f, 0.10f, DefaultEmissiveClamp, warmGold);

            IReadOnlyList<PlanetaryDriveAssetSpec> bastionRing = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "sec_throne_zodiac_floor_4m", "vm_ancient_rotunda");
            ScatterAnnulusCleared(host, bastionRing, cx, cz, 108f, 148f, 6, 100201, groundY, keepClear, 0.85f, 1.25f, 0.65f);
        }

        /// <summary>
        /// Habitat 3 - Canion da Noite Eterna (300, -240, R = 96m, Y = 1.6m).
        /// Southeast fractured crystalline-draconic rift echoing ANU's lingering shadows.
        /// </summary>
        private static void DressEternalNightCanyon(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_03_EternalNightCanyon");
            if (host == null) return;

            float cx = CoracaoAnuTerrainSculptRules.EternalCanyonCenterX;
            float cz = CoracaoAnuTerrainSculptRules.EternalCanyonCenterZ;
            Color coolShadow = new Color(0.68f, 0.72f, 0.96f, 1f);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_drac_ribcage_cathedral_arch", out PlanetaryDriveAssetSpec ribArch))
            {
                SpawnRimCleared(host, ribArch, cx, cz, 92f, 320f, deckY, faceCenter: true, 16.5f, 0.55f, DefaultEmissiveClamp, coolShadow);
                SpawnCleared(host, ribArch, cx + 118f, cz + 26f, groundY, -75f, 19.0f, 1.2f, DefaultEmissiveClamp, coolShadow);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_drac_nebula_vent_spire", out PlanetaryDriveAssetSpec ventSpire))
            {
                SpawnRimCleared(host, ventSpire, cx, cz, 88f, 35f, deckY, faceCenter: true, 11.8f, 0.35f, DefaultEmissiveClamp);
                SpawnRimCleared(host, ventSpire, cx, cz, 88f, 290f, deckY, faceCenter: true, 12.4f, 0.35f, DefaultEmissiveClamp);
                SpawnCleared(host, ventSpire, cx + 132f, cz - 88f, groundY, -30f, 14.5f, 0.85f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_drac_floating_scale_mesa", out PlanetaryDriveAssetSpec scaleMesa))
            {
                SpawnCleared(host, scaleMesa, cx + 126f, cz - 32f, groundY, 20f, 12.8f, 0.95f, -1f, coolShadow);
                SpawnCleared(host, scaleMesa, cx + 62f, cz - 138f, groundY, 65f, 11.5f, 0.85f, -1f, coolShadow);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_drac_star_egg_nest", out PlanetaryDriveAssetSpec starNest))
            {
                SpawnCleared(host, starNest, cx + 46f, cz + 56f, deckY, -135f, 4.2f, 0.14f, DefaultEmissiveClamp);
                SpawnCleared(host, starNest, cx + 116f, cz + 78f, groundY, -45f, 5.2f, 0.45f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_wall_banner_standard", out PlanetaryDriveAssetSpec banner))
            {
                SpawnRimCleared(host, banner, cx, cz, 82f, 15f, deckY, faceCenter: true, 5.4f, 0.06f, -1f, coolShadow);
                SpawnRimCleared(host, banner, cx, cz, 82f, 240f, deckY, faceCenter: true, 5.4f, 0.06f, -1f, coolShadow);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                SpawnRimCleared(host, lantern, cx, cz, 78f, 125f, deckY, faceCenter: true, 3.8f, 0.05f, DefaultEmissiveClamp, coolShadow);
                SpawnRimCleared(host, lantern, cx, cz, 78f, 270f, deckY, faceCenter: true, 3.8f, 0.05f, DefaultEmissiveClamp, coolShadow);
            }

            SpawnRimCleared(host, s_brokenSarcophagusSpec, cx, cz, 84f, 305f, deckY, faceCenter: true, 2.20f, 0.14f, DefaultEmissiveClamp, coolShadow);
            SpawnRimCleared(host, s_brokenSarcophagusSpec, cx, cz, 84f, 215f, deckY, faceCenter: true, 2.20f, 0.14f, DefaultEmissiveClamp, coolShadow);

            IReadOnlyList<PlanetaryDriveAssetSpec> canyonClutter = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "sec_drac_nebula_vent_spire", "sec_drac_floating_scale_mesa");
            ScatterAnnulusCleared(host, canyonClutter, cx, cz, 118f, 178f, 12, 100301, groundY, keepClear, 0.85f, 1.45f, 0.85f);
            ScatterAnnulusCleared(host, s_sarcophagusPool, cx, cz, 118f, 178f, 8, 100311, groundY, keepClear, 0.95f, 1.40f, 0.35f, coolShadow);
        }

        /// <summary>
        /// Habitat 4 - Asa Dourada do Passado (-330, 40, ellipse 118x138) + Upper Lobe (-336, 218, R=82).
        /// Radiant golden terraces, temporal archways, obelisks, and gilded banyan groves.
        /// </summary>
        private static void DressGoldenPastWing(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_04_GoldenPastWing");
            if (host == null) return;

            float cx = CoracaoAnuTerrainSculptRules.GoldenPastWingCenterX;
            float cz = CoracaoAnuTerrainSculptRules.GoldenPastWingCenterZ;
            float lx = CoracaoAnuTerrainSculptRules.GoldenPastLobeCenterX;
            float lz = CoracaoAnuTerrainSculptRules.GoldenPastLobeCenterZ;
            Color goldenTint = new Color(1.00f, 0.86f, 0.56f, 1f);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_golden_past_wing_obelisk", out PlanetaryDriveAssetSpec obelisk))
            {
                SpawnCleared(host, obelisk, cx - 86f, cz - 46f, deckY, 68f, 13.8f, 0.18f, DefaultEmissiveClamp);
                SpawnCleared(host, obelisk, cx - 88f, cz + 64f, deckY, 112f, 14.2f, 0.18f, DefaultEmissiveClamp);
                SpawnCleared(host, obelisk, lx - 58f, lz + 26f, deckY, 135f, 13.2f, 0.18f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_tri_vision_temporal_arch", out PlanetaryDriveAssetSpec tempArch))
                SpawnCleared(host, tempArch, cx - 64f, cz + 8f, deckY, 90f, 13.2f, 0.20f, DefaultEmissiveClamp, goldenTint);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_ritual_altar_dais", out PlanetaryDriveAssetSpec altar))
                SpawnCleared(host, altar, cx + 62f, cz - 58f, deckY, -45f, 4.6f, 0.12f, -1f, goldenTint);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyan))
            {
                SpawnCleared(host, banyan, cx - 102f, cz + 4f, deckY, 22f, 13.5f, 0.35f, -1f, goldenTint);
                SpawnCleared(host, banyan, lx - 66f, lz - 32f, deckY, 115f, 12.6f, 0.35f, -1f, goldenTint);
                SpawnCleared(host, banyan, cx - 142f, cz - 92f, groundY, 45f, 16.0f, 0.85f, -1f, goldenTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_star_pillar_tall", out PlanetaryDriveAssetSpec pillar))
            {
                SpawnEllipseRimCleared(host, pillar, cx, cz, 108f, 126f, 125f, deckY, true, 14.2f, 0.20f, -1f, goldenTint);
                SpawnEllipseRimCleared(host, pillar, cx, cz, 108f, 126f, 168f, deckY, true, 14.6f, 0.20f, -1f, goldenTint);
                SpawnEllipseRimCleared(host, pillar, cx, cz, 108f, 126f, 212f, deckY, true, 14.2f, 0.20f, -1f, goldenTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_zodiac_floor_4m", out PlanetaryDriveAssetSpec zodiac))
            {
                SpawnCleared(host, zodiac, cx - 54f, cz - 86f, deckY, 15f, 0.5f, 0.08f, -1f, goldenTint);
                SpawnCleared(host, zodiac, lx - 38f, lz + 44f, deckY, 35f, 0.5f, 0.08f, -1f, goldenTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec balustrade))
            {
                SpawnCleared(host, balustrade, cx - 96f, cz - 14f, deckY, 90f, 2.2f, 0.06f);
                SpawnCleared(host, balustrade, cx - 96f, cz + 28f, deckY, 90f, 2.2f, 0.06f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> pastRing = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "f10_custom_golden_past_wing_obelisk", "vm_banyan_tree");
            ScatterAnnulusCleared(host, pastRing, cx, cz, 146f, 205f, 10, 100401, groundY, keepClear, 0.85f, 1.30f, 0.70f, goldenTint);
        }

        /// <summary>
        /// Habitat 5 - Espinha do Presente Vivo (0, 20) &amp; 10c Limiar do Livre-Arbitrio (0, 208).
        /// Harmonizes gold and cyan flanks with butterfly monuments, fountain plaza, and constellation arches.
        /// </summary>
        private static void DressPresentSpineAndThreshold(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_05_PresentSpineAndThreshold");
            if (host == null) return;

            float cx = CoracaoAnuTerrainSculptRules.PresentSpineCenterX;
            float cz = CoracaoAnuTerrainSculptRules.PresentSpineCenterZ;
            float tx = CoracaoAnuTerrainSculptRules.FreeWillThresholdCenterX;
            float tz = CoracaoAnuTerrainSculptRules.FreeWillThresholdCenterZ;

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_cosmic_butterfly_monument", out PlanetaryDriveAssetSpec butterfly))
            {
                SpawnCleared(host, butterfly, cx - 64f, cz - 58f, deckY, 35f, 12.6f, 0.16f, DefaultEmissiveClamp);
                SpawnCleared(host, butterfly, cx + 64f, cz - 58f, deckY, -35f, 12.6f, 0.16f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_porto_livre_fountain_plaza", out PlanetaryDriveAssetSpec fountain))
            {
                SpawnCleared(host, fountain, cx - 54f, cz + 42f, deckY, 0f, 6.2f, 0.12f, DefaultEmissiveClamp);
                SpawnCleared(host, fountain, cx + 54f, cz + 42f, deckY, 0f, 6.2f, 0.12f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_tri_vision_temporal_arch", out PlanetaryDriveAssetSpec tempArch))
                SpawnCleared(host, tempArch, cx, cz - 72f, deckY, 0f, 13.8f, 0.20f, DefaultEmissiveClamp);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_constellation_arch", out PlanetaryDriveAssetSpec constArch))
            {
                SpawnCleared(host, constArch, tx - 64f, tz - 18f, deckY, 90f, 11.4f, 0.18f, DefaultEmissiveClamp);
                SpawnCleared(host, constArch, tx + 64f, tz - 18f, deckY, -90f, 11.4f, 0.18f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_ten_heroes_memorial_arch", out PlanetaryDriveAssetSpec heroArch))
            {
                SpawnCleared(host, heroArch, tx - 48f, tz - 36f, deckY, 18f, 12.0f, 0.18f, DefaultEmissiveClamp);
                SpawnCleared(host, heroArch, tx + 48f, tz - 36f, deckY, -18f, 12.0f, 0.18f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec balustrade))
            {
                SpawnCleared(host, balustrade, cx - 32f, -155f, deckY, 90f, 2.2f, 0.06f);
                SpawnCleared(host, balustrade, cx + 32f, -155f, deckY, -90f, 2.2f, 0.06f);
                SpawnCleared(host, balustrade, tx - 32f, 132f, deckY, 90f, 2.2f, 0.06f);
                SpawnCleared(host, balustrade, tx + 32f, 132f, deckY, -90f, 2.2f, 0.06f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_wall_banner_standard", out PlanetaryDriveAssetSpec banner))
            {
                SpawnCleared(host, banner, tx - 72f, tz + 18f, deckY, 90f, 5.6f, 0.06f);
                SpawnCleared(host, banner, tx + 72f, tz + 18f, deckY, -90f, 5.6f, 0.06f);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                SpawnCleared(host, lantern, cx - 30f, cz - 18f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, cx + 30f, cz - 18f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, tx - 28f, tz + 32f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
                SpawnCleared(host, lantern, tx + 28f, tz + 32f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> spineFlanks = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "sec_throne_star_pillar_tall", "sec_drac_nebula_vent_spire");
            ScatterAnnulusCleared(host, spineFlanks, cx, -135f, 86f, 148f, 10, 100501, groundY, keepClear, 0.90f, 1.35f, 0.65f);
        }

        /// <summary>
        /// Habitat 6 - Asa Cristalina do Futuro (330, 40, ellipse 118x138) + Upper Lobe (336, 218, R=82).
        /// Iridescent cyan quantum conduits, floating crystal mesas, and constellation arches.
        /// </summary>
        private static void DressCrystalFutureWing(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_06_CrystalFutureWing");
            if (host == null) return;

            float cx = CoracaoAnuTerrainSculptRules.CrystalFutureWingCenterX;
            float cz = CoracaoAnuTerrainSculptRules.CrystalFutureWingCenterZ;
            float lx = CoracaoAnuTerrainSculptRules.CrystalFutureLobeCenterX;
            float lz = CoracaoAnuTerrainSculptRules.CrystalFutureLobeCenterZ;
            Color cyanTint = new Color(0.58f, 0.94f, 1.00f, 1f);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_crystal_future_conduit", out PlanetaryDriveAssetSpec conduit))
            {
                SpawnCleared(host, conduit, cx + 86f, cz - 46f, deckY, -68f, 14.0f, 0.18f, DefaultEmissiveClamp);
                SpawnCleared(host, conduit, cx + 88f, cz + 64f, deckY, -112f, 14.5f, 0.18f, DefaultEmissiveClamp);
                SpawnCleared(host, conduit, lx + 58f, lz + 26f, deckY, -135f, 13.4f, 0.18f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_tri_vision_temporal_arch", out PlanetaryDriveAssetSpec tempArch))
                SpawnCleared(host, tempArch, cx + 64f, cz + 8f, deckY, -90f, 13.2f, 0.20f, DefaultEmissiveClamp, cyanTint);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_constellation_arch", out PlanetaryDriveAssetSpec constArch))
                SpawnCleared(host, constArch, lx + 42f, lz - 36f, deckY, -120f, 11.8f, 0.20f, DefaultEmissiveClamp, cyanTint);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_drac_floating_scale_mesa", out PlanetaryDriveAssetSpec mesa))
            {
                SpawnCleared(host, mesa, cx + 148f, cz - 28f, groundY, -35f, 14.2f, 1.1f, -1f, cyanTint);
                SpawnCleared(host, mesa, cx + 142f, cz + 96f, groundY, -125f, 13.6f, 1.0f, -1f, cyanTint);
                SpawnCleared(host, mesa, lx + 108f, lz + 64f, groundY, -145f, 14.8f, 1.2f, -1f, cyanTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_drac_nebula_vent_spire", out PlanetaryDriveAssetSpec vent))
            {
                SpawnEllipseRimCleared(host, vent, cx, cz, 108f, 126f, 20f, deckY, true, 12.2f, 0.25f, DefaultEmissiveClamp, cyanTint);
                SpawnEllipseRimCleared(host, vent, cx, cz, 108f, 126f, 340f, deckY, true, 12.6f, 0.25f, DefaultEmissiveClamp, cyanTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_zodiac_floor_4m", out PlanetaryDriveAssetSpec zodiac))
            {
                SpawnCleared(host, zodiac, cx + 54f, cz - 86f, deckY, -15f, 0.5f, 0.08f, -1f, cyanTint);
                SpawnCleared(host, zodiac, lx + 38f, lz + 44f, deckY, -35f, 0.5f, 0.08f, -1f, cyanTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                SpawnCleared(host, lantern, cx + 58f, cz - 22f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp, cyanTint);
                SpawnCleared(host, lantern, cx + 58f, cz + 88f, deckY, 0f, 3.8f, 0.05f, DefaultEmissiveClamp, cyanTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_stairs_balustrade_4m", out PlanetaryDriveAssetSpec balustrade))
            {
                SpawnCleared(host, balustrade, cx + 96f, cz - 14f, deckY, -90f, 2.2f, 0.06f);
                SpawnCleared(host, balustrade, cx + 96f, cz + 28f, deckY, -90f, 2.2f, 0.06f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> futureRing = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "f10_custom_crystal_future_conduit", "sec_drac_nebula_vent_spire");
            ScatterAnnulusCleared(host, futureRing, cx, cz, 152f, 210f, 10, 100601, groundY, keepClear, 0.85f, 1.35f, 0.70f, cyanTint);
        }

        /// <summary>
        /// Habitat 7 - Trono da Convergencia de Malakor (0, 360, ArenaRadius = 62m).
        /// Strictly frames OUTSIDE R = 65.5m atop the throne deck/terrace elevation (+5.6m),
        /// adding abyss-reaching buttress plinths beneath monuments positioned beyond the outer terrace.
        /// </summary>
        private static void DressConvergenceThronePerimeter(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_07_ConvergenceThronePerimeter");
            if (host == null) return;

            float ax = CoracaoAnuWorldData.ArenaCenterX;
            float az = CoracaoAnuWorldData.ArenaCenterZ;
            const float throneDeckElevation = 5.6f;
            Func<float, float, float> throneDeckY = (_, _) => throneDeckElevation;

            // Grand Convergence Throne Dais & Celestial Seats crowning the extended northern apse deck
            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_convergence_throne_dais", out PlanetaryDriveAssetSpec throneDais))
                SpawnCleared(host, throneDais, ax, az + 76f, deckY, 180f, 15.5f, 0.16f, DefaultEmissiveClamp);

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_celestial_seat", out PlanetaryDriveAssetSpec seat))
            {
                SpawnCleared(host, seat, ax - 34f, az + 74f, deckY, 160f, 10.5f, 0.14f, DefaultEmissiveClamp);
                SpawnCleared(host, seat, ax + 34f, az + 74f, deckY, -160f, 10.5f, 0.14f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_cosmic_butterfly_monument", out PlanetaryDriveAssetSpec butterfly))
            {
                SpawnThroneMonumentWithPlinth(host, butterfly, ax - 84f, az + 52f, throneDeckY, groundY, 128f, 18.0f, 0.22f, 9.5f, DefaultEmissiveClamp);
                SpawnThroneMonumentWithPlinth(host, butterfly, ax + 84f, az + 52f, throneDeckY, groundY, -128f, 18.0f, 0.22f, 9.5f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_constellation_arch", out PlanetaryDriveAssetSpec constArch))
            {
                SpawnThroneMonumentWithPlinth(host, constArch, ax - 82f, az + 2f, throneDeckY, groundY, 90f, 16.5f, 0.20f, 10.5f, DefaultEmissiveClamp);
                SpawnThroneMonumentWithPlinth(host, constArch, ax + 82f, az + 2f, throneDeckY, groundY, -90f, 16.5f, 0.20f, 10.5f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_ten_heroes_memorial_arch", out PlanetaryDriveAssetSpec heroArch))
            {
                SpawnThroneMonumentWithPlinth(host, heroArch, ax - 74f, az - 44f, throneDeckY, groundY, 55f, 15.0f, 0.20f, 10.0f, DefaultEmissiveClamp);
                SpawnThroneMonumentWithPlinth(host, heroArch, ax + 74f, az - 44f, throneDeckY, groundY, -55f, 15.0f, 0.20f, 10.0f, DefaultEmissiveClamp);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_drac_ribcage_cathedral_arch", out PlanetaryDriveAssetSpec ribArch))
            {
                SpawnThroneMonumentWithPlinth(host, ribArch, ax - 118f, az + 22f, throneDeckY, groundY, 108f, 22.0f, 0.30f, 12.0f, DefaultEmissiveClamp);
                SpawnThroneMonumentWithPlinth(host, ribArch, ax + 118f, az + 22f, throneDeckY, groundY, -108f, 22.0f, 0.30f, 12.0f, DefaultEmissiveClamp);
            }

            // Outer terrace rim pillars (R=72m atop R=76m outer terrace @ 5.55m; shifted 200°/340° -> 228°/312° off arc bridges)
            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_star_pillar_tall", out PlanetaryDriveAssetSpec pillar))
            {
                Func<float, float, float> terraceY = (_, _) => 5.55f;
                float[] angs = { 20f, 55f, 125f, 160f, 228f, 312f };
                for (int i = 0; i < angs.Length; i++)
                    SpawnRimCleared(host, pillar, ax, az, 72f, angs[i], terraceY, faceCenter: true, 18.0f + (i % 2) * 2.5f, 0.16f, DefaultEmissiveClamp);
            }

            // Outer terrace rim banners (R=68m atop R=76m outer terrace @ 5.55m)
            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_wall_banner_standard", out PlanetaryDriveAssetSpec banner))
            {
                Func<float, float, float> terraceY = (_, _) => 5.55f;
                float[] angs = { 35f, 145f, 215f, 325f };
                for (int i = 0; i < angs.Length; i++)
                    SpawnRimCleared(host, banner, ax, az, 68f, angs[i], terraceY, faceCenter: true, 7.2f, 0.12f);
            }
        }

        private static void SpawnThroneMonumentWithPlinth(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float x,
            float z,
            Func<float, float, float> topYFunc,
            Func<float, float, float> groundYFunc,
            float yawDeg,
            float targetHeightMeters,
            float embedMeters,
            float plinthRadius,
            float emissiveClamp)
        {
            if (parent == null || IsKeepClear(x, z))
                return;

            SpawnCleared(parent, spec, x, z, topYFunc, yawDeg, targetHeightMeters, embedMeters, emissiveClamp);

            float topY = topYFunc != null ? topYFunc(x, z) : 5.6f;
            float baseY = groundYFunc != null ? groundYFunc(x, z) - 4.0f : -18.0f;
            float h = Mathf.Max(2.0f, topY - baseY);

            var plinth = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            plinth.name = "Plinth_" + spec.Id;
            var col = plinth.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }
            plinth.transform.SetParent(parent, false);
            plinth.transform.position = new Vector3(x, baseY + h * 0.5f, z);
            plinth.transform.localScale = new Vector3(plinthRadius * 2f, h * 0.5f, plinthRadius * 2f);
            var mr = plinth.GetComponent<MeshRenderer>();
            if (mr != null)
                mr.sharedMaterial = GetOrCreateThronePlinthMaterial();
        }

        private static Material s_thronePlinthMat;
        private static Material GetOrCreateThronePlinthMaterial()
        {
            if (s_thronePlinthMat != null) return s_thronePlinthMat;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = sh != null ? new Material(sh) : new Material(Shader.Find("Sprites/Default"));
            m.name = "MAT_CoracaoAnu_ThroneMonumentPlinth";
            var tex = Resources.Load<Texture2D>("Textures/PBR/ground_rock");
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(3f, 3f)); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", new Vector2(3f, 3f)); }
            }
            var norm = Resources.Load<Texture2D>("Textures/PBR/ground_rock_normal");
            if (norm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", norm);
                m.SetTextureScale("_BumpMap", new Vector2(3f, 3f));
                m.EnableKeyword("_NORMALMAP");
            }
            var col = new Color(0.32f, 0.29f, 0.36f, 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.22f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.42f);
            s_thronePlinthMat = m;
            return m;
        }

        /// <summary>
        /// Outer Astral Terrace Ring (R = 460..920m) framing the 2000x2000m cosmic butterfly with
        /// polarity-matched Golden Past (West), Crystal Future (East), and convergence (N/S) props
        /// plus monumental gateway portals flanking all 4 broad astral causeways out to +/-980m.
        /// </summary>
        private static void DressOuterAstralTerraceRing(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Outer_AstralTerraceRing");
            if (host == null) return;

            Color goldenTint = new Color(1.00f, 0.86f, 0.56f, 1f);
            Color cyanTint = new Color(0.58f, 0.94f, 1.00f, 1f);
            float latOffset = CoracaoAnuWorldData.OuterCausewayHalfWidth + 14f; // 48m outside +/-40m clear lane

            // Cardinal causeway vista gateways at R=505m and R=900m (clear of the 68m travel lanes)
            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_tri_vision_temporal_arch", out PlanetaryDriveAssetSpec tempArch))
            {
                SpawnCleared(host, tempArch, -latOffset, -505f, deckY, 90f, 16.5f, 0.45f, DefaultEmissiveClamp, goldenTint);
                SpawnCleared(host, tempArch, latOffset, -505f, deckY, -90f, 16.5f, 0.45f, DefaultEmissiveClamp, goldenTint);
                SpawnCleared(host, tempArch, -latOffset, -900f, deckY, 90f, 18.0f, 0.50f, DefaultEmissiveClamp, goldenTint);
                SpawnCleared(host, tempArch, latOffset, -900f, deckY, -90f, 18.0f, 0.50f, DefaultEmissiveClamp, goldenTint);

                SpawnCleared(host, tempArch, -latOffset, 505f, deckY, 90f, 16.5f, 0.45f, DefaultEmissiveClamp, cyanTint);
                SpawnCleared(host, tempArch, latOffset, 505f, deckY, -90f, 16.5f, 0.45f, DefaultEmissiveClamp, cyanTint);
                SpawnCleared(host, tempArch, -latOffset, 900f, deckY, 90f, 18.0f, 0.50f, DefaultEmissiveClamp, cyanTint);
                SpawnCleared(host, tempArch, latOffset, 900f, deckY, -90f, 18.0f, 0.50f, DefaultEmissiveClamp, cyanTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("f10_custom_ten_heroes_memorial_arch", out PlanetaryDriveAssetSpec heroArch))
            {
                SpawnCleared(host, heroArch, -505f, 40f - latOffset, deckY, 0f, 17.5f, 0.45f, DefaultEmissiveClamp, goldenTint);
                SpawnCleared(host, heroArch, -505f, 40f + latOffset, deckY, 180f, 17.5f, 0.45f, DefaultEmissiveClamp, goldenTint);
                SpawnCleared(host, heroArch, -900f, 40f - latOffset, deckY, 0f, 19.0f, 0.50f, DefaultEmissiveClamp, goldenTint);
                SpawnCleared(host, heroArch, -900f, 40f + latOffset, deckY, 180f, 19.0f, 0.50f, DefaultEmissiveClamp, goldenTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("sec_throne_constellation_arch", out PlanetaryDriveAssetSpec constArch))
            {
                SpawnCleared(host, constArch, 505f, 40f - latOffset, deckY, 0f, 17.5f, 0.45f, DefaultEmissiveClamp, cyanTint);
                SpawnCleared(host, constArch, 505f, 40f + latOffset, deckY, 180f, 17.5f, 0.45f, DefaultEmissiveClamp, cyanTint);
                SpawnCleared(host, constArch, 900f, 40f - latOffset, deckY, 0f, 19.0f, 0.50f, DefaultEmissiveClamp, cyanTint);
                SpawnCleared(host, constArch, 900f, 40f + latOffset, deckY, 180f, 19.0f, 0.50f, DefaultEmissiveClamp, cyanTint);
            }

            if (CoracaoAnuPhase10DriveAssetCatalog.TryGet("vm_harbor_lantern", out PlanetaryDriveAssetSpec lantern))
            {
                float[] marks = { 620f, 760f };
                for (int i = 0; i < marks.Length; i++)
                {
                    float m = marks[i];
                    SpawnCleared(host, lantern, -44f, -m, deckY, 0f, 4.6f, 0.12f, DefaultEmissiveClamp, goldenTint);
                    SpawnCleared(host, lantern, 44f, -m, deckY, 0f, 4.6f, 0.12f, DefaultEmissiveClamp, goldenTint);
                    SpawnCleared(host, lantern, -44f, m, deckY, 0f, 4.6f, 0.12f, DefaultEmissiveClamp, cyanTint);
                    SpawnCleared(host, lantern, 44f, m, deckY, 0f, 4.6f, 0.12f, DefaultEmissiveClamp, cyanTint);
                    SpawnCleared(host, lantern, -m, 40f - 44f, deckY, 0f, 4.6f, 0.12f, DefaultEmissiveClamp, goldenTint);
                    SpawnCleared(host, lantern, -m, 40f + 44f, deckY, 0f, 4.6f, 0.12f, DefaultEmissiveClamp, goldenTint);
                    SpawnCleared(host, lantern, m, 40f - 44f, deckY, 0f, 4.6f, 0.12f, DefaultEmissiveClamp, cyanTint);
                    SpawnCleared(host, lantern, m, 40f + 44f, deckY, 0f, 4.6f, 0.12f, DefaultEmissiveClamp, cyanTint);
                }
            }

            // West Golden Past outer arc (36 desktop props)
            IReadOnlyList<PlanetaryDriveAssetSpec> westOuterSpecs = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "f10_custom_golden_past_wing_obelisk",
                "sec_throne_star_pillar_tall",
                "vm_banyan_tree",
                "vm_ancient_rotunda");
            ScatterAnnulusCleared(
                host, westOuterSpecs, 0f, 0f, 510f, 892f, 36, 101101, groundY,
                (x, z) => x > -140f || keepClear(x, z),
                0.95f, 1.55f, 0.65f, goldenTint);

            // East Cyan Future outer arc (36 desktop props)
            IReadOnlyList<PlanetaryDriveAssetSpec> eastOuterSpecs = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "f10_custom_crystal_future_conduit",
                "sec_drac_nebula_vent_spire",
                "sec_drac_floating_scale_mesa",
                "sec_throne_constellation_arch");
            ScatterAnnulusCleared(
                host, eastOuterSpecs, 0f, 0f, 510f, 892f, 36, 101201, groundY,
                (x, z) => x < 140f || keepClear(x, z),
                0.95f, 1.60f, 0.70f, cyanTint);

            // North/South convergence outer quadrants (20 desktop props)
            IReadOnlyList<PlanetaryDriveAssetSpec> nsOuterSpecs = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "sec_throne_star_pillar_tall",
                "f10_cosmic_butterfly_monument",
                "f10_wall_banner_standard");
            ScatterAnnulusCleared(
                host, nsOuterSpecs, 0f, 0f, 520f, 888f, 20, 101301, groundY,
                (x, z) => Math.Abs(x) > 220f || keepClear(x, z),
                1.00f, 1.65f, 0.55f);
        }

        /// <summary>
        /// Outer monumental cosmic horizon silhouettes anchoring the 2000x2000m fractured abyss
        /// with two layered concentric rings (96 total monoliths/shards/arches) beyond R=928m.
        /// </summary>
        private static void DressOuterCosmicHorizonRing(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Outer_CosmicHorizonRing");
            if (host == null) return;

            IReadOnlyList<PlanetaryDriveAssetSpec> horizonSpecs = CoracaoAnuPhase10DriveAssetCatalog.GetMany(
                "sec_drac_floating_scale_mesa",
                "sec_drac_nebula_vent_spire",
                "sec_throne_star_pillar_tall",
                "sec_drac_ribcage_cathedral_arch");
            if (horizonSpecs != null && horizonSpecs.Count > 0)
            {
                ScatterAnnulusCleared(host, horizonSpecs, 0f, 0f, 928f, 960f, 44, 100901, groundY, keepClear, 1.35f, 2.15f, 1.8f);
                ScatterAnnulusCleared(host, horizonSpecs, 0f, 0f, 965f, 1045f, 52, 100913, groundY, keepClear, 1.85f, 3.15f, 2.8f);
            }
        }

        private static float SampleDeckOrSculptedY(float x, float z)
        {
            float floorY = CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable ? floorY : CoracaoAnuTerrainSculptRules.SampleTerrainSculptedY(x, z);
        }

        private static void EnsureKeepClearCache()
        {
            if (s_keepClearPoints != null) return;

            var list = new List<KeepClearPoint>(128);
            list.Add(new KeepClearPoint(CoracaoAnuWorldData.DefaultSpawnX, CoracaoAnuWorldData.DefaultSpawnZ, 16f));

            var slots = CoracaoAnuWorldData.GetWorldAssetSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                float r = s.IsInteractable ? 12.5f : 11.0f;
                list.Add(new KeepClearPoint(s.PosX, s.PosZ, r));
            }

            var heroes = CoracaoAnuWorldData.GetTenHeroesAssemblyPositions();
            for (int i = 0; i < heroes.Count; i++)
                list.Add(new KeepClearPoint(heroes[i].X, heroes[i].Z, 8.5f));

            var shrines = CoracaoAnuWorldData.GetLoreShrines();
            for (int i = 0; i < shrines.Count; i++)
                list.Add(new KeepClearPoint(shrines[i].PosX, shrines[i].PosZ, 10.5f));

            var enemies = CoracaoAnuWorldData.GetEnemySpawns();
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                list.Add(new KeepClearPoint(e.PosX, e.PosZ, Math.Max(8f, e.PatrolRadius + 3.5f)));
            }

            s_keepClearPoints = list.ToArray();
        }

        private static bool IsKeepClear(float x, float z)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                return true;

            // Keep Malakor's entire boss arena (R = 62m + safety margin) 100% unobstructed
            float adx = x - CoracaoAnuWorldData.ArenaCenterX;
            float adz = z - CoracaoAnuWorldData.ArenaCenterZ;
            if (adx * adx + adz * adz < ArenaClearRadius * ArenaClearRadius)
                return true;

            // Keep the southern entry approach sightline into the Throne arena open
            if (Math.Abs(x) < 28f && z >= 250f && z <= 355f)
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

            for (int i = 0; i < s_bridgeCorridors.Length; i++)
            {
                BridgeCorridor b = s_bridgeCorridors[i];
                if (IsNearSegment(x, z, b.Ax, b.Az, b.Bx, b.Bz, b.HalfWidth))
                    return true;
            }

            return false;
        }

        private static bool IsNearSegment(float px, float pz, float ax, float az, float bx, float bz, float halfWidth)
        {
            float vx = bx - ax;
            float vz = bz - az;
            float lenSq = vx * vx + vz * vz;
            if (lenSq < 1e-4f)
            {
                float d0x = px - ax;
                float d0z = pz - az;
                return d0x * d0x + d0z * d0z < halfWidth * halfWidth;
            }
            float t = Mathf.Clamp01(((px - ax) * vx + (pz - az) * vz) / lenSq);
            float cx = ax + vx * t;
            float cz = az + vz * t;
            float dx = px - cx;
            float dz = pz - cz;
            return dx * dx + dz * dz < halfWidth * halfWidth;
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

        private static void SpawnEllipseRimCleared(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float cx,
            float cz,
            float radiusX,
            float radiusZ,
            float angleDeg,
            Func<float, float, float> sampleY,
            bool faceCenter,
            float targetHeightMeters,
            float embedMeters,
            float emissiveClamp = -1f,
            Color? tint = null)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float px = cx + Mathf.Cos(rad) * radiusX;
            float pz = cz + Mathf.Sin(rad) * radiusZ;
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
                parent, specs, cx, cz, minR, maxR, count, seed, sampleY, keepClear, hMin, hMax, embedMeters, 5f, tint);
        }
    }
}
