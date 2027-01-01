using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guard and flow tests for the redesigned full-bleed 3-column
    /// Blacksmith Gem Sanctuary UI wiring, USS compatibility, required art assets,
    /// and the underlying Gem socket / Destiny Crystal / 2-to-1 fusion methodologies.
    /// Zero UnityEngine / UnityEditor dependencies.
    /// </summary>
    public sealed class BlacksmithGemSanctuaryLayoutAndFlowTests
    {
        private const string GemSanctuaryRelPath =
            "Game/Assets/Scripts/Presentation/UI/DwarfMerchantAndBlacksmithModal.GemSanctuary.cs";
        private const string BlacksmithModalRelPath =
            "Game/Assets/Scripts/Presentation/UI/DwarfMerchantAndBlacksmithModal.cs";
        private const string GemSanctuaryArtRelPath =
            "Game/Assets/Scripts/Presentation/UI/GemSanctuaryArt.cs";
        private const string GemWorkshopUssRelPath =
            "Game/Assets/Resources/UI/GemWorkshopSanctum.uss";
        private const string GemSanctuaryTexDirRelPath =
            "Game/Assets/Resources/Textures/UI/GemSanctuary";

        private static readonly string[] RequiredSanctuaryTextures =
        {
            "altar_clean_bg",
            "btn_gold_cta",
            "pill_green_neon",
            "hex_socket_gold",
            "hex_socket_iron",
            "gauge_housing",
            "gauge_arc",
            "gauge_needle",
            "icon_sob",
            "icon_stardust",
            "icon_tab_gems",
            "icon_reactor_emblem",
            "aura_hex_burst_gold",
            "aura_hex_burst_crimson",
            "aether_socket_vortex_star",
            "aether_flare_star",
            "aether_flare_burst",
            "gem_master_rubi",
            "gem_master_safira",
            "gem_master_esmeralda",
            "gem_master_diamante",
            "gem_master_ametista",
            "gem_master_opala"
        };

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets"))
                    && Directory.Exists(Path.Combine(dir, "Server")))
                {
                    return dir;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static string ReadRepoFile(string relativePath)
        {
            string fullPath = Path.Combine(ResolveRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), $"Required file not found: {fullPath}");
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int n = source.Length;
            while (i < n)
            {
                char c = source[i];
                char next = i + 1 < n ? source[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < n && source[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }
                if (c == '@' && next == '"')
                {
                    sb.Append(c).Append(next);
                    i += 2;
                    while (i < n)
                    {
                        sb.Append(source[i]);
                        if (source[i] == '"')
                        {
                            if (i + 1 < n && source[i + 1] == '"')
                            {
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '"')
                {
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        sb.Append(source[i]);
                        if (source[i] == '\\' && i + 1 < n)
                        {
                            sb.Append(source[i + 1]);
                            i += 2;
                            continue;
                        }
                        if (source[i] == '"')
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '\'')
                {
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        sb.Append(source[i]);
                        if (source[i] == '\\' && i + 1 < n)
                        {
                            sb.Append(source[i + 1]);
                            i += 2;
                            continue;
                        }
                        if (source[i] == '\'')
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static string StripCssComments(string css)
        {
            return Regex.Replace(css, @"/\*[\s\S]*?\*/", string.Empty);
        }

        private static string ExtractMethodBody(string code, string signatureRegex, string methodNameForAssert)
        {
            var match = Regex.Match(code, signatureRegex);
            Assert.IsTrue(match.Success, $"Method '{methodNameForAssert}' not found using pattern: {signatureRegex}");

            int braceStart = code.IndexOf('{', match.Index + match.Length - 1);
            if (braceStart < 0)
            {
                // Expression-bodied member fallback up to semicolon
                int semi = code.IndexOf(';', match.Index + match.Length - 1);
                Assert.GreaterOrEqual(semi, 0, $"Could not find body for method '{methodNameForAssert}'.");
                return code.Substring(match.Index, semi - match.Index + 1);
            }

            // Ensure there isn't a semicolon terminating a declaration before '{'
            int semiBeforeBrace = code.IndexOf(';', match.Index + match.Length - 1);
            if (semiBeforeBrace >= 0 && semiBeforeBrace < braceStart)
            {
                return code.Substring(match.Index, semiBeforeBrace - match.Index + 1);
            }

            int depth = 0;
            for (int i = braceStart; i < code.Length; i++)
            {
                char c = code[i];
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(braceStart, i - braceStart + 1);
                }
            }
            Assert.Fail($"Unbalanced braces while extracting body of '{methodNameForAssert}'.");
            return string.Empty;
        }

        private static ItemDefinition PickSocketableWeapon()
        {
            var weapon = ItemCatalog.All
                .Where(d => d != null
                            && d.Category == ItemCategory.Equipment
                            && d.EquipSlot == EquipmentSlot.Weapon
                            && d.GemSlots >= 1
                            && !UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(d))
                .OrderBy(d => d.RequiredLevel)
                .ThenBy(d => d.Id, StringComparer.Ordinal)
                .FirstOrDefault();

            if (weapon != null) return weapon;
            return ItemCatalog.Get(DestinyCrystalGems.SwordOfDestinyItemId);
        }

        [Test]
        public void GemSanctuary_UsesFullBleedFlexLayout_AndWiresCoreMethodologyApis()
        {
            string raw = ReadRepoFile(GemSanctuaryRelPath);
            string code = StripCSharpComments(raw);

            string[] forbiddenLegacySymbols =
            {
                "AltarArchAnchors",
                "AltarPedestalAnchors",
                "PaintAetherConduitsNeon",
                "BuildGemSanctuaryTopTrapezoidPlaque"
            };
            foreach (string symbol in forbiddenLegacySymbols)
            {
                Assert.IsFalse(
                    code.Contains(symbol),
                    $"Legacy altar/plaque symbol '{symbol}' must not be used in {GemSanctuaryRelPath}.");
            }

            string[] requiredSymbols =
            {
                "SanctuaryMode",
                "GemSocketRules.PreviewChange",
                "GemSocketRules.TrySocket",
                "GemSocketRules.TryUnsocket",
                "GemSocketRules.GetDestinySocketViews",
                "PointerLeaveEvent",
                "btn_gem_mode_socket",
                "btn_gem_mode_fuse",
                "btn_gem_socket_cta",
                "btn_gem_unsocket_cta",
                "btn_gem_fuse_cta",
                "PaintWorkshopBackdropGlow",
                "CollectOwnedDestinyCrystalEntries"
            };
            foreach (string symbol in requiredSymbols)
            {
                Assert.IsTrue(
                    code.Contains(symbol),
                    $"Expected symbol/control id '{symbol}' to be referenced in {GemSanctuaryRelPath}.");
            }
        }

        [Test]
        public void BlacksmithModalShell_HasCleanTopBar_AndNoUnreachableDeadCodeInGemWorkshop()
        {
            string raw = ReadRepoFile(BlacksmithModalRelPath);
            string code = StripCSharpComments(raw);

            string forgeBody = ExtractMethodBody(
                code,
                @"\bvoid\s+BuildBlacksmithForgeView\s*\(",
                "BuildBlacksmithForgeView");
            Assert.IsFalse(
                forgeBody.Contains("BuildGemSanctuaryTopTrapezoidPlaque"),
                "BuildBlacksmithForgeView must not add BuildGemSanctuaryTopTrapezoidPlaque to the top bar.");

            string gemSubViewBody = ExtractMethodBody(
                code,
                @"\bvoid\s+BuildGemWorkshopSubView\s*\(",
                "BuildGemWorkshopSubView");
            Assert.IsTrue(
                Regex.IsMatch(gemSubViewBody, @"BuildGemSanctuaryAaaView\s*\(\s*root\s*\)\s*;"),
                "BuildGemWorkshopSubView must delegate cleanly to BuildGemSanctuaryAaaView(root);.");
            Assert.IsFalse(
                Regex.IsMatch(gemSubViewBody, @"return\s*;\s*EnsureGemWorkshopStyleSheet\s*\(\s*\)\s*;"),
                "BuildGemWorkshopSubView must not contain unreachable EnsureGemWorkshopStyleSheet(); right after return;.");

            string destinyCollectBody = ExtractMethodBody(
                code,
                @"\bCollectOwnedDestinyCrystalEntries\s*\(",
                "CollectOwnedDestinyCrystalEntries");
            Assert.IsTrue(
                destinyCollectBody.Contains("HistoricalStacks"),
                "CollectOwnedDestinyCrystalEntries must scan HistoricalStacks for owned Destiny Crystals.");
        }

        [Test]
        public void GemWorkshopSanctumUss_HasNoUnsupportedProperties_AndHasResponsiveBreakpoints()
        {
            string uss = ReadRepoFile(GemWorkshopUssRelPath);

            int startIdx = uss.IndexOf("/* === SANTU\u00C1RIO DAS GEMAS", StringComparison.OrdinalIgnoreCase);
            if (startIdx < 0)
                startIdx = uss.IndexOf(".pd-gs-", StringComparison.Ordinal);
            Assert.GreaterOrEqual(startIdx, 0, $"Could not locate .pd-gs-* section in {GemWorkshopUssRelPath}.");

            string gsSection = StripCssComments(uss.Substring(startIdx));

            var forbiddenPatterns = new Dictionary<string, string>
            {
                { "gap:", @"(?<![a-zA-Z0-9_-])gap\s*:" },
                { "box-shadow:", @"box-shadow\s*:" },
                { "linear-gradient(", @"linear-gradient\s*\(" },
                { "radial-gradient(", @"radial-gradient\s*\(" }
            };
            foreach (var kv in forbiddenPatterns)
            {
                Assert.IsFalse(
                    Regex.IsMatch(gsSection, kv.Value, RegexOptions.IgnoreCase),
                    $"Unsupported Unity UI Toolkit property '{kv.Key}' found inside .pd-gs-* section of {GemWorkshopUssRelPath}.");
            }

            string[] requiredSelectors =
            {
                ".pd-gs-columns",
                ".pd-gs-col-left",
                ".pd-gs-col-center",
                ".pd-gs-col-right",
                ".pd-gs-compare-row",
                ".pd-gs-fam-bar",
                ".pd-gs-evo-strip",
                ".pd-gs-manometer"
            };
            foreach (string selector in requiredSelectors)
            {
                Assert.IsTrue(
                    gsSection.Contains(selector),
                    $"Missing required selector '{selector}' in .pd-gs-* section of {GemWorkshopUssRelPath}.");
            }

            Assert.IsTrue(
                Regex.IsMatch(gsSection, @"\.pd-gw--compact\b[\s\S]{0,60}\.pd-gs-"),
                "Expected responsive .pd-gw--compact overrides for .pd-gs-* classes.");
            Assert.IsTrue(
                Regex.IsMatch(gsSection, @"\.pd-gw--tight\b[\s\S]{0,60}\.pd-gs-"),
                "Expected responsive .pd-gw--tight overrides for .pd-gs-* classes.");
        }

        [Test]
        public void GemSanctuaryArt_RequiredPngTexturesExistWithMeta()
        {
            string repoRoot = ResolveRepoRoot();
            string texDir = Path.Combine(repoRoot, GemSanctuaryTexDirRelPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(Directory.Exists(texDir), $"Texture directory missing: {texDir}");

            string artCode = ReadRepoFile(GemSanctuaryArtRelPath);
            var missing = new List<string>();

            foreach (string texName in RequiredSanctuaryTextures)
            {
                string pngPath = Path.Combine(texDir, texName + ".png");
                string metaPath = pngPath + ".meta";

                if (!File.Exists(pngPath) || new FileInfo(pngPath).Length == 0)
                    missing.Add(texName + ".png");
                if (!File.Exists(metaPath) || new FileInfo(metaPath).Length == 0)
                    missing.Add(texName + ".png.meta");

                // All explicit names except gem_master_* (constructed via prefix) should be declared in GemSanctuaryArt.cs
                Assert.IsTrue(
                    artCode.Contains("\"" + texName + "\"") || texName.StartsWith("gem_master_", StringComparison.Ordinal),
                    $"Texture '{texName}' should be referenced in {GemSanctuaryArtRelPath}.");
            }

            Assert.AreEqual(0, missing.Count, "Missing GemSanctuary texture/meta files: " + string.Join(", ", missing));
        }

        [Test]
        public void GemMethodology_SocketReplacePreviewAndFreeUnsocket_WorksEndToEnd()
        {
            ItemDefinition weapon = PickSocketableWeapon();
            Assert.IsNotNull(weapon, "Expected at least one socketable weapon in ItemCatalog.");

            var inv = new InventorySystem();
            inv.AddItem(weapon.Id, 1);
            inv.AddItem("gem_rubi_t1", 1);
            inv.AddItem("gem_rubi_t2", 1);

            var unit = new CombatUnitState { UnitId = "hero_gs_test", Name = "Kael", Level = 40 };
            Assert.IsTrue(EquipmentManager.EquipItem(unit, weapon.Id, inv, out string equipReason), equipReason);

            int baseAtk = unit.EffectiveAtk;
            int baseGold = inv.Gold;

            // 1. PreviewChange before socketing must show positive ATQ delta without side effects.
            var preview = GemSocketRules.PreviewChange(unit, EquipmentSlot.Weapon, 0, "gem_rubi_t1");
            var atkLine = preview.FirstOrDefault(l => l.Key == "atk");
            Assert.IsNotNull(atkLine, "PreviewChange must include 'atk' line.");
            Assert.IsTrue(atkLine.HasChange, "PreviewChange 'atk' line should report HasChange.");
            Assert.Greater(atkLine.Delta, 0f, "Socketing gem_rubi_t1 must preview a positive ATQ delta.");
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t1"), "PreviewChange must not consume the gem.");
            Assert.IsNull(GemSocketRules.GetActiveGemId(unit, EquipmentSlot.Weapon, 0), "PreviewChange must not mutate unit sockets.");

            // 2. Socket gem_rubi_t1.
            var socketRes = GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, 0, "gem_rubi_t1", inv);
            Assert.AreEqual(GemSocketResultCode.Socketed, socketRes.Code);
            Assert.AreEqual(0, inv.GetCount("gem_rubi_t1"));
            Assert.AreEqual("gem_rubi_t1", GemSocketRules.GetActiveGemId(unit, EquipmentSlot.Weapon, 0));
            Assert.Greater(unit.EffectiveAtk, baseAtk);

            // 3. Atomic replace with gem_rubi_t2 returns gem_rubi_t1 intact to the bag.
            var replaceRes = GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, 0, "gem_rubi_t2", inv);
            Assert.AreEqual(GemSocketResultCode.Replaced, replaceRes.Code);
            Assert.AreEqual("gem_rubi_t1", replaceRes.PreviousGemItemId);
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t1"), "Replaced gem_rubi_t1 must return to bag.");
            Assert.AreEqual(0, inv.GetCount("gem_rubi_t2"));
            Assert.AreEqual("gem_rubi_t2", GemSocketRules.GetActiveGemId(unit, EquipmentSlot.Weapon, 0));

            // 4. Free unsocket returns gem_rubi_t2 intact to the bag and restores stats.
            var unsocketRes = GemSocketRules.TryUnsocket(unit, EquipmentSlot.Weapon, 0, inv);
            Assert.AreEqual(GemSocketResultCode.Removed, unsocketRes.Code);
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t2"), "Unsocketed gem_rubi_t2 must return intact to bag.");
            Assert.AreEqual(baseGold, inv.Gold, "Unsocketing must be free.");
            Assert.IsNull(GemSocketRules.GetActiveGemId(unit, EquipmentSlot.Weapon, 0));
            Assert.AreEqual(baseAtk, unit.EffectiveAtk);
        }

        [Test]
        public void GemMethodology_DestinyCrystal_SocketsAndUnsocketsOnSwordOfDestiny()
        {
            var inv = new InventorySystem();
            inv.AddItem(DestinyCrystalGems.SwordOfDestinyItemId, 1);

            var ordered = DestinyCrystalGems.OrderedBySocket();
            Assert.GreaterOrEqual(ordered.Count, 1, "Expected Destiny Crystals registered in catalog.");
            var firstCrystal = ordered[0];
            Assert.IsNotNull(ItemCatalog.Get(firstCrystal.CrystalId), $"Crystal '{firstCrystal.CrystalId}' must exist in ItemCatalog.");
            inv.AddItem(firstCrystal.CrystalId, 1);

            var unit = new CombatUnitState { UnitId = "hero_destiny_gs_test", Name = "Kael", Level = 30 };
            Assert.IsTrue(
                EquipmentManager.EquipItem(unit, DestinyCrystalGems.SwordOfDestinyItemId, inv, out string reason),
                reason);

            int baseGold = inv.Gold;
            var viewsBefore = GemSocketRules.GetDestinySocketViews(unit, inv, new[] { unit });
            Assert.AreEqual(DestinyCrystalGems.SocketCount, viewsBefore.Count);

            var targetView = viewsBefore.FirstOrDefault(v => string.Equals(v.DestinyCrystalId, firstCrystal.CrystalId, StringComparison.OrdinalIgnoreCase));
            Assert.IsNotNull(targetView, "GetDestinySocketViews must include the first Destiny Crystal.");
            Assert.IsTrue(targetView.IsDestiny);
            Assert.IsTrue(targetView.Unlocked);
            Assert.IsTrue(targetView.DestinyObtained);
            Assert.IsTrue(targetView.IsEmpty);
            Assert.GreaterOrEqual(targetView.Index, DestinyCrystalGems.DestinySocketBase);

            var socketRes = GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, targetView.Index, firstCrystal.CrystalId, inv);
            Assert.AreEqual(GemSocketResultCode.Socketed, socketRes.Code);
            Assert.AreEqual(0, inv.GetCount(firstCrystal.CrystalId));
            Assert.AreEqual(1, DestinyCrystalGems.EvaluateActive(unit).ActiveCount);

            var viewsActive = GemSocketRules.GetDestinySocketViews(unit, inv, new[] { unit });
            var activeView = viewsActive.First(v => v.Index == targetView.Index);
            Assert.AreEqual(firstCrystal.CrystalId, activeView.GemItemId);

            var unsocketRes = GemSocketRules.TryUnsocket(unit, EquipmentSlot.Weapon, targetView.Index, inv);
            Assert.AreEqual(GemSocketResultCode.Removed, unsocketRes.Code);
            Assert.AreEqual(1, inv.GetCount(firstCrystal.CrystalId));
            Assert.AreEqual(baseGold, inv.Gold, "Unsocketing a Destiny Crystal must be free.");
            Assert.AreEqual(0, DestinyCrystalGems.EvaluateActive(unit).ActiveCount);
        }

        [Test]
        public void GemMethodology_Fusion2To1_FollowsExactRates_AndFailurePreservesOneGem()
        {
            int[] expectedRates = { 75, 60, 45, 20, 10 };
            for (int tier = 1; tier <= 5; tier++)
            {
                Assert.AreEqual(
                    expectedRates[tier - 1],
                    GemSocketManager.GetFusionSuccessChancePercent(tier),
                    $"Unexpected fusion success chance percent for T{tier}->T{tier + 1}.");
            }

            // 1. SOB fusion: failure preserves 1 gem and consumes fee.
            int t1SobCost = GemSocketManager.GetFusionSovereignCost(1);
            Assert.Greater(t1SobCost, 0);
            var inv = new InventorySystem { Gold = t1SobCost * 3 };
            inv.AddItem("gem_rubi_t1", 2);

            var failSob = GemSocketManager.TryFuseTwoGems(
                "gem_rubi_t1",
                inv,
                out string upgradedFailSob,
                out string failSobMsg,
                rng: new Random(1),
                forcedRoll: 0.99);
            Assert.AreEqual(GemFusionOutcome.Failed, failSob, failSobMsg);
            Assert.IsNull(upgradedFailSob);
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t1"), "Failed SOB fusion must preserve 1 gem.");
            Assert.AreEqual(0, inv.GetCount("gem_rubi_t2"));
            Assert.AreEqual(t1SobCost * 2, inv.Gold);

            // 2. SOB fusion: success consumes 2 gems + fee and grants 1x T2.
            inv.AddItem("gem_rubi_t1", 1);
            var okSob = GemSocketManager.TryFuseTwoGems(
                "gem_rubi_t1",
                inv,
                out string upgradedOkSob,
                out string okSobMsg,
                rng: new Random(1),
                forcedRoll: 0.01);
            Assert.AreEqual(GemFusionOutcome.Succeeded, okSob, okSobMsg);
            Assert.AreEqual("gem_rubi_t2", upgradedOkSob);
            Assert.AreEqual(0, inv.GetCount("gem_rubi_t1"));
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t2"));
            Assert.AreEqual(t1SobCost, inv.Gold);

            // 3. Dust fusion: failure preserves 1 gem and consumes dust fee.
            int t1DustCost = GemSocketManager.GetFusionDustCost(1);
            Assert.Greater(t1DustCost, 0);
            int dust = t1DustCost * 3;
            inv.AddItem("gem_safira_t1", 2);

            var failDust = GemSocketManager.TryFuseTwoGemsWithDust(
                "gem_safira_t1",
                inv,
                ref dust,
                out string upgradedFailDust,
                out string failDustMsg,
                rng: new Random(2),
                forcedRoll: 0.99);
            Assert.AreEqual(GemFusionOutcome.Failed, failDust, failDustMsg);
            Assert.IsNull(upgradedFailDust);
            Assert.AreEqual(1, inv.GetCount("gem_safira_t1"), "Failed dust fusion must preserve 1 gem.");
            Assert.AreEqual(0, inv.GetCount("gem_safira_t2"));
            Assert.AreEqual(t1DustCost * 2, dust);

            // 4. Dust fusion: success consumes 2 gems + dust fee and grants 1x T2.
            inv.AddItem("gem_safira_t1", 1);
            var okDust = GemSocketManager.TryFuseTwoGemsWithDust(
                "gem_safira_t1",
                inv,
                ref dust,
                out string upgradedOkDust,
                out string okDustMsg,
                rng: new Random(2),
                forcedRoll: 0.01);
            Assert.AreEqual(GemFusionOutcome.Succeeded, okDust, okDustMsg);
            Assert.AreEqual("gem_safira_t2", upgradedOkDust);
            Assert.AreEqual(0, inv.GetCount("gem_safira_t1"));
            Assert.AreEqual(1, inv.GetCount("gem_safira_t2"));
            Assert.AreEqual(t1DustCost, dust);

            // 5. Tier 5 exact threshold check (10% chance: 0.09 succeeds, 0.101 fails — avoids (double)0.10f > 0.10).
            int t5SobCost = GemSocketManager.GetFusionSovereignCost(5);
            inv.Gold = t5SobCost * 2;
            inv.AddItem("gem_rubi_t5", 2);
            var t5Fail = GemSocketManager.TryFuseTwoGems("gem_rubi_t5", inv, out _, out _, forcedRoll: 0.101);
            Assert.AreEqual(GemFusionOutcome.Failed, t5Fail);
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t5"));
            inv.AddItem("gem_rubi_t5", 1);
            var t5Ok = GemSocketManager.TryFuseTwoGems("gem_rubi_t5", inv, out string t6Id, out _, forcedRoll: 0.09);
            Assert.AreEqual(GemFusionOutcome.Succeeded, t5Ok);
            Assert.AreEqual("gem_rubi_t6", t6Id);
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t6"));
        }
    }
}
