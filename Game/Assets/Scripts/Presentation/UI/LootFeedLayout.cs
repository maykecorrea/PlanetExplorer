using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Posição do loot feed no espaço lógico do HUD (mesmo scaler 1920×1080, match 0,5).
    /// Esquerda, acima do chat e da barra de skills, fora do minimapa, do rastreador,
    /// da sidebar do inventário e do modal do baú (centro, 640 px).
    /// </summary>
    public static class LootFeedLayout
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        public const float Width = 340f;
        public const float LeftMargin = 28f;
        public const float Bottom = 188f;
        public const float RowHeight = 36f;
        public const float RowGap = 4f;
        public const float MaxRows = 10f;
        public const float SlidePixels = 14f;

        public const float ChatLeft = 12f;
        public const float ChatBottom = 12f;
        public const float ChatWidth = 410f;
        public const float ChatHeight = 152f;

        public const float PartyLeft = 12f;
        public const float PartyTopOffset = 54f;
        public const float PartyWidth = 276f;
        public const float PartyHeight = 246f;

        public const float ChestModalWidth = 640f;
        public const float ChestModalHeight = 520f;

        public struct Rect
        {
            public float Left, Bottom, Width, Height;
            public float Right => Left + Width;
            public float Top => Bottom + Height;
        }

        public struct Placement
        {
            public float Left;
            public float Bottom;
            public float Width;
            public float Height;
            public float LogicalWidth;
            public float LogicalHeight;
            public float Scale;
        }

        public static float ScaleFactor(float screenWidth, float screenHeight)
        {
            float sx = screenWidth / ReferenceWidth;
            float sy = screenHeight / ReferenceHeight;
            return Mathf.Lerp(sx, sy, 0.5f);
        }

        public static void LogicalSize(float screenWidth, float screenHeight, out float logicalW, out float logicalH, out float scale)
        {
            scale = ScaleFactor(screenWidth, screenHeight);
            if (scale < 0.0001f) scale = 1f;
            logicalW = screenWidth / scale;
            logicalH = screenHeight / scale;
        }

        public static Placement Compute(float screenWidth, float screenHeight)
        {
            LogicalSize(screenWidth, screenHeight, out float lw, out float lh, out float scale);
            float height = MaxRows * RowHeight + (MaxRows - 1f) * RowGap;
            float left = LeftMargin;
            float bottom = Bottom;
            // Em alturas lógicas mais baixas, mantém o vão sobre o chat / a skill bar.
            float minBottom = Mathf.Max(ChatBottom + ChatHeight + 16f, InventorySidebarLayout.SkillBarBottom + 10f);
            if (bottom < minBottom) bottom = minBottom;
            if (bottom + 80f > lh - 80f) bottom = Mathf.Max(minBottom, lh * 0.18f);

            return new Placement
            {
                Left = left,
                Bottom = bottom,
                Width = Width,
                Height = height,
                LogicalWidth = lw,
                LogicalHeight = lh,
                Scale = scale
            };
        }

        public static Rect ToRect(Placement p)
        {
            return new Rect { Left = p.Left, Bottom = p.Bottom, Width = p.Width, Height = p.Height };
        }

        public static bool Intersects(Rect a, Rect b)
        {
            return a.Left < b.Right && a.Right > b.Left && a.Bottom < b.Top && a.Top > b.Bottom;
        }

        public static Rect SkillBarRect(float logicalWidth)
        {
            float left = logicalWidth * 0.5f - InventorySidebarLayout.SkillBarWidth * 0.5f;
            return new Rect
            {
                Left = left,
                Bottom = InventorySidebarLayout.SkillBarBottom,
                Width = InventorySidebarLayout.SkillBarWidth,
                Height = InventorySidebarLayout.SkillBarHeight
            };
        }

        public static Rect ChatRect()
        {
            return new Rect { Left = ChatLeft, Bottom = ChatBottom, Width = ChatWidth, Height = ChatHeight };
        }

        public static Rect MinimapRect(float logicalWidth, float logicalHeight, float rightInset)
        {
            return new Rect
            {
                Left = logicalWidth - InventorySidebarLayout.MinimapRightMargin - InventorySidebarLayout.MinimapWidth - rightInset,
                Bottom = logicalHeight - InventorySidebarLayout.MinimapTopOffset - InventorySidebarLayout.MinimapHeight,
                Width = InventorySidebarLayout.MinimapWidth,
                Height = InventorySidebarLayout.MinimapHeight
            };
        }

        public static Rect QuestTrackerRect(float logicalWidth, float logicalHeight, float rightInset)
        {
            // Aion: âncora topo-direita (-12 - inset, -326), 216×138
            const float width = 216f;
            const float height = 138f;
            const float topOffset = 326f;
            const float rightMargin = 12f;
            return new Rect
            {
                Left = logicalWidth - rightMargin - width - rightInset,
                Bottom = logicalHeight - topOffset - height,
                Width = width,
                Height = height
            };
        }

        public static Rect PartyRect(float logicalHeight)
        {
            return new Rect
            {
                Left = PartyLeft,
                Bottom = logicalHeight - PartyTopOffset - PartyHeight,
                Width = PartyWidth,
                Height = PartyHeight
            };
        }

        public static Rect ChestModalRect(float logicalWidth, float logicalHeight)
        {
            return new Rect
            {
                Left = (logicalWidth - ChestModalWidth) * 0.5f,
                Bottom = (logicalHeight - ChestModalHeight) * 0.5f,
                Width = ChestModalWidth,
                Height = ChestModalHeight
            };
        }

        public static Rect InventorySidebarRect(float screenWidth, float screenHeight)
        {
            var geo = InventorySidebarLayout.Compute(screenWidth, screenHeight);
            float scale = ScaleFactor(screenWidth, screenHeight);
            if (scale < 0.0001f) scale = 1f;
            return new Rect
            {
                Left = geo.Left / scale,
                Bottom = geo.Bottom / scale,
                Width = geo.Width / scale,
                Height = geo.Height / scale
            };
        }
    }
}
