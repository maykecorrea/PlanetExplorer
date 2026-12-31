using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Estilo fisico de propulsao a jato/plasma usado para calibrar plumas, aneis Mach e particulas em Core/Presentation.
    /// </summary>
    public enum ShipPropulsionStyle
    {
        AfterburnerJet = 0,
        SolarPlasmaJet = 1,
        IonCryoJet = 2,
        VoltaicStormJet = 3,
        AbyssalVoidFlame = 4
    }

    /// <summary>
    /// Cor RGB linear/HDR pura do dominio Core (sem dependencia de UnityEngine).
    /// </summary>
    public readonly struct ShipRgb
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;

        public ShipRgb(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        public float MaxChannel => Math.Max(R, Math.Max(G, B));

        public ShipRgb Scale(float factor)
        {
            return new ShipRgb(R * factor, G * factor, B * factor);
        }

        public override string ToString()
        {
            return $"({R:0.###}, {G:0.###}, {B:0.###})";
        }
    }

    /// <summary>
    /// Especificacao geometrica normalizada de um bocal de exaustao medida no Blender 4.0.2
    /// em espaco local Unity-LH (+X direita, +Y cima, +Z nariz, -Z traseira, maxExt = 1.0).
    /// </summary>
    public readonly struct ShipNozzleSpec
    {
        public readonly string Name;
        public readonly CosmicVec3 NormalizedLipPos;
        public readonly float InnerLipRadiusFrac;
        public readonly float InnerRecessFrac;
        public readonly float PlumeLengthScale;
        public readonly CosmicVec3 LocalExhaustDir;
        public readonly bool IsSecondaryVernier;

        public ShipNozzleSpec(
            string name,
            float nx,
            float ny,
            float nz,
            float innerLipRadiusFrac,
            float innerRecessFrac,
            float plumeLengthScale = 1.0f,
            float exhX = 0f,
            float exhY = 0f,
            float exhZ = -1f,
            bool isSecondaryVernier = false)
        {
            Name = name ?? string.Empty;
            NormalizedLipPos = new CosmicVec3(nx, ny, nz);
            InnerLipRadiusFrac = innerLipRadiusFrac < 0f ? 0f : innerLipRadiusFrac;
            InnerRecessFrac = innerRecessFrac < 0f ? 0f : innerRecessFrac;
            PlumeLengthScale = plumeLengthScale <= 0f ? 1.0f : plumeLengthScale;

            CosmicVec3 rawDir = new CosmicVec3(exhX, exhY, exhZ);
            LocalExhaustDir = rawDir.SqrMagnitude > 0.000001f
                ? rawDir.Normalized
                : new CosmicVec3(0f, 0f, -1f);
            IsSecondaryVernier = isSecondaryVernier;
        }
    }

    /// <summary>
    /// Paleta HDR calibrada para ACES Tonemapping e taxas base de particulas por estilo de propulsao.
    /// </summary>
    public sealed class ShipPropulsionPalette
    {
        public ShipPropulsionStyle Style { get; }
        public ShipRgb CoreHdr { get; }
        public ShipRgb OuterHdr { get; }
        public ShipRgb WakeHdr { get; }
        public ShipRgb MachHdr { get; }
        public ShipRgb SmokeMid { get; }
        public ShipRgb SmokeTip { get; }
        public ShipRgb LightColor { get; }
        public float FireRate { get; }
        public float SparkRate { get; }
        public float SmokeRate { get; }
        public float SmokeAlpha { get; }

        public ShipPropulsionPalette(
            ShipPropulsionStyle style,
            ShipRgb coreHdr,
            ShipRgb outerHdr,
            ShipRgb wakeHdr,
            ShipRgb machHdr,
            ShipRgb smokeMid,
            ShipRgb smokeTip,
            ShipRgb lightColor,
            float fireRate,
            float sparkRate,
            float smokeRate,
            float smokeAlpha)
        {
            Style = style;
            CoreHdr = coreHdr;
            OuterHdr = outerHdr;
            WakeHdr = wakeHdr;
            MachHdr = machHdr;
            SmokeMid = smokeMid;
            SmokeTip = smokeTip;
            LightColor = lightColor;
            FireRate = fireRate;
            SparkRate = sparkRate;
            SmokeRate = smokeRate;
            SmokeAlpha = smokeAlpha;
        }
    }

    /// <summary>
    /// Perfil completo de bocais e propulsao de uma nave do catalogo (13 jogaveis + Gota + 6 inimigas).
    /// </summary>
    public sealed class ShipPropulsionProfile
    {
        public string ShipId { get; }
        public string Callsign { get; }
        public ShipPropulsionStyle Style { get; }
        public IReadOnlyList<ShipNozzleSpec> Nozzles { get; }
        public ShipPropulsionPalette Palette { get; }
        public bool IsMeasuredInBlender { get; }

        public ShipPropulsionProfile(
            string shipId,
            string callsign,
            ShipPropulsionStyle style,
            ShipNozzleSpec[] nozzles,
            ShipPropulsionPalette palette,
            bool isMeasuredInBlender)
        {
            ShipId = shipId ?? string.Empty;
            Callsign = callsign ?? string.Empty;
            Style = style;
            Nozzles = Array.AsReadOnly(nozzles ?? Array.Empty<ShipNozzleSpec>());
            Palette = palette;
            IsMeasuredInBlender = isMeasuredInBlender;
        }
    }

    /// <summary>
    /// Catalogo unico e puro (Core, sem UnityEngine) com os 20 perfis de bocais medidos no Blender 4.0.2
    /// e paletas fisicas HDR calibradas para evitar blowout branco acima de 3.2.
    /// </summary>
    public static class ShipNozzleProfileCatalog
    {
        public const string DefaultShipId = "ship_sovereign_cosmic";

        private static readonly ShipPropulsionPalette HologramDimPalette = new ShipPropulsionPalette(
            ShipPropulsionStyle.IonCryoJet,
            coreHdr: new ShipRgb(0.22f, 0.96f, 1.92f),
            outerHdr: new ShipRgb(0.04f, 0.48f, 1.38f),
            wakeHdr: new ShipRgb(0.02f, 0.16f, 0.82f),
            machHdr: new ShipRgb(0.18f, 1.10f, 2.04f),
            smokeMid: new ShipRgb(0.14f, 0.28f, 0.46f),
            smokeTip: new ShipRgb(0.05f, 0.09f, 0.17f),
            lightColor: new ShipRgb(0.14f, 0.72f, 1.00f),
            fireRate: 0f,
            sparkRate: 0f,
            smokeRate: 0f,
            smokeAlpha: 0f);

        private static readonly ShipPropulsionPalette IonCryoPalette = new ShipPropulsionPalette(
            ShipPropulsionStyle.IonCryoJet,
            coreHdr: new ShipRgb(0.26f, 1.38f, 2.75f),
            outerHdr: new ShipRgb(0.05f, 0.68f, 2.18f),
            wakeHdr: new ShipRgb(0.02f, 0.24f, 1.36f),
            machHdr: new ShipRgb(0.24f, 1.56f, 2.95f),
            smokeMid: new ShipRgb(0.10f, 0.26f, 0.48f),
            smokeTip: new ShipRgb(0.03f, 0.08f, 0.16f),
            lightColor: new ShipRgb(0.14f, 0.74f, 1.00f),
            fireRate: 16f,
            sparkRate: 12f,
            smokeRate: 5.5f,
            smokeAlpha: 0.11f);

        private static readonly ShipPropulsionPalette SolarPlasmaPalette = new ShipPropulsionPalette(
            ShipPropulsionStyle.SolarPlasmaJet,
            coreHdr: new ShipRgb(3.05f, 2.42f, 1.05f),
            outerHdr: new ShipRgb(2.45f, 1.18f, 0.14f),
            wakeHdr: new ShipRgb(1.38f, 0.36f, 0.05f),
            machHdr: new ShipRgb(0.76f, 1.78f, 2.65f),
            smokeMid: new ShipRgb(0.48f, 0.36f, 0.24f),
            smokeTip: new ShipRgb(0.14f, 0.16f, 0.22f),
            lightColor: new ShipRgb(1.00f, 0.68f, 0.20f),
            fireRate: 22f,
            sparkRate: 16f,
            smokeRate: 7f,
            smokeAlpha: 0.16f);

        private static readonly ShipPropulsionPalette AfterburnerAmberCrimsonPalette = new ShipPropulsionPalette(
            ShipPropulsionStyle.AfterburnerJet,
            coreHdr: new ShipRgb(2.92f, 2.15f, 0.92f),
            outerHdr: new ShipRgb(2.38f, 0.62f, 0.09f),
            wakeHdr: new ShipRgb(1.24f, 0.13f, 0.04f),
            machHdr: new ShipRgb(2.52f, 1.24f, 0.44f),
            smokeMid: new ShipRgb(0.44f, 0.34f, 0.28f),
            smokeTip: new ShipRgb(0.14f, 0.13f, 0.15f),
            lightColor: new ShipRgb(1.00f, 0.48f, 0.14f),
            fireRate: 24f,
            sparkRate: 18f,
            smokeRate: 9f,
            smokeAlpha: 0.22f);

        private static readonly ShipPropulsionPalette VoltaicStormPalette = new ShipPropulsionPalette(
            ShipPropulsionStyle.VoltaicStormJet,
            coreHdr: new ShipRgb(1.52f, 2.05f, 3.05f),
            outerHdr: new ShipRgb(0.58f, 1.05f, 2.52f),
            wakeHdr: new ShipRgb(0.34f, 0.18f, 1.48f),
            machHdr: new ShipRgb(1.85f, 2.15f, 3.00f),
            smokeMid: new ShipRgb(0.28f, 0.34f, 0.58f),
            smokeTip: new ShipRgb(0.10f, 0.10f, 0.22f),
            lightColor: new ShipRgb(0.52f, 0.72f, 1.00f),
            fireRate: 20f,
            sparkRate: 22f,
            smokeRate: 7f,
            smokeAlpha: 0.15f);

        private static readonly ShipPropulsionPalette AbyssalVioletPalette = new ShipPropulsionPalette(
            ShipPropulsionStyle.AbyssalVoidFlame,
            coreHdr: new ShipRgb(2.18f, 0.92f, 2.95f),
            outerHdr: new ShipRgb(1.24f, 0.24f, 2.38f),
            wakeHdr: new ShipRgb(0.42f, 0.05f, 1.12f),
            machHdr: new ShipRgb(2.35f, 1.18f, 2.90f),
            smokeMid: new ShipRgb(0.26f, 0.14f, 0.36f),
            smokeTip: new ShipRgb(0.09f, 0.06f, 0.14f),
            lightColor: new ShipRgb(0.76f, 0.28f, 1.00f),
            fireRate: 22f,
            sparkRate: 18f,
            smokeRate: 8.5f,
            smokeAlpha: 0.20f);

        private static readonly ShipPropulsionPalette AbyssalCrimsonPalette = new ShipPropulsionPalette(
            ShipPropulsionStyle.AbyssalVoidFlame,
            coreHdr: new ShipRgb(3.02f, 1.38f, 0.88f),
            outerHdr: new ShipRgb(2.42f, 0.24f, 0.34f),
            wakeHdr: new ShipRgb(1.18f, 0.06f, 0.14f),
            machHdr: new ShipRgb(2.75f, 0.92f, 1.08f),
            smokeMid: new ShipRgb(0.38f, 0.15f, 0.16f),
            smokeTip: new ShipRgb(0.10f, 0.06f, 0.08f),
            lightColor: new ShipRgb(1.00f, 0.24f, 0.28f),
            fireRate: 24f,
            sparkRate: 18f,
            smokeRate: 9.5f,
            smokeAlpha: 0.21f);

        private static readonly ShipPropulsionPalette AbyssalCrimsonOrangePalette = new ShipPropulsionPalette(
            ShipPropulsionStyle.AbyssalVoidFlame,
            coreHdr: new ShipRgb(3.05f, 1.78f, 0.82f),
            outerHdr: new ShipRgb(2.48f, 0.44f, 0.14f),
            wakeHdr: new ShipRgb(1.26f, 0.10f, 0.06f),
            machHdr: new ShipRgb(2.78f, 1.26f, 0.56f),
            smokeMid: new ShipRgb(0.42f, 0.18f, 0.14f),
            smokeTip: new ShipRgb(0.11f, 0.07f, 0.07f),
            lightColor: new ShipRgb(1.00f, 0.36f, 0.16f),
            fireRate: 25f,
            sparkRate: 20f,
            smokeRate: 10f,
            smokeAlpha: 0.22f);

        private static readonly ShipPropulsionProfile[] ProfilesArray = BuildProfiles();
        private static readonly IReadOnlyList<ShipPropulsionProfile> ProfilesReadOnly = Array.AsReadOnly(ProfilesArray);
        private static readonly Dictionary<string, ShipPropulsionProfile> ById = BuildById(ProfilesArray);
        private static readonly Dictionary<string, string> Aliases = BuildAliases(ProfilesArray);

        public static IReadOnlyList<ShipPropulsionProfile> All => ProfilesReadOnly;

        public static string NormalizeShipKey(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            string key = raw.Trim().Replace('\\', '/');
            int lastSlash = key.LastIndexOf('/');
            if (lastSlash >= 0 && lastSlash + 1 < key.Length)
                key = key.Substring(lastSlash + 1);

            key = key.Trim().ToLowerInvariant();
            key = StripSuffix(key, ".fbx");
            key = StripSuffix(key, ".prefab");
            key = StripSuffix(key, "(clone)");
            key = key.Trim();

            if (Aliases.TryGetValue(key, out string canonical))
                return canonical;

            return key;
        }

        public static bool TryGet(string shipIdOrAlias, out ShipPropulsionProfile profile)
        {
            string key = NormalizeShipKey(shipIdOrAlias);
            if (!string.IsNullOrEmpty(key) && ById.TryGetValue(key, out profile))
                return true;

            profile = null;
            return false;
        }

        public static ShipPropulsionProfile Get(string shipIdOrAlias)
        {
            return TryGet(shipIdOrAlias, out ShipPropulsionProfile profile)
                ? profile
                : ById[DefaultShipId];
        }

        public static IReadOnlyList<ShipNozzleSpec> ResolveNozzles(string shipIdOrAlias)
        {
            return Get(shipIdOrAlias).Nozzles;
        }

        public static ShipPropulsionStyle ResolveStyle(string shipIdOrAlias)
        {
            return Get(shipIdOrAlias).Style;
        }

        public static ShipPropulsionPalette ResolvePalette(string shipIdOrAlias, bool hologramDim = false)
        {
            if (hologramDim)
                return HologramDimPalette;

            return Get(shipIdOrAlias).Palette;
        }

        private static string StripSuffix(string value, string suffix)
        {
            if (value.EndsWith(suffix, StringComparison.Ordinal))
                return value.Substring(0, value.Length - suffix.Length);
            return value;
        }

        private static Dictionary<string, ShipPropulsionProfile> BuildById(ShipPropulsionProfile[] profiles)
        {
            var dict = new Dictionary<string, ShipPropulsionProfile>(profiles.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < profiles.Length; i++)
            {
                dict[profiles[i].ShipId] = profiles[i];
            }
            return dict;
        }

        private static Dictionary<string, string> BuildAliases(ShipPropulsionProfile[] profiles)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "ship_cosmic_base", "ship_sovereign_cosmic" },
                { "hangar_starfighter_light", "ship_falcon_light" },
                { "ship_vyper_t1", "ship_anu_solar_interceptor" },
                { "ship_titan_mk2", "ship_anu_missile_cruiser" },
                { "ship_interceptor_t1", "ship_anu_solar_interceptor" },
                { "ship_interceptor_upg", "ship_anu_solar_interceptor" },
                { "ship_bomber_t1", "ship_anu_missile_cruiser" },
                { "ship_bomber_upg", "ship_anu_missile_cruiser" },
                { "ship_artillery_t1", "ship_anu_railgun_destroyer" },
                { "ship_artillery_upg", "ship_anu_railgun_destroyer" },
                { "enemy_ship_01", "enemy_void_interceptor" },
                { "enemy_ship_02", "enemy_archon_cruiser" },
                { "enemy_ship_03", "enemy_leviathan_dreadnought" },
                { "orbital_boss", "enemy_leviathan_dreadnought" },
                { "e_orbital_boss", "enemy_leviathan_dreadnought" },
                { "enemy_dreadnought", "enemy_leviathan_dreadnought" },
                { "p_flagship_mothership", "mothership_droplet_flight" }
            };

            for (int i = 0; i < profiles.Length; i++)
            {
                ShipPropulsionProfile p = profiles[i];
                if (!string.IsNullOrEmpty(p.Callsign))
                    map[p.Callsign.ToLowerInvariant()] = p.ShipId;
            }

            return map;
        }

        private static ShipPropulsionProfile[] BuildProfiles()
        {
            return new[]
            {
                // 1. ANU-00 Sovereign Cosmic (4)
                new ShipPropulsionProfile(
                    "ship_sovereign_cosmic", "ANU-00", ShipPropulsionStyle.IonCryoJet,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Upper",  0.0003f,  0.1788f, -0.9732f, 0.0600f, 0.0500f, 1.08f),
                        new ShipNozzleSpec("Center_Lower", -0.0009f, -0.0432f, -0.9723f, 0.0470f, 0.0390f, 0.94f),
                        new ShipNozzleSpec("Port_Wing",    -0.3856f, -0.0194f, -0.8196f, 0.0630f, 0.0560f, 1.00f),
                        new ShipNozzleSpec("Stbd_Wing",     0.3855f, -0.0204f, -0.8193f, 0.0610f, 0.0560f, 1.00f)
                    },
                    IonCryoPalette, true),

                // 2. XF-01 Falcon Light (2, exaustao inclinada medida no Blender)
                new ShipPropulsionProfile(
                    "ship_falcon_light", "XF-01", ShipPropulsionStyle.IonCryoJet,
                    new[]
                    {
                        new ShipNozzleSpec("East_Main", -0.0070f, 0.0625f, -0.8780f, 0.0488f, 0.0351f, 1.18f, -0.2963f, 0f, -0.9551f),
                        new ShipNozzleSpec("West_Main", -0.3949f, 0.0633f, -0.7543f, 0.0469f, 0.0338f, 1.18f, -0.2963f, 0f, -0.9551f)
                    },
                    IonCryoPalette, true),

                // 3. ANU-F1 Solar Interceptor (3)
                new ShipPropulsionProfile(
                    "ship_anu_solar_interceptor", "ANU-F1", ShipPropulsionStyle.SolarPlasmaJet,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Main",  0.0000f, -0.0376f, -0.9661f, 0.0460f, 0.0100f, 1.18f),
                        new ShipNozzleSpec("Port_Main",   -0.1902f, -0.0833f, -0.9655f, 0.0430f, 0.0100f, 1.04f),
                        new ShipNozzleSpec("Stbd_Main",    0.1902f, -0.0833f, -0.9655f, 0.0430f, 0.0100f, 1.04f)
                    },
                    SolarPlasmaPalette, true),

                // 4. ANU-S2 Astrolabe Frigate (4)
                new ShipPropulsionProfile(
                    "ship_anu_astrolabe_frigate", "ANU-S2", ShipPropulsionStyle.IonCryoJet,
                    new[]
                    {
                        new ShipNozzleSpec("Port_Upper", -0.1630f, -0.0860f, -0.8758f, 0.0380f, 0.0060f, 0.94f),
                        new ShipNozzleSpec("Stbd_Upper",  0.1630f, -0.0860f, -0.8758f, 0.0380f, 0.0060f, 0.94f),
                        new ShipNozzleSpec("Port_Lower", -0.1630f, -0.2060f, -0.8816f, 0.0420f, 0.0055f, 1.06f),
                        new ShipNozzleSpec("Stbd_Lower",  0.1630f, -0.2060f, -0.8816f, 0.0420f, 0.0055f, 1.06f)
                    },
                    IonCryoPalette, true),

                // 5. ANU-R3 Railgun Destroyer (4)
                new ShipPropulsionProfile(
                    "ship_anu_railgun_destroyer", "ANU-R3", ShipPropulsionStyle.IonCryoJet,
                    new[]
                    {
                        new ShipNozzleSpec("Port_Upper", -0.1150f, -0.0100f, -0.9864f, 0.0420f, 0.0240f, 1.08f),
                        new ShipNozzleSpec("Stbd_Upper",  0.1150f, -0.0100f, -0.9864f, 0.0420f, 0.0240f, 1.08f),
                        new ShipNozzleSpec("Port_Lower", -0.1150f, -0.1180f, -0.9864f, 0.0420f, 0.0120f, 1.08f),
                        new ShipNozzleSpec("Stbd_Lower",  0.1150f, -0.1180f, -0.9864f, 0.0420f, 0.0120f, 1.08f)
                    },
                    IonCryoPalette, true),

                // 6. ANU-M3 Missile Cruiser (7)
                new ShipPropulsionProfile(
                    "ship_anu_missile_cruiser", "ANU-M3", ShipPropulsionStyle.SolarPlasmaJet,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Main",  0.0000f, -0.0780f, -0.9860f, 0.0520f, 0.0100f, 1.18f),
                        new ShipNozzleSpec("Port_Upper",  -0.1420f, -0.0180f, -0.9562f, 0.0380f, 0.0065f, 1.02f),
                        new ShipNozzleSpec("Stbd_Upper",   0.1420f, -0.0180f, -0.9562f, 0.0380f, 0.0065f, 1.02f),
                        new ShipNozzleSpec("Port_Lower",  -0.1420f, -0.1550f, -0.9180f, 0.0420f, 0.0060f, 1.00f),
                        new ShipNozzleSpec("Stbd_Lower",   0.1420f, -0.1550f, -0.9180f, 0.0420f, 0.0060f, 1.00f),
                        new ShipNozzleSpec("Port_Outer",  -0.2420f, -0.0840f, -0.9026f, 0.0220f, 0.0140f, 0.84f, isSecondaryVernier: true),
                        new ShipNozzleSpec("Stbd_Outer",   0.2420f, -0.0840f, -0.9026f, 0.0220f, 0.0140f, 0.84f, isSecondaryVernier: true)
                    },
                    SolarPlasmaPalette, true),

                // 7. ANU-Z4 Ziggurat Battlecruiser (6)
                new ShipPropulsionProfile(
                    "ship_anu_ziggurat_battlecruiser", "ANU-Z4", ShipPropulsionStyle.SolarPlasmaJet,
                    new[]
                    {
                        new ShipNozzleSpec("Port_Upper", -0.0880f,  0.0600f, -0.9871f, 0.0460f, 0.0060f, 1.08f),
                        new ShipNozzleSpec("Stbd_Upper",  0.0880f,  0.0600f, -0.9871f, 0.0460f, 0.0060f, 1.08f),
                        new ShipNozzleSpec("Port_Lower", -0.0880f, -0.1060f, -0.9657f, 0.0470f, 0.0070f, 1.12f),
                        new ShipNozzleSpec("Stbd_Lower",  0.0880f, -0.1060f, -0.9657f, 0.0470f, 0.0070f, 1.12f),
                        new ShipNozzleSpec("Port_Flank", -0.2050f, -0.0220f, -0.9209f, 0.0360f, 0.0065f, 0.94f, isSecondaryVernier: true),
                        new ShipNozzleSpec("Stbd_Flank",  0.2050f, -0.0220f, -0.9209f, 0.0360f, 0.0065f, 0.94f, isSecondaryVernier: true)
                    },
                    SolarPlasmaPalette, true),

                // 8. ANU-X5 Ark Planetary (8, coordenadas simetricas preservadas de MotherShipThrusterVfxController)
                new ShipPropulsionProfile(
                    "ship_anu_ark_planetary", "ANU-X5", ShipPropulsionStyle.IonCryoJet,
                    new[]
                    {
                        new ShipNozzleSpec("Port_Upper_Inner", -0.13186f, -0.01518f, -0.97417f, 0.0334f, 0.0034f, 1.14f),
                        new ShipNozzleSpec("Stbd_Upper_Inner",  0.13186f, -0.01518f, -0.97417f, 0.0334f, 0.0034f, 1.14f),
                        new ShipNozzleSpec("Port_Upper_Outer", -0.26098f, -0.05257f, -0.95025f, 0.0296f, 0.0044f, 1.04f),
                        new ShipNozzleSpec("Stbd_Upper_Outer",  0.26098f, -0.05257f, -0.95025f, 0.0296f, 0.0044f, 1.04f),
                        new ShipNozzleSpec("Port_Lower_Inner", -0.13117f, -0.17800f, -0.96063f, 0.0332f, 0.0029f, 1.10f),
                        new ShipNozzleSpec("Stbd_Lower_Inner",  0.13117f, -0.17800f, -0.96063f, 0.0332f, 0.0029f, 1.10f),
                        new ShipNozzleSpec("Port_Lower_Outer", -0.25911f, -0.18291f, -0.94697f, 0.0265f, 0.0032f, 0.96f),
                        new ShipNozzleSpec("Stbd_Lower_Outer",  0.25911f, -0.18291f, -0.94697f, 0.0265f, 0.0032f, 0.96f)
                    },
                    IonCryoPalette, true),

                // 9. ARC-F1 Void Scythe (2, violeta abissal)
                new ShipPropulsionProfile(
                    "ship_archon_void_scythe", "ARC-F1", ShipPropulsionStyle.AbyssalVoidFlame,
                    new[]
                    {
                        new ShipNozzleSpec("Port_Main", -0.1800f, -0.0850f, -0.7631f, 0.0480f, 0.0040f, 1.14f),
                        new ShipNozzleSpec("Stbd_Main",  0.1800f, -0.0850f, -0.7631f, 0.0480f, 0.0040f, 1.14f)
                    },
                    AbyssalVioletPalette, true),

                // 10. ARC-T2 Lightning Lance (5)
                new ShipPropulsionProfile(
                    "ship_archon_lightning_lance", "ARC-T2", ShipPropulsionStyle.VoltaicStormJet,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Main",  0.0000f, -0.0051f, -0.9871f, 0.0480f, 0.0050f, 1.16f),
                        new ShipNozzleSpec("Port_Mid",    -0.1750f, -0.0150f, -0.9439f, 0.0385f, 0.0045f, 0.98f),
                        new ShipNozzleSpec("Stbd_Mid",     0.1750f, -0.0150f, -0.9439f, 0.0385f, 0.0045f, 0.98f),
                        new ShipNozzleSpec("Port_Lower",  -0.1225f, -0.1288f, -0.9209f, 0.0400f, 0.0045f, 1.02f),
                        new ShipNozzleSpec("Stbd_Lower",   0.1225f, -0.1288f, -0.9209f, 0.0400f, 0.0045f, 1.02f)
                    },
                    VoltaicStormPalette, true),

                // 11. ARC-D4 Siege Dreadnought (6, carmesim abissal)
                new ShipPropulsionProfile(
                    "ship_archon_siege_dreadnought", "ARC-D4", ShipPropulsionStyle.AbyssalVoidFlame,
                    new[]
                    {
                        new ShipNozzleSpec("Top_Center",   0.0000f,  0.0900f, -0.9631f, 0.0370f, 0.0050f, 1.00f),
                        new ShipNozzleSpec("Port_Mid",    -0.1180f, -0.0180f, -0.9469f, 0.0410f, 0.0060f, 1.06f),
                        new ShipNozzleSpec("Stbd_Mid",     0.1180f, -0.0180f, -0.9469f, 0.0410f, 0.0060f, 1.06f),
                        new ShipNozzleSpec("Center_Core",  0.0000f, -0.0820f, -0.9613f, 0.0320f, 0.0045f, 0.96f),
                        new ShipNozzleSpec("Port_Lower",  -0.0768f, -0.1808f, -0.9464f, 0.0300f, 0.0060f, 0.94f),
                        new ShipNozzleSpec("Stbd_Lower",   0.0768f, -0.1808f, -0.9464f, 0.0300f, 0.0060f, 0.94f)
                    },
                    AbyssalCrimsonPalette, true),

                // 12. ARC-L4 Singularity Leviathan (4, violeta abissal)
                new ShipPropulsionProfile(
                    "ship_archon_singularity_leviathan", "ARC-L4", ShipPropulsionStyle.AbyssalVoidFlame,
                    new[]
                    {
                        new ShipNozzleSpec("Top_Center",  0.0000f,  0.0542f, -0.9771f, 0.0360f, 0.0040f, 1.06f),
                        new ShipNozzleSpec("Port_Mid",   -0.1107f, -0.0485f, -0.9784f, 0.0370f, 0.0050f, 1.08f),
                        new ShipNozzleSpec("Stbd_Mid",    0.1107f, -0.0485f, -0.9784f, 0.0370f, 0.0050f, 1.08f),
                        new ShipNozzleSpec("Bot_Center",  0.0000f, -0.1822f, -0.9771f, 0.0360f, 0.0040f, 1.00f)
                    },
                    AbyssalVioletPalette, true),

                // 13. ARC-X5 World Eater (9, carmesim abissal)
                new ShipPropulsionProfile(
                    "ship_archon_world_eater", "ARC-X5", ShipPropulsionStyle.AbyssalVoidFlame,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Core",  0.0000f, -0.0050f, -0.8497f, 0.0600f, 0.0060f, 1.24f),
                        new ShipNozzleSpec("North",        0.0000f,  0.1680f, -0.8781f, 0.0400f, 0.0050f, 1.02f),
                        new ShipNozzleSpec("South",        0.0000f, -0.2050f, -0.8977f, 0.0420f, 0.0085f, 1.02f),
                        new ShipNozzleSpec("West",        -0.1780f, -0.0240f, -0.8800f, 0.0420f, 0.0050f, 1.04f),
                        new ShipNozzleSpec("East",         0.1780f, -0.0240f, -0.8800f, 0.0420f, 0.0050f, 1.04f),
                        new ShipNozzleSpec("NW",          -0.1220f,  0.1140f, -0.8773f, 0.0320f, 0.0060f, 0.90f, isSecondaryVernier: true),
                        new ShipNozzleSpec("NE",           0.1220f,  0.1140f, -0.8773f, 0.0320f, 0.0060f, 0.90f, isSecondaryVernier: true),
                        new ShipNozzleSpec("SW",          -0.1297f, -0.1340f, -0.8826f, 0.0320f, 0.0070f, 0.90f, isSecondaryVernier: true),
                        new ShipNozzleSpec("SE",           0.1297f, -0.1340f, -0.8826f, 0.0320f, 0.0070f, 0.90f, isSecondaryVernier: true)
                    },
                    AbyssalCrimsonPalette, true),

                // 14. DROPLET Mothership Droplet Flight (1)
                new ShipPropulsionProfile(
                    "mothership_droplet_flight", "DROPLET", ShipPropulsionStyle.IonCryoJet,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Main", 0.0f, 0.0f, -0.8677f, 0.1280f, 0.0040f, 1.28f)
                    },
                    IonCryoPalette, true),

                // 15. EN-FTR Enemy Space Fighter (1, carmesim abissal)
                new ShipPropulsionProfile(
                    "enemy_space_fighter", "EN-FTR", ShipPropulsionStyle.AbyssalVoidFlame,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Main", 0.0f, -0.0150f, -0.5600f, 0.0520f, 0.0100f, 1.12f)
                    },
                    AbyssalCrimsonPalette, true),

                // 16. EN-HVY Enemy Space Heavy (1, afterburner ambar-carmesim)
                new ShipPropulsionProfile(
                    "enemy_space_heavy", "EN-HVY", ShipPropulsionStyle.AfterburnerJet,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Main", 0.0f, -0.0100f, -0.8200f, 0.0640f, 0.0220f, 1.16f)
                    },
                    AfterburnerAmberCrimsonPalette, true),

                // 17. EN-SNP Enemy Space Sniper (1, voltaico)
                new ShipPropulsionProfile(
                    "enemy_space_sniper", "EN-SNP", ShipPropulsionStyle.VoltaicStormJet,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Main", 0.0f, 0.0f, -0.3500f, 0.0560f, 0.0040f, 1.10f)
                    },
                    VoltaicStormPalette, true),

                // 18. EN-VOID Enemy Void Interceptor (2, carmesim abissal)
                new ShipPropulsionProfile(
                    "enemy_void_interceptor", "EN-VOID", ShipPropulsionStyle.AbyssalVoidFlame,
                    new[]
                    {
                        new ShipNozzleSpec("Port_Main", -0.1800f, 0.0150f, -0.8261f, 0.0480f, 0.0260f, 1.14f),
                        new ShipNozzleSpec("Stbd_Main",  0.1800f, 0.0150f, -0.8261f, 0.0480f, 0.0260f, 1.14f)
                    },
                    AbyssalCrimsonPalette, true),

                // 19. EN-CRU Enemy Archon Cruiser (4, violeta abissal)
                new ShipPropulsionProfile(
                    "enemy_archon_cruiser", "EN-CRU", ShipPropulsionStyle.AbyssalVoidFlame,
                    new[]
                    {
                        new ShipNozzleSpec("Port_Upper", -0.1550f, -0.0250f, -0.9760f, 0.0460f, 0.0040f, 1.06f),
                        new ShipNozzleSpec("Stbd_Upper",  0.1550f, -0.0250f, -0.9760f, 0.0460f, 0.0040f, 1.06f),
                        new ShipNozzleSpec("Port_Lower", -0.1550f, -0.1530f, -0.9842f, 0.0460f, 0.0040f, 1.06f),
                        new ShipNozzleSpec("Stbd_Lower",  0.1550f, -0.1530f, -0.9842f, 0.0460f, 0.0040f, 1.06f)
                    },
                    AbyssalVioletPalette, true),

                // 20. EN-LEV Enemy Leviathan Dreadnought (5, carmesim-laranja abissal)
                new ShipPropulsionProfile(
                    "enemy_leviathan_dreadnought", "EN-LEV", ShipPropulsionStyle.AbyssalVoidFlame,
                    new[]
                    {
                        new ShipNozzleSpec("Center_Main",  0.0000f, -0.0750f, -0.9800f, 0.0510f, 0.0040f, 1.24f),
                        new ShipNozzleSpec("Port_Upper",  -0.1650f, -0.0150f, -0.9318f, 0.0282f, 0.0030f, 0.96f, isSecondaryVernier: true),
                        new ShipNozzleSpec("Stbd_Upper",   0.1650f, -0.0150f, -0.9318f, 0.0282f, 0.0030f, 0.96f, isSecondaryVernier: true),
                        new ShipNozzleSpec("Port_Lower",  -0.1650f, -0.1350f, -0.9338f, 0.0282f, 0.0030f, 0.96f, isSecondaryVernier: true),
                        new ShipNozzleSpec("Stbd_Lower",   0.1650f, -0.1350f, -0.9338f, 0.0282f, 0.0030f, 0.96f, isSecondaryVernier: true)
                    },
                    AbyssalCrimsonOrangePalette, true)
            };
        }
    }
}
