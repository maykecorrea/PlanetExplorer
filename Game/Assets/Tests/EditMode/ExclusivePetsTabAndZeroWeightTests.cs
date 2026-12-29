using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class ExclusivePetsTabAndZeroWeightTests
    {
        private static readonly string[] StarterPetIds =
        {
            "pet_partoralemao",
            "pet_pug",
            "pet_roundrover",
            "pet_spacesgip"
        };

        private static List<string> GetAll64PetIds()
        {
            var all = new List<string>(64);
            all.AddRange(StarterPetIds);
            all.AddRange(ExpandedPetCatalog.AllSixtyNewPetIds);
            return all;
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

        private static void AssertNoForbiddenCodePoints(string context, string text, bool checkArabicPresForms)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"{context} contains forbidden Unicode icon glyph U+{cp:X4}.");
                if (checkArabicPresForms)
                {
                    Assert.IsFalse(IsArabicPresentationForm(cp),
                        $"{context} contains Arabic Presentation Form U+{cp:X4}.");
                }
            }
        }

        private static string ResolveGameAssetsRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;
                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        [Test]
        public void All64Pets_HaveZeroWeight_AndRouteIntoOwnedPetIds_WithoutUsingBagSpaceOrWeight()
        {
            var allPets = GetAll64PetIds();
            Assert.AreEqual(64, allPets.Count, "Expected 4 starter + 60 expanded pets.");

            var inv = new InventorySystem { MaxSlots = 1, MaxWeight = 0.1f };
            for (int i = 0; i < allPets.Count; i++)
            {
                string id = allPets[i];
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Pet definition missing for '{id}'.");
                Assert.AreEqual(0f, def.Weight, 0.0001f, $"Pet '{id}' must have Weight == 0f.");
                Assert.IsTrue(InventorySystem.IsPetItem(id), $"IsPetItem('{id}') must return true.");

                bool added = inv.TryAddItemWithReason(id, 1, out InventoryRejectReason reason);
                Assert.IsTrue(added, $"Adding pet '{id}' failed unexpectedly with reason {reason}.");
                Assert.AreEqual(InventoryRejectReason.None, reason);
            }

            Assert.AreEqual(0, inv.Stacks.Count, "Pets must not enter Inventory.Stacks.");
            Assert.AreEqual(0, inv.GridPlacements.Count, "Pets must not enter Inventory.GridPlacements.");
            Assert.AreEqual(0, inv.OverflowMailbox.Count, "Pets must not enter Inventory.OverflowMailbox.");
            Assert.AreEqual(0, inv.UsedGridCells, "Pets must occupy 0 grid cells.");
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f, "Pets must contribute 0 weight.");
            Assert.AreEqual(64, inv.OwnedPetIds.Count, "All 64 pets must be stored in OwnedPetIds.");
            Assert.AreEqual(64, inv.GetDistinctOwnedPetIds().Count, "All 64 pets must be distinct.");

            for (int i = 0; i < allPets.Count; i++)
            {
                Assert.AreEqual(1, inv.GetCount(allPets[i]), $"GetCount('{allPets[i]}') must return 1.");
            }
        }

        [Test]
        public void MigratePetsFromBag_MovesLegacyPetsOut_PreservesNonPetItems_AndDropsWeight()
        {
            var potDef = ItemCatalog.Get("pot_heal");
            var swordDef = ItemCatalog.Get("eq_sword_iron");
            Assert.IsNotNull(potDef);
            Assert.IsNotNull(swordDef);

            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };

            // Non-pet items + legacy pets injected in exact 1:1 lockstep in Stacks & GridPlacements
            inv.Stacks.Add(new ItemStack { ItemId = "pet_pug", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "leg_pet_pug",
                ItemId = "pet_pug",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 0,
                GridY = 0,
                Width = 2,
                Height = 1
            });

            inv.Stacks.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 3 });
            inv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "leg_pot",
                ItemId = "pot_heal",
                Quality = ItemQuality.Normal,
                Quantity = 3,
                GridX = 2,
                GridY = 0,
                Width = Math.Max(1, potDef.GridWidth),
                Height = Math.Max(1, potDef.GridHeight)
            });

            inv.Stacks.Add(new ItemStack { ItemId = "pet_roundrover", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "leg_pet_rover",
                ItemId = "pet_roundrover",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 3,
                GridY = 0,
                Width = 2,
                Height = 1
            });

            inv.Stacks.Add(new ItemStack { ItemId = "eq_sword_iron", Quality = ItemQuality.Silver, Quantity = 1 });
            inv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "leg_sword",
                ItemId = "eq_sword_iron",
                Quality = ItemQuality.Silver,
                Quantity = 1,
                GridX = 5,
                GridY = 0,
                Width = Math.Max(1, swordDef.GridWidth),
                Height = Math.Max(1, swordDef.GridHeight)
            });

            inv.Stacks.Add(new ItemStack { ItemId = "pet_t2_drone_gaivota", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "leg_pet_gaivota",
                ItemId = "pet_t2_drone_gaivota",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 6,
                GridY = 0,
                Width = 2,
                Height = 1
            });

            // Legacy pet + non-pet item in OverflowMailbox
            inv.OverflowMailbox.Add(new ItemStack { ItemId = "pet_t1_coruja_polen", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.OverflowMailbox.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 2 });

            int moved = inv.MigratePetsFromBag();
            Assert.AreEqual(4, moved, "Expected 3 bag pets + 1 overflow pet migrated.");

            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_t2_drone_gaivota"));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_t1_coruja_polen"));
            Assert.AreEqual(4, inv.OwnedPetIds.Count);

            Assert.AreEqual(2, inv.Stacks.Count);
            Assert.AreEqual(inv.Stacks.Count, inv.GridPlacements.Count, "Remaining Stacks and GridPlacements must remain 1:1.");

            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var st = inv.Stacks[i];
                var pl = inv.GridPlacements[i];
                Assert.IsFalse(InventorySystem.IsPetItem(st.ItemId), $"Pet '{st.ItemId}' remained in Stacks.");
                Assert.IsFalse(InventorySystem.IsPetItem(pl.ItemId), $"Pet '{pl.ItemId}' remained in GridPlacements.");
                Assert.AreEqual(st.ItemId, pl.ItemId);
                Assert.AreEqual(st.Quality, pl.Quality);
                Assert.AreEqual(st.Quantity, pl.Quantity);
            }

            Assert.AreEqual("pot_heal", inv.Stacks[0].ItemId);
            Assert.AreEqual(3, inv.Stacks[0].Quantity);
            Assert.AreEqual("eq_sword_iron", inv.Stacks[1].ItemId);
            Assert.AreEqual(ItemQuality.Silver, inv.Stacks[1].Quality);
            Assert.AreEqual(1, inv.Stacks[1].Quantity);

            Assert.AreEqual(1, inv.OverflowMailbox.Count, "Only the non-pet overflow item should remain.");
            Assert.AreEqual("pot_heal", inv.OverflowMailbox[0].ItemId);
            Assert.AreEqual(2, inv.OverflowMailbox[0].Quantity);

            float expectedWeight = (float)Math.Round(potDef.Weight * 3d + swordDef.Weight * 1d, 2);
            Assert.AreEqual(expectedWeight, inv.CurrentWeight, 0.001f, "CurrentWeight must equal strictly the non-pet weight.");
        }

        [Test]
        public void EquipmentManager_EquipSwapUnequipPet_WorksEvenWhenBagIsCompletelyFullAndZeroWeight()
        {
            var inv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            Assert.IsTrue(inv.AddItem("pet_pug", 1));
            Assert.IsTrue(inv.AddItem("pet_roundrover", 1));
            Assert.AreEqual(2, inv.OwnedPetIds.Count);
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);

            var unit = new CombatUnitState
            {
                UnitId = "hero_pet_test",
                Name = "Pet Tester",
                IsPlayerTeam = true,
                BaseMaxHp = 120,
                CurrentHp = 120,
                BaseMaxMp = 40,
                CurrentMp = 40
            };

            Assert.IsTrue(EquipmentManager.EquipItem(unit, "pet_pug", inv, out string equipMsg), equipMsg);
            Assert.AreEqual("pet_pug", unit.EquippedPetId);
            Assert.AreEqual(0, inv.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);

            Assert.IsTrue(EquipmentManager.EquipItem(unit, "pet_roundrover", inv, out string swapMsg), swapMsg);
            Assert.AreEqual("pet_roundrover", unit.EquippedPetId);
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_pug"), "Old pet must return to OwnedPetIds on swap.");
            Assert.AreEqual(0, inv.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);

            Assert.IsTrue(EquipmentManager.UnequipSlot(unit, EquipmentSlot.Pet, inv, out string unequipMsg), unequipMsg);
            Assert.IsTrue(string.IsNullOrEmpty(unit.EquippedPetId));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(2, inv.OwnedPetIds.Count);
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0, inv.GridPlacements.Count);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);
        }

        [Test]
        public void InventorySystem_CurrentWeight_IgnoresEvenUnmigratedPetInStacks()
        {
            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            inv.Stacks.Add(new ItemStack { ItemId = "pet_roundrover", Quality = ItemQuality.Normal, Quantity = 1 });

            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f,
                "CurrentWeight must ignore even an unmigrated pet sitting directly in Stacks.");
        }

        [Test]
        public void PetsTabLocalization_All7Languages_NonEmpty_ZeroForbiddenUnicodeOrArabicPresForms()
        {
            GameLanguage[] languages = (GameLanguage[])Enum.GetValues(typeof(GameLanguage));
            Assert.AreEqual(7, languages.Length, "Expected exactly 7 supported GameLanguage values.");

            foreach (GameLanguage lang in languages)
            {
                var entries = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("GetTabLabel", PetsTabLocalization.GetTabLabel(lang)),
                    new KeyValuePair<string, string>("GetTabSubtitle", PetsTabLocalization.GetTabSubtitle(lang, 64)),
                    new KeyValuePair<string, string>("GetHeaderTitle", PetsTabLocalization.GetHeaderTitle(lang)),
                    new KeyValuePair<string, string>("GetOwnedSummaryBadge", PetsTabLocalization.GetOwnedSummaryBadge(lang, 4, 64)),
                    new KeyValuePair<string, string>("GetZeroWeightSpaceBadge", PetsTabLocalization.GetZeroWeightSpaceBadge(lang)),
                    new KeyValuePair<string, string>("GetEquippingForLabel", PetsTabLocalization.GetEquippingForLabel(lang, "Kael")),
                    new KeyValuePair<string, string>("GetFilterAllLabel", PetsTabLocalization.GetFilterAllLabel(lang)),
                    new KeyValuePair<string, string>("GetEquippedBadge", PetsTabLocalization.GetEquippedBadge(lang)),
                    new KeyValuePair<string, string>("GetEquippedOnOtherBadge", PetsTabLocalization.GetEquippedOnOtherBadge(lang, "Aria")),
                    new KeyValuePair<string, string>("GetCurrentlyEquippedTitle", PetsTabLocalization.GetCurrentlyEquippedTitle(lang)),
                    new KeyValuePair<string, string>("GetNoPetEquippedLabel", PetsTabLocalization.GetNoPetEquippedLabel(lang)),
                    new KeyValuePair<string, string>("GetEquipButtonLabel", PetsTabLocalization.GetEquipButtonLabel(lang)),
                    new KeyValuePair<string, string>("GetUnequipButtonLabel", PetsTabLocalization.GetUnequipButtonLabel(lang)),
                    new KeyValuePair<string, string>("GetInspect3DButtonLabel", PetsTabLocalization.GetInspect3DButtonLabel(lang)),
                    new KeyValuePair<string, string>("GetOpenGemSocketsButtonLabel", PetsTabLocalization.GetOpenGemSocketsButtonLabel(lang)),
                    new KeyValuePair<string, string>("GetProtectedSealLabel", PetsTabLocalization.GetProtectedSealLabel(lang)),
                    new KeyValuePair<string, string>("GetPassiveSectionTitle", PetsTabLocalization.GetPassiveSectionTitle(lang)),
                    new KeyValuePair<string, string>("GetNoPassiveLabel", PetsTabLocalization.GetNoPassiveLabel(lang)),
                    new KeyValuePair<string, string>("GetStatsSectionTitle", PetsTabLocalization.GetStatsSectionTitle(lang)),
                    new KeyValuePair<string, string>("GetGemsSectionTitle", PetsTabLocalization.GetGemsSectionTitle(lang)),
                    new KeyValuePair<string, string>("GetMetaWeightSpaceLine", PetsTabLocalization.GetMetaWeightSpaceLine(lang)),
                    new KeyValuePair<string, string>("GetEmptyStateTitle", PetsTabLocalization.GetEmptyStateTitle(lang)),
                    new KeyValuePair<string, string>("GetEmptyStateHint", PetsTabLocalization.GetEmptyStateHint(lang)),
                    new KeyValuePair<string, string>("GetEquippedOnOtherHint", PetsTabLocalization.GetEquippedOnOtherHint(lang, "Aria")),
                    new KeyValuePair<string, string>("GetDuplicateCountLabel", PetsTabLocalization.GetDuplicateCountLabel(lang, 2)),
                    new KeyValuePair<string, string>("GetSearchPlaceholder", PetsTabLocalization.GetSearchPlaceholder(lang)),
                    new KeyValuePair<string, string>("GetAllCatalogStatsHint", PetsTabLocalization.GetAllCatalogStatsHint(lang)),
                    new KeyValuePair<string, string>("GetSlotSummaryTag(0)", PetsTabLocalization.GetSlotSummaryTag(lang, 0)),
                    new KeyValuePair<string, string>("GetSlotSummaryTag(1)", PetsTabLocalization.GetSlotSummaryTag(lang, 1)),
                    new KeyValuePair<string, string>("GetSlotSummaryTag(5)", PetsTabLocalization.GetSlotSummaryTag(lang, 5))
                };

                for (int tier = 1; tier <= 6; tier++)
                {
                    entries.Add(new KeyValuePair<string, string>(
                        $"GetFilterTierLabel({tier})",
                        PetsTabLocalization.GetFilterTierLabel(lang, tier)));
                }

                for (int i = 0; i < entries.Count; i++)
                {
                    string key = $"PetsTabLocalization.{entries[i].Key}[{lang}]";
                    string value = entries[i].Value;
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"{key} must not be null or empty.");
                    AssertNoForbiddenCodePoints(key, value, checkArabicPresForms: true);
                }
            }
        }

        [Test]
        public void PetsTab_SourceAndAssetsGuard()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string mainPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SplitCharacterModalPanel.cs");
            string petsTabPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SplitCharacterModalPanel.PetsTab.cs");
            string tabIconPath = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "Tabs", "tab_pets_icon.png");

            Assert.IsTrue(File.Exists(mainPath), $"Missing {mainPath}");
            string mainSrc = File.ReadAllText(mainPath);
            StringAssert.Contains("TotalCharacterModalTabs = 10", mainSrc);
            StringAssert.Contains("Pets = 9", mainSrc);
            StringAssert.Contains("SkillTree = 3", mainSrc);
            StringAssert.Contains("Attributes = 4", mainSrc);
            StringAssert.Contains("Clan = 2", mainSrc);
            StringAssert.Contains("tab_pets", mainSrc);

            Assert.IsTrue(File.Exists(petsTabPath), $"Missing {petsTabPath}");
            string petsSrc = File.ReadAllText(petsTabPath);
            StringAssert.Contains("PetPassiveEffectsSystem.GetForPet", petsSrc,
                "SplitCharacterModalPanel.PetsTab.cs must query PetPassiveEffectsSystem.GetForPet so starter pet passives display accurately.");

            // Check zero forbidden Unicode icons in string literals of SplitCharacterModalPanel.PetsTab.cs
            string[] lines = File.ReadAllLines(petsTabPath);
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
                        string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : "";
                        AssertNoForbiddenCodePoints($"SplitCharacterModalPanel.PetsTab.cs:{lineIdx + 1}", body, checkArabicPresForms: false);
                        i = j;
                        continue;
                    }
                    i++;
                }
            }

            // Check zero dark blue-cast new Color(r, g, b[, a]) literals (b - r <= 0.01f when r, g, b < 0.2f)
            var colorRx = new Regex(
                @"new\s+Color\s*\(\s*([0-9]*\.?[0-9]+)f?\s*,\s*([0-9]*\.?[0-9]+)f?\s*,\s*([0-9]*\.?[0-9]+)f?(?:\s*,\s*[0-9]*\.?[0-9]+f?)?\s*\)",
                RegexOptions.Compiled);
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                    continue;
                int commentIdx = line.IndexOf("//", StringComparison.Ordinal);
                string codeLine = commentIdx >= 0 ? line.Substring(0, commentIdx) : line;

                foreach (Match m in colorRx.Matches(codeLine))
                {
                    float r = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    float g = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    float b = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    if (r < 0.2f && g < 0.2f && b < 0.2f)
                    {
                        Assert.LessOrEqual(b - r, 0.0101f,
                            $"SplitCharacterModalPanel.PetsTab.cs:{lineIdx + 1} has dark blue-cast Color({r}, {g}, {b}).");
                    }
                }
            }

            Assert.IsTrue(File.Exists(tabIconPath), $"Missing pet tab icon PNG at {tabIconPath}");
        }
    }
}
