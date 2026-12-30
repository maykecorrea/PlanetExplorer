using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes pure-Core EditMode (zero dependencias graficas) cobrindo:
    /// 1) Regras de layout do dock lateral de saque proximo (<see cref="GroundLootLateralLayoutRules"/>);
    /// 2) Catalogo de localizacao nos 7 idiomas (<see cref="GroundLootLocalizationCatalog"/>) usando
    ///    <see cref="EquipmentRarityTier"/> (enum oficial de raridade em <c>PlanetDiscover.Core.Items</c>);
    /// 3) Travas estaticas de integracao em <c>WorldInteractPromptView.cs</c>,
    ///    <c>WorldInteractPromptModal.uss</c>, <c>WorldGroundDroppedItemsController.cs</c>
    ///    e nos 10 controladores mistos de cena/bioma.
    /// </summary>
    public sealed class GroundLootLateralDockTests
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

        private static readonly string[] MixedSceneAndBiomeControllers =
        {
            "Scripts/Presentation/KharDunSceneRuntimeController.cs",
            "Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.CombatOverlay.cs",
            "Scripts/Presentation/CoracaoAnu/CoracaoAnuRuntimeController.cs",
            "Scripts/Presentation/EclipsePerpetuo/EclipsePerpetuoRuntimeController.cs",
            "Scripts/Presentation/FendaDestrocos/FendaDestrocosRuntimeController.cs",
            "Scripts/Presentation/FerrumIX/FerrumIXRuntimeController.cs",
            "Scripts/Presentation/MarDeNevoa/MarDeNevoaRuntimeController.cs",
            "Scripts/Presentation/MiragemDeVidro/MiragemRuntimeController.cs",
            "Scripts/Presentation/NoZero/NoZeroRuntimeController.cs",
            "Scripts/Presentation/SelvaVyr/SelvaVyrRuntimeController.cs"
        };

        private static readonly string[] BiomesBControllers =
        {
            "Scripts/Presentation/MarDeNevoa/MarDeNevoaRuntimeController.cs",
            "Scripts/Presentation/MiragemDeVidro/MiragemRuntimeController.cs",
            "Scripts/Presentation/NoZero/NoZeroRuntimeController.cs",
            "Scripts/Presentation/SelvaVyr/SelvaVyrRuntimeController.cs"
        };

        private static readonly string[] NeutralObsidianPromptSelectors =
        {
            ".pd-wip-bg",
            ".pd-wip-card--lateral",
            ".pd-wip-card--lateral:hover",
            ".pd-wip-card--lateral .pd-wip-bg",
            ".pd-wip-loot-count-badge",
            ".pd-wip-loot-row",
            ".pd-wip-loot-row:hover",
            ".pd-wip-loot-row:active"
        };

        private static string ResolveAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed))
                    continue;

                var dir = new DirectoryInfo(seed);
                for (int depth = 0; depth < 8 && dir != null; depth++, dir = dir.Parent)
                {
                    string candidate = Path.Combine(dir.FullName, "Game", "Assets");
                    if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;

                    string direct = Path.Combine(dir.FullName, "Assets");
                    if (Directory.Exists(direct) && Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;
                }
            }

            string fallback = Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
            Assert.IsTrue(Directory.Exists(fallback), $"Pasta Game/Assets nao encontrada a partir de '{Directory.GetCurrentDirectory()}'.");
            return fallback;
        }

        private static string ReadAssetText(string relativeToAssets)
        {
            string normalized = relativeToAssets.Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.Combine(ResolveAssetsRoot(), normalized);
            Assert.IsTrue(File.Exists(fullPath), $"Arquivo esperado nao encontrado: {relativeToAssets} ({fullPath}).");
            return File.ReadAllText(fullPath);
        }

        private static string StripComments(string source, bool stripLineComments)
        {
            string pattern = stripLineComments
                ? @"//[^\r\n]*|/\*[\s\S]*?\*/"
                : @"/\*[\s\S]*?\*/";
            return Regex.Replace(source, pattern, string.Empty);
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

        private static void AssertNoForbiddenGlyphsOrPresentationForms(string text, string label)
        {
            Assert.IsNotNull(text, $"{label} nao pode ser nulo.");
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];

                Assert.IsFalse(
                    IsForbiddenIconCodePoint(cp),
                    $"{label} contem glifo/emoji Unicode proibido U+{cp:X4}: '{text}'.");

                Assert.IsFalse(
                    cp >= 0xFB50 && cp <= 0xFEFF,
                    $"{label} contem Arabic Presentation Form U+{cp:X4}: '{text}'.");
            }
        }

        private static void AssertIsFiniteNonNegative(float value, string label)
        {
            Assert.IsFalse(float.IsNaN(value), $"{label} nao pode ser NaN.");
            Assert.IsFalse(float.IsInfinity(value), $"{label} nao pode ser Infinity.");
            Assert.GreaterOrEqual(value, 0f, $"{label} nao pode ser negativo.");
        }

        [Test]
        public void ShouldShowLateralLootDock_RespectsAllVisibilityGates()
        {
            Assert.IsFalse(GroundLootLateralLayoutRules.ShouldShowLateralLootDock(false, false, false, 0f));
            Assert.IsFalse(GroundLootLateralLayoutRules.ShouldShowLateralLootDock(true, true, false, 0f));
            Assert.IsFalse(GroundLootLateralLayoutRules.ShouldShowLateralLootDock(true, false, true, 0f));
            Assert.IsFalse(GroundLootLateralLayoutRules.ShouldShowLateralLootDock(true, false, false, 0.51f));
            Assert.IsFalse(GroundLootLateralLayoutRules.ShouldShowLateralLootDock(true, false, false, 320f));
            Assert.IsFalse(GroundLootLateralLayoutRules.ShouldShowLateralLootDock(true, false, false, float.NaN));
            Assert.IsFalse(GroundLootLateralLayoutRules.ShouldShowLateralLootDock(true, false, false, float.PositiveInfinity));

            Assert.IsTrue(GroundLootLateralLayoutRules.ShouldShowLateralLootDock(true, false, false, 0f));
            Assert.IsTrue(GroundLootLateralLayoutRules.ShouldShowLateralLootDock(true, false, false, 0.5f));
        }

        [Test]
        public void ComputeEstimatedPanelHeight_ScalesAndClampsSafely()
        {
            float singleH = GroundLootLateralLayoutRules.ComputeEstimatedPanelHeight(1, out int singleSec, out int singleOverflow);
            Assert.AreEqual(0, singleSec);
            Assert.AreEqual(0, singleOverflow);
            Assert.LessOrEqual(singleH, 96f);
            Assert.AreEqual(GroundLootLateralLayoutRules.SingleCardHeight, singleH, 0.01f);

            float zeroH = GroundLootLateralLayoutRules.ComputeEstimatedPanelHeight(0, out int zeroSec, out int zeroOverflow);
            Assert.AreEqual(0, zeroSec);
            Assert.AreEqual(0, zeroOverflow);
            Assert.AreEqual(singleH, zeroH, 0.01f);

            float negH = GroundLootLateralLayoutRules.ComputeEstimatedPanelHeight(-5, out int negSec, out int negOverflow);
            Assert.AreEqual(0, negSec);
            Assert.AreEqual(0, negOverflow);
            Assert.AreEqual(singleH, negH, 0.01f);

            float twoH = GroundLootLateralLayoutRules.ComputeEstimatedPanelHeight(2, out int twoSec, out int twoOverflow);
            Assert.AreEqual(1, twoSec);
            Assert.AreEqual(0, twoOverflow);
            Assert.Greater(twoH, singleH);

            float fourH = GroundLootLateralLayoutRules.ComputeEstimatedPanelHeight(4, out int fourSec, out int fourOverflow);
            Assert.AreEqual(3, fourSec);
            Assert.AreEqual(0, fourOverflow);
            Assert.Greater(fourH, twoH);

            float sevenH = GroundLootLateralLayoutRules.ComputeEstimatedPanelHeight(7, out int sevenSec, out int sevenOverflow);
            Assert.AreEqual(3, sevenSec);
            Assert.AreEqual(3, sevenOverflow);
            Assert.Greater(sevenH, fourH);
            Assert.AreEqual(
                fourH + GroundLootLateralLayoutRules.RowGap + GroundLootLateralLayoutRules.OverflowRowHeight,
                sevenH,
                0.01f);
        }

        [Test]
        public void ComputeDockRect_MatchesRightRailAnchorsAt1080p()
        {
            var collapsedQuest = GroundLootLateralLayoutRules.ComputeDockRect(
                1920f, 1080f, 440f, true, false, false, 0f, 84f);
            Assert.AreEqual(448f, collapsedQuest.Top, 0.01f);
            Assert.AreEqual(1904f, collapsedQuest.Right, 0.01f);
            Assert.AreEqual(336f, collapsedQuest.Width, 0.01f);
            Assert.AreEqual(84f, collapsedQuest.Height, 0.01f);
            Assert.LessOrEqual(collapsedQuest.Bottom, 1006f);

            var expandedQuest = GroundLootLateralLayoutRules.ComputeDockRect(
                1920f, 1080f, 604f, true, false, false, 0f, 600f);
            Assert.AreEqual(612f, expandedQuest.Top, 0.01f);
            Assert.AreEqual(1904f, expandedQuest.Right, 0.01f);
            Assert.AreEqual(336f, expandedQuest.Width, 0.01f);
            Assert.LessOrEqual(expandedQuest.Bottom, 1006f);

            var hiddenQuest = GroundLootLateralLayoutRules.ComputeDockRect(
                1920f, 1080f, 604f, false, false, false, 0f, 146f);
            Assert.AreEqual(388f, hiddenQuest.Top, 0.01f);
            Assert.AreEqual(1904f, hiddenQuest.Right, 0.01f);
            Assert.AreEqual(336f, hiddenQuest.Width, 0.01f);
            Assert.LessOrEqual(hiddenQuest.Bottom, 1006f);
        }

        [Test]
        public void ComputeDockRect_RespectsBgmExpandedFallbackDockAndStacking()
        {
            var bgmExpanded = GroundLootLateralLayoutRules.ComputeDockRect(
                1920f, 1080f, 440f, true, false, true, 0f, 900f);
            Assert.AreEqual(448f, bgmExpanded.Top, 0.01f);
            Assert.LessOrEqual(bgmExpanded.Bottom, 928f);

            var fallbackDock = GroundLootLateralLayoutRules.ComputeDockRect(
                1920f, 1080f, 440f, true, true, false, 0f, 146f);
            Assert.LessOrEqual(fallbackDock.Right, 1806f);
            Assert.AreEqual(336f, fallbackDock.Width, 0.01f);

            var firstStack = GroundLootLateralLayoutRules.ComputeDockRect(
                1920f, 1080f, 440f, true, false, false, 0f, 200f);
            var secondStack = GroundLootLateralLayoutRules.ComputeDockRect(
                1920f, 1080f, 440f, true, false, false, firstStack.Height + GroundLootLateralLayoutRules.Gap, 200f);
            Assert.IsFalse(firstStack.Overlaps(secondStack));
            Assert.AreEqual(firstStack.Bottom + GroundLootLateralLayoutRules.Gap, secondStack.Top, 0.01f);
            Assert.LessOrEqual(secondStack.Bottom, 1006f);

            var extremeStackCollapsed = GroundLootLateralLayoutRules.ComputeDockRect(
                1920f, 1080f, 440f, true, false, false, 2000f, 180f);
            Assert.LessOrEqual(extremeStackCollapsed.Bottom, 1006f);
            Assert.GreaterOrEqual(extremeStackCollapsed.Height, 0f);

            var extremeStackExpanded = GroundLootLateralLayoutRules.ComputeDockRect(
                1920f, 1080f, 440f, true, false, true, 2000f, 180f);
            Assert.LessOrEqual(extremeStackExpanded.Bottom, 928f);
            Assert.GreaterOrEqual(extremeStackExpanded.Height, 0f);
        }

        [Test]
        public void ComputeDockRect_HandlesNonFiniteAndTinyViewportsSafely()
        {
            var nonFinite = GroundLootLateralLayoutRules.ComputeDockRect(
                float.NaN,
                float.PositiveInfinity,
                float.NegativeInfinity,
                true,
                false,
                false,
                float.NaN,
                float.PositiveInfinity);
            AssertIsFiniteNonNegative(nonFinite.Left, "nonFinite.Left");
            AssertIsFiniteNonNegative(nonFinite.Top, "nonFinite.Top");
            AssertIsFiniteNonNegative(nonFinite.Width, "nonFinite.Width");
            AssertIsFiniteNonNegative(nonFinite.Height, "nonFinite.Height");
            Assert.AreEqual(336f, nonFinite.Width, 0.01f);
            Assert.LessOrEqual(nonFinite.Bottom, 1006f);

            var tiny = GroundLootLateralLayoutRules.ComputeDockRect(
                240f, 300f, 440f, true, false, false, 0f, 146f);
            AssertIsFiniteNonNegative(tiny.Left, "tiny.Left");
            AssertIsFiniteNonNegative(tiny.Top, "tiny.Top");
            AssertIsFiniteNonNegative(tiny.Width, "tiny.Width");
            AssertIsFiniteNonNegative(tiny.Height, "tiny.Height");
            Assert.LessOrEqual(tiny.Right, 240f);
            Assert.LessOrEqual(tiny.Bottom, 300f);

            var micro = GroundLootLateralLayoutRules.ComputeDockRect(
                10f, 10f, 440f, true, true, true, 50f, 84f);
            AssertIsFiniteNonNegative(micro.Left, "micro.Left");
            AssertIsFiniteNonNegative(micro.Top, "micro.Top");
            AssertIsFiniteNonNegative(micro.Width, "micro.Width");
            AssertIsFiniteNonNegative(micro.Height, "micro.Height");
            Assert.AreEqual(0f, micro.Width, 0.01f);
            Assert.AreEqual(0f, micro.Height, 0.01f);
        }

        [Test]
        public void LocalizationCatalog_AllSevenLanguages_AreNonEmptyCleanAndDistinct()
        {
            Assert.AreEqual(7, GroundLootLocalizationCatalog.AllLanguages.Count);
            var uniqueLangs = new HashSet<GameLanguage>(GroundLootLocalizationCatalog.AllLanguages);
            Assert.AreEqual(7, uniqueLangs.Count);

            var rarities = (EquipmentRarityTier[])Enum.GetValues(typeof(EquipmentRarityTier));
            Assert.GreaterOrEqual(rarities.Length, 7);

            foreach (GameLanguage lang in AllSevenLanguages)
            {
                string header = GroundLootLocalizationCatalog.SectionHeader(lang);
                string verb = GroundLootLocalizationCatalog.PickUpVerb(lang);
                string actionSingle = GroundLootLocalizationCatalog.FormatPickupAction("Espada", 1, lang);
                string actionStack = GroundLootLocalizationCatalog.FormatPickupAction("Espada", 3, lang);
                string actionBlank = GroundLootLocalizationCatalog.FormatPickupAction("   ", 2, lang);
                string protectedTxt = GroundLootLocalizationCatalog.FormatProtected(12, "Reliquia", lang);
                string protectedClamp = GroundLootLocalizationCatalog.FormatProtected(-5, "Reliquia", lang);
                string privateTxt = GroundLootLocalizationCatalog.FormatPrivate("Reliquia", lang);
                string countOne = GroundLootLocalizationCatalog.FormatNearbyCount(1, lang);
                string countMany = GroundLootLocalizationCatalog.FormatNearbyCount(5, lang);
                string vacuum = GroundLootLocalizationCatalog.FormatVacuumBonus(3, lang);
                string overflow = GroundLootLocalizationCatalog.FormatOverflowMore(4, lang);
                string hint = GroundLootLocalizationCatalog.FormatKeyOrClickHint("F", lang);
                string hintDefault = GroundLootLocalizationCatalog.FormatKeyOrClickHint("", lang);
                string historical = GroundLootLocalizationCatalog.RarityLabel(EquipmentRarityTier.Normal, lang, isHistorical: true);

                string[] samples =
                {
                    header, verb, actionSingle, actionStack, actionBlank,
                    protectedTxt, protectedClamp, privateTxt,
                    countOne, countMany, vacuum, overflow, hint, hintDefault, historical
                };

                foreach (string s in samples)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(s), $"Texto vazio para idioma {lang}.");
                    AssertNoForbiddenGlyphsOrPresentationForms(s, $"GroundLootLocalizationCatalog[{lang}]");
                }

                StringAssert.Contains("3", actionStack, $"Quantidade deve aparecer em FormatPickupAction({lang}).");
                StringAssert.Contains("12", protectedTxt, $"Segundos devem aparecer em FormatProtected({lang}).");
                StringAssert.Contains("0", protectedClamp, $"Segundos negativos devem ser limitados a 0 em FormatProtected({lang}).");
                StringAssert.Contains("5", countMany, $"Contagem deve aparecer em FormatNearbyCount({lang}).");
                StringAssert.Contains("3", vacuum, $"Bonus deve aparecer em FormatVacuumBonus({lang}).");
                StringAssert.Contains("4", overflow, $"Excedente deve aparecer em FormatOverflowMore({lang}).");
                StringAssert.Contains("[F]", hint, $"Tecla [F] deve aparecer em FormatKeyOrClickHint({lang}).");
                StringAssert.Contains("[F]", hintDefault, $"Fallback [F] deve aparecer em FormatKeyOrClickHint({lang}).");

                foreach (EquipmentRarityTier rarity in rarities)
                {
                    string rarityLabel = GroundLootLocalizationCatalog.RarityLabel(rarity, lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(rarityLabel), $"RarityLabel vazio para {rarity}/{lang}.");
                    AssertNoForbiddenGlyphsOrPresentationForms(rarityLabel, $"RarityLabel({rarity}, {lang})");
                }
            }

            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.SectionHeader(GameLanguage.EN),
                GroundLootLocalizationCatalog.SectionHeader(GameLanguage.BR));
            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.PickUpVerb(GameLanguage.EN),
                GroundLootLocalizationCatalog.PickUpVerb(GameLanguage.BR));
            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.FormatPickupAction("Blade", 2, GameLanguage.EN),
                GroundLootLocalizationCatalog.FormatPickupAction("Blade", 2, GameLanguage.BR));
            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.FormatProtected(10, "Relic", GameLanguage.EN),
                GroundLootLocalizationCatalog.FormatProtected(10, "Relic", GameLanguage.BR));
            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.FormatPrivate("Relic", GameLanguage.EN),
                GroundLootLocalizationCatalog.FormatPrivate("Relic", GameLanguage.BR));
            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.FormatNearbyCount(4, GameLanguage.EN),
                GroundLootLocalizationCatalog.FormatNearbyCount(4, GameLanguage.BR));
            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.FormatVacuumBonus(2, GameLanguage.EN),
                GroundLootLocalizationCatalog.FormatVacuumBonus(2, GameLanguage.BR));
            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.FormatOverflowMore(3, GameLanguage.EN),
                GroundLootLocalizationCatalog.FormatOverflowMore(3, GameLanguage.BR));
            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.FormatKeyOrClickHint("F", GameLanguage.EN),
                GroundLootLocalizationCatalog.FormatKeyOrClickHint("F", GameLanguage.BR));
            Assert.AreNotEqual(
                GroundLootLocalizationCatalog.RarityLabel(EquipmentRarityTier.Normal, GameLanguage.EN, isHistorical: true),
                GroundLootLocalizationCatalog.RarityLabel(EquipmentRarityTier.Normal, GameLanguage.BR, isHistorical: true));

            foreach (EquipmentRarityTier rarity in rarities)
            {
                if (rarity == EquipmentRarityTier.Normal)
                    continue;

                Assert.AreNotEqual(
                    GroundLootLocalizationCatalog.RarityLabel(rarity, GameLanguage.EN),
                    GroundLootLocalizationCatalog.RarityLabel(rarity, GameLanguage.BR),
                    $"RarityLabel({rarity}) deve diferir entre EN e BR.");
            }
        }

        [Test]
        public void LocalizationCatalog_PreservesSobName_AndFlagsUnicodeFallbackOnlyForChAndAr()
        {
            foreach (GameLanguage lang in AllSevenLanguages)
            {
                Assert.AreEqual("820 SOB", GroundLootLocalizationCatalog.TranslateItemNameReadOnly("820 SOB", lang));
                Assert.AreEqual(string.Empty, GroundLootLocalizationCatalog.TranslateItemNameReadOnly("   ", lang));

                bool expectedFallback = lang == GameLanguage.CH || lang == GameLanguage.AR;
                Assert.AreEqual(
                    expectedFallback,
                    GroundLootLocalizationCatalog.RequiresUnicodeFallbackFont(lang),
                    $"RequiresUnicodeFallbackFont({lang}) deve ser {expectedFallback}.");
            }
        }

        [Test]
        public void WorldInteractPromptView_ExposesLateralDockApiAndStacking()
        {
            string src = ReadAssetText("Scripts/Presentation/UI/WorldInteractPromptView.cs");
            StringAssert.Contains("WorldPromptDockMode.RightRailBelowQuest", src);
            StringAssert.Contains("SetDockMode(", src);
            StringAssert.Contains("SetLateralLootContext(", src);
            StringAssert.Contains("ActiveLateralInstances", src);
            StringAssert.Contains("GroundLootLateralLayoutRules", src);
        }

        [Test]
        public void WorldInteractPromptModalUss_DefinesLateralClasses_BalancedBraces_NoUnsupportedProps()
        {
            string raw = ReadAssetText("Resources/UI/WorldInteractPromptModal.uss");
            string codeOnly = StripComments(raw, stripLineComments: false);

            StringAssert.Contains(".pd-wip-card--lateral", codeOnly);
            StringAssert.Contains(".pd-wip-loot-header", codeOnly);
            StringAssert.Contains(".pd-wip-loot-row", codeOnly);

            int depth = 0;
            for (int i = 0; i < codeOnly.Length; i++)
            {
                char ch = codeOnly[i];
                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, "WorldInteractPromptModal.uss possui '}' sem '{' correspondente.");
                }
            }
            Assert.AreEqual(0, depth, "WorldInteractPromptModal.uss possui chaves '{' e '}' desbalanceadas.");

            Assert.IsFalse(
                Regex.IsMatch(codeOnly, @"(?:^|[\s;{])gap\s*:", RegexOptions.IgnoreCase),
                "WorldInteractPromptModal.uss nao deve usar propriedade nao suportada 'gap:'.");
            Assert.IsFalse(
                Regex.IsMatch(codeOnly, @"(?:^|[\s;{])box-shadow\s*:", RegexOptions.IgnoreCase),
                "WorldInteractPromptModal.uss nao deve usar propriedade nao suportada 'box-shadow:'.");
            Assert.IsFalse(
                Regex.IsMatch(codeOnly, @"(?:^|[\s;{])backdrop-filter\s*:", RegexOptions.IgnoreCase),
                "WorldInteractPromptModal.uss nao deve usar propriedade nao suportada 'backdrop-filter:'.");

            AssertNoForbiddenGlyphsOrPresentationForms(raw, "WorldInteractPromptModal.uss");
        }

        [Test]
        public void WorldGroundDroppedItemsController_RoutesToLateralDock_WithZeroSfxRegression()
        {
            string src = ReadAssetText("Scripts/Presentation/WorldGroundDroppedItemsController.cs");
            StringAssert.Contains("_interactPrompt", src);
            StringAssert.Contains("WorldPromptDockMode.RightRailBelowQuest", src);
            StringAssert.Contains("SetLateralLootContext(", src);

            StringAssert.DoesNotContain("RaiseLootDrop", src);
            StringAssert.DoesNotContain("RaisePickup", src);
            StringAssert.DoesNotContain("UiSovereignsCoin", src);
            StringAssert.DoesNotContain("PlaySfxGlobal", src);
            StringAssert.DoesNotContain("PlaySfx(", src);
        }

        [Test]
        public void AllTenMixedSceneAndBiomeControllers_UseLateralDockForLoot_AndWorldProjectedOtherwise()
        {
            Assert.AreEqual(10, MixedSceneAndBiomeControllers.Length);

            foreach (string relPath in MixedSceneAndBiomeControllers)
            {
                string src = ReadAssetText(relPath);
                string codeOnly = StripComments(src, stripLineComments: true);

                StringAssert.Contains(
                    "ConfigureLateralLootPrompt(",
                    codeOnly,
                    $"{relPath} deve chamar ConfigureLateralLootPrompt para loot.");

                StringAssert.Contains(
                    "WorldPromptDockMode.WorldProjected",
                    codeOnly,
                    $"{relPath} deve restaurar WorldPromptDockMode.WorldProjected para interagiveis nao-loot.");
            }
        }

        private static int AdvancePastLiteral(string source, int index)
        {
            char ch = source[index];
            if (ch == '@' && index + 1 < source.Length && source[index + 1] == '"')
            {
                int i = index + 2;
                while (i < source.Length)
                {
                    if (source[i] == '"')
                    {
                        if (i + 1 < source.Length && source[i + 1] == '"') { i += 2; continue; }
                        return i + 1;
                    }
                    i++;
                }
                return source.Length;
            }
            if (ch == '"' || ch == '\'')
            {
                int i = index + 1;
                while (i < source.Length)
                {
                    if (source[i] == '\\') { i += 2; continue; }
                    if (source[i] == ch) return i + 1;
                    i++;
                }
                return source.Length;
            }
            return index + 1;
        }

        private static string ExtractBraceBody(string codeOnly, int openBraceIndex, string label)
        {
            Assert.GreaterOrEqual(openBraceIndex, 0, $"Chave de abertura nao encontrada para {label}.");
            Assert.Less(openBraceIndex, codeOnly.Length, $"Indice de chave invalido para {label}.");
            Assert.AreEqual('{', codeOnly[openBraceIndex], $"Esperada '{{' para {label}.");

            int depth = 1;
            int i = openBraceIndex + 1;
            while (i < codeOnly.Length && depth > 0)
            {
                char ch = codeOnly[i];
                if (ch == '"' || ch == '\'' || (ch == '@' && i + 1 < codeOnly.Length && codeOnly[i + 1] == '"'))
                {
                    i = AdvancePastLiteral(codeOnly, i);
                    continue;
                }
                if (ch == '{') depth++;
                else if (ch == '}') depth--;
                i++;
            }

            Assert.AreEqual(0, depth, $"Chaves desbalanceadas ao extrair {label}.");
            return codeOnly.Substring(openBraceIndex + 1, i - openBraceIndex - 2);
        }

        private static string ExtractMethodBody(string codeOnly, string signaturePattern, string label)
        {
            Match m = Regex.Match(codeOnly, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Metodo nao encontrado: {label}.");
            int openBrace = m.Index + m.Length - 1;
            return ExtractBraceBody(codeOnly, openBrace, label);
        }

        private static List<string> ExtractCallArguments(string codeOnly, string methodName)
        {
            var calls = new List<string>();
            MatchCollection matches = Regex.Matches(codeOnly, @"\b" + Regex.Escape(methodName) + @"\s*\(");
            foreach (Match m in matches)
            {
                string prefix = codeOnly.Substring(Math.Max(0, m.Index - 12), Math.Min(12, m.Index));
                if (Regex.IsMatch(prefix, @"\bvoid\s+$"))
                    continue;

                int openParen = m.Index + m.Length - 1;
                int depth = 1;
                int i = openParen + 1;
                while (i < codeOnly.Length && depth > 0)
                {
                    char ch = codeOnly[i];
                    if (ch == '"' || ch == '\'' || (ch == '@' && i + 1 < codeOnly.Length && codeOnly[i + 1] == '"'))
                    {
                        i = AdvancePastLiteral(codeOnly, i);
                        continue;
                    }
                    if (ch == '(') depth++;
                    else if (ch == ')') depth--;
                    i++;
                }
                Assert.AreEqual(0, depth, $"Parenteses desbalanceados em chamada a {methodName}.");
                calls.Add(codeOnly.Substring(openParen + 1, i - openParen - 2));
            }
            return calls;
        }

        private static List<KeyValuePair<string, string>> ParseUssRuleBlocks(string codeOnly)
        {
            var rules = new List<KeyValuePair<string, string>>();
            int depth = 0;
            int selectorStart = 0;
            int bodyStart = -1;
            string currentSelectors = string.Empty;

            for (int i = 0; i < codeOnly.Length; i++)
            {
                char ch = codeOnly[i];
                if (ch == '{')
                {
                    if (depth == 0)
                    {
                        currentSelectors = codeOnly.Substring(selectorStart, i - selectorStart);
                        bodyStart = i + 1;
                    }
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, "Chave '}' sem '{' em USS.");
                    if (depth == 0 && bodyStart >= 0)
                    {
                        string body = codeOnly.Substring(bodyStart, i - bodyStart);
                        string[] parts = currentSelectors.Split(',');
                        for (int p = 0; p < parts.Length; p++)
                        {
                            string norm = Regex.Replace(parts[p].Trim(), @"\s+", " ");
                            if (norm.Length > 0)
                                rules.Add(new KeyValuePair<string, string>(norm, body));
                        }
                        selectorStart = i + 1;
                        bodyStart = -1;
                    }
                }
            }

            Assert.AreEqual(0, depth, "Chaves desbalanceadas em USS.");
            return rules;
        }

        private static bool TryParseCssColor(string rawValue, out int r, out int g, out int b)
        {
            r = 0;
            g = 0;
            b = 0;
            if (string.IsNullOrWhiteSpace(rawValue)) return false;

            string trimmed = rawValue.Trim();
            Match rgb = Regex.Match(
                trimmed,
                @"^rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)(?:\s*,\s*[\d.]+)?\s*\)$",
                RegexOptions.IgnoreCase);
            if (rgb.Success)
            {
                if (!double.TryParse(rgb.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double dr)
                    || !double.TryParse(rgb.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double dg)
                    || !double.TryParse(rgb.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double db))
                    return false;
                r = (int)Math.Round(dr);
                g = (int)Math.Round(dg);
                b = (int)Math.Round(db);
                return true;
            }

            Match hex6 = Regex.Match(trimmed, @"^#([0-9a-fA-F]{2})([0-9a-fA-F]{2})([0-9a-fA-F]{2})(?:[0-9a-fA-F]{2})?$");
            if (hex6.Success)
            {
                r = int.Parse(hex6.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                g = int.Parse(hex6.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                b = int.Parse(hex6.Groups[3].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                return true;
            }

            Match hex3 = Regex.Match(trimmed, @"^#([0-9a-fA-F])([0-9a-fA-F])([0-9a-fA-F])$");
            if (hex3.Success)
            {
                r = int.Parse(hex3.Groups[1].Value + hex3.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                g = int.Parse(hex3.Groups[2].Value + hex3.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                b = int.Parse(hex3.Groups[3].Value + hex3.Groups[3].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                return true;
            }

            return false;
        }

        [Test]
        public void WorldInteractPromptView_RegressionGuards_TrailingParens_AccentReset_AndDomainReloadReset()
        {
            string src = ReadAssetText("Scripts/Presentation/UI/WorldInteractPromptView.cs");
            string codeOnly = StripComments(src, stripLineComments: true);

            string parseBody = ExtractMethodBody(
                codeOnly,
                @"\bpublic\s+static\s+void\s+ParsePromptText\s*\([^)]*\)\s*\{",
                "WorldInteractPromptView.ParsePromptText");
            Assert.IsTrue(
                Regex.IsMatch(parseBody, @"closeParen\s*(?:==|!=)\s*s\.Length\s*-\s*1|s\.Length\s*-\s*1\s*(?:==|!=)\s*closeParen"),
                "ParsePromptText deve exigir que ')' seja o ultimo caractere (s.Length - 1) para nao truncar 'Protegido (12s): Espada'.");
            Assert.IsFalse(
                Regex.IsMatch(parseBody, @"if\s*\(\s*openParen\s*>\s*0\s*&&\s*closeParen\s*>\s*openParen\s*\)\s*\{\s*title\s*="),
                "ParsePromptText nao deve remover parenteses intermediarios sem validar o final da string.");

            string setDockBody = ExtractMethodBody(
                codeOnly,
                @"\bpublic\s+void\s+SetDockMode\s*\(\s*WorldPromptDockMode\s+\w+\s*\)\s*\{",
                "WorldInteractPromptView.SetDockMode");
            int worldProjIdx = setDockBody.IndexOf("WorldPromptDockMode.WorldProjected", StringComparison.Ordinal);
            Match accentResetMatch = Regex.Match(setDockBody, @"_accentOverride\s*=\s*null\s*;");
            int applyAccentIdx = setDockBody.IndexOf("ApplyAccentStyles(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(worldProjIdx, 0, "SetDockMode deve tratar WorldPromptDockMode.WorldProjected.");
            Assert.IsTrue(accentResetMatch.Success, "SetDockMode deve resetar _accentOverride = null ao voltar para WorldProjected.");
            Assert.Greater(accentResetMatch.Index, worldProjIdx, "Reset de _accentOverride deve ocorrer dentro do ramo WorldProjected.");
            Match elseMatch = Regex.Match(setDockBody.Substring(worldProjIdx), @"\belse\b");
            if (elseMatch.Success)
                Assert.Less(accentResetMatch.Index, worldProjIdx + elseMatch.Index, "Reset de _accentOverride deve ocorrer antes do ramo else.");
            Assert.Greater(applyAccentIdx, accentResetMatch.Index, "ApplyAccentStyles() deve ser chamado apos resetar _accentOverride.");

            string resetBody = ExtractMethodBody(
                codeOnly,
                @"\[RuntimeInitializeOnLoadMethod\s*\([^)]*SubsystemRegistration[^)]*\)\]\s*(?:(?:public|private|internal|protected)\s+)?static\s+void\s+\w+\s*\(\s*\)\s*\{",
                "WorldInteractPromptView.[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]");
            Assert.IsTrue(
                Regex.IsMatch(resetBody, @"ActiveLateralInstances\.Clear\s*\(\s*\)\s*;"),
                "Metodo [RuntimeInitializeOnLoadMethod(SubsystemRegistration)] deve limpar ActiveLateralInstances.");
        }

        [Test]
        public void WorldInteractPromptModalUss_NeutralObsidianSurfaces_HaveNoBlueCast()
        {
            string raw = ReadAssetText("Resources/UI/WorldInteractPromptModal.uss");
            string codeOnly = StripComments(raw, stripLineComments: false);
            List<KeyValuePair<string, string>> rules = ParseUssRuleBlocks(codeOnly);

            foreach (string selector in NeutralObsidianPromptSelectors)
            {
                int foundColorCount = 0;
                for (int i = 0; i < rules.Count; i++)
                {
                    if (!string.Equals(rules[i].Key, selector, StringComparison.Ordinal))
                        continue;

                    MatchCollection bgMatches = Regex.Matches(
                        rules[i].Value,
                        @"(?:^|[;\s])background-color\s*:\s*([^;]+)",
                        RegexOptions.IgnoreCase);
                    foreach (Match bm in bgMatches)
                    {
                        string colorExpr = bm.Groups[1].Value.Trim();
                        Assert.IsTrue(
                            TryParseCssColor(colorExpr, out int r, out int g, out int b),
                            $"Nao foi possivel interpretar background-color '{colorExpr}' em '{selector}'.");
                        Assert.LessOrEqual(
                            b - r,
                            3,
                            $"Superficie '{selector}' com dominante azulada: background-color '{colorExpr}' (R={r}, G={g}, B={b}, B-R={b - r} > 3).");
                        foundColorCount++;
                    }
                }

                Assert.Greater(foundColorCount, 0, $"Seletor '{selector}' deve definir background-color obsidiana neutro em WorldInteractPromptModal.uss.");
            }
        }

        [Test]
        public void WorldLootDropManager_ClearAllDropsClearsLateralCaches_AndVacuumGatesBonusLabel()
        {
            string src = ReadAssetText("Scripts/Presentation/World/WorldLootDropManager.cs");
            string codeOnly = StripComments(src, stripLineComments: true);

            string clearDropsBody = ExtractMethodBody(
                codeOnly,
                @"\bpublic\s+void\s+ClearAllDrops\s*\(\s*\)\s*\{",
                "WorldLootDropManager.ClearAllDrops");
            Assert.IsTrue(
                Regex.IsMatch(clearDropsBody, @"\bClearLateralPromptCache\s*\(\s*\)\s*;"),
                "ClearAllDrops deve chamar ClearLateralPromptCache() para nao reter referencias de drops destruidos.");

            string onDestroyBody = ExtractMethodBody(
                codeOnly,
                @"\bvoid\s+OnDestroy\s*\(\s*\)\s*\{",
                "WorldLootDropManager.OnDestroy");
            Assert.IsTrue(
                Regex.IsMatch(onDestroyBody, @"\bClearLateralPromptCache\s*\(\s*\)\s*;"),
                "OnDestroy deve compartilhar ClearLateralPromptCache().");

            string clearCacheBody = ExtractMethodBody(
                codeOnly,
                @"\bvoid\s+ClearLateralPromptCache\s*\(\s*\)\s*\{",
                "WorldLootDropManager.ClearLateralPromptCache");
            StringAssert.Contains("_lastLateralNearbySnapshots.Clear()", clearCacheBody);
            Assert.IsTrue(Regex.IsMatch(clearCacheBody, @"_lastLateralPrompt\s*=\s*null\s*;"), "ClearLateralPromptCache deve limpar _lastLateralPrompt.");
            Assert.IsTrue(Regex.IsMatch(clearCacheBody, @"_lateralOnPickDrop\s*=\s*null\s*;"), "ClearLateralPromptCache deve limpar _lateralOnPickDrop.");
            Assert.IsTrue(Regex.IsMatch(clearCacheBody, @"_hasLateralCache\s*=\s*false\s*;"), "ClearLateralPromptCache deve resetar _hasLateralCache.");

            string configBody = ExtractMethodBody(
                codeOnly,
                @"\bpublic\s+void\s+ConfigureLateralLootPrompt\s*\([^)]*\)\s*\{",
                "WorldLootDropManager.ConfigureLateralLootPrompt");
            StringAssert.Contains("FormatVacuumBonus(", configBody);
            bool directIfGate = Regex.IsMatch(
                configBody,
                @"if\s*\([^)]*\bEnablePlayModeInteractVacuum\b[^)]*\)[\s\S]{0,160}FormatVacuumBonus\s*\(");
            bool ternaryGate = Regex.IsMatch(
                configBody,
                @"\bEnablePlayModeInteractVacuum\b[^;]{0,120}\?[^;]{0,120}FormatVacuumBonus\s*\(");
            bool localVarGate = Regex.IsMatch(
                configBody,
                @"\b(\w+)\s*=\s*EnablePlayModeInteractVacuum\b[\s\S]*?(?:if\s*\([^)]*\b\1\b[^)]*\)[\s\S]{0,160}|\b\1\b[^;]{0,120}\?[^;]{0,120})FormatVacuumBonus\s*\(");
            Assert.IsTrue(
                directIfGate || ternaryGate || localVarGate,
                "ConfigureLateralLootPrompt so deve exibir FormatVacuumBonus quando EnablePlayModeInteractVacuum estiver ativo.");
        }

        [Test]
        public void BiomesBControllers_UseCachedLootDropDelegate_WithoutInlineLambda()
        {
            Assert.AreEqual(4, BiomesBControllers.Length);

            foreach (string relPath in BiomesBControllers)
            {
                string src = ReadAssetText(relPath);
                string codeOnly = StripComments(src, stripLineComments: true);

                Assert.IsTrue(
                    Regex.IsMatch(codeOnly, @"Action<\s*WorldLootDrop3D\s*>\s+_onPickLootDrop\s*;"),
                    $"{relPath} deve declarar campo Action<WorldLootDrop3D> _onPickLootDrop em cache.");
                Assert.IsTrue(
                    Regex.IsMatch(codeOnly, @"\bCollectLootDrop\s*\(\s*WorldLootDrop3D\s+\w+\s*\)"),
                    $"{relPath} deve declarar metodo CollectLootDrop(WorldLootDrop3D ...).");
                Assert.IsTrue(
                    Regex.IsMatch(codeOnly, @"_onPickLootDrop\s*(?:\?\?)?=\s*CollectLootDrop\s*;"),
                    $"{relPath} deve vincular _onPickLootDrop ao metodo CollectLootDrop.");

                List<string> calls = ExtractCallArguments(codeOnly, "ConfigureLateralLootPrompt");
                Assert.GreaterOrEqual(calls.Count, 1, $"{relPath} deve chamar ConfigureLateralLootPrompt.");
                foreach (string args in calls)
                {
                    StringAssert.Contains(
                        "_onPickLootDrop",
                        args,
                        $"{relPath} deve passar _onPickLootDrop em cache para ConfigureLateralLootPrompt.");
                    Assert.IsFalse(
                        args.Contains("=>"),
                        $"{relPath} nao deve alocar lambda inline ('=>') dentro de ConfigureLateralLootPrompt.");
                }
            }
        }
    }
}
