using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class HeroEffectsTrayAndInventoryContextMenuTests
    {
        [Test]
        public void HeroStatusEffectsTray_DisplaysActivePotionsBuffsAndDebuffs_RightBesideHeroCard()
        {
            var canvasGo = new GameObject("HeroEffectsHudTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new GameSession(9201);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var hero = session.PlayerSquad[0];
                hero.CurrentHp = Mathf.Max(1, hero.MaxHp / 2);

                var hud = canvasGo.AddComponent<CompactSceneVitalsAndClassBarHud>();
                hud.Initialize(canvasGo.transform, session, showSkillSlots: false);

                Assert.IsNotNull(hud.StatusEffectsTray, "Bandeja de efeitos do herói deve existir no HUD.");
                Assert.AreEqual(0, hud.StatusEffectsTray.ActiveEffectCount, "Sem efeitos ativos no início.");

                // Aplica 1 poção de cura contínua, 1 buff e 1 debuff
                session.Inventory.AddItem("pot_heal", 2);
                Assert.IsTrue(ConsumableAndFoodRules.UseMedicalItem("pot_heal", hero, session.MedicalBackpack, session.Inventory, false, out _));
                hero.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 18f });
                hero.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 12f });

                hud.Refresh(session);

                Assert.AreEqual(2, hud.StatusEffectsTray.PositiveEffectCount, "Poção de vida + Buff Haste na linha positiva.");
                Assert.AreEqual(1, hud.StatusEffectsTray.NegativeEffectCount, "Debuff Poison na linha negativa.");
                Assert.AreEqual(HeroEffectKind.Potion, hud.StatusEffectsTray.ActivePositiveEffects[0].Kind);
                Assert.AreEqual(HeroEffectKind.Buff, hud.StatusEffectsTray.ActivePositiveEffects[1].Kind);
                Assert.AreEqual(HeroEffectKind.Debuff, hud.StatusEffectsTray.ActiveNegativeEffects[0].Kind);

                // Posição ancorada logo ABAIXO do cartão do herói, alinhada à esquerda (sem alterar largura do cartão)
                var cardRt = canvasGo.transform.Find("CompactHeroIdentityCard") as RectTransform;
                Assert.IsNotNull(cardRt);
                Assert.AreEqual(cardRt.anchoredPosition.x, hud.StatusEffectsTray.Root.anchoredPosition.x, 0.51f,
                    "Bandeja de efeitos alinhada à esquerda com o cartão do herói.");
                Assert.LessOrEqual(hud.StatusEffectsTray.Root.anchoredPosition.y,
                    cardRt.anchoredPosition.y - cardRt.sizeDelta.y + 0.01f,
                    "Bandeja de efeitos deve ficar logo abaixo do cartão do herói.");
                Assert.Greater(HudTopLeftLayout.BuffTrayReserved, 0f, "A party deve descer abaixo dos buffs.");
                Assert.GreaterOrEqual(HudTopLeftLayout.PartyTop, HudTopLeftLayout.BuffTrayTop + HudTopLeftLayout.BuffTrayReserved - 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void HeroStatusEffectsTray_InstantManaPotion_AppearsOnUse()
        {
            var canvasGo = new GameObject("HeroInstantPotCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new GameSession(9202);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var hero = session.PlayerSquad[0];
                hero.CurrentMp = 0;

                var tray = HeroStatusEffectsTray.Build(canvasGo.transform);
                tray.Refresh(hero);
                Assert.AreEqual(0, tray.ActiveEffectCount);

                session.Inventory.AddItem("pot_mana", 1);
                Assert.IsTrue(ConsumableAndFoodRules.UseMedicalItem("pot_mana", hero, session.MedicalBackpack, session.Inventory, false, out _));

                tray.Refresh(hero);
                Assert.AreEqual(1, tray.PositiveEffectCount, "Poção de Mana instantânea deve aparecer imediatamente ao usar.");
                Assert.AreEqual(HeroEffectKind.Potion, tray.ActivePositiveEffects[0].Kind);
                Assert.AreEqual("pot:pot_mana", tray.ActivePositiveEffects[0].Key);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void HeroStatusEffectsTray_FoodAndDrinkBuffs_ShowLiveRealTimeCountdowns_NeverCombates()
        {
            var canvasGo = new GameObject("HeroFoodCountdownCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new GameSession(9209);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var hero = session.PlayerSquad[0];

                session.Inventory.AddItem("food_atk_steak", 1);
                session.Inventory.AddItem("drink_cryo_mineral_tonic", 1);
                Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_atk_steak").Ok);
                Assert.IsTrue(session.DrinkBeverage(hero.UnitId, "drink_cryo_mineral_tonic").Ok);

                // Avança 18s de tempo real: 10:00 -> 09:42 e 15:00 -> 14:42
                session.Tick(18f);

                var tray = HeroStatusEffectsTray.Build(canvasGo.transform);
                tray.Refresh(hero);

                HeroActiveEffectViewData steakFx = null;
                HeroActiveEffectViewData cryoFx = null;
                for (int i = 0; i < tray.ActivePositiveEffects.Count; i++)
                {
                    var fx = tray.ActivePositiveEffects[i];
                    if (fx.Key == "food:food_atk_steak") steakFx = fx;
                    if (fx.Key == "drink:drink_cryo_mineral_tonic") cryoFx = fx;
                    StringAssert.DoesNotContain("combate", fx.FormatDetailedTimer().ToLowerInvariant());
                }

                Assert.IsNotNull(steakFx, "Buff de comida deve aparecer na bandeja.");
                Assert.IsNotNull(cryoFx, "Buff de bebida deve aparecer na bandeja.");
                Assert.AreEqual("09:42", steakFx.FormatBadgeTimer());
                Assert.AreEqual("Restante: 09:42", steakFx.FormatDetailedTimer());
                Assert.AreEqual("14:42", cryoFx.FormatBadgeTimer());
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void SplitCharacterModal_MovesWeightAndSovereignsWithIconsToHeader_AndDeletesBottomSelectionBar()
        {
            var holder = new GameObject("SplitInvHeaderTestHost");
            try
            {
                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var inv = new InventorySystem();
                inv.Gold = 736;
                inv.AddItem("pot_heal", 3);

                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, inventory: inv);
                modal.Open(CharacterModalTab.Inventory);

                var header = ui.Root.Q("character_modal_header");
                Assert.IsNotNull(header);
                Assert.AreEqual(DisplayStyle.None, header.style.display.value, "Cabeçalho superior deve ficar oculto na aba INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_weight_chip"), "Peso deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_weight_icon"), "Peso deve ter ícone vetorial procedural.");
                Assert.IsNotNull(header.Q("header_sovereigns_chip"), "Soberanos deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_sovereigns_icon"), "Soberanos deve ter ícone real.");
                Assert.IsNotNull(header.Q("header_organic_chip"), "Orgânicos deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_minerals_chip"), "Minerais deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_minerals_icon"), "Minerais deve ter ícone real.");
                Assert.IsNotNull(header.Q("header_crystals_chip"), "Pó de Estrela deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_crystals_icon"), "Pó de Estrela deve ter ícone real.");

                var weightLbl = header.Q<Label>("header_weight_label");
                var coinsLbl = header.Q<Label>("header_sovereigns_label");
                var mineralsLbl = header.Q<Label>("header_minerals_label");
                var crystalsLbl = header.Q<Label>("header_crystals_label");
                StringAssert.Contains("kg", weightLbl.text);
                StringAssert.Contains("736", coinsLbl.text);
                StringAssert.Contains("SOB", coinsLbl.text);
                StringAssert.Contains("Minerais", mineralsLbl.text);
                StringAssert.Contains("Pó de Estrela", crystalsLbl.text);
                StringAssert.DoesNotContain("Cristais", crystalsLbl.text);

                // Confirma que a antiga barra inferior ("Selecionado: ... [USAR] [DESMARCAR]") foi removida
                foreach (var btn in ui.Root.Query<Button>().ToList())
                    Assert.AreNotEqual("DESMARCAR", btn.text, "Barra inferior antiga com botão DESMARCAR deve ter sido removida.");

                // Grade preenche área útil inteira no Full Screen
                Vector2 cellSize = InventorySidebarLayout.FullScreenCellSizeFor(1920f, 1080f);
                Assert.GreaterOrEqual(cellSize.x, 80f, "Células do inventário devem preencher amplamente a largura disponível em 1080p.");
                Assert.GreaterOrEqual(cellSize.y, 80f, "Células do inventário devem preencher amplamente a altura disponível em 1080p.");

                modal.SelectTab(CharacterModalTab.Equipment);
                Assert.AreEqual(DisplayStyle.Flex, header.style.display.value, "Cabeçalho superior deve permanecer visível nas demais abas (ex.: EQUIP.).");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void SplitCharacterModal_RightClickContextMenu_OffersUseQuickUseDiscard_AndPinsToSideDock()
        {
            var holder = new GameObject("SplitInvContextMenuTestHost");
            var dockCanvas = new GameObject("SideDockCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new GameSession(9203);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                session.Inventory.AddItem("pot_fury_t1", 2);
                session.Inventory.AddItem("ore_crystal", 2);

                var dock = HudSideItemsDock.Build(dockCanvas.transform, null, session);

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.Open(CharacterModalTab.Inventory);

                var placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "pot_fury_t1");
                Assert.IsNotNull(placement);
                var crystalPlacement = session.Inventory.GridPlacements.Find(p => p.ItemId == "ore_crystal");
                Assert.IsNotNull(crystalPlacement);

                modal.OpenItemContextMenuForPlacement(placement, new Vector2(400f, 300f));
                Assert.IsTrue(modal.IsItemContextMenuOpen);

                var menu = modal.ItemContextMenuElement;
                Assert.IsNotNull(menu);
                Assert.IsNotNull(menu.Q("ctx_item_image_box"), "Modal detalhado deve exibir moldura grande da imagem do produto.");
                Assert.IsNotNull(menu.Q("ctx_item_details"), "Modal detalhado deve exibir bloco completo do que o item faz.");
                Assert.IsNotNull(menu.Q("ctx_actions_list"), "Modal detalhado deve exibir os 3 botões em lista vertical abaixo.");
                var useBtn = menu.Q<Button>("ctx_btn_use");
                var quickBtn = menu.Q<Button>("ctx_btn_quick_use");
                var discardBtn = menu.Q<Button>("ctx_btn_discard");
                Assert.IsNotNull(useBtn, "1º Utilizar deve existir para item utilizável.");
                Assert.IsNotNull(quickBtn, "2º Uso Rápido deve existir para item utilizável.");
                Assert.IsNotNull(discardBtn, "3º Descartar deve existir para item utilizável.");
                StringAssert.Contains("Utilizar", CosmicUi.ButtonText(useBtn));
                StringAssert.Contains("Uso Rápido", CosmicUi.ButtonText(quickBtn));
                StringAssert.Contains("Descartar", CosmicUi.ButtonText(discardBtn));

                // Duplo-clique em item não-equipamento e não-poção (material) continua abrindo o modal detalhado sem consumir
                modal.CloseItemContextMenu();
                int crystalBeforeDbl = session.Inventory.GetCount("ore_crystal");
                Assert.IsTrue(modal.HandleBagItemDoubleClick(crystalPlacement, new Vector2(420f, 320f)));
                Assert.IsTrue(modal.IsItemContextMenuOpen, "Duplo-clique em material não-poção deve abrir o modal detalhado.");
                Assert.AreEqual(crystalBeforeDbl, session.Inventory.GetCount("ore_crystal"), "Duplo-clique em material não deve consumir o item.");

                // Hover em equipamento exibe o card AAA de comparação em 2 colunas sem atributos duplicados
                var armorDef = ItemCatalog.Get("arm_heavy_t1");
                if (armorDef != null)
                {
                    modal.ShowHoverComparisonForItem(armorDef, 1, new Vector2(500f, 360f));
                    var tip = modal.HoverCompareTooltipElement;
                    Assert.IsNotNull(tip);
                    Assert.AreEqual(DisplayStyle.Flex, tip.style.display.value);
                    Assert.IsNotNull(tip.Q("hover_tooltip_art_col"), "Tooltip AAA deve exibir a arte GRANDE do equipamento na coluna lateral.");
                    Assert.IsNotNull(tip.Q("hover_tooltip_verdict_banner"), "Tooltip AAA deve exibir faixa de veredito tático.");
                    var statGrid = tip.Q("hover_tooltip_stat_grid");
                    Assert.IsNotNull(statGrid, "Tooltip AAA deve exibir grade de atributos em 2 colunas.");
                    Assert.AreEqual(FlexDirection.Row, statGrid.style.flexDirection.value);

                    // Garante zero atributos duplicados entre as duas colunas
                    var seenStats = new HashSet<string>();
                    foreach (var lbl in statGrid.Query<Label>().ToList())
                    {
                        if (string.IsNullOrEmpty(lbl.text) || !lbl.text.Contains(":")) continue;
                        string key = lbl.text.Split(':')[0].Trim();
                        Assert.IsTrue(seenStats.Add(key), $"Atributo '{key}' não deve aparecer duplicado nas colunas do tooltip.");
                    }
                }

                // Uso Rápido anexa o item ao menu lateral do HUD
                Assert.IsTrue(modal.AttachItemToQuickUseMenu("pot_fury_t1", out string qMsg), qMsg);
                bool foundInDock = false;
                for (int i = 0; i < HudRightRailStyle.DockSlotCount; i++)
                    if (dock.ItemAt(i) == "pot_fury_t1") foundInDock = true;
                Assert.IsTrue(foundInDock, "Poção anexada via Uso Rápido deve ficar no HudSideItemsDock.");

                // Descartar remove 1 unidade e atualiza peso
                int before = session.Inventory.GetCount("pot_fury_t1");
                Assert.IsTrue(modal.DiscardInventoryItem("pot_fury_t1", out _));
                Assert.AreEqual(before - 1, session.Inventory.GetCount("pot_fury_t1"));
            }
            finally
            {
                PotionActivationAlertModal.ResetForTests();
                Object.DestroyImmediate(dockCanvas);
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void SplitCharacterModal_InventoryAndConsumables_UseCosmicNeonFrameAndTwoColumnAaaCards()
        {
            var holder = new GameObject("SplitAaaLayoutTestHost");
            try
            {
                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var inv = new InventorySystem();
                inv.AddItem("pot_heal", 2);
                inv.AddItem("pot_arcane_t1", 2);
                inv.AddItem("pot_xp_boost", 1);

                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, inventory: inv);

                // Aba Inventário: moldura cósmica neon envolvendo toda a grade 10x8
                modal.Open(CharacterModalTab.Inventory);
                var invFrame = ui.Root.Q("inventory_cosmic_frame");
                Assert.IsNotNull(invFrame, "Grade do inventário deve ter moldura cósmica AAA.");
                Assert.IsNotNull(CosmicSkin.Get(invFrame), "Moldura do inventário deve usar pele CosmicSkin.");

                // 3ª Aba: Organização do Clã substituiu permanentemente a antiga aba ITENS/Consumíveis
                modal.SelectTab(CharacterModalTab.Clan);
                Assert.IsNotNull(ui.Root.Q("clan_organization_root"), "Aba CLÃ deve montar a raiz exclusiva clan_organization_root.");
                Assert.IsNotNull(ui.Root.Q("clan_hero_banner"), "Aba CLÃ deve renderizar o banner monumental do clã.");
                Assert.IsNotNull(ui.Root.Q("clan_subnav_bar"), "Aba CLÃ deve renderizar a barra de sub-navegação exclusiva.");
                Assert.IsNull(ui.Root.Q("consumables_hp_card"), "Antiga aba ITENS/Consumíveis deve estar removida.");
                Assert.IsNull(ui.Root.Q("consumables_cards_grid"), "Grade antiga de consumíveis deve estar removida.");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void SplitCharacterModal_WeaponContextMenu_ExposesCrystalDustLevelUp_AndHeaderShowsCrystalDust()
        {
            var holder = new GameObject("SplitCrystalDustWeaponTestHost");
            try
            {
                var session = new GameSession(9217);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                session.CrystalDust = 50;
                session.Inventory.AddItem("w2m_t1_machado_orbital", 1);

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.SetSession(session);
                modal.Open(CharacterModalTab.Inventory);

                var crystalsLbl = ui.Root.Q<Label>("header_crystals_label");
                Assert.IsNotNull(crystalsLbl);
                StringAssert.Contains("50", crystalsLbl.text);
                StringAssert.Contains("Pó de Estrela", crystalsLbl.text);
                StringAssert.DoesNotContain("Cristais", crystalsLbl.text);
                Assert.AreEqual("50 Star Dust", EnglishTextCatalog.Translate("50 Pó de Estrela"));

                var placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "w2m_t1_machado_orbital");
                Assert.IsNotNull(placement);
                modal.OpenItemContextMenuForPlacement(placement, new Vector2(400f, 300f));

                var menu = modal.ItemContextMenuElement;
                Assert.IsNotNull(menu);
                var dustBtn = menu.Q<Button>("ctx_btn_levelup_weapon_dust");
                Assert.IsNull(dustBtn, "Menu de contexto de arma não deve oferecer evolução direta fora da oficina do Anão.");
                var dwarfHint = menu.Q<Label>("ctx_hint_upgrade_dwarf_only");
                Assert.IsNotNull(dwarfHint, "Menu de contexto de arma deve exibir aviso de evolução exclusiva na oficina do Anão.");
            }
            finally
            {
                PotionActivationAlertModal.ResetForTests();
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void SplitCharacterModal_PotionDoubleClick_ActivatesWithModal_AndSecondDoubleClickShowsAlreadyActiveAlertWithoutConsuming()
        {
            var holder = new GameObject("SplitPotionDoubleClickBuffTestHost");
            try
            {
                PotionActivationAlertModal.ResetForTests();
                var session = new GameSession(9225);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var hero = session.PlayerSquad[0];
                session.Inventory.AddItem("pot_fury_t1", 2);
                session.Inventory.AddItem("pot_fury_t2", 1);

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: hero, inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.SetSession(session);
                modal.Open(CharacterModalTab.Inventory);

                var furyT1Placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "pot_fury_t1");
                var furyT2Placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "pot_fury_t2");
                Assert.IsNotNull(furyT1Placement);
                Assert.IsNotNull(furyT2Placement);

                // 1º duplo-clique em poção inativa: consome 1 unidade, ativa o buff e abre Modal de Poção Ativada (sem abrir menu de contexto)
                Assert.IsTrue(modal.HandleBagItemDoubleClick(furyT1Placement, new Vector2(420f, 320f)));
                Assert.IsFalse(modal.IsItemContextMenuOpen, "Duplo-clique em poção deve usar direto sem abrir menu de contexto.");
                Assert.AreEqual(1, session.Inventory.GetCount("pot_fury_t1"), "1º duplo-clique deve consumir exatamente 1 poção.");
                Assert.IsTrue(PotionBuffSystem.TryGetActiveSameTypeBuff(hero, "pot_fury_t1", out var activeBuff));
                Assert.IsNotNull(activeBuff);
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen, "Modal AAA de Poção Ativada deve abrir imediatamente.");
                Assert.AreEqual(PotionAlertStatus.Activated, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
                Assert.AreEqual(1, PotionActivationAlertModal.ActiveInstance.ActivePayload.RemainingQuantity);

                // ESC/Cancel dispensa apenas o modal da poção mantendo a Ficha aberta
                Assert.IsTrue(modal.TryConsumeCancelForSubModal());
                Assert.IsFalse(PotionActivationAlertModal.IsAnyOpen);
                Assert.IsTrue(modal.IsOpen, "Dispensar o modal da poção não deve fechar a Ficha/Inventário atrás.");

                // 2º duplo-clique enquanto ativa: NÃO consome e abre Modal Alert avisando que já está ativa
                Assert.IsTrue(modal.HandleBagItemDoubleClick(furyT1Placement, new Vector2(420f, 320f)));
                Assert.AreEqual(1, session.Inventory.GetCount("pot_fury_t1"), "2º duplo-clique com poção ativa não pode consumir unidade.");
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen, "Modal Alert de Poção Já Ativa deve abrir.");
                Assert.AreEqual(PotionAlertStatus.AlreadyActive, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
                StringAssert.Contains("ATIV", PotionActivationAlertModal.ActiveInstance.ActivePayload.Title.ToUpperInvariant());

                PotionActivationAlertModal.DismissIfOpen();

                // Duplo-clique em outra poção da MESMA categoria (T2) enquanto T1 ativa também bloqueia sem consumir e abre Alert
                Assert.IsTrue(modal.HandleBagItemDoubleClick(furyT2Placement, new Vector2(460f, 320f)));
                Assert.AreEqual(1, session.Inventory.GetCount("pot_fury_t2"), "Poção da mesma categoria não pode ser consumida enquanto T1 estiver ativa.");
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual(PotionAlertStatus.AlreadyActive, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
            }
            finally
            {
                PotionActivationAlertModal.ResetForTests();
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void SplitCharacterModal_ManaPotionDoubleClick_ActivatesAndBlocksDuplicateEvenWhenMpFull_AndTooltipReflectsState()
        {
            var holder = new GameObject("SplitPotionDoubleClickManaTestHost");
            try
            {
                PotionActivationAlertModal.ResetForTests();
                var session = new GameSession(9226);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var hero = session.PlayerSquad[0];
                hero.CurrentHp = hero.MaxHp;
                hero.CurrentMp = 0;

                session.Inventory.AddItem("pot_mana", 2);
                session.Inventory.AddItem("pot_heal", 2);

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: hero, inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.SetSession(session);
                modal.Open(CharacterModalTab.Inventory);

                var manaDef = ItemCatalog.Get("pot_mana");
                var manaPlacement = session.Inventory.GridPlacements.Find(p => p.ItemId == "pot_mana");
                var healPlacement = session.Inventory.GridPlacements.Find(p => p.ItemId == "pot_heal");
                Assert.IsNotNull(manaDef);
                Assert.IsNotNull(manaPlacement);
                Assert.IsNotNull(healPlacement);

                // Tooltip antes de ativar indica duplo-clique direto para usar poção
                modal.ShowHoverComparisonForItem(manaDef, 2, new Vector2(500f, 360f));
                var hintBefore = modal.HoverCompareTooltipElement.Q<Label>("hover_tooltip_action_hint");
                Assert.IsNotNull(hintBefore);
                StringAssert.Contains("2× para usar poção", hintBefore.text);

                // 1º duplo-clique em Poção de Mana: consome 1, ativa ManaRegen e abre Modal de Poção Ativada
                Assert.IsTrue(modal.HandleBagItemDoubleClick(manaPlacement, new Vector2(400f, 300f)));
                Assert.AreEqual(1, session.Inventory.GetCount("pot_mana"));
                Assert.IsTrue(PotionBuffSystem.TryGetActiveSameTypeBuff(hero, "pot_mana", out _));
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual(PotionAlertStatus.Activated, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
                PotionActivationAlertModal.DismissIfOpen();

                // Tooltip enquanto ativa já exibe aviso de poção ativa
                modal.ShowHoverComparisonForItem(manaDef, 1, new Vector2(500f, 360f));
                var hintActive = modal.HoverCompareTooltipElement.Q<Label>("hover_tooltip_action_hint");
                Assert.IsNotNull(hintActive);
                StringAssert.Contains("Poção já ativa", hintActive.text);

                // Mesmo com MP atingindo o máximo enquanto o efeito ManaRegen ainda está ativo, 2º duplo-clique abre Alert de "Já Ativa" (não "HP/MP no máximo")
                hero.CurrentMp = hero.MaxMp;
                Assert.IsTrue(modal.HandleBagItemDoubleClick(manaPlacement, new Vector2(400f, 300f)));
                Assert.AreEqual(1, session.Inventory.GetCount("pot_mana"), "Duplo-clique com ManaRegen ativo não deve consumir outra poção.");
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual(PotionAlertStatus.AlreadyActive, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
                PotionActivationAlertModal.DismissIfOpen();

                // Poção de Vida NÃO ativa com HP 100% cheio: não consome e exibe aviso Indisponível
                Assert.IsTrue(modal.HandleBagItemDoubleClick(healPlacement, new Vector2(440f, 300f)));
                Assert.AreEqual(2, session.Inventory.GetCount("pot_heal"), "Poção de Vida com HP 100% não deve ser consumida.");
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual(PotionAlertStatus.Unavailable, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
            }
            finally
            {
                PotionActivationAlertModal.ResetForTests();
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void SplitCharacterModal_FoodAndDrinkDoubleClick_ConsumesDirectlyWithModalAndUpdatesTooltip()
        {
            var holder = new GameObject("SplitFoodDrinkDoubleClickTestHost");
            try
            {
                PotionActivationAlertModal.ResetForTests();
                var session = new GameSession(9227);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var hero = session.PlayerSquad[0];
                SurvivalNeedsSystem.EnsureInitialized(hero);
                hero.CurrentHp = hero.MaxHp;
                hero.Hunger = 100f;
                hero.Thirst = 100f;

                session.Inventory.AddItem("food_atk_steak", 2);
                session.Inventory.AddItem("drink_koor_spiced_ale", 2);
                session.Inventory.AddItem("drink_purified_water", 2);

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: hero, inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.SetSession(session);
                modal.Open(CharacterModalTab.Inventory);

                var steakDef = ItemCatalog.Get("food_atk_steak");
                var aleDef = ItemCatalog.Get("drink_koor_spiced_ale");
                var steakPlacement = session.Inventory.GridPlacements.Find(p => p.ItemId == "food_atk_steak");
                var alePlacement = session.Inventory.GridPlacements.Find(p => p.ItemId == "drink_koor_spiced_ale");
                var waterPlacement = session.Inventory.GridPlacements.Find(p => p.ItemId == "drink_purified_water");

                Assert.IsNotNull(steakDef);
                Assert.IsNotNull(aleDef);
                Assert.IsNotNull(steakPlacement);
                Assert.IsNotNull(alePlacement);
                Assert.IsNotNull(waterPlacement);

                // Tooltip antes do consumo indica uso direto no 2× (comer / beber)
                modal.ShowHoverComparisonForItem(steakDef, 2, new Vector2(500f, 360f));
                var foodHintBefore = modal.HoverCompareTooltipElement.Q<Label>("hover_tooltip_action_hint");
                Assert.IsNotNull(foodHintBefore);
                StringAssert.Contains("2× para comer agora", foodHintBefore.text);

                modal.ShowHoverComparisonForItem(aleDef, 2, new Vector2(520f, 360f));
                var drinkHintBefore = modal.HoverCompareTooltipElement.Q<Label>("hover_tooltip_action_hint");
                Assert.IsNotNull(drinkHintBefore);
                StringAssert.Contains("2× para beber agora", drinkHintBefore.text);

                // 1º duplo-clique no Bife Tostado de Nabo Estelar: consome imediatamente 1 unidade e abre Modal AAA sem abrir menu de contexto
                Assert.IsTrue(modal.HandleBagItemDoubleClick(steakPlacement, new Vector2(400f, 300f)));
                Assert.AreEqual(1, session.Inventory.GetCount("food_atk_steak"), "Duplo-clique em comida deve consumir 1 unidade imediatamente.");
                Assert.IsTrue(ConsumableAndFoodRules.TryGetActiveSameFamilyFoodBuff(hero, "food_atk_steak", out _));
                Assert.IsFalse(modal.IsItemContextMenuOpen, "Duplo-clique em comida não deve abrir menu de contexto.");
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual(PotionAlertStatus.Activated, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
                PotionActivationAlertModal.DismissIfOpen();

                // Tooltip com alimento ativo mostra contador
                modal.ShowHoverComparisonForItem(steakDef, 1, new Vector2(500f, 360f));
                var foodHintActive = modal.HoverCompareTooltipElement.Q<Label>("hover_tooltip_action_hint");
                Assert.IsNotNull(foodHintActive);
                StringAssert.Contains("Alimento já ativo", foodHintActive.text);

                // 2º duplo-clique no mesmo alimento (satisfeito + buff ativo): NÃO consome e abre Alerta Já Ativo
                Assert.IsTrue(modal.HandleBagItemDoubleClick(steakPlacement, new Vector2(400f, 300f)));
                Assert.AreEqual(1, session.Inventory.GetCount("food_atk_steak"), "2º duplo-clique com alimento ativo e satisfeito não deve desperdiçar unidade.");
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual(PotionAlertStatus.AlreadyActive, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
                PotionActivationAlertModal.DismissIfOpen();

                // 1º duplo-clique em Bebida (Hidromel/Cerveja Especiada de Koor): consome 1 unidade imediatamente
                Assert.IsTrue(modal.HandleBagItemDoubleClick(alePlacement, new Vector2(440f, 300f)));
                Assert.AreEqual(1, session.Inventory.GetCount("drink_koor_spiced_ale"), "Duplo-clique em bebida deve consumir 1 unidade imediatamente.");
                Assert.IsTrue(ConsumableAndFoodRules.TryGetActiveSameFamilyFoodBuff(hero, "drink_koor_spiced_ale", out _));
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual(PotionAlertStatus.Activated, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
                PotionActivationAlertModal.DismissIfOpen();

                // 2º duplo-clique na mesma bebida com 100% sede e buff ativo: bloqueia sem consumir e abre AlreadyActive
                Assert.IsTrue(modal.HandleBagItemDoubleClick(alePlacement, new Vector2(440f, 300f)));
                Assert.AreEqual(1, session.Inventory.GetCount("drink_koor_spiced_ale"));
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual(PotionAlertStatus.AlreadyActive, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
                PotionActivationAlertModal.DismissIfOpen();

                // Água pura com 100% sede + Escudo de Hidratação já mais forte ativo: bloqueia sem desperdício (Unavailable)
                Assert.IsTrue(modal.HandleBagItemDoubleClick(waterPlacement, new Vector2(480f, 300f)));
                Assert.AreEqual(2, session.Inventory.GetCount("drink_purified_water"), "Água pura com sede 100% e escudo superior ativo não deve ser desperdiçada.");
                Assert.IsTrue(PotionActivationAlertModal.IsAnyOpen);
                Assert.AreEqual(PotionAlertStatus.Unavailable, PotionActivationAlertModal.ActiveInstance.ActivePayload.Status);
            }
            finally
            {
                PotionActivationAlertModal.ResetForTests();
                Object.DestroyImmediate(holder);
            }
        }
    }
}
