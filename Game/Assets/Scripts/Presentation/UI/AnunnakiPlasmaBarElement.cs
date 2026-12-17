using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Barra de Plasma Cristalino Anunnaki 100% UI Toolkit (<see cref="Painter2D"/>):
    /// - Substitui barras retangulares chapadas e dispensa Canvas uGUI / MaterialPropertyBlock.
    /// - Desenha cavidade obsidiana chanfrada, segmentos de cristal inclinados, fluxo de plasma vivo,
    ///   menisco incandescente na ponta, rastro de dano recente (<c>GhostFill</c> dourado-âmbar decaindo suavemente)
    ///   e pulso dourado de sobrecarga (Merkaba [3] / IA Regen [5]).
    /// - Também suporta modo Cabo de Guerra (Supremacia Orbital: Frota ANU à esquerda vs Arconte à direita).
    /// </summary>
    public sealed class AnunnakiPlasmaBarElement : VisualElement
    {
        private Color _baseColor;
        private Color _accentColor;
        private Color _ghostColor = new Color(1.00f, 0.78f, 0.25f, 0.92f);
        private Color _backColor = new Color(0.035f, 0.055f, 0.11f, 0.94f);
        private Color _hostileColor = new Color(0.92f, 0.20f, 0.34f, 0.88f);

        private float _fill = 1f;
        private float _ghost = 1f;
        private float _overcharge;
        private float _phase;
        private float _ghostDecaySpeed = 0.52f;
        private int _segments;
        private float _slantPx = 4.5f;
        private bool _tugOfWarMode;
        private float _lastPaintedPhase = -10f;

        public float Fill01 => _fill;
        public float GhostFill01 => _ghost;
        public float Overcharge01 => _overcharge;

        public AnunnakiPlasmaBarElement(Color baseColor, Color accentColor, int segments = 12, float slantPx = 4.5f)
        {
            _baseColor = baseColor;
            _accentColor = accentColor;
            _segments = segments;
            _slantPx = slantPx;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.right = 0;
            style.top = 0;
            style.bottom = 0;
            generateVisualContent += OnGenerateVisualContent;
        }

        public void SetTugOfWarMode(Color alliedBase, Color alliedAccent, Color hostileBase)
        {
            _tugOfWarMode = true;
            _baseColor = alliedBase;
            _accentColor = alliedAccent;
            _hostileColor = hostileBase;
            _segments = 0;
            MarkDirtyRepaint();
        }

        public void SetGhostColor(Color ghostCol, float decaySpeed = 0.52f)
        {
            _ghostColor = ghostCol;
            _ghostDecaySpeed = Mathf.Max(0.05f, decaySpeed);
        }

        public void SnapValue(float fill01)
        {
            float clamped = Mathf.Clamp01(fill01);
            _fill = clamped;
            _ghost = clamped;
            MarkDirtyRepaint();
        }

        public void SetValue(float fill01, float dt, float overcharge01 = 0f)
        {
            float clamped = Mathf.Clamp01(fill01);
            float oc = Mathf.Clamp01(overcharge01);
            bool changed = Mathf.Abs(clamped - _fill) > 0.001f || Mathf.Abs(oc - _overcharge) > 0.01f;

            _fill = clamped;
            _overcharge = oc;

            if (_tugOfWarMode)
            {
                _ghost = _fill;
            }
            else
            {
                float nextGhost = Mathf.Max(_fill, Mathf.MoveTowards(_ghost, _fill, _ghostDecaySpeed * Mathf.Max(0f, dt)));
                if (Mathf.Abs(nextGhost - _ghost) > 0.0008f) changed = true;
                _ghost = nextGhost;
            }

            _phase += Mathf.Max(0f, dt) * (1.8f + _overcharge * 3.8f);
            // Redesenha a ~30Hz para fluxo suave de plasma ou imediatamente quando valor/ghost/sobrecarga muda
            if (changed || (_phase - _lastPaintedPhase) >= 0.06f)
            {
                _lastPaintedPhase = _phase;
                MarkDirtyRepaint();
            }
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w < 4f || h < 2f) return;

            var p = mgc.painter2D;
            float slant = Mathf.Min(_slantPx, w * 0.12f);

            // 1. Cavidade obsidiana de fundo
            FillRect(p, 0f, 0f, w, h, _backColor);

            if (_tugOfWarMode)
            {
                DrawTugOfWar(p, w, h, slant);
                return;
            }

            // 2. Rastro de dano recente (GhostFill dourado-âmbar)
            if (_ghost > _fill + 0.004f)
            {
                float gx0 = _fill * w;
                float gx1 = _ghost * w;
                FillSlantedQuad(p, gx0, gx1, h, slant, _ghostColor);
            }

            // 3. Corpo de plasma ativo chanfrado
            if (_fill > 0.003f)
            {
                float fx = _fill * w;
                float wave = 0.5f + 0.5f * Mathf.Sin(_phase * 1.4f);
                Color bodyCol = Color.Lerp(_baseColor, _accentColor, 0.18f + wave * 0.18f);

                if (_overcharge > 0.01f)
                {
                    float pulse = 0.55f + 0.45f * Mathf.Sin(_phase * 3.4f);
                    bodyCol = Color.Lerp(bodyCol, new Color(1.00f, 0.84f, 0.30f, 0.96f), _overcharge * pulse * 0.65f);
                }

                FillSlantedQuad(p, 0f, fx, h, slant, new Color(bodyCol.r, bodyCol.g, bodyCol.b, 0.72f));

                // Núcleo horizontal brilhante (faixa superior/central de plasma)
                float coreY0 = h * 0.16f;
                float coreY1 = h * 0.54f;
                Color coreCol = Color.Lerp(_accentColor, Color.white, 0.25f + _overcharge * 0.35f);
                FillSlantedBand(p, 0f, fx, coreY0, coreY1, h, slant, new Color(coreCol.r, coreCol.g, coreCol.b, 0.34f + wave * 0.12f));

                // Onda deslizante interna de energia
                float sheenNorm = Mathf.Repeat(_phase * 0.24f, 1.35f) - 0.18f;
                float sheenX0 = Mathf.Clamp(sheenNorm * w, 0f, fx);
                float sheenX1 = Mathf.Clamp((sheenNorm + 0.16f) * w, 0f, fx);
                if (sheenX1 - sheenX0 > 2f)
                    FillSlantedQuad(p, sheenX0, sheenX1, h, slant, new Color(coreCol.r, coreCol.g, coreCol.b, 0.22f));

                // Menisco incandescente na ponta exata da barra
                float tipW = Mathf.Min(4.5f, fx);
                FillSlantedQuad(p, fx - tipW, fx, h, slant, new Color(1.00f, 0.97f, 0.86f, 0.82f));
            }

            // 4. Divisórias sutis de segmentos de cristal Anunnaki
            if (_segments > 1 && w > _segments * 4f)
            {
                p.strokeColor = new Color(0.01f, 0.02f, 0.05f, 0.58f);
                p.lineWidth = 1.2f;
                float step = w / _segments;
                p.BeginPath();
                for (int i = 1; i < _segments; i++)
                {
                    float x = i * step;
                    p.MoveTo(new Vector2(x + slant * 0.5f, 0f));
                    p.LineTo(new Vector2(x - slant * 0.5f, h));
                }
                p.Stroke();
            }

            // 5. Filete especular superior fino
            FillRect(p, 0f, 0f, w, 1.2f, new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.26f + _overcharge * 0.30f));
        }

        private void DrawTugOfWar(Painter2D p, float w, float h, float slant)
        {
            float splitX = Mathf.Clamp(_fill, 0.02f, 0.98f) * w;

            // Lado esquerdo: Frota Aliada ANU (Ciano / Ouro)
            FillSlantedQuad(p, 0f, splitX, h, slant, new Color(_baseColor.r, _baseColor.g, _baseColor.b, 0.78f));
            FillSlantedBand(p, 0f, splitX, h * 0.15f, h * 0.52f, h, slant, new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.34f));

            // Lado direito: Frota Hostil Arconte (Carmesim / Violeta)
            FillSlantedQuad(p, splitX, w, h, slant, new Color(_hostileColor.r, _hostileColor.g, _hostileColor.b, 0.72f));

            // Linha incandescente na frente de batalha
            float pulse = 0.72f + 0.28f * Mathf.Sin(_phase * 2.8f);
            p.strokeColor = new Color(1.00f, 0.95f, 0.72f, pulse);
            p.lineWidth = 2.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(Mathf.Clamp(splitX + slant * 0.5f, 0f, w), 0f));
            p.LineTo(new Vector2(Mathf.Clamp(splitX - slant * 0.5f, 0f, w), h));
            p.Stroke();
        }

        private static void FillRect(Painter2D p, float x, float y, float w, float h, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
        }

        private static void FillSlantedQuad(Painter2D p, float x0, float x1, float h, float slant, Color col)
        {
            float halfS = slant * 0.5f;
            float leftTop = x0 <= 0.5f ? 0f : x0 + halfS;
            float leftBot = x0 <= 0.5f ? 0f : x0 - halfS;
            float rightTop = x1 + halfS;
            float rightBot = x1 - halfS;
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(new Vector2(leftTop, 0f));
            p.LineTo(new Vector2(rightTop, 0f));
            p.LineTo(new Vector2(rightBot, h));
            p.LineTo(new Vector2(leftBot, h));
            p.ClosePath();
            p.Fill();
        }

        private static void FillSlantedBand(Painter2D p, float x0, float x1, float y0, float y1, float h, float slant, Color col)
        {
            float t0 = (0.5f - y0 / Math.Max(1f, h)) * slant;
            float t1 = (0.5f - y1 / Math.Max(1f, h)) * slant;
            float l0 = x0 <= 0.5f ? 0f : x0 + t0;
            float l1 = x0 <= 0.5f ? 0f : x0 + t1;
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(new Vector2(l0, y0));
            p.LineTo(new Vector2(x1 + t0, y0));
            p.LineTo(new Vector2(x1 + t1, y1));
            p.LineTo(new Vector2(l1, y1));
            p.ClosePath();
            p.Fill();
        }
    }
}
