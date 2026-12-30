using System;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum WeaponMasteryBarSize
    {
        FullCard = 0,
        Compact = 1,
        MicroStrip = 2
    }

    /// <summary>
    /// Barra de XP de Maestria de Arma (+0 → +17) e Maestria Compartilhada por Tipo (`WeaponKind`)
    /// com efeito CSS/Painter2D cósmico animado (gradiente plasma multi-camada, faixas diagonais de energia,
    /// reflexo especular glassmorphism, divisórias de 10% e ponta incandescente pulsante).
    /// Reutilizada em todos os modais onde armas aparecem: Forja do Anão, Ficha/Equipamentos,
    /// Inventário (modal de detalhes + hover) e Loja Universal.
    /// </summary>
    public static class WeaponMasteryXpBarView
    {
        public struct MasteryPalette
        {
            public Color Start;
            public Color End;
            public Color Glow;
            public Color Border;
            public Color Text;
            public string RankTag;
        }

        public static MasteryPalette GetPaletteForLevel(int level)
        {
            if (level >= 16)
            {
                return new MasteryPalette
                {
                    Start = new Color(1.00f, 0.88f, 0.34f, 1f),
                    End = new Color(0.92f, 0.36f, 1.00f, 1f),
                    Glow = new Color(0.32f, 0.96f, 1.00f, 1f),
                    Border = new Color(1.00f, 0.90f, 0.44f, 0.96f),
                    Text = new Color(1.00f, 0.95f, 0.72f, 1f),
                    RankTag = "SUPREMO"
                };
            }
            if (level >= 12)
            {
                return new MasteryPalette
                {
                    Start = new Color(0.96f, 0.28f, 0.54f, 1f),
                    End = new Color(0.76f, 0.40f, 1.00f, 1f),
                    Glow = new Color(1.00f, 0.56f, 0.84f, 1f),
                    Border = new Color(0.96f, 0.42f, 0.74f, 0.92f),
                    Text = new Color(1.00f, 0.76f, 0.92f, 1f),
                    RankTag = "MÍTICO"
                };
            }
            if (level >= 8)
            {
                return new MasteryPalette
                {
                    Start = new Color(0.98f, 0.62f, 0.14f, 1f),
                    End = new Color(1.00f, 0.88f, 0.34f, 1f),
                    Glow = new Color(1.00f, 0.92f, 0.56f, 1f),
                    Border = new Color(0.98f, 0.80f, 0.32f, 0.90f),
                    Text = new Color(1.00f, 0.90f, 0.48f, 1f),
                    RankTag = "LENDÁRIO"
                };
            }
            if (level >= 4)
            {
                return new MasteryPalette
                {
                    Start = new Color(0.56f, 0.34f, 0.98f, 1f),
                    End = new Color(0.24f, 0.88f, 1.00f, 1f),
                    Glow = new Color(0.68f, 0.84f, 1.00f, 1f),
                    Border = new Color(0.66f, 0.54f, 1.00f, 0.88f),
                    Text = new Color(0.84f, 0.76f, 1.00f, 1f),
                    RankTag = "VETERANO"
                };
            }
            return new MasteryPalette
            {
                Start = new Color(0.10f, 0.56f, 0.96f, 1f),
                End = new Color(0.22f, 0.92f, 0.98f, 1f),
                Glow = new Color(0.56f, 0.98f, 1.00f, 1f),
                Border = new Color(0.26f, 0.82f, 0.98f, 0.84f),
                Text = new Color(0.58f, 0.94f, 1.00f, 1f),
                RankTag = "INICIANTE"
            };
        }

        /// <summary>
        /// Cria o bloco visual completo, compacto ou micro de Maestria de Arma (+0 → +17) para qualquer arma/escudo.
        /// Retorna null caso o item não seja uma arma/escudo.
        /// </summary>
        public static VisualElement Build(
            WeaponEnchantProgressState state,
            ItemDefinition def,
            WeaponMasteryBarSize size = WeaponMasteryBarSize.FullCard,
            string extraBarSuffix = null,
            bool showForgeHint = true)
        {
            if (def == null || !BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(def))
                return null;

            var snap = BlacksmithEnchantAndDismantleSystem.ComputeWeaponMasterySnapshot(state, def.Id);
            return BuildFromSnapshot(snap, size, extraBarSuffix, showForgeHint);
        }

        public static VisualElement BuildFromSnapshot(
            WeaponMasterySnapshot snap,
            WeaponMasteryBarSize size = WeaponMasteryBarSize.FullCard,
            string extraBarSuffix = null,
            bool showForgeHint = true)
        {
            var pal = GetPaletteForLevel(Mathf.Max(snap.WeaponLevel, snap.TypeMasteryLevel));
            var typePal = GetPaletteForLevel(snap.TypeMasteryLevel);

            if (size == WeaponMasteryBarSize.MicroStrip)
            {
                var strip = BuildAnimatedEnergyTrack(
                    snap.WeaponProgress01,
                    pal,
                    heightPx: 6f,
                    centerLabelText: null,
                    showTicks: false,
                    showCornerBevels: false);
                strip.name = "weapon_mastery_micro_strip";
                strip.pickingMode = PickingMode.Ignore;
                return strip;
            }

            bool compact = size == WeaponMasteryBarSize.Compact;
            var card = new VisualElement { name = compact ? "weapon_mastery_compact_card" : "weapon_mastery_full_card" };
            card.style.flexDirection = FlexDirection.Column;
            card.style.flexShrink = 0;
            card.style.marginTop = compact ? 5 : 8;
            card.style.marginBottom = compact ? 4 : 6;
            card.style.paddingLeft = compact ? 8 : 11;
            card.style.paddingRight = compact ? 8 : 11;
            card.style.paddingTop = compact ? 6 : 8;
            card.style.paddingBottom = compact ? 6 : 8;
            card.style.backgroundColor = new Color(0.044f, 0.044f, 0.044f, 0.94f);
            card.style.borderTopWidth = 1.2f;
            card.style.borderBottomWidth = 1.2f;
            card.style.borderLeftWidth = 3f;
            card.style.borderRightWidth = 1.2f;
            card.style.borderLeftColor = pal.Border;
            card.style.borderTopColor = new Color(pal.Border.r, pal.Border.g, pal.Border.b, 0.45f);
            card.style.borderBottomColor = new Color(pal.Border.r, pal.Border.g, pal.Border.b, 0.45f);
            card.style.borderRightColor = new Color(pal.Border.r, pal.Border.g, pal.Border.b, 0.45f);
            card.style.borderTopLeftRadius = 7;
            card.style.borderTopRightRadius = 7;
            card.style.borderBottomLeftRadius = 7;
            card.style.borderBottomRightRadius = 7;

            // Linha de cabeçalho: Tipo de Arma + Nível da Arma (+0..+17) + Rank de Maestria
            var hdr = new VisualElement { pickingMode = PickingMode.Ignore };
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.justifyContent = Justify.SpaceBetween;
            hdr.style.alignItems = Align.Center;
            hdr.style.marginBottom = compact ? 4 : 5;

            string kindUpper = (snap.WeaponKindDisplayName ?? "Arma").ToUpperInvariant();
            var leftTitle = new Label($"✦ MAESTRIA · {kindUpper}  NV. {snap.TypeMasteryLevel}/{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel}")
            {
                pickingMode = PickingMode.Ignore
            };
            leftTitle.style.fontSize = compact ? 10.5f : 11.5f;
            leftTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            leftTitle.style.color = pal.Text;
            leftTitle.style.flexShrink = 1;
            leftTitle.style.whiteSpace = WhiteSpace.Normal;
            hdr.Add(leftTitle);

            int totalDmgBonusPct = Mathf.RoundToInt((snap.TotalDamageMultiplier - 1.0f) * 100f);
            string rightTag = snap.WeaponLevel >= BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel
                ? $"+{snap.WeaponLevel} MAX · +{totalDmgBonusPct}% DANO"
                : $"ARMA +{snap.WeaponLevel}/+{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel}{(totalDmgBonusPct > 0 ? $" · +{totalDmgBonusPct}%" : "")}";
            var rightPill = new Label(rightTag) { pickingMode = PickingMode.Ignore };
            rightPill.style.fontSize = compact ? 9.5f : 10.5f;
            rightPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            rightPill.style.color = new Color(1.00f, 0.90f, 0.46f, 1f);
            rightPill.style.backgroundColor = new Color(0.110f, 0.110f, 0.110f, 0.92f);
            rightPill.style.paddingLeft = 6;
            rightPill.style.paddingRight = 6;
            rightPill.style.paddingTop = 2;
            rightPill.style.paddingBottom = 2;
            rightPill.style.borderTopLeftRadius = 4;
            rightPill.style.borderTopRightRadius = 4;
            rightPill.style.borderBottomLeftRadius = 4;
            rightPill.style.borderBottomRightRadius = 4;
            rightPill.style.flexShrink = 0;
            hdr.Add(rightPill);
            card.Add(hdr);

            // Barra Principal Animada (XP desta arma rumo ao próximo nível +1..+17)
            string wpnBarText;
            if (snap.WeaponLevel >= BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel)
            {
                wpnBarText = $"★ NÍVEL MÁXIMO (+{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel} {pal.RankTag})";
            }
            else
            {
                int pct = Mathf.RoundToInt(snap.WeaponProgress01 * 100f);
                wpnBarText = $"{snap.WeaponCurrentXp:N0} / {snap.WeaponRequiredXp:N0} XP  (+{snap.WeaponLevel} → +{snap.WeaponLevel + 1} · {pct}%)";
                if (!string.IsNullOrEmpty(extraBarSuffix))
                    wpnBarText += $"  ·  {extraBarSuffix}";
            }

            var mainTrack = BuildAnimatedEnergyTrack(
                snap.WeaponProgress01,
                pal,
                heightPx: compact ? 19f : 24f,
                centerLabelText: wpnBarText,
                showTicks: true,
                showCornerBevels: true);
            mainTrack.name = "weapon_mastery_xp_bar";
            card.Add(mainTrack);

            // Barra Secundária & Resumo da Maestria Compartilhada para TODAS as armas do mesmo tipo
            int sharedDmgPct = Mathf.RoundToInt(snap.SharedTypeDamageBonusPct * 100f);
            float sharedCritPct = snap.SharedTypeCritBonus * 100f;
            string plural = snap.WeaponKindPluralName ?? "Armas";

            if (!compact)
            {
                var typeRow = new VisualElement { pickingMode = PickingMode.Ignore };
                typeRow.style.flexDirection = FlexDirection.Row;
                typeRow.style.justifyContent = Justify.SpaceBetween;
                typeRow.style.alignItems = Align.Center;
                typeRow.style.marginTop = 6;
                typeRow.style.marginBottom = 3;

                var typeLbl = new Label($"Maestria Compartilhada ({plural}): Nv. {snap.TypeMasteryLevel}/{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel}")
                {
                    pickingMode = PickingMode.Ignore
                };
                typeLbl.style.fontSize = 10f;
                typeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                typeLbl.style.color = new Color(0.76f, 0.88f, 0.98f, 0.96f);

                var bonusLbl = new Label($"+{sharedDmgPct}% ATQ/MAG · +{sharedCritPct:0.#}% Crít/Prec em todas {plural}")
                {
                    pickingMode = PickingMode.Ignore
                };
                bonusLbl.style.fontSize = 9.5f;
                bonusLbl.style.color = new Color(0.42f, 0.96f, 0.72f, 1f);

                typeRow.Add(typeLbl);
                typeRow.Add(bonusLbl);
                card.Add(typeRow);

                string typeBarText = snap.TypeMasteryLevel >= BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel
                    ? $"✦ MAESTRIA {kindUpper} MÁXIMA (17/17)"
                    : $"{snap.TypeMasteryCurrentXp:N0} / {snap.TypeMasteryRequiredXp:N0} XP ({Mathf.RoundToInt(snap.TypeMasteryProgress01 * 100f)}%)";

                var typeTrack = BuildAnimatedEnergyTrack(
                    snap.TypeMasteryProgress01,
                    typePal,
                    heightPx: 14f,
                    centerLabelText: typeBarText,
                    showTicks: false,
                    showCornerBevels: false);
                typeTrack.name = "weapon_type_mastery_xp_bar";
                card.Add(typeTrack);

                if (showForgeHint)
                {
                    var hint = new Label($"100% ativo nesta {snap.WeaponKindDisplayName} + compartilhado com todas as {plural} · Evolua com Pó de Estrela ou Combate (10 XP mob = +1 XP)")
                    {
                        pickingMode = PickingMode.Ignore
                    };
                    hint.style.fontSize = 9.5f;
                    hint.style.color = new Color(0.64f, 0.74f, 0.86f, 0.92f);
                    hint.style.whiteSpace = WhiteSpace.Normal;
                    hint.style.marginTop = 4;
                    card.Add(hint);
                }
            }
            else
            {
                var compactFooter = new Label($"Todas as {plural}: +{sharedDmgPct}% ATQ/MAG · +{sharedCritPct:0.#}% Crít/Prec · Pó de Estrela ou Combate")
                {
                    pickingMode = PickingMode.Ignore
                };
                compactFooter.style.fontSize = 9.5f;
                compactFooter.style.color = new Color(0.68f, 0.86f, 0.96f, 0.92f);
                compactFooter.style.whiteSpace = WhiteSpace.Normal;
                compactFooter.style.marginTop = 3;
                card.Add(compactFooter);
            }

            return card;
        }

        /// <summary>
        /// Barra de energia animada estilo CSS/Tailwind Next-Gen (Painter2D vetorial 60/30fps nítido em qualquer resolução).
        /// </summary>
        public static VisualElement BuildAnimatedEnergyTrack(
            float progress01,
            MasteryPalette pal,
            float heightPx,
            string centerLabelText,
            bool showTicks = true,
            bool showCornerBevels = true)
        {
            float clamped = Mathf.Clamp01(progress01);
            var track = new VisualElement();
            track.style.height = heightPx;
            track.style.width = Length.Percent(100);
            track.style.position = Position.Relative;
            track.style.overflow = Overflow.Hidden;
            track.style.justifyContent = Justify.Center;
            track.style.alignItems = Align.Center;
            track.style.backgroundColor = new Color(0.026f, 0.026f, 0.026f, 0.98f);
            track.style.borderTopWidth = showCornerBevels ? 1.2f : 1f;
            track.style.borderBottomWidth = showCornerBevels ? 1.2f : 1f;
            track.style.borderLeftWidth = showCornerBevels ? 1.2f : 1f;
            track.style.borderRightWidth = showCornerBevels ? 1.2f : 1f;
            Color trackBorder = new Color(pal.Border.r, pal.Border.g, pal.Border.b, showCornerBevels ? 0.72f : 0.48f);
            track.style.borderTopColor = trackBorder;
            track.style.borderBottomColor = trackBorder;
            track.style.borderLeftColor = trackBorder;
            track.style.borderRightColor = trackBorder;
            float radius = heightPx <= 8f ? 3f : 5f;
            track.style.borderTopLeftRadius = radius;
            track.style.borderTopRightRadius = radius;
            track.style.borderBottomLeftRadius = radius;
            track.style.borderBottomRightRadius = radius;

            float animPhase = 0f;
            var canvas = new VisualElement { pickingMode = PickingMode.Ignore };
            canvas.style.position = Position.Absolute;
            canvas.style.left = 0;
            canvas.style.top = 0;
            canvas.style.right = 0;
            canvas.style.bottom = 0;
            canvas.generateVisualContent += ctx =>
            {
                Rect r = canvas.contentRect;
                if (r.width < 4f || r.height < 2f) return;
                PaintEnergyBar(ctx.painter2D, r, clamped, pal, animPhase, showTicks);
            };
            track.Add(canvas);

            // Animação suave (~30fps) só enquanto o elemento estiver anexado a um painel ativo (zero leak)
            IVisualElementScheduledItem sched = null;
            track.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (!Application.isPlaying) return;
                sched?.Pause();
                sched = canvas.schedule.Execute(() =>
                {
                    animPhase = (animPhase + 0.033f) % 100f;
                    canvas.MarkDirtyRepaint();
                }).Every(33);
            });
            track.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                sched?.Pause();
                sched = null;
            });

            if (!string.IsNullOrEmpty(centerLabelText))
            {
                var lbl = new Label(centerLabelText) { pickingMode = PickingMode.Ignore };
                lbl.style.fontSize = heightPx >= 22f ? 11.5f : (heightPx >= 17f ? 10.5f : 9.5f);
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = new Color(0.97f, 0.99f, 1.00f, 1f);
                lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                lbl.style.textShadow = new TextShadow
                {
                    offset = new Vector2(0f, 1f),
                    blurRadius = 2.5f,
                    color = new Color(0f, 0f, 0f, 0.92f)
                };
                track.Add(lbl);
            }

            return track;
        }

        private static void PaintEnergyBar(Painter2D p, Rect r, float fill01, MasteryPalette pal, float time, bool showTicks)
        {
            float w = r.width;
            float h = r.height;

            // 1. Sombra interna superior para efeito de canaleta vitrificada
            p.fillColor = new Color(0f, 0f, 0f, 0.42f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f));
            p.LineTo(new Vector2(w, 0f));
            p.LineTo(new Vector2(w, Mathf.Min(h * 0.35f, 5f)));
            p.LineTo(new Vector2(0f, Mathf.Min(h * 0.35f, 5f)));
            p.ClosePath();
            p.Fill();

            // 2. Preenchimento energético com gradiente horizontal suave em fatias vetoriais
            float fillW = w * Mathf.Clamp01(fill01);
            if (fillW > 0.5f)
            {
                const int slices = 16;
                float sliceW = fillW / slices;
                for (int i = 0; i < slices; i++)
                {
                    float u0 = (float)i / slices;
                    float x0 = i * sliceW;
                    float x1 = (i == slices - 1) ? fillW : (x0 + sliceW + 0.5f);
                    Color c = Color.Lerp(pal.Start, pal.End, u0);
                    float pulse = 0.90f + 0.10f * Mathf.Sin(time * 3.4f - u0 * 4.5f);
                    p.fillColor = new Color(
                        Mathf.Clamp01(c.r * pulse),
                        Mathf.Clamp01(c.g * pulse),
                        Mathf.Clamp01(c.b * pulse),
                        0.92f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(x0, 0f));
                    p.LineTo(new Vector2(x1, 0f));
                    p.LineTo(new Vector2(x1, h));
                    p.LineTo(new Vector2(x0, h));
                    p.ClosePath();
                    p.Fill();
                }

                // 3. Faixas diagonais deslizantes (efeito CSS animated striped sheen)
                float stripeSpacing = Mathf.Max(18f, h * 1.15f);
                float stripeWidth = stripeSpacing * 0.36f;
                float skew = h * 0.72f;
                float scroll = (time * 36f) % stripeSpacing;

                p.fillColor = new Color(1f, 1f, 1f, 0.14f);
                for (float sx = -stripeSpacing + scroll; sx < fillW + skew; sx += stripeSpacing)
                {
                    float aTop = Mathf.Clamp(sx, 0f, fillW);
                    float bTop = Mathf.Clamp(sx + stripeWidth, 0f, fillW);
                    float aBot = Mathf.Clamp(sx - skew, 0f, fillW);
                    float bBot = Mathf.Clamp(sx + stripeWidth - skew, 0f, fillW);
                    if (bTop <= aTop + 0.25f && bBot <= aBot + 0.25f) continue;

                    p.BeginPath();
                    p.MoveTo(new Vector2(aTop, 0f));
                    p.LineTo(new Vector2(bTop, 0f));
                    p.LineTo(new Vector2(bBot, h));
                    p.LineTo(new Vector2(aBot, h));
                    p.ClosePath();
                    p.Fill();
                }

                // 4. Brilho especular glassmorphism no topo do preenchimento
                p.fillColor = new Color(1f, 1f, 1f, 0.28f);
                float glossH = Mathf.Max(1.5f, h * 0.28f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(fillW, 0f));
                p.LineTo(new Vector2(fillW, glossH));
                p.LineTo(new Vector2(0f, glossH));
                p.ClosePath();
                p.Fill();

                // 5. Faísca / ponta incandescente viva na borda direita do preenchimento
                if (fill01 > 0.01f && fill01 < 0.999f)
                {
                    float tipPulse = 0.72f + 0.28f * Mathf.Sin(time * 6.5f);
                    float haloW = Mathf.Min(16f, fillW);
                    p.fillColor = new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.42f * tipPulse);
                    p.BeginPath();
                    p.MoveTo(new Vector2(fillW - haloW, 0f));
                    p.LineTo(new Vector2(fillW, 0f));
                    p.LineTo(new Vector2(fillW, h));
                    p.LineTo(new Vector2(fillW - haloW, h));
                    p.ClosePath();
                    p.Fill();

                    p.fillColor = new Color(1f, 1f, 1f, 0.95f * tipPulse);
                    p.BeginPath();
                    p.MoveTo(new Vector2(Mathf.Max(0f, fillW - 2.4f), 0f));
                    p.LineTo(new Vector2(fillW, 0f));
                    p.LineTo(new Vector2(fillW, h));
                    p.LineTo(new Vector2(Mathf.Max(0f, fillW - 2.4f), h));
                    p.ClosePath();
                    p.Fill();
                }
            }

            // 6. Marcações discretas de 10% (precisão tática sci-fi)
            if (showTicks && h >= 14f)
            {
                p.strokeColor = new Color(0.95f, 0.98f, 1.0f, 0.12f);
                p.lineWidth = 1f;
                for (int t = 1; t < 10; t++)
                {
                    float tx = w * (t * 0.1f);
                    float tickTop = (t == 5) ? 2f : h * 0.58f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(tx, tickTop));
                    p.LineTo(new Vector2(tx, h - 1f));
                    p.Stroke();
                }
            }
        }
    }
}
