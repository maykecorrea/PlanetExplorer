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
        [SetUp]
        public void SetUp()
        {
            UserTutorialPersistence.ClearAccountForTests();
        }

        [TearDown]
        public void TearDown()
        {
            UserTutorialPersistence.ClearAccountForTests();
            HudSafeArea.ResetForTests();
            GameCursorTheme.ResetUiPointerForTests();
            TutorialKeyLabels.ResetResolverForTests();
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
            Assert.AreEqual(GameplayTutorialStep.CameraView, flow.CurrentStep);
            Assert.IsFalse(flow.Notify(GameplayTutorialAction.CameraRotate), "Girar não conclui o passo de zoom/inclinação/reset.");
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.CameraView));
            Assert.AreEqual(GameplayTutorialStep.Sprint, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.Sprint));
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
            Assert.AreEqual(GameplayTutorialStep.MapMenus, flow.CurrentStep);
            Assert.IsTrue(flow.Notify(GameplayTutorialAction.MapOrMenus));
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
        public void PreviousButton_NavigatesBackward_AndRestartStepByStep_ReplaysFromMove()
        {
            var flow = new GameplayTutorialFlow();
            flow.Start();
            Assert.IsFalse(flow.CanGoBack);
            Assert.IsFalse(flow.Notify(GameplayTutorialAction.PreviousButton));

            Assert.IsTrue(flow.Notify(GameplayTutorialAction.NextButton));
            Assert.AreEqual(GameplayTutorialStep.Camera, flow.CurrentStep);
            Assert.IsTrue(flow.CanGoBack);

            Assert.IsTrue(flow.Notify(GameplayTutorialAction.PreviousButton));
            Assert.AreEqual(GameplayTutorialStep.Move, flow.CurrentStep);
            Assert.IsFalse(flow.CanGoBack);

            flow.OpenSummaryOnly();
            Assert.IsTrue(flow.IsSummaryOnly);
            Assert.IsFalse(flow.CanGoBack);

            flow.RestartStepByStep();
            Assert.IsTrue(flow.IsVisible);
            Assert.IsFalse(flow.IsSummaryOnly);
            Assert.AreEqual(GameplayTutorialStep.Move, flow.CurrentStep);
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
            CollectionAssert.Contains(potion.Keycaps, "T");
            CollectionAssert.Contains(potion.Keycaps, "G");
            CollectionAssert.Contains(potion.Keycaps, "V");
            CollectionAssert.Contains(potion.Keycaps, "F4");
            CollectionAssert.Contains(potion.Keycaps, "I");
            CollectionAssert.DoesNotContain(potion.Keycaps, "F6", "F6 abre o Clã, não Itens/Poções.");
            CollectionAssert.DoesNotContain(potion.Keycaps, "2");
            StringAssert.Contains("R", potion.Body);
            StringAssert.Contains("F4", potion.Body);
            StringAssert.Contains("Uso Rápido", potion.Body);
            StringAssert.DoesNotContain("barra lateral", potion.Body.ToLowerInvariant());

            var interact = GameplayTutorialCopy.Get(GameplayTutorialStep.Interact);
            CollectionAssert.Contains(interact.Keycaps, "F");
            CollectionAssert.Contains(interact.Keycaps, "Enter");
            CollectionAssert.DoesNotContain(interact.Keycaps, "E");
            StringAssert.Contains("NPC", interact.Body);
            StringAssert.Contains("checkpoint", interact.Body);

            var skills = GameplayTutorialCopy.Get(GameplayTutorialStep.Skills);
            CollectionAssert.Contains(skills.Keycaps, "1");
            CollectionAssert.Contains(skills.Keycaps, "4");
            CollectionAssert.Contains(skills.Keycaps, "5–8");
            CollectionAssert.Contains(skills.Keycaps, "Botão Dir.");
            CollectionAssert.Contains(skills.GamepadCaps, "Y");
            CollectionAssert.Contains(skills.GamepadCaps, "△");

            var inv = GameplayTutorialCopy.Get(GameplayTutorialStep.Inventory);
            CollectionAssert.Contains(inv.Keycaps, "I");
            CollectionAssert.Contains(inv.Keycaps, "C");
            CollectionAssert.Contains(inv.Keycaps, "O");
            CollectionAssert.Contains(inv.Keycaps, "K");
            CollectionAssert.Contains(inv.Keycaps, "P");
            CollectionAssert.Contains(inv.Keycaps, "F6");

            var save = GameplayTutorialCopy.Get(GameplayTutorialStep.Save);
            CollectionAssert.Contains(save.Keycaps, "F5");

            var cam = GameplayTutorialCopy.Get(GameplayTutorialStep.Camera);
            CollectionAssert.Contains(cam.Keycaps, "Q");
            CollectionAssert.Contains(cam.Keycaps, "E");
            CollectionAssert.Contains(cam.Keycaps, "Ctrl + mouse");
            CollectionAssert.Contains(cam.Keycaps, "Botão Dir. + arrastar");

            // Zoom, inclinação e reset da câmera (t666u): teclas reais, nada inventado.
            var camView = GameplayTutorialCopy.Get(GameplayTutorialStep.CameraView);
            CollectionAssert.Contains(camView.Keycaps, "Roda do mouse");
            CollectionAssert.Contains(camView.Keycaps, "Ctrl + mouse");
            CollectionAssert.Contains(camView.Keycaps, "Home");
            CollectionAssert.Contains(camView.GamepadCaps, "R3");
            StringAssert.Contains("Home", camView.Body);
            StringAssert.Contains("inclinar", camView.Body);

            var sprint = GameplayTutorialCopy.Get(GameplayTutorialStep.Sprint);
            CollectionAssert.Contains(sprint.Keycaps, "Shift");
            CollectionAssert.Contains(sprint.Keycaps, "Alt");

            var mapMenus = GameplayTutorialCopy.Get(GameplayTutorialStep.MapMenus);
            foreach (var k in new[] { "M", "N", "J", "Y", "Esc" })
                CollectionAssert.Contains(mapMenus.Keycaps, k);
            CollectionAssert.DoesNotContain(mapMenus.Keycaps, "B");
            StringAssert.Contains("menu", mapMenus.Body.ToLowerInvariant());

            var move = GameplayTutorialCopy.Get(GameplayTutorialStep.Move);
            Assert.AreEqual(GameplayTutorialCopy.MoveBody, move.Body);
            CollectionAssert.AreEqual(new[] { "W", "A", "S", "D" }, move.Keycaps);
            CollectionAssert.DoesNotContain(move.Keycaps, "Clique (mover)");
            CollectionAssert.DoesNotContain(move.Keycaps, "Clique");
            Assert.AreEqual("Stick Esq.", move.GamepadCaps[0]);
            Assert.AreEqual(GameplayTutorialCopy.MoveClickCaption, move.Caption);

            // Nenhuma carta de passo usa o clique-para-andar como keycap (evita o empilhamento do 01).
            foreach (GameplayTutorialStep step in System.Enum.GetValues(typeof(GameplayTutorialStep)))
            {
                var copy = GameplayTutorialCopy.Get(step);
                CollectionAssert.DoesNotContain(copy.Keycaps, "Clique (mover)");
                foreach (var cap in copy.Keycaps)
                    Assert.IsFalse((cap ?? "").StartsWith("Clique (mover)"), step + " não deve ter keycap de clique-para-andar.");
            }

            var grid = GameplayTutorialCopy.SummaryGrid;
            Assert.AreEqual(12, grid.Length);
            CollectionAssert.Contains(System.Array.Find(grid, r => r.ActionName == "Câmera").KeyboardCaps, "Home");
            // Resumo mostra todos os atalhos de interface: I, C, K, P, O, F6 (Clã), J, M, N, F5, Esc, Y e Tab (Bestiário abre pelo menu, sem tecla B).
            var allCaps = new System.Collections.Generic.List<string>();
            foreach (var r in grid) if (r.Group == TutorialSummaryGroup.Interface) allCaps.AddRange(r.KeyboardCaps);
            foreach (var k in new[] { "I", "C", "K", "P", "O", "F6", "J", "M", "N", "F5", "Esc", "Y", "Tab" })
                CollectionAssert.Contains(allCaps, k, "Faltou a tecla " + k + " no resumo.");
            CollectionAssert.DoesNotContain(allCaps, "B", "Bestiário não deve listar atalho B no resumo.");
            Assert.AreEqual(TutorialSummaryGroup.Movement, grid[0].Group);
            var potionRow = System.Array.Find(grid, r => r.ActionName == "Poção");
            Assert.AreEqual(TutorialSummaryGroup.Combat, potionRow.Group);
            Assert.AreEqual(TutorialSummaryGroup.Interface, System.Array.Find(grid, r => r.ActionName == "Salvar").Group);
            CollectionAssert.Contains(potionRow.KeyboardCaps, "R");
            CollectionAssert.Contains(potionRow.KeyboardCaps, "T");
            CollectionAssert.Contains(potionRow.KeyboardCaps, "G");
            CollectionAssert.Contains(potionRow.KeyboardCaps, "V");
            CollectionAssert.Contains(potionRow.KeyboardCaps, "F4");
            CollectionAssert.DoesNotContain(potionRow.KeyboardCaps, "H", "H é a detonação de minas no voo espacial, não um 5º slot de poção.");
            CollectionAssert.DoesNotContain(potionRow.KeyboardCaps, "2");
            CollectionAssert.Contains(System.Array.Find(grid, r => r.ActionName == "Correr").KeyboardCaps, "Shift");
            CollectionAssert.Contains(System.Array.Find(grid, r => r.ActionName == "Salvar").KeyboardCaps, "F5");
            StringAssert.Contains("zoom", System.Array.Find(grid, r => r.ActionName == "Câmera").Subtitle.ToLowerInvariant());
            StringAssert.Contains("esquiva", System.Array.Find(grid, r => r.ActionName == "Correr").Subtitle);
            Assert.AreEqual(GameplayTutorialCopy.GroupMovement, GameplayTutorialCopy.GroupTitle(TutorialSummaryGroup.Movement));
            Assert.AreEqual(GameplayTutorialCopy.GroupCombat, GameplayTutorialCopy.GroupTitle(TutorialSummaryGroup.Combat));
            Assert.AreEqual(GameplayTutorialCopy.GroupInterface, GameplayTutorialCopy.GroupTitle(TutorialSummaryGroup.Interface));

            // Verifica que cada um dos 11 passos possui spotlight correto (Poções no dock unificado, Salvar sem minimapa falso) e fala única do SYRON.
            Assert.IsTrue(GameplayTutorialOverlay.TryResolveStepSpotlight(GameplayTutorialStep.Potion, 1920f, 1080f, 0f, out Rect potSpot, out _));
            Assert.Less(potSpot.center.x, 1200f, "Poções ficam no dock central unificado, nunca na lateral direita.");
            Assert.Greater(potSpot.center.x, 720f, "Poções ficam no dock central unificado.");
            Assert.IsFalse(GameplayTutorialOverlay.TryResolveStepSpotlight(GameplayTutorialStep.Save, 1920f, 1080f, 0f, out _, out _),
                "Passo Salvar (F5) não deve apontar erroneamente para o minimapa.");
            var syraaLines = new System.Collections.Generic.HashSet<string>();
            for (int si = 0; si < GameplayTutorialFlow.InteractiveStepCount; si++)
            {
                var line = AnuAiGuideTutorialCatalog.GetCompanionLine(AnuAiCompanionTutorialId.Gameplay, si, PlanetDiscover.Core.GameLanguage.BR);
                Assert.AreNotEqual("syraa_gp_summary", line.AudioId, $"Passo {si} não deve exibir a fala de resumo.");
                Assert.IsTrue(syraaLines.Add(line.SpokenLine), $"Fala duplicada do SYRON no passo {si}.");
            }
            Assert.AreEqual("syraa_gp_summary", AnuAiGuideTutorialCatalog.GetCompanionLine(AnuAiCompanionTutorialId.Gameplay, 11, PlanetDiscover.Core.GameLanguage.BR).AudioId);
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
                var caps = keys.Query(className: "pd-keycap").ToList();
                Assert.GreaterOrEqual(caps.Count, 5, "Deve mostrar as teclas WASD e o pill do stick.");
                foreach (var cap in caps)
                    StringAssert.DoesNotContain("Clique (mover)", cap is Label lbl ? lbl.text : cap.name ?? "", "Clique-para-andar não é keycap.");
                var caption = uiMgr.Root.Q<Label>("gameplay_tutorial_key_caption");
                Assert.IsNotNull(caption);
                Assert.AreEqual(GameplayTutorialCopy.MoveClickCaption, caption.text);
                Assert.AreEqual(GameplayTutorialCopy.MoveBody, uiMgr.Root.Q<Label>("gameplay_tutorial_body").text);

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
        public void TutorialKeyLabels_ExposeRealDefaults_AndResolverOverridesCopy()
        {
            Assert.AreEqual("R", TutorialKeyLabels.Get(TutorialKeyAction.Potion));
            Assert.AreEqual("F", TutorialKeyLabels.Get(TutorialKeyAction.Interact));
            Assert.AreEqual("Espaço", TutorialKeyLabels.Get(TutorialKeyAction.Attack));
            Assert.AreEqual("Enter", TutorialKeyLabels.Get(TutorialKeyAction.Confirm));
            Assert.AreEqual("Esc", TutorialKeyLabels.Get(TutorialKeyAction.Cancel));
            Assert.AreEqual("Shift", TutorialKeyLabels.Get(TutorialKeyAction.Sprint));
            Assert.AreEqual("Alt", TutorialKeyLabels.Get(TutorialKeyAction.SprintDodge));
            Assert.AreEqual(4, (int)TutorialKeyAction.Interact, "Valores 0-35 devem coincidir com GameInputAction.");
            Assert.AreEqual(16, (int)TutorialKeyAction.Potion);
            Assert.AreEqual(19, (int)TutorialKeyAction.SprintDodge);
            Assert.AreEqual(23, (int)TutorialKeyAction.QuickSave);
            Assert.AreEqual(35, (int)TutorialKeyAction.Attributes);
            Assert.AreEqual("[F] Abrir Baú", TutorialKeyLabels.FormatInteractPrompt("Abrir Baú"));
            Assert.AreNotEqual("2", TutorialKeyLabels.Get(TutorialKeyAction.Potion));
            Assert.AreNotEqual("E", TutorialKeyLabels.Get(TutorialKeyAction.Interact));

            TutorialKeyLabels.Resolver = a => a == TutorialKeyAction.Potion ? "P" : null;
            Assert.AreEqual("P", TutorialKeyLabels.Get(TutorialKeyAction.Potion));
            Assert.AreEqual("F", TutorialKeyLabels.Get(TutorialKeyAction.Interact), "Ações sem override caem no padrão.");
            var copy = GameplayTutorialCopy.Get(GameplayTutorialStep.Potion);
            CollectionAssert.Contains(copy.Keycaps, "P");
            StringAssert.Contains("P", copy.Body);
            TutorialKeyLabels.ResetResolverForTests();
        }

        [Test]
        public void OrnateFrames_ApplyOfficialArt_WithoutFlatBorders()
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var el = new VisualElement();
            PdOrnateFrameStyle.ApplyCard(el, tex);
            Assert.IsTrue(el.ClassListContains("pd-frame-card"));
            Assert.IsTrue(el.ClassListContains("pd-has-art-bg"));
            Assert.AreEqual(0f, el.style.borderTopWidth.value, 0.01f);
            Assert.IsNotNull(el.style.backgroundImage.value.texture);

            var btn = PDDesignSystem.CreateButton("Próximo", PDButtonStyle.Gold, null, PdOrnateFrameStyle.ButtonHeight);
            PdOrnateFrameStyle.ApplyGoldButton(btn, tex);
            Assert.IsTrue(btn.ClassListContains("pd-frame-btn-gold"));
            Assert.IsTrue(btn.ClassListContains("pd-has-art-bg"));
            Assert.IsFalse(btn.ClassListContains("pd-btn-gold"), "Deve remover pd-btn-gold para não vazar fundo amarelo/borda branca nos cantos chanfrados.");
            Assert.IsTrue(PDDesignSystem.HasCustomBackgroundArt(btn));
            Assert.AreEqual(0f, btn.style.backgroundColor.value.a, 0.001f);
            Assert.AreEqual(0f, btn.style.borderLeftWidth.value, 0.01f);
            Assert.AreEqual(0f, btn.style.borderTopLeftRadius.value.value, 0.01f);

            var ghost = new Button();
            PdOrnateFrameStyle.ApplyGhostButton(ghost, tex);
            Assert.IsTrue(ghost.ClassListContains("pd-frame-btn-ghost"));

            var cap = new Label("R");
            PdOrnateFrameStyle.ApplyKeycap(cap, tex);
            Assert.IsTrue(cap.ClassListContains("pd-frame-keycap"));
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void Overlay_AttackStep_RendersPlayStationSquareAsVectorIcon_NotRawTofuText()
        {
            var holder = new GameObject("TutorialOverlayAttackHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var overlay = holder.AddComponent<GameplayTutorialOverlay>();
                overlay.Initialize(uiMgr, new GameSession(31));

                Assert.IsTrue(overlay.TryAutoStart(new PlayerJourneyProgressState(), true, false, false));
                Assert.IsTrue(overlay.Notify(GameplayTutorialAction.Move));
                Assert.IsTrue(overlay.Notify(GameplayTutorialAction.CameraRotate));
                Assert.IsTrue(overlay.Notify(GameplayTutorialAction.CameraView));
                Assert.IsTrue(overlay.Notify(GameplayTutorialAction.Sprint));
                Assert.AreEqual(GameplayTutorialStep.Attack, overlay.Flow.CurrentStep);

                var keys = uiMgr.Root.Q("gameplay_tutorial_keys");
                Assert.IsNotNull(keys);
                var padLabel = keys.Q<Label>("gameplay_tutorial_pad_label");
                Assert.IsNotNull(padLabel, "A linha do controle deve mostrar o marcador CONTROLE.");
                Assert.AreEqual("CONTROLE", padLabel.text);

                var psSquare = keys.Q<Label>("gameplay_tutorial_pad_icon_pssquare");
                Assert.IsNotNull(psSquare, "O botão Quadrado do PlayStation deve ser desenhado como ícone vetorial.");
                Assert.IsTrue(psSquare.ClassListContains("pd-keycap-vector"));
                Assert.AreEqual("", psSquare.text, "Não pode deixar o caractere Unicode □ cru na fonte (vira quadradinho tofu).");

                Assert.AreEqual("Click", PlanetDiscover.Core.EnglishTextCatalog.Translate("Clique"));
                Assert.AreEqual("CONTROLLER", PlanetDiscover.Core.EnglishTextCatalog.Translate("CONTROLE"));
                Assert.AreEqual(
                    "Click an enemy or press Space to attack.",
                    PlanetDiscover.Core.EnglishTextCatalog.Translate("Clique em um inimigo ou aperte Espaço para atacar."));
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

        [Test]
        public void Overlay_ModernVisualElements_ProgressBar_BackButton_AndTranslations()
        {
            var holder = new GameObject("TutorialOverlayModernHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var overlay = holder.AddComponent<GameplayTutorialOverlay>();
                overlay.Initialize(uiMgr, new GameSession(41));

                Assert.IsTrue(overlay.TryAutoStart(new PlayerJourneyProgressState(), true, false, false));

                var progress = uiMgr.Root.Q("gameplay_tutorial_progress");
                Assert.IsNotNull(progress, "Barra de progresso segmentada deve existir.");
                Assert.AreEqual(GameplayTutorialFlow.InteractiveStepCount, progress.childCount);

                var kicker = uiMgr.Root.Q<Label>("gameplay_tutorial_kicker");
                Assert.IsNotNull(kicker);
                StringAssert.Contains("1 / 11", kicker.text);

                var prev = uiMgr.Root.Q<Button>(GameplayTutorialOverlay.PrevButtonName);
                var next = uiMgr.Root.Q<Button>(GameplayTutorialOverlay.NextButtonName);
                var skip = uiMgr.Root.Q<Button>(GameplayTutorialOverlay.SkipButtonName);
                Assert.IsNotNull(prev);
                Assert.IsTrue(next.ClassListContains("pd-tw-btn"));
                Assert.IsTrue(skip.ClassListContains("pd-tw-btn"));
                Assert.IsTrue(prev.ClassListContains("pd-tw-btn"));
                Assert.AreEqual(DisplayStyle.None, prev.style.display.value, "No passo 1 o botão Anterior fica oculto.");

                // Avança até Habilidades (passo 6) e verifica Anterior + ícone vetorial △
                Assert.IsTrue(overlay.Notify(GameplayTutorialAction.NextButton));
                Assert.AreEqual(DisplayStyle.Flex, prev.style.display.value, "A partir do passo 2 o botão Anterior aparece.");
                for (int i = 0; i < 4; i++)
                    Assert.IsTrue(overlay.Notify(GameplayTutorialAction.NextButton));
                Assert.AreEqual(GameplayTutorialStep.Skills, overlay.Flow.CurrentStep);

                var psTriangle = uiMgr.Root.Q<Label>("gameplay_tutorial_pad_icon_pstriangle");
                Assert.IsNotNull(psTriangle, "O botão Triângulo do PlayStation deve ser desenhado como ícone vetorial.");
                Assert.IsTrue(psTriangle.ClassListContains("pd-keycap-vector"));
                Assert.AreEqual("", psTriangle.text);

                var modernCaps = uiMgr.Root.Q("gameplay_tutorial_keys").Query(className: "pd-tut-keycap-modern").ToList();
                Assert.GreaterOrEqual(modernCaps.Count, 5);

                // Valida traduções EN do tutorial atualizado
                Assert.AreEqual("Back", PlanetDiscover.Core.EnglishTextCatalog.Translate(GameplayTutorialCopy.PreviousButton));
                Assert.AreEqual("Replay step-by-step", PlanetDiscover.Core.EnglishTextCatalog.Translate(GameplayTutorialCopy.ReplayStepsButton));
                Assert.AreEqual("TUTORIAL  ·  STEP 4 / 11", PlanetDiscover.Core.EnglishTextCatalog.Translate("TUTORIAL  ·  PASSO 4 / 11"));
                Assert.AreEqual("Quick-Slot Potions", PlanetDiscover.Core.EnglishTextCatalog.Translate("Poções nos Atalhos"));
                var potionEn = PlanetDiscover.Core.EnglishTextCatalog.Translate(GameplayTutorialCopy.Get(GameplayTutorialStep.Potion).Body);
                StringAssert.Contains("Quick Use", potionEn);
                StringAssert.DoesNotContain("Uso Rápido", potionEn);
            }
            finally
            {
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void TryResolveStepSpotlight_WorldPracticeAndSaveSteps_ReturnFalse()
        {
            var unboxedSteps = new[]
            {
                GameplayTutorialStep.Move,
                GameplayTutorialStep.CameraView,
                GameplayTutorialStep.Sprint,
                GameplayTutorialStep.Interact,
                GameplayTutorialStep.Save,
                GameplayTutorialStep.Summary
            };

            foreach (var step in unboxedSteps)
            {
                Assert.IsFalse(
                    GameplayTutorialOverlay.TryResolveStepSpotlight(step, 1920f, 1080f, 0f, out Rect rect, out _, out string label),
                    $"Passo {step} não deve exibir spotlight artificial sobre o cenário.");
                Assert.AreEqual(0f, rect.width, 0.001f);
                Assert.AreEqual(0f, rect.height, 0.001f);
                Assert.AreEqual("", label);
            }
        }

        [Test]
        public void TryResolveStepSpotlight_Camera_TargetsTopRightBesideMinimap_AndYieldsToSidebar()
        {
            Assert.IsTrue(
                GameplayTutorialOverlay.TryResolveStepSpotlight(GameplayTutorialStep.Camera, 1920f, 1080f, 0f, out Rect camRect, out _, out string label));
            Assert.Greater(camRect.center.x, 1400f, "Camera spotlight deve apontar para o botão no topo-direito ao lado do minimapa.");
            Assert.Less(camRect.center.y, 200f, "Camera spotlight deve apontar para o topo-direito.");
            Assert.AreEqual("CAM LIVRE / AUTO", label);

            float sidebarInset = InventorySidebarLayout.Compute(1920f, 1080f).RightInset;
            Assert.IsTrue(HudRightRailStyle.YieldsToSidebar(sidebarInset));
            Assert.IsFalse(
                GameplayTutorialOverlay.TryResolveStepSpotlight(GameplayTutorialStep.Camera, 1920f, 1080f, sidebarInset, out _, out _),
                "Camera spotlight deve se ocultar quando a sidebar do inventário está aberta.");
            Assert.IsFalse(
                GameplayTutorialOverlay.TryResolveStepSpotlight(GameplayTutorialStep.MapMenus, 1920f, 1080f, sidebarInset, out _, out _),
                "MapMenus spotlight deve se ocultar quando a sidebar do inventário está aberta.");
        }

        [Test]
        public void TryResolveStepSpotlight_Attack_TargetsAutoAttackMedallion_WithoutOverlappingSkills()
        {
            Assert.IsTrue(
                GameplayTutorialOverlay.TryResolveStepSpotlight(GameplayTutorialStep.Attack, 1920f, 1080f, 0f, out Rect atkRect, out _, out string atkLabel));
            Assert.IsTrue(
                GameplayTutorialOverlay.TryResolveStepSpotlight(GameplayTutorialStep.Skills, 1920f, 1080f, 0f, out Rect skillsRect, out _, out string skillsLabel));
            Assert.IsTrue(
                GameplayTutorialOverlay.TryResolveStepSpotlight(GameplayTutorialStep.Potion, 1920f, 1080f, 0f, out Rect potionRect, out _, out _));

            Assert.Less(atkRect.center.x, 700f, "Attack spotlight deve apontar para o medalhão AUTO ATAQUE à esquerda das skills.");
            Assert.Greater(atkRect.center.y, 900f, "Attack spotlight deve ficar na borda inferior.");
            Assert.AreEqual("AUTO ATAQUE", atkLabel);
            Assert.AreEqual("BARRA DE HABILIDADES 1-8", skillsLabel);
            Assert.IsFalse(atkRect.Overlaps(skillsRect), $"Attack {atkRect} não pode sobrepor Skills {skillsRect}.");
            Assert.IsFalse(potionRect.Overlaps(skillsRect), $"Potion {potionRect} não pode sobrepor Skills {skillsRect}.");
            Assert.Greater(potionRect.center.x, 720f);
            Assert.Less(potionRect.center.x, 1200f);
        }

        [Test]
        public void TryResolveStepSpotlight_Inventory_UsesCurrentCardWidth_NotMaxCardWidth()
        {
            Assert.IsTrue(
                GameplayTutorialOverlay.TryResolveStepSpotlight(GameplayTutorialStep.Inventory, 1920f, 1080f, 0f, out Rect invRect, out _, out string label));
            Assert.AreEqual("HERÓI & INVENTÁRIO [I]", label);
            Assert.LessOrEqual(invRect.width, 420f, "Inventory spotlight deve usar CurrentCardWidth real (~360px), não MaxCardWidth (640px).");
            Assert.AreNotEqual(HudTopLeftLayout.MaxCardWidth, invRect.width);
            Assert.AreEqual(
                Mathf.Clamp(HudTopLeftLayout.CurrentCardWidth, 340f, HudTopLeftLayout.MaxCardWidth),
                invRect.width,
                0.01f);
        }

        [Test]
        public void TryResolveStepSpotlight_AllActiveSteps_ZeroCardAndPointerOverlaps_AcrossResolutions()
        {
            var resolutions = new[] { (1920f, 1080f), (1280f, 720f), (2560f, 1080f), (1680f, 1050f) };
            foreach (var res in resolutions)
            {
                float vw = res.Item1;
                float vh = res.Item2;
                foreach (GameplayTutorialStep step in System.Enum.GetValues(typeof(GameplayTutorialStep)))
                {
                    if (!GameplayTutorialOverlay.TryResolveStepSpotlight(step, vw, vh, 0f, out Rect spot, out _))
                        continue;

                    Assert.GreaterOrEqual(spot.xMin, 0f, $"{step} xMin fora @ {vw}x{vh}");
                    Assert.GreaterOrEqual(spot.yMin, 0f, $"{step} yMin fora @ {vw}x{vh}");
                    Assert.LessOrEqual(spot.xMax, vw + 0.01f, $"{step} xMax fora @ {vw}x{vh}");
                    Assert.LessOrEqual(spot.yMax, vh + 0.01f, $"{step} yMax fora @ {vw}x{vh}");

                    var card = GameplayTutorialLayout.ComputeCardAvoidingSpotlight(vw, vh, 0f, false, spot, true);
                    Assert.IsFalse(
                        GameplayTutorialLayout.OverlapsAnyReserved(card, vw, vh, 0f),
                        $"Card sobrepôs HUD em {step} @ {vw}x{vh}");

                    Rect cardTopDown = GameplayTutorialLayout.ToTopDownRect(card, vh);
                    Rect hole = TutorialSpotlightCoach.ClampSpotlightRect(TutorialSpotlightCoach.ExpandRect(spot, 8f), vw, vh);
                    var ptr = TutorialSpotlightCoach.ComputePointerPlacement(hole, cardTopDown, vw, vh);
                    if (ptr.IsValid)
                    {
                        Assert.IsFalse(
                            ptr.Bounds.Overlaps(cardTopDown),
                            $"Ponteiro sobrepôs card em {step} @ {vw}x{vh}");
                    }
                }
            }
        }

        [Test]
        public void ComputeBestCardPosition_WideTarget_StaysInViewportWithoutOverlapping()
        {
            const float vw = 1920f;
            const float vh = 1080f;
            // Simula painel amplo (>55% largura) como skill_tree_scroll
            Rect wideHole = new Rect(120f, 180f, 1680f, 660f);
            Rect card = TutorialSpotlightCoach.ComputeBestCardPosition(wideHole, 396f, 240f, vw, vh);

            Assert.IsFalse(card.Overlaps(wideHole), $"Card {card} sobrepôs alvo amplo {wideHole}.");
            Assert.GreaterOrEqual(card.xMin, 17.5f);
            Assert.GreaterOrEqual(card.yMin, 17.5f);
            Assert.LessOrEqual(card.xMax, vw - 17.5f);
            Assert.LessOrEqual(card.yMax, vh - 17.5f);
        }
    }
}
