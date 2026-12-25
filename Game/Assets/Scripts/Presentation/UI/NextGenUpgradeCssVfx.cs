using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Motor visual CSS/USS + Painter2D de última geração para efeitos de Upgrade no Planet Discover
    /// (Forja de Armas +0→+11, Sacrifício de XP, Fusão de Gemas 2→1, Desmontagem e Evolução de Habilidades).
    /// Zero alocações por frame, 100% vetorial nítido em qualquer resolução (720p→4K) e compatível com Unity 6 UI Toolkit.
    /// </summary>
    public static class NextGenUpgradeCssVfx
    {
        public struct UpgradePalette
        {
            public Color Primary;
            public Color Secondary;
            public Color Core;
        }

        public static UpgradePalette GetWeaponEnhancePalette(int enhanceLevel)
        {
            if (enhanceLevel >= 14)
            {
                return new UpgradePalette
                {
                    Primary = new Color(1.00f, 0.94f, 0.56f, 1f),   // Ouro Celestial Supremo (+14..+17)
                    Secondary = new Color(0.28f, 0.96f, 1.00f, 1f), // Prisma Quântico Ciano
                    Core = new Color(1.00f, 1.00f, 1.00f, 1f)
                };
            }
            if (enhanceLevel >= 10)
            {
                return new UpgradePalette
                {
                    Primary = new Color(1.00f, 0.88f, 0.42f, 1f),   // Ouro Prismático Mítico
                    Secondary = new Color(1.00f, 0.34f, 0.86f, 1f), // Magenta Hiper-Neon
                    Core = new Color(1.00f, 1.00f, 1.00f, 1f)
                };
            }
            if (enhanceLevel >= 7)
            {
                return new UpgradePalette
                {
                    Primary = new Color(1.00f, 0.82f, 0.30f, 1f),   // Ouro Solar
                    Secondary = new Color(1.00f, 0.48f, 0.22f, 1f), // Âmbar Plasma
                    Core = new Color(1.00f, 0.98f, 0.88f, 1f)
                };
            }
            if (enhanceLevel >= 4)
            {
                return new UpgradePalette
                {
                    Primary = new Color(0.74f, 0.48f, 1.00f, 1f),   // Violeta Astral
                    Secondary = new Color(0.28f, 0.92f, 1.00f, 1f), // Ciano Quântico
                    Core = new Color(0.97f, 0.94f, 1.00f, 1f)
                };
            }
            return new UpgradePalette
            {
                Primary = new Color(0.30f, 0.92f, 1.00f, 1f),       // Ciano Éter
                Secondary = new Color(0.48f, 0.64f, 1.00f, 1f),     // Safira Elétrica
                Core = new Color(0.93f, 0.99f, 1.00f, 1f)
            };
        }

        public static UpgradePalette GetSacrificePalette()
        {
            return new UpgradePalette
            {
                Primary = new Color(1.00f, 0.34f, 0.48f, 1f),
                Secondary = new Color(1.00f, 0.74f, 0.28f, 1f),
                Core = new Color(1.00f, 0.95f, 0.96f, 1f)
            };
        }

        public static UpgradePalette GetGemFusionPalette()
        {
            return new UpgradePalette
            {
                Primary = new Color(0.30f, 0.94f, 1.00f, 1f),
                Secondary = new Color(0.78f, 0.44f, 1.00f, 1f),
                Core = new Color(1.00f, 1.00f, 1.00f, 1f)
            };
        }

        public static UpgradePalette GetSkillUpgradePalette(Color primaryAccent, bool isCapstoneOrMax)
        {
            return new UpgradePalette
            {
                Primary = primaryAccent,
                Secondary = isCapstoneOrMax
                    ? new Color(0.32f, 0.94f, 1.00f, 1f)
                    : new Color(0.68f, 0.44f, 1.00f, 1f),
                Core = new Color(1.00f, 0.98f, 0.90f, 1f)
            };
        }

        /// <summary>
        /// Escala elástica de impacto para o ícone/vitrine alvo (antecipação → pop heróico → assentamento mola).
        /// </summary>
        public static float EvaluateElasticPopScale(float t, bool isSuccess)
        {
            t = Mathf.Clamp01(t);
            if (!isSuccess)
            {
                float shrink = Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI);
                return 1f - 0.045f * shrink;
            }

            if (t < 0.14f)
            {
                float u = t / 0.14f;
                return Mathf.Lerp(1f, 0.92f, u * u);
            }
            if (t < 0.30f)
            {
                float u = (t - 0.14f) / 0.16f;
                float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                return Mathf.Lerp(0.92f, 1.15f, easeOut);
            }
            float settle = (t - 0.30f) / 0.70f;
            float decay = Mathf.Exp(-6.2f * settle);
            float wave = Mathf.Cos(settle * Mathf.PI * 2.5f);
            return 1f + 0.15f * decay * wave;
        }

        /// <summary>Tremor horizontal amortecido para feedback limpo de erro/requisito faltante.</summary>
        public static float EvaluateErrorShakeX(float t)
        {
            t = Mathf.Clamp01(t);
            float decay = Mathf.Exp(-7.5f * t);
            return Mathf.Sin(t * Mathf.PI * 10f) * 11f * decay;
        }

        /// <summary>Curva suave da placa holográfica flutuante (entrada spring → leitura → subida com fade).</summary>
        public static void EvaluatePlaqueMotion(float t, out float offsetY, out float scale, out float opacity)
        {
            t = Mathf.Clamp01(t);
            if (t < 0.16f)
            {
                opacity = 0f;
                offsetY = 22f;
                scale = 0.84f;
                return;
            }
            if (t < 0.34f)
            {
                float u = (t - 0.16f) / 0.18f;
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                float overshoot = Mathf.Sin(u * Mathf.PI) * 0.045f;
                opacity = Mathf.Clamp01(u * 1.4f);
                offsetY = Mathf.Lerp(22f, 0f, ease);
                scale = Mathf.Lerp(0.84f, 1.0f, ease) + overshoot;
                return;
            }
            if (t < 0.78f)
            {
                float u = (t - 0.34f) / 0.44f;
                opacity = 1f;
                offsetY = Mathf.Lerp(0f, -6f, u);
                scale = 1f;
                return;
            }
            float outU = (t - 0.78f) / 0.22f;
            float outEase = outU * outU;
            opacity = Mathf.Clamp01(1f - outEase);
            offsetY = Mathf.Lerp(-6f, -26f, outEase);
            scale = Mathf.Lerp(1f, 0.96f, outEase);
        }

        /// <summary>
        /// Efeito ambiente futurista sutil ao redor do Altar da Forja (anéis orbitais, marcações de precisão e brilho vivo).
        /// </summary>
        public static void PaintAltarAmbientAura(
            Painter2D p,
            Rect rect,
            Vector2 center,
            float baseRadius,
            float time,
            Color primary,
            Color secondary,
            bool readyToForge,
            int enhanceLevel)
        {
            if (p == null || rect.width < 16f || rect.height < 16f || baseRadius < 12f)
                return;

            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            float breath = 0.5f + 0.5f * Mathf.Sin(time * (readyToForge ? 2.8f : 1.7f));
            float tierBoost = Mathf.Clamp01(enhanceLevel / 11f);
            float baseAlpha = (readyToForge ? 0.34f : 0.18f) + tierBoost * 0.14f;

            // 1) Halo difuso respiratório
            float haloR = baseRadius * (1.035f + 0.02f * breath);
            p.lineWidth = readyToForge ? 7.5f : 5.0f;
            p.strokeColor = WithAlpha(primary, baseAlpha * (0.28f + 0.16f * breath));
            p.BeginPath();
            p.Arc(center, haloR, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();

            // 2) Anel orbital segmentado girando suavemente (estilo HUD holográfico de precisão)
            float orbitDeg = (time * (readyToForge ? 24f : 12f)) % 360f;
            float orbitR = baseRadius * 1.11f;
            for (int i = 0; i < 3; i++)
            {
                float start = orbitDeg + i * 120f;
                float sweep = readyToForge ? 74f : 56f;
                p.lineWidth = 1.6f;
                p.strokeColor = WithAlpha(i == 0 ? secondary : primary, baseAlpha * 0.78f);
                p.BeginPath();
                p.Arc(center, orbitR, Angle.Degrees(start), Angle.Degrees(start + sweep));
                p.Stroke();

                // Ponto luminoso na ponta de cada arco
                float tipRad = (start + sweep) * Mathf.Deg2Rad;
                Vector2 tip = center + new Vector2(Mathf.Cos(tipRad), Mathf.Sin(tipRad)) * orbitR;
                p.fillColor = WithAlpha(Color.white, baseAlpha * 1.15f);
                p.BeginPath();
                p.Arc(tip, readyToForge ? 2.6f : 1.9f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Fill();
            }

            // 3) Trilha contra-rotativa de marcações radiais (24 ticks de precisão)
            float tickRot = (-time * 7f) * Mathf.Deg2Rad;
            float tickIn = baseRadius * 1.17f;
            float tickOut = baseRadius * 1.215f;
            p.lineWidth = 1.1f;
            for (int i = 0; i < 24; i++)
            {
                bool major = (i % 6) == 0;
                float a = tickRot + (i / 24f) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float r0 = major ? tickIn - 3f : tickIn;
                float r1 = major ? tickOut + 4f : tickOut;
                p.strokeColor = WithAlpha(major ? secondary : primary, major ? baseAlpha * 0.85f : baseAlpha * 0.36f);
                p.BeginPath();
                p.MoveTo(center + dir * r0);
                p.LineTo(center + dir * r1);
                p.Stroke();
            }

            // 4) Quando pronto para forjar: pequenas faíscas ascendentes elegantes ao redor do anel
            if (readyToForge)
            {
                const int moteCount = 8;
                for (int i = 0; i < moteCount; i++)
                {
                    float phase = (time * 0.34f + i * 0.125f) % 1f;
                    float mAlpha = Mathf.Sin(phase * Mathf.PI) * 0.65f;
                    float xSeed = Mathf.Sin(i * 2.37f) * baseRadius * 1.05f;
                    float sway = Mathf.Sin(time * 2.2f + i * 1.7f) * 8f;
                    float yPos = center.y + baseRadius * 0.92f - phase * (baseRadius * 1.85f);
                    Vector2 mp = new Vector2(center.x + xSeed + sway, yPos);
                    float sz = 2.4f + (i % 3) * 0.9f;
                    DrawDiamond(p, mp, sz, sz * 1.55f, WithAlpha((i % 2 == 0) ? primary : secondary, mAlpha));
                }
            }
        }

        /// <summary>
        /// Descritor de ancoragem de um cristal vivo flutuante ao redor do Altar de Encantamento (sem alocações por frame).
        /// </summary>
        public struct LivingCrystalAnchor
        {
            public Vector2 Center;
            public Vector2 Tip;
            public bool IsCyan;
            public float Glow01;
            public int Side; // -1 esquerda, +1 direita
            public int Row;  // 0..4 (topo -> base)
        }

        /// <summary>
        /// Motor vetorial AAA (zero alocações por frame) para dar vida real aos 10 cristais do Altar da Forja:
        /// 1) Pilar volumétrico suave emanando do sigilo do piso até o topo da abóbada;
        /// 2) Halos radiais coloridos atrás de cada cristal (iluminando a pedra com ciano/âmbar);
        /// 3) Astrolábio rúnico contra-rotativo + hexágono sagrado + 36 marcações de precisão;
        /// 4) Conduítes Bézier energizados saindo da ponta EXATA de cada cristal até o anel dourado,
        ///    com 2 pulsos de plasma em forma de diamante viajando continuamente para a arma;
        /// 5) Micro-arcos elétricos orgânicos saltando entre cristais vizinhos;
        /// 6) Poeira estelar e brasas cristalinas ascendentes em paralaxe.
        /// </summary>
        public static void PaintLivingCrystalAltarVfx(
            Painter2D p,
            Rect rect,
            Vector2 center,
            float ringRadius,
            Vector2 floorCenter,
            float time,
            Color tierPrimary,
            Color tierSecondary,
            bool readyToForge,
            int enhanceLevel,
            float fxSurge01,
            bool fxIsFail,
            LivingCrystalAnchor[] anchors,
            int anchorCount)
        {
            if (p == null || rect.width < 20f || rect.height < 20f || ringRadius < 16f)
                return;

            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            float tierBoost = Mathf.Clamp01(enhanceLevel / 14f);
            float surge = Mathf.Clamp01(fxSurge01);
            float speedMul = (readyToForge ? 1.65f : 1.0f) + surge * 2.2f + tierBoost * 0.45f;
            float breath = 0.5f + 0.5f * Mathf.Sin(time * (readyToForge ? 2.8f : 1.65f));
            float masterAlpha = Mathf.Clamp01((readyToForge ? 0.92f : 0.68f) + tierBoost * 0.16f + surge * 0.25f);

            Color aetherCol = Color.Lerp(new Color(0.20f, 0.92f, 1.00f, 1f), tierPrimary, 0.36f + tierBoost * 0.40f);
            Color forgeCol = fxIsFail
                ? new Color(1.00f, 0.28f, 0.34f, 1f)
                : Color.Lerp(new Color(1.00f, 0.64f, 0.20f, 1f), tierSecondary, 0.22f + tierBoost * 0.28f);
            Color goldCol = new Color(1.00f, 0.86f, 0.46f, 1f);

            // 1) Pilar volumétrico suave sob o sigilo atravessando a arma
            float pillarBotW = ringRadius * 1.18f;
            float pillarTopW = ringRadius * 0.62f;
            float pillarTopY = Mathf.Max(0f, center.y - ringRadius * 1.55f);
            float pillarBotY = Mathf.Min(rect.height, floorCenter.y + 8f);
            p.fillColor = WithAlpha(aetherCol, (0.042f + 0.022f * breath + surge * 0.08f));
            p.BeginPath();
            p.MoveTo(new Vector2(floorCenter.x - pillarBotW, pillarBotY));
            p.LineTo(new Vector2(center.x - pillarTopW, pillarTopY));
            p.LineTo(new Vector2(center.x + pillarTopW, pillarTopY));
            p.LineTo(new Vector2(floorCenter.x + pillarBotW, pillarBotY));
            p.ClosePath();
            p.Fill();

            // Núcleo mais estreito dourado-ciano
            p.fillColor = WithAlpha(goldCol, (0.032f + 0.018f * breath + surge * 0.07f));
            p.BeginPath();
            p.MoveTo(new Vector2(floorCenter.x - pillarBotW * 0.48f, pillarBotY));
            p.LineTo(new Vector2(center.x - pillarTopW * 0.34f, pillarTopY));
            p.LineTo(new Vector2(center.x + pillarTopW * 0.34f, pillarTopY));
            p.LineTo(new Vector2(floorCenter.x + pillarBotW * 0.48f, pillarBotY));
            p.ClosePath();
            p.Fill();

            // 2) Halos radiais respiratórios atrás do anel central
            float haloBase = ringRadius * (0.98f + 0.03f * breath);
            p.fillColor = WithAlpha(aetherCol, 0.065f + 0.035f * breath + surge * 0.14f);
            p.BeginPath();
            p.Arc(center, haloBase * 1.24f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();

            p.fillColor = WithAlpha(forgeCol, 0.055f + 0.025f * (1f - breath) + surge * 0.10f);
            p.BeginPath();
            p.Arc(center, haloBase * 0.90f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();

            // 3) Astrolábio rúnico contra-rotativo (hexágono sagrado + 3 arcos + 36 marcações)
            float hexRot = (-time * 0.18f * speedMul);
            float hexR = ringRadius * 0.78f;
            p.lineWidth = 1.3f;
            p.strokeColor = WithAlpha(goldCol, 0.24f + 0.16f * breath + surge * 0.30f);
            p.BeginPath();
            for (int i = 0; i < 6; i++)
            {
                float a = hexRot + i * (Mathf.PI / 3f);
                Vector2 pt = center + new Vector2(Mathf.Cos(a) * hexR, Mathf.Sin(a) * hexR);
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.ClosePath();
            p.Stroke();

            float arcOrbitDeg = (time * 18f * speedMul) % 360f;
            float orbitR = ringRadius * 1.09f;
            for (int i = 0; i < 3; i++)
            {
                float start = arcOrbitDeg + i * 120f;
                float sweep = readyToForge ? 72f : 54f;
                Color arcCol = (i == 1) ? forgeCol : aetherCol;
                p.lineWidth = readyToForge ? 2.1f : 1.5f;
                p.strokeColor = WithAlpha(arcCol, masterAlpha * 0.62f);
                p.BeginPath();
                p.Arc(center, orbitR, Angle.Degrees(start), Angle.Degrees(start + sweep));
                p.Stroke();

                float tipRad = (start + sweep) * Mathf.Deg2Rad;
                Vector2 tipPt = center + new Vector2(Mathf.Cos(tipRad), Mathf.Sin(tipRad)) * orbitR;
                DrawDiamond(p, tipPt, 3.0f + surge * 2f, 3.0f + surge * 2f, WithAlpha(Color.white, masterAlpha * 0.90f));
            }

            float tickRot = (-time * 0.12f * speedMul);
            float tIn = ringRadius * 1.13f;
            float tOut = ringRadius * 1.175f;
            p.lineWidth = 1.1f;
            for (int i = 0; i < 36; i++)
            {
                bool major = (i % 9) == 0;
                bool mid = (i % 3) == 0;
                float a = tickRot + (i / 36f) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float r0 = major ? tIn - 4f : (mid ? tIn - 1.5f : tIn);
                float r1 = major ? tOut + 5f : (mid ? tOut + 2f : tOut);
                p.strokeColor = WithAlpha(major ? goldCol : (mid ? aetherCol : forgeCol), major ? 0.68f * masterAlpha : 0.28f * masterAlpha);
                p.BeginPath();
                p.MoveTo(center + dir * r0);
                p.LineTo(center + dir * r1);
                p.Stroke();
            }

            // 4) Halos + Conduítes Bézier + Pulsos de Plasma saindo de cada Cristal Vivo -> Anel Dourado
            if (anchors != null && anchorCount > 0)
            {
                for (int i = 0; i < anchorCount; i++)
                {
                    LivingCrystalAnchor cr = anchors[i];
                    Color cCol = cr.IsCyan ? aetherCol : forgeCol;
                    float g = Mathf.Clamp01(cr.Glow01);

                    // Halo de luz colorido atrás do corpo do cristal (projeta glow no santuário)
                    float haloSz = 42f + 16f * g + surge * 22f;
                    p.fillColor = WithAlpha(cCol, (0.075f + 0.055f * g + surge * 0.12f) * masterAlpha);
                    p.BeginPath();
                    p.Arc(cr.Center, haloSz, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();

                    p.fillColor = WithAlpha(Color.Lerp(cCol, Color.white, 0.45f), (0.09f + 0.07f * g + surge * 0.16f) * masterAlpha);
                    p.BeginPath();
                    p.Arc(cr.Tip, 12f + 5f * g + surge * 8f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();

                    // Alvo na borda exata do anel dourado
                    Vector2 toCenter = center - cr.Tip;
                    float dist = toCenter.magnitude;
                    if (dist < 8f) continue;
                    Vector2 dir = toCenter / dist;
                    Vector2 ringTarget = center - dir * (ringRadius * 0.94f);
                    Vector2 perp = new Vector2(-dir.y, dir.x) * cr.Side;
                    float curveOffset = (cr.Row - 2) * 7f + Mathf.Sin(time * 2.1f + i * 1.37f) * 6.5f;
                    Vector2 ctrlPt = Vector2.Lerp(cr.Tip, ringTarget, 0.48f) + perp * curveOffset;

                    // Feixe externo difuso
                    p.strokeColor = WithAlpha(cCol, (0.26f + 0.22f * g + surge * 0.42f) * masterAlpha);
                    p.lineWidth = (readyToForge ? 6.5f : 4.5f) + surge * 5.0f;
                    p.BeginPath();
                    p.MoveTo(cr.Tip);
                    p.QuadraticCurveTo(ctrlPt, ringTarget);
                    p.Stroke();

                    // Núcleo brilhante incandescente
                    p.strokeColor = WithAlpha(Color.Lerp(cCol, Color.white, 0.65f), (0.58f + 0.30f * g + surge * 0.40f) * masterAlpha);
                    p.lineWidth = (readyToForge ? 2.1f : 1.5f) + surge * 2.0f;
                    p.BeginPath();
                    p.MoveTo(cr.Tip);
                    p.QuadraticCurveTo(ctrlPt, ringTarget);
                    p.Stroke();

                    // 2 pulsos de plasma em forma de diamante viajando do cristal até a arma
                    int pulseCount = (readyToForge || surge > 0.1f) ? 3 : 2;
                    for (int k = 0; k < pulseCount; k++)
                    {
                        float u = (time * (0.55f * speedMul) + i * 0.19f + k / (float)pulseCount) % 1f;
                        float inv = 1f - u;
                        Vector2 bp = (inv * inv) * cr.Tip + (2f * inv * u) * ctrlPt + (u * u) * ringTarget;
                        float pa = Mathf.Sin(u * Mathf.PI) * masterAlpha;
                        float psz = (readyToForge ? 4.2f : 3.2f) + surge * 2.6f;
                        DrawDiamond(p, bp, psz, psz * 1.45f, WithAlpha(cCol, pa * 0.78f));
                        DrawDiamond(p, bp, psz * 0.50f, psz * 0.72f, WithAlpha(Color.white, pa * 0.96f));
                    }

                    // Nó incandescente na junção com o anel dourado
                    float nodeSz = (3.4f + 2.2f * g + surge * 4.0f);
                    DrawDiamond(p, ringTarget, nodeSz, nodeSz, WithAlpha(cCol, 0.65f * masterAlpha));
                    DrawDiamond(p, ringTarget, nodeSz * 0.48f, nodeSz * 0.48f, WithAlpha(Color.white, 0.95f * masterAlpha));
                }

                // 5) Micro-arcos elétricos saltando entre cristais vizinhos do mesmo lado
                for (int i = 0; i < anchorCount; i++)
                {
                    int next = i + 1;
                    if (next >= anchorCount) break;
                    if (anchors[i].Side != anchors[next].Side) continue;
                    float arcGate = Mathf.Sin(time * 4.3f + i * 2.91f);
                    if (arcGate < (readyToForge ? 0.15f : 0.48f) && surge < 0.08f) continue;

                    float aAlpha = Mathf.Clamp01((arcGate - 0.10f) * 1.5f + surge) * 0.58f * masterAlpha;
                    Vector2 p0 = Vector2.Lerp(anchors[i].Center, anchors[i].Tip, 0.55f);
                    Vector2 p3 = Vector2.Lerp(anchors[next].Center, anchors[next].Tip, 0.55f);
                    float jitter1 = Mathf.Sin(time * 28f + i * 5.7f) * 9f;
                    float jitter2 = Mathf.Cos(time * 24f + i * 3.3f) * 9f;
                    Vector2 p1 = Vector2.Lerp(p0, p3, 0.33f) + new Vector2(jitter1, jitter2 * 0.5f);
                    Vector2 p2 = Vector2.Lerp(p0, p3, 0.67f) + new Vector2(-jitter2, jitter1 * 0.5f);

                    Color boltCol = (i % 2 == 0) ? aetherCol : forgeCol;
                    p.strokeColor = WithAlpha(Color.Lerp(boltCol, Color.white, 0.45f), aAlpha);
                    p.lineWidth = readyToForge ? 1.5f : 1.05f;
                    p.BeginPath();
                    p.MoveTo(p0);
                    p.LineTo(p1);
                    p.LineTo(p2);
                    p.LineTo(p3);
                    p.Stroke();
                }
            }

            // 6) 24 partículas cristalinas / brasas ascendentes em paralaxe
            const int moteCount = 24;
            for (int i = 0; i < moteCount; i++)
            {
                float speed = 0.14f + (i % 5) * 0.038f;
                float phase = (time * speed * (readyToForge ? 1.4f : 1.0f) + i * 0.173f) % 1f;
                float mAlpha = Mathf.Sin(phase * Mathf.PI) * (0.48f + 0.28f * (i % 2)) * masterAlpha;
                float spread = Mathf.Sin(i * 4.13f) * (rect.width * 0.42f);
                float sway = Mathf.Sin(time * (1.5f + (i % 3) * 0.45f) + i * 2.1f) * 14f;
                float x = center.x + spread + sway;
                float y = rect.height * 0.92f - phase * (rect.height * 0.86f);
                float sz = 2.0f + (i % 4) * 0.85f;
                Color mc = (i % 3 == 0) ? forgeCol : ((i % 3 == 1) ? aetherCol : goldCol);
                DrawDiamond(p, new Vector2(x, y), sz, sz * 1.55f, WithAlpha(mc, mAlpha));
            }
        }

        /// <summary>
        /// Sequência completa de 6 fases de Upgrade Next-Gen (Convergência Quântica → Supernova/Flare Anamórfico →
        /// Ondas de Choque Cromáticas → Halo Rúnico Contra-Rotativo → Faíscas &amp; Cristais → Sheen Glassmórfico Diagonal).
        /// </summary>
        public static void PaintUpgradeBurst(
            Painter2D p,
            Rect rect,
            Vector2 center,
            float baseRadius,
            float t,
            UpgradePalette palette,
            bool isSuccess,
            float intensityScale = 1f)
        {
            if (p == null || rect.width < 12f || rect.height < 12f || t <= 0f || t >= 1f)
                return;

            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            if (!isSuccess)
            {
                PaintFailurePulse(p, rect, center, baseRadius, t);
                return;
            }

            float intensity = Mathf.Clamp(intensityScale, 0.7f, 1.45f);
            Color primary = palette.Primary;
            Color secondary = palette.Secondary;
            Color core = palette.Core;

            // -----------------------------------------------------------------
            // FASE 1 (0.00 -> 0.22): Convergência Quântica Espiralada
            // -----------------------------------------------------------------
            if (t < 0.24f)
            {
                float u = Mathf.Clamp01(t / 0.22f);
                float ease = u * u * (3f - 2f * u);
                float alpha = Mathf.Sin(u * Mathf.PI) * 0.92f;

                const int filaments = 8;
                for (int i = 0; i < filaments; i++)
                {
                    float baseAng = (i / (float)filaments) * Mathf.PI * 2f;
                    Color col = (i % 2 == 0) ? primary : secondary;

                    DrawSpiralFilament(p, center, baseRadius, baseAng, ease, col, alpha * 0.34f, 6.2f);
                    DrawSpiralFilament(p, center, baseRadius, baseAng, ease, Color.Lerp(col, core, 0.55f), alpha * 0.92f, 2.0f);
                }

                // Anel de compressão fechando sobre o núcleo
                float implR = Mathf.Lerp(baseRadius * 1.42f, baseRadius * 0.58f, ease);
                p.lineWidth = 4.2f;
                p.strokeColor = WithAlpha(primary, alpha * 0.42f);
                p.BeginPath();
                p.Arc(center, implR, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();

                p.lineWidth = 1.6f;
                p.strokeColor = WithAlpha(core, alpha * 0.85f);
                p.BeginPath();
                p.Arc(center, implR, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();
            }

            // -----------------------------------------------------------------
            // FASE 2 (0.14 -> 0.48): Ignição de Núcleo + Flare Anamórfico
            // -----------------------------------------------------------------
            if (t >= 0.13f && t <= 0.52f)
            {
                float u = Mathf.Clamp01((t - 0.13f) / 0.39f);
                float peak = u < 0.22f ? (u / 0.22f) : Mathf.Pow(1f - (u - 0.22f) / 0.78f, 1.8f);
                float flashAlpha = Mathf.Clamp01(peak) * intensity;

                // Bloom concêntrico suave (translúcido para preservar nitidez do ícone)
                float bloomR = baseRadius * Mathf.Lerp(0.68f, 1.55f, 1f - (1f - u) * (1f - u));
                p.fillColor = WithAlpha(secondary, flashAlpha * 0.10f);
                p.BeginPath(); p.Arc(center, bloomR, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();

                p.fillColor = WithAlpha(primary, flashAlpha * 0.16f);
                p.BeginPath(); p.Arc(center, bloomR * 0.74f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();

                p.fillColor = WithAlpha(core, flashAlpha * 0.22f);
                p.BeginPath(); p.Arc(center, bloomR * 0.42f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();

                // Raio Anamórfico Horizontal (assinatura sci-fi AAA)
                float flareSpanX = baseRadius * Mathf.Lerp(0.8f, 2.75f, 1f - (1f - u) * (1f - u)) * intensity;
                float flareThickY = Mathf.Lerp(11f, 2.2f, u);
                DrawAnamorphicBlade(p, center, flareSpanX, flareThickY, 0f, WithAlpha(primary, flashAlpha * 0.48f));
                DrawAnamorphicBlade(p, center, flareSpanX * 0.78f, flareThickY * 0.45f, 0f, WithAlpha(core, flashAlpha * 0.90f));

                // Raio Vertical complementar + Estrela 45°
                float flareSpanY = baseRadius * Mathf.Lerp(0.55f, 1.65f, 1f - (1f - u) * (1f - u));
                DrawAnamorphicBlade(p, center, flareSpanY, flareThickY * 0.72f, 90f, WithAlpha(secondary, flashAlpha * 0.42f));
                DrawAnamorphicBlade(p, center, flareSpanY * 0.72f, flareThickY * 0.34f, 90f, WithAlpha(core, flashAlpha * 0.80f));

                float diagSpan = baseRadius * Mathf.Lerp(0.45f, 1.18f, u);
                DrawAnamorphicBlade(p, center, diagSpan, flareThickY * 0.45f, 45f, WithAlpha(primary, flashAlpha * 0.38f));
                DrawAnamorphicBlade(p, center, diagSpan, flareThickY * 0.45f, -45f, WithAlpha(secondary, flashAlpha * 0.38f));
            }

            // -----------------------------------------------------------------
            // FASE 3 (0.16 -> 0.86): Ondas de Choque Duplas com Eco Cromático
            // -----------------------------------------------------------------
            if (t >= 0.16f && t <= 0.84f)
            {
                float u = Mathf.Clamp01((t - 0.16f) / 0.68f);
                float easeOut = 1f - Mathf.Pow(1f - u, 3f);
                float alpha = Mathf.Pow(1f - u, 1.45f) * intensity;
                float r = Mathf.Lerp(baseRadius * 0.56f, baseRadius * 2.48f, easeOut);

                // Eco cromático externo (dispersão espectral sutil)
                p.lineWidth = Mathf.Lerp(5.5f, 1.2f, u);
                p.strokeColor = WithAlpha(secondary, alpha * 0.36f);
                p.BeginPath();
                p.Arc(center, r + 4.5f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();

                // Halo principal neon
                p.lineWidth = Mathf.Lerp(11.5f, 2.0f, u);
                p.strokeColor = WithAlpha(primary, alpha * 0.38f);
                p.BeginPath();
                p.Arc(center, r, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();

                // Filamento interno branco-quente ultra-nítido
                p.lineWidth = Mathf.Lerp(3.2f, 0.9f, u);
                p.strokeColor = WithAlpha(core, alpha * 0.95f);
                p.BeginPath();
                p.Arc(center, r - 1.5f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();
            }

            // Onda Harmônica Secundária Segmentada (0.27 -> 0.92)
            if (t >= 0.27f && t <= 0.92f)
            {
                float u = Mathf.Clamp01((t - 0.27f) / 0.65f);
                float easeOut = 1f - Mathf.Pow(1f - u, 2.6f);
                float alpha = Mathf.Pow(1f - u, 1.35f) * 0.85f;
                float r = Mathf.Lerp(baseRadius * 0.84f, baseRadius * 2.12f, easeOut);
                float rot = easeOut * 42f;

                const int segs = 6;
                for (int i = 0; i < segs; i++)
                {
                    float a0 = rot + i * (360f / segs);
                    float a1 = a0 + 36f;
                    Color segCol = (i % 2 == 0) ? secondary : primary;
                    p.lineWidth = Mathf.Lerp(3.6f, 1.1f, u);
                    p.strokeColor = WithAlpha(segCol, alpha * 0.78f);
                    p.BeginPath();
                    p.Arc(center, r, Angle.Degrees(a0), Angle.Degrees(a1));
                    p.Stroke();
                }
            }

            // -----------------------------------------------------------------
            // FASE 4 (0.16 -> 0.94): Halo Geométrico Rúnico-Cyber Contra-Rotativo
            // -----------------------------------------------------------------
            if (t >= 0.16f && t <= 0.95f)
            {
                float u = Mathf.Clamp01((t - 0.16f) / 0.79f);
                float fadeIn = Mathf.Clamp01(u / 0.14f);
                float fadeOut = Mathf.Clamp01((1f - u) / 0.34f);
                float alpha = fadeIn * fadeOut * 0.88f;
                float easeOut = 1f - Mathf.Pow(1f - u, 2.4f);

                // Octógono externo girando sentido horário
                float outerR = baseRadius * Mathf.Lerp(0.96f, 1.34f, easeOut);
                float outerRot = easeOut * 48f * Mathf.Deg2Rad;
                DrawRegularPolygon(p, center, outerR, 8, outerRot, WithAlpha(primary, alpha * 0.26f), 5.2f);
                DrawRegularPolygon(p, center, outerR, 8, outerRot, WithAlpha(Color.Lerp(primary, core, 0.45f), alpha * 0.82f), 1.6f);

                // Hexágono interno girando sentido anti-horário + diamantes nos vértices
                float innerR = baseRadius * Mathf.Lerp(0.86f, 1.16f, easeOut);
                float innerRot = -easeOut * 66f * Mathf.Deg2Rad;
                DrawRegularPolygon(p, center, innerR, 6, innerRot, WithAlpha(secondary, alpha * 0.72f), 1.5f);

                for (int i = 0; i < 6; i++)
                {
                    float a = innerRot + (i / 6f) * Mathf.PI * 2f;
                    Vector2 vp = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * innerR;
                    DrawDiamond(p, vp, 4.2f, 4.2f, WithAlpha(core, alpha * 0.92f));
                }

                // 4 colchetes holográficos de foco expandindo e travando ao redor da peça
                float bracketR = baseRadius * Mathf.Lerp(1.02f, 1.24f, easeOut);
                for (int q = 0; q < 4; q++)
                {
                    float qa = q * 90f + 45f;
                    p.lineWidth = 2.4f;
                    p.strokeColor = WithAlpha(core, alpha * 0.78f);
                    p.BeginPath();
                    p.Arc(center, bracketR, Angle.Degrees(qa - 11f), Angle.Degrees(qa + 11f));
                    p.Stroke();
                }
            }

            // -----------------------------------------------------------------
            // FASE 5 (0.18 -> 0.98): 28 Faíscas Balísticas + 12 Fragmentos Diamante
            // -----------------------------------------------------------------
            if (t >= 0.18f && t <= 0.99f)
            {
                float u = Mathf.Clamp01((t - 0.18f) / 0.81f);
                float drag = 1f - Mathf.Pow(1f - u, 3.0f);
                float fade = Mathf.Pow(1f - u, 1.35f);

                const int sparkCount = 28;
                for (int i = 0; i < sparkCount; i++)
                {
                    // Ângulo áureo determinístico (zero Random, zero jitter)
                    float angle = i * 2.3999632f + (i % 3) * 0.14f;
                    float speedMul = 0.78f + ((i * 37) % 100) / 100f * 0.92f;
                    float swirl = (i % 2 == 0 ? 1f : -1f) * 0.22f * u;
                    float aNow = angle + swirl;

                    float rHead = baseRadius * (0.48f + drag * 1.92f * speedMul);
                    float tailLen = Mathf.Lerp(26f, 5f, u) * speedMul;
                    float rTail = Mathf.Max(baseRadius * 0.30f, rHead - tailLen);

                    Vector2 dir = new Vector2(Mathf.Cos(aNow), Mathf.Sin(aNow));
                    Vector2 head = center + dir * rHead;
                    Vector2 tail = center + dir * rTail;

                    Color sCol = (i % 3 == 0) ? secondary : primary;
                    p.lineWidth = Mathf.Lerp(3.2f, 1.0f, u);
                    p.strokeColor = WithAlpha(sCol, fade * 0.72f);
                    p.BeginPath();
                    p.MoveTo(tail);
                    p.LineTo(head);
                    p.Stroke();

                    p.fillColor = WithAlpha(core, fade * 0.95f);
                    p.BeginPath();
                    p.Arc(head, Mathf.Lerp(2.5f, 1.1f, u), Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                }

                // 12 cristais holográficos ascendentes com brilho suave
                const int shardCount = 12;
                for (int i = 0; i < shardCount; i++)
                {
                    float norm = (i + 0.5f) / shardCount;
                    float spreadX = (norm - 0.5f) * baseRadius * 2.5f;
                    float sway = Mathf.Sin(u * 7.5f + i * 1.9f) * 9f;
                    float riseY = (0.35f + (i % 4) * 0.22f) * baseRadius * 1.65f * drag;
                    float startY = ((i % 3) - 1) * baseRadius * 0.38f;
                    Vector2 sp = new Vector2(center.x + spreadX + sway, center.y + startY - riseY);
                    float sAlpha = Mathf.Sin(Mathf.Clamp01(u / 0.85f) * Mathf.PI) * 0.88f;
                    float sz = (3.4f + (i % 3) * 1.6f) * (1f - 0.3f * u);
                    Color dCol = (i % 2 == 0) ? core : ((i % 3 == 0) ? secondary : primary);
                    DrawDiamond(p, sp, sz, sz * 1.65f, WithAlpha(dCol, sAlpha));
                }
            }

            // -----------------------------------------------------------------
            // FASE 6 (0.20 -> 0.72): Varredura Glassmórfica Specular Diagonal (CSS Sheen)
            // -----------------------------------------------------------------
            if (t >= 0.20f && t <= 0.74f)
            {
                float u = Mathf.Clamp01((t - 0.20f) / 0.54f);
                PaintDiagonalSheen(p, rect, u, primary, secondary, core, 0.88f * intensity);
            }
        }

        /// <summary>
        /// Varredura diagonal limpa estilo CSS Tailwind/Glassmorphism para botões e cards (ex.: CTA FORJAR UPGRADE).
        /// </summary>
        public static void PaintButtonSpecularSheen(
            Painter2D p,
            Rect rect,
            float phase01,
            Color tint,
            float alphaScale = 1f)
        {
            if (p == null || rect.width < 16f || rect.height < 10f || phase01 <= 0f || phase01 >= 1f)
                return;

            PaintDiagonalSheen(p, rect, phase01, tint, Color.white, Color.white, Mathf.Clamp01(alphaScale) * 0.58f);
        }

        private static void PaintDiagonalSheen(
            Painter2D p,
            Rect rect,
            float u,
            Color primary,
            Color secondary,
            Color core,
            float alphaScale)
        {
            float ease = u * u * (3f - 2f * u);
            float env = Mathf.Sin(u * Mathf.PI);
            float slant = rect.height * 0.42f;
            float xCenter = Mathf.Lerp(-slant - 90f, rect.width + slant + 90f, ease);

            // Faixa externa difusa colorida
            DrawSlantedBand(p, rect, xCenter, 68f, slant, WithAlpha(primary, env * 0.14f * alphaScale));
            // Faixa especular média nítida
            DrawSlantedBand(p, rect, xCenter + 4f, 26f, slant, WithAlpha(core, env * 0.26f * alphaScale));
            // Fio prismático traseiro
            DrawSlantedBand(p, rect, xCenter - 18f, 9f, slant, WithAlpha(secondary, env * 0.22f * alphaScale));
        }

        private static void DrawSlantedBand(Painter2D p, Rect rect, float xCenter, float halfWidth, float slant, Color color)
        {
            if (color.a <= 0.004f) return;
            float y0 = -4f;
            float y1 = rect.height + 4f;
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(xCenter - halfWidth + slant, y0));
            p.LineTo(new Vector2(xCenter + halfWidth + slant, y0));
            p.LineTo(new Vector2(xCenter + halfWidth - slant, y1));
            p.LineTo(new Vector2(xCenter - halfWidth - slant, y1));
            p.ClosePath();
            p.Fill();
        }

        private static void PaintFailurePulse(Painter2D p, Rect rect, Vector2 center, float baseRadius, float t)
        {
            Color crimson = new Color(1.00f, 0.26f, 0.34f, 1f);
            Color rose = new Color(1.00f, 0.62f, 0.66f, 1f);
            float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);
            float alpha = Mathf.Pow(1f - t, 1.4f);

            // Anel octogonal de alerta carmesim
            float r = Mathf.Lerp(baseRadius * 0.94f, baseRadius * 1.32f, easeOut);
            DrawRegularPolygon(p, center, r, 8, Mathf.PI / 8f, WithAlpha(crimson, alpha * 0.30f), 8f);
            DrawRegularPolygon(p, center, r, 8, Mathf.PI / 8f, WithAlpha(rose, alpha * 0.85f), 2.2f);

            // Arcos partidos opostos
            p.lineWidth = 2.6f;
            p.strokeColor = WithAlpha(crimson, alpha * 0.75f);
            p.BeginPath();
            p.Arc(center, r * 1.12f, Angle.Degrees(-32f), Angle.Degrees(32f));
            p.Stroke();
            p.BeginPath();
            p.Arc(center, r * 1.12f, Angle.Degrees(148f), Angle.Degrees(212f));
            p.Stroke();

            // Vinheta suave nas bordas laterais do palco
            float barW = Mathf.Min(rect.width * 0.04f, 22f);
            p.fillColor = WithAlpha(crimson, alpha * 0.16f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f)); p.LineTo(new Vector2(barW, 0f));
            p.LineTo(new Vector2(barW, rect.height)); p.LineTo(new Vector2(0f, rect.height));
            p.ClosePath(); p.Fill();

            p.BeginPath();
            p.MoveTo(new Vector2(rect.width - barW, 0f)); p.LineTo(new Vector2(rect.width, 0f));
            p.LineTo(new Vector2(rect.width, rect.height)); p.LineTo(new Vector2(rect.width - barW, rect.height));
            p.ClosePath(); p.Fill();
        }

        private static void DrawSpiralFilament(
            Painter2D p,
            Vector2 center,
            float baseRadius,
            float startAngle,
            float progress,
            Color color,
            float alpha,
            float width)
        {
            if (alpha <= 0.004f) return;
            p.lineWidth = width;
            p.strokeColor = WithAlpha(color, alpha);
            p.BeginPath();
            const int steps = 8;
            for (int s = 0; s <= steps; s++)
            {
                float k = s / (float)steps;
                float u = Mathf.Clamp01(progress * 0.65f + k * 0.35f);
                float r = Mathf.Lerp(baseRadius * 2.15f, baseRadius * 0.48f, u);
                float a = startAngle + (1f - u) * 0.85f + progress * 0.9f;
                Vector2 pt = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (s == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.Stroke();
        }

        private static void DrawAnamorphicBlade(
            Painter2D p,
            Vector2 center,
            float halfLen,
            float halfThick,
            float angleDeg,
            Color color)
        {
            if (color.a <= 0.004f || halfLen <= 1f || halfThick <= 0.3f) return;
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 axis = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            Vector2 perp = new Vector2(-axis.y, axis.x);

            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(center + axis * halfLen);
            p.LineTo(center + perp * halfThick);
            p.LineTo(center - axis * halfLen);
            p.LineTo(center - perp * halfThick);
            p.ClosePath();
            p.Fill();
        }

        private static void DrawRegularPolygon(
            Painter2D p,
            Vector2 center,
            float radius,
            int sides,
            float rotRad,
            Color color,
            float lineWidth)
        {
            if (color.a <= 0.004f || sides < 3) return;
            p.lineWidth = lineWidth;
            p.strokeColor = color;
            p.BeginPath();
            for (int i = 0; i <= sides; i++)
            {
                float a = rotRad + (i / (float)sides) * Mathf.PI * 2f;
                Vector2 pt = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Stroke();
        }

        private static void DrawDiamond(Painter2D p, Vector2 center, float rx, float ry, Color color)
        {
            if (color.a <= 0.004f) return;
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(center.x, center.y - ry));
            p.LineTo(new Vector2(center.x + rx, center.y));
            p.LineTo(new Vector2(center.x, center.y + ry));
            p.LineTo(new Vector2(center.x - rx, center.y));
            p.ClosePath();
            p.Fill();
        }

        /// <summary>
        /// Curva de entrada cinematográfica para modais cósmicos (escala spring heróica + subida suave + fade).
        /// </summary>
        public static void EvaluateCosmicModalEntrance(float elapsedSeconds, out float scale, out float offsetY, out float opacity)
        {
            float t = Mathf.Clamp01(elapsedSeconds / 0.44f);
            float easeOut = 1f - Mathf.Pow(1f - t, 3.2f);
            float spring = t < 1f ? Mathf.Sin(t * Mathf.PI) * 0.042f * (1f - t * 0.35f) : 0f;
            scale = Mathf.Lerp(0.80f, 1.0f, easeOut) + spring;
            offsetY = Mathf.Lerp(26f, 0f, easeOut);
            opacity = Mathf.Clamp01(elapsedSeconds / 0.16f);
        }

        /// <summary>
        /// Explosão Cósmica de Luz AAA renderizada ATRÁS do modal de "CLASSE ALTERADA COM SUCESSO":
        /// - Corona Supernova &amp; Nebulosa volumétrica concêntrica
        /// - 24 Raios de Luz (God-Rays) radiais explodindo para fora e girando em contra-rotação celestial
        /// - Astrolábio Sagrado dos 22 Arcanos girando atrás do modal + 4 orbes planetários orbitais
        /// - Tripla Onda de Choque Supernova (Ouro Solar + Eco Cromático + Arcos Orbitais)
        /// - Feixes Anamórficos de Estrela + 40 Cometas Balísticos + 32 Estrelas Cintilantes contínuas
        /// </summary>
        public static void PaintCosmicClassAscensionBackdrop(
            Painter2D p,
            Rect rect,
            float elapsedSeconds,
            Color pillarAccent,
            Color goldAccent)
        {
            if (p == null || rect.width < 32f || rect.height < 32f)
                return;

            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            Vector2 center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float maxSpan = Mathf.Sqrt(rect.width * rect.width + rect.height * rect.height) * 0.56f;
            float modalRadius = Mathf.Clamp(Mathf.Min(rect.width, rect.height) * 0.36f, 180f, 340f);

            Color cosmicViolet = new Color(0.56f, 0.34f, 1.00f, 1f);
            Color cosmicCyan = new Color(0.28f, 0.92f, 1.00f, 1f);
            Color solarCore = new Color(1.00f, 0.98f, 0.88f, 1f);
            Color harmonicSecondary = Color.Lerp(pillarAccent, cosmicCyan, 0.35f);

            float burstT = Mathf.Clamp01(elapsedSeconds / 0.90f);
            float burstEase = 1f - Mathf.Pow(1f - burstT, 3.0f);
            float flashDecay = Mathf.Exp(-3.4f * elapsedSeconds);
            float breath = 0.5f + 0.5f * Mathf.Sin(elapsedSeconds * 1.9f);

            // -----------------------------------------------------------------
            // 1) CORONA NEBULOSA & CLARÃO SUPERNOVA ATRÁS DO MODAL
            // -----------------------------------------------------------------
            float coronaScale = Mathf.Lerp(0.25f, 1.0f, burstEase) * (1.0f + 0.03f * breath);
            float outerR = maxSpan * 0.88f * coronaScale;
            p.fillColor = WithAlpha(cosmicViolet, 0.13f + flashDecay * 0.14f);
            p.BeginPath(); p.Arc(center, outerR, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();

            p.fillColor = WithAlpha(pillarAccent, 0.14f + flashDecay * 0.20f);
            p.BeginPath(); p.Arc(center, outerR * 0.70f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();

            p.fillColor = WithAlpha(goldAccent, 0.16f + flashDecay * 0.28f);
            p.BeginPath(); p.Arc(center, modalRadius * (1.36f + 0.06f * breath), Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();

            // Pico de luz branca-dourada no instante da explosão (0.00 -> 0.55s)
            if (flashDecay > 0.02f)
            {
                p.fillColor = WithAlpha(solarCore, flashDecay * 0.42f);
                p.BeginPath(); p.Arc(center, modalRadius * (0.90f + 0.95f * burstEase), Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            }

            // -----------------------------------------------------------------
            // 2) 24 RAIOS VOLUMÉTRICOS DE EXPLOSÃO DE LUZ (GOD-RAYS)
            // -----------------------------------------------------------------
            float rayGrow = Mathf.Clamp01(elapsedSeconds / 0.52f);
            float rayEase = 1f - Mathf.Pow(1f - rayGrow, 2.8f);
            float slowRotCw = elapsedSeconds * 0.11f;
            float slowRotCcw = -elapsedSeconds * 0.075f;

            // Camada A: 12 feixes largos dourados-solares
            const int majorRays = 12;
            for (int i = 0; i < majorRays; i++)
            {
                float a = slowRotCw + (i / (float)majorRays) * Mathf.PI * 2f;
                float pulse = 0.72f + 0.28f * Mathf.Sin(elapsedSeconds * 2.4f + i * 1.15f);
                float len = maxSpan * (0.78f + (i % 3) * 0.13f) * rayEase;
                float halfSpread = (0.052f + (i % 2) * 0.022f) * (1f + flashDecay * 0.35f);
                float alpha = (0.11f + flashDecay * 0.26f) * pulse;
                DrawLightRayWedge(p, center, a, halfSpread, modalRadius * 0.18f, len, WithAlpha(goldAccent, alpha));
                DrawLightRayWedge(p, center, a, halfSpread * 0.38f, modalRadius * 0.12f, len * 0.88f, WithAlpha(solarCore, alpha * 0.78f));
            }

            // Camada B: 12 feixes prismáticos da cor do Pilar em contra-rotação
            const int minorRays = 12;
            for (int i = 0; i < minorRays; i++)
            {
                float a = slowRotCcw + ((i + 0.5f) / minorRays) * Mathf.PI * 2f;
                float pulse = 0.65f + 0.35f * Mathf.Cos(elapsedSeconds * 1.9f + i * 1.45f);
                float len = maxSpan * (0.66f + (i % 2) * 0.20f) * rayEase;
                float halfSpread = 0.030f + (i % 3) * 0.010f;
                Color rayCol = (i % 2 == 0) ? pillarAccent : harmonicSecondary;
                float alpha = (0.10f + flashDecay * 0.22f) * pulse;
                DrawLightRayWedge(p, center, a, halfSpread, modalRadius * 0.20f, len, WithAlpha(rayCol, alpha));
            }

            // -----------------------------------------------------------------
            // 3) FEIXES ANAMÓRFICOS DE ESTRELA (HORIZONTE + MERIDIANO)
            // -----------------------------------------------------------------
            float horizLen = rect.width * (0.48f + 0.12f * flashDecay) * rayEase;
            float horizThick = 14f + flashDecay * 28f;
            DrawAnamorphicBlade(p, center, horizLen, horizThick, 0f, WithAlpha(goldAccent, 0.22f + flashDecay * 0.40f));
            DrawAnamorphicBlade(p, center, horizLen * 0.85f, horizThick * 0.36f, 0f, WithAlpha(solarCore, 0.30f + flashDecay * 0.62f));

            float vertLen = rect.height * (0.46f + 0.10f * flashDecay) * rayEase;
            float vertThick = 9f + flashDecay * 18f;
            DrawAnamorphicBlade(p, center, vertLen, vertThick, 90f, WithAlpha(pillarAccent, 0.18f + flashDecay * 0.34f));
            DrawAnamorphicBlade(p, center, vertLen * 0.76f, vertThick * 0.34f, 90f, WithAlpha(solarCore, 0.22f + flashDecay * 0.52f));

            // -----------------------------------------------------------------
            // 4) ASTROLÁBIO SAGRADO DOS 22 ARCANOS ATRÁS DO MODAL
            // -----------------------------------------------------------------
            float astroFade = Mathf.Clamp01(elapsedSeconds / 0.30f);
            float ringR1 = modalRadius * 1.18f * Mathf.Lerp(0.74f, 1.0f, burstEase);
            float ringR2 = modalRadius * 1.40f * Mathf.Lerp(0.68f, 1.0f, burstEase);
            float astroRot1 = elapsedSeconds * 0.15f;
            float astroRot2 = -elapsedSeconds * 0.20f;

            // Anel orbital principal + halo
            p.lineWidth = 6.5f;
            p.strokeColor = WithAlpha(goldAccent, astroFade * (0.14f + 0.05f * breath));
            p.BeginPath(); p.Arc(center, ringR1, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();

            p.lineWidth = 1.6f;
            p.strokeColor = WithAlpha(solarCore, astroFade * 0.52f);
            p.BeginPath(); p.Arc(center, ringR1, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();

            // 22 marcações dos 22 Arcanos no perímetro celestial
            const int arcanaTicks = 22;
            for (int i = 0; i < arcanaTicks; i++)
            {
                float a = astroRot1 + (i / (float)arcanaTicks) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                bool major = (i % 2) == 0;
                float rIn = ringR1 + (major ? 4f : 7f);
                float rOut = ringR1 + (major ? 18f : 13f);
                p.lineWidth = major ? 1.8f : 1.1f;
                p.strokeColor = WithAlpha(major ? goldAccent : pillarAccent, astroFade * (major ? 0.68f : 0.40f));
                p.BeginPath();
                p.MoveTo(center + dir * rIn);
                p.LineTo(center + dir * rOut);
                p.Stroke();
            }

            // Estrela sagrada de 12 pontas (2 hexágonos entrelaçados em contra-rotação)
            DrawRegularPolygon(p, center, ringR2 * 0.96f, 6, astroRot2, WithAlpha(pillarAccent, astroFade * 0.30f), 1.4f);
            DrawRegularPolygon(p, center, ringR2 * 0.96f, 6, astroRot2 + Mathf.PI / 6f, WithAlpha(goldAccent, astroFade * 0.28f), 1.4f);

            // Anel externo segmentado + 4 orbes planetários orbitando
            for (int i = 0; i < 4; i++)
            {
                float deg0 = (astroRot2 * Mathf.Rad2Deg) + i * 90f;
                p.lineWidth = 2.0f;
                p.strokeColor = WithAlpha(i % 2 == 0 ? harmonicSecondary : goldAccent, astroFade * 0.48f);
                p.BeginPath();
                p.Arc(center, ringR2, Angle.Degrees(deg0), Angle.Degrees(deg0 + 54f));
                p.Stroke();

                float orbRad = (deg0 + 54f) * Mathf.Deg2Rad;
                Vector2 orbPos = center + new Vector2(Mathf.Cos(orbRad), Mathf.Sin(orbRad)) * ringR2;
                p.fillColor = WithAlpha(i % 2 == 0 ? pillarAccent : goldAccent, astroFade * 0.34f);
                p.BeginPath(); p.Arc(orbPos, 9f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                DrawFourPointStar(p, orbPos, 6.5f, WithAlpha(solarCore, astroFade * 0.92f));
            }

            // -----------------------------------------------------------------
            // 5) TRIPLA ONDA DE CHOQUE SUPERNOVA (0.00 -> 1.35s)
            // -----------------------------------------------------------------
            if (elapsedSeconds < 0.88f)
            {
                float u = Mathf.Clamp01(elapsedSeconds / 0.88f);
                float ease = 1f - Mathf.Pow(1f - u, 3.2f);
                float alpha = Mathf.Pow(1f - u, 1.5f);
                float r = Mathf.Lerp(modalRadius * 0.35f, maxSpan * 1.05f, ease);

                p.lineWidth = Mathf.Lerp(18f, 2.5f, u);
                p.strokeColor = WithAlpha(goldAccent, alpha * 0.42f);
                p.BeginPath(); p.Arc(center, r, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();

                p.lineWidth = Mathf.Lerp(4.2f, 1.0f, u);
                p.strokeColor = WithAlpha(solarCore, alpha * 0.95f);
                p.BeginPath(); p.Arc(center, r - 2f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();
            }

            if (elapsedSeconds >= 0.10f && elapsedSeconds < 1.12f)
            {
                float u = Mathf.Clamp01((elapsedSeconds - 0.10f) / 1.02f);
                float ease = 1f - Mathf.Pow(1f - u, 2.8f);
                float alpha = Mathf.Pow(1f - u, 1.45f);
                float r = Mathf.Lerp(modalRadius * 0.42f, maxSpan * 0.98f, ease);

                p.lineWidth = Mathf.Lerp(10f, 1.8f, u);
                p.strokeColor = WithAlpha(pillarAccent, alpha * 0.45f);
                p.BeginPath(); p.Arc(center, r + 5f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();

                p.lineWidth = Mathf.Lerp(5f, 1.2f, u);
                p.strokeColor = WithAlpha(cosmicViolet, alpha * 0.35f);
                p.BeginPath(); p.Arc(center, r - 4f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();
            }

            if (elapsedSeconds >= 0.24f && elapsedSeconds < 1.38f)
            {
                float u = Mathf.Clamp01((elapsedSeconds - 0.24f) / 1.14f);
                float ease = 1f - Mathf.Pow(1f - u, 2.4f);
                float alpha = Mathf.Pow(1f - u, 1.35f) * 0.78f;
                float r = Mathf.Lerp(modalRadius * 0.65f, maxSpan * 0.90f, ease);
                float rot = ease * 36f;
                for (int i = 0; i < 8; i++)
                {
                    float a0 = rot + i * 45f;
                    p.lineWidth = Mathf.Lerp(4.0f, 1.1f, u);
                    p.strokeColor = WithAlpha(i % 2 == 0 ? goldAccent : harmonicSecondary, alpha);
                    p.BeginPath(); p.Arc(center, r, Angle.Degrees(a0), Angle.Degrees(a0 + 24f)); p.Stroke();
                }
            }

            // -----------------------------------------------------------------
            // 6) 40 COMETAS BALÍSTICOS DE EXPLOSÃO + 32 ESTRELAS CINTILANTES
            // -----------------------------------------------------------------
            if (elapsedSeconds < 1.55f)
            {
                float u = Mathf.Clamp01(elapsedSeconds / 1.55f);
                float drag = 1f - Mathf.Pow(1f - u, 3.0f);
                float fade = Mathf.Pow(1f - u, 1.35f);

                const int cometCount = 40;
                for (int i = 0; i < cometCount; i++)
                {
                    float ang = i * 2.3999632f + 0.17f;
                    float spd = 0.62f + ((i * 53) % 100) / 100f * 0.85f;
                    float rHead = modalRadius * 0.30f + drag * maxSpan * 0.96f * spd;
                    float tailLen = Mathf.Lerp(64f, 10f, u) * spd;
                    float rTail = Mathf.Max(modalRadius * 0.20f, rHead - tailLen);
                    Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    Vector2 head = center + dir * rHead;
                    Vector2 tail = center + dir * rTail;

                    Color cCol = (i % 3 == 0) ? pillarAccent : ((i % 3 == 1) ? goldAccent : harmonicSecondary);
                    p.lineWidth = Mathf.Lerp(3.4f, 1.0f, u);
                    p.strokeColor = WithAlpha(cCol, fade * 0.72f);
                    p.BeginPath(); p.MoveTo(tail); p.LineTo(head); p.Stroke();

                    DrawFourPointStar(p, head, Mathf.Lerp(5.5f, 2.0f, u), WithAlpha(solarCore, fade * 0.96f));
                }
            }

            // Campo estelar vivo e contínuo ao redor do modal enquanto aberto
            const int starCount = 32;
            for (int i = 0; i < starCount; i++)
            {
                float baseAng = i * 2.3999632f;
                float driftPhase = (elapsedSeconds * (0.06f + (i % 4) * 0.02f) + (i * 0.137f)) % 1f;
                float r = Mathf.Lerp(modalRadius * 0.92f, maxSpan * 0.96f, driftPhase);
                float ang = baseAng + elapsedSeconds * ((i % 2 == 0 ? 1f : -1f) * 0.04f);
                Vector2 sp = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;

                float env = Mathf.Sin(driftPhase * Mathf.PI);
                float twinkle = 0.45f + 0.55f * Mathf.Sin(elapsedSeconds * (2.6f + (i % 5) * 0.7f) + i * 2.1f);
                float sAlpha = env * twinkle * astroFade * 0.88f;
                float sz = 2.6f + (i % 4) * 1.4f;
                Color sCol = (i % 4 == 0) ? goldAccent : ((i % 4 == 1) ? pillarAccent : solarCore);

                if ((i % 3) == 0)
                    DrawFourPointStar(p, sp, sz * 1.45f, WithAlpha(sCol, sAlpha));
                else
                    DrawDiamond(p, sp, sz * 0.75f, sz * 1.15f, WithAlpha(sCol, sAlpha));
            }
        }

        private static void DrawLightRayWedge(
            Painter2D p,
            Vector2 center,
            float angleRad,
            float halfSpreadRad,
            float innerRadius,
            float outerRadius,
            Color color)
        {
            if (color.a <= 0.004f || outerRadius <= innerRadius + 2f) return;
            float aL = angleRad - halfSpreadRad;
            float aR = angleRad + halfSpreadRad;
            Vector2 p0 = center + new Vector2(Mathf.Cos(aL), Mathf.Sin(aL)) * innerRadius;
            Vector2 p1 = center + new Vector2(Mathf.Cos(aL), Mathf.Sin(aL)) * outerRadius;
            Vector2 p2 = center + new Vector2(Mathf.Cos(aR), Mathf.Sin(aR)) * outerRadius;
            Vector2 p3 = center + new Vector2(Mathf.Cos(aR), Mathf.Sin(aR)) * innerRadius;

            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(p0);
            p.LineTo(p1);
            p.LineTo(p2);
            p.LineTo(p3);
            p.ClosePath();
            p.Fill();
        }

        private static void DrawFourPointStar(Painter2D p, Vector2 center, float size, Color color)
        {
            if (color.a <= 0.004f || size <= 0.6f) return;
            float waist = size * 0.24f;
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(center.x, center.y - size));
            p.LineTo(new Vector2(center.x + waist, center.y - waist));
            p.LineTo(new Vector2(center.x + size, center.y));
            p.LineTo(new Vector2(center.x + waist, center.y + waist));
            p.LineTo(new Vector2(center.x, center.y + size));
            p.LineTo(new Vector2(center.x - waist, center.y + waist));
            p.LineTo(new Vector2(center.x - size, center.y));
            p.LineTo(new Vector2(center.x - waist, center.y - waist));
            p.ClosePath();
            p.Fill();
        }

        // =========================================================================
        // 5. BOTÃO CTA EM CHAMAS CÓSMICAS + RAIOS ORBITANDO (FORJAR UPGRADE)
        // =========================================================================

        /// <summary>
        /// Pinta o halo externo de Fogo Cósmico (línguas de chamas violeta/laranja-plasma/ouro/ciano,
        /// brasas ascendentes e raios elétricos percorrendo todo o perímetro do botão).
        /// Deve ser desenhado em um elemento com overflow: Visible expandido (padX/padY) ao redor do botão.
        /// </summary>
        public static void PaintCosmicFlameAndLightningAura(
            Painter2D p,
            Rect auraRect,
            float padX,
            float padY,
            float time,
            bool isReady,
            float hover01 = 0f,
            float burstBoost = 0f)
        {
            if (p == null || auraRect.width < 40f || auraRect.height < 24f)
                return;

            Rect btn = new Rect(
                padX,
                padY,
                Mathf.Max(24f, auraRect.width - padX * 2f),
                Mathf.Max(20f, auraRect.height - padY * 2f));
            float cornerR = Mathf.Min(10f, btn.height * 0.25f);
            float pulse = 0.85f + 0.15f * Mathf.Sin(time * 3.2f);
            float hoverLift = Mathf.Clamp01(hover01) * 0.25f + Mathf.Clamp01(burstBoost) * 0.45f;

            // Contorno limpo e discreto estritamente no perímetro externo (zero faixas/chamas cobrindo o interior preto)
            Color rimColor = isReady
                ? new Color(1.00f, 0.84f, 0.36f, 1f)
                : new Color(0.54f, 0.68f, 0.84f, 1f);
            Color glowColor = isReady
                ? new Color(0.28f, 0.90f, 1.00f, 1f)
                : new Color(0.42f, 0.56f, 0.76f, 1f);

            StrokeRoundedRect(p, ExpandRect(btn, 2.0f), cornerR + 2f, 3.0f,
                WithAlpha(glowColor, (isReady ? 0.22f : 0.12f) * pulse + hoverLift * 0.25f));
            StrokeRoundedRect(p, ExpandRect(btn, 0.5f), cornerR + 0.5f, 1.5f,
                WithAlpha(rimColor, (isReady ? 0.68f : 0.36f) * pulse + hoverLift * 0.30f));
        }

        /// <summary>
        /// Pinta o interior do botão FORJAR UPGRADE em preto puro sólido para máxima legibilidade do texto.
        /// </summary>
        public static void PaintCosmicFlameButtonInterior(
            Painter2D p,
            Rect rect,
            float time,
            bool isReady,
            float hover01 = 0f,
            float fxPhase01 = -1f,
            Color? fxTint = null)
        {
            if (p == null || rect.width < 24f || rect.height < 16f)
                return;

            float cornerR = Mathf.Min(10f, rect.height * 0.25f);
            float hover = Mathf.Clamp01(hover01);

            // Fundo preto puro sólido (contraste 100% nítido para o título e custos)
            Color bg = hover > 0.01f
                ? Color.Lerp(new Color(0.015f, 0.018f, 0.025f, 1f), new Color(0.045f, 0.052f, 0.070f, 1f), hover)
                : new Color(0.015f, 0.018f, 0.025f, 1f);
            FillRoundedRect(p, rect, cornerR, bg);

            // Filete fino interno elegante (dourado quando pronto, discreto quando aguardando requisito)
            Color innerRim = isReady
                ? new Color(1.00f, 0.86f, 0.42f, 0.72f + hover * 0.24f)
                : new Color(0.56f, 0.64f, 0.76f, 0.42f + hover * 0.24f);
            StrokeRoundedRect(p, new Rect(1f, 1f, rect.width - 2f, rect.height - 2f), Mathf.Max(4f, cornerR - 1f), 1.4f, innerRim);
        }

        private static void DrawFlameTongue(
            Painter2D p,
            Vector2 basePos,
            Vector2 dir,
            float baseWidth,
            float height,
            float sway,
            Color color)
        {
            if (color.a <= 0.005f || height <= 1.2f || baseWidth <= 1.2f) return;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float halfW = baseWidth * 0.5f;

            Vector2 leftBase = basePos - perp * halfW;
            Vector2 rightBase = basePos + perp * halfW;
            Vector2 tip = basePos + dir * height + perp * sway;
            Vector2 ctrlLeft = basePos + dir * (height * 0.52f) - perp * (halfW * 0.72f) + perp * (sway * 0.35f);
            Vector2 ctrlRight = basePos + dir * (height * 0.52f) + perp * (halfW * 0.72f) + perp * (sway * 0.35f);

            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(leftBase);
            p.QuadraticCurveTo(ctrlLeft, tip);
            p.QuadraticCurveTo(ctrlRight, rightBase);
            p.ClosePath();
            p.Fill();
        }

        private static void DrawOrbitingPerimeterLightning(
            Painter2D p,
            Rect btn,
            float cornerR,
            float headU,
            float arcSpan,
            bool clockwise,
            int seedSlice,
            Color boltColor,
            Color coreColor,
            float intensity)
        {
            const int segments = 14;
            Vector2[] pts = new Vector2[segments + 1];
            Vector2[] normals = new Vector2[segments + 1];

            for (int i = 0; i <= segments; i++)
            {
                float frac = i / (float)segments;
                float u = clockwise ? (headU - frac * arcSpan) : (headU + frac * arcSpan);
                u = ((u % 1f) + 1f) % 1f;
                SampleRoundedRectPerimeter(btn, cornerR, u, out Vector2 pos, out Vector2 normal);

                float env = Mathf.Sin(frac * Mathf.PI); // pontas coladas na borda, meio salta como arco elétrico
                float n1 = Mathf.Sin((i * 19.37f) + seedSlice * 7.13f);
                float n2 = Mathf.Cos((i * 31.11f) - seedSlice * 11.41f);
                float jitterOut = (n1 * 0.65f + n2 * 0.35f) * 6.8f * env + 1.8f * env;

                pts[i] = pos + normal * jitterOut;
                normals[i] = normal;
            }

            // Pass 1: halo elétrico largo
            StrokePolyline(p, pts, 5.4f, WithAlpha(boltColor, 0.24f * Mathf.Min(1.2f, intensity)));
            // Pass 2: raio vibrante colorido
            StrokePolyline(p, pts, 2.2f, WithAlpha(boltColor, 0.86f * Mathf.Min(1.2f, intensity)));
            // Pass 3: filamento incandescente branco
            StrokePolyline(p, pts, 1.0f, WithAlpha(coreColor, 0.96f * Mathf.Min(1.15f, intensity)));

            // Micro-ramificação saindo do meio do raio para fora nas chamas
            int forkIdx = 4 + (Mathf.Abs(seedSlice) % 6);
            if (forkIdx > 1 && forkIdx < segments - 1)
            {
                Vector2 f0 = pts[forkIdx];
                Vector2 nrm = normals[forkIdx];
                Vector2 tang = new Vector2(-nrm.y, nrm.x) * (clockwise ? 1f : -1f);
                float fSign = (seedSlice & 1) == 0 ? 1f : -1f;
                Vector2 f1 = f0 + nrm * 5.0f + tang * (4.2f * fSign);
                Vector2 f2 = f1 + nrm * 4.5f + tang * (3.0f * -fSign);
                Vector2[] forkPts = { f0, f1, f2 };
                StrokePolyline(p, forkPts, 3.0f, WithAlpha(boltColor, 0.28f * intensity));
                StrokePolyline(p, forkPts, 1.3f, WithAlpha(coreColor, 0.82f * intensity));
            }

            // Faísca brilhante na cabeça do raio
            Vector2 head = pts[0];
            p.fillColor = WithAlpha(boltColor, 0.45f * Mathf.Min(1.2f, intensity));
            p.BeginPath(); p.Arc(head, 4.4f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            p.fillColor = WithAlpha(coreColor, 0.95f);
            p.BeginPath(); p.Arc(head, 1.7f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
        }

        private static void StrokePolyline(Painter2D p, Vector2[] pts, float width, Color color)
        {
            if (pts == null || pts.Length < 2 || color.a <= 0.004f) return;
            p.lineWidth = width;
            p.strokeColor = color;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++)
                p.LineTo(pts[i]);
            p.Stroke();
        }

        private static void SampleRoundedRectPerimeter(Rect r, float cr, float u01, out Vector2 pos, out Vector2 normal)
        {
            float rad = Mathf.Clamp(cr, 0f, Mathf.Min(r.width, r.height) * 0.45f);
            float topLen = Mathf.Max(0f, r.width - 2f * rad);
            float sideLen = Mathf.Max(0f, r.height - 2f * rad);
            float arcLen = 0.5f * Mathf.PI * rad;
            float total = 2f * topLen + 2f * sideLen + 4f * arcLen;
            if (total <= 0.001f)
            {
                pos = r.center;
                normal = Vector2.up;
                return;
            }

            float d = (((u01 % 1f) + 1f) % 1f) * total;

            // 1. Topo (esquerda -> direita)
            if (d < topLen)
            {
                pos = new Vector2(r.xMin + rad + d, r.yMin);
                normal = new Vector2(0f, -1f);
                return;
            }
            d -= topLen;

            // 2. Canto superior direito (-90° -> 0°)
            if (d < arcLen)
            {
                float a = -Mathf.PI * 0.5f + (d / Mathf.Max(0.001f, arcLen)) * (Mathf.PI * 0.5f);
                Vector2 c = new Vector2(r.xMax - rad, r.yMin + rad);
                normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                pos = c + normal * rad;
                return;
            }
            d -= arcLen;

            // 3. Direita (cima -> baixo)
            if (d < sideLen)
            {
                pos = new Vector2(r.xMax, r.yMin + rad + d);
                normal = new Vector2(1f, 0f);
                return;
            }
            d -= sideLen;

            // 4. Canto inferior direito (0° -> 90°)
            if (d < arcLen)
            {
                float a = (d / Mathf.Max(0.001f, arcLen)) * (Mathf.PI * 0.5f);
                Vector2 c = new Vector2(r.xMax - rad, r.yMax - rad);
                normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                pos = c + normal * rad;
                return;
            }
            d -= arcLen;

            // 5. Base (direita -> esquerda)
            if (d < topLen)
            {
                pos = new Vector2(r.xMax - rad - d, r.yMax);
                normal = new Vector2(0f, 1f);
                return;
            }
            d -= topLen;

            // 6. Canto inferior esquerdo (90° -> 180°)
            if (d < arcLen)
            {
                float a = Mathf.PI * 0.5f + (d / Mathf.Max(0.001f, arcLen)) * (Mathf.PI * 0.5f);
                Vector2 c = new Vector2(r.xMin + rad, r.yMax - rad);
                normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                pos = c + normal * rad;
                return;
            }
            d -= arcLen;

            // 7. Esquerda (baixo -> cima)
            if (d < sideLen)
            {
                pos = new Vector2(r.xMin, r.yMax - rad - d);
                normal = new Vector2(-1f, 0f);
                return;
            }
            d -= sideLen;

            // 8. Canto superior esquerdo (180° -> 270°)
            {
                float a = Mathf.PI + (d / Mathf.Max(0.001f, arcLen)) * (Mathf.PI * 0.5f);
                Vector2 c = new Vector2(r.xMin + rad, r.yMin + rad);
                normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                pos = c + normal * rad;
            }
        }

        private static Rect ExpandRect(Rect r, float amount)
        {
            return new Rect(r.x - amount, r.y - amount, r.width + amount * 2f, r.height + amount * 2f);
        }

        private static void BuildRoundedRectPath(Painter2D p, Rect r, float cr)
        {
            float rad = Mathf.Clamp(cr, 0f, Mathf.Min(r.width, r.height) * 0.48f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + rad, r.yMin));
            p.LineTo(new Vector2(r.xMax - rad, r.yMin));
            p.Arc(new Vector2(r.xMax - rad, r.yMin + rad), rad, Angle.Degrees(-90f), Angle.Degrees(0f));
            p.LineTo(new Vector2(r.xMax, r.yMax - rad));
            p.Arc(new Vector2(r.xMax - rad, r.yMax - rad), rad, Angle.Degrees(0f), Angle.Degrees(90f));
            p.LineTo(new Vector2(r.xMin + rad, r.yMax));
            p.Arc(new Vector2(r.xMin + rad, r.yMax - rad), rad, Angle.Degrees(90f), Angle.Degrees(180f));
            p.LineTo(new Vector2(r.xMin, r.yMin + rad));
            p.Arc(new Vector2(r.xMin + rad, r.yMin + rad), rad, Angle.Degrees(180f), Angle.Degrees(270f));
            p.ClosePath();
        }

        private static void FillRoundedRect(Painter2D p, Rect r, float cr, Color color)
        {
            if (color.a <= 0.004f || r.width <= 0.5f || r.height <= 0.5f) return;
            p.fillColor = color;
            BuildRoundedRectPath(p, r, cr);
            p.Fill();
        }

        private static void StrokeRoundedRect(Painter2D p, Rect r, float cr, float lineWidth, Color color)
        {
            if (color.a <= 0.004f || r.width <= 0.5f || r.height <= 0.5f) return;
            p.lineWidth = lineWidth;
            p.strokeColor = color;
            BuildRoundedRectPath(p, r, cr);
            p.Stroke();
        }

        private static void FillRect(Painter2D p, Rect r, Color color)
        {
            if (color.a <= 0.004f || r.width <= 0.5f || r.height <= 0.5f) return;
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
        }

        // =========================================================================
        // 6. MODAL DE RESULTADO DO ENCANTAMENTO — VFX NEXT-GEN (POSITIVO vs NEGATIVO)
        // =========================================================================

        /// <summary>
        /// Pinta o fundo cinematográfico atrás do modal de Resultado do Encantamento:
        /// - Positivo (Sucesso): raios celestiais dourado/ciano girando, onda de choque prismática,
        ///   halo astronômico pulsante e partículas estelares ascendentes.
        /// - Negativo (Falha): pulso abissal carmesim, onda octogonal fraturada, 4 descargas elétricas
        ///   instáveis nos cantos do modal e brasas vulcânicas caindo.
        /// </summary>
        public static void PaintEnchantResultModalBackdropVfx(
            Painter2D p,
            Rect rect,
            float cardW,
            float cardH,
            float elapsed,
            bool isSuccess)
        {
            if (p == null || rect.width < 64f || rect.height < 64f)
                return;

            Vector2 center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float baseRad = Mathf.Max(cardW, cardH) * 0.52f;
            float openT = Mathf.Clamp01(elapsed / 0.85f);
            float easeOut = 1f - Mathf.Pow(1f - openT, 3f);

            if (isSuccess)
            {
                Color gold = new Color(1.00f, 0.84f, 0.32f, 1f);
                Color cyan = new Color(0.24f, 0.94f, 1.00f, 1f);
                Color white = new Color(1.00f, 0.99f, 0.94f, 1f);
                float pulse = 0.86f + 0.14f * Mathf.Sin(elapsed * 2.8f);

                // 1) Raios celestiais girando suavemente atrás do modal
                const int rays = 16;
                for (int i = 0; i < rays; i++)
                {
                    bool major = (i % 2 == 0);
                    float ang = (i / (float)rays) * Mathf.PI * 2f + elapsed * (major ? 0.14f : -0.09f);
                    float inner = baseRad * 0.36f;
                    float outer = baseRad * (major ? 1.52f : 1.18f) * (0.94f + 0.06f * Mathf.Sin(elapsed * 2.1f + i));
                    float halfSpread = major ? 0.085f : 0.052f;
                    Color rCol = (i % 4 == 0) ? gold : ((i % 4 == 2) ? cyan : white);
                    float rAlpha = (major ? 0.105f : 0.065f) * pulse * Mathf.Clamp01(elapsed / 0.28f);
                    DrawLightRayWedge(p, center, ang, halfSpread, inner, outer, WithAlpha(rCol, rAlpha));
                }

                // 2) Onda de choque prismática na abertura (0 -> 0.85s)
                if (openT < 1f)
                {
                    float ringAlpha = Mathf.Pow(1f - openT, 1.4f);
                    float r1 = Mathf.Lerp(baseRad * 0.45f, baseRad * 1.48f, easeOut);
                    float r2 = Mathf.Lerp(baseRad * 0.38f, baseRad * 1.32f, easeOut);

                    p.lineWidth = Mathf.Lerp(10f, 2f, openT);
                    p.strokeColor = WithAlpha(gold, ringAlpha * 0.58f);
                    p.BeginPath(); p.Arc(center, r1, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();

                    p.lineWidth = Mathf.Lerp(5.5f, 1.2f, openT);
                    p.strokeColor = WithAlpha(cyan, ringAlpha * 0.72f);
                    p.BeginPath(); p.Arc(center, r2, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();
                }

                // 3) Halo astronômico contínuo atrás do card
                float haloR = baseRad * (0.96f + 0.025f * pulse);
                p.lineWidth = 2.0f;
                p.strokeColor = WithAlpha(gold, 0.24f * pulse);
                p.BeginPath(); p.Arc(center, haloR, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();

                p.lineWidth = 1.4f;
                p.strokeColor = WithAlpha(cyan, 0.28f * pulse);
                float degOff = elapsed * 24f;
                p.BeginPath(); p.Arc(center, haloR * 1.06f, Angle.Degrees(degOff), Angle.Degrees(degOff + 68f)); p.Stroke();
                p.BeginPath(); p.Arc(center, haloR * 1.06f, Angle.Degrees(degOff + 180f), Angle.Degrees(degOff + 248f)); p.Stroke();

                // 4) Partículas estelares e poeira dourada/ciano subindo ao redor do modal
                const int stars = 26;
                for (int i = 0; i < stars; i++)
                {
                    float seed = i * 2.718f + 0.33f;
                    float life = (elapsed * (0.24f + (i % 5) * 0.06f) + seed) % 1f;
                    float a = Mathf.Sin(life * Mathf.PI) * 0.85f;
                    if (a <= 0.02f) continue;

                    float xSpan = cardW * 0.68f;
                    float px = center.x + (((seed * 0.6180339f) % 1f) * 2f - 1f) * xSpan
                               + Mathf.Sin(elapsed * 2.2f + seed * 3f) * 14f;
                    float py = (center.y + cardH * 0.56f) - life * (cardH * 1.22f);
                    float sz = Mathf.Lerp(3.6f, 1.4f, life);
                    Color sCol = (i % 3 == 0) ? cyan : ((i % 3 == 1) ? gold : white);
                    DrawFourPointStar(p, new Vector2(px, py), sz * 1.45f, WithAlpha(sCol, a * 0.78f));
                }
            }
            else
            {
                Color crimson = new Color(0.92f, 0.22f, 0.28f, 1f);
                Color magma = new Color(0.98f, 0.44f, 0.18f, 1f);
                Color sparkWhite = new Color(1.00f, 0.88f, 0.82f, 1f);

                // 1) Onda sutil de impacto carmesim na abertura (desaparece rapidamente sem poluir a moldura)
                if (openT < 1f)
                {
                    float alpha = Mathf.Pow(1f - openT, 1.55f);
                    float rPulse = Mathf.Lerp(baseRad * 0.60f, baseRad * 1.28f, easeOut);
                    p.lineWidth = Mathf.Lerp(4.0f, 1.0f, openT);
                    p.strokeColor = WithAlpha(crimson, alpha * 0.34f);
                    p.BeginPath(); p.Arc(center, rPulse, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();
                }

                // 2) Brasas suaves subindo ao redor do modal (limpo, sem caixas/retângulos vermelhos ou raios poluindo os cantos)
                const int embers = 18;
                for (int i = 0; i < embers; i++)
                {
                    float seed = i * 3.1415f + 0.71f;
                    float life = (elapsed * (0.18f + (i % 4) * 0.045f) + seed) % 1f;
                    float a = Mathf.Sin(life * Mathf.PI) * 0.62f;
                    if (a <= 0.02f) continue;

                    float px = center.x + (((seed * 0.754877f) % 1f) * 2f - 1f) * (cardW * 0.62f)
                               + Mathf.Sin(elapsed * 1.5f + seed * 2.5f) * 8f;
                    float py = (center.y + cardH * 0.54f) - life * (cardH * 1.12f);
                    float rad = Mathf.Lerp(2.2f, 0.9f, life);
                    Color eCol = (i % 2 == 0) ? magma : crimson;

                    p.fillColor = WithAlpha(eCol, a * 0.38f);
                    p.BeginPath(); p.Arc(new Vector2(px, py), rad * 1.9f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                    p.fillColor = WithAlpha(sparkWhite, a * 0.75f);
                    p.BeginPath(); p.Arc(new Vector2(px, py), rad * 0.65f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                }
            }
        }

        /// <summary>
        /// Pinta o reflexo glassmórfico e pulso de energia interno sobre o card do resultado do encantamento.
        /// </summary>
        public static void PaintEnchantResultModalCardOverlayVfx(
            Painter2D p,
            Rect rect,
            float elapsed,
            bool isSuccess)
        {
            if (p == null || rect.width < 40f || rect.height < 40f)
                return;

            if (isSuccess)
            {
                Color gold = new Color(1.00f, 0.86f, 0.36f, 1f);
                Color cyan = new Color(0.24f, 0.94f, 1.00f, 1f);

                // Reflexo especular fino e suave restrito à área de vidro interna
                if (elapsed < 0.72f)
                {
                    PaintDiagonalSheen(p, rect, elapsed / 0.72f, gold, cyan, Color.white, 0.22f);
                }
                else
                {
                    float cyc = ((elapsed - 0.72f) * 0.20f) % 1f;
                    if (cyc < 0.28f)
                        PaintDiagonalSheen(p, rect, cyc / 0.28f, gold, cyan, Color.white, 0.10f);
                }
            }
            else
            {
                Color crimson = new Color(0.95f, 0.24f, 0.28f, 1f);
                Color magma = new Color(0.98f, 0.44f, 0.18f, 1f);

                if (elapsed < 0.48f)
                {
                    float a = Mathf.Pow(1f - elapsed / 0.48f, 1.6f);
                    PaintDiagonalSheen(p, rect, elapsed / 0.48f, crimson, magma, new Color(1f, 0.86f, 0.82f, 1f), 0.14f * a);
                }
            }
        }

        // =========================================================================
        // 7. COZINHA CÓSMICA — EFEITOS NAS AÇÕES & MODAIS (SUCESSO / GRANDE SUCESSO ★ / FALHA)
        // =========================================================================

        /// <summary>
        /// Pinta aura térmica culinária (plasma dourado/âmbar e fagulhas ascendentes) ao redor do CTA COZINHAR.
        /// </summary>
        public static void PaintKitchenCookButtonAura(Painter2D p, Rect rect, float time, bool canCook, bool isSpecial)
        {
            if (p == null || rect.width < 24f || rect.height < 16f || !canCook)
                return;

            Color primary = isSpecial
                ? new Color(1.00f, 0.86f, 0.34f, 1f)
                : new Color(0.98f, 0.72f, 0.24f, 1f);
            Color secondary = isSpecial
                ? new Color(0.72f, 0.48f, 1.00f, 1f)
                : new Color(0.22f, 0.90f, 0.72f, 1f);
            Color hotCore = new Color(1.00f, 0.97f, 0.86f, 1f);

            float pulse = 0.78f + 0.22f * Mathf.Sin(time * 3.4f);
            Rect inner = new Rect(3f, 3f, rect.width - 6f, rect.height - 6f);
            StrokeRoundedRect(p, inner, 12f, 5.5f, WithAlpha(primary, 0.22f * pulse));
            StrokeRoundedRect(p, new Rect(5f, 5f, rect.width - 10f, rect.height - 10f), 10f, 1.8f, WithAlpha(hotCore, 0.42f * pulse));

            // Reflexo especular diagonal percorrendo suavemente o botão pronto
            float sheenT = (time * 0.42f) % 1.8f;
            if (sheenT < 0.65f)
                PaintDiagonalSheen(p, inner, sheenT / 0.65f, primary, secondary, hotCore, 0.26f);

            // Partículas sutis de vapor térmico dourado / faíscas culinárias subindo pela borda
            const int sparks = 10;
            for (int i = 0; i < sparks; i++)
            {
                float seed = i * 1.93f + 0.41f;
                float life = (time * (0.48f + (i % 3) * 0.14f) + seed) % 1f;
                float a = Mathf.Sin(life * Mathf.PI);
                if (a <= 0.05f) continue;

                float x = Mathf.Lerp(14f, rect.width - 14f, (seed * 0.618033f) % 1f)
                          + Mathf.Sin(time * 3.1f + seed * 4f) * 5f;
                float y = Mathf.Lerp(rect.height - 8f, 6f, life);
                float sz = Mathf.Lerp(2.8f, 1.1f, life);
                Color col = (i % 3 == 0) ? secondary : ((i % 3 == 1) ? primary : hotCore);

                p.fillColor = WithAlpha(col, a * 0.55f);
                p.BeginPath(); p.Arc(new Vector2(x, y), sz * 1.7f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                p.fillColor = WithAlpha(hotCore, a * 0.85f);
                p.BeginPath(); p.Arc(new Vector2(x, y), sz * 0.65f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            }
        }

        /// <summary>
        /// Pinta explosão visual instantânea na vitrine do prato (220x220) durante ações de cozinhar/servir:
        /// outcomeCode: 1 = Falha (Queimado), 2 = Sucesso, 3 = Grande Sucesso ★, 4 = Servido ao Herói.
        /// </summary>
        public static void PaintKitchenActionBurstVfx(Painter2D p, Rect rect, float elapsed, int outcomeCode)
        {
            if (p == null || rect.width < 24f || rect.height < 24f || elapsed < 0f || elapsed > 1.25f)
                return;

            float t = Mathf.Clamp01(elapsed / 1.15f);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float fade = Mathf.Pow(1f - t, 1.35f);
            Vector2 center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float maxR = Mathf.Max(rect.width, rect.height) * 0.58f;

            Color c1, c2, core;
            if (outcomeCode == 3)
            {
                c1 = new Color(1.00f, 0.86f, 0.28f, 1f);
                c2 = new Color(0.28f, 0.96f, 1.00f, 1f);
                core = new Color(1.00f, 1.00f, 0.96f, 1f);
            }
            else if (outcomeCode == 1)
            {
                c1 = new Color(0.98f, 0.24f, 0.28f, 1f);
                c2 = new Color(1.00f, 0.48f, 0.14f, 1f);
                core = new Color(1.00f, 0.84f, 0.76f, 1f);
            }
            else if (outcomeCode == 4)
            {
                c1 = new Color(0.18f, 0.92f, 0.72f, 1f);
                c2 = new Color(0.32f, 0.88f, 1.00f, 1f);
                core = new Color(0.92f, 1.00f, 0.98f, 1f);
            }
            else
            {
                c1 = new Color(0.20f, 0.92f, 0.70f, 1f);
                c2 = new Color(0.98f, 0.76f, 0.28f, 1f);
                core = new Color(1.00f, 0.98f, 0.90f, 1f);
            }

            // Onda circular expansiva + anel secundário
            float r1 = Mathf.Lerp(maxR * 0.16f, maxR * 1.08f, ease);
            p.lineWidth = Mathf.Lerp(9f, 1.5f, t);
            p.strokeColor = WithAlpha(c1, fade * 0.82f);
            p.BeginPath(); p.Arc(center, r1, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();

            float r2 = Mathf.Lerp(maxR * 0.10f, maxR * 0.86f, ease);
            p.lineWidth = Mathf.Lerp(4.5f, 1.0f, t);
            p.strokeColor = WithAlpha(c2, fade * 0.72f);
            p.BeginPath(); p.Arc(center, r2, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();

            // Brilho especular atravessando o prato
            if (t < 0.65f)
                PaintDiagonalSheen(p, rect, t / 0.65f, c1, c2, core, 0.55f * fade);

            // Estrelas / faíscas radiais
            int count = outcomeCode == 3 ? 16 : 10;
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + (i % 2) * 0.18f;
                float dist = Mathf.Lerp(maxR * 0.22f, maxR * (0.85f + (i % 3) * 0.14f), ease);
                Vector2 pt = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                float sz = Mathf.Lerp(outcomeCode == 3 ? 8.5f : 5.5f, 1.5f, t);
                Color scol = (i % 2 == 0) ? c1 : c2;
                DrawFourPointStar(p, pt, sz, WithAlpha(scol, fade * 0.92f));
            }
        }

        /// <summary>
        /// Pinta fallback suave de partículas em Verdinho + Laranja + Degradê Vermelho atrás do modal da Cozinha
        /// (ZERO raios geométricos grossos/feios!).
        /// outcomeCode: 1 = Falha (Queimado), 2 = Sucesso, 3 = GRANDE SUCESSO ★ (Nível Superior).
        /// </summary>
        public static void PaintKitchenResultModalBackdropVfx(
            Painter2D p,
            Rect rect,
            float cardW,
            float cardH,
            float elapsed,
            int outcomeCode)
        {
            if (p == null || rect.width < 64f || rect.height < 64f)
                return;

            Vector2 center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float baseRad = Mathf.Max(cardW, cardH) * 0.52f;
            float openT = Mathf.Clamp01(elapsed / 0.85f);
            float easeOut = 1f - Mathf.Pow(1f - openT, 3f);
            bool isGreat = outcomeCode == 3;
            bool isFail = outcomeCode == 1;

            Color emeraldGreen = new Color(0.22f, 0.95f, 0.64f, 1f);
            Color warmOrange   = new Color(1.00f, 0.55f, 0.16f, 1f);
            Color crimsonRed   = new Color(0.90f, 0.20f, 0.18f, 1f);
            Color hotGold      = new Color(1.00f, 0.90f, 0.60f, 1f);
            float pulse = 0.86f + 0.14f * Mathf.Sin(elapsed * (isGreat ? 3.0f : 2.2f));

            // 1) Halos concêntricos ultra-suaves em degradê Verdinho -> Laranja -> Vermelho
            for (int layer = 4; layer >= 0; layer--)
            {
                float frac = layer / 4f;
                float rad = baseRad * Mathf.Lerp(0.72f, 1.42f, frac) * (0.96f + 0.04f * pulse);
                Color haloCol = isFail
                    ? Color.Lerp(warmOrange, crimsonRed, frac)
                    : (frac < 0.45f
                        ? Color.Lerp(emeraldGreen, warmOrange, frac / 0.45f)
                        : Color.Lerp(warmOrange, crimsonRed, (frac - 0.45f) / 0.55f));
                float a = Mathf.Lerp(0.11f, 0.028f, frac) * pulse * Mathf.Clamp01(elapsed / 0.25f + 0.3f);
                p.fillColor = WithAlpha(haloCol, a);
                p.BeginPath(); p.Arc(center, rad, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            }

            // 2) Onda sutil na abertura (sem poluição visual)
            if (openT < 1f)
            {
                float ringA = Mathf.Pow(1f - openT, 1.5f);
                float r1 = Mathf.Lerp(baseRad * 0.50f, baseRad * 1.32f, easeOut);
                p.lineWidth = Mathf.Lerp(4.2f, 0.8f, openT);
                p.strokeColor = WithAlpha(isFail ? crimsonRed : emeraldGreen, ringA * 0.42f);
                p.BeginPath(); p.Arc(center, r1, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();
            }

            // 3) Partículas ascendentes em degradê Verdinho / Laranja / Vermelho
            int motes = isGreat ? 38 : 26;
            for (int i = 0; i < motes; i++)
            {
                float seed = i * 2.618f + 0.47f;
                float life = (elapsed * (0.24f + (i % 5) * 0.05f) + seed) % 1f;
                float a = Mathf.Sin(life * Mathf.PI) * (isGreat ? 0.88f : 0.72f);
                if (a <= 0.02f) continue;

                float px = center.x + (((seed * 0.6180339f) % 1f) * 2f - 1f) * (cardW * 0.72f)
                           + Mathf.Sin(elapsed * 2.1f + seed * 3f) * 18f;
                float py = (center.y + cardH * 0.56f) - life * (cardH * 1.24f);
                float sz = Mathf.Lerp(isGreat ? 4.8f : 3.4f, 1.3f, life);
                Color mCol = (i % 4 == 0) ? emeraldGreen : ((i % 4 == 1) ? warmOrange : ((i % 4 == 2) ? crimsonRed : hotGold));
                p.fillColor = WithAlpha(mCol, a * 0.34f);
                p.BeginPath(); p.Arc(new Vector2(px, py), sz * 2.1f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                DrawFourPointStar(p, new Vector2(px, py), sz * 1.15f, WithAlpha(mCol, a * 0.84f));
            }
        }

        /// <summary>
        /// Pinta o reflexo glassmórfico e brilho interno sobre o card do modal de resultado da Cozinha.
        /// </summary>
        public static void PaintKitchenResultModalCardOverlayVfx(
            Painter2D p,
            Rect rect,
            float elapsed,
            int outcomeCode)
        {
            if (p == null || rect.width < 40f || rect.height < 40f)
                return;

            if (outcomeCode == 1)
            {
                PaintEnchantResultModalCardOverlayVfx(p, rect, elapsed, isSuccess: false);
                return;
            }

            bool isGreat = outcomeCode == 3;
            Color primary = isGreat
                ? new Color(1.00f, 0.86f, 0.32f, 1f)
                : new Color(0.20f, 0.92f, 0.72f, 1f);
            Color secondary = isGreat
                ? new Color(0.28f, 0.96f, 1.00f, 1f)
                : new Color(0.98f, 0.78f, 0.30f, 1f);

            if (elapsed < 0.78f)
            {
                PaintDiagonalSheen(p, rect, elapsed / 0.78f, primary, secondary, Color.white, isGreat ? 0.75f : 0.52f);
            }
            else
            {
                float cyc = ((elapsed - 0.78f) * (isGreat ? 0.34f : 0.22f)) % 1f;
                if (cyc < 0.34f)
                    PaintDiagonalSheen(p, rect, cyc / 0.34f, primary, secondary, Color.white, isGreat ? 0.38f : 0.22f);
            }

            if (isGreat)
            {
                // Brilho estelar contínuo no topo da coroa alada do Grande Sucesso
                float pTop = 0.72f + 0.28f * Mathf.Sin(elapsed * 4.2f);
                DrawFourPointStar(p, new Vector2(rect.width * 0.5f, 36f), 11f * pTop, WithAlpha(Color.white, 0.65f * pTop));
                DrawFourPointStar(p, new Vector2(rect.width * 0.5f, 36f), 18f * pTop, WithAlpha(primary, 0.34f * pTop));
            }
        }

        // =========================================================================
        // 8. PRELÚDIO "DORMINDO" — TRANSIÇÃO ONÍRICA AAA ANTES DO MUNDO DOS SONHOS
        // =========================================================================

        /// <summary>
        /// Pinta a atmosfera celestial onírica atrás do texto "Dormindo":
        /// - Halos suaves de nebulosa lunar (índigo, violeta astral e ouro pálido);
        /// - Dois anéis astrolábios lunares contra-rotativos e arcos crescentes sutis;
        /// - Poeira estelar dourada/lavanda flutuando suavemente em ondas lentas;
        /// - Feixe fino de luar atravessando o horizonte central.
        /// </summary>
        public static void PaintDreamSleepPreludeVfx(Painter2D p, Rect rect, float elapsed, float visibility01)
        {
            if (p == null || rect.width < 64f || rect.height < 64f || visibility01 <= 0.005f)
                return;

            float v = Mathf.Clamp01(visibility01);
            Vector2 center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float minDim = Mathf.Min(rect.width, rect.height);
            float breath = 0.88f + 0.12f * Mathf.Sin(elapsed * 1.45f);

            Color lunarGold = new Color(0.98f, 0.85f, 0.52f, 1f);
            Color dreamViolet = new Color(0.54f, 0.42f, 0.96f, 1f);
            Color astralCyan = new Color(0.38f, 0.86f, 1.00f, 1f);
            Color pearl = new Color(0.99f, 0.97f, 0.92f, 1f);

            // 1) Halos concêntricos de névoa astral ultra-suave (sem ofuscar a escuridão tranquila)
            for (int layer = 4; layer >= 0; layer--)
            {
                float frac = (layer + 1) / 5f;
                float r = minDim * (0.14f + frac * 0.34f) * (0.96f + 0.04f * breath);
                Color col = layer >= 3 ? dreamViolet : (layer == 2 ? astralCyan : lunarGold);
                float a = (0.046f - layer * 0.007f) * v * breath;
                p.fillColor = WithAlpha(col, a);
                p.BeginPath();
                p.Arc(center, r, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Fill();
            }

            // 2) Anéis astrolábios lunares finos contra-rotativos
            float outerRing = minDim * 0.285f;
            float innerRing = minDim * 0.225f;

            p.lineWidth = 1.25f;
            p.strokeColor = WithAlpha(lunarGold, 0.18f * v * breath);
            p.BeginPath();
            p.Arc(center, outerRing, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();

            float degA = elapsed * 10.5f;
            p.lineWidth = 2.0f;
            p.strokeColor = WithAlpha(lunarGold, 0.36f * v * breath);
            p.BeginPath();
            p.Arc(center, outerRing, Angle.Degrees(degA), Angle.Degrees(degA + 58f));
            p.Stroke();
            p.BeginPath();
            p.Arc(center, outerRing, Angle.Degrees(degA + 180f), Angle.Degrees(degA + 238f));
            p.Stroke();

            float degB = -elapsed * 14.0f + 42f;
            p.lineWidth = 1.6f;
            p.strokeColor = WithAlpha(astralCyan, 0.28f * v * breath);
            p.BeginPath();
            p.Arc(center, innerRing, Angle.Degrees(degB), Angle.Degrees(degB + 74f));
            p.Stroke();
            p.BeginPath();
            p.Arc(center, innerRing, Angle.Degrees(degB + 180f), Angle.Degrees(degB + 254f));
            p.Stroke();

            // 3) 12 raios lunares sutis girando muito lentamente
            const int rays = 12;
            for (int i = 0; i < rays; i++)
            {
                bool major = (i % 2 == 0);
                float ang = (i / (float)rays) * Mathf.PI * 2f + elapsed * (major ? 0.045f : -0.032f);
                float r0 = minDim * 0.09f;
                float r1 = minDim * (major ? 0.44f : 0.34f) * breath;
                Color rc = (i % 3 == 0) ? lunarGold : ((i % 3 == 1) ? dreamViolet : astralCyan);
                float ra = (major ? 0.042f : 0.025f) * v * breath;
                DrawLightRayWedge(p, center, ang, major ? 0.065f : 0.040f, r0, r1, WithAlpha(rc, ra));
            }

            // 4) Poeira onírica e micro-estrelas de 4 pontas subindo suavemente
            const int motes = 32;
            for (int i = 0; i < motes; i++)
            {
                float seed = i * 2.39996f + 0.19f;
                float life = (elapsed * (0.095f + (i % 5) * 0.022f) + seed) % 1f;
                float env = Mathf.Sin(life * Mathf.PI);
                if (env <= 0.03f) continue;

                float xNorm = ((seed * 0.6180339f) % 1f) * 2f - 1f;
                float px = center.x + xNorm * (rect.width * 0.36f) + Mathf.Sin(elapsed * 0.9f + seed * 4f) * 22f;
                float py = center.y + minDim * 0.36f - life * (minDim * 0.72f);
                float sz = Mathf.Lerp(3.8f, 1.3f, life);
                Color mc = (i % 3 == 0) ? lunarGold : ((i % 3 == 1) ? pearl : astralCyan);
                float ma = env * v * (i % 4 == 0 ? 0.85f : 0.56f);

                if (i % 3 == 0)
                {
                    DrawFourPointStar(p, new Vector2(px, py), sz * 1.65f, WithAlpha(mc, ma));
                }
                else
                {
                    p.fillColor = WithAlpha(mc, ma * 0.42f);
                    p.BeginPath(); p.Arc(new Vector2(px, py), sz * 1.9f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                    p.fillColor = WithAlpha(pearl, ma * 0.85f);
                    p.BeginPath(); p.Arc(new Vector2(px, py), sz * 0.65f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                }
            }

            // 5) Reflexo fino de luar varrendo horizontalmente o centro durante a revelação
            float sweepCycle = (elapsed * 0.42f) % 1.4f;
            if (sweepCycle < 0.75f)
            {
                float st = sweepCycle / 0.75f;
                Rect band = new Rect(center.x - 320f, center.y - 72f, 640f, 144f);
                PaintDiagonalSheen(p, band, st, lunarGold, astralCyan, pearl, 0.18f * v);
            }
        }

        /// <summary>
        /// Pinta a barra personalizada AAA do Mundo dos Sonhos (Sono Restante ou Vida de Pesadelo):
        /// - Trilha glassmórfica escura com ranhuras calibradas a cada 10%;
        /// - Preenchimento líquido astral multi-camada com ondas senoidais vivas e brilho especular;
        /// - Crista luminosa com estrela de 4 pontas e partículas oníricas saindo da ponta ativa.
        /// </summary>
        public static void PaintDreamSleepBarVfx(
            Painter2D p,
            Rect rect,
            float fill01,
            float elapsed,
            Color primary,
            Color secondary,
            bool isUrgent)
        {
            if (p == null || rect.width < 24f || rect.height < 8f)
                return;

            float k = Mathf.Clamp01(fill01);
            float w = rect.width;
            float h = rect.height;
            float r = Mathf.Min(h * 0.48f, 10f);

            // 1) Fundo glassmórfico calibrado
            FillRoundedRect(p, rect, r, new Color(0.03f, 0.04f, 0.10f, 0.94f));

            // 2) Marcas sutis de calibração (10 segmentos)
            for (int seg = 1; seg < 10; seg++)
            {
                float tx = w * (seg / 10f);
                p.lineWidth = 1f;
                p.strokeColor = new Color(0.75f, 0.85f, 1f, seg == 5 ? 0.22f : 0.10f);
                p.BeginPath();
                p.MoveTo(new Vector2(tx, 3f));
                p.LineTo(new Vector2(tx, h - 3f));
                p.Stroke();
            }

            if (k > 0.004f)
            {
                float fillW = Mathf.Max(h * 0.65f, w * k);
                if (fillW > w) fillW = w;
                float pulse = isUrgent ? (0.72f + 0.28f * Mathf.Sin(elapsed * 9.5f)) : (0.90f + 0.10f * Mathf.Sin(elapsed * 2.8f));
                Color c1 = isUrgent ? new Color(1.00f, 0.28f, 0.38f, 1f) : primary;
                Color c2 = isUrgent ? new Color(1.00f, 0.68f, 0.22f, 1f) : secondary;
                Color core = new Color(1.00f, 0.98f, 0.90f, 1f);

                // Camada base em 6 faixas horizontais para gradiente rico sem texturas
                const int bands = 6;
                float padY = 2f;
                float innerH = Mathf.Max(4f, h - padY * 2f);
                for (int b = 0; b < bands; b++)
                {
                    float u0 = b / (float)bands;
                    float u1 = (b + 1) / (float)bands;
                    float x0 = 2f + (fillW - 4f) * u0;
                    float x1 = 2f + (fillW - 4f) * u1 + 0.6f;
                    if (x1 <= x0) continue;
                    Color bc = Color.Lerp(c2, c1, u0 * 0.85f + 0.15f);
                    FillRect(p, new Rect(x0, padY, x1 - x0, innerH), WithAlpha(bc, 0.92f * pulse));
                }

                // Onda líquida interna cintilante (duas camadas senoidais deslocando ao longo da barra)
                int pts = Mathf.Clamp(Mathf.CeilToInt(fillW / 12f), 6, 44);
                p.fillColor = WithAlpha(core, 0.24f * pulse);
                p.BeginPath();
                p.MoveTo(new Vector2(2f, padY));
                for (int i = 0; i <= pts; i++)
                {
                    float u = i / (float)pts;
                    float x = Mathf.Lerp(2f, fillW - 2f, u);
                    float wave = Mathf.Sin(u * 14f - elapsed * 4.4f) * (innerH * 0.18f)
                               + Mathf.Cos(u * 23f + elapsed * 2.9f) * (innerH * 0.08f);
                    float y = padY + innerH * 0.36f + wave;
                    p.LineTo(new Vector2(x, y));
                }
                p.LineTo(new Vector2(fillW - 2f, padY));
                p.ClosePath();
                p.Fill();

                // Reflexo especular superior (estilo vidro CSS next-gen)
                FillRect(p, new Rect(4f, padY + 1f, Mathf.Max(0f, fillW - 8f), Mathf.Max(2f, innerH * 0.26f)),
                    WithAlpha(Color.white, 0.34f));

                // Varredura luminosa diagonal correndo pela barra
                float sheenCycle = (elapsed * (isUrgent ? 0.95f : 0.45f)) % 1.45f;
                if (sheenCycle < 0.72f)
                {
                    PaintDiagonalSheen(p, new Rect(2f, padY, fillW - 4f, innerH), sheenCycle / 0.72f, c1, c2, core, 0.42f);
                }

                // Crista luminosa + estrela + partículas oníricas na ponta ativa
                float tipX = Mathf.Clamp(fillW - 2f, 4f, w - 4f);
                float tipY = h * 0.5f;
                p.fillColor = WithAlpha(c1, 0.48f * pulse);
                p.BeginPath(); p.Arc(new Vector2(tipX, tipY), h * 0.58f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                p.fillColor = WithAlpha(core, 0.95f);
                p.BeginPath(); p.Arc(new Vector2(tipX, tipY), h * 0.24f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                DrawFourPointStar(p, new Vector2(tipX, tipY), h * 0.54f * pulse, WithAlpha(core, 0.92f));

                for (int s = 0; s < 5; s++)
                {
                    float seed = s * 1.73f + 0.25f;
                    float life = (elapsed * (0.9f + s * 0.16f) + seed) % 1f;
                    float a = Mathf.Sin(life * Mathf.PI);
                    if (a <= 0.05f) continue;
                    float sx = tipX - life * 26f + Mathf.Sin(elapsed * 5f + seed * 3f) * 3f;
                    float sy = tipY + (((seed * 0.618f) % 1f) - 0.5f) * (h * 0.72f) - life * 6f;
                    p.fillColor = WithAlpha(s % 2 == 0 ? core : c1, a * 0.85f);
                    p.BeginPath(); p.Arc(new Vector2(sx, sy), Mathf.Lerp(2.3f, 0.8f, life), Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                }
            }

            // 3) Contorno chanfrado neon da moldura da barra
            StrokeRoundedRect(p, new Rect(0.75f, 0.75f, w - 1.5f, h - 1.5f), r, 1.5f,
                WithAlpha(isUrgent ? new Color(1f, 0.36f, 0.46f, 1f) : primary, isUrgent ? 0.85f : 0.58f));
        }

        /// <summary>Pinta vinheta de borda radial suave (aviso dos últimos segundos do sonho) em UI Toolkit.</summary>
        public static void PaintDreamVignetteVfx(Painter2D p, Rect rect, Color tint, float alpha)
        {
            if (p == null || alpha <= 0.004f || rect.width < 32f || rect.height < 32f)
                return;

            float a = Mathf.Clamp01(alpha);
            const int rings = 6;
            for (int i = 0; i < rings; i++)
            {
                float frac = i / (float)rings;
                float thickness = Mathf.Lerp(44f, 12f, frac);
                float inset = frac * 68f;
                float bandA = a * Mathf.Pow(1f - frac, 1.6f) * 0.42f;
                Rect r = new Rect(inset, inset, Mathf.Max(2f, rect.width - inset * 2f), Mathf.Max(2f, rect.height - inset * 2f));
                StrokeRoundedRect(p, r, 14f, thickness, WithAlpha(tint, bandA));
            }
        }

        /// <summary>
        /// Pinta o efeito CSS next-gen global para caixas de chat/diálogo/sussurros em UI Toolkit:
        /// sombra profunda externa estilo box-shadow, halo neon respirante, bisel obsidiana vítreo,
        /// varredura luminosa cinética nas bordas superior/inferior e micro-estrelas nos 4 cantos.
        /// </summary>
        public static void PaintCosmicChatFrameVfx(
            Painter2D p,
            Rect rect,
            float elapsed,
            Color accentPrimary,
            Color accentSecondary,
            float intensity = 1f)
        {
            if (p == null || rect.width < 48f || rect.height < 28f || intensity <= 0.01f)
                return;

            float k = Mathf.Clamp01(intensity);
            float breath = 0.78f + 0.22f * Mathf.Sin(elapsed * 2.35f);
            float w = rect.width;
            float h = rect.height;

            // O elemento VFX envolve a caixa com margem externa para a sombra/halo respirarem livremente
            const float outerPad = 14f;
            Rect box = new Rect(
                outerPad,
                outerPad,
                Mathf.Max(20f, w - outerPad * 2f),
                Mathf.Max(16f, h - outerPad * 2f));
            float radius = Mathf.Min(14f, box.height * 0.24f);

            // 1) Sombra CSS profunda externa (box-shadow em 3 camadas difusas para flutuar sobre a cena 3D)
            for (int i = 3; i >= 1; i--)
            {
                float exp = i * 4.2f;
                float yOff = i * 1.6f;
                float a = (0.30f / i) * k;
                FillRoundedRect(p, new Rect(box.x - exp, box.y - exp * 0.55f + yOff, box.width + exp * 2f, box.height + exp * 1.8f),
                    radius + exp * 0.45f, new Color(0f, 0f, 0.01f, a));
            }

            // 2) Aura neon externa respirante nas bordas (box-shadow: 0 0 24px rgba(accent, 0.24))
            StrokeRoundedRect(p, new Rect(box.x - 4.5f, box.y - 4.5f, box.width + 9f, box.height + 9f),
                radius + 4f, 6.5f, WithAlpha(accentPrimary, 0.14f * breath * k));
            StrokeRoundedRect(p, new Rect(box.x - 1.5f, box.y - 1.5f, box.width + 3f, box.height + 3f),
                radius + 1.5f, 2.4f, WithAlpha(Color.Lerp(accentPrimary, accentSecondary, 0.35f), 0.36f * breath * k));

            // 3) Vinheta interna obsidiana + reflexo vítreo sutil no terço superior
            StrokeRoundedRect(p, new Rect(box.x + 2.5f, box.y + 2.5f, Mathf.Max(8f, box.width - 5f), Mathf.Max(8f, box.height - 5f)),
                Mathf.Max(4f, radius - 2f), 5.0f, new Color(0f, 0f, 0.01f, 0.58f * k));
            float glassH = Mathf.Clamp(box.height * 0.18f, 6f, 22f);
            FillRect(p, new Rect(box.x + radius, box.y + 2f, Mathf.Max(0f, box.width - radius * 2f), glassH),
                new Color(0.70f, 0.90f, 1.00f, 0.042f * k));

            // 4) Varredura luminosa cinética elegante correndo pelo trilho superior e inferior
            float sweepU = (elapsed * 0.28f) % 1.35f;
            if (sweepU < 1.0f && box.width > 120f)
            {
                float span = Mathf.Min(160f, box.width * 0.28f);
                float usable = Mathf.Max(10f, box.width - radius * 2f - span);
                float sxTop = box.x + radius + sweepU * usable;
                float sxBot = box.x + box.width - radius - span - sweepU * usable;
                float env = Mathf.Sin(sweepU * Mathf.PI);

                p.lineCap = LineCap.Round;
                p.lineWidth = 2.2f;
                p.strokeColor = WithAlpha(accentSecondary, 0.62f * env * k);
                p.BeginPath();
                p.MoveTo(new Vector2(sxTop, box.y + 1.5f));
                p.LineTo(new Vector2(sxTop + span, box.y + 1.5f));
                p.Stroke();

                p.lineWidth = 1.8f;
                p.strokeColor = WithAlpha(accentPrimary, 0.54f * env * k);
                p.BeginPath();
                p.MoveTo(new Vector2(sxBot, box.y + box.height - 1.5f));
                p.LineTo(new Vector2(sxBot + span, box.y + box.height - 1.5f));
                p.Stroke();
            }

            // 5) Micro-estrelas de 4 pontas nos 4 cantos em sincronia com a moldura cósmica 9-slice
            float starSize = 4.4f * (0.85f + 0.15f * breath);
            Color starCol = WithAlpha(Color.Lerp(accentSecondary, Color.white, 0.45f), 0.72f * breath * k);
            DrawFourPointStar(p, new Vector2(box.x + 8f, box.y + 8f), starSize, starCol);
            DrawFourPointStar(p, new Vector2(box.x + box.width - 8f, box.y + 8f), starSize, starCol);
            DrawFourPointStar(p, new Vector2(box.x + 8f, box.y + box.height - 8f), starSize, starCol);
            DrawFourPointStar(p, new Vector2(box.x + box.width - 8f, box.y + box.height - 8f), starSize, starCol);
        }

        private static Color WithAlpha(Color c, float a)
        {
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
        }
    }
}


