using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Story;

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
            var all = new List<string>(65);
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
            Assert.AreEqual(65, allPets.Count, "Expected 4 starter + 61 expanded pets.");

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
            Assert.AreEqual(65, inv.OwnedPetIds.Count, "All 65 pets must be stored in OwnedPetIds.");
            Assert.AreEqual(65, inv.GetDistinctOwnedPetIds().Count, "All 65 pets must be distinct.");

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

        [Test]
        public void NonCanonicalPetIds_RecognizedWithZeroWeightAndZeroSlots_AndProtectedFromDiscard()
        {
            string[] validVariants =
            {
                "PET_PUG",
                " pet_roundrover ",
                "PET_T6_FENIX_RELOGIO",
                " pet_t6_borboleta_anu "
            };

            var inv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            for (int i = 0; i < validVariants.Length; i++)
            {
                string raw = validVariants[i];
                Assert.IsTrue(InventorySystem.IsPetItem(raw), $"IsPetItem('{raw}') must normalize case/whitespace.");
                Assert.IsTrue(inv.TryAddItemWithReason(raw, 1, out InventoryRejectReason reason),
                    $"TryAddItemWithReason('{raw}') failed with {reason}.");
                Assert.AreEqual(InventoryRejectReason.None, reason);
                Assert.IsTrue(inv.AddItem(raw, 1), $"AddItem('{raw}') must succeed on 0-slot/0-weight bag.");
                Assert.AreEqual(2, inv.GetCount(raw), $"GetCount('{raw}') must return 2.");
                Assert.IsFalse(WorldGroundDropZoneRules.CanDiscardItemToGround(raw, out string refusalPt, pt: true),
                    $"CanDiscardItemToGround('{raw}', pt=true) must reject pet.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(refusalPt));
                Assert.IsFalse(WorldGroundDropZoneRules.CanDiscardItemToGround(raw, out string refusalEn, pt: false),
                    $"CanDiscardItemToGround('{raw}', pt=false) must reject pet.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(refusalEn));
            }

            // Uncataloged pet ID must never be falsely accepted
            Assert.IsFalse(InventorySystem.IsPetItem("PET_T6_FENIX_CINDER"),
                "Uncataloged ID 'PET_T6_FENIX_CINDER' is not a registered pet (real T6 Phoenix is 'pet_t6_fenix_relogio').");

            // All 64 catalog pets also work in uppercase + padded form
            var allPets = GetAll64PetIds();
            for (int i = 0; i < allPets.Count; i++)
            {
                string paddedUpper = " " + allPets[i].ToUpperInvariant() + " ";
                Assert.IsTrue(InventorySystem.IsPetItem(paddedUpper), $"IsPetItem('{paddedUpper}') must return true.");
            }

            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0, inv.GridPlacements.Count);
            Assert.AreEqual(0, inv.UsedGridCells);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);

            // RemoveItem with non-canonical variants removes cleanly
            Assert.IsTrue(inv.RemoveItem(" pet_pug ", 1));
            Assert.AreEqual(1, inv.GetCount("pet_pug"));
            Assert.IsTrue(inv.RemoveItem("PET_T6_FENIX_RELOGIO", 2));
            Assert.AreEqual(0, inv.GetCount("pet_t6_fenix_relogio"));
        }

        [Test]
        public void GetDistinctOwnedPetIds_IgnoresCorruptEntries_AndCanonicalizesCasing()
        {
            var inv = new InventorySystem();
            inv.OwnedPetIds.Add(null);
            inv.OwnedPetIds.Add("");
            inv.OwnedPetIds.Add("   ");
            inv.OwnedPetIds.Add("pot_heal");
            inv.OwnedPetIds.Add("pet_corrupt_unknown");
            inv.OwnedPetIds.Add("PET_PUG");
            inv.OwnedPetIds.Add(" pet_pug ");
            inv.OwnedPetIds.Add(" pet_roundrover ");
            inv.OwnedPetIds.Add("PET_T6_FENIX_RELOGIO");

            var distinct = inv.GetDistinctOwnedPetIds();
            Assert.AreEqual(3, distinct.Count, "Corrupt/non-pet/empty entries must be filtered and valid IDs deduplicated.");
            CollectionAssert.AreEquivalent(
                new[] { "pet_pug", "pet_roundrover", "pet_t6_fenix_relogio" },
                distinct);
            for (int i = 0; i < distinct.Count; i++)
            {
                Assert.AreEqual(distinct[i].ToLowerInvariant(), distinct[i],
                    $"GetDistinctOwnedPetIds must return canonical ID casing, got '{distinct[i]}'.");
            }
        }

        [Test]
        public void MigratePetsFromBag_HandlesMixedCaseAndPaddedPets_LockstepNonLockstepOrphans_AndOverflow()
        {
            var potDef = ItemCatalog.Get("pot_heal");
            Assert.IsNotNull(potDef);

            // Subcase A: 1:1 lockstep with mixed-case / padded IDs
            var invLock = new InventorySystem { MaxSlots = 20, MaxWeight = 100f };
            invLock.Stacks.Add(new ItemStack { ItemId = "PET_PUG", Quality = ItemQuality.Normal, Quantity = 1 });
            invLock.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "lk_1",
                ItemId = "PET_PUG",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 0,
                GridY = 0,
                Width = 2,
                Height = 1
            });
            invLock.Stacks.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 2 });
            invLock.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "lk_2",
                ItemId = "pot_heal",
                Quality = ItemQuality.Normal,
                Quantity = 2,
                GridX = 4,
                GridY = 1,
                Width = Math.Max(1, potDef.GridWidth),
                Height = Math.Max(1, potDef.GridHeight)
            });
            invLock.Stacks.Add(new ItemStack { ItemId = " pet_roundrover ", Quality = ItemQuality.Normal, Quantity = 1 });
            invLock.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "lk_3",
                ItemId = " pet_roundrover ",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 2,
                GridY = 0,
                Width = 2,
                Height = 1
            });

            int movedLock = invLock.MigratePetsFromBag();
            Assert.AreEqual(2, movedLock);
            Assert.AreEqual(1, invLock.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(1, invLock.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(1, invLock.Stacks.Count);
            Assert.AreEqual(1, invLock.GridPlacements.Count);
            Assert.AreEqual("pot_heal", invLock.Stacks[0].ItemId);
            Assert.AreEqual(4, invLock.GridPlacements[0].GridX, "Non-pet GridX must be preserved on lockstep migration.");
            Assert.AreEqual(1, invLock.GridPlacements[0].GridY, "Non-pet GridY must be preserved on lockstep migration.");
            Assert.AreEqual((float)Math.Round(potDef.Weight * 2d, 2), invLock.CurrentWeight, 0.001f);

            // Subcase B: Non-lockstep (matched stack+placement not double-counted + orphan GridPlacement recovered + Overflow Qty > 1)
            // Keep MaxWeight tightly capped to existing Stacks weight so TryClaimOverflowMailbox retains non-pet overflow item
            float tightPotWeight = (float)Math.Round(potDef.Weight * 2d, 2);
            var invDesync = new InventorySystem { MaxSlots = 20, MaxWeight = tightPotWeight };
            invDesync.Stacks.Add(new ItemStack { ItemId = "PET_PUG", Quality = ItemQuality.Normal, Quantity = 1 });
            invDesync.Stacks.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 2 });

            invDesync.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "ds_1",
                ItemId = " pet_pug ",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 0,
                GridY = 0,
                Width = 2,
                Height = 1
            });
            invDesync.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "ds_orphan",
                ItemId = "PET_ROUNDROVER",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 2,
                GridY = 0,
                Width = 2,
                Height = 1
            });
            invDesync.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "ds_pot",
                ItemId = "pot_heal",
                Quality = ItemQuality.Normal,
                Quantity = 2,
                GridX = 5,
                GridY = 0,
                Width = Math.Max(1, potDef.GridWidth),
                Height = Math.Max(1, potDef.GridHeight)
            });

            invDesync.OverflowMailbox.Add(new ItemStack { ItemId = " PET_T6_FENIX_RELOGIO ", Quality = ItemQuality.Normal, Quantity = 2 });
            invDesync.OverflowMailbox.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 1 });

            int movedDesync = invDesync.MigratePetsFromBag();
            Assert.AreEqual(4, movedDesync, "1 matched pug + 1 orphan roundrover + 2 overflow phoenix = 4.");
            Assert.AreEqual(1, invDesync.GetOwnedPetCount("pet_pug"), "Matched stack+placement must not double-count.");
            Assert.AreEqual(1, invDesync.GetOwnedPetCount("pet_roundrover"), "Orphan pet placement must be recovered.");
            Assert.AreEqual(2, invDesync.GetOwnedPetCount("pet_t6_fenix_relogio"), "Overflow pet stack Qty=2 must migrate completely.");
            Assert.AreEqual(1, invDesync.Stacks.Count);
            Assert.AreEqual(1, invDesync.GridPlacements.Count);
            Assert.AreEqual("pot_heal", invDesync.Stacks[0].ItemId);
            Assert.AreEqual(2, invDesync.Stacks[0].Quantity);
            Assert.AreEqual(1, invDesync.OverflowMailbox.Count);
            Assert.AreEqual("pot_heal", invDesync.OverflowMailbox[0].ItemId);
            Assert.AreEqual(0, invDesync.MigratePetsFromBag(), "Second MigratePetsFromBag call must be idempotent.");
        }

        [Test]
        public void EquipmentManager_AutoEquipBestFromInventory_ScansOwnedPetIds_AndUpgradesStrongestPet()
        {
            var inv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            Assert.IsTrue(inv.AddItem("pet_pug", 1));
            Assert.IsTrue(inv.AddItem("pet_t6_borboleta_anu", 1));
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0, inv.HistoricalStacks.Count);

            // Unequipped hero equips strongest T6 pet from OwnedPetIds
            var highHero = new CombatUnitState
            {
                UnitId = "hero_autoequip_90",
                Name = "Vanguard",
                Level = 90,
                IsPlayerTeam = true,
                BaseAtk = 100,
                BaseMag = 40,
                BaseMaxHp = 500,
                CurrentHp = 500
            };

            int equippedCount = EquipmentManager.AutoEquipBestFromInventory(
                highHero, inv, AutoLevelUpDestinyMode.Balanced, out List<string> equippedNames);
            Assert.GreaterOrEqual(equippedCount, 1);
            Assert.AreEqual("pet_t6_borboleta_anu", highHero.EquippedPetId,
                "AutoEquipBestFromInventory must scan OwnedPetIds and pick the strongest T6 pet.");
            Assert.AreEqual(0, inv.GetOwnedPetCount("pet_t6_borboleta_anu"));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_pug"));
            Assert.IsTrue(equippedNames != null && equippedNames.Count >= 1);

            // Hero already wearing strongest defensive T6 pet does NOT downgrade to weaker pet in OwnedPetIds
            var defInv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            defInv.AddItem("pet_pug", 1);
            defInv.AddItem("pet_t6_quelonio_cidadela", 1);
            var defHero = new CombatUnitState
            {
                UnitId = "hero_autoequip_def",
                Name = "Bulwark",
                Level = 90,
                IsPlayerTeam = true,
                BaseAtk = 40,
                BaseMag = 20,
                BaseMaxHp = 800,
                CurrentHp = 800
            };
            Assert.IsTrue(EquipmentManager.EquipItem(defHero, "pet_t6_quelonio_cidadela", defInv, out _));
            int defCount = EquipmentManager.AutoEquipBestFromInventory(
                defHero, defInv, AutoLevelUpDestinyMode.Defensive, out _);
            Assert.AreEqual(0, defCount, "AutoEquipBestFromInventory must never downgrade a stronger equipped pet.");
            Assert.AreEqual("pet_t6_quelonio_cidadela", defHero.EquippedPetId);

            // Upgrade from T1 pet already equipped to T6 pet in OwnedPetIds
            var upgInv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            upgInv.AddItem("pet_t1_besouro_bit", 1);
            upgInv.AddItem("pet_t6_valquiria_armada", 1);
            var upgHero = new CombatUnitState
            {
                UnitId = "hero_autoequip_upg",
                Name = "Striker",
                Level = 85,
                IsPlayerTeam = true,
                BaseAtk = 120,
                BaseMag = 20,
                BaseMaxHp = 400,
                CurrentHp = 400
            };
            Assert.IsTrue(EquipmentManager.EquipItem(upgHero, "pet_t1_besouro_bit", upgInv, out _));
            int upgCount = EquipmentManager.AutoEquipBestFromInventory(
                upgHero, upgInv, AutoLevelUpDestinyMode.Aggressive, out _);
            Assert.AreEqual(1, upgCount);
            Assert.AreEqual("pet_t6_valquiria_armada", upgHero.EquippedPetId);
            Assert.AreEqual(1, upgInv.GetOwnedPetCount("pet_t1_besouro_bit"));
        }

        [Test]
        public void ZeroSpaceCapacityConsumers_IgnoreUnmigratedPets_AcrossShopGemsKitchenAndComparison()
        {
            var pugDef = ItemCatalog.Get("pet_pug");
            var potDef = ItemCatalog.Get("pot_heal");
            var gemDef = ItemCatalog.Get("gem_rubi_t1");
            Assert.IsNotNull(pugDef);
            Assert.IsNotNull(potDef);
            Assert.IsNotNull(gemDef);

            // 1. InventorySystem.UsedGridCells & UniversalShopLogic ignore unmigrated padded/upper pets
            var shopInv = new InventorySystem { MaxSlots = 1, MaxWeight = 10f, Gold = 100000 };
            shopInv.Stacks.Add(new ItemStack { ItemId = " PET_PUG ", Quality = ItemQuality.Normal, Quantity = 1 });
            shopInv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "unmig_pug",
                ItemId = " PET_PUG ",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 0,
                GridY = 0,
                Width = 2,
                Height = 1
            });

            Assert.AreEqual(0, shopInv.UsedGridCells, "UsedGridCells must exclude unmigrated pet placements.");
            UniversalShopLogic.ComputeBackpackCellUsage(shopInv, out int usedCells, out int totalCells);
            Assert.AreEqual(0, usedCells, "UniversalShopLogic.ComputeBackpackCellUsage must exclude unmigrated pets.");
            Assert.Greater(totalCells, 0);

            var buyRow = new UniversalShopRowModel
            {
                Mode = ShopModeTab.Buy,
                ItemId = "pot_heal",
                Definition = potDef,
                MaxStock = 5,
                AvailableQuantity = 5,
                NormalBasePrice = 10,
                EffectiveUnitPrice = 10
            };
            int maxBuy = UniversalShopLogic.ComputeMaxActionQuantity(buyRow, shopInv);
            Assert.Greater(maxBuy, 0, "UniversalShopLogic.ComputeMaxActionQuantity must ignore unmigrated pet slots/cells.");

            // 2. GemSocketRules (CanFitBatchAfterRemoval via CanFitMultipleItems & TryUnsocket) ignores unmigrated pets
            MethodInfo canFitMultipleMethod = typeof(GemSocketRules).GetMethod(
                "CanFitMultipleItems",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(canFitMultipleMethod, "GemSocketRules.CanFitMultipleItems contract missing.");
            bool canFitGem = (bool)canFitMultipleMethod.Invoke(null, new object[] { shopInv, new[] { "gem_rubi_t1" } });
            Assert.IsTrue(canFitGem,
                "GemSocketRules.CanFitBatchAfterRemoval must ignore unmigrated pet occupying GridPlacements.");

            var armor = ItemCatalog.Get("eq_armor_iron");
            if (armor == null || armor.GemSlots <= 0)
            {
                foreach (var d in ItemCatalog.All)
                {
                    if (d != null && d.Category == ItemCategory.Equipment && d.EquipSlot == EquipmentSlot.Armor
                        && d.GemSlots >= 1 && !UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(d))
                    {
                        armor = d;
                        break;
                    }
                }
            }
            Assert.IsNotNull(armor);

            var gemInv = new InventorySystem { MaxSlots = 2, MaxWeight = 20f };
            gemInv.AddItem(armor.Id, 1);
            gemInv.AddItem("gem_rubi_t1", 2);
            var gemUnit = new CombatUnitState { UnitId = "hero_gem_pet", Name = "Gemma", Level = 40 };
            Assert.IsTrue(EquipmentManager.EquipItem(gemUnit, armor.Id, gemInv, out _));
            Assert.IsTrue(GemSocketRules.TrySocket(gemUnit, EquipmentSlot.Armor, 0, "gem_rubi_t1", gemInv).Success);
            // Inject unmigrated pet in Stacks + GridPlacements (merge on remaining gem_rubi_t1 stack tests liveStacks/occupied)
            gemInv.Stacks.Add(new ItemStack { ItemId = "PET_T6_FENIX_RELOGIO", Quality = ItemQuality.Normal, Quantity = 1 });
            gemInv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "unmig_fenix",
                ItemId = "PET_T6_FENIX_RELOGIO",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 2,
                GridY = 0,
                Width = 2,
                Height = 1
            });
            var unsocketRes = GemSocketRules.TryUnsocket(gemUnit, EquipmentSlot.Armor, 0, gemInv);
            Assert.AreEqual(GemSocketResultCode.Removed, unsocketRes.Code,
                "GemSocketRules.TryUnsocket must ignore unmigrated pet slots/cells.");

            // 3. KitchenCookingSystem.CanReceiveCookOutput ignores unmigrated pets
            var cookInfo = KitchenCookingSystem.GetRecipe("cook_atk_steak");
            Assert.IsNotNull(cookInfo);
            var cookInv = new InventorySystem { MaxSlots = 1, MaxWeight = 2f };
            cookInv.AddFarmItem("crop_turnip", 2);
            cookInv.Stacks.Add(new ItemStack { ItemId = " PET_PUG ", Quality = ItemQuality.Normal, Quantity = 1 });
            cookInv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "cook_unmig_pug",
                ItemId = " PET_PUG ",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 0,
                GridY = 0,
                Width = 2,
                Height = 1
            });

            MethodInfo canReceiveMethod = typeof(KitchenCookingSystem).GetMethod(
                "CanReceiveCookOutput",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(canReceiveMethod, "KitchenCookingSystem.CanReceiveCookOutput contract missing.");
            bool canReceive = (bool)canReceiveMethod.Invoke(null, new object[]
            {
                cookInv,
                cookInfo.Recipe,
                cookInfo.ResultDef,
                cookInfo.SuperiorResultDef,
                1,
                false
            });
            Assert.IsTrue(canReceive,
                "KitchenCookingSystem.CanReceiveCookOutput must ignore unmigrated pet in Stacks/GridPlacements.");

            // Also verify full CookWithOutcome flow when unmigrated pet sits alongside existing output stack
            var cookExecInv = new InventorySystem { MaxSlots = 2, MaxWeight = 5f };
            cookExecInv.AddFarmItem("crop_turnip", 2);
            cookExecInv.AddItem(cookInfo.ResultDef.Id, 1);
            cookExecInv.Stacks.Add(new ItemStack { ItemId = " PET_PUG ", Quality = ItemQuality.Normal, Quantity = 1 });
            cookExecInv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "cook_exec_pug",
                ItemId = " PET_PUG ",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 2,
                GridY = 0,
                Width = 2,
                Height = 1
            });
            var cookResult = KitchenCookingSystem.CookWithOutcome(
                "cook_atk_steak", 1, cookExecInv, armoryLevel: 1, KitchenLocation.MotherShipGalley, () => 0.5f);
            Assert.IsTrue(cookResult.Ok, $"CookWithOutcome failed with unmigrated pet present: {cookResult.Message}");

            // 4. ItemHoverComparisonEngine enforces 0 weight, 0 SOB price, and excludes pets from CountBagComparisonTypes
            var allPets = GetAll64PetIds();
            for (int i = 0; i < allPets.Count; i++)
            {
                var pdef = ItemCatalog.Get(allPets[i]);
                var report = ItemHoverComparisonEngine.BuildComparison(pdef, gemUnit, stackQuantity: 5);
                Assert.IsNotNull(report);
                Assert.AreEqual(0f, report.TotalWeightKg, 0.0001f, $"Hover TotalWeightKg must be 0 for {pdef.Id}.");
                Assert.AreEqual(0, report.SellPriceSovereigns, $"Hover SellPriceSovereigns must be 0 for {pdef.Id}.");
            }

            var cmpInv = new InventorySystem { MaxSlots = 10, MaxWeight = 50f };
            cmpInv.AddItem("eq_sword_iron", 1);
            cmpInv.Stacks.Add(new ItemStack { ItemId = " PET_PUG ", Quality = ItemQuality.Normal, Quantity = 1 });
            cmpInv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "cmp_pug",
                ItemId = " PET_PUG ",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 3,
                GridY = 0,
                Width = 2,
                Height = 1
            });
            var cmpCounts = ItemHoverComparisonEngine.CountBagComparisonTypes(cmpInv, gemUnit);
            Assert.AreEqual(1, cmpCounts.EquipTotal,
                "CountBagComparisonTypes must ignore unmigrated pets and count only regular bag equipment.");
        }

        [Test]
        public void PetsTabLocalization_AllNewMethods_AndRefusals_All7Languages_ValidAndClean()
        {
            GameLanguage[] languages = (GameLanguage[])Enum.GetValues(typeof(GameLanguage));
            string[] statKeys = { "ATK", "MAG", "DEF", "MDEF", "HP", "MP", "VEL", "CRIT", "ACC", "RANGE" };
            string[] rarityInputs =
            {
                "Normal", "Rare", "Epic", "Legendary", "UltraLegendary", "Unique", "BossUnique",
                "Comum", "Incomum", "Raro", "Épico", "Lendário", "Ultra Lendário", "Único",
                "Common", "Uncommon", "Ultra Legendary", "Boss Unique"
            };
            string[] ptOnlyRarities = { "Comum", "Incomum", "Raro", "Épico", "Lendário", "Ultra Lendário", "Único", "Único de Chefe" };

            var pugDef = ItemCatalog.Get("pet_pug");
            var fenixDef = ItemCatalog.Get("pet_t6_fenix_relogio");
            Assert.IsNotNull(pugDef);
            Assert.IsNotNull(fenixDef);

            foreach (GameLanguage lang in languages)
            {
                var checks = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("GetLevelShortBadge", PetsTabLocalization.GetLevelShortBadge(lang, 40)),
                    new KeyValuePair<string, string>("GetInventoryBagTabSubtitle(false)", PetsTabLocalization.GetInventoryBagTabSubtitle(lang, false)),
                    new KeyValuePair<string, string>("GetInventoryBagTabSubtitle(true)", PetsTabLocalization.GetInventoryBagTabSubtitle(lang, true)),
                    new KeyValuePair<string, string>("GetFilterEmptyTitle", PetsTabLocalization.GetFilterEmptyTitle(lang)),
                    new KeyValuePair<string, string>("GetFilterEmptyHint", PetsTabLocalization.GetFilterEmptyHint(lang)),
                    new KeyValuePair<string, string>("GetClearFiltersLabel", PetsTabLocalization.GetClearFiltersLabel(lang)),
                    new KeyValuePair<string, string>("GetSpareCopyAvailableBadge", PetsTabLocalization.GetSpareCopyAvailableBadge(lang, 2, "Aria")),
                    new KeyValuePair<string, string>("GetTransferFromOtherButtonLabel", PetsTabLocalization.GetTransferFromOtherButtonLabel(lang, "Aria")),
                    new KeyValuePair<string, string>("GetTransferFromOtherSuccess", PetsTabLocalization.GetTransferFromOtherSuccess(lang, "Pug", "Aria", "Kael")),
                    new KeyValuePair<string, string>("GetTransferBlockedGemsFull", PetsTabLocalization.GetTransferBlockedGemsFull(lang)),
                    new KeyValuePair<string, string>("GetOpenPetsTabButtonLabel", PetsTabLocalization.GetOpenPetsTabButtonLabel(lang)),
                    new KeyValuePair<string, string>("GetEquipmentSlotPetHint", PetsTabLocalization.GetEquipmentSlotPetHint(lang)),
                    new KeyValuePair<string, string>("GetHudDrawerPetsSectionHeader", PetsTabLocalization.GetHudDrawerPetsSectionHeader(lang, 4)),
                    new KeyValuePair<string, string>("SellRefusal(pug)", HistoricalItemRules.SellRefusal(pugDef, lang)),
                    new KeyValuePair<string, string>("DiscardRefusal(pug)", HistoricalItemRules.DiscardRefusal(pugDef, lang)),
                    new KeyValuePair<string, string>("SellRefusal(fenix)", HistoricalItemRules.SellRefusal(fenixDef, lang)),
                    new KeyValuePair<string, string>("DiscardRefusal(fenix)", HistoricalItemRules.DiscardRefusal(fenixDef, lang))
                };

                for (int i = 0; i < statKeys.Length; i++)
                {
                    checks.Add(new KeyValuePair<string, string>(
                        $"GetStatShortLabel({statKeys[i]})",
                        PetsTabLocalization.GetStatShortLabel(lang, statKeys[i])));
                }

                for (int i = 0; i < rarityInputs.Length; i++)
                {
                    string rarVal = PetsTabLocalization.GetRarityLabel(lang, rarityInputs[i]);
                    checks.Add(new KeyValuePair<string, string>($"GetRarityLabel({rarityInputs[i]})", rarVal));

                    if (lang != GameLanguage.BR && lang != GameLanguage.PT)
                    {
                        for (int p = 0; p < ptOnlyRarities.Length; p++)
                        {
                            Assert.AreNotEqual(ptOnlyRarities[p], rarVal,
                                $"GetRarityLabel({lang}, '{rarityInputs[i]}') leaked Portuguese rarity '{rarVal}'.");
                        }
                    }
                }

                for (int i = 0; i < checks.Count; i++)
                {
                    string label = $"[{lang}] {checks[i].Key}";
                    Assert.IsFalse(string.IsNullOrWhiteSpace(checks[i].Value), $"{label} must not be empty.");
                    AssertNoForbiddenCodePoints(label, checks[i].Value, checkArabicPresForms: true);
                }
            }
        }

        [Test]
        public void All64Pets_All7Languages_PassivesNamesAndTranslate_ZeroLeaks()
        {
            GameLanguage[] languages = (GameLanguage[])Enum.GetValues(typeof(GameLanguage));
            var allPets = GetAll64PetIds();
            string[] ptLeaks =
            {
                "recebido", "Companheiro", "segue o herói", "Passiva",
                " e ", "Executar", "Perfuração", "Dano Crítico", "Dano Físico", "Dano Mágico"
            };

            for (int i = 0; i < allPets.Count; i++)
            {
                string petId = allPets[i];
                var def = ItemCatalog.Get(petId);
                var passive = PetPassiveEffectsSystem.GetForPet(petId);
                Assert.IsNotNull(def, petId);
                Assert.IsNotNull(passive, petId);

                foreach (GameLanguage lang in languages)
                {
                    string displayName = PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang);
                    string passiveName = PetsTabLocalization.GetPassiveName(petId, lang, passive.NamePt);
                    string passiveDesc = PetsTabLocalization.GetPassiveDescription(petId, lang, passive.DescriptionPt);
                    string trName = MultiLanguageTextCatalog.Translate(def.Name, lang);
                    string trDesc = MultiLanguageTextCatalog.Translate(def.Description, lang);
                    string trPassiveDesc = MultiLanguageTextCatalog.Translate(passive.DescriptionPt, lang);

                    string[] outputs = { displayName, passiveName, passiveDesc, trName, trDesc, trPassiveDesc };
                    for (int k = 0; k < outputs.Length; k++)
                    {
                        Assert.IsFalse(string.IsNullOrWhiteSpace(outputs[k]),
                            $"Empty localization for pet '{petId}' lang={lang} idx={k}.");
                        AssertNoForbiddenCodePoints($"pet={petId} lang={lang} idx={k}", outputs[k], checkArabicPresForms: true);
                    }

                    if (lang == GameLanguage.EN)
                    {
                        Assert.IsFalse(passiveDesc.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0,
                            $"EN passive description for '{petId}' must use SOB instead of 'Gold': {passiveDesc}");
                        Assert.IsFalse(trPassiveDesc.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0,
                            $"EN translated passive description for '{petId}' must use SOB instead of 'Gold': {trPassiveDesc}");
                    }

                    if (lang != GameLanguage.BR && lang != GameLanguage.PT)
                    {
                        string[] leakTargets = { displayName, passiveDesc, trDesc, trPassiveDesc };
                        for (int k = 0; k < leakTargets.Length; k++)
                        {
                            for (int l = 0; l < ptLeaks.Length; l++)
                            {
                                Assert.IsFalse(leakTargets[k].IndexOf(ptLeaks[l], StringComparison.Ordinal) >= 0,
                                    $"Portuguese leak '{ptLeaks[l]}' in [{lang}] pet '{petId}': '{leakTargets[k]}'.");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void MultiLanguageTextCatalog_WrappedColorExecuteStrings_All7Languages_NoTagCorruptionOrPtLeak()
        {
            GameLanguage[] languages = (GameLanguage[])Enum.GetValues(typeof(GameLanguage));
            string[] executePetIds =
            {
                "pet_t2_vespa_prisma",
                "pet_t3_louva_vidro",
                "pet_t4_lince_penumbra",
                "pet_t5_mantis_eclipse",
                "pet_t6_pantera_singular"
            };
            string[] ptLeaks = { "Executar", "Dano Crítico", "Companheiro", "segue", "Passiva", " e " };

            for (int i = 0; i < executePetIds.Length; i++)
            {
                string petId = executePetIds[i];
                var def = ItemCatalog.Get(petId);
                var passive = PetPassiveEffectsSystem.GetForPet(petId);
                Assert.IsNotNull(def, petId);
                Assert.IsNotNull(passive, petId);

                string wrappedPassive = "<color=#FFD566>" + passive.DescriptionPt + "</color>";
                string wrappedFullDesc = "<color=#FFD566>" + def.Description + "</color>";
                string[] inputs = { wrappedPassive, wrappedFullDesc };

                foreach (GameLanguage lang in languages)
                {
                    for (int s = 0; s < inputs.Length; s++)
                    {
                        string translated = MultiLanguageTextCatalog.Translate(inputs[s], lang);
                        StringAssert.Contains("<color=#FFD566>", translated,
                            $"Opening color tag corrupted in [{lang}] for {petId}.");
                        StringAssert.Contains("</color>", translated,
                            $"Closing color tag corrupted in [{lang}] for {petId}.");
                        Assert.IsFalse(translated.IndexOf('\uE000') >= 0 || translated.IndexOf('\uE001') >= 0,
                            $"Internal rich-text placeholder leaked in [{lang}] for {petId}: {translated}");
                        bool hasThresholdPct = lang == GameLanguage.FR
                            ? translated.IndexOf("50 %", StringComparison.Ordinal) >= 0
                            : translated.IndexOf("50%", StringComparison.Ordinal) >= 0;
                        Assert.IsTrue(hasThresholdPct,
                            $"50% threshold lost/corrupted in [{lang}] for {petId}: {translated}");
                        if (lang != GameLanguage.CH && lang != GameLanguage.AR)
                        {
                            Assert.IsTrue(translated.IndexOf("<50", StringComparison.Ordinal) >= 0,
                                $"Less-than threshold '<50' lost/corrupted in [{lang}] for {petId}: {translated}");
                        }
                        AssertNoForbiddenCodePoints($"wrapped[{lang}] {petId}", translated, checkArabicPresForms: true);

                        if (lang != GameLanguage.BR && lang != GameLanguage.PT)
                        {
                            for (int l = 0; l < ptLeaks.Length; l++)
                            {
                                Assert.IsFalse(translated.IndexOf(ptLeaks[l], StringComparison.Ordinal) >= 0,
                                    $"Portuguese leak '{ptLeaks[l]}' in wrapped <color=#FFD566> translation [{lang}] for {petId}: '{translated}'.");
                            }
                        }
                    }
                }
            }
        }

        private static void InjectUnmigratedPaddedPug(InventorySystem inv, int gridX = 0, int gridY = 0)
        {
            inv.Stacks.Add(new ItemStack { ItemId = " PET_PUG ", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "unmig_pug_" + gridX + "_" + gridY,
                ItemId = " PET_PUG ",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = gridX,
                GridY = gridY,
                Width = 2,
                Height = 1
            });
        }

        [Test]
        public void TotalOwnedPetsCount_ExcludesCorruptNullBlankAndNonPetEntries_WhileCountingDuplicates()
        {
            var inv = new InventorySystem();
            Assert.AreEqual(0, inv.TotalOwnedPetsCount);

            inv.OwnedPetIds = null;
            Assert.AreEqual(0, inv.TotalOwnedPetsCount);

            inv.OwnedPetIds = new List<string>
            {
                null,
                "",
                "   ",
                "pot_heal",
                "eq_sword_iron",
                "crop_turnip",
                "crystal_01_materia",
                "pet_corrupt_unknown",
                "PET_INEXISTENTE",
                "pet_t6_fenix_cinder",
                "pet_pug",
                "pet_pug",
                " PET_PUG ",
                " pet_roundrover ",
                "PET_T6_FENIX_RELOGIO"
            };

            Assert.AreEqual(15, inv.OwnedPetIds.Count);
            Assert.AreEqual(5, inv.TotalOwnedPetsCount,
                "TotalOwnedPetsCount must exclude null/blank/corrupt/non-pet IDs while preserving valid duplicates.");
            Assert.AreEqual(3, inv.GetDistinctOwnedPetIds().Count);
            Assert.AreEqual(3, inv.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_t6_fenix_relogio"));

            Assert.IsTrue(inv.TryAddPetToCollection("pet_pug", 2));
            Assert.AreEqual(7, inv.TotalOwnedPetsCount);
            Assert.IsTrue(inv.RemoveItem(" PET_PUG ", 2));
            Assert.AreEqual(5, inv.TotalOwnedPetsCount);
        }

        [Test]
        public void UnmigratedPaddedPetAtExactMaxSlots_ShopBuyUnequipCookOverflowAndSync_SucceedWithoutGridFull()
        {
            // 1. NpcMerchantShop.TryBuyItem at MaxSlots = 1 with unmigrated " PET_PUG "
            var shopInv = new InventorySystem { MaxSlots = 1, MaxWeight = 20f, Gold = 5000 };
            InjectUnmigratedPaddedPug(shopInv);
            var shop = new NpcMerchantShop();
            shop.AddStockEntry("pot_heal", 3);
            bool bought = shop.TryBuyItem(shopInv, "pot_heal", 1, out int goldSpent, out string shopMsg);
            Assert.IsTrue(bought, $"NpcMerchantShop.TryBuyItem failed at MaxSlots=1 with unmigrated pet: {shopMsg}");
            Assert.Greater(goldSpent, 0);
            Assert.AreEqual(1, shopInv.GetCount("pot_heal"));
            Assert.AreEqual(1, shopInv.MigratePetsFromBag(), "TryBuyItem must preserve unmigrated PET_PUG until explicit migration.");
            Assert.AreEqual(1, shopInv.GetOwnedPetCount("pet_pug"));

            // 2. EquipmentManager.UnequipSlot(Pet) with 5 socketed gems at MaxSlots = 5 with unmigrated " PET_PUG "
            var unequipInv = new InventorySystem { MaxSlots = 5, MaxWeight = 20f };
            var pet5 = ItemCatalog.Get("pet_t6_borboleta_anu");
            Assert.IsNotNull(pet5);
            Assert.AreEqual(5, pet5.GemSlots);
            var hero = new CombatUnitState
            {
                UnitId = "hero_5gem_unmig",
                Name = "GemHero",
                Level = 85,
                IsPlayerTeam = true,
                BaseMaxHp = 500,
                CurrentHp = 500,
                BaseMaxMp = 150,
                CurrentMp = 150
            };
            Assert.IsTrue(unequipInv.AddItem(pet5.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(hero, pet5.Id, unequipInv, out string equipMsg), equipMsg);

            string[] fiveGems = { "gem_rubi_t1", "gem_safira_t1", "gem_esmeralda_t1", "gem_diamante_t1", "gem_ametista_t1" };
            for (int i = 0; i < fiveGems.Length; i++)
            {
                Assert.IsTrue(unequipInv.AddItem(fiveGems[i], 1));
                var sRes = GemSocketRules.TrySocket(hero, EquipmentSlot.Pet, i, fiveGems[i], unequipInv);
                Assert.IsTrue(sRes.Success, $"Failed socketing {fiveGems[i]} into slot {i}: {sRes.Code}");
            }
            Assert.AreEqual(0, unequipInv.Stacks.Count);

            InjectUnmigratedPaddedPug(unequipInv);
            bool unequipped = EquipmentManager.UnequipSlot(hero, EquipmentSlot.Pet, unequipInv, out string unequipMsg);
            Assert.IsTrue(unequipped, $"UnequipSlot(Pet) with 5 gems failed at MaxSlots=5 with unmigrated pet: {unequipMsg}");
            Assert.IsTrue(string.IsNullOrEmpty(hero.EquippedPetId));
            Assert.AreEqual(0, hero.SocketedGems.Count);
            for (int i = 0; i < fiveGems.Length; i++)
                Assert.AreEqual(1, unequipInv.GetCount(fiveGems[i]), $"Gem {fiveGems[i]} missing after unequip.");
            Assert.AreEqual(1, unequipInv.GetOwnedPetCount(pet5.Id));
            Assert.AreEqual(1, unequipInv.MigratePetsFromBag(), "UnequipSlot(Pet) must preserve unmigrated PET_PUG until explicit migration.");

            // 3. KitchenCookingSystem.CookWithOutcome at MaxSlots = 1 with unmigrated " PET_PUG "
            var cookInfo = KitchenCookingSystem.GetRecipe("cook_atk_steak");
            Assert.IsNotNull(cookInfo);
            var cookInv = new InventorySystem { MaxSlots = 1, MaxWeight = 20f };
            Assert.IsTrue(cookInv.AddFarmItem("crop_turnip", 2));
            InjectUnmigratedPaddedPug(cookInv);
            var cookResult = KitchenCookingSystem.CookWithOutcome(
                "cook_atk_steak", 1, cookInv, armoryLevel: 1, KitchenLocation.MotherShipGalley, () => 0.5f);
            Assert.IsTrue(cookResult.Ok, $"CookWithOutcome failed at MaxSlots=1 with unmigrated pet: {cookResult.Message}");
            Assert.AreEqual(1, cookInv.GetCount(cookInfo.ResultDef.Id));
            Assert.AreEqual(1, cookInv.MigratePetsFromBag(), "CookWithOutcome must preserve unmigrated PET_PUG until explicit migration.");

            // 4. TryClaimOverflowMailbox at MaxSlots = 1 with unmigrated " PET_PUG "
            var mailInv = new InventorySystem { MaxSlots = 1, MaxWeight = 20f };
            InjectUnmigratedPaddedPug(mailInv);
            mailInv.OverflowMailbox.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 2 });
            int claimed = mailInv.TryClaimOverflowMailbox();
            Assert.AreEqual(2, claimed, "TryClaimOverflowMailbox must claim pot_heal at MaxSlots=1 while ignoring unmigrated PET_PUG.");
            Assert.AreEqual(0, mailInv.OverflowMailbox.Count);
            Assert.AreEqual(2, mailInv.GetCount("pot_heal"));
            Assert.AreEqual(1, mailInv.MigratePetsFromBag(), "TryClaimOverflowMailbox must preserve unmigrated PET_PUG until explicit migration.");

            // 5. EnsureGridSynchronized at MaxSlots = 1 (both lockstep and forced desync rebuild)
            var syncInv = new InventorySystem { MaxSlots = 1, MaxWeight = 20f };
            InjectUnmigratedPaddedPug(syncInv, 0, 0);
            Assert.IsTrue(syncInv.TryAddItemWithReason("pot_heal", 1, out InventoryRejectReason addReason),
                $"TryAddItemWithReason('pot_heal') failed at MaxSlots=1: {addReason}");
            Assert.AreEqual(InventoryRejectReason.None, addReason);

            syncInv.EnsureGridSynchronized();
            Assert.AreEqual(0, syncInv.OverflowMailbox.Count, "Lockstep EnsureGridSynchronized must not overflow pot_heal.");
            Assert.AreEqual(1, syncInv.GetCount("pot_heal"));

            syncInv.GridPlacements.Clear();
            syncInv.EnsureGridSynchronized();
            Assert.AreEqual(0, syncInv.OverflowMailbox.Count, "Rebuild EnsureGridSynchronized must not overflow pot_heal.");
            Assert.AreEqual(1, syncInv.GetCount("pot_heal"));
            Assert.AreEqual(2, syncInv.Stacks.Count);
            Assert.AreEqual(2, syncInv.GridPlacements.Count);
            Assert.AreEqual(0, syncInv.OwnedPetIds.Count, "EnsureGridSynchronized must not auto-migrate pets.");
            Assert.AreEqual(1, syncInv.MigratePetsFromBag());
        }

        [Test]
        public void GemSocketRules_WhitespacePaddedDestinyCrystalsAndGems_AndPublicCanFitItemsInInventoryParity()
        {
            // 1. IsSocketableId handles whitespace & mixed-case Destiny Crystals and gems
            for (int i = 0; i < DestinyCrystalCatalog.All.Count; i++)
            {
                string cid = DestinyCrystalCatalog.All[i].CrystalId;
                Assert.IsTrue(GemSocketRules.IsSocketableId(" " + cid + " "), $"IsSocketableId failed for padded '{cid}'.");
                Assert.IsTrue(GemSocketRules.IsSocketableId(" " + cid.ToUpperInvariant() + " "), $"IsSocketableId failed for upper padded '{cid}'.");
            }
            Assert.IsTrue(GemSocketRules.IsSocketableId(" gem_rubi_t1 "));
            Assert.IsTrue(GemSocketRules.IsSocketableId(" GEM_SAFIRA_T3 "));
            Assert.IsFalse(GemSocketRules.IsSocketableId(null));
            Assert.IsFalse(GemSocketRules.IsSocketableId("   "));
            Assert.IsFalse(GemSocketRules.IsSocketableId(" crystal_inexistente "));
            Assert.IsFalse(GemSocketRules.IsSocketableId(" pot_heal "));

            // 2. TryReturnAllGemsFromSlots & RestoreReturnedGems handle whitespace-padded Destiny Crystals + gems on normal bag
            var inv = new InventorySystem { MaxSlots = 4, MaxWeight = 20f };
            var unit = new CombatUnitState
            {
                UnitId = "hero_destiny_pad",
                Name = "DestinyHero",
                Level = 85,
                IsPlayerTeam = true,
                BaseMaxHp = 500,
                CurrentHp = 500,
                BaseMaxMp = 200,
                CurrentMp = 200,
                EquippedWeaponId = DestinyCrystalGems.SwordOfDestinyItemId,
                EquippedPetId = "pet_pug",
                SocketedGems = new List<EquippedGemSocketEntry>
                {
                    new EquippedGemSocketEntry
                    {
                        Slot = EquipmentSlot.Weapon,
                        SocketIndex = DestinyCrystalGems.DestinySocketBase,
                        GemItemId = " crystal_01_materia ",
                        HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
                    },
                    new EquippedGemSocketEntry
                    {
                        Slot = EquipmentSlot.Weapon,
                        SocketIndex = DestinyCrystalGems.DestinySocketBase + 1,
                        GemItemId = " CRYSTAL_02_CHAMA_SOLAR ",
                        HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
                    },
                    new EquippedGemSocketEntry
                    {
                        Slot = EquipmentSlot.Weapon,
                        SocketIndex = 0,
                        GemItemId = " gem_rubi_t1 ",
                        HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
                    },
                    new EquippedGemSocketEntry
                    {
                        Slot = EquipmentSlot.Pet,
                        SocketIndex = 0,
                        GemItemId = " GEM_SAFIRA_T1 ",
                        HostItemId = "pet_pug"
                    }
                }
            };

            bool returnedOk = GemSocketRules.TryReturnAllGemsFromSlots(
                unit,
                inv,
                new[] { EquipmentSlot.Weapon, EquipmentSlot.Pet },
                out List<EquippedGemSocketEntry> returned);
            Assert.IsTrue(returnedOk, "TryReturnAllGemsFromSlots failed for padded Destiny Crystals & gems.");
            Assert.AreEqual(4, returned.Count);
            Assert.AreEqual(0, unit.SocketedGems.Count);
            Assert.AreEqual(1, inv.GetCount("crystal_01_materia"));
            Assert.AreEqual(1, inv.GetHistoricalCount("crystal_01_materia"));
            Assert.AreEqual(1, inv.GetCount("crystal_02_chama_solar"));
            Assert.AreEqual(1, inv.GetHistoricalCount("crystal_02_chama_solar"));
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t1"));
            Assert.AreEqual(1, inv.GetCount("gem_safira_t1"));

            GemSocketRules.RestoreReturnedGems(unit, inv, returned);
            Assert.AreEqual(4, unit.SocketedGems.Count);
            Assert.AreEqual(0, inv.GetCount("crystal_01_materia"));
            Assert.AreEqual(0, inv.GetHistoricalCount("crystal_01_materia"));
            Assert.AreEqual(0, inv.GetCount("crystal_02_chama_solar"));
            Assert.AreEqual(0, inv.GetHistoricalCount("crystal_02_chama_solar"));
            Assert.AreEqual(0, inv.GetCount("gem_rubi_t1"));
            Assert.AreEqual(0, inv.GetCount("gem_safira_t1"));

            // 3. Public GemSocketRules.CanFitItemsInInventory matches internal CanFitMultipleItems
            MethodInfo publicCanFit = typeof(GemSocketRules).GetMethod(
                "CanFitItemsInInventory",
                BindingFlags.Static | BindingFlags.Public);
            MethodInfo internalCanFit = typeof(GemSocketRules).GetMethod(
                "CanFitMultipleItems",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(publicCanFit, "GemSocketRules.CanFitItemsInInventory public method missing.");
            Assert.IsNotNull(internalCanFit, "GemSocketRules.CanFitMultipleItems internal method missing.");

            var unmigInv = new InventorySystem { MaxSlots = 1, MaxWeight = 1f };
            InjectUnmigratedPaddedPug(unmigInv);
            var tightWeightInv = new InventorySystem { MaxSlots = 5, MaxWeight = 0.10f };

            var parityCases = new (InventorySystem targetInv, IList<string> ids, bool expected, string label)[]
            {
                (unmigInv, null, true, "null batch"),
                (unmigInv, Array.Empty<string>(), true, "empty batch"),
                (unmigInv, new[] { " gem_rubi_t1 " }, true, "1 padded gem at MaxSlots=1 with unmigrated pet"),
                (unmigInv, new[] { " gem_rubi_t1 ", " crystal_01_materia " }, true, "1 gem + 1 historical crystal at MaxSlots=1"),
                (unmigInv, new[] { "gem_rubi_t1", "gem_safira_t1" }, false, "2 distinct gems exceed MaxSlots=1"),
                (tightWeightInv, new[] { "gem_rubi_t1" }, true, "1 gem (0.08kg) fits MaxWeight=0.10kg"),
                (tightWeightInv, new[] { "gem_rubi_t1", "gem_safira_t1" }, false, "2 gems (0.16kg) exceed MaxWeight=0.10kg"),
                (unmigInv, new[] { "gem_inexistente" }, false, "unknown item id"),
                (null, new[] { "gem_rubi_t1" }, false, "null inventory")
            };

            for (int i = 0; i < parityCases.Length; i++)
            {
                var c = parityCases[i];
                bool actualPublic = GemSocketRules.CanFitItemsInInventory(c.targetInv, c.ids);
                bool actualInternal = (bool)internalCanFit.Invoke(null, new object[] { c.targetInv, c.ids });
                Assert.AreEqual(c.expected, actualPublic, $"CanFitItemsInInventory mismatch on '{c.label}'.");
                Assert.AreEqual(actualInternal, actualPublic, $"CanFitItemsInInventory diverged from CanFitMultipleItems on '{c.label}'.");
            }
        }

        [Test]
        public void ItemHoverComparisonEngine_BuildComparison_CanonicalizesEquippedPetId()
        {
            var unit = new CombatUnitState
            {
                UnitId = "hero_hover_canon",
                Name = "HoverCanon",
                Level = 40,
                IsPlayerTeam = true,
                EquippedPetId = " PET_PUG "
            };

            var roverDef = ItemCatalog.Get("pet_roundrover");
            Assert.IsNotNull(roverDef);
            var report = ItemHoverComparisonEngine.BuildComparison(roverDef, unit, stackQuantity: 1);
            Assert.IsNotNull(report);
            Assert.AreEqual(EquipmentSlot.Pet, report.TargetSlot);
            Assert.IsTrue(report.HasEquippedItem);
            Assert.AreEqual("pet_pug", report.EquippedItemId,
                "ItemHoverComparisonEngine.BuildComparison must canonicalize non-canonical EquippedPetId.");
            var catalogEquipped = ItemCatalog.Get(report.EquippedItemId);
            Assert.IsNotNull(catalogEquipped, "ItemCatalog.Get(report.EquippedItemId) must resolve canonical ID.");
            Assert.AreEqual("pet_pug", catalogEquipped.Id);
            Assert.AreEqual(0f, report.TotalWeightKg, 0.0001f);
            Assert.AreEqual(0, report.SellPriceSovereigns);

            var pugDef = ItemCatalog.Get("pet_pug");
            Assert.IsNotNull(pugDef);
            var sameReport = ItemHoverComparisonEngine.BuildComparison(pugDef, unit, stackQuantity: 1);
            Assert.IsNotNull(sameReport);
            Assert.AreEqual("pet_pug", sameReport.EquippedItemId);
            Assert.IsTrue(sameReport.HasEquippedItem);
            Assert.IsTrue(sameReport.IsExactStatMatch);
            Assert.AreEqual(ItemComparisonType.Equal, sameReport.ComparisonType);
        }

        [Test]
        public void PresentationPetCompartment_SourceContractGuards()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string mainPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SplitCharacterModalPanel.cs");
            string petsTabPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SplitCharacterModalPanel.PetsTab.cs");
            string invTabsPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SplitCharacterModalPanel.InventoryTabs.cs");
            string missionsPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SplitCharacterModalPanel.MissionsTab.cs");
            string equipPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SplitCharacterModalPanel.Equipment.cs");
            string chestPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "TreasureChestLootModalPanel.cs");
            string farmUssPath = Path.Combine(assetsRoot, "Resources", "UI", "FarmInventoryTab.uss");
            string hudCtrlPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "GameHUDController.cs");
            string dockPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "HudSideItemsDock.cs");

            string mainSrc = File.ReadAllText(mainPath);
            string petsSrc = File.ReadAllText(petsTabPath);
            string invTabsSrc = File.ReadAllText(invTabsPath);
            string missionsSrc = File.ReadAllText(missionsPath);
            string equipSrc = File.ReadAllText(equipPath);
            Assert.IsTrue(File.Exists(chestPath), $"Missing {chestPath}");
            string chestSrc = File.ReadAllText(chestPath);
            string farmUssSrc = File.ReadAllText(farmUssPath);
            string hudCtrlSrc = File.ReadAllText(hudCtrlPath);
            string dockSrc = File.ReadAllText(dockPath);

            // SplitCharacterModalPanel.cs lifecycle 3D release, migration, tooltip localization & PreLocalizedText
            int releaseCount = Regex.Matches(mainSrc, @"Item3DInspectionStage\.ReleaseOwnerIfExists\s*\(\s*PetsTab3DOwnerKey\s*\)").Count;
            Assert.GreaterOrEqual(releaseCount, 5,
                "SplitCharacterModalPanel.cs must release PetsTab3DOwnerKey across Close, OnDisable, OnDestroy, SelectTab, and RefreshActiveTabContent.");
            StringAssert.Contains("MigratePetsFromBag()", mainSrc);
            StringAssert.Contains("InventorySystem.IsPetItem(", mainSrc);
            StringAssert.Contains("PreLocalizedText.Marker", mainSrc);
            StringAssert.Contains("PetsTabLocalization.GetInventoryBagTabSubtitle(", mainSrc);
            StringAssert.Contains("ResolveLocalizedPetDescription(", mainSrc);
            StringAssert.Contains("ResolveLocalizedPetPassiveLine(", mainSrc);
            StringAssert.Contains("ResolveLocalizedPetTooltipNote(", mainSrc);
            StringAssert.Contains("ShouldMarkEffectLinePreLocalized(", mainSrc);
            StringAssert.Contains("descLbl.userData = PreLocalizedText.Marker;", mainSrc);
            StringAssert.Contains("noteLbl.userData = PreLocalizedText.Marker;", mainSrc);

            // SplitCharacterModalPanel.PetsTab.cs compartment ribbon, PreLocalizedText, 3D release & atomic transfer guards
            StringAssert.DoesNotContain("BuildInventoryCompartmentAndFilterRibbon(", petsSrc);
            StringAssert.DoesNotContain("BuildPetsHeaderStrip(", petsSrc);
            StringAssert.Contains("PreLocalizedText.Marker", petsSrc);
            StringAssert.Contains("Item3DInspectionStage.ReleaseOwnerIfExists(PetsTab3DOwnerKey)", petsSrc);
            StringAssert.Contains("PetsTabLocalization.GetPassiveName", petsSrc);
            StringAssert.Contains("PetsTabLocalization.GetPassiveDescription", petsSrc);
            StringAssert.Contains("GemSocketRules.CanFitItemsInInventory(", petsSrc);
            StringAssert.Contains("GemSocketRules.TryReturnAllGemsFromSlots(", petsSrc);
            StringAssert.Contains("GemSocketRules.RestoreReturnedGems(", petsSrc);
            StringAssert.Contains("IsGemOrBagFullBlockedReason(", petsSrc);
            StringAssert.Contains("CollectSocketedPetGemIds(", petsSrc);
            StringAssert.Contains("PotionActivationAlertModal.ShowEquipmentActionBlocked(", petsSrc);

            // SplitCharacterModalPanel.InventoryTabs.cs & FarmInventoryTab.uss compact dropdown ribbon & Button PreLocalizedText guards
            StringAssert.Contains("btn_inv_dropdown_category", invTabsSrc);
            StringAssert.Contains("InventorySystem.IsPetItem", invTabsSrc);
            StringAssert.Contains("MigratePetsFromBag()", invTabsSrc);
            StringAssert.Contains(".pd-inv-comp-btn--pets-active", farmUssSrc);
            Assert.IsTrue(Regex.IsMatch(invTabsSrc, @"var\s+bagBtn\s*=\s*new\s+Button\b[\s\S]{0,600}bagBtn\.userData\s*=\s*PreLocalizedText\.Marker\s*;"),
                "InventoryTabs.cs must mark bagBtn with PreLocalizedText.Marker so its localized tooltip is preserved.");
            int farmGuardIdx = invTabsSrc.IndexOf("if (!isPetsMode && farmMenuAvailable)", StringComparison.Ordinal);
            int farmBtnIdx = invTabsSrc.IndexOf("btn_inv_compartment_farm", StringComparison.Ordinal);
            Assert.GreaterOrEqual(farmGuardIdx, 0,
                "InventoryTabs.cs must guard the farm compartment button with 'if (!isPetsMode && farmMenuAvailable)'.");
            Assert.Greater(farmBtnIdx, farmGuardIdx,
                "btn_inv_compartment_farm must only appear inside 'if (!isPetsMode && farmMenuAvailable)' (never in Pets tab or outside colonized Farm/Base mode).");
            Assert.AreEqual(1, Regex.Matches(invTabsSrc, @"\bbtn_inv_compartment_farm\b").Count,
                "btn_inv_compartment_farm must only be declared inside the single guarded farm block.");
            StringAssert.DoesNotContain("btn_inv_compartment_pets", invTabsSrc);
            StringAssert.DoesNotContain("btn_inv_compartment_historical", invTabsSrc);
            StringAssert.Contains("MissionsHistoricalSubTabIndex", missionsSrc);
            StringAssert.Contains("PreLocalizedText.Marker", missionsSrc);
            Assert.IsTrue(Regex.IsMatch(invTabsSrc, @"var\s+catBtn\s*=\s*new\s+Button\b[\s\S]{0,700}catBtn\.userData\s*=\s*PreLocalizedText\.Marker\s*;"),
                "InventoryTabs.cs must mark catBtn with PreLocalizedText.Marker so its localized tooltip is preserved.");
            Assert.IsTrue(Regex.IsMatch(invTabsSrc, @"var\s+cmpBtn\s*=\s*new\s+Button\b[\s\S]{0,700}cmpBtn\.userData\s*=\s*PreLocalizedText\.Marker\s*;"),
                "InventoryTabs.cs must mark cmpBtn with PreLocalizedText.Marker so its localized tooltip is preserved.");

            // SplitCharacterModalPanel.Equipment.cs shortcut to Pets tab & 7-language pet localization
            StringAssert.Contains("btn_equip_open_pets_tab", equipSrc);
            StringAssert.Contains("PetsTabLocalization.GetEquipmentSlotPetHint", equipSrc);
            StringAssert.Contains("MigratePetsFromBag()", equipSrc);
            StringAssert.Contains("PetsTabLocalization.ResolveLocalizedPetDisplayName(", equipSrc);
            StringAssert.Contains("FormatPetSlotDisplayTitle(", equipSrc);
            StringAssert.Contains("FormatPetEmptyWithCollectionCount(", equipSrc);
            StringAssert.Contains("BuildEquipSlotPetShortBonusText(", equipSrc);
            StringAssert.Contains("PreLocalizedText.Marker", equipSrc);
            StringAssert.Contains("ItemCatalog.Get(currentEquippedId.Trim().ToLowerInvariant())", equipSrc);

            // TreasureChestLootModalPanel.cs localized pet description/effect/name resolution
            StringAssert.Contains("HistoricalItemRules.IsPet(", chestSrc);
            StringAssert.Contains("ResolveItemDescriptionAndEffect(", chestSrc);
            StringAssert.Contains("ResolveLocalizedPetEffectLine(", chestSrc);
            StringAssert.Contains("PetsTabLocalization.ResolveLocalizedPetDisplayName(", chestSrc);
            StringAssert.Contains("PetsTabLocalization.GetPassiveName(", chestSrc);
            StringAssert.Contains("PetsTabLocalization.GetPassiveDescription(", chestSrc);
            StringAssert.Contains("MultiLanguageTextCatalog.Translate(", chestSrc);
            StringAssert.Contains("PreLocalizedText.Marker", chestSrc);

            // GameHUDController.cs & HudSideItemsDock.cs pet isolation + exclusive HUD section
            StringAssert.Contains("MigratePetsFromBag()", hudCtrlSrc);
            StringAssert.Contains("OpenExclusivePetsFromHud", hudCtrlSrc);
            StringAssert.Contains("RenderExclusivePetsDrawerSection", hudCtrlSrc);
            StringAssert.Contains("InventorySystem.IsPetItem", hudCtrlSrc);
            StringAssert.Contains("PreLocalizedText.Mark", hudCtrlSrc);
            StringAssert.Contains("InventorySystem.IsPetItem", dockSrc);
        }
    }
}
