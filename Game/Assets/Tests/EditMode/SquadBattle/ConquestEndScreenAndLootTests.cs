using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Pure-Core EditMode test and source-guard suite for Planetary Conquest Victory/Defeat/Draw/Surrender
    /// end screens, deterministic C#/JS loot parity, rank/XP/JP/breakdown invariants, EndScreen 7-language
    /// localization hygiene, and Presentation/Backend anti-farm + cursor + visual guards.
    /// Zero engine, editor, presentation, or backend assembly references.
    /// </summary>
    public sealed class ConquestEndScreenAndLootTests
    {
        private static readonly GameLanguage[] AllSevenLanguages =
        {
            GameLanguage.EN,
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.CH,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR
        };

        private static readonly string[] CoreElevenPlanets =
        {
            "planet_terra_verde",
            "planet_khar_dun",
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

        private static readonly Regex PlaceholderRx = new Regex(@"\{(\d+)\}", RegexOptions.Compiled);
        private static readonly Regex AddKeyRx = new Regex(@"Add\(\s*d\s*,\s*""([^""]+)""", RegexOptions.Compiled);
        private static readonly Regex HexCallRx = new Regex(@"Hex\(\s*0x([0-9a-fA-F]{6})(?:\s*,\s*([0-9.]+)f?)?\s*\)", RegexOptions.Compiled);
        private static readonly Regex ColorCallRx = new Regex(@"new\s+Color\(\s*([0-9.]+)f?\s*,\s*([0-9.]+)f?\s*,\s*([0-9.]+)f?(?:\s*,\s*([0-9.]+)f?)?\s*\)", RegexOptions.Compiled);
        private static readonly Regex MetaTextureTypeRx = new Regex(@"^\s*textureType:\s*(-?\d+)\s*$", RegexOptions.Multiline | RegexOptions.Compiled);
        private static readonly Regex MetaGuidRx = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline | RegexOptions.Compiled);

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts")))
                    return dir;
                if (Directory.Exists(Path.Combine(dir, "Assets", "Scripts")))
                    return Directory.GetParent(dir)?.FullName ?? dir;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static string ToAbsPath(string relativePath)
        {
            return Path.Combine(ResolveRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadRepoText(string relativePath)
        {
            string full = ToAbsPath(relativePath);
            Assert.IsTrue(File.Exists(full), $"Expected file missing: {relativePath}");
            return File.ReadAllText(full, Encoding.UTF8);
        }

        private static string StripCSharpCommentsPreserveStrings(string source)
        {
            var sb = new StringBuilder(source.Length);
            int n = source.Length;
            int i = 0;
            while (i < n)
            {
                char c = source[i];
                char next = i + 1 < n ? source[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < n && source[i] != '\n')
                        i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n')
                            sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    sb.Append(c);
                    sb.Append(next);
                    i += 2;
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (sc == '"')
                        {
                            if (i < n && source[i] == '"')
                            {
                                sb.Append(source[i]);
                                i++;
                            }
                            else
                            {
                                break;
                            }
                        }
                    }
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (sc == '\\' && i < n)
                        {
                            sb.Append(source[i]);
                            i++;
                            continue;
                        }
                        if (sc == quote)
                            break;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static string ExtractMethodBody(string code, string signaturePattern, string label)
        {
            Match m = Regex.Match(code, signaturePattern, RegexOptions.Multiline);
            Assert.IsTrue(m.Success, $"{label}: method signature not found ({signaturePattern}).");
            int openIdx = code.IndexOf('{', m.Index);
            Assert.GreaterOrEqual(openIdx, 0, $"{label}: opening brace not found after signature.");

            int depth = 0;
            for (int i = openIdx; i < code.Length; i++)
            {
                char ch = code[i];
                if (ch == '"' || ch == '\'')
                {
                    char q = ch;
                    bool verbatim = i > 0 && code[i - 1] == '@' && q == '"';
                    i++;
                    while (i < code.Length)
                    {
                        if (!verbatim && code[i] == '\\')
                        {
                            i += 2;
                            continue;
                        }
                        if (code[i] == q)
                        {
                            if (verbatim && i + 1 < code.Length && code[i + 1] == '"')
                            {
                                i += 2;
                                continue;
                            }
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(openIdx, i - openIdx + 1);
                }
            }

            Assert.Fail($"{label}: unbalanced braces while extracting method body.");
            return string.Empty;
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static bool IsArabicPresentationForm(int cp)
        {
            return (cp >= 0xFB50 && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF);
        }

        private static HashSet<string> ExtractPlaceholders(string text)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return set;
            foreach (Match m in PlaceholderRx.Matches(text))
                set.Add(m.Groups[1].Value);
            return set;
        }

        private static void AssertNoForbiddenUnicodeOrApf(string text, string label)
        {
            var hits = new List<string>();
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.ConvertToUtf32(text, i);
                if (char.IsSurrogatePair(text, i))
                    i++;
                if (IsForbiddenIconCodePoint(cp) || IsArabicPresentationForm(cp))
                    hits.Add($"U+{cp:X4}@{i}");
            }
            Assert.IsEmpty(hits, $"{label}: forbidden Unicode icons or APF found: {string.Join(", ", hits)}");
        }

        private static void AssertItemAllowedInConquestLoot(string itemId, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(itemId), $"{context}: rolled empty itemId.");
            ItemDefinition def = ItemCatalog.Get(itemId);
            Assert.IsNotNull(def, $"{context}: item '{itemId}' not found in ItemCatalog.");
            Assert.AreNotEqual(EquipmentSlot.Backpack, def.EquipSlot, $"{context}: Backpack item '{itemId}' forbidden in Conquest loot.");
            Assert.IsFalse(BossUniqueItemRules.IsBossExclusive(def), $"{context}: BossUnique item '{itemId}' forbidden in Conquest loot.");
            Assert.IsFalse(HistoricalItemRules.IsHistorical(def), $"{context}: Historical item '{itemId}' forbidden in Conquest loot.");
            Assert.IsFalse(HistoricalItemRules.IsPet(def), $"{context}: Pet item '{itemId}' forbidden in Conquest loot.");
            Assert.IsFalse(def.IsStoryBound, $"{context}: Story-bound item '{itemId}' forbidden in Conquest loot.");
            Assert.IsFalse(def.IsSellProtected, $"{context}: Sell-protected item '{itemId}' forbidden in Conquest loot.");
        }

        private static void AssertBreakdownSumsToReport(SquadMatchLootBundle bundle, SquadMatchReport report, string context)
        {
            int sumSob = 0;
            int sumMet = 0;
            int sumMin = 0;
            int sumOrg = 0;
            int sumDust = 0;

            Assert.IsNotNull(bundle.Breakdown, $"{context}: Breakdown list is null.");
            foreach (SquadRewardBreakdownRow row in bundle.Breakdown)
            {
                Assert.IsNotNull(row, $"{context}: null breakdown row.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(row.LabelKey), $"{context}: breakdown row missing LabelKey.");
                Assert.GreaterOrEqual(row.Sovereigns, 0, $"{context}: negative Sovereigns in {row.LabelKey}.");
                Assert.GreaterOrEqual(row.Metals, 0, $"{context}: negative Metals in {row.LabelKey}.");
                Assert.GreaterOrEqual(row.Minerals, 0, $"{context}: negative Minerals in {row.LabelKey}.");
                Assert.GreaterOrEqual(row.Organic, 0, $"{context}: negative Organic in {row.LabelKey}.");
                Assert.GreaterOrEqual(row.CrystalDust, 0, $"{context}: negative CrystalDust in {row.LabelKey}.");

                sumSob += row.Sovereigns;
                sumMet += row.Metals;
                sumMin += row.Minerals;
                sumOrg += row.Organic;
                sumDust += row.CrystalDust;
            }

            Assert.AreEqual(Math.Max(0, report.RewardSovereigns), sumSob, $"{context}: breakdown Sovereigns mismatch.");
            Assert.AreEqual(Math.Max(0, report.RewardMetals), sumMet, $"{context}: breakdown Metals mismatch.");
            Assert.AreEqual(Math.Max(0, report.RewardMinerals), sumMin, $"{context}: breakdown Minerals mismatch.");
            Assert.AreEqual(Math.Max(0, report.RewardOrganic), sumOrg, $"{context}: breakdown Organic mismatch.");
            Assert.AreEqual(Math.Max(0, report.RewardCrystalDust), sumDust, $"{context}: breakdown CrystalDust mismatch.");
        }

        private static SquadMatchReport CreateReport(
            bool victory,
            bool isDraw = false,
            bool isSurrender = false,
            float duration = 300f,
            string planetId = "planet_terra_verde",
            int kills = 18,
            int losses = 4,
            int troops = 14,
            int creeps = 12,
            int generals = 1,
            int relaysCap = 2,
            int relaysHeld = 2,
            int sob = 741,
            int met = 27,
            int min = 28,
            int org = 13,
            int dust = 105)
        {
            return new SquadMatchReport
            {
                Victory = victory,
                IsDraw = isDraw,
                IsSurrender = isSurrender,
                DurationSeconds = duration,
                PlanetId = planetId,
                PlanetNamePt = "Terra Verde",
                Kills = kills,
                Losses = losses,
                TroopsTrained = troops,
                CreepsKilled = creeps,
                GeneralsDefeated = generals,
                RelaysCaptured = relaysCap,
                RelaysHeldAtEnd = relaysHeld,
                RewardSovereigns = sob,
                RewardMetals = met,
                RewardMinerals = min,
                RewardOrganic = org,
                RewardCrystalDust = dust
            };
        }

        private static SquadMatchTelemetry CreateTelemetry(
            float duration = 300f,
            string planetId = "planet_terra_verde",
            int dangerLevel = 1,
            int planetTier = 1,
            PlanetRarity rarity = PlanetRarity.Common,
            int kills = 18,
            int losses = 4,
            int troops = 14,
            int creeps = 12,
            int camps = 2,
            int generals = 1,
            int relaysCap = 2,
            int relaysHeld = 2,
            int structures = 4,
            int econ = 1500)
        {
            return new SquadMatchTelemetry
            {
                DurationSeconds = duration,
                PlanetId = planetId,
                PlanetNamePt = "Terra Verde",
                DangerLevel = dangerLevel,
                PlanetTier = planetTier,
                Rarity = rarity,
                Kills = kills,
                Losses = losses,
                TroopsTrained = troops,
                CreepsKilled = creeps,
                CampsCleared = camps,
                GeneralsDefeated = generals,
                RelaysCaptured = relaysCap,
                RelaysHeldAtEnd = relaysHeld,
                StructuresBuilt = structures,
                PeakSupplyUsed = 48,
                WavesDispatched = 6,
                MineralsGathered = econ / 3,
                MetalsGathered = econ / 3,
                OrganicGathered = econ - 2 * (econ / 3)
            };
        }

        private static void AssertBundleItemsEqual(SquadMatchLootBundle a, SquadMatchLootBundle b, string context)
        {
            Assert.AreEqual(a.Rank, b.Rank, $"{context}: Rank mismatch.");
            Assert.AreEqual(a.RankScore, b.RankScore, $"{context}: RankScore mismatch.");
            Assert.AreEqual(a.Stars, b.Stars, $"{context}: Stars mismatch.");
            Assert.AreEqual(a.HeroXpAwarded, b.HeroXpAwarded, $"{context}: HeroXpAwarded mismatch.");
            Assert.AreEqual(a.HeroJpAwarded, b.HeroJpAwarded, $"{context}: HeroJpAwarded mismatch.");
            Assert.AreEqual(a.SeedHigh, b.SeedHigh, $"{context}: SeedHigh mismatch.");
            Assert.AreEqual(a.SeedLow, b.SeedLow, $"{context}: SeedLow mismatch.");
            Assert.AreEqual(a.SuppressedReason, b.SuppressedReason, $"{context}: SuppressedReason mismatch.");
            Assert.AreEqual(a.Items.Count, b.Items.Count, $"{context}: Item count mismatch.");
            for (int i = 0; i < a.Items.Count; i++)
            {
                Assert.AreEqual(a.Items[i].ItemId, b.Items[i].ItemId, $"{context}: item[{i}].ItemId mismatch.");
                Assert.AreEqual(a.Items[i].Quantity, b.Items[i].Quantity, $"{context}: item[{i}].Quantity mismatch.");
                Assert.AreEqual(a.Items[i].Rarity, b.Items[i].Rarity, $"{context}: item[{i}].Rarity mismatch.");
                Assert.AreEqual(a.Items[i].Category, b.Items[i].Category, $"{context}: item[{i}].Category mismatch.");
                Assert.AreEqual(a.Items[i].SourceTag, b.Items[i].SourceTag, $"{context}: item[{i}].SourceTag mismatch.");
            }
        }

        // ---------------------------------------------------------------------
        // 1. SquadConquestLootCatalog: PRNG parity, Rank, Loot & Anti-Farm
        // ---------------------------------------------------------------------

        [Test]
        public void SquadConquestLootCatalog_Fnv1a64AndSplitMix64_MatchServerGoldenVectors()
        {
            // Golden vectors produced independently by Server/planet_conquest_loot.mjs (BigInt).
            var jsVectors = new (string key, ulong seed, ulong u0, ulong u1, double unit2)[]
            {
                (
                    "battle-001|planet_terra_verde|victory|320|18|14|1|3",
                    0xdf7efef747280adcUL,
                    0xb9429e9f543b13f0UL,
                    0xc45e03fc7b831330UL,
                    0.2390661648644040
                ),
                (
                    "battle-002|planet_anu_core|victory|410|32|25|2|4",
                    0x9dff307e516e0e4cUL,
                    0xbdfe97d92303f9e1UL,
                    0xa9bcf6154cfa8ca7UL,
                    0.5571761762127490
                ),
                (
                    "battle-003|planet_vulcan|defeat|95|4|6|0|1",
                    0x26533ad86dbdb7c5UL,
                    0x0d5d0b7a4331c8f4UL,
                    0x74f3af958524d514UL,
                    0.5241713934389290
                )
            };

            foreach (var v in jsVectors)
            {
                ulong seed = SquadConquestLootCatalog.Fnv1a64(v.key);
                Assert.AreEqual(v.seed, seed, $"Fnv1a64 mismatch for JS vector '{v.key}'.");

                var rng = new DeterministicSplitMix64(seed);
                ulong u0 = rng.NextU64();
                ulong u1 = rng.NextU64();
                double unit2 = rng.NextUnit();

                Assert.AreEqual(v.u0, u0, $"SplitMix64 u0 mismatch for '{v.key}'.");
                Assert.AreEqual(v.u1, u1, $"SplitMix64 u1 mismatch for '{v.key}'.");
                Assert.AreEqual(v.unit2, unit2, 1e-12, $"SplitMix64 unit2 mismatch for '{v.key}'.");
            }

            // Cross-verified C# -> JS parity vectors.
            var csVectors = new (string key, ulong seed, ulong u0, double unit2)[]
            {
                ("b1|planet_terra_verde|victory|300|10|5|1|1", 12271422278136121261UL, 16747104677141625989UL, 0.9336229600808035),
                ("battle-42|planet_anu_core|victory|420|30|18|2|2", 13638768960533515387UL, 10615560129210746344UL, 0.9728994030261202),
                ("defeat-9|planet_oceania|defeat|90|4|2|0|0", 10064960019952418151UL, 3665566799864575646UL, 0.5071273952038166)
            };

            foreach (var v in csVectors)
            {
                ulong seed = SquadConquestLootCatalog.Fnv1a64(v.key);
                Assert.AreEqual(v.seed, seed, $"Fnv1a64 mismatch for CS/JS vector '{v.key}'.");

                var rng = new DeterministicSplitMix64(seed);
                Assert.AreEqual(v.u0, rng.NextU64(), $"SplitMix64 u0 mismatch for '{v.key}'.");
                Assert.AreEqual(v.unit2, rng.NextUnit(), 1e-12, $"SplitMix64 unit2 mismatch for '{v.key}'.");
            }

            Assert.AreEqual(
                "battle-001|planet_terra_verde|victory|320|18|14|1|3",
                SquadConquestLootCatalog.BuildSeedKey("battle-001", "PLANET_TERRA_VERDE", SquadMatchOutcomeKind.Victory, 320, 18, 14, 1, 3));
            Assert.AreEqual(
                "local|unknown|defeat|0|0|0|0|0",
                SquadConquestLootCatalog.BuildSeedKey(" ", null, SquadMatchOutcomeKind.Defeat, -5, -1, -2, -3, -4));

            // Confirm Server/planet_conquest_loot.mjs mirrors the exact constants and pools.
            string serverLootJs = ReadRepoText("Server/planet_conquest_loot.mjs");
            StringAssert.Contains("MIN_DEFEAT_SALVAGE_SECONDS = 15", serverLootJs);
            StringAssert.Contains("RANK_SCORE_S = 820", serverLootJs);
            StringAssert.Contains("RANK_SCORE_A = 650", serverLootJs);
            StringAssert.Contains("RANK_SCORE_B = 480", serverLootJs);
            StringAssert.Contains("RANK_SCORE_C = 300", serverLootJs);
            foreach (string id in SquadConquestLootCatalog.SalvagePool
                .Concat(SquadConquestLootCatalog.RepeatSupplyPool)
                .Concat(SquadConquestLootCatalog.ElixirPool)
                .Concat(SquadConquestLootCatalog.BattlefieldSupplyPool)
                .Distinct(StringComparer.Ordinal))
            {
                StringAssert.Contains($"'{id}'", serverLootJs, $"Server/planet_conquest_loot.mjs missing pool item '{id}'.");
            }

            // Confirm all 11 core planet primary tiers resolve in [1..6].
            foreach (string planetId in CoreElevenPlanets)
            {
                int expected = SixTierLootAndShopCatalog.GetPlanetPrimaryTier(planetId);
                int actual = SquadConquestLootCatalog.ResolveLootTier(planetId, 0, 1);
                Assert.AreEqual(expected, actual, $"ResolveLootTier mismatch for {planetId}.");
            }
            Assert.AreEqual(1, SquadConquestLootCatalog.RankToEmblemTier(SquadMatchRank.D));
            Assert.AreEqual(2, SquadConquestLootCatalog.RankToEmblemTier(SquadMatchRank.C));
            Assert.AreEqual(3, SquadConquestLootCatalog.RankToEmblemTier(SquadMatchRank.B));
            Assert.AreEqual(4, SquadConquestLootCatalog.RankToEmblemTier(SquadMatchRank.A));
            Assert.AreEqual(5, SquadConquestLootCatalog.RankToEmblemTier(SquadMatchRank.S));
        }

        [Test]
        public void SquadConquestLootCatalog_ComputeBattleRank_AllGradesStarsAndNonWinCaps()
        {
            // Victory S (>= 820, 3 stars)
            var tS = CreateTelemetry(duration: 300f, kills: 35, losses: 5, troops: 20, creeps: 20, camps: 3, generals: 2, relaysCap: 3, relaysHeld: 2, structures: 6, econ: 6000);
            Assert.AreEqual(SquadMatchRank.S, SquadConquestLootCatalog.ComputeBattleRank(SquadMatchOutcomeKind.Victory, tS, out int sScore, out int sStars));
            Assert.GreaterOrEqual(sScore, SquadConquestLootCatalog.RankScoreS);
            Assert.AreEqual(3, sStars);

            // Victory A (650..819, 3 stars): 280+90+60+60+60+50+50+40 = 690
            var tA = CreateTelemetry(duration: 450f, kills: 15, losses: 5, troops: 5, creeps: 6, camps: 1, generals: 1, relaysCap: 1, relaysHeld: 1, structures: 2, econ: 1000);
            Assert.AreEqual(SquadMatchRank.A, SquadConquestLootCatalog.ComputeBattleRank(SquadMatchOutcomeKind.Victory, tA, out int aScore, out int aStars));
            Assert.GreaterOrEqual(aScore, SquadConquestLootCatalog.RankScoreA);
            Assert.Less(aScore, SquadConquestLootCatalog.RankScoreS);
            Assert.AreEqual(3, aStars);

            // Victory B (480..649, 2 stars)
            var tB = CreateTelemetry(duration: 500f, kills: 12, losses: 6, troops: 8, creeps: 6, camps: 1, generals: 0, relaysCap: 1, relaysHeld: 1, structures: 2, econ: 500);
            Assert.AreEqual(SquadMatchRank.B, SquadConquestLootCatalog.ComputeBattleRank(SquadMatchOutcomeKind.Victory, tB, out int bScore, out int bStars));
            Assert.GreaterOrEqual(bScore, SquadConquestLootCatalog.RankScoreB);
            Assert.Less(bScore, SquadConquestLootCatalog.RankScoreA);
            Assert.AreEqual(2, bStars);

            // Victory C (300..479, 1 star)
            var tC = CreateTelemetry(duration: 700f, kills: 2, losses: 5, troops: 2, creeps: 0, camps: 0, generals: 0, relaysCap: 0, relaysHeld: 0, structures: 0, econ: 0);
            Assert.AreEqual(SquadMatchRank.C, SquadConquestLootCatalog.ComputeBattleRank(SquadMatchOutcomeKind.Victory, tC, out int cScore, out int cStars));
            Assert.GreaterOrEqual(cScore, SquadConquestLootCatalog.RankScoreC);
            Assert.Less(cScore, SquadConquestLootCatalog.RankScoreB);
            Assert.AreEqual(1, cStars);

            // Victory D (< 300, 1 star)
            var tD = CreateTelemetry(duration: 1200f, kills: 0, losses: 0, troops: 0, creeps: 0, camps: 0, generals: 0, relaysCap: 0, relaysHeld: 0, structures: 0, econ: 0);
            Assert.AreEqual(SquadMatchRank.D, SquadConquestLootCatalog.ComputeBattleRank(SquadMatchOutcomeKind.Victory, tD, out int dScore, out int dStars));
            Assert.Less(dScore, SquadConquestLootCatalog.RankScoreC);
            Assert.AreEqual(1, dStars);

            // Defeat fierce defense (>= 15s, huge telemetry) -> capped at C / 420 / 0 stars
            Assert.AreEqual(SquadMatchRank.C, SquadConquestLootCatalog.ComputeBattleRank(SquadMatchOutcomeKind.Defeat, tS, out int defCScore, out int defCStars));
            Assert.LessOrEqual(defCScore, 420);
            Assert.GreaterOrEqual(defCScore, SquadConquestLootCatalog.RankScoreC);
            Assert.AreEqual(0, defCStars);

            // Defeat short (< 15s) -> capped at D / 120 / 0 stars
            var tShortDefeat = CreateTelemetry(duration: 10f, kills: 35, losses: 5, troops: 20, creeps: 20, camps: 3, generals: 2, relaysCap: 3, relaysHeld: 2, structures: 6, econ: 6000);
            Assert.AreEqual(SquadMatchRank.D, SquadConquestLootCatalog.ComputeBattleRank(SquadMatchOutcomeKind.Defeat, tShortDefeat, out int defDScore, out int defDStars));
            Assert.LessOrEqual(defDScore, 120);
            Assert.AreEqual(0, defDStars);

            // Draw and Surrender -> D / 0 / 0 stars
            Assert.AreEqual(SquadMatchRank.D, SquadConquestLootCatalog.ComputeBattleRank(SquadMatchOutcomeKind.Draw, tS, out int drawScore, out int drawStars));
            Assert.AreEqual(0, drawScore);
            Assert.AreEqual(0, drawStars);

            Assert.AreEqual(SquadMatchRank.D, SquadConquestLootCatalog.ComputeBattleRank(SquadMatchOutcomeKind.Surrender, tS, out int surrScore, out int surrStars));
            Assert.AreEqual(0, surrScore);
            Assert.AreEqual(0, surrStars);
        }

        [Test]
        public void SquadConquestLootCatalog_RollBattleLoot_FirstClearRepeatSiegeDefeatDrawSurrenderAndDeterminism()
        {
            // 1. First Clear guarantees equipment + gem/supply/elixir + XP/JP + exact breakdown sum
            var fcReport = CreateReport(victory: true, duration: 310f, planetId: "planet_duna", kills: 26, losses: 4, troops: 16, creeps: 15, generals: 2, relaysCap: 2, relaysHeld: 2, sob: 2450, met: 90, min: 85, org: 50, dust: 340);
            var fcTel = CreateTelemetry(duration: 310f, planetId: "planet_duna", dangerLevel: 4, planetTier: 4, rarity: PlanetRarity.Rare, kills: 26, losses: 4, troops: 16, creeps: 15, camps: 2, generals: 2, relaysCap: 2, relaysHeld: 2, structures: 5, econ: 3000);
            var fcBundle = SquadConquestLootCatalog.RollBattleLoot(
                fcReport, fcTel, isFirstClear: true, isRepeatSkirmish: false, isSiegeDefense: false, isSkirmishOnly: false,
                defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "fc-duna-001", siegeStrength: 1);

            Assert.IsTrue(fcBundle.IsFirstClear);
            Assert.IsTrue(fcBundle.HasRewards);
            Assert.IsTrue(fcBundle.HasLoot);
            Assert.AreEqual(SquadConquestLootCatalog.SuppressedNone, fcBundle.SuppressedReason);
            Assert.Greater(fcBundle.HeroXpAwarded, 0);
            Assert.Greater(fcBundle.HeroJpAwarded, 0);
            Assert.IsTrue(fcBundle.Items.Any(i => i.Category == "equipment" && i.SourceTag == "first_clear"), "First clear must guarantee equipment.");
            Assert.IsTrue(fcBundle.Items.Any(i => i.Category == "gem"), "First clear at tier >= 2 must guarantee a gem.");
            Assert.IsTrue(fcBundle.Items.Any(i => i.SourceTag == "general"), "First clear with generals defeated must emit general bounty.");
            Assert.IsTrue(fcBundle.Items.Any(i => i.Category == "material" || i.Category == "consumable"), "First clear must emit material/elixir supply.");
            AssertBreakdownSumsToReport(fcBundle, fcReport, "FirstClear-Normal");
            foreach (SquadLootItemEntry item in fcBundle.Items)
                AssertItemAllowedInConquestLoot(item.ItemId, "FirstClear");

            // Also verify clamped breakdown when server reward values are smaller than nominal formula rows
            var smallReport = CreateReport(victory: true, duration: 310f, planetId: "planet_duna", sob: 100, met: 5, min: 5, org: 2, dust: 10);
            var smallBundle = SquadConquestLootCatalog.RollBattleLoot(
                smallReport, fcTel, isFirstClear: true, isRepeatSkirmish: false, isSiegeDefense: false, isSkirmishOnly: false,
                defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "fc-small-001", siegeStrength: 1);
            AssertBreakdownSumsToReport(smallBundle, smallReport, "FirstClear-Clamped");

            // 2. Repeat skirmish caps (0.25x XP/JP, repeat wins precedence over firstClear, zero guaranteed high-tier gear, zero BossUnique)
            var repReport = CreateReport(victory: true, duration: 310f, planetId: "planet_duna", sob: 490, met: 18, min: 17, org: 10, dust: 68);
            var repBundle = SquadConquestLootCatalog.RollBattleLoot(
                repReport, fcTel, isFirstClear: true, isRepeatSkirmish: true, isSiegeDefense: false, isSkirmishOnly: false,
                defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "fc-duna-001", siegeStrength: 1);

            Assert.IsTrue(repBundle.IsRepeatSkirmish, "isRepeatSkirmish must take anti-farm precedence over isFirstClear.");
            Assert.IsFalse(repBundle.IsFirstClear);
            Assert.AreEqual(Math.Max(20, fcBundle.HeroXpAwarded / 4), repBundle.HeroXpAwarded);
            Assert.AreEqual(Math.Max(10, fcBundle.HeroJpAwarded / 4), repBundle.HeroJpAwarded);
            AssertBreakdownSumsToReport(repBundle, repReport, "RepeatSkirmish");
            Assert.AreEqual("end.brk_repeat_cap", repBundle.Breakdown[0].LabelKey);

            int repeatWithGear = 0;
            for (int i = 0; i < 60; i++)
            {
                var r = SquadConquestLootCatalog.RollBattleLoot(
                    repReport, fcTel, isFirstClear: false, isRepeatSkirmish: true, isSiegeDefense: false, isSkirmishOnly: false,
                    defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: $"rep-sweep-{i}", siegeStrength: 1);
                foreach (SquadLootItemEntry item in r.Items)
                {
                    AssertItemAllowedInConquestLoot(item.ItemId, $"Repeat[{i}]");
                    if (item.Category == "equipment")
                    {
                        repeatWithGear++;
                        Assert.LessOrEqual(item.Rarity, EquipmentRarityTier.Rare, $"Repeat gear exceeded Rare cap: {item.ItemId}");
                    }
                    if (item.Category == "gem")
                    {
                        Assert.IsTrue(item.ItemId.EndsWith("_t1", StringComparison.Ordinal) || item.ItemId.EndsWith("_t2", StringComparison.Ordinal),
                            $"Repeat gem exceeded T2 cap: {item.ItemId}");
                    }
                }
            }
            Assert.Less(repeatWithGear, 60, "Repeat skirmish must NOT guarantee equipment on every clear.");

            // 3. Siege defense loot scaling by siegeStrength (1..5)
            int prevSiegeXp = -1;
            int prevSiegeJp = -1;
            for (int str = 1; str <= 5; str++)
            {
                var siegeReport = CreateReport(victory: true, duration: 280f, planetId: "planet_cristal", sob: 540 + str * 54, met: 15, min: 15, org: 8, dust: 70 + str * 10);
                var siegeTel = CreateTelemetry(duration: 280f, planetId: "planet_cristal", dangerLevel: 3, planetTier: 3, rarity: PlanetRarity.Rare);
                var siegeBundle = SquadConquestLootCatalog.RollBattleLoot(
                    siegeReport, siegeTel, isFirstClear: false, isRepeatSkirmish: false, isSiegeDefense: true, isSkirmishOnly: false,
                    defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "siege-scale-fixed", siegeStrength: str);

                Assert.IsTrue(siegeBundle.IsSiegeDefense);
                Assert.Greater(siegeBundle.HeroXpAwarded, prevSiegeXp, $"Siege XP must increase at strength {str}.");
                Assert.Greater(siegeBundle.HeroJpAwarded, prevSiegeJp, $"Siege JP must increase at strength {str}.");
                prevSiegeXp = siegeBundle.HeroXpAwarded;
                prevSiegeJp = siegeBundle.HeroJpAwarded;

                Assert.IsTrue(siegeBundle.Items.Any(i => i.Category == "gem" && i.SourceTag == "siege"));
                if (str >= 2)
                    Assert.IsTrue(siegeBundle.Items.Any(i => i.Category == "equipment" && i.SourceTag == "siege"), $"Siege strength {str} must grant equipment.");
                AssertBreakdownSumsToReport(siegeBundle, siegeReport, $"Siege-{str}");
                foreach (SquadLootItemEntry item in siegeBundle.Items)
                    AssertItemAllowedInConquestLoot(item.ItemId, $"Siege-{str}");
            }

            // 4. Defeat salvage (>= 15s eligible vs < 15s / cooldown suppressed)
            var defReport = CreateReport(victory: false, duration: 45f, planetId: "planet_oceania", sob: 120, met: 2, min: 2, org: 1, dust: 5);
            var defTel = CreateTelemetry(duration: 45f, planetId: "planet_oceania", dangerLevel: 2, planetTier: 2);
            var defOk = SquadConquestLootCatalog.RollBattleLoot(
                defReport, defTel, isFirstClear: false, isRepeatSkirmish: false, isSiegeDefense: false, isSkirmishOnly: false,
                defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "def-ok-001");
            Assert.IsTrue(defOk.HasRewards);
            Assert.IsTrue(defOk.HasLoot);
            Assert.AreEqual(SquadConquestLootCatalog.SuppressedNone, defOk.SuppressedReason);
            Assert.AreEqual(1, defOk.Items.Count);
            Assert.AreEqual("salvage", defOk.Items[0].SourceTag);
            CollectionAssert.Contains(SquadConquestLootCatalog.SalvagePool, defOk.Items[0].ItemId);
            AssertItemAllowedInConquestLoot(defOk.Items[0].ItemId, "DefeatSalvage");
            Assert.Greater(defOk.HeroXpAwarded, 0);
            Assert.Greater(defOk.HeroJpAwarded, 0);
            AssertBreakdownSumsToReport(defOk, defReport, "DefeatSalvage");

            var fastReport = CreateReport(victory: false, duration: 10f, sob: 0, met: 0, min: 0, org: 0, dust: 0);
            var fastTel = CreateTelemetry(duration: 10f);
            var defTooFast = SquadConquestLootCatalog.RollBattleLoot(
                fastReport, fastTel, isFirstClear: false, isRepeatSkirmish: false, isSiegeDefense: false, isSkirmishOnly: false,
                defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "def-fast-001");
            Assert.IsFalse(defTooFast.HasRewards);
            Assert.IsFalse(defTooFast.HasLoot);
            Assert.AreEqual(SquadConquestLootCatalog.SuppressedTooFast, defTooFast.SuppressedReason);
            Assert.AreEqual(0, defTooFast.HeroXpAwarded);
            Assert.AreEqual(0, defTooFast.HeroJpAwarded);
            Assert.AreEqual(0, defTooFast.Items.Count);
            Assert.AreEqual(0, defTooFast.Breakdown.Count);
            Assert.AreEqual(0, defTooFast.TotalCurrencies);

            var defCooldown = SquadConquestLootCatalog.RollBattleLoot(
                defReport, defTel, isFirstClear: false, isRepeatSkirmish: false, isSiegeDefense: false, isSkirmishOnly: false,
                defeatSuppressed: true, suppressedReasonIfDefeat: SquadConquestLootCatalog.SuppressedCooldown, seedKey: "def-cd-001");
            Assert.IsFalse(defCooldown.HasRewards);
            Assert.IsFalse(defCooldown.HasLoot);
            Assert.AreEqual(SquadConquestLootCatalog.SuppressedCooldown, defCooldown.SuppressedReason);
            Assert.AreEqual(0, defCooldown.HeroXpAwarded);
            Assert.AreEqual(0, defCooldown.HeroJpAwarded);
            Assert.AreEqual(0, defCooldown.Items.Count);
            Assert.AreEqual(0, defCooldown.Breakdown.Count);

            // 5. Draw and Surrender = ZERO currency, ZERO XP, ZERO JP, ZERO items!
            var drawReport = CreateReport(victory: false, isDraw: true, duration: 300f, sob: 999, met: 99, min: 99, org: 99, dust: 99);
            var drawBundle = SquadConquestLootCatalog.RollBattleLoot(
                drawReport, fcTel, isFirstClear: true, isRepeatSkirmish: false, isSiegeDefense: true, isSkirmishOnly: false,
                defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "draw-001");
            Assert.AreEqual(SquadMatchOutcomeKind.Draw, drawBundle.Outcome);
            Assert.IsFalse(drawBundle.HasRewards);
            Assert.IsFalse(drawBundle.HasLoot);
            Assert.AreEqual(SquadConquestLootCatalog.SuppressedDraw, drawBundle.SuppressedReason);
            Assert.AreEqual(0, drawBundle.HeroXpAwarded);
            Assert.AreEqual(0, drawBundle.HeroJpAwarded);
            Assert.AreEqual(0, drawBundle.Items.Count);
            Assert.AreEqual(0, drawBundle.Breakdown.Count);
            Assert.AreEqual(0, drawBundle.TotalCurrencies);
            Assert.AreEqual(0, drawBundle.Stars);

            var surrReport = CreateReport(victory: false, isSurrender: true, duration: 300f, sob: 999, met: 99, min: 99, org: 99, dust: 99);
            var surrBundle = SquadConquestLootCatalog.RollBattleLoot(
                surrReport, fcTel, isFirstClear: true, isRepeatSkirmish: false, isSiegeDefense: true, isSkirmishOnly: false,
                defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "surr-001");
            Assert.AreEqual(SquadMatchOutcomeKind.Surrender, surrBundle.Outcome);
            Assert.IsFalse(surrBundle.HasRewards);
            Assert.IsFalse(surrBundle.HasLoot);
            Assert.AreEqual(SquadConquestLootCatalog.SuppressedSurrender, surrBundle.SuppressedReason);
            Assert.AreEqual(0, surrBundle.HeroXpAwarded);
            Assert.AreEqual(0, surrBundle.HeroJpAwarded);
            Assert.AreEqual(0, surrBundle.Items.Count);
            Assert.AreEqual(0, surrBundle.Breakdown.Count);
            Assert.AreEqual(0, surrBundle.TotalCurrencies);
            Assert.AreEqual(0, surrBundle.Stars);

            // 6. Pure skirmish victory
            var skReport = CreateReport(victory: true, duration: 240f, sob: 200, met: 10, min: 10, org: 5, dust: 25);
            var skBundle = SquadConquestLootCatalog.RollBattleLoot(
                skReport, CreateTelemetry(duration: 240f), isFirstClear: false, isRepeatSkirmish: false, isSiegeDefense: false, isSkirmishOnly: true,
                defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "sk-001");
            Assert.IsTrue(skBundle.IsSkirmishOnly);
            Assert.IsTrue(skBundle.HasLoot);
            AssertBreakdownSumsToReport(skBundle, skReport, "Skirmish");

            // 7. Determinism (same seedKey -> identical; distinct seedKeys vary)
            var fcCopy = SquadConquestLootCatalog.RollBattleLoot(
                fcReport, fcTel, isFirstClear: true, isRepeatSkirmish: false, isSiegeDefense: false, isSkirmishOnly: false,
                defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: "fc-duna-001", siegeStrength: 1);
            AssertBundleItemsEqual(fcBundle, fcCopy, "Determinism");

            var distinctItemSigs = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < 20; i++)
            {
                var r = SquadConquestLootCatalog.RollBattleLoot(
                    fcReport, fcTel, isFirstClear: true, isRepeatSkirmish: false, isSiegeDefense: false, isSkirmishOnly: false,
                    defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: $"vary-seed-{i}", siegeStrength: 1);
                distinctItemSigs.Add(string.Join(",", r.Items.Select(x => $"{x.ItemId}:{x.Quantity}:{x.SourceTag}")));
            }
            Assert.Greater(distinctItemSigs.Count, 1, "Distinct seedKeys must vary loot rolls.");
        }

        [Test]
        public void SquadConquestLootCatalog_AllPoolsAndPlanetSweep_EveryItemValidAndUnprotected()
        {
            foreach (string id in SquadConquestLootCatalog.SalvagePool)
                AssertItemAllowedInConquestLoot(id, "SalvagePool");
            foreach (string id in SquadConquestLootCatalog.RepeatSupplyPool)
                AssertItemAllowedInConquestLoot(id, "RepeatSupplyPool");
            foreach (string id in SquadConquestLootCatalog.ElixirPool)
                AssertItemAllowedInConquestLoot(id, "ElixirPool");
            foreach (string id in SquadConquestLootCatalog.BattlefieldSupplyPool)
                AssertItemAllowedInConquestLoot(id, "BattlefieldSupplyPool");

            for (int p = 0; p < CoreElevenPlanets.Length; p++)
            {
                string planetId = CoreElevenPlanets[p];
                int tier = SixTierLootAndShopCatalog.GetPlanetPrimaryTier(planetId);
                var report = CreateReport(victory: true, planetId: planetId, generals: 2, sob: 1500, met: 50, min: 50, org: 25, dust: 200);
                var tel = CreateTelemetry(planetId: planetId, dangerLevel: tier, planetTier: tier, rarity: tier >= 5 ? PlanetRarity.Legendary : (tier >= 3 ? PlanetRarity.Rare : PlanetRarity.Common), generals: 2);

                for (int seedIdx = 0; seedIdx < 5; seedIdx++)
                {
                    var bundle = SquadConquestLootCatalog.RollBattleLoot(
                        report, tel, isFirstClear: true, isRepeatSkirmish: false, isSiegeDefense: false, isSkirmishOnly: false,
                        defeatSuppressed: false, suppressedReasonIfDefeat: null, seedKey: $"sweep|{planetId}|{seedIdx}");
                    Assert.IsTrue(bundle.Items.Count >= 2, $"Expected >= 2 items on first clear of {planetId}.");
                    foreach (SquadLootItemEntry item in bundle.Items)
                        AssertItemAllowedInConquestLoot(item.ItemId, $"{planetId}[{seedIdx}]");
                }
            }
        }

        // ---------------------------------------------------------------------
        // 2. ConquestLocalization.EndScreen.cs: 7-lang parity & hygiene
        // ---------------------------------------------------------------------

        [Test]
        public void ConquestLocalization_EndScreen_AllKeysHave7LangsNoDupesPlaceholderParityAndZeroForbiddenUnicode()
        {
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (string rel in new[]
            {
                "Game/Assets/Scripts/Core/SquadBattle/ConquestLocalization.cs",
                "Game/Assets/Scripts/Core/SquadBattle/ConquestLocalization.Extended.cs"
            })
            {
                string src = ReadRepoText(rel);
                foreach (Match m in AddKeyRx.Matches(src))
                    Assert.IsTrue(seenKeys.Add(m.Groups[1].Value), $"Duplicate key before EndScreen: {m.Groups[1].Value} in {rel}");
            }

            string endScreenSrc = ReadRepoText("Game/Assets/Scripts/Core/SquadBattle/ConquestLocalization.EndScreen.cs");
            AssertNoForbiddenUnicodeOrApf(endScreenSrc, "ConquestLocalization.EndScreen.cs");

            var endScreenKeys = new List<string>();
            foreach (Match m in AddKeyRx.Matches(endScreenSrc))
            {
                string key = m.Groups[1].Value;
                Assert.IsTrue(seenKeys.Add(key), $"Duplicate ConquestLocalization key in EndScreen: '{key}'.");
                endScreenKeys.Add(key);
            }

            Assert.GreaterOrEqual(endScreenKeys.Count, 70, $"Expected >= 70 EndScreen keys, found {endScreenKeys.Count}.");

            foreach (string key in endScreenKeys)
            {
                string en = ConquestLocalization.Get(GameLanguage.EN, key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(en), $"Empty EN text for '{key}'.");
                Assert.AreNotEqual(key, en, $"Missing EN translation for '{key}'.");
                var enPlaceholders = ExtractPlaceholders(en);

                foreach (GameLanguage lang in AllSevenLanguages)
                {
                    string val = ConquestLocalization.Get(lang, key);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(val), $"Empty {lang} text for '{key}'.");
                    Assert.AreNotEqual(key, val, $"Fallback key leaked for '{key}' ({lang}).");
                    AssertNoForbiddenUnicodeOrApf(val, $"{key} ({lang})");

                    var langPlaceholders = ExtractPlaceholders(val);
                    Assert.IsTrue(
                        enPlaceholders.SetEquals(langPlaceholders),
                        $"Placeholder mismatch in '{key}' ({lang}): EN=[{string.Join(",", enPlaceholders)}] vs {lang}=[{string.Join(",", langPlaceholders)}].");

                    if (lang == GameLanguage.BR || lang == GameLanguage.PT || lang == GameLanguage.FR)
                    {
                        Assert.IsFalse(Regex.IsMatch(val, @"\b(ON|OFF)\b"), $"ON/OFF leak in '{key}' ({lang}): '{val}'.");
                    }

                    Assert.IsFalse(val.IndexOf("alojamentos", StringComparison.OrdinalIgnoreCase) >= 0, $"Stale term in '{key}' ({lang}).");
                    Assert.IsFalse(val.IndexOf("conquistar o planeta", StringComparison.OrdinalIgnoreCase) >= 0, $"Stale term in '{key}' ({lang}).");
                }
            }
        }

        // ---------------------------------------------------------------------
        // 3. Source Guards & PlanetaryConquest 157-PNG Invariant
        // ---------------------------------------------------------------------

        [Test]
        public void EndScreenAndLoot_SourceGuards_EnforcedAcrossHudControllerLauncherViewAndApplier()
        {
            // SquadHud.cs
            string hud = StripCSharpCommentsPreserveStrings(
                ReadRepoText("Game/Assets/Scripts/Presentation/SquadBattle/SquadHud.cs"));
            string updateTooltipBody = ExtractMethodBody(hud, @"private\s+void\s+UpdateTooltip\s*\(\s*\)", "SquadHud.UpdateTooltip");
            StringAssert.Contains("ModalOpen", updateTooltipBody, "SquadHud.UpdateTooltip must guard ModalOpen.");
            StringAssert.Contains("IsEndScreenOpen", updateTooltipBody, "SquadHud.UpdateTooltip must guard IsEndScreenOpen.");
            StringAssert.Contains("HideTooltip()", updateTooltipBody, "SquadHud.UpdateTooltip must call HideTooltip().");
            Assert.IsFalse(
                Regex.IsMatch(hud, @"\(\s*isDefeat\s*&&\s*i\s*==\s*0\s*\)"),
                "SquadHud.cs must NOT style (isDefeat && i == 0) as crimson danger.");
            StringAssert.Contains("public bool IsEndScreenOpen", hud);
            StringAssert.Contains("public void ShowConquestOutcomeScreen(", hud);
            StringAssert.Contains("DrawKeywords", hud);

            // SquadBattleController.cs
            string ctrl = StripCSharpCommentsPreserveStrings(
                ReadRepoText("Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleController.cs"));
            string showEndBody = ExtractMethodBody(ctrl, @"private\s+void\s+ShowEndScreen\s*\(", "SquadBattleController.ShowEndScreen");
            StringAssert.Contains("EnsureModalCursorVisible()", showEndBody);
            Assert.IsTrue(Regex.IsMatch(showEndBody, @"Cursor\.lockState\s*=\s*CursorLockMode\.None"), "ShowEndScreen must unlock cursor.");
            Assert.IsTrue(Regex.IsMatch(showEndBody, @"Cursor\.visible\s*=\s*true"), "ShowEndScreen must force cursor visible.");
            StringAssert.Contains("ForceUnlockAndShow(", showEndBody);
            StringAssert.Contains("ShowConquestOutcomeScreen(", showEndBody);

            string cancelBody = ExtractMethodBody(ctrl, @"public\s+bool\s+TryCancelActiveModeOrMenu\s*\(\s*\)", "SquadBattleController.TryCancelActiveModeOrMenu");
            Assert.IsTrue(Regex.IsMatch(cancelBody, @"if\s*\(\s*_ended\s*\)\s*return\s+false\s*;"), "TryCancelActiveModeOrMenu must guard _ended.");

            string helpBody = ExtractMethodBody(ctrl, @"private\s+void\s+ShowHelp\s*\(\s*\)", "SquadBattleController.ShowHelp");
            Assert.IsTrue(Regex.IsMatch(helpBody, @"if\s*\(\s*_ended\s*\)\s*return\s*;"), "ShowHelp must guard _ended.");

            string rematchBody = ExtractMethodBody(ctrl, @"public\s+void\s+RequestRematch\s*\(\s*\)", "SquadBattleController.RequestRematch");
            Assert.IsTrue(Regex.IsMatch(rematchBody, @"if\s*\(\s*_rematchPending\s*\)\s*return\s*;"), "RequestRematch must guard _rematchPending.");
            Assert.IsTrue(Regex.IsMatch(rematchBody, @"_rematchPending\s*=\s*true\s*;"), "RequestRematch must set _rematchPending = true.");
            StringAssert.Contains("HideEndScreen()", rematchBody);

            // SquadBattleLauncher.cs
            string launcher = StripCSharpCommentsPreserveStrings(
                ReadRepoText("Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleLauncher.cs"));
            string exitBody = ExtractMethodBody(launcher, @"public\s+static\s+void\s+Exit\s*\(\s*bool\s+applyRewards\s*,\s*int\s+metals\s*,\s*int\s+minerals\s*,\s*int\s+organic\s*,\s*bool\s+victory\s*,\s*SquadMatchReport\s+report", "SquadBattleLauncher.Exit");
            StringAssert.Contains("isDraw", exitBody);
            StringAssert.Contains("isSurrender", exitBody);
            Assert.IsTrue(
                Regex.IsMatch(exitBody, @"bool\s+suppressNoRewardOutcome\s*=\s*isDraw\s*\|\|\s*isSurrender\s*;"),
                "SquadBattleLauncher.Exit must compute suppressNoRewardOutcome = isDraw || isSurrender.");
            Assert.IsTrue(
                Regex.IsMatch(exitBody, @"if\s*\(\s*!victory\s*&&\s*!suppressNoRewardOutcome\s*\)"),
                "SquadBattleLauncher.Exit must guard defeat salvage and cooldown behind !suppressNoRewardOutcome.");
            Match onDoneMatch = Regex.Match(exitBody, @"onDone\??\.Invoke\(\s*victory\s*\)");
            int persistIdx = exitBody.IndexOf("PersistSessionSafe(", StringComparison.Ordinal);
            Assert.IsTrue(onDoneMatch.Success, "SquadBattleLauncher.Exit must invoke onDone(victory).");
            Assert.Greater(persistIdx, onDoneMatch.Index, "onDone?.Invoke(victory) must execute strictly BEFORE PersistSessionSafe(.");

            // SquadEndScreenView.cs
            string viewRaw = ReadRepoText("Game/Assets/Scripts/Presentation/SquadBattle/SquadEndScreenView.cs");
            string viewCode = StripCSharpCommentsPreserveStrings(viewRaw);
            AssertNoForbiddenUnicodeOrApf(viewRaw, "SquadEndScreenView.cs");
            StringAssert.Contains("AspectRatioFitter", viewCode);
            StringAssert.Contains("EnvelopeParent", viewCode);
            Assert.IsFalse(viewCode.Contains("HorizontalWrapMode" + ".Truncate"), "SquadEndScreenView.cs must not use HorizontalWrapMode.Truncate.");
            Assert.IsFalse(viewCode.Contains("VerticalWrapMode" + ".Truncate"), "SquadEndScreenView.cs must not use VerticalWrapMode.Truncate.");
            Assert.IsTrue(
                Regex.IsMatch(viewCode, @"GracePeriodSeconds\s*=\s*0\.45f"),
                "SquadEndScreenView.cs must define GracePeriodSeconds = 0.45f.");

            var blueViolations = new List<string>();
            foreach (Match m in HexCallRx.Matches(viewCode))
            {
                string hex = m.Groups[1].Value;
                int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                float a = m.Groups[2].Success ? float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 1f;
                int maxRgb = Math.Max(r, Math.Max(g, b));
                if (a > 0f && maxRgb <= 130 && (b - r) > 3)
                    blueViolations.Add($"Hex(0x{hex}, {a:0.##}) b-r={b - r}");
            }
            foreach (Match m in ColorCallRx.Matches(viewCode))
            {
                float r = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 255f;
                float g = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * 255f;
                float b = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) * 255f;
                float a = m.Groups[4].Success ? float.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : 1f;
                float maxRgb = Math.Max(r, Math.Max(g, b));
                if (a > 0f && maxRgb <= 130f && (b - r) > 3f)
                    blueViolations.Add($"Color({r:0},{g:0},{b:0},{a:0.##}) b-r={b - r:0.##}");
            }
            Assert.IsEmpty(blueViolations, "SquadEndScreenView.cs contains dark-blue fills:\n" + string.Join("\n", blueViolations));

            // ConquestBattleLootApplier.cs
            string applierRaw = ReadRepoText("Game/Assets/Scripts/Backend/ConquestBattleLootApplier.cs");
            string applierCode = StripCSharpCommentsPreserveStrings(applierRaw);
            AssertNoForbiddenUnicodeOrApf(applierRaw, "ConquestBattleLootApplier.cs");
            StringAssert.Contains("SquadMatchOutcomeKind.Draw", applierCode);
            StringAssert.Contains("SquadMatchOutcomeKind.Surrender", applierCode);
            StringAssert.Contains("defeatSuppressed", applierCode);
            StringAssert.Contains("GrantSpaceLootDirectToBackpack(", applierCode);

            // PlanetaryConquest PNG count invariant (exact 157 PNGs + Sprite metas)
            string pcRoot = ToAbsPath("Game/Assets/Resources/Textures/UI/PlanetaryConquest");
            Assert.IsTrue(Directory.Exists(pcRoot), "Missing PlanetaryConquest textures directory.");
            string[] pcAssets = Directory.GetFiles(pcRoot, "*", SearchOption.AllDirectories)
                .Where(p => !p.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToArray();
            Assert.AreEqual(157, pcAssets.Length, $"Expected exactly 157 PlanetaryConquest PNGs, found {pcAssets.Length}.");
            foreach (string asset in pcAssets)
            {
                Assert.IsTrue(asset.EndsWith(".png", StringComparison.OrdinalIgnoreCase), $"Unexpected non-PNG asset: {asset}");
                string metaPath = asset + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Missing meta for {asset}");
                string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
                Assert.IsTrue(MetaGuidRx.IsMatch(metaText), $"Missing guid in {metaPath}");
                Match texType = MetaTextureTypeRx.Match(metaText);
                Assert.IsTrue(texType.Success && texType.Groups[1].Value == "8", $"Expected textureType=8 in {metaPath}");
            }
        }
    }
}
