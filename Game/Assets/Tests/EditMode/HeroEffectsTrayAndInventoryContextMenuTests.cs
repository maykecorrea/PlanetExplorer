using System.Collections.Generic;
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

                // Posição ancorada logo à direita do cartão do herói (sem alterar largura do cartão)
                var cardRt = canvasGo.transform.Find("CompactHeroIdentityCard") as RectTransform;
                Assert.IsNotNull(cardRt);
                Assert.Greater(hud.StatusEffectsTray.Root.anchoredPosition.x,
                    cardRt.anchoredPosition.x + cardRt.sizeDelta.x,
                    "Bandeja de efeitos deve ficar imediatamente à direita do cartão do herói.");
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
                Assert.IsNotNull(header.Q("header_weight_chip"), "Peso deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_weight_icon"), "Peso deve ter ícone vetorial procedural.");
                Assert.IsNotNull(header.Q("header_sovereigns_chip"), "Soberanos deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_sovereigns_icon"), "Soberanos deve ter ícone real.");
                Assert.IsNotNull(header.Q("header_organic_chip"), "Orgânicos deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_minerals_chip"), "Minerais deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_minerals_icon"), "Minerais deve ter ícone real.");
                Assert.IsNotNull(header.Q("header_crystals_chip"), "Cristais deve estar no cabeçalho ao lado de FICHA / INVENTÁRIO.");
                Assert.IsNotNull(header.Q("header_crystals_icon"), "Cristais deve ter ícone real.");

                var weightLbl = header.Q<Label>("header_weight_label");
                var coinsLbl = header.Q<Label>("header_sovereigns_label");
                var mineralsLbl = header.Q<Label>("header_minerals_label");
                var crystalsLbl = header.Q<Label>("header_crystals_label");
                StringAssert.Contains("kg", weightLbl.text);
                StringAssert.Contains("736", coinsLbl.text);
                StringAssert.Contains("Soberanos", coinsLbl.text);
                StringAssert.Contains("Minerais", mineralsLbl.text);
                StringAssert.Contains("Cristais", crystalsLbl.text);

                // Confirma que a antiga barra inferior ("Selecionado: ... [USAR] [DESMARCAR]") foi removida
                foreach (var btn in ui.Root.Query<Button>().ToList())
                    Assert.AreNotEqual("DESMARCAR", btn.text, "Barra inferior antiga com botão DESMARCAR deve ter sido removida.");

                // Grade preenche área útil inteira no Full Screen
                Vector2 cellSize = InventorySidebarLayout.FullScreenCellSizeFor(1920f, 1080f);
                Assert.GreaterOrEqual(cellSize.x, 80f, "Células do inventário devem preencher amplamente a largura disponível em 1080p.");
                Assert.GreaterOrEqual(cellSize.y, 80f, "Células do inventário devem preencher amplamente a altura disponível em 1080p.");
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

                var dock = HudSideItemsDock.Build(dockCanvas.transform, null, session);

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.Open(CharacterModalTab.Inventory);

                var placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "pot_fury_t1");
                Assert.IsNotNull(placement);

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

                // Duplo-clique em item não-equipamento abre o modal detalhado (não consome silenciosamente)
                modal.CloseItemContextMenu();
                int countBeforeDbl = session.Inventory.GetCount("pot_fury_t1");
                Assert.IsTrue(modal.HandleBagItemDoubleClick(placement, new Vector2(420f, 320f)));
                Assert.IsTrue(modal.IsItemContextMenuOpen, "Duplo-clique em item não-equipamento deve abrir o modal detalhado.");
                Assert.AreEqual(countBeforeDbl, session.Inventory.GetCount("pot_fury_t1"), "Duplo-clique deve abrir o modal antes de consumir o item.");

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

                // Aba Itens / Consumíveis: vitais HP/MP + Mochila Médica + grade 2 colunas de cards cósmicos
                modal.SelectTab(CharacterModalTab.Consumables);
                Assert.IsNotNull(ui.Root.Q("consumables_hp_card"), "Card de HP com barra deve existir.");
                Assert.IsNotNull(ui.Root.Q("consumables_mp_card"), "Card de MP com barra deve existir.");
                Assert.IsNotNull(ui.Root.Q("consumables_backpack_card"), "Badge da Mochila Médica deve existir.");
                var grid = ui.Root.Q("consumables_cards_grid");
                Assert.IsNotNull(grid, "Grade 2 colunas de cards AAA deve existir.");
                Assert.AreEqual(FlexDirection.Row, grid.style.flexDirection.value);
                Assert.AreEqual(Wrap.Wrap, grid.style.flexWrap.value);
                Assert.GreaterOrEqual(grid.childCount, 3);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
