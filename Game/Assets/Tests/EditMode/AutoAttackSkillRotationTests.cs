using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# EditMode tests for Auto-Attack skill rotation config, selector,
    /// 7-language modal localization, and static presentation wiring guards.
    /// </summary>
    public sealed class AutoAttackSkillRotationTests
    {
        private static ClassSkillBarSlotData MakeSlot(
            int slotIndex,
            string skillId,
            bool unlocked = true,
            bool hasSkill = true,
            bool tacticalOnly = false)
        {
            return new ClassSkillBarSlotData
            {
                SlotIndex = slotIndex,
                HasSkill = hasSkill,
                SkillId = skillId,
                IsUnlocked = unlocked,
                IsTacticalOnly = tacticalOnly
            };
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate))
                    return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts")))
                    return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F || cp == 0xFFFD) return true;
            if (cp >= 0x2190 && cp <= 0x21FF) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF) return true;
            if (cp >= 0x2700 && cp <= 0x27BF) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x2022 || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8) return true;
            return false;
        }

        private static void CollectForbiddenGlyphs(string text, string context, List<string> violations)
        {
            if (string.IsNullOrEmpty(text))
                return;

            for (int k = 0; k < text.Length; k++)
            {
                int cp = char.IsHighSurrogate(text, k) && k + 1 < text.Length && char.IsLowSurrogate(text, k + 1)
                    ? char.ConvertToUtf32(text, k++)
                    : text[k];
                if (IsForbiddenIconCodePoint(cp))
                {
                    violations.Add(context + " U+" + cp.ToString("X4"));
                    break;
                }
            }
        }

        private static List<string> FindForbiddenGlyphsInCSharpCode(string source, string fileName)
        {
            var violations = new List<string>();
            if (string.IsNullOrEmpty(source))
                return violations;

            int line = 1;
            int i = 0;
            int len = source.Length;
            while (i < len)
            {
                char ch = source[i];
                if (ch == '\n')
                {
                    line++;
                    i++;
                    continue;
                }

                // Line comment
                if (ch == '/' && i + 1 < len && source[i + 1] == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n')
                        i++;
                    continue;
                }

                // Block comment
                if (ch == '/' && i + 1 < len && source[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < len && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n')
                            line++;
                        i++;
                    }
                    i += 2;
                    continue;
                }

                // Char literal
                if (ch == '\'')
                {
                    int startLine = line;
                    i++;
                    int charStart = i;
                    while (i < len && source[i] != '\'')
                    {
                        if (source[i] == '\\' && i + 1 < len)
                            i += 2;
                        else
                            i++;
                    }
                    string charBody = source.Substring(charStart, Math.Max(0, i - charStart));
                    CollectForbiddenGlyphs(charBody, fileName + ":" + startLine, violations);
                    CheckUnicodeEscapes(charBody, fileName + ":" + startLine, violations);
                    if (i < len)
                        i++;
                    continue;
                }

                // String literal
                if (ch == '"')
                {
                    int startLine = line;
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$') || (source[i - 2] == '$' && source[i - 1] == '@')));
                    i++;
                    int strStart = i;
                    while (i < len)
                    {
                        if (source[i] == '\n')
                            line++;

                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                i += 2;
                                continue;
                            }
                            if (source[i] == '"')
                                break;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                i += 2;
                                continue;
                            }
                            if (source[i] == '"')
                                break;
                        }
                        i++;
                    }
                    string body = source.Substring(strStart, Math.Max(0, i - strStart));
                    CollectForbiddenGlyphs(body, fileName + ":" + startLine, violations);
                    if (!isVerbatim)
                        CheckUnicodeEscapes(body, fileName + ":" + startLine, violations);
                    if (i < len)
                        i++;
                    continue;
                }

                i++;
            }

            return violations;
        }

        private static void CheckUnicodeEscapes(string text, string context, List<string> violations)
        {
            for (int i = 0; i < text.Length - 1; i++)
            {
                if (text[i] != '\\')
                    continue;

                if (text[i + 1] == 'u' && i + 5 < text.Length)
                {
                    string hex = text.Substring(i + 2, 4);
                    int cp;
                    if (TryParseHex(hex, out cp) && IsForbiddenIconCodePoint(cp))
                        violations.Add(context + " \\u" + hex.ToUpperInvariant());
                    i += 5;
                }
                else if (text[i + 1] == 'U' && i + 9 < text.Length)
                {
                    string hex = text.Substring(i + 2, 8);
                    int cp;
                    if (TryParseHex(hex, out cp) && IsForbiddenIconCodePoint(cp))
                        violations.Add(context + " \\U" + hex.ToUpperInvariant());
                    i += 9;
                }
                else
                {
                    i++;
                }
            }
        }

        private static bool TryParseHex(string hex, out int value)
        {
            value = 0;
            for (int i = 0; i < hex.Length; i++)
            {
                char c = hex[i];
                int digit;
                if (c >= '0' && c <= '9')
                    digit = c - '0';
                else if (c >= 'a' && c <= 'f')
                    digit = 10 + (c - 'a');
                else if (c >= 'A' && c <= 'F')
                    digit = 10 + (c - 'A');
                else
                    return false;
                value = (value << 4) | digit;
            }
            return true;
        }

        [Test]
        public void RotationConfig_ToggleMoveUpMoveDownClearAndSerializeRoundTrip()
        {
            var config = new AutoAttackSkillRotationConfig();
            Assert.AreEqual(0, config.Count);
            Assert.AreEqual(string.Empty, config.Serialize());

            Assert.IsFalse(config.ToggleSkill(null));
            Assert.IsFalse(config.ToggleSkill("   "));
            Assert.AreEqual(0, config.Count);

            Assert.IsTrue(config.ToggleSkill("sk_fire"));
            Assert.IsTrue(config.ToggleSkill("  sk_ice  "));
            Assert.IsTrue(config.ToggleSkill("sk_bolt"));
            Assert.AreEqual(3, config.Count);
            Assert.IsTrue(config.IsEnabled("SK_FIRE"));
            Assert.AreEqual(1, config.IndexOf("SK_ICE"));

            Assert.IsFalse(config.MoveUp("sk_fire"));
            Assert.IsTrue(config.MoveUp("sk_bolt"));
            CollectionAssert.AreEqual(new[] { "sk_fire", "sk_bolt", "sk_ice" }, config.OrderedSkillIds);

            Assert.IsFalse(config.MoveDown("sk_ice"));
            Assert.IsTrue(config.MoveDown("sk_fire"));
            CollectionAssert.AreEqual(new[] { "sk_bolt", "sk_fire", "sk_ice" }, config.OrderedSkillIds);

            Assert.IsTrue(config.MoveToIndex("sk_ice", 0));
            CollectionAssert.AreEqual(new[] { "sk_ice", "sk_bolt", "sk_fire" }, config.OrderedSkillIds);
            Assert.IsFalse(config.MoveToIndex("sk_ice", -5));
            Assert.IsTrue(config.MoveToIndex("sk_ice", 99));
            CollectionAssert.AreEqual(new[] { "sk_bolt", "sk_fire", "sk_ice" }, config.OrderedSkillIds);

            Assert.IsFalse(config.SetSkillEnabled("SK_BOLT", true));
            Assert.IsFalse(config.SetSkillEnabled("sk_missing", false));
            Assert.IsTrue(config.SetSkillEnabled("sk_earth", true));
            Assert.IsFalse(config.ToggleSkill("SK_FIRE"));
            CollectionAssert.AreEqual(new[] { "sk_bolt", "sk_ice", "sk_earth" }, config.OrderedSkillIds);

            string serialized = config.Serialize();
            Assert.AreEqual("sk_bolt|sk_ice|sk_earth", serialized);

            var roundTrip = AutoAttackSkillRotationConfig.Deserialize(serialized);
            CollectionAssert.AreEqual(new[] { "sk_bolt", "sk_ice", "sk_earth" }, roundTrip.OrderedSkillIds);

            var deduped = AutoAttackSkillRotationConfig.Deserialize(" sk_bolt | SK_BOLT | | sk_ice | sk_earth |   ");
            CollectionAssert.AreEqual(new[] { "sk_bolt", "sk_ice", "sk_earth" }, deduped.OrderedSkillIds);

            var clone = config.Clone();
            clone.ClearAll();
            Assert.AreEqual(0, clone.Count);
            Assert.AreEqual(3, config.Count);

            config.EnableAllInOrder(new[]
            {
                null,
                MakeSlot(0, "sk_empty", unlocked: true, hasSkill: false),
                MakeSlot(1, "sk_locked", unlocked: false),
                MakeSlot(2, "sk_tactical", unlocked: true, tacticalOnly: true),
                MakeSlot(3, "  ", unlocked: true),
                MakeSlot(4, "sk_alpha", unlocked: true),
                MakeSlot(5, "SK_ALPHA", unlocked: true),
                MakeSlot(6, "sk_beta", unlocked: true)
            });
            CollectionAssert.AreEqual(new[] { "sk_alpha", "sk_beta" }, config.OrderedSkillIds);

            config.ClearAll();
            Assert.AreEqual(0, config.Count);
            Assert.AreEqual(string.Empty, config.Serialize());
        }

        [Test]
        public void RotationConfig_BuildStorageKey_IsolatesAccountHeroAndClass()
        {
            string baseKey = AutoAttackSkillRotationConfig.BuildStorageKey("Acc1", "hero_01", "herdeiro_anu");
            string otherAccount = AutoAttackSkillRotationConfig.BuildStorageKey("Acc2", "hero_01", "herdeiro_anu");
            string otherHero = AutoAttackSkillRotationConfig.BuildStorageKey("Acc1", "hero_02", "herdeiro_anu");
            string otherClass = AutoAttackSkillRotationConfig.BuildStorageKey("Acc1", "hero_01", "guerreiro");

            StringAssert.StartsWith(AutoAttackSkillRotationConfig.PrefKeyPrefix, baseKey);
            Assert.AreNotEqual(baseKey, otherAccount);
            Assert.AreNotEqual(baseKey, otherHero);
            Assert.AreNotEqual(baseKey, otherClass);

            string sanitized = AutoAttackSkillRotationConfig.BuildStorageKey(" My.Account@1 ", "Hero #1", "Class/A");
            Assert.AreEqual(AutoAttackSkillRotationConfig.PrefKeyPrefix + "my_account_1.hero__1.class_a", sanitized);

            string defaults = AutoAttackSkillRotationConfig.BuildStorageKey(null, "   ", "");
            Assert.AreEqual(AutoAttackSkillRotationConfig.PrefKeyPrefix + "default.default.default", defaults);
        }

        [Test]
        public void RotationSelector_FollowsExactUserOrder_SkipsCooldownAndLowMp_AndWrapsCleanly()
        {
            var bar = new List<ClassSkillBarSlotData>
            {
                MakeSlot(0, "sk_a"),
                MakeSlot(1, "sk_b"),
                MakeSlot(2, "sk_c"),
                MakeSlot(3, "sk_d")
            };
            var config = AutoAttackSkillRotationConfig.Deserialize("sk_c|sk_a|sk_d");

            int cursor = 0;
            Assert.AreEqual(2, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, bar, _ => true, ref cursor));
            Assert.AreEqual(1, cursor);
            Assert.AreEqual(0, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, bar, _ => true, ref cursor));
            Assert.AreEqual(2, cursor);
            Assert.AreEqual(3, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, bar, _ => true, ref cursor));
            Assert.AreEqual(0, cursor);
            Assert.AreEqual(2, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, bar, _ => true, ref cursor));
            Assert.AreEqual(1, cursor);

            var onCooldown = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "sk_a" };
            var lowMp = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "sk_d" };
            Func<ClassSkillBarSlotData, bool> isReady = s => !onCooldown.Contains(s.SkillId) && !lowMp.Contains(s.SkillId);

            // Starting at sk_a (index 1), skips sk_a (CD) and sk_d (MP), wraps to sk_c (slot 2)
            cursor = 1;
            Assert.AreEqual(2, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, bar, isReady, ref cursor));
            Assert.AreEqual(1, cursor);

            // No skills ready -> returns -1
            Assert.AreEqual(-1, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, bar, _ => false, ref cursor));

            // Negative and out-of-range cursors wrap cleanly
            cursor = -1;
            Assert.AreEqual(3, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, bar, _ => true, ref cursor));
            Assert.AreEqual(0, cursor);

            cursor = 10;
            Assert.AreEqual(0, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, bar, _ => true, ref cursor));
            Assert.AreEqual(2, cursor);

            // Overload without ref starts at index 0
            Assert.AreEqual(2, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, bar, _ => true));

            // Null/empty guards
            Assert.AreEqual(-1, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(null, bar, _ => true, ref cursor));
            Assert.AreEqual(-1, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(new AutoAttackSkillRotationConfig(), bar, _ => true, ref cursor));
            Assert.AreEqual(-1, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(config, new List<ClassSkillBarSlotData>(), _ => true, ref cursor));
        }

        [Test]
        public void RotationSelector_IgnoresLockedAndTacticalOnlySkills()
        {
            var bar = new List<ClassSkillBarSlotData>
            {
                MakeSlot(0, "sk_locked", unlocked: false),
                MakeSlot(1, "sk_tactical", unlocked: true, tacticalOnly: true),
                MakeSlot(2, "sk_empty", unlocked: true, hasSkill: false),
                MakeSlot(3, "sk_valid", unlocked: true, tacticalOnly: false)
            };

            var mixedConfig = AutoAttackSkillRotationConfig.Deserialize("sk_locked|sk_tactical|sk_empty|sk_missing|sk_valid");
            int cursor = 0;
            Assert.AreEqual(3, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(mixedConfig, bar, _ => true, ref cursor));
            Assert.AreEqual(3, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(mixedConfig, bar, null, ref cursor));

            var blockedOnly = AutoAttackSkillRotationConfig.Deserialize("sk_locked|sk_tactical|sk_empty|sk_missing");
            cursor = 0;
            Assert.AreEqual(-1, AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(blockedOnly, bar, _ => true, ref cursor));

            var enabledAll = new AutoAttackSkillRotationConfig();
            enabledAll.EnableAllInOrder(bar);
            CollectionAssert.AreEqual(new[] { "sk_valid" }, enabledAll.OrderedSkillIds);
        }

        [Test]
        public void LocalizationCatalog_CoversAll7LanguagesForModal_ZeroForbiddenUnicodeGlyphs()
        {
            var allEnumValues = (GameLanguage[])Enum.GetValues(typeof(GameLanguage));
            Assert.AreEqual(7, allEnumValues.Length);
            Assert.AreEqual(7, AutoAttackLocalizationCatalog.AllLanguages.Count);

            // Existing button labels preserved
            Assert.AreEqual("AUTO ATAQUE", AutoAttackLocalizationCatalog.GetButtonLabel(GameLanguage.BR));
            Assert.AreEqual("AUTO ATTACK", AutoAttackLocalizationCatalog.GetButtonLabel(GameLanguage.EN));

            var violations = new List<string>();
            foreach (GameLanguage lang in allEnumValues)
            {
                var entries = new KeyValuePair<string, string>[]
                {
                    new KeyValuePair<string, string>("GetModalTitle", AutoAttackLocalizationCatalog.GetModalTitle(lang)),
                    new KeyValuePair<string, string>("GetModalSubtitle(0)", AutoAttackLocalizationCatalog.GetModalSubtitle(lang, 0)),
                    new KeyValuePair<string, string>("GetModalSubtitle(1)", AutoAttackLocalizationCatalog.GetModalSubtitle(lang, 1)),
                    new KeyValuePair<string, string>("GetModalSubtitle(3)", AutoAttackLocalizationCatalog.GetModalSubtitle(lang, 3)),
                    new KeyValuePair<string, string>("GetModalSubtitle(-2)", AutoAttackLocalizationCatalog.GetModalSubtitle(lang, -2)),
                    new KeyValuePair<string, string>("GetModalPowerOnLabel", AutoAttackLocalizationCatalog.GetModalPowerOnLabel(lang)),
                    new KeyValuePair<string, string>("GetModalPowerOffLabel", AutoAttackLocalizationCatalog.GetModalPowerOffLabel(lang)),
                    new KeyValuePair<string, string>("GetModalEnableAllLabel", AutoAttackLocalizationCatalog.GetModalEnableAllLabel(lang)),
                    new KeyValuePair<string, string>("GetModalBasicOnlyLabel", AutoAttackLocalizationCatalog.GetModalBasicOnlyLabel(lang)),
                    new KeyValuePair<string, string>("GetModalActiveSectionTitle", AutoAttackLocalizationCatalog.GetModalActiveSectionTitle(lang)),
                    new KeyValuePair<string, string>("GetModalAvailableSectionTitle", AutoAttackLocalizationCatalog.GetModalAvailableSectionTitle(lang)),
                    new KeyValuePair<string, string>("GetModalEmptyActiveHint", AutoAttackLocalizationCatalog.GetModalEmptyActiveHint(lang)),
                    new KeyValuePair<string, string>("GetModalEmptyAvailableHint", AutoAttackLocalizationCatalog.GetModalEmptyAvailableHint(lang)),
                    new KeyValuePair<string, string>("GetModalAddLabel", AutoAttackLocalizationCatalog.GetModalAddLabel(lang)),
                    new KeyValuePair<string, string>("GetModalRemoveLabel", AutoAttackLocalizationCatalog.GetModalRemoveLabel(lang)),
                    new KeyValuePair<string, string>("GetModalMoveUpTooltip", AutoAttackLocalizationCatalog.GetModalMoveUpTooltip(lang)),
                    new KeyValuePair<string, string>("GetModalMoveDownTooltip", AutoAttackLocalizationCatalog.GetModalMoveDownTooltip(lang)),
                    new KeyValuePair<string, string>("GetModalFooterHint", AutoAttackLocalizationCatalog.GetModalFooterHint(lang)),
                    new KeyValuePair<string, string>("GetModalConfirmAndStartLabel", AutoAttackLocalizationCatalog.GetModalConfirmAndStartLabel(lang)),
                    new KeyValuePair<string, string>("GetModalCloseLabel", AutoAttackLocalizationCatalog.GetModalCloseLabel(lang)),
                    new KeyValuePair<string, string>("GetModalRightClickHint", AutoAttackLocalizationCatalog.GetModalRightClickHint(lang))
                };

                for (int i = 0; i < entries.Length; i++)
                {
                    string key = entries[i].Key;
                    string value = entries[i].Value;
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), "Empty localization string: " + key + " for " + lang);
                    CollectForbiddenGlyphs(value, key + "[" + lang + "]", violations);
                }

                Assert.AreEqual(
                    AutoAttackLocalizationCatalog.GetModalSubtitle(lang, 0),
                    AutoAttackLocalizationCatalog.GetModalSubtitle(lang, -2),
                    "Negative activeCount must clamp to 0 for " + lang);
                Assert.AreNotEqual(
                    AutoAttackLocalizationCatalog.GetModalSubtitle(lang, 1),
                    AutoAttackLocalizationCatalog.GetModalSubtitle(lang, 3),
                    "Subtitle must distinguish counts for " + lang);
                Assert.AreNotEqual(
                    AutoAttackLocalizationCatalog.GetModalPowerOnLabel(lang),
                    AutoAttackLocalizationCatalog.GetModalPowerOffLabel(lang),
                    "Power ON/OFF labels must differ for " + lang);
            }

            Assert.IsEmpty(violations, "Forbidden Unicode glyphs in AutoAttackLocalizationCatalog:\n" + string.Join("\n", violations));
        }

        [Test]
        public void PresentationWiring_ButtonOpensModal_CombatEnginesConsultRotation_AndZeroForbiddenGlyphs()
        {
            string presentationRoot = Path.Combine(ResolveGameAssetsRoot(), "Scripts", "Presentation");

            // 1. AutoAttackToggleButton opens modal on click and supports right-click quick toggle
            string buttonPath = Path.Combine(presentationRoot, "AutoAttackToggleButton.cs");
            Assert.IsTrue(File.Exists(buttonPath), "Missing AutoAttackToggleButton.cs");
            string buttonSrc = File.ReadAllText(buttonPath);
            StringAssert.Contains("AutoAttackRotationModal.Open(", buttonSrc);
            StringAssert.Contains("AutoAttackRotationModal.IsOpen", buttonSrc);
            StringAssert.Contains("AutoAttackRotationModal.CloseCurrent()", buttonSrc);
            StringAssert.Contains("IPointerClickHandler", buttonSrc);
            StringAssert.Contains("PointerEventData.InputButton.Right", buttonSrc);
            StringAssert.Contains("QuickToggleAutoAttack()", buttonSrc);

            // 2. AutoAttackRotationModal uses real PNGs, rotation actions, gates, and zero forbidden glyphs
            string modalPath = Path.Combine(presentationRoot, "UI", "AutoAttackRotationModal.cs");
            Assert.IsTrue(File.Exists(modalPath), "Missing AutoAttackRotationModal.cs");
            string modalSrc = File.ReadAllText(modalPath);
            var glyphViolations = FindForbiddenGlyphsInCSharpCode(modalSrc, "AutoAttackRotationModal.cs");
            Assert.IsEmpty(glyphViolations, "Forbidden Unicode glyphs in AutoAttackRotationModal.cs:\n" + string.Join("\n", glyphViolations));

            StringAssert.Contains("icon_auto_attack_sword_aaa", modalSrc);
            StringAssert.Contains("btn_tut_close_x_aaa", modalSrc);
            StringAssert.Contains("icon_equip_compare_up", modalSrc);
            StringAssert.Contains("icon_equip_compare_down", modalSrc);
            StringAssert.Contains("icon_tut_check_ok", modalSrc);
            StringAssert.Contains("EnableAllInOrder", modalSrc);
            StringAssert.Contains("ClearAll", modalSrc);
            StringAssert.Contains("MoveUp", modalSrc);
            StringAssert.Contains("MoveDown", modalSrc);
            bool hasToggleOrExplicitEnableDisable = modalSrc.Contains("ToggleSkill")
                || (modalSrc.Contains("SetSkillEnabled(")
                    && modalSrc.Contains(", true)")
                    && modalSrc.Contains(", false)"));
            Assert.IsTrue(hasToggleOrExplicitEnableDisable,
                "AutoAttackRotationModal must enable/disable skills via ToggleSkill or SetSkillEnabled(..., true/false).");
            StringAssert.Contains("PartyUiInputGate.Set(GateOwner, false)", modalSrc);
            StringAssert.Contains("UIInputBlocker.SetSoftMenuOpen(GateOwner, false)", modalSrc);

            // 3. All 3 combat engines consult AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex
            string[] combatFiles =
            {
                Path.Combine(presentationRoot, "KharDunWorldCombatController.AutoAttackToggle.cs"),
                Path.Combine(presentationRoot, "VaelMora", "VaelMoraSceneRuntimeController.AutoAttackToggle.cs"),
                Path.Combine(presentationRoot, "Combat", "UnifiedWorldCombatService.cs")
            };
            for (int i = 0; i < combatFiles.Length; i++)
            {
                Assert.IsTrue(File.Exists(combatFiles[i]), "Missing combat file: " + combatFiles[i]);
                StringAssert.Contains(
                    "AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex",
                    File.ReadAllText(combatFiles[i]),
                    "Missing rotation selector wiring in " + Path.GetFileName(combatFiles[i]));
            }

            // 4. MenuWorld closes AutoAttackRotationModal when closing gameplay menus
            string menuWorldPath = Path.Combine(presentationRoot, "KharDunSceneRuntimeController.MenuWorld.cs");
            Assert.IsTrue(File.Exists(menuWorldPath), "Missing KharDunSceneRuntimeController.MenuWorld.cs");
            string menuWorldSrc = File.ReadAllText(menuWorldPath);
            StringAssert.Contains("AutoAttackRotationModal.IsOpen", menuWorldSrc);
            StringAssert.Contains("AutoAttackRotationModal.CloseCurrent()", menuWorldSrc);

            // 5. CompactSceneVitalsAndClassBarHud exposes Session
            string compactHudPath = Path.Combine(presentationRoot, "UI", "CompactSceneVitalsAndClassBarHud.cs");
            Assert.IsTrue(File.Exists(compactHudPath), "Missing CompactSceneVitalsAndClassBarHud.cs");
            StringAssert.Contains("public GameSession Session => _session;", File.ReadAllText(compactHudPath));
        }
    }
}
