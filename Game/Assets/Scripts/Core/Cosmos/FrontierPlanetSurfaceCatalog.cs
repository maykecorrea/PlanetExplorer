using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using PlanetDiscover.Core;

namespace PlanetDiscover.Core.Cosmos
{
    public enum FrontierBiomeKind
    {
        Volcanic = 0,
        Temperate = 1,
        Oceanic = 2,
        Crystalline = 3,
        Arid = 4
    }

    /// <summary>
    /// Normalized RGB color (0..1) in pure C# with no UnityEngine dependency.
    /// </summary>
    [Serializable]
    public sealed class FrontierPlanetColor3
    {
        public float R;
        public float G;
        public float B;

        public FrontierPlanetColor3()
        {
        }

        public FrontierPlanetColor3(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }
    }

    /// <summary>
    /// Playable surface/outpost specification for one of the 12 frontier planets
    /// that did not have a dedicated playable surface scene (<c>planet_vulcan</c> +
    /// 11 <see cref="StarGalaxySystem.ExtraCosmosConquestPlanetIds"/>).
    /// All model paths are relative to <c>Game/Assets/Resources/</c> without extension.
    /// </summary>
    [Serializable]
    public sealed class FrontierPlanetSurfaceSpec
    {
        public string PlanetId = "";
        public string DisplayName = "";
        public FrontierBiomeKind Biome;
        public FactionId FactionId;
        public int MinLevel;
        public int DangerTier;
        public float RadiusMeters = 132f;
        public float HeightAmplitude = 3.2f;
        public float TerrainNoiseFreq = 0.045f;

        public FrontierPlanetColor3 GroundColor = new FrontierPlanetColor3();
        public FrontierPlanetColor3 SecondaryGroundColor = new FrontierPlanetColor3();
        public FrontierPlanetColor3 AccentColor = new FrontierPlanetColor3();
        public FrontierPlanetColor3 SkyTopColor = new FrontierPlanetColor3();
        public FrontierPlanetColor3 SkyHorizonColor = new FrontierPlanetColor3();
        public FrontierPlanetColor3 FogColor = new FrontierPlanetColor3();
        public float FogDensity = 0.0022f;
        public FrontierPlanetColor3 SunColor = new FrontierPlanetColor3(1f, 0.96f, 0.90f);
        public float SunIntensity = 1.85f;

        public string HazardKind = "None";
        public string BossCreepId = "";
        public string BossTitle = "";
        public string AltarTitlePt = "";
        public string AltarTitleEn = "";
        public string AltarTitleEs = "";
        public string RelicRewardTag = "";

        public string OrbitalPropModelPath = "";
        public string[] SurfacePropPaths = Array.Empty<string>();
        public string BossModelFallbackPath = "";

        public string PrimaryGeneralId = "";
        public string SecondaryGeneralId = "";
        public bool ConquestAvailable = true;

        public string GreetingPt = "";
        public string GreetingEn = "";
        public string GreetingEs = "";
        public string LorePt = "";
        public string LoreEn = "";
        public string LoreEs = "";

        public string GetLocalizedTitle(GameLanguage lang)
        {
            return FrontierPlanetSurfaceCatalog.GetLocalizedPlanetTitle(PlanetId, lang, DisplayName);
        }

        public string GetLocalizedLore(GameLanguage lang)
        {
            return FrontierPlanetSurfaceCatalog.GetLocalizedPlanetLore(PlanetId, lang, LorePt, LoreEn);
        }

        public string GetLocalizedPrompt(GameLanguage lang)
        {
            string altar = GetLocalizedAltarTitle(lang);
            string template = FrontierPlanetSurfaceCatalog.GetLocalizedText("prompt.altar", lang);
            return string.Format(template, altar);
        }

        public string GetLocalizedAltarTitle(GameLanguage lang)
        {
            return FrontierPlanetSurfaceCatalog.GetLocalizedPlanetAltarTitle(PlanetId, lang, AltarTitlePt, AltarTitleEn);
        }

        public string GetLocalizedGreeting(GameLanguage lang)
        {
            return FrontierPlanetSurfaceCatalog.GetLocalizedPlanetGreeting(PlanetId, lang, GreetingPt, GreetingEn);
        }

        public string GetLocalizedBossTitle(GameLanguage lang)
        {
            return FrontierPlanetSurfaceCatalog.GetLocalizedPlanetBossTitle(PlanetId, lang, BossTitle);
        }
    }

    /// <summary>
    /// Pure-Core catalog defining complete walkable surface/outpost specifications for the
    /// 12 frontier planets lacking dedicated <c>.unity</c> surface scenes.
    /// Parity aligned with <c>StarGalaxySystem.cs</c> and <c>SquadPlanetTheaterCatalog.cs</c>.
    /// Does not modify <see cref="StarGalaxySystem.Planets"/> (11) or
    /// <see cref="StarGalaxySystem.ExtraConquestAndWaypointPlanets"/> (13).
    /// </summary>
    public static class FrontierPlanetSurfaceCatalog
    {
        public const int FrontierPlanetCount = 12;
        public const string VulcanPlanetId = "planet_vulcan";
        public const string DefaultFallbackPlanetId = "cosmos_planet_12";

        private sealed class LocalizedEntry
        {
            public readonly string En;
            public readonly string Br;
            public readonly string Pt;
            public readonly string Ch;
            public readonly string Fr;
            public readonly string Al;
            public readonly string Ar;

            public LocalizedEntry(string en, string br, string pt, string ch, string fr, string al, string ar)
            {
                En = en;
                Br = br;
                Pt = pt;
                Ch = ch;
                Fr = fr;
                Al = al;
                Ar = ar;
            }

            public string Pick(GameLanguage lang)
            {
                switch (lang)
                {
                    case GameLanguage.BR: return Br;
                    case GameLanguage.PT: return Pt;
                    case GameLanguage.CH: return Ch;
                    case GameLanguage.FR: return Fr;
                    case GameLanguage.AL: return Al;
                    case GameLanguage.AR: return Ar;
                    default: return En;
                }
            }
        }

        private sealed class PlanetLocalizationPack
        {
            public readonly LocalizedEntry Title;
            public readonly LocalizedEntry AltarTitle;
            public readonly LocalizedEntry BossTitle;
            public readonly LocalizedEntry Greeting;
            public readonly LocalizedEntry Lore;

            public PlanetLocalizationPack(
                LocalizedEntry title,
                LocalizedEntry altarTitle,
                LocalizedEntry bossTitle,
                LocalizedEntry greeting,
                LocalizedEntry lore)
            {
                Title = title;
                AltarTitle = altarTitle;
                BossTitle = bossTitle;
                Greeting = greeting;
                Lore = lore;
            }
        }

        private static readonly FrontierPlanetSurfaceSpec[] SpecArray = BuildSpecs();
        private static readonly ReadOnlyCollection<FrontierPlanetSurfaceSpec> ReadOnlySpecs =
            Array.AsReadOnly(SpecArray);
        private static readonly Dictionary<string, FrontierPlanetSurfaceSpec> SpecsById =
            IndexSpecs(SpecArray);

        private static readonly Dictionary<FrontierBiomeKind, LocalizedEntry> BiomeLabels = BuildBiomeLabels();
        private static readonly Dictionary<string, LocalizedEntry> UiText = BuildUiText();
        private static readonly Dictionary<string, PlanetLocalizationPack> PlanetLoc = BuildPlanetLocalizations();

        public static IReadOnlyList<FrontierPlanetSurfaceSpec> AllSpecs => ReadOnlySpecs;

        public static bool IsFrontierSurfacePlanet(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            return SpecsById.ContainsKey(planetId.Trim());
        }

        public static bool TryGetSpec(string planetId, out FrontierPlanetSurfaceSpec spec)
        {
            spec = null;
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            return SpecsById.TryGetValue(planetId.Trim(), out spec);
        }

        /// <summary>
        /// Returns the matching spec for <paramref name="planetId"/>, or the gentle frontier fallback
        /// (<see cref="DefaultFallbackPlanetId"/> — Vespera Prime) if not found.
        /// </summary>
        public static FrontierPlanetSurfaceSpec GetSpecOrDefault(string planetId)
        {
            if (TryGetSpec(planetId, out var spec))
                return spec;
            if (SpecsById.TryGetValue(DefaultFallbackPlanetId, out var fallback))
                return fallback;
            return SpecArray[0];
        }

        public static string GetLocalizedBiomeLabel(FrontierBiomeKind biome, GameLanguage lang)
        {
            if (BiomeLabels.TryGetValue(biome, out var entry))
                return entry.Pick(lang);
            return biome.ToString();
        }

        public static string GetLocalizedText(string key, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (UiText.TryGetValue(key, out var entry))
                return entry.Pick(lang);
            return key;
        }

        internal static string GetLocalizedPlanetTitle(string planetId, GameLanguage lang, string fallback)
        {
            if (!string.IsNullOrEmpty(planetId) && PlanetLoc.TryGetValue(planetId, out var pack))
                return pack.Title.Pick(lang);
            return fallback ?? string.Empty;
        }

        internal static string GetLocalizedPlanetAltarTitle(string planetId, GameLanguage lang, string fallbackPt, string fallbackEn)
        {
            if (!string.IsNullOrEmpty(planetId) && PlanetLoc.TryGetValue(planetId, out var pack))
                return pack.AltarTitle.Pick(lang);
            return lang == GameLanguage.BR || lang == GameLanguage.PT ? (fallbackPt ?? fallbackEn ?? string.Empty) : (fallbackEn ?? fallbackPt ?? string.Empty);
        }

        internal static string GetLocalizedPlanetBossTitle(string planetId, GameLanguage lang, string fallback)
        {
            if (!string.IsNullOrEmpty(planetId) && PlanetLoc.TryGetValue(planetId, out var pack))
                return pack.BossTitle.Pick(lang);
            return fallback ?? string.Empty;
        }

        internal static string GetLocalizedPlanetGreeting(string planetId, GameLanguage lang, string fallbackPt, string fallbackEn)
        {
            if (!string.IsNullOrEmpty(planetId) && PlanetLoc.TryGetValue(planetId, out var pack))
                return pack.Greeting.Pick(lang);
            return lang == GameLanguage.BR || lang == GameLanguage.PT ? (fallbackPt ?? fallbackEn ?? string.Empty) : (fallbackEn ?? fallbackPt ?? string.Empty);
        }

        internal static string GetLocalizedPlanetLore(string planetId, GameLanguage lang, string fallbackPt, string fallbackEn)
        {
            if (!string.IsNullOrEmpty(planetId) && PlanetLoc.TryGetValue(planetId, out var pack))
                return pack.Lore.Pick(lang);
            return lang == GameLanguage.BR || lang == GameLanguage.PT ? (fallbackPt ?? fallbackEn ?? string.Empty) : (fallbackEn ?? fallbackPt ?? string.Empty);
        }

        private static Dictionary<string, FrontierPlanetSurfaceSpec> IndexSpecs(FrontierPlanetSurfaceSpec[] specs)
        {
            var dict = new Dictionary<string, FrontierPlanetSurfaceSpec>(specs.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < specs.Length; i++)
            {
                dict[specs[i].PlanetId] = specs[i];
            }
            return dict;
        }

        private static FrontierPlanetSurfaceSpec[] BuildSpecs()
        {
            return new[]
            {
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "planet_vulcan",
                    DisplayName = "Pyros IV",
                    Biome = FrontierBiomeKind.Volcanic,
                    FactionId = FactionId.PyroForge,
                    MinLevel = 42,
                    DangerTier = 3,
                    RadiusMeters = 142f,
                    HeightAmplitude = 5.4f,
                    TerrainNoiseFreq = 0.052f,
                    GroundColor = new FrontierPlanetColor3(0.20f, 0.14f, 0.13f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.36f, 0.16f, 0.10f),
                    AccentColor = new FrontierPlanetColor3(1.00f, 0.40f, 0.14f),
                    SkyTopColor = new FrontierPlanetColor3(0.14f, 0.04f, 0.03f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.46f, 0.16f, 0.08f),
                    FogColor = new FrontierPlanetColor3(0.28f, 0.11f, 0.08f),
                    FogDensity = 0.0028f,
                    SunColor = new FrontierPlanetColor3(1.00f, 0.72f, 0.46f),
                    SunIntensity = 2.15f,
                    HazardKind = "MagmaPulse",
                    BossCreepId = "creep_dragao",
                    BossTitle = "Dragão Mecânico Ancestral",
                    AltarTitlePt = "Altar da Caldeira de Pyros",
                    AltarTitleEn = "Pyros Caldera Altar",
                    AltarTitleEs = "Altar de la Caldera de Pyros",
                    RelicRewardTag = "relic_pyros_ember",
                    OrbitalPropModelPath = "Models/Planets/planet_4",
                    SurfacePropPaths = new[]
                    {
                        "Models/Stage01Props/prop_basalt_boulder",
                        "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster",
                        "Models/EnvironmentKit/Phase3/fx_crystal_sulfur_amber",
                        "Models/EnvironmentKit/Phase3/fx_plant_ash_fern",
                        "Models/EnvironmentKit/Phase1/kd_flower_ember_lotus",
                        "Models/EnvironmentKit/Phase1/kd_basalt_column_wall",
                        "Models/EnvironmentKit/Phase3/fx_custom_magnetic_ash_spire",
                        "Models/EnvironmentKit/Phase1/kd_sanctuary_braziers"
                    },
                    BossModelFallbackPath = "Models/Monsters/monster_mechanical_dragon",
                    PrimaryGeneralId = "gen_archon_kralox",
                    SecondaryGeneralId = "gen_archon_zephyra",
                    ConquestAvailable = true,
                    GreetingPt = "Caldeira de Pyros IV detectada. Escudos térmicos ativos; atenção aos pulsos de magma.",
                    GreetingEn = "Pyros IV caldera detected. Thermal shields online; watch for magma pulses.",
                    GreetingEs = "Caldera de Pyros IV detectada. Escudos térmicos activos; cuidado con los pulsos de magma.",
                    LorePt = "Cratera vulcânica ativa defendida por dois Generais Arcondes e erupções de magma frequentes.",
                    LoreEn = "Active volcanic caldera defended by two Archon Generals and frequent magma eruptions.",
                    LoreEs = "Cráter volcánico activo defendido por dos Generales Arcondes y frecuentes erupciones de magma."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_12",
                    DisplayName = "Vespera Prime",
                    Biome = FrontierBiomeKind.Temperate,
                    FactionId = FactionId.TerranUnion,
                    MinLevel = 10,
                    DangerTier = 1,
                    RadiusMeters = 124f,
                    HeightAmplitude = 2.6f,
                    TerrainNoiseFreq = 0.038f,
                    GroundColor = new FrontierPlanetColor3(0.24f, 0.38f, 0.23f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.34f, 0.46f, 0.28f),
                    AccentColor = new FrontierPlanetColor3(0.42f, 0.92f, 0.70f),
                    SkyTopColor = new FrontierPlanetColor3(0.14f, 0.24f, 0.38f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.56f, 0.62f, 0.54f),
                    FogColor = new FrontierPlanetColor3(0.28f, 0.40f, 0.34f),
                    FogDensity = 0.0017f,
                    SunColor = new FrontierPlanetColor3(0.98f, 0.94f, 0.82f),
                    SunIntensity = 1.95f,
                    HazardKind = "None",
                    BossCreepId = "creep_vyr_altar",
                    BossTitle = "Altar Corola Bicéfalo",
                    AltarTitlePt = "Marco do Prado Alba",
                    AltarTitleEn = "Dawn Meadow Waystone",
                    AltarTitleEs = "Hito del Prado del Alba",
                    RelicRewardTag = "relic_vespera_seed",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_12",
                    SurfacePropPaths = new[]
                    {
                        "Models/Stage01Props/prop_tree_lush_01",
                        "Models/Stage01Props/prop_tree_lush_02",
                        "Models/EnvironmentKit/Phase2/vm_ancient_rotunda",
                        "Models/EnvironmentKit/Phase2/vm_lupine_bush",
                        "Models/EnvironmentKit/Phase2/vm_flower_periwinkle",
                        "Models/EnvironmentKit/Phase2/vm_rock_moss_set",
                        "Models/EnvironmentKit/Phase2/vm_rustic_lantern",
                        "Models/EnvironmentKit/Phase1/clt_waystone_signpost"
                    },
                    BossModelFallbackPath = "Models/PlanetaryMonsters/pm_altar_corola_bicefalo",
                    PrimaryGeneralId = "gen_archon_vorath",
                    SecondaryGeneralId = "",
                    ConquestAvailable = true,
                    GreetingPt = "Bem-vindo a Vespera Prime. Atmosfera estável e ruínas antigas da União Terrana à vista.",
                    GreetingEn = "Welcome to Vespera Prime. Stable atmosphere and old Terran Union ruins ahead.",
                    GreetingEs = "Bienvenido a Vespera Prime. Atmósfera estable y antiguas ruinas de la Unión Terrana a la vista.",
                    LorePt = "Mundo crepuscular de prados férteis e ruínas antigas da União Terrana. Primeiro posto avançado fora da campanha principal.",
                    LoreEn = "Twilight frontier of fertile meadows and old Terran Union ruins. First outpost theater beyond the main campaign.",
                    LoreEs = "Mundo crepuscular de prados fértiles y antiguas ruinas de la Unión Terrana. Primer puesto avanzado tras la campaña principal."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_13",
                    DisplayName = "Kaelor Abissal",
                    Biome = FrontierBiomeKind.Oceanic,
                    FactionId = FactionId.AquaGuild,
                    MinLevel = 40,
                    DangerTier = 3,
                    RadiusMeters = 146f,
                    HeightAmplitude = 4.0f,
                    TerrainNoiseFreq = 0.044f,
                    GroundColor = new FrontierPlanetColor3(0.08f, 0.22f, 0.32f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.14f, 0.36f, 0.45f),
                    AccentColor = new FrontierPlanetColor3(0.18f, 0.92f, 0.88f),
                    SkyTopColor = new FrontierPlanetColor3(0.03f, 0.10f, 0.20f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.10f, 0.32f, 0.44f),
                    FogColor = new FrontierPlanetColor3(0.06f, 0.18f, 0.30f),
                    FogDensity = 0.0026f,
                    SunColor = new FrontierPlanetColor3(0.72f, 0.90f, 1.00f),
                    SunIntensity = 1.75f,
                    HazardKind = "IonicTide",
                    BossCreepId = "creep_nevoa_quilha",
                    BossTitle = "Quilha Eletro-Maré",
                    AltarTitlePt = "Santuário do Farol Kaelor",
                    AltarTitleEn = "Kaelor Beacon Shrine",
                    AltarTitleEs = "Santuario del Faro Kaelor",
                    RelicRewardTag = "relic_kaelor_pearl",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_13",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase2/aq_coral_reef_cluster_hero",
                        "Models/EnvironmentKit/Phase2/aq_abyssal_hydro_pylon",
                        "Models/EnvironmentKit/Phase2/aq_kelp_anemone_column",
                        "Models/EnvironmentKit/Phase2/aq_hydrothermal_vent",
                        "Models/EnvironmentKit/Phase2/aq_arch_flooded_vault",
                        "Models/EnvironmentKit/Phase2/aq_shipwreck_ribs_anchor",
                        "Models/EnvironmentKit/Phase9/f9_custom_ionic_salt_reef_spire",
                        "Models/EnvironmentKit/Phase2/aq_giant_clam_pearl_altar"
                    },
                    BossModelFallbackPath = "Models/PlanetaryMonsters/pm_quilha_eletro_mare",
                    PrimaryGeneralId = "gen_archon_nyxara",
                    SecondaryGeneralId = "gen_archon_kralox",
                    ConquestAvailable = true,
                    GreetingPt = "Pouso concluído no atol de Kaelor Abissal. Fique longe das descargas da maré iônica.",
                    GreetingEn = "Touchdown on the Kaelor Abissal atoll. Keep clear of ionic tide discharges.",
                    GreetingEs = "Aterrizaje completado en el atolón de Kaelor Abissal. Evita las descargas de la marea iónica.",
                    LorePt = "Arquipélago submerso cortado por correntes salinas e fossas bioluminescentes sob comando conjunto de Nyxara e Kralox.",
                    LoreEn = "Submerged archipelago swept by briny currents and bioluminescent trenches defended by Nyxara and Kralox.",
                    LoreEs = "Archipiélago sumergido recorrido por corrientes salinas y fosas bioluminiscentes bajo mando de Nyxara y Kralox."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_15",
                    DisplayName = "Zefíria IV",
                    Biome = FrontierBiomeKind.Temperate,
                    FactionId = FactionId.NomadFreefolk,
                    MinLevel = 25,
                    DangerTier = 2,
                    RadiusMeters = 132f,
                    HeightAmplitude = 4.6f,
                    TerrainNoiseFreq = 0.042f,
                    GroundColor = new FrontierPlanetColor3(0.36f, 0.40f, 0.26f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.48f, 0.44f, 0.28f),
                    AccentColor = new FrontierPlanetColor3(0.54f, 0.94f, 0.64f),
                    SkyTopColor = new FrontierPlanetColor3(0.18f, 0.30f, 0.32f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.58f, 0.64f, 0.46f),
                    FogColor = new FrontierPlanetColor3(0.34f, 0.41f, 0.33f),
                    FogDensity = 0.0021f,
                    SunColor = new FrontierPlanetColor3(0.96f, 0.95f, 0.78f),
                    SunIntensity = 1.95f,
                    HazardKind = "SporeStorm",
                    BossCreepId = "creep_vael_serpente",
                    BossTitle = "Serpente Cósmica Ancestral",
                    AltarTitlePt = "Totem da Brisa Alta",
                    AltarTitleEn = "High Breeze Totem",
                    AltarTitleEs = "Tótem de la Brisa Alta",
                    RelicRewardTag = "relic_zefiria_spore",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_15",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase1/kd_rock_spire_mesa",
                        "Models/EnvironmentKit/Phase1/kd_canyon_cliff_01",
                        "Models/EnvironmentKit/Phase1/kd_grass_dry_tuft",
                        "Models/EnvironmentKit/Phase1/kd_desert_shrub_thorn",
                        "Models/EnvironmentKit/Phase6/vy_flower_spore_lantern",
                        "Models/EnvironmentKit/Phase6/vy_mushroom_shelf_cluster",
                        "Models/EnvironmentKit/Phase1/kd_old_gnarled_tree",
                        "Models/EnvironmentKit/Phase1/clt_explorer_camp_tent"
                    },
                    BossModelFallbackPath = "Models/VaelMora/Bosses/boss_serpente_cosmica",
                    PrimaryGeneralId = "gen_archon_zephyra",
                    SecondaryGeneralId = "",
                    ConquestAvailable = true,
                    GreetingPt = "Ventos fortes sobre Zefíria IV. Esporos nômades cruzam o planalto elevado.",
                    GreetingEn = "Strong winds across Zefiria IV. Nomadic spores drift over the high plateau.",
                    GreetingEs = "Vientos fuertes sobre Zefiria IV. Esporas nómadas cruzan la meseta elevada.",
                    LorePt = "Desfiladeiros varridos por ventos secos e nuvens de esporos nômades. Zephyra espreita os flancos elevados.",
                    LoreEn = "Windswept highland canyons drifting with nomadic spore clouds. Zephyra stalks the exposed ridges.",
                    LoreEs = "Desfiladeros barridos por vientos secos y nubes de esporas nómadas. Zephyra acecha en las crestas."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_16",
                    DisplayName = "Cinturão de Ágata",
                    Biome = FrontierBiomeKind.Crystalline,
                    FactionId = FactionId.CrystalConclave,
                    MinLevel = 20,
                    DangerTier = 2,
                    RadiusMeters = 120f,
                    HeightAmplitude = 3.8f,
                    TerrainNoiseFreq = 0.055f,
                    GroundColor = new FrontierPlanetColor3(0.22f, 0.18f, 0.28f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.36f, 0.26f, 0.40f),
                    AccentColor = new FrontierPlanetColor3(0.96f, 0.62f, 0.82f),
                    SkyTopColor = new FrontierPlanetColor3(0.10f, 0.07f, 0.18f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.38f, 0.24f, 0.44f),
                    FogColor = new FrontierPlanetColor3(0.24f, 0.17f, 0.30f),
                    FogDensity = 0.0022f,
                    SunColor = new FrontierPlanetColor3(0.92f, 0.84f, 0.96f),
                    SunIntensity = 1.90f,
                    HazardKind = "AetherFissure",
                    BossCreepId = "creep_wyvern",
                    BossTitle = "Serpe de Cristal",
                    AltarTitlePt = "Altar da Geoda Central",
                    AltarTitleEn = "Central Geode Altar",
                    AltarTitleEs = "Altar de la Geoda Central",
                    RelicRewardTag = "relic_agata_geode",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_16",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase1/kd_crystal_violet",
                        "Models/EnvironmentKit/Phase1/kd_crystal_iridescent",
                        "Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode",
                        "Models/EnvironmentKit/Phase1/cav_crystal_wall_vein",
                        "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02",
                        "Models/EnvironmentKit/Phase1/kd_crashed_scout_pod",
                        "Models/EnvironmentKit/Phase4/nz_flower_prism_bloom",
                        "Models/Crystals/cristal_destino_03"
                    },
                    BossModelFallbackPath = "Models/Monsters/monster_crystal_wyvern",
                    PrimaryGeneralId = "gen_archon_vorath",
                    SecondaryGeneralId = "",
                    ConquestAvailable = true,
                    GreetingPt = "Ancoragem estável no Cinturão de Ágata. Fissuras de éter vibram nos veios de cristal.",
                    GreetingEn = "Anchorage stable in the Agate Belt. Aether fissures hum through the crystal veins.",
                    GreetingEs = "Anclaje estable en el Cinturón de Ágata. Fisuras de éter vibran en las vetas de cristal.",
                    LorePt = "Colônia mineradora em meio a geodas bandadas de ágata e fendas cristalinas patrulhadas pela vanguarda de Vorath.",
                    LoreEn = "Mining colony threaded through banded agate geodes and crystal rifts patrolled by Vorath's vanguard.",
                    LoreEs = "Colonia minera entre geodas de ágata y grietas cristalinas patrulladas por la vanguardia de Vorath."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_18",
                    DisplayName = "Tálassa Gelada",
                    Biome = FrontierBiomeKind.Oceanic,
                    FactionId = FactionId.AquaGuild,
                    MinLevel = 48,
                    DangerTier = 3,
                    RadiusMeters = 144f,
                    HeightAmplitude = 4.4f,
                    TerrainNoiseFreq = 0.048f,
                    GroundColor = new FrontierPlanetColor3(0.34f, 0.56f, 0.72f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.64f, 0.82f, 0.94f),
                    AccentColor = new FrontierPlanetColor3(0.50f, 0.96f, 1.00f),
                    SkyTopColor = new FrontierPlanetColor3(0.14f, 0.28f, 0.46f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.58f, 0.78f, 0.92f),
                    FogColor = new FrontierPlanetColor3(0.44f, 0.66f, 0.82f),
                    FogDensity = 0.0024f,
                    SunColor = new FrontierPlanetColor3(0.92f, 0.98f, 1.00f),
                    SunIntensity = 2.05f,
                    HazardKind = "CryoStorm",
                    BossCreepId = "creep_cosmo_leviata",
                    BossTitle = "Leviatã Cósmico",
                    AltarTitlePt = "Obelisco do Glaciar Boreal",
                    AltarTitleEn = "Boreal Glacier Obelisk",
                    AltarTitleEs = "Obelisco del Glaciar Boreal",
                    RelicRewardTag = "relic_talassa_frost",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_18",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster",
                        "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon",
                        "Models/EnvironmentKit/Phase8/ice_frozen_temple_ruin",
                        "Models/EnvironmentKit/Phase8/ice_glacier_arch_cavern",
                        "Models/EnvironmentKit/Phase2/aq_abyssal_hydro_pylon",
                        "Models/EnvironmentKit/Phase2/vm_crystal_cluster_teal",
                        "Models/EnvironmentKit/Phase9/f9_custom_ionic_salt_reef_spire",
                        "Models/EnvironmentKit/Phase7/fd_rock_floating_shard"
                    },
                    BossModelFallbackPath = "Models/SpaceMonsters/sm_leviathan_evo",
                    PrimaryGeneralId = "gen_archon_nyxara",
                    SecondaryGeneralId = "gen_archon_zephyra",
                    ConquestAvailable = true,
                    GreetingPt = "Plataforma glacial de Tálassa Gelada liberada. Tempestades criogênicas ao norte.",
                    GreetingEn = "Glacial shelf of Frozen Thalassa reached. Cryo storms sweeping from the north.",
                    GreetingEs = "Plataforma glacial de Tálassa Helada alcanzada. Tormentas criogénicas al norte.",
                    LorePt = "Mares congelados e plataformas de gelo varridas por Tempestades Criogênicas que retardam tropas ao redor de um Leviatã Cósmico.",
                    LoreEn = "Frozen seas and ice shelves swept by Cryo Storms that chill and slow troops around a Cosmic Leviathan.",
                    LoreEs = "Mares congelados y plataformas de hielo azotadas por tormentas criogénicas alrededor de un Leviatán Cósmico."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_20",
                    DisplayName = "Santuário de Jade",
                    Biome = FrontierBiomeKind.Temperate,
                    FactionId = FactionId.TerranUnion,
                    MinLevel = 30,
                    DangerTier = 2,
                    RadiusMeters = 128f,
                    HeightAmplitude = 3.2f,
                    TerrainNoiseFreq = 0.040f,
                    GroundColor = new FrontierPlanetColor3(0.12f, 0.34f, 0.22f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.20f, 0.48f, 0.30f),
                    AccentColor = new FrontierPlanetColor3(0.34f, 0.96f, 0.62f),
                    SkyTopColor = new FrontierPlanetColor3(0.06f, 0.20f, 0.16f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.24f, 0.48f, 0.36f),
                    FogColor = new FrontierPlanetColor3(0.12f, 0.32f, 0.24f),
                    FogDensity = 0.0022f,
                    SunColor = new FrontierPlanetColor3(0.88f, 1.00f, 0.84f),
                    SunIntensity = 1.90f,
                    HazardKind = "SporeStorm",
                    BossCreepId = "creep_hidra_orq",
                    BossTitle = "Hidra Orquídea",
                    AltarTitlePt = "Santuário do Lótus Esmeralda",
                    AltarTitleEn = "Emerald Lotus Shrine",
                    AltarTitleEs = "Santuario del Loto Esmeralda",
                    RelicRewardTag = "relic_jade_lotus",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_20",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase2/vm_banyan_tree",
                        "Models/EnvironmentKit/Phase2/vm_willow_tree",
                        "Models/EnvironmentKit/Phase6/vy_aetheris_feathertree",
                        "Models/EnvironmentKit/Phase6/vy_flower_cluster_bio",
                        "Models/EnvironmentKit/Phase6/vy_grass_jungle_fern",
                        "Models/EnvironmentKit/Phase6/vy_rock_boulder_mossy",
                        "Models/EnvironmentKit/Phase6/vy_mossy_stone_arch_bridge",
                        "Models/EnvironmentKit/Phase8/eg_flower_starlight_lotus"
                    },
                    BossModelFallbackPath = "Models/PlanetaryMonsters/pm_hidra_orquidea",
                    PrimaryGeneralId = "gen_archon_morthael",
                    SecondaryGeneralId = "",
                    ConquestAvailable = true,
                    GreetingPt = "Sinais vitais elevados no Santuário de Jade. Esporos densos cobrem o bosque.",
                    GreetingEn = "High bio-signatures inside Jade Sanctuary. Dense spores blanket the grove.",
                    GreetingEs = "Altas bioseñales en el Santuario de Jade. Esporas densas cubren el bosque.",
                    LorePt = "Bosque sagrado de folhagem esmeralda tomado por esporos curativos corrompidos pelos rituais de Morthael.",
                    LoreEn = "Sacred emerald grove choked with healing spores twisted by Morthael's entropic rites.",
                    LoreEs = "Bosque sagrado esmeralda cubierto de esporas curativas corrompidas por los ritos de Morthael."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_21",
                    DisplayName = "Escarpa Carmesim",
                    Biome = FrontierBiomeKind.Arid,
                    FactionId = FactionId.PyroForge,
                    MinLevel = 22,
                    DangerTier = 2,
                    RadiusMeters = 122f,
                    HeightAmplitude = 5.0f,
                    TerrainNoiseFreq = 0.049f,
                    GroundColor = new FrontierPlanetColor3(0.54f, 0.26f, 0.18f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.44f, 0.20f, 0.14f),
                    AccentColor = new FrontierPlanetColor3(1.00f, 0.52f, 0.24f),
                    SkyTopColor = new FrontierPlanetColor3(0.28f, 0.12f, 0.09f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.72f, 0.36f, 0.22f),
                    FogColor = new FrontierPlanetColor3(0.48f, 0.24f, 0.17f),
                    FogDensity = 0.0020f,
                    SunColor = new FrontierPlanetColor3(1.00f, 0.84f, 0.64f),
                    SunIntensity = 2.10f,
                    HazardKind = "MagmaPulse",
                    BossCreepId = "creep_escorp_carm",
                    BossTitle = "Escorpião Carmesim",
                    AltarTitlePt = "Marco da Mesa Vermelha",
                    AltarTitleEn = "Red Mesa Cairn",
                    AltarTitleEs = "Hito de la Mesa Roja",
                    RelicRewardTag = "relic_crimson_chitin",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_21",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase1/mv_rock_sandstone_arch",
                        "Models/EnvironmentKit/Phase1/kd_canyon_cliff_02",
                        "Models/EnvironmentKit/Phase1/kd_rock_spire_mesa",
                        "Models/EnvironmentKit/Phase1/kd_layered_rock_01",
                        "Models/EnvironmentKit/Phase1/kd_desert_shrub_thorn",
                        "Models/EnvironmentKit/Phase1/kd_grass_dry_tuft",
                        "Models/EnvironmentKit/Phase1/kd_flower_gazania",
                        "Models/EnvironmentKit/Phase5/mv_quiver_tree"
                    },
                    BossModelFallbackPath = "Models/StrategicMiniBosses/mb_escorpiao_carmesim",
                    PrimaryGeneralId = "gen_archon_kralox",
                    SecondaryGeneralId = "",
                    ConquestAvailable = true,
                    GreetingPt = "Temperatura superficial alta na Escarpa Carmesim. Ravinas ferruginosas à frente.",
                    GreetingEn = "High surface temperature on Crimson Scarp. Iron-red ravines dead ahead.",
                    GreetingEs = "Temperatura superficial alta en Escarpa Carmesí. Barrancos rojizos al frente.",
                    LorePt = "Planaltos de arenito ferruginoso cortados por ravinas quentes e ninhos do temido Escorpião Carmesim.",
                    LoreEn = "Iron-red sandstone plateaus sliced by scorching ravines and nests of the Crimson Scorpion.",
                    LoreEs = "Mesetas de arenisca rojiza cortadas por barrancos ardientes y nidos del Escorpión Carmesí."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_22",
                    DisplayName = "Aurelia Nova",
                    Biome = FrontierBiomeKind.Crystalline,
                    FactionId = FactionId.CrystalConclave,
                    MinLevel = 52,
                    DangerTier = 3,
                    RadiusMeters = 148f,
                    HeightAmplitude = 4.2f,
                    TerrainNoiseFreq = 0.047f,
                    GroundColor = new FrontierPlanetColor3(0.24f, 0.22f, 0.34f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.38f, 0.30f, 0.44f),
                    AccentColor = new FrontierPlanetColor3(1.00f, 0.78f, 0.36f),
                    SkyTopColor = new FrontierPlanetColor3(0.10f, 0.08f, 0.20f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.42f, 0.32f, 0.46f),
                    FogColor = new FrontierPlanetColor3(0.22f, 0.19f, 0.32f),
                    FogDensity = 0.0021f,
                    SunColor = new FrontierPlanetColor3(1.00f, 0.92f, 0.74f),
                    SunIntensity = 2.05f,
                    HazardKind = "AetherFissure",
                    BossCreepId = "creep_sm_sakura_drake",
                    BossTitle = "Draco de Pétalas Estelares",
                    AltarTitlePt = "Altar do Coro Aurélio",
                    AltarTitleEn = "Aurelian Choir Altar",
                    AltarTitleEs = "Altar del Coro Aurelio",
                    RelicRewardTag = "relic_aurelia_quartz",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_22",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase8/eg_crystal_anu_prism",
                        "Models/EnvironmentKit/Phase1/kd_crystal_amber",
                        "Models/EnvironmentKit/Phase1/kd_crystal_anu_prism",
                        "Models/EnvironmentKit/Phase5/mv_flower_quartz_sun",
                        "Models/EnvironmentKit/Phase8/f8_custom_solar_garden_colonnade",
                        "Models/EnvironmentKit/Phase8/f8_eclipse_solar_wing_pillar",
                        "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                        "Models/EnvironmentKit/Phase8/eg_flower_starlight_lotus"
                    },
                    BossModelFallbackPath = "Models/SpaceMonsters/sm_sakura_dragon",
                    PrimaryGeneralId = "gen_archon_zephyra",
                    SecondaryGeneralId = "gen_archon_morthael",
                    ConquestAvailable = true,
                    GreetingPt = "Aurelia Nova em foco. Agulhas de quartzo dourado amplificam as fissuras de éter.",
                    GreetingEn = "Aurelia Nova locked. Golden quartz needles amplify the surrounding aether fissures.",
                    GreetingEs = "Aurelia Nova fijada. Agujas de cuarzo dorado amplifican las fisuras de éter.",
                    LorePt = "Cidadela de quartzo dourado rasgada por Fissuras de Éter orbitais e sobrevoada pelo Draco de Pétalas Estelares.",
                    LoreEn = "Golden quartz citadel riven by orbital Aether Fissures and patrolled by the Starlight Petal Drake.",
                    LoreEs = "Ciudadela de cuarzo dorado partida por fisuras de éter y vigilada por el Draco de Pétalos Estelares."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_23",
                    DisplayName = "Bastião de Quartzo",
                    Biome = FrontierBiomeKind.Crystalline,
                    FactionId = FactionId.CrystalConclave,
                    MinLevel = 56,
                    DangerTier = 3,
                    RadiusMeters = 140f,
                    HeightAmplitude = 4.1f,
                    TerrainNoiseFreq = 0.050f,
                    GroundColor = new FrontierPlanetColor3(0.20f, 0.23f, 0.32f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.31f, 0.35f, 0.48f),
                    AccentColor = new FrontierPlanetColor3(0.68f, 0.92f, 1.00f),
                    SkyTopColor = new FrontierPlanetColor3(0.08f, 0.11f, 0.24f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.34f, 0.42f, 0.62f),
                    FogColor = new FrontierPlanetColor3(0.18f, 0.21f, 0.34f),
                    FogDensity = 0.0022f,
                    SunColor = new FrontierPlanetColor3(0.90f, 0.94f, 1.00f),
                    SunIntensity = 2.00f,
                    HazardKind = "AetherFissure",
                    BossCreepId = "creep_nozero_rei_coruja",
                    BossTitle = "Rei Coruja de No-Zero",
                    AltarTitlePt = "Selo do Baluarte Opala",
                    AltarTitleEn = "Opal Bulwark Seal",
                    AltarTitleEs = "Sello del Baluarte Ópalo",
                    RelicRewardTag = "relic_quartz_opal",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_23",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase5/mv_custom_whispering_quartz_cluster",
                        "Models/EnvironmentKit/Phase5/mv_iridescent_crystal",
                        "Models/EnvironmentKit/Phase4/nz_crystal_chrono_spire",
                        "Models/SpaceProps/space_sanctum_crystal_pillar",
                        "Models/EnvironmentKit/Phase7/sec_aether_plasma_spire",
                        "Models/EnvironmentKit/Phase5/mv_boss_blindspot_mirror_arch",
                        "Models/EnvironmentKit/Phase8/eg_crystal_anu_prism",
                        "Models/Crystals/cristal_destino_05"
                    },
                    BossModelFallbackPath = "Models/PlanetaryMonsters/pm_rei_coruja",
                    PrimaryGeneralId = "gen_archon_zephyra",
                    SecondaryGeneralId = "gen_archon_vorath",
                    ConquestAvailable = true,
                    GreetingPt = "Fortaleza do Bastião de Quartzo detectada. Pilares de opala ecoam energia etérea.",
                    GreetingEn = "Quartz Bastion fortress detected. Opal pillars echo with aether energy.",
                    GreetingEs = "Fortaleza del Bastión de Cuarzo detectada. Pilares de ópalo resuenan con energía etérea.",
                    LorePt = "Fortaleza prismática do Conclave onde pilares de opala amplificam descargas de éter sob guarda do Rei Coruja.",
                    LoreEn = "Prismatic Conclave fortress where opal pillars amplify aether discharges beneath the Owl King's gaze.",
                    LoreEs = "Fortaleza prismática del Cónclave donde pilares de ópalo amplifican descargas etéreas bajo el Rey Búho."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_24",
                    DisplayName = "Horizonte Cinza",
                    Biome = FrontierBiomeKind.Arid,
                    FactionId = FactionId.NomadFreefolk,
                    MinLevel = 78,
                    DangerTier = 4,
                    RadiusMeters = 154f,
                    HeightAmplitude = 5.8f,
                    TerrainNoiseFreq = 0.043f,
                    GroundColor = new FrontierPlanetColor3(0.26f, 0.24f, 0.24f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.36f, 0.32f, 0.30f),
                    AccentColor = new FrontierPlanetColor3(0.88f, 0.68f, 0.42f),
                    SkyTopColor = new FrontierPlanetColor3(0.11f, 0.10f, 0.12f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.42f, 0.36f, 0.34f),
                    FogColor = new FrontierPlanetColor3(0.24f, 0.22f, 0.24f),
                    FogDensity = 0.0026f,
                    SunColor = new FrontierPlanetColor3(0.92f, 0.88f, 0.80f),
                    SunIntensity = 1.85f,
                    HazardKind = "MagmaPulse",
                    BossCreepId = "creep_khardun_colosso",
                    BossTitle = "Colosso Subterrâneo",
                    AltarTitlePt = "Monólito da Duna Cinza",
                    AltarTitleEn = "Ash Dune Monolith",
                    AltarTitleEs = "Monolito de la Duna Gris",
                    RelicRewardTag = "relic_ash_colossus",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_24",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase8/f8_custom_penumbra_ridge_obelisk",
                        "Models/EnvironmentKit/Phase1/kd_obelisk_xulazar",
                        "Models/EnvironmentKit/Phase1/kd_layered_rock_02",
                        "Models/EnvironmentKit/Phase1/kd_dead_tree_trunk",
                        "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster",
                        "Models/EnvironmentKit/Phase8/eg_tree_eclipse_silhouette",
                        "Models/EnvironmentKit/Phase8/f8_sanctuary_stone_braziers",
                        "Models/ArchonBase/Props/prop_ruined_monolith"
                    },
                    BossModelFallbackPath = "Models/KharDun/boss_colosso_subterraneo",
                    PrimaryGeneralId = "gen_archon_morthael",
                    SecondaryGeneralId = "gen_archon_kralox",
                    ConquestAvailable = true,
                    GreetingPt = "Cinzas densas em Horizonte Cinza. Tremores sísmicos anunciam o Colosso Subterrâneo.",
                    GreetingEn = "Thick ash over Grey Horizon. Seismic tremors herald the Subterranean Colossus.",
                    GreetingEs = "Ceniza densa en Horizonte Gris. Temblores sísmicos anuncian al Coloso Subterráneo.",
                    LorePt = "Deserto de cinzas estéreis varrido por pulsos telúricos onde Morthael e Kralox blindaram um Colosso Subterrâneo.",
                    LoreEn = "Ash-choked frontier desert shaken by seismic pulses where Morthael and Kralox entrench a Subterranean Colossus.",
                    LoreEs = "Desierto de ceniza sacudido por pulsos sísmicos donde Morthael y Kralox protegen al Coloso Subterráneo."
                },
                new FrontierPlanetSurfaceSpec
                {
                    PlanetId = "cosmos_planet_jupiter",
                    DisplayName = "Júpiter Titã",
                    Biome = FrontierBiomeKind.Oceanic,
                    FactionId = FactionId.AquaGuild,
                    MinLevel = 90,
                    DangerTier = 4,
                    RadiusMeters = 160f,
                    HeightAmplitude = 3.6f,
                    TerrainNoiseFreq = 0.036f,
                    GroundColor = new FrontierPlanetColor3(0.28f, 0.20f, 0.16f),
                    SecondaryGroundColor = new FrontierPlanetColor3(0.42f, 0.30f, 0.22f),
                    AccentColor = new FrontierPlanetColor3(0.52f, 0.84f, 1.00f),
                    SkyTopColor = new FrontierPlanetColor3(0.10f, 0.08f, 0.14f),
                    SkyHorizonColor = new FrontierPlanetColor3(0.48f, 0.32f, 0.22f),
                    FogColor = new FrontierPlanetColor3(0.22f, 0.16f, 0.15f),
                    FogDensity = 0.0024f,
                    SunColor = new FrontierPlanetColor3(1.00f, 0.88f, 0.72f),
                    SunIntensity = 2.00f,
                    HazardKind = "IonicTide",
                    BossCreepId = "creep_sm_whale",
                    BossTitle = "Baleia do Véu Estelar",
                    AltarTitlePt = "Sextante da Grande Tempestade",
                    AltarTitleEn = "Great Storm Sextant",
                    AltarTitleEs = "Sextante de la Gran Tormenta",
                    RelicRewardTag = "relic_jupiter_eye",
                    OrbitalPropModelPath = "Models/Planets/Cosmos/planet_cosmos_jupiter",
                    SurfacePropPaths = new[]
                    {
                        "Models/EnvironmentKit/Phase9/f9_ionic_maelstrom_mast",
                        "Models/EnvironmentKit/Phase9/f9_custom_storm_eye_lighthouse",
                        "Models/EnvironmentKit/Phase9/f9_living_sextant_beacon",
                        "Models/EnvironmentKit/Phase9/f9_obelisk_of_xulazar",
                        "Models/EnvironmentKit/Phase9/f9_custom_wrecked_turbine_hull",
                        "Models/EnvironmentKit/Phase7/f7_dimensional_anchor_beacon",
                        "Models/EnvironmentKit/Phase9/f9_chained_column_sconce",
                        "Models/SpaceProps/space_gravity_well_core"
                    },
                    BossModelFallbackPath = "Models/SpaceMonsters/sm_whale_veil",
                    PrimaryGeneralId = "gen_archon_malakor_avatar",
                    SecondaryGeneralId = "gen_archon_nyxara",
                    ConquestAvailable = true,
                    GreetingPt = "Plataforma ciclônica de Júpiter Titã ativa. Nível extremo: prepare sua frota e equipe.",
                    GreetingEn = "Jupiter Titan cyclonic deck online. Extreme tier: ready your fleet and squad.",
                    GreetingEs = "Plataforma ciclónica de Júpiter Titán activa. Nivel extremo: prepara tu flota y equipo.",
                    LorePt = "Plataformas de combate acima das faixas ciclônicas do gigante gasoso. Apenas frotas reforçadas rompem o bloqueio final.",
                    LoreEn = "Orbital battle platforms above the gas giant's cyclonic bands. Only hardened fleets break the final blockade.",
                    LoreEs = "Plataformas de combate sobre las bandas ciclónicas del gigante gaseoso. Solo flotas reforzadas rompen el bloqueo final."
                }
            };
        }

        private static Dictionary<FrontierBiomeKind, LocalizedEntry> BuildBiomeLabels()
        {
            return new Dictionary<FrontierBiomeKind, LocalizedEntry>
            {
                [FrontierBiomeKind.Volcanic] = new LocalizedEntry(
                    "Volcanic", "Vulcânico", "Vulcânico", "火山", "Volcanique", "Vulkanisch", "بركاني"),
                [FrontierBiomeKind.Temperate] = new LocalizedEntry(
                    "Temperate", "Temperado", "Temperado", "温带", "Tempéré", "Gemäßigt", "معتدل"),
                [FrontierBiomeKind.Oceanic] = new LocalizedEntry(
                    "Oceanic", "Oceânico", "Oceânico", "海洋", "Océanique", "Ozeanisch", "محيطي"),
                [FrontierBiomeKind.Crystalline] = new LocalizedEntry(
                    "Crystalline", "Cristalino", "Cristalino", "水晶", "Cristallin", "Kristallin", "بلوري"),
                [FrontierBiomeKind.Arid] = new LocalizedEntry(
                    "Arid", "Árido", "Árido", "干旱", "Aride", "Trocken", "قاحل")
            };
        }

        private static Dictionary<string, LocalizedEntry> BuildUiText()
        {
            return new Dictionary<string, LocalizedEntry>(StringComparer.Ordinal)
            {
                ["hud.biome_label"] = new LocalizedEntry(
                    "Biome: {0}",
                    "Bioma: {0}",
                    "Bioma: {0}",
                    "生态: {0}",
                    "Biome : {0}",
                    "Biom: {0}",
                    "البيئة: {0}"),
                ["hud.danger_label"] = new LocalizedEntry(
                    "Danger T{0}",
                    "Perigo T{0}",
                    "Perigo T{0}",
                    "危险 T{0}",
                    "Danger T{0}",
                    "Gefahr T{0}",
                    "الخطر T{0}"),
                ["hud.min_level_label"] = new LocalizedEntry(
                    "Level {0}+",
                    "Nível {0}+",
                    "Nível {0}+",
                    "等级 {0}+",
                    "Niveau {0}+",
                    "Stufe {0}+",
                    "المستوى {0}+"),
                ["hud.hazard_label"] = new LocalizedEntry(
                    "Hazard: {0}",
                    "Risco: {0}",
                    "Risco: {0}",
                    "威胁: {0}",
                    "Risque : {0}",
                    "Gefahr: {0}",
                    "الخطر البيئي: {0}"),
                ["hud.surveyed"] = new LocalizedEntry(
                    "Surveyed",
                    "Catalogado",
                    "Catalogado",
                    "已勘测",
                    "Répertorié",
                    "Erfasst",
                    "تم المسح"),
                ["hud.unsurveyed"] = new LocalizedEntry(
                    "Unsurveyed",
                    "Não Catalogado",
                    "Não Catalogado",
                    "未勘测",
                    "Non répertorié",
                    "Nicht erfasst",
                    "غير ممسوح"),
                ["hud.guardian_alive"] = new LocalizedEntry(
                    "Guardian Active",
                    "Guardião Ativo",
                    "Guardião Ativo",
                    "守护者活跃",
                    "Gardien actif",
                    "Wächter aktiv",
                    "الحارس نشط"),
                ["hud.guardian_defeated"] = new LocalizedEntry(
                    "Guardian Defeated",
                    "Guardião Derrotado",
                    "Guardião Derrotado",
                    "守护者已击败",
                    "Gardien vaincu",
                    "Wächter besiegt",
                    "تمت هزيمة الحارس"),
                ["hud.orbit_shortcut"] = new LocalizedEntry(
                    "[C] Return to Orbit",
                    "[C] Retornar à Órbita",
                    "[C] Regressar à Órbita",
                    "[C] 返回轨道",
                    "[C] Retour en orbite",
                    "[C] Zurück in den Orbit",
                    "[C] العودة إلى المدار"),
                ["hud.controls_hint"] = new LocalizedEntry(
                    "WASD Move · Shift Sprint · Click/Space Attack · [F] Interact · [C] Orbit",
                    "WASD Mover · Shift Correr · Clique/Espaço Atacar · [F] Interagir · [C] Órbita",
                    "WASD Mover · Shift Correr · Clique/Espaço Atacar · [F] Interagir · [C] Órbita",
                    "WASD 移动 · Shift 冲刺 · 点击/空格 攻击 · [F] 交互 · [C] 轨道",
                    "WASD Bouger · Shift Courir · Clic/Espace Attaquer · [F] Interagir · [C] Orbite",
                    "WASD Bewegen · Shift Sprint · Klick/Leertaste Angriff · [F] Interagieren · [C] Orbit",
                    "WASD تحرك · Shift جري · نقر/مسافة هجوم · [F] تفاعل · [C] المدار"),
                ["prompt.altar"] = new LocalizedEntry(
                    "[F] Survey {0}",
                    "[F] Sintonizar {0}",
                    "[F] Sintonizar {0}",
                    "[F] 调谐 {0}",
                    "[F] Analyser {0}",
                    "[F] Untersuchen: {0}",
                    "[F] مسح {0}"),
                ["prompt.altar_done"] = new LocalizedEntry(
                    "[F] Review {0} (Surveyed)",
                    "[F] Consultar {0} (Catalogado)",
                    "[F] Consultar {0} (Catalogado)",
                    "[F] 查看 {0} (已勘测)",
                    "[F] Consulter {0} (Répertorié)",
                    "[F] Prüfen: {0} (Erfasst)",
                    "[F] مراجعة {0} (تم المسح)"),
                ["prompt.conquest_gate"] = new LocalizedEntry(
                    "[F] Open Planetary Conquest (RTS)",
                    "[F] Abrir Conquista Planetária (RTS)",
                    "[F] Abrir Conquista Planetária (RTS)",
                    "[F] 开启行星征服 (RTS)",
                    "[F] Ouvrir la conquête planétaire (RTS)",
                    "[F] Planeteneroberung öffnen (RTS)",
                    "[F] فتح غزو الكوكب (RTS)"),
                ["prompt.return_orbit"] = new LocalizedEntry(
                    "[F] Return to Orbit ({0})",
                    "[F] Retornar à Órbita ({0})",
                    "[F] Regressar à Órbita ({0})",
                    "[F] 返回轨道 ({0})",
                    "[F] Retour en orbite ({0})",
                    "[F] Zurück in den Orbit ({0})",
                    "[F] العودة إلى المدار ({0})"),
                ["altar.modal_title"] = new LocalizedEntry(
                    "Frontier Survey Record",
                    "Registro de Fronteira",
                    "Registo de Fronteira",
                    "边境勘测档案",
                    "Rapport de frontière",
                    "Grenz-Erkundungsbericht",
                    "سجل مسح الحدود"),
                ["altar.reward_claimed"] = new LocalizedEntry(
                    "Survey reward claimed: +{0} XP · +{1} Minerals",
                    "Recompensa de reconhecimento obtida: +{0} XP · +{1} Minerais",
                    "Recompensa de reconhecimento obtida: +{0} XP · +{1} Minerais",
                    "已领取勘测奖励: +{0} 经验 · +{1} 矿物",
                    "Récompense reçue : +{0} XP · +{1} Minéraux",
                    "Belohnung erhalten: +{0} EP · +{1} Mineralien",
                    "تم استلام مكافأة المسح: +{0} خبرة · +{1} معادن"),
                ["altar.already_surveyed"] = new LocalizedEntry(
                    "This world is already logged in Fleet archives.",
                    "Este mundo já consta nos arquivos da Frota.",
                    "Este mundo já consta nos ficheiros da Frota.",
                    "该星球已记录在舰队档案中。",
                    "Ce monde figure déjà dans les archives de la Flotte.",
                    "Diese Welt ist bereits im Flottenarchiv erfasst.",
                    "هذا العالم مسجل بالفعل في أرشيف الأسطول."),
                ["altar.close_btn"] = new LocalizedEntry(
                    "Close [ESC]",
                    "Fechar [ESC]",
                    "Fechar [ESC]",
                    "关闭 [ESC]",
                    "Fermer [ESC]",
                    "Schließen [ESC]",
                    "إغلاق [ESC]"),
                ["boss.engaged"] = new LocalizedEntry(
                    "Guardian engaged: {0}",
                    "Guardião em alerta: {0}",
                    "Guardião em alerta: {0}",
                    "已惊动守护者: {0}",
                    "Gardien engagé : {0}",
                    "Wächter alarmiert: {0}",
                    "تم الاشتباك مع الحارس: {0}"),
                ["boss.defeated_toast"] = new LocalizedEntry(
                    "Guardian defeated! +{0} XP · +{1} Sovereigns",
                    "Guardião derrotado! +{0} XP · +{1} Soberanos",
                    "Guardião derrotado! +{0} XP · +{1} Soberanos",
                    "守护者已击败! +{0} 经验 · +{1} 君权币",
                    "Gardien vaincu ! +{0} XP · +{1} Souverains",
                    "Wächter besiegt! +{0} EP · +{1} Souveräne",
                    "تمت هزيمة الحارس! +{0} خبرة · +{1} عملة سيادية"),
                ["boss.hp_label"] = new LocalizedEntry(
                    "{0} / {1} HP",
                    "{0} / {1} HP",
                    "{0} / {1} HP",
                    "{0} / {1} 生命",
                    "{0} / {1} PV",
                    "{0} / {1} LP",
                    "{0} / {1} صحة"),
                ["boss.telegraph_warning"] = new LocalizedEntry(
                    "Warning: Energy Pulse!",
                    "Cuidado: Pulso de Energia!",
                    "Cuidado: Pulso de Energia!",
                    "警告: 能量脉冲!",
                    "Attention : impulsion d'énergie !",
                    "Warnung: Energieimpuls!",
                    "تحذير: نبضة طاقة!"),
                ["conquest.unavailable"] = new LocalizedEntry(
                    "Conquest is unavailable in this sector right now.",
                    "Conquista indisponível neste setor no momento.",
                    "Conquista indisponível neste setor de momento.",
                    "该星区当前无法进行征服。",
                    "La conquête est indisponible dans ce secteur pour le moment.",
                    "Eroberung ist in diesem Sektor derzeit nicht verfügbar.",
                    "الغزو غير متاح في هذا القطاع حاليا."),
                ["conquest.launching"] = new LocalizedEntry(
                    "Opening tactical conquest briefing...",
                    "Iniciando briefing tático de conquista...",
                    "A iniciar briefing tático de conquista...",
                    "正在打开征服战术简报...",
                    "Ouverture du briefing tactique de conquête...",
                    "Taktische Eroberungsbesprechung wird geöffnet...",
                    "جاري فتح الإيجاز التكتيكي للغزو..."),
                ["orbit.returning"] = new LocalizedEntry(
                    "Returning to orbit...",
                    "Retornando à órbita...",
                    "A regressar à órbita...",
                    "正在返回轨道...",
                    "Retour en orbite...",
                    "Rückkehr in den Orbit...",
                    "جاري العودة إلى المدار..."),
                ["hazard.None"] = new LocalizedEntry(
                    "Clear",
                    "Estável",
                    "Estável",
                    "稳定",
                    "Stable",
                    "Stabil",
                    "مستقر"),
                ["hazard.MagmaPulse"] = new LocalizedEntry(
                    "Magma Pulse",
                    "Pulso de Magma",
                    "Pulso de Magma",
                    "岩浆脉冲",
                    "Impulsion de magma",
                    "Magmaimpuls",
                    "نبضة حمم"),
                ["hazard.IonicTide"] = new LocalizedEntry(
                    "Ionic Tide",
                    "Maré Iônica",
                    "Maré Iónica",
                    "离子潮汐",
                    "Marée ionique",
                    "Ionengezeiten",
                    "مد أيوني"),
                ["hazard.SporeStorm"] = new LocalizedEntry(
                    "Spore Storm",
                    "Tempestade de Esporos",
                    "Tempestade de Esporos",
                    "孢子风暴",
                    "Tempête de spores",
                    "Sporensturm",
                    "عاصفة أبواغ"),
                ["hazard.AetherFissure"] = new LocalizedEntry(
                    "Aether Fissure",
                    "Fissura de Éter",
                    "Fissura de Éter",
                    "以太裂隙",
                    "Faille d'éther",
                    "Ätherspalt",
                    "صدع الأثير"),
                ["hazard.CryoStorm"] = new LocalizedEntry(
                    "Cryo Storm",
                    "Tempestade Criogênica",
                    "Tempestade Criogénica",
                    "低温风暴",
                    "Tempête cryogénique",
                    "Kryosturm",
                    "عاصفة جليدية"),
                ["faction.TerranUnion"] = new LocalizedEntry(
                    "Terran Union",
                    "União Terrana",
                    "União Terrana",
                    "泰拉联盟",
                    "Union terrienne",
                    "Terranische Union",
                    "الاتحاد الأرضي"),
                ["faction.AquaGuild"] = new LocalizedEntry(
                    "Aqua Guild",
                    "Guilda Aqua",
                    "Guilda Aqua",
                    "水澜公会",
                    "Guilde Aqua",
                    "Aqua-Gilde",
                    "نقابة الماء"),
                ["faction.PyroForge"] = new LocalizedEntry(
                    "Pyro Forge",
                    "Forja Pyro",
                    "Forja Pyro",
                    "炽炎熔炉",
                    "Forge Pyro",
                    "Pyro-Schmiede",
                    "مصهر النار"),
                ["faction.CrystalConclave"] = new LocalizedEntry(
                    "Crystal Conclave",
                    "Conclave de Cristal",
                    "Conclave de Cristal",
                    "水晶议会",
                    "Conclave de cristal",
                    "Kristall-Konklave",
                    "مجلس البلور"),
                ["faction.NomadFreefolk"] = new LocalizedEntry(
                    "Nomad Freefolk",
                    "Nômades Livres",
                    "Nómadas Livres",
                    "游牧自由民",
                    "Nomades libres",
                    "Freie Nomaden",
                    "الرحل الأحرار")
            };
        }

        private static Dictionary<string, PlanetLocalizationPack> BuildPlanetLocalizations()
        {
            return new Dictionary<string, PlanetLocalizationPack>(StringComparer.OrdinalIgnoreCase)
            {
                ["planet_vulcan"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Pyros IV", "Pyros IV", "Pyros IV", "炎星 IV", "Pyros IV", "Pyros IV", "بايروس IV"),
                    new LocalizedEntry("Pyros Caldera Altar", "Altar da Caldeira de Pyros", "Altar da Caldeira de Pyros", "炎星火山口祭坛", "Autel de la caldeira de Pyros", "Pyros-Kaldera-Altar", "مذبح فوهة بايروس"),
                    new LocalizedEntry("Ancient Mechanical Dragon", "Dragão Mecânico Ancestral", "Dragão Mecânico Ancestral", "远古机械巨龙", "Dragon mécanique ancestral", "Uralter Mechanischer Drache", "التنين الميكانيكي القديم"),
                    new LocalizedEntry(
                        "Pyros IV caldera detected. Thermal shields online; watch for magma pulses.",
                        "Caldeira de Pyros IV detectada. Escudos térmicos ativos; atenção aos pulsos de magma.",
                        "Caldeira de Pyros IV detetada. Escudos térmicos ativos; atenção aos pulsos de magma.",
                        "已抵达炎星 IV 火山口。热能护盾已开启，小心岩浆脉冲。",
                        "Caldeira de Pyros IV détectée. Boucliers thermiques actifs ; attention aux impulsions de magma.",
                        "Pyros-IV-Kaldera erkannt. Hitzeschilde aktiv; Vorsicht vor Magmaimpulsen.",
                        "تم رصد فوهة بايروس IV. الدروع الحرارية نشطة؛ انتبه لنبضات الحمم."),
                    new LocalizedEntry(
                        "Active volcanic caldera defended by two Archon Generals and frequent magma eruptions.",
                        "Cratera vulcânica ativa defendida por dois Generais Arcondes e erupções de magma frequentes.",
                        "Cratera vulcânica ativa defendida por dois Generais Arcondes e erupções de magma frequentes.",
                        "活跃的火山口，由两名执政官将军驻守并伴随频繁岩浆喷发。",
                        "Caldeira volcanique active défendue par deux généraux archontes et de fréquentes éruptions de magma.",
                        "Aktive Vulkankaldera, verteidigt von zwei Archon-Generälen und häufigen Magmaausbrüchen.",
                        "فوهة بركانية نشطة يدافع عنها قائدان من الأركون وتكثر فيها ثورات الحمم.")),
                ["cosmos_planet_12"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Vespera Prime", "Vespera Prime", "Vespera Prime", "暮星主星", "Vespera Prime", "Vespera Prime", "فيسبيرا برايم"),
                    new LocalizedEntry("Dawn Meadow Waystone", "Marco do Prado Alba", "Marco do Prado Alba", "曙光草甸界碑", "Stèle du pré d'Aube", "Morgenwiesen-Wegstein", "حجر مرج الفجر"),
                    new LocalizedEntry("Twin-Crowned Corolla Altar", "Altar Corola Bicéfalo", "Altar Corola Bicéfalo", "双冠花冕祭坛", "Autel corolle bicéphale", "Zweikroniger Blütenaltar", "مذبح التويج المزدوج"),
                    new LocalizedEntry(
                        "Welcome to Vespera Prime. Stable atmosphere and old Terran Union ruins ahead.",
                        "Bem-vindo a Vespera Prime. Atmosfera estável e ruínas antigas da União Terrana à vista.",
                        "Bem-vindo a Vespera Prime. Atmosfera estável e ruínas antigas da União Terrana à vista.",
                        "欢迎来到暮星主星。大气稳定，前方可见旧泰拉联盟遗迹。",
                        "Bienvenue sur Vespera Prime. Atmosphère stable et ruines anciennes de l'Union terrienne en vue.",
                        "Willkommen auf Vespera Prime. Stabile Atmosphäre und alte Ruinen der Terranischen Union voraus.",
                        "مرحبا بك في فيسبيرا برايم. غلاف جوي مستقر وآثار قديمة للاتحاد الأرضي في الأفق."),
                    new LocalizedEntry(
                        "Twilight frontier of fertile meadows and old Terran Union ruins. First outpost theater beyond the main campaign.",
                        "Mundo crepuscular de prados férteis e ruínas antigas da União Terrana. Primeiro posto avançado fora da campanha principal.",
                        "Mundo crepuscular de prados férteis e ruínas antigas da União Terrana. Primeiro posto avançado fora da campanha principal.",
                        "暮色边境星球，遍布肥沃草甸与旧泰拉联盟遗迹，是主线之外的首个前哨。",
                        "Monde crépusculaire aux prairies fertiles et ruines de l'Union terrienne. Premier avant-poste hors campagne.",
                        "Dämmerungswelt voller fruchtbarer Wiesen und alter Unionsruinen. Erster Außenposten jenseits der Hauptkampagne.",
                        "حدود شفقية ذات مروج خصبة وآثار قديمة للاتحاد الأرضي. أول موقع أمامي خارج الحملة الرئيسية.")),
                ["cosmos_planet_13"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Kaelor Abyssal", "Kaelor Abissal", "Kaelor Abissal", "深渊凯洛尔", "Kaelor Abyssal", "Kaelor Abyssal", "كايلور السحيق"),
                    new LocalizedEntry("Kaelor Beacon Shrine", "Santuário do Farol Kaelor", "Santuário do Farol Kaelor", "凯洛尔灯塔神龛", "Sanctuaire du phare Kaelor", "Kaelor-Leuchtfeuer-Schrein", "ضريح منارة كايلور"),
                    new LocalizedEntry("Electro-Tide Keel", "Quilha Eletro-Maré", "Quilha Eletro-Maré", "电潮龙骨兽", "Quille électro-marée", "Elektrotiden-Kiel", "عارضة المد الكهربائي"),
                    new LocalizedEntry(
                        "Touchdown on the Kaelor Abissal atoll. Keep clear of ionic tide discharges.",
                        "Pouso concluído no atol de Kaelor Abissal. Fique longe das descargas da maré iônica.",
                        "Aterragem concluída no atol de Kaelor Abissal. Afaste-se das descargas da maré iónica.",
                        "已降落深渊凯洛尔环礁，请避开离子潮汐放电。",
                        "Atterrissage sur l'atoll de Kaelor Abyssal. Évitez les décharges de marée ionique.",
                        "Landung auf dem Atoll von Kaelor Abyssal. Ionengezeiten-Entladungen meiden.",
                        "تم الهبوط على جزيرة كايلور السحيق. ابتعد عن تفريغات المد الأيوني."),
                    new LocalizedEntry(
                        "Submerged archipelago swept by briny currents and bioluminescent trenches defended by Nyxara and Kralox.",
                        "Arquipélago submerso cortado por correntes salinas e fossas bioluminescentes sob comando conjunto de Nyxara e Kralox.",
                        "Arquipélago submerso cortado por correntes salinas e fossas bioluminescentes sob comando conjunto de Nyxara e Kralox.",
                        "被咸水洋流与发光海沟割裂的水下群岛，由尼克萨拉与克拉洛克斯联合把守。",
                        "Archipel submergé balayé par des courants salins et des fosses bioluminescentes gardées par Nyxara et Kralox.",
                        "Versunkener Archipel voller Salzströmungen und leuchtender Gräben unter Nyxara und Kralox.",
                        "أرخبيل مغمور تجتاحه تيارات مالحة وخنادق مضيئة تحت قيادة نيكسارا وكرالوكس.")),
                ["cosmos_planet_15"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Zefiria IV", "Zefíria IV", "Zefíria IV", "泽菲利亚 IV", "Zéphiria IV", "Zephiria IV", "زيفيريا IV"),
                    new LocalizedEntry("High Breeze Totem", "Totem da Brisa Alta", "Totem da Brisa Alta", "高风图腾", "Totem de la haute brise", "Höhenwind-Totem", "طوطم النسيم العالي"),
                    new LocalizedEntry("Ancient Cosmic Serpent", "Serpente Cósmica Ancestral", "Serpente Cósmica Ancestral", "远古宇宙巨蛇", "Serpent cosmique ancestral", "Uralte Kosmische Schlange", "الأفعى الكونية القديمة"),
                    new LocalizedEntry(
                        "Strong winds across Zefiria IV. Nomadic spores drift over the high plateau.",
                        "Ventos fortes sobre Zefíria IV. Esporos nômades cruzam o planalto elevado.",
                        "Ventos fortes sobre Zefíria IV. Esporos nómadas cruzam o planalto elevado.",
                        "泽菲利亚 IV 狂风呼啸，游牧孢子掠过高地。",
                        "Vents violents sur Zéphiria IV. Des spores nomades dérivent sur le haut plateau.",
                        "Starke Winde über Zephiria IV. Nomadische Sporen treiben über das Hochplateau.",
                        "رياح قوية تجتاح زيفيريا IV. أبواغ رحالة تعبر الهضبة المرتفعة."),
                    new LocalizedEntry(
                        "Windswept highland canyons drifting with nomadic spore clouds. Zephyra stalks the exposed ridges.",
                        "Desfiladeiros varridos por ventos secos e nuvens de esporos nômades. Zephyra espreita os flancos elevados.",
                        "Desfiladeiros varridos por ventos secos e nuvens de esporos nómadas. Zephyra espreita os flancos elevados.",
                        "干风与游牧孢子云横扫的高地峡谷，泽菲拉潜伏在险峻山脊。",
                        "Canyons balayés par des vents secs et des nuages de spores nomades. Zephyra guette sur les crêtes.",
                        "Windgepeitschte Hochland-Canyons voller Sporenwolken. Zephyra lauert auf den Graten.",
                        "وديان مرتفعة تعصف بها الرياح الجافة وسحب الأبواغ. تتربص زيفايرا فوق القمم.")),
                ["cosmos_planet_16"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Agate Belt", "Cinturão de Ágata", "Cinturão de Ágata", "玛瑙带", "Ceinture d'Agate", "Achatgürtel", "حزام العقيق"),
                    new LocalizedEntry("Central Geode Altar", "Altar da Geoda Central", "Altar da Geoda Central", "中央晶洞祭坛", "Autel de la géode centrale", "Zentraler Geodenaltar", "مذبح الجيود المركزي"),
                    new LocalizedEntry("Crystal Wyvern", "Serpe de Cristal", "Serpe de Cristal", "水晶飞龙", "Wyverne de cristal", "Kristallwyvern", "تنين البلور المجنح"),
                    new LocalizedEntry(
                        "Anchorage stable in the Agate Belt. Aether fissures hum through the crystal veins.",
                        "Ancoragem estável no Cinturão de Ágata. Fissuras de éter vibram nos veios de cristal.",
                        "Ancoragem estável no Cinturão de Ágata. Fissuras de éter vibram nos veios de cristal.",
                        "玛瑙带泊位稳定，以太裂隙在晶脉间嗡鸣。",
                        "Ancrage stable dans la Ceinture d'Agate. Des failles d'éther vibrent dans les veines de cristal.",
                        "Verankerung im Achatgürtel stabil. Ätherspalten summen in den Kristalladern.",
                        "الرسو مستقر في حزام العقيق. صدوع الأثير تطن داخل عروق البلور."),
                    new LocalizedEntry(
                        "Mining colony threaded through banded agate geodes and crystal rifts patrolled by Vorath's vanguard.",
                        "Colônia mineradora em meio a geodas bandadas de ágata e fendas cristalinas patrulhadas pela vanguarda de Vorath.",
                        "Colónia mineira entre geodas bandadas de ágata e fendas cristalinas patrulhadas pela vanguarda de Vorath.",
                        "建于条纹玛瑙晶洞与水晶裂谷中的采矿殖民地，由沃拉斯先锋巡逻。",
                        "Colonie minière tracée parmi des géodes d'agate et failles cristallines sous la garde de Vorath.",
                        "Bergbaukolonie inmitten von Achatgeoden und Kristallspalten unter Voraths Vorhut.",
                        "مستعمرة تعدين بين جيود العقيق والشقوق البلورية تجوبها طليعة فوراث.")),
                ["cosmos_planet_18"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Frozen Thalassa", "Tálassa Gelada", "Tálassa Gelada", "冰封塔拉萨", "Thalassa gelée", "Gefrorene Thalassa", "تالاسا المتجمدة"),
                    new LocalizedEntry("Boreal Glacier Obelisk", "Obelisco do Glaciar Boreal", "Obelisco do Glaciar Boreal", "北境冰川方尖碑", "Obélisque du glacier boréal", "Borealer Gletscherobelisk", "مسلة النهر الجليدي الشمالي"),
                    new LocalizedEntry("Cosmic Leviathan", "Leviatã Cósmico", "Leviatã Cósmico", "宇宙利维坦", "Léviathan cosmique", "Kosmischer Leviathan", "لوياثان كوني"),
                    new LocalizedEntry(
                        "Glacial shelf of Frozen Thalassa reached. Cryo storms sweeping from the north.",
                        "Plataforma glacial de Tálassa Gelada liberada. Tempestades criogênicas ao norte.",
                        "Plataforma glacial de Tálassa Gelada libertada. Tempestades criogénicas a norte.",
                        "已抵达冰封塔拉萨冰架，北方正席卷低温风暴。",
                        "Banquise de Thalassa gelée atteinte. Des tempêtes cryogéniques balaient le nord.",
                        "Eisschelf der Gefrorenen Thalassa erreicht. Kryostürme ziehen aus dem Norden auf.",
                        "تم الوصول إلى الجرف الجليدي لتالاسا المتجمدة. عواصف جليدية تهب من الشمال."),
                    new LocalizedEntry(
                        "Frozen seas and ice shelves swept by Cryo Storms that chill and slow troops around a Cosmic Leviathan.",
                        "Mares congelados e plataformas de gelo varridas por Tempestades Criogênicas que retardam tropas ao redor de um Leviatã Cósmico.",
                        "Mares congelados e plataformas de gelo varridas por Tempestades Criogénicas que retardam tropas em redor de um Leviatã Cósmico.",
                        "冰封之海与冰架在低温风暴中冻结缓速部队，环伺着一头宇宙利维坦。",
                        "Mers gelées et banquises balayées par des tempêtes cryogéniques autour d'un Léviathan cosmique.",
                        "Zugefrorene Meere und Eisschelfe unter Kryostürmen rund um einen Kosmischen Leviathan.",
                        "بحار متجمدة وجروف جليدية تجتاحها عواصف قارسة تحيط بلوياثان كوني.")),
                ["cosmos_planet_20"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Jade Sanctuary", "Santuário de Jade", "Santuário de Jade", "翡翠圣所", "Sanctuaire de Jade", "Jade-Heiligtum", "ملاذ اليشم"),
                    new LocalizedEntry("Emerald Lotus Shrine", "Santuário do Lótus Esmeralda", "Santuário do Lótus Esmeralda", "碧玉莲花神龛", "Sanctuaire du lotus émeraude", "Smaragdlotus-Schrein", "ضريح اللوتس الزمردي"),
                    new LocalizedEntry("Orchid Hydra", "Hidra Orquídea", "Hidra Orquídea", "幽兰九头蛇", "Hydre orchidée", "Orchideen-Hydra", "هيدرا السحلب"),
                    new LocalizedEntry(
                        "High bio-signatures inside Jade Sanctuary. Dense spores blanket the grove.",
                        "Sinais vitais elevados no Santuário de Jade. Esporos densos cobrem o bosque.",
                        "Sinais vitais elevados no Santuário de Jade. Esporos densos cobrem o bosque.",
                        "翡翠圣所生命信号浓烈，稠密孢子笼罩整片林地。",
                        "Fortes biosignatures au Sanctuaire de Jade. Des spores denses recouvrent le bosquet.",
                        "Hohe Biosignaturen im Jade-Heiligtum. Dichte Sporen bedecken den Hain.",
                        "مؤشرات حيوية مرتفعة في ملاذ اليشم. أبواغ كثيفة تغطي البستان."),
                    new LocalizedEntry(
                        "Sacred emerald grove choked with healing spores twisted by Morthael's entropic rites.",
                        "Bosque sagrado de folhagem esmeralda tomado por esporos curativos corrompidos pelos rituais de Morthael.",
                        "Bosque sagrado de folhagem esmeralda tomado por esporos curativos corrompidos pelos rituais de Morthael.",
                        "翠绿圣林弥漫着被莫萨尔熵化仪式扭曲的治愈孢子。",
                        "Bosquet sacré émeraude envahi par des spores curatives perverties par Morthael.",
                        "Heiliger Smaragdhain, erstickt von Heilsporen, die Morthael verderbt hat.",
                        "بستان زمردي مقدس تخنقه أبواغ شافية أفسدتها طقوس مورثايل.")),
                ["cosmos_planet_21"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Crimson Scarp", "Escarpa Carmesim", "Escarpa Carmesim", "赤红断崖", "Escarpement carmin", "Karminsteilstufe", "الجرف القرمزي"),
                    new LocalizedEntry("Red Mesa Cairn", "Marco da Mesa Vermelha", "Marco da Mesa Vermelha", "赤岩台地石冢", "Cairn de la mesa rouge", "Rotplateau-Mal", "نصب الهضبة الحمراء"),
                    new LocalizedEntry("Crimson Scorpion", "Escorpião Carmesim", "Escorpião Carmesim", "赤红蝎王", "Scorpion carmin", "Karminskorpion", "العقرب القرمزي"),
                    new LocalizedEntry(
                        "High surface temperature on Crimson Scarp. Iron-red ravines dead ahead.",
                        "Temperatura superficial alta na Escarpa Carmesim. Ravinas ferruginosas à frente.",
                        "Temperatura superficial alta na Escarpa Carmesim. Ravinas ferruginosas à frente.",
                        "赤红断崖地表高温，铁锈色峡谷就在前方。",
                        "Température élevée sur l'Escarpement carmin. Des ravins rouge fer se dressent devant.",
                        "Hohe Oberflächentemperatur an der Karminsteilstufe. Eisenrote Schluchten voraus.",
                        "درجة حرارة سطحية مرتفعة على الجرف القرمزي. أخاديد حمراء أمامنا."),
                    new LocalizedEntry(
                        "Iron-red sandstone plateaus sliced by scorching ravines and nests of the Crimson Scorpion.",
                        "Planaltos de arenito ferruginoso cortados por ravinas quentes e ninhos do temido Escorpião Carmesim.",
                        "Planaltos de arenito ferruginoso cortados por ravinas quentes e ninhos do temido Escorpião Carmesim.",
                        "铁红砂岩高原被灼热峡谷切开，潜伏着赤红蝎王巢穴。",
                        "Plateaux de grès rouge fer découpés de ravins brûlants et de nids du Scorpion carmin.",
                        "Eisenrote Sandsteinplateaus, durchzogen von heißen Schluchten und Skorpionnestern.",
                        "هضاب من الحجر الرملي الأحمر تقطعها أخاديد لافحة وأوكار العقرب القرمزي.")),
                ["cosmos_planet_22"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Aurelia Nova", "Aurelia Nova", "Aurelia Nova", "新奥蕾莉亚", "Aurelia Nova", "Aurelia Nova", "أوريليا نوفا"),
                    new LocalizedEntry("Aurelian Choir Altar", "Altar do Coro Aurélio", "Altar do Coro Aurélio", "金辉圣咏祭坛", "Autel du chœur aurélien", "Aurelia-Chor-Altar", "مذبح جوقة أوريليا"),
                    new LocalizedEntry("Starlight Petal Drake", "Draco de Pétalas Estelares", "Draco de Pétalas Estelares", "星瓣幼龙", "Drake des pétales stellaires", "Sternenblüten-Drache", "تنين بتلات النجوم"),
                    new LocalizedEntry(
                        "Aurelia Nova locked. Golden quartz needles amplify the surrounding aether fissures.",
                        "Aurelia Nova em foco. Agulhas de quartzo dourado amplificam as fissuras de éter.",
                        "Aurelia Nova em foco. Agulhas de quartzo dourado amplificam as fissuras de éter.",
                        "已锁定新奥蕾莉亚。金色石英尖塔放大了周围的以太裂隙。",
                        "Aurelia Nova verrouillée. Les aiguilles de quartz doré amplifient les failles d'éther.",
                        "Aurelia Nova erfasst. Goldene Quarznadeln verstärken die Ätherspalten.",
                        "تم تثبيت المسار إلى أوريليا نوفا. إبر الكوارتز الذهبي تضخم صدوع الأثير."),
                    new LocalizedEntry(
                        "Golden quartz citadel riven by orbital Aether Fissures and patrolled by the Starlight Petal Drake.",
                        "Cidadela de quartzo dourado rasgada por Fissuras de Éter orbitais e sobrevoada pelo Draco de Pétalas Estelares.",
                        "Cidadela de quartzo dourado rasgada por Fissuras de Éter orbitais e sobrevoada pelo Draco de Pétalas Estelares.",
                        "被轨道以太裂隙撕裂的金色石英要塞，由星瓣幼龙巡空警戒。",
                        "Citadelle de quartz doré fendue par des failles d'éther et survolée par le Drake stellaire.",
                        "Goldene Quarzzitadelle, zerrissen von Ätherspalten und bewacht vom Sternenblüten-Drachen.",
                        "قلعة كوارتز ذهبي تشقها صدوع أثير مدارية ويحرسها تنين بتلات النجوم.")),
                ["cosmos_planet_23"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Quartz Bastion", "Bastião de Quartzo", "Bastião de Quartzo", "石英堡垒", "Bastion de Quartz", "Quarzbastion", "معقل الكوارتز"),
                    new LocalizedEntry("Opal Bulwark Seal", "Selo do Baluarte Opala", "Selo do Baluarte Opala", "蛋白石壁垒封印", "Sceau du rempart d'opale", "Opal-Bollwerksiegel", "ختم حصن الأوبال"),
                    new LocalizedEntry("Owl King of No-Zero", "Rei Coruja de No-Zero", "Rei Coruja de No-Zero", "零界枭王", "Roi chouette de No-Zero", "Eulenkönig von No-Zero", "ملك البوم في نو زيرو"),
                    new LocalizedEntry(
                        "Quartz Bastion fortress detected. Opal pillars echo with aether energy.",
                        "Fortaleza do Bastião de Quartzo detectada. Pilares de opala ecoam energia etérea.",
                        "Fortaleza do Bastião de Quartzo detetada. Pilares de opala ecoam energia etérea.",
                        "已侦测到石英堡垒要塞，蛋白石立柱回响着以太能量。",
                        "Forteresse du Bastion de Quartz détectée. Les piliers d'opale résonnent d'éther.",
                        "Festung Quarzbastion erkannt. Opalsäulen hallen von Ätherenergie wider.",
                        "تم رصد قلعة معقل الكوارتز. أعمدة الأوبال يتردد صداها بطاقة الأثير."),
                    new LocalizedEntry(
                        "Prismatic Conclave fortress where opal pillars amplify aether discharges beneath the Owl King's gaze.",
                        "Fortaleza prismática do Conclave onde pilares de opala amplificam descargas de éter sob guarda do Rei Coruja.",
                        "Fortaleza prismática do Conclave onde pilares de opala amplificam descargas de éter sob guarda do Rei Coruja.",
                        "议会棱晶要塞，蛋白石巨柱在枭王注视下放大以太放电。",
                        "Forteresse prismatique du Conclave où l'opale amplifie l'éther sous le regard du Roi chouette.",
                        "Prismatische Konklavenfestung, in der Opalsäulen Äther unter dem Blick des Eulenkönigs verstärken.",
                        "قلعة منشورية للمجلس تضخم فيها أعمدة الأوبال شحنات الأثير تحت أنظار ملك البوم.")),
                ["cosmos_planet_24"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Grey Horizon", "Horizonte Cinza", "Horizonte Cinza", "灰烬地平线", "Horizon gris", "Grauer Horizont", "الأفق الرمادي"),
                    new LocalizedEntry("Ash Dune Monolith", "Monólito da Duna Cinza", "Monólito da Duna Cinza", "灰沙巨石碑", "Monolithe de la dune grise", "Aschesand-Monolith", "مسلة الكثيب الرمادي"),
                    new LocalizedEntry("Subterranean Colossus", "Colosso Subterrâneo", "Colosso Subterrâneo", "地底巨像", "Colosse souterrain", "Unterirdischer Koloss", "العملاق الجوفي"),
                    new LocalizedEntry(
                        "Thick ash over Grey Horizon. Seismic tremors herald the Subterranean Colossus.",
                        "Cinzas densas em Horizonte Cinza. Tremores sísmicos anunciam o Colosso Subterrâneo.",
                        "Cinzas densas em Horizonte Cinza. Tremores sísmicos anunciam o Colosso Subterrâneo.",
                        "灰烬地平线烟尘弥漫，地震预示着地底巨像现身。",
                        "Cendres épaisses sur Horizon gris. Des secousses annoncent le Colosse souterrain.",
                        "Dichte Asche über dem Grauen Horizont. Beben kündigen den Unterirdischen Koloss an.",
                        "رماد كثيف يغطي الأفق الرمادي. هزات أرضية تنذر بقدوم العملاق الجوفي."),
                    new LocalizedEntry(
                        "Ash-choked frontier desert shaken by seismic pulses where Morthael and Kralox entrench a Subterranean Colossus.",
                        "Deserto de cinzas estéreis varrido por pulsos telúricos onde Morthael e Kralox blindaram um Colosso Subterrâneo.",
                        "Deserto de cinzas estéreis varrido por pulsos telúricos onde Morthael e Kralox blindaram um Colosso Subterrâneo.",
                        "震波不断的不毛灰烬荒漠，莫萨尔与克拉洛克斯在此部署了重甲地底巨像。",
                        "Désert de cendres secoué par des pulsations sismiques où Morthael et Kralox retranchent un Colosse.",
                        "Aschewüste voller Beben, in der Morthael und Kralox einen gepanzerten Koloss verschanzen.",
                        "صحراء رماد قاحلة تهزها نبضات زلزالية يحصن فيها مورثايل وكرالوكس العملاق الجوفي.")),
                ["cosmos_planet_jupiter"] = new PlanetLocalizationPack(
                    new LocalizedEntry("Jupiter Titan", "Júpiter Titã", "Júpiter Titã", "泰坦木星", "Jupiter Titan", "Jupiter Titan", "جوبيتر تايتان"),
                    new LocalizedEntry("Great Storm Sextant", "Sextante da Grande Tempestade", "Sextante da Grande Tempestade", "大风暴六分仪", "Sextant de la grande tempête", "Großer-Sturm-Sextant", "سدسية العاصفة الكبرى"),
                    new LocalizedEntry("Starlight Veil Whale", "Baleia do Véu Estelar", "Baleia do Véu Estelar", "星幕巨鲸", "Baleine du voile stellaire", "Sternenschleier-Wal", "حوت حجاب النجوم"),
                    new LocalizedEntry(
                        "Jupiter Titan cyclonic deck online. Extreme tier: ready your fleet and squad.",
                        "Plataforma ciclônica de Júpiter Titã ativa. Nível extremo: prepare sua frota e equipe.",
                        "Plataforma ciclónica de Júpiter Titã ativa. Nível extremo: prepare a sua frota e equipa.",
                        "泰坦木星气旋平台上线。极限危险等级：整备舰队与小队。",
                        "Plateforme cyclonique de Jupiter Titan active. Niveau extrême : préparez flotte et escouade.",
                        "Zyklonplattform von Jupiter Titan aktiv. Extremstufe: Flotte und Trupp bereithalten.",
                        "منصة الإعصار في جوبيتر تايتان نشطة. مستوى خطر أقصى: جهز أسطولك وفريقك."),
                    new LocalizedEntry(
                        "Orbital battle platforms above the gas giant's cyclonic bands. Only hardened fleets break the final blockade.",
                        "Plataformas de combate acima das faixas ciclônicas do gigante gasoso. Apenas frotas reforçadas rompem o bloqueio final.",
                        "Plataformas de combate acima das faixas ciclónicas do gigante gasoso. Apenas frotas reforçadas rompem o bloqueio final.",
                        "气态巨行星气旋带之上的轨道战台，唯有精锐舰队才能突破最终封锁。",
                        "Plateformes de combat au-dessus du géant gazeux. Seules les flottes aguerries brisent le blocus final.",
                        "Kampfplattformen über den Zyklonbändern des Gasriesen. Nur gestählte Flotten brechen die Blockade.",
                        "منصات قتالية فوق أحزمة الإعصار للعملاق الغازي. الأساطيل الصلبة وحدها تكسر الحصار الأخير."))
            };
        }
    }
}
