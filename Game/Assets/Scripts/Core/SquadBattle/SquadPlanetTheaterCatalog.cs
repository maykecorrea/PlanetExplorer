using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>Seis arquiteturas táticas distintas para os mapas de Conquista Planetária.</summary>
    public enum SquadTheaterLayoutKind
    {
        FendaDeAurora = 0,
        ArquipelagoAbissal = 1,
        CaldeiraVulcanica = 2,
        LabirintoPrismas = 3,
        CanyonDunas = 4,
        CidadelaEclipse = 5
    }

    /// <summary>Perigos ambientais periódicos de bioma no modo Conquista Planetária.</summary>
    public enum SquadBiomeHazardKind
    {
        None = 0,
        MagmaPulse = 1,
        IonicTide = 2,
        SporeStorm = 3,
        AetherFissure = 4,
        CryoStorm = 5
    }

    /// <summary>Cor RGB normalizada (0..1) em C# puro, sem depender de UnityEngine.</summary>
    [Serializable]
    public struct SquadRgbFloat
    {
        public float R;
        public float G;
        public float B;

        public SquadRgbFloat(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        public override string ToString() => $"({R:0.00}, {G:0.00}, {B:0.00})";
    }

    /// <summary>Paleta cromática pura C# do teatro de guerra planetário (terreno, névoa, luz, rochas e cristais).</summary>
    [Serializable]
    public sealed class SquadTheaterPalette
    {
        public SquadRgbFloat Ground;
        public SquadRgbFloat GroundAlt;
        public SquadRgbFloat Fog;
        public SquadRgbFloat Light;
        public SquadRgbFloat Rock;
        public SquadRgbFloat Crystal;
    }

    /// <summary>Especificação completa de um teatro de guerra planetário (layout, bioma, perigo, economia, IA e generais).</summary>
    public sealed class SquadPlanetTheaterSpec
    {
        public string PlanetId;
        public string PlanetNamePt;
        public SquadTheaterLayoutKind LayoutKind;
        public PlanetBiome Biome;
        public int DangerLevel = 1;
        public PlanetRarity Rarity = PlanetRarity.Common;
        public SquadBiomeHazardKind HazardKind = SquadBiomeHazardKind.None;
        public float HazardIntervalSeconds = 22f;
        public float HazardRadius = 8.5f;
        public int HazardDamage = 75;
        public SquadTheaterPalette Palette;
        public string[] CreepPool = Array.Empty<string>();
        public string BossCreepId = "creep_dragao";
        public int StartMinerals = 650;
        public int StartMetals = 320;
        public int StartOrganic = 120;
        public float ArchonAiMultiplier = 1.0f;
        public string[] DefendingGeneralIds = Array.Empty<string>();
        public int WidthTiles = 96;
        public int HeightTiles = 96;
        public string[] RelayNamesPt = { "Relé Tático Alfa", "Relé Tático Beta" };
        public string DescriptionPt = "";
        public string DescriptionEn = "";
        /// <summary>
        /// Indica se este teatro aceita partidas RTS de Conquista Planetária.
        /// Falso apenas para santuários secretos somente-leitura (ex.: <c>planet_secret_aether</c>).
        /// </summary>
        public bool SupportsRts = true;

        public bool IsEndgame => DangerLevel >= 4 && Rarity == PlanetRarity.Legendary;

        /// <summary>Resolve os Generais Arcondes defensores definidos para este teatro de guerra.</summary>
        public List<SquadArchonGeneralDef> BuildDefendingGenerals()
        {
            SquadConquestCatalog.EnsureInitialized();
            var list = new List<SquadArchonGeneralDef>();
            if (DefendingGeneralIds != null)
            {
                for (int i = 0; i < DefendingGeneralIds.Length; i++)
                {
                    var gen = SquadConquestCatalog.GetArchonGeneral(DefendingGeneralIds[i]);
                    if (gen != null) list.Add(gen);
                }
            }
            if (list.Count == 0)
            {
                int tier = Math.Max(1, DangerLevel + (Rarity == PlanetRarity.Legendary ? 1 : 0));
                list.AddRange(SquadConquestCatalog.GetDefendingGeneralsForPlanet(PlanetId, tier));
            }
            return list;
        }
    }

    /// <summary>
    /// Catálogo oficial dos teatros de guerra RTS para todos os 10 planetas conquistáveis de <see cref="StarGalaxySystem"/>
    /// (excluindo <c>planet_khardun</c>), os 15 mundos Cosmos Extra, metadados somente-leitura do santuário secreto
    /// (<c>planet_secret_aether</c>, <c>SupportsRts = false</c>) e fallback automático por bioma/perigo/raridade.
    /// </summary>
    public static class SquadPlanetTheaterCatalog
    {
        public const string OriginPlanetKharDun = "planet_khardun";

        private static readonly string[] CampaignOrder =
        {
            "planet_terra_verde",
            "planet_oceania",
            "planet_ferrum",
            "planet_cristal",
            "planet_vulcan",
            "planet_duna",
            "planet_vyr",
            "planet_fenda",
            "planet_eclipse",
            "planet_anu_core"
        };

        private static readonly string[] CosmosExtraOrder =
        {
            "cosmos_planet_12",
            "cosmos_planet_13",
            "cosmos_planet_14",
            "cosmos_planet_15",
            "cosmos_planet_16",
            "cosmos_planet_17",
            "cosmos_planet_18",
            "cosmos_planet_19",
            "cosmos_planet_20",
            "cosmos_planet_21",
            "cosmos_planet_22",
            "cosmos_planet_23",
            "cosmos_planet_24",
            "cosmos_planet_25",
            "cosmos_planet_jupiter"
        };

        private static readonly Dictionary<string, SquadPlanetTheaterSpec> _specs =
            new Dictionary<string, SquadPlanetTheaterSpec>(StringComparer.OrdinalIgnoreCase);

        static SquadPlanetTheaterCatalog()
        {
            RegisterCampaignTheaters();
            RegisterSecretTheater();
            RegisterCosmosExtraTheaters();
        }

        public static bool IsConquerablePlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string clean = planetId.Trim();
            if (string.Equals(clean, OriginPlanetKharDun, StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.Equals(clean, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
                return false;
            if (SecretPlanetSceneCatalog.TryGetByPlanetId(clean, out var secretSpec) && !secretSpec.SupportsPlanetaryConquestRts)
                return false;
            if (StarGalaxySystem.IsStoryWaypointPlanetId(clean))
                return false;
            return true;
        }

        public static IReadOnlyList<SquadPlanetTheaterSpec> GetAllMappedCampaignTheaters()
        {
            var list = new List<SquadPlanetTheaterSpec>(CampaignOrder.Length);
            for (int i = 0; i < CampaignOrder.Length; i++)
                list.Add(_specs[CampaignOrder[i]]);
            return list;
        }

        public static IReadOnlyList<SquadPlanetTheaterSpec> GetAllCosmosExtraTheaters()
        {
            var list = new List<SquadPlanetTheaterSpec>(CosmosExtraOrder.Length);
            for (int i = 0; i < CosmosExtraOrder.Length; i++)
                list.Add(_specs[CosmosExtraOrder[i]]);
            return list;
        }

        public static SquadPlanetTheaterSpec GetForPlanet(PlanetNode planet)
        {
            if (planet == null)
                return BuildFallbackSpec("planet_fallback", "Setor Desconhecido", PlanetBiome.Temperate, 1, PlanetRarity.Common);

            if (_specs.TryGetValue(planet.PlanetId ?? "", out var mapped))
                return mapped;

            return BuildFallbackSpec(planet.PlanetId, planet.Name, planet.Biome, Math.Max(1, planet.DangerLevel), planet.Rarity);
        }

        public static SquadPlanetTheaterSpec GetForPlanetId(
            string planetId,
            PlanetBiome fallbackBiome = PlanetBiome.Temperate,
            int dangerLevel = 1,
            PlanetRarity rarity = PlanetRarity.Common,
            string displayName = null)
        {
            if (!string.IsNullOrWhiteSpace(planetId) && _specs.TryGetValue(planetId, out var mapped))
                return mapped;

            return BuildFallbackSpec(planetId, displayName, fallbackBiome, Math.Max(1, dangerLevel), rarity);
        }

        public static SquadBiomeHazardKind GetDefaultHazardForBiome(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Volcanic: return SquadBiomeHazardKind.MagmaPulse;
                case PlanetBiome.Oceanic: return SquadBiomeHazardKind.IonicTide;
                case PlanetBiome.Arid: return SquadBiomeHazardKind.MagmaPulse;
                case PlanetBiome.Crystalline: return SquadBiomeHazardKind.AetherFissure;
                case PlanetBiome.Glacial: return SquadBiomeHazardKind.CryoStorm;
                default: return SquadBiomeHazardKind.None;
            }
        }

        public static SquadTheaterLayoutKind GetLayoutForBiome(PlanetBiome biome, int dangerLevel, PlanetRarity rarity)
        {
            if (dangerLevel >= 4 && rarity == PlanetRarity.Legendary)
                return SquadTheaterLayoutKind.CidadelaEclipse;

            switch (biome)
            {
                case PlanetBiome.Oceanic: return SquadTheaterLayoutKind.ArquipelagoAbissal;
                case PlanetBiome.Volcanic: return SquadTheaterLayoutKind.CaldeiraVulcanica;
                case PlanetBiome.Crystalline: return SquadTheaterLayoutKind.LabirintoPrismas;
                case PlanetBiome.Arid: return SquadTheaterLayoutKind.CanyonDunas;
                case PlanetBiome.Glacial: return SquadTheaterLayoutKind.ArquipelagoAbissal;
                default: return SquadTheaterLayoutKind.FendaDeAurora;
            }
        }

        public static SquadTheaterPalette GetPaletteForLayout(SquadTheaterLayoutKind layout)
        {
            switch (layout)
            {
                case SquadTheaterLayoutKind.ArquipelagoAbissal:
                    return new SquadTheaterPalette
                    {
                        Ground = new SquadRgbFloat(0.11f, 0.27f, 0.34f),
                        GroundAlt = new SquadRgbFloat(0.18f, 0.42f, 0.46f),
                        Fog = new SquadRgbFloat(0.08f, 0.22f, 0.32f),
                        Light = new SquadRgbFloat(0.76f, 0.94f, 1.00f),
                        Rock = new SquadRgbFloat(0.24f, 0.31f, 0.35f),
                        Crystal = new SquadRgbFloat(0.22f, 0.88f, 0.95f)
                    };
                case SquadTheaterLayoutKind.CaldeiraVulcanica:
                    return new SquadTheaterPalette
                    {
                        Ground = new SquadRgbFloat(0.20f, 0.14f, 0.13f),
                        GroundAlt = new SquadRgbFloat(0.36f, 0.16f, 0.10f),
                        Fog = new SquadRgbFloat(0.28f, 0.11f, 0.08f),
                        Light = new SquadRgbFloat(1.00f, 0.72f, 0.46f),
                        Rock = new SquadRgbFloat(0.18f, 0.14f, 0.14f),
                        Crystal = new SquadRgbFloat(1.00f, 0.40f, 0.14f)
                    };
                case SquadTheaterLayoutKind.LabirintoPrismas:
                    return new SquadTheaterPalette
                    {
                        Ground = new SquadRgbFloat(0.17f, 0.16f, 0.30f),
                        GroundAlt = new SquadRgbFloat(0.27f, 0.24f, 0.46f),
                        Fog = new SquadRgbFloat(0.16f, 0.12f, 0.32f),
                        Light = new SquadRgbFloat(0.86f, 0.82f, 1.00f),
                        Rock = new SquadRgbFloat(0.31f, 0.29f, 0.48f),
                        Crystal = new SquadRgbFloat(0.55f, 0.95f, 1.00f)
                    };
                case SquadTheaterLayoutKind.CanyonDunas:
                    return new SquadTheaterPalette
                    {
                        Ground = new SquadRgbFloat(0.56f, 0.42f, 0.24f),
                        GroundAlt = new SquadRgbFloat(0.45f, 0.31f, 0.17f),
                        Fog = new SquadRgbFloat(0.52f, 0.39f, 0.24f),
                        Light = new SquadRgbFloat(1.00f, 0.91f, 0.72f),
                        Rock = new SquadRgbFloat(0.42f, 0.29f, 0.19f),
                        Crystal = new SquadRgbFloat(0.95f, 0.74f, 0.28f)
                    };
                case SquadTheaterLayoutKind.CidadelaEclipse:
                    return new SquadTheaterPalette
                    {
                        Ground = new SquadRgbFloat(0.13f, 0.12f, 0.18f),
                        GroundAlt = new SquadRgbFloat(0.23f, 0.17f, 0.29f),
                        Fog = new SquadRgbFloat(0.10f, 0.08f, 0.16f),
                        Light = new SquadRgbFloat(0.92f, 0.80f, 0.62f),
                        Rock = new SquadRgbFloat(0.20f, 0.18f, 0.25f),
                        Crystal = new SquadRgbFloat(0.76f, 0.42f, 0.98f)
                    };
                default: // FendaDeAurora
                    return new SquadTheaterPalette
                    {
                        Ground = new SquadRgbFloat(0.22f, 0.35f, 0.22f),
                        GroundAlt = new SquadRgbFloat(0.30f, 0.44f, 0.26f),
                        Fog = new SquadRgbFloat(0.24f, 0.36f, 0.32f),
                        Light = new SquadRgbFloat(0.96f, 0.97f, 0.88f),
                        Rock = new SquadRgbFloat(0.34f, 0.36f, 0.34f),
                        Crystal = new SquadRgbFloat(0.30f, 0.86f, 0.76f)
                    };
            }
        }

        public static string[] GetDefaultCreepPoolForBiome(PlanetBiome biome, int dangerLevel)
        {
            if (dangerLevel >= 4)
                return new[] { "creep_cao", "creep_espreitador", "creep_farol", "creep_wyvern", "creep_dragao_3cab" };
            switch (biome)
            {
                case PlanetBiome.Volcanic:
                    return new[] { "creep_ferrum_sapo", "creep_cao", "creep_ferrum_tardigrado", "creep_escorp_carm" };
                case PlanetBiome.Oceanic:
                    return new[] { "creep_sapo", "creep_nevoa_boia", "creep_nevoa_sifao", "creep_wyvern" };
                case PlanetBiome.Crystalline:
                    return new[] { "creep_trilobita", "creep_calice", "creep_nozero_sentinela", "creep_farol" };
                case PlanetBiome.Arid:
                    return new[] { "creep_guaxinim", "creep_miragem_peao", "creep_miragem_tripode", "creep_goblin" };
                case PlanetBiome.Glacial:
                    return new[] { "creep_nevoa_boia", "creep_eclipse_estalagmite", "creep_nevoa_vela", "creep_nevoa_quilha" };
                default:
                    return new[] { "creep_sapo", "creep_trilobita", "creep_guaxinim", "creep_pangolim" };
            }
        }

        private static SquadPlanetTheaterSpec BuildFallbackSpec(string planetId, string displayName, PlanetBiome biome, int dangerLevel, PlanetRarity rarity)
        {
            int d = Math.Max(1, Math.Min(4, dangerLevel));
            var layout = GetLayoutForBiome(biome, d, rarity);
            var hazard = GetDefaultHazardForBiome(biome);
            bool twoGenerals = d >= 3 || rarity == PlanetRarity.Legendary;
            string[] gens = ResolveDefaultGenerals(d, rarity, twoGenerals);
            float aiMult = 0.95f + (d - 1) * 0.14f + (rarity == PlanetRarity.Legendary ? 0.12f : rarity == PlanetRarity.Rare ? 0.05f : 0f);
            string name = string.IsNullOrWhiteSpace(displayName) ? (string.IsNullOrWhiteSpace(planetId) ? "Fronteira Planetária" : planetId) : displayName;

            return new SquadPlanetTheaterSpec
            {
                PlanetId = planetId ?? "planet_unknown",
                PlanetNamePt = name,
                LayoutKind = layout,
                Biome = biome,
                DangerLevel = d,
                Rarity = rarity,
                HazardKind = hazard,
                HazardIntervalSeconds = hazard == SquadBiomeHazardKind.None ? 0f : Math.Max(16f, 26f - d * 2f),
                HazardRadius = 8.0f + d * 0.5f,
                HazardDamage = 55 + d * 20,
                Palette = biome == PlanetBiome.Glacial
                    ? Pal(0.34f, 0.56f, 0.72f, 0.64f, 0.82f, 0.94f, 0.44f, 0.66f, 0.82f, 0.92f, 0.98f, 1.00f, 0.28f, 0.40f, 0.54f, 0.50f, 0.96f, 1.00f)
                    : GetPaletteForLayout(layout),
                CreepPool = GetDefaultCreepPoolForBiome(biome, d),
                BossCreepId = d >= 3 ? "creep_dragao" : "creep_wyvern",
                StartMinerals = 650 + (d >= 3 ? 80 : 0),
                StartMetals = 320 + (d >= 3 ? 50 : 0),
                StartOrganic = 120 + (d >= 3 ? 20 : 0),
                ArchonAiMultiplier = aiMult,
                DefendingGeneralIds = gens,
                WidthTiles = 96,
                HeightTiles = 96,
                RelayNamesPt = new[] { "Relé do Flanco Norte", "Relé do Flanco Sul" },
                DescriptionPt = $"Teatro de guerra {layout} ({biome}, Perigo {d}). Controle os 2 Relés Táticos para vantagem econômica e Ataque Orbital.",
                DescriptionEn = $"War theater {layout} ({biome}, Danger {d}). Hold both Tactical Relays for economy and Orbital Strike cooldown bonus."
            };
        }

        private static string[] ResolveDefaultGenerals(int dangerLevel, PlanetRarity rarity, bool twoGenerals)
        {
            string primary = dangerLevel >= 4 && rarity == PlanetRarity.Legendary ? "gen_archon_malakor_avatar"
                : dangerLevel >= 4 ? "gen_archon_nyxara"
                : dangerLevel == 3 ? "gen_archon_kralox"
                : dangerLevel == 2 ? "gen_archon_zephyra"
                : "gen_archon_vorath";
            if (!twoGenerals) return new[] { primary };
            string secondary = primary == "gen_archon_malakor_avatar" ? "gen_archon_nyxara"
                : primary == "gen_archon_kralox" ? "gen_archon_zephyra"
                : primary == "gen_archon_nyxara" ? "gen_archon_vorath"
                : "gen_archon_morthael";
            return new[] { primary, secondary };
        }

        private static void Register(SquadPlanetTheaterSpec spec)
        {
            _specs[spec.PlanetId] = spec;
        }

        private static void RegisterCampaignTheaters()
        {
            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_terra_verde",
                PlanetNamePt = "Terra Nova",
                LayoutKind = SquadTheaterLayoutKind.FendaDeAurora,
                Biome = PlanetBiome.Temperate,
                DangerLevel = 1,
                Rarity = PlanetRarity.Common,
                HazardKind = SquadBiomeHazardKind.None,
                HazardIntervalSeconds = 0f,
                HazardRadius = 0f,
                HazardDamage = 0,
                Palette = GetPaletteForLayout(SquadTheaterLayoutKind.FendaDeAurora),
                CreepPool = new[] { "creep_sapo", "creep_trilobita", "creep_guaxinim", "creep_khardun_besouro", "creep_cao" },
                BossCreepId = "creep_dragao",
                StartMinerals = 650,
                StartMetals = 320,
                StartOrganic = 120,
                ArchonAiMultiplier = 1.00f,
                DefendingGeneralIds = new[] { "gen_archon_vorath" },
                RelayNamesPt = new[] { "Relé da Aurora", "Relé do Mirante" },
                DescriptionPt = "Planalto cristalino de Terra Nova com três rotas abertas e dois Relés Táticos nos flancos.",
                DescriptionEn = "Crystalline plateau of Terra Nova with three open lanes and two flanking Tactical Relays."
            });

            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_oceania",
                PlanetNamePt = "Oceania Prime",
                LayoutKind = SquadTheaterLayoutKind.ArquipelagoAbissal,
                Biome = PlanetBiome.Oceanic,
                DangerLevel = 1,
                Rarity = PlanetRarity.Common,
                HazardKind = SquadBiomeHazardKind.IonicTide,
                HazardIntervalSeconds = 24f,
                HazardRadius = 8.5f,
                HazardDamage = 60,
                Palette = GetPaletteForLayout(SquadTheaterLayoutKind.ArquipelagoAbissal),
                CreepPool = new[] { "creep_sapo", "creep_nevoa_boia", "creep_nevoa_sifao", "creep_farol", "creep_wyvern" },
                BossCreepId = "creep_wyvern",
                StartMinerals = 680,
                StartMetals = 330,
                StartOrganic = 120,
                ArchonAiMultiplier = 1.05f,
                DefendingGeneralIds = new[] { "gen_archon_nyxara" },
                RelayNamesPt = new[] { "Relé da Maré Norte", "Relé do Recife Sul" },
                DescriptionPt = "Arquipélago abissal interligado por pontes estreitas. Cuidado com as Marés Iônicas periódicas.",
                DescriptionEn = "Abyssal archipelago linked by narrow causeways. Watch out for periodic Ionic Tides."
            });

            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_ferrum",
                PlanetNamePt = "Ferrum-IX",
                LayoutKind = SquadTheaterLayoutKind.CaldeiraVulcanica,
                Biome = PlanetBiome.Volcanic,
                DangerLevel = 2,
                Rarity = PlanetRarity.Rare,
                HazardKind = SquadBiomeHazardKind.MagmaPulse,
                HazardIntervalSeconds = 22f,
                HazardRadius = 8.5f,
                HazardDamage = 80,
                Palette = new SquadTheaterPalette
                {
                    Ground = new SquadRgbFloat(0.24f, 0.16f, 0.15f),
                    GroundAlt = new SquadRgbFloat(0.39f, 0.21f, 0.14f),
                    Fog = new SquadRgbFloat(0.26f, 0.13f, 0.10f),
                    Light = new SquadRgbFloat(1.00f, 0.78f, 0.56f),
                    Rock = new SquadRgbFloat(0.23f, 0.19f, 0.18f),
                    Crystal = new SquadRgbFloat(0.98f, 0.48f, 0.20f)
                },
                CreepPool = new[] { "creep_ferrum_sapo", "creep_ferrum_coruja", "creep_ferrum_tardigrado", "creep_ferrum_espreitador", "creep_goblin" },
                BossCreepId = "creep_escorp_carm",
                StartMinerals = 680,
                StartMetals = 380,
                StartOrganic = 120,
                ArchonAiMultiplier = 1.12f,
                DefendingGeneralIds = new[] { "gen_archon_kralox" },
                RelayNamesPt = new[] { "Relé da Forja Oeste", "Relé da Fenda Leste" },
                DescriptionPt = "Caldeira metalúrgica rica em veios de ferro. Pulsos de Magma irrompem no campo.",
                DescriptionEn = "Metallurgical caldera rich in metal veins. Magma Pulses erupt across the battlefield."
            });

            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_cristal",
                PlanetNamePt = "Aetherion",
                LayoutKind = SquadTheaterLayoutKind.LabirintoPrismas,
                Biome = PlanetBiome.Crystalline,
                DangerLevel = 2,
                Rarity = PlanetRarity.Rare,
                HazardKind = SquadBiomeHazardKind.AetherFissure,
                HazardIntervalSeconds = 22f,
                HazardRadius = 8.5f,
                HazardDamage = 85,
                Palette = GetPaletteForLayout(SquadTheaterLayoutKind.LabirintoPrismas),
                CreepPool = new[] { "creep_trilobita", "creep_calice", "creep_nozero_anemona", "creep_nozero_sentinela", "creep_nozero_orbe" },
                BossCreepId = "creep_nozero_rei_coruja",
                StartMinerals = 700,
                StartMetals = 340,
                StartOrganic = 130,
                ArchonAiMultiplier = 1.15f,
                DefendingGeneralIds = new[] { "gen_archon_zephyra" },
                RelayNamesPt = new[] { "Relé do Prisma Azul", "Relé do Prisma Violeta" },
                DescriptionPt = "Corredores geométricos de cristal puro rasgados por Fissuras de Éter instáveis.",
                DescriptionEn = "Geometric corridors of pure crystal torn by unstable Aether Fissures."
            });

            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_vulcan",
                PlanetNamePt = "Pyros IV",
                LayoutKind = SquadTheaterLayoutKind.CaldeiraVulcanica,
                Biome = PlanetBiome.Volcanic,
                DangerLevel = 3,
                Rarity = PlanetRarity.Rare,
                HazardKind = SquadBiomeHazardKind.MagmaPulse,
                HazardIntervalSeconds = 19f,
                HazardRadius = 9.0f,
                HazardDamage = 95,
                Palette = GetPaletteForLayout(SquadTheaterLayoutKind.CaldeiraVulcanica),
                CreepPool = new[] { "creep_cao", "creep_ferrum_sapo", "creep_ferrum_leviata", "creep_khardun_juggernaut", "creep_escorp_carm" },
                BossCreepId = "creep_dragao",
                StartMinerals = 720,
                StartMetals = 400,
                StartOrganic = 130,
                ArchonAiMultiplier = 1.24f,
                DefendingGeneralIds = new[] { "gen_archon_kralox", "gen_archon_zephyra" },
                RelayNamesPt = new[] { "Relé da Cratera Norte", "Relé da Escória Sul" },
                DescriptionPt = "Cratera vulcânica ativa defendida por dois Generais Arcondes e erupções de magma frequentes.",
                DescriptionEn = "Active volcanic caldera defended by two Archon Generals and frequent magma eruptions."
            });

            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_duna",
                PlanetNamePt = "Kharak Duna / Miragem",
                LayoutKind = SquadTheaterLayoutKind.CanyonDunas,
                Biome = PlanetBiome.Arid,
                DangerLevel = 3,
                Rarity = PlanetRarity.Legendary,
                HazardKind = SquadBiomeHazardKind.MagmaPulse,
                HazardIntervalSeconds = 20f,
                HazardRadius = 9.2f,
                HazardDamage = 90,
                Palette = GetPaletteForLayout(SquadTheaterLayoutKind.CanyonDunas),
                CreepPool = new[] { "creep_miragem_peao", "creep_miragem_tripode", "creep_miragem_balanca", "creep_miragem_fole", "creep_goblin" },
                BossCreepId = "creep_devorador_fauces",
                StartMinerals = 740,
                StartMetals = 380,
                StartOrganic = 150,
                ArchonAiMultiplier = 1.28f,
                DefendingGeneralIds = new[] { "gen_archon_morthael", "gen_archon_vorath" },
                RelayNamesPt = new[] { "Relé do Oásis Alto", "Relé do Oásis Baixo" },
                DescriptionPt = "Cânions desérticos com rotas largas e pulsos de magma que castigam formações compactas.",
                DescriptionEn = "Desert canyons with wide lanes and magma pulses that punish tight formations."
            });

            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_vyr",
                PlanetNamePt = "Selva de Vyr",
                LayoutKind = SquadTheaterLayoutKind.FendaDeAurora,
                Biome = PlanetBiome.Temperate,
                DangerLevel = 3,
                Rarity = PlanetRarity.Rare,
                HazardKind = SquadBiomeHazardKind.SporeStorm,
                HazardIntervalSeconds = 20f,
                HazardRadius = 9.0f,
                HazardDamage = 88,
                Palette = new SquadTheaterPalette
                {
                    Ground = new SquadRgbFloat(0.14f, 0.30f, 0.17f),
                    GroundAlt = new SquadRgbFloat(0.22f, 0.38f, 0.19f),
                    Fog = new SquadRgbFloat(0.14f, 0.28f, 0.20f),
                    Light = new SquadRgbFloat(0.84f, 0.98f, 0.78f),
                    Rock = new SquadRgbFloat(0.25f, 0.29f, 0.22f),
                    Crystal = new SquadRgbFloat(0.46f, 0.96f, 0.50f)
                },
                CreepPool = new[] { "creep_vyr_favo", "creep_vyr_bexiga", "creep_vyr_sino", "creep_vael_arac_veneno", "creep_vyr_altar" },
                BossCreepId = "creep_hidra_orq",
                StartMinerals = 730,
                StartMetals = 360,
                StartOrganic = 180,
                ArchonAiMultiplier = 1.26f,
                DefendingGeneralIds = new[] { "gen_archon_morthael", "gen_archon_nyxara" },
                RelayNamesPt = new[] { "Relé do Dossel", "Relé da Raiz Viva" },
                DescriptionPt = "Selva bioluminescente hostil com Tempestades de Esporos e emboscadas duplas Arcondes.",
                DescriptionEn = "Hostile bioluminescent jungle with Spore Storms and twin Archon General ambushes."
            });

            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_fenda",
                PlanetNamePt = "Fenda dos Destroços",
                LayoutKind = SquadTheaterLayoutKind.LabirintoPrismas,
                Biome = PlanetBiome.Crystalline,
                DangerLevel = 4,
                Rarity = PlanetRarity.Legendary,
                HazardKind = SquadBiomeHazardKind.AetherFissure,
                HazardIntervalSeconds = 18f,
                HazardRadius = 9.5f,
                HazardDamage = 115,
                Palette = new SquadTheaterPalette
                {
                    Ground = new SquadRgbFloat(0.14f, 0.15f, 0.24f),
                    GroundAlt = new SquadRgbFloat(0.25f, 0.22f, 0.36f),
                    Fog = new SquadRgbFloat(0.12f, 0.12f, 0.24f),
                    Light = new SquadRgbFloat(0.76f, 0.88f, 1.00f),
                    Rock = new SquadRgbFloat(0.27f, 0.28f, 0.34f),
                    Crystal = new SquadRgbFloat(0.45f, 0.78f, 1.00f)
                },
                CreepPool = new[] { "creep_fenda_mola", "creep_fenda_quilha", "creep_fenda_vertebra", "creep_fenda_mandibula", "creep_farol" },
                BossCreepId = "creep_cosmo_leviata",
                StartMinerals = 780,
                StartMetals = 420,
                StartOrganic = 160,
                ArchonAiMultiplier = 1.38f,
                DefendingGeneralIds = new[] { "gen_archon_zephyra", "gen_archon_kralox" },
                RelayNamesPt = new[] { "Relé dos Destroços A", "Relé dos Destroços B" },
                DescriptionPt = "Labirinto orbital de destroços cristalinos sob rupturas severas de éter e dois Generais.",
                DescriptionEn = "Orbital labyrinth of crystalline wreckage under severe aether rifts and two Generals."
            });

            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_eclipse",
                PlanetNamePt = "Santuário do Eclipse",
                LayoutKind = SquadTheaterLayoutKind.CidadelaEclipse,
                Biome = PlanetBiome.Arid,
                DangerLevel = 4,
                Rarity = PlanetRarity.Legendary,
                // Santuário do Eclipse (Cidadela sob eclipse perpétuo): fissuras de éter/vazio refletem o rito astral da fortaleza, mantendo Arid != SporeStorm.
                HazardKind = SquadBiomeHazardKind.AetherFissure,
                HazardIntervalSeconds = 17f,
                HazardRadius = 9.8f,
                HazardDamage = 120,
                Palette = GetPaletteForLayout(SquadTheaterLayoutKind.CidadelaEclipse),
                CreepPool = new[] { "creep_eclipse_turibulo", "creep_eclipse_estalagmite", "creep_eclipse_coluna", "creep_khardun_cavaleiro", "creep_espreitador" },
                BossCreepId = "creep_cosmo_hierof",
                StartMinerals = 800,
                StartMetals = 440,
                StartOrganic = 170,
                ArchonAiMultiplier = 1.44f,
                DefendingGeneralIds = new[] { "gen_archon_nyxara", "gen_archon_vorath" },
                RelayNamesPt = new[] { "Relé da Penumbra", "Relé do Zênite" },
                DescriptionPt = "Fortaleza concêntrica sob eclipse perpétuo. Dominar os portões garante o Ataque Orbital.",
                DescriptionEn = "Concentric fortress under perpetual eclipse. Holding the gate relays fuels Orbital Strikes."
            });

            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = "planet_anu_core",
                PlanetNamePt = "Coração de ANU",
                LayoutKind = SquadTheaterLayoutKind.CidadelaEclipse,
                Biome = PlanetBiome.Crystalline,
                DangerLevel = 4,
                Rarity = PlanetRarity.Legendary,
                HazardKind = SquadBiomeHazardKind.AetherFissure,
                HazardIntervalSeconds = 16f,
                HazardRadius = 10.0f,
                HazardDamage = 130,
                Palette = new SquadTheaterPalette
                {
                    Ground = new SquadRgbFloat(0.16f, 0.14f, 0.24f),
                    GroundAlt = new SquadRgbFloat(0.30f, 0.24f, 0.36f),
                    Fog = new SquadRgbFloat(0.12f, 0.10f, 0.22f),
                    Light = new SquadRgbFloat(1.00f, 0.88f, 0.60f),
                    Rock = new SquadRgbFloat(0.24f, 0.22f, 0.30f),
                    Crystal = new SquadRgbFloat(1.00f, 0.82f, 0.34f)
                },
                CreepPool = new[] { "creep_sm_bird", "creep_sm_whale", "creep_khardun_cavaleiro", "creep_khardun_colosso", "creep_cosmo_hierof" },
                BossCreepId = "creep_cosmo_dragon",
                StartMinerals = 850,
                StartMetals = 480,
                StartOrganic = 190,
                ArchonAiMultiplier = 1.50f,
                DefendingGeneralIds = new[] { "gen_archon_malakor_avatar", "gen_archon_nyxara" },
                RelayNamesPt = new[] { "Relé Soberano Norte", "Relé Soberano Sul" },
                DescriptionPt = "O confronto final no Coração de ANU contra o Avatar de Malakor e Nyxara.",
                DescriptionEn = "The final clash in the Heart of ANU against the Avatar of Malakor and Nyxara."
            });
        }

        /// <summary>
        /// Registra <c>planet_secret_aether</c> apenas como metadados somente-leitura de preview/santuário
        /// (paleta, lore, relés e chefe de referência). Não torna o planeta conquistável:
        /// <see cref="IsConquerablePlanetId"/> e <see cref="SecretPlanetSceneSpec.SupportsPlanetaryConquestRts"/> permanecem <c>false</c>.
        /// </summary>
        private static void RegisterSecretTheater()
        {
            Register(new SquadPlanetTheaterSpec
            {
                PlanetId = SecretPlanetBiomeRegistry.SecretPlanetId,
                PlanetNamePt = "Santuário do Éter",
                LayoutKind = SquadTheaterLayoutKind.LabirintoPrismas,
                Biome = PlanetBiome.Crystalline,
                DangerLevel = 4,
                Rarity = PlanetRarity.Legendary,
                HazardKind = SquadBiomeHazardKind.AetherFissure,
                HazardIntervalSeconds = 16f,
                HazardRadius = 9.5f,
                HazardDamage = 125,
                Palette = new SquadTheaterPalette
                {
                    Ground = new SquadRgbFloat(0.12f, 0.20f, 0.30f),
                    GroundAlt = new SquadRgbFloat(0.20f, 0.34f, 0.44f),
                    Fog = new SquadRgbFloat(0.10f, 0.18f, 0.28f),
                    Light = new SquadRgbFloat(0.84f, 0.96f, 1.00f),
                    Rock = new SquadRgbFloat(0.22f, 0.28f, 0.38f),
                    Crystal = new SquadRgbFloat(0.68f, 0.98f, 0.92f)
                },
                CreepPool = new[] { "creep_nozero_orbe", "creep_sm_jelly", "creep_sm_bird", "creep_sm_sakura_drake", "creep_farol" },
                BossCreepId = "creep_cosmo_dragon",
                StartMinerals = 850,
                StartMetals = 480,
                StartOrganic = 190,
                ArchonAiMultiplier = 1.48f,
                DefendingGeneralIds = new[] { "gen_archon_malakor_avatar", "gen_archon_zephyra" },
                RelayNamesPt = new[] { "Relé Etéreo Leste", "Relé Etéreo Oeste" },
                DescriptionPt = "Santuário oculto além do Mapa Cósmico com prismas ancestrais e tempestades de éter (apenas preview/santuário; fora da Conquista RTS).",
                DescriptionEn = "Hidden sanctuary beyond the Cosmic Map with ancient prisms and aether storms (read-only preview/sanctuary; excluded from RTS Conquest).",
                SupportsRts = false
            });
        }

        private static SquadTheaterPalette Pal(
            float gr, float gg, float gb,
            float gar, float gag, float gab,
            float fr, float fg, float fb,
            float lr, float lg, float lb,
            float rr, float rg, float rb,
            float cr, float cg, float cb)
        {
            return new SquadTheaterPalette
            {
                Ground = new SquadRgbFloat(gr, gg, gb),
                GroundAlt = new SquadRgbFloat(gar, gag, gab),
                Fog = new SquadRgbFloat(fr, fg, fb),
                Light = new SquadRgbFloat(lr, lg, lb),
                Rock = new SquadRgbFloat(rr, rg, rb),
                Crystal = new SquadRgbFloat(cr, cg, cb)
            };
        }

        private static void RegisterCosmosExtraTheaters()
        {
            var extras = new (
                string Id, string Name, PlanetBiome Biome, int Danger, PlanetRarity Rarity,
                SquadTheaterLayoutKind Layout, SquadBiomeHazardKind Hazard,
                string[] Pool, string Boss, string[] Generals, string[] Relays,
                SquadTheaterPalette Palette, string DescPt, string DescEn,
                int StartMin, int StartMet, int StartOrg, float AiMult)[]
            {
                ("cosmos_planet_12", "Vespera Prime", PlanetBiome.Temperate, 1, PlanetRarity.Common,
                    SquadTheaterLayoutKind.FendaDeAurora, SquadBiomeHazardKind.None,
                    new[] { "creep_sapo", "creep_trilobita", "creep_khardun_sapo", "creep_guaxinim" },
                    "creep_vyr_altar", new[] { "gen_archon_vorath" },
                    new[] { "Relé do Prado Alba", "Relé da Torre Véspera" },
                    Pal(0.24f,0.38f,0.23f, 0.34f,0.46f,0.28f, 0.28f,0.40f,0.34f, 0.98f,0.94f,0.82f, 0.38f,0.39f,0.34f, 0.42f,0.92f,0.70f),
                    "Mundo crepuscular de prados férteis e ruínas antigas da União Terrana. Primeiro posto avançado fora da campanha principal.",
                    "Twilight frontier of fertile meadows and old Terran Union ruins. First outpost theater beyond the main campaign.",
                    650, 320, 140, 0.95f),

                ("cosmos_planet_13", "Kaelor Abissal", PlanetBiome.Oceanic, 3, PlanetRarity.Rare,
                    SquadTheaterLayoutKind.ArquipelagoAbissal, SquadBiomeHazardKind.IonicTide,
                    new[] { "creep_nevoa_boia", "creep_nevoa_sifao", "creep_nevoa_vela", "creep_nevoa_quilha" },
                    "creep_nevoa_quilha", new[] { "gen_archon_nyxara", "gen_archon_kralox" },
                    new[] { "Relé do Farol Kaelor", "Relé da Fossa Coral" },
                    Pal(0.08f,0.22f,0.32f, 0.14f,0.36f,0.45f, 0.06f,0.18f,0.30f, 0.72f,0.90f,1.00f, 0.18f,0.27f,0.34f, 0.18f,0.92f,0.88f),
                    "Arquipélago submerso cortado por correntes salinas e fossas bioluminescentes sob comando conjunto de Nyxara e Kralox.",
                    "Submerged archipelago swept by briny currents and bioluminescent trenches defended by Nyxara and Kralox.",
                    710, 350, 165, 1.24f),

                ("cosmos_planet_14", "Orbe de Obsidiana", PlanetBiome.Volcanic, 3, PlanetRarity.Rare,
                    SquadTheaterLayoutKind.CaldeiraVulcanica, SquadBiomeHazardKind.MagmaPulse,
                    new[] { "creep_cao", "creep_escorp_carm", "creep_devorador_fauces", "creep_khardun_juggernaut" },
                    "creep_ferrum_leviata", new[] { "gen_archon_kralox", "gen_archon_morthael" },
                    new[] { "Relé da Crosta Vítrea", "Relé do Cone Basalto" },
                    Pal(0.16f,0.12f,0.13f, 0.30f,0.14f,0.11f, 0.22f,0.09f,0.09f, 1.00f,0.68f,0.42f, 0.14f,0.12f,0.15f, 1.00f,0.34f,0.18f),
                    "Esfera secreta de vidro vulcânico negro onde caldeiras instáveis guardam ligas raras e um Leviatã de ferro fundido.",
                    "Secret sphere of black volcanic glass where unstable calderas shield rare alloys and a molten iron Leviathan.",
                    720, 410, 130, 1.26f),

                ("cosmos_planet_15", "Zefíria IV", PlanetBiome.Temperate, 2, PlanetRarity.Rare,
                    SquadTheaterLayoutKind.CanyonDunas, SquadBiomeHazardKind.SporeStorm,
                    new[] { "creep_vael_arac_osseo", "creep_khardun_golem", "creep_pangolim", "creep_goblin" },
                    "creep_vael_serpente", new[] { "gen_archon_zephyra" },
                    new[] { "Relé da Brisa Alta", "Relé do Vale Zéfiro" },
                    Pal(0.36f,0.40f,0.26f, 0.48f,0.44f,0.28f, 0.34f,0.41f,0.33f, 0.96f,0.95f,0.78f, 0.36f,0.33f,0.26f, 0.54f,0.94f,0.64f),
                    "Desfiladeiros varridos por ventos secos e nuvens de esporos nômades. Zephyra espreita os flancos elevados.",
                    "Windswept highland canyons drifting with nomadic spore clouds. Zephyra stalks the exposed ridges.",
                    680, 340, 155, 1.12f),

                ("cosmos_planet_16", "Cinturão de Ágata", PlanetBiome.Crystalline, 2, PlanetRarity.Common,
                    SquadTheaterLayoutKind.LabirintoPrismas, SquadBiomeHazardKind.AetherFissure,
                    new[] { "creep_fenda_mola", "creep_fenda_quilha", "creep_khardun_besouro", "creep_farol" },
                    "creep_wyvern", new[] { "gen_archon_vorath" },
                    new[] { "Relé do Veio Ágata", "Relé da Geoda Central" },
                    Pal(0.22f,0.18f,0.28f, 0.36f,0.26f,0.40f, 0.24f,0.17f,0.30f, 0.92f,0.84f,0.96f, 0.38f,0.30f,0.44f, 0.96f,0.62f,0.82f),
                    "Colônia mineradora em meio a geodas bandadas de ágata e fendas cristalinas patrulhadas pela vanguarda de Vorath.",
                    "Mining colony threaded through banded agate geodes and crystal rifts patrolled by Vorath's vanguard.",
                    690, 330, 125, 1.08f),

                ("cosmos_planet_17", "Nébula Draconis", PlanetBiome.Volcanic, 4, PlanetRarity.Legendary,
                    SquadTheaterLayoutKind.CidadelaEclipse, SquadBiomeHazardKind.MagmaPulse,
                    new[] { "creep_wyvern", "creep_dragao_3cab", "creep_sm_obsidian_drake", "creep_sm_sakura_drake" },
                    "creep_sm_obsidian_drake", new[] { "gen_archon_malakor_avatar", "gen_archon_kralox" },
                    new[] { "Relé das Cinzas Rubras", "Relé da Coroa Draconis" },
                    Pal(0.21f,0.11f,0.15f, 0.38f,0.16f,0.18f, 0.26f,0.10f,0.16f, 1.00f,0.74f,0.58f, 0.22f,0.14f,0.20f, 1.00f,0.42f,0.32f),
                    "Santuário vulcânico oculto onde dracos estelares aninham sob o olhar implacável do Avatar de Malakor e Kralox.",
                    "Hidden volcanic sanctuary where star-drakes roost beneath the relentless watch of Malakor's Avatar and Kralox.",
                    820, 460, 175, 1.46f),

                ("cosmos_planet_18", "Tálassa Gelada", PlanetBiome.Oceanic, 3, PlanetRarity.Rare,
                    SquadTheaterLayoutKind.ArquipelagoAbissal, SquadBiomeHazardKind.CryoStorm,
                    new[] { "creep_nevoa_boia", "creep_eclipse_estalagmite", "creep_nevoa_vela", "creep_nevoa_quilha" },
                    "creep_cosmo_leviata", new[] { "gen_archon_nyxara", "gen_archon_zephyra" },
                    new[] { "Relé do Glaciar Boreal", "Relé da Plataforma Tálassa" },
                    Pal(0.34f,0.56f,0.72f, 0.64f,0.82f,0.94f, 0.44f,0.66f,0.82f, 0.92f,0.98f,1.00f, 0.28f,0.40f,0.54f, 0.50f,0.96f,1.00f),
                    "Mares congelados e plataformas de gelo varridas por Tempestades Criogênicas que retardam tropas ao redor de um Leviatã Cósmico.",
                    "Frozen seas and ice shelves swept by Cryo Storms that chill and slow troops around a Cosmic Leviathan.",
                    715, 360, 160, 1.25f),

                ("cosmos_planet_19", "Forja de Éter", PlanetBiome.Volcanic, 3, PlanetRarity.Rare,
                    SquadTheaterLayoutKind.CaldeiraVulcanica, SquadBiomeHazardKind.MagmaPulse,
                    new[] { "creep_ferrum_tardigrado", "creep_khardun_juggernaut", "creep_nozero_sentinela", "creep_goblin" },
                    "creep_dragao_3cab", new[] { "gen_archon_kralox", "gen_archon_vorath" },
                    new[] { "Relé do Cadinho Sul", "Relé da Turbina Etérea" },
                    Pal(0.22f,0.16f,0.22f, 0.40f,0.22f,0.18f, 0.19f,0.13f,0.24f, 1.00f,0.80f,0.54f, 0.26f,0.22f,0.28f, 0.28f,0.88f,1.00f),
                    "Terraço secreto de fundição estelar onde Pulsos de Magma irrompem entre condutores de éter guardados por um Dragão Tricéfalo.",
                    "Secret star-smelting terrace where Magma Pulses erupt among aether conduits guarded by a three-headed dragon.",
                    735, 420, 135, 1.28f),

                ("cosmos_planet_20", "Santuário de Jade", PlanetBiome.Temperate, 2, PlanetRarity.Rare,
                    SquadTheaterLayoutKind.FendaDeAurora, SquadBiomeHazardKind.SporeStorm,
                    new[] { "creep_vyr_favo", "creep_vyr_bexiga", "creep_vael_arac_veneno", "creep_khardun_golem" },
                    "creep_hidra_orq", new[] { "gen_archon_morthael" },
                    new[] { "Relé do Lótus Esmeralda", "Relé do Bosque de Jade" },
                    Pal(0.12f,0.34f,0.22f, 0.20f,0.48f,0.30f, 0.12f,0.32f,0.24f, 0.88f,1.00f,0.84f, 0.22f,0.34f,0.26f, 0.34f,0.96f,0.62f),
                    "Bosque sagrado de folhagem esmeralda tomado por esporos curativos corrompidos pelos rituais de Morthael.",
                    "Sacred emerald grove choked with healing spores twisted by Morthael's entropic rites.",
                    685, 330, 185, 1.14f),

                ("cosmos_planet_21", "Escarpa Carmesim", PlanetBiome.Arid, 2, PlanetRarity.Common,
                    SquadTheaterLayoutKind.CanyonDunas, SquadBiomeHazardKind.MagmaPulse,
                    new[] { "creep_miragem_peao", "creep_miragem_tripode", "creep_ferrum_sapo", "creep_ferrum_espreitador" },
                    "creep_escorp_carm", new[] { "gen_archon_kralox" },
                    new[] { "Relé da Mesa Vermelha", "Relé do Passo Escarpa" },
                    Pal(0.54f,0.26f,0.18f, 0.44f,0.20f,0.14f, 0.48f,0.24f,0.17f, 1.00f,0.84f,0.64f, 0.39f,0.19f,0.15f, 1.00f,0.52f,0.24f),
                    "Planaltos de arenito ferruginoso cortados por ravinas quentes e ninhos do temido Escorpião Carmesim.",
                    "Iron-red sandstone plateaus sliced by scorching ravines and nests of the Crimson Scorpion.",
                    670, 365, 120, 1.10f),

                ("cosmos_planet_22", "Aurelia Nova", PlanetBiome.Crystalline, 3, PlanetRarity.Rare,
                    SquadTheaterLayoutKind.LabirintoPrismas, SquadBiomeHazardKind.AetherFissure,
                    new[] { "creep_nozero_anemona", "creep_nozero_sentinela", "creep_nozero_orbe", "creep_sm_bird" },
                    "creep_sm_sakura_drake", new[] { "gen_archon_zephyra", "gen_archon_morthael" },
                    new[] { "Relé do Coro Aurélio", "Relé da Agulha Solar" },
                    Pal(0.24f,0.22f,0.34f, 0.38f,0.30f,0.44f, 0.22f,0.19f,0.32f, 1.00f,0.92f,0.74f, 0.36f,0.32f,0.42f, 1.00f,0.78f,0.36f),
                    "Cidadela de quartzo dourado rasgada por Fissuras de Éter orbitais e sobrevoada pelo Draco de Pétalas Estelares.",
                    "Golden quartz citadel riven by orbital Aether Fissures and patrolled by the Starlight Petal Drake.",
                    725, 375, 145, 1.27f),

                ("cosmos_planet_23", "Bastião de Quartzo", PlanetBiome.Crystalline, 3, PlanetRarity.Rare,
                    SquadTheaterLayoutKind.LabirintoPrismas, SquadBiomeHazardKind.AetherFissure,
                    new[] { "creep_calice", "creep_nozero_anemona", "creep_pangolim", "creep_nozero_sentinela" },
                    "creep_nozero_rei_coruja", new[] { "gen_archon_zephyra", "gen_archon_vorath" },
                    new[] { "Relé da Muralha Quartzo", "Relé do Baluarte Opala" },
                    Pal(0.20f,0.23f,0.32f, 0.31f,0.35f,0.48f, 0.18f,0.21f,0.34f, 0.90f,0.94f,1.00f, 0.35f,0.38f,0.46f, 0.68f,0.92f,1.00f),
                    "Fortaleza prismática do Conclave onde pilares de opala amplificam descargas de éter sob guarda do Rei Coruja.",
                    "Prismatic Conclave fortress where opal pillars amplify aether discharges beneath the Owl King's gaze.",
                    730, 385, 140, 1.29f),

                ("cosmos_planet_24", "Horizonte Cinza", PlanetBiome.Arid, 4, PlanetRarity.Legendary,
                    SquadTheaterLayoutKind.CidadelaEclipse, SquadBiomeHazardKind.MagmaPulse,
                    new[] { "creep_eclipse_turibulo", "creep_eclipse_estalagmite", "creep_miragem_fole", "creep_khardun_cavaleiro" },
                    "creep_khardun_colosso", new[] { "gen_archon_morthael", "gen_archon_kralox" },
                    new[] { "Relé da Duna Cinza", "Relé do Monólito Oeste" },
                    Pal(0.26f,0.24f,0.24f, 0.36f,0.32f,0.30f, 0.24f,0.22f,0.24f, 0.92f,0.88f,0.80f, 0.32f,0.30f,0.32f, 0.88f,0.68f,0.42f),
                    "Deserto de cinzas estéreis varrido por pulsos telúricos onde Morthael e Kralox blindaram um Colosso Subterrâneo.",
                    "Ash-choked frontier desert shaken by seismic pulses where Morthael and Kralox entrench a Subterranean Colossus.",
                    810, 450, 175, 1.44f),

                ("cosmos_planet_25", "Trono das Estrelas", PlanetBiome.Crystalline, 4, PlanetRarity.Legendary,
                    SquadTheaterLayoutKind.CidadelaEclipse, SquadBiomeHazardKind.AetherFissure,
                    new[] { "creep_sm_bird", "creep_sm_jelly", "creep_sm_whale", "creep_cosmo_hierof" },
                    "creep_cosmo_hierof", new[] { "gen_archon_malakor_avatar", "gen_archon_zephyra" },
                    new[] { "Relé Zodiacal Leste", "Relé Zodiacal Oeste" },
                    Pal(0.14f,0.16f,0.28f, 0.24f,0.28f,0.44f, 0.10f,0.12f,0.24f, 0.94f,0.92f,1.00f, 0.22f,0.24f,0.38f, 0.56f,0.90f,1.00f),
                    "Cidadela celestial secreta suspensa entre constelações antigas. O Hierofante do Vazio protege o trono de Malakor.",
                    "Secret celestial citadel suspended among ancient constellations. The Void Hierophant shields Malakor's throne.",
                    850, 480, 190, 1.48f),

                ("cosmos_planet_jupiter", "Júpiter Titã", PlanetBiome.Oceanic, 4, PlanetRarity.Legendary,
                    SquadTheaterLayoutKind.CidadelaEclipse, SquadBiomeHazardKind.IonicTide,
                    new[] { "creep_nevoa_quilha", "creep_nevoa_vela", "creep_sm_whale", "creep_cosmo_leviata" },
                    "creep_sm_whale", new[] { "gen_archon_malakor_avatar", "gen_archon_nyxara" },
                    new[] { "Relé da Grande Tempestade", "Relé da Órbita Titã" },
                    Pal(0.28f,0.20f,0.16f, 0.42f,0.30f,0.22f, 0.22f,0.16f,0.15f, 1.00f,0.88f,0.72f, 0.34f,0.24f,0.20f, 0.52f,0.84f,1.00f),
                    "Plataformas de combate acima das faixas ciclônicas do gigante gasoso. Apenas frotas reforçadas rompem o bloqueio final.",
                    "Orbital battle platforms above the gas giant's cyclonic bands. Only hardened fleets break the final blockade.",
                    860, 490, 195, 1.52f),
            };

            for (int i = 0; i < extras.Length; i++)
            {
                var ex = extras[i];
                var spec = BuildFallbackSpec(ex.Id, ex.Name, ex.Biome, ex.Danger, ex.Rarity);
                spec.LayoutKind = ex.Layout;
                spec.HazardKind = ex.Hazard;
                spec.HazardIntervalSeconds = ex.Hazard == SquadBiomeHazardKind.None ? 0f : Math.Max(16f, 25f - ex.Danger * 2f);
                spec.Palette = ex.Palette;
                spec.CreepPool = ex.Pool;
                spec.BossCreepId = ex.Boss;
                spec.DefendingGeneralIds = ex.Generals;
                spec.RelayNamesPt = ex.Relays;
                spec.StartMinerals = ex.StartMin;
                spec.StartMetals = ex.StartMet;
                spec.StartOrganic = ex.StartOrg;
                spec.ArchonAiMultiplier = ex.AiMult;
                spec.DescriptionPt = ex.DescPt;
                spec.DescriptionEn = ex.DescEn;
                Register(spec);
            }
        }
    }
}
