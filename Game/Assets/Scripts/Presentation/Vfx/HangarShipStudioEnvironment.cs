using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Ambiente de Estúdio HDR Procedural compartilhado entre <c>Scene_Hangar_360</c> e o palco 3D Ace Combat
    /// (<see cref="UI.HangarShipSelect3DStage"/>):
    /// - Gera uma única vez um <see cref="Cubemap"/> HDR mipmapped modelando exatamente a iluminação real do Hangar:
    ///   claraboias branco-ciano no teto (reflexos especulares nítidos sobre asas/fuselagens/canopies!),
    ///   rebote quente âmbar da Forja Fundida em +X, preenchimento ciano da Mesa Tática em -X,
    ///   janelas azuis do mezanino em +Z e reflexo suave de aço escuro sob a aeronave.
    /// - Sem esse cubemap/ReflectionProbe, materiais PBR metálicos (<c>Metallic=0.8..1.0</c>) ficam escuros,
    ///   chapados e sem vida dentro de interiores.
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

        private static Color EvaluateHangarRadiance(Vector3 d)
        {
            // Base atmosférica de aço grafite (teto frio / piso grafite-escuro)
            Color zenith = new Color(0.11f, 0.16f, 0.25f, 1f);
            Color horizon = new Color(0.09f, 0.12f, 0.17f, 1f);
            Color nadir = new Color(0.04f, 0.05f, 0.07f, 1f);

            Color col = d.y >= 0f
                ? Color.Lerp(horizon, zenith, Mathf.Pow(d.y, 0.65f))
                : Color.Lerp(horizon, nadir, Mathf.Pow(-d.y, 0.55f));

            // 1) Faixas estreitas e nítidas da claraboia central no teto (reflexos Ace Combat sobre metal escuro sem lavar!)
            if (d.y > 0.48f)
            {
                float nx = d.x / Mathf.Max(0.25f, d.y);
                float nz = d.z / Mathf.Max(0.25f, d.y);
                float stripCenter = SmoothStrip(Mathf.Abs(nx), 0.11f, 0.035f) * SmoothStrip(Mathf.Abs(nz), 1.10f, 0.18f);
                float stripPort = SmoothStrip(Mathf.Abs(nx + 0.56f), 0.07f, 0.03f) * SmoothStrip(Mathf.Abs(nz), 1.15f, 0.22f);
                float stripStbd = SmoothStrip(Mathf.Abs(nx - 0.56f), 0.07f, 0.03f) * SmoothStrip(Mathf.Abs(nz), 1.15f, 0.22f);
                // Viga estrutural central quebrando o reflexo para parecer um hangar real!
                float trussGap = 1.0f - SmoothStrip(Mathf.Abs(nz % 0.68f), 0.045f, 0.02f) * 0.72f;
                float topFade = Mathf.Clamp01((d.y - 0.48f) / 0.22f);
                col += new Color(2.45f, 2.85f, 3.45f, 0f) * (stripCenter * trussGap * topFade * 0.90f);
                col += new Color(1.35f, 1.95f, 2.65f, 0f) * ((stripPort + stripStbd) * trussGap * topFade * 0.80f);
            }

            // 2) Rebote quente dourado-laranja da Forja Fundida em +X (reflexo quente no estibordo das naves!)
            float forgeDot = Mathf.Clamp01(Vector3.Dot(d, new Vector3(0.95f, -0.05f, -0.10f).normalized));
            col += new Color(2.65f, 1.15f, 0.28f, 0f) * Mathf.Pow(forgeDot, 6.5f) * 0.92f;
            col += new Color(0.95f, 0.44f, 0.14f, 0f) * Mathf.Pow(forgeDot, 2.2f) * 0.34f;

            // 3) Preenchimento ciano da Mesa Tática em -X (contraste quente/frio cinematográfico!)
            float cyanDot = Mathf.Clamp01(Vector3.Dot(d, new Vector3(-0.94f, -0.06f, 0.12f).normalized));
            col += new Color(0.45f, 2.15f, 2.95f, 0f) * Mathf.Pow(cyanDot, 7.0f) * 0.72f;
            col += new Color(0.14f, 0.72f, 1.15f, 0f) * Mathf.Pow(cyanDot, 2.4f) * 0.28f;

            // 4) Janelas iluminadas do mezanino sul (+Z) em três painéis verticais
            if (d.z > 0.45f && d.y > 0.02f && d.y < 0.56f)
            {
                float winBand = SmoothStrip(Mathf.Abs(d.y - 0.28f), 0.18f, 0.06f);
                float winPanel = SmoothStrip(Mathf.Abs(Mathf.Abs(d.x) - 0.16f), 0.10f, 0.04f)
                               + SmoothStrip(Mathf.Abs(d.x), 0.08f, 0.03f);
                float zWeight = Mathf.Clamp01((d.z - 0.45f) / 0.35f);
                col += new Color(0.85f, 1.65f, 2.65f, 0f) * (Mathf.Clamp01(winPanel) * winBand * zWeight * 0.72f);
            }

            // 5) Faixas discretas de balizamento âmbar na comporta norte (-Z)
            if (d.z < -0.50f && d.y > -0.10f && d.y < 0.42f)
            {
                float doorWarm = Mathf.Clamp01((-d.z - 0.50f) / 0.40f) * SmoothStrip(Mathf.Abs(d.y - 0.16f), 0.20f, 0.08f);
                col += new Color(1.15f, 0.88f, 0.52f, 0f) * doorWarm * 0.36f;
            }

            col.a = 1f;
            return col;
        }

        private static float SmoothStrip(float dist, float halfWidth, float softness)
        {
            float t = Mathf.Clamp01((halfWidth + softness - dist) / Mathf.Max(0.001f, softness));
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
            probe.boxProjection = false;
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
