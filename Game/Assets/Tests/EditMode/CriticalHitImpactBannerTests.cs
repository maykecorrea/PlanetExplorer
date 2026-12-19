using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class CriticalHitImpactBannerTests
    {
        [TearDown]
        public void TearDown()
        {
            CriticalHitImpactBannerOverlay.ResetForTests();
        }

        [Test]
        public void All7LanguageCriticalHitBanners_LoadFromResources_AndSwitchLive()
        {
            var overlay = CriticalHitImpactBannerOverlay.Ensure();
            Assert.IsNotNull(overlay);
            Assert.IsTrue(overlay.IsBuilt);
            Assert.IsFalse(overlay.BlocksRaycasts, "Banner de crítico nunca pode bloquear cliques de combate ou UI.");
            Assert.AreEqual(CriticalHitImpactBannerRules.SortingOrder, overlay.OverlayCanvas.sortingOrder);

            var allLangs = CriticalHitImpactBannerRules.AllSupportedLanguages;
            Assert.AreEqual(7, allLangs.Length);

            float t = 10f;
            for (int i = 0; i < allLangs.Length; i++)
            {
                var lang = allLangs[i];
                var tex = Resources.Load<Texture2D>(CriticalHitImpactBannerRules.GetBannerResourcePath(lang));
                Assert.IsNotNull(tex, $"Arte localizada ausente em Resources para {lang}.");

                overlay.PlayNow(lang, isHeadshot: false, unscaledTime: t);
                Assert.AreEqual(lang, overlay.ActiveLanguage);
                Assert.AreSame(tex, overlay.ActiveBannerTexture);
                Assert.IsTrue(overlay.OverlayCanvas.enabled);

                // Valida ciclo hardcore Fade-In -> Hold -> Fade-Out -> Oculto
                var fadeIn = overlay.PreviewTick(0.05f);
                Assert.Greater(fadeIn.MainAlpha, 0.2f);
                Assert.Less(fadeIn.MainAlpha, 1.0f);

                var hold = overlay.PreviewTick(0.42f);
                Assert.AreEqual(1.0f, hold.MainAlpha, 1e-4f);

                var fadeOut = overlay.PreviewTick(0.88f);
                Assert.Greater(fadeOut.MainAlpha, 0.01f);
                Assert.Less(fadeOut.MainAlpha, 0.7f);

                var done = overlay.PreviewTick(CriticalHitImpactBannerRules.TotalDurationSeconds + 0.05f);
                Assert.IsFalse(done.Active);
                Assert.IsFalse(overlay.OverlayCanvas.enabled);

                t += 2.0f;
            }
        }

        [Test]
        public void FloatingDamageNumberSystem_TriggersHardcoreBannerOnlyOnRealCriticalDamage()
        {
            CriticalHitImpactBannerOverlay.ResetForTests();

            // Status com isCritical=true (ex.: ESQUIVA PERFEITA) NÃO deve disparar o banner de Golpe Crítico
            var statusPopup = FloatingDamageNumberSystem.Spawn(
                Vector3.zero, 0, DamagePopupKind.Status, isCritical: true, isHeadshot: false, customLabel: "✦ ESQUIVA PERFEITA!");
            Assert.IsNull(CriticalHitImpactBannerOverlay.Instance,
                "Popup de Status/Esquiva não deve disparar o banner de Golpe Crítico.");
            if (statusPopup != null) Object.DestroyImmediate(statusPopup.gameObject);

            // Golpe crítico real de dano > 0 DEVE disparar o banner imediatamente
            var critPopup = FloatingDamageNumberSystem.Spawn(
                Vector3.zero, 780, DamagePopupKind.TypePhysical, isCritical: true);
            Assert.IsNotNull(CriticalHitImpactBannerOverlay.Instance,
                "Golpe crítico real deve disparar o banner hardcore.");
            Assert.IsTrue(CriticalHitImpactBannerOverlay.Instance.IsPlaying);
            if (critPopup != null) Object.DestroyImmediate(critPopup.gameObject);
        }
    }
}
