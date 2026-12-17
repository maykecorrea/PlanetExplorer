using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Utilitários de escala lógica (1920×1080, match 0,5) e medidas de referência do trilho direito.
    /// O antigo bloco de saque no trilho direito abaixo do minimapa foi removido e substituído pelo
    /// Rastreador Cósmico AAA de Missões (<see cref="HudQuestTrackerCard.MountBelowMinimapRightRail"/>);
    /// as funções puras de escala e retângulos permanecem para compatibilidade com a suíte de layout.
    /// </summary>
    public static class LootFeedLayout
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        public const float Width = HudRightRailStyle.LootWidth;          // 480 = largura máxima de uma linha
        public const float RightMargin = HudRightRailStyle.RightMargin;  // 16
        public const float Top = HudRightRailStyle.LootTop;              // 336 (abaixo do minimapa)
        public const float TabHeight = HudRightRailStyle.LootTabHeight;  // 34
        public const float TabGap = HudRightRailStyle.PadS;              // 8
        public const float RowHeight = 72f;                              // 8 + slot 56 + 8 (uma linha de nome)
        public const float MaxRowWidth = Width;                          // 480: acima disso o nome quebra em 2 linhas
        public const float MinRowWidth = 196f;
        public const float RowPadLeft = HudRightRailStyle.PadM;          // 12
        public const float RowPadRight = HudRightRailStyle.PadL;         // 16
        public const float RowPadY = HudRightRailStyle.PadS;             // 8
        public const float SlotSize = 56f;
        public const float SlotGlowInset = 3f;
        public const float SlotIconInset = 3f;   // arte preenche o slot (~5% de folga)
        public const float SlotGap = HudRightRailStyle.PadM;             // 12
        public const float AmountGap = HudRightRailStyle.PadL;           // 16
        public const float NameFontSize = 22f;
        public const float AmountFontSize = 23f;
        /// <summary>Título pequeno ("EXPERIÊNCIA") acima do valor em linhas de XP/moeda.</summary>
        public const float RewardTitleFontSize = 13f;
        public const float NameLineHeight = 30f;
        public const float Chamfer = 11f;
        public const float RowGap = 6f;
        public const float MaxRows = 6f;
        public const float SlidePixels = 28f;
        /// <summary>Reserva inferior padrão = dock de itens + 16 px.</summary>
        public const float DefaultBottomReserve = HudRightRailStyle.DockBottom + HudRightRailStyle.DockHeight + HudRightRailStyle.PadL
                                                   + PlanetDiscover.Presentation.AutoAttackToggleButton.ReservedHeight; // t823u: espaço do botão de ataque automático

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
            public float TopOffset;
            public int Rows;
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

        /// <summary>Quantas linhas cabem entre o topo do feed e a reserva inferior (3..6).</summary>
        public static int RowsThatFit(float logicalH, float top, float bottomReserve)
        {
            float avail = logicalH - top - bottomReserve - TabHeight - TabGap + RowGap;
            int n = Mathf.FloorToInt(avail / (RowHeight + RowGap));
            return Mathf.Clamp(n, 3, (int)MaxRows);
        }

        /// <summary>Altura de uma linha com o nome em 1 ou 2 linhas de texto.</summary>
        public static float RowHeightForLines(int lines) =>
            Mathf.Max(RowHeight, 2f * RowPadY + Mathf.Max(1, lines) * NameLineHeight);

        /// <summary>Largura máxima do nome para a linha não passar de 380 px (resto: slot, quantidade, paddings).</summary>
        public static float NameMaxWidth(float amountWidth) =>
            MaxRowWidth - RowPadLeft - SlotSize - SlotGap - AmountGap - Mathf.Max(0f, amountWidth) - RowPadRight;

        /// <summary>Estimativa (sem fonte carregada) da largura de um texto em negrito.</summary>
        public static float EstimateTextWidth(string text, float fontSize)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float w = 0f;
            foreach (char c in text)
            {
                float k = c == ' ' ? 0.30f : (c == 'i' || c == 'l' || c == 'I' || c == '.' || c == ',' || c == '\'' || c == '|') ? 0.30f
                    : (c == 'm' || c == 'w' || c == 'M' || c == 'W') ? 0.86f : char.IsUpper(c) ? 0.68f : char.IsDigit(c) ? 0.58f : 0.56f;
                w += k * fontSize;
            }
            return w;
        }

        /// <summary>Quantas linhas o nome ocupa (1 ou 2; nunca reticências).</summary>
        public static int NameLines(string name, float amountWidth) =>
            EstimateTextWidth(name, NameFontSize) > NameMaxWidth(amountWidth) ? 2 : 1;

        public static float StackHeight(int rows) => TabHeight + TabGap + rows * RowHeight + Mathf.Max(0, rows - 1) * RowGap;

        public static Placement Compute(float screenWidth, float screenHeight, float rightInset = 0f,
            float top = Top, float bottomReserve = DefaultBottomReserve)
        {
            LogicalSize(screenWidth, screenHeight, out float lw, out float lh, out float scale);
            bool yield = HudRightRailStyle.YieldsToSidebar(rightInset); // inventário aberto: feed pausado/oculto
            int rows = yield ? 0 : RowsThatFit(lh, top, bottomReserve);
            float height = yield ? 0f : StackHeight(rows);
            float width = yield ? 0f : Width;
            return new Placement
            {
                Left = lw - RightMargin - rightInset - width,
                Bottom = lh - top - height,
                Width = width,
                Height = height,
                LogicalWidth = lw,
                LogicalHeight = lh,
                Scale = scale,
                TopOffset = top,
                Rows = rows
            };
        }

        /// <summary>Topo (px a partir do topo do painel) da linha i, abaixo da aba.</summary>
        public static float RowTop(int index) => TabHeight + TabGap + index * (RowHeight + RowGap);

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

        /// <summary>Minimapa das cenas de Khar-Dûn (HudRightRailStyle), em Y para cima.</summary>
        public static Rect RailMinimapRect(float logicalWidth, float logicalHeight, float rightInset)
        {
            var r = HudRightRailStyle.MinimapRect(logicalWidth, rightInset);
            return new Rect { Left = r.Left, Bottom = logicalHeight - r.Bottom, Width = r.Width, Height = r.Height };
        }

        /// <summary>Dock de itens (canto inferior-direito), em Y para cima.</summary>
        public static Rect RailDockRect(float logicalWidth, float logicalHeight, float rightInset)
        {
            var r = HudRightRailStyle.DockRect(logicalWidth, logicalHeight, rightInset);
            return new Rect { Left = r.Left, Bottom = logicalHeight - r.Bottom, Width = r.Width, Height = r.Height };
        }

        /// <summary>Espaço do toggle compacto de Atalhos (topo-direita), em Y para cima.</summary>
        public static Rect RailTopToggleRect(float logicalWidth, float logicalHeight, float rightInset)
        {
            // largura do botão ATALHOS atual (132) até o toggle « compacto entrar: reserva o maior
            float w = 132f;
            return new Rect { Left = logicalWidth - HudRightRailStyle.RightMargin - rightInset - w, Bottom = logicalHeight - HudRightRailStyle.TopToggleTop - HudRightRailStyle.TopToggleHeight, Width = w, Height = HudRightRailStyle.TopToggleHeight };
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
