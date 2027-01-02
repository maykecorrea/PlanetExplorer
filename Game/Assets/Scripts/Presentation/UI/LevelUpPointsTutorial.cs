using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Guia interativo AAA "pontos de atributo e de skill" (abre ao chegar no nível 2): usa o <see cref="TutorialSpotlightCoach"/>
    /// do jogo para recortar e apontar os elementos REAIS da Ficha do herói (aba NÍVEL e aba MAGIAS), com cartão cósmico acoplado,
    /// fala com efeito de digitação, avanço por [ENTER]/botão, pulo por [ESC]/botão e sem bloquear o mundo nem os cliques do jogador.
    /// Quem decide QUANDO abrir é o <see cref="LevelUpPointsTutorialDriver"/> (adia durante combate); aqui só vive a apresentação.
    /// </summary>
    public sealed class LevelUpPointsTutorial
    {
        public const string LayerName = "LevelUpPointsTutorialLayer";
        public const string CardName = "LevelUpPointsTutorialCard";
        private const string InvulnerableOwnerId = "level-up-points-tutorial";
        private const float CharsPerSecond = 95f;
        private const float KeyGraceSeconds = 0.30f;
        private const float SheetGraceSeconds = 0.9f;
        private const float ResolveIntervalSeconds = 0.12f;
        private const float CardWidth = 496f;

        /// <summary>Verdadeiro enquanto o guia aberto deve ficar com o [ESC] (o roteador de atalhos não abre Configurações).</summary>
        public static bool CancelGuard;
        /// <summary>Verdadeiro enquanto o tutorial obrigatório da 1ª subida de nível estiver ativo.</summary>
        public static bool IsMandatoryActive { get; private set; }
        /// <summary>Verdadeiro enquanto o tutorial obrigatório estiver apontando para o modal de Auto Evolução (bloqueia fechamento manual).</summary>
        public static bool IsMandatoryAutoEvolutionModalStep { get; private set; }
        /// <summary>Frame em que o guia consumiu um Cancelar.</summary>
        public static int CancelConsumedFrame = -1;
        public static bool ConsumesCancelNow => CancelGuard || IsMandatoryActive || CancelConsumedFrame == Time.frameCount;

        private readonly UIThemeAndPanelManager _ui;
        private readonly SplitCharacterModalPanel _modal;
        private readonly Action _onClosed;

        private VisualElement _layer;
        private TutorialSpotlightCoach _coach;
        private VisualElement _card;
        private Label _kicker;
        private Label _badge;
        private VisualElement _dots;
        private Label _title;
        private AnuAiGuidePresenterStrip _syraaStrip;
        private Label _body;
        private Label _tip;
        private Label _keysHint;
        private Button _skipBtn;
        private Button _prevBtn;
        private Button _nextBtn;

        private int _step = -1;
        private int _level = 2;
        private bool _isMandatoryFirstRun;
        private string _fullBody = "";
        private float _typed;
        private float _openTime;
        private float _sheetGraceUntil;
        private float _nextSheetRestoreAttempt;
        private float _nextResolve;
        private VisualElement _targetEl;
        private bool _hasRect;
        private bool _cardCentered;
        private Rect _lastRect;
        private IVisualElementScheduledItem _scheduledSync;

        public bool IsOpen { get; private set; }
        public bool IsMandatoryFirstRun => _isMandatoryFirstRun;
        public int CurrentStep => _step;
        public TutorialSpotlightCoach Coach => _coach;

        public LevelUpPointsTutorial(UIThemeAndPanelManager ui, SplitCharacterModalPanel modal, Action onClosed = null)
        {
            _ui = ui;
            _modal = modal;
            _onClosed = onClosed;
        }

        public void Open(int level, bool isMandatory = false)
        {
            if (_ui == null || _ui.Root == null || _modal == null) return;
            _level = Mathf.Max(LevelUpPointsTutorialRules.MinLevel, level);
            if (IsOpen)
            {
                if (!_isMandatoryFirstRun && isMandatory)
                {
                    _isMandatoryFirstRun = true;
                    IsMandatoryActive = true;
                    if (_coach != null) _coach.BlockOutside = true;
                }
                ShowStep(0);
                return;
            }
            _isMandatoryFirstRun = isMandatory;
            IsMandatoryActive = _isMandatoryFirstRun;
            IsMandatoryAutoEvolutionModalStep = false;
            _nextSheetRestoreAttempt = 0f;
            BuildUi();
            if (_layer.parent != _ui.Root) _ui.Root.Add(_layer);
            UIInputBlocker.RegisterPickArea(_card);
            if (_coach != null) _coach.BlockOutside = _isMandatoryFirstRun;
            IsOpen = true;
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.Tutorial);
            _openTime = Time.realtimeSinceStartup;
            _layer.style.display = DisplayStyle.Flex;
            ShowStep(0);
        }

        /// <summary>Fecha o guia. A ficha fica aberta (o jogador já está na tela certa para gastar os pontos).</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _isMandatoryFirstRun = false;
            IsMandatoryActive = false;
            IsMandatoryAutoEvolutionModalStep = false;
            _nextSheetRestoreAttempt = 0f;
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            _scheduledSync?.Pause();
            _scheduledSync = null;
            _hasRect = false;
            _cardCentered = false;
            _targetEl = null;
            CancelGuard = false;
            _syraaStrip?.StopVoiceAndReset();
            _coach?.ClearFocus();
            if (_modal != null && _modal.IsAutoLevelUpModalOpen)
                _modal.CloseAutoLevelUpDestinyModal();
            if (_layer != null) _layer.style.display = DisplayStyle.None;
            _onClosed?.Invoke();
        }

        private void FinishAndClose()
        {
            if (!IsOpen) return;
            // Marca como visto SOMENTE ao concluir o passo final (sair/fechar no meio nunca pula o guia obrigatório).
            LevelUpPointsTutorialRules.MarkSeen();
            Close();
        }

        private void OnSkipClicked()
        {
            if (!IsOpen || _isMandatoryFirstRun) return;
            Close();
        }

        public void Next()
        {
            if (!IsOpen) return;
            if (_step >= LevelUpPointsTutorialContent.StepCount - 1) { FinishAndClose(); return; }
            ShowStep(_step + 1);
        }

        public void Previous()
        {
            if (!IsOpen || _step <= 0) return;
            ShowStep(_step - 1);
        }

        /// <summary>Todo frame enquanto aberto. <paramref name="allowKeys"/>: false quando um campo de texto está focado.</summary>
        public void Tick(float unscaledDt, bool allowKeys)
        {
            if (!IsOpen) { CancelGuard = false; return; }
            CancelGuard = allowKeys || _isMandatoryFirstRun;

            var st = LevelUpPointsTutorialContent.Get(_step, _level);
            if (st.Tab != LevelUpTutorialTab.None)
            {
                if (_modal == null || !_modal.IsOpen)
                {
                    if (_isMandatoryFirstRun)
                    {
                        if (_modal != null && Time.realtimeSinceStartup >= _nextSheetRestoreAttempt)
                        {
                            EnsureSheetFor(st);
                            if (!_modal.IsOpen)
                                _nextSheetRestoreAttempt = Time.realtimeSinceStartup + 0.25f;
                        }
                    }
                    else if (Time.realtimeSinceStartup > _sheetGraceUntil)
                    {
                        Close();
                        return;
                    }
                }
                else
                {
                    if (_isMandatoryFirstRun)
                    {
                        var want = st.Tab == LevelUpTutorialTab.Attributes ? CharacterModalTab.Attributes : CharacterModalTab.SkillTree;
                        if (_modal.ActiveTab != want)
                            _modal.SelectTab(want);
                    }
                    bool needsAutoModal = IsAutoEvolutionModalStep(st);
                    if (_isMandatoryFirstRun && needsAutoModal && !_modal.IsAutoLevelUpModalOpen)
                    {
                        _modal.OpenAutoLevelUpDestinyModal();
                        IsMandatoryAutoEvolutionModalStep = _modal.IsAutoLevelUpModalOpen;
                    }
                    else if (st.Tab == LevelUpTutorialTab.AutoEvolution
                        && !needsAutoModal
                        && _modal.IsAutoLevelUpModalOpen
                        && _step + 1 < LevelUpPointsTutorialContent.StepCount
                        && IsAutoEvolutionModalStep(LevelUpPointsTutorialContent.Get(_step + 1, _level)))
                    {
                        ShowStep(_step + 1);
                        return;
                    }
                }
            }

            AdvanceTypewriter(unscaledDt);
            SyncSpotlight(st);

            if (!allowKeys) return;
            if (Time.realtimeSinceStartup - _openTime < KeyGraceSeconds) return;

            var kb = Keyboard.current;
            bool escape = (kb != null && kb.escapeKey.wasPressedThisFrame) || DesktopInputRouter.WasCloseModalPressed();
            if (escape)
            {
                CancelConsumedFrame = Time.frameCount;
                if (!_isMandatoryFirstRun)
                    Close();
                return;
            }

            bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
            if (enter) AdvanceOrFinishTyping();
        }

        private void AdvanceOrFinishTyping()
        {
            if (_typed < _fullBody.Length)
            {
                _typed = _fullBody.Length;
                ApplyBody();
                return;
            }
            Next();
        }

        // ---------------------------------------------------------------- passos

        private void ShowStep(int index)
        {
            _step = Mathf.Clamp(index, 0, LevelUpPointsTutorialContent.StepCount - 1);
            var s = LevelUpPointsTutorialContent.Get(_step, _level);
            bool last = _step >= LevelUpPointsTutorialContent.StepCount - 1;

            EnsureSheetFor(s);

            SetText(_kicker, LocalizationCatalog.T("GUIA DE PONTOS", "POINTS GUIDE"));
            SetText(_badge, (_step + 1) + "/" + LevelUpPointsTutorialContent.StepCount);
            SetText(_title, s.Title);
            SetText(_tip, s.Tip);
            _syraaStrip?.UpdateForTutorial(PlanetDiscover.Core.Story.AnuAiCompanionTutorialId.LevelUpPoints, _step, playVoice: true);
            _kicker.style.color = s.Accent;
            TutorialAaaTheme.ApplyModalFrame(_card, s.Accent, compact: true);
            _fullBody = s.Body ?? "";
            _typed = 0f;
            ApplyBody();

            SetText(_skipBtn, LocalizationCatalog.T("Pular", "Skip"));
            if (_skipBtn != null) _skipBtn.style.display = _isMandatoryFirstRun ? DisplayStyle.None : DisplayStyle.Flex;
            SetText(_prevBtn, LocalizationCatalog.T("Voltar", "Back"));
            _prevBtn.style.display = _step > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            SetText(_nextBtn, last
                ? LocalizationCatalog.T("CONCLUIR", "FINISH")
                : LocalizationCatalog.T("PRÓXIMO", "NEXT"));
            SetText(_keysHint, _isMandatoryFirstRun
                ? "[ENTER] " + LocalizationCatalog.T(last ? "Concluir guia" : "Próximo", last ? "Finish guide" : "Next")
                    + "   ·   " + LocalizationCatalog.T("Guia obrigatório", "Mandatory guide")
                : "[ENTER] " + LocalizationCatalog.T("Próximo", "Next") + "   ·   "
                    + LevelUpPointsTutorialContent.Key(GameInputAction.Cancel, "ESC") + " " + LocalizationCatalog.T("Pular guia", "Skip guide"));

            RebuildDots();
            _coach.Accent = s.Accent;
            _hasRect = false;
            _targetEl = null;
            _nextResolve = 0f;

            // Sem alvo (parabéns, tipos de ponto, fim): cartão centralizado com backdrop blur completo.
            // Com alvo: limpa o blur/posição percentual anterior antes de acoplar no quadrante oposto.
            _scheduledSync?.Pause();
            _scheduledSync = null;
            if (s.TargetKind == LevelUpTutorialTargetKind.None)
            {
                _coach.SetBackdropBlurOnly(true);
                CenterCard();
            }
            else
            {
                _coach.ClearFocus();
                _cardCentered = false;
                _card.style.width = CardWidth;
                _card.style.maxWidth = Length.Percent(92);
                _card.style.maxHeight = Length.Percent(90);
                _card.style.translate = new Translate(0, 0);
                _card.style.left = StyleKeyword.Auto;
                _card.style.top = StyleKeyword.Auto;
                SyncSpotlight(s);
                int expectedStep = _step;
                var expectedData = s;
                _scheduledSync = _layer.schedule.Execute(() =>
                {
                    if (IsOpen && _step == expectedStep)
                        SyncSpotlight(expectedData);
                }).StartingIn(16);
            }
            _layer.BringToFront();
            TutorialAaaTheme.PlayCardEntranceAnimation(_card);
        }

        private void CenterCard()
        {
            if (_card == null) return;
            _card.style.width = CardWidth;
            _card.style.maxWidth = Length.Percent(92);
            _card.style.maxHeight = Length.Percent(90);
            _card.style.left = Length.Percent(50);
            _card.style.top = Length.Percent(50);
            _card.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            _cardCentered = true;
        }

        private static bool IsAutoEvolutionModalStep(LevelUpTutorialStep s)
        {
            if (s.Tab != LevelUpTutorialTab.AutoEvolution || s.ElementNames == null) return false;
            for (int i = 0; i < s.ElementNames.Length; i++)
            {
                string name = s.ElementNames[i];
                if (name == LevelUpPointsTutorialContent.ElAutoCardsRow
                    || name == LevelUpPointsTutorialContent.ElAutoModal
                    || name == LevelUpPointsTutorialContent.ElAutoDisableBtn
                    || name == LevelUpPointsTutorialContent.ElAutoFooter
                    || name == LevelUpPointsTutorialContent.ElAutoCloseBtn)
                    return true;
            }
            return false;
        }

        /// <summary>Abre/troca a aba da ficha e sincroniza o modal de Auto Evolução exigido pelo passo.</summary>
        private void EnsureSheetFor(LevelUpTutorialStep s)
        {
            var tab = s.Tab;
            if (tab == LevelUpTutorialTab.None || _modal == null)
            {
                IsMandatoryAutoEvolutionModalStep = false;
                if (_modal != null && _modal.IsAutoLevelUpModalOpen)
                    _modal.CloseAutoLevelUpDestinyModal();
                return;
            }

            var want = tab == LevelUpTutorialTab.Attributes ? CharacterModalTab.Attributes : CharacterModalTab.SkillTree;
            _sheetGraceUntil = Time.realtimeSinceStartup + SheetGraceSeconds;
            if (!_modal.IsOpen)
            {
                var host = GameplayShortcutRouter.LastPolledHost;
                if (host != null && host.ToggleCharacterTab != null) host.ToggleCharacterTab(want);
                if (!_modal.IsOpen) _modal.Open(want);
                if (_modal.IsOpen && _modal.ActiveTab != want) _modal.SelectTab(want);
            }
            else if (_modal.ActiveTab != want)
            {
                _modal.SelectTab(want);
            }

            if (tab == LevelUpTutorialTab.AutoEvolution && IsAutoEvolutionModalStep(s))
            {
                if (_modal.IsOpen && !_modal.IsAutoLevelUpModalOpen)
                    _modal.OpenAutoLevelUpDestinyModal();
                IsMandatoryAutoEvolutionModalStep = _isMandatoryFirstRun && _modal.IsAutoLevelUpModalOpen;
            }
            else
            {
                IsMandatoryAutoEvolutionModalStep = false;
                if (_modal.IsAutoLevelUpModalOpen)
                    _modal.CloseAutoLevelUpDestinyModal();
            }
        }

        private void AdvanceTypewriter(float dt)
        {
            if (_typed >= _fullBody.Length) return;
            _typed = Mathf.Min(_fullBody.Length, _typed + CharsPerSecond * Mathf.Max(0f, dt));
            ApplyBody();
        }

        /// <summary>Efeito de fala: o trecho ainda não "dito" fica transparente, então o cartão não muda de altura enquanto digita.</summary>
        private void ApplyBody()
        {
            if (_body == null) return;
            _body.userData = PreLocalizedText.Marker;
            int n = Mathf.Clamp(Mathf.FloorToInt(_typed), 0, _fullBody.Length);
            _body.text = n >= _fullBody.Length
                ? _fullBody
                : _fullBody.Substring(0, n) + "<color=#00000000>" + _fullBody.Substring(n) + "</color>";
        }

        private static void SetText(TextElement e, string text)
        {
            if (e == null) return;
            e.userData = PreLocalizedText.Marker;
            e.text = text ?? "";
        }

        private void RebuildDots()
        {
            _dots.Clear();
            for (int i = 0; i < LevelUpPointsTutorialContent.StepCount; i++)
            {
                bool active = i == _step;
                bool done = i < _step;
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.style.width = active ? 12 : 4;
                dot.style.height = 5;
                dot.style.marginRight = 2;
                dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius =
                    dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 3;
                dot.style.backgroundColor = active
                    ? CosmicTheme.Gold
                    : (done ? new Color(0.24f, 0.88f, 0.66f, 0.85f) : new Color(0.62f, 0.52f, 0.30f, 0.38f));
                _dots.Add(dot);
            }
        }

        // ---------------------------------------------------------------- foco

        private void SyncSpotlight(LevelUpTutorialStep s)
        {
            if (_coach == null || s.TargetKind == LevelUpTutorialTargetKind.None) return;

            // A ficha reconstrói o conteúdo ao trocar de aba/gastar ponto: o alvo em cache pode ter ficado órfão ou invisível, então re-resolve.
            bool stale = !IsVisibleElement(_targetEl);
            if (stale || Time.realtimeSinceStartup >= _nextResolve)
            {
                _nextResolve = Time.realtimeSinceStartup + ResolveIntervalSeconds;
                var found = ResolveTarget(s);
                if (found != null) _targetEl = found;
                else if (stale) _targetEl = null;
            }

            if (!TryGetRect(_targetEl, out Rect r))
            {
                if (_hasRect || _coach.HasActiveSpotlight || _coach.IsBackdropBlurOnly || !_cardCentered)
                {
                    _hasRect = false;
                    _lastRect = default;
                    _coach.ClearFocus();
                    CenterCard();
                }
                return;
            }
            if (!_cardCentered
                && _hasRect
                && Mathf.Abs(r.x - _lastRect.x) < 0.5f && Mathf.Abs(r.y - _lastRect.y) < 0.5f
                && Mathf.Abs(r.width - _lastRect.width) < 0.5f && Mathf.Abs(r.height - _lastRect.height) < 0.5f)
                return;
            _hasRect = true;
            _lastRect = r;
            if (_card != null)
            {
                _card.style.width = CardWidth;
                _card.style.maxWidth = Length.Percent(92);
                _card.style.maxHeight = Length.Percent(90);
                if (_cardCentered)
                {
                    _card.style.translate = new Translate(0, 0);
                    _card.style.left = StyleKeyword.Auto;
                    _card.style.top = StyleKeyword.Auto;
                    _cardCentered = false;
                }
            }
            float pad = r.width > 300f || r.height > 120f ? 6f : 8f;
            _coach.FocusRect(r, pad, s.Accent);
        }

        private VisualElement ResolveTarget(LevelUpTutorialStep s)
        {
            var root = _ui != null ? _ui.Root : null;
            if (root == null) return null;

            if (s.TargetKind == LevelUpTutorialTargetKind.TabButton)
                return FindTabButton(root, s.Tab);

            if (s.ElementNames == null) return null;
            for (int i = 0; i < s.ElementNames.Length; i++)
            {
                var el = root.Q<VisualElement>(s.ElementNames[i]);
                if (IsVisibleElement(el)) return el;
            }
            return null;
        }

        /// <summary>Ordem real das 10 abas na ficha: Inventário (0), Equip. (1), Clã (2), MAGIAS/SkillTree (3), NÍVEL/Attributes (4), Profissões (5), Grupo (6), Missões (7), Passivas (8), Pets (9).</summary>
        public static int TabButtonIndex(LevelUpTutorialTab tab)
        {
            switch (tab)
            {
                case LevelUpTutorialTab.SkillTree: return 3;
                case LevelUpTutorialTab.Attributes: return 4;
                default: return -1;
            }
        }

        private static VisualElement FindTabButton(VisualElement root, LevelUpTutorialTab tab)
        {
            string tabName = tab == LevelUpTutorialTab.SkillTree
                ? "char_tab_skilltree"
                : (tab == LevelUpTutorialTab.Attributes ? "char_tab_attributes" : null);
            if (!string.IsNullOrEmpty(tabName))
            {
                var named = root.Q<VisualElement>(tabName);
                if (IsVisibleElement(named)) return named;
            }
            int idx = TabButtonIndex(tab);
            if (idx < 0) return null;
            var bar = root.Q<VisualElement>(LevelUpPointsTutorialContent.ElTabsBar);
            if (bar == null) return null;
            var list = bar.Query<Button>().ToList();
            return idx < list.Count && IsVisibleElement(list[idx]) ? list[idx] : null;
        }

        private static bool IsVisibleElement(VisualElement el)
        {
            if (el == null || el.panel == null) return false;
            if (el.resolvedStyle.display == DisplayStyle.None || el.resolvedStyle.visibility == Visibility.Hidden)
                return false;
            for (var cur = el.parent; cur != null; cur = cur.parent)
                if (cur.resolvedStyle.display == DisplayStyle.None) return false;
            Rect wb = el.worldBound;
            return !float.IsNaN(wb.width) && !float.IsNaN(wb.height) && wb.width >= 4f && wb.height >= 4f;
        }

        private bool TryGetRect(VisualElement el, out Rect rect)
        {
            rect = default;
            if (!IsVisibleElement(el) || _coach == null || _coach.panel == null) return false;
            Rect wb = el.worldBound;
            Vector2 tl = _coach.WorldToLocal(new Vector2(wb.xMin, wb.yMin));
            Vector2 br = _coach.WorldToLocal(new Vector2(wb.xMax, wb.yMax));
            rect = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
            return rect.width > 4f && rect.height > 4f;
        }

        // ---------------------------------------------------------------- UI

        private void BuildUi()
        {
            if (_layer != null) return;

            _layer = new VisualElement { name = LayerName, pickingMode = PickingMode.Ignore };
            _layer.style.position = Position.Absolute;
            _layer.style.left = 0;
            _layer.style.top = 0;
            _layer.style.right = 0;
            _layer.style.bottom = 0;
            _layer.style.display = DisplayStyle.None;
            _layer.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                _syraaStrip?.StopVoiceAndReset();
                UIInputBlocker.UnregisterPickArea(_card);
                if (IsOpen)
                    Close();
                else
                    InvulnerabilityGuard.Release(InvulnerableOwnerId);
            });

            // Coach AAA com Backdrop Blur real + recorte spotlight nítido (bloqueia fora do recorte no modo obrigatório)
            _coach = new TutorialSpotlightCoach(blockOutside: _isMandatoryFirstRun, dimAlpha: 0.62f);
            _layer.Add(_coach);

            _card = new VisualElement { name = CardName, pickingMode = PickingMode.Position };
            _card.style.position = Position.Absolute;
            _card.style.width = CardWidth;
            _card.style.maxWidth = Length.Percent(92);
            _card.style.maxHeight = Length.Percent(90);
            _card.style.flexDirection = FlexDirection.Column;
            _card.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            TutorialAaaTheme.ApplyModalFrame(_card, CosmicTheme.Gold, compact: true);

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 8;
            topRow.style.flexShrink = 0;

            var kickerCluster = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerCluster.style.flexDirection = FlexDirection.Row;
            kickerCluster.style.alignItems = Align.Center;
            kickerCluster.Add(TutorialAaaTheme.CreateStepBadge(28f, "LevelUpPointsTutorialBadge"));

            _kicker = new Label { pickingMode = PickingMode.Ignore };
            _kicker.style.fontSize = 11;
            _kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            _kicker.style.letterSpacing = 1.6f;
            _kicker.style.color = TutorialAaaTheme.CyanGlow;
            kickerCluster.Add(_kicker);
            topRow.Add(kickerCluster);

            var stepCluster = new VisualElement { pickingMode = PickingMode.Ignore };
            stepCluster.style.flexDirection = FlexDirection.Row;
            stepCluster.style.alignItems = Align.Center;
            _dots = new VisualElement { pickingMode = PickingMode.Ignore };
            _dots.style.flexDirection = FlexDirection.Row;
            _dots.style.alignItems = Align.Center;
            _dots.style.marginRight = 8;
            stepCluster.Add(_dots);
            _badge = new Label { pickingMode = PickingMode.Ignore };
            _badge.style.fontSize = 11;
            _badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _badge.style.color = TutorialAaaTheme.GoldBright;
            stepCluster.Add(_badge);
            topRow.Add(stepCluster);
            _card.Add(topRow);

            _title = new Label { pickingMode = PickingMode.Ignore };
            _title.style.fontSize = 19;
            _title.style.unityFontStyleAndWeight = FontStyle.Bold;
            _title.style.color = TutorialAaaTheme.GoldBright;
            _title.style.whiteSpace = WhiteSpace.Normal;
            _title.style.marginBottom = 6;
            _title.style.flexShrink = 0;
            _card.Add(_title);

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.style.height = 1;
            divider.style.width = Length.Percent(100);
            divider.style.backgroundColor = new Color(0.88f, 0.72f, 0.34f, 0.36f);
            divider.style.marginBottom = 8;
            divider.style.flexShrink = 0;
            _card.Add(divider);

            var contentScroll = new ScrollView(ScrollViewMode.Vertical) { name = "LevelUpPointsTutorialScroll" };
            contentScroll.style.flexGrow = 1;
            contentScroll.style.flexShrink = 1;
            contentScroll.style.minHeight = 0;
            contentScroll.style.marginBottom = 10;
            contentScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _syraaStrip = new AnuAiGuidePresenterStrip("LevelUpPointsTutorialSyraaStrip");
            contentScroll.Add(_syraaStrip);

            _body = new Label { pickingMode = PickingMode.Ignore };
            _body.enableRichText = true;
            _body.style.fontSize = 13.5f;
            _body.style.color = new Color(0.88f, 0.93f, 0.99f, 1f);
            _body.style.whiteSpace = WhiteSpace.Normal;
            _body.style.marginBottom = 10;
            contentScroll.Add(_body);

            var tipBox = new VisualElement { pickingMode = PickingMode.Ignore };
            tipBox.style.backgroundColor = new Color(0.035f, 0.032f, 0.028f, 0.94f);
            tipBox.style.borderLeftWidth = 2.5f;
            tipBox.style.borderLeftColor = TutorialAaaTheme.GoldWarm;
            tipBox.style.paddingLeft = 10;
            tipBox.style.paddingRight = 10;
            tipBox.style.paddingTop = 7;
            tipBox.style.paddingBottom = 7;
            tipBox.style.borderTopRightRadius = 5;
            tipBox.style.borderBottomRightRadius = 5;
            tipBox.style.marginBottom = 2;
            _tip = new Label { pickingMode = PickingMode.Ignore };
            _tip.style.fontSize = 12;
            _tip.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tip.style.color = new Color(0.95f, 0.84f, 0.52f, 1f);
            _tip.style.whiteSpace = WhiteSpace.Normal;
            tipBox.Add(_tip);
            contentScroll.Add(tipBox);
            _card.Add(contentScroll);

            var btnRow = new VisualElement();
            btnRow.style.flexShrink = 0;
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.SpaceBetween;
            btnRow.style.alignItems = Align.Center;

            _skipBtn = MakeGhostButton(OnSkipClicked, cyanTint: false);
            btnRow.Add(_skipBtn);

            var nav = new VisualElement();
            nav.style.flexDirection = FlexDirection.Row;
            nav.style.alignItems = Align.Center;
            _prevBtn = MakeGhostButton(Previous, cyanTint: true);
            _prevBtn.style.marginRight = 8;
            nav.Add(_prevBtn);

            _nextBtn = new Button(Next) { text = "", focusable = false };
            TutorialAaaTheme.ApplyPrimaryButton(_nextBtn, height: 36f, minWidth: 128f);
            _nextBtn.style.fontSize = 12.5f;
            nav.Add(_nextBtn);
            btnRow.Add(nav);
            _card.Add(btnRow);

            _keysHint = new Label { pickingMode = PickingMode.Ignore };
            _keysHint.style.fontSize = 10.5f;
            _keysHint.style.color = new Color(0.66f, 0.74f, 0.86f, 0.9f);
            _keysHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _keysHint.style.marginTop = 9;
            _card.Add(_keysHint);

            _layer.Add(_card);
            UIInputBlocker.RegisterPickArea(_card);
            _coach.BindCalloutCard(_card, CardWidth);
        }

        private static Button MakeGhostButton(Action onClick, bool cyanTint = false)
        {
            var b = new Button(() => onClick?.Invoke()) { text = "", focusable = false };
            TutorialAaaTheme.ApplySecondaryButton(b, height: 36f, minWidth: 108f, cyanTint: cyanTint);
            b.style.paddingLeft = 14f;
            b.style.paddingRight = 14f;
            b.style.marginLeft = 0;
            b.style.marginRight = 0;
            b.style.marginTop = 0;
            b.style.marginBottom = 0;
            b.style.fontSize = 12;
            return b;
        }
    }
}
