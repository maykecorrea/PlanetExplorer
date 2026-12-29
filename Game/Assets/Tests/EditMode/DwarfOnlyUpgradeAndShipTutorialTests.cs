using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guards for:
    /// - Ship Dwarf Workshop tutorial localization across all 7 official languages (Zero Emoji / Arabic logical order)
    /// - PlayerJourneyProgressState.ShipDwarfWorkshopTutorialCompleted persistence contract
    /// - Removal of weapon upgrade buttons outside DwarfMerchantAndBlacksmithModal
    /// - Zero Organic Matter required for weapon/blacksmith upgrades
    /// </summary>
    public sealed class DwarfOnlyUpgradeAndShipTutorialTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        private static readonly Regex UnicodeEscapeRegex = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private static readonly Regex ColorLiteralRegex = new Regex(
            @"new\s+Color\s*\(\s*([0-9]*\.?[0-9]+)[fF]?\s*,\s*([0-9]*\.?[0-9]+)[fF]?\s*,\s*([0-9]*\.?[0-9]+)[fF]?\s*(?:,\s*[0-9]*\.?[0-9]+[fF]?\s*)?\)",
            RegexOptions.Compiled);

        private static readonly Regex ChoiceHubOpenedFromShipRegex = new Regex(
            @"DwarfModalView\.ChoiceHub\s*,\s*openedFromShip\s*:\s*true",
            RegexOptions.Compiled);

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

        private static bool ContainsArabicScriptChar(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c >= '\u0600' && c <= '\u06FF')
                    return true;
            }
            return false;
        }

        private static void AssertCleanUiText(string value, string context, bool requireArabicScript = false)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Empty text in {context}.");

            for (int i = 0; i < value.Length; i++)
            {
                int cp = char.IsHighSurrogate(value, i) && i + 1 < value.Length && char.IsLowSurrogate(value, i + 1)
                    ? char.ConvertToUtf32(value, i++)
                    : value[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Forbidden Unicode icon/emoji U+{cp:X4} in {context}: '{value}'.");
                Assert.IsFalse(IsArabicPresentationForm(cp),
                    $"Forbidden Arabic Presentation Form U+{cp:X4} in {context}: '{value}'.");
            }

            if (requireArabicScript)
            {
                Assert.IsTrue(ContainsArabicScriptChar(value),
                    $"Arabic text must contain U+0600..U+06FF logical-order code points in {context}: '{value}'.");
            }
        }

        private static string ResolveRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string scriptsDir = Path.Combine(dir, "Game", "Assets", "Scripts");
                    if (Directory.Exists(scriptsDir))
                        return dir;
                    string directScripts = Path.Combine(dir, "Assets", "Scripts");
                    if (Directory.Exists(directScripts))
                    {
                        DirectoryInfo parent = Directory.GetParent(dir);
                        if (parent != null)
                            return parent.FullName;
                    }
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            Assert.Fail($"Could not resolve repository root from AppContext.BaseDirectory='{AppContext.BaseDirectory}' or CWD='{Directory.GetCurrentDirectory()}'.");
            return string.Empty;
        }

        private static List<string> FindForbiddenUnicodeViolationsInScript(string filePath)
        {
            var violations = new List<string>();
            string[] lines = File.ReadAllLines(filePath);
            string fileName = Path.GetFileName(filePath);

            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                    continue;

                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (i + 1 < len && line[i] == '/' && line[i + 1] == '/') break;
                    if (line[i] == '\'')
                    {
                        i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                        continue;
                    }
                    if (line[i] == '"')
                    {
                        bool isVerbatim = (i >= 1 && line[i - 1] == '@')
                            || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                        int j = i + 1;
                        while (j < len)
                        {
                            if (isVerbatim)
                            {
                                if (j + 1 < len && line[j] == '"' && line[j + 1] == '"') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            else
                            {
                                if (line[j] == '\\') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            j++;
                        }
                        string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : string.Empty;
                        for (int k = 0; k < body.Length; k++)
                        {
                            int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                ? char.ConvertToUtf32(body, k++)
                                : body[k];
                            if (IsForbiddenIconCodePoint(cp) || IsArabicPresentationForm(cp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} U+{cp:X4}");
                                break;
                            }
                        }
                        foreach (Match m in UnicodeEscapeRegex.Matches(body))
                        {
                            string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                            int escCp = Convert.ToInt32(hex, 16);
                            if (IsForbiddenIconCodePoint(escCp) || IsArabicPresentationForm(escCp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} escape U+{escCp:X4}");
                                break;
                            }
                        }
                        i = j;
                        continue;
                    }
                    i++;
                }
            }

            return violations;
        }

        private static List<string> FindDarkBlueCastColorLiterals(string source, string fileName)
        {
            var violations = new List<string>();
            string[] lines = source.Split('\n');
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                    continue;
                int commentIdx = line.IndexOf("//", StringComparison.Ordinal);
                string code = commentIdx >= 0 ? line.Substring(0, commentIdx) : line;

                foreach (Match m in ColorLiteralRegex.Matches(code))
                {
                    float r = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    float g = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    float b = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    if (r < 0.2f && g < 0.2f && b < 0.2f && (b - r) > 0.01f)
                    {
                        violations.Add($"{fileName}:{lineIdx + 1} {m.Value}");
                    }
                }
            }
            return violations;
        }

        [Test]
        public void ShipDwarfWorkshopTutorialCatalog_All7Languages_NonEmpty_ZeroForbiddenUnicodeOrArabicPresForms()
        {
            Assert.AreEqual(4, ShipDwarfWorkshopTutorialCatalog.StepCount);
            Assert.IsFalse(string.IsNullOrWhiteSpace(ShipDwarfWorkshopTutorialCatalog.SpeakerName));
            Assert.IsFalse(string.IsNullOrWhiteSpace(ShipDwarfWorkshopTutorialCatalog.PortraitResourcePath));

            foreach (GameLanguage lang in AllLanguages)
            {
                bool isArabic = lang == GameLanguage.AR;
                string langTag = lang.ToString();

                for (int stepIdx = 0; stepIdx < ShipDwarfWorkshopTutorialCatalog.StepCount; stepIdx++)
                {
                    ShipDwarfTutorialStep step = ShipDwarfWorkshopTutorialCatalog.GetStep(stepIdx, lang);
                    Assert.AreEqual(stepIdx, step.Index, $"Unexpected step index for {langTag} step {stepIdx}.");
                    AssertCleanUiText(step.Title, $"{langTag}.Step[{stepIdx}].Title", isArabic);
                    AssertCleanUiText(step.Body, $"{langTag}.Step[{stepIdx}].Body", isArabic);
                    AssertCleanUiText(step.HighlightTag, $"{langTag}.Step[{stepIdx}].HighlightTag", isArabic);

                    string counter = ShipDwarfWorkshopTutorialCatalog.GetStepCounter(lang, stepIdx);
                    AssertCleanUiText(counter, $"{langTag}.GetStepCounter({stepIdx})", requireArabicScript: false);
                    Assert.AreEqual($"{stepIdx + 1}/{ShipDwarfWorkshopTutorialCatalog.StepCount}", counter);
                }

                // Verify step index clamping
                Assert.AreEqual(0, ShipDwarfWorkshopTutorialCatalog.GetStep(-5, lang).Index);
                Assert.AreEqual(ShipDwarfWorkshopTutorialCatalog.StepCount - 1,
                    ShipDwarfWorkshopTutorialCatalog.GetStep(99, lang).Index);

                AssertCleanUiText(ShipDwarfWorkshopTutorialCatalog.GetHeaderTitle(lang), $"{langTag}.GetHeaderTitle", isArabic);
                AssertCleanUiText(ShipDwarfWorkshopTutorialCatalog.GetHeaderSubtitle(lang), $"{langTag}.GetHeaderSubtitle", isArabic);
                AssertCleanUiText(ShipDwarfWorkshopTutorialCatalog.GetZeroOrganicBadge(lang), $"{langTag}.GetZeroOrganicBadge", isArabic);
                AssertCleanUiText(ShipDwarfWorkshopTutorialCatalog.GetDwarfOnlyUpgradeHint(lang), $"{langTag}.GetDwarfOnlyUpgradeHint", isArabic);
                AssertCleanUiText(ShipDwarfWorkshopTutorialCatalog.GetPrevLabel(lang), $"{langTag}.GetPrevLabel", isArabic);
                AssertCleanUiText(ShipDwarfWorkshopTutorialCatalog.GetNextLabel(lang), $"{langTag}.GetNextLabel", isArabic);
                AssertCleanUiText(ShipDwarfWorkshopTutorialCatalog.GetSkipLabel(lang), $"{langTag}.GetSkipLabel", isArabic);
                AssertCleanUiText(ShipDwarfWorkshopTutorialCatalog.GetFinishLabel(lang), $"{langTag}.GetFinishLabel", isArabic);
                AssertCleanUiText(ShipDwarfWorkshopTutorialCatalog.GetReplayLabel(lang), $"{langTag}.GetReplayLabel", isArabic);
            }
        }

        [Test]
        public void PlayerJourneyState_ShipDwarfWorkshopTutorialCompleted_DefaultsFalseAndMarksTrue()
        {
            var journey = new PlayerJourneyProgressState();
            Assert.IsFalse(journey.ShipDwarfWorkshopTutorialCompleted,
                "ShipDwarfWorkshopTutorialCompleted must default to false for new/legacy saves.");

            journey.CompleteShipDwarfWorkshopTutorial();
            Assert.IsTrue(journey.ShipDwarfWorkshopTutorialCompleted,
                "CompleteShipDwarfWorkshopTutorial() must set ShipDwarfWorkshopTutorialCompleted to true.");

            // Idempotency check
            journey.CompleteShipDwarfWorkshopTutorial();
            Assert.IsTrue(journey.ShipDwarfWorkshopTutorialCompleted,
                "CompleteShipDwarfWorkshopTutorial() must remain true on repeated calls.");
        }

        [Test]
        public void DwarfOnlyUpgrade_SourceGuards_ZeroUpgradeButtonsOutsideDwarf()
        {
            string repoRoot = ResolveRepoRoot();
            string uiDir = Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Presentation", "UI");
            string presDir = Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Presentation");

            // 1. SplitCharacterModalPanel.Equipment.cs
            string equipPath = Path.Combine(uiDir, "SplitCharacterModalPanel.Equipment.cs");
            Assert.IsTrue(File.Exists(equipPath), $"Missing file: {equipPath}");
            string equipSrc = File.ReadAllText(equipPath);
            StringAssert.DoesNotContain("equip_btn_levelup_weapon_dust", equipSrc,
                "SplitCharacterModalPanel.Equipment.cs must not contain equip_btn_levelup_weapon_dust.");
            StringAssert.DoesNotContain("TryLevelUpWeaponWithCrystalDust(", equipSrc,
                "SplitCharacterModalPanel.Equipment.cs must not call TryLevelUpWeaponWithCrystalDust.");

            // 2. SplitCharacterModalPanel.cs
            string charPath = Path.Combine(uiDir, "SplitCharacterModalPanel.cs");
            Assert.IsTrue(File.Exists(charPath), $"Missing file: {charPath}");
            string charSrc = File.ReadAllText(charPath);
            StringAssert.DoesNotContain("ctx_btn_levelup_weapon_dust", charSrc,
                "SplitCharacterModalPanel.cs must not contain ctx_btn_levelup_weapon_dust.");
            StringAssert.DoesNotContain("TryLevelUpWeaponWithCrystalDust(", charSrc,
                "SplitCharacterModalPanel.cs must not call TryLevelUpWeaponWithCrystalDust.");

            // 3. RpgPreBattlePanels.cs
            string legacyPath = Path.Combine(uiDir, "RpgPreBattlePanels.cs");
            Assert.IsTrue(File.Exists(legacyPath), $"Missing file: {legacyPath}");
            string legacySrc = File.ReadAllText(legacyPath);
            StringAssert.DoesNotContain("TryUpgradeOneLevel(", legacySrc,
                "RpgPreBattlePanels.cs must not call TryUpgradeOneLevel.");

            // 4. MotherShipInteriorRuntimeController.cs
            string motherShipPath = Path.Combine(presDir, "MotherShipInteriorRuntimeController.cs");
            Assert.IsTrue(File.Exists(motherShipPath), $"Missing file: {motherShipPath}");
            string motherShipSrc = File.ReadAllText(motherShipPath);
            int shipOpenMatches = ChoiceHubOpenedFromShipRegex.Matches(motherShipSrc).Count;
            Assert.GreaterOrEqual(shipOpenMatches, 2,
                $"MotherShipInteriorRuntimeController.cs must pass openedFromShip: true on DwarfModalView.ChoiceHub calls (>= 2), found {shipOpenMatches}.");

            // 5. DwarfMerchantAndBlacksmithModal.ShipTutorial.cs
            string shipTutPath = Path.Combine(uiDir, "DwarfMerchantAndBlacksmithModal.ShipTutorial.cs");
            Assert.IsTrue(File.Exists(shipTutPath), $"Missing file: {shipTutPath}");
            string shipTutSrc = File.ReadAllText(shipTutPath);
            StringAssert.Contains("ShipDwarfWorkshopTutorialCatalog", shipTutSrc,
                "DwarfMerchantAndBlacksmithModal.ShipTutorial.cs must use ShipDwarfWorkshopTutorialCatalog.");

            List<string> unicodeViolations = FindForbiddenUnicodeViolationsInScript(shipTutPath);
            Assert.IsEmpty(unicodeViolations,
                "Forbidden Unicode glyphs/presentation forms found in DwarfMerchantAndBlacksmithModal.ShipTutorial.cs:\n"
                + string.Join("\n", unicodeViolations));

            List<string> blueCastViolations = FindDarkBlueCastColorLiterals(shipTutSrc, "DwarfMerchantAndBlacksmithModal.ShipTutorial.cs");
            Assert.IsEmpty(blueCastViolations,
                "Dark blue-cast Color literals (r,g,b < 0.2 && b - r > 0.01) found in DwarfMerchantAndBlacksmithModal.ShipTutorial.cs:\n"
                + string.Join("\n", blueCastViolations));

            // 6. DwarfMerchantAndBlacksmithModal.cs
            string dwarfPath = Path.Combine(uiDir, "DwarfMerchantAndBlacksmithModal.cs");
            Assert.IsTrue(File.Exists(dwarfPath), $"Missing file: {dwarfPath}");
            string dwarfSrc = File.ReadAllText(dwarfPath);
            StringAssert.Contains("openedFromShip", dwarfSrc,
                "DwarfMerchantAndBlacksmithModal.cs must expose openedFromShip parameter.");
            StringAssert.Contains("btn_ship_dwarf_tutorial_replay", dwarfSrc,
                "DwarfMerchantAndBlacksmithModal.cs must include btn_ship_dwarf_tutorial_replay.");
        }

        [Test]
        public void UpgradeLevelUpCosts_ZeroOrganicMatterRequired()
        {
            const BindingFlags AllMembers =
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

            // 1. Reflection guard: BlacksmithUpgradeCost must have zero Organic fields or properties.
            foreach (FieldInfo field in typeof(BlacksmithUpgradeCost).GetFields(AllMembers))
            {
                Assert.IsFalse(field.Name.IndexOf("Organic", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"BlacksmithUpgradeCost field '{field.Name}' must not reference Organic Matter.");
            }
            foreach (PropertyInfo prop in typeof(BlacksmithUpgradeCost).GetProperties(AllMembers))
            {
                Assert.IsFalse(prop.Name.IndexOf("Organic", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"BlacksmithUpgradeCost property '{prop.Name}' must not reference Organic Matter.");
            }

            // 2. BlacksmithEnchantAndDismantleSystem.GetUpgradeCost across tiers 1..6 and levels 0..16.
            string[] tierWeapons =
            {
                "w2m_t1_machado_orbital",  // T1
                "w2r_t2_cajado_eter",      // T2
                "w1m_t3_katana_prisma",    // T3
                "w1m_t4_lamina_supernova", // T4
                "wpn_ultra_espada_lira",   // T5
                "esc_t6_baluarte_eterno"   // T6
            };

            for (int t = 0; t < tierWeapons.Length; t++)
            {
                for (int lv = 0; lv < BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel; lv++)
                {
                    BlacksmithUpgradeCost cost = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(tierWeapons[t], lv);
                    Assert.IsNotNull(cost, $"GetUpgradeCost returned null for {tierWeapons[t]} +{lv}.");
                    Assert.AreEqual(t + 1, cost.Tier, $"Weapon {tierWeapons[t]} must be Tier {t + 1}.");
                    Assert.AreEqual(lv + 1, cost.TargetLevel, $"Expected TargetLevel {lv + 1} for {tierWeapons[t]} +{lv}.");
                    Assert.Greater(cost.MetalCost, 0, $"MetalCost must be > 0 for T{t + 1} +{lv + 1}.");
                    Assert.Greater(cost.MineralCost, 0, $"MineralCost must be > 0 for T{t + 1} +{lv + 1}.");
                    Assert.Greater(cost.CrystalDustCost, 0, $"CrystalDustCost must be > 0 for T{t + 1} +{lv + 1}.");
                    Assert.Greater(cost.SovereignCost, 0, $"SovereignCost must be > 0 for T{t + 1} +{lv + 1}.");
                }
            }

            // 3. Blacksmith cost method parameters must never take Organic Matter.
            foreach (string methodName in new[] { "GetUpgradeCost", "GetCrystalDustCostToLevelUpWeapon" })
            {
                MethodInfo mi = typeof(BlacksmithEnchantAndDismantleSystem).GetMethod(methodName, AllMembers);
                Assert.IsNotNull(mi, $"Expected method BlacksmithEnchantAndDismantleSystem.{methodName}.");
                foreach (ParameterInfo param in mi.GetParameters())
                {
                    Assert.IsFalse(param.Name != null && param.Name.IndexOf("Organic", StringComparison.OrdinalIgnoreCase) >= 0,
                        $"BlacksmithEnchantAndDismantleSystem.{methodName} parameter '{param.Name}' must not reference Organic Matter.");
                }
            }

            // 4. WeaponEvolutionState (WeaponTierAndCrystalLootSystem): zero Organic fields/properties/params.
            foreach (FieldInfo field in typeof(WeaponEvolutionState).GetFields(AllMembers))
            {
                Assert.IsFalse(field.Name.IndexOf("Organic", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"WeaponEvolutionState field '{field.Name}' must not reference Organic Matter.");
            }
            foreach (PropertyInfo prop in typeof(WeaponEvolutionState).GetProperties(AllMembers))
            {
                Assert.IsFalse(prop.Name.IndexOf("Organic", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"WeaponEvolutionState property '{prop.Name}' must not reference Organic Matter.");
            }

            MethodInfo dustCostMethod = typeof(WeaponEvolutionState).GetMethod("GetCrystalDustCostForNextLevel", AllMembers);
            Assert.IsNotNull(dustCostMethod, "Expected WeaponEvolutionState.GetCrystalDustCostForNextLevel().");
            foreach (ParameterInfo param in dustCostMethod.GetParameters())
            {
                Assert.IsFalse(param.Name != null && param.Name.IndexOf("Organic", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"GetCrystalDustCostForNextLevel parameter '{param.Name}' must not reference Organic Matter.");
            }

            MethodInfo tryUpgradeMethod = typeof(WeaponEvolutionState).GetMethod("TryUpgradeOneLevel", AllMembers);
            Assert.IsNotNull(tryUpgradeMethod, "Expected WeaponEvolutionState.TryUpgradeOneLevel().");
            foreach (ParameterInfo param in tryUpgradeMethod.GetParameters())
            {
                Assert.IsFalse(param.Name != null && param.Name.IndexOf("Organic", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"TryUpgradeOneLevel parameter '{param.Name}' must not reference Organic Matter.");
            }

            var standardWeapon = new WeaponEvolutionState { WeaponId = "test_wpn", Level = 1, Tier = 1, IsLegendaryUniqueTier = false };
            Assert.Greater(standardWeapon.GetCrystalDustCostForNextLevel(), 0,
                "Standard WeaponEvolutionState level 1 must require positive Crystal Dust.");
            var uniqueWeapon = new WeaponEvolutionState { WeaponId = "test_unique", Level = 1, Tier = 1, IsLegendaryUniqueTier = true };
            Assert.AreEqual(0, uniqueWeapon.GetCrystalDustCostForNextLevel(),
                "Legendary unique weapon must return 0 Crystal Dust cost.");
        }
    }
}
