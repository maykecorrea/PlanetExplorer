using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Portão central de UI: clique na UI/modal nunca vira andar, mirar ou atacar no mundo.</summary>
    public sealed class UIInputBlockerTests
    {
        [TearDown]
        public void TearDown() => UIInputBlocker.ResetForTests();

        // Frames bem afastados e tempo bem depois da janela de 0,15 s, salvo quando o teste quer a janela.
        private const float Late = 100f;

        [Test]
        public void PressOnUi_IsBlocked_AndStaysBlockedWhileHeld_EvenAfterLeavingTheButton()
        {
            var g = new UIInputGateState();
            Assert.IsTrue(g.IsWorldPointerBlocked(10, Late, pressedThisFrame: true, held: true, overUi: true), "Aperto no botão Próximo.");
            Assert.IsTrue(g.IsWorldPointerBlocked(11, Late, false, true, overUi: false), "Arrastou para fora do botão: continua da UI.");
            Assert.IsFalse(g.IsWorldPointerBlocked(12, Late, false, false, overUi: false), "Soltou fora: hover no mundo volta.");
            Assert.IsFalse(g.IsWorldPointerBlocked(13, Late, true, true, overUi: false), "Clique novo no chão anda.");
        }

        [Test]
        public void PressOnWorld_DraggingOverHud_KeepsSteering()
        {
            var g = new UIInputGateState();
            Assert.IsFalse(g.IsWorldPointerBlocked(10, Late, true, true, false));
            Assert.IsFalse(g.IsWorldPointerBlocked(11, Late, false, true, overUi: true), "Segurar começou no mundo.");
        }

        [Test]
        public void HeldWithoutSeenPress_FallsBackToOverUi()
        {
            var g = new UIInputGateState();
            Assert.IsTrue(g.IsWorldPointerBlocked(10, Late, false, true, overUi: true));
            Assert.IsFalse(g.IsWorldPointerBlocked(11, Late, false, true, overUi: false));
        }

        [Test]
        public void Hover_OverUi_IsBlocked()
        {
            var g = new UIInputGateState();
            Assert.IsTrue(g.IsWorldPointerBlocked(10, Late, false, false, overUi: true));
            Assert.IsFalse(g.IsWorldPointerBlocked(11, Late, false, false, overUi: false));
        }

        [Test]
        public void SameFrame_ReturnsCachedAnswer()
        {
            var g = new UIInputGateState();
            Assert.IsTrue(g.IsWorldPointerBlocked(10, Late, true, true, true));
            Assert.IsTrue(g.IsWorldPointerBlocked(10, Late, true, true, false), "Vários leitores no mesmo frame veem o mesmo resultado.");
        }

        [Test]
        public void Modal_IsRefCounted_AndBlocksPointerAndKeys()
        {
            var g = new UIInputGateState();
            g.Open("loja");
            g.Open("loja");
            Assert.IsTrue(g.IsModalOpen);
            Assert.AreEqual(2, g.OpenCount);
            Assert.IsTrue(g.IsWorldPointerBlocked(10, Late, true, true, false));
            Assert.IsTrue(g.AreGameplayKeysBlocked(10, Late));
            g.Close("loja", 11, Late, false);
            Assert.IsTrue(g.IsModalOpen, "Um Close para dois Open: continua aberto.");
            g.Close("loja", 12, Late, false);
            Assert.IsFalse(g.IsModalOpen);
            g.Close("loja", 12, Late, false); // Close a mais não quebra
            Assert.AreEqual(0, g.OpenCount);
        }

        [Test]
        public void ClosingClick_IsSwallowed_ForOneFrameAndTheTimeWindow()
        {
            var g = new UIInputGateState();
            g.Set("baú", true, 10, 5f, false);
            g.Set("baú", false, 20, 5f, false); // fechou no frame 20, sem botão apertado
            Assert.IsTrue(g.IsWorldPointerBlocked(20, 5f, true, true, false), "O clique que fechou não anda.");
            Assert.IsTrue(g.IsWorldPointerBlocked(21, 5.01f, true, true, false), "+1 frame.");
            Assert.IsTrue(g.AreGameplayKeysBlocked(22, 5.10f), "Ainda dentro de 0,15 s.");
            Assert.IsTrue(g.IsWorldPointerBlocked(22, 5.10f, true, true, false), "Ainda dentro de 0,15 s.");
            Assert.IsFalse(g.IsWorldPointerBlocked(30, 5.20f, false, false, false));
            Assert.IsFalse(g.IsWorldPointerBlocked(31, 5.30f, true, true, false), "Depois da janela, clique no chão anda.");
            Assert.IsFalse(g.AreGameplayKeysBlocked(31, 5.30f));
        }

        [Test]
        public void ClosedWhileHeld_WaitsForReleasePlusOneFrame()
        {
            var g = new UIInputGateState();
            g.Open("tutorial");
            g.Close("tutorial", 10, 1f, pointerHeld: true); // fechou no mouse-down
            Assert.IsTrue(g.IsWorldPointerBlocked(11, 9f, false, true, false), "Ainda segurando: muito depois de 0,15 s, mas não soltou.");
            Assert.IsTrue(g.IsWorldPointerBlocked(12, 9.1f, false, false, false), "Frame em que soltou.");
            Assert.IsTrue(g.IsWorldPointerBlocked(13, 9.2f, true, true, false), "+1 frame depois de soltar.");
            Assert.IsFalse(g.IsWorldPointerBlocked(14, 9.3f, false, false, false));
            Assert.IsFalse(g.IsWorldPointerBlocked(15, 9.4f, true, true, false));
        }

        [Test]
        public void Set_IsIdempotent_AndOnlySwallowsWhenTheLastModalCloses()
        {
            var g = new UIInputGateState();
            g.Set("a", true, 1, Late, false);
            g.Set("a", true, 2, Late, false);
            Assert.AreEqual(1, g.OpenCount);
            g.Open("b");
            g.Set("a", false, 3, Late, false);
            Assert.IsTrue(g.IsModalOpen, "Outro modal (b) ainda aberto.");
            Assert.IsFalse(g.IsSwallowing(50, Late + 50f), "Sem fechar o último, não abre janela de engolir.");
            g.Close("b", 60, Late + 60f, false);
            Assert.IsTrue(g.IsSwallowing(60, Late + 60f));
        }

        [Test]
        public void Facade_SetModalOpen_BlocksAndClears()
        {
            UIInputBlocker.SetModalOpen("khardun-scene-modals", true);
            Assert.IsTrue(UIInputBlocker.IsModalOpen);
            Assert.IsTrue(UIInputBlocker.AreGameplayKeysBlocked);
            UIInputBlocker.SetModalOpen("khardun-scene-modals", false);
            Assert.IsFalse(UIInputBlocker.IsModalOpen);
            UIInputBlocker.ResetForTests();
            Assert.IsFalse(UIInputBlocker.GateState.IsSwallowing(int.MaxValue - 10, float.MaxValue / 2f));
        }

        [Test]
        public void UiToolkitPick_IgnoresRootAndFullScreenLayers_ButCountsCards()
        {
            var root = new VisualElement();
            Rect screen = new Rect(0f, 0f, 1920f, 1080f);
            Assert.IsTrue(UIInputBlocker.CoversMostOf(screen, screen));
            Assert.IsFalse(UIInputBlocker.CoversMostOf(new Rect(1400f, 700f, 480f, 320f), screen));
            Assert.IsFalse(UIInputBlocker.IsBlockingPick(null, root, null));
            Assert.IsFalse(UIInputBlocker.IsBlockingPick(root, root, null), "A raiz cheia de tela do UIDocument não bloqueia o mundo.");
        }

        [Test]
        public void SoftwareCursor_SortsAboveEveryUi()
        {
            Assert.Greater(KharDunWorldCombatController.SoftwareCursorSortingOrder, 200, "Acima do UI Toolkit (sort 200).");
            Assert.Greater(KharDunWorldCombatController.SoftwareCursorSortingOrder, 100, "Acima do HUD uGUI (sort 100).");
            Assert.LessOrEqual(KharDunWorldCombatController.SoftwareCursorSortingOrder, 32767);
        }

        [Test]
        public void AtalhosButton_MatchesGoldPlateAspect_WithSnugInset()
        {
            float aspect = HudShortcutsMenu.ButtonW / HudShortcutsMenu.ButtonH;
            Assert.That(aspect, Is.InRange(3.2f, 3.8f), "Mesma proporção da placa btn_login_gold_primary (1176×332): moldura sem achatar.");
            Assert.GreaterOrEqual(HudShortcutsMenu.ButtonH, 48f, "Botão maior que os 44 px antigos.");
            var inset = HudShortcutsMenu.ButtonPlateInset;
            Assert.LessOrEqual(inset.x + inset.z, 0.2f, "Texto enche a largura do miolo.");
            Assert.LessOrEqual(inset.y + inset.w, 0.45f);
        }
    }
}
