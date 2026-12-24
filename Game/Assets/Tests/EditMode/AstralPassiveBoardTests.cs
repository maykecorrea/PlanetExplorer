using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AstralPassiveBoardTests
    {
        private static CombatUnitState CreateHero(int level, int bonusPoints = 0)
        {
            return new CombatUnitState
            {
                UnitId = "hero_astral_test",
                Name = "Explorador Astral",
                Level = level,
                BaseMaxHp = 300,
                CurrentHp = 300,
                BaseMaxMp = 120,
                CurrentMp = 120,
                BaseAtk = 40,
                BaseMag = 35,
                BaseDef = 22,
                BaseSpeed = 14,
                BonusAstralPassivePoints = bonusPoints
            };
        }

        [Test]
        public void Catalog_HasFiveBoards_With47ConnectedNodesEach_Total235UniqueNodes()
        {
            var boards = AstralPassiveCatalog.AllBoards;
            Assert.AreEqual(5, boards.Count, "A Matriz Astral deve ter exatamente 5 constelações.");

            var globalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int expectedRequiredLevelsSum = 5 + 12 + 22 + 35 + 50;
            int actualRequiredLevelsSum = 0;

            for (int b = 0; b < boards.Count; b++)
            {
                var board = boards[b];
                actualRequiredLevelsSum += board.RequiredLevel;
                Assert.AreEqual(47, board.Nodes.Count, $"Tabuleiro {board.BoardId} deve ter 47 nós.");

                int origins = 0, commons = 0, rares = 0, epics = 0, keystones = 0;
                for (int i = 0; i < board.Nodes.Count; i++)
                {
                    var n = board.Nodes[i];
                    Assert.IsTrue(globalIds.Add(n.Id), $"ID duplicado na Matriz Astral: {n.Id}");
                    Assert.IsNotEmpty(n.TitlePt);
                    Assert.IsNotEmpty(n.TitleEn);
                    Assert.IsNotEmpty(n.DescriptionPt);
                    Assert.IsNotEmpty(n.DescriptionEn);

                    switch (n.Tier)
                    {
                        case AstralNodeTier.Origin:
                            origins++;
                            Assert.AreEqual(AstralPassiveBoardDefinition.OriginCol, n.Col);
                            Assert.AreEqual(AstralPassiveBoardDefinition.OriginRow, n.Row);
                            Assert.AreEqual(0, n.PointCost);
                            break;
                        case AstralNodeTier.Common:
                            commons++;
                            Assert.AreEqual(1, n.PointCost);
                            break;
                        case AstralNodeTier.Rare:
                            rares++;
                            Assert.AreEqual(2, n.PointCost);
                            break;
                        case AstralNodeTier.Epic:
                            epics++;
                            Assert.AreEqual(3, n.PointCost);
                            break;
                        case AstralNodeTier.Keystone:
                            keystones++;
                            Assert.AreEqual(4, n.PointCost);
                            Assert.Greater(n.KeystoneInternalCooldownSeconds, 0f);
                            break;
                    }
                }

                Assert.AreEqual(1, origins, $"{board.BoardId}: 1 Origem.");
                Assert.AreEqual(22, commons, $"{board.BoardId}: 22 Comuns.");
                Assert.AreEqual(16, rares, $"{board.BoardId}: 16 Raros.");
                Assert.AreEqual(4, epics, $"{board.BoardId}: 4 Épicos.");
                Assert.AreEqual(4, keystones, $"{board.BoardId}: 4 Pedras-Chave.");

                // Verifica simetria espelhada 100% (horizontal e vertical) de raridades na grade 9x7
                var byCoord = new Dictionary<(int c, int r), AstralNodeTier>();
                for (int i = 0; i < board.Nodes.Count; i++)
                    byCoord[(board.Nodes[i].Col, board.Nodes[i].Row)] = board.Nodes[i].Tier;
                foreach (var kv in byCoord)
                {
                    int mc = (AstralPassiveBoardDefinition.GridColumns - 1) - kv.Key.c;
                    int mr = (AstralPassiveBoardDefinition.GridRows - 1) - kv.Key.r;
                    Assert.IsTrue(byCoord.TryGetValue((mc, kv.Key.r), out var hTier) && hTier == kv.Value,
                        $"{board.BoardId}: simetria horizontal quebrada em ({kv.Key.c},{kv.Key.r}).");
                    Assert.IsTrue(byCoord.TryGetValue((kv.Key.c, mr), out var vTier) && vTier == kv.Value,
                        $"{board.BoardId}: simetria vertical quebrada em ({kv.Key.c},{kv.Key.r}).");
                }

                // Verifica 100% de conectividade BFS a partir do Núcleo de Origem
                var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var queue = new Queue<string>();
                visited.Add(board.OriginNodeId);
                queue.Enqueue(board.OriginNodeId);
                while (queue.Count > 0)
                {
                    string cur = queue.Dequeue();
                    foreach (string nb in board.Adjacency[cur])
                    {
                        if (visited.Add(nb))
                            queue.Enqueue(nb);
                    }
                }
                Assert.AreEqual(47, visited.Count, $"Todos os 47 nós de {board.BoardId} devem ser alcançáveis por BFS a partir da Origem.");
            }

            Assert.AreEqual(235, globalIds.Count, "Total global deve ser 235 nós únicos.");
            Assert.AreEqual(expectedRequiredLevelsSum, actualRequiredLevelsSum);
        }

        [Test]
        public void LevelGating_UnlocksOriginAutomatically_AndBlocksHigherBoardsUntilRequiredLevel()
        {
            var lowHero = CreateHero(level: 4);
            Assert.IsFalse(AstralPassiveEvaluator.IsBoardUnlocked(lowHero, AstralBoardId.AnuStellarForge));
            var anu = AstralPassiveCatalog.GetBoard(AstralBoardId.AnuStellarForge);
            Assert.IsFalse(AstralPassiveEvaluator.IsNodeActive(lowHero, anu.OriginNodeId));
            Assert.IsFalse(AstralPassiveEvaluator.CanUnlockNode(lowHero, "anu_c3_r3", out var lockedReason));
            Assert.AreEqual(AstralUnlockFailureReason.BoardLevelLocked, lockedReason);

            var lv5Hero = CreateHero(level: 5);
            Assert.IsTrue(AstralPassiveEvaluator.IsBoardUnlocked(lv5Hero, AstralBoardId.AnuStellarForge));
            Assert.IsFalse(AstralPassiveEvaluator.IsBoardUnlocked(lv5Hero, AstralBoardId.KoorRockAegis));
            Assert.IsTrue(AstralPassiveEvaluator.IsNodeActive(lv5Hero, anu.OriginNodeId), "Núcleo de Origem ativa automaticamente ao atingir o Nv. 5.");
            Assert.Greater(AstralPassiveEvaluator.GetAvailablePoints(lv5Hero), 0, "Herói Nv. 5 já recebe Pontos Astrais retroativos.");
        }

        [Test]
        public void AdjacencyAndBudget_EnforcesConnectedExpansion_AndDeductsPointsAccurately()
        {
            var hero = CreateHero(level: 10);
            int startPoints = AstralPassiveEvaluator.GetAvailablePoints(hero);
            Assert.GreaterOrEqual(startPoints, 10);

            // Nó distante (canto Keystone) não pode ser comprado sem ligação adjacente
            Assert.IsFalse(AstralPassiveEvaluator.TryUnlockNode(hero, "anu_c0_r0", out var farReason));
            Assert.AreEqual(AstralUnlockFailureReason.NotAdjacentToActiveNode, farReason);

            // Nó adjacente ao Origin (4,3) -> (3,3) é Comum (custo 1)
            Assert.IsTrue(AstralPassiveEvaluator.TryUnlockNode(hero, "anu_c3_r3", out var okReason));
            Assert.AreEqual(AstralUnlockFailureReason.None, okReason);
            Assert.IsTrue(AstralPassiveEvaluator.IsNodeActive(hero, "anu_c3_r3"));
            Assert.AreEqual(startPoints - 1, AstralPassiveEvaluator.GetAvailablePoints(hero));

            // Tentar desbloquear novamente falha com AlreadyUnlocked
            Assert.IsFalse(AstralPassiveEvaluator.TryUnlockNode(hero, "anu_c3_r3", out var dupReason));
            Assert.AreEqual(AstralUnlockFailureReason.AlreadyUnlocked, dupReason);

            // Sem pontos disponíveis falha com InsufficientAstralPoints
            var poorHero = CreateHero(level: 5);
            // Gasta os pontos existentes em nós adjacentes até zerar
            AstralPassiveEvaluator.TryUnlockAllAffordableInBoard(poorHero, AstralBoardId.AnuStellarForge);
            Assert.AreEqual(0, AstralPassiveEvaluator.GetAvailablePoints(poorHero));
            var anu = AstralPassiveCatalog.GetBoard(AstralBoardId.AnuStellarForge);
            AstralPassiveNodeDefinition nextAdj = null;
            for (int i = 0; i < anu.Nodes.Count; i++)
            {
                var n = anu.Nodes[i];
                if (!AstralPassiveEvaluator.IsNodeActive(poorHero, n.Id) && AstralPassiveEvaluator.IsAdjacentToActiveNode(poorHero, n))
                {
                    nextAdj = n;
                    break;
                }
            }
            Assert.IsNotNull(nextAdj);
            Assert.IsFalse(AstralPassiveEvaluator.CanUnlockNode(poorHero, nextAdj.Id, out var poorReason));
            Assert.AreEqual(AstralUnlockFailureReason.InsufficientAstralPoints, poorReason);
        }

        [Test]
        public void SafeRefund_AllowsLeafRefund_BlocksBridgeRefund_AndResetBoardRefunds100Percent()
        {
            var hero = CreateHero(level: 20);
            int initialPts = AstralPassiveEvaluator.GetAvailablePoints(hero);

            // Abre trilha linear: Origin (4,3) -> (3,3) Common (1pt) -> (2,3) Rare (2pts) -> (1,3) Common (1pt)
            Assert.IsTrue(AstralPassiveEvaluator.TryUnlockNode(hero, "anu_c3_r3", out _));
            Assert.IsTrue(AstralPassiveEvaluator.TryUnlockNode(hero, "anu_c2_r3", out _));
            Assert.IsTrue(AstralPassiveEvaluator.TryUnlockNode(hero, "anu_c1_r3", out _));
            Assert.AreEqual(initialPts - 4, AstralPassiveEvaluator.GetAvailablePoints(hero));

            // Nó ponte (3,3) e (2,3) NÃO podem ser removidos enquanto (1,3) depender deles
            Assert.IsFalse(AstralPassiveEvaluator.CanRefundNode(hero, "anu_c3_r3"));
            Assert.IsFalse(AstralPassiveEvaluator.TryRefundNode(hero, "anu_c3_r3"));
            Assert.IsFalse(AstralPassiveEvaluator.CanRefundNode(hero, "anu_c2_r3"));

            // Nó folha (1,3) PODE ser reembolsado com segurança
            Assert.IsTrue(AstralPassiveEvaluator.CanRefundNode(hero, "anu_c1_r3"));
            Assert.IsTrue(AstralPassiveEvaluator.TryRefundNode(hero, "anu_c1_r3"));
            Assert.AreEqual(initialPts - 3, AstralPassiveEvaluator.GetAvailablePoints(hero));

            // Agora (2,3) virou folha e pode ser reembolsado também
            Assert.IsTrue(AstralPassiveEvaluator.CanRefundNode(hero, "anu_c2_r3"));

            // Reset do tabuleiro inteiro devolve 100% dos pontos gastos
            int refunded = AstralPassiveEvaluator.ResetBoard(hero, AstralBoardId.AnuStellarForge);
            Assert.AreEqual(3, refunded);
            Assert.AreEqual(initialPts, AstralPassiveEvaluator.GetAvailablePoints(hero));
            Assert.AreEqual(1, AstralPassiveEvaluator.GetActiveNodeCountInBoard(hero, AstralBoardId.AnuStellarForge), "Apenas o Núcleo de Origem permanece ativo.");
        }

        [Test]
        public void UnlockAllAffordableInBoard_ExpandsValidConnectedFrontierWithinBudget()
        {
            var hero = CreateHero(level: 15);
            int startPts = AstralPassiveEvaluator.GetAvailablePoints(hero);
            int unlocked = AstralPassiveEvaluator.TryUnlockAllAffordableInBoard(hero, AstralBoardId.AnuStellarForge);

            Assert.Greater(unlocked, 3);
            Assert.LessOrEqual(AstralPassiveEvaluator.GetSpentPoints(hero), startPts);
            Assert.AreEqual(1 + unlocked, AstralPassiveEvaluator.GetActiveNodeCountInBoard(hero, AstralBoardId.AnuStellarForge));
        }

        [Test]
        public void StrictBalanceCaps_NeverExceedAstralPassiveCaps_EvenWithAll235NodesForcedActive()
        {
            // Mesmo forçando TODOS os 235 nós das 5 constelações ativos simultaneamente,
            // nenhum bônus jamais ultrapassa os tetos equilibrados de AstralPassiveCaps!
            var maxedHero = CreateHero(level: 80, bonusPoints: 9999);
            foreach (var node in AstralPassiveCatalog.EnumerateAllNodes())
            {
                if (node.Tier != AstralNodeTier.Origin)
                    maxedHero.UnlockedPassiveNodeIds.Add(node.Id);
            }

            var totals = AstralPassiveEvaluator.EvaluateTotals(maxedHero);
            Assert.AreEqual(235, totals.ActiveNodeCount);
            Assert.AreEqual(20, totals.ActiveKeystoneCount);

            Assert.LessOrEqual(totals.BonusMaxHp, AstralPassiveCaps.MaxBonusHp);
            Assert.LessOrEqual(totals.BonusMaxMp, AstralPassiveCaps.MaxBonusMp);
            Assert.LessOrEqual(totals.BonusAtk, AstralPassiveCaps.MaxBonusAtk);
            Assert.LessOrEqual(totals.BonusMag, AstralPassiveCaps.MaxBonusMag);
            Assert.LessOrEqual(totals.BonusDef, AstralPassiveCaps.MaxBonusDef);
            Assert.LessOrEqual(totals.BonusSpeed, AstralPassiveCaps.MaxBonusSpeed);

            Assert.LessOrEqual(totals.PhysicalDamageBonusPercent, AstralPassiveCaps.MaxPhysicalDamageBonus + 0.0001f);
            Assert.LessOrEqual(totals.MagicalDamageBonusPercent, AstralPassiveCaps.MaxMagicalDamageBonus + 0.0001f);
            Assert.LessOrEqual(totals.AllDamageReductionPercent, AstralPassiveCaps.MaxAllDamageReduction + 0.0001f);
            Assert.LessOrEqual(totals.PhysicalDamageReductionPercent, AstralPassiveCaps.MaxPhysicalDamageReduction + 0.0001f);
            Assert.LessOrEqual(totals.CritChanceBonus, AstralPassiveCaps.MaxCritChanceBonus + 0.0001f);
            Assert.LessOrEqual(totals.CritDamageBonusPercent, AstralPassiveCaps.MaxCritDamageBonus + 0.0001f);
            Assert.LessOrEqual(totals.HitChanceBonus, AstralPassiveCaps.MaxHitChanceBonus + 0.0001f);
            Assert.LessOrEqual(totals.EvasionBonus, AstralPassiveCaps.MaxEvasionBonus + 0.0001f);
            Assert.LessOrEqual(totals.AttackSpeedBonusPercent, AstralPassiveCaps.MaxAttackSpeedBonus + 0.0001f);
            Assert.LessOrEqual(totals.CooldownReductionPercent, AstralPassiveCaps.MaxCooldownReduction + 0.0001f);
            Assert.LessOrEqual(totals.FastCastBonusPercent, AstralPassiveCaps.MaxFastCastBonus + 0.0001f);
            Assert.LessOrEqual(totals.MpCostDiscountPercent, AstralPassiveCaps.MaxMpCostDiscount + 0.0001f);
            Assert.LessOrEqual(totals.DefPenetrationPercent, AstralPassiveCaps.MaxDefPenetration + 0.0001f);
            Assert.LessOrEqual(totals.MDefPenetrationPercent, AstralPassiveCaps.MaxMDefPenetration + 0.0001f);
            Assert.LessOrEqual(totals.HealingBonusPercent, AstralPassiveCaps.MaxHealingBonus + 0.0001f);
            Assert.LessOrEqual(totals.ElementalResistPercent, AstralPassiveCaps.MaxElementalResist + 0.0001f);
            Assert.LessOrEqual(totals.DebuffResistPercent, AstralPassiveCaps.MaxDebuffResist + 0.0001f);
            Assert.LessOrEqual(totals.HpRegenPerRoundPercent, AstralPassiveCaps.MaxHpRegenPerRound + 0.0001f);
            Assert.LessOrEqual(totals.MpRegenPerRoundPercent, AstralPassiveCaps.MaxMpRegenPerRound + 0.0001f);
            Assert.LessOrEqual(totals.ReflectMeleePercent, AstralPassiveCaps.MaxReflectMelee + 0.0001f);
            Assert.LessOrEqual(totals.ExecuteBelow50HpBonusPercent, AstralPassiveCaps.MaxExecuteBelow50 + 0.0001f);

            // Garante que redução total no GearPassiveSummary jamais torna o personagem invencível (>= 0.90)
            var gear = GearPassiveEffectsEngine.Evaluate(maxedHero);
            Assert.GreaterOrEqual(gear.AllDamageTakenMult, 0.90f - 0.0001f);
            Assert.LessOrEqual(gear.AllElementalResistPercent, AstralPassiveCaps.MaxElementalResist + 0.0001f, "Sem contagem dupla de Resistência Elemental.");
            Assert.LessOrEqual(gear.DebuffResistPercent, AstralPassiveCaps.MaxDebuffResist + 0.0001f, "Sem contagem dupla de Resistência a Debuffs.");
        }

        [Test]
        public void CombatWiring_AppliesToUnitStats_GearPassives_CastTime_FFXICombatant_AndCombatPower_WithoutDoubleCounting()
        {
            var baseline = CreateHero(level: 30);
            var invested = CreateHero(level: 30);

            int baseHp = baseline.MaxHp;
            int baseMp = baseline.MaxMp;
            int baseAtk = baseline.EffectiveAtk;
            int baseDef = baseline.EffectiveDef;
            int baseCp = CombatPowerCalculator.Compute(baseline);
            float baseCast = SkillCastRules.ComputeEffectiveCastSeconds(baseline, 2.0f);

            // Investe em Anu (ATQ/Crit), Koor (HP/DEF/Res) e Vael (CDR/FastCast)
            AstralPassiveEvaluator.TryUnlockAllAffordableInBoard(invested, AstralBoardId.AnuStellarForge);
            invested.BonusAstralPassivePoints = 40;
            AstralPassiveEvaluator.TryUnlockAllAffordableInBoard(invested, AstralBoardId.KoorRockAegis);
            AstralPassiveEvaluator.TryUnlockAllAffordableInBoard(invested, AstralBoardId.VaelTemporalFlow);

            Assert.Greater(invested.MaxHp, baseHp);
            Assert.Greater(invested.MaxMp, baseMp);
            Assert.Greater(invested.EffectiveAtk, baseAtk);
            Assert.Greater(invested.EffectiveDef, baseDef);
            Assert.Greater(CombatPowerCalculator.Compute(invested), baseCp);

            float fasterCast = SkillCastRules.ComputeEffectiveCastSeconds(invested, 2.0f);
            Assert.Less(fasterCast, baseCast, "Passivas de Vel. de Conjuração reduzem o tempo real de cast.");

            // Verifica sincronização real com FFXICombatant e paridade exata sem double-count
            var combatant = new FFXICombatant { UnitId = "hero_ffxi", Name = "Explorador", IsPlayerTeam = true };
            combatant.SyncFromCombatUnit(invested);
            Assert.IsNotNull(combatant.AstralPassives);
            Assert.Greater(combatant.AstralPassives.ActiveNodeCount, 10);

            var unitGear = GearPassiveEffectsEngine.Evaluate(invested);
            var arenaGear = RealTimeTacticalCombatEngine.EvaluateCombatantGear(combatant);
            Assert.AreEqual(unitGear.CooldownReductionPercent, arenaGear.CooldownReductionPercent, 0.0001f);
            Assert.AreEqual(unitGear.AllElementalResistPercent, arenaGear.AllElementalResistPercent, 0.0001f);
            Assert.AreEqual(unitGear.DebuffResistPercent, arenaGear.DebuffResistPercent, 0.0001f);
            Assert.AreEqual(invested.ActiveAstralPassiveBonuses.ElementalResistPercent, unitGear.AllElementalResistPercent, 0.0001f);
            Assert.AreEqual(invested.ActiveAstralPassiveBonuses.DebuffResistPercent, unitGear.DebuffResistPercent, 0.0001f);
        }

        [Test]
        public void UiAssets_AllSevenTextures_Stylesheet_AndPassivesTabExistOnDisk()
        {
            string repoRoot = FindRepoRoot();
            string[] expectedFiles =
            {
                "Game/Assets/Resources/Textures/UI/Tabs/tab_passives_icon.png",
                "Game/Assets/Resources/Textures/UI/Passives/bg_astral_passive_sanctum.png",
                "Game/Assets/Resources/Textures/UI/Passives/node_socket_origin.png",
                "Game/Assets/Resources/Textures/UI/Passives/node_socket_common.png",
                "Game/Assets/Resources/Textures/UI/Passives/node_socket_rare.png",
                "Game/Assets/Resources/Textures/UI/Passives/node_socket_epic.png",
                "Game/Assets/Resources/Textures/UI/Passives/node_socket_keystone.png",
                "Game/Assets/Resources/Textures/UI/Passives/board_icon_anu.png",
                "Game/Assets/Resources/Textures/UI/Passives/board_icon_koor.png",
                "Game/Assets/Resources/Textures/UI/Passives/board_icon_vael.png",
                "Game/Assets/Resources/Textures/UI/Passives/board_icon_aurea.png",
                "Game/Assets/Resources/Textures/UI/Passives/board_icon_aether.png",
                "Game/Assets/Resources/Textures/UI/Passives/icon_board_locked.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_atk.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_mag.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_def.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_hp.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_mp.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_crit.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_speed.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_accuracy.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_cooldown.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_penetration.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_heal_ward.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_keystone_crown.png",
                "Game/Assets/Resources/Textures/UI/Passives/Icons/glyph_origin_star.png",
                "Game/Assets/Resources/UI/AstralPassiveBoard.uss",
                "Game/Assets/Scripts/Core/Combat/AstralPassiveBoardSystem.cs",
                "Game/Assets/Scripts/Presentation/UI/SplitCharacterModalPanel.PassivesTab.cs"
            };

            for (int i = 0; i < expectedFiles.Length; i++)
            {
                string fullPath = Path.Combine(repoRoot, expectedFiles[i]);
                Assert.IsTrue(File.Exists(fullPath), $"Arquivo obrigatório ausente: {expectedFiles[i]}");
                Assert.IsTrue(File.Exists(fullPath + ".meta"), $"Arquivo .meta ausente: {expectedFiles[i]}.meta");
            }
        }

        private static string FindRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets")))
                    return dir;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return "/home/antigravity/maykecorrea/PlanetExplorer";
        }
    }
}
