using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.World
{
    public enum AureaNexoContractKind
    {
        TradeDelivery = 0,
        OrbitalExploration = 1,
        BountyHunt = 2,
        LyceumResearch = 3
    }

    public enum AureaNexoBankResourceKind
    {
        Metals = 0,
        Minerals = 1,
        OrganicMatter = 2,
        CrystalDust = 3
    }

    public enum AureaNexoContractRequirementKind
    {
        MinLevel = 0,
        Item = 1,
        Resource = 2,
        PlanetKills = 3,
        PlanetVisit = 4
    }

    public enum AureaNexoContractValidationStatus
    {
        Ready = 0,
        ContractMissing = 1,
        AlreadyCompleted = 2,
        NotAccepted = 3,
        LevelTooLow = 4,
        MissingItems = 5,
        MissingKills = 6,
        MissingPlanetVisit = 7,
        MissingResources = 8
    }

    [Serializable]
    public sealed class AureaNexoContractItemRequirement
    {
        public string ItemId = "";
        public int RequiredCount = 1;
    }

    [Serializable]
    public sealed class AureaNexoContractKillRequirement
    {
        public string PlanetId = "";
        public string LabelPt = "";
        public string LabelEn = "";
        public int RequiredKills = 1;
    }

    [Serializable]
    public sealed class AureaNexoContractVisitRequirement
    {
        public string PlanetId = "";
        public string LabelPt = "";
        public string LabelEn = "";
    }

    [Serializable]
    public sealed class AureaNexoContractResourceRequirement
    {
        public AureaNexoBankResourceKind Resource;
        public int RequiredAmount = 1;
    }

    [Serializable]
    public sealed class AureaNexoContractMissingRequirement
    {
        public AureaNexoContractRequirementKind Kind;
        public string TargetId = "";
        public string LabelPt = "";
        public string LabelEn = "";
        public AureaNexoBankResourceKind Resource;
        public int Current;
        public int Required;
    }

    public sealed class AureaNexoContractProgressSnapshot
    {
        public int LeaderLevel = 1;
        public bool IsAccepted;
        public bool AlreadyCompleted;
        public Func<string, int> GetItemCount;
        public Func<AureaNexoBankResourceKind, int> GetResourceCount;
        public Func<string, int> GetKillCountForPlanet;
        public Func<string, bool> HasVisitedPlanet;
    }

    public sealed class AureaNexoContractValidationResult
    {
        public bool CanComplete;
        public AureaNexoContractValidationStatus Status = AureaNexoContractValidationStatus.Ready;
        public List<AureaNexoContractMissingRequirement> MissingRequirements = new List<AureaNexoContractMissingRequirement>();
    }

    /// <summary>
    /// Estado de espera e limite diario de renovacoes do mural da Camara dos Contratos.
    /// Pode ser salvo em sessao/JSON ou mantido em memoria caso o SaveRepository externo nao armazene o campo.
    /// </summary>
    [Serializable]
    public sealed class AureaNexoContractBoardRefreshState
    {
        public long ContractBoardRefreshCooldownUtcSeconds;
        public int RefreshesUsedToday;
        public int LastRefreshUtcDayKey;
    }

    [Serializable]
    public struct AureaNexoTradeQuoteResult
    {
        public int Quantity;
        public int UnitPriceSob;
        public int TotalSob;
        public bool Allowed;
        public string FailReasonKey;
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
        public List<int> PriceHistorySob = new List<int>();
        public int HistoryMinSob;
        public int HistoryMaxSob;
    }

    [Serializable]
    public sealed class AureaNexoBankExchangeRate
    {
        public AureaNexoBankResourceKind Resource;
        public string NamePt = "";
        public string NameEn = "";
        public int BundleAmount = 10;
        public int SellToBankSob;
        public int BuyFromBankSob;
    }

    [Serializable]
    public sealed class AureaNexoApothecaryOffer
    {
        public string ItemId = "";
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public string BenefitNotePt = "";
        public int PriceSob;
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
        public int RewardCrystalDust;
        public int MinLevel;
        public bool Accepted;
        public bool Completed;
        public List<AureaNexoContractItemRequirement> RequiredItems = new List<AureaNexoContractItemRequirement>();
        public List<AureaNexoContractResourceRequirement> RequiredResources = new List<AureaNexoContractResourceRequirement>();
        public List<AureaNexoContractKillRequirement> RequiredKills = new List<AureaNexoContractKillRequirement>();
        public List<AureaNexoContractVisitRequirement> RequiredVisits = new List<AureaNexoContractVisitRequirement>();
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
    /// Regras puras C# (zero <c>UnityEngine</c>) da economia, cambio quantico, botica cosmica,
    /// contratos com validacao real anti-exploit, cooldown/limite diario de renovacao,
    /// historico 24h da Bolsa Prismatica e diplomacia da Capital Estelar <b>Aurea-Nexo</b>.
    /// </summary>
    public static class AureaNexoHubRules
    {
        public const int ExchangeHistoryPointCount = 24;
        public const int ExchangeDefaultMaxBatchCap = 999;
        public static readonly int[] ExchangeBatchPresets = { 1, 5, 10 };

        public const long ContractBoardRefreshCooldownSeconds = 1800; // 30 minutos entre renovacoes
        public const int ContractBoardRefreshDailyCap = 3; // maximo 3 renovacoes por dia UTC

        /// <summary>Delega a tag curta localizada do minimapa para <see cref="AureaNexoLocalizationCatalog"/>.</summary>
        public static string GetShortStationTag(AureaNexoStationKind kind, GameLanguage language = GameLanguage.BR)
        {
            return AureaNexoLocalizationCatalog.GetShortStationTag(kind, language);
        }

        /// <summary>
        /// Converte um timestamp UTC em semente horaria rolante no ciclo anual (0..8759)
        /// para evitar ondas de preco identicas repetindo todos os dias.
        /// </summary>
        public static int ComputeRollingCosmicHourSeed(DateTime utcNow)
        {
            DateTime utc = utcNow.Kind == DateTimeKind.Local ? utcNow.ToUniversalTime() : utcNow;
            return (int)((utc.Ticks / TimeSpan.TicksPerHour) % 8760L);
        }

        public static List<AureaNexoExchangeQuote> BuildExchangeQuotes(StarGalaxySystem galaxy, int cosmicHourSeed)
        {
            var baseCommodities = new (string id, string pt, string en, int baseSob, string origin)[]
            {
                ("ore_crystal",       "Cristal Aether",           "Aether Crystal",         180, "Aetherion"),
                ("ore_meteor",        "Fragmento Meteórico",      "Meteoric Fragment",      260, "Pyros IV"),
                ("ore_iron",          "Minério de Ferro",         "Iron Ore",                85, "Khar-Dûn"),
                ("drop_slime",        "Gel Biológico",            "Biological Gel",          95, "Vael-Mora"),
                ("drop_void",         "Essência do Vazio",        "Essence of the Void",    420, "Kharak Duna"),
                ("crop_crystalberry", "Fruta-Cristal",            "Crystal Fruit",          140, "Terra Nova"),
                ("item_warp_fuel",    "Célula de Dobra",          "Warp Cell",              210, "Fenda dos Destroços"),
            };

            int planetCount = galaxy?.Planets != null ? galaxy.Planets.Count : 11;
            var result = new List<AureaNexoExchangeQuote>(baseCommodities.Length);
            for (int i = 0; i < baseCommodities.Length; i++)
            {
                var c = baseCommodities[i];
                float trendPct = ComputeCommodityTrendPercent(i, planetCount, cosmicHourSeed);
                float mult = 1f + trendPct / 100f;
                int buy = Math.Max(15, (int)Math.Round(c.baseSob * mult * 1.12f));
                int sell = Math.Max(10, (int)Math.Round(c.baseSob * mult * 0.92f));

                var history = BuildExchangePriceHistory(c.id, c.baseSob, i, planetCount, cosmicHourSeed, ExchangeHistoryPointCount);
                int minSob = int.MaxValue;
                int maxSob = int.MinValue;
                for (int h = 0; h < history.Count; h++)
                {
                    if (history[h] < minSob) minSob = history[h];
                    if (history[h] > maxSob) maxSob = history[h];
                }
                if (minSob == int.MaxValue) { minSob = sell; maxSob = buy; }

                result.Add(new AureaNexoExchangeQuote
                {
                    ItemId = c.id,
                    DisplayNamePt = c.pt,
                    DisplayNameEn = c.en,
                    BuyPriceSob = buy,
                    SellPriceSob = sell,
                    TrendPercent = trendPct,
                    BestOriginPlanet = c.origin,
                    PriceHistorySob = history,
                    HistoryMinSob = minSob,
                    HistoryMaxSob = maxSob
                });
            }
            return result;
        }

        private static float ComputeCommodityTrendPercent(int commodityIndex, int planetCount, int hourSeed)
        {
            double wave = Math.Sin((hourSeed + commodityIndex * 3 + planetCount) * 0.72);
            return (float)Math.Round(wave * 22.0 + 4.0, 1);
        }

        /// <summary>
        /// Gera serie historica deterministica de precos (24 pontos por padrao) para exibicao de sparkline.
        /// O ultimo ponto reflete o preco spot medio da hora atual.
        /// </summary>
        public static List<int> BuildExchangePriceHistory(
            string itemId,
            int baseSob,
            int commodityIndex,
            int planetCount,
            int currentCosmicHourSeed,
            int pointCount = ExchangeHistoryPointCount)
        {
            if (pointCount <= 0) pointCount = ExchangeHistoryPointCount;
            if (baseSob < 10) baseSob = 10;

            int idHash = 17;
            if (!string.IsNullOrEmpty(itemId))
            {
                for (int i = 0; i < itemId.Length; i++)
                    idHash = unchecked(idHash * 31 + itemId[i]);
            }

            var points = new List<int>(pointCount);
            for (int p = 0; p < pointCount; p++)
            {
                int offset = (pointCount - 1) - p; // mais antigo -> mais recente
                int hourSample = currentCosmicHourSeed - offset;
                float trendPct = ComputeCommodityTrendPercent(commodityIndex, planetCount, hourSample);
                // Micro-oscilacao deterministica para diferenciar curvas entre commodities
                double ripple = offset == 0
                    ? 0.0
                    : Math.Sin((hourSample * 1.37 + (idHash & 0x3FF) * 0.13) * 0.85) * 3.5;
                double mult = 1.0 + (trendPct + ripple) / 100.0;
                int spot = Math.Max(10, (int)Math.Round(baseSob * mult));
                points.Add(spot);
            }
            return points;
        }

        public static int CalculateMaxBuyQuantity(int availableSob, int unitBuyPriceSob, int hardCap = ExchangeDefaultMaxBatchCap)
        {
            if (availableSob <= 0 || unitBuyPriceSob <= 0 || hardCap <= 0) return 0;
            long raw = (long)availableSob / unitBuyPriceSob;
            if (raw > hardCap) return hardCap;
            return (int)raw;
        }

        public static int CalculateMaxSellQuantity(int ownedQuantity, int hardCap = ExchangeDefaultMaxBatchCap)
        {
            if (ownedQuantity <= 0 || hardCap <= 0) return 0;
            return ownedQuantity > hardCap ? hardCap : ownedQuantity;
        }

        public static AureaNexoTradeQuoteResult CalculateBatchBuy(AureaNexoExchangeQuote quote, int requestedQty, int availableSob)
        {
            if (quote == null || quote.BuyPriceSob <= 0 || requestedQty <= 0)
            {
                return new AureaNexoTradeQuoteResult
                {
                    Quantity = 0,
                    UnitPriceSob = quote != null ? Math.Max(0, quote.BuyPriceSob) : 0,
                    TotalSob = 0,
                    Allowed = false,
                    FailReasonKey = "qty_zero"
                };
            }

            long totalLong = (long)quote.BuyPriceSob * requestedQty;
            int total = totalLong > int.MaxValue ? int.MaxValue : (int)totalLong;
            bool allowed = totalLong <= availableSob && availableSob >= 0;
            return new AureaNexoTradeQuoteResult
            {
                Quantity = requestedQty,
                UnitPriceSob = quote.BuyPriceSob,
                TotalSob = total,
                Allowed = allowed,
                FailReasonKey = allowed ? "ok" : "insufficient_sob"
            };
        }

        public static AureaNexoTradeQuoteResult CalculateBatchSell(AureaNexoExchangeQuote quote, int requestedQty, int ownedQuantity)
        {
            if (quote == null || quote.SellPriceSob <= 0 || requestedQty <= 0)
            {
                return new AureaNexoTradeQuoteResult
                {
                    Quantity = 0,
                    UnitPriceSob = quote != null ? Math.Max(0, quote.SellPriceSob) : 0,
                    TotalSob = 0,
                    Allowed = false,
                    FailReasonKey = "qty_zero"
                };
            }

            long totalLong = (long)quote.SellPriceSob * requestedQty;
            int total = totalLong > int.MaxValue ? int.MaxValue : (int)totalLong;
            bool allowed = ownedQuantity >= requestedQty;
            return new AureaNexoTradeQuoteResult
            {
                Quantity = requestedQty,
                UnitPriceSob = quote.SellPriceSob,
                TotalSob = total,
                Allowed = allowed,
                FailReasonKey = allowed ? "ok" : "insufficient_stock"
            };
        }

        public static AureaNexoTradeQuoteResult CalculateMaxBatchBuy(
            AureaNexoExchangeQuote quote,
            int availableSob,
            int hardCap = ExchangeDefaultMaxBatchCap)
        {
            if (quote == null || quote.BuyPriceSob <= 0)
                return CalculateBatchBuy(quote, 0, availableSob);
            int maxQty = CalculateMaxBuyQuantity(availableSob, quote.BuyPriceSob, hardCap);
            if (maxQty <= 0)
            {
                return new AureaNexoTradeQuoteResult
                {
                    Quantity = 0,
                    UnitPriceSob = quote.BuyPriceSob,
                    TotalSob = 0,
                    Allowed = false,
                    FailReasonKey = "insufficient_sob"
                };
            }
            return CalculateBatchBuy(quote, maxQty, availableSob);
        }

        public static AureaNexoTradeQuoteResult CalculateMaxBatchSell(
            AureaNexoExchangeQuote quote,
            int ownedQuantity,
            int hardCap = ExchangeDefaultMaxBatchCap)
        {
            if (quote == null || quote.SellPriceSob <= 0)
                return CalculateBatchSell(quote, 0, ownedQuantity);
            int maxQty = CalculateMaxSellQuantity(ownedQuantity, hardCap);
            if (maxQty <= 0)
            {
                return new AureaNexoTradeQuoteResult
                {
                    Quantity = 0,
                    UnitPriceSob = quote.SellPriceSob,
                    TotalSob = 0,
                    Allowed = false,
                    FailReasonKey = "insufficient_stock"
                };
            }
            return CalculateBatchSell(quote, maxQty, ownedQuantity);
        }

        public static List<AureaNexoBankExchangeRate> BuildQuantumBankRates()
        {
            return new List<AureaNexoBankExchangeRate>
            {
                new AureaNexoBankExchangeRate
                {
                    Resource = AureaNexoBankResourceKind.Metals,
                    NamePt = "Metais Imperiais",
                    NameEn = "Imperial Metals",
                    BundleAmount = 10,
                    SellToBankSob = 90,
                    BuyFromBankSob = 125
                },
                new AureaNexoBankExchangeRate
                {
                    Resource = AureaNexoBankResourceKind.Minerals,
                    NamePt = "Minerais Estelares",
                    NameEn = "Stellar Minerals",
                    BundleAmount = 10,
                    SellToBankSob = 105,
                    BuyFromBankSob = 145
                },
                new AureaNexoBankExchangeRate
                {
                    Resource = AureaNexoBankResourceKind.OrganicMatter,
                    NamePt = "Matéria Orgânica",
                    NameEn = "Organic Matter",
                    BundleAmount = 10,
                    SellToBankSob = 80,
                    BuyFromBankSob = 115
                },
                new AureaNexoBankExchangeRate
                {
                    Resource = AureaNexoBankResourceKind.CrystalDust,
                    NamePt = "Pó de Estrela",
                    NameEn = "Star Dust",
                    BundleAmount = 10,
                    SellToBankSob = 180,
                    BuyFromBankSob = 240
                }
            };
        }

        public static List<AureaNexoApothecaryOffer> BuildCosmicApothecaryCatalog()
        {
            return new List<AureaNexoApothecaryOffer>
            {
                new AureaNexoApothecaryOffer { ItemId = "pot_heal_high",           DisplayNamePt = "Mega-Poção Bio-Celular",              DisplayNameEn = "Bio-Cellular Mega-Potion",             BenefitNotePt = "Recuperação intensa de HP em combate",                  PriceSob = 160 },
                new AureaNexoApothecaryOffer { ItemId = "pot_mana_rare",           DisplayNamePt = "Poção de Mana Estelar [Rara]",        DisplayNameEn = "Stellar Mana Potion [Rare]",           BenefitNotePt = "Restaura alta reserva de MP para habilidades",          PriceSob = 1200 },
                new AureaNexoApothecaryOffer { ItemId = "pot_panacea",             DisplayNamePt = "Panacéia Estelar",                    DisplayNameEn = "Stellar Panacea",                      BenefitNotePt = "Purifica efeitos negativos + imunidade",                PriceSob = 180 },
                new AureaNexoApothecaryOffer { ItemId = "pot_phoenix_serum",       DisplayNamePt = "Soro Fênix de ANU",                   DisplayNameEn = "Phoenix Serum of ANU",                 BenefitNotePt = "Revive aliado caído (50% HP) ou Backup Vital",          PriceSob = 320 },
                new AureaNexoApothecaryOffer { ItemId = "pot_crystal_luck",        DisplayNamePt = "Elixir Ressonância de Cristal",       DisplayNameEn = "Crystal Resonance Elixir",             BenefitNotePt = "+40% Pó de Estrela e +35% SOB por 15 min",              PriceSob = 310 },
                new AureaNexoApothecaryOffer { ItemId = "pot_xp_boost",            DisplayNamePt = "Tônico Neural de Sabedoria",          DisplayNameEn = "Neural Wisdom Tonic",                  BenefitNotePt = "+50% XP e +50% JP por 15 min",                          PriceSob = 290 },
                new AureaNexoApothecaryOffer { ItemId = "drink_void_lotus_elixir", DisplayNamePt = "Infusão de Lótus do Vazio [Especial]", DisplayNameEn = "Void Lotus Infusion [Special]",        BenefitNotePt = "Bebida rara de hidratação cósmica e foco arcano",       PriceSob = 390 },
                new AureaNexoApothecaryOffer { ItemId = "drink_anu_royal_mead",    DisplayNamePt = "Hidromel Real de ANU [Especial]",     DisplayNameEn = "ANU Royal Mead [Special]",             BenefitNotePt = "Bebida lendária imperial de energia e vigor",           PriceSob = 420 },
                new AureaNexoApothecaryOffer { ItemId = "pot_supreme_anu",         DisplayNamePt = "Elixir Supremo da Borboleta de ANU",  DisplayNameEn = "Supreme Elixir of the Butterfly of ANU", BenefitNotePt = "Bônus supremo multi-atributo + Aceleração + Regen",     PriceSob = 950 }
            };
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
                    DescriptionPt = "Entregue 3 Cristais Aether nas Docas Imperiais para estabilizar os 8 anéis de energia.",
                    DescriptionEn = "Deliver 3 Aether Crystals to the Imperial Docks to stabilize the 8 energy rings.",
                    RewardSob = 650,
                    RewardXp = 320,
                    RewardCrystalDust = 120,
                    MinLevel = 1,
                    RequiredItems = new List<AureaNexoContractItemRequirement>
                    {
                        new AureaNexoContractItemRequirement { ItemId = "ore_crystal", RequiredCount = 3 }
                    }
                },
                new AureaNexoContractOffer
                {
                    ContractId = "ctr_aurea_khardun_patrol",
                    Kind = AureaNexoContractKind.BountyHunt,
                    IssuerFaction = FactionId.TerranUnion,
                    TitlePt = "Escolta das Rotas de Khar-Dûn",
                    TitleEn = "Khar-Dûn Route Escort",
                    DescriptionPt = "Visite Khar-Dûn e neutralize 2 hostis para assegurar os comboios mercantes.",
                    DescriptionEn = "Visit Khar-Dûn and defeat 2 hostiles to secure the merchant convoys.",
                    RewardSob = 920,
                    RewardXp = 480,
                    RewardCrystalDust = 120,
                    MinLevel = 3,
                    RequiredVisits = new List<AureaNexoContractVisitRequirement>
                    {
                        new AureaNexoContractVisitRequirement { PlanetId = "planet_khardun", LabelPt = "Khar-Dûn", LabelEn = "Khar-Dûn" }
                    },
                    RequiredKills = new List<AureaNexoContractKillRequirement>
                    {
                        new AureaNexoContractKillRequirement { PlanetId = "planet_khardun", LabelPt = "Khar-Dûn", LabelEn = "Khar-Dûn", RequiredKills = 2 }
                    }
                },
                new AureaNexoContractOffer
                {
                    ContractId = "ctr_aurea_lyceum_chart",
                    Kind = AureaNexoContractKind.LyceumResearch,
                    IssuerFaction = FactionId.AquaGuild,
                    TitlePt = "Mapeamento Estelar de Vael-Mora",
                    TitleEn = "Vael-Mora Stellar Survey",
                    DescriptionPt = "Visite Vael-Mora e entregue 2 Géis Biológicos ao Arquivo Vivo do Liceu.",
                    DescriptionEn = "Visit Vael-Mora and deliver 2 Biological Gels to the Lyceum Living Archive.",
                    RewardSob = 1450,
                    RewardXp = 780,
                    RewardCrystalDust = 120,
                    MinLevel = 12,
                    RequiredVisits = new List<AureaNexoContractVisitRequirement>
                    {
                        new AureaNexoContractVisitRequirement { PlanetId = "planet_oceania", LabelPt = "Vael-Mora", LabelEn = "Vael-Mora" }
                    },
                    RequiredItems = new List<AureaNexoContractItemRequirement>
                    {
                        new AureaNexoContractItemRequirement { ItemId = "drop_slime", RequiredCount = 2 }
                    }
                },
                new AureaNexoContractOffer
                {
                    ContractId = "ctr_aurea_outer_ring_survey",
                    Kind = AureaNexoContractKind.OrbitalExploration,
                    IssuerFaction = FactionId.NomadFreefolk,
                    TitlePt = "Reconhecimento dos Anéis Exteriores",
                    TitleEn = "Outer Rings Reconnaissance",
                    DescriptionPt = "Visite Terra Nova e entregue 1 Célula de Dobra para rastrear anomalias orbitais.",
                    DescriptionEn = "Visit Terra Nova and deliver 1 Warp Cell to track orbital anomalies.",
                    RewardSob = 1100,
                    RewardXp = 550,
                    RewardCrystalDust = 120,
                    MinLevel = 5,
                    RequiredVisits = new List<AureaNexoContractVisitRequirement>
                    {
                        new AureaNexoContractVisitRequirement { PlanetId = "planet_terra_verde", LabelPt = "Terra Nova", LabelEn = "Terra Nova" }
                    },
                    RequiredItems = new List<AureaNexoContractItemRequirement>
                    {
                        new AureaNexoContractItemRequirement { ItemId = "item_warp_fuel", RequiredCount = 1 }
                    }
                },
                new AureaNexoContractOffer
                {
                    ContractId = "ctr_aurea_aether_conduits",
                    Kind = AureaNexoContractKind.TradeDelivery,
                    IssuerFaction = FactionId.PyroForge,
                    TitlePt = "Calibração da Forja Hidrelétrica Aether",
                    TitleEn = "Hydro-Aether Forge Calibration",
                    DescriptionPt = "Entregue 3 Minérios de Ferro e 10 Metais Imperiais para calibrar os dutos da Forja.",
                    DescriptionEn = "Deliver 3 Iron Ore and 10 Imperial Metals to calibrate the Forge conduits.",
                    RewardSob = 840,
                    RewardXp = 410,
                    RewardCrystalDust = 120,
                    MinLevel = 2,
                    RequiredItems = new List<AureaNexoContractItemRequirement>
                    {
                        new AureaNexoContractItemRequirement { ItemId = "ore_iron", RequiredCount = 3 }
                    },
                    RequiredResources = new List<AureaNexoContractResourceRequirement>
                    {
                        new AureaNexoContractResourceRequirement { Resource = AureaNexoBankResourceKind.Metals, RequiredAmount = 10 }
                    }
                },
                new AureaNexoContractOffer
                {
                    ContractId = "ctr_aurea_quantum_audit",
                    Kind = AureaNexoContractKind.LyceumResearch,
                    IssuerFaction = FactionId.CrystalConclave,
                    TitlePt = "Auditoria do Cofre Quântico Imperial",
                    TitleEn = "Imperial Quantum Vault Audit",
                    DescriptionPt = "Apresente 10 Pó de Estrela e 1 Cristal Aether para auditar o lastro do Banco Quântico.",
                    DescriptionEn = "Provide 10 Star Dust and 1 Aether Crystal to audit the Quantum Bank reserve.",
                    RewardSob = 1280,
                    RewardXp = 620,
                    RewardCrystalDust = 120,
                    MinLevel = 4,
                    RequiredResources = new List<AureaNexoContractResourceRequirement>
                    {
                        new AureaNexoContractResourceRequirement { Resource = AureaNexoBankResourceKind.CrystalDust, RequiredAmount = 10 }
                    },
                    RequiredItems = new List<AureaNexoContractItemRequirement>
                    {
                        new AureaNexoContractItemRequirement { ItemId = "ore_crystal", RequiredCount = 1 }
                    }
                }
            };
        }

        /// <summary>Soma todos os abates registrados no Bestiario pertencentes ao planeta informado.</summary>
        public static int CountBestiaryKillsForPlanet(BestiaryDiscoveryState bestiary, string planetId)
        {
            if (bestiary == null || string.IsNullOrWhiteSpace(planetId)) return 0;
            var species = MonsterBestiaryCodex.GetMonstersForPlanet(planetId);
            if (species == null || species.Count == 0) return 0;
            int total = 0;
            for (int i = 0; i < species.Count; i++)
            {
                if (species[i] == null) continue;
                total += bestiary.GetKillCount(species[i].SpeciesId);
            }
            return total;
        }

        /// <summary>
        /// Valida todos os requisitos reais de um contrato antes da entrega (bloqueia entrega instantanea gratuita).
        /// Retorna a lista completa de pendencias para exibicao clara na UI.
        /// </summary>
        public static AureaNexoContractValidationResult EvaluateContractCompletion(
            AureaNexoContractOffer offer,
            AureaNexoContractProgressSnapshot snapshot)
        {
            var result = new AureaNexoContractValidationResult();
            if (offer == null)
            {
                result.CanComplete = false;
                result.Status = AureaNexoContractValidationStatus.ContractMissing;
                return result;
            }

            bool completed = offer.Completed || (snapshot != null && snapshot.AlreadyCompleted);
            if (completed)
            {
                result.CanComplete = false;
                result.Status = AureaNexoContractValidationStatus.AlreadyCompleted;
                return result;
            }

            bool accepted = offer.Accepted || (snapshot != null && snapshot.IsAccepted);
            if (!accepted)
            {
                result.CanComplete = false;
                result.Status = AureaNexoContractValidationStatus.NotAccepted;
                return result;
            }

            int level = snapshot != null ? snapshot.LeaderLevel : 1;
            var firstStatus = AureaNexoContractValidationStatus.Ready;

            if (level < offer.MinLevel)
            {
                if (firstStatus == AureaNexoContractValidationStatus.Ready)
                    firstStatus = AureaNexoContractValidationStatus.LevelTooLow;
                result.MissingRequirements.Add(new AureaNexoContractMissingRequirement
                {
                    Kind = AureaNexoContractRequirementKind.MinLevel,
                    TargetId = "level",
                    LabelPt = "Nível",
                    LabelEn = "Level",
                    Current = level,
                    Required = offer.MinLevel
                });
            }

            if (offer.RequiredItems != null)
            {
                for (int i = 0; i < offer.RequiredItems.Count; i++)
                {
                    var req = offer.RequiredItems[i];
                    if (req == null || string.IsNullOrWhiteSpace(req.ItemId) || req.RequiredCount <= 0) continue;
                    int owned = snapshot?.GetItemCount != null ? Math.Max(0, snapshot.GetItemCount(req.ItemId)) : 0;
                    if (owned < req.RequiredCount)
                    {
                        if (firstStatus == AureaNexoContractValidationStatus.Ready)
                            firstStatus = AureaNexoContractValidationStatus.MissingItems;
                        result.MissingRequirements.Add(new AureaNexoContractMissingRequirement
                        {
                            Kind = AureaNexoContractRequirementKind.Item,
                            TargetId = req.ItemId,
                            LabelPt = req.ItemId,
                            LabelEn = req.ItemId,
                            Current = owned,
                            Required = req.RequiredCount
                        });
                    }
                }
            }

            if (offer.RequiredResources != null)
            {
                for (int i = 0; i < offer.RequiredResources.Count; i++)
                {
                    var req = offer.RequiredResources[i];
                    if (req == null || req.RequiredAmount <= 0) continue;
                    int owned = snapshot?.GetResourceCount != null ? Math.Max(0, snapshot.GetResourceCount(req.Resource)) : 0;
                    if (owned < req.RequiredAmount)
                    {
                        if (firstStatus == AureaNexoContractValidationStatus.Ready)
                            firstStatus = AureaNexoContractValidationStatus.MissingResources;
                        result.MissingRequirements.Add(new AureaNexoContractMissingRequirement
                        {
                            Kind = AureaNexoContractRequirementKind.Resource,
                            TargetId = req.Resource.ToString(),
                            Resource = req.Resource,
                            LabelPt = req.Resource.ToString(),
                            LabelEn = req.Resource.ToString(),
                            Current = owned,
                            Required = req.RequiredAmount
                        });
                    }
                }
            }

            if (offer.RequiredVisits != null)
            {
                for (int i = 0; i < offer.RequiredVisits.Count; i++)
                {
                    var req = offer.RequiredVisits[i];
                    if (req == null || string.IsNullOrWhiteSpace(req.PlanetId)) continue;
                    bool visited = snapshot?.HasVisitedPlanet != null && snapshot.HasVisitedPlanet(req.PlanetId);
                    if (!visited)
                    {
                        if (firstStatus == AureaNexoContractValidationStatus.Ready)
                            firstStatus = AureaNexoContractValidationStatus.MissingPlanetVisit;
                        result.MissingRequirements.Add(new AureaNexoContractMissingRequirement
                        {
                            Kind = AureaNexoContractRequirementKind.PlanetVisit,
                            TargetId = req.PlanetId,
                            LabelPt = string.IsNullOrEmpty(req.LabelPt) ? req.PlanetId : req.LabelPt,
                            LabelEn = string.IsNullOrEmpty(req.LabelEn) ? req.PlanetId : req.LabelEn,
                            Current = 0,
                            Required = 1
                        });
                    }
                }
            }

            if (offer.RequiredKills != null)
            {
                for (int i = 0; i < offer.RequiredKills.Count; i++)
                {
                    var req = offer.RequiredKills[i];
                    if (req == null || string.IsNullOrWhiteSpace(req.PlanetId) || req.RequiredKills <= 0) continue;
                    int kills = snapshot?.GetKillCountForPlanet != null ? Math.Max(0, snapshot.GetKillCountForPlanet(req.PlanetId)) : 0;
                    if (kills < req.RequiredKills)
                    {
                        if (firstStatus == AureaNexoContractValidationStatus.Ready)
                            firstStatus = AureaNexoContractValidationStatus.MissingKills;
                        result.MissingRequirements.Add(new AureaNexoContractMissingRequirement
                        {
                            Kind = AureaNexoContractRequirementKind.PlanetKills,
                            TargetId = req.PlanetId,
                            LabelPt = string.IsNullOrEmpty(req.LabelPt) ? req.PlanetId : req.LabelPt,
                            LabelEn = string.IsNullOrEmpty(req.LabelEn) ? req.PlanetId : req.LabelEn,
                            Current = kills,
                            Required = req.RequiredKills
                        });
                    }
                }
            }

            result.Status = firstStatus;
            result.CanComplete = firstStatus == AureaNexoContractValidationStatus.Ready;
            return result;
        }

        /// <summary>
        /// Deduz os itens e recursos exigidos na entrega do contrato (deve ser chamado apenas apos
        /// <see cref="EvaluateContractCompletion"/> retornar <c>CanComplete = true</c>).
        /// </summary>
        public static void ConsumeContractTurnInCosts(
            AureaNexoContractOffer offer,
            Action<string, int> removeItem,
            Func<AureaNexoBankResourceKind, int, bool> tryAdjustResource)
        {
            if (offer == null) return;
            if (removeItem != null && offer.RequiredItems != null)
            {
                for (int i = 0; i < offer.RequiredItems.Count; i++)
                {
                    var req = offer.RequiredItems[i];
                    if (req != null && !string.IsNullOrWhiteSpace(req.ItemId) && req.RequiredCount > 0)
                        removeItem(req.ItemId, req.RequiredCount);
                }
            }
            if (tryAdjustResource != null && offer.RequiredResources != null)
            {
                for (int i = 0; i < offer.RequiredResources.Count; i++)
                {
                    var req = offer.RequiredResources[i];
                    if (req != null && req.RequiredAmount > 0)
                        tryAdjustResource(req.Resource, -req.RequiredAmount);
                }
            }
        }

        public static int GetUtcDayKey(long utcSeconds)
        {
            if (utcSeconds < 0) utcSeconds = 0;
            var dt = DateTimeOffset.FromUnixTimeSeconds(utcSeconds).UtcDateTime;
            return dt.Year * 10000 + dt.Month * 100 + dt.Day;
        }

        /// <summary>
        /// Verifica se o mural pode ser renovado sem violar o cooldown de 30 min nem o limite diario (3/dia UTC).
        /// </summary>
        public static bool CanRefreshContractBoard(
            AureaNexoContractBoardRefreshState state,
            long nowUtcSeconds,
            out long remainingCooldownSeconds,
            out bool dailyCapReached)
        {
            remainingCooldownSeconds = 0;
            dailyCapReached = false;
            if (state == null) return true;

            int todayKey = GetUtcDayKey(nowUtcSeconds);
            int usedToday = state.LastRefreshUtcDayKey == todayKey ? Math.Max(0, state.RefreshesUsedToday) : 0;
            if (usedToday >= ContractBoardRefreshDailyCap)
            {
                dailyCapReached = true;
                long secondsLeftInDay = 86400L - (nowUtcSeconds % 86400L);
                if (secondsLeftInDay < 0) secondsLeftInDay = 0;
                remainingCooldownSeconds = secondsLeftInDay;
                return false;
            }

            if (state.ContractBoardRefreshCooldownUtcSeconds > nowUtcSeconds)
            {
                remainingCooldownSeconds = state.ContractBoardRefreshCooldownUtcSeconds - nowUtcSeconds;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Tenta consumir uma renovacao do mural. Atualiza cooldown e contador diario atomicamente apenas em caso de sucesso.
        /// </summary>
        public static bool TryConsumeContractBoardRefresh(
            AureaNexoContractBoardRefreshState state,
            long nowUtcSeconds,
            out long remainingCooldownSeconds,
            out bool dailyCapReached)
        {
            if (state == null)
            {
                remainingCooldownSeconds = 0;
                dailyCapReached = false;
                return false;
            }

            if (!CanRefreshContractBoard(state, nowUtcSeconds, out remainingCooldownSeconds, out dailyCapReached))
                return false;

            int todayKey = GetUtcDayKey(nowUtcSeconds);
            if (state.LastRefreshUtcDayKey != todayKey)
            {
                state.LastRefreshUtcDayKey = todayKey;
                state.RefreshesUsedToday = 0;
            }

            state.RefreshesUsedToday++;
            state.ContractBoardRefreshCooldownUtcSeconds = nowUtcSeconds + ContractBoardRefreshCooldownSeconds;
            remainingCooldownSeconds = ContractBoardRefreshCooldownSeconds;
            dailyCapReached = state.RefreshesUsedToday >= ContractBoardRefreshDailyCap;
            return true;
        }

        public static List<AureaNexoFactionBrief> BuildConclaveFactionBriefs()
        {
            return new List<AureaNexoFactionBrief>
            {
                new AureaNexoFactionBrief { Faction = FactionId.CrystalConclave, NamePt = "Conclave de Cristal", NameEn = "Crystal Conclave", SeatDistrictPt = "Cidadela do Conclave (Norte) & Banco Quântico (NE)", SpecialtyPt = "Energia Astral, Lastro Quântico & Defesa Orbital" },
                new AureaNexoFactionBrief { Faction = FactionId.TerranUnion,     NamePt = "União Terrana",       NameEn = "Terran Union",     SeatDistrictPt = "Átrio do Soberano (Centro) & Taverna Imperial (SW)", SpecialtyPt = "Frota de Escolta, Clãs & Colonização" },
                new AureaNexoFactionBrief { Faction = FactionId.AquaGuild,       NamePt = "Guilda das Marés",    NameEn = "Aqua Guild",       SeatDistrictPt = "Liceu Astral (Oeste) & Botica Cósmica (NW)",         SpecialtyPt = "Alquimia, Relíquias, Pesquisa & Navegação" },
                new AureaNexoFactionBrief { Faction = FactionId.PyroForge,       NamePt = "Forja Piro-Imperial", NameEn = "Pyro Forge",       SeatDistrictPt = "Docas Imperiais (Leste) & Forja Aether (SE)",        SpecialtyPt = "Estaleiros, Forja, Gemas & Metalurgia" },
                new AureaNexoFactionBrief { Faction = FactionId.NomadFreefolk,   NamePt = "Povo Livre Nômade",   NameEn = "Nomad Freefolk",   SeatDistrictPt = "Câmara dos Contratos (Sul) & Anel Circular",         SpecialtyPt = "Rotas Comerciais, Bolsa Prismática & Contratos" }
            };
        }
    }
}
