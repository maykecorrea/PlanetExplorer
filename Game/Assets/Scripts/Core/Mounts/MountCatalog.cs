using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PlanetDiscover.Core.Mounts
{
    public enum MountArchetype
    {
        HoverVehicle = 0,
        BioCyberCreature = 1
    }

    public enum MountTravelMode
    {
        GroundHover = 0,
        Flight = 1
    }

    public sealed class MountDefinition
    {
        public string Id { get; }
        public string NameKey { get; }
        public string FallbackNamePt { get; }
        public string FallbackNameEn { get; }
        public string RoleKey { get; }
        public MountArchetype Archetype { get; }
        public bool IsAirSpecialist { get; }
        public float GroundSpeedMetersPerSec { get; }
        public float FlightSpeedMetersPerSec { get; }
        public float GroundHoverHeightMeters { get; }
        public float FlightAltitudeMeters { get; }
        public float MaxTiltDegrees { get; }
        public float TransitionSeconds { get; }
        public string ModelResourcePath { get; }
        public string FallbackModelResourcePath { get; }
        public float FallbackModelScale { get; }
        public float SeatOffsetY { get; }
        public float SeatOffsetZ { get; }
        public float SeatYawOffsetDegrees { get; }
        public string IconResourcePath { get; }
        public bool HasWings { get; }

        public MountDefinition(
            string id,
            string nameKey,
            string fallbackNamePt,
            string fallbackNameEn,
            string roleKey,
            MountArchetype archetype,
            bool isAirSpecialist,
            float groundSpeedMetersPerSec,
            float flightSpeedMetersPerSec,
            float groundHoverHeightMeters,
            float flightAltitudeMeters,
            float maxTiltDegrees,
            float transitionSeconds,
            string modelResourcePath,
            string fallbackModelResourcePath,
            float fallbackModelScale,
            float seatOffsetY,
            float seatOffsetZ,
            float seatYawOffsetDegrees,
            string iconResourcePath)
            : this(
                id,
                nameKey,
                fallbackNamePt,
                fallbackNameEn,
                roleKey,
                archetype,
                isAirSpecialist,
                groundSpeedMetersPerSec,
                flightSpeedMetersPerSec,
                groundHoverHeightMeters,
                flightAltitudeMeters,
                maxTiltDegrees,
                transitionSeconds,
                modelResourcePath,
                fallbackModelResourcePath,
                fallbackModelScale,
                seatOffsetY,
                seatOffsetZ,
                seatYawOffsetDegrees,
                iconResourcePath,
                hasWings: false)
        {
        }

        public MountDefinition(
            string id,
            string nameKey,
            string fallbackNamePt,
            string fallbackNameEn,
            string roleKey,
            MountArchetype archetype,
            bool isAirSpecialist,
            float groundSpeedMetersPerSec,
            float flightSpeedMetersPerSec,
            float groundHoverHeightMeters,
            float flightAltitudeMeters,
            float maxTiltDegrees,
            float transitionSeconds,
            string modelResourcePath,
            string fallbackModelResourcePath,
            float fallbackModelScale,
            float seatOffsetY,
            float seatOffsetZ,
            float seatYawOffsetDegrees,
            string iconResourcePath,
            bool hasWings)
        {
            Id = id ?? string.Empty;
            NameKey = nameKey ?? string.Empty;
            FallbackNamePt = fallbackNamePt ?? string.Empty;
            FallbackNameEn = fallbackNameEn ?? string.Empty;
            RoleKey = roleKey ?? string.Empty;
            Archetype = archetype;
            IsAirSpecialist = isAirSpecialist;
            GroundSpeedMetersPerSec = groundSpeedMetersPerSec;
            FlightSpeedMetersPerSec = flightSpeedMetersPerSec;
            GroundHoverHeightMeters = groundHoverHeightMeters;
            FlightAltitudeMeters = flightAltitudeMeters;
            MaxTiltDegrees = maxTiltDegrees;
            TransitionSeconds = transitionSeconds;
            ModelResourcePath = modelResourcePath ?? string.Empty;
            FallbackModelResourcePath = fallbackModelResourcePath ?? string.Empty;
            FallbackModelScale = fallbackModelScale;
            SeatOffsetY = seatOffsetY;
            SeatOffsetZ = seatOffsetZ;
            SeatYawOffsetDegrees = seatYawOffsetDegrees;
            IconResourcePath = iconResourcePath ?? string.Empty;
            HasWings = hasWings;
        }
    }

    public static class MountCatalog
    {
        public const string DefaultStarterMountId = "mount_anu_zephyr_speeder";

        // All 24 unique Google Drive 3D mounts (5.zip & 8.zip deduplicated; +10 added from Drive).
        private static readonly MountDefinition[] DefinitionsArray =
        {
            new MountDefinition(
                id: "mount_anu_zephyr_speeder",
                nameKey: "mount.name.zephyr",
                fallbackNamePt: "Zéfiro",
                fallbackNameEn: "Zephyr Speeder",
                roleKey: "mount.role.ground_vehicle",
                archetype: MountArchetype.HoverVehicle,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 24f,
                flightSpeedMetersPerSec: 13f,
                groundHoverHeightMeters: 0.55f,
                flightAltitudeMeters: 6.5f,
                maxTiltDegrees: 7.5f,
                transitionSeconds: 0.75f,
                modelResourcePath: "Models/Mounts/mount_anu_zephyr_speeder",
                fallbackModelResourcePath: "Models/AureaNexo/Vehicles/vehicle_diplomatic_gondola",
                fallbackModelScale: 0.65f,
                seatOffsetY: 0.910f,
                seatOffsetZ: -0.480f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_anu_zephyr_speeder",
                hasWings: false),

            new MountDefinition(
                id: "mount_anu_khor_lupine",
                nameKey: "mount.name.khor_lupine",
                fallbackNamePt: "Khor-Lupino",
                fallbackNameEn: "Khor-Lupine",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 23f,
                flightSpeedMetersPerSec: 12f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 5.8f,
                maxTiltDegrees: 11f,
                transitionSeconds: 0.70f,
                modelResourcePath: "Models/Mounts/mount_anu_khor_lupine",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.15f,
                seatOffsetY: 1.616f,
                seatOffsetZ: -0.050f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_anu_khor_lupine",
                hasWings: false),

            new MountDefinition(
                id: "mount_anu_solaris_skiff",
                nameKey: "mount.name.solaris_skiff",
                fallbackNamePt: "Solaris Skiff",
                fallbackNameEn: "Solaris Skiff",
                roleKey: "mount.role.air_vehicle",
                archetype: MountArchetype.HoverVehicle,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 12f,
                flightSpeedMetersPerSec: 26f,
                groundHoverHeightMeters: 0.70f,
                flightAltitudeMeters: 9.8f,
                maxTiltDegrees: 10f,
                transitionSeconds: 0.65f,
                modelResourcePath: "Models/Mounts/mount_anu_solaris_skiff",
                fallbackModelResourcePath: "Models/Pets/pet_t3_caca_valquiria",
                fallbackModelScale: 2.20f,
                seatOffsetY: 0.840f,
                seatOffsetZ: -0.170f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_anu_solaris_skiff",
                hasWings: true),

            new MountDefinition(
                id: "mount_anu_draco_seraph",
                nameKey: "mount.name.draco_seraph",
                fallbackNamePt: "Draco-Serafim",
                fallbackNameEn: "Draco-Seraph",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 12f,
                flightSpeedMetersPerSec: 25f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 10.5f,
                maxTiltDegrees: 20f,
                transitionSeconds: 0.80f,
                modelResourcePath: "Models/Mounts/mount_anu_draco_seraph",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 1.05f,
                seatOffsetY: 1.545f,
                seatOffsetZ: 0.250f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_anu_draco_seraph",
                hasWings: true),

            new MountDefinition(
                id: "mount_nebula_pegasus",
                nameKey: "mount.name.nebula_pegasus",
                fallbackNamePt: "Pégaso Nebular",
                fallbackNameEn: "Nebula Pegasus",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 13f,
                flightSpeedMetersPerSec: 27f,
                groundHoverHeightMeters: 0.35f,
                flightAltitudeMeters: 11.0f,
                maxTiltDegrees: 21f,
                transitionSeconds: 0.72f,
                modelResourcePath: "Models/Mounts/mount_nebula_pegasus",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 2.049f,
                seatOffsetZ: 0.280f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_nebula_pegasus",
                hasWings: true),

            new MountDefinition(
                id: "mount_chrono_prism_steed",
                nameKey: "mount.name.chrono_prism_steed",
                fallbackNamePt: "Corcel Crono-Prisma",
                fallbackNameEn: "Chrono-Prism Steed",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 25f,
                flightSpeedMetersPerSec: 15f,
                groundHoverHeightMeters: 0.10f,
                flightAltitudeMeters: 7.0f,
                maxTiltDegrees: 13f,
                transitionSeconds: 0.68f,
                modelResourcePath: "Models/Mounts/mount_chrono_prism_steed",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.15f,
                seatOffsetY: 2.432f,
                seatOffsetZ: -0.120f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_chrono_prism_steed",
                hasWings: false),

            new MountDefinition(
                id: "mount_mycelium_stag",
                nameKey: "mount.name.mycelium_stag",
                fallbackNamePt: "Cervo Micélio",
                fallbackNameEn: "Mycelium Stag",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 22f,
                flightSpeedMetersPerSec: 13f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 6.2f,
                maxTiltDegrees: 12f,
                transitionSeconds: 0.76f,
                modelResourcePath: "Models/Mounts/mount_mycelium_stag",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.10f,
                seatOffsetY: 2.123f,
                seatOffsetZ: -0.220f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_mycelium_stag",
                hasWings: false),

            new MountDefinition(
                id: "mount_solar_comet_steed",
                nameKey: "mount.name.solar_comet_steed",
                fallbackNamePt: "Corcel Cometa Solar",
                fallbackNameEn: "Solar Comet Steed",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 18f,
                flightSpeedMetersPerSec: 28f,
                groundHoverHeightMeters: 0.55f,
                flightAltitudeMeters: 10.2f,
                maxTiltDegrees: 23f,
                transitionSeconds: 0.60f,
                modelResourcePath: "Models/Mounts/mount_solar_comet_steed",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 1.319f,
                seatOffsetZ: 0.380f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_solar_comet_steed",
                hasWings: false),

            new MountDefinition(
                id: "mount_void_prism_drill",
                nameKey: "mount.name.void_prism_drill",
                fallbackNamePt: "Broca Prisma do Vazio",
                fallbackNameEn: "Void-Prism Drill",
                roleKey: "mount.role.air_vehicle",
                archetype: MountArchetype.HoverVehicle,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 15f,
                flightSpeedMetersPerSec: 29f,
                groundHoverHeightMeters: 0.80f,
                flightAltitudeMeters: 11.5f,
                maxTiltDegrees: 9f,
                transitionSeconds: 0.58f,
                modelResourcePath: "Models/Mounts/mount_void_prism_drill",
                fallbackModelResourcePath: "Models/Pets/pet_t3_caca_valquiria",
                fallbackModelScale: 2.00f,
                seatOffsetY: 1.770f,
                seatOffsetZ: -0.125f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_void_prism_drill",
                hasWings: false),

            new MountDefinition(
                id: "mount_eclipse_strider",
                nameKey: "mount.name.eclipse_strider",
                fallbackNamePt: "Andarilho do Eclipse",
                fallbackNameEn: "Eclipse Strider",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 26f,
                flightSpeedMetersPerSec: 16f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 7.4f,
                maxTiltDegrees: 15f,
                transitionSeconds: 0.66f,
                modelResourcePath: "Models/Mounts/mount_eclipse_strider",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.20f,
                seatOffsetY: 1.946f,
                seatOffsetZ: 0.250f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_eclipse_strider",
                hasWings: false),

            new MountDefinition(
                id: "mount_spectral_aurora_steed",
                nameKey: "mount.name.spectral_aurora_steed",
                fallbackNamePt: "Corcel Aurora Espectral",
                fallbackNameEn: "Spectral Aurora Steed",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 24f,
                flightSpeedMetersPerSec: 18f,
                groundHoverHeightMeters: 0.28f,
                flightAltitudeMeters: 8.2f,
                maxTiltDegrees: 14f,
                transitionSeconds: 0.70f,
                modelResourcePath: "Models/Mounts/mount_spectral_aurora_steed",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.10f,
                seatOffsetY: 2.016f,
                seatOffsetZ: 0.140f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_spectral_aurora_steed",
                hasWings: false),

            new MountDefinition(
                id: "mount_cosmic_macaw",
                nameKey: "mount.name.cosmic_macaw",
                fallbackNamePt: "Arara Cósmica",
                fallbackNameEn: "Cosmic Macaw",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 11f,
                flightSpeedMetersPerSec: 27f,
                groundHoverHeightMeters: 0.35f,
                flightAltitudeMeters: 12.0f,
                maxTiltDegrees: 25f,
                transitionSeconds: 0.62f,
                modelResourcePath: "Models/Mounts/mount_cosmic_macaw",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 1.160f,
                seatOffsetZ: 0.200f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_cosmic_macaw",
                hasWings: true),

            new MountDefinition(
                id: "mount_capy_serafim",
                nameKey: "mount.name.capy_serafim",
                fallbackNamePt: "Capy-Serafim",
                fallbackNameEn: "Capy-Seraph",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 16f,
                flightSpeedMetersPerSec: 23f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 9.2f,
                maxTiltDegrees: 17f,
                transitionSeconds: 0.78f,
                modelResourcePath: "Models/Mounts/mount_capy_serafim",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.05f,
                seatOffsetY: 2.092f,
                seatOffsetZ: 0.200f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_capy_serafim",
                hasWings: true),

            new MountDefinition(
                id: "mount_astral_siren_leviathan",
                nameKey: "mount.name.astral_siren_leviathan",
                fallbackNamePt: "Leviatã Sereia Astral",
                fallbackNameEn: "Astral Siren Leviathan",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 14f,
                flightSpeedMetersPerSec: 26f,
                groundHoverHeightMeters: 0.50f,
                flightAltitudeMeters: 10.8f,
                maxTiltDegrees: 19f,
                transitionSeconds: 0.74f,
                modelResourcePath: "Models/Mounts/mount_astral_siren_leviathan",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 2.825f,
                seatOffsetZ: -0.350f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_astral_siren_leviathan",
                hasWings: false),

            new MountDefinition(
                id: "mount_amethyst_wyvern",
                nameKey: "mount.name.amethyst_wyvern",
                fallbackNamePt: "Wyvern Ametista",
                fallbackNameEn: "Amethyst Wyvern",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 13f,
                flightSpeedMetersPerSec: 26f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 10.8f,
                maxTiltDegrees: 20f,
                transitionSeconds: 0.72f,
                modelResourcePath: "Models/Mounts/mount_amethyst_wyvern",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 1.202f,
                seatOffsetZ: 0.530f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_amethyst_wyvern",
                hasWings: true),

            new MountDefinition(
                id: "mount_crystal_rhino",
                nameKey: "mount.name.crystal_rhino",
                fallbackNamePt: "Rinoceronte de Cristal",
                fallbackNameEn: "Crystal Behemoth",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 23f,
                flightSpeedMetersPerSec: 14f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 6.2f,
                maxTiltDegrees: 11f,
                transitionSeconds: 0.76f,
                modelResourcePath: "Models/Mounts/mount_crystal_rhino",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.15f,
                seatOffsetY: 1.889f,
                seatOffsetZ: 0.144f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_crystal_rhino",
                hasWings: false),

            new MountDefinition(
                id: "mount_abyssal_eel_serpent",
                nameKey: "mount.name.abyssal_eel_serpent",
                fallbackNamePt: "Serpente Abissal",
                fallbackNameEn: "Abyssal Leviathan",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 14f,
                flightSpeedMetersPerSec: 27f,
                groundHoverHeightMeters: 0.45f,
                flightAltitudeMeters: 10.5f,
                maxTiltDegrees: 19f,
                transitionSeconds: 0.70f,
                modelResourcePath: "Models/Mounts/mount_abyssal_eel_serpent",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 1.022f,
                seatOffsetZ: 0.509f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_abyssal_eel_serpent",
                hasWings: false),

            new MountDefinition(
                id: "mount_celestial_quadwing_dragon",
                nameKey: "mount.name.celestial_quadwing_dragon",
                fallbackNamePt: "Dragão Quadriasa",
                fallbackNameEn: "Quadwing Celestial",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 13f,
                flightSpeedMetersPerSec: 28f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 11.8f,
                maxTiltDegrees: 21f,
                transitionSeconds: 0.72f,
                modelResourcePath: "Models/Mounts/mount_celestial_quadwing_dragon",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 1.204f,
                seatOffsetZ: 0.484f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_celestial_quadwing_dragon",
                hasWings: true),

            new MountDefinition(
                id: "mount_chitin_stalker",
                nameKey: "mount.name.chitin_stalker",
                fallbackNamePt: "Perseguidor Quitinoso",
                fallbackNameEn: "Chitin Stalker",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 25f,
                flightSpeedMetersPerSec: 14f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 6.4f,
                maxTiltDegrees: 13f,
                transitionSeconds: 0.66f,
                modelResourcePath: "Models/Mounts/mount_chitin_stalker",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.15f,
                seatOffsetY: 1.381f,
                seatOffsetZ: 0.296f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_chitin_stalker",
                hasWings: false),

            new MountDefinition(
                id: "mount_crimson_void_drake",
                nameKey: "mount.name.crimson_void_drake",
                fallbackNamePt: "Draco do Vazio Carmesim",
                fallbackNameEn: "Crimson Void Drake",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 13f,
                flightSpeedMetersPerSec: 27f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 11.2f,
                maxTiltDegrees: 22f,
                transitionSeconds: 0.70f,
                modelResourcePath: "Models/Mounts/mount_crimson_void_drake",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 1.337f,
                seatOffsetZ: 0.338f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_crimson_void_drake",
                hasWings: true),

            new MountDefinition(
                id: "mount_seraphic_sixwing_griffin",
                nameKey: "mount.name.seraphic_sixwing_griffin",
                fallbackNamePt: "Serafim de Seis Asas",
                fallbackNameEn: "Six-Wing Seraph",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 12f,
                flightSpeedMetersPerSec: 29f,
                groundHoverHeightMeters: 0.25f,
                flightAltitudeMeters: 12.4f,
                maxTiltDegrees: 22f,
                transitionSeconds: 0.64f,
                modelResourcePath: "Models/Mounts/mount_seraphic_sixwing_griffin",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 2.146f,
                seatOffsetZ: 0.197f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_seraphic_sixwing_griffin",
                hasWings: true),

            new MountDefinition(
                id: "mount_astral_kraken_glider",
                nameKey: "mount.name.astral_kraken_glider",
                fallbackNamePt: "Kraken Astral",
                fallbackNameEn: "Astral Kraken",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 14f,
                flightSpeedMetersPerSec: 26f,
                groundHoverHeightMeters: 0.50f,
                flightAltitudeMeters: 11.0f,
                maxTiltDegrees: 18f,
                transitionSeconds: 0.74f,
                modelResourcePath: "Models/Mounts/mount_astral_kraken_glider",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 0.95f,
                seatOffsetY: 1.604f,
                seatOffsetZ: 0.501f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_astral_kraken_glider",
                hasWings: false),

            new MountDefinition(
                id: "mount_obsidian_arachnid",
                nameKey: "mount.name.obsidian_arachnid",
                fallbackNamePt: "Aracnídeo de Obsidiana",
                fallbackNameEn: "Obsidian Ravager",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 26f,
                flightSpeedMetersPerSec: 15f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 6.6f,
                maxTiltDegrees: 14f,
                transitionSeconds: 0.65f,
                modelResourcePath: "Models/Mounts/mount_obsidian_arachnid",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.20f,
                seatOffsetY: 1.483f,
                seatOffsetZ: 0.256f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_obsidian_arachnid",
                hasWings: false),

            new MountDefinition(
                id: "mount_glacial_aegis_bear",
                nameKey: "mount.name.glacial_aegis_bear",
                fallbackNamePt: "Urso Égide Glacial",
                fallbackNameEn: "Glacial Aegis Bear",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 22f,
                flightSpeedMetersPerSec: 13f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 6.0f,
                maxTiltDegrees: 10f,
                transitionSeconds: 0.78f,
                modelResourcePath: "Models/Mounts/mount_glacial_aegis_bear",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.15f,
                seatOffsetY: 2.035f,
                seatOffsetZ: 0.192f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/mount_glacial_aegis_bear",
                hasWings: false)
        };

        private static readonly IReadOnlyList<MountDefinition> ReadOnlyAll =
            new ReadOnlyCollection<MountDefinition>(DefinitionsArray);

        private static readonly Dictionary<string, MountDefinition> ById = BuildLookup();

        private static readonly HashSet<string> DisallowedScenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Scene_AureaNexo",
            "Scene_MotherShip_Base",
            "Scene_Hangar_360",
            "Scene_PlanetaryConquest",
            "Scene_KharDun_CenarioB",
            "Scene_KharDun_CenarioC",
            "Scene_DreamWorld"
        };

        private static readonly HashSet<string> AllowedScenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PlanetDiscover",
            "Scene_KharDun_CenarioA",
            "Scene_VaelMora",
            "Scene_FerrumIX",
            "Scene_NoZero",
            "Scene_MiragemDeVidro",
            "Scene_SelvaVyr",
            "Scene_FendaDestrocos",
            "Scene_EclipsePerpetuo",
            "Scene_MarDeNevoa",
            "Scene_CoracaoAnu",
            "Scene_PortoLivreAnu",
            "Scene_ArchonBase",
            "Scene_Secret_SantuarioEter",
            "Scene_Secret_OrbeObsidiana",
            "Scene_Secret_NebulaDraconis",
            "Scene_Secret_ForjaEter",
            "Scene_Secret_TronoEstrelas"
        };

        public static IReadOnlyList<MountDefinition> All => ReadOnlyAll;

        public static MountDefinition Get(string mountId)
        {
            if (string.IsNullOrWhiteSpace(mountId))
            {
                return null;
            }

            MountDefinition def;
            return ById.TryGetValue(mountId.Trim(), out def) ? def : null;
        }

        public static MountDefinition GetOrDefault(string mountId)
        {
            return Get(mountId) ?? ById[DefaultStarterMountId];
        }

        public static float ResolveSpeedMetersPerSec(MountDefinition def, MountTravelMode mode)
        {
            MountDefinition resolved = def ?? ById[DefaultStarterMountId];
            return mode == MountTravelMode.Flight
                ? resolved.FlightSpeedMetersPerSec
                : resolved.GroundSpeedMetersPerSec;
        }

        public static float ResolveAltitudeMeters(MountDefinition def, MountTravelMode mode)
        {
            MountDefinition resolved = def ?? ById[DefaultStarterMountId];
            return mode == MountTravelMode.Flight
                ? resolved.FlightAltitudeMeters
                : resolved.GroundHoverHeightMeters;
        }

        public static bool IsMountAllowedInScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                return false;
            }

            string trimmed = sceneName.Trim();
            if (DisallowedScenes.Contains(trimmed))
            {
                return false;
            }

            if (AllowedScenes.Contains(trimmed))
            {
                return true;
            }

            return trimmed.StartsWith("Scene_Secret_", StringComparison.OrdinalIgnoreCase);
        }

        private static Dictionary<string, MountDefinition> BuildLookup()
        {
            var map = new Dictionary<string, MountDefinition>(DefinitionsArray.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < DefinitionsArray.Length; i++)
            {
                MountDefinition def = DefinitionsArray[i];
                map[def.Id] = def;
            }

            return map;
        }
    }
}
