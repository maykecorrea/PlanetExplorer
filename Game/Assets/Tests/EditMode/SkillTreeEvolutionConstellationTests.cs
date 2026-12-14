using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SkillTreeEvolutionConstellationTests
    {
        private static readonly Regex EnglishUiWords = new Regex(
            @"\b(Strength|Intelligence|Dexterity|Stamina|Points?|Remaining|Rank|Level|Name|Req'd|Details|Next|Power|Max|Buffs|Skill|Swap|SLOTS?|Shield|Protect|Shell|Reraise|Haste|Immune|Knockback|Melee|ATK|SPD|MDEF|ASPD|CRIT|ResElem|ResDebuff|Off)\b");

        [Test]
        public void ProtagonistTree_EnforcesRealEvolutionOrder_AndMinimumPrereqRank()
        {
            SkillTreeSystem.EnsureInitialized();

            var hero = new CombatUnitState
            {
                UnitId = "tree_hero_order",
                Name = "Kael",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                Level = 60
            };
            ExperienceSystem.GrantJobPoints(hero, JobType.Colonist, 4000);
            hero.SetSkillRank("anu_corte_soberano", 1);

            // Não pode pular direto para Quebra do Casulo sem Lâmina do Destino Nv.2
            Assert.IsFalse(SkillTreeSystem.CanUnlockOrUpgrade(hero, "anu_quebra_casulo", out string reason1));
            Assert.IsFalse(string.IsNullOrEmpty(reason1));

            // Desbloqueia Lâmina do Destino (Nv.1) — ainda bloqueia Quebra do Casulo (exige Nv.2)
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_lamina_astral", out _));
            Assert.AreEqual(1, SkillTreeSystem.GetRank(hero, "anu_lamina_astral"));
            Assert.IsFalse(SkillTreeSystem.CanUnlockOrUpgrade(hero, "anu_quebra_casulo", out string reason2));
            StringAssert.Contains("2", reason2);

            // Evolui Lâmina do Destino para Nv.2 -> libera Quebra do Casulo!
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_lamina_astral", out _));
            Assert.AreEqual(SkillNodeUnlockState.Available,
                SkillTreeSystem.GetNodeUnlockState(hero, SkillTreeSystem.GetNode("anu_quebra_casulo")));
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_quebra_casulo", out _));

            // Convergência: Ressonância do Gene Divino exige AMBOS os ramos (Quebra do Casulo + Despertar do 3º Olho)
            Assert.IsFalse(SkillTreeSystem.CanUnlockOrUpgrade(hero, "anu_ressonancia_cristal", out _));

            // Evolui ramo direito: Passo Dimensional -> Despertar do 3º Olho
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_passo_dimensional", out _));
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_terceiro_olho", out _));

            // Agora Ressonância libera!
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_ressonancia_cristal", out _));

            // Julgamento de ANU exige Ressonância Nv.2; Suprema Espiral exige Julgamento Nv.2
            Assert.IsFalse(SkillTreeSystem.CanUnlockOrUpgrade(hero, "anu_julgamento_anu", out _));
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_ressonancia_cristal", out _));
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_julgamento_anu", out _));
            Assert.IsFalse(SkillTreeSystem.CanUnlockOrUpgrade(hero, "anu_espiral_borboleta", out _));
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_julgamento_anu", out _));
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_espiral_borboleta", out _));
            Assert.AreEqual(SkillNodeVisualShape.DiamondCapstone,
                SkillTreeSystem.GetNodeVisualShape(SkillTreeSystem.GetNode("anu_espiral_borboleta")));
        }

        [Test]
        public void DualTree_HasNoOverlappingCoordinates_AndFlowsTopToBottom()
        {
            SkillTreeSystem.EnsureInitialized();

            var hero = new CombatUnitState
            {
                UnitId = "tree_layout_hero",
                Name = "Kael",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                Level = 10
            };

            var branches = SkillTreeSystem.BuildDualTreeForUnit(hero);
            Assert.AreEqual(2, branches.Count, "Protagonista deve exibir 2 árvores lado a lado (Classe + Domínio).");

            var globalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var branch in branches)
            {
                Assert.IsNotEmpty(branch.Nodes);
                var occupiedCells = new HashSet<(int, int)>();
                var byId = new Dictionary<string, SkillTreeNodeDefinition>(StringComparer.OrdinalIgnoreCase);
                foreach (var n in branch.Nodes)
                {
                    Assert.IsTrue(globalIds.Add(n.SkillId), $"Skill duplicada entre ramos: {n.SkillId}");
                    Assert.IsTrue(occupiedCells.Add((n.TreeRow, n.TreeCol)),
                        $"Sobreposição de coordenadas ({n.TreeRow},{n.TreeCol}) no ramo {branch.BranchId}: {n.SkillId}");
                    byId[n.SkillId] = n;
                }

                // Toda aresta interna deve evoluir estritamente de cima para baixo (TreeRow filho > TreeRow pai)
                foreach (var child in branch.Nodes)
                {
                    if (child.PrerequisiteSkillIds == null) continue;
                    foreach (var preId in child.PrerequisiteSkillIds)
                    {
                        if (!byId.TryGetValue(preId, out var parent)) continue;
                        Assert.Greater(child.TreeRow, parent.TreeRow,
                            $"Aresta invertida no ramo {branch.BranchId}: {parent.SkillId} (row {parent.TreeRow}) -> {child.SkillId} (row {child.TreeRow})");
                    }
                }
            }
        }

        [Test]
        public void SplitCharacterModal_SkillTreeTab_BuildsDualConstellationUI_InPurePortuguese()
        {
            var holder = new GameObject("SkillTreeUiTestHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);

                var hero = modal.CurrentUnit;
                hero.SetSkillRank("anu_corte_soberano", 1);
                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.SkillTree);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                var headerStats = panel.Q("character_header_stats");
                Assert.IsNull(panel.Q("skill_tree_header"), "Cabeçalho redundante 'ÁRVORE DE HABILIDADES' e subtítulo devem ter sido removidos.");
                Assert.IsNotNull(headerStats.Q("skill_tree_spent_badge"), "Selo EVOLUÇÃO deve ficar no cabeçalho superior ao lado de Peso e Soberanos.");
                Assert.IsNotNull(headerStats.Q("skill_tree_jp_badge"), "Selo JP DISPONÍVEIS deve ficar no cabeçalho superior ao lado de Peso e Soberanos.");
                Assert.AreEqual(DisplayStyle.Flex, headerStats.Q("skill_tree_spent_badge").style.display.value);
                Assert.AreEqual(DisplayStyle.Flex, headerStats.Q("skill_tree_jp_badge").style.display.value);
                var treeScroll = panel.Q<ScrollView>("skill_tree_scroll");
                Assert.IsNotNull(treeScroll, "Árvore de habilidades deve ter ScrollView vertical dedicado para rolar até o final.");
                Assert.AreEqual(ScrollViewMode.Vertical, treeScroll.mode);
                Assert.AreEqual(ScrollerVisibility.AlwaysVisible, treeScroll.verticalScrollerVisibility);
                Assert.IsNotNull(Resources.Load<StyleSheet>(SplitCharacterModalPanel.SkillTreeStylesheetResource), "SkillTreeConstellation.uss ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeBgSanctumResource), "bg_skilltree_abyssal_sanctum.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeBranchCyanFrameResource), "frame_skilltree_branch_cyan.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeBranchGoldFrameResource), "frame_skilltree_branch_gold.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeNodeLockedFrameResource), "frame_skill_node_socket_locked.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeNodeActiveFrameResource), "frame_skill_node_socket_active.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeNodeCapstoneFrameResource), "frame_skill_node_socket_capstone.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeInspectorFrameResource), "frame_skill_inspector_console.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeEvolveBtnCyanResource), "btn_skilltree_evolve_cyan.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeRankPipFilledResource), "skill_rank_pip_filled.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeRankPipEmptyResource), "skill_rank_pip_empty.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeRankCapsuleFrameResource), "frame_skill_rank_capsule.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeNameplateIdleFrameResource), "frame_skill_nameplate_idle.png ausente.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.SkillTreeNameplateSelectedFrameResource), "frame_skill_nameplate_selected.png ausente.");
                var framedNameplates = panel.Query<VisualElement>(className: "pd-st-node-nameplate--framed").ToList();
                Assert.Greater(framedNameplates.Count, 0, "Nomes das skills devem usar a placa emoldurada (botão personalizado).");
                var rankPips = panel.Query<VisualElement>(className: "pd-st-node-rank-pip").ToList();
                Assert.Greater(rankPips.Count, 0, "Nível das skills deve usar gemas PNG (cheia/vazia) em vez de ◆◇ em texto.");
                Assert.IsNotNull(panel.Q("skill_tree_sanctum_root"), "Santuário escuro AAA da árvore de habilidades deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_bg_sanctum"), "Imagem de fundo abissal escura deve ser aplicada na árvore de habilidades.");
                Assert.IsNotNull(panel.Q("skill_tree_dual_canvas"), "Palco dual-tree cósmico deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_starfield_bg"), "Fundo estelar cósmico deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_branch_0"), "Árvore da esquerda (classe) deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_branch_1"), "Árvore da direita (domínio) deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_branch_banner_0"), "Estandarte alado ciano da árvore esquerda deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_branch_banner_1"), "Estandarte solar dourado da árvore direita deve existir.");
                Assert.IsNotNull(panel.Q("skill_node_anu_corte_soberano"), "Nó raiz Corte Soberano deve estar montado.");
                var rootBox = panel.Q("skill_node_box_anu_corte_soberano");
                Assert.IsNotNull(rootBox);
                Assert.GreaterOrEqual(rootBox.style.width.value.value, 140f, "Desenho da habilidade deve ser grande (>= 140px) para leitura clara.");
                Assert.IsNotNull(panel.Q("skill_node_anu_espiral_borboleta"), "Nó supremo Espiral da Borboleta deve estar montado.");
                var capBox = panel.Q("skill_node_box_anu_espiral_borboleta");
                Assert.IsNotNull(capBox);
                Assert.GreaterOrEqual(capBox.style.width.value.value, 160f, "Nó supremo deve ser ainda maior (>= 160px).");
                Assert.IsNotNull(panel.Q("skill_node_lock_anu_espiral_borboleta"), "Nó supremo bloqueado deve exibir cadeado vetorial.");
                Assert.IsNotNull(panel.Q("skill_tree_inspector"), "Inspetor inferior de evolução deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_inspector_frame_art"), "Moldura ornada AAA do console inferior deve estar montada.");
                var inspIcon = panel.Q("skill_inspector_icon");
                Assert.IsNotNull(inspIcon, "Ícone grande do inspetor inferior deve existir.");
                Assert.GreaterOrEqual(inspIcon.style.width.value.value, 140f, "Imagem da habilidade no inspetor deve ser bem grande (>= 140px).");
                var inspJp = panel.Q<Label>("skill_inspector_jp_value");
                Assert.IsNotNull(inspJp, "Saldo de JP disponível deve aparecer no inspetor inferior.");
                StringAssert.Contains("JP", inspJp.text);
                var upgradeBtn = panel.Q<Button>("skill_tree_upgrade_btn");
                Assert.IsNotNull(upgradeBtn, "Botão de aprender/evoluir deve existir.");
                if (hero.JobPoints >= 50)
                    Assert.AreEqual(Color.black, upgradeBtn.style.color.value, "Texto do botão azul/ciano de upgrade deve ser preto para alto contraste.");

                foreach (var te in panel.Query<TextElement>().ToList())
                {
                    string txt = Regex.Replace(te.text ?? "", "<[^>]+>", "");
                    Assert.IsFalse(EnglishUiWords.IsMatch(txt), $"Texto em inglês na árvore de habilidades: '{txt}'");
                }

                modal.Close();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void SkillUpgrade_ShowsConfirmModal_WithLocalizedTitleAndFullIcon()
        {
            var holder = new GameObject("SkillConfirmModalTestHolder");
            var prevLang = GameSettingsManager.CurrentLanguage;
            var prevActive = LocalizationCatalog.ActiveLanguage;
            try
            {
                GameSettingsManager.SetLanguage(GameLanguage.BR);
                LocalizationCatalog.ActiveLanguage = GameLanguage.BR;

                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);

                var hero = modal.CurrentUnit;
                hero.Level = 10;
                hero.JobPoints = 500;
                hero.SetSkillRank("anu_corte_soberano", 1);
                hero.SetSkillRank("anu_lamina_astral", 1);

                var node = SkillTreeSystem.GetNode("anu_lamina_astral");
                Assert.IsNotNull(node);

                var summary = SkillTreeSystem.BuildUpgradeSummary(hero, node, oldRank: 1, newRank: 2, GameLanguage.BR);
                StringAssert.Contains("Evoluir", summary.Headline);
                StringAssert.Contains("Nível 2", summary.Headline);
                Assert.IsFalse(summary.Headline.Contains("Lvl Up"), "Headline não deve misturar inglês (Lvl Up).");
                Assert.IsFalse(summary.Headline.Contains("[Species]"));
                Assert.IsFalse(summary.Headline.Contains("[Espécie]"));
                Assert.GreaterOrEqual(summary.ImprovementLines.Count, 2);
                Assert.IsTrue(summary.NewlyUnlockedSkillTitles.Exists(t => t.IndexOf("Casulo", System.StringComparison.OrdinalIgnoreCase) >= 0),
                    "Subir Lâmina do Destino para Nv.2 deve listar Quebra do Casulo como caminho liberado.");

                var enSummary = SkillTreeSystem.BuildUpgradeSummary(hero, node, oldRank: 1, newRank: 2, GameLanguage.EN);
                StringAssert.Contains("Evolve", enSummary.Headline);
                Assert.IsFalse(enSummary.Headline.Contains("Evoluir"));
                Assert.IsFalse(enSummary.ImprovementLines.Exists(l => l.IndexOf("Poder", System.StringComparison.Ordinal) >= 0),
                    "Resumo EN não deve misturar frases em português.");

                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.SkillTree);
                int jpBefore = hero.JobPoints;
                int rankBefore = SkillTreeSystem.GetRank(hero, node.SkillId);
                modal.ShowSkillUpgradeConfirmModal(node);
                Assert.IsTrue(modal.IsSkillLevelUpModalOpen);
                Assert.IsTrue(modal.IsSkillUpgradeAwaitingConfirmation);
                Assert.AreEqual(jpBefore, hero.JobPoints, "Abrir o modal de confirmação não pode gastar JP.");
                Assert.AreEqual(rankBefore, SkillTreeSystem.GetRank(hero, node.SkillId));

                var backdrop = uiMgr.Root.Q("skill_level_up_alert_backdrop");
                Assert.IsNotNull(backdrop);
                Assert.IsNotNull(backdrop.Q(PDDesignSystem.SoftModalBacklightName), "Luz suave atrás do modal de confirmação.");
                var headline = backdrop.Q<Label>("skill_level_up_headline");
                Assert.IsNotNull(headline);
                StringAssert.Contains("Evoluir", headline.text);
                StringAssert.Contains("\npara o Nível 2?", headline.text, "Título deve quebrar em 2 linhas equilibradas sem deixar '2?' sozinho.");
                Assert.IsFalse(headline.text.Contains("Lvl Up"));
                Assert.IsFalse(headline.text.Contains("[Species]"));
                Assert.IsFalse(headline.text.Contains("[Espécie]"));
                Assert.IsNotNull(backdrop.Q("skill_level_up_jp_cost"));
                var availJp = backdrop.Q<Label>("skill_level_up_jp_available");
                Assert.IsNotNull(availJp, "JP disponível deve aparecer ao lado do custo.");
                StringAssert.Contains("500 JP", availJp.text);
                Assert.IsNotNull(backdrop.Q<Button>("skill_level_up_confirm_btn"));
                Assert.IsNotNull(backdrop.Q<Button>("skill_level_up_cancel_btn"));
                Assert.IsNull(backdrop.Q("skill_level_up_continue_btn"), "Modal de confirmação não deve ter só CONTINUAR.");
                var iconFrame = backdrop.Q("skill_level_up_icon_frame");
                Assert.IsNotNull(iconFrame);
                Assert.GreaterOrEqual(iconFrame.style.width.value.value, 160f, "Imagem da skill deve preencher um quadro grande no centro do modal.");
                Assert.AreEqual(0f, iconFrame.style.paddingTop.value.value, "Ícone deve preencher o quadro, sem padding de disco.");
                Assert.IsNotNull(backdrop.Q("skill_level_up_improvements_box"));
                Assert.IsNull(backdrop.Q("skill_level_up_icon_stage")?.Q("skill_level_up_soft_aura"));

                modal.CloseSkillLevelUpModal();
                Assert.IsFalse(modal.IsSkillLevelUpModalOpen);
                Assert.AreEqual(jpBefore, hero.JobPoints);
                modal.Close();
            }
            finally
            {
                GameSettingsManager.SetLanguage(prevLang);
                LocalizationCatalog.ActiveLanguage = prevActive;
                UnityEngine.Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void SkillUpgradeConfirm_CancelSpendsNothing()
        {
            var holder = new GameObject("SkillConfirmCancelTestHolder");
            var prevLang = GameSettingsManager.CurrentLanguage;
            try
            {
                GameSettingsManager.SetLanguage(GameLanguage.BR);
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);

                var hero = PrepareUpgradeableLaminaHero(modal);
                var node = SkillTreeSystem.GetNode("anu_lamina_astral");
                int jpBefore = hero.JobPoints;
                int rankBefore = SkillTreeSystem.GetRank(hero, node.SkillId);

                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.SkillTree);
                modal.ShowSkillUpgradeConfirmModal(node);
                Assert.IsTrue(modal.IsSkillUpgradeAwaitingConfirmation);

                modal.CancelPendingSkillUpgrade();
                Assert.IsFalse(modal.IsSkillLevelUpModalOpen);
                Assert.AreEqual(jpBefore, hero.JobPoints, "Cancelar não pode gastar JP.");
                Assert.AreEqual(rankBefore, SkillTreeSystem.GetRank(hero, node.SkillId), "Cancelar não pode alterar o nível da habilidade.");
                modal.Close();
            }
            finally
            {
                GameSettingsManager.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void SkillUpgradeConfirm_ConfirmSpendsExactlyOnce()
        {
            var holder = new GameObject("SkillConfirmOnceTestHolder");
            var prevLang = GameSettingsManager.CurrentLanguage;
            try
            {
                GameSettingsManager.SetLanguage(GameLanguage.BR);
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);

                var hero = PrepareUpgradeableLaminaHero(modal);
                var node = SkillTreeSystem.GetNode("anu_lamina_astral");
                Assert.IsNotNull(node);
                int jpBefore = hero.JobPoints;
                int rankBefore = SkillTreeSystem.GetRank(hero, node.SkillId);
                int cost = node.JpCostPerRank;

                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.SkillTree);
                modal.ShowSkillUpgradeConfirmModal(node);
                Assert.AreEqual(jpBefore, hero.JobPoints);
                Assert.AreEqual(rankBefore, SkillTreeSystem.GetRank(hero, node.SkillId));

                Assert.IsTrue(modal.ConfirmPendingSkillUpgrade());
                Assert.AreEqual(rankBefore + 1, SkillTreeSystem.GetRank(hero, node.SkillId));
                Assert.AreEqual(jpBefore - cost, hero.JobPoints, "Confirmar deve gastar exatamente o custo de JP uma vez.");
                Assert.IsFalse(modal.IsSkillUpgradeAwaitingConfirmation);

                Assert.IsFalse(modal.ConfirmPendingSkillUpgrade(), "Reentrar no confirmar não pode gastar de novo.");
                Assert.AreEqual(jpBefore - cost, hero.JobPoints);
                Assert.AreEqual(rankBefore + 1, SkillTreeSystem.GetRank(hero, node.SkillId));
                modal.Close();
            }
            finally
            {
                GameSettingsManager.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void SkillDoubleClick_UpgradesImmediatelyWithoutOpeningConfirmModal()
        {
            var holder = new GameObject("SkillDoubleClickInstantTestHolder");
            var prevLang = GameSettingsManager.CurrentLanguage;
            try
            {
                GameSettingsManager.SetLanguage(GameLanguage.BR);
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);

                var hero = PrepareUpgradeableLaminaHero(modal);
                var node = SkillTreeSystem.GetNode("anu_lamina_astral");
                Assert.IsNotNull(node);
                int jpBefore = hero.JobPoints;
                int rankBefore = SkillTreeSystem.GetRank(hero, node.SkillId);
                int cost = node.JpCostPerRank;

                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.SkillTree);
                modal.OnSkillNodeDoubleClicked(node);

                Assert.IsFalse(modal.IsSkillLevelUpModalOpen, "Duplo clique rápido deve evoluir direto sem abrir modal de confirmação.");
                Assert.AreEqual(rankBefore + 1, SkillTreeSystem.GetRank(hero, node.SkillId));
                Assert.AreEqual(jpBefore - cost, hero.JobPoints);
                modal.Close();
            }
            finally
            {
                GameSettingsManager.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void SkillUnlockConfirm_AndSpeciesTitle_UsesChipInsteadOfRawTag()
        {
            SkillTreeSystem.EnsureInitialized();
            var node = SkillTreeSystem.GetNode("skill_species_prism_shard");
            Assert.IsNotNull(node);

            var summaryBr = SkillTreeSystem.BuildUpgradeSummary(null, node, oldRank: 0, newRank: 1, GameLanguage.BR);
            StringAssert.Contains("Aprender", summaryBr.Headline);
            Assert.IsTrue(summaryBr.IsSpeciesSkill);
            Assert.AreEqual("Espécie", summaryBr.SpeciesChipLabel);
            Assert.IsFalse(summaryBr.Headline.Contains("["));
            Assert.IsFalse(summaryBr.SkillTitle.Contains("["));
            StringAssert.Contains("Estilhaço", summaryBr.Headline);

            var summaryEn = SkillTreeSystem.BuildUpgradeSummary(null, node, oldRank: 0, newRank: 1, GameLanguage.EN);
            StringAssert.Contains("Learn", summaryEn.Headline);
            Assert.AreEqual("Species", summaryEn.SpeciesChipLabel);
            Assert.IsFalse(summaryEn.Headline.Contains("[Species]"));
            StringAssert.Contains("Prismatic Shard", summaryEn.Headline);
        }

        [Test]
        public void BaseTier_NeverChangesOnClassSwitch_ForHeirUniqueAndClone_WhileActiveClassSwapsInRightBranch()
        {
            SkillTreeSystem.EnsureInitialized();
            AetherChroniclesCatalog.EnsureInitialized();

            // 1. HERDEIRO (Protagonista): Branch 0 fica SEMPRE em HERDEIRO DE ANU; Branch 1 muda ao trocar classe!
            var heir = new CombatUnitState
            {
                UnitId = "hero_captain",
                Name = "Kael",
                IsPlayerTeam = true,
                Level = 30,
                ActiveJob = JobType.Colonist,
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId
            };
            ExperienceSystem.GrantJobPoints(heir, JobType.Colonist, 1500);
            heir.SetSkillRank("anu_corte_soberano", 1);

            Assert.IsTrue(ArcanaProfessionCatalog.ApplyProfessionToUnit(heir, "bio_alquimista"));
            Assert.AreEqual(ClassSkillBarAndCooldownSystem.ProtagonistClassId, heir.BaseLineageId);
            Assert.AreEqual("bio_alquimista", heir.ArcanaClassId);
            Assert.AreEqual("hero_prince_anu", CharacterActionProfileCatalog.ResolveProfileIdForUnit(heir, isMainHero: false, isFemaleHero: false));

            var heirBioBranches = SkillTreeSystem.BuildDualTreeForUnit(heir, isFemale: false);
            Assert.AreEqual(2, heirBioBranches.Count);
            Assert.AreEqual("HERDEIRO DE ANU", heirBioBranches[0].TitlePt);
            Assert.IsTrue(heirBioBranches[0].Nodes.Exists(n => n.SkillId == "anu_corte_soberano"));
            Assert.AreEqual("BIO-ALQUIMISTA", heirBioBranches[1].TitlePt);
            Assert.IsTrue(heirBioBranches[1].Nodes.Exists(n => n.SkillId == "alq_nanosoro"));

            // Troca novamente para Vanguarda: Tier Base CONTINUA Herdeiro de ANU, Branch 1 vira VANGUARDA!
            Assert.IsTrue(ArcanaProfessionCatalog.ApplyProfessionToUnit(heir, "vanguarda"));
            var heirVanBranches = SkillTreeSystem.BuildDualTreeForUnit(heir, isFemale: false);
            Assert.AreEqual(2, heirVanBranches.Count);
            Assert.AreEqual("HERDEIRO DE ANU", heirVanBranches[0].TitlePt);
            Assert.AreEqual("VANGUARDA", heirVanBranches[1].TitlePt);
            Assert.IsTrue(heirVanBranches[1].Nodes.Exists(n => n.SkillId == "van_bastion_taunt"));

            // Pode evoluir skills TANTO da Tier Base (Herdeiro) quanto da Classe Ativa (Vanguarda) com JP ativo!
            ExperienceSystem.GrantJobPoints(heir, JobType.Vanguard, 1500);
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(heir, "anu_lamina_astral", out _));
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(heir, "van_bastion_taunt", out _));

            // 2. ÚNICO (Herói Lendário — Valerius Korr): Branch 0 fica SEMPRE na linhagem única + corpo 3D único!
            var unique = new CombatUnitState
            {
                UnitId = "party_valerius",
                Name = "Valerius Korr",
                IsPlayerTeam = true,
                Level = 30,
                ActiveJob = JobType.Vanguard,
                ArcanaClassId = "grao_arquiteto_lamina"
            };
            Assert.IsTrue(ArcanaProfessionCatalog.ApplyProfessionToUnit(unique, "bio_alquimista"));
            Assert.AreEqual("grao_arquiteto_lamina", unique.BaseLineageId);
            Assert.AreEqual("grao_arquiteto_lamina", CharacterActionProfileCatalog.ResolveProfileIdForUnit(unique, isMainHero: false, isFemaleHero: false));

            var uniqueBranches = SkillTreeSystem.BuildDualTreeForUnit(unique, isFemale: false);
            Assert.AreEqual(2, uniqueBranches.Count);
            Assert.AreEqual("GRÃO-ARQUITETO DA LÂMINA", uniqueBranches[0].TitlePt);
            Assert.IsTrue(uniqueBranches[0].Nodes.Exists(n => n.SkillId == "leg_orl_solar_cleave"));
            Assert.AreEqual("BIO-ALQUIMISTA", uniqueBranches[1].TitlePt);
            Assert.IsTrue(uniqueBranches[1].Nodes.Exists(n => n.SkillId == "alq_nanosoro"));

            // 3. CLONE (Soldados): Branch 0 fica SEMPRE em CLONE · SOLDADO + corpo base; Branch 1 muda com a classe!
            var clone = new CombatUnitState
            {
                UnitId = "clone_soldier_01",
                Name = "Soldado Clone #1",
                IsPlayerTeam = true,
                Level = 25,
                ActiveJob = JobType.Colonist,
                ArcanaClassId = "sucateiro"
            };
            Assert.IsTrue(ArcanaProfessionCatalog.ApplyProfessionToUnit(clone, "vanguarda"));
            Assert.AreEqual(SkillTreeSystem.CloneSoldierBaseLineageId, clone.BaseLineageId);
            Assert.AreEqual("sucateiro", CharacterActionProfileCatalog.ResolveProfileIdForUnit(clone, isMainHero: false, isFemaleHero: false));

            var cloneBranches = SkillTreeSystem.BuildDualTreeForUnit(clone, isFemale: false);
            Assert.AreEqual(2, cloneBranches.Count);
            Assert.AreEqual("CLONE · SOLDADO", cloneBranches[0].TitlePt);
            Assert.IsTrue(cloneBranches[0].Nodes.Exists(n => n.SkillId == "skill_basic_strike"));
            Assert.AreEqual("VANGUARDA", cloneBranches[1].TitlePt);
            Assert.IsTrue(cloneBranches[1].Nodes.Exists(n => n.SkillId == "van_bastion_taunt"));
        }

        private static CombatUnitState PrepareUpgradeableLaminaHero(SplitCharacterModalPanel modal)
        {
            var hero = modal.CurrentUnit;
            hero.Level = 10;
            hero.JobPoints = 500;
            hero.SetSkillRank("anu_corte_soberano", 1);
            hero.SetSkillRank("anu_lamina_astral", 1);
            return hero;
        }
    }
}
