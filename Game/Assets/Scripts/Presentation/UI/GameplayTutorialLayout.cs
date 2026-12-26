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

        public const float StepCardWidth = 680f;
        public const float StepCardHeight = 560f;
        public const float SummaryCardWidth = 1360f; // 3 colunas (Movimento | Combate | Interface); termina antes do rastreador de missão
        public const float SummaryCardHeight = 720f;
        public const float ConfirmWidth = 540f;
        public const float ConfirmHeight = 310f;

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

        // HUD Aion (quando presente): minimapa e cartão "Crônicas de ANU" à direita (sincronizado com HudRightRailStyle)
        public const float MinimapWidth = HudRightRailStyle.MinimapWidth;
        public const float MinimapHeight = HudRightRailStyle.MinimapHeight;
        public const float MinimapRightMargin = HudRightRailStyle.RightMargin;
        public const float MinimapTopOffset = HudRightRailStyle.MinimapTop;
        public const float QuestTrackerWidth = HudRightRailStyle.QuestRailWidth;
        public const float QuestTrackerHeight = HudRightRailStyle.QuestRailMaxHeight;
        public const float QuestTrackerRight = HudRightRailStyle.RightMargin;
        public const float QuestTrackerTop = HudRightRailStyle.QuestRailTop;

        // Retângulos exatos (top-down UI Toolkit) dos blocos reais do HUD (1920×1080, matchWidthOrHeight = 0.5)
        public static UnityEngine.Rect CameraModeToggleRect(float screenWidth, float rightInset)
        {
            // HudCameraModeToggleButton: Size=58, RightOffset=366, TopOffset=72 + pílula "CAM LIVRE/AUTO" (68×16) abaixo
            const float padLeft = 6f;
            const float padTop = 6f;
            const float boxW = 72f;
            const float boxH = 84f;
            float w = Mathf.Min(boxW, Mathf.Max(1f, screenWidth));
            float x = screenWidth - rightInset - HudRightRailStyle.CameraToggleRightOffset - (HudCameraModeToggleButton.Size + padLeft);
            float y = HudRightRailStyle.CameraToggleTop - padTop;
            return new UnityEngine.Rect(Mathf.Clamp(x, 0f, Mathf.Max(0f, screenWidth - w)), Mathf.Max(0f, y), w, boxH);
        }

        public static UnityEngine.Rect AutoAttackMedallionRect(float screenWidth, float screenHeight)
        {
            // CompactSceneVitalsAndClassBarHud.LeftMedallionHost: x=-334, y=SkillBarBottom+42, Ø74 + pílula "AUTO ATAQUE" abaixo
            const float boxW = 80f;
            const float boxH = 92f;
            float w = Mathf.Min(boxW, Mathf.Max(1f, screenWidth));
            float h = Mathf.Min(boxH, Mathf.Max(1f, screenHeight));
            float x = screenWidth * 0.5f - 334f - 40f;
            float y = screenHeight - (InventorySidebarLayout.SkillBarBottom + 42f) - 42f;
            return new UnityEngine.Rect(
                Mathf.Clamp(x, 0f, Mathf.Max(0f, screenWidth - w)),
                Mathf.Clamp(y, 0f, Mathf.Max(0f, screenHeight - h)),
                w,
                h);
        }

        public static UnityEngine.Rect BottomSkillsRowRect(float screenWidth, float screenHeight)
        {
            // CompactSceneVitalsAndClassBarHud.DockShelfArt: 584×74 ancorada em bottom=SkillBarBottom (zero sobreposição com AUTO ATAQUE)
            const float boxW = 588f;
            const float boxH = 78f;
            float w = Mathf.Min(boxW, Mathf.Max(1f, screenWidth));
            float h = Mathf.Min(boxH, Mathf.Max(1f, screenHeight));
            float x = screenWidth * 0.5f - 294f;
            float y = screenHeight - (InventorySidebarLayout.SkillBarBottom + 74f) - 4f;
            return new UnityEngine.Rect(
                Mathf.Clamp(x, 0f, Mathf.Max(0f, screenWidth - w)),
                Mathf.Clamp(y, 0f, Mathf.Max(0f, screenHeight - h)),
                w,
                h);
        }

        public static UnityEngine.Rect UnifiedPotionDockRect(float screenWidth, float screenHeight)
        {
            // CompactSceneVitalsAndClassBarHud.UnifiedPotionHost: R/T/G | ◆ | V/F4/I (-222..+222 ± 30 -> w=504, h=60, bottom=SkillBarBottom+78)
            const float boxW = 504f;
            const float boxH = 60f;
            float w = Mathf.Min(boxW, Mathf.Max(1f, screenWidth));
            float h = Mathf.Min(boxH, Mathf.Max(1f, screenHeight));
            float x = screenWidth * 0.5f - 252f;
            float y = screenHeight - (InventorySidebarLayout.SkillBarBottom + 78f + 60f);
            return new UnityEngine.Rect(
                Mathf.Clamp(x, 0f, Mathf.Max(0f, screenWidth - w)),
                Mathf.Clamp(y, 0f, Mathf.Max(0f, screenHeight - h)),
                w,
                h);
        }

        public static UnityEngine.Rect HeroIdentityCardRect()
        {
            // Usa a largura real ajustada do cartão (padrão ~360px), sem inflar para MaxCardWidth=640px
            float cardW = Mathf.Clamp(HudTopLeftLayout.CurrentCardWidth, 340f, HudTopLeftLayout.MaxCardWidth);
            return new UnityEngine.Rect(IdentityLeft, IdentityTop, cardW, IdentityHeight);
        }

        public static UnityEngine.Rect InteractPromptZoneRect(float w, float h)
        {
            // Acima das barras líquidas de HP/MP e do losango central (top ≈ h - 201)
            return new UnityEngine.Rect(w * 0.5f - 190f, h - 294f, 380f, 76f);
        }

        public static UnityEngine.Rect MinimapAndQuestRailRect(float screenWidth, float rightInset)
            => MinimapAndQuestRailRect(screenWidth, ReferenceHeight, rightInset);

        public static UnityEngine.Rect MinimapAndQuestRailRect(float screenWidth, float screenHeight, float rightInset)
        {
            var mini = HudRightRailStyle.MinimapRect(screenWidth, rightInset);
            var quest = HudRightRailStyle.QuestTrackerRailRect(screenWidth, screenHeight, rightInset, expanded: true);
            float left = Mathf.Clamp(mini.Left, 0f, Mathf.Max(0f, screenWidth - 8f));
            float width = Mathf.Clamp(mini.Width, 8f, Mathf.Max(8f, screenWidth - left));
            float top = Mathf.Clamp(mini.Top, 0f, Mathf.Max(0f, screenHeight - 8f));
            float bottom = Mathf.Clamp(quest.Bottom, top + 8f, screenHeight);
            return new UnityEngine.Rect(left, top, width, bottom - top);
        }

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

        /// <summary>Converte um retângulo bottom-up do layout para coordenadas top-down do UI Toolkit.</summary>
        public static UnityEngine.Rect ToTopDownRect(Rect card, float screenHeight)
        {
            float top = Mathf.Max(0f, screenHeight - card.Bottom - card.Height);
            return new UnityEngine.Rect(card.Left, top, card.Width, card.Height);
        }

        /// <summary>
        /// Posiciona o cartão do tutorial no quadrante oposto ao alvo focado pelo spotlight,
        /// sem sobrepor o recorte nítido do alvo nem nenhuma área reservada do HUD.
        /// </summary>
        public static Rect ComputeCardAvoidingSpotlight(
            float screenWidth,
            float screenHeight,
            float rightInset,
            bool summary,
            UnityEngine.Rect spotlightTopDown,
            bool hasSpotlight)
        {
            Rect fallback = ComputeCard(screenWidth, screenHeight, rightInset, summary);
            if (summary || !hasSpotlight || spotlightTopDown.width < 8f || spotlightTopDown.height < 8f)
                return fallback;

            screenWidth = Mathf.Max(1f, screenWidth);
            screenHeight = Mathf.Max(1f, screenHeight);
            rightInset = Mathf.Max(0f, rightInset);

            float cardW = fallback.Width;
            float cardH = fallback.Height;
            float bottomHud = Mathf.Max(PromptBottom + PromptHeight, SkillDockBottom + SkillDockHeight) + 16f;
            float topHud = Mathf.Max(ObjectiveTop + ObjectiveHeight, IdentityTop + IdentityHeight) + 14f;
            float minLeft = Margin;
            float maxLeft = Mathf.Max(minLeft, screenWidth - rightInset - Margin - cardW);
            float minBottom = Mathf.Max(Margin, bottomHud);
            float maxBottom = Mathf.Max(minBottom, screenHeight - topHud - cardH);

            // Converte o spotlight (top-down UI Toolkit) para bottom-up com folga de 28px para o anel + ponteiro
            const float pad = 28f;
            float spotLeft = spotlightTopDown.xMin - pad;
            float spotBottom = (screenHeight - spotlightTopDown.yMax) - pad;
            float spotW = spotlightTopDown.width + pad * 2f;
            float spotH = spotlightTopDown.height + pad * 2f;
            float spotCenterX = spotLeft + spotW * 0.5f;
            float spotCenterY = spotBottom + spotH * 0.5f;

            // 4 candidatos nos quadrantes opostos ao alvo (Esquerda, Direita, Acima, Abaixo) + cantos limpos
            float midY = Mathf.Clamp((screenHeight - cardH) * 0.44f, minBottom, maxBottom);
            var candidates = new Rect[]
            {
                // Quadrante Esquerdo (ideal quando o alvo está no centro ou direita, ex.: Herói ou Minimapa)
                new Rect { Left = Mathf.Clamp(spotLeft - cardW - 14f, minLeft, maxLeft), Bottom = midY, Width = cardW, Height = cardH },
                // Quadrante Direito (ideal quando o alvo está à esquerda, ex.: Cartão do Herói)
                new Rect { Left = Mathf.Clamp(spotLeft + spotW + 14f, minLeft, maxLeft), Bottom = midY, Width = cardW, Height = cardH },
                // Esquerda alta / baixa
                new Rect { Left = minLeft, Bottom = maxBottom, Width = cardW, Height = cardH },
                new Rect { Left = minLeft, Bottom = minBottom, Width = cardW, Height = cardH },
                // Quadrante Superior central-esquerdo (ideal quando o alvo está na barra inferior de skills)
                new Rect { Left = Mathf.Clamp(screenWidth * 0.14f, minLeft, maxLeft), Bottom = maxBottom, Width = cardW, Height = cardH },
                // Quadrante Direito baixo/alto
                new Rect { Left = maxLeft, Bottom = minBottom, Width = cardW, Height = cardH },
                new Rect { Left = maxLeft, Bottom = maxBottom, Width = cardW, Height = cardH },
                fallback
            };

            Rect best = fallback;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < candidates.Length; i++)
            {
                var c = (i == candidates.Length - 1)
                    ? candidates[i]
                    : NudgeOutOfReserved(candidates[i], screenWidth, screenHeight, rightInset);
                bool overlapsSpot = Intersects(c.Left, c.Bottom, c.Width, c.Height, spotLeft, spotBottom, spotW, spotH);
                bool overlapsHud = OverlapsAnyReserved(c, screenWidth, screenHeight, rightInset);

                float cx = c.Left + c.Width * 0.5f;
                float cy = c.Bottom + c.Height * 0.5f;
                float dist = Mathf.Sqrt((cx - spotCenterX) * (cx - spotCenterX) + (cy - spotCenterY) * (cy - spotCenterY));

                float score = 0f;
                if (!overlapsHud) score += 10000f;
                if (!overlapsSpot) score += 4000f;
                // Prefere o lado horizontal oposto ao alvo para leitura natural esquerda <-> direita
                bool oppositeSide = (spotCenterX >= screenWidth * 0.48f && cx < spotCenterX)
                                    || (spotCenterX < screenWidth * 0.48f && cx > spotCenterX);
                if (oppositeSide) score += 350f;
                // Evita ficar longe demais nem colado demais (distância ideal ~480-760px)
                score += Mathf.Min(420f, dist * 0.55f);

                if (score > bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }

            return best;
        }
    }
}
