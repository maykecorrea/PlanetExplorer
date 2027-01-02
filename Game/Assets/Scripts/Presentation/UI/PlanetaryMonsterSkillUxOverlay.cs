using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Camada AAA de UI-UX em tempo real para os 60 Monstros Planetários articulados (Mapas 3–9) e 5 Mini-Bosses Estratégicos (Khar-Dûn Cenário A):
    /// 1) Cartão Tático do Alvo Travado (topo-centro, top 52px, livre do ZoneBanner 5..43px) com moldura PNG real,
    ///    retrato circular, aro ornamental para Elite/Apex/Mini-Boss, barras de Escudo/Defesa e HP, e 3 slots vivos de skills PNG
    ///    (ou grade tática compacta 2x3 para os 9 Guardiões Apex com 6 skills).
    /// 2) Banner de Telemetria/Conjuração da Skill Inimiga + Sigilo PNG rotativo +
    ///    Canvas Painter2D em tela cheia personalizado para TODOS os 65 arquétipos de PlanetaryMonsterSkillUxArchetype.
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
            public int ActiveCastSlotIndex; // -1 none, 0..5 casting
            public float ActiveCastProgress01;
            public int SkillCount; // 0 treated as legacy 3
            public float Skill0Cooldown01;
            public float Skill1Cooldown01;
            public float Skill2Cooldown01;
            public float Skill3Cooldown01;
            public float Skill4Cooldown01;
            public float Skill5Cooldown01;
            public bool Skill0Ready;
            public bool Skill1Ready;
            public bool Skill2Ready;
            public bool Skill3Ready;
            public bool Skill4Ready;
            public bool Skill5Ready;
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

            public void Detach()
            {
                generateVisualContent -= OnGenerateVisualContent;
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
                float wrappedTime = Mathf.Repeat(TimeSec, 3600f);
                float pulse = 0.86f + 0.14f * Mathf.Sin(wrappedTime * (IsUltimate ? 12.5f : 7.0f));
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
                        p.ClosePath();
                        p.Stroke();

                        for (int f = 0; f < 10; f++)
                        {
                            float ang = f * (Mathf.PI * 0.2f) + 0.15f;
                            Vector2 p0 = Polar(cx, cy, ang, minDim * 0.48f);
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
                            float rad = minDim * Mathf.Lerp(0.32f, 0.48f, lift);
                            Vector2 pt = Polar(cx, cy, ang, rad);
                            DrawDiamond(p, pt, 4.2f + (e % 2) * 2.0f, e % 3 == 0 ? cWhite : c2, true, 1.4f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CoralScythe:
                    {
                        // Twin mirrored sweeping curved scythe crescents slashing inward + coral thorn arcs
                        float sweep = Mathf.Lerp(0f, 18f, t);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int blade = 0; blade < 2; blade++)
                            {
                                float rad = minDim * (0.34f - blade * 0.045f - t * 0.04f);
                                float aStart = side > 0 ? (-62f + sweep + blade * 8f) : (118f + sweep + blade * 8f);
                                float aEnd = side > 0 ? (62f - sweep - blade * 8f) : (242f - sweep - blade * 8f);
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
                            float tailR = minDim * 0.48f;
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
                        float spearArc = Mathf.Repeat(-TimeSec * 20f, 360f);
                        p.lineWidth = 1.8f;
                        p.strokeColor = cSoft;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.30f, spearArc, spearArc + 290f);
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.MothDustVeil:
                    {
                        // Sweeping bilateral moth-wing scalloped arcs + drifting luminous pollen scales reactive to cast progress
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int lobe = 0; lobe < 3; lobe++)
                            {
                                float flap = (0.025f + 0.018f * t) * Mathf.Sin(TimeSec * (4.5f + 2.5f * t) + lobe * 0.9f);
                                float rad = minDim * (0.30f + lobe * 0.052f + 0.02f * t + flap);
                                float startDeg = side > 0 ? (-52f + lobe * 12f) : (128f - lobe * 12f);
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
                            float rad = minDim * (0.28f + (0.16f - 0.04f * t) * ((s * 29 % 11) / 11f));
                            Vector2 pt = Polar(cx, cy, ang, rad);
                            DrawDiamond(p, pt, (3.8f + (s % 3) * 1.4f) * (1f + 0.25f * t), s % 2 == 0 ? c1 : c2, true, 1.0f);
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
                            p.ClosePath();
                            p.Stroke();
                            float sporeStart = Mathf.Repeat(TimeSec * 25f + i * 40f, 360f);
                            p.BeginPath();
                            p.Arc(anchor, podR * (1.75f + 0.3f * t), sporeStart, sporeStart + 220f);
                            p.Stroke();

                            for (int f = -1; f <= 1; f++)
                            {
                                float rot = f * 0.42f;
                                Vector2 fDir = RotateVec(dir, rot);
                                Vector2 perp = new Vector2(-fDir.y, fDir.x);
                                Vector2 ctrl = anchor + fDir * (minDim * 0.14f) + perp * (Mathf.Sin(TimeSec * 3f + i + f) * (minDim * 0.017f));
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
                                p.ClosePath();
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
                                float rad = minDim * Mathf.Lerp(0.48f, 0.25f + (1f - t) * 0.05f, u);
                                Vector2 pt = Polar(cx, cy, ang, rad);
                                if (step == 0) p.MoveTo(pt); else p.LineTo(pt);
                            }
                            p.Stroke();

                            for (int seg = 2; seg <= 16; seg += 3)
                            {
                                float u = seg / 18f;
                                float ang = baseA + u * 2.15f;
                                float rad = minDim * Mathf.Lerp(0.48f, 0.25f + (1f - t) * 0.05f, u);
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
                        // Triad of wide-petaled orchid blooms positioned clear of top TargetCard & bottom DebuffRow + converging petal beams
                        float pRad = minDim * (0.052f + 0.012f * t);
                        float flankX = Mathf.Max(410f, minDim * 0.42f);
                        Vector2[] blooms =
                        {
                            new Vector2(cx - flankX, cy - minDim * 0.12f),
                            new Vector2(cx + flankX, cy - minDim * 0.12f),
                            new Vector2(cx, Mathf.Min(h - 300f - pRad * 1.35f, cy + minDim * 0.22f))
                        };
                        for (int b = 0; b < 3; b++)
                        {
                            Vector2 bloom = blooms[b];
                            float sway = Mathf.Sin(TimeSec * 1.1f + b) * 0.08f;
                            Vector2 toC = (new Vector2(cx, cy) - bloom).normalized;
                            float baseAng = Mathf.Atan2(toC.y, toC.x) + sway;
                            for (int pet = 0; pet < 5; pet++)
                            {
                                float pa = baseAng + pet * (Mathf.PI * 2f / 5f) + TimeSec * 0.6f;
                                Vector2 tip = bloom + Polar(0f, 0f, pa, pRad * 1.35f);
                                Vector2 side = new Vector2(-Mathf.Sin(pa), Mathf.Cos(pa)) * (pRad * 0.42f);
                                p.lineWidth = 2.0f;
                                p.strokeColor = pet % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.MoveTo(bloom);
                                p.QuadraticCurveTo(bloom + Polar(0f, 0f, pa, pRad * 0.7f) + side, tip);
                                p.QuadraticCurveTo(bloom + Polar(0f, 0f, pa, pRad * 0.7f) - side, bloom);
                                p.ClosePath();
                                p.Stroke();
                            }

                            Vector2 beamEnd = bloom + toC * (Vector2.Distance(bloom, new Vector2(cx, cy)) * 0.34f);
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
                        p.ClosePath();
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
                        // Snug pointy-top honeycomb clusters along left & right edges lighting progressively 0..10 through t=1.0
                        float hexR = minDim * 0.044f;
                        int totalLit = Mathf.FloorToInt(t * 10f);
                        int idx = 0;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int row = -2; row <= 2; row++)
                            {
                                float ox = side < 0 ? w * 0.09f : w * 0.91f;
                                float offsetCol = (Mathf.Abs(row) % 2) * (hexR * 0.866f) * -side;
                                Vector2 hc = new Vector2(ox + offsetCol, cy + row * hexR * 1.5f);
                                int order = (idx % 5) * 2 + (idx >= 5 ? 1 : 0);
                                bool lit = t > 0f && order < totalLit;
                                Color col = lit ? (idx % 2 == 0 ? c1 : c2) : cSoft;
                                DrawPolygonOutline(p, hc, hexR * 0.92f, 6, 30f, col, lit ? 2.6f : 1.3f);
                                if (lit)
                                    DrawDiamond(p, hc, 4.0f * pulse, cWhite, true, 1.0f);
                                idx++;
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CathedralMist:
                    {
                        // Gothic pointed stained-glass lancet arches left/right + mist sine ribbons reactive to cast progress
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float baseX = side < 0 ? w * 0.06f : w * 0.94f;
                            float peakX = baseX - side * minDim * (0.14f + 0.03f * t);
                            for (int arch = 0; arch < 2; arch++)
                            {
                                float spread = minDim * (0.28f - arch * 0.06f + 0.015f * t);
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
                        float botRibbonBase = Mathf.Min(h * 0.91f, h - 296f);
                        for (int band = 0; band < 2; band++)
                        {
                            Color bc = band == 0 ? c1 : c2;
                            float amp = minDim * (0.020f + 0.008f * t);
                            DrawSineRibbon(p, w, h * (0.045f + band * 0.028f), amp, 2.2f + band * 0.4f, TimeSec * 1.4f + band, bc, 2.2f);
                            DrawSineRibbon(p, w, botRibbonBase - band * (minDim * 0.028f), amp, 2.1f + band * 0.3f, -TimeSec * 1.3f + band, bc, 2.2f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.QuartzGaze:
                    {
                        // Refractive iris arcs + diagonal prism flare rays contracting softly with cast progress
                        for (int r = 0; r < 3; r++)
                        {
                            float rad = minDim * (0.28f + r * 0.045f + 0.025f * (1f - t));
                            float rot = Mathf.Repeat(TimeSec * (r % 2 == 0 ? 28f : -36f) + r * 50f, 360f);
                            p.lineWidth = r == 1 ? 2.6f : 1.8f;
                            p.strokeColor = r == 1 ? c2 : c1;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, rot, rot + 140f);
                            p.Stroke();
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, Mathf.Repeat(rot + 180f, 360f), Mathf.Repeat(rot + 180f, 360f) + 140f);
                            p.Stroke();
                        }
                        for (int ray = 0; ray < 8; ray++)
                        {
                            float ang = ray * (Mathf.PI * 0.25f) + 0.39f + TimeSec * 0.16f;
                            Vector2 p0 = Polar(cx, cy, ang, minDim * (0.31f - 0.02f * t));
                            Vector2 p1 = Polar(cx, cy, ang, minDim * (ray % 2 == 0 ? (0.47f - 0.02f * t) : 0.42f));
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
                            float halfW = minDim * (0.013f + (i % 2) * 0.007f);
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
                        // Flowing undulating pearl-strand tentacles + beads sampled directly on the quadratic Bezier curve
                        float bellGrow = 0.025f * t;
                        p.lineWidth = 2.8f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * (0.34f + bellGrow), 200f, 340f);
                        p.Stroke();
                        p.lineWidth = 1.8f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * (0.38f + bellGrow), 212f, 328f);
                        p.Stroke();

                        for (int s = 0; s < 6; s++)
                        {
                            float baseX = w * (s < 3 ? (0.08f + s * 0.06f) : (0.74f + (s - 3) * 0.06f));
                            float wave = Mathf.Sin(TimeSec * 2.8f + s * 1.1f) * (minDim * (0.026f + 0.010f * t));
                            Vector2 p0 = new Vector2(baseX, h * 0.14f);
                            Vector2 p1 = new Vector2(baseX + wave, h * 0.48f);
                            Vector2 p2 = new Vector2(baseX - wave * 0.7f, h * 0.86f);
                            p.lineWidth = 1.9f;
                            p.strokeColor = s % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(p0);
                            p.QuadraticCurveTo(p1, p2);
                            p.Stroke();

                            // Exact quadratic Bezier position B(u) keeps every pearl bead attached to its strand
                            float u = Mathf.Repeat(s * 0.19f + TimeSec * (0.20f + 0.10f * t), 1f);
                            float inv = 1f - u;
                            Vector2 orb = (inv * inv) * p0 + (2f * inv * u) * p1 + (u * u) * p2;
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(orb, (4.5f + 1.5f * t) * pulse, 0f, 360f);
                            p.ClosePath();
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
                            bool lit = t > 0f && (t * 3f) > i;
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
                                ArcDirection dir = span < 0f ? ArcDirection.CounterClockwise : ArcDirection.Clockwise;
                                p.lineWidth = 3.0f - wing * 0.45f;
                                p.strokeColor = wing % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, baseDeg, baseDeg + span, dir);
                                p.Stroke();
                            }
                        }

                        float haloR = minDim * 0.36f;
                        p.lineWidth = 1.6f;
                        p.strokeColor = cSoft;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), haloR, 0f, 360f);
                        p.ClosePath();
                        p.Stroke();

                        for (int eye = 0; eye < 6; eye++)
                        {
                            float ang = eye * (Mathf.PI / 3f) + TimeSec * 0.34f - Mathf.PI * 0.5f;
                            Vector2 ep = Polar(cx, cy, ang, haloR);
                            bool lit = t > 0f && (t * 6f) > eye;
                            Color ec = lit ? (eye % 2 == 0 ? c1 : c2) : cSoft;
                            DrawDiamond(p, ep, lit ? 10f * pulse : 7f, ec, false, lit ? 2.2f : 1.4f);
                            p.fillColor = lit ? cWhite : cSoft;
                            p.BeginPath();
                            p.Arc(ep, lit ? 3.5f : 2.2f, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.MawCrownDevourer:
                    {
                        // Closing circular ring of sharp teeth + 6 pulsing abyssal flank eyes anchored to minDim (ultrawide-safe)
                        float mawR = minDim * Mathf.Lerp(0.45f, 0.30f, t);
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
                        p.ClosePath();
                        p.Stroke();

                        // 6 pulsing abyssal eyes flanking maw ring relative to minDim (prevents 2560x1080 detachment)
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int e = 0; e < 3; e++)
                            {
                                float ex = cx + side * minDim * (0.50f + (e == 1 ? 0.045f : 0f));
                                float ey = cy + (e - 1) * minDim * 0.18f;
                                float er = minDim * (0.012f + 0.0046f * Mathf.Sin(TimeSec * 6.0f + e * 1.4f + side));
                                p.lineWidth = 2.2f;
                                p.strokeColor = c1;
                                p.BeginPath();
                                p.Arc(new Vector2(ex, ey), er, 0f, 360f);
                                p.ClosePath();
                                p.Stroke();
                                p.fillColor = c2;
                                p.BeginPath();
                                p.Arc(new Vector2(ex, ey), er * 0.42f, 0f, 360f);
                                p.ClosePath();
                                p.Fill();
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.TwinSkullOssuary:
                    {
                        // Twin opposing skeletal jaws closing inward symmetrically + radiating ivory ribcage arcs
                        float close = Mathf.Lerp(0f, 16f, t);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int rib = 0; rib < 4; rib++)
                            {
                                float rad = minDim * (0.30f + rib * 0.048f - t * 0.03f);
                                float sDeg = side > 0 ? (-56f + close + rib * 6f) : (124f + close + rib * 6f);
                                float eDeg = side > 0 ? (56f - close - rib * 6f) : (236f - close - rib * 6f);
                                p.lineWidth = rib == 0 ? 4.0f : 2.4f;
                                p.strokeColor = rib % 2 == 0 ? cWhite : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, sDeg, eDeg);
                                p.Stroke();
                            }
                            // Anchor skulls relative to minDim right beside outer rib ring (prevents 2560x1080 detachment)
                            Vector2 skullPt = new Vector2(cx + side * minDim * 0.50f, cy - minDim * 0.12f);
                            DrawDiamond(p, skullPt, 14f + 4f * t, c1, false, 2.6f);
                            p.fillColor = c2;
                            p.BeginPath();
                            p.Arc(skullPt + new Vector2(-4f, -2f), 3.2f, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                            p.BeginPath();
                            p.Arc(skullPt + new Vector2(4f, -2f), 3.2f, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CrimsonScorpionArchon:
                    {
                        // Twin mirrored crimson scythe arcs + flanking segmented stinger tails (clear of TargetCard)
                        float sweep = Mathf.Lerp(0f, 22f, t);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int b = 0; b < 2; b++)
                            {
                                float rad = minDim * (0.36f - b * 0.05f - t * 0.04f);
                                float sDeg = side > 0 ? (-70f + sweep) : (130f + sweep);
                                float eDeg = side > 0 ? (50f - sweep) : (250f - sweep);
                                p.lineWidth = b == 0 ? 4.2f : 2.2f;
                                p.strokeColor = b == 0 ? c1 : cWhite;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, sDeg, eDeg);
                                p.Stroke();
                            }

                            // Segmented stinger curve descending cleanly down left/right open flanks
                            float baseX = cx + side * Mathf.Max(396f, minDim * 0.37f);
                            float tipY = h * Mathf.Lerp(0.18f, 0.30f, t);
                            for (int s = 0; s < 5; s++)
                            {
                                float f0 = s / 4f;
                                Vector2 seg = new Vector2(
                                    baseX + Mathf.Sin(f0 * 2.2f + TimeSec * 2f) * 10f * side,
                                    h * 0.06f + f0 * (tipY - h * 0.06f));
                                DrawDiamond(p, seg, 6f + s * 1.4f, s == 4 ? cWhite : c1, true, 1.5f);
                            }
                        }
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
                                Vector2 pOut = Polar(cx, cy, ang + off, minDim * 0.48f);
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
                        // Radial volcanic spine vents (strictly inside viewport) + concentric amber slag containment rings
                        float innerR = minDim * (0.26f + 0.020f * pulse);
                        float midR = minDim * (0.31f + 0.025f * t);
                        float innerDeg = Mathf.Repeat(TimeSec * 16f, 360f);
                        float midDeg = Mathf.Repeat(-TimeSec * 22f, 360f);
                        p.lineWidth = 3.2f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), innerR, innerDeg, innerDeg + 150f);
                        p.Stroke();
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), innerR, Mathf.Repeat(innerDeg + 180f, 360f), Mathf.Repeat(innerDeg + 180f, 360f) + 150f);
                        p.Stroke();

                        p.lineWidth = 2.0f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), midR, midDeg, midDeg + 280f);
                        p.Stroke();

                        const int spines = 12;
                        for (int i = 0; i < spines; i++)
                        {
                            float ang = i * (Mathf.PI * 2f / spines) + TimeSec * 0.14f;
                            float ventPulse = 0.015f * Mathf.Sin(TimeSec * 6.5f + i * 1.1f);
                            float baseR = minDim * 0.27f;
                            float tipR = minDim * (0.37f + (i % 2 == 0 ? 0.04f : 0f) + 0.025f * t + ventPulse);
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
                            Vector2 ember = Polar(cx, cy, ang, Mathf.Lerp(tipR, minDim * 0.485f, slagLift));
                            DrawDiamond(p, ember, 3.8f + (i % 2) * 1.6f, i % 3 == 0 ? cWhite : c2, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.CyclopsRibForge:
                    {
                        // Heavy furnace ribcage arcs closing inward symmetrically + visible scarlet cyclops iris in lower pocket
                        float close = Mathf.Lerp(0f, 14f, t);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int rib = 0; rib < 5; rib++)
                            {
                                float rad = minDim * (0.30f + rib * 0.042f - t * 0.025f);
                                float sDeg = side > 0 ? (-50f + close + rib * 5f) : (116f + close + rib * 4f);
                                float eDeg = side > 0 ? (64f - close - rib * 4f) : (230f - close - rib * 5f);
                                p.lineWidth = rib == 0 ? 4.4f : (rib % 2 == 0 ? 3.2f : 2.2f);
                                p.strokeColor = rib % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(cx, cy), rad, sDeg, eDeg);
                                p.Stroke();

                                float rivetAng = (side > 0 ? 0.18f : Mathf.PI - 0.18f) + side * (rib - 2) * 0.12f;
                                Vector2 rivet = Polar(cx, cy, rivetAng, rad);
                                p.fillColor = cWhite;
                                p.BeginPath();
                                p.Arc(rivet, 3.0f, 0f, 360f);
                                p.ClosePath();
                                p.Fill();
                            }
                        }

                        // Scarlet cyclops iris positioned in visible safe pocket below center and above DebuffRow
                        Vector2 eyeC = new Vector2(cx, Mathf.Min(h - 332f, cy + minDim * 0.19f));
                        float eyeW = minDim * 0.082f;
                        float eyeH = minDim * (0.036f + 0.010f * pulse);
                        p.lineWidth = 3.0f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.MoveTo(eyeC + new Vector2(-eyeW, 0f));
                        p.QuadraticCurveTo(eyeC + new Vector2(0f, -eyeH * 1.45f), eyeC + new Vector2(eyeW, 0f));
                        p.QuadraticCurveTo(eyeC + new Vector2(0f, eyeH * 1.45f), eyeC + new Vector2(-eyeW, 0f));
                        p.ClosePath();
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
                        p.ClosePath();
                        p.Stroke();
                        p.fillColor = c1;
                        p.BeginPath();
                        p.Arc(irisC, irisR * 0.56f, 0f, 360f);
                        p.ClosePath();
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
                                p.ClosePath();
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
                        p.ClosePath();
                        p.Stroke();
                        p.lineWidth = 1.9f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), outerT, 0f, 360f);
                        p.ClosePath();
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
                        // Tessellated interlocking hex mosaic ring + packed flat-top corner honeycomb clusters
                        float orbitR = minDim * 0.36f;
                        float tileR = minDim * 0.048f;
                        int litCount = Mathf.RoundToInt(t * 12f);
                        for (int i = 0; i < 12; i++)
                        {
                            float ang = i * (Mathf.PI * 2f / 12f) + TimeSec * 0.16f;
                            Vector2 hc = Polar(cx, cy, ang, orbitR);
                            bool lit = t > 0f && i < litCount;
                            Color outerCol = lit ? (i % 2 == 0 ? c1 : c2) : cSoft;
                            DrawPolygonOutline(p, hc, tileR * 0.94f, 6, ang * Mathf.Rad2Deg, outerCol, lit ? 2.6f : 1.4f);
                            DrawPolygonOutline(p, hc, tileR * 0.54f, 6, ang * Mathf.Rad2Deg + 30f, lit ? cWhite : cSoft, lit ? 1.5f : 1.0f);
                        }

                        // Packed flat-top corner mosaic hex clusters (2 interlocking columns per side)
                        float sideR = minDim * 0.036f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float ox = side < 0 ? w * 0.075f : w * 0.925f;
                            for (int col = 0; col < 2; col++)
                            {
                                float colX = ox - side * (col * sideR * 1.5f);
                                int rowMax = col == 0 ? 2 : 1;
                                for (int row = -rowMax; row <= rowMax; row++)
                                {
                                    float rowY = cy + (row + (col == 1 ? 0.5f : 0f)) * sideR * 1.732f;
                                    bool glow = Mathf.Sin(TimeSec * 4.5f + row * 0.9f + col * 1.1f + side) > 0.15f;
                                    DrawPolygonOutline(p, new Vector2(colX, rowY), sideR * 0.90f, 6, 0f, glow ? c2 : c1, glow ? 2.3f : 1.5f);
                                }
                            }
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.TumorBruteSpore:
                    {
                        // Asymmetric pulsing rose-violet spore clusters along both flanks connected by continuous tendril chains
                        float[] normX = { 0.11f, 0.16f, 0.24f, 0.88f, 0.86f, 0.82f, 0.76f };
                        float[] normY = { 0.24f, 0.68f, 0.83f, 0.22f, 0.44f, 0.64f, 0.82f };
                        float[] baseRad = { 0.052f, 0.044f, 0.036f, 0.056f, 0.046f, 0.042f, 0.038f };

                        // Organic veins connecting left chain (0-1-2) and right chain (3-4-5-6) with zero orphaned nodes
                        int[,] edges = { { 0, 1 }, { 1, 2 }, { 3, 4 }, { 4, 5 }, { 5, 6 } };
                        for (int e = 0; e < edges.GetLength(0); e++)
                        {
                            Vector2 pA = new Vector2(w * normX[edges[e, 0]], h * normY[edges[e, 0]]);
                            Vector2 pB = new Vector2(w * normX[edges[e, 1]], h * normY[edges[e, 1]]);
                            Vector2 mid = (pA + pB) * 0.5f + new Vector2(Mathf.Sin(TimeSec * 2.5f + e) * 18f, Mathf.Cos(TimeSec * 2.2f + e) * 18f);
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
                            p.ClosePath();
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
                                p.ClosePath();
                                p.Stroke();
                                p.fillColor = c2;
                                p.BeginPath();
                                p.Arc(sp, sr * 0.42f, 0f, 360f);
                                p.ClosePath();
                                p.Fill();
                            }

                            // Drifting spore bead toward player flank
                            Vector2 toCenter = (new Vector2(cx, cy) - nc).normalized;
                            float drift = Mathf.Repeat(TimeSec * 0.42f + i * 0.21f, 1f);
                            Vector2 sporePt = nc + toCenter * (minDim * 0.11f * drift);
                            p.fillColor = i % 2 == 0 ? cWhite : c1;
                            p.BeginPath();
                            p.Arc(sporePt, 3.2f * (1f - drift * 0.5f), 0f, 360f);
                            p.ClosePath();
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
                        // Fractured bone sphere outline + 8 jagged radial cracks (clamped inside viewport) + crimson web threads
                        float shellR = minDim * (0.32f - 0.02f * t);
                        DrawPolygonOutline(p, new Vector2(cx, cy), shellR, 16, TimeSec * 6f, c2, 2.4f);

                        // Concentric web thread octagons tightening with t
                        for (int wRing = 0; wRing < 2; wRing++)
                        {
                            float wr = minDim * (0.37f + wRing * 0.055f - 0.02f * t);
                            DrawPolygonOutline(p, new Vector2(cx, cy), wr, 8, 22.5f, wRing == 0 ? c1 : cSoft, wRing == 0 ? 1.8f : 1.3f);
                        }

                        // 8 jagged bone cracks + radial crimson silk anchor lines
                        for (int i = 0; i < 8; i++)
                        {
                            float ang = i * (Mathf.PI * 0.25f) + 0.19f;
                            Vector2 p0 = Polar(cx, cy, ang, minDim * 0.475f);
                            Vector2 p1 = Polar(cx, cy, ang + 0.06f, minDim * 0.405f);
                            Vector2 p2 = Polar(cx, cy, ang - 0.07f, minDim * 0.35f);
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
                            p.ClosePath();
                            p.Fill();
                            p.BeginPath();
                            p.Arc(p3, 2.8f, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.PetalMawLunge:
                    {
                        // 4 rounded lamprey maw petals closing inward with serrated triangular teeth
                        float snap = Mathf.Lerp(0.0f, 1.0f, t);
                        float petalDist = minDim * Mathf.Lerp(0.41f, 0.29f, snap);
                        float jawSpan = Mathf.Lerp(0.56f, 0.38f, snap);
                        for (int i = 0; i < 4; i++)
                        {
                            float baseAng = i * (Mathf.PI * 0.5f) + Mathf.PI * 0.25f + Mathf.Sin(TimeSec * 3.5f) * 0.03f;
                            Vector2 leftLip = Polar(cx, cy, baseAng - jawSpan, minDim * 0.47f);
                            Vector2 rightLip = Polar(cx, cy, baseAng + jawSpan, minDim * 0.47f);
                            Vector2 apex = Polar(cx, cy, baseAng, petalDist);
                            // Separate lateral shoulder control points create smooth rounded petals instead of a pinched cusp
                            float ctrlR = Mathf.Lerp(minDim * 0.47f, petalDist, 0.62f);
                            Vector2 ctrlL = Polar(cx, cy, baseAng - jawSpan * 0.52f, ctrlR);
                            Vector2 ctrlRgt = Polar(cx, cy, baseAng + jawSpan * 0.52f, ctrlR);

                            p.lineWidth = 3.8f;
                            p.strokeColor = i % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(leftLip);
                            p.QuadraticCurveTo(ctrlL, apex);
                            p.QuadraticCurveTo(ctrlRgt, rightLip);
                            p.Stroke();

                            // Serrated inner teeth lining the snapping petal rim
                            for (int tooth = -2; tooth <= 2; tooth++)
                            {
                                float ta = baseAng + tooth * (jawSpan * 0.34f);
                                float tBaseR = minDim * Mathf.Lerp(0.44f, 0.34f, snap) + Mathf.Abs(tooth) * (minDim * 0.011f);
                                Vector2 tL = Polar(cx, cy, ta - 0.055f, tBaseR);
                                Vector2 tR = Polar(cx, cy, ta + 0.055f, tBaseR);
                                Vector2 tTip = Polar(cx, cy, ta, tBaseR - minDim * (0.017f + (tooth == 0 ? 0.007f : 0f)));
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
                        // Pressurized segmented steel ring rolling + twin flanking antenna electric arc sparks (clear of TargetCard)
                        float ringR = minDim * (0.34f - 0.025f * t);
                        float rotDeg = Mathf.Repeat(TimeSec * 0.55f * Mathf.Rad2Deg, 360f);
                        const int segs = 10;
                        for (int i = 0; i < segs; i++)
                        {
                            float aStart = Mathf.Repeat((i * (360f / segs)) + rotDeg + 4f, 360f);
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
                        p.ClosePath();
                        p.Stroke();

                        // Twin flanking electrodes + vertical crackling arc sparks clear of top-center cards
                        float antFlankX = Mathf.Max(400f, minDim * 0.40f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector2 upperTip = new Vector2(cx + side * antFlankX, h * 0.14f);
                            Vector2 lowerTip = new Vector2(cx + side * (antFlankX + minDim * 0.04f), h * 0.40f);
                            Vector2 basePt = new Vector2(cx + side * (antFlankX + minDim * 0.09f), h * 0.04f);
                            p.lineWidth = 3.2f;
                            p.strokeColor = c2;
                            p.BeginPath();
                            p.MoveTo(basePt);
                            p.LineTo(upperTip);
                            p.Stroke();
                            p.fillColor = c1;
                            p.BeginPath();
                            p.Arc(upperTip, 6.5f * pulse, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                            p.BeginPath();
                            p.Arc(lowerTip, 5.5f * pulse, 0f, 360f);
                            p.ClosePath();
                            p.Fill();

                            p.lineWidth = 2.6f * pulse;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            const int bolts = 8;
                            for (int b = 0; b <= bolts; b++)
                            {
                                float u = b / (float)bolts;
                                Vector2 pt = Vector2.Lerp(upperTip, lowerTip, u);
                                if (b > 0 && b < bolts)
                                    pt.x += Mathf.Sin(TimeSec * 28f + b * 2.7f + side) * (10f + 10f * t);
                                if (b == 0) p.MoveTo(pt); else p.LineTo(pt);
                            }
                            p.Stroke();
                        }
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

                            // Anchor fang bases directly onto inner jaw=0 arc (0.31*minDim) so fangs never float detached
                            for (int fang = -2; fang <= 2; fang++)
                            {
                                float ang = (side < 0 ? Mathf.PI : 0f) + fang * 0.34f;
                                Vector2 fBaseL = Polar(cx, cy, ang - 0.08f, minDim * 0.31f);
                                Vector2 fBaseR = Polar(cx, cy, ang + 0.08f, minDim * 0.31f);
                                Vector2 fTip = Polar(cx, cy, ang, minDim * Mathf.Lerp(0.25f, 0.21f, t));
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
                        // Sweeping segmented carapace chevrons along flanks + twin flanking arcs of 3 glowing cyan eyes (clear of TargetCard)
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
                                p.MoveTo(new Vector2(outerX, y - 17f));
                                p.LineTo(new Vector2(innerX, y + skew));
                                p.LineTo(new Vector2(outerX, y + 17f));
                                p.Stroke();
                            }
                        }

                        // 6 glowing cyan trilobite eyes split 3 left / 3 right outside TargetCard & TelegraphBanner
                        float eyeFlankX = Mathf.Max(396f, minDim * 0.38f);
                        for (int e = 0; e < 6; e++)
                        {
                            int side = e < 3 ? -1 : 1;
                            int k = e % 3;
                            float curveOut = (k == 1 ? 18f : 0f) * side;
                            Vector2 ep = new Vector2(cx + side * eyeFlankX + curveOut, h * (0.22f + k * 0.085f));
                            bool lit = t > 0f && (t * 6f) > e;
                            p.lineWidth = lit ? 2.4f : 1.4f;
                            p.strokeColor = lit ? c1 : cSoft;
                            p.BeginPath();
                            p.Arc(ep, lit ? 10.5f * pulse : 8f, 0f, 360f);
                            p.ClosePath();
                            p.Stroke();
                            p.fillColor = lit ? cWhite : cSoft;
                            p.BeginPath();
                            p.Arc(ep, lit ? 4.5f : 2.5f, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.GeodeChaliceBurst:
                    {
                        // Unified crystal chalice crown lifted above BottomHUD (y < h - 270f) with shards rooted directly onto the outer rim
                        float tiltDeg = -10f + Mathf.Sin(TimeSec * 1.4f) * 3f;
                        float innerCupR = minDim * 0.20f;
                        float outerCupR = minDim * 0.23f;
                        float maxTipR = minDim * 0.311f;
                        float cupY = Mathf.Min(cy - minDim * 0.11f, h - 270f - 16f - maxTipR);
                        float arcStart = 20f + tiltDeg;
                        float arcEnd = 160f + tiltDeg;

                        p.lineWidth = 3.2f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cupY), innerCupR, arcStart, arcEnd);
                        p.Stroke();
                        p.lineWidth = 2.0f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cupY), outerCupR, arcStart + 6f, arcEnd - 6f);
                        p.Stroke();

                        // 10 amethyst crystal shards sprouting directly from the chalice outer rim (no disconnected gap, max y < h - 270f)
                        for (int s = 0; s < 10; s++)
                        {
                            float angDeg = Mathf.Lerp(arcStart + 8f, arcEnd - 8f, s / 9f);
                            float ang = angDeg * Mathf.Deg2Rad;
                            float bR = outerCupR;
                            float tipR = minDim * (0.265f + (s % 2 == 0 ? 0.028f : 0.012f) + 0.018f * t);
                            Vector2 bL = Polar(cx, cupY, ang - 0.048f, bR);
                            Vector2 bRgt = Polar(cx, cupY, ang + 0.048f, bR);
                            Vector2 tip = Polar(cx, cupY, ang, tipR);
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
                            p.MoveTo(Polar(cx, cupY, ang, bR));
                            p.LineTo(tip);
                            p.Stroke();
                        }

                        // Floating geode flecks orbiting the lifted chalice safely inside viewport and above BottomHUD
                        for (int f = 0; f < 8; f++)
                        {
                            float ang = f * (Mathf.PI * 2f / 8f) + TimeSec * 0.25f;
                            DrawDiamond(p, Polar(cx, cupY, ang, minDim * (0.275f + 0.025f * Mathf.Sin(TimeSec * 3f + f))), 4.8f, f % 2 == 0 ? c2 : cWhite, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.MobiusGazeLoop:
                    {
                        // Outer figure-8 Mobius infinity ribbon (clipped around clear central safe circle) + twin flanking glacial eyes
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

                        // Orbiting Mobius marker diamonds
                        for (int m = 0; m < 4; m++)
                        {
                            float u = TimeSec * 0.9f + m * (Mathf.PI * 0.5f);
                            Vector2 pt = new Vector2(cx + Mathf.Sin(u) * rx, cy + Mathf.Sin(u * 2f) * ry);
                            if (Vector2.Distance(pt, new Vector2(cx, cy)) >= safeR)
                                DrawDiamond(p, pt, 5.5f * pulse, m % 2 == 0 ? cWhite : c2, true, 1.0f);
                        }

                        // Twin piercing glacial eyes seated cleanly inside the open left & right infinity lobes
                        float eyeW = minDim * 0.036f;
                        float eyeH = minDim * 0.022f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector2 eyeC = new Vector2(cx + side * rx * 0.68f, cy);
                            p.lineWidth = 2.6f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(eyeC + new Vector2(-eyeW, 0f));
                            p.QuadraticCurveTo(eyeC + new Vector2(0f, -eyeH * 1.15f), eyeC + new Vector2(eyeW, 0f));
                            p.QuadraticCurveTo(eyeC + new Vector2(0f, eyeH * 1.15f), eyeC + new Vector2(-eyeW, 0f));
                            p.ClosePath();
                            p.Stroke();
                            p.lineWidth = 2.0f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.Arc(eyeC, eyeH * 0.58f * pulse, 0f, 360f);
                            p.ClosePath();
                            p.Stroke();
                            DrawDiamond(p, eyeC, eyeH * 0.28f, cWhite, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.ArchStriderGlare:
                    {
                        // Tall vaulted gothic arch silhouette + twin flanking violet glare lenses clear of TargetCard/Telegraph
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

                        // Twin flanking glare lenses + sweeping diagonal beams along outer flanks
                        float lensFlankX = Mathf.Max(392f, minDim * 0.37f);
                        float lensY = Mathf.Max(266f, cy - minDim * 0.14f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector2 lens = new Vector2(cx + side * lensFlankX, lensY);
                            p.lineWidth = 2.6f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.Arc(lens, 20f * pulse, 0f, 360f);
                            p.ClosePath();
                            p.Stroke();
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(lens, 7.5f, 0f, 360f);
                            p.ClosePath();
                            p.Fill();

                            float sway = Mathf.Sin(TimeSec * 2.2f) * 28f * side;
                            Vector2 edgeEnd = new Vector2(cx + side * w * 0.44f + sway, Mathf.Min(h * 0.88f, h - 294f));
                            p.lineWidth = 3.2f * pulse;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.MoveTo(lens + new Vector2(side * 12f, 16f));
                            p.LineTo(edgeEnd);
                            p.Stroke();
                            p.lineWidth = 1.4f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(lens + new Vector2(side * 12f, 16f));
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
                                float rad = minDim * Mathf.Lerp(0.30f, 0.47f, u);
                                float ripple = Mathf.Sin(u * 9f - TimeSec * 6.5f + i * 1.1f) * 0.045f;
                                Vector2 pt = Polar(cx, cy, baseAng + ripple, rad);
                                if (k == 0) p.MoveTo(pt); else p.LineTo(pt);
                            }
                            p.Stroke();

                            Vector2 bead = Polar(cx, cy, baseAng, minDim * Mathf.Lerp(0.30f, 0.47f, wave));
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(bead, 3.8f * pulse, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.AbyssalBeaconFlare:
                    {
                        // Twin flanking lighthouse beacon domes emitting feathered sweeping fan beams + stacked depth rings above bottom HUD
                        float sweep = Mathf.Sin(TimeSec * 1.7f) * 0.14f;
                        float domeFlankX = Mathf.Max(400f, minDim * 0.38f);
                        float domeY = h * 0.16f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector2 dome = new Vector2(cx + side * domeFlankX, domeY);
                            p.lineWidth = 2.8f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.Arc(dome, minDim * 0.042f, 180f, 360f);
                            p.Stroke();
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(dome, 8f * pulse, 0f, 360f);
                            p.ClosePath();
                            p.Fill();

                            // Feathered multi-slice fan beam fading smoothly down distance so no hard polygon edge cuts mid-screen
                            float ang = (side > 0 ? 1.18f : Mathf.PI - 1.18f) + sweep * side;
                            for (int slice = 0; slice < 4; slice++)
                            {
                                float len = minDim * (0.20f + slice * 0.11f);
                                float spread = 0.09f + slice * 0.015f;
                                float sliceAlpha = a * (0.075f - slice * 0.016f);
                                Vector2 edgeA = dome + Polar(0f, 0f, ang - spread, len);
                                Vector2 edgeB = dome + Polar(0f, 0f, ang + spread, len);
                                p.fillColor = new Color(c1.r, c1.g, c1.b, sliceAlpha);
                                p.BeginPath();
                                p.MoveTo(dome);
                                p.LineTo(edgeA);
                                p.LineTo(edgeB);
                                p.ClosePath();
                                p.Fill();
                            }

                            Vector2 rayA = dome + Polar(0f, 0f, ang - 0.10f, minDim * 0.44f);
                            Vector2 rayB = dome + Polar(0f, 0f, ang + 0.10f, minDim * 0.44f);
                            p.lineWidth = 1.6f;
                            p.strokeColor = new Color(c2.r, c2.g, c2.b, c2.a * 0.65f);
                            p.BeginPath();
                            p.MoveTo(dome);
                            p.LineTo(rayA);
                            p.MoveTo(dome);
                            p.LineTo(rayB);
                            p.Stroke();
                        }

                        // 4 stacked abyssal depth rings curving softly strictly above DebuffRow & bottom HUD
                        float ringTopY = Mathf.Max(h * 0.58f, cy + 48f);
                        float ringBotY = Mathf.Max(ringTopY + 36f, h - 296f);
                        for (int d = 0; d < 4; d++)
                        {
                            float ry = Mathf.Lerp(ringTopY, ringBotY, d / 3f);
                            float halfSpan = w * (0.36f - d * 0.055f);
                            float drop = 10f + d * 4f;
                            p.lineWidth = d == 0 ? 2.6f : 1.8f;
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

                        // Seismic earthquake fracture lines along safe top & above-HUD bottom bands
                        float jitter = Mathf.Sin(TimeSec * 18f) * (1.8f + 3.2f * t);
                        for (int edge = -1; edge <= 1; edge += 2)
                        {
                            float baseY = edge < 0 ? h * 0.038f : Mathf.Min(h * 0.91f, h - 296f);
                            p.lineWidth = 2.6f;
                            p.strokeColor = edge < 0 ? c1 : c2;
                            p.BeginPath();
                            const int segs = 12;
                            for (int i = 0; i <= segs; i++)
                            {
                                float x = Mathf.Lerp(w * 0.08f, w * 0.92f, i / (float)segs);
                                float yOff = (i % 2 == 0 ? 1f : -1f) * (8f + (i % 3) * 4f) + jitter * (i % 2 == 0 ? 1f : -1f);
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
                        float tipStart = Mathf.Max(crownR + minDim * 0.04f, minDim * 0.36f);
                        p.lineWidth = 3.2f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), crownR, 0f, 360f);
                        p.ClosePath();
                        p.Stroke();

                        for (int q = 0; q < 4; q++)
                        {
                            float ang = q * (Mathf.PI * 0.5f) + Mathf.PI * 0.25f + Mathf.Sin(TimeSec * 2.0f) * 0.03f;
                            Vector2 perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
                            Vector2 tip = Polar(cx, cy, ang, Mathf.Lerp(tipStart, crownR, t));
                            Vector2 outerL = Polar(cx, cy, ang, minDim * 0.48f) - perp * 28f;
                            Vector2 outerR = Polar(cx, cy, ang, minDim * 0.48f) + perp * 28f;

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
                            float sDeg = Mathf.Repeat(r * 90f + TimeSec * (IsUltimate ? 48f : 28f) + 12f, 360f);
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
                            bool lit = t > 0f && (t * 6f) > e;

                            p.lineWidth = lit ? 2.8f : 1.8f;
                            p.strokeColor = e % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(ec + new Vector2(-ew, 0f));
                            p.QuadraticCurveTo(ec + new Vector2(0f, -eh * 1.4f), ec + new Vector2(ew, 0f));
                            p.QuadraticCurveTo(ec + new Vector2(0f, eh * 1.4f), ec + new Vector2(-ew, 0f));
                            p.ClosePath();
                            p.Stroke();

                            Vector2 gaze = (new Vector2(cx, cy) - ec).normalized * (ew * 0.16f);
                            Vector2 iris = ec + gaze;
                            p.fillColor = lit ? c1 : cSoft;
                            p.BeginPath();
                            p.Arc(iris, eh * 0.62f, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(iris, eh * 0.26f, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra:
                    {
                        // 3 interlocking molten-bronze clockwork head gears placed cleanly in visible flanking & lower-safe pockets
                        float sideGr = minDim * 0.088f;
                        float botGr = minDim * 0.072f;
                        float botOuterR = botGr * 1.18f;
                        float sideOuterR = sideGr * 1.38f;
                        float maxFlankX = Mathf.Max(0f, cx - sideOuterR - 12f);
                        float flankX = Mathf.Min(Mathf.Max(minDim * 0.54f, 440f), maxFlankX);
                        Vector2[] gCenters =
                        {
                            new Vector2(cx - flankX, cy - minDim * 0.14f),
                            new Vector2(cx + flankX, cy - minDim * 0.14f),
                            new Vector2(cx, Mathf.Min(h - 338f - botOuterR, cy + minDim * 0.24f))
                        };
                        float[] gRadii = { sideGr, sideGr, botGr };
                        for (int g = 0; g < 3; g++)
                        {
                            Vector2 gc = gCenters[g];
                            float gr = gRadii[g];
                            float rotOffset = TimeSec * (g == 2 ? 0.68f : (g == 0 ? -0.82f : 0.82f)) + g * 1.05f;
                            int teeth = g == 2 ? 12 : 10;

                            // Outer gear tooth ring
                            p.lineWidth = g == 2 ? 2.6f : 2.1f;
                            p.strokeColor = g == 2 ? c2 : c1;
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
                            p.ClosePath();
                            p.Stroke();

                            // Twin fiery fang breath vectors directed toward viewport center
                            Vector2 toCenter = (new Vector2(cx, cy) - gc).normalized;
                            Vector2 perp = new Vector2(-toCenter.y, toCenter.x);
                            float breathLen = minDim * (0.068f + 0.042f * Mathf.Sin(t * Mathf.PI));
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

                            // Core ember spark per head gear (lights progressively as cast advances from t > 0)
                            bool emberLit = t > 0f && (t * 3f) > g;
                            p.fillColor = emberLit ? cWhite : c2;
                            p.BeginPath();
                            p.Arc(gc, gr * 0.14f * (0.85f + 0.3f * Mathf.Sin(TimeSec * 6f + g)), 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }

                        // Curved furnace bridge conduits tying flank gears cleanly to the lower forge gear (stays clear of top cards & bottom HUD)
                        float bridgePulse = 1.0f + 0.03f * Mathf.Sin(TimeSec * 3.4f);
                        p.lineWidth = 2.2f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.MoveTo(gCenters[0] + new Vector2(0f, sideGr * 1.15f));
                        p.QuadraticCurveTo(new Vector2(gCenters[0].x * 0.88f + cx * 0.12f, gCenters[2].y - 12f * bridgePulse), gCenters[2] + new Vector2(-botGr * 1.15f, 0f));
                        p.Stroke();
                        p.BeginPath();
                        p.MoveTo(gCenters[1] + new Vector2(0f, sideGr * 1.15f));
                        p.QuadraticCurveTo(new Vector2(gCenters[1].x * 0.88f + cx * 0.12f, gCenters[2].y - 12f * bridgePulse), gCenters[2] + new Vector2(botGr * 1.15f, 0f));
                        p.Stroke();
                        // Flanking outer fender arcs
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(gCenters[0], sideGr * 1.38f, 130f, 230f);
                        p.Stroke();
                        p.BeginPath();
                        p.Arc(gCenters[1], sideGr * 1.38f, -50f, 50f);
                        p.Stroke();
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.SilicaMirrorTripod:
                    {
                        // 3 converging 120-deg tripod struts rotated clear of TargetCard/viewport edges + triangular silica mirror plates
                        float mirrorR = minDim * (0.40f - 0.03f * t);
                        float maxLegY = h - 338f;
                        Vector2[] tips = new Vector2[3];
                        Vector2[] feet = new Vector2[3];
                        for (int leg = 0; leg < 3; leg++)
                        {
                            float ang = Mathf.PI * 0.5f + leg * (Mathf.PI * 2f / 3f) + Mathf.Sin(TimeSec * 1.4f) * 0.04f;
                            Vector2 outer = Polar(cx, cy, ang, minDim * 0.45f);
                            outer.y = Mathf.Clamp(outer.y, h * 0.04f, maxLegY);
                            Vector2 knee = Polar(cx, cy, ang + 0.08f, minDim * 0.41f);
                            knee.y = Mathf.Clamp(knee.y, h * 0.06f, maxLegY - 10f);
                            Vector2 foot = Polar(cx, cy, ang, mirrorR);
                            foot.y = Mathf.Clamp(foot.y, h * 0.10f, maxLegY - 22f);
                            Vector2 perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));

                            p.lineWidth = 3.2f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.MoveTo(outer);
                            p.LineTo(knee);
                            p.LineTo(foot);
                            p.Stroke();

                            // Faceted mirror triangle plate mounted at tripod apex
                            Vector2 mL = foot - perp * 22f + Polar(0f, 0f, ang, 12f);
                            Vector2 mR = foot + perp * 22f + Polar(0f, 0f, ang, 12f);
                            Vector2 mTip = foot - Polar(0f, 0f, ang, 14f);
                            tips[leg] = mTip;
                            feet[leg] = foot;
                            p.fillColor = new Color(c2.r, c2.g, c2.b, a * 0.16f);
                            p.BeginPath();
                            p.MoveTo(mL); p.LineTo(mTip); p.LineTo(mR); p.ClosePath();
                            p.Fill();
                            p.lineWidth = 2.0f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(mL); p.LineTo(mTip); p.LineTo(mR); p.ClosePath();
                            p.Stroke();
                        }
                        for (int leg = 0; leg < 3; leg++)
                        {
                            // Refracted laser rays bouncing between adjacent mirror vertices
                            p.lineWidth = 1.8f * pulse;
                            p.strokeColor = leg % 2 == 0 ? c2 : c1;
                            p.BeginPath();
                            p.MoveTo(tips[leg]);
                            p.LineTo(feet[(leg + 1) % 3]);
                            p.Stroke();
                        }
                        DrawPolygonOutline(p, new Vector2(cx, cy), minDim * (0.37f + 0.015f * pulse), 3, TimeSec * 14f + 90f, cSoft, 1.5f);
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.OracleChaliceScale:
                    {
                        // Twin oracle balance beams rocking gently left/right with glowing chalices and rising prophecy orbs
                        float tilt = Mathf.Sin(TimeSec * 2.1f) * (minDim * 0.045f);
                        float rimCos = Mathf.Cos(10f * Mathf.Deg2Rad);
                        float rimSin = Mathf.Sin(10f * Mathf.Deg2Rad);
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

                            // Rim ellipse chord anchored flush to the 10°..170° arc endpoints
                            float rimHalfW = cupR * rimCos;
                            float rimY = by + cupR * rimSin;
                            p.lineWidth = 1.8f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.MoveTo(new Vector2(bx - rimHalfW, rimY));
                            p.QuadraticCurveTo(new Vector2(bx, rimY - 16f), new Vector2(bx + rimHalfW, rimY));
                            p.Stroke();

                            // Floating prophecy orb hovering above chalice
                            float orbY = by - cupR * (1.25f + 0.25f * Mathf.Sin(TimeSec * 3.8f + side));
                            p.fillColor = new Color(c1.r, c1.g, c1.b, a * 0.30f);
                            p.BeginPath();
                            p.Arc(new Vector2(bx, orbY), cupR * 0.42f * pulse, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                            p.lineWidth = 2.0f;
                            p.strokeColor = cWhite;
                            p.BeginPath();
                            p.Arc(new Vector2(bx, orbY), cupR * 0.26f, 0f, 360f);
                            p.ClosePath();
                            p.Stroke();

                            // Hanging balance chains attached flush to rim endpoints
                            p.lineWidth = 1.4f;
                            p.strokeColor = cSoft;
                            p.BeginPath();
                            p.MoveTo(new Vector2(bx, by - 46f));
                            p.LineTo(new Vector2(bx - rimHalfW, rimY));
                            p.MoveTo(new Vector2(bx, by - 46f));
                            p.LineTo(new Vector2(bx + rimHalfW, rimY));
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
                            bool lit = t > 0f && (t * 5f) > e;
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
                            p.ClosePath();
                            p.Stroke();
                            p.fillColor = lit ? cWhite : c2;
                            p.BeginPath();
                            p.Arc(ec + toC * (sz * 0.14f), lit ? 5.2f : 3.6f, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.WhisperGlassBellows:
                    {
                        // 4 concentric breathing glass bellows rings + flanking dorsal organ pipes (clear of TargetCard)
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
                        // 4 flanking dorsal glass organ pipes descending from top rim
                        float[] pipeOffsets = { -w * 0.31f, -w * 0.22f, w * 0.22f, w * 0.31f };
                        float[] pipeHeights = { h * 0.13f, h * 0.19f, h * 0.19f, h * 0.13f };
                        for (int k = 0; k < pipeOffsets.Length; k++)
                        {
                            float px = cx + pipeOffsets[k];
                            float ph = pipeHeights[k] * (0.88f + 0.18f * Mathf.Sin(TimeSec * 5.0f + k * 1.2f) + 0.10f * t);
                            p.lineWidth = 2.6f;
                            p.strokeColor = (k == 1 || k == 2) ? cWhite : c2;
                            p.BeginPath();
                            p.MoveTo(new Vector2(px - 14f, 0f));
                            p.LineTo(new Vector2(px - 10f, ph));
                            p.LineTo(new Vector2(px + 10f, ph));
                            p.LineTo(new Vector2(px + 14f, 0f));
                            p.Stroke();
                            DrawDiamond(p, new Vector2(px, ph + 12f), 5.5f * pulse, c1, true, 1.0f);
                        }
                        // Horizontal whisper sand wave kept above bottom HUD & DebuffRow
                        float waveY = Mathf.Min(h * 0.90f, h - 296f);
                        DrawSineRibbon(p, w, waveY - minDim * 0.025f, minDim * 0.020f, 3.4f, TimeSec * 2.4f, c1, 2.2f);
                        DrawSineRibbon(p, w, waveY, minDim * 0.015f, 4.2f, -TimeSec * 2.0f, c2, 1.6f);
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
                                p.ClosePath();
                                p.Fill();
                                p.lineWidth = 2.4f;
                                p.strokeColor = b % 2 == 0 ? c1 : c2;
                                p.BeginPath();
                                p.Arc(new Vector2(tx, by), br, 0f, 360f);
                                p.ClosePath();
                                p.Stroke();
                                p.lineWidth = 1.6f;
                                p.strokeColor = cWhite;
                                p.BeginPath();
                                float sporeArc = Mathf.Repeat(TimeSec * 30f, 360f);
                                p.Arc(new Vector2(tx, by), br * 0.50f, sporeArc, sporeArc + 160f);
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
                        // Woven golden honeycomb basket rim lifted clear of bottom HUD & DebuffRow, lighting with cast progress
                        float hexR = minDim * 0.040f;
                        int cells = 9;
                        for (int i = 0; i < cells; i++)
                        {
                            float u = (i / (float)(cells - 1));
                            float hx = Mathf.Lerp(w * 0.10f, w * 0.90f, u);
                            float arcDip = Mathf.Sin(u * Mathf.PI) * minDim * 0.04f;
                            float hy = Mathf.Min(h * 0.82f, h - 306f) - arcDip;
                            bool lit = t > 0f && (t * cells) > i;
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
                                p.QuadraticCurveTo(new Vector2(spanX, h * 0.56f), new Vector2(ox - side * minDim * 0.08f, h * 0.88f));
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
                        // 3 luminescent eyes peering along lower safe curve above DebuffRow
                        float eyeBaseY = Mathf.Min(h * 0.82f, h - 306f);
                        for (int e = -1; e <= 1; e++)
                        {
                            Vector2 ec = new Vector2(cx + e * w * 0.24f, eyeBaseY - Mathf.Abs(e) * h * 0.05f);
                            float er = 14f + 4f * pulse;
                            DrawDiamond(p, ec, er, e == 0 ? c2 : c1, false, 2.4f);
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(ec, 4.2f * pulse, 0f, 360f);
                            p.ClosePath();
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
                                p.ClosePath();
                                p.Fill();
                            }
                        }
                        DrawSineRibbon(p, w, Mathf.Min(h * 0.92f, h - 296f), minDim * 0.018f, 3.0f, TimeSec * 2.2f, c1, 2.4f);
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
                                p.ClosePath();
                                p.Stroke();
                            }
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(bloom, 7f * pulse, 0f, 360f);
                            p.ClosePath();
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
                                float rad = minDim * Mathf.Lerp(0.47f, 0.28f - 0.03f * t, u);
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
                            float rr = minDim * Mathf.Lerp(0.47f, 0.30f, flow);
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
                        // Twin towering gothic cathedral lancet arches left/right + flanking vortex eye sigils (clear of TargetCard)
                        float vortexDeg = Mathf.Repeat(TimeSec * 40f, 360f);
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

                            // Visible flanking vortex eye sigil perched above each cathedral lancet peak
                            Vector2 apex = new Vector2(peakX, h * 0.22f);
                            float aStart = side < 0 ? vortexDeg : Mathf.Repeat(-vortexDeg, 360f);
                            p.lineWidth = 2.6f;
                            p.strokeColor = c2;
                            p.BeginPath();
                            p.Arc(apex, 24f * pulse, aStart, aStart + 270f);
                            p.Stroke();
                            DrawDiamond(p, apex, 8f * pulse, cWhite, true, 1.0f);
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.VacuumBarometerPod:
                    {
                        // Mirrored pressure-gauge dial arcs left/right: BOTH sweep symmetrically bottom -> top red danger zone
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector2 dialC = new Vector2(side < 0 ? w * 0.06f : w * 0.94f, cy);
                            float dialR = minDim * 0.24f;
                            float arcStart = side < 0 ? -68f : 112f;
                            float arcEnd = side < 0 ? 68f : 248f;
                            float lowDeg = side < 0 ? 68f : 112f;   // bottom
                            float highDeg = side < 0 ? -68f : 248f; // top (mirror: 180 - (-68) = 248)
                            p.lineWidth = 2.8f;
                            p.strokeColor = c1;
                            p.BeginPath();
                            p.Arc(dialC, dialR, arcStart, arcEnd);
                            p.Stroke();

                            for (int tick = 0; tick <= 6; tick++)
                            {
                                float td = Mathf.Lerp(lowDeg, highDeg, tick / 6f) * Mathf.Deg2Rad;
                                p.lineWidth = tick % 3 == 0 ? 2.6f : 1.5f;
                                p.strokeColor = tick >= 5 ? c2 : cWhite;
                                p.BeginPath();
                                p.MoveTo(Polar(dialC.x, dialC.y, td, dialR - 14f));
                                p.LineTo(Polar(dialC.x, dialC.y, td, dialR + 6f));
                                p.Stroke();
                            }

                            // Sweeping pressure needle rising symmetrically from bottom toward top danger zone
                            float nLow = side < 0 ? (lowDeg - 16f) : (lowDeg + 16f);
                            float nHigh = side < 0 ? (highDeg + 10f) : (highDeg - 10f);
                            float needleDeg = Mathf.Lerp(nLow, nHigh, Mathf.Clamp01(t * 0.85f + 0.12f * Mathf.Sin(TimeSec * 8f)));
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
                            p.ClosePath();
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
                            p.ClosePath();
                            p.Stroke();
                            DrawPolygonOutline(p, cen, minDim * 0.088f, 4, TimeSec * 28f * side, c2, 2.0f);
                            p.fillColor = cWhite;
                            p.BeginPath();
                            p.Arc(cen, 6.5f * pulse, 0f, 360f);
                            p.ClosePath();
                            p.Fill();
                        }
                        for (int b = 0; b < 3; b++)
                        {
                            Color bc = b == 0 ? c1 : (b == 1 ? c2 : cWhite);
                            float topY = h * (0.04f + b * 0.022f);
                            float botY = Mathf.Min(h * (0.93f - b * 0.028f), h - 298f - b * (minDim * 0.022f));
                            DrawSineRibbon(p, w, topY, minDim * 0.020f, 2.0f + b * 0.4f, TimeSec * (1.2f + b * 0.3f), bc, 2.4f - b * 0.4f);
                            DrawSineRibbon(p, w, botY, minDim * 0.018f, 2.3f + b * 0.3f, -TimeSec * (1.4f + b * 0.2f), bc, 2.2f - b * 0.4f);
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
                            float sDeg = Mathf.Repeat(q * 60f + TimeSec * 24f, 360f);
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
                        // Faceted ice-fossil stalagmites rising along flanking lower corners + rotating 6-point frost filigree
                        float[] spireX = { w * 0.06f, w * 0.12f, w * 0.18f, w * 0.24f, w * 0.76f, w * 0.82f, w * 0.88f, w * 0.94f };
                        for (int i = 0; i < spireX.Length; i++)
                        {
                            float x = spireX[i];
                            float sh = minDim * (0.10f + (i % 3) * 0.036f + 0.03f * t);
                            float hw = minDim * (0.017f + (i % 2) * 0.007f);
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
                        // Swept curved bone-mast storm sails left/right + jagged forked lightning bolts framing flanks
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
                        // 4 jagged lightning bolts dropping from flanking sky (clear of top-center TargetCard)
                        float[] boltX = { w * 0.16f, w * 0.26f, w * 0.74f, w * 0.84f };
                        for (int b = 0; b < boltX.Length; b++)
                        {
                            float jitter = Mathf.Sin(TimeSec * 28f + b * 2.1f) * (minDim * 0.013f);
                            p.lineWidth = (b == 1 || b == 2) ? 3.0f * pulse : 2.2f * pulse;
                            p.strokeColor = (b == 1 || b == 2) ? c2 : cWhite;
                            p.BeginPath();
                            p.MoveTo(new Vector2(boltX[b], 0f));
                            p.LineTo(new Vector2(boltX[b] + jitter, h * 0.09f));
                            p.LineTo(new Vector2(boltX[b] - jitter * 0.7f, h * 0.17f));
                            p.LineTo(new Vector2(boltX[b] + jitter * 0.4f, h * (0.24f + 0.05f * t)));
                            p.Stroke();
                        }
                        break;
                    }
                    case PlanetaryMonsterSkillUxArchetype.LivingTurbineSiphon:
                    {
                        // Counter-rotating vortex turbine blade rings at perimeter flanks + curling siphon streams
                        Vector2[] hubs =
                        {
                            new Vector2(w * 0.10f, h * 0.20f),
                            new Vector2(w * 0.90f, h * 0.20f),
                            new Vector2(w * 0.10f, Mathf.Min(h * 0.72f, h - 300f)),
                            new Vector2(w * 0.90f, Mathf.Min(h * 0.72f, h - 300f))
                        };
                        for (int i = 0; i < 4; i++)
                        {
                            Vector2 hub = hubs[i];
                            float dir = (i % 2 == 0) ? 1f : -1f;
                            float hubR = minDim * 0.064f;
                            p.lineWidth = 2.0f;
                            p.strokeColor = i % 2 == 0 ? c1 : c2;
                            p.BeginPath();
                            p.Arc(hub, hubR, 0f, 360f);
                            p.ClosePath();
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
                        float turbDeg = Mathf.Repeat(TimeSec * 36f, 360f);
                        p.lineWidth = 2.4f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.40f, turbDeg, turbDeg + 130f);
                        p.Stroke();
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), minDim * 0.40f, Mathf.Repeat(turbDeg + 180f, 360f), Mathf.Repeat(turbDeg + 180f, 360f) + 130f);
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
                        // Crackling electro-wave crest ribbons positioned clear of target card and bottom HUD
                        float botWaveY = Mathf.Min(h * 0.91f, h - 296f);
                        DrawSineRibbon(p, w, h * 0.045f, minDim * 0.018f, 4.0f, TimeSec * 4.2f, c1, 2.4f);
                        DrawSineRibbon(p, w, botWaveY, minDim * 0.018f, 4.0f, -TimeSec * 4.2f, c2, 2.4f);
                        DrawSineRibbon(p, w, h * 0.068f, minDim * 0.010f, 6.2f, TimeSec * 6.5f, cWhite, 1.4f);
                        DrawSineRibbon(p, w, botWaveY - minDim * 0.024f, minDim * 0.010f, 6.2f, -TimeSec * 6.5f, cWhite, 1.4f);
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
                if (r <= 0f) return;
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
                if (sides < 3 || r <= 0f) return;
                float baseRad = Mathf.Repeat(rotDeg, 360f) * Mathf.Deg2Rad;
                p.lineWidth = width;
                p.strokeColor = col;
                p.BeginPath();
                for (int i = 0; i < sides; i++)
                {
                    float a = baseRad + (i / (float)sides) * Mathf.PI * 2f;
                    Vector2 pt = Polar(c.x, c.y, a, r);
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.ClosePath();
                p.Stroke();
            }

            private static void DrawSineRibbon(Painter2D p, float w, float baseY, float amp, float freq, float phase, Color col, float width)
            {
                int segs = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(freq) * 16f), 28, 128);
                p.lineWidth = width;
                p.strokeColor = col;
                p.BeginPath();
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

        private const int LegacySkillSlotCount = 3;
        private const int MaxSkillSlotCount = 6;
        private const string ProceduralSigilClockRay = "Textures/VFX/NextGen/mask_sigil_clock_ray_360";
        private const string ProceduralSigilSafePocket = "Textures/VFX/NextGen/mask_sigil_safe_pocket";
        private const string ProceduralSigilSweepingBeam = "Textures/VFX/NextGen/mask_sigil_sweeping_beam";
        private static readonly float[] LegacySlotLefts = { 468f, 527.5f, 586.5f };
        private static readonly float[] CompactSlotLefts = { 468f, 526f, 584f };
        private static readonly float[] CompactSlotTops = { 52f, 88f };
        private static readonly Color UltCrimsonColor = new Color(0.95f, 0.24f, 0.40f);
        private static readonly Color UltCastBaseColor = new Color(1.00f, 0.26f, 0.42f);
        private static readonly Color NormalCastBaseColor = new Color(1.00f, 0.82f, 0.30f);

        private sealed class SkillSlotWidgets
        {
            public VisualElement SlotWrap;
            public VisualElement IconBox;
            public Image IconImg;
            public VisualElement AccentBar;
            public VisualElement CdCurtain;
            public Label StateLbl;
            public Label MetaLbl;
            public VisualElement CastBarBg;
            public VisualElement CastBarFill;
            public Label ShortNameLbl;
            public Label UltBadge;
            public bool UsingProceduralSigil;
        }

        private sealed class DebuffPillWidgets
        {
            public VisualElement Root;
            public Image Icon;
            public Label NameLbl;
            public Label TimeLbl;
            public VisualElement TimerFill;
            public string CachedIconPath;
        }

        private static readonly Dictionary<string, Texture2D> TexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static int _activeInstances;
        private static int _visibleTargetCardCount;

        public static bool IsAnyTargetCardVisible => _visibleTargetCardCount > 0;

        private GameObject _docGo;
        private UIDocument _doc;
        private PanelSettings _ownedPanelSettings;
        private VisualElement _root;
        private bool _countedActive;
        private bool _targetCardVisible;

        // Target lock 3-skill (legacy) / 6-skill (Apex 2x3) tactical card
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
        private VisualElement _apexGridBackdrop;
        private readonly SkillSlotWidgets[] _skillSlots = new SkillSlotWidgets[MaxSkillSlotCount];
        private string _renderedTargetSpeciesId = "";
        private int _renderedTargetSkillCount;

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
        private string _lastTelegraphIconPath = "";
        private bool _telegraphIconIsSigil;
        private string _lastTelegraphMiniPath = "";
        private string _lastTelegraphSigilPath = "";

        // Debuff pills row
        private VisualElement _debuffRow;
        private Label _debuffMoreLbl;
        private readonly List<DebuffPillWidgets> _debuffPool = new List<DebuffPillWidgets>(6);

        private float _sigilAngleDeg;
        private float _animClock;

        public bool IsMounted => _root != null && _docGo != null && _root.panel != null;

        public PlanetaryMonsterSkillUxOverlay()
        {
        }

        private static PanelSettings CreateOwnedPanelSettings()
        {
            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            var defTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
            if (defTheme != null)
                settings.themeStyleSheet = defTheme;
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            settings.sortingOrder = 104; // Above uGUI HUD (100), below KharDun_BossHudCanvas (105) & modals (200)
            return settings;
        }

        public void EnsureMounted(Transform parentOrNull = null)
        {
            if (IsMounted)
                return;

            // Reuse a live UIDocument while waiting for UI Toolkit to attach _root.panel
            // so repeated EnsureMounted calls do not thrash Dispose()/TexCache every frame.
            if (_root != null && _docGo != null && _doc != null)
            {
                if (_ownedPanelSettings == null)
                    _ownedPanelSettings = CreateOwnedPanelSettings();
                if (_doc.panelSettings == null)
                    _doc.panelSettings = _ownedPanelSettings;
                if (!_docGo.activeSelf)
                    _docGo.SetActive(true);
                if (!_doc.enabled)
                    _doc.enabled = true;

                var existingHostRoot = _doc.rootVisualElement;
                if (existingHostRoot == null || _root.parent == existingHostRoot)
                {
                    if (_docGo.activeInHierarchy || (_docGo.transform.parent != null && _docGo.transform.parent == parentOrNull))
                        return;
                }
            }

            Dispose();

            _docGo = new GameObject("PlanetaryMonsterSkillUx_UIDoc");
            if (parentOrNull != null && parentOrNull.GetComponentInParent<UIDocument>() == null)
                _docGo.transform.SetParent(parentOrNull, false);

            _docGo.SetActive(false);
            _doc = _docGo.AddComponent<UIDocument>();

            _ownedPanelSettings = CreateOwnedPanelSettings();
            _doc.panelSettings = _ownedPanelSettings;
            _docGo.SetActive(true);

            var hostRoot = _doc.rootVisualElement;
            if (hostRoot == null)
            {
                Dispose();
                return;
            }
            hostRoot.pickingMode = PickingMode.Ignore;
            hostRoot.style.position = Position.Absolute;
            hostRoot.style.left = 0;
            hostRoot.style.right = 0;
            hostRoot.style.top = 0;
            hostRoot.style.bottom = 0;

            _root = new VisualElement { name = "PlanetaryMonsterSkillUxRoot", pickingMode = PickingMode.Ignore };
            _root.AddToClassList("pm-root");
            _root.AddToClassList(CosmicThemeApplier.SkipClass);
            _root.AddToClassList(SolidTextBackdrop.SkipClass);

            var sheet = Resources.Load<StyleSheet>("UI/PlanetaryMonsterSkillUx");
            if (sheet != null)
                _root.styleSheets.Add(sheet);
            else
                Debug.LogWarning("[PlanetaryMonsterSkillUxOverlay] StyleSheet 'UI/PlanetaryMonsterSkillUx' not found in Resources.");

            BuildTelegraphStage();
            BuildTargetCard();
            BuildDebuffRow();

            hostRoot.Add(_root);
            _countedActive = true;
            _activeInstances++;
        }

        private void BuildTelegraphStage()
        {
            var stage = new VisualElement { pickingMode = PickingMode.Ignore };
            stage.AddToClassList("pm-telegraph-stage");

            _threatCanvas = new PlanetaryThreatArchetypeCanvas();
            _threatCanvas.style.display = DisplayStyle.None;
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

            var iconClip = new VisualElement { pickingMode = PickingMode.Ignore };
            iconClip.style.width = Length.Percent(100f);
            iconClip.style.height = Length.Percent(100f);
            iconClip.style.borderTopLeftRadius = 5f;
            iconClip.style.borderTopRightRadius = 5f;
            iconClip.style.borderBottomLeftRadius = 5f;
            iconClip.style.borderBottomRightRadius = 5f;
            iconClip.style.overflow = Overflow.Hidden;

            _telegraphIconImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
            _telegraphIconImg.AddToClassList("pm-telegraph-icon-img");
            iconClip.Add(_telegraphIconImg);
            _telegraphIconWrap.Add(iconClip);

            var miniWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            miniWrap.AddToClassList("pm-telegraph-portrait-mini");
            _telegraphMiniPortraitImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleAndCrop };
            _telegraphMiniPortraitImg.AddToClassList("pm-telegraph-portrait-mini-img");
            miniWrap.Add(_telegraphMiniPortraitImg);
            _telegraphIconWrap.Add(miniWrap);

            content.Add(_telegraphIconWrap);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("pm-telegraph-info");

            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("pm-telegraph-kicker-row");
            _telegraphAlertTagLbl = new Label("AMEAÇA") { pickingMode = PickingMode.Ignore };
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

            info.Add(kickerRow);
            info.Add(_telegraphTitleLbl);
            info.Add(barBg);
            content.Add(info);

            // Dedicated full-width counterplay hint strip tucked right beneath the painted bar rim (styled via .pm-telegraph-hint-row).
            var hintRow = new VisualElement { pickingMode = PickingMode.Ignore };
            hintRow.AddToClassList("pm-telegraph-hint-row");

            _telegraphHintLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphHintLbl.AddToClassList("pm-telegraph-hint");
            _telegraphEffectLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _telegraphEffectLbl.AddToClassList("pm-telegraph-effect-pill");
            hintRow.Add(_telegraphHintLbl);
            hintRow.Add(_telegraphEffectLbl);

            _telegraphBanner.Add(content);
            _telegraphBanner.Add(hintRow);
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
            _wardTagLbl = new Label("ESCUDO") { pickingMode = PickingMode.Ignore };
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

            // Backdrop used only in compact 2x3 mode (6-skill Apex) to cleanly cover the 3 painted L-brackets
            _apexGridBackdrop = new VisualElement { name = "PlanetaryMonsterApexGridBackdrop", pickingMode = PickingMode.Ignore };
            _apexGridBackdrop.AddToClassList("pm-skill-grid-backdrop");
            _apexGridBackdrop.style.display = DisplayStyle.None;
            card.Add(_apexGridBackdrop);

            // Live 3-Skill (legacy tray) / 6-Skill (compact 2x3 Apex) strictly non-clickable slots
            for (int i = 0; i < MaxSkillSlotCount; i++)
            {
                var slotWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                slotWrap.AddToClassList("pm-skill-slot");
                if (i < LegacySkillSlotCount)
                    slotWrap.style.left = LegacySlotLefts[i];
                else
                    slotWrap.style.display = DisplayStyle.None;

                var iconBox = new VisualElement { pickingMode = PickingMode.Ignore };
                iconBox.AddToClassList("pm-skill-icon-box");

                var iconImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
                iconImg.AddToClassList("pm-skill-icon-img");
                iconBox.Add(iconImg);

                // Crisp geometric USS bar shown in compact 2x3 Apex mode (especially for procedural sigil slots 3..5)
                var accentBar = new VisualElement { pickingMode = PickingMode.Ignore };
                accentBar.AddToClassList("pm-skill-accent-bar");
                iconBox.Add(accentBar);

                // Anchored bottom: 0 in USS so shrinking height drains top-to-bottom as cooldown ticks down.
                var curtain = new VisualElement { pickingMode = PickingMode.Ignore };
                curtain.AddToClassList("pm-skill-cd-curtain");
                iconBox.Add(curtain);

                var stateLbl = new Label("") { pickingMode = PickingMode.Ignore };
                stateLbl.AddToClassList("pm-skill-state-lbl");
                iconBox.Add(stateLbl);

                slotWrap.Add(iconBox);

                // Cast bar lives on slotWrap so legacy mode aligns inside the 48x48 icon and compact mode spans the tile bottom.
                var castBg = new VisualElement { pickingMode = PickingMode.Ignore };
                castBg.AddToClassList("pm-skill-cast-bar-bg");
                var castFill = new VisualElement { pickingMode = PickingMode.Ignore };
                castFill.AddToClassList("pm-skill-cast-bar-fill");
                castBg.Add(castFill);
                slotWrap.Add(castBg);

                var metaLbl = new Label("") { pickingMode = PickingMode.Ignore };
                metaLbl.AddToClassList("pm-skill-meta-lbl");
                slotWrap.Add(metaLbl);

                var ultBadge = new Label("ULT") { pickingMode = PickingMode.Ignore };
                ultBadge.AddToClassList("pm-skill-ult-badge");
                ultBadge.style.display = DisplayStyle.None;
                slotWrap.Add(ultBadge);

                var shortLbl = new Label("") { pickingMode = PickingMode.Ignore };
                shortLbl.AddToClassList("pm-skill-short-name");
                slotWrap.Add(shortLbl);

                card.Add(slotWrap);
                _skillSlots[i] = new SkillSlotWidgets
                {
                    SlotWrap = slotWrap,
                    IconBox = iconBox,
                    IconImg = iconImg,
                    AccentBar = accentBar,
                    CdCurtain = curtain,
                    StateLbl = stateLbl,
                    MetaLbl = metaLbl,
                    CastBarBg = castBg,
                    CastBarFill = castFill,
                    ShortNameLbl = shortLbl,
                    UltBadge = ultBadge,
                    UsingProceduralSigil = false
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

            _debuffMoreLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _debuffMoreLbl.AddToClassList("pm-meta-pill");
            _debuffMoreLbl.style.display = DisplayStyle.None;
            _debuffMoreLbl.style.marginLeft = 4f;
            _debuffRow.Add(_debuffMoreLbl);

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
                    TimerFill = tFill,
                    CachedIconPath = ""
                });
            }
            return _debuffPool[index];
        }

        private void SetTargetCardVisible(bool visible)
        {
            if (_targetCardVisible == visible) return;
            _targetCardVisible = visible;
            _visibleTargetCardCount = Mathf.Max(0, _visibleTargetCardCount + (visible ? 1 : -1));
        }

        public void SetVisible(bool visible)
        {
            if (_root != null)
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
                SetTargetCardVisible(false);
        }

        public void UpdateFrame(
            float dt,
            bool isPortuguese,
            in PlanetaryTargetCardData target,
            in PlanetaryTelegraphData telegraph,
            IReadOnlyList<PlanetaryDebuffPillData> activeDebuffs)
        {
            if (_root == null || _root.style.display == DisplayStyle.None) return;

            if (MenuOpenState.BigMapOpen || UIInputBlocker.IsModalOpen)
            {
                HideAll();
                return;
            }

            float safeDt = float.IsNaN(dt) || float.IsInfinity(dt) ? 0f : Mathf.Max(0f, dt);
            _animClock = Mathf.Repeat(_animClock + safeDt, 3600f);

            bool showTarget = target.Visible && target.Species != null;
            SyncTargetCard(in target, showTarget, isPortuguese);
            SyncTelegraph(in telegraph, showTarget, isPortuguese, safeDt);
            SyncDebuffs(activeDebuffs, isPortuguese);
        }

        public void HideAll()
        {
            SetTargetCardVisible(false);
            if (_root == null) return;
            if (_targetWrap != null) _targetWrap.style.display = DisplayStyle.None;
            if (_telegraphBanner != null) _telegraphBanner.style.display = DisplayStyle.None;
            if (_sigilImg != null) _sigilImg.style.display = DisplayStyle.None;
            if (_debuffRow != null) _debuffRow.style.display = DisplayStyle.None;
            if (_debuffMoreLbl != null) _debuffMoreLbl.style.display = DisplayStyle.None;
            if (_threatCanvas != null)
            {
                _threatCanvas.Alpha = 0f;
                if (_threatCanvas.style.display != DisplayStyle.None)
                {
                    _threatCanvas.style.display = DisplayStyle.None;
                    _threatCanvas.MarkDirtyRepaint();
                }
            }
            _sigilAngleDeg = 0f;
            _lastTelegraphIconPath = "";
            _telegraphIconIsSigil = false;
            _lastTelegraphMiniPath = "";
            _lastTelegraphSigilPath = "";
            for (int i = 0; i < _debuffPool.Count; i++)
            {
                if (_debuffPool[i]?.Root != null)
                    _debuffPool[i].Root.style.display = DisplayStyle.None;
            }
        }

        private void SyncTargetCard(in PlanetaryTargetCardData data, bool show, bool isPt)
        {
            if (_targetWrap == null)
            {
                SetTargetCardVisible(false);
                return;
            }
            _targetWrap.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            SetTargetCardVisible(show);
            if (!show) return;

            var def = data.Species;
            string speciesId = def.SpeciesId ?? "";
            Color pri = ParseHex(def.PrimaryHex, new Color(1.00f, 0.55f, 0.32f));
            Color sec = ParseHex(def.SecondaryHex, new Color(1.00f, 0.85f, 0.42f));

            // 0 is treated as legacy 3-skill layout so callers that omit SkillCount (e.g. StrategicMiniBosses) never show uninitialized slots 3..5.
            int skillCount = data.SkillCount > 0
                ? Mathf.Clamp(data.SkillCount, 1, MaxSkillSlotCount)
                : LegacySkillSlotCount;
            bool useCompactGrid = skillCount > LegacySkillSlotCount;

            bool speciesChanged = !string.Equals(_renderedTargetSpeciesId, speciesId, StringComparison.OrdinalIgnoreCase);
            bool layoutChanged = _renderedTargetSkillCount != skillCount;
            if (speciesChanged || layoutChanged || _targetPortraitImg.image == null)
            {
                _renderedTargetSpeciesId = speciesId;
                _renderedTargetSkillCount = skillCount;

                if (speciesChanged || _targetPortraitImg.image == null)
                {
                    Texture2D pTex = LoadTex(def.PortraitResourcePath);
                    _targetPortraitImg.image = pTex;
                    _targetPortraitImg.style.display = pTex != null ? DisplayStyle.Flex : DisplayStyle.None;
                    if (_targetPortraitImg.parent != null)
                    {
                        _targetPortraitImg.parent.style.backgroundColor = pTex != null
                            ? new StyleColor(StyleKeyword.Null)
                            : new Color(pri.r * 0.28f, pri.g * 0.28f, pri.b * 0.28f, 0.96f);
                    }
                }

                for (int i = 0; i < skillCount; i++)
                {
                    var slot = _skillSlots[i];
                    var sk = def.GetSkill(i);
                    bool skIsUlt = sk != null && sk.IsUltimate;
                    string iconPath = ResolveSkillIconPath(def, i, sk);
                    Texture2D sTex = LoadTex(iconPath);
                    bool usingSigil = false;
                    if (sTex == null && (useCompactGrid || i >= LegacySkillSlotCount))
                    {
                        sTex = LoadTex(ResolveProceduralSigilPath(i, sk, skIsUlt));
                        usingSigil = sTex != null;
                    }
                    slot.IconImg.image = sTex;
                    slot.IconImg.style.display = sTex != null ? DisplayStyle.Flex : DisplayStyle.None;
                    slot.UsingProceduralSigil = usingSigil;
                    if (!usingSigil)
                        slot.IconImg.tintColor = Color.white;
                    slot.IconBox.style.backgroundColor = (sTex != null && !usingSigil)
                        ? new StyleColor(StyleKeyword.Null)
                        : (usingSigil
                            ? new Color(0f, 0f, 0f, 0.95f)
                            : new Color(pri.r * 0.24f, pri.g * 0.24f, pri.b * 0.24f, 0.95f));
                }
            }

            bool isMiniBoss = StrategicMiniBossCatalog.IsStrategicMiniBossId(speciesId);
            var tier = def.ThreatTier;
            _tierBadgeLbl.text = isMiniBoss
                ? "MINI-BOSS"
                : PlanetaryMonsterCatalog.FormatThreatLabel(tier, isPt);
            _tierBadgeLbl.EnableInClassList("pm-tier-badge--elite", !isMiniBoss && tier == PlanetaryMonsterThreatTier.Elite);
            _tierBadgeLbl.EnableInClassList("pm-tier-badge--apex", isMiniBoss || tier == PlanetaryMonsterThreatTier.Apex);
            if (!isMiniBoss && tier == PlanetaryMonsterThreatTier.Normal)
                _tierBadgeLbl.style.backgroundColor = pri;
            else
                _tierBadgeLbl.style.backgroundColor = StyleKeyword.Null;

            _targetPortraitBezelImg.style.display = (isMiniBoss || tier != PlanetaryMonsterThreatTier.Normal)
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            _targetPortraitBezelImg.tintColor = (isMiniBoss || tier == PlanetaryMonsterThreatTier.Apex)
                ? new Color(1.00f, 0.85f, 0.46f, 0.96f)
                : Color.Lerp(Color.white, pri, 0.35f);

            int level = Mathf.Max(1, data.Level > 0 ? data.Level : def.MinLevel);
            _levelPillLbl.text = isPt ? $"NV {level}" : $"LV {level}";
            _distPillLbl.text = $"{Mathf.Max(0f, SafeFinite(data.DistanceMeters)):0} m";

            string displayName = isPt ? def.NamePt : def.NameEn;
            string upperName = (string.IsNullOrEmpty(displayName) ? speciesId : displayName).ToUpperInvariant();
            _targetNameLbl.text = upperName;
            if (upperName.Length > 30)
                _targetNameLbl.style.fontSize = 9.5f;
            else if (upperName.Length > 26)
                _targetNameLbl.style.fontSize = 10f;
            else
                _targetNameLbl.style.fontSize = StyleKeyword.Null;

            float maxWard = data.MaxWard > 0.1f ? data.MaxWard : def.MaxWard;
            float wPct = maxWard > 0.1f ? SafeClamp01(data.Ward / maxWard) : 0f;
            float maxHp = data.MaxHp > 0.1f ? data.MaxHp : def.MaxHp;
            float hPct = maxHp > 0.1f ? SafeClamp01(data.Hp / maxHp) : 0f;

            _wardFill.style.width = Length.Percent(wPct * 100f);
            _wardBg.EnableInClassList("pm-bar-bg--defend", data.IsDefendingStance);
            _wardTagLbl.EnableInClassList("pm-bar-tag--defend", data.IsDefendingStance);
            _wardFill.EnableInClassList("pm-bar-fill-ward--defend", data.IsDefendingStance);
            _wardFill.style.backgroundColor = StyleKeyword.Null;
            _wardTagLbl.text = data.IsDefendingStance
                ? (isPt ? "DEF★" : "GRD★")
                : (isPt ? "ESCUDO" : "WARD");

            if (data.IsDefendingStance)
            {
                _wardFill.style.opacity = 0.78f + 0.22f * Mathf.Sin(_animClock * 11f);
                _wardValLbl.text = isPt
                    ? $"DEFESA · {FormatCompact(data.Ward)} / {FormatCompact(maxWard)}"
                    : $"GUARD · {FormatCompact(data.Ward)} / {FormatCompact(maxWard)}";
            }
            else
            {
                _wardFill.style.opacity = StyleKeyword.Null;
                _wardValLbl.text = $"{FormatCompact(data.Ward)} / {FormatCompact(maxWard)}";
            }

            _hpFill.style.width = Length.Percent(hPct * 100f);
            _hpFill.style.backgroundColor = StyleKeyword.Null;
            _hpValLbl.text = $"{FormatCompact(data.Hp)} / {FormatCompact(maxHp)}";

            if (_apexGridBackdrop != null)
                _apexGridBackdrop.style.display = useCompactGrid ? DisplayStyle.Flex : DisplayStyle.None;

            float castPulse = 0.5f + 0.5f * Mathf.Sin(_animClock * 14f);

            for (int i = 0; i < MaxSkillSlotCount; i++)
            {
                var slot = _skillSlots[i];
                if (i >= skillCount)
                {
                    slot.SlotWrap.style.display = DisplayStyle.None;
                    continue;
                }

                var sk = def.GetSkill(i);
                bool isUlt = sk != null && sk.IsUltimate;
                bool casting = data.ActiveCastSlotIndex == i;
                float cd01 = SafeClamp01(GetSkillCooldown01(in data, i));
                bool onCd = !casting && (!GetSkillReady(in data, i) || cd01 > 0.02f);
                Color skPri = ParseHex(sk != null ? sk.PrimaryHex : null, pri);
                Color skSec = ParseHex(sk != null ? sk.SecondaryHex : null, sec);

                slot.SlotWrap.style.display = DisplayStyle.Flex;
                slot.SlotWrap.EnableInClassList("pm-skill-slot--compact", useCompactGrid);
                slot.SlotWrap.EnableInClassList("pm-skill-slot--casting", casting);
                slot.SlotWrap.EnableInClassList("pm-skill-slot--ult", isUlt);
                slot.IconBox.EnableInClassList("pm-skill-icon-box--compact", useCompactGrid);
                slot.IconBox.EnableInClassList("pm-skill-icon-box--casting", casting);
                slot.IconBox.EnableInClassList("pm-skill-icon-box--cd", onCd);
                slot.AccentBar.EnableInClassList("pm-skill-accent-bar--compact", useCompactGrid);
                slot.StateLbl.EnableInClassList("pm-skill-state-lbl--compact", useCompactGrid);
                slot.MetaLbl.EnableInClassList("pm-skill-meta-lbl--compact", useCompactGrid);
                slot.CastBarBg.EnableInClassList("pm-skill-cast-bar-bg--compact", useCompactGrid);
                slot.ShortNameLbl.EnableInClassList("pm-skill-short-name--compact", useCompactGrid);

                if (useCompactGrid)
                {
                    slot.SlotWrap.style.left = CompactSlotLefts[i % 3];
                    slot.SlotWrap.style.top = CompactSlotTops[i / 3];
                    slot.UltBadge.style.display = DisplayStyle.None;
                }
                else
                {
                    slot.SlotWrap.style.left = LegacySlotLefts[i];
                    slot.SlotWrap.style.top = StyleKeyword.Null;
                    slot.UltBadge.style.display = isUlt ? DisplayStyle.Flex : DisplayStyle.None;
                    ClearBorderColor(slot.SlotWrap);
                }

                if (casting)
                {
                    slot.CdCurtain.style.height = Length.Percent(0f);
                    slot.StateLbl.text = "";
                    slot.CastBarBg.style.display = DisplayStyle.Flex;
                    slot.CastBarFill.style.width = Length.Percent(SafeClamp01(data.ActiveCastProgress01) * 100f);
                    Color baseCast = isUlt ? UltCastBaseColor : NormalCastBaseColor;
                    Color hiCast = Color.Lerp(baseCast, Color.white, castPulse * 0.45f);
                    slot.CastBarFill.style.backgroundColor = hiCast;
                    SetBorderColor(slot.IconBox, hiCast);
                    if (useCompactGrid)
                    {
                        SetBorderColor(slot.SlotWrap, hiCast);
                        slot.AccentBar.style.backgroundColor = hiCast;
                        slot.MetaLbl.text = isUlt ? "ULT" : "CAST";
                        slot.MetaLbl.style.color = hiCast;
                    }
                    if (slot.UsingProceduralSigil)
                        slot.IconImg.tintColor = hiCast;
                }
                else if (onCd)
                {
                    slot.CdCurtain.style.height = Length.Percent(cd01 * 100f);
                    string cdText;
                    if (sk != null && sk.CooldownSec > 0.01f && cd01 > 0.005f)
                    {
                        float remSec = sk.CooldownSec * cd01;
                        cdText = (useCompactGrid && remSec >= 10f) ? $"{remSec:0}s" : $"{remSec:0.0}s";
                    }
                    else if (cd01 > 0.005f)
                        cdText = $"{Mathf.RoundToInt(cd01 * 100f)}%";
                    else
                        cdText = "CD";
                    slot.StateLbl.text = useCompactGrid ? "" : cdText;
                    slot.CastBarBg.style.display = DisplayStyle.None;
                    Color cdBorder = new Color(0.50f, 0.54f, 0.62f, 0.50f);
                    SetBorderColor(slot.IconBox, cdBorder);
                    if (useCompactGrid)
                    {
                        SetBorderColor(slot.SlotWrap, new Color(0.42f, 0.44f, 0.50f, 0.52f));
                        slot.AccentBar.style.backgroundColor = new Color(0.45f, 0.45f, 0.48f, 0.72f);
                        slot.MetaLbl.text = cdText;
                        slot.MetaLbl.style.color = new Color(0.76f, 0.78f, 0.82f);
                    }
                    if (slot.UsingProceduralSigil)
                        slot.IconImg.tintColor = new Color(0.52f, 0.54f, 0.58f, 0.82f);
                }
                else
                {
                    slot.CdCurtain.style.height = Length.Percent(0f);
                    slot.StateLbl.text = (!useCompactGrid && slot.IconImg.image == null) ? $"S{i + 1}" : "";
                    slot.CastBarBg.style.display = DisplayStyle.None;
                    Color readyColor = isUlt ? UltCrimsonColor : (useCompactGrid ? Color.Lerp(skPri, skSec, i >= LegacySkillSlotCount ? 0.35f : 0f) : pri);
                    SetBorderColor(slot.IconBox, readyColor);
                    if (useCompactGrid)
                    {
                        SetBorderColor(slot.SlotWrap, isUlt ? UltCrimsonColor : Color.Lerp(readyColor, new Color(0.95f, 0.86f, 0.66f), 0.20f));
                        slot.AccentBar.style.backgroundColor = readyColor;
                        slot.MetaLbl.text = isUlt ? "ULT" : $"S{i + 1}";
                        slot.MetaLbl.style.color = isUlt ? new Color(1.00f, 0.52f, 0.62f) : new Color(0.96f, 0.90f, 0.81f);
                    }
                    if (slot.UsingProceduralSigil)
                        slot.IconImg.tintColor = isUlt ? UltCastBaseColor : Color.Lerp(skPri, skSec, 0.28f);
                }

                string rawName = sk != null ? (isPt ? sk.NamePt : sk.NameEn) : $"S{i + 1}";
                slot.ShortNameLbl.text = CompactSkillLabel(rawName);
            }
        }

        private void SyncTelegraph(in PlanetaryTelegraphData tele, bool targetCardVisible, bool isPt, float dt)
        {
            if (!tele.Active || tele.Species == null || tele.Skill == null)
            {
                if (_telegraphBanner.style.display != DisplayStyle.None || _threatCanvas.style.display != DisplayStyle.None)
                {
                    _telegraphBanner.style.display = DisplayStyle.None;
                    _sigilImg.style.display = DisplayStyle.None;
                    _threatCanvas.Alpha = 0f;
                    _threatCanvas.style.display = DisplayStyle.None;
                    _threatCanvas.MarkDirtyRepaint();
                    _sigilAngleDeg = 0f;
                    _lastTelegraphIconPath = "";
                    _telegraphIconIsSigil = false;
                    _lastTelegraphMiniPath = "";
                    _lastTelegraphSigilPath = "";
                }
                return;
            }

            var species = tele.Species;
            var skill = tele.Skill;
            string speciesId = species.SpeciesId ?? "";
            bool isMiniBoss = StrategicMiniBossCatalog.IsStrategicMiniBossId(speciesId);
            Color pri = ParseHex(!string.IsNullOrEmpty(skill.PrimaryHex) ? skill.PrimaryHex : species.PrimaryHex, new Color(1.00f, 0.55f, 0.32f));
            Color sec = ParseHex(!string.IsNullOrEmpty(skill.SecondaryHex) ? skill.SecondaryHex : species.SecondaryHex, new Color(1.00f, 0.85f, 0.42f));

            bool wasHidden = _threatCanvas.style.display == DisplayStyle.None || _threatCanvas.Alpha <= 0.01f;
            float baseTop = targetCardVisible ? 238f : 64f;
            _telegraphBanner.style.display = DisplayStyle.Flex;
            _telegraphBanner.style.top = baseTop;
            _telegraphBanner.style.opacity = 1f;

            string iconPath = ResolveSkillIconPath(species, skill.SlotIndex, skill);
            string fallbackSigil = ResolveProceduralSigilPath(skill.SlotIndex, skill, skill.IsUltimate);
            string desiredIconKey = !string.IsNullOrEmpty(iconPath) ? iconPath : ("sigil:" + fallbackSigil);
            if (!string.Equals(_lastTelegraphIconPath, desiredIconKey, StringComparison.OrdinalIgnoreCase) || _telegraphIconImg.image == null)
            {
                _lastTelegraphIconPath = desiredIconKey;
                Texture2D icTex = LoadTex(iconPath);
                _telegraphIconIsSigil = false;
                if (icTex == null)
                {
                    icTex = LoadTex(fallbackSigil);
                    _telegraphIconIsSigil = icTex != null;
                }
                _telegraphIconImg.image = icTex;
                _telegraphIconImg.style.display = icTex != null ? DisplayStyle.Flex : DisplayStyle.None;
                _telegraphIconWrap.style.backgroundColor = (icTex != null && !_telegraphIconIsSigil)
                    ? new StyleColor(StyleKeyword.Null)
                    : new Color(0f, 0f, 0f, 0.96f);
            }
            _telegraphIconImg.tintColor = _telegraphIconIsSigil
                ? (skill.IsUltimate ? new Color(1.00f, 0.32f, 0.46f) : Color.Lerp(pri, sec, 0.25f))
                : Color.white;

            string miniPath = species.PortraitResourcePath ?? "";
            if (!string.Equals(_lastTelegraphMiniPath, miniPath, StringComparison.OrdinalIgnoreCase) || _telegraphMiniPortraitImg.image == null)
            {
                _lastTelegraphMiniPath = miniPath;
                Texture2D mpTex = LoadTex(miniPath);
                _telegraphMiniPortraitImg.image = mpTex;
                _telegraphMiniPortraitImg.style.display = mpTex != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (_telegraphMiniPortraitImg.parent != null)
                {
                    _telegraphMiniPortraitImg.parent.style.backgroundColor = mpTex != null
                        ? new StyleColor(StyleKeyword.Null)
                        : new Color(pri.r * 0.35f, pri.g * 0.35f, pri.b * 0.35f, 0.96f);
                }
            }
            SetBorderColor(_telegraphIconWrap, skill.IsUltimate ? new Color(1.00f, 0.32f, 0.46f) : pri);

            _telegraphAlertTagLbl.EnableInClassList("pm-telegraph-alert-tag--ult", skill.IsUltimate);
            _telegraphAlertTagLbl.text = skill.IsUltimate ? "ULTIMATE" : (isPt ? "AMEAÇA" : "INCOMING");

            string srcTitle = isMiniBoss ? (isPt ? species.TitlePt : species.TitleEn) : null;
            string srcName = !string.IsNullOrEmpty(srcTitle) ? srcTitle : (isPt ? species.NamePt : species.NameEn);
            _telegraphSourceLbl.text = $"{srcName} · {Mathf.Max(0f, SafeFinite(tele.DistanceMeters)):0} m";

            string skillName = isPt ? skill.NamePt : skill.NameEn;
            _telegraphTitleLbl.text = (skillName ?? "").ToUpperInvariant();

            float castPct = SafeClamp01(tele.CastProgress01);
            _telegraphBarFill.style.width = Length.Percent(castPct * 100f);
            _telegraphBarFill.style.backgroundColor = skill.IsUltimate
                ? Color.Lerp(pri, new Color(1.00f, 0.24f, 0.40f), castPct)
                : Color.Lerp(pri, sec, castPct * 0.65f);

            string hint = isPt ? skill.CounterplayHintPt : skill.CounterplayHintEn;
            string fullHint = string.IsNullOrEmpty(hint)
                ? (isPt ? "✦ Esquive lateralmente antes do impacto" : "✦ Strafe laterally before impact")
                : $"✦ {hint}";
            _telegraphHintLbl.text = fullHint;
            _telegraphHintLbl.tooltip = fullHint;

            if (skill.StatusEffect != StatusEffectType.None)
            {
                _telegraphEffectLbl.style.display = DisplayStyle.Flex;
                _telegraphEffectLbl.text = PlanetaryMonsterCatalog.FormatStatusLabel(skill.StatusEffect, isPt);
            }
            else
            {
                _telegraphEffectLbl.style.display = DisplayStyle.None;
            }

            // Rotating PNG sigil in background stage (with graceful fallback to archetype sigil if custom path fails)
            string primarySigilPath = !string.IsNullOrEmpty(species.SigilResourcePath)
                ? species.SigilResourcePath
                : ResolveFallbackSigilPath(skill.UxArchetype);
            if (!string.Equals(_lastTelegraphSigilPath, primarySigilPath, StringComparison.OrdinalIgnoreCase) || _sigilImg.image == null)
            {
                Texture2D sigilTex = LoadTex(primarySigilPath);
                if (sigilTex == null && !string.IsNullOrEmpty(species.SigilResourcePath))
                    sigilTex = LoadTex(ResolveFallbackSigilPath(skill.UxArchetype));
                _lastTelegraphSigilPath = primarySigilPath;
                _sigilImg.image = sigilTex;
            }

            if (_sigilImg.image != null)
            {
                _sigilImg.style.display = DisplayStyle.Flex;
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

            // Fullscreen Painter2D archetype choreography (only rebuild mesh when animating or state changes)
            bool needsRepaint = dt > 0f
                || wasHidden
                || _threatCanvas.Archetype != skill.UxArchetype
                || _threatCanvas.IsUltimate != skill.IsUltimate
                || _threatCanvas.Primary != pri
                || _threatCanvas.Secondary != sec
                || Mathf.Abs(_threatCanvas.CastProgress01 - castPct) > 0.0005f;

            _threatCanvas.style.display = DisplayStyle.Flex;
            _threatCanvas.Archetype = skill.UxArchetype;
            _threatCanvas.Primary = pri;
            _threatCanvas.Secondary = sec;
            _threatCanvas.CastProgress01 = castPct;
            _threatCanvas.Alpha = 1f;
            _threatCanvas.TimeSec = _animClock;
            _threatCanvas.IsUltimate = skill.IsUltimate;
            if (needsRepaint)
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

                string iconPath = d.SkillIconResourcePath ?? "";
                if (!string.Equals(pill.CachedIconPath, iconPath, StringComparison.OrdinalIgnoreCase) || pill.Icon.image == null)
                {
                    pill.CachedIconPath = iconPath;
                    Texture2D dTex = LoadTex(iconPath);
                    pill.Icon.image = dTex;
                    pill.Icon.style.display = dTex != null ? DisplayStyle.Flex : DisplayStyle.None;
                    pill.Root.style.backgroundColor = dTex != null
                        ? new StyleColor(StyleKeyword.Null)
                        : new Color(acc.r * 0.22f, acc.g * 0.22f, acc.b * 0.22f, 0.94f);
                }

                pill.NameLbl.text = PlanetaryMonsterCatalog.FormatStatusLabel(d.Effect, isPt);
                pill.TimeLbl.text = $"{Mathf.Max(0f, SafeFinite(d.RemainingSec)):0.0}s";
                float frac = d.TotalDurationSec > 0.01f ? SafeClamp01(d.RemainingSec / d.TotalDurationSec) : 0f;
                pill.TimerFill.style.width = Length.Percent(frac * 100f);
                pill.TimerFill.style.backgroundColor = acc;
            }

            for (int i = renderCount; i < _debuffPool.Count; i++)
                _debuffPool[i].Root.style.display = DisplayStyle.None;

            if (_debuffMoreLbl != null)
            {
                if (count > 6)
                {
                    _debuffMoreLbl.text = $"+{count - 6}";
                    _debuffMoreLbl.style.display = DisplayStyle.Flex;
                    _debuffMoreLbl.BringToFront();
                }
                else
                {
                    _debuffMoreLbl.style.display = DisplayStyle.None;
                }
            }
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
                case PlanetaryMonsterSkillUxArchetype.MawCrownDevourer:
                    return StrategicMiniBossCatalog.SigilFauces;
                case PlanetaryMonsterSkillUxArchetype.TwinSkullOssuary:
                    return StrategicMiniBossCatalog.SigilOssario;
                case PlanetaryMonsterSkillUxArchetype.CrimsonScorpionArchon:
                    return StrategicMiniBossCatalog.SigilCarmesim;
                case PlanetaryMonsterSkillUxArchetype.VolcanicBasaltHound:
                    return StrategicMiniBossCatalog.SigilBasalto;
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

        private static string ResolveProceduralSigilPath(int slotIndex, PlanetaryMonsterSkillDef sk, bool isUlt)
        {
            if (isUlt)
                return ProceduralSigilClockRay;
            if (sk != null)
            {
                switch (sk.DeliveryKind)
                {
                    case PlanetaryMonsterSkillDelivery.GroundNova:
                    case PlanetaryMonsterSkillDelivery.HazardZone:
                    case PlanetaryMonsterSkillDelivery.WardBastion:
                    case PlanetaryMonsterSkillDelivery.VortexPull:
                        return ProceduralSigilSafePocket;
                    case PlanetaryMonsterSkillDelivery.ProjectileVolley:
                    case PlanetaryMonsterSkillDelivery.ConeBreath:
                    case PlanetaryMonsterSkillDelivery.LungeRush:
                    case PlanetaryMonsterSkillDelivery.MultiBeam:
                        return ProceduralSigilSweepingBeam;
                }
            }
            return (slotIndex % 2 == 0) ? ProceduralSigilSafePocket : ProceduralSigilSweepingBeam;
        }

        private static string ResolveSkillIconPath(PlanetaryMonsterSpeciesDef species, int slotIndex, PlanetaryMonsterSkillDef sk)
        {
            if (sk != null && !string.IsNullOrEmpty(sk.IconResourcePath))
                return sk.IconResourcePath;
            if (slotIndex < 0 || slotIndex >= LegacySkillSlotCount)
                return "";
            string speciesId = species != null ? (species.SpeciesId ?? "") : "";
            if (StrategicMiniBossCatalog.IsStrategicMiniBossId(speciesId))
                return StrategicMiniBossCatalog.GetSkillIconResourcePath(speciesId, slotIndex);
            return PlanetaryMonsterCatalog.GetSkillIconResourcePath(speciesId, slotIndex);
        }

        private static float GetSkillCooldown01(in PlanetaryTargetCardData data, int slotIndex)
        {
            switch (slotIndex)
            {
                case 0: return data.Skill0Cooldown01;
                case 1: return data.Skill1Cooldown01;
                case 2: return data.Skill2Cooldown01;
                case 3: return data.Skill3Cooldown01;
                case 4: return data.Skill4Cooldown01;
                case 5: return data.Skill5Cooldown01;
                default: return 0f;
            }
        }

        private static bool GetSkillReady(in PlanetaryTargetCardData data, int slotIndex)
        {
            switch (slotIndex)
            {
                case 0: return data.Skill0Ready;
                case 1: return data.Skill1Ready;
                case 2: return data.Skill2Ready;
                case 3: return data.Skill3Ready;
                case 4: return data.Skill4Ready;
                case 5: return data.Skill5Ready;
                default: return true;
            }
        }

        private static float SafeFinite(float val)
        {
            return (float.IsNaN(val) || float.IsInfinity(val)) ? 0f : val;
        }

        private static float SafeClamp01(float val)
        {
            return (float.IsNaN(val) || float.IsInfinity(val)) ? 0f : Mathf.Clamp01(val);
        }

        private static string FormatCompact(float val)
        {
            float v = Mathf.Max(0f, SafeFinite(val));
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

        private static void ClearBorderColor(VisualElement el)
        {
            if (el == null) return;
            el.style.borderTopColor = StyleKeyword.Null;
            el.style.borderBottomColor = StyleKeyword.Null;
            el.style.borderLeftColor = StyleKeyword.Null;
            el.style.borderRightColor = StyleKeyword.Null;
        }

        private static Texture2D LoadTex(string resPath)
        {
            if (string.IsNullOrEmpty(resPath)) return null;
            if (TexCache.TryGetValue(resPath, out var cached))
            {
                if (ReferenceEquals(cached, null)) return null;
                if (cached != null) return cached;
            }
            var tex = Resources.Load<Texture2D>(resPath);
            TexCache[resPath] = tex != null ? tex : null;
            return tex;
        }

        public static void ClearTextureCache()
        {
            TexCache.Clear();
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }

        public void Dispose()
        {
            SetTargetCardVisible(false);
            if (_threatCanvas != null)
            {
                _threatCanvas.Detach();
                _threatCanvas = null;
            }
            if (_root != null)
            {
                _root.RemoveFromHierarchy();
                _root = null;
            }
            _debuffPool.Clear();
            _renderedTargetSpeciesId = "";
            _renderedTargetSkillCount = 0;
            _lastTelegraphIconPath = "";
            _telegraphIconIsSigil = false;
            _lastTelegraphMiniPath = "";
            _lastTelegraphSigilPath = "";
            _sigilAngleDeg = 0f;
            _animClock = 0f;

            _targetWrap = null;
            _targetPortraitImg = null;
            _targetPortraitBezelImg = null;
            _tierBadgeLbl = null;
            _levelPillLbl = null;
            _distPillLbl = null;
            _targetNameLbl = null;
            _wardTagLbl = null;
            _wardBg = null;
            _wardFill = null;
            _wardValLbl = null;
            _hpFill = null;
            _hpValLbl = null;
            _apexGridBackdrop = null;
            Array.Clear(_skillSlots, 0, _skillSlots.Length);

            _sigilImg = null;
            _telegraphBanner = null;
            _telegraphIconWrap = null;
            _telegraphIconImg = null;
            _telegraphMiniPortraitImg = null;
            _telegraphAlertTagLbl = null;
            _telegraphSourceLbl = null;
            _telegraphTitleLbl = null;
            _telegraphBarFill = null;
            _telegraphHintLbl = null;
            _telegraphEffectLbl = null;
            _debuffRow = null;
            _debuffMoreLbl = null;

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

            if (_countedActive)
            {
                _countedActive = false;
                _activeInstances = Mathf.Max(0, _activeInstances - 1);
                if (_activeInstances == 0)
                    TexCache.Clear();
            }
        }
    }
}
