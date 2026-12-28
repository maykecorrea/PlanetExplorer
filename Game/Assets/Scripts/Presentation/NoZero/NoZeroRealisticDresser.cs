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
            DressAbyssScenicRing(root, abyssY, keepClear);
        }

        /// <summary>
        /// Central Sanctuary (R = 0..72m, Y = +22m).
        /// Boss arena (R &lt;= 56m) stays 100% clear; monumental framing sits on diagonal outer rim.
        /// </summary>
        private static void DressCentralSanctuary(Transform root, Func<float, float, float> deckY)
        {
            Transform host = EnsureSubGroup(root, "Habitat_CentralSanctuary");
            if (host == null) return;

            // Flanking Metronome ring gates framing the northern sanctuary horizon behind the boss altar
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_boss_metronome_ring_gate", out PlanetaryDriveAssetSpec gateSpec))
            {
                SpawnPolar(host, gateSpec, 65.5f, 58f, deckY, faceCenter: true, targetHeight: 15.0f, embed: 0.25f);
                SpawnPolar(host, gateSpec, 65.5f, 122f, deckY, faceCenter: true, targetHeight: 15.0f, embed: 0.25f);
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
            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_crystal_chrono_spire", out PlanetaryDriveAssetSpec spireSpec))
            {
                float[] spireAngles = { 66f, 114f, 246f, 294f };
                for (int i = 0; i < spireAngles.Length; i++)
                {
                    SpawnPolar(host, spireSpec, 67.5f, spireAngles[i], deckY, faceCenter: false, targetHeight: 6.2f, embed: 0.12f, yawOffset: i * 57f);
                }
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

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_portal_cyan", out PlanetaryDriveAssetSpec portalSpec))
            {
                SpawnPolar(host, portalSpec, 394f, -118f, deckY, faceCenter: true, targetHeight: 7.4f, embed: 0.14f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_shield_generator", out PlanetaryDriveAssetSpec shieldSpec))
            {
                SpawnPolar(host, shieldSpec, 395f, -150f, deckY, faceCenter: true, targetHeight: 5.4f, embed: 0.12f);
                SpawnPolar(host, shieldSpec, 439f, -120f, deckY, faceCenter: true, targetHeight: 5.4f, embed: 0.12f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_tree_circuit_bonsai", out PlanetaryDriveAssetSpec treeSpec))
            {
                float[] angles = { -160f, -148f, -124f, -112f };
                for (int i = 0; i < angles.Length; i++)
                    SpawnPolar(host, treeSpec, 394f, angles[i], deckY, faceCenter: false, targetHeight: 5.8f + (i % 2) * 1.2f, embed: 0.12f, yawOffset: i * 67f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_grass_fiber_blades", out PlanetaryDriveAssetSpec grassSpec))
            {
                ScatterArc(host, new[] { grassSpec }, 389f, 395f, -162f, -108f, 12, 40401, deckY, keepClear, 0.8f, 1.25f, 0.05f);
            }
        }

        /// <summary>
        /// 11:00 Loop Residential District (NW Outer Ring, centered around -300, 295, Y = 0m).
        /// </summary>
        private static void DressLoop1100District(
            Transform root,
            Func<float, float, float> deckY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Habitat_Loop1100District");
            if (host == null) return;

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_blast_gate", out PlanetaryDriveAssetSpec blastSpec))
            {
                SpawnPolar(host, blastSpec, 439f, 118f, deckY, faceCenter: true, targetHeight: 8.6f, embed: 0.16f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_portal_cyan", out PlanetaryDriveAssetSpec portalSpec))
            {
                SpawnPolar(host, portalSpec, 395f, 154f, deckY, faceCenter: true, targetHeight: 7.4f, embed: 0.14f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_scifi_shield_generator", out PlanetaryDriveAssetSpec shieldSpec))
            {
                SpawnPolar(host, shieldSpec, 395f, 120f, deckY, faceCenter: true, targetHeight: 5.4f, embed: 0.12f);
                SpawnPolar(host, shieldSpec, 439f, 152f, deckY, faceCenter: true, targetHeight: 5.4f, embed: 0.12f);
            }

            if (NoZeroPhase4DriveAssetCatalog.TryGet("nz_tree_circuit_bonsai", out PlanetaryDriveAssetSpec treeSpec))
            {
                float[] angles = { 112f, 126f, 146f, 160f };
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
        /// Distant scenic obsidian vaults, crystal spires, and fiber flora scattered around
        /// the off-path concentric abyssal rings between walkable decks.
        /// </summary>
        private static void DressAbyssScenicRing(
            Transform root,
            Func<float, float, float> abyssY,
            Func<float, float, bool> keepClear)
        {
            Transform host = EnsureSubGroup(root, "Abyss_ScenicRing");
            if (host == null) return;

            IReadOnlyList<PlanetaryDriveAssetSpec> abyssSpires = NoZeroPhase4DriveAssetCatalog.GetMany(
                "nz_crystal_chrono_spire",
                "nz_cave_obsidian_vault");
            if (abyssSpires != null && abyssSpires.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host,
                    abyssSpires,
                    0f,
                    0f,
                    118f,
                    174f,
                    14,
                    40701,
                    abyssY,
                    keepClear,
                    heightScaleMin: 1.35f,
                    heightScaleMax: 2.35f,
                    embedMeters: 1.4f,
                    maxTiltDeg: 4f);
            }

            IReadOnlyList<PlanetaryDriveAssetSpec> outerRimSpires = NoZeroPhase4DriveAssetCatalog.GetMany(
                "nz_crystal_chrono_spire",
                "nz_tree_circuit_bonsai");
            if (outerRimSpires != null && outerRimSpires.Count > 0)
            {
                PlanetaryDriveKitDresserBase.ScatterRing(
                    host,
                    outerRimSpires,
                    0f,
                    0f,
                    294f,
                    362f,
                    18,
                    40702,
                    abyssY,
                    keepClear,
                    heightScaleMin: 1.4f,
                    heightScaleMax: 2.4f,
                    embedMeters: 0.9f,
                    maxTiltDeg: 3f);
            }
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

            // Keep central cardinal ramp & golden bridge corridors unobstructed
            float ax = Mathf.Abs(x);
            float az = Mathf.Abs(z);
            float rampPad = NoZeroWorldData.RampHalfWidth + 4.5f;
            if (r <= NoZeroWorldData.OuterRingInnerRadius + 8f && (ax < rampPad || az < rampPad))
                return true;

            // Keep primary walkable centerlines on Middle Ring & Outer Ring clear
            if (r > 224f && r < 256f)
                return true;
            if (r > 401f && r < 433f)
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
