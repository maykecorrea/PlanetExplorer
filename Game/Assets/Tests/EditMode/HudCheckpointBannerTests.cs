using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Linha do tempo do banner de checkpoint: entrada deslizando + fade, saída só com fade.</summary>
    public class HudCheckpointBannerTests
    {
        [Test]
        public void Enter_StartsAboveAndTransparent_EndsAtRest()
        {
            var f0 = CheckpointBannerTimeline.Evaluate(0f, true);
            Assert.AreEqual(0f, f0.Alpha, 0.0001f);
            Assert.AreEqual(CheckpointBannerTimeline.EnterOffsetY, f0.OffsetY, 0.0001f);
            Assert.IsFalse(f0.Finished);

            var mid = CheckpointBannerTimeline.Evaluate(CheckpointBannerTimeline.EnterSeconds * 0.5f, true);
            Assert.That(mid.Alpha, Is.InRange(0.5f, 1f), "Ease-out: passou da metade.");
            Assert.That(mid.OffsetY, Is.InRange(CheckpointBannerTimeline.EnterOffsetY, 0f));

            var end = CheckpointBannerTimeline.Evaluate(CheckpointBannerTimeline.EnterSeconds, true);
            Assert.AreEqual(1f, end.Alpha, 0.0001f);
            Assert.AreEqual(0f, end.OffsetY, 0.0001f);
        }

        [Test]
        public void Enter_IsMonotonic()
        {
            float prevA = -1f, prevY = -1000f;
            for (int i = 0; i <= 30; i++)
            {
                var f = CheckpointBannerTimeline.Evaluate(CheckpointBannerTimeline.EnterSeconds * i / 30f, true);
                Assert.GreaterOrEqual(f.Alpha, prevA);
                Assert.GreaterOrEqual(f.OffsetY, prevY);
                prevA = f.Alpha; prevY = f.OffsetY;
            }
        }

        [Test]
        public void Hold_IsFullyOpaqueAndAtRest()
        {
            var f = CheckpointBannerTimeline.Evaluate(1.5f, true);
            Assert.AreEqual(1f, f.Alpha, 0.0001f);
            Assert.AreEqual(0f, f.OffsetY, 0.0001f);
        }

        [Test]
        public void Exit_IsFadeOnly_NoOffset_AndFinishesAtTotal()
        {
            float exitStart = CheckpointBannerTimeline.TotalSeconds - CheckpointBannerTimeline.ExitSeconds;
            float prev = 2f;
            for (int i = 0; i < 20; i++)
            {
                var f = CheckpointBannerTimeline.Evaluate(exitStart + CheckpointBannerTimeline.ExitSeconds * i / 20f, true);
                Assert.AreEqual(0f, f.OffsetY, 0.0001f, "Saída não desliza.");
                Assert.LessOrEqual(f.Alpha, prev);
                Assert.IsFalse(f.Finished);
                prev = f.Alpha;
            }
            var end = CheckpointBannerTimeline.Evaluate(CheckpointBannerTimeline.TotalSeconds, true);
            Assert.IsTrue(end.Finished);
            Assert.AreEqual(0f, end.Alpha, 0.0001f);
        }

        [Test]
        public void NoAnimation_AppearsAtOnce_HoldsSameTime_ThenCuts()
        {
            var f0 = CheckpointBannerTimeline.Evaluate(0f, false);
            Assert.AreEqual(1f, f0.Alpha, 0.0001f);
            Assert.AreEqual(0f, f0.OffsetY, 0.0001f);
            var late = CheckpointBannerTimeline.Evaluate(CheckpointBannerTimeline.TotalSeconds - 0.01f, false);
            Assert.AreEqual(1f, late.Alpha, 0.0001f);
            Assert.IsFalse(late.Finished);
            Assert.IsTrue(CheckpointBannerTimeline.Evaluate(CheckpointBannerTimeline.TotalSeconds, false).Finished);
        }

        [Test]
        public void Retrigger_DoesNotReplayEntrance_ButRestartsHold()
        {
            Assert.AreEqual(0.1f, CheckpointBannerTimeline.Retrigger(0.1f), 0.0001f, "Ainda entrando: continua.");
            Assert.AreEqual(CheckpointBannerTimeline.EnterSeconds, CheckpointBannerTimeline.Retrigger(2.0f), 0.0001f, "Na permanência: volta ao início dela.");
            Assert.AreEqual(CheckpointBannerTimeline.EnterSeconds, CheckpointBannerTimeline.Retrigger(3.2f), 0.0001f, "Saindo: volta com opacidade cheia.");
            var f = CheckpointBannerTimeline.Evaluate(CheckpointBannerTimeline.Retrigger(3.2f), true);
            Assert.AreEqual(1f, f.Alpha, 0.0001f);
            Assert.AreEqual(0f, f.OffsetY, 0.0001f, "Sem novo deslize.");
        }

        [Test]
        public void NegativeElapsed_IsTreatedAsZero()
        {
            var f = CheckpointBannerTimeline.Evaluate(-5f, true);
            Assert.AreEqual(0f, f.Alpha, 0.0001f);
            Assert.AreEqual(0f, CheckpointBannerTimeline.Retrigger(-1f), 0.0001f);
        }

        [Test]
        public void Sorting_RisesAboveSavePanelOnlyWhileVisible()
        {
            Assert.AreEqual(200, CheckpointBannerUI.RestingSortingOrder);
            Assert.AreEqual(9970, CheckpointBannerUI.OverlaySortingOrder);
            Assert.Greater(CheckpointBannerUI.OverlaySortingOrder, 9960, "Tem que ficar acima do Canvas do SaveSlotsModalPanel.");
            Assert.AreEqual(9970, CheckpointBannerUI.SortingOrderFor(true));
            Assert.AreEqual(200, CheckpointBannerUI.SortingOrderFor(false));
        }

        [Test]
        public void OverlayCanvas_RaisesSortingOnShow_HasNoGraphicRaycaster()
        {
            var go = new GameObject("BannerSortingHost");
            try
            {
                var banner = go.AddComponent<CheckpointBannerUI>();
                banner.Initialize(null);
                Assert.AreEqual(CheckpointBannerUI.RestingSortingOrder, banner.CurrentSortingOrder);
                Assert.IsFalse(banner.IsVisible);

                banner.ShowBanner("Checkpoint ativado");
                Assert.IsTrue(banner.IsVisible);
                Assert.AreEqual(CheckpointBannerUI.OverlaySortingOrder, banner.CurrentSortingOrder);

                var canvasGo = go.transform.Find("CheckpointBannerCanvas");
                Assert.IsNotNull(canvasGo);
                Assert.IsNull(canvasGo.GetComponent("GraphicRaycaster"), "Sem GraphicRaycaster: o banner não rouba clique do painel de saves.");
                var group = canvasGo.GetComponent<CanvasGroup>();
                Assert.IsNotNull(group);
                Assert.IsFalse(group.blocksRaycasts);
                Assert.IsFalse(group.interactable);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
