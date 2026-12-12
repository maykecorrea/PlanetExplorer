using System;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Medalhão vetorial AAA (Unity 6 UI Toolkit + Painter2D, zero alocação por frame) que desenha
    /// em tempo real a Geometria Sagrada específica de cada campo / habilidade espacial da Nave-Mãe:
    /// - Campo de Escudo ([3]): Cubo de Metatron + Estrela Merkaba de 6 pontas + anel Aegis girando (Ciano & Ouro);
    /// - Campo de Cura ([5]): Semente da Vida (7 círculos entrelaçados) + Flor de Lótus pulsante (Esmeralda & Ouro);
    /// - Demais habilidades: sigilos geométricos cósmicos dedicados (Laser Dual, Salva Tri-Estrela,
    ///   Turbina Solar, Espiral de Dobra e Núcleo Hexagonal de Mina).
    /// </summary>
    public sealed class SacredFieldSigilBadgeElement : VisualElement
    {
        private MothershipSkillId _skillId = MothershipSkillId.ForceFieldOvercharge;
        private CosmicSandPalette _palette = CosmicSandPalette.CelestialCyan;
        private float _animTime;
        private float _charge01;
        private bool _isReady;
        private IVisualElementScheduledItem _repaintSchedule;

        public MothershipSkillId CurrentSkillId => _skillId;

        public SacredFieldSigilBadgeElement()
        {
            name = "SpaceSacredSigilBadge";
            pickingMode = PickingMode.Ignore;
            AddToClassList("cosmic-sand-sigil-badge");
            generateVisualContent += OnGenerateVisualContent;

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (!Application.isPlaying) return;
                _repaintSchedule?.Pause();
                _repaintSchedule = schedule.Execute(() =>
                {
                    _animTime += 0.016f;
                    MarkDirtyRepaint();
                }).Every(16);
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                _repaintSchedule?.Pause();
                _repaintSchedule = null;
            });
        }

        public void SetSigilState(MothershipSkillId skillId, CosmicSandPalette palette, float charge01, bool isReady, float dt)
        {
            _skillId = skillId;
            _palette = palette;
            _charge01 = Mathf.Clamp01(charge01);
            _isReady = isReady;
            if (!Application.isPlaying)
                _animTime += Mathf.Clamp(dt, 0.004f, 0.05f);
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (r.width < 12f || r.height < 12f) return;

            var p = ctx.painter2D;
            Vector2 c = r.center;
            float radius = Mathf.Min(r.width, r.height) * 0.46f;
            float spin = _animTime * (_isReady ? 0.95f : 0.48f);

            Color primary = _isReady ? _palette.ReadyBloom : _palette.BrightSand;
            Color mid = _palette.MidSand;
            Color gold = new Color(1.00f, 0.85f, 0.42f, 0.94f);

            // 1. Fundo abissal circular com aura interna suave
            p.fillColor = new Color(0.02f, 0.04f, 0.11f, 0.94f);
            p.BeginPath();
            p.Arc(c, radius, 0f, 360f);
            p.ClosePath();
            p.Fill();

            p.fillColor = new Color(mid.r, mid.g, mid.b, _isReady ? 0.24f : 0.13f);
            p.BeginPath();
            p.Arc(c, radius * 0.80f, 0f, 360f);
            p.ClosePath();
            p.Fill();

            // 2. Anel externo de progresso da recarga + contorno astrolábio
            p.lineWidth = 1.4f;
            p.strokeColor = new Color(gold.r, gold.g, gold.b, 0.48f);
            p.BeginPath();
            p.Arc(c, radius, 0f, 360f);
            p.Stroke();

            p.lineWidth = 2.1f;
            p.strokeColor = new Color(primary.r, primary.g, primary.b, 0.95f);
            p.BeginPath();
            p.Arc(c, radius - 1.5f, -90f, -90f + 360f * Mathf.Max(0.04f, _charge01));
            p.Stroke();

            // 4 pontos cardeais diamante no anel externo
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f * Mathf.Deg2Rad;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                p.fillColor = gold;
                p.BeginPath();
                p.Arc(pt, 1.8f, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            // 3. Geometria Sagrada específica da habilidade
            switch (_skillId)
            {
                case MothershipSkillId.ForceFieldOvercharge:
                    PaintMetatronMerkabaShieldSigil(p, c, radius * 0.72f, spin, primary, gold);
                    break;
                case MothershipSkillId.RegenAiPulse:
                    PaintFlowerOfLifeHealingSigil(p, c, radius * 0.72f, spin, primary, gold);
                    break;
                case MothershipSkillId.QuantumWarp:
                    PaintWormholeSpiralSigil(p, c, radius * 0.70f, spin, primary, gold);
                    break;
                case MothershipSkillId.CosmicMine:
                    PaintSacredHexMineSigil(p, c, radius * 0.68f, spin, primary, gold);
                    break;
                default:
                    PaintCosmicAstrolabeSigil(p, c, radius * 0.70f, spin, primary, gold);
                    break;
            }
        }

        private static void PaintMetatronMerkabaShieldSigil(Painter2D p, Vector2 c, float r, float spin, Color cyan, Color gold)
        {
            // Círculo interno inscrito
            p.lineWidth = 1.0f;
            p.strokeColor = new Color(cyan.r, cyan.g, cyan.b, 0.55f);
            p.BeginPath();
            p.Arc(c, r * 0.96f, 0f, 360f);
            p.Stroke();

            // Hexagrama Merkaba (2 triângulos equiláteros entrelaçados contra-rotativos)
            StrokeRegularPolygon(p, c, r * 0.92f, 3, -Mathf.PI * 0.5f + spin, 1.35f, new Color(cyan.r, cyan.g, cyan.b, 0.96f));
            StrokeRegularPolygon(p, c, r * 0.92f, 3, Mathf.PI * 0.5f + spin, 1.25f, new Color(gold.r, gold.g, gold.b, 0.90f));

            // Hexágono interno de Metatron + núcleo cristalino
            StrokeRegularPolygon(p, c, r * 0.48f, 6, spin * -0.8f, 1.0f, new Color(gold.r, gold.g, gold.b, 0.75f));

            p.fillColor = Color.white;
            p.BeginPath();
            p.Arc(c, 2.2f, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        private static void PaintFlowerOfLifeHealingSigil(Painter2D p, Vector2 c, float r, float spin, Color emerald, Color gold)
        {
            float pulse = 1.0f + Mathf.Sin(spin * 2.4f) * 0.05f;
            float petalR = r * 0.44f * pulse;

            // Semente da Vida: 1 círculo central + 6 círculos periféricos perfeitamente entrelaçados
            p.lineWidth = 1.15f;
            p.strokeColor = new Color(emerald.r, emerald.g, emerald.b, 0.92f);
            p.BeginPath();
            p.Arc(c, petalR, 0f, 360f);
            p.Stroke();

            for (int k = 0; k < 6; k++)
            {
                float a = spin * 0.55f + k * (Mathf.PI / 3f);
                Vector2 pc = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * petalR;
                p.strokeColor = (k % 2 == 0)
                    ? new Color(emerald.r, emerald.g, emerald.b, 0.86f)
                    : new Color(gold.r, gold.g, gold.b, 0.80f);
                p.lineWidth = 1.05f;
                p.BeginPath();
                p.Arc(pc, petalR, 0f, 360f);
                p.Stroke();
            }

            // Núcleo solar dourado de restauração
            p.fillColor = new Color(gold.r, gold.g, gold.b, 0.96f);
            p.BeginPath();
            p.Arc(c, 2.5f, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        private static void PaintWormholeSpiralSigil(Painter2D p, Vector2 c, float r, float spin, Color accent, Color gold)
        {
            p.lineWidth = 1.3f;
            p.strokeColor = accent;
            for (int arm = 0; arm < 3; arm++)
            {
                float baseAng = spin * 1.4f + arm * (Mathf.PI * 2f / 3f);
                p.BeginPath();
                for (int i = 0; i <= 14; i++)
                {
                    float u = i / 14f;
                    float ang = baseAng + u * 2.6f;
                    float rad = r * (0.14f + 0.82f * u);
                    Vector2 pt = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                    if (i == 0) p.MoveTo(pt);
                    else p.LineTo(pt);
                }
                p.Stroke();
            }

            p.fillColor = gold;
            p.BeginPath();
            p.Arc(c, 2.6f, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        private static void PaintSacredHexMineSigil(Painter2D p, Vector2 c, float r, float spin, Color accent, Color gold)
        {
            StrokeRegularPolygon(p, c, r * 0.86f, 6, spin * 0.7f, 1.3f, accent);
            StrokeRegularPolygon(p, c, r * 0.48f, 4, -spin * 1.1f, 1.15f, gold);
            p.fillColor = accent;
            p.BeginPath();
            p.Arc(c, 2.4f, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        private static void PaintCosmicAstrolabeSigil(Painter2D p, Vector2 c, float r, float spin, Color accent, Color gold)
        {
            StrokeRegularPolygon(p, c, r * 0.88f, 4, spin, 1.3f, accent);
            StrokeRegularPolygon(p, c, r * 0.88f, 4, spin + Mathf.PI * 0.25f, 1.1f, gold);
            p.lineWidth = 1.0f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.65f);
            p.BeginPath();
            p.Arc(c, r * 0.42f, 0f, 360f);
            p.Stroke();
            p.fillColor = Color.white;
            p.BeginPath();
            p.Arc(c, 2.0f, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        private static void StrokeRegularPolygon(Painter2D p, Vector2 c, float r, int sides, float angleOffset, float width, Color color)
        {
            p.lineWidth = width;
            p.strokeColor = color;
            p.BeginPath();
            for (int i = 0; i <= sides; i++)
            {
                float a = angleOffset + (i % sides) * (Mathf.PI * 2f / sides);
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.ClosePath();
            p.Stroke();
        }
    }
}
