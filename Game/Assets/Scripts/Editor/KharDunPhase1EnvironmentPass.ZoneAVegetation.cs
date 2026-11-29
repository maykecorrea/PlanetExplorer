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

        private enum VegType { GrassShort = 0, GrassTall = 1, Shrub = 2, Twig = 3, Pebble = 4 }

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

        private static Mesh MakeGrassTuft(int seed, bool tall)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            int blades = tall ? 9 : 16;
            for (int i = 0; i < blades; i++)
            {
                float ang = Rf(r, 0f, 360f);
                float rad = Rf(r, 0f, tall ? 0.10f : 0.13f);
                Vector3 root = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * rad;
                float h = tall ? Rf(r, 0.55f, 0.95f) : Rf(r, 0.18f, 0.42f);
                float lean = Rf(r, 0.25f, tall ? 0.55f : 0.8f);
                float w = tall ? Rf(r, 0.018f, 0.03f) : Rf(r, 0.02f, 0.04f);
                // palheta Khar-Dûn: palha apagada / marrom / acinzentado (escuro e frio, combina com a caverna)
                float k = (float)r.NextDouble();
                Color tip = k < 0.45f ? Lin(0.56f, 0.48f, 0.32f, 1f) : (k < 0.8f ? Lin(0.47f, 0.39f, 0.26f, 1f) : Lin(0.44f, 0.42f, 0.37f, 1f));
                Color bas = Lin(0.17f, 0.14f, 0.10f, 0f);
                Blade(mb, r, root, ang + Rf(r, -25f, 25f), h, lean, w, bas, tip);
            }
            return mb.Build(tall ? "ZA_Veg_GrassTall" : "ZA_Veg_GrassShort");
        }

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

        private static Mesh MakeShrub(int seed)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            Color c0 = Lin(0.13f, 0.11f, 0.09f, 0f), c1 = Lin(0.33f, 0.29f, 0.24f, 0f);
            int stems = r.Next(6, 9);
            for (int i = 0; i < stems; i++)
            {
                float ang = i * (360f / stems) + Rf(r, -18f, 18f);
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, 1f, Rf(r, 0.35f, 0.9f));
                Branch(mb, r, new Vector3(Rf(r, -0.06f, 0.06f), -0.02f, Rf(r, -0.06f, 0.06f)), dir, Rf(r, 0.45f, 0.75f), 0.022f, 2, c0, c1, 0f);
            }
            // folhas mortas (triângulos pequenos ferrugem/cinza) presas nas pontas, poucas
            int nv = mb.V.Count;
            for (int i = 0; i < 70; i++)
            {
                int vi = r.Next(nv / 2, nv);
                Vector3 p = mb.V[vi];
                if (p.y < 0.25f) continue;
                Vector3 a = new Vector3(Rf(r, -1f, 1f), Rf(r, -0.3f, 0.6f), Rf(r, -1f, 1f)).normalized * 0.055f;
                Vector3 b = Vector3.Cross(a, Vector3.up).normalized * 0.03f;
                float k = (float)r.NextDouble();
                Color lc = k < 0.5f ? Lin(0.40f, 0.27f, 0.16f, 0.8f) : Lin(0.36f, 0.33f, 0.28f, 0.8f);
                Vector3 n = Vector3.Cross(a, b).normalized;
                int i0 = mb.Add(p, n, lc), i1 = mb.Add(p + a + b, n, lc), i2 = mb.Add(p + a - b, n, lc);
                mb.Tri(i0, i1, i2);
            }
            return mb.Build("ZA_Veg_DryShrub");
        }

        private static Mesh MakeTwig(int seed)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            Color c0 = Lin(0.22f, 0.18f, 0.14f, 0f), c1 = Lin(0.30f, 0.26f, 0.21f, 0f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p0 = new Vector3(Rf(r, -0.3f, 0.3f), 0.015f, Rf(r, -0.3f, 0.3f));
                Vector3 dir = Quaternion.Euler(0f, Rf(r, 0f, 360f), 0f) * new Vector3(1f, 0.02f, 0f);
                Branch(mb, r, p0, dir, Rf(r, 0.35f, 0.8f), 0.014f, i == 0 ? 1 : 0, c0, c1, 0f);
            }
            // achata os galhos laterais no chão
            for (int i = 0; i < mb.V.Count; i++) { var v = mb.V[i]; v.y = Mathf.Min(v.y, 0.06f); mb.V[i] = v; var c = mb.C[i]; c.a = 0f; mb.C[i] = c; }
            return mb.Build("ZA_Veg_Twig");
        }

        private static Mesh MakePebbles(int seed)
        {
            var r = new System.Random(seed);
            var mb = new MB();
            int stones = 5;
            for (int s = 0; s < stones; s++)
            {
                Vector3 c = s == 0 ? Vector3.zero : new Vector3(Rf(r, -0.5f, 0.5f), 0f, Rf(r, -0.5f, 0.5f));
                float rad = s == 0 ? Rf(r, 0.14f, 0.2f) : Rf(r, 0.04f, 0.1f);
                float g = Rf(r, 0.20f, 0.30f);
                Color col = Lin(g * 1.05f, g, g * 0.95f, 0f);
                // icosfera grosseira (12 vértices) amassada e deformada
                float t = (1f + Mathf.Sqrt(5f)) / 2f;
                var ico = new[] { new Vector3(-1,t,0), new Vector3(1,t,0), new Vector3(-1,-t,0), new Vector3(1,-t,0), new Vector3(0,-1,t), new Vector3(0,1,t),
                                  new Vector3(0,-1,-t), new Vector3(0,1,-t), new Vector3(t,0,-1), new Vector3(t,0,1), new Vector3(-t,0,-1), new Vector3(-t,0,1) };
                int[] tri = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
                var idx = new int[12];
                Vector3 sc = new Vector3(Rf(r, 0.8f, 1.25f), Rf(r, 0.45f, 0.7f), Rf(r, 0.8f, 1.25f));
                for (int i = 0; i < 12; i++)
                {
                    Vector3 v = ico[i].normalized * (1f + Rf(r, -0.18f, 0.18f));
                    v = Vector3.Scale(v, sc) * rad;
                    v.y = Mathf.Max(v.y, -rad * 0.25f) + rad * 0.12f;
                    Color cc = col * (v.y > 0 ? 1.08f : 0.7f); cc.a = 0f;
                    idx[i] = mb.Add(c + v, Vector3.up, cc);
                }
                for (int i = 0; i < tri.Length; i += 3) mb.Tri(idx[tri[i]], idx[tri[i + 1]], idx[tri[i + 2]]);
            }
            var m = mb.Build("ZA_Veg_Pebbles", recalcNormals: true);
            return m;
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

        private static void BuildZoneAVegetation(KharDunZoneAHeightField hf, Transform root, Material ground)
        {
            var meshes = new Mesh[5];
            meshes[(int)VegType.GrassShort] = PersistMesh(MakeGrassTuft(101, false), $"{ZoneAMeshDir}/ZA_Veg_GrassShort.asset");
            meshes[(int)VegType.GrassTall] = PersistMesh(MakeGrassTuft(202, true), $"{ZoneAMeshDir}/ZA_Veg_GrassTall.asset");
            meshes[(int)VegType.Shrub] = PersistMesh(MakeShrub(303), $"{ZoneAMeshDir}/ZA_Veg_DryShrub.asset");
            meshes[(int)VegType.Twig] = PersistMesh(MakeTwig(404), $"{ZoneAMeshDir}/ZA_Veg_Twig.asset");
            meshes[(int)VegType.Pebble] = PersistMesh(MakePebbles(505), $"{ZoneAMeshDir}/ZA_Veg_Pebbles.asset");
            var mGrass = VegMaterial("Mat_ZoneA_Veg_Grass", 42f, 58f, 0.10f, 0.40f);
            var mShrub = VegMaterial("Mat_ZoneA_Veg_Shrub", 95f, 120f, 0.05f, 0.15f);
            var mGround = VegMaterial("Mat_ZoneA_Veg_Ground", 38f, 50f, 0f, 0f);

            var bl = CollectVegBlockers(root);
            var mask = new GrassMask(ground);
            var per = new List<List<KharDunZoneAVegetation.Instance>>();
            for (int i = 0; i < 5; i++) per.Add(new List<KharDunZoneAVegetation.Instance>());
            var rng = new System.Random(2911);
            float x0 = -6f, z0 = -6f, x1 = hf.Wm + 6f, z1 = hf.Hm + 6f;
            Vector2 ship = hf.ShipXZ, cave = hf.CaveXZ;

            void Place(VegType type, float spacing, Func<float, float, float, float, Vector3, float> density, float sMin, float sMax, bool alignToGround)
            {
                for (float z = z0; z < z1; z += spacing)
                for (float x = x0; x < x1; x += spacing)
                {
                    float px = x + Rf(rng, 0f, spacing), pz = z + Rf(rng, 0f, spacing);
                    if (KharDunZoneAHeightField.InHillRect(px, pz)) continue;
                    int ix = Mathf.Clamp(Mathf.RoundToInt((px - hf.X0) / KharDunZoneAHeightField.Cell), 0, hf.Nx - 1);
                    int iz = Mathf.Clamp(Mathf.RoundToInt((pz - hf.Z0) / KharDunZoneAHeightField.Cell), 0, hf.Nz - 1);
                    Vector3 n = hf.NormalAtVertex(ix, iz);
                    if (n.y < 0.80f) continue;                       // encosta íngreme = rocha/terra nua
                    float rock = hf.RockAtVertex(ix, iz);
                    if (rock > 0.55f && n.y < 0.93f) continue;
                    float caveD = Vector2.Distance(new Vector2(px, pz), cave);
                    float shipD = Vector2.Distance(new Vector2(px, pz), ship);
                    float dens = density(px, pz, rock, caveD, new Vector3(shipD, hf.SignedDistAt(px, pz), n.y));
                    if (dens <= 0f || rng.NextDouble() > dens) continue;
                    if (Blocked(bl, px, pz, type == VegType.Shrub ? 0.6f : 0.15f)) continue;
                    float y = hf.HeightAt(px, pz);
                    float s = Rf(rng, sMin, sMax);
                    float tx = 0f, tz = 0f;
                    if (alignToGround) { tx = Mathf.Atan2(n.z, n.y) * Mathf.Rad2Deg; tz = -Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg; }
                    else { tx = Rf(rng, -6f, 6f); tz = Rf(rng, -6f, 6f); }
                    per[(int)type].Add(new KharDunZoneAVegetation.Instance
                    {
                        Pos = new Vector3(px, y - (type == VegType.Shrub ? 0.04f : 0.01f), pz), Yaw = Rf(rng, 0f, 360f), Scale = s, TiltX = tx, TiltZ = tz
                    });
                }
            }

            float Common(float caveD, float shipD) =>
                Mathf.Clamp01((caveD - 10f) / 26f) * Mathf.Clamp01((shipD - 9f) / 10f); // some na boca vulcânica e no chão queimado da nave

            // capim curto: denso nas manchas, ralo no resto (escala de tufos ~0,5 m)
            Place(VegType.GrassShort, 0.85f, (x, z, rock, caveD, e) =>
                (0.05f + 0.95f * Mathf.Pow(mask.At(x, z), 1.3f)) * Common(caveD, e.x) * (1f - rock * 0.8f), 0.8f, 1.5f, false);
            // capim alto: só no miolo das manchas e no pé das encostas (umidade)
            Place(VegType.GrassTall, 1.7f, (x, z, rock, caveD, e) =>
            {
                float foot = Mathf.Clamp01(1f - Mathf.Abs(e.y - 0.8f) / 2.2f);
                return (Mathf.Clamp01(mask.At(x, z) * 1.4f - 0.55f) * 0.8f + foot * 0.35f) * Common(caveD, e.x) * (1f - rock);
            }, 0.8f, 1.35f, false);
            // arbustos secos: poucos no aberto, mais no pé das encostas e no topo dos maciços; alguns queimados perto da nave
            Place(VegType.Shrub, 4.2f, (x, z, rock, caveD, e) =>
            {
                float foot = Mathf.Clamp01(1f - Mathf.Abs(e.y - 1.5f) / 2.5f);
                float top = e.y > 3f ? 0.35f : 0f;
                return (0.10f + foot * 0.5f + top) * Mathf.Clamp01((caveD - 8f) / 18f) * Mathf.Clamp01((e.x - 7f) / 6f) * (1f - rock * 0.6f);
            }, 0.75f, 1.6f, false);
            // gravetos caídos: espalhados, mais perto dos arbustos/encostas
            Place(VegType.Twig, 4.0f, (x, z, rock, caveD, e) => (0.30f + Mathf.Clamp01(1f - Mathf.Abs(e.y) / 3f) * 0.4f) * Mathf.Clamp01((caveD - 6f) / 10f), 0.7f, 1.4f, true);
            // pedrinhas: em todo lugar, mais perto da rocha e da caverna (transição vulcânica)
            Place(VegType.Pebble, 3.0f, (x, z, rock, caveD, e) =>
                0.18f + rock * 0.5f + Mathf.Clamp01(1f - caveD / 40f) * 0.35f + Mathf.Clamp01(1f - Mathf.Abs(e.y) / 2f) * 0.25f, 0.6f, 1.6f, true);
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
            veg.Types = new[]
            {
                new KharDunZoneAVegetation.TypeDef { Name = "Capim curto", Mesh = meshes[0], Material = mGrass, DrawDistance = 58f, FullDensityDistance = 26f, CastShadows = false },
                new KharDunZoneAVegetation.TypeDef { Name = "Capim alto", Mesh = meshes[1], Material = mGrass, DrawDistance = 62f, FullDensityDistance = 30f, CastShadows = false },
                new KharDunZoneAVegetation.TypeDef { Name = "Arbusto seco", Mesh = meshes[2], Material = mShrub, DrawDistance = 120f, FullDensityDistance = 70f, CastShadows = true },
                new KharDunZoneAVegetation.TypeDef { Name = "Graveto", Mesh = meshes[3], Material = mGround, DrawDistance = 50f, FullDensityDistance = 30f, CastShadows = false },
                new KharDunZoneAVegetation.TypeDef { Name = "Pedrinhas", Mesh = meshes[4], Material = mGround, DrawDistance = 50f, FullDensityDistance = 30f, CastShadows = true },
            };
            Debug.Log($"[ZonaA] vegetação: capim {per[0].Count}+{per[1].Count}, arbustos {per[2].Count}, gravetos {per[3].Count}, pedrinhas {per[4].Count}");
        }
    }

    internal static class ZoneAColorExt
    {
        public static Color WithAlpha(this Color c, float a) { c.a = a; return c; }
    }
}
