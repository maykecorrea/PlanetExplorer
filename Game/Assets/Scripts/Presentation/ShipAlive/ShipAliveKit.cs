using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>Nível de qualidade dos efeitos da "Nave Viva" (Mobile/modo leve = Low; PC = High).</summary>
    public enum ShipAliveTier { Low = 0, High = 1 }

    /// <summary>
    /// Utilitários procedurais da Nave Viva: shaders (Resources/Shaders/ShipAlive), materiais, malhas e partículas.
    /// Tudo gerado em código — nenhuma textura ou arte gerada por IA.
    /// </summary>
    public static class ShipAliveKit
    {
        public const string EnergyShaderPath = "Shaders/ShipAlive/ShipAliveEnergy";
        public const string HologramShaderPath = "Shaders/ShipAlive/ShipAliveHologram";
        public const string DataScreenShaderPath = "Shaders/ShipAlive/ShipAliveDataScreen";
        public const string SpaceWindowShaderPath = "Shaders/ShipAlive/ShipAliveSpaceWindow";
        public static readonly int ShipTimeId = Shader.PropertyToID("_PDShipTime");

        /// <summary>Decisão pura (testável) do nível: modo leve, Mobile (0) ou PC_Low (1 em 4 níveis) => Low.</summary>
        public static ShipAliveTier ResolveTier(bool lowSpec, int qualityLevel, int qualityLevelCount)
        {
            if (lowSpec) return ShipAliveTier.Low;
            if (qualityLevelCount >= 4 && qualityLevel <= 1) return ShipAliveTier.Low;
            if (qualityLevelCount > 1 && qualityLevel <= 0) return ShipAliveTier.Low;
            return ShipAliveTier.High;
        }

        private static readonly Dictionary<string, Shader> _shaders = new Dictionary<string, Shader>();

        public static Shader LoadShader(string resourcePath, string shaderName)
        {
            if (_shaders.TryGetValue(resourcePath, out var s) && s != null) return s;
            s = Resources.Load<Shader>(resourcePath);
            if (s == null) s = Shader.Find(shaderName);
            if (s == null) s = Shader.Find("Sprites/Default");
            _shaders[resourcePath] = s;
            return s;
        }

        public static Material Energy(string name, Color color, Color color2, float mode, float speed = 1f, float freq = 3f, float sharp = 3f,
            float baseLevel = 0.25f, float alpha = 1f, float edgeFade = 1f, float endFade = 0.12f, float noise = 0.35f)
        {
            var m = new Material(LoadShader(EnergyShaderPath, "PlanetDiscover/ShipAlive/Energy")) { name = name };
            m.SetColor("_Color", color);
            m.SetColor("_Color2", color2);
            m.SetFloat("_Mode", mode);
            m.SetFloat("_Speed", speed);
            m.SetFloat("_Freq", freq);
            m.SetFloat("_Sharp", sharp);
            m.SetFloat("_Base", baseLevel);
            m.SetFloat("_Alpha", alpha);
            m.SetFloat("_EdgeFade", edgeFade);
            m.SetFloat("_EndFade", endFade);
            m.SetFloat("_Noise", noise);
            return m;
        }

        public static Material Hologram(string name, Color color, Color rim, float mode, float alpha = 0.8f)
        {
            var m = new Material(LoadShader(HologramShaderPath, "PlanetDiscover/ShipAlive/Hologram")) { name = name };
            m.SetColor("_Color", color);
            m.SetColor("_RimColor", rim);
            m.SetFloat("_Mode", mode);
            m.SetFloat("_Alpha", alpha);
            return m;
        }

        /// <summary>Planeta 3D holográfico AAA (Mode 3): veste a esfera com a textura 2K real do planeta + atmosfera Fresnel + scanlines.</summary>
        public static Material HologramPlanet(string name, Texture2D surfaceTex, Color tint, Color rim, float alpha = 1.08f, float rotSpeed = 0.055f, float texBlend = 0.78f)
        {
            var m = Hologram(name, tint, rim, mode: 3f, alpha: alpha);
            if (surfaceTex != null)
            {
                m.mainTexture = surfaceTex;
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", surfaceTex);
            }
            if (m.HasProperty("_TexBlend")) m.SetFloat("_TexBlend", surfaceTex != null ? texBlend : 0f);
            if (m.HasProperty("_RotSpeed")) m.SetFloat("_RotSpeed", rotSpeed);
            if (m.HasProperty("_FresnelPow")) m.SetFloat("_FresnelPow", 2.15f);
            if (m.HasProperty("_ScanFreq")) m.SetFloat("_ScanFreq", 48f);
            return m;
        }

        /// <summary>Anéis planetários holográficos estilo Saturno (Mode 4): faixas concêntricas com divisão de Cassini e brilho orbital.</summary>
        public static Material HologramRing(string name, Color color, Color rim, float inner = 0.48f, float outer = 0.96f, float alpha = 0.85f)
        {
            var m = Hologram(name, color, rim, mode: 4f, alpha: alpha);
            if (m.HasProperty("_RingInner")) m.SetFloat("_RingInner", inner);
            if (m.HasProperty("_RingOuter")) m.SetFloat("_RingOuter", outer);
            if (m.HasProperty("_ScanFreq")) m.SetFloat("_ScanFreq", 36f);
            return m;
        }

        public static Material DataScreen(string name, Color color, Color accent, float seed)
        {
            var m = new Material(LoadShader(DataScreenShaderPath, "PlanetDiscover/ShipAlive/DataScreen")) { name = name };
            m.SetColor("_Color", color);
            m.SetColor("_Accent", accent);
            m.SetFloat("_Seed", seed);
            return m;
        }

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, Vector3 worldPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>Garante stream COLOR branco (1,1,1,1) para evitar que malhas procedurais fiquem pretas/invisíveis em D3D11.</summary>
        public static Mesh FillWhiteVertexColors(Mesh mesh)
        {
            if (mesh == null) return null;
            int n = mesh.vertexCount;
            if (n > 0)
            {
                var cols = new Color32[n];
                var white = new Color32(255, 255, 255, 255);
                for (int i = 0; i < n; i++) cols[i] = white;
                mesh.colors32 = cols;
            }
            return mesh;
        }

        /// <summary>Casca cilíndrica aberta (uv.x = ângulo 0..1, uv.y = altura 0..1), normais para fora.</summary>
        public static Mesh Cylinder(float radiusBottom, float radiusTop, float height, int segments, string name)
        {
            var mesh = new Mesh { name = name };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float a = u * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(dir * radiusBottom); v.Add(dir * radiusTop + Vector3.up * height);
                n.Add(dir); n.Add(dir);
                uv.Add(new Vector2(u, 0f)); uv.Add(new Vector2(u, 1f));
                if (i < segments)
                {
                    int b = i * 2;
                    tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);
                    tri.Add(b + 1); tri.Add(b + 3); tri.Add(b + 2);
                }
            }
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            FillWhiteVertexColors(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Quad horizontal (plano XZ) centrado, uv 0..1, normal para cima.</summary>
        public static Mesh FlatQuad(float sizeX, float sizeZ, string name)
        {
            var mesh = new Mesh { name = name };
            float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
            mesh.vertices = new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(-hx, 0, hz), new Vector3(hx, 0, hz) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            FillWhiteVertexColors(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Quad vertical (plano XY) centrado, uv 0..1, normal -Z (face para +Z vista de frente com Cull Off).</summary>
        public static Mesh UprightQuad(float width, float height, string name)
        {
            var mesh = new Mesh { name = name };
            float hx = width * 0.5f, hy = height * 0.5f;
            mesh.vertices = new[] { new Vector3(-hx, -hy, 0), new Vector3(hx, -hy, 0), new Vector3(-hx, hy, 0), new Vector3(hx, hy, 0) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            FillWhiteVertexColors(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Brilho volumétrico barato: 3 quads verticais cruzados (0/60/120°), visível de qualquer ângulo horizontal.</summary>
        public static GameObject CrossGlow(string name, Transform parent, Vector3 worldPos, float size, Material mat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            var q = UprightQuad(size, size, name + "_Quad");
            for (int i = 0; i < 3; i++)
            {
                var go = MeshObject(name + "_" + i, root.transform, q, mat, worldPos);
                go.transform.rotation = Quaternion.Euler(0f, i * 60f, 0f);
            }
            var h = MeshObject(name + "_H", root.transform, FlatQuad(size, size, name + "_HQuad"), mat, worldPos);
            return root;
        }

        public static Mesh Octahedron(float r, string name)
        {
            var mesh = new Mesh { name = name };
            var p = new[] { Vector3.up * r * 1.4f, Vector3.down * r * 1.4f, Vector3.right * r, Vector3.left * r, Vector3.forward * r, Vector3.back * r };
            int[] faces = { 0, 4, 2, 0, 2, 5, 0, 5, 3, 0, 3, 4, 1, 2, 4, 1, 5, 2, 1, 3, 5, 1, 4, 3 };
            var v = new Vector3[faces.Length]; var tri = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++) { v[i] = p[faces[i]]; tri[i] = i; }
            mesh.vertices = v; mesh.triangles = tri;
            FillWhiteVertexColors(mesh);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh _sphere;
        public static Mesh Sphere()
        {
            if (_sphere != null) return _sphere;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var src = tmp.GetComponent<MeshFilter>().sharedMesh;
            _sphere = src != null ? Object.Instantiate(src) : new Mesh();
            _sphere.name = "ShipAliveSphere";
            FillWhiteVertexColors(_sphere);
            if (Application.isPlaying) Object.Destroy(tmp); else Object.DestroyImmediate(tmp);
            return _sphere;
        }

        public static LineRenderer Line(string name, Transform parent, Material mat, float width, int count, bool loop = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.startColor = Color.white;
            lr.endColor = Color.white;
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = count;
            lr.widthMultiplier = width;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return lr;
        }

        /// <summary>Partículas subindo dentro de um cilindro (motes de energia). Material = Energy modo 1 (ponto suave).</summary>
        public static ParticleSystem RisingMotes(string name, Transform parent, Vector3 worldPos, float radius, float height,
            int maxParticles, float rate, Material mat, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // cone/círculo emite para +Y
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 4f;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = maxParticles;
            float speed = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(height / (speed * 1.3f), height / (speed * 0.8f));
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed * 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 1f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.8f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.6f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 0.05f;
            ps.Play();
            return ps;
        }

        public static void SafeDestroy(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }
}
