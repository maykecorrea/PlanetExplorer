using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode tests for numeric hotkey activation (1..9) in the inventory item action popup
    /// and static guards verifying modal/input-blocker isolation across downstream listeners.
    /// Zero UnityEngine references so run_core_editmode.py compiles and runs every test directly.
    /// </summary>
    public sealed class ItemContextMenuHotkeyTests
    {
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
                            if (IsForbiddenIconCodePoint(cp))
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

        private static string StripLineComments(string source)
        {
            return Regex.Replace(source, @"//[^\r\n]*", string.Empty);
        }

        [Test]
        public void HotkeyRules_TryResolveActionIndex_ValidatesRangeAndMapsOneBasedToZeroBased()
        {
            Assert.AreEqual(9, ItemContextMenuHotkeyRules.MaxSupportedDigits);

            for (int key = 1; key <= 9; key++)
            {
                bool ok = ItemContextMenuHotkeyRules.TryResolveActionIndex(key, 9, out int index);
                Assert.IsTrue(ok, $"Expected key {key} to resolve when actionCount=9.");
                Assert.AreEqual(key - 1, index);
            }

            Assert.IsTrue(ItemContextMenuHotkeyRules.TryResolveActionIndex(1, 1, out int singleIdx));
            Assert.AreEqual(0, singleIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.TryResolveActionIndex(0, 5, out int zeroIdx));
            Assert.AreEqual(-1, zeroIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.TryResolveActionIndex(-1, 5, out int negIdx));
            Assert.AreEqual(-1, negIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.TryResolveActionIndex(10, 12, out int tenIdx));
            Assert.AreEqual(-1, tenIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.TryResolveActionIndex(4, 3, out int overCountIdx));
            Assert.AreEqual(-1, overCountIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.TryResolveActionIndex(6, 5, out int sixOfFiveIdx));
            Assert.AreEqual(-1, sixOfFiveIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.TryResolveActionIndex(1, 0, out int emptyIdx));
            Assert.AreEqual(-1, emptyIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.TryResolveActionIndex(0, 0, out int zeroEmptyIdx));
            Assert.AreEqual(-1, zeroEmptyIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.TryResolveActionIndex(1, -2, out int negCountIdx));
            Assert.AreEqual(-1, negCountIdx);
        }

        [Test]
        public void HotkeyRules_CanTriggerAction_BlocksDisabledAndOutOfRange()
        {
            for (int key = 1; key <= 3; key++)
            {
                bool ok = ItemContextMenuHotkeyRules.CanTriggerAction(key, 3, true, out int idx);
                Assert.IsTrue(ok, $"Expected enabled key {key} of 3 to trigger.");
                Assert.AreEqual(key - 1, idx);
            }

            Assert.IsFalse(ItemContextMenuHotkeyRules.CanTriggerAction(2, 3, false, out int disabledIdx));
            Assert.AreEqual(1, disabledIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.CanTriggerAction(1, 5, false, out _));

            Assert.IsFalse(ItemContextMenuHotkeyRules.CanTriggerAction(0, 3, true, out int zeroIdx));
            Assert.AreEqual(-1, zeroIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.CanTriggerAction(-1, 3, true, out int negIdx));
            Assert.AreEqual(-1, negIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.CanTriggerAction(4, 3, true, out int outIdx));
            Assert.AreEqual(-1, outIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.CanTriggerAction(10, 12, true, out int tenIdx));
            Assert.AreEqual(-1, tenIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.CanTriggerAction(1, 0, true, out int emptyIdx));
            Assert.AreEqual(-1, emptyIdx);

            Assert.IsFalse(ItemContextMenuHotkeyRules.CanTriggerAction(4, 3, false, out int outDisabledIdx));
            Assert.AreEqual(-1, outDisabledIdx);
        }

        [Test]
        public void HotkeyRules_TryParseButtonLabelPrefixNumber_ParsesNumberedLabelsSafely()
        {
            var validCases = new (string Label, int Expected)[]
            {
                ("1. Equipar", 1),
                ("2. Ver na Aba Equip.", 2),
                ("3. Descartar", 3),
                ("5. Descartar", 5),
                (" 4. Pilha", 4),
                ("\t9. Encaixar Gema", 9),
                ("2.", 2),
            };

            foreach (var tc in validCases)
            {
                bool ok = ItemContextMenuHotkeyRules.TryParseButtonLabelPrefixNumber(tc.Label, out int num);
                Assert.IsTrue(ok, $"Expected label '{tc.Label}' to parse.");
                Assert.AreEqual(tc.Expected, num, $"Unexpected parsed number for '{tc.Label}'.");
            }

            var invalidCases = new[]
            {
                "Equipar",
                "0. Bad",
                "10. TooBig",
                "1.NoSpace",
                "1 Equipar",
                ".",
                " 1",
                null,
                "",
                "   ",
            };

            foreach (string label in invalidCases)
            {
                bool ok = ItemContextMenuHotkeyRules.TryParseButtonLabelPrefixNumber(label, out int num);
                Assert.IsFalse(ok, $"Expected label '{label ?? "<null>"}' to be rejected.");
                Assert.AreEqual(0, num, $"Expected keyNumber=0 when rejecting '{label ?? "<null>"}'.");
            }
        }

        [Test]
        public void StaticGuards_SplitCharacterModalPanel_WiresItemContextMenuHotkeysAndModalBlock()
        {
            string src = ReadScript("Presentation", "UI", "SplitCharacterModalPanel.cs");

            // Owner constant, digit table (Digit1..Digit9), and safe key polling helper.
            StringAssert.Contains("ItemContextMenuModalOwnerId", src);
            StringAssert.Contains("ItemContextMenuDigitKeys", src);
            for (int d = 1; d <= 9; d++)
            {
                StringAssert.Contains($"Key.Digit{d}", src, $"Missing Key.Digit{d} in ItemContextMenuDigitKeys.");
            }
            StringAssert.Contains("GameInputBindings.KeyWasPressed", src);
            StringAssert.Contains("ItemContextMenuHotkeyRules.TryResolveActionIndex", src);
            StringAssert.Contains("public int ItemContextMenuHotkeyCount", src);
            StringAssert.Contains("public bool TryTriggerItemContextMenuHotkey(", src);

            // Hard modal registration on open and release on close.
            Assert.IsTrue(
                Regex.IsMatch(src, @"UIInputBlocker\.SetModalOpen\s*\(\s*ItemContextMenuModalOwnerId\s*,\s*true\s*\)"),
                "OpenItemContextMenuForPlacement must call UIInputBlocker.SetModalOpen(ItemContextMenuModalOwnerId, true).");
            Assert.IsTrue(
                Regex.IsMatch(src, @"UIInputBlocker\.SetModalOpen\s*\(\s*ItemContextMenuModalOwnerId\s*,\s*false\s*\)"),
                "CloseItemContextMenu must call UIInputBlocker.SetModalOpen(ItemContextMenuModalOwnerId, false).");
            StringAssert.Contains("UIInputBlocker.SwallowPointer()", src);

            // Update() early return with IsListening and IsTextInputFocused guards before Q/E tab hotkeys.
            string updateBody = ExtractSlice(src, "private void Update()", "private void OnDisable()");
            Assert.IsTrue(
                Regex.IsMatch(updateBody, @"if\s*\(\s*IsItemContextMenuOpen\s*\)\s*\{[\s\S]*?!.*IsListening[\s\S]*?!.*IsTextInputFocused\(\)[\s\S]*?HandleItemContextMenuHotkeyInput\s*\(\s*kb\s*\)[\s\S]*?return\s*;"),
                "Update() must early-return on IsItemContextMenuOpen with !IsListening and !IsTextInputFocused() before dispatching hotkeys.");
            int ctxGuardIdx = updateBody.IndexOf("if (IsItemContextMenuOpen)", StringComparison.Ordinal);
            int tabSwitchIdx = updateBody.IndexOf("SelectPreviousTab()", StringComparison.Ordinal);
            Assert.Greater(tabSwitchIdx, ctxGuardIdx, "IsItemContextMenuOpen early-return must run before Q/E tab switching.");

            // TryConsumeCancelForSubModal must swallow pointer/keys when closing item context menu via Esc/Cancel.
            string cancelBody = ExtractSlice(src, "public bool TryConsumeCancelForSubModal()", "public const int TotalCharacterModalTabs");
            Assert.IsTrue(
                Regex.IsMatch(cancelBody, @"if\s*\(\s*IsItemContextMenuOpen\s*\)\s*\{[\s\S]*?CloseItemContextMenu\s*\(\s*\)\s*;[\s\S]*?SwallowPointer\s*\(\s*\)"),
                "TryConsumeCancelForSubModal must call SwallowPointer() when closing IsItemContextMenuOpen.");

            // Disabled-button guard inside hotkey dispatch.
            string triggerBody = ExtractSlice(src, "public bool TryTriggerItemContextMenuHotkey(", "private void HandleItemContextMenuHotkeyInput(");
            StringAssert.Contains("enabledSelf", triggerBody, "TryTriggerItemContextMenuHotkey must check enabledSelf before invoking action.");
            StringAssert.Contains("UIInputBlocker.SwallowPointer()", triggerBody, "TryTriggerItemContextMenuHotkey must swallow keys/pointer on trigger.");

            // All three OpenItemContextMenuForPlacement branches register hotkeys without registering BuildHistoricalSeal.
            string popupBody = ExtractSlice(src, "public void OpenItemContextMenuForPlacement(", "public void CloseItemContextMenu()");
            string backpackBranch = ExtractSlice(popupBody, "if (isBackpackItem)", "else if (isEquippable)");
            string equippableBranch = ExtractSlice(popupBody, "else if (isEquippable)", "int actionNo = 1;");
            string otherBranch = ExtractSlice(popupBody, "int actionNo = 1;", "_itemContextMenu.Add(actionsList);");

            StringAssert.Contains("RegisterItemContextMenuHotkey(", backpackBranch, "Backpack branch must register hotkeys.");
            StringAssert.Contains("RegisterItemContextMenuHotkey(", equippableBranch, "Equippable branch must register hotkeys.");
            StringAssert.Contains("RegisterItemContextMenuHotkey(", otherBranch, "Non-equippable/consumable branch must register hotkeys.");
            Assert.IsFalse(
                Regex.IsMatch(popupBody, @"RegisterItemContextMenuHotkey\s*\([^;\n]*BuildHistoricalSeal"),
                "BuildHistoricalSeal must never be registered as a hotkey action.");

            // OnDisable and OnDestroy must close the context menu so the modal owner never leaks.
            string onDisableBody = ExtractSlice(src, "private void OnDisable()", "private void OnDestroy()");
            string onDestroyBody = ExtractSlice(src, "private void OnDestroy()", "private static bool IsAltModifierHeld()");
            StringAssert.Contains("CloseItemContextMenu();", onDisableBody, "OnDisable must close item context menu.");
            StringAssert.Contains("CloseItemContextMenu();", onDestroyBody, "OnDestroy must close item context menu.");

            // Preserve expected labels and ctx_btn_* element names.
            Assert.IsTrue(Regex.IsMatch(popupBody, @"\. Equipar"""), "Must preserve '. Equipar' action label.");
            Assert.IsTrue(Regex.IsMatch(popupBody, @"\. Ver na Aba Equip\."""), "Must preserve '. Ver na Aba Equip.' action label.");
            Assert.IsTrue(Regex.IsMatch(popupBody, @"\. Descartar"""), "Must preserve '. Descartar' action label.");

            string[] requiredButtonNames =
            {
                "ctx_btn_equip",
                "ctx_btn_equip_offhand",
                "ctx_btn_inspect_equip",
                "ctx_btn_use",
                "ctx_btn_quick_use",
                "ctx_btn_discard",
                "ctx_btn_discard_stack",
            };
            foreach (string btnName in requiredButtonNames)
            {
                StringAssert.Contains($"\"{btnName}\"", popupBody, $"Missing button name '{btnName}'.");
            }
            StringAssert.DoesNotContain("ctx_btn_levelup_weapon_dust", popupBody, "Weapon upgrade button must not exist in item context menu (Dwarf-only upgrade rule).");
            StringAssert.DoesNotContain("TryLevelUpWeaponWithCrystalDust(", popupBody, "Item context menu must not call TryLevelUpWeaponWithCrystalDust (Dwarf-only upgrade rule).");

            // No CreatePrimitive calls and zero forbidden Unicode icon glyphs.
            StringAssert.DoesNotContain("CreatePrimitive", StripLineComments(src), "SplitCharacterModalPanel.cs must not use CreatePrimitive.");
            var unicodeViolations = FindForbiddenUnicodeIconsInStringLiterals(src, "SplitCharacterModalPanel.cs");
            Assert.IsEmpty(unicodeViolations, "Forbidden Unicode icons found: " + string.Join(", ", unicodeViolations));
        }

        [Test]
        public void StaticGuards_DownstreamCombatAndTutorialListeners_RespectAreGameplayKeysBlocked()
        {
            // 1. GameBootstrapController.cs: FreeRoamArenaCombat, TacticalCombat/PvPArena, HandleCosmicCombatTacticalInput
            string bootstrap = ReadScript("Presentation", "GameBootstrapController.cs");
            string freeRoamSlice = ExtractSlice(
                bootstrap,
                "else if (Session.CurrentMode == GameModeState.FreeRoamArenaCombat)",
                "else if (Session.CurrentMode == GameModeState.TacticalCombat");
            StringAssert.Contains("UIInputBlocker.AreGameplayKeysBlocked", freeRoamSlice,
                "FreeRoamArenaCombat skill polling must check UIInputBlocker.AreGameplayKeysBlocked.");

            string tacticalSlice = ExtractSlice(
                bootstrap,
                "else if (Session.CurrentMode == GameModeState.TacticalCombat",
                "GameplayShortcutRouter.Poll(BuildShortcutHost());");
            StringAssert.Contains("UIInputBlocker.AreGameplayKeysBlocked", tacticalSlice,
                "TacticalCombat/PvPArena skill polling must check UIInputBlocker.AreGameplayKeysBlocked.");
            StringAssert.Contains("GameplayShortcutRouter.Poll(BuildShortcutHost());", bootstrap,
                "GameplayShortcutRouter.Poll must remain present so Esc still closes modals.");

            string cosmicSlice = ExtractSlice(
                bootstrap,
                "private void HandleCosmicCombatTacticalInput(",
                "kb.spaceKey.wasPressedThisFrame");
            StringAssert.Contains("UIInputBlocker.AreGameplayKeysBlocked", cosmicSlice,
                "HandleCosmicCombatTacticalInput must check UIInputBlocker.AreGameplayKeysBlocked.");
            StringAssert.Contains("GameInputBindings.IsListening", cosmicSlice,
                "HandleCosmicCombatTacticalInput must check GameInputBindings.IsListening.");
            StringAssert.Contains("GameInputBindings.IsTextInputFocused()", cosmicSlice,
                "HandleCosmicCombatTacticalInput must check GameInputBindings.IsTextInputFocused().");

            // 2. GameplayTutorialOverlay.cs: PollGameplayActions skill step guard
            string tutorial = ReadScript("Presentation", "UI", "GameplayTutorialOverlay.cs");
            string tutorialSkillSlice = ExtractSlice(
                tutorial,
                "Notify(GameplayTutorialAction.Attack);",
                "Notify(GameplayTutorialAction.Skill);");
            StringAssert.Contains("UIInputBlocker.AreGameplayKeysBlocked", tutorialSkillSlice,
                "GameplayTutorialOverlay.PollGameplayActions must guard SkillHotbarInput with UIInputBlocker.AreGameplayKeysBlocked.");

            // 3. VaelMoraSceneRuntimeController.Guardians.cs: TickTribunal OptionKeys & AnyHostileInput
            string guardians = ReadScript("Presentation", "VaelMora", "VaelMoraSceneRuntimeController.Guardians.cs");
            string tribunalSlice = ExtractSlice(guardians, "private void TickTribunal(", "case TribunalPhase.Aprovado:");
            string perguntaSlice = ExtractSlice(tribunalSlice, "case TribunalPhase.Pergunta:", "case TribunalPhase.FalsoBote:");
            string falsoBoteSlice = ExtractSlice(tribunalSlice, "case TribunalPhase.FalsoBote:", "break;");
            StringAssert.Contains("UIInputBlocker.AreGameplayKeysBlocked", perguntaSlice,
                "TickTribunal Pergunta OptionKeys must check UIInputBlocker.AreGameplayKeysBlocked.");
            StringAssert.Contains("UIInputBlocker.AreGameplayKeysBlocked", falsoBoteSlice,
                "TickTribunal FalsoBote AnyHostileInput must check UIInputBlocker.AreGameplayKeysBlocked.");
        }
    }
}
