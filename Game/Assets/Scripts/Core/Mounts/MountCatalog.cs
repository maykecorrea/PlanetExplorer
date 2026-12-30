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
        }
    }

    public static class MountCatalog
    {
        public const string DefaultStarterMountId = "mount_anu_zephyr_speeder";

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
                flightSpeedMetersPerSec: 12f,
                groundHoverHeightMeters: 0.55f,
                flightAltitudeMeters: 6.5f,
                maxTiltDegrees: 14f,
                transitionSeconds: 0.75f,
                modelResourcePath: "Models/Mounts/mount_anu_zephyr_speeder",
                fallbackModelResourcePath: "Models/AureaNexo/Vehicles/vehicle_diplomatic_gondola",
                fallbackModelScale: 0.65f,
                seatOffsetY: 0.95f,
                seatOffsetZ: -0.05f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/icon_mount_toggle"),

            new MountDefinition(
                id: "mount_anu_khor_lupine",
                nameKey: "mount.name.khor_lupine",
                fallbackNamePt: "Khor-Lupino",
                fallbackNameEn: "Khor-Lupine",
                roleKey: "mount.role.ground_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: false,
                groundSpeedMetersPerSec: 23f,
                flightSpeedMetersPerSec: 11f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 5.8f,
                maxTiltDegrees: 11f,
                transitionSeconds: 0.70f,
                modelResourcePath: "Models/Mounts/mount_anu_khor_lupine",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_055_lobo_ciber",
                fallbackModelScale: 1.15f,
                seatOffsetY: 1.28f,
                seatOffsetZ: 0.08f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/icon_mount_toggle"),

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
                flightAltitudeMeters: 9.5f,
                maxTiltDegrees: 22f,
                transitionSeconds: 0.65f,
                modelResourcePath: "Models/Mounts/mount_anu_solaris_skiff",
                fallbackModelResourcePath: "Models/Pets/pet_t3_caca_valquiria",
                fallbackModelScale: 2.20f,
                seatOffsetY: 0.88f,
                seatOffsetZ: -0.10f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/icon_mount_mode"),

            new MountDefinition(
                id: "mount_anu_draco_seraph",
                nameKey: "mount.name.draco_seraph",
                fallbackNamePt: "Draco-Serafim",
                fallbackNameEn: "Draco-Seraph",
                roleKey: "mount.role.air_creature",
                archetype: MountArchetype.BioCyberCreature,
                isAirSpecialist: true,
                groundSpeedMetersPerSec: 11f,
                flightSpeedMetersPerSec: 25f,
                groundHoverHeightMeters: 0.0f,
                flightAltitudeMeters: 10.5f,
                maxTiltDegrees: 20f,
                transitionSeconds: 0.80f,
                modelResourcePath: "Models/Mounts/mount_anu_draco_seraph",
                fallbackModelResourcePath: "Models/DriveMonsters/dm_077_dragao_brasa",
                fallbackModelScale: 1.05f,
                seatOffsetY: 1.55f,
                seatOffsetZ: 0.05f,
                seatYawOffsetDegrees: 0f,
                iconResourcePath: "Textures/UI/Mounts/icon_mount_mode")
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
            "Scene_ArchonBase"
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
