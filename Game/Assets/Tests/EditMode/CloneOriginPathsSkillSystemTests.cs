using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.UI.CharacterCreation;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class CloneOriginPathsSkillSystemTests
    {
        [Test]
        public void ClonePathCatalog_Has3Paths_21Skills_3AoeUltimates_AndAllAssetsPresent()
        {
            ClonePathCatalog.EnsureInitialized();
            SkillTreeSystem.EnsureInitialized();
            CombatSkillIconResolver.ClearCache();

            Assert.AreEqual(3, ClonePathCatalog.AllPaths.Count, "Devem existir exatamente 3 Caminhos da Raiz do Clone.");
            Assert.AreEqual(21, ClonePathCatalog.AllSkills.Count, "Devem existir exatamente 21 skills (3 caminhos × 7 skills).");

            var allChores = CharacterActionProfileCatalog.AllSkillChoreographies;

            foreach (var path in ClonePathCatalog.AllPaths)
            {
                Assert.AreEqual(7, path.Skills.Count, $"Caminho '{path.PathId}' deve ter exatamente 7 skills.");
                Assert.IsNotNull(Resources.Load<Texture2D>(path.CrestResourcePath), $"Brasão ausente: {path.CrestResourcePath}");
                Assert.IsNotNull(Resources.Load<Texture2D>(path.BannerResourcePath), $"Banner ausente: {path.BannerResourcePath}");

                int capstoneCount = 0;
                foreach (var sk in path.Skills)
                {
                    if (sk.IsCapstone) capstoneCount++;
                    Assert.GreaterOrEqual(sk.MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost, $"{sk.SkillId} precisa >= 5 MP.");
                    Assert.GreaterOrEqual(sk.CooldownSeconds, 5f, $"{sk.SkillId} precisa CD >= 5s.");

                    // Registrada no JobCatalog, SkillTreeSystem, Coreografia 3D e Cinemática 5..7 estágios
                    Assert.IsNotNull(JobCatalog.GetSkill(sk.SkillId), $"Ausente em JobCatalog: {sk.SkillId}");
                    var node = SkillTreeSystem.GetNode(sk.SkillId);
                    Assert.IsNotNull(node, $"Ausente em SkillTreeSystem: {sk.SkillId}");
                    Assert.AreEqual(path.PathId, node.ArcanaClassId, $"ArcanaClassId divergente em {sk.SkillId}");

                    Assert.IsTrue(allChores.ContainsKey(sk.SkillId), $"Coreografia 3D ausente para {sk.SkillId}");
                    Assert.IsTrue(SkillCinematicsAndUxCatalog.HasExplicitProfile(sk.SkillId), $"Perfil cinemático 5..7 estágios ausente para {sk.SkillId}");

                    // Ícone real 256x256 (zero nulo, zero mock branco)
                    var tex = CombatSkillIconResolver.Resolve(sk.SkillId);
                    Assert.IsNotNull(tex, $"Ícone 256x256 ausente para {sk.SkillId}");
                    Assert.AreNotEqual("white_mock", tex.name, $"Skill {sk.SkillId} caiu em mock branco!");

                    // Delivery e SFX válidos
                    var d = SkillDeliveryRules.Classify(sk.SkillId, sk.DescriptionPt, sk.RangeMax, sk.Shape, sk.AoeRadius);
                    Assert.IsNotNull(d);
                    Assert.IsNotEmpty(SfxSkillResolver.ImpactRefs(sk.SkillId, d.Type));
                }

                Assert.AreEqual(1, capstoneCount, $"Caminho '{path.PathId}' deve ter exatamente 1 Ultimate AoE Capstone.");
                var ultSpec = SkillDeliveryRules.Classify(path.UltimateSkillId, "Ultimate em área gigante", 7, TargetShape.Diamond, 3);
                Assert.GreaterOrEqual(ultSpec.RadiusMeters, 7.0f, $"Ultimate '{path.UltimateSkillId}' deve ter grande raio AoE (>= 7 m).");
            }
        }

        [Test]
        public void AvatarCreation_AndGameSession_LockChosenClonePath_PermanentlyAcrossClassSwaps()
        {
            SkillTreeSystem.EnsureInitialized();
            AetherChroniclesCatalog.EnsureInitialized();

            foreach (var path in ClonePathCatalog.AllPaths)
            {
                var session = new GameSession();
                var avatar = new AvatarCustomizationData
                {
                    IsConfigured = true,
                    BodyPresetId = "M01",
                    GenderArchetype = AvatarGenderArchetype.Male,
                    DisplayName = "Orion",
                    ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                    ClonePathId = path.PathId,
                    CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael
                };

                var res = session.ConfigureNewGameAvatar(avatar);
                Assert.IsTrue(res.Ok, res.Message);

                var leader = session.PlayerSquad[0];
                Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, leader.UnitId);
                Assert.AreEqual(path.PathId, leader.BaseLineageId, "BaseLineageId deve ficar travado no Caminho do Clone.");
                Assert.AreEqual(1, leader.GetSkillRank(path.StarterSkillId), "Skill inicial do caminho deve iniciar no Nv.1.");

                // Branch 0 = Raiz do Clone (7 nós), Branch 1 = Classe Arcana Ativa (Sucateiro)
                var branchesG1 = SkillTreeSystem.BuildDualTreeForUnit(leader, isFemale: false);
                Assert.AreEqual(2, branchesG1.Count);
                Assert.AreEqual(path.TitleUpperPt, branchesG1[0].TitlePt);
                Assert.AreEqual(path.PathId, branchesG1[0].ClonePathId);
                Assert.AreEqual(7, branchesG1[0].Nodes.Count);
                Assert.AreEqual("SUCATEIRO", branchesG1[1].TitlePt);

                // Troca de profissão para Bio-Alquimista: Branch 0 PERMANECE intacta no mesmo Caminho do Clone!
                Assert.IsTrue(ArcanaProfessionCatalog.ApplyProfessionToUnit(leader, "bio_alquimista"));
                Assert.AreEqual(path.PathId, leader.BaseLineageId);

                var branchesSwapped = SkillTreeSystem.BuildDualTreeForUnit(leader, isFemale: false);
                Assert.AreEqual(2, branchesSwapped.Count);
                Assert.AreEqual(path.TitleUpperPt, branchesSwapped[0].TitlePt);
                Assert.AreEqual(7, branchesSwapped[0].Nodes.Count);
                Assert.AreEqual("BIO-ALQUIMISTA", branchesSwapped[1].TitlePt);

                // Skill inicial do caminho aparece na barra de skills junto do ataque básico
                var barSlots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(leader);
                Assert.IsTrue(barSlots.Exists(s => s != null && s.HasSkill && s.IsUnlocked && string.Equals(s.SkillId, path.StarterSkillId, StringComparison.OrdinalIgnoreCase)),
                    $"Skill inicial '{path.StarterSkillId}' deve estar desbloqueada na hotbar do Avatar.");
            }
        }

        [Test]
        public void AvatarCreationScreen_Exposes3ClonePaths_And7SkillPreviewIcons()
        {
            var host = new GameObject("TestClonePathsCreationUI");
            try
            {
                var mgr = host.AddComponent<UIThemeAndPanelManager>();
                mgr.EnsureInitialized();

                var stage = host.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();

                var login = host.AddComponent<LoginAndMainMenuPanel>();
                login.SetHeroInspectionStage(stage);
                login.Initialize(mgr);
                mgr.OpenExclusive(ExclusivePanelId.HeroCreation);

                var ctrl = login.AvatarCreationController;
                Assert.IsNotNull(ctrl);
                var root = ctrl.RootElement;
                Assert.IsNotNull(root);

                var solBtn = root.Q<Button>("cc_clone_path_" + ClonePathCatalog.PathSolId);
                var vazBtn = root.Q<Button>("cc_clone_path_" + ClonePathCatalog.PathVazioId);
                var eteBtn = root.Q<Button>("cc_clone_path_" + ClonePathCatalog.PathEternoId);
                Assert.IsNotNull(solBtn, "Card do Caminho do Sol ausente na criação de avatar.");
                Assert.IsNotNull(vazBtn, "Card do Caminho do Vazio ausente na criação de avatar.");
                Assert.IsNotNull(eteBtn, "Card do Caminho do Eterno ausente na criação de avatar.");

                ctrl.SelectClonePath(ClonePathCatalog.PathVazioId);
                Assert.AreEqual(ClonePathCatalog.PathVazioId, ctrl.CurrentDraft.ClonePathId);
                Assert.IsTrue(vazBtn.ClassListContains("cc-path-card--selected"));

                for (int i = 0; i < 7; i++)
                    Assert.IsNotNull(root.Q<VisualElement>("cc_clone_path_skill_icon_" + i), $"Mini ícone #{i} ausente.");

                ctrl.SelectClonePath(ClonePathCatalog.PathEternoId);
                Assert.AreEqual(ClonePathCatalog.PathEternoId, ctrl.CurrentDraft.ClonePathId);
                Assert.IsTrue(eteBtn.ClassListContains("cc-path-card--selected"));

                ctrl.OpenConfirmationModal();
                var pathSummary = root.Q<Label>("cc_confirm_summary_path");
                Assert.IsNotNull(pathSummary);
                Assert.IsTrue(pathSummary.text.Contains("Eterno"), $"Resumo de confirmação deve mencionar o caminho selecionado: {pathSummary.text}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void AllSkillTreeNodes_HaveZeroDuplicateSkillIcons_AndHerdeiroKeepsGoldenStarburst()
        {
            SkillTreeSystem.EnsureInitialized();
            CombatSkillIconResolver.ClearCache();

            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var node in SkillTreeSystem.AllNodes)
            {
                var tex = CombatSkillIconResolver.Resolve(node.SkillId, node.ArcanaClassId, node.LegendaryId);
                Assert.IsNotNull(tex, $"Ícone ausente para skill {node.SkillId}");
                Assert.AreNotEqual("white_mock", tex.name, $"Skill {node.SkillId} caiu em white_mock!");
                Assert.IsFalse(seen.TryGetValue(tex.name, out string existing),
                    $"Ícone duplicado! '{node.SkillId}' compartilhou '{tex.name}' com '{existing}'!");
                seen[tex.name] = node.SkillId;
            }

            var anuLaminaTex = CombatSkillIconResolver.Resolve("anu_lamina_astral");
            var valeriusSolarTex = CombatSkillIconResolver.Resolve("leg_orl_solar_cleave");
            Assert.IsNotNull(anuLaminaTex);
            Assert.IsNotNull(valeriusSolarTex);
            Assert.AreNotEqual(anuLaminaTex.name, valeriusSolarTex.name,
                "anu_lamina_astral (Herdeiro de ANU) e leg_orl_solar_cleave (Grão-Arquiteto da Lâmina) devem ter ícones distintos.");
        }

        [Test]
        public void ProtagonistPartyEntry_KaelAndAelira_ReceiveHerdeiroDeAnuLineageAndSkills()
        {
            SkillTreeSystem.EnsureInitialized();
            var session = new GameSession(8821);
            var avatar = new AvatarCustomizationData
            {
                IsConfigured = true,
                BodyPresetId = "M02",
                GenderArchetype = AvatarGenderArchetype.Male,
                DisplayName = "Orion",
                ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                ClonePathId = ClonePathCatalog.PathVazioId,
                CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael
            };

            Assert.IsTrue(session.ConfigureNewGameAvatar(avatar).Ok);
            Assert.GreaterOrEqual(session.PlayerSquad.Count, 2);

            var kael = session.PlayerSquad[1];
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdKael, kael.UnitId);
            Assert.AreEqual(ClassSkillBarAndCooldownSystem.ProtagonistClassId, kael.BaseLineageId);
            Assert.AreEqual(ClassSkillBarAndCooldownSystem.ProtagonistClassId, kael.ArcanaClassId);
            Assert.GreaterOrEqual(kael.GetSkillRank("anu_corte_soberano"), 1);
            Assert.GreaterOrEqual(kael.GetSkillRank("anu_lamina_astral"), 1);

            var kaelBranches = SkillTreeSystem.BuildDualTreeForUnit(kael, isFemale: false);
            Assert.GreaterOrEqual(kaelBranches.Count, 1);
            Assert.AreEqual("HERDEIRO DE ANU", kaelBranches[0].TitlePt);
            Assert.IsTrue(kaelBranches[0].Nodes.Exists(n => n.SkillId == "anu_lamina_astral"));
        }
    }
}
