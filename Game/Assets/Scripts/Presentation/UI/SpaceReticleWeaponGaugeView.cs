using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Indicador radial sutil AAA de carga das armas espaciais ao lado da mira central
    /// (<c>SpaceCenterReticleWrap</c>), 100% UI Toolkit (<see cref="Painter2D"/>),
    /// sem shaders extras, sem PNGs adicionais e com zero alocacao de GC por frame.
    /// </summary>
    public sealed class SpaceReticleWeaponGaugeView
    {
        public const float CanvasSizePx = 184f;
        private const float HalfCanvasPx = CanvasSizePx * 0.5f;
        private const float MinValidDimensionPx = 40f;

        private const float SideArcRadiusPx = 56f;
        private const float SideArcKickPx = 2.6f;
        private const float MineArcRadiusPx = 62f;
        private const float MineArcKickPx = 2.2f;

        private const float LaserStartDeg = 138f;
        private const float LaserEndDeg = 222f;

        private const float MissileStartDeg = 42f;
        private const float MissileEndDeg = -42f;
        private const float MissileGapDeg = 2.6f;
        private const int DefaultMissilePips = 5;

        private const float MineStartDeg = 114f;
        private const float MineEndDeg = 66f;
        private const float MineGapDeg = 1.8f;
        private const int DefaultMinePips = 7;

        private const float TrackWidthPx = 5.2f;
        private const float HairlineOffsetPx = 4.4f;
        private const float HairlineWidthPx = 1.0f;
        private const float OuterBloomWidthPx = 11.0f;
        private const float MidBloomWidthPx = 5.6f;
        private const int MicroArcPipThreshold = 7;
        private const float MicroOuterBloomWidthPx = 6.4f;
        private const float MicroMidBloomWidthPx = 3.4f;
        private const float GhostWakeWidthPx = 2.8f;
        private const float CoreWidthPx = 2.6f;
        private const float ReadyFlashWidthPx = 7.5f;

        private const float TipHaloRadiusPx = 4.6f;
        private const float TipCoreRadiusPx = 2.1f;

        private const float ChipFontSizePx = 9.5f;
        private const float SideChipInsetPx = 148f;
        private const float SideChipTopPx = 126f;
        private const float MineChipTopPx = 164f;
        private const float PipCoreCapInsetPx = 1.1f;
        private const float MinStrokeSweepDeg = 0.35f;
        private const float GhostThreshold = 0.005f;
        private const float FillTipThreshold = 0.005f;
        private const float FlashThreshold = 0.01f;
        private const float OpacityCacheEpsilon = 0.004f;
        private const float ColorCacheEpsilon = 0.004f;
        private const int MaxSupportedPips = 16;

        private static readonly Color TrackBaseColor = new Color(0.01f, 0.025f, 0.055f, 1f);
        private static readonly Color ReadyFlashColor = new Color(1.00f, 0.94f, 0.72f, 1f);
        private static readonly Color GhostWarmTint = new Color(1.00f, 0.96f, 0.86f, 1f);
        private static readonly Color ChipBgColor = new Color(4f / 255f, 7f / 255f, 14f / 255f, 0.70f);
        private static readonly Color ChipShadowColor = new Color(0f, 0f, 0f, 0.88f);

        private struct ChipCacheState
        {
            public int Pct;
            public bool Visible;
            public float Opacity;
            public float R;
            public float G;
            public float B;

            public void Invalidate()
            {
                Pct = -1;
                Visible = false;
                Opacity = -1f;
                R = -1f;
                G = -1f;
                B = -1f;
            }
        }

        private readonly SpaceReticleWeaponGaugeState _state = new SpaceReticleWeaponGaugeState();
        private readonly ArcPainter _arcPainter;
        private readonly Label _laserChip;
        private readonly Label _missileChip;
        private readonly Label _mineChip;

        private ChipCacheState _laserChipState;
        private ChipCacheState _missileChipState;
        private ChipCacheState _mineChipState;
        private bool _cachedRootVisible;
        private bool _hasPaintedArc;
        private SpaceReticleGaugeSnapshot _lastSnapshot;

        public VisualElement Root { get; }
        public bool IsVisible => _lastSnapshot.AnyVisible;
        public SpaceReticleGaugeSnapshot LastSnapshot => _lastSnapshot;

        public SpaceReticleWeaponGaugeView()
        {
            _laserChipState.Invalidate();
            _missileChipState.Invalidate();
            _mineChipState.Invalidate();

            Root = new VisualElement { name = "SpaceReticleWeaponGaugeRoot" };
            Root.pickingMode = PickingMode.Ignore;
            Root.style.position = Position.Absolute;
            Root.style.width = CanvasSizePx;
            Root.style.height = CanvasSizePx;
            Root.style.left = Length.Percent(50f);
            Root.style.top = Length.Percent(50f);
            Root.style.marginLeft = -HalfCanvasPx;
            Root.style.marginTop = -HalfCanvasPx;
            Root.style.flexShrink = 0f;
            Root.style.overflow = Overflow.Visible;
            Root.style.display = DisplayStyle.None;

            _arcPainter = new ArcPainter();
            Root.Add(_arcPainter);

            _laserChip = CreatePercentChip("SpaceReticleLaserPctChip");
            _laserChip.style.right = SideChipInsetPx;
            _laserChip.style.top = SideChipTopPx;
            Root.Add(_laserChip);

            _missileChip = CreatePercentChip("SpaceReticleMissilePctChip");
            _missileChip.style.left = SideChipInsetPx;
            _missileChip.style.top = SideChipTopPx;
            Root.Add(_missileChip);

            var mineChipRow = new VisualElement { name = "SpaceReticleMineChipRow" };
            mineChipRow.pickingMode = PickingMode.Ignore;
            mineChipRow.style.position = Position.Absolute;
            mineChipRow.style.left = 0f;
            mineChipRow.style.right = 0f;
            mineChipRow.style.top = MineChipTopPx;
            mineChipRow.style.alignItems = Align.Center;
            mineChipRow.style.overflow = Overflow.Visible;
            Root.Add(mineChipRow);

            _mineChip = CreatePercentChip("SpaceReticleMinePctChip");
            _mineChip.style.position = Position.Relative;
            _mineChip.style.flexShrink = 0f;
            mineChipRow.Add(_mineChip);
        }

        public void UpdateFrom(float dt, in SpaceReticleGaugeInput input)
        {
            SpaceReticleGaugeSnapshot snapshot = _state.Tick(dt, in input);
            _lastSnapshot = snapshot;

            bool anyVisible = snapshot.AnyVisible;
            if (anyVisible != _cachedRootVisible)
            {
                _cachedRootVisible = anyVisible;
                Root.style.display = anyVisible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!anyVisible)
                {
                    _arcPainter.Snapshot = snapshot;
                }
            }

            UpdateChip(_laserChip, ref _laserChipState, in snapshot.Laser);
            UpdateChip(_missileChip, ref _missileChipState, in snapshot.Missiles);
            UpdateChip(_mineChip, ref _mineChipState, in snapshot.Mines);

            if (snapshot.NeedsRepaint)
            {
                _arcPainter.Snapshot = snapshot;
                _arcPainter.MarkDirtyRepaint();
                _hasPaintedArc = anyVisible;
            }
        }

        public void Reset()
        {
            bool shouldRepaintArc = _hasPaintedArc
                || _cachedRootVisible
                || _lastSnapshot.AnyVisible
                || _arcPainter.Snapshot.AnyVisible;

            _state.Reset();
            _lastSnapshot = default;
            _cachedRootVisible = false;
            _hasPaintedArc = false;
            Root.style.display = DisplayStyle.None;

            ResetChip(_laserChip, ref _laserChipState);
            ResetChip(_missileChip, ref _missileChipState);
            ResetChip(_mineChip, ref _mineChipState);

            _arcPainter.Snapshot = default;
            if (shouldRepaintArc)
            {
                _arcPainter.MarkDirtyRepaint();
            }
        }

        private static Label CreatePercentChip(string elementName)
        {
            var lbl = new Label(string.Empty) { name = elementName };
            lbl.pickingMode = PickingMode.Ignore;
            lbl.style.position = Position.Absolute;
            lbl.style.display = DisplayStyle.None;
            lbl.style.opacity = 0f;
            lbl.style.marginLeft = 0f;
            lbl.style.marginRight = 0f;
            lbl.style.marginTop = 0f;
            lbl.style.marginBottom = 0f;
            lbl.style.paddingLeft = 4f;
            lbl.style.paddingRight = 4f;
            lbl.style.paddingTop = 1f;
            lbl.style.paddingBottom = 1f;
            lbl.style.backgroundColor = ChipBgColor;
            lbl.style.borderTopLeftRadius = 4f;
            lbl.style.borderTopRightRadius = 4f;
            lbl.style.borderBottomLeftRadius = 4f;
            lbl.style.borderBottomRightRadius = 4f;
            lbl.style.borderLeftWidth = 1f;
            lbl.style.borderRightWidth = 1f;
            lbl.style.borderTopWidth = 1f;
            lbl.style.borderBottomWidth = 1f;
            lbl.style.fontSize = ChipFontSizePx;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 2f,
                color = ChipShadowColor
            };
            return lbl;
        }

        private static void ResetChip(Label lbl, ref ChipCacheState cache)
        {
            cache.Invalidate();
            lbl.text = string.Empty;
            lbl.style.display = DisplayStyle.None;
            lbl.style.opacity = 0f;
        }

        private static void UpdateChip(
            Label lbl,
            ref ChipCacheState cache,
            in SpaceReticleGaugeChannelSnapshot ch)
        {
            bool visible = ch.Visible;
            if (visible != cache.Visible)
            {
                cache.Visible = visible;
                lbl.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (!visible) return;

            if (cache.Pct != ch.ChargePercentRounded)
            {
                cache.Pct = ch.ChargePercentRounded;
                lbl.text = ch.PercentText ?? string.Empty;
            }

            if (Mathf.Abs(ch.Opacity01 - cache.Opacity) > OpacityCacheEpsilon)
            {
                cache.Opacity = ch.Opacity01;
                lbl.style.opacity = ch.Opacity01;
            }

            if (Mathf.Abs(ch.ColorR - cache.R) > ColorCacheEpsilon
                || Mathf.Abs(ch.ColorG - cache.G) > ColorCacheEpsilon
                || Mathf.Abs(ch.ColorB - cache.B) > ColorCacheEpsilon)
            {
                cache.R = ch.ColorR;
                cache.G = ch.ColorG;
                cache.B = ch.ColorB;

                var borderCol = new Color(ch.ColorR, ch.ColorG, ch.ColorB, 0.36f);
                lbl.style.borderLeftColor = borderCol;
                lbl.style.borderRightColor = borderCol;
                lbl.style.borderTopColor = borderCol;
                lbl.style.borderBottomColor = borderCol;
                lbl.style.color = Color.Lerp(
                    new Color(ch.ColorR, ch.ColorG, ch.ColorB, 1f),
                    Color.white,
                    0.38f);
            }
        }

        private sealed class ArcPainter : VisualElement
        {
            public SpaceReticleGaugeSnapshot Snapshot;

            public ArcPainter()
            {
                name = "SpaceReticleWeaponArcCanvas";
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0f;
                style.top = 0f;
                style.width = CanvasSizePx;
                style.height = CanvasSizePx;
                generateVisualContent += OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                float w = contentRect.width;
                float h = contentRect.height;
                if (float.IsNaN(w) || float.IsNaN(h) || w < MinValidDimensionPx || h < MinValidDimensionPx)
                    return;

                if (!Snapshot.AnyVisible) return;

                var p = ctx.painter2D;
                var center = new Vector2(w * 0.5f, h * 0.5f);
                p.lineCap = LineCap.Round;

                if (Snapshot.Laser.Visible)
                {
                    DrawContinuousArc(
                        p,
                        center,
                        SideArcRadiusPx + Snapshot.Laser.Kick01 * SideArcKickPx,
                        LaserStartDeg,
                        LaserEndDeg,
                        ArcDirection.Clockwise,
                        in Snapshot.Laser);
                }

                if (Snapshot.Missiles.Visible)
                {
                    DrawSegmentedArc(
                        p,
                        center,
                        SideArcRadiusPx + Snapshot.Missiles.Kick01 * SideArcKickPx,
                        MissileStartDeg,
                        MissileEndDeg,
                        ArcDirection.CounterClockwise,
                        MissileGapDeg,
                        DefaultMissilePips,
                        in Snapshot.Missiles);
                }

                if (Snapshot.Mines.Visible)
                {
                    DrawSegmentedArc(
                        p,
                        center,
                        MineArcRadiusPx + Snapshot.Mines.Kick01 * MineArcKickPx,
                        MineStartDeg,
                        MineEndDeg,
                        ArcDirection.CounterClockwise,
                        MineGapDeg,
                        DefaultMinePips,
                        in Snapshot.Mines);
                }
            }

            private static void DrawContinuousArc(
                Painter2D p,
                Vector2 center,
                float radius,
                float startDeg,
                float endDeg,
                ArcDirection dir,
                in SpaceReticleGaugeChannelSnapshot ch)
            {
                float op = Mathf.Clamp01(ch.Opacity01);
                if (op <= 0.001f) return;

                float display01 = Mathf.Clamp01(ch.Display01);
                float ghost01 = Mathf.Clamp01(ch.Ghost01);
                float flash01 = Mathf.Clamp01(ch.ReadyFlash01);
                var baseCol = new Color(ch.ColorR, ch.ColorG, ch.ColorB, 1f);
                var coreCol = Color.Lerp(baseCol, Color.white, 0.20f);
                var ghostCol = Color.Lerp(baseCol, GhostWarmTint, 0.35f);

                DrawArcFrameAndRim(p, center, radius, startDeg, endDeg, dir, baseCol, op);

                if (display01 > FillTipThreshold)
                {
                    float fillEndDeg = Mathf.Lerp(startDeg, endDeg, display01);

                    // Camadas concentricas de bloom suave
                    DrawArcStroke(p, center, radius, startDeg, fillEndDeg, dir, OuterBloomWidthPx, WithAlpha(baseCol, 0.095f * op));
                    DrawArcStroke(p, center, radius, startDeg, fillEndDeg, dir, MidBloomWidthPx, WithAlpha(baseCol, 0.26f * op));
                }

                if (ghost01 > display01 + GhostThreshold)
                {
                    float ghostStartDeg = Mathf.Lerp(startDeg, endDeg, display01);
                    float ghostEndDeg = Mathf.Lerp(startDeg, endDeg, ghost01);
                    DrawArcStroke(p, center, radius, ghostStartDeg, ghostEndDeg, dir, GhostWakeWidthPx, WithAlpha(ghostCol, 0.36f * op));
                }

                if (display01 > FillTipThreshold)
                {
                    float fillEndDeg = Mathf.Lerp(startDeg, endDeg, display01);
                    DrawArcStroke(p, center, radius, startDeg, fillEndDeg, dir, CoreWidthPx, WithAlpha(coreCol, 0.96f * op));
                    DrawMeniscusPearl(p, center, radius, fillEndDeg, baseCol, op);
                }

                if (flash01 > FlashThreshold)
                {
                    DrawArcStroke(p, center, radius, startDeg, endDeg, dir, ReadyFlashWidthPx, WithAlpha(ReadyFlashColor, 0.28f * flash01 * op));
                }
            }

            private static void DrawSegmentedArc(
                Painter2D p,
                Vector2 center,
                float radius,
                float startDeg,
                float endDeg,
                ArcDirection dir,
                float gapDeg,
                int defaultPips,
                in SpaceReticleGaugeChannelSnapshot ch)
            {
                float op = Mathf.Clamp01(ch.Opacity01);
                if (op <= 0.001f) return;

                int pipCount = Mathf.Clamp(ch.MaxShots > 0 ? ch.MaxShots : defaultPips, 1, MaxSupportedPips);
                bool isMicroArc = pipCount >= MicroArcPipThreshold;
                float outerBloomWidth = isMicroArc ? MicroOuterBloomWidthPx : OuterBloomWidthPx;
                float midBloomWidth = isMicroArc ? MicroMidBloomWidthPx : MidBloomWidthPx;
                float totalSpan = Mathf.Abs(endDeg - startDeg);
                float sweepSign = endDeg >= startDeg ? 1f : -1f;
                float pipSpan = Mathf.Max(1.0f, (totalSpan - gapDeg * (pipCount - 1)) / pipCount);
                float maxInset = pipSpan * 0.22f;
                float insetDeg = Mathf.Min((PipCoreCapInsetPx / Mathf.Max(1f, radius)) * Mathf.Rad2Deg, maxInset);

                float display01 = Mathf.Clamp01(ch.Display01);
                float ghost01 = Mathf.Clamp01(ch.Ghost01);
                float flash01 = Mathf.Clamp01(ch.ReadyFlash01);
                float scaledDisplay = display01 * pipCount;
                float scaledGhost = ghost01 * pipCount;

                var baseCol = new Color(ch.ColorR, ch.ColorG, ch.ColorB, 1f);
                var coreCol = Color.Lerp(baseCol, Color.white, 0.20f);
                var ghostCol = Color.Lerp(baseCol, GhostWarmTint, 0.35f);
                var dimSlotCol = WithAlpha(baseCol, (ch.IsOverloaded ? 0.22f : 0.16f) * op);

                DrawArcFrameAndRim(p, center, radius, startDeg, endDeg, dir, baseCol, op);

                // Slots dim individuais + halo externo dos segmentos preenchidos
                for (int i = 0; i < pipCount; i++)
                {
                    float pStart = startDeg + sweepSign * i * (pipSpan + gapDeg);
                    float cStart = pStart + sweepSign * insetDeg;
                    float cEnd = pStart + sweepSign * (pipSpan - insetDeg);

                    DrawArcStroke(p, center, radius, cStart, cEnd, dir, CoreWidthPx, dimSlotCol);

                    float pipFill = Mathf.Clamp01(scaledDisplay - i);
                    if (pipFill > FillTipThreshold)
                    {
                        float fillEnd = Mathf.Lerp(cStart, cEnd, pipFill);
                        float bloomScale = (pipFill >= 0.995f || ch.IsOverloaded) ? 1.0f : 0.65f;
                        DrawArcStroke(p, center, radius, cStart, fillEnd, dir, outerBloomWidth, WithAlpha(baseCol, 0.095f * bloomScale * op));
                        DrawArcStroke(p, center, radius, cStart, fillEnd, dir, midBloomWidth, WithAlpha(baseCol, 0.26f * bloomScale * op));
                    }
                }

                // Rastro de gasto suave (ghost wake) + nucleo luminoso
                bool hasTip = false;
                float tipDeg = startDeg;
                for (int i = 0; i < pipCount; i++)
                {
                    float pStart = startDeg + sweepSign * i * (pipSpan + gapDeg);
                    float cStart = pStart + sweepSign * insetDeg;
                    float cEnd = pStart + sweepSign * (pipSpan - insetDeg);

                    float pipFill = Mathf.Clamp01(scaledDisplay - i);
                    float pipGhost = Mathf.Clamp01(scaledGhost - i);

                    if (pipGhost > pipFill + GhostThreshold)
                    {
                        float gStart = Mathf.Lerp(cStart, cEnd, pipFill);
                        float gEnd = Mathf.Lerp(cStart, cEnd, pipGhost);
                        DrawArcStroke(p, center, radius, gStart, gEnd, dir, GhostWakeWidthPx, WithAlpha(ghostCol, 0.36f * op));
                    }

                    if (pipFill > FillTipThreshold)
                    {
                        float fillEnd = Mathf.Lerp(cStart, cEnd, pipFill);
                        float coreAlpha = (pipFill >= 0.995f || ch.IsOverloaded) ? 0.96f : 0.76f;
                        DrawArcStroke(p, center, radius, cStart, fillEnd, dir, CoreWidthPx, WithAlpha(coreCol, coreAlpha * op));
                        hasTip = true;
                        tipDeg = fillEnd;
                    }
                }

                if (hasTip)
                {
                    DrawMeniscusPearl(p, center, radius, tipDeg, baseCol, op);
                }

                if (flash01 > FlashThreshold)
                {
                    DrawArcStroke(p, center, radius, startDeg, endDeg, dir, ReadyFlashWidthPx, WithAlpha(ReadyFlashColor, 0.28f * flash01 * op));
                }
            }

            private static void DrawArcFrameAndRim(
                Painter2D p,
                Vector2 center,
                float radius,
                float startDeg,
                float endDeg,
                ArcDirection dir,
                Color baseCol,
                float op)
            {
                DrawArcStroke(p, center, radius, startDeg, endDeg, dir, TrackWidthPx, WithAlpha(TrackBaseColor, 0.44f * op));
                DrawArcStroke(p, center, radius + HairlineOffsetPx, startDeg, endDeg, dir, HairlineWidthPx, WithAlpha(baseCol, 0.14f * op));
            }

            private static void DrawArcStroke(
                Painter2D p,
                Vector2 center,
                float radius,
                float startDeg,
                float endDeg,
                ArcDirection dir,
                float width,
                Color color)
            {
                if (color.a <= 0.001f || Mathf.Abs(endDeg - startDeg) < MinStrokeSweepDeg)
                    return;

                p.lineWidth = width;
                p.strokeColor = color;
                p.BeginPath();
                p.Arc(center, radius, Angle.Degrees(startDeg), Angle.Degrees(endDeg), dir);
                p.Stroke();
            }

            private static void DrawMeniscusPearl(
                Painter2D p,
                Vector2 center,
                float radius,
                float tipDeg,
                Color baseCol,
                float op)
            {
                float rad = tipDeg * Mathf.Deg2Rad;
                var tipPos = new Vector2(center.x + Mathf.Cos(rad) * radius, center.y + Mathf.Sin(rad) * radius);

                p.fillColor = WithAlpha(baseCol, 0.22f * op);
                p.BeginPath();
                p.Arc(tipPos, TipHaloRadiusPx, Angle.Degrees(0f), Angle.Degrees(360f), ArcDirection.Clockwise);
                p.ClosePath();
                p.Fill();

                var pearlCol = Color.Lerp(baseCol, Color.white, 0.65f);
                p.fillColor = WithAlpha(pearlCol, 0.98f * op);
                p.BeginPath();
                p.Arc(tipPos, TipCoreRadiusPx, Angle.Degrees(0f), Angle.Degrees(360f), ArcDirection.Clockwise);
                p.ClosePath();
                p.Fill();
            }

            private static Color WithAlpha(Color col, float alpha)
            {
                col.a = Mathf.Clamp01(alpha);
                return col;
            }
        }
    }
}
