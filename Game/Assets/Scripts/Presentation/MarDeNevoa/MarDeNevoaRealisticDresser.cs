using System;
using System.Collections.Generic;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Presentation.MarDeNevoa
{
    /// <summary>
    /// Strictly idempotent DriveKit environment dresser for <b>Fase 9 -- Mar de Nevoa Omega</b>.
    /// Explicitly populates all 18 assets from <see cref="MarDeNevoaPhase9DriveAssetCatalog"/>
    /// across all 7 habitats (Proa, West Reef, South Convoy, Lighthouse Eye, East Turbines,
    /// Sextant Corsair Deck, and Imperial Dreadnought Arena perimeter outside R = 56m) plus the
    /// outer ionic storm horizon ring, keeping walkable decks, bridges, spawn, NPCs,
    /// interactables, checkpoints, chests, shrines, storm hazard zones, and enemy patrol radii
    /// completely unobstructed (colliders stripped on all decorative kit props).
    /// </summary>
    public static class MarDeNevoaRealisticDresser
    {
        public const string DressedRootName = "MarDeNevoa_DriveKit_Dressed";

        private const float DefaultEmissiveClamp = 1.95f;
        private const float ArenaClearRadius = MarDeNevoaWorldData.ArenaRadius + 4.5f;

        private static readonly PlanetaryDriveAssetSpec s_fdShipHullWreckSpec = new PlanetaryDriveAssetSpec(
            "fd_ship_hull_wreck_a",
            "Models/EnvironmentKit/Phase7/fd_ship_hull_wreck_a",
            "fd_ship_hull_wreck_a",
            PlanetaryDriveAssetCategory.WreckIndustrial,
            9.50f);

        private static readonly PlanetaryDriveAssetSpec s_weaponRackSpec = new PlanetaryDriveAssetSpec(
            "clt_battlefield_weapon_rack",
            "Models/EnvironmentKit/Phase11_SharedArenas/clt_battlefield_weapon_rack",
            "clt_battlefield_weapon_rack",
            PlanetaryDriveAssetCategory.PropClutter,
            2.05f);

        private static readonly PlanetaryDriveAssetSpec s_supplyWagonSpec = new PlanetaryDriveAssetSpec(
            "clt_wooden_supply_wagon",
            "Models/EnvironmentKit/Phase11_SharedArenas/clt_wooden_supply_wagon",
            "clt_wooden_supply_wagon",
            PlanetaryDriveAssetCategory.PropClutter,
            2.65f);

        private static readonly PlanetaryDriveAssetSpec[] s_shipHullWreckPool = { s_fdShipHullWreckSpec };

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
            public float ClearHalfWidthSq;

            public BridgeCorridor(float ax, float az, float bx, float bz, float clearHalfWidth)
            {
                Ax = ax;
                Az = az;
                Bx = bx;
                Bz = bz;
                ClearHalfWidthSq = clearHalfWidth * clearHalfWidth;
            }
        }

        private static KeepClearPoint[] s_keepClearPoints;

        // Walkable gangway/bridge/sky-bridge corridors matching MarDeNevoaWorldData.SampleWalkableFloorY
        private static readonly BridgeCorridor[] WalkableCorridors =
        {
            new BridgeCorridor(-335f, -224f, -335f, -136f, 26f), // Gangway Bow -> Freighters
            new BridgeCorridor(-345f,  -78f, -125f,  -78f, 18f), // SkyBridge Freighter South
            new BridgeCorridor(-345f,   22f, -125f,   22f, 20f), // SkyBridge Freighter Mid
            new BridgeCorridor(-345f,  117f, -125f,  117f, 18f), // SkyBridge Freighter North
            new BridgeCorridor(-128f,   20f,  -50f,   20f, 20f), // Bridge Freighter 3 -> Lighthouse
            new BridgeCorridor(-274f, -315f, -175f, -315f, 30f), // Bridge Bow -> Reef West
            new BridgeCorridor( -45f, -315f,   80f, -315f, 24f), // Bridge Reef West -> Reef East
            new BridgeCorridor( 205f, -290f,  300f, -220f, 26f), // Bridge Reef East -> Reef SE
            new BridgeCorridor(  20f, -260f,   20f,  -55f, 32f), // Causeway Reefs -> Lighthouse
            new BridgeCorridor(  95f,   20f,  220f,   20f, 26f), // Bridge Lighthouse -> Turbines
            new BridgeCorridor( 322f, -128f,  322f,  -80f, 32f), // Bridge Reef SE -> Turbines
            new BridgeCorridor( 272f,   95f,  272f,  265f, 36f), // Spine Turbines North -> Dreadnought
            new BridgeCorridor(-322f,  140f, -322f,  215f, 28f), // Bridge Freighter 1 -> Corsairs
            new BridgeCorridor(-162f,  135f, -162f,  215f, 28f), // Bridge Freighter 3 -> Corsairs
            new BridgeCorridor(-105f,  297f,   15f,  297f, 28f), // Bridge Corsairs -> Dreadnought
            new BridgeCorridor(  20f,   95f,   20f,  235f, 36f), // Bridge Lighthouse -> Dreadnought
            // 4 broad N/S/E/W outer convoy pier causeways extending to ±980m (width 52m + 4m clearance)
            new BridgeCorridor(  20f,  384f,   20f,  980f, 30f), // North causeway
            new BridgeCorridor(   0f, -980f,    0f, -330f, 30f), // South causeway
            new BridgeCorridor(-980f,    0f, -370f,    0f, 30f), // West causeway
            new BridgeCorridor( 400f,    0f,  980f,    0f, 30f), // East causeway
        };

        public static void EnsureDressed(MarDeNevoaBuiltWorld world)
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

            Func<float, float, float> deckOrSeaY = SampleDeckOrSeaY;
            Func<float, float, float> seaY = MarDeNevoaTerrainSculptRules.SampleTerrainSculptedY;
            Func<float, float, bool> keepClear = IsKeepClear;

            DressProwUnmappedTide(root, deckOrSeaY, seaY, keepClear);
            DressWestReefAndSouthConvoy(root, deckOrSeaY, seaY, keepClear);
            DressLighthouseEye(root, deckOrSeaY, seaY, keepClear);
            DressEastTurbineGraveyard(root, deckOrSeaY, seaY, keepClear);
            DressSextantCorsairDeck(root, deckOrSeaY, seaY, keepClear);
            DressImperialDreadnoughtArena(root, deckOrSeaY, seaY);
            DressOuterConvoyReefRing(root, deckOrSeaY, seaY, keepClear);
            DressOuterStormHorizonRing(root, seaY, keepClear);
        }

        /// <summary>
        /// Habitat 1: Bow of the Unmapped Tide (SW, centered at -350, -310, Y = 0m).
        /// </summary>
        private static void DressProwUnmappedTide(
            Transform root,
            Func<float, float, float> deckOrSeaY,
            Func<float, float, float> seaY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_01_ProaMareSemMapa");
            if (host == null) return;

            TrySpawn(host, "f9_corsair_prow_command_deck", -418f, -352f, deckOrSeaY, 32f, 8.8f, 0.16f);
            TrySpawn(host, "f9_ionic_maelstrom_mast", -416f, -278f, deckOrSeaY, 18f, 13.5f, 0.22f);
            TrySpawn(host, "f9_chained_column_sconce", -388f, -234f, deckOrSeaY, 145f, 5.2f, 0.12f);
            TrySpawn(host, "f9_chained_column_sconce", -286f, -236f, deckOrSeaY, -145f, 5.2f, 0.12f);
            TrySpawn(host, "f9_industrial_flood_lights", -412f, -326f, deckOrSeaY, 90f, 4.4f, 0.10f);
            TrySpawn(host, "f9_industrial_hazard_barrel", -416f, -296f, deckOrSeaY, 24f, 1.5f, 0.08f);
            TrySpawn(host, "vm_wooden_pier", -288f, -384f, deckOrSeaY, 15f, 3.2f, 0.14f);
            TrySpawn(host, "vm_harbor_lantern", -398f, -388f, deckOrSeaY, 12f, 3.8f, 0.10f);
            TrySpawn(host, "vm_harbor_lantern", -282f, -264f, deckOrSeaY, -28f, 3.8f, 0.10f);
            TrySpawn(host, "aq_shipwreck_ribs_anchor", -448f, -342f, seaY, 48f, 13.0f, 1.1f);
            TrySpawnSpec(host, s_weaponRackSpec, -404f, -340f, deckOrSeaY, 48f, 2.15f, 0.10f);
            TrySpawnSpec(host, s_weaponRackSpec, -396f, -264f, deckOrSeaY, 128f, 2.10f, 0.10f);
            TrySpawnSpec(host, s_supplyWagonSpec, -398f, -372f, deckOrSeaY, 16f, 2.70f, 0.12f);
            TrySpawnSpec(host, s_supplyWagonSpec, -296f, -374f, deckOrSeaY, -24f, 2.65f, 0.12f);

            IReadOnlyList<PlanetaryDriveAssetSpec> prowScatter = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                "f9_custom_ionic_salt_reef_spire",
                "aq_shipwreck_ribs_anchor",
                "f9_industrial_hazard_barrel");
            if (prowScatter != null && prowScatter.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, prowScatter, -350f, -310f, 108f, 150f, 12, 90101, seaY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.45f, embedMeters: 0.75f, maxTiltDeg: 8f);
            }
        }

        /// <summary>
        /// Habitats 2 &amp; 3: South Convoy Freighters (-250, 10) and West/South/SE Ionic Salt Reefs (70, -310).
        /// </summary>
        private static void DressWestReefAndSouthConvoy(
            Transform root,
            Func<float, float, float> deckOrSeaY,
            Func<float, float, float> seaY,
            Func<float, float, bool> keepClear)
        {
            Transform convoyHost = EnsureSubGroup(root, "Habitat_02_SouthConvoyFreighters");
            if (convoyHost != null)
            {
                TrySpawn(convoyHost, "f9_custom_refugee_cargo_pontoon", -398f, -38f, seaY, 14f, 8.8f, 0.9f);
                TrySpawn(convoyHost, "f9_custom_refugee_cargo_pontoon", -396f, 68f, seaY, -12f, 9.2f, 0.9f);
                TrySpawn(convoyHost, "f9_custom_refugee_cargo_pontoon", -114f, -46f, seaY, 168f, 8.6f, 0.9f);

                TrySpawn(convoyHost, "f9_industrial_overhead_crane", -364f, 128f, deckOrSeaY, 90f, 10.5f, 0.14f);
                TrySpawn(convoyHost, "f9_industrial_heavy_compressor", -264f, -112f, deckOrSeaY, 0f, 3.8f, 0.10f);
                TrySpawn(convoyHost, "f9_modular_industrial_pipes", -138f, -104f, deckOrSeaY, 90f, 4.2f, 0.12f);
                TrySpawn(convoyHost, "f9_modular_industrial_pipes", -362f, -116f, deckOrSeaY, 0f, 4.2f, 0.12f);
                TrySpawn(convoyHost, "f9_industrial_hazard_barrel", -228f, 138f, deckOrSeaY, 35f, 1.5f, 0.08f);
                TrySpawn(convoyHost, "f9_industrial_flood_lights", -136f, 94f, deckOrSeaY, -90f, 4.6f, 0.10f);
                TrySpawn(convoyHost, "f7_broken_deck_walkway_4m", -292f, -126f, seaY, 8f, 3.2f, 0.55f);
                TrySpawn(convoyHost, "vm_wooden_pier", -292f, 140f, seaY, -6f, 3.4f, 0.45f);
                TrySpawn(convoyHost, "vm_harbor_lantern", -366f, 88f, deckOrSeaY, 0f, 4.0f, 0.10f);
                TrySpawn(convoyHost, "vm_harbor_lantern", -224f, -38f, deckOrSeaY, 0f, 4.0f, 0.10f);

                // Dead-zone cargo & storm beacon clusters on parallel Freighter 1/2/3 decks
                TrySpawn(convoyHost, "f9_industrial_hazard_barrel", -364f, -46f, deckOrSeaY, 18f, 1.5f, 0.08f);
                TrySpawn(convoyHost, "f9_industrial_heavy_compressor", -316f, -42f, deckOrSeaY, 90f, 3.6f, 0.10f);
                TrySpawn(convoyHost, "vm_harbor_lantern", -362f, -62f, deckOrSeaY, 0f, 3.8f, 0.10f);
                TrySpawn(convoyHost, "f9_modular_industrial_pipes", -364f, 58f, deckOrSeaY, 0f, 4.0f, 0.12f);
                TrySpawn(convoyHost, "f9_industrial_flood_lights", -316f, 64f, deckOrSeaY, -90f, 4.4f, 0.10f);
                TrySpawn(convoyHost, "f9_industrial_hazard_barrel", -266f, -24f, deckOrSeaY, 64f, 1.5f, 0.08f);
                TrySpawn(convoyHost, "f9_industrial_heavy_compressor", -266f, 62f, deckOrSeaY, 0f, 3.6f, 0.10f);
                TrySpawn(convoyHost, "f9_chained_column_sconce", -228f, 60f, deckOrSeaY, -90f, 4.8f, 0.12f);
                TrySpawn(convoyHost, "f9_chained_column_sconce", -228f, -32f, deckOrSeaY, -90f, 4.8f, 0.12f);
                TrySpawn(convoyHost, "f9_industrial_hazard_barrel", -138f, -50f, deckOrSeaY, 22f, 1.5f, 0.08f);
                TrySpawn(convoyHost, "f9_industrial_heavy_compressor", -138f, 62f, deckOrSeaY, 180f, 3.6f, 0.10f);
                TrySpawn(convoyHost, "vm_harbor_lantern", -174f, 58f, deckOrSeaY, 0f, 3.8f, 0.10f);
                TrySpawn(convoyHost, "f9_industrial_hazard_barrel", -176f, -108f, deckOrSeaY, 48f, 1.5f, 0.08f);
                TrySpawn(convoyHost, "f9_industrial_flood_lights", -222f, -108f, deckOrSeaY, 0f, 4.4f, 0.10f);
                TrySpawnSpec(convoyHost, s_supplyWagonSpec, -366f, -32f, deckOrSeaY, 92f, 2.75f, 0.12f);
                TrySpawnSpec(convoyHost, s_supplyWagonSpec, -264f, -32f, deckOrSeaY, 84f, 2.65f, 0.12f);
                TrySpawnSpec(convoyHost, s_supplyWagonSpec, -356f, 74f, deckOrSeaY, -88f, 2.70f, 0.12f);
                TrySpawnSpec(convoyHost, s_supplyWagonSpec, -142f, 78f, deckOrSeaY, 95f, 2.65f, 0.12f);

                IReadOnlyList<PlanetaryDriveAssetSpec> convoyScatter = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                    "f9_custom_refugee_cargo_pontoon",
                    "f9_industrial_hazard_barrel",
                    "f7_broken_deck_walkway_4m",
                    "vm_wooden_pier");
                if (convoyScatter != null && convoyScatter.Count > 0)
                {
                    PlanetaryDriveKitDresserBase.ScatterRing(
                        convoyHost, convoyScatter, -250f, 10f, 148f, 198f, 14, 90201, seaY, keepClear,
                        heightScaleMin: 0.85f, heightScaleMax: 1.40f, embedMeters: 0.65f, maxTiltDeg: 7f);
                }
            }

            Transform reefHost = EnsureSubGroup(root, "Habitat_03_WestAndSouthSaltReefs");
            if (reefHost != null)
            {
                TrySpawn(reefHost, "f9_custom_ionic_salt_reef_spire", -168f, -368f, deckOrSeaY, 22f, 12.5f, 0.35f);
                TrySpawn(reefHost, "f9_custom_ionic_salt_reef_spire", -58f, -374f, deckOrSeaY, -44f, 11.8f, 0.35f);
                TrySpawn(reefHost, "f9_custom_ionic_salt_reef_spire", 96f, -372f, deckOrSeaY, 64f, 13.0f, 0.35f);
                TrySpawn(reefHost, "f9_custom_ionic_salt_reef_spire", 214f, -342f, deckOrSeaY, -18f, 11.5f, 0.35f);
                TrySpawn(reefHost, "f9_custom_ionic_salt_reef_spire", 376f, -214f, deckOrSeaY, 112f, 12.2f, 0.35f);

                TrySpawn(reefHost, "f9_obelisk_of_xulazar", -118f, -252f, deckOrSeaY, 15f, 9.6f, 0.25f);
                TrySpawn(reefHost, "aq_shipwreck_ribs_anchor", -178f, -242f, seaY, 34f, 14.0f, 1.2f);
                TrySpawn(reefHost, "f7_broken_deck_walkway_4m", 68f, -248f, seaY, 14f, 3.2f, 0.55f);
                TrySpawn(reefHost, "vm_harbor_lantern", -142f, -338f, deckOrSeaY, 0f, 3.8f, 0.12f);
                TrySpawn(reefHost, "vm_harbor_lantern", 358f, -152f, deckOrSeaY, 0f, 3.8f, 0.12f);

                IReadOnlyList<PlanetaryDriveAssetSpec> reefScatter = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                    "f9_custom_ionic_salt_reef_spire",
                    "aq_shipwreck_ribs_anchor");
                if (reefScatter != null && reefScatter.Count > 0)
                {
                    PlanetaryDriveKitDresserBase.ScatterRing(
                        reefHost, reefScatter, -110f, -315f, 92f, 142f, 10, 90301, seaY, keepClear,
                        heightScaleMin: 0.85f, heightScaleMax: 1.55f, embedMeters: 0.85f, maxTiltDeg: 9f);
                    PlanetaryDriveKitDresserBase.ScatterRing(
                        reefHost, reefScatter, 145f, -315f, 94f, 148f, 12, 90302, seaY, keepClear,
                        heightScaleMin: 0.90f, heightScaleMax: 1.60f, embedMeters: 0.85f, maxTiltDeg: 9f);
                }
            }
        }

        /// <summary>
        /// Habitat 4: Eye of the Storm Lighthouse (Center, 20, 20, Y = 4m).
        /// Showcases hero f9_custom_storm_eye_lighthouse overlooking the central Sextant plateau.
        /// </summary>
        private static void DressLighthouseEye(
            Transform root,
            Func<float, float, float> deckOrSeaY,
            Func<float, float, float> seaY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_04_LighthouseEye");
            if (host == null) return;

            // Monumental Storm Eye Lighthouse framing NE and SW outer flanks of the central plateau
            TrySpawn(host, "f9_custom_storm_eye_lighthouse", 86f, -36f, deckOrSeaY, -125f, 19.5f, 0.25f);
            TrySpawn(host, "f9_custom_storm_eye_lighthouse", -44f, -34f, deckOrSeaY, 130f, 15.0f, 0.25f);

            TrySpawn(host, "f9_living_sextant_beacon", 74f, 74f, deckOrSeaY, -135f, 9.6f, 0.18f);
            TrySpawn(host, "f9_living_sextant_beacon", -38f, 82f, deckOrSeaY, 145f, 8.8f, 0.18f);

            TrySpawn(host, "f9_ionic_maelstrom_mast", 96f, 64f, deckOrSeaY, -60f, 14.5f, 0.22f);
            TrySpawn(host, "f9_obelisk_of_xulazar", -56f, 78f, seaY, 45f, 10.5f, 0.6f);
            TrySpawn(host, "f9_chained_column_sconce", -20f, -46f, deckOrSeaY, 20f, 5.4f, 0.12f);
            TrySpawn(host, "f9_chained_column_sconce", 60f, -46f, deckOrSeaY, -20f, 5.4f, 0.12f);
            TrySpawn(host, "f9_industrial_flood_lights", 84f, 56f, deckOrSeaY, -90f, 4.6f, 0.10f);
            TrySpawn(host, "vm_harbor_lantern", 58f, 78f, deckOrSeaY, 0f, 4.0f, 0.10f);
            TrySpawn(host, "vm_harbor_lantern", -16f, 78f, deckOrSeaY, 0f, 4.0f, 0.10f);
            TrySpawn(host, "f7_broken_deck_walkway_4m", -82f, -42f, seaY, 34f, 3.2f, 0.55f);

            IReadOnlyList<PlanetaryDriveAssetSpec> eyeRing = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                "f9_custom_ionic_salt_reef_spire",
                "f9_obelisk_of_xulazar",
                "f9_ionic_maelstrom_mast",
                "aq_shipwreck_ribs_anchor");
            if (eyeRing != null && eyeRing.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, eyeRing,
                    MarDeNevoaWorldData.LighthouseCenterX,
                    MarDeNevoaWorldData.LighthouseCenterZ,
                    108f, 152f, 14, 90401, seaY, keepClear,
                    heightScaleMin: 0.90f, heightScaleMax: 1.50f, embedMeters: 0.8f, maxTiltDeg: 6f);
            }
        }

        /// <summary>
        /// Habitat 5: East Turbine Graveyard (centered at 310, 10, Y = 3m).
        /// Showcases hero f9_custom_wrecked_turbine_hull framing the shattered propulsion isles.
        /// </summary>
        private static void DressEastTurbineGraveyard(
            Transform root,
            Func<float, float, float> deckOrSeaY,
            Func<float, float, float> seaY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_05_EastTurbines");
            if (host == null) return;

            TrySpawn(host, "f9_custom_wrecked_turbine_hull", 386f, -38f, deckOrSeaY, -110f, 12.2f, 0.30f);
            TrySpawn(host, "f9_custom_wrecked_turbine_hull", 392f, 52f, deckOrSeaY, -68f, 13.8f, 0.30f);
            TrySpawn(host, "f9_custom_wrecked_turbine_hull", 224f, -66f, seaY, 42f, 11.4f, 0.95f);

            TrySpawn(host, "f9_industrial_heavy_compressor", 374f, -22f, deckOrSeaY, -90f, 4.4f, 0.12f);
            TrySpawn(host, "f9_industrial_overhead_crane", 232f, 68f, deckOrSeaY, 90f, 11.2f, 0.16f);
            TrySpawn(host, "f9_modular_industrial_pipes", 316f, 94f, deckOrSeaY, 0f, 4.6f, 0.12f);
            TrySpawn(host, "f9_industrial_hazard_barrel", 362f, -62f, deckOrSeaY, 18f, 1.5f, 0.08f);
            TrySpawn(host, "f9_industrial_flood_lights", 384f, -4f, deckOrSeaY, -90f, 4.6f, 0.10f);
            TrySpawn(host, "f7_broken_deck_walkway_4m", 326f, 152f, seaY, 90f, 3.2f, 0.55f);
            TrySpawn(host, "aq_shipwreck_ribs_anchor", 424f, 96f, seaY, -52f, 14.5f, 1.2f);

            IReadOnlyList<PlanetaryDriveAssetSpec> turbineScatter = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                "f9_custom_wrecked_turbine_hull",
                "f9_modular_industrial_pipes",
                "f9_industrial_heavy_compressor");
            if (turbineScatter != null && turbineScatter.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, turbineScatter, 310f, 10f, 118f, 162f, 12, 90501, seaY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.45f, embedMeters: 0.9f, maxTiltDeg: 9f);
            }
        }

        /// <summary>
        /// Habitat 6: Mist Corsairs Flank / Sextant Deck (NW, centered at -245, 290, Y = 3.2m).
        /// </summary>
        private static void DressSextantCorsairDeck(
            Transform root,
            Func<float, float, float> deckOrSeaY,
            Func<float, float, float> seaY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_06_SextantCorsairDeck");
            if (host == null) return;

            TrySpawn(host, "f9_corsair_prow_command_deck", -364f, 232f, deckOrSeaY, 18f, 9.2f, 0.16f);
            TrySpawn(host, "f9_living_sextant_beacon", -122f, 356f, deckOrSeaY, -145f, 9.0f, 0.18f);
            TrySpawn(host, "f9_ionic_maelstrom_mast", -376f, 294f, deckOrSeaY, 85f, 13.8f, 0.22f);
            TrySpawn(host, "f9_custom_refugee_cargo_pontoon", -418f, 268f, seaY, 10f, 8.8f, 0.95f);
            TrySpawn(host, "f9_chained_column_sconce", -286f, 224f, deckOrSeaY, 0f, 5.2f, 0.12f);
            TrySpawn(host, "f9_chained_column_sconce", -204f, 224f, deckOrSeaY, 0f, 5.2f, 0.12f);
            TrySpawn(host, "vm_wooden_pier", -254f, 366f, deckOrSeaY, 90f, 3.2f, 0.14f);
            TrySpawn(host, "vm_harbor_lantern", -366f, 358f, deckOrSeaY, 0f, 3.8f, 0.10f);
            TrySpawn(host, "vm_harbor_lantern", -118f, 228f, deckOrSeaY, 0f, 3.8f, 0.10f);
            TrySpawn(host, "f9_industrial_hazard_barrel", -298f, 358f, deckOrSeaY, 42f, 1.5f, 0.08f);
            TrySpawn(host, "f9_industrial_flood_lights", -128f, 268f, deckOrSeaY, -90f, 4.4f, 0.10f);

            // Dead-zone cargo & storm beacons across Corsair flank deck
            TrySpawn(host, "f9_industrial_heavy_compressor", -312f, 270f, deckOrSeaY, 18f, 3.6f, 0.10f);
            TrySpawn(host, "f9_industrial_hazard_barrel", -362f, 266f, deckOrSeaY, 28f, 1.5f, 0.08f);
            TrySpawn(host, "f9_modular_industrial_pipes", -212f, 356f, deckOrSeaY, 90f, 4.2f, 0.12f);
            TrySpawn(host, "vm_harbor_lantern", -272f, 352f, deckOrSeaY, 0f, 3.8f, 0.10f);
            TrySpawn(host, "f9_industrial_hazard_barrel", -146f, 340f, deckOrSeaY, -16f, 1.5f, 0.08f);
            TrySpawn(host, "f9_industrial_flood_lights", -378f, 320f, deckOrSeaY, 90f, 4.4f, 0.10f);
            TrySpawnSpec(host, s_weaponRackSpec, -348f, 248f, deckOrSeaY, 22f, 2.15f, 0.10f);
            TrySpawnSpec(host, s_weaponRackSpec, -234f, 352f, deckOrSeaY, -172f, 2.10f, 0.10f);
            TrySpawnSpec(host, s_weaponRackSpec, -142f, 250f, deckOrSeaY, -90f, 2.15f, 0.10f);

            IReadOnlyList<PlanetaryDriveAssetSpec> corsairScatter = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                "f9_custom_ionic_salt_reef_spire",
                "aq_shipwreck_ribs_anchor",
                "f9_ionic_maelstrom_mast");
            if (corsairScatter != null && corsairScatter.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, corsairScatter, -245f, 290f, 152f, 198f, 12, 90601, seaY, keepClear,
                    heightScaleMin: 0.90f, heightScaleMax: 1.55f, embedMeters: 0.85f, maxTiltDeg: 8f);
            }
        }

        /// <summary>
        /// Habitat 7: Imperial Dreadnought Arena perimeter (180, 340), strictly outside R = 56m.
        /// Keeps the western broadside entry and south-eastern turbine link cleanly unobstructed.
        /// </summary>
        private static void DressImperialDreadnoughtArena(
            Transform root,
            Func<float, float, float> deckOrSeaY,
            Func<float, float, float> seaY)
        {
            Transform host = EnsureSubGroup(root, "Habitat_07_DreadnoughtArenaPerimeter");
            if (host == null) return;

            float cx = MarDeNevoaWorldData.ArenaCenterX;
            float cz = MarDeNevoaWorldData.ArenaCenterZ;

            // Hero flanking obelisks outside ArenaClearRadius (60.5m) seated on deckOrSeaY
            if (MarDeNevoaPhase9DriveAssetCatalog.TryGet("f9_obelisk_of_xulazar", out PlanetaryDriveAssetSpec obeliskSpec))
            {
                float[] obeliskAngles = { 18f, 64f, 116f, -14f, -86f };
                for (int i = 0; i < obeliskAngles.Length; i++)
                    SpawnArenaPolar(host, obeliskSpec, cx, cz, 69f, obeliskAngles[i], deckOrSeaY, 12.6f, 0.25f);
            }

            if (MarDeNevoaPhase9DriveAssetCatalog.TryGet("f9_ionic_maelstrom_mast", out PlanetaryDriveAssetSpec mastSpec))
            {
                float[] mastAngles = { 42f, 138f, -32f, -108f };
                for (int i = 0; i < mastAngles.Length; i++)
                    SpawnArenaPolar(host, mastSpec, cx, cz, 76f, mastAngles[i], deckOrSeaY, 16.0f, 0.28f);
            }

            if (MarDeNevoaPhase9DriveAssetCatalog.TryGet("f9_chained_column_sconce", out PlanetaryDriveAssetSpec sconceSpec))
            {
                float[] sconceAngles = { 0f, 88f, 152f, -64f };
                for (int i = 0; i < sconceAngles.Length; i++)
                    SpawnArenaPolar(host, sconceSpec, cx, cz, 64f, sconceAngles[i], deckOrSeaY, 6.2f, 0.14f);
            }

            if (MarDeNevoaPhase9DriveAssetCatalog.TryGet("f9_industrial_flood_lights", out PlanetaryDriveAssetSpec floodSpec))
            {
                float[] floodAngles = { 30f, 128f, -20f };
                for (int i = 0; i < floodAngles.Length; i++)
                    SpawnArenaPolar(host, floodSpec, cx, cz, 63f, floodAngles[i], deckOrSeaY, 5.0f, 0.12f);
            }

            float[] rackAngles = { 14f, 74f, 114f, -44f };
            for (int i = 0; i < rackAngles.Length; i++)
                SpawnArenaPolar(host, s_weaponRackSpec, cx, cz, 62.8f, rackAngles[i], deckOrSeaY, 2.25f, 0.10f);

            if (MarDeNevoaPhase9DriveAssetCatalog.TryGet("f9_custom_ionic_salt_reef_spire", out PlanetaryDriveAssetSpec spireSpec))
            {
                float[] spireAngles = { 54f, 102f, -58f, -124f };
                for (int i = 0; i < spireAngles.Length; i++)
                    SpawnArenaPolar(host, spireSpec, cx, cz, 86f, spireAngles[i], deckOrSeaY, 14.2f, 0.30f);
            }

            if (MarDeNevoaPhase9DriveAssetCatalog.TryGet("aq_shipwreck_ribs_anchor", out PlanetaryDriveAssetSpec ribsSpec))
            {
                SpawnArenaPolar(host, ribsSpec, cx, cz, 90f, 8f, seaY, 16.0f, 1.2f);
                SpawnArenaPolar(host, ribsSpec, cx, cz, 90f, 144f, seaY, 16.0f, 1.2f);
            }

            // Broadside outer support gantry and pipes well outside R = 56m and bridge corridors
            TrySpawn(host, "f9_industrial_overhead_crane", 14f, 368f, deckOrSeaY, 180f, 12.2f, 0.16f);
            TrySpawn(host, "f9_modular_industrial_pipes", 64f, 244f, deckOrSeaY, 0f, 4.6f, 0.12f);
            TrySpawn(host, "f7_broken_deck_walkway_4m", 82f, 232f, deckOrSeaY, 12f, 3.2f, 0.12f);
        }

        /// <summary>
        /// Coherent Outer Convoy Reef Ring dressing (trench moat R=468..592m, N/S/E/W causeway
        /// gate framing outside the 52m roadway, and misty archipelago edge framing R=926..968m).
        /// Keeps the walkable ring deck (R=600..920m) and all 4 pier causeways completely clear.
        /// </summary>
        private static void DressOuterConvoyReefRing(
            Transform root,
            Func<float, float, float> deckOrSeaY,
            Func<float, float, float> seaY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Outer_ConvoyReefRing_2000m");
            if (host == null) return;

            // Flanking beacons & masts framing N/S/E/W causeway ring entries & outer pier gates (lateral offset >= 38m > 30m corridor)
            float nx = MarDeNevoaWorldData.NorthCausewayCenterX;
            float sx = MarDeNevoaWorldData.SouthCausewayCenterX;
            float wz = MarDeNevoaWorldData.WestCausewayCenterZ;
            float ez = MarDeNevoaWorldData.EastCausewayCenterZ;
            float[] gateRadii = { 606f, 924f };
            for (int i = 0; i < gateRadii.Length; i++)
            {
                float r = gateRadii[i];
                bool outerGate = r > 900f;
                float lhH = outerGate ? 28.0f : 18.0f;
                float mastH = outerGate ? 25.5f : 15.5f;
                float obeliskH = outerGate ? 24.0f : 13.5f;
                float turbH = outerGate ? 24.5f : 14.5f;
                float embed = outerGate ? 0.85f : 0.30f;
                TrySpawn(host, "f9_custom_storm_eye_lighthouse", nx - 42f, r, deckOrSeaY, 135f, lhH, embed);
                TrySpawn(host, "f9_custom_storm_eye_lighthouse", nx + 42f, r, deckOrSeaY, -135f, lhH, embed);
                TrySpawn(host, "f9_ionic_maelstrom_mast", sx - 40f, -r, deckOrSeaY, 45f, mastH, embed);
                TrySpawn(host, "f9_ionic_maelstrom_mast", sx + 40f, -r, deckOrSeaY, -45f, mastH, embed);
                TrySpawn(host, "f9_obelisk_of_xulazar", -r, wz - 40f, deckOrSeaY, 90f, obeliskH, embed);
                TrySpawn(host, "f9_obelisk_of_xulazar", -r, wz + 40f, deckOrSeaY, 90f, obeliskH, embed);
                TrySpawn(host, "f9_custom_wrecked_turbine_hull", r, ez - 44f, deckOrSeaY, -90f, turbH, embed);
                TrySpawn(host, "f9_custom_wrecked_turbine_hull", r, ez + 44f, deckOrSeaY, -90f, turbH, embed);
            }

            // Pier-tip mooring beacons flanking ±980m jetties (tall to crest well above Y=1.6m jetty from sea floor ~ -18.8m)
            TrySpawn(host, "f9_custom_storm_eye_lighthouse", nx - 38f, 976f, seaY, 180f, 32.0f, 1.0f);
            TrySpawn(host, "f9_custom_storm_eye_lighthouse", nx + 38f, 976f, seaY, 180f, 32.0f, 1.0f);
            TrySpawn(host, "f9_ionic_maelstrom_mast", sx - 38f, -976f, seaY, 0f, 29.0f, 1.0f);
            TrySpawn(host, "f9_ionic_maelstrom_mast", sx + 38f, -976f, seaY, 0f, 29.0f, 1.0f);
            TrySpawn(host, "f9_custom_storm_eye_lighthouse", -976f, wz - 38f, seaY, 90f, 32.0f, 1.0f);
            TrySpawn(host, "f9_custom_storm_eye_lighthouse", -976f, wz + 38f, seaY, 90f, 32.0f, 1.0f);
            TrySpawn(host, "f9_ionic_maelstrom_mast", 976f, ez - 38f, seaY, -90f, 29.0f, 1.0f);
            TrySpawn(host, "f9_ionic_maelstrom_mast", 976f, ez + 38f, seaY, -90f, 29.0f, 1.0f);

            // Inner reef trench scatter (R = 468..592m, bridging the inner ±480m theater to the outer reef ring)
            IReadOnlyList<PlanetaryDriveAssetSpec> trenchLandmarks = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                "f9_custom_ionic_salt_reef_spire",
                "f9_custom_refugee_cargo_pontoon",
                "aq_shipwreck_ribs_anchor",
                "f9_custom_wrecked_turbine_hull");
            if (trenchLandmarks != null && trenchLandmarks.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, trenchLandmarks, 0f, 0f, 468f, 592f, 28, 90701, seaY, keepClear,
                    heightScaleMin: 1.00f, heightScaleMax: 1.65f, embedMeters: 1.1f, maxTiltDeg: 8f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> trenchProps = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                "f9_ionic_maelstrom_mast",
                "f9_obelisk_of_xulazar",
                "f7_broken_deck_walkway_4m",
                "vm_wooden_pier");
            if (trenchProps != null && trenchProps.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, trenchProps, 0f, 0f, 466f, 590f, 32, 90702, seaY, keepClear,
                    heightScaleMin: 0.90f, heightScaleMax: 1.50f, embedMeters: 0.85f, maxTiltDeg: 8f);
            }

            PlanetaryDriveKitDresserBase.ScatterRing(
                host, s_shipHullWreckPool, 0f, 0f, 476f, 588f, 10, 90711, seaY, keepClear,
                heightScaleMin: 1.05f, heightScaleMax: 1.80f, embedMeters: 1.5f, maxTiltDeg: 9f);
        }

        /// <summary>
        /// Outer storm horizon ring encircling the 2000m x 2000m Omega Mist Sea archipelago rim (R = 926..982m).
        /// Strictly uses IReadOnlyList&lt;PlanetaryDriveAssetSpec&gt; + .Count &gt; 0.
        /// </summary>
        private static void DressOuterStormHorizonRing(
            Transform root,
            Func<float, float, float> seaY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Outer_IonicStorm_HorizonRing");
            if (host == null) return;

            IReadOnlyList<PlanetaryDriveAssetSpec> megaLandmarks = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                "f9_custom_ionic_salt_reef_spire",
                "f9_custom_wrecked_turbine_hull",
                "aq_shipwreck_ribs_anchor",
                "f9_custom_storm_eye_lighthouse");
            if (megaLandmarks != null && megaLandmarks.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, megaLandmarks, 0f, 0f, 928f, 982f, 36, 90801, seaY, keepClear,
                    heightScaleMin: 1.15f, heightScaleMax: 1.95f, embedMeters: 1.6f, maxTiltDeg: 10f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> stormProps = MarDeNevoaPhase9DriveAssetCatalog.GetMany(
                "f9_ionic_maelstrom_mast",
                "f9_obelisk_of_xulazar",
                "f9_custom_refugee_cargo_pontoon",
                "f7_broken_deck_walkway_4m");
            if (stormProps != null && stormProps.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, stormProps, 0f, 0f, 926f, 976f, 40, 90802, seaY, keepClear,
                    heightScaleMin: 0.95f, heightScaleMax: 1.65f, embedMeters: 1.0f, maxTiltDeg: 9f);
            }

            PlanetaryDriveKitDresserBase.ScatterRing(
                host, s_shipHullWreckPool, 0f, 0f, 930f, 980f, 14, 90811, seaY, keepClear,
                heightScaleMin: 1.25f, heightScaleMax: 2.15f, embedMeters: 1.8f, maxTiltDeg: 10f);
        }

        private static Transform EnsureSubGroup(Transform parent, string name)
        {
            return PlanetaryDriveKitDresserBase.EnsureChildRoot(parent, name, out _);
        }

        private static GameObject TrySpawn(
            Transform parent,
            string id,
            float x,
            float z,
            Func<float, float, float> sampleY,
            float yawDeg,
            float targetHeightMeters,
            float embedMeters)
        {
            if (IsNearBlockingPoint(x, z) || IsOnBridgeCenterline(x, z))
                return null;

            if (!MarDeNevoaPhase9DriveAssetCatalog.TryGet(id, out PlanetaryDriveAssetSpec spec))
                return null;

            return PlanetaryDriveKitDresserBase.SpawnFitted(
                parent,
                spec,
                x,
                z,
                sampleY,
                yawDeg,
                targetHeightMeters,
                embedMeters: embedMeters,
                emissiveClamp: DefaultEmissiveClamp);
        }

        private static GameObject TrySpawnSpec(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float x,
            float z,
            Func<float, float, float> sampleY,
            float yawDeg,
            float targetHeightMeters,
            float embedMeters)
        {
            if (IsNearBlockingPoint(x, z) || IsOnBridgeCenterline(x, z))
                return null;

            return PlanetaryDriveKitDresserBase.SpawnFitted(
                parent,
                spec,
                x,
                z,
                sampleY,
                yawDeg,
                targetHeightMeters,
                embedMeters: embedMeters,
                emissiveClamp: DefaultEmissiveClamp);
        }

        private static GameObject SpawnArenaPolar(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float cx,
            float cz,
            float radius,
            float angleDeg,
            Func<float, float, float> sampleY,
            float targetHeightMeters,
            float embedMeters)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float x = cx + Mathf.Cos(rad) * radius;
            float z = cz + Mathf.Sin(rad) * radius;
            if (IsNearBlockingPoint(x, z) || IsOnBridgeCenterline(x, z))
                return null;

            float yaw = Mathf.Atan2(cx - x, cz - z) * Mathf.Rad2Deg;
            return PlanetaryDriveKitDresserBase.SpawnFitted(
                parent,
                spec,
                x,
                z,
                sampleY,
                yaw,
                targetHeightMeters,
                embedMeters: embedMeters,
                emissiveClamp: DefaultEmissiveClamp);
        }

        private static float SampleDeckOrSeaY(float x, float z)
        {
            float walkableY = MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable ? walkableY : MarDeNevoaTerrainSculptRules.SampleTerrainSculptedY(x, z);
        }

        private static bool IsKeepClear(float x, float z)
        {
            float adx = x - MarDeNevoaWorldData.ArenaCenterX;
            float adz = z - MarDeNevoaWorldData.ArenaCenterZ;
            if (adx * adx + adz * adz < ArenaClearRadius * ArenaClearRadius)
                return true;

            // Keep walkable ship decks, walkways & plateaus unobstructed during random scatter
            MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable)
                return true;

            if (IsOnBridgeCenterline(x, z))
                return true;

            return IsNearBlockingPoint(x, z);
        }

        private static bool IsOnBridgeCenterline(float x, float z)
        {
            for (int i = 0; i < WalkableCorridors.Length; i++)
            {
                BridgeCorridor c = WalkableCorridors[i];
                float abx = c.Bx - c.Ax;
                float abz = c.Bz - c.Az;
                float lenSq = abx * abx + abz * abz;
                if (lenSq < 1e-5f)
                    continue;
                float t = Mathf.Clamp01(((x - c.Ax) * abx + (z - c.Az) * abz) / lenSq);
                float px = c.Ax + abx * t;
                float pz = c.Az + abz * t;
                float dx = x - px;
                float dz = z - pz;
                if (dx * dx + dz * dz <= c.ClearHalfWidthSq)
                    return true;
            }
            return false;
        }

        private static bool IsNearBlockingPoint(float x, float z)
        {
            EnsureKeepClearCache();
            if (s_keepClearPoints == null)
                return false;

            for (int i = 0; i < s_keepClearPoints.Length; i++)
            {
                KeepClearPoint p = s_keepClearPoints[i];
                float dx = x - p.X;
                float dz = z - p.Z;
                if (dx * dx + dz * dz < p.RadiusSq)
                    return true;
            }
            return false;
        }

        private static void EnsureKeepClearCache()
        {
            if (s_keepClearPoints != null)
                return;

            var list = new List<KeepClearPoint>(180);

            // Spawn and Imperial Dreadnought Arena core
            list.Add(new KeepClearPoint(MarDeNevoaWorldData.DefaultSpawnX, MarDeNevoaWorldData.DefaultSpawnZ, 18f));
            list.Add(new KeepClearPoint(MarDeNevoaWorldData.ArenaCenterX, MarDeNevoaWorldData.ArenaCenterZ, ArenaClearRadius));

            // All world asset slots (interactables, checkpoints, NPCs, chests, ships, cranes, lanterns)
            List<MarDeNevoaAssetSlotSpec> slots = MarDeNevoaWorldData.GetWorldAssetSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                MarDeNevoaAssetSlotSpec s = slots[i];
                if (s == null) continue;
                float radius = s.IsInteractable ? Mathf.Max(10f, s.InteractRadiusMeters + 4.5f) : 7.5f;
                list.Add(new KeepClearPoint(s.PosX, s.PosZ, radius));
            }

            // All 6 Lore Shrines
            IReadOnlyList<HabitatLoreShrineDef> shrines = MarDeNevoaWorldData.GetLoreShrines();
            for (int i = 0; i < shrines.Count; i++)
            {
                HabitatLoreShrineDef sh = shrines[i];
                if (sh == null) continue;
                list.Add(new KeepClearPoint(sh.PosX, sh.PosZ, 9.5f));
            }

            // All ionic storm hazard zones
            IReadOnlyList<IonicStormHazardZone> storms = MarDeNevoaWorldData.GetIonicStormZones();
            for (int i = 0; i < storms.Count; i++)
            {
                IonicStormHazardZone hz = storms[i];
                list.Add(new KeepClearPoint(hz.CenterX, hz.CenterZ, hz.Radius + 4f));
            }

            // All enemy spawns and patrol radii (mobs, mini-bosses, final boss)
            List<MarDeNevoaEnemySpawnSpec> spawns = MarDeNevoaWorldData.GetEnemySpawns();
            for (int i = 0; i < spawns.Count; i++)
            {
                MarDeNevoaEnemySpawnSpec sp = spawns[i];
                if (sp == null) continue;
                float radius = (sp.IsFinalBoss || sp.IsMiniBoss)
                    ? 16f
                    : Mathf.Max(9.0f, sp.PatrolRadius + 3.0f);
                list.Add(new KeepClearPoint(sp.PosX, sp.PosZ, radius));
            }

            s_keepClearPoints = list.ToArray();
        }
    }
}
