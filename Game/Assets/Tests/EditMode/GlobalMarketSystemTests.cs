using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Market;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite (safe in both run_core_editmode.py and Unity EditMode)
    /// guarding the Global Market domain rules, 7-language localization, Obsidian USS stylesheet,
    /// PNG Sprite icons/GUIDs, scene/UI wiring, and Node server parity.
    /// Zero UnityEngine/Backend/Presentation references and pure ASCII (zero emojis or tofu glyphs).
    /// </summary>
    public sealed class GlobalMarketSystemTests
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

        private static readonly string[] RequiredMarketIconNames =
        {
            "icon_market_search.png",
            "icon_market_mailbox.png",
            "icon_market_tag.png",
            "icon_market_stall.png"
        };

        private static readonly string[] RequiredMarketV2AssetNames =
        {
            // Original 4 icons
            "icon_market_search.png",
            "icon_market_mailbox.png",
            "icon_market_tag.png",
            "icon_market_stall.png",
            // 15 master raster assets
            "bg_market_grand_bazaar.png",
            "bg_market_featured_banner.png",
            "frame_market_shell_9s.png",
            "frame_market_card_9s.png",
            "frame_market_tab_active_9s.png",
            "halo_market_showcase_pedestal.png",
            "emblem_market_rank_tier_1_bronze.png",
            "emblem_market_rank_tier_2_silver.png",
            "emblem_market_rank_tier_3_gold.png",
            "emblem_market_rank_tier_4_platinum.png",
            "emblem_market_rank_tier_5_sovereign.png",
            "emblem_market_deal_flame.png",
            "icon_market_sovereign_coin.png",
            "icon_market_mission_medal.png",
            "illus_market_empty_vault.png",
            // 20 SDF icons (128x128 RGBA)
            "icon_market_cat_all.png",
            "icon_market_cat_equipment.png",
            "icon_market_cat_potions.png",
            "icon_market_cat_minerals.png",
            "icon_market_cat_gems.png",
            "icon_market_cat_food.png",
            "icon_market_cat_materials.png",
            "icon_market_cat_blueprints.png",
            "icon_market_cat_other.png",
            "icon_market_slot_weapons.png",
            "icon_market_slot_shields.png",
            "icon_market_slot_armor.png",
            "icon_market_slot_accessories.png",
            "icon_market_slot_jewelry.png",
            "icon_market_sort.png",
            "icon_market_deal_good.png",
            "icon_market_trend_up.png",
            "icon_market_trend_down.png",
            "icon_market_clock.png",
            "icon_market_check.png",
            // 5 Task 3 extension SDF icons (128x128 RGBA)
            "icon_market_gavel.png",
            "icon_market_order.png",
            "icon_market_star_idle.png",
            "icon_market_star_active.png",
            "icon_market_bell.png"
        };

        private static readonly string[] RequiredMarketTask3IconNames =
        {
            "icon_market_gavel.png",
            "icon_market_order.png",
            "icon_market_star_idle.png",
            "icon_market_star_active.png",
            "icon_market_bell.png"
        };

        private static readonly HashSet<string> MarketRgbBackdropNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "bg_market_grand_bazaar.png",
            "bg_market_featured_banner.png"
        };

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Regex MetaGuidRx = new Regex(
            @"(?m)^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled);

        private static readonly Regex MetaSpriteBorderRx = new Regex(
            @"spriteBorder:\s*\{x:\s*(\d+),\s*y:\s*(\d+),\s*z:\s*(\d+),\s*w:\s*(\d+)\}",
            RegexOptions.Compiled);

        private static readonly Regex UssResourceRx = new Regex(
            @"resource\(\s*""([^""]+)""\s*\)",
            RegexOptions.Compiled);

        private static readonly Regex PlaceholderRx = new Regex(
            @"\{(\d+)(?:[,:][^{}]+)?\}",
            RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private static readonly Regex StarterSeedEntryRx = new Regex(
            @"\{\s*id:\s*'(?<id>[^']+)'\s*,\s*itemId:\s*'(?<itemId>[^']+)'\s*,\s*itemName:\s*'(?<itemName>[^']*)'\s*,\s*category:\s*'(?<category>[^']+)'(?:\s*,\s*equipSlot:\s*'(?<equipSlot>[^']*)'\s*,\s*rarityTier:\s*(?<rarityTier>\d+)\s*,\s*requiredLevel:\s*(?<requiredLevel>\d+))?\s*,\s*quality:\s*(?<quality>\d+)\s*,\s*quantity:\s*(?<quantity>\d+)\s*,\s*unitPriceSob:\s*(?<price>\d+)\s*\}",
            RegexOptions.Compiled);

        private struct CssColor
        {
            public float R;
            public float G;
            public float B;
            public float A;
        }

        private sealed class ServerStarterSeed
        {
            public string Id;
            public string ItemId;
            public string Category;
            public string EquipSlot;
            public int RarityTier;
            public int RequiredLevel;
            public int Quality;
            public int Quantity;
            public int UnitPriceSob;
        }

        // Exact parity with NoBrokenUnicodeIconsInUiTests.IsForbiddenIconCodePoint.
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

        private static string ResolveGameAssetsRoot()
        {
            string[] startDirs =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < startDirs.Length; s++)
            {
                string dir = startDirs[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;

                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not locate Game/Assets directory from cwd or base directory.");
            return string.Empty;
        }

        private static string ResolveRepoRoot(string assetsRoot)
        {
            return Path.GetFullPath(Path.Combine(assetsRoot, "..", ".."));
        }

        private static string ReadAssetText(string assetsRoot, string relativePath)
        {
            string fullPath = Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Expected asset file missing: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string ReadRepoText(string repoRoot, string relativePath)
        {
            string fullPath = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Expected repo file missing: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string ExtractValidLowercaseGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), "Meta file missing: " + metaPath);
            string text = File.ReadAllText(metaPath, Encoding.UTF8);
            Match m = MetaGuidRx.Match(text);
            Assert.IsTrue(m.Success, "Meta file missing valid 32-hex lowercase guid: " + metaPath);
            return m.Groups[1].Value;
        }

        private static string StripCssComments(string css)
        {
            return Regex.Replace(css, @"/\*[\s\S]*?\*/", match =>
            {
                int newlines = 0;
                string v = match.Value;
                for (int i = 0; i < v.Length; i++)
                {
                    if (v[i] == '\n') newlines++;
                }

                return newlines > 0 ? new string('\n', newlines) : string.Empty;
            });
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (ch == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n') i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i < len)
                    {
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            i += 2;
                            break;
                        }

                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }

                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                            || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                sb.Append("\"\"");
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                sb.Append(source[i]);
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                    }

                    continue;
                }

                if (ch == '\'')
                {
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            sb.Append(source[i]);
                            sb.Append(source[i + 1]);
                            i += 2;
                            continue;
                        }

                        sb.Append(source[i]);
                        if (source[i] == '\'') { i++; break; }
                        i++;
                    }

                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        private static string ExtractBraceBlock(string text, int openBraceIndex, string label)
        {
            Assert.GreaterOrEqual(openBraceIndex, 0, label + ": opening '{' not found.");
            Assert.Less(openBraceIndex, text.Length, label + ": opening '{' out of range.");
            Assert.AreEqual('{', text[openBraceIndex], label + ": expected '{' at start index.");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openBraceIndex; i < text.Length; i++)
            {
                char ch = text[i];
                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"') { i++; continue; }
                        if (ch == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (ch == '\\' && i + 1 < text.Length) { i++; continue; }
                        if (ch == '"') inString = false;
                    }

                    continue;
                }

                if (inChar)
                {
                    if (ch == '\\' && i + 1 < text.Length) { i++; continue; }
                    if (ch == '\'') inChar = false;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = (i >= 1 && text[i - 1] == '@')
                        || (i >= 2 && ((text[i - 2] == '@' && text[i - 1] == '$')
                            || (text[i - 2] == '$' && text[i - 1] == '@')));
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return text.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
            }

            Assert.Fail(label + ": closing '}' not found.");
            return string.Empty;
        }

        private static string ExtractExpressionOrBlockBody(string codeNoComments, string signaturePattern, string label)
        {
            Match m = Regex.Match(codeNoComments, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, label + ": member signature not found: " + signaturePattern);
            int start = m.Index + m.Length;
            int openBrace = codeNoComments.IndexOf('{', start);
            int arrow = codeNoComments.IndexOf("=>", start, StringComparison.Ordinal);

            if (arrow >= 0 && (openBrace < 0 || arrow < openBrace))
            {
                int semi = codeNoComments.IndexOf(';', arrow);
                Assert.Greater(semi, arrow, label + ": expression body missing ';'.");
                return codeNoComments.Substring(arrow, semi - arrow + 1);
            }

            return ExtractBraceBlock(codeNoComments, openBrace, label);
        }

        private static void AssertBalancedBraces(string text, string fileLabel)
        {
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, fileLabel + ": unmatched '}' at index " + i);
                }
            }

            Assert.AreEqual(0, depth, fileLabel + ": unbalanced braces (remaining depth=" + depth + ").");
        }

        private static void AssertBalancedCSharpBraces(string codeNoComments, string fileLabel)
        {
            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = 0; i < codeNoComments.Length; i++)
            {
                char ch = codeNoComments[i];
                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"' && i + 1 < codeNoComments.Length && codeNoComments[i + 1] == '"') { i++; continue; }
                        if (ch == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (ch == '\\' && i + 1 < codeNoComments.Length) { i++; continue; }
                        if (ch == '"') inString = false;
                    }

                    continue;
                }

                if (inChar)
                {
                    if (ch == '\\' && i + 1 < codeNoComments.Length) { i++; continue; }
                    if (ch == '\'') inChar = false;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = (i >= 1 && codeNoComments[i - 1] == '@')
                        || (i >= 2 && ((codeNoComments[i - 2] == '@' && codeNoComments[i - 1] == '$')
                            || (codeNoComments[i - 2] == '$' && codeNoComments[i - 1] == '@')));
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, fileLabel + ": unmatched '}' at index " + i);
                }
            }

            Assert.AreEqual(0, depth, fileLabel + ": unbalanced braces (remaining depth=" + depth + ").");
        }

        private static CssColor ParseCssColor(string rawValue, string context)
        {
            string s = rawValue.Trim();
            if (string.Equals(s, "transparent", StringComparison.OrdinalIgnoreCase))
                return new CssColor { R = 0f, G = 0f, B = 0f, A = 0f };

            if (s.StartsWith("#", StringComparison.Ordinal))
            {
                string hex = s.Substring(1);
                if (hex.Length == 3 || hex.Length == 4)
                {
                    int r = Convert.ToInt32(new string(hex[0], 2), 16);
                    int g = Convert.ToInt32(new string(hex[1], 2), 16);
                    int b = Convert.ToInt32(new string(hex[2], 2), 16);
                    int a = hex.Length == 4 ? Convert.ToInt32(new string(hex[3], 2), 16) : 255;
                    return new CssColor { R = r, G = g, B = b, A = a / 255f };
                }

                if (hex.Length == 6 || hex.Length == 8)
                {
                    int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                    int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                    int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                    int a = hex.Length == 8 ? Convert.ToInt32(hex.Substring(6, 2), 16) : 255;
                    return new CssColor { R = r, G = g, B = b, A = a / 255f };
                }

                Assert.Fail(context + ": invalid hex color '" + rawValue + "'.");
            }

            Match fn = Regex.Match(s, @"^(rgba?)\s*\(([^)]+)\)$", RegexOptions.IgnoreCase);
            if (fn.Success)
            {
                string[] parts = fn.Groups[2].Value.Split(',');
                Assert.GreaterOrEqual(parts.Length, 3, context + ": invalid rgb/rgba color '" + rawValue + "'.");
                float r = float.Parse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
                float g = float.Parse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
                float b = float.Parse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
                float a = parts.Length >= 4 ? float.Parse(parts[3].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture) : 1f;
                return new CssColor { R = r, G = g, B = b, A = a };
            }

            Assert.Fail(context + ": unsupported CSS color literal '" + rawValue + "'.");
            return new CssColor();
        }

        private static List<string> FindForbiddenUnicodeInText(string text, string label)
        {
            var violations = new List<string>();
            string[] lines = text.Split('\n');
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                for (int k = 0; k < line.Length; k++)
                {
                    int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                        ? char.ConvertToUtf32(line, k++)
                        : line[k];
                    if (IsForbiddenIconCodePoint(cp))
                    {
                        violations.Add(label + ":" + (lineIdx + 1) + " U+" + cp.ToString("X4"));
                        break;
                    }
                }
            }

            return violations;
        }

        private static List<string> FindForbiddenUnicodeInCSharpCode(string source, string label)
        {
            var violations = new List<string>();
            string codeOnly = StripCSharpComments(source);
            string[] lines = codeOnly.Split('\n');
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                for (int k = 0; k < line.Length; k++)
                {
                    int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                        ? char.ConvertToUtf32(line, k++)
                        : line[k];
                    if (IsForbiddenIconCodePoint(cp))
                    {
                        violations.Add(label + ":" + (lineIdx + 1) + " U+" + cp.ToString("X4"));
                        break;
                    }
                }

                foreach (Match m in UnicodeEscapeRx.Matches(line))
                {
                    string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                    int cp = Convert.ToInt32(hex, 16);
                    if (IsForbiddenIconCodePoint(cp))
                    {
                        violations.Add(label + ":" + (lineIdx + 1) + " escape U+" + cp.ToString("X4"));
                        break;
                    }
                }
            }

            return violations;
        }

        private static string ExtractPlaceholderSignature(string value)
        {
            var indices = new HashSet<int>();
            foreach (Match m in PlaceholderRx.Matches(value ?? string.Empty))
            {
                int idx;
                if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out idx))
                    indices.Add(idx);
            }

            var sorted = new List<int>(indices);
            sorted.Sort();
            return string.Join(",", sorted);
        }

        private static ItemDefinition RequireItem(string itemId)
        {
            ItemDefinition def = ItemCatalog.Get(itemId);
            Assert.IsNotNull(def, "Expected real ItemCatalog entry missing: " + itemId);
            return def;
        }

        private static List<ServerStarterSeed> ParseServerStarterSeeds(string serverMarketJs)
        {
            int marker = serverMarketJs.IndexOf("const STARTER_LISTINGS", StringComparison.Ordinal);
            Assert.GreaterOrEqual(marker, 0, "Server/global_market.mjs missing STARTER_LISTINGS constant.");
            int arrayStart = serverMarketJs.IndexOf('[', marker);
            int arrayEnd = serverMarketJs.IndexOf("]);", arrayStart, StringComparison.Ordinal);
            Assert.Greater(arrayEnd, arrayStart, "Server/global_market.mjs STARTER_LISTINGS closing ']);' not found.");
            string slice = serverMarketJs.Substring(arrayStart, arrayEnd - arrayStart + 1);

            var list = new List<ServerStarterSeed>();
            foreach (Match m in StarterSeedEntryRx.Matches(slice))
            {
                list.Add(new ServerStarterSeed
                {
                    Id = m.Groups["id"].Value,
                    ItemId = m.Groups["itemId"].Value,
                    Category = m.Groups["category"].Value,
                    EquipSlot = m.Groups["equipSlot"].Success ? m.Groups["equipSlot"].Value : string.Empty,
                    RarityTier = m.Groups["rarityTier"].Success ? int.Parse(m.Groups["rarityTier"].Value, CultureInfo.InvariantCulture) : 0,
                    RequiredLevel = m.Groups["requiredLevel"].Success ? int.Parse(m.Groups["requiredLevel"].Value, CultureInfo.InvariantCulture) : 0,
                    Quality = int.Parse(m.Groups["quality"].Value, CultureInfo.InvariantCulture),
                    Quantity = int.Parse(m.Groups["quantity"].Value, CultureInfo.InvariantCulture),
                    UnitPriceSob = int.Parse(m.Groups["price"].Value, CultureInfo.InvariantCulture)
                });
            }

            return list;
        }

        [Test]
        public void GlobalMarketRules_FeeBoundariesTotalAndNetProceedsOverflowClamping()
        {
            Assert.AreEqual(0.05f, GlobalMarketRules.TaxRate, 0.0001f);
            Assert.AreEqual(30, GlobalMarketRules.MaxActiveListingsPerAccount);
            Assert.AreEqual(9999, GlobalMarketRules.MaxQuantityPerListing);
            Assert.AreEqual(99999999, GlobalMarketRules.MaxUnitPriceSob);
            Assert.AreEqual(7L * 24L * 60L * 60L * 1000L, GlobalMarketRules.DefaultExpiryMs);
            Assert.AreEqual("npc_global_exchange", GlobalMarketRules.NpcSellerId);

            // Fee boundaries requested: 0, 19, 20, 100, 1000, 999999 (+ negatives/adjacent edges).
            Assert.AreEqual(0, GlobalMarketRules.ComputeFeeSob(-100L));
            Assert.AreEqual(0, GlobalMarketRules.ComputeFeeSob(0L));
            Assert.AreEqual(0, GlobalMarketRules.ComputeFeeSob(1L));
            Assert.AreEqual(0, GlobalMarketRules.ComputeFeeSob(19L));
            Assert.AreEqual(1, GlobalMarketRules.ComputeFeeSob(20L));
            Assert.AreEqual(1, GlobalMarketRules.ComputeFeeSob(21L));
            Assert.AreEqual(1, GlobalMarketRules.ComputeFeeSob(39L));
            Assert.AreEqual(2, GlobalMarketRules.ComputeFeeSob(40L));
            Assert.AreEqual(5, GlobalMarketRules.ComputeFeeSob(100L));
            Assert.AreEqual(50, GlobalMarketRules.ComputeFeeSob(1000L));
            Assert.AreEqual(49999, GlobalMarketRules.ComputeFeeSob(999999L));
            Assert.AreEqual(int.MaxValue, GlobalMarketRules.ComputeFeeSob(long.MaxValue));

            // Total computation avoids 32-bit overflow and clamps invalid/extreme inputs.
            Assert.AreEqual(0L, GlobalMarketRules.ComputeTotalSob(0, 10));
            Assert.AreEqual(0L, GlobalMarketRules.ComputeTotalSob(100, 0));
            Assert.AreEqual(0L, GlobalMarketRules.ComputeTotalSob(-10, 5));
            Assert.AreEqual(0L, GlobalMarketRules.ComputeTotalSob(10, -5));
            Assert.AreEqual(500L, GlobalMarketRules.ComputeTotalSob(100, 5));
            long maxValidTotal = (long)GlobalMarketRules.MaxUnitPriceSob * GlobalMarketRules.MaxQuantityPerListing;
            Assert.AreEqual(maxValidTotal, GlobalMarketRules.ComputeTotalSob(GlobalMarketRules.MaxUnitPriceSob, GlobalMarketRules.MaxQuantityPerListing));
            Assert.AreEqual((long)int.MaxValue * int.MaxValue, GlobalMarketRules.ComputeTotalSob(int.MaxValue, int.MaxValue));

            // Net proceeds boundaries and clamping to int.MaxValue.
            Assert.AreEqual(0, GlobalMarketRules.ComputeNetProceedsSob(-50L));
            Assert.AreEqual(0, GlobalMarketRules.ComputeNetProceedsSob(0L));
            Assert.AreEqual(19, GlobalMarketRules.ComputeNetProceedsSob(19L));
            Assert.AreEqual(19, GlobalMarketRules.ComputeNetProceedsSob(20L));
            Assert.AreEqual(95, GlobalMarketRules.ComputeNetProceedsSob(100L));
            Assert.AreEqual(950, GlobalMarketRules.ComputeNetProceedsSob(1000L));
            Assert.AreEqual(950000, GlobalMarketRules.ComputeNetProceedsSob(999999L));
            Assert.AreEqual(int.MaxValue, GlobalMarketRules.ComputeNetProceedsSob((long)int.MaxValue * 10L));
            Assert.AreEqual(int.MaxValue, GlobalMarketRules.ComputeNetProceedsSob(long.MaxValue));

            long[] conservedTotals = { 1L, 19L, 20L, 100L, 1000L, 999999L };
            for (int i = 0; i < conservedTotals.Length; i++)
            {
                long t = conservedTotals[i];
                Assert.AreEqual(t, (long)GlobalMarketRules.ComputeFeeSob(t) + GlobalMarketRules.ComputeNetProceedsSob(t),
                    "fee + net must equal total for " + t);
            }

            // Server enum mapping roundtrips and quality clamping.
            foreach (MarketCategory cat in Enum.GetValues(typeof(MarketCategory)))
            {
                string slug = GlobalMarketRules.ToServerCategory(cat);
                Assert.AreEqual(cat, GlobalMarketRules.ParseServerCategory(slug), "Category roundtrip failed for " + slug);
            }

            foreach (MarketSortMode sort in Enum.GetValues(typeof(MarketSortMode)))
            {
                string slug = GlobalMarketRules.ToServerSort(sort);
                Assert.AreEqual(sort, GlobalMarketRules.ParseServerSort(slug), "Sort roundtrip failed for " + slug);
            }

            foreach (MarketListingStatus status in Enum.GetValues(typeof(MarketListingStatus)))
            {
                string slug = GlobalMarketRules.ToServerStatus(status);
                Assert.AreEqual(status, GlobalMarketRules.ParseServerStatus(slug), "Status roundtrip failed for " + slug);
            }

            foreach (MarketMailboxKind kind in Enum.GetValues(typeof(MarketMailboxKind)))
            {
                string slug = GlobalMarketRules.ToServerMailboxKind(kind);
                Assert.AreEqual(kind, GlobalMarketRules.ParseMailboxKind(slug), "MailboxKind roundtrip failed for " + slug);
            }

            Assert.AreEqual(ItemQuality.Normal, GlobalMarketRules.ClampQuality(-5));
            Assert.AreEqual(ItemQuality.Normal, GlobalMarketRules.ClampQuality(0));
            Assert.AreEqual(ItemQuality.Silver, GlobalMarketRules.ClampQuality(1));
            Assert.AreEqual(ItemQuality.Gold, GlobalMarketRules.ClampQuality(2));
            Assert.AreEqual(ItemQuality.Cosmic, GlobalMarketRules.ClampQuality(3));
            Assert.AreEqual(ItemQuality.Cosmic, GlobalMarketRules.ClampQuality(99));
        }

        [Test]
        public void GlobalMarketRules_ClassifyItem_MapsAllItemFamiliesAccurately()
        {
            Assert.AreEqual(MarketCategory.Other, GlobalMarketRules.ClassifyItem(null));

            // Potions (consumables excluding warp fuel).
            Assert.AreEqual(MarketCategory.Potions, GlobalMarketRules.ClassifyItem(RequireItem("pot_heal")));
            Assert.AreEqual(MarketCategory.Potions, GlobalMarketRules.ClassifyItem(RequireItem("pot_mana")));
            Assert.AreEqual(MarketCategory.Potions, GlobalMarketRules.ClassifyItem(RequireItem("pot_heal_t2")));
            Assert.AreEqual(MarketCategory.Potions, GlobalMarketRules.ClassifyItem(RequireItem("item_medkit")));

            // Ores & dual-storage resources -> Minerals.
            Assert.AreEqual(MarketCategory.Minerals, GlobalMarketRules.ClassifyItem(RequireItem("ore_iron")));
            Assert.AreEqual(MarketCategory.Minerals, GlobalMarketRules.ClassifyItem(RequireItem("ore_crystal")));
            Assert.AreEqual(MarketCategory.Minerals, GlobalMarketRules.ClassifyItem(RequireItem("ore_meteor")));
            Assert.AreEqual(MarketCategory.Minerals, GlobalMarketRules.ClassifyItem(RequireItem("res_metals")));
            Assert.AreEqual(MarketCategory.Minerals, GlobalMarketRules.ClassifyItem(RequireItem("res_organic")));
            Assert.AreEqual(MarketCategory.Minerals, GlobalMarketRules.ClassifyItem(RequireItem("res_minerals")));

            // Gems (all 36 official gems across 6 families x 6 tiers).
            Assert.AreEqual(MarketCategory.Gems, GlobalMarketRules.ClassifyItem(RequireItem("gem_rubi_t1")));
            Assert.AreEqual(MarketCategory.Gems, GlobalMarketRules.ClassifyItem(RequireItem("gem_safira_t1")));
            Assert.AreEqual(MarketCategory.Gems, GlobalMarketRules.ClassifyItem(RequireItem("gem_diamante_t1")));
            int checkedGems = 0;
            for (int tier = 1; tier <= GemSocketCatalog.TierCount; tier++)
            {
                IReadOnlyList<string> ids = GemSocketCatalog.GetAllGemIdsForTier(tier);
                for (int i = 0; i < ids.Count; i++)
                {
                    Assert.AreEqual(MarketCategory.Gems, GlobalMarketRules.ClassifyItem(RequireItem(ids[i])),
                        "Gem did not classify as Gems: " + ids[i]);
                    checkedGems++;
                }
            }

            Assert.AreEqual(GemSocketCatalog.TotalGemCount, checkedGems);

            // Equipment.
            Assert.AreEqual(MarketCategory.Equipment, GlobalMarketRules.ClassifyItem(RequireItem("eq_sword_iron")));
            Assert.AreEqual(MarketCategory.Equipment, GlobalMarketRules.ClassifyItem(RequireItem("eq_plasmablade")));
            Assert.AreEqual(MarketCategory.Equipment, GlobalMarketRules.ClassifyItem(RequireItem("eq_shield_aegis")));

            // Food and Drinks -> Food.
            Assert.AreEqual(MarketCategory.Food, GlobalMarketRules.ClassifyItem(RequireItem("food_travel_ration")));
            Assert.AreEqual(MarketCategory.Food, GlobalMarketRules.ClassifyItem(RequireItem("food_atk_steak")));
            Assert.AreEqual(MarketCategory.Food, GlobalMarketRules.ClassifyItem(RequireItem("drink_purified_water")));
            Assert.AreEqual(MarketCategory.Food, GlobalMarketRules.ClassifyItem(RequireItem("drink_starfruit_juice")));

            // Blueprints, ShipParts, and warp fuel -> Blueprints.
            Assert.AreEqual(MarketCategory.Blueprints, GlobalMarketRules.ClassifyItem(RequireItem("bp_ship_wpn_heavy_torpedo")));
            Assert.AreEqual(MarketCategory.Blueprints, GlobalMarketRules.ClassifyItem(RequireItem("ship_wpn_twin_laser")));
            Assert.AreEqual(MarketCategory.Blueprints, GlobalMarketRules.ClassifyItem(RequireItem("item_warp_fuel")));

            // Materials (monster drops, seeds, crops, animal products).
            Assert.AreEqual(MarketCategory.Materials, GlobalMarketRules.ClassifyItem(RequireItem("drop_slime")));
            Assert.AreEqual(MarketCategory.Materials, GlobalMarketRules.ClassifyItem(RequireItem("drop_magma")));
            Assert.AreEqual(MarketCategory.Materials, GlobalMarketRules.ClassifyItem(RequireItem("drop_void")));
            Assert.AreEqual(MarketCategory.Materials, GlobalMarketRules.ClassifyItem(RequireItem("seed_turnip")));
            Assert.AreEqual(MarketCategory.Materials, GlobalMarketRules.ClassifyItem(RequireItem("crop_turnip")));
            Assert.AreEqual(MarketCategory.Materials, GlobalMarketRules.ClassifyItem(RequireItem("prod_milk")));

            // Historical fragments/ore-relics -> Other; Equipment relic stays Equipment (blocked by CanListOnMarket).
            Assert.AreEqual(MarketCategory.Other, GlobalMarketRules.ClassifyItem(RequireItem("frag_01_materia")));
            Assert.AreEqual(MarketCategory.Equipment, GlobalMarketRules.ClassifyItem(RequireItem("relic_dimensional_ring")));
            Assert.AreEqual(MarketCategory.Other, GlobalMarketRules.ClassifyItem(
                new ItemDefinition { Id = "relic_ore_sample", Category = ItemCategory.Ore, IsStoryBound = true }));
        }

        [Test]
        public void GlobalMarketRules_CanListOnMarket_BlocksHistoricalPetsBackpacks_AllowsTradableAndBossUnique()
        {
            string reasonKey;

            // Null / blank / unknown IDs rejected.
            Assert.IsFalse(GlobalMarketRules.CanListOnMarket((ItemDefinition)null, out reasonKey));
            Assert.AreEqual("market.err.invalid_item", reasonKey);
            Assert.IsFalse(GlobalMarketRules.CanListOnMarket(new ItemDefinition { Id = "   " }, out reasonKey));
            Assert.AreEqual("market.err.invalid_item", reasonKey);
            Assert.IsFalse(GlobalMarketRules.CanListOnMarket("", out reasonKey));
            Assert.AreEqual("market.err.invalid_item", reasonKey);
            Assert.IsFalse(GlobalMarketRules.CanListOnMarket("item_does_not_exist_999", out reasonKey));
            Assert.AreEqual("market.err.invalid_item", reasonKey);

            // Historical items blocked (frag_01 bare ID, frag_01_materia..frag_07, Espada do Destino, Destiny crystals, relics/keys).
            Assert.IsFalse(GlobalMarketRules.CanListOnMarket("frag_01", out reasonKey));
            Assert.IsFalse(GlobalMarketRules.CanListOnMarket(
                new ItemDefinition { Id = "frag_01", Name = "Fragmento 1", Category = ItemCategory.Ore, IsStoryBound = true, BasePrice = 1000 },
                out reasonKey));
            Assert.AreEqual("market.err.historical_or_pet", reasonKey);

            string[] fragIds =
            {
                "frag_01_materia",
                "frag_02_vida",
                "frag_03_energia",
                "frag_04_mente",
                "frag_05_tempo",
                "frag_06_espaco",
                "frag_07_convergencia"
            };
            for (int i = 0; i < fragIds.Length; i++)
            {
                Assert.IsFalse(GlobalMarketRules.CanListOnMarket(RequireItem(fragIds[i]), out reasonKey),
                    "Historical fragment must be blocked: " + fragIds[i]);
                Assert.AreEqual("market.err.historical_or_pet", reasonKey);
            }

            Assert.IsFalse(GlobalMarketRules.CanListOnMarket(RequireItem("wpn_espada_do_destino"), out reasonKey));
            Assert.AreEqual("market.err.historical_or_pet", reasonKey);

            foreach (string histId in HistoricalItemRules.FixedHistoricalIds)
            {
                ItemDefinition histDef = ItemCatalog.Get(histId);
                if (histDef == null) continue;
                Assert.IsFalse(GlobalMarketRules.CanListOnMarket(histDef, out reasonKey),
                    "Historical item must be blocked: " + histId);
                Assert.AreEqual("market.err.historical_or_pet", reasonKey);
            }

            int destinyCrystalCount = 0;
            foreach (DestinyCrystalDefinition crystal in DestinyCrystalCatalog.All)
            {
                ItemDefinition crystalDef = ItemCatalog.Get(crystal.CrystalId);
                Assert.IsNotNull(crystalDef, "Destiny crystal missing from ItemCatalog: " + crystal.CrystalId);
                Assert.IsFalse(GlobalMarketRules.CanListOnMarket(crystalDef, out reasonKey),
                    "Destiny crystal must be blocked: " + crystal.CrystalId);
                Assert.AreEqual("market.err.historical_or_pet", reasonKey);
                destinyCrystalCount++;
            }

            Assert.AreEqual(DestinyCrystalCatalog.TotalCrystals, destinyCrystalCount);

            // Pets blocked (starter pets + every EquipSlot.Pet in ItemCatalog).
            string[] starterPets = { "pet_partoralemao", "pet_pug", "pet_roundrover", "pet_spacesgip" };
            for (int i = 0; i < starterPets.Length; i++)
            {
                ItemDefinition petDef = RequireItem(starterPets[i]);
                Assert.AreEqual(EquipmentSlot.Pet, petDef.EquipSlot);
                Assert.IsFalse(GlobalMarketRules.CanListOnMarket(petDef, out reasonKey),
                    "Starter pet must be blocked: " + starterPets[i]);
                Assert.AreEqual("market.err.historical_or_pet", reasonKey);
            }

            int petCount = 0;
            foreach (ItemDefinition def in ItemCatalog.All)
            {
                if (def.EquipSlot != EquipmentSlot.Pet) continue;
                petCount++;
                Assert.IsFalse(GlobalMarketRules.CanListOnMarket(def, out reasonKey),
                    "Pet must be blocked from market: " + def.Id);
                Assert.AreEqual("market.err.historical_or_pet", reasonKey);
            }

            Assert.GreaterOrEqual(petCount, 4, "Expected starter Pets registered in ItemCatalog.");

            // Medical backpacks blocked (eq_backpack_t1..t3 + synthetic EquipSlot.Backpack).
            string[] backpacks = { "eq_backpack_t1", "eq_backpack_t2", "eq_backpack_t3" };
            for (int i = 0; i < backpacks.Length; i++)
            {
                Assert.IsFalse(GlobalMarketRules.CanListOnMarket(RequireItem(backpacks[i]), out reasonKey),
                    "Backpack must be blocked: " + backpacks[i]);
                Assert.AreEqual("market.err.backpack_bound", reasonKey);
            }

            Assert.IsFalse(GlobalMarketRules.CanListOnMarket(
                new ItemDefinition { Id = "eq_test_backpack", EquipSlot = EquipmentSlot.Backpack, Category = ItemCategory.Equipment, BasePrice = 100 },
                out reasonKey));
            Assert.AreEqual("market.err.backpack_bound", reasonKey);

            // Allowed tradable items across all tradable categories.
            string[] allowedIds =
            {
                "pot_heal", "pot_mana", "pot_heal_t2",
                "ore_iron", "ore_crystal", "ore_meteor",
                "res_metals", "res_organic", "res_minerals",
                "gem_rubi_t1", "gem_safira_t1", "gem_diamante_t1",
                "food_travel_ration", "drink_purified_water",
                "bp_ship_wpn_heavy_torpedo", "item_warp_fuel",
                "eq_sword_iron", "eq_shield_aegis",
                "drop_slime", "crop_turnip"
            };
            for (int i = 0; i < allowedIds.Length; i++)
            {
                Assert.IsTrue(GlobalMarketRules.CanListOnMarket(RequireItem(allowedIds[i]), out reasonKey),
                    "Tradable item must be allowed on market: " + allowedIds[i]);
                Assert.AreEqual(string.Empty, reasonKey);
            }

            // BossUnique drops MUST be allowed on the player Global Market.
            int bossUniqueCount = 0;
            foreach (ItemDefinition def in ItemCatalog.All)
            {
                if (!def.IsBossUnique) continue;
                bossUniqueCount++;
                Assert.IsTrue(GlobalMarketRules.CanListOnMarket(def, out reasonKey),
                    "BossUnique item must be allowed on player market: " + def.Id);
                Assert.AreEqual(string.Empty, reasonKey);
            }

            Assert.Greater(bossUniqueCount, 0, "Expected BossUnique items registered in ItemCatalog.");
        }

        [Test]
        public void GlobalMarketRules_DualStorageResourceId_And_SuggestedUnitPricePrecedence()
        {
            Assert.IsTrue(GlobalMarketRules.IsDualStorageResourceId("res_metals"));
            Assert.IsTrue(GlobalMarketRules.IsDualStorageResourceId("res_organic"));
            Assert.IsTrue(GlobalMarketRules.IsDualStorageResourceId("res_minerals"));
            Assert.IsTrue(GlobalMarketRules.IsDualStorageResourceId("RES_METALS"));
            Assert.IsFalse(GlobalMarketRules.IsDualStorageResourceId(null));
            Assert.IsFalse(GlobalMarketRules.IsDualStorageResourceId(""));
            Assert.IsFalse(GlobalMarketRules.IsDualStorageResourceId("ore_iron"));
            Assert.IsFalse(GlobalMarketRules.IsDualStorageResourceId("pot_heal"));
            Assert.IsFalse(GlobalMarketRules.IsDualStorageResourceId("res_gold"));
            Assert.IsFalse(GlobalMarketRules.IsDualStorageResourceId("res_metals_extra"));

            ItemDefinition potion = new ItemDefinition { Id = "test_pot", BasePrice = 100 };

            // Precedence 1: AvgPrice wins over ActiveLowest and BasePrice * QualityMultiplier.
            var fullStats = new MarketItemPriceStats { ItemId = "test_pot", AvgPrice = 240, ActiveLowest = 180 };
            Assert.AreEqual(240, GlobalMarketRules.ComputeSuggestedUnitPrice(potion, ItemQuality.Cosmic, fullStats));
            Assert.AreEqual(GlobalMarketRules.MaxUnitPriceSob, GlobalMarketRules.ComputeSuggestedUnitPrice(
                potion, ItemQuality.Normal, new MarketItemPriceStats { AvgPrice = GlobalMarketRules.MaxUnitPriceSob + 500 }));

            // Precedence 2: ActiveLowest wins when AvgPrice <= 0.
            var lowestOnly = new MarketItemPriceStats { ItemId = "test_pot", AvgPrice = 0, ActiveLowest = 155 };
            Assert.AreEqual(155, GlobalMarketRules.ComputeSuggestedUnitPrice(potion, ItemQuality.Gold, lowestOnly));
            Assert.AreEqual(GlobalMarketRules.MaxUnitPriceSob, GlobalMarketRules.ComputeSuggestedUnitPrice(
                potion, ItemQuality.Normal, new MarketItemPriceStats { AvgPrice = 0, ActiveLowest = GlobalMarketRules.MaxUnitPriceSob + 99 }));

            // Precedence 3: BasePrice * QualityPriceMultiplier fallback when stats are null or zero.
            var emptyStats = new MarketItemPriceStats { ItemId = "test_pot", AvgPrice = 0, ActiveLowest = 0 };
            Assert.AreEqual(100, GlobalMarketRules.ComputeSuggestedUnitPrice(potion, ItemQuality.Normal, null));
            Assert.AreEqual(125, GlobalMarketRules.ComputeSuggestedUnitPrice(potion, ItemQuality.Silver, emptyStats));
            Assert.AreEqual(160, GlobalMarketRules.ComputeSuggestedUnitPrice(potion, ItemQuality.Gold, null));
            Assert.AreEqual(220, GlobalMarketRules.ComputeSuggestedUnitPrice(potion, ItemQuality.Cosmic, emptyStats));

            // Null/zero base price floors at 1 SOB.
            Assert.AreEqual(1, GlobalMarketRules.ComputeSuggestedUnitPrice(null, ItemQuality.Normal, null));
            Assert.AreEqual(1, GlobalMarketRules.ComputeSuggestedUnitPrice(new ItemDefinition { Id = "zero", BasePrice = 0 }, ItemQuality.Normal, null));
        }

        [Test]
        public void GlobalMarketRules_FilterAndSort_FiltersActiveCategorySearchSortAndPagination()
        {
            var listings = new List<MarketListing>
            {
                new MarketListing { Id = "a", ItemId = "pot_heal", ItemName = "Pocao de Vida", SellerName = "Alba", Category = "potions", UnitPriceSob = 50, RemainingQty = 5, Quantity = 5, Status = "active", CreatedAtMs = 1000L },
                new MarketListing { Id = "b", ItemId = "pot_mana", ItemName = "Pocao de Mana", SellerName = "Vega", Category = "potions", UnitPriceSob = 30, RemainingQty = 3, Quantity = 3, Status = "active", CreatedAtMs = 3000L },
                new MarketListing { Id = "c", ItemId = "ore_iron", ItemName = "Minerio de Ferro", SellerName = "Orion", Category = "minerals", UnitPriceSob = 90, RemainingQty = 10, Quantity = 10, Status = "active", CreatedAtMs = 2000L },
                new MarketListing { Id = "d", ItemId = "pot_heal_t2", ItemName = "Pocao Refinada", SellerName = "Lyra", Category = "potions", UnitPriceSob = 10, RemainingQty = 4, Quantity = 4, Status = "sold", CreatedAtMs = 4000L },
                new MarketListing { Id = "e", ItemId = "pot_heal", ItemName = "Pocao Cancelada", SellerName = "Sol", Category = "potions", UnitPriceSob = 5, RemainingQty = 2, Quantity = 2, Status = "cancelled", CreatedAtMs = 5000L },
                new MarketListing { Id = "f", ItemId = "ore_meteor", ItemName = "Meteoro Expirado", SellerName = "Sol", Category = "minerals", UnitPriceSob = 1, RemainingQty = 1, Quantity = 1, Status = "expired", CreatedAtMs = 6000L },
                new MarketListing { Id = "g", ItemId = "gem_rubi_t1", ItemName = "Gema Esgotada", SellerName = "Sol", Category = "gems", UnitPriceSob = 2, RemainingQty = 0, Quantity = 1, Status = "active", CreatedAtMs = 7000L },
                new MarketListing { Id = "h", ItemId = "ore_crystal", ItemName = "Custom Alias", SellerName = "Kael", Category = "minerals", UnitPriceSob = 75, RemainingQty = 2, Quantity = 2, Status = "active", CreatedAtMs = 2500L }
            };

            // Null safety.
            Assert.AreEqual(0, GlobalMarketRules.FilterAndSort(null, null).Count);

            // Default excludes Sold, Cancelled, Expired, and Active with RemainingQty == 0.
            List<MarketListing> priceAsc = GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Sort = MarketSortMode.PriceAsc });
            CollectionAssert.AreEqual(new[] { "b", "a", "h", "c" }, IdsOf(priceAsc));

            List<MarketListing> priceDesc = GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Sort = MarketSortMode.PriceDesc });
            CollectionAssert.AreEqual(new[] { "c", "h", "a", "b" }, IdsOf(priceDesc));

            List<MarketListing> newest = GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Sort = MarketSortMode.Newest });
            CollectionAssert.AreEqual(new[] { "b", "h", "c", "a" }, IdsOf(newest));

            // IncludeInactive surfaces all 8 entries.
            List<MarketListing> withInactive = GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { IncludeInactive = true, Sort = MarketSortMode.Newest });
            Assert.AreEqual(8, withInactive.Count);
            Assert.AreEqual("g", withInactive[0].Id);

            // Category filter.
            List<MarketListing> potionsOnly = GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Category = MarketCategory.Potions, Sort = MarketSortMode.PriceAsc });
            CollectionAssert.AreEqual(new[] { "b", "a" }, IdsOf(potionsOnly));

            List<MarketListing> mineralsOnly = GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Category = MarketCategory.Minerals, Sort = MarketSortMode.PriceAsc });
            CollectionAssert.AreEqual(new[] { "h", "c" }, IdsOf(mineralsOnly));

            // Search by item name, item id, seller name, and ItemCatalog fallback name.
            CollectionAssert.AreEqual(new[] { "a" }, IdsOf(GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Search = "  VIDA " })));
            CollectionAssert.AreEqual(new[] { "b" }, IdsOf(GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Search = "pot_mana" })));
            CollectionAssert.AreEqual(new[] { "c" }, IdsOf(GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Search = "orion" })));
            CollectionAssert.AreEqual(new[] { "h" }, IdsOf(GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Search = "Aether" })));
            Assert.AreEqual(0, GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Search = "no_such_listing_xyz" }).Count);

            // Pagination.
            CollectionAssert.AreEqual(new[] { "a", "h" }, IdsOf(GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Sort = MarketSortMode.PriceAsc, Offset = 1, Limit = 2 })));
            Assert.AreEqual(0, GlobalMarketRules.FilterAndSort(listings, new MarketFilterQuery { Offset = 99, Limit = 10 }).Count);

            // DTO helper properties sanity.
            Assert.AreEqual(250L, listings[0].TotalPriceSob);
            Assert.IsFalse(listings[6].IsActive);
            Assert.AreEqual(MarketListingStatus.Sold, listings[3].StatusEnum);
            Assert.AreEqual(MarketListingStatus.Cancelled, listings[4].StatusEnum);
            Assert.AreEqual(MarketListingStatus.Expired, listings[5].StatusEnum);
        }

        private static string[] IdsOf(List<MarketListing> listings)
        {
            var ids = new string[listings.Count];
            for (int i = 0; i < listings.Count; i++) ids[i] = listings[i].Id;
            return ids;
        }

        [Test]
        public void GlobalMarketRules_BuildCompactItemMetaJsonAndPaginationConstants()
        {
            // 1) Pagination and MetaJson constants.
            Assert.AreEqual(50, GlobalMarketRules.DefaultPageSize);
            Assert.AreEqual(100, GlobalMarketRules.MaxPageSize);
            Assert.AreEqual(2048, GlobalMarketRules.MaxMetaJsonLength);

            // 2) HotDealsOnly filtering (uses active peer pool; inactive row at 10 SOB must not poison peer avg).
            var dealPool = new List<MarketListing>
            {
                new MarketListing { Id = "ore_p1", ItemId = "ore_iron", Category = "minerals", UnitPriceSob = 200, Quantity = 1, RemainingQty = 1, Status = "active", CreatedAtMs = 1000L },
                new MarketListing { Id = "ore_p2", ItemId = "ore_iron", Category = "minerals", UnitPriceSob = 200, Quantity = 1, RemainingQty = 1, Status = "active", CreatedAtMs = 1001L },
                new MarketListing { Id = "ore_p3", ItemId = "ore_iron", Category = "minerals", UnitPriceSob = 200, Quantity = 1, RemainingQty = 1, Status = "active", CreatedAtMs = 1002L },
                new MarketListing { Id = "ore_hot", ItemId = "ore_iron", Category = "minerals", UnitPriceSob = 160, Quantity = 1, RemainingQty = 1, Status = "active", CreatedAtMs = 1003L },
                new MarketListing { Id = "ore_sold_low", ItemId = "ore_iron", Category = "minerals", UnitPriceSob = 10, Quantity = 1, RemainingQty = 1, Status = "sold", CreatedAtMs = 1004L },
                new MarketListing { Id = "pot_p1", ItemId = "pot_heal", Category = "potions", UnitPriceSob = 100, Quantity = 1, RemainingQty = 1, Status = "active", CreatedAtMs = 2000L },
                new MarketListing { Id = "pot_p2", ItemId = "pot_heal", Category = "potions", UnitPriceSob = 100, Quantity = 1, RemainingQty = 1, Status = "active", CreatedAtMs = 2001L },
                new MarketListing { Id = "pot_good", ItemId = "pot_heal", Category = "potions", UnitPriceSob = 90, Quantity = 1, RemainingQty = 1, Status = "active", CreatedAtMs = 2002L }
            };
            List<MarketListing> hotDeals = GlobalMarketRules.FilterAndSort(dealPool, new MarketFilterQuery
            {
                HotDealsOnly = true,
                Sort = MarketSortMode.PriceAsc
            });
            CollectionAssert.AreEqual(new[] { "ore_hot" }, IdsOf(hotDeals));

            // 3) FilterAndSort limit clamping (Limit = 500 -> capped at MaxPageSize = 100; <= 0 -> DefaultPageSize = 50).
            var many = new List<MarketListing>(120);
            for (int i = 0; i < 120; i++)
            {
                many.Add(new MarketListing
                {
                    Id = "pg_" + i.ToString("D3", CultureInfo.InvariantCulture),
                    ItemId = "ore_iron",
                    Category = "minerals",
                    UnitPriceSob = 100 + i,
                    Quantity = 1,
                    RemainingQty = 1,
                    Status = "active",
                    CreatedAtMs = 1000L + i
                });
            }

            Assert.AreEqual(100, GlobalMarketRules.FilterAndSort(many, new MarketFilterQuery { Limit = 500 }).Count);
            Assert.AreEqual(50, GlobalMarketRules.FilterAndSort(many, new MarketFilterQuery { Limit = 0 }).Count);
            Assert.AreEqual(50, GlobalMarketRules.FilterAndSort(many, new MarketFilterQuery { Limit = -5 }).Count);
            Assert.AreEqual(40, GlobalMarketRules.FilterAndSort(many, new MarketFilterQuery { Offset = 80, Limit = 500 }).Count);

            // 4) BuildCompactItemMetaJson on null, zero-stat item, and NaN/Infinity floats.
            Assert.AreEqual("{}", GlobalMarketRules.BuildCompactItemMetaJson(null));
            Assert.AreEqual("{}", GlobalMarketRules.BuildCompactItemMetaJson(new ItemDefinition
            {
                Id = "zero_stat",
                RarityTier = (EquipmentRarityTier)0,
                RequiredLevel = 0,
                Weight = 0f
            }));
            Assert.AreEqual("{}", GlobalMarketRules.BuildCompactItemMetaJson(new ItemDefinition
            {
                Id = "bad_floats",
                RarityTier = (EquipmentRarityTier)0,
                RequiredLevel = 0,
                Weight = float.NaN,
                BonusCritChance = float.PositiveInfinity,
                BonusHitChance = float.NegativeInfinity,
                ShipShieldBonus = float.NaN,
                ShipWarpSpeedBonus = float.PositiveInfinity
            }));

            // 5) Real catalog items: w1m_t2_sabre_foton and eq_t2_hv_colosso.
            string weaponJson = GlobalMarketRules.BuildCompactItemMetaJson(RequireItem("w1m_t2_sabre_foton"));
            Assert.LessOrEqual(weaponJson.Length, GlobalMarketRules.MaxMetaJsonLength);
            StringAssert.StartsWith("{", weaponJson);
            StringAssert.EndsWith("}", weaponJson);
            StringAssert.Contains("\"slot\":\"Weapon\"", weaponJson);
            StringAssert.Contains("\"atk\":", weaponJson);
            Assert.IsEmpty(FindForbiddenUnicodeInText(weaponJson, "weaponMetaJson"));
            AssertValidJsonObjectSyntax(weaponJson, "w1m_t2_sabre_foton");

            string armorJson = GlobalMarketRules.BuildCompactItemMetaJson(RequireItem("eq_t2_hv_colosso"));
            Assert.LessOrEqual(armorJson.Length, GlobalMarketRules.MaxMetaJsonLength);
            StringAssert.StartsWith("{", armorJson);
            StringAssert.EndsWith("}", armorJson);
            StringAssert.Contains("\"slot\":\"Armor\"", armorJson);
            StringAssert.Contains("\"def\":", armorJson);
            Assert.IsEmpty(FindForbiddenUnicodeInText(armorJson, "armorMetaJson"));
            AssertValidJsonObjectSyntax(armorJson, "eq_t2_hv_colosso");

            // 6) String escaping and oversized-field safety.
            string escapedJson = GlobalMarketRules.BuildCompactItemMetaJson(new ItemDefinition
            {
                Id = "esc_test",
                ArmorSetId = "a\"b\\c\nd\re\tf\bg\fh\u0001"
            });
            Assert.LessOrEqual(escapedJson.Length, GlobalMarketRules.MaxMetaJsonLength);
            StringAssert.Contains("a\\\"b\\\\c\\nd\\re\\tf\\bg\\fh\\u0001", escapedJson);
            for (int i = 0; i < escapedJson.Length; i++)
                Assert.GreaterOrEqual(escapedJson[i], (char)0x20, "Raw control character leaked in BuildCompactItemMetaJson.");
            AssertValidJsonObjectSyntax(escapedJson, "esc_test");

            string oversizedWithStat = GlobalMarketRules.BuildCompactItemMetaJson(new ItemDefinition
            {
                Id = "oversized_with_stat",
                BonusAtk = 15,
                ArmorSetId = new string('x', 3000)
            });
            Assert.LessOrEqual(oversizedWithStat.Length, GlobalMarketRules.MaxMetaJsonLength);
            StringAssert.Contains("\"atk\":15", oversizedWithStat);
            StringAssert.DoesNotContain("\"set\":", oversizedWithStat);
            AssertValidJsonObjectSyntax(oversizedWithStat, "oversized_with_stat");

            string oversizedOnly = GlobalMarketRules.BuildCompactItemMetaJson(new ItemDefinition
            {
                Id = "oversized_only",
                RarityTier = (EquipmentRarityTier)0,
                RequiredLevel = 0,
                Weight = 0f,
                ArmorSetId = new string('x', 3000)
            });
            Assert.AreEqual("{}", oversizedOnly);

            // 7) Starter seeds still default MetaJson to "{}".
            List<MarketListing> starter = GlobalMarketRules.CreateDefaultStarterListings(1767170000000L);
            for (int i = 0; i < starter.Count; i++)
                Assert.AreEqual("{}", starter[i].MetaJson, "Starter seed MetaJson must remain '{}': " + starter[i].Id);
        }

        private static void AssertValidJsonObjectSyntax(string json, string label)
        {
            Assert.IsTrue(json.Length >= 2 && json[0] == '{' && json[json.Length - 1] == '}',
                label + ": MetaJson must be a JSON object.");
            bool inStr = false;
            int braceDepth = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (inStr)
                {
                    if (ch == '\\')
                    {
                        Assert.Less(i + 1, json.Length, label + ": trailing backslash in JSON string.");
                        i++;
                        continue;
                    }

                    if (ch == '"')
                        inStr = false;
                    continue;
                }

                if (ch == '"') inStr = true;
                else if (ch == '{') braceDepth++;
                else if (ch == '}')
                {
                    braceDepth--;
                    Assert.GreaterOrEqual(braceDepth, 0, label + ": unmatched '}' in JSON.");
                }
            }

            Assert.IsFalse(inStr, label + ": unterminated JSON string.");
            Assert.AreEqual(0, braceDepth, label + ": unbalanced JSON braces.");
        }

        [Test]
        public void GlobalMarketRules_CreateDefaultStarterListings_MatchesCatalogAndServerSeed()
        {
            const long nowMs = 1767170000000L;
            List<MarketListing> starter = GlobalMarketRules.CreateDefaultStarterListings(nowMs);
            Assert.AreEqual(26, starter.Count, "Starter market must contain exactly 26 listings (14 original + 12 equipment).");

            string assetsRoot = ResolveGameAssetsRoot();
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var byId = new Dictionary<string, MarketListing>(StringComparer.Ordinal);
            int equipmentCount = 0;

            for (int i = 0; i < starter.Count; i++)
            {
                MarketListing item = starter[i];
                Assert.IsTrue(seenIds.Add(item.Id), "Duplicate starter listing ID: " + item.Id);
                byId[item.Id] = item;

                Assert.IsTrue(item.IsActive, "Starter listing must be active: " + item.Id);
                Assert.IsTrue(item.IsNpcListing, "Starter listing must belong to NPC seller: " + item.Id);
                Assert.AreEqual(GlobalMarketRules.NpcSellerId, item.SellerAccountId);
                Assert.Greater(item.Quantity, 0, "Quantity must be positive: " + item.Id);
                Assert.AreEqual(item.Quantity, item.RemainingQty, "RemainingQty must start equal to Quantity: " + item.Id);
                Assert.Greater(item.UnitPriceSob, 0, "UnitPriceSob must be positive: " + item.Id);
                Assert.Greater(item.ExpiresAtMs, item.CreatedAtMs, "ExpiresAtMs must exceed CreatedAtMs: " + item.Id);
                Assert.AreEqual("{}", item.MetaJson, "Starter MetaJson must default to empty object JSON: " + item.Id);

                ItemDefinition def = ItemCatalog.Get(item.ItemId);
                Assert.IsNotNull(def, "Starter listing itemId missing from ItemCatalog: " + item.ItemId);
                if (item.ItemId.StartsWith("gem_", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.IsTrue(GemSocketManager.IsGem(item.ItemId),
                        "Starter gem ID missing from GemSocketCatalog: " + item.ItemId);
                }

                if (string.Equals(item.Category, "equipment", StringComparison.OrdinalIgnoreCase))
                {
                    equipmentCount++;
                    Assert.AreEqual(EquipmentSlot.None == def.EquipSlot ? string.Empty : def.EquipSlot.ToString(),
                        item.EquipSlot, "Equipment starter EquipSlot mismatch for " + item.Id);
                    Assert.AreEqual((int)def.RarityTier, item.RarityTier,
                        "Equipment starter RarityTier mismatch for " + item.Id);
                    Assert.AreEqual(def.RequiredLevel, item.RequiredLevel,
                        "Equipment starter RequiredLevel mismatch for " + item.Id);
                    Assert.IsNotEmpty(item.EquipSlot, "Equipment starter EquipSlot must not be empty: " + item.Id);
                    Assert.Greater(item.RarityTier, 0, "Equipment starter RarityTier must be positive: " + item.Id);
                    Assert.Greater(item.RequiredLevel, 0, "Equipment starter RequiredLevel must be positive: " + item.Id);

                    string thumbRel = def.GetThumbnailResourcePath();
                    string thumbFull = Path.Combine(assetsRoot, "Resources", thumbRel.Replace('/', Path.DirectorySeparatorChar) + ".png");
                    Assert.IsTrue(File.Exists(thumbFull), "Starter equipment thumbnail missing on disk: " + item.Id + " -> " + thumbFull);
                }
                else
                {
                    Assert.AreEqual(string.Empty, item.EquipSlot, "Non-equipment starter EquipSlot must be empty: " + item.Id);
                    Assert.AreEqual(0, item.RarityTier, "Non-equipment starter RarityTier must be 0: " + item.Id);
                    Assert.AreEqual(0, item.RequiredLevel, "Non-equipment starter RequiredLevel must be 0: " + item.Id);
                }

                string reasonKey;
                Assert.IsTrue(GlobalMarketRules.CanListOnMarket(def, out reasonKey),
                    "Starter listing must pass CanListOnMarket: " + item.ItemId + " (" + reasonKey + ")");
            }

            Assert.AreEqual(12, equipmentCount, "Starter market must contain exactly 12 equipment listings (mkt_seed_15..26).");

            // Verify 1:1 parity against Server/global_market.mjs STARTER_LISTINGS (mkt_seed_01..26).
            string repoRoot = ResolveRepoRoot(assetsRoot);
            string serverMarketJs = ReadRepoText(repoRoot, "Server/global_market.mjs");
            List<ServerStarterSeed> serverSeeds = ParseServerStarterSeeds(serverMarketJs);
            Assert.AreEqual(26, serverSeeds.Count, "Server STARTER_LISTINGS must contain exactly 26 entries.");

            for (int i = 0; i < serverSeeds.Count; i++)
            {
                ServerStarterSeed s = serverSeeds[i];
                string expectedId = "mkt_seed_" + (i + 1).ToString("D2", CultureInfo.InvariantCulture);
                Assert.AreEqual(expectedId, s.Id, "Unexpected server seed ID ordering at index " + i);

                Assert.IsTrue(byId.ContainsKey(s.Id), "C# starter listings missing server seed ID: " + s.Id);
                MarketListing c = byId[s.Id];
                Assert.AreEqual(s.ItemId, c.ItemId, "ItemId mismatch for " + s.Id);
                Assert.AreEqual(s.Category, c.Category, "Category mismatch for " + s.Id);
                Assert.AreEqual(s.EquipSlot, c.EquipSlot, "EquipSlot mismatch for " + s.Id);
                Assert.AreEqual(s.RarityTier, c.RarityTier, "RarityTier mismatch for " + s.Id);
                Assert.AreEqual(s.RequiredLevel, c.RequiredLevel, "RequiredLevel mismatch for " + s.Id);
                Assert.AreEqual(s.Quality, c.Quality, "Quality mismatch for " + s.Id);
                Assert.AreEqual(s.Quantity, c.Quantity, "Quantity mismatch for " + s.Id);
                Assert.AreEqual(s.UnitPriceSob, c.UnitPriceSob, "UnitPriceSob mismatch for " + s.Id);
            }
        }

        [Test]
        public void GlobalMarketRules_FullEquipmentCatalogSweep_AllNonBlockedEquipmentListableWithThumbnails()
        {
            ItemCatalog.EnsureAllSkillNecklacesLoaded();
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            int listableCount = 0;
            int skillNecklaceCount = 0;
            int bossUniqueEquipCount = 0;
            var slotCounts = new Dictionary<EquipmentSlot, int>();
            var listableFailures = new List<string>();
            var categoryFailures = new List<string>();
            var missingThumbs = new List<string>();
            var thumbExistsCache = new Dictionary<string, bool>(StringComparer.Ordinal);

            foreach (ItemDefinition def in ItemCatalog.All)
            {
                if (def == null || def.Category != ItemCategory.Equipment)
                    continue;

                if (def.EquipSlot == EquipmentSlot.Pet
                    || def.EquipSlot == EquipmentSlot.Backpack
                    || def.IsHistorical
                    || def.IsStoryBound
                    || HistoricalItemRules.IsProtected(def)
                    || string.Equals(def.Id, "eq_escudo_do_destino", StringComparison.OrdinalIgnoreCase))
                {
                    string blockedReason;
                    Assert.IsFalse(GlobalMarketRules.CanListOnMarket(def, out blockedReason),
                        "Blocked equipment item must not be listable: " + def.Id);
                    continue;
                }

                listableCount++;
                if (def.Id.StartsWith("neck_", StringComparison.OrdinalIgnoreCase))
                    skillNecklaceCount++;
                if (def.IsBossUnique)
                    bossUniqueEquipCount++;

                int prevCount;
                slotCounts.TryGetValue(def.EquipSlot, out prevCount);
                slotCounts[def.EquipSlot] = prevCount + 1;

                string reasonKey;
                if (!GlobalMarketRules.CanListOnMarket(def, out reasonKey) || !string.IsNullOrEmpty(reasonKey))
                {
                    listableFailures.Add(def.Id + " (slot=" + def.EquipSlot + ", reason=" + reasonKey + ")");
                }

                MarketCategory classified = GlobalMarketRules.ClassifyItem(def);
                if (classified != MarketCategory.Equipment)
                {
                    categoryFailures.Add(def.Id + " classified as " + classified);
                }

                string thumbRel = def.GetThumbnailResourcePath();
                bool exists;
                if (!thumbExistsCache.TryGetValue(thumbRel, out exists))
                {
                    string fullPng = Path.Combine(resourcesRoot, thumbRel.Replace('/', Path.DirectorySeparatorChar) + ".png");
                    exists = File.Exists(fullPng) && new FileInfo(fullPng).Length > 0L;
                    thumbExistsCache[thumbRel] = exists;
                }

                if (!exists)
                {
                    missingThumbs.Add(def.Id + " -> " + thumbRel + ".png");
                }
            }

            string blockedShieldReason;
            ItemDefinition destinyShield = ItemCatalog.Get("eq_escudo_do_destino");
            Assert.IsNotNull(destinyShield, "Expected eq_escudo_do_destino in ItemCatalog.");
            Assert.IsFalse(GlobalMarketRules.CanListOnMarket(destinyShield, out blockedShieldReason),
                "eq_escudo_do_destino must be blocked from listing on the Global Market.");
            Assert.AreEqual("market.err.historical_or_pet", blockedShieldReason);

            Assert.GreaterOrEqual(listableCount, 1978,
                "Expected at least 1,978 listable Equipment items after EnsureAllSkillNecklacesLoaded() (8 more wpn_leg_* protected).");
            Assert.Greater(skillNecklaceCount, 0, "Expected lazy neck_* skill necklaces registered and swept.");
            Assert.Greater(bossUniqueEquipCount, 0, "Expected BossUnique equipment items registered and swept.");

            EquipmentSlot[] expectedSlots =
            {
                EquipmentSlot.Weapon,
                EquipmentSlot.Shield,
                EquipmentSlot.Armor,
                EquipmentSlot.Headpiece,
                EquipmentSlot.Gloves,
                EquipmentSlot.LegShinKnee,
                EquipmentSlot.Feet,
                EquipmentSlot.Ring,
                EquipmentSlot.Necklace
            };
            for (int i = 0; i < expectedSlots.Length; i++)
            {
                int count;
                slotCounts.TryGetValue(expectedSlots[i], out count);
                Assert.Greater(count, 0, "Expected at least one listable item for EquipmentSlot." + expectedSlots[i]);
            }

            Assert.IsEmpty(listableFailures,
                "Equipment items rejected by CanListOnMarket (" + listableFailures.Count + "):\n"
                + string.Join("\n", listableFailures.GetRange(0, Math.Min(30, listableFailures.Count))));
            Assert.IsEmpty(categoryFailures,
                "Equipment items misclassified (" + categoryFailures.Count + "):\n"
                + string.Join("\n", categoryFailures.GetRange(0, Math.Min(30, categoryFailures.Count))));
            Assert.IsEmpty(missingThumbs,
                "Equipment items missing thumbnail PNG on disk (" + missingThumbs.Count + "):\n"
                + string.Join("\n", missingThumbs.GetRange(0, Math.Min(30, missingThumbs.Count))));
        }

        [Test]
        public void GlobalMarketRules_EquipSlotFilter_RoundtripMatchingFilteringAndCompactStats()
        {
            // 1) Server slug roundtrip + tolerant parsing.
            foreach (MarketEquipSlotFilter filter in Enum.GetValues(typeof(MarketEquipSlotFilter)))
            {
                string slug = GlobalMarketRules.ToServerSlotFilter(filter);
                Assert.AreEqual(filter, GlobalMarketRules.ParseServerSlotFilter(slug),
                    "Slot filter roundtrip failed for " + slug);
            }

            Assert.AreEqual(MarketEquipSlotFilter.All, GlobalMarketRules.ParseServerSlotFilter(null));
            Assert.AreEqual(MarketEquipSlotFilter.All, GlobalMarketRules.ParseServerSlotFilter(""));
            Assert.AreEqual(MarketEquipSlotFilter.All, GlobalMarketRules.ParseServerSlotFilter("unknown_slot"));
            Assert.AreEqual(MarketEquipSlotFilter.Weapons, GlobalMarketRules.ParseServerSlotFilter("  WEAPONS "));
            Assert.AreEqual(MarketEquipSlotFilter.Jewelry, GlobalMarketRules.ParseServerSlotFilter("JeWeLrY"));

            // 2) MatchesEquipSlotFilter truth table.
            Assert.IsTrue(GlobalMarketRules.MatchesEquipSlotFilter("", MarketEquipSlotFilter.All));
            Assert.IsTrue(GlobalMarketRules.MatchesEquipSlotFilter(null, MarketEquipSlotFilter.All));
            Assert.IsTrue(GlobalMarketRules.MatchesEquipSlotFilter("Weapon", MarketEquipSlotFilter.Weapons));
            Assert.IsTrue(GlobalMarketRules.MatchesEquipSlotFilter("HiddenWeapon", MarketEquipSlotFilter.Weapons));
            Assert.IsFalse(GlobalMarketRules.MatchesEquipSlotFilter("Shield", MarketEquipSlotFilter.Weapons));
            Assert.IsTrue(GlobalMarketRules.MatchesEquipSlotFilter("shield", MarketEquipSlotFilter.Shields));
            Assert.IsFalse(GlobalMarketRules.MatchesEquipSlotFilter("Armor", MarketEquipSlotFilter.Shields));
            Assert.IsTrue(GlobalMarketRules.MatchesEquipSlotFilter("Armor", MarketEquipSlotFilter.Armor));
            Assert.IsFalse(GlobalMarketRules.MatchesEquipSlotFilter("Headpiece", MarketEquipSlotFilter.Armor));

            string[] accessorySlots = { "Headpiece", "Gloves", "LegShinKnee", "Feet", "Forearm", "Arm" };
            for (int i = 0; i < accessorySlots.Length; i++)
            {
                Assert.IsTrue(GlobalMarketRules.MatchesEquipSlotFilter(accessorySlots[i], MarketEquipSlotFilter.Accessories),
                    accessorySlots[i] + " must match Accessories.");
                Assert.IsFalse(GlobalMarketRules.MatchesEquipSlotFilter(accessorySlots[i], MarketEquipSlotFilter.Jewelry),
                    accessorySlots[i] + " must not match Jewelry.");
            }

            Assert.IsTrue(GlobalMarketRules.MatchesEquipSlotFilter("Ring", MarketEquipSlotFilter.Jewelry));
            Assert.IsTrue(GlobalMarketRules.MatchesEquipSlotFilter("Necklace", MarketEquipSlotFilter.Jewelry));
            Assert.IsFalse(GlobalMarketRules.MatchesEquipSlotFilter("Weapon", MarketEquipSlotFilter.Jewelry));
            Assert.IsFalse(GlobalMarketRules.MatchesEquipSlotFilter("None", MarketEquipSlotFilter.Weapons));
            Assert.IsFalse(GlobalMarketRules.MatchesEquipSlotFilter("", MarketEquipSlotFilter.Armor));

            // 3) FilterAndSort slot filtering across the 26 starter listings.
            List<MarketListing> starter = GlobalMarketRules.CreateDefaultStarterListings(1767170000000L);
            Assert.AreEqual(12, GlobalMarketRules.FilterAndSort(starter, new MarketFilterQuery
            {
                Category = MarketCategory.Equipment,
                SlotFilter = MarketEquipSlotFilter.All
            }).Count);
            Assert.AreEqual(5, GlobalMarketRules.FilterAndSort(starter, new MarketFilterQuery
            {
                Category = MarketCategory.Equipment,
                SlotFilter = MarketEquipSlotFilter.Weapons
            }).Count);
            Assert.AreEqual(1, GlobalMarketRules.FilterAndSort(starter, new MarketFilterQuery
            {
                Category = MarketCategory.Equipment,
                SlotFilter = MarketEquipSlotFilter.Shields
            }).Count);
            Assert.AreEqual(2, GlobalMarketRules.FilterAndSort(starter, new MarketFilterQuery
            {
                Category = MarketCategory.Equipment,
                SlotFilter = MarketEquipSlotFilter.Armor
            }).Count);
            Assert.AreEqual(2, GlobalMarketRules.FilterAndSort(starter, new MarketFilterQuery
            {
                Category = MarketCategory.Equipment,
                SlotFilter = MarketEquipSlotFilter.Accessories
            }).Count);
            Assert.AreEqual(2, GlobalMarketRules.FilterAndSort(starter, new MarketFilterQuery
            {
                Category = MarketCategory.Equipment,
                SlotFilter = MarketEquipSlotFilter.Jewelry
            }).Count);

            // SlotFilter falls back to ItemCatalog.Get(listing.ItemId)?.EquipSlot when listing.EquipSlot is empty.
            var fallbackTest = new List<MarketListing>
            {
                new MarketListing { Id = "eq_w", ItemId = "w1m_t2_sabre_foton", Category = "equipment", EquipSlot = "", Status = "active", Quantity = 1, RemainingQty = 1, UnitPriceSob = 500 },
                new MarketListing { Id = "eq_r", ItemId = "anl_t2_anel_foco_ciano", Category = "equipment", EquipSlot = "", Status = "active", Quantity = 1, RemainingQty = 1, UnitPriceSob = 300 },
                new MarketListing { Id = "pot", ItemId = "pot_heal", Category = "potions", EquipSlot = "", Status = "active", Quantity = 5, RemainingQty = 5, UnitPriceSob = 40 }
            };
            CollectionAssert.AreEqual(new[] { "eq_w" }, IdsOf(GlobalMarketRules.FilterAndSort(fallbackTest, new MarketFilterQuery
            {
                Category = MarketCategory.Equipment,
                SlotFilter = MarketEquipSlotFilter.Weapons
            })));
            CollectionAssert.AreEqual(new[] { "eq_r" }, IdsOf(GlobalMarketRules.FilterAndSort(fallbackTest, new MarketFilterQuery
            {
                Category = MarketCategory.Equipment,
                SlotFilter = MarketEquipSlotFilter.Jewelry
            })));
            // Ignored when Category != Equipment.
            Assert.AreEqual(3, GlobalMarketRules.FilterAndSort(fallbackTest, new MarketFilterQuery
            {
                Category = MarketCategory.All,
                SlotFilter = MarketEquipSlotFilter.Shields
            }).Count);

            // 4) Default DTO fields (JsonUtility compatibility).
            var emptyListing = new MarketListing();
            var emptySale = new MarketSaleRecord();
            var emptyMail = new MarketMailboxItem();
            Assert.AreEqual("", emptyListing.EquipSlot);
            Assert.AreEqual(0, emptyListing.RarityTier);
            Assert.AreEqual(0, emptyListing.RequiredLevel);
            Assert.AreEqual("{}", emptyListing.MetaJson);
            Assert.AreEqual("", emptySale.EquipSlot);
            Assert.AreEqual("{}", emptySale.MetaJson);
            Assert.AreEqual("", emptyMail.EquipSlot);
            Assert.AreEqual("{}", emptyMail.MetaJson);

            // 5) FormatCompactEquipmentStats on null, zero-stat item, and real weapon/shield/armor/ring/necklace.
            Assert.AreEqual(string.Empty, GlobalMarketRules.FormatCompactEquipmentStats(null));
            Assert.AreEqual(string.Empty, GlobalMarketRules.FormatCompactEquipmentStats(new ItemDefinition { Id = "no_stats" }));

            string weaponStats = GlobalMarketRules.FormatCompactEquipmentStats(RequireItem("w1m_t2_sabre_foton"));
            StringAssert.Contains("ATK", weaponStats);
            Assert.IsEmpty(FindForbiddenUnicodeInText(weaponStats, "weaponStats"));

            string shieldStats = GlobalMarketRules.FormatCompactEquipmentStats(RequireItem("esc_t2_escudo_safira"));
            StringAssert.Contains("DEF", shieldStats);
            Assert.IsEmpty(FindForbiddenUnicodeInText(shieldStats, "shieldStats"));

            string armorStats = GlobalMarketRules.FormatCompactEquipmentStats(RequireItem("eq_t2_hv_colosso"));
            StringAssert.Contains("DEF", armorStats);
            Assert.IsEmpty(FindForbiddenUnicodeInText(armorStats, "armorStats"));

            string ringStats = GlobalMarketRules.FormatCompactEquipmentStats(RequireItem("anl_t2_anel_foco_ciano"));
            Assert.IsFalse(string.IsNullOrWhiteSpace(ringStats), "Ring compact stats must not be empty.");
            Assert.IsTrue(ringStats.Contains("MAG") || ringStats.Contains("ATK") || ringStats.Contains("MP"),
                "Unexpected ring compact stats: " + ringStats);
            Assert.IsEmpty(FindForbiddenUnicodeInText(ringStats, "ringStats"));

            string neckStats = GlobalMarketRules.FormatCompactEquipmentStats(RequireItem("col_t2_colar_prisma_azul"));
            StringAssert.Contains("MAG", neckStats);
            Assert.IsEmpty(FindForbiddenUnicodeInText(neckStats, "neckStats"));
        }

        [Test]
        public void GlobalMarketLocalization_AllKeysAllSevenLanguages_ValidPlaceholdersAndZeroForbiddenUnicode()
        {
            Assert.GreaterOrEqual(GlobalMarketLocalization.KeyCount, 363, "Expected at least 363 localization keys (193 base+equipment + 61 V2 gamification/UX + 22 Block 2 + 87 Task 3).");
            IReadOnlyCollection<string> keys = GlobalMarketLocalization.AllKeys;
            Assert.AreEqual(GlobalMarketLocalization.KeyCount, keys.Count);

            var keySet = new HashSet<string>(keys, StringComparer.Ordinal);
            string[] requiredEquipmentKeys =
            {
                "market.slot.all", "market.slot.weapons", "market.slot.shields",
                "market.slot.armor", "market.slot.accessories", "market.slot.jewelry",
                "market.equip_slot.weapon", "market.equip_slot.shield", "market.equip_slot.armor",
                "market.equip_slot.headpiece", "market.equip_slot.gloves", "market.equip_slot.legs",
                "market.equip_slot.feet", "market.equip_slot.forearm", "market.equip_slot.arm",
                "market.equip_slot.hidden_weapon", "market.equip_slot.ring", "market.equip_slot.necklace",
                "market.rarity.normal", "market.rarity.rare", "market.rarity.epic",
                "market.rarity.legendary", "market.rarity.ultra", "market.rarity.unique",
                "market.rarity.boss_unique",
                "market.equip.level_fmt", "market.equip.sockets_fmt", "market.equip.equipped_copy_hint",
                "market.equip.inspect", "market.equip.view_2d", "market.equip.view_3d",
                "market.equip.compare_title", "market.equip.compare_better", "market.equip.compare_worse",
                "market.equip.compare_equal", "market.equip.compare_empty_slot", "market.equip.two_handed",
                "market.equip.weight_fmt", "market.equip.no_stats", "market.equip.passive_label",
                "market.equip.buy_selected", "market.equip.slot_label", "market.equip.rarity_label",
                "market.stat.atk", "market.stat.mag", "market.stat.def", "market.stat.mdef",
                "market.stat.hp", "market.stat.mp", "market.stat.str", "market.stat.int",
                "market.stat.dex", "market.stat.sta", "market.stat.spd", "market.stat.crit",
                "market.stat.hit"
            };
            for (int i = 0; i < requiredEquipmentKeys.Length; i++)
            {
                Assert.IsTrue(keySet.Contains(requiredEquipmentKeys[i]),
                    "GlobalMarketLocalization missing required equipment key: " + requiredEquipmentKeys[i]);
            }

            string[] requiredV2Keys =
            {
                "market.rank.label", "market.rank.xp_fmt", "market.rank.xp_max_fmt", "market.rank.streak_fmt",
                "market.rank.bronze", "market.rank.silver", "market.rank.gold", "market.rank.platinum", "market.rank.sovereign",
                "market.deal.hot", "market.deal.good", "market.deal.fair", "market.deal.above",
                "market.deal.discount_fmt", "market.deal.markup_fmt", "market.deal.filter_hot",
                "market.featured.title", "market.featured.badge", "market.featured.avg_fmt",
                "market.mission.btn", "market.mission.title", "market.mission.subtitle",
                "market.mission.reward_xp_fmt", "market.mission.claim", "market.mission.claimed",
                "market.mission.in_progress", "market.mission.progress_fmt", "market.mission.reset_note",
                "market.mission.claimed_toast", "market.mission.track_label", "market.mission.cosmetic_note",
                "market.mission.list_2.title", "market.mission.list_2.desc",
                "market.mission.buy_1.title", "market.mission.buy_1.desc",
                "market.mission.buy_deal.title", "market.mission.buy_deal.desc",
                "market.mission.sell_1.title", "market.mission.sell_1.desc",
                "market.mission.equip_trade.title", "market.mission.equip_trade.desc",
                "market.mission.volume_500.title", "market.mission.volume_500.desc",
                "market.mission.list_3.title", "market.mission.list_3.desc",
                "market.mission.trade_2.title", "market.mission.trade_2.desc",
                "market.kpi.volume", "market.kpi.sales", "market.kpi.purchases",
                "market.kpi.deals", "market.kpi.claims", "market.kpi.active",
                "market.ui.categories", "market.ui.clear_filters", "market.ui.price_pos_fmt",
                "market.ui.expires_in_days_fmt", "market.ui.expires_in_hours_fmt",
                "market.empty.hint_browse", "market.empty.hint_sell", "market.empty.hint_mail"
            };
            for (int i = 0; i < requiredV2Keys.Length; i++)
            {
                Assert.IsTrue(keySet.Contains(requiredV2Keys[i]),
                    "GlobalMarketLocalization missing required V2 key: " + requiredV2Keys[i]);
            }

            string[] requiredBlock2Keys =
            {
                "market.err.invalid_category", "market.err.invalid_slot", "market.err.invalid_account",
                "market.err.invalid_payload", "market.err.invalid_quality", "market.err.mail_not_found",
                "market.err.too_large", "market.err.invalid_json", "market.err.invalid_id",
                "market.err.not_found", "market.err.invalid_action", "market.err.invalid_mission",
                "market.err.mission_not_completed",
                "market.page.prev", "market.page.next", "market.page.indicator_fmt",
                "market.page.range_fmt", "market.quickbuy.qty_10",
                "market.mail.note_expired", "market.mail.note_cancelled",
                "market.mail.note_sold_fee_fmt", "market.mail.note_sold_exempt"
            };
            for (int i = 0; i < requiredBlock2Keys.Length; i++)
            {
                Assert.IsTrue(keySet.Contains(requiredBlock2Keys[i]),
                    "GlobalMarketLocalization missing required Block 2 key: " + requiredBlock2Keys[i]);
            }

            string[] requiredTask3Keys =
            {
                // Price History Chart (10)
                "market.chart.title", "market.chart.empty", "market.chart.min", "market.chart.avg",
                "market.chart.max", "market.chart.vol", "market.chart.trend_up", "market.chart.trend_down",
                "market.chart.trend_flat", "market.chart.samples",
                // Auctions (26)
                "market.tab.auctions",
                "market.auction.title", "market.auction.empty", "market.auction.create", "market.auction.start_bid",
                "market.auction.min_inc", "market.auction.buyout", "market.auction.duration_h", "market.auction.current_bid",
                "market.auction.no_bids", "market.auction.bid_btn", "market.auction.bid_hint", "market.auction.buyout_btn",
                "market.auction.cancel_btn", "market.auction.ends_in", "market.auction.ended", "market.auction.soft_close_note",
                "market.auction.your_bid", "market.auction.outbid_refund_note", "market.auction.seller_fee_note",
                "market.auction.bid_ok", "market.auction.buyout_ok", "market.auction.created_ok",
                "market.auction.cancelled_ok", "market.auction.mail_won", "market.auction.mail_refund",
                // Buy Orders (16)
                "market.tab.orders",
                "market.order.title", "market.order.empty", "market.order.create", "market.order.unit_offer",
                "market.order.qty", "market.order.escrow_total", "market.order.remaining", "market.order.fulfill_btn",
                "market.order.fulfill_qty", "market.order.cancel_btn", "market.order.created_ok",
                "market.order.fulfilled_ok", "market.order.cancelled_ok", "market.order.mail_refund", "market.order.fee_note",
                // Extended Mailbox Kinds (3)
                "market.mail.kind.bid_refund", "market.mail.kind.auction_won", "market.mail.kind.order_refund",
                // Wishlist (8)
                "market.wish.filter_chip", "market.wish.add", "market.wish.remove", "market.wish.added_ok",
                "market.wish.removed_ok", "market.wish.full", "market.wish.match_badge", "market.wish.empty",
                // Notifications / SSE (11)
                "market.notif.title", "market.notif.empty", "market.notif.mark_read", "market.notif.live_sse",
                "market.notif.polling", "market.notif.offline", "market.notif.sale", "market.notif.bid",
                "market.notif.outbid", "market.notif.order_filled", "market.notif.wish_match",
                // Chat Link (2)
                "market.chat.open_tooltip", "market.chat.opened_item",
                // Error Codes (11)
                "market.err.auction_not_found", "market.err.auction_ended", "market.err.bid_too_low",
                "market.err.auction_has_bids", "market.err.buyout_disabled", "market.err.order_not_found",
                "market.err.order_closed", "market.err.wishlist_full", "market.err.too_many_streams",
                "market.err.own_order", "market.err.own_auction"
            };
            Assert.AreEqual(87, requiredTask3Keys.Length, "Expected exactly 87 new Task 3 localization keys.");
            for (int i = 0; i < requiredTask3Keys.Length; i++)
            {
                Assert.IsTrue(keySet.Contains(requiredTask3Keys[i]),
                    "GlobalMarketLocalization missing required Task 3 key: " + requiredTask3Keys[i]);
            }

            foreach (MerchantRankTier tier in Enum.GetValues(typeof(MerchantRankTier)))
            {
                string titleKey = GlobalMarketGamification.GetRankTitleKey(tier);
                Assert.IsTrue(keySet.Contains(titleKey), "Missing rank title key: " + titleKey);
            }

            List<MarketDailyMissionDefinition> missionPool = GlobalMarketGamification.GetDailyMissionPool();
            for (int i = 0; i < missionPool.Count; i++)
            {
                Assert.IsTrue(keySet.Contains(missionPool[i].TitleKey), "Missing mission title key: " + missionPool[i].TitleKey);
                Assert.IsTrue(keySet.Contains(missionPool[i].DescKey), "Missing mission desc key: " + missionPool[i].DescKey);
            }

            var errors = new List<string>();
            foreach (string key in keys)
            {
                string en = GlobalMarketLocalization.Get(GameLanguage.EN, key);
                if (string.IsNullOrWhiteSpace(en) || string.Equals(en, key, StringComparison.Ordinal))
                    errors.Add(key + " [EN] empty or fell back to raw key");

                string expectedPlaceholders = ExtractPlaceholderSignature(en);

                for (int i = 0; i < AllLanguages.Length; i++)
                {
                    GameLanguage lang = AllLanguages[i];
                    string val = GlobalMarketLocalization.Get(lang, key);
                    if (string.IsNullOrWhiteSpace(val) || string.Equals(val, key, StringComparison.Ordinal))
                    {
                        errors.Add(key + " [" + lang + "] empty or fell back to raw key");
                        continue;
                    }

                    string actualPlaceholders = ExtractPlaceholderSignature(val);
                    if (!string.Equals(expectedPlaceholders, actualPlaceholders, StringComparison.Ordinal))
                    {
                        errors.Add(key + " [" + lang + "] placeholder mismatch (EN='" + expectedPlaceholders + "', actual='" + actualPlaceholders + "')");
                    }

                    for (int k = 0; k < val.Length; k++)
                    {
                        int cp = char.IsHighSurrogate(val, k) && k + 1 < val.Length && char.IsLowSurrogate(val, k + 1)
                            ? char.ConvertToUtf32(val, k++)
                            : val[k];
                        if (IsForbiddenIconCodePoint(cp))
                        {
                            errors.Add(key + " [" + lang + "] forbidden glyph U+" + cp.ToString("X4"));
                            break;
                        }
                    }
                }
            }

            // Enum helpers across all 7 languages.
            EquipmentSlot[] mappedSlots =
            {
                EquipmentSlot.Weapon, EquipmentSlot.Shield, EquipmentSlot.Armor,
                EquipmentSlot.Headpiece, EquipmentSlot.Gloves, EquipmentSlot.LegShinKnee,
                EquipmentSlot.Feet, EquipmentSlot.Forearm, EquipmentSlot.Arm,
                EquipmentSlot.HiddenWeapon, EquipmentSlot.Ring, EquipmentSlot.Ring2,
                EquipmentSlot.Necklace
            };
            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];
                foreach (MarketCategory cat in Enum.GetValues(typeof(MarketCategory)))
                    Assert.IsFalse(string.IsNullOrWhiteSpace(GlobalMarketLocalization.GetCategoryLabel(cat, lang)));
                foreach (MarketSortMode sort in Enum.GetValues(typeof(MarketSortMode)))
                    Assert.IsFalse(string.IsNullOrWhiteSpace(GlobalMarketLocalization.GetSortLabel(sort, lang)));
                foreach (ItemQuality q in Enum.GetValues(typeof(ItemQuality)))
                    Assert.IsFalse(string.IsNullOrWhiteSpace(GlobalMarketLocalization.GetQualityLabel(q, lang)));
                foreach (MarketMailboxKind kind in Enum.GetValues(typeof(MarketMailboxKind)))
                    Assert.IsFalse(string.IsNullOrWhiteSpace(GlobalMarketLocalization.GetMailboxKindLabel(kind, lang)));
                foreach (MarketListingStatus st in Enum.GetValues(typeof(MarketListingStatus)))
                    Assert.IsFalse(string.IsNullOrWhiteSpace(GlobalMarketLocalization.GetStatusLabel(st, lang)));

                foreach (MarketEquipSlotFilter sf in Enum.GetValues(typeof(MarketEquipSlotFilter)))
                {
                    string lbl = GlobalMarketLocalization.SlotFilterLabel(lang, sf);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(lbl));
                    Assert.IsEmpty(FindForbiddenUnicodeInText(lbl, "SlotFilterLabel[" + lang + "," + sf + "]"));
                }

                for (int s = 0; s < mappedSlots.Length; s++)
                {
                    string lbl = GlobalMarketLocalization.EquipSlotLabel(lang, mappedSlots[s]);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(lbl));
                    Assert.IsEmpty(FindForbiddenUnicodeInText(lbl, "EquipSlotLabel[" + lang + "," + mappedSlots[s] + "]"));
                }

                Assert.AreEqual(
                    GlobalMarketLocalization.EquipSlotLabel(lang, EquipmentSlot.Ring),
                    GlobalMarketLocalization.EquipSlotLabel(lang, EquipmentSlot.Ring2),
                    "Ring2 must localize identically to Ring for " + lang);

                foreach (EquipmentRarityTier tier in Enum.GetValues(typeof(EquipmentRarityTier)))
                {
                    string lbl = GlobalMarketLocalization.RarityTierLabel(lang, tier);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(lbl));
                    Assert.IsEmpty(FindForbiddenUnicodeInText(lbl, "RarityTierLabel[" + lang + "," + tier + "]"));
                }

                foreach (MerchantRankTier rank in Enum.GetValues(typeof(MerchantRankTier)))
                {
                    string lbl = GlobalMarketLocalization.GetRankLabel(rank, lang);
                    Assert.AreEqual(lbl, GlobalMarketLocalization.RankLabel(lang, rank),
                        "RankLabel and GetRankLabel mismatch for " + lang + "/" + rank);
                    Assert.AreEqual(GlobalMarketLocalization.Get(lang, GlobalMarketGamification.GetRankTitleKey(rank)), lbl,
                        "GetRankLabel mismatch against rank title key for " + lang + "/" + rank);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(lbl));
                    Assert.IsEmpty(FindForbiddenUnicodeInText(lbl, "GetRankLabel[" + lang + "," + rank + "]"));
                }

                foreach (MarketDealSignal sig in Enum.GetValues(typeof(MarketDealSignal)))
                {
                    string lbl = GlobalMarketLocalization.GetDealLabel(sig, lang);
                    Assert.AreEqual(lbl, GlobalMarketLocalization.DealLabel(lang, sig),
                        "DealLabel and GetDealLabel mismatch for " + lang + "/" + sig);
                    if (sig == MarketDealSignal.None)
                    {
                        Assert.AreEqual(string.Empty, lbl, "MarketDealSignal.None must localize to empty string for " + lang);
                    }
                    else
                    {
                        Assert.IsFalse(string.IsNullOrWhiteSpace(lbl), "Deal label empty for " + lang + "/" + sig);
                        Assert.IsEmpty(FindForbiddenUnicodeInText(lbl, "GetDealLabel[" + lang + "," + sig + "]"));
                    }
                }

                string formatted = GlobalMarketLocalization.FormatLang(lang, "market.msg.listed", "", "", "Ore", 5, 100);
                StringAssert.Contains("Ore", formatted);
                StringAssert.Contains("5", formatted);
                StringAssert.Contains("100", formatted);

                StringAssert.Contains("15", GlobalMarketLocalization.FormatLang(lang, "market.equip.level_fmt", "", "", 15));
                StringAssert.Contains("2", GlobalMarketLocalization.FormatLang(lang, "market.equip.sockets_fmt", "", "", 2));
                StringAssert.Contains("1.5", GlobalMarketLocalization.FormatLang(lang, "market.equip.weight_fmt", "", "", "1.5"));

                StringAssert.Contains("120", GlobalMarketLocalization.FormatLang(lang, "market.rank.xp_fmt", "", "", 120, 150));
                StringAssert.Contains("150", GlobalMarketLocalization.FormatLang(lang, "market.rank.xp_fmt", "", "", 120, 150));
                StringAssert.Contains("2200", GlobalMarketLocalization.FormatLang(lang, "market.rank.xp_max_fmt", "", "", 2200));
                StringAssert.Contains("4", GlobalMarketLocalization.FormatLang(lang, "market.rank.streak_fmt", "", "", 4));
                StringAssert.Contains("22", GlobalMarketLocalization.FormatLang(lang, "market.deal.discount_fmt", "", "", 22));
                StringAssert.Contains("18", GlobalMarketLocalization.FormatLang(lang, "market.deal.markup_fmt", "", "", 18));
                StringAssert.Contains("300", GlobalMarketLocalization.FormatLang(lang, "market.featured.avg_fmt", "", "", 300));
                StringAssert.Contains("65", GlobalMarketLocalization.FormatLang(lang, "market.mission.reward_xp_fmt", "", "", 65));
                StringAssert.Contains("1", GlobalMarketLocalization.FormatLang(lang, "market.mission.progress_fmt", "", "", 1, 3));
                StringAssert.Contains("3", GlobalMarketLocalization.FormatLang(lang, "market.mission.progress_fmt", "", "", 1, 3));
                StringAssert.Contains("50", GlobalMarketLocalization.FormatLang(lang, "market.mission.claimed_toast", "", "", 50));
                StringAssert.Contains("12%", GlobalMarketLocalization.FormatLang(lang, "market.ui.price_pos_fmt", "", "", "12%"));
                StringAssert.Contains("5", GlobalMarketLocalization.FormatLang(lang, "market.ui.expires_in_days_fmt", "", "", 5));
                StringAssert.Contains("7", GlobalMarketLocalization.FormatLang(lang, "market.ui.expires_in_hours_fmt", "", "", 7));

                string pageInd = GlobalMarketLocalization.FormatLang(lang, "market.page.indicator_fmt", "", "", 2, 5);
                StringAssert.Contains("2", pageInd);
                StringAssert.Contains("5", pageInd);
                string pageRange = GlobalMarketLocalization.FormatLang(lang, "market.page.range_fmt", "", "", 1, 50, 128);
                StringAssert.Contains("1", pageRange);
                StringAssert.Contains("50", pageRange);
                StringAssert.Contains("128", pageRange);
                StringAssert.Contains("25", GlobalMarketLocalization.FormatLang(lang, "market.mail.note_sold_fee_fmt", "", "", 25));
            }

            // Every market.err.* literal referenced in GlobalMarketModels.cs and GlobalMarketExtendedModels.cs must exist in the catalog.
            string assetsRoot = ResolveGameAssetsRoot();
            string[] modelFiles =
            {
                "Scripts/Core/Market/GlobalMarketModels.cs",
                "Scripts/Core/Market/GlobalMarketExtendedModels.cs"
            };
            for (int f = 0; f < modelFiles.Length; f++)
            {
                string modelsSrc = ReadAssetText(assetsRoot, modelFiles[f]);
                foreach (Match m in Regex.Matches(modelsSrc, @"""(market\.err\.[a-z0-9_]+)"""))
                {
                    string errKey = m.Groups[1].Value;
                    Assert.IsTrue(keySet.Contains(errKey), modelFiles[f] + " references missing localization key: " + errKey);
                }
            }

            Assert.IsEmpty(errors, "GlobalMarketLocalization validation failures (" + errors.Count + "):\n"
                + string.Join("\n", errors.GetRange(0, Math.Min(30, errors.Count))));
        }

        [Test]
        public void GlobalMarketModalUss_BalancedBracesZeroDarkBlueZeroForbiddenUnicode()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string rawUss = ReadAssetText(assetsRoot, "Resources/UI/GlobalMarketModal.uss");
            Assert.IsFalse(string.IsNullOrWhiteSpace(rawUss), "GlobalMarketModal.uss must not be empty.");

            string ussNoComments = StripCssComments(rawUss);
            AssertBalancedBraces(ussNoComments, "GlobalMarketModal.uss");

            List<string> unicodeViolations = FindForbiddenUnicodeInText(ussNoComments, "GlobalMarketModal.uss");
            Assert.IsEmpty(unicodeViolations, "Forbidden Unicode glyphs in GlobalMarketModal.uss:\n" + string.Join("\n", unicodeViolations));

            // Exact zero dark-blue background-color audit matching GlobalModalBlackBackgroundTests.
            var rawDeclRx = new Regex(@"(?<![A-Za-z0-9_-])background-color\s*:", RegexOptions.IgnoreCase);
            var propRx = new Regex(@"(?<![A-Za-z0-9_-])background-color\s*:\s*([^;!}]+)", RegexOptions.IgnoreCase);
            int rawCount = rawDeclRx.Matches(ussNoComments).Count;
            int matchedCount = 0;
            var blueViolations = new List<string>();

            foreach (Match block in Regex.Matches(ussNoComments, @"([^{}]+)\{([^{}]*)\}"))
            {
                string selector = Regex.Replace(block.Groups[1].Value, @"\s+", " ").Trim();
                foreach (Match prop in propRx.Matches(block.Groups[2].Value))
                {
                    matchedCount++;
                    string rawVal = prop.Groups[1].Value.Trim();
                    CssColor c = ParseCssColor(rawVal, "GlobalMarketModal.uss [" + selector + "]");
                    float maxRgb = Math.Max(c.R, Math.Max(c.G, c.B));
                    if (c.A > 0f && maxRgb <= 130f && (c.B - c.R) > 3f)
                    {
                        blueViolations.Add(selector + " background-color='" + rawVal + "' (b-r=" + (c.B - c.R).ToString("0.##", CultureInfo.InvariantCulture) + ")");
                    }
                }
            }

            Assert.Greater(rawCount, 0, "GlobalMarketModal.uss must define background-color declarations.");
            Assert.AreEqual(rawCount, matchedCount, "GlobalMarketModal.uss background-color parse count mismatch.");
            Assert.IsEmpty(blueViolations, "Dark-blue background-color found in GlobalMarketModal.uss:\n" + string.Join("\n", blueViolations));

            string[] requiredSelectors =
            {
                ".gm-overlay",
                ".gm-shell",
                ".gm-header",
                ".gm-tab-btn",
                ".gm-listing-row",
                ".gm-quickbuy-card",
                ".gm-sell-layout",
                ".gm-mine-layout",
                ".gm-toast",
                ".gm-slot-bar",
                ".gm-slot-btn",
                ".gm-slot-btn--active",
                ".gm-equip-meta-row",
                ".gm-rarity-chip",
                ".gm-rarity-chip--normal",
                ".gm-rarity-chip--rare",
                ".gm-rarity-chip--epic",
                ".gm-rarity-chip--legendary",
                ".gm-rarity-chip--ultra",
                ".gm-rarity-chip--unique",
                ".gm-rarity-chip--boss",
                ".gm-level-chip",
                ".gm-stat-summary",
                ".gm-equipped-hint",
                ".gm-inspect-btn",
                ".gm-inspect-backdrop",
                ".gm-inspect-card",
                ".gm-inspect-body",
                ".gm-inspect-left",
                ".gm-inspect-visual-frame",
                ".gm-inspect-visual-2d",
                ".gm-inspect-3d-host",
                ".gm-inspect-mode-row",
                ".gm-inspect-mode-btn",
                ".gm-inspect-mode-btn--active",
                ".gm-inspect-right",
                ".gm-inspect-stats-box",
                ".gm-inspect-stat-line",
                ".gm-inspect-compare-box",
                ".gm-inspect-verdict",
                ".gm-inspect-verdict--better",
                ".gm-inspect-verdict--worse",
                ".gm-inspect-verdict--equal",
                ".gm-inspect-passive",
                ".gm-inspect-actions",
                // V2 shell, gamification, featured banner, deal badges, empty art, price meter, mine KPIs, missions, toast
                ".gm-shell-bg-art",
                ".gm-shell-bg-scrim",
                ".gm-shell-frame",
                ".gm-shell-content",
                ".gm-card-frame-overlay",
                ".gm-rank-card",
                ".gm-rank-emblem",
                ".gm-rank-info",
                ".gm-rank-top-row",
                ".gm-rank-title",
                ".gm-rank-streak-pill",
                ".gm-xp-track",
                ".gm-xp-fill",
                ".gm-xp-label",
                ".gm-mission-btn",
                ".gm-mission-btn-badge",
                ".gm-tab-btn--plate",
                ".gm-tab-right-kpi",
                ".gm-kpi-pill",
                ".gm-kpi-pill--hot",
                ".gm-kpi-pill--claim",
                ".gm-cat-rail-title",
                ".gm-cat-count",
                ".gm-hot-toggle-btn",
                ".gm-hot-toggle-btn--active",
                ".gm-featured-card",
                ".gm-featured-bg",
                ".gm-featured-scrim",
                ".gm-featured-frame",
                ".gm-featured-content",
                ".gm-featured-visual",
                ".gm-featured-halo",
                ".gm-featured-icon",
                ".gm-featured-info",
                ".gm-featured-eyebrow-row",
                ".gm-featured-title",
                ".gm-featured-meta",
                ".gm-featured-avg",
                ".gm-featured-actions",
                ".gm-featured-price-row",
                ".gm-featured-price",
                ".gm-featured-btn-row",
                ".gm-rarity-stripe",
                ".gm-listing-row--hot",
                ".gm-deal-badge",
                ".gm-deal-badge--hot",
                ".gm-deal-badge--good",
                ".gm-deal-badge--fair",
                ".gm-deal-badge--above",
                ".gm-price-row",
                ".gm-price-coin-icon",
                ".gm-btn-icon",
                ".gm-slot-btn-icon",
                ".gm-chip-icon",
                ".gm-empty-art",
                ".gm-empty-hint",
                ".gm-empty-cta",
                ".gm-sell-preview-halo",
                ".gm-price-meter",
                ".gm-price-meter-header",
                ".gm-price-meter-label",
                ".gm-price-meter-track",
                ".gm-price-meter-fill",
                ".gm-price-meter-fill--hot",
                ".gm-price-meter-fill--good",
                ".gm-price-meter-fill--fair",
                ".gm-price-meter-fill--above",
                ".gm-mine-kpi-strip",
                ".gm-mine-kpi-card",
                ".gm-expiry-row",
                ".gm-expiry-icon",
                ".gm-expiry-track",
                ".gm-expiry-fill",
                ".gm-expiry-label",
                ".gm-sales-thumb",
                ".gm-inspect-pedestal-halo",
                ".gm-inspect-frame-overlay",
                ".gm-quickbuy-frame-overlay",
                ".gm-missions-backdrop",
                ".gm-missions-card",
                ".gm-missions-frame",
                ".gm-missions-content",
                ".gm-missions-hero",
                ".gm-rank-track-row",
                ".gm-rank-stop",
                ".gm-rank-stop--reached",
                ".gm-rank-stop--current",
                ".gm-missions-list",
                ".gm-mission-row",
                ".gm-mission-row--done",
                ".gm-mission-row--claimed",
                ".gm-mission-claim-btn",
                ".gm-missions-note",
                ".gm-toast-row",
                ".gm-toast-icon",
                // Block 2 pagination, browse column header, and mail status pill
                ".gm-pagination-bar",
                ".gm-page-btn",
                ".gm-page-range",
                ".gm-page-indicator",
                ".gm-browse-col-head",
                ".gm-mail-status-pill"
            };
            for (int i = 0; i < requiredSelectors.Length; i++)
            {
                StringAssert.Contains(requiredSelectors[i], ussNoComments,
                    "GlobalMarketModal.uss missing core selector: " + requiredSelectors[i]);
            }

            // Task 3: exact 66 new .gm-* classes, full .gm-overlay scoping, pure LF/ASCII, zero unsupported USS props,
            // and zero new blue/purple colors across all Task 3 rules.
            Assert.IsFalse(rawUss.Contains("\r"), "GlobalMarketModal.uss must use pure LF line endings.");
            for (int i = 0; i < rawUss.Length; i++)
                Assert.LessOrEqual((int)rawUss[i], 127, "GlobalMarketModal.uss must remain pure ASCII (char index " + i + ").");

            string[] requiredTask3Selectors =
            {
                // Price History Chart / Sparkline (15)
                ".gm-chart-panel", ".gm-chart-head", ".gm-chart-title", ".gm-chart-trend-up", ".gm-chart-trend-down",
                ".gm-chart-trend-flat", ".gm-chart-trend-icon", ".gm-chart-bars", ".gm-chart-bar-wrap", ".gm-chart-bar",
                ".gm-chart-bar-peak", ".gm-chart-bar-last", ".gm-chart-stats-row", ".gm-chart-stat-pill", ".gm-chart-empty",
                // Auctions View (15)
                ".gm-auction-root", ".gm-auction-split", ".gm-auction-form-col", ".gm-auction-list-col", ".gm-auction-row",
                ".gm-auction-row-top", ".gm-auction-meta", ".gm-auction-bid-box", ".gm-auction-timer", ".gm-auction-timer-hot",
                ".gm-auction-btn-bid", ".gm-auction-btn-buyout", ".gm-auction-btn-cancel", ".gm-auction-note", ".gm-auction-empty",
                // Buy Orders View (12)
                ".gm-order-root", ".gm-order-split", ".gm-order-form-col", ".gm-order-list-col", ".gm-order-row",
                ".gm-order-row-top", ".gm-order-meta", ".gm-order-escrow-box", ".gm-order-btn-fulfill", ".gm-order-btn-cancel",
                ".gm-order-note", ".gm-order-empty",
                // Wishlist Controls (7)
                ".gm-wish-chip", ".gm-wish-chip-active", ".gm-wish-btn", ".gm-wish-btn-compact", ".gm-wish-btn-active",
                ".gm-wish-icon", ".gm-wish-match-badge",
                // Notifications Bell & Popover (17)
                ".gm-notif-bell-btn", ".gm-notif-bell-icon", ".gm-notif-badge", ".gm-notif-badge-hidden", ".gm-notif-popover",
                ".gm-notif-head", ".gm-notif-status-dot", ".gm-notif-status-live", ".gm-notif-status-poll", ".gm-notif-status-off",
                ".gm-notif-list", ".gm-notif-row", ".gm-notif-row-unread", ".gm-notif-kind", ".gm-notif-time",
                ".gm-notif-mark-btn", ".gm-notif-empty"
            };
            Assert.AreEqual(66, requiredTask3Selectors.Length, "Expected exactly 66 new Task 3 USS classes.");
            for (int i = 0; i < requiredTask3Selectors.Length; i++)
            {
                string cls = requiredTask3Selectors[i];
                Assert.IsTrue(Regex.IsMatch(ussNoComments, Regex.Escape(cls) + @"(?![A-Za-z0-9_-])"),
                    "GlobalMarketModal.uss missing Task 3 selector: " + cls);
            }

            var unsupportedPropRx = new Regex(
                @"(?<![A-Za-z0-9_-])(box-shadow|gap|row-gap|column-gap|grid|grid-template-columns|grid-template-rows|z-index|pointer-events|transform|line-height|font-weight|text-align|outline|filter|backdrop-filter)\s*:",
                RegexOptions.IgnoreCase);
            var unsupportedValRx = new Regex(@"(linear-gradient|radial-gradient|calc)\s*\(", RegexOptions.IgnoreCase);
            var unscopedSelectors = new List<string>();
            var unsupportedViolations = new List<string>();
            foreach (Match block in Regex.Matches(ussNoComments, @"([^{}]+)\{([^{}]*)\}"))
            {
                string selector = Regex.Replace(block.Groups[1].Value, @"\s+", " ").Trim();
                string[] parts = selector.Split(',');
                for (int p = 0; p < parts.Length; p++)
                {
                    if (!parts[p].Trim().StartsWith(".gm-overlay", StringComparison.Ordinal))
                        unscopedSelectors.Add(parts[p].Trim());
                }

                string body = block.Groups[2].Value;
                foreach (Match pm in unsupportedPropRx.Matches(body))
                    unsupportedViolations.Add(selector + " -> " + pm.Groups[1].Value);
                foreach (Match vm in unsupportedValRx.Matches(body))
                    unsupportedViolations.Add(selector + " -> " + vm.Groups[1].Value + "()");
            }

            Assert.IsEmpty(unscopedSelectors, "Unscoped USS selectors outside .gm-overlay:\n" + string.Join("\n", unscopedSelectors));
            Assert.IsEmpty(unsupportedViolations, "Unsupported Unity USS properties/functions in GlobalMarketModal.uss:\n" + string.Join("\n", unsupportedViolations));

            int task3Start = ussNoComments.IndexOf(".gm-chart-panel", StringComparison.Ordinal);
            Assert.Greater(task3Start, 0, "Could not locate Task 3 USS section starting at .gm-chart-panel.");
            string task3Tail = ussNoComments.Substring(task3Start);
            var task3BluePurpleViolations = new List<string>();
            foreach (Match hm in Regex.Matches(task3Tail, @"#[0-9a-fA-F]{3,8}\b"))
            {
                CssColor c = ParseCssColor(hm.Value, "Task 3 USS hex");
                float maxRgb = Math.Max(c.R, Math.Max(c.G, c.B));
                if (c.A > 0f && maxRgb > 0f && (c.B - c.R) > 10f && c.B >= c.G)
                    task3BluePurpleViolations.Add("hex " + hm.Value);
            }

            foreach (Match rm in Regex.Matches(task3Tail, @"rgba?\s*\([^)]+\)", RegexOptions.IgnoreCase))
            {
                CssColor c = ParseCssColor(rm.Value, "Task 3 USS rgb/rgba");
                float maxRgb = Math.Max(c.R, Math.Max(c.G, c.B));
                if (c.A > 0f && maxRgb > 0f && (c.B - c.R) > 10f && c.B >= c.G)
                    task3BluePurpleViolations.Add(rm.Value);
            }

            Assert.IsEmpty(task3BluePurpleViolations, "Blue/purple colors forbidden in Task 3 USS rules:\n" + string.Join("\n", task3BluePurpleViolations));

            Assert.IsTrue(Regex.IsMatch(ussNoComments, @"\.gm-qty-input\s*>\s*\.unity-integer-field__input\b"),
                "GlobalMarketModal.uss must style .gm-qty-input > .unity-integer-field__input.");
            Assert.IsTrue(Regex.IsMatch(ussNoComments, @"\.gm-sell-input\s*>\s*\.unity-integer-field__input\b"),
                "GlobalMarketModal.uss must style .gm-sell-input > .unity-integer-field__input.");

            // Every resource("Textures/UI/Market/...") target in USS must exist as a PNG on disk.
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            var marketResources = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match rm in UssResourceRx.Matches(ussNoComments))
            {
                string resPath = rm.Groups[1].Value;
                if (!resPath.StartsWith("Textures/UI/Market/", StringComparison.Ordinal))
                    continue;
                marketResources.Add(resPath);
                string pngPath = Path.Combine(resourcesRoot, resPath.Replace('/', Path.DirectorySeparatorChar) + ".png");
                Assert.IsTrue(File.Exists(pngPath), "USS resource PNG missing on disk: " + resPath + " -> " + pngPath);
            }

            Assert.GreaterOrEqual(marketResources.Count, 7,
                "Expected GlobalMarketModal.uss to reference at least 7 Textures/UI/Market/* assets.");
        }

        [Test]
        public void GlobalMarketIcons_FourPngsValidSpriteMetasAndUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string uiTexturesRoot = Path.Combine(assetsRoot, "Resources", "Textures", "UI");
            string marketDir = Path.Combine(uiTexturesRoot, "Market");
            string marketFolderMeta = Path.Combine(uiTexturesRoot, "Market.meta");

            Assert.IsTrue(Directory.Exists(marketDir), "Market UI textures folder missing: " + marketDir);
            Assert.IsTrue(File.Exists(marketFolderMeta), "Market.meta folder meta missing: " + marketFolderMeta);
            StringAssert.Contains("folderAsset: yes", File.ReadAllText(marketFolderMeta, Encoding.UTF8),
                "Market.meta must declare folderAsset: yes.");

            var marketGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            string folderGuid = ExtractValidLowercaseGuid(marketFolderMeta);
            marketGuids[folderGuid] = "Textures/UI/Market.meta";

            for (int i = 0; i < RequiredMarketIconNames.Length; i++)
            {
                string fileName = RequiredMarketIconNames[i];
                string pngPath = Path.Combine(marketDir, fileName);
                string metaPath = pngPath + ".meta";

                Assert.IsTrue(File.Exists(pngPath), "Market PNG icon missing: " + fileName);
                var fi = new FileInfo(pngPath);
                Assert.Greater(fi.Length, 200L, "Market PNG icon suspiciously tiny: " + fileName);

                byte[] header = new byte[PngSignature.Length];
                using (FileStream fs = File.OpenRead(pngPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(PngSignature.Length, read, "Short PNG header in " + fileName);
                }

                CollectionAssert.AreEqual(PngSignature, header, "Invalid PNG signature in " + fileName);

                Assert.IsTrue(File.Exists(metaPath), "Market PNG .meta missing: " + fileName + ".meta");
                string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
                StringAssert.Contains("textureType: 8", metaText, fileName + ".meta must use Sprite textureType: 8.");
                StringAssert.Contains("alphaIsTransparency: 1", metaText, fileName + ".meta must enable alphaIsTransparency: 1.");

                string guid = ExtractValidLowercaseGuid(metaPath);
                Assert.IsFalse(marketGuids.ContainsKey(guid),
                    "Duplicate GUID '" + guid + "' between " + fileName + ".meta and " + (marketGuids.ContainsKey(guid) ? marketGuids[guid] : ""));
                marketGuids[guid] = "Textures/UI/Market/" + fileName + ".meta";
            }

            // Confirm zero GUID collisions across all Textures/UI/**/*.meta.
            var seenUiGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string metaFile in Directory.GetFiles(uiTexturesRoot, "*.meta", SearchOption.AllDirectories))
            {
                Match m = MetaGuidRx.Match(File.ReadAllText(metaFile, Encoding.UTF8));
                if (!m.Success) continue;
                string guid = m.Groups[1].Value;
                Assert.IsFalse(seenUiGuids.ContainsKey(guid),
                    "Duplicate UI texture GUID '" + guid + "' in " + metaFile + " and " + (seenUiGuids.ContainsKey(guid) ? seenUiGuids[guid] : ""));
                seenUiGuids[guid] = metaFile;
            }
        }

        [Test]
        public void GlobalMarketV2Assets_All44PngsValidMetas9SliceBordersAndUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            string uiTexturesRoot = Path.Combine(resourcesRoot, "Textures", "UI");
            string marketDir = Path.Combine(uiTexturesRoot, "Market");
            string marketFolderMeta = Path.Combine(uiTexturesRoot, "Market.meta");

            Assert.IsTrue(Directory.Exists(marketDir), "Market UI textures folder missing: " + marketDir);
            Assert.IsTrue(File.Exists(marketFolderMeta), "Market.meta folder meta missing: " + marketFolderMeta);
            StringAssert.Contains("folderAsset: yes", File.ReadAllText(marketFolderMeta, Encoding.UTF8),
                "Market.meta must declare folderAsset: yes.");

            var expectedSet = new HashSet<string>(RequiredMarketV2AssetNames, StringComparer.Ordinal);
            Assert.AreEqual(44, expectedSet.Count, "Expected exactly 44 unique market asset entries (39 V2 + 5 Task 3 icons).");
            for (int i = 0; i < RequiredMarketTask3IconNames.Length; i++)
            {
                Assert.IsTrue(expectedSet.Contains(RequiredMarketTask3IconNames[i]),
                    "Missing Task 3 Market icon in expected set: " + RequiredMarketTask3IconNames[i]);
            }

            string[] actualPngPaths = Directory.GetFiles(marketDir, "*.png", SearchOption.TopDirectoryOnly);
            var actualNames = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < actualPngPaths.Length; i++)
                actualNames.Add(Path.GetFileName(actualPngPaths[i]));

            Assert.AreEqual(44, actualNames.Count, "Market folder must contain exactly 44 PNG assets (39 V2 + 5 Task 3 icons).");
            Assert.IsTrue(expectedSet.SetEquals(actualNames),
                "Market folder PNG set mismatch against expected 44 assets.");

            var expectedBorders = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "frame_market_shell_9s.png", "196,216,196,216" },
                { "frame_market_card_9s.png", "116,116,116,116" },
                { "frame_market_tab_active_9s.png", "72,44,72,44" }
            };

            string ussNoComments = StripCssComments(ReadAssetText(assetsRoot, "Resources/UI/GlobalMarketModal.uss"));

            var marketGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            marketGuids[ExtractValidLowercaseGuid(marketFolderMeta)] = "Textures/UI/Market.meta";

            for (int i = 0; i < RequiredMarketV2AssetNames.Length; i++)
            {
                string fileName = RequiredMarketV2AssetNames[i];
                string pngPath = Path.Combine(marketDir, fileName);
                string metaPath = pngPath + ".meta";

                Assert.IsTrue(File.Exists(pngPath), "Market V2 PNG missing: " + fileName);
                var fi = new FileInfo(pngPath);
                Assert.Greater(fi.Length, 200L, "Market V2 PNG suspiciously tiny: " + fileName);

                byte[] header = new byte[PngSignature.Length];
                using (FileStream fs = File.OpenRead(pngPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(PngSignature.Length, read, "Short PNG header in " + fileName);
                }

                CollectionAssert.AreEqual(PngSignature, header, "Invalid PNG signature in " + fileName);

                Assert.IsTrue(File.Exists(metaPath), "Market V2 PNG .meta missing: " + fileName + ".meta");
                string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
                StringAssert.Contains("textureType: 8", metaText, fileName + ".meta must use Sprite textureType: 8.");
                StringAssert.Contains("spriteMode: 1", metaText, fileName + ".meta must use spriteMode: 1.");
                StringAssert.Contains("enableMipMap: 0", metaText, fileName + ".meta must disable mipmaps (enableMipMap: 0).");
                StringAssert.Contains("textureCompression: 0", metaText, fileName + ".meta must be uncompressed (textureCompression: 0).");

                string expectedAlpha = MarketRgbBackdropNames.Contains(fileName)
                    ? "alphaIsTransparency: 0"
                    : "alphaIsTransparency: 1";
                StringAssert.Contains(expectedAlpha, metaText,
                    fileName + ".meta must declare " + expectedAlpha + ".");

                Match borderMatch = MetaSpriteBorderRx.Match(metaText);
                Assert.IsTrue(borderMatch.Success, fileName + ".meta missing valid spriteBorder block.");
                string actualBorder = borderMatch.Groups[1].Value + ","
                    + borderMatch.Groups[2].Value + ","
                    + borderMatch.Groups[3].Value + ","
                    + borderMatch.Groups[4].Value;

                string expectedBorder;
                if (expectedBorders.TryGetValue(fileName, out expectedBorder))
                {
                    Assert.AreEqual(expectedBorder, actualBorder,
                        "9-slice spriteBorder mismatch for " + fileName);

                    string[] parts = expectedBorder.Split(',');
                    string resToken = "Textures/UI/Market/" + Path.GetFileNameWithoutExtension(fileName);
                    bool foundRefBlock = false;
                    bool foundExactSliceBlock = false;
                    foreach (Match block in Regex.Matches(ussNoComments, @"([^{}]+)\{([^{}]*)\}"))
                    {
                        string selector = block.Groups[1].Value.Trim();
                        string body = block.Groups[2].Value;
                        if (body.IndexOf(resToken, StringComparison.Ordinal) < 0)
                            continue;
                        foundRefBlock = true;
                        bool hasAnySlice = body.IndexOf("-unity-slice-", StringComparison.Ordinal) >= 0;
                        if (!hasAnySlice && (selector.Contains(":hover") || selector.Contains(":active")))
                            continue;

                        StringAssert.Contains("-unity-slice-left: " + parts[0] + ";", body,
                            "USS slice-left mismatch for " + resToken + " in " + selector);
                        StringAssert.Contains("-unity-slice-right: " + parts[2] + ";", body,
                            "USS slice-right mismatch for " + resToken + " in " + selector);
                        StringAssert.Contains("-unity-slice-top: " + parts[3] + ";", body,
                            "USS slice-top mismatch for " + resToken + " in " + selector);
                        StringAssert.Contains("-unity-slice-bottom: " + parts[1] + ";", body,
                            "USS slice-bottom mismatch for " + resToken + " in " + selector);
                        foundExactSliceBlock = true;
                    }

                    Assert.IsTrue(foundRefBlock && foundExactSliceBlock,
                        "No base USS block found declaring exact 9-slice borders for: " + resToken);
                }
                else
                {
                    Assert.AreEqual("0,0,0,0", actualBorder,
                        "Non-9-slice market PNG should have zero spriteBorder: " + fileName);
                }

                string guid = ExtractValidLowercaseGuid(metaPath);
                Assert.IsFalse(marketGuids.ContainsKey(guid),
                    "Duplicate market GUID '" + guid + "' between " + fileName + ".meta and " + (marketGuids.ContainsKey(guid) ? marketGuids[guid] : ""));
                marketGuids[guid] = "Textures/UI/Market/" + fileName + ".meta";
            }

            // Confirm zero GUID collisions across ALL Textures/UI/**/*.meta.
            var seenUiGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string metaFile in Directory.GetFiles(uiTexturesRoot, "*.meta", SearchOption.AllDirectories))
            {
                Match m = MetaGuidRx.Match(File.ReadAllText(metaFile, Encoding.UTF8));
                if (!m.Success) continue;
                string guid = m.Groups[1].Value;
                Assert.IsFalse(seenUiGuids.ContainsKey(guid),
                    "Duplicate UI texture GUID '" + guid + "' in " + metaFile + " and " + (seenUiGuids.ContainsKey(guid) ? seenUiGuids[guid] : ""));
                seenUiGuids[guid] = metaFile;
            }
        }

        [Test]
        public void GlobalMarketGamification_RankDealFeaturedMissionsAndZeroSobMint()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            // 1) Pure-Core cosmetic-only static guard on GlobalMarketGamification.cs.
            string gamifRaw = ReadAssetText(assetsRoot, "Scripts/Core/Market/GlobalMarketGamification.cs");
            string gamifCode = StripCSharpComments(gamifRaw);
            Assert.IsEmpty(FindForbiddenUnicodeInCSharpCode(gamifRaw, "GlobalMarketGamification.cs"));
            string[] forbiddenTokens = { "UnityEngine", "Dictionary<", "Wallet", "SobBalance", "AddSob", "AddCoins", "GrantItem", "Inventory" };
            for (int i = 0; i < forbiddenTokens.Length; i++)
            {
                StringAssert.DoesNotContain(forbiddenTokens[i], gamifCode,
                    "GlobalMarketGamification.cs must stay pure-Core and never touch currencies/inventory: " + forbiddenTokens[i]);
            }

            Assert.AreEqual(0.05f, GlobalMarketRules.TaxRate, 0.0001f);

            // 2) Rank thresholds, volume XP cap, and rank asset paths on disk.
            Assert.AreEqual(0, GlobalMarketGamification.BronzeMinXp);
            Assert.AreEqual(150, GlobalMarketGamification.SilverMinXp);
            Assert.AreEqual(450, GlobalMarketGamification.GoldMinXp);
            Assert.AreEqual(1050, GlobalMarketGamification.PlatinumMinXp);
            Assert.AreEqual(2200, GlobalMarketGamification.SovereignMinXp);
            Assert.AreEqual(120, GlobalMarketGamification.MaxTrackedHistoryIds);
            Assert.AreEqual(3, GlobalMarketGamification.DailyMissionCount);

            MerchantProfile nullProfile = GlobalMarketGamification.ComputeProfile(null);
            Assert.AreEqual(0, nullProfile.Xp);
            Assert.AreEqual(MerchantRankTier.Bronze, nullProfile.Tier);
            Assert.AreEqual(150, nullProfile.NextTierXp);
            Assert.AreEqual(0f, nullProfile.Progress01, 0.0001f);
            Assert.IsFalse(nullProfile.IsMaxTier);
            Assert.AreEqual("market.rank.bronze", nullProfile.TitleKey);
            Assert.AreEqual("market.rank.silver", nullProfile.NextTitleKey);

            int[] xpChecks = { 0, 75, 149, 150, 449, 450, 1049, 1050, 2199, 2200, 5000 };
            MerchantRankTier[] expectedTiers =
            {
                MerchantRankTier.Bronze, MerchantRankTier.Bronze, MerchantRankTier.Bronze,
                MerchantRankTier.Silver, MerchantRankTier.Silver,
                MerchantRankTier.Gold, MerchantRankTier.Gold,
                MerchantRankTier.Platinum, MerchantRankTier.Platinum,
                MerchantRankTier.Sovereign, MerchantRankTier.Sovereign
            };
            for (int i = 0; i < xpChecks.Length; i++)
            {
                var st = new MerchantProgressState { BonusMissionXp = xpChecks[i] };
                MerchantProfile p = GlobalMarketGamification.ComputeProfile(st);
                Assert.AreEqual(expectedTiers[i], p.Tier, "Wrong rank tier at XP=" + xpChecks[i]);
                if (xpChecks[i] == 75)
                    Assert.AreEqual(0.5f, p.Progress01, 0.0001f);
                if (xpChecks[i] >= 2200)
                {
                    Assert.IsTrue(p.IsMaxTier);
                    Assert.AreEqual(1f, p.Progress01, 0.0001f);
                    Assert.AreEqual(string.Empty, p.NextTitleKey);
                }
            }

            // Volume XP cap: 1 purchase with 100,000 SOB caps volume XP at 60 (total = 40 + 60 = 100).
            var cappedState = new MerchantProgressState
            {
                TotalPurchases = 1,
                TotalVolumeSob = 100000L
            };
            Assert.AreEqual(
                GlobalMarketGamification.XpPerPurchase + GlobalMarketGamification.MaxVolumeXpPerTrade,
                GlobalMarketGamification.ComputeProfile(cappedState).Xp);

            // Below cap: 1 purchase + 1 sale + 1500 SOB => 40 + 55 + (1500/50) = 125 XP.
            var uncappedState = new MerchantProgressState
            {
                TotalPurchases = 1,
                TotalSales = 1,
                TotalVolumeSob = 1500L
            };
            Assert.AreEqual(
                GlobalMarketGamification.XpPerPurchase + GlobalMarketGamification.XpPerSale + 30,
                GlobalMarketGamification.ComputeProfile(uncappedState).Xp);

            foreach (MerchantRankTier tier in Enum.GetValues(typeof(MerchantRankTier)))
            {
                string assetPath = GlobalMarketGamification.GetRankAssetPath(tier);
                string fullPng = Path.Combine(resourcesRoot, assetPath.Replace('/', Path.DirectorySeparatorChar) + ".png");
                Assert.IsTrue(File.Exists(fullPng) && new FileInfo(fullPng).Length > 200L,
                    "Rank emblem PNG missing on disk for " + tier + ": " + fullPng);
            }

            // 3) EvaluateDeal boundary tests & cross-multiplication precision.
            Assert.AreEqual(MarketDealSignal.None, GlobalMarketGamification.EvaluateDeal(50, 0).Signal);
            Assert.AreEqual(MarketDealSignal.None, GlobalMarketGamification.EvaluateDeal(50, -10).Signal);
            Assert.AreEqual(MarketDealSignal.None, GlobalMarketGamification.EvaluateDeal(0, 100).Signal);
            Assert.AreEqual(MarketDealSignal.None, GlobalMarketGamification.EvaluateDeal(-5, 100).Signal);

            MarketDealEvaluation d80 = GlobalMarketGamification.EvaluateDeal(80, 100);
            Assert.AreEqual(MarketDealSignal.HotDeal, d80.Signal);
            Assert.AreEqual(20, d80.DiscountPercent);
            Assert.IsTrue(GlobalMarketGamification.IsGoodDeal(d80.Signal));

            MarketDealEvaluation d81 = GlobalMarketGamification.EvaluateDeal(81, 100);
            Assert.AreEqual(MarketDealSignal.GoodPrice, d81.Signal);
            Assert.AreEqual(19, d81.DiscountPercent);
            Assert.IsTrue(GlobalMarketGamification.IsGoodDeal(d81.Signal));

            MarketDealEvaluation d95 = GlobalMarketGamification.EvaluateDeal(95, 100);
            Assert.AreEqual(MarketDealSignal.GoodPrice, d95.Signal);
            Assert.AreEqual(5, d95.DiscountPercent);
            Assert.IsTrue(GlobalMarketGamification.IsGoodDeal(d95.Signal));

            MarketDealEvaluation d96 = GlobalMarketGamification.EvaluateDeal(96, 100);
            Assert.AreEqual(MarketDealSignal.Fair, d96.Signal);
            Assert.AreEqual(4, d96.DiscountPercent);
            Assert.IsFalse(GlobalMarketGamification.IsGoodDeal(d96.Signal));

            MarketDealEvaluation d112 = GlobalMarketGamification.EvaluateDeal(112, 100);
            Assert.AreEqual(MarketDealSignal.Fair, d112.Signal);
            Assert.AreEqual(-12, d112.DiscountPercent);
            Assert.IsFalse(GlobalMarketGamification.IsGoodDeal(d112.Signal));

            MarketDealEvaluation d113 = GlobalMarketGamification.EvaluateDeal(113, 100);
            Assert.AreEqual(MarketDealSignal.Above, d113.Signal);
            Assert.AreEqual(-13, d113.DiscountPercent);
            Assert.IsFalse(GlobalMarketGamification.IsGoodDeal(d113.Signal));

            // Exact cross-multiplication boundary: 56 / 50 == 1.12 exactly -> Fair; 57 / 50 -> Above; 40 / 50 -> HotDeal.
            Assert.AreEqual(MarketDealSignal.Fair, GlobalMarketGamification.EvaluateDeal(56, 50).Signal);
            Assert.AreEqual(MarketDealSignal.Above, GlobalMarketGamification.EvaluateDeal(57, 50).Signal);
            Assert.AreEqual(MarketDealSignal.HotDeal, GlobalMarketGamification.EvaluateDeal(40, 50).Signal);

            // 4) ResolveReferencePrice precedence: explicit AvgPrice -> peer avg excl. self -> catalog fallback.
            Assert.AreEqual(0, GlobalMarketGamification.ResolveReferencePrice(null, null, null));
            var targetListing = new MarketListing { Id = "l_self", ItemId = "pot_heal", UnitPriceSob = 10, Quantity = 1, RemainingQty = 1, Status = "active" };
            var peers = new List<MarketListing>
            {
                targetListing,
                new MarketListing { Id = "l_p1", ItemId = "pot_heal", UnitPriceSob = 100, Quantity = 1, RemainingQty = 1, Status = "active" },
                new MarketListing { Id = "l_p2", ItemId = "pot_heal", UnitPriceSob = 200, Quantity = 1, RemainingQty = 1, Status = "active" },
                new MarketListing { Id = "l_sold", ItemId = "pot_heal", UnitPriceSob = 900, Quantity = 1, RemainingQty = 1, Status = "sold" },
                new MarketListing { Id = "l_other", ItemId = "ore_iron", UnitPriceSob = 500, Quantity = 1, RemainingQty = 1, Status = "active" }
            };
            var stats = new MarketItemPriceStats { ItemId = "pot_heal", AvgPrice = 321 };
            Assert.AreEqual(321, GlobalMarketGamification.ResolveReferencePrice(targetListing, stats, peers, _ => 77));
            Assert.AreEqual(150, GlobalMarketGamification.ResolveReferencePrice(targetListing, new MarketItemPriceStats { AvgPrice = 0 }, peers, _ => 77));
            Assert.AreEqual(77, GlobalMarketGamification.ResolveReferencePrice(targetListing, null, new List<MarketListing> { targetListing }, _ => 77));
            int expectedPotBase = GlobalMarketRules.ComputeSuggestedUnitPrice(RequireItem("pot_heal"), ItemQuality.Normal, null);
            Assert.AreEqual(expectedPotBase, GlobalMarketGamification.ResolveReferencePrice(targetListing, null, null, null));
            Assert.AreEqual(0, GlobalMarketGamification.ResolveReferencePrice(
                new MarketListing { Id = "u1", ItemId = "unknown_item_xyz", UnitPriceSob = 10, Status = "active", RemainingQty = 1 },
                null,
                null,
                null));

            // 5) SelectFeaturedListing prefers non-own and higher deal/rarity scores.
            Assert.IsNull(GlobalMarketGamification.SelectFeaturedListing(null, "acct_me", null));
            Assert.IsNull(GlobalMarketGamification.SelectFeaturedListing(new List<MarketListing>(), "acct_me", null));

            var ownHotRare = new MarketListing { Id = "f_own", SellerAccountId = "acct_me", ItemId = "eq_sword_iron", Category = "equipment", EquipSlot = "Weapon", RarityTier = 5, Quality = 3, UnitPriceSob = 50, RemainingQty = 1, Quantity = 1, Status = "active", CreatedAtMs = 5000L };
            var otherCommon = new MarketListing { Id = "f_common", SellerAccountId = "acct_a", ItemId = "ore_iron", Category = "minerals", RarityTier = 0, Quality = 0, UnitPriceSob = 150, RemainingQty = 1, Quantity = 1, Status = "active", CreatedAtMs = 4000L };
            var otherHotRare = new MarketListing { Id = "f_rare", SellerAccountId = "acct_b", ItemId = "eq_plasmablade", Category = "equipment", EquipSlot = "Weapon", RarityTier = 4, Quality = 2, UnitPriceSob = 60, RemainingQty = 1, Quantity = 1, Status = "active", CreatedAtMs = 4500L };

            FeaturedListingResult pick = GlobalMarketGamification.SelectFeaturedListing(
                new List<MarketListing> { ownHotRare, otherCommon, otherHotRare },
                "acct_me",
                l => l.Id == "f_common"
                    ? GlobalMarketGamification.EvaluateDeal(150, 100)
                    : GlobalMarketGamification.EvaluateDeal(60, 100));
            Assert.IsNotNull(pick);
            Assert.AreEqual("f_rare", pick.Listing.Id, "SelectFeaturedListing must skip own listings when non-own exist and pick highest score.");

            FeaturedListingResult ownFallback = GlobalMarketGamification.SelectFeaturedListing(
                new List<MarketListing> { ownHotRare },
                "acct_me",
                _ => GlobalMarketGamification.EvaluateDeal(50, 100));
            Assert.IsNotNull(ownFallback);
            Assert.AreEqual("f_own", ownFallback.Listing.Id, "SelectFeaturedListing should fall back to own listing if only own exist.");

            // 6) EnsureDailyMissions determinism, rotation, and corrupt-set repair.
            const long day0Ms = 1767139200000L; // 2025-12-31T00:00:00Z
            const long msPerDay = 86400000L;
            var poolIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (MarketDailyMissionDefinition def in GlobalMarketGamification.GetDailyMissionPool())
                poolIds.Add(def.Id);

            var detA = new MerchantProgressState();
            var detB = new MerchantProgressState();
            GlobalMarketGamification.EnsureDailyMissions(detA, day0Ms);
            GlobalMarketGamification.EnsureDailyMissions(detB, day0Ms);
            CollectionAssert.AreEqual(detA.DailyMissionIds, detB.DailyMissionIds);
            Assert.AreEqual(3, detA.DailyMissionIds.Count);

            var distinctDaySets = new HashSet<string>(StringComparer.Ordinal);
            for (int d = 0; d < 30; d++)
            {
                var st = new MerchantProgressState();
                GlobalMarketGamification.EnsureDailyMissions(st, day0Ms + d * msPerDay);
                Assert.AreEqual(3, st.DailyMissionIds.Count);
                var dayUnique = new HashSet<string>(st.DailyMissionIds, StringComparer.Ordinal);
                Assert.AreEqual(3, dayUnique.Count, "Daily missions must be 3 distinct entries on day offset " + d);
                foreach (string mid in dayUnique)
                    Assert.IsTrue(poolIds.Contains(mid), "Unknown mission ID generated: " + mid);
                distinctDaySets.Add(string.Join(",", st.DailyMissionIds));
            }

            Assert.Greater(distinctDaySets.Count, 1, "Daily missions must rotate across consecutive UTC days.");

            var corrupt = new MerchantProgressState
            {
                DailyDayKeyUtc = GlobalMarketGamification.GetUtcDayKey(day0Ms),
                DailyMissionIds = new List<string> { "list_2", "list_2", "bad_id" }
            };
            GlobalMarketGamification.EnsureDailyMissions(corrupt, day0Ms);
            CollectionAssert.AreEqual(detA.DailyMissionIds, corrupt.DailyMissionIds, "Corrupt daily set must repair deterministically.");

            // 7) Recording idempotency, 120-ID cap, trade streak, SyncFromHistory, and cosmetic-only claim.
            var progress = new MerchantProgressState();
            GlobalMarketGamification.RecordListingCreated(progress, "lst_1", MarketCategory.Equipment, day0Ms);
            GlobalMarketGamification.RecordListingCreated(progress, "lst_1", MarketCategory.Equipment, day0Ms);
            Assert.AreEqual(1, progress.TotalListingsCreated);

            GlobalMarketGamification.RecordPurchase(progress, "sale_1", MarketCategory.Equipment, 200L, MarketDealSignal.HotDeal, day0Ms);
            GlobalMarketGamification.RecordPurchase(progress, "sale_1", MarketCategory.Equipment, 200L, MarketDealSignal.HotDeal, day0Ms);
            Assert.AreEqual(1, progress.TotalPurchases);
            Assert.AreEqual(1, progress.TotalDealsSniped);
            Assert.AreEqual(200L, progress.TotalVolumeSob);
            Assert.AreEqual(1, progress.StreakDays);

            // Same day purchase keeps streak = 1; Fair deal does not increment DealsSniped.
            GlobalMarketGamification.RecordPurchase(progress, "sale_2", MarketCategory.Potions, 100L, MarketDealSignal.Fair, day0Ms + 3600000L);
            Assert.AreEqual(2, progress.TotalPurchases);
            Assert.AreEqual(1, progress.TotalDealsSniped);
            Assert.AreEqual(1, progress.StreakDays);

            // Consecutive day sale increments streak to 2; day+2 increments to 3; gap resets to 1.
            GlobalMarketGamification.RecordSale(progress, "sale_3", MarketCategory.Minerals, 300L, day0Ms + msPerDay);
            GlobalMarketGamification.RecordSale(progress, "sale_3", MarketCategory.Minerals, 300L, day0Ms + msPerDay);
            Assert.AreEqual(1, progress.TotalSales);
            Assert.AreEqual(600L, progress.TotalVolumeSob);
            Assert.AreEqual(2, progress.StreakDays);
            GlobalMarketGamification.RecordSale(progress, "sale_4", MarketCategory.Minerals, 100L, day0Ms + 2 * msPerDay);
            Assert.AreEqual(3, progress.StreakDays);
            GlobalMarketGamification.RecordSale(progress, "sale_5", MarketCategory.Minerals, 100L, day0Ms + 5 * msPerDay);
            Assert.AreEqual(1, progress.StreakDays);

            // 120-ID cap on CountedSaleIds and CountedListingIds.
            var capTest = new MerchantProgressState();
            for (int i = 0; i < 150; i++)
            {
                string id = "s_" + i.ToString("D3", CultureInfo.InvariantCulture);
                GlobalMarketGamification.RecordPurchase(capTest, id, MarketCategory.Other, 10L, MarketDealSignal.None, day0Ms);
                GlobalMarketGamification.RecordListingCreated(capTest, "l_" + i.ToString("D3", CultureInfo.InvariantCulture), MarketCategory.Other, day0Ms);
            }

            Assert.AreEqual(120, capTest.CountedSaleIds.Count);
            Assert.IsFalse(capTest.CountedSaleIds.Contains("s_000"));
            Assert.IsTrue(capTest.CountedSaleIds.Contains("s_149"));
            Assert.AreEqual(120, capTest.CountedListingIds.Count);
            Assert.IsFalse(capTest.CountedListingIds.Contains("l_000"));
            Assert.IsTrue(capTest.CountedListingIds.Contains("l_149"));

            // SyncFromHistory: chronological streak ordering, account filtering, today-only daily mission advance, idempotency.
            var synced = new MerchantProgressState();
            var histListings = new List<MarketListing>
            {
                new MarketListing { Id = "hl_old", SellerAccountId = "acct_me", Category = "potions", CreatedAtMs = day0Ms - msPerDay },
                new MarketListing { Id = "hl_today", SellerAccountId = "acct_me", Category = "equipment", CreatedAtMs = day0Ms },
                new MarketListing { Id = "hl_other", SellerAccountId = "acct_other", Category = "equipment", CreatedAtMs = day0Ms }
            };
            var histSales = new List<MarketSaleRecord>
            {
                new MarketSaleRecord { Id = "hs_day2", BuyerAccountId = "acct_me", SellerAccountId = "acct_other", Category = "potions", UnitPriceSob = 50, Quantity = 2, TotalSob = 100L, SoldAtMs = day0Ms },
                new MarketSaleRecord { Id = "hs_day1", BuyerAccountId = "acct_other", SellerAccountId = "acct_me", Category = "minerals", UnitPriceSob = 40, Quantity = 1, TotalSob = 40L, SoldAtMs = day0Ms - msPerDay },
                new MarketSaleRecord { Id = "hs_unrelated", BuyerAccountId = "acct_x", SellerAccountId = "acct_y", Category = "minerals", UnitPriceSob = 999, Quantity = 1, TotalSob = 999L, SoldAtMs = day0Ms }
            };
            GlobalMarketGamification.SyncFromHistory(synced, histListings, histSales, "acct_me", day0Ms);
            Assert.AreEqual(2, synced.TotalListingsCreated);
            Assert.AreEqual(1, synced.TotalPurchases);
            Assert.AreEqual(1, synced.TotalSales);
            Assert.AreEqual(140L, synced.TotalVolumeSob);
            Assert.AreEqual(2, synced.StreakDays);

            // Second sync is completely idempotent.
            GlobalMarketGamification.SyncFromHistory(synced, histListings, histSales, "acct_me", day0Ms);
            Assert.AreEqual(2, synced.TotalListingsCreated);
            Assert.AreEqual(1, synced.TotalPurchases);
            Assert.AreEqual(1, synced.TotalSales);
            Assert.AreEqual(140L, synced.TotalVolumeSob);

            // Yesterday-only history updates lifetime totals/streak without advancing today's daily missions.
            var yesterdayOnly = new MerchantProgressState();
            GlobalMarketGamification.SyncFromHistory(
                yesterdayOnly,
                new List<MarketListing>
                {
                    new MarketListing { Id = "hy_1", SellerAccountId = "acct_me", Category = "equipment", CreatedAtMs = day0Ms - msPerDay }
                },
                new List<MarketSaleRecord>
                {
                    new MarketSaleRecord { Id = "hys_1", BuyerAccountId = "acct_me", SellerAccountId = "acct_other", Category = "equipment", UnitPriceSob = 600, Quantity = 1, TotalSob = 600L, SoldAtMs = day0Ms - msPerDay }
                },
                "acct_me",
                day0Ms);
            Assert.AreEqual(1, yesterdayOnly.TotalListingsCreated);
            Assert.AreEqual(1, yesterdayOnly.TotalPurchases);
            Assert.AreEqual(600L, yesterdayOnly.TotalVolumeSob);
            for (int i = 0; i < yesterdayOnly.DailyMissionProgress.Count; i++)
                Assert.AreEqual(0, yesterdayOnly.DailyMissionProgress[i], "Yesterday history must not advance today's daily mission progress.");

            // TryClaimDailyMission updates ONLY BonusMissionXp and UnlockedBadges (never SOB/trade counters).
            var claimState = new MerchantProgressState();
            List<MarketDailyMissionSnapshot> daily = GlobalMarketGamification.GetDailyMissions(claimState, day0Ms);
            Assert.AreEqual(3, daily.Count);
            MarketDailyMissionSnapshot targetMission = daily[0];
            Assert.IsFalse(GlobalMarketGamification.TryClaimDailyMission(claimState, targetMission.Id, day0Ms),
                "Uncompleted daily mission must not be claimable.");

            MarketDailyMissionDefinition targetDef = GlobalMarketGamification.GetDailyMissionPool()
                .Find(m => string.Equals(m.Id, targetMission.Id, StringComparison.Ordinal));
            Assert.IsNotNull(targetDef);

            for (int step = 0; step < Math.Max(3, targetDef.Target); step++)
            {
                string sid = "cm_" + step.ToString(CultureInfo.InvariantCulture);
                if (targetDef.Kind == "list")
                    GlobalMarketGamification.RecordListingCreated(claimState, sid, MarketCategory.Potions, day0Ms);
                else if (targetDef.Kind == "buy" || targetDef.Kind == "deal" || targetDef.Kind == "trade")
                    GlobalMarketGamification.RecordPurchase(claimState, sid, MarketCategory.Potions, 100L, MarketDealSignal.HotDeal, day0Ms);
                else if (targetDef.Kind == "sell")
                    GlobalMarketGamification.RecordSale(claimState, sid, MarketCategory.Potions, 100L, day0Ms);
                else if (targetDef.Kind == "equip")
                    GlobalMarketGamification.RecordPurchase(claimState, sid, MarketCategory.Equipment, 100L, MarketDealSignal.Fair, day0Ms);
                else if (targetDef.Kind == "volume")
                {
                    GlobalMarketGamification.RecordPurchase(claimState, sid, MarketCategory.Potions, targetDef.Target, MarketDealSignal.Fair, day0Ms);
                    break;
                }
            }

            long volBeforeClaim = claimState.TotalVolumeSob;
            int buysBeforeClaim = claimState.TotalPurchases;
            int salesBeforeClaim = claimState.TotalSales;
            int listsBeforeClaim = claimState.TotalListingsCreated;
            int snipesBeforeClaim = claimState.TotalDealsSniped;

            Assert.IsTrue(GlobalMarketGamification.TryClaimDailyMission(claimState, targetDef.Id, day0Ms));
            Assert.AreEqual(targetDef.RewardXp, claimState.BonusMissionXp);
            CollectionAssert.Contains(claimState.UnlockedBadges, targetDef.BadgeId);
            Assert.AreEqual(volBeforeClaim, claimState.TotalVolumeSob);
            Assert.AreEqual(buysBeforeClaim, claimState.TotalPurchases);
            Assert.AreEqual(salesBeforeClaim, claimState.TotalSales);
            Assert.AreEqual(listsBeforeClaim, claimState.TotalListingsCreated);
            Assert.AreEqual(snipesBeforeClaim, claimState.TotalDealsSniped);
            Assert.AreEqual(0.05f, GlobalMarketRules.TaxRate, 0.0001f);

            // Second claim rejected.
            Assert.IsFalse(GlobalMarketGamification.TryClaimDailyMission(claimState, targetDef.Id, day0Ms));
            Assert.AreEqual(targetDef.RewardXp, claimState.BonusMissionXp);
            Assert.AreEqual(1, claimState.UnlockedBadges.Count);
        }

        [Test]
        public void GlobalMarketGamification_WatermarksPreventRecountAndApplyServerSnapshot()
        {
            const long day0Ms = 1767139200000L; // 2025-12-31T00:00:00Z
            const long msPerDay = 86400000L;
            long baseTs = day0Ms - msPerDay;

            // Direct whitespace/null ID rejection.
            var blankCheck = new MerchantProgressState();
            string[] badIds = { null, "", "   " };
            for (int i = 0; i < badIds.Length; i++)
            {
                GlobalMarketGamification.RecordListingCreated(blankCheck, badIds[i], MarketCategory.Potions, day0Ms);
                GlobalMarketGamification.RecordPurchase(blankCheck, badIds[i], MarketCategory.Potions, 100L, MarketDealSignal.HotDeal, day0Ms);
                GlobalMarketGamification.RecordSale(blankCheck, badIds[i], MarketCategory.Potions, 100L, day0Ms);
            }

            Assert.AreEqual(0, blankCheck.TotalListingsCreated);
            Assert.AreEqual(0, blankCheck.TotalPurchases);
            Assert.AreEqual(0, blankCheck.TotalSales);
            Assert.AreEqual(0L, blankCheck.TotalVolumeSob);
            Assert.AreEqual(0, blankCheck.CountedListingIds.Count);
            Assert.AreEqual(0, blankCheck.CountedSaleIds.Count);

            // Build 150 listings and 150 sales supplied in reverse chronological order plus whitespace IDs.
            var listings = new List<MarketListing>();
            var sales = new List<MarketSaleRecord>();
            for (int i = 149; i >= 0; i--)
            {
                string suffix = i.ToString("D3", CultureInfo.InvariantCulture);
                long ts = baseTs + i * 1000L;
                listings.Add(new MarketListing
                {
                    Id = "wl_" + suffix,
                    SellerAccountId = "acct_me",
                    Category = "potions",
                    CreatedAtMs = ts
                });

                bool isBuyer = (i % 2) == 0;
                sales.Add(new MarketSaleRecord
                {
                    Id = "ws_" + suffix,
                    BuyerAccountId = isBuyer ? "acct_me" : "acct_other",
                    SellerAccountId = isBuyer ? "acct_other" : "acct_me",
                    Category = "minerals",
                    UnitPriceSob = 10,
                    Quantity = 1,
                    TotalSob = 10L,
                    SoldAtMs = ts
                });
            }

            listings.Add(new MarketListing { Id = "", SellerAccountId = "acct_me", Category = "potions", CreatedAtMs = baseTs + 200000L });
            listings.Add(new MarketListing { Id = "   ", SellerAccountId = "acct_me", Category = "potions", CreatedAtMs = baseTs + 201000L });
            sales.Add(new MarketSaleRecord { Id = "", BuyerAccountId = "acct_me", SellerAccountId = "acct_other", TotalSob = 500L, SoldAtMs = baseTs + 200000L });
            sales.Add(new MarketSaleRecord { Id = "   ", BuyerAccountId = "acct_other", SellerAccountId = "acct_me", TotalSob = 500L, SoldAtMs = baseTs + 201000L });

            var state = new MerchantProgressState();
            GlobalMarketGamification.SyncFromHistory(state, listings, sales, "acct_me", day0Ms);

            long expectedWatermark = baseTs + 149L * 1000L;
            Assert.AreEqual(150, state.TotalListingsCreated);
            Assert.AreEqual(75, state.TotalPurchases);
            Assert.AreEqual(75, state.TotalSales);
            Assert.AreEqual(1500L, state.TotalVolumeSob);
            Assert.AreEqual(GlobalMarketGamification.MaxTrackedHistoryIds, state.CountedListingIds.Count);
            Assert.AreEqual(GlobalMarketGamification.MaxTrackedHistoryIds, state.CountedSaleIds.Count);
            // Reverse input sorted chronologically leaves newest 120 (030..149) and evicts oldest 30 (000..029).
            Assert.IsFalse(state.CountedListingIds.Contains("wl_000"));
            Assert.IsTrue(state.CountedListingIds.Contains("wl_030"));
            Assert.IsTrue(state.CountedListingIds.Contains("wl_149"));
            Assert.IsFalse(state.CountedSaleIds.Contains("ws_000"));
            Assert.IsTrue(state.CountedSaleIds.Contains("ws_030"));
            Assert.IsTrue(state.CountedSaleIds.Contains("ws_149"));
            Assert.AreEqual(expectedWatermark, state.LastCountedListingAtMs);
            Assert.AreEqual(expectedWatermark, state.LastCountedSaleAtMs);

            // Re-syncing identical history must NOT double count evicted older rows (000..029).
            GlobalMarketGamification.SyncFromHistory(state, listings, sales, "acct_me", day0Ms);
            Assert.AreEqual(150, state.TotalListingsCreated);
            Assert.AreEqual(75, state.TotalPurchases);
            Assert.AreEqual(75, state.TotalSales);
            Assert.AreEqual(1500L, state.TotalVolumeSob);
            Assert.AreEqual(expectedWatermark, state.LastCountedListingAtMs);
            Assert.AreEqual(expectedWatermark, state.LastCountedSaleAtMs);

            // A brand-new event past the watermark is counted once and advances the watermark.
            long newerTs = baseTs + 150L * 1000L;
            listings.Add(new MarketListing { Id = "wl_150", SellerAccountId = "acct_me", Category = "equipment", CreatedAtMs = newerTs });
            sales.Add(new MarketSaleRecord { Id = "ws_150", BuyerAccountId = "acct_me", SellerAccountId = "acct_other", Category = "equipment", TotalSob = 10L, SoldAtMs = newerTs });
            GlobalMarketGamification.SyncFromHistory(state, listings, sales, "acct_me", day0Ms);
            Assert.AreEqual(151, state.TotalListingsCreated);
            Assert.AreEqual(76, state.TotalPurchases);
            Assert.AreEqual(75, state.TotalSales);
            Assert.AreEqual(1510L, state.TotalVolumeSob);
            Assert.AreEqual(newerTs, state.LastCountedListingAtMs);
            Assert.AreEqual(newerTs, state.LastCountedSaleAtMs);

            // ApplyServerSnapshot null safety.
            GlobalMarketGamification.ApplyServerSnapshot(null, state, day0Ms);
            GlobalMarketGamification.ApplyServerSnapshot(state, null, day0Ms);

            // ApplyServerSnapshot keeps higher local watermarks, clones lists (no aliasing), sets ServerSynced=true.
            var target = new MerchantProgressState
            {
                LastCountedSaleAtMs = day0Ms + 5000L,
                LastCountedListingAtMs = day0Ms + 6000L,
                CountedSaleIds = new List<string> { "local_sale_1" },
                CountedListingIds = new List<string> { "local_list_1" }
            };
            var snapshot = new MerchantProgressState
            {
                TotalListingsCreated = 9,
                TotalPurchases = 4,
                TotalSales = 7,
                TotalVolumeSob = 4200L,
                TotalDealsSniped = 2,
                BonusMissionXp = 250,
                StreakDays = 3,
                LastTradeDayKeyUtc = GlobalMarketGamification.GetUtcDayKey(day0Ms),
                DailyDayKeyUtc = GlobalMarketGamification.GetUtcDayKey(day0Ms),
                DailyMissionIds = new List<string> { "list_2", "buy_1", "sell_1" },
                DailyMissionProgress = new List<int> { 2, 1, 0 },
                DailyMissionClaimed = new List<bool> { true, false, false },
                UnlockedBadges = new List<string> { "badge_market_list_2" },
                CountedSaleIds = new List<string> { "srv_sale_1" },
                CountedListingIds = new List<string> { "srv_list_1" },
                LastCountedSaleAtMs = day0Ms + 1000L,
                LastCountedListingAtMs = day0Ms + 2000L,
                ServerSynced = false,
                ServerUpdatedAtMs = day0Ms + 9000L
            };

            GlobalMarketGamification.ApplyServerSnapshot(target, snapshot, day0Ms);
            Assert.IsTrue(target.ServerSynced);
            Assert.AreEqual(day0Ms + 9000L, target.ServerUpdatedAtMs);
            Assert.AreEqual(9, target.TotalListingsCreated);
            Assert.AreEqual(4, target.TotalPurchases);
            Assert.AreEqual(7, target.TotalSales);
            Assert.AreEqual(4200L, target.TotalVolumeSob);
            Assert.AreEqual(2, target.TotalDealsSniped);
            Assert.AreEqual(250, target.BonusMissionXp);
            Assert.AreEqual(3, target.StreakDays);
            Assert.AreEqual(day0Ms + 5000L, target.LastCountedSaleAtMs);
            Assert.AreEqual(day0Ms + 6000L, target.LastCountedListingAtMs);
            CollectionAssert.AreEqual(new[] { "srv_sale_1" }, target.CountedSaleIds);
            CollectionAssert.AreEqual(new[] { "srv_list_1" }, target.CountedListingIds);

            // Mutating snapshot lists must not alias into target.
            snapshot.DailyMissionIds.Add("extra");
            snapshot.DailyMissionProgress[0] = 99;
            snapshot.DailyMissionClaimed[1] = true;
            snapshot.UnlockedBadges.Add("mutated_badge");
            snapshot.CountedSaleIds.Add("mutated_sale");
            snapshot.CountedListingIds.Add("mutated_list");
            Assert.AreEqual(3, target.DailyMissionIds.Count);
            Assert.AreEqual(2, target.DailyMissionProgress[0]);
            Assert.IsFalse(target.DailyMissionClaimed[1]);
            CollectionAssert.AreEqual(new[] { "badge_market_list_2" }, target.UnlockedBadges);
            CollectionAssert.AreEqual(new[] { "srv_sale_1" }, target.CountedSaleIds);
            CollectionAssert.AreEqual(new[] { "srv_list_1" }, target.CountedListingIds);

            // Higher snapshot watermarks win via Math.Max, empty snapshot IDs preserve target IDs,
            // and empty daily missions trigger EnsureDailyMissions.
            var emptyDailySnapshot = new MerchantProgressState
            {
                LastCountedSaleAtMs = day0Ms + 15000L,
                LastCountedListingAtMs = day0Ms + 16000L,
                ServerUpdatedAtMs = day0Ms + 17000L
            };
            GlobalMarketGamification.ApplyServerSnapshot(target, emptyDailySnapshot, day0Ms);
            Assert.AreEqual(day0Ms + 15000L, target.LastCountedSaleAtMs);
            Assert.AreEqual(day0Ms + 16000L, target.LastCountedListingAtMs);
            CollectionAssert.AreEqual(new[] { "srv_sale_1" }, target.CountedSaleIds);
            CollectionAssert.AreEqual(new[] { "srv_list_1" }, target.CountedListingIds);
            Assert.AreEqual(GlobalMarketGamification.DailyMissionCount, target.DailyMissionIds.Count);
            Assert.AreEqual(GlobalMarketGamification.GetUtcDayKey(day0Ms), target.DailyDayKeyUtc);
        }

        [Test]
        public void GlobalMarketWiring_EnumDeferredScriptsEntryPointsAndServer()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string repoRoot = ResolveRepoRoot(assetsRoot);

            // 1) ExclusivePanelId.GlobalMarket = 24 and NOT treated as a frontend blocking/menu screen.
            string themeMgrRaw = ReadAssetText(assetsRoot, "Scripts/Presentation/UI/UIThemeAndPanelManager.cs");
            string themeMgr = StripCSharpComments(themeMgrRaw);
            Assert.IsTrue(Regex.IsMatch(themeMgr, @"\bGlobalMarket\s*=\s*24\b"),
                "UIThemeAndPanelManager.cs must declare ExclusivePanelId.GlobalMarket = 24.");
            string blockingBody = ExtractExpressionOrBlockBody(
                themeMgr,
                @"public\s+bool\s+IsBlockingFrontendScreenOpen\b",
                "IsBlockingFrontendScreenOpen");
            StringAssert.DoesNotContain("GlobalMarket", blockingBody,
                "GlobalMarket is an in-game modal and must NOT be in IsBlockingFrontendScreenOpen.");
            string menuFrontendBody = ExtractExpressionOrBlockBody(
                themeMgr,
                @"public\s+static\s+bool\s+IsMenuFrontendPanel\s*\([^)]*\)",
                "IsMenuFrontendPanel");
            StringAssert.DoesNotContain("GlobalMarket", menuFrontendBody,
                "GlobalMarket is an in-game modal and must NOT be in IsMenuFrontendPanel.");

            // 2) CosmicThemeApplier.Deferred protects GlobalMarketModal.uss from legacy skin overrides.
            string cosmicRaw = ReadAssetText(assetsRoot, "Scripts/Presentation/UI/CosmicTheme/CosmicThemeApplier.cs");
            string cosmic = StripCSharpComments(cosmicRaw);
            int deferredIdx = cosmic.IndexOf("Deferred", StringComparison.Ordinal);
            Assert.GreaterOrEqual(deferredIdx, 0, "CosmicThemeApplier.Deferred not found.");
            int deferredOpen = cosmic.IndexOf('{', deferredIdx);
            string deferredBlock = ExtractBraceBlock(cosmic, deferredOpen, "CosmicThemeApplier.Deferred");
            StringAssert.Contains("ExclusivePanelId.GlobalMarket", deferredBlock,
                "CosmicThemeApplier.Deferred must contain ExclusivePanelId.GlobalMarket.");

            // 3) Core/Backend/UI Global Market scripts exist with zero forbidden Unicode.
            string[] marketScripts =
            {
                "Scripts/Core/Market/GlobalMarketModels.cs",
                "Scripts/Core/Market/GlobalMarketGamification.cs",
                "Scripts/Core/Market/GlobalMarketLocalization.cs",
                "Scripts/Backend/GlobalMarketApiClient.cs",
                "Scripts/Backend/GlobalMarketService.cs",
                "Scripts/Presentation/UI/GlobalMarketPanel.cs"
            };
            var unicodeViolations = new List<string>();
            for (int i = 0; i < marketScripts.Length; i++)
            {
                string src = ReadAssetText(assetsRoot, marketScripts[i]);
                Assert.IsFalse(string.IsNullOrWhiteSpace(src), marketScripts[i] + " must not be empty.");
                unicodeViolations.AddRange(FindForbiddenUnicodeInCSharpCode(src, Path.GetFileName(marketScripts[i])));
            }

            Assert.IsEmpty(unicodeViolations, "Forbidden Unicode glyphs/escapes in Global Market scripts:\n"
                + string.Join("\n", unicodeViolations));

            // 4) Entry points & chat integration guards.
            string chatRaw = ReadAssetText(assetsRoot, "Scripts/Presentation/UI/GlobalOnlineChatOverlay.cs");
            string chat = StripCSharpComments(chatRaw);
            string updateVisBody = ExtractExpressionOrBlockBody(
                chat,
                @"private\s+void\s+UpdateDockVisibility\s*\(\s*\)",
                "GlobalOnlineChatOverlay.UpdateDockVisibility");
            StringAssert.Contains("GlobalMarketPanel.IsAnyOpen", updateVisBody,
                "GlobalOnlineChatOverlay.UpdateDockVisibility must hide chat when GlobalMarketPanel.IsAnyOpen.");
            StringAssert.Contains("GlobalChatMarketButton", chat,
                "GlobalOnlineChatOverlay must provide header Market button.");
            StringAssert.Contains("TradeBarMarketButton", chat,
                "GlobalOnlineChatOverlay must provide TRADE bar Market button.");
            StringAssert.Contains("OpenGlobalMarketModal", chat,
                "GlobalOnlineChatOverlay must expose OpenGlobalMarketModal.");

            string splitRaw = ReadAssetText(assetsRoot, "Scripts/Presentation/UI/SplitCharacterModalPanel.cs");
            StringAssert.Contains("split_header_market_btn", StripCSharpComments(splitRaw),
                "SplitCharacterModalPanel must add split_header_market_btn in the header.");

            string aureaRaw = ReadAssetText(assetsRoot, "Scripts/Presentation/AureaNexo/AureaNexoRuntimeController.cs");
            StringAssert.Contains("OpenGlobalMarket", StripCSharpComments(aureaRaw),
                "AureaNexoRuntimeController must redirect Prismatic Exchange to OpenGlobalMarket.");

            string suiteRaw = ReadAssetText(assetsRoot, "Scripts/Presentation/UI/ExclusiveUISuiteController.cs");
            StringAssert.Contains("AddDockButton(dock, \"BESTI\u00C1RIO\", ExclusivePanelId.BestiaryCodex);", suiteRaw,
                "ExclusiveUISuiteController must keep the exact BESTIARIO dock button line intact.");
            StringAssert.Contains("AddDockButton(dock, \"MERCADO\", ExclusivePanelId.GlobalMarket);", suiteRaw,
                "ExclusiveUISuiteController must add the MERCADO dock button targeting ExclusivePanelId.GlobalMarket.");

            // 5) Node server module, tests, and routing in Server/server.mjs.
            string serverModule = ReadRepoText(repoRoot, "Server/global_market.mjs");
            string serverTest = ReadRepoText(repoRoot, "Server/tests/global_market.test.mjs");
            string serverMain = ReadRepoText(repoRoot, "Server/server.mjs");
            Assert.IsFalse(string.IsNullOrWhiteSpace(serverModule));
            Assert.IsFalse(string.IsNullOrWhiteSpace(serverTest));
            Assert.IsEmpty(FindForbiddenUnicodeInText(serverModule, "Server/global_market.mjs"));
            Assert.IsEmpty(FindForbiddenUnicodeInText(serverTest, "Server/tests/global_market.test.mjs"));
            StringAssert.Contains("./global_market.mjs", serverMain, "Server/server.mjs must import ./global_market.mjs.");
            StringAssert.Contains("/api/market", serverMain, "Server/server.mjs must route /api/market.");
        }

        [Test]
        public void GlobalMarketPanel_Wires3DPreviewComparisonSlotFilterAndZeroForbiddenUnicode()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string panelRaw = ReadAssetText(assetsRoot, "Scripts/Presentation/UI/GlobalMarketPanel.cs");
            Assert.IsFalse(string.IsNullOrWhiteSpace(panelRaw), "GlobalMarketPanel.cs must not be empty.");

            List<string> unicodeViolations = FindForbiddenUnicodeInCSharpCode(panelRaw, "GlobalMarketPanel.cs");
            Assert.IsEmpty(unicodeViolations,
                "Forbidden Unicode glyphs/escapes in GlobalMarketPanel.cs:\n" + string.Join("\n", unicodeViolations));

            string panel = StripCSharpComments(panelRaw);
            AssertBalancedBraces(panel, "GlobalMarketPanel.cs");

            string[] requiredWirings =
            {
                "Item3DViewportFactory.TryCreateInteractive3DViewport",
                "Item3DModelResolver.IsEligibleForUi3DPreview",
                "Item3DInspectionStage.ReleaseOwnerIfExists",
                "ItemHoverComparisonEngine.BuildComparison",
                "MarketEquipSlotFilter",
                "MarketEquipSlotFilter.Weapons",
                "MarketEquipSlotFilter.Shields",
                "MarketEquipSlotFilter.Armor",
                "MarketEquipSlotFilter.Accessories",
                "MarketEquipSlotFilter.Jewelry",
                "GlobalMarketRules.FormatCompactEquipmentStats",
                "gm-slot-bar",
                "gm-slot-btn",
                "gm-equip-meta-row",
                "gm-rarity-chip",
                "gm-equipped-hint",
                "gm-inspect-btn",
                "gm-inspect-backdrop",
                "gm-inspect-card",
                "gm-inspect-3d-host",
                "gm-inspect-compare-box",
                "GlobalMarketGamification",
                "ClaimDailyMission",
                "SelectFeaturedListing",
                "EvaluateListingDeal",
                "OnMerchantProgressChanged",
                "gm-missions-card",
                "gm-featured-card",
                "gm-rank-card",
                "gm-shell-frame",
                "BuyPageSize",
                "HasMorePages",
                "gm-pagination-bar",
                "gm-page-btn",
                "gm-browse-col-head",
                "GetCategoryCount",
                "TotalActiveCount",
                "GlobalHotDealsCount",
                "GlobalFeaturedListing",
                "gm-card-frame-overlay",
                "market.sell.qty_1",
                "market.sell.price_minus_10",
                "market.quickbuy.qty_10"
            };
            for (int i = 0; i < requiredWirings.Length; i++)
            {
                StringAssert.Contains(requiredWirings[i], panel,
                    "GlobalMarketPanel.cs missing required equipment marketplace wiring: " + requiredWirings[i]);
            }
        }

        [Test]
        public void GlobalMarketPriceHistory_BuildFromRecentSales_HandlesEdgeCasesOrderingAndZeroNaN()
        {
            Assert.AreEqual(25, GlobalMarketPriceHistory.MaxPoints);

            // 1) Null and empty inputs.
            MarketPriceHistorySummary nullSummary = GlobalMarketPriceHistory.BuildFromRecentSales(null, null);
            Assert.IsNotNull(nullSummary);
            Assert.AreEqual(string.Empty, nullSummary.ItemId);
            Assert.AreEqual(0, nullSummary.SampleCount);
            Assert.AreEqual(0L, nullSummary.TotalVolume);
            Assert.AreEqual(0, nullSummary.MinPriceSob);
            Assert.AreEqual(0, nullSummary.MaxPriceSob);
            Assert.AreEqual(0, nullSummary.AvgPriceSob);
            Assert.AreEqual(0, nullSummary.FirstPriceSob);
            Assert.AreEqual(0, nullSummary.LastPriceSob);
            Assert.AreEqual(0f, nullSummary.DeltaPercent, 0.0001f);
            Assert.IsFalse(nullSummary.IsUpTrend);
            Assert.IsNotNull(nullSummary.Points);
            Assert.AreEqual(0, nullSummary.Points.Count);

            MarketPriceHistorySummary emptySummary = GlobalMarketPriceHistory.BuildFromRecentSales("ore_iron", new List<MarketSaleRecord>());
            Assert.AreEqual("ore_iron", emptySummary.ItemId);
            Assert.AreEqual(0, emptySummary.SampleCount);

            // 2) Only invalid samples (null / non-positive unit price) yield empty series.
            MarketPriceHistorySummary invalidOnly = GlobalMarketPriceHistory.BuildFromRecentSales("ore_iron", new List<MarketSaleRecord>
            {
                null,
                new MarketSaleRecord { UnitPriceSob = 0, Quantity = 5, SoldAtMs = 100L },
                new MarketSaleRecord { UnitPriceSob = -50, Quantity = 2, SoldAtMs = 200L }
            });
            Assert.AreEqual(0, invalidOnly.SampleCount);
            Assert.AreEqual(0, invalidOnly.Points.Count);

            // 3) Single valid sample (negative quantity clamped to 0, NormalizedHeight == 0.5f).
            MarketPriceHistorySummary single = GlobalMarketPriceHistory.BuildFromRecentSales("pot_heal", new List<MarketSaleRecord>
            {
                new MarketSaleRecord { UnitPriceSob = 120, Quantity = -4, SoldAtMs = 1000L }
            });
            Assert.AreEqual(1, single.SampleCount);
            Assert.AreEqual(0L, single.TotalVolume);
            Assert.AreEqual(120, single.MinPriceSob);
            Assert.AreEqual(120, single.MaxPriceSob);
            Assert.AreEqual(120, single.AvgPriceSob);
            Assert.AreEqual(120, single.FirstPriceSob);
            Assert.AreEqual(120, single.LastPriceSob);
            Assert.AreEqual(0f, single.DeltaPercent, 0.0001f);
            Assert.IsFalse(single.IsUpTrend);
            Assert.AreEqual(0.5f, single.Points[0].NormalizedHeight, 0.0001f);
            Assert.AreEqual(0, single.Points[0].Quantity);

            // 4) Equal-price samples normalize to 0.5f with flat trend.
            MarketPriceHistorySummary equalPrices = GlobalMarketPriceHistory.BuildFromRecentSales("ore_iron", new List<MarketSaleRecord>
            {
                new MarketSaleRecord { UnitPriceSob = 150, Quantity = 2, SoldAtMs = 3000L },
                new MarketSaleRecord { UnitPriceSob = 150, Quantity = 3, SoldAtMs = 2000L },
                new MarketSaleRecord { UnitPriceSob = 150, Quantity = 4, SoldAtMs = 1000L }
            });
            Assert.AreEqual(3, equalPrices.SampleCount);
            Assert.AreEqual(9L, equalPrices.TotalVolume);
            Assert.AreEqual(150, equalPrices.MinPriceSob);
            Assert.AreEqual(150, equalPrices.MaxPriceSob);
            Assert.AreEqual(150, equalPrices.AvgPriceSob);
            Assert.AreEqual(0f, equalPrices.DeltaPercent, 0.0001f);
            Assert.IsFalse(equalPrices.IsUpTrend);
            for (int i = 0; i < equalPrices.Points.Count; i++)
                Assert.AreEqual(0.5f, equalPrices.Points[i].NormalizedHeight, 0.0001f);
            Assert.AreEqual(1000L, equalPrices.Points[0].SoldAtUnixMs);
            Assert.AreEqual(3000L, equalPrices.Points[2].SoldAtUnixMs);

            // 5) DESC -> ASC chronological reversal, exact min/avg/max/vol/delta/trend (up-trend).
            MarketPriceHistorySummary upTrend = GlobalMarketPriceHistory.BuildFromRecentSales("gem_rubi_t1", new List<MarketSaleRecord>
            {
                new MarketSaleRecord { UnitPriceSob = 200, Quantity = 1, SoldAtMs = 300L },
                new MarketSaleRecord { UnitPriceSob = 150, Quantity = 4, SoldAtMs = 200L },
                new MarketSaleRecord { UnitPriceSob = 100, Quantity = 5, SoldAtMs = 100L }
            });
            Assert.AreEqual(3, upTrend.SampleCount);
            Assert.AreEqual(10L, upTrend.TotalVolume);
            Assert.AreEqual(100, upTrend.MinPriceSob);
            Assert.AreEqual(200, upTrend.MaxPriceSob);
            Assert.AreEqual(150, upTrend.AvgPriceSob);
            Assert.AreEqual(100, upTrend.FirstPriceSob);
            Assert.AreEqual(200, upTrend.LastPriceSob);
            Assert.AreEqual(100f, upTrend.DeltaPercent, 0.001f);
            Assert.IsTrue(upTrend.IsUpTrend);
            Assert.AreEqual(100, upTrend.Points[0].UnitPriceSob);
            Assert.AreEqual(150, upTrend.Points[1].UnitPriceSob);
            Assert.AreEqual(200, upTrend.Points[2].UnitPriceSob);
            Assert.AreEqual(0f, upTrend.Points[0].NormalizedHeight, 0.0001f);
            Assert.AreEqual(0.5f, upTrend.Points[1].NormalizedHeight, 0.0001f);
            Assert.AreEqual(1f, upTrend.Points[2].NormalizedHeight, 0.0001f);

            // Down-trend verification.
            MarketPriceHistorySummary downTrend = GlobalMarketPriceHistory.BuildFromRecentSales("gem_rubi_t1", new List<MarketSaleRecord>
            {
                new MarketSaleRecord { UnitPriceSob = 100, Quantity = 2, SoldAtMs = 200L },
                new MarketSaleRecord { UnitPriceSob = 200, Quantity = 3, SoldAtMs = 100L }
            });
            Assert.AreEqual(-50f, downTrend.DeltaPercent, 0.001f);
            Assert.IsFalse(downTrend.IsUpTrend);
            Assert.AreEqual(1f, downTrend.Points[0].NormalizedHeight, 0.0001f);
            Assert.AreEqual(0f, downTrend.Points[1].NormalizedHeight, 0.0001f);

            // 6) 25+ sample cap takes newest 25 valid records (skipping invalid rows) and reverses to ASC.
            var thirtyDesc = new List<MarketSaleRecord>();
            thirtyDesc.Add(new MarketSaleRecord { UnitPriceSob = 0, Quantity = 1, SoldAtMs = 9999L });
            thirtyDesc.Add(null);
            for (int i = 30; i >= 1; i--)
            {
                thirtyDesc.Add(new MarketSaleRecord
                {
                    UnitPriceSob = i * 10,
                    Quantity = 2,
                    SoldAtMs = i * 1000L
                });
            }

            MarketPriceHistorySummary capped = GlobalMarketPriceHistory.BuildFromRecentSales("ore_crystal", thirtyDesc);
            Assert.AreEqual(25, capped.SampleCount);
            Assert.AreEqual(25, capped.Points.Count);
            Assert.AreEqual(50L, capped.TotalVolume);
            Assert.AreEqual(60, capped.FirstPriceSob);
            Assert.AreEqual(300, capped.LastPriceSob);
            Assert.AreEqual(60, capped.MinPriceSob);
            Assert.AreEqual(300, capped.MaxPriceSob);
            Assert.AreEqual(180, capped.AvgPriceSob);
            Assert.AreEqual(400f, capped.DeltaPercent, 0.001f);
            Assert.IsTrue(capped.IsUpTrend);
            Assert.AreEqual(6000L, capped.Points[0].SoldAtUnixMs);
            Assert.AreEqual(30000L, capped.Points[24].SoldAtUnixMs);

            // 7) Extreme values never emit NaN or Infinity.
            MarketPriceHistorySummary extreme = GlobalMarketPriceHistory.BuildFromRecentSales("eq_sword_iron", new List<MarketSaleRecord>
            {
                new MarketSaleRecord { UnitPriceSob = int.MaxValue, Quantity = int.MaxValue, SoldAtMs = 200L },
                new MarketSaleRecord { UnitPriceSob = 1, Quantity = int.MaxValue, SoldAtMs = 100L }
            });
            Assert.AreEqual(2, extreme.SampleCount);
            Assert.IsFalse(float.IsNaN(extreme.DeltaPercent) || float.IsInfinity(extreme.DeltaPercent));
            Assert.AreEqual(1, extreme.MinPriceSob);
            Assert.AreEqual(int.MaxValue, extreme.MaxPriceSob);
            Assert.GreaterOrEqual(extreme.AvgPriceSob, 1);
            for (int i = 0; i < extreme.Points.Count; i++)
            {
                float h = extreme.Points[i].NormalizedHeight;
                Assert.IsFalse(float.IsNaN(h) || float.IsInfinity(h), "NormalizedHeight produced NaN/Inf.");
                Assert.GreaterOrEqual(h, 0f);
                Assert.LessOrEqual(h, 1f);
            }
        }

        [Test]
        public void GlobalMarketExtendedModels_AndRules_AuctionsBuyOrdersWishlistAndDuration()
        {
            // Constants parity.
            Assert.AreEqual(50, GlobalMarketExtendedRules.MaxWishlistItems);
            Assert.AreEqual(20, GlobalMarketExtendedRules.MaxActiveAuctionsPerAccount);
            Assert.AreEqual(20, GlobalMarketExtendedRules.MaxActiveBuyOrdersPerAccount);
            Assert.AreEqual(120000L, GlobalMarketExtendedRules.AuctionSoftCloseWindowMs);
            Assert.AreEqual(1, GlobalMarketExtendedRules.DefaultMinBidIncrementSob);
            Assert.AreEqual(1, GlobalMarketExtendedRules.MinAuctionDurationHours);
            Assert.AreEqual(168, GlobalMarketExtendedRules.MaxAuctionDurationHours);

            // Default DTO shapes (JsonUtility-safe).
            var emptyAuction = new MarketAuction();
            Assert.AreEqual("{}", emptyAuction.MetaJson);
            Assert.AreEqual("active", emptyAuction.Status);
            Assert.IsTrue(emptyAuction.IsActive);
            Assert.IsFalse(emptyAuction.HasBuyout);
            Assert.AreEqual(1, emptyAuction.MinNextBidSob);

            var emptyOrder = new MarketBuyOrder();
            Assert.AreEqual("active", emptyOrder.Status);
            Assert.IsFalse(emptyOrder.IsActive);
            Assert.AreEqual(0L, emptyOrder.RemainingEscrowSob);

            var emptyWish = new MarketWishlistEntry();
            Assert.AreEqual(string.Empty, emptyWish.ItemId);
            Assert.IsFalse(emptyWish.HasMatch);

            var emptyNotif = new MarketNotificationEntry();
            Assert.AreEqual("{}", emptyNotif.PayloadJson);
            Assert.IsFalse(emptyNotif.IsRead);

            // ComputeMinNextBid.
            Assert.AreEqual(1, GlobalMarketExtendedRules.ComputeMinNextBid(null));
            Assert.AreEqual(1, GlobalMarketExtendedRules.ComputeMinNextBid(new MarketAuction { StartingBidSob = 0, BidCount = 0 }));
            Assert.AreEqual(1, GlobalMarketExtendedRules.ComputeMinNextBid(new MarketAuction { StartingBidSob = -5, BidCount = 0 }));
            Assert.AreEqual(250, GlobalMarketExtendedRules.ComputeMinNextBid(new MarketAuction { StartingBidSob = 250, BidCount = 0 }));
            Assert.AreEqual(260, GlobalMarketExtendedRules.ComputeMinNextBid(new MarketAuction { StartingBidSob = 250, CurrentBidSob = 250, MinIncrementSob = 10, BidCount = 1 }));
            Assert.AreEqual(251, GlobalMarketExtendedRules.ComputeMinNextBid(new MarketAuction { StartingBidSob = 250, CurrentBidSob = 250, MinIncrementSob = 0, BidCount = 2 }));
            Assert.AreEqual(int.MaxValue, GlobalMarketExtendedRules.ComputeMinNextBid(new MarketAuction { CurrentBidSob = int.MaxValue - 5, MinIncrementSob = 100, BidCount = 3 }));

            // ComputeBuyOrderEscrow overflow safety.
            Assert.AreEqual(0L, GlobalMarketExtendedRules.ComputeBuyOrderEscrow(0, 100));
            Assert.AreEqual(0L, GlobalMarketExtendedRules.ComputeBuyOrderEscrow(-5, 100));
            Assert.AreEqual(0L, GlobalMarketExtendedRules.ComputeBuyOrderEscrow(5, -10));
            Assert.AreEqual(500L, GlobalMarketExtendedRules.ComputeBuyOrderEscrow(5, 100));
            Assert.AreEqual((long)int.MaxValue * int.MaxValue,
                GlobalMarketExtendedRules.ComputeBuyOrderEscrow(int.MaxValue, int.MaxValue));
            Assert.AreEqual((long)GlobalMarketRules.MaxQuantityPerListing * GlobalMarketRules.MaxUnitPriceSob,
                GlobalMarketExtendedRules.ComputeBuyOrderEscrow(GlobalMarketRules.MaxQuantityPerListing, GlobalMarketRules.MaxUnitPriceSob));

            // ComputeOrderFillSettlement 5% fee conservation & clamping.
            int gross;
            int fee;
            int net;
            GlobalMarketExtendedRules.ComputeOrderFillSettlement(0, 100, out gross, out fee, out net);
            Assert.AreEqual(0, gross);
            Assert.AreEqual(0, fee);
            Assert.AreEqual(0, net);

            int[] sampleTotals = { 19, 20, 100, 1000, 999999 };
            for (int i = 0; i < sampleTotals.Length; i++)
            {
                int t = sampleTotals[i];
                GlobalMarketExtendedRules.ComputeOrderFillSettlement(1, t, out gross, out fee, out net);
                Assert.AreEqual(t, gross);
                Assert.AreEqual(GlobalMarketRules.ComputeFeeSob(t), fee);
                Assert.AreEqual(GlobalMarketRules.ComputeNetProceedsSob(t), net);
                Assert.AreEqual(gross, fee + net, "Order settlement fee + net must equal gross for " + t);
            }

            GlobalMarketExtendedRules.ComputeOrderFillSettlement(1000, 10000000, out gross, out fee, out net);
            Assert.AreEqual(int.MaxValue, gross);
            Assert.AreEqual(GlobalMarketRules.ComputeFeeSob(10000000000L), fee);
            Assert.AreEqual(int.MaxValue, net);

            // CanBidOnAuction.
            const long nowMs = 1767170000000L;
            string err;
            var activeAuction = new MarketAuction
            {
                Id = "auc_1",
                SellerAccountId = "acct_seller",
                StartingBidSob = 100,
                MinIncrementSob = 25,
                BuyoutPriceSob = 500,
                Status = "active",
                EndsAtUnixMs = nowMs + 60000L
            };
            Assert.IsFalse(GlobalMarketExtendedRules.CanBidOnAuction(null, "acct_buyer", 100, nowMs, out err));
            Assert.AreEqual("market.err.auction_not_found", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanBidOnAuction(new MarketAuction { Status = "sold", EndsAtUnixMs = nowMs + 1000L }, "acct_buyer", 100, nowMs, out err));
            Assert.AreEqual("market.err.auction_ended", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanBidOnAuction(activeAuction, "acct_buyer", 100, activeAuction.EndsAtUnixMs, out err));
            Assert.AreEqual("market.err.auction_ended", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanBidOnAuction(activeAuction, "ACCT_SELLER", 100, nowMs, out err));
            Assert.AreEqual("market.err.own_auction", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanBidOnAuction(activeAuction, "acct_buyer", 99, nowMs, out err));
            Assert.AreEqual("market.err.bid_too_low", err);
            Assert.IsTrue(GlobalMarketExtendedRules.CanBidOnAuction(activeAuction, "acct_buyer", 100, nowMs, out err));
            Assert.AreEqual(string.Empty, err);

            activeAuction.BidCount = 1;
            activeAuction.CurrentBidSob = 100;
            Assert.IsFalse(GlobalMarketExtendedRules.CanBidOnAuction(activeAuction, "acct_buyer", 124, nowMs, out err));
            Assert.AreEqual("market.err.bid_too_low", err);
            Assert.IsTrue(GlobalMarketExtendedRules.CanBidOnAuction(activeAuction, "acct_buyer", 125, nowMs, out err));
            Assert.AreEqual(string.Empty, err);

            // CanBuyoutAuction.
            Assert.IsFalse(GlobalMarketExtendedRules.CanBuyoutAuction(null, "acct_buyer", nowMs, out err));
            Assert.AreEqual("market.err.auction_not_found", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanBuyoutAuction(activeAuction, "acct_buyer", activeAuction.EndsAtUnixMs, out err));
            Assert.AreEqual("market.err.auction_ended", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanBuyoutAuction(new MarketAuction { Status = "active", SellerAccountId = "acct_seller", BuyoutPriceSob = 0, EndsAtUnixMs = nowMs + 1000L }, "acct_buyer", nowMs, out err));
            Assert.AreEqual("market.err.buyout_disabled", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanBuyoutAuction(activeAuction, "acct_seller", nowMs, out err));
            Assert.AreEqual("market.err.own_auction", err);
            Assert.IsTrue(GlobalMarketExtendedRules.CanBuyoutAuction(activeAuction, "acct_buyer", nowMs, out err));
            Assert.AreEqual(string.Empty, err);

            // CanCancelAuction.
            Assert.IsFalse(GlobalMarketExtendedRules.CanCancelAuction(null, "acct_seller", out err));
            Assert.AreEqual("market.err.auction_not_found", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanCancelAuction(new MarketAuction { Status = "cancelled", SellerAccountId = "acct_seller" }, "acct_seller", out err));
            Assert.AreEqual("market.err.auction_ended", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanCancelAuction(activeAuction, "acct_other", out err));
            Assert.AreEqual("market.err.not_owner", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanCancelAuction(activeAuction, "acct_seller", out err));
            Assert.AreEqual("market.err.auction_has_bids", err);
            activeAuction.BidCount = 0;
            Assert.IsTrue(GlobalMarketExtendedRules.CanCancelAuction(activeAuction, "acct_seller", out err));
            Assert.AreEqual(string.Empty, err);

            // CanFulfillBuyOrder.
            var activeOrder = new MarketBuyOrder
            {
                Id = "ord_1",
                BuyerAccountId = "acct_buyer",
                ItemId = "ore_iron",
                Quantity = 10,
                RemainingQty = 6,
                UnitOfferSob = 40,
                Status = "active",
                ExpiresAtUnixMs = nowMs + 60000L
            };
            Assert.AreEqual(240L, activeOrder.RemainingEscrowSob);
            Assert.IsFalse(GlobalMarketExtendedRules.CanFulfillBuyOrder(null, "acct_seller", 1, nowMs, out err));
            Assert.AreEqual("market.err.order_not_found", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanFulfillBuyOrder(activeOrder, "acct_seller", 1, activeOrder.ExpiresAtUnixMs, out err));
            Assert.AreEqual("market.err.order_closed", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanFulfillBuyOrder(new MarketBuyOrder { Status = "active", RemainingQty = 0, ExpiresAtUnixMs = nowMs + 1000L }, "acct_seller", 1, nowMs, out err));
            Assert.AreEqual("market.err.order_closed", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanFulfillBuyOrder(activeOrder, "ACCT_BUYER", 1, nowMs, out err));
            Assert.AreEqual("market.err.own_order", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanFulfillBuyOrder(activeOrder, "acct_seller", 0, nowMs, out err));
            Assert.AreEqual("market.err.invalid_quantity", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanFulfillBuyOrder(activeOrder, "acct_seller", 7, nowMs, out err));
            Assert.AreEqual("market.err.insufficient_quantity", err);
            Assert.IsTrue(GlobalMarketExtendedRules.CanFulfillBuyOrder(activeOrder, "acct_seller", 3, nowMs, out err));
            Assert.AreEqual(string.Empty, err);
            Assert.IsTrue(GlobalMarketExtendedRules.CanFulfillBuyOrder(activeOrder, "acct_seller", 6, nowMs, out err));
            Assert.AreEqual(string.Empty, err);

            // CanAddWishlistEntry cap 50.
            Assert.IsFalse(GlobalMarketExtendedRules.CanAddWishlistEntry(0, "", false, out err));
            Assert.AreEqual("market.err.invalid_item", err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanAddWishlistEntry(0, "   ", false, out err));
            Assert.AreEqual("market.err.invalid_item", err);
            Assert.IsTrue(GlobalMarketExtendedRules.CanAddWishlistEntry(49, "ore_iron", false, out err));
            Assert.AreEqual(string.Empty, err);
            Assert.IsFalse(GlobalMarketExtendedRules.CanAddWishlistEntry(50, "ore_iron", false, out err));
            Assert.AreEqual("market.err.wishlist_full", err);
            Assert.IsTrue(GlobalMarketExtendedRules.CanAddWishlistEntry(50, "ore_iron", true, out err));
            Assert.AreEqual(string.Empty, err);

            // FormatRemainingDuration.
            Assert.AreEqual("Ended", GlobalMarketExtendedRules.FormatRemainingDuration(nowMs - 1L, nowMs));
            Assert.AreEqual("Ended", GlobalMarketExtendedRules.FormatRemainingDuration(nowMs, nowMs));
            Assert.AreEqual("1s", GlobalMarketExtendedRules.FormatRemainingDuration(nowMs + 1L, nowMs));
            Assert.AreEqual("12s", GlobalMarketExtendedRules.FormatRemainingDuration(nowMs + 12000L, nowMs));
            Assert.AreEqual("45m", GlobalMarketExtendedRules.FormatRemainingDuration(nowMs + 45L * 60000L, nowMs));
            Assert.AreEqual("2h 15m", GlobalMarketExtendedRules.FormatRemainingDuration(nowMs + (2L * 3600L + 15L * 60L) * 1000L, nowMs));
            Assert.AreEqual("3h", GlobalMarketExtendedRules.FormatRemainingDuration(nowMs + 3L * 3600000L, nowMs));
            Assert.AreEqual("3d 4h", GlobalMarketExtendedRules.FormatRemainingDuration(nowMs + (3L * 86400L + 4L * 3600L) * 1000L, nowMs));
            Assert.AreEqual("2d", GlobalMarketExtendedRules.FormatRemainingDuration(nowMs + 2L * 86400000L, nowMs));
            Assert.IsFalse(string.IsNullOrWhiteSpace(GlobalMarketExtendedRules.FormatRemainingDuration(long.MaxValue, -100L)));
        }

        [Test]
        public void MarketMailboxKind_ExtendedRoundTrips_AndSevenLanguageLocalization()
        {
            Assert.AreEqual("bid_refund", GlobalMarketRules.ToServerMailboxKind(MarketMailboxKind.BidRefund));
            Assert.AreEqual("auction_won", GlobalMarketRules.ToServerMailboxKind(MarketMailboxKind.AuctionWon));
            Assert.AreEqual("order_refund", GlobalMarketRules.ToServerMailboxKind(MarketMailboxKind.OrderRefund));

            Assert.AreEqual(MarketMailboxKind.BidRefund, GlobalMarketRules.ParseMailboxKind("bid_refund"));
            Assert.AreEqual(MarketMailboxKind.BidRefund, GlobalMarketRules.ParseMailboxKind("  BID_REFUND "));
            Assert.AreEqual(MarketMailboxKind.AuctionWon, GlobalMarketRules.ParseMailboxKind("auction_won"));
            Assert.AreEqual(MarketMailboxKind.AuctionWon, GlobalMarketRules.ParseMailboxKind("Auction_Won"));
            Assert.AreEqual(MarketMailboxKind.OrderRefund, GlobalMarketRules.ParseMailboxKind("order_refund"));
            Assert.AreEqual(MarketMailboxKind.OrderRefund, GlobalMarketRules.ParseMailboxKind("ORDER_REFUND"));

            Assert.AreEqual(MarketMailboxKind.BidRefund, new MarketMailboxItem { Kind = "bid_refund" }.KindEnum);
            Assert.AreEqual(MarketMailboxKind.AuctionWon, new MarketMailboxItem { Kind = "auction_won" }.KindEnum);
            Assert.AreEqual(MarketMailboxKind.OrderRefund, new MarketMailboxItem { Kind = "order_refund" }.KindEnum);

            MarketMailboxKind[] extKinds =
            {
                MarketMailboxKind.BidRefund,
                MarketMailboxKind.AuctionWon,
                MarketMailboxKind.OrderRefund
            };
            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];
                for (int k = 0; k < extKinds.Length; k++)
                {
                    MarketMailboxKind kind = extKinds[k];
                    string key = "market.mail.kind." + GlobalMarketRules.ToServerMailboxKind(kind);
                    string label = GlobalMarketLocalization.GetMailboxKindLabel(kind, lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(label), "Empty mailbox kind label for " + lang + "/" + kind);
                    Assert.AreNotEqual(key, label, "Unlocalized mailbox kind key fallback for " + lang + "/" + kind);
                    Assert.IsEmpty(FindForbiddenUnicodeInText(label, "MailboxKind[" + lang + "," + kind + "]"));
                }
            }
        }

        [Test]
        public void GlobalMarketTask3_Contracts_PartialsChatLinkBackendAndServerSchema()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string repoRoot = ResolveRepoRoot(assetsRoot);

            // 1) GlobalMarketPanel is partial and exposes OpenGlobalMarketForItem.
            string panelRaw = ReadAssetText(assetsRoot, "Scripts/Presentation/UI/GlobalMarketPanel.cs");
            string panelCode = StripCSharpComments(panelRaw);
            Assert.IsTrue(Regex.IsMatch(panelCode, @"\bpublic\s+sealed\s+partial\s+class\s+GlobalMarketPanel\b"),
                "GlobalMarketPanel.cs must declare public sealed partial class GlobalMarketPanel.");
            Assert.IsTrue(Regex.IsMatch(panelCode, @"\bpublic\s+void\s+OpenGlobalMarketForItem\s*\("),
                "GlobalMarketPanel.cs must expose public void OpenGlobalMarketForItem(...).");

            // 2) All 4 new GlobalMarketPanel.*.cs partials exist with unique .meta GUIDs and clean hygiene.
            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            string panelMeta = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "GlobalMarketPanel.cs.meta");
            seenGuids[ExtractValidLowercaseGuid(panelMeta)] = "GlobalMarketPanel.cs.meta";

            string[] partialFiles =
            {
                "Scripts/Presentation/UI/GlobalMarketPanel.PriceChart.cs",
                "Scripts/Presentation/UI/GlobalMarketPanel.Auctions.cs",
                "Scripts/Presentation/UI/GlobalMarketPanel.BuyOrders.cs",
                "Scripts/Presentation/UI/GlobalMarketPanel.NotificationsAndWishlist.cs"
            };
            for (int i = 0; i < partialFiles.Length; i++)
            {
                string raw = ReadAssetText(assetsRoot, partialFiles[i]);
                Assert.IsFalse(raw.Contains("\r"), partialFiles[i] + " must use pure LF line endings.");
                for (int c = 0; c < raw.Length; c++)
                    Assert.LessOrEqual((int)raw[c], 127, partialFiles[i] + " must remain pure ASCII.");
                Assert.IsEmpty(FindForbiddenUnicodeInCSharpCode(raw, partialFiles[i]));
                string code = StripCSharpComments(raw);
                AssertBalancedCSharpBraces(code, partialFiles[i]);
                Assert.IsTrue(Regex.IsMatch(code, @"\bpartial\s+class\s+GlobalMarketPanel\b"),
                    partialFiles[i] + " must declare partial class GlobalMarketPanel.");

                string metaPath = Path.Combine(assetsRoot, partialFiles[i].Replace('/', Path.DirectorySeparatorChar) + ".meta");
                string guid = ExtractValidLowercaseGuid(metaPath);
                Assert.IsFalse(seenGuids.ContainsKey(guid),
                    "Duplicate script GUID '" + guid + "' between " + partialFiles[i] + " and " + (seenGuids.ContainsKey(guid) ? seenGuids[guid] : ""));
                seenGuids[guid] = partialFiles[i] + ".meta";
            }

            // 3) GlobalOnlineChatOverlay uses clickable Button for pd-chat-trade-chip calling OpenGlobalMarketForItemLink.
            string chatRaw = ReadAssetText(assetsRoot, "Scripts/Presentation/UI/GlobalOnlineChatOverlay.cs");
            string chatCode = StripCSharpComments(chatRaw);
            Assert.IsTrue(Regex.IsMatch(chatCode, @"public\s+void\s+OpenGlobalMarketForItemLink\s*\("),
                "GlobalOnlineChatOverlay.cs must expose public void OpenGlobalMarketForItemLink(...).");
            int chipClassIdx = chatCode.IndexOf("pd-chat-trade-chip", StringComparison.Ordinal);
            Assert.GreaterOrEqual(chipClassIdx, 0, "GlobalOnlineChatOverlay.cs missing pd-chat-trade-chip.");
            int chipWindowStart = Math.Max(0, chipClassIdx - 1200);
            string chipWindow = chatCode.Substring(chipWindowStart, chipClassIdx - chipWindowStart + 40);
            StringAssert.Contains("new Button(", chipWindow, "pd-chat-trade-chip must be a clickable Button.");
            StringAssert.Contains("OpenGlobalMarketForItemLink(", chipWindow, "pd-chat-trade-chip Button must call OpenGlobalMarketForItemLink.");

            // 4) Backend & Core Task 3 scripts exist with .meta, zero forbidden Unicode, and zero Dictionary<.
            string[] zeroDictFiles =
            {
                "Scripts/Backend/MarketSseClient.cs",
                "Scripts/Backend/GlobalMarketApiClient.Extended.cs",
                "Scripts/Core/Market/GlobalMarketExtendedModels.cs",
                "Scripts/Core/Market/GlobalMarketPriceHistory.cs"
            };
            for (int i = 0; i < zeroDictFiles.Length; i++)
            {
                string rel = zeroDictFiles[i];
                string raw = ReadAssetText(assetsRoot, rel);
                Assert.IsFalse(raw.Contains("\r"), rel + " must use pure LF line endings.");
                for (int c = 0; c < raw.Length; c++)
                    Assert.LessOrEqual((int)raw[c], 127, rel + " must remain pure ASCII.");
                Assert.IsEmpty(FindForbiddenUnicodeInCSharpCode(raw, rel));
                string code = StripCSharpComments(raw);
                AssertBalancedCSharpBraces(code, rel);
                StringAssert.DoesNotContain("Dictionary<", code, rel + " must not use Dictionary<.");
                if (rel.StartsWith("Scripts/Core/", StringComparison.Ordinal))
                    StringAssert.DoesNotContain("UnityEngine", code, rel + " must stay pure-Core (zero UnityEngine).");

                string metaPath = Path.Combine(assetsRoot, rel.Replace('/', Path.DirectorySeparatorChar) + ".meta");
                string guid = ExtractValidLowercaseGuid(metaPath);
                Assert.IsFalse(seenGuids.ContainsKey(guid),
                    "Duplicate script GUID '" + guid + "' between " + rel + " and " + (seenGuids.ContainsKey(guid) ? seenGuids[guid] : ""));
                seenGuids[guid] = rel + ".meta";
            }

            // 5) Server/global_market.mjs and Server/database_schema.sql expose all 10 tables and 21 idx_market_* indexes.
            string[] expectedTables =
            {
                "market_listings",
                "market_sales_history",
                "market_mailbox",
                "market_merchant_progress",
                "market_merchant_counted_events",
                "market_auctions",
                "market_auction_bids",
                "market_buy_orders",
                "market_wishlist",
                "market_notifications"
            };
            string[] expectedIndexes =
            {
                "idx_market_listings_status_cat_price",
                "idx_market_listings_browse_slot",
                "idx_market_listings_seller_status",
                "idx_market_listings_item_status",
                "idx_market_sales_item_sold_at",
                "idx_market_sales_seller_sold_at",
                "idx_market_sales_buyer_sold_at",
                "idx_market_mailbox_account_claimed",
                "idx_market_auctions_status_cat_ends",
                "idx_market_auctions_seller_status",
                "idx_market_auctions_item_status",
                "idx_market_auctions_status_ends",
                "idx_market_auction_bids_auction_created",
                "idx_market_auction_bids_bidder_created",
                "idx_market_buy_orders_status_cat_price",
                "idx_market_buy_orders_buyer_status",
                "idx_market_buy_orders_item_status",
                "idx_market_buy_orders_status_expires",
                "idx_market_wishlist_item",
                "idx_market_notifications_account_id",
                "idx_market_notifications_account_read"
            };
            Assert.AreEqual(10, expectedTables.Length, "Expected 10 market tables.");
            Assert.AreEqual(21, expectedIndexes.Length, "Expected 21 idx_market_* indexes.");

            string[] serverSchemaFiles =
            {
                "Server/global_market.mjs",
                "Server/database_schema.sql"
            };
            var tableDefRx = new Regex(@"CREATE\s+TABLE\s+IF\s+NOT\s+EXISTS\s+(market_[a-z0-9_]+)\b", RegexOptions.IgnoreCase);
            var indexDefRx = new Regex(@"CREATE\s+INDEX\s+IF\s+NOT\s+EXISTS\s+(idx_market_[a-z0-9_]+)\b", RegexOptions.IgnoreCase);
            var expectedTableSet = new HashSet<string>(expectedTables, StringComparer.Ordinal);
            var expectedIndexSet = new HashSet<string>(expectedIndexes, StringComparer.Ordinal);

            for (int f = 0; f < serverSchemaFiles.Length; f++)
            {
                string text = ReadRepoText(repoRoot, serverSchemaFiles[f]);
                var actualTables = new HashSet<string>(StringComparer.Ordinal);
                foreach (Match tm in tableDefRx.Matches(text))
                    actualTables.Add(tm.Groups[1].Value);
                Assert.AreEqual(10, actualTables.Count, serverSchemaFiles[f] + " must define exactly 10 market tables.");
                Assert.IsTrue(expectedTableSet.SetEquals(actualTables),
                    serverSchemaFiles[f] + " table set mismatch against expected 10 market tables.");

                var actualIndexes = new HashSet<string>(StringComparer.Ordinal);
                foreach (Match im in indexDefRx.Matches(text))
                    actualIndexes.Add(im.Groups[1].Value);
                Assert.AreEqual(21, actualIndexes.Count, serverSchemaFiles[f] + " must define exactly 21 idx_market_* indexes.");
                Assert.IsTrue(expectedIndexSet.SetEquals(actualIndexes),
                    serverSchemaFiles[f] + " index set mismatch against expected 21 idx_market_* indexes.");
            }
        }
    }
}
