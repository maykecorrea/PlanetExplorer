using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode puro-Core validando as correcoes do Capitulo I (Khar-Dun)
    /// em MainStoryChroniclesCatalog, Chapter01TrilogyProgressState, GameSession,
    /// MountHudOverlay, KharDunWorldCombatController, KharDunSceneRuntimeController,
    /// SplitCharacterModalPanel.MissionsTab e MissionsJournalTab.uss.
    /// </summary>
    public sealed class MissionsChapter1EnigmaAndLayoutTests
    {
        private const string MountHudOverlayPath = "Game/Assets/Scripts/Presentation/Mounts/MountHudOverlay.cs";
        private const string KharDunWorldCombatPath = "Game/Assets/Scripts/Presentation/KharDunWorldCombatController.cs";
        private const string KharDunSceneRuntimePath = "Game/Assets/Scripts/Presentation/KharDunSceneRuntimeController.cs";
        private const string MissionsTabPath = "Game/Assets/Scripts/Presentation/UI/SplitCharacterModalPanel.MissionsTab.cs";
        private const string MissionsUssPath = "Game/Assets/Resources/UI/MissionsJournalTab.uss";
        private const string CoreStoryDir = "Game/Assets/Scripts/Core/Story";
        private const string GameSessionPath = "Game/Assets/Scripts/Backend/GameSession.cs";
        private const string EnglishTextCatalogPath = "Game/Assets/Scripts/Core/EnglishTextCatalog.cs";
        private const string MapTransitionLoadingPath = "Game/Assets/Scripts/Presentation/UI/MapTransitionLoadingController.cs";
        private const string Chapter01SceneControllerPath = "Game/Assets/Scripts/Presentation/Chapter01KharDunSceneController.cs";
        private const string MissingRunicGlyph = "\u27C1";

        private static readonly string[] ForbiddenChapter1Terms =
        {
            "Bocca",
            "Cemitério de Lâminas",
            "Cavernas Ressonantes",
            "A Acústica do Subsolo",
            "Direita → Esquerda",
            MissingRunicGlyph,
            "lagarta"
        };

        private static readonly Regex UssBlockCommentRegex = new Regex(
            @"/\*[\s\S]*?\*/",
            RegexOptions.Compiled);

        private static readonly Regex UssBackgroundColorRegex = new Regex(
            @"background-color\s*:\s*rgba?\(\s*([0-9]+(?:\.[0-9]+)?)\s*,\s*([0-9]+(?:\.[0-9]+)?)\s*,\s*([0-9]+(?:\.[0-9]+)?)(?:\s*,\s*([0-9]+(?:\.[0-9]+)?))?\s*\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static string FindRepoRoot()
        {
            string[] seeds =
            {
                TestContext.CurrentContext != null ? TestContext.CurrentContext.TestDirectory : null,
                AppContext.BaseDirectory,
                Directory.GetCurrentDirectory()
            };

            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed))
                    continue;

                var dir = new DirectoryInfo(Path.GetFullPath(seed));
                while (dir != null)
                {
                    if (Directory.Exists(Path.Combine(dir.FullName, "Game", "Assets"))
                        && File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                    {
                        return dir.FullName;
                    }
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Could not locate repository root containing Game/Assets.");
            return null;
        }

        private static string ReadRepoFile(string relativePath)
        {
            string fullPath = Path.Combine(FindRepoRoot(), relativePath);
            Assert.IsTrue(File.Exists(fullPath), "Missing file: " + relativePath);
            return File.ReadAllText(fullPath);
        }

        private static void AdvanceToChapter1(GameSession session)
        {
            Assert.IsTrue(session.PerformFarmTool("harvest", -2, 0).Ok, "Colheita do Prólogo deveria funcionar.");
            Assert.IsTrue(session.SelectMainStoryStance(ChapterConsequenceStance.ShortcutAtCost).Ok, "Seleção de postura do Prólogo deveria funcionar.");
            Assert.IsTrue(session.ClaimCurrentMainStoryChapter("cos_prologo_aura_ouro").Ok, "Conclusão do Prólogo deveria funcionar.");
            Assert.AreEqual("anu_01_khar_dun", MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory).ChapterId);
        }

        private static void AssertNoForbiddenTerms(string fieldName, string value)
        {
            Assert.IsNotNull(value, "Campo nulo no Capítulo I: " + fieldName);
            foreach (string forbidden in ForbiddenChapter1Terms)
            {
                Assert.IsFalse(
                    value.IndexOf(forbidden, StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Campo '{fieldName}' do Capítulo I não deve conter '{forbidden}'. Valor: {value}");
            }
        }

        private static double ParseInvariant(string token)
        {
            return double.Parse(token, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void Chapter1Catalog_MatchesRealKharDunTrilogy_AndUsesValidRunicGlyphs()
        {
            var ch1 = MainStoryChroniclesCatalog.Chapters[1];
            Assert.AreEqual("anu_01_khar_dun", ch1.ChapterId);
            Assert.IsNotNull(ch1.AnchorSpec);

            AssertNoForbiddenTerms("BoardSequenceSummary", ch1.BoardSequenceSummary);
            AssertNoForbiddenTerms("OpeningDialogue", ch1.OpeningDialogue);
            AssertNoForbiddenTerms("ObjectiveSummary", ch1.ObjectiveSummary);
            AssertNoForbiddenTerms("AnchorSpec.RoleTitle", ch1.AnchorSpec.RoleTitle);
            AssertNoForbiddenTerms("AnchorSpec.DilemmaSummary", ch1.AnchorSpec.DilemmaSummary);
            AssertNoForbiddenTerms("PuzzleDescription", ch1.PuzzleDescription);

            StringAssert.Contains("luminoso", ch1.OpeningDialogue);
            Assert.AreEqual("Símbolos dos Pilares", ch1.PuzzleTitle);
            StringAssert.Contains("NE", ch1.PuzzleDescription);
            StringAssert.Contains("SE", ch1.PuzzleDescription);
            StringAssert.Contains("NW", ch1.PuzzleDescription);
            StringAssert.Contains("SW", ch1.PuzzleDescription);
            StringAssert.Contains("C · ◇ · ^^ · C*", ch1.PuzzleDescription);
            StringAssert.Contains("Ponte de Cristal", ch1.PuzzleDescription);
            Assert.AreEqual("Colosso Subterrâneo", ch1.AnchorSpec.ChapterBossName);
            Assert.AreEqual("npc_mako", ch1.AnchorSpec.AnchorNpcId);
        }

        [Test]
        public void VerifyCenarioBPillars_SetsBothPuzzleSolvedAndBridgeFlags_AndSyncsHasSolvedWorldEnigma()
        {
            var trilogy = new Chapter01TrilogyProgressState
            {
                CenarioBPillarFaces = new[]
                {
                    (int)CavernPillarSymbol.ArcC,
                    (int)CavernPillarSymbol.DiamondPrism,
                    (int)CavernPillarSymbol.DestinyArrow,
                    (int)CavernPillarSymbol.JaggedC
                }
            };

            Assert.IsTrue(trilogy.VerifyCenarioBPillars(out bool triggeredStoneAmbush));
            Assert.IsFalse(triggeredStoneAmbush);
            Assert.IsTrue(trilogy.CenarioBPillarPuzzleSolved);
            Assert.IsTrue(trilogy.CenarioBCrystalBridgeMaterialized);

            var session = new GameSession(5512);
            AdvanceToChapter1(session);
            session.MainStory.ChapterPuzzleSolved = false;
            if (session.Chapter01 != null)
            {
                session.Chapter01.PillarPuzzleSolved = false;
                session.Chapter01.Fragment1Collected = false;
            }
            Assert.IsNotNull(session.Chapter01Trilogy, "Chapter01Trilogy deve estar inicializado em GameSession.");

            session.Chapter01Trilogy.CenarioBPillarPuzzleSolved = false;
            session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized = true;

            Assert.IsTrue(session.HasSolvedWorldEnigmaForChapter(1),
                "CenarioBCrystalBridgeMaterialized = true deve bastar para HasSolvedWorldEnigmaForChapter(1).");

            session.SynchronizeChronologicalStoryProgress();
            Assert.IsTrue(session.MainStory.ChapterPuzzleSolved,
                "SynchronizeChronologicalStoryProgress deve espelhar ChapterPuzzleSolved = true no Capítulo I.");
        }

        [Test]
        public void CompleteCenarioCBoss_AdvancesChapter1Progress_AndMarksBossDefeated()
        {
            var session = new GameSession(5513);
            AdvanceToChapter1(session);
            Assert.IsFalse(session.MainStory.ChapterBossDefeated);

            session.CompleteCenarioCBossAndPlayTremorVideo();

            Assert.IsTrue(session.MainStory.ChapterBossDefeated,
                "CompleteCenarioCBossAndPlayTremorVideo deve marcar MainStory.ChapterBossDefeated = true.");
            var progress = MainStoryChroniclesCatalog.GetChapterProgress(session.MainStory, 0, null);
            Assert.GreaterOrEqual(progress.current, 1,
                "CompleteCenarioCBossAndPlayTremorVideo deve avançar o progresso do Capítulo I para >= 1.");
        }

        [Test]
        public void SourceGuards_MountHudHidesBehindFullMenus_KharDunCombatAdvancesCh1_AndMissionsUssZeroBlueCast()
        {
            string repoRoot = FindRepoRoot();

            string mountHud = ReadRepoFile(MountHudOverlayPath);
            StringAssert.Contains("MenuOpenState.IsAnyFullMenuOpen", mountHud);
            StringAssert.Contains("ShouldDisplayOverlay", mountHud);
            StringAssert.Contains("ScrollRect", mountHud);
            StringAssert.Contains("icon_mount_toggle", mountHud);
            StringAssert.Contains("icon_mount_mode", mountHud);

            string kdCombat = ReadRepoFile(KharDunWorldCombatPath);
            Assert.IsTrue(
                Regex.IsMatch(
                    kdCombat,
                    @"MainStoryChroniclesCatalog\.NotifyProgress\s*\([^;]*WinTacticalBattles",
                    RegexOptions.Singleline),
                "KharDunWorldCombatController.cs deve chamar MainStoryChroniclesCatalog.NotifyProgress para WinTacticalBattles.");
            StringAssert.Contains("bossChapterId: e.IsBoss ? \"anu_01_khar_dun\" : null", kdCombat);

            string kdRuntime = ReadRepoFile(KharDunSceneRuntimePath);
            StringAssert.Contains("SyncMainStoryChapterOnline()", kdRuntime);

            string missionsTab = ReadRepoFile(MissionsTabPath);
            StringAssert.Contains("RESOLVER NA FASE 3D", missionsTab);
            StringAssert.Contains("HasSolvedWorldEnigmaForChapter", missionsTab);
            StringAssert.Contains("DetachFromPanelEvent", missionsTab);
            StringAssert.Contains("SynchronizeChronologicalStoryProgress", missionsTab);
            Assert.IsFalse(
                missionsTab.Contains(MissingRunicGlyph),
                "SplitCharacterModalPanel.MissionsTab.cs não deve conter o glifo U+27C1.");

            string ussRaw = ReadRepoFile(MissionsUssPath);
            Assert.IsFalse(ussRaw.Contains("var("), "MissionsJournalTab.uss não deve conter var(.");
            StringAssert.Contains(".pd-root .pd-missions-root Button.pd-missions-stance-btn", ussRaw);
            StringAssert.Contains(".pd-root .pd-missions-root Button.pd-missions-subtab-btn", ussRaw);
            StringAssert.Contains(".pd-root .pd-missions-root Button.pd-missions-cta-amber-hint", ussRaw);
            StringAssert.Contains("flex-wrap: wrap", ussRaw);
            StringAssert.Contains("align-self: stretch", ussRaw);

            string ussStripped = UssBlockCommentRegex.Replace(ussRaw, string.Empty);
            int braceDepth = 0;
            for (int i = 0; i < ussStripped.Length; i++)
            {
                char ch = ussStripped[i];
                if (ch == '{')
                    braceDepth++;
                else if (ch == '}')
                {
                    braceDepth--;
                    Assert.GreaterOrEqual(braceDepth, 0, "Chave '}' sem abertura em MissionsJournalTab.uss.");
                }
            }
            Assert.AreEqual(0, braceDepth, "Chaves desbalanceadas em MissionsJournalTab.uss.");

            MatchCollection bgMatches = UssBackgroundColorRegex.Matches(ussStripped);
            Assert.Greater(bgMatches.Count, 0, "Esperava regras background-color rgb/rgba em MissionsJournalTab.uss.");
            foreach (Match m in bgMatches)
            {
                double r = ParseInvariant(m.Groups[1].Value);
                double g = ParseInvariant(m.Groups[2].Value);
                double b = ParseInvariant(m.Groups[3].Value);
                double a = m.Groups[4].Success ? ParseInvariant(m.Groups[4].Value) : 1.0;
                double maxChannel = Math.Max(r, Math.Max(g, b));

                if (maxChannel <= 130.0 && a > 0.0)
                {
                    Assert.LessOrEqual(
                        b - r,
                        3.0,
                        $"Cast azul escuro detectado em MissionsJournalTab.uss: '{m.Value}' (b - r = {b - r:0.##}).");
                }
            }

            string storyFullDir = Path.Combine(repoRoot, CoreStoryDir);
            Assert.IsTrue(Directory.Exists(storyFullDir), "Missing directory: " + CoreStoryDir);
            foreach (string file in Directory.GetFiles(storyFullDir, "*.cs", SearchOption.AllDirectories))
            {
                string content = File.ReadAllText(file);
                Assert.IsFalse(
                    content.Contains(MissingRunicGlyph),
                    "Glifo U+27C1 encontrado em: " + file);
            }

            string[] singleFilesToScan =
            {
                GameSessionPath,
                EnglishTextCatalogPath,
                MapTransitionLoadingPath,
                Chapter01SceneControllerPath
            };

            foreach (string relPath in singleFilesToScan)
            {
                string content = ReadRepoFile(relPath);
                Assert.IsFalse(
                    content.Contains(MissingRunicGlyph),
                    "Glifo U+27C1 encontrado em: " + relPath);
            }
        }
    }
}
