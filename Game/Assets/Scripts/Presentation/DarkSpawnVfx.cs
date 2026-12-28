using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Texturas e materiais do "nascimento das trevas". Tudo procedural (geometria/gradiente feitos por código, sem arte de IA)
    /// e só com o shader do material-modelo Resources/VFX/SkillVfxAdditive (URP Particles/Unlit, vai no build — ver 4d77901).
    /// Aditivo para brilho; alfa (mesmo shader e mesma variante _SURFACE_TYPE_TRANSPARENT, só _SrcBlend/_DstBlend) para fumaça escura.
    /// </summary>
    public static class DarkSpawnVfxAssets
    {
        public static readonly Color SigilViolet = new Color(0.62f, 0.16f, 1.0f, 1f);
        public static readonly Color SigilHot = new Color(0.95f, 0.55f, 1.0f, 1f);
        public static readonly Color MiasmaDark = new Color(0.10f, 0.02f, 0.16f, 1f);

        private static Texture2D _sigilGlow, _softLine, _softBlob, _chunk, _ring, _portal, _crack;
        private static Material _scorchMat; private static Texture2D _scorch;
        private static Material _lineMat, _glowMat, _emberMat, _crackMat, _smokeMat, _debrisMat, _ringMat, _portalMat, _portalRimMat;

        public static Texture2D SigilGlowTexture
        {
            get
            {
                if (_sigilGlow != null) return _sigilGlow;
                const int n = 256;
                float[] mask = HeptagramSigilGeometry.RasterizeGlowMask(n, 0.014f, 0.045f);
                var px = new Color32[n * n];
                for (int i = 0; i < px.Length; i++)
                {
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(mask[i] * 255f), 0, 255);
                    px[i] = new Color32(b, b, b, b);
                }
                _sigilGlow = MakeTex("pd_dark_sigil_glow", n, n, px, TextureWrapMode.Clamp);
                return _sigilGlow;
            }
        }

        private static Texture2D SoftLine
        {
            get
            {
                if (_softLine != null) return _softLine;
                const int w = 8, h = 32;
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    float v = (y + 0.5f) / h * 2f - 1f;
                    float a = Mathf.Exp(-v * v * 6f);
                    if (Mathf.Abs(v) < 0.22f) a = 1f;
                    byte b = (byte)(a * 255f);
                    for (int x = 0; x < w; x++) px[y * w + x] = new Color32(b, b, b, b);
                }
                _softLine = MakeTex("pd_dark_softline", w, h, px, TextureWrapMode.Clamp);
                return _softLine;
            }
        }

        private static Texture2D SoftBlob
        {
            get
            {
                if (_softBlob != null) return _softBlob;
                const int n = 64;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    // fumaça: borda irregular por ruído barato (sem Random: hash determinístico)
                    float noise = Mathf.PerlinNoise(x * 0.11f, y * 0.11f) * 0.35f;
                    float a = Mathf.Clamp01(1f - r - noise * r);
                    a = a * a;
                    byte b = (byte)(a * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, b);
                }
                _softBlob = MakeTex("pd_dark_softblob", n, n, px, TextureWrapMode.Clamp);
                return _softBlob;
            }
        }

        /// <summary>Mesma bolha com RGB = alfa (para o aditivo: preto some).</summary>
        private static Texture2D _softBlobAdd;
        private static Texture2D SoftBlobAdditive
        {
            get
            {
                if (_softBlobAdd != null) return _softBlobAdd;
                const int n = 32;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                    a = a * a * a;
                    byte b = (byte)(a * 255f);
                    px[y * n + x] = new Color32(b, b, b, b);
                }
                _softBlobAdd = MakeTex("pd_dark_ember", n, n, px, TextureWrapMode.Clamp);
                return _softBlobAdd;
            }
        }

        private static Texture2D Chunk
        {
            get
            {
                if (_chunk != null) return _chunk;
                const int n = 32;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float ang = Mathf.Atan2(v, u);
                    float rim = 0.70f + 0.07f * Mathf.Sin(ang * 3f + 1.3f) + 0.05f * Mathf.Sin(ang * 7f + 0.4f); // pedra irregular, não estrela
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = r < rim ? 1f : Mathf.Clamp01(1f - (r - rim) * 14f);
                    float shade = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((u + v + 1f) * 0.5f)); // luz de cima-esquerda
                    byte c = (byte)(shade * 255f);
                    px[y * n + x] = new Color32(c, c, c, (byte)(a * 255f));
                }
                _chunk = MakeTex("pd_dark_chunk", n, n, px, TextureWrapMode.Clamp);
                return _chunk;
            }
        }

        private static Texture2D Ring
        {
            get
            {
                if (_ring != null) return _ring;
                const int n = 128;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float d = (r - 0.82f) / 0.12f;
                    float a = r > 1f ? 0f : Mathf.Exp(-d * d) * Mathf.Clamp01(r / 0.82f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                _ring = MakeTex("pd_dark_ring", n, n, px, TextureWrapMode.Clamp);
                return _ring;
            }
        }

        private static Texture2D Portal
        {
            get
            {
                if (_portal != null) return _portal;
                const int n = 128;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float swirl = 0.5f + 0.5f * Mathf.Sin(ang * 3f + r * 14f);
                    float a = Mathf.Clamp01(1f - Mathf.Pow(r, 3f)) * (0.78f + 0.22f * swirl);
                    if (r > 1f) a = 0f;
                    byte c = (byte)(Mathf.Lerp(40f, 255f, swirl * r) );
                    px[y * n + x] = new Color32(c, c, c, (byte)(a * 255f));
                }
                _portal = MakeTex("pd_dark_portal", n, n, px, TextureWrapMode.Clamp);
                return _portal;
            }
        }

        /// <summary>Rachaduras radiais (aditivo) desenhadas por código: 9 raios quebrados com galhos.</summary>
        private static Texture2D Crack
        {
            get
            {
                if (_crack != null) return _crack;
                const int n = 256;
                var buf = new float[n * n];
                var rng = new System.Random(7);
                for (int k = 0; k < 9; k++)
                {
                    float ang = k * (Mathf.PI * 2f / 9f) + (float)rng.NextDouble() * 0.4f;
                    DrawBolt(buf, n, 0f, 0f, ang, 0.18f, 0.95f, rng, 2);
                }
                var px = new Color32[n * n];
                for (int i = 0; i < px.Length; i++)
                {
                    byte b = (byte)(Mathf.Clamp01(buf[i]) * 255f);
                    px[i] = new Color32(b, b, b, b);
                }
                _crack = MakeTex("pd_dark_cracks", n, n, px, TextureWrapMode.Clamp);
                return _crack;
            }
        }

        private static void DrawBolt(float[] buf, int n, float x, float y, float ang, float r0, float r1, System.Random rng, int depth)
        {
            float r = r0;
            float cx = Mathf.Cos(ang) * r0, cy = Mathf.Sin(ang) * r0;
            while (r < r1)
            {
                float step = 0.04f + (float)rng.NextDouble() * 0.05f;
                ang += ((float)rng.NextDouble() - 0.5f) * 0.7f;
                float nx = cx + Mathf.Cos(ang) * step, ny = cy + Mathf.Sin(ang) * step;
                float width = Mathf.Lerp(2.6f, 0.8f, r / r1) * (depth == 2 ? 1f : 0.6f);
                Stroke(buf, n, cx, cy, nx, ny, width);
                if (depth > 0 && rng.NextDouble() < 0.16)
                    DrawBolt(buf, n, 0f, 0f, ang + (rng.NextDouble() < 0.5 ? 0.6f : -0.6f), r, Mathf.Min(r1, r + 0.25f), rng, depth - 1);
                cx = nx; cy = ny; r = Mathf.Sqrt(cx * cx + cy * cy);
            }
        }

        private static void Stroke(float[] buf, int n, float ax, float ay, float bx, float by, float widthPx)
        {
            float pax = (ax * 0.5f + 0.5f) * n, pay = (ay * 0.5f + 0.5f) * n;
            float pbx = (bx * 0.5f + 0.5f) * n, pby = (by * 0.5f + 0.5f) * n;
            int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(pbx - pax), Mathf.Abs(pby - pay))) + 1;
            int rad = Mathf.CeilToInt(widthPx + 3f);
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                float px = Mathf.Lerp(pax, pbx, t), py = Mathf.Lerp(pay, pby, t);
                for (int dy = -rad; dy <= rad; dy++)
                for (int dx = -rad; dx <= rad; dx++)
                {
                    int ix = (int)px + dx, iy = (int)py + dy;
                    if (ix < 0 || iy < 0 || ix >= n || iy >= n) continue;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = d < widthPx ? 1f : Mathf.Exp(-(d - widthPx) * (d - widthPx) * 0.35f) * 0.6f;
                    int i = iy * n + ix;
                    if (a > buf[i]) buf[i] = a;
                }
            }
        }

        private static Texture2D MakeTex(string name, int w, int h, Color32[] px, TextureWrapMode wrap)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = name, wrapMode = wrap, filterMode = FilterMode.Bilinear, anisoLevel = 2 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        private static Material Additive(Texture tex)
        {
            var m = SkillWorldVfx.MaterialFor(tex, additive: true); // cache por textura: estas texturas são só nossas
            if (m != null && m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f); // linhas/quads deitados: visíveis de qualquer lado
            return m;
        }

        /// <summary>Alfa normal (fumaça e terra escuras). Mesmo shader/variante do material-modelo; só muda o blend.</summary>
        public static Material AlphaBlend(Texture tex, string name)
        {
            var sh = SkillWorldVfx.AdditiveParticleShader();
            if (sh == null) return null;
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHAMODULATE_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = 3000;
            return m;
        }

        /// <summary>Decalque de chão queimado/vazio sob o sigilo (alfa; desenha antes das linhas aditivas).</summary>
        public static Material ScorchMat
        {
            get
            {
                if (_scorchMat != null) return _scorchMat;
                _scorchMat = AlphaBlend(ScorchTexture, "pd_dark_scorch");
                if (_scorchMat != null) _scorchMat.renderQueue = 2990;
                return _scorchMat;
            }
        }

        public static Texture2D ScorchTexture
        {
            get
            {
                if (_scorch != null) return _scorch;
                const int n = 128;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    // borda irregular (queimado), núcleo quase opaco; ruído em anéis para não ficar um disco liso
                    // borda rasgada: várias frequências + "línguas" de queimado saindo para fora
                    float tongues = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 4.5f + 0.9f)), 6f) * 0.12f + Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 7f + 2.4f)), 8f) * 0.08f;
                    float edge = 0.78f + 0.08f * Mathf.Sin(ang * 5f + 0.7f) + 0.06f * Mathf.Sin(ang * 11f + 2.1f) + 0.04f * Mathf.Sin(ang * 23f + 1.1f) + tongues;
                    edge = Mathf.Min(edge, 0.99f);
                    float a = 1f - Mathf.SmoothStep(edge - 0.30f, edge, r);
                    // centro mais escuro (núcleo opaco) e granulado só na borda
                    float core = 1f - Mathf.SmoothStep(0.0f, 0.55f, r);
                    float grain = 0.80f + 0.20f * Mathf.Sin(u * 37f + Mathf.Sin(v * 23f) * 2f) * Mathf.Sin(v * 41f);
                    a = Mathf.Clamp01(Mathf.Lerp(a, a * grain, Mathf.SmoothStep(0.35f, edge, r)) * (0.82f + 0.18f * core) + 0.18f * core);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                _scorch = MakeTex("pd_dark_scorch", n, n, px, TextureWrapMode.Clamp);
                return _scorch;
            }
        }

        public static Material LineMat => _lineMat != null ? _lineMat : (_lineMat = Additive(SoftLine));
        public static Material GlowMat => _glowMat != null ? _glowMat : (_glowMat = Additive(SigilGlowTexture));
        public static Material EmberMat => _emberMat != null ? _emberMat : (_emberMat = Additive(SoftBlobAdditive));
        public static Material CrackMat => _crackMat != null ? _crackMat : (_crackMat = Additive(Crack));
        public static Material SmokeMat => _smokeMat != null ? _smokeMat : (_smokeMat = AlphaBlend(SoftBlob, "pd_dark_smoke"));
        public static Material DebrisMat => _debrisMat != null ? _debrisMat : (_debrisMat = AlphaBlend(Chunk, "pd_dark_debris"));
        public static Material RingMat => _ringMat != null ? _ringMat : (_ringMat = AlphaBlend(Ring, "pd_dark_shockwave"));
        public static Material PortalMat => _portalMat != null ? _portalMat : (_portalMat = AlphaBlend(Portal, "pd_dark_portal"));
        public static Material PortalRimMat => _portalRimMat != null ? _portalRimMat : (_portalRimMat = Additive(Ring));

        private static Mesh _quad;
        /// <summary>Quad deitado no plano XZ, lado 2 (raio 1).</summary>
        public static Mesh GroundQuad
        {
            get
            {
                if (_quad != null) return _quad;
                _quad = new Mesh { name = "pd_ground_quad" };
                _quad.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) };
                _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                // cor de vértice branca: o shader de partículas multiplica por ela (sem isso o alfa vem 0 e os quads alfa somem)
                _quad.colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
                _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _quad.RecalculateNormals();
                _quad.RecalculateBounds();
                return _quad;
            }
        }

        private static Mesh _ticks;
        /// <summary>Riscos de runa entre os dois círculos (quads finos), um mesh compartilhado.</summary>
        public static Mesh RuneTicksMesh
        {
            get
            {
                if (_ticks != null) return _ticks;
                int n = HeptagramSigilGeometry.RuneTicks;
                var v = new Vector3[n * 4];
                var uv = new Vector2[n * 4];
                var tri = new int[n * 6];
                for (int t = 0; t < n; t++)
                {
                    HeptagramSigilGeometry.RuneTick(t, out float x0, out float z0, out float x1, out float z1);
                    Vector3 a = new Vector3(x0, 0f, z0), b = new Vector3(x1, 0f, z1);
                    Vector3 side = Vector3.Cross((b - a).normalized, Vector3.up) * 0.012f;
                    v[t * 4 + 0] = a - side; v[t * 4 + 1] = a + side; v[t * 4 + 2] = b + side; v[t * 4 + 3] = b - side;
                    uv[t * 4 + 0] = new Vector2(0, 0); uv[t * 4 + 1] = new Vector2(0, 1); uv[t * 4 + 2] = new Vector2(1, 1); uv[t * 4 + 3] = new Vector2(1, 0);
                    tri[t * 6 + 0] = t * 4; tri[t * 6 + 1] = t * 4 + 2; tri[t * 6 + 2] = t * 4 + 1;
                    tri[t * 6 + 3] = t * 4; tri[t * 6 + 4] = t * 4 + 3; tri[t * 6 + 5] = t * 4 + 2;
                }
                var vc = new Color32[v.Length];
                for (int i = 0; i < vc.Length; i++) vc[i] = new Color32(255, 255, 255, 255);
                _ticks = new Mesh { name = "pd_sigil_ticks", vertices = v, uv = uv, colors32 = vc, triangles = tri };
                _ticks.RecalculateBounds();
                return _ticks;
            }
        }
    }

    /// <summary>
    /// Uma instância do nascimento das trevas (sigilo de 7 pontas invertido + miasma + rachaduras + terra + onda escura + luz).
    /// Pool: DarkSpawnVfxPool. Animado no Update sem alocação.
    /// </summary>
    public sealed class DarkSpawnSigilFx : MonoBehaviour
    {
        private const int CircleSegments = 64;
        private LineRenderer _outer, _inner, _star;
        private Vector3[] _outerPts, _innerPts, _starPts;
        private MeshRenderer _scorch, _glow, _ticks, _crack, _ring, _portal, _portalRim;
        private ParticleSystem _smoke, _lowSmoke, _embers, _debris, _motes;
        // Modo TERRA (renascer comum, Mayke t410u): sem sigilo/luz roxa — terra rachando, poeira e pedrinhas
        private ParticleSystem _pebbles;
        private bool _earth;
        private EarthEmergeFx _earthFx; // modo terra: efeito dedicado (decal de rachaduras + poeira soft + pedrinhas)
        private static readonly ParticleSystem.MinMaxGradient SmokeViolet = new ParticleSystem.MinMaxGradient(new Color(0.30f, 0.07f, 0.45f, 0.70f), new Color(0.07f, 0.01f, 0.11f, 0.85f));
        private static readonly ParticleSystem.MinMaxGradient LowSmokeViolet = new ParticleSystem.MinMaxGradient(new Color(0.34f, 0.08f, 0.50f, 0.48f), new Color(0.08f, 0.01f, 0.12f, 0.68f));
        private static readonly ParticleSystem.MinMaxGradient DustTan = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.50f, 0.36f, 0.55f), new Color(0.38f, 0.29f, 0.20f, 0.70f));
        private static readonly ParticleSystem.MinMaxGradient LowDustTan = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.44f, 0.31f, 0.40f), new Color(0.33f, 0.25f, 0.17f, 0.55f));
        private static readonly Color EarthCrack = new Color(0.42f, 0.27f, 0.13f, 1f);
        private Light _light;
        private MaterialPropertyBlock _mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private float _t, _draw, _rise, _hold, _radius;
        private bool _playing, _burstDone, _usesDirt, _boss;
        private bool _hasLight;
        public bool IsPlaying => _playing;
        /// <summary>Brilho aditivo dentro do círculo (era 0,9 → −40%).</summary>
        public const float GlowInsideCircle = 0.54f;
        /// <summary>Escala do decalque queimado: borda (~0,8 da textura) passa do anel externo (raio 1).</summary>
        public const float ScorchScale = 1.8f;
        private bool _lowSmokeOn;
        public float Elapsed => _t;

        public static int ActiveLights { get; private set; }
        public const int MaxLights = 4;

        internal void Build()
        {
            _mpb = new MaterialPropertyBlock();
            _outerPts = new Vector3[CircleSegments + 1];
            _innerPts = new Vector3[CircleSegments + 1];
            _starPts = new Vector3[HeptagramSigilGeometry.Points + 1];
            var xs = new float[CircleSegments + 1];
            var zs = new float[CircleSegments + 1];
            HeptagramSigilGeometry.FillCircle(xs, zs, HeptagramSigilGeometry.OuterCircleRadius, CircleSegments);
            for (int i = 0; i <= CircleSegments; i++) _outerPts[i] = new Vector3(xs[i], 0f, zs[i]);
            HeptagramSigilGeometry.FillCircle(xs, zs, HeptagramSigilGeometry.InnerCircleRadius, CircleSegments);
            for (int i = 0; i <= CircleSegments; i++) _innerPts[i] = new Vector3(xs[i], 0f, zs[i]);
            var sx = new float[8]; var sz = new float[8];
            HeptagramSigilGeometry.FillStarPolyline(sx, sz);
            for (int i = 0; i < 8; i++) _starPts[i] = new Vector3(sx[i], 0f, sz[i]);

            _scorch = MakeQuad("ScorchVoid", DarkSpawnVfxAssets.ScorchMat, DarkSpawnVfxAssets.GroundQuad, 0.05f); // ~8 cm: acima do relevo das pedras do piso
            _glow = MakeQuad("SigilGlow", DarkSpawnVfxAssets.GlowMat, DarkSpawnVfxAssets.GroundQuad, 0.025f);
            _crack = MakeQuad("Cracks", DarkSpawnVfxAssets.CrackMat, DarkSpawnVfxAssets.GroundQuad, 0.02f);
            _ticks = MakeQuad("RuneTicks", DarkSpawnVfxAssets.LineMat, DarkSpawnVfxAssets.RuneTicksMesh, 0.035f);
            _ring = MakeQuad("Shockwave", DarkSpawnVfxAssets.RingMat, DarkSpawnVfxAssets.GroundQuad, 0.05f);
            _portal = MakeQuad("Portal", DarkSpawnVfxAssets.PortalMat, DarkSpawnVfxAssets.GroundQuad, 0.04f);
            _portalRim = MakeQuad("PortalRim", DarkSpawnVfxAssets.PortalRimMat, DarkSpawnVfxAssets.GroundQuad, 0.045f);
            _outer = MakeLine("OuterCircle", 0.05f);
            _inner = MakeLine("InnerCircle", 0.035f);
            _star = MakeLine("Heptagram", 0.06f);

            _smoke = MakeParticles("Miasma", DarkSpawnVfxAssets.SmokeMat, maxParticles: 40);
            {
                var m = _smoke.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
                m.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.30f, 0.07f, 0.45f, 0.70f), new Color(0.07f, 0.01f, 0.11f, 0.85f)); // miasma violeta-escuro (lê no chão escuro)
                m.gravityModifier = -0.06f;
                var sh = _smoke.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = _smoke.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sol = _smoke.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
                var rot = _smoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
                var em = _smoke.emission; em.rateOverTime = 0f;
            }

            _embers = MakeParticles("Embers", DarkSpawnVfxAssets.EmberMat, maxParticles: 24);
            {
                var m = _embers.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.25f, 1.6f, 1f), new Color(0.35f, 0.05f, 0.75f, 1f));
                m.gravityModifier = -0.15f;
                var sh = _embers.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.9f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var noise = _embers.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.8f;
                var col = _embers.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.3f, 0.1f, 0.4f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var em = _embers.emission; em.rateOverTime = 0f;
            }

            // Terra: nuvem baixa de poeira escura que estoura para os lados (os "pontinhos" pretos liam como sujeira de tela)
            _debris = MakeParticles("DirtBurst", DarkSpawnVfxAssets.SmokeMat, maxParticles: 24);
            {
                var m = _debris.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.0f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.24f, 0.18f, 0.15f, 0.80f), new Color(0.11f, 0.08f, 0.09f, 0.90f));
                m.gravityModifier = 0.35f;
                var sh = _debris.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.35f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var lim = _debris.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.4f; lim.dampen = 0.18f;
                var col = _debris.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sol = _debris.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.7f));
                var em = _debris.emission; em.rateOverTime = 0f;
            }

            // Miasma rasteiro: densa, baixa, espalha pelo chão a partir do sigilo
            _pebbles = MakeParticles("Pebbles", DarkSpawnVfxAssets.DebrisMat, maxParticles: 20);
            {
                var m = _pebbles.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.40f, 0.31f, 0.22f, 1f), new Color(0.22f, 0.17f, 0.12f, 1f));
                m.gravityModifier = 1.6f; // pedrinhas sobem e caem (não flutuam)
                var sh = _pebbles.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 0.3f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var rol = _pebbles.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
                var em = _pebbles.emission; em.rateOverTime = 0f;
            }

            _lowSmoke = MakeParticles("LowMiasma", DarkSpawnVfxAssets.SmokeMat, maxParticles: 48);
            {
                var m = _lowSmoke.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
                m.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.3f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.34f, 0.08f, 0.50f, 0.48f), new Color(0.08f, 0.01f, 0.12f, 0.68f)); // deixa o chão queimado aparecer por baixo
                m.gravityModifier = 0f;
                var sh = _lowSmoke.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.75f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var vel = _lowSmoke.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(0.04f, 0.14f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                var col = _lowSmoke.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sol = _lowSmoke.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.75f, 1f, 1.5f));
                var rot = _lowSmoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                var em = _lowSmoke.emission; em.rateOverTime = 0f;
            }

            _motes = MakeParticles("PurpleMotes", DarkSpawnVfxAssets.EmberMat, maxParticles: 16);
            {
                var m = _motes.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.2f, 1.4f, 0.9f));
                var sh = _motes.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1f; sh.radiusThickness = 0f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var em = _motes.emission; em.rateOverTime = 0f;
            }

            var lgo = new GameObject("DarkLight");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            _light = lgo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(0.62f, 0.2f, 1f);
            _light.shadows = LightShadows.None;
            _light.range = 6f;
            _light.intensity = 0f;
            _light.renderMode = LightRenderMode.Auto;
            lgo.SetActive(false);
            gameObject.SetActive(false);
        }

        private MeshRenderer MakeQuad(string n, Material m, Mesh mesh, float y)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        private LineRenderer MakeLine(string n, float width)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.alignment = LineAlignment.TransformZ;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // linha deitada no chão: Y local → -Z do mundo, Z local → cima
            lr.sharedMaterial = DarkSpawnVfxAssets.LineMat;
            lr.widthMultiplier = width;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = 0;
            return lr;
        }

        private ParticleSystem MakeParticles(string n, Material m, int maxParticles)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 4f;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        /// <summary>
        /// Começa: <paramref name="forwardFlat"/> = direção câmera→mundo no chão; a ponta da estrela aponta para a câmera.
        /// Linhas se desenham em <paramref name="drawSeconds"/>, a terra estoura, o corpo sobe por <paramref name="riseSeconds"/>, some depois.
        /// </summary>
        public void Play(Vector3 groundPos, Vector3 forwardFlat, MonsterEmergenceProfile profile, float drawSeconds, float riseSeconds, float holdSeconds,
            bool earthOnly = false)
        {
            _earth = earthOnly && profile.UsesDirt;
            { var sm = _smoke.main; sm.startColor = _earth ? DustTan : SmokeViolet; }
            { var lm = _lowSmoke.main; lm.startColor = _earth ? LowDustTan : LowSmokeViolet; }
            if (forwardFlat.sqrMagnitude < 1e-4f) forwardFlat = Vector3.forward;
            // pousa no chão real (normal do terreno, só yaw do forward) — regra única VfxGroundAlign
            VfxGroundAlign.PlaceOnGround(transform, groundPos, VfxGroundAlign.FlatForward(forwardFlat), 0f);
            _radius = Mathf.Max(0.8f, profile.SigilRadiusMeters);
            transform.localScale = new Vector3(_radius, _radius, _radius);
            _draw = Mathf.Max(0.1f, drawSeconds);
            _rise = Mathf.Max(0.2f, riseSeconds);
            _hold = Mathf.Max(0f, holdSeconds);
            _usesDirt = profile.UsesDirt;
            _boss = profile.IsBoss;
            _t = 0f;
            _burstDone = false;
            _playing = true;
            _outer.positionCount = 0; _inner.positionCount = 0; _star.positionCount = 0;
            _portal.gameObject.SetActive(!_usesDirt);
            _portalRim.gameObject.SetActive(!_usesDirt);
            _crack.gameObject.SetActive(_usesDirt);
            SetAlpha(_scorch, DarkSpawnVfxAssets.MiasmaDark, 0f);
            _lowSmokeOn = false;
            SetAlpha(_glow, DarkSpawnVfxAssets.SigilViolet, 0f);
            SetAlpha(_ticks, DarkSpawnVfxAssets.SigilViolet, 0f);
            SetAlpha(_crack, DarkSpawnVfxAssets.SigilViolet, 0f);
            SetAlpha(_ring, DarkSpawnVfxAssets.MiasmaDark, 0f);
            SetAlpha(_portal, DarkSpawnVfxAssets.MiasmaDark, 0f);
            SetAlpha(_portalRim, DarkSpawnVfxAssets.SigilViolet, 0f);
            ReleaseLight();
            _hasLight = !_earth && ActiveLights < MaxLights;
            if (_hasLight) { ActiveLights++; _light.gameObject.SetActive(true); _light.range = _boss ? 11f : 6f; }
            gameObject.SetActive(true);
            if (_earth)
            {
                // nada do sigilo/miasma/decal laranja: só o efeito de terra (escala 1, alinhado pelo VfxGroundAlign)
                transform.localScale = Vector3.one;
                _crack.gameObject.SetActive(false);
                if (_earthFx == null) _earthFx = EarthEmergeFx.Create(transform);
                _earthFx.Play(groundPos, forwardFlat, _draw, _rise, Mathf.Clamp(profile.SigilRadiusMeters * 0.6f, 0.6f, 1f));
                return;
            }
            if (!_earth)
            {
                var em = _motes.emission; em.rateOverTime = 22f;
                _motes.Play(true);
                SfxLibrary.PlayAt("skills", "cast_dark", groundPos, _boss ? 0.95f : 0.55f, 0.05f);
            }
        }

        /// <summary>Avança a animação manualmente (capturas em batchmode).</summary>
        public void StepForCapture(float dt)
        {
            Tick(dt);
            if (_earth && _earthFx != null) _earthFx.Simulate(dt);
            _smoke.Simulate(dt, true, false, false);
            _embers.Simulate(dt, true, false, false);
            _debris.Simulate(dt, true, false, false);
            _pebbles.Simulate(dt, true, false, false);
            _lowSmoke.Simulate(dt, true, false, false);
            _motes.Simulate(dt, true, false, false);
        }

        private void Update()
        {
            if (_playing) Tick(Time.deltaTime);
        }

        private void Tick(float dt)
        {
            _t += dt;
            if (_earth)
            {
                if (_earthFx != null) _earthFx.Tick(dt);
                if (_earthFx == null || !_earthFx.Playing) Stop();
                return;
            }
            float draw01 = Mathf.Clamp01(_t / _draw);
            float riseEnd = _draw + _rise;
            float fadeStart = riseEnd + _hold;
            float fade = 1f - Mathf.Clamp01((_t - fadeStart) / 0.9f);

            // 1) Linhas se desenham: círculo externo → interno → estrela (varredura)
            Sweep(_outer, _outerPts, Mathf.Clamp01(draw01 / 0.45f));
            Sweep(_inner, _innerPts, Mathf.Clamp01((draw01 - 0.2f) / 0.4f));
            Sweep(_star, _starPts, Mathf.Clamp01((draw01 - 0.35f) / 0.65f));

            float pulse = _t > _draw ? 0.82f + 0.18f * Mathf.Sin((_t - _draw) * 9f) : 1f;
            float lineA = _earth ? 0f : draw01 * fade * pulse;
            Color hot = Color.Lerp(DarkSpawnVfxAssets.SigilViolet, DarkSpawnVfxAssets.SigilHot, 0.35f + 0.35f * Mathf.Sin(_t * 6f));
            SetLineColor(_outer, hot * 2.2f, lineA);
            SetLineColor(_inner, DarkSpawnVfxAssets.SigilViolet * 1.8f, lineA);
            SetLineColor(_star, hot * 2.6f, lineA);
            SetAlpha(_ticks, DarkSpawnVfxAssets.SigilViolet * 1.6f, _earth ? 0f : Mathf.Clamp01((draw01 - 0.6f) / 0.4f) * fade);
            SetAlpha(_glow, DarkSpawnVfxAssets.SigilViolet * 1.15f, _earth ? 0f : draw01 * fade * pulse * GlowInsideCircle); // −40%: o chão queimado precisa ler

            // Chão escurece: decalque queimado/vazio cresce com o desenho e fica até o fim
            float scorchGrow = Mathf.Clamp01(_t / (_draw + 0.35f));
            _scorch.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, _usesDirt ? ScorchScale : ScorchScale * 0.85f, 1f - (1f - scorchGrow) * (1f - scorchGrow));
            SetAlpha(_scorch, new Color(0.012f, 0.0f, 0.02f, 1f), Mathf.SmoothStep(0f, 1f, scorchGrow) * fade * (_usesDirt ? 1f : 0.8f));
            if (!_lowSmokeOn && _t >= _draw * 0.5f)
            {
                _lowSmokeOn = true;
                var le = _lowSmoke.emission; le.rateOverTime = _boss ? 44f : 26f;
                _lowSmoke.Play(true);
                _lowSmoke.Emit(_boss ? 16 : 10);
            }

            // 2) Estouro: rachaduras + terra + onda escura (ou portal para voador)
            if (!_burstDone && _t >= _draw)
            {
                _burstDone = true;
                var em = _smoke.emission; em.rateOverTime = _boss ? 30f : 16f;
                _smoke.Play(true);
                var ee = _embers.emission; ee.rateOverTime = _earth ? 0f : (_boss ? 16f : 9f);
                if (!_earth) _embers.Play(true);
                if (_usesDirt) { _debris.Play(true); _debris.Emit(_boss ? 20 : (_earth ? 16 : 12)); }
                if (_earth) { _pebbles.Play(true); _pebbles.Emit(14); _smoke.Emit(8); }
                SfxLibrary.PlayAt("monsters", "respawn", transform.position, _boss ? 1f : 0.7f);
                if (!_earth) SfxLibrary.PlayAt("skills", "impact_dark", transform.position, _boss ? 0.8f : 0.4f);
            }
            float since = _t - _draw;
            if (_burstDone)
            {
                if (_usesDirt)
                {
                    float c = Mathf.Clamp01(since / 0.25f);
                    _crack.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.05f, c);
                    if (_earth) SetAlpha(_crack, EarthCrack * 0.9f, c * fade); // fendas de terra (sem brilho roxo)
                    else SetAlpha(_crack, DarkSpawnVfxAssets.SigilViolet * 2.0f, c * fade * (0.75f + 0.25f * Mathf.Sin(_t * 13f)));
                }
                else
                {
                    float p = Mathf.Clamp01(since / 0.35f);
                    _portal.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 0.62f, p);
                    _portal.transform.localRotation = Quaternion.Euler(0f, _t * 120f, 0f);
                    SetAlpha(_portal, DarkSpawnVfxAssets.MiasmaDark, p * fade * 0.95f);
                    _portalRim.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 0.7f, p);
                    SetAlpha(_portalRim, DarkSpawnVfxAssets.SigilHot * 1.8f, p * fade);
                }
                float w = Mathf.Clamp01(since / 0.55f);
                _ring.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, _boss ? 2.6f : 1.9f, 1f - (1f - w) * (1f - w));
                SetAlpha(_ring, DarkSpawnVfxAssets.MiasmaDark, (1f - w) * 0.8f);
            }
            if (_t > riseEnd + 0.2f)
            {
                var em = _smoke.emission; em.rateOverTime = 0f;
                var le = _lowSmoke.emission; le.rateOverTime = 0f;
                var ee = _embers.emission; ee.rateOverTime = 0f;
                var me = _motes.emission; me.rateOverTime = 0f;
            }

            if (_hasLight)
            {
                float flash = _burstDone ? Mathf.Exp(-since * 3f) * 3.5f : 0f;
                _light.intensity = (draw01 * 1.6f * pulse + flash) * fade * (_boss ? 1.6f : 1f);
            }

            if (_t > fadeStart + 2.4f) Stop();
        }

        private static void Sweep(LineRenderer lr, Vector3[] pts, float k)
        {
            int segs = pts.Length - 1;
            float f = k * segs;
            int full = Mathf.FloorToInt(f);
            if (k <= 0f) { lr.positionCount = 0; return; }
            int count = Mathf.Min(pts.Length, full + 2);
            if (lr.positionCount != count) lr.positionCount = count;
            for (int i = 0; i < count - 1; i++) lr.SetPosition(i, Swz(pts[i]));
            if (full < segs)
                lr.SetPosition(count - 1, Swz(Vector3.Lerp(pts[full], pts[full + 1], f - full)));
            else
                lr.SetPosition(count - 1, Swz(pts[segs]));
        }

        // Linha girada -90° em X: o ponto (x,0,z) do chão é (x, -z, 0) no espaço local da linha.
        private static Vector3 Swz(Vector3 p) => new Vector3(p.x, -p.z, 0f);

        private void SetLineColor(LineRenderer lr, Color c, float a)
        {
            var col = new Color(c.r * a, c.g * a, c.b * a, a);
            lr.startColor = col;
            lr.endColor = col;
        }

        private void SetAlpha(Renderer r, Color c, float a)
        {
            _mpb.Clear();
            var col = new Color(c.r, c.g, c.b, c.a * a);
            // aditivo: a cor já soma (escala RGB); alfa: usa o alfa
            if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_DstBlend") && r.sharedMaterial.GetInt("_DstBlend") == (int)BlendMode.One)
                col = new Color(c.r * a, c.g * a, c.b * a, a);
            _mpb.SetColor(BaseColorId, col);
            _mpb.SetColor(ColorId, col);
            r.SetPropertyBlock(_mpb);
        }

        private void ReleaseLight()
        {
            if (!_hasLight) return;
            _hasLight = false;
            ActiveLights = Mathf.Max(0, ActiveLights - 1);
            if (_light != null)
            {
                _light.intensity = 0f;
                _light.gameObject.SetActive(false);
            }
        }

        private void StopParticles()
        {
            if (_smoke != null) _smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_embers != null) _embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_debris != null) _debris.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_pebbles != null) _pebbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_lowSmoke != null) _lowSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_motes != null) _motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void OnDisable()
        {
            ReleaseLight();
            if (_playing)
            {
                _playing = false;
                if (_earthFx != null) _earthFx.Stop();
                StopParticles();
            }
        }

        private void OnDestroy()
        {
            ReleaseLight();
            _playing = false;
        }

        public void Stop()
        {
            if (!_playing) return;
            _playing = false;
            if (_earthFx != null) _earthFx.Stop();
            ReleaseLight();
            StopParticles();
            gameObject.SetActive(false);
            DarkSpawnVfxPool.Release(this);
        }
    }

    /// <summary>Pool do nascimento das trevas: pré-aquece N (ex.: 20 da guerra dos pilares) e reaproveita; nada de Instantiate por spawn.</summary>
    public static class DarkSpawnVfxPool
    {
        private static readonly Stack<DarkSpawnSigilFx> Free = new Stack<DarkSpawnSigilFx>();
        private static Transform _root;
        public static int Created { get; private set; }

        private static Transform Root
        {
            get
            {
                if (_root == null)
                {
                    var go = new GameObject("DarkSpawnVfxPool");
                    if (Application.isPlaying) Object.DontDestroyOnLoad(go);
                    _root = go.transform;
                    Free.Clear();
                    Created = 0;
                }
                return _root;
            }
        }

        public static void Prewarm(int count)
        {
            var r = Root;
            while (Free.Count < count)
            {
                var fx = Create(r);
                Free.Push(fx);
            }
        }

        private static DarkSpawnSigilFx Create(Transform root)
        {
            var go = new GameObject("DarkSpawnSigilFx");
            go.transform.SetParent(root, false);
            var fx = go.AddComponent<DarkSpawnSigilFx>();
            fx.Build();
            Created++;
            return fx;
        }

        public static DarkSpawnSigilFx Acquire()
        {
            var r = Root;
            while (Free.Count > 0)
            {
                var fx = Free.Pop();
                if (fx != null) return fx;
            }
            return Create(r);
        }

        internal static void Release(DarkSpawnSigilFx fx)
        {
            if (fx == null || Free.Contains(fx)) return;
            Free.Push(fx);
        }
    }
}
