using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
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
                Assert.IsNotNull(panel.Q("skill_tree_dual_canvas"), "Palco dual-tree cósmico deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_starfield_bg"), "Fundo estelar cósmico deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_branch_0"), "Árvore da esquerda (classe) deve existir.");
                Assert.IsNotNull(panel.Q("skill_tree_branch_1"), "Árvore da direita (domínio) deve existir.");
                Assert.IsNotNull(panel.Q("skill_node_anu_corte_soberano"), "Nó raiz Corte Soberano deve estar montado.");
                Assert.IsNotNull(panel.Q("skill_node_anu_espiral_borboleta"), "Nó supremo Espiral da Borboleta deve estar montado.");
                Assert.IsNotNull(panel.Q("skill_node_lock_anu_espiral_borboleta"), "Nó supremo bloqueado deve exibir cadeado vetorial.");
                Assert.IsNotNull(panel.Q("skill_tree_inspector"), "Inspetor inferior de evolução deve existir.");
                Assert.IsNotNull(panel.Q<Button>("skill_tree_upgrade_btn"), "Botão de aprender/evoluir deve existir.");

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
    }
}
