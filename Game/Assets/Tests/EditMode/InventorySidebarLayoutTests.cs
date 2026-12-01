using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using CharacterModalTab = PlanetDiscover.Presentation.UI.CharacterModalTab;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class InventorySidebarLayoutTests
    {
        [TearDown]
        public void TearDown()
        {
            HudSafeArea.ResetForTests();
            GameCursorTheme.ResetUiPointerForTests();
        }

        [Test]
        public void Sidebar_Fits16By9_21By9_And16By10_WithoutCoveringCenterOrSkillBar()
        {
            AssertAspect(1920f, 1080f, expectedMaxWidth: 560f); // 16:9
            AssertAspect(2560f, 1080f, expectedMaxWidth: 560f); // 21:9 — largura limitada, centro ainda mais livre
            AssertAspect(1920f, 1200f, expectedMaxWidth: 560f); // 16:10
            AssertAspect(1280f, 720f, expectedMaxWidth: 560f);  // 16:9 compacto

            var ultra = InventorySidebarLayout.Compute(2560f, 1080f);
            var hd = InventorySidebarLayout.Compute(1920f, 1080f);
            Assert.Greater(ultra.Left, hd.Left, "Em 21:9 a barra fica mais à direita e libera o centro.");
            Assert.AreEqual(hd.Width, ultra.Width, 0.01f, "A largura satura no máximo; o extra de 21:9 vai para o mundo.");

            var tall = InventorySidebarLayout.Compute(1920f, 1200f);
            Assert.AreEqual(hd.Width, tall.Width, 0.01f);
            Assert.Greater(tall.Height, hd.Height, "Em 16:10 a barra aproveita a altura extra.");
        }

        [Test]
        public void Sidebar_DoesNotOverlapSkillBarOrMinimap_AfterHudInset()
        {
            foreach (var res in new[] { (1280f, 720f), (1920f, 1080f), (2560f, 1080f), (1920f, 1200f), (1680f, 1050f) })
            {
                var geo = InventorySidebarLayout.Compute(res.Item1, res.Item2);
                float skillLeft = res.Item1 * 0.5f - InventorySidebarLayout.SkillBarWidth * 0.5f;
                float skillBottom = InventorySidebarLayout.SkillBarBottom;
                Assert.IsFalse(
                    InventorySidebarLayout.Intersects(
                        geo.Left, geo.Bottom, geo.Width, geo.Height,
                        skillLeft, skillBottom, InventorySidebarLayout.SkillBarWidth, InventorySidebarLayout.SkillBarHeight),
                    $"Skill bar sobreposta em {res.Item1}x{res.Item2}");

                float mapLeft = res.Item1 - InventorySidebarLayout.MinimapRightMargin - InventorySidebarLayout.MinimapWidth - geo.RightInset;
                float mapBottom = res.Item2 - InventorySidebarLayout.MinimapTopOffset - InventorySidebarLayout.MinimapHeight;
                Assert.IsFalse(
                    InventorySidebarLayout.Intersects(
                        geo.Left, geo.Bottom, geo.Width, geo.Height,
                        mapLeft, mapBottom, InventorySidebarLayout.MinimapWidth, InventorySidebarLayout.MinimapHeight),
                    $"Minimapa sobreposto em {res.Item1}x{res.Item2} depois do recuo");

                Assert.Greater(geo.RightInset, geo.Width, "O recuo do HUD inclui a barra mais a margem.");
                Assert.GreaterOrEqual(geo.Left + geo.Width, res.Item1 - InventorySidebarLayout.HorizontalMargin - 0.5f);
                Assert.Greater(geo.Left, res.Item1 * 0.5f, "A barra fica na metade direita, sem cobrir o centro.");
            }
        }

        [Test]
        public void SplitCharacterModal_BuildsFullScreen_TwoColumns_AndTogglesHeroStageVisibility()
        {
            var holder = new GameObject("InvFullScreenHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var stage = holder.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();
                Assert.IsFalse(stage.IsStageVisible, "Palco 3D começa desligado fora do menu.");

                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, stage);

                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Inventory);
                Assert.IsTrue(modal.IsOpen);
                Assert.IsTrue(stage.IsStageVisible, "Palco 3D liga ao abrir o menu Full Screen.");

                var overlay = uiMgr.Root.Q("character_sidebar_overlay");
                var panel = uiMgr.Root.Q("character_sidebar_panel");
                var split = panel.Q("character_fullscreen_split");
                Assert.IsNotNull(overlay, "Overlay Full Screen deve existir.");
                Assert.IsNotNull(panel, "Painel Full Screen deve existir.");
                Assert.IsNotNull(split, "Split 2 colunas Full Screen deve existir.");
                Assert.IsTrue(overlay.ClassListContains("pd-fullscreen-modal-overlay"));
                Assert.IsTrue(panel.ClassListContains("pd-fullscreen-character-panel"));
                Assert.AreEqual(PickingMode.Position, overlay.pickingMode, "Menu Full Screen bloqueia cliques no mundo atrás.");
                Assert.AreEqual(Length.Percent(100), panel.style.width.value, "Painel ocupa 100% da largura (nada de meia tela).");
                Assert.AreEqual(Length.Percent(100), panel.style.height.value, "Painel ocupa 100% da altura (Full Screen).");
                Assert.AreEqual(FlexDirection.Row, split.style.flexDirection.value, "Full Screen usa 2 colunas lado a lado.");
                Assert.AreEqual(0f, HudSafeArea.RightInset, 0.01f, "Full Screen não empurra o HUD para a esquerda.");

                modal.Close();
                Assert.IsFalse(modal.IsOpen);
                Assert.IsFalse(stage.IsStageVisible, "Palco 3D desliga ao fechar o menu.");
                Assert.AreEqual(0f, HudSafeArea.RightInset, 0.01f);
            }
            finally
            {
                var stageRoot = GameObject.Find("Hero3DInspectionStageRoot");
                if (stageRoot != null) Object.DestroyImmediate(stageRoot);
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void CellStep_FillsSidebarWidth_ShrinksWhenNarrow_AndIsCapped()
        {
            foreach (float w in new[] { 420f, 483f, 560f })
            {
                float step = InventorySidebarLayout.CellStepForWidth(w);
                float grid = 10f * step + 10f; // padding 4+4 + borda 1+1
                float inner = w - 2f * InventorySidebarLayout.FramePadding;
                Assert.LessOrEqual(grid, inner, $"Grade cabe na barra de {w}");
                Assert.Less(inner - grid, 2f * step, $"Sem faixa vazia larga ao lado da grade em {w}");
                Assert.GreaterOrEqual(step, InventorySidebarLayout.MinCellStep);
                Assert.LessOrEqual(step, InventorySidebarLayout.MaxCellStep);
            }
            Assert.AreEqual(InventorySidebarLayout.MaxCellStep, InventorySidebarLayout.CellStepForWidth(2000f), 0.01f);
        }

        [Test]
        public void FullScreenSplit_UssRule_UsesTwoColumnRowLayout_AndFullScreenDimensions()
        {
            var uss = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Resources/UI/CommonPanels.uss"));
            int i = uss.IndexOf(".pd-split-container.pd-sidebar-split", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(i, 0, "A regra de 2 classes deve existir em CommonPanels.uss.");
            int end = uss.IndexOf('}', i);
            string block = uss.Substring(i, end - i);
            StringAssert.Contains("flex-direction: row", block);
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(uss, @"(^|\n)\.pd-sidebar-split\s*\{"),
                "Regra de 1 classe perde para .pd-split-container pela ordem do arquivo.");

            Assert.GreaterOrEqual(InventorySidebarLayout.FullScreenHeroStageSize(1920f, 1080f), 450f, "Palco 3D grande em 1080p Full Screen.");
            Assert.GreaterOrEqual(InventorySidebarLayout.FullScreenCellStepFor(1920f, 1080f), 56f, "Células da grade amplas em 1080p Full Screen.");
        }

        [Test]
        public void SplitCharacterModal_TabsOneRow_ContentClipped_OrnateFrame_NoStretchedSplitArt()
        {
            var holder = new GameObject("InvSidebarHolder2");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);
                modal.Open(CharacterModalTab.SkillTree);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                var tabs = panel.Q("character_sidebar_tabs");
                Assert.IsNotNull(tabs);
                Assert.AreEqual(5, tabs.childCount);
                Assert.AreEqual(Wrap.NoWrap, tabs.style.flexWrap.value, "As 5 abas ficam numa linha só.");
                foreach (var t in tabs.Children())
                    Assert.AreEqual(1f, t.style.flexGrow.value, 0.01f, "Abas com larguras iguais.");

                var content = panel.Q("character_sidebar_content");
                Assert.IsNotNull(content);
                Assert.AreEqual(Overflow.Hidden, content.style.overflow.value, "O conteúdo da aba é recortado dentro do painel.");
                Assert.IsNotNull(content.Q<ScrollView>("character_tab_scroll"), "Magias rola dentro do painel.");

                var bg = panel.style.backgroundImage.value.texture;
                Assert.IsNotNull(bg, "Painel com moldura ornamentada.");
                Assert.AreNotEqual("frame_modal_split", bg.name, "A arte larga do modal dividido não pode ser esticada na barra.");
                Assert.Greater(panel.style.unitySliceLeft.value, 0, "Moldura em 9-slice.");

                var stage = panel.Q("hero_preview_stage");
                Assert.IsNotNull(stage);
                Assert.AreEqual(stage.style.width.value.value, stage.style.height.value.value, 0.01f, "Palco do pedestal quadrado.");
                Assert.IsNotNull(panel.Q<Image>("hero_preview_rt"));
                Assert.AreEqual(ScaleMode.ScaleToFit, panel.Q<Image>("hero_preview_rt").scaleMode, "RenderTexture sem esticar.");

                modal.Open(CharacterModalTab.Attributes);
                Assert.IsNotNull(panel.Q("character_sidebar_content").Q<ScrollView>("character_tab_scroll"));
                modal.Close();
            }
            finally
            {
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void Ficha_RemainingPoints_PtBrPlural()
        {
            Assert.AreEqual("0 pontos restantes", SplitCharacterModalPanel.FormatRemainingPoints(0));
            Assert.AreEqual("1 ponto restante", SplitCharacterModalPanel.FormatRemainingPoints(1));
            Assert.AreEqual("5 pontos restantes", SplitCharacterModalPanel.FormatRemainingPoints(5));
            Assert.AreEqual("Força", SplitCharacterModalPanel.AttributeNamePt(PlanetDiscover.Core.Combat.CoreAttributeType.Strength));
            Assert.AreEqual("Inteligência", SplitCharacterModalPanel.AttributeNamePt(PlanetDiscover.Core.Combat.CoreAttributeType.Intelligence));
            Assert.AreEqual("Destreza", SplitCharacterModalPanel.AttributeNamePt(PlanetDiscover.Core.Combat.CoreAttributeType.Dexterity));
            Assert.AreEqual("Vitalidade", SplitCharacterModalPanel.AttributeNamePt(PlanetDiscover.Core.Combat.CoreAttributeType.Stamina));
            foreach (PlanetDiscover.Core.Combat.StatusEffectType t in System.Enum.GetValues(typeof(PlanetDiscover.Core.Combat.StatusEffectType)))
            {
                if (t == PlanetDiscover.Core.Combat.StatusEffectType.None) continue;
                Assert.AreNotEqual(t.ToString(), SplitCharacterModalPanel.StatusNamePt(t), $"Efeito {t} sem nome PT-BR.");
            }
        }

        private static readonly System.Text.RegularExpressions.Regex EnglishUiWords = new System.Text.RegularExpressions.Regex(
            @"\b(Strength|Intelligence|Dexterity|Stamina|Points?|Remaining|Rank|Level|Name|Req'd|Details|Next|Power|Max|Buffs|Skill|Swap|SLOTS?|Shield|Protect|Shell|Reraise|Haste|Immune|Knockback|Melee|ATK|SPD|MDEF|ASPD|CRIT|ResElem|ResDebuff|Off)\b");

        [Test]
        public void Ficha_AllFivePanels_HaveNoVisibleEnglish_AndBigTabIcons()
        {
            var holder = new GameObject("InvSidebarHolderPt");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);
                var tabsToCheck = new[] { CharacterModalTab.Inventory, CharacterModalTab.Equipment, CharacterModalTab.Consumables, CharacterModalTab.SkillTree, CharacterModalTab.Attributes };
                foreach (var tab in tabsToCheck)
                {
                    modal.Open(tab);
                    var panel = uiMgr.Root.Q("character_sidebar_panel");
                    foreach (var te in panel.Query<TextElement>().ToList())
                    {
                        string txt = System.Text.RegularExpressions.Regex.Replace(te.text ?? "", "<[^>]+>", "");
                        Assert.IsFalse(EnglishUiWords.IsMatch(txt), $"Aba {tab}: texto em inglês visível: '{txt}'");
                    }
                    modal.Close();
                }

                modal.Open(CharacterModalTab.Inventory);
                var tabs = uiMgr.Root.Q("character_sidebar_panel").Q("character_sidebar_tabs");
                int i = 0;
                foreach (var t in tabs.Children())
                {
                    var wrap = t.Q("character_tab_icon_wrap");
                    Assert.IsNotNull(wrap);
                    Assert.That(wrap.style.width.value.value, Is.InRange(24f, 28f), "Ícone da aba 24–28 px.");
                    var icon = t.Q("character_tab_icon");
                    Assert.IsNotNull(icon, "Ícone recortado carregado.");
                    var tex = icon.style.backgroundImage.value.texture;
                    Assert.AreEqual(tex.width, tex.height, "Ícone recortado quadrado (arte ocupa o ícone todo).");
                    var glow = t.Q("character_tab_glow");
                    Assert.AreEqual(i == 0 ? DisplayStyle.Flex : DisplayStyle.None, glow.style.display.value, "Só a aba ativa tem glow.");
                    Assert.GreaterOrEqual(t.Q<Label>("character_tab_label").style.fontSize.value.value, 11f, "Rótulo legível.");
                    i++;
                }
                modal.Close();
            }
            finally
            {
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void Ficha_PotionDescriptions_ArePtBr()
        {
            var en = new System.Text.RegularExpressions.Regex(@"\b(ATK|SPD|Crit|Protect|Shell|Reflect|Haste|Regen|Faith|Reraise|Buff|Debuffs?|debuffs?)\b");
            foreach (var def in PlanetDiscover.Core.Items.ItemCatalog.All)
                if (def != null && def.IsMedicalSupply && !string.IsNullOrEmpty(def.Description))
                    Assert.IsFalse(en.IsMatch(def.Description), $"{def.Id}: '{def.Description}'");
            foreach (var pot in PlanetDiscover.Core.Items.PotionBuffSystem.AllPotions)
                Assert.IsFalse(en.IsMatch(pot.Description ?? ""), $"Poção: '{pot.Description}'");
        }

        [Test]
        public void HeroStage_FacesCamera_UsesCleanShowcaseIdle_UnscaledTime_AndStudioLightsStayOff()
        {
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, Hero3DInspectionStage.DefaultYawDegrees)), 60f,
                "Câmera em +Z olhando -Z: o herói precisa olhar para a câmera (165° mostrava as costas).");
            var holder = new GameObject("StageHolder");
            try
            {
                var stage = holder.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();
                var root = GameObject.Find("Hero3DInspectionStageRoot");
                Assert.IsNotNull(root);
                var lights = root.GetComponentsInChildren<Light>(true);
                Assert.GreaterOrEqual(lights.Length, 1);
                foreach (var l in lights)
                    Assert.IsFalse(l.enabled, $"A luz de estúdio {l.name} só pode acender no render do palco.");
                Assert.AreEqual(Hero3DInspectionStage.DefaultYawDegrees, stage.YawDegrees, 0.01f);
                Assert.AreEqual(Hero3DInspectionStage.StageTextureWidth, stage.StageTexture.width);
                Assert.AreEqual(Hero3DInspectionStage.StageTextureHeight, stage.StageTexture.height);

                Assert.IsNotNull(stage.HeroInstance);
                var anim = stage.HeroInstance.GetComponent<HeroAnimationController>();
                if (anim != null)
                {
                    Assert.IsTrue(anim.UseUnscaledTime, "Idle do palco 3D deve usar tempo não-escalado para não congelar/bugar no menu.");
                    Assert.IsTrue(anim.BypassStanceYawCorrection, "Palco 3D deve liberar StanceYaw para o herói olhar ao redor sem brigar com o quadril.");
                    Assert.IsFalse(anim.IsInCombatStance, "Palco do menu deve usar Idle ereto limpo (não guarda curvada de escudo fantasma).");
                    Assert.AreEqual(HeroMotionState.IdleOrStop, anim.CurrentState);
                    Assert.AreEqual("Pro_Melee_Axe_Pack_unarmed idle looking ver. 1", Hero3DInspectionStage.MenuShowcaseIdleClip);
                    Assert.AreEqual(Hero3DInspectionStage.MenuShowcaseIdleClip, anim.ActiveClipResourceName);
                    if (anim.UnityAnimator != null)
                        Assert.AreEqual(AnimatorUpdateMode.UnscaledTime, anim.UnityAnimator.updateMode, "Animator do palco 3D deve rodar em UnscaledTime.");
                }
                foreach (var smr in stage.HeroInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    Assert.IsTrue(smr.updateWhenOffscreen, "SkinnedMeshRenderer do palco deve atualizar mesmo em StageOrigin.");

                Object.DestroyImmediate(root);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void GameplayUiRuntime_BuildHostPolling_DoesNotRebuildCharacterModalEveryFrame()
        {
            var holder = new GameObject("GameplayUiPollHolder");
            try
            {
                var session = new PlanetDiscover.Backend.GameSession();
                var runtime = PlanetDiscover.Presentation.Input.GameplayUiRuntime.Ensure(holder, session);
                Assert.IsNotNull(runtime);
                Assert.AreEqual(1, runtime.CharacterRefreshCount, "Inicialização atualiza a ficha 1 vez.");

                for (int i = 0; i < 10; i++)
                {
                    PlanetDiscover.Presentation.Input.GameplayUiRuntime.Ensure(holder, session);
                    runtime.BuildHost(session, "Objetivo", null, null);
                }

                Assert.AreEqual(1, runtime.CharacterRefreshCount, "Poll de atalhos em Update() nunca deve reconstruir ficha/loadout 3D a cada frame.");
            }
            finally
            {
                var stageRoot = GameObject.Find("Hero3DInspectionStageRoot");
                if (stageRoot != null) Object.DestroyImmediate(stageRoot);
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void Ficha_LevelUpAttributesTab_BuildsCosmicUi_SeparatesPlusOrb_AndAllocatesPoints()
        {
            var holder = new GameObject("AttrTabHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var unit = new PlanetDiscover.Core.Combat.CombatUnitState
                {
                    UnitId = "hero_test",
                    Name = "Kael",
                    Level = 2,
                    BaseMaxHp = 50,
                    BaseMaxMp = 26,
                    CurrentHp = 40,
                    CurrentMp = 20,
                    BaseAtk = 18,
                    BaseMag = 10,
                    BaseDef = 10,
                    BaseSpeed = 12,
                    UnspentAttributePoints = 3
                };

                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, starterUnit: unit);
                modal.Open(CharacterModalTab.Attributes);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(panel.Q("levelup_points_crest"));
                Assert.IsNotNull(panel.Q("levelup_explain_panel"));
                Assert.IsNotNull(panel.Q("levelup_derived_stats_row"));
                Assert.IsNotNull(panel.Q("levelup_resistances_row"));

                foreach (string key in new[] { "str", "int", "dex", "vit" })
                {
                    var card = panel.Q("attr_card_" + key);
                    var plus = panel.Q<Button>("attr_plus_" + key);
                    Assert.IsNotNull(card, $"Cartão do atributo {key} deve existir.");
                    Assert.IsNotNull(plus, $"Orbe +1 do atributo {key} deve existir.");
                    Assert.IsFalse(card.Contains(plus), $"Orbe +1 ({key}) deve ser irmão do cartão para nunca conflitar com ClickEvent.");
                    Assert.IsTrue(plus.enabledSelf, $"Orbe +1 ({key}) deve estar habilitado com 3 pontos restantes.");
                }

                int strBefore = unit.Strength;
                int hpBefore = unit.MaxHp;
                int atkBefore = unit.EffectiveAtk;

                Assert.IsTrue(modal.TrySpendAttributePoint(PlanetDiscover.Core.Combat.CoreAttributeType.Strength));
                Assert.AreEqual(strBefore + 1, unit.Strength);
                Assert.Greater(unit.EffectiveAtk, atkBefore);
                Assert.AreEqual(2, unit.UnspentAttributePoints);
                Assert.AreEqual("2", panel.Q<Label>("levelup_points_count").text);
                Assert.AreEqual(unit.Strength.ToString(), panel.Q<Label>("attr_val_str").text);

                Assert.IsTrue(modal.TrySpendAttributePoint(PlanetDiscover.Core.Combat.CoreAttributeType.Stamina));
                Assert.AreEqual(hpBefore + 8, unit.MaxHp);
                Assert.AreEqual(1, unit.UnspentAttributePoints);

                // ApplyCurveTo no próximo level up não pode apagar os bônus de Vitalidade e Inteligência!
                Assert.IsTrue(modal.TrySpendAttributePoint(PlanetDiscover.Core.Combat.CoreAttributeType.Intelligence));
                Assert.AreEqual(0, unit.UnspentAttributePoints);
                Assert.IsFalse(panel.Q<Button>("attr_plus_str").enabledSelf, "Sem pontos restantes, os orbes +1 devem ficar desabilitados.");

                var baseline = PlanetDiscover.Core.Combat.CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(unit.Level);
                PlanetDiscover.Presentation.KharDunWorldCombatController.ApplyCurveTo(unit);
                Assert.AreEqual(baseline.BaseMaxHp + unit.StaDelta * 8, unit.MaxHp, "ApplyCurveTo deve preservar o HP ganho em Vitalidade.");
                Assert.AreEqual(baseline.BaseMaxMp + unit.IntDelta * 4, unit.MaxMp, "ApplyCurveTo deve preservar o MP ganho em Inteligência.");

                modal.Close();
            }
            finally
            {
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void HeroPreviewHeight_IsClamped()
        {
            Assert.AreEqual(InventorySidebarLayout.HeroPreviewMinHeight, InventorySidebarLayout.HeroPreviewHeight(300f), 0.01f);
            Assert.AreEqual(InventorySidebarLayout.HeroPreviewMaxHeight, InventorySidebarLayout.HeroPreviewHeight(1400f), 0.01f);
        }

        static void AssertAspect(float w, float h, float expectedMaxWidth)
        {
            var geo = InventorySidebarLayout.Compute(w, h);
            Assert.GreaterOrEqual(geo.Width, InventorySidebarLayout.MinWidth);
            Assert.LessOrEqual(geo.Width, expectedMaxWidth);
            Assert.Greater(geo.Height, 100f);
            Assert.GreaterOrEqual(geo.BottomMargin, InventorySidebarLayout.HorizontalMargin);
            Assert.AreEqual(w - InventorySidebarLayout.HorizontalMargin - geo.Width, geo.Left, 0.01f);
        }
    }
}
