using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Painel de 4 slots: seleção por teclado e EventSystem garantido (sem ele nenhum botão uGUI recebe clique).</summary>
    public class HudSaveSlotsInputTests
    {
        [Test]
        public void Selection_DefaultsToFirstEmptySlot_OrFirstWhenAllFull()
        {
            var sel = new SaveSlotSelection(4);
            sel.PickDefault(new[] { true, false, false, true });
            Assert.AreEqual(1, sel.Index, "1º vazio: não sobrescreve nada por engano.");
            sel.PickDefault(new[] { true, true, true, true });
            Assert.AreEqual(0, sel.Index);
            sel.PickDefault(new[] { false, false, false, false });
            Assert.AreEqual(0, sel.Index);
            sel.PickDefault(null);
            Assert.AreEqual(0, sel.Index);
        }

        [Test]
        public void Selection_MovesAndClampsAtTheEdges_NoWrap()
        {
            var sel = new SaveSlotSelection(4);
            sel.Move(-1);
            Assert.AreEqual(0, sel.Index);
            sel.Move(1); sel.Move(1); sel.Move(1);
            Assert.AreEqual(3, sel.Index);
            sel.Move(1);
            Assert.AreEqual(3, sel.Index, "Sem dar a volta.");
            sel.Select(2);
            Assert.AreEqual(2, sel.Index);
            sel.Select(99);
            Assert.AreEqual(3, sel.Index);
            sel.Select(-5);
            Assert.AreEqual(0, sel.Index);
        }

        [Test]
        public void Selection_CountIsNeverZero()
        {
            var sel = new SaveSlotSelection(0);
            Assert.AreEqual(1, sel.Count);
            sel.Move(5);
            Assert.AreEqual(0, sel.Index);
        }

        [Test]
        public void EnsureEventSystem_CreatesOneWithInputSystemModule_AndIsIdempotent()
        {
            bool existedBefore = GameObject.Find("EventSystem") != null;
            GameObject created = null;
            try
            {
                var a = UguiEventSystemBootstrap.Ensure();
                var b = UguiEventSystemBootstrap.Ensure();
                Assert.IsNotNull(a);
                Assert.AreSame(a, b, "Chamar de novo não cria outro EventSystem.");
                Assert.IsNotNull(a.GetComponent("EventSystem"));
                Assert.IsNotNull(a.GetComponent("InputSystemUIInputModule"), "Módulo do Input System (o projeto só usa o Input System novo).");
                int countAfterFirst = UguiEventSystemBootstrap.CountAll();
                Assert.GreaterOrEqual(countAfterFirst, 1);
                UguiEventSystemBootstrap.Ensure();
                Assert.AreEqual(countAfterFirst, UguiEventSystemBootstrap.CountAll(), "Chamar de novo não aumenta o número de EventSystems.");
                if (!existedBefore) created = a;
            }
            finally
            {
                if (created != null) Object.DestroyImmediate(created);
            }
        }

        [Test]
        public void EnsureEventSystem_ReusesInactiveExisting_AndDoesNotCreateASecond()
        {
            bool existedBefore = UguiEventSystemBootstrap.CountAll() > 0;
            GameObject created = null;
            try
            {
                var a = UguiEventSystemBootstrap.Ensure();
                if (!existedBefore) created = a;
                int count = UguiEventSystemBootstrap.CountAll();
                a.SetActive(false); // simula um EventSystem desligado na cena
                var b = UguiEventSystemBootstrap.Ensure();
                Assert.AreSame(a, b, "Reaproveita o EventSystem inativo em vez de criar outro.");
                Assert.IsTrue(a.activeSelf, "O EventSystem reaproveitado é religado.");
                Assert.AreEqual(count, UguiEventSystemBootstrap.CountAll(), "Continua havendo um só.");
            }
            finally
            {
                if (created != null) Object.DestroyImmediate(created);
            }
        }

        [Test]
        public void Overwrite_OnlyOccupiedSlotsNeedConfirmation()
        {
            Assert.IsFalse(SaveOverwritePrompt.RequiresConfirmation(false), "Slot vazio grava direto.");
            Assert.IsTrue(SaveOverwritePrompt.RequiresConfirmation(true), "Slot ocupado pede confirmação.");
        }

        [Test]
        public void Overwrite_ConfirmCommitsOnce_CancelDoesNot()
        {
            var p = new SaveOverwritePrompt();
            Assert.IsFalse(p.IsOpen);
            Assert.IsFalse(p.TryConfirm(out int none));
            Assert.AreEqual(0, none);

            p.Ask(2);
            Assert.IsTrue(p.IsOpen);
            Assert.AreEqual(2, p.SlotIndex);
            Assert.IsTrue(p.TryConfirm(out int slot));
            Assert.AreEqual(2, slot);
            Assert.IsFalse(p.IsOpen, "Depois de confirmar o diálogo fecha.");
            Assert.IsFalse(p.TryConfirm(out _), "Confirmar de novo não grava outra vez.");
        }

        [Test]
        public void Overwrite_CancelClosesPrompt_WithoutConfirming_AndPanelWouldStayOpen()
        {
            var p = new SaveOverwritePrompt();
            p.Ask(3);
            p.Cancel();
            Assert.IsFalse(p.IsOpen);
            Assert.IsFalse(p.TryConfirm(out int slot), "ESC cancela só a confirmação, não grava.");
            Assert.AreEqual(3, slot, "O índice permanece no último slot perguntado (o painel não é este objeto).");
        }

        [Test]
        public void Overwrite_AskReplacesPreviousPendingSlot()
        {
            var p = new SaveOverwritePrompt();
            p.Ask(1);
            p.Ask(4);
            Assert.AreEqual(4, p.SlotIndex);
            Assert.IsTrue(p.TryConfirm(out int slot));
            Assert.AreEqual(4, slot);
        }
    }
}
