using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Animação de abrir/fechar dos painéis uGUI (SaveSlots, loja do Anão): modelo puro + componente em EditMode.</summary>
    public class HudUguiPanelTransitionTests
    {
        private const float Dt = 1f / 60f;

        private static void Run(PanelAnimationModel m, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) m.Step(Dt);
        }

        [Test]
        public void Easing_Endpoints_AndMonotonic()
        {
            Assert.AreEqual(0f, PanelEasing.EaseOutCubic(0f), 0.0001f);
            Assert.AreEqual(1f, PanelEasing.EaseOutCubic(1f), 0.0001f);
            Assert.AreEqual(0f, PanelEasing.EaseIn(0f), 0.0001f);
            Assert.AreEqual(1f, PanelEasing.EaseIn(1f), 0.0001f);
            Assert.Greater(PanelEasing.EaseOutCubic(0.5f), 0.5f, "Ease-out sai rápido.");
            Assert.Less(PanelEasing.EaseIn(0.5f), 0.5f, "Ease-in sai devagar.");
            Assert.AreEqual(0f, PanelEasing.Clamp01(float.NaN), 0.0001f);
            float prev = -1f;
            for (int i = 0; i <= 20; i++)
            {
                float v = PanelEasing.EaseOutCubic(i / 20f);
                Assert.GreaterOrEqual(v, prev);
                prev = v;
            }
        }

        [Test]
        public void Model_Open_StartsSmall_EndsAtRest_InTwoTenthsOfASecond()
        {
            var m = new PanelAnimationModel();
            m.Show(animate: true);
            Assert.AreEqual(0f, m.Alpha, 0.0001f);
            Assert.AreEqual(PanelTransitionAnimator.StartScale, m.Scale, 0.0001f);
            Assert.AreEqual(PanelTransitionAnimator.StartOffsetY, m.OffsetY, 0.0001f);
            Assert.IsTrue(m.Visibility.LogicalOpen);

            Run(m, 0.10f);
            Assert.That(m.Alpha, Is.InRange(0.3f, 1f));
            Assert.Less(m.Scale, 1f);
            Assert.IsTrue(m.Running);

            Run(m, 0.15f); // total 0,25 s > 0,20 s
            Assert.IsFalse(m.Running);
            Assert.AreEqual(1f, m.Alpha, 0.0001f);
            Assert.AreEqual(1f, m.Scale, 0.0001f);
            Assert.AreEqual(0f, m.OffsetY, 0.0001f);
        }

        [Test]
        public void Model_Close_FadesAndZoomsTo0975_ThenReportsFinishOnce()
        {
            var m = new PanelAnimationModel();
            m.Show(false);
            Assert.AreEqual(1f, m.Alpha, 0.0001f);

            Assert.IsFalse(m.Hide(animate: true), "Fechamento animado não esconde na hora.");
            Assert.IsFalse(m.Visibility.LogicalOpen, "Já conta como fechado.");
            Assert.IsTrue(m.Visibility.Displayed, "Ainda na tela.");
            Assert.IsFalse(m.Visibility.InputAllowed);

            int finished = 0;
            for (float t = 0f; t < 0.30f; t += Dt)
                if (m.Step(Dt)) finished++;
            Assert.AreEqual(1, finished, "O fim do fechamento é avisado uma única vez.");
            Assert.AreEqual(0f, m.Alpha, 0.0001f);
            Assert.AreEqual(PanelTransitionAnimator.CloseEndScale, m.Scale, 0.0001f);
            Assert.IsFalse(m.Visibility.Displayed);
        }

        [Test]
        public void Model_Close_MidwayValuesFollowEaseIn_AndFinishesInFourteenHundredths()
        {
            var m = new PanelAnimationModel();
            m.Show(false);
            m.Hide(true);
            for (int i = 0; i < 4; i++) m.Step(Dt); // 4/60 s = 0,0667 s ≈ metade de 0,14 s
            Assert.AreEqual(0.5f, 1f - m.Alpha, 0.08f, "Fade linear: ~50% na metade.");
            float scaleProgress = (1f - m.Scale) / (1f - PanelTransitionAnimator.CloseEndScale);
            Assert.Less(scaleProgress, 0.5f, "Zoom ease-in: menos da metade do caminho na metade do tempo.");
            Run(m, 0.10f);
            Assert.IsFalse(m.Visibility.Displayed);
        }

        [Test]
        public void Model_ReopenMidClose_ContinuesFromCurrentPose_AndOldFinishNeverHides()
        {
            var m = new PanelAnimationModel();
            m.Show(false);
            m.Hide(true);
            Run(m, 0.07f);
            float alphaMid = m.Alpha;
            Assert.Less(alphaMid, 1f);
            Assert.Greater(alphaMid, 0f);

            m.Show(true); // reabre no meio
            Assert.IsTrue(m.Visibility.LogicalOpen);
            Assert.AreEqual(alphaMid, m.Alpha, 0.0001f, "Sem salto na reabertura.");

            int finished = 0;
            for (float t = 0f; t < 0.40f; t += Dt)
                if (m.Step(Dt)) finished++;
            Assert.AreEqual(0, finished, "O fechamento antigo não pode terminar depois de reabrir.");
            Assert.AreEqual(1f, m.Alpha, 0.0001f);
            Assert.AreEqual(1f, m.Scale, 0.0001f);
            Assert.IsTrue(m.Visibility.LogicalOpen);
        }

        [Test]
        public void Model_NoAnimation_JumpsStraightToFinalPose()
        {
            var m = new PanelAnimationModel();
            m.Show(false);
            Assert.AreEqual(1f, m.Alpha, 0.0001f);
            Assert.IsFalse(m.Running);
            Assert.IsTrue(m.Hide(false), "Sem animação: escondido na hora.");
            Assert.IsFalse(m.Visibility.Displayed);
            Assert.IsTrue(m.Hide(true), "Fechar o que já está escondido: nada a animar.");
        }

        [Test]
        public void UguiTransition_InEditMode_IsInstant_AndTogglesActiveAndFlags()
        {
            var canvas = new GameObject("UguiTransitionTestCanvas", typeof(RectTransform));
            var window = new GameObject("Window", typeof(RectTransform));
            window.transform.SetParent(canvas.transform, false);
            var winRt = (RectTransform)window.transform;
            winRt.anchoredPosition = new Vector2(5f, 7f);
            try
            {
                var t = UguiPanelTransition.Attach(canvas, winRt);
                var group = canvas.GetComponent<CanvasGroup>();
                Assert.IsNotNull(group);
                Assert.IsFalse(t.IsOpen);
                Assert.IsFalse(t.IsVisibleOrClosing);

                t.Show();
                Assert.IsTrue(canvas.activeSelf);
                Assert.IsTrue(t.IsOpen);
                Assert.IsTrue(t.IsVisibleOrClosing);
                Assert.AreEqual(1f, group.alpha, 0.0001f);
                Assert.IsTrue(group.interactable);
                Assert.IsTrue(group.blocksRaycasts);
                Assert.AreEqual(1f, winRt.localScale.x, 0.0001f);
                Assert.AreEqual(new Vector2(5f, 7f), winRt.anchoredPosition, "A posição base da janela é preservada.");

                t.Hide();
                Assert.IsFalse(t.IsOpen);
                Assert.IsFalse(t.IsVisibleOrClosing);
                Assert.IsFalse(canvas.activeSelf, "EditMode: o Canvas desliga na hora.");

                t.Show(); // reabrir limpo
                Assert.IsTrue(canvas.activeSelf);
                Assert.IsTrue(t.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void SaveSlotsAndDwarfShop_StartClosed_WithBothFlagsFalse()
        {
            var holder = new GameObject("UguiPanelsHolder");
            try
            {
                var save = holder.AddComponent<SaveSlotsModalPanel>();
                var shop = holder.AddComponent<KoorDwarfShopPanel>();
                Assert.IsFalse(save.IsOpen);
                Assert.IsFalse(save.IsVisibleOrClosing);
                Assert.IsFalse(shop.IsOpen);
                Assert.IsFalse(shop.IsVisibleOrClosing);
                save.Close(); // fechar sem nunca ter aberto não quebra
                shop.Close();
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
