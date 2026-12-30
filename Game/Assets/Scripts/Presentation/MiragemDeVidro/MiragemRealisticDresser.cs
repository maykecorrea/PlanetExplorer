using System;
using System.Collections.Generic;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Presentation.MiragemDeVidro
{
    /// <summary>
    /// Strictly idempotent DriveKit environment dresser for <b>Fase 5 - Miragem de Vidro</b>.
    /// Explicitly populates all 15 assets from <see cref="MiragemPhase5DriveAssetCatalog"/>
    /// across all 7 habitats, the Boss Arena perimeter outside R=56m, and the outer mirror-desert
    /// vista ring while keeping all walkable bridges, 8x8 chessboard tiles, spawn, interactables,
    /// checkpoints, chests, shrines, and enemy patrol radii 100% unobstructed.
    /// </summary>
    public static class MiragemRealisticDresser
    {
        public const string DressedRootName = "Miragem_DriveKit_Dressed";

        private const float DefaultEmissiveClamp = 1.85f;
        private const float ArenaClearRadius = MiragemWorldData.ArenaRadius + 2.5f;
        private const float ChessboardClearHalfExtent = 49.5f;

        private const string Phase11SharedModelsRoot = "Models/EnvironmentKit/Phase11_SharedArenas/";

        private static readonly PlanetaryDriveAssetSpec s_specStoneWellCistern = new PlanetaryDriveAssetSpec(
            "clt_stone_well_cistern",
            Phase11SharedModelsRoot + "clt_stone_well_cistern",
            "clt_stone_well_cistern",
            PlanetaryDriveAssetCategory.PropClutter,
            2.3f,
            isCustomSculpt: false,
            isSmallFlora: false);

        private static readonly PlanetaryDriveAssetSpec s_specGrassTuft = new PlanetaryDriveAssetSpec(
            "env_grass_tuft_a",
            Phase11SharedModelsRoot + "env_grass_tuft_a",
            "env_grass_tuft_a",
            PlanetaryDriveAssetCategory.Flora,
            0.85f,
            isCustomSculpt: false,
            isSmallFlora: true);

        private static readonly Color s_oasisSageGrassTint = new Color(0.84f, 0.92f, 0.78f, 1f);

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

        // Exact mirror of MiragemWorldData.SampleWalkableFloorY bridge segments + clearance padding
        private static readonly BridgeSegment[] s_bridges =
        {
            new BridgeSegment(-264f, -340f, -52f, -340f, 30f),  // SW Pier <-> S Dunes
            new BridgeSegment(-340f, -260f, -330f, -10f, 28f),  // SW Pier <-> W Cloister
            new BridgeSegment(-276f, -276f, -56f, -56f, 22f),   // SW Pier <-> Center Oasis
            new BridgeSegment(42f, -262f, 16f, -72f, 21f),      // S Dunes <-> Center Oasis
            new BridgeSegment(148f, -290f, 294f, -146f, 21f),   // S Dunes <-> E Quartz Needles
            new BridgeSegment(-238f, 56f, -72f, 18f, 21f),      // W Cloister <-> Center Oasis
            new BridgeSegment(-278f, 152f, -146f, 290f, 23f),   // W Cloister <-> N Chessboard
            new BridgeSegment(-16f, 74f, -48f, 252f, 21f),      // Center Oasis <-> N Chessboard
            new BridgeSegment(76f, -14f, 248f, -44f, 21f),      // Center Oasis <-> E Quartz Needles
            new BridgeSegment(52f, 52f, 196f, 196f, 24f),       // Center Oasis <-> NE Antechamber
            new BridgeSegment(44f, 326f, 186f, 240f, 21f),      // N Chessboard <-> NE Antechamber
            new BridgeSegment(316f, 46f, 240f, 186f, 21f),      // E Quartz Needles <-> NE Antechamber
            new BridgeSegment(252f, 252f, 290f, 290f, 24f),     // NE Antechamber <-> Boss Arena
            // 4 broad cardinal desert causeways out to +/-980m (halfW 24m + 4m margin)
            new BridgeSegment(0f, -410f, 0f, -980f, 28f),       // S Causeway
            new BridgeSegment(0f, 415f, 0f, 980f, 28f),         // N Causeway
            new BridgeSegment(-385f, 0f, -980f, 0f, 28f),       // W Causeway
            new BridgeSegment(412f, 0f, 980f, 0f, 28f)          // E Causeway
        };

        private static KeepClearPoint[] s_keepClearPoints;

        public static void EnsureDressed(MiragemBuiltWorld world)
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
            Func<float, float, float> groundY = MiragemTerrainSculptRules.SampleTerrainSculptedY;
            Func<float, float, bool> keepClear = IsKeepClear;

            DressPierHabitat(root, deckY, groundY, keepClear);
            DressDunesHabitat(root, deckY, groundY, keepClear);
            DressOasisHabitat(root, deckY, groundY, keepClear);
            DressCloisterHabitat(root, deckY, groundY, keepClear);
            DressChessboardHabitat(root, deckY, groundY, keepClear);
            DressQuartzNeedlesHabitat(root, deckY, groundY, keepClear);
            DressAntechamberHabitat(root, deckY, groundY, keepClear);
            DressArenaPerimeter(root, groundY, keepClear);
            DressOuterMirrorDesertVistaRing(root, groundY, keepClear);
            DressOuterGlassDuneFrontier(root, groundY, keepClear);
            DressDeadMirrorCorners(root, groundY);

            PlanetaryDriveKitDresserBase.StripColliders(root.gameObject);
        }

        /// <summary>
        /// Habitat 1: Chain Bridge Pier (-340, -340, R = 94m, Y = 0.0m).
        /// </summary>
        private static void DressPierHabitat(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_Pier");
            if (host == null) return;

            float cx = MiragemWorldData.PierCenterX;
            float cz = MiragemWorldData.PierCenterZ;

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_cartographer_table", out PlanetaryDriveAssetSpec tableSpec))
            {
                SpawnCleared(host, tableSpec, cx + 18f, cz - 62f, deckY, -20f, 1.35f, 0.04f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_tree_glass_palm", out PlanetaryDriveAssetSpec glassPalm))
            {
                float[] angles = { 165f, 205f, 240f, 295f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, glassPalm, cx, cz, 82f, angles[i], deckY, faceCenter: true, targetHeight: 9.8f + (i % 2) * 1.4f, embed: 0.14f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_palm_pack", out PlanetaryDriveAssetSpec palmSpec))
            {
                float[] angles = { 150f, 222f, 265f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, palmSpec, cx, cz, 78f, angles[i], deckY, faceCenter: false, targetHeight: 9.2f + (i % 2) * 1.6f, embed: 0.12f, yawOffset: i * 67f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_rock_sandstone_arch", out PlanetaryDriveAssetSpec archSpec))
            {
                SpawnPolar(host, archSpec, cx, cz, 128f, 220f, groundY, faceCenter: true, targetHeight: 20.0f, embed: 1.6f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> pierFlora = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_flower_quartz_sun",
                "mv_grass_crystal_dune");
            ScatterAnnulusCleared(host, pierFlora, cx, cz, 66f, 89f, 22, 50101, deckY, keepClear, 0.75f, 1.25f, 0.05f);
        }

        /// <summary>
        /// Habitat 2: Liquefied Glass Dunes (60, -340, rx = 130m, rz = 92m, Y = 1.2m).
        /// </summary>
        private static void DressDunesHabitat(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_Dunes");
            if (host == null) return;

            float cx = MiragemWorldData.DunesCenterX;
            float cz = MiragemWorldData.DunesCenterZ;

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_custom_liquefied_glass_dune_arch", out PlanetaryDriveAssetSpec duneArch))
            {
                SpawnCleared(host, duneArch, cx + 10f, cz - 108f, groundY, 12f, 13.5f, 1.1f);
                SpawnCleared(host, duneArch, cx + 136f, cz - 52f, groundY, -55f, 12.0f, 1.0f);
                SpawnCleared(host, duneArch, cx - 84f, cz - 98f, groundY, 32f, 11.5f, 1.0f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_quiver_tree", out PlanetaryDriveAssetSpec quiverSpec))
            {
                float[,] coords =
                {
                    { cx - 110f, cz - 78f }, { cx - 42f, cz - 102f },
                    { cx + 76f, cz - 96f },  { cx + 128f, cz - 20f },
                    { cx - 122f, cz + 68f }, { cx + 114f, cz + 72f }
                };
                for (int i = 0; i < coords.GetLength(0); i++)
                    SpawnCleared(host, quiverSpec, coords[i, 0], coords[i, 1], groundY, i * 63f, 7.6f + (i % 3) * 1.1f, 0.25f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_rock_sandstone_arch", out PlanetaryDriveAssetSpec sandArch))
            {
                SpawnCleared(host, sandArch, cx - 10f, cz - 134f, groundY, 8f, 22.0f, 1.8f);
                SpawnCleared(host, sandArch, cx + 162f, cz - 78f, groundY, -48f, 19.5f, 1.6f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_palm_pack", out PlanetaryDriveAssetSpec palmSpec))
            {
                SpawnCleared(host, palmSpec, cx - 64f, cz - 62f, deckY, 35f, 9.5f, 0.14f);
                SpawnCleared(host, palmSpec, cx + 88f, cz - 58f, deckY, 145f, 10.2f, 0.14f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> duneFlora = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_grass_crystal_dune",
                "mv_flower_quartz_sun");
            ScatterAnnulusCleared(host, duneFlora, cx, cz, 78f, 138f, 28, 50201, groundY, keepClear, 0.8f, 1.35f, 0.06f);
        }

        /// <summary>
        /// Habitat 3: Oasis of Calm Mirrors (0, 0, R = 88m, Y = 2.0m).
        /// </summary>
        private static void DressOasisHabitat(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_Oasis");
            if (host == null) return;

            float cx = MiragemWorldData.OasisCenterX;
            float cz = MiragemWorldData.OasisCenterZ;

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_tree_glass_palm", out PlanetaryDriveAssetSpec glassPalm))
            {
                float[] angles = { 24f, 68f, 118f, 152f, 206f, 248f, 298f, 336f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, glassPalm, cx, cz, 73f, angles[i], deckY, faceCenter: true, targetHeight: 10.2f + (i % 3) * 1.3f, embed: 0.14f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_palm_pack", out PlanetaryDriveAssetSpec palmSpec))
            {
                float[] angles = { 10f, 132f, 232f, 318f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, palmSpec, cx, cz, 66f, angles[i], deckY, faceCenter: false, targetHeight: 9.8f + (i % 2) * 1.5f, embed: 0.14f, yawOffset: i * 82f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_mirror_oasis_cascade", out PlanetaryDriveAssetSpec cascadeSpec))
            {
                float[] angles = { 126f, 146f, 306f, 326f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, cascadeSpec, cx, cz, 94f, angles[i], groundY, faceCenter: true, targetHeight: 14.5f, embed: 0.85f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_crystal_turquoise_geode", out PlanetaryDriveAssetSpec geodeSpec))
            {
                float[] angles = { 76f, 166f, 256f, 346f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, geodeSpec, cx, cz, 79f, angles[i], deckY, faceCenter: true, targetHeight: 4.2f, embed: 0.18f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_flower_quartz_sun", out PlanetaryDriveAssetSpec flowerSpec))
            {
                float[] angles = { 32f, 60f, 122f, 148f, 212f, 240f, 302f, 330f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, flowerSpec, cx, cz, 62f, angles[i], deckY, faceCenter: false, targetHeight: 1.5f, embed: 0.04f, yawOffset: i * 45f);
            }

            // Shared stone well cisterns framing the Oasis rim (cleared of bridges, palms, geodes & NPCs)
            float[] oasisWellAngles = { 76f, 198f, 338f };
            float[] oasisWellRadii = { 64f, 64f, 62f };
            for (int i = 0; i < oasisWellAngles.Length; i++)
                SpawnPolar(host, s_specStoneWellCistern, cx, cz, oasisWellRadii[i], oasisWellAngles[i], deckY, faceCenter: true, targetHeight: s_specStoneWellCistern.NominalHeightMeters, embed: 0.06f);

            IReadOnlyList<PlanetaryDriveAssetSpec> oasisFlora = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_flower_quartz_sun",
                "mv_grass_crystal_dune");
            ScatterAnnulusCleared(host, oasisFlora, cx, cz, 56f, 84f, 26, 50301, deckY, keepClear, 0.78f, 1.3f, 0.04f);
            PlanetaryDriveKitDresserBase.ScatterRing(
                host, new[] { s_specGrassTuft }, cx, cz, 56f, 84f, 16, 50302, deckY, keepClear,
                heightScaleMin: 0.78f, heightScaleMax: 1.30f, embedMeters: 0.05f, maxTiltDeg: 5f,
                tint: s_oasisSageGrassTint);
        }

        /// <summary>
        /// Habitat 4: White Cloister of Elien (-330, 80, R = 102m, Y = 1.8m).
        /// </summary>
        private static void DressCloisterHabitat(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_Cloister");
            if (host == null) return;

            float cx = MiragemWorldData.CloisterCenterX;
            float cz = MiragemWorldData.CloisterCenterZ;

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_archive_bookshelf", out PlanetaryDriveAssetSpec shelfSpec))
            {
                SpawnPolar(host, shelfSpec, cx, cz, 72f, 168f, deckY, faceCenter: true, targetHeight: 3.1f, embed: 0.06f);
                SpawnPolar(host, shelfSpec, cx, cz, 72f, 192f, deckY, faceCenter: true, targetHeight: 3.1f, embed: 0.06f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_cartographer_table", out PlanetaryDriveAssetSpec tableSpec))
            {
                SpawnCleared(host, tableSpec, cx - 64f, cz + 38f, deckY, 125f, 1.35f, 0.04f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_tree_glass_palm", out PlanetaryDriveAssetSpec glassPalm))
            {
                float[] angles = { 128f, 162f, 200f, 232f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, glassPalm, cx, cz, 90f, angles[i], deckY, faceCenter: true, targetHeight: 9.6f, embed: 0.14f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_mirror_oasis_cascade", out PlanetaryDriveAssetSpec cascadeSpec))
            {
                SpawnPolar(host, cascadeSpec, cx, cz, 114f, 180f, groundY, faceCenter: true, targetHeight: 15.0f, embed: 0.9f);
            }

            // Shared stone well cisterns flanking the Cloister courtyard rim (R = 68..82m)
            float[] cloisterWellAngles = { 118f, 238f, 304f };
            float[] cloisterWellRadii = { 74f, 74f, 72f };
            for (int i = 0; i < cloisterWellAngles.Length; i++)
                SpawnPolar(host, s_specStoneWellCistern, cx, cz, cloisterWellRadii[i], cloisterWellAngles[i], deckY, faceCenter: true, targetHeight: s_specStoneWellCistern.NominalHeightMeters, embed: 0.06f);

            IReadOnlyList<PlanetaryDriveAssetSpec> cloisterFlora = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_flower_quartz_sun",
                "mv_grass_crystal_dune");
            ScatterAnnulusCleared(host, cloisterFlora, cx, cz, 68f, 98f, 24, 50401, deckY, keepClear, 0.75f, 1.25f, 0.04f);
            PlanetaryDriveKitDresserBase.ScatterRing(
                host, new[] { s_specGrassTuft }, cx, cz, 68f, 98f, 16, 50402, deckY, keepClear,
                heightScaleMin: 0.75f, heightScaleMax: 1.25f, embedMeters: 0.05f, maxTiltDeg: 5f,
                tint: s_oasisSageGrassTint);
        }

        /// <summary>
        /// Habitat 5: Monumental Oracle Chessboard (-60, 340, rx = 122m, rz = 98m, Y = 2.6m).
        /// Strictly keeps the entire 8x8 black-and-gold tile board clear.
        /// </summary>
        private static void DressChessboardHabitat(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_Chessboard");
            if (host == null) return;

            float cx = MiragemWorldData.ChessboardCenterX;
            float cz = MiragemWorldData.ChessboardCenterZ;

            // Oracle dais perched behind the north gallery edge, clear of 8x8 tiles
            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_boss_oracle_chess_dais", out PlanetaryDriveAssetSpec daisSpec))
            {
                SpawnCleared(host, daisSpec, cx, cz + 72f, deckY, 180f, 5.2f, 0.15f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_iridescent_crystal", out PlanetaryDriveAssetSpec iriSpec))
            {
                float[,] coords =
                {
                    { cx - 96f, cz - 54f }, { cx + 96f, cz - 54f },
                    { cx - 102f, cz + 42f }, { cx + 102f, cz + 42f }
                };
                for (int i = 0; i < coords.GetLength(0); i++)
                    SpawnCleared(host, iriSpec, coords[i, 0], coords[i, 1], deckY, i * 87f, 6.2f + (i % 2) * 1.4f, 0.22f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_custom_liquefied_glass_dune_arch", out PlanetaryDriveAssetSpec duneArch))
            {
                SpawnCleared(host, duneArch, cx - 134f, cz + 76f, groundY, 40f, 12.5f, 1.0f);
                SpawnCleared(host, duneArch, cx + 122f, cz + 76f, groundY, -40f, 12.5f, 1.0f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> boardFlora = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_crystal_turquoise_geode",
                "mv_grass_crystal_dune");
            ScatterAnnulusCleared(host, boardFlora, cx, cz, 78f, 124f, 20, 50501, groundY, keepClear, 0.78f, 1.25f, 0.12f);
        }

        /// <summary>
        /// Habitat 6: Whispering Quartz Needles (340, -60, rx = 102m, rz = 118m, Y = 2.8m).
        /// </summary>
        private static void DressQuartzNeedlesHabitat(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_QuartzNeedles");
            if (host == null) return;

            float cx = MiragemWorldData.QuartzNeedlesCenterX;
            float cz = MiragemWorldData.QuartzNeedlesCenterZ;

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_custom_whispering_quartz_cluster", out PlanetaryDriveAssetSpec quartzHero))
            {
                SpawnCleared(host, quartzHero, cx + 76f, cz - 78f, deckY, -45f, 8.2f, 0.28f);
                SpawnCleared(host, quartzHero, cx + 82f, cz + 56f, deckY, -135f, 7.6f, 0.28f);
                SpawnCleared(host, quartzHero, cx - 42f, cz - 96f, deckY, 20f, 7.4f, 0.28f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_crystal_turquoise_geode", out PlanetaryDriveAssetSpec geodeSpec))
            {
                float[,] coords =
                {
                    { cx + 74f, cz - 14f }, { cx + 56f, cz + 88f },
                    { cx - 68f, cz - 76f }, { cx + 108f, cz - 132f },
                    { cx + 116f, cz + 18f }
                };
                for (int i = 0; i < coords.GetLength(0); i++)
                {
                    Func<float, float, float> yFn = i < 3 ? deckY : groundY;
                    SpawnCleared(host, geodeSpec, coords[i, 0], coords[i, 1], yFn, i * 71f, 4.8f + (i % 2) * 1.4f, 0.20f);
                }
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_iridescent_crystal", out PlanetaryDriveAssetSpec iriSpec))
            {
                float[,] coords =
                {
                    { cx + 84f, cz - 46f }, { cx + 72f, cz + 30f },
                    { cx - 56f, cz + 86f }, { cx + 124f, cz - 98f },
                    { cx + 126f, cz + 68f }
                };
                for (int i = 0; i < coords.GetLength(0); i++)
                {
                    Func<float, float, float> yFn = i < 3 ? deckY : groundY;
                    SpawnCleared(host, iriSpec, coords[i, 0], coords[i, 1], yFn, i * 53f, 6.4f + (i % 3) * 1.2f, 0.22f);
                }
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_quiver_tree", out PlanetaryDriveAssetSpec quiverSpec))
            {
                SpawnCleared(host, quiverSpec, cx + 118f, cz - 156f, groundY, 15f, 8.2f, 0.25f);
                SpawnCleared(host, quiverSpec, cx + 132f, cz - 36f, groundY, -85f, 7.4f, 0.25f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> quartzFlora = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_grass_crystal_dune",
                "mv_flower_quartz_sun");
            ScatterAnnulusCleared(host, quartzFlora, cx, cz, 86f, 134f, 22, 50601, groundY, keepClear, 0.8f, 1.3f, 0.06f);
        }

        /// <summary>
        /// Habitat 7: Crypt Antechamber (224, 224, R = 50m, Y = 4.0m).
        /// </summary>
        private static void DressAntechamberHabitat(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_Antechamber");
            if (host == null) return;

            float cx = MiragemWorldData.AntechamberCenterX;
            float cz = MiragemWorldData.AntechamberCenterZ;

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_boss_blindspot_mirror_arch", out PlanetaryDriveAssetSpec mirrorArch))
            {
                // Flanking monumental mirror arches framing the final walk toward the Blind-Spot Seal
                SpawnCleared(host, mirrorArch, cx - 34f, cz + 28f, deckY, 135f, 11.5f, 0.22f);
                SpawnCleared(host, mirrorArch, cx + 28f, cz - 34f, deckY, -45f, 11.5f, 0.22f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_custom_whispering_quartz_cluster", out PlanetaryDriveAssetSpec quartzHero))
            {
                SpawnCleared(host, quartzHero, cx - 40f, cz - 6f, deckY, 90f, 6.8f, 0.20f);
                SpawnCleared(host, quartzHero, cx - 6f, cz - 40f, deckY, 0f, 6.8f, 0.20f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_iridescent_crystal", out PlanetaryDriveAssetSpec iriSpec))
            {
                SpawnCleared(host, iriSpec, cx - 68f, cz - 14f, groundY, 20f, 8.2f, 0.4f);
                SpawnCleared(host, iriSpec, cx - 14f, cz - 68f, groundY, 70f, 8.2f, 0.4f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> anteFlora = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_crystal_turquoise_geode",
                "mv_flower_quartz_sun");
            ScatterAnnulusCleared(host, anteFlora, cx, cz, 32f, 48f, 12, 50701, deckY, keepClear, 0.72f, 1.15f, 0.08f);
        }

        /// <summary>
        /// Boss Arena perimeter framing strictly OUTSIDE R = 56m (SW approach bridge kept 100% clear).
        /// </summary>
        private static void DressArenaPerimeter(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_ArenaPerimeter");
            if (host == null) return;

            float cx = MiragemWorldData.ArenaCenterX;
            float cz = MiragemWorldData.ArenaCenterZ;

            const float arenaDeckY = 4.0f;
            Func<float, float, float> arenaDeckYFn = (_, _) => arenaDeckY;

            // Towering mirror arches elevated on marble/gold moat plinths up to deckY (clear of SW bridge & Glass Niches)
            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_boss_blindspot_mirror_arch", out PlanetaryDriveAssetSpec mirrorArch))
            {
                float[] archAngles = { 108f, 342f };
                for (int i = 0; i < archAngles.Length; i++)
                {
                    float rad = archAngles[i] * Mathf.Deg2Rad;
                    float ax = cx + Mathf.Cos(rad) * 64f;
                    float az = cz + Mathf.Sin(rad) * 64f;
                    if (IsHardBlocked(ax, az))
                        continue;

                    CreateArenaMoatPlinth(host, $"Arena_MirrorArch_Plinth_{i + 1:00}", ax, az, groundY(ax, az), arenaDeckY, 6.4f);
                    SpawnPolar(host, mirrorArch, cx, cz, 64f, archAngles[i], arenaDeckYFn, faceCenter: true, targetHeight: 22.0f, embed: 0.25f);
                }
            }

            // Grand Oracle Chess Dais moved out of Cathedral footprint (396,396) to clear North flanking axis (r=74 @ 90 deg = 320,394)
            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_boss_oracle_chess_dais", out PlanetaryDriveAssetSpec daisSpec))
            {
                const float daisRadius = 74f;
                const float daisAngleDeg = 90f;
                float daisRad = daisAngleDeg * Mathf.Deg2Rad;
                float dx = cx + Mathf.Cos(daisRad) * daisRadius;
                float dz = cz + Mathf.Sin(daisRad) * daisRadius;
                if (!IsHardBlocked(dx, dz))
                {
                    CreateArenaMoatPlinth(host, "Arena_OracleChessDais_Plinth", dx, dz, groundY(dx, dz), arenaDeckY, 9.2f);
                    SpawnPolar(host, daisSpec, cx, cz, daisRadius, daisAngleDeg, arenaDeckYFn, faceCenter: true, targetHeight: 11.5f, embed: 0.22f);
                }
            }

            // Whispering Quartz clusters & iridescent crystals framing the outer solid bank (R = 96..118m)
            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_custom_whispering_quartz_cluster", out PlanetaryDriveAssetSpec quartzHero))
            {
                float[] angles = { 15f, 75f, 132f, 168f, 282f, 318f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, quartzHero, cx, cz, 102f, angles[i], groundY, faceCenter: true, targetHeight: 11.0f + (i % 2) * 2.2f, embed: 0.55f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_iridescent_crystal", out PlanetaryDriveAssetSpec iriSpec))
            {
                float[] angles = { 0f, 32f, 60f, 92f, 152f, 300f, 344f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, iriSpec, cx, cz, 108f, angles[i], groundY, faceCenter: false, targetHeight: 9.2f + (i % 3) * 1.8f, embed: 0.45f, yawOffset: i * 48f);
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_mirror_oasis_cascade", out PlanetaryDriveAssetSpec cascadeSpec))
            {
                SpawnPolar(host, cascadeSpec, cx, cz, 94f, 104f, groundY, faceCenter: true, targetHeight: 16.5f, embed: 0.9f);
                SpawnPolar(host, cascadeSpec, cx, cz, 94f, 346f, groundY, faceCenter: true, targetHeight: 16.5f, embed: 0.9f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> rimSpecs = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_crystal_turquoise_geode",
                "mv_grass_crystal_dune");
            ScatterAnnulusCleared(host, rimSpecs, cx, cz, 94f, 128f, 20, 50801, groundY, keepClear, 0.95f, 1.55f, 0.25f);
        }

        /// <summary>
        /// Outer mirror-desert vista ring across the 1000m x 1000m horizon so every direction feels alive.
        /// </summary>
        private static void DressOuterMirrorDesertVistaRing(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Vista_OuterMirrorDesertRing");
            if (host == null) return;

            IReadOnlyList<PlanetaryDriveAssetSpec> monumentalRing = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_rock_sandstone_arch",
                "mv_custom_liquefied_glass_dune_arch",
                "mv_custom_whispering_quartz_cluster",
                "mv_iridescent_crystal");
            if (monumentalRing != null && monumentalRing.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host,
                    monumentalRing,
                    0f,
                    0f,
                    388f,
                    472f,
                    22,
                    50901,
                    groundY,
                    keepClear,
                    heightScaleMin: 1.25f,
                    heightScaleMax: 1.95f,
                    embedMeters: 1.1f,
                    maxTiltDeg: 3f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> outerFloraRing = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_quiver_tree",
                "mv_crystal_turquoise_geode",
                "mv_grass_crystal_dune");
            if (outerFloraRing != null && outerFloraRing.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host,
                    outerFloraRing,
                    0f,
                    0f,
                    320f,
                    456f,
                    30,
                    50902,
                    groundY,
                    keepClear,
                    heightScaleMin: 0.95f,
                    heightScaleMax: 1.45f,
                    embedMeters: 0.25f,
                    maxTiltDeg: 5f);
            }
        }

        /// <summary>
        /// Outer Glass Dune Frontier (R = 460..925m) across the expanded 2000m x 2000m desktop world,
        /// with coherent monumental silhouettes, flora rings, and 4 cardinal causeway horizon gates.
        /// </summary>
        private static void DressOuterGlassDuneFrontier(
            Transform root,
            Func<float, float, float> groundY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Vista_OuterGlassDuneFrontier_2000m");
            if (host == null) return;

            IReadOnlyList<PlanetaryDriveAssetSpec> monumentalSpecs = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_rock_sandstone_arch",
                "mv_custom_liquefied_glass_dune_arch",
                "mv_custom_whispering_quartz_cluster",
                "mv_iridescent_crystal");
            if (monumentalSpecs != null && monumentalSpecs.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host,
                    monumentalSpecs,
                    0f,
                    0f,
                    520f,
                    760f,
                    36,
                    50911,
                    groundY,
                    keepClear,
                    heightScaleMin: 1.45f,
                    heightScaleMax: 2.35f,
                    embedMeters: 1.4f,
                    maxTiltDeg: 4f);

                PlanetaryDriveKitDresserBase.ScatterRing(
                    host,
                    monumentalSpecs,
                    0f,
                    0f,
                    760f,
                    925f,
                    40,
                    50912,
                    groundY,
                    keepClear,
                    heightScaleMin: 1.75f,
                    heightScaleMax: 2.85f,
                    embedMeters: 1.8f,
                    maxTiltDeg: 4f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> outerFloraSpecs = MiragemPhase5DriveAssetCatalog.GetMany(
                "mv_quiver_tree",
                "mv_crystal_turquoise_geode",
                "mv_grass_crystal_dune");
            if (outerFloraSpecs != null && outerFloraSpecs.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host,
                    outerFloraSpecs,
                    0f,
                    0f,
                    480f,
                    880f,
                    56,
                    50913,
                    groundY,
                    keepClear,
                    heightScaleMin: 1.0f,
                    heightScaleMax: 1.65f,
                    embedMeters: 0.30f,
                    maxTiltDeg: 5f);
            }

            // 4 cardinal causeway terminus horizon landmarks flanking the 48m-wide road (+/-32m lateral offset)
            float end = MiragemWorldData.OuterCausewayEndMeters - 18f;
            float side = MiragemWorldData.OuterCausewayHalfWidthMeters + 10f;
            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_boss_blindspot_mirror_arch", out PlanetaryDriveAssetSpec gateArch))
            {
                SpawnCleared(host, gateArch, -side, -end, groundY, 90f, 18.0f, 1.2f);
                SpawnCleared(host, gateArch, side, -end, groundY, -90f, 18.0f, 1.2f);
                SpawnCleared(host, gateArch, -side, end, groundY, 90f, 18.0f, 1.2f);
                SpawnCleared(host, gateArch, side, end, groundY, -90f, 18.0f, 1.2f);
                SpawnCleared(host, gateArch, -end, -side, groundY, 0f, 18.0f, 1.2f);
                SpawnCleared(host, gateArch, -end, side, groundY, 180f, 18.0f, 1.2f);
                SpawnCleared(host, gateArch, end, -side, groundY, 0f, 18.0f, 1.2f);
                SpawnCleared(host, gateArch, end, side, groundY, 180f, 18.0f, 1.2f);
            }
            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_custom_whispering_quartz_cluster", out PlanetaryDriveAssetSpec quartzBeacon))
            {
                float beaconOff = side + 18f;
                SpawnCleared(host, quartzBeacon, -beaconOff, -end + 48f, groundY, 20f, 12.5f, 0.8f);
                SpawnCleared(host, quartzBeacon, beaconOff, -end + 48f, groundY, -25f, 12.5f, 0.8f);
                SpawnCleared(host, quartzBeacon, -beaconOff, end - 48f, groundY, 155f, 12.5f, 0.8f);
                SpawnCleared(host, quartzBeacon, beaconOff, end - 48f, groundY, -160f, 12.5f, 0.8f);
                SpawnCleared(host, quartzBeacon, -end + 48f, -beaconOff, groundY, 70f, 12.5f, 0.8f);
                SpawnCleared(host, quartzBeacon, -end + 48f, beaconOff, groundY, 110f, 12.5f, 0.8f);
                SpawnCleared(host, quartzBeacon, end - 48f, -beaconOff, groundY, -70f, 12.5f, 0.8f);
                SpawnCleared(host, quartzBeacon, end - 48f, beaconOff, groundY, -110f, 12.5f, 0.8f);
            }
        }

        /// <summary>
        /// Dresses the NW (-340, 340) and SE (340, -340) open Mirror Sea corners with sunken spire ruins,
        /// tilted liquefied-glass arches, sandstone reefs, and emergent turquoise/iridescent crystal spires,
        /// plus distant outer Mirror Sea reefs at (-680, 680) and (680, -680).
        /// </summary>
        private static void DressDeadMirrorCorners(Transform root, Func<float, float, float> groundY)
        {
            Transform host = EnsureSubGroup(root, "Vista_DeadMirrorCorners");
            if (host == null) return;

            DressSingleDeadMirrorCorner(host, "NW", -340f, 340f, groundY, yawSeed: 28f);
            DressSingleDeadMirrorCorner(host, "SE", 340f, -340f, groundY, yawSeed: 208f);
            DressSingleDeadMirrorCorner(host, "NW_Outer", -680f, 680f, groundY, yawSeed: 112f);
            DressSingleDeadMirrorCorner(host, "SE_Outer", 680f, -680f, groundY, yawSeed: 292f);
        }

        private static void DressSingleDeadMirrorCorner(
            Transform parent,
            string cornerTag,
            float cx,
            float cz,
            Func<float, float, float> groundY,
            float yawSeed)
        {
            Transform host = EnsureSubGroup(parent, "CornerReef_" + cornerTag);
            if (host == null) return;

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_custom_liquefied_glass_dune_arch", out PlanetaryDriveAssetSpec duneArch))
            {
                float[] angles = { yawSeed - 38f, yawSeed + 96f };
                float[] radii = { 46f, 64f };
                for (int i = 0; i < angles.Length; i++)
                {
                    float rad = angles[i] * Mathf.Deg2Rad;
                    float x = cx + Mathf.Cos(rad) * radii[i];
                    float z = cz + Mathf.Sin(rad) * radii[i];
                    if (IsHardBlocked(x, z)) continue;
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        host, duneArch, x, z, groundY, angles[i] + 90f, 18.0f + i * 4.5f,
                        embedMeters: 2.2f, pitchDeg: i == 0 ? 8f : -6f, rollDeg: i == 0 ? -5f : 7f,
                        emissiveClamp: DefaultEmissiveClamp);
                }
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_rock_sandstone_arch", out PlanetaryDriveAssetSpec sandArch))
            {
                float rad = (yawSeed + 188f) * Mathf.Deg2Rad;
                float x = cx + Mathf.Cos(rad) * 82f;
                float z = cz + Mathf.Sin(rad) * 82f;
                if (!IsHardBlocked(x, z))
                {
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        host, sandArch, x, z, groundY, yawSeed + 12f, 26.0f,
                        embedMeters: 3.4f, pitchDeg: -9f, rollDeg: 5f,
                        emissiveClamp: DefaultEmissiveClamp);
                }
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_custom_whispering_quartz_cluster", out PlanetaryDriveAssetSpec quartzHero))
            {
                float[] angles = { 12f, 118f, 224f, 316f };
                float[] radii = { 34f, 52f, 44f, 68f };
                for (int i = 0; i < angles.Length; i++)
                {
                    float rad = (yawSeed + angles[i]) * Mathf.Deg2Rad;
                    float x = cx + Mathf.Cos(rad) * radii[i];
                    float z = cz + Mathf.Sin(rad) * radii[i];
                    if (IsHardBlocked(x, z)) continue;
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        host, quartzHero, x, z, groundY, yawSeed + i * 79f, 13.5f + (i % 2) * 4.5f,
                        embedMeters: 1.6f, pitchDeg: (i % 2 == 0 ? 6f : -5f), rollDeg: 4f,
                        emissiveClamp: DefaultEmissiveClamp);
                }
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_iridescent_crystal", out PlanetaryDriveAssetSpec iriSpec))
            {
                float[] angles = { 48f, 162f, 268f };
                float[] radii = { 62f, 76f, 58f };
                for (int i = 0; i < angles.Length; i++)
                {
                    float rad = (yawSeed + angles[i]) * Mathf.Deg2Rad;
                    float x = cx + Mathf.Cos(rad) * radii[i];
                    float z = cz + Mathf.Sin(rad) * radii[i];
                    if (IsHardBlocked(x, z)) continue;
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        host, iriSpec, x, z, groundY, yawSeed + i * 63f, 14.0f + i * 3.0f,
                        embedMeters: 1.8f, pitchDeg: 5f - i * 4f, rollDeg: -6f + i * 4f,
                        emissiveClamp: DefaultEmissiveClamp);
                }
            }

            if (MiragemPhase5DriveAssetCatalog.TryGet("mv_crystal_turquoise_geode", out PlanetaryDriveAssetSpec geodeSpec))
            {
                float[] angles = { 76f, 198f, 294f, 344f };
                float[] radii = { 28f, 66f, 84f, 48f };
                for (int i = 0; i < angles.Length; i++)
                {
                    float rad = (yawSeed + angles[i]) * Mathf.Deg2Rad;
                    float x = cx + Mathf.Cos(rad) * radii[i];
                    float z = cz + Mathf.Sin(rad) * radii[i];
                    if (IsHardBlocked(x, z)) continue;
                    PlanetaryDriveKitDresserBase.SpawnFitted(
                        host, geodeSpec, x, z, groundY, yawSeed + i * 54f, 7.2f + (i % 2) * 2.4f,
                        embedMeters: 1.0f, pitchDeg: 4f, rollDeg: -3f,
                        emissiveClamp: DefaultEmissiveClamp);
                }
            }
        }

        private static void CreateArenaMoatPlinth(
            Transform parent,
            string name,
            float x,
            float z,
            float floorY,
            float topY,
            float radius)
        {
            float bottomY = Mathf.Min(floorY - 1.2f, -9.5f);
            float height = Mathf.Max(2.0f, topY - bottomY);
            float midY = (topY + bottomY) * 0.5f;

            var loader = new MiragemAssetSlotLoader();
            var stoneMat = loader.GetOrCreateMirageMaterial(
                "ArenaPlinthStone_" + Mathf.RoundToInt(radius),
                new Color(0.76f, 0.78f, 0.82f, 1f),
                0.14f, 0.48f, null,
                "Textures/PBR/ground_pbr_01_sovereign_plaza",
                textureScale: new Vector2(Mathf.Max(2f, radius * 0.75f), Mathf.Max(2f, height * 0.25f)));
            var goldMat = loader.GetOrCreateMirageMaterial(
                "ArenaPlinthGoldTrim",
                new Color(0.92f, 0.76f, 0.34f, 1f),
                0.86f, 0.76f,
                new Color(0.45f, 0.34f, 0.10f) * 0.30f);

            var plinthRoot = new GameObject(name);
            plinthRoot.transform.SetParent(parent, false);
            plinthRoot.transform.position = new Vector3(x, 0f, z);

            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalColumn(
                name + "_Shaft", plinthRoot.transform,
                new Vector3(0f, midY, 0f),
                new Vector3(radius * 2f, height * 0.5f, radius * 2f),
                stoneMat, addCollider: false);

            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalColumn(
                name + "_Footing", plinthRoot.transform,
                new Vector3(0f, bottomY + 1.4f, 0f),
                new Vector3(radius * 2.38f, 1.4f, radius * 2.38f),
                stoneMat, addCollider: false);

            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalColumn(
                name + "_Cap", plinthRoot.transform,
                new Vector3(0f, topY - 0.32f, 0f),
                new Vector3(radius * 2.16f, 0.32f, radius * 2.16f),
                goldMat, addCollider: false);
        }

        private static Transform EnsureSubGroup(Transform parent, string name)
        {
            return PlanetaryDriveKitDresserBase.EnsureChildRoot(parent, name, out _);
        }

        private static GameObject SpawnCleared(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float x,
            float z,
            Func<float, float, float> sampleY,
            float yawDeg,
            float targetHeight,
            float embed)
        {
            if (IsHardBlocked(x, z))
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

        private static GameObject SpawnPolar(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float centerX,
            float centerZ,
            float radius,
            float angleDeg,
            Func<float, float, float> sampleY,
            bool faceCenter,
            float targetHeight,
            float embed,
            float yawOffset = 0f)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float x = centerX + Mathf.Cos(rad) * radius;
            float z = centerZ + Mathf.Sin(rad) * radius;
            if (IsHardBlocked(x, z))
                return null;

            float yaw = faceCenter
                ? Mathf.Atan2(centerX - x, centerZ - z) * Mathf.Rad2Deg + yawOffset
                : angleDeg + yawOffset;

            return PlanetaryDriveKitDresserBase.SpawnFitted(
                parent,
                spec,
                x,
                z,
                sampleY,
                yaw,
                targetHeight,
                embedMeters: embed,
                emissiveClamp: DefaultEmissiveClamp);
        }

        private static void ScatterAnnulusCleared(
            Transform parent,
            IReadOnlyList<PlanetaryDriveAssetSpec> specs,
            float centerX,
            float centerZ,
            float minRadius,
            float maxRadius,
            int count,
            int seed,
            Func<float, float, float> sampleY,
            Func<float, float, bool> keepClear,
            float heightScaleMin,
            float heightScaleMax,
            float embedMeters)
        {
            if (parent == null || specs == null || specs.Count == 0 || count <= 0)
                return;

            PlanetaryDriveKitDresserBase.ScatterRing(
                parent,
                specs,
                centerX,
                centerZ,
                minRadius,
                maxRadius,
                count,
                seed,
                sampleY,
                keepClear,
                heightScaleMin,
                heightScaleMax,
                embedMeters,
                maxTiltDeg: 5f);
        }

        private static float SampleDeckOrSculptedY(float x, float z)
        {
            float walkableY = MiragemWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable ? walkableY : MiragemTerrainSculptRules.SampleTerrainSculptedY(x, z);
        }

        private static bool IsKeepClear(float x, float z)
        {
            if (IsHardBlocked(x, z))
                return true;

            // Keep all 13 walkable bridge corridors 100% clear during scatter
            for (int i = 0; i < s_bridges.Length; i++)
            {
                BridgeSegment b = s_bridges[i];
                if (PlanetaryHabitatSystem.DistanceToSegment(x, z, b.Ax, b.Az, b.Bx, b.Bz) < b.HalfWidth)
                    return true;
            }

            // Avoid sinking random flora beneath the deep mirror sea / psychic rifts
            if (MiragemWorldData.IsMirrorAbyssChannel(x, z) || MiragemWorldData.IsPsychicMirageRift(x, z))
                return true;

            return false;
        }

        private static bool IsHardBlocked(float x, float z)
        {
            // Keep Boss Arena combat floor strictly clear (R = 56m + margin)
            float adx = x - MiragemWorldData.ArenaCenterX;
            float adz = z - MiragemWorldData.ArenaCenterZ;
            if (adx * adx + adz * adz < ArenaClearRadius * ArenaClearRadius)
                return true;

            // Keep the entire 8x8 Chessboard square strictly clear
            if (Mathf.Abs(x - MiragemWorldData.ChessboardCenterX) < ChessboardClearHalfExtent
                && Mathf.Abs(z - MiragemWorldData.ChessboardCenterZ) < ChessboardClearHalfExtent)
            {
                return true;
            }

            // Keep Blind-Spot Seal gate approach clear
            float sdx = x - MiragemWorldData.SealGateX;
            float sdz = z - MiragemWorldData.SealGateZ;
            if (sdx * sdx + sdz * sdz < 22f * 22f)
                return true;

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

            // Default player spawn (Pier SW)
            list.Add(new KeepClearPoint(MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ, 16f));

            // All world slots (interactables, checkpoints, chests, NPCs, monuments)
            List<MiragemAssetSlotSpec> slots = MiragemWorldData.GetWorldAssetSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                MiragemAssetSlotSpec s = slots[i];
                if (s == null) continue;
                float radius = s.IsInteractable ? Mathf.Max(8.5f, s.InteractRadiusMeters + 3.5f) : 6.0f;
                list.Add(new KeepClearPoint(s.PosX, s.PosZ, radius));
            }

            // All 6 Lore Shrines
            List<HabitatLoreShrineDef> shrines = MiragemWorldData.GetLoreShrines();
            for (int i = 0; i < shrines.Count; i++)
            {
                HabitatLoreShrineDef sh = shrines[i];
                if (sh == null) continue;
                list.Add(new KeepClearPoint(sh.PosX, sh.PosZ, 9.0f));
            }

            // All 28 enemy spawns + patrol radii
            List<MiragemEnemySpawnSpec> spawns = MiragemWorldData.GetEnemySpawns();
            for (int i = 0; i < spawns.Count; i++)
            {
                MiragemEnemySpawnSpec sp = spawns[i];
                if (sp == null) continue;
                float basePad = (sp.IsFinalBoss || sp.IsMiniBoss) ? 14f : 5.0f;
                float radius = Mathf.Max(basePad, sp.PatrolRadius + 4.5f);
                list.Add(new KeepClearPoint(sp.PosX, sp.PosZ, radius));
            }

            s_keepClearPoints = list.ToArray();
        }
    }
}
