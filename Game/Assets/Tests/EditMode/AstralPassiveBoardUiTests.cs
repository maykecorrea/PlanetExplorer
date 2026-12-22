using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AstralPassiveBoardUiTests
    {
        private static readonly Regex ForbiddenEnglishWords = new Regex(
            @"\b(Strength|Intelligence|Dexterity|Stamina|Points?|Remaining|Rank|Level|Name|Req'd|Details|Next|Power|Max|Buffs|Skill|Swap|SLOTS?|Shield|Protect|Shell|Reraise|Haste|Immune|Knockback|Melee|ATK|SPD|MDEF|ASPD|CRIT|ResElem|ResDebuff|Off)\b");

        [Test]
        public void PassivesTab_RendersGalacticMatrix_47Nodes_Inspector_AndSupportsUnlockResetAndPersistence()
        {
            var holder = new GameObject("AstralPassivesUiTestHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();

                var unit = new CombatUnitState
                {
                    UnitId = "hero_ui_astral",
                    Name = "Astronauta Teste",
                    Level = 15,
                    BaseMaxHp = 320,
                    CurrentHp = 320,
                    BaseMaxMp = 140,
                    CurrentMp = 140,
                    BaseAtk = 36,
                    BaseMag = 30,
                    BaseDef = 20,
                    BaseSpeed = 12
                };

                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, starterUnit: unit);
                modal.Open(CharacterModalTab.Passives);

                Assert.AreEqual(CharacterModalTab.Passives, modal.ActiveTab);
                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(panel.Q("astral_passives_root"), "Raiz da Matriz Astral deve renderizar.");
                Assert.IsNotNull(panel.Q("astral_board_stage"), "Palco do tabuleiro 9x7 deve existir.");
                Assert.IsNotNull(panel.Q("astral_inspector_panel"), "Inspetor direito (Nó | Efeitos) deve existir.");

                var boardsRow = panel.Q("astral_boards_tabs");
                Assert.IsNotNull(boardsRow);
                Assert.AreEqual(5, boardsRow.childCount, "Devem existir 5 abas de constelação no topo.");
                foreach (var bDef in AstralPassiveCatalog.AllBoards)
                {
                    Assert.IsNotNull(boardsRow.Q($"astral_board_icon_{bDef.BoardId}"), $"Ícone visual da constelação {bDef.BoardId} deve existir na aba.");
                    bool isUnlocked = AstralPassiveEvaluator.IsBoardUnlocked(unit, bDef.BoardId);
                    var lockPill = boardsRow.Q($"astral_board_lock_pill_{bDef.BoardId}");
                    if (isUnlocked)
                        Assert.IsNull(lockPill, $"Constelação desbloqueada {bDef.BoardId} não deve exibir badge BLOQUEADO.");
                    else
                    {
                        Assert.IsNotNull(lockPill, $"Constelação bloqueada {bDef.BoardId} deve exibir badge BLOQUEADO na frente.");
                        Assert.IsNotNull(boardsRow.Q($"astral_board_lock_icon_{bDef.BoardId}"), $"Cadeado PNG deve aparecer na aba bloqueada {bDef.BoardId}.");
                        var lockLbl = boardsRow.Q<Label>($"astral_board_lock_label_{bDef.BoardId}");
                        Assert.IsNotNull(lockLbl);
                        Assert.AreEqual("BLOQUEADO", lockLbl.text);
                    }
                }

                var nodesLayer = panel.Q("astral_nodes_layer");
                Assert.IsNotNull(nodesLayer);
                Assert.AreEqual(47, nodesLayer.childCount, "Todos os 47 nós do tabuleiro devem estar montados.");

                // Verifica ausência de palavras em inglês vazadas no modo PT-BR
                foreach (var te in panel.Q("astral_passives_root").Query<TextElement>().ToList())
                {
                    string txt = Regex.Replace(te.text ?? "", "<[^>]+>", "");
                    Assert.IsFalse(ForbiddenEnglishWords.IsMatch(txt), $"Texto em inglês vazado na aba PASSIVAS: '{txt}'");
                }

                // Seleciona e ativa nó adjacente ao Origin
                int ptsBefore = AstralPassiveEvaluator.GetAvailablePoints(unit);
                modal.SelectAstralNode("anu_c3_r3");
                Assert.IsTrue(modal.TryUnlockSelectedAstralNode(), "Ativar nó adjacente pela UI deve funcionar.");
                Assert.AreEqual(ptsBefore - 1, AstralPassiveEvaluator.GetAvailablePoints(unit));

                // Round-trip via Unity JsonUtility garante persistência real nos saves
                string json = JsonUtility.ToJson(unit);
                var restored = JsonUtility.FromJson<CombatUnitState>(json);
                Assert.IsNotNull(restored);
                Assert.IsTrue(AstralPassiveEvaluator.IsNodeActive(restored, "anu_c3_r3"), "Passiva desbloqueada deve sobreviver ao JsonUtility.");

                // Redefinir devolve 100% dos pontos
                int refunded = modal.ResetActiveAstralBoard();
                Assert.AreEqual(1, refunded);
                Assert.AreEqual(ptsBefore, AstralPassiveEvaluator.GetAvailablePoints(unit));

                // Verifica todos os recursos visuais carregáveis via Resources.Load
                Assert.IsNotNull(Resources.Load<StyleSheet>(SplitCharacterModalPanel.PassivesStylesheetResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesTabIconResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesBackdropResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesNodeOriginResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesNodeCommonResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesNodeRareResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesNodeEpicResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesNodeKeystoneResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesBoardIconAnuResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesBoardIconKoorResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesBoardIconVaelResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesBoardIconAureaResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesBoardIconAetherResource));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PassivesBoardLockedIconResource));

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
        public void ActiveNodes_CosmicFireVfx_PainterExists_AndParticleHashIsDeterministicInUnitRange()
        {
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var painter = typeof(SplitCharacterModalPanel).GetMethod("PaintAstralCosmicFire", flags);
            Assert.IsNotNull(painter, "Fogo Cósmico atrás dos nós ativos precisa existir (PaintAstralCosmicFire).");

            var hash = typeof(SplitCharacterModalPanel).GetMethod("AstralFireHash01", flags);
            Assert.IsNotNull(hash);

            float min = 1f, max = 0f;
            for (int n = 0; n < 2000; n++)
            {
                float a = (float)hash.Invoke(null, new object[] { n * 131 + 7 });
                float b = (float)hash.Invoke(null, new object[] { n * 131 + 7 });
                Assert.AreEqual(a, b, "Hash das partículas deve ser determinístico.");
                Assert.GreaterOrEqual(a, 0f);
                Assert.Less(a, 1f);
                min = Mathf.Min(min, a);
                max = Mathf.Max(max, a);
            }
            Assert.Less(min, 0.05f, "Brasas/chamas precisam de distribuição ampla.");
            Assert.Greater(max, 0.95f, "Brasas/chamas precisam de distribuição ampla.");
        }
    }
}
