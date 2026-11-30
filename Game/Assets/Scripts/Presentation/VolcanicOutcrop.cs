using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Afloramento de basalto vulcânico sob Valerius Korr (pose de chegada): uma laje central facetada com o topo
    /// plano (onde o joelho e o pé da frente apoiam), um anel de rochas encaixadas na laje, dois "ombros" de pedra
    /// atrás e cascalho baixo que mistura o monte ao chão. Tudo procedural: malhas low-poly com facetas (icosfera
    /// deformada + cortes planares = rocha clivada), sombreamento flat, UV em caixa e material URP/Lit com textura
    /// de basalto gerada em código e veios de lava fracos (emissão baixa). Nenhuma peça flutua: toda base fica
    /// enterrada no chão; nenhuma passa de <see cref="MaxHeightAbovePlateau"/> acima do platô.
    /// </summary>
    public static class VolcanicOutcrop
    {
        public const string RootName = "ValeriusKneelStoneHeap";
        public const string SlabName = "Outcrop_Slab";
        public const float MaxHeightAbovePlateau = 0.42f;
        public static readonly Color VeinColor = new Color(1.0f, 0.36f, 0.06f);
        public const float VeinEmission = 0.5f;

        private static Texture2D _albedo, _emission;
        private static Material _rockMat, _slabMat;

        public sealed class Result
        {
            public Transform Root;
            public MeshCollider SlabCollider;
            public float TopY;
            public readonly List<Transform> Rocks = new List<Transform>();
            /// <summary>Rochas onde dá para cravar espada (anel/ombros), com o topo mundial.</summary>
            public readonly List<(Transform rock, Vector3 top)> SwordSeats = new List<(Transform, Vector3)>();
        }

        /// <param name="groundYAt">Altura do chão em (x,z) (NaN = usa plateauY).</param>
        public static Result Build(Transform parent, Vector3 seat, Vector3 forward, float plateauY, float topAbovePlateau,
            Func<float, float, float> groundYAt, int seed = 2911)
        {
            var res = new Result();
            var root = new GameObject(RootName).transform;
            root.SetParent(parent, false);
            res.Root = root;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            float top = Mathf.Min(topAbovePlateau, MaxHeightAbovePlateau - 0.02f);
            res.TopY = plateauY + top;
            var rng = new System.Random(seed);
            float G(Vector3 p)
            {
                float g = groundYAt != null ? groundYAt(p.x, p.z) : float.NaN;
                return float.IsNaN(g) ? plateauY : g;
            }
            Quaternion frame = Quaternion.LookRotation(forward, Vector3.up);

            // 1) laje central: cobre o joelho de apoio (direita, atrás) e o pé da frente (esquerda, à frente)
            {
                Vector3 c = seat + forward * 0.08f;
                float g = G(c);
                float sink = 0.12f;
                var mesh = FacetedRock(rng, new Vector3(1.4f, 0f, 2.05f), res.TopY - g, sink, flatTop: true, cuts: 5, jag: 0.14f);
                var go = MakeRock(root, SlabName, mesh, SlabMaterial(), new Vector3(c.x, g, c.z), frame * Quaternion.Euler(0f, 9f, 0f));
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                res.SlabCollider = mc;
                res.Rocks.Add(go.transform);
            }

            // 2) anel de rochas encaixadas na borda da laje (mais baixas: a laje é o topo)
            int ring = 10;
            for (int i = 0; i < ring; i++)
            {
                float ang = i * 360f / ring + (float)(rng.NextDouble() - 0.5) * 18f;
                float rad = 0.78f + (float)rng.NextDouble() * 0.18f;
                Vector3 dir = Quaternion.AngleAxis(ang, Vector3.up) * forward;
                // elipse: mais comprida na frente/trás, como a laje
                float stretch = 1f + 0.22f * Mathf.Abs(Vector3.Dot(dir, forward));
                Vector3 c = seat + dir * rad * stretch;
                float g = G(c);
                float h = 0.13f + (float)rng.NextDouble() * 0.15f;
                bool shoulder = ang > 140f && ang < 220f && (i % 2 == 0);
                if (shoulder) h = 0.34f + (float)rng.NextDouble() * 0.05f;
                h = Mathf.Min(h, plateauY + MaxHeightAbovePlateau - 0.01f - g);
                float w = 0.42f + (float)rng.NextDouble() * 0.3f;
                var mesh = FacetedRock(rng, new Vector3(w, 0f, w * (0.7f + (float)rng.NextDouble() * 0.5f)), h, 0.1f, flatTop: false, cuts: 4, jag: 0.22f);
                var go = MakeRock(root, shoulder ? "Outcrop_Shoulder" : "Outcrop_Ring", mesh, RockMaterial(),
                    new Vector3(c.x, g, c.z), Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 10f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 10f));
                res.Rocks.Add(go.transform);
                if (h > 0.2f) res.SwordSeats.Add((go.transform, new Vector3(c.x, g + h * 0.8f, c.z)));
            }

            // 3) cascalho baixo e enterrado: mistura o monte ao chão do platô
            for (int i = 0; i < 16; i++)
            {
                float ang = (float)rng.NextDouble() * 360f;
                float rad = 0.95f + (float)rng.NextDouble() * 0.6f;
                Vector3 c = seat + Quaternion.AngleAxis(ang, Vector3.up) * forward * rad;
                float g = G(c);
                float s = 0.12f + (float)rng.NextDouble() * 0.2f;
                float h = 0.035f + (float)rng.NextDouble() * 0.07f;
                var mesh = FacetedRock(rng, new Vector3(s, 0f, s * (0.6f + (float)rng.NextDouble() * 0.6f)), h, 0.05f, flatTop: false, cuts: 3, jag: 0.25f);
                var go = MakeRock(root, "Outcrop_Scree", mesh, RockMaterial(), new Vector3(c.x, g, c.z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                res.Rocks.Add(go.transform);
            }
            return res;
        }

        private static GameObject MakeRock(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        // ------------------------------------------------------------------ malha
        /// <summary>
        /// Rocha facetada: icosfera (1 subdivisão) com ruído radial + cortes planares (faces clivadas), base enterrada
        /// (<paramref name="sink"/> abaixo de y=0) e, se <paramref name="flatTop"/>, topo cortado num plano em y=height.
        /// Sombreamento flat (vértices por triângulo) e UV em caixa no espaço da malha (metros).
        /// </summary>
        public static Mesh FacetedRock(System.Random rng, Vector3 footprint, float height, float sink, bool flatTop, int cuts, float jag)
        {
            Ico(out var verts, out var tris);
            // ruído radial
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized * (1f + jag * ((float)rng.NextDouble() - 0.5f));
            // cortes planares (clivagem): achatam um lado em uma face reta
            for (int k = 0; k < cuts; k++)
            {
                Vector3 n = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.9f - 0.15f, (float)rng.NextDouble() - 0.5f).normalized;
                float d = 0.72f + (float)rng.NextDouble() * 0.16f;
                for (int i = 0; i < verts.Count; i++)
                {
                    float s = Vector3.Dot(verts[i], n);
                    if (s > d) verts[i] -= n * (s - d);
                }
            }
            // escala: y de [-1,1] → [-sink, height]; base e topo planos
            float h = Mathf.Max(0.02f, height);
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                float y01 = Mathf.InverseLerp(-0.55f, 0.95f, v.y);
                float y = Mathf.Lerp(-sink, h, y01);
                if (flatTop) y = Mathf.Min(y, h - 0.004f * ((i * 7) % 3));
                // a parte de cima afina (rocha assentada, não bola)
                float taper = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(y01));
                verts[i] = new Vector3(v.x * footprint.x * 0.5f * taper, Mathf.Clamp(y, -sink, h), v.z * footprint.z * 0.5f * taper);
            }
            if (flatTop)
            {
                // topo plano largo: tudo acima de 70% da altura vai para o plano (laje onde o joelho apoia)
                for (int i = 0; i < verts.Count; i++)
                    if (verts[i].y > h * 0.6f) verts[i] = new Vector3(verts[i].x * 1.08f, h - 0.004f * ((i * 7) % 3), verts[i].z * 1.08f);
            }
            // flat shading + UV em caixa
            var pos = new List<Vector3>(tris.Count);
            var nor = new List<Vector3>(tris.Count);
            var uv = new List<Vector2>(tris.Count);
            var idx = new List<int>(tris.Count);
            Vector2 off = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            const float tile = 0.55f;
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) continue;
                n.Normalize();
                Vector3 an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                foreach (var p in new[] { a, b, c })
                {
                    Vector2 q = an.y >= an.x && an.y >= an.z ? new Vector2(p.x, p.z) : an.x >= an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    idx.Add(pos.Count);
                    pos.Add(p); nor.Add(n); uv.Add(q / tile + off);
                }
            }
            var mesh = new Mesh { name = "PD_VolcanicRock" };
            mesh.SetVertices(pos);
            mesh.SetNormals(nor);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void Ico(out List<Vector3> v, out List<int> t)
        {
            float p = (1f + Mathf.Sqrt(5f)) / 2f;
            v = new List<Vector3>
            {
                new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            t = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            // 1 subdivisão (80 faces): facetas grandes o bastante para ler como pedra clivada
            var cache = new Dictionary<long, int>();
            var vv = v;
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (cache.TryGetValue(key, out int m)) return m;
                vv.Add(((vv[a] + vv[b]) * 0.5f).normalized);
                cache[key] = vv.Count - 1;
                return vv.Count - 1;
            }
            var nt = new List<int>(t.Count * 4);
            for (int i = 0; i < t.Count; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            t = nt;
        }

        // ------------------------------------------------------------------ material
        public static Material RockMaterial()
        {
            if (_rockMat != null) return _rockMat;
            _rockMat = BuildMaterial("PD_VolcanicBasalt", VeinEmission);
            return _rockMat;
        }

        /// <summary>A laje usa o mesmo basalto com os veios um pouco mais vivos (ela fica sob a lâmina de lava).</summary>
        public static Material SlabMaterial()
        {
            if (_slabMat != null) return _slabMat;
            _slabMat = BuildMaterial("PD_VolcanicBasalt_Slab", VeinEmission * 1.25f);
            return _slabMat;
        }

        private static Material BuildMaterial(string name, float emission)
        {
            EnsureTextures();
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", _albedo);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", _albedo);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.04f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.28f);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", _emission);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", VeinColor * emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        public static Texture2D AlbedoTexture { get { EnsureTextures(); return _albedo; } }
        public static Texture2D EmissionTexture { get { EnsureTextures(); return _emission; } }

        private static float Hash(int x, int y, int s)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + s * 2147483647;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        private static float ValueNoise(float x, float y, int period, int s)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int X(int v) => ((v % period) + period) % period;
            float a = Hash(X(x0), X(y0), s), b = Hash(X(x0 + 1), X(y0), s), c = Hash(X(x0), X(y0 + 1), s), d = Hash(X(x0 + 1), X(y0 + 1), s);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Basalto (fBm tileável, vesículas escuras, tom terroso do bioma) + veios de lava finos e esparsos.</summary>
        private static void EnsureTextures()
        {
            if (_albedo != null && _emission != null) return;
            const int N = 256;
            _albedo = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "PD_Basalt_Albedo", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            _emission = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "PD_Basalt_Veins", wrapMode = TextureWrapMode.Repeat };
            var rng = new System.Random(4127);
            const int cells = 5;
            var pts = new Vector2[cells * cells];
            for (int y = 0; y < cells; y++)
            for (int x = 0; x < cells; x++)
                pts[y * cells + x] = new Vector2((x + (float)rng.NextDouble()) / cells, (y + (float)rng.NextDouble()) / cells);
            var al = new Color[N * N];
            var em = new Color[N * N];
            Color dark = new Color(0.085f, 0.078f, 0.080f), mid = new Color(0.20f, 0.175f, 0.165f), dust = new Color(0.36f, 0.27f, 0.20f);
            for (int py = 0; py < N; py++)
            for (int px = 0; px < N; px++)
            {
                float u = (px + 0.5f) / N, w = (py + 0.5f) / N;
                float n = 0f, amp = 0.5f, tot = 0f;
                for (int o = 0; o < 4; o++)
                {
                    int per = 8 << o;
                    n += ValueNoise(u * per, w * per, per, 11 + o) * amp;
                    tot += amp; amp *= 0.5f;
                }
                n /= tot;
                float speck = ValueNoise(u * 64f, w * 64f, 64, 91);
                float vesicle = speck > 0.82f ? 0.55f : 1f;
                // poeira do platô assentada nas partes claras (mistura o monte ao chão alaranjado)
                float dustAmt = Mathf.Clamp01((ValueNoise(u * 4f, w * 4f, 4, 57) - 0.55f) * 2.2f) * 0.45f;
                Color c = Color.Lerp(dark, mid, Mathf.SmoothStep(0.25f, 0.8f, n)) * vesicle;
                c = Color.Lerp(c, dust, dustAmt);

                // veios: fronteira de Voronoi com distorção, só em parte das células (esparsos e finos)
                float du = 0.03f * Mathf.Sin(w * 6.283f * 2f + Mathf.Sin(u * 6.283f * 3f));
                float dw = 0.03f * Mathf.Sin(u * 6.283f * 2f + Mathf.Cos(w * 6.283f * 3f));
                Vector2 p = new Vector2(u + du, w + dw);
                float f1 = 9f, f2 = 9f; int i1 = 0;
                for (int i = 0; i < pts.Length; i++)
                for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    float d = (p - (pts[i] + new Vector2(ox, oy))).magnitude;
                    if (d < f1) { f2 = f1; f1 = d; i1 = i; } else if (d < f2) f2 = d;
                }
                float edge = f2 - f1;
                bool active = (i1 * 7 + 3) % 3 == 0; // só 1/3 das fronteiras tem veio (fraco e esparso)
                float core = active ? Mathf.Clamp01(1f - edge / 0.006f) : 0f;
                float halo = active ? Mathf.Clamp01(1f - edge / 0.03f) : 0f;
                float flicker = 0.55f + 0.45f * ValueNoise(u * 16f, w * 16f, 16, 23);
                Color e = (new Color(1f, 0.7f, 0.3f) * core + VeinColor * (halo * halo * 0.35f)) * flicker;
                e.a = 1f;
                em[py * N + px] = e;
                c = Color.Lerp(c, new Color(0.30f, 0.09f, 0.03f), halo * halo * 0.6f);
                c = Color.Lerp(c, new Color(0.75f, 0.35f, 0.1f), core * 0.6f);
                c.a = 1f;
                al[py * N + px] = c;
            }
            _albedo.SetPixels(al); _albedo.Apply(true, false);
            _emission.SetPixels(em); _emission.Apply(true, false);
        }
    }
}
