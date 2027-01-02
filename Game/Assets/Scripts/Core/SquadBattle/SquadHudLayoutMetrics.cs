using System;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Rectangle in logical canvas coordinates with TOP-LEFT origin:
    /// (0, 0) is top-left, X increases right, Y increases down toward canvasHeight.
    /// Use <see cref="ToBottomLeftY"/> when converting to Unity bottom-left RectTransform coords.
    /// </summary>
    public readonly struct HudRect : IEquatable<HudRect>
    {
        public static readonly HudRect Empty = new HudRect(0f, 0f, 0f, 0f);

        public readonly float X;
        public readonly float Y;
        public readonly float Width;
        public readonly float Height;

        public HudRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float Left => X;
        public float Top => Y;
        public float Right => X + Width;
        public float Bottom => Y + Height;
        public float CenterX => X + Width * 0.5f;
        public float CenterY => Y + Height * 0.5f;
        public bool IsEmpty => Width <= 0f || Height <= 0f;

        /// <summary>
        /// Converts this rect's bottom edge to a bottom-left origin Y coordinate
        /// matching Unity uGUI RectTransform (anchorMin=anchorMax=pivot=(0,0)).
        /// The rect spans [ToBottomLeftY(canvasH), ToBottomLeftY(canvasH) + Height].
        /// </summary>
        public float ToBottomLeftY(float canvasH) => canvasH - (Y + Height);

        /// <summary>
        /// Returns anchoredPosition.y for a Unity uGUI RectTransform anchored at top edge (pivot.y = 1).
        /// </summary>
        public float ToAnchoredTopY() => -Y;

        /// <summary>
        /// Returns horizontal center offset relative to canvas center (anchor.x = 0.5, pivot.x = 0.5).
        /// </summary>
        public float ToCenterOffsetX(float canvasW) => CenterX - canvasW * 0.5f;

        public bool IsInsideCanvas(float canvasW, float canvasH, float tolerance = 0.01f)
        {
            if (IsEmpty)
                return true;

            float tol = tolerance > 0f ? tolerance : 0f;
            return Left >= -tol
                && Top >= -tol
                && Right <= canvasW + tol
                && Bottom <= canvasH + tol;
        }

        public bool Equals(HudRect other)
        {
            return X.Equals(other.X)
                && Y.Equals(other.Y)
                && Width.Equals(other.Width)
                && Height.Equals(other.Height);
        }

        public override bool Equals(object obj) => obj is HudRect other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + X.GetHashCode();
                hash = hash * 31 + Y.GetHashCode();
                hash = hash * 31 + Width.GetHashCode();
                hash = hash * 31 + Height.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(HudRect left, HudRect right) => left.Equals(right);
        public static bool operator !=(HudRect left, HudRect right) => !left.Equals(right);

        public override string ToString()
        {
            return $"({X:0.##}, {Y:0.##}, {Width:0.##}x{Height:0.##} | R={Right:0.##}, B={Bottom:0.##})";
        }
    }

    /// <summary>
    /// Logical canvas dimensions produced by Unity CanvasScaler ScaleWithScreenSize (1920x1080, match=0.5).
    /// </summary>
    public readonly struct HudCanvasSize
    {
        public readonly float Width;
        public readonly float Height;
        public readonly float ScaleFactor;

        public HudCanvasSize(float width, float height, float scaleFactor)
        {
            Width = width;
            Height = height;
            ScaleFactor = scaleFactor;
        }

        public override string ToString() => $"{Width:0.##}x{Height:0.##} (scale={ScaleFactor:0.####})";
    }

    /// <summary>
    /// Complete non-overlapping layout snapshot for SquadHud and TerraNovaRtsHudOverlay.
    /// All rects use top-left logical canvas coordinates (X right, Y down).
    /// </summary>
    public readonly struct SquadHudLayoutResult
    {
        public readonly float CanvasWidth;
        public readonly float CanvasHeight;
        public readonly bool IsCompactHeight;
        public readonly bool IsNarrowWidth;

        public readonly HudRect TopBar;
        public readonly float TopBarScale;

        public readonly HudRect TacticalBar;
        public readonly float TacticalBarScale;
        public readonly float TacticalRelayChipWidth;

        public readonly HudRect MinimapIsland;
        public readonly float MinimapInnerSize;
        public readonly float MinimapBezel;

        public readonly HudRect SelectionIsland;

        public readonly HudRect CommandIsland;
        public readonly float CommandSlotSize;

        public readonly HudRect HeroStrip;
        public readonly float HeroCardHeight;
        public readonly float HeroCardGap;
        public readonly float HeroStripScale;

        public readonly HudRect GlobalQueue;

        public readonly HudRect TerraNovaDock;
        public readonly float TerraNovaDockScale;

        public readonly HudRect TerraNovaBuildStrip;
        public readonly float TerraNovaBuildStripScale;

        public readonly HudRect TerraNovaEnemyBar;

        public readonly HudRect CenterHint;

        public SquadHudLayoutResult(
            float canvasWidth,
            float canvasHeight,
            bool isCompactHeight,
            bool isNarrowWidth,
            HudRect topBar,
            float topBarScale,
            HudRect tacticalBar,
            float tacticalBarScale,
            float tacticalRelayChipWidth,
            HudRect minimapIsland,
            float minimapInnerSize,
            float minimapBezel,
            HudRect selectionIsland,
            HudRect commandIsland,
            float commandSlotSize,
            HudRect heroStrip,
            float heroCardHeight,
            float heroCardGap,
            float heroStripScale,
            HudRect globalQueue,
            HudRect terraNovaDock,
            float terraNovaDockScale,
            HudRect terraNovaBuildStrip,
            float terraNovaBuildStripScale,
            HudRect terraNovaEnemyBar,
            HudRect centerHint)
        {
            CanvasWidth = canvasWidth;
            CanvasHeight = canvasHeight;
            IsCompactHeight = isCompactHeight;
            IsNarrowWidth = isNarrowWidth;
            TopBar = topBar;
            TopBarScale = topBarScale;
            TacticalBar = tacticalBar;
            TacticalBarScale = tacticalBarScale;
            TacticalRelayChipWidth = tacticalRelayChipWidth;
            MinimapIsland = minimapIsland;
            MinimapInnerSize = minimapInnerSize;
            MinimapBezel = minimapBezel;
            SelectionIsland = selectionIsland;
            CommandIsland = commandIsland;
            CommandSlotSize = commandSlotSize;
            HeroStrip = heroStrip;
            HeroCardHeight = heroCardHeight;
            HeroCardGap = heroCardGap;
            HeroStripScale = heroStripScale;
            GlobalQueue = globalQueue;
            TerraNovaDock = terraNovaDock;
            TerraNovaDockScale = terraNovaDockScale;
            TerraNovaBuildStrip = terraNovaBuildStrip;
            TerraNovaBuildStripScale = terraNovaBuildStripScale;
            TerraNovaEnemyBar = terraNovaEnemyBar;
            CenterHint = centerHint;
        }
    }

    /// <summary>
    /// Pure-Core responsive layout calculator for SquadHud and TerraNovaRtsHudOverlay.
    /// Models Unity CanvasScaler (ScaleWithScreenSize 1920x1080, matchWidthOrHeight = 0.5)
    /// and emits non-overlapping floating-island rects in top-left logical canvas coordinates.
    /// </summary>
    public static class SquadHudLayoutMetrics
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;
        public const float MatchWidthOrHeight = 0.5f;

        public const float OuterMargin = 12f;
        public const float SafeGap = 12f;

        public const float TopEdgeMargin = 4f;
        public const float TopBarHeight = SquadTopHudRules.TopBarHeight;
        public const float TopBarMaxWidth = SquadTopHudRules.TopBarMaxWidth;
        public const float TopBarWideSidePadding = 12f;
        public const float TopBarNarrowSidePadding = 8f;
        public const float TopBarNarrowPaddingThreshold = 1740f;

        public const float TopToTacticalGap = 4f;
        public const float TacticalBarTop = 52f;
        public const float TacticalBarHeight = 34f;
        public const float TacticalBarBaseWidth = 1248f;
        public const float TacticalBarBaseControlsWidth = 972f;
        public const float RelayChipGap = 6f;
        public const float RelayChipWidthWide = 132f;
        public const float RelayChipWidthThree = 114f;
        public const float RelayChipMultiBudgetWidth = 444f;
        public const float RelayChipMinWidth = 72f;

        public const float CompactHeightBreakpoint = 860f;
        public const float NarrowWidthBreakpoint = 1700f;

        public const float MinimapBezel = 12f;
        public const float MinimapInnerSizeNormal = 196f;
        public const float MinimapInnerSizeCompact = 160f;

        public const float CommandIslandWidth = 340f;
        public const float CommandIslandHeight = 212f;
        public const float CommandSlotSize = 42f;
        public const int CommandGridColumns = 4;
        public const int CommandGridRows = 3;

        public const float SelectionIslandHeight = 204f;
        public const float SelectionMinWidth = 440f;
        public const float SelectionMaxWidth = 760f;
        public const float MinIslandGap = 12f;

        public const int MaxHeroCards = 5;
        public const float LeftRailMargin = 12f;
        public const float LeftRailWidth = 224f;
        public const float HeroCardHeightBase = 56f;
        public const float HeroCardGapBase = 6f;
        public const float RailTopGap = 8f;
        public const float RailToMinimapGap = 12f;
        public const float HeroToQueueGap = 8f;
        public const float GlobalQueuePreferredHeight = 236f;
        public const float GlobalQueueMinComfortHeight = 64f;

        public const float TerraNovaDockBaseWidth = 1204f;
        public const float TerraNovaDockBaseHeight = 48f;
        public const float TerraNovaDockMinHeight = 34f;
        public const float DockToSelectionGap = 8f;

        public const float TerraNovaBuildStripBaseWidth = 1010f;
        public const float TerraNovaBuildStripBaseHeight = 44f;
        public const float TerraNovaBuildStripMinHeight = 30f;
        public const float BuildStripToDockGap = 8f;

        public const float TerraNovaEnemyBarMaxWidth = 460f;
        public const float TerraNovaEnemyBarHeight = 40f;
        public const float EnemyBarTopGap = 6f;

        public const float CenterHintMaxWidth = 640f;
        public const float CenterHintHeight = 34f;
        public const float CenterHintGap = 8f;

        /// <summary>
        /// Mirrors Unity CanvasScaler ScaleWithScreenSize (1920x1080, matchWidthOrHeight = 0.5):
        /// scale = Pow(screenW / 1920, 0.5) * Pow(screenH / 1080, 0.5).
        /// </summary>
        public static HudCanvasSize ComputeCanvasSize(float screenW, float screenH)
        {
            if (!IsPositiveFinite(screenW) || !IsPositiveFinite(screenH))
                return new HudCanvasSize(ReferenceWidth, ReferenceHeight, 1f);

            double scale = Math.Pow(screenW / (double)ReferenceWidth, MatchWidthOrHeight)
                * Math.Pow(screenH / (double)ReferenceHeight, 1.0 - MatchWidthOrHeight);
            float scaleF = (float)scale;
            if (!IsPositiveFinite(scaleF))
                return new HudCanvasSize(ReferenceWidth, ReferenceHeight, 1f);

            return new HudCanvasSize(screenW / scaleF, screenH / scaleF, scaleF);
        }

        /// <summary>
        /// Returns true when two non-empty rects overlap by more than <paramref name="tolerance"/> pixels
        /// on both axes. Touching edges are not considered overlapping.
        /// </summary>
        public static bool Overlaps(HudRect a, HudRect b, float tolerance = 0.01f)
        {
            if (a.IsEmpty || b.IsEmpty)
                return false;

            float tol = tolerance > 0f ? tolerance : 0f;
            return a.Left < b.Right - tol
                && a.Right > b.Left + tol
                && a.Top < b.Bottom - tol
                && a.Bottom > b.Top + tol;
        }

        /// <summary>
        /// Computes all non-overlapping HUD rects in top-left logical canvas coordinates.
        /// Hero count is clamped to [0, 5] and relay count to [0, +inf).
        /// Build strip is only materialized when both isTerraNovaActive and isBuildStripOpen are true.
        /// </summary>
        public static SquadHudLayoutResult Compute(
            float canvasWidth,
            float canvasHeight,
            int relayCount,
            int heroCount,
            bool hasGlobalQueue,
            bool isTerraNovaActive,
            bool isBuildStripOpen)
        {
            float cw = IsPositiveFinite(canvasWidth) ? canvasWidth : ReferenceWidth;
            float ch = IsPositiveFinite(canvasHeight) ? canvasHeight : ReferenceHeight;
            int relCount = relayCount > 0 ? relayCount : 0;
            int clampedHeroes = heroCount <= 0 ? 0 : Math.Min(heroCount, MaxHeroCards);
            bool isCompactHeight = ch < CompactHeightBreakpoint;
            bool isNarrowWidth = cw < NarrowWidthBreakpoint;

            // 1. TopBar: single sleek compact row (h = 42, max 820 centered, adaptive side padding on narrow widths).
            float topSidePad = cw < TopBarNarrowPaddingThreshold ? TopBarNarrowSidePadding : TopBarWideSidePadding;
            float topAvailW = Math.Max(0f, cw - topSidePad * 2f);
            float topW = Math.Min(TopBarMaxWidth, topAvailW);
            float topX = (cw - topW) * 0.5f;
            float topScale = Clamp(topW / TopBarMaxWidth, 0.52f, 1f);
            HudRect topBar = new HudRect(topX, TopEdgeMargin, topW, TopBarHeight);

            // 2. TacticalBar: hidden when SquadTopHudRules.ShowTacticalBar is false, reclaiming 38px vertically.
            float chipW = ComputeRelayChipWidth(relCount);
            bool showTacticalBar = SquadTopHudRules.ShowTacticalBar;
            HudRect tacticalBar;
            float tacScale;
            if (showTacticalBar)
            {
                float tacNaturalW = Math.Max(
                    TacticalBarBaseWidth,
                    TacticalBarBaseControlsWidth + relCount * (chipW + RelayChipGap));
                float tacAvailW = Math.Max(0f, cw - OuterMargin * 2f);
                float tacW = Math.Min(tacNaturalW, tacAvailW);
                float tacX = (cw - tacW) * 0.5f;
                float tacY = Math.Max(TacticalBarTop, topBar.Bottom + TopToTacticalGap);
                tacScale = tacNaturalW > 0f ? Clamp(tacW / tacNaturalW, 0.50f, 1f) : 1f;
                tacticalBar = new HudRect(tacX, tacY, tacW, TacticalBarHeight);
            }
            else
            {
                tacticalBar = HudRect.Empty;
                tacScale = 0f;
            }

            float topChromeBottom = !tacticalBar.IsEmpty ? tacticalBar.Bottom : topBar.Bottom;

            // 3. Three floating bottom islands (no full-width dead click-blocking slab).
            float bottomEdge = ch - OuterMargin;

            float minimapInner = isCompactHeight ? MinimapInnerSizeCompact : MinimapInnerSizeNormal;
            float minimapOuter = minimapInner + MinimapBezel * 2f;
            HudRect minimapIsland = new HudRect(
                OuterMargin,
                Math.Max(0f, bottomEdge - minimapOuter),
                minimapOuter,
                minimapOuter);

            float commandX = Math.Max(0f, cw - OuterMargin - CommandIslandWidth);
            HudRect commandIsland = new HudRect(
                commandX,
                Math.Max(0f, bottomEdge - CommandIslandHeight),
                CommandIslandWidth,
                CommandIslandHeight);

            // SelectionIsland dynamically centered between MinimapIsland.Right and CommandIsland.Left.
            float islandSpan = Math.Max(0f, commandIsland.Left - minimapIsland.Right);
            float maxSelW = Math.Max(0f, islandSpan - MinIslandGap * 2f);
            float selMin = Math.Min(SelectionMinWidth, maxSelW);
            float selW = Clamp(maxSelW, selMin, SelectionMaxWidth);
            float midIslandCenter = (minimapIsland.Right + commandIsland.Left) * 0.5f;
            float selX = midIslandCenter - selW * 0.5f;
            HudRect selectionIsland = new HudRect(
                selX,
                Math.Max(0f, bottomEdge - SelectionIslandHeight),
                selW,
                SelectionIslandHeight);

            // 4. Left rail: HeroStrip below top chrome, GlobalQueue below HeroStrip stopping >= 12px above MinimapIsland
            // (and SelectionIsland when a narrow/compact viewport places it inside the left rail X span).
            float railTop = topChromeBottom + RailTopGap;
            float leftRailRightBound = LeftRailMargin + LeftRailWidth;
            float railFloorTop = selectionIsland.Left < leftRailRightBound + SafeGap
                ? Math.Min(minimapIsland.Top, selectionIsland.Top)
                : minimapIsland.Top;
            float railBottomLimit = Math.Max(railTop, railFloorTop - RailToMinimapGap);
            float totalRailAvail = Math.Max(0f, railBottomLimit - railTop);

            float heroScale = 1f;
            float heroCardH = HeroCardHeightBase;
            float heroCardGap = HeroCardGapBase;
            HudRect heroStrip = HudRect.Empty;

            if (clampedHeroes > 0)
            {
                float rawHeroH = clampedHeroes * HeroCardHeightBase + (clampedHeroes - 1) * HeroCardGapBase;
                float queueReserve = hasGlobalQueue ? (HeroToQueueGap + GlobalQueueMinComfortHeight) : 0f;
                float maxHeroH = Math.Max(0f, totalRailAvail - queueReserve);
                if (rawHeroH > 0f && maxHeroH < rawHeroH)
                {
                    heroScale = Clamp(maxHeroH / rawHeroH, 0.50f, 1f);
                    if (rawHeroH * heroScale > totalRailAvail)
                        heroScale = Math.Max(0f, totalRailAvail / rawHeroH);
                }

                heroCardH = HeroCardHeightBase * heroScale;
                heroCardGap = HeroCardGapBase * heroScale;
                float heroH = clampedHeroes * heroCardH + (clampedHeroes - 1) * heroCardGap;
                if (heroH > 0f)
                    heroStrip = new HudRect(LeftRailMargin, railTop, LeftRailWidth, heroH);
            }

            HudRect globalQueue = HudRect.Empty;
            if (hasGlobalQueue)
            {
                float queueTop = !heroStrip.IsEmpty ? (heroStrip.Bottom + HeroToQueueGap) : railTop;
                float queueAvail = Math.Max(0f, railBottomLimit - queueTop);
                float queueH = Math.Min(GlobalQueuePreferredHeight, queueAvail);
                if (queueH > 0f)
                    globalQueue = new HudRect(LeftRailMargin, queueTop, LeftRailWidth, queueH);
            }

            // 5. Center horizontal corridor safe from MinimapIsland, left rail (HeroStrip/GlobalQueue), and CommandIsland.
            bool hasLeftRail = !heroStrip.IsEmpty || !globalQueue.IsEmpty;
            float leftRailRight = hasLeftRail ? (LeftRailMargin + LeftRailWidth) : 0f;
            float midSafeLeft = Math.Max(minimapIsland.Right, leftRailRight) + SafeGap;
            float midSafeRight = commandIsland.Left - SafeGap;
            float midAvailW = Math.Max(0f, midSafeRight - midSafeLeft);

            // 6. TerraNovaEnemyBar, TerraNovaDock, TerraNovaBuildStrip (only when Terra Nova is active).
            HudRect enemyBar = HudRect.Empty;
            HudRect dock = HudRect.Empty;
            float dockScale = 0f;
            HudRect buildStrip = HudRect.Empty;
            float buildStripScale = 0f;

            if (isTerraNovaActive)
            {
                float enemyW = Math.Min(TerraNovaEnemyBarMaxWidth, midAvailW);
                float enemyX = ClampCentered(midIslandCenter, enemyW, midSafeLeft, midSafeRight);
                float enemyY = topChromeBottom + EnemyBarTopGap;
                if (enemyW > 0f)
                    enemyBar = new HudRect(enemyX, enemyY, enemyW, TerraNovaEnemyBarHeight);

                float dockW = Math.Min(TerraNovaDockBaseWidth, midAvailW);
                dockScale = TerraNovaDockBaseWidth > 0f ? dockW / TerraNovaDockBaseWidth : 0f;
                float dockH = Clamp(TerraNovaDockBaseHeight * dockScale, TerraNovaDockMinHeight, TerraNovaDockBaseHeight);
                float verticalUpperLimit = (!enemyBar.IsEmpty ? enemyBar.Bottom : topChromeBottom) + CenterHintGap;
                float maxLowerChromeH = Math.Max(0f, (selectionIsland.Top - DockToSelectionGap) - verticalUpperLimit);
                if (dockH > maxLowerChromeH)
                    dockH = maxLowerChromeH;

                float dockX = ClampCentered(midIslandCenter, dockW, midSafeLeft, midSafeRight);
                float dockY = selectionIsland.Top - DockToSelectionGap - dockH;
                if (dockW > 0f && dockH > 0f)
                    dock = new HudRect(dockX, dockY, dockW, dockH);

                if (isBuildStripOpen && !dock.IsEmpty)
                {
                    float stripW = Math.Min(TerraNovaBuildStripBaseWidth, midAvailW);
                    buildStripScale = TerraNovaBuildStripBaseWidth > 0f ? stripW / TerraNovaBuildStripBaseWidth : 0f;
                    float stripH = Clamp(
                        TerraNovaBuildStripBaseHeight * buildStripScale,
                        TerraNovaBuildStripMinHeight,
                        TerraNovaBuildStripBaseHeight);
                    float maxStripH = Math.Max(0f, (dock.Top - BuildStripToDockGap) - verticalUpperLimit);
                    if (stripH > maxStripH)
                        stripH = maxStripH;

                    float stripX = ClampCentered(dock.CenterX, stripW, midSafeLeft, midSafeRight);
                    float stripY = dock.Top - BuildStripToDockGap - stripH;
                    if (stripW > 0f && stripH > 0f)
                        buildStrip = new HudRect(stripX, stripY, stripW, stripH);
                }
            }

            // 7. CenterHint: cleanly positioned inside the corridor between upper and lower center chrome.
            float upperBottom = !enemyBar.IsEmpty ? enemyBar.Bottom : topChromeBottom;
            float lowerTop;
            if (!buildStrip.IsEmpty)
                lowerTop = buildStrip.Top;
            else if (!dock.IsEmpty)
                lowerTop = dock.Top;
            else
                lowerTop = selectionIsland.Top;

            float hintTop = upperBottom + CenterHintGap;
            float hintBottomLimit = lowerTop - CenterHintGap;
            float hintAvailH = Math.Max(0f, hintBottomLimit - hintTop);
            float hintH = Math.Min(CenterHintHeight, hintAvailH);
            float hintW = Math.Min(CenterHintMaxWidth, midAvailW);
            float hintX = ClampCentered(midIslandCenter, hintW, midSafeLeft, midSafeRight);
            HudRect centerHint = (hintW > 0f && hintH > 0f)
                ? new HudRect(hintX, hintTop, hintW, hintH)
                : HudRect.Empty;

            return new SquadHudLayoutResult(
                cw,
                ch,
                isCompactHeight,
                isNarrowWidth,
                topBar,
                topScale,
                tacticalBar,
                tacScale,
                chipW,
                minimapIsland,
                minimapInner,
                MinimapBezel,
                selectionIsland,
                commandIsland,
                CommandSlotSize,
                heroStrip,
                heroCardH,
                heroCardGap,
                heroScale,
                globalQueue,
                dock,
                dockScale,
                buildStrip,
                buildStripScale,
                enemyBar,
                centerHint);
        }

        private static float ComputeRelayChipWidth(int relayCount)
        {
            if (relayCount <= 2)
                return RelayChipWidthWide;
            if (relayCount == 3)
                return RelayChipWidthThree;

            return Clamp(RelayChipMultiBudgetWidth / relayCount - RelayChipGap, RelayChipMinWidth, RelayChipWidthThree);
        }

        private static float ClampCentered(float desiredCenter, float width, float minLeft, float maxRight)
        {
            float maxLeft = maxRight - width;
            if (maxLeft <= minLeft)
                return minLeft;

            return Clamp(desiredCenter - width * 0.5f, minLeft, maxLeft);
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static bool IsPositiveFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }
    }
}
