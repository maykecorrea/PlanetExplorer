using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Geometria pura da barra lateral direita do inventário/ficha (16:9, 21:9 e 16:10).
    /// Sem dependência de cena: os testes EditMode validam que o painel não cobre a skill bar
    /// nem o minimapa depois do recuo do HUD (<see cref="RightInset"/>).
    /// </summary>
    public static class InventorySidebarLayout
    {
        public const float HorizontalMargin = 16f;
        public const float TopMargin = 16f;
        public const float MinWidth = 420f;
        public const float MaxWidth = 560f;
        public const float WidthFraction = 0.30f; // 1920 já satura em 560 (recuo do HUD = 584)
        public const float HudGap = 8f;

        public const float SkillBarWidth = 760f;
        public const float SkillBarHeight = 168f;
        public const float SkillBarBottom = 10f;
        public const float SkillBarClearance = 12f;

        public const float MinimapWidth = 220f;
        // Header "MINIMAPA" (28) + moldura quadrada frame_card_slot (220).
        public const float MinimapHeight = 248f;
        public const float MinimapRightMargin = 12f;
        public const float MinimapTopOffset = 48f;

        public const float QuestCardWidth = 300f;
        // 48 + 248 + 12 de folga sob o minimapa.
        public const float QuestCardTopOffset = 308f;
        public const float ConsumableColWidth = 58f;
        public const float ConsumableColHeight = 256f;
        public const float ConsumableRightMargin = 16f;
        public const float ConsumableBottom = 20f;

        public struct Rect
        {
            public float Left;
            public float Bottom;
            public float Width;
            public float Height;
            public float BottomMargin;
            public float TopMargin;
            /// <summary>Quanto o HUD da direita (minimapa, missões, DPS) deve recuar para não ficar sob a barra.</summary>
            public float RightInset;
        }

        public static Rect Compute(float screenWidth, float screenHeight)
        {
            screenWidth = Mathf.Max(1f, screenWidth);
            screenHeight = Mathf.Max(1f, screenHeight);

            float width = Mathf.Clamp(screenWidth * WidthFraction, MinWidth, MaxWidth);
            width = Mathf.Min(width, Mathf.Max(MinWidth, screenWidth - 2f * HorizontalMargin));

            float left = screenWidth - HorizontalMargin - width;
            float skillBarRight = screenWidth * 0.5f + SkillBarWidth * 0.5f;
            float bottomMargin = HorizontalMargin;
            if (left < skillBarRight + SkillBarClearance)
                bottomMargin = SkillBarBottom + SkillBarHeight + SkillBarClearance;

            float topMargin = TopMargin;
            float height = Mathf.Max(120f, screenHeight - topMargin - bottomMargin);

            return new Rect
            {
                Left = left,
                Bottom = bottomMargin,
                Width = width,
                Height = height,
                BottomMargin = bottomMargin,
                TopMargin = topMargin,
                RightInset = HorizontalMargin + width + HudGap
            };
        }

        /// <summary>Passo da célula da grade 10×8 para caber na largura útil da barra, sem encostar no ícone/borda.</summary>
        public static float CellStepForWidth(float panelWidth)
        {
            float inner = Mathf.Max(0f, panelWidth - 36f);
            return Mathf.Clamp(Mathf.Floor(inner / 10f) - 2f, 32f, 40f);
        }

        public static bool Intersects(float ax, float ay, float aw, float ah, float bx, float by, float bw, float bh)
        {
            return ax < bx + bw && ax + aw > bx && ay < by + bh && ay + ah > by;
        }
    }
}
