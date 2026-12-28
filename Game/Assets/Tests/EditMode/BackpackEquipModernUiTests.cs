using System.Reflection;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class BackpackEquipModernUiTests
    {
        [Test]
        public void IsMedicalBackpackItem_MatchesOnlyValidHealingBackpacks()
        {
            Assert.IsTrue(SplitCharacterModalPanel.IsMedicalBackpackItem(ItemCatalog.Get("eq_backpack_t1")));
            Assert.IsTrue(SplitCharacterModalPanel.IsMedicalBackpackItem(ItemCatalog.Get("eq_backpack_t2")));
            Assert.IsTrue(SplitCharacterModalPanel.IsMedicalBackpackItem(ItemCatalog.Get("eq_backpack_t3")));
            Assert.IsFalse(SplitCharacterModalPanel.IsMedicalBackpackItem(ItemCatalog.Get("pot_heal")));
            Assert.IsFalse(SplitCharacterModalPanel.IsMedicalBackpackItem(ItemCatalog.Get("arm_heavy_t1")));
            Assert.IsFalse(SplitCharacterModalPanel.IsMedicalBackpackItem(null));
        }

        [Test]
        public void ContextMenu_ForBackpack_ShowsEquipButtonAndCurrentCapacityWithoutEquipTabRedirect()
        {
            var holder = new GameObject("BackpackContextMenuTestHost");
            try
            {
                var session = new GameSession(9401);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                session.Inventory.AddItem("eq_backpack_t2", 1);

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.SetSession(session);
                modal.Open(CharacterModalTab.Inventory);

                var placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "eq_backpack_t2");
                Assert.IsNotNull(placement);

                modal.OpenItemContextMenuForPlacement(placement, new Vector2(420f, 320f));
                Assert.IsTrue(modal.IsItemContextMenuOpen);

                var menu = modal.ItemContextMenuElement;
                Assert.IsNotNull(menu);
                var equipBtn = menu.Q<Button>("ctx_btn_equip");
                Assert.IsNotNull(equipBtn, "Mochila deve exibir o botão Equipar no menu moderno.");
                StringAssert.Contains("Equipar", CosmicUi.ButtonText(equipBtn));
                Assert.IsNull(menu.Q<Button>("ctx_btn_inspect_equip"), "Mochilas não pertencem à aba EQUIP. de 11 slots.");
                Assert.IsNull(menu.Q<Button>("ctx_btn_use"), "Mochilas não devem exibir botão Utilizar genérico.");

                var curCapLbl = menu.Q<Label>("ctx_backpack_current_capacity");
                Assert.IsNotNull(curCapLbl, "Modal deve exibir capacidade atual da Mochila Médica.");
                StringAssert.Contains("0/20", curCapLbl.text);

                // Dispara o clique do botão Equipar (ou valida via Clickable) se disponível em runtime Unity.
                var clickable = equipBtn.clickable;
                Assert.IsNotNull(clickable);
                var clickedField = typeof(Clickable).GetField("clicked", BindingFlags.Instance | BindingFlags.NonPublic);
                if (clickedField?.GetValue(clickable) is System.Action clickedAction)
                {
                    clickedAction.Invoke();
                    Assert.AreEqual("eq_backpack_t2", session.MedicalBackpack.EquippedBackpackItemId);
                    Assert.AreEqual(50, session.MedicalBackpack.Capacity);
                    Assert.AreEqual(1, session.Inventory.GetCount("eq_backpack_t1"));
                    Assert.AreEqual(0, session.Inventory.GetCount("eq_backpack_t2"));
                }
            }
            finally
            {
                PotionActivationAlertModal.ResetForTests();
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void DoubleClick_Backpack_WithSession_EquipsUpgradesRefreshesWeightAndBlocksInvalidDowngrade()
        {
            var holder = new GameObject("BackpackDoubleClickSessionTestHost");
            int equipChangedEvents = 0;
            void OnChanged(CombatUnitState _) => equipChangedEvents++;
            SplitCharacterModalPanel.OnUnitEquipmentChanged += OnChanged;
            try
            {
                var session = new GameSession(9402);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                session.Inventory.AddItem("eq_backpack_t2", 1);
                session.Inventory.AddItem("eq_backpack_t3", 1);

                float initialMaxWeight = session.Inventory.MaxWeight;

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.SetSession(session);
                modal.Open(CharacterModalTab.Inventory);

                // T1 -> T2
                var t2Placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "eq_backpack_t2");
                Assert.IsNotNull(t2Placement);
                Assert.IsTrue(modal.HandleBagItemDoubleClick(t2Placement, new Vector2(400f, 300f)));
                Assert.AreEqual("eq_backpack_t2", session.MedicalBackpack.EquippedBackpackItemId);
                Assert.AreEqual(50, session.MedicalBackpack.Capacity);
                Assert.AreEqual(1, session.Inventory.GetCount("eq_backpack_t1"));
                Assert.AreEqual(0, session.Inventory.GetCount("eq_backpack_t2"));
                Assert.AreEqual(initialMaxWeight + 25f, session.Inventory.MaxWeight, 0.01f);
                Assert.GreaterOrEqual(equipChangedEvents, 1);

                var header = ui.Root.Q("character_modal_header");
                var weightLbl = header?.Q<Label>("header_weight_label");
                var weightChip = header?.Q("header_weight_chip");
                Assert.IsNotNull(weightLbl);
                StringAssert.Contains($"{initialMaxWeight + 25f:F0}", weightLbl.text);
                StringAssert.Contains("0/50", weightChip.tooltip);

                // T2 -> T3
                var t3Placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "eq_backpack_t3");
                Assert.IsNotNull(t3Placement);
                Assert.IsTrue(modal.HandleBagItemDoubleClick(t3Placement, new Vector2(420f, 300f)));
                Assert.AreEqual("eq_backpack_t3", session.MedicalBackpack.EquippedBackpackItemId);
                Assert.AreEqual(150, session.MedicalBackpack.Capacity);
                Assert.AreEqual(1, session.Inventory.GetCount("eq_backpack_t2"));
                Assert.AreEqual(0, session.Inventory.GetCount("eq_backpack_t3"));
                Assert.AreEqual(initialMaxWeight + 50f, session.Inventory.MaxWeight, 0.01f);
                StringAssert.Contains($"{initialMaxWeight + 50f:F0}", weightLbl.text);
                StringAssert.Contains("0/150", weightChip.tooltip);

                // Carrega 25 poções na mochila T3 e tenta rebaixar para T1 (capacidade 20) -> deve bloquear!
                session.Inventory.AddItem("pot_heal", 25);
                Assert.IsTrue(session.StoreMedicalItemInBackpack("pot_heal", 25).Ok);
                var t1Placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "eq_backpack_t1");
                Assert.IsNotNull(t1Placement);
                Assert.IsFalse(modal.HandleBagItemDoubleClick(t1Placement, new Vector2(440f, 300f)));
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual("eq_backpack_t3", session.MedicalBackpack.EquippedBackpackItemId);
                Assert.AreEqual(150, session.MedicalBackpack.Capacity);
                Assert.AreEqual(1, session.Inventory.GetCount("eq_backpack_t1"));
            }
            finally
            {
                SplitCharacterModalPanel.OnUnitEquipmentChanged -= OnChanged;
                PotionActivationAlertModal.ResetForTests();
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void DoubleClick_Backpack_StandaloneWithoutSession_StillEquipsAndUpdatesCapacity()
        {
            var holder = new GameObject("BackpackStandaloneTestHost");
            try
            {
                var inv = new InventorySystem();
                var pack = new MedicalBackpackState();
                inv.AddItem("eq_backpack_t2", 1);
                float initialMaxWeight = inv.MaxWeight;

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, inventory: inv, medicalBackpack: pack);
                modal.Open(CharacterModalTab.Inventory);

                var t2Placement = inv.GridPlacements.Find(p => p.ItemId == "eq_backpack_t2");
                Assert.IsNotNull(t2Placement);
                Assert.IsTrue(modal.HandleBagItemDoubleClick(t2Placement, new Vector2(360f, 280f)));

                Assert.AreEqual("eq_backpack_t2", pack.EquippedBackpackItemId);
                Assert.AreEqual(50, pack.Capacity);
                Assert.AreEqual(1, inv.GetCount("eq_backpack_t1"));
                Assert.AreEqual(0, inv.GetCount("eq_backpack_t2"));
                Assert.AreEqual(initialMaxWeight + 25f, inv.MaxWeight, 0.01f);
            }
            finally
            {
                PotionActivationAlertModal.ResetForTests();
                Object.DestroyImmediate(holder);
            }
        }
    }
}
