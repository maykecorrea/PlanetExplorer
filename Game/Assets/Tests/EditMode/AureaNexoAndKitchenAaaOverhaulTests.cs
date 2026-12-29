using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression guards for the Aurea-Nexo district modals
    /// and Imperial Cosmic Kitchen AAA overhaul: new PNG art and unique GUIDs,
    /// obsidian USS hygiene and alignment, KitchenCookingSystem safety contracts,
    /// sleep/food buff preservation, 7-language localization, controller wiring,
    /// reward ordering, and ESC RequestClose routing across all 3 kitchen hosts.
    /// </summary>
    public sealed class AureaNexoAndKitchenAaaOverhaulTests
    {
        private const string DistrictModalsUssRelative = "Resources/UI/AureaNexoDistrictModals.uss";
        private const string KitchenModalUssRelative = "Resources/UI/KitchenCookingModal.uss";
        private const string KitchenSystemCsRelative = "Scripts/Core/Items/KitchenCookingSystem.cs";
        private const string AureaControllerCsRelative = "Scripts/Presentation/AureaNexo/AureaNexoRuntimeController.cs";
        private const string AureaUnifiedHudCsRelative = "Scripts/Presentation/AureaNexo/AureaNexoRuntimeController.UnifiedHud.cs";
        private const string MotherShipControllerCsRelative = "Scripts/Presentation/MotherShipInteriorRuntimeController.cs";
        private const string GameBootstrapControllerCsRelative = "Scripts/Presentation/GameBootstrapController.cs";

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

        private static readonly (string RelativePath, uint Width, uint Height, byte ExpectedColorType)[] RequiredPngSpecs =
        {
            ("Resources/Textures/UI/AureaNexo/Modals/bg_aurea_lyceum.png", 1376u, 768u, 2),
            ("Resources/Textures/UI/AureaNexo/Modals/bg_aurea_astrolabe.png", 1376u, 768u, 2),
            ("Resources/Textures/UI/AureaNexo/Modals/bg_aurea_termas.png", 1376u, 768u, 2),
            ("Resources/Textures/UI/AureaNexo/Modals/bg_aurea_forge.png", 1376u, 768u, 2),
            ("Resources/Textures/UI/AureaNexo/Modals/icon_aurea_termas.png", 256u, 256u, 6),
            ("Resources/Textures/UI/AureaNexo/Modals/icon_aurea_kitchen_emblem.png", 256u, 256u, 6),
            ("Resources/Textures/UI/AureaNexo/Modals/icon_aurea_forge_emblem.png", 256u, 256u, 6),
            ("Resources/Textures/UI/AureaNexo/Modals/icon_aurea_astrolabe_emblem.png", 256u, 256u, 6),
            ("Resources/Textures/UI/AureaNexo/Modals/icon_aurea_lyceum_emblem.png", 256u, 256u, 6),
            ("Resources/Textures/UI/Kitchen/kitchen_bg_cosmic_galley.png", 1280u, 720u, 255),
            ("Resources/Textures/UI/Kitchen/icon_kitchen_cloche.png", 256u, 256u, 6)
        };

        private static readonly (string Label, string Pattern)[] ForbiddenLegacyBluePatterns =
        {
            ("rgba(12, 22, 46", @"rgba\(\s*12\s*,\s*22\s*,\s*46\b"),
            ("rgba(20, 38, 76", @"rgba\(\s*20\s*,\s*38\s*,\s*76\b"),
            ("rgba(10, 20, 42", @"rgba\(\s*10\s*,\s*20\s*,\s*42\b"),
            ("rgba(20, 28, 48", @"rgba\(\s*20\s*,\s*28\s*,\s*48\b"),
            ("rgba(14, 24, 52", @"rgba\(\s*14\s*,\s*24\s*,\s*52\b"),
            ("rgba(42, 148, 204", @"rgba\(\s*42\s*,\s*148\s*,\s*204\b")
        };

        private static readonly Regex Hex32GuidRegex = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Multiline);

        private static readonly Regex StandaloneEcoRegex = new Regex(
            @"(?<![A-Za-z0-9_])ECO(?![A-Za-z0-9_])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly byte[] PngSignature =
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A
        };

        private static string ResolveAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate))
                    return candidate;

                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts", "Core")))
                    return direct;

                dir = Path.GetDirectoryName(dir);
            }

            Assert.Fail("Could not locate Game/Assets root directory.");
            return string.Empty;
        }

        private static string ResolveAssetPath(string relativePath)
        {
            return Path.Combine(ResolveAssetsRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetFile(string relativePath)
        {
            string full = ResolveAssetPath(relativePath);
            Assert.IsTrue(File.Exists(full), $"Missing asset file: {full}");
            return File.ReadAllText(full, Encoding.UTF8);
        }

        private static uint ReadBigEndianUInt32(byte[] data, int offset)
        {
            return ((uint)data[offset] << 24)
                | ((uint)data[offset + 1] << 16)
                | ((uint)data[offset + 2] << 8)
                | data[offset + 3];
        }

        private static string ReadMetaGuid(string metaFullPath)
        {
            Assert.IsTrue(File.Exists(metaFullPath), $"Missing .meta file: {metaFullPath}");
            string content = File.ReadAllText(metaFullPath, Encoding.UTF8);
            Match m = Hex32GuidRegex.Match(content);
            Assert.IsTrue(m.Success, $"Missing or invalid lowercase 32-hex GUID in: {metaFullPath}");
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

        private static void AssertBalancedBraces(string text, string fileLabel)
        {
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0,
                        $"{fileLabel}: unexpected closing brace at index {i}.");
                }
            }

            Assert.AreEqual(0, depth,
                $"{fileLabel}: unbalanced braces (final depth {depth}).");
        }

        private static bool IsForbiddenUssIconCodePoint(int cp)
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

        private static bool IsForbiddenAureaLocalizationCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF) return true;
            if (cp >= 0x2700 && cp <= 0x27BF) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x2190 || cp == 0x2192 || cp == 0x25B6 || cp == 0x25BE || cp == 0x00D7)
                return true;
            return false;
        }

        private static void AssertNoForbiddenChars(string text, string label, Func<int, bool> isForbidden)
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
                    if (isForbidden(cp))
                    {
                        violations.Add($"{label}:{lineIdx + 1} U+{cp:X4}");
                        break;
                    }
                }
            }

            Assert.IsEmpty(violations,
                $"Forbidden Unicode icon glyphs found in {label}:\n" + string.Join("\n", violations));
        }

        private static string NormalizeSelector(string raw)
        {
            return Regex.Replace(raw.Trim(), @"\s+", " ");
        }

        private static List<string> ExtractCssPropertyValuesBySelectorSuffix(
            string cssNoComments,
            string selectorSuffix,
            string propertyName)
        {
            string suffix = NormalizeSelector(selectorSuffix);
            var values = new List<string>();
            var propRx = new Regex(
                @"(?<![A-Za-z0-9_-])" + Regex.Escape(propertyName) + @"\s*:\s*([^;!}]+)",
                RegexOptions.IgnoreCase);

            foreach (Match block in Regex.Matches(cssNoComments, @"([^{}]+)\{([^{}]*)\}"))
            {
                string[] parts = block.Groups[1].Value.Split(',');
                bool matched = false;
                for (int i = 0; i < parts.Length; i++)
                {
                    string sel = NormalizeSelector(parts[i]);
                    if (sel.Contains(":hover") || sel.Contains(":active") || sel.Contains(":focus"))
                        continue;
                    if (string.Equals(sel, suffix, StringComparison.Ordinal)
                        || sel.EndsWith(" " + suffix, StringComparison.Ordinal)
                        || sel.EndsWith("Button" + suffix, StringComparison.Ordinal))
                    {
                        matched = true;
                        break;
                    }
                }

                if (!matched) continue;

                foreach (Match prop in propRx.Matches(block.Groups[2].Value))
                    values.Add(prop.Groups[1].Value.Trim());
            }

            return values;
        }

        private static List<string> ExtractCssPropertyValuesExact(
            string cssNoComments,
            string exactSelectorSuffix,
            string propertyName)
        {
            string target = NormalizeSelector(exactSelectorSuffix);
            var values = new List<string>();
            var propRx = new Regex(
                @"(?<![A-Za-z0-9_-])" + Regex.Escape(propertyName) + @"\s*:\s*([^;!}]+)",
                RegexOptions.IgnoreCase);

            foreach (Match block in Regex.Matches(cssNoComments, @"([^{}]+)\{([^{}]*)\}"))
            {
                string[] parts = block.Groups[1].Value.Split(',');
                bool matched = false;
                for (int i = 0; i < parts.Length; i++)
                {
                    string sel = NormalizeSelector(parts[i]);
                    if (string.Equals(sel, target, StringComparison.Ordinal)
                        || sel.EndsWith(" " + target, StringComparison.Ordinal))
                    {
                        matched = true;
                        break;
                    }
                }

                if (!matched) continue;

                foreach (Match prop in propRx.Matches(block.Groups[2].Value))
                    values.Add(prop.Groups[1].Value.Trim());
            }

            return values;
        }

        private static string ExtractMethodBody(string text, string signaturePattern)
        {
            Match m = Regex.Match(text, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Method not found for pattern: {signaturePattern}");
            int openIdx = text.IndexOf('{', m.Index);
            Assert.GreaterOrEqual(openIdx, 0, $"Opening brace not found for pattern: {signaturePattern}");

            int depth = 0;
            for (int i = openIdx; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return text.Substring(openIdx, i - openIdx + 1);
                }
            }

            Assert.Fail($"Closing brace not found for pattern: {signaturePattern}");
            return string.Empty;
        }

        private static void AssertValidPng(string relativePath, uint expectedWidth, uint expectedHeight, byte expectedColorType)
        {
            string fullPath = ResolveAssetPath(relativePath);
            Assert.IsTrue(File.Exists(fullPath), $"Missing PNG asset: {fullPath}");

            byte[] bytes = File.ReadAllBytes(fullPath);
            Assert.GreaterOrEqual(bytes.Length, 33, $"Truncated PNG ({bytes.Length} bytes): {relativePath}");

            for (int i = 0; i < PngSignature.Length; i++)
            {
                Assert.AreEqual(PngSignature[i], bytes[i],
                    $"Invalid PNG magic byte at index {i} for {relativePath}.");
            }

            string ihdr = Encoding.ASCII.GetString(bytes, 12, 4);
            Assert.AreEqual("IHDR", ihdr, $"Missing IHDR chunk in {relativePath}.");

            uint width = ReadBigEndianUInt32(bytes, 16);
            uint height = ReadBigEndianUInt32(bytes, 20);
            byte colorType = bytes[25];

            Assert.AreEqual(expectedWidth, width, $"Unexpected PNG width for {relativePath}.");
            Assert.AreEqual(expectedHeight, height, $"Unexpected PNG height for {relativePath}.");

            if (expectedColorType != 255)
            {
                Assert.AreEqual(expectedColorType, colorType,
                    $"Unexpected PNG colorType for {relativePath} (expected {expectedColorType}, got {colorType}).");
            }
            else
            {
                Assert.IsTrue(colorType == 2 || colorType == 6,
                    $"Unexpected PNG colorType for {relativePath} (expected RGB=2 or RGBA=6, got {colorType}).");
            }
        }

        [Test]
        public void NewAureaNexoModalsAndKitchenAssets_ExistWithExpectedDimensionsColorTypesAndUniqueMetaGuids()
        {
            var targetGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < RequiredPngSpecs.Length; i++)
            {
                var spec = RequiredPngSpecs[i];
                AssertValidPng(spec.RelativePath, spec.Width, spec.Height, spec.ExpectedColorType);

                string metaFull = Path.GetFullPath(ResolveAssetPath(spec.RelativePath) + ".meta");
                string guid = ReadMetaGuid(metaFull);
                Assert.IsFalse(targetGuids.ContainsKey(guid),
                    $"Duplicate GUID {guid} shared between {spec.RelativePath} and {(targetGuids.ContainsKey(guid) ? targetGuids[guid] : string.Empty)}.");
                targetGuids[guid] = metaFull;
            }

            string assetsRoot = ResolveAssetsRoot();
            var collisions = new List<string>();
            foreach (string metaPath in Directory.EnumerateFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                string fullMeta = Path.GetFullPath(metaPath);
                string content = File.ReadAllText(fullMeta, Encoding.UTF8);
                Match m = Hex32GuidRegex.Match(content);
                if (!m.Success) continue;
                string guid = m.Groups[1].Value;
                if (targetGuids.TryGetValue(guid, out string ownerMeta)
                    && !string.Equals(ownerMeta, fullMeta, StringComparison.OrdinalIgnoreCase))
                {
                    collisions.Add($"{guid}: {ownerMeta} <-> {fullMeta}");
                }
            }

            Assert.IsEmpty(collisions,
                "GUID collisions detected across Game/Assets:\n" + string.Join("\n", collisions));
        }

        [Test]
        public void AureaNexoDistrictAndKitchenUss_HaveBalancedBraces_ZeroForbiddenUnicode_NoLegacyBlue_AndAlignedControls()
        {
            string cityRaw = ReadAssetFile(DistrictModalsUssRelative);
            string kitchenRaw = ReadAssetFile(KitchenModalUssRelative);

            string cityCss = StripCssComments(cityRaw);
            string kitchenCss = StripCssComments(kitchenRaw);

            AssertBalancedBraces(cityCss, DistrictModalsUssRelative);
            AssertBalancedBraces(kitchenCss, KitchenModalUssRelative);

            AssertNoForbiddenChars(cityRaw, DistrictModalsUssRelative, IsForbiddenUssIconCodePoint);
            AssertNoForbiddenChars(kitchenRaw, KitchenModalUssRelative, IsForbiddenUssIconCodePoint);

            var blueViolations = new List<string>();
            for (int i = 0; i < ForbiddenLegacyBluePatterns.Length; i++)
            {
                var (label, pattern) = ForbiddenLegacyBluePatterns[i];
                if (Regex.IsMatch(cityCss, pattern, RegexOptions.IgnoreCase))
                    blueViolations.Add($"{DistrictModalsUssRelative}: {label}");
                if (Regex.IsMatch(kitchenCss, pattern, RegexOptions.IgnoreCase))
                    blueViolations.Add($"{KitchenModalUssRelative}: {label}");
            }

            Assert.IsEmpty(blueViolations,
                "Legacy blue backgrounds found:\n" + string.Join("\n", blueViolations));

            Assert.Contains("center",
                ExtractCssPropertyValuesBySelectorSuffix(cityCss, ".anx-svc-close-btn", "align-items"),
                "AureaNexoDistrictModals.uss .anx-svc-close-btn must set align-items: center.");
            Assert.Contains("center",
                ExtractCssPropertyValuesBySelectorSuffix(cityCss, ".anx-svc-close-btn", "justify-content"),
                "AureaNexoDistrictModals.uss .anx-svc-close-btn must set justify-content: center.");

            Assert.Contains("center",
                ExtractCssPropertyValuesBySelectorSuffix(kitchenCss, ".kitchen-close-btn", "align-items"),
                "KitchenCookingModal.uss .kitchen-close-btn must set align-items: center.");
            Assert.Contains("center",
                ExtractCssPropertyValuesBySelectorSuffix(kitchenCss, ".kitchen-close-btn", "justify-content"),
                "KitchenCookingModal.uss .kitchen-close-btn must set justify-content: center.");

            List<string> greatVfxTopValues = ExtractCssPropertyValuesExact(
                kitchenCss,
                ".kitchen-result-card--great .kitchen-result-card-vfx",
                "top");
            Assert.Contains("214px", greatVfxTopValues,
                "KitchenCookingModal.uss .kitchen-result-card--great .kitchen-result-card-vfx must set top: 214px.");
        }

        [Test]
        public void KitchenCookingSystem_AureaNexoTavern_PantryValidation_AndSafeRefundContracts()
        {
            Assert.IsTrue(Enum.IsDefined(typeof(KitchenLocation), "AureaNexoTavern"),
                "KitchenLocation enum must define AureaNexoTavern.");
            Assert.AreEqual(KitchenLocation.AureaNexoTavern, (KitchenLocation)Enum.Parse(typeof(KitchenLocation), "AureaNexoTavern"));
            Assert.AreEqual(50, KitchenCookingSystem.MaxPantryPurchaseQuantity,
                "KitchenCookingSystem.MaxPantryPurchaseQuantity must be 50.");

            var pantry = KitchenCookingSystem.GetPantryOffers();
            Assert.IsNotNull(pantry);
            Assert.Greater(pantry.Count, 0, "Expected at least one pantry offer.");
            string sampleItemId = pantry[0].ItemId;

            var inv = new InventorySystem { Gold = 5000 };
            bool zeroOk = KitchenCookingSystem.BuyPantryIngredient(sampleItemId, 0, inv, out string zeroMsg);
            Assert.IsFalse(zeroOk, "BuyPantryIngredient must reject quantity 0.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(zeroMsg), "Rejection message for quantity 0 must be non-empty.");
            Assert.AreEqual(5000, inv.Gold, "Gold must not change when quantity is 0.");
            Assert.AreEqual(0, inv.GetCount(sampleItemId), "Inventory must not receive items when quantity is 0.");

            bool negOk = KitchenCookingSystem.BuyPantryIngredient(sampleItemId, -5, inv, out string negMsg);
            Assert.IsFalse(negOk, "BuyPantryIngredient must reject negative quantity.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(negMsg), "Rejection message for negative quantity must be non-empty.");
            Assert.AreEqual(5000, inv.Gold, "Gold must not change when quantity is negative.");
            Assert.AreEqual(0, inv.GetCount(sampleItemId), "Inventory must not receive items when quantity is negative.");

            string kitchenCode = StripCSharpComments(ReadAssetFile(KitchenSystemCsRelative));
            string refundBody = ExtractMethodBody(kitchenCode, @"private\s+static\s+void\s+RefundIngredients\s*\([^)]*\)");
            Assert.IsTrue(Regex.IsMatch(refundBody, @"\bif\s*\(\s*!?\s*inv\.AddItem\s*\("),
                "RefundIngredients must inspect the boolean return value of inv.AddItem(...).");
            Assert.IsTrue(refundBody.IndexOf("Overflow", StringComparison.Ordinal) >= 0,
                "RefundIngredients must route unrefunded remainders into OverflowMailbox.");

            string cookBody = ExtractMethodBody(kitchenCode, @"public\s+static\s+KitchenCookResult\s+CookWithOutcome\s*\([^)]*\)");
            int canReceiveIdx = cookBody.IndexOf("CanReceiveCookOutput(", StringComparison.Ordinal);
            int consumeIdx = cookBody.IndexOf("ConsumeIngredients(", StringComparison.Ordinal);
            int rngIdx = cookBody.IndexOf("rng01", StringComparison.Ordinal);
            Assert.GreaterOrEqual(canReceiveIdx, 0, "CookWithOutcome must call CanReceiveCookOutput(...).");
            Assert.GreaterOrEqual(consumeIdx, 0, "CookWithOutcome must call ConsumeIngredients(...).");
            Assert.GreaterOrEqual(rngIdx, 0, "CookWithOutcome must reference rng01 for outcome roll.");
            Assert.Less(canReceiveIdx, consumeIdx, "CanReceiveCookOutput must run BEFORE ConsumeIngredients.");
            Assert.Less(canReceiveIdx, rngIdx, "CanReceiveCookOutput must run BEFORE rolling rng01.");
        }

        [Test]
        public void EquipmentAndConsumableSystem_SleepPreservesPositivePotionStatuses_AndEatDoesNotDowngradeStrongerBuff()
        {
            var arcanePotion = PotionBuffSystem.Get("pot_arcane_t2");
            Assert.IsNotNull(arcanePotion, "Expected pot_arcane_t2 in PotionBuffSystem.");
            Assert.Contains(StatusEffectType.Faith, arcanePotion.InflictedBuffStatuses,
                "pot_arcane_t2 should inflict StatusEffectType.Faith.");

            var sleepUnit = new CombatUnitState
            {
                UnitId = "hero_sleep_test",
                Name = "Valerius",
                BaseMaxHp = 200,
                BaseMaxMp = 100,
                CurrentHp = 15,
                CurrentMp = 5,
                Hunger = 80f,
                Thirst = 80f,
                IsDowned = false,
                IsPermanentlyDead = false
            };
            sleepUnit.ActivePotionBuffs.Add(new ActivePotionBuff
            {
                PotionId = "pot_arcane_t2",
                Name = arcanePotion.DisplayName,
                RemainingSeconds = 300f,
                TotalSeconds = 600f
            });
            sleepUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Faith, RemainingSeconds = 300f });
            sleepUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 120f });
            sleepUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 60f });

            ConsumableAndFoodRules.ApplySleepRecovery(
                new[] { sleepUnit },
                "aurea_nexo",
                out bool manaRecovered,
                out string sleepLog);

            Assert.IsTrue(manaRecovered, "ApplySleepRecovery must restore mana.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(sleepLog), "ApplySleepRecovery must return a status log.");
            Assert.AreEqual(sleepUnit.MaxHp, sleepUnit.CurrentHp, "ApplySleepRecovery must restore full HP.");
            Assert.AreEqual(sleepUnit.MaxMp, sleepUnit.CurrentMp, "ApplySleepRecovery must restore full MP.");
            Assert.IsTrue(sleepUnit.Statuses.Exists(s => s.Type == StatusEffectType.Faith && s.RemainingSeconds > 0f),
                "Positive status backed by ActivePotionBuffs (Faith) must survive ApplySleepRecovery.");
            Assert.IsFalse(sleepUnit.Statuses.Exists(s => s.Type == StatusEffectType.Poison),
                "Debuff status (Poison) must be cleared by ApplySleepRecovery.");
            Assert.IsFalse(sleepUnit.Statuses.Exists(s => s.Type == StatusEffectType.Haste),
                "Unbacked positive status (Haste) must not survive ApplySleepRecovery without matching ActivePotionBuff.");

            var recipes = KitchenCookingSystem.GetAllRecipes();
            KitchenRecipeInfo pair = null;
            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                if (r?.ResultDef != null && r.SuperiorResultDef != null && !r.ResultDef.IsDrink)
                {
                    pair = r;
                    break;
                }
            }
            Assert.IsNotNull(pair, "Expected at least one non-drink food recipe with a Superior variant.");

            ItemDefinition normalDef = pair.ResultDef;
            ItemDefinition superiorDef = pair.SuperiorResultDef;

            var eatUnit = new CombatUnitState
            {
                UnitId = "hero_eat_test",
                Name = "Lyra",
                BaseMaxHp = 200,
                BaseMaxMp = 100,
                CurrentHp = 200,
                CurrentMp = 100,
                Hunger = 40f,
                Thirst = 90f,
                IsDowned = false,
                IsPermanentlyDead = false
            };
            eatUnit.ActiveFoodBuffs.Add(new ActiveFoodBuff
            {
                FoodId = superiorDef.Id,
                Name = superiorDef.Name,
                IsSpecialFood = superiorDef.IsSpecialFood,
                IsDrink = superiorDef.IsDrink,
                RemainingSeconds = 600f,
                TotalSeconds = 900f,
                BuffAtk = superiorDef.BuffAtk,
                BuffMag = superiorDef.BuffMag,
                BuffDef = superiorDef.BuffDef,
                BuffSpeed = superiorDef.BuffSpeed,
                BuffMaxHp = superiorDef.BuffMaxHp,
                BuffMaxMp = superiorDef.BuffMaxMp,
                BuffCritChance = superiorDef.BuffCritChance,
                BuffHitChance = superiorDef.BuffHitChance
            });

            var foodInv = new InventorySystem { Gold = 0 };
            Assert.IsTrue(foodInv.AddItem(normalDef.Id, 1), "Setup failed to add normal food item to inventory.");

            bool ate = ConsumableAndFoodRules.EatBuffFood(eatUnit, normalDef.Id, foodInv, out string eatReason);
            Assert.IsTrue(ate, $"EatBuffFood should still allow eating for Hunger refill: {eatReason}");
            Assert.AreEqual(0, foodInv.GetCount(normalDef.Id), "Normal food item should be consumed.");
            Assert.Greater(eatUnit.Hunger, 40f, "Eating normal food should refill Hunger.");
            Assert.IsTrue(eatUnit.ActiveFoodBuffs.Exists(b => b != null && b.FoodId == superiorDef.Id),
                "Active Superior food buff must NOT be downgraded when eating normal food for Hunger refill.");
            Assert.IsFalse(eatUnit.ActiveFoodBuffs.Exists(b => b != null && b.FoodId == normalDef.Id),
                "Normal food buff must NOT replace an active stronger Superior buff.");
        }

        [Test]
        public void AureaNexoLocalizationCatalog_TavernPluralization_AndNewSubtitles_AllSevenLanguages()
        {
            for (int i = 0; i < AllSevenLanguages.Length; i++)
            {
                GameLanguage lang = AllSevenLanguages[i];

                string body1 = AureaNexoLocalizationCatalog.GetTavernBody(lang, 1);
                string body4 = AureaNexoLocalizationCatalog.GetTavernBody(lang, 4);

                Assert.IsFalse(string.IsNullOrWhiteSpace(body1), $"GetTavernBody({lang}, 1) must be non-empty.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(body4), $"GetTavernBody({lang}, 4) must be non-empty.");
                Assert.AreNotEqual(body1, body4, $"GetTavernBody({lang}) must differ for 1 vs 4.");

                AssertNoForbiddenChars(body1, $"GetTavernBody({lang}, 1)", IsForbiddenAureaLocalizationCodePoint);
                AssertNoForbiddenChars(body4, $"GetTavernBody({lang}, 4)", IsForbiddenAureaLocalizationCodePoint);
                Assert.IsFalse(StandaloneEcoRegex.IsMatch(body1), $"Standalone ECO found in GetTavernBody({lang}, 1).");
                Assert.IsFalse(StandaloneEcoRegex.IsMatch(body4), $"Standalone ECO found in GetTavernBody({lang}, 4).");

                switch (lang)
                {
                    case GameLanguage.BR:
                    case GameLanguage.PT:
                        Assert.IsTrue(body1.Contains("1 her\u00F3i"), $"[{lang}] expected singular '1 her\u00F3i' in: {body1}");
                        Assert.IsFalse(body1.Contains("1 her\u00F3is"), $"[{lang}] forbidden plural '1 her\u00F3is' in: {body1}");
                        Assert.IsTrue(body4.Contains("4 her\u00F3is"), $"[{lang}] expected plural '4 her\u00F3is' in: {body4}");
                        break;
                    case GameLanguage.EN:
                        Assert.IsTrue(body1.Contains("1 hero"), $"[EN] expected singular '1 hero' in: {body1}");
                        Assert.IsFalse(body1.Contains("1 heroes"), $"[EN] forbidden plural '1 heroes' in: {body1}");
                        Assert.IsTrue(body4.Contains("4 heroes"), $"[EN] expected plural '4 heroes' in: {body4}");
                        break;
                    case GameLanguage.FR:
                        Assert.IsTrue(body1.Contains("1 h\u00E9ros actif"), $"[FR] expected singular '1 h\u00E9ros actif' in: {body1}");
                        Assert.IsFalse(body1.Contains("1 h\u00E9ros actifs"), $"[FR] forbidden plural '1 h\u00E9ros actifs' in: {body1}");
                        Assert.IsTrue(body4.Contains("4 h\u00E9ros actifs"), $"[FR] expected plural '4 h\u00E9ros actifs' in: {body4}");
                        break;
                    case GameLanguage.AL:
                        Assert.IsTrue(body1.Contains("1 aktiver Held"), $"[AL] expected singular '1 aktiver Held' in: {body1}");
                        Assert.IsFalse(body1.Contains("1 aktive Helden"), $"[AL] forbidden plural '1 aktive Helden' in: {body1}");
                        Assert.IsTrue(body4.Contains("4 aktive Helden"), $"[AL] expected plural '4 aktive Helden' in: {body4}");
                        break;
                    case GameLanguage.CH:
                        Assert.IsTrue(body1.Contains("1"), $"[CH] expected '1' in: {body1}");
                        Assert.IsTrue(body4.Contains("4"), $"[CH] expected '4' in: {body4}");
                        break;
                    case GameLanguage.AR:
                        Assert.IsTrue(body1.Contains("\u0628\u0637\u0644 \u0648\u0627\u062D\u062F"), $"[AR] expected Arabic singular in: {body1}");
                        Assert.IsFalse(body1.Contains("1 \u0623\u0628\u0637\u0627\u0644"), $"[AR] forbidden plural '1 \u0623\u0628\u0637\u0627\u0644' in: {body1}");
                        Assert.IsTrue(body4.Contains("4 \u0623\u0628\u0637\u0627\u0644"), $"[AR] expected plural '4 \u0623\u0628\u0637\u0627\u0644' in: {body4}");
                        break;
                }

                var entries = new[]
                {
                    ("GetTavernSubtitle", AureaNexoLocalizationCatalog.GetTavernSubtitle(lang)),
                    ("GetLyceumSubtitle", AureaNexoLocalizationCatalog.GetLyceumSubtitle(lang)),
                    ("GetDocksSubtitle", AureaNexoLocalizationCatalog.GetDocksSubtitle(lang)),
                    ("GetContractsSubtitle", AureaNexoLocalizationCatalog.GetContractsSubtitle(lang, 7)),
                    ("GetKitchenAureaTavernTitle", AureaNexoLocalizationCatalog.GetKitchenAureaTavernTitle(lang))
                };

                for (int e = 0; e < entries.Length; e++)
                {
                    var (name, value) = entries[e];
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"{name}({lang}) must be non-empty.");
                    AssertNoForbiddenChars(value, $"{name}({lang})", IsForbiddenAureaLocalizationCodePoint);
                    Assert.IsFalse(StandaloneEcoRegex.IsMatch(value), $"Standalone ECO found in {name}({lang}).");
                    if (name == "GetContractsSubtitle")
                        Assert.IsTrue(value.Contains("7"), $"GetContractsSubtitle({lang}, 7) must contain leader level '7'.");
                }
            }
        }

        [Test]
        public void AureaNexoController_AndThreeKitchenEscHosts_WireDistrictModalsArtLocationRewardOrderAndRequestClose()
        {
            string ctrlCode = StripCSharpComments(ReadAssetFile(AureaControllerCsRelative));
            Assert.IsTrue(ctrlCode.Contains("AureaNexoDistrictModals"),
                "AureaNexoRuntimeController.cs must load/wire AureaNexoDistrictModals.");
            Assert.IsTrue(ctrlCode.Contains("bg_aurea_lyceum"),
                "AureaNexoRuntimeController.cs must wire bg_aurea_lyceum.");
            Assert.IsTrue(ctrlCode.Contains("bg_aurea_astrolabe"),
                "AureaNexoRuntimeController.cs must wire bg_aurea_astrolabe.");
            Assert.IsTrue(ctrlCode.Contains("bg_aurea_termas"),
                "AureaNexoRuntimeController.cs must wire bg_aurea_termas.");
            Assert.IsTrue(ctrlCode.Contains("frame_aurea_medallion_ring"),
                "AureaNexoRuntimeController.cs must wire frame_aurea_medallion_ring.");
            Assert.IsTrue(ctrlCode.Contains("frame_aurea_tab_banner_"),
                "AureaNexoRuntimeController.cs must wire frame_aurea_tab_banner_ assets.");
            Assert.IsTrue(ctrlCode.Contains("KitchenLocation.AureaNexoTavern"),
                "AureaNexoRuntimeController.cs must open Tavern kitchen with KitchenLocation.AureaNexoTavern.");

            string completeContractBody = ExtractMethodBody(
                ctrlCode,
                @"public\s+bool\s+CompleteContract\s*\([^)]*\)");
            int markCompletedIdx = completeContractBody.IndexOf("MarkAureaNexoContractCompleted", StringComparison.Ordinal);
            Match goldRewardMatch = Regex.Match(completeContractBody, @"\.Gold\s*\+?=");
            int goldRewardIdx = goldRewardMatch.Success ? goldRewardMatch.Index : -1;
            int xpRewardIdx = completeContractBody.IndexOf("AwardExperience", StringComparison.Ordinal);
            Assert.GreaterOrEqual(markCompletedIdx, 0,
                "CompleteContract must call MarkAureaNexoContractCompleted.");
            Assert.GreaterOrEqual(goldRewardIdx, 0,
                "CompleteContract must grant Gold reward.");
            Assert.GreaterOrEqual(xpRewardIdx, 0,
                "CompleteContract must call AwardExperience.");
            Assert.Less(goldRewardIdx, markCompletedIdx,
                "CompleteContract must grant Gold reward BEFORE MarkAureaNexoContractCompleted.");
            Assert.Less(xpRewardIdx, markCompletedIdx,
                "CompleteContract must grant XP reward BEFORE MarkAureaNexoContractCompleted.");

            string unifiedHudCode = StripCSharpComments(ReadAssetFile(AureaUnifiedHudCsRelative));
            Assert.IsTrue(unifiedHudCode.Contains("_kitchenModal.RequestClose()"),
                "AureaNexoRuntimeController.UnifiedHud.cs must route ESC to _kitchenModal.RequestClose().");
            Assert.IsFalse(unifiedHudCode.Contains("_kitchenModal.Hide()"),
                "AureaNexoRuntimeController.UnifiedHud.cs must not bypass RequestClose() with _kitchenModal.Hide().");

            string motherShipCode = StripCSharpComments(ReadAssetFile(MotherShipControllerCsRelative));
            Assert.IsTrue(motherShipCode.Contains("_kitchenModal.RequestClose()"),
                "MotherShipInteriorRuntimeController.cs must route ESC to _kitchenModal.RequestClose().");

            string bootstrapCode = StripCSharpComments(ReadAssetFile(GameBootstrapControllerCsRelative));
            Assert.IsTrue(bootstrapCode.Contains("_baseKitchenModal.RequestClose()"),
                "GameBootstrapController.cs must route ESC to _baseKitchenModal.RequestClose().");
        }
    }
}
