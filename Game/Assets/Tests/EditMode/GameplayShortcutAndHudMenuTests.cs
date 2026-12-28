using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Tests.EditMode
{
    public class GameplayShortcutAndHudMenuTests
    {
        [SetUp]
        public void SetUp()
        {
            GameInputBindings.UseStore(new MemoryInputBindingStore(), "tab_hotkeys_test");
            GameInputBindings.ResetTextFocusCacheForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameInputBindings.UseStore(new MemoryInputBindingStore(), InputBindingMap.DefaultAccountId);
            GameInputBindings.ResetTextFocusCacheForTests();
        }

        [Test]
        public void TabKeys_FollowRpgConventions_AndAreFreeOfDefaultConflicts()
        {
            var map = new InputBindingMap();
            Assert.AreEqual(Key.I, map.GetKey(GameInputAction.Inventory));
            Assert.AreEqual(Key.C, map.GetKey(GameInputAction.CharacterSheet));
            Assert.AreEqual(Key.K, map.GetKey(GameInputAction.SkillTree));
            Assert.AreEqual(Key.P, map.GetKey(GameInputAction.Attributes));
            Assert.AreEqual(Key.O, map.GetKey(GameInputAction.Equipment));
            Assert.AreEqual(Key.F6, map.GetKey(GameInputAction.Consumables));
            Assert.AreEqual(Key.None, map.GetKey(GameInputAction.Bestiary));
            Assert.IsFalse(InputBindingMap.SupportsKeyboardShortcut(GameInputAction.Bestiary));
            Assert.AreEqual("Clique", map.KeycapOf(GameInputAction.Bestiary));
            Assert.IsFalse(map.TryRebind(GameInputAction.Bestiary, Key.B, out _));
            Assert.AreEqual(Key.None, map.GetKey(GameInputAction.Bestiary));
            map.LoadJson("{\"accountId\":\"legacy\",\"keys\":{\"Bestiary\":\"B\"}}");
            Assert.AreEqual(Key.None, map.GetKey(GameInputAction.Bestiary));
            Assert.AreEqual(Key.J, map.GetKey(GameInputAction.Journal));
            Assert.AreEqual(Key.M, map.GetKey(GameInputAction.Map));
            Assert.AreEqual(Key.N, map.GetKey(GameInputAction.Minimap));
            Assert.AreEqual(0, InputBindingMap.CountDefaultContextConflicts(),
                "duas ações padrão não podem compartilhar tecla no mesmo contexto");
        }

        [Test]
        public void CharacterTabMapping_AndToggleClosesOnTheSameTab()
        {
            Assert.IsTrue(GameplayShortcutRouter.TryMapToCharacterTab(GameInputAction.Inventory, out var inv));
            Assert.AreEqual(CharacterModalTab.Inventory, inv);
            Assert.IsTrue(GameplayShortcutRouter.TryMapToCharacterTab(GameInputAction.Equipment, out var eq));
            Assert.AreEqual(CharacterModalTab.Equipment, eq);
            Assert.IsTrue(GameplayShortcutRouter.TryMapToCharacterTab(GameInputAction.Consumables, out var cons));
            Assert.AreEqual(CharacterModalTab.Consumables, cons);
            Assert.IsTrue(GameplayShortcutRouter.TryMapToCharacterTab(GameInputAction.SkillTree, out var sk));
            Assert.AreEqual(CharacterModalTab.SkillTree, sk);
            Assert.IsTrue(GameplayShortcutRouter.TryMapToCharacterTab(GameInputAction.CharacterSheet, out var ficha));
            Assert.AreEqual(CharacterModalTab.Attributes, ficha);
            Assert.IsTrue(GameplayShortcutRouter.TryMapToCharacterTab(GameInputAction.Attributes, out var attr));
            Assert.AreEqual(CharacterModalTab.Attributes, attr);
            Assert.IsFalse(GameplayShortcutRouter.TryMapToCharacterTab(GameInputAction.Bestiary, out _));
            Assert.IsFalse(GameplayShortcutRouter.TryMapToCharacterTab(GameInputAction.Journal, out _));

            Assert.IsTrue(GameplayShortcutRouter.ClosesOnSameTab(true, CharacterModalTab.Inventory, CharacterModalTab.Inventory));
            Assert.IsFalse(GameplayShortcutRouter.ClosesOnSameTab(true, CharacterModalTab.Inventory, CharacterModalTab.Equipment),
                "outra aba só troca, não fecha");
            Assert.IsFalse(GameplayShortcutRouter.ClosesOnSameTab(false, CharacterModalTab.Inventory, CharacterModalTab.Inventory));
        }

        [Test]
        public void SafeInvoke_OpensInventory_AndIgnoresCombatKeys()
        {
            CharacterModalTab? opened = null;
            bool bestiary = false, journal = false, map = false, potion = false;
            var host = new GameplayShortcutHost
            {
                ToggleCharacterTab = tab => opened = tab,
                ToggleBestiary = () => bestiary = true,
                ToggleJournal = () => journal = true,
                ToggleMap = () => map = true
            };

            Assert.IsTrue(GameplayShortcutRouter.TryInvokeSafe(host, GameInputAction.Inventory));
            Assert.AreEqual(CharacterModalTab.Inventory, opened);
            Assert.IsTrue(GameplayShortcutRouter.TryInvokeSafe(host, GameInputAction.Bestiary));
            Assert.IsTrue(bestiary);
            Assert.IsTrue(GameplayShortcutRouter.TryInvokeSafe(host, GameInputAction.Journal));
            Assert.IsTrue(journal);
            Assert.IsTrue(GameplayShortcutRouter.TryInvokeSafe(host, GameInputAction.Map));
            Assert.IsTrue(map);
            Assert.IsFalse(GameplayShortcutRouter.IsSafeToInvokeFromMenu(GameInputAction.Potion));
            Assert.IsFalse(GameplayShortcutRouter.TryInvokeSafe(host, GameInputAction.Potion));
            Assert.IsFalse(potion);
            Assert.IsFalse(GameplayShortcutRouter.IsSafeToInvokeFromMenu(GameInputAction.Attack));
            Assert.IsFalse(GameplayShortcutRouter.IsSafeToInvokeFromMenu(GameInputAction.Skill1));
        }

        [Test]
        public void HudShortcutsMenu_ListCoversEveryGameInputAction_AndKeepsRebinds()
        {
            var rows = HudShortcutsMenuModel.BuildRows();
            Assert.IsTrue(HudShortcutsMenuModel.CoversEveryAction(rows), "a lista do menu tem que cobrir cada GameInputAction");
            foreach (var row in rows)
            {
                if (row.IsGroupHeader)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(row.Group));
                    continue;
                }
                var info = InputBindingMap.InfoOf(row.Action);
                Assert.AreEqual(info.Action, row.Action);
                Assert.IsFalse(string.IsNullOrEmpty(row.Label));
                Assert.IsFalse(string.IsNullOrEmpty(row.Description), "tooltip PT-BR ausente: " + row.Action);
                Assert.IsFalse(string.IsNullOrEmpty(row.Keycap));
            }

            var map = new InputBindingMap();
            Assert.IsTrue(map.TryRebind(GameInputAction.Inventory, Key.U, out _));
            var rebound = HudShortcutsMenuModel.BuildRows(map);
            int idx = HudShortcutsMenuModel.IndexOfAction(rebound, GameInputAction.Inventory);
            Assert.GreaterOrEqual(idx, 0);
            Assert.AreEqual("U", rebound[idx].Keycap, "o menu deve mostrar a tecla já remapeada");
        }

        [Test]
        public void HudShortcutsMenu_GamepadStep_SkipsGroupHeaders()
        {
            var rows = HudShortcutsMenuModel.BuildRows();
            int first = HudShortcutsMenuModel.StepSelectable(rows, -1, 1);
            Assert.GreaterOrEqual(first, 0);
            Assert.IsFalse(rows[first].IsGroupHeader);
            int next = HudShortcutsMenuModel.StepSelectable(rows, first, 1);
            Assert.AreNotEqual(first, next);
            Assert.IsFalse(rows[next].IsGroupHeader);
            int back = HudShortcutsMenuModel.StepSelectable(rows, next, -1);
            Assert.AreEqual(first, back);
        }

        [Test]
        public void Catalog_EveryActionHasPortugueseDescription()
        {
            foreach (GameInputAction action in Enum.GetValues(typeof(GameInputAction)))
            {
                var info = InputBindingMap.InfoOf(action);
                Assert.AreEqual(action, info.Action, "faltou no catálogo: " + action);
                Assert.IsFalse(string.IsNullOrEmpty(info.Description), "sem descrição PT-BR: " + action);
            }
        }

        [Test]
        public void IsTextInputFocused_IsFalseWithoutAFocusedField()
        {
            GameInputBindings.ResetTextFocusCacheForTests();
            Assert.IsFalse(GameInputBindings.IsTextInputFocused(),
                "sem TextField/InputField focado, os atalhos não podem ser engolidos");
        }

        [Test]
        public void JournalText_FallsBackWhenThereIsNoObjective()
        {
            string text = GameplayUiRuntime.BuildJournalText(null, "");
            Assert.IsFalse(string.IsNullOrEmpty(text));
            Assert.IsTrue(text.IndexOf("missão", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Nenhuma", StringComparison.OrdinalIgnoreCase) >= 0);
            string withFallback = GameplayUiRuntime.BuildJournalText(null, "Fale com Valerius.");
            Assert.IsTrue(withFallback.Contains("Fale com Valerius."));
        }

        [Test]
        public void MenuModel_SplitsMovimentoAndCombateLeft_InterfaceRight()
        {
            var rows = HudShortcutsMenuModel.BuildRows();
            var leftIdx = new List<int>();
            var rightIdx = new List<int>();
            HudShortcutsMenuModel.SplitColumns(rows, leftIdx, rightIdx);

            bool Has(List<int> idx, GameInputAction action)
            {
                for (int i = 0; i < idx.Count; i++)
                    if (!rows[idx[i]].IsGroupHeader && rows[idx[i]].Action == action) return true;
                return false;
            }
            bool HasGroup(List<int> idx, string group)
            {
                for (int i = 0; i < idx.Count; i++)
                    if (rows[idx[i]].IsGroupHeader && rows[idx[i]].Group == group) return true;
                return false;
            }

            Assert.IsTrue(HasGroup(leftIdx, "Movimento"));
            Assert.IsTrue(HasGroup(leftIdx, "Combate"));
            Assert.IsTrue(Has(leftIdx, GameInputAction.MoveForward));
            Assert.IsTrue(Has(leftIdx, GameInputAction.Walk));
            Assert.IsTrue(Has(leftIdx, GameInputAction.Skill1));
            Assert.IsTrue(Has(leftIdx, GameInputAction.Potion));
            Assert.IsFalse(Has(leftIdx, GameInputAction.Inventory));

            Assert.IsTrue(HasGroup(rightIdx, "Interface"));
            Assert.IsTrue(Has(rightIdx, GameInputAction.Inventory));
            Assert.IsFalse(Has(rightIdx, GameInputAction.MoveForward));

            var seen = new HashSet<GameInputAction>();
            foreach (int i in leftIdx)
            {
                if (!rows[i].IsGroupHeader) seen.Add(rows[i].Action);
            }
            foreach (int i in rightIdx)
            {
                if (rows[i].IsGroupHeader) continue;
                Assert.IsFalse(seen.Contains(rows[i].Action), "ação em ambas as colunas: " + rows[i].Action);
                seen.Add(rows[i].Action);
            }
            Assert.AreEqual(Enum.GetValues(typeof(GameInputAction)).Length, seen.Count);
            Assert.IsTrue(HudShortcutsMenuModel.CoversEveryAction(rows));
        }

        [Test]
        public void MenuPanel_HasTitleAndRoomyTooltip()
        {
            Assert.AreEqual("ATALHOS", HudShortcutsMenu.TitleLabel);
            Assert.IsFalse(string.IsNullOrEmpty(HudShortcutsMenu.SubtitleLabel));
            Assert.GreaterOrEqual(HudShortcutsMenu.PanelWidth, 700f);
            Assert.LessOrEqual(HudShortcutsMenu.MaxScreenHeightFraction, 0.85f, "Atalhos abraça o conteúdo até 85% da tela");
            Assert.IsTrue(HudShortcutsMenuModel.TilesCoverEveryAction(HudShortcutsMenuModel.BuildTiles()));
            Assert.GreaterOrEqual(HudShortcutsMenu.TooltipMinWidth, 400f);
            Assert.GreaterOrEqual(HudShortcutsMenu.TooltipPad, 12f);
        }
    }
}
