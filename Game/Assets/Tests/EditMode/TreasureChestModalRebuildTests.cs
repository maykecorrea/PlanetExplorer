using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core NUnit test suite covering the Treasure Chest modal rebuild contracts:
    /// display sanitization &amp; 24 item descriptions, 7-language modal text catalog,
    /// deterministic modal lifecycle state machine, and TreasureChestCatalog logic fixes.
    /// Zero UnityEngine dependencies so csharp_engine.py can execute every test directly.
    /// </summary>
    public sealed class TreasureChestModalRebuildTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.EN,
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.CH,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR
        };

        private static readonly string[] AllTwentyFourMissingDescriptionItemIds =
        {
            "seed_turnip",
            "crop_turnip",
            "seed_moonwheat",
            "crop_moonwheat",
            "seed_solarpepper",
            "crop_solarpepper",
            "seed_crystalberry",
            "crop_crystalberry",
            "prod_milk",
            "prod_egg",
            "prod_wool",
            "ore_iron",
            "ore_crystal",
            "ore_meteor",
            "res_metals",
            "res_organic",
            "res_minerals",
            "drop_slime",
            "drop_magma",
            "drop_void",
            "item_fertilizer",
            "item_medkit",
            "item_animal_feed",
            "item_warp_fuel"
        };

        private static readonly string[] AllCategoryKeys =
        {
            "weapon",
            "armor",
            "helmet",
            "boots",
            "gloves",
            "pants",
            "shield",
            "ring",
            "necklace",
            "gem",
            "consumable",
            "potion",
            "food",
            "ore",
            "resource",
            "material",
            "seed",
            "crop",
            "animal_product",
            "monster_drop",
            "pet",
            "ship_part",
            "relic",
            "generic"
        };

        private static readonly TreasureChestRewardTier[] AllBrackets =
        {
            TreasureChestRewardTier.CommonLoot,
            TreasureChestRewardTier.Normal,
            TreasureChestRewardTier.Rare,
            TreasureChestRewardTier.Epic,
            TreasureChestRewardTier.LegendaryJackpot
        };

        private static readonly EquipmentRarityTier[] AllRarities =
        {
            EquipmentRarityTier.Normal,
            EquipmentRarityTier.Rare,
            EquipmentRarityTier.Epic,
            EquipmentRarityTier.Legendary,
            EquipmentRarityTier.UltraLegendary,
            EquipmentRarityTier.Unique,
            EquipmentRarityTier.BossUnique
        };

        private static bool IsForbiddenIconOrSymbolCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF) return true;
            if (cp >= 0x2700 && cp <= 0x27BF) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8
                || cp == 0x25C6 || cp == 0x25CF || cp == 0x25CB)
                return true;
            return false;
        }

        private static void AssertCleanUiText(string value, string label)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Expected non-empty text for {label}.");
            for (int i = 0; i < value.Length; i++)
            {
                int cp = char.IsHighSurrogate(value, i) && i + 1 < value.Length && char.IsLowSurrogate(value, i + 1)
                    ? char.ConvertToUtf32(value, i++)
                    : value[i];
                Assert.IsFalse(
                    IsForbiddenIconOrSymbolCodePoint(cp),
                    $"Forbidden Unicode glyph U+{cp:X4} found in {label}: '{value}'.");
            }
        }

        private static bool HasNestedParentheses(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '(')
                {
                    depth++;
                    if (depth > 1) return true;
                }
                else if (text[i] == ')')
                {
                    if (depth > 0) depth--;
                }
            }
            return false;
        }

        private static TreasureChestOpenResult MakeOkResult(string chestId, bool isSuper = false)
        {
            return new TreasureChestOpenResult
            {
                Ok = true,
                ChestId = chestId,
                PlanetId = "planet_khardun",
                ChestKind = isSuper ? TreasureChestKind.Super : TreasureChestKind.Common,
                ChestDisplayName = isSuper ? "Super Baú do Tesouro" : "Baú do Tesouro",
                GoldEarned = 100,
                CrystalDustEarned = 25
            };
        }

        // ------------------------------------------------------------------
        // TreasureChestDisplayCatalog
        // ------------------------------------------------------------------

        [Test]
        public void DisplayCatalog_FormatChestHeader_StripsNestedMiniBossParensAcrossAllLanguages()
        {
            var rawResult = new TreasureChestOpenResult
            {
                Ok = true,
                ChestId = "super_chest_miniboss",
                ChestKind = TreasureChestKind.Super,
                ChestDisplayName = "SUPER BAÚ DO TESOURO (BESOURO DE CRISTAL ALFA (MINI-CHEFE))",
                SourceEnemyName = "BESOURO DE CRISTAL ALFA (MINI-CHEFE)"
            };

            foreach (GameLanguage lang in AllLanguages)
            {
                ChestSourcePresentation header = TreasureChestDisplayCatalog.FormatChestHeader(rawResult, lang);
                AssertCleanUiText(header.Title, $"Title[{lang}]");
                AssertCleanUiText(header.SourceTag, $"SourceTag[{lang}]");
                Assert.IsTrue(header.IsMiniBoss, $"IsMiniBoss should be true for [{lang}].");
                Assert.IsFalse(header.Title.Contains("(("), $"Nested '((' leaked in [{lang}]: {header.Title}");
                Assert.IsFalse(HasNestedParentheses(header.Title), $"Nested parens leaked in [{lang}]: {header.Title}");
                Assert.IsFalse(
                    header.Title.IndexOf("(MINI-CHEFE)", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"'(MINI-CHEFE)' leaked into title for [{lang}]: {header.Title}");
            }
        }

        [Test]
        public void DisplayCatalog_FormatStaticChestTitle_NeverExposesSocketPrefixes()
        {
            string[] rawNames = { "Socket_Chest_M", "Socket_Chest_C_01", "TreasureChest_North" };
            foreach (GameLanguage lang in AllLanguages)
            {
                foreach (string raw in rawNames)
                {
                    string formatted = TreasureChestDisplayCatalog.FormatStaticChestTitle(raw, lang);
                    AssertCleanUiText(formatted, $"FormatStaticChestTitle({raw}, {lang})");
                    Assert.IsFalse(
                        formatted.IndexOf("Socket", StringComparison.OrdinalIgnoreCase) >= 0,
                        $"Raw 'Socket' leaked for '{raw}' [{lang}]: '{formatted}'");
                    Assert.IsFalse(formatted.Contains("_"), $"Underscore leaked for '{raw}' [{lang}]: '{formatted}'");
                }
            }
        }

        [Test]
        public void DisplayCatalog_CleanItemDisplayName_StripsBracketedTierRaritySuffix()
        {
            string cleaned = TreasureChestDisplayCatalog.CleanItemDisplayName(
                "Colar de Plenitude Cósmica \u2014 Genesis [T2 \u00B7 Raro]");
            Assert.AreEqual("Colar de Plenitude Cósmica \u2014 Genesis", cleaned);
        }

        [Test]
        public void DisplayCatalog_CleanEffectLine_RemovesBracketsAndPreservesStatsAndSkillName()
        {
            string cleaned = TreasureChestDisplayCatalog.CleanEffectLine(
                "+16% potência em [Plenitude Cósmica \u2014 Genesis]",
                null,
                GameLanguage.BR);
            AssertCleanUiText(cleaned, "CleanEffectLine");
            Assert.IsFalse(cleaned.Contains("["), $"Opening bracket remained: '{cleaned}'");
            Assert.IsFalse(cleaned.Contains("]"), $"Closing bracket remained: '{cleaned}'");
            StringAssert.Contains("+16%", cleaned);
            StringAssert.Contains("Plenitude Cósmica \u2014 Genesis", cleaned);
        }

        [Test]
        public void DisplayCatalog_ResolveItemDescription_CoversAll24DescriptionlessCatalogItems()
        {
            Assert.AreEqual(24, AllTwentyFourMissingDescriptionItemIds.Length);

            foreach (string itemId in AllTwentyFourMissingDescriptionItemIds)
            {
                ItemDefinition def = ItemCatalog.Get(itemId);
                Assert.IsNotNull(def, $"Item '{itemId}' should exist in ItemCatalog.");

                foreach (GameLanguage lang in AllLanguages)
                {
                    string desc = TreasureChestDisplayCatalog.ResolveItemDescription(itemId, def, lang);
                    AssertCleanUiText(desc, $"Description({itemId}, {lang})");
                    Assert.AreNotEqual(
                        "Item obtido do Baú do Tesouro.",
                        desc,
                        $"Generic fallback returned for '{itemId}' [{lang}].");
                    Assert.IsFalse(desc.Contains("[") || desc.Contains("]"),
                        $"Bracket leaked in description for '{itemId}' [{lang}]: '{desc}'.");
                    if (lang != GameLanguage.CH)
                    {
                        Assert.GreaterOrEqual(desc.Length, 16,
                            $"Description too short for '{itemId}' [{lang}]: '{desc}'.");
                    }
                    else
                    {
                        Assert.GreaterOrEqual(desc.Length, 6,
                            $"Chinese description too short for '{itemId}': '{desc}'.");
                    }
                }
            }
        }

        [Test]
        public void DisplayCatalog_ResolveItemDescription_CleansBracketedCatalogTextAndUnknownFallback()
        {
            var neckDef = new ItemDefinition
            {
                Id = "neck_test_genesis",
                Name = "Colar de Plenitude Cósmica \u2014 Genesis [T2 \u00B7 Raro]",
                Category = ItemCategory.Equipment,
                Description = "[Colar de Habilidade \u00B7 Tier 2] Concede +16% de potência exclusiva em [Plenitude Cósmica \u2014 Genesis]."
            };
            string cleanedDesc = TreasureChestDisplayCatalog.ResolveItemDescription(neckDef.Id, neckDef, GameLanguage.BR);
            AssertCleanUiText(cleanedDesc, "BracketedItemDescription");
            Assert.IsFalse(cleanedDesc.Contains("[") || cleanedDesc.Contains("]"),
                $"Brackets leaked in cleaned catalog description: '{cleanedDesc}'.");
            StringAssert.Contains("Plenitude Cósmica \u2014 Genesis", cleanedDesc);

            string unknownDesc = TreasureChestDisplayCatalog.ResolveItemDescription("unknown_relic_xyz", null, GameLanguage.BR);
            AssertCleanUiText(unknownDesc, "UnknownItemDescription");
            Assert.AreNotEqual("Item obtido do Baú do Tesouro.", unknownDesc);
        }

        // ------------------------------------------------------------------
        // TreasureChestModalTextCatalog
        // ------------------------------------------------------------------

        [Test]
        public void ModalTextCatalog_All7Languages_NonEmptyCleanUnicode_AndUniversalSob()
        {
            foreach (GameLanguage lang in AllLanguages)
            {
                string tag = $"[{lang}]";

                AssertCleanUiText(TreasureChestModalTextCatalog.CommonChestTitle(lang), "CommonChestTitle" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SuperChestTitle(lang), "SuperChestTitle" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SuperChestNamedTitle(lang, "Besouro Alfa"), "SuperChestNamedTitle" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SuperChestTag(lang), "SuperChestTag" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.CommonChestTag(lang), "CommonChestTag" + tag);

                AssertCleanUiText(TreasureChestModalTextCatalog.SourceMiniBoss(lang), "SourceMiniBoss" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SourceBoss(lang), "SourceBoss" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SourceGeneral(lang), "SourceGeneral" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SourceRelic(lang), "SourceRelic" + tag);

                AssertCleanUiText(TreasureChestModalTextCatalog.CollectCta(lang), "CollectCta" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.CollectAndNextCta(lang, 2), "CollectAndNextCta" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.CloseTooltip(lang), "CloseTooltip" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.QueuedCountLabel(lang, 1), "QueuedCountLabel(1)" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.QueuedCountLabel(lang, 3), "QueuedCountLabel(3)" + tag);

                AssertCleanUiText(TreasureChestModalTextCatalog.SubtitleSuper(lang), "SubtitleSuper" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SubtitleCommon(lang), "SubtitleCommon" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SubtitleOverflow(lang, 1), "SubtitleOverflow(1)" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SubtitleOverflow(lang, 2), "SubtitleOverflow(2)" + tag);

                Assert.AreEqual("SOB", TreasureChestModalTextCatalog.CurrencySobName(lang), "CurrencySobName must be SOB" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.CurrencyDustName(lang), "CurrencyDustName" + tag);

                AssertCleanUiText(TreasureChestModalTextCatalog.OverflowWarningTitle(lang, 1), "OverflowWarningTitle(1)" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.OverflowWarningTitle(lang, 3), "OverflowWarningTitle(3)" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.OverflowWarningBody(lang), "OverflowWarningBody" + tag);

                AssertCleanUiText(TreasureChestModalTextCatalog.FooterHintSentToBag(lang), "FooterHintSentToBag" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.FooterHintKeys(lang), "FooterHintKeys" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.ItemsCountLabel(lang, 1), "ItemsCountLabel(1)" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.ItemsCountLabel(lang, 3), "ItemsCountLabel(3)" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.ChanceChip(lang, 15.0, true), "ChanceChip(15,true)" + tag);
                Assert.AreEqual(string.Empty, TreasureChestModalTextCatalog.ChanceChip(lang, 68.9, false), "ChanceChip(68.9,false) must be empty" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.ChanceChip(lang, 25.0, false), "ChanceChip(25,false)" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.ChanceChip(lang, 75.0, true), "ChanceChip(75,true)" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.ChanceChip(lang, 0.3, true), "ChanceChip(0.3,true)" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.SellValueLabel(lang, "150"), "SellValueLabel" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.WeightLabel(lang, "1,5"), "WeightLabel" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.EquippedComparisonHeader(lang), "EquippedComparisonHeader" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.NoEquippedHint(lang), "NoEquippedHint" + tag);
                AssertCleanUiText(TreasureChestModalTextCatalog.EmptyChestMessage(lang), "EmptyChestMessage" + tag);

                foreach (TreasureChestRewardTier bracket in AllBrackets)
                {
                    AssertCleanUiText(TreasureChestModalTextCatalog.BracketLabel(bracket, false, lang), $"BracketLabel({bracket},common){tag}");
                    AssertCleanUiText(TreasureChestModalTextCatalog.BracketLabel(bracket, true, lang), $"BracketLabel({bracket},super){tag}");
                }

                foreach (EquipmentRarityTier rarity in AllRarities)
                {
                    string rarityName = TreasureChestModalTextCatalog.RarityName(rarity, lang);
                    AssertCleanUiText(rarityName, $"RarityName({rarity}){tag}");
                    AssertCleanUiText(TreasureChestModalTextCatalog.TierLabel(2, rarityName, lang), $"TierLabel(2,{rarity}){tag}");
                }

                foreach (string cat in AllCategoryKeys)
                {
                    AssertCleanUiText(TreasureChestModalTextCatalog.CategoryLabel(cat, lang), $"CategoryLabel({cat}){tag}");
                }
            }
        }

        // ------------------------------------------------------------------
        // TreasureChestModalState
        // ------------------------------------------------------------------

        [Test]
        public void ModalState_OpenRejectsNullAndFailed_AndOpensImmediatelyWhenClosed()
        {
            var state = new TreasureChestModalState();
            Assert.IsFalse(state.IsOpen);
            Assert.IsNull(state.Current);
            Assert.AreEqual(0, state.QueuedCount);
            Assert.IsFalse(state.HasQueuedNext);
            Assert.IsFalse(state.CanDismissByScrim);

            Assert.IsFalse(state.OpenOrEnqueue(null));
            Assert.IsFalse(state.IsOpen);

            var failed = new TreasureChestOpenResult { Ok = false, ChestId = "bad_chest" };
            Assert.IsFalse(state.OpenOrEnqueue(failed));
            Assert.IsFalse(state.IsOpen);

            var first = MakeOkResult("chest_01");
            Assert.IsTrue(state.OpenOrEnqueue(first));
            Assert.IsTrue(state.IsOpen);
            Assert.AreSame(first, state.Current);
            Assert.AreEqual(0f, state.TimeOpenSeconds, 1e-6f);
            Assert.AreEqual(0, state.QueuedCount);
            Assert.IsFalse(state.CanDismissByScrim);
        }

        [Test]
        public void ModalState_QueuesFifo_DeduplicatesChestIdCaseInsensitively()
        {
            var state = new TreasureChestModalState();
            var c1 = MakeOkResult("chest_alpha");
            var c1Dup = MakeOkResult("CHEST_ALPHA");
            var c2 = MakeOkResult("chest_beta", isSuper: true);
            var c2Dup = MakeOkResult("Chest_Beta", isSuper: true);
            var c3 = MakeOkResult("chest_gamma");

            Assert.IsTrue(state.OpenOrEnqueue(c1));
            Assert.IsFalse(state.OpenOrEnqueue(c1Dup));
            Assert.AreEqual(0, state.QueuedCount);

            Assert.IsFalse(state.OpenOrEnqueue(c2));
            Assert.AreEqual(1, state.QueuedCount);
            Assert.IsTrue(state.HasQueuedNext);

            Assert.IsFalse(state.OpenOrEnqueue(c2Dup));
            Assert.AreEqual(1, state.QueuedCount);

            Assert.IsFalse(state.OpenOrEnqueue(c3));
            Assert.AreEqual(2, state.QueuedCount);

            var snap = state.GetQueuedSnapshot();
            Assert.AreEqual(2, snap.Length);
            Assert.AreSame(c2, snap[0]);
            Assert.AreSame(c3, snap[1]);
        }

        [Test]
        public void ModalState_ScrimGracePeriod_HonoredBeforeAndAfter040Seconds()
        {
            var state = new TreasureChestModalState();
            var c1 = MakeOkResult("chest_grace");
            state.OpenOrEnqueue(c1);

            state.Tick(float.NaN);
            state.Tick(float.PositiveInfinity);
            state.Tick(-1.0f);
            Assert.AreEqual(0f, state.TimeOpenSeconds, 1e-6f);

            state.Tick(0.20f);
            Assert.IsFalse(state.CanDismissByScrim);
            Assert.IsFalse(state.TryHandleScrimClick(out var ignored1));
            Assert.IsNull(ignored1);
            Assert.IsTrue(state.IsOpen);
            Assert.IsFalse(c1.IsClaimed);

            state.Tick(0.19f);
            Assert.IsFalse(state.CanDismissByScrim);
            Assert.IsFalse(state.TryHandleScrimClick(out var ignored2));
            Assert.IsNull(ignored2);
            Assert.IsTrue(state.IsOpen);

            state.Tick(0.01f);
            Assert.IsTrue(state.CanDismissByScrim);
            Assert.IsTrue(state.TryHandleScrimClick(out var nextAfterClose));
            Assert.IsNull(nextAfterClose);
            Assert.IsTrue(c1.IsClaimed);
            Assert.IsFalse(state.IsOpen);
        }

        [Test]
        public void ModalState_TryAcknowledgeCurrent_ClaimsAdvancesResetsTimerAndCloses()
        {
            var state = new TreasureChestModalState();
            var c1 = MakeOkResult("chest_1");
            var c2 = MakeOkResult("chest_2", isSuper: true);

            state.OpenOrEnqueue(c1);
            state.OpenOrEnqueue(c2);
            state.Tick(0.55f);
            Assert.IsTrue(state.CanDismissByScrim);

            Assert.IsTrue(state.TryAcknowledgeCurrent(out var next1));
            Assert.IsTrue(c1.IsClaimed);
            Assert.IsFalse(c2.IsClaimed);
            Assert.AreSame(c2, next1);
            Assert.AreSame(c2, state.Current);
            Assert.IsTrue(state.IsOpen);
            Assert.AreEqual(0, state.QueuedCount);
            Assert.AreEqual(0f, state.TimeOpenSeconds, 1e-6f);
            Assert.IsFalse(state.CanDismissByScrim, "Grace period must reset when advancing to queued chest.");

            Assert.IsTrue(state.TryAcknowledgeCurrent(out var next2));
            Assert.IsTrue(c2.IsClaimed);
            Assert.IsNull(next2);
            Assert.IsNull(state.Current);
            Assert.IsFalse(state.IsOpen);
            Assert.AreEqual(0, state.QueuedCount);

            Assert.IsFalse(state.TryAcknowledgeCurrent(out var alreadyClosed));
            Assert.IsNull(alreadyClosed);
        }

        [Test]
        public void ModalState_ForceCloseAll_MarksCurrentAndQueuedClaimedAndClearsQueue()
        {
            var state = new TreasureChestModalState();
            var c1 = MakeOkResult("chest_f1");
            var c2 = MakeOkResult("chest_f2");
            var c3 = MakeOkResult("chest_f3");

            state.OpenOrEnqueue(c1);
            state.OpenOrEnqueue(c2);
            state.OpenOrEnqueue(c3);
            state.Tick(0.60f);

            state.ForceCloseAll();
            Assert.IsTrue(c1.IsClaimed);
            Assert.IsTrue(c2.IsClaimed);
            Assert.IsTrue(c3.IsClaimed);
            Assert.IsFalse(state.IsOpen);
            Assert.IsNull(state.Current);
            Assert.AreEqual(0, state.QueuedCount);
            Assert.AreEqual(0f, state.TimeOpenSeconds, 1e-6f);
        }

        // ------------------------------------------------------------------
        // TreasureChestCatalog logic fixes
        // ------------------------------------------------------------------

        [Test]
        public void Catalog_SuperChest_NeverEmitsDuplicateItemIdsAndDropsThreeItemsAcross200Seeds()
        {
            TreasureChestCatalog.EnsureInitialized();
            string[] planets = { "planet_khardun", "planet_terra_verde", "planet_cristal", "planet_anu_core" };

            for (int seed = 1; seed <= 200; seed++)
            {
                string planet = planets[seed % planets.Length];
                var rng = new Random(seed * 7919);
                TreasureChestOpenResult res = TreasureChestCatalog.RollChestContents(
                    $"super_seed_{seed}",
                    planet,
                    rng,
                    planetDangerLevel: 2,
                    chestKind: TreasureChestKind.Super,
                    displayName: "Super Baú do Tesouro");

                Assert.IsTrue(res.Ok);
                Assert.AreEqual(3, res.DroppedItems.Count,
                    $"Super chest should emit 3 distinct item rows on {planet} (seed {seed}).");

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (RolledDropResult drop in res.DroppedItems)
                {
                    Assert.IsNotNull(drop);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(drop.ItemId));
                    Assert.IsTrue(seen.Add(drop.ItemId),
                        $"Duplicate ItemId '{drop.ItemId}' emitted on {planet} (seed {seed}).");
                }
            }
        }

        [Test]
        public void Catalog_CurrencyScaling_RareBeatsNormalAndCommonLoot_AndNegativeDangerClampsSafely()
        {
            TreasureChestCatalog.EnsureInitialized();
            TreasureChestOpenResult rare = null;
            TreasureChestOpenResult normal = null;
            TreasureChestOpenResult common = null;

            for (int seed = 1; seed <= 4000 && (rare == null || normal == null || common == null); seed++)
            {
                var res = TreasureChestCatalog.RollChestContents(
                    $"scale_{seed}",
                    "planet_khardun",
                    new Random(seed),
                    planetDangerLevel: 3,
                    chestKind: TreasureChestKind.Common);

                if (res.RolledBracket == TreasureChestRewardTier.Rare && rare == null) rare = res;
                else if (res.RolledBracket == TreasureChestRewardTier.Normal && normal == null) normal = res;
                else if (res.RolledBracket == TreasureChestRewardTier.CommonLoot && common == null) common = res;
            }

            Assert.IsNotNull(rare, "Expected to roll a Rare sample within 4000 seeds.");
            Assert.IsNotNull(normal, "Expected to roll a Normal sample within 4000 seeds.");
            Assert.IsNotNull(common, "Expected to roll a CommonLoot sample within 4000 seeds.");

            Assert.Greater(rare.GoldEarned, normal.GoldEarned);
            Assert.Greater(normal.GoldEarned, common.GoldEarned);
            Assert.Greater(rare.CrystalDustEarned, normal.CrystalDustEarned);
            Assert.Greater(normal.CrystalDustEarned, common.CrystalDustEarned);

            TreasureChestOpenResult clamped = null;
            TreasureChestOpenResult baseline = null;
            for (int seed = 1; seed <= 1000; seed++)
            {
                var c = TreasureChestCatalog.RollChestContents(
                    "clamp_neg",
                    "planet_khardun",
                    new Random(seed),
                    planetDangerLevel: -5,
                    chestKind: TreasureChestKind.Common);
                var b = TreasureChestCatalog.RollChestContents(
                    "clamp_one",
                    "planet_khardun",
                    new Random(seed),
                    planetDangerLevel: 1,
                    chestKind: TreasureChestKind.Common);
                Assert.Greater(c.GoldEarned, 0);
                Assert.Greater(c.CrystalDustEarned, 0);
                Assert.AreEqual(b.GoldEarned, c.GoldEarned, "Negative danger level must clamp to 1.");
                Assert.AreEqual(b.CrystalDustEarned, c.CrystalDustEarned, "Negative danger level must clamp to 1.");
                clamped = c;
                baseline = b;
            }
            Assert.IsNotNull(clamped);
            Assert.IsNotNull(baseline);
        }

        [Test]
        public void Catalog_SummaryMessage_AllFiveBrackets_UseSobAndStarDust_ZeroLegacyOrGlyphs()
        {
            TreasureChestCatalog.EnsureInitialized();
            var seenBrackets = new Dictionary<TreasureChestRewardTier, TreasureChestOpenResult>();

            for (int seed = 1; seed <= 50000 && seenBrackets.Count < 5; seed++)
            {
                var res = TreasureChestCatalog.RollChestContents(
                    $"msg_{seed}",
                    "planet_khardun",
                    new Random(seed),
                    planetDangerLevel: 2,
                    chestKind: TreasureChestKind.Super);

                if (!seenBrackets.ContainsKey(res.RolledBracket))
                    seenBrackets[res.RolledBracket] = res;
            }

            Assert.AreEqual(5, seenBrackets.Count, "Expected to hit all 5 reward brackets within 50000 Super seeds.");

            foreach (TreasureChestRewardTier bracket in AllBrackets)
            {
                TreasureChestOpenResult res = seenBrackets[bracket];
                string msg = res.SummaryMessage;
                Assert.IsFalse(string.IsNullOrWhiteSpace(msg), $"Empty SummaryMessage for {bracket}.");
                StringAssert.Contains("SOB", msg, $"SummaryMessage missing 'SOB' for {bracket}: '{msg}'.");
                StringAssert.Contains("Pó de Estrela", msg, $"SummaryMessage missing 'Pó de Estrela' for {bracket}: '{msg}'.");
                StringAssert.DoesNotContain("G!", msg, $"Legacy 'G!' found for {bracket}: '{msg}'.");
                Assert.IsFalse(msg.Contains("\u2605"), $"Star glyph found for {bracket}: '{msg}'.");
                Assert.IsFalse(msg.Contains("\u2726"), $"Sparkle glyph found for {bracket}: '{msg}'.");
                Assert.IsFalse(msg.Contains("\u25C6"), $"Diamond glyph found for {bracket}: '{msg}'.");
                AssertCleanUiText(msg, $"SummaryMessage[{bracket}]");
            }
        }

        [Test]
        public void Catalog_TryRollSuperChestDrop_PreservesRawSourceEnemyName_AndAvoidsNestedParensInDisplayName()
        {
            const string rawEnemy = "BESOURO DE CRISTAL ALFA (MINI-CHEFE)";
            bool dropped = TreasureChestCatalog.TryRollSuperChestDrop(
                MonsterCombatRank.UniqueBoss,
                "planet_khardun",
                rawEnemy,
                10f,
                20f,
                new Random(42),
                out TreasureChestWorldNode node,
                deterministicRoll01: 0.5);

            Assert.IsTrue(dropped);
            Assert.IsNotNull(node);
            Assert.AreEqual(rawEnemy, node.SourceEnemyName);
            Assert.IsFalse(string.IsNullOrWhiteSpace(node.DisplayName));
            Assert.IsFalse(node.DisplayName.Contains("(("), $"Nested '((' in DisplayName: '{node.DisplayName}'.");
            Assert.IsFalse(HasNestedParentheses(node.DisplayName), $"Nested parens in DisplayName: '{node.DisplayName}'.");
            Assert.IsFalse(
                node.DisplayName.IndexOf("(MINI-CHEFE)", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Role suffix leaked into DisplayName: '{node.DisplayName}'.");
        }

        [Test]
        public void Catalog_AddPendingDynamicChest_DeduplicatesChestIdWithoutInflatingSuperCount()
        {
            var progress = new TreasureChestProgressState();
            var node1 = new TreasureChestWorldNode
            {
                ChestId = "super_dup_01",
                PlanetId = "planet_khardun",
                DisplayName = "Super Baú",
                Kind = TreasureChestKind.Super,
                IsDynamicDrop = true
            };
            var nodeDup = new TreasureChestWorldNode
            {
                ChestId = "SUPER_DUP_01",
                PlanetId = "planet_khardun",
                DisplayName = "Super Baú",
                Kind = TreasureChestKind.Super,
                IsDynamicDrop = true
            };

            progress.AddPendingDynamicChest(node1);
            progress.AddPendingDynamicChest(nodeDup);
            Assert.AreEqual(1, progress.PendingDynamicChests.Count);
            Assert.AreEqual(1, progress.TotalSuperChestsDropped);

            progress.MarkOpened(node1.ChestId, false, TreasureChestKind.Super);
            progress.AddPendingDynamicChest(node1);
            Assert.AreEqual(0, progress.PendingDynamicChests.Count);
            Assert.AreEqual(1, progress.TotalSuperChestsDropped);
        }

        [Test]
        public void Catalog_GetBracketChancePercent_MatchesExactMath()
        {
            Assert.AreEqual(0.1, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.LegendaryJackpot, TreasureChestKind.Common), 1e-6);
            Assert.AreEqual(1.0, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.Epic, TreasureChestKind.Common), 1e-6);
            Assert.AreEqual(5.0, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.Rare, TreasureChestKind.Common), 1e-6);
            Assert.AreEqual(25.0, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.Normal, TreasureChestKind.Common), 1e-6);
            Assert.AreEqual(68.9, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.CommonLoot, TreasureChestKind.Common), 1e-6);

            Assert.AreEqual(0.3, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.LegendaryJackpot, TreasureChestKind.Super), 1e-6);
            Assert.AreEqual(3.0, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.Epic, TreasureChestKind.Super), 1e-6);
            Assert.AreEqual(15.0, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.Rare, TreasureChestKind.Super), 1e-6);
            Assert.AreEqual(75.0, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.Normal, TreasureChestKind.Super), 1e-6);
            Assert.AreEqual(6.7, TreasureChestCatalog.GetBracketChancePercent(TreasureChestRewardTier.CommonLoot, TreasureChestKind.Super), 1e-6);

            double commonSum = 0.0;
            double superSum = 0.0;
            foreach (TreasureChestRewardTier bracket in AllBrackets)
            {
                commonSum += TreasureChestCatalog.GetBracketChancePercent(bracket, TreasureChestKind.Common);
                superSum += TreasureChestCatalog.GetBracketChancePercent(bracket, TreasureChestKind.Super);
            }
            Assert.AreEqual(100.0, commonSum, 1e-6);
            Assert.AreEqual(100.0, superSum, 1e-6);
        }

        // ------------------------------------------------------------------
        // Regression tests (#583-#592)
        // ------------------------------------------------------------------

        [Test]
        public void Catalog_TryRollSuperChestDrop_NaNAndInfinityOnGeneral_NeverDrop()
        {
            bool nanDropped = TreasureChestCatalog.TryRollSuperChestDrop(
                MonsterCombatRank.General,
                "planet_khardun",
                "General Guardião",
                10f,
                20f,
                new Random(42),
                out TreasureChestWorldNode nanNode,
                deterministicRoll01: double.NaN);

            Assert.IsFalse(nanDropped, "double.NaN roll on General must never guarantee a Super Chest drop.");
            Assert.IsNull(nanNode);

            bool infDropped = TreasureChestCatalog.TryRollSuperChestDrop(
                MonsterCombatRank.General,
                "planet_khardun",
                "General Guardião",
                10f,
                20f,
                new Random(42),
                out TreasureChestWorldNode infNode,
                deterministicRoll01: double.PositiveInfinity);

            Assert.IsFalse(infDropped, "double.PositiveInfinity roll on General must never guarantee a Super Chest drop.");
            Assert.IsNull(infNode);
        }

        [Test]
        public void Catalog_RollChestContents_ExtremeDangerLevel_DoesNotOverflowCurrency()
        {
            TreasureChestCatalog.EnsureInitialized();

            for (int seed = 1; seed <= 10; seed++)
            {
                var extremeSuper = TreasureChestCatalog.RollChestContents(
                    $"extreme_super_{seed}",
                    "planet_khardun",
                    new Random(seed * 31),
                    planetDangerLevel: int.MaxValue,
                    chestKind: TreasureChestKind.Super);

                var clampedSuper = TreasureChestCatalog.RollChestContents(
                    $"clamped_super_{seed}",
                    "planet_khardun",
                    new Random(seed * 31),
                    planetDangerLevel: 1000,
                    chestKind: TreasureChestKind.Super);

                Assert.IsTrue(extremeSuper.Ok);
                Assert.Greater(extremeSuper.GoldEarned, 0, $"Gold overflowed on Super seed {seed}.");
                Assert.Greater(extremeSuper.CrystalDustEarned, 0, $"Dust overflowed on Super seed {seed}.");
                Assert.AreEqual(clampedSuper.GoldEarned, extremeSuper.GoldEarned, "Danger level must clamp at 1000 for Gold.");
                Assert.AreEqual(clampedSuper.CrystalDustEarned, extremeSuper.CrystalDustEarned, "Danger level must clamp at 1000 for CrystalDust.");

                var extremeCommon = TreasureChestCatalog.RollChestContents(
                    $"extreme_common_{seed}",
                    "planet_khardun",
                    new Random(seed * 31),
                    planetDangerLevel: int.MaxValue,
                    chestKind: TreasureChestKind.Common);

                Assert.IsTrue(extremeCommon.Ok);
                Assert.Greater(extremeCommon.GoldEarned, 0, $"Gold overflowed on Common seed {seed}.");
                Assert.Greater(extremeCommon.CrystalDustEarned, 0, $"Dust overflowed on Common seed {seed}.");
            }
        }

        [Test]
        public void DisplayCatalog_SkillNecklace_BrAndEn_NoMixedLanguageAndNoDuplicateEffect()
        {
            var neckDef = new ItemDefinition
            {
                Id = "neck_skill_test_genesis_t2",
                Name = "Colar de Plenitude Cósmica \u2014 Genesis [T2 \u00B7 Raro]",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Necklace,
                BoostedSkillId = "skill_test_genesis",
                BoostedSkillPowerBonusPercent = 0.16f,
                Description = "[Colar de Habilidade \u00B7 Tier 2] Concede +16% de potência exclusiva em [Plenitude Cósmica \u2014 Genesis].",
                SpecialEffect = "+16% potência em [Plenitude Cósmica \u2014 Genesis]"
            };

            string descBr = TreasureChestDisplayCatalog.ResolveItemDescription(neckDef.Id, neckDef, GameLanguage.BR);
            string effBr = TreasureChestDisplayCatalog.CleanEffectLine(neckDef.SpecialEffect, neckDef, GameLanguage.BR);
            AssertCleanUiText(descBr, "SkillNecklaceDescription[BR]");
            StringAssert.DoesNotContain("on skill", descBr, $"Mixed EN phrase leaked into BR description: '{descBr}'.");
            StringAssert.Contains("+16%", descBr);
            StringAssert.Contains("Plenitude Cósmica \u2014 Genesis", descBr);
            Assert.AreEqual(string.Empty, effBr, $"Expected duplicate skill effect line to be suppressed [BR]; desc='{descBr}', eff='{effBr}'.");

            string descEn = TreasureChestDisplayCatalog.ResolveItemDescription(neckDef.Id, neckDef, GameLanguage.EN);
            string effEn = TreasureChestDisplayCatalog.CleanEffectLine(neckDef.SpecialEffect, neckDef, GameLanguage.EN);
            AssertCleanUiText(descEn, "SkillNecklaceDescription[EN]");
            StringAssert.DoesNotContain("Concede", descEn, $"Mixed PT-BR 'Concede' leaked into EN description: '{descEn}'.");
            StringAssert.DoesNotContain("potência", descEn, $"Mixed PT-BR 'potência' leaked into EN description: '{descEn}'.");
            Assert.IsFalse(
                descEn.IndexOf("Concede", StringComparison.OrdinalIgnoreCase) >= 0
                && descEn.IndexOf("on skill", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Mixed 'Concede ... on skill' leaked into EN description: '{descEn}'.");
            StringAssert.Contains("+16%", descEn);
            StringAssert.Contains("Plenitude Cósmica \u2014 Genesis", descEn);
            Assert.AreEqual(string.Empty, effEn, $"Expected duplicate skill effect line to be suppressed [EN]; desc='{descEn}', eff='{effEn}'.");
        }

        [Test]
        public void ModalTextCatalog_ArabicQueuedCountLabel_DualPlusAndTanwin()
        {
            string arTwo = TreasureChestModalTextCatalog.QueuedCountLabel(GameLanguage.AR, 2);
            AssertCleanUiText(arTwo, "QueuedCountLabel(AR, 2)");
            Assert.IsTrue(arTwo.StartsWith("+", StringComparison.Ordinal),
                $"Expected Arabic QueuedCountLabel(2) to start with '+', got '{arTwo}'.");

            string arEleven = TreasureChestModalTextCatalog.QueuedCountLabel(GameLanguage.AR, 11);
            AssertCleanUiText(arEleven, "QueuedCountLabel(AR, 11)");
            StringAssert.Contains("صندوقًا", arEleven,
                $"Expected Arabic QueuedCountLabel(11) to contain 'صندوقًا', got '{arEleven}'.");
        }

        [Test]
        public void DisplayCatalog_FrenchProdEgg_UsesOeLigature()
        {
            ItemDefinition eggDef = ItemCatalog.Get("prod_egg");
            Assert.IsNotNull(eggDef, "Item 'prod_egg' should exist in ItemCatalog.");

            string frDesc = TreasureChestDisplayCatalog.ResolveItemDescription("prod_egg", eggDef, GameLanguage.FR);
            AssertCleanUiText(frDesc, "Description(prod_egg, FR)");
            StringAssert.Contains("Œuf", frDesc,
                $"Expected FR 'prod_egg' description to contain 'Œuf', got '{frDesc}'.");
            StringAssert.DoesNotContain("Oeuf", frDesc,
                $"Expected FR 'prod_egg' description not to contain ASCII 'Oeuf', got '{frDesc}'.");
        }

        // ------------------------------------------------------------------
        // Regression tests (#3035-#3037 / #3050)
        // ------------------------------------------------------------------

        [Test]
        public void ProgressState_AndTrilogy_TrimAndCaseInsensitiveChestIdDedupe()
        {
            var progress = new TreasureChestProgressState();
            Assert.IsTrue(progress.MarkOpened("chest_trim_01 ", false, TreasureChestKind.Common));
            Assert.IsTrue(progress.IsOpened("chest_trim_01"));
            Assert.IsTrue(progress.IsOpened(" CHEST_TRIM_01 "));
            Assert.IsFalse(progress.MarkOpened("CHEST_TRIM_01", false, TreasureChestKind.Common));
            Assert.AreEqual(1, progress.TotalChestsOpened);
            Assert.AreEqual(1, progress.OpenedChestIds.Count);

            var dynA = new TreasureChestWorldNode
            {
                ChestId = " super_trim_01 ",
                PlanetId = "planet_khardun",
                DisplayName = "Super Baú",
                Kind = TreasureChestKind.Super,
                IsDynamicDrop = true
            };
            var dynB = new TreasureChestWorldNode
            {
                ChestId = "SUPER_TRIM_01",
                PlanetId = "planet_khardun",
                DisplayName = "Super Baú",
                Kind = TreasureChestKind.Super,
                IsDynamicDrop = true
            };

            progress.AddPendingDynamicChest(dynA);
            progress.AddPendingDynamicChest(dynB);
            Assert.AreEqual(1, progress.PendingDynamicChests.Count);
            Assert.AreEqual(1, progress.TotalSuperChestsDropped);
            Assert.IsNotNull(progress.FindPendingDynamicChest("super_trim_01"));
            Assert.IsNotNull(TreasureChestCatalog.FindChestNodeById(" super_trim_01 ", "planet_khardun", progress));
            Assert.IsTrue(progress.RemovePendingDynamicChest(" SUPER_TRIM_01 "));
            Assert.AreEqual(0, progress.PendingDynamicChests.Count);

            Assert.IsTrue(progress.MarkOpened(" super_opened_trim ", false, TreasureChestKind.Super));
            progress.AddPendingDynamicChest(new TreasureChestWorldNode
            {
                ChestId = "SUPER_OPENED_TRIM",
                PlanetId = "planet_khardun",
                Kind = TreasureChestKind.Super,
                IsDynamicDrop = true
            });
            Assert.AreEqual(0, progress.PendingDynamicChests.Count);
            Assert.AreEqual(1, progress.TotalSuperChestsDropped);

            var trilogy = new Chapter01TrilogyProgressState();
            Assert.IsTrue(trilogy.TryOpenChestOnce(" Socket_Chest_M "));
            Assert.IsTrue(trilogy.IsChestOpened("socket_chest_m"));
            Assert.IsTrue(trilogy.IsChestOpened(" SOCKET_CHEST_M "));
            Assert.IsFalse(trilogy.TryOpenChestOnce("SOCKET_CHEST_M"));
            Assert.AreEqual(1, trilogy.OpenedChestSocketIds.Count);
        }

        [Test]
        public void DisplayCatalog_FormatChestHeader_RetainsKragAndTrimsDanglingDash()
        {
            var kragSuper = new TreasureChestOpenResult
            {
                Ok = true,
                ChestId = "super_krag",
                ChestKind = TreasureChestKind.Super,
                ChestDisplayName = "Super Baú \u2014 Krag (Elite)"
            };
            foreach (GameLanguage lang in new[] { GameLanguage.BR, GameLanguage.EN })
            {
                ChestSourcePresentation header = TreasureChestDisplayCatalog.FormatChestHeader(kragSuper, lang);
                AssertCleanUiText(header.Title, $"KragHeader[{lang}]");
                StringAssert.Contains("Krag", header.Title, $"Expected 'Krag' retained in [{lang}]: '{header.Title}'.");
                Assert.IsFalse(header.Title.TrimEnd().EndsWith("\u2014", StringComparison.Ordinal),
                    $"Dangling em-dash in [{lang}]: '{header.Title}'.");
            }

            var tieredPrefix = new TreasureChestOpenResult
            {
                Ok = true,
                ChestId = "common_krag_t2",
                ChestKind = TreasureChestKind.Common,
                ChestDisplayName = "Baú (T2) \u2014 Krag"
            };
            ChestSourcePresentation tieredHeader = TreasureChestDisplayCatalog.FormatChestHeader(tieredPrefix, GameLanguage.BR);
            AssertCleanUiText(tieredHeader.Title, "TieredKragHeader[BR]");
            StringAssert.Contains("Krag", tieredHeader.Title);

            var miniBossDashOnly = new TreasureChestOpenResult
            {
                Ok = true,
                ChestId = "common_miniboss_dangling",
                ChestKind = TreasureChestKind.Common,
                ChestDisplayName = "Baú do Tesouro \u2014 (Mini-Chefe)"
            };
            foreach (GameLanguage lang in new[] { GameLanguage.BR, GameLanguage.EN })
            {
                ChestSourcePresentation header = TreasureChestDisplayCatalog.FormatChestHeader(miniBossDashOnly, lang);
                AssertCleanUiText(header.Title, $"DanglingDashHeader[{lang}]");
                Assert.IsTrue(header.IsMiniBoss, $"Expected IsMiniBoss=true for [{lang}].");
                StringAssert.DoesNotContain("\u2014", header.Title,
                    $"Dangling em-dash remained in [{lang}]: '{header.Title}'.");
            }
        }

        [Test]
        public void DisplayCatalog_FormatStaticChestTitle_OnlySocketChestCUnderscoreIsAncestral()
        {
            foreach (GameLanguage lang in AllLanguages)
            {
                string plainC = TreasureChestDisplayCatalog.FormatStaticChestTitle("Socket_Chest_C", lang);
                string subC = TreasureChestDisplayCatalog.FormatStaticChestTitle("Socket_Chest_C_North", lang);
                AssertCleanUiText(plainC, $"FormatStaticChestTitle(Socket_Chest_C, {lang})");
                AssertCleanUiText(subC, $"FormatStaticChestTitle(Socket_Chest_C_North, {lang})");
                Assert.AreEqual(TreasureChestModalTextCatalog.CommonChestTitle(lang), plainC,
                    $"Plain Socket_Chest_C must use common chest title [{lang}], got '{plainC}'.");
                Assert.AreNotEqual(subC, plainC,
                    $"Plain Socket_Chest_C must differ from Socket_Chest_C_North [{lang}].");
            }

            Assert.AreNotEqual("Baú Ancestral", TreasureChestDisplayCatalog.FormatStaticChestTitle("Socket_Chest_C", GameLanguage.BR));
            Assert.AreEqual("Baú Ancestral", TreasureChestDisplayCatalog.FormatStaticChestTitle("Socket_Chest_C_North", GameLanguage.BR));
            Assert.AreEqual("Baú Ancestral", TreasureChestDisplayCatalog.FormatStaticChestTitle("Socket_Chest_C_01", GameLanguage.BR));
        }

        [Test]
        public void ModalTextCatalog_ChanceChip_AndSuperSummary_NeverPrint3xForCommonLoot()
        {
            foreach (GameLanguage lang in AllLanguages)
            {
                string chip67 = TreasureChestModalTextCatalog.ChanceChip(lang, 6.7, true);
                AssertCleanUiText(chip67, $"ChanceChip(6.7,true)[{lang}]");
                Assert.IsFalse(
                    chip67.IndexOf("3x", StringComparison.OrdinalIgnoreCase) >= 0
                    || chip67.Contains("3\u00D7")
                    || chip67.Contains("3\u500D"),
                    $"Super CommonLoot 6.7% chip must not claim 3x [{lang}]: '{chip67}'.");

                string expectedMult = lang == GameLanguage.CH ? "3\u500D" : "3x";
                foreach (double boosted in new[] { 0.3, 3.0, 15.0 })
                {
                    string chip = TreasureChestModalTextCatalog.ChanceChip(lang, boosted, true);
                    StringAssert.Contains(expectedMult, chip,
                        $"Expected '{expectedMult}' on boosted super chance {boosted}% [{lang}]: '{chip}'.");
                }
            }

            TreasureChestCatalog.EnsureInitialized();
            TreasureChestOpenResult superCommon = null;
            for (int seed = 1; seed <= 2000 && superCommon == null; seed++)
            {
                var res = TreasureChestCatalog.RollChestContents(
                    $"super_common_{seed}",
                    "planet_khardun",
                    new Random(seed * 37),
                    planetDangerLevel: 2,
                    chestKind: TreasureChestKind.Super);
                if (res.RolledBracket == TreasureChestRewardTier.CommonLoot)
                    superCommon = res;
            }

            Assert.IsNotNull(superCommon, "Expected at least one Super CommonLoot roll within 2000 seeds.");
            StringAssert.Contains("6,7%", superCommon.SummaryMessage);
            Assert.IsFalse(
                superCommon.SummaryMessage.IndexOf("(3x)", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Super CommonLoot SummaryMessage must not print '(3x)': '{superCommon.SummaryMessage}'.");
        }

        [Test]
        public void Catalog_FindChestNodeById_RespectsPlanetId_NoTerraVerdeFallback_AndResolvesSecretAether()
        {
            TreasureChestCatalog.EnsureInitialized();

            var progress = new TreasureChestProgressState();
            progress.AddPendingDynamicChest(new TreasureChestWorldNode
            {
                ChestId = "dyn_kd_only",
                PlanetId = "planet_khardun",
                DisplayName = "Super Baú",
                Kind = TreasureChestKind.Super,
                IsDynamicDrop = true
            });

            Assert.IsNotNull(TreasureChestCatalog.FindChestNodeById("dyn_kd_only", "planet_khardun", progress));
            Assert.IsNull(TreasureChestCatalog.FindChestNodeById("dyn_kd_only", "planet_oceania", progress));
            Assert.IsNotNull(TreasureChestCatalog.FindChestNodeById("dyn_kd_only", null, progress));

            Assert.IsNotNull(TreasureChestCatalog.FindChestNodeById("chest_planet_terra_verde_01", "planet_terra_verde", null));
            Assert.IsNull(TreasureChestCatalog.FindChestNodeById("chest_planet_terra_verde_01", "planet_unknown_xyz", null),
                "Unknown planetId must not fall back to planet_terra_verde static chests.");

            PlanetChestLootTable aetherTable = TreasureChestCatalog.GetTableForPlanet("planet_secret_aether");
            Assert.IsNotNull(aetherTable);
            Assert.AreEqual("planet_secret_aether", aetherTable.PlanetId);

            List<TreasureChestWorldNode> aetherChests = TreasureChestCatalog.GetChestsForPlanet("planet_secret_aether");
            Assert.IsNotNull(aetherChests);
            Assert.IsNotEmpty(aetherChests);
            for (int i = 0; i < aetherChests.Count; i++)
                Assert.AreEqual("planet_secret_aether", aetherChests[i].PlanetId);
            Assert.IsNotNull(TreasureChestCatalog.FindChestNodeById(aetherChests[0].ChestId, "planet_secret_aether", null));
        }

        [Test]
        public void Catalog_RollRewardBracket_RejectsNonFinite_AndAddOrMergeDropDoesNotStackMaxStackOne()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                TreasureChestCatalog.RollRewardBracket(double.NaN, TreasureChestKind.Common));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                TreasureChestCatalog.RollRewardBracket(double.NaN, TreasureChestKind.Super));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                TreasureChestCatalog.RollRewardBracket(double.PositiveInfinity, TreasureChestKind.Common));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                TreasureChestCatalog.RollRewardBracket(double.NegativeInfinity, TreasureChestKind.Super));

            ItemDefinition nonStackable = ItemCatalog.Get("eq_exoarmor");
            ItemDefinition stackable = ItemCatalog.Get("ore_iron");
            Assert.IsNotNull(nonStackable);
            Assert.AreEqual(1, nonStackable.MaxStack);
            Assert.IsNotNull(stackable);
            Assert.Greater(stackable.MaxStack, 1);

            MethodInfo addOrMerge = typeof(TreasureChestCatalog).GetMethod(
                "AddOrMergeDrop",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(addOrMerge, "Expected private static AddOrMergeDrop helper on TreasureChestCatalog.");

            var drops = new List<RolledDropResult>();
            var rolledIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            addOrMerge.Invoke(null, new object[] { drops, rolledIds, "eq_exoarmor", 1, EquipmentRarityTier.Normal });
            addOrMerge.Invoke(null, new object[] { drops, rolledIds, "eq_exoarmor", 1, EquipmentRarityTier.Normal });
            Assert.IsNotEmpty(drops);
            foreach (RolledDropResult drop in drops)
            {
                if (string.Equals(drop.ItemId, "eq_exoarmor", StringComparison.OrdinalIgnoreCase))
                    Assert.AreEqual(1, drop.Quantity, "AddOrMergeDrop must never stack a MaxStack == 1 item above Quantity 1.");
            }

            addOrMerge.Invoke(null, new object[] { drops, rolledIds, "ore_iron", 2, EquipmentRarityTier.Normal });
            addOrMerge.Invoke(null, new object[] { drops, rolledIds, "ore_iron", 3, EquipmentRarityTier.Normal });
            RolledDropResult oreRow = drops.Find(d => d != null && string.Equals(d.ItemId, "ore_iron", StringComparison.OrdinalIgnoreCase));
            Assert.IsNotNull(oreRow);
            Assert.AreEqual(5, oreRow.Quantity, "Stackable items should still merge quantities in AddOrMergeDrop.");
        }

        [Test]
        public void ApproachFacing_Offset180_SanitizesNonFinite_AndCamDotBeatsHugeRun()
        {
            Assert.AreEqual(180f, TreasureChestApproachFacing.ModelFrontYawOffsetDegrees, 1e-4f);
            Assert.AreEqual(0f, TreasureChestApproachFacing.Normalize180(float.NaN), 1e-4f);
            Assert.AreEqual(0f, TreasureChestApproachFacing.Normalize180(float.PositiveInfinity), 1e-4f);
            Assert.AreEqual(0f, TreasureChestApproachFacing.Normalize180(float.NegativeInfinity), 1e-4f);

            const int w = 320;
            const int h = 8;
            var walkable = new bool[w, h];
            for (int x = 2; x < w; x++)
            {
                walkable[x, 1] = true;
                walkable[x, 2] = true;
                walkable[x, 3] = true;
            }
            walkable[2, 4] = true;

            float yaw = TreasureChestApproachFacing.ComputeYawDegrees(walkable, w, h, 2, 2);
            Assert.IsTrue(
                TreasureChestApproachFacing.YawMatches(yaw, 180f),
                $"Huge East openScore must not overpower South camera alignment (180f); got {yaw}.");
        }

        [Test]
        public void ModalTextCatalog_ArabicItemsCountLabel_Mod100Pluralization()
        {
            string arTwo = TreasureChestModalTextCatalog.ItemsCountLabel(GameLanguage.AR, 2);
            AssertCleanUiText(arTwo, "ItemsCountLabel(AR, 2)");
            Assert.AreEqual("مكافأتان", arTwo);

            string ar102 = TreasureChestModalTextCatalog.ItemsCountLabel(GameLanguage.AR, 102);
            AssertCleanUiText(ar102, "ItemsCountLabel(AR, 102)");
            StringAssert.Contains("102", ar102);
            StringAssert.Contains("مكافأة", ar102);
            StringAssert.DoesNotContain("مكافأتان", ar102);

            string ar105 = TreasureChestModalTextCatalog.ItemsCountLabel(GameLanguage.AR, 105);
            AssertCleanUiText(ar105, "ItemsCountLabel(AR, 105)");
            StringAssert.Contains("105", ar105);
            StringAssert.Contains("مكافآت", ar105);

            string ar111 = TreasureChestModalTextCatalog.ItemsCountLabel(GameLanguage.AR, 111);
            AssertCleanUiText(ar111, "ItemsCountLabel(AR, 111)");
            StringAssert.Contains("111", ar111);
            StringAssert.Contains("مكافأة", ar111);
        }

        [Test]
        public void SaveRepository_SourceGuard_ClonesTreasureChestsSnapshot()
        {
            string path = FindRepoFile("Game/Assets/Scripts/Backend/SaveRepository.cs", "Assets/Scripts/Backend/SaveRepository.cs");
            Assert.IsNotNull(path, "Could not locate SaveRepository.cs from current working directory.");

            string src = File.ReadAllText(path);
            StringAssert.Contains("TreasureChests = CloneTreasureChestState(session.TreasureChests)", src);
            StringAssert.DoesNotContain("TreasureChests = session.TreasureChests,", src);
            StringAssert.Contains("private static TreasureChestProgressState CloneTreasureChestState(TreasureChestProgressState source)", src);
            StringAssert.Contains("new List<string>(source.OpenedChestIds)", src);
            StringAssert.Contains("new TreasureChestWorldNode", src);
        }

        private static string FindRepoFile(string fromRepoRoot, string fromGameRoot)
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candA = Path.Combine(dir, fromRepoRoot);
                if (File.Exists(candA)) return candA;
                string candB = Path.Combine(dir, fromGameRoot);
                if (File.Exists(candB)) return candB;
                DirectoryInfo parent = Directory.GetParent(dir);
                dir = parent != null ? parent.FullName : null;
            }
            return null;
        }
    }
}
