using System;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Matemática pura de posicionamento e altura do dock lateral de saque próximo no trilho direito
    /// (coordenadas lógicas top-down com referência 1920×1080 alinhadas a <c>HudRightRailStyle</c>).
    /// 100% C# puro sem dependência de UnityEngine.
    /// </summary>
    public static class GroundLootLateralLayoutRules
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        public const float RightMargin = 16f;
        public const float RailWidth = 336f;
        public const float MinimapBottomY = 380f;
        public const float Gap = 8f;
        public const float MinTopY = MinimapBottomY + Gap;
        public const float QuestFallbackBottomY = 388f;

        public const float BgmCollapsedTopY = 1018f;
        public const float BgmExpandedTopY = 940f;
        public const float BgmBottomMargin = 12f;
        public const float FallbackDockReserveRight = 114f;

        public const float HeaderHeight = 26f;
        public const float PrimaryRowHeight = 68f;
        public const float SecondaryRowHeight = 32f;
        public const float OverflowRowHeight = 20f;
        public const float RowGap = 4f;
        public const int MaxSecondaryRows = 3;
        public const float PanelPadY = 12f;
        public const float SingleCardHeight = 84f;

        private const float BgmCollapsedReserveFromBottom = ReferenceHeight - BgmCollapsedTopY;
        private const float BgmExpandedReserveFromBottom = ReferenceHeight - BgmExpandedTopY;

        /// <summary>Retângulo em coordenadas lógicas top-down (origem no canto superior esquerdo).</summary>
        public readonly struct DockRect
        {
            public readonly float Left;
            public readonly float Top;
            public readonly float Width;
            public readonly float Height;

            public float Right => Left + Width;
            public float Bottom => Top + Height;

            public DockRect(float left, float top, float width, float height)
            {
                Left = left;
                Top = top;
                Width = width;
                Height = height;
            }

            public bool Overlaps(DockRect other)
            {
                return Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;
            }
        }

        /// <summary>
        /// Define se o dock lateral de saque próximo deve ficar visível no quadro atual.
        /// Cede imediatamente espaço quando não há saque, há modal/mapa grande aberto ou a
        /// sidebar direita está aberta (<paramref name="rightInset"/> &gt; 0.5f).
        /// </summary>
        public static bool ShouldShowLateralLootDock(
            bool hasLoot,
            bool isModalOpen,
            bool isBigMapOpen,
            float rightInset)
        {
            if (!hasLoot || isModalOpen || isBigMapOpen)
                return false;

            if (float.IsNaN(rightInset) || float.IsInfinity(rightInset))
                return false;

            return rightInset <= 0.5f;
        }

        /// <summary>
        /// Estima a altura total do painel conforme a quantidade de itens próximos no chão.
        /// Para 0 ou 1 item retorna cartão compacto único (<see cref="SingleCardHeight"/> = 84f),
        /// sem sobrecarga de cabeçalho ou lista secundária; a partir de 2 itens exibe até
        /// <see cref="MaxSecondaryRows"/> linhas secundárias e contabiliza o excedente.
        /// </summary>
        public static float ComputeEstimatedPanelHeight(
            int totalLootCount,
            out int visibleSecondaryRows,
            out int overflowCount)
        {
            if (totalLootCount <= 1)
            {
                visibleSecondaryRows = 0;
                overflowCount = 0;
                return SingleCardHeight;
            }

            int secondaryTotal = totalLootCount - 1;
            visibleSecondaryRows = Math.Min(MaxSecondaryRows, secondaryTotal);
            overflowCount = Math.Max(0, secondaryTotal - visibleSecondaryRows);

            float height = PanelPadY
                + HeaderHeight
                + RowGap
                + PrimaryRowHeight
                + visibleSecondaryRows * (RowGap + SecondaryRowHeight);

            if (overflowCount > 0)
                height += RowGap + OverflowRowHeight;

            return height;
        }

        /// <summary>
        /// Calcula o retângulo final do dock no trilho lateral direito, logo abaixo de
        /// <c>HudQuestTrackerCard</c> (ou abaixo do minimapa quando o rastreador está oculto),
        /// deslocando à esquerda de <see cref="FallbackDockReserveRight"/> quando o dock
        /// fallback está presente e mantendo o limite inferior acima do player de BGM.
        /// Entradas não finitas (<c>NaN</c>/<c>Infinity</c>) ou viewports pequenos são
        /// normalizados com segurança sem gerar dimensões negativas.
        /// </summary>
        public static DockRect ComputeDockRect(
            float panelWidth,
            float panelHeight,
            float questBottomY,
            bool questVisible,
            bool rightRailHasFallbackDock,
            bool bgmExpanded,
            float stackOffsetY,
            float desiredHeight)
        {
            float canvasW = IsFinitePositive(panelWidth) ? panelWidth : ReferenceWidth;
            float canvasH = IsFinitePositive(panelHeight) ? panelHeight : ReferenceHeight;
            float safeDesiredH = IsFinitePositive(desiredHeight) ? desiredHeight : SingleCardHeight;
            float safeStackOffset = IsFinite(stackOffsetY) ? Math.Max(0f, stackOffsetY) : 0f;
            float safeQuestBottom = IsFinite(questBottomY) ? questBottomY : QuestFallbackBottomY;

            float rightReserve = RightMargin + (rightRailHasFallbackDock ? FallbackDockReserveRight : 0f);
            float maxAvailableWidth = Math.Max(0f, canvasW - rightReserve - RightMargin);
            float width = Math.Min(RailWidth, maxAvailableWidth);
            float left = Math.Max(0f, canvasW - rightReserve - width);

            float bgmReserve = (bgmExpanded ? BgmExpandedReserveFromBottom : BgmCollapsedReserveFromBottom) + BgmBottomMargin;
            float maxBottomY = Math.Max(0f, canvasH - bgmReserve);

            float anchorBelowY = questVisible ? safeQuestBottom : MinimapBottomY;
            float rawTop = Math.Max(MinTopY, anchorBelowY + Gap) + safeStackOffset;

            float top;
            float height;
            if (maxBottomY < MinTopY)
            {
                height = Math.Min(safeDesiredH, maxBottomY);
                top = Math.Max(0f, maxBottomY - height);
            }
            else
            {
                top = Math.Min(rawTop, maxBottomY);
                height = Math.Max(0f, Math.Min(safeDesiredH, maxBottomY - top));
            }

            return new DockRect(left, top, width, height);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinitePositive(float value)
        {
            return IsFinite(value) && value > 0f;
        }
    }
}
