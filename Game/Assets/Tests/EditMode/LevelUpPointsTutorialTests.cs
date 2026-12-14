using System.IO;
using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>Guia de pontos do nível 2: gatilho (1ª vez, save antigo, adiamento em combate), conteúdo fiel à ficha e flag de visto.</summary>
    public sealed class LevelUpPointsTutorialTests
    {
        [SetUp]
        public void SetUp() => LevelUpPointsTutorialRules.ClearSeenForTests();

        [TearDown]
        public void TearDown() => LevelUpPointsTutorialRules.ClearSeenForTests();

        private static LevelUpTutorialOpenContext Calm() => new LevelUpTutorialOpenContext
        {
            HasGameplayHero = true,
            HasSheetAndRoot = true,
            CombatBusy = false,
            CalmSeconds = LevelUpPointsTutorialRules.CalmSecondsRequired + 0.1f,
            OtherPanelOpen = false,
            OtherTutorialOpen = false,
            FrontendBlocking = false
        };

        // ------------------------------------------------------------ gatilho

        [Test]
        public void LevelUp_QueuesOnlyOnFirstTimeAtLevel2OrAbove_ForPlayerTeam()
        {
            Assert.IsTrue(LevelUpPointsTutorialRules.ShouldQueueOnLevelUp(false, true, 2, 1));
            Assert.IsTrue(LevelUpPointsTutorialRules.ShouldQueueOnLevelUp(false, true, 4, 3), "pulou do 1 ao 4 de uma vez");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueOnLevelUp(false, true, 1, 1), "nível 1 não dispara");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueOnLevelUp(true, true, 2, 1), "já visto");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueOnLevelUp(false, false, 2, 1), "inimigo/NPC não dispara");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueOnLevelUp(false, true, 2, 0), "sem level up");
        }

        [Test]
        public void OldSave_QueuesOnlyWhenThereAreUnspentAttributePoints()
        {
            Assert.IsTrue(LevelUpPointsTutorialRules.ShouldQueueFromSave(false, 5, 3));
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueFromSave(false, 5, 0), "sem pontos não há o que ensinar");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueFromSave(false, 1, 3), "nível 1 não dispara");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueFromSave(true, 5, 3), "já visto");
        }

        [Test]
        public void CanOpenNow_OpensWhenCalm()
        {
            Assert.IsTrue(LevelUpPointsTutorialRules.CanOpenNow(Calm()));
        }

        [Test]
        public void CanOpenNow_DefersDuringCombatAndUntilCalmLongEnough()
        {
            var c = Calm();
            c.CombatBusy = true;
            Assert.IsFalse(LevelUpPointsTutorialRules.CanOpenNow(c), "em combate adia");
            c = Calm();
            c.CalmSeconds = LevelUpPointsTutorialRules.CalmSecondsRequired - 0.2f;
            Assert.IsFalse(LevelUpPointsTutorialRules.CanOpenNow(c), "precisa de um respiro depois do combate");
        }

        [Test]
        public void CanOpenNow_DefersWhenAnotherPanelOrTutorialOrFrontendIsOpenOrNoHero()
        {
            var c = Calm(); c.OtherPanelOpen = true;
            Assert.IsFalse(LevelUpPointsTutorialRules.CanOpenNow(c));
            c = Calm(); c.OtherTutorialOpen = true;
            Assert.IsFalse(LevelUpPointsTutorialRules.CanOpenNow(c));
            c = Calm(); c.FrontendBlocking = true;
            Assert.IsFalse(LevelUpPointsTutorialRules.CanOpenNow(c));
            c = Calm(); c.HasGameplayHero = false;
            Assert.IsFalse(LevelUpPointsTutorialRules.CanOpenNow(c));
            c = Calm(); c.HasSheetAndRoot = false;
            Assert.IsFalse(LevelUpPointsTutorialRules.CanOpenNow(c));
        }

        [Test]
        public void SeenFlag_IsVersionedAndRoundTrips()
        {
            StringAssert.EndsWith("_v1", LevelUpPointsTutorialRules.SeenPref);
            Assert.IsFalse(LevelUpPointsTutorialRules.Seen);
            LevelUpPointsTutorialRules.MarkSeen();
            Assert.IsTrue(LevelUpPointsTutorialRules.Seen);
            LevelUpPointsTutorialRules.ClearSeenForTests();
            Assert.IsFalse(LevelUpPointsTutorialRules.Seen);
        }

        // ------------------------------------------------------------ conteúdo

        [Test]
        public void Content_HasEveryStepWithTextAndNoRichTextBreakers()
        {
            Assert.AreEqual(13, LevelUpPointsTutorialContent.StepCount);
            for (int i = 0; i < LevelUpPointsTutorialContent.StepCount; i++)
            {
                var s = LevelUpPointsTutorialContent.Get(i, 2);
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Title), "titulo " + i);
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Body), "corpo " + i);
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Tip), "dica " + i);
                // o efeito de digitação usa <color> para esconder o resto da fala: o conteúdo não pode ter '<'
                Assert.IsFalse(s.Body.Contains("<"), "corpo " + i + " contém '<'");
                Assert.IsFalse(s.Title.Contains("<") || s.Tip.Contains("<"), "titulo/dica " + i + " contém '<'");
                if (s.TargetKind == LevelUpTutorialTargetKind.Elements)
                    Assert.IsTrue(s.ElementNames != null && s.ElementNames.Length > 0, "passo " + i + " sem elementos");
                if (s.TargetKind == LevelUpTutorialTargetKind.TabButton)
                    Assert.AreNotEqual(LevelUpTutorialTab.None, s.Tab, "passo " + i + " aponta aba sem aba");
            }
        }

        [Test]
        public void Content_StepZeroCongratulatesTheRealLevel()
        {
            StringAssert.Contains("5", LevelUpPointsTutorialContent.Get(0, 5).Title);
            StringAssert.Contains("2", LevelUpPointsTutorialContent.Get(0, 1).Title, "nunca abaixo do nível 2");
        }

        [Test]
        public void Content_CoversAttributesSkillsHotbarAndRemainingPoints()
        {
            var attrs = LevelUpPointsTutorialContent.Get(6, 2);
            Assert.AreEqual(8, attrs.Body.Split('\n').Length, "uma linha por atributo (8)");
            Assert.AreEqual(LevelUpTutorialTab.Attributes, LevelUpPointsTutorialContent.Get(3, 2).Tab);
            Assert.AreEqual(LevelUpTutorialTab.Attributes, LevelUpPointsTutorialContent.Get(4, 2).Tab);
            CollectionAssert.Contains(LevelUpPointsTutorialContent.Get(4, 2).ElementNames, LevelUpPointsTutorialContent.ElPointsCrest);
            CollectionAssert.Contains(LevelUpPointsTutorialContent.Get(7, 2).ElementNames, LevelUpPointsTutorialContent.ElCommitSave);
            Assert.AreEqual(LevelUpTutorialTab.SkillTree, LevelUpPointsTutorialContent.Get(8, 2).Tab);
            CollectionAssert.Contains(LevelUpPointsTutorialContent.Get(9, 2).ElementNames, LevelUpPointsTutorialContent.ElJpBadge);
            CollectionAssert.Contains(LevelUpPointsTutorialContent.Get(10, 2).ElementNames, LevelUpPointsTutorialContent.ElUpgradeBtn);
            StringAssert.Contains("JP", LevelUpPointsTutorialContent.Get(1, 2).Body);
        }

        [Test]
        public void Content_KeysComeFromRealBindingsInBrackets()
        {
            string body = LevelUpPointsTutorialContent.Get(2, 2).Body;
            StringAssert.Contains("[", body);
            Assert.IsTrue(LevelUpPointsTutorialContent.Key(PlanetDiscover.Presentation.Input.GameInputAction.CharacterSheet, "C").StartsWith("["));
        }

        [Test]
        public void TabIndexes_MatchTheOrderTheSheetBuildsItsTabs()
        {
            Assert.AreEqual(3, LevelUpPointsTutorial.TabButtonIndex(LevelUpTutorialTab.SkillTree));
            Assert.AreEqual(4, LevelUpPointsTutorial.TabButtonIndex(LevelUpTutorialTab.Attributes));
            // confere no código da ficha: MAGIAS é a 4ª CreateTabButton e NÍVEL a 5ª
            string all = ReadSheetSources();
            int iSkill = all.IndexOf("CreateTabButton(tabsBar, CharacterModalTab.SkillTree", System.StringComparison.Ordinal);
            int iAttr = all.IndexOf("CreateTabButton(tabsBar, CharacterModalTab.Attributes", System.StringComparison.Ordinal);
            int iInv = all.IndexOf("CreateTabButton(tabsBar, CharacterModalTab.Inventory", System.StringComparison.Ordinal);
            Assert.Greater(iInv, -1);
            Assert.Greater(iSkill, iInv);
            Assert.Greater(iAttr, iSkill);
        }

        /// <summary>Deriva: cada elemento que o guia recorta ainda existe no código da ficha (se alguém renomear, o teste acusa).</summary>
        [Test]
        public void Content_EveryHighlightedElementStillExistsInTheSheetSource()
        {
            string all = ReadSheetSources();
            foreach (string name in LevelUpPointsTutorialContent.AllElementNames)
            {
                bool found = all.Contains("\"" + name + "\"");
                if (!found && name.StartsWith("attr_"))
                {
                    int cut = name.LastIndexOf('_');
                    found = all.Contains("\"" + name.Substring(0, cut + 1) + "\"");
                }
                Assert.IsTrue(found, "elemento '" + name + "' não existe mais na ficha");
            }
        }

        private static string ReadSheetSources()
        {
            string dir = Path.Combine(Application.dataPath, "Scripts", "Presentation", "UI");
            var sb = new System.Text.StringBuilder();
            foreach (string f in Directory.GetFiles(dir, "SplitCharacterModalPanel*.cs"))
                sb.Append(File.ReadAllText(f));
            return sb.ToString();
        }
    }
}
