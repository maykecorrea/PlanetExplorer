using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Cartão contextual, não bloqueante, do tutorial introdutório de jogabilidade.
    /// Vive no root do UI Toolkit (não é painel exclusivo) para o mundo continuar jogável.
    /// </summary>
    public sealed class GameplayTutorialOverlay : MonoBehaviour
    {
        public const string LayerName = "gameplay_tutorial_layer";
        public const string CardName = "gameplay_tutorial_card";
        public const string SkipButtonName = "gameplay_tutorial_skip";
        public const string PrevButtonName = "gameplay_tutorial_prev";
        public const string ReplayButtonName = "gameplay_tutorial_replay";
        public const string NextButtonName = "gameplay_tutorial_next";
        public const string ConfirmName = "gameplay_tutorial_skip_confirm";
        private const string InvulnerableOwnerId = "gameplay-tutorial";
        private const float LiveSpotlightRelayoutInterval = 0.15f;
        private static readonly Color ObsidianSurface = new Color(0.043f, 0.039f, 0.031f, 0.92f); // #0B0A08
        private static readonly Color AntiqueGoldTrim = new Color(0.82f, 0.66f, 0.34f, 0.42f);

        public GameplayTutorialFlow Flow { get; private set; } = new GameplayTutorialFlow();
        public bool IsVisible => Flow != null && Flow.IsVisible;
        public bool ConsumesEscape => IsVisible;

        public event Action Finished;

        private UIThemeAndPanelManager _ui;
        private GameSession _session;
        private VisualElement _layer;
        private TutorialSpotlightCoach _spotlight;
        private VisualElement _card;
        private VisualElement _confirm;
        private VisualElement _progressRow;
        private readonly VisualElement[] _progressSegments = new VisualElement[GameplayTutorialFlow.InteractiveStepCount];
        private Label _kicker;
        private Label _title;
        private Label _body;
        private VisualElement _keysRow;
        private Label _footer;
        private ScrollView _stepScroll;
        private VisualElement _summaryList;
        private VisualElement _summaryHost;
        private Label _summaryFoot;
        private AnuAiGuidePresenterStrip _syraaStrip;
        private Button _skipBtn;
        private Button _prevBtn;
        private Button _replayBtn;
        private Button _nextBtn;
        private bool _built;
        private bool _hasPainted;
        private GameplayTutorialStep _paintedStep;
        private bool _paintedConfirm;
        private bool _paintedSummaryOnly;
        private string _paintedLanguage = string.Empty;
        private GameLanguage _paintedLanguageValue;
        private float _nextLiveRelayoutTime;
        private HudCameraModeToggleButton _cachedCamBtn;

        public TutorialSpotlightCoach SpotlightCoach => _spotlight;

        public void Initialize(UIThemeAndPanelManager ui, GameSession session = null)
        {
            _ui = ui;
            _session = session;
            _ui?.EnsureInitialized();
            PlanetDiscover.Presentation.Input.TutorialKeyLabelsBridge.Install(); // teclas atuais (rebind), não os padrões
            BuildUi();
            HideVisuals();
        }

        public void BindSession(GameSession session)
        {
            _session = session ?? _session;
        }

        public static GameplayTutorialOverlay Ensure(GameObject host, UIThemeAndPanelManager theme, GameSession session)
        {
            if (host == null) return null;
            var overlay = host.GetComponent<GameplayTutorialOverlay>() ?? host.AddComponent<GameplayTutorialOverlay>();
            if (overlay._ui == null)
                overlay.Initialize(theme, session);
            else
                overlay.BindSession(session);
            return overlay;
        }

        public bool TryAutoStart(PlayerJourneyProgressState journey, bool isFirstGameplayMap, bool introDialogueOpen, bool alreadyWonEarlyCombat)
        {
            if (Flow.IsVisible || Flow.IsFinished) return false;
            if (journey != null && journey.GameplayTutorialFinished) return false;
            string accId = _session != null ? _session.ActiveAccountId : null;
            if (UserTutorialPersistence.HasSeen(UserTutorialId.GameplayIntro, accId)) return false;
            if (!GameplayTutorialFlow.ShouldAutoStart(journey, isFirstGameplayMap, introDialogueOpen, alreadyWonEarlyCombat))
                return false;
            Flow.Start();
            UserTutorialPersistence.MarkSeen(UserTutorialId.GameplayIntro, accId);
            RefreshVisuals();
            return true;
        }

        public void OpenSummaryOnly()
        {
            Flow.OpenSummaryOnly();
            RefreshVisuals();
        }

        public void RestartStepByStep()
        {
            Flow.Start();
            RefreshVisuals();
        }

        public bool Notify(GameplayTutorialAction action)
        {
            if (!IsVisible) return false;
            bool changed = Flow.Notify(action);
            if (changed)
            {
                if (action != GameplayTutorialAction.NextButton && action != GameplayTutorialAction.DismissSummary)
                    _spotlight?.FlashSuccess();
                OnFlowChanged();
            }
            return changed;
        }

        public void RequestSkip()
        {
            if (!IsVisible) return;
            Flow.RequestSkip();
            OnFlowChanged();
        }

        public void ConfirmSkip()
        {
            if (!IsVisible || !Flow.IsAwaitingSkipConfirm) return;
            Flow.ConfirmSkip();
            OnFlowChanged();
        }

        public void CancelSkip()
        {
            if (!Flow.IsAwaitingSkipConfirm) return;
            Flow.CancelSkip();
            OnFlowChanged();
        }

        private void OnEnable()
        {
            HudSafeArea.Changed += Relayout;
            TutorialKeyLabels.Changed += OnKeyLabelsChanged;
            if (_built && IsVisible)
                RefreshVisuals();
        }

        private void OnDisable()
        {
            HudSafeArea.Changed -= Relayout;
            TutorialKeyLabels.Changed -= OnKeyLabelsChanged;
            if (Flow != null && Flow.IsAwaitingSkipConfirm)
                Flow.CancelSkip();
            HideVisuals();
        }

        /// <summary>
        /// Botão do cartão: roda a ação, engole o clique que mudou/fechou o passo (até soltar + 1 frame, mín. 0,15 s)
        /// e tira o foco do botão (senão o Espaço do passo "Atacar" também "clicaria" o Próximo focado).
        /// </summary>
        private Action FromUiButton(Action action)
        {
            return () =>
            {
                action?.Invoke();
                PlanetDiscover.Presentation.Input.UIInputBlocker.SwallowPointer();
                var focused = _layer?.panel?.focusController?.focusedElement;
                focused?.Blur();
            };
        }

        private void OnDestroy()
        {
            _cachedCamBtn = null;
            _nextLiveRelayoutTime = 0f;
            _syraaStrip?.StopVoiceAndReset();
            _spotlight?.DisposeBlurResources();
            PlanetDiscover.Presentation.Input.UIInputBlocker.UnregisterPickArea(_card);
            PlanetDiscover.Presentation.Input.UIInputBlocker.UnregisterPickArea(_confirm);
            HudSafeArea.Changed -= Relayout;
            TutorialKeyLabels.Changed -= OnKeyLabelsChanged;
            GameCursorTheme.SetUiPointerRequired(GameplayTutorialCopy.CursorSourceId, false);
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            if (_layer != null && _layer.parent != null)
                _layer.RemoveFromHierarchy();
        }

        private void Update()
        {
            if (!IsVisible) return;
            if (_built && _hasPainted && LocalizationCatalog.ActiveLanguage != _paintedLanguageValue)
                RefreshVisuals();
            PollSkipAndConfirm();
            if (!Flow.IsAwaitingSkipConfirm && !Flow.IsSummaryOnly && !Flow.IsSummary)
            {
                PollGameplayActions();
                PollLiveSpotlightRelayout();
            }
            else if (Flow.IsSummary && !Flow.IsAwaitingSkipConfirm)
                PollSummaryDismiss();
        }

        private void PollLiveSpotlightRelayout()
        {
            if (Flow.IsSummary || Flow.IsSummaryOnly || Flow.IsAwaitingSkipConfirm)
                return;
            var step = Flow.CurrentStep;
            if (step != GameplayTutorialStep.Camera && step != GameplayTutorialStep.Attack && step != GameplayTutorialStep.Inventory)
                return;
            float now = Time.unscaledTime;
            if (now < _nextLiveRelayoutTime)
                return;
            _nextLiveRelayoutTime = now + LiveSpotlightRelayoutInterval;
            Relayout();
        }

        private void PollSkipAndConfirm()
        {
            bool esc = DesktopInputRouter.WasCloseModalPressed();
            if (Flow.IsAwaitingSkipConfirm)
            {
                if (esc)
                    CancelSkip();
                return;
            }
            if (esc)
            {
                if (Flow.IsSummaryOnly)
                    Notify(GameplayTutorialAction.DismissSummary);
                else
                    RequestSkip();
            }
        }

        private void PollGameplayActions()
        {
            if (DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f)
                Notify(GameplayTutorialAction.Move);
            if (DesktopInputRouter.WasCameraRotateLeftPressed() || DesktopInputRouter.WasCameraRotateRightPressed()
                || PlanetDiscover.Presentation.Input.CameraOrbitInput.IsOrbiting)
                Notify(GameplayTutorialAction.CameraRotate);

            // Passos novos (guardados pelo passo atual para um mesmo gesto não pular dois passos de uma vez).
            switch (Flow.CurrentStep)
            {
                case GameplayTutorialStep.CameraView:
                    if (WasCameraZoomTiltOrResetUsed())
                        Notify(GameplayTutorialAction.CameraView);
                    break;
                case GameplayTutorialStep.Sprint:
                    if ((DesktopInputRouter.IsSprintHeld() && DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f)
                        || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.SprintDodge))
                        Notify(GameplayTutorialAction.Sprint);
                    break;
                case GameplayTutorialStep.MapMenus:
                    if (PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.Map)
                        || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.Minimap)
                        || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.Journal)
                        || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.PartyAI))
                        Notify(GameplayTutorialAction.MapOrMenus);
                    break;
            }

            var mouse = Mouse.current;
            bool leftClick = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (DesktopInputRouter.WasPrimaryAttackPressed() && !leftClick)
                Notify(GameplayTutorialAction.Attack);

            if (!PlanetDiscover.Presentation.Input.UIInputBlocker.AreGameplayKeysBlocked
                && (SkillHotbarInput.TryReadPressedSlot() >= 0
                    || PlanetDiscover.Presentation.Input.CameraOrbitInput.WorldRightClickThisFrame()
                    || (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame)))
                Notify(GameplayTutorialAction.Skill);

            var kb = Keyboard.current;
            bool kbAllowed = !PlanetDiscover.Presentation.Input.GameInputBindings.IsListening
                && !PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused();
            bool quickPotionExtra = kbAllowed && kb != null && (kb.gKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame || kb.f4Key.wasPressedThisFrame);
            if (DesktopInputRouter.WasUsePotionPressed() || DesktopInputRouter.WasUseManaPotionPressed() || quickPotionExtra)
                Notify(GameplayTutorialAction.Potion);

            if (DesktopInputRouter.WasQuickSavePressed())
                Notify(GameplayTutorialAction.QuickSave);

            if (PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.Inventory)
                || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.CharacterSheet)
                || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.Attributes)
                || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.Equipment)
                || PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.SkillTree))
                Notify(GameplayTutorialAction.OpenInventoryOrCharacter);

            var gp = Gamepad.current;
            if (gp != null && gp.selectButton.wasPressedThisFrame)
                Notify(GameplayTutorialAction.OpenInventoryOrCharacter);
        }

        /// <summary>Zoom (roda/analógico), inclinação (arrasto vertical da órbita) ou reset da câmera (tecla / R3).</summary>
        private static bool WasCameraZoomTiltOrResetUsed()
        {
            if (PlanetDiscover.Presentation.Input.GameInputBindings.WasPressed(PlanetDiscover.Presentation.Input.GameInputAction.CameraReset))
                return true;
            var gp = Gamepad.current;
            if (gp != null && gp.rightStickButton.wasPressedThisFrame) return true;
            if (Mathf.Abs(DesktopInputRouter.GetCameraZoomDelta(Time.unscaledDeltaTime)) > 0.001f
                && !PlanetDiscover.Presentation.Input.UIInputBlocker.IsWorldPointerBlocked)
                return true;
            var orbit = PlanetDiscover.Presentation.Input.CameraOrbitInput.Poll();
            return orbit.Orbiting && Mathf.Abs(orbit.OrbitDelta.y) > 1.5f;
        }

        private void PollSummaryDismiss()
        {
            if (DesktopInputRouter.WasInteractOrConfirmPressed())
                Notify(GameplayTutorialAction.DismissSummary);
        }

        private void OnFlowChanged()
        {
            if (Flow.IsFinished)
                PersistAndHide();
            else
                RefreshVisuals();
        }

        private void PersistAndHide()
        {
            UserTutorialPersistence.MarkSeen(UserTutorialId.GameplayIntro, _session != null ? _session.ActiveAccountId : null);
            if (_session != null)
                _session.MarkGameplayTutorialFinished(Flow.WasSkipped);
            else
                Flow.ApplyPersistence(null);
            HideVisuals();
            Finished?.Invoke();
        }

        private void BuildUi()
        {
            if (_built || _ui == null || _ui.Root == null) return;
            _layer = new VisualElement { name = LayerName, pickingMode = PickingMode.Ignore };
            _layer.AddToClassList("pd-tut-layer");
            _layer.style.position = Position.Absolute;
            _layer.style.left = 0;
            _layer.style.top = 0;
            _layer.style.right = 0;
            _layer.style.bottom = 0;

            // Coach AAA não bloqueante com Backdrop Blur real + recorte spotlight nítido + ponteiro holográfico,
            // mantendo o mundo 3D 100% clicável e jogável para prática imediata.
            _spotlight = new TutorialSpotlightCoach(blockOutside: false, dimAlpha: 0.62f);
            _layer.Add(_spotlight);

            _card = new VisualElement { name = CardName, pickingMode = PickingMode.Position };
            _card.AddToClassList("pd-tut-card");
            _card.style.position = Position.Absolute;
            TutorialAaaTheme.ApplyModalFrame(_card, CosmicTheme.Gold, compact: false);

            // Cabeçalho AAA: medalhão de passo + pílula de etapa (TUTORIAL · PASSO X/11) + barra segmentada dourado-ciano
            var headerRow = new VisualElement { name = "gameplay_tutorial_header", pickingMode = PickingMode.Ignore };
            headerRow.AddToClassList("pd-tut-header-row");

            var kickerCluster = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerCluster.style.flexDirection = FlexDirection.Row;
            kickerCluster.style.alignItems = Align.Center;
            kickerCluster.style.flexShrink = 0;

            var stepBadge = TutorialAaaTheme.CreateStepBadge(32f, "gameplay_tutorial_step_badge");
            kickerCluster.Add(stepBadge);

            _kicker = new Label("TUTORIAL") { name = "gameplay_tutorial_kicker" };
            _kicker.AddToClassList("pd-tut-kicker");
            _kicker.pickingMode = PickingMode.Ignore;
            _kicker.style.backgroundColor = ObsidianSurface;
            _kicker.style.borderTopColor = _kicker.style.borderBottomColor =
                _kicker.style.borderLeftColor = _kicker.style.borderRightColor = AntiqueGoldTrim;
            _kicker.style.color = new Color(0.95f, 0.86f, 0.60f, 1f);
            kickerCluster.Add(_kicker);
            headerRow.Add(kickerCluster);

            _progressRow = new VisualElement { name = "gameplay_tutorial_progress", pickingMode = PickingMode.Ignore };
            _progressRow.AddToClassList("pd-tut-progress");
            for (int i = 0; i < _progressSegments.Length; i++)
            {
                var seg = new VisualElement { pickingMode = PickingMode.Ignore };
                seg.AddToClassList("pd-tut-progress-seg");
                seg.style.height = 6;
                seg.style.borderTopLeftRadius = seg.style.borderTopRightRadius =
                    seg.style.borderBottomLeftRadius = seg.style.borderBottomRightRadius = 3;
                _progressSegments[i] = seg;
                _progressRow.Add(seg);
            }
            headerRow.Add(_progressRow);
            _card.Add(headerRow);

            _title = new Label { name = "gameplay_tutorial_title" };
            _title.AddToClassList("pd-tut-title");
            _title.pickingMode = PickingMode.Ignore;
            _title.style.color = TutorialAaaTheme.GoldBright;
            _title.style.fontSize = 24f;
            _title.style.unityFontStyleAndWeight = FontStyle.Bold;
            _card.Add(_title);

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("pd-tut-divider");
            divider.style.height = 1.5f;
            divider.style.backgroundColor = new Color(0.88f, 0.72f, 0.34f, 0.42f);
            _card.Add(divider);

            _stepScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "gameplay_tutorial_step_scroll",
                pickingMode = PickingMode.Position
            };
            _stepScroll.style.flexGrow = 1;
            _stepScroll.style.flexShrink = 1;
            _stepScroll.style.minHeight = 0;
            _stepScroll.style.marginBottom = 4;
            _stepScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _syraaStrip = new AnuAiGuidePresenterStrip("GameplayTutorialSyraaStrip");
            _stepScroll.Add(_syraaStrip);

            _body = new Label { name = "gameplay_tutorial_body" };
            _body.AddToClassList("pd-tut-body");
            _body.pickingMode = PickingMode.Ignore;
            _body.style.color = new Color(0.92f, 0.96f, 1.00f, 1f);
            _stepScroll.Add(_body);

            _keysRow = new VisualElement { name = "gameplay_tutorial_keys", pickingMode = PickingMode.Ignore };
            _keysRow.AddToClassList("pd-tut-keys");
            _keysRow.style.backgroundColor = ObsidianSurface;
            _keysRow.style.borderTopColor = _keysRow.style.borderBottomColor =
                _keysRow.style.borderLeftColor = _keysRow.style.borderRightColor = AntiqueGoldTrim;
            _stepScroll.Add(_keysRow);

            _footer = new Label { name = "gameplay_tutorial_footer" };
            _footer.AddToClassList("pd-tut-footer");
            _footer.pickingMode = PickingMode.Ignore;
            _footer.style.backgroundColor = ObsidianSurface;
            _footer.style.borderLeftColor = AntiqueGoldTrim;
            _footer.style.color = new Color(0.94f, 0.90f, 0.80f, 1f);
            _footer.style.marginBottom = 4;
            _stepScroll.Add(_footer);
            _card.Add(_stepScroll);

            // Em 1920×1080 o resumo cabe inteiro sem barra; em telas menores (ex.: 1280×720) rola suave sem cortar linhas.
            var summaryHost = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "gameplay_tutorial_summary_list",
                pickingMode = PickingMode.Position
            };
            summaryHost.AddToClassList("pd-tut-summary");
            summaryHost.style.flexGrow = 1;
            summaryHost.style.flexShrink = 1;
            summaryHost.style.minHeight = 0;
            summaryHost.style.flexDirection = FlexDirection.Column;
            summaryHost.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _summaryHost = summaryHost;
            _summaryList = summaryHost;
            _card.Add(summaryHost);

            _card.style.flexDirection = FlexDirection.Column;

            // Rodapé de ações com botões AAA esculpidos (obsidiana-ciano secundário e ouro imperial primário)
            var actions = new VisualElement { name = "gameplay_tutorial_actions" };
            actions.AddToClassList("pd-tut-actions");

            _skipBtn = new Button(FromUiButton(RequestSkip)) { name = SkipButtonName, text = GameplayTutorialCopy.SkipButton };
            _skipBtn.AddToClassList("pd-tw-btn");
            _skipBtn.AddToClassList("pd-tw-btn-slate");
            TutorialAaaTheme.ApplySecondaryButton(_skipBtn, height: 42f, minWidth: 158f, cyanTint: false);
            _skipBtn.style.fontSize = 12f;
            _skipBtn.style.marginRight = 8;
            actions.Add(_skipBtn);

            _replayBtn = new Button(FromUiButton(RestartStepByStep)) { name = ReplayButtonName, text = GameplayTutorialCopy.ReplayStepsButton };
            _replayBtn.AddToClassList("pd-tw-btn");
            _replayBtn.AddToClassList("pd-tw-btn-cyan");
            TutorialAaaTheme.ApplySecondaryButton(_replayBtn, height: 42f, minWidth: 184f, cyanTint: true);
            _replayBtn.style.fontSize = 12.5f;
            _replayBtn.style.marginRight = 8;
            _replayBtn.style.display = DisplayStyle.None;
            actions.Add(_replayBtn);

            var rightGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            rightGroup.style.flexDirection = FlexDirection.Row;
            rightGroup.style.alignItems = Align.Center;
            rightGroup.style.flexGrow = 1;
            rightGroup.style.justifyContent = Justify.FlexEnd;

            _prevBtn = new Button(FromUiButton(() => Notify(GameplayTutorialAction.PreviousButton)))
            {
                name = PrevButtonName,
                text = GameplayTutorialCopy.PreviousButton
            };
            _prevBtn.AddToClassList("pd-tw-btn");
            _prevBtn.AddToClassList("pd-tw-btn-cyan");
            TutorialAaaTheme.ApplySecondaryButton(_prevBtn, height: 42f, minWidth: 118f, cyanTint: true);
            _prevBtn.style.fontSize = 13f;
            _prevBtn.style.marginRight = 8;
            rightGroup.Add(_prevBtn);

            _nextBtn = new Button(FromUiButton(() => Notify(GameplayTutorialAction.NextButton)))
            {
                name = NextButtonName,
                text = GameplayTutorialCopy.NextButton
            };
            _nextBtn.AddToClassList("pd-tw-btn");
            _nextBtn.AddToClassList("pd-tw-btn-gold");
            TutorialAaaTheme.ApplyPrimaryButton(_nextBtn, height: 44f, minWidth: 164f);
            _nextBtn.style.fontSize = 13.5f;
            rightGroup.Add(_nextBtn);

            actions.Add(rightGroup);
            _card.Add(actions);

            _layer.Add(_card);
            BuildConfirm();
            // Cartão e confirmação são UI: clique/segurar/soltar em cima deles nunca chega ao mundo.
            PlanetDiscover.Presentation.Input.UIInputBlocker.RegisterPickArea(_card);
            PlanetDiscover.Presentation.Input.UIInputBlocker.RegisterPickArea(_confirm);
            _ui.Root.Add(_layer);
            _layer.BringToFront();
            _layer.RegisterCallback<GeometryChangedEvent>(_ => Relayout());
            _built = true;
        }

        private void BuildConfirm()
        {
            _confirm = new VisualElement { name = ConfirmName, pickingMode = PickingMode.Position };
            _confirm.AddToClassList("pd-tut-confirm");
            _confirm.style.position = Position.Absolute;
            TutorialAaaTheme.ApplyModalFrame(_confirm, new Color(0.96f, 0.44f, 0.36f, 1f), compact: true);

            var title = new Label(GameplayTutorialCopy.SkipConfirmTitle);
            title.AddToClassList("pd-tut-title");
            title.style.fontSize = 20;
            title.style.color = TutorialAaaTheme.GoldBright;
            title.pickingMode = PickingMode.Ignore;
            _confirm.Add(title);

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("pd-tut-divider");
            divider.style.backgroundColor = new Color(0.92f, 0.72f, 0.34f, 0.38f);
            _confirm.Add(divider);

            var body = new Label(GameplayTutorialCopy.SkipConfirmBody);
            body.AddToClassList("pd-tut-body");
            body.style.fontSize = 14;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;
            body.pickingMode = PickingMode.Ignore;
            _confirm.Add(body);

            var row = new VisualElement();
            row.AddToClassList("pd-tut-actions");
            row.style.flexShrink = 0;

            var no = new Button(FromUiButton(CancelSkip)) { name = "gameplay_tutorial_skip_no", text = GameplayTutorialCopy.SkipConfirmNo };
            no.AddToClassList("pd-tw-btn");
            no.AddToClassList("pd-tw-btn-cyan");
            TutorialAaaTheme.ApplySecondaryButton(no, height: 42f, minWidth: 140f, cyanTint: true);
            no.style.flexGrow = 1;
            no.style.fontSize = 13f;
            no.style.marginRight = 10;
            row.Add(no);

            var yes = new Button(FromUiButton(ConfirmSkip)) { name = "gameplay_tutorial_skip_yes", text = GameplayTutorialCopy.SkipConfirmYes };
            yes.AddToClassList("pd-tw-btn");
            TutorialAaaTheme.ApplyPrimaryButton(yes, height: 42f, minWidth: 140f);
            yes.style.flexGrow = 1;
            yes.style.fontSize = 13f;
            row.Add(yes);

            _confirm.Add(row);
            _layer.Add(_confirm);
        }

        private void RefreshVisuals()
        {
            BuildUi();
            if (_layer == null) return;

            bool show = IsVisible;
            _layer.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            GameCursorTheme.SetUiPointerRequired(GameplayTutorialCopy.CursorSourceId, show);
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, show, InvulnerabilityReason.Tutorial);
            if (!show) return;

            _layer.BringToFront();
            var copy = Flow.CurrentCopy;
            bool summary = Flow.IsSummary;
            bool summaryOnly = Flow.IsSummaryOnly;
            bool confirm = Flow.IsAwaitingSkipConfirm;
            int stepIdx = (int)Flow.CurrentStep;
            GameLanguage activeLang = LocalizationCatalog.ActiveLanguage;
            string currentLang = activeLang.ToString();
            bool stepChanged = !_hasPainted || _paintedStep != Flow.CurrentStep || _paintedSummaryOnly != summaryOnly;
            bool shouldPlayVoice = VoicePlaybackRules.ShouldPlayTutorialVoice(
                _hasPainted,
                (int)_paintedStep,
                stepIdx,
                _paintedSummaryOnly,
                summaryOnly,
                _paintedLanguage,
                currentLang,
                confirm);

            // Os passos já vêm no idioma ativo (GameplayTutorialCopy usa LocalizationCatalog.T): o tradutor global não os toca.
            // O cartão final (resumo) continua passando pelo catálogo PT→EN.
            object preLocalized = summary ? null : PreLocalizedText.Marker;
            _title.userData = preLocalized;
            _body.userData = preLocalized;
            _footer.userData = preLocalized;
            _title.text = copy.Title;
            _body.text = copy.Body;
            _footer.text = copy.Footer ?? "";
            _footer.style.display = (summary || string.IsNullOrEmpty(copy.Footer)) ? DisplayStyle.None : DisplayStyle.Flex;
            _body.style.display = DisplayStyle.Flex;
            _keysRow.style.display = summary ? DisplayStyle.None : DisplayStyle.Flex;
            if (_syraaStrip != null)
                _syraaStrip.UpdateForTutorial(AnuAiCompanionTutorialId.Gameplay, summary ? GameplayTutorialFlow.InteractiveStepCount : stepIdx, playVoice: shouldPlayVoice);
            if (_stepScroll != null)
            {
                _stepScroll.style.display = summary ? DisplayStyle.None : DisplayStyle.Flex;
                if (stepChanged && !summary) _stepScroll.scrollOffset = Vector2.zero;
            }
            if (_summaryHost != null)
                _summaryHost.style.display = summary ? DisplayStyle.Flex : DisplayStyle.None;
            _kicker.text = summary
                ? "ATALHOS"
                : $"TUTORIAL  ·  PASSO {stepIdx + 1} / {GameplayTutorialFlow.InteractiveStepCount}";

            if (_progressRow != null)
            {
                _progressRow.style.display = summary ? DisplayStyle.None : DisplayStyle.Flex;
                for (int i = 0; i < _progressSegments.Length; i++)
                {
                    var seg = _progressSegments[i];
                    if (seg == null) continue;
                    seg.RemoveFromClassList("pd-tut-progress-seg--done");
                    seg.RemoveFromClassList("pd-tut-progress-seg--active");
                    if (i < stepIdx)
                    {
                        seg.AddToClassList("pd-tut-progress-seg--done");
                        seg.style.width = 16;
                        seg.style.backgroundColor = TutorialAaaTheme.GoldWarm;
                        seg.style.borderTopWidth = seg.style.borderBottomWidth =
                            seg.style.borderLeftWidth = seg.style.borderRightWidth = 0f;
                    }
                    else if (i == stepIdx)
                    {
                        seg.AddToClassList("pd-tut-progress-seg--active");
                        seg.style.width = 28;
                        seg.style.backgroundColor = TutorialAaaTheme.CyanGlow;
                        seg.style.borderTopWidth = seg.style.borderBottomWidth =
                            seg.style.borderLeftWidth = seg.style.borderRightWidth = 0f;
                    }
                    else
                    {
                        seg.style.width = 12;
                        seg.style.backgroundColor = ObsidianSurface;
                        seg.style.borderTopWidth = seg.style.borderBottomWidth =
                            seg.style.borderLeftWidth = seg.style.borderRightWidth = 1f;
                        seg.style.borderTopColor = seg.style.borderBottomColor =
                            seg.style.borderLeftColor = seg.style.borderRightColor = AntiqueGoldTrim;
                    }
                }
            }

            RebuildSummaryRows(summary);
            RebuildKeycaps(copy);

            _skipBtn.style.display = Flow.IsSummaryOnly || summary ? DisplayStyle.None : DisplayStyle.Flex;
            if (_prevBtn != null)
                _prevBtn.style.display = Flow.CanGoBack ? DisplayStyle.Flex : DisplayStyle.None;
            if (_replayBtn != null)
                _replayBtn.style.display = Flow.IsSummaryOnly ? DisplayStyle.Flex : DisplayStyle.None;
            _nextBtn.text = summary ? GameplayTutorialCopy.SummaryClose : GameplayTutorialCopy.NextButton;

            _confirm.style.display = confirm ? DisplayStyle.Flex : DisplayStyle.None;
            _card.style.opacity = confirm ? 0.35f : 1f;
            _card.SetEnabled(!confirm);

            _hasPainted = true;
            _paintedStep = Flow.CurrentStep;
            _paintedConfirm = confirm;
            _paintedSummaryOnly = summaryOnly;
            _paintedLanguage = currentLang;
            _paintedLanguageValue = activeLang;

            RuntimeEnglishTextTranslator.ApplyToVisualTree(_layer, GameSettingsManager.CurrentLanguage);
            Relayout();
            if (stepChanged && !confirm)
                TutorialAaaTheme.PlayCardEntranceAnimation(_card);
            else if (confirm)
                TutorialAaaTheme.PlayCardEntranceAnimation(_confirm);
        }

        private void RebuildSummaryRows(bool summary)
        {
            _summaryList.Clear();
            // rodapé fica FORA da lista (que tem overflow oculto): antes ele era o último filho e era cortado
            _summaryFoot?.RemoveFromHierarchy();
            _summaryFoot = null;
            if (!summary) return;
            var rows = GameplayTutorialCopy.SummaryGrid;

            // Uma coluna por grupo (Movimento | Combate | Interface) para caber inteiro acima da barra de skills
            // em 1920×1080, sem rolagem e sem linhas umas sobre as outras.
            var columns = new VisualElement { pickingMode = PickingMode.Ignore };
            columns.AddToClassList("pd-tut-summary-pair");
            _summaryList.Add(columns);

            int i = 0;
            int colIndex = 0;
            while (i < rows.Length)
            {
                var group = rows[i].Group;
                var col = NewSummaryColumn();
                if (colIndex == 2) col.style.marginRight = 0;
                columns.Add(col);
                var header = new Label(GameplayTutorialCopy.GroupTitle(group).ToUpperInvariant())
                {
                    pickingMode = PickingMode.Ignore
                };
                header.AddToClassList("pd-tut-section");
                col.Add(header);
                while (i < rows.Length && rows[i].Group == group)
                {
                    col.Add(BuildSummaryEntry(rows[i], fullWidth: true));
                    i++;
                }
                colIndex++;
            }

            // Cada linha reserva a própria altura: sem shrink o flex não empilha uma linha sobre a outra.
            NoShrinkDeep(_summaryList);

            // Rodapé irmão da lista, logo abaixo dela: a lista encolhe (flexShrink 1) e o rodapé nunca é cortado.
            var foot = new Label(GameplayTutorialCopy.SummaryFooter) { name = "gameplay_tutorial_summary_footer", pickingMode = PickingMode.Ignore };
            foot.AddToClassList("pd-tut-footer");
            foot.style.marginTop = 6;
            foot.style.marginBottom = 8;
            foot.style.fontSize = 12.5f;
            foot.style.flexShrink = 0;
            foot.style.whiteSpace = WhiteSpace.Normal;
            if (_summaryHost != null && _summaryHost.parent == _card)
                _card.Insert(_card.IndexOf(_summaryHost) + 1, foot);
            else
                _summaryList.Add(foot);
            _summaryFoot = foot;
        }

        private static VisualElement NewSummaryColumn()
        {
            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.AddToClassList("pd-tut-summary-stack");
            return col;
        }

        private static void NoShrinkDeep(VisualElement root)
        {
            // Só nos eixos verticais (lista, colunas e coluna nome/nota): a fileira de teclas continua
            // podendo encolher e quebrar linha.
            foreach (var child in root.Children())
            {
                child.style.flexShrink = 0;
                if (child.ClassListContains("pd-tut-summary-stack") || child.ClassListContains("pd-tut-summary-left"))
                    NoShrinkDeep(child);
                else if (child.ClassListContains("pd-tut-summary-pair") || child.ClassListContains("pd-tut-summary-line"))
                    foreach (var g in child.Children())
                        if (g.ClassListContains("pd-tut-summary-stack") || g.ClassListContains("pd-tut-summary-left"))
                        {
                            g.style.flexShrink = 0;
                            NoShrinkDeep(g);
                        }
            }
        }

        private VisualElement BuildSummaryEntry(TutorialSummaryRow data, bool fullWidth = false)
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("pd-tut-summary-line");
            if (fullWidth)
            {
                line.style.width = Length.Percent(100);
                line.style.maxWidth = Length.Percent(100);
                // Dentro de uma coluna o flex-basis é altura: auto + sem grow, senão cada linha estica até o cartão.
                line.style.flexBasis = StyleKeyword.Auto;
                line.style.flexGrow = 0;
                line.style.paddingRight = 0;
                line.style.marginBottom = 6;
            }

            var left = new VisualElement { pickingMode = PickingMode.Ignore };
            left.AddToClassList("pd-tut-summary-left");
            var name = new Label(data.ActionName) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("pd-tut-summary-action");
            left.Add(name);
            if (!string.IsNullOrEmpty(data.Subtitle))
            {
                var note = new Label(data.Subtitle) { pickingMode = PickingMode.Ignore };
                note.AddToClassList("pd-tut-summary-note");
                left.Add(note);
            }
            line.Add(left);

            var keys = new VisualElement { pickingMode = PickingMode.Ignore };
            keys.AddToClassList("pd-tut-summary-keys");
            AddCaps(keys, data.KeyboardCaps, small: true, isGamepad: false, "pd-keycap", "pd-tut-keycap-modern", "pd-tut-keycap-sm");
            if (data.GamepadCaps != null && data.GamepadCaps.Length > 0)
                AddPadGlyphs(keys, data.GamepadCaps);
            line.Add(keys);
            return line;
        }

        private void AddPadGlyphs(VisualElement row, string[] caps)
        {
            if (caps == null || row == null) return;
            for (int i = 0; i < caps.Length; i++)
            {
                var cap = CreateKeycapElement(
                    caps[i],
                    isGamepad: true,
                    small: true,
                    "pd-keycap", "pd-keycap-pad", "pd-tut-keycap-modern", "pd-tut-keycap-sm");
                cap.AddToClassList("pd-tut-pad-glyph");
                if (i == 0) cap.style.marginLeft = 6;
                row.Add(cap);
            }
        }

        private static VisualElement NewKeyRow()
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            row.style.flexGrow = 0;
            row.style.height = StyleKeyword.Auto;
            row.style.minHeight = StyleKeyword.Auto;
            row.style.position = Position.Relative;
            row.style.marginTop = 0;
            row.style.marginBottom = 0;
            row.style.width = Length.Percent(100);
            return row;
        }

        private void RebuildKeycaps(GameplayTutorialStepCopy copy)
        {
            _keysRow.Clear();
            _keysRow.style.flexDirection = FlexDirection.Column;
            _keysRow.style.flexWrap = Wrap.NoWrap;
            _keysRow.style.alignItems = Align.FlexStart;
            _keysRow.style.justifyContent = Justify.FlexStart;
            _keysRow.style.flexShrink = 0;
            _keysRow.style.flexGrow = 0;
            _keysRow.style.height = StyleKeyword.Auto;
            _keysRow.style.minHeight = StyleKeyword.Auto;
            _keysRow.style.overflow = Overflow.Visible;
            _keysRow.style.position = Position.Relative;

            var kb = NewKeyRow();
            AddCaps(kb, copy.Keycaps, small: false, isGamepad: false, "pd-keycap", "pd-tut-keycap-modern");
            if (kb.childCount > 0)
                _keysRow.Add(kb);

            if (copy.GamepadCaps != null && copy.GamepadCaps.Length > 0)
            {
                var pad = NewKeyRow();
                pad.AddToClassList("pd-tut-pad-row");
                var padTag = new Label("CONTROLE")
                {
                    name = "gameplay_tutorial_pad_label",
                    pickingMode = PickingMode.Ignore
                };
                padTag.AddToClassList("pd-tut-pad-pill");
                pad.Add(padTag);
                AddCaps(pad, copy.GamepadCaps, small: false, isGamepad: true, "pd-keycap", "pd-keycap-pad", "pd-tut-keycap-modern");
                _keysRow.Add(pad);
            }

            if (!string.IsNullOrEmpty(copy.Caption))
            {
                var caption = new Label(copy.Caption)
                {
                    name = "gameplay_tutorial_key_caption",
                    pickingMode = PickingMode.Ignore
                };
                caption.userData = PreLocalizedText.Marker;
                caption.AddToClassList("pd-tut-key-caption");
                caption.style.position = Position.Relative;
                caption.style.flexShrink = 0;
                _keysRow.Add(caption);
            }
        }

        private void AddCaps(VisualElement row, string[] caps, bool small, bool isGamepad, params string[] classes)
        {
            if (caps == null || row == null) return;
            for (int i = 0; i < caps.Length; i++)
            {
                var cap = CreateKeycapElement(caps[i], isGamepad, small, classes);
                row.Add(cap);
            }
        }

        private enum VectorPadSymbol
        {
            None = 0,
            PsSquare,
            PsCross,
            PsCircle,
            PsTriangle,
            DpadDown
        }

        private static VectorPadSymbol ResolveVectorPadSymbol(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return VectorPadSymbol.None;
            switch (raw.Trim())
            {
                case "□": return VectorPadSymbol.PsSquare;
                case "✕": return VectorPadSymbol.PsCross;
                case "○": return VectorPadSymbol.PsCircle;
                case "△": return VectorPadSymbol.PsTriangle;
                case "↓": return VectorPadSymbol.DpadDown;
                default: return VectorPadSymbol.None;
            }
        }

        private Label CreateKeycapElement(string rawText, bool isGamepad, bool small, params string[] classes)
        {
            var symbol = isGamepad ? ResolveVectorPadSymbol(rawText) : VectorPadSymbol.None;
            var cap = new Label(symbol == VectorPadSymbol.None ? (rawText ?? "") : "")
            {
                pickingMode = PickingMode.Ignore
            };
            for (int c = 0; c < classes.Length; c++)
                cap.AddToClassList(classes[c]);

            if (symbol != VectorPadSymbol.None)
            {
                cap.name = "gameplay_tutorial_pad_icon_" + symbol.ToString().ToLowerInvariant();
                cap.AddToClassList("pd-keycap-vector");
                if (small)
                {
                    cap.style.width = 26;
                    cap.style.height = 26;
                    cap.style.paddingLeft = 0;
                    cap.style.paddingRight = 0;
                }
                else
                {
                    cap.style.width = 44;
                    cap.style.height = 40;
                    cap.style.paddingLeft = 0;
                    cap.style.paddingRight = 0;
                }
                cap.generateVisualContent += ctx => DrawVectorPadSymbol(ctx, symbol);
            }
            return cap;
        }

        /// <summary>
        /// Desenha os ícones de PlayStation (□ ✕ ○ △) e D-Pad (↓) em vetor limpo via Painter2D,
        /// evitando o glifo Unicode minúsculo/tofu da fonte padrão dentro da tecla.
        /// </summary>
        private static void DrawVectorPadSymbol(MeshGenerationContext ctx, VectorPadSymbol symbol)
        {
            var rect = ctx.visualElement.contentRect;
            if (rect.width < 8f || rect.height < 8f) return;

            var painter = ctx.painter2D;
            var center = new Vector2(rect.x + rect.width * 0.5f, rect.y + rect.height * 0.5f);
            float minDim = Mathf.Min(rect.width, rect.height);
            float discR = minDim * 0.34f;
            float stroke = Mathf.Clamp(minDim * 0.055f, 1.6f, 2.8f);

            Color accent;
            switch (symbol)
            {
                case VectorPadSymbol.PsSquare:   accent = new Color(0.93f, 0.49f, 0.77f, 1f); break; // Rosa PlayStation
                case VectorPadSymbol.PsCross:    accent = new Color(0.45f, 0.73f, 1.00f, 1f); break; // Azul PlayStation
                case VectorPadSymbol.PsCircle:   accent = new Color(1.00f, 0.46f, 0.46f, 1f); break; // Vermelho PlayStation
                case VectorPadSymbol.PsTriangle: accent = new Color(0.35f, 0.92f, 0.74f, 1f); break; // Verde PlayStation
                default:                         accent = new Color(0.94f, 0.83f, 0.53f, 1f); break; // Dourado D-Pad
            }

            // Disco circular de botão de controle (identifica visualmente botão PlayStation)
            if (symbol != VectorPadSymbol.DpadDown)
            {
                painter.fillColor = new Color(0.091f, 0.091f, 0.091f, 0.92f);
                painter.BeginPath();
                painter.Arc(center, discR, 0f, 360f);
                painter.ClosePath();
                painter.Fill();

                painter.strokeColor = new Color(accent.r, accent.g, accent.b, 0.45f);
                painter.lineWidth = Mathf.Max(1.1f, stroke * 0.55f);
                painter.BeginPath();
                painter.Arc(center, discR, 0f, 360f);
                painter.ClosePath();
                painter.Stroke();
            }

            painter.strokeColor = accent;
            painter.lineWidth = stroke;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;

            float r = discR * 0.50f;
            switch (symbol)
            {
                case VectorPadSymbol.PsSquare:
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(center.x - r, center.y - r));
                    painter.LineTo(new Vector2(center.x + r, center.y - r));
                    painter.LineTo(new Vector2(center.x + r, center.y + r));
                    painter.LineTo(new Vector2(center.x - r, center.y + r));
                    painter.ClosePath();
                    painter.Stroke();
                    break;

                case VectorPadSymbol.PsCross:
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(center.x - r, center.y - r));
                    painter.LineTo(new Vector2(center.x + r, center.y + r));
                    painter.MoveTo(new Vector2(center.x + r, center.y - r));
                    painter.LineTo(new Vector2(center.x - r, center.y + r));
                    painter.Stroke();
                    break;

                case VectorPadSymbol.PsCircle:
                    painter.BeginPath();
                    painter.Arc(center, r * 1.05f, 0f, 360f);
                    painter.ClosePath();
                    painter.Stroke();
                    break;

                case VectorPadSymbol.PsTriangle:
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(center.x, center.y - r * 1.1f));
                    painter.LineTo(new Vector2(center.x + r * 1.1f, center.y + r * 0.85f));
                    painter.LineTo(new Vector2(center.x - r * 1.1f, center.y + r * 0.85f));
                    painter.ClosePath();
                    painter.Stroke();
                    break;

                case VectorPadSymbol.DpadDown:
                    float stem = discR * 0.72f;
                    float head = discR * 0.48f;
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(center.x, center.y - stem));
                    painter.LineTo(new Vector2(center.x, center.y + stem));
                    painter.MoveTo(new Vector2(center.x - head, center.y + stem - head));
                    painter.LineTo(new Vector2(center.x, center.y + stem));
                    painter.LineTo(new Vector2(center.x + head, center.y + stem - head));
                    painter.Stroke();
                    break;
            }
        }

        private void HideVisuals()
        {
            _cachedCamBtn = null;
            _nextLiveRelayoutTime = 0f;
            _hasPainted = false;
            _paintedLanguage = string.Empty;
            _paintedLanguageValue = default;
            _syraaStrip?.StopVoiceAndReset();
            _spotlight?.ClearFocus();
            if (_layer != null)
                _layer.style.display = DisplayStyle.None;
            GameCursorTheme.SetUiPointerRequired(GameplayTutorialCopy.CursorSourceId, false);
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
        }

        private void OnKeyLabelsChanged()
        {
            if (IsVisible) RefreshVisuals();
        }

        private bool TryResolveLiveStepSpotlight(GameplayTutorialStep step, float w, float h, float rightInset, out Rect liveRect)
        {
            liveRect = default;
            if (_layer == null || _layer.panel == null)
                return false;

            if (step == GameplayTutorialStep.Camera)
            {
                if (HudRightRailStyle.YieldsToSidebar(rightInset))
                    return false;
                if (_cachedCamBtn == null || !_cachedCamBtn.isActiveAndEnabled)
                    _cachedCamBtn = FindFirstObjectByType<HudCameraModeToggleButton>();
                var camBtn = _cachedCamBtn;
                if (camBtn != null && camBtn.isActiveAndEnabled
                    && TutorialSpotlightCoach.TryProjectRectTransformToPanel(camBtn.transform as RectTransform, _layer, out Rect rawCam))
                {
                    // Inclui halo/retícula ao redor do disco e a pílula "CAM LIVRE/AUTO" logo abaixo
                    float xMin = Mathf.Clamp(rawCam.xMin - 6f, 0f, Mathf.Max(0f, w - 8f));
                    float yMin = Mathf.Clamp(rawCam.yMin - 6f, 0f, Mathf.Max(0f, h - 8f));
                    float xMax = Mathf.Clamp(rawCam.xMax + 8f, xMin + 8f, w);
                    float yMax = Mathf.Clamp(rawCam.yMax + 20f, yMin + 8f, h);
                    liveRect = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
                    return true;
                }
            }
            else if (step == GameplayTutorialStep.Attack)
            {
                var compactHud = CompactSceneVitalsAndClassBarHud.ActiveInstance;
                var medallionRt = compactHud != null ? compactHud.LeftMedallionHost : null;
                if (medallionRt != null && medallionRt.gameObject.activeInHierarchy
                    && TutorialSpotlightCoach.TryProjectRectTransformToPanel(medallionRt, _layer, out Rect rawAuto))
                {
                    // Inclui o medalhão da espada + pílula "AUTO ATAQUE" abaixo sem invadir a prateleira de skills
                    float skillsLeft = GameplayTutorialLayout.BottomSkillsRowRect(w, h).xMin;
                    float xMin = Mathf.Clamp(rawAuto.xMin - 3f, 0f, Mathf.Max(0f, w - 8f));
                    float yMin = Mathf.Clamp(rawAuto.yMin - 5f, 0f, Mathf.Max(0f, h - 8f));
                    float xMax = Mathf.Clamp(Mathf.Min(rawAuto.xMax + 3f, skillsLeft > xMin + 8f ? skillsLeft : w), xMin + 8f, w);
                    float yMax = Mathf.Clamp(rawAuto.yMax + 15f, yMin + 8f, h);
                    liveRect = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
                    return true;
                }
            }

            return false;
        }

        private void Relayout()
        {
            if (_layer == null || _card == null || !IsVisible) return;
            _nextLiveRelayoutTime = Time.unscaledTime + LiveSpotlightRelayoutInterval;
            float w = _layer.layout.width > 10f ? _layer.layout.width : GameplayTutorialLayout.ReferenceWidth;
            float h = _layer.layout.height > 10f ? _layer.layout.height : GameplayTutorialLayout.ReferenceHeight;
            float rightInset = HudSafeArea.RightInset;

            bool wantSpotlight = !Flow.IsSummary && !Flow.IsSummaryOnly && !Flow.IsAwaitingSkipConfirm;
            Rect spotTarget = default;
            Color spotAccent = CosmicTheme.Gold;
            bool hasSpot = wantSpotlight && TryResolveStepSpotlight(Flow.CurrentStep, w, h, rightInset, out spotTarget, out spotAccent);
            if (hasSpot && TryResolveLiveStepSpotlight(Flow.CurrentStep, w, h, rightInset, out Rect liveSpot))
            {
                spotTarget = liveSpot;
            }
            if (!hasSpot)
            {
                spotTarget = default;
                spotAccent = CosmicTheme.Gold;
            }

            var card = GameplayTutorialLayout.ComputeCardAvoidingSpotlight(w, h, rightInset, Flow.IsSummary, spotTarget, hasSpot);
            ApplyRect(_card, card);
            Rect cardTopDown = GameplayTutorialLayout.ToTopDownRect(card, h);

            if (_confirm != null && Flow.IsAwaitingSkipConfirm)
            {
                var conf = GameplayTutorialLayout.ComputeConfirm(w, h, rightInset);
                ApplyRect(_confirm, conf);
                _confirm.BringToFront();
            }

            if (_spotlight == null) return;
            if (hasSpot)
            {
                _spotlight.SetAvoidCardRect(cardTopDown);
                _spotlight.FocusRect(spotTarget, padding: 8f, accent: spotAccent);
            }
            else if (Flow.IsSummary || Flow.IsSummaryOnly || Flow.IsAwaitingSkipConfirm)
            {
                _spotlight.ClearAvoidCardRect();
                _spotlight.SetBackdropBlurOnly(true);
            }
            else
            {
                // Passos práticos no mundo 3D (Andar, Zoom/Inclinação, Correr, Interagir [F], Salvar) mantêm a cena limpa e sem desfoque
                _spotlight.ClearAvoidCardRect();
                _spotlight.ClearFocus();
            }
        }

        /// <summary>
        /// Retorna o rótulo descritivo do elemento focado pelo spotlight no passo informado (sem emojis/glifos-ícone).
        /// </summary>
        public static string ResolveStepSpotlightLabel(GameplayTutorialStep step)
        {
            switch (step)
            {
                case GameplayTutorialStep.Camera:    return "CAM LIVRE / AUTO";
                case GameplayTutorialStep.Attack:    return "AUTO ATAQUE";
                case GameplayTutorialStep.Skills:    return "BARRA DE HABILIDADES 1-8";
                case GameplayTutorialStep.Potion:    return "POÇÕES & ATALHOS (R · T · G · V · I)";
                case GameplayTutorialStep.Inventory: return "HERÓI & INVENTÁRIO [I]";
                case GameplayTutorialStep.MapMenus:  return "MINIMAPA [M] & CRÔNICAS";
                default:                             return "";
            }
        }

        /// <summary>
        /// Resolve o retângulo de foco (coordenadas top-down UI Toolkit), a cor de destaque e o rótulo para cada passo.
        /// </summary>
        public static bool TryResolveStepSpotlight(
            GameplayTutorialStep step,
            float w,
            float h,
            float rightInset,
            out Rect target,
            out Color accent,
            out string label)
        {
            label = "";
            bool ok = TryResolveStepSpotlight(step, w, h, rightInset, out target, out accent);
            if (ok)
                label = ResolveStepSpotlightLabel(step);
            return ok;
        }

        /// <summary>
        /// Resolve o retângulo de foco (coordenadas top-down UI Toolkit) e a cor de destaque para cada passo do tutorial.
        /// </summary>
        public static bool TryResolveStepSpotlight(
            GameplayTutorialStep step,
            float w,
            float h,
            float rightInset,
            out Rect target,
            out Color accent)
        {
            accent = CosmicTheme.Gold;
            switch (step)
            {
                case GameplayTutorialStep.Move:
                case GameplayTutorialStep.CameraView:
                case GameplayTutorialStep.Sprint:
                case GameplayTutorialStep.Interact:
                case GameplayTutorialStep.Save:
                case GameplayTutorialStep.Summary:
                    // Passos de ação livre / prompt 3D / modal central não exibem caixa falsa sobre o cenário
                    target = default;
                    return false;
                case GameplayTutorialStep.Camera:
                    if (HudRightRailStyle.YieldsToSidebar(rightInset))
                    {
                        target = default;
                        return false;
                    }
                    // Botão real CAM LIVRE / AUTO ao lado esquerdo do minimapa
                    target = GameplayTutorialLayout.CameraModeToggleRect(w, rightInset);
                    accent = CosmicTheme.Cyan;
                    return true;
                case GameplayTutorialStep.Attack:
                    // Medalhão real AUTO ATAQUE à esquerda da barra de habilidades
                    target = GameplayTutorialLayout.AutoAttackMedallionRect(w, h);
                    accent = CosmicTheme.Gold;
                    return true;
                case GameplayTutorialStep.Skills:
                    // Prateleira real dos 8 slots de habilidade (sem sobrepor o medalhão AUTO ATAQUE)
                    target = GameplayTutorialLayout.BottomSkillsRowRect(w, h);
                    accent = CosmicTheme.Gold;
                    return true;
                case GameplayTutorialStep.Potion:
                    // Prateleira unificada de 5 poções + Bolsa (R, T, G, V, F4, I) logo acima das skills
                    target = GameplayTutorialLayout.UnifiedPotionDockRect(w, h);
                    accent = CosmicTheme.Cyan;
                    return true;
                case GameplayTutorialStep.Inventory:
                    // Cartão de identidade do herói (largura real atual, não MaxCardWidth=640)
                    target = GameplayTutorialLayout.HeroIdentityCardRect();
                    accent = CosmicTheme.Cyan;
                    return true;
                case GameplayTutorialStep.MapMenus:
                    if (HudRightRailStyle.YieldsToSidebar(rightInset))
                    {
                        target = default;
                        return false;
                    }
                    // Minimapa + Crônicas de ANU (topo/lateral direita, limitado dentro da viewport)
                    target = GameplayTutorialLayout.MinimapAndQuestRailRect(w, h, rightInset);
                    accent = CosmicTheme.Gold;
                    return true;
                default:
                    target = default;
                    return false;
            }
        }

        private static void ApplyRect(VisualElement el, GameplayTutorialLayout.Rect rect)
        {
            el.style.left = rect.Left;
            el.style.bottom = rect.Bottom;
            el.style.top = StyleKeyword.Auto;
            el.style.right = StyleKeyword.Auto;
            el.style.width = rect.Width;
            el.style.height = rect.Height;
        }
    }
}
