using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite covering weapon enhancement (+N) placement next to weapon
    /// names across core formatting helpers, hover comparison tooltip, equipped slot tooltip,
    /// Universal NPC Shop inspector, and fullscreen 3D item viewer, plus zero-forbidden-Unicode guard.
    /// Uses directory traversal (no UnityEngine dependency) so it compiles and runs in both
    /// Unity EditMode and the standalone Roslyn PureCore net8.0 runner.
    /// </summary>
    public sealed class WeaponNamePlusPlacementTests
    {
        private const string BowItemId = "eq_bow_cosmic";
        private const string BowBaseName = "Arco Composto & Flechas de Quartzo";
        private const string ShieldItemId = "eq_shield_aegis";
        private const string ArmorItemId = "eq_exoarmor";
        private const string PotionItemId = "pot_heal";

        private static readonly string[] ModifiedFilesForUnicodeGuard =
        {
            "Tests/EditMode/WeaponNamePlusPlacementTests.cs",
            "Scripts/Core/Items/BlacksmithEnchantAndDismantleSystem.cs",
            "Scripts/Presentation/UI/Item3DViewportFactory.cs",
            "Scripts/Presentation/UI/UniversalNpcShopView.cs",
            "Scripts/Presentation/UI/SplitCharacterModalPanel.cs",
            "Scripts/Presentation/UI/SplitCharacterModalPanel.Equipment.cs"
        };

        private static readonly Regex UnicodeEscapeRegex = new Regex(
            @"\\U([0-9A-Fa-f]{8})|\\u([0-9A-Fa-f]{4})",
            RegexOptions.Compiled);

        private static string ResolveGameAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                    {
                        return candidate;
                    }

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                    {
                        return direct;
                    }

                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ReadAssetsFile(string relativeFromAssets)
        {
            string full = Path.Combine(
                ResolveGameAssetsRoot(),
                relativeFromAssets.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), $"Expected repository file not found: {relativeFromAssets} ({full})");
            return File.ReadAllText(full);
        }

        private static string StripCSharpComments(string source)
        {
            char[] chars = source.ToCharArray();
            int len = chars.Length;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = 0; i < len; i++)
            {
                char c = chars[i];
                char next = i + 1 < len ? chars[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n' || c == '\r')
                    {
                        inLineComment = false;
                    }
                    else
                    {
                        chars[i] = ' ';
                    }

                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        chars[i] = ' ';
                        chars[i + 1] = ' ';
                        i++;
                        inBlockComment = false;
                    }
                    else if (c != '\n' && c != '\r')
                    {
                        chars[i] = ' ';
                    }

                    continue;
                }

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"')
                        {
                            i++;
                        }
                        else if (c == '"')
                        {
                            inString = false;
                            inVerbatim = false;
                        }
                    }
                    else
                    {
                        if (c == '\\')
                        {
                            i++;
                        }
                        else if (c == '"')
                        {
                            inString = false;
                        }
                    }

                    continue;
                }

                if (inChar)
                {
                    if (c == '\\')
                    {
                        i++;
                    }
                    else if (c == '\'')
                    {
                        inChar = false;
                    }

                    continue;
                }

                if (c == '/' && next == '/')
                {
                    chars[i] = ' ';
                    chars[i + 1] = ' ';
                    i++;
                    inLineComment = true;
                }
                else if (c == '/' && next == '*')
                {
                    chars[i] = ' ';
                    chars[i + 1] = ' ';
                    i++;
                    inBlockComment = true;
                }
                else if (c == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i++;
                }
                else if (c == '$' && next == '@' && i + 2 < len && chars[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '@' && next == '$' && i + 2 < len && chars[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '"')
                {
                    inString = true;
                    inVerbatim = false;
                }
                else if (c == '\'')
                {
                    inChar = true;
                }
            }

            return new string(chars);
        }

        private static string ExtractMethodBody(string source, string signatureMarker)
        {
            int sigIdx = source.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Method signature not found: {signatureMarker}");

            int openBrace = source.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(openBrace, 0, $"Opening brace not found for: {signatureMarker}");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openBrace; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') i++;
                        else if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\') i++;
                        else if (c == '"') inString = false;
                    }

                    continue;
                }

                if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i++;
                }
                else if (c == '$' && next == '@' && i + 2 < source.Length && source[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '@' && next == '$' && i + 2 < source.Length && source[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '"')
                {
                    inString = true;
                    inVerbatim = false;
                }
                else if (c == '\'')
                {
                    inChar = true;
                }
                else if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openBrace, i - openBrace + 1);
                    }
                }
            }

            Assert.Fail($"Closing brace not found for: {signatureMarker}");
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
            {
                return true;
            }

            return false;
        }

        private static void CollectForbiddenIconsInStringLiterals(string fileName, string sourceNoComments, List<string> violations)
        {
            string[] lines = sourceNoComments.Split('\n');
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                int i = 0;
                int len = line.Length;
                while (i < len)
                {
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
                                violations.Add($"{fileName}:{lineIdx + 1} U+{cp:X4}");
                                break;
                            }
                        }

                        if (!isVerbatim)
                        {
                            foreach (Match m in UnicodeEscapeRegex.Matches(body))
                            {
                                string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                                int cp = Convert.ToInt32(hex, 16);
                                if (IsForbiddenIconCodePoint(cp))
                                {
                                    violations.Add($"{fileName}:{lineIdx + 1} escaped U+{cp:X4}");
                                    break;
                                }
                            }
                        }

                        i = j;
                        continue;
                    }

                    i++;
                }
            }
        }

        [Test]
        public void FormatWeaponNameWithEnhance_AppendsPlusOnlyWhenPositiveAndClamps()
        {
            Assert.AreEqual(BowBaseName, BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(BowBaseName, 0));
            Assert.AreEqual($"{BowBaseName} +5", BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(BowBaseName, 5));
            Assert.AreEqual($"{BowBaseName} +17", BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(BowBaseName, 17));
            Assert.AreEqual(
                $"{BowBaseName} +{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel}",
                BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(BowBaseName, 99));
            Assert.AreEqual(BowBaseName, BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(BowBaseName, -3));
            Assert.AreEqual(string.Empty, BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(null, 0));
            Assert.AreEqual(" +5", BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(null, 5));
        }

        [Test]
        public void ResolveWeaponEnhanceLevel_ReturnsEnhanceLevelOnlyForWeaponsAndShields()
        {
            ItemDefinition bow = ItemCatalog.Get(BowItemId);
            ItemDefinition shield = ItemCatalog.Get(ShieldItemId);
            ItemDefinition armor = ItemCatalog.Get(ArmorItemId);
            ItemDefinition potion = ItemCatalog.Get(PotionItemId);

            Assert.IsNotNull(bow, $"Expected catalog item {BowItemId}.");
            Assert.IsNotNull(shield, $"Expected catalog item {ShieldItemId}.");
            Assert.IsNotNull(armor, $"Expected catalog item {ArmorItemId}.");
            Assert.IsNotNull(potion, $"Expected catalog item {PotionItemId}.");
            Assert.IsTrue(BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(bow));
            Assert.IsTrue(BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(shield));
            Assert.IsFalse(BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(armor));
            Assert.IsFalse(BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(potion));

            var state = new WeaponEnchantProgressState();

            Assert.AreEqual(0, BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(null, bow));
            Assert.AreEqual(0, BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(state, null));
            Assert.AreEqual(0, BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(null, null));
            Assert.AreEqual(0, BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(state, bow));

            state.GetOrCreate(BowItemId).EnhanceLevel = 5;
            state.GetOrCreate(ShieldItemId).EnhanceLevel = 4;
            state.GetOrCreate(ArmorItemId).EnhanceLevel = 7;
            state.GetOrCreate(PotionItemId).EnhanceLevel = 9;

            Assert.AreEqual(5, BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(state, bow));
            Assert.AreEqual(
                $"{BowBaseName} +5",
                BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(bow.Name, state, bow));
            Assert.AreEqual(4, BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(state, shield));
            Assert.AreEqual(0, BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(state, armor));
            Assert.AreEqual(0, BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(state, potion));
            Assert.AreEqual(armor.Name, BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(armor.Name, state, armor));
            Assert.AreEqual(potion.Name, BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(potion.Name, state, potion));

            state.GetOrCreate(BowItemId).EnhanceLevel = 99;
            Assert.AreEqual(
                BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel,
                BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(state, bow));

            state.GetOrCreate(BowItemId).EnhanceLevel = -3;
            Assert.AreEqual(0, BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(state, bow));
        }

        [Test]
        public void SourceGuard_HoverTooltipTitleAndEquippedLine_IncludeWeaponEnhancePlus()
        {
            string stripped = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/UI/SplitCharacterModalPanel.cs"));
            string body = ExtractMethodBody(
                stripped,
                "private void ShowHoverComparisonTooltipForSlot(");

            StringAssert.Contains(
                "BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(ResolveSession()?.WeaponEnchants, def)",
                body,
                "ShowHoverComparisonTooltipForSlot must resolve the candidate weapon enhance level.");
            StringAssert.Contains(
                "\"hover_tooltip_title\"",
                body,
                "ShowHoverComparisonTooltipForSlot must keep hover_tooltip_title.");
            StringAssert.Contains(
                "<color=#FFE675>+{candWpnLv}</color>",
                body,
                "hover_tooltip_title must highlight +{candWpnLv} in gold next to the weapon name.");
            StringAssert.Contains(
                "report.CandidateName.IndexOf('<') < 0",
                body,
                "hover_tooltip_title must guard rich-text tagging against '<' in item names.");
            StringAssert.Contains(
                "titleLbl.enableRichText = safeRich;",
                body,
                "hover_tooltip_title must enable rich text only when safeRich is true.");
            StringAssert.Contains(
                "BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(report.CandidateName, candWpnLv)",
                body,
                "hover_tooltip_title must fall back to FormatWeaponNameWithEnhance when rich text is not used.");

            StringAssert.Contains(
                "ItemCatalog.Get(report.EquippedItemId)",
                body,
                "hover_tooltip_equipped_line must resolve the equipped ItemDefinition by EquippedItemId.");
            StringAssert.Contains(
                "BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(report.EquippedName, ResolveSession()?.WeaponEnchants, eqDef)",
                body,
                "hover_tooltip_equipped_line must format EquippedName with FormatWeaponNameWithEnhance.");
            StringAssert.Contains(
                "\"hover_tooltip_equipped_line\"",
                body,
                "ShowHoverComparisonTooltipForSlot must keep hover_tooltip_equipped_line.");
        }

        [Test]
        public void SourceGuard_EquipmentTooltip_ShopInspector_And3DViewer_IncludeWeaponEnhancePlus()
        {
            string equipSrc = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/UI/SplitCharacterModalPanel.Equipment.cs"));
            StringAssert.Contains(
                "row.tooltip = isEquipped",
                equipSrc,
                "Equipment tab must populate row.tooltip for equipped slots.");
            StringAssert.Contains(
                "BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(def.Name, equippedWpnLv)",
                equipSrc,
                "Equipment tab native row.tooltip must format def.Name with equippedWpnLv.");

            string shopSrc = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/UI/UniversalNpcShopView.cs"));
            StringAssert.Contains(
                "displayName = BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(displayName, _sessionProvider?.Invoke()?.WeaponEnchants, def);",
                shopSrc,
                "UniversalNpcShopView inspector must format displayName with FormatWeaponNameWithEnhance.");

            string viewerSrc = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/UI/Item3DViewportFactory.cs"));
            StringAssert.Contains(
                "public static bool OpenItem(ItemDefinition def, Color? accentOverride = null, int enhanceLevel = 0)",
                viewerSrc,
                "Item3DViewportFactory.OpenItem must accept optional int enhanceLevel = 0.");
            StringAssert.Contains(
                "private bool OpenInternal(ItemDefinition def, string fallbackId, Color? accentOverride, int enhanceLevel = 0)",
                viewerSrc,
                "Item3DViewportFactory.OpenInternal must accept optional int enhanceLevel = 0.");
            StringAssert.Contains(
                "_titleLbl.text = def != null ? BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(def.Name, enhanceLevel) : fallbackId;",
                viewerSrc,
                "Fullscreen 3D viewer title must format def.Name with enhanceLevel.");

            string splitSrc = StripCSharpComments(
                ReadAssetsFile("Scripts/Presentation/UI/SplitCharacterModalPanel.cs"));
            Assert.GreaterOrEqual(
                Regex.Matches(splitSrc, @"Item3DFullInspectorModal\.OpenItem\([^;]*enhanceLevel:\s*BlacksmithEnchantAndDismantleSystem\.ResolveWeaponEnhanceLevel\(").Count,
                2,
                "Both Item3DFullInspectorModal.OpenItem call sites in SplitCharacterModalPanel.cs must pass enhanceLevel.");
        }

        [Test]
        public void SourceGuard_ModifiedFiles_ZeroForbiddenUnicodeIcons()
        {
            var violations = new List<string>();
            foreach (string rel in ModifiedFilesForUnicodeGuard)
            {
                string fileName = Path.GetFileName(rel);
                string stripped = StripCSharpComments(ReadAssetsFile(rel));
                CollectForbiddenIconsInStringLiterals(fileName, stripped, violations);
            }

            Assert.IsEmpty(
                violations,
                "Forbidden Unicode emoji/icon glyph(s) found:\n" + string.Join("\n", violations));
        }
    }
}
