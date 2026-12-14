using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Peças do kit ornamentado cósmico (moldura dupla ouro + ciano, chanfros, gemas e nebulosa).</summary>
    public enum CosmicOrnateStyle
    {
        Panel = 0,        // janela/modal: chanfro grande, brasão no topo, estrelas e nebulosa
        Card = 1,         // cartão/arte emoldurada
        Header = 2,       // faixa de cabeçalho dentro de um modal
        Bar = 3,          // barra de topo ornamentada
        Button = 4,       // botão secundário
        HeroButton = 5,   // botão heroico (pontas em flecha, energia pulsando, brilho correndo)
        DangerButton = 6, // fechar/cancelar (rubi + ouro)
        Pill = 7,         // etiqueta/pílula com pontas facetadas
        Plate = 8,        // placa de nome ornamentada (asas + gemas)
        Capsule = 9,      // cápsula de nível (fileira de gemas)
        Badge = 10        // selo pequeno
    }

    public struct CosmicOrnateState
    {
        public float Hover;
        public float Pressed;
        public float Selected;
        public float Dim;
        public float Time;
        public float Seed;
    }

    public static class CosmicOrnatePalette
    {
        public static readonly Color Gold = new Color(1f, 0.827f, 0.42f, 1f);
        public static readonly Color GoldLight = new Color(1f, 0.94f, 0.70f, 1f);
        public static readonly Color GoldDeep = new Color(0.66f, 0.44f, 0.12f, 1f);
        public static readonly Color Cyan = new Color(0.42f, 0.94f, 1f, 1f);
        public static readonly Color CyanDeep = new Color(0.08f, 0.52f, 0.74f, 1f);
        public static readonly Color Violet = new Color(0.56f, 0.36f, 1f, 1f);
        public static readonly Color Ember = new Color(1f, 0.38f, 0.26f, 1f);
        public static readonly Color Abyss = new Color(0.012f, 0.016f, 0.045f, 0.96f);

        public static Color WithA(Color c, float a) { c.a = a; return c; }
    }

    /// <summary>
    /// Gerador de malha 2D do kit ornamentado. A MESMA geometria serve uGUI (<see cref="CosmicOrnateGraphic"/>, y para cima)
    /// e UI Toolkit (<see cref="CosmicOrnateElement"/>, y para baixo). Tudo procedural: nenhuma textura, nítido em qualquer resolução.
    /// Listas reaproveitadas entre redesenhos (sem alocação por frame).
    /// </summary>
    public sealed class CosmicOrnateMesh
    {
        public readonly List<Vector2> Positions = new List<Vector2>(1024);
        public readonly List<Color32> Colors = new List<Color32>(1024);
        public readonly List<int> Indices = new List<int>(3072);

        readonly Vector2[] _base = new Vector2[8];
        readonly Vector2[] _a = new Vector2[8];
        readonly Vector2[] _b = new Vector2[8];
        readonly Vector2[] _c = new Vector2[8];
        int _n;
        Rect _r;
        bool _yUp;
        float _dim;
        float _edgeInset;
        Color _tint = Color.white;
        Vector2 _centroid;
        uint _rng = 1u;

        public void Clear()
        {
            Positions.Clear();
            Colors.Clear();
            Indices.Clear();
        }

        // ── Utilidades de espaço (topo/base independem do eixo y) ─────────────────────────
        Vector2 Up => _yUp ? Vector2.up : Vector2.down;
        float TopY => _yUp ? _r.yMax : _r.yMin;
        float BottomY => _yUp ? _r.yMin : _r.yMax;

        float TopT(float y)
        {
            float h = Mathf.Max(1f, _r.height);
            return _yUp ? Mathf.Clamp01((y - _r.yMin) / h) : Mathf.Clamp01((_r.yMax - y) / h);
        }

        /// <summary>Ponto em coordenadas normalizadas: u da esquerda (0) à direita (1), v do topo (0) à base (1).</summary>
        Vector2 P(float u, float v)
        {
            float x = _r.xMin + u * _r.width;
            float y = _yUp ? _r.yMax - v * _r.height : _r.yMin + v * _r.height;
            return new Vector2(x, y);
        }

        Color Adjust(Color c)
        {
            if (_dim > 0.001f)
            {
                float l = c.r * 0.30f + c.g * 0.59f + c.b * 0.11f;
                var grey = new Color(l * 0.86f, l * 0.92f, l * 1.06f, c.a);
                c = Color.Lerp(c, grey, _dim * 0.65f);
                c.a *= 1f - 0.22f * _dim;
            }
            return c * _tint;
        }

        int V(Vector2 p, Color c)
        {
            Positions.Add(p);
            Colors.Add(Adjust(c));
            return Positions.Count - 1;
        }

        /// <summary>Triângulo sempre no mesmo sentido (horário em tela para o UI Toolkit; o uGUI não faz culling).</summary>
        void Tri(int i0, int i1, int i2)
        {
            Vector2 a = Positions[i0], b = Positions[i1], c = Positions[i2];
            float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            Indices.Add(i0);
            if (cross < 0f) { Indices.Add(i2); Indices.Add(i1); }
            else { Indices.Add(i1); Indices.Add(i2); }
        }

        float Rand()
        {
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return (_rng & 0xFFFFFFu) / 16777216f;
        }

        static Color Lighten(Color c, float k)
        {
            k = Mathf.Clamp01(k);
            return new Color(c.r + (1f - c.r) * k, c.g + (1f - c.g) * k, c.b + (1f - c.b) * k, c.a);
        }

        static Color Darken(Color c, float k)
        {
            k = Mathf.Clamp01(k);
            return new Color(c.r * (1f - k), c.g * (1f - k), c.b * (1f - k), c.a);
        }

        // ── Primitivas ─────────────────────────────────────────────────────────────────
        Vector2 OutNormal(Vector2 a, Vector2 b)
        {
            Vector2 e = b - a;
            if (e.sqrMagnitude < 1e-8f) return Vector2.zero;
            e.Normalize();
            var n = new Vector2(e.y, -e.x);
            if (Vector2.Dot(n, (a + b) * 0.5f - _centroid) < 0f) n = -n;
            return n;
        }

        /// <summary>Contorno convexo deslocado d px (positivo = para fora, negativo = para dentro), com quina em mitra.</summary>
        void Offset(Vector2[] src, Vector2[] dst, float d)
        {
            for (int i = 0; i < _n; i++)
            {
                Vector2 p = src[i];
                Vector2 n1 = OutNormal(src[(i + _n - 1) % _n], p);
                Vector2 n2 = OutNormal(p, src[(i + 1) % _n]);
                if (n1 == Vector2.zero) n1 = n2;
                if (n2 == Vector2.zero) n2 = n1;
                Vector2 bis = n1 + n2;
                if (bis.sqrMagnitude < 1e-6f) bis = n1;
                bis.Normalize();
                float cosA = Mathf.Max(0.3f, Vector2.Dot(bis, n1));
                dst[i] = p + bis * (d / cosA);
            }
        }

        Color Grad(Color top, Color bottom, float y) => Color.Lerp(bottom, top, TopT(y));

        void Ring(float d0, float d1, Color top0, Color bot0, Color top1, Color bot1)
        {
            Offset(_base, _a, d0);
            Offset(_base, _b, d1);
            int start = Positions.Count;
            for (int i = 0; i < _n; i++)
            {
                V(_a[i], Grad(top0, bot0, _a[i].y));
                V(_b[i], Grad(top1, bot1, _b[i].y));
            }
            for (int i = 0; i < _n; i++)
            {
                int j = (i + 1) % _n;
                int a0 = start + i * 2, b0 = a0 + 1, a1 = start + j * 2, b1 = a1 + 1;
                Tri(a0, b0, b1);
                Tri(a0, b1, a1);
            }
        }

        void Ring(float d0, float d1, Color c0, Color c1) => Ring(d0, d1, c0, c0, c1, c1);

        void Fill(float d, Color top, Color bottom)
        {
            Offset(_base, _a, d);
            int center = V(_centroid, Grad(top, bottom, _centroid.y));
            int start = Positions.Count;
            for (int i = 0; i < _n; i++) V(_a[i], Grad(top, bottom, _a[i].y));
            for (int i = 0; i < _n; i++) Tri(center, start + i, start + (i + 1) % _n);
        }

        void Ellipse(Vector2 c, float rx, float ry, Color center, Color rim, int seg = 20)
        {
            if (rx < 0.5f || ry < 0.5f) return;
            int ci = V(c, center);
            int start = Positions.Count;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                V(c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry), rim);
            }
            for (int i = 0; i < seg; i++) Tri(ci, start + i, start + (i + 1) % seg);
        }

        void Flat(Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int i = V(a, col), j = V(b, col), k = V(c, col);
            Tri(i, j, k);
        }

        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int i0 = V(a, ca), i1 = V(b, cb), i2 = V(c, cc), i3 = V(d, cd);
            Tri(i0, i1, i2);
            Tri(i0, i2, i3);
        }

        void Seg(Vector2 p0, Vector2 p1, float thick, Color c0, Color c1)
        {
            Vector2 e = p1 - p0;
            if (e.sqrMagnitude < 1e-6f) return;
            e.Normalize();
            Vector2 n = new Vector2(-e.y, e.x) * (thick * 0.5f);
            Quad(p0 + n, p1 + n, p1 - n, p0 - n, c0, c1, c1, c0);
        }

        /// <summary>Losango facetado (4 faces com luz vinda do alto à esquerda).</summary>
        void Facets(Vector2 c, float rx, float ry, Color tl, Color tr, Color br, Color bl)
        {
            Vector2 up = Up * ry, right = new Vector2(rx, 0f);
            Vector2 pT = c + up, pR = c + right, pB = c - up, pL = c - right;
            Flat(c, pL, pT, tl);
            Flat(c, pT, pR, tr);
            Flat(c, pR, pB, br);
            Flat(c, pB, pL, bl);
        }

        /// <summary>Gema de ornamento: halo, losango de ouro facetado e núcleo de energia.</summary>
        void OrnateGem(Vector2 c, float size, float energy, Color accent)
        {
            Ellipse(c, size * 2.3f, size * 2.3f, CosmicOrnatePalette.WithA(accent, 0.20f + 0.22f * energy), CosmicOrnatePalette.WithA(accent, 0f), 16);
            var gl = CosmicOrnatePalette.GoldLight;
            Facets(c, size, size * 1.28f, gl, Lighten(gl, 0.45f), CosmicOrnatePalette.GoldDeep, CosmicOrnatePalette.Gold);
            Facets(c, size * 0.44f, size * 0.56f, Lighten(accent, 0.55f), Lighten(accent, 0.85f), Darken(accent, 0.25f), accent);
        }

        void Sparkle(Vector2 c, float len, float alpha)
        {
            var w = new Color(1f, 1f, 1f, alpha);
            var w0 = new Color(1f, 1f, 1f, 0f);
            Seg(c, c + new Vector2(len, 0f), 0.9f, w, w0);
            Seg(c, c - new Vector2(len, 0f), 0.9f, w, w0);
            Seg(c, c + Up * len, 0.9f, w, w0);
            Seg(c, c - Up * len, 0.9f, w, w0);
        }

        // ── Parâmetros por estilo ────────────────────────────────────────────────────────
        static bool IsPointed(CosmicOrnateStyle s) =>
            s == CosmicOrnateStyle.HeroButton || s == CosmicOrnateStyle.Pill || s == CosmicOrnateStyle.Plate || s == CosmicOrnateStyle.Capsule;

        static bool IsBig(CosmicOrnateStyle s) =>
            s == CosmicOrnateStyle.Panel || s == CosmicOrnateStyle.Card || s == CosmicOrnateStyle.Header || s == CosmicOrnateStyle.Bar;

        static float Chamfer(CosmicOrnateStyle s)
        {
            switch (s)
            {
                case CosmicOrnateStyle.Panel: return 22f;
                case CosmicOrnateStyle.Card: return 14f;
                case CosmicOrnateStyle.Bar: return 13f;
                case CosmicOrnateStyle.Header: return 10f;
                case CosmicOrnateStyle.Badge: return 7f;
                default: return 9f;
            }
        }

        static float PointDepth(CosmicOrnateStyle s)
        {
            switch (s)
            {
                case CosmicOrnateStyle.HeroButton: return 24f;
                case CosmicOrnateStyle.Plate: return 17f;
                case CosmicOrnateStyle.Pill: return 13f;
                default: return 12f;
            }
        }

        static float GlowWidth(CosmicOrnateStyle s)
        {
            switch (s)
            {
                case CosmicOrnateStyle.Panel: return 18f;
                case CosmicOrnateStyle.Card: return 12f;
                case CosmicOrnateStyle.Bar: return 10f;
                case CosmicOrnateStyle.Header: return 7f;
                case CosmicOrnateStyle.HeroButton: return 15f;
                case CosmicOrnateStyle.Plate: return 9f;
                case CosmicOrnateStyle.Button:
                case CosmicOrnateStyle.DangerButton: return 8f;
                default: return 6f;
            }
        }

        static float GoldWidth(CosmicOrnateStyle s)
        {
            switch (s)
            {
                case CosmicOrnateStyle.Panel: return 2.3f;
                case CosmicOrnateStyle.HeroButton: return 2.4f;
                case CosmicOrnateStyle.Card:
                case CosmicOrnateStyle.Bar: return 1.9f;
                case CosmicOrnateStyle.Header:
                case CosmicOrnateStyle.Button:
                case CosmicOrnateStyle.DangerButton:
                case CosmicOrnateStyle.Plate: return 1.6f;
                case CosmicOrnateStyle.Capsule: return 1.3f;
                default: return 1.4f;
            }
        }

        static float CyanInset(CosmicOrnateStyle s)
        {
            switch (s)
            {
                case CosmicOrnateStyle.Panel: return 5.5f;
                case CosmicOrnateStyle.Card:
                case CosmicOrnateStyle.Bar:
                case CosmicOrnateStyle.HeroButton: return 4.5f;
                case CosmicOrnateStyle.Plate:
                case CosmicOrnateStyle.Header:
                case CosmicOrnateStyle.Button:
                case CosmicOrnateStyle.DangerButton: return 3.6f;
                default: return 3f;
            }
        }

        void FillColors(CosmicOrnateStyle s, float sel, out Color top, out Color bottom)
        {
            switch (s)
            {
                case CosmicOrnateStyle.HeroButton:
                    top = new Color(0.05f, 0.36f, 0.56f, 0.98f); bottom = new Color(0.03f, 0.09f, 0.25f, 0.98f); break;
                case CosmicOrnateStyle.DangerButton:
                    top = new Color(0.40f, 0.09f, 0.11f, 0.97f); bottom = new Color(0.14f, 0.025f, 0.05f, 0.98f); break;
                case CosmicOrnateStyle.Button:
                    top = new Color(0.085f, 0.12f, 0.23f, 0.96f); bottom = new Color(0.025f, 0.04f, 0.09f, 0.97f); break;
                case CosmicOrnateStyle.Pill:
                case CosmicOrnateStyle.Plate:
                case CosmicOrnateStyle.Capsule:
                case CosmicOrnateStyle.Badge:
                    top = new Color(0.07f, 0.085f, 0.17f, 0.95f); bottom = new Color(0.018f, 0.025f, 0.06f, 0.96f); break;
                default:
                    top = new Color(0.050f, 0.060f, 0.150f, 0.97f); bottom = new Color(0.010f, 0.014f, 0.040f, 0.98f); break;
            }
            if (sel > 0.001f && !IsBig(s) && s != CosmicOrnateStyle.HeroButton && s != CosmicOrnateStyle.DangerButton)
            {
                top = Color.Lerp(top, new Color(0.30f, 0.21f, 0.06f, 0.97f), sel);
                bottom = Color.Lerp(bottom, new Color(0.09f, 0.055f, 0.015f, 0.98f), sel);
            }
        }

        void BuildShape(CosmicOrnateStyle s)
        {
            float x0 = _r.xMin, x1 = _r.xMax, y0 = _r.yMin, y1 = _r.yMax, w = _r.width, h = _r.height;
            _centroid = _r.center;
            if (IsPointed(s))
            {
                float d = Mathf.Min(h * 0.5f, PointDepth(s), w * 0.25f);
                float ym = (y0 + y1) * 0.5f;
                _n = 6;
                _base[0] = new Vector2(x0, ym);
                _base[1] = new Vector2(x0 + d, y0);
                _base[2] = new Vector2(x1 - d, y0);
                _base[3] = new Vector2(x1, ym);
                _base[4] = new Vector2(x1 - d, y1);
                _base[5] = new Vector2(x0 + d, y1);
                _edgeInset = d;
            }
            else
            {
                float c = Mathf.Min(Chamfer(s), Mathf.Min(w, h) * 0.3f);
                _n = 8;
                _base[0] = new Vector2(x0 + c, y0); _base[1] = new Vector2(x1 - c, y0);
                _base[2] = new Vector2(x1, y0 + c); _base[3] = new Vector2(x1, y1 - c);
                _base[4] = new Vector2(x1 - c, y1); _base[5] = new Vector2(x0 + c, y1);
                _base[6] = new Vector2(x0, y1 - c); _base[7] = new Vector2(x0, y0 + c);
                _edgeInset = c;
            }
        }

        // ── Moldura completa ─────────────────────────────────────────────────────────────
        public void Build(Rect r, CosmicOrnateStyle s, CosmicOrnateState st, bool yUp, Color tint)
        {
            Clear();
            if (r.width < 6f || r.height < 6f) return;
            _r = r;
            _yUp = yUp;
            _tint = tint;
            _dim = Mathf.Clamp01(st.Dim);
            BuildShape(s);

            float hover = Mathf.Clamp01(st.Hover), press = Mathf.Clamp01(st.Pressed), sel = Mathf.Clamp01(st.Selected);
            bool hero = s == CosmicOrnateStyle.HeroButton;
            bool danger = s == CosmicOrnateStyle.DangerButton;
            bool big = IsBig(s);
            float pulse = hero ? 0.5f + 0.5f * Mathf.Sin(st.Time * 2.4f) : 0f;
            float energy = Mathf.Clamp01(hover * 0.75f + sel * 0.55f + pulse * 0.35f + (hero ? 0.2f : 0f));

            var gold = CosmicOrnatePalette.Gold;
            var cyan = danger ? Color.Lerp(CosmicOrnatePalette.Ember, CosmicOrnatePalette.GoldLight, 0.35f) : CosmicOrnatePalette.Cyan;
            Color glowA = danger ? CosmicOrnatePalette.Ember : (hero ? CosmicOrnatePalette.Cyan : gold);
            Color glowB = hero || danger ? gold : CosmicOrnatePalette.Cyan;

            // 1) aura externa dupla (ouro largo + ciano justo)
            float gw = GlowWidth(s) * (1f + 0.45f * energy);
            Ring(0f, gw, CosmicOrnatePalette.WithA(glowA, 0.15f + 0.26f * energy), CosmicOrnatePalette.WithA(glowA, 0f));
            Ring(0f, gw * 0.42f, CosmicOrnatePalette.WithA(glowB, 0.10f + 0.24f * energy), CosmicOrnatePalette.WithA(glowB, 0f));

            // 2) vidro com gradiente vertical
            FillColors(s, sel, out var top, out var bottom);
            float lift = 0.10f * hover + (hero ? 0.10f * pulse : 0f);
            top = Lighten(top, lift);
            bottom = Lighten(bottom, lift * 0.5f);
            if (press > 0.001f) { top = Darken(top, 0.22f * press); bottom = Darken(bottom, 0.22f * press); }
            Fill(0f, top, bottom);

            // 3) nebulosa sutil
            if (big)
            {
                float w = _r.width, h = _r.height;
                Ellipse(P(0.30f, 0.40f), w * 0.26f, h * 0.30f, CosmicOrnatePalette.WithA(CosmicOrnatePalette.Violet, 0.15f), CosmicOrnatePalette.WithA(CosmicOrnatePalette.Violet, 0f), 24);
                Ellipse(P(0.72f, 0.64f), w * 0.24f, h * 0.28f, CosmicOrnatePalette.WithA(CosmicOrnatePalette.Cyan, 0.08f), CosmicOrnatePalette.WithA(CosmicOrnatePalette.Cyan, 0f), 24);
                Ellipse(P(0.55f, 0.22f), w * 0.18f, h * 0.16f, CosmicOrnatePalette.WithA(new Color(0.85f, 0.35f, 0.95f), 0.05f), new Color(0.85f, 0.35f, 0.95f, 0f), 20);
                _rng = 2166136261u ^ (uint)(Mathf.Abs(st.Seed) * 7919f + w * 13f + h * 7f);
                if (_rng == 0u) _rng = 1u;
                Stars(Mathf.Max(_edgeInset, 6f));
            }
            else if (hero || s == CosmicOrnateStyle.Button || danger)
            {
                Color core = danger ? CosmicOrnatePalette.Ember : CosmicOrnatePalette.Cyan;
                float a = (hero ? 0.20f + 0.14f * pulse : 0.07f) + 0.16f * hover;
                Ellipse(P(0.5f, 0.55f), _r.width * 0.36f, _r.height * 0.40f, CosmicOrnatePalette.WithA(core, a), CosmicOrnatePalette.WithA(core, 0f), 24);
            }

            // 4) brilho de vidro no terço de cima
            {
                float gwB0 = GoldWidth(s);
                float yT = TopY - Up.y * gwB0;
                float bandH = Mathf.Min(_r.height * 0.42f, 40f);
                float xl = _r.xMin + _edgeInset, xr = _r.xMax - _edgeInset;
                if (xr - xl > 4f)
                {
                    var s0 = new Color(1f, 1f, 1f, 0.06f + 0.05f * hover);
                    var s1 = new Color(1f, 1f, 1f, 0f);
                    Quad(new Vector2(xl, yT), new Vector2(xr, yT), new Vector2(xr, yT - Up.y * bandH), new Vector2(xl, yT - Up.y * bandH), s0, s0, s1, s1);
                }
            }

            // 5) borda dupla: ouro metálico + filete escuro + ciano interno com brilho
            float gwB = GoldWidth(s);
            Color gTop = Color.Lerp(CosmicOrnatePalette.GoldLight, Color.white, 0.30f * energy);
            Color gBot = Lighten(CosmicOrnatePalette.GoldDeep, 0.25f * energy);
            Ring(0f, -gwB, gTop, gBot, gTop, gBot);
            var dark = new Color(0.01f, 0.012f, 0.03f, 0.85f);
            Ring(-gwB, -(gwB + 1.1f), dark, dark);
            float ci = CyanInset(s);
            float cw = s == CosmicOrnateStyle.Panel ? 1.25f : 1f;
            var cy = CosmicOrnatePalette.WithA(cyan, Mathf.Clamp01(0.52f + 0.40f * energy));
            Ring(-ci, -(ci + cw), cy, cy);
            Ring(-(ci + cw), -(ci + cw + 3.5f), CosmicOrnatePalette.WithA(cyan, 0.16f + 0.14f * energy), CosmicOrnatePalette.WithA(cyan, 0f));

            // 6) ornamentos
            if (_n == 8) OctagonOrnaments(s, gwB, energy, cyan);
            else PointedOrnaments(s, gwB, ci, energy, cyan);

            // 7) energia correndo nas bordas do botão heroico
            if (hero)
            {
                float xl = _r.xMin + _edgeInset, xr = _r.xMax - _edgeInset;
                float ph = Mathf.Repeat(st.Time * 0.42f, 1f);
                Sweep(Mathf.Lerp(xl, xr, ph), TopY - Up.y * (gwB * 0.5f), xl, xr);
                Sweep(Mathf.Lerp(xr, xl, ph), BottomY + Up.y * (gwB * 0.5f), xl, xr);
            }
        }

        void Sweep(float x, float y, float xl, float xr)
        {
            float half = Mathf.Min(54f, (xr - xl) * 0.2f);
            float a = Mathf.Max(xl, x - half), b = Mathf.Min(xr, x + half);
            if (b - a < 2f) return;
            var c0 = new Color(1f, 0.96f, 0.80f, 0f);
            var c1 = new Color(1f, 0.98f, 0.88f, 0.95f);
            float m = Mathf.Clamp(x, a, b);
            Seg(new Vector2(a, y), new Vector2(m, y), 2.4f, c0, c1);
            Seg(new Vector2(m, y), new Vector2(b, y), 2.4f, c1, c0);
        }

        void Stars(float inset)
        {
            float w = _r.width - inset * 2f, h = _r.height - inset * 2f;
            if (w < 6f || h < 6f) return;
            int count = Mathf.Clamp(Mathf.RoundToInt(w * h / 6500f), 5, 80);
            for (int i = 0; i < count; i++)
            {
                float x = _r.xMin + inset + Rand() * w;
                float y = _r.yMin + inset + Rand() * h;
                float rr = Rand();
                float sz = 0.55f + 1.35f * rr * rr;
                float a = 0.16f + 0.55f * Rand();
                float pick = Rand();
                Color c = pick < 0.22f ? CosmicOrnatePalette.Cyan : (pick < 0.36f ? CosmicOrnatePalette.GoldLight : Color.white);
                c.a = a;
                var p = new Vector2(x, y);
                Facets(p, sz, sz, c, c, c, c);
                if (sz > 1.55f) Sparkle(p, sz * 3.2f, a * 0.55f);
            }
        }

        void OctagonOrnaments(CosmicOrnateStyle s, float gwB, float energy, Color cyan)
        {
            float gem, len;
            switch (s)
            {
                case CosmicOrnateStyle.Panel: gem = 5.6f; len = 44f; break;
                case CosmicOrnateStyle.Card: gem = 4.4f; len = 28f; break;
                case CosmicOrnateStyle.Bar: gem = 4.0f; len = 26f; break;
                case CosmicOrnateStyle.Header: gem = 3.4f; len = 20f; break;
                case CosmicOrnateStyle.Badge: gem = 2.2f; len = 0f; break;
                default: gem = 2.6f; len = 0f; break;
            }
            var gl = CosmicOrnatePalette.GoldLight;
            var g0 = CosmicOrnatePalette.WithA(gl, 0.95f);
            var g1 = CosmicOrnatePalette.WithA(CosmicOrnatePalette.Gold, 0f);
            for (int k = 0; k < 4; k++)
            {
                Vector2 a0 = _base[(k * 2 + 7) & 7], a1 = _base[(k * 2) & 7];
                Vector2 mid = (a0 + a1) * 0.5f;
                Vector2 inward = (_centroid - mid).normalized;
                if (len > 0f)
                {
                    // canto blindado: chanfro reforçado + cantoneiras de ouro que esmaecem ao longo das bordas
                    Seg(a0 + inward * (gwB * 0.6f), a1 + inward * (gwB * 0.6f), gwB + 2.4f, g0, g0);
                    Vector2 next1 = _base[(k * 2 + 1) & 7], prev0 = _base[(k * 2 + 6) & 7];
                    Vector2 e1 = (next1 - a1).normalized, e0 = (prev0 - a0).normalized;
                    Vector2 n1 = -OutNormal(a1, next1), n0 = -OutNormal(prev0, a0);
                    float l1 = Mathf.Min(len, Vector2.Distance(a1, next1) * 0.3f);
                    float l0 = Mathf.Min(len, Vector2.Distance(a0, prev0) * 0.3f);
                    Seg(a1 + n1 * 1.2f, a1 + n1 * 1.2f + e1 * l1, 2.6f, g0, g1);
                    Seg(a0 + n0 * 1.2f, a0 + n0 * 1.2f + e0 * l0, 2.6f, g0, g1);
                    // filete ciano paralelo por dentro
                    var c0 = CosmicOrnatePalette.WithA(cyan, 0.55f + 0.3f * energy);
                    var c1 = CosmicOrnatePalette.WithA(cyan, 0f);
                    Seg(a1 + n1 * 7.5f, a1 + n1 * 7.5f + e1 * l1 * 0.7f, 1f, c0, c1);
                    Seg(a0 + n0 * 7.5f, a0 + n0 * 7.5f + e0 * l0 * 0.7f, 1f, c0, c1);
                }
                OrnateGem(mid + inward * (gwB * 0.5f), gem, energy, cyan);
            }

            if (s == CosmicOrnateStyle.Panel || s == CosmicOrnateStyle.Card)
            {
                Crest(TopY, _r.width > 420f ? 54f : 34f, 9f, energy, cyan);
                Crest(BottomY, _r.width > 420f ? 30f : 20f, 6f, energy, cyan);
            }
            if (s == CosmicOrnateStyle.Panel || s == CosmicOrnateStyle.Bar || s == CosmicOrnateStyle.Header)
            {
                float ym = _r.center.y;
                float sg = s == CosmicOrnateStyle.Panel ? 3.4f : 2.6f;
                OrnateGem(new Vector2(_r.xMin + gwB * 0.5f, ym), sg, energy, cyan);
                OrnateGem(new Vector2(_r.xMax - gwB * 0.5f, ym), sg, energy, cyan);
            }
        }

        /// <summary>Brasão trapezoidal de ouro no meio da borda (topo/base) com gema de energia.</summary>
        void Crest(float edgeY, float halfW, float depth, float energy, Color cyan)
        {
            float cx = _r.center.x;
            float inSign = Mathf.Approximately(edgeY, TopY) ? -Up.y : Up.y;
            float yIn = edgeY + inSign * depth;
            halfW = Mathf.Min(halfW, _r.width * 0.2f);
            var gl = CosmicOrnatePalette.GoldLight;
            var gd = CosmicOrnatePalette.GoldDeep;
            Quad(new Vector2(cx - halfW, edgeY), new Vector2(cx + halfW, edgeY),
                new Vector2(cx + halfW * 0.72f, yIn), new Vector2(cx - halfW * 0.72f, yIn), gl, gl, gd, gd);
            var dk = new Color(0.02f, 0.025f, 0.06f, 0.95f);
            float yIn2 = edgeY + inSign * (depth - 2.2f);
            float e2 = edgeY + inSign * 2.2f;
            Quad(new Vector2(cx - halfW * 0.80f, e2), new Vector2(cx + halfW * 0.80f, e2),
                new Vector2(cx + halfW * 0.62f, yIn2), new Vector2(cx - halfW * 0.62f, yIn2), dk, dk, dk, dk);
            var c0 = CosmicOrnatePalette.WithA(cyan, 0.75f);
            var c1 = CosmicOrnatePalette.WithA(cyan, 0f);
            float ym = (e2 + yIn2) * 0.5f;
            Seg(new Vector2(cx, ym), new Vector2(cx - halfW * 0.6f, ym), 1f, c0, c1);
            Seg(new Vector2(cx, ym), new Vector2(cx + halfW * 0.6f, ym), 1f, c0, c1);
            OrnateGem(new Vector2(cx, edgeY + inSign * depth * 0.5f), depth * 0.42f, energy, cyan);
        }

        void PointedOrnaments(CosmicOrnateStyle s, float gwB, float ci, float energy, Color cyan)
        {
            float gem;
            switch (s)
            {
                case CosmicOrnateStyle.HeroButton: gem = 5.2f; break;
                case CosmicOrnateStyle.Plate: gem = 4.4f; break;
                case CosmicOrnateStyle.Pill: gem = 3.4f; break;
                default: gem = 3.1f; break;
            }
            Vector2 tipL = _base[0], tipR = _base[3];
            OrnateGem(tipL, gem, energy, cyan);
            OrnateGem(tipR, gem, energy, cyan);

            if (s == CosmicOrnateStyle.HeroButton || s == CosmicOrnateStyle.Plate)
            {
                // asas: filete de ouro e gema solta além de cada ponta
                var g0 = CosmicOrnatePalette.WithA(CosmicOrnatePalette.GoldLight, 0.9f);
                var g1 = CosmicOrnatePalette.WithA(CosmicOrnatePalette.Gold, 0f);
                float wing = s == CosmicOrnateStyle.HeroButton ? 18f : 11f;
                Seg(tipL - new Vector2(gem * 1.2f, 0f), tipL - new Vector2(gem * 1.2f + wing, 0f), 1.6f, g0, g1);
                Seg(tipR + new Vector2(gem * 1.2f, 0f), tipR + new Vector2(gem * 1.2f + wing, 0f), 1.6f, g0, g1);
                OrnateGem(tipL - new Vector2(gem * 1.2f + wing * 0.55f, 0f), gem * 0.42f, energy, cyan);
                OrnateGem(tipR + new Vector2(gem * 1.2f + wing * 0.55f, 0f), gem * 0.42f, energy, cyan);

                // chevrons internos (ciano) acompanhando as pontas
                Offset(_base, _c, -(ci + 5f));
                var c0 = CosmicOrnatePalette.WithA(cyan, 0.42f + 0.35f * energy);
                Seg(_c[1], _c[0], 1f, CosmicOrnatePalette.WithA(cyan, 0f), c0);
                Seg(_c[0], _c[5], 1f, c0, CosmicOrnatePalette.WithA(cyan, 0f));
                Seg(_c[2], _c[3], 1f, CosmicOrnatePalette.WithA(cyan, 0f), c0);
                Seg(_c[3], _c[4], 1f, c0, CosmicOrnatePalette.WithA(cyan, 0f));
            }

            if (s == CosmicOrnateStyle.Plate || s == CosmicOrnateStyle.HeroButton)
            {
                float cx = _r.center.x;
                OrnateGem(new Vector2(cx, TopY - Up.y * (gwB * 0.5f)), gem * 0.55f, energy, cyan);
                OrnateGem(new Vector2(cx, BottomY + Up.y * (gwB * 0.5f)), gem * 0.45f, energy, cyan);
            }
        }

        // ── Gema de nível (losango) ─────────────────────────────────────────────────────
        /// <summary>Gema de nível: cheia = ouro facetado com núcleo ciano, halo e cintilação; vazia = engaste escuro com contorno.</summary>
        public void BuildGem(Rect r, bool filled, float dim, bool yUp, Color tint)
        {
            Clear();
            if (r.width < 3f || r.height < 3f) return;
            _r = r;
            _yUp = yUp;
            _tint = tint;
            _dim = Mathf.Clamp01(dim);
            _centroid = r.center;
            Vector2 c = r.center;
            float rx = r.width * 0.5f, ry = r.height * 0.5f;
            _n = 4;
            _base[0] = c + Up * ry;
            _base[1] = c + new Vector2(rx, 0f);
            _base[2] = c - Up * ry;
            _base[3] = c - new Vector2(rx, 0f);
            var gold = CosmicOrnatePalette.Gold;
            var cyan = CosmicOrnatePalette.Cyan;
            if (filled)
            {
                Ellipse(c, rx * 2.0f, ry * 1.6f, CosmicOrnatePalette.WithA(gold, 0.30f), CosmicOrnatePalette.WithA(gold, 0f), 18);
                Ellipse(c, rx * 1.25f, ry * 1.05f, CosmicOrnatePalette.WithA(cyan, 0.18f), CosmicOrnatePalette.WithA(cyan, 0f), 14);
                Ring(0f, 1.1f, CosmicOrnatePalette.WithA(CosmicOrnatePalette.GoldDeep, 0.95f), CosmicOrnatePalette.WithA(CosmicOrnatePalette.GoldDeep, 0.3f));
                var gl = CosmicOrnatePalette.GoldLight;
                Facets(c, rx, ry, gl, Lighten(gl, 0.5f), CosmicOrnatePalette.GoldDeep, gold);
                Facets(c, rx * 0.46f, ry * 0.46f, Lighten(cyan, 0.55f), Lighten(cyan, 0.85f), CosmicOrnatePalette.CyanDeep, cyan);
                Sparkle(c + new Vector2(-rx * 0.30f, 0f) + Up * (ry * 0.34f), Mathf.Max(1.6f, rx * 0.42f), 0.9f);
            }
            else
            {
                Fill(0f, new Color(0.06f, 0.07f, 0.14f, 0.92f), new Color(0.015f, 0.02f, 0.05f, 0.95f));
                var gd = CosmicOrnatePalette.WithA(Color.Lerp(CosmicOrnatePalette.GoldDeep, gold, 0.55f), 0.90f);
                Ring(0f, -1.2f, gd, gd);
                if (rx > 3.5f && ry > 3.5f)
                {
                    var cyA = CosmicOrnatePalette.WithA(cyan, 0.38f);
                    Ring(-2.3f, -3.1f, cyA, cyA);
                }
            }
        }
    }
}
