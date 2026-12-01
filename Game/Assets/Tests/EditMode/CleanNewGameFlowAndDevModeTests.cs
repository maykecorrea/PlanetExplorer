using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class CleanNewGameFlowAndDevModeTests
    {
        [SetUp]
        public void SetUp()
        {
            DevModeController.SetDevMode(false);
        }

        [TearDown]
        public void TearDown()
        {
            DevModeController.SetDevMode(false);
        }

        [Test]
        public void DevMode_StartsDisabled_HidesWhiteboxAndDevButtons_AndTogglesCleanly()
        {
            Assert.IsFalse(DevModeController.IsDevModeEnabled, "Modo DEV deve iniciar desligado para o jogador comum.");

            var host = new GameObject("TestCleanUiDevGate");
            try
            {
                var mgr = host.AddComponent<UIThemeAndPanelManager>();
                mgr.EnsureInitialized();
                var login = host.AddComponent<LoginAndMainMenuPanel>();
                login.Initialize(mgr);

                // Por padrão (jogador comum): botões da Arena Branca DEV ficam ocultos!
                Assert.IsFalse(login.IsWhiteboxButtonVisibleInLogin, "Botão Arena Branca no Login deve ficar oculto fora do Modo DEV.");
                Assert.IsFalse(login.IsWhiteboxButtonVisibleInMenu, "Botão Arena Branca no Menu Principal deve ficar oculto fora do Modo DEV.");

                // Ao ativar o Modo DEV (F10 / Ctrl+Shift+D): botões DEV reaparecem imediatamente!
                DevModeController.SetDevMode(true);
                Assert.IsTrue(login.IsWhiteboxButtonVisibleInLogin, "Botão Arena Branca no Login deve aparecer com Modo DEV ativo.");
                Assert.IsTrue(login.IsWhiteboxButtonVisibleInMenu, "Botão Arena Branca no Menu Principal deve aparecer com Modo DEV ativo.");

                // Ao desligar o Modo DEV: voltam a ficar ocultos!
                DevModeController.SetDevMode(false);
                Assert.IsFalse(login.IsWhiteboxButtonVisibleInLogin);
                Assert.IsFalse(login.IsWhiteboxButtonVisibleInMenu);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void CleanNewGameJourney_HeroCreation_Prologue_KharDun_MotherShip_AndBaseLockedUntilFirstPlanetConquered()
        {
            var session = new GameSession(7742);

            // 1. Base Planetária começa BLOQUEADA antes da conquista do 1º planeta!
            Assert.IsFalse(session.IsPlanetaryBaseUnlocked, "Base Planetária não deve estar desbloqueada antes do 1º planeta conquistado.");
            Assert.IsFalse(session.CanAccessPlanetaryBase(devModeOverride: false));
            Assert.IsTrue(session.CanAccessPlanetaryBase(devModeOverride: true), "Modo DEV deve permitir inspecionar a Base.");

            // 2. Criação do Herói (Princesa de ANU + nome customizado) -> avança para Prólogo
            var heroRes = session.ConfigureNewGameHero("Lyra Solis", isFemale: true);
            Assert.IsTrue(heroRes.Ok);
            Assert.IsTrue(session.Journey.HeroCreated);
            Assert.AreEqual("Lyra Solis", session.Journey.HeroName);
            Assert.IsTrue(session.Journey.HeroIsFemale);
            Assert.AreEqual(PlayerJourneyStage.Prologue, session.Journey.CurrentStage);
            Assert.AreEqual("Lyra Solis", session.PlayerSquad[0].Name);
            Assert.IsFalse(session.IsPlanetaryBaseUnlocked);

            // 3. Fim do Prólogo -> entra direto na Fase 1 (Khar-Dûn), SEM cair na Base Planetária!
            var ch01Res = session.CompletePrologueAndLaunchChapter01();
            Assert.IsTrue(ch01Res.Ok, ch01Res.Message);
            Assert.IsTrue(session.Journey.PrologueCompleted);
            Assert.AreEqual(PlayerJourneyStage.Chapter01_KharDun, session.Journey.CurrentStage);
            Assert.IsTrue(session.IsInChapter01KharDun);
            Assert.IsFalse(session.IsPlanetaryBaseUnlocked);

            // 4. Fim da Fase 1 -> embarca na Nave-Mãe (Base Planetária ainda reservada!)
            var shipRes = session.CompleteChapter01AndBoardMotherShip(MotherShipDeckLevel.Level2_EngineRoom);
            Assert.IsTrue(shipRes.Ok, shipRes.Message);
            Assert.IsTrue(session.Journey.Chapter01Completed);
            Assert.IsTrue(session.Journey.MotherShipUnlocked);
            Assert.IsTrue(session.IsInsideMotherShip);
            Assert.AreEqual(PlayerJourneyStage.MotherShipHub, session.Journey.CurrentStage);
            Assert.IsFalse(session.IsPlanetaryBaseUnlocked, "Na Nave-Mãe (antes do 1º planeta conquistado), a Base Planetária ainda deve estar bloqueada!");

            // 5. Conquista do 1º planeta -> DESBLOQUEIA a Tela da Base Planetária!
            var conqRes = session.MarkPlanetConquered("planet_oceania");
            Assert.IsTrue(conqRes.Ok);
            Assert.IsTrue(session.IsPlanetaryBaseUnlocked, "Conquistar o 1º planeta deve desbloquear a Tela da Base Planetária!");
            Assert.IsTrue(session.CanAccessPlanetaryBase(devModeOverride: false));
            Assert.AreEqual(PlayerJourneyStage.ConqueredPlanetBase, session.Journey.CurrentStage);
            Assert.Contains("planet_oceania", session.Journey.ConqueredPlanetIds);

            // 6. Persistência no JSON do SaveRepository preserva toda a jornada e conquista!
            var repo = new LocalJsonSaveRepository();
            string json = repo.SerializeToJson(session);
            var restored = new GameSession(999);
            repo.DeserializeFromJson(restored, json);
            Assert.IsTrue(restored.Journey.HeroCreated);
            Assert.AreEqual("Lyra Solis", restored.Journey.HeroName);
            Assert.IsTrue(restored.Journey.PrologueCompleted);
            Assert.IsTrue(restored.Journey.Chapter01Completed);
            Assert.IsTrue(restored.Journey.MotherShipUnlocked);
            Assert.IsTrue(restored.IsPlanetaryBaseUnlocked);
        }

        [Test]
        public void HeroCreation_And_Prologue_Panels_AreRegisteredInUIThemeManager()
        {
            var host = new GameObject("TestCleanJourneyPanels");
            try
            {
                var mgr = host.AddComponent<UIThemeAndPanelManager>();
                mgr.EnsureInitialized();
                var login = host.AddComponent<LoginAndMainMenuPanel>();
                login.Initialize(mgr);

                mgr.OpenExclusive(ExclusivePanelId.HeroCreation);
                Assert.AreEqual(ExclusivePanelId.HeroCreation, mgr.ActivePanel);

                login.SelectHeroGender(isFemale: true);
                Assert.IsTrue(login.CreatedHeroIsFemale);
                Assert.AreEqual("Aelira", login.CreatedHeroName);

                login.OpenPrologueSequence();
                Assert.AreEqual(ExclusivePanelId.PrologueIntro, mgr.ActivePanel);
                Assert.AreEqual(0, mgr.Root.Query<Button>().ToList().Count,
                    "Prólogo é somente vídeo: não pode ter botões de conversa/texto.");

                bool videoRequested = false;
                login.OnStartPrologueVideoRequested += () => videoRequested = true;
                login.OpenPrologueSequence();
                Assert.IsTrue(videoRequested, "Ao iniciar o Prólogo com vídeo ligado, deve disparar o vídeo direto sem tela de conversa.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void AccountDatabase_LoginAndPasswordWithoutKey_IsolatesSavesStrictlyPerUserLogin()
        {
            string tempRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PD_AccDbTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                LocalAccountDatabaseService.ClearActiveSessionForTests();
                var db = new LocalAccountDatabaseService(tempRoot);

                // 1. Cria conta A (Login + Senha SEM Key!)
                Assert.IsTrue(db.RegisterAccount("mayke", "senha123", "senha123", out var accA, out var msgA), msgA);
                Assert.IsNotNull(accA);
                Assert.AreEqual("mayke", accA.Username);

                // Bloqueia duplicata e senha errada
                Assert.IsFalse(db.RegisterAccount("Mayke", "outra99", "outra99", out _, out _), "Não deve duplicar login.");
                Assert.IsFalse(db.LoginAccount("mayke", "errada", out _, out _), "Senha errada deve falhar.");

                // 2. Salva progresso da Fase 1 na conta A (BD exclusivo de 'mayke')
                var repoA = db.CreateSaveRepositoryForAccount(accA);
                var sessA = new GameSession(7742);
                sessA.ConfigureSaveRepository(repoA);
                sessA.ConfigureNewGameHero("Mayke Prime", isFemale: false);
                sessA.CompletePrologueAndLaunchChapter01();
                Assert.IsTrue(repoA.SaveToSlot(sessA, 1, "Fase 1 — Khar-Dûn"));
                Assert.IsTrue(sessA.HasAnySavedGame());

                // 3. Cria conta B ('joao') — BD 100% isolado (não vê NENHUM save de 'mayke'!)
                Assert.IsTrue(db.RegisterAccount("joao", "abc456", "abc456", out var accB, out var msgB), msgB);
                var repoB = db.CreateSaveRepositoryForAccount(accB);
                var sessB = new GameSession(7742);
                sessB.ConfigureSaveRepository(repoB);
                Assert.IsFalse(sessB.HasAnySavedGame(), "Conta nova não pode herdar saves de outro login!");

                // 4. Faz login novamente em 'mayke' e confirma que o save continua intacto no BD dele
                Assert.IsTrue(db.LoginAccount("mayke", "senha123", out var reLoggedA, out _));
                var repoAReload = db.CreateSaveRepositoryForAccount(reLoggedA);
                var sessReload = new GameSession(111);
                Assert.IsTrue(repoAReload.LoadFromSlot(sessReload, 1));
                Assert.AreEqual("Mayke Prime", sessReload.Journey.HeroName);
                Assert.AreEqual(PlayerJourneyStage.Chapter01_KharDun, sessReload.Journey.CurrentStage);
            }
            finally
            {
                LocalAccountDatabaseService.ClearActiveSessionForTests();
                if (System.IO.Directory.Exists(tempRoot))
                    System.IO.Directory.Delete(tempRoot, true);
            }
        }

        [Test]
        public void SettingsModalPanel_DoesNotExposeHeroGenderSwitcher_ChoiceIsOnlyAtNewGameHeroCreation()
        {
            var host = new GameObject("SettingsNoHeroGenderHost");
            try
            {
                var ui = host.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var settings = host.AddComponent<SettingsModalPanel>();
                settings.Initialize(ui);
                settings.Open(returnToMainMenu: false, initialTabIndex: 4);

                foreach (var te in ui.Root.Query<TextElement>().ToList())
                {
                    string txt = (te.text ?? "").ToUpperInvariant();
                    Assert.IsFalse(txt.Contains("PRÍNCIPE DE ANU (KAEL)"), "Configurações não pode oferecer troca para Kael.");
                    Assert.IsFalse(txt.Contains("PRINCESA DE ANU (AELIRA)"), "Configurações não pode oferecer troca para Aelira.");
                    Assert.IsFalse(txt == "PORTADOR DE ANU" || txt == "PORTADORA DE ANU", "Card de troca do Portador de ANU não deve existir em Configurações.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void BgmRadioAndMotherShipLoadingMetadata_SuppressDuringFrontendAndProvideDedicatedHubLoading()
        {
            var meta = MapTransitionLoadingController.GetMetadataForMap("mothership_hub");
            Assert.IsNotNull(meta);
            Assert.AreEqual("mothership_hub", meta.MapId);
            Assert.IsTrue(meta.Title.Contains("NAVE-MÃE"), "Transição para Nave-Mãe deve ter título dedicado.");

            var host = new GameObject("RadioSuppressTestHost");
            try
            {
                var radio = host.AddComponent<BgmMusicPlayerOverlay>();
                Assert.IsFalse(radio.IsExternallySuppressed);
                radio.SetExternalSuppressed(true);
                Assert.IsTrue(radio.IsExternallySuppressed, "Rádio deve ficar oculta durante telas de abertura/transição.");
                radio.SetExternalSuppressed(false);
                Assert.IsFalse(radio.IsExternallySuppressed);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
