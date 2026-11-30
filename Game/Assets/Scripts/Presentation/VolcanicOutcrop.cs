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
        public const float VeinEmission = 0.45f;

        private static Texture2D _albedo, _emission, _normal;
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
            Ico(out var verts, out var tris, 2);
            // silhueta natural: lóbulos de baixa frequência + irregularidade média (não é bola nem poliedro regular)
            var dirs = new Vector3[5]; var fr = new float[5]; var ph = new float[5]; var am = new float[5];
            for (int k = 0; k < 5; k++)
            {
                dirs[k] = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).normalized;
                fr[k] = k < 2 ? 1.6f + (float)rng.NextDouble() : 4f + (float)rng.NextDouble() * 3f;
                ph[k] = (float)rng.NextDouble() * 6.283f;
                am[k] = (k < 2 ? 0.4f : 0.12f) * (flatTop ? 0.6f : 1f);
            }
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                float n = 0f;
                for (int k = 0; k < 5; k++) n += am[k] * Mathf.Sin(Vector3.Dot(v, dirs[k]) * fr[k] + ph[k]);
                verts[i] = v * (1f + jag * n * 0.6f + jag * 0.25f * ((float)rng.NextDouble() - 0.5f));
            }
            // clivagens planares (faces retas de basalto) — várias e de tamanhos diferentes
            int nc = cuts + 6;
            for (int k = 0; k < nc; k++)
            {
                Vector3 n = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.9f - 0.2f, (float)rng.NextDouble() - 0.5f).normalized;
                // laje (topo plano): clivagens mais rasas para não comer a área onde o joelho e o pé da frente apoiam
                float d = flatTop ? 0.66f + (float)rng.NextDouble() * 0.22f : 0.45f + (float)rng.NextDouble() * 0.35f;
                for (int i = 0; i < verts.Count; i++)
                {
                    float sd = Vector3.Dot(verts[i], n);
                    if (sd > d) verts[i] -= n * (sd - d);
                }
            }
            // escala: y de [-1,1] → [-sink, height]; base enterrada e topo opcional plano
            float h = Mathf.Max(0.02f, height);
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                float y01 = Mathf.InverseLerp(-0.55f, 0.95f, v.y);
                float y = Mathf.Lerp(-sink, h, y01);
                float taper = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(y01));
                verts[i] = new Vector3(v.x * footprint.x * 0.5f * taper, Mathf.Clamp(y, -sink, h), v.z * footprint.z * 0.5f * taper);
            }
            if (flatTop)
            {
                // topo plano largo (onde o joelho e o pé apoiam), com micro-desnível natural (±6 mm)
                for (int i = 0; i < verts.Count; i++)
                    if (verts[i].y > h * 0.6f)
                    {
                        float wob = 0.006f * Mathf.Sin(verts[i].x * 23f + verts[i].z * 17f);
                        verts[i] = new Vector3(verts[i].x * 1.08f, h - 0.008f + wob, verts[i].z * 1.08f);
                    }
            }
            // normais com grupos de suavização (arestas de clivagem vivas, faces levemente curvas = pedra, não low-poly)
            var faceN = new Vector3[tris.Count / 3];
            var vFaces = new List<int>[verts.Count];
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 fn = Vector3.Cross(verts[tris[t + 1]] - verts[tris[t]], verts[tris[t + 2]] - verts[tris[t]]);
                faceN[t / 3] = fn; // área embutida
                for (int c = 0; c < 3; c++) (vFaces[tris[t + c]] ??= new List<int>()).Add(t / 3);
            }
            const float smoothCos = 0.94f; // ~20°: arestas de clivagem vivas, micro-curvatura só dentro da face
            var pos = new List<Vector3>(tris.Count);
            var nor = new List<Vector3>(tris.Count);
            var uv = new List<Vector2>(tris.Count);
            var idx = new List<int>(tris.Count);
            Vector2 off = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            const float tile = 0.7f;
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 fn = faceN[t / 3];
                if (fn.sqrMagnitude < 1e-12f) continue;
                Vector3 fnn = fn.normalized;
                Vector3 an = new Vector3(Mathf.Abs(fnn.x), Mathf.Abs(fnn.y), Mathf.Abs(fnn.z));
                for (int c = 0; c < 3; c++)
                {
                    int vi = tris[t + c];
                    Vector3 sum = Vector3.zero;
                    foreach (int f in vFaces[vi])
                    {
                        Vector3 o = faceN[f];
                        if (o.sqrMagnitude < 1e-12f) continue;
                        if (Vector3.Dot(o.normalized, fnn) >= smoothCos) sum += o;
                    }
                    Vector3 p = verts[vi];
                    Vector2 q = an.y >= an.x && an.y >= an.z ? new Vector2(p.x, p.z) : an.x >= an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    idx.Add(pos.Count);
                    pos.Add(p); nor.Add(sum.sqrMagnitude > 1e-12f ? sum.normalized : fnn); uv.Add(q / tile + off);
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

        private static void Ico(out List<Vector3> v, out List<int> t, int subdivisions = 1)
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
            // subdivisões: 2 = 320 faces (detalhe suficiente para a silhueta irregular)
            var vv = v;
            for (int sdv = 0; sdv < subdivisions; sdv++)
            {
                var cache = new Dictionary<long, int>();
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
            _slabMat = BuildMaterial("PD_VolcanicBasalt_Slab", VeinEmission * 1.1f);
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
            if (m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", _normal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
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

        /// <summary>
        /// Basalto (fBm tileável, vesículas, micro-grão, poeira do bioma) + normal map procedural (grão, poros e fraturas)
        /// + veios de lava RAROS e finos: só alguns trechos de fratura acendem, com brilho baixo.
        /// </summary>
        private static void EnsureTextures()
        {
            if (_albedo != null && _emission != null && _normal != null) return;
            const int N = 512;
            _albedo = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "PD_Basalt_Albedo", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            _emission = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "PD_Basalt_Veins", wrapMode = TextureWrapMode.Repeat };
            _normal = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { name = "PD_Basalt_Normal", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var rng = new System.Random(4127);
            const int cells = 6;
            var pts = new Vector2[cells * cells];
            for (int y = 0; y < cells; y++)
            for (int x = 0; x < cells; x++)
                pts[y * cells + x] = new Vector2((x + (float)rng.NextDouble()) / cells, (y + (float)rng.NextDouble()) / cells);
            var al = new Color[N * N];
            var em = new Color[N * N];
            var hgt = new float[N * N];
            Color dark = new Color(0.10f, 0.092f, 0.090f), mid = new Color(0.25f, 0.215f, 0.195f), dust = new Color(0.40f, 0.31f, 0.23f);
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
                float micro = ValueNoise(u * 128f, w * 128f, 128, 77) * 0.6f + ValueNoise(u * 256f, w * 256f, 256, 78) * 0.4f;
                float speck = ValueNoise(u * 64f, w * 64f, 64, 91);
                float pit = Mathf.Clamp01((speck - 0.78f) / 0.14f);
                float vesicle = Mathf.Lerp(1f, 0.55f, pit);
                float dustAmt = Mathf.Clamp01((ValueNoise(u * 4f, w * 4f, 4, 57) - 0.55f) * 2.2f) * 0.45f;
                Color c = Color.Lerp(dark, mid, Mathf.SmoothStep(0.25f, 0.8f, n)) * vesicle * (0.86f + 0.28f * micro);
                c = Color.Lerp(c, dust, dustAmt);

                // fraturas: fronteira de Voronoi distorcida (relevo em todas; brilho só em poucas)
                float du = 0.03f * Mathf.Sin(w * 6.283f * 2f + Mathf.Sin(u * 6.283f * 3f)) + 0.012f * (ValueNoise(u * 32f, w * 32f, 32, 5) - 0.5f);
                float dw = 0.03f * Mathf.Sin(u * 6.283f * 2f + Mathf.Cos(w * 6.283f * 3f)) + 0.012f * (ValueNoise(u * 32f, w * 32f, 32, 6) - 0.5f);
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
                // fraturas em relevo só em parte das fronteiras (máscara própria), senão vira grade
                bool cracked = ((i1 * 7 + 2) % 3) == 0;
                float crackMask = Mathf.Clamp01((ValueNoise(u * 2f, w * 2f, 2, 33) - 0.35f) * 3f);
                float groove = cracked ? Mathf.Clamp01(1f - edge / 0.006f) * crackMask : 0f;
                // veio aceso: só ~1 em 6 células E só onde a máscara de baixa frequência deixa (trechos curtos, não grade)
                bool active = ((i1 * 13 + 5) % 4) == 0;
                float mask = Mathf.Clamp01((ValueNoise(u * 3f, w * 3f, 3, 61) - 0.5f) * 5f);
                float core = active ? Mathf.Clamp01(1f - edge / 0.0055f) * mask : 0f;
                float halo = active ? Mathf.Clamp01(1f - edge / 0.016f) * mask : 0f;
                float flicker = 0.6f + 0.4f * ValueNoise(u * 16f, w * 16f, 16, 23);
                Color e = (new Color(1f, 0.62f, 0.25f) * core + VeinColor * (halo * halo * 0.18f)) * flicker;
                e.a = 1f;
                em[py * N + px] = e;
                c *= 1f - groove * 0.35f;
                c = Color.Lerp(c, new Color(0.24f, 0.08f, 0.03f), halo * halo * 0.35f);
                c = Color.Lerp(c, new Color(0.6f, 0.28f, 0.08f), core * 0.4f);
                c.a = 1f;
                al[py * N + px] = c;
                hgt[py * N + px] = n * 0.7f + micro * 0.22f - pit * 0.3f - groove * 0.4f;
            }
            // normal map (Sobel do relevo, tileável). URP desempacota x = r·a → A = 1, textura linear.
            var nm = new Color[N * N];
            const float strength = 3.2f;
            for (int py = 0; py < N; py++)
            for (int px = 0; px < N; px++)
            {
                int xm = (px + N - 1) % N, xp = (px + 1) % N, ym = (py + N - 1) % N, yp = (py + 1) % N;
                float dx = (hgt[py * N + xp] - hgt[py * N + xm]) * 2f + (hgt[ym * N + xp] - hgt[ym * N + xm]) + (hgt[yp * N + xp] - hgt[yp * N + xm]);
                float dy = (hgt[yp * N + px] - hgt[ym * N + px]) * 2f + (hgt[yp * N + xm] - hgt[ym * N + xm]) + (hgt[yp * N + xp] - hgt[ym * N + xp]);
                Vector3 v = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                nm[py * N + px] = new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f);
            }
            _albedo.SetPixels(al); _albedo.Apply(true, false);
            _emission.SetPixels(em); _emission.Apply(true, false);
            _normal.SetPixels(nm); _normal.Apply(true, false);
        }

        public static Texture2D NormalTexture { get { EnsureTextures(); return _normal; } }
    }
}
