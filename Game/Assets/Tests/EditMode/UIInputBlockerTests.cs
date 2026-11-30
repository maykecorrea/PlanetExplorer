using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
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
            Assert.IsTrue(g.IsWorldPointerBlocked(22, 5.10f, true, true, false), "Ainda dentro de 0,15 s.");
            Assert.IsFalse(g.AreGameplayKeysBlocked(22, 5.10f), "Fechou sem o ponteiro apertado: Espaço e skills liberados.");
            Assert.IsTrue(g.AreConfirmKeysBlocked(22, 5.10f), "Enter/F ainda engolidos para não reabrir o baú.");
            Assert.IsFalse(g.IsWorldPointerBlocked(30, 5.20f, false, false, false));
            Assert.IsFalse(g.IsWorldPointerBlocked(31, 5.30f, true, true, false), "Depois da janela, clique no chão anda.");
            Assert.IsFalse(g.AreGameplayKeysBlocked(31, 5.30f));
            Assert.IsFalse(g.AreConfirmKeysBlocked(31, 5.30f));
        }

        [Test]
        public void ClosingWithPointerHeld_BlocksGameplayKeysForTheTimeWindow()
        {
            var g = new UIInputGateState();
            g.Set("loja", true, 10, 5f, true);
            g.Set("loja", false, 20, 5f, pointerHeld: true); // fechou no clique
            Assert.IsTrue(g.AreGameplayKeysBlocked(22, 5.10f), "Clique que fechou: Espaço e skills engolidos por 0,15 s.");
            Assert.IsTrue(g.AreConfirmKeysBlocked(22, 5.10f));
            Assert.IsFalse(g.AreGameplayKeysBlocked(31, 5.30f));
        }

        [Test]
        public void SwallowPointer_BlocksGameplayKeysEvenAfterRelease()
        {
            var g = new UIInputGateState();
            // onClick do UITK roda no soltar: o botão já não está apertado, mas ainda é clique na UI.
            g.RequestSwallow(20, 5f, pointerHeld: false, swallowKeys: true);
            Assert.IsTrue(g.AreGameplayKeysBlocked(22, 5.10f));
            Assert.IsTrue(g.IsWorldPointerBlocked(22, 5.10f, true, true, false));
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
        public void ScreenPointForUiToolkit_FlipsYFromInputSystemOrigin()
        {
            // Docs Unity 6000: RuntimePanelUtils.ScreenToPanel espera origem no topo;
            // Mouse.position / Input.mousePosition usam origem embaixo à esquerda.
            Assert.AreEqual(new Vector2(100f, 880f), UIInputBlocker.FlipScreenYForUiToolkit(new Vector2(100f, 200f), 1080));
            Assert.AreEqual(new Vector2(0f, 1080f), UIInputBlocker.FlipScreenYForUiToolkit(new Vector2(0f, 0f), 1080), "Canto inferior esquerdo vira topo.");
            Assert.AreEqual(new Vector2(0f, 0f), UIInputBlocker.FlipScreenYForUiToolkit(new Vector2(0f, 1080f), 1080), "Canto superior esquerdo vira origem do painel.");
            Assert.AreEqual(new Vector2(960f, 540f), UIInputBlocker.FlipScreenYForUiToolkit(new Vector2(960f, 540f), 1080), "Centro permanece no centro.");
        }
    }
}
