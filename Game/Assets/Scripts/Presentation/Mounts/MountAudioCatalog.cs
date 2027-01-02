using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PlanetDiscover.Presentation.Mounts
{
    public enum MountAudioFamily
    {
        HoverTech = 0,
        Avian = 1,
        Drake = 2,
        Arcane = 3,
        SolarLupine = 4
    }

    public enum MountLocomotionCadence
    {
        OrganicStep = 0,
        MechanicalStep = 1,
        Wingbeat = 2,
        Thruster = 3
    }

    public sealed class MountAudioProfile
    {
        public string MountId { get; }
        public MountAudioFamily Family { get; }
        public MountLocomotionCadence Cadence { get; }
        public string SignatureResourcePath { get; }
        public string LoopResourcePath { get; }
        public float StepIntervalSeconds { get; }
        public float WingbeatIntervalSeconds { get; }

        public MountAudioProfile(
            string mountId,
            MountAudioFamily family,
            MountLocomotionCadence cadence,
            string signatureResourcePath,
            string loopResourcePath,
            float stepIntervalSeconds,
            float wingbeatIntervalSeconds)
        {
            MountId = mountId ?? string.Empty;
            Family = family;
            Cadence = cadence;
            SignatureResourcePath = signatureResourcePath ?? string.Empty;
            LoopResourcePath = loopResourcePath ?? MountAudioCatalog.HoverMysticLoop;
            StepIntervalSeconds = stepIntervalSeconds;
            WingbeatIntervalSeconds = wingbeatIntervalSeconds;
        }
    }

    /// <summary>
    /// Pure static mapping of all 24 mounts to dedicated Resources/Audio/SFX/Mounts clips.
    /// Zero UnityEngine dependencies; resource paths omit file extensions for Resources.Load.
    /// </summary>
    public static class MountAudioCatalog
    {
        // Lifecycle SFX.
        public const string Summon = "Audio/SFX/Mounts/mount_summon";
        public const string Dismiss = "Audio/SFX/Mounts/mount_dismiss";
        public const string ModeToAir = "Audio/SFX/Mounts/mount_mode_to_air";
        public const string ModeToGround = "Audio/SFX/Mounts/mount_mode_to_ground";
        public const string Equip = "Audio/SFX/Mounts/mount_equip";
        public const string Blocked = "Audio/SFX/Mounts/mount_blocked";

        // Locomotion, boost, and looping hum SFX.
        public const string GroundStep = "Audio/SFX/Mounts/mount_ground_step";
        public const string StepMechanical = "Audio/SFX/Mounts/mount_step_mechanical";
        public const string AirWingbeat = "Audio/SFX/Mounts/mount_air_wingbeat";
        public const string DashBoost = "Audio/SFX/Mounts/mount_dash_boost";
        public const string HoverMysticLoop = "Audio/SFX/Mounts/mount_hover_mystic";

        // Family signatures.
        public const string RoarAvian = "Audio/SFX/Mounts/mount_roar_avian";
        public const string RoarDrake = "Audio/SFX/Mounts/mount_roar_drake";
        public const string ChimeArcane = "Audio/SFX/Mounts/mount_chime_arcane";
        public const string HumHoverTech = "Audio/SFX/Mounts/mount_hum_hovertech";
        public const string HowlSolarLupine = "Audio/SFX/Mounts/mount_howl_solar_lupine";

        public const string DefaultMountId = "mount_anu_zephyr_speeder";

        private static readonly string[] AllClipPathsArray =
        {
            Summon,
            Dismiss,
            ModeToAir,
            ModeToGround,
            Equip,
            Blocked,
            GroundStep,
            StepMechanical,
            AirWingbeat,
            DashBoost,
            HoverMysticLoop,
            RoarAvian,
            RoarDrake,
            ChimeArcane,
            HumHoverTech,
            HowlSolarLupine
        };

        private static readonly MountAudioProfile[] ProfilesArray = BuildProfiles();
        private static readonly Dictionary<string, MountAudioProfile> ById = BuildLookup();

        public static readonly IReadOnlyList<string> AllClipPaths =
            new ReadOnlyCollection<string>(AllClipPathsArray);

        public static readonly IReadOnlyList<MountAudioProfile> AllProfiles =
            new ReadOnlyCollection<MountAudioProfile>(ProfilesArray);

        public static readonly IReadOnlyDictionary<string, MountAudioProfile> ProfilesByMountId =
            new ReadOnlyDictionary<string, MountAudioProfile>(ById);

        public static MountAudioProfile GetForMount(string mountId)
        {
            if (TryGetProfile(mountId, out MountAudioProfile profile))
            {
                return profile;
            }

            return ById[DefaultMountId];
        }

        public static bool TryGetProfile(string mountId, out MountAudioProfile profile)
        {
            if (string.IsNullOrWhiteSpace(mountId))
            {
                profile = null;
                return false;
            }

            return ById.TryGetValue(mountId.Trim(), out profile);
        }

        public static string GetSignaturePath(string mountId)
        {
            return GetForMount(mountId).SignatureResourcePath;
        }

        public static string GetLoopPath(string mountId)
        {
            return GetForMount(mountId).LoopResourcePath;
        }

        public static MountLocomotionCadence GetCadence(string mountId)
        {
            return GetForMount(mountId).Cadence;
        }

        public static string GetLocomotionOneShotPath(string mountId, bool isFlying)
        {
            MountLocomotionCadence cadence = GetCadence(mountId);
            if (isFlying)
            {
                return cadence == MountLocomotionCadence.Wingbeat ? AirWingbeat : null;
            }

            switch (cadence)
            {
                case MountLocomotionCadence.Thruster:
                    return null;
                case MountLocomotionCadence.MechanicalStep:
                    return StepMechanical;
                case MountLocomotionCadence.Wingbeat:
                case MountLocomotionCadence.OrganicStep:
                default:
                    return GroundStep;
            }
        }

        private static MountAudioProfile[] BuildProfiles()
        {
            return new[]
            {
                // HoverTech (3) - Thruster cadence.
                new MountAudioProfile(
                    "mount_anu_zephyr_speeder",
                    MountAudioFamily.HoverTech,
                    MountLocomotionCadence.Thruster,
                    HumHoverTech,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.42f,
                    wingbeatIntervalSeconds: 0.80f),
                new MountAudioProfile(
                    "mount_anu_solaris_skiff",
                    MountAudioFamily.HoverTech,
                    MountLocomotionCadence.Thruster,
                    HumHoverTech,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.44f,
                    wingbeatIntervalSeconds: 0.85f),
                new MountAudioProfile(
                    "mount_void_prism_drill",
                    MountAudioFamily.HoverTech,
                    MountLocomotionCadence.Thruster,
                    HumHoverTech,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.40f,
                    wingbeatIntervalSeconds: 0.78f),

                // Avian (4) - Wingbeat cadence.
                new MountAudioProfile(
                    "mount_cosmic_macaw",
                    MountAudioFamily.Avian,
                    MountLocomotionCadence.Wingbeat,
                    RoarAvian,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.36f,
                    wingbeatIntervalSeconds: 0.68f),
                new MountAudioProfile(
                    "mount_nebula_pegasus",
                    MountAudioFamily.Avian,
                    MountLocomotionCadence.Wingbeat,
                    RoarAvian,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.38f,
                    wingbeatIntervalSeconds: 0.76f),
                new MountAudioProfile(
                    "mount_capy_serafim",
                    MountAudioFamily.Avian,
                    MountLocomotionCadence.Wingbeat,
                    RoarAvian,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.40f,
                    wingbeatIntervalSeconds: 0.78f),
                new MountAudioProfile(
                    "mount_seraphic_sixwing_griffin",
                    MountAudioFamily.Avian,
                    MountLocomotionCadence.Wingbeat,
                    RoarAvian,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.38f,
                    wingbeatIntervalSeconds: 0.72f),

                // Drake (8) - Winged drakes, organic heavy ground, and mechanical hexapods.
                new MountAudioProfile(
                    "mount_anu_draco_seraph",
                    MountAudioFamily.Drake,
                    MountLocomotionCadence.Wingbeat,
                    RoarDrake,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.44f,
                    wingbeatIntervalSeconds: 0.86f),
                new MountAudioProfile(
                    "mount_eclipse_strider",
                    MountAudioFamily.Drake,
                    MountLocomotionCadence.OrganicStep,
                    RoarDrake,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.36f,
                    wingbeatIntervalSeconds: 0.80f),
                new MountAudioProfile(
                    "mount_amethyst_wyvern",
                    MountAudioFamily.Drake,
                    MountLocomotionCadence.Wingbeat,
                    RoarDrake,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.42f,
                    wingbeatIntervalSeconds: 0.82f),
                new MountAudioProfile(
                    "mount_celestial_quadwing_dragon",
                    MountAudioFamily.Drake,
                    MountLocomotionCadence.Wingbeat,
                    RoarDrake,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.43f,
                    wingbeatIntervalSeconds: 0.84f),
                new MountAudioProfile(
                    "mount_crimson_void_drake",
                    MountAudioFamily.Drake,
                    MountLocomotionCadence.Wingbeat,
                    RoarDrake,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.42f,
                    wingbeatIntervalSeconds: 0.80f),
                new MountAudioProfile(
                    "mount_crystal_rhino",
                    MountAudioFamily.Drake,
                    MountLocomotionCadence.OrganicStep,
                    RoarDrake,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.42f,
                    wingbeatIntervalSeconds: 0.84f),
                new MountAudioProfile(
                    "mount_chitin_stalker",
                    MountAudioFamily.Drake,
                    MountLocomotionCadence.MechanicalStep,
                    RoarDrake,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.32f,
                    wingbeatIntervalSeconds: 0.76f),
                new MountAudioProfile(
                    "mount_obsidian_arachnid",
                    MountAudioFamily.Drake,
                    MountLocomotionCadence.MechanicalStep,
                    RoarDrake,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.30f,
                    wingbeatIntervalSeconds: 0.74f),

                // Arcane (6) - Chrono Prism mechanical, remaining organic ground/glide.
                new MountAudioProfile(
                    "mount_chrono_prism_steed",
                    MountAudioFamily.Arcane,
                    MountLocomotionCadence.MechanicalStep,
                    ChimeArcane,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.36f,
                    wingbeatIntervalSeconds: 0.80f),
                new MountAudioProfile(
                    "mount_spectral_aurora_steed",
                    MountAudioFamily.Arcane,
                    MountLocomotionCadence.OrganicStep,
                    ChimeArcane,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.37f,
                    wingbeatIntervalSeconds: 0.80f),
                new MountAudioProfile(
                    "mount_mycelium_stag",
                    MountAudioFamily.Arcane,
                    MountLocomotionCadence.OrganicStep,
                    ChimeArcane,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.40f,
                    wingbeatIntervalSeconds: 0.82f),
                new MountAudioProfile(
                    "mount_astral_siren_leviathan",
                    MountAudioFamily.Arcane,
                    MountLocomotionCadence.OrganicStep,
                    ChimeArcane,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.46f,
                    wingbeatIntervalSeconds: 0.88f),
                new MountAudioProfile(
                    "mount_abyssal_eel_serpent",
                    MountAudioFamily.Arcane,
                    MountLocomotionCadence.OrganicStep,
                    ChimeArcane,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.42f,
                    wingbeatIntervalSeconds: 0.84f),
                new MountAudioProfile(
                    "mount_astral_kraken_glider",
                    MountAudioFamily.Arcane,
                    MountLocomotionCadence.OrganicStep,
                    ChimeArcane,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.45f,
                    wingbeatIntervalSeconds: 0.86f),

                // Solar / Lupine (3) - Khor Lupine mechanical, remaining organic ground.
                new MountAudioProfile(
                    "mount_anu_khor_lupine",
                    MountAudioFamily.SolarLupine,
                    MountLocomotionCadence.MechanicalStep,
                    HowlSolarLupine,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.34f,
                    wingbeatIntervalSeconds: 0.78f),
                new MountAudioProfile(
                    "mount_solar_comet_steed",
                    MountAudioFamily.SolarLupine,
                    MountLocomotionCadence.OrganicStep,
                    HowlSolarLupine,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.33f,
                    wingbeatIntervalSeconds: 0.74f),
                new MountAudioProfile(
                    "mount_glacial_aegis_bear",
                    MountAudioFamily.SolarLupine,
                    MountLocomotionCadence.OrganicStep,
                    HowlSolarLupine,
                    HoverMysticLoop,
                    stepIntervalSeconds: 0.40f,
                    wingbeatIntervalSeconds: 0.84f)
            };
        }

        private static Dictionary<string, MountAudioProfile> BuildLookup()
        {
            var lookup = new Dictionary<string, MountAudioProfile>(ProfilesArray.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ProfilesArray.Length; i++)
            {
                MountAudioProfile profile = ProfilesArray[i];
                lookup[profile.MountId] = profile;
            }

            return lookup;
        }
    }
}
