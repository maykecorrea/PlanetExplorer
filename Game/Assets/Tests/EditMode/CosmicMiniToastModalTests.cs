using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o Mini-Modal Cósmico AAA de Notificações Transitórias (substituto do antigo texto slim sobreposto):
    /// - Parsing estruturado (Kicker, Título, Subtítulo, Chips de atributos/valores);
    /// - Tematização automática e ícones PNG transparentes reais (zero emoji / zero quadrado □);
    /// - Curva de animação suave (entrada, exibição com barra de tempo e saída);
    /// - Remoção definitiva do antigo OrnateUiFrames.ApplySlimRowFrame em CombatFloatingFeedbackController.
    /// </summary>
    public sealed class CosmicMiniToastModalTests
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

        [Test]
        public void Parse_FoodConsumptionMessage_ExtractsCleanTitleAndHungerThirstChips()
        {
            var parsed = CosmicNotificationToastModel.Parse(
                "Kael comeu Bife Tostado de Nabo Estelar (+22 Fome, +10 Sede)!",
                styleHint: 5,
                isEnglish: false);

            Assert.AreEqual(CosmicToastKind.Sustenance, parsed.Kind);
            Assert.AreEqual("SUSTENTO", parsed.Kicker);
            Assert.AreEqual("Kael comeu Bife Tostado de Nabo Estelar", parsed.Title);
            Assert.IsEmpty(parsed.Subtitle);
            Assert.AreEqual(2, parsed.Chips.Length);
            Assert.AreEqual("+22 Fome", parsed.Chips[0]);
            Assert.AreEqual("+10 Sede", parsed.Chips[1]);
            Assert.AreEqual(CosmicNotificationToastModel.IconSustenance, parsed.IconResourcePath);
        }

        [Test]
        public void Parse_WarningAndErrorMessages_ResolveWarningThemeAndSplitLongSentences()
        {
            var shortWarn = CosmicNotificationToastModel.Parse("Mochila cheia!", styleHint: 0, isEnglish: false);
            Assert.AreEqual(CosmicToastKind.Warning, shortWarn.Kind);
            Assert.AreEqual("AVISO", shortWarn.Kicker);
            Assert.AreEqual("Mochila cheia!", shortWarn.Title);
            Assert.AreEqual(CosmicNotificationToastModel.IconWarning, shortWarn.IconResourcePath);

            var longWarn = CosmicNotificationToastModel.Parse(
                "Nenhuma Gema na bolsa! Encontre gemas em Baús do Tesouro ou batalhas.",
                styleHint: 0,
                isEnglish: false);
            Assert.AreEqual(CosmicToastKind.Warning, longWarn.Kind);
            Assert.AreEqual("Nenhuma Gema na bolsa!", longWarn.Title);
            Assert.AreEqual("Encontre gemas em Baús do Tesouro ou batalhas.", longWarn.Subtitle);
        }

        [Test]
        public void Parse_UppercasePrefixForgeAndSkillRank_ProducesCleanStructuredFields()
        {
            var planet = CosmicNotificationToastModel.Parse(
                "✦ PLANETA EXPLORADO: Terra Nova — Missão: Ecos da Origem",
                styleHint: 2,
                isEnglish: false);
            Assert.AreEqual(CosmicToastKind.Cosmic, planet.Kind);
            Assert.AreEqual("PLANETA EXPLORADO", planet.Kicker);
            Assert.AreEqual("Terra Nova", planet.Title);
            Assert.AreEqual("Missão: Ecos da Origem", planet.Subtitle);

            var skillRank = CosmicNotificationToastModel.Parse(
                "✦ Golpe Solar — Nv. 3/5!",
                styleHint: 5,
                isEnglish: false);
            Assert.AreEqual("Golpe Solar", skillRank.Title);
            Assert.AreEqual(1, skillRank.Chips.Length);
            Assert.AreEqual("Nv. 3/5", skillRank.Chips[0]);
            Assert.AreEqual(CosmicNotificationToastModel.IconXp, skillRank.IconResourcePath);

            var forge = CosmicNotificationToastModel.Parse(
                "ARMA EVOLUIU PARA TIER 2!",
                styleHint: 5,
                isEnglish: false);
            Assert.AreEqual(CosmicToastKind.Forge, forge.Kind);
            Assert.AreEqual("FORJA & EVOLUÇÃO", forge.Kicker);
            Assert.AreEqual(CosmicNotificationToastModel.IconForge, forge.IconResourcePath);
        }

        [Test]
        public void EvaluateAnimation_HasSmoothEnterHoldExitAndDrainingProgress()
        {
            const float dur = 2.8f;

            var fStart = CosmicNotificationToastModel.EvaluateAnimation(0f, dur);
            Assert.AreEqual(0f, fStart.Opacity, 0.001f);
            Assert.Less(fStart.TranslateY, -10f);
            Assert.Less(fStart.Scale, 0.96f);
            Assert.AreEqual(1f, fStart.Progress01, 0.001f);

            var fMid = CosmicNotificationToastModel.EvaluateAnimation(1.4f, dur);
            Assert.AreEqual(1f, fMid.Opacity, 0.001f);
            Assert.AreEqual(0f, fMid.TranslateY, 0.001f);
            Assert.AreEqual(1f, fMid.Scale, 0.001f);
            Assert.AreEqual(0.5f, fMid.Progress01, 0.01f);

            var fEnd = CosmicNotificationToastModel.EvaluateAnimation(dur, dur);
            Assert.AreEqual(0f, fEnd.Opacity, 0.001f);
            Assert.Less(fEnd.TranslateY, -5f);
            Assert.AreEqual(0f, fEnd.Progress01, 0.001f);
        }

        [Test]
        public void CosmicMiniToastModal_ControllerAndUss_ReplaceSlimRowFrame_WithRealPngIconsAndShieldedStyles()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] icons =
            {
                "Resources/" + CosmicNotificationToastModel.IconAchievement + ".png",
                "Resources/" + CosmicNotificationToastModel.IconXp + ".png",
                "Resources/" + CosmicNotificationToastModel.IconSustenance + ".png",
                "Resources/" + CosmicNotificationToastModel.IconCosmic + ".png",
                "Resources/" + CosmicNotificationToastModel.IconForge + ".png",
                "Resources/" + CosmicNotificationToastModel.IconGems + ".png",
                "Resources/" + CosmicNotificationToastModel.IconCombat + ".png",
                "Resources/" + CosmicNotificationToastModel.IconWarning + ".png"
            };
            foreach (string rel in icons)
            {
                string full = Path.Combine(assetsRoot, rel);
                Assert.IsTrue(File.Exists(full), $"Ícone PNG real do mini-modal ausente: {rel}");
                Assert.IsTrue(File.Exists(full + ".meta"), $"Meta obrigatório ausente: {rel}.meta");
            }

            string ussPath = Path.Combine(assetsRoot, "Resources", "UI", "CosmicMiniToastModal.uss");
            Assert.IsTrue(File.Exists(ussPath), "StyleSheet CosmicMiniToastModal.uss deve existir.");
            Assert.IsTrue(File.Exists(ussPath + ".meta"), "Meta CosmicMiniToastModal.uss.meta deve existir.");

            string uss = File.ReadAllText(ussPath);
            string cs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "CombatFloatingFeedbackController.cs"));

            // Trava permanente contra retorno da antiga barra slim bugada
            StringAssert.DoesNotContain("ApplySlimRowFrame", cs,
                "CombatFloatingFeedbackController não deve mais usar o antigo OrnateUiFrames.ApplySlimRowFrame.");
            StringAssert.DoesNotContain("(_activeItems.Count - 1)", cs,
                "CombatFloatingFeedbackController não deve mais conter o bug de deslocamento vertical negativo no primeiro toast.");
            StringAssert.Contains("CosmicMiniToastHost", cs, "Host blindado #CosmicMiniToastHost deve existir.");
            StringAssert.Contains("CosmicNotificationToastModel.Parse", cs, "Controller deve usar parsing estruturado de informações.");
            StringAssert.Contains("CosmicMiniToastChromeElement", cs, "Mini-modal deve renderizar cromo vetorial Painter2D personalizado.");
            StringAssert.Contains("PickingMode.Ignore", cs, "Mini-modal transitório deve continuar 100% não-bloqueante.");

            StringAssert.Contains("#CosmicMiniToastHost .cmt-card", uss, "Cartão do mini-modal deve estar blindado sob #CosmicMiniToastHost.");
            StringAssert.Contains("#CosmicMiniToastHost Label.cmt-title", uss, "Título do mini-modal deve estar blindado contra .pd-root Label.");
            StringAssert.Contains("#CosmicMiniToastHost Label.cmt-chip", uss, "Chips de atributos do mini-modal devem estar estilizados e blindados.");
            StringAssert.Contains("#CosmicMiniToastHost .cmt-life-fill", uss, "Barra de tempo decrescente do mini-modal deve existir no USS.");
        }
    }
}
