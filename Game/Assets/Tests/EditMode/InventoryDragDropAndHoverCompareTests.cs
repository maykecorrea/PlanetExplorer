using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class InventoryDragDropAndHoverCompareTests
    {
        [Test]
        public void InventoryGrid10x8_DragAndDrop_MoveAndSwapWorkAtomically()
        {
            var inv = new InventorySystem { MaxWeight = 500f };
            Assert.IsTrue(inv.AddItem("pot_heal", 2));
            Assert.IsTrue(inv.AddItem("pot_mana", 2));
            inv.EnsureGridSynchronized();

            Assert.GreaterOrEqual(inv.GridPlacements.Count, 2);
            var pA = inv.GridPlacements[0];
            var pB = inv.GridPlacements[1];

            // 1) Drag-and-Drop para célula livre (ex: 6, 4)
            Assert.IsTrue(inv.CanMoveOrSwapPreview(pA.PlacementId, 6, 4, out bool willSwapEmpty));
            Assert.IsFalse(willSwapEmpty);
            Assert.IsTrue(inv.TryMoveOrSwapPlacement(pA.PlacementId, 6, 4, out string swappedEmpty));
            Assert.IsNull(swappedEmpty);
            Assert.AreEqual(6, pA.GridX);
            Assert.AreEqual(4, pA.GridY);

            // 2) Drag-and-Drop em cima de outro item (pB) -> SWAP 1-para-1 atômico!
            int oldAx = pA.GridX, oldAy = pA.GridY;
            int oldBx = pB.GridX, oldBy = pB.GridY;
            Assert.IsTrue(inv.CanMoveOrSwapPreview(pA.PlacementId, oldBx, oldBy, out bool willSwap));
            Assert.IsTrue(willSwap, "Arrastar item sobre outro de tamanho compatível deve sinalizar Swap!");

            Assert.IsTrue(inv.TryMoveOrSwapPlacement(pA.PlacementId, oldBx, oldBy, out string swappedId));
            Assert.AreEqual(pB.PlacementId, swappedId);
            Assert.AreEqual(oldBx, pA.GridX);
            Assert.AreEqual(oldBy, pA.GridY);
            Assert.AreEqual(oldAx, pB.GridX);
            Assert.AreEqual(oldAy, pB.GridY);

            // 3) Fora dos limites da grade 10x8 deve ser rejeitado
            Assert.IsFalse(inv.CanMoveOrSwapPreview(pA.PlacementId, InventorySystem.GridColumns, 0, out _));
            Assert.IsFalse(inv.TryMoveOrSwapPlacement(pA.PlacementId, -1, 0, out _));
        }

        [Test]
        public void HoverItemComparison_DetectsUpgradeDowngradeEmptySlotAndConsumables()
        {
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            var inv = new InventorySystem { MaxWeight = 500f };

            var armorT1 = ItemCatalog.Get("eq_t1_md_explorador");
            var armorT4 = ItemCatalog.Get("eq_t4_hv_tita_solar");
            Assert.IsNotNull(armorT1);
            Assert.IsNotNull(armorT4);

            // 1) Slot vazio -> EmptySlotEquip
            var repEmpty = ItemHoverComparisonEngine.BuildComparison(armorT1, unit);
            Assert.IsNotNull(repEmpty);
            Assert.IsTrue(repEmpty.IsEquippable);
            Assert.IsFalse(repEmpty.HasEquippedItem);
            Assert.AreEqual(ItemComparisonVerdict.EmptySlotEquip, repEmpty.Verdict);
            Assert.Greater(repEmpty.StatLines.Count, 0);

            // Equipa Armadura T1 e compara T4 no Hover -> UPGRADE (Verde ▲)!
            inv.AddItem(armorT1.Id, 1);
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT1.Id, inv, out _));

            var repUp = ItemHoverComparisonEngine.BuildComparison(armorT4, unit);
            Assert.IsTrue(repUp.HasEquippedItem);
            Assert.AreEqual(armorT1.Id, repUp.EquippedItemId);
            Assert.AreEqual(ItemComparisonVerdict.Upgrade, repUp.Verdict, "Armadura T4 sobre T1 equipada deve marcar UPGRADE!");
            Assert.Greater(repUp.NetScoreDelta, 0f);
            Assert.IsTrue(repUp.StatLines.Exists(s => s.Direction == ItemStatComparisonDirection.Upgrade));

            // Equipa Armadura T4 e compara T1 no Hover -> DOWNGRADE (Vermelho ▼)!
            inv.AddItem(armorT4.Id, 1);
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT4.Id, inv, out _));

            var repDown = ItemHoverComparisonEngine.BuildComparison(armorT1, unit);
            Assert.AreEqual(ItemComparisonVerdict.Downgrade, repDown.Verdict, "Armadura T1 sobre T4 equipada deve marcar DOWNGRADE!");
            Assert.Less(repDown.NetScoreDelta, 0f);
            Assert.IsTrue(repDown.StatLines.Exists(s => s.Direction == ItemStatComparisonDirection.Downgrade));

            // 2) Consumível -> NotEquippable + preço em Soberanos >= 1
            var pot = ItemCatalog.Get("pot_heal");
            var repPot = ItemHoverComparisonEngine.BuildComparison(pot, unit, stackQuantity: 3);
            Assert.IsFalse(repPot.IsEquippable);
            Assert.AreEqual(ItemComparisonVerdict.NotEquippable, repPot.Verdict);
            Assert.GreaterOrEqual(repPot.SellPriceSovereigns, 1);
        }

        [Test]
        public void DesktopGamepadRouter_DeadzoneAndXboxPlayStationGlyphs_WorkCleanly()
        {
            // Zona morta radial filtra drift leve e escala suavemente acima de 0.18
            Assert.AreEqual(Vector2.zero, DesktopInputRouter.ApplyRadialDeadzone(new Vector2(0.10f, 0.08f)));
            Vector2 active = DesktopInputRouter.ApplyRadialDeadzone(new Vector2(0.60f, 0.0f));
            Assert.Greater(active.x, 0.45f);
            Assert.Less(active.x, 0.60f);

            // Rótulos dinâmicos PC / Xbox / PlayStation
            // Teclado: as teclas configuradas (rebind), não um literal — no padrão, "[F / Enter]".
            var defaults = new PlanetDiscover.Presentation.Input.InputBindingMap();
            Assert.AreEqual("[F / Enter]", "[" + defaults.KeycapOf(PlanetDiscover.Presentation.Input.GameInputAction.Interact) + " / " + defaults.KeycapOf(PlanetDiscover.Presentation.Input.GameInputAction.Confirm) + "]");
            Assert.AreEqual(
                "[" + PlanetDiscover.Presentation.Input.GameInputBindings.KeycapOf(PlanetDiscover.Presentation.Input.GameInputAction.Interact) + " / " +
                PlanetDiscover.Presentation.Input.GameInputBindings.KeycapOf(PlanetDiscover.Presentation.Input.GameInputAction.Confirm) + "]",
                DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.ConfirmOrInteract, ActiveDesktopInputDevice.KeyboardAndMouse));
            Assert.AreEqual("[A]", DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.ConfirmOrInteract, ActiveDesktopInputDevice.GamepadXbox));
            Assert.AreEqual("[✕]", DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.ConfirmOrInteract, ActiveDesktopInputDevice.GamepadPlayStation));
            Assert.AreEqual("[RT]", DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.SprintOrDodge, ActiveDesktopInputDevice.GamepadXbox));
            Assert.AreEqual("[R2]", DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.SprintOrDodge, ActiveDesktopInputDevice.GamepadPlayStation));
        }

        [Test]
        public void AllWeaponsFollow1x1OneHandedAnd1x2TwoHandedGridRules()
        {
            int checked1H = 0;
            int checked2H = 0;
            foreach (var item in ItemCatalog.All)
            {
                if (item == null || item.EquipSlot != EquipmentSlot.Weapon) continue;
                Assert.AreEqual(1, item.GridWidth, $"Arma {item.Id} deve ter GridWidth = 1.");
                if (item.IsTwoHanded)
                {
                    Assert.AreEqual(2, item.GridHeight, $"Arma de 2 mãos {item.Id} deve ocupar 1x2.");
                    checked2H++;
                }
                else
                {
                    Assert.AreEqual(1, item.GridHeight, $"Arma de 1 mão {item.Id} deve ocupar 1x1.");
                    checked1H++;
                }
            }
            Assert.Greater(checked1H, 10, "Deve validar múltiplas armas de 1 mão.");
            Assert.Greater(checked2H, 10, "Deve validar múltiplas armas de 2 mãos.");
        }

        [Test]
        public void InventoryArrowDirection_MatchesUpgradeDowngradeEmptyEquivalentAndNonEquipment()
        {
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            var inv = new InventorySystem { MaxWeight = 500f };
            var armorT1 = ItemCatalog.Get("eq_t1_md_explorador");
            var armorT4 = ItemCatalog.Get("eq_t4_hv_tita_solar");
            var pot = ItemCatalog.Get("pot_heal");
            Assert.IsNotNull(armorT1);
            Assert.IsNotNull(armorT4);
            Assert.IsNotNull(pot);

            // Null / consumível -> sem seta
            Assert.AreEqual(ItemStatComparisonDirection.Neutral, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(null, unit));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(armorT1, null));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(pot, unit));

            // Slot vazio com atributos positivos -> seta verde (Upgrade)
            Assert.AreEqual(ItemStatComparisonDirection.Upgrade, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(armorT1, unit));

            // T1 equipada: T4 -> verde, T1 (igual) -> sem seta
            inv.AddItem(armorT1.Id, 1);
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT1.Id, inv, out _));
            Assert.AreEqual(ItemStatComparisonDirection.Upgrade, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(armorT4, unit));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(armorT1, unit));

            // T4 equipada: T1 -> vermelha (Downgrade), T4 (igual) -> sem seta
            inv.AddItem(armorT4.Id, 1);
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT4.Id, inv, out _));
            Assert.AreEqual(ItemStatComparisonDirection.Downgrade, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(armorT1, unit));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(armorT4, unit));
        }

        [Test]
        public void InventoryComparisonType_ReturnsBetterWorseEqualAndNone_WhilePreservingArrowCompatibility()
        {
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            var inv = new InventorySystem { MaxWeight = 500f };
            var armorT1 = ItemCatalog.Get("eq_t1_md_explorador");
            var armorT4 = ItemCatalog.Get("eq_t4_hv_tita_solar");
            var pot = ItemCatalog.Get("pot_heal");
            var food = ItemCatalog.Get("food_reactor_biscuit");
            var ore = ItemCatalog.Get("ore_iron");
            var seed = ItemCatalog.Get("seed_turnip");
            var backpack = ItemCatalog.Get("eq_backpack_t1");
            Assert.IsNotNull(armorT1);
            Assert.IsNotNull(armorT4);
            Assert.IsNotNull(pot);
            Assert.IsNotNull(food);
            Assert.IsNotNull(ore);
            Assert.IsNotNull(seed);
            Assert.IsNotNull(backpack);

            // Null / não-equipáveis / Mochila -> ItemComparisonType.None
            Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(null, unit));
            Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT1, null));
            Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(pot, unit));
            Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(food, unit));
            Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(ore, unit));
            Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(seed, unit));
            Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(backpack, unit));

            // Slot vazio com atributos positivos -> Better
            Assert.AreEqual(ItemComparisonType.Better, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT1, unit));
            Assert.AreEqual(ItemStatComparisonDirection.Upgrade, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(armorT1, unit));

            // T1 equipada: T4 -> Better, T1 (igual) -> Equal (mas seta clássica segue Neutral)
            Assert.IsTrue(inv.AddItem(armorT1.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT1.Id, inv, out _));
            Assert.AreEqual(ItemComparisonType.Better, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT4, unit));
            Assert.AreEqual(ItemComparisonType.Equal, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT1, unit));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(armorT1, unit));

            var repEqT1 = ItemHoverComparisonEngine.BuildComparison(armorT1, unit);
            Assert.IsNotNull(repEqT1);
            Assert.AreEqual(ItemComparisonType.Equal, repEqT1.ComparisonType);
            Assert.IsTrue(repEqT1.IsExactStatMatch);

            // T4 equipada: T1 -> Worse, T4 (igual) -> Equal (mas seta clássica segue Neutral)
            Assert.IsTrue(inv.AddItem(armorT4.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT4.Id, inv, out _));
            Assert.AreEqual(ItemComparisonType.Worse, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT1, unit));
            Assert.AreEqual(ItemComparisonType.Equal, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT4, unit));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(armorT4, unit));

            var repDown = ItemHoverComparisonEngine.BuildComparison(armorT1, unit);
            Assert.IsNotNull(repDown);
            Assert.AreEqual(ItemComparisonType.Worse, repDown.ComparisonType);
            Assert.IsFalse(repDown.IsExactStatMatch);
        }

        [Test]
        public void InventoryComparisonType_ForcedWeaponSlotAndBalancedTradeoff_WorkCleanly()
        {
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            var inv = new InventorySystem { MaxWeight = 500f };
            var swordIron = ItemCatalog.Get("eq_sword_iron");
            var plasmaBlade = ItemCatalog.Get("eq_plasmablade");
            Assert.IsNotNull(swordIron);
            Assert.IsNotNull(plasmaBlade);

            Assert.IsTrue(inv.AddItem(swordIron.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, swordIron.Id, EquipmentSlot.Weapon, inv, out _));

            // Comparação explícita contra Mão Principal (Weapon)
            Assert.AreEqual(ItemComparisonType.Better,
                ItemHoverComparisonEngine.ResolveInventoryComparisonType(plasmaBlade, unit, EquipmentSlot.Weapon));
            Assert.AreEqual(ItemComparisonType.Equal,
                ItemHoverComparisonEngine.ResolveInventoryComparisonType(swordIron, unit, EquipmentSlot.Weapon));

            // Item sintético com troca tática balanceada (+10 MAG / -10 ATQ => NetScoreDelta == 0)
            var balancedStaff = new ItemDefinition
            {
                Id = "syn_test_balanced_weapon",
                Name = "Cajado Tático Equivalente",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Weapon,
                IsTwoHanded = true,
                BonusAtk = 0,
                BonusMag = swordIron.BonusAtk
            };
            var repBalanced = ItemHoverComparisonEngine.BuildComparison(balancedStaff, unit, 1, EquipmentSlot.Weapon);
            Assert.IsNotNull(repBalanced);
            Assert.AreEqual(ItemComparisonVerdict.Sidegrade, repBalanced.Verdict);
            Assert.AreEqual(ItemComparisonType.Equal, repBalanced.ComparisonType);
            Assert.IsFalse(repBalanced.IsExactStatMatch);
            Assert.AreEqual(ItemComparisonType.Equal,
                ItemHoverComparisonEngine.ResolveInventoryComparisonType(balancedStaff, unit, EquipmentSlot.Weapon));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral,
                ItemHoverComparisonEngine.ResolveInventoryArrowDirection(balancedStaff, unit, EquipmentSlot.Weapon));

            // Troca para Lâmina de Plasma na Mão Principal: Espada de Liga Orbital passa a ser Worse
            Assert.IsTrue(inv.AddItem(plasmaBlade.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, plasmaBlade.Id, EquipmentSlot.Weapon, inv, out _));
            Assert.AreEqual(ItemComparisonType.Worse,
                ItemHoverComparisonEngine.ResolveInventoryComparisonType(swordIron, unit, EquipmentSlot.Weapon));
        }
    }
}
