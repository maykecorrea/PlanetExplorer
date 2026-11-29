using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;
using CharacterModalTab = PlanetDiscover.Presentation.UI.CharacterModalTab;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Abrir/fechar painéis (feat/uiux-hud, round 2): estado lógico, fechamento animado, reabrir no meio e CreateModalShell.</summary>
    public class HudPanelTransitionTests
    {
        private GameObject _holder;
        private UIThemeAndPanelManager _ui;

        [SetUp]
        public void Setup()
        {
            _holder = new GameObject("PanelTransitionTestsHolder");
            _ui = _holder.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
        }

        [TearDown]
        public void TearDown()
        {
            if (_holder == null) return;
            if (Application.isPlaying) Object.Destroy(_holder);
            else Object.DestroyImmediate(_holder);
            HudSafeArea.ResetForTests();
            GameCursorTheme.ResetUiPointerForTests();
        }

        // ------------------------------------------------------------ máquina de estados pura

        [Test]
        public void Visibility_Open_Close_IsLogicallyClosedAsSoonAsClosingStarts()
        {
            var s = new PanelVisibilityState();
            Assert.AreEqual(PanelPhase.Hidden, s.Phase);
            Assert.IsFalse(s.LogicalOpen);

            Assert.AreEqual(PanelPhase.Hidden, s.BeginOpen());
            Assert.IsTrue(s.LogicalOpen);
            Assert.IsTrue(s.InputAllowed);

            int token = s.BeginClose(animate: true);
            Assert.GreaterOrEqual(token, 0);
            Assert.IsFalse(s.LogicalOpen, "Fechando já conta como fechado.");
            Assert.IsFalse(s.InputAllowed, "Sem input durante o fechamento.");
            Assert.IsTrue(s.Displayed, "Mas ainda está na tela até a animação acabar.");

            Assert.IsTrue(s.CompleteClose(token));
            Assert.AreEqual(PanelPhase.Hidden, s.Phase);
            Assert.IsFalse(s.Displayed);
        }

        [Test]
        public void Visibility_ReopenMidClose_InvalidatesPendingFinish()
        {
            var s = new PanelVisibilityState();
            s.BeginOpen();
            int token = s.BeginClose(animate: true);

            Assert.AreEqual(PanelPhase.Closing, s.BeginOpen(), "Reabrir devolve Closing para a view reverter a saída.");
            Assert.IsTrue(s.LogicalOpen);
            Assert.IsFalse(s.CompleteClose(token), "O fim agendado do fechamento antigo não pode esconder o painel reaberto.");
            Assert.AreEqual(PanelPhase.Open, s.Phase);

            // Fecha de novo: token novo vale, o antigo continua inválido
            int token2 = s.BeginClose(animate: true);
            Assert.AreNotEqual(token, token2);
            Assert.IsFalse(s.CompleteClose(token));
            Assert.IsTrue(s.CompleteClose(token2));
        }

        [Test]
        public void Visibility_InstantClose_ForceHidden_AndRepeatedCalls()
        {
            var s = new PanelVisibilityState();
            Assert.AreEqual(-1, s.BeginClose(true), "Fechar o que já está escondido não faz nada.");

            s.BeginOpen();
            Assert.AreEqual(-1, s.BeginClose(animate: false), "Sem animação (EditMode/modo leve): escondido na hora.");
            Assert.AreEqual(PanelPhase.Hidden, s.Phase);

            s.BeginOpen();
            Assert.AreEqual(PanelPhase.Open, s.Phase);
            Assert.AreEqual(PanelPhase.Open, s.BeginOpen(), "Abrir de novo o que está aberto não muda nada.");

            int token = s.BeginClose(true);
            Assert.AreEqual(token, s.BeginClose(true), "Fechar durante o fechamento mantém a mesma animação.");
            Assert.AreEqual(-1, s.BeginClose(false), "Troca direta de painel termina o fechamento na hora.");
            Assert.AreEqual(PanelPhase.Hidden, s.Phase);
            Assert.IsFalse(s.CompleteClose(token));

            s.BeginOpen();
            s.ForceHidden();
            Assert.AreEqual(PanelPhase.Hidden, s.Phase);
        }

        [Test]
        public void CloseAnimation_Rules_OnlyInPlay_OutsideLowSpec_WhenVisibleAndAttached()
        {
            Assert.IsTrue(PanelTransitionAnimator.ShouldAnimateClose(true, false, true, true));
            Assert.IsFalse(PanelTransitionAnimator.ShouldAnimateClose(false, false, true, true), "EditMode: instantâneo.");
            Assert.IsFalse(PanelTransitionAnimator.ShouldAnimateClose(true, true, true, true), "Modo leve: instantâneo.");
            Assert.IsFalse(PanelTransitionAnimator.ShouldAnimateClose(true, false, false, true));
            Assert.IsFalse(PanelTransitionAnimator.ShouldAnimateClose(true, false, true, false), "Sem painel (UIDocument): instantâneo.");
            Assert.AreEqual(0.14f, PanelTransitionAnimator.CloseSeconds, 0.0001f);
            Assert.AreEqual(0.975f, PanelTransitionAnimator.CloseEndScale, 0.0001f);
        }

        // ------------------------------------------------------------ gerenciador (EditMode = instantâneo)

        [Test]
        public void Manager_LogicalState_FollowsOpenAndCloseAll_AndDisplayEndsHidden()
        {
            var el = new VisualElement();
            _ui.RegisterPanel(ExclusivePanelId.Settings, el);
            Assert.IsFalse(_ui.IsPanelOpen(ExclusivePanelId.Settings));
            Assert.AreEqual(DisplayStyle.None, el.style.display.value);

            _ui.OpenExclusive(ExclusivePanelId.Settings);
            Assert.IsTrue(_ui.IsPanelOpen(ExclusivePanelId.Settings));
            Assert.AreEqual(DisplayStyle.Flex, el.style.display.value);
            Assert.AreEqual(PanelPhase.Open, PanelTransitionAnimator.GetPhase(el));

            _ui.CloseAll();
            Assert.IsFalse(_ui.IsPanelOpen(ExclusivePanelId.Settings));
            Assert.AreEqual(DisplayStyle.None, el.style.display.value, "EditMode: sem animação, some na hora.");
            Assert.AreEqual(PanelPhase.Hidden, PanelTransitionAnimator.GetPhase(el));
            Assert.IsNull(el.Q(PanelTransitionAnimator.ClosingBlockerName), "Nenhum bloqueador sobra.");

            _ui.OpenExclusive(ExclusivePanelId.Settings); // reabrir limpo
            Assert.IsTrue(_ui.IsPanelOpen(ExclusivePanelId.Settings));
            Assert.AreEqual(DisplayStyle.Flex, el.style.display.value);
        }

        [Test]
        public void Manager_SwitchingPanels_HidesPreviousAtOnce_AndToggleCloses()
        {
            var a = new VisualElement();
            var b = new VisualElement();
            _ui.RegisterPanel(ExclusivePanelId.Settings, a);
            _ui.RegisterPanel(ExclusivePanelId.BestiaryCodex, b);

            _ui.OpenExclusive(ExclusivePanelId.Settings);
            _ui.OpenExclusive(ExclusivePanelId.BestiaryCodex);
            Assert.IsFalse(_ui.IsPanelOpen(ExclusivePanelId.Settings));
            Assert.IsTrue(_ui.IsPanelOpen(ExclusivePanelId.BestiaryCodex));
            Assert.AreEqual(DisplayStyle.None, a.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, b.style.display.value);

            _ui.ToggleExclusive(ExclusivePanelId.BestiaryCodex);
            Assert.IsFalse(_ui.IsPanelOpen(ExclusivePanelId.BestiaryCodex));
            Assert.IsFalse(_ui.IsPanelOpen(ExclusivePanelId.None), "None nunca conta como aberto.");
        }

        // ------------------------------------------------------------ CreateModalShell

        [Test]
        public void ModalShell_ZoomsTheWindow_AndRegistersLikeAnyPanel()
        {
            var (backdrop, window, body) = PDDesignSystem.CreateModalShell("K", "Titulo", "sub", 800f, () => _ui.CloseAll());
            Assert.IsNotNull(body);
            Assert.AreSame(window, PanelTransitionAnimator.ResolveZoomTarget(backdrop), "Fade no backdrop, zoom na janela.");

            _ui.RegisterPanel(ExclusivePanelId.Settings, backdrop);
            _ui.OpenExclusive(ExclusivePanelId.Settings);
            Assert.IsTrue(_ui.IsPanelOpen(ExclusivePanelId.Settings));
            Assert.AreEqual(DisplayStyle.Flex, backdrop.style.display.value);
            _ui.CloseAll();
            Assert.IsFalse(_ui.IsPanelOpen(ExclusivePanelId.Settings));
            Assert.AreEqual(DisplayStyle.None, backdrop.style.display.value);
        }

        [Test]
        public void ZoomTarget_FallsBackToFirstGlassOrPanelChild_ElseFadeOnly()
        {
            var root = new VisualElement();
            Assert.IsNull(PanelTransitionAnimator.ResolveZoomTarget(root), "Sem janela identificável: só fade.");
            var plain = new VisualElement();
            var panel = new VisualElement();
            panel.AddToClassList("pd-panel");
            root.Add(plain);
            root.Add(panel);
            Assert.AreSame(panel, PanelTransitionAnimator.ResolveZoomTarget(root));
        }

        // ------------------------------------------------------------ IsOpen lógico dos dois modais

        [Test]
        public void SplitCharacterModal_IsOpen_IsLogical_AcrossOpenCloseToggleAndExternalCloseAll()
        {
            var heroStage = _holder.AddComponent<Hero3DInspectionStage>();
            heroStage.EnsureBuilt();
            var modal = _holder.AddComponent<SplitCharacterModalPanel>();
            modal.Initialize(_ui, heroStage);

            Assert.IsFalse(modal.IsOpen);
            modal.Open(CharacterModalTab.Attributes);
            Assert.IsTrue(modal.IsOpen);
            modal.Close();
            Assert.IsFalse(modal.IsOpen);

            modal.Toggle(CharacterModalTab.Attributes);
            Assert.IsTrue(modal.IsOpen);
            _ui.CloseAll(); // fechado por fora (outro sistema)
            Assert.IsFalse(modal.IsOpen);

            modal.Open(CharacterModalTab.Inventory);
            _ui.OpenExclusive(ExclusivePanelId.Settings); // painel exclusivo que abre por cima fecha este
            Assert.IsFalse(modal.IsOpen);
        }

        [Test]
        public void DwarfModal_IsOpen_IsLogical_AcrossOpenAndClose()
        {
            var modal = _holder.AddComponent<DwarfMerchantAndBlacksmithModal>();
            modal.Initialize(_ui, new GameSession(9001));

            Assert.IsFalse(modal.IsOpen);
            modal.Open();
            Assert.IsTrue(modal.IsOpen);
            modal.Close();
            Assert.IsFalse(modal.IsOpen);
            modal.Open(DwarfModalView.ChoiceHub);
            Assert.IsTrue(modal.IsOpen);
            _ui.CloseAll();
            Assert.IsFalse(modal.IsOpen);
        }

        // ------------------------------------------------------------ estado em Dictionary + limpeza (round 3)

        [Test]
        public void StateTable_GetPhaseDoesNotCreateEntries_AndPruneKeepsOpenPanels()
        {
            int c0 = PanelTransitionAnimator.TrackedCount;
            Assert.AreEqual(PanelPhase.Hidden, PanelTransitionAnimator.GetPhase(new VisualElement()));
            Assert.AreEqual(c0, PanelTransitionAnimator.TrackedCount, "Só ler a fase não cria estado.");

            var hidden = new VisualElement[5];
            for (int i = 0; i < hidden.Length; i++)
            {
                hidden[i] = new VisualElement();
                PanelTransitionAnimator.ForceHidden(hidden[i]);
            }
            var open = new VisualElement();
            PanelTransitionAnimator.Show(open); // EditMode: abre na hora
            Assert.GreaterOrEqual(PanelTransitionAnimator.TrackedCount, c0 + 6);

            PanelTransitionAnimator.PruneDetached();
            Assert.AreEqual(PanelPhase.Open, PanelTransitionAnimator.GetPhase(open), "Painel aberto nunca perde o estado na limpeza.");
            Assert.IsTrue(PanelTransitionAnimator.IsLogicalOpen(open));
            Assert.IsTrue(PanelTransitionAnimator.IsVisibleOrClosing(open));

            PanelTransitionAnimator.Hide(open); // EditMode: fecha na hora
            Assert.IsFalse(PanelTransitionAnimator.IsLogicalOpen(open));
            Assert.IsFalse(PanelTransitionAnimator.IsVisibleOrClosing(open));
            PanelTransitionAnimator.PruneDetached();
            for (int i = 0; i < hidden.Length; i++)
                Assert.AreEqual(PanelPhase.Hidden, PanelTransitionAnimator.GetPhase(hidden[i]));
        }

        [Test]
        public void ZoomConfig_LivesInClasses_SelfZoomAndExplicitTargetWin()
        {
            var drawer = new VisualElement();
            drawer.AddToClassList("pd-panel");
            Assert.IsNull(PanelTransitionAnimator.ResolveZoomTarget(drawer), "Sem filho e sem marca: só fade.");
            PanelTransitionAnimator.SetSelfZoom(drawer);
            Assert.AreSame(drawer, PanelTransitionAnimator.ResolveZoomTarget(drawer));

            var root = new VisualElement();
            var panelChild = new VisualElement();
            panelChild.AddToClassList("pd-panel");
            var marked = new VisualElement();
            root.Add(panelChild);
            root.Add(marked);
            Assert.AreSame(panelChild, PanelTransitionAnimator.ResolveZoomTarget(root));
            PanelTransitionAnimator.SetZoomTarget(root, marked);
            Assert.AreSame(marked, PanelTransitionAnimator.ResolveZoomTarget(root), "Alvo explícito vence o fallback por classe.");

            var self = new VisualElement();
            PanelTransitionAnimator.SetZoomTarget(self, self);
            Assert.AreSame(self, PanelTransitionAnimator.ResolveZoomTarget(self));
        }

        [Test]
        public void Manager_VisibleOrClosing_FollowsPhase_AndModalsExposeIt()
        {
            var el = new VisualElement();
            _ui.RegisterPanel(ExclusivePanelId.Settings, el);
            Assert.IsFalse(_ui.IsPanelVisibleOrClosing(ExclusivePanelId.Settings));
            Assert.IsFalse(_ui.IsPanelVisibleOrClosing(ExclusivePanelId.BestiaryCodex), "Painel não registrado: falso.");

            _ui.OpenExclusive(ExclusivePanelId.Settings);
            Assert.IsTrue(_ui.IsPanelVisibleOrClosing(ExclusivePanelId.Settings));
            _ui.CloseAll(); // EditMode: sem animação, some na hora
            Assert.IsFalse(_ui.IsPanelVisibleOrClosing(ExclusivePanelId.Settings));

            var modal = _holder.AddComponent<DwarfMerchantAndBlacksmithModal>();
            modal.Initialize(_ui, new GameSession(9001));
            Assert.IsFalse(modal.IsVisibleOrClosing);
            modal.Open();
            Assert.IsTrue(modal.IsOpen);
            Assert.IsTrue(modal.IsVisibleOrClosing);
            modal.Close();
            Assert.IsFalse(modal.IsOpen);
            Assert.IsFalse(modal.IsVisibleOrClosing);
        }

        [Test]
        public void VisibleOrClosing_IsTrueWhileClosing_ButOpenIsNot()
        {
            // Mesma regra usada pelo gerenciador: durante Closing o painel segue na tela, mas já não está aberto.
            var s = new PanelVisibilityState();
            s.BeginOpen();
            s.BeginClose(animate: true);
            Assert.IsTrue(s.Displayed, "VisibleOrClosing");
            Assert.IsFalse(s.LogicalOpen, "IsOpen");
        }
    }
}
