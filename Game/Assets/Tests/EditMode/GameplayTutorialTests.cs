using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class GameplayTutorialTests
    {
        [TearDown]
        public void TearDown()
        {
            HudSafeArea.ResetForTests();
            GameCursorTheme.ResetUiPointerForTests();
        }

        [Test]
        public void ShouldAutoStart_OnlyOnFirstMap_AfterDialogue_AndNeverIfAlreadyFinished()
        {
            var journey = new PlayerJourneyProgressState();
            Assert.IsTrue(GameplayTutorialFlow.ShouldAutoStart(journey, true, false, false));
            Assert.IsFalse(GameplayTutorialFlow.ShouldAutoStart(journey, true, true, false), "Espera o diálogo inicial.");
            Assert.IsFalse(GameplayTutorialFlow.ShouldAutoStart(journey, false, false, false), "Não começa fora da cratera.");
            Assert.IsFalse(GameplayTutorialFlow.ShouldAutoStart(journey, true, false, true), "Não interrompe quem já passou do primeiro combate.");

            journey.GameplayTutorialFinished = true;
            Assert.IsFalse(GameplayTutorialFlow.ShouldAutoStart(journey, true, false, false));
        }

        [Test]
        public void StepFlow_CompletesOnMatchingAction_AndIgnoresWrongAction()
        {
            var flow = new GameplayTutorialFlow();
            flow.Start();
            Assert.AreEqual(GameplayTutorialStep.Move, flow.CurrentStep);

            Assert.IsFalse(flow.Notify(GameplayTutorialAction.Potion), "Poção não conclui o passo de andar.");
            Assert.AreEqual(GameplayTutorialStep.Move, flow.CurrentStep);

            Assert.IsTrue(flow.Notify(GameplayTutorialAction.Move));
            Assert.AreEqual(GameplayTutorialStep.Camera, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.CameraRotate));
            Assert.AreEqual(GameplayTutorialStep.Attack, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.Attack));
            Assert.AreEqual(GameplayTutorialStep.Skills, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.Skill));
            Assert.AreEqual(GameplayTutorialStep.Potion, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.Potion));
            Assert.AreEqual(GameplayTutorialStep.Interact, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.Interact));
            Assert.AreEqual(GameplayTutorialStep.Inventory, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.OpenInventoryOrCharacter));
            Assert.AreEqual(GameplayTutorialStep.Save, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.QuickSave));
            Assert.AreEqual(GameplayTutorialStep.Summary, flow.CurrentStep);
            Assert.IsTrue(flow.IsVisible);
            Assert.IsFalse(flow.IsFinished);

            Assert.IsTrue(flow.Notify(GameplayTutorialAction.DismissSummary));
            Assert.IsTrue(flow.IsFinished);
            Assert.IsFalse(flow.WasSkipped);
            Assert.IsFalse(flow.IsVisible);
        }

        [Test]
        public void NextButton_AdvancesEveryStep_IncludingUntilSummaryCloses()
        {
            var flow = new GameplayTutorialFlow();
            flow.Start();
            int guard = 0;
            while (!flow.IsSummary && guard++ < 20)
                Assert.IsTrue(flow.Notify(GameplayTutorialAction.NextButton));
            Assert.AreEqual(GameplayTutorialStep.Summary, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.NextButton));
            Assert.IsTrue(flow.IsFinished);
        }

        [Test]
        public void Skip_RequiresConfirmation_ThenPersistsOnJourney()
        {
            var journey = new PlayerJourneyProgressState();
            var flow = new GameplayTutorialFlow();
            flow.Start();
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.Move));

            flow.RequestSkip();
            Assert.IsTrue(flow.IsAwaitingSkipConfirm);
            Assert.AreEqual(GameplayTutorialStep.Camera, flow.CurrentStep);
            Assert.IsFalse(flow.Notify(GameplayTutorialAction.CameraRotate), "Com o diálogo aberto, o passo não avança.");

            flow.CancelSkip();
            Assert.IsFalse(flow.IsAwaitingSkipConfirm);
            Assert.IsTrue(flow.IsVisible);
            Assert.AreEqual(GameplayTutorialStep.Camera, flow.CurrentStep);

            flow.RequestSkip();
            flow.ConfirmSkip();
            Assert.IsTrue(flow.IsFinished);
            Assert.IsTrue(flow.WasSkipped);
            Assert.IsFalse(flow.IsVisible);

            flow.ApplyPersistence(journey);
            Assert.IsTrue(journey.GameplayTutorialFinished);
            Assert.IsTrue(journey.GameplayTutorialSkipped);
            Assert.IsFalse(GameplayTutorialFlow.ShouldAutoStart(journey, true, false, false));
        }

        [Test]
        public void NewGame_ResetsTutorialFlag_AndSaveRestoresCompletion()
        {
            var session = new GameSession(7742);
            session.ConfigureNewGameHero("Lyra Solis", isFemale: true);
            Assert.IsFalse(session.Journey.GameplayTutorialFinished);

            session.MarkGameplayTutorialFinished(skipped: true);
            Assert.IsTrue(session.Journey.GameplayTutorialFinished);
            Assert.IsTrue(session.Journey.GameplayTutorialSkipped);

            var dir = Path.Combine(Path.GetTempPath(), "pd_tut_save_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var repo = new LocalJsonSaveRepository(dir);
                string json = repo.SerializeToJson(session);
                StringAssert.Contains("GameplayTutorialFinished", json);

                var restored = new GameSession(999);
                repo.DeserializeFromJson(restored, json);
                Assert.IsTrue(restored.Journey.GameplayTutorialFinished);
                Assert.IsTrue(restored.Journey.GameplayTutorialSkipped);

                restored.ConfigureNewGameHero("Kael", isFemale: false);
                Assert.IsFalse(restored.Journey.GameplayTutorialFinished);
                Assert.IsFalse(restored.Journey.GameplayTutorialSkipped);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void Copy_UsesRealHotkeys_NeverTheStalePotionOrInteractGlyphs()
        {
            var potion = GameplayTutorialCopy.Get(GameplayTutorialStep.Potion);
            CollectionAssert.Contains(potion.Keycaps, "R");
            CollectionAssert.DoesNotContain(potion.Keycaps, "2");
            StringAssert.Contains("R", potion.Body);

            var interact = GameplayTutorialCopy.Get(GameplayTutorialStep.Interact);
            CollectionAssert.Contains(interact.Keycaps, "F");
            CollectionAssert.Contains(interact.Keycaps, "Enter");
            CollectionAssert.DoesNotContain(interact.Keycaps, "E");

            var skills = GameplayTutorialCopy.Get(GameplayTutorialStep.Skills);
            CollectionAssert.Contains(skills.Keycaps, "1");
            CollectionAssert.Contains(skills.Keycaps, "4");
            CollectionAssert.Contains(skills.Keycaps, "Botão Dir.");

            var inv = GameplayTutorialCopy.Get(GameplayTutorialStep.Inventory);
            CollectionAssert.Contains(inv.Keycaps, "I");
            CollectionAssert.Contains(inv.Keycaps, "C");

            var save = GameplayTutorialCopy.Get(GameplayTutorialStep.Save);
            CollectionAssert.Contains(save.Keycaps, "F5");

            var cam = GameplayTutorialCopy.Get(GameplayTutorialStep.Camera);
            CollectionAssert.Contains(cam.Keycaps, "Q");
            CollectionAssert.Contains(cam.Keycaps, "E");

            string summary = string.Join("\n", GameplayTutorialCopy.SummaryRows);
            StringAssert.Contains("Shift", summary);
            StringAssert.Contains("F5", summary);
            StringAssert.Contains("R  ·", summary);
            Assert.IsFalse(summary.Contains("Poção: 2"), "O glifo velho [2] da poção não pode aparecer.");
        }

        [Test]
        public void Layout_DoesNotOverlapMinimapSkillBarQuestTrackerOrSidebar()
        {
            foreach (var res in new[] { (1280f, 720f), (1920f, 1080f), (2560f, 1080f), (1920f, 1200f), (1680f, 1050f) })
            {
                foreach (bool summary in new[] { false, true })
                {
                    foreach (float inset in new[] { 0f, InventorySidebarLayout.Compute(res.Item1, res.Item2).RightInset })
                    {
                        var card = GameplayTutorialLayout.ComputeCard(res.Item1, res.Item2, inset, summary);
                        Assert.IsFalse(
                            GameplayTutorialLayout.OverlapsAnyReserved(card, res.Item1, res.Item2, inset),
                            $"Cartão sobrepôs o HUD em {res.Item1}x{res.Item2} summary={summary} inset={inset}");
                        Assert.GreaterOrEqual(card.Left, 0f);
                        Assert.LessOrEqual(card.Left + card.Width, res.Item1 - inset + 0.5f);
                    }
                }
            }
        }

        [Test]
        public void Overlay_BuildsNonBlockingCard_WithKeycapsSkipAndCursor()
        {
            var holder = new GameObject("TutorialOverlayHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var overlay = holder.AddComponent<GameplayTutorialOverlay>();
                overlay.Initialize(uiMgr, new GameSession(11));

                Assert.IsFalse(overlay.IsVisible);
                Assert.IsTrue(overlay.TryAutoStart(new PlayerJourneyProgressState(), true, false, false));
                Assert.IsTrue(overlay.IsVisible);
                Assert.IsTrue(GameCursorTheme.IsUiPointerRequired);

                var layer = uiMgr.Root.Q(GameplayTutorialOverlay.LayerName);
                var card = uiMgr.Root.Q(GameplayTutorialOverlay.CardName);
                var skip = uiMgr.Root.Q<Button>(GameplayTutorialOverlay.SkipButtonName);
                var next = uiMgr.Root.Q<Button>(GameplayTutorialOverlay.NextButtonName);
                Assert.IsNotNull(layer);
                Assert.IsNotNull(card);
                Assert.IsNotNull(skip);
                Assert.IsNotNull(next);
                Assert.AreEqual(PickingMode.Ignore, layer.pickingMode, "A camada não pode bloquear o mundo.");
                Assert.AreEqual(GameplayTutorialCopy.SkipButton, skip.text);
                Assert.AreEqual(GameplayTutorialCopy.NextButton, next.text);

                var title = uiMgr.Root.Q<Label>("gameplay_tutorial_title");
                Assert.AreEqual("Andar", title.text);
                var keys = uiMgr.Root.Q("gameplay_tutorial_keys");
                Assert.IsNotNull(keys);
                Assert.GreaterOrEqual(keys.childCount, 5, "Deve mostrar as teclas WASD e Clique.");

                overlay.RequestSkip();
                var confirm = uiMgr.Root.Q(GameplayTutorialOverlay.ConfirmName);
                Assert.IsNotNull(confirm);
                Assert.AreEqual(DisplayStyle.Flex, confirm.style.display.value);

                overlay.CancelSkip();
                Assert.AreEqual(DisplayStyle.None, confirm.style.display.value);
                Assert.IsTrue(overlay.IsVisible);
            }
            finally
            {
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void Overlay_SkipButton_PersistsAndHides_AndSummaryReopensWithoutResettingFlag()
        {
            var holder = new GameObject("TutorialOverlaySkipHolder");
            try
            {
                var session = new GameSession(21);
                session.ConfigureNewGameHero("Kael", false);
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var overlay = GameplayTutorialOverlay.Ensure(holder, uiMgr, session);
                Assert.IsTrue(overlay.TryAutoStart(session.Journey, true, false, false));

                overlay.RequestSkip();
                var yes = uiMgr.Root.Q<Button>("gameplay_tutorial_skip_yes");
                Assert.IsNotNull(yes);
                overlay.ConfirmSkip();

                Assert.IsFalse(overlay.IsVisible);
                Assert.IsTrue(session.Journey.GameplayTutorialFinished);
                Assert.IsTrue(session.Journey.GameplayTutorialSkipped);
                Assert.IsFalse(GameplayTutorialFlow.ShouldAutoStart(session.Journey, true, false, false));

                overlay.OpenSummaryOnly();
                Assert.IsTrue(overlay.IsVisible);
                Assert.AreEqual(GameplayTutorialStep.Summary, overlay.Flow.CurrentStep);
                var title = uiMgr.Root.Q<Label>("gameplay_tutorial_title");
                Assert.AreEqual(GameplayTutorialCopy.SummaryTitle, title.text);
                var skip = uiMgr.Root.Q<Button>(GameplayTutorialOverlay.SkipButtonName);
                Assert.AreEqual(DisplayStyle.None, skip.style.display.value, "No resumo reaberto não há PULAR.");

                overlay.Notify(GameplayTutorialAction.DismissSummary);
                Assert.IsFalse(overlay.IsVisible);
                Assert.IsTrue(session.Journey.GameplayTutorialFinished, "Fechar o resumo reaberto não apaga a conclusão.");
            }
            finally
            {
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void Settings_HasReviewTutorialButton()
        {
            var holder = new GameObject("SettingsReviewHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var settings = holder.AddComponent<SettingsModalPanel>();
                settings.Initialize(uiMgr);
                settings.Open(returnToMainMenu: false, initialTabIndex: 2);

                var btn = uiMgr.Root.Q<Button>("settings_review_tutorial");
                Assert.IsNotNull(btn, "O botão Rever tutorial / Atalhos deve existir na aba Controles.");
                Assert.AreEqual(GameplayTutorialCopy.SettingsReviewButton, btn.text);

                bool requested = false;
                settings.OnReviewTutorialRequested += () => requested = true;
                settings.RequestReviewTutorial();
                Assert.IsTrue(requested);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
