using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Estado em tempo real de cada uma das habilidades exclusivas de um Drive Boss (ate 6; 3 em mini-bosses).
    /// </summary>
    public struct DriveBossSkillSlotState
    {
        public int SlotIndex;
        public float CooldownRemaining;
        public float CooldownTotal;
        public bool IsCasting;
        public bool IsUnlocked;
        public bool JustBecameReady;
    }

    /// <summary>
    /// Estado consolidado do cartão superior de comando do Drive Boss (HP, ghost trail, Ward, fase, fúria, morte e respawn).
    /// </summary>
    public struct DriveBossCardState
    {
        public string BossId;
        public string DisplayName;
        public string PhaseLabel;
        public int Level;
        public float CurrentHp;
        public float MaxHp;
        public float GhostHp01;
        public float WardPct01;
        public int PhaseNumber; // 1..3
        public bool IsEnraged;
        public bool IsDying;
        public bool IsRespawning;
        public float RespawnRemainingSec;
        public DriveBossSkillSlotState[] SkillStates; // ate 6 (3 para mini-bosses)
    }

    /// <summary>
    /// Estado do banner de telemetria/conjuração e anúncios dramáticos de fase/fúria/derrota/renascimento.
    /// </summary>
    public struct DriveBossTelegraphState
    {
        public bool Active;
        public string BossId;
        public int SkillSlotIndex;
        public string SkillName;
        public string SourceTitle;
        public string CounterplayHint;
        public float Progress01;
        public float RemainingSec;
        public bool IsUltimate;
        public DriveBossDeliveryKind DeliveryKind;
        public string PrimaryHex;
        public string SecondaryHex;
        public string AnnouncementTitle;
        public bool IsPhaseAnnouncement;
        public string UltPatternKey;
    }

    /// <summary>
    /// Estado de um debuff ativo aplicado pelo Drive Boss no jogador.
    /// </summary>
    public struct DriveBossDebuffState
    {
        public string Label;
        public float RemainingSec;
        public string AccentHex;
        public string IconPath;
    }

    /// <summary>
    /// Overlay AAA em UI Toolkit dedicado aos Drive Bosses e Mini-Bosses (alinhado 1:1 com <c>DriveBossSkillUx.uss</c>):
    /// 1) Cartão superior de comando (860x169, topo-centro) em obsidiana/ouro com retrato circular, bezel PNG,
    ///    barra de HP + trilha fantasma + marcadores de fase (65% / 30%) + trilha de escudo (Ward) +
    ///    ate 6 pílulas horizontais ornamentadas de skills (nome, tag S1..S5/ULT, varredura de recarga e
    ///    realce de conjuração/pronto — estritamente nao clicavel e sem miniaturas quadradas de skill).
    /// 2) Banner de conjuração/anúncio (Fase, Enfurecido, Derrotado, Renascido) + sigilo PNG rotativo +
    ///    faixa procedural de instrucao segura/perigo para ultimates + dica de contra-ataque e descrição ativa.
    /// 3) Canvas Painter2D em tela cheia com geometria de telegrafo por tipo de entrega e onda de troca de fase.
    /// 4) Faixa inferior de até 6 pílulas de debuffs em pool pré-alocado (zero alocações por frame em regime estável).
    /// </summary>
    public sealed class DriveBossSkillUxOverlay : IDisposable
    {
        private const int SkillSlotCount = 6;
        private const int MaxDebuffPills = 6;
        private const float SigilSpinDegNormal = 24f;
        private const float SigilSpinDegUlt = 44f;
        private const float ReadyFlashDurationSec = 0.55f;
        private const float PhaseShockwaveDurationSec = 0.95f;
        private const float MaxPopScale = 1.06f; // Estritamente <= 1.12 e sem sobrepor vizinhos de 6 slots

        private const string StyleSheetResourcePath = "UI/DriveBossSkillUx";
        private const string FramePortraitBezelPath = "Textures/UI/DriveBosses/Frames/frame_db_portrait_bezel";
        private const string FrameTelegraphBannerPath = "Textures/UI/DriveBosses/Frames/frame_db_telegraph_banner";

        private static readonly Color DefaultPrimary = new Color(0.95f, 0.72f, 0.25f, 1f);
        private static readonly Color DefaultSecondary = new Color(0.88f, 0.28f, 0.36f, 1f);
        private static readonly Color NeutralObsidianBg = new Color(0.03f, 0.03f, 0.03f, 0.94f);
        private static readonly Color NeutralPillBg = new Color(0.04f, 0.04f, 0.04f, 0.92f);
        private static readonly Color GoldAccent = new Color(0.96f, 0.80f, 0.36f, 1f);
        private static readonly Color EnrageAccent = new Color(0.96f, 0.24f, 0.28f, 1f);
        private static readonly Color Phase3Accent = new Color(0.98f, 0.42f, 0.22f, 1f);
        private static readonly Color DeadSlate = new Color(0.42f, 0.42f, 0.42f, 0.86f);
        private static readonly Color RespawnAccent = new Color(0.92f, 0.76f, 0.34f, 1f);
        private static readonly Color CooldownBorder = new Color(0.44f, 0.44f, 0.44f, 0.52f);
        private static readonly Color LockedBorder = new Color(0.28f, 0.28f, 0.28f, 0.48f);
        private static readonly Color SafePocketAccent = new Color(0.17f, 0.91f, 0.63f, 1f);
        private static readonly Color SweepLineAccent = new Color(1.00f, 0.62f, 0.17f, 1f);
        private static readonly Color ClockRaysAccent = new Color(1.00f, 0.30f, 0.43f, 1f);
        private static readonly Color ShockRingAccent = new Color(1.00f, 0.42f, 0.29f, 1f);
        private static readonly Color MultiBeatAccent = new Color(1.00f, 0.36f, 0.48f, 1f);

        private static readonly string[] DefaultSlotKeys = { "S1", "S2", "S3", "S4", "S5", "ULT" };

        private static readonly Dictionary<string, Texture2D> TexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static int _cacheEpoch;
        private static int _activeInstances;
        private static int _visibleBossCardCount;

        public static bool IsAnyBossCardVisible => _visibleBossCardCount > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticStateOnSubsystemRegistration()
        {
            ClearTextureCache();
            _activeInstances = 0;
            _visibleBossCardCount = 0;
        }

        public static void ClearTextureCache()
        {
            TexCache.Clear();
            _cacheEpoch++;
        }

        private sealed class DriveBossTelegraphCanvas : VisualElement
        {
            public bool TelegraphActive;
            public DriveBossDeliveryKind DeliveryKind;
            public Color Primary = DefaultPrimary;
            public Color Secondary = DefaultSecondary;
            public float Progress01;
            public float Alpha;
            public float TimeSec;
            public bool IsUltimate;
            public bool IsEnraged;
            public float ShockwaveProgress01; // 0 = inativo, >0..1 = varredura radial de troca de fase
            public Color ShockwaveColor = GoldAccent;

            public DriveBossTelegraphCanvas()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("db-telegraph-canvas");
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
                if (w < 64f || h < 64f) return;

                bool drawTelegraph = TelegraphActive && Alpha > 0.01f;
                bool drawShockwave = ShockwaveProgress01 > 0.001f && ShockwaveProgress01 < 0.999f;
                bool drawEnrage = IsEnraged;
                if (!drawTelegraph && !drawShockwave && !drawEnrage) return;

                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;

                float cx = w * 0.5f;
                float cy = h * 0.5f;
                float minDim = Mathf.Min(w, h);
                float t = Mathf.Clamp01(Progress01);
                float wrappedTime = Mathf.Repeat(TimeSec, 3600f);

                if (drawEnrage)
                    DrawEnrageCorners(p, w, h, minDim, wrappedTime);

                if (drawTelegraph)
                {
                    float a = Mathf.Clamp01(Alpha);
                    float pulse = 0.85f + 0.15f * Mathf.Sin(wrappedTime * (IsUltimate ? 12.8f : 7.2f));
                    float maxStroke = IsUltimate ? 1.0f : 0.86f;

                    Color c1 = new Color(Primary.r, Primary.g, Primary.b, a * 0.60f * maxStroke * pulse);
                    Color c2 = new Color(Secondary.r, Secondary.g, Secondary.b, a * 0.48f * maxStroke);
                    Color cSoft = new Color(Primary.r, Primary.g, Primary.b, a * 0.22f);
                    Color cWhite = new Color(0.98f, 0.96f, 0.92f, a * 0.54f * pulse);

                    switch (DeliveryKind)
                    {
                        case DriveBossDeliveryKind.SlamRing:
                            DrawSlamRing(p, cx, cy, minDim, t, wrappedTime, c1, c2, cSoft, cWhite);
                            break;
                        case DriveBossDeliveryKind.FrontalCone:
                            DrawFrontalCone(p, cx, cy, minDim, t, wrappedTime, c1, c2, cSoft, cWhite);
                            break;
                        case DriveBossDeliveryKind.LineBeam:
                            DrawLineBeam(p, h, cx, cy, minDim, t, wrappedTime, c1, c2, cSoft, cWhite);
                            break;
                        case DriveBossDeliveryKind.MeteorDrop:
                            DrawMeteorDrop(p, cx, cy, minDim, t, wrappedTime, c1, c2, cSoft, cWhite);
                            break;
                        case DriveBossDeliveryKind.RadialNova:
                            DrawRadialNova(p, cx, cy, minDim, t, wrappedTime, c1, c2, cSoft, cWhite);
                            break;
                        case DriveBossDeliveryKind.GapCloseStrike:
                            DrawGapCloseStrike(p, cx, cy, minDim, t, wrappedTime, c1, c2, cSoft, cWhite);
                            break;
                        case DriveBossDeliveryKind.WardBarrier:
                            DrawWardBarrier(p, cx, cy, minDim, t, wrappedTime, c1, c2, cSoft, cWhite);
                            break;
                        case DriveBossDeliveryKind.SummonPulse:
                            DrawSummonPulse(p, cx, cy, minDim, t, wrappedTime, c1, c2, cSoft, cWhite);
                            break;
                        default:
                            DrawSlamRing(p, cx, cy, minDim, t, wrappedTime, c1, c2, cSoft, cWhite);
                            break;
                    }
                }

                if (drawShockwave)
                    DrawPhaseShockwave(p, w, h, cx, cy, ShockwaveProgress01, ShockwaveColor);
            }

            private static void DrawEnrageCorners(Painter2D p, float w, float h, float minDim, float timeSec)
            {
                float beatA = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(timeSec * 5.2f)), 4f);
                float beatB = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(timeSec * 5.2f - 0.55f)), 6f);
                float beat = Mathf.Clamp01(0.28f + 0.52f * beatA + 0.35f * beatB);
                float arm = minDim * 0.085f;
                float pad = 16f;

                p.lineWidth = 2.6f + beat * 1.4f;
                p.strokeColor = new Color(EnrageAccent.r, EnrageAccent.g, EnrageAccent.b, 0.24f + beat * 0.32f);

                p.BeginPath();
                p.MoveTo(new Vector2(pad, pad + arm));
                p.LineTo(new Vector2(pad, pad));
                p.LineTo(new Vector2(pad + arm, pad));
                p.Stroke();

                p.BeginPath();
                p.MoveTo(new Vector2(w - pad - arm, pad));
                p.LineTo(new Vector2(w - pad, pad));
                p.LineTo(new Vector2(w - pad, pad + arm));
                p.Stroke();

                p.BeginPath();
                p.MoveTo(new Vector2(pad, h - pad - arm));
                p.LineTo(new Vector2(pad, h - pad));
                p.LineTo(new Vector2(pad + arm, h - pad));
                p.Stroke();

                p.BeginPath();
                p.MoveTo(new Vector2(w - pad - arm, h - pad));
                p.LineTo(new Vector2(w - pad, h - pad));
                p.LineTo(new Vector2(w - pad, h - pad - arm));
                p.Stroke();
            }

            private static void DrawSlamRing(
                Painter2D p, float cx, float cy, float minDim, float t, float timeSec,
                Color c1, Color c2, Color cSoft, Color cWhite)
            {
                float outerR = minDim * (0.28f + 0.14f * t);
                float innerR = minDim * (0.22f + 0.06f * t);

                p.lineWidth = 3.2f;
                p.strokeColor = c1;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), outerR, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                p.lineWidth = 2.0f;
                p.strokeColor = c2;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), innerR, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                float waveR = Mathf.Lerp(innerR, outerR, Mathf.Repeat(timeSec * 0.9f + t, 1f));
                p.lineWidth = 1.6f;
                p.strokeColor = cWhite;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), waveR, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                for (int i = 0; i < 12; i++)
                {
                    float ang = i * (Mathf.PI * 2f / 12f) + timeSec * 0.18f;
                    Vector2 p0 = Polar(cx, cy, ang, innerR * 0.96f);
                    Vector2 p1 = Polar(cx, cy, ang, outerR + minDim * 0.03f);
                    p.lineWidth = i % 3 == 0 ? 2.6f : 1.4f;
                    p.strokeColor = i % 3 == 0 ? cWhite : cSoft;
                    p.BeginPath();
                    p.MoveTo(p0);
                    p.LineTo(p1);
                    p.Stroke();
                }
            }

            private static void DrawFrontalCone(
                Painter2D p, float cx, float cy, float minDim, float t, float timeSec,
                Color c1, Color c2, Color cSoft, Color cWhite)
            {
                Vector2 apex = new Vector2(cx, cy - minDim * 0.12f);
                float maxR = minDim * (0.34f + 0.12f * t);
                float halfDeg = 34f + 6f * t;
                float startDeg = 90f - halfDeg;
                float endDeg = 90f + halfDeg;
                float startRad = startDeg * Mathf.Deg2Rad;
                float endRad = endDeg * Mathf.Deg2Rad;

                Vector2 leftEnd = new Vector2(apex.x + Mathf.Cos(endRad) * maxR, apex.y + Mathf.Sin(endRad) * maxR);
                Vector2 rightEnd = new Vector2(apex.x + Mathf.Cos(startRad) * maxR, apex.y + Mathf.Sin(startRad) * maxR);

                p.fillColor = cSoft;
                p.BeginPath();
                p.MoveTo(apex);
                p.LineTo(rightEnd);
                p.Arc(apex, maxR, startDeg, endDeg);
                p.ClosePath();
                p.Fill();

                p.lineWidth = 3.2f;
                p.strokeColor = c1;
                p.BeginPath();
                p.MoveTo(leftEnd);
                p.LineTo(apex);
                p.LineTo(rightEnd);
                p.Stroke();

                p.lineWidth = 3.0f;
                p.strokeColor = c2;
                p.BeginPath();
                p.Arc(apex, maxR, startDeg, endDeg);
                p.Stroke();

                for (int k = 1; k <= 3; k++)
                {
                    float frac = Mathf.Repeat(k * 0.33f + t * 0.6f + timeSec * 0.25f, 1f);
                    float r = maxR * (0.28f + frac * 0.68f);
                    p.lineWidth = 2.0f;
                    p.strokeColor = k == 3 ? cWhite : c1;
                    p.BeginPath();
                    p.Arc(apex, r, startDeg + 4f, endDeg - 4f);
                    p.Stroke();
                }
            }

            private static void DrawLineBeam(
                Painter2D p, float h, float cx, float cy, float minDim, float t, float timeSec,
                Color c1, Color c2, Color cSoft, Color cWhite)
            {
                float halfWidth = minDim * Mathf.Lerp(0.095f, 0.036f, t);
                float leftX = cx - halfWidth;
                float rightX = cx + halfWidth;

                p.lineWidth = 2.6f;
                p.strokeColor = c1;
                p.BeginPath();
                p.MoveTo(new Vector2(leftX, h * 0.14f));
                p.LineTo(new Vector2(leftX, h * 0.88f));
                p.MoveTo(new Vector2(rightX, h * 0.14f));
                p.LineTo(new Vector2(rightX, h * 0.88f));
                p.Stroke();

                p.lineWidth = 1.6f + t * 3.4f;
                p.strokeColor = t > 0.72f ? cWhite : c2;
                p.BeginPath();
                p.MoveTo(new Vector2(cx, h * 0.14f));
                p.LineTo(new Vector2(cx, h * 0.88f));
                p.Stroke();

                for (int i = 0; i < 6; i++)
                {
                    float u = Mathf.Repeat(i / 6f + timeSec * 0.55f, 1f);
                    float y = Mathf.Lerp(h * 0.16f, h * 0.86f, u);
                    float tickW = halfWidth * (0.85f + 0.15f * Mathf.Sin(timeSec * 8f + i));
                    p.lineWidth = 1.6f;
                    p.strokeColor = i % 2 == 0 ? cSoft : c1;
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - tickW, y));
                    p.LineTo(new Vector2(cx + tickW, y));
                    p.Stroke();
                }

                DrawDiamond(p, new Vector2(cx, cy), 10f + 10f * t, cWhite, true, 1.4f);
            }

            private static void DrawMeteorDrop(
                Painter2D p, float cx, float cy, float minDim, float t, float timeSec,
                Color c1, Color c2, Color cSoft, Color cWhite)
            {
                float outerR = minDim * 0.30f;
                float closeR = minDim * Mathf.Lerp(0.38f, 0.11f, t);

                p.lineWidth = 2.8f;
                p.strokeColor = c1;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), outerR, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                p.lineWidth = 2.4f;
                p.strokeColor = t > 0.70f ? cWhite : c2;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), closeR, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                p.lineWidth = 1.6f;
                p.strokeColor = cSoft;
                p.BeginPath();
                p.MoveTo(new Vector2(cx - outerR * 1.15f, cy));
                p.LineTo(new Vector2(cx + outerR * 1.15f, cy));
                p.MoveTo(new Vector2(cx, cy - outerR * 1.15f));
                p.LineTo(new Vector2(cx, cy + outerR * 1.15f));
                p.Stroke();

                for (int m = 0; m < 3; m++)
                {
                    float offsetX = (m - 1) * minDim * 0.14f;
                    float u = Mathf.Repeat(t * 0.95f + m * 0.28f + timeSec * 0.18f, 1f);
                    Vector2 head = new Vector2(
                        cx + offsetX - Mathf.Lerp(minDim * 0.18f, 0f, u),
                        cy - Mathf.Lerp(minDim * 0.42f, -minDim * 0.02f, u));
                    Vector2 tail = head + new Vector2(-minDim * 0.08f, -minDim * 0.14f);
                    p.lineWidth = m == 1 ? 3.2f : 2.0f;
                    p.strokeColor = m == 1 ? cWhite : c1;
                    p.BeginPath();
                    p.MoveTo(tail);
                    p.LineTo(head);
                    p.Stroke();
                    DrawDiamond(p, head, m == 1 ? 8f : 5.5f, c2, true, 1.2f);
                }
            }

            private static void DrawRadialNova(
                Painter2D p, float cx, float cy, float minDim, float t, float timeSec,
                Color c1, Color c2, Color cSoft, Color cWhite)
            {
                float rBase = minDim * (0.27f + 0.10f * t);
                DrawPolygonOutline(p, new Vector2(cx, cy), rBase, 8, timeSec * 22f, c1, 2.8f);
                DrawPolygonOutline(p, new Vector2(cx, cy), rBase * 0.84f, 8, -timeSec * 30f + 22.5f, c2, 1.8f);

                p.lineWidth = 2.0f;
                p.strokeColor = cSoft;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), rBase * 1.14f, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                for (int i = 0; i < 12; i++)
                {
                    float ang = i * (Mathf.PI * 2f / 12f) + timeSec * 0.24f;
                    Vector2 p0 = Polar(cx, cy, ang, minDim * 0.18f);
                    Vector2 p1 = Polar(cx, cy, ang, minDim * (0.34f + 0.12f * t + (i % 2 == 0 ? 0.04f : 0f)));
                    p.lineWidth = i % 2 == 0 ? 2.8f : 1.6f;
                    p.strokeColor = i % 2 == 0 ? cWhite : c1;
                    p.BeginPath();
                    p.MoveTo(p0);
                    p.LineTo(p1);
                    p.Stroke();
                }
            }

            private static void DrawGapCloseStrike(
                Painter2D p, float cx, float cy, float minDim, float t, float timeSec,
                Color c1, Color c2, Color cSoft, Color cWhite)
            {
                float spread = minDim * Mathf.Lerp(0.42f, 0.18f, t);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        float xOff = side * (spread + k * minDim * 0.05f);
                        Vector2 top = new Vector2(cx + xOff, cy - minDim * 0.18f);
                        Vector2 mid = new Vector2(cx + xOff - side * minDim * 0.09f, cy);
                        Vector2 bot = new Vector2(cx + xOff, cy + minDim * 0.18f);
                        p.lineWidth = k == 0 ? 3.4f : 2.0f;
                        p.strokeColor = k == 0 ? c1 : c2;
                        p.BeginPath();
                        p.MoveTo(top);
                        p.LineTo(mid);
                        p.LineTo(bot);
                        p.Stroke();
                    }
                }

                float slashLen = minDim * (0.14f + 0.08f * t);
                p.lineWidth = 2.6f;
                p.strokeColor = t > 0.65f ? cWhite : cSoft;
                p.BeginPath();
                p.MoveTo(new Vector2(cx - slashLen, cy - slashLen * 0.65f));
                p.LineTo(new Vector2(cx + slashLen, cy + slashLen * 0.65f));
                p.MoveTo(new Vector2(cx + slashLen, cy - slashLen * 0.65f));
                p.LineTo(new Vector2(cx - slashLen, cy + slashLen * 0.65f));
                p.Stroke();

                float pulseR = minDim * (0.14f + 0.04f * Mathf.Sin(timeSec * 8f));
                p.lineWidth = 1.6f;
                p.strokeColor = cSoft;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), pulseR, 0f, 360f);
                p.ClosePath();
                p.Stroke();
            }

            private static void DrawWardBarrier(
                Painter2D p, float cx, float cy, float minDim, float t, float timeSec,
                Color c1, Color c2, Color cSoft, Color cWhite)
            {
                float r = minDim * (0.28f + 0.03f * Mathf.Sin(timeSec * 4.5f));
                DrawPolygonOutline(p, new Vector2(cx, cy), r, 6, 30f + timeSec * 12f, c1, 3.2f);
                DrawPolygonOutline(p, new Vector2(cx, cy), r * 0.88f, 6, 30f - timeSec * 9f, c2, 1.8f);

                p.lineWidth = 2.0f;
                p.strokeColor = cSoft;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), r * 1.10f, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                float sweepStart = Mathf.Repeat(timeSec * 36f, 360f);
                float span = 120f * Mathf.Max(0.2f, t);
                p.lineWidth = 3.0f;
                p.strokeColor = cWhite;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), r * 1.10f, sweepStart, sweepStart + span);
                p.Stroke();
                float opp = Mathf.Repeat(sweepStart + 180f, 360f);
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), r * 1.10f, opp, opp + span);
                p.Stroke();
            }

            private static void DrawSummonPulse(
                Painter2D p, float cx, float cy, float minDim, float t, float timeSec,
                Color c1, Color c2, Color cSoft, Color cWhite)
            {
                float orbitR = minDim * (0.31f + 0.03f * t);
                Vector2 n0 = Polar(cx, cy, -Mathf.PI * 0.5f + timeSec * 0.48f, orbitR);
                Vector2 n1 = Polar(cx, cy, -Mathf.PI * 0.5f + Mathf.PI * 2f / 3f + timeSec * 0.48f, orbitR);
                Vector2 n2 = Polar(cx, cy, -Mathf.PI * 0.5f + Mathf.PI * 4f / 3f + timeSec * 0.48f, orbitR);

                p.lineWidth = 1.8f;
                p.strokeColor = cSoft;
                p.BeginPath();
                p.MoveTo(n0);
                p.LineTo(n1);
                p.LineTo(n2);
                p.ClosePath();
                p.Stroke();

                p.lineWidth = 2.0f;
                p.strokeColor = c1;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), orbitR, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                float ripple = Mathf.Repeat(timeSec * 0.65f + t, 1f);
                p.lineWidth = 1.8f;
                p.strokeColor = c2;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), orbitR * (0.4f + ripple * 0.85f), 0f, 360f);
                p.ClosePath();
                p.Stroke();

                DrawNodeCircle(p, n0, 18f + 6f * t, c1, cWhite);
                DrawNodeCircle(p, n1, 18f + 6f * t, c2, cWhite);
                DrawNodeCircle(p, n2, 18f + 6f * t, c1, cWhite);
            }

            private static void DrawPhaseShockwave(
                Painter2D p, float w, float h, float cx, float cy, float progress01, Color col)
            {
                float maxR = Mathf.Sqrt(w * w + h * h) * 0.56f;
                float eased = 1f - Mathf.Pow(1f - progress01, 2.6f);
                float alpha = Mathf.Clamp01(1f - progress01);

                float mainR = maxR * (0.08f + 0.92f * eased);
                p.lineWidth = Mathf.Lerp(14f, 2f, progress01);
                p.strokeColor = new Color(col.r, col.g, col.b, alpha * 0.68f);
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), mainR, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                float echoProgress = Mathf.Clamp01((progress01 - 0.14f) / 0.86f);
                if (echoProgress > 0.001f)
                {
                    float echoR = maxR * (0.05f + 0.82f * (1f - Mathf.Pow(1f - echoProgress, 2.2f)));
                    p.lineWidth = Mathf.Lerp(6f, 1.5f, echoProgress);
                    p.strokeColor = new Color(0.98f, 0.95f, 0.88f, (1f - echoProgress) * 0.52f);
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), echoR, 0f, 360f);
                    p.ClosePath();
                    p.Stroke();
                }
            }

            private static void DrawNodeCircle(Painter2D p, Vector2 center, float radius, Color ringCol, Color coreCol)
            {
                p.lineWidth = 2.4f;
                p.strokeColor = ringCol;
                p.BeginPath();
                p.Arc(center, radius, 0f, 360f);
                p.ClosePath();
                p.Stroke();

                p.fillColor = coreCol;
                p.BeginPath();
                p.Arc(center, 4.5f, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            private static void DrawPolygonOutline(
                Painter2D p, Vector2 center, float radius, int sides, float rotDeg, Color col, float width)
            {
                if (sides < 3) return;
                float rotRad = rotDeg * Mathf.Deg2Rad;
                p.lineWidth = width;
                p.strokeColor = col;
                p.BeginPath();
                for (int i = 0; i < sides; i++)
                {
                    float ang = rotRad + i * (Mathf.PI * 2f / sides);
                    Vector2 pt = new Vector2(center.x + Mathf.Cos(ang) * radius, center.y + Mathf.Sin(ang) * radius);
                    if (i == 0) p.MoveTo(pt);
                    else p.LineTo(pt);
                }
                p.ClosePath();
                p.Stroke();
            }

            private static void DrawDiamond(
                Painter2D p, Vector2 center, float halfSize, Color col, bool filled, float strokeWidth)
            {
                Vector2 top = new Vector2(center.x, center.y - halfSize);
                Vector2 right = new Vector2(center.x + halfSize, center.y);
                Vector2 bot = new Vector2(center.x, center.y + halfSize);
                Vector2 left = new Vector2(center.x - halfSize, center.y);
                p.BeginPath();
                p.MoveTo(top);
                p.LineTo(right);
                p.LineTo(bot);
                p.LineTo(left);
                p.ClosePath();
                if (filled)
                {
                    p.fillColor = col;
                    p.Fill();
                }
                else
                {
                    p.lineWidth = strokeWidth;
                    p.strokeColor = col;
                    p.Stroke();
                }
            }

            private static Vector2 Polar(float cx, float cy, float rad, float dist)
            {
                return new Vector2(cx + Mathf.Cos(rad) * dist, cy + Mathf.Sin(rad) * dist);
            }
        }

        private sealed class SkillPillWidgets
        {
            public VisualElement Root;
            public VisualElement CdCurtain;
            public VisualElement AccentBar;
            public Label KeyTag;
            public Label UltTag;
            public Label CdTextLbl;
            public Label NameLbl;
            public VisualElement ProgressFill;
            public int CachedCdTenths = int.MinValue;
            public int CachedStateCode = int.MinValue;
            public string CachedName = "";
            public string CachedKey = "";
            public bool WasOnCooldown;
            public float ReadyFlashTimer;
        }

        private sealed class DebuffPillWidgets
        {
            public VisualElement Root;
            public Image IconImg;
            public Label NameLbl;
            public Label TimeLbl;
            public VisualElement TimerFill;
            public string CachedIconPath = "";
            public string CachedLabel = "";
            public int CachedTenths = int.MinValue;
            public float ObservedMaxDuration = 1f;
        }

        private GameObject _docGo;
        private UIDocument _doc;
        private PanelSettings _ownedPanelSettings;
        private VisualElement _root;
        private bool _countedActive;
        private bool _explicitVisible = true;
        private bool _bossCardVisible;
        private int _loadedCacheEpoch = -1;

        // Top-center 6-skill Boss Command Plate (no square skill thumbnails, non-clickable!)
        private VisualElement _bossWrap;
        private VisualElement _bossCard;
        private VisualElement _cardShockwave;
        private VisualElement _phaseRing;
        private VisualElement _portraitClip;
        private Image _portraitImg;
        private Image _portraitBezelImg;
        private Label _bossNameLbl;
        private Label _bossMetaLbl;
        private Label _phaseBadgeLbl;
        private VisualElement _hpGhostFill;
        private VisualElement _hpFill;
        private VisualElement _phasePip65;
        private VisualElement _phasePip30;
        private Label _hpTextLbl;
        private VisualElement _wardTrack;
        private VisualElement _wardFill;
        private VisualElement _tooltipBox;
        private Label _tooltipTitleLbl;
        private Label _tooltipDescLbl;
        private Label _tooltipHintLbl;
        private readonly SkillPillWidgets[] _skillPills = new SkillPillWidgets[SkillSlotCount];

        // Fullscreen telegraph canvas + rotating PNG sigil + banner/announcement
        private DriveBossTelegraphCanvas _telegraphCanvas;
        private VisualElement _bannerStage;
        private Image _sigilImg;
        private Label _announcementPill;
        private VisualElement _bannerFrameWrap;
        private Label _bannerTagLbl;
        private Label _bannerSourceLbl;
        private Label _bannerTitleLbl;
        private VisualElement _bannerCastFill;
        private VisualElement _bannerUltDirectiveWrap;
        private VisualElement _bannerUltPipLeft;
        private VisualElement _bannerUltPipRight;
        private Label _bannerUltDirectiveLbl;
        private Label _bannerHintLbl;
        private Label _bannerDescLbl;

        // Pooled debuff pills (6 fixed elements, zero steady-state allocations)
        private VisualElement _debuffRow;
        private VisualElement _debuffMorePill;
        private Label _debuffMoreLbl;
        private readonly DebuffPillWidgets[] _debuffPool = new DebuffPillWidgets[MaxDebuffPills];

        // Cached strings / state to prevent per-frame allocations
        private string _renderedBossId = "";
        private string _loadedSigilBossId = "";
        private DriveBossDef _cachedBossDef;
        private DriveBossFaltandoDef _cachedFaltandoDef;
        private int _cachedLevel = int.MinValue;
        private string _cachedPhaseMeta = "";
        private bool _cachedMetaIsPt;
        private int _cachedHpCur = int.MinValue;
        private int _cachedHpMax = int.MinValue;
        private int _cachedHpPct = int.MinValue;
        private int _cachedRespawnSec = int.MinValue;
        private int _cachedBadgeCode = int.MinValue;
        private int _cachedTeleRemainTenths = int.MinValue;
        private int _cachedOverflowCount = int.MinValue;
        private string _cachedSourceText = "";
        private string _cachedTooltipTitle = "";
        private string _cachedTooltipDesc = "";
        private string _cachedTooltipHint = "";
        private string _cachedUltDirectiveText = "";
        private int _cachedUltDirectiveCode = int.MinValue;

        // Animation clock & dynamic transitions
        private float _animClock;
        private float _sigilAngleDeg;
        private float _internalGhostHp01 = 1f;
        private float _shockwaveTimer = -1f;
        private Color _shockwaveColor = GoldAccent;
        private int _lastSeenPhase = 1;
        private bool _lastWasEnraged;
        private bool _lastWasPhaseAnnouncement;
        private bool _lastWasDyingOrRespawning;

        public bool IsMounted => _root != null && _docGo != null && _root.panel != null;

        public DriveBossSkillUxOverlay()
        {
        }

        public void EnsureMounted(Transform parentOrNull = null)
        {
            if (_docGo != null && _root != null)
                return;

            Dispose();

            _docGo = new GameObject("DriveBossSkillUx_UIDoc");
            if (parentOrNull != null && parentOrNull.GetComponentInParent<UIDocument>() == null)
                _docGo.transform.SetParent(parentOrNull, false);

            _docGo.SetActive(false);
            _doc = _docGo.AddComponent<UIDocument>();

            _ownedPanelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            var defTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
            if (defTheme != null)
                _ownedPanelSettings.themeStyleSheet = defTheme;
            _ownedPanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _ownedPanelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _ownedPanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _ownedPanelSettings.match = 0.5f;
            _ownedPanelSettings.sortingOrder = 106; // Acima do KharDun_BossHudCanvas (105) e abaixo dos modais (200)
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

            _root = new VisualElement { name = "DriveBossSkillUxRoot", pickingMode = PickingMode.Ignore };
            _root.AddToClassList("db-root");
            _root.AddToClassList(CosmicThemeApplier.SkipClass);
            _root.AddToClassList(SolidTextBackdrop.SkipClass);
            _root.style.position = Position.Absolute;
            _root.style.left = 0;
            _root.style.right = 0;
            _root.style.top = 0;
            _root.style.bottom = 0;

            var sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (sheet != null)
                _root.styleSheets.Add(sheet);
            else
                Debug.LogWarning("[DriveBossSkillUxOverlay] StyleSheet 'UI/DriveBossSkillUx' not found in Resources.");

            BuildTelegraphAndBannerStage();
            BuildBossCommandPlate();
            BuildDebuffRow();

            hostRoot.Add(_root);
            _loadedCacheEpoch = _cacheEpoch;
            _countedActive = true;
            _activeInstances++;
            _root.style.display = _explicitVisible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void BuildTelegraphAndBannerStage()
        {
            _telegraphCanvas = new DriveBossTelegraphCanvas();
            _telegraphCanvas.style.display = DisplayStyle.None;
            _root.Add(_telegraphCanvas);

            _bannerStage = new VisualElement { name = "DriveBossBannerStage", pickingMode = PickingMode.Ignore };
            _bannerStage.AddToClassList("db-banner-stage");
            _bannerStage.style.display = DisplayStyle.None;

            // Sigilo PNG rotativo atrás do banner de conjuração
            _sigilImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
            _sigilImg.AddToClassList("db-sigil-img");
            _sigilImg.style.display = DisplayStyle.None;
            _bannerStage.Add(_sigilImg);

            // Banner ornamental de conjuração (680x176, sem miniatura quadrada de skill)
            _bannerFrameWrap = new VisualElement { name = "DriveBossTelegraphBanner", pickingMode = PickingMode.Ignore };
            _bannerFrameWrap.style.position = Position.Absolute;
            _bannerFrameWrap.style.left = 0;
            _bannerFrameWrap.style.top = 0;
            _bannerFrameWrap.style.width = 680f;
            _bannerFrameWrap.style.height = 176f;
            _bannerFrameWrap.style.display = DisplayStyle.None;

            var bannerBg = new Image
            {
                pickingMode = PickingMode.Ignore,
                image = LoadTex(FrameTelegraphBannerPath),
                scaleMode = ScaleMode.StretchToFill
            };
            bannerBg.AddToClassList("db-banner-frame");
            _bannerFrameWrap.Add(bannerBg);

            var content = new VisualElement { pickingMode = PickingMode.Ignore };
            content.AddToClassList("db-banner-content");

            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("db-banner-kicker-row");
            var kickerLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerLeft.AddToClassList("db-banner-kicker-left");
            _bannerTagLbl = new Label("AMEAÇA") { pickingMode = PickingMode.Ignore };
            _bannerTagLbl.AddToClassList("db-banner-tag");
            _bannerSourceLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _bannerSourceLbl.AddToClassList("db-banner-source");
            kickerLeft.Add(_bannerTagLbl);
            kickerLeft.Add(_bannerSourceLbl);
            kickerRow.Add(kickerLeft);

            _bannerTitleLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _bannerTitleLbl.AddToClassList("db-banner-title");

            var castTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            castTrack.AddToClassList("db-banner-cast-track");
            _bannerCastFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _bannerCastFill.AddToClassList("db-banner-cast-fill");
            castTrack.Add(_bannerCastFill);

            content.Add(kickerRow);
            content.Add(_bannerTitleLbl);
            content.Add(castTrack);
            _bannerFrameWrap.Add(content);

            var footer = new VisualElement { pickingMode = PickingMode.Ignore };
            footer.AddToClassList("db-banner-footer");

            _bannerUltDirectiveWrap = new VisualElement { name = "DriveBossUltDirective", pickingMode = PickingMode.Ignore };
            _bannerUltDirectiveWrap.AddToClassList("db-ult-directive");
            _bannerUltDirectiveWrap.style.display = DisplayStyle.None;

            _bannerUltPipLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            _bannerUltPipLeft.AddToClassList("db-ult-directive-pip");
            _bannerUltDirectiveLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _bannerUltDirectiveLbl.AddToClassList("db-ult-directive-label");
            _bannerUltPipRight = new VisualElement { pickingMode = PickingMode.Ignore };
            _bannerUltPipRight.AddToClassList("db-ult-directive-pip");

            _bannerUltDirectiveWrap.Add(_bannerUltPipLeft);
            _bannerUltDirectiveWrap.Add(_bannerUltDirectiveLbl);
            _bannerUltDirectiveWrap.Add(_bannerUltPipRight);
            footer.Add(_bannerUltDirectiveWrap);

            _bannerHintLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _bannerHintLbl.AddToClassList("db-banner-hint");
            _bannerDescLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _bannerDescLbl.AddToClassList("db-banner-desc");
            footer.Add(_bannerHintLbl);
            footer.Add(_bannerDescLbl);
            _bannerFrameWrap.Add(footer);

            _bannerStage.Add(_bannerFrameWrap);

            // Pílula dramática direta para Troca de Fase / Enfurecido / Derrotado / Renascido
            _announcementPill = new Label("") { name = "DriveBossAnnouncementPill", pickingMode = PickingMode.Ignore };
            _announcementPill.AddToClassList("db-announcement-pill");
            _announcementPill.style.display = DisplayStyle.None;
            _bannerStage.Add(_announcementPill);

            _root.Add(_bannerStage);
        }

        private void BuildBossCommandPlate()
        {
            _bossWrap = new VisualElement { name = "DriveBossCommandWrap", pickingMode = PickingMode.Ignore };
            _bossWrap.AddToClassList("db-boss-wrap");
            _bossWrap.style.display = DisplayStyle.None;

            // Cartão em obsidiana/ouro (sem frame_db_boss_card_4s para evitar 4 caixas vazias)
            _bossCard = new VisualElement { name = "DriveBossCommandCard", pickingMode = PickingMode.Ignore };
            _bossCard.AddToClassList("db-boss-card");

            var innerTrim = new VisualElement { pickingMode = PickingMode.Ignore };
            innerTrim.AddToClassList("db-card-inner-trim");
            _bossCard.Add(innerTrim);

            var topAccent = new VisualElement { pickingMode = PickingMode.Ignore };
            topAccent.AddToClassList("db-card-top-accent");
            _bossCard.Add(topAccent);

            var bottomAccent = new VisualElement { pickingMode = PickingMode.Ignore };
            bottomAccent.AddToClassList("db-card-bottom-accent");
            _bossCard.Add(bottomAccent);

            _cardShockwave = new VisualElement { pickingMode = PickingMode.Ignore };
            _cardShockwave.AddToClassList("db-phase-shockwave");
            _bossCard.Add(_cardShockwave);

            // Retrato circular + anel pulsante + bezel PNG diretamente no cartão (centro 106, 84)
            _phaseRing = new VisualElement { pickingMode = PickingMode.Ignore };
            _phaseRing.AddToClassList("db-phase-ring");
            _bossCard.Add(_phaseRing);

            _portraitClip = new VisualElement { pickingMode = PickingMode.Ignore };
            _portraitClip.AddToClassList("db-portrait-clip");
            _portraitClip.style.overflow = Overflow.Hidden;
            _portraitClip.style.backgroundColor = NeutralObsidianBg;

            _portraitImg = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleAndCrop };
            _portraitImg.AddToClassList("db-portrait-img");
            _portraitClip.Add(_portraitImg);
            _bossCard.Add(_portraitClip);

            _portraitBezelImg = new Image
            {
                pickingMode = PickingMode.Ignore,
                image = LoadTex(FramePortraitBezelPath),
                scaleMode = ScaleMode.ScaleToFit
            };
            _portraitBezelImg.AddToClassList("db-portrait-bezel");
            _bossCard.Add(_portraitBezelImg);

            // Área central de nome, metadados, fase, HP + ghost trail + pips 65%/30%, Ward e até 6 pílulas de skills
            var barsBay = new VisualElement { pickingMode = PickingMode.Ignore };
            barsBay.AddToClassList("db-bars-bay");

            var headerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            headerRow.AddToClassList("db-header-row");

            var headerLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            headerLeft.AddToClassList("db-header-left");

            _bossNameLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _bossNameLbl.AddToClassList("db-boss-name");
            _bossMetaLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _bossMetaLbl.AddToClassList("db-boss-meta");
            headerLeft.Add(_bossNameLbl);
            headerLeft.Add(_bossMetaLbl);

            _phaseBadgeLbl = new Label("FASE 1") { pickingMode = PickingMode.Ignore };
            _phaseBadgeLbl.AddToClassList("db-phase-badge");

            headerRow.Add(headerLeft);
            headerRow.Add(_phaseBadgeLbl);
            barsBay.Add(headerRow);

            var hpTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            hpTrack.AddToClassList("db-hp-track");
            hpTrack.style.overflow = Overflow.Hidden;

            _hpGhostFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _hpGhostFill.AddToClassList("db-hp-ghost");
            _hpFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _hpFill.AddToClassList("db-hp-fill");

            _phasePip65 = new VisualElement { pickingMode = PickingMode.Ignore };
            _phasePip65.AddToClassList("db-phase-pip");
            _phasePip65.AddToClassList("db-phase-pip--65");

            _phasePip30 = new VisualElement { pickingMode = PickingMode.Ignore };
            _phasePip30.AddToClassList("db-phase-pip");
            _phasePip30.AddToClassList("db-phase-pip--30");

            _hpTextLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _hpTextLbl.AddToClassList("db-hp-text");

            hpTrack.Add(_hpGhostFill);
            hpTrack.Add(_hpFill);
            hpTrack.Add(_phasePip65);
            hpTrack.Add(_phasePip30);
            hpTrack.Add(_hpTextLbl);
            barsBay.Add(hpTrack);

            _wardTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            _wardTrack.AddToClassList("db-ward-track");
            _wardTrack.style.overflow = Overflow.Hidden;
            _wardFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _wardFill.AddToClassList("db-ward-fill");
            _wardTrack.Add(_wardFill);
            barsBay.Add(_wardTrack);

            // Ate 6 pílulas horizontais ornamentadas de skills (estritamente nao clicaveis, zero imagens de skill!)
            var skillsRow = new VisualElement { name = "DriveBossSkillsRow", pickingMode = PickingMode.Ignore };
            skillsRow.AddToClassList("db-skills-row");

            for (int i = 0; i < SkillSlotCount; i++)
            {
                var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.AddToClassList("db-skill-slot");
                if (i == SkillSlotCount - 1)
                    slot.AddToClassList("is-ult");

                var cdCurtain = new VisualElement { pickingMode = PickingMode.Ignore };
                cdCurtain.AddToClassList("db-skill-cd-curtain");
                slot.Add(cdCurtain);

                var accentBar = new VisualElement { pickingMode = PickingMode.Ignore };
                accentBar.AddToClassList("db-skill-accent-bar");
                slot.Add(accentBar);

                var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
                topRow.AddToClassList("db-skill-top-row");

                var tagsLeft = new VisualElement { pickingMode = PickingMode.Ignore };
                tagsLeft.AddToClassList("db-skill-tags-left");

                var keyTag = new Label(DefaultSlotKeys[i]) { pickingMode = PickingMode.Ignore };
                keyTag.AddToClassList("db-skill-key-tag");
                tagsLeft.Add(keyTag);

                var ultTag = new Label("") { pickingMode = PickingMode.Ignore };
                ultTag.AddToClassList("db-skill-ult-tag");
                ultTag.style.display = DisplayStyle.None;
                tagsLeft.Add(ultTag);

                var cdTextLbl = new Label("") { pickingMode = PickingMode.Ignore };
                cdTextLbl.AddToClassList("db-skill-cd-text");

                topRow.Add(tagsLeft);
                topRow.Add(cdTextLbl);
                slot.Add(topRow);

                var nameLbl = new Label(DefaultSlotKeys[i]) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("db-skill-name");
                slot.Add(nameLbl);

                var progTrack = new VisualElement { pickingMode = PickingMode.Ignore };
                progTrack.AddToClassList("db-skill-progress-track");
                var progFill = new VisualElement { pickingMode = PickingMode.Ignore };
                progFill.AddToClassList("db-skill-progress-fill");
                progTrack.Add(progFill);
                slot.Add(progTrack);

                skillsRow.Add(slot);
                _skillPills[i] = new SkillPillWidgets
                {
                    Root = slot,
                    CdCurtain = cdCurtain,
                    AccentBar = accentBar,
                    KeyTag = keyTag,
                    UltTag = ultTag,
                    CdTextLbl = cdTextLbl,
                    NameLbl = nameLbl,
                    ProgressFill = progFill
                };
            }

            barsBay.Add(skillsRow);
            _bossCard.Add(barsBay);
            _bossWrap.Add(_bossCard);

            // Faixa de detalhe contextual da skill (exibida apenas quando banner de telegrafo está oculto)
            _tooltipBox = new VisualElement { name = "DriveBossSkillTooltip", pickingMode = PickingMode.Ignore };
            _tooltipBox.AddToClassList("db-tooltip");
            _tooltipBox.style.display = DisplayStyle.None;
            _tooltipTitleLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _tooltipTitleLbl.AddToClassList("db-tooltip-title");
            _tooltipDescLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _tooltipDescLbl.AddToClassList("db-tooltip-desc");
            _tooltipHintLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _tooltipHintLbl.AddToClassList("db-tooltip-hint");
            _tooltipBox.Add(_tooltipTitleLbl);
            _tooltipBox.Add(_tooltipDescLbl);
            _tooltipBox.Add(_tooltipHintLbl);
            _bossWrap.Add(_tooltipBox);

            _root.Add(_bossWrap);
        }

        private void BuildDebuffRow()
        {
            _debuffRow = new VisualElement { name = "DriveBossDebuffRow", pickingMode = PickingMode.Ignore };
            _debuffRow.AddToClassList("db-debuff-row");
            _debuffRow.style.display = DisplayStyle.None;

            for (int i = 0; i < MaxDebuffPills; i++)
            {
                var pill = new VisualElement { pickingMode = PickingMode.Ignore };
                pill.AddToClassList("db-debuff-pill");
                pill.style.display = DisplayStyle.None;

                var icon = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
                icon.AddToClassList("db-debuff-icon");
                icon.style.display = DisplayStyle.None;
                pill.Add(icon);

                var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
                textCol.AddToClassList("db-debuff-text-col");
                var nameLbl = new Label("") { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("db-debuff-label");
                var timeLbl = new Label("") { pickingMode = PickingMode.Ignore };
                timeLbl.AddToClassList("db-debuff-time");
                textCol.Add(nameLbl);
                textCol.Add(timeLbl);
                pill.Add(textCol);

                var timerTrack = new VisualElement { pickingMode = PickingMode.Ignore };
                timerTrack.AddToClassList("db-debuff-timer-track");
                var timerFill = new VisualElement { pickingMode = PickingMode.Ignore };
                timerFill.AddToClassList("db-debuff-timer-fill");
                timerTrack.Add(timerFill);
                pill.Add(timerTrack);

                _debuffRow.Add(pill);
                _debuffPool[i] = new DebuffPillWidgets
                {
                    Root = pill,
                    IconImg = icon,
                    NameLbl = nameLbl,
                    TimeLbl = timeLbl,
                    TimerFill = timerFill
                };
            }

            _debuffMorePill = new VisualElement { pickingMode = PickingMode.Ignore };
            _debuffMorePill.AddToClassList("db-debuff-pill");
            _debuffMorePill.style.display = DisplayStyle.None;
            SetBorderColor(_debuffMorePill, GoldAccent);
            _debuffMoreLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _debuffMoreLbl.AddToClassList("db-debuff-label");
            _debuffMorePill.Add(_debuffMoreLbl);
            _debuffRow.Add(_debuffMorePill);

            _root.Add(_debuffRow);
        }

        public void SetVisible(bool visible)
        {
            _explicitVisible = visible;
            if (_root != null)
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
                HideAll();
        }

        public void TriggerPhaseShockwave(Color accentColor)
        {
            _shockwaveColor = accentColor;
            _shockwaveTimer = 0f;
            if (_telegraphCanvas != null)
            {
                _telegraphCanvas.ShockwaveColor = accentColor;
                _telegraphCanvas.ShockwaveProgress01 = 0.01f;
                _telegraphCanvas.style.display = DisplayStyle.Flex;
                _telegraphCanvas.MarkDirtyRepaint();
            }
        }

        public void UpdateFrame(
            float dt,
            bool isPortuguese,
            in DriveBossCardState card,
            in DriveBossTelegraphState telegraph,
            IReadOnlyList<DriveBossDebuffState> activeDebuffs)
        {
            bool hasCard = !string.IsNullOrEmpty(card.BossId)
                && (card.MaxHp > 0.01f || card.IsRespawning || card.IsDying);
            bool hasTelegraph = telegraph.Active;
            bool hasDebuffs = activeDebuffs != null && activeDebuffs.Count > 0;

            if (_root == null)
            {
                if (!hasCard && !hasTelegraph && !hasDebuffs)
                    return;
                EnsureMounted();
                if (_root == null)
                    return;
            }

            if (!_explicitVisible || MenuOpenState.BigMapOpen || UIInputBlocker.IsModalOpen)
            {
                HideAll();
                return;
            }

            if (_loadedCacheEpoch != _cacheEpoch)
            {
                _loadedCacheEpoch = _cacheEpoch;
                _renderedBossId = "";
                _loadedSigilBossId = "";
                if (_portraitBezelImg != null)
                    _portraitBezelImg.image = LoadTex(FramePortraitBezelPath);
            }

            float safeDt = SafeFinite(dt);
            if (safeDt < 0f) safeDt = 0f;
            if (safeDt > 0.25f) safeDt = 0.25f;
            _animClock = Mathf.Repeat(_animClock + safeDt, 3600f);

            int phaseNum = Mathf.Clamp(card.PhaseNumber > 0 ? card.PhaseNumber : 1, 1, 3);
            if (hasCard)
            {
                bool sameBoss = string.Equals(_renderedBossId, card.BossId, StringComparison.OrdinalIgnoreCase);
                if (sameBoss && phaseNum > _lastSeenPhase)
                    TriggerPhaseShockwave(phaseNum >= 3 ? Phase3Accent : GoldAccent);
                else if (sameBoss && card.IsEnraged && !_lastWasEnraged)
                    TriggerPhaseShockwave(EnrageAccent);
                _lastSeenPhase = phaseNum;
                _lastWasEnraged = card.IsEnraged;
            }
            if (telegraph.Active && telegraph.IsPhaseAnnouncement && !_lastWasPhaseAnnouncement)
            {
                Color swCol = ParseHex(telegraph.PrimaryHex, GoldAccent);
                TriggerPhaseShockwave(swCol);
            }
            _lastWasPhaseAnnouncement = telegraph.Active && telegraph.IsPhaseAnnouncement;

            float shockwaveProgress = 0f;
            if (_shockwaveTimer >= 0f)
            {
                _shockwaveTimer += safeDt;
                if (_shockwaveTimer >= PhaseShockwaveDurationSec)
                    _shockwaveTimer = -1f;
                else
                    shockwaveProgress = Mathf.Clamp01(_shockwaveTimer / PhaseShockwaveDurationSec);
            }

            bool hasVisibleBanner = telegraph.Active
                && (!string.IsNullOrEmpty(telegraph.AnnouncementTitle)
                    || (!telegraph.IsPhaseAnnouncement && !string.IsNullOrEmpty(telegraph.SkillName)));
            SyncBossCard(in card, hasCard, phaseNum, hasVisibleBanner, isPortuguese, safeDt, shockwaveProgress);
            SyncTelegraphAndBanner(in telegraph, in card, hasCard, isPortuguese, safeDt, shockwaveProgress);
            SyncDebuffs(activeDebuffs);
        }

        public void HideAll()
        {
            SetBossCardVisible(false);
            if (_bossWrap != null) _bossWrap.style.display = DisplayStyle.None;
            if (_tooltipBox != null) _tooltipBox.style.display = DisplayStyle.None;
            if (_bannerStage != null) _bannerStage.style.display = DisplayStyle.None;
            if (_sigilImg != null) _sigilImg.style.display = DisplayStyle.None;
            if (_announcementPill != null)
            {
                _announcementPill.style.display = DisplayStyle.None;
                _announcementPill.style.top = 50f;
            }
            if (_bannerFrameWrap != null)
            {
                _bannerFrameWrap.style.display = DisplayStyle.None;
                _bannerFrameWrap.style.top = 0f;
            }
            if (_bannerUltDirectiveWrap != null)
                _bannerUltDirectiveWrap.style.display = DisplayStyle.None;
            if (_debuffRow != null) _debuffRow.style.display = DisplayStyle.None;
            if (_debuffMorePill != null) _debuffMorePill.style.display = DisplayStyle.None;
            if (_cardShockwave != null) _cardShockwave.style.opacity = 0f;

            if (_telegraphCanvas != null)
            {
                _telegraphCanvas.TelegraphActive = false;
                _telegraphCanvas.Alpha = 0f;
                _telegraphCanvas.IsEnraged = false;
                _telegraphCanvas.ShockwaveProgress01 = 0f;
                if (_telegraphCanvas.style.display != DisplayStyle.None)
                {
                    _telegraphCanvas.style.display = DisplayStyle.None;
                    _telegraphCanvas.MarkDirtyRepaint();
                }
            }

            for (int i = 0; i < _debuffPool.Length; i++)
            {
                if (_debuffPool[i]?.Root != null)
                    _debuffPool[i].Root.style.display = DisplayStyle.None;
            }

            _sigilAngleDeg = 0f;
            _shockwaveTimer = -1f;
            _lastWasPhaseAnnouncement = false;
        }

        private void SetBossCardVisible(bool visible)
        {
            if (_bossCardVisible == visible) return;
            _bossCardVisible = visible;
            _visibleBossCardCount = Mathf.Max(0, _visibleBossCardCount + (visible ? 1 : -1));
        }

        private void SyncBossCard(
            in DriveBossCardState card,
            bool show,
            int phaseNum,
            bool telegraphBannerVisible,
            bool isPt,
            float dt,
            float shockwaveProgress)
        {
            if (_bossWrap == null)
            {
                SetBossCardVisible(false);
                return;
            }
            _bossWrap.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            SetBossCardVisible(show);
            if (!show)
            {
                if (_tooltipBox != null) _tooltipBox.style.display = DisplayStyle.None;
                return;
            }

            string bossId = card.BossId ?? "";
            bool bossChanged = !string.Equals(_renderedBossId, bossId, StringComparison.OrdinalIgnoreCase);
            if (bossChanged)
            {
                _renderedBossId = bossId;
                _cachedBossDef = DriveBossPackCatalog.FindById(bossId);
                _cachedFaltandoDef = _cachedBossDef == null ? DriveBossFaltandoCatalog.FindById(bossId) : null;
                _internalGhostHp01 = card.MaxHp > 0.01f ? SafeClamp01(card.CurrentHp / card.MaxHp) : 1f;
                _lastSeenPhase = phaseNum;
                _lastWasEnraged = card.IsEnraged;
                _cachedLevel = int.MinValue;
                _cachedHpCur = int.MinValue;
                _cachedHpMax = int.MinValue;
                _cachedHpPct = int.MinValue;
                _cachedRespawnSec = int.MinValue;
                _cachedBadgeCode = int.MinValue;
                _cachedTooltipTitle = "";
                _cachedTooltipDesc = "";
                _cachedTooltipHint = "";
                _lastWasDyingOrRespawning = false;

                Texture2D pTex = LoadBossPortrait(bossId, _cachedBossDef);
                _portraitImg.image = pTex;
                _portraitImg.style.display = pTex != null ? DisplayStyle.Flex : DisplayStyle.None;

                for (int i = 0; i < SkillSlotCount; i++)
                {
                    _skillPills[i].CachedCdTenths = int.MinValue;
                    _skillPills[i].CachedStateCode = int.MinValue;
                    _skillPills[i].WasOnCooldown = false;
                    _skillPills[i].ReadyFlashTimer = 0f;
                }
            }

            var def = _cachedBossDef;
            var fbDef = _cachedFaltandoDef;
            Color primary = ParseHex(
                def != null ? def.PrimaryHex : (fbDef != null ? fbDef.PalettePrimaryHex : null),
                DefaultPrimary);
            Color secondary = ParseHex(
                def != null ? def.SecondaryHex : (fbDef != null ? fbDef.PaletteAccentHex : null),
                DefaultSecondary);

            bool isDeadOrRespawn = card.IsDying || card.IsRespawning;
            if (_lastWasDyingOrRespawning && !isDeadOrRespawn)
                TriggerPhaseShockwave(primary);
            _lastWasDyingOrRespawning = isDeadOrRespawn;

            bool isPhase2 = phaseNum == 2 && !isDeadOrRespawn;
            bool isPhase3 = phaseNum >= 3 && !isDeadOrRespawn;
            bool isEnraged = card.IsEnraged && !isDeadOrRespawn;
            bool isRespawning = card.IsRespawning && !card.IsDying;

            _bossCard.EnableInClassList("is-phase2", isPhase2);
            _bossCard.EnableInClassList("is-phase3", isPhase3);
            _bossCard.EnableInClassList("is-enraged", isEnraged);
            _bossCard.EnableInClassList("is-dead", card.IsDying);
            _bossCard.EnableInClassList("is-respawning", isRespawning);

            // Anel pulsante de fase sincronizado com classes da USS
            _phaseRing.EnableInClassList("is-phase2", isPhase2);
            _phaseRing.EnableInClassList("is-phase3", isPhase3);
            _phaseRing.EnableInClassList("is-enraged", isEnraged);
            _phaseRing.EnableInClassList("is-dead", card.IsDying);
            _phaseRing.EnableInClassList("is-respawning", isRespawning);

            float ringPulse = 0.5f + 0.5f * Mathf.Sin(_animClock * (isEnraged ? 7.8f : (isPhase3 ? 4.8f : 2.8f)));
            Color ringColor;
            if (isDeadOrRespawn)
                ringColor = DeadSlate;
            else if (isEnraged)
                ringColor = Color.Lerp(EnrageAccent, GoldAccent, ringPulse * 0.35f);
            else if (isPhase3)
                ringColor = Color.Lerp(Phase3Accent, secondary, ringPulse * 0.45f);
            else if (isPhase2)
                ringColor = Color.Lerp(primary, GoldAccent, ringPulse * 0.45f);
            else
                ringColor = Color.Lerp(primary, secondary, ringPulse * 0.25f);

            float ringScale = isDeadOrRespawn ? 0.96f : (1.0f + (isEnraged ? 0.055f : 0.035f) * ringPulse);
            _phaseRing.style.scale = new Scale(new Vector3(ringScale, ringScale, 1f));
            _phaseRing.style.opacity = isDeadOrRespawn ? 0.32f : (0.58f + 0.38f * ringPulse);
            SetBorderColor(_phaseRing, ringColor);

            _portraitBezelImg.tintColor = isDeadOrRespawn
                ? new Color(0.55f, 0.55f, 0.55f, 0.85f)
                : Color.Lerp(Color.white, ringColor, isEnraged ? 0.48f : 0.24f);
            _portraitImg.style.opacity = card.IsDying ? 0.30f : (isRespawning ? 0.56f : 1f);

            // Pulso de borda de choque ao trocar de fase / fúria
            if (_cardShockwave != null)
            {
                if (shockwaveProgress > 0.001f)
                {
                    float swAlpha = Mathf.Clamp01(1f - shockwaveProgress);
                    float swScaleX = 1.0f + 0.03f * shockwaveProgress;
                    float swScaleY = 1.0f + 0.09f * shockwaveProgress;
                    _cardShockwave.style.opacity = swAlpha * 0.85f;
                    _cardShockwave.style.scale = new Scale(new Vector3(swScaleX, swScaleY, 1f));
                    SetBorderColor(_cardShockwave, _shockwaveColor);
                }
                else
                {
                    _cardShockwave.style.opacity = 0f;
                }
            }

            // Batimento cardíaco da borda do cartão em estado Enfurecido
            if (isEnraged)
            {
                float hbA = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(_animClock * 5.2f)), 4f);
                float hbB = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(_animClock * 5.2f - 0.55f)), 6f);
                float hb = Mathf.Clamp01(hbA + hbB * 0.7f);
                SetBorderColor(_bossCard, Color.Lerp(EnrageAccent, new Color(1f, 0.84f, 0.44f, 1f), hb * 0.55f));
            }
            else if (isDeadOrRespawn)
            {
                SetBorderColor(_bossCard, DeadSlate);
            }
            else if (isPhase3)
            {
                SetBorderColor(_bossCard, Color.Lerp(Phase3Accent, GoldAccent, 0.35f + 0.25f * ringPulse));
            }
            else
            {
                SetBorderColor(_bossCard, Color.Lerp(primary, GoldAccent, 0.52f));
            }

            // Nome e metadados
            string displayName = !string.IsNullOrEmpty(card.DisplayName)
                ? card.DisplayName
                : (def != null
                    ? (isPt ? def.NameBr : def.NameEn)
                    : (fbDef != null ? (isPt ? fbDef.NamePt : fbDef.NameEn) : bossId));
            string upperName = (displayName ?? "").ToUpperInvariant();
            if (!string.Equals(_bossNameLbl.text, upperName, StringComparison.Ordinal))
            {
                _bossNameLbl.text = upperName;
                if (upperName.Length > 34) _bossNameLbl.style.fontSize = 12f;
                else if (upperName.Length > 26) _bossNameLbl.style.fontSize = 13.5f;
                else _bossNameLbl.style.fontSize = StyleKeyword.Null;
            }

            int level = Mathf.Max(
                1,
                card.Level > 0
                    ? card.Level
                    : (def != null ? def.Level : (fbDef != null ? fbDef.Level : 1)));
            string phaseLoc = !string.IsNullOrEmpty(card.PhaseLabel)
                ? card.PhaseLabel
                : (def != null ? def.PhaseLabel : "");
            bool langChanged = _cachedMetaIsPt != isPt;
            if (level != _cachedLevel || !string.Equals(_cachedPhaseMeta, phaseLoc, StringComparison.Ordinal) || langChanged)
            {
                _cachedLevel = level;
                _cachedPhaseMeta = phaseLoc;
                string lvTag = isPt ? "NV " : "LV ";
                _bossMetaLbl.text = string.IsNullOrEmpty(phaseLoc)
                    ? string.Concat(lvTag, level.ToString(CultureInfo.InvariantCulture))
                    : string.Concat(lvTag, level.ToString(CultureInfo.InvariantCulture), " · ", phaseLoc);
            }

            // Badge de Fase / Enfurecido / Derrotado / Respawn
            int badgeCode = card.IsDying ? 5 : (isRespawning ? 4 : (isEnraged ? 3 : phaseNum));
            int respawnSecInt = Mathf.Max(0, Mathf.CeilToInt(SafeFinite(card.RespawnRemainingSec)));
            bool badgeChanged = badgeCode != _cachedBadgeCode;
            if (badgeChanged || (badgeCode == 4 && respawnSecInt != _cachedRespawnSec) || langChanged)
            {
                _cachedBadgeCode = badgeCode;
                _phaseBadgeLbl.EnableInClassList("is-phase2", badgeCode == 2);
                _phaseBadgeLbl.EnableInClassList("is-phase3", badgeCode == 3 && !isEnraged);
                _phaseBadgeLbl.EnableInClassList("is-enraged", badgeCode == 3 && isEnraged);
                _phaseBadgeLbl.EnableInClassList("is-respawning", badgeCode == 4);
                _phaseBadgeLbl.EnableInClassList("is-dead", badgeCode == 5);

                switch (badgeCode)
                {
                    case 5:
                        _phaseBadgeLbl.text = isPt ? "DERROTADO" : "DEFEATED";
                        break;
                    case 4:
                        _phaseBadgeLbl.text = isPt
                            ? string.Concat("RENASCE ", FormatMmSs(respawnSecInt))
                            : string.Concat("RESPAWN ", FormatMmSs(respawnSecInt));
                        break;
                    case 3:
                        _phaseBadgeLbl.text = isEnraged
                            ? (isPt ? "ENFURECIDO" : "ENRAGED")
                            : (isPt ? "FASE 3" : "PHASE 3");
                        break;
                    case 2:
                        _phaseBadgeLbl.text = isPt ? "FASE 2" : "PHASE 2";
                        break;
                    default:
                        _phaseBadgeLbl.text = isPt ? "FASE 1" : "PHASE 1";
                        break;
                }
            }

            // HP + Ghost trail + Marcadores 65% / 30%
            float maxHp = Mathf.Max(1f, SafeFinite(card.MaxHp));
            float curHp = Mathf.Clamp(SafeFinite(card.CurrentHp), 0f, maxHp);
            float hp01 = isDeadOrRespawn ? 0f : SafeClamp01(curHp / maxHp);

            if (card.GhostHp01 > 0.0001f && !isDeadOrRespawn)
                _internalGhostHp01 = Mathf.Max(hp01, SafeClamp01(card.GhostHp01));
            else if (_internalGhostHp01 > hp01)
                _internalGhostHp01 = Mathf.MoveTowards(_internalGhostHp01, hp01, dt * 0.32f);
            else
                _internalGhostHp01 = hp01;

            _hpFill.style.width = Length.Percent(hp01 * 100f);
            _hpGhostFill.style.width = Length.Percent(_internalGhostHp01 * 100f);
            _hpFill.style.backgroundColor = isEnraged
                ? Color.Lerp(EnrageAccent, new Color(1f, 0.45f, 0.2f, 1f), ringPulse * 0.35f)
                : (isPhase3 ? Phase3Accent : Color.Lerp(new Color(0.84f, 0.16f, 0.24f, 1f), primary, 0.22f));

            _phasePip65.style.opacity = hp01 > 0.65f ? 0.92f : 0.25f;
            _phasePip30.style.opacity = hp01 > 0.30f ? 0.92f : 0.25f;

            int hpCurInt = Mathf.RoundToInt(curHp);
            int hpMaxInt = Mathf.RoundToInt(maxHp);
            int hpPctInt = Mathf.RoundToInt(hp01 * 100f);
            if (isDeadOrRespawn)
            {
                if (respawnSecInt != _cachedRespawnSec || _cachedHpPct != -1 || badgeChanged || langChanged)
                {
                    _cachedRespawnSec = respawnSecInt;
                    _cachedHpPct = -1;
                    _hpTextLbl.text = card.IsDying
                        ? (isPt ? "DERROTADO" : "DEFEATED")
                        : (isPt
                            ? string.Concat("RENASCE EM ", FormatMmSs(respawnSecInt))
                            : string.Concat("RESPAWNS IN ", FormatMmSs(respawnSecInt)));
                }
            }
            else if (hpCurInt != _cachedHpCur || hpMaxInt != _cachedHpMax || hpPctInt != _cachedHpPct)
            {
                _cachedHpCur = hpCurInt;
                _cachedHpMax = hpMaxInt;
                _cachedHpPct = hpPctInt;
                _cachedRespawnSec = respawnSecInt;
                _hpTextLbl.text = string.Concat(
                    FormatCompact(curHp),
                    " / ",
                    FormatCompact(maxHp),
                    " (",
                    hpPctInt.ToString(CultureInfo.InvariantCulture),
                    "%)");
            }

            // Trilha de Escudo (Ward)
            float ward01 = isDeadOrRespawn ? 0f : SafeClamp01(card.WardPct01);
            _wardFill.style.width = Length.Percent(ward01 * 100f);
            _wardFill.EnableInClassList("is-defend", ward01 > 0.05f);
            _wardTrack.style.opacity = ward01 > 0.005f ? 1f : 0.38f;

            // Ate 6 pílulas horizontais ornamentadas de skills (estritamente nao clicaveis, zero imagens de skill!)
            int castingIdx = -1;
            DriveBossSkillSlotState[] states = card.SkillStates;
            float castPulse = 0.5f + 0.5f * Mathf.Sin(_animClock * 13.5f);

            int skillCount;
            if (def != null && def.Skills != null && def.Skills.Count > 0)
                skillCount = Mathf.Clamp(def.Skills.Count, 0, SkillSlotCount);
            else if (fbDef != null && fbDef.Skills != null && fbDef.Skills.Count > 0)
                skillCount = Mathf.Clamp(fbDef.Skills.Count, 0, SkillSlotCount);
            else if (states != null && states.Length > 0)
                skillCount = Mathf.Clamp(states.Length, 0, SkillSlotCount);
            else
                skillCount = SkillSlotCount;

            for (int i = 0; i < SkillSlotCount; i++)
            {
                SkillPillWidgets pill = _skillPills[i];
                if (i >= skillCount)
                {
                    if (pill.Root.style.display != DisplayStyle.None)
                        pill.Root.style.display = DisplayStyle.None;
                    pill.WasOnCooldown = false;
                    pill.ReadyFlashTimer = 0f;
                    continue;
                }

                if (pill.Root.style.display != DisplayStyle.Flex)
                    pill.Root.style.display = DisplayStyle.Flex;

                DriveBossSkillDef skDef = GetSkillDef(def, i);
                DriveBossFaltandoSkillDef fbSkDef = GetFaltandoSkillDef(fbDef, i);

                bool hasState = states != null && i < states.Length;
                DriveBossSkillSlotState st = hasState ? states[i] : default;
                int minPhase = skDef != null ? Mathf.Max(1, skDef.MinPhase) : 1;
                bool unlocked = hasState ? st.IsUnlocked : (phaseNum >= minPhase);
                float cdRem = hasState ? Mathf.Max(0f, SafeFinite(st.CooldownRemaining)) : 0f;
                float defaultCd = skDef != null && skDef.CooldownSec > 0.01f
                    ? skDef.CooldownSec
                    : (fbSkDef != null && fbSkDef.CooldownSec > 0.01f ? fbSkDef.CooldownSec : 1f);
                float cdTot = hasState && SafeFinite(st.CooldownTotal) > 0.01f
                    ? SafeFinite(st.CooldownTotal)
                    : defaultCd;
                bool casting = !isDeadOrRespawn && hasState && st.IsCasting;
                if (casting) castingIdx = i;

                bool onCd = !casting && unlocked && cdRem > 0.04f;
                bool isUlt = (skDef != null && skDef.IsUltimate)
                    || (fbSkDef != null && fbSkDef.IsUltimate)
                    || i == skillCount - 1;

                if (isDeadOrRespawn)
                    pill.ReadyFlashTimer = 0f;
                else if ((hasState && st.JustBecameReady) || (pill.WasOnCooldown && !onCd && unlocked))
                    pill.ReadyFlashTimer = ReadyFlashDurationSec;
                pill.WasOnCooldown = onCd;

                if (pill.ReadyFlashTimer > 0f)
                    pill.ReadyFlashTimer = Mathf.Max(0f, pill.ReadyFlashTimer - dt);

                Color skAccent = ParseHex(
                    skDef != null ? skDef.PrimaryHex : null,
                    isUlt ? secondary : primary);
                pill.AccentBar.style.backgroundColor = (unlocked && !isDeadOrRespawn) ? skAccent : DeadSlate;

                string skName = skDef != null
                    ? (isPt ? skDef.NameBr : skDef.NameEn)
                    : (fbSkDef != null ? (isPt ? fbSkDef.NamePt : fbSkDef.NameEn) : DefaultSlotKeys[i]);
                if (!string.Equals(pill.CachedName, skName, StringComparison.Ordinal))
                {
                    pill.CachedName = skName;
                    pill.NameLbl.text = skName;
                }

                string keyText = DefaultSlotKeys[i];
                if (!string.Equals(pill.CachedKey, keyText, StringComparison.Ordinal))
                {
                    pill.CachedKey = keyText;
                    pill.KeyTag.text = keyText;
                }

                bool flashActive = !isDeadOrRespawn && pill.ReadyFlashTimer > 0.001f;
                pill.Root.EnableInClassList("is-casting", casting);
                pill.Root.EnableInClassList("is-on-cd", onCd);
                pill.Root.EnableInClassList("is-ready", unlocked && !casting && !onCd && !isDeadOrRespawn);
                pill.Root.EnableInClassList("is-locked", !unlocked || (isDeadOrRespawn && !onCd));
                pill.Root.EnableInClassList("is-ult", isUlt);
                pill.Root.EnableInClassList("is-ready-flash", flashActive);

                if (!unlocked)
                {
                    pill.UltTag.style.display = DisplayStyle.Flex;
                    pill.UltTag.text = string.Concat("F", minPhase.ToString(CultureInfo.InvariantCulture));
                }
                else if (isUlt && !string.Equals(keyText, "ULT", StringComparison.Ordinal))
                {
                    pill.UltTag.style.display = DisplayStyle.Flex;
                    pill.UltTag.text = "ULT";
                }
                else
                {
                    pill.UltTag.style.display = DisplayStyle.None;
                }

                int stateCode = !unlocked ? 4 : (casting ? 3 : (onCd ? 2 : (isDeadOrRespawn ? 0 : 1)));
                int cdTenths = Mathf.CeilToInt(cdRem * 10f);

                if (casting)
                {
                    pill.CdCurtain.style.width = Length.Percent(100f);
                    pill.CdCurtain.style.backgroundColor = new Color(skAccent.r, skAccent.g, skAccent.b, 0.24f + 0.16f * castPulse);
                    pill.ProgressFill.style.width = Length.Percent((0.55f + 0.45f * castPulse) * 100f);
                    pill.ProgressFill.style.backgroundColor = isUlt ? EnrageAccent : GoldAccent;
                    if (pill.CachedStateCode != stateCode || langChanged)
                    {
                        pill.CachedStateCode = stateCode;
                        pill.CdTextLbl.text = isPt ? "ATIV" : "CAST";
                    }
                    Color glowBorder = Color.Lerp(isUlt ? EnrageAccent : GoldAccent, Color.white, castPulse * 0.50f);
                    SetBorderColor(pill.Root, glowBorder);
                    float cScale = 1.0f + 0.04f * castPulse;
                    pill.Root.style.scale = new Scale(new Vector3(cScale, cScale, 1f));
                }
                else if (onCd)
                {
                    float frac = Mathf.Clamp01(cdRem / cdTot);
                    pill.CdCurtain.style.width = Length.Percent(frac * 100f);
                    pill.CdCurtain.style.backgroundColor = new Color(0.02f, 0.02f, 0.02f, 0.72f);
                    pill.ProgressFill.style.width = Length.Percent((1f - frac) * 100f);
                    pill.ProgressFill.style.backgroundColor = isDeadOrRespawn ? DeadSlate : skAccent;
                    if (pill.CachedStateCode != stateCode || pill.CachedCdTenths != cdTenths)
                    {
                        pill.CachedStateCode = stateCode;
                        pill.CachedCdTenths = cdTenths;
                        pill.CdTextLbl.text = FormatSecondsTenths(cdRem);
                    }
                    SetBorderColor(pill.Root, CooldownBorder);
                    pill.Root.style.scale = new Scale(Vector3.one);
                }
                else if (!unlocked)
                {
                    pill.CdCurtain.style.width = Length.Percent(100f);
                    pill.CdCurtain.style.backgroundColor = new Color(0.02f, 0.02f, 0.02f, 0.76f);
                    pill.ProgressFill.style.width = Length.Percent(0f);
                    if (pill.CachedStateCode != stateCode)
                    {
                        pill.CachedStateCode = stateCode;
                        pill.CdTextLbl.text = string.Concat("F", minPhase.ToString(CultureInfo.InvariantCulture));
                    }
                    SetBorderColor(pill.Root, LockedBorder);
                    pill.Root.style.scale = new Scale(Vector3.one);
                }
                else if (isDeadOrRespawn)
                {
                    pill.CdCurtain.style.width = Length.Percent(100f);
                    pill.CdCurtain.style.backgroundColor = new Color(0.02f, 0.02f, 0.02f, 0.68f);
                    pill.ProgressFill.style.width = Length.Percent(0f);
                    if (pill.CachedStateCode != stateCode || langChanged)
                    {
                        pill.CachedStateCode = stateCode;
                        pill.CdTextLbl.text = "--";
                    }
                    SetBorderColor(pill.Root, LockedBorder);
                    pill.Root.style.scale = new Scale(Vector3.one);
                }
                else
                {
                    pill.CdCurtain.style.width = Length.Percent(0f);
                    pill.ProgressFill.style.width = Length.Percent(100f);
                    pill.ProgressFill.style.backgroundColor = skAccent;
                    if (pill.CachedStateCode != stateCode || langChanged)
                    {
                        pill.CachedStateCode = stateCode;
                        pill.CdTextLbl.text = isPt ? "OK" : "RDY";
                    }
                    if (flashActive)
                    {
                        float fNorm = pill.ReadyFlashTimer / ReadyFlashDurationSec;
                        float pop = 1.0f + (MaxPopScale - 1.0f) * Mathf.Sin(fNorm * Mathf.PI);
                        pill.Root.style.scale = new Scale(new Vector3(pop, pop, 1f));
                        SetBorderColor(pill.Root, Color.Lerp(skAccent, Color.white, fNorm * 0.75f));
                    }
                    else
                    {
                        pill.Root.style.scale = new Scale(Vector3.one);
                        SetBorderColor(pill.Root, isUlt ? Color.Lerp(skAccent, GoldAccent, 0.45f) : skAccent);
                    }
                }
            }

            // Tooltip contextual sob o cartão (apenas quando o banner de telegrafo está oculto para evitar sobreposição)
            if (castingIdx >= 0 && !telegraphBannerVisible && (def != null || fbDef != null))
            {
                DriveBossSkillDef activeSkill = GetSkillDef(def, castingIdx);
                DriveBossFaltandoSkillDef activeFbSkill = GetFaltandoSkillDef(fbDef, castingIdx);
                if (activeSkill != null || activeFbSkill != null)
                {
                    bool activeIsUlt = (activeSkill != null && activeSkill.IsUltimate)
                        || (activeFbSkill != null && activeFbSkill.IsUltimate)
                        || castingIdx == skillCount - 1;
                    string rawActiveName = activeSkill != null
                        ? (isPt ? activeSkill.NameBr : activeSkill.NameEn)
                        : (isPt ? activeFbSkill.NamePt : activeFbSkill.NameEn);
                    string ttTitle = string.Concat(
                        activeIsUlt ? "ULT · " : string.Concat(DefaultSlotKeys[castingIdx], " · "),
                        rawActiveName ?? "");
                    string ttDesc = activeSkill != null
                        ? (isPt ? (activeSkill.DescriptionBr ?? "") : (activeSkill.DescriptionEn ?? ""))
                        : "";
                    string ttHint = activeSkill != null
                        ? (isPt ? (activeSkill.CounterplayHintBr ?? "") : (activeSkill.CounterplayHintEn ?? ""))
                        : (activeFbSkill != null ? (activeFbSkill.GetCue(!isPt) ?? "") : "");

                    if (activeIsUlt && string.IsNullOrEmpty(ttDesc))
                    {
                        string patKey = activeSkill != null && !string.IsNullOrEmpty(activeSkill.UltPatternKey)
                            ? activeSkill.UltPatternKey
                            : (activeFbSkill != null ? activeFbSkill.UltPatternKey : "");
                        ResolveUltDirective(
                            patKey,
                            rawActiveName,
                            ttHint,
                            DriveBossDeliveryKind.SlamRing,
                            isPt,
                            out ttDesc,
                            out _,
                            out _);
                    }

                    _tooltipBox.style.display = DisplayStyle.Flex;
                    if (!string.Equals(_cachedTooltipTitle, ttTitle, StringComparison.Ordinal))
                    {
                        _cachedTooltipTitle = ttTitle;
                        _tooltipTitleLbl.text = ttTitle;
                    }
                    if (!string.Equals(_cachedTooltipDesc, ttDesc, StringComparison.Ordinal))
                    {
                        _cachedTooltipDesc = ttDesc;
                        _tooltipDescLbl.text = ttDesc;
                        _tooltipDescLbl.style.display = string.IsNullOrEmpty(ttDesc) ? DisplayStyle.None : DisplayStyle.Flex;
                    }
                    if (!string.Equals(_cachedTooltipHint, ttHint, StringComparison.Ordinal))
                    {
                        _cachedTooltipHint = ttHint;
                        _tooltipHintLbl.text = ttHint;
                        _tooltipHintLbl.style.display = string.IsNullOrEmpty(ttHint) ? DisplayStyle.None : DisplayStyle.Flex;
                    }
                }
                else
                {
                    _tooltipBox.style.display = DisplayStyle.None;
                }
            }
            else
            {
                _tooltipBox.style.display = DisplayStyle.None;
            }

            _cachedMetaIsPt = isPt;
        }

        private void SyncTelegraphAndBanner(
            in DriveBossTelegraphState tele,
            in DriveBossCardState card,
            bool bossCardVisible,
            bool isPt,
            float dt,
            float shockwaveProgress)
        {
            bool showAnnouncement = tele.Active && !string.IsNullOrEmpty(tele.AnnouncementTitle);
            bool showCastBanner = tele.Active && !tele.IsPhaseAnnouncement && !string.IsNullOrEmpty(tele.SkillName);
            bool showAnyBanner = showAnnouncement || showCastBanner;
            bool isEnraged = card.IsEnraged && !card.IsDying && !card.IsRespawning;
            bool needCanvas = showCastBanner || isEnraged || shockwaveProgress > 0.001f;

            if (!showAnyBanner)
            {
                _bannerStage.style.display = DisplayStyle.None;
                _announcementPill.style.display = DisplayStyle.None;
                _announcementPill.style.top = 50f;
                _bannerFrameWrap.style.display = DisplayStyle.None;
                _bannerFrameWrap.style.top = 0f;
                if (_bannerUltDirectiveWrap != null)
                    _bannerUltDirectiveWrap.style.display = DisplayStyle.None;
                _sigilImg.style.display = DisplayStyle.None;
                _sigilAngleDeg = 0f;
            }
            else
            {
                _bannerStage.style.display = DisplayStyle.Flex;
                _bannerStage.style.top = bossCardVisible ? 224f : 56f;

                string activeBossId = !string.IsNullOrEmpty(tele.BossId) ? tele.BossId : (card.BossId ?? "");
                bool sameAsRendered = string.Equals(activeBossId, _renderedBossId, StringComparison.OrdinalIgnoreCase);
                DriveBossDef def = sameAsRendered ? _cachedBossDef : DriveBossPackCatalog.FindById(activeBossId);
                DriveBossFaltandoDef fbDef = sameAsRendered
                    ? _cachedFaltandoDef
                    : (def == null ? DriveBossFaltandoCatalog.FindById(activeBossId) : null);
                DriveBossSkillDef skDef = GetSkillDef(def, tele.SkillSlotIndex);
                DriveBossFaltandoSkillDef fbSkDef = GetFaltandoSkillDef(fbDef, tele.SkillSlotIndex);

                Color pri = ParseHex(!string.IsNullOrEmpty(tele.PrimaryHex)
                    ? tele.PrimaryHex
                    : (skDef != null
                        ? skDef.PrimaryHex
                        : (def != null ? def.PrimaryHex : (fbDef != null ? fbDef.PalettePrimaryHex : null))), DefaultPrimary);
                Color sec = ParseHex(!string.IsNullOrEmpty(tele.SecondaryHex)
                    ? tele.SecondaryHex
                    : (skDef != null
                        ? skDef.SecondaryHex
                        : (def != null ? def.SecondaryHex : (fbDef != null ? fbDef.PaletteAccentHex : null))), DefaultSecondary);

                if (!string.Equals(_loadedSigilBossId, activeBossId, StringComparison.OrdinalIgnoreCase))
                {
                    _loadedSigilBossId = activeBossId;
                    Texture2D sigilTex = LoadBossSigil(activeBossId, def);
                    _sigilImg.image = sigilTex;
                }

                int skillCount = 0;
                if (def != null && def.Skills != null && def.Skills.Count > 0)
                    skillCount = Mathf.Clamp(def.Skills.Count, 0, SkillSlotCount);
                else if (fbDef != null && fbDef.Skills != null && fbDef.Skills.Count > 0)
                    skillCount = Mathf.Clamp(fbDef.Skills.Count, 0, SkillSlotCount);
                else if (sameAsRendered && card.SkillStates != null && card.SkillStates.Length > 0)
                    skillCount = Mathf.Clamp(card.SkillStates.Length, 0, SkillSlotCount);

                float castPct = SafeClamp01(tele.Progress01);
                bool isUltCast = tele.IsUltimate
                    || (skDef != null && skDef.IsUltimate)
                    || (fbSkDef != null && fbSkDef.IsUltimate)
                    || (skillCount > 0 && tele.SkillSlotIndex == skillCount - 1);
                bool fastSpin = isUltCast || tele.IsPhaseAnnouncement;

                if (_sigilImg.image != null)
                {
                    _sigilImg.style.display = DisplayStyle.Flex;
                    float spinSpeed = fastSpin ? SigilSpinDegUlt : SigilSpinDegNormal;
                    _sigilAngleDeg = Mathf.Repeat(_sigilAngleDeg + dt * spinSpeed, 360f);
                    _sigilImg.style.rotate = new Rotate(new Angle(_sigilAngleDeg, AngleUnit.Degree));
                    float sScale = tele.IsPhaseAnnouncement
                        ? (0.96f + 0.14f * Mathf.Sin(_animClock * 4.2f))
                        : Mathf.Lerp(0.88f, isUltCast ? 1.12f : 1.04f, castPct);
                    _sigilImg.style.scale = new Scale(new Vector3(sScale, sScale, 1f));
                    _sigilImg.style.opacity = fastSpin ? 0.36f : 0.25f;
                    _sigilImg.tintColor = Color.Lerp(Color.white, pri, 0.40f);
                }
                else
                {
                    _sigilImg.style.display = DisplayStyle.None;
                }

                if (showAnnouncement)
                {
                    _announcementPill.style.display = DisplayStyle.Flex;
                    // Quando há conjuração simultânea, empilha o anúncio no topo do stage (y=224px, abaixo do cartão 46..215px).
                    _announcementPill.style.top = showCastBanner ? 0f : 50f;
                    string annUpper = tele.AnnouncementTitle.ToUpperInvariant();
                    if (!string.Equals(_announcementPill.text, annUpper, StringComparison.Ordinal))
                        _announcementPill.text = annUpper;

                    bool isDeadAnn = annUpper.Contains("DERROT") || annUpper.Contains("DEFEAT");
                    bool isRespawnAnn = annUpper.Contains("RENASC") || annUpper.Contains("RESPAWN");
                    bool isEnrageAnn = annUpper.Contains("ENFUR") || annUpper.Contains("ENRAG") || annUpper.Contains("FÚRIA") || annUpper.Contains("FURIA");
                    bool isPhaseAnn = tele.IsPhaseAnnouncement || annUpper.Contains("FASE") || annUpper.Contains("PHASE");

                    _announcementPill.EnableInClassList("is-dead", isDeadAnn);
                    _announcementPill.EnableInClassList("is-respawn", isRespawnAnn);
                    _announcementPill.EnableInClassList("is-enrage", isEnrageAnn);
                    _announcementPill.EnableInClassList("is-phase", isPhaseAnn && !isDeadAnn && !isRespawnAnn && !isEnrageAnn);

                    Color annBorder = isDeadAnn ? DeadSlate : (isRespawnAnn ? RespawnAccent : (isEnrageAnn ? EnrageAccent : pri));
                    SetBorderColor(_announcementPill, annBorder);
                    float annPulse = 1.0f + 0.04f * Mathf.Sin(_animClock * 7.5f);
                    _announcementPill.style.scale = new Scale(new Vector3(annPulse, annPulse, 1f));
                }
                else
                {
                    _announcementPill.style.display = DisplayStyle.None;
                    _announcementPill.style.top = 50f;
                }

                if (showCastBanner)
                {
                    _bannerFrameWrap.style.display = DisplayStyle.Flex;
                    if (showAnnouncement)
                    {
                        float pillH = _announcementPill.resolvedStyle.height;
                        float bannerTop = (float.IsNaN(pillH) || pillH < 10f) ? 56f : (pillH + 10f);
                        _bannerFrameWrap.style.top = bannerTop;
                    }
                    else
                    {
                        _bannerFrameWrap.style.top = 0f;
                    }
                    _bannerTagLbl.EnableInClassList("is-ult", isUltCast);
                    _bannerTagLbl.text = isUltCast
                        ? "ULTIMATE"
                        : (isPt ? "CONJURAÇÃO" : "INCOMING");

                    string src = !string.IsNullOrEmpty(tele.SourceTitle)
                        ? tele.SourceTitle
                        : (def != null
                            ? (isPt ? def.TitleBr : def.TitleEn)
                            : (fbDef != null ? (isPt ? fbDef.NamePt : fbDef.NameEn) : activeBossId));
                    float rem = Mathf.Max(0f, SafeFinite(tele.RemainingSec));
                    int remTenths = Mathf.CeilToInt(rem * 10f);
                    if (remTenths != _cachedTeleRemainTenths || !string.Equals(_cachedSourceText, src, StringComparison.Ordinal))
                    {
                        _cachedTeleRemainTenths = remTenths;
                        _cachedSourceText = src;
                        _bannerSourceLbl.text = rem > 0.01f
                            ? string.Concat(src, " · ", FormatSecondsTenths(rem))
                            : src;
                    }

                    string titleText = !string.IsNullOrEmpty(tele.SkillName)
                        ? tele.SkillName.ToUpperInvariant()
                        : (skDef != null
                            ? (isPt ? skDef.NameBr : skDef.NameEn).ToUpperInvariant()
                            : (fbSkDef != null ? (isPt ? fbSkDef.NamePt : fbSkDef.NameEn).ToUpperInvariant() : ""));
                    if (!string.Equals(_bannerTitleLbl.text, titleText, StringComparison.Ordinal))
                        _bannerTitleLbl.text = titleText;

                    _bannerCastFill.style.width = Length.Percent(castPct * 100f);
                    _bannerCastFill.style.backgroundColor = isUltCast
                        ? Color.Lerp(pri, EnrageAccent, castPct)
                        : Color.Lerp(pri, sec, castPct * 0.65f);

                    string rawHint = !string.IsNullOrEmpty(tele.CounterplayHint)
                        ? tele.CounterplayHint
                        : (skDef != null
                            ? (isPt ? skDef.CounterplayHintBr : skDef.CounterplayHintEn)
                            : (fbSkDef != null ? fbSkDef.GetCue(!isPt) : ""));
                    string hintText = string.IsNullOrEmpty(rawHint)
                        ? (isPt ? "Esquive fora da área antes do impacto" : "Dodge out of the hazard zone before impact")
                        : rawHint;
                    if (!string.Equals(_bannerHintLbl.text, hintText, StringComparison.Ordinal))
                        _bannerHintLbl.text = hintText;

                    if (_bannerUltDirectiveWrap != null)
                    {
                        if (isUltCast)
                        {
                            string patternKey = !string.IsNullOrEmpty(tele.UltPatternKey)
                                ? tele.UltPatternKey
                                : (skDef != null && !string.IsNullOrEmpty(skDef.UltPatternKey)
                                    ? skDef.UltPatternKey
                                    : (fbSkDef != null ? fbSkDef.UltPatternKey : ""));
                            ResolveUltDirective(
                                patternKey,
                                titleText,
                                rawHint,
                                tele.DeliveryKind,
                                isPt,
                                out string dirText,
                                out int dirCode,
                                out Color dirAccent);

                            if (_bannerUltDirectiveWrap.style.display != DisplayStyle.Flex)
                                _bannerUltDirectiveWrap.style.display = DisplayStyle.Flex;

                            if (!string.Equals(_cachedUltDirectiveText, dirText, StringComparison.Ordinal))
                            {
                                _cachedUltDirectiveText = dirText;
                                _bannerUltDirectiveLbl.text = dirText;
                            }
                            if (dirCode != _cachedUltDirectiveCode)
                            {
                                _cachedUltDirectiveCode = dirCode;
                                _bannerUltDirectiveWrap.EnableInClassList("is-safe-pocket", dirCode == 1);
                                _bannerUltDirectiveWrap.EnableInClassList("is-sweep-line", dirCode == 2);
                                _bannerUltDirectiveWrap.EnableInClassList("is-clock-rays", dirCode == 3);
                                _bannerUltDirectiveWrap.EnableInClassList("is-shock-ring", dirCode == 4);
                                _bannerUltDirectiveWrap.EnableInClassList("is-multi-beat", dirCode == 5);
                                _bannerUltPipLeft.style.backgroundColor = dirAccent;
                                _bannerUltPipRight.style.backgroundColor = dirAccent;
                                SetBorderColor(_bannerUltDirectiveWrap, dirAccent);
                            }

                            float dirPulse = 0.5f + 0.5f * Mathf.Sin(_animClock * 11.0f);
                            float pipAlpha = 0.55f + 0.45f * dirPulse;
                            _bannerUltPipLeft.style.opacity = pipAlpha;
                            _bannerUltPipRight.style.opacity = pipAlpha;
                            float dirScale = 1.0f + 0.025f * dirPulse;
                            _bannerUltDirectiveWrap.style.scale = new Scale(new Vector3(dirScale, dirScale, 1f));
                        }
                        else if (_bannerUltDirectiveWrap.style.display != DisplayStyle.None)
                        {
                            _bannerUltDirectiveWrap.style.display = DisplayStyle.None;
                        }
                    }

                    string descText = skDef != null ? (isPt ? skDef.DescriptionBr : skDef.DescriptionEn) : "";
                    if (!string.IsNullOrEmpty(descText))
                    {
                        _bannerDescLbl.style.display = DisplayStyle.Flex;
                        if (!string.Equals(_bannerDescLbl.text, descText, StringComparison.Ordinal))
                            _bannerDescLbl.text = descText;
                    }
                    else
                    {
                        _bannerDescLbl.style.display = DisplayStyle.None;
                    }
                }
                else
                {
                    _bannerFrameWrap.style.display = DisplayStyle.None;
                    _bannerFrameWrap.style.top = 0f;
                    if (_bannerUltDirectiveWrap != null)
                        _bannerUltDirectiveWrap.style.display = DisplayStyle.None;
                }
            }

            if (!needCanvas)
            {
                if (_telegraphCanvas.style.display != DisplayStyle.None || _telegraphCanvas.Alpha > 0f || _telegraphCanvas.IsEnraged)
                {
                    _telegraphCanvas.TelegraphActive = false;
                    _telegraphCanvas.Alpha = 0f;
                    _telegraphCanvas.IsEnraged = false;
                    _telegraphCanvas.ShockwaveProgress01 = 0f;
                    _telegraphCanvas.style.display = DisplayStyle.None;
                    _telegraphCanvas.MarkDirtyRepaint();
                }
            }
            else
            {
                string effBossId = !string.IsNullOrEmpty(tele.BossId) ? tele.BossId : (card.BossId ?? "");
                bool effSame = string.Equals(effBossId, _renderedBossId, StringComparison.OrdinalIgnoreCase);
                DriveBossDef effDef = effSame ? _cachedBossDef : DriveBossPackCatalog.FindById(effBossId);
                DriveBossFaltandoDef effFbDef = effSame
                    ? _cachedFaltandoDef
                    : (effDef == null ? DriveBossFaltandoCatalog.FindById(effBossId) : null);
                DriveBossSkillDef effSkill = GetSkillDef(effDef, tele.SkillSlotIndex);
                DriveBossFaltandoSkillDef effFbSkill = GetFaltandoSkillDef(effFbDef, tele.SkillSlotIndex);
                bool effUlt = tele.IsUltimate
                    || (effSkill != null && effSkill.IsUltimate)
                    || (effFbSkill != null && effFbSkill.IsUltimate);

                Color cPri = ParseHex(!string.IsNullOrEmpty(tele.PrimaryHex)
                    ? tele.PrimaryHex
                    : (effSkill != null
                        ? effSkill.PrimaryHex
                        : (effDef != null ? effDef.PrimaryHex : (effFbDef != null ? effFbDef.PalettePrimaryHex : null))), DefaultPrimary);
                Color cSec = ParseHex(!string.IsNullOrEmpty(tele.SecondaryHex)
                    ? tele.SecondaryHex
                    : (effSkill != null
                        ? effSkill.SecondaryHex
                        : (effDef != null ? effDef.SecondaryHex : (effFbDef != null ? effFbDef.PaletteAccentHex : null))), DefaultSecondary);

                _telegraphCanvas.style.display = DisplayStyle.Flex;
                _telegraphCanvas.TelegraphActive = showCastBanner;
                _telegraphCanvas.DeliveryKind = tele.DeliveryKind;
                _telegraphCanvas.Primary = cPri;
                _telegraphCanvas.Secondary = cSec;
                _telegraphCanvas.Progress01 = SafeClamp01(tele.Progress01);
                _telegraphCanvas.Alpha = showCastBanner ? 1f : 0f;
                _telegraphCanvas.TimeSec = _animClock;
                _telegraphCanvas.IsUltimate = effUlt;
                _telegraphCanvas.IsEnraged = isEnraged;
                _telegraphCanvas.ShockwaveProgress01 = shockwaveProgress;
                _telegraphCanvas.ShockwaveColor = _shockwaveColor;
                _telegraphCanvas.MarkDirtyRepaint();
            }
        }

        private void SyncDebuffs(IReadOnlyList<DriveBossDebuffState> debuffs)
        {
            if (_debuffRow == null) return;
            int count = debuffs != null ? debuffs.Count : 0;
            if (count <= 0)
            {
                if (_debuffRow.style.display != DisplayStyle.None)
                {
                    _debuffRow.style.display = DisplayStyle.None;
                    for (int i = 0; i < MaxDebuffPills; i++)
                        _debuffPool[i].Root.style.display = DisplayStyle.None;
                    _debuffMorePill.style.display = DisplayStyle.None;
                }
                return;
            }

            _debuffRow.style.display = DisplayStyle.Flex;
            int renderCount = count < MaxDebuffPills ? count : MaxDebuffPills;

            for (int i = 0; i < renderCount; i++)
            {
                DriveBossDebuffState d = debuffs[i];
                DebuffPillWidgets pill = _debuffPool[i];
                pill.Root.style.display = DisplayStyle.Flex;

                Color accent = ParseHex(d.AccentHex, EnrageAccent);
                pill.TimerFill.style.backgroundColor = accent;
                SetBorderColor(pill.Root, accent);

                string label = d.Label ?? "";
                if (!string.Equals(pill.CachedLabel, label, StringComparison.Ordinal))
                {
                    pill.CachedLabel = label;
                    pill.NameLbl.text = label;
                    pill.ObservedMaxDuration = Mathf.Max(1f, SafeFinite(d.RemainingSec));
                }

                // Nunca carrega miniaturas de skill de DriveBosses/Skills/ (respeita DriveBossSkillThumbnailsEnabled == false)
                string iconPath = d.IconPath ?? "";
                bool blockDriveSkillIcons =
                    !DriveBossPackCatalog.DriveBossSkillThumbnailsEnabled
                    || !DriveBossFaltandoCatalog.DriveBossSkillThumbnailsEnabled;
                if (blockDriveSkillIcons
                    && iconPath.IndexOf("DriveBosses/", StringComparison.OrdinalIgnoreCase) >= 0
                    && iconPath.IndexOf("DriveBosses/Portraits/", StringComparison.OrdinalIgnoreCase) < 0
                    && iconPath.IndexOf("DriveBosses/Sigils/", StringComparison.OrdinalIgnoreCase) < 0)
                    iconPath = "";
                if (iconPath.IndexOf("DriveBosses/Skills/", StringComparison.OrdinalIgnoreCase) >= 0)
                    iconPath = "";

                if (!string.Equals(pill.CachedIconPath, iconPath, StringComparison.OrdinalIgnoreCase))
                {
                    pill.CachedIconPath = iconPath;
                    Texture2D tex = !string.IsNullOrEmpty(iconPath) ? LoadTex(iconPath) : null;
                    pill.IconImg.image = tex;
                    pill.IconImg.style.display = tex != null ? DisplayStyle.Flex : DisplayStyle.None;
                    pill.Root.style.backgroundColor = NeutralPillBg;
                }

                float rem = Mathf.Max(0f, SafeFinite(d.RemainingSec));
                if (rem > pill.ObservedMaxDuration)
                    pill.ObservedMaxDuration = rem;

                int tenths = Mathf.CeilToInt(rem * 10f);
                if (tenths != pill.CachedTenths)
                {
                    pill.CachedTenths = tenths;
                    pill.TimeLbl.text = FormatSecondsTenths(rem);
                }

                float frac = pill.ObservedMaxDuration > 0.01f ? Mathf.Clamp01(rem / pill.ObservedMaxDuration) : 0f;
                pill.TimerFill.style.width = Length.Percent(frac * 100f);
            }

            for (int i = renderCount; i < MaxDebuffPills; i++)
                _debuffPool[i].Root.style.display = DisplayStyle.None;

            int overflow = count - MaxDebuffPills;
            if (overflow > 0)
            {
                _debuffMorePill.style.display = DisplayStyle.Flex;
                if (overflow != _cachedOverflowCount)
                {
                    _cachedOverflowCount = overflow;
                    _debuffMoreLbl.text = string.Concat("+", overflow.ToString(CultureInfo.InvariantCulture));
                }
            }
            else
            {
                _debuffMorePill.style.display = DisplayStyle.None;
                _cachedOverflowCount = 0;
            }
        }

        private static DriveBossSkillDef GetSkillDef(DriveBossDef def, int slotIndex)
        {
            if (def == null || def.Skills == null || slotIndex < 0 || slotIndex >= def.Skills.Count)
                return null;
            return def.Skills[slotIndex];
        }

        private static DriveBossFaltandoSkillDef GetFaltandoSkillDef(DriveBossFaltandoDef def, int slotIndex)
        {
            if (def == null || def.Skills == null || slotIndex < 0 || slotIndex >= def.Skills.Count)
                return null;
            return def.Skills[slotIndex];
        }

        private static void ResolveUltDirective(
            string patternKey,
            string castTitle,
            string hintText,
            DriveBossDeliveryKind deliveryKind,
            bool isPt,
            out string directiveText,
            out int directiveCode,
            out Color accentColor)
        {
            directiveCode = ClassifyUltDirective(patternKey, castTitle, hintText, deliveryKind);
            switch (directiveCode)
            {
                case 1:
                    directiveText = isPt ? "CORRA PARA O ANEL SEGURO" : "RUN INTO THE SAFE RING";
                    accentColor = SafePocketAccent;
                    break;
                case 2:
                    directiveText = isPt ? "ESQUIVE A LINHA VARREDORA" : "DODGE THE SWEEPING LINE";
                    accentColor = SweepLineAccent;
                    break;
                case 3:
                    directiveText = isPt ? "ENTRE NOS RAIOS 360" : "STEP BETWEEN THE 360 RAYS";
                    accentColor = ClockRaysAccent;
                    break;
                case 4:
                    directiveText = isPt ? "SALTE A ONDA DE CHOQUE" : "JUMP OVER THE SHOCKWAVE";
                    accentColor = ShockRingAccent;
                    break;
                case 5:
                    directiveText = isPt ? "SEQUÊNCIA MULTI-GOLPE - MOVA-SE" : "MULTI-BEAT SEQUENCE - KEEP MOVING";
                    accentColor = MultiBeatAccent;
                    break;
                case 6:
                    directiveText = isPt ? "SAIA DO CONE FRONTAL" : "EXIT THE FRONTAL CONE";
                    accentColor = SweepLineAccent;
                    break;
                case 7:
                    directiveText = isPt ? "DESVIE DA INVESTIDA LETAL" : "EVADE THE LETHAL DASH";
                    accentColor = ClockRaysAccent;
                    break;
                case 8:
                    directiveText = isPt ? "QUEBRE O ESCUDO DE FASE" : "BREAK THE PHASE SHIELD";
                    accentColor = GoldAccent;
                    break;
                case 9:
                    directiveText = isPt ? "ELIMINE AS INVOCAÇÕES" : "CLEAR THE SUMMONS";
                    accentColor = GoldAccent;
                    break;
                default:
                    directiveText = isPt ? "SAIA DA ZONA DE PERIGO" : "LEAVE THE DANGER ZONE";
                    accentColor = EnrageAccent;
                    break;
            }
        }

        private static int ClassifyUltDirective(
            string patternKey,
            string castTitle,
            string hintText,
            DriveBossDeliveryKind deliveryKind)
        {
            if (!string.IsNullOrEmpty(patternKey))
            {
                if (ContainsIgnoreCase(patternKey, "SafePocket") || ContainsIgnoreCase(patternKey, "safe_pocket"))
                    return 1;
                if (ContainsIgnoreCase(patternKey, "Sweeping") || ContainsIgnoreCase(patternKey, "StraightLine") || ContainsIgnoreCase(patternKey, "sweep_line"))
                    return 2;
                if (ContainsIgnoreCase(patternKey, "ClockRay") || ContainsIgnoreCase(patternKey, "clock_ray") || ContainsIgnoreCase(patternKey, "360"))
                    return 3;
                if (ContainsIgnoreCase(patternKey, "ShockRing")
                    || ContainsIgnoreCase(patternKey, "shock_ring")
                    || ContainsIgnoreCase(patternKey, "ExpandingShock")
                    || ContainsIgnoreCase(patternKey, "ExpandingRing")
                    || ContainsIgnoreCase(patternKey, "expanding_ring"))
                    return 4;
                if (ContainsIgnoreCase(patternKey, "MultiBeat") || ContainsIgnoreCase(patternKey, "multi_beat"))
                    return 5;
            }

            int fromTitle = ClassifyUltFromText(castTitle);
            if (fromTitle > 0)
                return fromTitle;

            int fromHint = ClassifyUltFromText(hintText);
            if (fromHint > 0)
                return fromHint;

            switch (deliveryKind)
            {
                case DriveBossDeliveryKind.MeteorDrop:
                    return 1;
                case DriveBossDeliveryKind.LineBeam:
                    return 2;
                case DriveBossDeliveryKind.RadialNova:
                    return 3;
                case DriveBossDeliveryKind.SlamRing:
                    return 4;
                case DriveBossDeliveryKind.FrontalCone:
                    return 6;
                case DriveBossDeliveryKind.GapCloseStrike:
                    return 7;
                case DriveBossDeliveryKind.WardBarrier:
                    return 8;
                case DriveBossDeliveryKind.SummonPulse:
                    return 9;
                default:
                    return 0;
            }
        }

        private static int ClassifyUltFromText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            if (ContainsIgnoreCase(text, "ANEL SEGURO")
                || ContainsIgnoreCase(text, "SAFE RING")
                || ContainsIgnoreCase(text, "SAFE POCKET")
                || ContainsIgnoreCase(text, "ZONA SEGURA")
                || ContainsIgnoreCase(text, "ABRIGO")
                || ContainsIgnoreCase(text, "SANTUÁRIO")
                || ContainsIgnoreCase(text, "SANTUARIO")
                || ContainsIgnoreCase(text, "CÚPULA")
                || ContainsIgnoreCase(text, "CUPULA"))
                return 1;

            if (ContainsIgnoreCase(text, "360")
                || ContainsIgnoreCase(text, "RELÓGIO")
                || ContainsIgnoreCase(text, "RELOGIO")
                || ContainsIgnoreCase(text, "CLOCK")
                || ContainsIgnoreCase(text, "RAIO")
                || ContainsIgnoreCase(text, "RAY")
                || ContainsIgnoreCase(text, "PRISMA")
                || ContainsIgnoreCase(text, "ÓRBITA")
                || ContainsIgnoreCase(text, "ORBITA"))
                return 3;

            if (ContainsIgnoreCase(text, "VARREDOR")
                || ContainsIgnoreCase(text, "VARREDUR")
                || ContainsIgnoreCase(text, "SWEEP")
                || ContainsIgnoreCase(text, "LINHA")
                || ContainsIgnoreCase(text, "FEIXE")
                || ContainsIgnoreCase(text, "BEAM")
                || ContainsIgnoreCase(text, "CORTE"))
                return 2;

            if (ContainsIgnoreCase(text, "ONDA DE CHOQUE")
                || ContainsIgnoreCase(text, "ONDA")
                || ContainsIgnoreCase(text, "CHOQUE")
                || ContainsIgnoreCase(text, "SHOCK")
                || ContainsIgnoreCase(text, "TREMOR")
                || ContainsIgnoreCase(text, "IMPACTO"))
                return 4;

            if (ContainsIgnoreCase(text, "MULTI")
                || ContainsIgnoreCase(text, "SEQUÊNCIA")
                || ContainsIgnoreCase(text, "SEQUENCIA")
                || ContainsIgnoreCase(text, "CADÊNCIA")
                || ContainsIgnoreCase(text, "CADENCIA")
                || ContainsIgnoreCase(text, "BEAT"))
                return 5;

            return 0;
        }

        private static bool ContainsIgnoreCase(string haystack, string needle)
        {
            return haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Texture2D LoadBossPortrait(string bossId, DriveBossDef def)
        {
            if (def != null && !string.IsNullOrEmpty(def.PortraitResourcePath))
            {
                Texture2D fromDef = LoadTex(def.PortraitResourcePath);
                if (fromDef != null) return fromDef;
            }
            if (string.IsNullOrEmpty(bossId)) return null;
            string p1 = string.Concat("Textures/UI/DriveBosses/Portraits/portrait_", bossId);
            Texture2D tex = LoadTex(p1);
            if (tex != null) return tex;
            if (!bossId.StartsWith("db_", StringComparison.OrdinalIgnoreCase))
                return LoadTex(string.Concat("Textures/UI/DriveBosses/Portraits/portrait_db_", bossId));
            return null;
        }

        private static Texture2D LoadBossSigil(string bossId, DriveBossDef def)
        {
            if (def != null && !string.IsNullOrEmpty(def.SigilResourcePath))
            {
                Texture2D fromDef = LoadTex(def.SigilResourcePath);
                if (fromDef != null) return fromDef;
            }
            if (string.IsNullOrEmpty(bossId)) return null;
            string s1 = string.Concat("Textures/UI/DriveBosses/Sigils/vfx_db_sigil_", bossId);
            Texture2D tex = LoadTex(s1);
            if (tex != null) return tex;
            if (!bossId.StartsWith("db_", StringComparison.OrdinalIgnoreCase))
                return LoadTex(string.Concat("Textures/UI/DriveBosses/Sigils/vfx_db_sigil_db_", bossId));
            return null;
        }

        private static Texture2D LoadTex(string resPath)
        {
            if (string.IsNullOrEmpty(resPath)) return null;
            if (TexCache.TryGetValue(resPath, out Texture2D cached) && cached != null)
                return cached;
            Texture2D tex = Resources.Load<Texture2D>(resPath);
            if (tex != null)
                TexCache[resPath] = tex;
            else
                TexCache.Remove(resPath);
            return tex;
        }

        private static string FormatSecondsTenths(float sec)
        {
            return string.Concat(Mathf.Max(0f, SafeFinite(sec)).ToString("0.0", CultureInfo.InvariantCulture), "s");
        }

        private static string FormatMmSs(int totalSec)
        {
            int s = Mathf.Max(0, totalSec);
            int mins = s / 60;
            int rem = s % 60;
            return string.Concat(
                mins.ToString("00", CultureInfo.InvariantCulture),
                ":",
                rem.ToString("00", CultureInfo.InvariantCulture));
        }

        private static string FormatCompact(float val)
        {
            float v = Mathf.Max(0f, SafeFinite(val));
            if (v >= 1000000f)
                return string.Concat((v * 0.000001f).ToString("0.00", CultureInfo.InvariantCulture), "M");
            if (v >= 10000f)
                return string.Concat((v * 0.001f).ToString("0.0", CultureInfo.InvariantCulture), "k");
            return v.ToString("0", CultureInfo.InvariantCulture);
        }

        private static float SafeFinite(float val)
        {
            return (float.IsNaN(val) || float.IsInfinity(val)) ? 0f : val;
        }

        private static float SafeClamp01(float val)
        {
            return (float.IsNaN(val) || float.IsInfinity(val)) ? 0f : Mathf.Clamp01(val);
        }

        private static void SetBorderColor(VisualElement el, Color c)
        {
            if (el == null) return;
            el.style.borderTopColor = c;
            el.style.borderBottomColor = c;
            el.style.borderLeftColor = c;
            el.style.borderRightColor = c;
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }

        public void Dispose()
        {
            SetBossCardVisible(false);

            if (_telegraphCanvas != null)
            {
                _telegraphCanvas.Detach();
                _telegraphCanvas = null;
            }

            if (_root != null)
            {
                _root.RemoveFromHierarchy();
                _root = null;
            }

            Array.Clear(_skillPills, 0, _skillPills.Length);
            Array.Clear(_debuffPool, 0, _debuffPool.Length);

            _bossWrap = null;
            _bossCard = null;
            _cardShockwave = null;
            _phaseRing = null;
            _portraitClip = null;
            _portraitImg = null;
            _portraitBezelImg = null;
            _bossNameLbl = null;
            _bossMetaLbl = null;
            _phaseBadgeLbl = null;
            _hpGhostFill = null;
            _hpFill = null;
            _phasePip65 = null;
            _phasePip30 = null;
            _hpTextLbl = null;
            _wardTrack = null;
            _wardFill = null;
            _tooltipBox = null;
            _tooltipTitleLbl = null;
            _tooltipDescLbl = null;
            _tooltipHintLbl = null;

            _bannerStage = null;
            _sigilImg = null;
            _announcementPill = null;
            _bannerFrameWrap = null;
            _bannerTagLbl = null;
            _bannerSourceLbl = null;
            _bannerTitleLbl = null;
            _bannerCastFill = null;
            _bannerUltDirectiveWrap = null;
            _bannerUltPipLeft = null;
            _bannerUltPipRight = null;
            _bannerUltDirectiveLbl = null;
            _bannerHintLbl = null;
            _bannerDescLbl = null;
            _debuffRow = null;
            _debuffMorePill = null;
            _debuffMoreLbl = null;

            _renderedBossId = "";
            _loadedSigilBossId = "";
            _cachedBossDef = null;
            _cachedFaltandoDef = null;
            _cachedUltDirectiveText = "";
            _cachedUltDirectiveCode = int.MinValue;
            _animClock = 0f;
            _sigilAngleDeg = 0f;
            _shockwaveTimer = -1f;
            _lastWasPhaseAnnouncement = false;
            _lastWasDyingOrRespawning = false;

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
                    ClearTextureCache();
            }
        }
    }
}
