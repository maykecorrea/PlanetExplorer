using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Presentation.SelvaVyr
{
    /// <summary>
    /// Strictly idempotent DriveKit environment dresser for <b>Fase 6 -- Selva Venenosa de Vyr</b>.
    /// Populates all 19 curated catalog assets from <see cref="SelvaVyrPhase6DriveAssetCatalog"/>
    /// across all 7 habitats (Delta, Mangrove, Mushroom, elevated Canopy at Y=+18m, Stained-Glass
    /// Draconic Nursery, Nectar Spring, Dredge Antechamber), the Boss Arena perimeter outside R=56m,
    /// and the outer jungle vista ring while keeping all bridges, canopy centerlines, spawn,
    /// interactables, checkpoints, chests, shrines, and enemy patrol radii 100% clear.
    /// </summary>
    public static class SelvaVyrRealisticDresser
    {
        public const string DressedRootName = "SelvaVyr_DriveKit_Dressed";

        private const float DefaultEmissiveClamp = 1.90f;
        private const float ArenaClearRadius = SelvaVyrWorldData.ArenaRadius + 4.5f;

        private const string Phase11SharedModelsRoot = "Models/EnvironmentKit/Phase11_SharedArenas/";

        private static readonly PlanetaryDriveAssetSpec s_specGrassTuft = new PlanetaryDriveAssetSpec(
            "env_grass_tuft_a",
            Phase11SharedModelsRoot + "env_grass_tuft_a",
            "env_grass_tuft_a",
            PlanetaryDriveAssetCategory.Flora,
            0.90f,
            isCustomSculpt: false,
            isSmallFlora: true);

        private static readonly Color s_mossyTealGrassTint = new Color(0.58f, 0.88f, 0.80f, 1f);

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

        private struct CorridorSegment
        {
            public float Ax;
            public float Az;
            public float Bx;
            public float Bz;
            public float ClearHalfWidth;

            public CorridorSegment(float ax, float az, float bx, float bz, float clearHalfWidth)
            {
                Ax = ax;
                Az = az;
                Bx = bx;
                Bz = bz;
                ClearHalfWidth = clearHalfWidth;
            }
        }

        private static KeepClearPoint[] s_keepClearPoints;

        private static readonly CorridorSegment[] s_clearCorridors = new CorridorSegment[]
        {
            // Level-1 perimeter root bridges
            new CorridorSegment(-238f, -342f, 196f, -300f, 19.5f),
            new CorridorSegment(-330f, -276f, -348f, -54f, 19.5f),
            new CorridorSegment(298f, -204f, 336f, -18f, 19.5f),
            new CorridorSegment(-342f, 134f, -296f, 228f, 19.5f),
            new CorridorSegment(-198f, 298f, 22f, 264f, 19.5f),
            new CorridorSegment(266f, 138f, 96f, 238f, 19.5f),
            new CorridorSegment(60f, 296f, 60f, 326f, 22.0f),

            // 4 Canopy radial spokes
            new CorridorSegment(0f, 38f, 0f, 88f, 15.5f),
            new CorridorSegment(0f, -38f, 0f, -88f, 15.5f),
            new CorridorSegment(38f, 0f, 88f, 0f, 15.5f),
            new CorridorSegment(-38f, 0f, -88f, 0f, 15.5f),

            // 6 SkyRamps connecting Level 1 -> Level 2 (+18m)
            new CorridorSegment(-246f, -298f, -72f, -68f, 18.0f),
            new CorridorSegment(206f, -220f, 72f, -68f, 17.0f),
            new CorridorSegment(-266f, 26f, -98f, 10f, 17.0f),
            new CorridorSegment(258f, 60f, 98f, 22f, 17.0f),
            new CorridorSegment(-212f, 244f, -66f, 76f, 17.0f),
            new CorridorSegment(44f, 218f, 22f, 96f, 18.0f),

            // Outer 2000m broad root highways (N/S/E/W out to +-980m) + NW Spring connector
            new CorridorSegment(
                SelvaVyrWorldData.TrailNorthConnectorAx, SelvaVyrWorldData.TrailNorthConnectorAz,
                SelvaVyrWorldData.TrailNorthConnectorBx, SelvaVyrWorldData.TrailNorthConnectorBz,
                SelvaVyrWorldData.TrailNorthConnectorHalfWidth + 2.5f),
            new CorridorSegment(
                SelvaVyrWorldData.TrailNorthAx, SelvaVyrWorldData.TrailNorthAz,
                SelvaVyrWorldData.TrailNorthBx, SelvaVyrWorldData.TrailNorthBz,
                SelvaVyrWorldData.OuterTrailHalfWidth + 2.5f),
            new CorridorSegment(
                SelvaVyrWorldData.TrailSouthAx, SelvaVyrWorldData.TrailSouthAz,
                SelvaVyrWorldData.TrailSouthBx, SelvaVyrWorldData.TrailSouthBz,
                SelvaVyrWorldData.OuterTrailHalfWidth + 2.5f),
            new CorridorSegment(
                SelvaVyrWorldData.TrailEastAx, SelvaVyrWorldData.TrailEastAz,
                SelvaVyrWorldData.TrailEastBx, SelvaVyrWorldData.TrailEastBz,
                SelvaVyrWorldData.OuterTrailHalfWidth + 2.5f),
            new CorridorSegment(
                SelvaVyrWorldData.TrailWestAx, SelvaVyrWorldData.TrailWestAz,
                SelvaVyrWorldData.TrailWestBx, SelvaVyrWorldData.TrailWestBz,
                SelvaVyrWorldData.OuterTrailHalfWidth + 2.5f),
        };

        public static void EnsureDressed(SelvaVyrBuiltWorld world)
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

            Func<float, float, float> floorY = SampleWalkableOrSculptedY;
            Func<float, float, float> terrainY = SelvaVyrTerrainSculptRules.SampleTerrainSculptedY;
            Func<float, float, float> canopyY = (x, z) => SelvaVyrWorldData.CanopyElevationY;
            Func<float, float, bool> keepClear = IsKeepClear;

            DressSporeDeltaHabitat(root, floorY, terrainY, keepClear);
            DressAcidMangroveHabitat(root, floorY, terrainY, keepClear);
            DressMushroomForestHabitat(root, floorY, terrainY, keepClear);
            DressCanopySkywayHabitat(root, canopyY, terrainY, keepClear);
            DressDraconicNurseryHabitat(root, floorY, terrainY, keepClear);
            DressNectarSpringHabitat(root, floorY, terrainY, keepClear);
            DressDredgeAntechamberHabitat(root, floorY, terrainY, keepClear);
            DressArenaPerimeter(root, floorY, terrainY);
            DressOuterJungleVistaRing(root, terrainY, keepClear);

            PlanetaryDriveKitDresserBase.StripColliders(root.gameObject);
        }

        /// <summary>
        /// Habitat 1 -- Turquoise Spore Delta SW (-320, -360, Y=0m). Safe landing pier &amp; bio-nectar flora.
        /// </summary>
        private static void DressSporeDeltaHabitat(
            Transform root,
            Func<float, float, float> floorY,
            Func<float, float, float> terrainY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_SporeDelta");
            if (host == null) return;

            float cx = SelvaVyrWorldData.DeltaCenterX;
            float cz = SelvaVyrWorldData.DeltaCenterZ;

            // Towering banyan & feather trees framing the outer SW pier silhouette
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyanSpec))
            {
                SpawnOrbit(host, banyanSpec, cx, cz, 86f, new[] { 125f, 165f, 225f, 285f }, floorY, 17.5f, 0.35f, faceCenter: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_aetheris_feathertree", out PlanetaryDriveAssetSpec featherSpec))
            {
                SpawnOrbit(host, featherSpec, cx, cz, 82f, new[] { 105f, 198f, 256f, 322f }, floorY, 14.0f, 0.25f, faceCenter: false);
            }

            // Spore lanterns and amber sap crystals welcoming the player along the outer delta rim
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_flower_spore_lantern", out PlanetaryDriveAssetSpec lanternSpec))
            {
                SpawnOrbit(host, lanternSpec, cx, cz, 66f, new[] { 112f, 148f, 192f, 232f, 278f, 314f }, floorY, 3.2f, 0.10f, faceCenter: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_crystal_amber_sap", out PlanetaryDriveAssetSpec sapSpec))
            {
                SpawnOrbit(host, sapSpec, cx, cz, 76f, new[] { 136f, 214f, 298f }, floorY, 4.4f, 0.18f, faceCenter: false);
            }

            // Mossy boulders, moss beds, ferns, tropical plants & bioluminescent flowers skirting the delta
            IReadOnlyList<PlanetaryDriveAssetSpec> bankClutter = SelvaVyrPhase6DriveAssetCatalog.GetMany(
                "vy_grass_jungle_fern",
                "vy_tropical_plants_pack",
                "vy_moss_01",
                "vy_flower_cluster_bio",
                "vm_fern_02",
                "vy_rock_boulder_mossy");
            if (bankClutter.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, bankClutter, cx, cz, 52f, 92f, 28, 60101, floorY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.35f, embedMeters: 0.10f, maxTiltDeg: 5f);
            }
            PlanetaryDriveKitDresserBase.ScatterRing(
                host, new[] { s_specGrassTuft }, cx, cz, 52f, 92f, 14, 60102, floorY, keepClear,
                heightScaleMin: 0.85f, heightScaleMax: 1.35f, embedMeters: 0.08f, maxTiltDeg: 5f,
                tint: s_mossyTealGrassTint);

            // Core understory pocket (respects keepClear around spawn/NPC/chest/shrine)
            ScatterIslandCoreUnderstory(host, cx, cz, 18f, 52f, 16, 60109, floorY, keepClear);

            // Scenic root tunnel & mossy stone arch framing the delta waterfall approach (off walkable path)
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_cave_root_tunnel", out PlanetaryDriveAssetSpec tunnelSpec))
            {
                SpawnExplicit(host, tunnelSpec, cx - 108f, cz - 86f, terrainY, 42f, 18.0f, 1.8f);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_mossy_stone_arch_bridge", out PlanetaryDriveAssetSpec archBridgeSpec))
            {
                SpawnExplicit(host, archBridgeSpec, cx + 116f, cz - 72f, terrainY, 18f, 12.0f, 1.2f);
            }
        }

        /// <summary>
        /// Habitat 2 -- Acid Jellyfish Mangrove SE (280, -290, Y=1.2m).
        /// </summary>
        private static void DressAcidMangroveHabitat(
            Transform root,
            Func<float, float, float> floorY,
            Func<float, float, float> terrainY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_AcidMangrove");
            if (host == null) return;

            float cx = SelvaVyrWorldData.MangroveCenterX;
            float cz = SelvaVyrWorldData.MangroveCenterZ;

            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyanSpec))
            {
                SpawnOrbit(host, banyanSpec, cx, cz, 88f, new[] { 215f, 268f, 322f, 18f, 52f }, floorY, 18.5f, 0.35f, faceCenter: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_mushroom_shelf_cluster", out PlanetaryDriveAssetSpec shelfSpec))
            {
                SpawnOrbit(host, shelfSpec, cx, cz, 78f, new[] { 205f, 250f, 305f, 348f, 34f }, floorY, 3.8f, 0.14f, faceCenter: false);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> swampFlora = SelvaVyrPhase6DriveAssetCatalog.GetMany(
                "vy_tropical_plants_pack",
                "vy_grass_jungle_fern",
                "vm_fern_02",
                "vy_moss_01",
                "vy_rock_boulder_mossy");
            if (swampFlora.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, swampFlora, cx, cz, 56f, 95f, 34, 60201, floorY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.40f, embedMeters: 0.12f, maxTiltDeg: 6f);
            }
            PlanetaryDriveKitDresserBase.ScatterRing(
                host, new[] { s_specGrassTuft }, cx, cz, 56f, 95f, 16, 60202, floorY, keepClear,
                heightScaleMin: 0.85f, heightScaleMax: 1.40f, embedMeters: 0.10f, maxTiltDeg: 6f,
                tint: s_mossyTealGrassTint);
            ScatterIslandCoreUnderstory(host, cx, cz, 18f, 54f, 16, 60209, floorY, keepClear);

            // Lagoon rim SE waterfall seated cleanly into the turquoise basin with cliff & root backing
            SpawnLagoonRimWaterfall(host, "SE", 90.3f, -202.8f, -24f, 34f, terrainY);

            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_mossy_stone_arch_bridge", out PlanetaryDriveAssetSpec archBridgeSpec))
            {
                SpawnExplicit(host, archBridgeSpec, cx + 108f, cz - 88f, terrainY, -28f, 13.0f, 1.3f);
            }
        }

        /// <summary>
        /// Habitat 3 -- Giant Mushroom Forest W (-350, 40, Y=2.0m).
        /// </summary>
        private static void DressMushroomForestHabitat(
            Transform root,
            Func<float, float, float> floorY,
            Func<float, float, float> terrainY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_MushroomForest");
            if (host == null) return;

            float cx = SelvaVyrWorldData.MushroomCenterX;
            float cz = SelvaVyrWorldData.MushroomCenterZ;

            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_mushroom_shelf_cluster", out PlanetaryDriveAssetSpec shelfSpec))
            {
                SpawnOrbit(host, shelfSpec, cx, cz, 78f, new[] { 128f, 158f, 188f, 218f, 248f, 306f, 38f }, floorY, 5.2f, 0.16f, faceCenter: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_crystal_amber_sap", out PlanetaryDriveAssetSpec sapSpec))
            {
                SpawnOrbit(host, sapSpec, cx, cz, 72f, new[] { 142f, 204f, 294f, 52f }, floorY, 4.8f, 0.18f, faceCenter: false);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_flower_spore_lantern", out PlanetaryDriveAssetSpec lanternSpec))
            {
                SpawnOrbit(host, lanternSpec, cx, cz, 64f, new[] { 116f, 174f, 232f, 318f, 46f }, floorY, 3.6f, 0.10f, faceCenter: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyanSpec))
            {
                SpawnOrbit(host, banyanSpec, cx, cz, 86f, new[] { 148f, 210f, 238f }, floorY, 19.0f, 0.35f, faceCenter: true);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> shroomFlora = SelvaVyrPhase6DriveAssetCatalog.GetMany(
                "vy_flower_cluster_bio",
                "vy_grass_jungle_fern",
                "vm_fern_02",
                "vy_moss_01",
                "vy_tropical_plants_pack");
            if (shroomFlora.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, shroomFlora, cx, cz, 48f, 88f, 36, 60301, floorY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.45f, embedMeters: 0.08f, maxTiltDeg: 5f);
            }
            ScatterIslandCoreUnderstory(host, cx, cz, 16f, 48f, 16, 60309, floorY, keepClear);

            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_cave_root_tunnel", out PlanetaryDriveAssetSpec tunnelSpec))
            {
                SpawnExplicit(host, tunnelSpec, cx - 108f, cz + 68f, terrainY, 74f, 21.0f, 2.0f);
            }

            // Lagoon rim SW waterfall seated cleanly into the turquoise basin with cliff & root backing
            SpawnLagoonRimWaterfall(host, "SW", -90.3f, -202.8f, 24f, 34f, terrainY);
        }

        /// <summary>
        /// Habitat 4 -- Elevated Mother-Canopy Skyway (Center 0, 0, Y = +18m!).
        /// Keeps the ring walking lane (R=88..108m) and 4 radial spokes 100% clear.
        /// </summary>
        private static void DressCanopySkywayHabitat(
            Transform root,
            Func<float, float, float> canopyY,
            Func<float, float, float> terrainY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_CanopySkyway");
            if (host == null) return;

            // Hero Mother-Canopy hearth framing the north-western edge of the elevated central sanctum
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_boss_mother_canopy_hearth", out PlanetaryDriveAssetSpec hearthSpec))
            {
                SpawnOrbit(host, hearthSpec, 0f, 0f, 40.5f, new[] { 132f, 48f }, canopyY, 13.5f, 0.25f, faceCenter: true);
            }

            // Elevated canopy root bridge spans framing the outer edges of the +18m highway
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_custom_canopy_root_bridge_span", out PlanetaryDriveAssetSpec spanSpec))
            {
                float[] spanAngles = { 45f, 192f, 250f, 340f };
                for (int i = 0; i < spanAngles.Length; i++)
                {
                    float rad = spanAngles[i] * Mathf.Deg2Rad;
                    float sx = Mathf.Cos(rad) * 112.5f;
                    float sz = Mathf.Sin(rad) * 112.5f;
                    SpawnExplicit(host, spanSpec, sx, sz, canopyY, -spanAngles[i] + 90f, 11.5f, 0.35f);
                }
            }

            // Ethereal feather trees perched strictly on the outer rim of the central disc & skywalk
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_aetheris_feathertree", out PlanetaryDriveAssetSpec featherSpec))
            {
                SpawnOrbit(host, featherSpec, 0f, 0f, 41.0f, new[] { 22f, 158f, 202f, 338f }, canopyY, 14.5f, 0.22f, faceCenter: false);
                SpawnOrbit(host, featherSpec, 0f, 0f, 112.5f, new[] { 30f, 60f, 120f, 150f, 210f, 240f, 290f, 330f }, canopyY, 15.5f, 0.24f, faceCenter: false);
            }

            // Hanging vines anchored strictly BENEATH the elevated canopy rim, central sanctum, spokes & high SkyRamps
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vm_vine_hanging", out PlanetaryDriveAssetSpec vineSpec))
            {
                float undersideY = SelvaVyrWorldData.CanopyElevationY - 1.15f;
                float[] innerAngles = { 30f, 60f, 120f, 150f, 210f, 240f, 300f, 330f };
                for (int i = 0; i < innerAngles.Length; i++)
                {
                    float rad = innerAngles[i] * Mathf.Deg2Rad;
                    float vx = Mathf.Cos(rad) * 83.2f;
                    float vz = Mathf.Sin(rad) * 83.2f;
                    SpawnHangingUnder(host, vineSpec, vx, vz, undersideY, innerAngles[i] + 180f, 10.5f + (i % 3) * 1.4f, 0.35f);
                }
                float[] outerAngles = { 32f, 58f, 112f, 152f, 202f, 248f, 294f, 344f };
                for (int i = 0; i < outerAngles.Length; i++)
                {
                    float rad = outerAngles[i] * Mathf.Deg2Rad;
                    float vx = Mathf.Cos(rad) * 112.8f;
                    float vz = Mathf.Sin(rad) * 112.8f;
                    SpawnHangingUnder(host, vineSpec, vx, vz, undersideY, outerAngles[i], 11.5f + (i % 3) * 1.6f, 0.35f);
                }
                // Central SkySanctum underside rim
                float[] sanctumAngles = { 28f, 118f, 158f, 224f, 292f, 332f };
                for (int i = 0; i < sanctumAngles.Length; i++)
                {
                    float rad = sanctumAngles[i] * Mathf.Deg2Rad;
                    float vx = Mathf.Cos(rad) * 42.2f;
                    float vz = Mathf.Sin(rad) * 42.2f;
                    SpawnHangingUnder(host, vineSpec, vx, vz, undersideY, sanctumAngles[i] + 90f, 9.2f + (i % 2) * 1.8f, 0.35f);
                }
                // Hanging vines beneath the elevated sides of the 6 SkyRamp bridges
                var highRamps = new (float Ax, float Az, float Bx, float Bz, float Ya, float Yb)[]
                {
                    (-246f, -298f, -72f, -68f, 0.0f, SelvaVyrWorldData.CanopyElevationY),
                    ( 206f, -220f,  72f, -68f, 1.2f, SelvaVyrWorldData.CanopyElevationY),
                    (-266f,   26f, -98f,  10f, 2.0f, SelvaVyrWorldData.CanopyElevationY),
                    ( 258f,   60f,  98f,  22f, 2.6f, SelvaVyrWorldData.CanopyElevationY),
                    (-212f,  244f, -66f,  76f, 3.2f, SelvaVyrWorldData.CanopyElevationY),
                    (  44f,  218f,  22f,  96f, 4.0f, SelvaVyrWorldData.CanopyElevationY),
                };
                for (int r = 0; r < highRamps.Length; r++)
                {
                    var rm = highRamps[r];
                    Vector2 dir = new Vector2(rm.Bx - rm.Ax, rm.Bz - rm.Az).normalized;
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    float t = 0.78f;
                    float mx = Mathf.Lerp(rm.Ax, rm.Bx, t);
                    float mz = Mathf.Lerp(rm.Az, rm.Bz, t);
                    float deckUnderside = Mathf.Lerp(rm.Ya, rm.Yb, t) - 1.10f;
                    SpawnHangingUnder(host, vineSpec, mx + perp.x * 13.5f, mz + perp.y * 13.5f, deckUnderside, r * 55f, 8.2f, 0.35f);
                    SpawnHangingUnder(host, vineSpec, mx - perp.x * 13.5f, mz - perp.y * 13.5f, deckUnderside, r * 55f + 180f, 9.4f, 0.35f);
                }
            }

            // Spore lanterns, amber sap & bioluminescent flowers along the elevated sanctuary edge
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_flower_spore_lantern", out PlanetaryDriveAssetSpec lanternSpec))
            {
                SpawnOrbit(host, lanternSpec, 0f, 0f, 42.0f, new[] { 36f, 68f, 112f, 144f, 216f, 248f, 292f, 324f }, canopyY, 3.3f, 0.08f, faceCenter: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_crystal_amber_sap", out PlanetaryDriveAssetSpec sapSpec))
            {
                SpawnOrbit(host, sapSpec, 0f, 0f, 40.0f, new[] { 232f, 305f }, canopyY, 4.2f, 0.14f, faceCenter: false);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_flower_cluster_bio", out PlanetaryDriveAssetSpec bioFlowerSpec))
            {
                SpawnOrbit(host, bioFlowerSpec, 0f, 0f, 41.5f, new[] { 14f, 74f, 106f, 166f, 194f, 254f, 286f, 346f }, canopyY, 1.8f, 0.06f, faceCenter: false);
            }

            // Mossy boulders anchoring the lagoon piers below the skyway
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_rock_boulder_mossy", out PlanetaryDriveAssetSpec rockSpec))
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, new[] { rockSpec }, 0f, 0f, 128f, 185f, 22, 60401, terrainY, keepClear,
                    heightScaleMin: 1.4f, heightScaleMax: 2.6f, embedMeters: 1.2f, maxTiltDeg: 8f);
            }
        }

        /// <summary>
        /// Habitat 5 -- Stained-Glass Draconic Nursery E (340, 80, Y=2.6m).
        /// Showcases the signature <c>vy_custom_stained_glass_nursery_egg</c> hero assets!
        /// </summary>
        private static void DressDraconicNurseryHabitat(
            Transform root,
            Func<float, float, float> floorY,
            Func<float, float, float> terrainY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_DraconicNursery");
            if (host == null) return;

            float cx = SelvaVyrWorldData.NurseryCenterX;
            float cz = SelvaVyrWorldData.NurseryCenterZ;

            // Showcase ring of radiant stained-glass dragon eggs encircling the sacred nursery nest
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_custom_stained_glass_nursery_egg", out PlanetaryDriveAssetSpec eggSpec))
            {
                float[] eggAngles = { 18f, 52f, 124f, 160f, 212f, 248f, 300f, 336f };
                float[] eggHeights = { 4.2f, 4.8f, 4.0f, 4.6f, 4.4f, 5.0f, 4.2f, 4.6f };
                float[] eggRadii = { 46f, 50f, 52f, 48f, 48f, 52f, 50f, 46f };
                for (int i = 0; i < eggAngles.Length; i++)
                {
                    float rad = eggAngles[i] * Mathf.Deg2Rad;
                    float ex = cx + Mathf.Cos(rad) * eggRadii[i];
                    float ez = cz + Mathf.Sin(rad) * eggRadii[i];
                    if (IsNearBlockingPoint(ex, ez)) continue;
                    float yaw = Mathf.Atan2(cx - ex, cz - ez) * Mathf.Rad2Deg;
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        host, eggSpec, ex, ez, floorY, yaw, eggHeights[i],
                        embedMeters: 0.16f, emissiveClamp: DefaultEmissiveClamp);
                }
            }

            // Radiant flora framing the stained-glass sanctuary arches
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_aetheris_feathertree", out PlanetaryDriveAssetSpec featherSpec))
            {
                SpawnOrbit(host, featherSpec, cx, cz, 82f, new[] { 12f, 58f, 118f, 232f, 314f }, floorY, 16.0f, 0.25f, faceCenter: true);
            }
            // Delicate vines hanging strictly under the upper side lintels of the 3 stained-glass nursery arches
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vm_vine_hanging", out PlanetaryDriveAssetSpec vineSpec))
            {
                float archTopY = floorY(cx, cz) + 10.6f;
                SpawnHangingUnder(host, vineSpec, 288f, 75.2f, archTopY, 90f, 3.2f, 0.25f);
                SpawnHangingUnder(host, vineSpec, 288f, 84.8f, archTopY, 90f, 3.6f, 0.25f);
                SpawnHangingUnder(host, vineSpec, 335.2f, 136f, archTopY, 180f, 3.2f, 0.25f);
                SpawnHangingUnder(host, vineSpec, 344.8f, 136f, archTopY, 180f, 3.5f, 0.25f);
                SpawnHangingUnder(host, vineSpec, 335.2f, 24f, archTopY, 0f, 3.3f, 0.25f);
                SpawnHangingUnder(host, vineSpec, 344.8f, 24f, archTopY, 0f, 3.5f, 0.25f);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_flower_spore_lantern", out PlanetaryDriveAssetSpec lanternSpec))
            {
                SpawnOrbit(host, lanternSpec, cx, cz, 62f, new[] { 34f, 70f, 140f, 224f, 290f, 344f }, floorY, 3.6f, 0.10f, faceCenter: true);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> nurseryFlora = SelvaVyrPhase6DriveAssetCatalog.GetMany(
                "vy_flower_cluster_bio",
                "vy_moss_01",
                "vy_grass_jungle_fern",
                "vy_tropical_plants_pack");
            if (nurseryFlora.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, nurseryFlora, cx, cz, 40f, 86f, 32, 60501, floorY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.35f, embedMeters: 0.08f, maxTiltDeg: 4f);
            }
            ScatterIslandCoreUnderstory(host, cx, cz, 18f, 44f, 14, 60509, floorY, keepClear);

            // Lagoon rim NE waterfall seated cleanly into the turquoise basin with cliff & root backing
            SpawnLagoonRimWaterfall(host, "NE", 181.2f, 131.7f, -126f, 36f, terrainY);
        }

        /// <summary>
        /// Habitat 6 -- Ancestral Purifying Nectar Spring NW (-280, 310, Y=3.2m).
        /// </summary>
        private static void DressNectarSpringHabitat(
            Transform root,
            Func<float, float, float> floorY,
            Func<float, float, float> terrainY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_NectarSpring");
            if (host == null) return;

            float cx = SelvaVyrWorldData.SpringCenterX;
            float cz = SelvaVyrWorldData.SpringCenterZ;

            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_aetheris_feathertree", out PlanetaryDriveAssetSpec featherSpec))
            {
                SpawnOrbit(host, featherSpec, cx, cz, 78f, new[] { 62f, 108f, 152f, 198f }, floorY, 15.5f, 0.25f, faceCenter: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_crystal_amber_sap", out PlanetaryDriveAssetSpec sapSpec))
            {
                SpawnOrbit(host, sapSpec, cx, cz, 66f, new[] { 46f, 94f, 142f, 186f, 240f }, floorY, 4.6f, 0.16f, faceCenter: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_flower_spore_lantern", out PlanetaryDriveAssetSpec lanternSpec))
            {
                SpawnOrbit(host, lanternSpec, cx, cz, 56f, new[] { 24f, 76f, 126f, 174f, 224f }, floorY, 3.4f, 0.10f, faceCenter: true);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> springFlora = SelvaVyrPhase6DriveAssetCatalog.GetMany(
                "vy_moss_01",
                "vy_flower_cluster_bio",
                "vy_grass_jungle_fern",
                "vm_fern_02",
                "vy_rock_boulder_mossy");
            if (springFlora.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, springFlora, cx, cz, 44f, 84f, 30, 60601, floorY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.35f, embedMeters: 0.08f, maxTiltDeg: 5f);
            }
            PlanetaryDriveKitDresserBase.ScatterRing(
                host, new[] { s_specGrassTuft }, cx, cz, 44f, 84f, 14, 60602, floorY, keepClear,
                heightScaleMin: 0.85f, heightScaleMax: 1.35f, embedMeters: 0.06f, maxTiltDeg: 5f,
                tint: s_mossyTealGrassTint);
            ScatterIslandCoreUnderstory(host, cx, cz, 16f, 44f, 14, 60609, floorY, keepClear);

            // Lagoon rim NW waterfall seated cleanly into the turquoise basin with cliff & root backing
            SpawnLagoonRimWaterfall(host, "NW", -90.3f, 202.8f, 156f, 36f, terrainY);

            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_mossy_stone_arch_bridge", out PlanetaryDriveAssetSpec archBridgeSpec))
            {
                SpawnExplicit(host, archBridgeSpec, cx - 102f, cz + 74f, terrainY, -42f, 13.5f, 1.3f);
            }
        }

        /// <summary>
        /// Habitat 7 -- Dredge Antechamber N (60, 260, Y=4.0m). Approach to the toxic barrier gate.
        /// </summary>
        private static void DressDredgeAntechamberHabitat(
            Transform root,
            Func<float, float, float> floorY,
            Func<float, float, float> terrainY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_DredgeAntechamber");
            if (host == null) return;

            float cx = SelvaVyrWorldData.AntechamberCenterX;
            float cz = SelvaVyrWorldData.AntechamberCenterZ;

            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_cave_root_tunnel", out PlanetaryDriveAssetSpec tunnelSpec))
            {
                SpawnExplicit(host, tunnelSpec, cx - 54f, cz - 26f, terrainY, 128f, 16.0f, 1.4f);
                SpawnExplicit(host, tunnelSpec, cx + 52f, cz + 18f, terrainY, -128f, 16.0f, 1.4f);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_rock_boulder_mossy", out PlanetaryDriveAssetSpec rockSpec))
            {
                SpawnOrbit(host, rockSpec, cx, cz, 45f, new[] { 15f, 165f, 210f, 330f }, floorY, 4.8f, 0.35f, faceCenter: true);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> rimFlora = SelvaVyrPhase6DriveAssetCatalog.GetMany(
                "vy_grass_jungle_fern",
                "vy_moss_01",
                "vy_mushroom_shelf_cluster");
            if (rimFlora.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, rimFlora, cx, cz, 34f, 47f, 16, 60701, floorY, keepClear,
                    heightScaleMin: 0.85f, heightScaleMax: 1.25f, embedMeters: 0.08f, maxTiltDeg: 5f);
            }
        }

        /// <summary>
        /// Boss Arena Perimeter around ArenaCenter (60, 370) -- strictly OUTSIDE R = 56m (clear radius 60.5m).
        /// </summary>
        private static void DressArenaPerimeter(
            Transform root,
            Func<float, float, float> floorY,
            Func<float, float, float> terrainY)
        {
            Transform host = EnsureSubGroup(root, "Arena_DredgePerimeter");
            if (host == null) return;

            float ax = SelvaVyrWorldData.ArenaCenterX;
            float az = SelvaVyrWorldData.ArenaCenterZ;

            // Monumental Alchemist Dredge Rigs flanking the northern boss moat outside R=56m
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_boss_alchemist_dredge_rig", out PlanetaryDriveAssetSpec rigSpec))
            {
                SpawnOrbit(host, rigSpec, ax, az, 69f, new[] { 15f, 165f }, terrainY, 24.0f, 1.8f, faceCenter: true, bypassBlockingCheck: true);
                SpawnOrbit(host, rigSpec, ax, az, 74f, new[] { 46f, 134f }, terrainY, 21.0f, 1.8f, faceCenter: true, bypassBlockingCheck: true);
            }

            // Giant Mother-Canopy Hearth flanking the north-western shoulder outside Landmark_ColossalMotherCanopy (60, 452)
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_boss_mother_canopy_hearth", out PlanetaryDriveAssetSpec hearthSpec))
            {
                SpawnExplicit(host, hearthSpec, ax - 84f, az + 96f, terrainY, 138.8f, 28.0f, 2.0f, bypassBlockingCheck: true);
            }

            // Framing mossy boulders & ancient banyan trunks across the outer moat bank
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_rock_boulder_mossy", out PlanetaryDriveAssetSpec rockSpec))
            {
                SpawnOrbit(host, rockSpec, ax, az, 92f, new[] { 20f, 65f, 115f, 160f, 200f, 340f }, terrainY, 8.5f, 1.4f, faceCenter: true, bypassBlockingCheck: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vm_banyan_tree", out PlanetaryDriveAssetSpec banyanSpec))
            {
                SpawnOrbit(host, banyanSpec, ax, az, 98f, new[] { 35f, 145f, 195f, 345f }, terrainY, 24.0f, 1.2f, faceCenter: true, bypassBlockingCheck: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_aetheris_feathertree", out PlanetaryDriveAssetSpec featherSpec))
            {
                SpawnOrbit(host, featherSpec, ax, az, 112f, new[] { 18f, 68f, 112f, 162f, 212f, 328f }, terrainY, 22.0f, 1.1f, faceCenter: true, bypassBlockingCheck: true);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_crystal_amber_sap", out PlanetaryDriveAssetSpec sapSpec))
            {
                SpawnOrbit(host, sapSpec, ax, az, 64f, new[] { 30f, 150f, 215f, 325f }, floorY, 5.2f, 0.25f, faceCenter: true, bypassBlockingCheck: true);
            }
        }

        /// <summary>
        /// Coherent desktop 2000m outer jungle canopy ring (mid-ring gap pockets, R=460..690m inner belt,
        /// R=690..985m deep canopy wall &amp; ridge rim, plus bioluminescent trail overlook accents).
        /// </summary>
        private static void DressOuterJungleVistaRing(
            Transform root,
            Func<float, float, float> terrainY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Outer_JungleVistaRing");
            if (host == null) return;

            IReadOnlyList<PlanetaryDriveAssetSpec> vistaTrees = SelvaVyrPhase6DriveAssetCatalog.GetMany(
                "vm_banyan_tree",
                "vy_aetheris_feathertree",
                "vy_mushroom_shelf_cluster");
            if (vistaTrees.Count > 0)
            {
                // Mid-ring jungle pockets bridging inter-island horizon gaps (R = 242..460m)
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, vistaTrees, 0f, 0f, 242f, SelvaVyrWorldData.OuterRingInnerRadius, 65, 60803, terrainY, keepClear,
                    heightScaleMin: 1.05f, heightScaleMax: 1.75f, embedMeters: 1.0f, maxTiltDeg: 5f, minSpacing: 6.5f);

                // Inner outer-canopy belt (R = 460..690m)
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, vistaTrees, 0f, 0f, SelvaVyrWorldData.OuterRingInnerRadius, 690f, 190, 60801, terrainY, keepClear,
                    heightScaleMin: 1.20f, heightScaleMax: 2.05f, embedMeters: 1.2f, maxTiltDeg: 4f, minSpacing: 12.0f);

                // Deep outer canopy wall & ridge rim (R = 690..985m)
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, vistaTrees, 0f, 0f, 690f, 985f, 220, 60804, terrainY, keepClear,
                    heightScaleMin: 1.35f, heightScaleMax: 2.30f, embedMeters: 1.5f, maxTiltDeg: 4f, minSpacing: 14.0f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> vistaRocksAndFlora = SelvaVyrPhase6DriveAssetCatalog.GetMany(
                "vy_rock_boulder_mossy",
                "vy_tropical_plants_pack",
                "vy_grass_jungle_fern",
                "vm_fern_02",
                "vy_moss_01",
                "vy_flower_cluster_bio");
            if (vistaRocksAndFlora.Count > 0)
            {
                // Mid-to-inner outer ring understory (R = 240..690m)
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, vistaRocksAndFlora, 0f, 0f, 240f, 690f, 210, 60802, terrainY, keepClear,
                    heightScaleMin: 1.05f, heightScaleMax: 1.85f, embedMeters: 0.55f, maxTiltDeg: 6f, minSpacing: 5.5f);

                // Deep outer ring boulders, ferns & bioluminescent ground cover (R = 690..975m)
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host, vistaRocksAndFlora, 0f, 0f, 690f, 975f, 240, 60805, terrainY, keepClear,
                    heightScaleMin: 1.15f, heightScaleMax: 2.10f, embedMeters: 0.65f, maxTiltDeg: 6f, minSpacing: 6.0f);
            }

            // Mossy-teal shared grass tufts carpeting the outer jungle vista ring (R = 240..975m, isSmallFlora)
            PlanetaryDriveKitDresserBase.ScatterRing(
                host, new[] { s_specGrassTuft }, 0f, 0f, 240f, 690f, 42, 60806, terrainY, keepClear,
                heightScaleMin: 1.05f, heightScaleMax: 1.85f, embedMeters: 0.15f, maxTiltDeg: 6f,
                tint: s_mossyTealGrassTint, minSpacing: 5.5f);
            PlanetaryDriveKitDresserBase.ScatterRing(
                host, new[] { s_specGrassTuft }, 0f, 0f, 690f, 975f, 48, 60807, terrainY, keepClear,
                heightScaleMin: 1.15f, heightScaleMax: 2.10f, embedMeters: 0.18f, maxTiltDeg: 6f,
                tint: s_mossyTealGrassTint, minSpacing: 6.0f);

            // Bioluminescent spore lanterns & amber sap crystals framing the 4 broad N/S/E/W root highways
            PlanetaryDriveAssetSpec lanternSpec;
            PlanetaryDriveAssetSpec sapSpec;
            bool hasLantern = SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_flower_spore_lantern", out lanternSpec);
            bool hasSap = SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_crystal_amber_sap", out sapSpec);
            if (hasLantern || hasSap)
            {
                var outerTrails = new (float Ax, float Az, float Bx, float Bz, float Ya)[]
                {
                    (SelvaVyrWorldData.TrailNorthAx, SelvaVyrWorldData.TrailNorthAz, SelvaVyrWorldData.TrailNorthBx, SelvaVyrWorldData.TrailNorthBz, SelvaVyrWorldData.OuterRingBaseFloorY),
                    (SelvaVyrWorldData.TrailSouthAx, -520f, SelvaVyrWorldData.TrailSouthBx, SelvaVyrWorldData.TrailSouthBz, 1.08f),
                    (520f, SelvaVyrWorldData.TrailEastAz, SelvaVyrWorldData.TrailEastBx, SelvaVyrWorldData.TrailEastBz, 2.38f),
                    (-520f, SelvaVyrWorldData.TrailWestAz, SelvaVyrWorldData.TrailWestBx, SelvaVyrWorldData.TrailWestBz, 1.88f),
                };

                float edgeOffset = SelvaVyrWorldData.OuterTrailHalfWidth + 4.5f;
                for (int t = 0; t < outerTrails.Length; t++)
                {
                    var tr = outerTrails[t];
                    Vector2 dir = new Vector2(tr.Bx - tr.Ax, tr.Bz - tr.Az).normalized;
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    for (int s = 0; s < 4; s++)
                    {
                        float f = 0.22f + s * 0.24f;
                        float cx = Mathf.Lerp(tr.Ax, tr.Bx, f);
                        float cz = Mathf.Lerp(tr.Az, tr.Bz, f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float px = cx + perp.x * (side * edgeOffset);
                            float pz = cz + perp.y * (side * edgeOffset);
                            bool useLantern = hasLantern && ((s + (side > 0 ? 1 : 0)) % 2 == 0 || !hasSap);
                            if (useLantern)
                                SpawnExplicit(host, lanternSpec, px, pz, terrainY, s * 63f + side * 25f, 4.2f, 0.14f);
                            else if (hasSap)
                                SpawnExplicit(host, sapSpec, px, pz, terrainY, s * 71f - side * 20f, 5.4f, 0.22f);
                        }
                    }
                }
            }
        }

        private static void ScatterIslandCoreUnderstory(
            Transform parent,
            float centerX,
            float centerZ,
            float minRadius,
            float maxRadius,
            int count,
            int seed,
            Func<float, float, float> floorY,
            Func<float, float, bool> keepClear)
        {
            IReadOnlyList<PlanetaryDriveAssetSpec> understory = SelvaVyrPhase6DriveAssetCatalog.GetMany(
                "vy_grass_jungle_fern",
                "vm_fern_02",
                "vy_moss_01",
                "vy_flower_cluster_bio");
            if (understory.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    parent, understory, centerX, centerZ, minRadius, maxRadius, count, seed, floorY, keepClear,
                    heightScaleMin: 0.72f, heightScaleMax: 1.18f, embedMeters: 0.06f, maxTiltDeg: 4f, minSpacing: 2.8f);
            }
        }

        private static void SpawnLagoonRimWaterfall(
            Transform host,
            string tag,
            float x,
            float z,
            float yawDeg,
            float targetHeight,
            Func<float, float, float> terrainY)
        {
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_venom_waterfall_a", out PlanetaryDriveAssetSpec fallSpec))
            {
                // Anchor base just under lagoon water surface (-3.7m) so it plunges cleanly into the lagoon
                PlanetaryDriveKitDresserBase.SpawnFitted(
                    host, fallSpec, x, z, (_, __) => -3.7f, yawDeg, targetHeight,
                    embedMeters: 0.4f, emissiveClamp: DefaultEmissiveClamp);
            }

            Vector2 outDir = new Vector2(x, z).normalized;
            Vector2 sideDir = new Vector2(-outDir.y, outDir.x);

            // Root tunnel + mossy cliff rock backing radially behind the waterfall (no floating slab in mid-air!)
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_cave_root_tunnel", out PlanetaryDriveAssetSpec tunnelSpec))
            {
                float bx = x + outDir.x * 13f;
                float bz = z + outDir.y * 13f;
                PlanetaryDriveKitDresserBase.SpawnFitted(
                    host, tunnelSpec, bx, bz, terrainY, yawDeg, targetHeight * 0.92f,
                    embedMeters: 2.2f, emissiveClamp: DefaultEmissiveClamp);
            }
            if (SelvaVyrPhase6DriveAssetCatalog.TryGet("vy_rock_boulder_mossy", out PlanetaryDriveAssetSpec rockSpec))
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float rx = x + outDir.x * 10f + sideDir.x * (side * 12f);
                    float rz = z + outDir.y * 10f + sideDir.y * (side * 12f);
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        host, rockSpec, rx, rz, terrainY, yawDeg + side * 28f, targetHeight * 0.72f,
                        embedMeters: 2.4f, emissiveClamp: DefaultEmissiveClamp);
                }
            }

            // Plunge pool splash mist particles at lagoon level
            var splashGo = new GameObject($"WaterfallSplashMist_{tag}");
            splashGo.transform.SetParent(host, false);
            splashGo.transform.position = new Vector3(x - outDir.x * 5f, -2.8f, z - outDir.y * 5f);
            var ps = splashGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
            main.maxParticles = 65;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.32f, 0.98f, 0.88f, 0.34f),
                new Color(0.76f, 1.00f, 0.96f, 0.24f));
            var em = ps.emission;
            em.rateOverTime = 16f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 1.5f, 8f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            var ren = splashGo.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var mat = BiomeVisualPolishUtility.CreateSoftParticleMaterial($"MAT_SelvaVyr_WaterfallSplash_{tag}", new Color(0.54f, 0.98f, 0.92f, 0.34f), additive: false);
                if (mat != null) ren.sharedMaterial = mat;
                ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static GameObject SpawnHangingUnder(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float x,
            float z,
            float anchorUndersideY,
            float yawDeg,
            float targetHeight,
            float anchorEmbedMeters)
        {
            // Place mesh TOP at anchorUndersideY + anchorEmbedMeters so vines strictly hang downward beneath overhead structures
            float bottomY = anchorUndersideY - targetHeight + anchorEmbedMeters;
            return PlanetaryDriveKitDresserBase.SpawnFitted(
                parent, spec, x, z, (_, __) => bottomY, yawDeg, targetHeight,
                embedMeters: 0f, emissiveClamp: DefaultEmissiveClamp);
        }

        private static Transform EnsureSubGroup(Transform parent, string name)
        {
            return PlanetaryDriveKitDresserBase.EnsureChildRoot(parent, name, out _);
        }

        private static void SpawnOrbit(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float centerX,
            float centerZ,
            float radius,
            float[] anglesDeg,
            Func<float, float, float> sampleY,
            float targetHeight,
            float embed,
            bool faceCenter,
            bool bypassBlockingCheck = false)
        {
            for (int i = 0; i < anglesDeg.Length; i++)
            {
                float rad = anglesDeg[i] * Mathf.Deg2Rad;
                float x = centerX + Mathf.Cos(rad) * radius;
                float z = centerZ + Mathf.Sin(rad) * radius;
                float yaw = faceCenter
                    ? Mathf.Atan2(centerX - x, centerZ - z) * Mathf.Rad2Deg
                    : anglesDeg[i] + i * 37f;
                SpawnExplicit(parent, spec, x, z, sampleY, yaw, targetHeight, embed, bypassBlockingCheck);
            }
        }

        private static GameObject SpawnExplicit(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float x,
            float z,
            Func<float, float, float> sampleY,
            float yawDeg,
            float targetHeight,
            float embed,
            bool bypassBlockingCheck = false)
        {
            if (!bypassBlockingCheck && IsKeepClear(x, z))
                return null;

            return PlanetaryDriveKitDresserBase.SpawnFitted(
                parent,
                spec,
                x,
                z,
                sampleY,
                yawDeg,
                targetHeight,
                embedMeters: embed,
                emissiveClamp: DefaultEmissiveClamp);
        }

        private static float SampleWalkableOrSculptedY(float x, float z)
        {
            float walkableY = SelvaVyrWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable ? walkableY : SelvaVyrTerrainSculptRules.SampleTerrainSculptedY(x, z);
        }

        private static bool IsKeepClear(float x, float z)
        {
            // Keep open 2000m horizon border drop strictly free of floating props
            float maxEdge = SelvaVyrWorldData.HalfExtentMeters - 12f;
            if (Mathf.Abs(x) > maxEdge || Mathf.Abs(z) > maxEdge)
                return true;

            // Boss Arena strictly clear inside R=56m (+4.5m safety buffer)
            float adx = x - SelvaVyrWorldData.ArenaCenterX;
            float adz = z - SelvaVyrWorldData.ArenaCenterZ;
            if (adx * adx + adz * adz < ArenaClearRadius * ArenaClearRadius)
                return true;

            // Keep elevated Canopy circular highway walking centerline clear (R = 88..108m)
            float rCenter = Mathf.Sqrt(x * x + z * z);
            if (rCenter > 87f && rCenter < 109f)
                return true;

            // Keep all bridges, canopy radial spokes & SkyRamps clear
            for (int i = 0; i < s_clearCorridors.Length; i++)
            {
                CorridorSegment seg = s_clearCorridors[i];
                float d = PlanetaryHabitatSystem.DistanceToSegment(x, z, seg.Ax, seg.Az, seg.Bx, seg.Bz);
                if (d < seg.ClearHalfWidth)
                    return true;
            }

            return IsNearBlockingPoint(x, z);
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

            // Default player spawn (Delta SW) and barrier gate
            list.Add(new KeepClearPoint(SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ, 18f));
            list.Add(new KeepClearPoint(SelvaVyrWorldData.BarrierGateX, SelvaVyrWorldData.BarrierGateZ, 18f));

            // All world slots ([F] interactables, checkpoints, chests, NPCs, props, landmarks)
            List<SelvaVyrAssetSlotSpec> slots = SelvaVyrWorldData.GetWorldAssetSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                SelvaVyrAssetSlotSpec s = slots[i];
                if (s == null) continue;
                float radius = s.IsInteractable ? Mathf.Max(9.0f, s.InteractRadiusMeters + 4.0f) : 6.0f;
                list.Add(new KeepClearPoint(s.PosX, s.PosZ, radius));
            }

            // All 6 Lore Shrines
            List<HabitatLoreShrineDef> shrines = SelvaVyrWorldData.GetLoreShrines();
            for (int i = 0; i < shrines.Count; i++)
            {
                HabitatLoreShrineDef sh = shrines[i];
                if (sh == null) continue;
                list.Add(new KeepClearPoint(sh.PosX, sh.PosZ, 9.0f));
            }

            // All 28 enemy spawns + patrol radii
            List<SelvaVyrEnemySpawnSpec> spawns = SelvaVyrWorldData.GetEnemySpawns();
            for (int i = 0; i < spawns.Count; i++)
            {
                SelvaVyrEnemySpawnSpec sp = spawns[i];
                if (sp == null) continue;
                float radius = (sp.IsFinalBoss || sp.IsMiniBoss)
                    ? Mathf.Max(16f, sp.PatrolRadius + 6f)
                    : Mathf.Max(8.5f, sp.PatrolRadius + 3.5f);
                list.Add(new KeepClearPoint(sp.PosX, sp.PosZ, radius));
            }

            s_keepClearPoints = list.ToArray();
        }
    }
}
