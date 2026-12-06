using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Geometria procedural própria do Mundo dos Sonhos (nada reaproveitado do jogo): ilhas flutuantes com estalactites,
    /// sólidos de revolução (vasos, ampulhetas, xícaras, casulo), toros (portais/anéis), fitas-ponte e cristais.
    /// Tudo com normais e cores por vértice (AO falso) para o shader onírico.
    /// </summary>
    public static class DreamMeshes
    {
        private static float Hash(int a, int b, int seed)
        {
            unchecked
            {
                int h = a * 374761393 + b * 668265263 + seed * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        public static float Noise2(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        public static float Fbm(float x, float y, int seed, int oct = 4)
        {
            float v = 0f, a = 0.5f;
            for (int i = 0; i < oct; i++) { v += a * Noise2(x, y, seed + i * 31); x *= 2.03f; y *= 2.03f; a *= 0.5f; }
            return v;
        }

        /// <summary>
        /// Ilha flutuante: topo quase plano (andável, ondulação suave) + borda arredondada + "raiz" rochosa invertida que afina
        /// até uma ponta, com saliências. Raio <paramref name="radius"/>, profundidade da raiz <paramref name="depth"/>.
        /// </summary>
        public static Mesh FloatingIsland(float radius, float depth, int seed, float topBumps = 0.35f, int rings = 10, int segs = 48)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            // contorno irregular (forma orgânica)
            float[] edgeR = new float[segs];
            for (int s = 0; s < segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f;
                float n = Fbm(Mathf.Cos(a) * 1.3f + 7f, Mathf.Sin(a) * 1.3f + 3f, seed, 3);
                edgeR[s] = radius * (0.78f + 0.44f * n);
            }
            // topo: centro + anéis
            v.Add(new Vector3(0f, topBumps * (Fbm(0, 0, seed + 5) - 0.5f), 0f)); c.Add(Color.white);
            for (int r = 1; r <= rings; r++)
            {
                float k = r / (float)rings;
                for (int s = 0; s < segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f;
                    float rr = edgeR[s] * k;
                    float x = Mathf.Cos(a) * rr, z = Mathf.Sin(a) * rr;
                    float y = topBumps * (Fbm(x * 0.08f + 10f, z * 0.08f + 4f, seed + 9) - 0.5f) * 2f;
                    // borda arredonda para baixo
                    if (k > 0.86f) y -= Mathf.Pow((k - 0.86f) / 0.14f, 2f) * 0.9f;
                    v.Add(new Vector3(x, y, z));
                    c.Add(Color.Lerp(Color.white, new Color(0.86f, 0.86f, 0.9f), k * 0.4f));
                }
            }
            for (int s = 0; s < segs; s++) { int s2 = (s + 1) % segs; t.Add(0); t.Add(1 + s2); t.Add(1 + s); }
            for (int r = 1; r < rings; r++)
            {
                int b0 = 1 + (r - 1) * segs, b1 = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int s2 = (s + 1) % segs;
                    t.Add(b0 + s); t.Add(b0 + s2); t.Add(b1 + s);
                    t.Add(b0 + s2); t.Add(b1 + s2); t.Add(b1 + s);
                }
            }
            // raiz invertida: anéis descendo e afinando, com protuberâncias
            int under = 9;
            int lastTop = 1 + (rings - 1) * segs;
            int prev = lastTop;
            for (int u = 1; u <= under; u++)
            {
                float k = u / (float)under;
                int baseIdx = v.Count;
                for (int s = 0; s < segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f;
                    float lump = 0.55f + 0.9f * Fbm(Mathf.Cos(a) * 2.2f + u * 0.7f, Mathf.Sin(a) * 2.2f + 13f, seed + 17, 3);
                    float rr = edgeR[s] * Mathf.Pow(1f - k, 1.35f) * lump * (u == 1 ? 1.02f : 1f);
                    float y = -0.9f - depth * Mathf.Pow(k, 0.9f) * (0.75f + 0.5f * Noise2(s * 0.37f, u, seed + 3));
                    v.Add(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr));
                    float ao = Mathf.Lerp(0.62f, 0.30f, k);
                    c.Add(new Color(ao, ao * 0.95f, ao * 1.08f));
                }
                for (int s = 0; s < segs; s++)
                {
                    int s2 = (s + 1) % segs;
                    t.Add(prev + s); t.Add(prev + s2); t.Add(baseIdx + s);
                    t.Add(prev + s2); t.Add(baseIdx + s2); t.Add(baseIdx + s);
                }
                prev = baseIdx;
            }
            int tip = v.Count; v.Add(new Vector3(0f, -0.9f - depth * 1.15f, 0f)); c.Add(new Color(0.25f, 0.22f, 0.3f));
            for (int s = 0; s < segs; s++) { int s2 = (s + 1) % segs; t.Add(prev + s); t.Add(prev + s2); t.Add(tip); }
            return Build("DreamIsland_" + seed, v, c, t);
        }

        /// <summary>Sólido de revolução a partir de um perfil (raio, altura) de baixo para cima.</summary>
        public static Mesh Lathe(IList<Vector2> profile, int segs, string name, Color bottomTint, Color topTint, float wobble = 0f, int seed = 0)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            float minY = profile[0].y, maxY = profile[profile.Count - 1].y;
            for (int p = 0; p < profile.Count; p++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f;
                    float r = profile[p].x * (1f + wobble * (Noise2(s * 0.6f, p * 0.6f, seed) - 0.5f));
                    v.Add(new Vector3(Mathf.Cos(a) * r, profile[p].y, Mathf.Sin(a) * r));
                    c.Add(Color.Lerp(bottomTint, topTint, Mathf.InverseLerp(minY, maxY, profile[p].y)));
                }
            }
            int row = segs + 1;
            for (int p = 0; p < profile.Count - 1; p++)
                for (int s = 0; s < segs; s++)
                {
                    int i0 = p * row + s, i1 = i0 + 1, j0 = i0 + row, j1 = j0 + 1;
                    t.Add(i0); t.Add(j0); t.Add(i1);
                    t.Add(i1); t.Add(j0); t.Add(j1);
                }
            return Build(name, v, c, t);
        }

        public static Mesh Torus(float R, float r, int segs, int sides, string name, Color tint)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i <= segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                var center = new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R, 0f);
                for (int j = 0; j <= sides; j++)
                {
                    float b = j / (float)sides * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(b));
                    v.Add(center + dir * r); c.Add(tint);
                }
            }
            int row = sides + 1;
            for (int i = 0; i < segs; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a0 = i * row + j, a1 = a0 + 1, b0 = a0 + row, b1 = b0 + 1;
                    t.Add(a0); t.Add(b0); t.Add(a1);
                    t.Add(a1); t.Add(b0); t.Add(b1);
                }
            return Build(name, v, c, t);
        }

        /// <summary>Disco (membrana do portal) no plano XY, UV radial 0..1.</summary>
        public static Mesh Disc(float radius, int segs, string name)
        {
            var m = new Mesh { name = name };
            var v = new Vector3[segs + 1]; var uv = new Vector2[segs + 1]; var n = new Vector3[segs + 1];
            var t = new int[segs * 3];
            v[0] = Vector3.zero; uv[0] = new Vector2(0.5f, 0.5f); n[0] = Vector3.back;
            for (int s = 0; s < segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f;
                v[s + 1] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                uv[s + 1] = new Vector2(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a));
                n[s + 1] = Vector3.back;
                t[s * 3] = 0; t[s * 3 + 1] = 1 + (s + 1) % segs; t[s * 3 + 2] = 1 + s;
            }
            m.vertices = v; m.uv = uv; m.normals = n; m.triangles = t; m.RecalculateBounds();
            return m;
        }

        /// <summary>Fita-ponte andável entre A e B (largura w), com arco vertical <paramref name="arc"/> e leve torção.</summary>
        public static Mesh Ribbon(Vector3 a, Vector3 b, float width, float arc, int steps, float thickness, string name, float twist = 0f)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var uv = new List<Vector2>();
            Vector3 dir = b - a; Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, flat).normalized;
            for (int i = 0; i <= steps; i++)
            {
                float k = i / (float)steps;
                Vector3 p = Vector3.Lerp(a, b, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc);
                float tw = Mathf.Sin(k * Mathf.PI * 2f) * twist;
                Vector3 s = Quaternion.AngleAxis(tw, flat) * side;
                Vector3 upL = Vector3.Cross(flat, s).normalized;
                v.Add(p - s * width * 0.5f); v.Add(p + s * width * 0.5f);
                v.Add(p - s * width * 0.5f - upL * thickness); v.Add(p + s * width * 0.5f - upL * thickness);
                for (int q = 0; q < 4; q++) c.Add(q < 2 ? Color.white : new Color(0.5f, 0.5f, 0.6f));
                uv.Add(new Vector2(0, k * 8f)); uv.Add(new Vector2(1, k * 8f)); uv.Add(new Vector2(0, k * 8f)); uv.Add(new Vector2(1, k * 8f));
            }
            for (int i = 0; i < steps; i++)
            {
                int o = i * 4, p = o + 4;
                t.Add(o); t.Add(p); t.Add(o + 1); t.Add(o + 1); t.Add(p); t.Add(p + 1);           // topo
                t.Add(o + 2); t.Add(o + 3); t.Add(p + 2); t.Add(o + 3); t.Add(p + 3); t.Add(p + 2); // base
                t.Add(o); t.Add(o + 2); t.Add(p); t.Add(o + 2); t.Add(p + 2); t.Add(p);           // lado
                t.Add(o + 1); t.Add(p + 1); t.Add(o + 3); t.Add(o + 3); t.Add(p + 1); t.Add(p + 3);
            }
            var m = Build(name, v, c, t);
            m.SetUVs(0, uv);
            return m;
        }

        /// <summary>Cristal alongado (bipirâmide com faces irregulares).</summary>
        public static Mesh Crystal(float height, float radius, int sides, int seed, string name, Color tint)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            v.Add(new Vector3(0, height, 0)); c.Add(tint);
            v.Add(new Vector3(0, -height * 0.25f, 0)); c.Add(tint * 0.6f);
            for (int s = 0; s < sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f + Hash(s, 1, seed) * 0.4f;
                float r = radius * (0.75f + 0.5f * Hash(s, 2, seed));
                v.Add(new Vector3(Mathf.Cos(a) * r, height * (0.15f + 0.2f * Hash(s, 3, seed)), Mathf.Sin(a) * r)); c.Add(tint * 0.85f);
            }
            for (int s = 0; s < sides; s++)
            {
                int a0 = 2 + s, a1 = 2 + (s + 1) % sides;
                t.Add(0); t.Add(a1); t.Add(a0);
                t.Add(1); t.Add(a0); t.Add(a1);
            }
            var m = Build(name, v, c, t, flat: true);
            return m;
        }

        public static Mesh Build(string name, List<Vector3> v, List<Color> c, List<int> t, bool flat = false)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            if (flat)
            {
                var fv = new List<Vector3>(t.Count); var fc = new List<Color>(t.Count); var ft = new List<int>(t.Count);
                for (int i = 0; i < t.Count; i++) { fv.Add(v[t[i]]); fc.Add(c[t[i]]); ft.Add(i); }
                v = fv; c = fc; t = ft;
            }
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
