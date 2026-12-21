using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Dados estruturados de um abate espacial (ou emergência crítica da Nave-Mãe)
    /// para sincronizar o Modal Hardcore Superior + Barra de XP em Plasma + Popup Flutuante Agrupado.
    /// </summary>
    public struct SpaceHardcoreKillEvent
    {
        public string TargetName;
        public int Coins;
        public int XpGain;
        public int Streak;
        public bool IsCrit;
        public bool IsBoss;
        public bool IsPlayerShipBreakup;
        public int CurrentXp;
        public int MaxXp;
        public float ConsolidatedFill01;
        public long UnconsolidatedXp;
        public long XpLostOnDeath;
        public int LevelsLostOnDeath;
        public int LevelsGained;
        public int HeroLevel;
        public Vector3 ExplosionWorldPos;
    }

    /// <summary>
    /// Barra de XP em Plasma Animado 60fps via Unity 6 UI Toolkit Painter2D (zero alocação por frame):
    /// - Polígono chanfrado hexagonal alinhado ao recorte metálico da moldura kill_xp_modal_frame.png
    /// - Gradiente multi-parada ciano-elétrico (#083b5c -> #0d88b5 -> #35e8ff -> #d4ffff) para XP consolidado/salvo
    /// - Faixa levemente escurecida e sombreada entre ConsolidatedFill01 e Fill01 representando XP da sessão ainda NÃO consolidado
    ///   (em risco até retornar à Nave-Mãe Planetária!), com divisória luminosa dourada na fronteira salva
    /// - Suavização crítica-amortecida ao subir o XP com cada abate.
    /// </summary>
    public sealed class KillXpPlasmaBarElement : VisualElement
    {
        private float _displayedFill01;
        private float _targetFill01;
        private float _fillVelocity;
        private float _displayedConsolidatedFill01 = 1f;
        private float _targetConsolidatedFill01 = 1f;
        private float _consolidatedVelocity;
        private long _unconsolidatedXp;
        private float _animTime;
        private float _impactFlash01;
        private float _levelUpFlash01;
        private float _consolidateFlash01;
        private IVisualElementScheduledItem _repaintSchedule;

        public float DisplayedFill01 => _displayedFill01;
        public float TargetFill01 => _targetFill01;
        public float DisplayedConsolidatedFill01 => _displayedConsolidatedFill01;
        public float TargetConsolidatedFill01 => _targetConsolidatedFill01;
        public long UnconsolidatedXp => _unconsolidatedXp;

        public KillXpPlasmaBarElement()
        {
            name = "KillHudXpPlasmaCanvas";
            pickingMode = PickingMode.Ignore;
            AddToClassList("kill-hud__xp-canvas");
            generateVisualContent += OnGenerateVisualContent;

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (!Application.isPlaying) return;
                _repaintSchedule?.Pause();
                _repaintSchedule = schedule.Execute(() =>
                {
                    TickAnimation(0.016f);
                    MarkDirtyRepaint();
                }).Every(16);
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                _repaintSchedule?.Pause();
                _repaintSchedule = null;
            });
        }

        public void SetXpProgress(
            float fill01,
            bool triggerImpactPulse,
            bool leveledUp,
            bool snapImmediate = false,
            float consolidatedFill01 = -1f,
            long unconsolidatedXp = 0L)
        {
            float clamped = Mathf.Clamp01(fill01);
            float consClamped = consolidatedFill01 < 0f
                ? clamped
                : Mathf.Clamp(consolidatedFill01, 0f, clamped);
            bool newlyConsolidated = !snapImmediate && _unconsolidatedXp > 0L && unconsolidatedXp <= 0L && consClamped >= _targetConsolidatedFill01 + 0.01f;

            if (snapImmediate || (leveledUp && clamped < _displayedFill01))
            {
                _displayedFill01 = leveledUp ? 0.02f : clamped;
                _fillVelocity = 0f;
                _displayedConsolidatedFill01 = consClamped;
                _consolidatedVelocity = 0f;
            }
            else if (clamped < _displayedFill01 - 0.001f)
            {
                // Queda imediata ao perder XP não consolidado na morte
                _displayedFill01 = clamped;
                _fillVelocity = 0f;
                _displayedConsolidatedFill01 = consClamped;
                _consolidatedVelocity = 0f;
            }

            _targetFill01 = clamped;
            _targetConsolidatedFill01 = consClamped;
            _unconsolidatedXp = Math.Max(0L, unconsolidatedXp);

            if (triggerImpactPulse)
                _impactFlash01 = 1.0f;
            if (leveledUp)
                _levelUpFlash01 = 1.0f;
            if (newlyConsolidated)
                _consolidateFlash01 = 1.0f;
            MarkDirtyRepaint();
        }

        public void TickAnimation(float unscaledDt)
        {
            float dt = Mathf.Clamp(unscaledDt, 0.001f, 0.06f);
            _animTime = (_animTime + dt) % 600f;

            if (Mathf.Abs(_targetFill01 - _displayedFill01) < 0.0005f)
            {
                _displayedFill01 = _targetFill01;
                _fillVelocity = 0f;
            }
            else
            {
                _displayedFill01 = Mathf.SmoothDamp(
                    _displayedFill01,
                    _targetFill01,
                    ref _fillVelocity,
                    0.18f,
                    float.PositiveInfinity,
                    dt);
            }

            float clampedTargetCons = Mathf.Min(_targetConsolidatedFill01, _displayedFill01);
            if (Mathf.Abs(clampedTargetCons - _displayedConsolidatedFill01) < 0.0005f)
            {
                _displayedConsolidatedFill01 = clampedTargetCons;
                _consolidatedVelocity = 0f;
            }
            else
            {
                _displayedConsolidatedFill01 = Mathf.SmoothDamp(
                    _displayedConsolidatedFill01,
                    clampedTargetCons,
                    ref _consolidatedVelocity,
                    0.16f,
                    float.PositiveInfinity,
                    dt);
            }

            if (_impactFlash01 > 0f)
                _impactFlash01 = Mathf.Max(0f, _impactFlash01 - dt * 2.2f);
            if (_levelUpFlash01 > 0f)
                _levelUpFlash01 = Mathf.Max(0f, _levelUpFlash01 - dt * 1.15f);
            if (_consolidateFlash01 > 0f)
                _consolidateFlash01 = Mathf.Max(0f, _consolidateFlash01 - dt * 1.4f);
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w <= 6f || h <= 4f) return;

            var p = ctx.painter2D;
            float bevel = Mathf.Min(10f, h * 0.34f);

            // 1. Fundo translúcido interno (vidro escuro) com recorte hexagonal chanfrado
            DrawChamferedRect(p, 0f, 0f, w, h, bevel);
            p.fillColor = new Color(0.02f, 0.05f, 0.09f, 0.56f);
            p.Fill();

            // 2. Preenchimento em gradiente multi-faixa de plasma (#083b5c -> #0d88b5 -> #35e8ff -> #d4ffff)
            float fillW = Mathf.Clamp(w * _displayedFill01, 0f, w);
            float consW = Mathf.Clamp(w * _displayedConsolidatedFill01, 0f, fillW);
            bool hasUnconsolidatedBand = (_unconsolidatedXp > 0L) && (fillW - consW > 1.5f);

            if (fillW > 2f)
            {
                const int segs = 12;
                float segW = fillW / segs;
                for (int i = 0; i < segs; i++)
                {
                    float x0 = i * segW;
                    float x1 = (i == segs - 1) ? fillW : (x0 + segW + 0.6f);
                    float u = (i + 0.5f) / segs;
                    float midX = (x0 + x1) * 0.5f;

                    Color c = EvaluatePlasmaGradient(u);
                    if (_levelUpFlash01 > 0.01f)
                        c = Color.Lerp(c, new Color(1.00f, 0.86f, 0.32f, 0.98f), _levelUpFlash01 * 0.72f);
                    if (_consolidateFlash01 > 0.01f)
                        c = Color.Lerp(c, new Color(1.00f, 0.88f, 0.44f, 0.98f), _consolidateFlash01 * 0.62f);
                    if (_impactFlash01 > 0.01f)
                        c = Color.Lerp(c, Color.white, _impactFlash01 * 0.28f);

                    // Faixa de XP ainda NÃO consolidado: efeito levemente escuro / sombreado
                    if (hasUnconsolidatedBand && midX > consW)
                        c = Color.Lerp(c * 0.52f, new Color(0.06f, 0.13f, 0.23f, 0.96f), 0.36f);

                    float leftBevel = i == 0 ? Mathf.Min(bevel, (x1 - x0) * 0.85f) : 0f;
                    float rightBevel = (i == segs - 1 && fillW >= w - 1f) ? Mathf.Min(bevel, (x1 - x0) * 0.85f) : 0f;
                    DrawSegmentChamfered(p, x0, 0f, x1, h, leftBevel, rightBevel);
                    p.fillColor = c;
                    p.Fill();
                }

                // 2B. Véu sombreado suave + hachura diagonal sutil exatamente sobre o trecho NÃO consolidado (consW .. fillW)
                if (hasUnconsolidatedBand)
                {
                    float ux0 = Mathf.Max(bevel * 0.35f, consW);
                    float uRightBevel = fillW >= w - 1f ? Mathf.Min(bevel, (fillW - ux0) * 0.85f) : 0f;
                    float uLeftBevel = ux0 <= bevel * 0.5f ? Mathf.Min(bevel, (fillW - ux0) * 0.85f) : 0f;
                    DrawSegmentChamfered(p, ux0, 0f, fillW, h, uLeftBevel, uRightBevel);
                    p.fillColor = new Color(0.02f, 0.05f, 0.11f, 0.38f);
                    p.Fill();

                    float darkStripeSpacing = 14f;
                    float darkStripeWidth = 4.5f;
                    float darkSlant = h * 0.65f;
                    float darkScroll = (_animTime * 16f) % darkStripeSpacing;
                    p.fillColor = new Color(0.01f, 0.02f, 0.06f, 0.32f);
                    for (float sx = ux0 - darkSlant - darkStripeSpacing + darkScroll; sx < fillW + darkSlant; sx += darkStripeSpacing)
                    {
                        float topX0 = Mathf.Clamp(sx, ux0, fillW);
                        float topX1 = Mathf.Clamp(sx + darkStripeWidth, ux0, fillW);
                        float botX0 = Mathf.Clamp(sx - darkSlant, ux0, fillW);
                        float botX1 = Mathf.Clamp(sx + darkStripeWidth - darkSlant, ux0, fillW);
                        if (topX1 - topX0 < 0.8f && botX1 - botX0 < 0.8f) continue;

                        p.BeginPath();
                        p.MoveTo(new Vector2(topX0, 1f));
                        p.LineTo(new Vector2(topX1, 1f));
                        p.LineTo(new Vector2(botX1, h - 1f));
                        p.LineTo(new Vector2(botX0, h - 1f));
                        p.ClosePath();
                        p.Fill();
                    }
                }

                // 3. Faixas diagonais de plasma (-55°) correndo continuamente dentro da faixa consolidada
                float brightEnd = hasUnconsolidatedBand ? consW : fillW;
                if (brightEnd > 3f)
                {
                    float stripeSpacing = 22f;
                    float stripeWidth = 7.5f;
                    float slant = h * 0.72f;
                    float scroll = (_animTime * 48f) % stripeSpacing;
                    p.fillColor = new Color(0.86f, 0.99f, 1.00f, 0.22f + _impactFlash01 * 0.14f);

                    for (float sx = -slant - stripeSpacing + scroll; sx < brightEnd + slant; sx += stripeSpacing)
                    {
                        float topX0 = Mathf.Clamp(sx, bevel * 0.45f, brightEnd);
                        float topX1 = Mathf.Clamp(sx + stripeWidth, bevel * 0.45f, brightEnd);
                        float botX0 = Mathf.Clamp(sx - slant, bevel * 0.45f, brightEnd);
                        float botX1 = Mathf.Clamp(sx + stripeWidth - slant, bevel * 0.45f, brightEnd);
                        if (topX1 - topX0 < 0.8f && botX1 - botX0 < 0.8f) continue;

                        p.BeginPath();
                        p.MoveTo(new Vector2(topX0, 1f));
                        p.LineTo(new Vector2(topX1, 1f));
                        p.LineTo(new Vector2(botX1, h - 1f));
                        p.LineTo(new Vector2(botX0, h - 1f));
                        p.ClosePath();
                        p.Fill();
                    }
                }

                // 4. Onda de energia viajante (sweep brilhante contínuo)
                float sweepCenter = ((_animTime * 0.78f) % 1.35f - 0.15f) * fillW;
                float sweepHalf = Mathf.Max(22f, w * 0.10f);
                float sw0 = Mathf.Clamp(sweepCenter - sweepHalf, bevel * 0.5f, fillW);
                float sw1 = Mathf.Clamp(sweepCenter + sweepHalf, bevel * 0.5f, fillW);
                if (sw1 > sw0 + 2f)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(sw0, 1f));
                    p.LineTo(new Vector2(sw1, 1f));
                    p.LineTo(new Vector2(sw1, h - 1f));
                    p.LineTo(new Vector2(sw0, h - 1f));
                    p.ClosePath();
                    p.fillColor = new Color(0.92f, 1.00f, 1.00f, hasUnconsolidatedBand && sw0 > consW ? 0.08f : 0.18f);
                    p.Fill();
                }

                // 5. Reflexo vítreo superior (highlight de tubo pressurizado)
                float hlEnd = Mathf.Max(bevel, fillW - 2f);
                p.BeginPath();
                p.MoveTo(new Vector2(bevel * 0.75f, 1.5f));
                p.LineTo(new Vector2(hlEnd, 1.5f));
                p.LineTo(new Vector2(hlEnd, h * 0.34f));
                p.LineTo(new Vector2(bevel * 0.45f, h * 0.34f));
                p.ClosePath();
                p.fillColor = new Color(1.00f, 1.00f, 1.00f, 0.20f);
                p.Fill();

                // 5B. Fronteira dourada de Checkpoint entre XP consolidado (salvo) e XP pendente (escuro)
                if (hasUnconsolidatedBand && consW > 2f && consW < fillW - 2f)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(consW - 1.2f, 1f));
                    p.LineTo(new Vector2(consW + 1.2f, 1f));
                    p.LineTo(new Vector2(consW + 1.2f, h - 1f));
                    p.LineTo(new Vector2(consW - 1.2f, h - 1f));
                    p.ClosePath();
                    p.fillColor = new Color(1.00f, 0.84f, 0.36f, 0.90f);
                    p.Fill();
                }

                // 6. Centelha incandescente na ponta direita onde a barra termina!
                float sparkX = Mathf.Clamp(fillW, bevel * 0.8f, w - 3f);
                float pulse = 0.85f + Mathf.Sin(_animTime * 16f) * 0.15f;
                p.BeginPath();
                p.Arc(new Vector2(sparkX, h * 0.5f), h * 0.52f * pulse, Angle.Degrees(0f), Angle.Degrees(360f));
                p.ClosePath();
                p.fillColor = hasUnconsolidatedBand
                    ? new Color(0.42f, 0.68f, 0.88f, 0.36f)
                    : new Color(0.26f, 0.96f, 1.00f, 0.48f);
                p.Fill();

                p.BeginPath();
                p.MoveTo(new Vector2(Mathf.Max(0f, sparkX - 2.6f), 1.5f));
                p.LineTo(new Vector2(Mathf.Min(w, sparkX + 2.0f), 1.5f));
                p.LineTo(new Vector2(Mathf.Min(w, sparkX + 2.0f), h - 1.5f));
                p.LineTo(new Vector2(Mathf.Max(0f, sparkX - 2.6f), h - 1.5f));
                p.ClosePath();
                p.fillColor = hasUnconsolidatedBand
                    ? new Color(0.76f, 0.88f, 0.98f, 0.82f)
                    : new Color(0.96f, 1.00f, 1.00f, 0.95f);
                p.Fill();
            }

            // 7. Marcações de escala sutis sobre o vidro (mantém leitura técnica AAA)
            p.strokeColor = new Color(0.46f, 0.94f, 1.00f, 0.22f);
            p.lineWidth = 1f;
            const int ticks = 10;
            for (int t = 1; t < ticks; t++)
            {
                float tx = w * (t / (float)ticks);
                float tickLen = (t == 5) ? h * 0.28f : h * 0.16f;
                p.BeginPath();
                p.MoveTo(new Vector2(tx, 1f));
                p.LineTo(new Vector2(tx, 1f + tickLen));
                p.MoveTo(new Vector2(tx, h - 1f));
                p.LineTo(new Vector2(tx, h - 1f - tickLen));
                p.Stroke();
            }
        }

        private static Color EvaluatePlasmaGradient(float u)
        {
            Color c0 = new Color(0.031f, 0.231f, 0.361f, 0.96f); // #083b5c
            Color c1 = new Color(0.051f, 0.533f, 0.710f, 0.98f); // #0d88b5
            Color c2 = new Color(0.208f, 0.910f, 1.000f, 0.99f); // #35e8ff
            Color c3 = new Color(0.831f, 1.000f, 1.000f, 1.00f); // #d4ffff

            if (u < 0.42f) return Color.Lerp(c0, c1, u / 0.42f);
            if (u < 0.85f) return Color.Lerp(c1, c2, (u - 0.42f) / 0.43f);
            return Color.Lerp(c2, c3, (u - 0.85f) / 0.15f);
        }

        private static void DrawChamferedRect(Painter2D p, float x, float y, float w, float h, float bevel)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x + bevel, y));
            p.LineTo(new Vector2(x + w - bevel, y));
            p.LineTo(new Vector2(x + w, y + h * 0.5f));
            p.LineTo(new Vector2(x + w - bevel, y + h));
            p.LineTo(new Vector2(x + bevel, y + h));
            p.LineTo(new Vector2(x, y + h * 0.5f));
            p.ClosePath();
        }

        private static void DrawSegmentChamfered(Painter2D p, float x0, float y, float x1, float h, float leftBevel, float rightBevel)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x0 + leftBevel, y));
            p.LineTo(new Vector2(x1 - rightBevel, y));
            if (rightBevel > 0.1f)
                p.LineTo(new Vector2(x1, y + h * 0.5f));
            p.LineTo(new Vector2(x1 - rightBevel, y + h));
            p.LineTo(new Vector2(x0 + leftBevel, y + h));
            if (leftBevel > 0.1f)
                p.LineTo(new Vector2(x0, y + h * 0.5f));
            p.ClosePath();
        }
    }

    /// <summary>
    /// Controlador AAA do Banner Superior de Abate/Alerta + Barra de XP em Plasma Permanente no Canto Inferior Esquerdo
    /// (logo abaixo do Chat, simétrica ao dock central de skills da nave) + Popups Flutuantes Agrupados
    /// (zero sobreposição, 100% pooled e responsivo em 1080p / 1440p / 4K).
    /// </summary>
    public sealed class SpaceHardcoreKillHudView
    {
        public const string StyleSheetResourcePath = "UI/SpaceHardcoreKillHud";
        public const string FrameTextureResourcePath = "Textures/UI/SpaceCombat/kill_xp_modal_frame";
        public const string XpBarBezelTextureResourcePath = "Textures/UI/SpaceCombat/hud_frame_space_bar_bezel";

        // Recorte exato do painel superior blindado de kill_xp_modal_frame.png (1024x438 -> Y=62..252, altura 190px)
        private const float TopBannerCropTopFraction = 62f / 438f;
        private const float TopBannerCropBottomFraction = 252f / 438f;
        private const float TopBannerAspectRatio = 1024f / 190f;

        public const float XpDockLeftMarginPx = 16f;
        public const float XpDockBottomMarginPx = 14f;
        public const float XpDockHeightPx = 64f;
        public const float XpDockMinWidthPx = 200f;
        public const float XpDockMaxWidthPx = 540f;

        private const float ModalAutoHideSeconds = 2.60f;
        private const float ModalFadeOutSeconds = 0.55f;

        // Banner superior compacto e discreto (~50% do tamanho anterior de 760 px em 1920 px)
        private const float BannerWidthFraction = 0.20f;
        private const float BannerMinWidthPx = 320f;
        private const float BannerMaxWidthPx = 400f;
        private const float BannerGlyphEm = 0.64f;
        private const float BannerLetterSpacingPx = 0.5f;
        private const float BannerTitleZoneSideFraction = 0.172f;
        private const float BannerRewardZoneSideFraction = 0.110f;
        private const float XpDeltaHoldSeconds = 4.50f;
        private const float SlamDurationSeconds = 0.34f;
        private const float PopupLifetimeSeconds = 1.85f;
        private const int PopupPoolCapacity = 8;

        private sealed class GroupedKillPopupSlot
        {
            public VisualElement Root;
            public Label HeadlineLbl;
            public Label CoinsLbl;
            public Label XpLbl;
            public Label CritLbl;
            public Label ComboLbl;
            public bool Active;
            public float Age;
            public Vector3 WorldAnchor;
            public Vector2 FallbackPanelPos;
            public bool HasWorldAnchor;
            public Vector2 ScreenJitterPx;
        }

        private readonly VisualElement _hudHost;
        private readonly VisualElement _hudModal;
        private readonly VisualElement _frameEl;
        private readonly Label _tagLbl;
        private readonly Label _targetLbl;
        private readonly Label _coinsLbl;
        private readonly Label _dot1Lbl;
        private readonly Label _xpGainLbl;
        private readonly Label _dot2Lbl;
        private readonly Label _streakLbl;
        private readonly Label _critBadgeLbl;

        // Dock Permanente de XP no Canto Inferior Esquerdo (abaixo do Chat, ao lado esquerdo do dock central de skills)
        private readonly VisualElement _xpBottomDock;
        private readonly Label _xpHeaderLbl;
        private readonly KillXpPlasmaBarElement _xpPlasmaBar;
        private readonly Label _xpMainLbl;
        private readonly Label _xpDeltaLbl;

        private readonly VisualElement _floatLayer;
        private readonly List<GroupedKillPopupSlot> _popupPool = new List<GroupedKillPopupSlot>(PopupPoolCapacity);

        private static Sprite _cachedTopBannerSprite;

        private float _activeRemainingTimer;
        private float _bannerWidthPx = 380f;
        private float _xpDeltaTimer;
        private float _slamAnimAge = 99f;
        private float _critPulseTime;
        private int _popupJitterCursor;
        private int _lastSyncedLevel = -1;
        private int _lastSyncedXp = -1;
        private int _lastSyncedMaxXp = -1;

        public StyleSheet LoadedStyleSheet { get; }
        public Texture2D LoadedFrameTexture { get; }
        public Texture2D LoadedXpBarBezelTexture { get; }
        public VisualElement XpBottomLeftDock => _xpBottomDock;
        public bool IsXpBarDockedBottomLeft =>
            _xpBottomDock != null
            && _xpBottomDock.parent != null
            && _xpBottomDock.parent != _hudModal
            && _xpBottomDock.ClassListContains("space-xp-dock");
        public bool IsModalVisible => _activeRemainingTimer > 0f;
        public int ActivePopupCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _popupPool.Count; i++)
                    if (_popupPool[i].Active) count++;
                return count;
            }
        }
        public int PopupPoolCount => _popupPool.Count;
        public float XpBarTargetFill01 => _xpPlasmaBar != null ? _xpPlasmaBar.TargetFill01 : 0f;
        public float XpBarDisplayedFill01 => _xpPlasmaBar != null ? _xpPlasmaBar.DisplayedFill01 : 0f;
        public string CurrentTargetHeadline => _targetLbl != null ? _targetLbl.text : string.Empty;
        public string CurrentXpLabel => _xpMainLbl != null ? _xpMainLbl.text : string.Empty;

        public static float ComputeBottomLeftXpWidth(float panelWidth)
        {
            if (float.IsNaN(panelWidth) || panelWidth <= 10f) panelWidth = 1920f;
            // Dock central de skills da nave tem 780px (meia-largura = 390px); garante 16px na borda esquerda e 16px de respiro antes das skills.
            float avail = panelWidth * 0.5f - 390f - XpDockLeftMarginPx - 16f;
            return Mathf.Clamp(Mathf.Round(avail), XpDockMinWidthPx, XpDockMaxWidthPx);
        }

        public SpaceHardcoreKillHudView(VisualElement containerRoot)
        {
            if (containerRoot == null) throw new ArgumentNullException(nameof(containerRoot));

            LoadedStyleSheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (LoadedStyleSheet != null)
                containerRoot.styleSheets.Add(LoadedStyleSheet);

            LoadedFrameTexture = Resources.Load<Texture2D>(FrameTextureResourcePath);
            LoadedXpBarBezelTexture = Resources.Load<Texture2D>(XpBarBezelTextureResourcePath);

            // Camada de popups flutuantes agrupados (abaixo do banner superior, acima do 3D)
            _floatLayer = new VisualElement { name = "SpaceHardcoreKillFloatLayer" };
            _floatLayer.pickingMode = PickingMode.Ignore;
            _floatLayer.AddToClassList("kill-float-layer");
            containerRoot.Add(_floatLayer);

            BuildPopupPool();

            // Host central superior do Banner Hardcore de Abate / Alerta de Casco (sem a barra de XP pendurada!)
            _hudHost = new VisualElement { name = "SpaceHardcoreKillHudHost" };
            _hudHost.pickingMode = PickingMode.Ignore;
            _hudHost.AddToClassList("kill-hud-host");
            // Posiciona abaixo do card de objetivo de missão (.story-hud-wrap top:12..106) para nunca cobrir o texto da missão
            _hudHost.style.top = 124;
            containerRoot.Add(_hudHost);

            _hudModal = new VisualElement { name = "SpaceHardcoreKillHudModal" };
            _hudModal.pickingMode = PickingMode.Ignore;
            _hudModal.AddToClassList("kill-hud");
            _hudModal.style.display = DisplayStyle.None;
            _hudHost.Add(_hudModal);

            _frameEl = new VisualElement { name = "SpaceHardcoreKillHudFrame" };
            _frameEl.pickingMode = PickingMode.Ignore;
            _frameEl.AddToClassList("kill-hud__frame");
            var bannerSprite = GetOrCreateTopBannerSprite(LoadedFrameTexture);
            if (bannerSprite != null)
                _frameEl.style.backgroundImage = new StyleBackground(bannerSprite);
            else if (LoadedFrameTexture != null)
                _frameEl.style.backgroundImage = new StyleBackground(LoadedFrameTexture);
            _hudModal.Add(_frameEl);

            // ZONA 1: Título do Abate / Alerta
            var titleSlot = new VisualElement { name = "KillHudTitleSlot" };
            titleSlot.pickingMode = PickingMode.Ignore;
            titleSlot.AddToClassList("kill-hud__title-slot");
            _hudModal.Add(titleSlot);

            _tagLbl = new Label("ABATE!");
            _tagLbl.pickingMode = PickingMode.Ignore;
            _tagLbl.AddToClassList("kill-hud__tag");
            titleSlot.Add(_tagLbl);

            _targetLbl = new Label("SNIPER ESTELAR DESTRUÍDO");
            _targetLbl.pickingMode = PickingMode.Ignore;
            _targetLbl.AddToClassList("kill-hud__target");
            titleSlot.Add(_targetLbl);

            // ZONA 2: Recompensas e Sequência
            var rewardSlot = new VisualElement { name = "KillHudRewardSlot" };
            rewardSlot.pickingMode = PickingMode.Ignore;
            rewardSlot.AddToClassList("kill-hud__reward-slot");
            _hudModal.Add(rewardSlot);

            _coinsLbl = new Label("+85 SOB");
            _coinsLbl.pickingMode = PickingMode.Ignore;
            _coinsLbl.AddToClassList("kill-hud__reward-gold");
            rewardSlot.Add(_coinsLbl);

            _dot1Lbl = new Label("•");
            _dot1Lbl.pickingMode = PickingMode.Ignore;
            _dot1Lbl.AddToClassList("kill-hud__reward-dot");
            rewardSlot.Add(_dot1Lbl);

            _xpGainLbl = new Label("+55 XP");
            _xpGainLbl.pickingMode = PickingMode.Ignore;
            _xpGainLbl.AddToClassList("kill-hud__reward-gold");
            rewardSlot.Add(_xpGainLbl);

            _dot2Lbl = new Label("•");
            _dot2Lbl.pickingMode = PickingMode.Ignore;
            _dot2Lbl.AddToClassList("kill-hud__reward-dot");
            rewardSlot.Add(_dot2Lbl);

            _streakLbl = new Label("SEQUÊNCIA ×1");
            _streakLbl.pickingMode = PickingMode.Ignore;
            _streakLbl.AddToClassList("kill-hud__reward-gold");
            rewardSlot.Add(_streakLbl);

            _critBadgeLbl = new Label("[CRÍTICO]");
            _critBadgeLbl.pickingMode = PickingMode.Ignore;
            _critBadgeLbl.AddToClassList("kill-hud__reward-crit");
            _critBadgeLbl.style.display = DisplayStyle.None;
            rewardSlot.Add(_critBadgeLbl);

            // BARRA DE XP PERMANENTE NO CANTO INFERIOR ESQUERDO (exatamente abaixo do Chat!)
            _xpBottomDock = new VisualElement { name = "SpaceXpBottomLeftDock" };
            _xpBottomDock.pickingMode = PickingMode.Ignore;
            _xpBottomDock.AddToClassList("space-xp-dock");
            _xpBottomDock.style.left = XpDockLeftMarginPx;
            _xpBottomDock.style.bottom = XpDockBottomMarginPx;
            _xpBottomDock.style.width = ComputeBottomLeftXpWidth(1920f);
            containerRoot.Add(_xpBottomDock);

            var xpHeader = new VisualElement { name = "SpaceXpBottomLeftHeader" };
            xpHeader.pickingMode = PickingMode.Ignore;
            xpHeader.AddToClassList("space-xp-dock__header");
            _xpBottomDock.Add(xpHeader);

            _xpHeaderLbl = new Label("✦ NV. 1 · EXP");
            _xpHeaderLbl.pickingMode = PickingMode.Ignore;
            _xpHeaderLbl.AddToClassList("space-xp-dock__title");
            xpHeader.Add(_xpHeaderLbl);

            _xpDeltaLbl = new Label("0%");
            _xpDeltaLbl.pickingMode = PickingMode.Ignore;
            _xpDeltaLbl.AddToClassList("kill-hud__xp-delta");
            xpHeader.Add(_xpDeltaLbl);

            var xpShell = new VisualElement { name = "SpaceXpBottomLeftShell" };
            xpShell.pickingMode = PickingMode.Ignore;
            xpShell.AddToClassList("space-xp-dock__shell");
            _xpBottomDock.Add(xpShell);

            var xpChamber = new VisualElement { name = "KillHudXpTrack" };
            xpChamber.pickingMode = PickingMode.Ignore;
            xpChamber.AddToClassList("space-xp-dock__chamber");
            xpShell.Add(xpChamber);

            _xpPlasmaBar = new KillXpPlasmaBarElement();
            xpChamber.Add(_xpPlasmaBar);

            var xpLabelRow = new VisualElement { name = "KillHudXpLabelRow" };
            xpLabelRow.pickingMode = PickingMode.Ignore;
            xpLabelRow.AddToClassList("kill-hud__xp-label-row");
            xpChamber.Add(xpLabelRow);

            _xpMainLbl = new Label("NV.1 · EXP: 0 / 100 [ 0% ]");
            _xpMainLbl.pickingMode = PickingMode.Ignore;
            _xpMainLbl.AddToClassList("kill-hud__xp-main");
            xpLabelRow.Add(_xpMainLbl);

            var xpBezel = new VisualElement { name = "SpaceXpBottomLeftBezel" };
            xpBezel.pickingMode = PickingMode.Ignore;
            xpBezel.AddToClassList("space-xp-dock__bezel");
            if (LoadedXpBarBezelTexture != null)
            {
                xpBezel.style.backgroundImage = new StyleBackground(LoadedXpBarBezelTexture);
                xpBezel.style.unitySliceLeft = 140;
                xpBezel.style.unitySliceRight = 140;
                xpBezel.style.unitySliceTop = 38;
                xpBezel.style.unitySliceBottom = 38;
                xpBezel.style.unitySliceScale = 0.28f;
            }
            xpShell.Add(xpBezel);
        }

        private static Sprite GetOrCreateTopBannerSprite(Texture2D tex)
        {
            if (tex == null) return null;
            if (_cachedTopBannerSprite != null && _cachedTopBannerSprite.texture == tex)
                return _cachedTopBannerSprite;

            float w = tex.width;
            float h = tex.height;
            float topPx = Mathf.Round(h * TopBannerCropTopFraction);
            float botPx = Mathf.Round(h * TopBannerCropBottomFraction);
            float cropH = Mathf.Clamp(botPx - topPx, 32f, h);
            float unityY = Mathf.Clamp(h - botPx, 0f, h - cropH);

            _cachedTopBannerSprite = Sprite.Create(
                tex,
                new Rect(0f, unityY, w, cropH),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            return _cachedTopBannerSprite;
        }

        private void BuildPopupPool()
        {
            _popupPool.Clear();
            for (int i = 0; i < PopupPoolCapacity; i++)
            {
                var root = new VisualElement { name = $"HardcoreKillPopup_{i}" };
                root.pickingMode = PickingMode.Ignore;
                root.AddToClassList("kill-popup");
                root.style.display = DisplayStyle.None;

                var head = new Label("ABATE!");
                head.pickingMode = PickingMode.Ignore;
                head.AddToClassList("kill-popup__headline");
                root.Add(head);

                var coins = new Label("+85 SOB");
                coins.pickingMode = PickingMode.Ignore;
                coins.AddToClassList("kill-popup__sub");
                root.Add(coins);

                var xp = new Label("+55 XP!");
                xp.pickingMode = PickingMode.Ignore;
                xp.AddToClassList("kill-popup__sub");
                root.Add(xp);

                var crit = new Label("[ CRÍTICO! ]");
                crit.pickingMode = PickingMode.Ignore;
                crit.AddToClassList("kill-popup__crit");
                root.Add(crit);

                var combo = new Label("×2 COMBO");
                combo.pickingMode = PickingMode.Ignore;
                combo.AddToClassList("kill-popup__combo");
                root.Add(combo);

                _floatLayer.Add(root);
                _popupPool.Add(new GroupedKillPopupSlot
                {
                    Root = root,
                    HeadlineLbl = head,
                    CoinsLbl = coins,
                    XpLbl = xp,
                    CritLbl = crit,
                    ComboLbl = combo
                });
            }
        }

        private long _lastSyncedUnconsolidatedXp = -1L;
        private float _lastSyncedConsolidatedFill = -1f;

        /// <summary>
        /// Mantém a Barra de XP do canto inferior esquerdo sempre sincronizada com o nível, EXP e faixa não consolidada do Herói.
        /// </summary>
        public void SyncLiveHeroXp(
            int heroLevel,
            int currentXp,
            int maxXp,
            float consolidatedFill01 = -1f,
            long unconsolidatedXp = 0L)
        {
            int safeLv = Mathf.Max(1, heroLevel);
            int safeMax = Mathf.Max(1, maxXp);
            int safeCur = Mathf.Clamp(currentXp, 0, safeMax);
            long safeUncons = Math.Max(0L, unconsolidatedXp);
            float safeConsFill = consolidatedFill01 < 0f
                ? Mathf.Clamp01(safeCur / (float)safeMax)
                : Mathf.Clamp01(consolidatedFill01);

            if (safeLv == _lastSyncedLevel
                && safeCur == _lastSyncedXp
                && safeMax == _lastSyncedMaxXp
                && safeUncons == _lastSyncedUnconsolidatedXp
                && Mathf.Abs(safeConsFill - _lastSyncedConsolidatedFill) < 0.0005f)
            {
                return;
            }

            bool firstSync = _lastSyncedLevel < 0;
            bool leveledUp = !firstSync && safeLv > _lastSyncedLevel;
            bool gainedXp = !firstSync && (leveledUp || safeCur > _lastSyncedXp);

            _lastSyncedLevel = safeLv;
            _lastSyncedXp = safeCur;
            _lastSyncedMaxXp = safeMax;
            _lastSyncedUnconsolidatedXp = safeUncons;
            _lastSyncedConsolidatedFill = safeConsFill;

            ApplyXpBarReadout(safeLv, safeCur, safeMax, xpGain: 0, levelsGained: leveledUp ? 1 : 0,
                triggerImpactPulse: gainedXp, snapImmediate: firstSync, preserveActiveDelta: _xpDeltaTimer > 0f,
                consolidatedFill01: safeConsFill, unconsolidatedXp: safeUncons);
        }

        private void ApplyXpBarReadout(
            int heroLevel,
            int currentXp,
            int maxXp,
            int xpGain,
            int levelsGained,
            bool triggerImpactPulse,
            bool snapImmediate,
            bool preserveActiveDelta,
            float consolidatedFill01 = -1f,
            long unconsolidatedXp = 0L)
        {
            var ptBr = CultureInfo.GetCultureInfo("pt-BR");
            int safeLv = Mathf.Max(1, heroLevel);
            int safeMaxXp = Mathf.Max(1, maxXp);
            int safeCurXp = Mathf.Clamp(currentXp, 0, safeMaxXp);
            float fill01 = Mathf.Clamp01(safeCurXp / (float)safeMaxXp);
            float consFill = consolidatedFill01 < 0f ? fill01 : Mathf.Clamp(consolidatedFill01, 0f, fill01);
            int pct = Mathf.Clamp(Mathf.RoundToInt(fill01 * 100f), 0, 100);

            string lvWord = LocalizationCatalog.T("NV.", "LV.");
            _xpHeaderLbl.text = unconsolidatedXp > 0L
                ? LocalizationCatalog.T(
                    $"✦ {lvWord}{safeLv} · EXP (+{unconsolidatedXp.ToString("N0", ptBr)} PENDENTE)",
                    $"✦ {lvWord}{safeLv} · EXP (+{unconsolidatedXp:N0} UNSAVED)")
                : $"✦ {lvWord}{safeLv} · EXP";
            _xpMainLbl.text = $"{lvWord}{safeLv} · EXP: {safeCurXp.ToString("N0", ptBr)} / {safeMaxXp.ToString("N0", ptBr)} [ {pct}% ]";

            if (levelsGained > 0)
            {
                _xpDeltaLbl.text = xpGain > 0
                    ? LocalizationCatalog.T($"+{xpGain} XP ★ SUBIU NÍVEL!", $"+{xpGain} XP ★ LEVEL UP!")
                    : LocalizationCatalog.T("★ SUBIU DE NÍVEL!", "★ LEVEL UP!");
                _xpDeltaTimer = XpDeltaHoldSeconds;
            }
            else if (xpGain > 0)
            {
                _xpDeltaLbl.text = $"+{xpGain} XP";
                _xpDeltaTimer = XpDeltaHoldSeconds;
            }
            else if (!preserveActiveDelta)
            {
                _xpDeltaLbl.text = unconsolidatedXp > 0L
                    ? LocalizationCatalog.T("EM RISCO · BASE", "AT RISK · BASE")
                    : $"{pct}%";
            }

            _xpPlasmaBar.SetXpProgress(
                fill01,
                triggerImpactPulse: triggerImpactPulse,
                leveledUp: levelsGained > 0,
                snapImmediate: snapImmediate,
                consolidatedFill01: consFill,
                unconsolidatedXp: unconsolidatedXp);
        }

        /// <summary>
        /// Dispara o Banner Hardcore Superior + Pulso na Barra de XP do Canto Inferior Esquerdo + Popup Flutuante Agrupado.
        /// </summary>
        public void ShowHardcoreKill(SpaceHardcoreKillEvent evt, Vector2? projectedPanelPos = null)
        {
            var ptBr = CultureInfo.GetCultureInfo("pt-BR");
            int safeMaxXp = Mathf.Max(1, evt.MaxXp);
            int safeCurXp = Mathf.Clamp(evt.CurrentXp, 0, safeMaxXp);
            int safeLv = Mathf.Max(1, evt.HeroLevel);

            _tagLbl.EnableInClassList("kill-hud__tag--boss", evt.IsBoss && !evt.IsPlayerShipBreakup);
            _tagLbl.EnableInClassList("kill-hud__tag--ship-alert", evt.IsPlayerShipBreakup);

            if (evt.IsPlayerShipBreakup)
            {
                bool hasCustomTitle = !string.IsNullOrWhiteSpace(evt.TargetName)
                    && !string.Equals(evt.TargetName, "NAVE-MÃE", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(evt.TargetName, "MOTHERSHIP", StringComparison.OrdinalIgnoreCase);
                _tagLbl.text = evt.XpLostOnDeath > 0L
                    ? LocalizationCatalog.T("NAVE DESTRUÍDA · XP PERDIDO!", "SHIP DESTROYED · XP LOST!")
                    : LocalizationCatalog.T("CASCO ROMPIDO!", "HULL BREACHED!");
                _targetLbl.text = hasCustomTitle
                    ? evt.TargetName.ToUpperInvariant()
                    : LocalizationCatalog.T("IA REGENERATIVA ATIVA", "REGEN AI ACTIVE");
                _coinsLbl.style.display = DisplayStyle.None;
                _dot1Lbl.style.display = DisplayStyle.None;
                _xpGainLbl.style.display = DisplayStyle.Flex;
                _dot2Lbl.style.display = DisplayStyle.Flex;
                _streakLbl.style.display = DisplayStyle.Flex;
                if (evt.XpLostOnDeath > 0L)
                {
                    string lvLostTag = evt.LevelsLostOnDeath > 0
                        ? LocalizationCatalog.T($" (-{evt.LevelsLostOnDeath} NV)", $" (-{evt.LevelsLostOnDeath} LV)")
                        : "";
                    _xpGainLbl.text = LocalizationCatalog.T(
                        $"-{evt.XpLostOnDeath.ToString("N0", ptBr)} XP PERDIDO{lvLostTag}",
                        $"-{evt.XpLostOnDeath:N0} XP LOST{lvLostTag}");
                    _streakLbl.text = LocalizationCatalog.T("RETORNE À NAVE-MÃE P/ SALVAR", "RETURN TO MOTHERSHIP TO SAVE");
                }
                else
                {
                    _xpGainLbl.text = LocalizationCatalog.T("PROTOCOLO EMERGÊNCIA", "EMERGENCY PROTOCOL");
                    _streakLbl.text = LocalizationCatalog.T("CASCO ESTABILIZADO", "HULL STABILIZED");
                }
                _critBadgeLbl.style.display = DisplayStyle.None;
            }
            else
            {
                _tagLbl.text = evt.IsBoss
                    ? LocalizationCatalog.T("★ ABATE ÉPICO!", "★ EPIC KILL!")
                    : LocalizationCatalog.T("ABATE!", "KILL!");
                string cleanTarget = string.IsNullOrWhiteSpace(evt.TargetName)
                    ? LocalizationCatalog.T("NAVE HOSTIL", "HOSTILE SHIP")
                    : evt.TargetName.ToUpperInvariant();
                _targetLbl.text = LocalizationCatalog.T($"{cleanTarget} DESTRUÍDO", $"{cleanTarget} DESTROYED");
                _coinsLbl.style.display = DisplayStyle.Flex;
                _dot1Lbl.style.display = DisplayStyle.Flex;
                _xpGainLbl.style.display = DisplayStyle.Flex;
                _dot2Lbl.style.display = DisplayStyle.Flex;
                _streakLbl.style.display = DisplayStyle.Flex;

                _coinsLbl.text = LocalizationCatalog.T($"+{evt.Coins.ToString("N0", ptBr)} SOB", $"+{evt.Coins:N0} SOB");
                _xpGainLbl.text = $"+{evt.XpGain} XP";
                _streakLbl.text = LocalizationCatalog.T($"SEQUÊNCIA ×{Mathf.Max(1, evt.Streak)}", $"STREAK ×{Mathf.Max(1, evt.Streak)}");
                _critBadgeLbl.text = LocalizationCatalog.T("[CRÍTICO]", "[CRITICAL]");
                _critBadgeLbl.style.display = evt.IsCrit ? DisplayStyle.Flex : DisplayStyle.None;
            }

            float consFillEvt = evt.UnconsolidatedXp > 0L
                ? Mathf.Clamp01(evt.ConsolidatedFill01)
                : Mathf.Clamp01(safeCurXp / (float)safeMaxXp);

            _lastSyncedLevel = safeLv;
            _lastSyncedXp = safeCurXp;
            _lastSyncedMaxXp = safeMaxXp;
            _lastSyncedUnconsolidatedXp = Math.Max(0L, evt.UnconsolidatedXp);
            _lastSyncedConsolidatedFill = consFillEvt;
            ApplyXpBarReadout(safeLv, safeCurXp, safeMaxXp, evt.XpGain, evt.LevelsGained,
                triggerImpactPulse: true, snapImmediate: evt.IsPlayerShipBreakup && evt.XpLostOnDeath > 0L, preserveActiveDelta: false,
                consolidatedFill01: consFillEvt, unconsolidatedXp: Math.Max(0L, evt.UnconsolidatedXp));

            FitBannerText();

            _hudModal.style.display = DisplayStyle.Flex;
            _hudModal.style.opacity = 1f;
            _hudModal.AddToClassList("kill-hud--active");
            _activeRemainingTimer = ModalAutoHideSeconds;
            _slamAnimAge = 0f;

            // Spawna o bloco agrupado flutuante sobre a explosão (zero salada de textos!)
            SpawnGroupedKillPopup(evt, projectedPanelPos);
        }

        private static float FitBannerFontSize(float availablePx, float weightedChars, float maxSize, float minSize)
        {
            if (weightedChars < 1f || availablePx <= 1f) return minSize;
            float perChar = availablePx / weightedChars;
            return Mathf.Clamp((perChar - BannerLetterSpacingPx) / BannerGlyphEm, minSize, maxSize);
        }

        private static string TruncateBannerText(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (maxChars < 4) maxChars = 4;
            if (text.Length <= maxChars) return text;
            return text.Substring(0, maxChars - 3).TrimEnd() + "...";
        }

        /// <summary>
        /// Ajusta o tamanho das fontes ao banner compacto: o texto nunca estoura a moldura
        /// (reduz a fonte e, em último caso, abrevia o alvo com reticências).
        /// </summary>
        private void FitBannerText()
        {
            const float titleMin = 8.5f;
            const float titleMax = 12f;
            const float tagScale = 1.12f;
            float titleAvail = _bannerWidthPx * (1f - 2f * BannerTitleZoneSideFraction) - 16f - 5f;
            string tag = _tagLbl.text ?? string.Empty;
            string target = _targetLbl.text ?? string.Empty;
            float tagWeight = tag.Length * tagScale;
            float minPerChar = titleMin * BannerGlyphEm + BannerLetterSpacingPx;
            int maxTargetChars = Mathf.FloorToInt(titleAvail / minPerChar - tagWeight);
            if (target.Length > maxTargetChars)
            {
                target = TruncateBannerText(target, maxTargetChars);
                _targetLbl.text = target;
            }
            float titleFont = FitBannerFontSize(titleAvail, tagWeight + target.Length, titleMax, titleMin);
            _tagLbl.style.fontSize = titleFont * tagScale;
            _targetLbl.style.fontSize = titleFont;

            float rewardAvail = _bannerWidthPx * (1f - 2f * BannerRewardZoneSideFraction) - 6f;
            float rewardWeight = 0f;
            rewardWeight += AccumulateRewardWeight(_coinsLbl);
            rewardWeight += AccumulateRewardWeight(_xpGainLbl);
            rewardWeight += AccumulateRewardWeight(_streakLbl);
            rewardWeight += AccumulateRewardWeight(_critBadgeLbl);
            rewardWeight += AccumulateRewardWeight(_dot1Lbl) * 2.4f;
            rewardWeight += AccumulateRewardWeight(_dot2Lbl) * 2.4f;
            float rewardFont = FitBannerFontSize(rewardAvail, rewardWeight, 10f, 7.5f);
            _coinsLbl.style.fontSize = rewardFont;
            _xpGainLbl.style.fontSize = rewardFont;
            _streakLbl.style.fontSize = rewardFont;
            _critBadgeLbl.style.fontSize = rewardFont;
            _dot1Lbl.style.fontSize = rewardFont;
            _dot2Lbl.style.fontSize = rewardFont;
        }

        private static float AccumulateRewardWeight(Label lbl)
        {
            if (lbl == null || lbl.style.display == DisplayStyle.None) return 0f;
            return string.IsNullOrEmpty(lbl.text) ? 0f : 1f * lbl.text.Length;
        }

        private void SpawnGroupedKillPopup(SpaceHardcoreKillEvent evt, Vector2? projectedPanelPos)
        {
            GroupedKillPopupSlot slot = null;
            float oldestAge = -1f;
            for (int i = 0; i < _popupPool.Count; i++)
            {
                if (!_popupPool[i].Active)
                {
                    slot = _popupPool[i];
                    break;
                }
                if (_popupPool[i].Age > oldestAge)
                {
                    oldestAge = _popupPool[i].Age;
                    slot = _popupPool[i];
                }
            }
            if (slot == null) return;

            // Padrão determinístico alternado de deslocamento lateral/vertical para evitar empilhamento em abates simultâneos
            int jIdx = (_popupJitterCursor++) % 5;
            float[] jitterX = { 0f, -46f, 46f, -26f, 26f };
            float[] jitterY = { -28f, -54f, -44f, -72f, -64f };

            slot.Active = true;
            slot.Age = 0f;
            slot.WorldAnchor = evt.ExplosionWorldPos;
            slot.HasWorldAnchor = evt.ExplosionWorldPos.sqrMagnitude > 0.001f;
            slot.FallbackPanelPos = projectedPanelPos ?? new Vector2(960f, 460f);
            slot.ScreenJitterPx = new Vector2(jitterX[jIdx], jitterY[jIdx]);

            slot.HeadlineLbl.EnableInClassList("kill-popup__headline--boss", evt.IsBoss || evt.IsPlayerShipBreakup);
            if (evt.IsPlayerShipBreakup)
            {
                slot.HeadlineLbl.text = LocalizationCatalog.T("CASCO CRÍTICO!", "HULL CRITICAL!");
                slot.CoinsLbl.text = LocalizationCatalog.T("DESTROÇOS 3D EJETADOS", "3D DEBRIS SHATTERED");
                slot.CoinsLbl.style.display = DisplayStyle.Flex;
                slot.XpLbl.text = LocalizationCatalog.T("IA REGENERATIVA ATIVA", "REGEN AI ENGAGED");
                slot.XpLbl.style.display = DisplayStyle.Flex;
                slot.CritLbl.style.display = DisplayStyle.None;
                slot.ComboLbl.style.display = DisplayStyle.None;
            }
            else
            {
                slot.HeadlineLbl.text = evt.IsBoss
                    ? LocalizationCatalog.T("★ ABATE ÉPICO!", "★ EPIC KILL!")
                    : LocalizationCatalog.T("ABATE!", "KILL!");
                slot.CoinsLbl.text = LocalizationCatalog.T($"+{evt.Coins} SOB", $"+{evt.Coins} SOB");
                slot.CoinsLbl.style.display = evt.Coins > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                slot.XpLbl.text = $"+{evt.XpGain} XP!";
                slot.XpLbl.style.display = evt.XpGain > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                slot.CritLbl.text = LocalizationCatalog.T("[ CRÍTICO! ]", "[ CRITICAL! ]");
                slot.CritLbl.style.display = evt.IsCrit ? DisplayStyle.Flex : DisplayStyle.None;
                slot.ComboLbl.text = $"×{evt.Streak} COMBO";
                slot.ComboLbl.style.display = evt.Streak >= 2 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            slot.Root.style.display = DisplayStyle.Flex;
            ApplyPopupTransform(slot, slot.FallbackPanelPos);
        }

        public void HideImmediate()
        {
            _activeRemainingTimer = 0f;
            _slamAnimAge = 99f;
            _hudModal.RemoveFromClassList("kill-hud--active");
            _hudModal.style.display = DisplayStyle.None;
            for (int i = 0; i < _popupPool.Count; i++)
            {
                _popupPool[i].Active = false;
                _popupPool[i].Root.style.display = DisplayStyle.None;
            }
        }

        /// <summary>
        /// Atualiza animações em tempo real (unscaledDeltaTime) para funcionar lindamente inclusive
        /// durante o Slow-Motion 0.20x da Kill Cam!
        /// </summary>
        public void Tick(float unscaledDt, float panelWidth, Func<Vector3, (bool Visible, Vector2 PanelPos)> projectWorldToPanel)
        {
            float dt = Mathf.Clamp(unscaledDt, 0.001f, 0.08f);

            // Escala responsiva do banner superior (1024x190) e da barra de XP no canto inferior esquerdo
            if (panelWidth > 320f)
            {
                float targetW = Mathf.Clamp(panelWidth * BannerWidthFraction, BannerMinWidthPx, BannerMaxWidthPx);
                float targetH = targetW / TopBannerAspectRatio;
                _bannerWidthPx = targetW;
                _hudModal.style.width = targetW;
                _hudModal.style.height = targetH;
                _xpBottomDock.style.width = ComputeBottomLeftXpWidth(panelWidth);
            }

            // 0. Barra de XP Permanente no Canto Inferior Esquerdo: plasma 60fps sempre vivo!
            _xpPlasmaBar.TickAnimation(dt);
            _xpPlasmaBar.MarkDirtyRepaint();
            if (_xpDeltaTimer > 0f)
            {
                _xpDeltaTimer -= dt;
                if (_xpDeltaTimer <= 0f && _lastSyncedMaxXp > 0)
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(_lastSyncedXp / (float)_lastSyncedMaxXp) * 100f), 0, 100);
                    _xpDeltaLbl.text = $"{pct}%";
                }
            }

            // 1. Banner superior: slam de impacto + pulsação do selo [CRÍTICO] + auto-hide em 3.6s
            if (_activeRemainingTimer > 0f)
            {
                _activeRemainingTimer -= dt;
                _critPulseTime += dt;

                if (_slamAnimAge < SlamDurationSeconds)
                {
                    _slamAnimAge += dt;
                    float u = Mathf.Clamp01(_slamAnimAge / SlamDurationSeconds);
                    float sc;
                    float ty;
                    if (u < 0.55f)
                    {
                        float k = u / 0.55f;
                        sc = Mathf.Lerp(1.08f, 0.985f, k);
                        ty = Mathf.Lerp(-6f, 2f, k);
                    }
                    else
                    {
                        float k = (u - 0.55f) / 0.45f;
                        sc = Mathf.Lerp(0.985f, 1.0f, k);
                        ty = Mathf.Lerp(2f, 0f, k);
                    }
                    _hudModal.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    _hudModal.style.translate = new Translate(Length.Pixels(0f), Length.Pixels(ty));
                }
                else
                {
                    _hudModal.style.scale = new Scale(Vector3.one);
                    _hudModal.style.translate = new Translate(Length.Pixels(0f), Length.Pixels(0f));
                }

                if (_critBadgeLbl.style.display == DisplayStyle.Flex)
                {
                    float cp = 1.0f + Mathf.Sin(_critPulseTime * 10.5f) * 0.055f;
                    _critBadgeLbl.style.scale = new Scale(new Vector3(cp, cp, 1f));
                }

                if (_activeRemainingTimer <= 0f)
                {
                    _hudModal.RemoveFromClassList("kill-hud--active");
                    _hudModal.style.display = DisplayStyle.None;
                }
                else if (_activeRemainingTimer < ModalFadeOutSeconds)
                {
                    _hudModal.style.opacity = Mathf.Clamp01(_activeRemainingTimer / ModalFadeOutSeconds);
                }
                else
                {
                    _hudModal.style.opacity = 1f;
                }
            }

            // 2. Popups flutuantes agrupados (curva killPopupLifecycle de 1.85s)
            for (int i = 0; i < _popupPool.Count; i++)
            {
                var slot = _popupPool[i];
                if (!slot.Active) continue;

                slot.Age += dt;
                if (slot.Age >= PopupLifetimeSeconds)
                {
                    slot.Active = false;
                    slot.Root.style.display = DisplayStyle.None;
                    continue;
                }

                Vector2 anchor = slot.FallbackPanelPos;
                if (slot.HasWorldAnchor && projectWorldToPanel != null)
                {
                    var proj = projectWorldToPanel(slot.WorldAnchor);
                    if (proj.Visible)
                    {
                        anchor = proj.PanelPos;
                        slot.FallbackPanelPos = anchor;
                    }
                }
                ApplyPopupTransform(slot, anchor);
            }
        }

        private static void ApplyPopupTransform(GroupedKillPopupSlot slot, Vector2 panelPos)
        {
            float t = Mathf.Clamp01(slot.Age / PopupLifetimeSeconds);

            float opacity;
            float scale;
            float risePx;
            float rotDeg;

            if (t < 0.12f)
            {
                float u = t / 0.12f;
                float ease = 1f - (1f - u) * (1f - u);
                opacity = ease;
                scale = Mathf.Lerp(1.62f, 0.96f, ease);
                risePx = Mathf.Lerp(14f, -14f, ease);
                rotDeg = Mathf.Lerp(-6f, -4f, ease);
            }
            else if (t < 0.20f)
            {
                float u = (t - 0.12f) / 0.08f;
                opacity = 1f;
                scale = Mathf.Lerp(0.96f, 1.03f, u);
                risePx = Mathf.Lerp(-14f, -20f, u);
                rotDeg = -4f;
            }
            else if (t < 0.75f)
            {
                float u = (t - 0.20f) / 0.55f;
                opacity = 1f;
                scale = Mathf.Lerp(1.03f, 1.00f, u);
                risePx = Mathf.Lerp(-20f, -64f, u);
                rotDeg = Mathf.Lerp(-4f, -3f, u);
            }
            else
            {
                float u = (t - 0.75f) / 0.25f;
                opacity = 1f - u;
                scale = Mathf.Lerp(1.00f, 0.93f, u);
                risePx = Mathf.Lerp(-64f, -108f, u);
                rotDeg = Mathf.Lerp(-3f, -2f, u);
            }

            slot.Root.style.left = panelPos.x + slot.ScreenJitterPx.x - 105f;
            slot.Root.style.top = panelPos.y + slot.ScreenJitterPx.y + risePx - 34f;
            slot.Root.style.opacity = opacity;
            slot.Root.style.scale = new Scale(new Vector3(scale, scale, 1f));
            slot.Root.style.rotate = new Rotate(Angle.Degrees(rotDeg));
        }
    }
}
