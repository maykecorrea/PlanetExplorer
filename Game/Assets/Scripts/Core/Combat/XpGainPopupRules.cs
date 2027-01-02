using System;
using System.Globalization;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Pure-Core rules for the stylized enemy-defeat XP gain popup:
    /// resource identifiers, color constants, rapid multi-kill accumulation,
    /// animation curves, viewport-safe anchoring, and compact formatting.
    /// Zero UnityEngine, Backend, or Presentation dependencies.
    /// </summary>
    public static class XpGainPopupRules
    {
        public const string StyleSheetResourcePath = "UI/XpGainPopup";
        public const string IconResourcePath = "Textures/UI/panels/icon_xp";
        public const string StarGlintResourcePath = "Textures/UI/Common/icon_ui_star_ornament";
        public const string DisplayFontResourcePath = "Fonts/PlanetDiscoverCosmicTitle";

        public const float DefaultDuration = 2.15f;
        public const float LevelUpBonusDuration = 0.55f;
        public const float AccumulateWindow = 0.90f;
        public const float MaxTotalHold = 3.80f;

        public const float EnterDuration = 0.24f;
        public const float ExitDuration = 0.55f;
        public const float PulseDuration = 0.26f;

        public const float WorldAnchorTtlSeconds = 0.30f;
        public const float SquadFallbackDedupeSeconds = 0.12f;

        public const byte BackdropR = 8;
        public const byte BackdropG = 8;
        public const byte BackdropB = 9;
        public const float BackdropAlpha = 0.46f;

        public const byte CyanR = 158;
        public const byte CyanG = 245;
        public const byte CyanB = 255;

        public const byte GoldR = 255;
        public const byte GoldG = 219;
        public const byte GoldB = 122;

        private const float MergeAgeCapSeconds = 0.26f;
        private const float ShimmerDurationSeconds = 0.62f;
        private const float MaxDeltaStepSeconds = 0.05f;
        private const float EnterScalePeakTime01 = 0.68f;

        private const float TargetHeaderMinTopPx = 128f;
        private const float TargetHeaderMinTopRatio = 0.13f;
        private const float SkillDockReserveBottomPx = 220f;
        private const float BottomLeftXpNoticeRightPx = 570f;
        private const float BottomLeftXpNoticeBottomPx = 250f;
        private const float TopRightRailReserveWidthPx = 390f;
        private const float TopRightRailBottomPx = 620f;
        private const float HorizontalMarginPx = 150f;
        private const float CompactViewportThresholdPx = 400f;
        private const float CompactViewportMarginRatio = 0.20f;

        private const float FallbackViewportWidth = 1920f;
        private const float FallbackViewportHeight = 1080f;

        public struct AnchorPoint
        {
            public float X;
            public float Y;

            public AnchorPoint(float x, float y)
            {
                X = x;
                Y = y;
            }
        }

        public struct AnimationSample
        {
            public float Opacity;
            public float Scale;
            public float TranslateY;
            public float WingsScaleX;
            public float ShimmerProgress;
            public float StarScale;
            public float StarAngleDeg;

            public AnimationSample(
                float opacity,
                float scale,
                float translateY,
                float wingsScaleX,
                float shimmerProgress,
                float starScale,
                float starAngleDeg)
            {
                Opacity = opacity;
                Scale = scale;
                TranslateY = translateY;
                WingsScaleX = wingsScaleX;
                ShimmerProgress = shimmerProgress;
                StarScale = starScale;
                StarAngleDeg = starAngleDeg;
            }
        }

        public struct AccumulatorState
        {
            public int TotalXp;
            public int TotalJp;
            public int KillCount;
            public bool LeveledUp;
            public float Age;
            public float Duration;
            public float PulseAge;

            public bool IsActive =>
                KillCount > 0
                && TotalXp > 0
                && !float.IsNaN(Age)
                && !float.IsInfinity(Age)
                && !float.IsNaN(Duration)
                && !float.IsInfinity(Duration)
                && Duration > 0f
                && Age < Duration;
        }

        /// <summary>
        /// Starts a new XP popup or folds a rapid subsequent kill into the active popup.
        /// Returns <c>false</c> when <paramref name="xp"/> is non-positive.
        /// </summary>
        public static bool TryAccumulate(
            ref AccumulatorState state,
            int xp,
            int jp,
            bool leveledUp,
            out bool isFresh)
        {
            if (xp <= 0)
            {
                isFresh = false;
                return false;
            }

            int safeJp = jp > 0 ? jp : 0;
            bool invalidTiming = float.IsNaN(state.Age) || float.IsInfinity(state.Age)
                || float.IsNaN(state.Duration) || float.IsInfinity(state.Duration);
            bool inactive = state.KillCount <= 0 || state.TotalXp <= 0 || state.Duration <= 0f;
            bool expired = !invalidTiming && state.Age >= state.Duration;
            bool outsideWindow = !invalidTiming && state.Age > AccumulateWindow;

            if (inactive || invalidTiming || expired || outsideWindow)
            {
                state = new AccumulatorState
                {
                    TotalXp = xp,
                    TotalJp = safeJp,
                    KillCount = 1,
                    LeveledUp = leveledUp,
                    Age = 0f,
                    Duration = DefaultDuration + (leveledUp ? LevelUpBonusDuration : 0f),
                    PulseAge = 0f
                };
                isFresh = true;
                return true;
            }

            long nextXp = (long)state.TotalXp + xp;
            long nextJp = (long)state.TotalJp + safeJp;

            state.TotalXp = nextXp > int.MaxValue ? int.MaxValue : (int)nextXp;
            state.TotalJp = nextJp > int.MaxValue ? int.MaxValue : (int)nextJp;
            state.KillCount = state.KillCount < int.MaxValue ? state.KillCount + 1 : int.MaxValue;
            state.LeveledUp |= leveledUp;
            state.Age = Math.Min(Math.Max(0f, state.Age), MergeAgeCapSeconds);
            state.PulseAge = 0f;
            state.Duration = Math.Min(
                MaxTotalHold,
                DefaultDuration + (state.LeveledUp ? LevelUpBonusDuration : 0f));
            isFresh = false;
            return true;
        }

        /// <summary>
        /// Advances the accumulator using clamped unscaled delta time.
        /// Returns <c>false</c> and resets <paramref name="state"/> once expired.
        /// </summary>
        public static bool StepAccumulator(ref AccumulatorState state, float unscaledDeltaTime)
        {
            if (state.KillCount <= 0
                || state.TotalXp <= 0
                || float.IsNaN(state.Duration)
                || float.IsInfinity(state.Duration)
                || state.Duration <= 0f)
            {
                state = default;
                return false;
            }

            float dt = (float.IsNaN(unscaledDeltaTime) || float.IsInfinity(unscaledDeltaTime))
                ? 0f
                : Clamp(unscaledDeltaTime, 0f, MaxDeltaStepSeconds);

            float safeAge = (float.IsNaN(state.Age) || float.IsInfinity(state.Age) || state.Age < 0f)
                ? 0f
                : state.Age;
            float safePulseAge = (float.IsNaN(state.PulseAge) || float.IsInfinity(state.PulseAge) || state.PulseAge < 0f)
                ? 0f
                : state.PulseAge;

            safeAge += dt;
            safePulseAge += dt;

            if (safeAge >= state.Duration)
            {
                state = default;
                return false;
            }

            state.Age = safeAge;
            state.PulseAge = safePulseAge;
            return true;
        }

        /// <summary>
        /// Samples enter, hold levitation, exit, merge-pulse, shimmer sweep, and star glint motion.
        /// </summary>
        public static AnimationSample EvaluateAnimation(
            float age,
            float duration,
            float pulseAge,
            bool leveledUp)
        {
            float safeDuration = (float.IsNaN(duration) || float.IsInfinity(duration) || duration <= 0f)
                ? DefaultDuration
                : Math.Max(0.05f, duration);
            float safeAge = (float.IsNaN(age) || float.IsInfinity(age))
                ? 0f
                : Clamp(age, 0f, safeDuration);
            float safePulseAge = (float.IsNaN(pulseAge) || float.IsInfinity(pulseAge))
                ? PulseDuration
                : pulseAge;

            float enter = Math.Min(EnterDuration, safeDuration * 0.35f);
            float exit = Math.Min(ExitDuration, safeDuration * 0.45f);
            float remaining = safeDuration - safeAge;

            float opacity;
            float scale;
            float translateY;
            float wingsScaleX;

            if (safeAge < enter && enter > 0.0001f)
            {
                float t = Clamp01(safeAge / enter);
                float inv = 1f - t;
                float easeOut = 1f - inv * inv * inv;

                opacity = easeOut;
                wingsScaleX = easeOut;
                translateY = 20f * (1f - easeOut);

                if (t < EnterScalePeakTime01)
                {
                    float p = t / EnterScalePeakTime01;
                    float pInv = 1f - p;
                    float pEaseOut = 1f - pInv * pInv * pInv;
                    scale = 0.72f + (1.08f - 0.72f) * pEaseOut;
                }
                else
                {
                    float p = Clamp01((t - EnterScalePeakTime01) / (1f - EnterScalePeakTime01));
                    float smooth = p * p * (3f - 2f * p);
                    scale = 1.08f - 0.08f * smooth;
                }
            }
            else if (remaining <= exit && exit > 0.0001f)
            {
                float t = Clamp01(1f - (remaining / exit));
                float easeIn = t * t;

                opacity = 1f - easeIn;
                translateY = -16f - 22f * easeIn;
                scale = 1f - 0.06f * easeIn;
                wingsScaleX = 1f - 0.65f * easeIn;
            }
            else
            {
                float holdSpan = Math.Max(0.001f, safeDuration - enter - exit);
                float holdT = Clamp01((safeAge - enter) / holdSpan);

                opacity = 1f;
                scale = 1f;
                wingsScaleX = 1f;
                translateY = -16f * holdT;
            }

            // Avoid stacking the merge-bounce pulse on top of a fresh spawn's own enter overshoot.
            if (safePulseAge >= 0f
                && safePulseAge < PulseDuration
                && (safeAge >= enter || safePulseAge < safeAge - 0.001f))
            {
                float pt = Clamp01(safePulseAge / PulseDuration);
                scale *= 1f + 0.16f * (float)Math.Sin(Math.PI * pt);
            }

            float shimmerProgress = Clamp01(safeAge / ShimmerDurationSeconds);
            float normAge = Clamp01(safeAge / safeDuration);
            float starBase = leveledUp ? 1.12f : 1.0f;
            float starScale = starBase + 0.12f * (float)Math.Sin(safeAge * 5.0f);
            float starAngleDeg = 32f * normAge;

            return new AnimationSample(
                Clamp01(opacity),
                scale,
                translateY,
                wingsScaleX,
                shimmerProgress,
                starScale,
                starAngleDeg);
        }

        public static AnchorPoint ComputeDefaultScreenAnchor(float viewportW, float viewportH)
        {
            float w = SanitizeViewportDimension(viewportW, FallbackViewportWidth);
            float h = SanitizeViewportDimension(viewportH, FallbackViewportHeight);
            return new AnchorPoint(w * 0.50f, h * 0.21f);
        }

        /// <summary>
        /// Clamps a candidate screen-space anchor so the popup stays clear of the target HP bar,
        /// skill dock, bottom-left XP bar + HUD notices, top-right minimap/quest rail, and edges.
        /// </summary>
        public static AnchorPoint ClampSafeAnchor(float x, float y, float viewportW, float viewportH)
        {
            float w = SanitizeViewportDimension(viewportW, FallbackViewportWidth);
            float h = SanitizeViewportDimension(viewportH, FallbackViewportHeight);

            float safeX = (float.IsNaN(x) || float.IsInfinity(x)) ? w * 0.50f : x;
            float safeY = (float.IsNaN(y) || float.IsInfinity(y)) ? h * 0.21f : y;

            float marginX = w < CompactViewportThresholdPx
                ? Math.Max(0f, w * CompactViewportMarginRatio)
                : HorizontalMarginPx;
            float minX = marginX;
            float maxX = Math.Max(minX, w - marginX);
            safeX = Clamp(safeX, minX, maxX);

            float minY = Math.Max(TargetHeaderMinTopPx, h * TargetHeaderMinTopRatio);
            float maxY = h - SkillDockReserveBottomPx;
            if (minY > maxY)
            {
                safeY = h * 0.50f;
            }
            else
            {
                safeY = Clamp(safeY, minY, maxY);
            }

            if (w > TopRightRailReserveWidthPx
                && safeX > w - TopRightRailReserveWidthPx
                && safeY < TopRightRailBottomPx)
            {
                safeX = Clamp(w - TopRightRailReserveWidthPx, minX, maxX);
            }

            if (h > BottomLeftXpNoticeBottomPx
                && safeX < BottomLeftXpNoticeRightPx
                && safeY > h - BottomLeftXpNoticeBottomPx)
            {
                float safeBottomLimit = h - BottomLeftXpNoticeBottomPx;
                safeY = minY > maxY ? safeBottomLimit : Clamp(safeBottomLimit, minY, maxY);
            }

            return new AnchorPoint(safeX, safeY);
        }

        public static string FormatXpAmount(int xp)
        {
            return xp <= 0 ? "+0" : "+" + FormatGrouped(xp);
        }

        public static string FormatXpLabel(int xp)
        {
            return FormatXpAmount(xp) + " XP";
        }

        public static string FormatJpText(int jp)
        {
            return jp > 0 ? "+" + FormatGrouped(jp) + " JP" : string.Empty;
        }

        public static string FormatStreakBadge(int killCount)
        {
            return killCount > 1 ? "\u00D7" + killCount.ToString(CultureInfo.InvariantCulture) : string.Empty;
        }

        private static string FormatGrouped(int value)
        {
            if (value <= 0) return "0";

            string digits = value.ToString(CultureInfo.InvariantCulture);
            if (digits.Length <= 3) return digits;

            int separatorCount = (digits.Length - 1) / 3;
            char[] buffer = new char[digits.Length + separatorCount];
            int writeIndex = buffer.Length - 1;
            int digitsInGroup = 0;

            for (int i = digits.Length - 1; i >= 0; i--)
            {
                if (digitsInGroup == 3)
                {
                    buffer[writeIndex--] = ' ';
                    digitsInGroup = 0;
                }

                buffer[writeIndex--] = digits[i];
                digitsInGroup++;
            }

            return new string(buffer);
        }

        private static float SanitizeViewportDimension(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                return fallback;

            return value;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
