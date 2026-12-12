using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Online
{
    /// <summary>
    /// Tipos oficiais de contribuição bélica/logística no Conflito de Facções e Guerras de Clã.
    /// </summary>
    public enum FactionContributionActionType
    {
        Skirmish = 0,
        BossKill = 1,
        FleetClear = 2,
        PvpWin = 3,
        Raid = 4,
        SupplyDrop = 5
    }

    /// <summary>
    /// Estado do ciclo de vida de uma Guerra entre Clãs.
    /// </summary>
    public enum ClanWarStatus
    {
        Pending = 0,
        Active = 1,
        Finished = 2,
        Declined = 3,
        Expired = 4
    }

    public readonly struct GalacticFactionDefinition
    {
        public readonly string FactionId;
        public readonly string ShortTag;
        public readonly string NamePt;
        public readonly string NameEn;
        public readonly string AccentHex;
        public readonly string MottoPt;
        public readonly string MottoEn;
        public readonly string PerkBadge;
        public readonly string PerkDescPt;
        public readonly string PerkDescEn;

        public GalacticFactionDefinition(
            string factionId,
            string shortTag,
            string namePt,
            string nameEn,
            string accentHex,
            string mottoPt,
            string mottoEn,
            string perkBadge,
            string perkDescPt,
            string perkDescEn)
        {
            FactionId = factionId;
            ShortTag = shortTag;
            NamePt = namePt;
            NameEn = nameEn;
            AccentHex = accentHex;
            MottoPt = mottoPt;
            MottoEn = mottoEn;
            PerkBadge = perkBadge;
            PerkDescPt = perkDescPt;
            PerkDescEn = perkDescEn;
        }
    }

    public readonly struct FactionWarRankDefinition
    {
        public readonly string RankId;
        public readonly string LabelPt;
        public readonly string LabelEn;
        public readonly int MinMerit;

        public FactionWarRankDefinition(string rankId, string labelPt, string labelEn, int minMerit)
        {
            RankId = rankId;
            LabelPt = labelPt;
            LabelEn = labelEn;
            MinMerit = minMerit;
        }
    }

    [Serializable]
    public sealed class FactionSeasonInfo
    {
        public string SeasonId = "season_1_aether_war";
        public int SeasonNumber = 1;
        public string Title = "Temporada I — Guerra do Éter Partido";
        public string Status = "active";
        public string StartsAtUtc = "";
        public string EndsAtUtc = "";
    }

    [Serializable]
    public sealed class FactionStandingSummary
    {
        public string FactionId = "";
        public string ShortTag = "";
        public string Name = "";
        public string NameEn = "";
        public string AccentHex = "#4CC9F0";
        public string Motto = "";
        public string PerkBadge = "";
        public string PerkDescription = "";
        public int TotalInfluence;
        public float DominancePercent;
        public int ControlledSectors;
        public int MemberCount;
        public int ClanCount;
    }

    [Serializable]
    public sealed class PlayerFactionProfile
    {
        public bool HasPledged;
        public string FactionId = "";
        public string FactionName = "";
        public int SeasonMerit;
        public int LifetimeMerit;
        public int ContributionsCount;
        public int SectorsCaptured;
        public string RankId = "recruit";
        public string RankLabel = "Recruta";
        public int NextRankMerit = 300;
        public string ClanFactionId = "";
        public bool HasClanSynergy;
        public int SwitchCooldownRemainingSec;
    }

    [Serializable]
    public sealed class SectorFactionInfluenceEntry
    {
        public string FactionId = "";
        public string FactionName = "";
        public string ShortTag = "";
        public string AccentHex = "#4CC9F0";
        public int Points;
        public float Percent;
    }

    [Serializable]
    public sealed class FactionSectorState
    {
        public string SectorId = "";
        public string PlanetId = "";
        public string Name = "";
        public string RegionLabel = "";
        public int Tier = 1;
        public string BonusType = "";
        public string BonusLabel = "";
        public string ControllingFactionId = "neutral";
        public string ControllingFactionName = "Zona Neutra";
        public string ControllingFactionHex = "#90A4AE";
        public string ControllingClanId = "";
        public string ControllingClanTag = "";
        public string ControllingClanName = "";
        public int CaptureThreshold = 600;
        public int TotalInfluence;
        public bool IsContested;
        public string LastCapturedAtUtc = "";
        public List<SectorFactionInfluenceEntry> Influences = new List<SectorFactionInfluenceEntry>();
    }

    [Serializable]
    public sealed class FactionConflictOverview
    {
        public FactionSeasonInfo Season = new FactionSeasonInfo();
        public List<FactionStandingSummary> Factions = new List<FactionStandingSummary>();
        public List<FactionSectorState> Sectors = new List<FactionSectorState>();
        public PlayerFactionProfile PlayerProfile = new PlayerFactionProfile();
        public List<ClanSummary> TopClans = new List<ClanSummary>();
    }

    [Serializable]
    public sealed class ClanWarInfo
    {
        public long WarId;
        public string SeasonId = "";
        public ClanWarStatus Status = ClanWarStatus.Pending;
        public string AttackerClanId = "";
        public string AttackerName = "";
        public string AttackerTag = "";
        public string AttackerEmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        public string AttackerFactionId = FactionConflictRules.DefaultFactionId;
        public string AttackerFactionName = "";
        public string DefenderClanId = "";
        public string DefenderName = "";
        public string DefenderTag = "";
        public string DefenderEmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        public string DefenderFactionId = FactionConflictRules.DefaultFactionId;
        public string DefenderFactionName = "";
        public int WagerSovereigns;
        public int TargetScore = 500;
        public int AttackerScore;
        public int DefenderScore;
        public string WinnerClanId = "";
        public string StartsAtUtc = "";
        public string EndsAtUtc = "";
        public string FinishedAtUtc = "";
        public string CreatedAtUtc = "";
    }

    [Serializable]
    public sealed class ClanActivityEntry
    {
        public long Id;
        public string EventType = "";
        public string ActorName = "";
        public string Summary = "";
        public string CreatedAtUtc = "";
    }

    [Serializable]
    public sealed class CommanderLeaderboardEntry
    {
        public int Rank;
        public string AccountId = "";
        public string HeroName = "";
        public string FactionId = "";
        public string FactionName = "";
        public string FactionHex = "#4CC9F0";
        public string ClanTag = "";
        public int SeasonMerit;
        public int SectorsCaptured;
        public int ContributionsCount;
        public string RankId = "recruit";
        public string RankLabel = "Recruta";
    }

    /// <summary>
    /// Regras puras (ZERO UnityEngine) do Conflito de Facções Galácticas e Guerras de Clã,
    /// espelhando exatamente <c>Server/faction_conflict.mjs</c>.
    /// </summary>
    public static class FactionConflictRules
    {
        public const string DefaultFactionId = "terran_union";
        public const float ClanFactionSynergyMultiplier = 1.25f;
        public const int SectorCaptureLeadMargin = 150;
        public const int SectorCaptureBonusMerit = 150;
        public const int SectorCaptureBonusClanWarPoints = 250;
        public const int SectorCaptureBonusClanXp = 250;
        public const int MinSupplySovereigns = 100;
        public const int MaxSupplySovereigns = 25000;
        public const int MaxWarWagerSovereigns = 50000;
        public const int MinWarTargetScore = 100;
        public const int MaxWarTargetScore = 5000;
        public const int WarWinXpReward = 500;
        public const int WarLossXpReward = 100;
        public const int WarWinPointsReward = 300;
        public const int WarLossPointsReward = 50;

        public static readonly GalacticFactionDefinition[] Factions =
        {
            new GalacticFactionDefinition(
                "terran_union", "UTN",
                "União de Terra Nova", "Terra Nova Union",
                "#4CC9F0",
                "Ordem, Fronteira e Soberania Estelar",
                "Order, Frontier, and Stellar Sovereignty",
                "+6% EXP",
                "Concede +6% de EXP em combate planetário e missões de fronteira.",
                "Grants +6% EXP in planetary combat and frontier missions."),
            new GalacticFactionDefinition(
                "aqua_guild", "GOV",
                "Guilda Oceânica de Vael-Mora", "Vael-Mora Oceanic Guild",
                "#3BF29D",
                "Correntes do Tempo e Comércio Livre",
                "Currents of Time and Free Trade",
                "+8% SOB.",
                "Concede +8% de Soberanos em saques, contratos e rotas estelares.",
                "Grants +8% Sovereigns from loot, contracts, and star routes."),
            new GalacticFactionDefinition(
                "pyro_forge", "FVP",
                "Forja Vulcânica de Pyros", "Pyros Volcanic Forge",
                "#FF6B35",
                "Aço Temperado no Coração das Estrelas",
                "Steel Tempered in the Heart of Stars",
                "-8% FORJA · +5% ATQ",
                "Reduz em 8% o custo da Forja e concede +5% de Ataque físico.",
                "Reduces Forge costs by 8% and grants +5% physical Attack."),
            new GalacticFactionDefinition(
                "crystal_conclave", "CCA",
                "Conclave Cristalino de Aetherion", "Aetherion Crystal Conclave",
                "#B983FF",
                "Sabedoria Arcana e Energia do Éter",
                "Arcane Wisdom and Aether Energy",
                "+8% MAG · +10% CRISTAL",
                "Concede +8% de Poder Mágico e +10% na coleta de Pó de Cristal.",
                "Grants +8% Magic Power and +10% Crystal Dust yield."),
            new GalacticFactionDefinition(
                "nomad_freefolk", "NLD",
                "Nômades Livres das Dunas", "Dune Nomad Freefolk",
                "#FFD166",
                "Liberdade nas Rotas de Dobra e Saque Rápido",
                "Freedom Along Warp Lanes and Swift Plunder",
                "+10% VEL · +8% DROP",
                "Concede +10% de Velocidade de expedição e +8% de chance de drop raro.",
                "Grants +10% expedition Speed and +8% rare drop chance."),
        };

        public static readonly FactionWarRankDefinition[] WarRanks =
        {
            new FactionWarRankDefinition("recruit", "Recruta", "Recruit", 0),
            new FactionWarRankDefinition("sentinel", "Sentinela", "Sentinel", 300),
            new FactionWarRankDefinition("vanguard", "Vanguarda", "Vanguard", 1000),
            new FactionWarRankDefinition("commander", "Comandante", "Commander", 2500),
            new FactionWarRankDefinition("archon", "Arconte", "Archon", 6000),
            new FactionWarRankDefinition("war_sovereign", "Soberano de Guerra", "War Sovereign", 12000),
        };

        public static bool IsValidFactionId(string factionId)
        {
            if (string.IsNullOrWhiteSpace(factionId)) return false;
            string norm = factionId.Trim().ToLowerInvariant();
            for (int i = 0; i < Factions.Length; i++)
                if (string.Equals(Factions[i].FactionId, norm, StringComparison.Ordinal))
                    return true;
            return false;
        }

        public static string NormalizeFactionId(string raw, string fallback = DefaultFactionId)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            string s = raw.Trim().ToLowerInvariant();
            if (IsValidFactionId(s)) return s;
            switch (s)
            {
                case "terranunion": return "terran_union";
                case "aquaguild": return "aqua_guild";
                case "pyroforge": return "pyro_forge";
                case "crystalconclave": return "crystal_conclave";
                case "nomadfreefolk": return "nomad_freefolk";
                default: return fallback;
            }
        }

        public static GalacticFactionDefinition GetFaction(string factionId)
        {
            string norm = NormalizeFactionId(factionId, DefaultFactionId);
            for (int i = 0; i < Factions.Length; i++)
                if (string.Equals(Factions[i].FactionId, norm, StringComparison.Ordinal))
                    return Factions[i];
            return Factions[0];
        }

        public static string GetFactionDisplayName(string factionId, bool pt = true)
        {
            if (string.Equals(factionId, "neutral", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(factionId))
                return pt ? "Zona Neutra" : "Neutral Zone";
            var f = GetFaction(factionId);
            return pt ? f.NamePt : f.NameEn;
        }

        public static string GetFactionAccentHex(string factionId)
        {
            if (string.Equals(factionId, "neutral", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(factionId))
                return "#90A4AE";
            return GetFaction(factionId).AccentHex;
        }

        public static FactionWarRankDefinition ComputeWarRank(int seasonMerit, out int nextRankMerit)
        {
            int m = Math.Max(0, seasonMerit);
            int idx = 0;
            for (int i = 0; i < WarRanks.Length; i++)
                if (m >= WarRanks[i].MinMerit) idx = i;
            nextRankMerit = idx < WarRanks.Length - 1 ? WarRanks[idx + 1].MinMerit : WarRanks[idx].MinMerit;
            return WarRanks[idx];
        }

        public static string ActionToApiKey(FactionContributionActionType action)
        {
            switch (action)
            {
                case FactionContributionActionType.BossKill: return "boss_kill";
                case FactionContributionActionType.FleetClear: return "fleet_clear";
                case FactionContributionActionType.PvpWin: return "pvp_win";
                case FactionContributionActionType.Raid: return "raid";
                case FactionContributionActionType.SupplyDrop: return "supply_drop";
                default: return "skirmish";
            }
        }

        public static ClanWarStatus ParseWarStatus(string raw)
        {
            if (string.Equals(raw, "active", StringComparison.OrdinalIgnoreCase)) return ClanWarStatus.Active;
            if (string.Equals(raw, "finished", StringComparison.OrdinalIgnoreCase)) return ClanWarStatus.Finished;
            if (string.Equals(raw, "declined", StringComparison.OrdinalIgnoreCase)) return ClanWarStatus.Declined;
            if (string.Equals(raw, "expired", StringComparison.OrdinalIgnoreCase)) return ClanWarStatus.Expired;
            return ClanWarStatus.Pending;
        }

        public static string GetWarStatusLabel(ClanWarStatus status, bool pt = true)
        {
            switch (status)
            {
                case ClanWarStatus.Active: return pt ? "EM GUERRA" : "ACTIVE WAR";
                case ClanWarStatus.Finished: return pt ? "ENCERRADA" : "FINISHED";
                case ClanWarStatus.Declined: return pt ? "RECUSADA" : "DECLINED";
                case ClanWarStatus.Expired: return pt ? "EXPIRADA" : "EXPIRED";
                default: return pt ? "DESAFIO PENDENTE" : "PENDING CHALLENGE";
            }
        }

        public static void ComputeContributionRewards(
            FactionContributionActionType action,
            int sovereignsAmount,
            bool clanSynergy,
            out int influenceDelta,
            out int meritAwarded,
            out int warScorePoints)
        {
            int baseInf;
            int baseMerit;
            switch (action)
            {
                case FactionContributionActionType.BossKill:
                    baseInf = 140; baseMerit = 95; warScorePoints = 90; break;
                case FactionContributionActionType.FleetClear:
                    baseInf = 120; baseMerit = 80; warScorePoints = 75; break;
                case FactionContributionActionType.PvpWin:
                    baseInf = 150; baseMerit = 110; warScorePoints = 115; break;
                case FactionContributionActionType.Raid:
                    baseInf = 110; baseMerit = 75; warScorePoints = 85; break;
                case FactionContributionActionType.SupplyDrop:
                    int amt = Math.Max(MinSupplySovereigns, Math.Min(MaxSupplySovereigns, sovereignsAmount));
                    baseInf = Math.Min(350, Math.Max(20, amt / 5));
                    baseMerit = Math.Min(260, Math.Max(15, amt / 8));
                    warScorePoints = 45;
                    break;
                default:
                    baseInf = 60; baseMerit = 40; warScorePoints = 35; break;
            }

            float mult = clanSynergy ? ClanFactionSynergyMultiplier : 1.0f;
            influenceDelta = (int)Math.Round(baseInf * mult);
            meritAwarded = (int)Math.Round(baseMerit * mult);
        }

        public static bool CanDeclareOrRespondWar(ClanRole role) => role == ClanRole.Leader || role == ClanRole.Officer;
        public static bool CanChangeClanFaction(ClanRole role) => role == ClanRole.Leader;

        public static FactionConflictOverview CreateDefaultLocalOverview()
        {
            var ov = new FactionConflictOverview
            {
                Season = new FactionSeasonInfo
                {
                    SeasonId = "season_1_aether_war",
                    SeasonNumber = 1,
                    Title = "Temporada I — Guerra do Éter Partido",
                    Status = "active",
                    StartsAtUtc = DateTime.UtcNow.AddDays(-2).ToString("o"),
                    EndsAtUtc = DateTime.UtcNow.AddDays(28).ToString("o")
                },
                PlayerProfile = new PlayerFactionProfile()
            };

            ov.Sectors.Add(BuildSeedSector("sector_terra_nova", "planet_terra_verde", "Setor Terra Nova", "Órbita Central · Temperado", 1, "xp_boost", "+5% EXP Global da Facção", "terran_union", 600, 350));
            ov.Sectors.Add(BuildSeedSector("sector_khardun", "planet_khardun", "Fenda de Khar-Dûn", "Planeta Ferrugem · Cap. I", 1, "mining_boost", "+10% Metais & Mineração", "nomad_freefolk", 650, 360));
            ov.Sectors.Add(BuildSeedSector("sector_vael_mora", "planet_oceania", "Abismo de Vael-Mora", "Oceania Prime · Cap. II", 2, "sovereigns_boost", "+8% Soberanos em Combate", "aqua_guild", 800, 420));
            ov.Sectors.Add(BuildSeedSector("sector_aetherion", "planet_cristal", "Prisma de Aetherion", "Cinturão Cristalino", 2, "crystal_drop", "+10% Drop de Gemas & Cristais", "crystal_conclave", 850, 440));
            ov.Sectors.Add(BuildSeedSector("sector_pyros", "planet_vulcan", "Caldeira de Pyros IV", "Forja Vulcânica Orbital", 3, "forge_power", "-8% Refino & +6% ATQ", "pyro_forge", 950, 480));
            ov.Sectors.Add(BuildSeedSector("sector_aether_citadel", "planet_vyr", "Cidadela do Éter Partido", "Zona Neutra Suprema", 4, "cosmic_supremacy", "+10% Poder Cósmico & +10% Mérito", "neutral", 1200, 0));

            RecalculateOverviewStandings(ov);
            return ov;
        }

        private static FactionSectorState BuildSeedSector(
            string sectorId, string planetId, string name, string region, int tier,
            string bonusType, string bonusLabel, string ctrlFaction, int threshold, int seedPts)
        {
            bool neutral = string.Equals(ctrlFaction, "neutral", StringComparison.OrdinalIgnoreCase);
            var sec = new FactionSectorState
            {
                SectorId = sectorId,
                PlanetId = planetId,
                Name = name,
                RegionLabel = region,
                Tier = tier,
                BonusType = bonusType,
                BonusLabel = bonusLabel,
                ControllingFactionId = ctrlFaction,
                ControllingFactionName = GetFactionDisplayName(ctrlFaction, true),
                ControllingFactionHex = GetFactionAccentHex(ctrlFaction),
                CaptureThreshold = threshold,
                TotalInfluence = seedPts,
                IsContested = neutral
            };
            for (int i = 0; i < Factions.Length; i++)
            {
                var f = Factions[i];
                int pts = (!neutral && f.FactionId == ctrlFaction) ? seedPts : 0;
                sec.Influences.Add(new SectorFactionInfluenceEntry
                {
                    FactionId = f.FactionId,
                    FactionName = f.NamePt,
                    ShortTag = f.ShortTag,
                    AccentHex = f.AccentHex,
                    Points = pts,
                    Percent = seedPts > 0 && pts > 0 ? 100f : 0f
                });
            }
            sec.Influences.Sort((a, b) => b.Points.CompareTo(a.Points));
            return sec;
        }

        public static void RecalculateOverviewStandings(FactionConflictOverview ov)
        {
            if (ov == null) return;
            var infTotals = new Dictionary<string, int>(StringComparer.Ordinal);
            var secCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Factions.Length; i++)
            {
                infTotals[Factions[i].FactionId] = 0;
                secCounts[Factions[i].FactionId] = 0;
            }

            int grandTotal = 0;
            for (int s = 0; s < ov.Sectors.Count; s++)
            {
                var sec = ov.Sectors[s];
                if (secCounts.ContainsKey(sec.ControllingFactionId))
                    secCounts[sec.ControllingFactionId]++;

                int secTotal = 0;
                for (int j = 0; j < sec.Influences.Count; j++)
                {
                    var inf = sec.Influences[j];
                    secTotal += Math.Max(0, inf.Points);
                    if (infTotals.ContainsKey(inf.FactionId))
                        infTotals[inf.FactionId] += Math.Max(0, inf.Points);
                }
                sec.TotalInfluence = secTotal;
                grandTotal += secTotal;
                for (int j = 0; j < sec.Influences.Count; j++)
                {
                    var inf = sec.Influences[j];
                    inf.Percent = secTotal > 0 ? (float)Math.Round((inf.Points / (double)secTotal) * 100.0, 1) : 0f;
                }
                sec.Influences.Sort((a, b) => b.Points.CompareTo(a.Points));
            }

            ov.Factions.Clear();
            for (int i = 0; i < Factions.Length; i++)
            {
                var f = Factions[i];
                int pts = infTotals[f.FactionId];
                ov.Factions.Add(new FactionStandingSummary
                {
                    FactionId = f.FactionId,
                    ShortTag = f.ShortTag,
                    Name = f.NamePt,
                    NameEn = f.NameEn,
                    AccentHex = f.AccentHex,
                    Motto = f.MottoPt,
                    PerkBadge = f.PerkBadge,
                    PerkDescription = f.PerkDescPt,
                    TotalInfluence = pts,
                    DominancePercent = grandTotal > 0 ? (float)Math.Round((pts / (double)grandTotal) * 100.0, 1) : 0f,
                    ControlledSectors = secCounts[f.FactionId],
                    MemberCount = 12 + i * 3,
                    ClanCount = 1
                });
            }
            ov.Factions.Sort((a, b) =>
            {
                int cmp = b.ControlledSectors.CompareTo(a.ControlledSectors);
                return cmp != 0 ? cmp : b.TotalInfluence.CompareTo(a.TotalInfluence);
            });
        }
    }
}
