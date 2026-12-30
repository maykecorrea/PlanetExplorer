using System;
using System.Collections.Generic;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Presentation.NoZero
{
    /// <summary>
    /// Strictly idempotent DriveKit environment dresser for <b>Fase 4 -- No-Zero</b>.
    /// Populates all 16 catalog assets from <see cref="NoZeroPhase4DriveAssetCatalog"/>
    /// across all 7 habitats while keeping the Sentinel arena, walkable lanes, cardinal
    /// ramps/bridges, spawn, checkpoints, chests, shrines, and [F] interactables unobstructed.
    /// </summary>
    public static class NoZeroRealisticDresser
    {
        public const string DressedRootName = "NoZero_DriveKit_Dressed";

        private const float DefaultEmissiveClamp = 1.95f;
        private const float ArenaClearRadius = NoZeroWorldData.ArenaRadius + 4.5f;

        private static readonly PlanetaryDriveAssetSpec s_specMirrorFrame = new PlanetaryDriveAssetSpec(
            "nz_custom_mirror_frame",
            "Models/NoZero/Architecture/arch_nozero_mirror_frame",
            "arch_nozero_mirror_frame",
            PlanetaryDriveAssetCategory.Architecture,
            8.5f,
            isCustomSculpt: true);

        private static readonly PlanetaryDriveAssetSpec s_specMirrorPillar = new PlanetaryDriveAssetSpec(
            "nz_custom_mirror_prism_pillar",
            "Models/NoZero/Architecture/mirror_nozero_prism_pillar",
            "mirror_nozero_prism_pillar",
            PlanetaryDriveAssetCategory.Architecture,
            6.8f,
            isCustomSculpt: true);

        private static readonly PlanetaryDriveAssetSpec s_specPrismPedestal = new PlanetaryDriveAssetSpec(
            "nz_custom_pedestal_prism_ring",
            "Models/NoZero/Architecture/pedestal_nozero_prism_ring",
            "pedestal_nozero_prism_ring",
            PlanetaryDriveAssetCategory.Architecture,
            3.4f,
            isCustomSculpt: true);

        private static readonly PlanetaryDriveAssetSpec s_specFloatingShardObelisk = new PlanetaryDriveAssetSpec(
            "nz_custom_floating_shard_obelisk",
            "Models/NoZero/Props/prop_nozero_floating_shard_obelisk",
            "prop_nozero_floating_shard_obelisk",
            PlanetaryDriveAssetCategory.Crystal,
            9.5f,
            isCustomSculpt: true);

        private static readonly PlanetaryDriveAssetSpec s_specQuantumNode = new PlanetaryDriveAssetSpec(
            "nz_custom_quantum_node",
            "Models/NoZero/Props/prop_nozero_quantum_node",
            "prop_nozero_quantum_node",
            PlanetaryDriveAssetCategory.PropClutter,
            3.6f,
            isCustomSculpt: true);

        private static readonly PlanetaryDriveAssetSpec s_specFiberLoom = new PlanetaryDriveAssetSpec(
            "nz_custom_fiber_loom",
            "Models/NoZero/Tech/arm_nozero_fiber_loom",
            "arm_nozero_fiber_loom",
            PlanetaryDriveAssetCategory.WreckIndustrial,
            4.8f,
            isCustomSculpt: true);

        private static readonly PlanetaryDriveAssetSpec s_specMemoryCell = new PlanetaryDriveAssetSpec(
            "nz_custom_memory_cell",
            "Models/NoZero/Tech/rack_nozero_memory_cell",
            "rack_nozero_memory_cell",
            PlanetaryDriveAssetCategory.WreckIndustrial,
            4.4f,
            isCustomSculpt: true);

        private static readonly PlanetaryDriveAssetSpec s_specChronosRelay = new PlanetaryDriveAssetSpec(
            "nz_custom_chronos_relay",
            "Models/NoZero/Tech/scanner_nozero_chronos_relay",
            "scanner_nozero_chronos_relay",
            PlanetaryDriveAssetCategory.Landmark,
            4.6f,
            isCustomSculpt: true);

        private static Material s_noZeroObsidianFallbackMat;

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

        public static void EnsureDressed(NoZeroBuiltWorld world)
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

            Func<float, float, float> deckY = SampleDeckOrAbyssY;
            Func<float, float, float> abyssY = NoZeroTerrainSculptRules.SampleTerrainSculptedY;
            Func<float, float, bool> keepClear = IsKeepClear;

            DressCentralSanctuary(root, deckY);
            DressHologramGardens(root, deckY, keepClear);
            DressSolenneChamber(root, deckY, keepClear);
            DressServerArchive(root, deckY, abyssY, keepClear);
            DressMemoryDock(root, deckY, keepClear);
            DressLoop1100District(root, deckY, keepClear);
            DressMetronomeAvenue(root, deckY, abyssY, keepClear);
            DressMiddleRingArcs(root, deckY, keepClear);
            DressOuterRingRampApproaches(root, deckY, keepClear);
            DressAbyssScenicRing(root, abyssY, keepClear);
            DressOuterOrbitalPatrolRing(root, deckY, abyssY, keepClear);
        }

        /// <summary>
        /// Central Sanctuary (R = 0..72m, Y = +22m).
        /// Boss arena (R &lt;= 56m) stays 100% clear; monumental framing sits on diagonal outer rim.
        /// </summary>
        private static void DressCentralSanctuary(Transform root, Func<float, float, float> deckY)
        {
            Transform host = EnsureSubGroup(root, "Habitat_CentralSanctuary");
            if (host == null) return;

            // Flanking Metronome ring gates framing both northern and mirrored southern sanctuary horizons
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_boss_metronome_ring_gate", out PlanetaryDriveAssetSpec gateSpec))
            {
                SpawnPolar(host, gateSpec, 65.5f, 58f, deckY, faceCenter: true, targetHeight: 15.0f, embed: 0.25f);
                SpawnPolar(host, gateSpec, 65.5f, 122f, deckY, faceCenter: true, targetHeight: 15.0f, embed: 0.25f);
                SpawnPolar(host, gateSpec, 65.5f, 232f, deckY, faceCenter: true, targetHeight: 15.0f, embed: 0.25f);
                SpawnPolar(host, gateSpec, 65.5f, 308f, deckY, faceCenter: true, targetHeight: 15.0f, embed: 0.25f);
            }

            // Flanking loop server cores along the 4 outer diagonal quadrants (strictly outside ArenaClearRadius)
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_boss_loop_server_core", out PlanetaryDriveAssetSpec coreSpec))
            {
                float[] coreAngles = { 28f, 152f, 208f, 332f };
                for (int i = 0; i < coreAngles.Length; i++)
                {
                    SpawnPolar(host, coreSpec, 65.0f, coreAngles[i], deckY, faceCenter: true, targetHeight: 11.5f, embed: 0.18f);
                }
            }

            // Perimeter chrono spires accenting the sanctuary silhouette outside the combat disc
            // Southern spires re-angled 246/294 -> 238/302 at R=68m to clear SentinelGuard statues cleanly
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_crystal_chrono_spire", out PlanetaryDriveAssetSpec spireSpec))
            {
                float[] spireAngles = { 66f, 114f, 238f, 302f };
                float[] spireRadii = { 67.5f, 67.5f, 68.0f, 68.0f };
                for (int i = 0; i < spireAngles.Length; i++)
                {
                    SpawnPolar(host, spireSpec, spireRadii[i], spireAngles[i], deckY, faceCenter: false, targetHeight: 6.2f, embed: 0.12f, yawOffset: i * 57f);
                }
            }

            // Radial prism ring pedestals framing the outer sanctuary quadrants cleanly off bridge axes
            float[] pedestalAngles = { 36f, 144f, 216f, 324f };
            for (int i = 0; i < pedestalAngles.Length; i++)
            {
                SpawnPolar(host, s_specPrismPedestal, 68.5f, pedestalAngles[i], deckY, faceCenter: true, targetHeight: 3.4f, embed: 0.10f);
            }

            // Subtle fiber blade tufts hugging the very outer edge of the disc
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_grass_fiber_blades", out PlanetaryDriveAssetSpec grassSpec))
            {
                float[] grassAngles = { 34f, 52f, 128f, 146f, 214f, 232f, 308f, 326f };
                for (int i = 0; i < grassAngles.Length; i++)
                {
                    SpawnPolar(host, grassSpec, 69.0f, grassAngles[i], deckY, faceCenter: false, targetHeight: 1.25f, embed: 0.06f, yawOffset: i * 41f);
                }
            }
        }

        /// <summary>
        /// Shattered Hologram Gardens (SE Outer Ring, centered around 300, -295, Y = 0m).
        /// </summary>
        private static void DressHologramGardens(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_HologramGardens");
            if (host == null) return;

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_custom_hologram_garden_arch", out PlanetaryDriveAssetSpec archSpec))
            {
                SpawnPolar(host, archSpec, 437f, -58f, deckY, faceCenter: true, targetHeight: 9.5f, embed: 0.16f);
                SpawnPolar(host, archSpec, 396f, -31f, deckY, faceCenter: false, targetHeight: 9.0f, embed: 0.16f, yawOffset: 15f);
            }

            // Refractive prism pillars, pedestals, and floating shard obelisks distinct to the gardens
            float[] prismPillarAngles = { -64f, -43f, -25f };
            for (int i = 0; i < prismPillarAngles.Length; i++)
            {
                SpawnPolar(host, s_specMirrorPillar, 439.5f, prismPillarAngles[i], deckY, faceCenter: true, targetHeight: 7.2f, embed: 0.14f);
            }
            SpawnPolar(host, s_specPrismPedestal, 396f, -56f, deckY, faceCenter: true, targetHeight: 3.4f, embed: 0.10f);
            SpawnPolar(host, s_specPrismPedestal, 438f, -28f, deckY, faceCenter: true, targetHeight: 3.4f, embed: 0.10f);
            SpawnPolar(host, s_specFloatingShardObelisk, 393f, -44f, deckY, faceCenter: false, targetHeight: 8.6f, embed: 0.0f, yawOffset: 25f);
            SpawnPolar(host, s_specFloatingShardObelisk, 441f, -39f, deckY, faceCenter: false, targetHeight: 9.8f, embed: 0.0f, yawOffset: 140f);

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_tree_circuit_bonsai", out PlanetaryDriveAssetSpec treeSpec))
            {
                float[] innerAngles = { -66f, -52f, -38f, -24f };
                float[] outerAngles = { -62f, -49f, -35f, -22f };
                for (int i = 0; i < innerAngles.Length; i++)
                    SpawnPolar(host, treeSpec, 394f, innerAngles[i], deckY, faceCenter: false, targetHeight: 6.2f + (i % 2) * 1.4f, embed: 0.12f, yawOffset: i * 73f);
                for (int i = 0; i < outerAngles.Length; i++)
                    SpawnPolar(host, treeSpec, 440f, outerAngles[i], deckY, faceCenter: false, targetHeight: 7.0f + (i % 2) * 1.6f, embed: 0.14f, yawOffset: i * 97f + 20f);
            }

            // Guarantee explicit prism bloom clusters along the garden rim before scattering flora
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_flower_prism_bloom", out PlanetaryDriveAssetSpec bloomSpec))
            {
                float[] bloomAngles = { -60f, -46f, -30f };
                for (int i = 0; i < bloomAngles.Length; i++)
                    SpawnPolar(host, bloomSpec, 395f, bloomAngles[i], deckY, faceCenter: false, targetHeight: 1.45f, embed: 0.04f, yawOffset: i * 64f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> floraSpecs = NoZeroPhase4DriveAssetCatalog.GetMany(
                "nz_flower_prism_bloom",
                "nz_grass_fiber_blades");
            if (floraSpecs != null && floraSpecs.Count > 0)
            {
                ScatterArc(host, floraSpecs, 390f, 398f, -72f, -18f, 18, 40101, deckY, keepClear, 0.85f, 1.35f, 0.05f);
                ScatterArc(host, floraSpecs, 435f, 443f, -72f, -18f, 20, 40102, deckY, keepClear, 0.85f, 1.40f, 0.05f);
            }
        }

        /// <summary>
        /// Violinist Solenne's Chamber (E Middle Ring, centered around 240, 0, Y = +10m).
        /// </summary>
        private static void DressSolenneChamber(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_SolenneChamber");
            if (host == null) return;

            // Acoustic stage placed cleanly off the cardinal ramp mouth (z = -45, R = 260) overlooking Solenne
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_custom_solenne_acoustic_stage", out PlanetaryDriveAssetSpec stageSpec))
            {
                SpawnPolar(host, stageSpec, 259.5f, -10.5f, deckY, faceCenter: true, targetHeight: 6.4f, embed: 0.14f);
            }

            // Mirror amphitheater arches, prism pillars, and plinths framing Solenne's golden-rose chamber
            SpawnPolar(host, s_specMirrorFrame, 260.0f, 20f, deckY, faceCenter: true, targetHeight: 8.6f, embed: 0.16f);
            SpawnPolar(host, s_specMirrorFrame, 260.0f, -22f, deckY, faceCenter: true, targetHeight: 8.6f, embed: 0.16f);
            SpawnPolar(host, s_specMirrorPillar, 219.5f, 18f, deckY, faceCenter: true, targetHeight: 6.4f, embed: 0.12f);
            SpawnPolar(host, s_specMirrorPillar, 219.5f, -20f, deckY, faceCenter: true, targetHeight: 6.4f, embed: 0.12f);
            SpawnPolar(host, s_specPrismPedestal, 219.5f, 29f, deckY, faceCenter: true, targetHeight: 3.2f, embed: 0.08f);
            SpawnPolar(host, s_specPrismPedestal, 219.5f, -31f, deckY, faceCenter: true, targetHeight: 3.2f, embed: 0.08f);

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_crystal_chrono_spire", out PlanetaryDriveAssetSpec spireSpec))
            {
                float[] outerAngles = { 14f, 24f, -18f, -29f };
                float[] innerAngles = { 12f, 26f, -14f, -27f };
                for (int i = 0; i < outerAngles.Length; i++)
                    SpawnPolar(host, spireSpec, 260.5f, outerAngles[i], deckY, faceCenter: false, targetHeight: 6.5f + (i % 2) * 1.8f, embed: 0.14f, yawOffset: i * 52f);
                for (int i = 0; i < innerAngles.Length; i++)
                    SpawnPolar(host, spireSpec, 219.0f, innerAngles[i], deckY, faceCenter: false, targetHeight: 5.4f + (i % 2) * 1.2f, embed: 0.12f, yawOffset: i * 81f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_flower_prism_bloom", out PlanetaryDriveAssetSpec bloomSpec))
            {
                var blooms = new[] { bloomSpec };
                ScatterArc(host, blooms, 216f, 222f, -34f, -8f, 8, 40201, deckY, keepClear, 0.85f, 1.30f, 0.04f);
                ScatterArc(host, blooms, 216f, 222f, 8f, 34f, 8, 40202, deckY, keepClear, 0.85f, 1.30f, 0.04f);
                ScatterArc(host, blooms, 258f, 264f, 10f, 34f, 8, 40203, deckY, keepClear, 0.85f, 1.35f, 0.04f);
            }
        }

        /// <summary>
        /// Submerged Server Archive (NE Outer Ring, centered around 300, 295, Y = 0m).
        /// </summary>
        private static void DressServerArchive(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> abyssY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_ServerArchive");
            if (host == null) return;

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_server_rack", out PlanetaryDriveAssetSpec rackSpec))
            {
                float[] rackAngles = { 26f, 31f, 36f, 54f, 59f, 64f };
                for (int i = 0; i < rackAngles.Length; i++)
                {
                    SpawnPolar(host, rackSpec, 394.5f, rackAngles[i], deckY, faceCenter: true, targetHeight: 4.8f, embed: 0.12f);
                    SpawnPolar(host, rackSpec, 439.5f, rackAngles[i], deckY, faceCenter: true, targetHeight: 5.2f, embed: 0.12f);
                }
            }

            // Custom memory cell racks, optic-fiber loom arms, and quantum nodes unique to the Server Archive
            float[] cellAngles = { 22f, 40f, 49f, 68f };
            for (int i = 0; i < cellAngles.Length; i++)
            {
                SpawnPolar(host, s_specMemoryCell, 393.5f, cellAngles[i], deckY, faceCenter: true, targetHeight: 4.5f, embed: 0.10f);
                SpawnPolar(host, s_specFiberLoom, 440.5f, cellAngles[i] + 2f, deckY, faceCenter: true, targetHeight: 5.2f, embed: 0.12f);
            }
            SpawnPolar(host, s_specQuantumNode, 394.0f, 45f, deckY, faceCenter: true, targetHeight: 3.8f, embed: 0.08f);
            SpawnPolar(host, s_specQuantumNode, 439.0f, 44f, deckY, faceCenter: true, targetHeight: 3.8f, embed: 0.08f);

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_holoboard", out PlanetaryDriveAssetSpec holoSpec))
            {
                SpawnPolar(host, holoSpec, 395f, 28f, deckY, faceCenter: true, targetHeight: 5.4f, embed: 0.12f);
                SpawnPolar(host, holoSpec, 439f, 61f, deckY, faceCenter: true, targetHeight: 5.8f, embed: 0.12f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_wall_console", out PlanetaryDriveAssetSpec consoleSpec))
            {
                SpawnPolar(host, consoleSpec, 395.5f, 34f, deckY, faceCenter: true, targetHeight: 2.6f, embed: 0.08f);
                SpawnPolar(host, consoleSpec, 395.5f, 56f, deckY, faceCenter: true, targetHeight: 2.6f, embed: 0.08f);
                SpawnPolar(host, consoleSpec, 438.5f, 29f, deckY, faceCenter: true, targetHeight: 2.6f, embed: 0.08f);
            }

            // Dramatic obsidian vault and data cascade falls emerging out of the NE abyssal trench
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_cave_obsidian_vault", out PlanetaryDriveAssetSpec vaultSpec))
            {
                SpawnPolar(host, vaultSpec, 462f, 22f, abyssY, faceCenter: true, targetHeight: 34f, embed: 2.2f);
                SpawnPolar(host, vaultSpec, 462f, 68f, abyssY, faceCenter: true, targetHeight: 36f, embed: 2.2f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_data_cascade_fall", out PlanetaryDriveAssetSpec fallSpec))
            {
                SpawnPolar(host, fallSpec, 348f, 30f, abyssY, faceCenter: true, targetHeight: 26f, embed: 0.6f);
                SpawnPolar(host, fallSpec, 348f, 60f, abyssY, faceCenter: true, targetHeight: 26f, embed: 0.6f);
                SpawnPolar(host, fallSpec, 456f, 45f, abyssY, faceCenter: true, targetHeight: 30f, embed: 0.8f);
            }

            // Subtle server rim clutter
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_grass_fiber_blades", out PlanetaryDriveAssetSpec grassSpec))
            {
                ScatterArc(host, new[] { grassSpec }, 389f, 395f, 18f, 72f, 10, 40301, deckY, keepClear, 0.8f, 1.25f, 0.05f);
            }
        }

        /// <summary>
        /// Memory Dock (SW Outer Ring, centered around -300, -295, Y = 0m).
        /// Distinct harbor-telemetry identity using chronos relays, memory cell banks, and quantum nodes.
        /// </summary>
        private static void DressMemoryDock(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_MemoryDock");
            if (host == null) return;

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_blast_gate", out PlanetaryDriveAssetSpec blastSpec))
            {
                SpawnPolar(host, blastSpec, 439f, -153f, deckY, faceCenter: true, targetHeight: 8.6f, embed: 0.16f);
            }

            // Dock arrival telemetry scanners, moored memory cell banks, and quantum anchors
            float[] relayAngles = { -162f, -142f, -126f, -110f };
            for (int i = 0; i < relayAngles.Length; i++)
            {
                SpawnPolar(host, s_specChronosRelay, 440f, relayAngles[i], deckY, faceCenter: true, targetHeight: 4.8f, embed: 0.10f);
            }
            SpawnPolar(host, s_specMemoryCell, 394f, -156f, deckY, faceCenter: true, targetHeight: 4.4f, embed: 0.10f);
            SpawnPolar(host, s_specMemoryCell, 394f, -138f, deckY, faceCenter: true, targetHeight: 4.4f, embed: 0.10f);
            SpawnPolar(host, s_specQuantumNode, 394.5f, -128f, deckY, faceCenter: true, targetHeight: 3.6f, embed: 0.08f);
            SpawnPolar(host, s_specQuantumNode, 439.5f, -114f, deckY, faceCenter: true, targetHeight: 3.6f, embed: 0.08f);

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_grass_fiber_blades", out PlanetaryDriveAssetSpec grassSpec))
            {
                ScatterArc(host, new[] { grassSpec }, 389f, 395f, -162f, -108f, 12, 40401, deckY, keepClear, 0.8f, 1.25f, 0.05f);
            }
        }

        /// <summary>
        /// 11:00 Loop Residential District (NW Outer Ring, centered around -300, 295, Y = 0m).
        /// Distinct frozen-mirror identity using mirror frames, prism pillars, and plinths.
        /// </summary>
        private static void DressLoop1100District(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_Loop1100District");
            if (host == null) return;

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_portal_cyan", out PlanetaryDriveAssetSpec portalSpec))
            {
                SpawnPolar(host, portalSpec, 395f, 154f, deckY, faceCenter: true, targetHeight: 7.4f, embed: 0.14f);
            }

            // Frozen mirror colonnade & prism pillars unique to the 11:00 Loop District
            float[] frameAngles = { 114f, 130f, 146f, 162f };
            for (int i = 0; i < frameAngles.Length; i++)
            {
                SpawnPolar(host, s_specMirrorFrame, 439.5f, frameAngles[i], deckY, faceCenter: true, targetHeight: 8.8f, embed: 0.16f);
            }
            float[] pillarAngles = { 118f, 128f, 144f, 158f };
            for (int i = 0; i < pillarAngles.Length; i++)
            {
                SpawnPolar(host, s_specMirrorPillar, 394.5f, pillarAngles[i], deckY, faceCenter: true, targetHeight: 6.8f, embed: 0.12f);
            }
            SpawnPolar(host, s_specPrismPedestal, 439f, 122f, deckY, faceCenter: true, targetHeight: 3.4f, embed: 0.10f);
            SpawnPolar(host, s_specPrismPedestal, 394f, 136f, deckY, faceCenter: true, targetHeight: 3.4f, embed: 0.10f);

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_tree_circuit_bonsai", out PlanetaryDriveAssetSpec treeSpec))
            {
                float[] angles = { 110f, 124f, 150f, 164f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, treeSpec, 440f, angles[i], deckY, faceCenter: false, targetHeight: 6.2f + (i % 2) * 1.4f, embed: 0.12f, yawOffset: i * 83f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_flower_prism_bloom", out PlanetaryDriveAssetSpec bloomSpec))
            {
                ScatterArc(host, new[] { bloomSpec }, 390f, 397f, 108f, 162f, 10, 40501, deckY, keepClear, 0.8f, 1.3f, 0.04f);
            }
        }

        /// <summary>
        /// Metronome Avenue (W Middle Ring, centered around -240, 0, Y = +10m).
        /// </summary>
        private static void DressMetronomeAvenue(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> abyssY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_MetronomeAvenue");
            if (host == null) return;

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_holoboard", out PlanetaryDriveAssetSpec holoSpec))
            {
                SpawnPolar(host, holoSpec, 260f, 160f, deckY, faceCenter: true, targetHeight: 5.2f, embed: 0.12f);
                SpawnPolar(host, holoSpec, 260f, -160f, deckY, faceCenter: true, targetHeight: 5.2f, embed: 0.12f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_shield_generator", out PlanetaryDriveAssetSpec shieldSpec))
            {
                SpawnPolar(host, shieldSpec, 219f, 152f, deckY, faceCenter: true, targetHeight: 5.0f, embed: 0.12f);
                SpawnPolar(host, shieldSpec, 219f, -152f, deckY, faceCenter: true, targetHeight: 5.0f, embed: 0.12f);
            }

            // Chronometric tuning relays, quantum nodes, and fiber looms framing Metronome Avenue
            SpawnPolar(host, s_specChronosRelay, 260f, 154f, deckY, faceCenter: true, targetHeight: 4.8f, embed: 0.10f);
            SpawnPolar(host, s_specChronosRelay, 260f, -154f, deckY, faceCenter: true, targetHeight: 4.8f, embed: 0.10f);
            SpawnPolar(host, s_specFiberLoom, 219f, 158f, deckY, faceCenter: true, targetHeight: 5.0f, embed: 0.12f);
            SpawnPolar(host, s_specFiberLoom, 219f, -158f, deckY, faceCenter: true, targetHeight: 5.0f, embed: 0.12f);
            SpawnPolar(host, s_specQuantumNode, 260f, 148f, deckY, faceCenter: true, targetHeight: 3.6f, embed: 0.08f);
            SpawnPolar(host, s_specQuantumNode, 260f, -148f, deckY, faceCenter: true, targetHeight: 3.6f, embed: 0.08f);

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_wall_console", out PlanetaryDriveAssetSpec consoleSpec))
            {
                SpawnPolar(host, consoleSpec, 260.5f, 166f, deckY, faceCenter: true, targetHeight: 2.6f, embed: 0.08f);
                SpawnPolar(host, consoleSpec, 260.5f, -166f, deckY, faceCenter: true, targetHeight: 2.6f, embed: 0.08f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_crystal_chrono_spire", out PlanetaryDriveAssetSpec spireSpec))
            {
                SpawnPolar(host, spireSpec, 219f, 165f, deckY, faceCenter: false, targetHeight: 5.8f, embed: 0.12f, yawOffset: 30f);
                SpawnPolar(host, spireSpec, 219f, -165f, deckY, faceCenter: false, targetHeight: 5.8f, embed: 0.12f, yawOffset: 120f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_data_cascade_fall", out PlanetaryDriveAssetSpec fallSpec))
            {
                SpawnPolar(host, fallSpec, 304f, 164f, abyssY, faceCenter: true, targetHeight: 24f, embed: 0.6f);
                SpawnPolar(host, fallSpec, 304f, -164f, abyssY, faceCenter: true, targetHeight: 24f, embed: 0.6f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_grass_fiber_blades", out PlanetaryDriveAssetSpec grassSpec))
            {
                ScatterArc(host, new[] { grassSpec }, 216f, 222f, 145f, 170f, 8, 40601, deckY, keepClear, 0.8f, 1.25f, 0.05f);
                ScatterArc(host, new[] { grassSpec }, 216f, 222f, -170f, -145f, 8, 40602, deckY, keepClear, 0.8f, 1.25f, 0.05f);
            }
        }

        /// <summary>
        /// Dresses the previously empty North &amp; South Middle Ring arcs (34..146 deg and 214..326 deg)
        /// with mirror arches, prism pillars, pedestals, quantum nodes, relays, and flora while keeping
        /// cardinal ramp mouths (82..98, 262..278) and center lane (R=224..256m) unobstructed.
        /// </summary>
        private static void DressMiddleRingArcs(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_MiddleRingArcs");
            if (host == null) return;

            float[][] arcRanges =
            {
                new[] { 38f, 76f },
                new[] { 104f, 142f },
                new[] { 218f, 256f },
                new[] { 284f, 322f }
            };

            PlanetaryDriveAssetSpec[] innerCycle =
            {
                s_specMirrorPillar,
                s_specQuantumNode,
                s_specPrismPedestal,
                s_specChronosRelay
            };
            PlanetaryDriveAssetSpec[] outerCycle =
            {
                s_specMirrorFrame,
                s_specFloatingShardObelisk,
                s_specMirrorPillar,
                s_specFiberLoom
            };

            for (int seg = 0; seg < arcRanges.Length; seg++)
            {
                float a0 = arcRanges[seg][0];
                float a1 = arcRanges[seg][1];
                const int steps = 4;
                for (int i = 0; i < steps; i++)
                {
                    float t = (i + 0.5f) / steps;
                    float ang = Mathf.Lerp(a0, a1, t);
                    PlanetaryDriveAssetSpec inSpec = innerCycle[(seg + i) % innerCycle.Length];
                    PlanetaryDriveAssetSpec outSpec = outerCycle[(seg + i) % outerCycle.Length];
                    float embedIn = inSpec.Id == s_specFloatingShardObelisk.Id ? 0f : 0.12f;
                    float embedOut = outSpec.Id == s_specFloatingShardObelisk.Id ? 0f : 0.14f;
                    SpawnPolar(host, inSpec, 219.5f, ang, deckY, faceCenter: true, targetHeight: inSpec.NominalHeightMeters, embed: embedIn);
                    SpawnPolar(host, outSpec, 260.5f, ang, deckY, faceCenter: true, targetHeight: outSpec.NominalHeightMeters, embed: embedOut);
                }
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> flora = NoZeroPhase4DriveAssetCatalog.GetMany(
                "nz_flower_prism_bloom",
                "nz_grass_fiber_blades");
            if (flora != null && flora.Count > 0)
            {
                ScatterArc(host, flora, 216f, 222f, 36f, 78f, 10, 40801, deckY, keepClear, 0.85f, 1.35f, 0.05f);
                ScatterArc(host, flora, 258f, 264f, 102f, 144f, 10, 40802, deckY, keepClear, 0.85f, 1.35f, 0.05f);
                ScatterArc(host, flora, 216f, 222f, 216f, 258f, 10, 40803, deckY, keepClear, 0.85f, 1.35f, 0.05f);
                ScatterArc(host, flora, 258f, 264f, 282f, 324f, 10, 40804, deckY, keepClear, 0.85f, 1.35f, 0.05f);
            }
        }

        /// <summary>
        /// Dresses the 4 Outer Ring cardinal ramp approaches (+/-18 deg around N/S/E/W, leaving
        /// +/-7 deg ramp mouths wide open) so transitions off the outer ring feel monumental.
        /// </summary>
        private static void DressOuterRingRampApproaches(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_OuterRingRampApproaches");
            if (host == null) return;

            float[] approaches = { -17f, -9f, 9f, 17f, 73f, 81f, 99f, 107f, 163f, 171f, 189f, 197f, -107f, -99f, -81f, -73f };
            PlanetaryDriveAssetSpec[] outerProps = { s_specMirrorFrame, s_specChronosRelay, s_specMirrorPillar, s_specMemoryCell };
            PlanetaryDriveAssetSpec[] innerProps = { s_specPrismPedestal, s_specQuantumNode, s_specChronosRelay, s_specFloatingShardObelisk };

            for (int i = 0; i < approaches.Length; i++)
            {
                float ang = approaches[i];
                PlanetaryDriveAssetSpec outSpec = outerProps[i % outerProps.Length];
                PlanetaryDriveAssetSpec inSpec = innerProps[i % innerProps.Length];
                SpawnPolar(host, outSpec, 439.5f, ang, deckY, faceCenter: true, targetHeight: outSpec.NominalHeightMeters, embed: 0.14f);
                SpawnPolar(host, inSpec, 394.0f, ang, deckY, faceCenter: true, targetHeight: inSpec.NominalHeightMeters, embed: inSpec.Id == s_specFloatingShardObelisk.Id ? 0f : 0.10f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> rimFlora = NoZeroPhase4DriveAssetCatalog.GetMany(
                "nz_flower_prism_bloom",
                "nz_grass_fiber_blades");
            if (rimFlora != null && rimFlora.Count > 0)
            {
                ScatterArc(host, rimFlora, 390f, 397f, -18f, -6f, 6, 40901, deckY, keepClear, 0.85f, 1.3f, 0.05f);
                ScatterArc(host, rimFlora, 390f, 397f, 6f, 18f, 6, 40902, deckY, keepClear, 0.85f, 1.3f, 0.05f);
                ScatterArc(host, rimFlora, 435f, 443f, 72f, 84f, 6, 40903, deckY, keepClear, 0.85f, 1.3f, 0.05f);
                ScatterArc(host, rimFlora, 435f, 443f, 96f, 108f, 6, 40904, deckY, keepClear, 0.85f, 1.3f, 0.05f);
                ScatterArc(host, rimFlora, 390f, 397f, 162f, 174f, 6, 40905, deckY, keepClear, 0.85f, 1.3f, 0.05f);
                ScatterArc(host, rimFlora, 390f, 397f, 186f, 198f, 6, 40906, deckY, keepClear, 0.85f, 1.3f, 0.05f);
                ScatterArc(host, rimFlora, 435f, 443f, -108f, -96f, 6, 40907, deckY, keepClear, 0.85f, 1.3f, 0.05f);
                ScatterArc(host, rimFlora, 435f, 443f, -84f, -72f, 6, 40908, deckY, keepClear, 0.85f, 1.3f, 0.05f);
            }
        }

        /// <summary>
        /// Distant scenic obsidian vaults, chrono-obelisks, floating shard obelisks, and mirror arches
        /// layered across the off-path concentric abyssal rings (tripled from 32 -> 96 props).
        /// </summary>
        private static void DressAbyssScenicRing(
            Transform root,
            Func<float, float, float> abyssY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Abyss_ScenicRing");
            if (host == null) return;

            var innerSpecs = new List<PlanetaryDriveAssetSpec>();
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_crystal_chrono_spire", out var spireSpec)) innerSpecs.Add(spireSpec);
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_cave_obsidian_vault", out var vaultSpec)) innerSpecs.Add(vaultSpec);
            innerSpecs.Add(s_specFloatingShardObelisk);
            innerSpecs.Add(s_specMirrorPillar);

            if (innerSpecs.Count > 0)
            {
                ScatterAbyssRing(
                    host, innerSpecs,
                    108f, 184f, 42, 40701, abyssY, keepClear,
                    heightScaleMin: 1.40f, heightScaleMax: 2.60f,
                    embedMeters: 1.8f, maxTiltDeg: 4.0f, minSpacing: 10.0f);
            }

            var outerSpecs = new List<PlanetaryDriveAssetSpec>();
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_crystal_chrono_spire", out var outerSpire)) outerSpecs.Add(outerSpire);
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_cave_obsidian_vault", out var outerVault)) outerSpecs.Add(outerVault);
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_tree_circuit_bonsai", out var outerTree)) outerSpecs.Add(outerTree);
            outerSpecs.Add(s_specFloatingShardObelisk);
            outerSpecs.Add(s_specMirrorFrame);

            if (outerSpecs.Count > 0)
            {
                ScatterAbyssRing(
                    host, outerSpecs,
                    286f, 372f, 54, 40702, abyssY, keepClear,
                    heightScaleMin: 1.45f, heightScaleMax: 2.65f,
                    embedMeters: 1.4f, maxTiltDeg: 3.5f, minSpacing: 12.0f);
            }
        }

        /// <summary>
        /// Outer Orbital Patrol Ring scatter dressing (R = 640..810m, Y = -2m) keeping the 4 cardinal
        /// patrol bridge mouths and the cruising centerline lane (R = 690..750m) unobstructed.
        /// </summary>
        private static void DressOuterOrbitalPatrolRing(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, float> abyssY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "OuterOrbitalPatrolRing_Dressed");
            if (host == null) return;

            var innerDeckSpecs = new List<PlanetaryDriveAssetSpec>
            {
                s_specMirrorFrame,
                s_specMirrorPillar,
                s_specChronosRelay,
                s_specMemoryCell,
                s_specFiberLoom
            };
            bool hasPatrolSpire = NoZeroPhase4DriveAssetCatalog.TryGet("nz_crystal_chrono_spire", out var patrolSpire);
            if (hasPatrolSpire)
                innerDeckSpecs.Add(patrolSpire);
            bool hasPatrolTree = NoZeroPhase4DriveAssetCatalog.TryGet("nz_tree_circuit_bonsai", out var patrolTree);
            if (hasPatrolTree)
                innerDeckSpecs.Add(patrolTree);

            ScatterAbyssRing(
                host, innerDeckSpecs,
                640f, 686f, 28, 40951, deckY, keepClear,
                heightScaleMin: 0.90f, heightScaleMax: 1.35f,
                embedMeters: 0.14f, maxTiltDeg: 0f, minSpacing: 22.0f);

            var outerDeckSpecs = new List<PlanetaryDriveAssetSpec>
            {
                s_specMirrorFrame,
                s_specMirrorPillar,
                s_specPrismPedestal,
                s_specQuantumNode,
                s_specChronosRelay
            };
            if (hasPatrolSpire) outerDeckSpecs.Add(patrolSpire);
            if (hasPatrolTree) outerDeckSpecs.Add(patrolTree);

            ScatterAbyssRing(
                host, outerDeckSpecs,
                754f, 810f, 36, 40952, deckY, keepClear,
                heightScaleMin: 0.95f, heightScaleMax: 1.45f,
                embedMeters: 0.14f, maxTiltDeg: 0f, minSpacing: 22.0f);

            IReadOnlyList<PlanetaryDriveAssetSpec> patrolFlora = NoZeroPhase4DriveAssetCatalog.GetMany(
                "nz_flower_prism_bloom",
                "nz_grass_fiber_blades");
            if (patrolFlora != null && patrolFlora.Count > 0)
            {
                float[][] arcQuadrants =
                {
                    new[] { 12f, 78f },
                    new[] { 102f, 168f },
                    new[] { 192f, 258f },
                    new[] { 282f, 348f }
                };
                for (int q = 0; q < arcQuadrants.Length; q++)
                {
                    ScatterArc(host, patrolFlora, 640f, 654f, arcQuadrants[q][0], arcQuadrants[q][1], 6, 40961 + q, deckY, keepClear, 0.85f, 1.35f, 0.05f, minSpacing: 6.0f);
                    ScatterArc(host, patrolFlora, 794f, 810f, arcQuadrants[q][0], arcQuadrants[q][1], 6, 40971 + q, deckY, keepClear, 0.85f, 1.40f, 0.05f, minSpacing: 6.0f);
                }
            }

            var abyssRimSpecs = new List<PlanetaryDriveAssetSpec> { s_specFloatingShardObelisk };
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_cave_obsidian_vault", out var rimVault))
                abyssRimSpecs.Add(rimVault);
            if (hasPatrolSpire) abyssRimSpecs.Add(patrolSpire);

            ScatterAbyssRing(
                host, abyssRimSpecs,
                845f, 885f, 12, 40981, abyssY, keepClear,
                heightScaleMin: 1.50f, heightScaleMax: 2.50f,
                embedMeters: 1.6f, maxTiltDeg: 3.5f, minSpacing: 32.0f);
        }

        private static int ScatterAbyssRing(
            Transform parent,
            IReadOnlyList<PlanetaryDriveAssetSpec> specs,
            float minRadius,
            float maxRadius,
            int count,
            int seed,
            Func<float, float, float> sampleY,
            Func<float, float, bool> keepClear,
            float heightScaleMin,
            float heightScaleMax,
            float embedMeters,
            float maxTiltDeg,
            float minSpacing)
        {
            if (parent == null || specs == null || specs.Count == 0 || count <= 0)
                return 0;

            float rMinSq = minRadius * minRadius;
            float rMaxSq = maxRadius * maxRadius;
            float minSpacingSq = minSpacing * minSpacing;
            var placed = new List<Vector2>();
            PlanetaryDriveKitDresserBase.CollectExistingSpawnPositions(parent, placed);

            var rng = new System.Random(seed);
            int spawned = 0;
            int maxAttempts = count * 16;
            for (int attempt = 0; attempt < maxAttempts && spawned < count; attempt++)
            {
                float r = Mathf.Sqrt(rMinSq + (rMaxSq - rMinSq) * (float)rng.NextDouble());
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float x = Mathf.Cos(ang) * r;
                float z = Mathf.Sin(ang) * r;
                if (keepClear != null && keepClear(x, z))
                    continue;
                if (PlanetaryDriveKitDresserBase.IsTooCloseToAny(x, z, placed, minSpacingSq))
                    continue;

                PlanetaryDriveAssetSpec spec = specs[rng.Next(specs.Count)];
                float hMul = heightScaleMin + (heightScaleMax - heightScaleMin) * (float)rng.NextDouble();
                float yaw = (float)rng.NextDouble() * 360f;
                float pitch = maxTiltDeg > 0f ? ((float)rng.NextDouble() * 2f - 1f) * maxTiltDeg : 0f;
                float roll = maxTiltDeg > 0f ? ((float)rng.NextDouble() * 2f - 1f) * maxTiltDeg : 0f;
                GameObject go = PlanetaryDriveKitDresserBase.SpawnFitted(
                    parent, spec, x, z, sampleY, yaw,
                    spec.NominalHeightMeters * hMul, embedMeters: embedMeters,
                    pitchDeg: pitch, rollDeg: roll, emissiveClamp: DefaultEmissiveClamp);
                if (go != null)
                {
                    EnsureCustomNoZeroMaterialsSafe(go, spec);
                    placed.Add(new Vector2(x, z));
                    spawned++;
                }
            }
            return spawned;
        }

        private static Transform EnsureSubGroup(Transform parent, string name)
        {
            return PlanetaryDriveKitDresserBase.EnsureChildRoot(parent, name, out _);
        }

        private static GameObject SpawnPolar(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float radius,
            float angleDeg,
            Func<float, float, float> sampleY,
            bool faceCenter,
            float targetHeight,
            float embed,
            float yawOffset = 0f)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float x = Mathf.Cos(rad) * radius;
            float z = Mathf.Sin(rad) * radius;
            if (IsNearBlockingPoint(x, z))
                return null;

            float yaw = faceCenter
                ? Mathf.Atan2(-x, -z) * Mathf.Rad2Deg + yawOffset
                : angleDeg + yawOffset;

            GameObject go = PlanetaryDriveKitDresserBase.SpawnFitted(
                parent,
                spec,
                x,
                z,
                sampleY,
                yaw,
                targetHeight,
                embedMeters: embed,
                emissiveClamp: DefaultEmissiveClamp);
            if (go != null)
                EnsureCustomNoZeroMaterialsSafe(go, spec);
            return go;
        }

        private static void EnsureCustomNoZeroMaterialsSafe(GameObject go, PlanetaryDriveAssetSpec spec)
        {
            if (go == null || string.IsNullOrEmpty(spec.ResourcePath))
                return;
            if (!spec.ResourcePath.StartsWith("Models/NoZero/", StringComparison.OrdinalIgnoreCase))
                return;

            if (s_noZeroObsidianFallbackMat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                    ?? Shader.Find("Standard");
                s_noZeroObsidianFallbackMat = new Material(shader) { name = "MAT_NoZero_CustomFallback" };
                if (s_noZeroObsidianFallbackMat.HasProperty("_BaseColor"))
                    s_noZeroObsidianFallbackMat.SetColor("_BaseColor", new Color(0.16f, 0.16f, 0.24f, 1f));
                if (s_noZeroObsidianFallbackMat.HasProperty("_Metallic"))
                    s_noZeroObsidianFallbackMat.SetFloat("_Metallic", 0.72f);
                if (s_noZeroObsidianFallbackMat.HasProperty("_Smoothness"))
                    s_noZeroObsidianFallbackMat.SetFloat("_Smoothness", 0.68f);
            }

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer ren = renderers[r];
                if (ren == null) continue;
                Material[] mats = ren.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    ren.sharedMaterial = s_noZeroObsidianFallbackMat;
                    continue;
                }
                bool dirty = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || mat.shader == null || !mat.shader.isSupported
                        || string.Equals(mat.shader.name, "Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
                    {
                        mats[m] = s_noZeroObsidianFallbackMat;
                        dirty = true;
                    }
                }
                if (dirty) ren.sharedMaterials = mats;
            }
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(go, spec.Id);
        }

        private static void ScatterArc(
            Transform parent,
            IReadOnlyList<PlanetaryDriveAssetSpec> specs,
            float minRadius,
            float maxRadius,
            float minAngleDeg,
            float maxAngleDeg,
            int count,
            int seed,
            Func<float, float, float> sampleY,
            Func<float, float, bool> keepClear,
            float heightScaleMin,
            float heightScaleMax,
            float embedMeters,
            float minSpacing = PlanetaryDriveKitDresserBase.DefaultScatterMinSpacing)
        {
            if (parent == null || specs == null || specs.Count == 0 || count <= 0)
                return;

            float safeSpacing = (float.IsNaN(minSpacing) || float.IsInfinity(minSpacing))
                ? PlanetaryDriveKitDresserBase.DefaultScatterMinSpacing
                : Mathf.Max(0f, minSpacing);
            float minSpacingSq = safeSpacing * safeSpacing;

            List<Vector2> placedPositions = null;
            if (safeSpacing > 0f)
            {
                placedPositions = new List<Vector2>();
                PlanetaryDriveKitDresserBase.CollectExistingSpawnPositions(parent, placedPositions);
            }

            var rng = new System.Random(seed);
            int spawned = 0;
            int maxAttempts = count > int.MaxValue / 12 ? count : count * 12;
            for (int attempt = 0; attempt < maxAttempts && spawned < count; attempt++)
            {
                float r = minRadius + (maxRadius - minRadius) * (float)rng.NextDouble();
                float angDeg = minAngleDeg + (maxAngleDeg - minAngleDeg) * (float)rng.NextDouble();
                float angRad = angDeg * Mathf.Deg2Rad;
                float x = Mathf.Cos(angRad) * r;
                float z = Mathf.Sin(angRad) * r;
                if (keepClear != null && keepClear(x, z))
                    continue;

                if (placedPositions != null &&
                    PlanetaryDriveKitDresserBase.IsTooCloseToAny(x, z, placedPositions, minSpacingSq))
                {
                    continue;
                }

                PlanetaryDriveAssetSpec spec = specs[rng.Next(specs.Count)];
                float hMul = heightScaleMin + (heightScaleMax - heightScaleMin) * (float)rng.NextDouble();
                float yaw = (float)rng.NextDouble() * 360f;
                GameObject go = PlanetaryDriveKitDresserBase.SpawnFitted(
                    parent,
                    spec,
                    x,
                    z,
                    sampleY,
                    yaw,
                    spec.NominalHeightMeters * hMul,
                    embedMeters: embedMeters,
                    emissiveClamp: DefaultEmissiveClamp);
                if (go != null)
                {
                    spawned++;
                    if (placedPositions != null)
                        placedPositions.Add(new Vector2(x, z));
                }
            }
        }

        private static float SampleDeckOrAbyssY(float x, float z)
        {
            float walkableY = NoZeroWorldData.SampleWalkableFloorY(x, z, out bool walkable);
            return walkable ? walkableY : NoZeroTerrainSculptRules.SampleTerrainSculptedY(x, z);
        }

        private static bool IsKeepClear(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);

            // Keep central boss arena completely unobstructed
            if (r < ArenaClearRadius)
                return true;

            // Keep central cardinal ramp, golden bridge, and outer patrol bridge corridors unobstructed
            float ax = Mathf.Abs(x);
            float az = Mathf.Abs(z);
            float rampPad = NoZeroWorldData.RampHalfWidth + 4.5f;
            if (r <= NoZeroWorldData.PatrolRingInnerRadius + 16f && (ax < rampPad || az < rampPad))
                return true;
            if (r >= NoZeroWorldData.PatrolRingInnerRadius - 4f && r <= NoZeroWorldData.PatrolRingOuterRadius + 4f && (ax < rampPad + 6f || az < rampPad + 6f))
                return true;

            // Keep primary walkable centerlines on Middle Ring, Outer Ring, and 4th Patrol Ring clear
            if (r > 224f && r < 256f)
                return true;
            if (r > 401f && r < 433f)
                return true;
            if (r > 690f && r < 750f)
                return true;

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

            var list = new List<KeepClearPoint>(128);

            // Default player spawn (Memory Dock SW)
            list.Add(new KeepClearPoint(NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ, 16f));

            // All world slots ([F] interactables, checkpoints, chests, NPCs, shrines, monuments)
            List<NoZeroAssetSlotSpec> slots = NoZeroWorldData.GetWorldAssetSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                NoZeroAssetSlotSpec s = slots[i];
                if (s == null) continue;
                float radius = s.IsInteractable ? Mathf.Max(8.5f, s.InteractRadiusMeters + 3.5f) : 6.0f;
                list.Add(new KeepClearPoint(s.PosX, s.PosZ, radius));
            }

            // All 6 Lore Shrines
            List<HabitatLoreShrineDef> shrines = NoZeroWorldData.GetLoreShrines();
            for (int i = 0; i < shrines.Count; i++)
            {
                HabitatLoreShrineDef sh = shrines[i];
                if (sh == null) continue;
                list.Add(new KeepClearPoint(sh.PosX, sh.PosZ, 8.5f));
            }

            // All enemy spawns (mobs, mini-boss, final boss)
            List<NoZeroEnemySpawnSpec> spawns = NoZeroWorldData.GetEnemySpawns();
            for (int i = 0; i < spawns.Count; i++)
            {
                NoZeroEnemySpawnSpec sp = spawns[i];
                if (sp == null) continue;
                float radius = (sp.IsFinalBoss || sp.IsMiniBoss) ? 16f : 7.5f;
                list.Add(new KeepClearPoint(sp.PosX, sp.PosZ, radius));
            }

            s_keepClearPoints = list.ToArray();
        }
    }
}
