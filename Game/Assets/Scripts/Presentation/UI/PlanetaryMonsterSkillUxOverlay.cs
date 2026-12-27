using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Camada AAA de UI-UX em tempo real para os 16 Monstros Planetários articulados (Mapas 3 e 4: Ferrum-IX e Nó-Zero):
    /// 1) Cartão Tático do Alvo Travado (topo-centro, top 52px, livre do ZoneBanner 5..43px) com moldura PNG real,
    ///    retrato circular, aro ornamental para Elite/Apex, barras de Ward/Defesa e HP, e 3 slots vivos de skills PNG.
    /// 2) Banner de Telemetria/Conjuração da Skill Inimiga + Sigilo PNG rotativo +
    ///    Canvas Painter2D em tela cheia personalizado para TODOS os 16 arquétipos de PlanetaryMonsterSkillUxArchetype.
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
                    return PlanetaryMonsterCatalog.SigilVolcanic;
                case PlanetaryMonsterSkillUxArchetype.CoralScythe:
                case PlanetaryMonsterSkillUxArchetype.AmberSpore:
                case PlanetaryMonsterSkillUxArchetype.ChimeraCoil:
                    return PlanetaryMonsterCatalog.SigilAmber;
                case PlanetaryMonsterSkillUxArchetype.OssuarySpear:
                case PlanetaryMonsterSkillUxArchetype.MothDustVeil:
                case PlanetaryMonsterSkillUxArchetype.TriMaskHex:
                    return PlanetaryMonsterCatalog.SigilOssuary;
                case PlanetaryMonsterSkillUxArchetype.AmethystShell:
                case PlanetaryMonsterSkillUxArchetype.HiveHexSwarm:
                case PlanetaryMonsterSkillUxArchetype.QuartzGaze:
                case PlanetaryMonsterSkillUxArchetype.SaltObsidian:
                    return PlanetaryMonsterCatalog.SigilCrystal;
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
