using System;
using System.Collections.Generic;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Presentation.EclipsePerpetuo
{
    /// <summary>
    /// Strictly idempotent DriveKit environment dresser for <b>Fase 8 - Santuario do Eclipse Perpetuo</b>.
    /// Explicitly populates all 22 assets from <see cref="EclipsePerpetuoPhase8DriveAssetCatalog"/>
    /// across all 7 habitats (Solar Courtyard, Solar Colonnades, Orla Solar Gardens, S-curve Penumbra Ridge,
    /// Night Grove, Obsidian Catacombs, North Cathedral Arena outside R=58m), plus South Gate, Obsidian Gate
    /// flanks, and the outer eclipse horizon ring. Keeps walkable centerlines, spawn, NPCs, interactables,
    /// checkpoints, chests, shrines, and enemy patrol radii 100% clear with stripped colliders.
    /// </summary>
    public static class EclipsePerpetuoRealisticDresser
    {
        public const string DressedRootName = "EclipsePerpetuo_DriveKit_Dressed";

        private const float DefaultEmissiveClamp = 1.90f;
        private const float ArenaClearRadius = EclipsePerpetuoWorldData.ArenaRadius + 3.0f;

        private static readonly PlanetaryDriveAssetSpec s_grassTuftSpec = new PlanetaryDriveAssetSpec(
            "env_grass_tuft_a",
            "Models/EnvironmentKit/Phase11_SharedArenas/env_grass_tuft_a",
            "env_grass_tuft_a",
            PlanetaryDriveAssetCategory.Flora,
            0.85f,
            isCustomSculpt: false,
            isSmallFlora: true);

        private static readonly PlanetaryDriveAssetSpec s_brokenSarcophagusSpec = new PlanetaryDriveAssetSpec(
            "int_sarcophagus_broken",
            "Models/EnvironmentKit/Phase11_SharedArenas/int_sarcophagus_broken",
            "int_sarcophagus_broken",
            PlanetaryDriveAssetCategory.PropClutter,
            1.85f);

        private static readonly PlanetaryDriveAssetSpec s_stoneWellSpec = new PlanetaryDriveAssetSpec(
            "clt_stone_well_cistern",
            "Models/EnvironmentKit/Phase11_SharedArenas/clt_stone_well_cistern",
            "clt_stone_well_cistern",
            PlanetaryDriveAssetCategory.Architecture,
            3.10f);

        private static readonly PlanetaryDriveAssetSpec[] s_grassTuftPool = { s_grassTuftSpec };
        private static readonly PlanetaryDriveAssetSpec[] s_sarcophagusPool = { s_brokenSarcophagusSpec };
        private static readonly Color s_solarSageGoldTint = new Color(0.92f, 0.90f, 0.68f, 1f);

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

        private struct BridgeSegment
        {
            public float Ax;
            public float Az;
            public float Bx;
            public float Bz;
            public float HalfWidth;

            public BridgeSegment(float ax, float az, float bx, float bz, float halfWidth)
            {
                Ax = ax;
                Az = az;
                Bx = bx;
                Bz = bz;
                HalfWidth = halfWidth;
            }
        }

        // Exact mirror of EclipsePerpetuoWorldData.SampleWalkableFloorY bridge segments + clearance
        private static readonly BridgeSegment[] s_bridges =
        {
            new BridgeSegment(-34f, -365f, -182f, -290f, 26f),  // South -> Solar Courtyard
            new BridgeSegment(-265f, -178f, -322f, -86f, 28f),  // Solar Courtyard -> Colonnades
            new BridgeSegment(-252f, 6f, -54f, 4f, 26f),        // Solar Colonnades -> Penumbra Ridge
            new BridgeSegment(-306f, 112f, -248f, 198f, 26f),   // Solar Colonnades -> Orla Gardens
            new BridgeSegment(-145f, 258f, -44f, 250f, 24f),    // Orla Gardens -> North Antechamber
            new BridgeSegment(34f, -365f, 182f, -280f, 26f),    // South -> Night Grove
            new BridgeSegment(268f, -168f, 322f, -72f, 28f),    // Night Grove -> Obsidian Catacombs
            new BridgeSegment(252f, 12f, 54f, 6f, 26f),         // Obsidian Catacombs -> Penumbra Ridge
            new BridgeSegment(292f, 124f, 168f, 232f, 26f),     // Obsidian Catacombs -> NE Approach
            new BridgeSegment(168f, 232f, 46f, 250f, 24f),      // NE Approach -> North Antechamber
            new BridgeSegment(0f, 262f, 0f, 304f, 25f),         // Obsidian Gate Viaduct
            // 4 Outer 2000m Causeways (N/S/E/W, full width + clearance margin)
            new BridgeSegment(0f, -438f, 0f, -980f, 42f),       // South Outer Causeway
            new BridgeSegment(-430f, 10f, -980f, 10f, 42f),     // West Solar Outer Causeway
            new BridgeSegment(430f, 25f, 980f, 25f, 42f),       // East Obsidian Outer Causeway
            new BridgeSegment(0f, 505f, 0f, 980f, 42f)          // North Eclipse Outer Causeway
        };

        private static KeepClearPoint[] s_keepClearPoints;

        public static void EnsureDressed(EclipsePerpetuoBuiltWorld world)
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
            Func<float, float, float> groundY = EclipsePerpetuoTerrainSculptRules.SampleTerrainSculptedY;
            Func<float, float, bool> keepClear = IsKeepClear;

            DressSouthGate(root, deckY, groundY, keepClear);
            DressSolarWestHabitats(root, deckY, groundY, keepClear);
            DressPenumbraRidgeSpine(root, deckY, groundY, keepClear);
            DressNightGroveHabitat(root, deckY, groundY, keepClear);
            DressObsidianCatacombsHabitat(root, deckY, groundY, keepClear);
            DressObsidianGateAndAntechamber(root, deckY, groundY, keepClear);
            DressNorthCathedralArenaPerimeter(root, groundY, keepClear);
            DressOuterEclipseHorizonRing(root, groundY, keepClear);
        }

        /// <summary>
        /// South Penumbra Gate (0, -390, rx=92, rz=64, Y=0.0m): arrival threshold &amp; polarity braziers.
        /// </summary>
        private static void DressSouthGate(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Gate_SouthPenumbra");
            if (host == null) return;

            float cx = EclipsePerpetuoTerrainSculptRules.SouthGateCenterX;
            float cz = EclipsePerpetuoTerrainSculptRules.SouthGateCenterZ;

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_sanctuary_stone_braziers", out PlanetaryDriveAssetSpec brazier))
            {
                SpawnCleared(host, brazier, cx - 28f, cz - 26f, deckY, 20f, 3.2f, 0.08f);
                SpawnCleared(host, brazier, cx + 28f, cz - 26f, deckY, -20f, 3.2f, 0.08f);
                SpawnCleared(host, brazier, cx - 48f, cz - 6f, deckY, 45f, 3.4f, 0.08f);
                SpawnCleared(host, brazier, cx + 48f, cz - 6f, deckY, -45f, 3.4f, 0.08f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_solar_wing_pillar", out PlanetaryDriveAssetSpec solarPillar))
            {
                SpawnCleared(host, solarPillar, cx - 64f, cz - 30f, deckY, 35f, 11.5f, 0.18f);
                SpawnCleared(host, solarPillar, cx - 78f, cz + 4f, deckY, 65f, 12.2f, 0.18f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_abyssal_wing_pillar", out PlanetaryDriveAssetSpec abyssalPillar))
            {
                SpawnCleared(host, abyssalPillar, cx + 64f, cz - 30f, deckY, -35f, 11.5f, 0.18f);
                SpawnCleared(host, abyssalPillar, cx + 78f, cz + 4f, deckY, -65f, 12.2f, 0.18f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_cave_sanctuary_arch", out PlanetaryDriveAssetSpec caveArch))
            {
                SpawnCleared(host, caveArch, cx - 108f, cz - 52f, groundY, 38f, 16.5f, 1.4f);
                SpawnCleared(host, caveArch, cx + 108f, cz - 52f, groundY, -38f, 16.5f, 1.4f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_crystal_anu_prism", out PlanetaryDriveAssetSpec prism))
            {
                SpawnCleared(host, prism, cx - 70f, cz - 46f, groundY, 15f, 7.6f, 0.45f, DefaultEmissiveClamp);
                SpawnCleared(host, prism, cx + 70f, cz - 46f, groundY, -15f, 7.6f, 0.45f, DefaultEmissiveClamp);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> gateFlora = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                "eg_flower_starlight_lotus");
            ScatterAnnulusCleared(host, gateFlora, cx, cz, 52f, 88f, 18, 80101, deckY, keepClear, 0.75f, 1.30f, 0.04f);
            ScatterAnnulusCleared(
                host, s_grassTuftPool, cx, cz, 48f, 86f, 16, 80111, deckY,
                (x, z) => x >= -10f || keepClear(x, z), 0.75f, 1.35f, 0.06f, s_solarSageGoldTint);
        }

        /// <summary>
        /// Solar West Hemisphere:
        /// 1. Solar Dawn Courtyard (-240, -260, rx=128, rz=102, Y=1.0m)
        /// 2. Incandescent Marble Colonnades (-335, 10, rx=114, rz=140, Y=2.0m)
        /// 3. Sister Orla Solar Gardens (-225, 250, rx=124, rz=98, Y=3.4m)
        /// </summary>
        private static void DressSolarWestHabitats(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform courtHost = EnsureSubGroup(root, "Habitat_01_SolarCourtyard");
            Transform colHost = EnsureSubGroup(root, "Habitat_02_SolarColonnades");
            Transform orlaHost = EnsureSubGroup(root, "Habitat_03_OrlaSolarGardens");

            bool hasColonnade = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_custom_solar_garden_colonnade", out PlanetaryDriveAssetSpec colonnade);
            bool hasSolarPillar = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_solar_wing_pillar", out PlanetaryDriveAssetSpec solarPillar);
            bool hasRitualAltar = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_ritual_altar", out PlanetaryDriveAssetSpec ritualAltar);
            bool hasBrazier = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_sanctuary_stone_braziers", out PlanetaryDriveAssetSpec brazier);
            bool hasLotus = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_flower_starlight_lotus", out PlanetaryDriveAssetSpec lotus);
            bool hasPrism = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_crystal_anu_prism", out PlanetaryDriveAssetSpec prism);
            bool hasTree = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_tree_eclipse_silhouette", out PlanetaryDriveAssetSpec tree);
            bool hasWaterfall = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_nebula_waterfall_a", out PlanetaryDriveAssetSpec waterfall);
            bool hasCaveArch = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_cave_sanctuary_arch", out PlanetaryDriveAssetSpec caveArch);

            // --- Habitat 1: Solar Dawn Courtyard ---
            if (courtHost != null)
            {
                float cx = EclipsePerpetuoTerrainSculptRules.SolarCourtyardCenterX;
                float cz = EclipsePerpetuoTerrainSculptRules.SolarCourtyardCenterZ;

                if (hasColonnade)
                {
                    SpawnCleared(courtHost, colonnade, cx - 96f, cz - 28f, deckY, 76f, 10.2f, 0.20f);
                    SpawnCleared(courtHost, colonnade, cx + 12f, cz - 86f, deckY, 6f, 9.8f, 0.20f);
                }

                if (hasSolarPillar)
                {
                    float[] angs = { 135f, 185f, 230f, 315f };
                    for (int i = 0; i < angs.Length; i++)
                        SpawnEllipseRim(courtHost, solarPillar, cx, cz, 118f, 92f, angs[i], deckY, faceCenter: true, 12.0f + (i % 2) * 1.4f, 0.20f);
                }

                if (hasRitualAltar)
                    SpawnCleared(courtHost, ritualAltar, cx - 88f, cz + 46f, deckY, 130f, 4.4f, 0.12f);

                if (hasBrazier)
                {
                    SpawnCleared(courtHost, brazier, cx - 42f, cz - 72f, deckY, 0f, 3.2f, 0.08f);
                    SpawnCleared(courtHost, brazier, cx + 52f, cz - 66f, deckY, 0f, 3.2f, 0.08f);
                    SpawnCleared(courtHost, brazier, cx - 102f, cz + 14f, deckY, 90f, 3.2f, 0.08f);
                }

                if (hasTree)
                {
                    SpawnCleared(courtHost, tree, cx - 148f, cz - 78f, groundY, 24f, 15.5f, 0.45f);
                    SpawnCleared(courtHost, tree, cx - 156f, cz + 38f, groundY, 148f, 14.0f, 0.40f);
                }

                SpawnEllipseRim(courtHost, s_stoneWellSpec, cx, cz, 102f, 80f, 158f, deckY, faceCenter: true, 3.2f, 0.14f);
                SpawnEllipseRim(courtHost, s_stoneWellSpec, cx, cz, 102f, 80f, 212f, deckY, faceCenter: true, 3.1f, 0.14f);

                IReadOnlyList<PlanetaryDriveAssetSpec> courtFlora = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                    "eg_flower_starlight_lotus");
                ScatterAnnulusCleared(courtHost, courtFlora, cx, cz, 78f, 122f, 24, 80201, deckY, keepClear, 0.8f, 1.35f, 0.04f);
                ScatterAnnulusCleared(courtHost, s_grassTuftPool, cx, cz, 68f, 120f, 26, 80211, deckY, keepClear, 0.75f, 1.40f, 0.06f, s_solarSageGoldTint);
            }

            // --- Habitat 2: Incandescent Marble Colonnades ---
            if (colHost != null)
            {
                float cx = EclipsePerpetuoTerrainSculptRules.SolarColonnadesCenterX;
                float cz = EclipsePerpetuoTerrainSculptRules.SolarColonnadesCenterZ;

                if (hasColonnade)
                {
                    SpawnCleared(colHost, colonnade, cx - 86f, cz - 62f, deckY, 90f, 11.2f, 0.22f);
                    SpawnCleared(colHost, colonnade, cx - 86f, cz + 68f, deckY, 90f, 11.2f, 0.22f);
                    SpawnCleared(colHost, colonnade, cx - 44f, cz - 118f, deckY, 22f, 10.6f, 0.22f);
                }

                if (hasSolarPillar)
                {
                    float[] angs = { 125f, 160f, 200f, 235f, 310f, 45f };
                    for (int i = 0; i < angs.Length; i++)
                        SpawnEllipseRim(colHost, solarPillar, cx, cz, 104f, 130f, angs[i], deckY, faceCenter: true, 13.0f + (i % 2) * 1.6f, 0.22f);
                }

                if (hasWaterfall)
                {
                    // Framing the west chasm edge facing the solar colonnades
                    SpawnCleared(colHost, waterfall, -198f, -52f, groundY, -90f, 19.5f, 2.2f);
                    SpawnCleared(colHost, waterfall, -196f, 76f, groundY, -90f, 18.0f, 2.0f);
                }

                if (hasPrism)
                {
                    SpawnCleared(colHost, prism, cx - 72f, cz - 88f, deckY, 45f, 7.2f, 0.20f, DefaultEmissiveClamp);
                    SpawnCleared(colHost, prism, cx + 68f, cz + 92f, deckY, -45f, 7.2f, 0.20f, DefaultEmissiveClamp);
                }

                if (hasBrazier)
                {
                    SpawnCleared(colHost, brazier, cx - 54f, cz - 28f, deckY, 90f, 3.4f, 0.08f);
                    SpawnCleared(colHost, brazier, cx - 54f, cz + 38f, deckY, 90f, 3.4f, 0.08f);
                }

                if (hasLotus)
                {
                    IReadOnlyList<PlanetaryDriveAssetSpec> colFlora = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                        "eg_flower_starlight_lotus");
                    ScatterAnnulusCleared(colHost, colFlora, cx, cz, 72f, 128f, 26, 80301, deckY, keepClear, 0.75f, 1.35f, 0.04f);
                }
            }

            // --- Habitat 3: Sister Orla Solar Gardens ---
            if (orlaHost != null)
            {
                float cx = EclipsePerpetuoTerrainSculptRules.OrlaGardensCenterX;
                float cz = EclipsePerpetuoTerrainSculptRules.OrlaGardensCenterZ;

                if (hasColonnade)
                {
                    SpawnCleared(orlaHost, colonnade, cx - 92f, cz + 28f, deckY, 108f, 10.6f, 0.20f);
                    SpawnCleared(orlaHost, colonnade, cx + 8f, cz + 82f, deckY, 180f, 10.2f, 0.20f);
                }

                if (hasRitualAltar)
                    SpawnCleared(orlaHost, ritualAltar, cx - 58f, cz - 54f, deckY, 40f, 4.6f, 0.14f);

                if (hasSolarPillar)
                {
                    SpawnEllipseRim(orlaHost, solarPillar, cx, cz, 114f, 88f, 118f, deckY, faceCenter: true, 12.2f, 0.20f);
                    SpawnEllipseRim(orlaHost, solarPillar, cx, cz, 114f, 88f, 178f, deckY, faceCenter: true, 11.8f, 0.20f);
                    SpawnEllipseRim(orlaHost, solarPillar, cx, cz, 114f, 88f, 232f, deckY, faceCenter: true, 11.8f, 0.20f);
                }

                if (hasCaveArch)
                    SpawnCleared(orlaHost, caveArch, cx - 146f, cz + 78f, groundY, 138f, 17.5f, 1.5f);

                if (hasTree)
                {
                    SpawnCleared(orlaHost, tree, cx - 152f, cz - 18f, groundY, 45f, 14.8f, 0.42f);
                    SpawnCleared(orlaHost, tree, cx - 88f, cz + 124f, groundY, 182f, 15.6f, 0.46f);
                    SpawnCleared(orlaHost, tree, cx + 48f, cz + 118f, groundY, 215f, 14.2f, 0.40f);
                }

                SpawnEllipseRim(orlaHost, s_stoneWellSpec, cx, cz, 96f, 76f, 148f, deckY, faceCenter: true, 3.3f, 0.14f);
                SpawnEllipseRim(orlaHost, s_stoneWellSpec, cx, cz, 96f, 76f, 206f, deckY, faceCenter: true, 3.2f, 0.14f);

                if (hasLotus)
                {
                    IReadOnlyList<PlanetaryDriveAssetSpec> orlaFlora = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                        "eg_flower_starlight_lotus");
                    ScatterAnnulusCleared(orlaHost, orlaFlora, cx, cz, 52f, 116f, 34, 80401, deckY, keepClear, 0.85f, 1.45f, 0.04f);
                }
                ScatterAnnulusCleared(orlaHost, s_grassTuftPool, cx, cz, 48f, 114f, 32, 80411, deckY, keepClear, 0.80f, 1.45f, 0.06f, s_solarSageGoldTint);
            }
        }

        /// <summary>
        /// S-curve Penumbra Ridge Spine (z in [-330, 210]) + Central Penumbra Plaza (0, 0, rx=108, rz=96, Y=2.4m).
        /// Showcases hero custom Yin-Yang monument <c>f8_custom_penumbra_ridge_obelisk</c> along both flanks.
        /// </summary>
        private static void DressPenumbraRidgeSpine(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_04_PenumbraRidge");
            if (host == null) return;

            bool hasObelisk = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_custom_penumbra_ridge_obelisk", out PlanetaryDriveAssetSpec ridgeObelisk);
            bool hasEngine = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_penumbra_engine_altar", out PlanetaryDriveAssetSpec engineAltar);
            bool hasPrism = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_crystal_anu_prism", out PlanetaryDriveAssetSpec prism);
            bool hasBrazier = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_sanctuary_stone_braziers", out PlanetaryDriveAssetSpec brazier);
            bool hasSolarPillar = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_solar_wing_pillar", out PlanetaryDriveAssetSpec solarPillar);
            bool hasAbyssalPillar = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_abyssal_wing_pillar", out PlanetaryDriveAssetSpec abyssalPillar);

            // Dramatic S-curve sentinel obelisks flanking the central divide without blocking the spine centerline
            if (hasObelisk)
            {
                float[] spineZ = { -305f, -210f, -118f, 118f, 205f };
                for (int i = 0; i < spineZ.Length; i++)
                {
                    float z = spineZ[i];
                    float ridgeX = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z);
                    float lat = (Mathf.Abs(z) < 120f) ? 84f : 56f;
                    // Left (Solar-facing) & Right (Umbral-facing) split obelisks
                    SpawnCleared(host, ridgeObelisk, ridgeX - lat, z, groundY, 90f, 13.5f + (i % 2) * 1.5f, 0.9f, DefaultEmissiveClamp);
                    SpawnCleared(host, ridgeObelisk, ridgeX + lat, z, groundY, -90f, 13.5f + ((i + 1) % 2) * 1.5f, 0.9f, DefaultEmissiveClamp);
                }

                // Twin monumental obelisks framing the Central Penumbra Plaza diagonal corners
                SpawnCleared(host, ridgeObelisk, -92f, -66f, deckY, 40f, 14.5f, 0.30f, DefaultEmissiveClamp);
                SpawnCleared(host, ridgeObelisk, 92f, 66f, deckY, -140f, 14.5f, 0.30f, DefaultEmissiveClamp);
            }

            // Central Penumbra Engine Altars positioned outside the plaza core & shrine clear radii
            if (hasEngine)
            {
                SpawnCleared(host, engineAltar, -78f, -34f, deckY, 62f, 6.8f, 0.16f, DefaultEmissiveClamp);
                SpawnCleared(host, engineAltar, 78f, 34f, deckY, -118f, 6.8f, 0.16f, DefaultEmissiveClamp);
            }

            if (hasSolarPillar)
                SpawnCleared(host, solarPillar, -96f, 28f, deckY, 102f, 12.6f, 0.20f);
            if (hasAbyssalPillar)
                SpawnCleared(host, abyssalPillar, 96f, -28f, deckY, -78f, 12.6f, 0.20f);

            if (hasPrism)
            {
                float[] angs = { 30f, 150f, 210f, 330f };
                for (int i = 0; i < angs.Length; i++)
                    SpawnEllipseRim(host, prism, 0f, 0f, 98f, 86f, angs[i], deckY, faceCenter: true, 8.2f, 0.25f, DefaultEmissiveClamp);
            }

            if (hasBrazier)
            {
                SpawnCleared(host, brazier, -64f, -34f, deckY, 45f, 3.3f, 0.08f);
                SpawnCleared(host, brazier, 44f, -38f, deckY, -45f, 3.3f, 0.08f);
                SpawnCleared(host, brazier, -44f, 44f, deckY, 135f, 3.3f, 0.08f);
                SpawnCleared(host, brazier, 66f, 34f, deckY, -135f, 3.3f, 0.08f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> penumbraFlora = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                "eg_flower_starlight_lotus");
            ScatterAnnulusCleared(host, penumbraFlora, 0f, 0f, 70f, 106f, 22, 80501, deckY, keepClear, 0.8f, 1.35f, 0.04f);
        }

        /// <summary>
        /// Habitat 5: Petrified Night Groves (240, -250, rx=128, rz=102, Y=1.4m).
        /// Combines eclipse silhouette trees with glacial frost ruins and obsidian basalt crates/craters.
        /// </summary>
        private static void DressNightGroveHabitat(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_05_NightGrove");
            if (host == null) return;

            float cx = EclipsePerpetuoTerrainSculptRules.NightGroveCenterX;
            float cz = EclipsePerpetuoTerrainSculptRules.NightGroveCenterZ;

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_tree_eclipse_silhouette", out PlanetaryDriveAssetSpec eclipseTree))
            {
                float[] angs = { 290f, 335f, 18f, 65f, 118f, 200f };
                for (int i = 0; i < angs.Length; i++)
                    SpawnEllipseRim(host, eclipseTree, cx, cz, 124f, 98f, angs[i], deckY, faceCenter: false, 14.5f + (i % 3) * 1.8f, 0.28f);

                SpawnCleared(host, eclipseTree, cx + 148f, cz - 72f, groundY, 35f, 17.0f, 0.55f);
                SpawnCleared(host, eclipseTree, cx + 156f, cz + 28f, groundY, 120f, 15.8f, 0.50f);
                SpawnCleared(host, eclipseTree, cx + 62f, cz - 132f, groundY, 215f, 16.4f, 0.55f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_frozen_temple_ruin", out PlanetaryDriveAssetSpec frozenRuin))
            {
                SpawnCleared(host, frozenRuin, cx + 98f, cz - 52f, deckY, -120f, 10.5f, 0.26f);
                SpawnCleared(host, frozenRuin, cx + 22f, cz - 92f, groundY, 15f, 11.8f, 0.85f);
            }

            SpawnCleared(host, s_brokenSarcophagusSpec, cx + 114f, cz - 42f, deckY, -108f, 2.1f, 0.14f, DefaultEmissiveClamp);
            SpawnCleared(host, s_brokenSarcophagusSpec, cx + 82f, cz - 66f, deckY, 18f, 1.9f, 0.14f, DefaultEmissiveClamp);
            SpawnCleared(host, s_brokenSarcophagusSpec, cx + 38f, cz - 104f, groundY, 128f, 2.2f, 0.24f, DefaultEmissiveClamp);

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_aurora_obelisk_beacon", out PlanetaryDriveAssetSpec auroraBeacon))
            {
                SpawnCleared(host, auroraBeacon, cx + 112f, cz + 38f, deckY, -60f, 11.2f, 0.24f, DefaultEmissiveClamp);
                SpawnCleared(host, auroraBeacon, cx - 84f, cz - 76f, deckY, 130f, 10.6f, 0.24f, DefaultEmissiveClamp);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_crystal_spire_cluster", out PlanetaryDriveAssetSpec iceSpire))
            {
                SpawnCleared(host, iceSpire, cx + 144f, cz - 24f, groundY, 40f, 9.8f, 0.55f, DefaultEmissiveClamp);
                SpawnCleared(host, iceSpire, cx + 88f, cz + 98f, groundY, -80f, 9.0f, 0.50f, DefaultEmissiveClamp);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_demon_altar", out PlanetaryDriveAssetSpec demonAltar))
                SpawnCleared(host, demonAltar, cx + 92f, cz + 26f, deckY, -90f, 4.4f, 0.14f, DefaultEmissiveClamp);

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_crater_floor_4m", out PlanetaryDriveAssetSpec craterFloor))
            {
                SpawnCleared(host, craterFloor, 378f, -158f, groundY, 18f, 2.2f, 0.18f);
                SpawnCleared(host, craterFloor, 214f, -382f, groundY, 142f, 2.0f, 0.16f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_shard_cluster_hero", out PlanetaryDriveAssetSpec obsShard))
            {
                SpawnCleared(host, obsShard, cx + 132f, cz - 108f, groundY, 22f, 10.8f, 0.70f, DefaultEmissiveClamp);
                SpawnCleared(host, obsShard, cx + 158f, cz + 78f, groundY, -68f, 9.8f, 0.65f, DefaultEmissiveClamp);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> groveFlora = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                "eg_flower_starlight_lotus",
                "ice_crystal_spire_cluster");
            ScatterAnnulusCleared(host, groveFlora, cx, cz, 86f, 134f, 24, 80601, deckY, keepClear, 0.65f, 1.15f, 0.12f);
        }

        /// <summary>
        /// Habitat 6: Frozen Obsidian Catacombs (335, 25, rx=114, rz=140, Y=2.6m).
        /// Hex basalt throne, obsidian monolith gates, glacial cavern arches, shards &amp; abyssal wing pillars.
        /// </summary>
        private static void DressObsidianCatacombsHabitat(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_06_ObsidianCatacombs");
            if (host == null) return;

            float cx = EclipsePerpetuoTerrainSculptRules.ObsidianCatacombsCenterX;
            float cz = EclipsePerpetuoTerrainSculptRules.ObsidianCatacombsCenterZ;

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_hex_basalt_throne", out PlanetaryDriveAssetSpec throne))
            {
                SpawnCleared(host, throne, cx + 92f, cz + 26f, deckY, -90f, 8.6f, 0.24f);
                SpawnCleared(host, throne, cx + 76f, cz - 92f, deckY, -125f, 7.6f, 0.22f);
            }

            SpawnCleared(host, s_brokenSarcophagusSpec, cx + 80f, cz + 48f, deckY, -102f, 2.2f, 0.14f, DefaultEmissiveClamp);
            SpawnCleared(host, s_brokenSarcophagusSpec, cx + 68f, cz - 74f, deckY, -138f, 2.1f, 0.14f, DefaultEmissiveClamp);

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_monolith_gate", out PlanetaryDriveAssetSpec monoGate))
            {
                SpawnCleared(host, monoGate, cx + 88f, cz - 38f, deckY, -90f, 12.6f, 0.28f);
                SpawnCleared(host, monoGate, cx + 44f, cz + 122f, deckY, -24f, 12.0f, 0.28f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_glacier_arch_cavern", out PlanetaryDriveAssetSpec glacierArch))
            {
                SpawnCleared(host, glacierArch, cx + 118f, cz + 88f, groundY, -135f, 15.8f, 1.4f);
                SpawnCleared(host, glacierArch, 198f, 154f, groundY, -35f, 14.5f, 1.2f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_shard_cluster_hero", out PlanetaryDriveAssetSpec shardHero))
            {
                SpawnCleared(host, shardHero, cx + 104f, cz - 118f, groundY, 20f, 11.4f, 0.72f, DefaultEmissiveClamp);
                SpawnCleared(host, shardHero, cx + 118f, cz - 4f, groundY, -62f, 12.2f, 0.76f, DefaultEmissiveClamp);
                SpawnCleared(host, shardHero, cx + 102f, cz + 128f, groundY, -110f, 10.6f, 0.68f, DefaultEmissiveClamp);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_crater_floor_4m", out PlanetaryDriveAssetSpec craterFloor))
            {
                SpawnCleared(host, craterFloor, 422f, -110f, groundY, 45f, 2.2f, 0.16f);
                SpawnCleared(host, craterFloor, 436f, 178f, groundY, -30f, 2.4f, 0.18f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_aurora_obelisk_beacon", out PlanetaryDriveAssetSpec auroraBeacon))
            {
                SpawnCleared(host, auroraBeacon, cx - 76f, cz - 96f, deckY, 65f, 11.0f, 0.22f, DefaultEmissiveClamp);
                SpawnCleared(host, auroraBeacon, cx - 64f, cz + 94f, deckY, 125f, 11.0f, 0.22f, DefaultEmissiveClamp);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_abyssal_wing_pillar", out PlanetaryDriveAssetSpec abyssalPillar))
            {
                float[] angs = { 22f, 85f, 122f, 292f, 338f };
                for (int i = 0; i < angs.Length; i++)
                    SpawnEllipseRim(host, abyssalPillar, cx, cz, 106f, 132f, angs[i], deckY, faceCenter: true, 13.0f + (i % 2) * 1.4f, 0.22f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_demon_altar", out PlanetaryDriveAssetSpec demonAltar))
                SpawnCleared(host, demonAltar, cx + 62f, cz - 62f, deckY, -108f, 4.6f, 0.14f, DefaultEmissiveClamp);

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_frozen_temple_ruin", out PlanetaryDriveAssetSpec frozenRuin))
                SpawnCleared(host, frozenRuin, cx + 128f, cz + 42f, groundY, -90f, 11.6f, 0.90f);

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_nebula_waterfall_a", out PlanetaryDriveAssetSpec waterfall))
            {
                Func<float, float, float> catacombShelfY = (_, _) => 2.6f;
                SpawnStonePlinth(host, "Plinth_CatacombsWaterfall_1", 198f, -46f, 2.6f, -16f, 5.2f, solarAccent: false);
                SpawnCleared(host, waterfall, 198f, -46f, catacombShelfY, 90f, 19.5f, 0.6f);
                SpawnStonePlinth(host, "Plinth_CatacombsWaterfall_2", 222f, 82f, 2.6f, -16f, 5.2f, solarAccent: false);
                SpawnCleared(host, waterfall, 222f, 82f, catacombShelfY, 90f, 18.0f, 0.6f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> obsScatter = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                "ice_crystal_spire_cluster",
                "sec_obs_shard_cluster_hero");
            ScatterAnnulusCleared(host, obsScatter, cx, cz, 94f, 148f, 22, 80701, groundY, keepClear, 0.65f, 1.15f, 0.45f);
            ScatterAnnulusCleared(host, s_sarcophagusPool, cx, cz, 94f, 148f, 10, 80711, groundY, keepClear, 0.90f, 1.35f, 0.25f);
        }

        /// <summary>
        /// North Antechamber (0, 245) &amp; Obsidian Gate flanks (0, 280) - keeps central viaduct 100% open.
        /// </summary>
        private static void DressObsidianGateAndAntechamber(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Gate_ObsidianNorth");
            if (host == null) return;

            Func<float, float, float> gatePlinthY = (_, _) => 4.4f;

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_monolith_gate", out PlanetaryDriveAssetSpec monoGate))
            {
                SpawnStonePlinth(host, "Plinth_ObsidianMonolithGate_L", -44f, 282f, 4.4f, -18f, 5.4f, solarAccent: true);
                SpawnCleared(host, monoGate, -44f, 282f, gatePlinthY, 18f, 14.5f, 0.16f);
                SpawnStonePlinth(host, "Plinth_ObsidianMonolithGate_R", 44f, 282f, 4.4f, -18f, 5.4f, solarAccent: false);
                SpawnCleared(host, monoGate, 44f, 282f, gatePlinthY, -18f, 14.5f, 0.16f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_custom_penumbra_ridge_obelisk", out PlanetaryDriveAssetSpec ridgeObelisk))
            {
                SpawnStonePlinth(host, "Plinth_GateRidgeObelisk_L", -90f, 282f, 4.4f, -18f, 4.4f, solarAccent: true);
                SpawnCleared(host, ridgeObelisk, -90f, 282f, gatePlinthY, 24f, 13.8f, 0.18f, DefaultEmissiveClamp);
                SpawnStonePlinth(host, "Plinth_GateRidgeObelisk_R", 90f, 282f, 4.4f, -18f, 4.4f, solarAccent: false);
                SpawnCleared(host, ridgeObelisk, 90f, 282f, gatePlinthY, -24f, 13.8f, 0.18f, DefaultEmissiveClamp);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_penumbra_engine_altar", out PlanetaryDriveAssetSpec engineAltar))
                SpawnCleared(host, engineAltar, -56f, 218f, deckY, 90f, 6.2f, 0.14f, DefaultEmissiveClamp);

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_sanctuary_stone_braziers", out PlanetaryDriveAssetSpec brazier))
            {
                SpawnCleared(host, brazier, -28f, 276f, deckY, 0f, 3.6f, 0.08f);
                SpawnCleared(host, brazier, 28f, 276f, deckY, 0f, 3.6f, 0.08f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> gatePrisms = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                "eg_crystal_anu_prism",
                "ice_aurora_obelisk_beacon");
            ScatterAnnulusCleared(host, gatePrisms, 0f, 245f, 68f, 108f, 10, 80801, groundY, keepClear, 0.72f, 1.05f, 0.35f);
        }

        /// <summary>
        /// Habitat 7: North Cathedral Arena perimeter strictly OUTSIDE R = 58m (keep-clear >= 61m).
        /// </summary>
        private static void DressNorthCathedralArenaPerimeter(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_07_CathedralArenaPerimeter");
            if (host == null) return;

            float ax = EclipsePerpetuoWorldData.ArenaCenterX;
            float az = EclipsePerpetuoWorldData.ArenaCenterZ;

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_solar_wing_pillar", out PlanetaryDriveAssetSpec solarPillar))
            {
                float[] westAngs = { 130f, 165f, 200f, 232f };
                for (int i = 0; i < westAngs.Length; i++)
                    SpawnPolar(host, solarPillar, ax, az, 98f, westAngs[i], groundY, faceCenter: true, 19.5f + (i % 2) * 2.5f, 1.6f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_abyssal_wing_pillar", out PlanetaryDriveAssetSpec abyssalPillar))
            {
                float[] eastAngs = { -50f, -15f, 20f, 50f };
                for (int i = 0; i < eastAngs.Length; i++)
                    SpawnPolar(host, abyssalPillar, ax, az, 98f, eastAngs[i], groundY, faceCenter: true, 19.5f + (i % 2) * 2.5f, 1.6f);
            }

            float[] sarcAngs = { -42f, -18f, 12f, 38f };
            float[] sarcRads = { 104f, 108f, 108f, 102f };
            for (int i = 0; i < sarcAngs.Length; i++)
                SpawnPolar(host, s_brokenSarcophagusSpec, ax, az, sarcRads[i], sarcAngs[i], groundY, faceCenter: true, 2.35f + (i % 2) * 0.30f, 0.25f, emissiveClamp: DefaultEmissiveClamp);

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_sanctuary_stone_braziers", out PlanetaryDriveAssetSpec brazier))
            {
                Func<float, float, float> arenaPlinthY = (_, _) => 5.0f;
                float[] ringAngs = { 35f, 145f, 215f, 325f };
                for (int i = 0; i < ringAngs.Length; i++)
                {
                    float rad = ringAngs[i] * Mathf.Deg2Rad;
                    float px = ax + Mathf.Cos(rad) * 64f;
                    float pz = az + Mathf.Sin(rad) * 64f;
                    bool solarSide = px < 0f;
                    SpawnStonePlinth(host, $"Plinth_CathedralBrazier_{i + 1:00}", px, pz, 5.0f, -18f, 2.6f, solarSide);
                    SpawnPolar(host, brazier, ax, az, 64f, ringAngs[i], arenaPlinthY, faceCenter: true, 4.8f, 0.10f);
                }
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_nebula_waterfall_a", out PlanetaryDriveAssetSpec waterfall))
            {
                SpawnPolar(host, waterfall, ax, az, 102f, 150f, groundY, faceCenter: true, 24.0f, 2.5f);
                SpawnPolar(host, waterfall, ax, az, 102f, 30f, groundY, faceCenter: true, 24.0f, 2.5f);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_crystal_spire_cluster", out PlanetaryDriveAssetSpec iceSpire))
            {
                SpawnPolar(host, iceSpire, ax, az, 112f, -32f, groundY, faceCenter: true, 13.0f, 0.85f, emissiveClamp: DefaultEmissiveClamp);
                SpawnPolar(host, iceSpire, ax, az, 112f, 60f, groundY, faceCenter: true, 12.2f, 0.80f, emissiveClamp: DefaultEmissiveClamp);
            }

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_hex_basalt_throne", out PlanetaryDriveAssetSpec throne))
                SpawnPolar(host, throne, ax, az, 106f, 0f, groundY, faceCenter: true, 11.2f, 0.90f);

            if (EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_custom_solar_garden_colonnade", out PlanetaryDriveAssetSpec colonnade))
                SpawnPolar(host, colonnade, ax, az, 106f, 180f, groundY, faceCenter: true, 13.8f, 1.00f);

            IReadOnlyList<PlanetaryDriveAssetSpec> arenaRing = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                "eg_rock_celestial_monolith",
                "eg_crystal_anu_prism",
                "sec_obs_shard_cluster_hero");
            ScatterAnnulusCleared(host, arenaRing, ax, az, 98f, 136f, 18, 80901, groundY, keepClear, 0.85f, 1.35f, 1.1f);
        }

        /// <summary>
        /// Outer 360-degree Yin-Yang Eclipse Horizon Ring (R = 460..980m): inner framing ring,
        /// 4 grand causeway flanks, polarity-split Solar West / Obsidian East ring dressing,
        /// 4 quadrant ruins, S-curve seam continuation, and parted perimeter rim monoliths.
        /// </summary>
        private static void DressOuterEclipseHorizonRing(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Vista_OuterEclipseHorizonRing");
            if (host == null) return;

            bool hasMonolith = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_rock_celestial_monolith", out PlanetaryDriveAssetSpec monolith);
            bool hasSolarPillar = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_solar_wing_pillar", out PlanetaryDriveAssetSpec solarPillar);
            bool hasAbyssalPillar = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_abyssal_wing_pillar", out PlanetaryDriveAssetSpec abyssalPillar);
            bool hasColonnade = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_custom_solar_garden_colonnade", out PlanetaryDriveAssetSpec colonnade);
            bool hasRidgeObelisk = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_custom_penumbra_ridge_obelisk", out PlanetaryDriveAssetSpec ridgeObelisk);
            bool hasBrazier = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_sanctuary_stone_braziers", out PlanetaryDriveAssetSpec brazier);
            bool hasRitualAltar = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_ritual_altar", out PlanetaryDriveAssetSpec ritualAltar);
            bool hasDemonAltar = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("f8_eclipse_demon_altar", out PlanetaryDriveAssetSpec demonAltar);
            bool hasCaveArch = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_cave_sanctuary_arch", out PlanetaryDriveAssetSpec caveArch);
            bool hasWaterfall = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_nebula_waterfall_a", out PlanetaryDriveAssetSpec waterfall);
            bool hasTree = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_tree_eclipse_silhouette", out PlanetaryDriveAssetSpec tree);
            bool hasThrone = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_hex_basalt_throne", out PlanetaryDriveAssetSpec throne);
            bool hasMonoGate = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_monolith_gate", out PlanetaryDriveAssetSpec monoGate);
            bool hasGlacierArch = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_glacier_arch_cavern", out PlanetaryDriveAssetSpec glacierArch);
            bool hasFrozenRuin = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_frozen_temple_ruin", out PlanetaryDriveAssetSpec frozenRuin);
            bool hasAuroraBeacon = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_aurora_obelisk_beacon", out PlanetaryDriveAssetSpec auroraBeacon);
            bool hasCraterFloor = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_crater_floor_4m", out PlanetaryDriveAssetSpec craterFloor);
            bool hasShardHero = EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_shard_cluster_hero", out PlanetaryDriveAssetSpec shardHero);

            // 1. Inner transition framing ring (R = 462..496m, keeping causeways & Citadel clear)
            if (hasMonolith)
            {
                const int innerRingCount = 16;
                for (int i = 0; i < innerRingCount; i++)
                {
                    float angDeg = (360f / innerRingCount) * i + 11f;
                    float rad = 462f + (i % 3) * 14f;
                    SpawnPolar(host, monolith, 0f, 0f, rad, angDeg, groundY, faceCenter: true, 24f + (i % 4) * 5f, 2.2f);
                }
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> innerMix = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                "eg_rock_celestial_monolith",
                "eg_tree_eclipse_silhouette",
                "sec_obs_shard_cluster_hero",
                "ice_crystal_spire_cluster",
                "eg_crystal_anu_prism");
            ScatterAnnulusCleared(host, innerMix, 0f, 0f, 412f, 492f, 44, 81001, groundY, keepClear, 0.88f, 1.45f, 1.1f);

            // 2. 4 Grand Outer Causeway Avenue Flanks (outside +/-46m from centerline)
            float[] stations = { 540f, 680f, 820f, 940f };
            for (int i = 0; i < stations.Length; i++)
            {
                float d = stations[i];
                // South Causeway (x=0, z=-d): Solar West flank / Umbral East flank
                if (hasRidgeObelisk)
                {
                    SpawnCleared(host, ridgeObelisk, -48f, -d, groundY, 90f, 15.5f, 0.8f, DefaultEmissiveClamp);
                    SpawnCleared(host, ridgeObelisk, 48f, -d, groundY, -90f, 15.5f, 0.8f, DefaultEmissiveClamp);
                }
                if (hasBrazier && i % 2 == 0)
                {
                    SpawnCleared(host, brazier, -44f, -d + 16f, groundY, 0f, 3.8f, 0.14f);
                    SpawnCleared(host, brazier, 44f, -d + 16f, groundY, 0f, 3.8f, 0.14f);
                }
                // North Causeway (x=0, z=+d): framing the twin eclipsed suns horizon
                if (hasRidgeObelisk)
                {
                    SpawnCleared(host, ridgeObelisk, -48f, d, groundY, 90f, 16.5f, 0.9f, DefaultEmissiveClamp);
                    SpawnCleared(host, ridgeObelisk, 48f, d, groundY, -90f, 16.5f, 0.9f, DefaultEmissiveClamp);
                }
                if (hasMonoGate && i == 3)
                {
                    SpawnCleared(host, monoGate, -56f, d, groundY, 20f, 18.0f, 0.9f);
                    SpawnCleared(host, monoGate, 56f, d, groundY, -20f, 18.0f, 0.9f);
                }
                // West Solar Causeway (x=-d, z=10)
                if (hasSolarPillar)
                {
                    SpawnCleared(host, solarPillar, -d, -38f, groundY, 0f, 14.5f, 0.6f);
                    SpawnCleared(host, solarPillar, -d, 58f, groundY, 180f, 14.5f, 0.6f);
                }
                if (hasColonnade && i == 1)
                    SpawnCleared(host, colonnade, -d, -52f, groundY, 0f, 12.2f, 0.6f);
                // East Obsidian Causeway (x=+d, z=25)
                if (hasAbyssalPillar)
                {
                    SpawnCleared(host, abyssalPillar, d, -23f, groundY, 0f, 14.8f, 0.6f);
                    SpawnCleared(host, abyssalPillar, d, 73f, groundY, 180f, 14.8f, 0.6f);
                }
                if (hasAuroraBeacon && i % 2 == 1)
                {
                    SpawnCleared(host, auroraBeacon, d, -28f, groundY, 0f, 12.6f, 0.6f, DefaultEmissiveClamp);
                    SpawnCleared(host, auroraBeacon, d, 78f, groundY, 180f, 12.6f, 0.6f, DefaultEmissiveClamp);
                }
            }

            // 3. Outer Yin-Yang Horizon Ring polarity-split scatter (R = 530..890m)
            IReadOnlyList<PlanetaryDriveAssetSpec> outerSolarMix = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                "f8_eclipse_solar_wing_pillar",
                "f8_custom_solar_garden_colonnade",
                "eg_crystal_anu_prism",
                "eg_tree_eclipse_silhouette",
                "eg_flower_starlight_lotus",
                "eg_rock_celestial_monolith");
            IReadOnlyList<PlanetaryDriveAssetSpec> outerObsidianMix = EclipsePerpetuoPhase8DriveAssetCatalog.GetMany(
                "f8_eclipse_abyssal_wing_pillar",
                "sec_obs_shard_cluster_hero",
                "ice_crystal_spire_cluster",
                "ice_frozen_temple_ruin",
                "ice_aurora_obelisk_beacon",
                "eg_tree_eclipse_silhouette");

            ScatterPolarityAnnulus(host, outerSolarMix, outerObsidianMix, 530f, 890f, 128, 81109, groundY, keepClear);

            // 4. S-curve Penumbra Seam outer continuation obelisks (outside causeways)
            if (hasRidgeObelisk)
            {
                float[] outerSeamZ = { -860f, -720f, -580f, 590f, 730f, 870f };
                for (int i = 0; i < outerSeamZ.Length; i++)
                {
                    float z = outerSeamZ[i];
                    float rx = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z);
                    SpawnCleared(host, ridgeObelisk, rx - 82f, z, groundY, 90f, 17.0f + (i % 2) * 2.5f, 1.1f, DefaultEmissiveClamp);
                    SpawnCleared(host, ridgeObelisk, rx + 82f, z, groundY, -90f, 17.0f + ((i + 1) % 2) * 2.5f, 1.1f, DefaultEmissiveClamp);
                }
            }

            // 5. Four Outer Quadrant Landmark Ruins (SW Solar Sanctum, NW Dawn Overlook, SE Frost Necropolis, NE Obsidian Citadel)
            if (hasColonnade) SpawnCleared(host, colonnade, -510f, -490f, groundY, 45f, 13.5f, 0.7f);
            if (hasCaveArch) SpawnCleared(host, caveArch, -545f, -525f, groundY, 45f, 19.5f, 1.6f);
            if (hasRitualAltar) SpawnCleared(host, ritualAltar, -492f, -472f, groundY, 45f, 5.2f, 0.25f);
            if (hasBrazier)
            {
                SpawnCleared(host, brazier, -502f, -456f, groundY, 0f, 3.8f, 0.14f);
                SpawnCleared(host, brazier, -476f, -486f, groundY, 0f, 3.8f, 0.14f);
            }

            if (hasSolarPillar)
            {
                SpawnCleared(host, solarPillar, -552f, 472f, groundY, 135f, 16.5f, 0.8f);
                SpawnCleared(host, solarPillar, -492f, 536f, groundY, 135f, 16.5f, 0.8f);
            }
            if (hasWaterfall) SpawnCleared(host, waterfall, -548f, 528f, groundY, 135f, 22.0f, 2.0f);
            if (hasTree) SpawnCleared(host, tree, -488f, 476f, groundY, 120f, 17.5f, 0.6f);

            if (hasThrone) SpawnCleared(host, throne, 520f, -490f, groundY, -135f, 10.6f, 0.7f);
            if (hasFrozenRuin) SpawnCleared(host, frozenRuin, 558f, -528f, groundY, -135f, 14.2f, 1.1f);
            if (hasCraterFloor) SpawnCleared(host, craterFloor, 512f, -468f, groundY, 30f, 2.6f, 0.2f);
            if (hasDemonAltar) SpawnCleared(host, demonAltar, 492f, -508f, groundY, -135f, 5.2f, 0.25f, DefaultEmissiveClamp);
            SpawnCleared(host, s_brokenSarcophagusSpec, 504f, -494f, groundY, -110f, 2.6f, 0.28f, DefaultEmissiveClamp);
            SpawnCleared(host, s_brokenSarcophagusSpec, 536f, -514f, groundY, -148f, 2.8f, 0.30f, DefaultEmissiveClamp);
            SpawnCleared(host, s_brokenSarcophagusSpec, 534f, -476f, groundY, 40f, 2.5f, 0.28f, DefaultEmissiveClamp);

            if (hasMonoGate) SpawnCleared(host, monoGate, 520f, 510f, groundY, -135f, 16.5f, 0.9f);
            if (hasGlacierArch) SpawnCleared(host, glacierArch, 556f, 546f, groundY, -135f, 18.8f, 1.5f);
            if (hasShardHero) SpawnCleared(host, shardHero, 488f, 532f, groundY, -110f, 13.5f, 0.9f, DefaultEmissiveClamp);
            if (hasAuroraBeacon) SpawnCleared(host, auroraBeacon, 542f, 482f, groundY, -135f, 13.0f, 0.7f, DefaultEmissiveClamp);

            // 6. Outer Perimeter Basalt & Solar Rim (R = 928..976m, parted around N/S/E/W causeway windows)
            if (hasMonolith)
            {
                const int rimCount = 24;
                for (int i = 0; i < rimCount; i++)
                {
                    float angDeg = (360f / rimCount) * i + 7.5f;
                    float mod90 = Mathf.Abs(((angDeg + 45f) % 90f) - 45f);
                    if (mod90 < 11f) continue; // Keep N/S/E/W causeway horizon windows wide open
                    float rad = 928f + (i % 3) * 20f;
                    float radA = angDeg * Mathf.Deg2Rad;
                    bool solarWest = Mathf.Cos(radA) < 0f;
                    PlanetaryDriveAssetSpec rimSpec = solarWest
                        ? (hasCaveArch && i % 3 == 0 ? caveArch : monolith)
                        : (hasGlacierArch && i % 3 == 0 ? glacierArch : monolith);
                    SpawnPolar(host, rimSpec, 0f, 0f, rad, angDeg, groundY, faceCenter: true, 34f + (i % 4) * 6f, 3.2f);
                }
            }
        }

        private static void ScatterPolarityAnnulus(
            Transform parent,
            IReadOnlyList<PlanetaryDriveAssetSpec> solarSpecs,
            IReadOnlyList<PlanetaryDriveAssetSpec> obsidianSpecs,
            float minR,
            float maxR,
            int targetCount,
            int seed,
            Func<float, float, float> sampleY,
            Func<float, float, bool> keepClear)
        {
            if (parent == null || targetCount <= 0) return;
            var rng = new System.Random(seed);
            float minSq = minR * minR;
            float maxSq = maxR * maxR;
            int placed = 0;
            int maxAttempts = targetCount * 6;
            for (int a = 0; a < maxAttempts && placed < targetCount; a++)
            {
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float r = Mathf.Sqrt(minSq + (float)rng.NextDouble() * (maxSq - minSq));
                float px = Mathf.Cos(ang) * r;
                float pz = Mathf.Sin(ang) * r;
                if (keepClear != null && keepClear(px, pz)) continue;

                float ridgeX = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(pz);
                IReadOnlyList<PlanetaryDriveAssetSpec> pool = px < ridgeX ? solarSpecs : obsidianSpecs;
                if (pool == null || pool.Count == 0) continue;

                PlanetaryDriveAssetSpec spec = pool[rng.Next(pool.Count)];
                float h = 6.5f + (float)rng.NextDouble() * 11.5f;
                float yaw = (float)(rng.NextDouble() * 360.0);
                SpawnCleared(parent, spec, px, pz, sampleY, yaw, h, 0.75f, DefaultEmissiveClamp);
                placed++;
            }
        }

        // =====================================================================
        // Helpers & Keep-Clear Guards
        // =====================================================================

        private static Transform EnsureSubGroup(Transform parent, string name)
        {
            return PlanetaryDriveKitDresserBase.EnsureChildRoot(parent, name, out _);
        }

        private static Material s_plinthBasaltMat;
        private static Material s_plinthGoldTrimMat;
        private static Material s_plinthVioletTrimMat;

        private static Material GetPlinthMaterial(ref Material cache, string name, Color albedo, float metallic, float smoothness, Color? emission, string texPath)
        {
            if (cache != null) return cache;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit")
                     ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                     ?? Shader.Find("Standard");
            var mat = sh != null ? new Material(sh) : new Material(Shader.Find("Sprites/Default"));
            mat.name = name;
            mat.hideFlags = HideFlags.DontSave;
            if (!string.IsNullOrEmpty(texPath))
            {
                Texture2D tex = Resources.Load<Texture2D>(texPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            cache = mat;
            return mat;
        }

        private static void SpawnStonePlinth(
            Transform parent,
            string name,
            float x,
            float z,
            float topY,
            float bottomY,
            float radius,
            bool solarAccent)
        {
            if (parent == null || topY <= bottomY + 0.1f) return;

            var bodyMat = GetPlinthMaterial(
                ref s_plinthBasaltMat,
                "MAT_EclipseDresser_PlinthBasalt",
                new Color(0.16f, 0.14f, 0.22f, 1f),
                0.28f,
                0.42f,
                null,
                "Textures/PBR/mat_basalt_ore");
            var trimMat = solarAccent
                ? GetPlinthMaterial(
                    ref s_plinthGoldTrimMat,
                    "MAT_EclipseDresser_PlinthGold",
                    new Color(0.96f, 0.78f, 0.34f, 1f),
                    0.72f,
                    0.78f,
                    new Color(0.88f, 0.64f, 0.20f) * 0.65f,
                    null)
                : GetPlinthMaterial(
                    ref s_plinthVioletTrimMat,
                    "MAT_EclipseDresser_PlinthViolet",
                    new Color(0.58f, 0.30f, 0.94f, 1f),
                    0.46f,
                    0.78f,
                    new Color(0.56f, 0.26f, 0.96f) * 0.85f,
                    null);

            float height = topY - bottomY;
            float midY = (topY + bottomY) * 0.5f;

            var pier = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pier.name = name;
            var pCol = pier.GetComponent<Collider>();
            if (pCol != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(pCol);
                else UnityEngine.Object.DestroyImmediate(pCol);
            }
            pier.transform.SetParent(parent, false);
            pier.transform.position = new Vector3(x, midY, z);
            pier.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            pier.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = name + "_Cap";
            var cCol = cap.GetComponent<Collider>();
            if (cCol != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(cCol);
                else UnityEngine.Object.DestroyImmediate(cCol);
            }
            cap.transform.SetParent(parent, false);
            cap.transform.position = new Vector3(x, topY - 0.18f, z);
            cap.transform.localScale = new Vector3(radius * 2.18f, 0.20f, radius * 2.18f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
        }

        private static float SampleDeckOrSculptedY(float x, float z)
        {
            float floorY = EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable ? floorY : EclipsePerpetuoTerrainSculptRules.SampleTerrainSculptedY(x, z);
        }

        private static void SpawnCleared(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float x,
            float z,
            Func<float, float, float> sampleY,
            float yawDeg,
            float targetHeight,
            float embed,
            float emissiveClamp = -1f)
        {
            if (IsKeepClear(x, z))
                return;

            PlanetaryDriveKitDresserBase.SpawnFitted(
                parent,
                spec,
                x,
                z,
                sampleY,
                yawDeg,
                targetHeight,
                embed,
                emissiveClamp: emissiveClamp);
        }

        private static void SpawnPolar(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float cx,
            float cz,
            float radius,
            float angleDeg,
            Func<float, float, float> sampleY,
            bool faceCenter,
            float targetHeight,
            float embed,
            float yawOffset = 0f,
            float emissiveClamp = -1f)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float px = cx + Mathf.Cos(rad) * radius;
            float pz = cz + Mathf.Sin(rad) * radius;
            float yaw = faceCenter
                ? Mathf.Atan2(cx - px, cz - pz) * Mathf.Rad2Deg + yawOffset
                : angleDeg + yawOffset;
            SpawnCleared(parent, spec, px, pz, sampleY, yaw, targetHeight, embed, emissiveClamp);
        }

        private static void SpawnEllipseRim(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float cx,
            float cz,
            float rx,
            float rz,
            float angleDeg,
            Func<float, float, float> sampleY,
            bool faceCenter,
            float targetHeight,
            float embed,
            float emissiveClamp = -1f)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float px = cx + Mathf.Cos(rad) * rx;
            float pz = cz + Mathf.Sin(rad) * rz;
            float yaw = faceCenter
                ? Mathf.Atan2(cx - px, cz - pz) * Mathf.Rad2Deg
                : angleDeg;
            SpawnCleared(parent, spec, px, pz, sampleY, yaw, targetHeight, embed, emissiveClamp);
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
            float embed,
            Color? tint = null)
        {
            if (parent == null || specs == null || specs.Count == 0 || count <= 0)
                return;

            PlanetaryDriveKitDresserBase.ScatterRing(
                parent,
                specs,
                cx,
                cz,
                minR,
                maxR,
                count,
                seed,
                sampleY,
                keepClear,
                hMin,
                hMax,
                embed,
                tint: tint);
        }

        private static void EnsureKeepClearCache()
        {
            if (s_keepClearPoints != null)
                return;

            var pts = new List<KeepClearPoint>(160);

            // Spawn, Extraction, Checkpoints, NPCs, Interactables, Gate & Landmarks
            pts.Add(new KeepClearPoint(EclipsePerpetuoWorldData.DefaultSpawnX, EclipsePerpetuoWorldData.DefaultSpawnZ, 18f));
            pts.Add(new KeepClearPoint(EclipsePerpetuoWorldData.ExtractionX, EclipsePerpetuoWorldData.ExtractionZ, 14f));
            pts.Add(new KeepClearPoint(EclipsePerpetuoWorldData.SeleneNpcX, EclipsePerpetuoWorldData.SeleneNpcZ, 12f));
            pts.Add(new KeepClearPoint(EclipsePerpetuoWorldData.NoxianNpcX, EclipsePerpetuoWorldData.NoxianNpcZ, 12f));
            pts.Add(new KeepClearPoint(EclipsePerpetuoWorldData.IrmaOrlaNpcX, EclipsePerpetuoWorldData.IrmaOrlaNpcZ, 14f));
            pts.Add(new KeepClearPoint(EclipsePerpetuoWorldData.ObsidianGateX, EclipsePerpetuoWorldData.ObsidianGateZ, 26f));
            pts.Add(new KeepClearPoint(EclipsePerpetuoWorldData.PolarityAltarX, EclipsePerpetuoWorldData.PolarityAltarZ, 16f));

            // North Landmark Citadel & Pendulum Core
            pts.Add(new KeepClearPoint(0f, 452f, 68f));
            pts.Add(new KeepClearPoint(0f, 418f, 18f));

            // Enigma stations & fountains
            pts.Add(new KeepClearPoint(-348f, 22f, 16f));
            pts.Add(new KeepClearPoint(348f, 12f, 16f));
            pts.Add(new KeepClearPoint(0f, 10f, 18f));
            pts.Add(new KeepClearPoint(-372f, -32f, 14f));

            // 5 Fast-Travel Checkpoints
            for (int i = 0; i < EclipsePerpetuoWorldData.FastTravelCheckpoints.Length; i++)
            {
                var cp = EclipsePerpetuoWorldData.FastTravelCheckpoints[i];
                pts.Add(new KeepClearPoint(cp.x, cp.z, 13f));
            }

            // 6 Lore Shrines
            List<HabitatLoreShrineDef> shrines = EclipsePerpetuoWorldData.GetLoreShrines();
            for (int i = 0; i < shrines.Count; i++)
                pts.Add(new KeepClearPoint(shrines[i].PosX, shrines[i].PosZ, 12f));

            // All world asset slots (interactive, NPC, chests, statues, obelisks, pillars, lamps)
            List<EclipsePerpetuoAssetSlotSpec> slots = EclipsePerpetuoWorldData.GetWorldAssetSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                EclipsePerpetuoAssetSlotSpec s = slots[i];
                float r = s.IsInteractable ? 12f : Mathf.Max(6.5f, Mathf.Max(s.ExpectedSizeX, s.ExpectedSizeZ) * 0.65f);
                pts.Add(new KeepClearPoint(s.PosX, s.PosZ, r));
            }

            // All 26 enemy spawn patrol radii
            List<EclipsePerpetuoEnemySpawnSpec> enemies = EclipsePerpetuoWorldData.GetEnemySpawns();
            for (int i = 0; i < enemies.Count; i++)
            {
                EclipsePerpetuoEnemySpawnSpec e = enemies[i];
                float r = Mathf.Max(10f, e.PatrolRadius + 4.5f);
                pts.Add(new KeepClearPoint(e.PosX, e.PosZ, r));
            }

            s_keepClearPoints = pts.ToArray();
        }

        private static bool IsKeepClear(float x, float z)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                return true;

            // Entire North Cathedral Arena combat interior stays 100% clear
            float adx = x - EclipsePerpetuoWorldData.ArenaCenterX;
            float adz = z - EclipsePerpetuoWorldData.ArenaCenterZ;
            if (adx * adx + adz * adz <= ArenaClearRadius * ArenaClearRadius)
                return true;

            // Keep walkable S-curve Penumbra Ridge centerline clear (flanks outside halfW stay open to framing)
            if (z >= -356f && z <= 238f)
            {
                float ridgeX = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z);
                float clearHalfW = (Mathf.Abs(z) < 120f) ? 38f : 32f;
                if (Mathf.Abs(x - ridgeX) < clearHalfW)
                    return true;
            }

            // Keep all 11 walkable bridge centerlines clear
            for (int i = 0; i < s_bridges.Length; i++)
            {
                if (DistanceToSegmentSq(x, z, s_bridges[i]) <= s_bridges[i].HalfWidth * s_bridges[i].HalfWidth)
                    return true;
            }

            // Keep all hazard polarity discs clear
            if (EclipsePerpetuoWorldData.IsSurfacePolarityHazard(x, z))
                return true;

            // Point-radius clearances (spawn, NPCs, checkpoints, chests, shrines, interactables, enemies)
            EnsureKeepClearCache();
            for (int i = 0; i < s_keepClearPoints.Length; i++)
            {
                float dx = x - s_keepClearPoints[i].X;
                float dz = z - s_keepClearPoints[i].Z;
                if (dx * dx + dz * dz <= s_keepClearPoints[i].RadiusSq)
                    return true;
            }

            return false;
        }

        private static float DistanceToSegmentSq(float px, float pz, BridgeSegment seg)
        {
            float abx = seg.Bx - seg.Ax;
            float abz = seg.Bz - seg.Az;
            float lenSq = abx * abx + abz * abz;
            if (lenSq < 1e-6f)
            {
                float dx0 = px - seg.Ax;
                float dz0 = pz - seg.Az;
                return dx0 * dx0 + dz0 * dz0;
            }

            float t = Mathf.Clamp01(((px - seg.Ax) * abx + (pz - seg.Az) * abz) / lenSq);
            float cx = seg.Ax + abx * t;
            float cz = seg.Az + abz * t;
            float dx = px - cx;
            float dz = pz - cz;
            return dx * dx + dz * dz;
        }
    }
}
