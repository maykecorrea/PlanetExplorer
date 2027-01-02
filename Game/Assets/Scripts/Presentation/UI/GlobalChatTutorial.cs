using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Online;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Elementos REAIS da janela do chat que o guia destaca (preenchidos por <see cref="GlobalOnlineChatOverlay"/>).</summary>
    public sealed class GlobalChatTutorialTargets
    {
        public VisualElement Dock;
        public VisualElement DragHandle;
        public VisualElement TabChat;
        public VisualElement TabTrade;
        public VisualElement TabClan;
        public VisualElement ClanButton;
        public VisualElement OnlinePill;
        public VisualElement ResizeButton;
        public VisualElement CollapseButton;
        public VisualElement ChannelStrip;
        public VisualElement Feed;
        public VisualElement TradeBar;
        public VisualElement InputBar;
        public VisualElement InputField;
        public VisualElement HelpButton;
    }

    /// <summary>
    /// Guia interativo AAA do Chat (13 passos): usa o <see cref="TutorialSpotlightCoach"/> do jogo para recortar e apontar
    /// cada elemento real da janela, com cartão cósmico acoplado ao lado do foco, legenda com efeito de digitação
    /// ("fala" do guia), pulo com [ESC] / botão Pular e avanço com [ENTER] / botão Próximo.
    /// Não bloqueia o mundo: o jogo continua rodando e o clique fora do foco não é engolido.
    /// Disparo automático na 1ª vez (flag em PlayerPrefs) e reabertura por /ajuda ou pelo botão ? do chat.
    /// </summary>
    public sealed class GlobalChatTutorial : IDisposable
    {
        public const string SeenPref = "pd_chat_tutorial_seen_v1";
        public const string LayerName = "GlobalChatTutorialLayer";
        public const string CardName = "GlobalChatTutorialCard";
        private static int _nextInstanceId;
        private readonly string _invulnOwnerId = $"global-chat-tutorial-{System.Threading.Interlocked.Increment(ref _nextInstanceId)}";
        private const float CharsPerSecond = 90f;
        private const float KeyGraceSeconds = 0.30f;
        private const float CardWidth = 456f;

        /// <summary>Verdadeiro enquanto o guia aberto deve ficar com o [ESC] (o roteador de atalhos não abre o menu).</summary>
        public static bool CancelGuard;
        /// <summary>Frame em que o guia consumiu um Cancelar (evita abrir Configurações no mesmo frame do pulo).</summary>
        public static int CancelConsumedFrame = -1;
        public static bool ConsumesCancelNow => CancelGuard || CancelConsumedFrame == Time.frameCount;

        private static int _openCount;
        /// <summary>Verdadeiro enquanto algum guia do chat está aberto (LevelUpPointsTutorialDriver.ExternalBusyProbe adia o tutorial do nível 2).</summary>
        public static bool AnyOpen => _openCount > 0;

        public static bool Seen => UserTutorialPersistence.HasSeen(UserTutorialId.GlobalChat);
        public static void MarkSeen() => UserTutorialPersistence.MarkSeen(UserTutorialId.GlobalChat);

        public static void ClearSeenForTests() => UserTutorialPersistence.ClearOneForTests(UserTutorialId.GlobalChat);

        private readonly VisualElement _host;
        private readonly GlobalChatTutorialTargets _targets;
        private readonly Func<OnlineChatChannel> _getChannel;
        private readonly Action<OnlineChatChannel> _setChannel;
        private readonly Action _ensureExpanded;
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
        private string _fullBody = "";
        private float _typed;
        private float _openTime;
        private bool _hasRect;
        private Rect _lastRect;
        private OnlineChatChannel _channelAtOpen;
        private bool _suspended;
        private bool _resyncScheduled;
        private VisualElement _pendingGeoTarget;

        public bool IsOpen { get; private set; }
        public bool IsSuspended => _suspended;
        public int CurrentStep => _step;
        public TutorialSpotlightCoach Coach => _coach;

        public GlobalChatTutorial(
            VisualElement host,
            GlobalChatTutorialTargets targets,
            Func<OnlineChatChannel> getChannel,
            Action<OnlineChatChannel> setChannel,
            Action ensureExpanded,
            Action onClosed = null)
        {
            _host = host;
            _targets = targets;
            _getChannel = getChannel;
            _setChannel = setChannel;
            _ensureExpanded = ensureExpanded;
            _onClosed = onClosed;
        }

        public void Open()
        {
            if (_host == null || _targets == null) return;
            BuildUi();
            if (_layer.parent != _host) _host.Add(_layer);
            if (IsOpen) { ShowStep(0); return; }

            IsOpen = true;
            _openCount++;
            _suspended = false;
            InvulnerabilityGuard.SetActive(_invulnOwnerId, true, InvulnerabilityReason.Tutorial);
            _openTime = Time.realtimeSinceStartup;
            _channelAtOpen = _getChannel != null ? _getChannel() : OnlineChatChannel.Chat;
            MarkSeen(); // a 1ª vez nunca se repete sozinha, mesmo se o jogador fechar o jogo no meio
            _layer.style.display = DisplayStyle.Flex;
            ShowStep(0);
        }

        public void Close() => CloseInternal(restoreChannel: true);

        private void CloseInternal(bool restoreChannel)
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_openCount > 0) _openCount--;
            _suspended = false;
            InvulnerabilityGuard.Release(_invulnOwnerId);
            _hasRect = false;
            DetachPendingGeoTarget();
            CancelGuard = false;
            _syraaStrip?.StopVoiceAndReset();
            _coach?.ClearFocus();
            if (_layer != null) _layer.style.display = DisplayStyle.None;
            // Devolve o chat ao canal em que o jogador estava antes do guia mexer nas abas.
            if (restoreChannel && _setChannel != null && _getChannel != null && _getChannel() != _channelAtOpen)
                _setChannel(_channelAtOpen);
            _onClosed?.Invoke();
        }

        public void Dispose()
        {
            CancelGuard = false;
            DetachPendingGeoTarget();
            _syraaStrip?.StopVoiceAndReset();
            if (IsOpen)
                CloseInternal(restoreChannel: false);
            else
                InvulnerabilityGuard.Release(_invulnOwnerId);
            _coach?.ClearFocus();
            _coach?.DisposeBlurResources();
            if (_card != null)
                UIInputBlocker.UnregisterPickArea(_card);
            if (_layer != null && _layer.parent != null)
                _layer.RemoveFromHierarchy();
            _layer = null;
            _coach = null;
            _card = null;
            _syraaStrip = null;
            _hasRect = false;
            _lastRect = default;
            _step = -1;
        }

        public void Next()
        {
            if (!IsOpen) return;
            if (_step >= GlobalChatTutorialContent.StepCount - 1) { Close(); return; }
            ShowStep(_step + 1);
        }

        public void Previous()
        {
            if (!IsOpen || _step <= 0) return;
            ShowStep(_step - 1);
        }

        /// <summary>Chamado todo frame pelo overlay do chat. <paramref name="suspended"/>: outro modal/oculto; <paramref name="allowKeys"/>: false quando o campo de texto está focado.</summary>
        public void Tick(float unscaledDt, bool suspended, bool allowKeys)
        {
            if (!IsOpen) { CancelGuard = false; return; }

            if (suspended != _suspended)
            {
                _suspended = suspended;
                InvulnerabilityGuard.SetActive(_invulnOwnerId, IsOpen && !_suspended, InvulnerabilityReason.Tutorial);
                if (_layer != null) _layer.style.display = suspended ? DisplayStyle.None : DisplayStyle.Flex;
                if (!suspended) _hasRect = false;
            }
            CancelGuard = !_suspended && allowKeys;
            if (_suspended) return;

            AdvanceTypewriter(unscaledDt);
            SyncSpotlight();

            if (!allowKeys) return;
            if (Time.realtimeSinceStartup - _openTime < KeyGraceSeconds) return;

            var kb = Keyboard.current;
            bool escape = (kb != null && kb.escapeKey.wasPressedThisFrame) || DesktopInputRouter.WasCloseModalPressed();
            if (escape)
            {
                CancelConsumedFrame = Time.frameCount;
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
            _step = Mathf.Clamp(index, 0, GlobalChatTutorialContent.StepCount - 1);
            var s = GlobalChatTutorialContent.Get(_step);
            bool last = _step >= GlobalChatTutorialContent.StepCount - 1;

            // O guia mostra o chat do jeito certo para cada passo: aberto e no canal explicado.
            _ensureExpanded?.Invoke();
            if (_setChannel != null && _getChannel != null && _getChannel() != s.Channel)
                _setChannel(s.Channel);

            SetText(_kicker, LocalizationCatalog.T("GUIA DO CHAT", "CHAT GUIDE"));
            SetText(_badge, (_step + 1) + "/" + GlobalChatTutorialContent.StepCount);
            SetText(_title, s.Title);
            SetText(_tip, s.Tip);
            _syraaStrip?.UpdateForTutorial(PlanetDiscover.Core.Story.AnuAiCompanionTutorialId.GlobalChat, _step, playVoice: true);
            _kicker.style.color = s.Accent;
            TutorialAaaTheme.ApplyModalFrame(_card, s.Accent, compact: true);
            _card.style.width = CardWidth;
            _card.style.maxWidth = Length.Percent(92);
            _card.style.maxHeight = Length.Percent(92);
            _fullBody = s.Body ?? "";
            _typed = 0f;
            ApplyBody();

            SetText(_skipBtn, LocalizationCatalog.T("Pular", "Skip"));
            SetText(_prevBtn, LocalizationCatalog.T("Voltar", "Back"));
            _prevBtn.style.display = _step > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            SetText(_nextBtn, last
                ? LocalizationCatalog.T("CONCLUIR", "FINISH")
                : LocalizationCatalog.T("PRÓXIMO", "NEXT"));
            SetText(_keysHint, "[ENTER] " + LocalizationCatalog.T("Próximo", "Next") + "   ·   " + CancelKeyLabel() + " " + LocalizationCatalog.T("Pular guia", "Skip guide"));

            RebuildDots();
            _coach.Accent = s.Accent;
            DetachPendingGeoTarget();
            _hasRect = false;
            _lastRect = default;
            SyncSpotlight();
            TutorialAaaTheme.PlayCardEntranceAnimation(_card);
        }

        private static string CancelKeyLabel()
        {
            string cap = GameInputBindings.KeycapOf(GameInputAction.Cancel);
            if (string.IsNullOrEmpty(cap)) cap = "ESC";
            cap = cap.Trim();
            return cap.Length > 0 && cap[0] == '[' ? cap : "[" + cap + "]";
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
            for (int i = 0; i < GlobalChatTutorialContent.StepCount; i++)
            {
                bool active = i == _step;
                bool done = i < _step;
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.style.width = active ? 14 : 5;
                dot.style.height = 5;
                dot.style.marginRight = 3;
                dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius =
                    dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 3;
                dot.style.backgroundColor = active
                    ? CosmicTheme.Gold
                    : (done ? new Color(0.24f, 0.88f, 0.66f, 0.85f) : new Color(0.07f, 0.065f, 0.055f, 0.88f));
                if (!active && !done)
                {
                    dot.style.borderTopWidth = dot.style.borderRightWidth =
                        dot.style.borderBottomWidth = dot.style.borderLeftWidth = 1f;
                    var rim = new Color(0.78f, 0.62f, 0.30f, 0.45f);
                    dot.style.borderTopColor = dot.style.borderRightColor =
                        dot.style.borderBottomColor = dot.style.borderLeftColor = rim;
                }
                _dots.Add(dot);
            }
        }

        // ---------------------------------------------------------------- foco

        private void SyncSpotlight()
        {
            if (_coach == null || _step < 0) return;
            var target = GlobalChatTutorialContent.Get(_step).Target;
            if (!TryGetTargetRect(target, out Rect r))
            {
                _hasRect = false;
                _lastRect = default;
                _coach.ClearFocus();
                CenterCardFallback();
                ScheduleSpotlightResync(target);
                return;
            }
            DetachPendingGeoTarget();
            if (_hasRect
                && Mathf.Abs(r.x - _lastRect.x) < 0.5f && Mathf.Abs(r.y - _lastRect.y) < 0.5f
                && Mathf.Abs(r.width - _lastRect.width) < 0.5f && Mathf.Abs(r.height - _lastRect.height) < 0.5f)
                return;
            _hasRect = true;
            _lastRect = r;
            if (_card != null)
            {
                _card.style.width = CardWidth;
                _card.style.maxWidth = Length.Percent(92);
                _card.style.maxHeight = Length.Percent(92);
                _card.style.right = new StyleLength(StyleKeyword.Null);
                _card.style.bottom = new StyleLength(StyleKeyword.Null);
                _card.style.translate = new Translate(0f, 0f, 0f);
            }
            float pad = r.width > 300f || r.height > 120f ? 6f : 8f;
            _coach.FocusRect(r, pad, GlobalChatTutorialContent.Get(_step).Accent);
        }

        private void CenterCardFallback()
        {
            if (_card == null) return;
            _card.style.position = Position.Absolute;
            _card.style.width = CardWidth;
            _card.style.maxWidth = Length.Percent(92);
            _card.style.maxHeight = Length.Percent(92);
            _card.style.right = new StyleLength(StyleKeyword.Null);
            _card.style.bottom = new StyleLength(StyleKeyword.Null);

            float vw = _layer != null ? _layer.layout.width : 0f;
            float vh = _layer != null ? _layer.layout.height : 0f;
            if ((float.IsNaN(vw) || vw < 64f) && _coach != null) vw = _coach.layout.width;
            if ((float.IsNaN(vh) || vh < 64f) && _coach != null) vh = _coach.layout.height;

            if (!float.IsNaN(vw) && !float.IsNaN(vh) && vw >= 64f && vh >= 64f)
            {
                float cw = _card.layout.width;
                if (float.IsNaN(cw) || cw < 120f) cw = Mathf.Min(CardWidth, vw * 0.92f);
                float ch = _card.layout.height;
                if (float.IsNaN(ch) || ch < 90f) ch = Mathf.Min(360f, vh * 0.92f);
                _card.style.left = Mathf.Max(16f, (vw - cw) * 0.5f);
                _card.style.top = Mathf.Max(16f, (vh - ch) * 0.5f);
                _card.style.translate = new Translate(0f, 0f, 0f);
            }
            else
            {
                _card.style.left = Length.Percent(50);
                _card.style.top = Length.Percent(50);
                _card.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(-50f, LengthUnit.Percent));
            }
        }

        private VisualElement GetPrimaryTargetElement(ChatTutorialTarget target)
        {
            switch (target)
            {
                case ChatTutorialTarget.DragHandle: return _targets.DragHandle;
                case ChatTutorialTarget.Tabs: return _targets.TabChat ?? _targets.TabTrade ?? _targets.TabClan;
                case ChatTutorialTarget.TradeBar: return _targets.TradeBar ?? _targets.TabTrade;
                case ChatTutorialTarget.ClanTab: return _targets.Feed ?? _targets.TabClan;
                case ChatTutorialTarget.ClanButton: return _targets.ClanButton;
                case ChatTutorialTarget.OnlinePill: return _targets.OnlinePill;
                case ChatTutorialTarget.SizeButtons: return _targets.ResizeButton ?? _targets.CollapseButton;
                case ChatTutorialTarget.ChannelStrip: return _targets.ChannelStrip;
                case ChatTutorialTarget.Feed: return _targets.Feed;
                case ChatTutorialTarget.InputBar: return _targets.InputBar;
                case ChatTutorialTarget.Commands: return _targets.InputField ?? _targets.InputBar;
                case ChatTutorialTarget.HelpButton: return _targets.HelpButton;
                default: return _targets.Dock;
            }
        }

        private void DetachPendingGeoTarget()
        {
            if (_pendingGeoTarget != null)
            {
                _pendingGeoTarget.UnregisterCallback<GeometryChangedEvent>(OnPendingTargetGeometryChanged);
                _pendingGeoTarget = null;
            }
        }

        private void OnPendingTargetGeometryChanged(GeometryChangedEvent evt)
        {
            if (!IsOpen || _suspended) return;
            if (evt.newRect.width < 4f || evt.newRect.height < 4f) return;
            DetachPendingGeoTarget();
            SyncSpotlight();
        }

        private void ScheduleSpotlightResync(ChatTutorialTarget target)
        {
            if (!IsOpen || _layer == null) return;
            var primary = GetPrimaryTargetElement(target);
            if (primary != null && primary != _pendingGeoTarget)
            {
                DetachPendingGeoTarget();
                _pendingGeoTarget = primary;
                _pendingGeoTarget.RegisterCallback<GeometryChangedEvent>(OnPendingTargetGeometryChanged);
            }
            if (_resyncScheduled) return;
            _resyncScheduled = true;
            _layer.schedule.Execute(() =>
            {
                _resyncScheduled = false;
                if (!IsOpen || _suspended) return;
                SyncSpotlight();
            });
        }

        private bool TryGetTargetRect(ChatTutorialTarget target, out Rect rect)
        {
            rect = default;
            bool any = false;
            switch (target)
            {
                case ChatTutorialTarget.DragHandle: Accumulate(_targets.DragHandle, ref rect, ref any); break;
                case ChatTutorialTarget.Tabs:
                    Accumulate(_targets.TabChat, ref rect, ref any);
                    Accumulate(_targets.TabTrade, ref rect, ref any);
                    Accumulate(_targets.TabClan, ref rect, ref any);
                    break;
                case ChatTutorialTarget.TradeBar:
                    // Strictly focus TradeBar (fallback to TabTrade only if TradeBar reference is missing).
                    Accumulate(_targets.TradeBar ?? _targets.TabTrade, ref rect, ref any);
                    break;
                case ChatTutorialTarget.ClanTab:
                    // Step 4 describes the private Clan feed / OPEN CLAN HQ CTA inside Feed (fallback to TabClan only if null).
                    Accumulate(_targets.Feed ?? _targets.TabClan, ref rect, ref any);
                    break;
                case ChatTutorialTarget.ClanButton: Accumulate(_targets.ClanButton, ref rect, ref any); break;
                case ChatTutorialTarget.OnlinePill: Accumulate(_targets.OnlinePill, ref rect, ref any); break;
                case ChatTutorialTarget.SizeButtons:
                    Accumulate(_targets.ResizeButton, ref rect, ref any);
                    Accumulate(_targets.CollapseButton, ref rect, ref any);
                    break;
                case ChatTutorialTarget.ChannelStrip: Accumulate(_targets.ChannelStrip, ref rect, ref any); break;
                case ChatTutorialTarget.Feed: Accumulate(_targets.Feed, ref rect, ref any); break;
                case ChatTutorialTarget.InputBar: Accumulate(_targets.InputBar, ref rect, ref any); break;
                case ChatTutorialTarget.Commands: Accumulate(_targets.InputField ?? _targets.InputBar, ref rect, ref any); break;
                case ChatTutorialTarget.HelpButton: Accumulate(_targets.HelpButton, ref rect, ref any); break;
                default: Accumulate(_targets.Dock, ref rect, ref any); break;
            }
            return any && rect.width >= 4f && rect.height >= 4f;
        }

        private void Accumulate(VisualElement el, ref Rect acc, ref bool any)
        {
            if (el == null || el.panel == null || _coach == null || _coach.panel == null) return;
            if (el.style.display == DisplayStyle.None || el.resolvedStyle.display == DisplayStyle.None) return;
            Rect wb = el.worldBound;
            if (float.IsNaN(wb.x) || float.IsNaN(wb.y) || float.IsNaN(wb.width) || float.IsNaN(wb.height)
                || float.IsInfinity(wb.x) || float.IsInfinity(wb.y)
                || wb.width < 4f || wb.height < 4f) return;
            Vector2 tl = _coach.WorldToLocal(new Vector2(wb.xMin, wb.yMin));
            Vector2 br = _coach.WorldToLocal(new Vector2(wb.xMax, wb.yMax));
            Rect r = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
            if (!any)
            {
                acc = r;
                any = true;
                return;
            }
            acc = Rect.MinMaxRect(
                Mathf.Min(acc.xMin, r.xMin), Mathf.Min(acc.yMin, r.yMin),
                Mathf.Max(acc.xMax, r.xMax), Mathf.Max(acc.yMax, r.yMax));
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
                if (IsOpen)
                    CloseInternal(restoreChannel: false);
                else
                    InvulnerabilityGuard.Release(_invulnOwnerId);
            });

            // Coach AAA com Backdrop Blur real + recorte spotlight nítido (não bloqueia o mundo)
            _coach = new TutorialSpotlightCoach(blockOutside: false, dimAlpha: 0.62f);
            _layer.Add(_coach);

            _card = new VisualElement { name = CardName, pickingMode = PickingMode.Position };
            _card.style.position = Position.Absolute;
            _card.style.width = CardWidth;
            _card.style.maxWidth = Length.Percent(92);
            _card.style.maxHeight = Length.Percent(92);
            _card.style.flexDirection = FlexDirection.Column;
            _card.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            TutorialAaaTheme.ApplyModalFrame(_card, CosmicTheme.Gold, compact: true);
            CenterCardFallback();

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 8;
            topRow.style.flexShrink = 0;

            var kickerCluster = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerCluster.style.flexDirection = FlexDirection.Row;
            kickerCluster.style.alignItems = Align.Center;
            kickerCluster.Add(TutorialAaaTheme.CreateStepBadge(28f, "GlobalChatTutorialBadge"));

            _kicker = new Label { pickingMode = PickingMode.Ignore };
            _kicker.style.fontSize = 11;
            _kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            _kicker.style.letterSpacing = 1.6f;
            _kicker.style.color = TutorialAaaTheme.GoldWarm;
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

            var contentScroll = new ScrollView(ScrollViewMode.Vertical) { name = "GlobalChatTutorialScroll" };
            contentScroll.style.flexGrow = 1;
            contentScroll.style.flexShrink = 1;
            contentScroll.style.minHeight = 0;
            contentScroll.style.marginBottom = 10;
            contentScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _syraaStrip = new AnuAiGuidePresenterStrip("GlobalChatTutorialSyraaStrip");
            contentScroll.Add(_syraaStrip);

            _body = new Label { pickingMode = PickingMode.Ignore };
            _body.enableRichText = true;
            _body.style.fontSize = 13.5f;
            _body.style.color = new Color(0.92f, 0.90f, 0.86f, 1f);
            _body.style.whiteSpace = WhiteSpace.Normal;
            _body.style.marginBottom = 10;
            contentScroll.Add(_body);

            var tipBox = new VisualElement { pickingMode = PickingMode.Ignore };
            tipBox.style.backgroundColor = new Color(0.045f, 0.040f, 0.032f, 0.96f);
            tipBox.style.borderTopWidth = 1f;
            tipBox.style.borderRightWidth = 1f;
            tipBox.style.borderBottomWidth = 1f;
            var tipRim = new Color(0.76f, 0.60f, 0.28f, 0.34f);
            tipBox.style.borderTopColor = tipRim;
            tipBox.style.borderRightColor = tipRim;
            tipBox.style.borderBottomColor = tipRim;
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
            _tip.style.color = TutorialAaaTheme.GoldBright;
            _tip.style.whiteSpace = WhiteSpace.Normal;
            tipBox.Add(_tip);
            contentScroll.Add(tipBox);
            _card.Add(contentScroll);

            var btnRow = new VisualElement();
            btnRow.style.flexShrink = 0;
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.SpaceBetween;
            btnRow.style.alignItems = Align.Center;

            _skipBtn = MakeGhostButton(() => Close(), cyanTint: false);
            btnRow.Add(_skipBtn);

            var nav = new VisualElement();
            nav.style.flexDirection = FlexDirection.Row;
            nav.style.alignItems = Align.Center;
            _prevBtn = MakeGhostButton(Previous, cyanTint: false);
            _prevBtn.style.marginRight = 8;
            nav.Add(_prevBtn);

            _nextBtn = new Button(Next) { text = "", focusable = false };
            TutorialAaaTheme.ApplyPrimaryButton(_nextBtn, height: 36f, minWidth: 124f);
            _nextBtn.style.fontSize = 12.5f;
            nav.Add(_nextBtn);
            btnRow.Add(nav);
            _card.Add(btnRow);

            _keysHint = new Label { pickingMode = PickingMode.Ignore };
            _keysHint.style.fontSize = 10.5f;
            _keysHint.style.color = new Color(0.76f, 0.72f, 0.64f, 0.88f);
            _keysHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _keysHint.style.marginTop = 9;
            _card.Add(_keysHint);

            _layer.Add(_card);
            _coach.BindCalloutCard(_card, CardWidth);
            UIInputBlocker.RegisterPickArea(_card);
            _host.Add(_layer);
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
