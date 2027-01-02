using System;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Computed screen-space rectangle and scale factor for the enlarged build palette panel.
    /// Coordinates use top-left origin in reference canvas pixels.
    /// </summary>
    public readonly struct BuildPaletteRect
    {
        public readonly float Left;
        public readonly float Top;
        public readonly float Width;
        public readonly float Height;
        public readonly float Scale;

        public float Right => Left + Width;
        public float Bottom => Top + Height;

        public BuildPaletteRect(float left, float top, float width, float height, float scale)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
            Scale = scale;
        }
    }

    /// <summary>
    /// Pure-Core layout, icon resolution, formatting, and color-guard rules for the
    /// enlarged obsidian-and-gold Planetary Conquest / RTS Build Palette.
    /// </summary>
    public static class SquadBuildPaletteRules
    {
        public const string MineralsIconPath = "Textures/UI/Items/res_minerals";
        public const string MetalsIconPath = "Textures/UI/Items/res_metals";
        public const string BuildEmblemIconPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_build";
        public const string CloseIconPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";
        public const string DefenseTurretIconPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_defense_turret";

        public const int Columns = 3;
        public const int Rows = 3;
        public const int MaxVisibleCards = 9;

        public const float CardWidthBase = 280f;
        public const float CardHeightBase = 148f;
        public const float GridGapX = 12f;
        public const float GridGapY = 12f;

        public const float PanelPadX = 18f;
        public const float PanelPadTop = 60f;
        public const float PanelPadBottom = 18f;

        public const float PanelWidthBase = PanelPadX * 2f + Columns * CardWidthBase + (Columns - 1) * GridGapX;
        public const float PanelHeightBase = PanelPadTop + PanelPadBottom + Rows * CardHeightBase + (Rows - 1) * GridGapY;

        public static BuildPaletteRect ComputePaletteRect(
            float canvasW,
            float canvasH,
            float outerMargin = 14f,
            float topReserve = 96f)
        {
            float maxW = Math.Max(260f, canvasW - outerMargin * 2f);
            float maxH = Math.Max(180f, canvasH - outerMargin - topReserve);

            float scale = Math.Min(1f, Math.Min(maxW / PanelWidthBase, maxH / PanelHeightBase));
            scale = Math.Max(0.25f, scale);

            float w = PanelWidthBase * scale;
            float h = PanelHeightBase * scale;
            float left = canvasW - outerMargin - w;
            float top = canvasH - outerMargin - h;

            return new BuildPaletteRect(left, top, w, h, scale);
        }

        public static string ResolveBuildingIconPath(string buildingId, string iconKey, string thumbnailPath)
        {
            if (string.Equals(buildingId, "exp_torre", StringComparison.OrdinalIgnoreCase))
                return DefenseTurretIconPath;

            if (!string.IsNullOrWhiteSpace(iconKey))
                return iconKey.Trim();

            if (!string.IsNullOrWhiteSpace(thumbnailPath))
                return thumbnailPath.Trim();

            return BuildEmblemIconPath;
        }

        public static string ResolveDisplayTitle(string fullName)
        {
            return string.IsNullOrWhiteSpace(fullName) ? string.Empty : fullName.Trim();
        }

        public static bool ShouldShowBuildPalette(bool buildMenuOpen, bool hasWorkerSelected, int buildItemCount)
        {
            return buildMenuOpen && hasWorkerSelected && buildItemCount > 0;
        }

        public static string FormatSupplyOrFootprintTag(int supplyProvided, int footprintTiles)
        {
            if (supplyProvided > 0)
                return $"+{supplyProvided} Sup";

            if (footprintTiles > 0)
                return $"{footprintTiles}x{footprintTiles}";

            return string.Empty;
        }

        public static bool IsDarkBlueRgb(byte r, byte g, byte b, byte a)
        {
            return a > 0 && Math.Max(r, Math.Max(g, b)) <= 130 && (b - r) > 3;
        }
    }
}
