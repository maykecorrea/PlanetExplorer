using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode tests for Inventory Multi-Select Checkbox Mode
    /// (classification, exact placement batch delete with protection guard,
    /// multi-stack batch use with immediate stop-on-block, prune & summary,
    /// 7-language localization zero-emoji guard, and static UI wiring guards).
    /// Zero UnityEngine / PlanetDiscover.Backend references so run_core_editmode.py runs every test.
    /// </summary>
    public sealed class InventoryMultiSelectCheckboxTests
    {
        private static readonly GameLanguage[] AllSevenLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ReadScript(params string[] relativeParts)
        {
            string[] allParts = new string[relativeParts.Length + 2];
            allParts[0] = ResolveGameAssetsRoot();
            allParts[1] = "Scripts";
            Array.Copy(relativeParts, 0, allParts, 2, relativeParts.Length);
            string fullPath = Path.Combine(allParts);
            Assert.IsTrue(File.Exists(fullPath), $"Required script not found: {fullPath}");
            return File.ReadAllText(fullPath);
        }

        private static string ExtractSlice(string source, string startMarker, string endMarker)
        {
            int start = source.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, $"Start marker not found: {startMarker}");
            int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
            Assert.Greater(end, start, $"End marker '{endMarker}' not found after '{startMarker}'.");
            return source.Substring(start, end - start);
        }

        private static string StripLineComments(string source)
        {
            string[] lines = source.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                {
                    lines[i] = string.Empty;
                    continue;
                }
                int idx = line.IndexOf("//", StringComparison.Ordinal);
                if (idx >= 0)
                    lines[i] = line.Substring(0, idx);
            }
            return string.Join("\n", lines);
        }

        private static bool IsForbiddenUnicodeCodePoint(int cp)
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
            // Arabic Presentation Forms A & B break shaping/glyph lookup in Unity SDF fonts.
            if ((cp >= 0xFB50 && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF))
                return true;
            return false;
        }

        private static List<string> FindForbiddenUnicodeInText(string text, string label)
        {
            var violations = new List<string>();
            if (string.IsNullOrEmpty(text)) return violations;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                if (IsForbiddenUnicodeCodePoint(cp))
                {
                    violations.Add($"{label}: U+{cp:X4}");
                    break;
                }
            }
            return violations;
        }

        private static List<string> FindForbiddenUnicodeIconsInStringLiterals(string source, string fileLabel)
        {
            var violations = new List<string>();
            string[] lines = source.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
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
                            if (IsForbiddenUnicodeCodePoint(cp))
                            {
                                violations.Add($"{fileLabel}:{lineIdx + 1} U+{cp:X4}");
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

        private static void AddPlacedStack(
            InventorySystem inv,
            string placementId,
            string itemId,
            int quantity,
            int gridX,
            int gridY,
            ItemQuality quality = ItemQuality.Normal)
        {
            var def = ItemCatalog.Get(itemId);
            Assert.IsNotNull(def, $"Catalog item missing: {itemId}");
            inv.Stacks.Add(new ItemStack
            {
                ItemId = itemId,
                Quality = quality,
                Quantity = quantity
            });
            inv.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = placementId,
                ItemId = itemId,
                Quality = quality,
                Quantity = quantity,
                GridX = gridX,
                GridY = gridY,
                Width = Math.Max(1, def.GridWidth),
                Height = Math.Max(1, def.GridHeight)
            });
        }

        [Test]
        public void InventoryMultiSelectRules_Classification_UsableAndDeletable()
        {
            Assert.IsFalse(InventoryMultiSelectRules.IsBatchUsableItem(null));
            Assert.IsFalse(InventoryMultiSelectRules.IsBatchDeletableItem(null));

            // Potions, food, and drinks are batch-usable.
            string[] usableIds =
            {
                "pot_heal",
                "pot_vital_regen",
                "pot_fury_t1",
                "food_reactor_biscuit",
                "food_atk_steak",
                "drink_purified_water",
                "drink_cosmic_espresso"
            };
            foreach (string id in usableIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Expected catalog item '{id}'.");
                Assert.IsTrue(InventoryMultiSelectRules.IsBatchUsableItem(def),
                    $"Expected '{id}' to be batch-usable.");
            }

            // Reset potion, equipment, and materials are NOT batch-usable.
            string[] nonUsableIds = { "pot_oblivion", "eq_sword_iron", "eq_exoarmor", "ore_iron", "ore_crystal" };
            foreach (string id in nonUsableIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Expected catalog item '{id}'.");
                Assert.IsFalse(InventoryMultiSelectRules.IsBatchUsableItem(def),
                    $"Expected '{id}' NOT to be batch-usable.");
            }

            // Historical, story-bound, and pet items are NOT batch-deletable.
            string[] protectedIds =
            {
                "relic_dimensional_ring",
                "frag_01_materia",
                "relic_mapa_eclipse",
                "relic_sextante_vivo",
                "pet_pug",
                "pet_partoralemao"
            };
            foreach (string id in protectedIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Expected catalog item '{id}'.");
                Assert.IsFalse(InventoryMultiSelectRules.IsBatchDeletableItem(def),
                    $"Expected protected item '{id}' NOT to be batch-deletable.");
            }

            // Synthetic story-bound item (even outside HistoricalIds) must also be blocked.
            var storyBoundDef = new ItemDefinition
            {
                Id = "synthetic_story_token",
                Name = "Synthetic Story Token",
                Category = ItemCategory.Ore,
                IsStoryBound = true
            };
            Assert.IsFalse(InventoryMultiSelectRules.IsBatchDeletableItem(storyBoundDef));

            // Normal equipment, potion, food, drink, and material are batch-deletable.
            string[] deletableIds = { "eq_sword_iron", "pot_heal", "food_reactor_biscuit", "drink_purified_water", "ore_iron" };
            foreach (string id in deletableIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Expected catalog item '{id}'.");
                Assert.IsTrue(InventoryMultiSelectRules.IsBatchDeletableItem(def),
                    $"Expected normal item '{id}' to be batch-deletable.");
            }
        }

        [Test]
        public void InventoryMultiSelectRules_ExecuteBatchDelete_TargetsExactPlacementsAndSkipsProtected()
        {
            var inv = new InventorySystem(maxWeight: 500f);
            AddPlacedStack(inv, "plc_heal_selected", "pot_heal", 2, 0, 0);
            AddPlacedStack(inv, "plc_heal_unselected", "pot_heal", 3, 1, 0);
            AddPlacedStack(inv, "plc_protected_ring", "relic_dimensional_ring", 1, 2, 0);
            inv.EnsureGridSynchronized();

            var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "plc_heal_selected",
                "plc_protected_ring"
            };

            BatchDeleteResult result = InventoryMultiSelectRules.ExecuteBatchDelete(selected, inv);

            Assert.AreEqual(1, result.RemovedStacks);
            Assert.AreEqual(2, result.RemovedUnits);
            Assert.AreEqual(1, result.SkippedProtected);
            Assert.IsNotNull(result.RemovedItems);
            Assert.AreEqual(1, result.RemovedItems.Count);
            Assert.AreEqual("pot_heal", result.RemovedItems[0].ItemId);
            Assert.AreEqual(2, result.RemovedItems[0].Quantity);

            Assert.AreEqual(inv.Stacks.Count, inv.GridPlacements.Count,
                "Stacks and GridPlacements must remain 1:1 synchronized.");
            Assert.AreEqual(2, inv.GridPlacements.Count);

            Assert.IsNull(inv.GridPlacements.Find(p => p.PlacementId == "plc_heal_selected"),
                "Selected non-protected stack must be removed.");
            var survivingDuplicate = inv.GridPlacements.Find(p => p.PlacementId == "plc_heal_unselected");
            Assert.IsNotNull(survivingDuplicate, "Unselected duplicate stack must remain intact.");
            Assert.AreEqual(3, survivingDuplicate.Quantity);

            var survivingProtected = inv.GridPlacements.Find(p => p.PlacementId == "plc_protected_ring");
            Assert.IsNotNull(survivingProtected, "Protected item must never be deleted.");
            Assert.AreEqual(1, survivingProtected.Quantity);

            Assert.IsFalse(selected.Contains("plc_heal_selected"), "Deleted ID should be pruned from selection.");
            Assert.IsTrue(selected.Contains("plc_protected_ring"), "Skipped protected ID stays in live placements.");
        }

        [Test]
        public void InventoryMultiSelectRules_ExecuteBatchUse_UsesMultiStackAndStopsOnBlock()
        {
            var inv = new InventorySystem(maxWeight: 500f);
            AddPlacedStack(inv, "plc_pot_3", "pot_heal", 3, 0, 0);
            AddPlacedStack(inv, "plc_food_2", "food_reactor_biscuit", 2, 1, 0);
            inv.EnsureGridSynchronized();

            var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "plc_pot_3",
                "plc_food_2"
            };

            var callsByItem = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            BatchUseResult result = InventoryMultiSelectRules.ExecuteBatchUse(selected, inv, itemId =>
            {
                int count = callsByItem.TryGetValue(itemId, out int prev) ? prev + 1 : 1;
                callsByItem[itemId] = count;

                if (string.Equals(itemId, "pot_heal", StringComparison.OrdinalIgnoreCase))
                    return count <= 2 ? (true, "ok") : (false, "already buffed");

                if (string.Equals(itemId, "food_reactor_biscuit", StringComparison.OrdinalIgnoreCase))
                    return count <= 1 ? (true, "ok") : (false, "already buffed");

                return (false, "unexpected");
            });

            Assert.AreEqual(3, result.TotalUsed);
            Assert.AreEqual(2, result.TotalSkipped);
            Assert.AreEqual(2, result.StacksAttempted);
            Assert.AreEqual(2, result.PotionsUsed);
            Assert.AreEqual("already buffed", result.LastBlockReason);
            Assert.AreEqual(3, callsByItem["pot_heal"], "Must stop immediately on the blocking attempt.");
            Assert.AreEqual(2, callsByItem["food_reactor_biscuit"], "Must stop immediately on the blocking attempt.");

            // Sub-case verifying zero wasted calls for remaining units after an early block (qty 5, blocks on call 1).
            var invEarly = new InventorySystem(maxWeight: 500f);
            AddPlacedStack(invEarly, "plc_regen_5", "pot_vital_regen", 5, 0, 0);
            invEarly.EnsureGridSynchronized();
            int earlyCalls = 0;
            var earlySel = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "plc_regen_5" };
            BatchUseResult earlyResult = InventoryMultiSelectRules.ExecuteBatchUse(earlySel, invEarly, _ =>
            {
                earlyCalls++;
                return (false, "already buffed");
            });

            Assert.AreEqual(1, earlyCalls, "Must not keep invoking tryUseOne after a stack blocks.");
            Assert.AreEqual(0, earlyResult.TotalUsed);
            Assert.AreEqual(5, earlyResult.TotalSkipped);
            Assert.AreEqual(0, earlyResult.PotionsUsed);
            Assert.AreEqual("already buffed", earlyResult.LastBlockReason);
        }

        [Test]
        public void InventoryMultiSelectRules_PruneAndSummarize_AccurateCounts()
        {
            var inv = new InventorySystem(maxWeight: 500f);
            AddPlacedStack(inv, "plc_pot", "pot_heal", 4, 0, 0);               // usable + deletable
            AddPlacedStack(inv, "plc_drink", "drink_purified_water", 2, 1, 0); // usable + deletable
            AddPlacedStack(inv, "plc_sword", "eq_sword_iron", 1, 2, 0);        // deletable only
            AddPlacedStack(inv, "plc_pet", "relic_dimensional_ring", 1, 3, 0); // protected historical item (1x1: occupies x=3, y=0)
            AddPlacedStack(inv, "plc_ore_unselected", "ore_iron", 5, 6, 0);     // not selected (clear of protected slot)
            inv.EnsureGridSynchronized();
            Assert.IsNotNull(inv.GridPlacements.Find(p => p.PlacementId == "plc_pet"),
                "Test setup must not overlap placements before PruneMissingPlacements.");

            var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "PLC_POT", // verify case-insensitive matching
                "plc_drink",
                "plc_sword",
                "plc_pet",
                "plc_missing_gone",
                "",
                null
            };

            InventoryMultiSelectRules.PruneMissingPlacements(selected, inv);

            Assert.AreEqual(4, selected.Count);
            Assert.IsFalse(selected.Contains("plc_missing_gone"));
            Assert.IsFalse(selected.Contains(""));
            Assert.IsFalse(selected.Contains(null));

            InventoryBatchSummary summary = InventoryMultiSelectRules.SummarizeSelection(selected, inv);
            Assert.AreEqual(4, summary.SelectedSlots);
            Assert.AreEqual(3, summary.DeletableSlots);
            Assert.AreEqual(7, summary.DeletableUnits); // 4 + 2 + 1
            Assert.AreEqual(1, summary.ProtectedSlots);
            Assert.AreEqual(2, summary.UsableSlots);
            Assert.AreEqual(6, summary.UsableUnits);    // 4 + 2

            // Pruning against an empty or null inventory clears the selection cleanly.
            InventoryMultiSelectRules.PruneMissingPlacements(selected, null);
            Assert.AreEqual(0, selected.Count);
        }

        [Test]
        public void InventorySortFilterLocalization_MultiSelectLabels_All7LanguagesZeroEmoji()
        {
            var violations = new List<string>();

            foreach (GameLanguage lang in AllSevenLanguages)
            {
                var samples = new (string name, string value)[]
                {
                    ("GetMultiSelectToggleLabel(false)", InventorySortFilterLocalization.GetMultiSelectToggleLabel(false, lang)),
                    ("GetMultiSelectToggleLabel(true)", InventorySortFilterLocalization.GetMultiSelectToggleLabel(true, lang)),
                    ("GetMultiSelectTooltip", InventorySortFilterLocalization.GetMultiSelectTooltip(lang)),
                    ("GetSelectAllVisibleLabel", InventorySortFilterLocalization.GetSelectAllVisibleLabel(lang)),
                    ("GetClearSelectionLabel", InventorySortFilterLocalization.GetClearSelectionLabel(lang)),
                    ("GetBatchSelectedCountText(3,0)", InventorySortFilterLocalization.GetBatchSelectedCountText(3, 0, lang)),
                    ("GetBatchSelectedCountText(3,2)", InventorySortFilterLocalization.GetBatchSelectedCountText(3, 2, lang)),
                    ("GetBatchUseLabel(4)", InventorySortFilterLocalization.GetBatchUseLabel(4, lang)),
                    ("GetBatchDeleteLabel(5)", InventorySortFilterLocalization.GetBatchDeleteLabel(5, lang)),
                    ("GetBatchDeleteConfirmLabel(5)", InventorySortFilterLocalization.GetBatchDeleteConfirmLabel(5, lang)),
                    ("GetBatchUseResultToast(0,0)", InventorySortFilterLocalization.GetBatchUseResultToast(0, 0, lang)),
                    ("GetBatchUseResultToast(0,2)", InventorySortFilterLocalization.GetBatchUseResultToast(0, 2, lang)),
                    ("GetBatchUseResultToast(2,0)", InventorySortFilterLocalization.GetBatchUseResultToast(2, 0, lang)),
                    ("GetBatchUseResultToast(2,1)", InventorySortFilterLocalization.GetBatchUseResultToast(2, 1, lang)),
                    ("GetBatchDeleteResultToast(0,0,0)", InventorySortFilterLocalization.GetBatchDeleteResultToast(0, 0, 0, lang)),
                    ("GetBatchDeleteResultToast(0,0,2)", InventorySortFilterLocalization.GetBatchDeleteResultToast(0, 0, 2, lang)),
                    ("GetBatchDeleteResultToast(2,5,0)", InventorySortFilterLocalization.GetBatchDeleteResultToast(2, 5, 0, lang)),
                    ("GetBatchDeleteResultToast(2,5,1)", InventorySortFilterLocalization.GetBatchDeleteResultToast(2, 5, 1, lang))
                };

                foreach (var sample in samples)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sample.value),
                        $"{sample.name} returned empty/whitespace for {lang}.");
                    violations.AddRange(FindForbiddenUnicodeInText(sample.value, $"{sample.name}[{lang}]"));
                }
            }

            Assert.IsEmpty(violations,
                "Forbidden Unicode/emoji/Arabic-presentation glyphs found in localization labels:\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void StaticGuards_SplitCharacterModalPanel_WiresCheckboxModeAndPreservesContextMenu()
        {
            string panelSrc = ReadScript("Presentation", "UI", "SplitCharacterModalPanel.cs");
            string toolbarSrc = ReadScript("Presentation", "UI", "SplitCharacterModalPanel.PartyRosterAndAutoLevel.cs");

            string[] requiredPanelTokens =
            {
                "_inventoryMultiSelectMode",
                "inventory_batch_action_bar",
                "btn_inventory_batch_select_all",
                "btn_inventory_batch_clear",
                "btn_inventory_batch_use",
                "btn_inventory_batch_delete",
                "inv_checkbox_",
                "icon_aurea_check",
                "ToggleBatchPlacementSelection",
                "ExecuteBatchUseSelected",
                "ExecuteBatchDeleteSelected",
                "PruneMissingPlacements",
                // Existing context menu preserved
                "OpenItemContextMenuForPlacement",
                "ctx_btn_equip",
                "ctx_btn_use",
                "ctx_btn_discard"
            };
            foreach (string token in requiredPanelTokens)
            {
                StringAssert.Contains(token, panelSrc, $"SplitCharacterModalPanel.cs missing required token '{token}'.");
            }

            // ESC / Cancel exits multi-select mode cleanly.
            string cancelBody = ExtractSlice(panelSrc, "public bool TryConsumeCancelForSubModal()", "public const int TotalCharacterModalTabs");
            StringAssert.Contains("ExitInventoryMultiSelectMode", cancelBody,
                "TryConsumeCancelForSubModal must call ExitInventoryMultiSelectMode.");

            // Cleanup in Close(), OnDisable(), and OnDestroy(), while preserving CloseItemContextMenu().
            string closeBody = ExtractSlice(panelSrc, "public void Close()", "public void Toggle(");
            string onDisableBody = ExtractSlice(panelSrc, "private void OnDisable()", "private void OnDestroy()");
            string onDestroyBody = ExtractSlice(panelSrc, "private void OnDestroy()", "private static bool IsAltModifierHeld()");

            foreach (var pair in new[] { ("Close", closeBody), ("OnDisable", onDisableBody), ("OnDestroy", onDestroyBody) })
            {
                StringAssert.Contains("_inventoryMultiSelectMode = false;", pair.Item2,
                    $"{pair.Item1} must reset _inventoryMultiSelectMode.");
                StringAssert.Contains("_selectedBatchPlacementIds.Clear();", pair.Item2,
                    $"{pair.Item1} must clear _selectedBatchPlacementIds.");
                StringAssert.Contains("_batchDeleteConfirmArmed = false;", pair.Item2,
                    $"{pair.Item1} must reset _batchDeleteConfirmArmed.");
                StringAssert.Contains("CloseItemContextMenu();", pair.Item2,
                    $"{pair.Item1} must preserve CloseItemContextMenu() cleanup.");
            }

            // Toolbar partial wiring.
            StringAssert.Contains("btn_inventory_multi_select", toolbarSrc,
                "SplitCharacterModalPanel.PartyRosterAndAutoLevel.cs must define btn_inventory_multi_select.");
            StringAssert.Contains("ToggleInventoryMultiSelectMode", toolbarSrc,
                "SplitCharacterModalPanel.PartyRosterAndAutoLevel.cs must wire ToggleInventoryMultiSelectMode.");

            // Zero CreatePrimitive and zero forbidden Unicode icon glyphs.
            StringAssert.DoesNotContain("CreatePrimitive", StripLineComments(panelSrc),
                "SplitCharacterModalPanel.cs must not call CreatePrimitive.");
            var unicodeViolations = FindForbiddenUnicodeIconsInStringLiterals(panelSrc, "SplitCharacterModalPanel.cs");
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInStringLiterals(toolbarSrc, "SplitCharacterModalPanel.PartyRosterAndAutoLevel.cs"));
            Assert.IsEmpty(unicodeViolations,
                "Forbidden Unicode icon glyphs found:\n" + string.Join("\n", unicodeViolations));
        }

        [Test]
        public void InventoryMultiSelectRules_ExecuteBatchUse_DrainsStrongestFirstWithinSameBuffCategory()
        {
            // (1) Fury potions: pot_fury_t1 placed before pot_fury_t2 -> t2 must drain first.
            var invFury = new InventorySystem(maxWeight: 500f);
            AddPlacedStack(invFury, "plc_fury_t1", "pot_fury_t1", 1, 0, 0);
            AddPlacedStack(invFury, "plc_fury_t2", "pot_fury_t2", 1, 1, 0);
            invFury.EnsureGridSynchronized();

            var furySel = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "plc_fury_t1", "plc_fury_t2" };
            var furyOrder = new List<(string itemId, string placementId)>();
            InventoryMultiSelectRules.ExecuteBatchUse(furySel, invFury, (itemId, placementId) =>
            {
                furyOrder.Add((itemId, placementId));
                return (true, "ok");
            });
            Assert.AreEqual(2, furyOrder.Count);
            Assert.AreEqual(("pot_fury_t2", "plc_fury_t2"), furyOrder[0], "Stronger tier pot_fury_t2 must be attempted before pot_fury_t1.");
            Assert.AreEqual(("pot_fury_t1", "plc_fury_t1"), furyOrder[1]);

            // Real DrinkBuffPotion run: t2 is consumed and applied, t1 is blocked and preserved.
            var heroFury = new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "hero_fury",
                Name = "Kael",
                IsPlayerTeam = true,
                BaseMaxHp = 200,
                CurrentHp = 200
            };
            furySel = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "plc_fury_t1", "plc_fury_t2" };
            BatchUseResult furyReal = InventoryMultiSelectRules.ExecuteBatchUse(furySel, invFury, (itemId, placementId) =>
            {
                bool ok = PotionBuffSystem.DrinkBuffPotion(
                    heroFury, itemId, backpack: null, fallbackInv: invFury, out string reason,
                    preferMainInventoryOverBackpack: true, preferredPlacementId: placementId);
                return (ok, reason);
            });
            Assert.AreEqual(1, furyReal.TotalUsed);
            Assert.AreEqual(1, furyReal.TotalSkipped);
            Assert.IsNull(invFury.GridPlacements.Find(p => p.PlacementId == "plc_fury_t2"), "pot_fury_t2 stack must be drained first.");
            Assert.AreEqual(1, invFury.GridPlacements.Find(p => p.PlacementId == "plc_fury_t1")?.Quantity, "pot_fury_t1 stack must remain untouched.");
            Assert.IsTrue(heroFury.ActivePotionBuffs != null && heroFury.ActivePotionBuffs.Exists(b => b.PotionId == "pot_fury_t2"));

            // (2) Healing potions: pot_heal (T1) placed before pot_heal_t4 (T4) -> t4 must drain first.
            var invHeal = new InventorySystem(maxWeight: 500f);
            AddPlacedStack(invHeal, "plc_heal_t1", "pot_heal", 1, 0, 0);
            AddPlacedStack(invHeal, "plc_heal_t4", "pot_heal_t4", 1, 1, 0);
            invHeal.EnsureGridSynchronized();

            var healSel = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "plc_heal_t1", "plc_heal_t4" };
            var healOrder = new List<(string itemId, string placementId)>();
            InventoryMultiSelectRules.ExecuteBatchUse(healSel, invHeal, (itemId, placementId) =>
            {
                healOrder.Add((itemId, placementId));
                return (true, "ok");
            });
            Assert.AreEqual(2, healOrder.Count);
            Assert.AreEqual(("pot_heal_t4", "plc_heal_t4"), healOrder[0], "Stronger tier pot_heal_t4 must be attempted before pot_heal.");
            Assert.AreEqual(("pot_heal", "plc_heal_t1"), healOrder[1]);

            // Real UseMedicalItem run: t4 is consumed and applied, t1 is blocked and preserved.
            var heroHeal = new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "hero_heal",
                Name = "Kael",
                IsPlayerTeam = true,
                BaseMaxHp = 200,
                CurrentHp = 20
            };
            healSel = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "plc_heal_t1", "plc_heal_t4" };
            BatchUseResult healReal = InventoryMultiSelectRules.ExecuteBatchUse(healSel, invHeal, (itemId, placementId) =>
            {
                bool ok = ConsumableAndFoodRules.UseMedicalItem(
                    itemId, heroHeal, backpack: null, fallbackInv: invHeal, requireBackpackOnly: false, out string reason,
                    preferMainInventoryOverBackpack: true, preferredPlacementId: placementId);
                return (ok, reason);
            });
            Assert.AreEqual(1, healReal.TotalUsed);
            Assert.AreEqual(1, healReal.TotalSkipped);
            Assert.IsNull(invHeal.GridPlacements.Find(p => p.PlacementId == "plc_heal_t4"), "pot_heal_t4 stack must be drained first.");
            Assert.AreEqual(1, invHeal.GridPlacements.Find(p => p.PlacementId == "plc_heal_t1")?.Quantity, "pot_heal stack must remain untouched.");
            Assert.IsTrue(heroHeal.ActivePotionBuffs != null && heroHeal.ActivePotionBuffs.Exists(b => b.PotionId == "pot_heal_t4"));
        }

        [Test]
        public void DrinkBuffPotion_WithPreferredPlacementId_ConsumesCheckedBagStackAndLeavesBackpackUntouched()
        {
            var inv = new InventorySystem(maxWeight: 500f);
            AddPlacedStack(inv, "plc_fury_unchecked", "pot_fury_t1", 2, 0, 0);
            AddPlacedStack(inv, "plc_fury_checked", "pot_fury_t1", 2, 1, 0);
            inv.EnsureGridSynchronized();

            var backpack = new MedicalBackpackState();
            backpack.StoredItems.Add(new ItemStack { ItemId = "pot_fury_t1", Quantity = 2 });

            var unit = new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "hero_exact_buff",
                Name = "Kael",
                IsPlayerTeam = true,
                BaseMaxHp = 200,
                CurrentHp = 200
            };

            bool ok = PotionBuffSystem.DrinkBuffPotion(
                unit,
                "pot_fury_t1",
                backpack,
                inv,
                out string reason,
                preferMainInventoryOverBackpack: true,
                preferredPlacementId: "plc_fury_checked");

            Assert.IsTrue(ok, reason);
            Assert.AreEqual(1, inv.GridPlacements.Find(p => p.PlacementId == "plc_fury_checked")?.Quantity,
                "Checked bag stack must be decremented.");
            Assert.AreEqual(2, inv.GridPlacements.Find(p => p.PlacementId == "plc_fury_unchecked")?.Quantity,
                "Unchecked duplicate bag stack must remain untouched.");
            Assert.AreEqual(2, backpack.GetItemCount("pot_fury_t1"),
                "MedicalBackpack must remain untouched when consuming a checked bag PlacementId.");

            // Non-existent PlacementId must fail without falling through to unchecked stack or MedicalBackpack.
            var unitMissing = new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "hero_missing_buff",
                Name = "Kael",
                IsPlayerTeam = true,
                BaseMaxHp = 200,
                CurrentHp = 200
            };
            bool missingOk = PotionBuffSystem.DrinkBuffPotion(
                unitMissing,
                "pot_fury_t1",
                backpack,
                inv,
                out _,
                preferMainInventoryOverBackpack: true,
                preferredPlacementId: "plc_does_not_exist");

            Assert.IsFalse(missingOk);
            Assert.AreEqual(1, inv.GridPlacements.Find(p => p.PlacementId == "plc_fury_checked")?.Quantity);
            Assert.AreEqual(2, inv.GridPlacements.Find(p => p.PlacementId == "plc_fury_unchecked")?.Quantity);
            Assert.AreEqual(2, backpack.GetItemCount("pot_fury_t1"));
        }

        [Test]
        public void UseMedicalItem_WithPreferredPlacementId_ConsumesCheckedBagStackAndLeavesBackpackUntouched()
        {
            var inv = new InventorySystem(maxWeight: 500f);
            AddPlacedStack(inv, "plc_heal_unchecked", "pot_heal", 2, 0, 0);
            AddPlacedStack(inv, "plc_heal_checked", "pot_heal", 2, 1, 0);
            inv.EnsureGridSynchronized();

            var backpack = new MedicalBackpackState();
            backpack.StoredItems.Add(new ItemStack { ItemId = "pot_heal", Quantity = 2 });

            var unit = new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "hero_exact_heal",
                Name = "Kael",
                IsPlayerTeam = true,
                BaseMaxHp = 200,
                CurrentHp = 20
            };

            bool ok = ConsumableAndFoodRules.UseMedicalItem(
                "pot_heal",
                unit,
                backpack,
                inv,
                requireBackpackOnly: false,
                out string reason,
                preferMainInventoryOverBackpack: true,
                preferredPlacementId: "plc_heal_checked");

            Assert.IsTrue(ok, reason);
            Assert.AreEqual(1, inv.GridPlacements.Find(p => p.PlacementId == "plc_heal_checked")?.Quantity,
                "Checked bag stack must be decremented.");
            Assert.AreEqual(2, inv.GridPlacements.Find(p => p.PlacementId == "plc_heal_unchecked")?.Quantity,
                "Unchecked duplicate bag stack must remain untouched.");
            Assert.AreEqual(2, backpack.GetItemCount("pot_heal"),
                "MedicalBackpack must remain untouched when consuming a checked bag PlacementId.");

            // Non-existent PlacementId must fail without falling through to unchecked stack or MedicalBackpack.
            var unitMissing = new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "hero_missing_heal",
                Name = "Kael",
                IsPlayerTeam = true,
                BaseMaxHp = 200,
                CurrentHp = 20
            };
            bool missingOk = ConsumableAndFoodRules.UseMedicalItem(
                "pot_heal",
                unitMissing,
                backpack,
                inv,
                requireBackpackOnly: false,
                out _,
                preferMainInventoryOverBackpack: true,
                preferredPlacementId: "plc_does_not_exist");

            Assert.IsFalse(missingOk);
            Assert.AreEqual(1, inv.GridPlacements.Find(p => p.PlacementId == "plc_heal_checked")?.Quantity);
            Assert.AreEqual(2, inv.GridPlacements.Find(p => p.PlacementId == "plc_heal_unchecked")?.Quantity);
            Assert.AreEqual(2, backpack.GetItemCount("pot_heal"));
        }
    }
}
