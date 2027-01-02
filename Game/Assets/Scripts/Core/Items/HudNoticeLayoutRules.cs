using System;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Pure-Core layout and backdrop rules for bottom-left HUD notices positioned
    /// directly above the XP bar (reference 1920x1080 bottom-left coordinates).
    /// Zero UnityEngine dependency.
    /// </summary>
    public static class HudNoticeLayoutRules
    {
        public const float BottomLeftMarginX = 18f;
        public const float ExpBarBottomMargin = 16f;
        public const float ExpBarTotalHeight = 72f;
        public const float GapAboveExpBar = 10f;
        public const float AnchorBottomY = ExpBarBottomMargin + ExpBarTotalHeight + GapAboveExpBar;

        public const float TranslucentBackdropAlpha = 0.36f;
        public const byte BackdropR = 8;
        public const byte BackdropG = 8;
        public const byte BackdropB = 9;

        public const float MinNoticeWidth = 320f;
        public const float MaxNoticeWidth = 540f;
        public const float NoticeHeight = 36f;

        public const float TextShadowOffsetX = 1f;
        public const float TextShadowOffsetY = -1f;
        public const float TextShadowAlpha = 0.72f;

        /// <summary>
        /// Computes a clamped notice strip width matching the XP bar width.
        /// Falls back to <see cref="MaxNoticeWidth"/> when <paramref name="expBarWidth"/>
        /// is not finite or &lt;= 1f.
        /// </summary>
        public static float ComputeNoticeWidth(float expBarWidth)
        {
            if (float.IsNaN(expBarWidth) || float.IsInfinity(expBarWidth) || expBarWidth <= 1f)
                return MaxNoticeWidth;

            return Math.Max(MinNoticeWidth, Math.Min(MaxNoticeWidth, expBarWidth));
        }

        /// <summary>
        /// Returns true when the given RGBA color represents a neutral, dark, lightly
        /// translucent borderless backdrop suitable for floating HUD notices.
        /// </summary>
        public static bool IsBorderlessTranslucentBackdrop(byte r, byte g, byte b, float alpha)
        {
            return alpha >= 0.20f
                && alpha <= 0.45f
                && (b - r) <= 2
                && Math.Max(r, Math.Max(g, b)) <= 24;
        }
    }
}
