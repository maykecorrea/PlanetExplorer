using System;
using PlanetDiscover.Backend;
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
        public const string NextButtonName = "gameplay_tutorial_next";
        public const string ConfirmName = "gameplay_tutorial_skip_confirm";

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
        private Label _kicker;
        private Label _title;
        private Label _body;
        private VisualElement _keysRow;
        private Label _footer;
        private VisualElement _summaryList;
        private VisualElement _summaryHost;
        private Label _summaryFoot;
        private Button _skipBtn;
        private Button _nextBtn;
        private bool _built;
        private Texture2D _cardArt;
        private Texture2D _goldBtnArt;
        private Texture2D _ghostBtnArt;
        private Texture2D _keycapArt;
        private GameplayTutorialStep _paintedStep;
        private bool _paintedConfirm;
        private bool _paintedSummaryOnly;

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
            if (!GameplayTutorialFlow.ShouldAutoStart(journey, isFirstGameplayMap, introDialogueOpen, alreadyWonEarlyCombat))
                return false;
            Flow.Start();
            RefreshVisuals();
            return true;
        }

        public void OpenSummaryOnly()
        {
            Flow.OpenSummaryOnly();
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
        }

        private void OnDisable()
        {
            HudSafeArea.Changed -= Relayout;
            TutorialKeyLabels.Changed -= OnKeyLabelsChanged;
            GameCursorTheme.SetUiPointerRequired(GameplayTutorialCopy.CursorSourceId, false);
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
            PlanetDiscover.Presentation.Input.UIInputBlocker.UnregisterPickArea(_card);
            PlanetDiscover.Presentation.Input.UIInputBlocker.UnregisterPickArea(_confirm);
            HudSafeArea.Changed -= Relayout;
            TutorialKeyLabels.Changed -= OnKeyLabelsChanged;
            GameCursorTheme.SetUiPointerRequired(GameplayTutorialCopy.CursorSourceId, false);
            if (_layer != null && _layer.parent != null)
                _layer.RemoveFromHierarchy();
        }

        private void Update()
        {
            if (!IsVisible) return;
            PollSkipAndConfirm();
            if (!Flow.IsAwaitingSkipConfirm && !Flow.IsSummaryOnly && !Flow.IsSummary)
                PollGameplayActions();
            else if (Flow.IsSummary && !Flow.IsAwaitingSkipConfirm)
                PollSummaryDismiss();
        }

        private void PollSkipAndConfirm()
        {
            var kb = Keyboard.current;
            bool esc = DesktopInputRouter.WasCloseModalPressed();
            if (Flow.IsAwaitingSkipConfirm)
            {
                if (esc)
                {
                    CancelSkip();
                }
                return;
            }
            if (esc)
                RequestSkip();
        }

        private void PollGameplayActions()
        {
            if (DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f)
                Notify(GameplayTutorialAction.Move);
            if (DesktopInputRouter.WasCameraRotateLeftPressed() || DesktopInputRouter.WasCameraRotateRightPressed()
                || PlanetDiscover.Presentation.Input.CameraOrbitInput.IsOrbiting)
                Notify(GameplayTutorialAction.CameraRotate);

            var mouse = Mouse.current;
            bool leftClick = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (DesktopInputRouter.WasPrimaryAttackPressed() && !leftClick)
                Notify(GameplayTutorialAction.Attack);

            var kb = Keyboard.current;
            if (kb != null &&
                (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame ||
                 kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame ||
                 kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame ||
                 kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame))
                Notify(GameplayTutorialAction.Skill);
            if (PlanetDiscover.Presentation.Input.CameraOrbitInput.WorldRightClickThisFrame())
                Notify(GameplayTutorialAction.Skill);

            if (DesktopInputRouter.WasUsePotionPressed())
                Notify(GameplayTutorialAction.Potion);
            if (DesktopInputRouter.WasQuickSavePressed())
                Notify(GameplayTutorialAction.QuickSave);
            if (kb != null && (kb.iKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame))
                Notify(GameplayTutorialAction.OpenInventoryOrCharacter);
            var gp = Gamepad.current;
            if (gp != null && gp.selectButton.wasPressedThisFrame)
                Notify(GameplayTutorialAction.OpenInventoryOrCharacter);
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

            // Coach AAA não bloqueante: foca e desfoca o entorno do objetivo no HUD/mundo + setinha animada,
            // mantendo o mundo 3D 100% clicável e jogável para prática imediata.
            _spotlight = new TutorialSpotlightCoach(blockOutside: false, dimAlpha: 0.42f);
            _layer.Add(_spotlight);

            _card = new VisualElement { name = CardName, pickingMode = PickingMode.Position };
            _card.AddToClassList("pd-tut-card");
            _card.style.position = Position.Absolute;
            LoadAndApplyFrameArt();

            _kicker = new Label("TUTORIAL") { name = "gameplay_tutorial_kicker" };
            _kicker.AddToClassList("pd-tut-kicker");
            _kicker.pickingMode = PickingMode.Ignore;
            _card.Add(_kicker);

            _title = new Label { name = "gameplay_tutorial_title" };
            _title.AddToClassList("pd-tut-title");
            _title.pickingMode = PickingMode.Ignore;
            _card.Add(_title);

            _body = new Label { name = "gameplay_tutorial_body" };
            _body.AddToClassList("pd-tut-body");
            _body.pickingMode = PickingMode.Ignore;
            _card.Add(_body);

            _keysRow = new VisualElement { name = "gameplay_tutorial_keys", pickingMode = PickingMode.Ignore };
            _keysRow.AddToClassList("pd-tut-keys");
            _card.Add(_keysRow);

            // Sem ScrollView: o resumo precisa caber inteiro em 1920×1080, sem barra.
            var summaryHost = new VisualElement
            {
                name = "gameplay_tutorial_summary_list",
                pickingMode = PickingMode.Ignore
            };
            summaryHost.AddToClassList("pd-tut-summary");
            summaryHost.style.flexGrow = 1;
            summaryHost.style.flexShrink = 1;
            summaryHost.style.minHeight = 0;
            summaryHost.style.flexDirection = FlexDirection.Column;
            summaryHost.style.overflow = Overflow.Hidden;
            _summaryHost = summaryHost;
            _summaryList = summaryHost;
            _card.Add(summaryHost);

            _footer = new Label { name = "gameplay_tutorial_footer" };
            _footer.AddToClassList("pd-tut-footer");
            _footer.pickingMode = PickingMode.Ignore;
            _card.Add(_footer);

            _card.style.flexDirection = FlexDirection.Column;

            var actions = new VisualElement { name = "gameplay_tutorial_actions" };
            actions.AddToClassList("pd-tut-actions");
            actions.style.flexShrink = 0;
            actions.style.flexGrow = 0;
            _skipBtn = PDDesignSystem.CreateButton(GameplayTutorialCopy.SkipButton, PDButtonStyle.Ghost, FromUiButton(RequestSkip), PdOrnateFrameStyle.ButtonHeight);
            _skipBtn.name = SkipButtonName;
            _skipBtn.style.flexGrow = 1;
            _skipBtn.style.marginRight = 8;
            _skipBtn.style.marginBottom = 0;
            actions.Add(_skipBtn);

            _nextBtn = PDDesignSystem.CreateButton(GameplayTutorialCopy.NextButton, PDButtonStyle.Gold, FromUiButton(() => Notify(GameplayTutorialAction.NextButton)), PdOrnateFrameStyle.ButtonHeight);
            _nextBtn.name = NextButtonName;
            _nextBtn.style.flexGrow = 1;
            _nextBtn.style.marginBottom = 0;
            actions.Add(_nextBtn);
            _card.Add(actions);
            if (_ghostBtnArt != null) PdOrnateFrameStyle.ApplyGhostButton(_skipBtn, _ghostBtnArt);
            if (_goldBtnArt != null) PdOrnateFrameStyle.ApplyGoldButton(_nextBtn, _goldBtnArt);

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

        private void LoadAndApplyFrameArt()
        {
            if (_ui == null) return;
            _cardArt = _ui.LoadPanelArt(PdOrnateFrameStyle.CardArt);
            _goldBtnArt = _ui.LoadPanelArt(PdOrnateFrameStyle.GoldButtonArt);
            _ghostBtnArt = _ui.LoadPanelArt(PdOrnateFrameStyle.GhostButtonArt);
            _keycapArt = _ui.LoadPanelArt(PdOrnateFrameStyle.KeycapArt);
            if (_cardArt != null && _card != null)
                PdOrnateFrameStyle.ApplyCard(_card, _cardArt);
        }

        private void BuildConfirm()
        {
            _confirm = new VisualElement { name = ConfirmName, pickingMode = PickingMode.Position };
            _confirm.AddToClassList("pd-tut-confirm");
            _confirm.style.position = Position.Absolute;

            var title = new Label(GameplayTutorialCopy.SkipConfirmTitle);
            title.AddToClassList("pd-tut-title");
            title.pickingMode = PickingMode.Ignore;
            _confirm.Add(title);

            var body = new Label(GameplayTutorialCopy.SkipConfirmBody);
            body.AddToClassList("pd-tut-body");
            body.pickingMode = PickingMode.Ignore;
            _confirm.Add(body);

            var row = new VisualElement();
            row.AddToClassList("pd-tut-actions");
            var no = PDDesignSystem.CreateButton(GameplayTutorialCopy.SkipConfirmNo, PDButtonStyle.Sapphire, FromUiButton(CancelSkip), PdOrnateFrameStyle.ButtonHeight);
            no.name = "gameplay_tutorial_skip_no";
            no.style.flexGrow = 1;
            no.style.marginRight = 8;
            no.style.marginBottom = 0;
            row.Add(no);

            var yes = PDDesignSystem.CreateButton(GameplayTutorialCopy.SkipConfirmYes, PDButtonStyle.Danger, FromUiButton(ConfirmSkip), PdOrnateFrameStyle.ButtonHeight);
            yes.name = "gameplay_tutorial_skip_yes";
            yes.style.flexGrow = 1;
            yes.style.marginBottom = 0;
            row.Add(yes);
            _confirm.Add(row);
            _layer.Add(_confirm);
            if (_cardArt != null) PdOrnateFrameStyle.ApplyCard(_confirm, _cardArt);
            if (_ghostBtnArt != null)
            {
                var noBtn = _confirm.Q<Button>("gameplay_tutorial_skip_no");
                if (noBtn != null) PdOrnateFrameStyle.ApplyGhostButton(noBtn, _ghostBtnArt);
            }
            if (_goldBtnArt != null)
                PdOrnateFrameStyle.ApplyGoldButton(yes, _goldBtnArt);
        }

        private void RefreshVisuals()
        {
            BuildUi();
            if (_layer == null) return;

            bool show = IsVisible;
            _layer.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            GameCursorTheme.SetUiPointerRequired(GameplayTutorialCopy.CursorSourceId, show);
            if (!show) return;

            _layer.BringToFront();
            var copy = Flow.CurrentCopy;
            bool summary = Flow.IsSummary;
            bool confirm = Flow.IsAwaitingSkipConfirm;

            _title.text = copy.Title;
            _body.text = copy.Body;
            _footer.text = copy.Footer ?? "";
            _footer.style.display = (summary || string.IsNullOrEmpty(copy.Footer)) ? DisplayStyle.None : DisplayStyle.Flex;
            _body.style.display = DisplayStyle.Flex;
            _keysRow.style.display = summary ? DisplayStyle.None : DisplayStyle.Flex;
            if (_summaryHost != null)
                _summaryHost.style.display = summary ? DisplayStyle.Flex : DisplayStyle.None;
            _kicker.text = summary
                ? "ATALHOS"
                : $"TUTORIAL  ·  PASSO {(int)Flow.CurrentStep + 1} / {GameplayTutorialFlow.StepCount - 1}  ·  PRATIQUE AGORA";
            RebuildSummaryRows(summary);

            RebuildKeycaps(copy);
            _skipBtn.style.display = Flow.IsSummaryOnly || summary ? DisplayStyle.None : DisplayStyle.Flex;
            _nextBtn.text = summary ? GameplayTutorialCopy.SummaryClose : GameplayTutorialCopy.NextButton;
            _confirm.style.display = confirm ? DisplayStyle.Flex : DisplayStyle.None;
            _card.style.opacity = confirm ? 0.35f : 1f;
            _card.SetEnabled(!confirm);

            _paintedStep = Flow.CurrentStep;
            _paintedConfirm = confirm;
            _paintedSummaryOnly = Flow.IsSummaryOnly;
            if (_card != null)
                _card.style.paddingBottom = summary ? 46 : PdOrnateFrameStyle.CardPadBottom; // resumo: sobra para o rodapé caber (cartão já no limite de altura em 1080p)
            if (_title != null) _title.style.marginBottom = summary ? 4 : 8;
            if (_body != null) _body.style.marginBottom = summary ? 6 : 12;
            if (_kicker != null) _kicker.style.marginBottom = summary ? 2 : 6;
            Relayout();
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
            while (i < rows.Length)
            {
                var group = rows[i].Group;
                var col = NewSummaryColumn();
                col.style.width = Length.Percent(33.333f);
                col.style.maxWidth = Length.Percent(33.333f);
                col.style.flexBasis = Length.Percent(33.333f);
                col.style.paddingRight = 14;
                columns.Add(col);
                var header = new Label(GameplayTutorialCopy.GroupTitle(group).ToUpperInvariant())
                {
                    pickingMode = PickingMode.Ignore
                };
                header.AddToClassList("pd-tut-section");
                header.style.marginTop = 0;
                col.Add(header);
                while (i < rows.Length && rows[i].Group == group)
                {
                    col.Add(BuildSummaryEntry(rows[i], fullWidth: true));
                    i++;
                }
            }

            // Cada linha reserva a própria altura: sem shrink o flex não empilha uma linha sobre a outra.
            NoShrinkDeep(_summaryList);

            // Rodapé irmão da lista, logo abaixo dela: a lista encolhe (flexShrink 1) e o rodapé nunca é cortado.
            var foot = new Label(GameplayTutorialCopy.SummaryFooter) { name = "gameplay_tutorial_summary_footer", pickingMode = PickingMode.Ignore };
            foot.AddToClassList("pd-tut-footer");
            foot.style.marginTop = 4;
            foot.style.marginBottom = 0;
            foot.style.fontSize = 13;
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
                line.style.marginBottom = 4;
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
            AddCaps(keys, data.KeyboardCaps, PdOrnateFrameStyle.SummaryKeycapSize, PdOrnateFrameStyle.SummaryKeycapFontSize, "pd-keycap");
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
                    PdOrnateFrameStyle.SummaryPadGlyphSize,
                    PdOrnateFrameStyle.SummaryPadGlyphFontSize,
                    "pd-keycap", "pd-keycap-pad");
                if (_keycapArt != null)
                {
                    cap.AddToClassList("pd-tut-pad-glyph");
                    cap.style.opacity = 0.88f;
                    if (i == 0) cap.style.marginLeft = 10;
                }
                row.Add(cap);
            }
        }

        private static VisualElement NewKeyRow()
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.NoWrap;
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
            // Coluna em fluxo normal: cada linha reserva a própria altura (sem shrink,
            // sem position absolute, sem margem negativa) para não empilhar teclas.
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
            AddCaps(kb, copy.Keycaps, "pd-keycap");
            if (kb.childCount > 0)
                _keysRow.Add(kb);

            if (copy.GamepadCaps != null && copy.GamepadCaps.Length > 0)
            {
                var pad = NewKeyRow();
                pad.style.marginTop = 8;
                var padTag = new Label("CONTROLE")
                {
                    name = "gameplay_tutorial_pad_label",
                    pickingMode = PickingMode.Ignore
                };
                padTag.style.fontSize = 11;
                padTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                padTag.style.color = new Color(0.70f, 0.75f, 0.84f, 0.85f);
                padTag.style.marginRight = 10;
                padTag.style.marginTop = 0;
                padTag.style.marginBottom = 0;
                padTag.style.paddingLeft = 0;
                padTag.style.paddingRight = 0;
                padTag.style.flexShrink = 0;
                pad.Add(padTag);
                AddCaps(pad, copy.GamepadCaps, 0, 0, isGamepad: true, "pd-keycap", "pd-keycap-pad");
                _keysRow.Add(pad);
            }

            if (!string.IsNullOrEmpty(copy.Caption))
            {
                var caption = new Label(copy.Caption)
                {
                    name = "gameplay_tutorial_key_caption",
                    pickingMode = PickingMode.Ignore
                };
                caption.AddToClassList("pd-tut-key-caption");
                caption.style.position = Position.Relative;
                caption.style.flexShrink = 0;
                caption.style.marginTop = 8;
                caption.style.marginBottom = 0;
                _keysRow.Add(caption);
            }
        }

        private void AddCaps(VisualElement row, string[] caps, params string[] classes)
            => AddCaps(row, caps, 0, 0, isGamepad: false, classes);

        private void AddCaps(VisualElement row, string[] caps, int size, int font, params string[] classes)
            => AddCaps(row, caps, size, font, isGamepad: false, classes);

        private void AddCaps(VisualElement row, string[] caps, int size, int font, bool isGamepad, params string[] classes)
        {
            if (caps == null || row == null) return;
            for (int i = 0; i < caps.Length; i++)
            {
                var cap = CreateKeycapElement(caps[i], isGamepad, size, font, classes);
                if (size > 0 && size <= PdOrnateFrameStyle.SummaryKeycapSize)
                {
                    cap.style.marginRight = 4;
                    cap.style.marginBottom = 0;
                }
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

        private Label CreateKeycapElement(string rawText, bool isGamepad, int size, int font, params string[] classes)
        {
            var symbol = isGamepad ? ResolveVectorPadSymbol(rawText) : VectorPadSymbol.None;
            var cap = new Label(symbol == VectorPadSymbol.None ? (rawText ?? "") : "")
            {
                pickingMode = PickingMode.Ignore
            };
            for (int c = 0; c < classes.Length; c++)
                cap.AddToClassList(classes[c]);
            if (_keycapArt != null)
                PdOrnateFrameStyle.ApplyKeycap(cap, _keycapArt, size, font);

            if (symbol != VectorPadSymbol.None)
            {
                cap.name = "gameplay_tutorial_pad_icon_" + symbol.ToString().ToLowerInvariant();
                cap.AddToClassList("pd-keycap-vector");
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
                painter.fillColor = new Color(0.08f, 0.09f, 0.14f, 0.92f);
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
            _spotlight?.ClearFocus();
            if (_layer != null)
                _layer.style.display = DisplayStyle.None;
            GameCursorTheme.SetUiPointerRequired(GameplayTutorialCopy.CursorSourceId, false);
        }

        private void OnKeyLabelsChanged()
        {
            if (IsVisible) RefreshVisuals();
        }

        private void Relayout()
        {
            if (_layer == null || _card == null || !IsVisible) return;
            float w = _layer.layout.width > 10f ? _layer.layout.width : GameplayTutorialLayout.ReferenceWidth;
            float h = _layer.layout.height > 10f ? _layer.layout.height : GameplayTutorialLayout.ReferenceHeight;
            var card = GameplayTutorialLayout.ComputeCard(w, h, HudSafeArea.RightInset, Flow.IsSummary);
            ApplyRect(_card, card);
            if (_confirm != null && Flow.IsAwaitingSkipConfirm)
            {
                var conf = GameplayTutorialLayout.ComputeConfirm(w, h, HudSafeArea.RightInset);
                ApplyRect(_confirm, conf);
                _confirm.BringToFront();
            }
            UpdateGameplaySpotlight(w, h);
        }

        private void UpdateGameplaySpotlight(float w, float h)
        {
            if (_spotlight == null) return;
            if (!IsVisible || Flow.IsSummary || Flow.IsSummaryOnly || Flow.IsAwaitingSkipConfirm)
            {
                _spotlight.ClearFocus();
                return;
            }

            float rightInset = HudSafeArea.RightInset;
            Rect target;
            Color accent = CosmicTheme.Gold;

            switch (Flow.CurrentStep)
            {
                case GameplayTutorialStep.Move:
                    // Foco central no herói/chão para incentivar andar (WASD ou clique no terreno)
                    target = new Rect(w * 0.5f - 130f, h * 0.54f - 80f, 260f, 160f);
                    accent = CosmicTheme.Cyan;
                    break;
                case GameplayTutorialStep.Camera:
                    // Área superior central do cenário para rotação/zoom da câmera
                    target = new Rect(w * 0.5f - 160f, h * 0.22f, 320f, 140f);
                    accent = CosmicTheme.Cyan;
                    break;
                case GameplayTutorialStep.Attack:
                    // Zona central de combate à frente do herói
                    target = new Rect(w * 0.5f - 140f, h * 0.48f - 95f, 280f, 190f);
                    accent = CosmicTheme.Gold;
                    break;
                case GameplayTutorialStep.Skills:
                    // Dock inferior central das Habilidades (1–4)
                    target = new Rect(
                        (w - GameplayTutorialLayout.SkillDockWidth) * 0.5f,
                        h - GameplayTutorialLayout.SkillDockBottom - GameplayTutorialLayout.SkillDockHeight,
                        GameplayTutorialLayout.SkillDockWidth,
                        GameplayTutorialLayout.SkillDockHeight);
                    accent = CosmicTheme.Gold;
                    break;
                case GameplayTutorialStep.Potion:
                    // Dock lateral direito de Poções / Uso Rápido (R, T, G, V, H)
                    var dock = HudRightRailStyle.DockRect(w, h, rightInset);
                    target = new Rect(dock.Left, dock.Top, dock.Width, dock.Height);
                    accent = CosmicTheme.Cyan;
                    break;
                case GameplayTutorialStep.Interact:
                    // Zona de interação [F] acima do dock central
                    target = new Rect(
                        (w - 360f) * 0.5f,
                        h - GameplayTutorialLayout.SkillDockBottom - GameplayTutorialLayout.SkillDockHeight - 92f,
                        360f,
                        78f);
                    accent = CosmicTheme.Gold;
                    break;
                case GameplayTutorialStep.Inventory:
                    // Cartão de identidade do herói (topo esquerdo — atalho de ficha/inventário)
                    target = new Rect(
                        GameplayTutorialLayout.IdentityLeft,
                        GameplayTutorialLayout.IdentityTop,
                        GameplayTutorialLayout.IdentityWidth,
                        GameplayTutorialLayout.IdentityHeight);
                    accent = CosmicTheme.Cyan;
                    break;
                case GameplayTutorialStep.Save:
                    // Topo direito (Minimapa / atalho F5 de salvamento)
                    var mini = HudRightRailStyle.MinimapRect(w, rightInset);
                    target = new Rect(mini.Left, mini.Top, mini.Width, mini.Height);
                    accent = CosmicTheme.Gold;
                    break;
                default:
                    _spotlight.ClearFocus();
                    return;
            }

            _spotlight.FocusRect(target, padding: 8f, accent: accent);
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
