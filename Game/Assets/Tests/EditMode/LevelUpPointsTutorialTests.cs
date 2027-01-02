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
        public void OldSave_QueuesAtLevel2OrAbove_EvenWithZeroUnspentPoints()
        {
            Assert.IsTrue(LevelUpPointsTutorialRules.ShouldQueueFromSave(false, 5, 3));
            Assert.IsTrue(LevelUpPointsTutorialRules.ShouldQueueFromSave(false, 5, 0), "saves antigos que subiram com auto evolução ainda veem o guia obrigatório uma vez");
            Assert.IsTrue(LevelUpPointsTutorialRules.ShouldQueueFromSave(false, 2, 0), "nível 2 sem pontos sobrando ainda dispara");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueFromSave(false, 1, 3), "nível 1 não dispara");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueFromSave(false, 1, 0), "nível 1 não dispara");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueFromSave(true, 5, 3), "já visto");
            Assert.IsFalse(LevelUpPointsTutorialRules.ShouldQueueFromSave(true, 5, 0), "já visto");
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
            Assert.AreEqual(17, LevelUpPointsTutorialContent.StepCount);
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
        public void Content_CoversAutoEvolutionStepsAndWrapUp()
        {
            for (int i = 12; i <= 15; i++)
            {
                var step = LevelUpPointsTutorialContent.Get(i, 2);
                Assert.AreEqual(LevelUpTutorialTab.AutoEvolution, step.Tab, "passo " + i + " deve usar aba AutoEvolution");
                Assert.AreEqual(LevelUpTutorialTargetKind.Elements, step.TargetKind, "passo " + i + " deve destacar elemento real");
            }

            CollectionAssert.Contains(LevelUpPointsTutorialContent.Get(12, 2).ElementNames, "btn_open_auto_levelup_modal");
            CollectionAssert.Contains(LevelUpPointsTutorialContent.Get(13, 2).ElementNames, "auto_levelup_destiny_cards_row");
            CollectionAssert.Contains(LevelUpPointsTutorialContent.Get(14, 2).ElementNames, "btn_auto_levelup_disable");
            CollectionAssert.Contains(LevelUpPointsTutorialContent.Get(15, 2).ElementNames, "btn_auto_levelup_close");

            CollectionAssert.Contains(LevelUpPointsTutorialContent.AllElementNames, "btn_open_auto_levelup_modal");
            CollectionAssert.Contains(LevelUpPointsTutorialContent.AllElementNames, "auto_levelup_destiny_cards_row");
            CollectionAssert.Contains(LevelUpPointsTutorialContent.AllElementNames, "btn_auto_levelup_disable");
            CollectionAssert.Contains(LevelUpPointsTutorialContent.AllElementNames, "btn_auto_levelup_close");

            var wrapUp = LevelUpPointsTutorialContent.Get(16, 2);
            Assert.AreEqual(LevelUpTutorialTab.None, wrapUp.Tab, "passo 16 deve ser fechamento sem aba");
            Assert.AreEqual(LevelUpTutorialTargetKind.None, wrapUp.TargetKind, "passo 16 deve ser cartão centralizado");
        }

        [Test]
        public void MandatoryMode_HidesSkipGuardsModalAndMarksSeenOnlyOnCompletion_SourceGuard()
        {
            string uiDir = Path.Combine(Application.dataPath, "Scripts", "Presentation", "UI");
            string tutorialSrc = File.ReadAllText(Path.Combine(uiDir, "LevelUpPointsTutorial.cs"));
            string modalAutoSrc = File.ReadAllText(Path.Combine(uiDir, "SplitCharacterModalPanel.PartyRosterAndAutoLevel.cs"));

            StringAssert.Contains("public static bool IsMandatoryActive", tutorialSrc);
            StringAssert.Contains("public static bool IsMandatoryAutoEvolutionModalStep", tutorialSrc);
            StringAssert.Contains("public static bool ConsumesCancelNow => CancelGuard || IsMandatoryActive", tutorialSrc);

            string showStepBody = ExtractMethodBody(tutorialSrc, "private void ShowStep(");
            StringAssert.Contains("_skipBtn.style.display = _isMandatoryFirstRun ? DisplayStyle.None : DisplayStyle.Flex", showStepBody);

            string onSkipBody = ExtractMethodBody(tutorialSrc, "private void OnSkipClicked(");
            StringAssert.Contains("_isMandatoryFirstRun", onSkipBody);

            string openBody = ExtractMethodBody(tutorialSrc, "public void Open(");
            StringAssert.DoesNotContain("MarkSeen", openBody, "Open() não deve marcar o tutorial obrigatório como visto antes da conclusão.");
            StringAssert.Contains("IsMandatoryActive", openBody);

            string finishBody = ExtractMethodBody(tutorialSrc, "private void FinishAndClose(");
            StringAssert.Contains("LevelUpPointsTutorialRules.MarkSeen()", finishBody);

            string nextBody = ExtractMethodBody(tutorialSrc, "public void Next(");
            StringAssert.Contains("FinishAndClose()", nextBody);

            StringAssert.Contains("LevelUpPointsTutorial.IsMandatoryAutoEvolutionModalStep", modalAutoSrc);
            string closeAutoModalBody = ExtractMethodBody(modalAutoSrc, "public void CloseAutoLevelUpDestinyModal(");
            StringAssert.Contains("LevelUpPointsTutorial.IsMandatoryAutoEvolutionModalStep", closeAutoModalBody);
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

        private static string ExtractMethodBody(string source, string signatureMarker)
        {
            int sigIndex = source.IndexOf(signatureMarker, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIndex, 0, "Assinatura não encontrada: " + signatureMarker);
            int braceStart = source.IndexOf('{', sigIndex);
            Assert.GreaterOrEqual(braceStart, 0, "Chave de abertura não encontrada para: " + signatureMarker);

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inChar = false;

            for (int i = braceStart; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/') { inBlockComment = false; i++; }
                    continue;
                }
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                    continue;
                }
                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(braceStart, i - braceStart + 1);
                }
            }

            Assert.Fail("Chave de fechamento não encontrada para: " + signatureMarker);
            return string.Empty;
        }
    }
}
