using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class BossBuffWarningSystemTests
    {
        private static readonly GameLanguage[] ExpectedLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        private static readonly PlanetDiscover.Core.Items.PotionBuffCategory[] AllBuffCategories =
        {
            PlanetDiscover.Core.Items.PotionBuffCategory.CosmicElixir,
            PlanetDiscover.Core.Items.PotionBuffCategory.OffensivePhysical,
            PlanetDiscover.Core.Items.PotionBuffCategory.OffensiveMagical,
            PlanetDiscover.Core.Items.PotionBuffCategory.DefensiveGuard,
            PlanetDiscover.Core.Items.PotionBuffCategory.PrecisionCritical,
            PlanetDiscover.Core.Items.PotionBuffCategory.AgilityHaste,
            PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen,
            PlanetDiscover.Core.Items.PotionBuffCategory.ManaRegen,
            PlanetDiscover.Core.Items.PotionBuffCategory.StatusImmunity,
            PlanetDiscover.Core.Items.PotionBuffCategory.ProgressionAndLoot
        };

        private static readonly Regex StandaloneEcoRegex =
            new Regex(@"\bECO\b", RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRegex =
            new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})", RegexOptions.Compiled);

        private static readonly Regex CssForbiddenRulesRegex =
            new Regex(@"\b(linear-gradient|radial-gradient|box-shadow)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex MetaGuidRegex =
            new Regex(@"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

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

        private static string FindForbiddenGlyphInText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                if (IsForbiddenIconCodePoint(cp))
                    return $"U+{cp:X4}";
            }
            return null;
        }

        private static string ResolveRepoRootOrNull()
        {
            string[] seeds =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Resources")))
                        return dir;
                    var parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }
            return null;
        }

        private static string RequireRepoRoot()
        {
            string root = ResolveRepoRootOrNull();
            if (string.IsNullOrEmpty(root))
                Assert.Ignore("Repository root not accessible from current test directory.");
            return root;
        }

        private static string OverlayRelativePath()
        {
            return Path.Combine("Game", "Assets", "Scripts", "Present" + "ation", "UI", "BossBuffWarningModalOverlay.cs");
        }

        private static string StripCssComments(string css)
        {
            return Regex.Replace(
                css,
                @"/\*[\s\S]*?\*/",
                m => new string('\n', m.Value.Count(ch => ch == '\n')));
        }

        private static void ScanSourceFileForForbiddenGlyphs(string fullPath, string label, bool isUss, List<string> violations)
        {
            string raw = File.ReadAllText(fullPath);
            string[] lines = isUss ? StripCssComments(raw).Split('\n') : raw.Split('\n');

            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string codeLine = line;

                if (!isUss)
                {
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                        continue;

                    int commentIdx = FindCSharpLineCommentStart(line);
                    if (commentIdx >= 0)
                        codeLine = line.Substring(0, commentIdx);
                }

                string literalBad = FindForbiddenGlyphInText(codeLine);
                if (literalBad != null)
                    violations.Add($"{label}:{lineIdx + 1} literal {literalBad}");

                foreach (Match m in UnicodeEscapeRegex.Matches(codeLine))
                {
                    string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                    int cp = Convert.ToInt32(hex, 16);
                    if (IsForbiddenIconCodePoint(cp))
                        violations.Add($"{label}:{lineIdx + 1} escape U+{cp:X4}");
                }
            }
        }

        private static int FindCSharpLineCommentStart(string line)
        {
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }
                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { i++; continue; }
                        if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\') { i++; continue; }
                        if (c == '"') inString = false;
                    }
                    continue;
                }

                if (c == '/' && i + 1 < line.Length && line[i + 1] == '/')
                    return i;
                if (c == '\'')
                {
                    inChar = true;
                    continue;
                }
                if (c == '"')
                {
                    inString = true;
                    inVerbatim = (i >= 1 && line[i - 1] == '@')
                        || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                }
            }
            return -1;
        }

        private static PlanetDiscover.Core.Combat.CombatUnitState CreateUnit()
        {
            return new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "hero_test",
                Name = "Tester",
                Level = 10,
                BaseMaxHp = 500,
                CurrentHp = 500,
                BaseMaxMp = 200,
                CurrentMp = 200
            };
        }

        private static void AddInventoryStack(PlanetDiscover.Core.Items.InventorySystem inv, string itemId, int qty)
        {
            inv.Stacks.Add(new PlanetDiscover.Core.Items.ItemStack
            {
                ItemId = itemId,
                Quality = PlanetDiscover.Core.Items.ItemQuality.Normal,
                Quantity = qty
            });
        }

        private static void AddBackpackStack(PlanetDiscover.Core.Items.MedicalBackpackState bp, string itemId, int qty)
        {
            bp.StoredItems.Add(new PlanetDiscover.Core.Items.ItemStack
            {
                ItemId = itemId,
                Quality = PlanetDiscover.Core.Items.ItemQuality.Normal,
                Quantity = qty
            });
        }

        [Test]
        public void Localization_SupportsAllSevenLanguages_WithCorrectFontAndRtlFlags()
        {
            Assert.AreEqual(7, BossBuffWarningLocalizationCatalog.AllLanguages.Count);
            CollectionAssert.AreEquivalent(ExpectedLanguages, BossBuffWarningLocalizationCatalog.AllLanguages.ToArray());

            foreach (var lang in ExpectedLanguages)
            {
                bool expectedFallback = lang == GameLanguage.CH || lang == GameLanguage.AR;
                bool expectedRtl = lang == GameLanguage.AR;

                Assert.AreEqual(expectedFallback, BossBuffWarningLocalizationCatalog.RequiresUnicodeFallbackFont(lang),
                    $"RequiresUnicodeFallbackFont mismatch for {lang}");
                Assert.AreEqual(expectedRtl, BossBuffWarningLocalizationCatalog.IsRightToLeft(lang),
                    $"IsRightToLeft mismatch for {lang}");
            }
        }

        [Test]
        public void Localization_AllMethodsReturnNonEmpty_Distinct_EcoFree_AndGlyphCleanStrings()
        {
            var headlines = new HashSet<string>(StringComparer.Ordinal);
            var proceeds = new HashSet<string>(StringComparer.Ordinal);
            var allProducedStrings = new List<string>();

            void Record(string label, string value)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Empty string returned for {label}");
                Assert.IsNull(FindForbiddenGlyphInText(value), $"Forbidden glyph in {label}: '{value}'");
                Assert.IsFalse(StandaloneEcoRegex.IsMatch(value), $"Standalone 'ECO' found in {label}: '{value}'");
                allProducedStrings.Add(value);
            }

            foreach (var lang in ExpectedLanguages)
            {
                string kickerFinal = BossBuffWarningLocalizationCatalog.GetKicker(lang, true);
                string kickerMini = BossBuffWarningLocalizationCatalog.GetKicker(lang, false);
                Record($"{lang}.GetKicker(true)", kickerFinal);
                Record($"{lang}.GetKicker(false)", kickerMini);
                Assert.AreNotEqual(kickerFinal, kickerMini, $"{lang}: final vs mini kicker must differ");

                string headline = BossBuffWarningLocalizationCatalog.GetHeadline(lang);
                Record($"{lang}.GetHeadline", headline);
                headlines.Add(headline);

                string bodyFinal = BossBuffWarningLocalizationCatalog.GetWarningBody(lang, "Colosso", 10, true);
                string bodyMini = BossBuffWarningLocalizationCatalog.GetWarningBody(lang, "Alpha", 6, false);
                string bodyNoLevel = BossBuffWarningLocalizationCatalog.GetWarningBody(lang, "", 0, true);
                string bodyNoLevelMini = BossBuffWarningLocalizationCatalog.GetWarningBody(lang, null, -2, false);
                Record($"{lang}.GetWarningBody(final)", bodyFinal);
                Record($"{lang}.GetWarningBody(mini)", bodyMini);
                Record($"{lang}.GetWarningBody(noLevel)", bodyNoLevel);
                Record($"{lang}.GetWarningBody(noLevelMini)", bodyNoLevelMini);
                StringAssert.Contains("Colosso", bodyFinal);
                StringAssert.Contains("10", bodyFinal);
                StringAssert.Contains("Alpha", bodyMini);
                StringAssert.Contains("6", bodyMini);

                string levelBadge = BossBuffWarningLocalizationCatalog.GetLevelBadge(lang, 10);
                Record($"{lang}.GetLevelBadge(10)", levelBadge);
                StringAssert.Contains("10", levelBadge);
                Assert.AreEqual(string.Empty, BossBuffWarningLocalizationCatalog.GetLevelBadge(lang, 0));
                Assert.AreEqual(string.Empty, BossBuffWarningLocalizationCatalog.GetLevelBadge(lang, -5));

                string meter = BossBuffWarningLocalizationCatalog.GetBuffMeterLabel(lang, 3, 10);
                string meterNeg = BossBuffWarningLocalizationCatalog.GetBuffMeterLabel(lang, -2, -4);
                Record($"{lang}.GetBuffMeterLabel", meter);
                Record($"{lang}.GetBuffMeterLabel(neg)", meterNeg);
                StringAssert.Contains("3", meter);
                StringAssert.Contains("10", meter);
                StringAssert.Contains("0", meterNeg);

                var categoryLabels = new HashSet<string>(StringComparer.Ordinal);
                foreach (var cat in AllBuffCategories)
                {
                    string catLabel = BossBuffWarningLocalizationCatalog.GetCategoryLabel(lang, cat);
                    Record($"{lang}.GetCategoryLabel({cat})", catLabel);
                    Assert.IsTrue(categoryLabels.Add(catLabel), $"{lang}: duplicate category label '{catLabel}' for {cat}");
                }
                Record($"{lang}.GetCategoryLabel(None)",
                    BossBuffWarningLocalizationCatalog.GetCategoryLabel(lang, PlanetDiscover.Core.Items.PotionBuffCategory.None));

                Record($"{lang}.GetSectionReadyTitle", BossBuffWarningLocalizationCatalog.GetSectionReadyTitle(lang));
                Record($"{lang}.GetSectionBonusFoodTitle", BossBuffWarningLocalizationCatalog.GetSectionBonusFoodTitle(lang));

                string stActive = BossBuffWarningLocalizationCatalog.GetStatusActive(lang);
                string stReady = BossBuffWarningLocalizationCatalog.GetStatusReady(lang);
                string stOptional = BossBuffWarningLocalizationCatalog.GetStatusOptional(lang);
                string stMissing = BossBuffWarningLocalizationCatalog.GetStatusMissing(lang);
                Record($"{lang}.GetStatusActive", stActive);
                Record($"{lang}.GetStatusReady", stReady);
                Record($"{lang}.GetStatusOptional", stOptional);
                Record($"{lang}.GetStatusMissing", stMissing);
                Assert.AreEqual(4, new HashSet<string>(new[] { stActive, stReady, stOptional, stMissing }, StringComparer.Ordinal).Count,
                    $"{lang}: all 4 status labels must be distinct");

                Record($"{lang}.GetNoPotionsTitle", BossBuffWarningLocalizationCatalog.GetNoPotionsTitle(lang));
                string hintKoor = BossBuffWarningLocalizationCatalog.GetNoPotionsHint(lang, true);
                string hintGeneric = BossBuffWarningLocalizationCatalog.GetNoPotionsHint(lang, false);
                Record($"{lang}.GetNoPotionsHint(true)", hintKoor);
                Record($"{lang}.GetNoPotionsHint(false)", hintGeneric);
                Assert.AreNotEqual(hintKoor, hintGeneric, $"{lang}: Koor hint must differ from generic hint");

                string useAll = BossBuffWarningLocalizationCatalog.GetUseAllButtonLabel(lang, 5);
                string useAllNeg = BossBuffWarningLocalizationCatalog.GetUseAllButtonLabel(lang, -1);
                Record($"{lang}.GetUseAllButtonLabel(5)", useAll);
                Record($"{lang}.GetUseAllButtonLabel(-1)", useAllNeg);
                StringAssert.Contains("5", useAll);
                StringAssert.Contains("0", useAllNeg);

                Record($"{lang}.GetAllBuffsActiveButtonLabel", BossBuffWarningLocalizationCatalog.GetAllBuffsActiveButtonLabel(lang));

                string openInv = BossBuffWarningLocalizationCatalog.GetOpenInventoryButtonLabel(lang);
                Record($"{lang}.GetOpenInventoryButtonLabel", openInv);
                StringAssert.Contains("[I]", openInv);

                string proceed = BossBuffWarningLocalizationCatalog.GetProceedButtonLabel(lang);
                Record($"{lang}.GetProceedButtonLabel", proceed);
                proceeds.Add(proceed);

                Record($"{lang}.GetDontShowAgainLabel", BossBuffWarningLocalizationCatalog.GetDontShowAgainLabel(lang));

                string quickSlots = BossBuffWarningLocalizationCatalog.GetQuickSlotsHint(lang);
                Record($"{lang}.GetQuickSlotsHint", quickSlots);
                StringAssert.Contains("R", quickSlots);
                StringAssert.Contains("T", quickSlots);
                StringAssert.Contains("G", quickSlots);
                StringAssert.Contains("V", quickSlots);
                StringAssert.Contains("F4", quickSlots);

                string batch1 = BossBuffWarningLocalizationCatalog.GetBatchUsedToast(lang, 1);
                string batch2 = BossBuffWarningLocalizationCatalog.GetBatchUsedToast(lang, 2);
                string batch4 = BossBuffWarningLocalizationCatalog.GetBatchUsedToast(lang, 4);
                string batchNeg = BossBuffWarningLocalizationCatalog.GetBatchUsedToast(lang, -3);
                Record($"{lang}.GetBatchUsedToast(1)", batch1);
                Record($"{lang}.GetBatchUsedToast(2)", batch2);
                Record($"{lang}.GetBatchUsedToast(4)", batch4);
                Record($"{lang}.GetBatchUsedToast(-3)", batchNeg);
                StringAssert.Contains("4", batch4);
                StringAssert.Contains("0", batchNeg);

                string single = BossBuffWarningLocalizationCatalog.GetSingleUsedToast(lang, "Elixir Solar");
                string singleBlank = BossBuffWarningLocalizationCatalog.GetSingleUsedToast(lang, "   ");
                Record($"{lang}.GetSingleUsedToast", single);
                Record($"{lang}.GetSingleUsedToast(blank)", singleBlank);
                StringAssert.Contains("Elixir Solar", single);

                string foodTag = BossBuffWarningLocalizationCatalog.GetSolidFoodTag(lang);
                string drinkTag = BossBuffWarningLocalizationCatalog.GetDrinkTag(lang);
                Record($"{lang}.GetSolidFoodTag", foodTag);
                Record($"{lang}.GetDrinkTag", drinkTag);
                Assert.AreNotEqual(foodTag, drinkTag, $"{lang}: food and drink tags must differ");

                Record($"{lang}.GetCloseAriaLabel", BossBuffWarningLocalizationCatalog.GetCloseAriaLabel(lang));
            }

            Assert.GreaterOrEqual(headlines.Count, 6, "Headlines should be localized distinctively across language families.");
            Assert.GreaterOrEqual(proceeds.Count, 6, "Proceed labels should be localized distinctively across language families.");
            Assert.AreNotEqual(
                BossBuffWarningLocalizationCatalog.GetSectionBonusFoodTitle(GameLanguage.BR),
                BossBuffWarningLocalizationCatalog.GetSectionBonusFoodTitle(GameLanguage.PT),
                "BR and PT should preserve distinct regional copy where expected.");
            Assert.AreNotEqual(
                BossBuffWarningLocalizationCatalog.GetStatusMissing(GameLanguage.BR),
                BossBuffWarningLocalizationCatalog.GetStatusMissing(GameLanguage.PT));
            Assert.AreNotEqual(
                BossBuffWarningLocalizationCatalog.GetDontShowAgainLabel(GameLanguage.BR),
                BossBuffWarningLocalizationCatalog.GetDontShowAgainLabel(GameLanguage.PT));
            Assert.Greater(allProducedStrings.Count, 200);
        }

        [Test]
        public void SourceFiles_ContainZeroBrokenUnicodeEmojisOrForbiddenEscapes()
        {
            string repoRoot = RequireRepoRoot();
            string[] files =
            {
                Path.Combine("Game", "Assets", "Scripts", "Core", "Combat", "BossBuffWarningRules.cs"),
                Path.Combine("Game", "Assets", "Scripts", "Core", "Combat", "BossBuffWarningCatalog.cs"),
                Path.Combine("Game", "Assets", "Scripts", "Core", "Localization", "BossBuffWarningLocalizationCatalog.cs"),
                OverlayRelativePath(),
                Path.Combine("Game", "Assets", "Resources", "UI", "BossBuffWarningModal.uss")
            };

            var violations = new List<string>();
            foreach (string rel in files)
            {
                string full = Path.Combine(repoRoot, rel);
                Assert.IsTrue(File.Exists(full), $"Expected file missing: {rel}");
                bool isUss = rel.EndsWith(".uss", StringComparison.OrdinalIgnoreCase);
                ScanSourceFileForForbiddenGlyphs(full, rel.Replace('\\', '/'), isUss, violations);
            }

            Assert.IsEmpty(violations, "Forbidden Unicode glyphs or escapes detected:\n" + string.Join("\n", violations));
        }

        [Test]
        public void Rules_GetPotionPriorityScore_MatchesExpectedHierarchyAndExclusions()
        {
            int supreme = BossBuffWarningRules.GetPotionPriorityScore("pot_supreme_anu");
            int furyT2 = BossBuffWarningRules.GetPotionPriorityScore("pot_fury_t2");
            int furyT1 = BossBuffWarningRules.GetPotionPriorityScore("pot_fury_t1");
            int arcT2 = BossBuffWarningRules.GetPotionPriorityScore("pot_arcane_t2");
            int arcT1 = BossBuffWarningRules.GetPotionPriorityScore("pot_arcane_t1");
            int aegisT2 = BossBuffWarningRules.GetPotionPriorityScore("pot_aegis_t2");
            int reflectVeil = BossBuffWarningRules.GetPotionPriorityScore("pot_reflect_veil");
            int ironT1 = BossBuffWarningRules.GetPotionPriorityScore("pot_iron_t1");
            int phoenix = BossBuffWarningRules.GetPotionPriorityScore("pot_phoenix_serum");
            int vitalRegen = BossBuffWarningRules.GetPotionPriorityScore("pot_vital_regen");
            int healT6 = BossBuffWarningRules.GetPotionPriorityScore("pot_heal_t6");
            int healT1 = BossBuffWarningRules.GetPotionPriorityScore("pot_heal");
            int manaRare = BossBuffWarningRules.GetPotionPriorityScore("pot_mana_rare");
            int manaT1 = BossBuffWarningRules.GetPotionPriorityScore("pot_mana");

            Assert.Greater(supreme, furyT2);
            Assert.Greater(supreme, arcT2);
            Assert.Greater(supreme, aegisT2);
            Assert.Greater(supreme, phoenix);
            Assert.Greater(furyT2, furyT1);
            Assert.Greater(arcT2, arcT1);
            Assert.Greater(aegisT2, reflectVeil);
            Assert.Greater(reflectVeil, ironT1);
            Assert.Greater(phoenix, vitalRegen);
            Assert.Greater(vitalRegen, healT6);
            Assert.Greater(healT6, healT1);
            Assert.Greater(manaRare, manaT1);

            Assert.Less(BossBuffWarningRules.GetPotionPriorityScore("pot_oblivion"), 0);
            Assert.Less(BossBuffWarningRules.GetPotionPriorityScore("pot_ct"), 0);
            Assert.Less(BossBuffWarningRules.GetPotionPriorityScore(null), 0);
            Assert.Less(BossBuffWarningRules.GetPotionPriorityScore(""), 0);
            Assert.Less(BossBuffWarningRules.GetPotionPriorityScore("unknown_item_xyz"), 0);
        }

        [Test]
        public void Rules_CategoriesAndOptionalFlag_AreComplete()
        {
            Assert.AreEqual(10, BossBuffWarningRules.AllBuffCategories.Length);
            CollectionAssert.AreEquivalent(AllBuffCategories, BossBuffWarningRules.AllBuffCategories);
            Assert.AreEqual(PlanetDiscover.Core.Items.PotionBuffCategory.CosmicElixir, BossBuffWarningRules.AllBuffCategories[0]);

            foreach (var cat in AllBuffCategories)
            {
                bool expectedOptional = cat == PlanetDiscover.Core.Items.PotionBuffCategory.ProgressionAndLoot;
                Assert.AreEqual(expectedOptional, BossBuffWarningRules.IsOptionalProgressionCategory(cat), $"Category {cat}");
            }
        }

        [Test]
        public void Rules_BuildSnapshot_HandlesNullAndEmptyStoragesSafely()
        {
            var nullSnap = BossBuffWarningRules.BuildSnapshot(null, null, null);
            Assert.IsNotNull(nullSnap);
            Assert.AreEqual(10, nullSnap.TotalCategories);
            Assert.AreEqual(10, nullSnap.Categories.Count);
            Assert.IsFalse(nullSnap.HasAnyOwnedBuffPotion);
            Assert.AreEqual(0, nullSnap.TotalOwnedBuffPotions);
            Assert.AreEqual(0, nullSnap.ActivePotionBuffCount);
            Assert.AreEqual(0, nullSnap.ReadyCombatBuffCount);
            Assert.IsEmpty(nullSnap.RecommendedBatchDrinkIds);
            Assert.IsNull(nullSnap.BestSolidFood);
            Assert.IsNull(nullSnap.BestDrink);

            var unit = CreateUnit();
            var bp = new PlanetDiscover.Core.Items.MedicalBackpackState();
            var inv = new PlanetDiscover.Core.Items.InventorySystem();
            AddBackpackStack(bp, "pot_oblivion", 2);
            AddInventoryStack(inv, "pot_ct", 3);

            var emptySnap = BossBuffWarningRules.BuildSnapshot(unit, bp, inv, GameLanguage.EN);
            Assert.IsFalse(emptySnap.HasAnyOwnedBuffPotion);
            Assert.AreEqual(0, emptySnap.TotalOwnedBuffPotions);
            Assert.AreEqual(0, emptySnap.ReadyCombatBuffCount);
            Assert.IsEmpty(emptySnap.RecommendedBatchDrinkIds);
        }

        [Test]
        public void Rules_BuildSnapshot_PicksStrongestAcrossBothStorages_RespectsLocks_ExcludesOptional_AndPrefersSuperiorFood()
        {
            var unit = CreateUnit();
            var bp = new PlanetDiscover.Core.Items.MedicalBackpackState();
            var inv = new PlanetDiscover.Core.Items.InventorySystem();

            // DefensiveGuard: weaker in backpack, stronger in inventory (+ duplicate iron in backpack)
            AddBackpackStack(bp, "pot_iron_t1", 2);
            AddInventoryStack(inv, "pot_reflect_veil", 1);
            AddInventoryStack(inv, "pot_aegis_t2", 2);
            AddBackpackStack(bp, "pot_aegis_t2", 1);

            // OffensivePhysical: stronger in backpack, weaker in inventory
            AddBackpackStack(bp, "pot_fury_t2", 1);
            AddInventoryStack(inv, "pot_fury_t1", 5);

            // CosmicElixir: must appear first in recommended batch
            AddInventoryStack(inv, "pot_supreme_anu", 1);

            // VitalityRegen: already locked by active pot_heal_t2 even though phoenix serum is owned
            AddInventoryStack(inv, "pot_phoenix_serum", 2);
            unit.ActivePotionBuffs.Add(new PlanetDiscover.Core.Items.ActivePotionBuff
            {
                PotionId = "pot_heal_t2",
                Name = "Vital T2",
                Category = PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen,
                RemainingSeconds = 12f
            });

            // ManaRegen: expired buff must NOT lock slot; unit below MaxMp so mana regen is batchable
            unit.CurrentMp = 120;
            AddBackpackStack(bp, "pot_mana", 2);
            AddInventoryStack(inv, "pot_mana_rare", 1);
            unit.ActivePotionBuffs.Add(new PlanetDiscover.Core.Items.ActivePotionBuff
            {
                PotionId = "pot_mana",
                Name = "Expired Mana",
                Category = PlanetDiscover.Core.Items.PotionBuffCategory.ManaRegen,
                RemainingSeconds = 0f
            });

            // ProgressionAndLoot: optional, must NOT enter RecommendedBatchDrinkIds
            AddInventoryStack(inv, "pot_xp_boost", 3);

            // Excluded non-buff potions must never enter batch or count
            AddBackpackStack(bp, "pot_oblivion", 1);
            AddInventoryStack(inv, "pot_ct", 4);

            // Food & Drink: both normal and _superior present -> must pick _superior
            AddInventoryStack(inv, "food_atk_steak", 3);
            AddInventoryStack(inv, "food_atk_steak_superior", 1);
            AddInventoryStack(inv, "drink_void_lotus_elixir", 2);
            AddInventoryStack(inv, "drink_void_lotus_elixir_superior", 1);

            // Normal food active does NOT mark _superior as already active (can upgrade)
            unit.ActiveFoodBuffs.Add(new PlanetDiscover.Core.Combat.ActiveFoodBuff
            {
                FoodId = "food_atk_steak",
                Name = "Steak",
                IsDrink = false,
                RemainingSeconds = 200f
            });
            // Superior drink active marks _superior drink as already active
            unit.ActiveFoodBuffs.Add(new PlanetDiscover.Core.Combat.ActiveFoodBuff
            {
                FoodId = "drink_void_lotus_elixir_superior",
                Name = "Lotus Sup",
                IsDrink = true,
                IsSpecialFood = true,
                RemainingSeconds = 400f
            });

            var snap = BossBuffWarningRules.BuildSnapshot(unit, bp, inv, GameLanguage.BR);

            Assert.IsTrue(snap.HasAnyOwnedBuffPotion);
            Assert.AreEqual(1, snap.ActivePotionBuffCount);
            Assert.AreEqual(4, snap.ReadyCombatBuffCount);
            Assert.AreEqual("pot_supreme_anu", snap.RecommendedBatchDrinkIds[0], "CosmicElixir must lead batch.");
            CollectionAssert.AreEquivalent(
                new[] { "pot_supreme_anu", "pot_fury_t2", "pot_aegis_t2", "pot_mana_rare" },
                snap.RecommendedBatchDrinkIds);
            CollectionAssert.DoesNotContain(snap.RecommendedBatchDrinkIds, "pot_phoenix_serum");
            CollectionAssert.DoesNotContain(snap.RecommendedBatchDrinkIds, "pot_xp_boost");
            CollectionAssert.DoesNotContain(snap.RecommendedBatchDrinkIds, "pot_oblivion");
            CollectionAssert.DoesNotContain(snap.RecommendedBatchDrinkIds, "pot_ct");

            var defSlot = snap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.DefensiveGuard);
            Assert.AreEqual("pot_aegis_t2", defSlot.BestOwnedItemId);
            Assert.AreEqual(3, defSlot.BestOwnedCount, "Counts from backpack + inventory should combine.");

            var furySlot = snap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.OffensivePhysical);
            Assert.AreEqual("pot_fury_t2", furySlot.BestOwnedItemId);
            Assert.AreEqual(1, furySlot.BestOwnedCount);

            var vitSlot = snap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen);
            Assert.IsTrue(vitSlot.IsActive);
            Assert.IsFalse(vitSlot.CanDrinkBestOwned);
            Assert.AreEqual("pot_phoenix_serum", vitSlot.BestOwnedItemId);

            var manaSlot = snap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.ManaRegen);
            Assert.IsFalse(manaSlot.IsActive);
            Assert.IsTrue(manaSlot.CanDrinkBestOwned);
            Assert.AreEqual("pot_mana_rare", manaSlot.BestOwnedItemId);

            var xpSlot = snap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.ProgressionAndLoot);
            Assert.IsTrue(xpSlot.IsOptionalProgression);
            Assert.IsTrue(xpSlot.CanDrinkBestOwned);

            Assert.IsNotNull(snap.BestSolidFood);
            Assert.AreEqual("food_atk_steak_superior", snap.BestSolidFood.ItemId);
            Assert.IsFalse(snap.BestSolidFood.IsDrink);
            Assert.IsFalse(snap.BestSolidFood.IsAlreadyActive);

            Assert.IsNotNull(snap.BestDrink);
            Assert.AreEqual("drink_void_lotus_elixir_superior", snap.BestDrink.ItemId);
            Assert.IsTrue(snap.BestDrink.IsDrink);
            Assert.IsTrue(snap.BestDrink.IsAlreadyActive);
            Assert.AreEqual(400f, snap.BestDrink.ActiveRemainingSeconds);

            // Total owned buff potions: 2+1+2+1 (def) + 1+5 (fury) + 1 (supreme) + 2 (phoenix) + 2+1 (mana) + 3 (xp) = 21
            Assert.AreEqual(21, snap.TotalOwnedBuffPotions);
        }

        [Test]
        public void Rules_ShouldShowWarning_FullTruthTable()
        {
            for (int mask = 0; mask < 32; mask++)
            {
                bool featureEnabled = (mask & 1) != 0;
                bool hasShownForBoss = (mask & 2) != 0;
                bool isBossDefeated = (mask & 4) != 0;
                bool isModalBlocked = (mask & 8) != 0;
                bool isCutsceneOrTutorial = (mask & 16) != 0;

                bool expected = featureEnabled
                    && !hasShownForBoss
                    && !isBossDefeated
                    && !isModalBlocked
                    && !isCutsceneOrTutorial;

                bool actual = BossBuffWarningRules.ShouldShowWarning(
                    featureEnabled, hasShownForBoss, isBossDefeated, isModalBlocked, isCutsceneOrTutorial);

                Assert.AreEqual(expected, actual,
                    $"mask={mask} enabled={featureEnabled} shown={hasShownForBoss} defeated={isBossDefeated} blocked={isModalBlocked} cut={isCutsceneOrTutorial}");
            }
        }

        [Test]
        public void Rules_ShouldAutoTriggerForTarget_ExcludesDilemmaWaves()
        {
            for (int mask = 0; mask < 8; mask++)
            {
                bool isFinal = (mask & 1) != 0;
                bool isMini = (mask & 2) != 0;
                bool isDilemma = (mask & 4) != 0;

                bool expected = (isFinal || isMini) && !isDilemma;
                Assert.AreEqual(expected, BossBuffWarningRules.ShouldAutoTriggerForTarget(isFinal, isMini, isDilemma),
                    $"final={isFinal} mini={isMini} dilemma={isDilemma}");
            }
        }

        [Test]
        public void Rules_FormatCountdown_FormatsMinutesAndSecondsCleanly()
        {
            Assert.AreEqual("00:00", BossBuffWarningRules.FormatCountdown(0f));
            Assert.AreEqual("00:00", BossBuffWarningRules.FormatCountdown(-12f));
            Assert.AreEqual("00:00", BossBuffWarningRules.FormatCountdown(float.NaN));
            Assert.AreEqual("00:00", BossBuffWarningRules.FormatCountdown(float.PositiveInfinity));
            Assert.AreEqual("00:01", BossBuffWarningRules.FormatCountdown(0.2f));
            Assert.AreEqual("00:59", BossBuffWarningRules.FormatCountdown(59f));
            Assert.AreEqual("01:00", BossBuffWarningRules.FormatCountdown(60f));
            Assert.AreEqual("02:05", BossBuffWarningRules.FormatCountdown(125f));
            Assert.AreEqual("02:05", BossBuffWarningRules.FormatCountdown(124.2f));
        }

        [Test]
        public void Catalog_ContainsAllExpectedBosses_UniqueIds_SevenLangNames_AndExistingPortraits()
        {
            string[] requiredIds =
            {
                "boss_colosso",
                "mb_escorpiao_carmesim",
                "mb_cerbero_ossario",
                "mb_devorador_fauces",
                "mb_cao_basalto_magma",
                "khardun_general_dragao_tres_cabecas",
                "vm_boss_tree",
                "vm_boss_serpent",
                "vm_boss_glob",
                "vm_boss_vael",
                "ferrum_boss_kargos",
                "nozero_boss_sentinel",
                "miragem_boss_psychic_parasite",
                "vyr_boss_corrupted_alchemist",
                "fenda_boss_dark_cruiser_commander",
                "eclipse_boss_bicephalous_vanguard",
                "nevoa_boss_dreadnought_captain",
                "anu_boss_malakor"
            };

            var entries = BossBuffWarningCatalog.AllEntries;
            Assert.GreaterOrEqual(entries.Count, requiredIds.Length);

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.BossId));
                Assert.IsTrue(seen.Add(entry.BossId), $"Duplicate BossId in catalog: {entry.BossId}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.PortraitResourcePath), $"Empty portrait path for {entry.BossId}");

                foreach (var lang in ExpectedLanguages)
                {
                    string name = entry.GetDisplayName(lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(name), $"Empty {lang} name for {entry.BossId}");
                    Assert.IsNull(FindForbiddenGlyphInText(name), $"Forbidden glyph in {entry.BossId}.{lang}: '{name}'");
                    Assert.IsFalse(StandaloneEcoRegex.IsMatch(name), $"Standalone 'ECO' in {entry.BossId}.{lang}: '{name}'");
                }
            }

            foreach (string id in requiredIds)
            {
                Assert.IsNotNull(BossBuffWarningCatalog.Get(id), $"Required boss missing from catalog: {id}");
                Assert.IsNotNull(BossBuffWarningCatalog.Get(id.ToUpperInvariant()), $"Case-insensitive lookup failed for {id}");
            }

            var fallbackNamed = BossBuffWarningCatalog.ResolveOrFallback("custom_unknown_boss", "Test Boss", 55, false);
            Assert.AreEqual("Test Boss", fallbackNamed.GetDisplayName(GameLanguage.EN));
            Assert.AreEqual(55, fallbackNamed.Level);
            Assert.AreEqual(BossBuffWarningCatalog.DefaultFallbackPortraitPath, fallbackNamed.PortraitResourcePath);
            Assert.AreEqual(BossBuffWarningCatalog.DefaultFallbackPortraitPath, BossBuffWarningCatalog.ResolvePortraitPath("does_not_exist"));

            var fallbackGeneric = BossBuffWarningCatalog.ResolveOrFallback("unknown_final", null, 0, true);
            foreach (var lang in ExpectedLanguages)
                Assert.IsFalse(string.IsNullOrWhiteSpace(fallbackGeneric.GetDisplayName(lang)));

            string repoRoot = ResolveRepoRootOrNull();
            if (!string.IsNullOrEmpty(repoRoot))
            {
                string resRoot = Path.Combine(repoRoot, "Game", "Assets", "Resources");
                var checkedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in entries)
                {
                    if (!checkedPaths.Add(entry.PortraitResourcePath))
                        continue;

                    string relOs = entry.PortraitResourcePath.Replace('/', Path.DirectorySeparatorChar);
                    string pngPath = Path.Combine(resRoot, relOs + ".png");
                    string jpgPath = Path.Combine(resRoot, relOs + ".jpg");
                    string found = File.Exists(pngPath) ? pngPath : (File.Exists(jpgPath) ? jpgPath : null);
                    Assert.IsNotNull(found, $"Portrait resource missing on disk (.png/.jpg): {entry.PortraitResourcePath}");
                    Assert.IsTrue(File.Exists(found + ".meta"), $"Portrait .meta missing on disk: {found}.meta");
                }
            }
        }

        [Test]
        public void Assets_BossWarningPngs_AreValidSpritesWithUniqueGuids()
        {
            string repoRoot = RequireRepoRoot();
            string dir = Path.Combine(repoRoot, "Game", "Assets", "Resources", "Textures", "UI", "BossWarning");
            Assert.IsTrue(Directory.Exists(dir), $"Missing directory: {dir}");

            string[] expectedPngs =
            {
                "frame_boss_warn_modal_9s.png",
                "crest_boss_warn_wing.png",
                "aura_boss_warn_astrolabe.png",
                "icon_boss_warn_elixir.png",
                "icon_boss_warn_skull_sigil.png"
            };

            string[] actualPngs = Directory.GetFiles(dir, "*.png").Select(Path.GetFileName).OrderBy(n => n).ToArray();
            CollectionAssert.AreEquivalent(expectedPngs, actualPngs, "BossWarning folder should contain exactly the 5 expected PNG assets.");

            var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string pngName in expectedPngs)
            {
                string pngPath = Path.Combine(dir, pngName);
                var info = new FileInfo(pngPath);
                Assert.Greater(info.Length, 1024L, $"{pngName} must be > 1024 bytes.");

                byte[] header = new byte[8];
                using (var fs = File.OpenRead(pngPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(8, read, $"Could not read PNG header of {pngName}");
                }
                CollectionAssert.AreEqual(PngSignature, header, $"Invalid PNG signature in {pngName}");

                string metaPath = pngPath + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Missing .meta for {pngName}");
                string meta = File.ReadAllText(metaPath);

                StringAssert.Contains("textureType: 8", meta, $"{pngName}.meta must use textureType: 8 (Sprite)");
                StringAssert.Contains("spriteMode: 1", meta, $"{pngName}.meta must use spriteMode: 1 (Single)");

                var guidMatch = MetaGuidRegex.Match(meta);
                Assert.IsTrue(guidMatch.Success, $"{pngName}.meta must contain a valid 32-hex guid.");
                Assert.IsTrue(guids.Add(guidMatch.Groups[1].Value), $"Duplicate GUID detected for {pngName}.meta");
            }
        }

        [Test]
        public void Stylesheet_BossBuffWarningModalUss_ObeysUiToolkitGuards()
        {
            string repoRoot = RequireRepoRoot();
            string ussPath = Path.Combine(repoRoot, "Game", "Assets", "Resources", "UI", "BossBuffWarningModal.uss");
            Assert.IsTrue(File.Exists(ussPath), $"Missing stylesheet: {ussPath}");

            string cleaned = StripCssComments(File.ReadAllText(ussPath));
            var forbidden = CssForbiddenRulesRegex.Match(cleaned);
            Assert.IsFalse(forbidden.Success, $"Forbidden CSS rule '{forbidden.Value}' found in BossBuffWarningModal.uss");

            StringAssert.Contains(".pd-bbw-compact", cleaned, "USS must include .pd-bbw-compact responsive breakpoint.");
            StringAssert.Contains("PlanetDiscoverCosmicTitle", cleaned, "USS must reference PlanetDiscoverCosmicTitle font.");
        }

        [Test]
        public void Overlay_BossBuffWarningModalOverlay_ContainsRequiredSafetyTokens()
        {
            string repoRoot = RequireRepoRoot();
            string overlayPath = Path.Combine(repoRoot, OverlayRelativePath());
            Assert.IsTrue(File.Exists(overlayPath), $"Missing overlay controller: {overlayPath}");

            string src = File.ReadAllText(overlayPath);
            StringAssert.Contains("PreLocalizedText.Marker", src);
            StringAssert.Contains("ModalSortingOrder = 9989", src);
            StringAssert.Contains("InvulnerabilityGuard", src);
            StringAssert.Contains("UIInputBlocker", src);
            StringAssert.Contains("GameSettingsManager.ShowBossBuffWarning", src);
        }

        [Test]
        public void Rules_EffectSummaries_AllSevenLanguages_NoEnglishLeaks_AndSupremeAnuCapped()
        {
            string[] potionIds =
            {
                "pot_supreme_anu",
                "pot_fury_t2",
                "pot_arcane_t2",
                "pot_aegis_t2",
                "pot_crit_t1",
                "pot_haste_t1",
                "pot_vital_regen",
                "pot_heal",
                "pot_mana_rare",
                "pot_panacea",
                "pot_phoenix_serum",
                "pot_xp_boost",
                "pot_crystal_luck"
            };

            string[] forbiddenNonEnglishPhrases =
            {
                "Debuff Immunity",
                "Reraise / Revive",
                "Star Dust"
            };

            GameLanguage[] nonEnglishLanguages =
            {
                GameLanguage.BR,
                GameLanguage.PT,
                GameLanguage.FR,
                GameLanguage.AL,
                GameLanguage.CH,
                GameLanguage.AR
            };

            foreach (var lang in ExpectedLanguages)
            {
                bool checkNoEnglishLeak = Array.IndexOf(nonEnglishLanguages, lang) >= 0;

                foreach (string potionId in potionIds)
                {
                    var unit = CreateUnit();
                    unit.CurrentHp = 250;
                    unit.CurrentMp = 80;
                    var bp = new PlanetDiscover.Core.Items.MedicalBackpackState();
                    var inv = new PlanetDiscover.Core.Items.InventorySystem();

                    var cat = PlanetDiscover.Core.Items.PotionBuffSystem.ResolvePotionCategory(potionId);
                    Assert.AreNotEqual(PlanetDiscover.Core.Items.PotionBuffCategory.None, cat, $"Unexpected None category for {potionId}");

                    AddBackpackStack(bp, potionId, 1);
                    unit.ActivePotionBuffs.Add(new PlanetDiscover.Core.Items.ActivePotionBuff
                    {
                        PotionId = potionId,
                        Name = potionId,
                        Category = cat,
                        RemainingSeconds = 60f
                    });

                    var snap = BossBuffWarningRules.BuildSnapshot(unit, bp, inv, lang, requireMedicalBackpackOnly: false);
                    var slot = snap.Categories.Single(c => c.Category == cat);

                    void ValidateSummary(string label, string summary)
                    {
                        Assert.IsFalse(string.IsNullOrWhiteSpace(summary), $"Empty {label} for {potionId} in {lang}");
                        Assert.IsNull(FindForbiddenGlyphInText(summary), $"Forbidden glyph in {label} ({potionId}, {lang}): '{summary}'");
                        Assert.IsFalse(StandaloneEcoRegex.IsMatch(summary), $"Standalone 'ECO' in {label} ({potionId}, {lang}): '{summary}'");

                        if (checkNoEnglishLeak)
                        {
                            foreach (string phrase in forbiddenNonEnglishPhrases)
                            {
                                Assert.IsFalse(
                                    summary.IndexOf(phrase, StringComparison.OrdinalIgnoreCase) >= 0,
                                    $"English leak '{phrase}' found in {label} ({potionId}, {lang}): '{summary}'");
                            }
                        }

                        if (string.Equals(potionId, "pot_supreme_anu", StringComparison.OrdinalIgnoreCase))
                        {
                            string[] parts = summary.Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries);
                            Assert.GreaterOrEqual(parts.Length, 1, $"{label} for pot_supreme_anu ({lang}) must have >= 1 part: '{summary}'");
                            Assert.LessOrEqual(parts.Length, 3, $"{label} for pot_supreme_anu ({lang}) must be capped to <= 3 parts, got {parts.Length}: '{summary}'");
                        }
                    }

                    ValidateSummary("BestOwnedEffectSummary", slot.BestOwnedEffectSummary);
                    ValidateSummary("ActiveEffectSummary", slot.ActiveEffectSummary);
                }

                // Also verify food/drink effect summaries are localized, clean, and leak-free across all 7 languages.
                var foodUnit = CreateUnit();
                var foodInv = new PlanetDiscover.Core.Items.InventorySystem();
                AddInventoryStack(foodInv, "food_atk_steak_superior", 1);
                AddInventoryStack(foodInv, "drink_void_lotus_elixir_superior", 1);
                var foodSnap = BossBuffWarningRules.BuildSnapshot(foodUnit, null, foodInv, lang, requireMedicalBackpackOnly: false);

                Assert.IsNotNull(foodSnap.BestSolidFood);
                Assert.IsFalse(string.IsNullOrWhiteSpace(foodSnap.BestSolidFood.EffectSummary));
                Assert.IsNull(FindForbiddenGlyphInText(foodSnap.BestSolidFood.EffectSummary));
                Assert.IsFalse(StandaloneEcoRegex.IsMatch(foodSnap.BestSolidFood.EffectSummary));

                Assert.IsNotNull(foodSnap.BestDrink);
                Assert.IsFalse(string.IsNullOrWhiteSpace(foodSnap.BestDrink.EffectSummary));
                Assert.IsNull(FindForbiddenGlyphInText(foodSnap.BestDrink.EffectSummary));
                Assert.IsFalse(StandaloneEcoRegex.IsMatch(foodSnap.BestDrink.EffectSummary));

                if (checkNoEnglishLeak)
                {
                    foreach (string phrase in forbiddenNonEnglishPhrases)
                    {
                        Assert.IsFalse(foodSnap.BestSolidFood.EffectSummary.IndexOf(phrase, StringComparison.OrdinalIgnoreCase) >= 0);
                        Assert.IsFalse(foodSnap.BestDrink.EffectSummary.IndexOf(phrase, StringComparison.OrdinalIgnoreCase) >= 0);
                    }
                }
            }
        }

        [Test]
        public void Rules_BuildSnapshot_ActiveEffectSummary_ReflectsActiveItem_NotBestOwned()
        {
            var expectedHpPerSecToken = new Dictionary<GameLanguage, string>
            {
                { GameLanguage.BR, "HP/s" },
                { GameLanguage.PT, "HP/s" },
                { GameLanguage.EN, "HP/s" },
                { GameLanguage.FR, "PV/s" },
                { GameLanguage.AL, "LP/s" },
                { GameLanguage.CH, "生命/秒" },
                { GameLanguage.AR, "صحة/ث" }
            };

            string[] phoenixReviveTokens =
            {
                "Revive",
                "Reraise",
                "Backup Vital",
                "Ranim",
                "Wiederbel",
                "复生",
                "إحياء"
            };

            foreach (var lang in ExpectedLanguages)
            {
                var unit = CreateUnit();
                var bp = new PlanetDiscover.Core.Items.MedicalBackpackState();
                var inv = new PlanetDiscover.Core.Items.InventorySystem();

                // Active pot_heal while owning stronger pot_phoenix_serum
                AddInventoryStack(inv, "pot_phoenix_serum", 2);
                unit.ActivePotionBuffs.Add(new PlanetDiscover.Core.Items.ActivePotionBuff
                {
                    PotionId = "pot_heal",
                    Name = "Healing Potion",
                    Category = PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen,
                    RemainingSeconds = 18f
                });

                var snap = BossBuffWarningRules.BuildSnapshot(unit, bp, inv, lang, requireMedicalBackpackOnly: false);
                var vitSlot = snap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen);

                Assert.IsTrue(vitSlot.IsActive);
                Assert.AreEqual("pot_heal", vitSlot.ActiveItemId);
                Assert.AreEqual("pot_phoenix_serum", vitSlot.BestOwnedItemId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(vitSlot.ActiveEffectSummary), $"ActiveEffectSummary empty in {lang}");
                StringAssert.Contains(expectedHpPerSecToken[lang], vitSlot.ActiveEffectSummary,
                    $"ActiveEffectSummary for pot_heal should contain '{expectedHpPerSecToken[lang]}' in {lang}: '{vitSlot.ActiveEffectSummary}'");
                Assert.AreNotEqual(vitSlot.BestOwnedEffectSummary, vitSlot.ActiveEffectSummary,
                    $"ActiveEffectSummary must reflect ActiveItemId (pot_heal), not BestOwnedItemId (pot_phoenix_serum) in {lang}");

                foreach (string reviveToken in phoenixReviveTokens)
                {
                    Assert.IsFalse(
                        vitSlot.ActiveEffectSummary.IndexOf(reviveToken, StringComparison.OrdinalIgnoreCase) >= 0,
                        $"ActiveEffectSummary leaked '{reviveToken}' from pot_phoenix_serum in {lang}: '{vitSlot.ActiveEffectSummary}'");
                }

                var manaSlot = snap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.ManaRegen);
                Assert.IsFalse(manaSlot.IsActive);
                Assert.IsTrue(string.IsNullOrEmpty(manaSlot.ActiveEffectSummary), "Inactive slot must have empty ActiveEffectSummary.");
            }

            // Active pot_heal with zero replacement potions owned must still populate ActiveEffectSummary.
            var soloUnit = CreateUnit();
            soloUnit.ActivePotionBuffs.Add(new PlanetDiscover.Core.Items.ActivePotionBuff
            {
                PotionId = "pot_heal",
                Name = "Healing Potion",
                Category = PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen,
                RemainingSeconds = 12f
            });
            var soloSnap = BossBuffWarningRules.BuildSnapshot(
                soloUnit,
                new PlanetDiscover.Core.Items.MedicalBackpackState(),
                new PlanetDiscover.Core.Items.InventorySystem(),
                GameLanguage.BR,
                requireMedicalBackpackOnly: true);
            var soloVit = soloSnap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen);
            Assert.IsTrue(soloVit.IsActive);
            Assert.IsTrue(string.IsNullOrEmpty(soloVit.BestOwnedItemId));
            Assert.IsFalse(string.IsNullOrWhiteSpace(soloVit.ActiveEffectSummary));
            StringAssert.Contains("HP/s", soloVit.ActiveEffectSummary);
        }

        [Test]
        public void Rules_BuildSnapshot_RespectsMedicalBackpackOnly_AndFullHpMpExclusions()
        {
            // 1. With requireMedicalBackpackOnly: true, pot_heal/pot_mana ONLY in Inventory are NOT ready/batchable.
            var damagedUnit = CreateUnit();
            damagedUnit.CurrentHp = 250;
            damagedUnit.CurrentMp = 80;
            var emptyBp = new PlanetDiscover.Core.Items.MedicalBackpackState();
            var invOnly = new PlanetDiscover.Core.Items.InventorySystem();
            AddInventoryStack(invOnly, "pot_heal", 3);
            AddInventoryStack(invOnly, "pot_mana", 4);
            AddInventoryStack(invOnly, "pot_fury_t2", 1);

            var expSnap = BossBuffWarningRules.BuildSnapshot(damagedUnit, emptyBp, invOnly, GameLanguage.BR, requireMedicalBackpackOnly: true);
            CollectionAssert.DoesNotContain(expSnap.RecommendedBatchDrinkIds, "pot_heal");
            CollectionAssert.DoesNotContain(expSnap.RecommendedBatchDrinkIds, "pot_mana");
            CollectionAssert.Contains(expSnap.RecommendedBatchDrinkIds, "pot_fury_t2");
            Assert.AreEqual(1, expSnap.ReadyCombatBuffCount);
            Assert.IsFalse(expSnap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen).CanDrinkBestOwned);
            Assert.IsFalse(expSnap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.ManaRegen).CanDrinkBestOwned);
            Assert.IsTrue(expSnap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.OffensivePhysical).CanDrinkBestOwned);

            // Default 4-arg overload (requireMedicalBackpackOnly: false) still allows Inventory heal/mana when damaged.
            var baseSnap = BossBuffWarningRules.BuildSnapshot(damagedUnit, emptyBp, invOnly, GameLanguage.BR);
            CollectionAssert.Contains(baseSnap.RecommendedBatchDrinkIds, "pot_heal");
            CollectionAssert.Contains(baseSnap.RecommendedBatchDrinkIds, "pot_mana");
            CollectionAssert.Contains(baseSnap.RecommendedBatchDrinkIds, "pot_fury_t2");
            Assert.AreEqual(3, baseSnap.ReadyCombatBuffCount);

            // 2. With requireMedicalBackpackOnly: true, MedicalBackpack counts are used and Inventory heal/mana are ignored.
            var mixedBp = new PlanetDiscover.Core.Items.MedicalBackpackState();
            var mixedInv = new PlanetDiscover.Core.Items.InventorySystem();
            AddBackpackStack(mixedBp, "pot_heal", 2);
            AddInventoryStack(mixedInv, "pot_heal", 5);
            AddBackpackStack(mixedBp, "pot_mana", 1);
            AddInventoryStack(mixedInv, "pot_mana", 6);

            var mixedSnap = BossBuffWarningRules.BuildSnapshot(damagedUnit, mixedBp, mixedInv, GameLanguage.EN, requireMedicalBackpackOnly: true);
            CollectionAssert.AreEquivalent(new[] { "pot_heal", "pot_mana" }, mixedSnap.RecommendedBatchDrinkIds);
            Assert.AreEqual(2, mixedSnap.ReadyCombatBuffCount);
            var mixedVit = mixedSnap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen);
            var mixedMana = mixedSnap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.ManaRegen);
            Assert.AreEqual(2, mixedVit.BestOwnedCount, "Expedition mode must count only MedicalBackpack pot_heal stock.");
            Assert.AreEqual(1, mixedMana.BestOwnedCount, "Expedition mode must count only MedicalBackpack pot_mana stock.");

            // 3. Full HP excludes pot_heal from batch; full MP excludes pot_mana from batch.
            var fullHpLowMp = CreateUnit();
            fullHpLowMp.CurrentHp = fullHpLowMp.MaxHp;
            fullHpLowMp.CurrentMp = 80;
            var fullHpSnap = BossBuffWarningRules.BuildSnapshot(fullHpLowMp, mixedBp, mixedInv, GameLanguage.EN, requireMedicalBackpackOnly: true);
            CollectionAssert.DoesNotContain(fullHpSnap.RecommendedBatchDrinkIds, "pot_heal");
            CollectionAssert.Contains(fullHpSnap.RecommendedBatchDrinkIds, "pot_mana");
            Assert.AreEqual("pot_heal", fullHpSnap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.VitalityRegen).BestOwnedItemId);
            Assert.AreEqual(1, fullHpSnap.ReadyCombatBuffCount);

            var lowHpFullMp = CreateUnit();
            lowHpFullMp.CurrentHp = 250;
            lowHpFullMp.CurrentMp = lowHpFullMp.MaxMp;
            var fullMpSnap = BossBuffWarningRules.BuildSnapshot(lowHpFullMp, mixedBp, mixedInv, GameLanguage.EN, requireMedicalBackpackOnly: true);
            CollectionAssert.Contains(fullMpSnap.RecommendedBatchDrinkIds, "pot_heal");
            CollectionAssert.DoesNotContain(fullMpSnap.RecommendedBatchDrinkIds, "pot_mana");
            Assert.AreEqual("pot_mana", fullMpSnap.Categories.Single(c => c.Category == PlanetDiscover.Core.Items.PotionBuffCategory.ManaRegen).BestOwnedItemId);
            Assert.AreEqual(1, fullMpSnap.ReadyCombatBuffCount);

            var fullBoth = CreateUnit();
            fullBoth.CurrentHp = fullBoth.MaxHp;
            fullBoth.CurrentMp = fullBoth.MaxMp;
            var fullBothSnap = BossBuffWarningRules.BuildSnapshot(fullBoth, mixedBp, mixedInv, GameLanguage.EN, requireMedicalBackpackOnly: true);
            Assert.IsEmpty(fullBothSnap.RecommendedBatchDrinkIds);
            Assert.AreEqual(0, fullBothSnap.ReadyCombatBuffCount);

            // Buff potion in VitalityRegen (pot_phoenix_serum) remains batchable even at full HP.
            var phoenixInv = new PlanetDiscover.Core.Items.InventorySystem();
            AddInventoryStack(phoenixInv, "pot_phoenix_serum", 1);
            var phoenixSnap = BossBuffWarningRules.BuildSnapshot(fullBoth, emptyBp, phoenixInv, GameLanguage.EN, requireMedicalBackpackOnly: true);
            CollectionAssert.Contains(phoenixSnap.RecommendedBatchDrinkIds, "pot_phoenix_serum");
            Assert.AreEqual(1, phoenixSnap.ReadyCombatBuffCount);
        }

        [Test]
        public void Overlay_BossBuffWarningModalOverlay_ContainsWave4SafetyGuards()
        {
            string repoRoot = RequireRepoRoot();
            string overlayPath = Path.Combine(repoRoot, OverlayRelativePath());
            Assert.IsTrue(File.Exists(overlayPath), $"Missing overlay controller: {overlayPath}");

            string src = File.ReadAllText(overlayPath);
            Assert.IsTrue(
                src.Contains("ignoreAlreadyShown", StringComparison.Ordinal)
                || src.Contains("!markShownBeforeInvoke", StringComparison.Ordinal),
                "Overlay must bypass HasShown check when markShownBeforeInvoke is false (Colosso dead-path fix).");
            StringAssert.Contains("ActiveEffectSummary", src, "Overlay must display ActiveEffectSummary on active slots.");
            Assert.IsTrue(
                Regex.IsMatch(src, @"\bactive\w*\s*>\s*0\s*&&\s*ready\w*\s*==\s*0\b"),
                "Overlay must guard GetAllBuffsActiveButtonLabel with activeCount > 0 && readyCount == 0.");
            StringAssert.Contains("IsSpecialFood", src, "Overlay food countdown check must respect IsSpecialFood channel.");
            StringAssert.Contains("IsDrink", src, "Overlay food countdown check must respect IsDrink flag.");
            StringAssert.Contains("onCancel", src, "Overlay TryShowForBoss must accept and invoke onCancel callback.");
        }
    }
}
