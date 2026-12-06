using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Kit procedural do Cristal da Gênese Viva (1º Boss + skill Raízes da Gênese) — 2ª passada visual (AAA):
    /// · shaders próprios URP (Resources/Shaders/VFX): GenesisCrystal (esmeralda translúcida com fresnel, profundidade
    ///   interna em camadas e luz de núcleo volumétrica), GenesisRoot (casca/fibras com relevo, veias esmeralda emissivas,
    ///   crescimento por recorte, GPU instancing) e GenesisGroundFx (rachaduras/telegraph/poça em malha que segue o chão);
    /// · malhas: cacho denso de prismas hexagonais chanfrados, raízes em spline (Catmull-Rom, 7 lados, torcidas e afinando),
    ///   lascas de rocha para detritos, placas de casca;
    /// · materiais compartilhados (os .mat em Resources/VFX/BossGenesis levam shader e variantes para o build).
    /// Nada de gerador de imagem: tudo malha + shader + partícula.
    /// </summary>
    public static class GenesisVfxKit
    {
        public static readonly Color Emerald = new Color(0.16f, 1f, 0.52f, 1f);
        public static readonly Color EmeraldDeep = new Color(0.03f, 0.55f, 0.28f, 1f);
        public static readonly Color Gold = new Color(1f, 0.76f, 0.28f, 1f);
        public static readonly Color RootWhite = new Color(0.94f, 0.97f, 0.88f, 1f);

        public const string CrystalShader = "PlanetDiscover/VFX/GenesisCrystal";
        public const string RootShader = "PlanetDiscover/VFX/GenesisRoot";
        public const string GroundShader = "PlanetDiscover/VFX/GenesisGroundFx";
        public const string DecalShader = "PlanetDiscover/VFX/GenesisGroundDecal";
        public const string MatDir = "VFX/BossGenesis/";

        public static readonly int GrowId = Shader.PropertyToID("_Grow");
        public static readonly int PulseId = Shader.PropertyToID("_Pulse");
        public static readonly int FadeId = Shader.PropertyToID("_Fade");
        public static readonly int ProgressId = Shader.PropertyToID("_Progress");
        public static readonly int GlowId = Shader.PropertyToID("_Glow");
        public static readonly int BaseEmissionId = Shader.PropertyToID("_BaseEmission");
        public static readonly int InnerColorId = Shader.PropertyToID("_InnerColor");
        public static readonly int InnerCenterId = Shader.PropertyToID("_InnerCenter");
        public static readonly int InnerRadiusId = Shader.PropertyToID("_InnerRadius");
        public static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        public static Color Hdr(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        // ===================== Materiais =====================

        private static Material LoadOrBuild(string res, Func<Material> build)
        {
            var t = Resources.Load<Material>(MatDir + res);
            return t != null ? t : build();
        }

        private static Material _root, _ground0, _ground1, _ground2, _debris, _dust, _glowMat;
        private static Texture2D _softTex;

        /// <summary>Material ÚNICO das raízes (ouro/branco pela cor de vértice). Use MaterialPropertyBlock para _Grow/_Pulse.</summary>
        public static Material RootMaterial()
        {
            if (_root != null) return _root;
            _root = LoadOrBuild("GenesisRoot", () => BuildRootMaterial(Shader.Find(RootShader)));
            if (_root != null) _root.enableInstancing = true;
            return _root;
        }

        /// <summary>Instância do material de raiz com emissão base própria (árvore dourada, núcleo, fendas acesas).</summary>
        public static Material NewEmissiveRootMaterial(Color baseEmissionHdr, string name)
        {
            var m = new Material(RootMaterial()) { name = name };
            m.SetColor(BaseEmissionId, baseEmissionHdr);
            return m;
        }

        public static Material NewCrystalMaterial()
        {
            var t = LoadOrBuild("GenesisCrystal", () => BuildCrystalMaterial(Shader.Find(CrystalShader)));
            var m = new Material(t) { name = "GenesisCrystal_Inst" };
            return m;
        }

        public static Material GroundMaterial(int mode)
        {
            ref Material slot = ref _ground0;
            if (mode == 1) slot = ref _ground1; else if (mode == 2) slot = ref _ground2;
            if (slot != null) return slot;
            var t = LoadOrBuild("GenesisGroundFx", () => BuildGroundMaterial(Shader.Find(GroundShader)));
            slot = new Material(t) { name = "GenesisGround_" + mode, enableInstancing = true };
            slot.SetFloat("_Mode", mode);
            if (mode == 1) { slot.SetColor("_Color", new Color(0.12f, 1.05f, 0.42f)); slot.SetColor("_Color2", new Color(0.85f, 0.7f, 0.25f)); }
            if (mode == 2) { slot.SetColor("_Color", new Color(0.1f, 1.25f, 0.5f)); slot.SetColor("_Color2", new Color(1.2f, 2.0f, 0.9f)); }
            return slot;
        }

        // ---------- Decal projetado (profundidade da cena) ----------
        private static Material _decalBase;
        private static readonly Dictionary<int, Material> _decalMats = new Dictionary<int, Material>();
        private static Mesh _decalCube;
        private static int _decalOk = -1;

        /// <summary>Decal projetado disponível: shader suportado + textura de profundidade no pipeline (PC_RPAsset).</summary>
        public static bool DecalsSupported
        {
            get
            {
                if (_decalOk >= 0) return _decalOk == 1;
                var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                var t = LoadOrBuild("GenesisGroundDecal", () => BuildDecalMaterial(Shader.Find(DecalShader)));
                _decalBase = t;
                _decalOk = t != null && t.shader != null && t.shader.isSupported && urp != null && urp.supportsCameraDepthTexture ? 1 : 0;
                return _decalOk == 1;
            }
        }

        /// <summary>Material compartilhado do decal por (modo, forma) — mesmas cores do GroundMaterial.</summary>
        public static Material DecalMaterial(int mode, int shape)
        {
            int key = mode * 10 + shape;
            if (_decalMats.TryGetValue(key, out var m) && m != null) return m;
            if (!DecalsSupported) return null;
            m = new Material(_decalBase) { name = "GenesisDecal_" + mode + "_" + shape, enableInstancing = true };
            var g = GroundMaterial(mode);
            m.SetFloat("_Mode", mode); m.SetFloat("_Shape", shape);
            m.SetColor("_Color", g.GetColor("_Color")); m.SetColor("_Color2", g.GetColor("_Color2"));
            _decalMats[key] = m;
            return m;
        }

        public static Material BuildDecalMaterial(Shader sh)
        {
            if (sh == null) return null;
            return new Material(sh) { name = "GenesisGroundDecal", enableInstancing = true };
        }

        public static Mesh DecalCube()
        {
            if (_decalCube != null) return _decalCube;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < 8; i++) v.Add(new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f));
            int[] q = { 0,2,3,1, 4,5,7,6, 0,1,5,4, 2,6,7,3, 0,4,6,2, 1,3,7,5 };
            for (int f = 0; f < 6; f++) { int a = q[f*4], b = q[f*4+1], c = q[f*4+2], d = q[f*4+3]; t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
            _decalCube = new Mesh { name = "GenesisDecalCube" };
            _decalCube.SetVertices(v); _decalCube.SetTriangles(t, 0); _decalCube.RecalculateBounds();
            return _decalCube;
        }

        /// <summary>
        /// Efeito de chão: decal projetado (cola no relevo real) ou, sem textura de profundidade, malha que segue o chão.
        /// shape 0 = faixa (origem → origem + dir·comp, meia largura), 1 = leque (raio, meio ângulo), 2 = disco (raio).
        /// </summary>
        public static GameObject GroundEffect(string name, Transform parent, int mode, int shape, Vector3 origin, Vector3 dir,
            float lengthOrRadius, float halfWidthOrAngle, Func<float, float, float> surfaceY, float boxHeight = 3.2f)
        {
            dir.y = 0f; if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward; dir.Normalize();
            // Decal projetado só nas poças de cura (disco). Telegraph e rachaduras usam a malha densa colada ao relevo
            // por raycast (lê melhor sobre as lajes em degrau da arena e não depende da textura de profundidade).
            if (DecalsSupported && mode == 1)
            {
                var go = MeshObject(name, parent, DecalCube(), DecalMaterial(mode, shape));
                Vector3 c; Vector3 sc;
                if (shape == 0)
                {
                    c = origin + dir * (lengthOrRadius * 0.5f);
                    float y = (surfaceY(origin.x, origin.z) + surfaceY(c.x, c.z) + surfaceY(origin.x + dir.x * lengthOrRadius, origin.z + dir.z * lengthOrRadius)) / 3f;
                    c.y = y;
                    sc = new Vector3(halfWidthOrAngle * 2f, boxHeight, lengthOrRadius);
                }
                else
                {
                    c = origin; c.y = surfaceY(origin.x, origin.z);
                    sc = new Vector3(lengthOrRadius * 2f, boxHeight, lengthOrRadius * 2f);
                }
                go.transform.SetPositionAndRotation(c, Quaternion.LookRotation(dir, Vector3.up));
                go.transform.localScale = sc;
                var r = go.GetComponent<Renderer>();
                if (shape == 1)
                {
                    if (_mpb == null) _mpb = new MaterialPropertyBlock();
                    r.GetPropertyBlock(_mpb); _mpb.SetFloat("_HalfAngle", halfWidthOrAngle); r.SetPropertyBlock(_mpb);
                }
                return go;
            }
            Mesh m = shape == 0 ? GroundStripWorld(origin, dir, lengthOrRadius, halfWidthOrAngle, surfaceY)
                   : shape == 1 ? GroundFanWorld(origin, dir, lengthOrRadius, halfWidthOrAngle, surfaceY)
                   : GroundDiscWorld(origin, lengthOrRadius, surfaceY);
            return MeshObject(name, parent, m, GroundMaterial(mode));
        }

        /// <summary>Destrói o efeito de chão (e a malha própria, se não for o cubo compartilhado do decal).</summary>
        public static void DestroyGroundEffect(GameObject go)
        {
            if (go == null) return;
            var mf = go.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh != _decalCube) Kill(mf.sharedMesh);
            Kill(go);
        }

        private static void Kill(UnityEngine.Object o) { if (o == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }

        public static Material DebrisMaterial()
        {
            if (_debris != null) return _debris;
            _debris = LoadOrBuild("GenesisDebris", () => BuildDebrisMaterial(Shader.Find("Universal Render Pipeline/Particles/Lit")));
            return _debris;
        }

        public static Material DustMaterial()
        {
            if (_dust != null) return _dust;
            var t = LoadOrBuild("GenesisDust", () => BuildDustMaterial(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            _dust = t != null ? new Material(t) { name = "GenesisDust_Inst" } : null;
            if (_dust != null) { if (_dust.HasProperty("_BaseMap")) _dust.SetTexture("_BaseMap", SoftDiscTexture()); _dust.mainTexture = SoftDiscTexture(); }
            return _dust;
        }

        /// <summary>Partícula/halo aditivo (URP Particles/Unlit do modelo SkillVfxAdditive) com disco suave gerado.</summary>
        public static Material GlowMaterial()
        {
            if (_glowMat != null) return _glowMat;
            _glowMat = SkillWorldVfx.MaterialFor(GlowDiscTexture(), additive: true); // Blend One One: disco precisa estar no RGB
            return _glowMat;
        }

        private static Texture2D _glowTex;
        /// <summary>Disco suave com o falloff no RGB (para blend aditivo One One, que ignora o alfa).</summary>
        public static Texture2D GlowDiscTexture()
        {
            if (_glowTex != null) return _glowTex;
            const int n = 64;
            _glowTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "GenesisGlowDisc", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * a;
                    px[y * n + x] = new Color(a, a, a, a);
                }
            _glowTex.SetPixels(px);
            _glowTex.Apply(false, true);
            return _glowTex;
        }

        public static Texture2D SoftDiscTexture()
        {
            if (_softTex != null) return _softTex;
            const int n = 64;
            _softTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "GenesisSoftDisc", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            _softTex.SetPixels(px);
            _softTex.Apply(false, true);
            return _softTex;
        }

        public static Material BuildCrystalMaterial(Shader sh)
        {
            if (sh == null) return null;
            var m = new Material(sh) { name = "GenesisCrystal" };
            m.renderQueue = 3010;
            return m;
        }

        public static Material BuildRootMaterial(Shader sh)
        {
            if (sh == null) return null;
            return new Material(sh) { name = "GenesisRoot", enableInstancing = true };
        }

        public static Material BuildGroundMaterial(Shader sh)
        {
            if (sh == null) return null;
            return new Material(sh) { name = "GenesisGroundFx", enableInstancing = true };
        }

        public static Material BuildDebrisMaterial(Shader sh)
        {
            if (sh == null) return null;
            var m = new Material(sh) { name = "GenesisDebris", enableInstancing = true };
            SetColor(m, "_BaseColor", new Color(0.30f, 0.26f, 0.23f, 1f));
            SetFloat(m, "_Smoothness", 0.18f);
            return m;
        }

        public static Material BuildDustMaterial(Shader sh)
        {
            if (sh == null) return null;
            var m = new Material(sh) { name = "GenesisDust" };
            SetFloat(m, "_Surface", 1f);
            SetFloat(m, "_Blend", 0f);
            SetFloat(m, "_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            SetFloat(m, "_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            SetFloat(m, "_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            SetColor(m, "_BaseColor", new Color(1f, 1f, 1f, 1f));
            m.renderQueue = 3000;
            return m;
        }

        private static void SetColor(Material m, string p, Color c) { if (m != null && m.HasProperty(p)) m.SetColor(p, c); }
        private static void SetFloat(Material m, string p, float v) { if (m != null && m.HasProperty(p)) m.SetFloat(p, v); }

        public static void SetEmission(Material m, Color hdr)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseEmission")) m.SetColor(BaseEmissionId, hdr);
            else if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", hdr);
        }

        public static void SetTint(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        // ===================== Malha: builder com UV0/UV1/cor =====================

        public sealed class MeshBuilder
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector2> UV0 = new List<Vector2>();
            public readonly List<Vector2> UV1 = new List<Vector2>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<int> T = new List<int>();

            public int Add(Vector3 p, Vector2 uv0, Vector2 uv1, Color c) { V.Add(p); UV0.Add(uv0); UV1.Add(uv1); C.Add(c); return V.Count - 1; }

            public void FlatTri(Vector3 a, Vector3 b, Vector3 c, Color col)
            {
                int i = Add(a, Vector2.zero, Vector2.zero, col); Add(b, Vector2.zero, Vector2.zero, col); Add(c, Vector2.zero, Vector2.zero, col);
                T.Add(i); T.Add(i + 1); T.Add(i + 2);
            }

            public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col) { FlatTri(a, c, b, col); FlatTri(a, d, c, col); }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(V); m.SetUVs(0, UV0); m.SetUVs(1, UV1); m.SetColors(C); m.SetTriangles(T, 0);
                m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            }
        }

        // ===================== Cristal =====================

        /// <summary>
        /// Prisma hexagonal chanfrado (sombreamento plano): pé estreito enterrado → corpo → anel de chanfro → ponta piramidal
        /// levemente fora de eixo. Cada prisma tem raio/altura/ângulo próprios (o cacho não lê como "pirâmides").
        /// </summary>
        public static void AddBeveledPrism(MeshBuilder mb, Vector3 basePos, Quaternion rot, float radius, float height, float tipFrac, System.Random rng)
        {
            const int sides = 6;
            float bodyH = height * (1f - tipFrac);
            float bevelH = bodyH + height * 0.05f;
            var r0 = new Vector3[sides]; var r1 = new Vector3[sides]; var r2 = new Vector3[sides];
            float twist = (float)rng.NextDouble() * 60f;
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides * 360f + twist) * Mathf.Deg2Rad;
                float rr = radius * (0.9f + 0.2f * (float)rng.NextDouble());
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                r0[i] = basePos + rot * (d * rr * 0.82f + Vector3.down * height * 0.12f);
                r1[i] = basePos + rot * (d * rr + Vector3.up * bodyH);
                r2[i] = basePos + rot * (d * rr * 0.74f + Vector3.up * bevelH);
            }
            Vector3 tip = basePos + rot * (Vector3.up * height + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * radius * 0.35f);
            Color c = new Color((float)rng.NextDouble(), 1f, 0f, 1f);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                mb.FlatQuad(r0[i], r0[j], r1[j], r1[i], c);
                mb.FlatQuad(r1[i], r1[j], r2[j], r2[i], c);
                mb.FlatTri(r2[i], r2[j], tip, c);
            }
        }

        /// <summary>
        /// Cacho DENSO de cristal: um prisma-mestre, uma coroa de prismas médios inclinados e um anel externo de prismas
        /// pequenos quase deitados (brotando da casca). count ≈ 26 → ~2,8 k vértices.
        /// </summary>
        public static Mesh CrystalClusterDense(float radius, float height, int count, int seed, string name = "GenesisCrystalCluster")
        {
            var rng = new System.Random(seed);
            var mb = new MeshBuilder();
            AddBeveledPrism(mb, Vector3.zero, Quaternion.Euler(4f, 0f, -3f), radius * 0.34f, height, 0.26f, rng);
            int mid = Mathf.Max(4, count / 3);
            for (int k = 0; k < count - 1; k++)
            {
                bool inner = k < mid;
                float a = (k / (float)(inner ? mid : count - 1 - mid)) * 360f + (float)rng.NextDouble() * 30f;
                float dist = inner ? radius * (0.18f + 0.2f * (float)rng.NextDouble()) : radius * (0.42f + 0.4f * (float)rng.NextDouble());
                float tilt = inner ? 8f + (float)rng.NextDouble() * 18f : 24f + (float)rng.NextDouble() * 26f;
                var yaw = Quaternion.Euler(0f, a, 0f);
                var rot = yaw * Quaternion.Euler(tilt, 0f, ((float)rng.NextDouble() - 0.5f) * 14f);
                var p = yaw * new Vector3(0f, -height * (inner ? 0.02f : 0.08f), dist);
                float h = inner ? height * (0.5f + 0.32f * (float)rng.NextDouble()) : height * (0.22f + 0.3f * (float)rng.NextDouble());
                float r = inner ? radius * (0.17f + 0.1f * (float)rng.NextDouble()) : radius * (0.09f + 0.09f * (float)rng.NextDouble());
                AddBeveledPrism(mb, p, rot, r, h, 0.22f + 0.16f * (float)rng.NextDouble(), rng);
            }
            return mb.Build(name);
        }

        // ===================== Raízes (spline) =====================

        public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        public static List<Vector3> SampleSpline(IList<Vector3> ctrl, int perSeg)
        {
            var res = new List<Vector3>();
            if (ctrl.Count < 2) return res;
            for (int i = 0; i < ctrl.Count - 1; i++)
            {
                Vector3 p0 = ctrl[Mathf.Max(0, i - 1)], p1 = ctrl[i], p2 = ctrl[i + 1], p3 = ctrl[Mathf.Min(ctrl.Count - 1, i + 2)];
                for (int s = 0; s < perSeg; s++) res.Add(CatmullRom(p0, p1, p2, p3, s / (float)perSeg));
            }
            res.Add(ctrl[ctrl.Count - 1]);
            return res;
        }

        /// <summary>
        /// Raiz em tubo: spline Catmull-Rom pelos pontos de controle, anel de <paramref name="sides"/> lados com cristas
        /// helicoidais (torção), afinando de r0 a r1, ponta fechada. uv0.y = along0..along1 (o shader cresce/recua por ele),
        /// uv1 = (comprimento total em m, semente), cor.r = ouro (0 branco-osso … 1 ouro), cor.g = força da veia.
        /// </summary>
        public static void AddRoot(MeshBuilder mb, IList<Vector3> ctrl, float r0, float r1, float gold, float vein, float seed,
            int sides = 7, float twistTurns = 1.2f, float along0 = 0f, float along1 = 1f, int perSeg = 5, float knob = 0.12f)
        {
            var pts = SampleSpline(ctrl, perSeg);
            if (pts.Count < 2) return;
            var cum = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(pts[i], pts[i - 1]);
            float total = Mathf.Max(0.001f, cum[pts.Count - 1]);
            Color col = new Color(gold, vein, 0f, 1f);
            Vector2 uv1 = new Vector2(total / Mathf.Max(0.05f, along1 - along0), seed);
            int start = mb.V.Count;
            Vector3 prevN = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 fwd = i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1];
                if (fwd.sqrMagnitude < 1e-10f) fwd = Vector3.up;
                fwd.Normalize();
                Vector3 n = prevN == Vector3.zero ? Vector3.Cross(fwd, Mathf.Abs(fwd.y) < 0.95f ? Vector3.up : Vector3.right).normalized
                                                  : Vector3.ProjectOnPlane(prevN, fwd).normalized;
                if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(fwd, Vector3.right).normalized;
                prevN = n;
                Vector3 b = Vector3.Cross(fwd, n);
                float u = cum[i] / total;
                // afinamento suave (base grossa, ponta fina) + nós
                float taper = Mathf.Lerp(r0, r1, Mathf.Pow(u, 0.85f));
                float knobK = 1f + knob * Mathf.Sin(u * total * 4.1f + seed * 9f) * Mathf.Sin(u * total * 1.7f + seed * 3f);
                float tw = u * twistTurns * Mathf.PI * 2f + seed * 6f;
                float along = Mathf.Lerp(along0, along1, u);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    float ridge = 1f + 0.14f * Mathf.Cos(a * 3f + tw);       // cristas torcidas (fibras grossas)
                    float r = taper * knobK * ridge;
                    mb.Add(pts[i] + (n * Mathf.Cos(a + tw * 0.25f) + b * Mathf.Sin(a + tw * 0.25f)) * r, new Vector2(s / (float)sides, along), uv1, col);
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < pts.Count - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a0 = start + i * ring + s, a1 = a0 + 1, b0 = a0 + ring, b1 = a1 + ring;
                    mb.T.Add(a0); mb.T.Add(b0); mb.T.Add(a1);
                    mb.T.Add(a1); mb.T.Add(b0); mb.T.Add(b1);
                }
            Vector3 last = pts[pts.Count - 1];
            Vector3 dir = (last - pts[pts.Count - 2]).normalized;
            int tip = mb.Add(last + dir * Mathf.Max(r1, 0.004f) * 2.5f, new Vector2(0.5f, along1), uv1, col);
            int lr = start + (pts.Count - 1) * ring;
            for (int s = 0; s < sides; s++) { mb.T.Add(lr + s); mb.T.Add(tip); mb.T.Add(lr + s + 1); }
        }

        /// <summary>Raiz que irrompe do chão (≈1 m de altura, escalada por instância): arco que sobe e enrola na ponta + 2 gavinhas.</summary>
        public static Mesh EruptionRootMesh(int variant)
        {
            var rng = new System.Random(500 + variant * 37);
            var mb = new MeshBuilder();
            float lean = 0.25f + 0.35f * (float)rng.NextDouble();
            float curl = (rng.NextDouble() < 0.5 ? -1f : 1f) * (0.18f + 0.2f * (float)rng.NextDouble());
            float gold = variant % 3 == 0 ? 0.08f : (variant % 3 == 1 ? 0.95f : 0.55f);
            var main = new List<Vector3>
            {
                new Vector3(0f, -0.45f, -0.05f),
                new Vector3(0.02f, 0.05f, 0f),
                new Vector3(curl * 0.18f, 0.45f, lean * 0.22f),
                new Vector3(curl * 0.32f, 0.8f, lean * 0.5f),
                new Vector3(curl * 0.22f, 1.08f, lean * 0.78f),
                new Vector3(curl * -0.05f, 1.22f, lean * 0.95f),
            };
            AddRoot(mb, main, 0.2f, 0.02f, gold, 1f, variant * 0.37f, 8, 1.4f, 0f, 1f, 6, 0.2f);
            for (int k = 0; k < 2; k++)
            {
                float at = 0.3f + 0.25f * k;
                Vector3 bp = CatmullRom(main[1], main[2], main[3], main[4], at);
                float sideSign = k == 0 ? 1f : -1f;
                var tend = new List<Vector3>
                {
                    bp,
                    bp + new Vector3(sideSign * 0.18f, 0.08f, -0.05f),
                    bp + new Vector3(sideSign * 0.33f, 0.24f, 0.06f),
                    bp + new Vector3(sideSign * 0.36f, 0.42f, 0.18f),
                };
                AddRoot(mb, tend, 0.075f, 0.01f, k == 0 ? 1f - gold : gold, 0.8f, variant + k * 0.5f, 6, 0.8f, 0.35f + 0.15f * k, 1f, 4);
            }
            return mb.Build("GenesisEruptionRoot_" + variant);
        }

        /// <summary>Gaiola: 7 raízes que nascem num anel em volta da unidade e se fecham sobre a cabeça, torcendo.</summary>
        public static Mesh CageMesh()
        {
            var mb = new MeshBuilder();
            const int n = 7;
            for (int k = 0; k < n; k++)
            {
                float a0 = k / (float)n * Mathf.PI * 2f;
                var c = new List<Vector3>();
                for (int i = 0; i <= 5; i++)
                {
                    float u = i / 5f;
                    float a = a0 + u * 1.9f * (k % 2 == 0 ? 1f : -1f);
                    float rad = Mathf.Lerp(0.85f, 0.12f, Mathf.Pow(u, 1.6f)) + Mathf.Sin(u * Mathf.PI) * 0.08f;
                    c.Add(new Vector3(Mathf.Cos(a) * rad, -0.25f + u * 2.05f + Mathf.Sin(u * Mathf.PI) * 0.1f, Mathf.Sin(a) * rad));
                }
                AddRoot(mb, c, 0.085f, 0.014f, k % 3 == 0 ? 0.1f : 0.9f, 1f, k * 0.31f, 7, 1.1f);
            }
            return mb.Build("GenesisRootCage");
        }

        // ===================== Detritos =====================

        /// <summary>Lasca de rocha (icosaedro deformado, faceta plana) para partícula em malha.</summary>
        public static Mesh RockChunkMesh(int seed = 5)
        {
            var rng = new System.Random(seed);
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < p.Count; i++) p[i] = Vector3.Scale(p[i].normalized * (0.75f + 0.5f * (float)rng.NextDouble()), new Vector3(1f, 0.7f, 0.9f)) * 0.5f;
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var mb = new MeshBuilder();
            for (int i = 0; i < f.Length; i += 3) mb.FlatTri(p[f[i]], p[f[i + 2]], p[f[i + 1]], Color.white);
            return mb.Build("GenesisRockChunk");
        }

        // ===================== Chão (decal em malha que segue o relevo) =====================

        /// <summary>Faixa ao longo de dir (uv.x atravessado, uv.y ao longo), em coordenadas de MUNDO, colada ao chão.</summary>
        public static Mesh GroundStripWorld(Vector3 origin, Vector3 dir, float length, float halfWidth, Func<float, float, float> groundY, float lift = 0.06f)
        {
            dir.y = 0f; dir.Normalize();
            var side = Vector3.Cross(Vector3.up, dir);
            int nl = Mathf.Max(2, Mathf.CeilToInt(length / 0.3f)), nw = 10;
            var mb = new MeshBuilder();
            for (int i = 0; i <= nl; i++)
                for (int j = 0; j <= nw; j++)
                {
                    float v = i / (float)nl, u = j / (float)nw;
                    Vector3 p = origin + dir * (v * length) + side * ((u - 0.5f) * 2f * halfWidth);
                    p.y = (groundY != null ? groundY(p.x, p.z) : origin.y) + lift;
                    // uv1 = distâncias métricas (m) à borda lateral e ao fim: borda do telegraph com espessura constante
                    mb.Add(p, new Vector2(u, v), new Vector2(Mathf.Min(u, 1f - u) * 2f * halfWidth, (1f - v) * length), Color.white);
                }
            for (int i = 0; i < nl; i++)
                for (int j = 0; j < nw; j++)
                {
                    int a = i * (nw + 1) + j, b = a + 1, c = a + nw + 1, d = c + 1;
                    mb.T.Add(a); mb.T.Add(c); mb.T.Add(b); mb.T.Add(b); mb.T.Add(c); mb.T.Add(d);
                }
            return mb.Build("GenesisGroundStrip");
        }

        /// <summary>Leque (uv.x = ângulo 0..1, uv.y = raio 0..1) em MUNDO, colado ao chão.</summary>
        public static Mesh GroundFanWorld(Vector3 origin, Vector3 dir, float radius, float halfAngleDeg, Func<float, float, float> groundY, float lift = 0.06f)
        {
            dir.y = 0f; dir.Normalize();
            int na = 40, nr = Mathf.Max(3, Mathf.CeilToInt(radius / 0.3f));
            var mb = new MeshBuilder();
            for (int i = 0; i <= nr; i++)
                for (int j = 0; j <= na; j++)
                {
                    float v = i / (float)nr, u = j / (float)na;
                    float ang = Mathf.Lerp(-halfAngleDeg, halfAngleDeg, u);
                    Vector3 p = origin + Quaternion.Euler(0f, ang, 0f) * dir * (Mathf.Max(0.05f, v) * radius);
                    p.y = (groundY != null ? groundY(p.x, p.z) : origin.y) + lift;
                    float rr = Mathf.Max(0.05f, v) * radius;
                    float edgeM = Mathf.Min(ang + halfAngleDeg, halfAngleDeg - ang) * Mathf.Deg2Rad * rr;
                    mb.Add(p, new Vector2(u, v), new Vector2(edgeM, (1f - v) * radius), Color.white);
                }
            for (int i = 0; i < nr; i++)
                for (int j = 0; j < na; j++)
                {
                    int a = i * (na + 1) + j, b = a + 1, c = a + na + 1, d = c + 1;
                    mb.T.Add(a); mb.T.Add(c); mb.T.Add(b); mb.T.Add(b); mb.T.Add(c); mb.T.Add(d);
                }
            return mb.Build("GenesisGroundFan");
        }

        /// <summary>Disco (uv.y = raio 0..1) em MUNDO, colado ao chão.</summary>
        public static Mesh GroundDiscWorld(Vector3 center, float radius, Func<float, float, float> groundY, float lift = 0.05f)
        {
            int na = 28, nr = 5;
            var mb = new MeshBuilder();
            for (int i = 0; i <= nr; i++)
                for (int j = 0; j <= na; j++)
                {
                    float v = i / (float)nr, u = j / (float)na;
                    float a = u * Mathf.PI * 2f;
                    Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (v * radius);
                    p.y = (groundY != null ? groundY(p.x, p.z) : center.y) + lift;
                    mb.Add(p, new Vector2(u, v), Vector2.zero, Color.white);
                }
            for (int i = 0; i < nr; i++)
                for (int j = 0; j < na; j++)
                {
                    int a = i * (na + 1) + j, b = a + 1, c = a + na + 1, d = c + 1;
                    mb.T.Add(a); mb.T.Add(c); mb.T.Add(b); mb.T.Add(b); mb.T.Add(c); mb.T.Add(d);
                }
            return mb.Build("GenesisGroundDisc");
        }

        // ===================== Objetos / partículas =====================

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, bool castShadows = false)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = castShadows;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            return go;
        }

        private static MaterialPropertyBlock _mpb;

        /// <summary>_Grow/_Pulse por renderer (instancing) — sem criar material.</summary>
        public static void SetRootState(Renderer r, float grow, float pulse)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(GrowId, Mathf.Clamp01(grow));
            _mpb.SetFloat(PulseId, Mathf.Clamp01(pulse));
            r.SetPropertyBlock(_mpb);
        }

        public static void SetGroundState(Renderer r, float fade, float progress)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FadeId, Mathf.Clamp01(fade));
            _mpb.SetFloat(ProgressId, Mathf.Clamp01(progress));
            r.SetPropertyBlock(_mpb);
        }

        /// <summary>Faíscas/partículas de luz aditivas (núcleo, poças, ponto fraco).</summary>
        public static ParticleSystem Motes(Transform parent, string name, Color color, float rate, float size, float speed, float lifetime, float radius, int max = 160)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = color;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.05f;
            main.playOnAwake = true;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.6f; noise.scrollSpeed = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GlowMaterial();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play(true);
            return ps;
        }

        /// <summary>Esporos "volumétricos": discos suaves grandes, alfa baixo, deriva lenta com ruído (nódulos/poças).</summary>
        public static ParticleSystem SoftSpores(Transform parent, string name, Color color, float rate, float size, float lifetime, float radius, int max = 90)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.45f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = color;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.35f; noise.scrollSpeed = 0.2f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.4f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0.6f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = DustMaterial() ?? GlowMaterial();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sortingFudge = 2f;
            ps.Play(true);
            return ps;
        }

        /// <summary>Sistema de detritos (lascas de rocha em malha, gravidade, quique) disparado por Emit em qualquer ponto.</summary>
        public static ParticleSystem DebrisSystem(Transform parent)
        {
            var go = new GameObject("GenesisDebris");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.3f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1.6f;
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = false;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-6f, 6f); rot.y = new ParticleSystem.MinMaxCurve(-6f, 6f); rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.6f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = RockChunkMesh();
            r.sharedMaterial = DebrisMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.enableGPUInstancing = true;
            return ps;
        }

        /// <summary>Poeira (discos suaves alfa, expandem e assentam).</summary>
        public static ParticleSystem DustSystem(Transform parent)
        {
            var go = new GameObject("GenesisDust");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 2.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.04f;
            main.maxParticles = 500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = false;
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.limit = 0.4f; limit.dampen = 0.12f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.8f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.45f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = DustMaterial() ?? GlowMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        public static void EmitBurst(ParticleSystem ps, Vector3 pos, int count, Color color, float spread, float upBias, float speedMul = 1f)
        {
            if (ps == null || count <= 0) return;
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                Vector3 d = UnityEngine.Random.insideUnitSphere; d.y = Mathf.Abs(d.y) + upBias; d.Normalize();
                ep.position = pos + new Vector3(UnityEngine.Random.Range(-spread, spread), 0.05f, UnityEngine.Random.Range(-spread, spread));
                ep.velocity = d * UnityEngine.Random.Range(ps.main.startSpeed.constantMin, ps.main.startSpeed.constantMax) * speedMul;
                ep.startColor = color;
                ps.Emit(ep, 1);
            }
        }
    }
}
