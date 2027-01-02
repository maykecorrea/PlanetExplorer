using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// ZONA A v2 — vegetação seca procedural (sem textura, sem IA): malhas geradas aqui (tufo de capim curto, capim alto,
    /// arbusto seco galhudo, graveto caído, pedrinha) + espalhamento assado sobre o campo de altura num .bytes,
    /// desenhado em runtime por <see cref="KharDunZoneAVegetation"/> (GPU instancing, culling por pedaço, LOD por densidade).
    /// A máscara das manchas de capim é a MESMA do shader DryEarth (macro em 2 escalas), então o capim 3D nasce onde o
    /// chão já é capim.
    /// </summary>
    public static partial class KharDunPhase1EnvironmentPass
    {
        public const string ZoneAVegShaderPath = "Assets/Resources/Shaders/Environment/PD_KharDunDryVegetation.shader";
        public const string ZoneAVegDataPath = "Assets/Resources/Meshes/KharDun/ZoneA/ZoneA_Vegetation.bytes";


        // ------------------------------------------------------------------ malhas
        private sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<int> T = new List<int>();
            public int Add(Vector3 v, Vector3 n, Color c) { V.Add(v); N.Add(n); C.Add(c); return V.Count - 1; }
            public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }
            public Mesh Build(string name, bool recalcNormals = false)
            {
                var m = new Mesh { name = name };
                m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetTriangles(T, 0);
                if (recalcNormals) m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        private static Color Lin(float r, float g, float b, float a) => new Color(r, g, b, a).linear.WithAlpha(a);

        /// <summary>Lâmina curva e afilada (faixa de 4 segmentos), base escura -> ponta palha. Alfa = 0 base .. 1 ponta.</summary>
        private static void Blade(MB mb, System.Random r, Vector3 root, float yaw, float height, float lean, float width,
            Color baseC, Color tipC)
        {
            const int seg = 4;
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized;
            int prevL = -1, prevR = -1;
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                Vector3 p = root + Vector3.up * (height * t) + fwd * (lean * t * t * height);
                float w = width * (1f - t) * (1f - t * 0.2f);
                Vector3 n = Vector3.Lerp(-fwd, Vector3.up, 0.65f).normalized;
                Color c = Color.Lerp(baseC, tipC, Mathf.SmoothStep(0f, 1f, t));
                c.a = t;
                if (i == seg)
                {
                    int tip = mb.Add(p, n, c);
                    mb.Tri(prevL, prevR, tip);
                }
                else
                {
                    int l = mb.Add(p - side * w * 0.5f, n, c);
                    int rr = mb.Add(p + side * w * 0.5f, n, c);
                    if (prevL >= 0) { mb.Tri(prevL, prevR, rr); mb.Tri(prevL, rr, l); }
                    prevL = l; prevR = rr;
                }
            }
        }

        private static float Rf(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        /// <summary>Galho = prisma triangular afilado em segmentos (curva leve), recursivo.</summary>
        private static void Branch(MB mb, System.Random r, Vector3 p0, Vector3 dir, float len, float rad, int depth, Color c0, Color c1, float a0)
        {
            const int seg = 3;
            Vector3 d = dir.normalized;
            Vector3 up = Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 s1 = Vector3.Cross(d, up).normalized, s2 = Vector3.Cross(d, s1).normalized;
            int[] prev = null;
            Vector3 p = p0;
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                float rr = rad * (1f - t * 0.75f);
                Color c = Color.Lerp(c0, c1, t);
                c.a = Mathf.Clamp01(a0 + t * 0.25f);
                var ring = new int[3];
                for (int k = 0; k < 3; k++)
                {
                    float an = k * 2.0944f;
                    Vector3 o = s1 * Mathf.Cos(an) + s2 * Mathf.Sin(an);
                    ring[k] = mb.Add(p + o * rr, o, c);
                }
                if (prev != null)
                    for (int k = 0; k < 3; k++)
                    {
                        int k2 = (k + 1) % 3;
                        mb.Tri(prev[k], ring[k], ring[k2]); mb.Tri(prev[k], ring[k2], prev[k2]);
                    }
                prev = ring;
                if (i < seg)
                {
                    d = (d + new Vector3(Rf(r, -0.25f, 0.25f), Rf(r, -0.05f, 0.2f), Rf(r, -0.25f, 0.25f))).normalized;
                    p += d * (len / seg);
                }
            }
            if (depth <= 0) return;
            int kids = depth >= 2 ? r.Next(2, 4) : r.Next(1, 3);
            for (int k = 0; k < kids; k++)
            {
                float t = Rf(r, 0.45f, 0.9f);
                Vector3 bp = Vector3.Lerp(p0, p, t);
                Vector3 nd = (d + new Vector3(Rf(r, -0.9f, 0.9f), Rf(r, 0.0f, 0.5f), Rf(r, -0.9f, 0.9f))).normalized;
                Branch(mb, r, bp, nd, len * Rf(r, 0.45f, 0.65f), rad * 0.55f, depth - 1, Color.Lerp(c0, c1, t), c1, a0 + 0.25f);
            }
        }

        // v2.2: paletas de capim (pedido do Mayke: palha, oliva, marrom seco e alguns tufos mais verdes)
        private static readonly string[] GrassPalNames = { "Palha", "Oliva", "Marrom", "Verde" };
        private static Color GrassTip(int p) => p switch
        {
            0 => Lin(0.90f, 0.78f, 0.48f, 1f),
            1 => Lin(0.64f, 0.64f, 0.36f, 1f),
            2 => Lin(0.70f, 0.50f, 0.32f, 1f),
            _ => Lin(0.50f, 0.66f, 0.30f, 1f),
        };
        private static Color GrassBase(int p) => p switch
        {
            0 => Lin(0.48f, 0.38f, 0.22f, 0f),
            1 => Lin(0.33f, 0.32f, 0.18f, 0f),
            2 => Lin(0.36f, 0.26f, 0.16f, 0f),
            _ => Lin(0.24f, 0.33f, 0.14f, 0f),
        };

        private static Mesh MakeGrassTuft(int seed, bool tall, int pal)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            int blades = tall ? 16 : 24;
            float spread = tall ? 0.18f : 0.26f;
            for (int i = 0; i < blades; i++)
            {
                float ang = Rf(r, 0f, 360f);
                float rad = spread * Mathf.Sqrt((float)r.NextDouble());
                Vector3 root = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * rad;
                // lâminas do meio mais altas (tufo em cúpula), as de fora curtas e deitadas
                float centre = 1f - rad / spread;
                float h = (tall ? Rf(r, 0.65f, 1.25f) : Rf(r, 0.22f, 0.58f)) * Mathf.Lerp(0.65f, 1.1f, centre);
                float lean = Rf(r, 0.2f, tall ? 0.5f : 0.75f) * Mathf.Lerp(1.4f, 0.8f, centre);
                float w = tall ? Rf(r, 0.03f, 0.05f) : Rf(r, 0.035f, 0.065f);
                // variação dentro do tufo: algumas lâminas puxam para outra paleta / mais claras / mais secas
                int other = r.NextDouble() < 0.25 ? (pal + 1 + r.Next(2)) % 3 : pal;
                float bright = Rf(r, 0.82f, 1.15f);
                Color tip = Color.Lerp(GrassTip(pal), GrassTip(other), 0.5f) * bright; tip.a = 1f;
                Color bas = GrassBase(pal) * Rf(r, 0.85f, 1.1f); bas.a = 0f;
                Blade(mb, r, root, ang + Rf(r, -25f, 25f), h, lean, w, bas, tip);
            }
            return mb.Build($"ZA_Veg_Grass{(tall ? "Tall" : "Short")}_{GrassPalNames[pal]}");
        }

        /// <summary>Icosfera (opcionalmente subdividida) deformada: pedra, seixo, crânio.</summary>
        private static void Ico(MB mb, System.Random r, Vector3 c, float rad, Vector3 sc, Color col, float jitter, int subdiv, float alpha)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3> { new Vector3(-1,t,0), new Vector3(1,t,0), new Vector3(-1,-t,0), new Vector3(1,-t,0), new Vector3(0,-1,t), new Vector3(0,1,t),
                                        new Vector3(0,-1,-t), new Vector3(0,1,-t), new Vector3(t,0,-1), new Vector3(t,0,1), new Vector3(-t,0,-1), new Vector3(-t,0,1) };
            var tri = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < subdiv; s++)
            {
                var mid = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(k, out int m)) return m;
                    v.Add((v[a] + v[b]) * 0.5f); mid[k] = v.Count - 1; return v.Count - 1;
                }
                var nt = new List<int>(tri.Count * 4);
                for (int i = 0; i < tri.Count; i += 3)
                {
                    int a = tri[i], b = tri[i + 1], cc = tri[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, cc), ca = Mid(cc, a);
                    nt.AddRange(new[] { a, ab, ca, b, bc, ab, cc, ca, bc, ab, bc, ca });
                }
                tri = nt;
            }
            var idx = new int[v.Count];
            float ox = Rf(r, 0f, 50f), oz = Rf(r, 0f, 50f);
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 d = v[i].normalized;
                float n = KharDunZoneAHeightField.Noise01(d.x * 1.7f + ox, d.z * 1.7f + d.y * 1.3f + oz) - 0.5f;
                Vector3 p = Vector3.Scale(d * (1f + n * jitter * 2f + Rf(r, -jitter, jitter) * 0.3f), sc) * rad;
                p.y = Mathf.Max(p.y, -rad * sc.y * 0.3f) + rad * sc.y * 0.15f; // base achatada/enterrada
                float shade = Mathf.Lerp(0.72f, 1.12f, Mathf.Clamp01(d.y * 0.5f + 0.5f));
                Color cc = col * shade; cc.a = alpha;
                idx[i] = mb.Add(c + p, d, cc);
            }
            for (int i = 0; i < tri.Count; i += 3) mb.Tri(idx[tri[i]], idx[tri[i + 1]], idx[tri[i + 2]]);
        }

        // OBSOLETO no jogo: em runtime os tipos 'Arbusto seco *' sao redirecionados para o DesertShrubKit (Blender, BlenderSource/Scripts/desert_shrubs).
        // Esta malha antiga (galho de palito + triangulos chapados) so permanece como reserva caso o kit nao carregue.
        private static Mesh MakeShrub(int seed, int variant)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            Color c0 = Lin(0.34f, 0.27f, 0.20f, 0f), c1 = Lin(0.62f, 0.52f, 0.40f, 0f);
            int stems = r.Next(7, 11);
            for (int i = 0; i < stems; i++)
            {
                float ang = i * (360f / stems) + Rf(r, -18f, 18f);
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, 1f, Rf(r, 0.4f, 1.0f));
                Branch(mb, r, new Vector3(Rf(r, -0.08f, 0.08f), -0.02f, Rf(r, -0.08f, 0.08f)), dir, Rf(r, 0.6f, 1.0f), 0.03f, 2, c0, c1, 0f);
            }
            // folhagem seca presa nas pontas: palha/oliva (variante 0) ou ferrugem/marrom (variante 1)
            int nv = mb.V.Count;
            for (int i = 0; i < 220; i++)
            {
                int vi = r.Next(nv / 3, nv);
                Vector3 p = mb.V[vi];
                if (p.y < 0.2f) continue;
                Vector3 a = new Vector3(Rf(r, -1f, 1f), Rf(r, -0.3f, 0.6f), Rf(r, -1f, 1f)).normalized * Rf(r, 0.06f, 0.10f);
                Vector3 b = Vector3.Cross(a, Vector3.up).normalized * Rf(r, 0.03f, 0.05f);
                float k = (float)r.NextDouble();
                Color lc = variant == 0
                    ? (k < 0.5f ? Lin(0.74f, 0.62f, 0.36f, 0.8f) : (k < 0.85f ? Lin(0.54f, 0.54f, 0.30f, 0.8f) : Lin(0.46f, 0.58f, 0.28f, 0.8f)))
                    : (k < 0.55f ? Lin(0.66f, 0.40f, 0.22f, 0.8f) : Lin(0.54f, 0.42f, 0.28f, 0.8f));
                lc *= Rf(r, 0.85f, 1.12f); lc.a = 0.8f;
                Vector3 n = Vector3.Cross(a, b).normalized;
                int i0 = mb.Add(p, n, lc), i1 = mb.Add(p + a + b, n, lc), i2 = mb.Add(p + a - b, n, lc);
                mb.Tri(i0, i1, i2);
            }
            return mb.Build(variant == 0 ? "ZA_Veg_DryShrub_A" : "ZA_Veg_DryShrub_B");
        }

        private static Mesh MakeTwig(int seed)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            Color c0 = Lin(0.42f, 0.33f, 0.24f, 0.7f), c1 = Lin(0.62f, 0.52f, 0.40f, 0.7f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p0 = new Vector3(Rf(r, -0.3f, 0.3f), 0.015f, Rf(r, -0.3f, 0.3f));
                Vector3 dir = Quaternion.Euler(0f, Rf(r, 0f, 360f), 0f) * new Vector3(1f, 0.02f, 0f);
                Branch(mb, r, p0, dir, Rf(r, 0.35f, 0.8f), 0.016f, i == 0 ? 1 : 0, c0, c1, 0.7f);
            }
            for (int i = 0; i < mb.V.Count; i++) { var v = mb.V[i]; v.y = Mathf.Min(v.y, 0.06f); mb.V[i] = v; var c = mb.C[i]; c.a = 0.7f; mb.C[i] = c; }
            return mb.Build("ZA_Veg_Twig");
        }

        private static Color StoneCol(System.Random r)
        {
            float g = Rf(r, 0.30f, 0.42f), warm = Rf(r, 0.3f, 1f);
            return Lin(g * Mathf.Lerp(1.0f, 1.12f, warm), g * Mathf.Lerp(0.97f, 0.98f, warm), g * Mathf.Lerp(0.92f, 0.80f, warm), 0.7f);
        }

        private static Mesh MakePebbles(int seed)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            for (int s = 0; s < 6; s++)
            {
                Vector3 c = s == 0 ? Vector3.zero : new Vector3(Rf(r, -0.5f, 0.5f), 0f, Rf(r, -0.5f, 0.5f));
                float rad = s == 0 ? Rf(r, 0.12f, 0.18f) : Rf(r, 0.04f, 0.1f);
                Ico(mb, r, c, rad, new Vector3(Rf(r, 0.8f, 1.25f), Rf(r, 0.45f, 0.7f), Rf(r, 0.8f, 1.25f)), StoneCol(r), 0.18f, 0, 0.7f);
            }
            return mb.Build("ZA_Veg_Pebbles", recalcNormals: true);
        }

        /// <summary>Grupo de 3–6 pedras de tamanhos variados (uma grande + menores encostadas), bem arredondadas.</summary>
        private static Mesh MakeRockGroup(int seed)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            Ico(mb, r, Vector3.zero, Rf(r, 0.38f, 0.5f), new Vector3(Rf(r, 1.0f, 1.35f), Rf(r, 0.6f, 0.85f), Rf(r, 0.85f, 1.15f)), StoneCol(r), 0.22f, 1, 0.7f);
            int n = r.Next(2, 6);
            for (int i = 0; i < n; i++)
            {
                float a = Rf(r, 0f, Mathf.PI * 2f), d = Rf(r, 0.45f, 0.95f);
                Vector3 c = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                Ico(mb, r, c, Rf(r, 0.1f, 0.28f), new Vector3(Rf(r, 0.85f, 1.3f), Rf(r, 0.5f, 0.85f), Rf(r, 0.85f, 1.3f)), StoneCol(r), 0.2f, 1, 0.7f);
            }
            return mb.Build($"ZA_Veg_RockGroup_{seed}", recalcNormals: true);
        }

        /// <summary>Ossada ressecada: espinha, costelas em arco, crânio e um osso longo (cor de osso velho).</summary>
        private static Mesh MakeBones(int seed)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            Color b0 = Lin(0.86f, 0.80f, 0.68f, 0.7f), b1 = Lin(0.74f, 0.68f, 0.57f, 0.7f);
            Branch(mb, r, new Vector3(-0.55f, 0.05f, 0f), new Vector3(1f, 0.03f, 0f), 1.1f, 0.035f, 0, b0, b1, 0.7f);
            for (int i = 0; i < 6; i++)
            {
                float x = -0.4f + i * 0.14f, sz = Mathf.Lerp(1f, 0.7f, i / 5f);
                foreach (float side in new[] { -1f, 1f })
                {
                    if (r.NextDouble() < 0.18) continue; // costela faltando
                    var pts = new[] { new Vector3(x, 0.05f, 0f), new Vector3(x + 0.03f, 0.20f * sz, side * 0.17f * sz),
                                      new Vector3(x + 0.06f, 0.14f * sz, side * 0.36f * sz), new Vector3(x + 0.08f, 0.02f, side * 0.46f * sz) };
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 d = pts[k + 1] - pts[k];
                        Branch(mb, r, pts[k], d, d.magnitude, 0.017f, 0, b0, b1, 0.7f);
                    }
                }
            }
            Ico(mb, r, new Vector3(0.72f, 0.02f, 0.05f), 0.13f, new Vector3(1.35f, 0.85f, 1.0f), b0, 0.12f, 1, 0.7f);
            Vector3 lb = new Vector3(0.1f, 0.03f, 0.75f), ld = new Vector3(1f, 0f, 0.35f).normalized;
            Branch(mb, r, lb, ld, 0.6f, 0.03f, 0, b0, b1, 0.7f);
            Ico(mb, r, lb, 0.05f, Vector3.one, b0, 0.1f, 0, 0.7f);
            Ico(mb, r, lb + ld * 0.6f, 0.045f, Vector3.one, b0, 0.1f, 0, 0.7f);
            return mb.Build("ZA_Veg_Bones", recalcNormals: true);
        }

        // ------------------------------------------------------------------ materiais
        private static Material VegMaterial(string name, float fadeStart, float fadeEnd, float wind, float trans)
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(ZoneAVegShaderPath);
            if (sh == null || ShaderUtil.ShaderHasError(sh)) { Debug.LogError("[ZonaA] shader de vegetação com erro"); sh = Shader.Find("Universal Render Pipeline/Simple Lit"); }
            string path = $"{ZoneAMatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            if (m.shader != sh) m.shader = sh;
            m.enableInstancing = true;
            m.SetFloat("_FadeStart", fadeStart); m.SetFloat("_FadeEnd", fadeEnd);
            m.SetFloat("_WindStrength", wind); m.SetFloat("_Translucency", trans);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ máscara de capim (igual ao shader DryEarth)
        private sealed class GrassMask
        {
            private readonly Texture2D _macro;
            private readonly float _scale, _cover;
            public GrassMask(Material ground)
            {
                _scale = ground != null && ground.HasProperty("_MacroScale") ? ground.GetFloat("_MacroScale") : 64f;
                _cover = ground != null && ground.HasProperty("_GrassCover") ? ground.GetFloat("_GrassCover") : 0.5f;
                string file = Path.Combine(Application.dataPath, "..", ZoneATexDir, "zoneA_macro_noise.png");
                _macro = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                if (File.Exists(file)) _macro.LoadImage(File.ReadAllBytes(file));
            }
            private static Vector2 Rot(Vector2 p, float a) { float s = Mathf.Sin(a), c = Mathf.Cos(a); return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y); }
            public float At(float x, float z)
            {
                var p = new Vector2(x, z);
                Color m1 = _macro.GetPixelBilinear(p.x / _scale, p.y / _scale);
                Vector2 q = Rot(p, 1.1f) / (_scale * 0.29f) + new Vector2(0.37f, 0.37f);
                Color m2 = _macro.GetPixelBilinear(q.x, q.y);
                float g = m1.g * 0.70f + m2.r * 0.45f - 0.575f + _cover * 0.9f - 0.45f;
                return Mathf.Clamp01(g * 4f + 0.5f);
            }
            public void Dispose() { if (_macro != null) UnityEngine.Object.DestroyImmediate(_macro); }
        }

        // ------------------------------------------------------------------ espalhamento
        private struct Blocker { public Vector2 C; public float R; }

        private static List<Blocker> CollectVegBlockers(Transform zoneRoot)
        {
            var list = new List<Blocker>();
            void AddFrom(Transform t)
            {
                foreach (Transform ch in t)
                {
                    var b = RendererBounds(ch.gameObject, out bool any);
                    if (!any) continue;
                    float r = Mathf.Max(b.extents.x, b.extents.z);
                    if (r > 25f) continue; // raízes enormes (chão/montanha)
                    list.Add(new Blocker { C = new Vector2(b.center.x, b.center.z), R = r * 0.85f + 0.3f });
                }
            }
            foreach (var rn in ZoneAPropRoots) { var go = GameObject.Find(rn); if (go != null) AddFrom(go.transform); }
            if (zoneRoot != null)
                foreach (Transform grp in zoneRoot)
                    if (grp.name.StartsWith("ZA_Composicoes") || grp.name.StartsWith("ZA_Nave") || grp.name.StartsWith("ZA_Cristais") || grp.name.StartsWith("ZA_Fogueira"))
                        AddFrom(grp);
            return list;
        }

        private static bool Blocked(List<Blocker> bl, float x, float z, float pad)
        {
            for (int i = 0; i < bl.Count; i++)
            {
                float dx = x - bl[i].C.x, dz = z - bl[i].C.y, rr = bl[i].R + pad;
                if (dx * dx + dz * dz < rr * rr) return true;
            }
            return false;
        }

        // Tipos (índice no .bytes): 0–3 capim curto (palha/oliva/marrom/verde), 4–5 capim alto (palha/oliva),
        // 6–7 arbustos secos (A palha-oliva, B ferrugem), 8 graveto, 9 pedrinhas, 10–11 grupos de pedras, 12 ossada
        private const int VegTypeCount = 13;

        private static void BuildZoneAVegetation(KharDunZoneAHeightField hf, Transform root, Material ground)
        {
            foreach (var old in new[] { "ZA_Veg_GrassShort", "ZA_Veg_GrassTall", "ZA_Veg_DryShrub" })
                if (AssetDatabase.LoadAssetAtPath<Mesh>($"{ZoneAMeshDir}/{old}.asset") != null) AssetDatabase.DeleteAsset($"{ZoneAMeshDir}/{old}.asset");
            var meshes = new Mesh[VegTypeCount];
            for (int p = 0; p < 4; p++)
                meshes[p] = PersistMesh(MakeGrassTuft(101 + p * 17, false, p), $"{ZoneAMeshDir}/ZA_Veg_GrassShort_{GrassPalNames[p]}.asset");
            meshes[4] = PersistMesh(MakeGrassTuft(202, true, 0), $"{ZoneAMeshDir}/ZA_Veg_GrassTall_Palha.asset");
            meshes[5] = PersistMesh(MakeGrassTuft(219, true, 1), $"{ZoneAMeshDir}/ZA_Veg_GrassTall_Oliva.asset");
            meshes[6] = PersistMesh(MakeShrub(303, 0), $"{ZoneAMeshDir}/ZA_Veg_DryShrub_A.asset");
            meshes[7] = PersistMesh(MakeShrub(331, 1), $"{ZoneAMeshDir}/ZA_Veg_DryShrub_B.asset");
            meshes[8] = PersistMesh(MakeTwig(404), $"{ZoneAMeshDir}/ZA_Veg_Twig.asset");
            meshes[9] = PersistMesh(MakePebbles(505), $"{ZoneAMeshDir}/ZA_Veg_Pebbles.asset");
            meshes[10] = PersistMesh(MakeRockGroup(606), $"{ZoneAMeshDir}/ZA_Veg_RockGroup_606.asset");
            meshes[11] = PersistMesh(MakeRockGroup(617), $"{ZoneAMeshDir}/ZA_Veg_RockGroup_617.asset");
            meshes[12] = PersistMesh(MakeBones(707), $"{ZoneAMeshDir}/ZA_Veg_Bones.asset");
            var mGrass = VegMaterial("Mat_ZoneA_Veg_Grass", 56f, 74f, 0.10f, 0.40f);
            var mShrub = VegMaterial("Mat_ZoneA_Veg_Shrub", 95f, 120f, 0.05f, 0.20f);
            var mGround = VegMaterial("Mat_ZoneA_Veg_Ground", 48f, 62f, 0f, 0f);
            var mRock = VegMaterial("Mat_ZoneA_Veg_Rock", 90f, 112f, 0f, 0f);

            var bl = CollectVegBlockers(root);
            var mask = new GrassMask(ground);
            var per = new List<List<KharDunZoneAVegetation.Instance>>();
            for (int i = 0; i < VegTypeCount; i++) per.Add(new List<KharDunZoneAVegetation.Instance>());
            var rng = new System.Random(2911);
            float x0 = -6f, z0 = -6f, x1 = hf.Wm + 6f, z1 = hf.Hm + 6f;
            Vector2 ship = hf.ShipXZ, cave = hf.CaveXZ;
            float N01(float x, float z) => KharDunZoneAHeightField.Noise01(x, z);

            // TOUCEIRAS: máscara do chão (manchas grandes) + ruído de 2 escalas => bem denso em umas áreas, terra nua em outras
            float Clump(float x, float z)
            {
                float c = (mask.At(x, z) - 0.5f) * 0.9f + (N01(x / 5.5f + 13.1f, z / 5.5f - 7.3f) - 0.5f) * 2.4f
                        + (N01(x / 1.9f - 3.7f, z / 1.9f + 5.9f) - 0.5f) * 1.1f + 0.02f;
                return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c + 0.12f) / 0.45f));
            }

            // TRILHA gasta (nave -> caverna): quase sem capim no miolo, ondulando
            float T = KharDunCenarioAGridData.TileSizeMeters;
            Vector2 W(int gx, int gy) => new Vector2(gx * T + T * 0.5f, (KharDunCenarioAGridData.Height - 1 - gy) * T + T * 0.5f);
            var trail = new[] { W(13, 22), W(19, 21), W(26, 20), W(36, 21), W(46, 20), W(54, 20), W(58, 17), W(59, 12), W(63, 12), W(67, 10) };
            float TrailOpen(float x, float z)
            {
                var p = new Vector2(x + (N01(z / 9f, 3.3f) - 0.5f) * 5f, z + (N01(x / 9f, 7.7f) - 0.5f) * 5f);
                float best = 1e9f;
                for (int i = 1; i < trail.Length; i++)
                {
                    Vector2 a = trail[i - 1], ab = trail[i] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
                }
                float w = 1.2f + N01(x / 13f, z / 13f) * 1.4f; // largura varia
                return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((best - w) / 2.6f)); // 0 no miolo da trilha
            }

            // AAA Fase 1: capim por faixa de bioma (A1 areia rala | A2 cheio | A3 rocha rala | A4/A5 quase nada)
            var bw5 = new float[5];
            float BandGrass(float x, float z)
            {
                KharDunZoneAHeightField.BandWeights(x, z, bw5);
                return bw5[0] * 0.38f + bw5[1] + bw5[2] * 0.40f + bw5[3] * 0.12f + bw5[4] * 0.05f;
            }

            float Common(float caveD, float shipD) =>
                Mathf.Clamp01((caveD - 10f) / 26f) * Mathf.Clamp01((shipD - 9f) / 10f); // some na boca vulcânica e no chão queimado da nave

            bool Sample(float px, float pz, out Vector3 n, out float rock, out float caveD, out float shipD, out float sd)
            {
                n = Vector3.up; rock = 0f; caveD = shipD = sd = 0f;
                if (KharDunZoneAHeightField.InHillRect(px, pz)) return false;
                if (!hf.IsWalkableAt(px, pz)) return false;
                sd = hf.SignedDistAt(px, pz);
                if (sd >= -0.35f) return false;                      // mantém vegetação fora da rocha/borda do paredão
                int ix = Mathf.Clamp(Mathf.RoundToInt((px - hf.X0) / KharDunZoneAHeightField.Cell), 0, hf.Nx - 1);
                int iz = Mathf.Clamp(Mathf.RoundToInt((pz - hf.Z0) / KharDunZoneAHeightField.Cell), 0, hf.Nz - 1);
                n = hf.NormalAtVertex(ix, iz);
                if (n.y < 0.80f) return false;                       // encosta íngreme = rocha/terra nua
                rock = hf.RockAtVertex(ix, iz);
                if (rock > 0.55f && n.y < 0.93f) return false;
                caveD = Vector2.Distance(new Vector2(px, pz), cave);
                shipD = Vector2.Distance(new Vector2(px, pz), ship);
                return true;
            }

            void Add(int type, float px, float pz, Vector3 n, float s, bool align, float sink)
            {
                float tx, tz;
                if (align) { tx = Mathf.Atan2(n.z, n.y) * Mathf.Rad2Deg; tz = -Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg; }
                else { tx = Rf(rng, -7f, 7f); tz = Rf(rng, -7f, 7f); }
                per[type].Add(new KharDunZoneAVegetation.Instance
                {
                    Pos = new Vector3(px, hf.HeightAt(px, pz) - sink, pz), Yaw = Rf(rng, 0f, 360f), Scale = s, TiltX = tx, TiltZ = tz
                });
            }

            // ---- capim: cor por manchas (palha x oliva), alguns marrons e poucos verdes; altura/escala por instância
            const float gs = 0.55f;
            for (float z = z0; z < z1; z += gs)
            for (float x = x0; x < x1; x += gs)
            {
                float px = x + Rf(rng, 0f, gs), pz = z + Rf(rng, 0f, gs);
                if (!Sample(px, pz, out var n, out float rock, out float caveD, out float shipD, out float sd)) continue;
                float cl = Clump(px, pz);
                float dens = (0.015f + 0.985f * cl) * Common(caveD, shipD) * (1f - rock * 0.85f) * Mathf.Lerp(0.05f, 1f, TrailOpen(px, pz)) * BandGrass(px, pz);
                if (dens <= 0f || rng.NextDouble() > dens) continue;
                if (Blocked(bl, px, pz, 0.15f)) continue;
                float hue = N01(px / 16f + 40f, pz / 16f - 20f);
                float foot = Mathf.Clamp01(1f - Mathf.Abs(sd + 0.8f) / 2.2f);
                double k = rng.NextDouble();
                int pal = k < 0.03 + foot * 0.06 ? 3 : (k < 0.16 ? 2 : (rng.NextDouble() < Mathf.Lerp(0.88f, 0.30f, Mathf.Clamp01((hue - 0.3f) / 0.4f)) ? 0 : 1));
                bool tall = cl > 0.55f && pal < 2 && rng.NextDouble() < 0.04 + 0.12 * (cl - 0.55f) / 0.45f;
                int type = tall ? 4 + pal : pal;
                float s = tall ? Rf(rng, 0.75f, 1.45f) : Rf(rng, 0.7f, 1.3f) * Mathf.Lerp(0.6f, 1.35f, cl);
                Add(type, px, pz, n, s, false, 0.01f);
            }

            // ---- demais: grade própria por tipo
            void Place(int typeA, int typeB, float spacing, Func<float, float, float, float, float, float, float> density,
                float sMin, float sMax, bool align, float pad, float sink, float walkMaxScale = 99f)
            {
                for (float z = z0; z < z1; z += spacing)
                for (float x = x0; x < x1; x += spacing)
                {
                    float px = x + Rf(rng, 0f, spacing), pz = z + Rf(rng, 0f, spacing);
                    if (!Sample(px, pz, out var n, out float rock, out float caveD, out float shipD, out float sd)) continue;
                    float dens = density(px, pz, rock, caveD, shipD, sd);
                    if (dens <= 0f || rng.NextDouble() > dens) continue;
                    if (Blocked(bl, px, pz, pad)) continue;
                    float s = Rf(rng, sMin, sMax);
                    if (hf.IsWalkableAt(px, pz)) s = Mathf.Min(s, walkMaxScale);
                    Add(rng.NextDouble() < 0.5 ? typeA : typeB, px, pz, n, s, align, sink);
                }
            }

            // arbustos secos (bem visíveis): borda das touceiras, pé das encostas, alguns soltos no aberto
            Place(6, 7, 2.8f, (x, z, rock, caveD, shipD, sd) =>
            {
                float cl = Clump(x, z);
                float edge = 1f - Mathf.Abs(cl - 0.5f) * 2f;
                float foot = Mathf.Clamp01(1f - Mathf.Abs(sd + 1.5f) / 2.5f);
                return (0.10f + edge * 0.40f + foot * 0.40f) * Mathf.Clamp01((caveD - 8f) / 18f) * Mathf.Clamp01((shipD - 7f) / 6f)
                       * (1f - rock * 0.6f) * Mathf.Lerp(0.15f, 1f, TrailOpen(x, z)) * Mathf.Lerp(0.35f, 1f, BandGrass(x, z));
            }, 1.3f, 2.6f, false, 0.6f, 0.05f);
            // gravetos: mais na terra nua
            Place(8, 8, 2.3f, (x, z, rock, caveD, shipD, sd) => (0.10f + (1f - Clump(x, z)) * 0.35f) * Mathf.Clamp01((caveD - 6f) / 10f), 0.8f, 1.6f, true, 0.15f, 0.01f);
            // pedrinhas: terra nua, perto da rocha e da caverna
            Place(9, 9, 2.6f, (x, z, rock, caveD, shipD, sd) =>
                0.08f + (1f - Clump(x, z)) * 0.22f + rock * 0.5f + Mathf.Clamp01(1f - caveD / 40f) * 0.3f, 0.7f, 1.7f, true, 0.15f, 0.01f);
            // grupos de pedras de tamanhos variados: mais perto das bordas/afloramentos, raros no meio da trilha
            Place(10, 11, 8.5f, (x, z, rock, caveD, shipD, sd) =>
                (0.10f + rock * 0.5f + Mathf.Clamp01(1f - sd / 3.5f) * 0.35f + (1f - Clump(x, z)) * 0.08f) * Mathf.Clamp01((shipD - 8f) / 6f)
                * Mathf.Clamp01(TrailOpen(x, z) * 1.6f - 0.3f), 0.6f, 1.9f, true, 0.8f, 0.06f, 1.05f);
            // ossadas e restos espalhados (fora da trilha e do chão queimado)
            Place(12, 12, 13f, (x, z, rock, caveD, shipD, sd) =>
                0.22f * Common(caveD, shipD) * Mathf.Clamp01(TrailOpen(x, z) * 2f - 0.6f) * (1f - rock), 0.8f, 1.4f, true, 0.4f, 0.02f);
            mask.Dispose();

            // grava o .bytes
            string full = Path.Combine(Application.dataPath, "..", ZoneAVegDataPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, KharDunZoneAVegetation.Encode(per));
            AssetDatabase.ImportAsset(ZoneAVegDataPath, ImportAssetOptions.ForceUpdate);
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>(ZoneAVegDataPath);

            var go = new GameObject("ZA_Vegetacao_Seca_GPU");
            go.transform.SetParent(root, false);
            var veg = go.AddComponent<KharDunZoneAVegetation>();
            veg.Data = data;
            KharDunZoneAVegetation.TypeDef Td(string name, int i, Material m, float far, float full2, bool sh)
                => new KharDunZoneAVegetation.TypeDef { Name = name, Mesh = meshes[i], Material = m, DrawDistance = far, FullDensityDistance = full2, CastShadows = sh };
            veg.Types = new[]
            {
                Td("Capim curto palha", 0, mGrass, 74f, 36f, false), Td("Capim curto oliva", 1, mGrass, 74f, 36f, false),
                Td("Capim curto marrom", 2, mGrass, 74f, 36f, false), Td("Capim curto verde", 3, mGrass, 74f, 36f, false),
                Td("Capim alto palha", 4, mGrass, 80f, 42f, false), Td("Capim alto oliva", 5, mGrass, 80f, 42f, false),
                Td("Arbusto seco A", 6, mShrub, 120f, 70f, true), Td("Arbusto seco B", 7, mShrub, 120f, 70f, true),
                Td("Graveto", 8, mGround, 62f, 34f, false), Td("Pedrinhas", 9, mGround, 62f, 34f, true),
                Td("Pedras A", 10, mRock, 112f, 70f, true), Td("Pedras B", 11, mRock, 112f, 70f, true),
                Td("Ossada", 12, mGround, 62f, 40f, true),
            };
            int grass = 0; for (int i = 0; i < 6; i++) grass += per[i].Count;
            Debug.Log($"[ZonaA] vegetação v2.2: capim {grass} (palha {per[0].Count}, oliva {per[1].Count}, marrom {per[2].Count}, verde {per[3].Count}, alto {per[4].Count + per[5].Count}), " +
                      $"arbustos {per[6].Count + per[7].Count}, gravetos {per[8].Count}, pedrinhas {per[9].Count}, grupos de pedras {per[10].Count + per[11].Count}, ossadas {per[12].Count}");
        }
    }

    internal static class ZoneAColorExt
    {
        public static Color WithAlpha(this Color c, float a) { c.a = a; return c; }
    }
}
