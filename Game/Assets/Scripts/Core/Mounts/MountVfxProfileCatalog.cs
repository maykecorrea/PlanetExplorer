using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PlanetDiscover.Core.Mounts
{
    public enum MountVfxStyle
    {
        None = 0,
        AntiGravSpeeder = 1,
        CyberLupine = 2,
        SolarisClockwork = 3,
        FrostSeraphDragon = 4,
        CosmicManta = 5,
        ChronoSteed = 6,
        SporeGuardian = 7,
        SolarComet = 8,
        VoidPrismDrill = 9,
        EclipseStrider = 10,
        SpectralAuroraSteed = 11,
        AstralHippocampus = 12,
        CapySerafim = 13,
        CyberFalcon = 14,
        CosmicMacaw = 15,
        RadiantSovereign = 16,
        AmethystWyvern = 17,
        CrystalBehemoth = 18,
        AbyssalSerpent = 19,
        QuadwingCelestial = 20,
        ChitinStalker = 21,
        CrimsonVoidDrake = 22,
        SixWingSeraph = 23,
        AstralKraken = 24,
        ObsidianRavager = 25,
        GlacialAegisBear = 26
    }

    public enum MountGroundTrailKind
    {
        None = 0,
        HexCircuitPad = 1,
        RunicSteppingDiscs = 2,
        ClockworkGearWake = 3,
        FrostCrystalWake = 4,
        NebulaMistRipple = 5,
        AstrolabeTimeRings = 6,
        BioluminescentSporeBloom = 7,
        MoltenMagmaFootprints = 8,
        VoidPrismShards = 9,
        SolarEclipseRings = 10,
        AuroraRibbonStream = 11,
        StarlightWaterRipples = 12,
        FeatherGoldWake = 13,
        CyberSlipstream = 14,
        AmethystWingSparks = 15,
        CrystalGeoRunes = 16,
        AbyssalTideGlyphs = 17,
        OpalStarlightWake = 18,
        ChitinVenomTrack = 19,
        CrimsonRiftEmbers = 20,
        SeraphicHaloFeathers = 21,
        AstralTentacleMist = 22,
        ObsidianWebRunes = 23,
        GlacialAegisSeals = 24
    }

    public readonly struct MountRgbColor
    {
        public float R { get; }
        public float G { get; }
        public float B { get; }

        public MountRgbColor(float r, float g, float b)
        {
            R = Clamp01(r);
            G = Clamp01(g);
            B = Clamp01(b);
        }

        public static MountRgbColor FromHex(string hex, MountRgbColor fallback)
        {
            if (string.IsNullOrWhiteSpace(hex))
                return fallback;
            string s = hex.Trim().TrimStart('#');
            if (s.Length != 6)
                return fallback;
            if (uint.TryParse(s, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out uint val))
            {
                return new MountRgbColor(
                    ((val >> 16) & 0xFF) / 255f,
                    ((val >> 8) & 0xFF) / 255f,
                    (val & 0xFF) / 255f);
            }
            return fallback;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    public sealed class MountVfxProfile
    {
        public string Id { get; }
        public MountVfxStyle Style { get; }
        public MountGroundTrailKind GroundTrailKind { get; }
        public bool HasWings { get; }
        public bool IsHoverVehicle { get; }
        public MountRgbColor PrimaryColor { get; }
        public MountRgbColor SecondaryColor { get; }
        public MountRgbColor CoreColor { get; }
        public string GroundSigilTexturePath { get; }
        public string ParticleTexturePath { get; }
        public string RibbonTexturePath { get; }
        public string HaloTexturePath { get; }
        public float ParticleScale { get; }
        public float AuraLightIntensity { get; }
        public float AuraLightRange { get; }
        public float LocomotionBobAmplitude { get; }
        public float LocomotionBobFrequency { get; }
        public float WingSwayAmplitudeDeg { get; }
        public float StridePitchDeg { get; }
        public bool SpawnWingtipTrails { get; }
        public bool SpawnThrusterPlumes { get; }
        public bool SpawnOrbitingHalo { get; }
        public bool SpawnSteppingPlatforms { get; }
        public float SteppingPlatformInterval { get; }
        public float SteppingPlatformRadius { get; }
        public int OrbitingRingCount { get; }
        public float EmissivePulseSpeed { get; }
        public float EmissivePulseMin { get; }
        public float EmissivePulseMax { get; }
        public string SummaryKey { get; }

        public MountVfxProfile(
            string id,
            MountVfxStyle style,
            MountGroundTrailKind groundTrailKind,
            bool hasWings,
            bool isHoverVehicle,
            MountRgbColor primaryColor,
            MountRgbColor secondaryColor,
            MountRgbColor coreColor,
            string groundSigilTexturePath,
            string particleTexturePath,
            string ribbonTexturePath,
            string haloTexturePath,
            float particleScale,
            float auraLightIntensity,
            float auraLightRange,
            float locomotionBobAmplitude,
            float locomotionBobFrequency,
            float wingSwayAmplitudeDeg,
            float stridePitchDeg,
            bool spawnWingtipTrails,
            bool spawnThrusterPlumes,
            bool spawnOrbitingHalo,
            bool spawnSteppingPlatforms,
            float steppingPlatformInterval,
            float steppingPlatformRadius,
            int orbitingRingCount,
            float emissivePulseSpeed,
            float emissivePulseMin,
            float emissivePulseMax,
            string summaryKey)
        {
            Id = id ?? string.Empty;
            Style = style;
            GroundTrailKind = groundTrailKind;
            HasWings = hasWings;
            IsHoverVehicle = isHoverVehicle;
            PrimaryColor = primaryColor;
            SecondaryColor = secondaryColor;
            CoreColor = coreColor;
            GroundSigilTexturePath = groundSigilTexturePath ?? "Textures/Mounts/Vfx/vfx_arcane_rune_ring";
            ParticleTexturePath = particleTexturePath ?? "Textures/Mounts/Vfx/vfx_soft_glow";
            RibbonTexturePath = ribbonTexturePath ?? "Textures/Mounts/Vfx/vfx_aurora_ribbon";
            HaloTexturePath = haloTexturePath ?? "Textures/Mounts/Vfx/vfx_shock_ring";
            ParticleScale = particleScale;
            AuraLightIntensity = auraLightIntensity;
            AuraLightRange = auraLightRange;
            LocomotionBobAmplitude = locomotionBobAmplitude;
            LocomotionBobFrequency = locomotionBobFrequency;
            WingSwayAmplitudeDeg = wingSwayAmplitudeDeg;
            StridePitchDeg = stridePitchDeg;
            SpawnWingtipTrails = spawnWingtipTrails;
            SpawnThrusterPlumes = spawnThrusterPlumes;
            SpawnOrbitingHalo = spawnOrbitingHalo;
            SpawnSteppingPlatforms = spawnSteppingPlatforms;
            SteppingPlatformInterval = steppingPlatformInterval;
            SteppingPlatformRadius = steppingPlatformRadius;
            OrbitingRingCount = orbitingRingCount;
            EmissivePulseSpeed = emissivePulseSpeed;
            EmissivePulseMin = emissivePulseMin;
            EmissivePulseMax = emissivePulseMax;
            SummaryKey = summaryKey ?? string.Empty;
        }
    }

    /// <summary>
    /// Catálogo puro de perfis VFX exclusivos AAA para cada montaria.
    /// Zero dependências de UnityEngine/UnityEditor.
    /// </summary>
    public static class MountVfxProfileCatalog
    {
        public const string TexSoftGlow = "Textures/Mounts/Vfx/vfx_soft_glow";
        public const string TexStarSpark = "Textures/Mounts/Vfx/vfx_star_spark";
        public const string TexArcaneRune = "Textures/Mounts/Vfx/vfx_arcane_rune_ring";
        public const string TexEclipseHalo = "Textures/Mounts/Vfx/vfx_eclipse_halo";
        public const string TexFeather = "Textures/Mounts/Vfx/vfx_feather_energy";
        public const string TexPetalSpore = "Textures/Mounts/Vfx/vfx_petal_spore";
        public const string TexFlameWisp = "Textures/Mounts/Vfx/vfx_flame_wisp";
        public const string TexAuroraRibbon = "Textures/Mounts/Vfx/vfx_aurora_ribbon";
        public const string TexShockRing = "Textures/Mounts/Vfx/vfx_shock_ring";
        public const string TexCrystalShard = "Textures/Mounts/Vfx/vfx_crystal_shard";
        public const string TexClockwork = "Textures/Mounts/Vfx/vfx_clockwork_sigil";
        public const string TexHexCircuit = "Textures/Mounts/Vfx/vfx_hex_circuit";

        private static readonly MountVfxProfile[] ProfilesArray = BuildProfiles();
        private static readonly IReadOnlyList<MountVfxProfile> ReadOnlyAll = new ReadOnlyCollection<MountVfxProfile>(ProfilesArray);
        private static readonly Dictionary<string, MountVfxProfile> ById = BuildLookup();

        public static IReadOnlyList<MountVfxProfile> All => ReadOnlyAll;

        public static MountVfxProfile Get(string profileId)
        {
            if (string.IsNullOrWhiteSpace(profileId))
                return ProfilesArray[0];
            return ById.TryGetValue(profileId.Trim(), out MountVfxProfile p) ? p : ProfilesArray[0];
        }

        public static MountVfxProfile GetForMount(string mountId)
        {
            if (string.IsNullOrWhiteSpace(mountId))
                return ProfilesArray[0];
            string key = mountId.Trim();
            if (ById.TryGetValue(key, out MountVfxProfile direct))
                return direct;
            if (key.StartsWith("mount_", StringComparison.OrdinalIgnoreCase))
            {
                string trimmed = "vfx_" + key.Substring(6);
                if (ById.TryGetValue(trimmed, out MountVfxProfile mapped))
                    return mapped;
            }
            return ProfilesArray[0];
        }

        private static Dictionary<string, MountVfxProfile> BuildLookup()
        {
            var d = new Dictionary<string, MountVfxProfile>(ProfilesArray.Length * 2, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ProfilesArray.Length; i++)
            {
                d[ProfilesArray[i].Id] = ProfilesArray[i];
            }
            return d;
        }

        private static MountVfxProfile[] BuildProfiles()
        {
            return new[]
            {
                new MountVfxProfile(
                    id: "mount_anu_zephyr_speeder",
                    style: MountVfxStyle.AntiGravSpeeder,
                    groundTrailKind: MountGroundTrailKind.HexCircuitPad,
                    hasWings: false, isHoverVehicle: true,
                    primaryColor: new MountRgbColor(0.22f, 0.80f, 1.00f),
                    secondaryColor: new MountRgbColor(0.95f, 0.84f, 0.56f),
                    coreColor: new MountRgbColor(0.90f, 0.98f, 1.00f),
                    groundSigilTexturePath: TexHexCircuit,
                    particleTexturePath: TexShockRing,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexShockRing,
                    particleScale: 0.42f, auraLightIntensity: 1.55f, auraLightRange: 4.8f,
                    locomotionBobAmplitude: 0f, locomotionBobFrequency: 2.6f,
                    wingSwayAmplitudeDeg: 0f, stridePitchDeg: 0f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: true,
                    spawnOrbitingHalo: false, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.24f, steppingPlatformRadius: 1.15f, orbitingRingCount: 0,
                    emissivePulseSpeed: 1.8f, emissivePulseMin: 0.90f, emissivePulseMax: 1.18f,
                    summaryKey: "mount.vfx.zephyr"),

                new MountVfxProfile(
                    id: "mount_anu_khor_lupine",
                    style: MountVfxStyle.CyberLupine,
                    groundTrailKind: MountGroundTrailKind.RunicSteppingDiscs,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.14f, 0.72f, 1.00f),
                    secondaryColor: new MountRgbColor(0.88f, 0.68f, 0.30f),
                    coreColor: new MountRgbColor(0.88f, 0.99f, 1.00f),
                    groundSigilTexturePath: TexArcaneRune,
                    particleTexturePath: TexStarSpark,
                    ribbonTexturePath: TexHexCircuit,
                    haloTexturePath: TexArcaneRune,
                    particleScale: 0.36f, auraLightIntensity: 1.45f, auraLightRange: 4.6f,
                    locomotionBobAmplitude: 0.095f, locomotionBobFrequency: 4.4f,
                    wingSwayAmplitudeDeg: 2.8f, stridePitchDeg: 4.8f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.16f, steppingPlatformRadius: 1.05f, orbitingRingCount: 1,
                    emissivePulseSpeed: 3.8f, emissivePulseMin: 0.82f, emissivePulseMax: 1.50f,
                    summaryKey: "mount.vfx.khor_lupine"),

                new MountVfxProfile(
                    id: "mount_anu_solaris_skiff",
                    style: MountVfxStyle.SolarisClockwork,
                    groundTrailKind: MountGroundTrailKind.ClockworkGearWake,
                    hasWings: true, isHoverVehicle: true,
                    primaryColor: new MountRgbColor(1.00f, 0.78f, 0.28f),
                    secondaryColor: new MountRgbColor(0.28f, 0.80f, 1.00f),
                    coreColor: new MountRgbColor(1.00f, 0.96f, 0.80f),
                    groundSigilTexturePath: TexClockwork,
                    particleTexturePath: TexStarSpark,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexClockwork,
                    particleScale: 0.44f, auraLightIntensity: 1.65f, auraLightRange: 5.2f,
                    locomotionBobAmplitude: 0f, locomotionBobFrequency: 2.1f,
                    wingSwayAmplitudeDeg: 0f, stridePitchDeg: 0f,
                    spawnWingtipTrails: true, spawnThrusterPlumes: true,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: false,
                    steppingPlatformInterval: 0.28f, steppingPlatformRadius: 1.45f, orbitingRingCount: 2,
                    emissivePulseSpeed: 1.6f, emissivePulseMin: 0.90f, emissivePulseMax: 1.18f,
                    summaryKey: "mount.vfx.solaris_skiff"),

                new MountVfxProfile(
                    id: "mount_anu_draco_seraph",
                    style: MountVfxStyle.FrostSeraphDragon,
                    groundTrailKind: MountGroundTrailKind.FrostCrystalWake,
                    hasWings: true, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.38f, 0.92f, 1.00f),
                    secondaryColor: new MountRgbColor(0.92f, 0.82f, 0.54f),
                    coreColor: new MountRgbColor(0.96f, 1.00f, 1.00f),
                    groundSigilTexturePath: TexCrystalShard,
                    particleTexturePath: TexFeather,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexShockRing,
                    particleScale: 0.48f, auraLightIntensity: 1.75f, auraLightRange: 5.8f,
                    locomotionBobAmplitude: 0.11f, locomotionBobFrequency: 2.4f,
                    wingSwayAmplitudeDeg: 5.5f, stridePitchDeg: 3.8f,
                    spawnWingtipTrails: true, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: false,
                    steppingPlatformInterval: 0.26f, steppingPlatformRadius: 1.55f, orbitingRingCount: 1,
                    emissivePulseSpeed: 3.0f, emissivePulseMin: 0.85f, emissivePulseMax: 1.55f,
                    summaryKey: "mount.vfx.draco_seraph"),

                new MountVfxProfile(
                    id: "mount_nebula_pegasus",
                    style: MountVfxStyle.CosmicManta,
                    groundTrailKind: MountGroundTrailKind.NebulaMistRipple,
                    hasWings: true, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.68f, 0.42f, 1.00f),
                    secondaryColor: new MountRgbColor(1.00f, 0.56f, 0.86f),
                    coreColor: new MountRgbColor(0.97f, 0.92f, 1.00f),
                    groundSigilTexturePath: TexSoftGlow,
                    particleTexturePath: TexStarSpark,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexEclipseHalo,
                    particleScale: 0.46f, auraLightIntensity: 1.80f, auraLightRange: 5.6f,
                    locomotionBobAmplitude: 0.105f, locomotionBobFrequency: 2.7f,
                    wingSwayAmplitudeDeg: 6.2f, stridePitchDeg: 4.0f,
                    spawnWingtipTrails: true, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: false,
                    steppingPlatformInterval: 0.24f, steppingPlatformRadius: 1.45f, orbitingRingCount: 2,
                    emissivePulseSpeed: 2.9f, emissivePulseMin: 0.86f, emissivePulseMax: 1.58f,
                    summaryKey: "mount.vfx.nebula_pegasus"),

                new MountVfxProfile(
                    id: "mount_chrono_prism_steed",
                    style: MountVfxStyle.ChronoSteed,
                    groundTrailKind: MountGroundTrailKind.AstrolabeTimeRings,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.96f, 0.76f, 0.34f),
                    secondaryColor: new MountRgbColor(0.34f, 0.68f, 1.00f),
                    coreColor: new MountRgbColor(1.00f, 0.95f, 0.82f),
                    groundSigilTexturePath: TexClockwork,
                    particleTexturePath: TexCrystalShard,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexArcaneRune,
                    particleScale: 0.40f, auraLightIntensity: 1.65f, auraLightRange: 5.2f,
                    locomotionBobAmplitude: 0.088f, locomotionBobFrequency: 4.0f,
                    wingSwayAmplitudeDeg: 2.4f, stridePitchDeg: 4.6f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.17f, steppingPlatformRadius: 1.28f, orbitingRingCount: 2,
                    emissivePulseSpeed: 3.1f, emissivePulseMin: 0.84f, emissivePulseMax: 1.52f,
                    summaryKey: "mount.vfx.chrono_prism_steed"),

                new MountVfxProfile(
                    id: "mount_mycelium_stag",
                    style: MountVfxStyle.SporeGuardian,
                    groundTrailKind: MountGroundTrailKind.BioluminescentSporeBloom,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.26f, 0.96f, 0.68f),
                    secondaryColor: new MountRgbColor(0.76f, 0.62f, 1.00f),
                    coreColor: new MountRgbColor(0.88f, 1.00f, 0.94f),
                    groundSigilTexturePath: TexPetalSpore,
                    particleTexturePath: TexPetalSpore,
                    ribbonTexturePath: TexSoftGlow,
                    haloTexturePath: TexArcaneRune,
                    particleScale: 0.42f, auraLightIntensity: 1.60f, auraLightRange: 5.4f,
                    locomotionBobAmplitude: 0.092f, locomotionBobFrequency: 3.6f,
                    wingSwayAmplitudeDeg: 2.0f, stridePitchDeg: 4.2f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.18f, steppingPlatformRadius: 1.22f, orbitingRingCount: 1,
                    emissivePulseSpeed: 2.2f, emissivePulseMin: 0.78f, emissivePulseMax: 1.48f,
                    summaryKey: "mount.vfx.mycelium_stag"),

                new MountVfxProfile(
                    id: "mount_solar_comet_steed",
                    style: MountVfxStyle.SolarComet,
                    groundTrailKind: MountGroundTrailKind.MoltenMagmaFootprints,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(1.00f, 0.48f, 0.14f),
                    secondaryColor: new MountRgbColor(0.98f, 0.24f, 0.18f),
                    coreColor: new MountRgbColor(1.00f, 0.93f, 0.68f),
                    groundSigilTexturePath: TexFlameWisp,
                    particleTexturePath: TexFlameWisp,
                    ribbonTexturePath: TexFlameWisp,
                    haloTexturePath: TexShockRing,
                    particleScale: 0.50f, auraLightIntensity: 1.90f, auraLightRange: 6.0f,
                    locomotionBobAmplitude: 0.098f, locomotionBobFrequency: 4.5f,
                    wingSwayAmplitudeDeg: 3.0f, stridePitchDeg: 5.2f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: true,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.14f, steppingPlatformRadius: 1.18f, orbitingRingCount: 1,
                    emissivePulseSpeed: 4.4f, emissivePulseMin: 0.88f, emissivePulseMax: 1.65f,
                    summaryKey: "mount.vfx.solar_comet_steed"),

                new MountVfxProfile(
                    id: "mount_void_prism_drill",
                    style: MountVfxStyle.VoidPrismDrill,
                    groundTrailKind: MountGroundTrailKind.VoidPrismShards,
                    hasWings: false, isHoverVehicle: true,
                    primaryColor: new MountRgbColor(0.58f, 0.22f, 0.98f),
                    secondaryColor: new MountRgbColor(0.98f, 0.80f, 0.30f),
                    coreColor: new MountRgbColor(0.94f, 0.86f, 1.00f),
                    groundSigilTexturePath: TexHexCircuit,
                    particleTexturePath: TexCrystalShard,
                    ribbonTexturePath: TexHexCircuit,
                    haloTexturePath: TexShockRing,
                    particleScale: 0.45f, auraLightIntensity: 1.85f, auraLightRange: 5.8f,
                    locomotionBobAmplitude: 0f, locomotionBobFrequency: 3.2f,
                    wingSwayAmplitudeDeg: 0f, stridePitchDeg: 0f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: true,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.18f, steppingPlatformRadius: 1.36f, orbitingRingCount: 3,
                    emissivePulseSpeed: 1.9f, emissivePulseMin: 0.90f, emissivePulseMax: 1.18f,
                    summaryKey: "mount.vfx.void_prism_drill"),

                new MountVfxProfile(
                    id: "mount_eclipse_strider",
                    style: MountVfxStyle.EclipseStrider,
                    groundTrailKind: MountGroundTrailKind.SolarEclipseRings,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(1.00f, 0.66f, 0.22f),
                    secondaryColor: new MountRgbColor(0.48f, 0.28f, 0.72f),
                    coreColor: new MountRgbColor(1.00f, 0.96f, 0.88f),
                    groundSigilTexturePath: TexEclipseHalo,
                    particleTexturePath: TexFlameWisp,
                    ribbonTexturePath: TexEclipseHalo,
                    haloTexturePath: TexEclipseHalo,
                    particleScale: 0.46f, auraLightIntensity: 1.78f, auraLightRange: 5.6f,
                    locomotionBobAmplitude: 0.095f, locomotionBobFrequency: 4.2f,
                    wingSwayAmplitudeDeg: 2.5f, stridePitchDeg: 4.9f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.16f, steppingPlatformRadius: 1.34f, orbitingRingCount: 2,
                    emissivePulseSpeed: 2.8f, emissivePulseMin: 0.80f, emissivePulseMax: 1.60f,
                    summaryKey: "mount.vfx.eclipse_strider"),

                new MountVfxProfile(
                    id: "mount_spectral_aurora_steed",
                    style: MountVfxStyle.SpectralAuroraSteed,
                    groundTrailKind: MountGroundTrailKind.AuroraRibbonStream,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.18f, 0.96f, 0.84f),
                    secondaryColor: new MountRgbColor(0.74f, 0.44f, 1.00f),
                    coreColor: new MountRgbColor(0.90f, 1.00f, 0.98f),
                    groundSigilTexturePath: TexArcaneRune,
                    particleTexturePath: TexSoftGlow,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexAuroraRibbon,
                    particleScale: 0.44f, auraLightIntensity: 1.70f, auraLightRange: 5.5f,
                    locomotionBobAmplitude: 0.086f, locomotionBobFrequency: 3.8f,
                    wingSwayAmplitudeDeg: 2.8f, stridePitchDeg: 4.4f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.15f, steppingPlatformRadius: 1.24f, orbitingRingCount: 2,
                    emissivePulseSpeed: 2.5f, emissivePulseMin: 0.84f, emissivePulseMax: 1.54f,
                    summaryKey: "mount.vfx.spectral_aurora_steed"),

                new MountVfxProfile(
                    id: "mount_cosmic_macaw",
                    style: MountVfxStyle.CosmicMacaw,
                    groundTrailKind: MountGroundTrailKind.FeatherGoldWake,
                    hasWings: true, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.16f, 0.74f, 1.00f),
                    secondaryColor: new MountRgbColor(1.00f, 0.42f, 0.30f),
                    coreColor: new MountRgbColor(1.00f, 0.94f, 0.62f),
                    groundSigilTexturePath: TexFeather,
                    particleTexturePath: TexFeather,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexStarSpark,
                    particleScale: 0.47f, auraLightIntensity: 1.72f, auraLightRange: 5.4f,
                    locomotionBobAmplitude: 0.120f, locomotionBobFrequency: 3.0f,
                    wingSwayAmplitudeDeg: 6.8f, stridePitchDeg: 4.2f,
                    spawnWingtipTrails: true, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: false,
                    steppingPlatformInterval: 0.22f, steppingPlatformRadius: 1.35f, orbitingRingCount: 1,
                    emissivePulseSpeed: 3.5f, emissivePulseMin: 0.86f, emissivePulseMax: 1.56f,
                    summaryKey: "mount.vfx.cosmic_macaw"),

                new MountVfxProfile(
                    id: "mount_capy_serafim",
                    style: MountVfxStyle.CapySerafim,
                    groundTrailKind: MountGroundTrailKind.CyberSlipstream,
                    hasWings: true, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.16f, 0.88f, 0.56f),
                    secondaryColor: new MountRgbColor(0.96f, 0.24f, 0.44f),
                    coreColor: new MountRgbColor(1.00f, 0.92f, 0.72f),
                    groundSigilTexturePath: TexCrystalShard,
                    particleTexturePath: TexFeather,
                    ribbonTexturePath: TexCrystalShard,
                    haloTexturePath: TexEclipseHalo,
                    particleScale: 0.45f, auraLightIntensity: 1.68f, auraLightRange: 5.2f,
                    locomotionBobAmplitude: 0.082f, locomotionBobFrequency: 2.5f,
                    wingSwayAmplitudeDeg: 5.0f, stridePitchDeg: 3.4f,
                    spawnWingtipTrails: true, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: false,
                    steppingPlatformInterval: 0.25f, steppingPlatformRadius: 1.38f, orbitingRingCount: 2,
                    emissivePulseSpeed: 2.7f, emissivePulseMin: 0.85f, emissivePulseMax: 1.48f,
                    summaryKey: "mount.vfx.capy_serafim"),

                new MountVfxProfile(
                    id: "mount_astral_siren_leviathan",
                    style: MountVfxStyle.AstralHippocampus,
                    groundTrailKind: MountGroundTrailKind.StarlightWaterRipples,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.18f, 0.86f, 0.98f),
                    secondaryColor: new MountRgbColor(0.58f, 0.48f, 1.00f),
                    coreColor: new MountRgbColor(0.90f, 0.98f, 1.00f),
                    groundSigilTexturePath: TexShockRing,
                    particleTexturePath: TexPetalSpore,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexEclipseHalo,
                    particleScale: 0.46f, auraLightIntensity: 1.82f, auraLightRange: 6.0f,
                    locomotionBobAmplitude: 0.115f, locomotionBobFrequency: 2.2f,
                    wingSwayAmplitudeDeg: 4.0f, stridePitchDeg: 3.8f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.16f, steppingPlatformRadius: 1.42f, orbitingRingCount: 3,
                    emissivePulseSpeed: 2.4f, emissivePulseMin: 0.84f, emissivePulseMax: 1.56f,
                    summaryKey: "mount.vfx.astral_siren_leviathan"),

                new MountVfxProfile(
                    id: "mount_amethyst_wyvern",
                    style: MountVfxStyle.AmethystWyvern,
                    groundTrailKind: MountGroundTrailKind.AmethystWingSparks,
                    hasWings: true, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.62f, 0.24f, 0.96f),
                    secondaryColor: new MountRgbColor(0.84f, 0.48f, 1.00f),
                    coreColor: new MountRgbColor(0.96f, 0.92f, 1.00f),
                    groundSigilTexturePath: TexCrystalShard,
                    particleTexturePath: TexStarSpark,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexArcaneRune,
                    particleScale: 0.48f, auraLightIntensity: 1.78f, auraLightRange: 5.8f,
                    locomotionBobAmplitude: 0.112f, locomotionBobFrequency: 2.5f,
                    wingSwayAmplitudeDeg: 6.0f, stridePitchDeg: 4.0f,
                    spawnWingtipTrails: true, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: false,
                    steppingPlatformInterval: 0.24f, steppingPlatformRadius: 1.50f, orbitingRingCount: 1,
                    emissivePulseSpeed: 3.2f, emissivePulseMin: 0.85f, emissivePulseMax: 1.58f,
                    summaryKey: "mount.vfx.amethyst_wyvern"),

                new MountVfxProfile(
                    id: "mount_crystal_rhino",
                    style: MountVfxStyle.CrystalBehemoth,
                    groundTrailKind: MountGroundTrailKind.CrystalGeoRunes,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.82f, 0.26f, 0.88f),
                    secondaryColor: new MountRgbColor(0.86f, 0.72f, 0.42f),
                    coreColor: new MountRgbColor(0.93f, 0.86f, 1.00f),
                    groundSigilTexturePath: TexArcaneRune,
                    particleTexturePath: TexCrystalShard,
                    ribbonTexturePath: TexCrystalShard,
                    haloTexturePath: TexHexCircuit,
                    particleScale: 0.46f, auraLightIntensity: 1.68f, auraLightRange: 5.5f,
                    locomotionBobAmplitude: 0.078f, locomotionBobFrequency: 3.2f,
                    wingSwayAmplitudeDeg: 2.1f, stridePitchDeg: 4.5f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.18f, steppingPlatformRadius: 1.48f, orbitingRingCount: 1,
                    emissivePulseSpeed: 2.4f, emissivePulseMin: 0.80f, emissivePulseMax: 1.48f,
                    summaryKey: "mount.vfx.crystal_rhino"),

                new MountVfxProfile(
                    id: "mount_abyssal_eel_serpent",
                    style: MountVfxStyle.AbyssalSerpent,
                    groundTrailKind: MountGroundTrailKind.AbyssalTideGlyphs,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.08f, 0.62f, 0.88f),
                    secondaryColor: new MountRgbColor(0.06f, 0.82f, 0.72f),
                    coreColor: new MountRgbColor(0.86f, 0.98f, 1.00f),
                    groundSigilTexturePath: TexShockRing,
                    particleTexturePath: TexSoftGlow,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexArcaneRune,
                    particleScale: 0.44f, auraLightIntensity: 1.74f, auraLightRange: 5.8f,
                    locomotionBobAmplitude: 0.108f, locomotionBobFrequency: 2.8f,
                    wingSwayAmplitudeDeg: 4.6f, stridePitchDeg: 3.6f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.15f, steppingPlatformRadius: 1.32f, orbitingRingCount: 2,
                    emissivePulseSpeed: 2.6f, emissivePulseMin: 0.82f, emissivePulseMax: 1.54f,
                    summaryKey: "mount.vfx.abyssal_eel_serpent"),

                new MountVfxProfile(
                    id: "mount_celestial_quadwing_dragon",
                    style: MountVfxStyle.QuadwingCelestial,
                    groundTrailKind: MountGroundTrailKind.OpalStarlightWake,
                    hasWings: true, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.76f, 0.64f, 1.00f),
                    secondaryColor: new MountRgbColor(1.00f, 0.84f, 0.42f),
                    coreColor: new MountRgbColor(0.98f, 0.97f, 1.00f),
                    groundSigilTexturePath: TexEclipseHalo,
                    particleTexturePath: TexStarSpark,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexClockwork,
                    particleScale: 0.50f, auraLightIntensity: 1.88f, auraLightRange: 6.2f,
                    locomotionBobAmplitude: 0.116f, locomotionBobFrequency: 2.3f,
                    wingSwayAmplitudeDeg: 6.4f, stridePitchDeg: 3.9f,
                    spawnWingtipTrails: true, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: false,
                    steppingPlatformInterval: 0.25f, steppingPlatformRadius: 1.62f, orbitingRingCount: 2,
                    emissivePulseSpeed: 2.9f, emissivePulseMin: 0.86f, emissivePulseMax: 1.60f,
                    summaryKey: "mount.vfx.celestial_quadwing_dragon"),

                new MountVfxProfile(
                    id: "mount_chitin_stalker",
                    style: MountVfxStyle.ChitinStalker,
                    groundTrailKind: MountGroundTrailKind.ChitinVenomTrack,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.84f, 0.56f, 0.18f),
                    secondaryColor: new MountRgbColor(0.58f, 0.98f, 0.24f),
                    coreColor: new MountRgbColor(0.98f, 0.94f, 0.68f),
                    groundSigilTexturePath: TexPetalSpore,
                    particleTexturePath: TexCrystalShard,
                    ribbonTexturePath: TexHexCircuit,
                    haloTexturePath: TexArcaneRune,
                    particleScale: 0.38f, auraLightIntensity: 1.56f, auraLightRange: 4.9f,
                    locomotionBobAmplitude: 0.090f, locomotionBobFrequency: 4.8f,
                    wingSwayAmplitudeDeg: 3.2f, stridePitchDeg: 4.7f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.14f, steppingPlatformRadius: 1.12f, orbitingRingCount: 1,
                    emissivePulseSpeed: 3.6f, emissivePulseMin: 0.78f, emissivePulseMax: 1.50f,
                    summaryKey: "mount.vfx.chitin_stalker"),

                new MountVfxProfile(
                    id: "mount_crimson_void_drake",
                    style: MountVfxStyle.CrimsonVoidDrake,
                    groundTrailKind: MountGroundTrailKind.CrimsonRiftEmbers,
                    hasWings: true, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.96f, 0.18f, 0.34f),
                    secondaryColor: new MountRgbColor(0.48f, 0.16f, 0.78f),
                    coreColor: new MountRgbColor(1.00f, 0.90f, 0.88f),
                    groundSigilTexturePath: TexFlameWisp,
                    particleTexturePath: TexFlameWisp,
                    ribbonTexturePath: TexEclipseHalo,
                    haloTexturePath: TexEclipseHalo,
                    particleScale: 0.52f, auraLightIntensity: 1.92f, auraLightRange: 6.2f,
                    locomotionBobAmplitude: 0.118f, locomotionBobFrequency: 2.6f,
                    wingSwayAmplitudeDeg: 6.1f, stridePitchDeg: 4.4f,
                    spawnWingtipTrails: true, spawnThrusterPlumes: true,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: false,
                    steppingPlatformInterval: 0.22f, steppingPlatformRadius: 1.58f, orbitingRingCount: 2,
                    emissivePulseSpeed: 4.1f, emissivePulseMin: 0.84f, emissivePulseMax: 1.64f,
                    summaryKey: "mount.vfx.crimson_void_drake"),

                new MountVfxProfile(
                    id: "mount_seraphic_sixwing_griffin",
                    style: MountVfxStyle.SixWingSeraph,
                    groundTrailKind: MountGroundTrailKind.SeraphicHaloFeathers,
                    hasWings: true, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(1.00f, 0.82f, 0.30f),
                    secondaryColor: new MountRgbColor(0.86f, 0.90f, 0.98f),
                    coreColor: new MountRgbColor(1.00f, 0.99f, 0.94f),
                    groundSigilTexturePath: TexFeather,
                    particleTexturePath: TexFeather,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexClockwork,
                    particleScale: 0.49f, auraLightIntensity: 1.90f, auraLightRange: 6.4f,
                    locomotionBobAmplitude: 0.114f, locomotionBobFrequency: 2.5f,
                    wingSwayAmplitudeDeg: 6.6f, stridePitchDeg: 3.8f,
                    spawnWingtipTrails: true, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: false,
                    steppingPlatformInterval: 0.24f, steppingPlatformRadius: 1.60f, orbitingRingCount: 3,
                    emissivePulseSpeed: 2.8f, emissivePulseMin: 0.88f, emissivePulseMax: 1.62f,
                    summaryKey: "mount.vfx.seraphic_sixwing_griffin"),

                new MountVfxProfile(
                    id: "mount_astral_kraken_glider",
                    style: MountVfxStyle.AstralKraken,
                    groundTrailKind: MountGroundTrailKind.AstralTentacleMist,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.48f, 0.56f, 1.00f),
                    secondaryColor: new MountRgbColor(0.30f, 0.22f, 0.82f),
                    coreColor: new MountRgbColor(0.86f, 0.99f, 1.00f),
                    groundSigilTexturePath: TexSoftGlow,
                    particleTexturePath: TexPetalSpore,
                    ribbonTexturePath: TexAuroraRibbon,
                    haloTexturePath: TexEclipseHalo,
                    particleScale: 0.47f, auraLightIntensity: 1.82f, auraLightRange: 6.0f,
                    locomotionBobAmplitude: 0.122f, locomotionBobFrequency: 2.1f,
                    wingSwayAmplitudeDeg: 4.8f, stridePitchDeg: 3.5f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.17f, steppingPlatformRadius: 1.44f, orbitingRingCount: 2,
                    emissivePulseSpeed: 2.3f, emissivePulseMin: 0.82f, emissivePulseMax: 1.54f,
                    summaryKey: "mount.vfx.astral_kraken_glider"),

                new MountVfxProfile(
                    id: "mount_obsidian_arachnid",
                    style: MountVfxStyle.ObsidianRavager,
                    groundTrailKind: MountGroundTrailKind.ObsidianWebRunes,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(1.00f, 0.42f, 0.12f),
                    secondaryColor: new MountRgbColor(0.44f, 0.18f, 0.62f),
                    coreColor: new MountRgbColor(1.00f, 0.82f, 0.42f),
                    groundSigilTexturePath: TexHexCircuit,
                    particleTexturePath: TexFlameWisp,
                    ribbonTexturePath: TexFlameWisp,
                    haloTexturePath: TexArcaneRune,
                    particleScale: 0.43f, auraLightIntensity: 1.72f, auraLightRange: 5.4f,
                    locomotionBobAmplitude: 0.084f, locomotionBobFrequency: 5.0f,
                    wingSwayAmplitudeDeg: 2.6f, stridePitchDeg: 4.9f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.13f, steppingPlatformRadius: 1.26f, orbitingRingCount: 1,
                    emissivePulseSpeed: 3.9f, emissivePulseMin: 0.80f, emissivePulseMax: 1.58f,
                    summaryKey: "mount.vfx.obsidian_arachnid"),

                new MountVfxProfile(
                    id: "mount_glacial_aegis_bear",
                    style: MountVfxStyle.GlacialAegisBear,
                    groundTrailKind: MountGroundTrailKind.GlacialAegisSeals,
                    hasWings: false, isHoverVehicle: false,
                    primaryColor: new MountRgbColor(0.30f, 0.86f, 1.00f),
                    secondaryColor: new MountRgbColor(0.96f, 0.80f, 0.36f),
                    coreColor: new MountRgbColor(0.94f, 0.99f, 1.00f),
                    groundSigilTexturePath: TexArcaneRune,
                    particleTexturePath: TexCrystalShard,
                    ribbonTexturePath: TexShockRing,
                    haloTexturePath: TexClockwork,
                    particleScale: 0.48f, auraLightIntensity: 1.76f, auraLightRange: 5.8f,
                    locomotionBobAmplitude: 0.080f, locomotionBobFrequency: 3.0f,
                    wingSwayAmplitudeDeg: 2.2f, stridePitchDeg: 4.3f,
                    spawnWingtipTrails: false, spawnThrusterPlumes: false,
                    spawnOrbitingHalo: true, spawnSteppingPlatforms: true,
                    steppingPlatformInterval: 0.19f, steppingPlatformRadius: 1.52f, orbitingRingCount: 2,
                    emissivePulseSpeed: 2.5f, emissivePulseMin: 0.84f, emissivePulseMax: 1.52f,
                    summaryKey: "mount.vfx.glacial_aegis_bear")
            };
        }
    }
}
