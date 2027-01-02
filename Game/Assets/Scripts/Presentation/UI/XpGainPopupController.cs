using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Controlador global em UI Toolkit para o popup estilizado de XP ao derrotar inimigos.
    /// Espelha o gancho automatico de LevelUpCelestialVfxController em ExperienceSystem.OnExperienceAwarded,
    /// com asas celestiais procedurais via Painter2D, deduplicacao por lote de esquadrao e supressao anti-duplicacao no Espaco.
    /// </summary>
    public sealed class XpGainPopupController : MonoBehaviour
    {
        private const string HostElementName = "XpGainPopupHost";
        private const string BadgeElementName = "XpGainPopupBadge";
        private const string BadgeLevelUpClass = "xgp-badge--levelup";
        private const float HostReprobeIntervalSeconds = 0.5f;
        private const float MaxFrameDeltaSeconds = 0.05f;
        private const float ChromePadX = 64f;
        private const float ChromePadY = 18f;

        private sealed class XpGainCelestialChromeElement : VisualElement
        {
            private readonly VisualElement _iconAnchor;
            private float _wingsScaleX = 1f;
            private float _shimmerProgress = -1f;
            private bool _leveledUp;

            public XpGainCelestialChromeElement(VisualElement iconAnchor)
            {
                _iconAnchor = iconAnchor;
                pickingMode = PickingMode.Ignore;
                AddToClassList(SolidTextBackdrop.SkipClass);
                AddToClassList(CosmicThemeApplier.SkipClass);
                AddToClassList("xgp-chrome-layer");
                generateVisualContent += OnGenerateVisualContent;
            }

            public void SetState(float wingsScaleX, float shimmerProgress, bool leveledUp)
            {
                _wingsScaleX = wingsScaleX;
                _shimmerProgress = shimmerProgress;
                _leveledUp = leveledUp;
                MarkDirtyRepaint();
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                if (ctx == null) return;
                Rect r = contentRect;
                if (float.IsNaN(r.width) || float.IsNaN(r.height) || r.width < 24f || r.height < 16f)
                    return;

                Painter2D p = ctx.painter2D;
                if (p == null) return;

                float padX = Mathf.Min(ChromePadX, r.width * 0.28f);
                float padY = Mathf.Min(ChromePadY, r.height * 0.24f);
                float badgeLeft = r.xMin + padX;
                float badgeRight = r.xMax - padX;
                float badgeTop = r.yMin + padY;
                float badgeBottom = r.yMax - padY;
                float badgeW = Mathf.Max(20f, badgeRight - badgeLeft);
                float midY = (badgeTop + badgeBottom) * 0.5f;

                Color cyan = new Color(
                    XpGainPopupRules.CyanR / 255f,
                    XpGainPopupRules.CyanG / 255f,
                    XpGainPopupRules.CyanB / 255f,
                    1f);
                Color gold = new Color(
                    XpGainPopupRules.GoldR / 255f,
                    XpGainPopupRules.GoldG / 255f,
                    XpGainPopupRules.GoldB / 255f,
                    1f);

                // 1. Halo circular suave ao lado do icone (ciano sutil ou dourado no Level Up).
                Vector2 auraCenter = ResolveAuraCenter(r, badgeLeft, badgeW, midY);
                float auraRadius = _leveledUp ? 20.5f : 18.5f;
                Color auraFill = _leveledUp
                    ? new Color(gold.r, gold.g, gold.b, 0.26f)
                    : new Color(cyan.r, cyan.g, cyan.b, 0.22f);
                Color auraStroke = _leveledUp
                    ? new Color(gold.r, gold.g, gold.b, 0.58f)
                    : new Color(cyan.r, cyan.g, cyan.b, 0.44f);

                p.fillColor = auraFill;
                p.BeginPath();
                p.Arc(auraCenter, auraRadius, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Fill();

                p.lineCap = LineCap.Round;
                p.lineWidth = _leveledUp ? 1.5f : 1.15f;
                p.strokeColor = auraStroke;
                p.BeginPath();
                p.Arc(auraCenter, auraRadius - 1f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();

                // Arco luminoso discreto superior no halo para dar volume cristalino.
                p.lineWidth = 1.6f;
                p.strokeColor = new Color(1f, 0.99f, 0.94f, _leveledUp ? 0.56f : 0.42f);
                p.BeginPath();
                p.Arc(auraCenter, auraRadius - 1f, Angle.Degrees(215f), Angle.Degrees(325f));
                p.Stroke();

                // 2. Linhas sutis de brilho horizontal acima e abaixo da pilula (sem moldura fechada).
                float lineInset = Mathf.Min(22f, badgeW * 0.22f);
                float outerLineL = badgeLeft + lineInset;
                float outerLineR = badgeRight - lineInset;
                if (outerLineR > outerLineL + 6f)
                {
                    float coreInset = (outerLineR - outerLineL) * 0.22f;
                    Color topGlow = _leveledUp
                        ? new Color(gold.r, gold.g, gold.b, 0.46f)
                        : new Color(cyan.r, cyan.g, cyan.b, 0.34f);
                    Color bottomGlow = _leveledUp
                        ? new Color(gold.r, gold.g, gold.b, 0.38f)
                        : new Color(gold.r, gold.g, gold.b, 0.28f);

                    DrawHorizontalGlow(p, outerLineL, outerLineR, coreInset, badgeTop + 0.5f, topGlow, 1.1f);
                    DrawHorizontalGlow(p, outerLineL, outerLineR, coreInset, badgeBottom - 0.5f, bottomGlow, 1.0f);
                }

                // 3. Asas celestiais afiladas em diamante (esquerda e direita).
                float wingScale = Mathf.Clamp(_wingsScaleX, 0f, 1.3f);
                if (wingScale > 0.02f && padX > 14f)
                {
                    float outerLen = (padX - 6f) * wingScale;
                    float innerLen = outerLen * 0.62f;
                    Color outerCol = _leveledUp
                        ? new Color(gold.r, gold.g, gold.b, 0.90f)
                        : new Color(cyan.r, cyan.g, cyan.b, 0.85f);
                    Color innerCol = _leveledUp
                        ? new Color(1f, 0.95f, 0.72f, 0.96f)
                        : new Color(gold.r, gold.g, gold.b, 0.92f);

                    DrawDiamondWing(p, badgeLeft + 4f, midY, -1f, outerLen, innerLen, outerCol, innerCol);
                    DrawDiamondWing(p, badgeRight - 4f, midY, 1f, outerLen, innerLen, outerCol, innerCol);
                }

                // 4. Brilho diagonal unico estilo cometa percorrendo a pilula durante a entrada.
                if (_shimmerProgress > 0f && _shimmerProgress < 1f && badgeBottom > badgeTop + 8f && badgeW > 40f)
                {
                    float sp = Mathf.Clamp01(_shimmerProgress);
                    float env = Mathf.Sin(sp * Mathf.PI);
                    float startX = badgeLeft + 18f;
                    float endX = badgeRight - 18f;
                    if (endX > startX)
                    {
                        float cx = Mathf.Lerp(startX, endX, sp);
                        float slant = 7.5f;
                        float halfBand = 6.5f;
                        float yTop = badgeTop + 2f;
                        float yBot = badgeBottom - 2f;

                        p.fillColor = new Color(1f, 0.99f, 0.95f, env * (_leveledUp ? 0.34f : 0.25f));
                        p.BeginPath();
                        p.MoveTo(new Vector2(cx - halfBand + slant, yTop));
                        p.LineTo(new Vector2(cx + halfBand + slant, yTop));
                        p.LineTo(new Vector2(cx + halfBand - slant, yBot));
                        p.LineTo(new Vector2(cx - halfBand - slant, yBot));
                        p.ClosePath();
                        p.Fill();

                        p.lineWidth = 1.2f;
                        p.strokeColor = _leveledUp
                            ? new Color(gold.r, gold.g, gold.b, env * 0.60f)
                            : new Color(cyan.r, cyan.g, cyan.b, env * 0.56f);
                        p.BeginPath();
                        p.MoveTo(new Vector2(cx + slant, yTop));
                        p.LineTo(new Vector2(cx - slant, yBot));
                        p.Stroke();
                    }
                }
            }

            private Vector2 ResolveAuraCenter(Rect r, float badgeLeft, float badgeW, float midY)
            {
                if (_iconAnchor != null && panel != null)
                {
                    Rect wb = _iconAnchor.worldBound;
                    if (!float.IsNaN(wb.width) && !float.IsNaN(wb.height) && wb.width > 4f && wb.height > 4f)
                    {
                        Vector2 local = this.WorldToLocal(wb.center);
                        if (!float.IsNaN(local.x) && !float.IsNaN(local.y) && r.Contains(local))
                            return local;
                    }
                }
                return new Vector2(badgeLeft + Mathf.Min(41f, badgeW * 0.32f), midY);
            }

            private static void DrawHorizontalGlow(
                Painter2D p,
                float left,
                float right,
                float coreInset,
                float y,
                Color col,
                float width)
            {
                p.lineCap = LineCap.Round;
                p.lineWidth = width;
                p.strokeColor = col;
                p.BeginPath();
                p.MoveTo(new Vector2(left, y));
                p.LineTo(new Vector2(right, y));
                p.Stroke();

                if (right - coreInset > left + coreInset + 4f)
                {
                    p.lineWidth = Mathf.Max(0.8f, width * 0.85f);
                    p.strokeColor = new Color(col.r, col.g, col.b, Mathf.Min(0.85f, col.a * 1.65f));
                    p.BeginPath();
                    p.MoveTo(new Vector2(left + coreInset, y));
                    p.LineTo(new Vector2(right - coreInset, y));
                    p.Stroke();
                }
            }

            private static void DrawDiamondWing(
                Painter2D p,
                float anchorX,
                float midY,
                float dir,
                float outerLen,
                float innerLen,
                Color outerCol,
                Color innerCol)
            {
                float backX = anchorX - dir * 5f;
                float peakX = anchorX + dir * (outerLen * 0.18f);
                float tipX = anchorX + dir * outerLen;

                // Halo suave de largura expandida por tras da asa principal.
                p.fillColor = new Color(outerCol.r, outerCol.g, outerCol.b, outerCol.a * 0.28f);
                p.BeginPath();
                p.MoveTo(new Vector2(backX, midY));
                p.LineTo(new Vector2(peakX, midY - 3.2f));
                p.LineTo(new Vector2(tipX, midY));
                p.LineTo(new Vector2(peakX, midY + 3.2f));
                p.ClosePath();
                p.Fill();

                // Filamento externo ciano/dourado afilado em diamante.
                p.fillColor = outerCol;
                p.BeginPath();
                p.MoveTo(new Vector2(anchorX - dir * 2f, midY));
                p.LineTo(new Vector2(peakX, midY - 1.6f));
                p.LineTo(new Vector2(tipX, midY));
                p.LineTo(new Vector2(peakX, midY + 1.6f));
                p.ClosePath();
                p.Fill();

                // Agulha interna dourada de alto contraste.
                float innerTipX = anchorX + dir * innerLen;
                float innerPeakX = anchorX + dir * (innerLen * 0.20f);
                p.fillColor = innerCol;
                p.BeginPath();
                p.MoveTo(new Vector2(anchorX - dir * 1f, midY));
                p.LineTo(new Vector2(innerPeakX, midY - 0.9f));
                p.LineTo(new Vector2(innerTipX, midY));
                p.LineTo(new Vector2(innerPeakX, midY + 0.9f));
                p.ClosePath();
                p.Fill();

                // Gema de 4 pontas na ancora da asa.
                float d = 3.2f;
                p.fillColor = innerCol;
                p.BeginPath();
                p.MoveTo(new Vector2(anchorX, midY - d));
                p.LineTo(new Vector2(anchorX + d, midY));
                p.LineTo(new Vector2(anchorX, midY + d));
                p.LineTo(new Vector2(anchorX - d, midY));
                p.ClosePath();
                p.Fill();

                // Centelha discreta acompanhando a ponta da agulha interna.
                float sparkX = anchorX + dir * (innerLen + 6f);
                if (outerLen > innerLen + 8f)
                {
                    p.fillColor = new Color(1f, 0.98f, 0.92f, outerCol.a * 0.85f);
                    p.BeginPath();
                    p.Arc(new Vector2(sparkX, midY), 1.05f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                }
            }
        }

        private static XpGainPopupController _instance;
        private static bool _globalHookAttached;
        private static bool _hasPendingWorldPos;
        private static Vector3 _pendingWorldPos;
        private static float _pendingWorldPosTime;
        private static float _suppressUntilUnscaled = -10f;
        private static float _lastBatchTime = -10f;
        private static CombatUnitState _lastBatchUnit;
        private static Font _cachedCjkFont;
        private static Font _cachedArabicFont;

        private VisualElement _host;
        private VisualElement _attachedRoot;
        private UnityEngine.Object _attachedOwner;
        private StyleSheet _sheet;

        private VisualElement _badge;
        private XpGainCelestialChromeElement _chrome;
        private VisualElement _row;
        private VisualElement _iconWrap;
        private Image _icon;
        private Image _starGlint;
        private Label _amountLbl;
        private Label _unitLbl;
        private VisualElement _metaRow;
        private Label _jpChip;
        private Label _streakChip;
        private Label _levelUpTag;

        private Texture2D _xpIconTex;
        private Texture2D _starGlintTex;

        private XpGainPopupRules.AccumulatorState _state;
        private bool _active;
        private bool _hasWorldAnchor;
        private Vector3 _activeWorldAnchor;
        private float _lastAnchorX;
        private float _lastAnchorY;
        private float _nextHostProbeTime;
        private bool _levelUpClassApplied;
        private GameLanguage? _lastAppliedTypographyLang;

        public static XpGainPopupController Instance => _instance;

        public static int ActivePopupCount => _instance != null && _instance._active ? 1 : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitializeOnLoad()
        {
            EnsureGlobalHook();
            EnsureGlobal();
        }

        public static void EnsureGlobalHook()
        {
            if (_globalHookAttached) return;
            ExperienceSystem.OnExperienceAwarded -= HandleExperienceAwarded;
            ExperienceSystem.OnExperienceAwarded += HandleExperienceAwarded;
            _globalHookAttached = true;
        }

        public static XpGainPopupController EnsureGlobal()
        {
            if (_instance != null) return _instance;

            var existing = FindFirstObjectByType<XpGainPopupController>();
            if (existing != null)
            {
                _instance = existing;
                if (Application.isPlaying)
                    DontDestroyOnLoad(existing.gameObject);
                return _instance;
            }

            if (!Application.isPlaying) return null;

            var go = new GameObject("XpGainPopupController");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<XpGainPopupController>();
            return _instance;
        }

        public static void NotifyKillWorldPosition(Vector3 worldPos)
        {
            _pendingWorldPos = worldPos;
            _pendingWorldPosTime = Time.unscaledTime;
            _hasPendingWorldPos = true;
        }

        public static void SuppressAutoPopup(float seconds = 0.15f)
        {
            if (seconds <= 0f) return;
            _suppressUntilUnscaled = Mathf.Max(_suppressUntilUnscaled, Time.unscaledTime + seconds);
        }

        public static void ShowXpGain(int xpAmount, int jpAmount = 0, Vector3? worldPos = null, bool leveledUp = false)
        {
            if (xpAmount <= 0 || !Application.isPlaying) return;
            EnsureGlobalHook();
            EnsureGlobal()?.PresentInternal(xpAmount, jpAmount, worldPos, leveledUp);
        }

        public void Clear()
        {
            _state = default;
            _active = false;
            _hasWorldAnchor = false;
            _levelUpClassApplied = false;

            if (_badge != null)
            {
                _badge.RemoveFromClassList(BadgeLevelUpClass);
                _badge.style.display = DisplayStyle.None;
                _badge.style.opacity = 0f;
            }
            _chrome?.SetState(0f, -1f, false);
        }

        private static void HandleExperienceAwarded(CombatUnitState unit, int xpAwarded, int jpAwarded, int levelsGained)
        {
            if (unit == null || !unit.IsPlayerTeam || xpAwarded <= 0 || !Application.isPlaying)
                return;

            float now = Time.unscaledTime;
            if (now < _suppressUntilUnscaled)
                return;

            // Deduplica chamadas em loop sobre o esquadrao: exibe apenas 1 popup por abate (valor exato do primeiro heroi/lider).
            if ((now - _lastBatchTime) < XpGainPopupRules.SquadFallbackDedupeSeconds
                && !ReferenceEquals(_lastBatchUnit, unit))
            {
                return;
            }

            _lastBatchTime = now;
            _lastBatchUnit = unit;

            Vector3? worldPos = null;
            if (_hasPendingWorldPos && (now - _pendingWorldPosTime) <= XpGainPopupRules.WorldAnchorTtlSeconds)
            {
                worldPos = _pendingWorldPos;
                _hasPendingWorldPos = false;
            }

            EnsureGlobal()?.PresentInternal(xpAwarded, jpAwarded, worldPos, levelsGained > 0);
        }

        private void Awake()
        {
            if (_instance != null && !ReferenceEquals(_instance, this))
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            EnsureGlobalHook();
            TryAttachHost();
        }

        private void OnDestroy()
        {
            if (_host != null)
            {
                _host.RemoveFromHierarchy();
                _host = null;
            }
            _attachedRoot = null;
            _attachedOwner = null;

            if (ReferenceEquals(_instance, this))
                _instance = null;
        }

        private void Update()
        {
            if (!IsHostAttached())
            {
                if (Time.unscaledTime >= _nextHostProbeTime)
                    TryAttachHost();
            }

            if (!_active) return;

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, MaxFrameDeltaSeconds);
            bool stillAlive = XpGainPopupRules.StepAccumulator(ref _state, dt);
            if (!stillAlive)
            {
                Clear();
                return;
            }

            if (!IsHostAttached() || _badge == null) return;

            ResolveActiveAnchor(out float anchorX, out float anchorY);
            XpGainPopupRules.AnimationSample sample = XpGainPopupRules.EvaluateAnimation(
                _state.Age,
                _state.Duration,
                _state.PulseAge,
                _state.LeveledUp);
            ApplyVisualSample(anchorX, anchorY, sample);
        }

        private void PresentInternal(int xpAmount, int jpAmount, Vector3? worldPos, bool leveledUp)
        {
            if (!XpGainPopupRules.TryAccumulate(ref _state, xpAmount, jpAmount, leveledUp, out bool isFresh))
                return;

            _active = true;

            if (worldPos.HasValue)
            {
                _activeWorldAnchor = worldPos.Value;
                _hasWorldAnchor = true;
            }
            else if (isFresh)
            {
                _hasWorldAnchor = false;
            }

            if (!IsHostAttached())
                TryAttachHost();

            if (_badge == null) return;

            RefreshLabels();

            if (_hasWorldAnchor && TryProjectWorldPos(_activeWorldAnchor, out float px, out float py))
            {
                _lastAnchorX = px;
                _lastAnchorY = py;
            }
            else
            {
                GetPanelDimensions(out float panelW, out float panelH);
                XpGainPopupRules.AnchorPoint def = XpGainPopupRules.ComputeDefaultScreenAnchor(panelW, panelH);
                _lastAnchorX = def.X;
                _lastAnchorY = def.Y;
            }

            _badge.style.display = DisplayStyle.Flex;
            _host?.BringToFront();

            XpGainPopupRules.AnimationSample sample = XpGainPopupRules.EvaluateAnimation(
                _state.Age,
                _state.Duration,
                _state.PulseAge,
                _state.LeveledUp);
            ApplyVisualSample(_lastAnchorX, _lastAnchorY, sample);
        }

        private void RefreshLabels()
        {
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            ApplyTypographyForLanguage(lang);

            if (_amountLbl != null)
                _amountLbl.text = XpGainPopupRules.FormatXpAmount(_state.TotalXp);
            if (_unitLbl != null)
                _unitLbl.text = "XP";

            bool hasJp = _state.TotalJp > 0;
            if (_jpChip != null)
            {
                if (hasJp)
                {
                    _jpChip.text = XpGainPopupRules.FormatJpText(_state.TotalJp);
                    _jpChip.style.display = DisplayStyle.Flex;
                }
                else
                {
                    _jpChip.style.display = DisplayStyle.None;
                }
            }

            bool hasStreak = _state.KillCount > 1;
            if (_streakChip != null)
            {
                if (hasStreak)
                {
                    _streakChip.text = XpGainPopupRules.FormatStreakBadge(_state.KillCount);
                    _streakChip.style.display = DisplayStyle.Flex;
                }
                else
                {
                    _streakChip.style.display = DisplayStyle.None;
                }
            }

            if (_levelUpTag != null)
            {
                if (_state.LeveledUp)
                {
                    _levelUpTag.text = ResolveLevelUpTag(lang);
                    _levelUpTag.style.display = DisplayStyle.Flex;
                }
                else
                {
                    _levelUpTag.style.display = DisplayStyle.None;
                }
            }

            if (_metaRow != null)
                _metaRow.style.display = (hasJp || hasStreak || _state.LeveledUp) ? DisplayStyle.Flex : DisplayStyle.None;

            if (_badge != null && _state.LeveledUp != _levelUpClassApplied)
            {
                _levelUpClassApplied = _state.LeveledUp;
                if (_state.LeveledUp)
                    _badge.AddToClassList(BadgeLevelUpClass);
                else
                    _badge.RemoveFromClassList(BadgeLevelUpClass);
            }
        }

        private void ApplyVisualSample(float anchorX, float anchorY, XpGainPopupRules.AnimationSample sample)
        {
            if (_badge == null) return;

            _badge.style.left = anchorX;
            _badge.style.top = anchorY + sample.TranslateY;
            _badge.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50), 0f);
            _badge.style.scale = new Scale(new Vector3(sample.Scale, sample.Scale, 1f));
            _badge.style.opacity = sample.Opacity;

            if (_starGlint != null)
            {
                _starGlint.style.scale = new Scale(new Vector3(sample.StarScale, sample.StarScale, 1f));
                _starGlint.style.rotate = new Rotate(Angle.Degrees(sample.StarAngleDeg));
            }

            _chrome?.SetState(sample.WingsScaleX, sample.ShimmerProgress, _state.LeveledUp);
        }

        private void ResolveActiveAnchor(out float anchorX, out float anchorY)
        {
            if (_hasWorldAnchor)
            {
                if (TryProjectWorldPos(_activeWorldAnchor, out float px, out float py))
                {
                    _lastAnchorX = px;
                    _lastAnchorY = py;
                }
                anchorX = _lastAnchorX;
                anchorY = _lastAnchorY;
                return;
            }

            GetPanelDimensions(out float panelW, out float panelH);
            XpGainPopupRules.AnchorPoint def = XpGainPopupRules.ComputeDefaultScreenAnchor(panelW, panelH);
            _lastAnchorX = def.X;
            _lastAnchorY = def.Y;
            anchorX = def.X;
            anchorY = def.Y;
        }

        private bool TryProjectWorldPos(Vector3 worldPos, out float x, out float y)
        {
            x = 0f;
            y = 0f;
            Camera cam = Camera.main != null ? Camera.main : Camera.current;
            if (cam == null) return false;

            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0.1f) return false;

            GetPanelDimensions(out float panelW, out float panelH);
            Vector2 panelPos;
            if (_host != null && _host.panel != null)
            {
                Vector2 screenTopLeft = new Vector2(sp.x, Screen.height - sp.y);
                panelPos = RuntimePanelUtils.ScreenToPanel(_host.panel, screenTopLeft);
            }
            else
            {
                float sw = Mathf.Max(1f, Screen.width);
                float sh = Mathf.Max(1f, Screen.height);
                panelPos = new Vector2(sp.x / sw * panelW, (1f - sp.y / sh) * panelH);
            }

            XpGainPopupRules.AnchorPoint clamped = XpGainPopupRules.ClampSafeAnchor(panelPos.x, panelPos.y, panelW, panelH);
            x = clamped.X;
            y = clamped.Y;
            return true;
        }

        private void GetPanelDimensions(out float panelW, out float panelH)
        {
            panelW = (_host != null && !float.IsNaN(_host.resolvedStyle.width) && _host.resolvedStyle.width > 1f)
                ? _host.resolvedStyle.width
                : Screen.width;
            panelH = (_host != null && !float.IsNaN(_host.resolvedStyle.height) && _host.resolvedStyle.height > 1f)
                ? _host.resolvedStyle.height
                : Screen.height;
            if (panelW <= 1f) panelW = 1920f;
            if (panelH <= 1f) panelH = 1080f;
        }

        private bool IsHostAttached()
        {
            return _host != null
                && _host.parent != null
                && _attachedRoot != null
                && _attachedOwner != null
                && ReferenceEquals(_host.parent, _attachedRoot);
        }

        private void TryAttachHost()
        {
            _nextHostProbeTime = Time.unscaledTime + HostReprobeIntervalSeconds;

            VisualElement targetRoot = null;
            UnityEngine.Object targetOwner = null;

            UIThemeAndPanelManager uiMgr = FindFirstObjectByType<UIThemeAndPanelManager>();
            if (uiMgr != null)
            {
                uiMgr.EnsureInitialized();
                if (uiMgr.Root != null)
                {
                    targetRoot = uiMgr.Root;
                    targetOwner = uiMgr;
                }
            }

            if (targetRoot == null)
            {
                UIDocument[] docs = FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                float bestOrder = float.NegativeInfinity;
                for (int i = 0; i < docs.Length; i++)
                {
                    UIDocument doc = docs[i];
                    if (doc == null || !doc.isActiveAndEnabled || doc.rootVisualElement == null)
                        continue;

                    float order = doc.panelSettings != null ? doc.panelSettings.sortingOrder : 0f;
                    if (targetRoot == null || order >= bestOrder)
                    {
                        bestOrder = order;
                        targetRoot = doc.rootVisualElement;
                        targetOwner = doc;
                    }
                }
            }

            if (targetRoot == null) return;

            EnsureTreeBuilt();

            if (_host.parent != null && !ReferenceEquals(_host.parent, targetRoot))
                _host.RemoveFromHierarchy();

            if (!ReferenceEquals(_host.parent, targetRoot))
                targetRoot.Add(_host);

            _attachedRoot = targetRoot;
            _attachedOwner = targetOwner;
            _host.BringToFront();

            if (_active && _badge != null)
            {
                RefreshLabels();
                _badge.style.display = DisplayStyle.Flex;
            }
        }

        private void EnsureTreeBuilt()
        {
            if (_host != null) return;

            _host = new VisualElement { name = HostElementName };
            ConfigureOverlayElement(_host);

            _sheet = Resources.Load<StyleSheet>(XpGainPopupRules.StyleSheetResourcePath);
            if (_sheet != null)
                _host.styleSheets.Add(_sheet);

            _badge = new VisualElement { name = BadgeElementName };
            ConfigureOverlayElement(_badge);
            _badge.AddToClassList("xgp-badge");
            _badge.style.display = DisplayStyle.None;
            _badge.style.opacity = 0f;

            _row = new VisualElement { name = "XpGainPopupRow" };
            ConfigureOverlayElement(_row);
            _row.AddToClassList("xgp-row");

            _iconWrap = new VisualElement { name = "XpGainPopupIconWrap" };
            ConfigureOverlayElement(_iconWrap);
            _iconWrap.AddToClassList("xgp-icon-wrap");

            _xpIconTex = LoadTexture(XpGainPopupRules.IconResourcePath);
            _icon = new Image
            {
                name = "XpGainPopupIcon",
                image = _xpIconTex,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            ConfigureOverlayElement(_icon);
            _icon.AddToClassList("xgp-icon");
            _iconWrap.Add(_icon);

            _starGlintTex = LoadTexture(XpGainPopupRules.StarGlintResourcePath);
            _starGlint = new Image
            {
                name = "XpGainPopupStarGlint",
                image = _starGlintTex,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            ConfigureOverlayElement(_starGlint);
            _starGlint.AddToClassList("xgp-star-glint");
            _iconWrap.Add(_starGlint);

            _amountLbl = new Label { name = "XpGainPopupAmount" };
            ConfigureOverlayElement(_amountLbl);
            _amountLbl.AddToClassList("xgp-amount");

            _unitLbl = new Label("XP") { name = "XpGainPopupUnit" };
            ConfigureOverlayElement(_unitLbl);
            _unitLbl.AddToClassList("xgp-unit");

            _row.Add(_iconWrap);
            _row.Add(_amountLbl);
            _row.Add(_unitLbl);

            _metaRow = new VisualElement { name = "XpGainPopupMetaRow" };
            ConfigureOverlayElement(_metaRow);
            _metaRow.AddToClassList("xgp-meta-row");

            _jpChip = new Label { name = "XpGainPopupJpChip" };
            ConfigureOverlayElement(_jpChip);
            _jpChip.AddToClassList("xgp-jp-chip");
            _jpChip.style.display = DisplayStyle.None;

            _streakChip = new Label { name = "XpGainPopupStreakChip" };
            ConfigureOverlayElement(_streakChip);
            _streakChip.AddToClassList("xgp-streak-chip");
            _streakChip.style.display = DisplayStyle.None;

            _levelUpTag = new Label { name = "XpGainPopupLevelUpTag" };
            ConfigureOverlayElement(_levelUpTag);
            _levelUpTag.AddToClassList("xgp-levelup-tag");
            _levelUpTag.style.display = DisplayStyle.None;

            _metaRow.Add(_jpChip);
            _metaRow.Add(_streakChip);
            _metaRow.Add(_levelUpTag);

            _chrome = new XpGainCelestialChromeElement(_iconWrap) { name = "XpGainPopupChrome" };

            // Camada Painter2D adicionada primeiro para ficar atras do icone e da tipografia.
            _badge.Add(_chrome);
            _badge.Add(_row);
            _badge.Add(_metaRow);
            _host.Add(_badge);
            ApplyTypographyForLanguage(GameSettingsManager.CurrentLanguage);
        }

        private static void ConfigureOverlayElement(VisualElement el)
        {
            el.pickingMode = PickingMode.Ignore;
            el.AddToClassList(SolidTextBackdrop.SkipClass);
            el.AddToClassList(CosmicThemeApplier.SkipClass);
        }

        private static Texture2D LoadTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) return tex;
            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            return sprite != null ? sprite.texture : null;
        }

        private void ApplyTypographyForLanguage(GameLanguage lang)
        {
            if (_host == null) return;
            if (_lastAppliedTypographyLang.HasValue && _lastAppliedTypographyLang.Value == lang)
                return;
            _lastAppliedTypographyLang = lang;

            bool needsFallback = lang == GameLanguage.CH || lang == GameLanguage.AR;
            bool isArabic = lang == GameLanguage.AR;
            Font fallbackFont = needsFallback ? GetOrCreateOsFallbackFont(lang) : null;

            ApplyTypographyToLabel(_amountLbl, needsFallback, isArabic, fallbackFont);
            ApplyTypographyToLabel(_unitLbl, needsFallback, isArabic, fallbackFont);
            ApplyTypographyToLabel(_jpChip, needsFallback, isArabic, fallbackFont);
            ApplyTypographyToLabel(_streakChip, needsFallback, isArabic, fallbackFont);
            ApplyTypographyToLabel(_levelUpTag, needsFallback, isArabic, fallbackFont);
        }

        private static void ApplyTypographyToLabel(Label lbl, bool needsFallback, bool isArabic, Font fallbackFont)
        {
            if (lbl == null) return;
            lbl.userData = PreLocalizedText.Marker;
            if (needsFallback)
            {
                if (fallbackFont != null)
                {
                    lbl.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(fallbackFont));
                    lbl.style.unityFont = new StyleFont(fallbackFont);
                }
                else
                {
                    lbl.style.unityFontDefinition = new StyleFontDefinition(StyleKeyword.Null);
                    lbl.style.unityFont = new StyleFont(StyleKeyword.Null);
                }
                lbl.style.letterSpacing = isArabic ? 0f : 0.4f;
            }
            else
            {
                lbl.style.unityFontDefinition = new StyleFontDefinition(StyleKeyword.Null);
                lbl.style.unityFont = new StyleFont(StyleKeyword.Null);
                lbl.style.letterSpacing = new StyleLength(StyleKeyword.Null);
            }
        }

        private static Font GetOrCreateOsFallbackFont(GameLanguage lang)
        {
            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkFont == null)
                    _cachedCjkFont = TryCreateOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" });
                return _cachedCjkFont;
            }
            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicFont == null)
                    _cachedArabicFont = TryCreateOsFont(new[] { "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "DejaVu Sans" });
                return _cachedArabicFont;
            }
            return null;
        }

        private static Font TryCreateOsFont(string[] candidates)
        {
            try
            {
                Font font = Font.CreateDynamicFontFromOSFont(candidates, 16);
                if (font != null)
                    return font;
            }
            catch
            {
                // Sem fonte de sistema disponivel (ex.: runner headless); StyleKeyword.Null faz fallback.
            }
            return null;
        }

        private static string ResolveLevelUpTag(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "SUBIU DE N\u00CDVEL";
                case GameLanguage.FR:
                    return "NIVEAU SUP\u00C9RIEUR";
                case GameLanguage.AL:
                    return "STUFE ERH\u00D6HT";
                case GameLanguage.CH:
                    return "等级提升";
                case GameLanguage.AR:
                    return "ارتقاء في المستوى";
                default:
                    return "LEVEL UP";
            }
        }
    }
}
