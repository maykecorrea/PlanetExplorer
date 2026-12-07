using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class StartupLanguageAndOpeningVideoTests
    {
        private GameLanguage _prevLanguage;

        [SetUp]
        public void SetUp()
        {
            GameSettingsManager.EnsureLoaded();
            _prevLanguage = GameSettingsManager.CurrentLanguage;
        }

        [TearDown]
        public void TearDown()
        {
            GameSettingsManager.SetLanguage(_prevLanguage);
        }

        [Test]
        public void OpeningVideoCatalog_MapsOnlyBrToPtBr_AndAllOtherLanguagesToEn()
        {
            Assert.AreEqual(
                OpeningVideoCatalog.OpeningVideoPtBrRelativePath,
                OpeningVideoCatalog.GetOpeningVideoRelativePath(GameLanguage.BR));

            Assert.AreEqual(
                OpeningVideoCatalog.OpeningVideoEnRelativePath,
                OpeningVideoCatalog.GetOpeningVideoRelativePath(GameLanguage.PT));
            Assert.AreEqual(
                OpeningVideoCatalog.OpeningVideoEnRelativePath,
                OpeningVideoCatalog.GetOpeningVideoRelativePath(GameLanguage.EN));
            Assert.AreEqual(
                OpeningVideoCatalog.OpeningVideoEnRelativePath,
                OpeningVideoCatalog.GetOpeningVideoRelativePath(GameLanguage.FR));
            Assert.AreEqual(
                OpeningVideoCatalog.OpeningVideoEnRelativePath,
                OpeningVideoCatalog.GetOpeningVideoRelativePath(GameLanguage.AL));
            Assert.AreEqual(
                OpeningVideoCatalog.OpeningVideoEnRelativePath,
                OpeningVideoCatalog.GetOpeningVideoRelativePath(GameLanguage.CH));
            Assert.AreEqual(
                OpeningVideoCatalog.OpeningVideoEnRelativePath,
                OpeningVideoCatalog.GetOpeningVideoRelativePath(GameLanguage.AR));
        }

        [Test]
        public void FirstLaunchOpeningVideo_PlaysOnlyOnFirstAccessAndPersistsWatchedFlag()
        {
            Assert.IsTrue(GameBootstrapController.ShouldPlayFirstLaunchOpeningVideo(alreadyWatched: false, isPlaying: true, isBatchMode: false));
            Assert.IsFalse(GameBootstrapController.ShouldPlayFirstLaunchOpeningVideo(alreadyWatched: true, isPlaying: true, isBatchMode: false));
            Assert.IsFalse(GameBootstrapController.ShouldPlayFirstLaunchOpeningVideo(alreadyWatched: false, isPlaying: false, isBatchMode: false));
            Assert.IsFalse(GameBootstrapController.ShouldPlayFirstLaunchOpeningVideo(alreadyWatched: false, isPlaying: true, isBatchMode: true));

            bool prev = GameBootstrapController.HasWatchedFirstLaunchOpeningVideo();
            try
            {
                GameBootstrapController.ResetFirstLaunchOpeningVideoFlagForTests();
                Assert.IsFalse(GameBootstrapController.HasWatchedFirstLaunchOpeningVideo());
                GameBootstrapController.MarkFirstLaunchOpeningVideoWatched();
                Assert.IsTrue(GameBootstrapController.HasWatchedFirstLaunchOpeningVideo());
            }
            finally
            {
                if (!prev) GameBootstrapController.ResetFirstLaunchOpeningVideoFlagForTests();
                else GameBootstrapController.MarkFirstLaunchOpeningVideoWatched();
            }
        }

        [Test]
        public void OpeningVideoCatalog_Fallback_ResolvesAlternateOnlyWhenPrimaryMissing()
        {
            string onlyEn = OpeningVideoCatalog.ResolveExistingOpeningVideoRelativePath(
                GameLanguage.BR,
                rel => rel == OpeningVideoCatalog.OpeningVideoEnRelativePath);
            Assert.AreEqual(OpeningVideoCatalog.OpeningVideoEnRelativePath, onlyEn);

            string onlyPt = OpeningVideoCatalog.ResolveExistingOpeningVideoRelativePath(
                GameLanguage.EN,
                rel => rel == OpeningVideoCatalog.OpeningVideoPtBrRelativePath);
            Assert.AreEqual(OpeningVideoCatalog.OpeningVideoPtBrRelativePath, onlyPt);

            string none = OpeningVideoCatalog.ResolveExistingOpeningVideoRelativePath(
                GameLanguage.BR,
                _ => false);
            Assert.IsNull(none);
        }

        [Test]
        public void OpeningVideoCatalog_SkipAndConfirmLabels_ReflectSelectedLanguage()
        {
            StringAssert.Contains("PULAR", OpeningVideoCatalog.GetSkipButtonLabel(GameLanguage.BR));
            StringAssert.Contains("SKIP", OpeningVideoCatalog.GetSkipButtonLabel(GameLanguage.EN));
            StringAssert.Contains("CONTINUAR", OpeningVideoCatalog.GetConfirmButtonLabel(GameLanguage.BR));
            StringAssert.Contains("CONTINUE", OpeningVideoCatalog.GetConfirmButtonLabel(GameLanguage.EN));
        }

        [Test]
        public void StartupLanguageSelectionPanel_RegistersInCosmicStyle_PersistsLanguage_AndFiresConfirm()
        {
            var go = new GameObject("StartupLanguagePanelTestHost");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var panel = go.AddComponent<StartupLanguageSelectionPanel>();
                panel.Initialize(ui);

                Assert.IsTrue(UIThemeAndPanelManager.IsMenuFrontendPanel(ExclusivePanelId.LanguageSelection));
                Assert.IsFalse(CosmicThemeApplier.ShouldApply(ExclusivePanelId.LanguageSelection),
                    "Painel nativo CosmicUi/CosmicSkin deve ficar em Deferred para preservar destaque ativo.");

                panel.Open();
                Assert.AreEqual(ExclusivePanelId.LanguageSelection, ui.ActivePanel);
                Assert.IsTrue(ui.IsBlockingFrontendScreenOpen);
                Assert.IsNotNull(CosmicSkin.Get(panel.ModalCard), "Cartão deve usar pele cósmica chanfrada.");
                Assert.IsTrue(CosmicSkin.Get(panel.ModalCard).DeepObsidianFill, "Fundo do modal de idioma deve usar obsidiana bem escura sem faixa cinza.");
                Assert.GreaterOrEqual(panel.ModalCard.style.width.value.value, 840f, "Modal de idioma deve ter largura confortável.");
                Assert.GreaterOrEqual(panel.ModalCard.style.minHeight.value.value, 620f, "Modal de idioma deve ter altura confortável.");
                Assert.IsNotNull(CosmicSkin.Get(panel.ConfirmButton), "Botão confirmar deve usar energia cósmica.");

                panel.SelectLanguage(GameLanguage.EN);
                Assert.AreEqual(GameLanguage.EN, panel.SelectedLanguage);
                Assert.AreEqual(GameLanguage.EN, GameSettingsManager.CurrentLanguage);
                StringAssert.Contains("English", panel.LinkedVideoStatusText);
                StringAssert.Contains("CONTINUE", CosmicUi.ButtonText(panel.ConfirmButton));

                panel.SelectLanguage(GameLanguage.BR);
                Assert.AreEqual(GameLanguage.BR, panel.SelectedLanguage);
                Assert.AreEqual(GameLanguage.BR, GameSettingsManager.CurrentLanguage);
                StringAssert.Contains("Português", panel.LinkedVideoStatusText);
                StringAssert.Contains("CONTINUAR", CosmicUi.ButtonText(panel.ConfirmButton));

                GameLanguage? confirmed = null;
                panel.OnLanguageConfirmed += lang => confirmed = lang;
                panel.ConfirmSelection();
                Assert.AreEqual(GameLanguage.BR, confirmed);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CutsceneVideoOverlay_ResolvesLocalizedOpeningVideosInStreamingAssets()
        {
            string ptPath = CutsceneVideoOverlayController.ResolveOpeningVideoAbsolutePath(GameLanguage.BR);
            string enPath = CutsceneVideoOverlayController.ResolveOpeningVideoAbsolutePath(GameLanguage.EN);

            StringAssert.EndsWith(OpeningVideoCatalog.OpeningVideoPtBrFileName, ptPath);
            StringAssert.EndsWith(OpeningVideoCatalog.OpeningVideoEnFileName, enPath);
            Assert.IsTrue(File.Exists(ptPath), "Vídeo de abertura PT-BR deve estar instalado em StreamingAssets/Videos/: " + ptPath);
            Assert.IsTrue(File.Exists(enPath), "Vídeo de abertura EN deve estar instalado em StreamingAssets/Videos/: " + enPath);
        }

        [Test]
        public void LanguageFlagIcons_GeneratesCrispFlagsForAll7Languages_AndPanelsDisplayThem()
        {
            foreach (GameLanguage lang in System.Enum.GetValues(typeof(GameLanguage)))
            {
                var tex = LanguageFlagIcons.GetFlagTexture(lang);
                Assert.IsNotNull(tex, "Textura da bandeira ausente para " + lang);
                Assert.AreEqual(LanguageFlagIcons.TextureWidth, tex.width);
                Assert.AreEqual(LanguageFlagIcons.TextureHeight, tex.height);

                var sprite = LanguageFlagIcons.GetFlagSprite(lang);
                Assert.IsNotNull(sprite, "Sprite da bandeira ausente para " + lang);
            }

            var go = new GameObject("LanguageFlagsUiTestHost");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();

                var startup = go.AddComponent<StartupLanguageSelectionPanel>();
                startup.Initialize(ui);
                foreach (GameLanguage lang in System.Enum.GetValues(typeof(GameLanguage)))
                {
                    var flagEl = startup.ModalCard.Q("LangFlag_" + lang);
                    Assert.IsNotNull(flagEl, "Bandeira ausente na tela inicial para " + lang);
                    Assert.IsNotNull(flagEl.style.backgroundImage.value.texture, "Textura da bandeira vazia na tela inicial para " + lang);
                }

                var settings = go.AddComponent<SettingsModalPanel>();
                settings.Initialize(ui);
                settings.Open(returnToMainMenu: false, initialTabIndex: 2);
                foreach (GameLanguage lang in System.Enum.GetValues(typeof(GameLanguage)))
                {
                    var btn = ui.Root.Q<UnityEngine.UIElements.Button>("settings_lang_btn_" + lang);
                    Assert.IsNotNull(btn, "Botão de idioma ausente nas Configurações para " + lang);
                    var flagEl = btn.Q("LangFlag_" + lang);
                    Assert.IsNotNull(flagEl, "Bandeira ausente nas Configurações para " + lang);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GameAudioManager_SetBgmSuspended_TogglesCleanly()
        {
            var go = new GameObject("AudioSuspendTestHost");
            try
            {
                var mgr = go.AddComponent<GameAudioManager>();
                mgr.EnsureInitialized();
                mgr.PlayBgm(GameBgmTrack.MainMenu, immediate: true);

                Assert.IsFalse(mgr.IsBgmSuspended);
                mgr.SetBgmSuspended(true);
                Assert.IsTrue(mgr.IsBgmSuspended);
                mgr.SetBgmSuspended(false);
                Assert.IsFalse(mgr.IsBgmSuspended);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
