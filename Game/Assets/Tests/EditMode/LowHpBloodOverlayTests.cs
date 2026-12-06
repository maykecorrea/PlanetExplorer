using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public class LowHpBloodOverlayTests
    {
        [TearDown]
        public void TearDown()
        {
            LowHpBloodOverlay.ResetForTests();
        }

        [Test]
        public void Latch_EntersAtOrBelowTenPercent()
        {
            Assert.IsFalse(LowHpBloodOverlayRules.ShouldLatchActive(0.11f, false));
            Assert.IsFalse(LowHpBloodOverlayRules.ShouldLatchActive(0.1001f, false));
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldLatchActive(0.10f, false));
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldLatchActive(0.05f, false));
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldLatchActive(0f, false));
        }

        [Test]
        public void Latch_HysteresisKeepsActiveUntilAboveTwelvePercent()
        {
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldLatchActive(0.11f, true), "11% ainda está na histerese.");
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldLatchActive(0.12f, true), "12% ainda segura (sai acima de 12%).");
            Assert.IsFalse(LowHpBloodOverlayRules.ShouldLatchActive(0.1201f, true), "Acima de 12% desliga.");
            Assert.IsFalse(LowHpBloodOverlayRules.ShouldLatchActive(0.25f, true));
        }

        [Test]
        public void HpPercent_ClampsAndGuardsMaxHp()
        {
            Assert.AreEqual(1f, LowHpBloodOverlayRules.HpPercent(10, 0), 0.0001f);
            Assert.AreEqual(0f, LowHpBloodOverlayRules.HpPercent(0, 200), 0.0001f);
            Assert.AreEqual(0.10f, LowHpBloodOverlayRules.HpPercent(20, 200), 0.0001f);
            Assert.AreEqual(1f, LowHpBloodOverlayRules.HpPercent(500, 100), 0.0001f);
        }

        [Test]
        public void ImageAlpha_StaysInRequestedTransparentRange()
        {
            Assert.AreEqual(LowHpBloodOverlayRules.AlphaMin, LowHpBloodOverlayRules.ImageAlpha(0f, 1f), 0.0001f);
            Assert.AreEqual(LowHpBloodOverlayRules.AlphaMax, LowHpBloodOverlayRules.ImageAlpha(1f, 1f), 0.0001f);
            Assert.AreEqual(0f, LowHpBloodOverlayRules.ImageAlpha(1f, 0f), 0.0001f);
            float mid = LowHpBloodOverlayRules.ImageAlpha(0.5f, 1f);
            Assert.That(mid, Is.InRange(LowHpBloodOverlayRules.AlphaMin, LowHpBloodOverlayRules.AlphaMax));
            Assert.AreEqual((LowHpBloodOverlayRules.AlphaMin + LowHpBloodOverlayRules.AlphaMax) * 0.5f, mid, 0.0001f);
            Assert.That(LowHpBloodOverlayRules.AlphaMin, Is.EqualTo(0.12f));
            Assert.That(LowHpBloodOverlayRules.AlphaMax, Is.EqualTo(0.50f));
        }

        [Test]
        public void Pulse_HasLubDubPeaksAndAValley()
        {
            const float rate = LowHpBloodOverlayRules.BasePulseRate;
            // Escolhe tempos cujo ciclo (t*rate)%1 cai nos centros dos batimentos e no vale.
            float peak1 = LowHpBloodOverlayRules.ComputePulse(LowHpBloodOverlayRules.Beat1Center / rate, rate);
            float peak2 = LowHpBloodOverlayRules.ComputePulse(LowHpBloodOverlayRules.Beat2Center / rate, rate);
            float valley = LowHpBloodOverlayRules.ComputePulse(0.70f / rate, rate);
            float rest = LowHpBloodOverlayRules.ComputePulse(0.0f / rate, rate);
            Assert.That(peak1, Is.GreaterThan(0.95f), "Primeiro pico (lub) deveria ser quase 1.");
            Assert.That(peak2, Is.GreaterThan(0.65f), "Segundo pico (dub) é 0,7 do lub.");
            Assert.That(peak2, Is.LessThan(peak1));
            Assert.That(valley, Is.LessThan(0.05f), "Vale entre ciclos deve ir a quase zero.");
            Assert.That(rest, Is.LessThan(0.15f));
        }

        [Test]
        public void PulseRate_SpeedsUpAsHpApproachesZero()
        {
            float atTen = LowHpBloodOverlayRules.PulseRate(0.10f);
            float atFive = LowHpBloodOverlayRules.PulseRate(0.05f);
            float atZero = LowHpBloodOverlayRules.PulseRate(0f);
            Assert.AreEqual(LowHpBloodOverlayRules.BasePulseRate, atTen, 0.0001f);
            Assert.AreEqual(LowHpBloodOverlayRules.MaxPulseRate, atZero, 0.0001f);
            Assert.Greater(atFive, atTen);
            Assert.Greater(atZero, atFive);
        }

        [Test]
        public void Fade_TakesAboutPointFourSeconds_AndSnapHideIsImmediate()
        {
            float v = 0f;
            v = LowHpBloodOverlayRules.StepVisibility(v, true, false, 0.20f);
            Assert.AreEqual(0.50f, v, 0.0001f);
            v = LowHpBloodOverlayRules.StepVisibility(v, true, false, 0.20f);
            Assert.AreEqual(1f, v, 0.0001f);

            v = LowHpBloodOverlayRules.StepVisibility(1f, false, false, 0.20f);
            Assert.AreEqual(0.50f, v, 0.0001f);
            Assert.AreEqual(0f, LowHpBloodOverlayRules.StepVisibility(0.80f, false, true, 0.20f), 0.0001f);
        }

        [Test]
        public void Suppress_CoversDeathCutsceneRewindAndLoading()
        {
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldSuppress(true, false, false, false, false));
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldSuppress(false, true, false, false, false));
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldSuppress(false, false, true, false, false));
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldSuppress(false, false, false, true, false));
            Assert.IsTrue(LowHpBloodOverlayRules.ShouldSuppress(false, false, false, false, true));
            Assert.IsFalse(LowHpBloodOverlayRules.ShouldSuppress(false, false, false, false, false));
        }

        [Test]
        public void CoverSize_FillsWithoutStretching_OnUltrawideAndNarrow()
        {
            const float texW = 2048f, texH = 1143f;
            float texAspect = texW / texH;

            var wide = LowHpBloodOverlayRules.CoverSize(texW, texH, 2560f, 1080f);
            Assert.AreEqual(2560f, wide.x, 0.02f);
            Assert.AreEqual(2560f / texAspect, wide.y, 0.02f);
            Assert.Greater(wide.y, 1080f);

            var hd = LowHpBloodOverlayRules.CoverSize(texW, texH, 1920f, 1080f);
            Assert.AreEqual(hd.x / hd.y, texAspect, 0.0001f);
            Assert.That(hd.x, Is.GreaterThanOrEqualTo(1920f - 0.05f));
            Assert.That(hd.y, Is.GreaterThanOrEqualTo(1080f - 0.05f));

            var narrow = LowHpBloodOverlayRules.CoverSize(texW, texH, 1440f, 1080f);
            Assert.AreEqual(1080f, narrow.y, 0.02f);
            Assert.Greater(narrow.x, 1440f);
            Assert.AreEqual(narrow.x / narrow.y, texAspect, 0.0001f);
        }

        [Test]
        public void Overlay_DoesNotBlockClicks_AndStartsHidden()
        {
            var ov = LowHpBloodOverlay.Ensure();
            Assert.IsNotNull(ov);
            Assert.IsTrue(ov.IsBuilt);
            Assert.IsNotNull(ov.OverlayImage);
            Assert.IsFalse(ov.OverlayImage.raycastTarget, "Raycast Target deve estar desligado.");
            Assert.IsFalse(ov.BlocksRaycasts, "Sem GraphicRaycaster e sem alvo de raycast.");
            Assert.AreEqual(LowHpBloodOverlayRules.SortingOrder, ov.OverlayCanvas.sortingOrder);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, ov.OverlayCanvas.renderMode);
            Assert.IsFalse(ov.OverlayCanvas.enabled, "Começa oculto (HP cheio / sem sessão).");
            Assert.AreEqual(0f, ov.LastAlpha, 0.0001f);
        }

        [Test]
        public void Overlay_PreviewTick_PulsesAlphaInRange_AndHidesOnSuppress()
        {
            var ov = LowHpBloodOverlay.Ensure();
            const float hp = 0.05f;
            float rate = LowHpBloodOverlayRules.PulseRate(hp);
            float peakTime = LowHpBloodOverlayRules.Beat1Center / rate;
            float valleyTime = 0.70f / rate;

            // Entra no limiar: fade ainda em 0 no primeiro frame com dt=0, então dá o fade completo.
            ov.PreviewTick(hp, peakTime, LowHpBloodOverlayRules.FadeSeconds, suppress: false, snapHide: false);
            Assert.IsTrue(ov.IsLatched);
            Assert.AreEqual(1f, ov.Visibility, 0.0001f);
            Assert.That(ov.LastPulse, Is.GreaterThan(0.95f));
            Assert.That(ov.LastAlpha, Is.InRange(0.45f, LowHpBloodOverlayRules.AlphaMax + 0.0001f));
            Assert.IsTrue(ov.OverlayCanvas.enabled);
            Assert.AreEqual(ov.LastAlpha, ov.OverlayImage.color.a, 0.0001f);

            ov.PreviewTick(hp, valleyTime, 0f, suppress: false, snapHide: false);
            Assert.That(ov.LastPulse, Is.LessThan(0.05f));
            Assert.That(ov.LastAlpha, Is.InRange(LowHpBloodOverlayRules.AlphaMin - 0.0001f, LowHpBloodOverlayRules.AlphaMin + 0.02f));

            ov.PreviewTick(hp, peakTime, 0f, suppress: true, snapHide: true);
            Assert.AreEqual(0f, ov.Visibility, 0.0001f);
            Assert.AreEqual(0f, ov.LastAlpha, 0.0001f);
            Assert.IsFalse(ov.OverlayCanvas.enabled);
        }
    }
}
