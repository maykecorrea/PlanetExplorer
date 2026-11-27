using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class BlacksmithBuybackAndMotherShipTests
    {
        [Test]
        public void Blacksmith_WeaponEnchant_0To11_SameTierXp_6Runes_Costs3xPerTier_AndPlus11RegressesToPlus9()
        {
            var state = new WeaponEnchantProgressState();
            var inv = new InventorySystem(500f) { Gold = 1000000 };
            int metals = 50000;
            int minerals = 50000;

            // T1 arma principal e T1 arma secundária (mesma Tier!) + T2 arma diferente (deve bloquear!)
            string mainWpn = "w2m_t1_machado_orbital";
            string sacT1 = "w2r_t1_arco_composto";
            string sacT2 = "w2r_t2_cajado_eter";
            Assert.IsTrue(inv.AddItem(sacT1, 2));
            Assert.IsTrue(inv.AddItem(sacT2, 1));

            // Bloqueia sacrifício de Tier diferente!
            var wrongTier = BlacksmithEnchantAndDismantleSystem.FeedSacrificeWeaponXp(state, inv, mainWpn, sacT2, 1);
            Assert.IsFalse(wrongTier.Ok, "Não pode sacrificar arma T2 para alimentar arma T1.");

            // Alimenta 2 armas T1 (200 XP) -> enche barra do +0 -> +1
            var fed = BlacksmithEnchantAndDismantleSystem.FeedSacrificeWeaponXp(state, inv, mainWpn, sacT1, 2);
            Assert.IsTrue(fed.Ok, fed.Message);
            Assert.AreEqual(200, fed.CurrentXp);

            // Evolui para +1 (100%)
            var up1 = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(state, inv, ref metals, ref minerals, mainWpn, new System.Random(1), forcedSuccessRoll: 0.1);
            Assert.IsTrue(up1.Ok, up1.Message);
            Assert.AreEqual(1, up1.NewLevel);
            Assert.AreEqual(0, up1.UnlockedRuneSlots);

            // Alimenta 4 armas T1 (400 XP) -> +2 libera 1ª Runa (100%)!
            Assert.IsTrue(inv.AddItem(sacT1, 4));
            BlacksmithEnchantAndDismantleSystem.FeedSacrificeWeaponXp(state, inv, mainWpn, sacT1, 4);
            var up2 = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(state, inv, ref metals, ref minerals, mainWpn, new System.Random(1), forcedSuccessRoll: 0.1);
            Assert.IsTrue(up2.Ok);
            Assert.AreEqual(2, up2.NewLevel);
            Assert.AreEqual(1, up2.UnlockedRuneSlots, "+2 deve liberar a 1ª Runa.");

            // Confere marcos das 6 Runas: +2, +4, +6, +8, +10, +11
            Assert.AreEqual(2, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(4));
            Assert.AreEqual(3, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(6));
            Assert.AreEqual(4, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(8));
            Assert.AreEqual(5, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(10));
            Assert.AreEqual(6, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(11));

            // Confere escala >= 3x por Tier nos custos (Soberanos, Metais, Minerais)
            var cT1 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost("w2m_t1_machado_orbital", 0);
            var cT2 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost("w2r_t2_cajado_eter", 0);
            Assert.GreaterOrEqual(cT2.SovereignCost, cT1.SovereignCost * 3);
            Assert.GreaterOrEqual(cT2.MetalCost, cT1.MetalCost * 3);
            Assert.GreaterOrEqual(cT2.MineralCost, cT1.MineralCost * 3);

            // Testa falha crítica no +10 -> +11 (5% sucesso, 1,0% regressão VOLTA PRO +9!)
            var rec = state.GetOrCreate(mainWpn);
            rec.EnhanceLevel = 10;
            rec.CurrentXp = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(mainWpn, 10).XpRequired;

            var critFail = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                state, inv, ref metals, ref minerals, mainWpn, new System.Random(1),
                forcedSuccessRoll: 0.50,     // falha (> 0.05)
                forcedRegressionRoll: 0.005  // dispara regressão (< 0.01)
            );
            Assert.IsFalse(critFail.Ok);
            Assert.AreEqual(BlacksmithUpgradeOutcomeKind.FailedRegressed, critFail.Outcome);
            Assert.AreEqual(9, critFail.NewLevel, "Regressão crítica no +10->+11 deve voltar exatamente para +9!");
        }

        [Test]
        public void Blacksmith_Dismantle_ChargesGrowingSovereigns_AndYieldsMetalsAndMinerals()
        {
            var inv = new InventorySystem(200f) { Gold = 5000 };
            int metals = 0;
            int minerals = 0;

            inv.AddItem("eq_t1_hv_bastiao", 1);
            inv.AddItem("eq_t2_hv_colosso", 1);

            var p1 = BlacksmithEnchantAndDismantleSystem.GetDismantlePreview("eq_t1_hv_bastiao");
            var p2 = BlacksmithEnchantAndDismantleSystem.GetDismantlePreview("eq_t2_hv_colosso");
            Assert.AreEqual(p1.SovereignFee * 3, p2.SovereignFee, "Taxa de desmontagem deve escalar 3x por Tier.");

            Assert.IsTrue(BlacksmithEnchantAndDismantleSystem.TryDismantleEquipment(inv, ref metals, ref minerals, "eq_t1_hv_bastiao", out _, out _));
            Assert.AreEqual(3, metals);
            Assert.AreEqual(2, minerals);
            Assert.AreEqual(5000 - 60, inv.Gold);
        }

        [Test]
        public void DwarfMerchant_BuyBack_CostsPlus5Percent_AndClearsWhenLeavingShip()
        {
            var session = new GameSession();
            session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
            session.EnterMotherShipDeck(MotherShipDeckLevel.Level2_EngineRoom);

            session.Inventory.Gold = 500;
            session.Inventory.AddItem("pot_heal_high", 1); // BasePrice = 160 -> venda 25% = 40 -> BuyBack +5% = 42!

            Assert.IsTrue(session.TrySellToKoorDwarf("pot_heal_high", 1).Ok);
            Assert.AreEqual(540, session.Inventory.Gold);
            Assert.AreEqual(1, session.KoorDwarfMerchant.BuybackItems.Count);
            Assert.AreEqual(42, session.KoorDwarfMerchant.BuybackItems[0].BuybackUnitSovereigns, "Buy Back deve custar +5% sobre o valor recebido (40 -> 42).");

            // Recompra ainda na Nave funciona!
            Assert.IsTrue(session.TryBuybackFromKoorDwarf(0, 1).Ok);
            Assert.AreEqual(540 - 42, session.Inventory.Gold);
            Assert.AreEqual(1, session.Inventory.GetCount("pot_heal_high"));

            // Vende de novo e sai da Nave -> Buy Back ZERA!
            Assert.IsTrue(session.TrySellToKoorDwarf("pot_heal_high", 1).Ok);
            Assert.AreEqual(1, session.KoorDwarfMerchant.BuybackItems.Count);

            session.KoorDwarfMerchant.ClearBuybackOnLeaveShip();
            Assert.AreEqual(0, session.KoorDwarfMerchant.BuybackItems.Count, "Sair da Nave deve zerar completamente o Buy Back!");
        }

        [Test]
        public void MotherShip_3Levels_Sockets_AndAll11Ferreiro2DAnd3DAssets_ExistInResources()
        {
            var sockets = MotherShipInteriorGridData.GetAllSockets();
            Assert.GreaterOrEqual(sockets.Count, 16, "Nave-Mãe deve possuir todos os sockets dos 3 níveis.");
            Assert.IsTrue(sockets.Exists(s => s.SocketId == "Socket_L2_DwarfCounter3D" && s.RequiresDwarfRescued));
            Assert.IsTrue(sockets.Exists(s => s.SocketId == "Socket_L2_DwarfNpc3D" && s.RequiresDwarfRescued));
            Assert.IsTrue(sockets.Exists(s => s.SocketId == "Socket_L2_DwarfAnvil3D" && s.RequiresDwarfRescued));

            // 3D models reais do Balcão, Bigorna e Anão em Resources/Models/
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Ship/prop_dwarf_merchant_counter"), "FBX do Balcão 3D não encontrado!");
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Ship/prop_dwarf_blacksmith_anvil"), "FBX da Bigorna 3D não encontrado!");
            Assert.IsNotNull(Resources.Load<GameObject>("Models/KharDun/npc_koor_dwarf_merchant"), "FBX do Anão 3D não encontrado!");

            // Todas as 11 Artes 2D em Resources/Textures/UI/panels/
            string[] expected2D =
            {
                "npc_dwarf_blacksmith_portrait",
                "card_npc_merchant_shop",
                "card_npc_blacksmith_forge",
                "frame_shop_split_trade",
                "bg_blacksmith_forge_modal",
                "icon_anvil_hammer_forge",
                "icon_tab_buyback",
                "icon_tab_dismantle",
                "icon_resource_metal",
                "icon_resource_mineral",
                "icon_rune_socket_slot"
            };
            foreach (string nm in expected2D)
                Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/UI/panels/{nm}"), $"Arte 2D ausente em Resources: {nm}");
        }
    }
}
