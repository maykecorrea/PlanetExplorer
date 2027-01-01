using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.SquadBattle
{
    public enum SquadMatchOutcomeKind
    {
        Victory = 0,
        Defeat = 1,
        Draw = 2,
        Surrender = 3
    }

    public enum SquadMatchRank
    {
        D = 0,
        C = 1,
        B = 2,
        A = 3,
        S = 4
    }

    [Serializable]
    public sealed class SquadLootItemEntry
    {
        public string ItemId = "";
        public int Quantity = 1;
        public ItemQuality Quality = ItemQuality.Normal;
        public EquipmentRarityTier Rarity = EquipmentRarityTier.Normal;
        public string Category = "";
        public string SourceTag = "";
        public int AddedCount;
        public int OverflowedCount;
        public bool IsProtected;
    }

    [Serializable]
    public sealed class SquadRewardBreakdownRow
    {
        public string LabelKey = "";
        public int Sovereigns;
        public int Metals;
        public int Minerals;
        public int Organic;
        public int CrystalDust;
    }

    [Serializable]
    public sealed class SquadMatchTelemetry
    {
        public float DurationSeconds;
        public int TroopsTrained;
        public int Kills;
        public int Losses;
        public int CreepsKilled;
        public int CampsCleared;
        public int GeneralsDefeated;
        public int RelaysCaptured;
        public int RelaysHeldAtEnd;
        public int StructuresBuilt;
        public int PeakSupplyUsed;
        public int WavesDispatched;
        public int MineralsGathered;
        public int MetalsGathered;
        public int OrganicGathered;
        public int DangerLevel = 1;
        public int PlanetTier = 1;
        public PlanetRarity Rarity = PlanetRarity.Common;
        public string PlanetId = "";
        public string PlanetNamePt = "";
    }

    [Serializable]
    public sealed class SquadMatchLootBundle
    {
        public SquadMatchOutcomeKind Outcome;
        public bool IsFirstClear;
        public bool IsRepeatSkirmish;
        public bool IsSiegeDefense;
        public bool IsSkirmishOnly;
        public string SuppressedReason = SquadConquestLootCatalog.SuppressedNone;
        public SquadMatchRank Rank = SquadMatchRank.D;
        public int RankScore;
        public int Stars;
        public int HeroXpAwarded;
        public int HeroJpAwarded;
        public uint SeedHigh;
        public uint SeedLow;
        public string SeedKey = "";
        public List<SquadLootItemEntry> Items = new List<SquadLootItemEntry>();
        public List<SquadRewardBreakdownRow> Breakdown = new List<SquadRewardBreakdownRow>();

        public bool HasRewards =>
            (Items != null && Items.Count > 0)
            || TotalCurrencies > 0
            || HeroXpAwarded > 0
            || HeroJpAwarded > 0;

        public bool HasLoot => Items != null && Items.Count > 0;

        public int TotalCurrencies
        {
            get
            {
                if (Breakdown == null || Breakdown.Count == 0) return 0;
                long total = 0;
                for (int i = 0; i < Breakdown.Count; i++)
                {
                    var row = Breakdown[i];
                    if (row == null) continue;
                    total += (long)row.Sovereigns + row.Metals + row.Minerals + row.Organic + row.CrystalDust;
                }
                if (total <= 0) return 0;
                return total > int.MaxValue ? int.MaxValue : (int)total;
            }
        }
    }

    /// <summary>
    /// Gerador pseudoaleatorio deterministico SplitMix64 (paridade 1:1 com BigInt em Server/planet_conquest_loot.mjs).
    /// </summary>
    public sealed class DeterministicSplitMix64
    {
        private const ulong Increment = 0x9E3779B97F4A7C15UL;
        private const ulong Mul1 = 0xBF58476D1CE4E5B9UL;
        private const ulong Mul2 = 0x94D049BB133111EBUL;
        private const double UnitScale = 1.0 / 9007199254740992.0;

        private ulong _state;

        public DeterministicSplitMix64(ulong seed)
        {
            _state = seed;
        }

        public ulong NextU64()
        {
            unchecked
            {
                _state += Increment;
                ulong z = _state;
                z = (z ^ (z >> 30)) * Mul1;
                z = (z ^ (z >> 27)) * Mul2;
                return z ^ (z >> 31);
            }
        }

        public double NextUnit()
        {
            return (NextU64() >> 11) * UnitScale;
        }

        public int NextInt(int maxExclusive)
        {
            return maxExclusive <= 1 ? 0 : (int)(NextU64() % (ulong)maxExclusive);
        }
    }

    /// <summary>
    /// Catalogo deterministico de classificacao, XP/JP, decomposicao de moedas e espolios de guerra
    /// para batalhas de Conquista Planetaria (pure C# 9.0, sem UnityEngine).
    /// </summary>
    public static class SquadConquestLootCatalog
    {
        public const float MinDefeatSalvageSeconds = 15f;

        public const string SuppressedNone = "none";
        public const string SuppressedDraw = "draw";
        public const string SuppressedSurrender = "surrender";
        public const string SuppressedTooFast = "too_fast";
        public const string SuppressedCooldown = "cooldown";

        public const int RankScoreS = 820;
        public const int RankScoreA = 650;
        public const int RankScoreB = 480;
        public const int RankScoreC = 300;

        private const ulong FnvOffsetBasis64 = 14695981039346656037UL;
        private const ulong FnvPrime64 = 1099511628211UL;

        // Pools canonicos espelhados 1:1 em Server/planet_conquest_loot.mjs.
        public static readonly string[] SalvagePool =
        {
            "res_metals",
            "ore_iron",
            "pot_heal"
        };

        public static readonly string[] RepeatSupplyPool =
        {
            "res_metals",
            "res_minerals",
            "res_organic",
            "ore_iron",
            "pot_heal",
            "pot_mana_rare"
        };

        public static readonly string[] ElixirPool =
        {
            "pot_heal_high",
            "pot_mana_rare",
            "pot_vital_regen",
            "pot_haste_t1",
            "pot_xp_boost",
            "pot_crystal_luck"
        };

        public static readonly string[] BattlefieldSupplyPool =
        {
            "ore_iron",
            "ore_crystal",
            "ore_meteor",
            "pot_heal_high",
            "pot_mana_rare",
            "pot_vital_regen",
            "pot_haste_t1",
            "pot_xp_boost",
            "pot_crystal_luck"
        };

        public static ulong Fnv1a64(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text ?? string.Empty);
            ulong hash = FnvOffsetBasis64;
            unchecked
            {
                for (int i = 0; i < bytes.Length; i++)
                {
                    hash ^= bytes[i];
                    hash *= FnvPrime64;
                }
            }
            return hash;
        }

        public static string BuildSeedKey(
            string battleId,
            string planetId,
            SquadMatchOutcomeKind outcome,
            int durationSec,
            int kills,
            int creeps,
            int generals,
            int relays)
        {
            string bid = string.IsNullOrWhiteSpace(battleId) ? "local" : battleId.Trim();
            string pid = string.IsNullOrWhiteSpace(planetId) ? "unknown" : planetId.Trim().ToLowerInvariant();
            string outSlug = outcome.ToString().ToLowerInvariant();
            return $"{bid}|{pid}|{outSlug}|{Math.Max(0, durationSec)}|{Math.Max(0, kills)}|{Math.Max(0, creeps)}|{Math.Max(0, generals)}|{Math.Max(0, relays)}";
        }

        public static int RankToEmblemTier(SquadMatchRank rank)
        {
            switch (rank)
            {
                case SquadMatchRank.S: return 5;
                case SquadMatchRank.A: return 4;
                case SquadMatchRank.B: return 3;
                case SquadMatchRank.C: return 2;
                default: return 1;
            }
        }

        public static int ResolveLootTier(string planetId, int planetTier, int dangerLevel)
        {
            int primary = SixTierLootAndShopCatalog.GetPlanetPrimaryTier(planetId);
            int explicitTier = planetTier > 0 ? Math.Max(1, Math.Min(6, planetTier)) : 1;
            int dangerTier = Math.Max(1, Math.Min(6, (Math.Max(1, dangerLevel) + 1) / 2));
            return Math.Max(1, Math.Min(6, Math.Max(primary, Math.Max(explicitTier, dangerTier))));
        }

        public static SquadMatchTelemetry BuildTelemetryFromSim(
            SquadBattleSim sim,
            int structuresBuilt = 0,
            int peakSupplyUsed = 0)
        {
            if (sim == null)
                return new SquadMatchTelemetry();

            SquadFaction human = sim.HumanFaction;
            SquadMatchReport report = sim.BuildMatchReport(human);
            SquadPlayerState player = sim.Player(human);

            int campsCleared = 0;
            if (sim.Camps != null)
            {
                for (int i = 0; i < sim.Camps.Count; i++)
                {
                    var camp = sim.Camps[i];
                    if (camp != null && camp.Cleared) campsCleared++;
                }
            }

            int danger = sim.ActiveTheater != null ? Math.Max(1, sim.ActiveTheater.DangerLevel) : 1;
            PlanetRarity rarity = sim.ActiveTheater != null ? sim.ActiveTheater.Rarity : PlanetRarity.Common;
            string planetId = !string.IsNullOrEmpty(report.PlanetId) ? report.PlanetId : (sim.TargetPlanetId ?? "");
            string planetName = !string.IsNullOrEmpty(report.PlanetNamePt) ? report.PlanetNamePt : (sim.TargetPlanetName ?? "");
            int planetTier = ResolveLootTier(planetId, 0, danger);
            int currentSupply = player != null ? player.SupplyUsed : 0;
            int waves = player != null && player.WaveConfig != null ? player.WaveConfig.WavesDispatched : 0;

            return new SquadMatchTelemetry
            {
                DurationSeconds = SafeNonNegFinite(sim.Time),
                TroopsTrained = Math.Max(0, report.TroopsTrained),
                Kills = Math.Max(0, report.Kills),
                Losses = Math.Max(0, report.Losses),
                CreepsKilled = Math.Max(0, report.CreepsKilled),
                CampsCleared = campsCleared,
                GeneralsDefeated = Math.Max(0, report.GeneralsDefeated),
                RelaysCaptured = Math.Max(0, report.RelaysCaptured),
                RelaysHeldAtEnd = Math.Max(0, report.RelaysHeldAtEnd),
                StructuresBuilt = Math.Max(0, structuresBuilt),
                PeakSupplyUsed = Math.Max(0, Math.Max(peakSupplyUsed, currentSupply)),
                WavesDispatched = Math.Max(0, waves),
                MineralsGathered = player != null ? Math.Max(0, player.MineralsGathered) : 0,
                MetalsGathered = player != null ? Math.Max(0, player.MetalsGathered) : 0,
                OrganicGathered = player != null ? Math.Max(0, player.OrganicGathered) : 0,
                DangerLevel = danger,
                PlanetTier = planetTier,
                Rarity = rarity,
                PlanetId = planetId,
                PlanetNamePt = planetName
            };
        }

        private static float SafeNonNegFinite(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) || value <= 0f ? 0f : value;
        }

        public static SquadMatchRank ComputeBattleRank(
            SquadMatchOutcomeKind outcome,
            SquadMatchTelemetry t,
            out int score,
            out int stars)
        {
            if (outcome == SquadMatchOutcomeKind.Draw || outcome == SquadMatchOutcomeKind.Surrender)
            {
                score = 0;
                stars = 0;
                return SquadMatchRank.D;
            }

            bool won = outcome == SquadMatchOutcomeKind.Victory;
            float dur = t != null ? SafeNonNegFinite(t.DurationSeconds) : 0f;
            int kills = t != null ? Math.Max(0, t.Kills) : 0;
            int losses = t != null ? Math.Max(0, t.Losses) : 0;
            int creeps = t != null ? Math.Max(0, t.CreepsKilled) : 0;
            int camps = t != null ? Math.Max(0, t.CampsCleared) : 0;
            int generals = t != null ? Math.Max(0, t.GeneralsDefeated) : 0;
            int relaysCap = t != null ? Math.Max(0, t.RelaysCaptured) : 0;
            int relaysHeld = t != null ? Math.Max(0, t.RelaysHeldAtEnd) : 0;
            int troops = t != null ? Math.Max(0, t.TroopsTrained) : 0;
            int structures = t != null ? Math.Max(0, t.StructuresBuilt) : 0;
            long econ = t != null
                ? (long)Math.Max(0, t.MineralsGathered) + Math.Max(0, t.MetalsGathered) + Math.Max(0, t.OrganicGathered)
                : 0L;

            int baseWin = won ? 280 : 0;
            int combatScore = Math.Min(180, kills * 6);
            int safeLosses = Math.Max(1, losses);
            int kdBonus = kills >= safeLosses * 2 && kills >= 4
                ? 60
                : (kills >= safeLosses && kills >= 2 ? 35 : (kills > 0 ? 15 : 0));
            int generalScore = Math.Min(120, generals * 60);
            int relayScore = Math.Min(120, relaysCap * 35 + relaysHeld * 25);
            int creepScore = Math.Min(90, creeps * 5 + camps * 20);
            int macroEcon = (int)Math.Min(90L, econ / 100L);
            int macroScore = Math.Min(90, troops * 4 + structures * 10 + macroEcon);
            int speedScore = 0;
            if (won && dur > 0f)
            {
                if (dur <= 360f) speedScore = 60;
                else if (dur <= 600f) speedScore = 40;
                else if (dur <= 900f) speedScore = 20;
            }

            int raw = Math.Max(0, Math.Min(1000,
                baseWin + combatScore + kdBonus + generalScore + relayScore + creepScore + macroScore + speedScore));

            if (won)
            {
                score = raw;
                if (score >= RankScoreS) { stars = 3; return SquadMatchRank.S; }
                if (score >= RankScoreA) { stars = 3; return SquadMatchRank.A; }
                if (score >= RankScoreB) { stars = 2; return SquadMatchRank.B; }
                if (score >= RankScoreC) { stars = 1; return SquadMatchRank.C; }
                stars = 1;
                return SquadMatchRank.D;
            }

            // Derrota: estrelas sempre 0 e rank limitado a C (defesa feroz) ou D (curta/baixa performance).
            stars = 0;
            if (dur < MinDefeatSalvageSeconds)
            {
                score = Math.Min(120, raw);
                return SquadMatchRank.D;
            }

            score = Math.Min(420, raw);
            return score >= RankScoreC ? SquadMatchRank.C : SquadMatchRank.D;
        }

        public static SquadMatchLootBundle RollBattleLoot(
            SquadMatchReport report,
            SquadMatchTelemetry telemetry,
            bool isFirstClear,
            bool isRepeatSkirmish,
            bool isSiegeDefense,
            bool isSkirmishOnly,
            bool defeatSuppressed,
            string suppressedReasonIfDefeat,
            string seedKey,
            int siegeStrength = 1)
        {
            SquadMatchTelemetry t = telemetry ?? BuildTelemetryFallback(report);
            SquadMatchOutcomeKind outcome = ResolveOutcome(report);
            bool won = outcome == SquadMatchOutcomeKind.Victory;

            float telDur = SafeNonNegFinite(t.DurationSeconds);
            float repDur = report != null ? SafeNonNegFinite(report.DurationSeconds) : 0f;
            float mergedDuration = Math.Max(telDur, repDur);
            string planetId = !string.IsNullOrEmpty(t.PlanetId) ? t.PlanetId : (report != null ? report.PlanetId : "");
            string planetNamePt = !string.IsNullOrEmpty(t.PlanetNamePt) ? t.PlanetNamePt : (report != null ? report.PlanetNamePt : "");
            int durationSec = mergedDuration >= int.MaxValue ? int.MaxValue : (int)mergedDuration;
            int kills = Math.Max(0, Math.Max(t.Kills, report != null ? report.Kills : 0));
            int losses = Math.Max(0, Math.Max(t.Losses, report != null ? report.Losses : 0));
            int creeps = Math.Max(0, Math.Max(t.CreepsKilled, report != null ? report.CreepsKilled : 0));
            int generals = Math.Max(0, Math.Max(t.GeneralsDefeated, report != null ? report.GeneralsDefeated : 0));
            int relaysCap = Math.Max(0, Math.Max(t.RelaysCaptured, report != null ? report.RelaysCaptured : 0));
            int relaysHeld = Math.Max(0, Math.Max(t.RelaysHeldAtEnd, report != null ? report.RelaysHeldAtEnd : 0));
            int troops = Math.Max(0, Math.Max(t.TroopsTrained, report != null ? report.TroopsTrained : 0));
            int camps = Math.Max(0, t.CampsCleared);
            int danger = Math.Max(1, t.DangerLevel);
            PlanetRarity rarity = t.Rarity;
            int lootTier = ResolveLootTier(planetId, t.PlanetTier, danger);

            var mergedTelemetry = new SquadMatchTelemetry
            {
                DurationSeconds = mergedDuration,
                TroopsTrained = troops,
                Kills = kills,
                Losses = losses,
                CreepsKilled = creeps,
                CampsCleared = camps,
                GeneralsDefeated = generals,
                RelaysCaptured = relaysCap,
                RelaysHeldAtEnd = relaysHeld,
                StructuresBuilt = Math.Max(0, t.StructuresBuilt),
                PeakSupplyUsed = Math.Max(0, t.PeakSupplyUsed),
                WavesDispatched = Math.Max(0, t.WavesDispatched),
                MineralsGathered = Math.Max(0, t.MineralsGathered),
                MetalsGathered = Math.Max(0, t.MetalsGathered),
                OrganicGathered = Math.Max(0, t.OrganicGathered),
                DangerLevel = danger,
                PlanetTier = lootTier,
                Rarity = rarity,
                PlanetId = planetId ?? "",
                PlanetNamePt = planetNamePt ?? ""
            };

            string resolvedSeedKey = string.IsNullOrWhiteSpace(seedKey)
                ? BuildSeedKey("local", planetId, outcome, durationSec, kills, creeps, generals, relaysHeld)
                : seedKey.Trim();
            ulong seed = Fnv1a64(resolvedSeedKey);
            var rng = new DeterministicSplitMix64(seed);

            SquadMatchRank rank = ComputeBattleRank(outcome, mergedTelemetry, out int rankScore, out int stars);

            // Trava anti-farm: se ambos true forem passados por corrida, repeticao prevalece.
            bool effectiveRepeat = won && isRepeatSkirmish;
            bool effectiveSiege = won && !effectiveRepeat && isSiegeDefense;
            bool effectiveFirstClear = won && !effectiveRepeat && !effectiveSiege && isFirstClear;
            bool effectiveSkirmish = won && !effectiveRepeat && !effectiveSiege && !effectiveFirstClear && isSkirmishOnly;

            var bundle = new SquadMatchLootBundle
            {
                Outcome = outcome,
                IsFirstClear = effectiveFirstClear,
                IsRepeatSkirmish = effectiveRepeat,
                IsSiegeDefense = effectiveSiege,
                IsSkirmishOnly = effectiveSkirmish || (won && !effectiveRepeat && !effectiveSiege && !effectiveFirstClear),
                SuppressedReason = SuppressedNone,
                Rank = rank,
                RankScore = rankScore,
                Stars = stars,
                SeedHigh = (uint)(seed >> 32),
                SeedLow = (uint)(seed & 0xFFFFFFFFUL),
                SeedKey = resolvedSeedKey
            };

            if (outcome == SquadMatchOutcomeKind.Draw)
            {
                bundle.SuppressedReason = SuppressedDraw;
                return bundle;
            }

            if (outcome == SquadMatchOutcomeKind.Surrender)
            {
                bundle.SuppressedReason = SuppressedSurrender;
                return bundle;
            }

            int rSob = report != null ? Math.Max(0, report.RewardSovereigns) : 0;
            int rMet = report != null ? Math.Max(0, report.RewardMetals) : 0;
            int rMin = report != null ? Math.Max(0, report.RewardMinerals) : 0;
            int rOrg = report != null ? Math.Max(0, report.RewardOrganic) : 0;
            int rDust = report != null ? Math.Max(0, report.RewardCrystalDust) : 0;

            if (!won)
            {
                bool tooFast = mergedDuration < MinDefeatSalvageSeconds;
                if (defeatSuppressed || tooFast)
                {
                    string reason = !string.IsNullOrWhiteSpace(suppressedReasonIfDefeat)
                        && suppressedReasonIfDefeat != SuppressedNone
                        ? suppressedReasonIfDefeat.Trim()
                        : (tooFast ? SuppressedTooFast : SuppressedCooldown);
                    bundle.SuppressedReason = reason;
                    return bundle;
                }

                // Sucata de derrota elegivel (>= 15s e fora de cooldown).
                bundle.HeroXpAwarded = Math.Max(30, 25 * danger + Math.Min(40, creeps * 2));
                bundle.HeroJpAwarded = Math.Max(15, 12 * danger + Math.Min(20, creeps));

                string salvageId = SalvagePool[rng.NextInt(SalvagePool.Length)];
                int salvageQty = salvageId == "res_metals"
                    ? Math.Min(4, 1 + danger / 2)
                    : (salvageId == "ore_iron" ? Math.Min(3, 1 + danger / 3) : 1);
                TryAddValidatedItem(bundle.Items, salvageId, salvageQty, "salvage");

                AddSingleBreakdownRow(bundle.Breakdown, "end.brk_salvage", rSob, rMet, rMin, rOrg, rDust);
                return bundle;
            }

            int rarityMult = GetRarityMultiplier(rarity);
            int rankPct = GetRankXpPercent(rank);
            int baseXp = 120 * rarityMult + 95 * danger + Math.Min(200, creeps) * 4 + generals * 110 + relaysCap * 35;
            int baseJp = 55 * rarityMult + 40 * danger + Math.Min(200, creeps) * 2 + generals * 45 + relaysCap * 15;
            int fullXp = (baseXp * rankPct) / 100;
            int fullJp = (baseJp * rankPct) / 100;

            if (effectiveRepeat)
            {
                bundle.HeroXpAwarded = Math.Max(20, fullXp / 4);
                bundle.HeroJpAwarded = Math.Max(10, fullJp / 4);

                string supplyId = RepeatSupplyPool[rng.NextInt(RepeatSupplyPool.Length)];
                int supplyQty = IsResourceOrOre(supplyId) ? (1 + rng.NextInt(2)) : 1;
                TryAddValidatedItem(bundle.Items, supplyId, supplyQty, "repeat");

                if (rng.NextUnit() < 0.15)
                {
                    int capTier = Math.Min(2, lootTier);
                    string gearId = PickEligibleEquipmentId(capTier, rng, maxRarity: EquipmentRarityTier.Rare);
                    TryAddValidatedItem(bundle.Items, gearId, 1, "repeat");
                }

                if (rng.NextUnit() < 0.05)
                {
                    int gemTier = Math.Min(2, lootTier);
                    string gemId = PickGemId(gemTier, rng);
                    TryAddValidatedItem(bundle.Items, gemId, 1, "repeat");
                }

                AddSingleBreakdownRow(bundle.Breakdown, "end.brk_repeat_cap", rSob, rMet, rMin, rOrg, rDust);
                return bundle;
            }

            if (effectiveSiege)
            {
                int clampedSiege = Math.Max(1, Math.Min(5, siegeStrength));
                int multPct = 70 + clampedSiege * 10;
                bundle.HeroXpAwarded = Math.Max(60, (fullXp * multPct) / 100);
                bundle.HeroJpAwarded = Math.Max(30, (fullJp * multPct) / 100);

                string supplyId = BattlefieldSupplyPool[rng.NextInt(BattlefieldSupplyPool.Length)];
                int supplyQty = IsResourceOrOre(supplyId) ? Math.Min(3, 1 + clampedSiege / 2) : 1;
                TryAddValidatedItem(bundle.Items, supplyId, supplyQty, "siege");

                int gemTier = Math.Max(1, Math.Min(5, Math.Max(lootTier - 1, clampedSiege)));
                TryAddValidatedItem(bundle.Items, PickGemId(gemTier, rng), 1, "siege");

                if (clampedSiege >= 2 || rank >= SquadMatchRank.A)
                {
                    int eqTier = Math.Min(5, lootTier);
                    if (clampedSiege >= 4 && rank == SquadMatchRank.S)
                        eqTier = Math.Min(5, eqTier + 1);
                    TryAddValidatedItem(bundle.Items, PickEligibleEquipmentId(eqTier, rng), 1, "siege");
                }

                AddSingleBreakdownRow(bundle.Breakdown, "end.brk_siege_defense", rSob, rMet, rMin, rOrg, rDust);
                return bundle;
            }

            if (effectiveFirstClear)
            {
                bundle.HeroXpAwarded = Math.Max(100, fullXp);
                bundle.HeroJpAwarded = Math.Max(50, fullJp);

                // 1 equipamento garantido Six-Tier com chance de +1 tier em Rank S/A.
                int eqTier = lootTier;
                double upgradeRoll = rng.NextUnit();
                if (rank == SquadMatchRank.S && upgradeRoll < 0.45) eqTier = Math.Min(6, eqTier + 1);
                else if (rank == SquadMatchRank.A && upgradeRoll < 0.25) eqTier = Math.Min(6, eqTier + 1);

                var usedGear = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string mainGearId = PickEligibleEquipmentId(eqTier, rng);
                if (TryAddValidatedItem(bundle.Items, mainGearId, 1, "first_clear"))
                    usedGear.Add(mainGearId);

                // 1 gema garantida em tier >= 2 ou rank >= A; caso contrario 50%.
                bool grantGem = lootTier >= 2 || rank >= SquadMatchRank.A || rng.NextUnit() < 0.50;
                if (grantGem)
                {
                    TryAddValidatedItem(bundle.Items, PickGemId(lootTier, rng), 1, "first_clear");
                }

                // Ate 2 drops de recompensa de Generais Arcondes derrotados.
                int genDropCount = Math.Min(2, generals);
                for (int i = 0; i < genDropCount; i++)
                {
                    double genRoll = rng.NextUnit();
                    if (genRoll < 0.40)
                    {
                        string genGear = PickEligibleEquipmentId(lootTier, rng, excludeIds: usedGear);
                        if (TryAddValidatedItem(bundle.Items, genGear, 1, "general"))
                            usedGear.Add(genGear);
                    }
                    else if (genRoll < 0.72)
                    {
                        TryAddValidatedItem(bundle.Items, PickGemId(lootTier, rng), 1, "general");
                    }
                    else
                    {
                        string elixirId = ElixirPool[rng.NextInt(ElixirPool.Length)];
                        TryAddValidatedItem(bundle.Items, elixirId, 1, "general");
                    }
                }

                // 1 a 2 materiais ou elixires de campo de batalha.
                int supplyCount = (camps >= 2 || rank >= SquadMatchRank.B) ? 2 : 1;
                for (int i = 0; i < supplyCount; i++)
                {
                    string supplyId = BattlefieldSupplyPool[rng.NextInt(BattlefieldSupplyPool.Length)];
                    int qty = IsResourceOrOre(supplyId) ? Math.Min(3, 1 + danger / 3) : 1;
                    TryAddValidatedItem(bundle.Items, supplyId, qty, i == 0 ? "first_clear" : "camp");
                }

                BuildFirstClearBreakdown(bundle.Breakdown, rarityMult, danger, creeps, relaysCap, generals, troops, rSob, rMet, rMin, rOrg, rDust);
                return bundle;
            }

            // Skirmish pura (vitoria fora de campanha/conquista).
            bundle.HeroXpAwarded = Math.Max(40, (fullXp * 45) / 100);
            bundle.HeroJpAwarded = Math.Max(20, (fullJp * 45) / 100);

            string skirmishSupply = RepeatSupplyPool[rng.NextInt(RepeatSupplyPool.Length)];
            int skirmishQty = IsResourceOrOre(skirmishSupply) ? (1 + rng.NextInt(2)) : 1;
            TryAddValidatedItem(bundle.Items, skirmishSupply, skirmishQty, "skirmish");

            double gearChance = GetSkirmishGearChance(rank);
            if (rng.NextUnit() < gearChance)
            {
                string gearId = PickEligibleEquipmentId(lootTier, rng);
                TryAddValidatedItem(bundle.Items, gearId, 1, "skirmish");
            }

            AddSingleBreakdownRow(bundle.Breakdown, "end.brk_base", rSob, rMet, rMin, rOrg, rDust);
            return bundle;
        }

        private static SquadMatchOutcomeKind ResolveOutcome(SquadMatchReport report)
        {
            if (report == null) return SquadMatchOutcomeKind.Defeat;
            if (report.IsDraw) return SquadMatchOutcomeKind.Draw;
            if (report.IsSurrender) return SquadMatchOutcomeKind.Surrender;
            return report.Victory ? SquadMatchOutcomeKind.Victory : SquadMatchOutcomeKind.Defeat;
        }

        private static SquadMatchTelemetry BuildTelemetryFallback(SquadMatchReport report)
        {
            if (report == null) return new SquadMatchTelemetry();
            return new SquadMatchTelemetry
            {
                DurationSeconds = SafeNonNegFinite(report.DurationSeconds),
                TroopsTrained = Math.Max(0, report.TroopsTrained),
                Kills = Math.Max(0, report.Kills),
                Losses = Math.Max(0, report.Losses),
                CreepsKilled = Math.Max(0, report.CreepsKilled),
                GeneralsDefeated = Math.Max(0, report.GeneralsDefeated),
                RelaysCaptured = Math.Max(0, report.RelaysCaptured),
                RelaysHeldAtEnd = Math.Max(0, report.RelaysHeldAtEnd),
                DangerLevel = 1,
                PlanetTier = ResolveLootTier(report.PlanetId, 0, 1),
                Rarity = PlanetRarity.Common,
                PlanetId = report.PlanetId ?? "",
                PlanetNamePt = report.PlanetNamePt ?? ""
            };
        }

        private static int GetRarityMultiplier(PlanetRarity rarity)
        {
            if (rarity == PlanetRarity.Legendary) return 3;
            if (rarity == PlanetRarity.Rare) return 2;
            return 1;
        }

        private static int GetRankXpPercent(SquadMatchRank rank)
        {
            switch (rank)
            {
                case SquadMatchRank.S: return 130;
                case SquadMatchRank.A: return 115;
                case SquadMatchRank.B: return 105;
                case SquadMatchRank.C: return 100;
                default: return 95;
            }
        }

        private static double GetSkirmishGearChance(SquadMatchRank rank)
        {
            switch (rank)
            {
                case SquadMatchRank.S: return 0.55;
                case SquadMatchRank.A: return 0.40;
                case SquadMatchRank.B: return 0.25;
                case SquadMatchRank.C: return 0.15;
                default: return 0.10;
            }
        }

        private static bool IsResourceOrOre(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            return itemId.StartsWith("res_", StringComparison.OrdinalIgnoreCase)
                || itemId.StartsWith("ore_", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsLootableDefinition(ItemDefinition def)
        {
            if (def == null) return false;
            if (def.EquipSlot == EquipmentSlot.Backpack) return false;
            if (BossUniqueItemRules.IsBossExclusive(def)) return false;
            if (HistoricalItemRules.IsHistorical(def)) return false;
            if (HistoricalItemRules.IsPet(def)) return false;
            if (def.IsStoryBound || def.IsSellProtected) return false;
            return true;
        }

        private static string PickGemId(int tier, DeterministicSplitMix64 rng)
        {
            int clamped = Math.Max(1, Math.Min(GemSocketCatalog.TierCount, tier));
            var family = (GemFamily)rng.NextInt(GemSocketCatalog.FamilyCount);
            return GemSocketCatalog.BuildGemId(family, clamped);
        }

        private static string PickEligibleEquipmentId(
            int targetTier,
            DeterministicSplitMix64 rng,
            EquipmentRarityTier maxRarity = EquipmentRarityTier.Unique,
            HashSet<string> excludeIds = null)
        {
            int startTier = Math.Max(1, Math.Min(6, targetTier));
            for (int tier = startTier; tier >= 1; tier--)
            {
                var rawPool = SixTierLootAndShopCatalog.GetEquipmentIdsForTier(tier, includeHeroBoundUniques: false);
                if (rawPool == null || rawPool.Count == 0) continue;

                var filtered = new List<string>(rawPool.Count);
                for (int i = 0; i < rawPool.Count; i++)
                {
                    string id = rawPool[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    if (excludeIds != null && excludeIds.Contains(id)) continue;
                    var def = ItemCatalog.Get(id);
                    if (!IsLootableDefinition(def)) continue;
                    if (def.Category != ItemCategory.Equipment) continue;
                    if (def.RarityTier > maxRarity) continue;
                    filtered.Add(def.Id);
                }

                if (filtered.Count == 0 && excludeIds != null && excludeIds.Count > 0)
                {
                    for (int i = 0; i < rawPool.Count; i++)
                    {
                        string id = rawPool[i];
                        if (string.IsNullOrEmpty(id)) continue;
                        var def = ItemCatalog.Get(id);
                        if (!IsLootableDefinition(def)) continue;
                        if (def.Category != ItemCategory.Equipment) continue;
                        if (def.RarityTier > maxRarity) continue;
                        filtered.Add(def.Id);
                    }
                }

                if (filtered.Count > 0)
                {
                    filtered.Sort(StringComparer.Ordinal);
                    return filtered[rng.NextInt(filtered.Count)];
                }
            }
            return null;
        }

        private static string MapCategorySlug(ItemDefinition def)
        {
            if (def == null) return "";
            if (!string.IsNullOrEmpty(def.Id) && def.Id.StartsWith("gem_", StringComparison.OrdinalIgnoreCase))
                return "gem";
            switch (def.Category)
            {
                case ItemCategory.Equipment: return "equipment";
                case ItemCategory.Consumable: return "consumable";
                case ItemCategory.Ore: return "material";
                default: return def.Category.ToString().ToLowerInvariant();
            }
        }

        private static bool TryAddValidatedItem(List<SquadLootItemEntry> items, string itemId, int quantity, string sourceTag)
        {
            if (items == null || string.IsNullOrWhiteSpace(itemId) || quantity <= 0) return false;
            var def = ItemCatalog.Get(itemId);
            if (!IsLootableDefinition(def)) return false;

            string category = MapCategorySlug(def);
            if (def.Category != ItemCategory.Equipment)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var existing = items[i];
                    if (existing != null
                        && string.Equals(existing.ItemId, def.Id, StringComparison.OrdinalIgnoreCase)
                        && existing.Quality == ItemQuality.Normal)
                    {
                        long merged = (long)existing.Quantity + quantity;
                        existing.Quantity = merged > int.MaxValue ? int.MaxValue : (int)merged;
                        return true;
                    }
                }
            }

            items.Add(new SquadLootItemEntry
            {
                ItemId = def.Id,
                Quantity = quantity,
                Quality = ItemQuality.Normal,
                Rarity = def.RarityTier,
                Category = category,
                SourceTag = sourceTag ?? "",
                AddedCount = 0,
                OverflowedCount = 0,
                IsProtected = false
            });
            return true;
        }

        private static void AddSingleBreakdownRow(
            List<SquadRewardBreakdownRow> rows,
            string labelKey,
            int sob,
            int met,
            int min,
            int org,
            int dust)
        {
            if (sob <= 0 && met <= 0 && min <= 0 && org <= 0 && dust <= 0) return;
            rows.Add(new SquadRewardBreakdownRow
            {
                LabelKey = labelKey,
                Sovereigns = sob,
                Metals = met,
                Minerals = min,
                Organic = org,
                CrystalDust = dust
            });
        }

        private static void BuildFirstClearBreakdown(
            List<SquadRewardBreakdownRow> rows,
            int rarityMult,
            int danger,
            int creeps,
            int relays,
            int generals,
            int troops,
            int targetSob,
            int targetMet,
            int targetMin,
            int targetOrg,
            int targetDust)
        {
            int cCreeps = Math.Min(500, Math.Max(0, creeps));
            int cRelays = Math.Min(20, Math.Max(0, relays));
            int cGenerals = Math.Min(10, Math.Max(0, generals));
            int cTroops = Math.Min(200, Math.Max(0, troops));

            int remSob = Math.Max(0, targetSob);
            int remMet = Math.Max(0, targetMet);
            int remMin = Math.Max(0, targetMin);
            int remOrg = Math.Max(0, targetOrg);
            int remDust = Math.Max(0, targetDust);

            AppendClampedRow(rows, "end.brk_base",
                180 * rarityMult + 120 * danger,
                10 + rarityMult * 6,
                8 + rarityMult * 5,
                6 + rarityMult * 4 + cTroops / 10,
                25 + rarityMult * 20 + danger * 10,
                ref remSob, ref remMet, ref remMin, ref remOrg, ref remDust);

            AppendClampedRow(rows, "end.brk_relays",
                cRelays * 35,
                0,
                cRelays * 3,
                0,
                0,
                ref remSob, ref remMet, ref remMin, ref remOrg, ref remDust);

            AppendClampedRow(rows, "end.brk_generals",
                cGenerals * 120,
                cGenerals * 4,
                cGenerals * 3,
                0,
                cGenerals * 25,
                ref remSob, ref remMet, ref remMin, ref remOrg, ref remDust);

            AppendClampedRow(rows, "end.brk_creeps",
                Math.Min(200, cCreeps) * 4,
                cCreeps / 8,
                0,
                0,
                0,
                ref remSob, ref remMet, ref remMin, ref remOrg, ref remDust);

            // Restante exato (ex.: bonus de primeiro dominio ou ajustes de servidor) para somar 100% com report.Reward*.
            AddSingleBreakdownRow(rows, "end.brk_first_clear", remSob, remMet, remMin, remOrg, remDust);
        }

        private static void AppendClampedRow(
            List<SquadRewardBreakdownRow> rows,
            string labelKey,
            int wantSob,
            int wantMet,
            int wantMin,
            int wantOrg,
            int wantDust,
            ref int remSob,
            ref int remMet,
            ref int remMin,
            ref int remOrg,
            ref int remDust)
        {
            int s = Math.Min(remSob, Math.Max(0, wantSob));
            int m = Math.Min(remMet, Math.Max(0, wantMet));
            int n = Math.Min(remMin, Math.Max(0, wantMin));
            int o = Math.Min(remOrg, Math.Max(0, wantOrg));
            int d = Math.Min(remDust, Math.Max(0, wantDust));
            if (s == 0 && m == 0 && n == 0 && o == 0 && d == 0) return;

            remSob -= s;
            remMet -= m;
            remMin -= n;
            remOrg -= o;
            remDust -= d;

            rows.Add(new SquadRewardBreakdownRow
            {
                LabelKey = labelKey,
                Sovereigns = s,
                Metals = m,
                Minerals = n,
                Organic = o,
                CrystalDust = d
            });
        }
    }
}
