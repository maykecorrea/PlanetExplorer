using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Texturas 100% procedurais (geradas em runtime, sem arte externa nem IA) do prelúdio onírico
    /// "Dormindo / Adentrando o Mundo dos Sonhos": brilho macio, estrela com flare, filamento, raio de luz
    /// com falloff, vinheta, três nebulosas com domain-warp e o portal (anel de runas + geometria sagrada).
    /// Geradas uma por frame durante o fade-out e mantidas em cache estático durante a sessão.
    /// </summary>
    internal static class DreamPreludeProceduralTextures
    {
        public enum Kind
        {
            SoftGlow = 0,
            StarFlare = 1,
            Filament = 2,
            Ray = 3,
            Vignette = 4,
            NebulaIndigo = 5,
            NebulaViolet = 6,
            NebulaGold = 7,
            RuneRing = 8,
            SacredGeometry = 9
        }

        public const int KindCount = 10;

        private static readonly Texture2D[] s_cache = new Texture2D[KindCount];

        private delegate void Baker(Color32[] px, int w, int h);

        public static Texture2D Get(Kind kind)
        {
            Texture2D t = s_cache[(int)kind];
            return t != null ? t : null;
        }

        public static bool AllReady
        {
            get
            {
                for (int i = 0; i < KindCount; i++)
                    if (s_cache[i] == null) return false;
                return true;
            }
        }

        /// <summary>Gera a próxima textura ausente (no máximo uma por chamada). Retorna false se todas já existem.</summary>
        public static bool CreateNextMissing()
        {
            for (int i = 0; i < KindCount; i++)
            {
                if (s_cache[i] != null) continue;
                s_cache[i] = Create((Kind)i);
                return true;
            }
            return false;
        }

        public static void CreateAll()
        {
            for (int guard = 0; guard < KindCount; guard++)
            {
                if (!CreateNextMissing()) break;
            }
        }

        private static Texture2D Create(Kind kind)
        {
            switch (kind)
            {
                case Kind.SoftGlow: return Build(128, 128, "SoftGlow", BakeSoftGlow);
                case Kind.StarFlare: return Build(64, 64, "StarFlare", BakeStarFlare);
                case Kind.Filament: return Build(512, 16, "Filament", BakeFilament);
                case Kind.Ray: return Build(48, 256, "Ray", BakeRay);
                case Kind.Vignette: return Build(128, 128, "Vignette", BakeVignette);
                case Kind.NebulaIndigo:
                    return Build(256, 256, "NebulaIndigo", (px, w, h) => BakeNebula(px, w, h, 17,
                        new Color(0.10f, 0.12f, 0.46f), new Color(0.34f, 0.74f, 1.00f), 0.95f));
                case Kind.NebulaViolet:
                    return Build(256, 256, "NebulaViolet", (px, w, h) => BakeNebula(px, w, h, 53,
                        new Color(0.30f, 0.10f, 0.52f), new Color(0.92f, 0.52f, 1.00f), 0.90f));
                case Kind.NebulaGold:
                    return Build(256, 256, "NebulaGold", (px, w, h) => BakeNebula(px, w, h, 91,
                        new Color(0.46f, 0.26f, 0.40f), new Color(1.00f, 0.86f, 0.56f), 0.70f));
                case Kind.RuneRing: return Build(640, 640, "RuneRing", BakeRuneRing);
                default: return Build(640, 640, "SacredGeometry", BakeSacredGeometry);
            }
        }

        private static Texture2D Build(int w, int h, string name, Baker bake)
        {
            var px = new Color32[w * h];
            bake(px, w, h);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false)
            {
                name = "DreamPrelude_" + name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0,
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ------------------------------------------------------------------ helpers

        private static byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        private static Color32 C(float r, float g, float b, float a) => new Color32(B(r), B(g), B(b), B(a));

        private static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Traço anti-aliased: 1 dentro de halfWidth, rampa de ~1 pixel na borda.</summary>
        private static float Stroke(float dist, float halfWidth, float pixel)
        {
            return Mathf.Clamp01(0.5f - (dist - halfWidth) / pixel);
        }

        private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby + 1e-6f));
            float qx = ax + abx * t - px, qy = ay + aby * t - py;
            return Mathf.Sqrt(qx * qx + qy * qy);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static float ValueNoise(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed);
            float c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        private static float Fbm(float x, float y, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * ValueNoise(x, y, seed + o * 31);
                norm += amp;
                float nx = x * 1.6f - y * 1.2f;
                float ny = x * 1.2f + y * 1.6f;
                x = nx + 5.3f;
                y = ny + 1.7f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        // ------------------------------------------------------------------ bakers

        private static void BakeSoftGlow(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fx = (x + 0.5f) / w * 2f - 1f, fy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(fx * fx + fy * fy);
                float f = Mathf.Clamp01(1f - d);
                float a = f * f * (0.30f + 0.70f * Mathf.Exp(-d * d * 7f));
                px[y * w + x] = C(1f, 1f, 1f, a);
            }
        }

        private static void BakeStarFlare(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fx = (x + 0.5f) / w * 2f - 1f, fy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(fx * fx + fy * fy);
                float edge = Mathf.Clamp01(1f - d);
                float core = Mathf.Exp(-d * d * 90f);
                float halo = 0.28f * Mathf.Exp(-d * d * 10f) * edge;
                float ax = Mathf.Abs(fx), ay = Mathf.Abs(fy);
                float spikes = (Mathf.Exp(-ax * 26f) * Mathf.Exp(-ay * 3.2f) + Mathf.Exp(-ay * 26f) * Mathf.Exp(-ax * 3.2f)) * edge * 0.75f;
                px[y * w + x] = C(1f, 1f, 1f, Mathf.Clamp01(core + halo + spikes));
            }
        }

        private static void BakeFilament(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float v = (y + 0.5f) / h * 2f - 1f;
                float across = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2.2f);
                float hot = Mathf.Exp(-((u - 0.5f) / 0.12f) * ((u - 0.5f) / 0.12f));
                float vert = Mathf.Exp(-v * v * 10f) * 0.9f + Mathf.Exp(-v * v * 1.6f) * 0.22f;
                vert *= Mathf.Clamp01(1f - v * v * v * v);
                px[y * w + x] = C(1f, 1f, 1f, Mathf.Clamp01(vert * (across * 0.75f + hot * 0.6f)));
            }
        }

        /// <summary>Raio de luz: linha 0 (base da imagem) = origem no centro do portal; abre e esmaece até a ponta.</summary>
        private static void BakeRay(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;
                float t = (y + 0.5f) / h;
                float sigma = Mathf.Lerp(0.16f, 0.60f, t);
                float core = Mathf.Exp(-(u / sigma) * (u / sigma));
                float along = Smooth(0f, 0.10f, t) * Mathf.Pow(1f - t, 1.35f);
                float side = Mathf.Clamp01(1f - u * u * u * u);
                px[y * w + x] = C(1f, 1f, 1f, Mathf.Clamp01(core * along * side));
            }
        }

        private static void BakeVignette(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fx = (x + 0.5f) / w * 2f - 1f, fy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(fx * fx + fy * fy) * 0.7071f;
                float a = Mathf.Pow(Smooth(0.28f, 1.0f, d), 1.3f) * 0.94f;
                px[y * w + x] = C(0.008f, 0.006f, 0.03f, a);
            }
        }

        private static void BakeNebula(Color32[] px, int w, int h, int seed, Color deep, Color bright, float density)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float sx = u * 3.2f, sy = v * 3.2f;
                float qx = Fbm(sx + 1.7f, sy + 9.2f, seed, 4);
                float qy = Fbm(sx + 8.3f, sy + 2.8f, seed + 7, 4);
                float n = Fbm(sx + 3.4f * qx, sy + 3.4f * qy, seed + 13, 5);
                float du = u - 0.5f, dv = v - 0.5f;
                float d = Mathf.Sqrt(du * du + dv * dv) * 2f;
                float mask = Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f);
                float cloud = Smooth(0.36f, 0.80f, n) * mask;
                float highlight = Smooth(0.58f, 0.90f, n);
                Color c = Color.Lerp(deep, bright, highlight);
                px[y * w + x] = C(c.r, c.g, c.b, Mathf.Clamp01(cloud * density));
            }
        }

        private static readonly float[] s_runeStrokes =
        {
            // ax, ay, bx, by (coordenadas do glifo em [-1,1], y radial para fora)
            0f, 1f, 0.8f, 0.4f,
            0f, 0.3f, 0.8f, -0.3f,
            0f, 1f, -0.8f, 0.4f,
            0f, -0.1f, -0.8f, -0.7f,
            -0.7f, 0f, 0.7f, 0f,
            0f, -1f, 0.7f, -0.5f,
            0.8f, 0.4f, 0.8f, -0.3f,
            -0.8f, 0.4f, -0.8f, -0.6f
        };

        private static void BakeRuneRing(Color32[] px, int w, int h)
        {
            float half = w * 0.5f;
            float pixel = 1f / half;
            const int glyphCount = 20;
            const int tickCount = 96;
            const float twoPi = Mathf.PI * 2f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 1f || r < 0.62f) { px[y * w + x] = C(1f, 1f, 1f, 0f); continue; }
                float theta = Mathf.Atan2(dy, dx);
                if (theta < 0f) theta += twoPi;
                float ang01 = theta / twoPi;

                float a = 0f;
                a += Stroke(Mathf.Abs(r - 0.965f), 0.0035f, pixel);
                a += Stroke(Mathf.Abs(r - 0.905f), 0.006f, pixel);
                a += Stroke(Mathf.Abs(r - 0.71f), 0.004f, pixel);
                a += Stroke(Mathf.Abs(r - 0.685f), 0.0022f, pixel) * 0.8f;
                float g1 = (r - 0.905f) / 0.045f, g2 = (r - 0.70f) / 0.04f;
                a += 0.22f * Mathf.Exp(-g1 * g1) + 0.12f * Mathf.Exp(-g2 * g2);

                // Marcas de escala (96, longas a cada 8)
                float tp = ang01 * tickCount;
                float tRound = Mathf.Round(tp);
                int tIdx = ((int)tRound) % tickCount;
                bool longTick = tIdx % 8 == 0;
                float rIn = longTick ? 0.912f : 0.925f, rOut = longTick ? 0.958f : 0.948f;
                float band = Stroke(Mathf.Abs(r - (rIn + rOut) * 0.5f), (rOut - rIn) * 0.5f, pixel);
                float arc = Mathf.Abs(tp - tRound) * (twoPi * r / tickCount);
                a += Stroke(arc, longTick ? 0.0035f : 0.002f, pixel) * band * (longTick ? 1f : 0.7f);

                // Pontos externos (72)
                float op = ang01 * 72f;
                float oArc = (op - Mathf.Round(op)) * (twoPi * r / 72f);
                float oDist = Mathf.Sqrt(oArc * oArc + (r - 0.985f) * (r - 0.985f));
                a += Stroke(oDist, 0.004f, pixel);

                // Faixa de runas procedurais (20 glifos)
                if (r > 0.725f && r < 0.885f)
                {
                    float gp = ang01 * glyphCount;
                    int gi = Mathf.FloorToInt(gp) % glyphCount;
                    float s = gp - Mathf.Floor(gp);
                    float arcW = twoPi * r / glyphCount;
                    float lx = (s - 0.5f) * arcW;
                    float ly = r - 0.805f;

                    float sepArc = (gp - Mathf.Round(gp)) * arcW;
                    float sep = Mathf.Sqrt(sepArc * sepArc + ly * ly);
                    a += Stroke(sep, 0.0055f, pixel) * 0.9f;

                    const float gx = 0.036f, gy = 0.054f;
                    if (Mathf.Abs(lx) < gx * 1.25f)
                    {
                        float best = SegDist(lx, ly, 0f, -gy, 0f, gy);
                        int bits = Mathf.FloorToInt(Hash(gi, 3, 7) * 255f);
                        int used = 0;
                        for (int k = 0; k < 8; k++)
                        {
                            if (((bits >> k) & 1) == 0 && !(used < 2 && k >= 6)) continue;
                            used++;
                            int o = k * 4;
                            float d = SegDist(lx, ly,
                                s_runeStrokes[o] * gx, s_runeStrokes[o + 1] * gy,
                                s_runeStrokes[o + 2] * gx, s_runeStrokes[o + 3] * gy);
                            if (d < best) best = d;
                            if (used >= 4) break;
                        }
                        a += Stroke(best, 0.0042f, pixel);
                    }
                }

                px[y * w + x] = C(1f, 0.97f, 0.90f, Mathf.Clamp01(a));
            }
        }

        private static void BakeSacredGeometry(Color32[] px, int w, int h)
        {
            float half = w * 0.5f;
            float pixel = 1f / half;
            const float deg = Mathf.Deg2Rad;
            var tri = new float[12];
            for (int k = 0; k < 6; k++)
            {
                float ang = (90f + k * 60f) * deg; // vértices alternados formam dois triângulos (hexagrama)
                tri[k * 2] = Mathf.Cos(ang) * 0.60f;
                tri[k * 2 + 1] = Mathf.Sin(ang) * 0.60f;
            }
            var hex = new float[12];
            for (int k = 0; k < 6; k++)
            {
                float ang = (k * 60f) * deg;
                hex[k * 2] = Mathf.Cos(ang) * 0.38f;
                hex[k * 2 + 1] = Mathf.Sin(ang) * 0.38f;
            }

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float g = (r - 0.60f) / 0.05f;
                float a = 0.18f * Mathf.Exp(-g * g) + 0.25f * Mathf.Exp(-(r / 0.12f) * (r / 0.12f));
                if (r < 0.66f)
                {
                    a += Stroke(Mathf.Abs(r - 0.60f), 0.004f, pixel);
                    a += Stroke(Mathf.Abs(r - 0.38f), 0.003f, pixel);
                    a += Stroke(Mathf.Abs(r - 0.14f), 0.003f, pixel);
                    a += Stroke(r, 0.03f, pixel);

                    float best = 10f;
                    for (int k = 0; k < 6; k++)
                    {
                        int k2 = (k + 2) % 6; // liga vértice k ao k+2 => dois triângulos entrelaçados
                        float d = SegDist(dx, dy, tri[k * 2], tri[k * 2 + 1], tri[k2 * 2], tri[k2 * 2 + 1]);
                        if (d < best) best = d;
                    }
                    a += Stroke(best, 0.0032f, pixel);

                    float hexBest = 10f;
                    for (int k = 0; k < 6; k++)
                    {
                        int k1 = (k + 1) % 6;
                        float d = SegDist(dx, dy, hex[k * 2], hex[k * 2 + 1], hex[k1 * 2], hex[k1 * 2 + 1]);
                        if (d < hexBest) hexBest = d;
                    }
                    a += Stroke(hexBest, 0.0025f, pixel) * 0.85f;

                    if (r > 0.13f && r < 0.39f)
                    {
                        float th = Mathf.Atan2(dy, dx);
                        float sp = th / (Mathf.PI * 2f) * 12f;
                        float arc = Mathf.Abs(sp - Mathf.Round(sp)) * (Mathf.PI * 2f * r / 12f);
                        a += Stroke(arc, 0.0016f, pixel) * 0.6f;
                    }

                    float petals = 0f;
                    for (int k = 0; k < 6; k++)
                    {
                        float ang = (30f + k * 60f) * deg;
                        float cx = Mathf.Cos(ang) * 0.19f, cy = Mathf.Sin(ang) * 0.19f;
                        float pd = Mathf.Sqrt((dx - cx) * (dx - cx) + (dy - cy) * (dy - cy));
                        petals = Mathf.Max(petals, Stroke(Mathf.Abs(pd - 0.19f), 0.0022f, pixel));
                    }
                    a += petals * 0.55f;
                }
                px[y * w + x] = C(0.92f, 0.98f, 1f, Mathf.Clamp01(a));
            }
        }
    }
}
