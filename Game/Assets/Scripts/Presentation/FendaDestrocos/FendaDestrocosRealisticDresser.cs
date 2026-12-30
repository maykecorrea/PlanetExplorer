using System;
using System.Collections.Generic;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Presentation.FendaDestrocos
{
    /// <summary>
    /// Strictly idempotent DriveKit environment dresser for <b>Fase 7 -- Fenda dos Destrocos</b>.
    /// Explicitly populates all 18 assets from <see cref="FendaDestrocosPhase7DriveAssetCatalog"/>
    /// across all 7 habitats, the Dark Cruiser Boss Arena perimeter (outside R = 58m), and the
    /// outer zero-G derelict horizon ring while keeping walkable decks, catwalk centerlines,
    /// airlock gate, spawn, NPCs, checkpoints, chests, shrines, and enemy patrol radii unobstructed.
    /// </summary>
    public static class FendaDestrocosRealisticDresser
    {
        public const string DressedRootName = "FendaDestrocos_DriveKit_Dressed";

        private const float DefaultEmissiveClamp = 1.95f;
        private const float ArenaClearRadius = FendaDestrocosWorldData.ArenaRadius + 4.5f;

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

        // Walkable catwalk/bridge segments matching FendaDestrocosWorldData.SampleWalkableFloorY
        private static readonly BridgeCorridor[] WalkableCorridors =
        {
            new BridgeCorridor(-312f, -352f, -155f, -342f, 18f), // SW -> S
            new BridgeCorridor(  45f, -328f,  240f, -262f, 19f), // S -> SE
            new BridgeCorridor( 252f, -172f,   68f,  -46f, 20f), // SE -> Spine
            new BridgeCorridor( -46f, -278f,  -18f,  -72f, 15f), // S -> Spine shortcut
            new BridgeCorridor( -92f,    6f, -256f,   24f, 18f), // Spine -> Vex
            new BridgeCorridor(-300f,  110f, -182f,  236f, 18f), // Vex -> Belt
            new BridgeCorridor( -34f,   80f,  -88f,  212f, 18f), // Spine -> Belt
            new BridgeCorridor(   4f,  294f,  184f,  290f, 19f), // Belt -> Airlock
            new BridgeCorridor(  66f,   60f,  182f,  256f, 17f), // Spine -> Airlock
            new BridgeCorridor( 246f,  304f,  296f,  324f, 20f), // Airlock -> Boss Arena (sole entry)
            // Outer Derelict Fleet Ring cardinal causeways (N/S/W/E out to +/-980m)
            new BridgeCorridor(FendaDestrocosWorldData.NorthCausewayX,  380f, FendaDestrocosWorldData.NorthCausewayX,  FendaDestrocosWorldData.OuterCausewayEndAbs, 20f),
            new BridgeCorridor(FendaDestrocosWorldData.SouthCausewayX, -408f, FendaDestrocosWorldData.SouthCausewayX, -FendaDestrocosWorldData.OuterCausewayEndAbs, 20f),
            new BridgeCorridor(-435f, FendaDestrocosWorldData.WestCausewayZ, -FendaDestrocosWorldData.OuterCausewayEndAbs, FendaDestrocosWorldData.WestCausewayZ, 20f),
            new BridgeCorridor( 108f, FendaDestrocosWorldData.EastCausewayZ,  FendaDestrocosWorldData.OuterCausewayEndAbs, FendaDestrocosWorldData.EastCausewayZ, 20f),
        };

        public static void EnsureDressed(FendaDestrocosBuiltWorld world)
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

            Func<float, float, float> deckOrVoidY = SampleDeckOrVoidY;
            Func<float, float, float> voidY = FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY;
            Func<float, float, bool> keepClear = IsKeepClear;

            DressTugDocks(root, deckOrVoidY, voidY, keepClear);
            DressFrigateGraveyard(root, deckOrVoidY, voidY, keepClear);
            DressCargoDrift(root, deckOrVoidY, voidY, keepClear);
            DressBattleshipSpine(root, deckOrVoidY, voidY, keepClear);
            DressVexCatwalk(root, deckOrVoidY, voidY, keepClear);
            DressRealityAnchors(root, deckOrVoidY, voidY, keepClear);
            DressAirlockAndCruiserArena(root, deckOrVoidY, voidY);
            DressOuterZeroGDerelictRing(root, voidY, keepClear);
        }

        /// <summary>
        /// Habitat 1: Civilian Tugboat Docks (SW, centered at -380, -360, Y = 0m).
        /// </summary>
        private static void DressTugDocks(
            Transform root,
            Func<float, float, float> deckOrVoidY,
            Func<float, float, float> voidY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_01_TugDocks");
            if (host == null) return;

            TrySpawn(host, "f7_custom_tugboat_dock_pylon", -446f, -346f, deckOrVoidY, 72f, 9.5f, 0.16f);
            TrySpawn(host, "f7_custom_tugboat_dock_pylon", -364f, -432f, deckOrVoidY, 12f, 9.0f, 0.16f);
            TrySpawn(host, "f7_custom_tugboat_dock_pylon", -406f, -290f, deckOrVoidY, 148f, 8.8f, 0.16f);

            TrySpawn(host, "f7_broken_deck_walkway_4m", -436f, -298f, deckOrVoidY, 36f, 2.8f, 0.10f);
            TrySpawn(host, "f7_steel_catwalk", -398f, -424f, deckOrVoidY, -42f, 3.6f, 0.12f);
            TrySpawn(host, "f7_scifi_container_epsilon", -444f, -382f, deckOrVoidY, 18f, 4.2f, 0.12f);
            TrySpawn(host, "f7_scifi_container_epsilon", -342f, -426f, deckOrVoidY, -28f, 4.0f, 0.12f);

            // Safe interior rim hull/cargo/beacon clusters so the dockyard feels richly industrial
            TrySpawn(host, "f7_scifi_container_epsilon", -428f, -328f, deckOrVoidY, 22f, 4.1f, 0.12f);
            TrySpawn(host, "f7_scifi_container_epsilon", -432f, -372f, deckOrVoidY, -14f, 4.6f, 0.12f);
            TrySpawn(host, "f7_broken_deck_walkway_4m", -392f, -412f, deckOrVoidY, 12f, 2.6f, 0.10f);
            TrySpawn(host, "f7_custom_tugboat_dock_pylon", -358f, -408f, deckOrVoidY, -64f, 8.2f, 0.16f);
            TrySpawn(host, "f7_dimensional_anchor_beacon", -372f, -310f, deckOrVoidY, 18f, 8.4f, 0.20f);
            TrySpawn(host, "f7_steel_catwalk", -312f, -396f, deckOrVoidY, 48f, 3.4f, 0.12f);
            TrySpawn(host, "f7_scifi_container_epsilon", -338f, -296f, deckOrVoidY, -34f, 4.0f, 0.12f);

            TrySpawn(host, "fd_crystal_rift_electric", -442f, -264f, voidY, 28f, 7.8f, 0.35f);

            IReadOnlyList<PlanetaryDriveAssetSpec> dockProps = FendaDestrocosPhase7DriveAssetCatalog.GetMany(
                "f7_scifi_container_epsilon",
                "f7_broken_deck_walkway_4m",
                "fd_rock_floating_shard");
            if (dockProps != null && dockProps.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, dockProps, -380f, -360f, 98f, 134f, 10, 70101, voidY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.45f, embedMeters: 0.35f, maxTiltDeg: 8f);
            }
        }

        /// <summary>
        /// Habitat 2: Frigate Graveyard (South, centered at -60, -340, Y = 1m).
        /// </summary>
        private static void DressFrigateGraveyard(
            Transform root,
            Func<float, float, float> deckOrVoidY,
            Func<float, float, float> voidY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_02_FrigateGraveyard");
            if (host == null) return;

            TrySpawn(host, "f7_colony_ship_wreck", -188f, -428f, voidY, 28f, 28.0f, 2.2f);

            TrySpawn(host, "fd_cave_hull_corridor", -108f, -412f, deckOrVoidY, 16f, 10.5f, 0.25f);
            TrySpawn(host, "f7_broken_deck_walkway_4m", 32f, -410f, deckOrVoidY, -22f, 3.0f, 0.12f);
            TrySpawn(host, "fd_rock_floating_shard", 14f, -256f, voidY, 52f, 11.5f, 0.8f);
            TrySpawn(host, "fd_void_spore_tendril", -148f, -264f, voidY, 108f, 6.8f, 0.25f);

            // Safe interior rim clusters breaking up the wide FrigateGraveyard deck
            TrySpawn(host, "f7_custom_split_dreadnought_rib", -156f, -386f, deckOrVoidY, 38f, 13.5f, 0.28f);
            TrySpawn(host, "f7_scifi_container_epsilon", -124f, -394f, deckOrVoidY, 15f, 4.5f, 0.12f);
            TrySpawn(host, "f7_broken_deck_walkway_4m", -84f, -398f, deckOrVoidY, -8f, 2.9f, 0.12f);
            TrySpawn(host, "f7_custom_tugboat_dock_pylon", -28f, -404f, deckOrVoidY, 24f, 8.8f, 0.16f);
            TrySpawn(host, "f7_scifi_container_epsilon", 16f, -382f, deckOrVoidY, -30f, 4.4f, 0.12f);
            TrySpawn(host, "f7_dimensional_anchor_beacon", 44f, -384f, deckOrVoidY, 110f, 8.6f, 0.20f);
            TrySpawn(host, "f7_steel_catwalk", -134f, -284f, deckOrVoidY, 22f, 3.5f, 0.12f);
            TrySpawn(host, "f7_scifi_container_epsilon", -96f, -278f, deckOrVoidY, -18f, 4.2f, 0.12f);
            TrySpawn(host, "f7_custom_tugboat_dock_pylon", -12f, -282f, deckOrVoidY, 154f, 8.5f, 0.16f);
            TrySpawn(host, "fd_cave_hull_corridor", 24f, -286f, deckOrVoidY, -42f, 9.6f, 0.22f);

            if (!keepClear(68f, -432f))
                TrySpawn(host, "fd_ship_hull_wreck_a", 68f, -432f, voidY, -34f, 16.5f, 1.4f);

            IReadOnlyList<PlanetaryDriveAssetSpec> wreckScatter = FendaDestrocosPhase7DriveAssetCatalog.GetMany(
                "fd_rock_floating_shard",
                "fd_void_spore_tendril",
                "fd_ship_hull_wreck_a");
            if (wreckScatter != null && wreckScatter.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, wreckScatter, -60f, -340f, 108f, 168f, 18, 70201, voidY, keepClear,
                    heightScaleMin: 0.90f, heightScaleMax: 1.65f, embedMeters: 0.65f, maxTiltDeg: 10f);
            }
        }

        /// <summary>
        /// Habitat 3: Drifting Cargo Field (SE, centered at 310, -240, Y = 2m).
        /// </summary>
        private static void DressCargoDrift(
            Transform root,
            Func<float, float, float> deckOrVoidY,
            Func<float, float, float> voidY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_03_CargoDrift");
            if (host == null) return;

            TrySpawn(host, "f7_scifi_container_epsilon", 412f, -228f, deckOrVoidY, 14f, 4.6f, 0.12f);
            TrySpawn(host, "f7_scifi_container_epsilon", 394f, -302f, deckOrVoidY, -38f, 4.8f, 0.12f);
            TrySpawn(host, "f7_scifi_container_epsilon", 282f, -338f, deckOrVoidY, 64f, 4.4f, 0.12f);

            TrySpawn(host, "f7_steel_catwalk", 374f, -160f, deckOrVoidY, -46f, 3.8f, 0.12f);
            TrySpawn(host, "f7_custom_tugboat_dock_pylon", 336f, -142f, deckOrVoidY, -18f, 9.2f, 0.16f);
            TrySpawn(host, "fd_energy_rift_bridge", 436f, -168f, voidY, 132f, 7.6f, 0.25f);
            TrySpawn(host, "sec_aether_fractured_floor_4m", 396f, -196f, deckOrVoidY, 22f, 2.2f, 0.10f);
            TrySpawn(host, "fd_crystal_rift_electric", 434f, -332f, voidY, -54f, 8.2f, 0.35f);

            IReadOnlyList<PlanetaryDriveAssetSpec> cargoScatter = FendaDestrocosPhase7DriveAssetCatalog.GetMany(
                "f7_scifi_container_epsilon",
                "f7_steel_catwalk",
                "fd_rock_floating_shard");
            if (cargoScatter != null && cargoScatter.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, cargoScatter, 310f, -240f, 120f, 165f, 12, 70301, voidY, keepClear,
                    heightScaleMin: 0.90f, heightScaleMax: 1.55f, embedMeters: 0.45f, maxTiltDeg: 9f);
            }
        }

        /// <summary>
        /// Habitat 4: Shattered Battleship Spine (Center, centered at 0, 0, Y = 3m).
        /// </summary>
        private static void DressBattleshipSpine(
            Transform root,
            Func<float, float, float> deckOrVoidY,
            Func<float, float, float> voidY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_04_BattleshipSpine");
            if (host == null) return;

            TrySpawn(host, "f7_custom_split_dreadnought_rib", 24f, -98f, deckOrVoidY, 0f, 15.5f, 0.30f);
            TrySpawn(host, "f7_custom_split_dreadnought_rib", 16f, 98f, deckOrVoidY, 178f, 15.5f, 0.30f);
            TrySpawn(host, "f7_custom_split_dreadnought_rib", -92f, 68f, deckOrVoidY, 118f, 14.0f, 0.28f);

            TrySpawn(host, "fd_cave_hull_corridor", 104f, -18f, deckOrVoidY, -82f, 11.2f, 0.25f);
            TrySpawn(host, "f7_broken_deck_walkway_4m", -76f, -66f, deckOrVoidY, 44f, 3.0f, 0.12f);
            TrySpawn(host, "sec_aether_rift_bridge_arch", 96f, 24f, deckOrVoidY, -102f, 12.5f, 0.25f);
            TrySpawn(host, "fd_energy_rift_bridge", 142f, 28f, voidY, -78f, 8.2f, 0.30f);
            TrySpawn(host, "sec_aether_plasma_spire", -62f, 84f, deckOrVoidY, 32f, 11.0f, 0.22f);
            TrySpawn(host, "fd_rock_floating_shard", 112f, -124f, voidY, 148f, 13.5f, 0.85f);

            if (!keepClear(-138f, -118f))
                TrySpawn(host, "fd_ship_hull_wreck_a", -138f, -118f, voidY, 52f, 17.5f, 1.5f);
            if (!keepClear(148f, 92f))
                TrySpawn(host, "fd_ship_hull_wreck_a", 148f, 92f, voidY, -124f, 16.0f, 1.4f);

            IReadOnlyList<PlanetaryDriveAssetSpec> spineScatter = FendaDestrocosPhase7DriveAssetCatalog.GetMany(
                "fd_rock_floating_shard",
                "fd_crystal_rift_electric",
                "fd_void_spore_tendril",
                "sec_aether_fractured_floor_4m",
                "fd_ship_hull_wreck_a");
            if (spineScatter != null && spineScatter.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, spineScatter, 0f, 0f, 124f, 178f, 20, 70401, voidY, keepClear,
                    heightScaleMin: 0.90f, heightScaleMax: 1.65f, embedMeters: 0.55f, maxTiltDeg: 9f);
            }
        }

        /// <summary>
        /// Habitat 5: Pilot Vex Abyssal Catwalk (West, centered at -335, 30, Y = 4m).
        /// </summary>
        private static void DressVexCatwalk(
            Transform root,
            Func<float, float, float> deckOrVoidY,
            Func<float, float, float> voidY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_05_VexCatwalk");
            if (host == null) return;

            TrySpawn(host, "f7_steel_catwalk", -432f, 24f, deckOrVoidY, 84f, 3.8f, 0.12f);
            TrySpawn(host, "f7_custom_tugboat_dock_pylon", -412f, -40f, deckOrVoidY, 48f, 9.4f, 0.16f);
            TrySpawn(host, "f7_broken_deck_walkway_4m", -364f, 124f, deckOrVoidY, -12f, 2.9f, 0.12f);

            TrySpawn(host, "fd_void_spore_tendril", -244f, 82f, deckOrVoidY, 22f, 6.4f, 0.22f);
            TrySpawn(host, "fd_crystal_rift_electric", -412f, 102f, deckOrVoidY, -68f, 7.2f, 0.22f);

            IReadOnlyList<PlanetaryDriveAssetSpec> vexScatter = FendaDestrocosPhase7DriveAssetCatalog.GetMany(
                "f7_steel_catwalk",
                "fd_void_spore_tendril",
                "fd_rock_floating_shard");
            if (vexScatter != null && vexScatter.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, vexScatter, -335f, 30f, 114f, 152f, 12, 70501, voidY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.50f, embedMeters: 0.45f, maxTiltDeg: 8f);
            }
        }

        /// <summary>
        /// Habitat 6: Belt of Three Reality Anchors (NW/N, centered at -110, 290, Y = 4.8m).
        /// </summary>
        private static void DressRealityAnchors(
            Transform root,
            Func<float, float, float> deckOrVoidY,
            Func<float, float, float> voidY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_06_RealityAnchors");
            if (host == null) return;

            TrySpawn(host, "f7_dimensional_anchor_beacon", -166f, 382f, deckOrVoidY, 162f, 12.5f, 0.24f);
            TrySpawn(host, "f7_dimensional_anchor_beacon", -62f, 384f, deckOrVoidY, -158f, 12.5f, 0.24f);
            TrySpawn(host, "f7_dimensional_anchor_beacon", -232f, 244f, deckOrVoidY, 52f, 11.8f, 0.22f);

            TrySpawn(host, "sec_aether_archon_altar", -16f, 358f, deckOrVoidY, -132f, 8.6f, 0.18f);
            TrySpawn(host, "sec_aether_plasma_spire", -234f, 326f, deckOrVoidY, 112f, 11.5f, 0.22f);
            TrySpawn(host, "sec_aether_plasma_spire", -16f, 208f, deckOrVoidY, -24f, 10.8f, 0.20f);
            TrySpawn(host, "sec_aether_fractured_floor_4m", -114f, 388f, deckOrVoidY, 0f, 2.4f, 0.10f);
            TrySpawn(host, "sec_aether_rift_bridge_arch", 14f, 344f, deckOrVoidY, -90f, 13.0f, 0.25f);
            TrySpawn(host, "fd_energy_rift_bridge", -116f, 412f, voidY, 90f, 8.0f, 0.30f);
            TrySpawn(host, "fd_crystal_rift_electric", -196f, 398f, voidY, 44f, 8.8f, 0.35f);

            IReadOnlyList<PlanetaryDriveAssetSpec> beltScatter = FendaDestrocosPhase7DriveAssetCatalog.GetMany(
                "fd_crystal_rift_electric",
                "sec_aether_plasma_spire",
                "sec_aether_fractured_floor_4m",
                "fd_rock_floating_shard");
            if (beltScatter != null && beltScatter.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, beltScatter, -110f, 290f, 134f, 182f, 16, 70601, voidY, keepClear,
                    heightScaleMin: 0.90f, heightScaleMax: 1.55f, embedMeters: 0.45f, maxTiltDeg: 7f);
            }
        }

        /// <summary>
        /// Habitat 7: Airlock Antechamber (210, 290) and Dark Cruiser Command Bridge Arena (340, 340, R = 58m).
        /// Arena interior (R &lt;= 62.5m) and single airlock bridge entry stay 100% unobstructed.
        /// </summary>
        private static void DressAirlockAndCruiserArena(
            Transform root,
            Func<float, float, float> deckOrVoidY,
            Func<float, float, float> voidY)
        {
            Transform host = EnsureSubGroup(root, "Habitat_07_AirlockAndCruiserArena");
            if (host == null) return;

            // Airlock antechamber rim framing (strictly clear of gate 258,310 and bridge)
            TrySpawn(host, "fd_cave_hull_corridor", 174f, 338f, deckOrVoidY, 135f, 11.4f, 0.25f);
            TrySpawn(host, "f7_dimensional_anchor_beacon", 210f, 352f, deckOrVoidY, 180f, 11.2f, 0.22f);
            TrySpawn(host, "f7_custom_tugboat_dock_pylon", 230f, 240f, deckOrVoidY, -36f, 9.6f, 0.16f);
            TrySpawn(host, "sec_aether_fractured_floor_4m", 182f, 328f, deckOrVoidY, 88f, 2.4f, 0.10f);
            TrySpawn(host, "sec_aether_archon_altar", 204f, 342f, deckOrVoidY, 175f, 7.6f, 0.18f);

            // Arena perimeter outside R = 58m (all placed at R = 66m..84m, skipping SW bridge entry arc 170..235 deg)
            float cx = FendaDestrocosWorldData.ArenaCenterX;
            float cz = FendaDestrocosWorldData.ArenaCenterZ;

            if (FendaDestrocosPhase7DriveAssetCatalog.TryGet("f7_leviathan_hull_arena_arch", out PlanetaryDriveAssetSpec archSpec))
            {
                SpawnArenaPolar(host, archSpec, cx, cz, 72f, 45f, voidY, 24.0f, 1.8f);
                SpawnArenaPolar(host, archSpec, cx, cz, 74f, 112f, voidY, 20.5f, 1.6f);
                SpawnArenaPolar(host, archSpec, cx, cz, 74f, -22f, voidY, 20.5f, 1.6f);
            }

            if (FendaDestrocosPhase7DriveAssetCatalog.TryGet("f7_custom_split_dreadnought_rib", out PlanetaryDriveAssetSpec ribSpec))
            {
                float[] ribAngles = { 12f, 78f, 138f, -54f, -92f };
                for (int i = 0; i < ribAngles.Length; i++)
                    SpawnArenaPolar(host, ribSpec, cx, cz, 69f, ribAngles[i], voidY, 18.0f, 1.4f);
            }

            if (FendaDestrocosPhase7DriveAssetCatalog.TryGet("sec_aether_plasma_spire", out PlanetaryDriveAssetSpec spireSpec))
            {
                float[] spireAngles = { 30f, 60f, 126f, -38f, -76f };
                for (int i = 0; i < spireAngles.Length; i++)
                    SpawnArenaPolar(host, spireSpec, cx, cz, 76f, spireAngles[i], voidY, 13.5f, 0.8f);
            }

            if (FendaDestrocosPhase7DriveAssetCatalog.TryGet("f7_dimensional_anchor_beacon", out PlanetaryDriveAssetSpec beaconSpec))
            {
                SpawnArenaPolar(host, beaconSpec, cx, cz, 68f, 96f, voidY, 12.8f, 0.7f);
                SpawnArenaPolar(host, beaconSpec, cx, cz, 68f, -6f, voidY, 12.8f, 0.7f);
            }

            if (FendaDestrocosPhase7DriveAssetCatalog.TryGet("fd_crystal_rift_electric", out PlanetaryDriveAssetSpec crystalSpec))
            {
                float[] crystalAngles = { 20f, 70f, 148f, -44f, -106f };
                for (int i = 0; i < crystalAngles.Length; i++)
                    SpawnArenaPolar(host, crystalSpec, cx, cz, 81f, crystalAngles[i], voidY, 9.2f, 0.45f);
            }

            if (FendaDestrocosPhase7DriveAssetCatalog.TryGet("fd_ship_hull_wreck_a", out PlanetaryDriveAssetSpec hullWreckSpec))
            {
                float[] wreckAngles = { -14f, -64f, -114f, 120f };
                float[] wreckRadii = { 84f, 85f, 84f, 86f };
                float[] wreckHeights = { 14.5f, 16.0f, 15.0f, 17.0f };
                for (int i = 0; i < wreckAngles.Length; i++)
                {
                    float normDeg = (wreckAngles[i] % 360f + 360f) % 360f;
                    if (normDeg >= 170f && normDeg <= 235f)
                        continue;

                    float rad = wreckAngles[i] * Mathf.Deg2Rad;
                    float wx = cx + Mathf.Cos(rad) * wreckRadii[i];
                    float wz = cz + Mathf.Sin(rad) * wreckRadii[i];
                    float cdx = wx - 432f;
                    float cdz = wz - 432f;
                    if (cdx * cdx + cdz * cdz < 82f * 82f)
                        continue;

                    SpawnArenaPolar(host, hullWreckSpec, cx, cz, wreckRadii[i], wreckAngles[i], voidY, wreckHeights[i], 1.3f);
                }
            }
        }

        /// <summary>
        /// Outer zero-G derelict fleet ring surrounding the 2000m x 2000m rift graveyard.
        /// Uses IReadOnlyList&lt;PlanetaryDriveAssetSpec&gt; strictly per Wave 0 contract.
        /// Leaves the walkable OuterFleetRing deck (R = 700..850m) and N/S/E/W causeways unobstructed.
        /// </summary>
        private static void DressOuterZeroGDerelictRing(
            Transform root,
            Func<float, float, float> voidY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Outer_ZeroG_DerelictRing");
            if (host == null) return;

            IReadOnlyList<PlanetaryDriveAssetSpec> megaWrecks = FendaDestrocosPhase7DriveAssetCatalog.GetMany(
                "f7_colony_ship_wreck",
                "f7_custom_split_dreadnought_rib",
                "f7_leviathan_hull_arena_arch",
                "fd_ship_hull_wreck_a");
            IReadOnlyList<PlanetaryDriveAssetSpec> shardsAndFlora = FendaDestrocosPhase7DriveAssetCatalog.GetMany(
                "fd_rock_floating_shard",
                "fd_crystal_rift_electric",
                "fd_void_spore_tendril",
                "sec_aether_plasma_spire");
            IReadOnlyList<PlanetaryDriveAssetSpec> outerFleetFixtures = FendaDestrocosPhase7DriveAssetCatalog.GetMany(
                "f7_colony_ship_wreck",
                "f7_custom_split_dreadnought_rib",
                "f7_dimensional_anchor_beacon",
                "fd_cave_hull_corridor",
                "f7_scifi_container_epsilon",
                "fd_ship_hull_wreck_a");

            // 1. Inner-to-outer derelict transition apron (R = 475..688m)
            if (megaWrecks != null && megaWrecks.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, megaWrecks, 0f, 0f, 475f, 688f, 34, 70801, voidY, keepClear,
                    heightScaleMin: 1.15f, heightScaleMax: 1.95f, embedMeters: 1.6f, maxTiltDeg: 11f);
            }
            if (shardsAndFlora != null && shardsAndFlora.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, shardsAndFlora, 0f, 0f, 465f, 690f, 56, 70802, voidY, keepClear,
                    heightScaleMin: 1.05f, heightScaleMax: 2.05f, embedMeters: 0.7f, maxTiltDeg: 10f);
            }

            // 2. Outer perimeter derelict armada ring (R = 858..936m, strictly outside walkable ring deck R=700..850m)
            if (outerFleetFixtures != null && outerFleetFixtures.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, outerFleetFixtures, 0f, 0f, 858f, 934f, 40, 70803, voidY, keepClear,
                    heightScaleMin: 1.10f, heightScaleMax: 2.10f, embedMeters: 1.4f, maxTiltDeg: 10f);
            }
            if (shardsAndFlora != null && shardsAndFlora.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, shardsAndFlora, 0f, 0f, 856f, 942f, 68, 70804, voidY, keepClear,
                    heightScaleMin: 1.10f, heightScaleMax: 2.25f, embedMeters: 0.75f, maxTiltDeg: 11f);
            }

            // 3. Cardinal causeway flanking beacons (offset +/-28m laterally so 18m half-width causeways stay 100% clear)
            float innerFlank = FendaDestrocosWorldData.OuterFleetRingInnerRadius - 12f;
            float outerFlank = FendaDestrocosWorldData.OuterFleetRingOuterRadius + 14f;
            float[] sides = { -28f, 28f };
            for (int i = 0; i < sides.Length; i++)
            {
                float s = sides[i];
                TrySpawn(host, "f7_custom_tugboat_dock_pylon", FendaDestrocosWorldData.NorthCausewayX + s,  innerFlank, voidY, 180f, 13.5f, 0.8f);
                TrySpawn(host, "f7_dimensional_anchor_beacon", FendaDestrocosWorldData.NorthCausewayX + s,  outerFlank, voidY, 180f, 13.0f, 0.8f);
                TrySpawn(host, "f7_custom_tugboat_dock_pylon", FendaDestrocosWorldData.SouthCausewayX + s, -innerFlank, voidY,   0f, 13.5f, 0.8f);
                TrySpawn(host, "f7_dimensional_anchor_beacon", FendaDestrocosWorldData.SouthCausewayX + s, -outerFlank, voidY,   0f, 13.0f, 0.8f);
                TrySpawn(host, "f7_custom_tugboat_dock_pylon", -innerFlank, FendaDestrocosWorldData.WestCausewayZ + s, voidY,  90f, 13.5f, 0.8f);
                TrySpawn(host, "f7_dimensional_anchor_beacon", -outerFlank, FendaDestrocosWorldData.WestCausewayZ + s, voidY,  90f, 13.0f, 0.8f);
                TrySpawn(host, "f7_custom_tugboat_dock_pylon",  innerFlank, FendaDestrocosWorldData.EastCausewayZ + s, voidY, -90f, 13.5f, 0.8f);
                TrySpawn(host, "f7_dimensional_anchor_beacon",  outerFlank, FendaDestrocosWorldData.EastCausewayZ + s, voidY, -90f, 13.0f, 0.8f);
            }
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

            if (!FendaDestrocosPhase7DriveAssetCatalog.TryGet(id, out PlanetaryDriveAssetSpec spec))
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

        private static float SampleDeckOrVoidY(float x, float z)
        {
            float walkableY = FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable ? walkableY : FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(x, z);
        }

        private static bool IsKeepClear(float x, float z)
        {
            float adx = x - FendaDestrocosWorldData.ArenaCenterX;
            float adz = z - FendaDestrocosWorldData.ArenaCenterZ;
            if (adx * adx + adz * adz < ArenaClearRadius * ArenaClearRadius)
                return true;

            // Protect Outer Derelict Fleet Ring walkable band and inner habitats from scatter overlap
            float rSq = x * x + z * z;
            float innerGuard = FendaDestrocosWorldData.OuterFleetRingInnerRadius - 4f;
            float outerGuard = FendaDestrocosWorldData.OuterFleetRingOuterRadius + 4f;
            if (rSq >= innerGuard * innerGuard && rSq <= outerGuard * outerGuard)
                return true;

            FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            if (walkable)
                return true;

            // Protect Dark Cruiser stern colossus landmark footprint at (432, 432)
            float cdx = x - 432f;
            float cdz = z - 432f;
            if (cdx * cdx + cdz * cdz < 82f * 82f)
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

            var list = new List<KeepClearPoint>(160);

            // Spawn, extraction pad, airlock gate, and boss arena core
            list.Add(new KeepClearPoint(FendaDestrocosWorldData.DefaultSpawnX, FendaDestrocosWorldData.DefaultSpawnZ, 18f));
            list.Add(new KeepClearPoint(FendaDestrocosWorldData.ExtractionX, FendaDestrocosWorldData.ExtractionZ, 18f));
            list.Add(new KeepClearPoint(FendaDestrocosWorldData.AirlockGateX, FendaDestrocosWorldData.AirlockGateZ, 24f));
            list.Add(new KeepClearPoint(FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ, ArenaClearRadius));

            // All world asset slots (interactables, checkpoints, NPCs, chests, wreckage, props)
            List<FendaDestrocosAssetSlotSpec> slots = FendaDestrocosWorldData.GetWorldAssetSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                FendaDestrocosAssetSlotSpec s = slots[i];
                if (s == null) continue;
                float radius = s.IsInteractable ? Mathf.Max(10f, s.InteractRadiusMeters + 4.5f) : 7.0f;
                list.Add(new KeepClearPoint(s.PosX, s.PosZ, radius));
            }

            // All 6 Lore Shrines
            List<HabitatLoreShrineDef> shrines = FendaDestrocosWorldData.GetLoreShrines();
            for (int i = 0; i < shrines.Count; i++)
            {
                HabitatLoreShrineDef sh = shrines[i];
                if (sh == null) continue;
                list.Add(new KeepClearPoint(sh.PosX, sh.PosZ, 9.0f));
            }

            // All enemy spawns and patrol radii (mobs, mini-boss, commander boss)
            List<FendaDestrocosEnemySpawnSpec> spawns = FendaDestrocosWorldData.GetEnemySpawns();
            for (int i = 0; i < spawns.Count; i++)
            {
                FendaDestrocosEnemySpawnSpec sp = spawns[i];
                if (sp == null) continue;
                float radius = (sp.IsFinalBoss || sp.IsMiniBoss)
                    ? 16f
                    : Mathf.Max(8.5f, sp.PatrolRadius + 3.0f);
                list.Add(new KeepClearPoint(sp.PosX, sp.PosZ, radius));
            }

            s_keepClearPoints = list.ToArray();
        }
    }
}
