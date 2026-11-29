using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Geometria pura do cartão do tutorial introdutório. Evita cobrir o minimapa, o rastreador
    /// de missão, a barra de skills/prompt e a barra lateral direita do inventário (HudSafeArea).
    /// Medidas no espaço de referência 1920×1080 (o mesmo do CanvasScaler e do PanelSettings).
    /// </summary>
    public static class GameplayTutorialLayout
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        public const float StepCardWidth = 700f;
        public const float StepCardHeight = 540f;
        public const float SummaryCardWidth = 1360f; // 3 colunas (Movimento | Combate | Interface); termina antes do rastreador de missão
        public const float SummaryCardHeight = 760f;
        public const float ConfirmWidth = 620f;
        public const float ConfirmHeight = 390f;

        public const float Margin = 24f;

        // HUD compacto da Fase 1 (Khar-Dûn) — cartão de identidade (cabe no conteúdo, teto MaxCardWidth) e o dock
        // 760×168 (barras líquidas + EXP + 8 slots) com as asas por cima (+24).
        public const float ObjectiveWidth = 1180f;
        public const float ObjectiveHeight = 44f;
        public const float ObjectiveTop = 12f;
        public const float IdentityLeft = HudTopLeftLayout.Margin;
        public const float IdentityTop = HudTopLeftLayout.Margin;
        public const float IdentityWidth = HudTopLeftLayout.MaxCardWidth;
        public const float IdentityHeight = HudTopLeftLayout.CardHeight;
        public const float PromptWidth = 920f;
        public const float PromptHeight = 38f;
        public const float PromptBottom = 16f;
        public const float SkillDockWidth = InventorySidebarLayout.SkillBarWidth;
        public const float SkillDockHeight = InventorySidebarLayout.SkillBarHeight + 24f;
        public const float SkillDockBottom = InventorySidebarLayout.SkillBarBottom;

        // HUD Aion (quando presente): minimapa e cartão "Crônicas de ANU" à direita
        public const float MinimapWidth = InventorySidebarLayout.MinimapWidth;
        public const float MinimapHeight = InventorySidebarLayout.MinimapHeight;
        public const float MinimapRightMargin = InventorySidebarLayout.MinimapRightMargin;
        public const float MinimapTopOffset = InventorySidebarLayout.MinimapTopOffset;
        public const float QuestTrackerWidth = InventorySidebarLayout.QuestCardWidth;
        public const float QuestTrackerHeight = 160f;
        public const float QuestTrackerRight = 12f;
        public const float QuestTrackerTop = InventorySidebarLayout.QuestCardTopOffset;

        public struct Rect
        {
            public float Left;
            public float Bottom;
            public float Width;
            public float Height;
        }

        public static Rect ComputeCard(float screenWidth, float screenHeight, float rightInset, bool summary)
        {
            float w = summary ? SummaryCardWidth : StepCardWidth;
            float h = summary ? SummaryCardHeight : StepCardHeight;
            return Compute(screenWidth, screenHeight, rightInset, w, h);
        }

        public static Rect ComputeConfirm(float screenWidth, float screenHeight, float rightInset)
            => Compute(screenWidth, screenHeight, rightInset, ConfirmWidth, ConfirmHeight);

        public static Rect Compute(float screenWidth, float screenHeight, float rightInset, float cardWidth, float cardHeight)
        {
            screenWidth = Mathf.Max(1f, screenWidth);
            screenHeight = Mathf.Max(1f, screenHeight);
            rightInset = Mathf.Max(0f, rightInset);
            float bottomHud = Mathf.Max(PromptBottom + PromptHeight, SkillDockBottom + SkillDockHeight) + 16f;
            float topHud = Mathf.Max(ObjectiveTop + ObjectiveHeight, IdentityTop + IdentityHeight) + 12f;
            float availableH = Mathf.Max(120f, screenHeight - bottomHud - topHud);
            cardWidth = Mathf.Min(cardWidth, Mathf.Max(160f, screenWidth - 2f * Margin - rightInset));
            cardHeight = Mathf.Min(cardHeight, Mathf.Max(120f, availableH));

            // Preferência: centro-esquerda, acima da barra de skills, abaixo do objetivo/identidade.
            float left = Mathf.Clamp(screenWidth * 0.12f, Margin, screenWidth - rightInset - Margin - cardWidth);
            float bottom = Mathf.Clamp((screenHeight - cardHeight) * 0.42f, bottomHud, screenHeight - topHud - cardHeight);
            if (bottom + cardHeight > screenHeight - topHud)
                bottom = Mathf.Max(Margin, screenHeight - topHud - cardHeight);
            if (bottom < bottomHud) bottom = bottomHud;
            if (bottom < Margin) bottom = Margin;

            var card = new Rect { Left = left, Bottom = bottom, Width = cardWidth, Height = cardHeight };
            card = NudgeOutOfReserved(card, screenWidth, screenHeight, rightInset);
            if (!OverlapsAnyReserved(card, screenWidth, screenHeight, rightInset))
                return card;

            // Tela apertada (ex.: 1280×720 com a barra do inventário aberta): usa a coluna livre à esquerda do
            // minimapa/missões, entre a barra de skills e o cartão de identidade, encolhendo o cartão se preciso.
            float rightLimit = Mathf.Min(
                screenWidth - rightInset,
                Mathf.Min(screenWidth - MinimapRightMargin - MinimapWidth - rightInset,
                          screenWidth - QuestTrackerRight - QuestTrackerWidth - rightInset)) - 12f;
            float freeW = Mathf.Max(160f, rightLimit - Margin);
            float freeH = Mathf.Max(120f, screenHeight - topHud - bottomHud);
            return new Rect
            {
                Left = Margin,
                Bottom = bottomHud,
                Width = Mathf.Min(cardWidth, freeW),
                Height = Mathf.Min(cardHeight, freeH)
            };
        }

        public static Rect NudgeOutOfReserved(Rect card, float screenWidth, float screenHeight, float rightInset)
        {
            var reserved = ReservedRects(screenWidth, screenHeight, rightInset);
            for (int pass = 0; pass < 8; pass++)
            {
                bool hit = false;
                for (int i = 0; i < reserved.Length; i++)
                {
                    var r = reserved[i];
                    if (!Intersects(card.Left, card.Bottom, card.Width, card.Height, r.Left, r.Bottom, r.Width, r.Height))
                        continue;
                    hit = true;
                    // Empurra para a esquerda / para cima (longe da barra de skills e do lado direito).
                    if (r.Bottom + r.Height < screenHeight * 0.5f)
                        card.Bottom = r.Bottom + r.Height + 12f;
                    else if (r.Left > screenWidth * 0.5f)
                        card.Left = Mathf.Max(Margin, r.Left - card.Width - 12f);
                    else
                        card.Bottom = Mathf.Max(Margin, r.Bottom - card.Height - 12f);
                    card.Left = Mathf.Clamp(card.Left, Margin, Mathf.Max(Margin, screenWidth - rightInset - Margin - card.Width));
                    card.Bottom = Mathf.Clamp(card.Bottom, Margin, Mathf.Max(Margin, screenHeight - Margin - card.Height));
                }
                if (!hit) break;
            }
            return card;
        }

        public static Rect[] ReservedRects(float screenWidth, float screenHeight, float rightInset)
        {
            float skillUnionWidth = Mathf.Max(PromptWidth, SkillDockWidth);
            float skillUnionBottom = PromptBottom;
            float skillUnionHeight = (SkillDockBottom + SkillDockHeight) - PromptBottom;

            return new[]
            {
                // Faixa de objetivo (topo centro)
                new Rect
                {
                    Left = (screenWidth - ObjectiveWidth) * 0.5f,
                    Bottom = screenHeight - ObjectiveTop - ObjectiveHeight,
                    Width = ObjectiveWidth,
                    Height = ObjectiveHeight
                },
                // Cartão de identidade (topo esquerdo)
                new Rect
                {
                    Left = IdentityLeft,
                    Bottom = screenHeight - IdentityTop - IdentityHeight,
                    Width = IdentityWidth,
                    Height = IdentityHeight
                },
                // Prompt + barra de skills (inferior centro)
                new Rect
                {
                    Left = (screenWidth - skillUnionWidth) * 0.5f,
                    Bottom = skillUnionBottom,
                    Width = skillUnionWidth,
                    Height = skillUnionHeight
                },
                // Minimapa (topo direito, já recuado pelo inventário)
                new Rect
                {
                    Left = screenWidth - MinimapRightMargin - MinimapWidth - rightInset,
                    Bottom = screenHeight - MinimapTopOffset - MinimapHeight,
                    Width = MinimapWidth,
                    Height = MinimapHeight
                },
                // Rastreador de missão (abaixo do minimapa)
                new Rect
                {
                    Left = screenWidth - QuestTrackerRight - QuestTrackerWidth - rightInset,
                    Bottom = screenHeight - QuestTrackerTop - QuestTrackerHeight,
                    Width = QuestTrackerWidth,
                    Height = QuestTrackerHeight
                },
                // Barra lateral do inventário (quando aberta: rightInset > 0)
                new Rect
                {
                    Left = screenWidth - rightInset,
                    Bottom = 0f,
                    Width = rightInset,
                    Height = screenHeight
                }
            };
        }

        public static bool Intersects(float ax, float ay, float aw, float ah, float bx, float by, float bw, float bh)
            => InventorySidebarLayout.Intersects(ax, ay, aw, ah, bx, by, bw, bh);

        public static bool OverlapsAnyReserved(Rect card, float screenWidth, float screenHeight, float rightInset)
        {
            var reserved = ReservedRects(screenWidth, screenHeight, rightInset);
            for (int i = 0; i < reserved.Length; i++)
            {
                var r = reserved[i];
                if (r.Width <= 0.01f || r.Height <= 0.01f) continue;
                if (Intersects(card.Left, card.Bottom, card.Width, card.Height, r.Left, r.Bottom, r.Width, r.Height))
                    return true;
            }
            return false;
        }
    }
}
