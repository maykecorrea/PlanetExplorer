using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava pura C# (executa também no CSharpEngine offline) para o fluxo "CARREGAR JOGO"
    /// do Menu Principal: cobertura de localização nos 7 idiomas (BR + EN/PT/FR/AL/CH/AR),
    /// wiring entre menu/bootstrap/repositório/sessão/modal e validade do .meta.
    /// </summary>
    public sealed class LoadGameCatalogRulesTests
    {
        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ReadAssetFile(string assetsRoot, string relativePath)
        {
            string fullPath = Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), $"Arquivo obrigatório ausente: {relativePath}");
            return File.ReadAllText(fullPath);
        }

        [Test]
        public void LoadGameTexts_AreRegisteredAcrossAllTranslationCatalogs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] requiredKeys =
            {
                "CARREGAR JOGO",
                "NENHUM JOGO SALVO ENCONTRADO",
                "✦ MAIS RECENTE",
                "Carregar selecionado",
                "AUTO-SAVE",
                "JOGOS SALVOS"
            };

            string[] catalogs =
            {
                "Scripts/Core/EnglishTextCatalog.cs",
                "Scripts/Core/Localization/MultiLanguageTextCatalog.PT.cs",
                "Scripts/Core/Localization/MultiLanguageTextCatalog.FR.cs",
                "Scripts/Core/Localization/MultiLanguageTextCatalog.AL.cs",
                "Scripts/Core/Localization/MultiLanguageTextCatalog.CH.cs",
                "Scripts/Core/Localization/MultiLanguageTextCatalog.AR.cs"
            };

            foreach (string catalogRel in catalogs)
            {
                string src = ReadAssetFile(assetsRoot, catalogRel);
                foreach (string key in requiredKeys)
                {
                    string pattern = @"\[\""" + Regex.Escape(key) + @"\""\]\s*=\s*\""([^\""]+)\""";
                    Assert.IsTrue(Regex.IsMatch(src, pattern),
                        $"Chave de localização obrigatória \"{key}\" ausente ou vazia em {catalogRel}.");
                }
            }
        }

        [Test]
        public void LoadGameCatalog_SourceWiringInvariants_ArePresent()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            // 1) Main Menu: evento OnLoadGameClicked e botão CARREGAR JOGO entre Continuar e Novo Jogo
            string mainMenuSrc = ReadAssetFile(assetsRoot, "Scripts/Presentation/UI/LoginAndMainMenuPanel.cs");
            StringAssert.Contains("OnLoadGameClicked", mainMenuSrc,
                "LoginAndMainMenuPanel.cs deve declarar o evento OnLoadGameClicked.");
            StringAssert.Contains("\"CARREGAR JOGO\"", mainMenuSrc,
                "LoginAndMainMenuPanel.cs deve criar o botão \"CARREGAR JOGO\".");
            StringAssert.Contains("main_menu_load_game_btn", mainMenuSrc,
                "LoginAndMainMenuPanel.cs deve nomear o botão como main_menu_load_game_btn.");

            int continueIdx = mainMenuSrc.IndexOf("card.Add(_continueJourneyBtn)", StringComparison.Ordinal);
            int loadBtnTextIdx = mainMenuSrc.IndexOf("\"CARREGAR JOGO\"", StringComparison.Ordinal);
            int loadBtnNameIdx = mainMenuSrc.IndexOf("main_menu_load_game_btn", StringComparison.Ordinal);
            int newGameIdx = mainMenuSrc.IndexOf("NOVO JOGO (HISTÓRIA)", StringComparison.Ordinal);
            Assert.Greater(continueIdx, 0, "Adição de _continueJourneyBtn não encontrada em LoginAndMainMenuPanel.cs.");
            Assert.Greater(loadBtnTextIdx, continueIdx, "Botão \"CARREGAR JOGO\" deve vir APÓS _continueJourneyBtn.");
            Assert.Greater(loadBtnNameIdx, continueIdx, "main_menu_load_game_btn deve vir APÓS _continueJourneyBtn.");
            Assert.Less(loadBtnTextIdx, newGameIdx, "Botão \"CARREGAR JOGO\" deve vir ANTES de NOVO JOGO (HISTÓRIA).");
            Assert.Less(loadBtnNameIdx, newGameIdx, "main_menu_load_game_btn deve vir ANTES de NOVO JOGO (HISTÓRIA).");

            // 2) ExclusiveUISuiteController: liga OnLoadGameClicked ao bootstrap
            string suiteSrc = ReadAssetFile(assetsRoot, "Scripts/Presentation/UI/ExclusiveUISuiteController.cs");
            Assert.IsTrue(
                Regex.IsMatch(suiteSrc, @"LoginAndMenu\.OnLoadGameClicked\s*\+=[\s\S]{0,100}OpenLoadGameMenuFromMainMenu\s*\(\s*\)"),
                "ExclusiveUISuiteController.cs deve conectar LoginAndMenu.OnLoadGameClicked a OpenLoadGameMenuFromMainMenu().");

            // 3) GameBootstrapController: métodos de abertura do catálogo e load do save selecionado
            string bootstrapSrc = ReadAssetFile(assetsRoot, "Scripts/Presentation/GameBootstrapController.cs");
            StringAssert.Contains("OpenLoadGameMenuFromMainMenu()", bootstrapSrc,
                "GameBootstrapController.cs deve definir OpenLoadGameMenuFromMainMenu().");
            StringAssert.Contains("LoadSavedGameFromMenu(", bootstrapSrc,
                "GameBootstrapController.cs deve definir LoadSavedGameFromMenu(...).");

            // 4) SaveRepository: listagem cronológica e verificação de slot manual
            string saveRepoSrc = ReadAssetFile(assetsRoot, "Scripts/Backend/SaveRepository.cs");
            StringAssert.Contains("GetAllSavedGamesSortedByDate(", saveRepoSrc,
                "SaveRepository.cs deve definir GetAllSavedGamesSortedByDate(...).");
            StringAssert.Contains("IsManualSlotName(", saveRepoSrc,
                "SaveRepository.cs deve definir IsManualSlotName(...).");

            // 5) GameSession: APIs de listagem, load e exclusão por nome de slot
            string sessionSrc = ReadAssetFile(assetsRoot, "Scripts/Backend/GameSession.cs");
            StringAssert.Contains("ListAllSavedGamesByDate(", sessionSrc,
                "GameSession.cs deve definir ListAllSavedGamesByDate(...).");
            StringAssert.Contains("LoadFromNamedSlot(", sessionSrc,
                "GameSession.cs deve definir LoadFromNamedSlot(...).");
            StringAssert.Contains("DeleteNamedSaveSlot(", sessionSrc,
                "GameSession.cs deve definir DeleteNamedSaveSlot(...).");

            // 6) SaveSlotsModalPanel partial + LoadGameCatalog partial + .meta válido
            string modalSrc = ReadAssetFile(assetsRoot, "Scripts/Presentation/UI/SaveSlotsModalPanel.cs");
            Assert.IsTrue(Regex.IsMatch(modalSrc, @"\bpartial\s+class\s+SaveSlotsModalPanel\b"),
                "SaveSlotsModalPanel.cs deve declarar a classe como partial.");

            string catalogSrc = ReadAssetFile(assetsRoot, "Scripts/Presentation/UI/SaveSlotsModalPanel.LoadGameCatalog.cs");
            StringAssert.Contains("OpenLoadGameCatalog(", catalogSrc,
                "SaveSlotsModalPanel.LoadGameCatalog.cs deve definir OpenLoadGameCatalog(...).");

            string metaSrc = ReadAssetFile(assetsRoot, "Scripts/Presentation/UI/SaveSlotsModalPanel.LoadGameCatalog.cs.meta");
            Assert.IsTrue(Regex.IsMatch(metaSrc, @"(?m)^guid:\s*[0-9a-f]{32}\s*$"),
                "SaveSlotsModalPanel.LoadGameCatalog.cs.meta deve conter um GUID hex minúsculo válido de 32 caracteres.");
        }
    }
}
