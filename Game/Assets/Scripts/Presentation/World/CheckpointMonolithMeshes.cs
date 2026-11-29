using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Malhas procedurais do Monólito de Checkpoint (tema cósmico): plinto octogonal de pedra gasta em 3 degraus,
    /// 3 garras de pedra que embalam um cristal flutuante, runas incrustadas (anel no topo do plinto + colunas nas garras),
    /// cristal hexagonal irregular, lascas orbitais e o círculo de runas no chão.
    /// Tudo determinístico (mesma semente = mesma malha), sombreamento facetado (vértices por face).
    /// Altura total ≈ 2,8 m (herói ≈ 1,8 m); raio do plinto 1,2 m.
    /// </summary>
    public static class CheckpointMonolithMeshes
    {
        public const float PlinthRadius = 1.22f;
        public const float PlinthTopY = 0.55f;
        public const float CrystalPivotY = 1.62f;
        public const float TotalHeight = 2.85f;
        public const float RuneCircleDiameter = 3.9f;

        private sealed class B
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<int> T = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Color col)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f) return;
                n.Normalize();
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c);
                N.Add(n); N.Add(n); N.Add(n);
                U.Add(ua); U.Add(ub); U.Add(uc);
                C.Add(col); C.Add(col); C.Add(col);
                T.Add(i); T.Add(i + 1); T.Add(i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color col)
            {
                Tri(a, b, c, ua, ub, uc, col);
                Tri(a, c, d, ua, uc, ud, col);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.SetColors(C); m.SetTriangles(T, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        private static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        // ------------------------------------------------------------------ pedra (plinto + garras)
        public static Mesh BuildStone(int seed = 7)
        {
            var b = new B();
            const int sides = 8;
            // perfil do plinto (raio, altura) — degraus chanfrados
            var prof = new[]
            {
                new Vector2(1.22f, 0.00f), new Vector2(1.24f, 0.09f), new Vector2(1.17f, 0.17f), new Vector2(1.02f, 0.18f),
                new Vector2(1.00f, 0.31f), new Vector2(0.95f, 0.37f), new Vector2(0.80f, 0.38f), new Vector2(0.79f, 0.50f),
                new Vector2(0.72f, 0.55f)
            };
            var ring = new Vector3[prof.Length, sides];
            for (int k = 0; k < prof.Length; k++)
                for (int s = 0; s < sides; s++)
                {
                    float a = (s + 0.5f) / sides * Mathf.PI * 2f;
                    float j = 1f + (Hash(seed + k * 31, s) - 0.5f) * 0.035f; // gasto/irregular
                    float y = prof[k].y + (k > 0 ? (Hash(seed + 9 + k, s * 7) - 0.5f) * 0.012f : 0f);
                    ring[k, s] = new Vector3(Mathf.Cos(a) * prof[k].x * j, y, Mathf.Sin(a) * prof[k].x * j);
                }
            Color stoneA = new Color(1f, 1f, 1f, 1f);
            for (int k = 0; k < prof.Length - 1; k++)
                for (int s = 0; s < sides; s++)
                {
                    int s2 = (s + 1) % sides;
                    Vector3 a = ring[k, s], c = ring[k, s2], d = ring[k + 1, s2], e = ring[k + 1, s];
                    float u0 = s / (float)sides * 4f, u1 = (s + 1) / (float)sides * 4f;
                    float shade = 0.85f + Hash(seed + k, s + 100) * 0.15f;
                    b.Quad(a, e, d, c, new Vector2(u0, a.y * 2f), new Vector2(u0, e.y * 2f), new Vector2(u1, d.y * 2f), new Vector2(u1, c.y * 2f),
                        new Color(shade, shade, shade, 1f));
                }
            // tampa do topo
            Vector3 top = new Vector3(0f, PlinthTopY, 0f);
            int last = prof.Length - 1;
            for (int s = 0; s < sides; s++)
            {
                int s2 = (s + 1) % sides;
                Vector3 p1 = ring[last, s], p2 = ring[last, s2];
                b.Tri(top, p2, p1, new Vector2(0.5f, 0.5f), new Vector2(p2.x * 0.5f + 0.5f, p2.z * 0.5f + 0.5f), new Vector2(p1.x * 0.5f + 0.5f, p1.z * 0.5f + 0.5f), stoneA);
            }

            // 3 garras de pedra que sobem e embalam o cristal
            for (int f = 0; f < 3; f++)
            {
                float ang = (f / 3f) * Mathf.PI * 2f + Mathf.PI / 6f;
                AddClaw(b, ang, seed + 50 + f);
            }
            return b.Build("Mesh_Checkpoint_Stone");
        }

        /// <summary>Ponto central da garra no parâmetro t (0 = base no plinto, 1 = ponta).</summary>
        public static Vector3 ClawPoint(float ang, float t)
        {
            // sobe inclinada para dentro e abre de leve na ponta (forma de garra)
            float r = Mathf.Lerp(0.66f, 0.50f, Mathf.SmoothStep(0f, 1f, t)) + 0.09f * t * t * t;
            float y = Mathf.Lerp(0.42f, 1.95f, t);
            return new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
        }

        private static void ClawFrame(float ang, float t, out Vector3 center, out Vector3 outward, out Vector3 side, out float w, out float d)
        {
            center = ClawPoint(ang, t);
            outward = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            side = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
            w = Mathf.Lerp(0.30f, 0.05f, Mathf.Pow(t, 1.3f));
            d = Mathf.Lerp(0.20f, 0.04f, Mathf.Pow(t, 1.2f));
        }

        private static void AddClaw(B b, float ang, int seed)
        {
            const int seg = 9;
            const int n = 6; // seção hexagonal achatada
            var rings = new Vector3[seg + 1, n];
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                ClawFrame(ang, t, out var c, out var o, out var s, out float w, out float d);
                for (int k = 0; k < n; k++)
                {
                    float a = k / (float)n * Mathf.PI * 2f;
                    float jit = 1f + (Hash(seed + i, k) - 0.5f) * 0.18f;
                    rings[i, k] = c + s * (Mathf.Cos(a) * w * 0.5f * jit) + o * (Mathf.Sin(a) * d * 0.5f * jit);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int k = 0; k < n; k++)
                {
                    int k2 = (k + 1) % n;
                    float shade = 0.78f + Hash(seed + i * 3, k + 40) * 0.2f;
                    var col = new Color(shade, shade, shade, 1f);
                    Vector3 a = rings[i, k], c = rings[i, k2], dd = rings[i + 1, k2], e = rings[i + 1, k];
                    float u0 = k / (float)n, u1 = (k + 1) / (float)n;
                    // base (side, outward) tem a mão trocada em relação ao plinto: winding invertido para a normal sair para fora
                    b.Quad(a, c, dd, e, new Vector2(u0, a.y * 1.5f), new Vector2(u1, c.y * 1.5f), new Vector2(u1, dd.y * 1.5f), new Vector2(u0, e.y * 1.5f), col);
                }
            // ponta fechada
            ClawFrame(ang, 1.04f, out var tip, out _, out _, out _, out _);
            tip += new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.04f;
            for (int k = 0; k < n; k++)
            {
                int k2 = (k + 1) % n;
                b.Tri(rings[seg, k], rings[seg, k2], tip, new Vector2(0, 1), new Vector2(0.5f, 1.1f), new Vector2(1, 1), new Color(0.8f, 0.8f, 0.8f, 1f));
            }
        }

        // ------------------------------------------------------------------ runas
        // Biblioteca de 12 runas (traços no quadrado 0..1). Inspiradas em runas antigas + sinais cósmicos.
        private static readonly float[][] Glyphs =
        {
            new[] { .5f,0f,.5f,1f,  .5f,.65f,.85f,.95f,  .5f,.35f,.85f,.65f },
            new[] { .2f,0f,.2f,1f,  .2f,1f,.8f,.6f,  .8f,.6f,.2f,.35f },
            new[] { .5f,0f,.5f,1f,  .15f,.7f,.5f,.45f,  .85f,.7f,.5f,.45f },
            new[] { .2f,0f,.5f,1f,  .5f,1f,.8f,0f,  .32f,.4f,.68f,.4f },
            new[] { .2f,0f,.2f,1f,  .8f,0f,.8f,1f,  .2f,1f,.8f,0f },
            new[] { .5f,1f,.15f,.5f,  .15f,.5f,.5f,0f,  .5f,0f,.85f,.5f,  .85f,.5f,.5f,1f },
            new[] { .5f,0f,.5f,1f,  .2f,.2f,.8f,.8f },
            new[] { .25f,0f,.25f,1f,  .25f,1f,.75f,.75f,  .75f,.75f,.25f,.5f,  .25f,.5f,.75f,.25f,  .75f,.25f,.25f,0f },
            new[] { .5f,0f,.5f,.7f,  .2f,1f,.5f,.7f,  .8f,1f,.5f,.7f },
            new[] { .15f,.5f,.85f,.5f,  .5f,.15f,.5f,.85f,  .25f,.25f,.75f,.75f,  .25f,.75f,.75f,.25f },
            new[] { .2f,.1f,.5f,.9f,  .5f,.9f,.8f,.1f,  .2f,.1f,.8f,.1f,  .5f,.35f,.5f,.6f },
            new[] { .5f,0f,.5f,1f,  .5f,.5f,.15f,.85f,  .5f,.5f,.85f,.85f,  .5f,.5f,.15f,.15f },
        };

        public static int GlyphCount => Glyphs.Length;

        private static void AddGlyph(B b, int glyph, Vector3 origin, Vector3 uAxis, Vector3 vAxis, Vector3 normal, float stroke, Color col)
        {
            var g = Glyphs[((glyph % Glyphs.Length) + Glyphs.Length) % Glyphs.Length];
            for (int i = 0; i + 3 < g.Length; i += 4)
            {
                Vector3 p0 = origin + uAxis * g[i] + vAxis * g[i + 1];
                Vector3 p1 = origin + uAxis * g[i + 2] + vAxis * g[i + 3];
                Vector3 dir = p1 - p0;
                if (dir.sqrMagnitude < 1e-8f) continue;
                Vector3 perp = Vector3.Cross(normal, dir.normalized) * (stroke * 0.5f);
                Vector3 ext = dir.normalized * (stroke * 0.5f);
                Vector3 a = p0 - ext - perp, c = p0 - ext + perp, d = p1 + ext + perp, e = p1 + ext - perp;
                // garante a face virada para "normal"
                if (Vector3.Dot(Vector3.Cross(c - a, d - a), normal) < 0f) { var tmp = c; c = a; a = tmp; tmp = d; d = e; e = tmp; }
                b.Quad(a, c, d, e, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), col);
            }
        }

        /// <summary>Runas: anel de 16 runas no degrau superior do plinto + coluna de 3 runas na face externa de cada garra.</summary>
        public static Mesh BuildRunes(int seed = 7)
        {
            var b = new B();
            Color col = Color.white;
            // anel no topo do degrau do meio (y 0.38, entre r 0.80 e 0.97) — é o que a câmera tática vê de cima
            const int count = 16;
            for (int i = 0; i < count; i++)
            {
                float a = (i + 0.5f) / count * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 tang = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                float size = 0.13f;
                Vector3 center = radial * 0.885f + Vector3.up * 0.384f;
                Vector3 origin = center - tang * (size * 0.5f) - radial * (size * 0.5f);
                AddGlyph(b, (int)(Hash(seed, i) * 97f), origin, tang * size, radial * size, Vector3.up, 0.018f, col);
            }
            // faixa nos 8 lados do degrau de baixo (vista de lado)
            for (int s = 0; s < 8; s++)
            {
                float a0 = (s + 0.5f) / 8f * Mathf.PI * 2f, a1 = (s + 1.5f) / 8f * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 1.005f;
                Vector3 p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * 1.005f;
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 tang = (p1 - p0).normalized;
                Vector3 nrm = new Vector3(mid.x, 0f, mid.z).normalized;
                for (int g = 0; g < 3; g++)
                {
                    float size = 0.10f;
                    Vector3 origin = mid + nrm * 0.012f + tang * ((g - 1) * 0.2f - size * 0.5f) + Vector3.up * 0.198f;
                    AddGlyph(b, (int)(Hash(seed + 5, s * 3 + g) * 97f), origin, tang * size, Vector3.up * size, nrm, 0.014f, col);
                }
            }
            // coluna de runas nas garras
            for (int f = 0; f < 3; f++)
            {
                float ang = (f / 3f) * Mathf.PI * 2f + Mathf.PI / 6f;
                for (int g = 0; g < 3; g++)
                {
                    float t = 0.16f + g * 0.17f;
                    ClawFrame(ang, t, out var c, out var o, out var sAx, out float w, out float d);
                    ClawFrame(ang, t + 0.12f, out var c2, out _, out _, out _, out _);
                    Vector3 up = (c2 - c).normalized;
                    float size = Mathf.Min(0.15f, w * 0.75f);
                    Vector3 face = c + o * (d * 0.5f + 0.012f);
                    Vector3 origin = face - sAx * (size * 0.5f);
                    AddGlyph(b, (int)(Hash(seed + 11, f * 5 + g) * 97f), origin, sAx * size, up * size, o, 0.017f, col);
                }
            }
            return b.Build("Mesh_Checkpoint_Runes");
        }

        // ------------------------------------------------------------------ cristal
        /// <summary>Cristal hexagonal irregular com pivô no centro (o cristal gira e flutua em volta do pivô).</summary>
        public static Mesh BuildCrystal(int seed = 7, float scale = 1f, string name = "Mesh_Checkpoint_Crystal")
        {
            var b = new B();
            const int n = 6;
            var prof = new[]
            {
                new Vector2(0.00f, -0.96f), new Vector2(0.24f, -0.58f), new Vector2(0.33f, -0.10f), new Vector2(0.31f, 0.42f),
                new Vector2(0.21f, 0.86f), new Vector2(0.00f, 1.22f)
            };
            var rings = new Vector3[prof.Length, n];
            for (int k = 0; k < prof.Length; k++)
                for (int s = 0; s < n; s++)
                {
                    float a = (s / (float)n) * Mathf.PI * 2f + k * 0.11f; // leve torção
                    float j = 1f + (Hash(seed + k * 13, s) - 0.5f) * 0.28f;
                    rings[k, s] = new Vector3(Mathf.Cos(a) * prof[k].x * j, prof[k].y, Mathf.Sin(a) * prof[k].x * j) * scale;
                }
            for (int k = 0; k < prof.Length - 1; k++)
                for (int s = 0; s < n; s++)
                {
                    int s2 = (s + 1) % n;
                    Vector3 a = rings[k, s], c = rings[k, s2], d = rings[k + 1, s2], e = rings[k + 1, s];
                    var uv0 = new Vector2(s / (float)n, (a.y / scale + 1f) * 0.45f);
                    if (prof[k].x < 1e-4f) b.Tri(a, e, d, uv0, uv0, uv0, Color.white);
                    else if (prof[k + 1].x < 1e-4f) b.Tri(a, e, c, uv0, uv0, uv0, Color.white);
                    else b.Quad(a, e, d, c, uv0, uv0, uv0, uv0, Color.white);
                }
            return b.Build(name);
        }

        public static Mesh BuildShard(int seed = 3) => BuildCrystal(seed, 0.26f, "Mesh_Checkpoint_Shard");

        /// <summary>Quad deitado (XZ) para o círculo de runas do chão, UV 0..1.</summary>
        public static Mesh BuildGroundQuad(float size)
        {
            var b = new B();
            float h = size * 0.5f;
            b.Quad(new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h),
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), Color.white);
            return b.Build("Mesh_Checkpoint_RuneCircle");
        }

        // ------------------------------------------------------------------ textura do círculo de runas
        /// <summary>Máscara (canal R) do círculo de runas do chão: anéis finos, marcas de relógio e 24 runas na faixa.</summary>
        public static Texture2D BuildRuneCircleTexture(int size = 1024, int seed = 7)
        {
            var px = new float[size * size];
            float inv = 2f / size;
            void Ring(float r0, float r1, float k)
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x * inv - 1f, dy = y * inv - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float aa = inv * 1.2f;
                        float v = Mathf.Clamp01((r - r0) / aa + 0.5f) * Mathf.Clamp01((r1 - r) / aa + 0.5f);
                        int i = y * size + x;
                        if (v * k > px[i]) px[i] = v * k;
                    }
            }
            void Seg(Vector2 a, Vector2 b2, float w, float k)
            {
                // traço com borda suave em coordenadas -1..1
                float minX = Mathf.Min(a.x, b2.x) - w * 2f, maxX = Mathf.Max(a.x, b2.x) + w * 2f;
                float minY = Mathf.Min(a.y, b2.y) - w * 2f, maxY = Mathf.Max(a.y, b2.y) + w * 2f;
                int x0 = Mathf.Max(0, (int)((minX + 1f) / inv)), x1 = Mathf.Min(size - 1, (int)((maxX + 1f) / inv) + 1);
                int y0 = Mathf.Max(0, (int)((minY + 1f) / inv)), y1 = Mathf.Min(size - 1, (int)((maxY + 1f) / inv) + 1);
                Vector2 ab = b2 - a; float L2 = Mathf.Max(1e-8f, ab.sqrMagnitude);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new Vector2(x * inv - 1f, y * inv - 1f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / L2);
                        float d = (p - (a + ab * t)).magnitude;
                        float v = Mathf.Clamp01((w - d) / (inv * 1.2f) + 0.5f);
                        int i = y * size + x;
                        if (v * k > px[i]) px[i] = v * k;
                    }
            }
            Ring(0.62f, 0.635f, 0.9f);
            Ring(0.655f, 0.70f, 0.28f);       // faixa cheia suave (aura)
            Ring(0.70f, 0.712f, 1f);
            Ring(0.905f, 0.92f, 1f);
            Ring(0.95f, 0.957f, 0.55f);
            // marcas de relógio
            for (int i = 0; i < 72; i++)
            {
                float a = i / 72f * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float len = (i % 6 == 0) ? 0.05f : 0.022f;
                Seg(dir * 0.921f, dir * (0.921f + len), 0.0035f, 0.85f);
            }
            // runas na faixa entre os anéis
            const int count = 24;
            for (int i = 0; i < count; i++)
            {
                float a = (i + 0.5f) / count * Mathf.PI * 2f;
                var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var tang = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
                float gs = 0.12f;
                Vector2 o = radial * (0.81f - gs * 0.5f) - tang * (gs * 0.5f);
                var g = Glyphs[(int)(Hash(seed + 77, i) * 997f) % Glyphs.Length];
                for (int s = 0; s + 3 < g.Length; s += 4)
                    Seg(o + tang * (g[s] * gs) + radial * (g[s + 1] * gs), o + tang * (g[s + 2] * gs) + radial * (g[s + 3] * gs), 0.0062f, 1f);
                // ponto (estrela) entre runas
                float a2 = (i + 1f) / count * Mathf.PI * 2f;
                var pdir = new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * 0.81f;
                Seg(pdir, pdir + new Vector2(0.0001f, 0f), 0.009f, 0.9f);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "Tex_Checkpoint_RuneCircle", wrapMode = TextureWrapMode.Clamp };
            var cols = new Color32[size * size];
            for (int i = 0; i < cols.Length; i++)
            {
                byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(px[i]) * 255f);
                cols[i] = new Color32(v, v, v, v);
            }
            tex.SetPixels32(cols);
            tex.Apply(true);
            return tex;
        }
    }
}
