using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Ambiente de Estúdio Cinema Softbox procedural compartilhado entre <c>Scene_Hangar_360</c>,
    /// <see cref="UI.HangarShipSelect3DStage"/> e <see cref="UI.Ship3DInspectionStage"/>:
    /// - Gera uma única vez um <see cref="Cubemap"/> <c>RGBAHalf</c> 128x128 mipmapped modelando um palco
    ///   Hollywood de softboxes gaussianos em seda difusa sobre paredes/piso obsidiana-grafite profundos:
    ///   key quente frontal-superior suave, banco de preenchimento lateral cinza-azulado frio,
    ///   strip sutil de recorte champagne e acento ciano limpo de hangar — sem picos HDR estourados
    ///   (todos os canais &lt;= 1.35f para segurança em estágios <c>allowHDR=false</c>).
    /// - Preserva contraste dramático e leitura limpa sobre cascos metálicos PBR (<c>Metallic=0.8..1.0</c>).
    /// </summary>
    public static class HangarShipStudioEnvironment
    {
        private static Cubemap _cachedHangarCubemap;
        private static Texture2D _cachedContactShadowTex;
        private static Mesh _cachedLightShaftMesh;
        private static Mesh _cachedGroundQuadMesh;

        public static Cubemap GetOrCreateHangarStudioCubemap()
        {
            if (_cachedHangarCubemap != null)
                return _cachedHangarCubemap;

            const int size = 128;
            TextureFormat fmt = SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf)
                ? TextureFormat.RGBAHalf
                : TextureFormat.RGBA32;

            var cube = new Cubemap(size, fmt, mipChain: true)
            {
                name = "HangarAAA_StudioReflectionCubemap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };

            Color[] pixels = new Color[size * size];
            for (int f = 0; f < 6; f++)
            {
                var face = (CubemapFace)f;
                for (int y = 0; y < size; y++)
                {
                    float v = ((y + 0.5f) / size) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float u = ((x + 0.5f) / size) * 2f - 1f;
                        Vector3 dir = DirectionForFace(face, u, v).normalized;
                        pixels[y * size + x] = EvaluateHangarRadiance(dir);
                    }
                }
                cube.SetPixels(pixels, face);
            }

            cube.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            _cachedHangarCubemap = cube;
            return cube;
        }

        private static Vector3 DirectionForFace(CubemapFace face, float u, float v)
        {
            // Convenção padrão Unity Cubemap (y invertido em Texture2D SetPixels)
            float vy = -v;
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1f, vy, -u);
                case CubemapFace.NegativeX: return new Vector3(-1f, vy, u);
                case CubemapFace.PositiveY: return new Vector3(u, 1f, v);
                case CubemapFace.NegativeY: return new Vector3(u, -1f, -v);
                case CubemapFace.PositiveZ: return new Vector3(u, vy, 1f);
                default:                    return new Vector3(-u, vy, -1f);
            }
        }

        private const float MaxChannelRadiance = 1.35f;

        private static readonly SoftboxBasis WarmKeySoftbox =
            SoftboxBasis.Create(new Vector3(0.24f, 0.80f, 0.55f));
        private static readonly SoftboxBasis CoolFillBank =
            SoftboxBasis.Create(new Vector3(-0.88f, 0.16f, 0.45f));
        private static readonly SoftboxBasis ChampagneRimStrip =
            SoftboxBasis.Create(new Vector3(0.76f, 0.26f, -0.59f));
        private static readonly SoftboxBasis CoolCyanAccent =
            SoftboxBasis.Create(new Vector3(-0.56f, 0.32f, -0.76f));

        private static readonly Color WarmKeyColor = new Color(1.22f, 1.14f, 1.02f, 0f);
        private static readonly Color CoolFillColor = new Color(0.54f, 0.64f, 0.78f, 0f);
        private static readonly Color ChampagneRimColor = new Color(0.95f, 0.80f, 0.58f, 0f);
        private static readonly Color CoolCyanColor = new Color(0.38f, 0.68f, 0.86f, 0f);

        private static Color EvaluateHangarRadiance(Vector3 d)
        {
            // Paredes e piso obsidiana-grafite profundos para contraste cinematográfico
            Color zenith = new Color(0.12f, 0.14f, 0.17f, 1f);
            Color horizon = new Color(0.075f, 0.088f, 0.11f, 1f);
            Color nadir = new Color(0.04f, 0.05f, 0.065f, 1f);

            Color col = d.y >= 0f
                ? Color.Lerp(horizon, zenith, Mathf.Pow(d.y, 0.72f))
                : Color.Lerp(horizon, nadir, Mathf.Pow(-d.y, 0.62f));

            // 1) Softbox principal quente frontal-superior em seda difusa (com costuras suaves fora do centro)
            float wKey = EvaluateSilkSoftbox(d, WarmKeySoftbox, 0.52f, 0.34f, ribOffset: 0.40f, ribDepth: 0.14f, ribSigma: 0.05f);
            // 2) Banco lateral amplo cinza-azulado frio para modelagem suave do casco
            float wFill = EvaluateSilkSoftbox(d, CoolFillBank, 0.42f, 0.36f, ribOffset: 0f, ribDepth: 0f, ribSigma: 0.05f);
            // 3) Strip sutil champagne de recorte quente no estibordo traseiro
            float wRim = EvaluateSilkSoftbox(d, ChampagneRimStrip, 0.50f, 0.21f, ribOffset: 0f, ribDepth: 0f, ribSigma: 0.05f);
            // 4) Acento ciano limpo e contido de hangar (sem laser neon)
            float wCyan = EvaluateSilkSoftbox(d, CoolCyanAccent, 0.38f, 0.22f, ribOffset: 0f, ribDepth: 0f, ribSigma: 0.05f);

            // Combinação independente de ordem: cada seda oclui o fundo escuro e sobreposições normalizam sem picos HDR
            float totalWeight = wKey + wFill + wRim + wCyan;
            if (totalWeight > 0f)
            {
                float invMax = totalWeight > 1f ? (1f / totalWeight) : 1f;
                float wallVisibility = Mathf.Clamp01(1f - totalWeight);
                Color silk = (WarmKeyColor * wKey
                            + CoolFillColor * wFill
                            + ChampagneRimColor * wRim
                            + CoolCyanColor * wCyan) * invMax;
                col = col * wallVisibility + silk;
            }

            col.r = Mathf.Clamp(col.r, 0f, MaxChannelRadiance);
            col.g = Mathf.Clamp(col.g, 0f, MaxChannelRadiance);
            col.b = Mathf.Clamp(col.b, 0f, MaxChannelRadiance);
            col.a = 1f;
            return col;
        }

        private readonly struct SoftboxBasis
        {
            public readonly Vector3 Right;
            public readonly Vector3 Up;
            public readonly Vector3 Forward;

            private SoftboxBasis(Vector3 right, Vector3 up, Vector3 forward)
            {
                Right = right;
                Up = up;
                Forward = forward;
            }

            public static SoftboxBasis Create(Vector3 direction)
            {
                Vector3 fwd = direction.normalized;
                Vector3 upRef = Mathf.Abs(fwd.y) > 0.9f
                    ? new Vector3(0f, 0f, -1f)
                    : new Vector3(0f, 1f, 0f);
                Vector3 right = Vector3.Cross(upRef, fwd).normalized;
                Vector3 up = Vector3.Cross(fwd, right);
                return new SoftboxBasis(right, up, fwd);
            }
        }

        private static float EvaluateSilkSoftbox(
            Vector3 d,
            in SoftboxBasis basis,
            float sigmaU,
            float sigmaV,
            float ribOffset,
            float ribDepth,
            float ribSigma)
        {
            float fwd = Vector3.Dot(d, basis.Forward);
            if (fwd <= 0.02f) return 0f;

            float angU = Mathf.Atan2(Vector3.Dot(d, basis.Right), fwd);
            float angV = Mathf.Atan2(Vector3.Dot(d, basis.Up), fwd);
            float du = angU / sigmaU;
            float dv = angV / sigmaV;
            float w = Mathf.Exp(-0.5f * (du * du + dv * dv)) * SmoothStep01(0.02f, 0.35f, fwd);

            if (ribDepth > 0f)
            {
                float ribDist = (Mathf.Abs(Mathf.Abs(angU) - ribOffset)) / ribSigma;
                w *= 1f - ribDepth * Mathf.Exp(-0.5f * ribDist * ribDist);
            }

            return w;
        }

        private static float SmoothStep01(float edge0, float edge1, float value)
        {
            float t = Mathf.Clamp01((value - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public static ReflectionProbe AttachHangarReflectionProbe(Transform parent, Vector3 localPos, Vector3 boxSize, float intensity = 1.65f)
        {
            if (parent == null) return null;
            var existing = parent.Find("Hangar_ShipPad_ReflectionProbe");
            if (existing != null)
            {
                if (Application.isPlaying) Object.Destroy(existing.gameObject);
                else Object.DestroyImmediate(existing.gameObject);
            }

            var go = new GameObject("Hangar_ShipPad_ReflectionProbe");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = GetOrCreateHangarStudioCubemap();
            probe.size = boxSize;
            probe.intensity = intensity;
            probe.boxProjection = true;
            probe.importance = 5;
            probe.blendDistance = 2.0f;
            return probe;
        }

        public static Texture2D GetOrCreateContactShadowTexture()
        {
            if (_cachedContactShadowTex != null) return _cachedContactShadowTex;
            const int sz = 128;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, mipChain: false)
            {
                name = "HangarAAA_ContactShadowTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - r, 2.35f) * 0.72f;
                    byte av = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                    px[y * sz + x] = new Color32(0, 0, 0, av);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _cachedContactShadowTex = tex;
            return tex;
        }

        public static Mesh GetOrCreateGroundQuadMesh()
        {
            if (_cachedGroundQuadMesh != null) return _cachedGroundQuadMesh;
            var mesh = new Mesh { name = "HangarAAA_GroundQuadMesh" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f,  0.5f)
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateBounds();
            _cachedGroundQuadMesh = mesh;
            return mesh;
        }

        /// <summary>Malha aberta de cone truncado (v=0 no topo/claraboia, v=1 no piso) para feixes volumétricos de luz.</summary>
        public static Mesh GetOrCreateLightShaftConeMesh()
        {
            if (_cachedLightShaftMesh != null) return _cachedLightShaftMesh;
            const int segs = 28;
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i] = new Vector3(c * 0.44f, 0.5f, s * 0.44f);
                verts[i + segs + 1] = new Vector3(c * 1.0f, -0.5f, s * 1.0f);
                Vector3 n = new Vector3(c, 0.25f, s).normalized;
                norms[i] = n;
                norms[i + segs + 1] = n;
                uvs[i] = new Vector2(u, 0f);
                uvs[i + segs + 1] = new Vector2(u, 1f);
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int a = i;
                int b = i + 1;
                int c = i + segs + 1;
                int d = i + segs + 2;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }
            var mesh = new Mesh { name = "HangarAAA_SkylightShaftCone" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            _cachedLightShaftMesh = mesh;
            return mesh;
        }
    }
}
