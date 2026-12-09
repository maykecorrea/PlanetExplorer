using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.UIElements;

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

        [Test]
        public void MotherShipNavigationRules_Deck2_CameraRelativeMovement_BlocksBlackVoid_AndSlidesAroundReactor()
        {
            var bounds = MotherShipInteriorGridData.GetNavBounds(MotherShipDeckLevel.Level2_EngineRoom);

            // Câmera do Deck 2 olha para -Z: W -> -Z (fundo), S -> +Z (frente), D -> -X (Anão à direita), A -> +X (Elevador à esquerda)
            Assert.IsTrue(MotherShipNavigationRules.ComputeCameraRelativePlanarDirection(0f, -1f, 1f, 0f, out float dxRight, out float dzRight));
            Assert.Less(dxRight, -0.95f, "Tecla D no Deck 2 deve mover para -X (lado direito da tela / Oficina do Anão).");
            Assert.Less(Mathf.Abs(dzRight), 0.05f);

            Assert.IsTrue(MotherShipNavigationRules.ComputeCameraRelativePlanarDirection(0f, -1f, 0f, 1f, out float dxFwd, out float dzFwd));
            Assert.Less(dzFwd, -0.95f, "Tecla W no Deck 2 deve mover para -Z (para dentro da sala / Reator).");
            Assert.Less(Mathf.Abs(dxFwd), 0.05f);

            // Não pode caminhar para o vazio preto atrás do Reator (Z < 0.50)
            Assert.IsFalse(bounds.IsWorldPointWalkable(0f, -1.5f, out _, MotherShipNavigationRules.DefaultAgentRadius),
                "Área atrás do Reator no Deck 2 (vazio preto) deve ser bloqueada.");

            // Deslizamento diagonal encostado na frente do Reator (Z ≈ 3.25) deve deslizar lateralmente sem travar!
            Assert.IsTrue(MotherShipNavigationRules.ComputeSmartSlideStep(
                bounds, 0.2f, 3.25f, -0.45f, -0.45f, MotherShipNavigationRules.DefaultAgentRadius,
                out float nextX, out float nextZ, out _),
                "Movimento diagonal contra a frente do Reator deve deslizar suavemente sem travar o herói.");
            Assert.Less(nextX, 0.2f, "Deslizamento deve progredir para -X conforme o input diagonal.");
            Assert.IsTrue(bounds.IsWorldPointWalkable(nextX, nextZ, out _, MotherShipNavigationRules.DefaultAgentRadius));

            // Clamp de altura impede o herói de subir no teto/turbinas via Raycast
            Assert.AreEqual(0.232f + MotherShipNavigationRules.MaxGroundSnapAboveNavY,
                MotherShipNavigationRules.ClampSampledFloorY(4.25f, 0.232f), 0.001f);
        }

        [Test]
        public void MotherShipNavigationRules_ResolveClickOnDwarfCounterOrNpc_ReturnsWalkableApproachPoint()
        {
            var bounds = MotherShipInteriorGridData.GetNavBounds(MotherShipDeckLevel.Level2_EngineRoom);

            // Clique direto em cima do Anão (-4.98, 8.55) ou do Balcão (-4.42, 8.55), que ficam fora de MinLocalX (-3.85)
            Assert.IsTrue(MotherShipNavigationRules.ResolveClickDestinationWalkable(
                bounds, -4.98f, 8.55f, MotherShipNavigationRules.DefaultAgentRadius,
                out float rx, out float rz, out _),
                "Clique no Anão deve resolver para um ponto caminhável bem diante do balcão.");

            Assert.IsTrue(bounds.IsWorldPointWalkable(rx, rz, out _, MotherShipNavigationRules.DefaultAgentRadius));
            Assert.LessOrEqual(Vector2.Distance(new Vector2(rx, rz), new Vector2(-2.85f, 7.45f)), 2.2f,
                "Ponto de aproximação do Anão deve ficar dentro do raio de interação da oficina.");
        }

        [Test]
        public void MotherShipRuntime_DwarfInteractionWorksEvenWithoutFooterPromptText()
        {
            var camGo = new GameObject("TestShipCam");
            var cam = camGo.AddComponent<Camera>();
            var ctrlGo = new GameObject("TestShipCtrl");
            var ctrl = ctrlGo.AddComponent<MotherShipInteriorRuntimeController>();
            ctrl.ShipCamera = cam;

            try
            {
                var session = new GameSession();
                session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level2_EngineRoom);

                ctrl.InitializeMotherShipRuntime(session, createHud: true);

                // Posiciona o herói em frente à oficina do Anão no Deck 2
                Assert.IsNotNull(ctrl.HeroTransform, "Herói deve estar instanciado na Nave-Mãe.");
                ctrl.HeroTransform.position = new Vector3(-2.90f, ctrl.CurrentHeroGroundY, 7.60f);

                // Regressão do bug crítico: com _promptText == null, a interação com O Anão DEVE funcionar e abrir o modal!
                bool interacted = ctrl.TryInteractNearestForTest();
                Assert.IsTrue(interacted, "Interação na Nave-Mãe não pode ser abortada quando _promptText é null.");
                Assert.AreEqual("Trigger_L2_DwarfShopAndForge", ctrl.ActiveNearestInteractableId);
                Assert.IsTrue(ctrl.IsDwarfWorkshopModalOpen, "Interagir com O Anão no Deck 2 deve abrir o DwarfMerchantAndBlacksmithModal.");

                // O Anão deve estar vivo (controlador ativo, olhando/animando e com VFX de forja na bigorna)
                Assert.IsNotNull(ctrl.LivingDwarf, "O Anão na Sala de Máquinas deve possuir DwarfBlacksmithLivingController ativo.");
                Assert.IsTrue(ctrl.LivingDwarf.IsAliveAndAnimating, "O Anão não pode ficar congelado como estátua.");
                Assert.IsTrue(ctrl.LivingDwarf.HasAnvilForgeVfx, "A bigorna do Anão deve ter faíscas e luz quente de forja.");
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.OfficialDwarfPortraitResourcePath),
                    "Retrato oficial do Anão da pasta FERREIRO deve carregar em Resources.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ctrlGo);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void UniversalShopLogic_FilterSearchSortMaxQtyAffinityAndSellJunk_WorksForEveryVendor()
        {
            var session = new GameSession();
            session.Inventory.Gold += 5000;
            var shop = session.KoorDwarfMerchant;

            // 1. Filtro por categoria e busca textual na compra (Caverna de Koor +50%)
            var buyAll = UniversalShopLogic.BuildRows(shop, session.Inventory, ShopModeTab.Buy, ShopCategoryFilter.All, ShopSortMode.Name, "");
            Assert.GreaterOrEqual(buyAll.Count, 2, "Loja do Anão deve expor pelo menos Poção de HP e Poção de Mana.");
            Assert.IsTrue(buyAll[0].HasPriceMarkup, "Na Caverna do Koor, itens de compra devem indicar markup para exibir preço riscado.");

            var searchMana = UniversalShopLogic.BuildRows(shop, session.Inventory, ShopModeTab.Buy, ShopCategoryFilter.Consumables, ShopSortMode.PriceDesc, "Mana");
            Assert.AreEqual(1, searchMana.Count, "Busca por 'Mana' deve filtrar exatamente a poção de mana.");
            Assert.AreEqual("pot_mana", searchMana[0].ItemId);

            // 2. Quantidade MÁX respeita estoque restante (5/5) e ouro disponível
            int maxQty = UniversalShopLogic.ComputeMaxActionQuantity(searchMana[0], session.Inventory);
            Assert.AreEqual(5, maxQty, "MÁX deve respeitar o estoque limitado de 5/5 na caverna.");

            // 3. Afinidade do Mercador evolui com compras/vendas e aplica desconto de 5% no Nível 2
            Assert.AreEqual(1, shop.AffinityLevel);
            Assert.AreEqual(0, shop.AffinityDiscountPercent);
            shop.RecordTradeAffinity(2000); // 0,05 XP por Soberano gasto: Nv. 2 = 100 XP (≈2.000 Sob. em compras)
            Assert.GreaterOrEqual(shop.AffinityLevel, 2, "Gastar ~2.000 Soberanos em compras deve subir a Afinidade do Mercador para Nv. 2+.");
            Assert.GreaterOrEqual(shop.AffinityDiscountPercent, 5, "Afinidade Nv. 2 deve conceder pelo menos 5% de desconto.");
            int discountedHpPrice = shop.GetBuyPrice("pot_heal");
            Assert.Less(discountedHpPrice, 53, "Desconto de afinidade deve reduzir o preço efetivo abaixo dos 53 Sob. iniciais.");

            // 4. VENDER SUCATA vende equipamentos Normais/sucata sem jamais tocar em poções de cura!
            session.Inventory.AddItem("pot_heal", 2);
            session.Inventory.AddItem("w2m_t1_machado_orbital", 1);
            int potBefore = session.Inventory.GetCount("pot_heal");
            int goldBefore = session.Inventory.Gold;

            bool soldJunk = UniversalShopLogic.TrySellAllJunk(shop, session.Inventory, out int soldCount, out int earned, out string junkMsg);
            Assert.IsTrue(soldJunk, $"TrySellAllJunk deveria vender equipamento Normal sobrando: {junkMsg}");
            Assert.GreaterOrEqual(soldCount, 1);
            Assert.Greater(earned, 0);
            Assert.Greater(session.Inventory.Gold, goldBefore);
            Assert.AreEqual(potBefore, session.Inventory.GetCount("pot_heal"), "VENDER SUCATA nunca pode vender poções consumíveis!");
        }

        [Test]
        public void KoorDwarfShopPanel_UniversalShop_OpensAndClosesCleanly()
        {
            var go = new GameObject("TestKoorUniversalShop");
            try
            {
                var panel = go.AddComponent<PlanetDiscover.Presentation.UI.KoorDwarfShopPanel>();
                Assert.IsFalse(panel.IsOpen);
                Assert.IsFalse(panel.IsVisibleOrClosing);

                var session = new GameSession();
                bool closedCalled = false;
                panel.Open(session, () => closedCalled = true);
                Assert.IsTrue(panel.IsOpen);

                panel.Close();
                Assert.IsFalse(panel.IsOpen);
                Assert.IsTrue(closedCalled, "Callback onClosed deve disparar ao fechar a loja.");

                // Verifica integridade dos assets oficiais Google Flow instalados para a Loja Universal AAA
                var theme = PlanetDiscover.Presentation.UI.UniversalShopThemeSpec.CreateKoorCavernDwarf();
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.BackdropResourcePath), "shop_bg_dwarf_workshop deve carregar em Resources.");
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.PerimeterFrameResourcePath), "shop_frame_perimeter deve carregar em Resources.");
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.PortraitRingResourcePath), "shop_frame_portrait_ring deve carregar em Resources.");
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.ItemCardSelectedPath), "shop_item_card_selected deve carregar em Resources.");
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.ActionButtonChamferPath), "shop_btn_action_chamfer deve carregar em Resources.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BlacksmithForgeUpgradeButton_ExecutesUpgrade_ReportsMissingReason_AndHasNoTofuGlyphs()
        {
            var go = new GameObject("TestBlacksmithForgeModal");
            try
            {
                var ui = go.AddComponent<PlanetDiscover.Presentation.UI.UIThemeAndPanelManager>();
                var fb = go.AddComponent<PlanetDiscover.Presentation.UI.CombatFloatingFeedbackController>();
                fb.Initialize(ui);
                var modal = go.AddComponent<PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal>();

                var session = new GameSession();
                session.KoorDwarfMerchant.RelocateToShipEngineRoomAsBitterSurvivor();
                session.Inventory.Gold = 50000;
                session.ResourceMine.Metals = 500;
                session.ResourceMine.Minerals = 500;
                session.Inventory.AddItem("w2m_t1_machado_orbital", 1);
                if (session.PlayerSquad.Count > 0)
                    session.PlayerSquad[0].EquippedWeaponId = "w2m_t1_machado_orbital";

                modal.Initialize(ui, session, fb);
                modal.Open(PlanetDiscover.Presentation.UI.DwarfModalView.BlacksmithForge);

                // Sem XP ainda: clicar em Forjar Upgrade informa claramente o motivo no status inline
                var failRes = modal.ExecuteForgeEnhance();
                Assert.IsNotNull(failRes);
                Assert.IsFalse(failRes.Ok);
                StringAssert.Contains("XP insuficiente", modal.LastForgeStatusMessage);

                // Alimenta XP cheio e executa o upgrade mesmo com Anão sobrevivente solo (IsPresentInShipEngineRoom == true)
                var cost = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost("w2m_t1_machado_orbital", 0);
                session.WeaponEnchants.GetOrCreate("w2m_t1_machado_orbital").CurrentXp = cost.XpRequired;

                var okRes = modal.ExecuteForgeEnhance();
                Assert.IsNotNull(okRes);
                Assert.IsTrue(okRes.Ok, okRes.Message);
                Assert.AreEqual(1, session.WeaponEnchants.GetEnhanceLevel("w2m_t1_machado_orbital"));

                // Verifica botão real com classe Tailwind e zero glifos ⚒/⚡ nos botões
                var upgradeBtn = ui.Root.Q<UnityEngine.UIElements.Button>("btn_forge_upgrade");
                Assert.IsNotNull(upgradeBtn, "Botão FORJAR UPGRADE deve ser um Button real.");
                Assert.IsTrue(upgradeBtn.ClassListContains("pd-tw-btn"));
                foreach (var lbl in upgradeBtn.Query<UnityEngine.UIElements.Label>().ToList())
                {
                    StringAssert.DoesNotContain("⚒", lbl.text);
                    StringAssert.DoesNotContain("⚡", lbl.text);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HudUiKit_AddFrame_IgnoresParentLayoutGroup_SoSkillTooltipModalNeverCollapses()
        {
            var go = new GameObject("TestTooltipLayoutModal", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup));
            try
            {
                var frame = PlanetDiscover.Presentation.UI.HudUiKit.AddFrame(go.transform, PlanetDiscover.Presentation.UI.HudUiKit.TexDeityGold);
                Assert.IsNotNull(frame);
                var le = frame.GetComponent<UnityEngine.UI.LayoutElement>();
                Assert.IsNotNull(le, "FrameArt precisa de LayoutElement para não ser esmagado por VerticalLayoutGroup.");
                Assert.IsTrue(le.ignoreLayout, "FrameArt deve ignorar o layout do pai para preencher 100% do modal.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UniversalNpcShopView_InspectorResponsiveLayout_ExpandsArtForShortItems_AndCompactsForDenseText()
        {
            // Item curto como Poção do Esquecimento em painel 360x480: modo vitrine ocupando o espaço vazio
            var shortSpec = PlanetDiscover.Presentation.UI.UniversalNpcShopView.ComputeInspectorResponsiveLayout(
                availWidth: 360f, availHeight: 480f, effectLineCount: 0, descriptionLength: 112);
            Assert.IsTrue(shortSpec.UseShowcaseLayout, "Item com pouco texto deve usar vitrine ampla sem espaço morto.");
            Assert.GreaterOrEqual(shortSpec.ArtSize, 180f, "Arte deve expandir para preencher o espaço livre do inspetor.");
            Assert.GreaterOrEqual(shortSpec.DescFontSize, 14.5f, "Texto curto deve usar fonte mais generosa.");

            // Item denso (6 linhas de atributos + descrição longa): adapta automaticamente para modo compacto
            var denseSpec = PlanetDiscover.Presentation.UI.UniversalNpcShopView.ComputeInspectorResponsiveLayout(
                availWidth: 360f, availHeight: 480f, effectLineCount: 6, descriptionLength: 380);
            Assert.IsFalse(denseSpec.UseShowcaseLayout, "Item com muito texto e muitos atributos deve compactar o cabeçalho.");
            Assert.LessOrEqual(denseSpec.ArtSize, 108f);
            Assert.LessOrEqual(denseSpec.DescFontSize, 13f);

            // Tela reduzida verticalmente: também adapta automaticamente para compacto
            var smallScreenSpec = PlanetDiscover.Presentation.UI.UniversalNpcShopView.ComputeInspectorResponsiveLayout(
                availWidth: 300f, availHeight: 270f, effectLineCount: 2, descriptionLength: 140);
            Assert.IsFalse(smallScreenSpec.UseShowcaseLayout, "Resolução baixa deve adaptar automaticamente para o modo compacto.");
        }
    }
}
