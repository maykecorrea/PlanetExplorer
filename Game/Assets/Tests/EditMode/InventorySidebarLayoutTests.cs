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

                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment);
                Assert.IsTrue(modal.IsOpen);
                Assert.IsTrue(stage.IsStageVisible, "Palco 3D liga na aba Equipamentos.");

                var overlay = uiMgr.Root.Q("character_sidebar_overlay");
                var panel = uiMgr.Root.Q("character_sidebar_panel");
                var split = panel.Q("character_fullscreen_split");
                var rightCol = panel.Q("character_hero_showcase_column");
                Assert.IsNotNull(overlay, "Overlay Full Screen deve existir.");
                Assert.IsNotNull(panel, "Painel Full Screen deve existir.");
                Assert.IsNotNull(split, "Split 2 colunas Full Screen deve existir.");
                Assert.IsNotNull(rightCol, "Coluna 3D do herói deve existir.");
                Assert.AreEqual(DisplayStyle.Flex, rightCol.style.display.value, "Na aba Equipamentos o personagem 3D fica visível.");
                Assert.IsTrue(overlay.ClassListContains("pd-fullscreen-modal-overlay"));
                Assert.IsTrue(panel.ClassListContains("pd-fullscreen-character-panel"));
                Assert.AreEqual(PickingMode.Position, overlay.pickingMode, "Menu Full Screen bloqueia cliques no mundo atrás.");
                Assert.AreEqual(Length.Percent(100), panel.style.width.value, "Painel ocupa 100% da largura (nada de meia tela).");
                Assert.AreEqual(Length.Percent(100), panel.style.height.value, "Painel ocupa 100% da altura (Full Screen).");
                Assert.AreEqual(FlexDirection.Row, split.style.flexDirection.value, "Full Screen usa 2 colunas lado a lado.");
                Assert.AreEqual(0f, HudSafeArea.RightInset, 0.01f, "Full Screen não empurra o HUD para a esquerda.");

                // Nas demais abas (Inventário, Itens, Magias, Nível, Mural de Profissões), a coluna lateral do personagem é ocultada
                modal.SelectTab(PlanetDiscover.Presentation.UI.CharacterModalTab.Inventory);
                Assert.AreEqual(DisplayStyle.None, rightCol.style.display.value, "Inventário oculta o personagem 3D e ocupa 100% da largura.");
                Assert.IsFalse(stage.IsStageVisible, "Palco 3D desliga fora de Equipamentos.");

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
                Assert.AreEqual(SplitCharacterModalPanel.TotalCharacterModalTabs, tabs.childCount);
                Assert.AreEqual(Wrap.NoWrap, tabs.style.flexWrap.value, "Todas as abas ficam numa linha só.");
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
                Assert.AreEqual(LengthUnit.Percent, stage.style.width.value.unit, "Palco full-bleed responsivo em largura 100%.");
                Assert.AreEqual(100f, stage.style.width.value.value, 0.01f);
                Assert.AreEqual(LengthUnit.Percent, stage.style.height.value.unit, "Palco full-bleed responsivo em altura 100%.");
                Assert.AreEqual(100f, stage.style.height.value.value, 0.01f);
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
                var tabsToCheck = new[]
                {
                    CharacterModalTab.Inventory,
                    CharacterModalTab.Equipment,
                    CharacterModalTab.Consumables,
                    CharacterModalTab.SkillTree,
                    CharacterModalTab.Attributes,
                    CharacterModalTab.Professions,
                    CharacterModalTab.Missions
                };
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

                modal.Open(CharacterModalTab.Missions);
                var missionsPanel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(missionsPanel.Q("missions_journal_root"), "Aba MISSÕES AAA deve renderizar no menu principal.");
                Assert.IsNotNull(missionsPanel.Q("missions_hero_banner"), "Banner monumental das Crônicas de ANU deve existir.");
                Assert.IsNotNull(Resources.Load<StyleSheet>(SplitCharacterModalPanel.MissionsStylesheetResource), "MissionsJournalTab.uss ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.MissionsTabIconResource), "tab_missions_icon.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.MissionsBackdropResource), "bg_missions_chronicle.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.MissionsHeroBannerFrameResource), "frame_missions_hero_banner.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.MissionsCardFrameResource), "frame_missions_card.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.MissionsVaultChestIconResource), "icon_missions_vault_chest.png ausente.");
                modal.Close();

                modal.Open(CharacterModalTab.Inventory);
                var tabs = uiMgr.Root.Q("character_sidebar_panel").Q("character_sidebar_tabs");
                Assert.IsNotNull(Resources.Load<StyleSheet>(SplitCharacterModalPanel.CharacterNavBridgeStylesheetResource), "CharacterNavBridge.uss ausente.");
                var bridgeTex = Resources.Load<Texture2D>(SplitCharacterModalPanel.CharacterNavBridgeArtResource);
                Assert.IsNotNull(bridgeTex, "frame_character_nav_bridge.png ausente.");
                Assert.GreaterOrEqual(bridgeTex.width / (float)bridgeTex.height, 18f, "Header panorâmico AAA deve ser slim/ultra-largo (>= 18:1) para maximizar espaço.");
                var crestTex = Resources.Load<Texture2D>(SplitCharacterModalPanel.CharacterNavActiveCrestResource);
                Assert.IsNotNull(crestTex, "frame_nav_tab_active_crest.png ausente.");
                Assert.GreaterOrEqual(crestTex.width / (float)crestTex.height, 3.8f, "Crista ativa compacta deve acompanhar abas slim (>= 3.8:1).");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.CharacterNavKeycapLeftResource), "btn_nav_keycap_left.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.CharacterNavKeycapRightResource), "btn_nav_keycap_right.png ausente.");
                Assert.IsNotNull(uiMgr.Root.Q("character_sidebar_panel").Q("character_nav_bridge_art"), "Arte da ponte panorâmica unificada de abas deve existir.");
                Assert.IsNotNull(uiMgr.Root.Q("character_sidebar_panel").Q("character_nav_energy_rail"), "Trilho vivo de energia cósmica das abas deve existir.");
                Assert.IsNotNull(uiMgr.Root.Q("character_sidebar_panel").Q(PDDesignSystem.SoftModalBacklightName),
                    "Modal da ficha deve ter efeito de luz ambiente suave atrás do painel.");
                int i = 0;
                foreach (var t in tabs.Children())
                {
                    Assert.AreEqual(FlexDirection.Row, t.style.flexDirection.value, "Aba em lista horizontal (ícone à esquerda + texto ao lado).");
                    Assert.LessOrEqual(t.style.minHeight.value.value, 52f, "Aba compacta para maximizar espaço vertical da ficha.");
                    Assert.IsNotNull(t.Q("character_tab_active_crest"), "Crista iluminada da aba ativa deve estar acoplada.");
                    var wrap = t.Q("character_tab_icon_wrap");
                    Assert.IsNotNull(wrap);
                    Assert.That(wrap.style.width.value.value, Is.InRange(42f, 56f), "Ícone da aba compacto e nítido 42–56 px.");
                    var icon = t.Q("character_tab_icon");
                    Assert.IsNotNull(icon, "Ícone recortado carregado.");
                    var tex = icon.style.backgroundImage.value.texture;
                    Assert.AreEqual(tex.width, tex.height, "Ícone recortado quadrado (arte ocupa o ícone todo).");
                    var glow = t.Q("character_tab_glow");
                    Assert.AreEqual(i == 0 ? DisplayStyle.Flex : DisplayStyle.None, glow.style.display.value, "Só a aba ativa tem glow.");
                    Assert.GreaterOrEqual(t.Q<Label>("character_tab_label").style.fontSize.value.value, 15f, "Rótulo nítido e legível ao lado do ícone.");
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
                    Assert.AreEqual(CharacterIdlePersonalityCatalog.IdleParadoMasculino, Hero3DInspectionStage.MenuShowcaseIdleClip);
                    Assert.AreEqual(Hero3DInspectionStage.ShowcaseIdleClipFor("hero_prince_anu"), anim.ActiveClipResourceName,
                        "o pedestal toca o idle parado oficial do personagem (CharacterIdlePersonalityCatalog)");
                    Assert.IsNotNull(anim.IdlePersonalityDriver, "camada do idle único (postura/respiração/arma) ativa no pedestal");
                    Assert.IsTrue(anim.IdlePersonalityDriver.FullLayer);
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
                var headerRow = panel.Q("levelup_header_row");
                Assert.IsNotNull(headerRow);
                foreach (var lbl in headerRow.Query<Label>().ToList())
                    Assert.AreNotEqual("SUBIR DE NÍVEL", lbl.text, "Título 'SUBIR DE NÍVEL' deve ser removido do cabeçalho.");
                var headerSub = headerRow.Q<Label>("levelup_header_subtitle");
                Assert.IsNotNull(headerSub, "Texto informativo do cabeçalho deve permanecer visível.");
                Assert.GreaterOrEqual(headerSub.style.fontSize.value.value, 18f, "Texto informativo do cabeçalho deve ser maior.");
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
        public void Ficha_LevelUpAttributes_DraftReduceSaveLock_AndPotionOfOblivion_WorkEndToEnd()
        {
            var holder = new GameObject("SplitModalOblivionHost");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();

                var unit = PlanetDiscover.Core.Combat.CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(3);
                unit.UnspentAttributePoints = 4;
                unit.EnsureCommittedAttributesBaseline();
                var baselineStr = unit.Strength;
                var baselineInt = unit.Intelligence;

                var inventory = new PlanetDiscover.Core.Items.InventorySystem { MaxWeight = 100f };
                inventory.AddItem("pot_oblivion", 1);
                var backpack = new PlanetDiscover.Core.Items.MedicalBackpackState();
                Assert.IsNotNull(PlanetDiscover.Core.Items.ItemCatalog.Get("pot_oblivion"), "Poção do Esquecimento deve estar registrada no ItemCatalog.");
                Assert.IsTrue(new PlanetDiscover.Core.Story.KoorDwarfMerchantSystem().IsCurrentStockValidCuratedRotation(), "O Anão deve apresentar vitrine curada low-lvl de 24h.");

                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, starterUnit: unit, inventory: inventory, medicalBackpack: backpack);
                modal.Open(CharacterModalTab.Attributes);

                Assert.IsTrue(modal.TrySpendAttributePoint(PlanetDiscover.Core.Combat.CoreAttributeType.Strength, 2), "Deve alocar +2 em Força no rascunho.");
                Assert.IsTrue(modal.TrySpendAttributePoint(PlanetDiscover.Core.Combat.CoreAttributeType.Intelligence, 1), "Deve alocar +1 em Inteligência no rascunho.");
                Assert.AreEqual(baselineStr + 2, unit.Strength);
                Assert.AreEqual(3, unit.TotalPendingAttributeDraftPoints);
                Assert.AreEqual(1, unit.UnspentAttributePoints);

                // Antes de salvar, deve permitir reduzir (-1) e redistribuir.
                Assert.IsTrue(modal.TryRefundAttributePoint(PlanetDiscover.Core.Combat.CoreAttributeType.Strength, 1), "Antes de salvar, deve reduzir 1 ponto do rascunho.");
                Assert.AreEqual(baselineStr + 1, unit.Strength);
                Assert.AreEqual(2, unit.TotalPendingAttributeDraftPoints);
                Assert.AreEqual(2, unit.UnspentAttributePoints);

                // Fechar sem clicar em Salvar deve reverter o rascunho automaticamente.
                modal.Close();
                Assert.IsFalse(unit.HasPendingAttributeDraft, "Fechar sem salvar deve limpar rascunho pendente.");
                Assert.AreEqual(baselineStr, unit.Strength);
                Assert.AreEqual(baselineInt, unit.Intelligence);
                Assert.AreEqual(4, unit.UnspentAttributePoints);

                // Reabre, aloca e salva definitivamente.
                modal.Open(CharacterModalTab.Attributes);
                Assert.IsTrue(modal.TrySpendAttributePoint(PlanetDiscover.Core.Combat.CoreAttributeType.Strength, 3));
                Assert.IsTrue(modal.ConfirmAndSaveAttributeDistribution(), "Botão Salvar deve fixar os pontos.");
                Assert.IsFalse(unit.HasPendingAttributeDraft);
                Assert.AreEqual(baselineStr + 3, unit.Strength);
                Assert.IsFalse(modal.TryRefundAttributePoint(PlanetDiscover.Core.Combat.CoreAttributeType.Strength, 1), "Após salvar, -1 manual não pode mais remover pontos.");

                // Apenas Poção do Esquecimento deve resetar atributos salvos.
                Assert.IsTrue(modal.TryUsePotionOfOblivion(), "Poção do Esquecimento deve resetar atributos confirmados.");
                Assert.AreEqual(PlanetDiscover.Core.Combat.CombatUnitState.BaseAttributeBaseline, unit.Strength);
                Assert.AreEqual(PlanetDiscover.Core.Combat.CombatUnitState.BaseAttributeBaseline, unit.Intelligence);
                Assert.AreEqual(0, inventory.GetCount("pot_oblivion"));
                Assert.GreaterOrEqual(unit.UnspentAttributePoints, 4, "Todos os pontos investidos devem retornar ao pool.");
                modal.Close();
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
        public void ProfessionsTab_Shows22ArcanaByGroup_ScalesDefaultStatsByTier_AndOpens3DDetailWithRadarAndRequirements()
        {
            // 1. Cobertura completa dos 22 Arcanos separados nos 3 pilares + escalonamento estrito por dificuldade/grau
            var all = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.AllProfiles;
            Assert.AreEqual(22, all.Count, "A aba Profissões deve conter todos os 22 Arcanos.");
            int ordem = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.GetByGroup(PlanetDiscover.Core.Combat.ArcanaProfessionGroup.Ordem).Count;
            int eq = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.GetByGroup(PlanetDiscover.Core.Combat.ArcanaProfessionGroup.Equilibrio).Count;
            int caos = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.GetByGroup(PlanetDiscover.Core.Combat.ArcanaProfessionGroup.Caos).Count;
            Assert.AreEqual(22, ordem + eq + caos);
            Assert.GreaterOrEqual(ordem, 6);
            Assert.GreaterOrEqual(eq, 6);
            Assert.GreaterOrEqual(caos, 6);

            // Quanto mais avançada e difícil a profissão (Grau 1 -> 5), maiores os atributos default
            var sucateiro = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.GetProfile("sucateiro");
            var vanguarda = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.GetProfile("vanguarda");
            var ronin = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.GetProfile("ronin_cristal");
            var oraculo = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.GetProfile("oraculo_quantico");
            var vazio = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.GetProfile("cavaleiro_vazio");
            var nucleo = PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.GetProfile("nucleo_primordial");
            Assert.Less(
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(sucateiro),
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(vanguarda));
            Assert.Less(
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(vanguarda),
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(ronin));
            Assert.Less(
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(ronin),
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(oraculo));
            Assert.Less(
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(oraculo),
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(vazio));
            Assert.Less(
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(oraculo),
                PlanetDiscover.Core.Combat.ArcanaProfessionCatalog.TotalDefaultPowerScore(nucleo));

            // 2. UI do Mural -> Inspeção 3D (Centro) + Roda Radar Hexagonal (Direita) + Requisitos (bloqueada) vs Ativar (desbloqueada)
            var holder = new GameObject("ProfessionsTabTestHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                var unit = new PlanetDiscover.Core.Combat.CombatUnitState
                {
                    UnitId = "hero_main",
                    Name = "Kael",
                    Level = 3,
                    ArcanaClassId = "sucateiro"
                };
                modal.Initialize(uiMgr, starterUnit: unit);
                modal.Open(CharacterModalTab.Professions);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.AreEqual(DisplayStyle.None, panel.Q("character_hero_showcase_column").style.display.value,
                    "Mural de Profissões oculta a coluna lateral 3D e ocupa 100% da largura.");
                Assert.IsNotNull(panel.Q("professions_standard_header"));
                Assert.IsNotNull(panel.Q("professions_mural_root"));
                Assert.IsNotNull(panel.Q("professions_constellation_stage"), "Constelação Cósmica AAA dos 22 Arcanos deve ser montada no Mural.");
                Assert.IsNotNull(panel.Q("professions_constellation_lines_canvas"), "Camada Painter2D de conexões vivas da Constelação deve existir.");
                Assert.IsNotNull(panel.Q("professions_constellation_tooltip"), "Tooltip flutuante inteligente de sinergia deve existir.");
                Assert.IsNotNull(panel.Q("profession_card_vanguarda"));
                Assert.IsNotNull(panel.Q("profession_card_cavaleiro_vazio"));

                // Artes AAA da Constelação + USS devem existir em Resources
                Assert.IsNotNull(Resources.Load<StyleSheet>(SplitCharacterModalPanel.ProfConstellationStylesheetResource), "ProfessionConstellation.uss ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfConstellationBackdropResource), "bg_arcana_constellation_sanctum.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfConstellationRingOrdemResource), "ring_node_ordem.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfConstellationRingEquilibrioResource), "ring_node_equilibrio.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfConstellationRingCaosResource), "ring_node_caos.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfConstellationHaloOrdemResource), "halo_apex_ordem.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfConstellationHaloEquilibrioResource), "halo_apex_equilibrio.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfConstellationHaloCaosResource), "halo_apex_caos.png ausente.");

                // Contrato do grafo real de pré-requisitos: Sucateiro Nv.3 satisfaz Vanguarda (Nv.2) e Atirador de Fótons (Nv.2), acendendo as linhas!
                var constSnap = PlanetDiscover.Core.Combat.ArcanaProfessionConstellationRules.BuildSnapshot(unit, null, 0, false);
                Assert.AreEqual(22, constSnap.Nodes.Count, "Constelação deve posicionar exatamente os 22 Arcanos.");
                Assert.GreaterOrEqual(constSnap.Edges.Count, 30, "Constelação deve conectar todas as arestas reais de pré-requisitos do catálogo.");
                var sucToVang = constSnap.Edges.Find(e => e.FromClassId == "sucateiro" && e.ToClassId == "vanguarda");
                Assert.IsNotNull(sucToVang, "Conexão real sucateiro -> vanguarda deve existir.");
                Assert.IsTrue(sucToVang.IsSatisfied, "Com Sucateiro Nv.3 (>=2), a linha sucateiro -> vanguarda deve acender colorida.");
                var vangToCiber = constSnap.Edges.Find(e => e.FromClassId == "vanguarda" && e.ToClassId == "cibermonge");
                Assert.IsNotNull(vangToCiber, "Conexão real vanguarda -> cibermonge deve existir.");
                Assert.IsFalse(vangToCiber.IsSatisfied, "Sem domínio em Vanguarda (Nv.0 < 3), a linha vanguarda -> cibermonge deve permanecer pendente.");

                // Regra: todas as 22 silhuetas e cards revelados existem; bloqueada mostra SILHUETA e desbloqueada mostra arte revelada
                for (int i = 0; i < all.Count; i++)
                {
                    Assert.IsNotNull(
                        Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfSilhouettesArtRoot + "silhouette_" + all[i].ClassId),
                        $"Silhueta ausente para {all[i].ClassId}");
                    Assert.IsNotNull(
                        Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfCardsArtRoot + "card_" + all[i].ClassId),
                        $"Card revelado ausente para {all[i].ClassId}");
                    Assert.IsNotNull(panel.Q("profession_card_" + all[i].ClassId),
                        $"Medalhão da Constelação ausente para {all[i].ClassId}");
                }
                Assert.IsNotNull(panel.Q("profession_card_cavaleiro_vazio").Q("profession_card_art_silhouette"),
                    "Classe bloqueada deve exibir a silhueta oficial no mural.");
                Assert.IsNotNull(panel.Q("profession_card_bio_alquimista").Q("profession_card_art_revealed"),
                    "Classe desbloqueada deve exibir o card revelado no mural.");

                // Modal AAA de requisitos de classe bloqueada: artes exclusivas, USS, shader de aura viva na silhueta e sem botão 3D
                Assert.IsNotNull(Resources.Load<StyleSheet>(SplitCharacterModalPanel.ProfUnlockStylesheetResource), "ProfessionUnlockModal.uss ausente.");
                Assert.IsNotNull(Resources.Load<Shader>(SplitCharacterModalPanel.ProfSilhouetteAuraShaderResource), "PD_SilhouetteEnergyAuraUI.shader ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfUnlockModalFrameResource), "frame_prof_unlock_modal.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfSilhouetteShrineFrameResource), "frame_prof_silhouette_shrine.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfUnlockBackdropResource), "bg_prof_unlock_sanctum.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfUnlockBtnPrimaryResource), "btn_prof_unlock_primary.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfUnlockBtnGoldResource), "btn_prof_unlock_gold.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.ProfUnlockBtnCloseResource), "btn_prof_unlock_close.png ausente.");

                modal.ShowProfessionUnlockModal("cavaleiro_vazio");
                Assert.IsNotNull(panel.Q("profession_unlock_popup_card"), "Card principal do modal AAA de desbloqueio deve existir.");
                Assert.IsNotNull(panel.Q("profession_unlock_popup_frame_art"), "Moldura ornada alada do modal deve ser aplicada.");
                Assert.IsNotNull(panel.Q("profession_unlock_popup_shrine_frame"), "Moldura relicário da silhueta deve ser aplicada.");
                Assert.IsNotNull(panel.Q("profession_unlock_popup_lore_card"), "Cartão estruturado de lore da profissão deve existir.");
                Assert.IsNotNull(panel.Q("profession_unlock_popup_requirements"), "Painel estruturado de requisitos deve existir.");
                Assert.IsNotNull(panel.Q("profession_unlock_popup_close_btn"), "Botão AAA de fechar deve existir.");
                Assert.IsNotNull(panel.Q("profession_popup_inspect_btn"), "Botão AAA de ver atributos e habilidades deve existir.");
                Assert.IsNotNull(panel.Q("profession_unlock_popup_silhouette"), "Popup de bloqueio deve exibir a silhueta oficial.");
                Assert.IsNull(panel.Q("profession_popup_preview_3d_btn"), "Classe bloqueada não deve exibir botão de prévia 3D.");

                // Classe bloqueada na tela de Detalhes: SEM 3D, exibe a SILHUETA oficial no centro + radar + requisitos
                modal.OpenProfessionDetail("cavaleiro_vazio");
                Assert.IsNotNull(panel.Q("profession_detail_root"));
                Assert.IsNotNull(panel.Q("profession_detail_center_3d_col"));
                Assert.IsNull(panel.Q("profession_detail_3d_rt"), "Modelo 3D NÃO pode aparecer enquanto a classe estiver bloqueada.");
                Assert.IsNotNull(panel.Q("profession_detail_locked_silhouette"), "Enquanto bloqueada, o centro deve exibir a silhueta oficial.");
                Assert.IsNotNull(panel.Q("profession_detail_3d_locked_banner"), "Faixa informativa de 3D bloqueado deve aparecer.");
                Assert.IsNotNull(panel.Q("profession_detail_right_radar_col"));
                Assert.IsNotNull(panel.Q("profession_radar_scifi_chassis"), "Radar deve renderizar o chassi Dark Sci-Fi animado.");
                Assert.IsNotNull(panel.Q("profession_hex_radar_wheel"));
                Assert.IsNotNull(panel.Q("profession_radar_canvas"));
                Assert.IsNotNull(panel.Q("profession_stat_bar_0"));
                Assert.IsNotNull(panel.Q("profession_stat_bar_5"));
                Assert.IsNotNull(panel.Q("profession_unlock_requirements_card"), "Classe bloqueada deve explicar o que fazer para desbloquear.");
                Assert.IsFalse(modal.ActivateProfessionForHero("cavaleiro_vazio"), "Classe bloqueada não pode ser equipada.");

                // Classe inicial desbloqueada (bio_alquimista) libera o modelo 3D, sem silhueta de bloqueio, e pode ser ativada
                modal.OpenProfessionDetail("bio_alquimista");
                Assert.IsNotNull(panel.Q("profession_detail_3d_rt"), "Classe desbloqueada deve liberar a visualização 3D.");
                Assert.IsNull(panel.Q("profession_detail_locked_silhouette"), "Classe desbloqueada não deve ficar presa na silhueta.");
                Assert.IsNotNull(panel.Q("profession_unlocked_card"));
                Assert.IsTrue(modal.ActivateProfessionForHero("bio_alquimista"));
                Assert.AreEqual("bio_alquimista", unit.ArcanaClassId);

                modal.CloseProfessionDetail();
                Assert.IsNotNull(panel.Q("professions_mural_root"));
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
        public void AttributesTab_SupportsDharmaResistanceWisdom_DraftRefundOblivion_AndNonShrinkingStatusCards()
        {
            Assert.AreEqual("Darma", SplitCharacterModalPanel.AttributeNamePt(PlanetDiscover.Core.Combat.CoreAttributeType.Dharma));
            Assert.AreEqual("Resistência", SplitCharacterModalPanel.AttributeNamePt(PlanetDiscover.Core.Combat.CoreAttributeType.Resistance));
            Assert.AreEqual("Sabedoria", SplitCharacterModalPanel.AttributeNamePt(PlanetDiscover.Core.Combat.CoreAttributeType.Wisdom));

            var unit = new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "hero_three_new_attrs",
                Name = "Kael",
                Level = 10,
                IsPlayerTeam = true,
                BaseMaxHp = 150,
                CurrentHp = 150,
                BaseMaxMp = 60,
                CurrentMp = 10,
                UnspentAttributePoints = 20
            };

            // 1. Darma: +0,1% drop bonus e +0,5% crítico por ponto
            float critBefore = unit.BonusCritChance;
            for (int i = 0; i < 4; i++)
                Assert.IsTrue(PlanetDiscover.Core.Combat.ExperienceSystem.SpendAttributePoint(unit, PlanetDiscover.Core.Combat.CoreAttributeType.Dharma, out _));
            Assert.AreEqual(0.4f, unit.DropBonusChancePercent, 0.0001f);
            Assert.AreEqual(1.004f, unit.DropLuckMultiplier, 0.0001f);
            Assert.AreEqual(critBefore + 0.02f, unit.BonusCritChance, 0.0001f);

            // 2. Resistência: +0,5% resistência elemental aleatória por ponto + refund exato em rascunho
            var rng = new System.Random(12345);
            for (int i = 0; i < 6; i++)
                Assert.IsTrue(PlanetDiscover.Core.Combat.ExperienceSystem.SpendAttributePoint(unit, PlanetDiscover.Core.Combat.CoreAttributeType.Resistance, PlanetDiscover.Core.GameLanguage.BR, out _, rng));
            float sumResBeforeRefund =
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Fire) +
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Ice) +
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Poison) +
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Lightning) +
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Cosmic);
            Assert.AreEqual(3.0f, sumResBeforeRefund, 0.0001f);

            Assert.IsTrue(PlanetDiscover.Core.Combat.ExperienceSystem.RefundPendingAttributePoint(unit, PlanetDiscover.Core.Combat.CoreAttributeType.Resistance, PlanetDiscover.Core.GameLanguage.BR, out _));
            float sumResAfterRefund =
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Fire) +
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Ice) +
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Poison) +
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Lightning) +
                unit.GetResistanceAttributeBonusPercent(PlanetDiscover.Core.Combat.ElementalResistanceSlot.Cosmic);
            Assert.AreEqual(2.5f, sumResAfterRefund, 0.0001f);

            // 3. Sabedoria: +0,2 mana/s por ponto (5 pts = 1,0 mana/s -> em 3s recupera +3 MP)
            for (int i = 0; i < 5; i++)
                Assert.IsTrue(PlanetDiscover.Core.Combat.ExperienceSystem.SpendAttributePoint(unit, PlanetDiscover.Core.Combat.CoreAttributeType.Wisdom, out _));
            Assert.AreEqual(1.0f, unit.WisdomMpRegenPerSecond, 0.0001f);
            Assert.Greater(unit.PassiveMpRegenPerSecond, 1.0f, "regen total = % do MP máximo + Sabedoria");
            int mpBefore = unit.CurrentMp;
            int mpGained = 0;
            for (int i = 0; i < 6; i++) mpGained += unit.TickPassiveManaRegen(0.5f); // 3 s (dt máx. por passo = 0,5 s)
            Assert.GreaterOrEqual(mpGained, 3);
            Assert.AreEqual(mpBefore + mpGained, unit.CurrentMp);

            // Salvar e testar Poção do Esquecimento limpando tudo inclusive as resistências aleatórias
            Assert.IsTrue(PlanetDiscover.Core.Combat.ExperienceSystem.CommitAllocatedAttributes(unit, PlanetDiscover.Core.GameLanguage.BR, out int committed, out _));
            Assert.AreEqual(14, committed);
            var inv = new PlanetDiscover.Core.Items.InventorySystem(200f);
            inv.AddItem("pot_oblivion", 1);
            Assert.IsTrue(PlanetDiscover.Core.Combat.ExperienceSystem.UsePotionOfOblivion(unit, null, inv, PlanetDiscover.Core.GameLanguage.BR, out int refunded, out _));
            Assert.AreEqual(14, refunded);
            Assert.AreEqual(10, unit.Dharma);
            Assert.AreEqual(10, unit.Resistance);
            Assert.AreEqual(10, unit.Wisdom);
            Assert.AreEqual(0f, unit.DropBonusChancePercent, 0.0001f);
            Assert.AreEqual(0f, unit.WisdomMpRegenPerSecond, 0.0001f);

            // 4. UI da aba NÍVEL: exibe todos os 7 cards + seção de status sem encolher (flexShrink=0)
            var holder = new GameObject("NewAttributesUiTest");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);
                modal.Open(CharacterModalTab.Attributes);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(panel.Q("attr_card_str"));
                Assert.IsNotNull(panel.Q("attr_card_int"));
                Assert.IsNotNull(panel.Q("attr_card_dex"));
                Assert.IsNotNull(panel.Q("attr_card_vit"));
                Assert.IsNotNull(panel.Q("attr_card_dharma"));
                Assert.IsNotNull(panel.Q("attr_card_resistance"));
                Assert.IsNotNull(panel.Q("attr_card_wisdom"));

                var statsSummary = panel.Q("levelup_stats_summary");
                Assert.IsNotNull(statsSummary);
                Assert.AreEqual(0f, statsSummary.style.flexShrink.value, 0.001f, "Container de status não pode encolher e vazar bordas.");

                // t510u: o Poder de Combate saiu da aba Atributos e vive na placa dourada do pedestal (palco 3D do herói).
                Assert.IsNull(panel.Q("levelup_combat_power_card"), "A caixa antiga de Poder de Combate não pode ficar na aba Atributos.");
                Assert.IsNotNull(panel.Q(CombatPowerPlaque.RootName), "A placa de Poder de Combate fica no pedestal do herói.");
                Assert.IsNotNull(panel.Q("levelup_change_summary"), "O resumo completo da mudança do atributo aparece embaixo (t509u).");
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

        [Test]
        public void Hero3DInspectionStage_ValeriusKorr_FramesFullBodyProperly_WithAuthoredPoseAndFrontYaw()
        {
            var holder = new GameObject("ValeriusKorrStageFramingTest");
            try
            {
                var stage = holder.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();
                // Gira o personagem inicial para testar que trocar para Valerius restaura o ângulo frontal oficial.
                stage.RotateCharacter(95f);

                stage.SpawnOrRefreshHeroModelForProfile(
                    "Models/Characters/Legendaries/Legendary_02_ValeriusKorr",
                    "grao_arquiteto_lamina");

                Assert.AreEqual(Hero3DInspectionStage.DefaultYawDegrees, stage.YawDegrees, 0.01f,
                    "Ao trocar de personagem no palco, o ângulo deve voltar à frente oficial 3/4.");
                Assert.IsNotNull(stage.HeroInstance);
                Assert.IsNotNull(stage.StageCamera);

                Assert.IsTrue(stage.TryGetHeroBodyBounds(out Vector3 min, out Vector3 max),
                    "TryGetHeroBodyBounds deve medir a malha real de Valerius Korr.");
                float height = max.y - min.y;
                Assert.GreaterOrEqual(height, 1.45f,
                    "Valerius Korr (Mesh localScale=100) não pode colapsar para 0,02 m no BakeMesh.");
                Assert.LessOrEqual(height, 2.55f,
                    "Altura medida de Valerius Korr deve estar em escala humana real (~1,9 m).");

                Vector3 camPos = stage.StageCamera.transform.localPosition;
                Assert.GreaterOrEqual(camPos.z, 3.8f,
                    "A câmera precisa recuar o suficiente para mostrar Valerius de corpo inteiro (nunca zoom de 1,45 m nas canelas).");
                Assert.GreaterOrEqual(camPos.y, 0.70f,
                    "A altura da câmera deve ficar perto do centro do tronco, não na altura da canela.");

                var anim = stage.HeroInstance.GetComponent<HeroAnimationController>();
                if (anim != null && !string.IsNullOrEmpty(anim.ActiveClipResourceName))
                {
                    Assert.AreEqual(
                        Hero3DInspectionStage.ShowcaseIdleClipFor("grao_arquiteto_lamina"),
                        anim.ActiveClipResourceName,
                        "Valerius Korr no palco deve tocar sua pose oficial autorada.");
                }
            }
            finally
            {
                var stageRoot = GameObject.Find("Hero3DInspectionStageRoot");
                if (stageRoot != null) Object.DestroyImmediate(stageRoot);
                Object.DestroyImmediate(holder);
            }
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
