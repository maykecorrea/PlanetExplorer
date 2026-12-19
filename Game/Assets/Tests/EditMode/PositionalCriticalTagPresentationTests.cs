using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode de Apresentação garantindo que:
    /// - <see cref="FloatingDamageNumberSystem"/> anexa a tag posicional estilizada (<c>FRONT</c>, <c>FLANK</c>, <c>BACK</c>
    ///   e <c>FRONT / FLANK / BACK CRITICAL</c>) acima do número de dano sem alterar o matiz do tipo de dano.
    /// - <see cref="FloatingDamageNumberSystem.SpawnFromCombatEvent"/> propaga <see cref="CombatDamagePopupEvent.AttackArc"/>.
    /// - <see cref="CriticalHitImpactBannerOverlay"/> carrega as 21 artes dedicadas (Frente, Flanco e Traseiro nos 7 idiomas)
    ///   sem bloquear raycasts.
    /// </summary>
    public class PositionalCriticalTagPresentationTests
    {
        [TearDown]
        public void TearDown()
        {
            CriticalHitImpactBannerOverlay.ResetForTests();
        }

        [Test]
        public void FloatingDamageNumber_AttachesPairedPositionalTagAboveNumber_ForFrontFlankAndBackCriticals()
        {
            var prevLang = GameSettingsManager.CurrentLanguage;
            GameSettingsManager.SetLanguage(GameLanguage.EN);
            FloatingDamageNumberSystem frontCrit = null;
            FloatingDamageNumberSystem flankCrit = null;
            FloatingDamageNumberSystem backCrit = null;
            FloatingDamageNumberSystem backNorm = null;
            try
            {
                frontCrit = FloatingDamageNumberSystem.Spawn(Vector3.zero, 1557, DamagePopupKind.Physical, isCritical: true, attackArc: RelativeArc.Front);
                flankCrit = FloatingDamageNumberSystem.Spawn(Vector3.right, 1620, DamagePopupKind.Physical, isCritical: true, attackArc: RelativeArc.Flank);
                backCrit  = FloatingDamageNumberSystem.Spawn(Vector3.left, 1479, DamagePopupKind.Physical, isCritical: true, attackArc: RelativeArc.Back);
                backNorm  = FloatingDamageNumberSystem.Spawn(Vector3.forward, 885, DamagePopupKind.Physical, isCritical: false, attackArc: RelativeArc.Back);

                Assert.IsTrue(frontCrit.HasPositionalTag);
                Assert.AreEqual("FRONT CRITICAL", frontCrit.PositionalTagText);
                Assert.AreEqual(PositionalHitTier.FrontCritical, frontCrit.PositionalTier);
                Assert.Greater(frontCrit.PositionalTagLocalY, 0.30f);

                Assert.IsTrue(flankCrit.HasPositionalTag);
                Assert.AreEqual("FLANK CRITICAL", flankCrit.PositionalTagText);
                Assert.AreEqual(PositionalHitTier.FlankCritical, flankCrit.PositionalTier);

                Assert.IsTrue(backCrit.HasPositionalTag);
                Assert.AreEqual("BACK CRITICAL", backCrit.PositionalTagText);
                Assert.AreEqual(PositionalHitTier.BackCritical, backCrit.PositionalTier);
                Assert.Greater(backCrit.PositionalTagLocalY, backNorm.PositionalTagLocalY);

                Assert.IsTrue(backNorm.HasPositionalTag);
                Assert.AreEqual("BACK", backNorm.PositionalTagText);
                Assert.AreEqual(PositionalHitTier.BackNormal, backNorm.PositionalTier);

                // Avança simulação sem lançar exceções
                backCrit.StepSimulation(0.08f);
                backCrit.StepSimulation(0.50f);
            }
            finally
            {
                GameSettingsManager.SetLanguage(prevLang);
                if (frontCrit != null) Object.DestroyImmediate(frontCrit.gameObject);
                if (flankCrit != null) Object.DestroyImmediate(flankCrit.gameObject);
                if (backCrit != null) Object.DestroyImmediate(backCrit.gameObject);
                if (backNorm != null) Object.DestroyImmediate(backNorm.gameObject);
            }
        }

        [Test]
        public void FloatingDamageNumber_SpawnFromCombatEvent_ForwardsAttackArc()
        {
            var prevLang = GameSettingsManager.CurrentLanguage;
            GameSettingsManager.SetLanguage(GameLanguage.BR);
            FloatingDamageNumberSystem popup = null;
            try
            {
                var ev = new CombatDamagePopupEvent
                {
                    Amount = 1479,
                    Element = ElementType.Physical,
                    IsCritical = true,
                    AttackArc = RelativeArc.Back
                };
                popup = FloatingDamageNumberSystem.SpawnFromCombatEvent(Vector3.zero, ev);
                Assert.IsNotNull(popup);
                Assert.AreEqual(RelativeArc.Back, popup.AttackArc);
                Assert.IsTrue(popup.HasPositionalTag);
                Assert.AreEqual("CRÍTICO TRASEIRO", popup.PositionalTagText);
            }
            finally
            {
                GameSettingsManager.SetLanguage(prevLang);
                if (popup != null) Object.DestroyImmediate(popup.gameObject);
            }
        }

        [Test]
        public void CriticalHitImpactBannerOverlay_LoadsAll21LocalizedFrontFlankAndBackBanners_WithoutBlockingRaycasts()
        {
            var overlay = CriticalHitImpactBannerOverlay.Ensure();
            Assert.IsNotNull(overlay);
            Assert.IsFalse(overlay.BlocksRaycasts, "Banner de crítico jamais pode interceptar cliques.");

            foreach (var lang in CriticalHitImpactBannerRules.AllSupportedLanguages)
            {
                var texFront = overlay.ResolveBannerTexture(lang, RelativeArc.Front);
                var texFlank = overlay.ResolveBannerTexture(lang, RelativeArc.Flank);
                var texBack  = overlay.ResolveBannerTexture(lang, RelativeArc.Back);

                Assert.IsNotNull(texFront, $"Arte Front Critical ausente para {lang}.");
                Assert.IsNotNull(texFlank, $"Arte Flank Critical ausente para {lang}.");
                Assert.IsNotNull(texBack,  $"Arte Back Critical ausente para {lang}.");
                Assert.AreNotSame(texFront, texFlank, $"Arte Flank deve ser distinta de Front em {lang}.");
                Assert.AreNotSame(texFront, texBack,  $"Arte Back deve ser distinta de Front em {lang}.");
                Assert.AreNotSame(texFlank, texBack,  $"Arte Back deve ser distinta de Flank em {lang}.");
            }

            overlay.PlayNow(GameLanguage.BR, isHeadshot: false, unscaledTime: 10f, attackArc: RelativeArc.Back);
            Assert.IsTrue(overlay.IsPlaying);
            Assert.AreEqual(RelativeArc.Back, overlay.ActiveAttackArc);
            Assert.AreSame(overlay.ResolveBannerTexture(GameLanguage.BR, RelativeArc.Back), overlay.ActiveBannerTexture);
        }
    }
}
