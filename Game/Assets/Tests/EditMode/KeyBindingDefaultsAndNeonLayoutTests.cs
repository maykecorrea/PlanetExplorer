using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Tests.EditMode
{
    public class KeyBindingDefaultsAndNeonLayoutTests
    {
        [Test]
        public void DefaultBindings_HaveNoDuplicateKeyWithinTheSameContext()
        {
            var catalog = InputBindingMap.Catalog;
            var sb = new StringBuilder();
            for (int i = 0; i < catalog.Length; i++)
            for (int j = i + 1; j < catalog.Length; j++)
            {
                if (catalog[i].DefaultKey != catalog[j].DefaultKey) continue;
                if (!InputBindingMap.ContextsOverlap(catalog[i].Action, catalog[j].Action)) continue;
                sb.Append(catalog[i].Action).Append(" × ").Append(catalog[j].Action)
                  .Append(" = ").Append(catalog[i].DefaultKey).Append('\n');
            }
            Assert.IsEmpty(sb.ToString(), "teclas padrão duplicadas no mesmo contexto:\n" + sb);
        }

        [Test]
        public void Potion_KeepsR_ManaPotionUsesT_SprintUsesShift_DodgeUsesAlt_AndNoWeaponStanceOnZ()
        {
            var map = new InputBindingMap();
            Assert.AreEqual(Key.R, map.GetKey(GameInputAction.Potion));
            Assert.AreEqual(Key.T, map.GetKey(GameInputAction.ManaPotion));
            Assert.AreEqual(Key.LeftShift, map.GetKey(GameInputAction.Sprint));
            Assert.AreEqual(Key.LeftAlt, map.GetKey(GameInputAction.SprintDodge));
            Assert.AreEqual(Key.LeftAlt, map.GetKey(GameInputAction.Walk));
            foreach (var info in InputBindingMap.Catalog)
            {
                if (info.Action != GameInputAction.Potion) Assert.AreNotEqual(Key.R, info.DefaultKey, "R é só da Poção de Vida: " + info.Action);
                if (info.Action != GameInputAction.ManaPotion) Assert.AreNotEqual(Key.T, info.DefaultKey, "T é só da Poção de Mana: " + info.Action);
                // Z nunca volta a ser "guardar espada"; desde o boss da Gênese (DS-16) é só a Pausa Tática do combate do mapa.
                if (info.Action != GameInputAction.TacticalPause) Assert.AreNotEqual(Key.Z, info.DefaultKey, "Z não tem ação de guardar espada: " + info.Action);
            }
            Assert.AreEqual("Shift", TutorialKeyLabels.GetDefault(TutorialKeyAction.Sprint));
            Assert.AreEqual("Alt", TutorialKeyLabels.GetDefault(TutorialKeyAction.SprintDodge));
            Assert.AreEqual("T", TutorialKeyLabels.GetDefault(TutorialKeyAction.ManaPotion));
            Assert.AreEqual("Alt", TutorialKeyLabels.GetDefault(TutorialKeyAction.Walk));
            Assert.AreEqual("X", TutorialKeyLabels.GetDefault(TutorialKeyAction.GenesisRoots));
            Assert.AreEqual("X", TutorialKeyLabels.GetDefault(TutorialKeyAction.Crouch));
            Assert.AreEqual("Z", TutorialKeyLabels.GetDefault(TutorialKeyAction.TacticalPause));
            Assert.AreEqual("Espaço", TutorialKeyLabels.GetDefault(TutorialKeyAction.Attack));
            Assert.AreEqual("'/~", TutorialKeyLabels.GetDefault(TutorialKeyAction.Jump));
            Assert.AreEqual(Key.Space, map.GetKey(GameInputAction.Attack));
            Assert.AreEqual(Key.Backquote, map.GetKey(GameInputAction.Jump));
            Assert.AreEqual(Key.X, map.GetKey(GameInputAction.GenesisRoots));
            Assert.AreEqual(Key.Digit5, map.GetKey(GameInputAction.Skill5));
        }

        [Test]
        public void LegacySave_WithWalkOnCtrl_MigratesToAlt_ButCustomKeysStay()
        {
            var map = new InputBindingMap();
            map.LoadJson("{\"accountId\":\"t\",\"keys\":{\"Walk\":\"LeftCtrl\",\"Sprint\":\"LeftCtrl\",\"SprintDodge\":\"LeftShift\",\"Potion\":\"R\"}}");
            Assert.AreEqual(Key.LeftShift, map.GetKey(GameInputAction.Sprint));
            Assert.AreEqual(Key.LeftAlt, map.GetKey(GameInputAction.SprintDodge));
            Assert.AreEqual(Key.LeftAlt, map.GetKey(GameInputAction.Walk));
            Assert.AreEqual(Key.R, map.GetKey(GameInputAction.Potion));

            map.LoadJson("{\"accountId\":\"t\",\"keys\":{\"ManaPotion\":\"U\"}}");
            Assert.AreEqual(Key.U, map.GetKey(GameInputAction.ManaPotion), "tecla escolhida pelo jogador fica");

            // ida e volta: ToJson → LoadJson preserva todas as teclas (inclusive a última do objeto)
            var custom = new InputBindingMap();
            custom.SetKey(GameInputAction.CycleUnit, Key.F8);
            custom.SetKey(GameInputAction.ManaPotion, Key.U);
            var back = new InputBindingMap();
            back.LoadJson(custom.ToJson("t"));
            foreach (var info in InputBindingMap.Catalog)
                Assert.AreEqual(custom.GetKey(info.Action), back.GetKey(info.Action), "round-trip " + info.Action);
        }

        [Test]
        public void ShortcutTiles_CoverEveryAction_AndPackIntoTwoLines()
        {
            var tiles = HudShortcutsMenuModel.BuildTiles();
            Assert.IsTrue(HudShortcutsMenuModel.TilesCoverEveryAction(tiles));
            foreach (var t in tiles)
            {
                Assert.IsFalse(string.IsNullOrEmpty(t.IconId), "ícone para " + t.Label);
                Assert.IsFalse(string.IsNullOrEmpty(t.Keycap), "tecla para " + t.Label);
            }

            // mesma ordem de seções que o painel usa
            var counts = new List<int>();
            foreach (var g in HudShortcutsMenuModel.SectionOrder)
            {
                int n = 0;
                foreach (var t in tiles) if (t.Group == g) n++;
                if (n > 0) counts.Add(n);
            }
            var lineOf = new List<int>();
            int lines = HudShortcutsMenuModel.PackSections(counts, HudShortcutsMenu.MaxColumns, lineOf);
            Assert.LessOrEqual(lines, 2, "atalhos cabem em até 2 linhas → sem rolagem em 1080p");
            Assert.AreEqual(counts.Count, lineOf.Count);
        }

        [Test]
        public void Bestiary_Grid_AutoColumns_FillAnyWidth_WithUniformCards()
        {
            foreach (float w in new[] { 300f, 520f, 760f, 990f, 1200f, 1700f, 2400f })
            {
                int cols = BestiaryCodexPanel.ColumnsThatFit(w);
                Assert.GreaterOrEqual(cols, 2);
                float cw = BestiaryCodexPanel.CardWidthFor(w, cols);
                Assert.LessOrEqual(cw, BestiaryCodexPanel.MaxCardWidth + 0.01f);
                if (w >= 2f * BestiaryCodexPanel.MinCardWidth + BestiaryCodexPanel.CardGap)
                    Assert.LessOrEqual(cols * cw + (cols - 1) * BestiaryCodexPanel.CardGap, w + 0.01f, "linha cheia nunca excede a largura útil");
            }
            Assert.LessOrEqual(BestiaryCodexPanel.DetailWidthFor(1560f), BestiaryCodexPanel.DetailMaxWidth);
            Assert.GreaterOrEqual(BestiaryCodexPanel.DetailWidthFor(500f), BestiaryCodexPanel.DetailMinWidth);
        }
    }
}
