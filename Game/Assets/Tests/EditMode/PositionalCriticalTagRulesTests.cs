using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes puros de Core para as regras posicionais Frente / Flanco / Costas (Traseira),
    /// tags normal e crítica nos 7 idiomas, bônus de dano/crítico direcional e rotas de
    /// banners hardcore localizados (<c>crit_hit_banner_*</c>, <c>crit_hit_flank_*</c>, <c>crit_hit_back_*</c>).
    /// </summary>
    public class PositionalCriticalTagRulesTests
    {
        [Test]
        public void ResolveTag_All7Languages_ProducesDistinctNonEmptyFrontFlankBackNormalAndCritical()
        {
            foreach (var lang in CriticalHitImpactBannerRules.AllSupportedLanguages)
            {
                var frontN = PositionalAttackTagRules.ResolveTag(RelativeArc.Front, false, false, lang);
                var flankN = PositionalAttackTagRules.ResolveTag(RelativeArc.Flank, false, false, lang);
                var backN  = PositionalAttackTagRules.ResolveTag(RelativeArc.Back,  false, false, lang);

                var frontC = PositionalAttackTagRules.ResolveTag(RelativeArc.Front, true,  false, lang);
                var flankC = PositionalAttackTagRules.ResolveTag(RelativeArc.Flank, true,  false, lang);
                var backC  = PositionalAttackTagRules.ResolveTag(RelativeArc.Back,  true,  false, lang);

                var allTexts = new HashSet<string>
                {
                    frontN.Text, flankN.Text, backN.Text,
                    frontC.Text, flankC.Text, backC.Text
                };
                Assert.AreEqual(6, allTexts.Count, $"Idioma {lang} deve ter 6 rótulos distintos (3 normais + 3 críticos).");
                foreach (var t in allTexts)
                    Assert.IsFalse(string.IsNullOrWhiteSpace(t), $"Rótulo vazio em {lang}.");

                Assert.AreEqual(PositionalHitTier.FrontNormal, frontN.Tier);
                Assert.AreEqual(PositionalHitTier.FlankNormal, flankN.Tier);
                Assert.AreEqual(PositionalHitTier.BackNormal, backN.Tier);
                Assert.AreEqual(PositionalHitTier.FrontCritical, frontC.Tier);
                Assert.AreEqual(PositionalHitTier.FlankCritical, flankC.Tier);
                Assert.AreEqual(PositionalHitTier.BackCritical, backC.Tier);

                Assert.IsTrue(backC.IsRearAttack && backC.IsCritical && backC.HasTag);
                Assert.IsTrue(flankC.IsFlankAttack && flankC.IsCritical && flankC.HasTag);
                Assert.IsTrue(frontC.IsFrontAttack && frontC.IsCritical && frontC.HasTag);
                Assert.IsFalse(string.IsNullOrWhiteSpace(backC.BannerSubtitle));
                Assert.IsFalse(string.IsNullOrWhiteSpace(flankC.BannerSubtitle));
                Assert.IsFalse(string.IsNullOrWhiteSpace(frontC.BannerSubtitle));
            }
        }

        [Test]
        public void ResolveTag_VisualHierarchy_BackCriticalStrongestAndDistinctColors()
        {
            var frontN = PositionalAttackTagRules.ResolveTag(RelativeArc.Front, false, false, GameLanguage.EN);
            var flankN = PositionalAttackTagRules.ResolveTag(RelativeArc.Flank, false, false, GameLanguage.EN);
            var backN  = PositionalAttackTagRules.ResolveTag(RelativeArc.Back,  false, false, GameLanguage.EN);
            var frontC = PositionalAttackTagRules.ResolveTag(RelativeArc.Front, true,  false, GameLanguage.EN);
            var flankC = PositionalAttackTagRules.ResolveTag(RelativeArc.Flank, true,  false, GameLanguage.EN);
            var backC  = PositionalAttackTagRules.ResolveTag(RelativeArc.Back,  true,  false, GameLanguage.EN);

            Assert.AreEqual("FRONT", frontN.Text);
            Assert.AreEqual("FLANK", flankN.Text);
            Assert.AreEqual("BACK", backN.Text);
            Assert.AreEqual("FRONT CRITICAL", frontC.Text);
            Assert.AreEqual("FLANK CRITICAL", flankC.Text);
            Assert.AreEqual("BACK CRITICAL", backC.Text);

            // Escala crescente: Front < Flank < Back e Normal < Crítico
            Assert.Less(frontN.RelativeScale, flankN.RelativeScale);
            Assert.Less(flankN.RelativeScale, backN.RelativeScale);
            Assert.Less(backN.RelativeScale, frontC.RelativeScale);
            Assert.Less(frontC.RelativeScale, flankC.RelativeScale);
            Assert.Less(flankC.RelativeScale, backC.RelativeScale);
            Assert.Greater(backC.PopupScaleBoost, flankC.PopupScaleBoost);
            Assert.Greater(flankC.PopupScaleBoost, frontC.PopupScaleBoost);

            // Paletas distintas: Back = rubi/carmesim, Flank = ciano elétrico, Front = dourado-platina
            Assert.Greater(backC.GlowR, backC.GlowB);
            Assert.Greater(flankC.GlowB, flankC.GlowR);
            Assert.Greater(frontC.GlowR, frontC.GlowB);
            Assert.Greater(frontC.GlowG, backC.GlowG);
        }

        [Test]
        public void ResolveTag_PortugueseAndBrazilianLabels_MatchPositionalLogic()
        {
            Assert.AreEqual("FRENTE", PositionalAttackTagRules.GetLocalizedTagText(RelativeArc.Front, false, GameLanguage.BR));
            Assert.AreEqual("FLANCO", PositionalAttackTagRules.GetLocalizedTagText(RelativeArc.Flank, false, GameLanguage.BR));
            Assert.AreEqual("COSTAS", PositionalAttackTagRules.GetLocalizedTagText(RelativeArc.Back,  false, GameLanguage.BR));
            Assert.AreEqual("CRÍTICO FRONTAL", PositionalAttackTagRules.GetLocalizedTagText(RelativeArc.Front, true, GameLanguage.BR));
            Assert.AreEqual("CRÍTICO LATERAL", PositionalAttackTagRules.GetLocalizedTagText(RelativeArc.Flank, true, GameLanguage.BR));
            Assert.AreEqual("CRÍTICO TRASEIRO", PositionalAttackTagRules.GetLocalizedTagText(RelativeArc.Back,  true, GameLanguage.BR));
        }

        [Test]
        public void ResolveCombatBonus_BackExceedsFlankExceedsFront_AndRollsWithinBounds()
        {
            var front = PositionalAttackTagRules.ResolveCombatBonus(RelativeArc.Front, 10);
            var flank = PositionalAttackTagRules.ResolveCombatBonus(RelativeArc.Flank, 10);
            var back  = PositionalAttackTagRules.ResolveCombatBonus(RelativeArc.Back,  10);

            Assert.IsTrue(back.IsRearAttack);
            Assert.IsTrue(flank.IsFlankAttack);
            Assert.Greater(back.BonusCritChance, flank.BonusCritChance);
            Assert.Greater(flank.BonusCritChance, front.BonusCritChance);
            Assert.Greater(back.AverageDamageMultiplier, flank.AverageDamageMultiplier);
            Assert.Greater(flank.AverageDamageMultiplier, front.AverageDamageMultiplier);

            var rng = new Random(42);
            for (int i = 0; i < 64; i++)
            {
                float rBack = PositionalAttackTagRules.RollDirectionalDamageMultiplier(RelativeArc.Back, 10, rng);
                Assert.GreaterOrEqual(rBack, back.MinDamageMultiplier - 0.0001f);
                Assert.LessOrEqual(rBack, back.MaxDamageMultiplier + 0.0001f);
            }
        }

        [Test]
        public void TacticalTerrainRules_ComputeArc_DetectsFrontFlankAndBackFromTargetFacing()
        {
            // Alvo em (0, 0) olhando para +Z (yaw = 0°)
            Assert.AreEqual(RelativeArc.Front, TacticalTerrainRules.ComputeArc(0f, 3f, 0f, 0f, 0f));
            Assert.AreEqual(RelativeArc.Back,  TacticalTerrainRules.ComputeArc(0f, -3f, 0f, 0f, 0f));
            Assert.AreEqual(RelativeArc.Flank, TacticalTerrainRules.ComputeArc(3f, 0f, 0f, 0f, 0f));
            Assert.AreEqual(RelativeArc.Flank, TacticalTerrainRules.ComputeArc(-3f, 0f, 0f, 0f, 0f));
        }

        [Test]
        public void CriticalHitImpactBannerRules_ResolvesDistinctArcPathsAndHeadlines_All7Languages()
        {
            foreach (var lang in CriticalHitImpactBannerRules.AllSupportedLanguages)
            {
                string frontPath = CriticalHitImpactBannerRules.GetBannerResourcePath(lang, RelativeArc.Front);
                string defaultPath = CriticalHitImpactBannerRules.GetBannerResourcePath(lang);
                string flankPath = CriticalHitImpactBannerRules.GetBannerResourcePath(lang, RelativeArc.Flank);
                string backPath  = CriticalHitImpactBannerRules.GetBannerResourcePath(lang, RelativeArc.Back);

                Assert.AreEqual(defaultPath, frontPath, "Front reutiliza o banner base localizado.");
                Assert.IsTrue(flankPath.StartsWith(CriticalHitImpactBannerRules.FlankResourcePathPrefix, StringComparison.Ordinal));
                Assert.IsTrue(backPath.StartsWith(CriticalHitImpactBannerRules.BackResourcePathPrefix, StringComparison.Ordinal));
                Assert.AreNotEqual(frontPath, flankPath);
                Assert.AreNotEqual(frontPath, backPath);
                Assert.AreNotEqual(flankPath, backPath);

                string hFront = CriticalHitImpactBannerRules.GetLocalizedHeadline(lang, RelativeArc.Front);
                string hFlank = CriticalHitImpactBannerRules.GetLocalizedHeadline(lang, RelativeArc.Flank);
                string hBack  = CriticalHitImpactBannerRules.GetLocalizedHeadline(lang, RelativeArc.Back);
                Assert.AreNotEqual(hFront, hFlank, $"Headline Flank deve diferir de Front em {lang}.");
                Assert.AreNotEqual(hFront, hBack,  $"Headline Back deve diferir de Front em {lang}.");
                Assert.AreNotEqual(hFlank, hBack,  $"Headline Back deve diferir de Flank em {lang}.");
            }
        }

        [Test]
        public void ShouldAttachPositionalTag_OnlyForRealDamageWithoutCustomLabel()
        {
            Assert.IsTrue(PositionalAttackTagRules.ShouldAttachPositionalTag(150, isNonDamageCategory: false, hasCustomLabel: false));
            Assert.IsFalse(PositionalAttackTagRules.ShouldAttachPositionalTag(0, isNonDamageCategory: false, hasCustomLabel: false));
            Assert.IsFalse(PositionalAttackTagRules.ShouldAttachPositionalTag(150, isNonDamageCategory: true, hasCustomLabel: false));
            Assert.IsFalse(PositionalAttackTagRules.ShouldAttachPositionalTag(150, isNonDamageCategory: false, hasCustomLabel: true));
        }

        [Test]
        public void CombatDamagePopupEvent_CarriesOptionalAttackArc()
        {
            var evDefault = new CombatDamagePopupEvent { Amount = 100 };
            Assert.IsFalse(evDefault.AttackArc.HasValue);

            var evBack = new CombatDamagePopupEvent { Amount = 1479, IsCritical = true, AttackArc = RelativeArc.Back };
            Assert.IsTrue(evBack.AttackArc.HasValue);
            Assert.AreEqual(RelativeArc.Back, evBack.AttackArc.Value);
        }
    }
}
