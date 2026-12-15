using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class CombatEdgeAuraTests
    {
        [Test]
        public void IsInCombat_FollowsLingerTimer_AndSurvivesUntilItExpires()
        {
            float linger = 0f;
            Assert.IsFalse(HeroCombatReadyRules.IsInCombat(linger));
            Assert.IsTrue(HeroCombatReadyRules.Step(true, ref linger, 0.016f));
            Assert.IsTrue(HeroCombatReadyRules.IsInCombat(linger));
            Assert.IsTrue(HeroCombatReadyRules.Step(false, ref linger, HeroCombatReadyRules.LingerSeconds - 0.5f));
            Assert.IsFalse(HeroCombatReadyRules.Step(false, ref linger, 1f));
            Assert.IsFalse(HeroCombatReadyRules.IsInCombat(linger));
        }

        [Test]
        public void ShouldShow_NeedsCombatAndFullScreenPanel_AndNotDeadOrSuppressed()
        {
            Assert.IsTrue(CombatEdgeAuraRules.ShouldShow(true, true, false, false));
            Assert.IsFalse(CombatEdgeAuraRules.ShouldShow(false, true, false, false), "fora de combate não mostra");
            Assert.IsFalse(CombatEdgeAuraRules.ShouldShow(true, false, false, false), "sem painel cheio não mostra");
            Assert.IsFalse(CombatEdgeAuraRules.ShouldShow(true, true, true, false), "morto não mostra");
            Assert.IsFalse(CombatEdgeAuraRules.ShouldShow(true, true, false, true), "suprimido não mostra");
        }

        [Test]
        public void Aura_IsSlowerThinnerAndDifferentToneThanLowHpWarning()
        {
            float lowHpPeriod = 1f / LowHpBloodOverlayRules.BasePulseRate;
            Assert.Greater(CombatEdgeAuraRules.PulsePeriodSeconds, lowHpPeriod * 2f, "pulso bem mais lento que o lub-dub");
            Assert.Less(CombatEdgeAuraRules.AlphaMax, LowHpBloodOverlayRules.AlphaMax, "mais suave que o aviso de pouca vida");
            var c = CombatEdgeAuraRules.AuraColor;
            Assert.Greater(c.r, 0.9f);
            Assert.Greater(c.g + c.b, 0.3f, "escarlate vivo, não o vermelho-sangue escuro");
            Assert.Less(CombatEdgeAuraRules.ThicknessPxAt1080, 90f, "faixa fina");
        }

        [Test]
        public void Pulse_IsSmoothAndBounded_AndAlphaRespectsVisibility()
        {
            Assert.AreEqual(0f, CombatEdgeAuraRules.ComputePulse(0f), 1e-4f);
            Assert.AreEqual(1f, CombatEdgeAuraRules.ComputePulse(CombatEdgeAuraRules.PulsePeriodSeconds * 0.5f), 1e-4f);
            Assert.AreEqual(CombatEdgeAuraRules.AlphaMax, CombatEdgeAuraRules.ImageAlpha(1f, 1f), 1e-4f);
            Assert.AreEqual(CombatEdgeAuraRules.AlphaMin, CombatEdgeAuraRules.ImageAlpha(0f, 1f), 1e-4f);
            Assert.AreEqual(0f, CombatEdgeAuraRules.ImageAlpha(1f, 0f), 1e-4f);
        }

        [Test]
        public void Visibility_FadesInAndOut_AndSnapHides()
        {
            float v = 0f;
            for (int i = 0; i < 10; i++) v = CombatEdgeAuraRules.StepVisibility(v, true, false, 0.05f);
            Assert.AreEqual(1f, v, 1e-4f);
            v = CombatEdgeAuraRules.StepVisibility(v, false, false, 0.2f);
            Assert.Greater(v, 0.05f, "fade-out gradual, não corta seco");
            Assert.Less(v, 1f);
            for (int i = 0; i < 20; i++) v = CombatEdgeAuraRules.StepVisibility(v, false, false, 0.1f);
            Assert.AreEqual(0f, v, 1e-4f);
            Assert.AreEqual(0f, CombatEdgeAuraRules.StepVisibility(1f, true, true, 0.016f));
        }

        [Test]
        public void EdgeTexture_IsOpaqueOnTheEdgeAndTransparentInTheCenter()
        {
            int n = CombatEdgeAuraRules.TextureSize;
            Assert.Greater(CombatEdgeAuraRules.EdgeAlpha(0, n / 2, n), 0.7f);
            Assert.Greater(CombatEdgeAuraRules.EdgeAlpha(0, 0, n), CombatEdgeAuraRules.EdgeAlpha(0, n / 2, n) * 0.5f);
            Assert.AreEqual(0f, CombatEdgeAuraRules.EdgeAlpha(n / 2, n / 2, n), 1e-4f);
        }

        [Test]
        public void Overlay_BuildsWithoutRaycast_AndFadesWithCombat()
        {
            CombatEdgeAuraOverlay.ResetForTests();
            try
            {
                var o = CombatEdgeAuraOverlay.Ensure();
                Assert.IsTrue(o.IsBuilt);
                Assert.IsFalse(o.OverlayImage.raycastTarget);
                Assert.IsNull(o.GetComponentInChildren<UnityEngine.UI.GraphicRaycaster>(true));
                Assert.IsFalse(o.OverlayCanvas.enabled, "começa escondida");
                o.PreviewTick(true, 1.4f, 0.5f);
                Assert.IsTrue(o.OverlayCanvas.enabled);
                Assert.Greater(o.LastAlpha, 0f);
                o.PreviewTick(false, 2f, 5f);
                Assert.IsFalse(o.OverlayCanvas.enabled, "some depois do fade-out");
            }
            finally { CombatEdgeAuraOverlay.ResetForTests(); }
        }
    }
}
