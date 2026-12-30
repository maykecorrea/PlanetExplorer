using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Camada AAA de UI-UX em tempo real para os 11 Monstros Espaciais Cósmicos:
    /// 1) Cartão Tático do Alvo Travado (topo-centro) com moldura PNG real, retrato da criatura,
    ///    barras de BioEscudo/HP e Bandeja Viva com os 3 ícones PNG reais das skills (READY / COOLDOWN / CASTING).
    /// 2) Toast compacto lateral esquerdo (obsidian-glass) de Telemetria/Conjuração da Skill Inimiga + Sigilo PNG rotativo +
    ///    Canvas Painter2D em tela cheia personalizado para TODOS os 11 arquétipos de SpaceMonsterSkillUxArchetype.
    /// 3) Faixa de Debuffs Ativos no Jogador com ícone PNG da skill causadora, rótulo localizado e barra de tempo.
    /// </summary>
    public sealed class SpaceMonsterSkillUxOverlay
    {
        private sealed class ThreatArchetypeCanvas : VisualElement
        {
            public SpaceMonsterSkillUxArchetype Archetype;
            public Color Primary = new Color(0.00f, 0.94f, 1.00f);
            public Color Secondary = new Color(0.45f, 0.25f, 1.00f);
            public float CastProgress01;
            public float Alpha = 0f;
            public float TimeSec;
            public bool IsUltimate;

            public ThreatArchetypeCanvas()
            {
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0;
                style.right = 0;
                style.top = 0;
                style.bottom = 0;
                generateVisualContent += OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                float w = contentRect.width;
                float h = contentRect.height;
                if (w < 64f || h < 64f || Alpha <= 0.01f) return;

                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;

                float cx = w * 0.5f;
                float cy = h * 0.5f;
                float minDim = Mathf.Min(w, h);
                float t = Mathf.Clamp01(CastProgress01);
                float a = Mathf.Clamp01(Alpha);
                float pulse = 0.86f + 0.14f * Mathf.Sin(TimeSec * (IsUltimate ? 12f : 7f));
                float maxStroke = IsUltimate ? 1.0f : 0.82f;

                Color c1 = new Color(Primary.r, Primary.g, Primary.b, a * 0.54f * maxStroke * pulse);
                Color c2 = new Color(Secondary.r, Secondary.g, Secondary.b, a * 0.44f * maxStroke);
                Color cSoft = new Color(Primary.r, Primary.g, Primary.b, a * 0.18f);
                Color cWhite = new Color(0.95f, 0.98f, 1.00f, a * 0.50f * pulse);

                switch (Archetype)
                {
                    case SpaceMonsterSkillUxArchetype.AbyssalLure:
                    {
                        // Anéis de sonar abissal + tentáculos bioluminescentes convergindo
                        for (int r = 0; r < 3; r++)
                        {
                            float ph = Mathf.Repeat(1f - t * 1.4f + r * 0.33f, 1f);
                            float rad = minDim * (0.24f + ph * 0.24f);
                            p.lineWidth = 2.6f * (1f - ph * 0.45f);
                            p.strokeColor = r % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            DrawOpenArc(p, new Vector2(cx, cy), rad, TimeSec * 28f + r * 60f, 260f);
                            p.Stroke();
                        }
                        for (int k = 0; k < 6; k++)
                        {
                            float ang = k * (Mathf.PI * 2f / 6f) + TimeSec * 0.42f;
                            Vector2 outer = Polar(cx, cy, ang, minDim * 0.46f);
                            Vector2 ctrl = Polar(cx, cy, ang + 0.22f * Mathf.Sin(TimeSec * 2.5f + k), minDim * 0.34f);
                            Vector2 inner = Polar(cx, cy, ang, minDim * 0.24f);
                            p.lineWidth = 2.1f;
                            p.strokeColor = k % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(outer);
                            p.QuadraticCurveTo(ctrl, inner);
                            p.Stroke();
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(inner, 3.2f * pulse, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.PhantomMedusa:
                    {
                        // Filamentos elétricos translúcidos + arcos de desfase
                        for (int k = 0; k < 4; k++)
                        {
                            float ang = k * 90f - TimeSec * 36f;
                            float rad = minDim * (0.31f + 0.04f * Mathf.Sin(TimeSec * 4f + k));
                            p.lineWidth = 2.8f;
                            p.strokeColor = k % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            DrawOpenArc(p, new Vector2(cx, cy), rad, ang, 56f);
                            p.Stroke();
                        }
                        for (int f = 0; f < 8; f++)
                        {
                            float baseA = f * (Mathf.PI * 0.25f) + 0.2f * Mathf.Sin(TimeSec * 1.8f);
                            float r0 = minDim * 0.25f;
                            float rMid = minDim * 0.36f;
                            float r1 = minDim * 0.47f;
                            float wave = Mathf.Sin(TimeSec * 5.2f + f * 1.1f) * 0.14f;
                            p.lineWidth = 1.8f;
                            p.strokeColor = f % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(Polar(cx, cy, baseA, r0));
                            p.QuadraticCurveTo(Polar(cx, cy, baseA + wave, rMid), Polar(cx, cy, baseA - wave * 0.8f, r1));
                            p.Stroke();
                        }
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.KrakenInk:
                    {
                        // Vinheta índigo-violeta nos cantos + braços espirais
                        Color ink = new Color(0.11f, 0.04f, 0.24f, a * 0.28f);
                        float band = minDim * 0.18f;
                        p.fillColor = ink;
                        DrawCornerInkBlob(p, 0f, 0f, band * 1.6f, band * 1.25f, 1f, 1f);
                        DrawCornerInkBlob(p, w, 0f, band * 1.6f, band * 1.25f, -1f, 1f);
                        DrawCornerInkBlob(p, 0f, h, band * 1.6f, band * 1.25f, 1f, -1f);
                        DrawCornerInkBlob(p, w, h, band * 1.6f, band * 1.25f, -1f, -1f);
                        for (int s = 0; s < 5; s++)
                        {
                            float startA = s * (Mathf.PI * 2f / 5f) + TimeSec * 0.55f;
                            p.lineWidth = 3.2f;
                            p.strokeColor = s % 2 == 0 ? c2 : c1;
                            p.BeginPath();
                            for (int step = 0; step <= 14; step++)
                            {
                                float u = step / 14f;
                                float ang = startA + u * 1.35f;
                                float rad = Mathf.Lerp(minDim * 0.26f, minDim * 0.48f, u);
                                Vector2 pt = Polar(cx, cy, ang, rad);
                                if (step == 0) p.MoveTo(pt); else p.LineTo(pt);
                            }
                            p.Stroke();
                        }
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.CelestialFeather:
                    {
                        // Arcos alados esmeralda-violeta + faíscas estelares cadentes
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int wIdx = 0; wIdx < 4; wIdx++)
                            {
                                float baseDeg = side > 0 ? -42f + wIdx * 16f : 222f - wIdx * 16f;
                                float endDeg = baseDeg + (side > 0 ? 46f : -46f);
                                float rad = minDim * (0.31f + wIdx * 0.045f);
                                p.lineWidth = 2.8f - wIdx * 0.4f;
                                p.strokeColor = wIdx % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, baseDeg, endDeg,
                                    side > 0 ? ArcDirection.Clockwise : ArcDirection.CounterClockwise);
                                p.Stroke();
                            }
                        }
                        for (int sp = 0; sp < 10; sp++)
                        {
                            float fx = w * (0.08f + ((sp * 0.097f + TimeSec * 0.04f) % 0.84f));
                            float fy = h * ((sp * 0.17f + TimeSec * (0.18f + (sp % 3) * 0.06f)) % 1f);
                            if (Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, cy)) < minDim * 0.21f) continue;
                            DrawDiamond(p, new Vector2(fx, fy), 4.5f, sp % 2 == 0 ? c2 : cWhite, false, 1.5f);
                        }
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.ThalassoTide:
                    {
                        // Chevrons laterais de maré carmesim-dourada
                        for (int c = 0; c < 3; c++)
                        {
                            float off = Mathf.Repeat(t * 1.1f + c * 0.33f, 1f);
                            float dx = Mathf.Lerp(w * 0.48f, w * 0.24f, off);
                            float halfH = minDim * (0.28f - off * 0.06f);
                            Color cc = new Color(c % 2 == 0 ? Primary.r : Secondary.r, c % 2 == 0 ? Primary.g : Secondary.g, c % 2 == 0 ? Primary.b : Secondary.b, a * 0.46f * (1f - off * 0.5f));
                            p.lineWidth = 3.2f - c * 0.6f;
                            p.strokeColor = cc;
                            // esquerda
                            p.BeginPath();
                            p.MoveTo(new Vector2(cx - dx - 40f, cy - halfH));
                            p.LineTo(new Vector2(cx - dx, cy));
                            p.LineTo(new Vector2(cx - dx - 40f, cy + halfH));
                            p.Stroke();
                            // direita
                            p.BeginPath();
                            p.MoveTo(new Vector2(cx + dx + 40f, cy - halfH));
                            p.LineTo(new Vector2(cx + dx, cy));
                            p.LineTo(new Vector2(cx + dx + 40f, cy + halfH));
                            p.Stroke();
                        }
                        p.lineWidth = 2.0f;
                        p.strokeColor = cSoft;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.33f, 0f, 360f);
                        p.ClosePath();
                        p.Stroke();
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.VeilAurora:
                    {
                        // Fitas senoidais de aurora cristalina no topo e na base
                        for (int band = 0; band < 3; band++)
                        {
                            Color bc = band % 2 == 0 ? c1 : c2;
                            float amp = minDim * (0.025f + band * 0.012f);
                            float topY = h * (0.09f + band * 0.032f);
                            float botY = h * (0.91f - band * 0.032f);
                            DrawSineRibbon(p, w, topY, amp, 2.2f + band * 0.5f, TimeSec * (1.8f + band * 0.4f) + band, bc, 2.4f);
                            DrawSineRibbon(p, w, botY, amp, 2.0f + band * 0.4f, -TimeSec * (1.6f + band * 0.35f) + band, bc, 2.4f);
                        }
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.HyperboreanCryo:
                    {
                        // Fraturas geométricas criogênicas saindo dos 4 cantos
                        Vector2[] corners = { new Vector2(0f, 0f), new Vector2(w, 0f), new Vector2(0f, h), new Vector2(w, h) };
                        for (int i = 0; i < corners.Length; i++)
                        {
                            Vector2 dir = (new Vector2(cx, cy) - corners[i]).normalized;
                            Vector2 perp = new Vector2(-dir.y, dir.x);
                            for (int b = -1; b <= 1; b++)
                            {
                                float reach = minDim * (0.28f + (b == 0 ? 0.08f : 0f) + 0.05f * t);
                                Vector2 p1 = corners[i] + dir * (reach * 0.45f) + perp * (b * minDim * 0.06f);
                                Vector2 p2 = corners[i] + dir * (reach * 0.78f) + perp * (b * minDim * 0.11f + (b == 0 ? 18f : -14f));
                                Vector2 p3 = corners[i] + dir * reach + perp * (b * minDim * 0.14f);
                                p.lineWidth = b == 0 ? 2.8f : 1.7f;
                                p.strokeColor = b == 0 ? cWhite : (b < 0 ? c1 : c2);
                                p.BeginPath();
                                p.MoveTo(corners[i]);
                                p.LineTo(p1);
                                p.LineTo(p2);
                                p.LineTo(p3);
                                p.Stroke();
                            }
                        }
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * (0.31f + 0.03f * t), 6, TimeSec * 14f, c1, 2.0f);
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.ObsidianMagma:
                    {
                        // Fissuras vulcânicas laranja-violeta + marcas de meteoro
                        for (int f = 0; f < 8; f++)
                        {
                            float ang = f * (Mathf.PI * 0.25f) + 0.12f;
                            Vector2 p0 = Polar(cx, cy, ang, minDim * 0.49f);
                            Vector2 p1 = Polar(cx, cy, ang + 0.09f, minDim * 0.41f);
                            Vector2 p2 = Polar(cx, cy, ang - 0.06f, minDim * 0.34f);
                            Vector2 p3 = Polar(cx, cy, ang + 0.04f, minDim * 0.28f);
                            p.lineWidth = f % 2 == 0 ? 3.0f : 2.0f;
                            p.strokeColor = f % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(p0); p.LineTo(p1); p.LineTo(p2); p.LineTo(p3);
                            p.Stroke();
                        }
                        for (int m = 0; m < 6; m++)
                        {
                            float ang = m * (Mathf.PI / 3f) + t * 0.7f;
                            Vector2 pt = Polar(cx, cy, ang, minDim * (0.39f - t * 0.10f));
                            p.lineWidth = 2.0f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(pt + new Vector2(-12f, -18f));
                            p.LineTo(pt);
                            p.Stroke();
                            DrawDiamond(p, pt, 5.5f, c1, true, 1.5f);
                        }
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.SakuraMandala:
                    {
                        // Anel dourado-rosa + pétalas diamante sakura flutuando
                        float ringR = minDim * (0.31f + 0.02f * Mathf.Sin(TimeSec * 3f));
                        p.lineWidth = 2.4f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), ringR, 0f, 360f);
                        p.ClosePath();
                        p.Stroke();
                        p.lineWidth = 1.4f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        DrawOpenArc(p, new Vector2(cx, cy), ringR + 10f, TimeSec * 22f, 280f);
                        p.Stroke();

                        for (int s = 0; s < 14; s++)
                        {
                            float ang = s * (Mathf.PI * 2f / 14f) + TimeSec * 0.28f;
                            float rad = minDim * (0.30f + 0.12f * ((s * 37 % 10) / 10f)) + 10f * Mathf.Sin(TimeSec * 2.2f + s);
                            Vector2 pt = Polar(cx, cy, ang, rad);
                            float size = 5.5f + (s % 3) * 1.8f;
                            DrawDiamond(p, pt, size, s % 3 == 0 ? c2 : c1, true, 1.2f);
                        }
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.VoidHierophantSixSeals:
                    {
                        // 6 selos hexagonais violeta-ciano orbitando + teia mística
                        float orbitR = minDim * (0.34f + 0.02f * pulse);
                        Vector2[] seals = new Vector2[6];
                        for (int s = 0; s < 6; s++)
                        {
                            float ang = s * (Mathf.PI / 3f) + TimeSec * 0.55f - Mathf.PI * 0.5f;
                            seals[s] = Polar(cx, cy, ang, orbitR);
                        }
                        p.lineWidth = 1.6f;
                        p.strokeColor = cSoft;
                        for (int s = 0; s < 6; s++)
                        {
                            p.BeginPath();
                            p.MoveTo(seals[s]);
                            p.LineTo(seals[(s + 2) % 6]);
                            p.Stroke();
                        }
                        for (int s = 0; s < 6; s++)
                        {
                            bool lit = (t * 6f) >= s;
                            Color sc = lit ? (s % 2 == 0 ? c1 : c2) : cSoft;
                            DrawPolygonOutline(p, seals[s], lit ? 24f * pulse : 18f, 6, -TimeSec * 40f + s * 30f, sc, lit ? 2.6f : 1.6f);
                            DrawPolygonOutline(p, seals[s], 11f, 6, TimeSec * 60f, lit ? cWhite : cSoft, 1.4f);
                        }
                        break;
                    }
                    case SpaceMonsterSkillUxArchetype.CosmicNebulaCataclysm:
                    default:
                    {
                        // Duplo anel expansivo de nebulosa + raios de supernova
                        float rOut = minDim * (0.28f + t * 0.14f);
                        float rIn = minDim * (0.23f + t * 0.09f);
                        p.lineWidth = 3.6f * (1f - t * 0.35f);
                        p.strokeColor = c1;
                        p.BeginPath();
                        DrawOpenArc(p, new Vector2(cx, cy), rOut, -TimeSec * 38f, 300f);
                        p.Stroke();
                        p.lineWidth = 2.6f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        DrawOpenArc(p, new Vector2(cx, cy), rIn, TimeSec * 52f, 260f);
                        p.Stroke();
                        for (int r = 0; r < 12; r++)
                        {
                            float ang = r * (Mathf.PI / 6f) + TimeSec * 0.32f;
                            float len0 = minDim * (0.29f + 0.02f * pulse);
                            float len1 = minDim * (r % 2 == 0 ? 0.48f : 0.40f);
                            p.lineWidth = r % 2 == 0 ? 2.6f : 1.6f;
                            p.strokeColor = r % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(Polar(cx, cy, ang, len0));
                            p.LineTo(Polar(cx, cy, ang, len1));
                            p.Stroke();
                        }
                        break;
                    }
                }
            }

            private static void DrawOpenArc(Painter2D p, Vector2 center, float radius, float rawStartDeg, float sweepDeg)
            {
                float startDeg = Mathf.Repeat(rawStartDeg, 360f);
                p.Arc(center, radius, startDeg, startDeg + sweepDeg,
                    sweepDeg >= 0f ? ArcDirection.Clockwise : ArcDirection.CounterClockwise);
            }

            private static Vector2 Polar(float cx, float cy, float radAngle, float radius)
            {
                return new Vector2(cx + Mathf.Cos(radAngle) * radius, cy + Mathf.Sin(radAngle) * radius);
            }

            private static void DrawDiamond(Painter2D p, Vector2 c, float r, Color col, bool fill, float width)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(c.x, c.y - r));
                p.LineTo(new Vector2(c.x + r * 0.72f, c.y));
                p.LineTo(new Vector2(c.x, c.y + r));
                p.LineTo(new Vector2(c.x - r * 0.72f, c.y));
                p.ClosePath();
                if (fill)
                {
                    p.fillColor = col;
                    p.Fill();
                }
                else
                {
                    p.lineWidth = width;
                    p.strokeColor = col;
                    p.Stroke();
                }
            }

            private static void DrawPolygonOutline(Painter2D p, Vector2 c, float r, int sides, float rotDeg, Color col, float width)
            {
                p.lineWidth = width;
                p.strokeColor = col;
                p.BeginPath();
                for (int i = 0; i < sides; i++)
                {
                    float a = (rotDeg * Mathf.Deg2Rad) + (i / (float)sides) * Mathf.PI * 2f;
                    Vector2 pt = Polar(c.x, c.y, a, r);
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.ClosePath();
                p.Stroke();
            }

            private static void DrawSineRibbon(Painter2D p, float w, float baseY, float amp, float freq, float phase, Color col, float width)
            {
                p.lineWidth = width;
                p.strokeColor = col;
                p.BeginPath();
                const int segs = 28;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float x = u * w;
                    float y = baseY + Mathf.Sin(u * Mathf.PI * 2f * freq + phase) * amp;
                    if (i == 0) p.MoveTo(new Vector2(x, y)); else p.LineTo(new Vector2(x, y));
                }
                p.Stroke();
            }

            private static void DrawCornerInkBlob(Painter2D p, float ox, float oy, float rx, float ry, float sx, float sy)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(ox, oy));
                p.LineTo(new Vector2(ox + rx * sx, oy));
                p.QuadraticCurveTo(new Vector2(ox + rx * 0.55f * sx, oy + ry * 0.45f * sy), new Vector2(ox, oy + ry * sy));
                p.ClosePath();
                p.Fill();
            }
        }

        private sealed class SkillSlotWidgets
        {
            public VisualElement SlotWrap;
            public VisualElement IconBox;
            public Image IconImg;
            public VisualElement CdCurtain;
            public Label StateLbl;
            public VisualElement CastBarBg;
            public VisualElement CastBarFill;
            public Label ShortNameLbl;
            public Label UltBadge;
        }

        private sealed class DebuffPillWidgets
        {
            public VisualElement Root;
            public Image Icon;
            public Label NameLbl;
            public Label TimeLbl;
            public VisualElement TimerFill;
        }

        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private const float TargetCardHeight = 180f;
        private const float TelegraphBannerHeight = 42f;
        private const float DebuffRowHeight = 38f;
        private const float ReticleHalfSize = 38f;
        private const float ReticlePad = 8f;

        private SpaceFlightWorld3DController _flightCtrl;
        private VisualElement _root;
        private int _lastParentChildCount = -1;

        // Cached sibling HUD references for dynamic non-overlapping placement across all resolutions
        private VisualElement _crosshairEl;
        private VisualElement _combatDockEl;
        private VisualElement _cosmicStripEl;
        private VisualElement _autopilotPillEl;
        private VisualElement _bossBarEl;
        private VisualElement _warningPillWrapEl;
        private VisualElement _warningPillEl;
        private VisualElement _storyHudCardEl;
        private VisualElement _shipUxBannerEl;
        private VisualElement _armadaDockEl;
        private VisualElement _armadaTooltipEl;
        private VisualElement _xpDockEl;
        private VisualElement _invulnBadgeEl;
        private VisualElement _leftTacticalDockEl;
        private VisualElement _mineRemoteDockEl;
        private VisualElement _storyRadioCardEl;
        private VisualElement _bountiesDrawerEl;
        private VisualElement _quickSwapDrawerEl;

        // Target lock 3-skill tactical card
        private VisualElement _targetWrap;
        private VisualElement _targetCard;
        private Image _targetPortraitImg;
        private Image _targetPortraitBezelImg;
        private Label _tierBadgeLbl;
        private Label _levelPillLbl;
        private Label _distPillLbl;
        private Label _targetNameLbl;
        private VisualElement _shieldFill;
        private Label _shieldValLbl;
        private VisualElement _hpFill;
        private Label _hpValLbl;
        private readonly SkillSlotWidgets[] _skillSlots = new SkillSlotWidgets[3];
        private string _renderedTargetSpeciesId = "";
        private bool _renderedIsPt;

        // Fullscreen telegraph canvas + rotating PNG sigil + compact left-side cast toast
        private ThreatArchetypeCanvas _threatCanvas;
        private Image _sigilImg;
        private VisualElement _telegraphBannerWrap;
        private VisualElement _telegraphBanner;
        private VisualElement _telegraphAccentRail;
        private VisualElement _telegraphIconWrap;
        private Image _telegraphIconImg;
        private Label _telegraphAlertTagLbl;
        private Label _telegraphSourceLbl;
        private Label _telegraphTimerLbl;
        private Label _telegraphTitleLbl;
        private VisualElement _telegraphBarFill;
        private Label _telegraphEffectLbl;

        // Debuff pills row
        private VisualElement _debuffRow;
        private readonly List<DebuffPillWidgets> _debuffPool = new List<DebuffPillWidgets>(10);

        private float _sigilAngleDeg;
        private bool _wasTelegraphVisible;
        private float _lastTargetTop = -1f;
        private float _lastTelegraphTop = -1f;
        private float _lastDebuffTop = -1f;
        private float _lastCardScale = -1f;
        private float _lastTeleCardScale = -1f;

        public void Mount(VisualElement parent, SpaceFlightWorld3DController flightCtrl)
        {
            Dispose();
            if (parent == null) return;
            _flightCtrl = flightCtrl;

            _root = new VisualElement { name = "SpaceMonsterSkillUxRoot", pickingMode = PickingMode.Ignore };
            _root.AddToClassList("sm-root");

            var sheet = Resources.Load<StyleSheet>("UI/SpaceMonsterSkillUx");
            if (sheet != null) _root.styleSheets.Add(sheet);

            BuildTelegraphStage();
            BuildTargetCard();
            BuildDebuffRow();

            parent.Add(_root);
        }

        private void BuildTelegraphStage()
        {
            var stage = new VisualElement { pickingMode = PickingMode.Ignore };
            stage.AddToClassList("sm-telegraph-stage");

            _threatCanvas = new ThreatArchetypeCanvas();
            _threatCanvas.style.display = DisplayStyle.None;
            stage.Add(_threatCanvas);

            _sigilImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
            _sigilImg.AddToClassList("sm-sigil-img");
            _sigilImg.style.display = DisplayStyle.None;
            stage.Add(_sigilImg);

            _telegraphBannerWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            _telegraphBannerWrap.AddToClassList("sm-telegraph-banner-wrap");
            _telegraphBannerWrap.style.display = DisplayStyle.None;

            _telegraphBanner = new VisualElement { name = "SpaceMonsterTelegraphBanner", pickingMode = PickingMode.Ignore };
            _telegraphBanner.AddToClassList("sm-telegraph-banner");
            _telegraphBanner.style.display = DisplayStyle.None;

            _telegraphAccentRail = new VisualElement { pickingMode = PickingMode.Ignore };
            _telegraphAccentRail.AddToClassList("sm-telegraph-accent-rail");
            _telegraphBanner.Add(_telegraphAccentRail);

            _telegraphIconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            _telegraphIconWrap.AddToClassList("sm-telegraph-icon-wrap");
            _telegraphIconImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
            _telegraphIconImg.AddToClassList("sm-telegraph-icon-img");
            _telegraphIconWrap.Add(_telegraphIconImg);
            _telegraphBanner.Add(_telegraphIconWrap);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("sm-telegraph-info");

            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("sm-telegraph-kicker-row");
            _telegraphAlertTagLbl = new Label("AMEAÇA") { pickingMode = PickingMode.Ignore };
            _telegraphAlertTagLbl.AddToClassList("sm-telegraph-alert-tag");
            _telegraphSourceLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphSourceLbl.AddToClassList("sm-telegraph-source");
            _telegraphTimerLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphTimerLbl.AddToClassList("sm-telegraph-timer");
            kickerRow.Add(_telegraphAlertTagLbl);
            kickerRow.Add(_telegraphSourceLbl);
            kickerRow.Add(_telegraphTimerLbl);

            var titleRow = new VisualElement { pickingMode = PickingMode.Ignore };
            titleRow.AddToClassList("sm-telegraph-title-row");
            _telegraphTitleLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphTitleLbl.AddToClassList("sm-telegraph-title");
            _telegraphEffectLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphEffectLbl.AddToClassList("sm-telegraph-effect-pill");
            titleRow.Add(_telegraphTitleLbl);
            titleRow.Add(_telegraphEffectLbl);

            info.Add(kickerRow);
            info.Add(titleRow);
            _telegraphBanner.Add(info);

            var barBg = new VisualElement { pickingMode = PickingMode.Ignore };
            barBg.AddToClassList("sm-telegraph-bar-bg");
            _telegraphBarFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _telegraphBarFill.AddToClassList("sm-telegraph-bar-fill");
            barBg.Add(_telegraphBarFill);
            _telegraphBanner.Add(barBg);

            _telegraphBannerWrap.Add(_telegraphBanner);
            stage.Add(_telegraphBannerWrap);
            _root.Add(stage);
        }

        private void BuildTargetCard()
        {
            _targetWrap = new VisualElement { name = "SpaceMonsterTargetWrap", pickingMode = PickingMode.Ignore };
            _targetWrap.AddToClassList("sm-target-wrap");
            _targetWrap.style.display = DisplayStyle.None;

            var card = new VisualElement { name = "SpaceMonsterTargetCard", pickingMode = PickingMode.Ignore };
            card.AddToClassList("sm-target-card");
            _targetCard = card;

            var bg = new Image { pickingMode = PickingMode.Ignore, image = LoadTex(SpaceMonsterCatalog.FrameTargetSkillsTray), scaleMode = ScaleMode.StretchToFill };
            bg.AddToClassList("sm-target-frame-bg");
            card.Add(bg);

            var portraitClip = new VisualElement { pickingMode = PickingMode.Ignore };
            portraitClip.AddToClassList("sm-target-portrait-clip");
            _targetPortraitImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleAndCrop };
            _targetPortraitImg.AddToClassList("sm-target-portrait-img");
            portraitClip.Add(_targetPortraitImg);
            card.Add(portraitClip);

            _targetPortraitBezelImg = new Image { pickingMode = PickingMode.Ignore, image = LoadTex(SpaceMonsterCatalog.FramePortraitBezel), scaleMode = ScaleMode.ScaleToFit };
            _targetPortraitBezelImg.AddToClassList("sm-target-portrait-bezel");
            card.Add(_targetPortraitBezelImg);

            var mid = new VisualElement { pickingMode = PickingMode.Ignore };
            mid.AddToClassList("sm-target-mid");

            var badgeRow = new VisualElement { pickingMode = PickingMode.Ignore };
            badgeRow.AddToClassList("sm-target-badge-row");
            _tierBadgeLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _tierBadgeLbl.AddToClassList("sm-tier-badge");
            _levelPillLbl = new Label("NV 1") { pickingMode = PickingMode.Ignore };
            _levelPillLbl.AddToClassList("sm-meta-pill");
            _distPillLbl = new Label("0 m") { pickingMode = PickingMode.Ignore };
            _distPillLbl.AddToClassList("sm-meta-pill");
            badgeRow.Add(_tierBadgeLbl);
            badgeRow.Add(_levelPillLbl);
            badgeRow.Add(_distPillLbl);

            _targetNameLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _targetNameLbl.AddToClassList("sm-target-name");

            // BioShield Bar
            var sRow = new VisualElement { pickingMode = PickingMode.Ignore };
            sRow.AddToClassList("sm-bar-row");
            var sTag = new Label("BIO") { pickingMode = PickingMode.Ignore };
            sTag.AddToClassList("sm-bar-tag");
            var sBg = new VisualElement { pickingMode = PickingMode.Ignore };
            sBg.AddToClassList("sm-bar-bg");
            _shieldFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _shieldFill.AddToClassList("sm-bar-fill-shield");
            _shieldValLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _shieldValLbl.AddToClassList("sm-bar-value");
            sBg.Add(_shieldFill);
            sBg.Add(_shieldValLbl);
            sRow.Add(sTag);
            sRow.Add(sBg);

            // HP Bar
            var hRow = new VisualElement { pickingMode = PickingMode.Ignore };
            hRow.AddToClassList("sm-bar-row");
            var hTag = new Label("HP") { pickingMode = PickingMode.Ignore };
            hTag.AddToClassList("sm-bar-tag");
            hTag.style.color = new Color(1.00f, 0.72f, 0.76f);
            var hBg = new VisualElement { pickingMode = PickingMode.Ignore };
            hBg.AddToClassList("sm-bar-bg");
            hBg.AddToClassList("sm-bar-bg--hp");
            _hpFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _hpFill.AddToClassList("sm-bar-fill-hp");
            _hpValLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _hpValLbl.AddToClassList("sm-bar-value");
            hBg.Add(_hpFill);
            hBg.Add(_hpValLbl);
            hRow.Add(hTag);
            hRow.Add(hBg);

            mid.Add(badgeRow);
            mid.Add(_targetNameLbl);
            mid.Add(sRow);
            mid.Add(hRow);
            card.Add(mid);

            // Live 3-Skill Icon Tray centered squarely over the 3 cyan brackets in frame_sm_target_skills_tray.png
            // Bracket centers at 720x180: 494.7, 553.7, 612.8 -> slot width 54 => left: 468, 527, 586
            float[] slotLefts = { 468f, 527f, 586f };
            for (int i = 0; i < 3; i++)
            {
                var slotWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                slotWrap.AddToClassList("sm-skill-slot");
                slotWrap.style.left = slotLefts[i];

                var iconBox = new VisualElement { pickingMode = PickingMode.Ignore };
                iconBox.AddToClassList("sm-skill-icon-box");

                var iconImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
                iconImg.AddToClassList("sm-skill-icon-img");
                iconBox.Add(iconImg);

                var curtain = new VisualElement { pickingMode = PickingMode.Ignore };
                curtain.AddToClassList("sm-skill-cd-curtain");
                iconBox.Add(curtain);

                var stateLbl = new Label("") { pickingMode = PickingMode.Ignore };
                stateLbl.AddToClassList("sm-skill-state-lbl");
                iconBox.Add(stateLbl);

                var castBg = new VisualElement { pickingMode = PickingMode.Ignore };
                castBg.AddToClassList("sm-skill-cast-bar-bg");
                var castFill = new VisualElement { pickingMode = PickingMode.Ignore };
                castFill.AddToClassList("sm-skill-cast-bar-fill");
                castBg.Add(castFill);
                iconBox.Add(castBg);

                slotWrap.Add(iconBox);

                Label ultBadge = null;
                if (i == 2)
                {
                    ultBadge = new Label("ULT") { pickingMode = PickingMode.Ignore };
                    ultBadge.AddToClassList("sm-skill-ult-badge");
                    slotWrap.Add(ultBadge);
                }

                var shortLbl = new Label("") { pickingMode = PickingMode.Ignore };
                shortLbl.AddToClassList("sm-skill-short-name");
                slotWrap.Add(shortLbl);

                card.Add(slotWrap);
                _skillSlots[i] = new SkillSlotWidgets
                {
                    SlotWrap = slotWrap,
                    IconBox = iconBox,
                    IconImg = iconImg,
                    CdCurtain = curtain,
                    StateLbl = stateLbl,
                    CastBarBg = castBg,
                    CastBarFill = castFill,
                    ShortNameLbl = shortLbl,
                    UltBadge = ultBadge
                };
            }

            _targetWrap.Add(card);
            _root.Add(_targetWrap);
        }

        private void BuildDebuffRow()
        {
            _debuffRow = new VisualElement { name = "SpaceMonsterDebuffRow", pickingMode = PickingMode.Ignore };
            _debuffRow.AddToClassList("sm-debuff-row");
            _debuffRow.style.display = DisplayStyle.None;
            _root.Add(_debuffRow);
        }

        private DebuffPillWidgets GetOrCreateDebuffPill(int index)
        {
            while (_debuffPool.Count <= index)
            {
                var pill = new VisualElement { pickingMode = PickingMode.Ignore };
                pill.AddToClassList("sm-debuff-pill");

                var icon = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
                icon.AddToClassList("sm-debuff-icon");
                pill.Add(icon);

                var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
                textCol.AddToClassList("sm-debuff-text-col");
                var nameLbl = new Label("") { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("sm-debuff-label");
                var timeLbl = new Label("") { pickingMode = PickingMode.Ignore };
                timeLbl.AddToClassList("sm-debuff-time");
                textCol.Add(nameLbl);
                textCol.Add(timeLbl);
                pill.Add(textCol);

                var tBg = new VisualElement { pickingMode = PickingMode.Ignore };
                tBg.AddToClassList("sm-debuff-timer-bg");
                var tFill = new VisualElement { pickingMode = PickingMode.Ignore };
                tFill.AddToClassList("sm-debuff-timer-fill");
                tBg.Add(tFill);
                pill.Add(tBg);

                _debuffRow.Add(pill);
                _debuffPool.Add(new DebuffPillWidgets
                {
                    Root = pill,
                    Icon = icon,
                    NameLbl = nameLbl,
                    TimeLbl = timeLbl,
                    TimerFill = tFill
                });
            }
            return _debuffPool[index];
        }

        private void EnsureSiblingRefs()
        {
            var parent = _root?.parent;
            if (parent == null) return;

            bool needsRequery = parent.childCount != _lastParentChildCount
                || !IsRefAttached(_crosshairEl)
                || !IsRefAttached(_combatDockEl)
                || !IsRefAttached(_xpDockEl)
                || !IsRefAttached(_leftTacticalDockEl)
                || !IsRefAttached(_storyHudCardEl)
                || !IsRefAttached(_storyRadioCardEl)
                || !IsRefAttached(_shipUxBannerEl)
                || !IsRefAttached(_armadaDockEl)
                || !IsRefAttached(_bossBarEl);
            if (!needsRequery) return;
            _lastParentChildCount = parent.childCount;

            _crosshairEl = parent.Q("SpaceCrosshairArt");
            _combatDockEl = parent.Q("SpaceShipSkillsAndVitalsDock");
            _cosmicStripEl = parent.Q("CosmicActTacticalStrip");
            _autopilotPillEl = parent.Q("SpaceAutopilotPill");
            _bossBarEl = parent.Q("SpaceOrbitalBossBar");
            _warningPillWrapEl = parent.Q("SpaceWarningPillWrap");
            _warningPillEl = _warningPillWrapEl?.Q("SpaceWarningPill");
            _xpDockEl = parent.Q("SpaceXpTopLeftCrystalDock");
            _invulnBadgeEl = parent.Q("SpaceInvulnerableBadge");
            _leftTacticalDockEl = parent.Q("SpaceLeftTacticalDock");
            _mineRemoteDockEl = parent.Q("SpaceMineRemoteDock");
            _bountiesDrawerEl = parent.Q("SpaceBountiesDrawer");
            _quickSwapDrawerEl = parent.Q("SpaceQuickShipSwapDrawer");
            var shipUxRoot = parent.Q("ArmadaUniqueSkillUxRoot");
            if (shipUxRoot != null)
            {
                _storyHudCardEl = shipUxRoot.Q(className: "story-hud-wrap");
                _storyRadioCardEl = shipUxRoot.Q(className: "story-radio-card");
                _shipUxBannerEl = shipUxRoot.Q(className: "armada-ux-banner");
                _armadaDockEl = shipUxRoot.Q(className: "armada-dock-wrap");
                _armadaTooltipEl = shipUxRoot.Q(className: "armada-skill-tooltip");
            }
            else
            {
                _storyHudCardEl = null;
                _storyRadioCardEl = null;
                _shipUxBannerEl = null;
                _armadaDockEl = null;
                _armadaTooltipEl = null;
            }
        }

        private static bool IsRefAttached(VisualElement el) => el != null && el.panel != null;

        private void ApplyResponsiveCardScale(float targetScale, float teleScale)
        {
            if (Mathf.Abs(targetScale - _lastCardScale) > 0.005f)
            {
                _lastCardScale = targetScale;
                if (_targetCard != null) _targetCard.style.scale = new Scale(new Vector3(targetScale, targetScale, 1f));
            }
            if (Mathf.Abs(teleScale - _lastTeleCardScale) > 0.005f)
            {
                _lastTeleCardScale = teleScale;
                if (_telegraphBanner != null) _telegraphBanner.style.scale = new Scale(new Vector3(teleScale, teleScale, 1f));
            }
        }

        private void ResolveVerticalLayout(
            bool showTarget,
            bool killBannerActive,
            int debuffCount,
            out float targetTop,
            out float teleTop,
            out float debuffTop)
        {
            float panelH = _root.resolvedStyle.height;
            if (float.IsNaN(panelH) || panelH < 200f) panelH = 1080f;
            float rootTopY = float.IsNaN(_root.worldBound.yMin) ? 0f : _root.worldBound.yMin;

            float cardScale = panelH < 900f ? 0.78f : 1f;
            float teleScale = panelH < 900f ? 0.88f : 1f;
            ApplyResponsiveCardScale(cardScale, teleScale);
            float effTargetH = TargetCardHeight * cardScale;
            float effTeleH = TelegraphBannerHeight * teleScale;
            float effDebuffH = debuffCount > 5 ? (DebuffRowHeight * 2f + 6f) : DebuffRowHeight;

            float crossTop = panelH * 0.5f - ReticleHalfSize;
            float crossBot = panelH * 0.5f + ReticleHalfSize;
            if (IsElementVisible(_crosshairEl) && _crosshairEl.worldBound.height > 10f)
            {
                crossTop = _crosshairEl.worldBound.yMin - rootTopY;
                crossBot = _crosshairEl.worldBound.yMax - rootTopY;
            }
            float crossGuardTop = crossTop - ReticlePad;
            float crossGuardBot = crossBot + ReticlePad;

            float bottomObstacleTop = panelH - (panelH < 900f ? 210f : 310f);
            if (IsElementVisible(_combatDockEl) && _combatDockEl.worldBound.height > 10f && !float.IsNaN(_combatDockEl.worldBound.yMin))
                bottomObstacleTop = Mathf.Min(bottomObstacleTop, _combatDockEl.worldBound.yMin - rootTopY);
            if (IsElementVisible(_armadaDockEl) && _armadaDockEl.worldBound.height > 10f && !float.IsNaN(_armadaDockEl.worldBound.yMin))
                bottomObstacleTop = Mathf.Min(bottomObstacleTop, _armadaDockEl.worldBound.yMin - rootTopY);
            if (IsElementVisible(_armadaTooltipEl) && _armadaTooltipEl.worldBound.height > 10f && !float.IsNaN(_armadaTooltipEl.worldBound.yMin))
                bottomObstacleTop = Mathf.Min(bottomObstacleTop, _armadaTooltipEl.worldBound.yMin - rootTopY);

            float topObstacleBottom = 0f;
            if (killBannerActive)
                topObstacleBottom = Mathf.Max(topObstacleBottom, 344f);
            topObstacleBottom = Mathf.Max(topObstacleBottom, GetSiblingBottom(_cosmicStripEl, rootTopY, 222f));
            topObstacleBottom = Mathf.Max(topObstacleBottom, GetSiblingBottom(_autopilotPillEl, rootTopY, 80f));
            topObstacleBottom = Mathf.Max(topObstacleBottom, GetSiblingBottom(_bossBarEl, rootTopY, killBannerActive ? 268f : 186f));
            if (_warningPillWrapEl != null && (_warningPillEl == null || IsElementVisible(_warningPillEl)))
            {
                float warnFallback = killBannerActive ? 374f
                    : (IsElementVisible(_storyHudCardEl) ? 288f
                    : (IsElementVisible(_bossBarEl) ? 222f
                    : (IsElementVisible(_cosmicStripEl) ? 164f
                    : (IsElementVisible(_autopilotPillEl) ? 120f : 88f))));
                topObstacleBottom = Mathf.Max(topObstacleBottom, GetSiblingBottom(_warningPillWrapEl, rootTopY, warnFallback));
            }
            topObstacleBottom = Mathf.Max(topObstacleBottom, GetSiblingBottom(_storyHudCardEl, rootTopY, 256f));
            topObstacleBottom = Mathf.Max(topObstacleBottom, GetSiblingBottom(_shipUxBannerEl, rootTopY, 354f));

            float defaultTargetTop = topObstacleBottom > 0f ? topObstacleBottom + 6f : 16f;
            targetTop = defaultTargetTop;
            if (showTarget && targetTop + effTargetH > crossGuardTop)
            {
                float targetBelow = crossGuardBot + 4f;
                if (targetBelow + effTargetH <= bottomObstacleTop)
                    targetTop = targetBelow;
                else
                    targetTop = Mathf.Min(targetBelow, Mathf.Max(8f, bottomObstacleTop - effTargetH));
            }
            float targetBot = targetTop + effTargetH;

            // Anchor compact telegraph toast on the left rail, completely clear of top-center story/target cards
            teleTop = ResolveTelegraphLeftTop(panelH, rootTopY, effTeleH);

            // Pick highest-priority debuff row slot clear of reticle, target card, and bottom dock/tooltip
            float crossDebuffTop = crossTop - 4f;
            float crossDebuffBot = crossBot + 4f;
            float safeDockAnchor = Mathf.Max(crossGuardBot + 6f, bottomObstacleTop - effDebuffH - 6f);
            if (safeDockAnchor + effDebuffH > bottomObstacleTop - 2f)
                safeDockAnchor = Mathf.Max(8f, crossGuardTop - effDebuffH - 6f);
            float[] candidates =
            {
                crossBot + 12f,
                showTarget ? (targetBot + 4f) : (topObstacleBottom > 0f ? topObstacleBottom + 6f : 24f),
                bottomObstacleTop - effDebuffH - 6f,
                crossGuardTop - effDebuffH - 6f
            };
            debuffTop = safeDockAnchor;
            for (int c = 0; c < candidates.Length; c++)
            {
                float y0 = candidates[c];
                float y1 = y0 + effDebuffH;
                if (y0 < 8f || y1 > bottomObstacleTop - 4f) continue;
                if (OverlapsVertical(y0, y1, crossDebuffTop, crossDebuffBot)) continue;
                if (showTarget && OverlapsVertical(y0, y1, targetTop, targetBot)) continue;
                debuffTop = y0;
                break;
            }
        }

        private float ResolveTelegraphLeftTop(float panelH, float rootTopY, float effTeleH)
        {
            float minLeftTop = 12f;
            float xpBot = GetSiblingBottom(_xpDockEl, rootTopY, panelH < 900f ? 96f : 134f);
            if (xpBot > 0f) minLeftTop = Mathf.Max(minLeftTop, xpBot + 10f);
            float invulnBot = GetSiblingBottom(_invulnBadgeEl, rootTopY, 176f);
            if (invulnBot > 0f) minLeftTop = Mathf.Max(minLeftTop, invulnBot + 8f);
            float radioBot = GetSiblingBottom(_storyRadioCardEl, rootTopY, 330f);
            if (radioBot > 0f) minLeftTop = Mathf.Max(minLeftTop, radioBot + 8f);
            float bountiesBot = GetSiblingBottom(_bountiesDrawerEl, rootTopY, 460f);
            if (bountiesBot > 0f) minLeftTop = Mathf.Max(minLeftTop, bountiesBot + 8f);
            float swapBot = GetSiblingBottom(_quickSwapDrawerEl, rootTopY, 460f);
            if (swapBot > 0f) minLeftTop = Mathf.Max(minLeftTop, swapBot + 8f);

            float maxLeftBottom = panelH - 18f;
            TryClampBottomAbove(_leftTacticalDockEl, rootTopY, panelH - 400f, 10f, minLeftTop, effTeleH, ref maxLeftBottom);
            TryClampBottomAbove(_mineRemoteDockEl, rootTopY, panelH - 440f, 10f, minLeftTop, effTeleH, ref maxLeftBottom);

            return Mathf.Clamp(minLeftTop, 12f, Mathf.Max(12f, maxLeftBottom - effTeleH));
        }

        private static void TryClampBottomAbove(
            VisualElement el,
            float rootTopY,
            float fallbackTop,
            float pad,
            float minTop,
            float effTeleH,
            ref float maxBottom)
        {
            if (!IsElementVisible(el)) return;
            float yMin = (!float.IsNaN(el.worldBound.height) && el.worldBound.height > 2f && !float.IsNaN(el.worldBound.yMin))
                ? (el.worldBound.yMin - rootTopY)
                : fallbackTop;
            if (yMin > minTop + effTeleH + 16f)
                maxBottom = Mathf.Min(maxBottom, yMin - pad);
        }

        private static bool IsElementVisible(VisualElement el)
        {
            if (el == null || el.panel == null) return false;
            for (var cur = el; cur != null; cur = cur.hierarchy.parent)
            {
                if (cur.style.display == DisplayStyle.None
                    || cur.resolvedStyle.display == DisplayStyle.None
                    || cur.resolvedStyle.opacity <= 0.01f
                    || cur.resolvedStyle.visibility == Visibility.Hidden)
                    return false;
            }
            return true;
        }

        private static float GetSiblingBottom(VisualElement el, float rootTopY, float fallbackBottom)
        {
            if (!IsElementVisible(el)) return 0f;
            float h = el.worldBound.height;
            if (!float.IsNaN(h) && h > 2f && !float.IsNaN(el.worldBound.yMax))
                return el.worldBound.yMax - rootTopY;
            return fallbackBottom;
        }

        private static bool OverlapsVertical(float aMin, float aMax, float bMin, float bMax)
        {
            return aMax > bMin && aMin < bMax;
        }

        public void Sync(float dt, bool killBannerActive = false)
        {
            if (_root == null || _flightCtrl == null) return;
            bool isPt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

            EnsureSiblingRefs();

            var lockInfo = _flightCtrl.CurrentTargetLock;
            bool showTarget = lockInfo.HasTarget && lockInfo.IsSpaceMonster;
            var telegraph = _flightCtrl.ActiveSpaceMonsterTelegraph;
            var debuffs = _flightCtrl.ActiveSpaceMonsterDebuffs;
            int debuffCount = debuffs != null ? Mathf.Min(debuffs.Count, 10) : 0;

            ResolveVerticalLayout(showTarget, killBannerActive, debuffCount, out float targetTop, out float teleTop, out float debuffTop);

            SyncTargetCard(lockInfo, showTarget, isPt, targetTop);
            SyncTelegraph(telegraph, isPt, teleTop, dt);
            SyncDebuffs(debuffs, isPt, debuffTop);
        }

        private void SyncTargetCard(SpaceTargetLockSnapshot lockInfo, bool show, bool isPt, float targetTop)
        {
            if (_targetWrap == null) return;
            _targetWrap.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            if (Mathf.Abs(targetTop - _lastTargetTop) > 0.5f)
            {
                _lastTargetTop = targetTop;
                _targetWrap.style.top = targetTop;
            }

            string speciesId = lockInfo.SpaceMonsterSpeciesId ?? "";
            var def = SpaceMonsterCatalog.GetSpecies(speciesId);
            string priHex = !string.IsNullOrWhiteSpace(lockInfo.AccentHex) ? lockInfo.AccentHex : def?.PrimaryHex;
            Color pri = ParseHex(priHex, new Color(0.00f, 0.94f, 1.00f));
            Color sec = ParseHex(def?.SecondaryHex, new Color(0.45f, 0.25f, 1.00f));

            bool speciesChanged = !string.Equals(_renderedTargetSpeciesId, speciesId, StringComparison.OrdinalIgnoreCase);
            bool langChanged = _renderedIsPt != isPt;
            if (speciesChanged || langChanged)
            {
                _renderedTargetSpeciesId = speciesId;
                _renderedIsPt = isPt;

                if (speciesChanged)
                {
                    var portraitTex = def != null ? LoadTex(def.PortraitResourcePath) : null;
                    _targetPortraitImg.image = portraitTex;
                    _targetPortraitImg.style.visibility = portraitTex != null ? Visibility.Visible : Visibility.Hidden;
                }

                for (int i = 0; i < 3; i++)
                {
                    var sk = def?.GetSkill(i);
                    if (speciesChanged)
                    {
                        string iconPath = sk != null ? sk.IconResourcePath : SpaceMonsterCatalog.GetSkillIconResourcePath(speciesId, i);
                        var iconTex = LoadTex(iconPath);
                        _skillSlots[i].IconImg.image = iconTex;
                        _skillSlots[i].IconImg.style.visibility = iconTex != null ? Visibility.Visible : Visibility.Hidden;
                    }
                    string rawName = sk != null ? (isPt ? sk.NamePt : sk.NameEn) : $"S{i + 1}";
                    _skillSlots[i].ShortNameLbl.text = CompactSkillLabel(rawName);
                }
            }

            var tier = (SpaceMonsterThreatTier)Mathf.Clamp(lockInfo.SpaceMonsterThreatTier, 0, 2);
            _tierBadgeLbl.text = SpaceMonsterCatalog.FormatThreatLabel(tier, isPt);
            _tierBadgeLbl.EnableInClassList("sm-tier-badge--elite", tier == SpaceMonsterThreatTier.Elite);
            _tierBadgeLbl.EnableInClassList("sm-tier-badge--apex", tier == SpaceMonsterThreatTier.ApexBoss);
            if (tier == SpaceMonsterThreatTier.Normal)
                _tierBadgeLbl.style.backgroundColor = pri;
            else
                _tierBadgeLbl.style.backgroundColor = StyleKeyword.Null;

            bool showBezel = tier != SpaceMonsterThreatTier.Normal && _targetPortraitBezelImg.image != null;
            _targetPortraitBezelImg.style.display = showBezel ? DisplayStyle.Flex : DisplayStyle.None;
            if (showBezel)
                _targetPortraitBezelImg.tintColor = tier == SpaceMonsterThreatTier.ApexBoss ? new Color(1.00f, 0.85f, 0.48f, 0.95f) : Color.Lerp(Color.white, pri, 0.35f);

            _levelPillLbl.text = isPt ? $"NV {Mathf.Max(1, lockInfo.SpaceMonsterLevel)}" : $"LV {Mathf.Max(1, lockInfo.SpaceMonsterLevel)}";
            _distPillLbl.text = $"{Mathf.Max(0f, lockInfo.DistanceMeters):0} m";

            string displayName = !string.IsNullOrEmpty(lockInfo.TargetName)
                ? lockInfo.TargetName
                : (def != null ? (isPt ? def.NamePt : def.NameEn) : speciesId);
            _targetNameLbl.text = displayName.ToUpperInvariant();

            float sPct = lockInfo.MaxShield > 0.1f ? Mathf.Clamp01(lockInfo.Shield / lockInfo.MaxShield) : 0f;
            float hPct = lockInfo.MaxHp > 0.1f ? Mathf.Clamp01(lockInfo.Hp / lockInfo.MaxHp) : 0f;
            _shieldFill.style.width = Length.Percent(sPct * 100f);
            _shieldValLbl.text = $"{FormatCompact(lockInfo.Shield)} / {FormatCompact(lockInfo.MaxShield)}";
            _hpFill.style.width = Length.Percent(hPct * 100f);
            _hpFill.style.backgroundColor = Color.Lerp(new Color(1.00f, 0.24f, 0.38f), pri, 0.28f);
            _hpValLbl.text = $"{FormatCompact(lockInfo.Hp)} / {FormatCompact(lockInfo.MaxHp)}";

            float[] cds = { lockInfo.Skill0Cooldown01, lockInfo.Skill1Cooldown01, lockInfo.Skill2Cooldown01 };
            for (int i = 0; i < 3; i++)
            {
                var slot = _skillSlots[i];
                bool casting = lockInfo.ActiveSkillIndex == i;
                float cd01 = Mathf.Clamp01(cds[i]);
                bool onCd = !casting && cd01 > 0.001f;

                slot.SlotWrap.EnableInClassList("sm-skill-slot--casting", casting);
                slot.IconBox.EnableInClassList("sm-skill-icon-box--casting", casting);
                slot.IconBox.EnableInClassList("sm-skill-icon-box--cd", onCd);

                if (casting)
                {
                    slot.CdCurtain.style.height = Length.Percent(0f);
                    slot.StateLbl.text = "";
                    slot.CastBarBg.style.display = DisplayStyle.Flex;
                    slot.CastBarFill.style.width = Length.Percent(Mathf.Clamp01(lockInfo.ActiveSkillCast01) * 100f);
                    slot.CastBarFill.style.backgroundColor = i == 2 ? new Color(1.00f, 0.30f, 0.44f) : new Color(1.00f, 0.84f, 0.38f);
                    SetBorderColor(slot.IconBox, i == 2 ? new Color(1.00f, 0.30f, 0.44f) : new Color(1.00f, 0.86f, 0.40f));
                }
                else if (onCd)
                {
                    var sk = def?.GetSkill(i);
                    float maxCd = sk != null && sk.CooldownSec > 0.05f ? sk.CooldownSec : 0f;
                    slot.CdCurtain.style.height = Length.Percent(cd01 * 100f);
                    slot.StateLbl.text = maxCd > 0f
                        ? $"{Mathf.Max(0.1f, cd01 * maxCd):0.0}s"
                        : $"{Mathf.RoundToInt(cd01 * 100f)}%";
                    slot.CastBarBg.style.display = DisplayStyle.None;
                    SetBorderColor(slot.IconBox, new Color(0.45f, 0.54f, 0.68f, 0.48f));
                }
                else
                {
                    slot.CdCurtain.style.height = Length.Percent(0f);
                    slot.StateLbl.text = "";
                    slot.CastBarBg.style.display = DisplayStyle.None;
                    SetBorderColor(slot.IconBox, i == 2 ? Color.Lerp(pri, sec, 0.45f) : pri);
                }
            }
        }

        private void SyncTelegraph(SpaceMonsterSkillTelegraphSnapshot tele, bool isPt, float teleTop, float dt)
        {
            bool visible = tele.IsActive || tele.PostCastFade01 > 0.01f;
            if (!visible)
            {
                if (_wasTelegraphVisible || _telegraphBannerWrap.style.display != DisplayStyle.None)
                {
                    _wasTelegraphVisible = false;
                    _telegraphBannerWrap.style.display = DisplayStyle.None;
                    _telegraphBanner.style.display = DisplayStyle.None;
                    _sigilImg.style.display = DisplayStyle.None;
                    _threatCanvas.Alpha = 0f;
                    _threatCanvas.style.display = DisplayStyle.None;
                    _threatCanvas.MarkDirtyRepaint();
                }
                return;
            }

            bool justShown = !_wasTelegraphVisible;
            _wasTelegraphVisible = true;

            float fade = tele.IsActive ? 1f : Mathf.Clamp01(tele.PostCastFade01);
            Color pri = ParseHex(tele.PrimaryHex, new Color(0.00f, 0.94f, 1.00f));
            Color sec = ParseHex(tele.SecondaryHex, new Color(0.85f, 0.30f, 1.00f));
            Color ultCrimson = new Color(1.00f, 0.24f, 0.35f);
            Color accentCol = tele.IsUltimate ? ultCrimson : pri;

            _telegraphBannerWrap.style.display = DisplayStyle.Flex;
            _telegraphBanner.style.display = DisplayStyle.Flex;
            _telegraphBanner.EnableInClassList("sm-telegraph-banner--ult", tele.IsUltimate);
            if (Mathf.Abs(teleTop - _lastTelegraphTop) > 0.5f)
            {
                _lastTelegraphTop = teleTop;
                _telegraphBannerWrap.style.top = teleTop;
            }
            _telegraphBanner.style.opacity = fade;
            SetBorderColor(_telegraphBanner, tele.IsUltimate
                ? new Color(1.00f, 0.24f, 0.35f, 0.85f)
                : new Color(pri.r, pri.g, pri.b, 0.58f));

            if (_telegraphAccentRail != null)
                _telegraphAccentRail.style.backgroundColor = accentCol;

            var iconTex = LoadTex(tele.IconResourcePath);
            _telegraphIconImg.image = iconTex;
            _telegraphIconImg.style.visibility = iconTex != null ? Visibility.Visible : Visibility.Hidden;
            SetBorderColor(_telegraphIconWrap, accentCol);

            _telegraphAlertTagLbl.EnableInClassList("sm-telegraph-alert-tag--ult", tele.IsUltimate);
            _telegraphAlertTagLbl.text = tele.IsUltimate
                ? "ULT"
                : (isPt ? "AMEAÇA" : "INCOMING");

            string srcName = string.IsNullOrEmpty(tele.MonsterName) ? tele.SpeciesId : tele.MonsterName;
            _telegraphSourceLbl.text = $"{srcName} · {Mathf.Max(0f, tele.DistanceMeters):0} m";

            float castPct = tele.IsActive ? Mathf.Clamp01(tele.CastProgress01) : 1f;
            var sk = SpaceMonsterCatalog.GetSkill(tele.SkillId);
            if (tele.IsActive && sk != null)
            {
                float totalSec = Mathf.Max(0.6f, sk.CastTimeSec);
                float remSec = Mathf.Max(0f, totalSec * (1f - castPct));
                _telegraphTimerLbl.text = $"{remSec:0.0}s";
            }
            else
            {
                _telegraphTimerLbl.text = "";
            }

            _telegraphTitleLbl.text = (tele.SkillName ?? "").ToUpperInvariant();

            _telegraphBarFill.style.width = Length.Percent(castPct * 100f);
            _telegraphBarFill.style.backgroundColor = tele.IsUltimate
                ? Color.Lerp(pri, ultCrimson, castPct)
                : Color.Lerp(pri, sec, castPct * 0.65f);

            if (tele.StatusEffect != SpaceMonsterStatusEffect.None)
            {
                _telegraphEffectLbl.style.display = DisplayStyle.Flex;
                _telegraphEffectLbl.text = SpaceMonsterCatalog.FormatStatusLabel(tele.StatusEffect, isPt);
            }
            else
            {
                _telegraphEffectLbl.style.display = DisplayStyle.None;
            }

            // Rotating PNG sigil in background stage
            string sigilPath = ResolveSigilPath(tele.UxArchetype, tele.SpeciesId);
            Texture2D sigilTex = LoadTex(sigilPath);
            if (sigilTex != null)
            {
                _sigilImg.style.display = DisplayStyle.Flex;
                _sigilImg.image = sigilTex;
                float spinSpeed = tele.IsUltimate ? 38f : 22f;
                _sigilAngleDeg = Mathf.Repeat(_sigilAngleDeg + dt * spinSpeed, 360f);
                _sigilImg.style.rotate = new Rotate(new Angle(_sigilAngleDeg, AngleUnit.Degree));
                float scale = Mathf.Lerp(0.86f, tele.IsUltimate ? 1.18f : 1.04f, castPct);
                _sigilImg.style.scale = new Scale(new Vector3(scale, scale, 1f));
                _sigilImg.style.opacity = fade * (tele.IsUltimate ? 0.40f : 0.26f);
                _sigilImg.tintColor = Color.Lerp(Color.white, pri, 0.40f);
            }
            else
            {
                _sigilImg.style.display = DisplayStyle.None;
            }

            // Fullscreen Painter2D archetype signature
            _threatCanvas.style.display = DisplayStyle.Flex;
            _threatCanvas.Archetype = tele.UxArchetype;
            _threatCanvas.Primary = pri;
            _threatCanvas.Secondary = sec;
            _threatCanvas.CastProgress01 = castPct;
            _threatCanvas.Alpha = fade;
            _threatCanvas.TimeSec = Mathf.Repeat(Time.unscaledTime, 3600f);
            _threatCanvas.IsUltimate = tele.IsUltimate;
            if (dt > 0f || justShown)
                _threatCanvas.MarkDirtyRepaint();
        }

        private void SyncDebuffs(IReadOnlyList<SpacePlayerMonsterDebuffSnapshot> debuffs, bool isPt, float debuffTop)
        {
            if (_debuffRow == null) return;
            int count = debuffs != null ? debuffs.Count : 0;
            if (count <= 0)
            {
                _debuffRow.style.display = DisplayStyle.None;
                return;
            }

            _debuffRow.style.display = DisplayStyle.Flex;
            if (Mathf.Abs(debuffTop - _lastDebuffTop) > 0.5f)
            {
                _lastDebuffTop = debuffTop;
                _debuffRow.style.top = debuffTop;
            }

            int renderCount = Mathf.Min(count, 10);
            for (int i = 0; i < renderCount; i++)
            {
                var d = debuffs[i];
                var pill = GetOrCreateDebuffPill(i);
                Color acc = ParseHex(d.AccentHex, new Color(1.00f, 0.34f, 0.48f));
                pill.Root.style.display = DisplayStyle.Flex;
                SetBorderColor(pill.Root, acc);
                var iconTex = LoadTex(d.SourceSkillIconPath);
                pill.Icon.image = iconTex;
                pill.Icon.style.visibility = iconTex != null ? Visibility.Visible : Visibility.Hidden;
                string label = isPt
                    ? (!string.IsNullOrEmpty(d.LabelPt) ? d.LabelPt : SpaceMonsterCatalog.FormatStatusLabel(d.Effect, true))
                    : (!string.IsNullOrEmpty(d.LabelEn) ? d.LabelEn : SpaceMonsterCatalog.FormatStatusLabel(d.Effect, false));
                pill.NameLbl.text = label;
                pill.TimeLbl.text = $"{Mathf.Max(0f, d.RemainingSeconds):0.0}s";
                float frac = d.DurationSeconds > 0.01f ? Mathf.Clamp01(d.RemainingSeconds / d.DurationSeconds) : 0f;
                pill.TimerFill.style.width = Length.Percent(frac * 100f);
                pill.TimerFill.style.backgroundColor = acc;
            }

            for (int i = renderCount; i < _debuffPool.Count; i++)
                _debuffPool[i].Root.style.display = DisplayStyle.None;
        }

        private static string ResolveSigilPath(SpaceMonsterSkillUxArchetype archetype, string speciesId)
        {
            var def = SpaceMonsterCatalog.GetSpecies(speciesId);
            if (def != null && !string.IsNullOrEmpty(def.SigilResourcePath))
                return def.SigilResourcePath;

            switch (archetype)
            {
                case SpaceMonsterSkillUxArchetype.CelestialFeather:
                case SpaceMonsterSkillUxArchetype.VeilAurora:
                    return SpaceMonsterCatalog.SigilCelestial;
                case SpaceMonsterSkillUxArchetype.ObsidianMagma:
                case SpaceMonsterSkillUxArchetype.ThalassoTide:
                    return SpaceMonsterCatalog.SigilObsidian;
                case SpaceMonsterSkillUxArchetype.SakuraMandala:
                    return SpaceMonsterCatalog.SigilSakura;
                case SpaceMonsterSkillUxArchetype.VoidHierophantSixSeals:
                case SpaceMonsterSkillUxArchetype.CosmicNebulaCataclysm:
                    return SpaceMonsterCatalog.SigilVoid;
                default:
                    return SpaceMonsterCatalog.SigilAbyssal;
            }
        }

        private static readonly HashSet<string> SkillStopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "de", "do", "da", "dos", "das", "e", "of", "the", "and"
        };

        private static readonly HashSet<string> GenericSkillPrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "sopro", "chuva", "pulso", "onda", "raio", "jato", "nuvem", "vendaval", "mordida",
            "aperto", "canto", "mare", "fenda", "descarga", "chicote", "tempestade", "cataclismo",
            "decreto", "turbilhao", "rugido", "apoteose", "supernova", "singularidade", "chamas",
            "asas", "veu", "rajada", "seis",
            "star", "void", "cosmic", "solar", "abyssal", "phantom", "spectral", "infinite",
            "primordial", "galactic", "absolute", "hyperborean", "bioluminescent", "gravitational",
            "harmonic", "dorsal", "cryo", "magma", "basalt", "obsidian", "astral", "nebular",
            "six", "sea", "singularity", "veil"
        };

        private static string CompactSkillLabel(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim();
            if (s.Length <= 11) return s;

            string[] tokens = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return s;

            string firstContent = null;
            string bestDistinct = null;
            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i];
                if (SkillStopWords.Contains(tok)) continue;
                if (firstContent == null) firstContent = tok;
                if (!GenericSkillPrefixes.Contains(tok))
                {
                    bestDistinct = tok;
                    break;
                }
            }

            string picked = bestDistinct ?? firstContent ?? tokens[0];
            if (picked.Length > 12)
                return picked.Substring(0, 11) + ".";
            return picked;
        }

        private static string FormatCompact(float val)
        {
            float v = Mathf.Max(0f, val);
            if (v >= 10000f) return $"{v / 1000f:0.0}k";
            return $"{v:0}";
        }

        private static void SetBorderColor(VisualElement el, Color c)
        {
            if (el == null) return;
            el.style.borderTopColor = c;
            el.style.borderBottomColor = c;
            el.style.borderLeftColor = c;
            el.style.borderRightColor = c;
        }

        private static Texture2D LoadTex(string resPath)
        {
            if (string.IsNullOrEmpty(resPath)) return null;
            if (TexCache.TryGetValue(resPath, out var cached) && cached != null) return cached;
            var tex = Resources.Load<Texture2D>(resPath);
            if (tex != null)
                TexCache[resPath] = tex;
            else
                TexCache.Remove(resPath);
            return tex;
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }

        public void SetVisible(bool visible)
        {
            if (_root != null)
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Dispose()
        {
            if (_root != null)
            {
                _root.RemoveFromHierarchy();
                _root = null;
            }
            _flightCtrl = null;
            _lastParentChildCount = -1;
            _crosshairEl = null;
            _combatDockEl = null;
            _cosmicStripEl = null;
            _autopilotPillEl = null;
            _bossBarEl = null;
            _warningPillWrapEl = null;
            _warningPillEl = null;
            _storyHudCardEl = null;
            _shipUxBannerEl = null;
            _armadaDockEl = null;
            _armadaTooltipEl = null;
            _xpDockEl = null;
            _invulnBadgeEl = null;
            _leftTacticalDockEl = null;
            _mineRemoteDockEl = null;
            _storyRadioCardEl = null;
            _bountiesDrawerEl = null;
            _quickSwapDrawerEl = null;

            _targetWrap = null;
            _targetCard = null;
            _targetPortraitImg = null;
            _targetPortraitBezelImg = null;
            _tierBadgeLbl = null;
            _levelPillLbl = null;
            _distPillLbl = null;
            _targetNameLbl = null;
            _shieldFill = null;
            _shieldValLbl = null;
            _hpFill = null;
            _hpValLbl = null;
            Array.Clear(_skillSlots, 0, _skillSlots.Length);

            _threatCanvas = null;
            _sigilImg = null;
            _telegraphBannerWrap = null;
            _telegraphBanner = null;
            _telegraphAccentRail = null;
            _telegraphIconWrap = null;
            _telegraphIconImg = null;
            _telegraphAlertTagLbl = null;
            _telegraphSourceLbl = null;
            _telegraphTimerLbl = null;
            _telegraphTitleLbl = null;
            _telegraphBarFill = null;
            _telegraphEffectLbl = null;

            _debuffRow = null;
            _debuffPool.Clear();
            _renderedTargetSpeciesId = "";
            _renderedIsPt = false;
            _sigilAngleDeg = 0f;
            _wasTelegraphVisible = false;
            _lastTargetTop = -1f;
            _lastTelegraphTop = -1f;
            _lastDebuffTop = -1f;
            _lastCardScale = -1f;
            _lastTeleCardScale = -1f;
        }
    }
}
