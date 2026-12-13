using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Core.World
{
    public enum AureaNexoContractKind
    {
        TradeDelivery = 0,
        OrbitalExploration = 1,
        BountyHunt = 2,
        LyceumResearch = 3
    }

    [Serializable]
    public sealed class AureaNexoExchangeQuote
    {
        public string ItemId = "";
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public int BuyPriceSob;
        public int SellPriceSob;
        public float TrendPercent; // positivo = alta, negativo = baixa
        public string BestOriginPlanet = "";
    }

    [Serializable]
    public sealed class AureaNexoContractOffer
    {
        public string ContractId = "";
        public AureaNexoContractKind Kind;
        public FactionId IssuerFaction;
        public string TitlePt = "";
        public string TitleEn = "";
        public string DescriptionPt = "";
        public string DescriptionEn = "";
        public int RewardSob;
        public int RewardXp;
        public int MinLevel;
        public bool Accepted;
        public bool Completed;
    }

    [Serializable]
    public sealed class AureaNexoFactionBrief
    {
        public FactionId Faction;
        public string NamePt = "";
        public string NameEn = "";
        public string SeatDistrictPt = "";
        public string SpecialtyPt = "";
    }

    /// <summary>
    /// Regras puras C# (zero <c>UnityEngine</c>) da economia, contratos e diplomacia de <b>Áurea-Nexo</b>:
    /// - Cotações vivas da <b>Bolsa Prismática</b> em <b>SOB</b>;
    /// - Mural da <b>Câmara dos Contratos</b> com ordens renováveis;
    /// - Panorama diplomático das <b>5 Facções do Conclave</b>.
    /// </summary>
    public static class AureaNexoHubRules
    {
        public static List<AureaNexoExchangeQuote> BuildExchangeQuotes(StarGalaxySystem galaxy, int cosmicHourSeed)
        {
            var baseCommodities = new (string id, string pt, string en, int baseSob, string origin)[]
            {
                ("ore_crystal",      "Cristal de Aetherion",     "Aetherion Crystal",      180, "Aetherion"),
                ("ore_meteor",       "Minério Meteórico",        "Meteoric Ore",           260, "Pyros IV"),
                ("ore_iron",         "Liga de Ferro Orbital",    "Orbital Iron Alloy",      85, "Khar-Dûn"),
                ("drop_slime",       "Gel Bioluminescente",      "Bioluminescent Gel",      95, "Vael-Mora"),
                ("drop_void",        "Essência do Vazio",        "Void Essence",           420, "Kharak Duna"),
                ("crop_crystalberry","Fruta-Cristal Imperial",   "Imperial Crystalberry",  140, "Terra Nova"),
                ("item_warp_fuel",   "Combustível de Dobra",     "Warp Drive Fuel",        210, "Fenda dos Destroços"),
            };

            int planetCount = galaxy?.Planets != null ? galaxy.Planets.Count : 11;
            var result = new List<AureaNexoExchangeQuote>(baseCommodities.Length);
            for (int i = 0; i < baseCommodities.Length; i++)
            {
                var c = baseCommodities[i];
                // Oscilação determinística realista (-18% .. +28%) por hora cósmica
                float wave = (float)Math.Sin((cosmicHourSeed + i * 3 + planetCount) * 0.72);
                float trendPct = (float)Math.Round(wave * 22.0f + 4.0f, 1);
                float mult = 1f + trendPct / 100f;
                int buy = Math.Max(15, (int)Math.Round(c.baseSob * mult * 1.12f));
                int sell = Math.Max(10, (int)Math.Round(c.baseSob * mult * 0.92f));
                result.Add(new AureaNexoExchangeQuote
                {
                    ItemId = c.id,
                    DisplayNamePt = c.pt,
                    DisplayNameEn = c.en,
                    BuyPriceSob = buy,
                    SellPriceSob = sell,
                    TrendPercent = trendPct,
                    BestOriginPlanet = c.origin
                });
            }
            return result;
        }

        public static List<AureaNexoContractOffer> BuildDefaultContracts()
        {
            return new List<AureaNexoContractOffer>
            {
                new AureaNexoContractOffer
                {
                    ContractId = "ctr_aurea_crystal_supply",
                    Kind = AureaNexoContractKind.TradeDelivery,
                    IssuerFaction = FactionId.CrystalConclave,
                    TitlePt = "Suprimento dos Obeliscos Ciano",
                    TitleEn = "Cyan Obelisks Supply",
                    DescriptionPt = "Entregue fragmentos cristalinos nas Docas Imperiais para estabilizar os 8 anéis de energia.",
                    DescriptionEn = "Deliver crystal shards to the Imperial Docks to stabilize the 8 energy rings.",
                    RewardSob = 650,
                    RewardXp = 320,
                    MinLevel = 1
                },
                new AureaNexoContractOffer
                {
                    ContractId = "ctr_aurea_khardun_patrol",
                    Kind = AureaNexoContractKind.BountyHunt,
                    IssuerFaction = FactionId.TerranUnion,
                    TitlePt = "Escolta das Rotas de Khar-Dûn",
                    TitleEn = "Khar-Dûn Route Escort",
                    DescriptionPt = "Neutralize batedores hostis na cratera de Khar-Dûn e assegure os comboios mercantes.",
                    DescriptionEn = "Neutralize hostile scouts in the Khar-Dûn crater and secure merchant convoys.",
                    RewardSob = 920,
                    RewardXp = 480,
                    MinLevel = 3
                },
                new AureaNexoContractOffer
                {
                    ContractId = "ctr_aurea_lyceum_chart",
                    Kind = AureaNexoContractKind.LyceumResearch,
                    IssuerFaction = FactionId.AquaGuild,
                    TitlePt = "Mapeamento Estelar de Vael-Mora",
                    TitleEn = "Vael-Mora Stellar Survey",
                    DescriptionPt = "Registre dados bioluminescentes das cavernas de Vael-Mora para o Arquivo Vivo do Liceu.",
                    DescriptionEn = "Record bioluminescent cavern data from Vael-Mora for the Lyceum's Living Archive.",
                    RewardSob = 1450,
                    RewardXp = 780,
                    MinLevel = 10
                },
                new AureaNexoContractOffer
                {
                    ContractId = "ctr_aurea_outer_ring_survey",
                    Kind = AureaNexoContractKind.OrbitalExploration,
                    IssuerFaction = FactionId.NomadFreefolk,
                    TitlePt = "Reconhecimento dos Anéis Exteriores",
                    TitleEn = "Outer Rings Reconnaissance",
                    DescriptionPt = "Decole das Docas Imperiais, contorne os anéis gravitacionais e rastreie anomalias no setor.",
                    DescriptionEn = "Launch from the Imperial Docks, sweep the gravitational rings, and scan sector anomalies.",
                    RewardSob = 1100,
                    RewardXp = 550,
                    MinLevel = 5
                }
            };
        }

        public static List<AureaNexoFactionBrief> BuildConclaveFactionBriefs()
        {
            return new List<AureaNexoFactionBrief>
            {
                new AureaNexoFactionBrief { Faction = FactionId.CrystalConclave, NamePt = "Conclave de Cristal", NameEn = "Crystal Conclave", SeatDistrictPt = "Cidadela do Conclave (Norte)", SpecialtyPt = "Energia Astral & Defesa Orbital" },
                new AureaNexoFactionBrief { Faction = FactionId.TerranUnion,     NamePt = "União Terrana",       NameEn = "Terran Union",     SeatDistrictPt = "Átrio do Soberano (Centro)",   SpecialtyPt = "Frota de Escolta & Colonização" },
                new AureaNexoFactionBrief { Faction = FactionId.AquaGuild,       NamePt = "Guilda das Marés",    NameEn = "Aqua Guild",       SeatDistrictPt = "Liceu Astral (Oeste)",         SpecialtyPt = "Alquimia, Pesquisa & Navegação" },
                new AureaNexoFactionBrief { Faction = FactionId.PyroForge,       NamePt = "Forja Piro-Imperial", NameEn = "Pyro Forge",       SeatDistrictPt = "Docas Imperiais (Leste)",      SpecialtyPt = "Estaleiros, Motores & Metalurgia" },
                new AureaNexoFactionBrief { Faction = FactionId.NomadFreefolk,   NamePt = "Povo Livre Nômade",   NameEn = "Nomad Freefolk",   SeatDistrictPt = "Câmara dos Contratos (Sul)",   SpecialtyPt = "Rotas Comerciais & Contratos Livres" }
            };
        }
    }
}
