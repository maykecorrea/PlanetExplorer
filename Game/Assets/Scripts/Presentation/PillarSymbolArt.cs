using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Arte dos 4 símbolos dos Pilares. Usa as PNG da feat/hud-art quando existirem:
    /// Resources/Textures/UI/Puzzle/icon_pillar_{arc_c,diamond_prism,destiny_arrow,jagged_c}.png (glifo ciano em emblema dourado, 256²)
    /// e *_glyph.png (só o glifo branco, para tingir). Sem elas, desenha o glifo por código (geometria simples, branco em alfa).
    /// </summary>
    public static class PillarSymbolArt
    {
        private static readonly Texture2D[] Icons = new Texture2D[4];
        private static readonly Texture2D[] Glyphs = new Texture2D[4];
        private static readonly bool[] IconTried = new bool[4];
        private static readonly bool[] GlyphTried = new bool[4];
        private static readonly Texture2D[] Procedural = new Texture2D[4];

        /// <summary>Ícone completo do modal; null se a arte ainda não existe (o modal usa o glifo procedural + moldura).</summary>
        public static Texture2D Icon(CavernPillarSymbol s)
        {
            int i = (int)s;
            if (!IconTried[i]) { IconTried[i] = true; Icons[i] = Resources.Load<Texture2D>(KharDunPillarPuzzleData.SymbolIconResourcePath(s)); }
            return Icons[i];
        }

        public static bool HasIconArt(CavernPillarSymbol s) => Icon(s) != null;

        /// <summary>Glifo branco para tingir: a arte *_glyph se existir, senão o desenho procedural.</summary>
        public static Texture2D Glyph(CavernPillarSymbol s)
        {
            int i = (int)s;
            if (!GlyphTried[i]) { GlyphTried[i] = true; Glyphs[i] = Resources.Load<Texture2D>(KharDunPillarPuzzleData.SymbolGlyphResourcePath(s)); }
            return Glyphs[i] != null ? Glyphs[i] : ProceduralGlyph(s);
        }

        /// <summary>Glifo desenhado por código (RGB = A = máscara, serve no aditivo e no uGUI).</summary>
        public static Texture2D ProceduralGlyph(CavernPillarSymbol s)
        {
            int i = (int)s;
            if (Procedural[i] != null) return Procedural[i];
            const int n = 128;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float d = Distance(s, u, v);
                const float w = 0.065f;
                float a = d < w ? 1f : Mathf.Exp(-(d - w) * (d - w) / 0.0035f) * 0.65f; // traço + halo
                byte b = (byte)(Mathf.Clamp01(a) * 255f);
                px[y * n + x] = new Color32(b, b, b, b);
            }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, false) { name = "pd_pillar_glyph_" + KharDunPillarPuzzleData.SymbolArtKey(s), wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(true, true);
            Procedural[i] = t;
            return t;
        }

        /// <summary>Distância (aprox.) ao traço do símbolo em [-1,1]². Lua crescente é preenchida (≤ 0 por dentro).</summary>
        private static float Distance(CavernPillarSymbol s, float u, float v)
        {
            switch (s)
            {
                case CavernPillarSymbol.ArcC:
                {
                    // Lua crescente "C": disco (0,0,r .62) menos disco deslocado (0.30,0,r .52)
                    float d1 = Mathf.Sqrt(u * u + v * v) - 0.62f;
                    float d2 = 0.52f - Mathf.Sqrt((u - 0.30f) * (u - 0.30f) + v * v);
                    float fill = Mathf.Max(d1, d2);
                    return Mathf.Max(0f, fill);
                }
                case CavernPillarSymbol.DiamondPrism:
                {
                    float outer = Mathf.Abs(Mathf.Abs(u) / 0.55f + Mathf.Abs(v) / 0.78f - 1f) * 0.45f;
                    float inner = Mathf.Abs(Mathf.Abs(u) / 0.25f + Mathf.Abs(v) / 0.38f - 1f) * 0.2f;
                    float axis = Mathf.Abs(u) + Mathf.Max(0f, Mathf.Abs(v) - 0.78f);
                    return Mathf.Min(outer, Mathf.Min(inner, axis));
                }
                case CavernPillarSymbol.DestinyArrow:
                {
                    float shaft = Seg(u, v, 0f, -0.75f, 0f, 0.55f);
                    float l = Seg(u, v, 0f, 0.72f, -0.42f, 0.22f);
                    float r = Seg(u, v, 0f, 0.72f, 0.42f, 0.22f);
                    float fl = Seg(u, v, 0f, -0.75f, -0.22f, -0.55f);
                    float fr = Seg(u, v, 0f, -0.75f, 0.22f, -0.55f);
                    return Mathf.Min(shaft, Mathf.Min(Mathf.Min(l, r), Mathf.Min(fl, fr)));
                }
                default:
                {
                    // "C mastigado": arco em zigue-zague (dentes) de 50° a 310°
                    float best = 9f;
                    const int teeth = 9;
                    float a0 = 50f * Mathf.Deg2Rad, a1 = 310f * Mathf.Deg2Rad;
                    float px = 0f, py = 0f;
                    for (int k = 0; k <= teeth * 2; k++)
                    {
                        float a = Mathf.Lerp(a0, a1, k / (float)(teeth * 2));
                        float rr = (k % 2 == 0) ? 0.66f : 0.46f;
                        float x = Mathf.Cos(a) * rr, y = Mathf.Sin(a) * rr;
                        if (k > 0) best = Mathf.Min(best, Seg(u, v, px, py, x, y));
                        px = x; py = y;
                    }
                    return best;
                }
            }
        }

        private static float Seg(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay, wx = px - ax, wy = py - ay;
            float t = Mathf.Clamp01((wx * vx + wy * vy) / Mathf.Max(1e-6f, vx * vx + vy * vy));
            float dx = px - (ax + vx * t), dy = py - (ay + vy * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
