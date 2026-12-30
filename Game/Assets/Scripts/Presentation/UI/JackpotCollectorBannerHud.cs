using System;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Banner/modal personalizado AAA do Coletor Dourado (Jackpot Goblin) em UI Toolkit:
    /// - Substitui o antigo OnGUI retangular (que sobrepunha modais como a Ficha do Personagem!);
    /// - SortingOrder 140 (sempre ABAIXO dos modais exclusivos em 200+ e de qualquer janela fullscreen)
    ///   e ocultamento automático quando um modal ou bloqueio de input estiver ativo;
    /// - Emblema PNG transparente exclusivo (<c>icon_jackpot_collector_emblem</c>), moldura chanfrada
    ///   obsidiana-ouro-ciano em <see cref="Painter2D"/>, barra líquida de HP dourada com trilha fantasma
    ///   de dano, cápsula de cronômetro inteligente (calma em espera, dourada em fuga, urgente &lt;= 10s),
    ///   animação suave de entrada/saída e flash/shake ao sofrer dano;
    /// - 100% não-bloqueante (<see cref="PickingMode.Ignore"/>), zero emojis/glifos Unicode quebrados.
    /// </summary>
    public sealed class JackpotCollectorBannerHud : MonoBehaviour
    {
        public const string StylesheetResource = "UI/JackpotCollectorBanner";
        public const string EmblemResource = "Textures/UI/Hud/icon_jackpot_collector_emblem";
        public const int BannerSortingOrder = 140;

        private const float DefaultTopPx = 66f;
        private const float TargetHeaderClearancePx = 26f;
        private const float BelowPlanetaryCardTopPx = 240f;
        private const float BelowEvacuationTopPx = 168f;
        private const float BelowEvacuationWithToastTopPx = 248f;

        private UIDocument _document;
        private PanelSettings _panelSettings;
        private VisualElement _root;
        private VisualElement _anchor;
        private VisualElement _frameCanvas;
        private VisualElement _emblemAura;
        private VisualElement _emblemImg;
        private Label _kickerLbl;
        private Label _levelLbl;
        private Label _titleLbl;
        private VisualElement _timerPill;
        private Label _timerLbl;
        private VisualElement _hpCanvas;
        private Label _hpLbl;
        private VisualElement _statusDot;
        private Label _statusLbl;
        private Label _lootChipLbl;

        private UIThemeAndPanelManager _uiTheme;
        private float _lookupCooldown;

        // Estado ao vivo alimentado por JackpotGoblinRuntimeActor
        private bool _activeVisible;
        private bool _isEnglish;
        private int _level = 1;
        private float _hp = 1f;
        private float _maxHp = 1f;
        private float _delayedHp01 = 1f;
        private float _remainingSeconds = JackpotGoblinRules.DurationSeconds;
        private float _idleWaitRemainingSeconds = JackpotGoblinRules.IdleUntouchedTimeoutSeconds;
        private JackpotGoblinPhase _phase = JackpotGoblinPhase.Emerging;

        private float _animTime;
        private float _reveal01;
        private float _hitFlash;
        private float _currentTopPx = DefaultTopPx;
        private bool _wasTargetHeaderVisible;
        private bool _wasEpicBossBarVisible;
        private bool _isBuilt;
        private bool _needsDestroy;
        private bool _dismissing;

        public static JackpotCollectorBannerHud Create()
        {
            var go = new GameObject("JackpotCollectorBannerHud");
            var hud = go.AddComponent<JackpotCollectorBannerHud>();
            hud.EnsureBuilt();
            return hud;
        }

        public void SetState(
            bool isVisible,
            bool isEnglish,
            int level,
            float hp,
            float maxHp,
            float remainingSeconds,
            JackpotGoblinPhase phase,
            float idleWaitRemainingSeconds = JackpotGoblinRules.IdleUntouchedTimeoutSeconds)
        {
            EnsureBuilt();
            bool wasVisible = _activeVisible;
            _activeVisible = isVisible;
            _isEnglish = isEnglish;
            _level = Math.Max(1, level);
            _maxHp = Mathf.Max(1f, maxHp);
            _hp = Mathf.Clamp(hp, 0f, _maxHp);
            _remainingSeconds = Mathf.Max(0f, remainingSeconds);
            _idleWaitRemainingSeconds = Mathf.Max(0f, idleWaitRemainingSeconds);
            _phase = phase;

            if (isVisible && !wasVisible)
            {
                _delayedHp01 = _hp / _maxHp;
                _dismissing = false;
            }
            ApplyStaticCopy();
        }

        public void NotifyHit()
        {
            _hitFlash = 1f;
        }

        public void DismissAndDestroy()
        {
            _activeVisible = false;
            _dismissing = true;
            _needsDestroy = true;
        }

        private void EnsureBuilt()
        {
            if (_isBuilt) return;
            _isBuilt = true;

            _document = GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            if (_document.panelSettings == null)
            {
                _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
                _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                _panelSettings.match = 0.5f;
                _panelSettings.sortingOrder = BannerSortingOrder;
                _document.panelSettings = _panelSettings;
            }
            else
            {
                _document.panelSettings.sortingOrder = BannerSortingOrder;
            }

            _root = _document.rootVisualElement;
            _root.Clear();
            _root.name = "JackpotCollectorBannerHost";
            _root.pickingMode = PickingMode.Ignore;
            _root.AddToClassList(CosmicThemeApplier.SkipClass);
            _root.AddToClassList(SolidTextBackdrop.SkipClass);

            var sheet = Resources.Load<StyleSheet>(StylesheetResource);
            if (sheet != null && !_root.styleSheets.Contains(sheet))
                _root.styleSheets.Add(sheet);

            _anchor = new VisualElement { name = "jcb_anchor", pickingMode = PickingMode.Ignore };
            _anchor.AddToClassList("jcb-anchor");
            _anchor.style.opacity = 0f;
            _anchor.style.display = DisplayStyle.None;

            _frameCanvas = new VisualElement { pickingMode = PickingMode.Ignore };
            _frameCanvas.AddToClassList("jcb-frame-canvas");
            _frameCanvas.generateVisualContent += ctx => PaintBannerFrame(ctx.painter2D, _frameCanvas.contentRect);
            _anchor.Add(_frameCanvas);

            // Medalhão esquerdo com emblema PNG transparente real
            var emblemWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            emblemWrap.AddToClassList("jcb-emblem-wrap");

            _emblemAura = new VisualElement { pickingMode = PickingMode.Ignore };
            _emblemAura.AddToClassList("jcb-emblem-aura");
            _emblemAura.generateVisualContent += ctx => PaintEmblemAura(ctx.painter2D, _emblemAura.contentRect);
            emblemWrap.Add(_emblemAura);

            _emblemImg = new VisualElement { pickingMode = PickingMode.Ignore };
            _emblemImg.AddToClassList("jcb-emblem-img");
            var emblemTex = Resources.Load<Texture2D>(EmblemResource);
            if (emblemTex != null)
                _emblemImg.style.backgroundImage = new StyleBackground(emblemTex);
            emblemWrap.Add(_emblemImg);
            _anchor.Add(emblemWrap);

            // Coluna central de informações
            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.AddToClassList("jcb-body");

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.AddToClassList("jcb-top-row");
            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("jcb-kicker-row");
            var gem = new VisualElement { pickingMode = PickingMode.Ignore };
            gem.AddToClassList("jcb-kicker-gem");
            _kickerLbl = new Label { pickingMode = PickingMode.Ignore };
            _kickerLbl.AddToClassList("jcb-kicker");
            _levelLbl = new Label { pickingMode = PickingMode.Ignore };
            _levelLbl.AddToClassList("jcb-level-pill");
            kickerRow.Add(gem);
            kickerRow.Add(_kickerLbl);
            kickerRow.Add(_levelLbl);
            topRow.Add(kickerRow);
            body.Add(topRow);

            var titleRow = new VisualElement { pickingMode = PickingMode.Ignore };
            titleRow.AddToClassList("jcb-title-row");
            _titleLbl = new Label { pickingMode = PickingMode.Ignore };
            _titleLbl.AddToClassList("jcb-title");
            _timerPill = new VisualElement { pickingMode = PickingMode.Ignore };
            _timerPill.AddToClassList("jcb-timer-pill");
            _timerLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _timerLbl.AddToClassList("jcb-timer-text");
            _timerPill.Add(_timerLbl);
            titleRow.Add(_titleLbl);
            titleRow.Add(_timerPill);
            body.Add(titleRow);

            // Barra líquida dourada de HP em Painter2D
            var hpWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            hpWrap.AddToClassList("jcb-hp-wrap");
            _hpCanvas = new VisualElement { pickingMode = PickingMode.Ignore };
            _hpCanvas.AddToClassList("jcb-hp-canvas");
            _hpCanvas.generateVisualContent += ctx => PaintGoldenHpBar(ctx.painter2D, _hpCanvas.contentRect);
            _hpLbl = new Label { pickingMode = PickingMode.Ignore };
            _hpLbl.AddToClassList("jcb-hp-text");
            hpWrap.Add(_hpCanvas);
            hpWrap.Add(_hpLbl);
            body.Add(hpWrap);

            // Rodapé contextual
            var footerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            footerRow.AddToClassList("jcb-footer-row");
            var statusLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            statusLeft.AddToClassList("jcb-status-left");
            _statusDot = new VisualElement { pickingMode = PickingMode.Ignore };
            _statusDot.AddToClassList("jcb-status-dot");
            _statusLbl = new Label { pickingMode = PickingMode.Ignore };
            _statusLbl.AddToClassList("jcb-status-text");
            statusLeft.Add(_statusDot);
            statusLeft.Add(_statusLbl);
            _lootChipLbl = new Label { pickingMode = PickingMode.Ignore };
            _lootChipLbl.AddToClassList("jcb-loot-chip");
            footerRow.Add(statusLeft);
            footerRow.Add(_lootChipLbl);
            body.Add(footerRow);

            _anchor.Add(body);
            _root.Add(_anchor);

            ApplyStaticCopy();
        }

        private void Update()
        {
            if (!_isBuilt || _anchor == null) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            _animTime += dt;
            _hitFlash = Mathf.Max(0f, _hitFlash - dt * 3.8f);

            float hp01 = _maxHp > 0.01f ? Mathf.Clamp01(_hp / _maxHp) : 0f;
            if (_delayedHp01 > hp01)
                _delayedHp01 = Mathf.MoveTowards(_delayedHp01, hp01, dt * 0.42f);
            else
                _delayedHp01 = hp01;

            // Resolve referências opcionais de forma preguiçosa (zero alocação por frame)
            _lookupCooldown -= dt;
            if (_lookupCooldown <= 0f)
            {
                _lookupCooldown = 0.5f;
                if (_uiTheme == null) _uiTheme = FindFirstObjectByType<UIThemeAndPanelManager>();
            }

            bool hiddenByModal = UIInputBlocker.AreGameplayKeysBlocked
                || SpeechBalloonDialogueOverlay.AnyActive
                || BossBuffWarningModalOverlay.IsAnyOpen
                || (_uiTheme != null && _uiTheme.ActivePanel != ExclusivePanelId.None);

            float targetReveal = (_activeVisible && !hiddenByModal && !_dismissing) ? 1f : 0f;
            _reveal01 = Mathf.MoveTowards(_reveal01, targetReveal, dt * (targetReveal > _reveal01 ? 4.2f : 5.5f));

            if (_reveal01 <= 0.004f)
            {
                if (_anchor.style.display != DisplayStyle.None)
                    _anchor.style.display = DisplayStyle.None;
                if (_needsDestroy)
                    Destroy(gameObject);
                return;
            }

            bool justShown = _anchor.style.display != DisplayStyle.Flex;
            if (justShown)
                _anchor.style.display = DisplayStyle.Flex;

            bool targetHeaderVisible = CombatTargetHeaderHud.AnyHeaderVisible;
            bool epicBossBarVisible = KharDunWorldCombatController.IsEpicBossBarVisible;
            float targetTop = DefaultTopPx;
            bool snapTop = justShown;
            if (targetHeaderVisible)
            {
                float headerClearTop = CombatTargetHeaderHud.ActiveHeaderBottomReferenceY + TargetHeaderClearancePx;
                targetTop = Mathf.Max(targetTop, headerClearTop);
                if (!_wasTargetHeaderVisible || headerClearTop > _currentTopPx + 1f)
                    snapTop = true;
            }
            if (epicBossBarVisible)
            {
                float epicBossClearTop = KharDunWorldCombatController.ActiveEpicBossBarBottomReferenceY + TargetHeaderClearancePx;
                targetTop = Mathf.Max(targetTop, epicBossClearTop);
                if (!_wasEpicBossBarVisible || epicBossClearTop > _currentTopPx + 1f)
                    snapTop = true;
            }
            _wasTargetHeaderVisible = targetHeaderVisible;
            _wasEpicBossBarVisible = epicBossBarVisible;

            if (PlanetaryMonsterSkillUxOverlay.IsAnyTargetCardVisible)
            {
                targetTop = Mathf.Max(targetTop, BelowPlanetaryCardTopPx);
                if (BelowPlanetaryCardTopPx > _currentTopPx + 1f)
                    snapTop = true;
            }
            if (CenarioCSlowMoDilemmaOverlay.IsAnyEvacuationHudVisible)
            {
                bool toastVisible = KharDunSceneRuntimeController.IsAnyToastVisible;
                float evacTop = toastVisible ? BelowEvacuationWithToastTopPx : BelowEvacuationTopPx;
                targetTop = Mathf.Max(targetTop, evacTop);
                if (evacTop > _currentTopPx + 1f)
                    snapTop = true;
            }
            _currentTopPx = snapTop ? targetTop : Mathf.Lerp(_currentTopPx, targetTop, Mathf.Clamp01(dt * 8f));

            float eased = _reveal01 * _reveal01 * (3f - 2f * _reveal01);
            float shakeX = _hitFlash > 0.01f ? Mathf.Sin(_animTime * 68f) * 3.5f * _hitFlash : 0f;
            float slideY = (1f - eased) * -14f;
            _anchor.style.marginTop = _currentTopPx + slideY;
            _anchor.style.opacity = eased;
            _anchor.style.translate = new Translate(shakeX, 0f, 0f);

            UpdateDynamicVisuals(hp01);
            _frameCanvas.MarkDirtyRepaint();
            _emblemAura.MarkDirtyRepaint();
            _hpCanvas.MarkDirtyRepaint();
        }

        private void ApplyStaticCopy()
        {
            if (_kickerLbl == null) return;
            _kickerLbl.text = _isEnglish ? "RARE EVENT · JACKPOT" : "EVENTO RARO · JACKPOT";
            _levelLbl.text = _isEnglish ? $"Lv. {_level}" : $"Nv. {_level}";
            _titleLbl.text = _isEnglish ? JackpotGoblinRules.DisplayNameEn.ToUpperInvariant() : JackpotGoblinRules.DisplayNamePt.ToUpperInvariant();
            _lootChipLbl.text = _isEnglish ? "LOOT EVERY 10%" : "LOOT A CADA 10%";
            if (_timerLbl != null)
                _timerLbl.text = JackpotGoblinRules.FormatTimerPillText(_phase, _remainingSeconds, _idleWaitRemainingSeconds, _isEnglish);
            if (_statusLbl != null)
                _statusLbl.text = JackpotGoblinRules.FormatStatusText(_phase, _remainingSeconds, _idleWaitRemainingSeconds, _isEnglish);
        }

        private void UpdateDynamicVisuals(float hp01)
        {
            var mode = JackpotGoblinRules.ResolveTimerDisplayMode(_phase, _remainingSeconds);
            bool waiting = mode == JackpotTimerDisplayMode.Waiting;
            bool urgent = mode == JackpotTimerDisplayMode.Urgent;
            bool escaping = mode == JackpotTimerDisplayMode.Escaping;
            bool waitingUrgent = waiting && _idleWaitRemainingSeconds <= JackpotGoblinRules.UrgentWarningSeconds;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_animTime * ((urgent || escaping) ? 10.5f : (waitingUrgent ? 6.5f : 3.2f)));

            string clock = JackpotGoblinRules.FormatTimerPillText(_phase, _remainingSeconds, _idleWaitRemainingSeconds, _isEnglish);
            if (!string.Equals(_timerLbl.text, clock, StringComparison.Ordinal))
                _timerLbl.text = clock;

            _timerPill.EnableInClassList("jcb-timer-pill--waiting", waiting);
            _timerPill.EnableInClassList("jcb-timer-pill--urgent", urgent);
            _timerPill.EnableInClassList("jcb-timer-pill--escaping", escaping);

            if (urgent)
            {
                _timerLbl.style.color = Color.Lerp(new Color(1f, 0.34f, 0.22f, 1f), new Color(1f, 0.88f, 0.58f, 1f), pulse);
                _statusDot.style.backgroundColor = Color.Lerp(new Color(1f, 0.26f, 0.16f, 1f), new Color(1f, 0.72f, 0.26f, 1f), pulse);
            }
            else if (escaping)
            {
                _timerLbl.style.color = Color.Lerp(new Color(1f, 0.56f, 0.22f, 1f), new Color(1f, 0.90f, 0.58f, 1f), pulse);
                _statusDot.style.backgroundColor = Color.Lerp(new Color(1f, 0.48f, 0.16f, 1f), new Color(1f, 0.84f, 0.36f, 1f), pulse);
            }
            else if (waiting)
            {
                if (waitingUrgent)
                {
                    _timerLbl.style.color = Color.Lerp(new Color(0.66f, 0.94f, 1f, 1f), new Color(1f, 0.80f, 0.42f, 1f), pulse);
                    _statusDot.style.backgroundColor = Color.Lerp(new Color(0.36f, 0.90f, 1f, 0.95f), new Color(1f, 0.72f, 0.28f, 0.95f), pulse);
                }
                else
                {
                    _timerLbl.style.color = new Color(0.66f, 0.94f, 1f, 1f);
                    _statusDot.style.backgroundColor = new Color(0.36f, 0.90f, 1f, 0.95f);
                }
            }
            else
            {
                _timerLbl.style.color = new Color(1f, 0.90f, 0.48f, 1f);
                _statusDot.style.backgroundColor = Color.Lerp(new Color(1f, 0.76f, 0.22f, 1f), new Color(1f, 0.94f, 0.60f, 1f), pulse);
            }

            int pct = Mathf.RoundToInt(hp01 * 100f);
            string hpTxt = $"{Mathf.CeilToInt(_hp):N0} / {Mathf.RoundToInt(_maxHp):N0}  ({pct}%)";
            if (!string.Equals(_hpLbl.text, hpTxt, StringComparison.Ordinal))
                _hpLbl.text = hpTxt;

            string sub = JackpotGoblinRules.FormatStatusText(_phase, _remainingSeconds, _idleWaitRemainingSeconds, _isEnglish);
            if (!string.Equals(_statusLbl.text, sub, StringComparison.Ordinal))
                _statusLbl.text = sub;
        }

        private void PaintBannerFrame(Painter2D p, Rect full)
        {
            if (p == null || full.width < 60f || full.height < 40f) return;

            const float pad = 14f;
            var r = new Rect(full.x + pad, full.y + pad, full.width - pad * 2f, full.height - pad * 2f);
            float cut = 12f;

            var mode = JackpotGoblinRules.ResolveTimerDisplayMode(_phase, _remainingSeconds);
            bool waiting = mode == JackpotTimerDisplayMode.Waiting;
            bool urgent = mode == JackpotTimerDisplayMode.Urgent;
            bool escaping = mode == JackpotTimerDisplayMode.Escaping;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_animTime * ((urgent || escaping) ? 10f : 2.8f));

            Color accentA = urgent
                ? new Color(1.00f, 0.34f, 0.16f, 1f)
                : (escaping
                    ? new Color(1.00f, 0.56f, 0.22f, 1f)
                    : (waiting ? new Color(0.28f, 0.86f, 1.00f, 1f) : new Color(1.00f, 0.78f, 0.22f, 1f)));
            Color gold = (urgent || escaping)
                ? Color.Lerp(new Color(1.00f, 0.44f, 0.20f, 1f), new Color(1.00f, 0.82f, 0.36f, 1f), pulse)
                : new Color(0.96f, 0.76f, 0.30f, 1f);

            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            // Bloom externo suave (sem retângulo opaco duro!)
            float glowBoost = 0.75f + 0.35f * pulse + _hitFlash * 0.65f;
            for (int g = 0; g < 3; g++)
            {
                float ex = 2.5f + g * 3.8f;
                var gr = new Rect(r.x - ex, r.y - ex, r.width + ex * 2f, r.height + ex * 2f);
                Color gc = g == 2 ? accentA : gold;
                gc.a = Mathf.Clamp01((g == 0 ? 0.22f : g == 1 ? 0.12f : 0.06f) * glowBoost);
                p.strokeColor = gc;
                p.lineWidth = 5.5f + g * 2.5f;
                TraceChamferRect(p, gr, cut + ex * 0.55f);
                p.Stroke();
            }

            // Corpo obsidiana cósmico translúcido
            p.fillColor = Color.Lerp(
                urgent ? new Color(0.11f, 0.04f, 0.05f, 0.93f) : new Color(0.03f, 0.05f, 0.10f, 0.92f),
                new Color(0.26f, 0.18f, 0.06f, 0.94f),
                _hitFlash * 0.38f);
            TraceChamferRect(p, r, cut);
            p.Fill();

            // Borda dupla metálica ouro + filete ciano interno
            Color outerBorder = gold;
            outerBorder.a = Mathf.Clamp01(0.86f + 0.14f * pulse);
            p.strokeColor = outerBorder;
            p.lineWidth = 1.8f;
            TraceChamferRect(p, r, cut);
            p.Stroke();

            var inner = new Rect(r.x + 3.5f, r.y + 3.5f, r.width - 7f, r.height - 7f);
            Color innerBorder = accentA;
            innerBorder.a = 0.28f + 0.18f * pulse + _hitFlash * 0.30f;
            p.strokeColor = innerBorder;
            p.lineWidth = 1.0f;
            TraceChamferRect(p, inner, Mathf.Max(4f, cut - 3f));
            p.Stroke();

            // Filete de brilho superior + diamante central coroado
            float cx = r.x + r.width * 0.5f;
            p.strokeColor = new Color(1f, 0.92f, 0.62f, 0.65f);
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx - 82f, r.y));
            p.LineTo(new Vector2(cx + 82f, r.y));
            p.Stroke();

            p.fillColor = Color.Lerp(gold, Color.white, 0.38f);
            p.BeginPath();
            p.MoveTo(new Vector2(cx, r.y - 5.5f));
            p.LineTo(new Vector2(cx + 7.5f, r.y));
            p.LineTo(new Vector2(cx, r.y + 5.5f));
            p.LineTo(new Vector2(cx - 7.5f, r.y));
            p.ClosePath();
            p.Fill();

            // Cantoneiras táticas douradas inferiores
            float leg = 14f;
            p.strokeColor = new Color(1f, 0.88f, 0.48f, 0.82f);
            p.lineWidth = 2.0f;
            p.BeginPath();
            p.MoveTo(new Vector2(r.x + cut, r.yMax));
            p.LineTo(new Vector2(r.x + cut + leg, r.yMax));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMax - cut, r.yMax));
            p.LineTo(new Vector2(r.xMax - cut - leg, r.yMax));
            p.Stroke();
        }

        private void PaintEmblemAura(Painter2D p, Rect r)
        {
            if (p == null || r.width < 20f || r.height < 20f) return;
            Vector2 c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.40f;
            var mode = JackpotGoblinRules.ResolveTimerDisplayMode(_phase, _remainingSeconds);
            bool urgent = mode == JackpotTimerDisplayMode.Urgent || mode == JackpotTimerDisplayMode.Escaping;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_animTime * (urgent ? 9f : 3.2f));

            Color c1 = mode == JackpotTimerDisplayMode.Escaping
                ? new Color(1f, 0.52f, 0.18f, 0.35f)
                : (mode == JackpotTimerDisplayMode.Urgent ? new Color(1f, 0.32f, 0.16f, 0.35f) : new Color(0.24f, 0.84f, 1f, 0.28f));
            Color c2 = new Color(1f, 0.80f, 0.24f, 0.42f + 0.22f * pulse + _hitFlash * 0.35f);

            p.fillColor = new Color(c1.r, c1.g, c1.b, c1.a * (0.7f + 0.4f * pulse));
            p.BeginPath();
            p.Arc(c, rad * (1.06f + 0.08f * pulse), 0f, 360f);
            p.Fill();

            // Arcos orbitais girando ao redor do medalhão
            float spin = _animTime * (urgent ? 120f : 42f);
            p.strokeColor = c2;
            p.lineWidth = 2.0f;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(c, rad * 0.99f, spin, spin + 84f);
            p.Stroke();
            p.BeginPath();
            p.Arc(c, rad * 0.99f, spin + 180f, spin + 264f);
            p.Stroke();
        }

        private void PaintGoldenHpBar(Painter2D p, Rect r)
        {
            if (p == null || r.width < 20f || r.height < 6f) return;

            float hp01 = _maxHp > 0.01f ? Mathf.Clamp01(_hp / _maxHp) : 0f;
            float rad = r.height * 0.46f;

            // Trilho fundo obsidiana
            p.fillColor = new Color(0.05f, 0.06f, 0.10f, 0.96f);
            TraceChamferRect(p, r, rad);
            p.Fill();

            var inner = new Rect(r.x + 1.5f, r.y + 1.5f, Mathf.Max(2f, r.width - 3f), Mathf.Max(2f, r.height - 3f));

            // Trilha fantasma de dano (champanhe/branco quente)
            if (_delayedHp01 > hp01 + 0.002f)
            {
                float gw = inner.width * _delayedHp01;
                p.fillColor = new Color(1.00f, 0.90f, 0.62f, 0.78f);
                p.BeginPath();
                p.MoveTo(new Vector2(inner.x + 1f, inner.y));
                p.LineTo(new Vector2(inner.x + gw, inner.y));
                p.LineTo(new Vector2(inner.x + gw, inner.yMax));
                p.LineTo(new Vector2(inner.x + 1f, inner.yMax));
                p.ClosePath();
                p.Fill();
            }

            // Preenchimento ouro fundido + brilho superior + flash de impacto
            if (hp01 > 0.001f)
            {
                float fw = Mathf.Max(3f, inner.width * hp01);
                Color baseGold = Color.Lerp(new Color(0.95f, 0.62f, 0.08f, 1f), new Color(1.00f, 0.88f, 0.42f, 1f), 0.35f + _hitFlash * 0.55f);
                p.fillColor = baseGold;
                p.BeginPath();
                p.MoveTo(new Vector2(inner.x + 1f, inner.y));
                p.LineTo(new Vector2(inner.x + fw, inner.y));
                p.LineTo(new Vector2(inner.x + fw, inner.yMax));
                p.LineTo(new Vector2(inner.x + 1f, inner.yMax));
                p.ClosePath();
                p.Fill();

                // Camada luminosa superior (efeito líquido/vidro)
                p.fillColor = new Color(1f, 0.96f, 0.76f, 0.48f);
                p.BeginPath();
                p.MoveTo(new Vector2(inner.x + 1f, inner.y));
                p.LineTo(new Vector2(inner.x + fw, inner.y));
                p.LineTo(new Vector2(inner.x + fw, inner.y + inner.height * 0.42f));
                p.LineTo(new Vector2(inner.x + 1f, inner.y + inner.height * 0.42f));
                p.ClosePath();
                p.Fill();

                // Reflexo especular viajando sobre o preenchimento dourado
                float sweepU = Mathf.Repeat(_animTime * 0.55f, 1.35f);
                if (sweepU < 1f && fw > 16f)
                {
                    float sx = Mathf.Lerp(inner.x, inner.x + fw, sweepU);
                    float sw = Mathf.Min(26f, fw * 0.25f);
                    float sx0 = Mathf.Max(inner.x + 1f, sx - sw);
                    float sx1 = Mathf.Min(inner.x + fw, sx + sw);
                    if (sx1 > sx0 + 1f)
                    {
                        p.fillColor = new Color(1f, 1f, 0.92f, 0.32f * Mathf.Sin(sweepU * Mathf.PI));
                        p.BeginPath();
                        p.MoveTo(new Vector2(sx0, inner.y));
                        p.LineTo(new Vector2(sx1, inner.y));
                        p.LineTo(new Vector2(sx1, inner.yMax));
                        p.LineTo(new Vector2(sx0, inner.yMax));
                        p.ClosePath();
                        p.Fill();
                    }
                }
            }

            // Borda dourada fina da barra
            p.strokeColor = new Color(0.98f, 0.78f, 0.30f, 0.78f);
            p.lineWidth = 1.2f;
            TraceChamferRect(p, r, rad);
            p.Stroke();
        }

        private static void TraceChamferRect(Painter2D p, Rect r, float cut)
        {
            float c = Mathf.Clamp(cut, 1f, Mathf.Min(r.width, r.height) * 0.45f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.x + c, r.y));
            p.LineTo(new Vector2(r.xMax - c, r.y));
            p.LineTo(new Vector2(r.xMax, r.y + c));
            p.LineTo(new Vector2(r.xMax, r.yMax - c));
            p.LineTo(new Vector2(r.xMax - c, r.yMax));
            p.LineTo(new Vector2(r.x + c, r.yMax));
            p.LineTo(new Vector2(r.x, r.yMax - c));
            p.LineTo(new Vector2(r.x, r.y + c));
            p.ClosePath();
        }

        private void OnDestroy()
        {
            if (_panelSettings != null)
            {
                Destroy(_panelSettings);
                _panelSettings = null;
            }
        }
    }
}
