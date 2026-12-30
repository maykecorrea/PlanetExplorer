using System;
using PlanetDiscover.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Next-Gen procedural UI Toolkit overlay for autonomous enemy ship boss casts and AI RWR threat locks.
    /// Zero clickable buttons, zero bloated bitmaps, zero Unicode emojis/tofu glyphs.
    /// Uses Painter2D vector graphics (chamfered castbar ticks, scrolling caution chevrons, pulsing danger
    /// radial ring) combined with live-tinted mask_ui_rwr_lock_chevron.png via unityBackgroundImageTintColor.
    /// Supports both standalone MonoBehaviour operation (runtime UIDocument + PanelSettings) and embedded
    /// mounting via Mount(VisualElement, SpaceFlightWorld3DController) + Sync(float).
    /// </summary>
    public sealed class SpaceEnemyShipSkillUxOverlay : MonoBehaviour
    {
        private const string StylesheetResourcePath = "UI/SpaceEnemyShipSkillUx";
        private const string DefaultPanelSettingsResource = "UI/RuntimePanelSettings";
        private const string DefaultRuntimeThemeResource = "UI/UnityDefaultRuntimeTheme";
        private const string RwrChevronMaskResourcePath = "Textures/VFX/NextGen/mask_ui_rwr_lock_chevron";

        private const int StandaloneSortingOrder = 255;
        private const float RepaintIntervalSec = 1f / 30f;
        private const float FadeOutTailSec = 0.28f;
        private const float UrgencyThreshold01 = 0.75f;
        private const float BossBarLookupRetrySec = 2.0f;

        private const float DefaultTopOffset1080 = 96f;
        private const float DefaultTopOffset720 = 84f;
        private const float BossBarGap = 8f;
        private const float ReticleHalfHeightFallback = 42f;
        private const float ReticleSafetyMargin = 28f;
        private const float CompactWidthThreshold = 1380f;
        private const float CompactHeightThreshold = 820f;

        // Shared palette harmonized with CosmicTheme & SpaceMonsterSkillUx
        private static readonly Color ObsidianFill = new Color(0.020f, 0.031f, 0.055f, 0.90f);
        private static readonly Color RwrObsidianFill = new Color(0.110f, 0.020f, 0.040f, 0.90f);
        private static readonly Color TrackDarkFill = new Color(0.012f, 0.016f, 0.028f, 0.94f);
        private static readonly Color RimCyan = new Color(0.00f, 0.88f, 1.00f, 0.78f);
        private static readonly Color RimGold = new Color(1.00f, 0.827f, 0.420f, 0.92f);
        private static readonly Color RimEmber = new Color(1.00f, 0.478f, 0.239f, 0.95f);
        private static readonly Color RimCrimson = new Color(1.00f, 0.231f, 0.361f, 0.98f);
        private static readonly Color HotHighlight = new Color(1.00f, 0.84f, 0.88f, 0.96f);

        private sealed class EnemyCastbarVectorCanvas : VisualElement
        {
            public float Progress01;
            public float TimeSec;
            public float Alpha = 1f;
            public float AccentPhase;
            public bool IsUrgent;
            public bool IsCompact;

            private readonly Vector2[] _polyA = new Vector2[8];
            private readonly Vector2[] _polyB = new Vector2[8];
            private readonly Vector2[] _polyC = new Vector2[8];

            public EnemyCastbarVectorCanvas()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += OnGenerateVisualContent;
            }

            public void DetachPainter()
            {
                generateVisualContent -= OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                float w = contentRect.width;
                float h = contentRect.height;
                float a = Mathf.Clamp01(Alpha);
                if (w < 80f || h < 28f || a <= 0.01f) return;

                var p = ctx.painter2D;
                float ch = IsCompact ? 9f : 11f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(TimeSec * (IsUrgent ? 14f : 5.5f));
                Color accent = IsUrgent
                    ? Color.Lerp(RimCrimson, HotHighlight, pulse * 0.38f)
                    : Color.Lerp(RimCyan, RimGold, Mathf.Clamp01(AccentPhase));

                // 1) Chamfered obsidian chassis
                p.fillColor = WithAlpha(ObsidianFill, ObsidianFill.a * a);
                BuildChamferRectPath(p, 1f, 1f, w - 2f, h - 2f, ch);
                p.Fill();

                // Subtle upper sheen band inside chassis
                p.fillColor = new Color(accent.r, accent.g, accent.b, a * (IsUrgent ? 0.14f : 0.08f));
                p.BeginPath();
                p.MoveTo(new Vector2(ch + 1f, 2f));
                p.LineTo(new Vector2(w - ch - 1f, 2f));
                p.LineTo(new Vector2(w - 4f, h * 0.34f));
                p.LineTo(new Vector2(4f, h * 0.34f));
                p.ClosePath();
                p.Fill();

                // Outer bevel stroke
                p.lineCap = LineCap.Butt;
                p.lineJoin = LineJoin.Miter;
                p.lineWidth = IsUrgent ? 1.8f : 1.3f;
                p.strokeColor = WithAlpha(accent, (IsUrgent ? 0.90f : 0.62f) * a);
                BuildChamferRectPath(p, 1f, 1f, w - 2f, h - 2f, ch);
                p.Stroke();

                // Tactical corner L-brackets (outer accent framing)
                float br = IsCompact ? 9f : 12f;
                p.lineWidth = IsUrgent ? 2.4f : 2.0f;
                p.strokeColor = WithAlpha(accent, (0.85f + 0.15f * pulse) * a);
                DrawCornerBracket(p, 0f, ch, 0f, 0f, ch + br, 0f);
                DrawCornerBracket(p, w - ch - br, 0f, w, 0f, w, ch);
                DrawCornerBracket(p, w, h - ch - br, w, h, w - ch - br, h);
                DrawCornerBracket(p, ch + br, h, 0f, h, 0f, h - ch);

                // Left accent rail behind the radial ring gauge
                float railX = IsCompact ? 5.5f : 6.5f;
                p.lineWidth = 2.5f;
                p.strokeColor = WithAlpha(accent, 0.90f * a);
                p.BeginPath();
                p.MoveTo(new Vector2(railX, ch + 3f));
                p.LineTo(new Vector2(railX, h - ch - 3f));
                p.Stroke();

                // 2) Chamfered progress bar track (aligned to .esx-cast-body / .esx-cast-track-slot)
                float trackLeft = IsCompact ? 60f : 70f;
                float trackRight = w - (IsCompact ? 12f : 16f);
                float trackW = trackRight - trackLeft;
                float trackH = IsCompact ? 11f : 13f;
                float trackTop = h - (IsCompact ? 9f : 11f) - trackH;
                float trackCh = IsCompact ? 3.5f : 4.5f;
                if (trackW < 40f) return;

                p.fillColor = WithAlpha(TrackDarkFill, TrackDarkFill.a * a);
                BuildChamferRectPath(p, trackLeft, trackTop, trackW, trackH, trackCh);
                p.Fill();

                // Unfilled danger-zone warning chevrons (75%..100%)
                float dangerStart = trackLeft + trackW * UrgencyThreshold01;
                float scrollSpeed = IsUrgent ? 62f : 28f;
                float scrollPx = Mathf.Repeat(TimeSec * scrollSpeed, 18f);
                DrawClippedChevrons(
                    p,
                    trackLeft, trackRight, trackTop, trackH,
                    dangerStart, trackRight,
                    scrollPx * 0.6f, 18f, 6.5f,
                    new Color(RimCrimson.r, RimCrimson.g, RimCrimson.b, a * (IsUrgent ? 0.30f : 0.16f)));

                // 3) Active chamfered fill + scrolling caution chevrons
                float prog = Mathf.Clamp01(Progress01);
                float fillW = trackW * prog;
                if (fillW > 2f)
                {
                    float fillRight = trackLeft + fillW;
                    Color fillBase = EvaluateCastFillColor(prog, pulse);
                    p.fillColor = WithAlpha(fillBase, 0.88f * a);
                    BuildChamferRectPath(p, trackLeft, trackTop, fillW, trackH, Mathf.Min(trackCh, fillW * 0.45f));
                    p.Fill();

                    // Scrolling diagonal caution chevrons inside active fill
                    Color chevronCol = IsUrgent
                        ? new Color(1.00f, 0.92f, 0.94f, a * (0.34f + 0.14f * pulse))
                        : new Color(0.05f, 0.08f, 0.14f, a * 0.28f);
                    DrawClippedChevrons(
                        p,
                        trackLeft, trackRight, trackTop, trackH,
                        trackLeft, fillRight,
                        scrollPx, 16f, 6f,
                        chevronCol);

                    // Top specular highlight along filled bar
                    float hiLeft = trackLeft + Mathf.Min(trackCh, fillW * 0.45f);
                    float hiRight = Mathf.Max(hiLeft, fillRight - 1f);
                    p.lineWidth = 1.4f;
                    p.strokeColor = new Color(1f, 0.97f, 0.92f, a * 0.62f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(hiLeft, trackTop + 1.2f));
                    p.LineTo(new Vector2(hiRight, trackTop + 1.2f));
                    p.Stroke();

                    // Leading-edge vertical diamond cursor
                    float tipX = Mathf.Clamp(fillRight, trackLeft + 2f, trackRight - 1f);
                    float midY = trackTop + trackH * 0.5f;
                    p.lineWidth = 2.0f;
                    p.strokeColor = WithAlpha(HotHighlight, 0.96f * a);
                    p.BeginPath();
                    p.MoveTo(new Vector2(tipX, trackTop - 2.5f));
                    p.LineTo(new Vector2(tipX, trackTop + trackH + 2.5f));
                    p.Stroke();

                    p.fillColor = WithAlpha(HotHighlight, 0.96f * a);
                    DrawDiamond(p, tipX, midY, IsCompact ? 3.2f : 3.8f);
                    p.Fill();
                }

                // 4) Tactical castbar track outline + 10% minor / 25% major ticks
                p.lineWidth = 1.0f;
                p.strokeColor = WithAlpha(accent, 0.52f * a);
                BuildChamferRectPath(p, trackLeft, trackTop, trackW, trackH, trackCh);
                p.Stroke();

                const int tickCount = 10;
                for (int i = 1; i < tickCount; i++)
                {
                    float frac = i / (float)tickCount;
                    float tx = trackLeft + trackW * frac;
                    bool isDangerTick = i == 7 || i == 8;
                    bool isMajor = (i == 5);
                    float tickTop = (isMajor || isDangerTick) ? (trackTop - 2.0f) : (trackTop + 1.0f);
                    float tickBot = (isMajor || isDangerTick) ? (trackTop + trackH + 2.0f) : (trackTop + trackH - 1.0f);

                    p.lineWidth = (i == 5) ? 1.5f : 1.0f;
                    if (frac >= UrgencyThreshold01 - 0.01f)
                        p.strokeColor = new Color(RimCrimson.r, RimCrimson.g, RimCrimson.b, a * (IsUrgent ? 0.95f : 0.72f));
                    else if (isMajor)
                        p.strokeColor = new Color(1f, 1f, 1f, a * 0.58f);
                    else
                        p.strokeColor = new Color(0.86f, 0.94f, 1f, a * 0.30f);

                    p.BeginPath();
                    p.MoveTo(new Vector2(tx, tickTop));
                    p.LineTo(new Vector2(tx, tickBot));
                    p.Stroke();
                }

                // Exact 75% DANGER threshold marker tick
                float dX = trackLeft + trackW * UrgencyThreshold01;
                p.lineWidth = 1.6f;
                p.strokeColor = new Color(RimCrimson.r, RimCrimson.g, RimCrimson.b, a * (0.82f + 0.18f * pulse));
                p.BeginPath();
                p.MoveTo(new Vector2(dX, trackTop - 3.0f));
                p.LineTo(new Vector2(dX, trackTop + trackH + 3.0f));
                p.Stroke();
            }

            private void DrawClippedChevrons(
                Painter2D p,
                float trackLeft,
                float trackRight,
                float trackTop,
                float trackH,
                float clipLeft,
                float clipRight,
                float scrollOffset,
                float spacing,
                float stripeWidth,
                Color col)
            {
                if (clipRight <= clipLeft + 1f) return;
                float skew = trackH * 0.65f;
                float startX = clipLeft - spacing - skew + scrollOffset;
                float endX = clipRight + spacing;

                p.fillColor = col;
                for (float bx = startX; bx < endX; bx += spacing)
                {
                    _polyA[0] = new Vector2(bx, trackTop + trackH);
                    _polyA[1] = new Vector2(bx + stripeWidth, trackTop + trackH);
                    _polyA[2] = new Vector2(bx + skew + stripeWidth, trackTop);
                    _polyA[3] = new Vector2(bx + skew, trackTop);

                    int n = ClipPolyX(_polyA, 4, Mathf.Max(clipLeft, trackLeft), true, _polyB);
                    if (n < 3) continue;
                    n = ClipPolyX(_polyB, n, Mathf.Min(clipRight, trackRight), false, _polyC);
                    if (n < 3) continue;

                    p.BeginPath();
                    p.MoveTo(_polyC[0]);
                    for (int k = 1; k < n; k++)
                        p.LineTo(_polyC[k]);
                    p.ClosePath();
                    p.Fill();
                }
            }

            private static int ClipPolyX(Vector2[] src, int count, float xBound, bool keepGte, Vector2[] dst)
            {
                int outCount = 0;
                int cap = dst.Length;
                for (int i = 0; i < count; i++)
                {
                    Vector2 cur = src[i];
                    Vector2 prev = src[(i + count - 1) % count];
                    bool curIn = keepGte ? (cur.x >= xBound) : (cur.x <= xBound);
                    bool prevIn = keepGte ? (prev.x >= xBound) : (prev.x <= xBound);

                    if (curIn != prevIn)
                    {
                        float dx = cur.x - prev.x;
                        float t = Mathf.Abs(dx) > 0.0001f ? Mathf.Clamp01((xBound - prev.x) / dx) : 0f;
                        if (outCount < cap)
                            dst[outCount++] = new Vector2(xBound, prev.y + (cur.y - prev.y) * t);
                    }
                    if (curIn && outCount < cap)
                        dst[outCount++] = cur;
                }
                return outCount;
            }
        }

        private sealed class DangerRadialRingCanvas : VisualElement
        {
            public float Progress01;
            public float TimeSec;
            public float Alpha = 1f;
            public bool IsUrgent;
            public bool DrawFallbackGlyph;

            public DangerRadialRingCanvas()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += OnGenerateVisualContent;
            }

            public void DetachPainter()
            {
                generateVisualContent -= OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                float w = contentRect.width;
                float h = contentRect.height;
                float a = Mathf.Clamp01(Alpha);
                if (w < 16f || h < 16f || a <= 0.01f) return;

                var p = ctx.painter2D;
                Vector2 c = new Vector2(w * 0.5f, h * 0.5f);
                float baseR = Mathf.Min(w, h) * 0.42f;
                float pulseSpeed = IsUrgent ? 3.2f : 1.5f;
                float pulseWave = Mathf.Repeat(TimeSec * pulseSpeed, 1f);
                float breath = 0.5f + 0.5f * Mathf.Sin(TimeSec * (IsUrgent ? 14f : 5.5f));
                Color mainCol = IsUrgent
                    ? Color.Lerp(RimCrimson, HotHighlight, breath * 0.35f)
                    : Color.Lerp(RimGold, RimEmber, Mathf.Clamp01(Progress01));

                // Expanding pulsing danger radial wave ring
                float waveR = baseR * (0.86f + pulseWave * 0.42f);
                float waveAlpha = (1f - pulseWave) * (IsUrgent ? 0.68f : 0.38f) * a;
                p.lineWidth = IsUrgent ? 2.0f : 1.4f;
                p.strokeColor = WithAlpha(mainCol, waveAlpha);
                p.BeginPath();
                p.Arc(c, waveR, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                // Dark inner disc background
                p.fillColor = WithAlpha(TrackDarkFill, 0.88f * a);
                p.BeginPath();
                p.Arc(c, baseR * 0.88f, 0f, 360f);
                p.ClosePath();
                p.Fill();

                // Spinning outer segmented ticks
                p.lineCap = LineCap.Butt;
                p.lineWidth = 1.4f;
                p.strokeColor = WithAlpha(mainCol, 0.45f * a);
                float rotBase = TimeSec * (IsUrgent ? 95f : 38f);
                for (int i = 0; i < 4; i++)
                {
                    float startDeg = Mathf.Repeat(rotBase + i * 90f, 360f);
                    p.BeginPath();
                    p.Arc(c, baseR + 1.5f, startDeg, startDeg + 42f, ArcDirection.Clockwise);
                    p.Stroke();
                }

                // Track ring
                p.lineWidth = 2.6f;
                p.strokeColor = new Color(1f, 1f, 1f, 0.14f * a);
                p.BeginPath();
                p.Arc(c, baseR * 0.82f, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                // Live progress sweep arc
                float sweep = Mathf.Clamp01(Progress01) * 359.5f;
                if (sweep > 1f)
                {
                    p.lineCap = LineCap.Round;
                    p.lineWidth = 3.0f;
                    p.strokeColor = WithAlpha(mainCol, 0.96f * a);
                    p.BeginPath();
                    p.Arc(c, baseR * 0.82f, -90f, -90f + sweep, ArcDirection.Clockwise);
                    p.Stroke();
                }

                // Cardinal crosshair ticks inside ring
                p.lineCap = LineCap.Butt;
                p.lineWidth = 1.1f;
                p.strokeColor = WithAlpha(mainCol, 0.50f * a);
                for (int k = 0; k < 4; k++)
                {
                    float rad = k * Mathf.PI * 0.5f;
                    Vector2 p0 = new Vector2(c.x + Mathf.Cos(rad) * (baseR * 0.56f), c.y + Mathf.Sin(rad) * (baseR * 0.56f));
                    Vector2 p1 = new Vector2(c.x + Mathf.Cos(rad) * (baseR * 0.72f), c.y + Mathf.Sin(rad) * (baseR * 0.72f));
                    p.BeginPath();
                    p.MoveTo(p0);
                    p.LineTo(p1);
                    p.Stroke();
                }

                if (DrawFallbackGlyph)
                {
                    p.lineWidth = 1.8f;
                    p.strokeColor = WithAlpha(mainCol, 0.92f * a);
                    DrawDiamond(p, c.x, c.y, baseR * 0.34f);
                    p.Stroke();
                }
            }
        }

        private sealed class RwrThreatPanelCanvas : VisualElement
        {
            public float TimeSec;
            public float Alpha = 1f;
            public bool IsCompact;

            public RwrThreatPanelCanvas()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += OnGenerateVisualContent;
            }

            public void DetachPainter()
            {
                generateVisualContent -= OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                float w = contentRect.width;
                float h = contentRect.height;
                float a = Mathf.Clamp01(Alpha);
                if (w < 60f || h < 18f || a <= 0.01f) return;

                var p = ctx.painter2D;
                float ch = IsCompact ? 6f : 7.5f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(TimeSec * 12f);
                Color rim = Color.Lerp(RimCrimson, RimGold, pulse * 0.25f);

                p.fillColor = WithAlpha(RwrObsidianFill, RwrObsidianFill.a * a);
                BuildChamferRectPath(p, 1f, 1f, w - 2f, h - 2f, ch);
                p.Fill();

                // Animated hazard sweep bar across bottom rim
                float sweepFrac = Mathf.Repeat(TimeSec * 1.1f, 1f);
                float sx0 = Mathf.Lerp(ch, w - ch - 46f, sweepFrac);
                p.lineWidth = 2.0f;
                p.strokeColor = WithAlpha(HotHighlight, (0.55f + 0.30f * pulse) * a);
                p.BeginPath();
                p.MoveTo(new Vector2(sx0, h - 2.0f));
                p.LineTo(new Vector2(Mathf.Min(w - ch, sx0 + 46f), h - 2.0f));
                p.Stroke();

                // Outer chamfered rim
                p.lineCap = LineCap.Butt;
                p.lineJoin = LineJoin.Miter;
                p.lineWidth = 1.5f;
                p.strokeColor = WithAlpha(rim, (0.80f + 0.20f * pulse) * a);
                BuildChamferRectPath(p, 1f, 1f, w - 2f, h - 2f, ch);
                p.Stroke();
            }
        }

        private sealed class RwrRingIconCanvas : VisualElement
        {
            public float TimeSec;
            public float Alpha = 1f;
            public bool DrawFallbackChevron;

            public RwrRingIconCanvas()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += OnGenerateVisualContent;
            }

            public void DetachPainter()
            {
                generateVisualContent -= OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                float w = contentRect.width;
                float h = contentRect.height;
                float a = Mathf.Clamp01(Alpha);
                if (w < 12f || h < 12f || a <= 0.01f) return;

                var p = ctx.painter2D;
                Vector2 c = new Vector2(w * 0.5f, h * 0.5f);
                float r = Mathf.Min(w, h) * 0.44f;
                float pulse = Mathf.Repeat(TimeSec * 2.4f, 1f);

                // Pulsing concentric danger ring
                p.lineWidth = 1.4f;
                p.strokeColor = WithAlpha(RimCrimson, (1f - pulse) * 0.85f * a);
                p.BeginPath();
                p.Arc(c, r * (0.72f + pulse * 0.46f), 0f, 360f);
                p.ClosePath();
                p.Stroke();

                // Inner steady ring
                p.lineWidth = 1.2f;
                p.strokeColor = WithAlpha(RimCrimson, 0.72f * a);
                p.BeginPath();
                p.Arc(c, r * 0.82f, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                if (DrawFallbackChevron)
                {
                    p.lineWidth = 1.8f;
                    p.strokeColor = WithAlpha(HotHighlight, 0.95f * a);
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - r * 0.34f, c.y + r * 0.14f));
                    p.LineTo(new Vector2(c.x, c.y - r * 0.24f));
                    p.LineTo(new Vector2(c.x + r * 0.34f, c.y + r * 0.14f));
                    p.Stroke();
                }
            }
        }

        private SpaceFlightWorld3DController _flightCtrl;
        private bool _isMountedExternally;
        private bool _settingsSubscribed;
        private bool _disposed;
        private bool _isPt;

        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDoc;
        private PanelSettings _runtimePanelSettings;

        private VisualElement _root;
        private VisualElement _topStack;
        private VisualElement _castCard;
        private EnemyCastbarVectorCanvas _castVectorBg;
        private DangerRadialRingCanvas _dangerRingCanvas;
        private VisualElement _radialChevronMask;
        private Label _castKickerLbl;
        private Label _castTitleLbl;
        private Label _castTimerLbl;

        private VisualElement _rwrRow;
        private VisualElement _rwrLeftChevron;
        private VisualElement _rwrRightChevron;
        private RwrThreatPanelCanvas _rwrVectorBg;
        private RwrRingIconCanvas _rwrIconRing;
        private VisualElement _rwrCenterChevron;
        private Label _rwrTagLbl;
        private Label _rwrTextLbl;

        private Texture2D _rwrChevronTex;
        private bool _hasChevronTex;

        // Cached sibling references for clean layout below SpaceOrbitalBossBar
        private VisualElement _cachedBossBar;
        private VisualElement _cachedCrosshair;
        private VisualElement _cachedWarningPillWrap;
        private float _nextSiblingLookupTime;
        private float _lastAppliedTop = -1f;
        private bool _lastCompact;

        // Live animation & string-allocation guards
        private float _animTime;
        private float _repaintAccum;
        private float _castFade01;
        private float _rwrFade01;
        private float _lastCastProgress01;
        private bool _lastCastUrgent;
        private string _lastCastTitle = "";
        private string _lastRwrLabel = "";
        private int _lastTimerTenths = -1;
        private bool _lastKickerUrgent;
        private bool _lastLanguagePt;

        private void Awake()
        {
            RefreshLanguage();
            SubscribeEvents();
        }

        private void Start()
        {
            if (_disposed) return;
            if (_isMountedExternally || _root != null) return;
            ResolveFlightControllerIfMissing();
            EnsureStandaloneUi();
        }

        private void Update()
        {
            if (_disposed) return;
            if (_isMountedExternally) return;
            if (_flightCtrl == null)
            {
                ResolveFlightControllerIfMissing();
                if (_flightCtrl == null)
                {
                    if (_topStack != null && _topStack.style.display != DisplayStyle.None)
                        _topStack.style.display = DisplayStyle.None;
                    return;
                }
            }
            if (_root == null) EnsureStandaloneUi();
            Sync(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            Dispose();
        }

        /// <summary>
        /// Embeds the overlay inside an existing SpaceFlightHudOverlay root container.
        /// Destroys any standalone UIDocument / runtime PanelSettings created previously.
        /// </summary>
        public void Mount(VisualElement parent, SpaceFlightWorld3DController flightCtrl)
        {
            if (parent == null) return;

            TeardownUiAndStandalonePanel();
            _isMountedExternally = true;
            _flightCtrl = flightCtrl;

            RefreshLanguage();
            SubscribeEvents();
            BuildVisualTree(parent);
        }

        public void SetFlightController(SpaceFlightWorld3DController flightCtrl)
        {
            _flightCtrl = flightCtrl;
        }

        public void SetVisible(bool visible)
        {
            if (_root != null)
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>
        /// Polls autonomous enemy ship boss cast & AI RWR threat lock state from SpaceFlightWorld3DController.
        /// Zero Painter2D rebuilds when idle.
        /// </summary>
        public void Sync(float dt)
        {
            if (_disposed) return;
            if (_root == null || _topStack == null) return;

            bool hasCtrl = _flightCtrl != null;
            bool castActive = hasCtrl && _flightCtrl.HasActiveEnemyShipBossCast;
            bool rwrActive = hasCtrl && _flightCtrl.IsAiRwrThreatLockActive;

            float safeDt = Mathf.Clamp(dt, 0f, 0.1f);
            float fadeRate = 1f / FadeOutTailSec;

            bool wasVisible = _castFade01 > 0.005f || _rwrFade01 > 0.005f;
            _castFade01 = castActive ? 1f : Mathf.Max(0f, _castFade01 - safeDt * fadeRate);
            _rwrFade01 = rwrActive ? 1f : Mathf.Max(0f, _rwrFade01 - safeDt * fadeRate);

            bool anyVisible = _castFade01 > 0.005f || _rwrFade01 > 0.005f;
            if (!anyVisible)
            {
                if (_topStack.style.display != DisplayStyle.None)
                {
                    _topStack.style.display = DisplayStyle.None;
                    _castCard.style.display = DisplayStyle.None;
                    _rwrRow.style.display = DisplayStyle.None;
                    _lastTimerTenths = -1;
                }
                _repaintAccum = 0f;
                return;
            }

            if (_topStack.style.display != DisplayStyle.Flex)
                _topStack.style.display = DisplayStyle.Flex;

            _animTime += safeDt;

            bool justShown = !wasVisible;
            if (justShown)
                _repaintAccum = RepaintIntervalSec;

            EnsureSiblingRefsIfDue();
            ApplyResponsiveLayout(castActive || _castFade01 > 0.005f, rwrActive || _rwrFade01 > 0.005f);

            // ---- 1) Boss Ship Castbar ----
            bool showCast = _castFade01 > 0.005f;
            _castCard.style.display = showCast ? DisplayStyle.Flex : DisplayStyle.None;
            if (showCast)
            {
                if (castActive)
                {
                    _lastCastProgress01 = Mathf.Clamp01(_flightCtrl.ActiveEnemyShipCastProgress);
                    _lastCastUrgent = _lastCastProgress01 >= UrgencyThreshold01;

                    string rawTitle = _flightCtrl.ActiveEnemyShipCastTitle;
                    string cleanTitle = string.IsNullOrWhiteSpace(rawTitle)
                        ? (_isPt ? "ATAQUE DE NAVE CHEFE" : "BOSS SHIP ATTACK")
                        : rawTitle.Trim().ToUpperInvariant();
                    if (!string.Equals(_lastCastTitle, cleanTitle, StringComparison.Ordinal))
                    {
                        _lastCastTitle = cleanTitle;
                        _castTitleLbl.text = cleanTitle;
                    }

                    float remSec = Mathf.Max(0f, _flightCtrl.ActiveEnemyShipCastRemainingSec);
                    int tenths = Mathf.RoundToInt(remSec * 10f);
                    if (tenths != _lastTimerTenths)
                    {
                        _lastTimerTenths = tenths;
                        _castTimerLbl.text = $"{tenths * 0.1f:0.0}s";
                    }
                }

                if (_lastKickerUrgent != _lastCastUrgent || _lastLanguagePt != _isPt || justShown)
                {
                    _lastKickerUrgent = _lastCastUrgent;
                    _lastLanguagePt = _isPt;
                    _castKickerLbl.text = _lastCastUrgent
                        ? (_isPt ? "IMPACTO IMINENTE" : "IMPACT IMMINENT")
                        : (_isPt ? "CARREGANDO" : "CHARGING");
                    _castKickerLbl.EnableInClassList("esx-cast-kicker--urgent", _lastCastUrgent);
                    _castTimerLbl.EnableInClassList("esx-cast-timer--urgent", _lastCastUrgent);
                }

                _castCard.style.opacity = _castFade01;
                _castVectorBg.Progress01 = _lastCastProgress01;
                _castVectorBg.TimeSec = _animTime;
                _castVectorBg.Alpha = _castFade01;
                _castVectorBg.AccentPhase = Mathf.Clamp01((_lastCastProgress01 - 0.15f) / 0.60f);
                _castVectorBg.IsUrgent = _lastCastUrgent;
                _castVectorBg.IsCompact = _lastCompact;

                _dangerRingCanvas.Progress01 = _lastCastProgress01;
                _dangerRingCanvas.TimeSec = _animTime;
                _dangerRingCanvas.Alpha = _castFade01;
                _dangerRingCanvas.IsUrgent = _lastCastUrgent;
                _dangerRingCanvas.DrawFallbackGlyph = !_hasChevronTex;

                // Live tinting of mask_ui_rwr_lock_chevron.png via unityBackgroundImageTintColor
                if (_hasChevronTex && _radialChevronMask != null)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(_animTime * (_lastCastUrgent ? 14f : 6f));
                    Color maskTint = _lastCastUrgent
                        ? Color.Lerp(RimCrimson, HotHighlight, pulse * 0.45f)
                        : Color.Lerp(RimGold, RimEmber, _lastCastProgress01);
                    maskTint.a = _castFade01;
                    _radialChevronMask.style.unityBackgroundImageTintColor = maskTint;
                }
            }

            // ---- 2) AI RWR Threat Lock Strip ----
            bool showRwr = _rwrFade01 > 0.005f;
            _rwrRow.style.display = showRwr ? DisplayStyle.Flex : DisplayStyle.None;
            if (showRwr)
            {
                if (rwrActive)
                {
                    string rawRwr = _flightCtrl.ActiveAiRwrThreatLabel;
                    string cleanRwr = string.IsNullOrWhiteSpace(rawRwr)
                        ? (_isPt ? "TRAVAMENTO INIMIGO" : "ENEMY LOCK DETECTED")
                        : rawRwr.Trim().ToUpperInvariant();
                    if (!string.Equals(_lastRwrLabel, cleanRwr, StringComparison.Ordinal))
                    {
                        _lastRwrLabel = cleanRwr;
                        _rwrTextLbl.text = cleanRwr;
                    }
                }

                _rwrRow.style.opacity = _rwrFade01;
                _rwrVectorBg.TimeSec = _animTime;
                _rwrVectorBg.Alpha = _rwrFade01;
                _rwrVectorBg.IsCompact = _lastCompact;

                _rwrIconRing.TimeSec = _animTime;
                _rwrIconRing.Alpha = _rwrFade01;
                _rwrIconRing.DrawFallbackChevron = !_hasChevronTex;

                // Live tinting of mask_ui_rwr_lock_chevron.png (center + flanking chevrons)
                if (_hasChevronTex)
                {
                    float lockPulse = 0.5f + 0.5f * Mathf.Sin(_animTime * 15f);
                    Color centerTint = Color.Lerp(RimCrimson, HotHighlight, lockPulse * 0.55f);
                    centerTint.a = _rwrFade01;
                    if (_rwrCenterChevron != null)
                        _rwrCenterChevron.style.unityBackgroundImageTintColor = centerTint;

                    Color flankTint = Color.Lerp(RimGold, RimCrimson, 0.35f + lockPulse * 0.65f);
                    flankTint.a = _rwrFade01 * (0.55f + 0.45f * lockPulse);
                    if (_rwrLeftChevron != null)
                        _rwrLeftChevron.style.unityBackgroundImageTintColor = flankTint;
                    if (_rwrRightChevron != null)
                        _rwrRightChevron.style.unityBackgroundImageTintColor = flankTint;
                }
            }

            // Throttle Painter2D rebuilds to ~30 Hz while active
            _repaintAccum += safeDt;
            if (_repaintAccum >= RepaintIntervalSec)
            {
                _repaintAccum = 0f;
                if (showCast)
                {
                    _castVectorBg.MarkDirtyRepaint();
                    _dangerRingCanvas.MarkDirtyRepaint();
                }
                if (showRwr)
                {
                    _rwrVectorBg.MarkDirtyRepaint();
                    _rwrIconRing.MarkDirtyRepaint();
                }
            }
        }

        public void Dispose()
        {
            _disposed = true;
            UnsubscribeEvents();
            TeardownUiAndStandalonePanel();
            _isMountedExternally = false;
            _flightCtrl = null;
            _rwrChevronTex = null;
            _hasChevronTex = false;
        }

        private void EnsureStandaloneUi()
        {
            if (_root != null) return;

            if (_standaloneDocGo == null)
            {
                _standaloneDocGo = new GameObject("SpaceEnemyShipSkillUx_UIDoc");
                if (gameObject.scene.IsValid())
                    SceneManager.MoveGameObjectToScene(_standaloneDocGo, gameObject.scene);
                _standaloneDocGo.SetActive(false);

                _standaloneDoc = _standaloneDocGo.AddComponent<UIDocument>();
                var sharedPs = Resources.Load<PanelSettings>(DefaultPanelSettingsResource);
                _runtimePanelSettings = sharedPs != null
                    ? Instantiate(sharedPs)
                    : ScriptableObject.CreateInstance<PanelSettings>();
                if (_runtimePanelSettings.themeStyleSheet == null)
                {
                    var defTheme = Resources.Load<ThemeStyleSheet>(DefaultRuntimeThemeResource);
                    if (defTheme != null)
                        _runtimePanelSettings.themeStyleSheet = defTheme;
                }
                _runtimePanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _runtimePanelSettings.referenceResolution = new Vector2Int(1920, 1080);
                _runtimePanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                _runtimePanelSettings.match = 0.5f;
                _runtimePanelSettings.sortingOrder = StandaloneSortingOrder;
                _standaloneDoc.panelSettings = _runtimePanelSettings;
                _standaloneDocGo.SetActive(true);
            }

            var docRoot = _standaloneDoc != null ? _standaloneDoc.rootVisualElement : null;
            if (docRoot == null) return;
            docRoot.pickingMode = PickingMode.Ignore;
            docRoot.style.position = Position.Absolute;
            docRoot.style.left = 0;
            docRoot.style.right = 0;
            docRoot.style.top = 0;
            docRoot.style.bottom = 0;

            BuildVisualTree(docRoot);
        }

        private void BuildVisualTree(VisualElement parent)
        {
            _rwrChevronTex = Resources.Load<Texture2D>(RwrChevronMaskResourcePath);
            _hasChevronTex = _rwrChevronTex != null;

            _root = new VisualElement { name = "SpaceEnemyShipSkillUxRoot", pickingMode = PickingMode.Ignore };
            var sheet = Resources.Load<StyleSheet>(StylesheetResourcePath);
            if (sheet != null)
                _root.styleSheets.Add(sheet);
            _root.RegisterCallback<GeometryChangedEvent>(OnRootGeometryChanged);

            _topStack = new VisualElement { name = "EnemyShipSkillTopStack", pickingMode = PickingMode.Ignore };
            _topStack.AddToClassList("esx-top-stack");
            _topStack.style.display = DisplayStyle.None;

            // ---- 1) Boss Ship Tactical Castbar (zero buttons!) ----
            _castCard = new VisualElement { name = "EnemyShipBossCastCard", pickingMode = PickingMode.Ignore };
            _castCard.AddToClassList("esx-cast-card");
            _castCard.AddToClassList("esx-cast-card--visible");
            _castCard.style.display = DisplayStyle.None;

            _castVectorBg = new EnemyCastbarVectorCanvas();
            _castVectorBg.AddToClassList("esx-cast-vector-bg");
            _castCard.Add(_castVectorBg);

            var radialGauge = new VisualElement { pickingMode = PickingMode.Ignore };
            radialGauge.AddToClassList("esx-radial-gauge");

            _dangerRingCanvas = new DangerRadialRingCanvas();
            _dangerRingCanvas.AddToClassList("esx-radial-canvas");
            radialGauge.Add(_dangerRingCanvas);

            _radialChevronMask = new VisualElement { pickingMode = PickingMode.Ignore };
            _radialChevronMask.AddToClassList("esx-radial-chevron-mask");
            if (_hasChevronTex)
            {
                _radialChevronMask.style.backgroundImage = new StyleBackground(_rwrChevronTex);
                _radialChevronMask.style.unityBackgroundImageTintColor = RimGold;
            }
            else
            {
                _radialChevronMask.style.display = DisplayStyle.None;
            }
            radialGauge.Add(_radialChevronMask);
            _castCard.Add(radialGauge);

            var castBody = new VisualElement { pickingMode = PickingMode.Ignore };
            castBody.AddToClassList("esx-cast-body");

            var castHeader = new VisualElement { pickingMode = PickingMode.Ignore };
            castHeader.AddToClassList("esx-cast-header");

            _castKickerLbl = new Label(_isPt ? "CARREGANDO" : "CHARGING") { pickingMode = PickingMode.Ignore };
            _castKickerLbl.AddToClassList("esx-cast-kicker");
            _castTitleLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _castTitleLbl.AddToClassList("esx-cast-title");
            _castTimerLbl = new Label("0.0s") { pickingMode = PickingMode.Ignore };
            _castTimerLbl.AddToClassList("esx-cast-timer");

            castHeader.Add(_castKickerLbl);
            castHeader.Add(_castTitleLbl);
            castHeader.Add(_castTimerLbl);

            var trackSlot = new VisualElement { pickingMode = PickingMode.Ignore };
            trackSlot.AddToClassList("esx-cast-track-slot");

            castBody.Add(castHeader);
            castBody.Add(trackSlot);
            _castCard.Add(castBody);

            // ---- 2) AI RWR Threat Lock Strip ----
            _rwrRow = new VisualElement { name = "EnemyShipRwrLockRow", pickingMode = PickingMode.Ignore };
            _rwrRow.AddToClassList("esx-rwr-row");
            _rwrRow.AddToClassList("esx-rwr-row--visible");
            _rwrRow.style.display = DisplayStyle.None;

            _rwrLeftChevron = CreateRwrFlankChevron(isRight: false);
            _rwrRow.Add(_rwrLeftChevron);

            var rwrPill = new VisualElement { name = "EnemyShipRwrLockPill", pickingMode = PickingMode.Ignore };
            rwrPill.AddToClassList("esx-rwr-pill");

            _rwrVectorBg = new RwrThreatPanelCanvas();
            _rwrVectorBg.AddToClassList("esx-rwr-vector-bg");
            rwrPill.Add(_rwrVectorBg);

            var rwrIconHost = new VisualElement { pickingMode = PickingMode.Ignore };
            rwrIconHost.AddToClassList("esx-rwr-icon-host");

            _rwrIconRing = new RwrRingIconCanvas();
            _rwrIconRing.AddToClassList("esx-rwr-ring-canvas");
            rwrIconHost.Add(_rwrIconRing);

            _rwrCenterChevron = new VisualElement { pickingMode = PickingMode.Ignore };
            _rwrCenterChevron.AddToClassList("esx-rwr-chevron-mask");
            if (_hasChevronTex)
            {
                _rwrCenterChevron.style.backgroundImage = new StyleBackground(_rwrChevronTex);
                _rwrCenterChevron.style.unityBackgroundImageTintColor = RimCrimson;
            }
            else
            {
                _rwrCenterChevron.style.display = DisplayStyle.None;
            }
            rwrIconHost.Add(_rwrCenterChevron);
            rwrPill.Add(rwrIconHost);

            _rwrTagLbl = new Label("RWR") { pickingMode = PickingMode.Ignore };
            _rwrTagLbl.AddToClassList("esx-rwr-tag");
            _rwrTextLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _rwrTextLbl.AddToClassList("esx-rwr-label");

            rwrPill.Add(_rwrTagLbl);
            rwrPill.Add(_rwrTextLbl);
            _rwrRow.Add(rwrPill);

            _rwrRightChevron = CreateRwrFlankChevron(isRight: true);
            _rwrRow.Add(_rwrRightChevron);

            _topStack.Add(_castCard);
            _topStack.Add(_rwrRow);
            _root.Add(_topStack);
            parent.Add(_root);

            _lastAppliedTop = -1f;
            _lastLanguagePt = _isPt;
            _lastTimerTenths = -1;
            _lastCastTitle = "";
            _lastRwrLabel = "";
            _nextSiblingLookupTime = 0f;
            EnsureSiblingRefsIfDue();
            ApplyResponsiveLayout(false, false);
        }

        private VisualElement CreateRwrFlankChevron(bool isRight)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("esx-rwr-flank-chevron");
            if (isRight)
                el.AddToClassList("esx-rwr-flank-chevron--right");
            if (_hasChevronTex)
            {
                el.style.backgroundImage = new StyleBackground(_rwrChevronTex);
                el.style.unityBackgroundImageTintColor = RimCrimson;
            }
            else
            {
                el.style.display = DisplayStyle.None;
            }
            return el;
        }

        private void OnRootGeometryChanged(GeometryChangedEvent evt)
        {
            _lastAppliedTop = -1f;
            ApplyResponsiveLayout(_castFade01 > 0.005f, _rwrFade01 > 0.005f);
        }

        private void EnsureSiblingRefsIfDue()
        {
            if (IsAttached(_cachedBossBar) && IsAttached(_cachedCrosshair)) return;
            float now = Time.unscaledTime;
            if (now < _nextSiblingLookupTime) return;
            _nextSiblingLookupTime = now + BossBarLookupRetrySec;

            // Fast path when mounted directly inside SpaceFlightHudOverlay
            var parent = _root?.parent;
            if (parent != null)
            {
                if (!IsAttached(_cachedBossBar)) _cachedBossBar = parent.Q("SpaceOrbitalBossBar");
                if (!IsAttached(_cachedCrosshair)) _cachedCrosshair = parent.Q("SpaceCrosshairArt");
                if (!IsAttached(_cachedWarningPillWrap)) _cachedWarningPillWrap = parent.Q("SpaceWarningPillWrap");
            }

            // Standalone fallback: probe other active UIDocuments sparingly when uncached
            if (!IsAttached(_cachedBossBar) || !IsAttached(_cachedCrosshair))
            {
                var docs = FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < docs.Length; i++)
                {
                    var docRoot = docs[i]?.rootVisualElement;
                    if (docRoot == null || docRoot == _root || _root.parent == docRoot) continue;
                    if (!IsAttached(_cachedBossBar)) _cachedBossBar = docRoot.Q("SpaceOrbitalBossBar");
                    if (!IsAttached(_cachedCrosshair)) _cachedCrosshair = docRoot.Q("SpaceCrosshairArt");
                    if (!IsAttached(_cachedWarningPillWrap)) _cachedWarningPillWrap = docRoot.Q("SpaceWarningPillWrap");
                    if (IsAttached(_cachedBossBar) && IsAttached(_cachedCrosshair)) break;
                }
            }
        }

        private void ApplyResponsiveLayout(bool showCast, bool showRwr)
        {
            if (_root == null || _topStack == null) return;

            float panelW = _root.resolvedStyle.width;
            float panelH = _root.resolvedStyle.height;
            if (float.IsNaN(panelW) || panelW < 100f) panelW = 1920f;
            if (float.IsNaN(panelH) || panelH < 100f) panelH = 1080f;

            bool isCompact = panelW < CompactWidthThreshold || panelH < CompactHeightThreshold;
            if (isCompact != _lastCompact)
            {
                _lastCompact = isCompact;
                _root.EnableInClassList("esx-compact", isCompact);
                _lastAppliedTop = -1f;
            }

            float targetTop = isCompact ? DefaultTopOffset720 : DefaultTopOffset1080;

            float bossBot = GetMappedElementBottom(_cachedBossBar, panelH);
            if (bossBot > 0f)
                targetTop = Mathf.Max(targetTop, bossBot + BossBarGap);

            float warnBot = GetMappedElementBottom(_cachedWarningPillWrap, panelH);
            if (warnBot > 0f && warnBot < panelH * 0.42f)
                targetTop = Mathf.Max(targetTop, warnBot + 6f);

            // Protect reticle center strictly across 1280x720 and 1920x1080
            float crossTop = panelH * 0.5f - ReticleHalfHeightFallback;
            float mappedCrossTop = GetMappedElementTop(_cachedCrosshair, panelH);
            if (mappedCrossTop > 0f)
                crossTop = mappedCrossTop;

            float castH = showCast ? (isCompact ? 54f : 62f) : 0f;
            float rwrH = showRwr ? ((showCast ? (isCompact ? 5f : 7f) : 0f) + (isCompact ? 28f : 32f)) : 0f;
            float stackH = castH + rwrH;

            float maxTop = Mathf.Max(12f, crossTop - ReticleSafetyMargin - stackH);
            targetTop = Mathf.Clamp(targetTop, 12f, maxTop);

            if (Mathf.Abs(targetTop - _lastAppliedTop) > 0.5f)
            {
                _lastAppliedTop = targetTop;
                _topStack.style.top = targetTop;
            }
        }

        private float GetMappedElementBottom(VisualElement el, float myPanelH)
        {
            if (!IsElementVisible(el)) return 0f;
            float h = el.worldBound.height;
            if (float.IsNaN(h) || h < 4f || float.IsNaN(el.worldBound.yMax)) return 0f;

            if (el.panel == _root.panel)
                return el.worldBound.yMax - (float.IsNaN(_root.worldBound.yMin) ? 0f : _root.worldBound.yMin);

            float otherH = el.panel?.visualTree?.layout.height ?? 0f;
            if (otherH > 50f)
                return (el.worldBound.yMax / otherH) * myPanelH;
            return el.worldBound.yMax;
        }

        private float GetMappedElementTop(VisualElement el, float myPanelH)
        {
            if (!IsElementVisible(el)) return 0f;
            float h = el.worldBound.height;
            if (float.IsNaN(h) || h < 4f || float.IsNaN(el.worldBound.yMin)) return 0f;

            if (el.panel == _root.panel)
                return el.worldBound.yMin - (float.IsNaN(_root.worldBound.yMin) ? 0f : _root.worldBound.yMin);

            float otherH = el.panel?.visualTree?.layout.height ?? 0f;
            if (otherH > 50f)
                return (el.worldBound.yMin / otherH) * myPanelH;
            return el.worldBound.yMin;
        }

        private void ResolveFlightControllerIfMissing()
        {
            if (_flightCtrl != null) return;
            _flightCtrl = GetComponent<SpaceFlightWorld3DController>();
            if (_flightCtrl == null)
                _flightCtrl = FindFirstObjectByType<SpaceFlightWorld3DController>(FindObjectsInactive.Exclude);
        }

        private void SubscribeEvents()
        {
            if (_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            _settingsSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            _settingsSubscribed = false;
        }

        private void HandleSettingsChanged()
        {
            RefreshLanguage();
            _lastTimerTenths = -1;
            _lastCastTitle = "";
            _lastRwrLabel = "";
        }

        private void RefreshLanguage()
        {
            _isPt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
        }

        private void TeardownUiAndStandalonePanel()
        {
            if (_root != null)
            {
                _root.UnregisterCallback<GeometryChangedEvent>(OnRootGeometryChanged);
                _root.RemoveFromHierarchy();
                _root = null;
            }

            _castVectorBg?.DetachPainter();
            _dangerRingCanvas?.DetachPainter();
            _rwrVectorBg?.DetachPainter();
            _rwrIconRing?.DetachPainter();

            _topStack = null;
            _castCard = null;
            _castVectorBg = null;
            _dangerRingCanvas = null;
            _radialChevronMask = null;
            _castKickerLbl = null;
            _castTitleLbl = null;
            _castTimerLbl = null;

            _rwrRow = null;
            _rwrLeftChevron = null;
            _rwrRightChevron = null;
            _rwrVectorBg = null;
            _rwrIconRing = null;
            _rwrCenterChevron = null;
            _rwrTagLbl = null;
            _rwrTextLbl = null;

            _cachedBossBar = null;
            _cachedCrosshair = null;
            _cachedWarningPillWrap = null;

            if (_standaloneDocGo != null)
            {
                if (Application.isPlaying) Destroy(_standaloneDocGo);
                else DestroyImmediate(_standaloneDocGo);
                _standaloneDocGo = null;
            }
            _standaloneDoc = null;

            if (_runtimePanelSettings != null)
            {
                if (Application.isPlaying) Destroy(_runtimePanelSettings);
                else DestroyImmediate(_runtimePanelSettings);
                _runtimePanelSettings = null;
            }
        }

        private static bool IsAttached(VisualElement el) => el != null && el.panel != null;

        private static bool IsElementVisible(VisualElement el)
        {
            if (el == null || el.panel == null) return false;
            for (var cur = el; cur != null; cur = cur.hierarchy.parent)
            {
                if (cur.style.display == DisplayStyle.None
                    || cur.resolvedStyle.display == DisplayStyle.None
                    || cur.resolvedStyle.opacity <= 0.01f
                    || cur.resolvedStyle.visibility == Visibility.Hidden)
                    return false;
            }
            return true;
        }

        private static Color EvaluateCastFillColor(float progress01, float pulse)
        {
            if (progress01 >= UrgencyThreshold01)
                return Color.Lerp(RimCrimson, HotHighlight, pulse * 0.34f);
            if (progress01 >= 0.50f)
                return Color.Lerp(RimGold, RimEmber, (progress01 - 0.50f) / 0.25f);
            return Color.Lerp(RimCyan, RimGold, progress01 / 0.50f);
        }

        private static Color WithAlpha(Color c, float a)
        {
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
        }

        private static void BuildChamferRectPath(Painter2D p, float x, float y, float w, float h, float ch)
        {
            float c = Mathf.Clamp(ch, 0f, Mathf.Min(w, h) * 0.45f);
            p.BeginPath();
            p.MoveTo(new Vector2(x + c, y));
            p.LineTo(new Vector2(x + w - c, y));
            p.LineTo(new Vector2(x + w, y + c));
            p.LineTo(new Vector2(x + w, y + h - c));
            p.LineTo(new Vector2(x + w - c, y + h));
            p.LineTo(new Vector2(x + c, y + h));
            p.LineTo(new Vector2(x, y + h - c));
            p.LineTo(new Vector2(x, y + c));
            p.ClosePath();
        }

        private static void DrawCornerBracket(Painter2D p, float x0, float y0, float x1, float y1, float x2, float y2)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x0, y0));
            p.LineTo(new Vector2(x1, y1));
            p.LineTo(new Vector2(x2, y2));
            p.Stroke();
        }

        private static void DrawDiamond(Painter2D p, float cx, float cy, float r)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(cx, cy - r));
            p.LineTo(new Vector2(cx + r, cy));
            p.LineTo(new Vector2(cx, cy + r));
            p.LineTo(new Vector2(cx - r, cy));
            p.ClosePath();
        }
    }
}
