using NUnit.Framework;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Lógica pura do polimento de HUD (feat/uiux-hud): barra com perda atrasada, cooldown radial e afins.</summary>
    public class HudUiUxPolishTests
    {
        private static void Run(DelayedVitalBarModel bar, float seconds, float dt = 1f / 60f)
        {
            for (float t = 0f; t < seconds; t += dt) bar.Step(dt);
        }

        [Test]
        public void DelayedBar_Loss_GhostHoldsThenDrainsToFront()
        {
            var bar = new DelayedVitalBarModel(1f);
            bar.SetTarget(0.6f);

            Run(bar, 0.30f); // dentro da espera (0,45 s)
            Assert.AreEqual(1f, bar.Ghost, 0.0001f, "Rastro deve ficar parado durante a espera.");
            Assert.Less(bar.Front, 0.62f, "Barra principal deve chegar perto do valor real rápido.");

            Run(bar, 2.0f);
            Assert.AreEqual(0.6f, bar.Front, 0.001f);
            Assert.AreEqual(0.6f, bar.Ghost, 0.001f, "Rastro deve escorrer até a barra principal.");
            Assert.IsFalse(bar.IsAnimating);
        }

        [Test]
        public void DelayedBar_ConsecutiveHits_RestartHold_AndGhostKeepsHighestPoint()
        {
            var bar = new DelayedVitalBarModel(1f);
            bar.SetTarget(0.8f);
            Run(bar, 0.30f);
            bar.SetTarget(0.5f); // 2º golpe ainda na espera
            Run(bar, 0.30f);     // 0,60 s desde o 1º golpe, mas só 0,30 s desde o 2º
            Assert.AreEqual(1f, bar.Ghost, 0.0001f, "Golpes seguidos somam o rastro e reiniciam a espera.");
        }

        [Test]
        public void DelayedBar_GhostNeverBelowFront_AndValuesClamped()
        {
            var bar = new DelayedVitalBarModel(1f);
            bar.SetTarget(-3f);
            Assert.AreEqual(0f, bar.Target, 0.0001f);
            for (int i = 0; i < 240; i++)
            {
                bar.Step(1f / 60f);
                Assert.GreaterOrEqual(bar.Ghost + 0.00001f, bar.Front);
            }
            bar.SetTarget(float.NaN);
            Assert.AreEqual(0f, bar.Target, 0.0001f);
            bar.SetTarget(7f);
            Assert.AreEqual(1f, bar.Target, 0.0001f);
        }

        [Test]
        public void DelayedBar_Heal_ShowsPreviewThenFrontFills()
        {
            var bar = new DelayedVitalBarModel(0.3f);
            bar.SetTarget(0.9f);
            bar.Step(1f / 60f);
            Assert.AreEqual(0.9f, bar.Ghost, 0.0001f, "Na cura o rastro marca o novo valor (prévia).");
            Assert.IsTrue(bar.HealPreviewActive);
            Assert.Less(bar.Front, 0.9f);
            Run(bar, 1.5f);
            Assert.AreEqual(0.9f, bar.Front, 0.001f);
            Assert.IsFalse(bar.HealPreviewActive);
        }

        [Test]
        public void DelayedBar_CheapMode_FrontSnaps_GhostStillDelayed()
        {
            var bar = new DelayedVitalBarModel(1f) { Cheap = true };
            bar.SetTarget(0.4f);
            bar.Step(1f / 30f);
            Assert.AreEqual(0.4f, bar.Front, 0.0001f, "Modo leve: principal salta direto.");
            Assert.AreEqual(1f, bar.Ghost, 0.0001f, "Modo leve mantém o rastro atrasado (custo de 1 fillAmount).");
        }

        [Test]
        public void DelayedBar_Snap_ResetsEverything_AndZeroOrNegativeDtIsIgnored()
        {
            var bar = new DelayedVitalBarModel(1f);
            bar.SetTarget(0.2f);
            bar.Step(0f);
            bar.Step(-1f);
            Assert.AreEqual(1f, bar.Front, 0.0001f);
            bar.Snap(0.5f);
            Assert.AreEqual(0.5f, bar.Front, 0.0001f);
            Assert.AreEqual(0.5f, bar.Ghost, 0.0001f);
            Assert.AreEqual(0f, bar.HoldRemaining, 0.0001f);
        }
    }
}
