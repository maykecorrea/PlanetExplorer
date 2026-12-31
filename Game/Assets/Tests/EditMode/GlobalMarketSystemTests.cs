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

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Regex MetaGuidRx = new Regex(
            @"(?m)^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled);

        private static readonly Regex PlaceholderRx = new Regex(
            @"\{(\d+)(?:[,:][^{}]+)?\}",
            RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private static readonly Regex StarterSeedEntryRx = new Regex(
            @"\{\s*id:\s*'(?<id>[^']+)'\s*,\s*itemId:\s*'(?<itemId>[^']+)'\s*,\s*itemName:\s*'(?<itemName>[^']*)'\s*,\s*category:\s*'(?<category>[^']+)'\s*,\s*quality:\s*(?<quality>\d+)\s*,\s*quantity:\s*(?<quantity>\d+)\s*,\s*unitPriceSob:\s*(?<price>\d+)\s*\}",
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
        public void GlobalMarketRules_CreateDefaultStarterListings_MatchesCatalogAndServerSeed()
        {
            const long nowMs = 1767170000000L;
            List<MarketListing> starter = GlobalMarketRules.CreateDefaultStarterListings(nowMs);
            Assert.AreEqual(14, starter.Count, "Starter market must contain exactly 14 listings.");

            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var byId = new Dictionary<string, MarketListing>(StringComparer.Ordinal);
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

                ItemDefinition def = ItemCatalog.Get(item.ItemId);
                Assert.IsNotNull(def, "Starter listing itemId missing from ItemCatalog: " + item.ItemId);
                if (item.ItemId.StartsWith("gem_", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.IsTrue(GemSocketManager.IsGem(item.ItemId),
                        "Starter gem ID missing from GemSocketCatalog: " + item.ItemId);
                }

                string reasonKey;
                Assert.IsTrue(GlobalMarketRules.CanListOnMarket(def, out reasonKey),
                    "Starter listing must pass CanListOnMarket: " + item.ItemId + " (" + reasonKey + ")");
            }

            // Verify 1:1 parity against Server/global_market.mjs STARTER_LISTINGS (mkt_seed_01..14).
            string assetsRoot = ResolveGameAssetsRoot();
            string repoRoot = ResolveRepoRoot(assetsRoot);
            string serverMarketJs = ReadRepoText(repoRoot, "Server/global_market.mjs");
            List<ServerStarterSeed> serverSeeds = ParseServerStarterSeeds(serverMarketJs);
            Assert.AreEqual(14, serverSeeds.Count, "Server STARTER_LISTINGS must contain exactly 14 entries.");

            for (int i = 0; i < serverSeeds.Count; i++)
            {
                ServerStarterSeed s = serverSeeds[i];
                string expectedId = "mkt_seed_" + (i + 1).ToString("D2", CultureInfo.InvariantCulture);
                Assert.AreEqual(expectedId, s.Id, "Unexpected server seed ID ordering at index " + i);

                Assert.IsTrue(byId.ContainsKey(s.Id), "C# starter listings missing server seed ID: " + s.Id);
                MarketListing c = byId[s.Id];
                Assert.AreEqual(s.ItemId, c.ItemId, "ItemId mismatch for " + s.Id);
                Assert.AreEqual(s.Category, c.Category, "Category mismatch for " + s.Id);
                Assert.AreEqual(s.Quality, c.Quality, "Quality mismatch for " + s.Id);
                Assert.AreEqual(s.Quantity, c.Quantity, "Quantity mismatch for " + s.Id);
                Assert.AreEqual(s.UnitPriceSob, c.UnitPriceSob, "UnitPriceSob mismatch for " + s.Id);
            }
        }

        [Test]
        public void GlobalMarketLocalization_AllKeysAllSevenLanguages_ValidPlaceholdersAndZeroForbiddenUnicode()
        {
            Assert.GreaterOrEqual(GlobalMarketLocalization.KeyCount, 137, "Expected at least 137 localization keys.");
            IReadOnlyCollection<string> keys = GlobalMarketLocalization.AllKeys;
            Assert.AreEqual(GlobalMarketLocalization.KeyCount, keys.Count);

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

                string formatted = GlobalMarketLocalization.FormatLang(lang, "market.msg.listed", "", "", "Ore", 5, 100);
                StringAssert.Contains("Ore", formatted);
                StringAssert.Contains("5", formatted);
                StringAssert.Contains("100", formatted);
            }

            // Every market.err.* literal referenced in GlobalMarketModels.cs must exist in the catalog.
            string assetsRoot = ResolveGameAssetsRoot();
            string modelsSrc = ReadAssetText(assetsRoot, "Scripts/Core/Market/GlobalMarketModels.cs");
            var keySet = new HashSet<string>(keys, StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(modelsSrc, @"""(market\.err\.[a-z0-9_]+)"""))
            {
                string errKey = m.Groups[1].Value;
                Assert.IsTrue(keySet.Contains(errKey), "GlobalMarketModels references missing localization key: " + errKey);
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
                ".gm-toast"
            };
            for (int i = 0; i < requiredSelectors.Length; i++)
            {
                StringAssert.Contains(requiredSelectors[i], ussNoComments,
                    "GlobalMarketModal.uss missing core selector: " + requiredSelectors[i]);
            }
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
    }
}
