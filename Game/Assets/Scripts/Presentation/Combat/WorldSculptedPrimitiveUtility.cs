using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Fábrica de malhas arquitetônicas e VFX esculpidas em cache para os WorldBuilders e telegraphs
    /// das Fases 3–6 (Ferrum-IX, Nó-Zero, Miragem de Vidro e Selva Vyr) — ZERO GameObject.CreatePrimitive!
    /// </summary>
    public static class WorldSculptedPrimitiveUtility
    {
        private static Mesh _blockMesh;
        private static Mesh _columnMesh;
        private static Mesh _domeMesh;
        private static Mesh _telegraphRingMesh;

        /// <summary>Cria um GameObject esculpido unitário (sem GameObject.CreatePrimitive) com MeshFilter, MeshRenderer e colisor padrão.</summary>
        public static GameObject CreateSculptedUnit(PrimitiveType kind)
        {
            var go = new GameObject("Sculpted_" + kind);
            Mesh mesh;
            switch (kind)
            {
                case PrimitiveType.Cylinder:
                    mesh = GetColumnMesh();
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>();
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    break;
                case PrimitiveType.Sphere:
                    mesh = GetDomeMesh();
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>();
                    var sc = go.AddComponent<SphereCollider>();
                    sc.radius = 0.5f;
                    break;
                default:
                    mesh = GetBlockMesh();
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>();
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = Vector3.zero;
                    bc.size = Vector3.one;
                    break;
            }
            return go;
        }

        public static GameObject CreateBlock(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool addBoxCollider = true, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = GetBlockMesh();
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            if (addBoxCollider)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = Vector3.zero;
                bc.size = Vector3.one;
            }
            return go;
        }

        public static GameObject CreateLocalBlock(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool addBoxCollider = false, Quaternion? localRot = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = GetBlockMesh();
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            if (addBoxCollider)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = Vector3.zero;
                bc.size = Vector3.one;
            }
            return go;
        }

        public static GameObject CreateColumn(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool addCollider = false, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            var mesh = GetColumnMesh();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            if (addCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        public static GameObject CreateLocalColumn(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool addCollider = false, Quaternion? localRot = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = scale;
            var mesh = GetColumnMesh();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            if (addCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        public static GameObject CreateDome(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool addCollider = false)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var mesh = GetDomeMesh();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            if (addCollider)
            {
                var sc = go.AddComponent<SphereCollider>();
                sc.radius = 0.5f;
            }
            return go;
        }

        public static GameObject CreateLocalDome(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool addCollider = false)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var mesh = GetDomeMesh();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            if (addCollider)
            {
                var sc = go.AddComponent<SphereCollider>();
                sc.radius = 0.5f;
            }
            return go;
        }

        private static readonly Dictionary<ulong, Material> _telegraphMatCache = new Dictionary<ulong, Material>(16);
        private const int MaxCachedTelegraphMaterials = 64;

        private sealed class TelegraphMaterialOwner : MonoBehaviour
        {
            public Material Material;

            private void OnDestroy()
            {
                if (Material != null)
                {
                    Destroy(Material);
                    Material = null;
                }
            }
        }

        private static bool IsBrokenShader(Shader s)
        {
            return s == null || !s.isSupported || string.IsNullOrEmpty(s.name) || s.name == "Hidden/InternalErrorShader";
        }

        private static Shader ResolveTelegraphShader()
        {
            Shader s = Resources.Load<Shader>("Shaders/VFX/VFX_EnergyFresnel");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("PlanetDiscover/VFX/EnergyFresnel");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Universal Render Pipeline/Unlit");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Sprites/Default");
            if (!IsBrokenShader(s)) return s;
            return null;
        }

        private static Material CreateConfiguredTelegraphMaterial(Shader sh, Color tint, string name)
        {
            var mat = new Material(sh)
            {
                name = name,
                hideFlags = HideFlags.DontSave
            };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(tint.r * 1.8f, tint.g * 1.8f, tint.b * 1.8f, 1f));
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", Mathf.Clamp(tint.a, 0.25f, 0.72f));
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_BLENDMODE_ADD");
            }
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("SHADOWCASTER", false);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 100;
            return mat;
        }

        private static Material GetOrCreateTelegraphMaterial(Shader sh, Color tint, string name, GameObject ownerGo)
        {
            if (sh == null) return null;

            Color32 c32 = tint;
            uint qr = (uint)(c32.r >> 2);
            uint qg = (uint)(c32.g >> 2);
            uint qb = (uint)(c32.b >> 2);
            uint qa = (uint)(c32.a >> 2);
            ulong colorKey = (qr << 18) | (qg << 12) | (qb << 6) | qa;
            ulong cacheKey = ((ulong)(uint)Unity67IdCompat.LegacyInstanceId(sh) << 32) | colorKey;

            if (_telegraphMatCache.TryGetValue(cacheKey, out Material cached) && cached != null)
                return cached;

            var quantizedColor = new Color(
                Mathf.Clamp01((qr * 4 + 2) / 255f),
                Mathf.Clamp01((qg * 4 + 2) / 255f),
                Mathf.Clamp01((qb * 4 + 2) / 255f),
                tint.a < 1f ? Mathf.Clamp01((qa * 4 + 2) / 255f) : 1f);

            if (_telegraphMatCache.Count < MaxCachedTelegraphMaterials)
            {
                var mat = CreateConfiguredTelegraphMaterial(sh, quantizedColor, "VFX_TelegraphRing_Shared_" + colorKey.ToString("X"));
                _telegraphMatCache[cacheKey] = mat;
                return mat;
            }

            var owned = CreateConfiguredTelegraphMaterial(sh, tint, "VFX_TelegraphRing_" + name);
            var owner = ownerGo.AddComponent<TelegraphMaterialOwner>();
            owner.Material = owned;
            return owned;
        }

        /// <summary>Anel de telegrafia shader-driven no chão (malha de disco anelar + Fresnel/Unlit transparente).</summary>
        public static GameObject CreateTelegraphDisc(string name, Transform parent, Vector3 worldPos, float radius, Color tint)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.localScale = new Vector3(radius, 1f, radius);
            go.AddComponent<MeshFilter>().sharedMesh = GetTelegraphRingMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            var sh = ResolveTelegraphShader();
            var mat = GetOrCreateTelegraphMaterial(sh, tint, name, go);
            if (mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private static Mesh GetBlockMesh()
        {
            if (_blockMesh != null) return _blockMesh;
            var m = new Mesh { name = "SculptedBlock_Unit" };
            var verts = new Vector3[]
            {
                new Vector3(-0.5f,-0.5f, 0.5f), new Vector3( 0.5f,-0.5f, 0.5f), new Vector3( 0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
                new Vector3( 0.5f,-0.5f,-0.5f), new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f), new Vector3( 0.5f, 0.5f,-0.5f),
                new Vector3(-0.5f, 0.5f, 0.5f), new Vector3( 0.5f, 0.5f, 0.5f), new Vector3( 0.5f, 0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f),
                new Vector3(-0.5f,-0.5f,-0.5f), new Vector3( 0.5f,-0.5f,-0.5f), new Vector3( 0.5f,-0.5f, 0.5f), new Vector3(-0.5f,-0.5f, 0.5f),
                new Vector3( 0.5f,-0.5f, 0.5f), new Vector3( 0.5f,-0.5f,-0.5f), new Vector3( 0.5f, 0.5f,-0.5f), new Vector3( 0.5f, 0.5f, 0.5f),
                new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(-0.5f,-0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f,-0.5f),
            };
            var uvs = new Vector2[24];
            var tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int v = f * 4;
                uvs[v] = new Vector2(0, 0); uvs[v + 1] = new Vector2(1, 0); uvs[v + 2] = new Vector2(1, 1); uvs[v + 3] = new Vector2(0, 1);
                int ti = f * 6;
                tris[ti] = v; tris[ti + 1] = v + 1; tris[ti + 2] = v + 2;
                tris[ti + 3] = v; tris[ti + 4] = v + 2; tris[ti + 5] = v + 3;
            }
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            _blockMesh = m;
            return m;
        }

        private static Mesh GetColumnMesh()
        {
            if (_columnMesh != null) return _columnMesh;
            const int sides = 24;
            var m = new Mesh { name = "SculptedColumn_Unit" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float u = i / (float)sides;
                float a = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(a) * 0.5f, cz = Mathf.Sin(a) * 0.5f;
                verts.Add(new Vector3(cx, -1f, cz)); uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(cx, 1f, cz)); uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int b0 = i * 2;
                tris.Add(b0); tris.Add(b0 + 1); tris.Add(b0 + 2);
                tris.Add(b0 + 2); tris.Add(b0 + 1); tris.Add(b0 + 3);
            }
            int tc = verts.Count; verts.Add(new Vector3(0, 1, 0)); uvs.Add(new Vector2(0.5f, 0.5f));
            int tr = verts.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 1f, Mathf.Sin(a) * 0.5f));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < sides; i++) { tris.Add(tc); tris.Add(tr + i + 1); tris.Add(tr + i); }
            int bc = verts.Count; verts.Add(new Vector3(0, -1, 0)); uvs.Add(new Vector2(0.5f, 0.5f));
            int br = verts.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -1f, Mathf.Sin(a) * 0.5f));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < sides; i++) { tris.Add(bc); tris.Add(br + i); tris.Add(br + i + 1); }
            m.vertices = verts.ToArray(); m.uv = uvs.ToArray(); m.triangles = tris.ToArray();
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            _columnMesh = m;
            return m;
        }

        private static Mesh GetDomeMesh()
        {
            if (_domeMesh != null) return _domeMesh;
            const int segs = 16, rings = 12;
            var m = new Mesh { name = "SculptedDome_Unit" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float phi = v * Mathf.PI;
                float y = Mathf.Cos(phi) * 0.5f, rad = Mathf.Sin(phi) * 0.5f;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float th = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(th) * rad, y, Mathf.Sin(th) * rad));
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }
            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s, b = a + 1, c = a + stride, d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            m.vertices = verts.ToArray(); m.uv = uvs.ToArray(); m.triangles = tris.ToArray();
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            _domeMesh = m;
            return m;
        }

        private static Mesh GetTelegraphRingMesh()
        {
            if (_telegraphRingMesh != null) return _telegraphRingMesh;
            const int segs = 40;
            var m = new Mesh
            {
                name = "VFX_TelegraphRing_Disc",
                hideFlags = HideFlags.DontSave
            };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // Disco radial + anel externo nítido (plano XZ, normal +Y)
            verts.Add(Vector3.zero);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts.Add(new Vector3(ca * 0.86f, 0.01f, sa * 0.86f));
                uvs.Add(new Vector2(0.5f + ca * 0.43f, 0.5f + sa * 0.43f));
                verts.Add(new Vector3(ca, 0.02f, sa));
                uvs.Add(new Vector2(0.5f + ca * 0.5f, 0.5f + sa * 0.5f));
            }
            for (int i = 0; i < segs; i++)
            {
                int in0 = 1 + i * 2;
                int out0 = in0 + 1;
                int in1 = in0 + 2;
                int out1 = out0 + 2;
                tris.Add(0); tris.Add(in1); tris.Add(in0);
                tris.Add(in0); tris.Add(in1); tris.Add(out0);
                tris.Add(out0); tris.Add(in1); tris.Add(out1);
            }
            m.vertices = verts.ToArray(); m.uv = uvs.ToArray(); m.triangles = tris.ToArray();
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            _telegraphRingMesh = m;
            return m;
        }
    }
}
