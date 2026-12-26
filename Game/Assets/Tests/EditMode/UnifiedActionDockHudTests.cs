using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class UnifiedActionDockHudTests
    {
        [Test]
        public void ActionDockTextures_ExistAndLoadInResources()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>(HudUiKit.TexActionSlotSkill),
                "Moldura galáctica hud_action_slot_skill.png deve existir em Resources/Textures/UI/Hud/ActionDock/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(HudUiKit.TexActionSlotPotion),
                "Moldura galáctica hud_action_slot_potion.png deve existir em Resources/Textures/UI/Hud/ActionDock/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(HudUiKit.TexActionDockShelf),
                "Prateleira galáctica hud_action_dock_shelf.png deve existir em Resources/Textures/UI/Hud/ActionDock/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(HudUiKit.TexVitalHexHpFrame), "hud_vital_hex_hp_frame.png deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(HudUiKit.TexVitalHexMpFrame), "hud_vital_hex_mp_frame.png deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(HudUiKit.TexActionDockTrapezoid), "hud_action_dock_trapezoid.png deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(HudUiKit.TexActionCollapseWing), "hud_action_collapse_wing.png deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(HudUiKit.TexAutoAttackBridge), "hud_auto_attack_bridge.png deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(HudUiKit.TexExpCenterClasp), "hud_exp_center_clasp.png deve existir.");
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/UI/UI_CosmicVitalHexPlasma"), "UI_CosmicVitalHexPlasma.shader deve existir.");
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/UI/UI_CosmicLightningRift"), "UI_CosmicLightningRift.shader deve existir.");
        }

        [Test]
        public void UnifiedActionDock_MountsSkillsBelow_PotionsAbove_DiamondCrest_AndTwinMedallions()
        {
            var canvasGo = new GameObject("UnifiedActionDockTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var canvasRt = (RectTransform)canvasGo.transform;
                canvasRt.sizeDelta = new Vector2(1920f, 1080f);

                var session = new GameSession(9091);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                session.Inventory.AddItem("pot_hp_small", 5);
                session.Inventory.AddItem("pot_mana", 4);
                session.Inventory.AddItem("pot_hp_medium", 3);

                var compact = canvasGo.AddComponent<CompactSceneVitalsAndClassBarHud>();
                compact.Initialize(canvasGo.transform, session, null, showSkillSlots: true);

                var sideDock = HudSideItemsDock.Build(canvasGo.transform, null, session);
                Assert.IsNotNull(sideDock, "HudSideItemsDock deve ser criado.");
                Assert.IsTrue(sideDock.IsUnifiedBottomDocked,
                    "Quando CompactSceneVitalsAndClassBarHud está presente, HudSideItemsDock deve montar no Dock Unificado Galáctico.");
                Assert.AreEqual(HudSideItemsDock.UnifiedSlotCount, sideDock.SlotCount,
                    "Dock unificado deve ter 5 slots de uso rápido (R/T/G/V/F4).");
                Assert.IsNotNull(sideDock.BagSlotGameObject, "Slot da Bolsa [I] deve fechar a simetria 3+3 das poções.");

                Assert.AreEqual("R", sideDock.KeycapAt(0));
                Assert.AreEqual("T", sideDock.KeycapAt(1));
                Assert.AreEqual("G", sideDock.KeycapAt(2));
                Assert.AreEqual("V", sideDock.KeycapAt(3));
                Assert.AreEqual("F4", sideDock.KeycapAt(4));

                // Verifica geometria: poções (54×54) estritamente ACIMA das skills (62×62), com simetria 3 esq. + 3 dir.
                var bottomDock = compact.BottomDockRect;
                Assert.IsNotNull(bottomDock);
                var skill1 = bottomDock.Find("ClassSlot_1") as RectTransform;
                var skill8 = bottomDock.Find("ClassSlot_8") as RectTransform;
                Assert.IsNotNull(skill1);
                Assert.IsNotNull(skill8);
                Assert.AreEqual(HudUiKit.UnifiedSkillSlotSize, skill1.sizeDelta.x, 0.01f);
                Assert.AreEqual(HudUiKit.UnifiedSkillSlotSize, skill1.sizeDelta.y, 0.01f);

                float skillTopY = skill1.anchoredPosition.y + skill1.sizeDelta.y;
                float potionHostY = compact.UnifiedPotionHost.anchoredPosition.y;
                Assert.Greater(potionHostY, skillTopY,
                    "A faixa de poções deve ficar estritamente ACIMA da barra de habilidades.");

                var pot0Rt = (RectTransform)sideDock.SlotGameObjectAt(0).transform;
                var pot2Rt = (RectTransform)sideDock.SlotGameObjectAt(2).transform;
                var pot3Rt = (RectTransform)sideDock.SlotGameObjectAt(3).transform;
                var bagRt = (RectTransform)sideDock.BagSlotGameObject.transform;
                Assert.AreEqual(HudUiKit.UnifiedPotionSlotSize, pot0Rt.sizeDelta.x, 0.01f);
                Assert.Less(pot2Rt.anchoredPosition.x, -50f, "Poções 1–3 devem ficar à esquerda do losango central.");
                Assert.Greater(pot3Rt.anchoredPosition.x, 50f, "Poções 4–5 + Bolsa devem ficar à direita do losango central.");
                Assert.AreEqual(-pot0Rt.anchoredPosition.x, bagRt.anchoredPosition.x, 0.01f,
                    "Slot mais externo esquerdo (R) e direito (Bolsa I) devem ser perfeitamente simétricos.");

                // Fenda de Raio Central (substituiu o losango antigo), Nível exibido no cabeçalho da barra de EXP e cápsula de CP ao vivo
                var hero = session.PlayerSquad[0];
                hero.Level = 14;
                compact.Refresh(session);
                Assert.IsNotNull(compact.CenterDiamondCrestRect, "Fenda de Raio Central clicável deve existir.");
                Assert.IsNotNull(compact.BottomDockRect.Find("HpHexBar"), "Barra hexagonal de HP deve existir.");
                Assert.IsNotNull(compact.BottomDockRect.Find("MpHexBar"), "Barra hexagonal de MP deve existir.");
                Assert.IsNotNull(compact.BottomDockRect.Find("CenterLightningRift"), "Divisória de raio ouro+ciano deve existir.");
                Assert.IsNotNull(compact.ExpBarView);
                Assert.IsNotNull(compact.ExpBarView.HeaderText);
                StringAssert.Contains("14", compact.ExpBarView.HeaderText.text, "Nível atualizado deve aparecer no cabeçalho da barra de EXP.");
                Assert.IsNotNull(compact.DockCombatPowerText);
                string expectedCp = "✦ " + CombatPowerCalculator.Format(CombatPowerCalculator.Compute(hero), !LocalizationCatalog.IsEnglishActive);
                Assert.AreEqual(expectedCp, compact.DockCombatPowerText.text);

                // Medalhão esquerdo (Auto-Ataque) mantido; medalhão direito de Passivas removido do dock
                Assert.IsNotNull(compact.LeftMedallionHost);
                Assert.IsNull(bottomDock.Find("RightPassivesMedallion"),
                    "O símbolo circular de PASSIVAS não deve mais aparecer à direita da barra de skills.");

                var autoBtn = canvasGo.GetComponentInChildren<AutoAttackToggleButton>(true);
                Assert.IsNotNull(autoBtn, "AutoAttackToggleButton deve ser acoplado automaticamente.");
                Assert.IsTrue(autoBtn.IsDockedInActionBar, "AutoAttackToggleButton deve acoplar no LeftMedallionHost.");
                Assert.AreSame(compact.LeftMedallionHost, autoBtn.transform.parent);

                // Menu de Atalhos encosta logo após a prateleira de skills sem sobrepor e Barra de EXP não colide com o esquerdo
                var shortcuts = canvasGo.GetComponentInChildren<HudShortcutsMenu>(true);
                Assert.IsNotNull(shortcuts);
                Assert.IsNotNull(compact.DockShelfRect);
                float shelfRightCanvasX = 1920f * 0.5f + compact.DockShelfRect.anchoredPosition.x + compact.DockShelfRect.sizeDelta.x * 0.5f;
                Assert.Greater(shortcuts.ToggleRect.anchoredPosition.x, shelfRightCanvasX,
                    "Botão de Atalhos deve ficar logo à direita da prateleira de skills sem sobrepor.");

                float expW1920 = CosmicExpBarView.ComputeResponsiveWidth(1920f);
                Assert.Less(CosmicExpBarView.LeftMargin + expW1920,
                    1920f * 0.5f - InventorySidebarLayout.SkillBarWidth * 0.5f,
                    "Barra lateral de EXP não pode sobrepor o medalhão esquerdo de Auto-Ataque.");

                // Menu de seleção rápida (clique direito) abre ACIMA do dock no slot F4 e atribui poção
                sideDock.OpenQuickSelectMenu(4);
                Assert.IsTrue(sideDock.IsQuickSelectMenuOpen);
                Assert.AreEqual(4, sideDock.QuickSelectSlotIndex);
                Assert.AreEqual(new Vector2(0.5f, 1f), sideDock.QuickSelectMenuRect.anchorMin,
                    "Menu de seleção rápida no modo unificado deve abrir acima dos slots de poção.");
                Assert.IsTrue(sideDock.SelectQuickPotionForSlot(4, "pot_hp_medium"));
                Assert.AreEqual("pot_hp_medium", sideDock.ItemAt(4));
                Assert.IsFalse(sideDock.IsQuickSelectMenuOpen);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void SafeZoneDock_HidesCombatSkillsAndAutoAttack_WhileKeepingUnifiedPotionRowClean()
        {
            var canvasGo = new GameObject("SafeZoneActionDockCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new GameSession(9092);
                session.ConfigureNewGameHero("Aelira", true, CharacterPortraitCatalog.DefaultFemalePortraitId);

                var compact = canvasGo.AddComponent<CompactSceneVitalsAndClassBarHud>();
                compact.Initialize(canvasGo.transform, session, null, showSkillSlots: false);

                var sideDock = HudSideItemsDock.Build(canvasGo.transform, null, session);
                Assert.IsNotNull(sideDock);
                Assert.IsTrue(sideDock.IsUnifiedBottomDocked);
                Assert.IsNull(compact.LeftMedallionHost);
                Assert.IsNull(compact.DockShelfRect);

                var autoBtn = canvasGo.GetComponentInChildren<AutoAttackToggleButton>(true);
                Assert.IsNotNull(autoBtn);
                Assert.IsTrue(autoBtn.IsDockedInActionBar);
                var cg = autoBtn.GetComponent<CanvasGroup>();
                Assert.IsNotNull(cg);
                Assert.AreEqual(0f, cg.alpha, 0.01f,
                    "Em zona segura (sem barra de combate), o medalhão de Auto-Ataque não deve flutuar solto na borda direita.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
