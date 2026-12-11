using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public struct CosmicSandPalette
    {
        public Color DeepBase;
        public Color MidSand;
        public Color BrightSand;
        public Color MeniscusGlow;
        public Color SparkTint;
        public Color ReadyBloom;

        public static CosmicSandPalette SolarGold => new CosmicSandPalette
        {
            DeepBase = new Color(0.24f, 0.11f, 0.34f, 0.94f),
            MidSand = new Color(0.92f, 0.56f, 0.14f, 0.96f),
            BrightSand = new Color(1.00f, 0.88f, 0.42f, 0.98f),
            MeniscusGlow = new Color(1.00f, 0.96f, 0.78f, 1.00f),
            SparkTint = new Color(1.00f, 0.92f, 0.58f, 1.00f),
            ReadyBloom = new Color(0.46f, 1.00f, 0.88f, 1.00f)
        };

        public static CosmicSandPalette CelestialCyan => new CosmicSandPalette
        {
            DeepBase = new Color(0.08f, 0.16f, 0.38f, 0.94f),
            MidSand = new Color(0.14f, 0.68f, 0.96f, 0.96f),
            BrightSand = new Color(0.56f, 0.96f, 1.00f, 0.98f),
            MeniscusGlow = new Color(0.88f, 1.00f, 1.00f, 1.00f),
            SparkTint = new Color(0.76f, 0.96f, 1.00f, 1.00f),
            ReadyBloom = new Color(0.42f, 1.00f, 0.90f, 1.00f)
        };

        public static CosmicSandPalette BioEmerald => new CosmicSandPalette
        {
            DeepBase = new Color(0.06f, 0.22f, 0.24f, 0.94f),
            MidSand = new Color(0.14f, 0.82f, 0.56f, 0.96f),
            BrightSand = new Color(0.58f, 1.00f, 0.80f, 0.98f),
            MeniscusGlow = new Color(0.90f, 1.00f, 0.94f, 1.00f),
            SparkTint = new Color(0.72f, 1.00f, 0.84f, 1.00f),
            ReadyBloom = new Color(0.54f, 1.00f, 0.84f, 1.00f)
        };

        public static CosmicSandPalette NebulaAmethyst => new CosmicSandPalette
        {
            DeepBase = new Color(0.18f, 0.08f, 0.36f, 0.94f),
            MidSand = new Color(0.66f, 0.30f, 0.98f, 0.96f),
            BrightSand = new Color(0.98f, 0.78f, 0.44f, 0.98f),
            MeniscusGlow = new Color(1.00f, 0.92f, 1.00f, 1.00f),
            SparkTint = new Color(0.96f, 0.82f, 1.00f, 1.00f),
            ReadyBloom = new Color(0.64f, 0.98f, 1.00f, 1.00f)
        };

        public static CosmicSandPalette FromChromaticAccent(Color accent)
        {
            return new CosmicSandPalette
            {
                DeepBase = new Color(accent.r * 0.28f + 0.08f, accent.g * 0.22f + 0.06f, accent.b * 0.34f + 0.14f, 0.95f),
                MidSand = new Color(Mathf.Clamp01(accent.r * 0.92f), Mathf.Clamp01(accent.g * 0.92f), Mathf.Clamp01(accent.b * 0.96f), 0.96f),
                BrightSand = Color.Lerp(accent, new Color(1.00f, 0.94f, 0.72f, 1f), 0.52f),
                MeniscusGlow = Color.Lerp(accent, Color.white, 0.72f),
                SparkTint = Color.Lerp(accent, new Color(1.00f, 0.96f, 0.84f, 1f), 0.62f),
                ReadyBloom = new Color(0.52f, 1.00f, 0.90f, 1.00f)
            };
        }
    }

    /// <summary>
    /// Elemento vetorial AAA (Unity 6 UI Toolkit + Painter2D, zero alocação por frame) que simula
    /// areia cósmica fluídica viva dentro de uma câmara de vidro espacial:
    /// - 3 correntes ondulantes de areia/poeira estelar (base abissal, fluxo dourado/ciano e crista cáustica)
    /// - Menisco líquido orgânico na frente de avanço (sem corte reto robótico)
    /// - 76 grãos de areia cósmica animados (58 internos em fluxo + 18 grãos atraídos condensando durante a recarga)
    /// - Onda harmônica luminosa de conclusão ao atingir 100% PRONTO!
    /// </summary>
    public sealed class CosmicSandProgressBarElement : VisualElement
    {
        private struct SandGrain
        {
            public float U;            // 0..1 ao longo da largura
            public float V;            // 0..1 ao longo da altura
            public float Radius;       // tamanho do grão em px
            public float Speed;        // velocidade de deriva horizontal
            public float WaveAmp;      // amplitude de flutuação vertical
            public float WaveFreq;     // frequência harmônica
            public float Phase;        // fase individual
            public float SparkleRate;  // cintilação estelar
            public float TintMix;      // 0 = areia quente/brilhante, 1 = brilho cristalino
            public bool IsAttractor;   // grãos externos condensando no menisco durante a recarga
        }

        private const int GrainCount = 76;
        private const int WaveSlices = 24;

        private readonly SandGrain[] _grains = new SandGrain[GrainCount];
        private CosmicSandPalette _palette = CosmicSandPalette.SolarGold;

        private float _targetProgress01;
        private float _displayedProgress01;
        private float _smoothVelocity;
        private float _animTime;
        private float _readyWave01 = 1f;
        private float _castRipple01;
        private bool _isRecharging;
        private bool _isReady;
        private bool _wasReady;
        private IVisualElementScheduledItem _repaintSchedule;

        public float TargetProgress01 => _targetProgress01;
        public float DisplayedProgress01 => _displayedProgress01;
        public bool IsRecharging => _isRecharging;
        public bool IsReady => _isReady;

        public CosmicSandProgressBarElement()
        {
            name = "CosmicSandFluidCanvas";
            pickingMode = PickingMode.Ignore;
            AddToClassList("cosmic-sand-canvas");

            InitializeSandGrains();
            generateVisualContent += OnGenerateVisualContent;

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (!Application.isPlaying) return;
                _repaintSchedule?.Pause();
                _repaintSchedule = schedule.Execute(() =>
                {
                    AdvanceFluidAnimation(0.016f);
                    MarkDirtyRepaint();
                }).Every(16);
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                _repaintSchedule?.Pause();
                _repaintSchedule = null;
            });
        }

        private void InitializeSandGrains()
        {
            var rng = new System.Random(20261211);
            for (int i = 0; i < GrainCount; i++)
            {
                bool attractor = i >= 58;
                _grains[i] = new SandGrain
                {
                    U = (float)rng.NextDouble(),
                    V = 0.14f + (float)rng.NextDouble() * 0.72f,
                    Radius = attractor
                        ? 0.75f + (float)rng.NextDouble() * 1.15f
                        : 0.70f + (float)rng.NextDouble() * 1.55f,
                    Speed = attractor
                        ? 0.24f + (float)rng.NextDouble() * 0.34f
                        : 0.06f + (float)rng.NextDouble() * 0.16f,
                    WaveAmp = 0.04f + (float)rng.NextDouble() * 0.10f,
                    WaveFreq = 2.0f + (float)rng.NextDouble() * 3.8f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    SparkleRate = 3.2f + (float)rng.NextDouble() * 6.4f,
                    TintMix = (float)rng.NextDouble(),
                    IsAttractor = attractor
                };
            }
        }

        public void SetRechargeState(
            float targetProgress01,
            bool isRecharging,
            bool isReady,
            CosmicSandPalette palette,
            float deltaTime,
            bool forceReset = false)
        {
            float clampedTarget = Mathf.Clamp01(targetProgress01);
            _palette = palette;
            _isRecharging = isRecharging;
            _isReady = isReady;

            bool newlyCastReset = forceReset || (clampedTarget + 0.32f < _targetProgress01 && isRecharging);
            _targetProgress01 = clampedTarget;

            if (newlyCastReset)
            {
                _displayedProgress01 = clampedTarget;
                _smoothVelocity = 0f;
                _castRipple01 = 1f;
                _wasReady = false;
                _readyWave01 = 1f;
            }

            if (isReady && !_wasReady)
            {
                _wasReady = true;
                _readyWave01 = 0.001f;
            }
            else if (!isReady)
            {
                _wasReady = false;
            }

            AdvanceFluidAnimation(deltaTime > 0f ? deltaTime : 0.016f);
            MarkDirtyRepaint();
        }

        private void AdvanceFluidAnimation(float dt)
        {
            float safeDt = Mathf.Clamp(dt, 0.001f, 0.08f);
            _animTime = (_animTime + safeDt) % 600f;

            // Deslizamento crítico-amortecido suave e harmonioso (zero saltos secos!)
            if (Mathf.Abs(_targetProgress01 - _displayedProgress01) < 0.0005f)
            {
                _displayedProgress01 = _targetProgress01;
                _smoothVelocity = 0f;
            }
            else
            {
                float smoothTime = _isReady ? 0.065f : 0.085f;
                _displayedProgress01 = Mathf.SmoothDamp(
                    _displayedProgress01,
                    _targetProgress01,
                    ref _smoothVelocity,
                    smoothTime,
                    float.PositiveInfinity,
                    safeDt);
            }

            if (_readyWave01 < 1f)
                _readyWave01 = Mathf.Min(1f, _readyWave01 + safeDt * 1.25f);

            if (_castRipple01 > 0f)
                _castRipple01 = Mathf.Max(0f, _castRipple01 - safeDt * 2.4f);

            // Movimenta os 76 grãos de areia cósmica organicamente
            float flowBoost = _isRecharging ? 1.38f : 0.62f;
            for (int i = 0; i < GrainCount; i++)
            {
                ref var g = ref _grains[i];
                if (g.IsAttractor)
                {
                    // Grãos externos fluem suavemente em direção ao menisco, condensando energia na recarga
                    g.U -= g.Speed * safeDt * (1.15f + Mathf.Abs(_smoothVelocity) * 1.8f);
                    if (g.U < 0f) g.U += 1f;
                }
                else
                {
                    g.U += g.Speed * safeDt * flowBoost;
                    if (g.U > 1f) g.U -= 1f;
                }
            }
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (r.width < 8f || r.height < 4f) return;
            PaintFluidicCosmicSand(ctx.painter2D, r);
        }

        private void PaintFluidicCosmicSand(Painter2D p, Rect r)
        {
            float w = r.width;
            float h = r.height;
            float t = _animTime;
            float fill01 = Mathf.Clamp01(_displayedProgress01);
            float fillX = w * fill01;

            // 1. Profundidade de câmara de vidro cósmico + micro-estrelas de fundo no trecho vazio
            p.fillColor = new Color(0.01f, 0.02f, 0.06f, 0.56f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f));
            p.LineTo(new Vector2(w, 0f));
            p.LineTo(new Vector2(w, h * 0.42f));
            p.LineTo(new Vector2(0f, h * 0.42f));
            p.ClosePath();
            p.Fill();

            // Estrelas tênues no vácuo à frente da areia
            for (int s = 0; s < 14; s++)
            {
                float sx = ((s * 73.17f + t * 2.2f) % 100f) * 0.01f * w;
                if (sx <= fillX + 4f) continue;
                float sy = ((s * 41.31f + 17f) % 76f + 12f) * 0.01f * h;
                float twinkle = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(t * (2.6f + (s % 4)) + s * 1.9f));
                p.fillColor = new Color(0.72f, 0.88f, 1.00f, 0.26f * twinkle);
                p.BeginPath();
                p.Arc(new Vector2(sx, sy), 0.75f + (s % 2) * 0.35f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.ClosePath();
                p.Fill();
            }

            if (fillX > 1.0f)
            {
                // 2. Camada Base Abissal da Areia Fluídica (gradiente longitudinal contínuo)
                int slices = Mathf.Max(8, Mathf.Min(WaveSlices, Mathf.CeilToInt(fillX / 12f)));
                float dx = fillX / slices;
                float flowActivity = _isRecharging ? 1.0f : 0.48f;

                for (int i = 0; i < slices; i++)
                {
                    float x0 = i * dx;
                    float x1 = (i == slices - 1) ? fillX : (x0 + dx + 0.6f);
                    float u = (float)i / slices;
                    float waveHarm = 0.90f + 0.10f * Mathf.Sin(t * 3.2f - u * 6.5f);
                    Color baseCol = Color.Lerp(_palette.DeepBase, _palette.MidSand, Mathf.Pow(u, 0.65f));
                    p.fillColor = new Color(
                        Mathf.Clamp01(baseCol.r * waveHarm),
                        Mathf.Clamp01(baseCol.g * waveHarm),
                        Mathf.Clamp01(baseCol.b * waveHarm),
                        0.92f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(x0, 0f));
                    p.LineTo(new Vector2(x1, 0f));
                    p.LineTo(new Vector2(x1, h));
                    p.LineTo(new Vector2(x0, h));
                    p.ClosePath();
                    p.Fill();
                }

                // 3. Corrente Fluídica Intermediária (duna ondulante orgânica de areia cósmica!)
                p.fillColor = new Color(_palette.MidSand.r, _palette.MidSand.g, _palette.MidSand.b, 0.76f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, h));
                for (int i = 0; i <= slices; i++)
                {
                    float x = (i == slices) ? fillX : i * dx;
                    float edgeFade = Mathf.Clamp01((fillX - x) / 14f);
                    float yWave = h * (0.34f
                        + Mathf.Sin(x * 0.036f - t * 3.1f) * 0.13f * flowActivity
                        + Mathf.Cos(x * 0.072f + t * 2.1f) * 0.07f * flowActivity) * (0.65f + 0.35f * edgeFade);
                    p.LineTo(new Vector2(x, Mathf.Clamp(yWave, 1f, h - 1f)));
                }
                p.LineTo(new Vector2(fillX, h));
                p.ClosePath();
                p.Fill();

                // 4. Corrente Superior Luminosa (seda líquida de poeira estelar dourada/ciano)
                p.fillColor = new Color(_palette.BrightSand.r, _palette.BrightSand.g, _palette.BrightSand.b, 0.54f);
                p.BeginPath();
                for (int i = 0; i <= slices; i++)
                {
                    float x = (i == slices) ? fillX : i * dx;
                    float yTop = h * (0.28f
                        + Mathf.Sin(x * 0.052f - t * 4.4f + 1.1f) * 0.14f * flowActivity
                        + Mathf.Sin(x * 0.024f - t * 1.9f) * 0.08f);
                    if (i == 0) p.MoveTo(new Vector2(x, Mathf.Clamp(yTop, 1f, h - 2f)));
                    else p.LineTo(new Vector2(x, Mathf.Clamp(yTop, 1f, h - 2f)));
                }
                for (int i = slices; i >= 0; i--)
                {
                    float x = (i == slices) ? fillX : i * dx;
                    float bandThickness = h * (0.24f + 0.08f * Mathf.Sin(x * 0.04f - t * 2.8f));
                    float yBot = h * (0.28f
                        + Mathf.Sin(x * 0.052f - t * 4.4f + 1.1f) * 0.14f * flowActivity
                        + Mathf.Sin(x * 0.024f - t * 1.9f) * 0.08f) + bandThickness;
                    p.LineTo(new Vector2(x, Mathf.Clamp(yBot, 2f, h)));
                }
                p.ClosePath();
                p.Fill();

                // 5. Filamento Cáustico Fino (brilho líquido serpenteante)
                p.strokeColor = new Color(_palette.MeniscusGlow.r, _palette.MeniscusGlow.g, _palette.MeniscusGlow.b, 0.44f);
                p.lineWidth = 1.35f;
                p.BeginPath();
                for (int i = 0; i <= slices; i++)
                {
                    float x = (i == slices) ? fillX : i * dx;
                    float cy = h * (0.46f
                        + Mathf.Sin(x * 0.046f - t * 4.9f + 2.3f) * 0.18f * flowActivity
                        + Mathf.Cos(x * 0.095f - t * 3.1f) * 0.07f);
                    if (i == 0) p.MoveTo(new Vector2(x, cy));
                    else p.LineTo(new Vector2(x, cy));
                }
                p.Stroke();

                // 6. Grãos de Areia Cósmica Internos fluindo em suspensão luminosa
                for (int i = 0; i < GrainCount; i++)
                {
                    ref readonly var g = ref _grains[i];
                    if (g.IsAttractor) continue;

                    float gx = g.U * fillX;
                    float gy = (g.V + Mathf.Sin(t * g.WaveFreq + g.Phase + gx * 0.03f) * g.WaveAmp) * h;
                    gy = Mathf.Clamp(gy, 1.5f, h - 1.5f);

                    float sparkle = 0.45f + 0.55f * Mathf.Sin(t * g.SparkleRate + g.Phase);
                    float frontBoost = Mathf.Clamp01(1f - (fillX - gx) / 38f) * 0.35f;
                    Color gCol = Color.Lerp(_palette.SparkTint, Color.white, g.TintMix * 0.65f + frontBoost);
                    p.fillColor = new Color(gCol.r, gCol.g, gCol.b, Mathf.Clamp01((0.46f + 0.48f * sparkle + frontBoost) * 0.92f));
                    p.BeginPath();
                    p.Arc(new Vector2(gx, gy), g.Radius * (0.82f + 0.32f * sparkle), Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();
                }

                // 7. Menisco Líquido Orgânico na Frente de Avanço (recarga em curso)
                if (fill01 > 0.015f && fill01 < 0.996f)
                {
                    float tipPulse = 0.74f + 0.26f * Mathf.Sin(t * 7.2f);
                    float haloW = Mathf.Min(26f, fillX);

                    // Halo quente difuso atrás do menisco
                    p.fillColor = new Color(_palette.BrightSand.r, _palette.BrightSand.g, _palette.BrightSand.b, 0.36f * tipPulse);
                    p.BeginPath();
                    p.MoveTo(new Vector2(Mathf.Max(0f, fillX - haloW), 0f));
                    const int mSegs = 8;
                    for (int m = 0; m <= mSegs; m++)
                    {
                        float fy = (float)m / mSegs;
                        float curve = Mathf.Sin(fy * Mathf.PI) * 5.2f + Mathf.Sin(t * 8.0f + fy * 7.5f) * 1.4f;
                        p.LineTo(new Vector2(Mathf.Min(w, fillX + curve), fy * h));
                    }
                    p.LineTo(new Vector2(Mathf.Max(0f, fillX - haloW), h));
                    p.ClosePath();
                    p.Fill();

                    // Crista luminosa do menisco (arco líquido branco-dourado/ciano)
                    p.strokeColor = new Color(_palette.MeniscusGlow.r, _palette.MeniscusGlow.g, _palette.MeniscusGlow.b, 0.94f * tipPulse);
                    p.lineWidth = 2.2f;
                    p.BeginPath();
                    for (int m = 0; m <= mSegs; m++)
                    {
                        float fy = (float)m / mSegs;
                        float curve = Mathf.Sin(fy * Mathf.PI) * 5.2f + Mathf.Sin(t * 8.0f + fy * 7.5f) * 1.4f;
                        Vector2 pt = new Vector2(Mathf.Min(w, fillX + curve), fy * h);
                        if (m == 0) p.MoveTo(pt);
                        else p.LineTo(pt);
                    }
                    p.Stroke();
                }

                // 8. Brilho especular de tubo de cristal + reflexo diagonal deslizante
                p.fillColor = new Color(1f, 1f, 1f, 0.22f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(fillX, 0f));
                p.LineTo(new Vector2(fillX, h * 0.24f));
                p.LineTo(new Vector2(0f, h * 0.24f));
                p.ClosePath();
                p.Fill();

                float sheenPeriod = w + 120f;
                float sheenX = ((t * 145f) % sheenPeriod) - 60f;
                if (sheenX < fillX + 26f)
                {
                    float aTop = Mathf.Clamp(sheenX, 0f, fillX);
                    float bTop = Mathf.Clamp(sheenX + 28f, 0f, fillX);
                    float aBot = Mathf.Clamp(sheenX - 18f, 0f, fillX);
                    float bBot = Mathf.Clamp(sheenX + 10f, 0f, fillX);
                    if (bTop > aTop + 0.5f || bBot > aBot + 0.5f)
                    {
                        p.fillColor = new Color(1f, 0.98f, 0.92f, 0.16f);
                        p.BeginPath();
                        p.MoveTo(new Vector2(aTop, 0f));
                        p.LineTo(new Vector2(bTop, 0f));
                        p.LineTo(new Vector2(bBot, h));
                        p.LineTo(new Vector2(aBot, h));
                        p.ClosePath();
                        p.Fill();
                    }
                }
            }

            // 9. Grãos de Areia Cósmica Atraídos (condensando suavemente para dentro do menisco durante a recarga!)
            if (_isRecharging && fill01 < 0.99f)
            {
                float attractSpan = Mathf.Min(52f, w - fillX);
                if (attractSpan > 4f)
                {
                    for (int i = 0; i < GrainCount; i++)
                    {
                        ref readonly var g = ref _grains[i];
                        if (!g.IsAttractor) continue;

                        float gx = fillX + g.U * attractSpan;
                        float pullRatio = 1f - g.U; // mais forte e centralizado perto do menisco
                        float gy = Mathf.Lerp(g.V, 0.5f, pullRatio * 0.45f) * h
                                 + Mathf.Sin(t * g.WaveFreq + g.Phase) * (h * g.WaveAmp * (1f - pullRatio * 0.4f));
                        gy = Mathf.Clamp(gy, 1.5f, h - 1.5f);

                        float alpha = pullRatio * (0.45f + 0.55f * Mathf.Sin(t * g.SparkleRate + g.Phase));
                        if (alpha <= 0.04f) continue;

                        p.fillColor = new Color(_palette.SparkTint.r, _palette.SparkTint.g, _palette.SparkTint.b, Mathf.Clamp01(alpha * 0.85f));
                        p.BeginPath();
                        p.Arc(new Vector2(gx, gy), g.Radius * (0.65f + 0.45f * pullRatio), Angle.Degrees(0f), Angle.Degrees(360f));
                        p.ClosePath();
                        p.Fill();
                    }
                }
            }

            // 10. Pulso sutil de reinício ao disparar habilidade (dispersão de areia estelar)
            if (_castRipple01 > 0.01f)
            {
                p.fillColor = new Color(_palette.MeniscusGlow.r, _palette.MeniscusGlow.g, _palette.MeniscusGlow.b, _castRipple01 * 0.34f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(w * (1f - _castRipple01 * 0.55f), 0f));
                p.LineTo(new Vector2(w * (1f - _castRipple01 * 0.55f), h));
                p.LineTo(new Vector2(0f, h));
                p.ClosePath();
                p.Fill();
            }

            // 11. Onda Harmônica Radiante ao completar 100% PRONTO!
            if (_readyWave01 > 0.001f && _readyWave01 < 0.999f)
            {
                float waveCenter = _readyWave01 * (w + 90f) - 45f;
                float bandW = 68f;
                float fade = Mathf.Sin(_readyWave01 * Mathf.PI);
                float xL = Mathf.Clamp(waveCenter - bandW * 0.5f, 0f, w);
                float xR = Mathf.Clamp(waveCenter + bandW * 0.5f, 0f, w);
                if (xR > xL + 1f)
                {
                    p.fillColor = new Color(_palette.ReadyBloom.r, _palette.ReadyBloom.g, _palette.ReadyBloom.b, 0.52f * fade);
                    p.BeginPath();
                    p.MoveTo(new Vector2(xL, 0f));
                    p.LineTo(new Vector2(xR, 0f));
                    p.LineTo(new Vector2(Mathf.Clamp(xR - 14f, 0f, w), h));
                    p.LineTo(new Vector2(Mathf.Clamp(xL - 14f, 0f, w), h));
                    p.ClosePath();
                    p.Fill();
                }
            }
            else if (_isReady)
            {
                // Respiração harmônica suave enquanto exibe "100% · PRONTO!"
                float breathe = 0.08f + 0.07f * Mathf.Sin(t * 4.5f);
                p.fillColor = new Color(_palette.ReadyBloom.r, _palette.ReadyBloom.g, _palette.ReadyBloom.b, breathe);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(w, 0f));
                p.LineTo(new Vector2(w, h));
                p.LineTo(new Vector2(0f, h));
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
