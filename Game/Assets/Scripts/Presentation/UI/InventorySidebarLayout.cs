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

        /// <summary>Padding interno do painel (escala 8/12/16) dentro da moldura ornamentada 9-slice.</summary>
        public const float FramePadding = 16f;
        /// <summary>frame_panel_main fatiado em 44 px na textura; 0.6 deixa a borda com ~12 px na tela.</summary>
        public const float FrameSliceScale = 0.6f;
        /// <summary>A grade 10x8 ocupa a largura da barra (sob medida, sem faixas vazias nas laterais).</summary>
        public const float MinCellStep = 32f;
        public const float MaxCellStep = 48f;
        public const float HeroPreviewMinHeight = 160f;
        public const float HeroPreviewMaxHeight = 240f;
        public const float HeroPreviewHeightFraction = 0.24f;

        public const float SkillBarWidth = 760f;
        public const float SkillBarHeight = 186f;
        public const float SkillBarBottom = 10f;
        public const float SkillBarClearance = 12f;

        public const float MinimapWidth = 220f;
        // Header "MINIMAPA" (28) + moldura quadrada frame_card_slot (220).
        public const float MinimapHeight = 248f;
        public const float MinimapRightMargin = 12f;
        public const float MinimapTopOffset = 48f;

        public const float QuestCardWidth = 408f;
        // Posicionado no topo direito (acima do dock lateral de itens), amplo e de leitura imediata.
        public const float QuestCardTopOffset = 18f;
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

        /// <summary>Altura do palco do herói (quadrado) para a altura útil da barra.</summary>
        public static float HeroPreviewHeight(float sidebarHeight)
        {
            return Mathf.Round(Mathf.Clamp(sidebarHeight * HeroPreviewHeightFraction, HeroPreviewMinHeight, HeroPreviewMaxHeight));
        }

        /// <summary>Passo da célula da grade 10×8 para preencher a largura útil da barra, sem encostar na borda.</summary>
        public static float CellStepForWidth(float panelWidth)
        {
            // Largura útil = painel - padding 16+16 - moldura da grade (padding 4+4, borda 1+1) - folga 4.
            float inner = Mathf.Max(0f, panelWidth - 46f);
            return Mathf.Clamp(Mathf.Floor(inner / 10f), MinCellStep, MaxCellStep);
        }

        /// <summary>
        /// Altura fixa acima/abaixo da grade dentro da barra: padding 16+16, cabeçalho (~62), abas (~85),
        /// topo do conteúdo (8), pílulas de peso/moedas (~44), margem da grade (4) e folga (12).
        /// </summary>
        public const float InventoryChromeHeight = 247f;

        /// <summary>Passo da célula que cabe na largura E na altura livre (as 8 linhas nunca precisam rolar).</summary>
        public static float CellStepFor(float panelWidth, float sidebarHeight, float heroPreviewHeight)
        {
            float byWidth = CellStepForWidth(panelWidth);
            float gridSpace = sidebarHeight - InventoryChromeHeight - heroPreviewHeight - 10f;
            float byHeight = Mathf.Floor(gridSpace / 8f);
            return Mathf.Clamp(Mathf.Min(byWidth, byHeight), MinCellStep, MaxCellStep);
        }

        public static bool Intersects(float ax, float ay, float aw, float ah, float bx, float by, float bw, float bh)
        {
            return ax < bx + bw && ax + aw > bx && ay < by + bh && ay + ah > by;
        }

        // ===== Layout Full Screen da Ficha / Inventário (100% da tela, sem meia tela) =====
        public const float FullScreenPadding = 16f;
        public const float FullScreenHeaderAndTabsHeight = 176f;
        public const float FullScreenLeftColumnFraction = 0.60f;
        public const float FullScreenMinCellStep = 34f;
        public const float FullScreenMaxCellStep = 176f;
        public const float FullScreenHeroStageMinSize = 240f;
        public const float FullScreenHeroStageMaxSize = 680f;

        /// <summary>Tamanho quadrado do palco 3D do herói na coluna direita em modo Full Screen.</summary>
        public static float FullScreenHeroStageSize(float screenWidth, float screenHeight)
        {
            float innerW = Mathf.Max(320f, screenWidth - 2f * FullScreenPadding);
            float rightW = innerW * (1f - FullScreenLeftColumnFraction) - 32f;
            float bodyH = Mathf.Max(260f, screenHeight - FullScreenHeaderAndTabsHeight - 2f * FullScreenPadding);
            // Reserva espaço vertical para barra de grupo, nome/nível/barras HP-MP no topo e botões de rotação abaixo do pedestal.
            float availH = bodyH - 215f;
            return Mathf.Round(Mathf.Clamp(Mathf.Min(rightW, availH), FullScreenHeroStageMinSize, FullScreenHeroStageMaxSize));
        }

        /// <summary>Passo de cada célula da grade 10×8 na coluna esquerda em modo Full Screen (preenchendo toda a área do inventário).</summary>
        public static float FullScreenCellStepFor(float screenWidth, float screenHeight)
        {
            var size = FullScreenCellSizeFor(screenWidth, screenHeight);
            return Mathf.Min(size.x, size.y);
        }

        /// <summary>Largura e altura de cada célula da grade 10×8 para ocupar 100% da área útil do inventário (sem faixas mortas).</summary>
        public static Vector2 FullScreenCellSizeFor(float screenWidth, float screenHeight)
        {
            float innerW = Mathf.Max(400f, screenWidth - 2f * FullScreenPadding);
            float leftW = innerW * FullScreenLeftColumnFraction - 24f;
            float bodyH = Mathf.Max(260f, screenHeight - FullScreenHeaderAndTabsHeight - 2f * FullScreenPadding);
            return CellSizeForContainer(leftW, bodyH);
        }

        /// <summary>Calcula (stepX, stepY) exatos para a grade 10×8 + moldura cósmica preencher toda a área livre de um container sem cortar.</summary>
        public static Vector2 CellSizeForContainer(float containerWidth, float containerHeight)
        {
            float usableW = Mathf.Max(320f, containerWidth - 36f);
            float usableH = Mathf.Max(256f, containerHeight - 36f);
            float stepX = Mathf.Clamp(Mathf.Floor(usableW / 10f), FullScreenMinCellStep, FullScreenMaxCellStep);
            float stepY = Mathf.Clamp(Mathf.Floor(usableH / 8f), FullScreenMinCellStep, FullScreenMaxCellStep);
            return new Vector2(stepX, stepY);
        }
    }
}
