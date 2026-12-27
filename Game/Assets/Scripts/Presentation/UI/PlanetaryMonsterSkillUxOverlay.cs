using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Camada AAA de UI-UX em tempo real para os 35 Monstros Planetários articulados (Mapas 3 e 4: Ferrum-IX e Nó-Zero):
    /// 1) Cartão Tático do Alvo Travado (topo-centro, top 52px, livre do ZoneBanner 5..43px) com moldura PNG real,
    ///    retrato circular, aro ornamental para Elite/Apex, barras de Ward/Defesa e HP, e 3 slots vivos de skills PNG.
    /// 2) Banner de Telemetria/Conjuração da Skill Inimiga + Sigilo PNG rotativo +
    ///    Canvas Painter2D em tela cheia personalizado para TODOS os 64 arquétipos de PlanetaryMonsterSkillUxArchetype.
    /// 3) Faixa de até 6 Debuffs Ativos no Jogador (bottom 248px, livre da barra inferior 0..235px).
    /// Zero emojis ou glifos-ícone Unicode quebrados; apenas caracteres seguros e artes PNG reais.
    /// </summary>
    public sealed class PlanetaryMonsterSkillUxOverlay
    {
        public struct PlanetaryTargetCardData
        {
            public bool Visible;
            public PlanetaryMonsterSpeciesDef Species;
            public int Level;
            public float DistanceMeters;
            public float Hp;
            public float MaxHp;
            public float Ward;
            public float MaxWard;
            public bool IsDefendingStance;
            public int ActiveCastSlotIndex; // -1 none, 0..2 casting
            public float ActiveCastProgress01;
            public float Skill0Cooldown01;
            public float Skill1Cooldown01;
            public float Skill2Cooldown01;
            public bool Skill0Ready;
            public bool Skill1Ready;
            public bool Skill2Ready;
        }

        public struct PlanetaryTelegraphData
        {
            public bool Active;
            public PlanetaryMonsterSpeciesDef Species;
            public PlanetaryMonsterSkillDef Skill;
            public float CastProgress01;
            public float DistanceMeters;
        }

        public struct PlanetaryDebuffPillData
        {
            public string SkillIconResourcePath;
            public StatusEffectType Effect;
            public float RemainingSec;
            public float TotalDurationSec;
            public string PrimaryHex;
        }

        private sealed class PlanetaryThreatArchetypeCanvas : VisualElement
        {
            public PlanetaryMonsterSkillUxArchetype Archetype;
            public Color Primary = new Color(1.00f, 0.55f, 0.32f);
            public Color Secondary = new Color(1.00f, 0.85f, 0.42f);
            public float CastProgress01;
            public float Alpha;
            public float TimeSec;
            public bool IsUltimate;

            public PlanetaryThreatArchetypeCanvas()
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
                float pulse = 0.86f + 0.14f * Mathf.Sin(TimeSec * (IsUltimate ? 12.5f : 7.0f));
                float maxStroke = IsUltimate ? 1.0f : 0.84f;

                Color c1 = new Color(Primary.r, Primary.g, Primary.b, a * 0.58f * maxStroke * pulse);
                Color c2 = new Color(Secondary.r, Secondary.g, Secondary.b, a * 0.46f * maxStroke);
                Color cSoft = new Color(Primary.r, Primary.g, Primary.b, a * 0.20f);
                Color cWhite = new Color(0.98f, 0.96f, 0.92f, a * 0.52f * pulse);

                switch (Archetype)
                {
                    case PlanetaryMonsterSkillUxArchetype.MagmaCaldera:
                    {
                        // Jagged radial caldera fissures + glowing cinder diamonds + pulsating magma ring
                        float calderaR = minDim * (0.29f + 0.04f * t);
                        p.lineWidth = 3.0f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), calderaR, 0f, 360f);
                        p.Stroke();

                        for (int f = 0; f < 10; f++)
                        {
                            float ang = f * (Mathf.PI * 0.2f) + 0.15f;
                            Vector2 p0 = Polar(cx, cy, ang, minDim * 0.49f);
                            Vector2 p1 = Polar(cx, cy, ang + 0.07f, minDim * 0.42f);
                            Vector2 p2 = Polar(cx, cy, ang - 0.08f, minDim * 0.35f);
                            Vector2 p3 = Polar(cx, cy, ang + 0.03f, calderaR);
                            p.lineWidth = f % 2 == 0 ? 3.2f : 2.0f;
                            p.strokeColor = f % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(p0); p.LineTo(p1); p.LineTo(p2); p.LineTo(p3);
                            p.Stroke();
                        }

                        for (int e = 0; e < 12; e++)
                        {
                            float ang = e * (Mathf.PI / 6f) + TimeSec * 0.22f;
                            float lift = Mathf.Repeat(TimeSec * (0.35f + (e % 3) * 0.12f) + e * 0.23f, 1f);
                            float rad = minDim * Mathf.Lerp(0.32f, 0.49f, lift);
                            Vector2 pt = Polar(cx, cy, ang, rad);
                            DrawDiamond(p, pt, 4.2f + (e % 2) * 2.0f, e % 3 == 0 ? cWhite : c2, true, 1.4f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CoralScythe:
                    {
                        // Twin sweeping curved scythe crescents slashing inward + coral thorn arcs
                        float sweep = Mathf.Lerp(0f, 18f, t);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int blade = 0; blade < 2; blade++)
                            {
                                float rad = minDim * (0.34f - blade * 0.045f - t * 0.04f);
                                float aStart = side > 0 ? -62f + sweep + blade * 8f : 118f - sweep - blade * 8f;
                                float aEnd = side > 0 ? 62f - sweep - blade * 8f : 242f + sweep + blade * 8f;
                                p.lineWidth = blade == 0 ? 3.8f : 2.2f;
                                p.strokeColor = blade == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, aStart, aEnd);
                                p.Stroke();
                            }

                            for (int b = -3; b <= 3; b++)
                            {
                                float ang = (side > 0 ? 0f : Mathf.PI) + b * 0.22f;
                                Vector2 pIn = Polar(cx, cy, ang, minDim * 0.35f);
                                Vector2 pOut = Polar(cx, cy, ang + side * 0.06f, minDim * (0.42f + (b == 0 ? 0.05f : 0f)));
                                p.lineWidth = 2.0f;
                                p.strokeColor = b % 2 == 0 ? c2 : cWhite;
                                p.BeginPath();
                                p.MoveTo(pIn);
                                p.LineTo(pOut);
                                p.Stroke();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.OssuarySpear:
                    {
                        // Sharp fossil spear lances converging from outer edge + hollow bone rune arc
                        for (int k = 0; k < 8; k++)
                        {
                            float ang = k * (Mathf.PI * 0.25f) + Mathf.PI * 0.125f;
                            float tipR = minDim * Mathf.Lerp(0.36f, 0.26f, t);
                            float tailR = minDim * 0.50f;
                            Vector2 tip = Polar(cx, cy, ang, tipR);
                            Vector2 tail = Polar(cx, cy, ang, tailR);
                            Vector2 perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
                            Vector2 wingA = Polar(cx, cy, ang, tipR + 22f) + perp * 7.5f;
                            Vector2 wingB = Polar(cx, cy, ang, tipR + 22f) - perp * 7.5f;

                            p.lineWidth = k % 2 == 0 ? 2.6f : 1.8f;
                            p.strokeColor = k % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(tail);
                            p.LineTo(tip);
                            p.Stroke();

                            p.fillColor = k % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(tip);
                            p.LineTo(wingA);
                            p.LineTo(wingB);
                            p.ClosePath();
                            p.Fill();
                        }
                        p.lineWidth = 1.8f;
                        p.strokeColor = cSoft;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.30f, -TimeSec * 20f, -TimeSec * 20f + 290f);
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.MothDustVeil:
                    {
                        // Sweeping bilateral moth-wing scalloped arcs + drifting luminous pollen scales
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int lobe = 0; lobe < 3; lobe++)
                            {
                                float flap = 0.03f * Mathf.Sin(TimeSec * 4.5f + lobe * 0.9f);
                                float rad = minDim * (0.31f + lobe * 0.055f + flap);
                                float startDeg = side > 0 ? -52f + lobe * 12f : 128f - lobe * 12f;
                                p.lineWidth = 2.8f - lobe * 0.5f;
                                p.strokeColor = lobe % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, startDeg, startDeg + 104f);
                                p.Stroke();
                            }
                        }
                        for (int s = 0; s < 16; s++)
                        {
                            float ang = s * (Mathf.PI * 2f / 16f) + TimeSec * (s % 2 == 0 ? 0.25f : -0.18f);
                            float rad = minDim * (0.28f + 0.17f * ((s * 29 % 11) / 11f));
                            Vector2 pt = Polar(cx, cy, ang, rad);
                            DrawDiamond(p, pt, 3.8f + (s % 3) * 1.4f, s % 2 == 0 ? c1 : c2, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.AmberSpore:
                    {
                        // Corner spore-pod clusters with glowing amber rings and hyphae filaments
                        Vector2[] corners =
                        {
                            new Vector2(w * 0.09f, h * 0.16f),
                            new Vector2(w * 0.91f, h * 0.16f),
                            new Vector2(w * 0.09f, h * 0.84f),
                            new Vector2(w * 0.91f, h * 0.84f)
                        };
                        for (int i = 0; i < corners.Length; i++)
                        {
                            Vector2 anchor = corners[i];
                            Vector2 dir = (new Vector2(cx, cy) - anchor).normalized;
                            float podR = minDim * (0.045f + 0.015f * Mathf.Sin(TimeSec * 4.0f + i));
                            p.lineWidth = 2.4f;
                            p.strokeColor = i % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.Arc(anchor, podR, 0f, 360f);
                            p.Stroke();
                            p.BeginPath();
                            p.Arc(anchor, podR * (1.75f + 0.3f * t), TimeSec * 25f + i * 40f, TimeSec * 25f + i * 40f + 220f);
                            p.Stroke();

                            for (int f = -1; f <= 1; f++)
                            {
                                float rot = f * 0.42f;
                                Vector2 fDir = RotateVec(dir, rot);
                                Vector2 perp = new Vector2(-fDir.y, fDir.x);
                                Vector2 ctrl = anchor + fDir * (minDim * 0.14f) + perp * (Mathf.Sin(TimeSec * 3f + i + f) * 18f);
                                Vector2 end = anchor + fDir * (minDim * 0.24f);
                                p.lineWidth = 1.6f;
                                p.strokeColor = f == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(anchor + fDir * podR);
                                p.QuadraticCurveTo(ctrl, end);
                                p.Stroke();
                                p.fillColor = cWhite;
                                p.BeginPath();
                                p.Arc(end, 3.0f * pulse, 0f, 360f);
                                p.Fill();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.ChimeraCoil:
                    {
                        // Segmented chitinous spiral coils tightening inward with articulated joint ticks
                        for (int arm = 0; arm < 3; arm++)
                        {
                            float baseA = arm * (Mathf.PI * 2f / 3f) + TimeSec * 0.72f;
                            p.lineWidth = 3.2f;
                            p.strokeColor = arm % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            for (int step = 0; step <= 18; step++)
                            {
                                float u = step / 18f;
                                float ang = baseA + u * 2.15f;
                                float rad = minDim * Mathf.Lerp(0.49f, 0.25f + (1f - t) * 0.05f, u);
                                Vector2 pt = Polar(cx, cy, ang, rad);
                                if (step == 0) p.MoveTo(pt); else p.LineTo(pt);
                            }
                            p.Stroke();

                            for (int seg = 2; seg <= 16; seg += 3)
                            {
                                float u = seg / 18f;
                                float ang = baseA + u * 2.15f;
                                float rad = minDim * Mathf.Lerp(0.49f, 0.25f + (1f - t) * 0.05f, u);
                                Vector2 pt = Polar(cx, cy, ang, rad);
                                Vector2 nrm = Polar(0f, 0f, ang, 1f);
                                p.lineWidth = 2.0f;
                                p.strokeColor = cWhite;
                                p.BeginPath();
                                p.MoveTo(pt - nrm * 8f);
                                p.LineTo(pt + nrm * 8f);
                                p.Stroke();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.OrchidHydra:
                    {
                        // Triad of wide-petaled orchid blooms (top, lower-left, lower-right) + converging petal beams
                        float orbit = minDim * 0.34f;
                        for (int b = 0; b < 3; b++)
                        {
                            float ang = -Mathf.PI * 0.5f + b * (Mathf.PI * 2f / 3f) + Mathf.Sin(TimeSec * 1.1f) * 0.06f;
                            Vector2 bloom = Polar(cx, cy, ang, orbit);
                            float pRad = minDim * (0.055f + 0.012f * t);
                            for (int pet = 0; pet < 5; pet++)
                            {
                                float pa = ang + pet * (Mathf.PI * 2f / 5f) + TimeSec * 0.6f;
                                Vector2 tip = bloom + Polar(0f, 0f, pa, pRad * 1.35f);
                                Vector2 side = new Vector2(-Mathf.Sin(pa), Mathf.Cos(pa)) * (pRad * 0.42f);
                                p.lineWidth = 2.0f;
                                p.strokeColor = pet % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(bloom);
                                p.QuadraticCurveTo(bloom + Polar(0f, 0f, pa, pRad * 0.7f) + side, tip);
                                p.QuadraticCurveTo(bloom + Polar(0f, 0f, pa, pRad * 0.7f) - side, bloom);
                                p.Stroke();
                            }

                            Vector2 beamEnd = Polar(cx, cy, ang, minDim * 0.23f);
                            p.lineWidth = 2.8f * pulse;
                            p.strokeColor = c2;
                            p.BeginPath();
                            p.MoveTo(bloom);
                            p.LineTo(beamEnd);
                            p.Stroke();
                        }
                        p.lineWidth = 1.6f;
                        p.strokeColor = cSoft;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.27f, 0f, 360f);
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.LotusCyclops:
                    {
                        // Grand 8-petal angular lotus mandala + sweeping horizontal cyclops laser flanks
                        float rOut = minDim * (0.37f + 0.04f * t);
                        for (int k = 0; k < 8; k++)
                        {
                            float ang = k * (Mathf.PI * 0.25f) + TimeSec * 0.24f;
                            Vector2 pBaseL = Polar(cx, cy, ang - 0.14f, minDim * 0.26f);
                            Vector2 pBaseR = Polar(cx, cy, ang + 0.14f, minDim * 0.26f);
                            Vector2 pTip = Polar(cx, cy, ang, rOut);
                            p.lineWidth = k % 2 == 0 ? 2.6f : 1.9f;
                            p.strokeColor = k % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(pBaseL);
                            p.LineTo(pTip);
                            p.LineTo(pBaseR);
                            p.Stroke();
                        }

                        float scanY = cy + Mathf.Sin(TimeSec * 2.8f) * minDim * 0.24f;
                        p.lineWidth = 2.4f * pulse;
                        p.strokeColor = cWhite;
                        p.BeginPath();
                        p.MoveTo(new Vector2(w * 0.04f, scanY));
                        p.LineTo(new Vector2(cx - minDim * 0.24f, scanY));
                        p.MoveTo(new Vector2(cx + minDim * 0.24f, scanY));
                        p.LineTo(new Vector2(w * 0.96f, scanY));
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.AmethystShell:
                    {
                        // Sharp faceted diamond-shard wedges from 4 corners + rotating hexagonal prism ring
                        Vector2[] corners =
                        {
                            new Vector2(0f, 0f), new Vector2(w, 0f),
                            new Vector2(0f, h), new Vector2(w, h)
                        };
                        for (int i = 0; i < 4; i++)
                        {
                            Vector2 dir = (new Vector2(cx, cy) - corners[i]).normalized;
                            Vector2 perp = new Vector2(-dir.y, dir.x);
                            float reach = minDim * (0.31f + 0.06f * t);
                            for (int shard = -1; shard <= 1; shard++)
                            {
                                Vector2 tip = corners[i] + dir * (reach * (shard == 0 ? 1.0f : 0.78f)) + perp * (shard * minDim * 0.09f);
                                Vector2 bL = corners[i] + perp * (shard * minDim * 0.08f - 18f);
                                Vector2 bR = corners[i] + perp * (shard * minDim * 0.08f + 18f);
                                p.lineWidth = shard == 0 ? 2.6f : 1.7f;
                                p.strokeColor = shard == 0 ? cWhite : (shard < 0 ? c1 : c2);
                                p.BeginPath();
                                p.MoveTo(bL); p.LineTo(tip); p.LineTo(bR);
                                p.Stroke();
                            }
                        }
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * (0.31f + 0.02f * pulse), 6, TimeSec * 18f, c1, 2.4f);
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * (0.35f - 0.01f * pulse), 6, -TimeSec * 14f, c2, 1.5f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.HiveHexSwarm:
                    {
                        // Honeycomb hexagonal tile clusters along left & right edges lighting with cast progress
                        float hexR = minDim * 0.044f;
                        int totalLit = Mathf.RoundToInt(t * 10f);
                        int idx = 0;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int row = -2; row <= 2; row++)
                            {
                                float ox = side < 0 ? w * 0.09f : w * 0.91f;
                                float offsetCol = (Mathf.Abs(row) % 2) * (hexR * 1.45f) * -side;
                                Vector2 hc = new Vector2(ox + offsetCol, cy + row * hexR * 1.65f);
                                bool lit = (idx % 5) <= (totalLit / 2);
                                Color col = lit ? (idx % 2 == 0 ? c1 : c2) : cSoft;
                                DrawPolygonOutline(p, hc, hexR * 0.88f, 6, 30f, col, lit ? 2.6f : 1.3f);
                                if (lit)
                                    DrawDiamond(p, hc, 4.0f * pulse, cWhite, true, 1.0f);
                                idx++;
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CathedralMist:
                    {
                        // Gothic pointed stained-glass lancet arches left/right + mist sine ribbons top/bottom
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float baseX = side < 0 ? w * 0.06f : w * 0.94f;
                            float peakX = baseX - side * minDim * 0.14f;
                            for (int arch = 0; arch < 2; arch++)
                            {
                                float spread = minDim * (0.28f - arch * 0.06f);
                                Vector2 top = new Vector2(baseX, cy - spread);
                                Vector2 bot = new Vector2(baseX, cy + spread);
                                Vector2 peak = new Vector2(peakX + side * arch * 20f, cy);
                                p.lineWidth = arch == 0 ? 2.6f : 1.7f;
                                p.strokeColor = arch == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(top);
                                p.QuadraticCurveTo(new Vector2(peak.x, cy - spread * 0.45f), peak);
                                p.QuadraticCurveTo(new Vector2(peak.x, cy + spread * 0.45f), bot);
                                p.Stroke();
                            }
                        }
                        for (int band = 0; band < 2; band++)
                        {
                            Color bc = band == 0 ? c1 : c2;
                            DrawSineRibbon(p, w, h * (0.09f + band * 0.035f), minDim * 0.022f, 2.2f + band * 0.4f, TimeSec * 1.4f + band, bc, 2.2f);
                            DrawSineRibbon(p, w, h * (0.91f - band * 0.035f), minDim * 0.022f, 2.1f + band * 0.3f, -TimeSec * 1.3f + band, bc, 2.2f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.QuartzGaze:
                    {
                        // Refractive iris arcs + diagonal prism flare rays + corner crystal brackets
                        for (int r = 0; r < 3; r++)
                        {
                            float rad = minDim * (0.28f + r * 0.045f);
                            float rot = TimeSec * (r % 2 == 0 ? 28f : -36f) + r * 50f;
                            p.lineWidth = r == 1 ? 2.6f : 1.8f;
                            p.strokeColor = r == 1 ? c2 : c1;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, rot, rot + 140f);
                            p.Stroke();
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, rot + 180f, rot + 320f);
                            p.Stroke();
                        }
                        for (int ray = 0; ray < 8; ray++)
                        {
                            float ang = ray * (Mathf.PI * 0.25f) + 0.39f + TimeSec * 0.16f;
                            Vector2 p0 = Polar(cx, cy, ang, minDim * 0.31f);
                            Vector2 p1 = Polar(cx, cy, ang, minDim * (ray % 2 == 0 ? 0.49f : 0.42f));
                            p.lineWidth = ray % 2 == 0 ? 2.4f : 1.4f;
                            p.strokeColor = ray % 2 == 0 ? cWhite : c2;
                            p.BeginPath();
                            p.MoveTo(p0); p.LineTo(p1);
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.SaltObsidian:
                    {
                        // Jagged obsidian & salt crystal spires framing top/bottom borders + fracture lines
                        for (int i = 0; i < 8; i++)
                        {
                            float x = w * (0.08f + i * 0.12f);
                            float spireH = minDim * (0.08f + (i % 3) * 0.03f + 0.03f * t);
                            float halfW = 14f + (i % 2) * 8f;
                            Color col = i % 2 == 0 ? c1 : c2;
                            p.lineWidth = 2.0f;
                            p.strokeColor = col;
                            // Top stalactite spire
                            p.BeginPath();
                            p.MoveTo(new Vector2(x - halfW, 0f));
                            p.LineTo(new Vector2(x, spireH));
                            p.LineTo(new Vector2(x + halfW, 0f));
                            p.Stroke();
                            // Bottom stalagmite spire
                            p.BeginPath();
                            p.MoveTo(new Vector2(x - halfW, h));
                            p.LineTo(new Vector2(x, h - spireH));
                            p.LineTo(new Vector2(x + halfW, h));
                            p.Stroke();
                        }
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * 0.33f, 4, 45f + TimeSec * 10f, cSoft, 1.8f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.PearlMedusa:
                    {
                        // Flowing undulating pearl-strand tentacles + luminous nacre orb beads + bell arcs
                        p.lineWidth = 2.8f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.34f, 200f, 340f);
                        p.Stroke();
                        p.lineWidth = 1.8f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.38f, 212f, 328f);
                        p.Stroke();

                        for (int s = 0; s < 6; s++)
                        {
                            float baseX = w * (s < 3 ? (0.08f + s * 0.06f) : (0.74f + (s - 3) * 0.06f));
                            float wave = Mathf.Sin(TimeSec * 2.8f + s * 1.1f) * 28f;
                            p.lineWidth = 1.9f;
                            p.strokeColor = s % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(new Vector2(baseX, h * 0.14f));
                            p.QuadraticCurveTo(new Vector2(baseX + wave, h * 0.48f), new Vector2(baseX - wave * 0.7f, h * 0.86f));
                            p.Stroke();

                            float orbY = h * Mathf.Repeat(0.18f + s * 0.15f + TimeSec * 0.16f, 0.70f);
                            float orbX = baseX + Mathf.Sin(TimeSec * 2.8f + s + orbY * 0.008f) * 18f;
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(new Vector2(orbX, orbY), 4.5f * pulse, 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.TriMaskHex:
                    {
                        // Three orbiting runic hex-mask medallions connected by mystical triangle chords
                        float orbitR = minDim * (0.34f + 0.02f * pulse);
                        Vector2 m0 = Polar(cx, cy, -Mathf.PI * 0.5f + TimeSec * 0.45f, orbitR);
                        Vector2 m1 = Polar(cx, cy, -Mathf.PI * 0.5f + Mathf.PI * 2f / 3f + TimeSec * 0.45f, orbitR);
                        Vector2 m2 = Polar(cx, cy, -Mathf.PI * 0.5f + Mathf.PI * 4f / 3f + TimeSec * 0.45f, orbitR);

                        p.lineWidth = 1.8f;
                        p.strokeColor = cSoft;
                        p.BeginPath();
                        p.MoveTo(m0); p.LineTo(m1); p.LineTo(m2); p.ClosePath();
                        p.Stroke();

                        for (int i = 0; i < 3; i++)
                        {
                            Vector2 pos = i == 0 ? m0 : (i == 1 ? m1 : m2);
                            bool lit = (t * 3f) >= i;
                            Color sc = lit ? (i % 2 == 0 ? c1 : c2) : cSoft;
                            DrawPolygonOutline(p, pos, lit ? 28f * pulse : 22f, 6, -TimeSec * 36f + i * 40f, sc, lit ? 2.8f : 1.6f);
                            DrawPolygonOutline(p, pos, 13f, 3, TimeSec * 52f + i * 60f, lit ? cWhite : cSoft, 1.6f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.SixEyeSeraph:
                    default:
                    {
                        // Symmetrical six-winged feathered arcs left/right + 6 glowing eye-diamond beacons
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int wing = 0; wing < 3; wing++)
                            {
                                float rad = minDim * (0.31f + wing * 0.055f);
                                float baseDeg = side > 0 ? (-56f + wing * 18f) : (236f - wing * 18f);
                                float span = side > 0 ? 52f : -52f;
                                p.lineWidth = 3.0f - wing * 0.45f;
                                p.strokeColor = wing % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, baseDeg, baseDeg + span);
                                p.Stroke();
                            }
                        }

                        float haloR = minDim * 0.36f;
                        p.lineWidth = 1.6f;
                        p.strokeColor = cSoft;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), haloR, 0f, 360f);
                        p.Stroke();

                        for (int eye = 0; eye < 6; eye++)
                        {
                            float ang = eye * (Mathf.PI / 3f) + TimeSec * 0.34f - Mathf.PI * 0.5f;
                            Vector2 ep = Polar(cx, cy, ang, haloR);
                            bool lit = (t * 6f) >= eye;
                            Color ec = lit ? (eye % 2 == 0 ? c1 : c2) : cSoft;
                            DrawDiamond(p, ep, lit ? 10f * pulse : 7f, ec, false, lit ? 2.2f : 1.4f);
                            p.fillColor = lit ? cWhite : cSoft;
                            p.BeginPath();
                            p.Arc(ep, lit ? 3.5f : 2.2f, 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.MawCrownDevourer:
                    {
                        // Closing circular ring of sharp teeth + 6 pulsing abyssal shoulder eyes + converging veins
                        float mawR = minDim * Mathf.Lerp(0.46f, 0.30f, t);
                        const int teeth = 16;
                        for (int i = 0; i < teeth; i++)
                        {
                            float ang = i * (Mathf.PI * 2f / teeth) + TimeSec * 0.14f;
                            Vector2 baseL = Polar(cx, cy, ang - 0.11f, mawR + 18f);
                            Vector2 baseR = Polar(cx, cy, ang + 0.11f, mawR + 18f);
                            Vector2 tip = Polar(cx, cy, ang, mawR - 14f);
                            p.fillColor = i % 2 == 0 ? c1 : cWhite;
                            p.BeginPath();
                            p.MoveTo(baseL);
                            p.LineTo(tip);
                            p.LineTo(baseR);
                            p.ClosePath();
                            p.Fill();
                        }
                        p.lineWidth = 3.0f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), mawR + 18f, 0f, 360f);
                        p.Stroke();

                        // 6 pulsing abyssal eyes flanking left and right
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int e = 0; e < 3; e++)
                            {
                                float ex = cx + side * w * (0.37f + (e == 1 ? 0.04f : 0f));
                                float ey = cy + (e - 1) * h * 0.18f;
                                float er = 13f + 5f * Mathf.Sin(TimeSec * 6.0f + e * 1.4f + side);
                                p.lineWidth = 2.2f;
                                p.strokeColor = c1;
                                p.BeginPath();
                                p.Arc(new Vector2(ex, ey), er, 0f, 360f);
                                p.Stroke();
                                p.fillColor = c2;
                                p.BeginPath();
                                p.Arc(new Vector2(ex, ey), er * 0.42f, 0f, 360f);
                                p.Fill();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.TwinSkullOssuary:
                    {
                        // Twin opposing skeletal jaws closing inward + radiating ivory ribcage arcs
                        float close = Mathf.Lerp(0f, 16f, t);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int rib = 0; rib < 4; rib++)
                            {
                                float rad = minDim * (0.30f + rib * 0.048f - t * 0.03f);
                                float sDeg = side > 0 ? (-56f + close + rib * 6f) : (124f - close - rib * 6f);
                                float eDeg = side > 0 ? (56f - close - rib * 6f) : (236f + close + rib * 6f);
                                p.lineWidth = rib == 0 ? 4.0f : 2.4f;
                                p.strokeColor = rib % 2 == 0 ? cWhite : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, sDeg, eDeg);
                                p.Stroke();
                            }
                            Vector2 skullPt = new Vector2(cx + side * w * 0.36f, cy - h * 0.12f);
                            DrawDiamond(p, skullPt, 14f + 4f * t, c1, false, 2.6f);
                            p.fillColor = c2;
                            p.BeginPath();
                            p.Arc(skullPt + new Vector2(-4f, -2f), 3.2f, 0f, 360f);
                            p.Fill();
                            p.BeginPath();
                            p.Arc(skullPt + new Vector2(4f, -2f), 3.2f, 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CrimsonScorpionArchon:
                    {
                        // Twin crossed crimson scythe arcs + overhead segmented stinger tail arc
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float sweep = Mathf.Lerp(0f, 22f, t);
                            for (int b = 0; b < 2; b++)
                            {
                                float rad = minDim * (0.36f - b * 0.05f - t * 0.04f);
                                float sDeg = side > 0 ? (-70f + sweep) : (110f - sweep);
                                float eDeg = side > 0 ? (50f - sweep) : (250f + sweep);
                                p.lineWidth = b == 0 ? 4.2f : 2.2f;
                                p.strokeColor = b == 0 ? c1 : cWhite;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, sDeg, eDeg);
                                p.Stroke();
                            }
                        }
                        // Segmented stinger curve from top edge downward
                        Vector2 tip = new Vector2(cx, h * Mathf.Lerp(0.11f, 0.24f, t));
                        for (int s = 0; s < 5; s++)
                        {
                            float f0 = s / 5f;
                            Vector2 seg = new Vector2(cx + Mathf.Sin(f0 * 2.2f + TimeSec * 2f) * 10f, h * 0.03f + f0 * (tip.y - h * 0.03f));
                            DrawDiamond(p, seg, 6f + s * 1.4f, s == 4 ? cWhite : c1, true, 1.5f);
                        }
                        p.lineWidth = 2.0f;
                        p.strokeColor = cSoft;
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * 0.42f, 6, TimeSec * 14f, cSoft, 2.0f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.VolcanicBasaltHound:
                    {
                        // Hexagonal cracked basalt frame + 6 glowing magma claw gouges converging inward
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * (0.45f - 0.05f * t), 6, 30f, c1, 3.2f);
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * (0.37f - 0.04f * t), 6, 30f + TimeSec * 8f, c2, 1.8f);
                        for (int c = 0; c < 6; c++)
                        {
                            float ang = c * (Mathf.PI / 3f) + Mathf.PI * 0.16f;
                            for (int g = -1; g <= 1; g++)
                            {
                                float off = g * 0.055f;
                                Vector2 pOut = Polar(cx, cy, ang + off, minDim * 0.50f);
                                Vector2 pIn = Polar(cx, cy, ang + off * 0.6f, minDim * Mathf.Lerp(0.36f, 0.25f, t));
                                p.lineWidth = g == 0 ? 3.8f : 2.2f;
                                p.strokeColor = g == 0 ? cWhite : c1;
                                p.BeginPath();
                                p.MoveTo(pOut);
                                p.LineTo(pIn);
                                p.Stroke();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.SlagSpineDome:
                    {
                        // Radial volcanic spine vents + concentric amber slag containment rings
                        float innerR = minDim * (0.29f + 0.025f * pulse);
                        float midR = minDim * (0.34f + 0.03f * t);
                        p.lineWidth = 3.2f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), innerR, TimeSec * 16f, TimeSec * 16f + 150f);
                        p.Stroke();
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), innerR, TimeSec * 16f + 180f, TimeSec * 16f + 330f);
                        p.Stroke();

                        p.lineWidth = 2.0f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), midR, -TimeSec * 22f, -TimeSec * 22f + 280f);
                        p.Stroke();

                        const int spines = 12;
                        for (int i = 0; i < spines; i++)
                        {
                            float ang = i * (Mathf.PI * 2f / spines) + TimeSec * 0.14f;
                            float ventPulse = 0.025f * Mathf.Sin(TimeSec * 6.5f + i * 1.1f);
                            float baseR = minDim * 0.31f;
                            float tipR = minDim * (0.44f + (i % 2 == 0 ? 0.05f : 0f) + 0.03f * t + ventPulse);
                            Vector2 bL = Polar(cx, cy, ang - 0.07f, baseR);
                            Vector2 bR = Polar(cx, cy, ang + 0.07f, baseR);
                            Vector2 tip = Polar(cx, cy, ang, tipR);
                            p.lineWidth = i % 2 == 0 ? 2.6f : 1.9f;
                            p.strokeColor = i % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(bL);
                            p.LineTo(tip);
                            p.LineTo(bR);
                            p.Stroke();

                            float slagLift = Mathf.Repeat(TimeSec * 0.55f + i * 0.19f, 1f);
                            Vector2 ember = Polar(cx, cy, ang, Mathf.Lerp(tipR, minDim * 0.52f, slagLift));
                            DrawDiamond(p, ember, 3.8f + (i % 2) * 1.6f, i % 3 == 0 ? cWhite : c2, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CyclopsRibForge:
                    {
                        // Heavy furnace ribcage arcs closing inward + top scarlet cyclops iris
                        float close = Mathf.Lerp(0f, 14f, t);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int rib = 0; rib < 5; rib++)
                            {
                                float rad = minDim * (0.30f + rib * 0.042f - t * 0.025f);
                                float sDeg = side > 0 ? (-50f + close + rib * 5f) : (130f - close - rib * 5f);
                                float eDeg = side > 0 ? (64f - close - rib * 4f) : (230f + close + rib * 4f);
                                p.lineWidth = rib == 0 ? 4.4f : (rib % 2 == 0 ? 3.2f : 2.2f);
                                p.strokeColor = rib % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, sDeg, eDeg);
                                p.Stroke();

                                float rivetAng = (side > 0 ? 0.18f : Mathf.PI - 0.18f) + (rib - 2) * 0.12f;
                                Vector2 rivet = Polar(cx, cy, rivetAng, rad);
                                p.fillColor = cWhite;
                                p.BeginPath();
                                p.Arc(rivet, 3.0f, 0f, 360f);
                                p.Fill();
                            }
                        }

                        // Scarlet cyclops iris overhanging top center
                        Vector2 eyeC = new Vector2(cx, cy - minDim * 0.34f);
                        float eyeW = minDim * 0.088f;
                        float eyeH = minDim * (0.040f + 0.012f * pulse);
                        p.lineWidth = 3.0f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.MoveTo(eyeC + new Vector2(-eyeW, 0f));
                        p.QuadraticCurveTo(eyeC + new Vector2(0f, -eyeH * 1.45f), eyeC + new Vector2(eyeW, 0f));
                        p.QuadraticCurveTo(eyeC + new Vector2(0f, eyeH * 1.45f), eyeC + new Vector2(-eyeW, 0f));
                        p.Stroke();

                        // Armored brow chevron
                        p.lineWidth = 2.6f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.MoveTo(eyeC + new Vector2(-eyeW * 1.25f, -eyeH * 0.65f));
                        p.LineTo(eyeC + new Vector2(0f, -eyeH * 1.95f));
                        p.LineTo(eyeC + new Vector2(eyeW * 1.25f, -eyeH * 0.65f));
                        p.Stroke();

                        float gazeX = Mathf.Sin(TimeSec * 2.4f) * eyeW * 0.24f;
                        Vector2 irisC = eyeC + new Vector2(gazeX, 0f);
                        float irisR = eyeH * 0.72f;
                        p.lineWidth = 2.2f;
                        p.strokeColor = cWhite;
                        p.BeginPath();
                        p.Arc(irisC, irisR, 0f, 360f);
                        p.Stroke();
                        p.fillColor = c1;
                        p.BeginPath();
                        p.Arc(irisC, irisR * 0.56f, 0f, 360f);
                        p.Fill();
                        DrawDiamond(p, irisC, irisR * 0.42f, cWhite, true, 1.0f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.ExoReactorTitan:
                    {
                        // Twin reactor cooling stacks on outer flanks + turbine rings + cyan overload reticle
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int stack = 0; stack < 2; stack++)
                            {
                                float sx = side < 0 ? w * (0.07f + stack * 0.055f) : w * (0.93f - stack * 0.055f);
                                float topY = h * (0.16f + stack * 0.05f);
                                float botY = h * 0.86f;
                                p.lineWidth = stack == 0 ? 3.2f : 2.2f;
                                p.strokeColor = stack == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(new Vector2(sx - 12f, topY));
                                p.LineTo(new Vector2(sx - 16f, botY));
                                p.MoveTo(new Vector2(sx + 12f, topY));
                                p.LineTo(new Vector2(sx + 16f, botY));
                                p.Stroke();

                                for (int rung = 0; rung < 5; rung++)
                                {
                                    float ry = Mathf.Lerp(topY + 24f, botY - 24f, rung / 4f);
                                    float activePhase = Mathf.Repeat(TimeSec * 1.4f - rung * 0.2f, 1f);
                                    p.lineWidth = 2.0f;
                                    p.strokeColor = activePhase > 0.55f ? c2 : cSoft;
                                    p.BeginPath();
                                    p.MoveTo(new Vector2(sx - 13f, ry));
                                    p.LineTo(new Vector2(sx + 13f, ry));
                                    p.Stroke();
                                }

                                // Exhaust steam ring rising from stack top
                                float ventU = Mathf.Repeat(TimeSec * 0.7f + stack * 0.4f + (side > 0 ? 0.2f : 0f), 1f);
                                Vector2 plume = new Vector2(sx, topY - ventU * minDim * 0.09f);
                                p.lineWidth = 1.8f;
                                p.strokeColor = new Color(c2.r, c2.g, c2.b, c2.a * (1f - ventU));
                                p.BeginPath();
                                p.Arc(plume, 10f + ventU * 18f, 0f, 360f);
                                p.Stroke();
                            }
                        }

                        // Counter-rotating turbine rings
                        float innerT = minDim * 0.30f;
                        float outerT = minDim * 0.39f;
                        p.lineWidth = 2.4f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), innerT, 0f, 360f);
                        p.Stroke();
                        p.lineWidth = 1.9f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), outerT, 0f, 360f);
                        p.Stroke();

                        for (int b = 0; b < 12; b++)
                        {
                            float a0 = b * (Mathf.PI * 2f / 12f) + TimeSec * 0.65f;
                            float a1 = a0 + 0.14f;
                            p.lineWidth = 2.4f;
                            p.strokeColor = b % 2 == 0 ? c2 : c1;
                            p.BeginPath();
                            p.MoveTo(Polar(cx, cy, a0, innerT));
                            p.LineTo(Polar(cx, cy, a1, outerT));
                            p.Stroke();
                        }

                        // Cyan overload reticle brackets snapping inward
                        float retR = minDim * Mathf.Lerp(0.45f, 0.33f, t);
                        for (int q = 0; q < 4; q++)
                        {
                            float ang = q * (Mathf.PI * 0.5f);
                            Vector2 tip = Polar(cx, cy, ang, retR);
                            Vector2 perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
                            Vector2 back = Polar(cx, cy, ang, retR + 18f);
                            p.lineWidth = 3.2f * pulse;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(back - perp * 16f);
                            p.LineTo(tip);
                            p.LineTo(back + perp * 16f);
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.MosaicHexShell:
                    {
                        // Tessellated interlocking hex mosaic ring + corner armor carapace tiles
                        float orbitR = minDim * 0.36f;
                        float tileR = minDim * 0.048f;
                        int litCount = Mathf.RoundToInt(t * 12f);
                        for (int i = 0; i < 12; i++)
                        {
                            float ang = i * (Mathf.PI * 2f / 12f) + TimeSec * 0.16f;
                            Vector2 hc = Polar(cx, cy, ang, orbitR);
                            bool lit = i <= litCount;
                            Color outerCol = lit ? (i % 2 == 0 ? c1 : c2) : cSoft;
                            DrawPolygonOutline(p, hc, tileR * 0.94f, 6, ang * Mathf.Rad2Deg, outerCol, lit ? 2.6f : 1.4f);
                            DrawPolygonOutline(p, hc, tileR * 0.54f, 6, ang * Mathf.Rad2Deg + 30f, lit ? cWhite : cSoft, lit ? 1.5f : 1.0f);
                        }

                        // Packed corner mosaic hex clusters
                        float sideR = minDim * 0.036f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int row = -2; row <= 2; row++)
                            {
                                float ox = side < 0 ? w * 0.085f : w * 0.915f;
                                float offX = (Mathf.Abs(row) % 2) * sideR * 1.52f * -side;
                                Vector2 tc = new Vector2(ox + offX, cy + row * sideR * 1.72f);
                                bool glow = Mathf.Sin(TimeSec * 4.5f + row * 0.9f + side) > 0.15f;
                                DrawPolygonOutline(p, tc, sideR * 0.90f, 6, 0f, glow ? c2 : c1, glow ? 2.3f : 1.5f);
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.TumorBruteSpore:
                    {
                        // Asymmetric pulsing rose-violet spore clusters connected by organic tendril veins
                        float[] normX = { 0.11f, 0.16f, 0.24f, 0.88f, 0.82f, 0.76f, 0.52f };
                        float[] normY = { 0.24f, 0.68f, 0.83f, 0.22f, 0.64f, 0.82f, 0.13f };
                        float[] baseRad = { 0.052f, 0.044f, 0.036f, 0.056f, 0.042f, 0.038f, 0.046f };

                        // Organic veins connecting adjacent cluster nodes
                        for (int i = 0; i < normX.Length - 1; i++)
                        {
                            Vector2 pA = new Vector2(w * normX[i], h * normY[i]);
                            Vector2 pB = new Vector2(w * normX[(i + 1) % normX.Length], h * normY[(i + 1) % normX.Length]);
                            if (Vector2.Distance(pA, pB) > minDim * 0.62f) continue;
                            Vector2 mid = (pA + pB) * 0.5f + new Vector2(Mathf.Sin(TimeSec * 2.5f + i) * 18f, Mathf.Cos(TimeSec * 2.2f + i) * 18f);
                            p.lineWidth = 1.8f;
                            p.strokeColor = cSoft;
                            p.BeginPath();
                            p.MoveTo(pA);
                            p.QuadraticCurveTo(mid, pB);
                            p.Stroke();
                        }

                        for (int i = 0; i < normX.Length; i++)
                        {
                            Vector2 nc = new Vector2(w * normX[i], h * normY[i]);
                            float wob = 1f + 0.18f * Mathf.Sin(TimeSec * (3.8f + i * 0.4f) + i * 1.3f);
                            float r = minDim * baseRad[i] * wob * (0.92f + 0.18f * t);
                            p.lineWidth = 2.6f;
                            p.strokeColor = i % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.Arc(nc, r, 0f, 360f);
                            p.Stroke();

                            for (int sub = 0; sub < 3; sub++)
                            {
                                float sa = TimeSec * 0.5f + i * 1.7f + sub * (Mathf.PI * 2f / 3f);
                                Vector2 sp = nc + Polar(0f, 0f, sa, r * 0.62f);
                                float sr = r * (0.28f + 0.08f * Mathf.Sin(TimeSec * 5f + sub + i));
                                p.lineWidth = 1.7f;
                                p.strokeColor = sub == 0 ? cWhite : c1;
                                p.BeginPath();
                                p.Arc(sp, sr, 0f, 360f);
                                p.Stroke();
                                p.fillColor = c2;
                                p.BeginPath();
                                p.Arc(sp, sr * 0.42f, 0f, 360f);
                                p.Fill();
                            }

                            // Drifting spore bead toward player flank
                            Vector2 toCenter = (new Vector2(cx, cy) - nc).normalized;
                            float drift = Mathf.Repeat(TimeSec * 0.42f + i * 0.21f, 1f);
                            Vector2 sporePt = nc + toCenter * (minDim * 0.11f * drift);
                            p.fillColor = i % 2 == 0 ? cWhite : c1;
                            p.BeginPath();
                            p.Arc(sporePt, 3.2f * (1f - drift * 0.5f), 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.BoneRidgeHowl:
                    {
                        // Serrated spine chevron waves left/right + gaping teal sonic shock rings
                        float sonicWave = Mathf.Repeat(TimeSec * 0.9f, 1f);
                        float ringA = minDim * Mathf.Lerp(0.28f, 0.44f, sonicWave);
                        float ringB = minDim * Mathf.Lerp(0.28f, 0.44f, Mathf.Repeat(sonicWave + 0.5f, 1f));
                        p.lineWidth = 3.2f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), ringA, 18f, 162f);
                        p.Stroke();
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), ringA, 198f, 342f);
                        p.Stroke();

                        p.lineWidth = 2.0f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), ringB, -42f, 42f);
                        p.Stroke();
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), ringB, 138f, 222f);
                        p.Stroke();

                        // Serrated dorsal-spine chevron waves sweeping left and right
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int row = 0; row < 2; row++)
                            {
                                float baseR = minDim * (0.33f + row * 0.075f + 0.02f * t);
                                p.lineWidth = row == 0 ? 3.0f : 2.0f;
                                p.strokeColor = row == 0 ? cWhite : c1;
                                p.BeginPath();
                                const int teeth = 10;
                                for (int k = 0; k <= teeth; k++)
                                {
                                    float u = k / (float)teeth;
                                    float ang = (side > 0 ? 0f : Mathf.PI) + Mathf.Lerp(-0.92f, 0.92f, u);
                                    float saw = (k % 2 == 0) ? 0f : minDim * 0.042f;
                                    Vector2 pt = Polar(cx, cy, ang, baseR + saw);
                                    if (k == 0) p.MoveTo(pt); else p.LineTo(pt);
                                }
                                p.Stroke();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CrackedBoneSpider:
                    {
                        // Fractured bone sphere outline + 8 jagged radial cracks + crimson web threads
                        float shellR = minDim * (0.33f - 0.02f * t);
                        DrawPolygonOutline(p, new Vector2(cx, cy), shellR, 16, TimeSec * 6f, c2, 2.4f);

                        // Concentric web thread octagons tightening with t
                        for (int wRing = 0; wRing < 2; wRing++)
                        {
                            float wr = minDim * (0.39f + wRing * 0.07f - 0.025f * t);
                            DrawPolygonOutline(p, new Vector2(cx, cy), wr, 8, 22.5f, wRing == 0 ? c1 : cSoft, wRing == 0 ? 1.8f : 1.3f);
                        }

                        // 8 jagged bone cracks + radial crimson silk anchor lines
                        for (int i = 0; i < 8; i++)
                        {
                            float ang = i * (Mathf.PI * 0.25f) + 0.19f;
                            Vector2 p0 = Polar(cx, cy, ang, minDim * 0.51f);
                            Vector2 p1 = Polar(cx, cy, ang + 0.06f, minDim * 0.43f);
                            Vector2 p2 = Polar(cx, cy, ang - 0.07f, minDim * 0.37f);
                            Vector2 p3 = Polar(cx, cy, ang + 0.03f, shellR * 0.92f);
                            p.lineWidth = i % 2 == 0 ? 2.8f : 1.9f;
                            p.strokeColor = i % 2 == 0 ? c1 : cWhite;
                            p.BeginPath();
                            p.MoveTo(p0);
                            p.LineTo(p1);
                            p.LineTo(p2);
                            p.LineTo(p3);
                            p.Stroke();

                            p.fillColor = c1;
                            p.BeginPath();
                            p.Arc(p1, 3.2f * pulse, 0f, 360f);
                            p.Fill();
                            p.BeginPath();
                            p.Arc(p3, 2.8f, 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.PetalMawLunge:
                    {
                        // 4 snapping lamprey maw petals closing inward with serrated triangular teeth
                        float snap = Mathf.Lerp(0.0f, 1.0f, t);
                        float petalDist = minDim * Mathf.Lerp(0.41f, 0.29f, snap);
                        float jawSpan = Mathf.Lerp(0.56f, 0.38f, snap);
                        for (int i = 0; i < 4; i++)
                        {
                            float baseAng = i * (Mathf.PI * 0.5f) + Mathf.PI * 0.25f + Mathf.Sin(TimeSec * 3.5f) * 0.03f;
                            Vector2 leftLip = Polar(cx, cy, baseAng - jawSpan, minDim * 0.47f);
                            Vector2 rightLip = Polar(cx, cy, baseAng + jawSpan, minDim * 0.47f);
                            Vector2 apex = Polar(cx, cy, baseAng, petalDist);
                            Vector2 ctrl = Polar(cx, cy, baseAng, petalDist - minDim * 0.04f);

                            p.lineWidth = 3.8f;
                            p.strokeColor = i % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(leftLip);
                            p.QuadraticCurveTo(ctrl, apex);
                            p.QuadraticCurveTo(ctrl, rightLip);
                            p.Stroke();

                            // Serrated inner teeth lining the snapping petal rim
                            for (int tooth = -2; tooth <= 2; tooth++)
                            {
                                float ta = baseAng + tooth * (jawSpan * 0.34f);
                                float tBaseR = minDim * Mathf.Lerp(0.44f, 0.34f, snap) + Mathf.Abs(tooth) * 12f;
                                Vector2 tL = Polar(cx, cy, ta - 0.055f, tBaseR);
                                Vector2 tR = Polar(cx, cy, ta + 0.055f, tBaseR);
                                Vector2 tTip = Polar(cx, cy, ta, tBaseR - 18f - (tooth == 0 ? 8f : 0f));
                                p.fillColor = tooth == 0 ? cWhite : c2;
                                p.BeginPath();
                                p.MoveTo(tL);
                                p.LineTo(tTip);
                                p.LineTo(tR);
                                p.ClosePath();
                                p.Fill();
                            }
                        }

                        // Caustic sand-spray specks swirling between jaws
                        for (int s = 0; s < 10; s++)
                        {
                            float ang = s * (Mathf.PI * 0.2f) + TimeSec * 0.6f;
                            float r = minDim * (0.31f + 0.14f * Mathf.Repeat(TimeSec * 0.5f + s * 0.17f, 1f));
                            DrawDiamond(p, Polar(cx, cy, ang, r), 3.4f, c2, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.IronTardigradeRoll:
                    {
                        // Pressurized segmented steel ring rolling + twin upper antenna electric arc sparks
                        float ringR = minDim * (0.34f - 0.025f * t);
                        float rotOff = TimeSec * 0.55f;
                        const int segs = 10;
                        for (int i = 0; i < segs; i++)
                        {
                            float aStart = (i * (360f / segs)) + rotOff * Mathf.Rad2Deg + 4f;
                            float aEnd = aStart + (360f / segs) - 8f;
                            p.lineWidth = 6.0f;
                            p.strokeColor = i % 2 == 0 ? c2 : c1;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), ringR, aStart, aEnd);
                            p.Stroke();

                            float seamRad = (aStart - 4f) * Mathf.Deg2Rad;
                            Vector2 sIn = Polar(cx, cy, seamRad, ringR - 11f);
                            Vector2 sOut = Polar(cx, cy, seamRad, ringR + 11f);
                            p.lineWidth = 2.4f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(sIn);
                            p.LineTo(sOut);
                            p.Stroke();
                        }

                        // Outer pressure rail
                        p.lineWidth = 1.6f;
                        p.strokeColor = cSoft;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), ringR + 18f, 0f, 360f);
                        p.Stroke();

                        // Twin top antennae + crackling arc sparks between tips
                        Vector2 tipL = new Vector2(cx - minDim * 0.22f, h * 0.12f);
                        Vector2 tipR = new Vector2(cx + minDim * 0.22f, h * 0.12f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector2 basePt = new Vector2(cx + side * minDim * 0.30f, h * 0.02f);
                            Vector2 tipPt = side < 0 ? tipL : tipR;
                            p.lineWidth = 3.2f;
                            p.strokeColor = c2;
                            p.BeginPath();
                            p.MoveTo(basePt);
                            p.LineTo(tipPt);
                            p.Stroke();
                            p.fillColor = c1;
                            p.BeginPath();
                            p.Arc(tipPt, 6.5f * pulse, 0f, 360f);
                            p.Fill();
                        }

                        p.lineWidth = 2.6f * pulse;
                        p.strokeColor = cWhite;
                        p.BeginPath();
                        const int bolts = 8;
                        for (int b = 0; b <= bolts; b++)
                        {
                            float u = b / (float)bolts;
                            Vector2 pt = Vector2.Lerp(tipL, tipR, u);
                            if (b > 0 && b < bolts)
                                pt.y += Mathf.Sin(TimeSec * 28f + b * 2.7f) * (10f + 10f * t);
                            if (b == 0) p.MoveTo(pt); else p.LineTo(pt);
                        }
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.BipartiteRiftMaul:
                    {
                        // Split vertical rift fault line (keeps center clear) with volcanic orange left & violet right jaws
                        float topStop = cy - minDim * 0.24f;
                        float botStart = cy + minDim * 0.24f;

                        p.lineWidth = 3.4f * pulse;
                        p.strokeColor = cWhite;
                        p.BeginPath();
                        p.MoveTo(new Vector2(cx, h * 0.01f));
                        p.LineTo(new Vector2(cx - 12f, h * 0.09f));
                        p.LineTo(new Vector2(cx + 10f, h * 0.17f));
                        p.LineTo(new Vector2(cx, topStop));
                        p.Stroke();

                        p.BeginPath();
                        p.MoveTo(new Vector2(cx, h * 0.99f));
                        p.LineTo(new Vector2(cx + 12f, h * 0.91f));
                        p.LineTo(new Vector2(cx - 10f, h * 0.83f));
                        p.LineTo(new Vector2(cx, botStart));
                        p.Stroke();

                        // Left half = primary orange stone jaws; Right half = secondary violet rift jaws
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Color halfCol = side < 0 ? c1 : c2;
                            float close = Mathf.Lerp(0f, 16f, t);
                            for (int jaw = 0; jaw < 3; jaw++)
                            {
                                float rad = minDim * (0.31f + jaw * 0.055f);
                                float sDeg = side < 0 ? (102f + close) : (-78f + close);
                                float eDeg = side < 0 ? (258f - close) : (78f - close);
                                p.lineWidth = jaw == 0 ? 4.4f : 2.6f;
                                p.strokeColor = halfCol;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, sDeg, eDeg);
                                p.Stroke();
                            }

                            for (int fang = -2; fang <= 2; fang++)
                            {
                                float ang = (side < 0 ? Mathf.PI : 0f) + fang * 0.34f;
                                Vector2 fBaseL = Polar(cx, cy, ang - 0.08f, minDim * 0.34f);
                                Vector2 fBaseR = Polar(cx, cy, ang + 0.08f, minDim * 0.34f);
                                Vector2 fTip = Polar(cx, cy, ang, minDim * Mathf.Lerp(0.28f, 0.24f, t));
                                p.fillColor = fang == 0 ? cWhite : halfCol;
                                p.BeginPath();
                                p.MoveTo(fBaseL);
                                p.LineTo(fTip);
                                p.LineTo(fBaseR);
                                p.ClosePath();
                                p.Fill();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CyanSpineSkitter:
                    {
                        // Sweeping segmented carapace chevrons along flanks + row of 6 glowing cyan eyes at crest
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int seg = 0; seg < 6; seg++)
                            {
                                float y = h * (0.24f + seg * 0.10f);
                                float curveX = Mathf.Sin((seg / 5f) * Mathf.PI) * minDim * 0.06f;
                                float outerX = (side < 0 ? w * 0.05f : w * 0.95f) + side * curveX * 0.2f;
                                float innerX = (side < 0 ? w * 0.18f : w * 0.82f) + side * curveX;
                                float skew = (seg - 2.5f) * 8f;
                                p.lineWidth = seg % 2 == 0 ? 3.2f : 2.2f;
                                p.strokeColor = seg % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(new Vector2(outerX, y - 16f));
                                p.LineTo(new Vector2(innerX, y + skew));
                                p.LineTo(new Vector2(outerX, y + 18f));
                                p.Stroke();
                            }
                        }

                        // Curved row of 6 glowing cyan trilobite micro-eyes above center
                        int litEyes = Mathf.RoundToInt(t * 6f);
                        for (int e = 0; e < 6; e++)
                        {
                            float u = (e - 2.5f) / 2.5f;
                            Vector2 ep = new Vector2(cx + u * minDim * 0.25f, cy - minDim * 0.34f + u * u * minDim * 0.045f);
                            bool lit = e <= litEyes;
                            p.lineWidth = lit ? 2.4f : 1.4f;
                            p.strokeColor = lit ? c1 : cSoft;
                            p.BeginPath();
                            p.Arc(ep, lit ? 10.5f * pulse : 8f, 0f, 360f);
                            p.Stroke();
                            p.fillColor = lit ? cWhite : cSoft;
                            p.BeginPath();
                            p.Arc(ep, lit ? 4.5f : 2.5f, 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.GeodeChaliceBurst:
                    {
                        // Tilted crystal chalice crown framing lower arc + radiating amethyst shards
                        float tiltDeg = -14f + Mathf.Sin(TimeSec * 1.4f) * 4f;
                        p.lineWidth = 3.2f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.31f, 20f + tiltDeg, 160f + tiltDeg);
                        p.Stroke();
                        p.lineWidth = 2.0f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.36f, 28f + tiltDeg, 152f + tiltDeg);
                        p.Stroke();

                        // 10 radiating amethyst crystal shards bursting upward and outward
                        for (int s = 0; s < 10; s++)
                        {
                            float ang = Mathf.Lerp(-Mathf.PI * 0.92f, -Mathf.PI * 0.08f, s / 9f) + tiltDeg * Mathf.Deg2Rad;
                            float bR = minDim * 0.29f;
                            float tipR = minDim * (0.41f + (s % 2 == 0 ? 0.07f : 0.02f) + 0.04f * t);
                            Vector2 bL = Polar(cx, cy, ang - 0.055f, bR);
                            Vector2 bRgt = Polar(cx, cy, ang + 0.055f, bR);
                            Vector2 tip = Polar(cx, cy, ang, tipR);
                            p.lineWidth = s % 2 == 0 ? 2.6f : 1.9f;
                            p.strokeColor = s % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(bL);
                            p.LineTo(tip);
                            p.LineTo(bRgt);
                            p.ClosePath();
                            p.Stroke();

                            p.lineWidth = 1.2f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(Polar(cx, cy, ang, bR));
                            p.LineTo(tip);
                            p.Stroke();
                        }

                        // Floating geode flecks
                        for (int f = 0; f < 8; f++)
                        {
                            float ang = f * (Mathf.PI * 2f / 8f) + TimeSec * 0.25f;
                            DrawDiamond(p, Polar(cx, cy, ang, minDim * (0.39f + 0.05f * Mathf.Sin(TimeSec * 3f + f))), 4.8f, f % 2 == 0 ? c2 : cWhite, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.MobiusGazeLoop:
                    {
                        // Outer figure-8 Mobius infinity ribbon (clipped around clear central safe circle) + glacial eye crest
                        float safeR = minDim * 0.24f;
                        float rx = minDim * 0.45f;
                        float ry = minDim * 0.24f;
                        for (int strand = 0; strand < 2; strand++)
                        {
                            float phase = strand * 0.35f + TimeSec * 0.85f;
                            p.lineWidth = strand == 0 ? 3.2f : 2.0f;
                            p.strokeColor = strand == 0 ? c1 : c2;
                            p.BeginPath();
                            bool penDown = false;
                            const int steps = 72;
                            for (int i = 0; i <= steps; i++)
                            {
                                float u = (i / (float)steps) * Mathf.PI * 2f;
                                float twist = Mathf.Sin(u * 2f + phase) * 14f;
                                Vector2 pt = new Vector2(
                                    cx + Mathf.Sin(u) * rx,
                                    cy + Mathf.Sin(u * 2f) * ry + twist);
                                if (Vector2.Distance(pt, new Vector2(cx, cy)) < safeR)
                                {
                                    penDown = false;
                                    continue;
                                }
                                if (!penDown)
                                {
                                    p.MoveTo(pt);
                                    penDown = true;
                                }
                                else
                                {
                                    p.LineTo(pt);
                                }
                            }
                            p.Stroke();
                        }

                        // Orbiting Möbius marker diamonds
                        for (int m = 0; m < 4; m++)
                        {
                            float u = TimeSec * 0.9f + m * (Mathf.PI * 0.5f);
                            Vector2 pt = new Vector2(cx + Mathf.Sin(u) * rx, cy + Mathf.Sin(u * 2f) * ry);
                            if (Vector2.Distance(pt, new Vector2(cx, cy)) >= safeR)
                                DrawDiamond(p, pt, 5.5f * pulse, m % 2 == 0 ? cWhite : c2, true, 1.0f);
                        }

                        // Piercing glacial eye at top apex
                        Vector2 eyeC = new Vector2(cx, cy - minDim * 0.33f);
                        p.lineWidth = 2.6f;
                        p.strokeColor = cWhite;
                        p.BeginPath();
                        p.MoveTo(eyeC + new Vector2(-42f, 0f));
                        p.QuadraticCurveTo(eyeC + new Vector2(0f, -26f), eyeC + new Vector2(42f, 0f));
                        p.QuadraticCurveTo(eyeC + new Vector2(0f, 26f), eyeC + new Vector2(-42f, 0f));
                        p.Stroke();
                        p.lineWidth = 2.0f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(eyeC, 13f * pulse, 0f, 360f);
                        p.Stroke();
                        DrawDiamond(p, eyeC, 6.5f, cWhite, true, 1.0f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.ArchStriderGlare:
                    {
                        // Tall vaulted gothic arch silhouette + violet glare lens beam along outer flanks
                        float baseL = cx - minDim * 0.38f;
                        float baseR = cx + minDim * 0.38f;
                        float archBot = h * 0.92f;
                        Vector2 apex = new Vector2(cx, h * 0.09f);

                        for (int rib = 0; rib < 2; rib++)
                        {
                            float inset = rib * 28f;
                            p.lineWidth = rib == 0 ? 3.2f : 1.9f;
                            p.strokeColor = rib == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(new Vector2(baseL + inset, archBot));
                            p.QuadraticCurveTo(new Vector2(baseL + inset - 10f, h * 0.28f), apex + new Vector2(0f, inset * 0.8f));
                            p.QuadraticCurveTo(new Vector2(baseR - inset + 10f, h * 0.28f), new Vector2(baseR - inset, archBot));
                            p.Stroke();
                        }

                        // Violet glare lens inside the gothic crown
                        Vector2 lens = new Vector2(cx, cy - minDim * 0.30f);
                        p.lineWidth = 2.6f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(lens, 22f * pulse, 0f, 360f);
                        p.Stroke();
                        p.fillColor = cWhite;
                        p.BeginPath();
                        p.Arc(lens, 8f, 0f, 360f);
                        p.Fill();

                        // Diagonal focused glare beams sweeping outer edges outside hero zone
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float sway = Mathf.Sin(TimeSec * 2.2f) * 32f * side;
                            Vector2 edgeEnd = new Vector2(cx + side * w * 0.44f + sway, h * 0.88f);
                            p.lineWidth = 3.2f * pulse;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.MoveTo(lens + new Vector2(side * 18f, 12f));
                            p.LineTo(edgeEnd);
                            p.Stroke();
                            p.lineWidth = 1.4f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(lens + new Vector2(side * 18f, 12f));
                            p.LineTo(edgeEnd);
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.AcousticDishPulse:
                    {
                        // Concentric parabolic sonar rings + 7 radiating ripple tendrils
                        float wave = Mathf.Repeat(TimeSec * 0.85f, 1f);
                        for (int r = 0; r < 3; r++)
                        {
                            float phase = Mathf.Repeat(wave + r / 3f, 1f);
                            float rad = minDim * Mathf.Lerp(0.28f, 0.47f, phase);
                            Color rc = new Color(c1.r, c1.g, c1.b, c1.a * (1f - phase * 0.65f));
                            p.lineWidth = 2.6f - r * 0.4f;
                            p.strokeColor = rc;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, -58f, 58f);
                            p.Stroke();
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, 122f, 238f);
                            p.Stroke();
                        }

                        // 7 radiating sonar ripple tendrils
                        const int tendrils = 7;
                        for (int i = 0; i < tendrils; i++)
                        {
                            float baseAng = -Mathf.PI * 0.5f + i * (Mathf.PI * 2f / tendrils) + TimeSec * 0.12f;
                            p.lineWidth = i % 2 == 0 ? 2.4f : 1.7f;
                            p.strokeColor = i % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            const int pts = 14;
                            for (int k = 0; k <= pts; k++)
                            {
                                float u = k / (float)pts;
                                float rad = minDim * Mathf.Lerp(0.30f, 0.49f, u);
                                float ripple = Mathf.Sin(u * 9f - TimeSec * 6.5f + i * 1.1f) * 0.045f;
                                Vector2 pt = Polar(cx, cy, baseAng + ripple, rad);
                                if (k == 0) p.MoveTo(pt); else p.LineTo(pt);
                            }
                            p.Stroke();

                            Vector2 bead = Polar(cx, cy, baseAng, minDim * Mathf.Lerp(0.30f, 0.49f, wave));
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(bead, 3.8f * pulse, 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.AbyssalBeaconFlare:
                    {
                        // Lighthouse dome at top emitting twin sweeping beams + 4 stacked depth rings below
                        Vector2 dome = new Vector2(cx, h * 0.14f);
                        p.lineWidth = 3.0f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(dome, minDim * 0.055f, 180f, 360f);
                        p.Stroke();
                        p.fillColor = cWhite;
                        p.BeginPath();
                        p.Arc(dome, 9f * pulse, 0f, 360f);
                        p.Fill();

                        // Sweeping twin lighthouse fan beams flanking left and right edges
                        float sweep = Mathf.Sin(TimeSec * 1.7f) * 0.14f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float ang = (side > 0 ? 0.56f : Mathf.PI - 0.56f) + sweep * side;
                            Vector2 edgeA = dome + Polar(0f, 0f, ang - 0.12f, minDim * 0.58f);
                            Vector2 edgeB = dome + Polar(0f, 0f, ang + 0.12f, minDim * 0.58f);
                            p.fillColor = new Color(c1.r, c1.g, c1.b, a * 0.14f);
                            p.BeginPath();
                            p.MoveTo(dome);
                            p.LineTo(edgeA);
                            p.LineTo(edgeB);
                            p.ClosePath();
                            p.Fill();

                            p.lineWidth = 2.0f;
                            p.strokeColor = c2;
                            p.BeginPath();
                            p.MoveTo(dome);
                            p.LineTo(edgeA);
                            p.MoveTo(dome);
                            p.LineTo(edgeB);
                            p.Stroke();
                        }

                        // 4 stacked abyssal depth rings curving softly along lower frame
                        for (int d = 0; d < 4; d++)
                        {
                            float ry = h * (0.76f + d * 0.052f);
                            float halfSpan = w * (0.36f - d * 0.055f);
                            float drop = 16f + d * 8f;
                            p.lineWidth = d == 0 ? 2.8f : 1.9f;
                            p.strokeColor = d % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(new Vector2(cx - halfSpan, ry));
                            p.QuadraticCurveTo(new Vector2(cx, ry + drop), new Vector2(cx + halfSpan, ry));
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.PrismBackQuake:
                    {
                        // Faceted cyan/violet prism crystal clusters left/right + vibrating seismic fracture lines
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int c = 0; c < 3; c++)
                            {
                                float ang = (side > 0 ? 0f : Mathf.PI) + (c - 1) * 0.42f;
                                Vector2 basePt = Polar(cx, cy, ang, minDim * 0.47f);
                                Vector2 tipPt = Polar(cx, cy, ang, minDim * (0.31f + (c == 1 ? -0.02f : 0.03f) - 0.02f * t));
                                Vector2 perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
                                Vector2 lPt = Vector2.Lerp(basePt, tipPt, 0.35f) - perp * 18f;
                                Vector2 rPt = Vector2.Lerp(basePt, tipPt, 0.35f) + perp * 18f;
                                Color col = c == 1 ? c1 : c2;

                                p.lineWidth = 2.6f;
                                p.strokeColor = col;
                                p.BeginPath();
                                p.MoveTo(basePt);
                                p.LineTo(lPt);
                                p.LineTo(tipPt);
                                p.LineTo(rPt);
                                p.ClosePath();
                                p.Stroke();

                                p.lineWidth = 1.4f;
                                p.strokeColor = cWhite;
                                p.BeginPath();
                                p.MoveTo(basePt);
                                p.LineTo(tipPt);
                                p.Stroke();
                            }
                        }

                        // Seismic earthquake fracture lines along top/bottom borders
                        float jitter = Mathf.Sin(TimeSec * 36f) * (2.5f + 5.5f * t);
                        for (int edge = -1; edge <= 1; edge += 2)
                        {
                            float baseY = edge < 0 ? h * 0.09f : h * 0.91f;
                            p.lineWidth = 2.6f;
                            p.strokeColor = edge < 0 ? c1 : c2;
                            p.BeginPath();
                            const int segs = 12;
                            for (int i = 0; i <= segs; i++)
                            {
                                float x = Mathf.Lerp(w * 0.08f, w * 0.92f, i / (float)segs);
                                float yOff = (i % 2 == 0 ? 1f : -1f) * (10f + (i % 3) * 6f) + jitter * (i % 2 == 0 ? 1f : -1f);
                                if (i == 0) p.MoveTo(new Vector2(x, baseY + yOff));
                                else p.LineTo(new Vector2(x, baseY + yOff));
                            }
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.PlasmaCrownNova:
                    {
                        // 4 obsidian crown horns converging on pulsing plasma ring + orbiting rune arcs
                        float crownR = minDim * (0.29f + 0.025f * pulse + (IsUltimate ? 0.03f * t : 0f));
                        p.lineWidth = 3.2f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), crownR, 0f, 360f);
                        p.Stroke();

                        for (int q = 0; q < 4; q++)
                        {
                            float ang = q * (Mathf.PI * 0.5f) + Mathf.PI * 0.25f + Mathf.Sin(TimeSec * 2.0f) * 0.03f;
                            Vector2 perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
                            Vector2 tip = Polar(cx, cy, ang, Mathf.Lerp(minDim * 0.34f, crownR, t));
                            Vector2 outerL = Polar(cx, cy, ang, minDim * 0.51f) - perp * 28f;
                            Vector2 outerR = Polar(cx, cy, ang, minDim * 0.51f) + perp * 28f;

                            // Obsidian inner silhouette
                            p.fillColor = new Color(0.05f, 0.06f, 0.12f, a * 0.62f);
                            p.BeginPath();
                            p.MoveTo(outerL);
                            p.LineTo(tip);
                            p.LineTo(outerR);
                            p.ClosePath();
                            p.Fill();

                            // Bright plasma rim light
                            p.lineWidth = 3.0f;
                            p.strokeColor = q % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(outerL);
                            p.LineTo(tip);
                            p.LineTo(outerR);
                            p.Stroke();

                            DrawDiamond(p, tip, 6.0f * pulse, cWhite, true, 1.0f);
                        }

                        // Orbiting rune arc fragments
                        float runeR = minDim * 0.38f;
                        for (int r = 0; r < 4; r++)
                        {
                            float sDeg = r * 90f + TimeSec * (IsUltimate ? 48f : 28f) + 12f;
                            p.lineWidth = 2.4f;
                            p.strokeColor = r % 2 == 0 ? c2 : c1;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), runeR, sDeg, sDeg + 46f);
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.MultiOcularPsiWave:
                    {
                        // Brain-fold synaptic wave rings + 6 asymmetrically staring golden eyes
                        for (int ring = 0; ring < 2; ring++)
                        {
                            float baseR = minDim * (0.31f + ring * 0.08f + 0.015f * t);
                            p.lineWidth = ring == 0 ? 2.6f : 1.8f;
                            p.strokeColor = ring == 0 ? c2 : c1;
                            p.BeginPath();
                            const int steps = 64;
                            for (int i = 0; i <= steps; i++)
                            {
                                float ang = (i / (float)steps) * Mathf.PI * 2f;
                                float fold = Mathf.Sin(ang * (7f + ring * 2f) + TimeSec * (ring == 0 ? 2.8f : -2.2f)) * (minDim * 0.020f);
                                Vector2 pt = Polar(cx, cy, ang, baseR + fold);
                                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                            }
                            p.ClosePath();
                            p.Stroke();
                        }

                        // 6 asymmetrically staring golden eyes locked onto center
                        float[] exNorm = { 0.12f, 0.20f, 0.13f, 0.87f, 0.80f, 0.88f };
                        float[] eyNorm = { 0.23f, 0.50f, 0.77f, 0.26f, 0.53f, 0.79f };
                        float[] eSize = { 30f, 38f, 26f, 34f, 28f, 36f };
                        for (int e = 0; e < 6; e++)
                        {
                            Vector2 ec = new Vector2(w * exNorm[e], h * eyNorm[e]);
                            float ew = eSize[e] * (0.94f + 0.12f * Mathf.Sin(TimeSec * 4.5f + e * 1.3f));
                            float eh = ew * 0.52f;
                            bool lit = (t * 6f) >= e;

                            p.lineWidth = lit ? 2.8f : 1.8f;
                            p.strokeColor = e % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(ec + new Vector2(-ew, 0f));
                            p.QuadraticCurveTo(ec + new Vector2(0f, -eh * 1.4f), ec + new Vector2(ew, 0f));
                            p.QuadraticCurveTo(ec + new Vector2(0f, eh * 1.4f), ec + new Vector2(-ew, 0f));
                            p.Stroke();

                            Vector2 gaze = (new Vector2(cx, cy) - ec).normalized * (ew * 0.16f);
                            Vector2 iris = ec + gaze;
                            p.fillColor = lit ? c1 : cSoft;
                            p.BeginPath();
                            p.Arc(iris, eh * 0.62f, 0f, 360f);
                            p.Fill();
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(iris, eh * 0.26f, 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra:
                    {
                        // 3 interlocking molten-bronze clockwork gear arcs framing the perimeter (center clear)
                        float[] gAngle = { -90f, 150f, 30f };
                        float gOrbit = minDim * 0.38f;
                        for (int g = 0; g < 3; g++)
                        {
                            float baseRad = gAngle[g] * Mathf.Deg2Rad;
                            Vector2 gc = Polar(cx, cy, baseRad, gOrbit);
                            float gr = minDim * (g == 0 ? 0.13f : 0.11f);
                            float rotOffset = TimeSec * (g == 0 ? 0.65f : -0.82f) + g * 1.05f;
                            int teeth = g == 0 ? 12 : 10;

                            // Outer gear tooth ring
                            p.lineWidth = g == 0 ? 2.6f : 2.1f;
                            p.strokeColor = g == 0 ? c2 : c1;
                            p.BeginPath();
                            for (int i = 0; i <= teeth * 4; i++)
                            {
                                float ang = rotOffset + (i / (float)(teeth * 4)) * Mathf.PI * 2f;
                                int phase = i % 4;
                                float r = (phase == 1 || phase == 2) ? gr * 1.18f : gr * 0.94f;
                                Vector2 pt = Polar(gc.x, gc.y, ang, r);
                                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                            }
                            p.ClosePath();
                            p.Stroke();

                            // Inner gear hub ring
                            p.lineWidth = 1.6f;
                            p.strokeColor = cSoft;
                            p.BeginPath();
                            p.Arc(gc, gr * 0.56f, 0f, 360f);
                            p.Stroke();

                            // Twin fiery fang breath vectors directed toward viewport center
                            Vector2 toCenter = (new Vector2(cx, cy) - gc).normalized;
                            Vector2 perp = new Vector2(-toCenter.y, toCenter.x);
                            float breathLen = minDim * (0.09f + 0.055f * Mathf.Sin(t * Mathf.PI));
                            for (int side = -1; side <= 1; side += 2)
                            {
                                Vector2 fangBase = gc + toCenter * (gr * 0.85f) + perp * (side * gr * 0.36f);
                                Vector2 fangMid = fangBase + toCenter * (breathLen * 0.58f) + perp * (side * gr * 0.14f);
                                Vector2 fangTip = fangBase + toCenter * breathLen;
                                p.lineWidth = 2.4f;
                                p.strokeColor = side < 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(fangBase);
                                p.QuadraticCurveTo(fangMid, fangTip);
                                p.Stroke();
                            }

                            // Core ember spark per head gear
                            p.fillColor = (t * 3f) >= g ? cWhite : c2;
                            p.BeginPath();
                            p.Arc(gc, gr * 0.14f * (0.85f + 0.3f * Mathf.Sin(TimeSec * 6f + g)), 0f, 360f);
                            p.Fill();
                        }

                        // Segmented furnace ring tying the three clockwork heads together
                        float bridgeR = minDim * (0.43f + 0.012f * Mathf.Sin(TimeSec * 3.4f));
                        for (int arc = 0; arc < 3; arc++)
                        {
                            float startDeg = gAngle[arc] + 24f;
                            p.lineWidth = 2.2f;
                            p.strokeColor = arc == 0 ? c2 : c1;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), bridgeR, startDeg, startDeg + 72f);
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.SilicaMirrorTripod:
                    {
                        // 3 converging 120-deg tripod struts + faceted triangular silica mirror plates refracting cyan/gold rays
                        float mirrorR = minDim * (0.34f - 0.03f * t);
                        for (int leg = 0; leg < 3; leg++)
                        {
                            float ang = -Mathf.PI * 0.5f + leg * (Mathf.PI * 2f / 3f) + Mathf.Sin(TimeSec * 1.4f) * 0.04f;
                            Vector2 outer = Polar(cx, cy, ang, minDim * 0.52f);
                            Vector2 knee = Polar(cx, cy, ang + 0.08f, minDim * 0.43f);
                            Vector2 foot = Polar(cx, cy, ang, mirrorR);
                            Vector2 perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));

                            p.lineWidth = 3.2f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.MoveTo(outer);
                            p.LineTo(knee);
                            p.LineTo(foot);
                            p.Stroke();

                            // Faceted mirror triangle plate mounted at tripod apex
                            Vector2 mL = foot - perp * 24f + Polar(0f, 0f, ang, 14f);
                            Vector2 mR = foot + perp * 24f + Polar(0f, 0f, ang, 14f);
                            Vector2 mTip = Polar(cx, cy, ang, mirrorR - 14f);
                            p.fillColor = new Color(c2.r, c2.g, c2.b, a * 0.16f);
                            p.BeginPath();
                            p.MoveTo(mL); p.LineTo(mTip); p.LineTo(mR); p.ClosePath();
                            p.Fill();
                            p.lineWidth = 2.0f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(mL); p.LineTo(mTip); p.LineTo(mR); p.ClosePath();
                            p.Stroke();

                            // Refracted laser rays bouncing between adjacent mirror vertices
                            float nextAng = ang + Mathf.PI * 2f / 3f;
                            Vector2 nextFoot = Polar(cx, cy, nextAng, mirrorR);
                            p.lineWidth = 1.8f * pulse;
                            p.strokeColor = leg % 2 == 0 ? c2 : c1;
                            p.BeginPath();
                            p.MoveTo(mTip);
                            p.LineTo(nextFoot);
                            p.Stroke();
                        }
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * (0.40f + 0.015f * pulse), 3, TimeSec * 14f - 90f, cSoft, 1.5f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.OracleChaliceScale:
                    {
                        // Twin oracle balance beams rocking gently left/right with glowing chalices and rising prophecy orbs
                        float tilt = Mathf.Sin(TimeSec * 2.1f) * (minDim * 0.045f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float bx = side < 0 ? w * 0.14f : w * 0.86f;
                            float by = cy + side * tilt;
                            Vector2 beamRoot = new Vector2(side < 0 ? w * 0.03f : w * 0.97f, cy - side * tilt * 0.5f);
                            p.lineWidth = 2.6f;
                            p.strokeColor = c2;
                            p.BeginPath();
                            p.MoveTo(beamRoot);
                            p.LineTo(new Vector2(bx, by - 46f));
                            p.Stroke();

                            // Chalice cup arc
                            float cupR = minDim * 0.056f;
                            p.lineWidth = 3.0f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.Arc(new Vector2(bx, by), cupR, 10f, 170f);
                            p.Stroke();

                            // Rim ellipse chord
                            p.lineWidth = 1.8f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(new Vector2(bx - cupR, by + 6f));
                            p.QuadraticCurveTo(new Vector2(bx, by - 14f), new Vector2(bx + cupR, by + 6f));
                            p.Stroke();

                            // Floating prophecy orb hovering above chalice
                            float orbY = by - cupR * (1.25f + 0.25f * Mathf.Sin(TimeSec * 3.8f + side));
                            p.fillColor = new Color(c1.r, c1.g, c1.b, a * 0.30f);
                            p.BeginPath();
                            p.Arc(new Vector2(bx, orbY), cupR * 0.42f * pulse, 0f, 360f);
                            p.Fill();
                            p.lineWidth = 2.0f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.Arc(new Vector2(bx, orbY), cupR * 0.26f, 0f, 360f);
                            p.Stroke();

                            // Hanging balance chains
                            p.lineWidth = 1.4f;
                            p.strokeColor = cSoft;
                            p.BeginPath();
                            p.MoveTo(new Vector2(bx, by - 46f));
                            p.LineTo(new Vector2(bx - cupR * 0.88f, by + 4f));
                            p.MoveTo(new Vector2(bx, by - 46f));
                            p.LineTo(new Vector2(bx + cupR * 0.88f, by + 4f));
                            p.Stroke();
                        }
                        p.lineWidth = 1.8f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.39f, 200f, 340f);
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.OcularLithPawn:
                    {
                        // Tilted monolith orbit ring carrying 5 stone-rimmed ocular lenses staring into center
                        float rx = w * 0.39f;
                        float ry = h * 0.36f;
                        p.lineWidth = 1.8f;
                        p.strokeColor = cSoft;
                        p.BeginPath();
                        const int ringSegs = 48;
                        for (int i = 0; i <= ringSegs; i++)
                        {
                            float aRing = (i / (float)ringSegs) * Mathf.PI * 2f;
                            Vector2 pt = new Vector2(cx + Mathf.Cos(aRing) * rx, cy + Mathf.Sin(aRing) * ry);
                            if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                        }
                        p.ClosePath();
                        p.Stroke();

                        for (int e = 0; e < 5; e++)
                        {
                            float ang = e * (Mathf.PI * 2f / 5f) + TimeSec * 0.38f - Mathf.PI * 0.5f;
                            Vector2 ec = new Vector2(cx + Mathf.Cos(ang) * rx, cy + Mathf.Sin(ang) * ry);
                            bool lit = (t * 5f) >= e;
                            float sz = lit ? 24f * pulse : 18f;
                            // Stone hexagonal frame around each eye
                            DrawPolygonOutline(p, ec, sz, 6, ang * Mathf.Rad2Deg, lit ? c1 : cSoft, lit ? 2.4f : 1.5f);
                            // Almond iris outline
                            Vector2 toC = (new Vector2(cx, cy) - ec).normalized;
                            Vector2 perp = new Vector2(-toC.y, toC.x);
                            p.lineWidth = 2.0f;
                            p.strokeColor = lit ? c2 : c1;
                            p.BeginPath();
                            p.MoveTo(ec - perp * (sz * 0.65f));
                            p.QuadraticCurveTo(ec + toC * (sz * 0.45f), ec + perp * (sz * 0.65f));
                            p.QuadraticCurveTo(ec - toC * (sz * 0.45f), ec - perp * (sz * 0.65f));
                            p.Stroke();
                            p.fillColor = lit ? cWhite : c2;
                            p.BeginPath();
                            p.Arc(ec + toC * (sz * 0.14f), lit ? 5.2f : 3.6f, 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.WhisperGlassBellows:
                    {
                        // 4 concentric breathing glass bellows rings + 3 vertical dorsal organ pipes along top edge
                        for (int r = 0; r < 4; r++)
                        {
                            float breath = Mathf.Sin(TimeSec * 3.6f - r * 0.7f) * (minDim * 0.018f);
                            float rad = minDim * (0.29f + r * 0.048f) + breath;
                            p.lineWidth = r == 0 ? 3.2f : (2.4f - r * 0.35f);
                            p.strokeColor = r % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, 18f, 162f);
                            p.Stroke();
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, 198f, 342f);
                            p.Stroke();
                        }
                        // 3 dorsal glass organ pipes descending from top rim
                        float[] pipeOffsets = { -w * 0.24f, 0f, w * 0.24f };
                        float[] pipeHeights = { h * 0.14f, h * 0.20f, h * 0.14f };
                        for (int k = 0; k < 3; k++)
                        {
                            float px = cx + pipeOffsets[k];
                            float ph = pipeHeights[k] * (0.88f + 0.18f * Mathf.Sin(TimeSec * 5.0f + k * 1.2f) + 0.10f * t);
                            p.lineWidth = 2.6f;
                            p.strokeColor = k == 1 ? cWhite : c2;
                            p.BeginPath();
                            p.MoveTo(new Vector2(px - 14f, 0f));
                            p.LineTo(new Vector2(px - 10f, ph));
                            p.LineTo(new Vector2(px + 10f, ph));
                            p.LineTo(new Vector2(px + 14f, 0f));
                            p.Stroke();
                            DrawDiamond(p, new Vector2(px, ph + 12f), 5.5f * pulse, c1, true, 1.0f);
                        }
                        // Horizontal whisper sand wave along bottom edge
                        DrawSineRibbon(p, w, h * 0.90f, minDim * 0.020f, 3.4f, TimeSec * 2.4f, c1, 2.2f);
                        DrawSineRibbon(p, w, h * 0.94f, minDim * 0.015f, 4.2f, -TimeSec * 2.0f, c2, 1.6f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.SporeTowerBladder:
                    {
                        // Twin vertical spore-tower sacs flanking left & right + ascending glowing spore diamonds
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float tx = side < 0 ? w * 0.09f : w * 0.91f;
                            for (int b = 0; b < 3; b++)
                            {
                                float by = h * (0.28f + b * 0.22f);
                                float swell = 1.0f + 0.18f * Mathf.Sin(TimeSec * 4.2f + b * 1.4f + side) + 0.12f * t;
                                float br = minDim * (0.044f + (b == 1 ? 0.010f : 0f)) * swell;
                                p.fillColor = new Color(c1.r, c1.g, c1.b, a * 0.16f);
                                p.BeginPath();
                                p.Arc(new Vector2(tx, by), br, 0f, 360f);
                                p.Fill();
                                p.lineWidth = 2.4f;
                                p.strokeColor = b % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(tx, by), br, 0f, 360f);
                                p.Stroke();
                                p.lineWidth = 1.6f;
                                p.strokeColor = cWhite;
                                p.BeginPath();
                                p.Arc(new Vector2(tx, by), br * 0.50f, TimeSec * 30f, TimeSec * 30f + 160f);
                                p.Stroke();
                            }
                            // Ascending spore puffs drifting inward
                            for (int s = 0; s < 6; s++)
                            {
                                float u = Mathf.Repeat(TimeSec * 0.34f + s * 0.167f + (side > 0 ? 0.3f : 0f), 1f);
                                float sx = tx - side * (minDim * 0.08f * u + Mathf.Sin(u * 8f + s) * 14f);
                                float sy = Mathf.Lerp(h * 0.88f, h * 0.12f, u);
                                DrawDiamond(p, new Vector2(sx, sy), 4.0f + (s % 2) * 2.2f, s % 2 == 0 ? c2 : cWhite, true, 1.0f);
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.WalkingHiveBasket:
                    {
                        // Woven golden honeycomb basket rim along bottom & side edges lighting with cast progress
                        float hexR = minDim * 0.042f;
                        int cells = 9;
                        for (int i = 0; i < cells; i++)
                        {
                            float u = (i / (float)(cells - 1));
                            float hx = Mathf.Lerp(w * 0.10f, w * 0.90f, u);
                            float arcDip = Mathf.Sin(u * Mathf.PI) * minDim * 0.06f;
                            float hy = h * 0.86f + arcDip - minDim * 0.04f;
                            bool lit = (t * cells) >= i;
                            Color col = lit ? (i % 2 == 0 ? c1 : c2) : cSoft;
                            DrawPolygonOutline(p, new Vector2(hx, hy), hexR * 0.84f, 6, 30f, col, lit ? 2.6f : 1.4f);
                            if (lit)
                                DrawDiamond(p, new Vector2(hx, hy), 4.5f * pulse, cWhite, true, 1.0f);
                        }
                        // Woven curved basket-rib arches gripping the bottom corners
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int rib = 0; rib < 3; rib++)
                            {
                                float ox = side < 0 ? w * 0.05f : w * 0.95f;
                                float spanX = ox - side * minDim * (0.14f + rib * 0.04f);
                                p.lineWidth = 2.4f - rib * 0.4f;
                                p.strokeColor = rib % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(new Vector2(ox, h * 0.22f + rib * 30f));
                                p.QuadraticCurveTo(new Vector2(spanX, h * 0.56f), new Vector2(ox - side * minDim * 0.08f, h * 0.92f));
                                p.Stroke();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.InvertedRootBell:
                    {
                        // 2-tier inverted botanical bell canopy hanging from top edge + 3 staring eyes inside rim
                        for (int tier = 0; tier < 2; tier++)
                        {
                            float rad = minDim * (0.34f + tier * 0.07f + 0.015f * Mathf.Sin(TimeSec * 3f + tier));
                            p.lineWidth = tier == 0 ? 3.2f : 2.0f;
                            p.strokeColor = tier == 0 ? c1 : c2;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, h * 0.06f), rad, 18f, 162f);
                            p.Stroke();
                        }
                        // Dangling resonant root tendrils swinging downward
                        for (int v = -3; v <= 3; v++)
                        {
                            float rx = cx + v * (w * 0.11f);
                            float sway = Mathf.Sin(TimeSec * 2.6f + v * 0.9f) * 20f;
                            float len = h * (0.16f + (Mathf.Abs(v) == 0 ? 0.06f : (Mathf.Abs(v) % 2) * 0.05f));
                            p.lineWidth = 1.9f;
                            p.strokeColor = v % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(new Vector2(rx, h * 0.16f));
                            p.QuadraticCurveTo(new Vector2(rx + sway, h * 0.16f + len * 0.5f), new Vector2(rx - sway * 0.5f, h * 0.16f + len));
                            p.Stroke();
                        }
                        // 3 luminescent eyes peering along lower rim curve
                        for (int e = -1; e <= 1; e++)
                        {
                            Vector2 ec = new Vector2(cx + e * w * 0.24f, h * 0.87f - Mathf.Abs(e) * h * 0.05f);
                            float er = 14f + 4f * pulse;
                            DrawDiamond(p, ec, er, e == 0 ? c2 : c1, false, 2.4f);
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(ec, 4.2f * pulse, 0f, 360f);
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.PurifierArchGland:
                    {
                        // Grand overarching bio-gland dome spanning top-left to top-right + pressurized purifier arcs
                        for (int arch = 0; arch < 2; arch++)
                        {
                            float topY = h * (0.06f + arch * 0.05f);
                            p.lineWidth = arch == 0 ? 3.8f : 2.2f;
                            p.strokeColor = arch == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(new Vector2(w * 0.05f, h * 0.78f));
                            p.QuadraticCurveTo(new Vector2(cx, topY), new Vector2(w * 0.95f, h * 0.78f));
                            p.Stroke();
                        }
                        // Pressurized purifier droplets falling symmetrically along flanks
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int d = 0; d < 5; d++)
                            {
                                float u = Mathf.Repeat(TimeSec * 0.45f + d * 0.20f + (side > 0 ? 0.1f : 0f), 1f);
                                float dx = cx + side * w * (0.34f + 0.06f * Mathf.Sin(u * Mathf.PI));
                                float dy = Mathf.Lerp(h * 0.22f, h * 0.88f, u);
                                p.fillColor = d % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(dx, dy), 5.0f * (1f - u * 0.35f) * pulse, 0f, 360f);
                                p.Fill();
                            }
                        }
                        DrawSineRibbon(p, w, h * 0.92f, minDim * 0.018f, 3.0f, TimeSec * 2.2f, c1, 2.4f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.RootLeechDredger:
                    {
                        // Wide serrated upper/lower root-maw jaws clamping inward + barbed dredging hooks from sides
                        float clamp = Mathf.Lerp(0f, minDim * 0.08f, t);
                        for (int edge = -1; edge <= 1; edge += 2)
                        {
                            float jawY = edge < 0 ? (h * 0.08f + clamp) : (h * 0.92f - clamp);
                            const int teeth = 9;
                            for (int i = 0; i < teeth; i++)
                            {
                                float u = (i + 0.5f) / teeth;
                                float tx = Mathf.Lerp(w * 0.12f, w * 0.88f, u);
                                float toothH = minDim * (0.045f + (i % 2) * 0.028f);
                                p.fillColor = i % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(new Vector2(tx - 15f, jawY));
                                p.LineTo(new Vector2(tx, jawY - edge * toothH));
                                p.LineTo(new Vector2(tx + 15f, jawY));
                                p.ClosePath();
                                p.Fill();
                            }
                        }
                        // Lateral curved dredging hooks pulling inward
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int hIdx = 0; hIdx < 2; hIdx++)
                            {
                                float oy = cy + (hIdx == 0 ? -h * 0.16f : h * 0.16f);
                                float ox = side < 0 ? 0f : w;
                                float reach = w * (0.14f + 0.04f * t);
                                p.lineWidth = 3.0f;
                                p.strokeColor = hIdx == 0 ? c2 : c1;
                                p.BeginPath();
                                p.MoveTo(new Vector2(ox, oy));
                                p.LineTo(new Vector2(ox - side * reach, oy));
                                p.QuadraticCurveTo(new Vector2(ox - side * (reach + 22f), oy + (hIdx == 0 ? 22f : -22f)),
                                                   new Vector2(ox - side * (reach - 16f), oy + (hIdx == 0 ? 34f : -34f)));
                                p.Stroke();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.BicephalicCorollaAltar:
                    {
                        // Twin mirrored floral corollas blooming on left & right flanks + sacred altar ring linking both
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector2 bloom = new Vector2(cx + side * w * 0.36f, cy);
                            float petR = minDim * (0.105f + 0.025f * t);
                            for (int pet = 0; pet < 6; pet++)
                            {
                                float pa = pet * (Mathf.PI / 3f) + side * TimeSec * 0.45f;
                                Vector2 tip = bloom + Polar(0f, 0f, pa, petR * 1.45f);
                                Vector2 perp = new Vector2(-Mathf.Sin(pa), Mathf.Cos(pa)) * (petR * 0.44f);
                                p.lineWidth = 2.4f;
                                p.strokeColor = pet % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(bloom);
                                p.QuadraticCurveTo(bloom + Polar(0f, 0f, pa, petR * 0.7f) + perp, tip);
                                p.QuadraticCurveTo(bloom + Polar(0f, 0f, pa, petR * 0.7f) - perp, bloom);
                                p.Stroke();
                            }
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(bloom, 7f * pulse, 0f, 360f);
                            p.Fill();
                        }
                        // Sacred altar double ring tying both corollas
                        p.lineWidth = 2.2f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.38f, 210f, 330f);
                        p.Stroke();
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.38f, 30f, 150f);
                        p.Stroke();
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * 0.43f, 8, TimeSec * 12f, cSoft, 1.5f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.VacuumBoneKeel:
                    {
                        // Swept leviathan keel ribs curving inward from top/bottom flanks + dorsal fin crest
                        for (int edge = -1; edge <= 1; edge += 2)
                        {
                            for (int rib = -3; rib <= 3; rib++)
                            {
                                float rx = cx + rib * (w * 0.11f);
                                float baseY = edge < 0 ? 0f : h;
                                float tipY = edge < 0
                                    ? h * (0.14f + (3 - Mathf.Abs(rib)) * 0.025f + 0.02f * t)
                                    : h * (0.86f - (3 - Mathf.Abs(rib)) * 0.025f - 0.02f * t);
                                float curve = rib * 18f;
                                p.lineWidth = rib == 0 ? 3.4f : 2.2f;
                                p.strokeColor = Mathf.Abs(rib) % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(new Vector2(rx, baseY));
                                p.QuadraticCurveTo(new Vector2(rx - curve, (baseY + tipY) * 0.5f), new Vector2(rx, tipY));
                                p.Stroke();
                            }
                        }
                        // Lateral hull prow chevrons
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float tipX = cx + side * w * (0.35f - 0.03f * t);
                            p.lineWidth = 2.8f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(new Vector2(side < 0 ? w * 0.04f : w * 0.96f, cy - h * 0.16f));
                            p.LineTo(new Vector2(tipX, cy));
                            p.LineTo(new Vector2(side < 0 ? w * 0.04f : w * 0.96f, cy + h * 0.16f));
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.AbyssalCoilSuction:
                    {
                        // 4 nested contracting suction coil spirals + radial vacuum intake chevrons
                        for (int arm = 0; arm < 4; arm++)
                        {
                            float baseA = arm * (Mathf.PI * 0.5f) - TimeSec * 1.15f;
                            p.lineWidth = arm % 2 == 0 ? 2.8f : 2.0f;
                            p.strokeColor = arm % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            for (int step = 0; step <= 18; step++)
                            {
                                float u = step / 18f;
                                float ang = baseA + u * 2.2f;
                                float rad = minDim * Mathf.Lerp(0.50f, 0.28f - 0.03f * t, u);
                                Vector2 pt = Polar(cx, cy, ang, rad);
                                if (step == 0) p.MoveTo(pt); else p.LineTo(pt);
                            }
                            p.Stroke();
                        }
                        // Intake chevron arrows streaming inward
                        for (int k = 0; k < 8; k++)
                        {
                            float ang = k * (Mathf.PI * 0.25f) + TimeSec * 0.2f;
                            float flow = Mathf.Repeat(TimeSec * 0.65f + k * 0.125f, 1f);
                            float rr = minDim * Mathf.Lerp(0.49f, 0.30f, flow);
                            Vector2 pt = Polar(cx, cy, ang, rr);
                            Vector2 perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
                            Vector2 back = Polar(cx, cy, ang, rr + 14f);
                            p.lineWidth = 2.0f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(back - perp * 8f);
                            p.LineTo(pt);
                            p.LineTo(back + perp * 8f);
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.WalkingCathedralRib:
                    {
                        // Twin towering gothic cathedral lancet arches left/right + vortex eye apex at top
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float outerX = side < 0 ? w * 0.04f : w * 0.96f;
                            float peakX = side < 0 ? w * 0.22f : w * 0.78f;
                            for (int aIdx = 0; aIdx < 3; aIdx++)
                            {
                                float spread = h * (0.36f - aIdx * 0.065f);
                                p.lineWidth = aIdx == 0 ? 3.2f : 1.9f;
                                p.strokeColor = aIdx % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(new Vector2(outerX, cy - spread));
                                p.QuadraticCurveTo(new Vector2(peakX, cy - spread * 0.35f), new Vector2(peakX - side * aIdx * 18f, cy));
                                p.QuadraticCurveTo(new Vector2(peakX, cy + spread * 0.35f), new Vector2(outerX, cy + spread));
                                p.Stroke();
                            }
                        }
                        // Upper vortex eye sigil centered near top rim
                        Vector2 apex = new Vector2(cx, h * 0.11f);
                        p.lineWidth = 2.6f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(apex, 24f * pulse, TimeSec * 40f, TimeSec * 40f + 270f);
                        p.Stroke();
                        DrawDiamond(p, apex, 8f * pulse, cWhite, true, 1.0f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.VacuumBarometerPod:
                    {
                        // Curved pressure-gauge dial arcs left/right with oscillating barometer needles and tick marks
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector2 dialC = new Vector2(side < 0 ? w * 0.06f : w * 0.94f, cy);
                            float dialR = minDim * 0.24f;
                            float sDeg = side < 0 ? -68f : 112f;
                            float eDeg = side < 0 ? 68f : 248f;
                            p.lineWidth = 2.8f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.Arc(dialC, dialR, sDeg, eDeg);
                            p.Stroke();

                            for (int tick = 0; tick <= 6; tick++)
                            {
                                float td = Mathf.Lerp(sDeg, eDeg, tick / 6f) * Mathf.Deg2Rad;
                                p.lineWidth = tick % 3 == 0 ? 2.6f : 1.5f;
                                p.strokeColor = tick >= 5 ? c2 : cWhite;
                                p.BeginPath();
                                p.MoveTo(Polar(dialC.x, dialC.y, td, dialR - 14f));
                                p.LineTo(Polar(dialC.x, dialC.y, td, dialR + 6f));
                                p.Stroke();
                            }

                            // Sweeping pressure needle rising with cast progress
                            float needleDeg = Mathf.Lerp(sDeg + 16f, eDeg - 10f, Mathf.Clamp01(t * 0.85f + 0.12f * Mathf.Sin(TimeSec * 8f)));
                            float nRad = needleDeg * Mathf.Deg2Rad;
                            p.lineWidth = 3.0f;
                            p.strokeColor = c2;
                            p.BeginPath();
                            p.MoveTo(dialC);
                            p.LineTo(Polar(dialC.x, dialC.y, nRad, dialR - 10f));
                            p.Stroke();
                        }
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * 0.40f, 12, -TimeSec * 10f, cSoft, 1.4f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.TricephalicRiftMaw:
                    {
                        // Vertical rift seam splits + 3 jagged jaw lobes converging with violet/crimson fangs
                        float close = Mathf.Lerp(0f, minDim * 0.06f, t);
                        for (int lobe = 0; lobe < 3; lobe++)
                        {
                            float ang = -Mathf.PI * 0.5f + lobe * (Mathf.PI * 2f / 3f) + Mathf.Sin(TimeSec * 2.2f) * 0.04f;
                            float rJaw = minDim * 0.43f - close;
                            Vector2 jawTip = Polar(cx, cy, ang, rJaw - 28f);
                            Vector2 perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
                            Vector2 jL = Polar(cx, cy, ang, rJaw + 42f) - perp * 52f;
                            Vector2 jR = Polar(cx, cy, ang, rJaw + 42f) + perp * 52f;

                            p.lineWidth = 3.6f;
                            p.strokeColor = lobe == 0 ? c2 : c1;
                            p.BeginPath();
                            p.MoveTo(jL); p.LineTo(jawTip); p.LineTo(jR);
                            p.Stroke();

                            // Jagged fangs lining each lobe edge
                            for (int f = 1; f <= 2; f++)
                            {
                                float u = f / 3f;
                                Vector2 pL = Vector2.Lerp(jL, jawTip, u);
                                Vector2 pR = Vector2.Lerp(jR, jawTip, u);
                                p.lineWidth = 2.0f;
                                p.strokeColor = cWhite;
                                p.BeginPath();
                                p.MoveTo(pL); p.LineTo(pL - Polar(0f, 0f, ang, 16f));
                                p.MoveTo(pR); p.LineTo(pR - Polar(0f, 0f, ang, 16f));
                                p.Stroke();
                            }
                        }
                        // Vertical rift seam cracks top & bottom
                        p.lineWidth = 2.4f * pulse;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.MoveTo(new Vector2(cx, 0f)); p.LineTo(new Vector2(cx - 10f, h * 0.09f)); p.LineTo(new Vector2(cx + 8f, h * 0.17f));
                        p.MoveTo(new Vector2(cx, h)); p.LineTo(new Vector2(cx + 10f, h * 0.91f)); p.LineTo(new Vector2(cx - 8f, h * 0.83f));
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.ObsidianAnchorNode:
                    {
                        // Isometric obsidian anchor cube corners + taut gravity cables + blazing horizontal slit-eye glint
                        Vector2[] corners =
                        {
                            new Vector2(w * 0.08f, h * 0.14f),
                            new Vector2(w * 0.92f, h * 0.14f),
                            new Vector2(w * 0.08f, h * 0.86f),
                            new Vector2(w * 0.92f, h * 0.86f)
                        };
                        for (int i = 0; i < 4; i++)
                        {
                            Vector2 c = corners[i];
                            DrawPolygonOutline(p, c, minDim * 0.052f, 4, 45f + TimeSec * 12f * (i % 2 == 0 ? 1f : -1f), i % 2 == 0 ? c1 : c2, 2.8f);
                            Vector2 toC = (new Vector2(cx, cy) - c).normalized;
                            p.lineWidth = 1.6f;
                            p.strokeColor = cSoft;
                            p.BeginPath();
                            p.MoveTo(c + toC * (minDim * 0.06f));
                            p.LineTo(c + toC * (minDim * 0.22f));
                            p.Stroke();
                        }
                        // Razor horizontal slit-eye glint across left & right rims
                        float slitY = h * 0.50f;
                        float slitLen = w * (0.14f + 0.05f * t) * pulse;
                        p.lineWidth = 3.2f;
                        p.strokeColor = cWhite;
                        p.BeginPath();
                        p.MoveTo(new Vector2(w * 0.02f, slitY)); p.LineTo(new Vector2(w * 0.02f + slitLen, slitY));
                        p.MoveTo(new Vector2(w * 0.98f, slitY)); p.LineTo(new Vector2(w * 0.98f - slitLen, slitY));
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.SixLobeStarPillar:
                    {
                        // 6-lobed rounded star-pillar mandala + fluted violet/cyan nodal caps
                        float baseR = minDim * (0.37f + 0.02f * t);
                        p.lineWidth = 3.0f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        const int segs = 72;
                        for (int i = 0; i <= segs; i++)
                        {
                            float ang = (i / (float)segs) * Mathf.PI * 2f + TimeSec * 0.22f;
                            float lobe = Mathf.Cos(ang * 6f - TimeSec * 1.32f) * (minDim * 0.045f);
                            Vector2 pt = Polar(cx, cy, ang, baseR + lobe);
                            if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                        }
                        p.ClosePath();
                        p.Stroke();

                        for (int k = 0; k < 6; k++)
                        {
                            float ang = k * (Mathf.PI / 3f) + TimeSec * 0.22f;
                            Vector2 cap = Polar(cx, cy, ang, baseR + minDim * 0.052f);
                            p.fillColor = k % 2 == 0 ? c2 : c1;
                            p.BeginPath();
                            p.Arc(cap, 8f * pulse, 0f, 360f);
                            p.Fill();
                            DrawPolygonOutline(p, cap, 14f, 6, ang * Mathf.Rad2Deg, cWhite, 1.4f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.LivingAuroraCenser:
                    {
                        // Twin swinging golden censer arcs + undulating multi-band aurora ribbons top/bottom
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float swing = Mathf.Sin(TimeSec * 2.4f) * 14f;
                            Vector2 cen = new Vector2(side < 0 ? w * 0.11f + swing : w * 0.89f - swing, cy);
                            p.lineWidth = 2.6f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.Arc(cen, minDim * 0.06f, 0f, 360f);
                            p.Stroke();
                            DrawPolygonOutline(p, cen, minDim * 0.088f, 4, TimeSec * 28f * side, c2, 2.0f);
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(cen, 6.5f * pulse, 0f, 360f);
                            p.Fill();
                        }
                        for (int b = 0; b < 3; b++)
                        {
                            Color bc = b == 0 ? c1 : (b == 1 ? c2 : cWhite);
                            DrawSineRibbon(p, w, h * (0.07f + b * 0.028f), minDim * 0.022f, 2.0f + b * 0.4f, TimeSec * (1.2f + b * 0.3f), bc, 2.4f - b * 0.4f);
                            DrawSineRibbon(p, w, h * (0.93f - b * 0.028f), minDim * 0.020f, 2.3f + b * 0.3f, -TimeSec * (1.4f + b * 0.2f), bc, 2.2f - b * 0.4f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.IncandescentBrainPillar:
                    {
                        // Fluted neural-fold vertical pillar borders + blazing synaptic lightning arcs
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float px = side < 0 ? w * 0.10f : w * 0.90f;
                            p.lineWidth = 2.8f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            const int folds = 24;
                            for (int i = 0; i <= folds; i++)
                            {
                                float u = i / (float)folds;
                                float y = Mathf.Lerp(h * 0.06f, h * 0.94f, u);
                                float wave = Mathf.Sin(u * Mathf.PI * 10f + TimeSec * 4.2f) * (minDim * 0.026f);
                                if (i == 0) p.MoveTo(new Vector2(px + wave, y));
                                else p.LineTo(new Vector2(px + wave, y));
                            }
                            p.Stroke();
                        }
                        // Blazing synaptic corona ring arcs around center
                        for (int q = 0; q < 6; q++)
                        {
                            float sDeg = q * 60f + TimeSec * 24f;
                            p.lineWidth = q % 2 == 0 ? 3.2f : 2.0f;
                            p.strokeColor = q % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), minDim * (0.37f + 0.02f * pulse), sDeg, sDeg + 38f);
                            p.Stroke();
                        }
                        for (int s = 0; s < 4; s++)
                        {
                            float ang = s * (Mathf.PI * 0.5f) + 0.78f + TimeSec * 0.18f;
                            Vector2 p0 = Polar(cx, cy, ang, minDim * 0.36f);
                            Vector2 p1 = Polar(cx, cy, ang + 0.12f, minDim * 0.44f);
                            Vector2 p2 = Polar(cx, cy, ang - 0.06f, minDim * 0.50f);
                            p.lineWidth = 2.2f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(p0); p.LineTo(p1); p.LineTo(p2);
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.SolarCarnivoreSeed:
                    {
                        // Blooming serrated solar husk petals parting like a trap + incandescent pollen spikes
                        const int petals = 8;
                        for (int k = 0; k < petals; k++)
                        {
                            float ang = k * (Mathf.PI * 2f / petals) + TimeSec * 0.18f;
                            float spread = 0.18f * (1f - t * 0.35f);
                            Vector2 baseL = Polar(cx, cy, ang - spread, minDim * 0.48f);
                            Vector2 baseR = Polar(cx, cy, ang + spread, minDim * 0.48f);
                            Vector2 tip = Polar(cx, cy, ang, minDim * Mathf.Lerp(0.37f, 0.29f, t));
                            p.fillColor = new Color(c1.r, c1.g, c1.b, a * 0.14f);
                            p.BeginPath();
                            p.MoveTo(baseL); p.LineTo(tip); p.LineTo(baseR); p.ClosePath();
                            p.Fill();
                            p.lineWidth = 2.6f;
                            p.strokeColor = k % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(baseL); p.LineTo(tip); p.LineTo(baseR);
                            p.Stroke();
                            DrawDiamond(p, tip, 5.0f * pulse, cWhite, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.FrostFossilStalagmite:
                    {
                        // Faceted ice-fossil stalagmites rising from bottom/corners + rotating 6-point frost filigree
                        for (int i = 0; i < 7; i++)
                        {
                            float x = w * (0.09f + i * 0.136f);
                            float sh = minDim * (0.08f + (i % 3) * 0.032f + 0.03f * t);
                            float hw = 18f + (i % 2) * 8f;
                            p.fillColor = new Color(c1.r, c1.g, c1.b, a * 0.14f);
                            p.BeginPath();
                            p.MoveTo(new Vector2(x - hw, h));
                            p.LineTo(new Vector2(x, h - sh));
                            p.LineTo(new Vector2(x + hw, h));
                            p.ClosePath();
                            p.Fill();
                            p.lineWidth = 2.2f;
                            p.strokeColor = i % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(new Vector2(x - hw, h));
                            p.LineTo(new Vector2(x, h - sh));
                            p.LineTo(new Vector2(x + hw, h));
                            p.Stroke();
                        }
                        // Crisp 6-point crystalline frost ring rotating around viewport
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * 0.36f, 6, TimeSec * 16f, c1, 2.0f);
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * 0.36f, 6, TimeSec * 16f + 30f, c2, 1.6f);
                        for (int ray = 0; ray < 6; ray++)
                        {
                            float aRay = ray * (Mathf.PI / 3f) + TimeSec * 0.28f;
                            Vector2 tip = Polar(cx, cy, aRay, minDim * 0.44f);
                            Vector2 mid = Polar(cx, cy, aRay, minDim * 0.39f);
                            p.lineWidth = 1.8f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(Polar(cx, cy, aRay, minDim * 0.33f));
                            p.LineTo(tip);
                            p.MoveTo(mid); p.LineTo(mid + Polar(0f, 0f, aRay + 0.6f, 14f));
                            p.MoveTo(mid); p.LineTo(mid + Polar(0f, 0f, aRay - 0.6f, 14f));
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.IonicSaltLungBuoy:
                    {
                        // Buoyant breathing gill-lung double arcs left/right + sparkling ionic salt crystal rings
                        float inhale = Mathf.Sin(TimeSec * 3.8f) * (minDim * 0.022f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int gill = 0; gill < 3; gill++)
                            {
                                float rad = minDim * (0.31f + gill * 0.048f) + inhale;
                                float sDeg = side > 0 ? (-50f + gill * 8f) : (130f + gill * 8f);
                                float eDeg = side > 0 ? (50f - gill * 8f) : (230f - gill * 8f);
                                p.lineWidth = gill == 0 ? 3.2f : 2.0f;
                                p.strokeColor = gill % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, sDeg, eDeg);
                                p.Stroke();
                            }
                        }
                        // Expanding ionic salt sparkles along lower tide line
                        DrawSineRibbon(p, w, h * 0.88f, minDim * 0.018f, 3.2f, TimeSec * 2.8f, c1, 2.2f);
                        for (int b = 0; b < 10; b++)
                        {
                            float bx = w * (0.08f + b * 0.092f);
                            float by = h * Mathf.Repeat(0.86f - TimeSec * 0.24f - b * 0.13f, 0.72f) + h * 0.12f;
                            DrawDiamond(p, new Vector2(bx, by), 4.2f + (b % 2) * 2.0f, b % 2 == 0 ? cWhite : c1, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.BoneStormSail:
                    {
                        // Swept curved bone-mast storm sails left/right + jagged forked lightning bolts from upper rim
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float mastX = side < 0 ? w * 0.06f : w * 0.94f;
                            float billowX = mastX - side * (minDim * 0.16f + Mathf.Sin(TimeSec * 3.2f) * 14f);
                            for (int panel = 0; panel < 2; panel++)
                            {
                                p.lineWidth = panel == 0 ? 3.4f : 2.0f;
                                p.strokeColor = panel == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(new Vector2(mastX, h * (0.14f + panel * 0.06f)));
                                p.QuadraticCurveTo(new Vector2(billowX, cy), new Vector2(mastX, h * (0.86f - panel * 0.06f)));
                                p.Stroke();
                            }
                        }
                        // 3 jagged lightning bolts dropping from top horizon
                        float[] boltX = { w * 0.22f, cx, w * 0.78f };
                        for (int b = 0; b < 3; b++)
                        {
                            float jitter = Mathf.Sin(TimeSec * 28f + b * 2.1f) * 14f;
                            p.lineWidth = b == 1 ? 3.0f * pulse : 2.2f * pulse;
                            p.strokeColor = b == 1 ? c2 : cWhite;
                            p.BeginPath();
                            p.MoveTo(new Vector2(boltX[b], 0f));
                            p.LineTo(new Vector2(boltX[b] + jitter, h * 0.08f));
                            p.LineTo(new Vector2(boltX[b] - jitter * 0.7f, h * 0.15f));
                            p.LineTo(new Vector2(boltX[b] + jitter * 0.4f, h * (0.21f + 0.04f * t)));
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.LivingTurbineSiphon:
                    {
                        // Counter-rotating vortex turbine blade rings at perimeter corners + curling siphon streams
                        Vector2[] hubs =
                        {
                            new Vector2(w * 0.10f, h * 0.18f),
                            new Vector2(w * 0.90f, h * 0.18f),
                            new Vector2(w * 0.10f, h * 0.82f),
                            new Vector2(w * 0.90f, h * 0.82f)
                        };
                        for (int i = 0; i < 4; i++)
                        {
                            Vector2 hub = hubs[i];
                            float dir = (i % 2 == 0) ? 1f : -1f;
                            float hubR = minDim * 0.068f;
                            p.lineWidth = 2.0f;
                            p.strokeColor = i % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.Arc(hub, hubR, 0f, 360f);
                            p.Stroke();
                            for (int blade = 0; blade < 5; blade++)
                            {
                                float ba = blade * (Mathf.PI * 2f / 5f) + TimeSec * 2.6f * dir;
                                Vector2 tip = hub + Polar(0f, 0f, ba, hubR * 1.15f);
                                Vector2 ctrl = hub + Polar(0f, 0f, ba + dir * 0.5f, hubR * 0.65f);
                                p.lineWidth = 2.4f;
                                p.strokeColor = blade == 0 ? cWhite : (i % 2 == 0 ? c1 : c2);
                                p.BeginPath();
                                p.MoveTo(hub);
                                p.QuadraticCurveTo(ctrl, tip);
                                p.Stroke();
                            }
                        }
                        // Outer siphon containment ring arcs
                        p.lineWidth = 2.4f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.40f, TimeSec * 36f, TimeSec * 36f + 130f);
                        p.Stroke();
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.40f, TimeSec * 36f + 180f, TimeSec * 36f + 310f);
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.ElectroTideKeel:
                    {
                        // Twin hydrodynamic tide-keel arcs cutting from flanks + crackling electro-wave crest ribbons
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float baseX = side < 0 ? w * 0.03f : w * 0.97f;
                            float prowX = side < 0 ? w * (0.20f + 0.04f * t) : w * (0.80f - 0.04f * t);
                            p.lineWidth = 3.6f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.MoveTo(new Vector2(baseX, h * 0.18f));
                            p.QuadraticCurveTo(new Vector2(prowX, cy), new Vector2(baseX, h * 0.82f));
                            p.Stroke();
                            p.lineWidth = 2.0f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(new Vector2(baseX, h * 0.28f));
                            p.QuadraticCurveTo(new Vector2(prowX - side * 24f, cy), new Vector2(baseX, h * 0.72f));
                            p.Stroke();
                        }
                        // Crackling electro-wave crest ribbons top & bottom
                        DrawSineRibbon(p, w, h * 0.09f, minDim * 0.022f, 4.0f, TimeSec * 4.2f, c1, 2.4f);
                        DrawSineRibbon(p, w, h * 0.91f, minDim * 0.022f, 4.0f, -TimeSec * 4.2f, c2, 2.4f);
                        DrawSineRibbon(p, w, h * 0.12f, minDim * 0.012f, 6.2f, TimeSec * 6.5f, cWhite, 1.4f);
                        DrawSineRibbon(p, w, h * 0.88f, minDim * 0.012f, 6.2f, -TimeSec * 6.5f, cWhite, 1.4f);
                        break;
                    }
                }
            }

            private static Vector2 Polar(float cx, float cy, float radAngle, float radius)
            {
                return new Vector2(cx + Mathf.Cos(radAngle) * radius, cy + Mathf.Sin(radAngle) * radius);
            }

            private static Vector2 RotateVec(Vector2 v, float rad)
            {
                float c = Mathf.Cos(rad);
                float s = Mathf.Sin(rad);
                return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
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
                for (int i = 0; i <= sides; i++)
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

        private static readonly Dictionary<string, Texture2D> TexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private GameObject _docGo;
        private UIDocument _doc;
        private PanelSettings _ownedPanelSettings;
        private VisualElement _root;

        // Target lock 3-skill tactical card
        private VisualElement _targetWrap;
        private Image _targetPortraitImg;
        private Image _targetPortraitBezelImg;
        private Label _tierBadgeLbl;
        private Label _levelPillLbl;
        private Label _distPillLbl;
        private Label _targetNameLbl;
        private Label _wardTagLbl;
        private VisualElement _wardBg;
        private VisualElement _wardFill;
        private Label _wardValLbl;
        private VisualElement _hpFill;
        private Label _hpValLbl;
        private readonly SkillSlotWidgets[] _skillSlots = new SkillSlotWidgets[3];
        private string _renderedTargetSpeciesId = "";

        // Fullscreen telegraph canvas + rotating PNG sigil + castbar banner
        private PlanetaryThreatArchetypeCanvas _threatCanvas;
        private Image _sigilImg;
        private VisualElement _telegraphBanner;
        private VisualElement _telegraphIconWrap;
        private Image _telegraphIconImg;
        private Image _telegraphMiniPortraitImg;
        private Label _telegraphAlertTagLbl;
        private Label _telegraphSourceLbl;
        private Label _telegraphTitleLbl;
        private VisualElement _telegraphBarFill;
        private Label _telegraphHintLbl;
        private Label _telegraphEffectLbl;

        // Debuff pills row
        private VisualElement _debuffRow;
        private readonly List<DebuffPillWidgets> _debuffPool = new List<DebuffPillWidgets>(6);

        private float _sigilAngleDeg;
        private float _animClock;

        public bool IsMounted => _root != null && _docGo != null && _root.panel != null;

        public PlanetaryMonsterSkillUxOverlay()
        {
        }

        public void EnsureMounted(Transform parentOrNull = null)
        {
            if (_docGo != null && _root != null)
                return;

            Dispose();

            _docGo = new GameObject("PlanetaryMonsterSkillUx_UIDoc");
            if (parentOrNull != null && parentOrNull.GetComponentInParent<UIDocument>() == null)
                _docGo.transform.SetParent(parentOrNull, false);

            _docGo.SetActive(false);
            _doc = _docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _ownedPanelSettings = sharedPs != null
                ? UnityEngine.Object.Instantiate(sharedPs)
                : ScriptableObject.CreateInstance<PanelSettings>();
            if (_ownedPanelSettings.themeStyleSheet == null)
            {
                var defTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defTheme != null)
                    _ownedPanelSettings.themeStyleSheet = defTheme;
            }
            _ownedPanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _ownedPanelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _ownedPanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _ownedPanelSettings.match = 0.5f;
            _ownedPanelSettings.sortingOrder = 140; // Above uGUI HUD (100), below modals (200)
            _doc.panelSettings = _ownedPanelSettings;
            _docGo.SetActive(true);

            var hostRoot = _doc.rootVisualElement;
            if (hostRoot == null) return;
            hostRoot.pickingMode = PickingMode.Ignore;
            hostRoot.style.position = Position.Absolute;
            hostRoot.style.left = 0;
            hostRoot.style.right = 0;
            hostRoot.style.top = 0;
            hostRoot.style.bottom = 0;

            _root = new VisualElement { name = "PlanetaryMonsterSkillUxRoot", pickingMode = PickingMode.Ignore };
            _root.AddToClassList("pm-root");

            var sheet = Resources.Load<StyleSheet>("UI/PlanetaryMonsterSkillUx");
            if (sheet != null) _root.styleSheets.Add(sheet);

            BuildTelegraphStage();
            BuildTargetCard();
            BuildDebuffRow();

            hostRoot.Add(_root);
        }

        private void BuildTelegraphStage()
        {
            var stage = new VisualElement { pickingMode = PickingMode.Ignore };
            stage.AddToClassList("pm-telegraph-stage");

            _threatCanvas = new PlanetaryThreatArchetypeCanvas();
            stage.Add(_threatCanvas);

            _sigilImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
            _sigilImg.AddToClassList("pm-sigil-img");
            _sigilImg.style.display = DisplayStyle.None;
            stage.Add(_sigilImg);

            _telegraphBanner = new VisualElement { name = "PlanetaryMonsterTelegraphBanner", pickingMode = PickingMode.Ignore };
            _telegraphBanner.AddToClassList("pm-telegraph-banner");
            _telegraphBanner.style.display = DisplayStyle.None;

            var bg = new Image
            {
                pickingMode = PickingMode.Ignore,
                image = LoadTex(PlanetaryMonsterCatalog.FrameThreatCastBar),
                scaleMode = ScaleMode.StretchToFill
            };
            bg.AddToClassList("pm-telegraph-frame-bg");
            _telegraphBanner.Add(bg);

            var content = new VisualElement { pickingMode = PickingMode.Ignore };
            content.AddToClassList("pm-telegraph-content");

            _telegraphIconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            _telegraphIconWrap.AddToClassList("pm-telegraph-icon-wrap");
            _telegraphIconImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
            _telegraphIconImg.AddToClassList("pm-telegraph-icon-img");
            _telegraphIconWrap.Add(_telegraphIconImg);

            var miniWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            miniWrap.AddToClassList("pm-telegraph-portrait-mini");
            _telegraphMiniPortraitImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleAndCrop };
            _telegraphMiniPortraitImg.AddToClassList("pm-telegraph-portrait-mini-img");
            miniWrap.Add(_telegraphMiniPortraitImg);

            content.Add(_telegraphIconWrap);
            content.Add(miniWrap);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("pm-telegraph-info");

            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("pm-telegraph-kicker-row");
            _telegraphAlertTagLbl = new Label("AMEACA") { pickingMode = PickingMode.Ignore };
            _telegraphAlertTagLbl.AddToClassList("pm-telegraph-alert-tag");
            _telegraphSourceLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphSourceLbl.AddToClassList("pm-telegraph-source");
            kickerRow.Add(_telegraphAlertTagLbl);
            kickerRow.Add(_telegraphSourceLbl);

            _telegraphTitleLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphTitleLbl.AddToClassList("pm-telegraph-title");

            var barBg = new VisualElement { pickingMode = PickingMode.Ignore };
            barBg.AddToClassList("pm-telegraph-bar-bg");
            _telegraphBarFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _telegraphBarFill.AddToClassList("pm-telegraph-bar-fill");
            barBg.Add(_telegraphBarFill);

            var hintRow = new VisualElement { pickingMode = PickingMode.Ignore };
            hintRow.AddToClassList("pm-telegraph-hint-row");
            _telegraphHintLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphHintLbl.AddToClassList("pm-telegraph-hint");
            _telegraphEffectLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphEffectLbl.AddToClassList("pm-telegraph-effect-pill");
            hintRow.Add(_telegraphHintLbl);
            hintRow.Add(_telegraphEffectLbl);

            info.Add(kickerRow);
            info.Add(_telegraphTitleLbl);
            info.Add(barBg);
            info.Add(hintRow);
            content.Add(info);

            _telegraphBanner.Add(content);
            stage.Add(_telegraphBanner);
            _root.Add(stage);
        }

        private void BuildTargetCard()
        {
            _targetWrap = new VisualElement { name = "PlanetaryMonsterTargetWrap", pickingMode = PickingMode.Ignore };
            _targetWrap.AddToClassList("pm-target-wrap");
            _targetWrap.style.display = DisplayStyle.None;

            var card = new VisualElement { name = "PlanetaryMonsterTargetCard", pickingMode = PickingMode.Ignore };
            card.AddToClassList("pm-target-card");

            // Portrait sits underneath the tray's transparent circular cutout so the painted bezel clips cleanly.
            var portraitClip = new VisualElement { pickingMode = PickingMode.Ignore };
            portraitClip.AddToClassList("pm-target-portrait-clip");
            _targetPortraitImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleAndCrop };
            _targetPortraitImg.AddToClassList("pm-target-portrait-img");
            portraitClip.Add(_targetPortraitImg);
            card.Add(portraitClip);

            var bg = new Image
            {
                pickingMode = PickingMode.Ignore,
                image = LoadTex(PlanetaryMonsterCatalog.FrameTargetSkillsTray),
                scaleMode = ScaleMode.StretchToFill
            };
            bg.AddToClassList("pm-target-frame-bg");
            card.Add(bg);

            _targetPortraitBezelImg = new Image
            {
                pickingMode = PickingMode.Ignore,
                image = LoadTex(PlanetaryMonsterCatalog.FramePortraitBezel),
                scaleMode = ScaleMode.ScaleToFit
            };
            _targetPortraitBezelImg.AddToClassList("pm-target-portrait-bezel");
            card.Add(_targetPortraitBezelImg);

            var mid = new VisualElement { pickingMode = PickingMode.Ignore };
            mid.AddToClassList("pm-target-mid");

            var badgeRow = new VisualElement { pickingMode = PickingMode.Ignore };
            badgeRow.AddToClassList("pm-target-badge-row");
            _tierBadgeLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _tierBadgeLbl.AddToClassList("pm-tier-badge");
            _levelPillLbl = new Label("NV 1") { pickingMode = PickingMode.Ignore };
            _levelPillLbl.AddToClassList("pm-meta-pill");
            _distPillLbl = new Label("0 m") { pickingMode = PickingMode.Ignore };
            _distPillLbl.AddToClassList("pm-meta-pill");
            badgeRow.Add(_tierBadgeLbl);
            badgeRow.Add(_levelPillLbl);
            badgeRow.Add(_distPillLbl);

            _targetNameLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _targetNameLbl.AddToClassList("pm-target-name");

            // Ward / Defend Bar
            var wRow = new VisualElement { pickingMode = PickingMode.Ignore };
            wRow.AddToClassList("pm-bar-row");
            _wardTagLbl = new Label("WARD") { pickingMode = PickingMode.Ignore };
            _wardTagLbl.AddToClassList("pm-bar-tag");
            _wardBg = new VisualElement { pickingMode = PickingMode.Ignore };
            _wardBg.AddToClassList("pm-bar-bg");
            _wardFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _wardFill.AddToClassList("pm-bar-fill-ward");
            _wardValLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _wardValLbl.AddToClassList("pm-bar-value");
            _wardBg.Add(_wardFill);
            _wardBg.Add(_wardValLbl);
            wRow.Add(_wardTagLbl);
            wRow.Add(_wardBg);

            // HP Bar
            var hRow = new VisualElement { pickingMode = PickingMode.Ignore };
            hRow.AddToClassList("pm-bar-row");
            var hTag = new Label("HP") { pickingMode = PickingMode.Ignore };
            hTag.AddToClassList("pm-bar-tag");
            hTag.AddToClassList("pm-bar-tag--hp");
            var hBg = new VisualElement { pickingMode = PickingMode.Ignore };
            hBg.AddToClassList("pm-bar-bg");
            hBg.AddToClassList("pm-bar-bg--hp");
            _hpFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _hpFill.AddToClassList("pm-bar-fill-hp");
            _hpValLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _hpValLbl.AddToClassList("pm-bar-value");
            hBg.Add(_hpFill);
            hBg.Add(_hpValLbl);
            hRow.Add(hTag);
            hRow.Add(hBg);

            mid.Add(badgeRow);
            mid.Add(_targetNameLbl);
            mid.Add(wRow);
            mid.Add(hRow);
            card.Add(mid);

            // Live 3-Skill Icon Tray aligned over the 3 golden L-brackets in frame_pm_target_skills_tray.png
            float[] slotLefts = { 468f, 527.5f, 586.5f };
            for (int i = 0; i < 3; i++)
            {
                var slotWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                slotWrap.AddToClassList("pm-skill-slot");
                slotWrap.style.left = slotLefts[i];

                var iconBox = new VisualElement { pickingMode = PickingMode.Ignore };
                iconBox.AddToClassList("pm-skill-icon-box");

                var iconImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
                iconImg.AddToClassList("pm-skill-icon-img");
                iconBox.Add(iconImg);

                var curtain = new VisualElement { pickingMode = PickingMode.Ignore };
                curtain.AddToClassList("pm-skill-cd-curtain");
                iconBox.Add(curtain);

                var stateLbl = new Label("") { pickingMode = PickingMode.Ignore };
                stateLbl.AddToClassList("pm-skill-state-lbl");
                iconBox.Add(stateLbl);

                var castBg = new VisualElement { pickingMode = PickingMode.Ignore };
                castBg.AddToClassList("pm-skill-cast-bar-bg");
                var castFill = new VisualElement { pickingMode = PickingMode.Ignore };
                castFill.AddToClassList("pm-skill-cast-bar-fill");
                castBg.Add(castFill);
                iconBox.Add(castBg);

                slotWrap.Add(iconBox);

                Label ultBadge = null;
                if (i == 2)
                {
                    ultBadge = new Label("ULT") { pickingMode = PickingMode.Ignore };
                    ultBadge.AddToClassList("pm-skill-ult-badge");
                    slotWrap.Add(ultBadge);
                }

                var shortLbl = new Label("") { pickingMode = PickingMode.Ignore };
                shortLbl.AddToClassList("pm-skill-short-name");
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
            _debuffRow = new VisualElement { name = "PlanetaryMonsterDebuffRow", pickingMode = PickingMode.Ignore };
            _debuffRow.AddToClassList("pm-debuff-row");
            _debuffRow.style.display = DisplayStyle.None;
            _root.Add(_debuffRow);
        }

        private DebuffPillWidgets GetOrCreateDebuffPill(int index)
        {
            while (_debuffPool.Count <= index)
            {
                var pill = new VisualElement { pickingMode = PickingMode.Ignore };
                pill.AddToClassList("pm-debuff-pill");

                var icon = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
                icon.AddToClassList("pm-debuff-icon");
                pill.Add(icon);

                var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
                textCol.AddToClassList("pm-debuff-text-col");
                var nameLbl = new Label("") { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("pm-debuff-label");
                var timeLbl = new Label("") { pickingMode = PickingMode.Ignore };
                timeLbl.AddToClassList("pm-debuff-time");
                textCol.Add(nameLbl);
                textCol.Add(timeLbl);
                pill.Add(textCol);

                var tBg = new VisualElement { pickingMode = PickingMode.Ignore };
                tBg.AddToClassList("pm-debuff-timer-bg");
                var tFill = new VisualElement { pickingMode = PickingMode.Ignore };
                tFill.AddToClassList("pm-debuff-timer-fill");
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

        public void SetVisible(bool visible)
        {
            if (_root != null)
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void UpdateFrame(
            float dt,
            bool isPortuguese,
            in PlanetaryTargetCardData target,
            in PlanetaryTelegraphData telegraph,
            IReadOnlyList<PlanetaryDebuffPillData> activeDebuffs)
        {
            if (_root == null) return;
            float safeDt = Mathf.Max(0f, dt);
            _animClock += safeDt;

            bool showTarget = target.Visible && target.Species != null;
            SyncTargetCard(in target, showTarget, isPortuguese);
            SyncTelegraph(in telegraph, showTarget, isPortuguese, safeDt);
            SyncDebuffs(activeDebuffs, isPortuguese);
        }

        public void HideAll()
        {
            if (_targetWrap != null) _targetWrap.style.display = DisplayStyle.None;
            if (_telegraphBanner != null) _telegraphBanner.style.display = DisplayStyle.None;
            if (_sigilImg != null) _sigilImg.style.display = DisplayStyle.None;
            if (_debuffRow != null) _debuffRow.style.display = DisplayStyle.None;
            if (_threatCanvas != null)
            {
                _threatCanvas.Alpha = 0f;
                _threatCanvas.MarkDirtyRepaint();
            }
            for (int i = 0; i < _debuffPool.Count; i++)
                _debuffPool[i].Root.style.display = DisplayStyle.None;
        }

        private void SyncTargetCard(in PlanetaryTargetCardData data, bool show, bool isPt)
        {
            if (_targetWrap == null) return;
            _targetWrap.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            var def = data.Species;
            string speciesId = def.SpeciesId ?? "";
            Color pri = ParseHex(def.PrimaryHex, new Color(1.00f, 0.55f, 0.32f));
            Color sec = ParseHex(def.SecondaryHex, new Color(1.00f, 0.85f, 0.42f));

            if (!string.Equals(_renderedTargetSpeciesId, speciesId, StringComparison.OrdinalIgnoreCase))
            {
                _renderedTargetSpeciesId = speciesId;
                _targetPortraitImg.image = LoadTex(def.PortraitResourcePath);
                for (int i = 0; i < 3; i++)
                {
                    var sk = def.GetSkill(i);
                    string iconPath = sk != null && !string.IsNullOrEmpty(sk.IconResourcePath)
                        ? sk.IconResourcePath
                        : PlanetaryMonsterCatalog.GetSkillIconResourcePath(speciesId, i);
                    _skillSlots[i].IconImg.image = LoadTex(iconPath);
                }
            }

            var tier = def.ThreatTier;
            _tierBadgeLbl.text = PlanetaryMonsterCatalog.FormatThreatLabel(tier, isPt);
            _tierBadgeLbl.EnableInClassList("pm-tier-badge--elite", tier == PlanetaryMonsterThreatTier.Elite);
            _tierBadgeLbl.EnableInClassList("pm-tier-badge--apex", tier == PlanetaryMonsterThreatTier.Apex);
            if (tier == PlanetaryMonsterThreatTier.Normal)
                _tierBadgeLbl.style.backgroundColor = pri;
            else
                _tierBadgeLbl.style.backgroundColor = StyleKeyword.Null;

            _targetPortraitBezelImg.style.display = tier == PlanetaryMonsterThreatTier.Normal ? DisplayStyle.None : DisplayStyle.Flex;
            _targetPortraitBezelImg.tintColor = tier == PlanetaryMonsterThreatTier.Apex
                ? new Color(1.00f, 0.85f, 0.46f, 0.96f)
                : Color.Lerp(Color.white, pri, 0.35f);

            int level = Mathf.Max(1, data.Level > 0 ? data.Level : def.MinLevel);
            _levelPillLbl.text = isPt ? $"NV {level}" : $"LV {level}";
            _distPillLbl.text = $"{Mathf.Max(0f, data.DistanceMeters):0} m";

            string displayName = isPt ? def.NamePt : def.NameEn;
            _targetNameLbl.text = (string.IsNullOrEmpty(displayName) ? speciesId : displayName).ToUpperInvariant();

            float maxWard = data.MaxWard > 0.1f ? data.MaxWard : def.MaxWard;
            float wPct = maxWard > 0.1f ? Mathf.Clamp01(data.Ward / maxWard) : 0f;
            float maxHp = data.MaxHp > 0.1f ? data.MaxHp : def.MaxHp;
            float hPct = maxHp > 0.1f ? Mathf.Clamp01(data.Hp / maxHp) : 0f;

            _wardFill.style.width = Length.Percent(wPct * 100f);
            _wardBg.EnableInClassList("pm-bar-bg--defend", data.IsDefendingStance);
            _wardTagLbl.EnableInClassList("pm-bar-tag--defend", data.IsDefendingStance);
            _wardFill.EnableInClassList("pm-bar-fill-ward--defend", data.IsDefendingStance);
            _wardTagLbl.text = data.IsDefendingStance
                ? (isPt ? "DEF★" : "GRD★")
                : (isPt ? "WARD" : "WARD");

            if (data.IsDefendingStance)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(_animClock * 11f);
                _wardFill.style.backgroundColor = Color.Lerp(new Color(0.09f, 0.58f, 0.72f), new Color(0.84f, 0.58f, 0.08f), pulse);
                _wardValLbl.text = isPt
                    ? $"DEFESA · {FormatCompact(data.Ward)} / {FormatCompact(maxWard)}"
                    : $"GUARD · {FormatCompact(data.Ward)} / {FormatCompact(maxWard)}";
            }
            else
            {
                _wardFill.style.backgroundColor = Color.Lerp(new Color(0.11f, 0.56f, 0.68f), new Color(0.76f, 0.58f, 0.16f), 0.28f);
                _wardValLbl.text = $"{FormatCompact(data.Ward)} / {FormatCompact(maxWard)}";
            }

            _hpFill.style.width = Length.Percent(hPct * 100f);
            _hpFill.style.backgroundColor = Color.Lerp(new Color(0.92f, 0.20f, 0.34f), new Color(1.00f, 0.68f, 0.22f), 0.20f + 0.14f * (1f - hPct));
            _hpValLbl.text = $"{FormatCompact(data.Hp)} / {FormatCompact(maxHp)}";

            float[] cds = { data.Skill0Cooldown01, data.Skill1Cooldown01, data.Skill2Cooldown01 };
            bool[] readyFlags = { data.Skill0Ready, data.Skill1Ready, data.Skill2Ready };
            float castPulse = 0.5f + 0.5f * Mathf.Sin(_animClock * 14f);

            for (int i = 0; i < 3; i++)
            {
                var slot = _skillSlots[i];
                bool casting = data.ActiveCastSlotIndex == i;
                float cd01 = Mathf.Clamp01(cds[i]);
                bool onCd = !casting && (!readyFlags[i] && cd01 > 0.005f || cd01 > 0.02f);

                slot.SlotWrap.EnableInClassList("pm-skill-slot--casting", casting);
                slot.IconBox.EnableInClassList("pm-skill-icon-box--casting", casting);
                slot.IconBox.EnableInClassList("pm-skill-icon-box--cd", onCd);

                if (casting)
                {
                    slot.CdCurtain.style.height = Length.Percent(0f);
                    slot.StateLbl.text = "";
                    slot.CastBarBg.style.display = DisplayStyle.Flex;
                    slot.CastBarFill.style.width = Length.Percent(Mathf.Clamp01(data.ActiveCastProgress01) * 100f);
                    Color baseCast = i == 2 ? new Color(1.00f, 0.26f, 0.42f) : new Color(1.00f, 0.82f, 0.30f);
                    Color hiCast = Color.Lerp(baseCast, Color.white, castPulse * 0.45f);
                    slot.CastBarFill.style.backgroundColor = hiCast;
                    SetBorderColor(slot.IconBox, hiCast);
                }
                else if (onCd)
                {
                    slot.CdCurtain.style.height = Length.Percent(cd01 * 100f);
                    slot.StateLbl.text = $"{Mathf.RoundToInt(cd01 * 100f)}%";
                    slot.CastBarBg.style.display = DisplayStyle.None;
                    SetBorderColor(slot.IconBox, new Color(0.50f, 0.54f, 0.62f, 0.50f));
                }
                else
                {
                    slot.CdCurtain.style.height = Length.Percent(0f);
                    slot.StateLbl.text = "";
                    slot.CastBarBg.style.display = DisplayStyle.None;
                    SetBorderColor(slot.IconBox, i == 2 ? Color.Lerp(pri, sec, 0.45f) : pri);
                }

                var sk = def.GetSkill(i);
                string rawName = sk != null ? (isPt ? sk.NamePt : sk.NameEn) : $"S{i + 1}";
                slot.ShortNameLbl.text = CompactSkillLabel(rawName);
            }
        }

        private void SyncTelegraph(in PlanetaryTelegraphData tele, bool targetCardVisible, bool isPt, float dt)
        {
            if (!tele.Active || tele.Species == null || tele.Skill == null)
            {
                if (_telegraphBanner.style.display != DisplayStyle.None)
                {
                    _telegraphBanner.style.display = DisplayStyle.None;
                    _sigilImg.style.display = DisplayStyle.None;
                    _threatCanvas.Alpha = 0f;
                    _threatCanvas.MarkDirtyRepaint();
                }
                return;
            }

            var species = tele.Species;
            var skill = tele.Skill;
            Color pri = ParseHex(!string.IsNullOrEmpty(skill.PrimaryHex) ? skill.PrimaryHex : species.PrimaryHex, new Color(1.00f, 0.55f, 0.32f));
            Color sec = ParseHex(!string.IsNullOrEmpty(skill.SecondaryHex) ? skill.SecondaryHex : species.SecondaryHex, new Color(1.00f, 0.85f, 0.42f));

            float baseTop = targetCardVisible ? 238f : 64f;
            _telegraphBanner.style.display = DisplayStyle.Flex;
            _telegraphBanner.style.top = baseTop;
            _telegraphBanner.style.opacity = 1f;

            string iconPath = !string.IsNullOrEmpty(skill.IconResourcePath)
                ? skill.IconResourcePath
                : PlanetaryMonsterCatalog.GetSkillIconResourcePath(species.SpeciesId, skill.SlotIndex);
            _telegraphIconImg.image = LoadTex(iconPath);
            _telegraphMiniPortraitImg.image = LoadTex(species.PortraitResourcePath);
            SetBorderColor(_telegraphIconWrap, skill.IsUltimate ? new Color(1.00f, 0.32f, 0.46f) : pri);

            _telegraphAlertTagLbl.EnableInClassList("pm-telegraph-alert-tag--ult", skill.IsUltimate);
            _telegraphAlertTagLbl.text = skill.IsUltimate ? "ULTIMATE" : (isPt ? "AMEACA" : "INCOMING");

            string srcName = isPt ? species.NamePt : species.NameEn;
            _telegraphSourceLbl.text = $"{srcName} · {Mathf.Max(0f, tele.DistanceMeters):0} m";

            string skillName = isPt ? skill.NamePt : skill.NameEn;
            _telegraphTitleLbl.text = (skillName ?? "").ToUpperInvariant();

            float castPct = Mathf.Clamp01(tele.CastProgress01);
            _telegraphBarFill.style.width = Length.Percent(castPct * 100f);
            _telegraphBarFill.style.backgroundColor = skill.IsUltimate
                ? Color.Lerp(pri, new Color(1.00f, 0.24f, 0.40f), castPct)
                : Color.Lerp(pri, sec, castPct * 0.65f);

            string hint = isPt ? skill.CounterplayHintPt : skill.CounterplayHintEn;
            _telegraphHintLbl.text = string.IsNullOrEmpty(hint)
                ? (isPt ? "✦ Esquive lateralmente antes do impacto" : "✦ Strafe laterally before impact")
                : $"✦ {hint}";

            if (skill.StatusEffect != StatusEffectType.None)
            {
                _telegraphEffectLbl.style.display = DisplayStyle.Flex;
                _telegraphEffectLbl.text = PlanetaryMonsterCatalog.FormatStatusLabel(skill.StatusEffect, isPt);
            }
            else
            {
                _telegraphEffectLbl.style.display = DisplayStyle.None;
            }

            // Rotating PNG sigil in background stage
            string sigilPath = !string.IsNullOrEmpty(species.SigilResourcePath)
                ? species.SigilResourcePath
                : ResolveFallbackSigilPath(skill.UxArchetype);
            Texture2D sigilTex = LoadTex(sigilPath);
            if (sigilTex != null)
            {
                _sigilImg.style.display = DisplayStyle.Flex;
                _sigilImg.image = sigilTex;
                float spinSpeed = skill.IsUltimate ? 38f : 22f;
                _sigilAngleDeg = Mathf.Repeat(_sigilAngleDeg + dt * spinSpeed, 360f);
                _sigilImg.style.rotate = new Rotate(new Angle(_sigilAngleDeg, AngleUnit.Degree));
                float scale = Mathf.Lerp(0.86f, skill.IsUltimate ? 1.18f : 1.04f, castPct);
                _sigilImg.style.scale = new Scale(new Vector3(scale, scale, 1f));
                _sigilImg.style.opacity = skill.IsUltimate ? 0.38f : 0.26f;
                _sigilImg.tintColor = Color.Lerp(Color.white, pri, 0.38f);
            }
            else
            {
                _sigilImg.style.display = DisplayStyle.None;
            }

            // Fullscreen Painter2D archetype choreography
            _threatCanvas.Archetype = skill.UxArchetype;
            _threatCanvas.Primary = pri;
            _threatCanvas.Secondary = sec;
            _threatCanvas.CastProgress01 = castPct;
            _threatCanvas.Alpha = 1f;
            _threatCanvas.TimeSec = _animClock;
            _threatCanvas.IsUltimate = skill.IsUltimate;
            _threatCanvas.MarkDirtyRepaint();
        }

        private void SyncDebuffs(IReadOnlyList<PlanetaryDebuffPillData> debuffs, bool isPt)
        {
            if (_debuffRow == null) return;
            int count = debuffs != null ? debuffs.Count : 0;
            if (count <= 0)
            {
                _debuffRow.style.display = DisplayStyle.None;
                return;
            }

            _debuffRow.style.display = DisplayStyle.Flex;
            int renderCount = Mathf.Min(count, 6);
            for (int i = 0; i < renderCount; i++)
            {
                var d = debuffs[i];
                var pill = GetOrCreateDebuffPill(i);
                Color acc = ParseHex(d.PrimaryHex, new Color(1.00f, 0.34f, 0.48f));
                pill.Root.style.display = DisplayStyle.Flex;
                SetBorderColor(pill.Root, acc);
                pill.Icon.image = LoadTex(d.SkillIconResourcePath);
                pill.NameLbl.text = PlanetaryMonsterCatalog.FormatStatusLabel(d.Effect, isPt);
                pill.TimeLbl.text = $"{Mathf.Max(0f, d.RemainingSec):0.0}s";
                float frac = d.TotalDurationSec > 0.01f ? Mathf.Clamp01(d.RemainingSec / d.TotalDurationSec) : 0f;
                pill.TimerFill.style.width = Length.Percent(frac * 100f);
                pill.TimerFill.style.backgroundColor = acc;
            }

            for (int i = renderCount; i < _debuffPool.Count; i++)
                _debuffPool[i].Root.style.display = DisplayStyle.None;
        }

        private static string ResolveFallbackSigilPath(PlanetaryMonsterSkillUxArchetype archetype)
        {
            switch (archetype)
            {
                case PlanetaryMonsterSkillUxArchetype.MagmaCaldera:
                case PlanetaryMonsterSkillUxArchetype.OrchidHydra:
                case PlanetaryMonsterSkillUxArchetype.LotusCyclops:
                case PlanetaryMonsterSkillUxArchetype.CyclopsRibForge:
                case PlanetaryMonsterSkillUxArchetype.BipartiteRiftMaul:
                    return PlanetaryMonsterCatalog.SigilVolcanic;
                case PlanetaryMonsterSkillUxArchetype.CoralScythe:
                case PlanetaryMonsterSkillUxArchetype.AmberSpore:
                case PlanetaryMonsterSkillUxArchetype.ChimeraCoil:
                case PlanetaryMonsterSkillUxArchetype.SlagSpineDome:
                case PlanetaryMonsterSkillUxArchetype.MosaicHexShell:
                case PlanetaryMonsterSkillUxArchetype.PetalMawLunge:
                    return PlanetaryMonsterCatalog.SigilAmber;
                case PlanetaryMonsterSkillUxArchetype.OssuarySpear:
                case PlanetaryMonsterSkillUxArchetype.MothDustVeil:
                case PlanetaryMonsterSkillUxArchetype.TriMaskHex:
                case PlanetaryMonsterSkillUxArchetype.TumorBruteSpore:
                case PlanetaryMonsterSkillUxArchetype.BoneRidgeHowl:
                case PlanetaryMonsterSkillUxArchetype.CrackedBoneSpider:
                    return PlanetaryMonsterCatalog.SigilOssuary;
                case PlanetaryMonsterSkillUxArchetype.AmethystShell:
                case PlanetaryMonsterSkillUxArchetype.HiveHexSwarm:
                case PlanetaryMonsterSkillUxArchetype.QuartzGaze:
                case PlanetaryMonsterSkillUxArchetype.SaltObsidian:
                case PlanetaryMonsterSkillUxArchetype.CyanSpineSkitter:
                case PlanetaryMonsterSkillUxArchetype.GeodeChaliceBurst:
                case PlanetaryMonsterSkillUxArchetype.PrismBackQuake:
                case PlanetaryMonsterSkillUxArchetype.PlasmaCrownNova:
                    return PlanetaryMonsterCatalog.SigilCrystal;
                case PlanetaryMonsterSkillUxArchetype.ExoReactorTitan:
                case PlanetaryMonsterSkillUxArchetype.IronTardigradeRoll:
                    return PlanetaryMonsterCatalog.SigilBiomech;
                case PlanetaryMonsterSkillUxArchetype.MobiusGazeLoop:
                case PlanetaryMonsterSkillUxArchetype.AcousticDishPulse:
                case PlanetaryMonsterSkillUxArchetype.MultiOcularPsiWave:
                    return PlanetaryMonsterCatalog.SigilPsychic;
                case PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra:
                    return StrategicMiniBossCatalog.SigilHidraForja;
                case PlanetaryMonsterSkillUxArchetype.SilicaMirrorTripod:
                case PlanetaryMonsterSkillUxArchetype.OracleChaliceScale:
                case PlanetaryMonsterSkillUxArchetype.OcularLithPawn:
                case PlanetaryMonsterSkillUxArchetype.WhisperGlassBellows:
                    return PlanetaryMonsterCatalog.SigilMirage;
                case PlanetaryMonsterSkillUxArchetype.SporeTowerBladder:
                case PlanetaryMonsterSkillUxArchetype.WalkingHiveBasket:
                case PlanetaryMonsterSkillUxArchetype.InvertedRootBell:
                case PlanetaryMonsterSkillUxArchetype.PurifierArchGland:
                case PlanetaryMonsterSkillUxArchetype.RootLeechDredger:
                case PlanetaryMonsterSkillUxArchetype.BicephalicCorollaAltar:
                    return PlanetaryMonsterCatalog.SigilJungle;
                case PlanetaryMonsterSkillUxArchetype.VacuumBoneKeel:
                case PlanetaryMonsterSkillUxArchetype.AbyssalCoilSuction:
                case PlanetaryMonsterSkillUxArchetype.WalkingCathedralRib:
                case PlanetaryMonsterSkillUxArchetype.VacuumBarometerPod:
                case PlanetaryMonsterSkillUxArchetype.TricephalicRiftMaw:
                case PlanetaryMonsterSkillUxArchetype.ObsidianAnchorNode:
                case PlanetaryMonsterSkillUxArchetype.SixLobeStarPillar:
                    return PlanetaryMonsterCatalog.SigilRift;
                case PlanetaryMonsterSkillUxArchetype.LivingAuroraCenser:
                case PlanetaryMonsterSkillUxArchetype.IncandescentBrainPillar:
                case PlanetaryMonsterSkillUxArchetype.SolarCarnivoreSeed:
                case PlanetaryMonsterSkillUxArchetype.FrostFossilStalagmite:
                    return PlanetaryMonsterCatalog.SigilEclipse;
                case PlanetaryMonsterSkillUxArchetype.IonicSaltLungBuoy:
                case PlanetaryMonsterSkillUxArchetype.BoneStormSail:
                case PlanetaryMonsterSkillUxArchetype.LivingTurbineSiphon:
                case PlanetaryMonsterSkillUxArchetype.ElectroTideKeel:
                    return PlanetaryMonsterCatalog.SigilStorm;
                case PlanetaryMonsterSkillUxArchetype.CathedralMist:
                case PlanetaryMonsterSkillUxArchetype.PearlMedusa:
                case PlanetaryMonsterSkillUxArchetype.SixEyeSeraph:
                case PlanetaryMonsterSkillUxArchetype.ArchStriderGlare:
                case PlanetaryMonsterSkillUxArchetype.AbyssalBeaconFlare:
                default:
                    return PlanetaryMonsterCatalog.SigilMist;
            }
        }

        private static string CompactSkillLabel(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim();
            int spaceIdx = s.IndexOf(' ');
            if (s.Length <= 11 || spaceIdx < 0) return s;
            string first = s.Substring(0, spaceIdx);
            if (first.Length >= 4) return first;
            int second = s.IndexOf(' ', spaceIdx + 1);
            return second > 0 ? s.Substring(0, second) : s;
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
            if (TexCache.TryGetValue(resPath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resPath);
            TexCache[resPath] = tex;
            return tex;
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }

        public void Dispose()
        {
            if (_root != null)
            {
                _root.RemoveFromHierarchy();
                _root = null;
            }
            _debuffPool.Clear();
            _renderedTargetSpeciesId = "";

            if (_docGo != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_docGo);
                else UnityEngine.Object.DestroyImmediate(_docGo);
                _docGo = null;
            }
            _doc = null;

            if (_ownedPanelSettings != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_ownedPanelSettings);
                else UnityEngine.Object.DestroyImmediate(_ownedPanelSettings);
                _ownedPanelSettings = null;
            }
        }
    }
}
