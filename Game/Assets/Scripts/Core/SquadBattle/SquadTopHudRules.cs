using System;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Pure-Core layout, visibility, auto-fade, and alert-stacking rules for the
    /// minimalist Conquest / RTS top HUD bar.
    /// </summary>
    public static class SquadTopHudRules
    {
        public const float TopBarHeight = 42f;
        public const float TopBarMaxWidth = 820f;
        public const float TopBarCompactPadX = 12f;

        public const float TopBarMinWidth = 420f;
        public const float TopBarCrystalWidth = 92f;
        public const float TopBarMetalWidth = 88f;
        public const float TopBarOrganicWidth = 84f;
        public const float TopBarSupplyWidth = 96f;
        public const float TopBarWaveWidth = 116f;
        public const float TopBarIdleWorkersWidth = 66f;
        public const float TopBarSpeedWidth = 62f;
        public const float TopBarMenuWidth = 98f;
        public const float TopBarItemGap = 6f;
        public const float TopBarDividerSlotWidth = 13f;

        public static readonly bool ShowTacticalBar = false;
        public static readonly bool ShowSubRatesInTopBar = false;
        public static readonly bool ShowUpkeepBadge = false;
        public static readonly bool ShowClockInTopBar = false;
        public static readonly bool ShowManualWaveBadge = false;
        public static readonly bool ShowZeroIdleWorkers = false;
        public static readonly bool ShowSelectArmyButton = false;
        public static readonly bool ShowPauseButton = false;
        public static readonly bool ShowMusicVolumeButton = false;
        public static readonly bool ShowPopCapWarnChip = false;
        public static readonly bool ShowStartupShortcutsAlert = false;

        public const int MaxVisibleAlerts = 2;
        public const float CenterHintAutoFadeSeconds = 2.8f;

        public const float HazardBannerStackStep = 40f;
        public const float CenterHintStackStep = 38f;

        public static bool ShouldShowWaveBadge(bool autoWavesEnabled, int waveNumber, float secondsToNextWave)
        {
            return autoWavesEnabled;
        }

        public static bool ShouldShowIdleWorkersChip(int idleWorkerCount)
        {
            return idleWorkerCount > 0;
        }

        public static float ComputeTopBarContentWidth(bool showWave, bool showIdleWorkers)
        {
            float width = TopBarCompactPadX * 2f
                + TopBarCrystalWidth + TopBarItemGap
                + TopBarMetalWidth + TopBarItemGap
                + TopBarOrganicWidth
                + TopBarDividerSlotWidth
                + TopBarSupplyWidth
                + TopBarDividerSlotWidth
                + TopBarSpeedWidth + TopBarItemGap
                + TopBarMenuWidth;

            if (showWave)
                width += TopBarWaveWidth + TopBarItemGap;

            if (showIdleWorkers)
                width += TopBarIdleWorkersWidth + TopBarItemGap;

            if (showWave || showIdleWorkers)
                width += TopBarDividerSlotWidth;

            return Clamp(width, TopBarMinWidth, TopBarMaxWidth);
        }

        public static float ComputeAlertStackTopY(float baseBelowTopY, bool hazardActive, bool centerHintActive)
        {
            float y = baseBelowTopY;
            if (hazardActive)
                y += HazardBannerStackStep;
            if (centerHintActive)
                y += CenterHintStackStep;
            return y;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
