using System;
using System.Collections.Generic;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Presentation.FerrumIX
{
    /// <summary>
    /// Strictly idempotent AAA DriveKit environment dresser for Fase 3 - Ferrum-IX.
    /// Uses all 21 specs from <see cref="FerrumIXPhase3DriveAssetCatalog"/> (plus shared
    /// Phase11 arena clutter props) across all 7 volcanic habitats while keeping walkable
    /// roads/decks, Kargos combat volume, spawn, checkpoints, chests, shrines, and [F] interactables
    /// 100% unobstructed. All DriveKit props are collider-stripped.
    /// </summary>
    public static class FerrumIXRealisticDresser
    {
        public const string RootObjectName = "FerrumIX_DriveAAA_Root";

        // Exact 21 catalog IDs (16 Phase3 Drive + 2 custom sculpts + 3 Phase1 reuses)
        private const string IdKargosThrone = "fx_boss_kargos_smelter_throne";
        private const string IdSlagLift = "fx_boss_slag_lift_platform";
        private const string IdEtherAnvil = "sec_forge_ether_anvil_hero";
        private const string IdPlasmaCrucible = "sec_forge_plasma_crucible";
        private const string IdConduitArch = "sec_forge_conduit_arch_4m";
        private const string IdGratedDeck = "sec_forge_grated_deck_4m";
        private const string IdMineTunnel = "fx_cave_mine_tunnel";
        private const string IdSulfurCrystal = "fx_crystal_sulfur_amber";
        private const string IdSlagWaterfallPipe = "fx_pipe_slag_waterfall";
        private const string IdAshFern = "fx_plant_ash_fern";
        private const string IdSlagRock = "fx_rock_slag_cluster";
        private const string IdGroundDebrisScrap = "fx_ground_debris_scrap";
        private const string IdIndustrialSilo = "fx_industrial_silo";
        private const string IdTanksKit = "fx_industrial_tanks_kit";
        private const string IdSphericalTank = "fx_spherical_refinery_tank";
        private const string IdFactoryPipe = "fx_factory_pipe_kit";
        private const string IdMagneticSpire = "fx_custom_magnetic_ash_spire";
        private const string IdPressureValve = "fx_custom_pressure_valve_manifold";
        private const string IdMagmaCascade = "kd_magma_cascade_fall";
        private const string IdCanyonCliff = "kd_canyon_cliff_01";
        private const string IdRockMesa = "kd_rock_spire_mesa";

        private const string Phase11SharedModelsRoot = "Models/EnvironmentKit/Phase11_SharedArenas/";

        private static readonly PlanetaryDriveAssetSpec s_specWeaponRack = new PlanetaryDriveAssetSpec(
            "clt_battlefield_weapon_rack",
            Phase11SharedModelsRoot + "clt_battlefield_weapon_rack",
            "clt_battlefield_weapon_rack",
            PlanetaryDriveAssetCategory.PropClutter,
            2.1f,
            isCustomSculpt: false,
            isSmallFlora: false);

        private static readonly PlanetaryDriveAssetSpec s_specSupplyWagon = new PlanetaryDriveAssetSpec(
            "clt_wooden_supply_wagon",
            Phase11SharedModelsRoot + "clt_wooden_supply_wagon",
            "clt_wooden_supply_wagon",
            PlanetaryDriveAssetCategory.PropClutter,
            2.4f,
            isCustomSculpt: false,
            isSmallFlora: false);

        private struct KeepClearZone
        {
            public float X;
            public float Z;
            public float RadiusSq;

            public KeepClearZone(float x, float z, float radius)
            {
                X = x;
                Z = z;
                RadiusSq = radius * radius;
            }
        }

        public static void EnsureDressed(FerrumIXBuiltWorld world)
        {
            if (world == null || world.WorldRoot == null)
                return;

            Transform driveRoot = PlanetaryDriveKitDresserBase.EnsureChildRoot(
                world.WorldRoot.transform, RootObjectName, out bool alreadyExists);
            if (alreadyExists || driveRoot == null)
                return;

            Func<float, float, float> groundY = (x, z) => FerrumIXTerrainSculptRules.SampleTerrainSculptedY(x, z);
            List<KeepClearZone> clearZones = BuildKeepClearZones(world);

            Func<float, float, bool> keepClear = (x, z) =>
            {
                if (IsInsideKeepClearZones(x, z, clearZones))
                    return true;
                if (FerrumIXWorldData.IsMoltenLavaChannel(x, z) || FerrumIXWorldData.IsAcidTrench(x, z))
                    return true;
                FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                return walkable;
            };

            Func<float, float, bool> keepClearNonWalkableAllowed = (x, z) =>
            {
                return IsInsideKeepClearZones(x, z, clearZones);
            };

            Func<float, float, bool> keepClearOuterRing = (x, z) =>
            {
                if (IsInsideKeepClearZones(x, z, clearZones))
                    return true;
                if (FerrumIXWorldData.IsMoltenLavaChannel(x, z) || FerrumIXWorldData.IsAcidTrench(x, z))
                    return true;
                if (FerrumIXWorldData.IsOnInnerDeckOrRoad(x, z) || FerrumIXWorldData.IsOnOuterCauseway(x, z, 12f))
                    return true;
                return false;
            };

            // Warm industrial tint palettes so Phase1 rock/magma reuses harmonize with Ferrum-IX
            var basaltTint = new Color(0.76f, 0.68f, 0.64f, 1f);
            var sootTint = new Color(0.84f, 0.76f, 0.70f, 1f);
            var ashFloraTint = new Color(0.90f, 0.82f, 0.72f, 1f);

            // Habitat-organized groups for clean scene hierarchy
            Transform h1 = CreateGroup(driveRoot, "H1_SmokePlatform_NW");
            Transform h2 = CreateGroup(driveRoot, "H2_MagneticAshDesert_N");
            Transform h3 = CreateGroup(driveRoot, "H3_PressureGridTowers_NE");
            Transform h4 = CreateGroup(driveRoot, "H4_IronAqueducts_WC");
            Transform h5 = CreateGroup(driveRoot, "H5_SouthCivicDome_SW");
            Transform h6 = CreateGroup(driveRoot, "H6_ExcavationPits_S");
            Transform h7 = CreateGroup(driveRoot, "H7_KargosMagmaCaldera_SE");
            Transform outerRim = CreateGroup(driveRoot, "OuterCalderaHorizonRing");

            DressSmokePlatformNW(h1, groundY, keepClear, keepClearNonWalkableAllowed, basaltTint, sootTint);
            DressMagneticAshDesertN(h2, groundY, keepClear, basaltTint, ashFloraTint);
            DressPressureGridTowersNE(h3, groundY, keepClear, sootTint);
            DressIronAqueductsWC(h4, groundY, keepClear, basaltTint, sootTint);
            DressSouthCivicDomeSW(h5, groundY, keepClear, keepClearNonWalkableAllowed, basaltTint, ashFloraTint);
            DressExcavationPitsS(h6, groundY, keepClear, keepClearNonWalkableAllowed, basaltTint, sootTint);
            DressKargosMagmaCalderaSE(h7, groundY, keepClear, keepClearNonWalkableAllowed, basaltTint);
            DressOuterCalderaHorizon(outerRim, groundY, keepClear, keepClearOuterRing, basaltTint, sootTint, ashFloraTint);

            // Final safety pass: guarantee zero colliders exist anywhere under the DriveKit root
            PlanetaryDriveKitDresserBase.StripColliders(driveRoot.gameObject);
        }

        // ------------------------------------------------------------------ H1: Smoke Landing Platform (NW)
        private static void DressSmokePlatformNW(
            Transform parent,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear,
            Func<float, float, bool> keepClearAllowDeck,
            Color basaltTint,
            Color sootTint)
        {
            float spawnX = FerrumIXWorldData.DefaultSpawnX;
            float spawnZ = FerrumIXWorldData.DefaultSpawnZ;

            // Industrial fuel silos & spherical refinery tank framing the NW landing deck perimeter
            SpawnIfFound(parent, IdIndustrialSilo, -448f, 362f, groundY, 22f, 26f, 0.35f, sootTint);
            SpawnIfFound(parent, IdIndustrialSilo, -296f, 424f, groundY, -35f, 24f, 0.35f, sootTint);
            SpawnIfFound(parent, IdSphericalTank, -440f, 286f, groundY, 45f, 16f, 0.30f, sootTint);
            SpawnIfFound(parent, IdFactoryPipe, -424f, 404f, groundY, 32f, 8.5f, 0.25f, sootTint);
            SpawnIfFound(parent, IdFactoryPipe, -290f, 286f, groundY, -120f, 8.0f, 0.25f, sootTint);
            SpawnIfFound(parent, IdMineTunnel, -456f, 332f, groundY, 128f, 11.5f, 0.45f, basaltTint);

            // Grated deck shoulder extensions flush against outer deck lip (off playable center)
            SpawnAtY(parent, IdGratedDeck, -432f, 344f, 24.0f, 90f, 0.5f, 0.12f, sootTint, allowOnWalkable: true);
            SpawnAtY(parent, IdGratedDeck, -304f, 408f, 24.0f, 32f, 0.5f, 0.12f, sootTint, allowOnWalkable: true);

            // Supply wagons staged along the NW landing platform rim (strictly off spawn r=16m and clear zones)
            float[,] wagonOffsets =
            {
                { -12f,  54f, 162f },
                { -52f, -28f,  72f },
            };
            for (int i = 0; i < wagonOffsets.GetLength(0); i++)
            {
                float wx = spawnX + wagonOffsets[i, 0];
                float wz = spawnZ + wagonOffsets[i, 1];
                if (!keepClearAllowDeck(wx, wz))
                {
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        parent, s_specSupplyWagon, wx, wz, (_, _) => 24.0f,
                        wagonOffsets[i, 2], s_specSupplyWagon.NominalHeightMeters,
                        embedMeters: 0.04f, tint: sootTint);
                }
            }

            ScatterGroup(parent, new[] { IdSlagRock, IdAshFern, IdGroundDebrisScrap },
                spawnX, spawnZ, 84f, 145f, 28, 3101, groundY, keepClear, 0.85f, 1.35f, 0.12f, 7f, basaltTint);
            ScatterGroup(parent, new[] { IdCanyonCliff },
                spawnX, spawnZ, 122f, 170f, 6, 3102, groundY, keepClear, 0.90f, 1.25f, 0.6f, 4f, basaltTint);
        }

        // ------------------------------------------------------------------ H2: Magnetic Ash Desert (N)
        private static void DressMagneticAshDesertN(
            Transform parent,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear,
            Color basaltTint,
            Color ashFloraTint)
        {
            // Signature custom Magnetic Ash Spires ringing the northern basin
            float[,] spireCoords =
            {
                { -112f, 466f, 14.5f, 15f },
                {  -24f, 474f, 16.0f, 82f },
                {   68f, 468f, 13.5f, -38f },
                {  148f, 444f, 12.8f, 140f },
                { -142f, 294f, 11.8f, -65f },
                {   48f, 292f, 12.4f, 25f },
                {  136f, 296f, 13.0f, 110f }
            };
            for (int i = 0; i < spireCoords.GetLength(0); i++)
            {
                SpawnIfFound(parent, IdMagneticSpire,
                    spireCoords[i, 0], spireCoords[i, 1], groundY,
                    spireCoords[i, 3], spireCoords[i, 2], 0.35f, null);
            }

            // Monumental mesas anchoring the northern horizon
            SpawnIfFound(parent, IdRockMesa, -162f, 464f, groundY, 18f, 32f, 1.2f, basaltTint);
            SpawnIfFound(parent, IdRockMesa, 176f, 460f, groundY, -42f, 34f, 1.2f, basaltTint);
            SpawnIfFound(parent, IdRockMesa, -8f, 484f, groundY, 96f, 28f, 1.2f, basaltTint);

            ScatterGroup(parent, new[] { IdMagneticSpire },
                20f, 380f, 92f, 175f, 6, 3201, groundY, keepClear, 0.72f, 1.18f, 0.25f, 5f, null);
            ScatterGroup(parent, new[] { IdSlagRock, IdSulfurCrystal, IdAshFern },
                20f, 380f, 86f, 180f, 34, 3202, groundY, keepClear, 0.80f, 1.38f, 0.10f, 8f, ashFloraTint);
        }

        // ------------------------------------------------------------------ H3: Pressure Grid Steam Towers (NE)
        private static void DressPressureGridTowersNE(
            Transform parent,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear,
            Color sootTint)
        {
            // Signature custom Pressure Valve Manifolds encircling the Manometer steam grid
            float[,] valveCoords =
            {
                { 204f, 366f, 9.2f, 135f },
                { 288f, 368f, 10.4f, 180f },
                { 386f, 328f, 9.8f, -125f },
                { 404f, 232f, 10.2f, -90f },
                { 366f, 168f, 8.8f, -45f }
            };
            for (int i = 0; i < valveCoords.GetLength(0); i++)
            {
                SpawnIfFound(parent, IdPressureValve,
                    valveCoords[i, 0], valveCoords[i, 1], groundY,
                    valveCoords[i, 3], valveCoords[i, 2], 0.25f, null);
            }

            // Heavy refinery tank farm, silos, spheres & connecting pipe spans
            SpawnIfFound(parent, IdIndustrialSilo, 372f, 362f, groundY, -30f, 29f, 0.35f, sootTint);
            SpawnIfFound(parent, IdIndustrialSilo, 424f, 276f, groundY, 20f, 27f, 0.35f, sootTint);
            SpawnIfFound(parent, IdTanksKit, 234f, 366f, groundY, 18f, 13f, 0.25f, sootTint);
            SpawnIfFound(parent, IdTanksKit, 408f, 304f, groundY, -68f, 14f, 0.25f, sootTint);
            SpawnIfFound(parent, IdTanksKit, 402f, 194f, groundY, -110f, 12.5f, 0.25f, sootTint);
            SpawnIfFound(parent, IdSphericalTank, 260f, 378f, groundY, 0f, 17f, 0.35f, sootTint);
            SpawnIfFound(parent, IdSphericalTank, 420f, 244f, groundY, 90f, 18f, 0.35f, sootTint);
            SpawnIfFound(parent, IdFactoryPipe, 326f, 368f, groundY, 85f, 9.5f, 0.22f, sootTint);
            SpawnIfFound(parent, IdFactoryPipe, 400f, 258f, groundY, 4f, 9.0f, 0.22f, sootTint);

            // Tall conduit arches flanking the outer edge of the steam towers
            SpawnIfFound(parent, IdConduitArch, 202f, 286f, groundY, 68f, 13.5f, 0.30f, sootTint);
            SpawnIfFound(parent, IdConduitArch, 406f, 270f, groundY, -90f, 13.5f, 0.30f, sootTint);

            ScatterGroup(parent, new[] { IdSulfurCrystal, IdSlagRock },
                300f, 260f, 102f, 165f, 26, 3301, groundY, keepClear, 0.82f, 1.32f, 0.10f, 7f, sootTint);
        }

        // ------------------------------------------------------------------ H4: Molten Iron Aqueducts (W-Center)
        private static void DressIronAqueductsWC(
            Transform parent,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear,
            Color basaltTint,
            Color sootTint)
        {
            // Slag waterfall pipes discharging over the molten iron channels
            SpawnAtY(parent, IdSlagWaterfallPipe, -118f, 168f, -1.5f, -18f, 18f, 0.0f, sootTint);
            SpawnAtY(parent, IdSlagWaterfallPipe, -26f, 146f, -1.5f, -18f, 19f, 0.0f, sootTint);
            SpawnAtY(parent, IdSlagWaterfallPipe, 76f, 100f, -1.5f, -18f, 18f, 0.0f, sootTint);
            SpawnAtY(parent, IdSlagWaterfallPipe, -216f, 192f, -1.5f, -24f, 17f, 0.0f, sootTint);

            // Colossal magma cascades spilling down basalt shelves into the central iron river
            SpawnAtY(parent, IdMagmaCascade, -248f, 212f, -6.2f, -35f, 28f, 0.0f, null, emissiveClamp: 2.2f);
            SpawnAtY(parent, IdMagmaCascade, 166f, 84f, -6.2f, -142f, 30f, 0.0f, null, emissiveClamp: 2.2f);
            SpawnAtY(parent, IdMagmaCascade, 340f, -20f, -6.2f, -145f, 28f, 0.0f, null, emissiveClamp: 2.2f);

            // Aqueduct piping, reservoir tanks, canyon adit & pressure regulators (clear of viaducts & roads)
            SpawnIfFound(parent, IdFactoryPipe, -268f, 68f, groundY, 12f, 9.5f, 0.25f, sootTint);
            SpawnIfFound(parent, IdFactoryPipe, -52f, 14f, groundY, -22f, 9.5f, 0.25f, sootTint);
            SpawnIfFound(parent, IdTanksKit, -274f, 18f, groundY, 45f, 12.5f, 0.25f, sootTint);
            SpawnIfFound(parent, IdTanksKit, -22f, 42f, groundY, -35f, 12.0f, 0.25f, sootTint);
            SpawnIfFound(parent, IdMineTunnel, -306f, 52f, groundY, 90f, 12.0f, 0.45f, basaltTint);
            SpawnIfFound(parent, IdPressureValve, -264f, 114f, groundY, 55f, 8.6f, 0.22f, null);
            SpawnIfFound(parent, IdPressureValve, -46f, -38f, groundY, -125f, 8.6f, 0.22f, null);
            SpawnAtY(parent, IdGratedDeck, -254f, 42f, 14.0f, 90f, 0.5f, 0.12f, sootTint, allowOnWalkable: true);

            ScatterGroup(parent, new[] { IdSlagRock, IdSulfurCrystal },
                -160f, 40f, 98f, 162f, 28, 3401, groundY, keepClear, 0.82f, 1.40f, 0.14f, 8f, basaltTint);
        }

        // ------------------------------------------------------------------ H5: South Civic Dome (SW)
        private static void DressSouthCivicDomeSW(
            Transform parent,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear,
            Func<float, float, bool> keepClearAllowDeck,
            Color basaltTint,
            Color ashFloraTint)
        {
            // Hero Forge Nook perched cleanly on the NE rim of the South Dome deck (clear of Dr. Neda & shelters)
            const float anvilX = -266f;
            const float anvilZ = -246f;
            if (!keepClearAllowDeck(anvilX, anvilZ))
            {
                SpawnAtY(parent, IdEtherAnvil, anvilX, anvilZ, 12.0f, -135f, 3.6f, 0.04f, null, emissiveClamp: 1.9f, allowOnWalkable: true);
                SpawnAtY(parent, IdPlasmaCrucible, -256f, -256f, 12.0f, -135f, 4.8f, 0.04f, null, emissiveClamp: 1.9f, allowOnWalkable: true);
                SpawnAtY(parent, IdConduitArch, -260f, -242f, 12.0f, -135f, 7.2f, 0.05f, null, allowOnWalkable: true);
            }

            // Battlefield weapon racks beside the forge nook and outer South Dome rim (off sanctuary r=28m)
            float[,] domeRacks =
            {
                { -274f, -236f, -135f },
                { -250f, -266f,  -45f },
                { -300f, -338f,   20f },
            };
            for (int i = 0; i < domeRacks.GetLength(0); i++)
            {
                float rx = domeRacks[i, 0];
                float rz = domeRacks[i, 1];
                if (!keepClearAllowDeck(rx, rz))
                {
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        parent, s_specWeaponRack, rx, rz, (_, _) => 12.0f,
                        domeRacks[i, 2], s_specWeaponRack.NominalHeightMeters,
                        embedMeters: 0.04f, tint: basaltTint);
                }
            }

            // Supply wagons staged on the South Dome outer deck perimeter (off sanctuary r=28m)
            float[,] domeWagons =
            {
                { -384f, -296f,  78f },
                { -346f, -216f, 165f },
            };
            for (int i = 0; i < domeWagons.GetLength(0); i++)
            {
                float wx = domeWagons[i, 0];
                float wz = domeWagons[i, 1];
                if (!keepClearAllowDeck(wx, wz))
                {
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        parent, s_specSupplyWagon, wx, wz, (_, _) => 12.0f,
                        domeWagons[i, 2], s_specSupplyWagon.NominalHeightMeters,
                        embedMeters: 0.04f, tint: basaltTint);
                }
            }

            // Coolant infrastructure standing outside the protective energy shield
            SpawnIfFound(parent, IdSphericalTank, -424f, -252f, groundY, 20f, 16.5f, 0.30f, null);
            SpawnIfFound(parent, IdPressureValve, -420f, -328f, groundY, 45f, 8.8f, 0.25f, null);
            SpawnIfFound(parent, IdFactoryPipe, -430f, -290f, groundY, 0f, 8.5f, 0.25f, null);

            // Resilient ash ferns thriving around the dome's filtered moisture ring
            ScatterGroup(parent, new[] { IdAshFern },
                -320f, -280f, 96f, 146f, 20, 3501, groundY, keepClear, 0.80f, 1.35f, 0.08f, 6f, ashFloraTint);
            ScatterGroup(parent, new[] { IdSulfurCrystal, IdSlagRock },
                -320f, -280f, 102f, 165f, 24, 3502, groundY, keepClear, 0.85f, 1.32f, 0.12f, 7f, basaltTint);
            ScatterGroup(parent, new[] { IdCanyonCliff },
                -320f, -280f, 140f, 185f, 5, 3503, groundY, keepClear, 0.90f, 1.25f, 0.6f, 4f, basaltTint);
        }

        // ------------------------------------------------------------------ H6: Abyssal Excavation Pits (S) & Antechamber
        private static void DressExcavationPitsS(
            Transform parent,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear,
            Func<float, float, bool> keepClearAllowDeck,
            Color basaltTint,
            Color sootTint)
        {
            // Deep excavation mine tunnels cut into the southern caldera cliff wall
            SpawnIfFound(parent, IdMineTunnel, -24f, -456f, groundY, 10f, 13.5f, 0.45f, basaltTint);
            SpawnIfFound(parent, IdMineTunnel, 66f, -454f, groundY, -5f, 14.0f, 0.45f, basaltTint);
            SpawnIfFound(parent, IdMineTunnel, 146f, -424f, groundY, -28f, 12.5f, 0.45f, basaltTint);

            // Slag chutes emptying into the south molten gorge
            SpawnAtY(parent, IdSlagWaterfallPipe, 12f, -198f, -1.5f, 175f, 18f, 0.0f, sootTint);
            SpawnAtY(parent, IdSlagWaterfallPipe, 126f, -206f, -1.5f, 168f, 18f, 0.0f, sootTint);

            // Acid processing tank farm & magnetic polarity spires
            SpawnIfFound(parent, IdTanksKit, 134f, -418f, groundY, 160f, 13.0f, 0.25f, sootTint);
            SpawnIfFound(parent, IdTanksKit, -56f, -408f, groundY, -165f, 12.5f, 0.25f, sootTint);
            SpawnIfFound(parent, IdIndustrialSilo, 176f, -402f, groundY, 45f, 25.0f, 0.35f, sootTint);
            SpawnIfFound(parent, IdMagneticSpire, -72f, -426f, groundY, 32f, 12.2f, 0.25f, null);
            SpawnIfFound(parent, IdMagneticSpire, 118f, -432f, groundY, -44f, 13.0f, 0.25f, null);
            SpawnIfFound(parent, IdMagneticSpire, 208f, -378f, groundY, 115f, 11.8f, 0.25f, null);

            SpawnIfFound(parent, IdRockMesa, -128f, -472f, groundY, 35f, 34f, 1.2f, basaltTint);
            SpawnIfFound(parent, IdRockMesa, 116f, -476f, groundY, -25f, 36f, 1.2f, basaltTint);

            // Battlefield weapon racks around the Antechamber perimeter (R >= 26m > 14m, clear of interactables & miniboss)
            float antX = FerrumIXWorldData.AntechamberCenterX;
            float antZ = FerrumIXWorldData.AntechamberCenterZ;
            float[] antRackAnglesDeg = { 130f, 200f, 275f };
            for (int i = 0; i < antRackAnglesDeg.Length; i++)
            {
                float rad = antRackAnglesDeg[i] * Mathf.Deg2Rad;
                float rx = antX + Mathf.Cos(rad) * 28f;
                float rz = antZ + Mathf.Sin(rad) * 26f;
                if (!keepClearAllowDeck(rx, rz))
                {
                    float faceYaw = Mathf.Atan2(antX - rx, antZ - rz) * Mathf.Rad2Deg;
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        parent, s_specWeaponRack, rx, rz, (_, _) => FerrumIXWorldData.AntechamberY,
                        faceYaw, s_specWeaponRack.NominalHeightMeters,
                        embedMeters: 0.04f, tint: sootTint);
                }
            }

            ScatterGroup(parent, new[] { IdSulfurCrystal, IdSlagRock, IdGroundDebrisScrap },
                60f, -360f, 88f, 158f, 40, 3601, groundY, keepClear, 0.80f, 1.38f, 0.12f, 8f, basaltTint);
        }

        // ------------------------------------------------------------------ H7: Kargos Magma Caldera (SE)
        private static void DressKargosMagmaCalderaSE(
            Transform parent,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear,
            Func<float, float, bool> keepClearAllowDeck,
            Color basaltTint)
        {
            float cx = FerrumIXWorldData.ArenaCenterX;
            float cz = FerrumIXWorldData.ArenaCenterZ;

            // Entrance vector from Antechamber (175,-310) -> Arena (290,-240)
            float dirX = cx - FerrumIXWorldData.AntechamberCenterX;
            float dirZ = cz - FerrumIXWorldData.AntechamberCenterZ;
            float dirLen = Mathf.Max(0.001f, Mathf.Sqrt(dirX * dirX + dirZ * dirZ));
            dirX /= dirLen;
            dirZ /= dirLen;
            float perpX = -dirZ;
            float perpZ = dirX;
            float inwardBaseYaw = Mathf.Atan2(-dirX, -dirZ) * Mathf.Rad2Deg;

            // Monumental Smelter Throne framing the backdrop directly opposite the Blast Gate ramp
            // Strictly outside R=56m combat floor (at R=66m) and well clear of Kinetic Crystal Altar (322,-214)
            SpawnAtY(parent, IdKargosThrone,
                cx + dirX * 66f, cz + dirZ * 66f, -0.35f,
                inwardBaseYaw, 22.0f, 0.0f, null, emissiveClamp: 2.3f);

            // Twin Slag Lift Platforms framing the arena flanks outside combat volume (R=63m)
            SpawnAtY(parent, IdSlagLift,
                cx + perpX * 63f, cz + perpZ * 63f, -0.45f,
                inwardBaseYaw + 90f, 14.5f, 0.0f, null, emissiveClamp: 2.0f);
            SpawnAtY(parent, IdSlagLift,
                cx - perpX * 63f, cz - perpZ * 63f, -0.45f,
                inwardBaseYaw - 90f, 14.5f, 0.0f, null, emissiveClamp: 2.0f);

            // Conduit arches & plasma crucibles forming a dramatic boss amphitheater rim (all outside R=58m!)
            float[] archOffsetsDeg = { -66f, -34f, 34f, 66f };
            float baseAngleRad = Mathf.Atan2(dirZ, dirX);
            for (int i = 0; i < archOffsetsDeg.Length; i++)
            {
                float ang = baseAngleRad + archOffsetsDeg[i] * Mathf.Deg2Rad;
                float ax = cx + Mathf.Cos(ang) * 62f;
                float az = cz + Mathf.Sin(ang) * 62f;
                float faceYaw = Mathf.Atan2(cx - ax, cz - az) * Mathf.Rad2Deg;
                SpawnAtY(parent, IdConduitArch, ax, az, -0.30f, faceYaw, 13.5f, 0.0f, null);

                float px = cx + Mathf.Cos(ang) * 69f;
                float pz = cz + Mathf.Sin(ang) * 69f;
                SpawnAtY(parent, IdPlasmaCrucible, px, pz, -0.50f, faceYaw, 9.8f, 0.0f, null, emissiveClamp: 2.2f);
            }

            // Ground debris scrap mounds flanking the Kargos Caldera rim (R = 65.5..68m >= ArenaRadius + 8f)
            float[] scrapOffsetsDeg = { -78f, -50f, -18f, 18f, 50f, 78f };
            for (int i = 0; i < scrapOffsetsDeg.Length; i++)
            {
                float ang = baseAngleRad + scrapOffsetsDeg[i] * Mathf.Deg2Rad;
                float radius = FerrumIXWorldData.ArenaRadius + 9.5f + (i % 2) * 2.5f;
                float sx = cx + Mathf.Cos(ang) * radius;
                float sz = cz + Mathf.Sin(ang) * radius;
                if (keepClearAllowDeck(sx, sz))
                    continue;
                float faceYaw = Mathf.Atan2(cx - sx, cz - sz) * Mathf.Rad2Deg + (i % 2 == 0 ? 18f : -22f);
                SpawnAtY(parent, IdGroundDebrisScrap, sx, sz, -0.45f, faceYaw, 2.1f + (i % 2) * 0.65f, 0.0f, basaltTint);
            }

            // Armored grated deck spurs on the side flanks
            float[] deckOffsetsDeg = { -90f, 90f, 0f };
            for (int i = 0; i < deckOffsetsDeg.Length; i++)
            {
                float ang = baseAngleRad + deckOffsetsDeg[i] * Mathf.Deg2Rad;
                float dx = cx + Mathf.Cos(ang) * 58.5f;
                float dz = cz + Mathf.Sin(ang) * 58.5f;
                float faceYaw = Mathf.Atan2(cx - dx, cz - dz) * Mathf.Rad2Deg;
                SpawnAtY(parent, IdGratedDeck, dx, dz, -0.15f, faceYaw, 0.5f, 0.10f, null, allowOnWalkable: true);
            }

            // Magma cascades & slag chutes pouring into the circular lava moat around Kargos
            float[] cascadeDeg = { -115f, -50f, 18f, 78f };
            for (int i = 0; i < cascadeDeg.Length; i++)
            {
                float ang = baseAngleRad + cascadeDeg[i] * Mathf.Deg2Rad;
                float mx = cx + Mathf.Cos(ang) * 108f;
                float mz = cz + Mathf.Sin(ang) * 108f;
                float faceYaw = Mathf.Atan2(cx - mx, cz - mz) * Mathf.Rad2Deg;
                SpawnAtY(parent, IdMagmaCascade, mx, mz, -6.0f, faceYaw, 32.0f, 0.0f, null, emissiveClamp: 2.2f);
            }

            SpawnAtY(parent, IdSlagWaterfallPipe, 296f, -150f, -1.0f, -176f, 19.0f, 0.0f, null);
            SpawnAtY(parent, IdSlagWaterfallPipe, 392f, -242f, -1.0f, -90f, 19.0f, 0.0f, null);

            // Volcanic cliff amphitheater behind the lava moat (skips refinery citadel at (391,-179) & approach ramp)
            float[] cliffDeg = { -135f, -92f, -45f, 38f, 82f, 118f };
            for (int i = 0; i < cliffDeg.Length; i++)
            {
                float ang = baseAngleRad + cliffDeg[i] * Mathf.Deg2Rad;
                float rx = cx + Mathf.Cos(ang) * 124f;
                float rz = cz + Mathf.Sin(ang) * 124f;
                if (keepClear(rx, rz))
                    continue;
                string id = i % 2 == 0 ? IdCanyonCliff : IdRockMesa;
                float faceYaw = Mathf.Atan2(cx - rx, cz - rz) * Mathf.Rad2Deg + 15f * (i % 3 - 1);
                SpawnIfFound(parent, id, rx, rz, groundY, faceYaw, id == IdRockMesa ? 36f : 30f, 1.4f, basaltTint);
            }
        }

        // ------------------------------------------------------------------ Global Outer Rim Horizon Framing & Dead-Zone Industrial Dressing
        private static void DressOuterCalderaHorizon(
            Transform parent,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear,
            Func<float, float, bool> keepClearOuterRing,
            Color basaltTint,
            Color sootTint,
            Color ashFloraTint)
        {
            // 2.5-3x denser caldera horizon rock, slag, crystal, spire & ash-fern scatter (inner ring)
            ScatterGroup(parent, new[] { IdCanyonCliff, IdRockMesa },
                0f, 0f, 240f, 470f, 52, 3701, groundY, keepClear, 0.90f, 1.48f, 1.5f, 3f, basaltTint);
            ScatterGroup(parent, new[] { IdSlagRock, IdSulfurCrystal, IdMagneticSpire },
                0f, 0f, 150f, 460f, 136, 3702, groundY, keepClear, 0.80f, 1.48f, 0.16f, 8f, basaltTint);
            ScatterGroup(parent, new[] { IdAshFern },
                0f, 0f, 150f, 430f, 64, 3703, groundY, keepClear, 0.80f, 1.35f, 0.08f, 6f, ashFloraTint);

            // Modest outer frontier basalt ring scatter (R = 520..900m, volcanic monoliths, slag rocks & scrap debris, collider-stripped)
            ScatterGroup(parent, new[] { IdCanyonCliff, IdRockMesa, IdMagneticSpire },
                0f, 0f, 520f, 900f, 24, 3721, groundY, keepClearOuterRing, 0.95f, 1.50f, 1.2f, 4f, basaltTint);
            ScatterGroup(parent, new[] { IdSlagRock, IdSulfurCrystal, IdGroundDebrisScrap },
                0f, 0f, 520f, 900f, 48, 3722, groundY, keepClearOuterRing, 0.85f, 1.45f, 0.18f, 8f, basaltTint);

            DressDeadZoneIndustrialPerimeters(parent, groundY, keepClear, basaltTint, sootTint);
        }

        private static void DressDeadZoneIndustrialPerimeters(
            Transform parent,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear,
            Color basaltTint,
            Color sootTint)
        {
            void SafeSpawn(string id, float x, float z, float yaw, float height, float embed, Color? tint)
            {
                if (keepClear(x, z)) return;
                SpawnIfFound(parent, id, x, z, groundY, yaw, height, embed, tint);
            }

            // Center-East dead zone (0..200, -100..50): slag spires, derelict tanks, pipe runs & valve manifold
            SafeSpawn(IdIndustrialSilo, 14f, -44f, 22f, 24f, 0.35f, sootTint);
            SafeSpawn(IdTanksKit, 70f, -35f, -35f, 13.5f, 0.25f, sootTint);
            SafeSpawn(IdSphericalTank, 126f, -56f, 60f, 16.5f, 0.35f, sootTint);
            SafeSpawn(IdFactoryPipe, 168f, -82f, 18f, 9.2f, 0.25f, sootTint);
            SafeSpawn(IdPressureValve, 46f, 24f, 115f, 9.4f, 0.25f, null);
            SafeSpawn(IdMagneticSpire, 114f, -14f, -40f, 14.0f, 0.30f, null);
            SafeSpawn(IdSlagRock, 184f, -12f, 75f, 9.5f, 0.35f, basaltTint);
            ScatterGroup(parent, new[] { IdSlagRock, IdSulfurCrystal, IdMagneticSpire },
                95f, -30f, 18f, 108f, 24, 3711, groundY, keepClear, 0.78f, 1.38f, 0.16f, 8f, basaltTint);

            // West strip dead zone (-450..-300, -100..150): derelict refinery corridor & basalt escarpments
            SafeSpawn(IdIndustrialSilo, -362f, 118f, 84f, 26f, 0.35f, sootTint);
            SafeSpawn(IdCanyonCliff, -418f, 96f, 95f, 28f, 1.2f, basaltTint);
            SafeSpawn(IdTanksKit, -356f, 24f, 14f, 13.5f, 0.25f, sootTint);
            SafeSpawn(IdSphericalTank, -424f, 14f, -20f, 17f, 0.35f, sootTint);
            SafeSpawn(IdFactoryPipe, -364f, -56f, 92f, 9.5f, 0.25f, sootTint);
            SafeSpawn(IdPressureValve, -424f, -74f, 55f, 9.6f, 0.25f, null);
            SafeSpawn(IdMagneticSpire, -358f, -110f, 140f, 13.8f, 0.30f, null);
            SafeSpawn(IdRockMesa, -436f, -128f, 62f, 30f, 1.3f, basaltTint);
            ScatterGroup(parent, new[] { IdSlagRock, IdAshFern, IdMagneticSpire },
                -392f, 8f, 20f, 128f, 28, 3712, groundY, keepClear, 0.76f, 1.36f, 0.14f, 8f, basaltTint);

            // Outer 4 corners (±370..465, ±345..460): terraced basalt cliffs, spires & tank farms
            SafeSpawn(IdRockMesa, -445f, 435f, 42f, 34f, 1.5f, basaltTint);
            SafeSpawn(IdMagneticSpire, -385f, 455f, 110f, 15.0f, 0.35f, null);
            SafeSpawn(IdCanyonCliff, -464f, 396f, 135f, 30f, 1.4f, basaltTint);

            SafeSpawn(IdRockMesa, 436f, 424f, -130f, 34f, 1.5f, basaltTint);
            SafeSpawn(IdIndustrialSilo, 376f, 444f, 25f, 27f, 0.35f, sootTint);
            SafeSpawn(IdCanyonCliff, 458f, 356f, -95f, 30f, 1.4f, basaltTint);

            SafeSpawn(IdRockMesa, -444f, -434f, 22f, 36f, 1.5f, basaltTint);
            SafeSpawn(IdTanksKit, -376f, -448f, 65f, 14.0f, 0.25f, sootTint);
            SafeSpawn(IdCanyonCliff, -464f, -396f, 18f, 31f, 1.4f, basaltTint);

            SafeSpawn(IdRockMesa, 440f, -420f, -48f, 36f, 1.5f, basaltTint);
            SafeSpawn(IdMagneticSpire, 370f, -444f, -85f, 15.2f, 0.35f, null);
            SafeSpawn(IdCanyonCliff, 458f, -346f, -112f, 32f, 1.4f, basaltTint);

            // Extra East / North / South rim anchors
            SafeSpawn(IdIndustrialSilo, 426f, 126f, -18f, 26f, 0.35f, sootTint);
            SafeSpawn(IdSphericalTank, 444f, 40f, 45f, 17f, 0.35f, sootTint);
            SafeSpawn(IdTanksKit, 434f, -154f, -80f, 13.5f, 0.25f, sootTint);
            SafeSpawn(IdMagneticSpire, -240f, 460f, 28f, 14.5f, 0.35f, null);
            SafeSpawn(IdCanyonCliff, 240f, 450f, -38f, 30f, 1.4f, basaltTint);
            SafeSpawn(IdTanksKit, -210f, -454f, 120f, 13.5f, 0.25f, sootTint);
            SafeSpawn(IdMagneticSpire, 240f, -440f, -22f, 14.2f, 0.35f, null);
        }

        // ------------------------------------------------------------------ Keep-Clear & Spawn Helpers
        private static List<KeepClearZone> BuildKeepClearZones(FerrumIXBuiltWorld world)
        {
            var zones = new List<KeepClearZone>(64);

            // Spawn point
            zones.Add(new KeepClearZone(FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ, 16f));

            // Kargos central combat volume (kept 100% open!)
            zones.Add(new KeepClearZone(
                FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ,
                FerrumIXWorldData.ArenaRadius - 2f));

            // South Civic Dome central sanctuary interior (Dr. Neda, workers, shelters, medic pod)
            zones.Add(new KeepClearZone(-320f, -280f, 28f));

            // Refinery Citadel tower footprint aligned behind Throne axis so cliffs do not clip it
            zones.Add(new KeepClearZone(391f, -179f, 36f));

            // All interactable asset slots (checkpoints, beacon, Dante, Neda, medic, manometers, blast gate, altar, chests)
            var slots = FerrumIXWorldData.GetWorldAssetSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s == null || !s.IsInteractable)
                    continue;
                float r = Mathf.Max(8.0f, s.InteractRadiusMeters + 3.5f);
                zones.Add(new KeepClearZone(s.PosX, s.PosZ, r));
            }

            // All 6 lore shrines
            var shrines = FerrumIXWorldData.GetLoreShrines();
            for (int i = 0; i < shrines.Count; i++)
            {
                var sh = shrines[i];
                if (sh == null) continue;
                zones.Add(new KeepClearZone(sh.PosX, sh.PosZ, 8.0f));
            }

            // All enemy spawns (protect patrol volumes)
            var enemies = FerrumIXWorldData.GetEnemySpawns();
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null) continue;
                float r = e.IsFinalBoss ? 18f : (e.IsMiniBoss ? 13f : Mathf.Max(8.5f, e.PatrolRadius + 2f));
                zones.Add(new KeepClearZone(e.PosX, e.PosZ, r));
            }

            // Runtime interactables (defensive guard if any moved dynamically)
            if (world != null && world.Interactables != null)
            {
                for (int i = 0; i < world.Interactables.Count; i++)
                {
                    var st = world.Interactables[i];
                    if (st == null) continue;
                    Vector3 p = st.transform.position;
                    float r = Mathf.Max(8.0f, st.SearchRadiusMeters + 3.0f);
                    zones.Add(new KeepClearZone(p.x, p.z, r));
                }
            }

            return zones;
        }

        private static bool IsInsideKeepClearZones(float x, float z, List<KeepClearZone> zones)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                float dx = x - zones[i].X;
                float dz = z - zones[i].Z;
                if (dx * dx + dz * dz < zones[i].RadiusSq)
                    return true;
            }
            return false;
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void SpawnIfFound(
            Transform parent,
            string id,
            float x,
            float z,
            Func<float, float, float> sampleGroundY,
            float yawDeg,
            float targetHeightMeters,
            float embedMeters,
            Color? tint,
            float emissiveClamp = -1f,
            bool allowOnWalkable = false)
        {
            if (!FerrumIXPhase3DriveAssetCatalog.TryGet(id, out PlanetaryDriveAssetSpec spec))
                return;

            float safeX = x;
            float safeZ = z;
            if (!allowOnWalkable && !TryResolveOffWalkable(
                    x, z, sampleGroundY, targetHeightMeters, embedMeters,
                    fixedWorldY: false, fixedY: 0f, out safeX, out safeZ))
                return;

            PlanetaryDriveKitDresserBase.SpawnFitted(
                parent, spec, safeX, safeZ, sampleGroundY, yawDeg,
                targetHeightMeters: targetHeightMeters,
                embedMeters: embedMeters,
                tint: tint,
                emissiveClamp: emissiveClamp);
        }

        private static void SpawnAtY(
            Transform parent,
            string id,
            float x,
            float z,
            float worldY,
            float yawDeg,
            float targetHeightMeters,
            float embedMeters,
            Color? tint,
            float emissiveClamp = -1f,
            bool allowOnWalkable = false)
        {
            if (!FerrumIXPhase3DriveAssetCatalog.TryGet(id, out PlanetaryDriveAssetSpec spec))
                return;

            float safeX = x;
            float safeZ = z;
            if (!allowOnWalkable && !TryResolveOffWalkable(
                    x, z, null, targetHeightMeters, embedMeters,
                    fixedWorldY: true, fixedY: worldY, out safeX, out safeZ))
                return;

            PlanetaryDriveKitDresserBase.SpawnFitted(
                parent, spec, safeX, safeZ, (px, pz) => worldY, yawDeg,
                targetHeightMeters: targetHeightMeters,
                embedMeters: embedMeters,
                tint: tint,
                emissiveClamp: emissiveClamp);
        }

        /// <summary>
        /// Ensures a prop whose top would protrude above a walkable road or deck is shifted
        /// deterministically off the walkable surface while preserving lava/acid domain membership.
        /// Props seated strictly below a deck ceiling are left untouched.
        /// </summary>
        private static bool TryResolveOffWalkable(
            float x,
            float z,
            Func<float, float, float> sampleGroundY,
            float targetHeightMeters,
            float embedMeters,
            bool fixedWorldY,
            float fixedY,
            out float resolvedX,
            out float resolvedZ)
        {
            resolvedX = x;
            resolvedZ = z;

            float baseY = fixedWorldY ? fixedY : (sampleGroundY != null ? sampleGroundY(x, z) : 0f);
            float propTopY = baseY - embedMeters + targetHeightMeters;
            float floorY = FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (!walkable || propTopY <= floorY - 0.1f)
                return true;

            bool origInLava = FerrumIXWorldData.IsMoltenLavaChannel(x, z);
            bool origInAcid = FerrumIXWorldData.IsAcidTrench(x, z);

            const int angleSteps = 16;
            for (float dist = 4f; dist <= 64f; dist += 4f)
            {
                for (int i = 0; i < angleSteps; i++)
                {
                    float ang = (i * (Mathf.PI * 2f)) / angleSteps;
                    float cx = x + Mathf.Cos(ang) * dist;
                    float cz = z + Mathf.Sin(ang) * dist;
                    if (!origInAcid && FerrumIXWorldData.IsAcidTrench(cx, cz))
                        continue;
                    if (!origInLava && FerrumIXWorldData.IsMoltenLavaChannel(cx, cz))
                        continue;
                    if (origInLava && !FerrumIXWorldData.IsMoltenLavaChannel(cx, cz))
                        continue;

                    FerrumIXWorldData.SampleWalkableFloorY(cx, cz, out bool cWalkable);
                    if (cWalkable)
                        continue;

                    resolvedX = cx;
                    resolvedZ = cz;
                    return true;
                }
            }

            return false;
        }

        private static void ScatterGroup(
            Transform parent,
            string[] ids,
            float centerX,
            float centerZ,
            float minRadius,
            float maxRadius,
            int count,
            int seed,
            Func<float, float, float> sampleGroundY,
            Func<float, float, bool> keepClear,
            float heightScaleMin,
            float heightScaleMax,
            float embedMeters,
            float maxTiltDeg,
            Color? tint)
        {
            IReadOnlyList<PlanetaryDriveAssetSpec> specs = FerrumIXPhase3DriveAssetCatalog.GetMany(ids);
            if (specs == null || specs.Count == 0)
                return;

            PlanetaryDriveKitDresserBase.ScatterRing(
                parent, specs, centerX, centerZ, minRadius, maxRadius, count, seed,
                sampleGroundY, keepClear,
                heightScaleMin: heightScaleMin,
                heightScaleMax: heightScaleMax,
                embedMeters: embedMeters,
                maxTiltDeg: maxTiltDeg,
                tint: tint);
        }
    }
}
