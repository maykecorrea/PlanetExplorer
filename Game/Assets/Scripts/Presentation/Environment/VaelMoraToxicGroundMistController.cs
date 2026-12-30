using System;
using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Environment
{
    /// <summary>
    /// Névoa tóxica verde volumétrica rente ao solo de Vael-Mora (Task #9):
    /// - Camadas inferiores nos pés/tornozelos (+0,07 m e +0,16 m acima do relevo real): névoa esmeralda mais densa e orgânica;
    /// - Camadas médias na canela (+0,29 m e +0,42 m acima do relevo real): névoa verde-menta suave e bem mais clarinha;
    /// - Acima da canela/joelho: atmosfera 100% limpa para preservar leitura de combate, armas e telegraphs.
    /// A malha subdividida acompanha o herói em passos de 2 m e conforma cada vértice à altura real do terreno
    /// (zero alocação por quadro, FBM em espaço de mundo sem jitter).
    /// </summary>
    public sealed class VaelMoraToxicGroundMistController : MonoBehaviour
    {
        public const string ShaderResourcePath = "Shaders/Environment/PD_ToxicGroundMist";
        public const string ShaderName = "PlanetDiscover/Environment/ToxicGroundMist";

        private const float FieldSizeMeters = 46f;
        private const float SnapStepMeters = 2.0f;

        private struct MistTier
        {
            public Mesh Mesh;
            public Material Material;
            public MeshRenderer Renderer;
            public Vector3[] Vertices;
            public Color[] Colors;
            public float HeightOffset;
        }

        private Func<float, float, float> _groundHeightSampler;
        private Func<Vector3?> _anchorPosProvider;
        private Func<bool> _visibilityProvider;
        private int _gridRes = 24;
        private readonly List<MistTier> _tiers = new List<MistTier>(4);
        private ParticleSystem _lowSpores;
        private Material _sporeMat;
        private Vector2 _lastSnappedCenter = new Vector2(float.NaN, float.NaN);
        private float _currentVisibility = 1f;

        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
        private static readonly int PropNoiseScale = Shader.PropertyToID("_NoiseScale");
        private static readonly int PropDriftSpeed = Shader.PropertyToID("_DriftSpeed");
        private static readonly int PropWarpStrength = Shader.PropertyToID("_WarpStrength");
        private static readonly int PropDensity = Shader.PropertyToID("_Density");
        private static readonly int PropSoftDepth = Shader.PropertyToID("_SoftDepth");
        private static readonly int PropGlobalFade = Shader.PropertyToID("_GlobalFade");
        private static readonly int PropPhaseOffset = Shader.PropertyToID("_PhaseOffset");

        public static VaelMoraToxicGroundMistController BuildForSurface(
            Transform parent,
            Func<float, float, float> groundHeightSampler,
            Func<Vector3?> anchorPosProvider = null,
            Func<bool> visibilityProvider = null)
        {
            if (parent == null) return null;
            var existing = parent.GetComponentInChildren<VaelMoraToxicGroundMistController>(true);
            if (existing != null) return existing;

            var go = new GameObject("VaelMora_ToxicGroundMist_FeetToShin");
            go.transform.SetParent(parent, false);
            var ctrl = go.AddComponent<VaelMoraToxicGroundMistController>();
            ctrl.Initialize(groundHeightSampler, anchorPosProvider, visibilityProvider);
            return ctrl;
        }

        private void Initialize(
            Func<float, float, float> groundHeightSampler,
            Func<Vector3?> anchorPosProvider,
            Func<bool> visibilityProvider)
        {
            _groundHeightSampler = groundHeightSampler;
            _anchorPosProvider = anchorPosProvider;
            _visibilityProvider = visibilityProvider;

            bool lowSpec = PerformanceProfile.IsLowSpec;
            _gridRes = lowSpec ? 16 : 24;

            Shader sh = Resources.Load<Shader>(ShaderResourcePath)
                        ?? Shader.Find(ShaderName)
                        ?? Resources.Load<Shader>("Shaders/Environment/PD_CavernVolumetricMist")
                        ?? Shader.Find("Sprites/Default");

            // 1) Nível dos Pés (+0,07 m) — Névoa verde tóxica mais densa abraçando as botas
            AddMistTier(sh, "ToxicMist_FeetDense_01", heightOffset: 0.07f,
                core: new Color(0.14f, 0.78f, 0.36f, 0.70f),
                edge: new Color(0.08f, 0.46f, 0.24f, 0.34f),
                noiseScale: 0.20f,
                drift: new Vector4(0.075f, 0.045f, -0.055f, 0.070f),
                warp: 0.36f, density: 0.88f, softDepth: 0.45f, phase: 3.1f, queueOffset: 0);

            // 2) Nível do Tornozelo (+0,16 m) — Segunda lâmina densa contra-rotativa para volume real 3D
            if (!lowSpec)
            {
                AddMistTier(sh, "ToxicMist_AnkleDense_02", heightOffset: 0.16f,
                    core: new Color(0.20f, 0.86f, 0.44f, 0.50f),
                    edge: new Color(0.12f, 0.54f, 0.30f, 0.22f),
                    noiseScale: 0.25f,
                    drift: new Vector4(-0.062f, 0.052f, 0.048f, -0.065f),
                    warp: 0.32f, density: 0.68f, softDepth: 0.55f, phase: 17.4f, queueOffset: 1);
            }

            // 3) Nível da Canela Baixa (+0,29 m) — Bem mais clarinha, translúcida e arejada
            AddMistTier(sh, "ToxicMist_ShinLight_03", heightOffset: 0.29f,
                core: new Color(0.42f, 0.96f, 0.58f, 0.30f),
                edge: new Color(0.26f, 0.72f, 0.44f, 0.12f),
                noiseScale: 0.17f,
                drift: new Vector4(0.050f, -0.038f, -0.042f, 0.055f),
                warp: 0.28f, density: 0.44f, softDepth: 0.70f, phase: 34.7f, queueOffset: 2);

            // 4) Topo da Canela (+0,42 m) — Véu sutil verde-pálido que se dissolve abaixo do joelho
            if (!lowSpec)
            {
                AddMistTier(sh, "ToxicMist_ShinWisp_04", heightOffset: 0.42f,
                    core: new Color(0.58f, 0.98f, 0.70f, 0.18f),
                    edge: new Color(0.36f, 0.80f, 0.54f, 0.06f),
                    noiseScale: 0.14f,
                    drift: new Vector4(-0.045f, -0.030f, 0.035f, 0.040f),
                    warp: 0.24f, density: 0.28f, softDepth: 0.85f, phase: 58.2f, queueOffset: 3);
            }

            BuildLowToxicSporeWisps(lowSpec);
            ConformToCenter(new Vector2(VaelMoraLayout.PlayerSpawn.X, VaelMoraLayout.PlayerSpawn.Z));
        }

        private void AddMistTier(
            Shader sh,
            string layerName,
            float heightOffset,
            Color core,
            Color edge,
            float noiseScale,
            Vector4 drift,
            float warp,
            float density,
            float softDepth,
            float phase,
            int queueOffset)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(transform, false);

            int side = _gridRes + 1;
            int vCount = side * side;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];
            var tris = new int[_gridRes * _gridRes * 6];

            int t = 0;
            for (int z = 0; z <= _gridRes; z++)
            {
                float vz = z / (float)_gridRes;
                for (int x = 0; x <= _gridRes; x++)
                {
                    float vx = x / (float)_gridRes;
                    int idx = z * side + x;
                    uvs[idx] = new Vector2(vx, vz);
                    cols[idx] = Color.white;
                    if (x < _gridRes && z < _gridRes)
                    {
                        tris[t++] = idx;
                        tris[t++] = idx + side;
                        tris[t++] = idx + 1;
                        tris[t++] = idx + 1;
                        tris[t++] = idx + side;
                        tris[t++] = idx + side + 1;
                    }
                }
            }

            var mesh = new Mesh { name = layerName + "_Mesh" };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;

            var mat = new Material(sh) { name = "Mat_" + layerName, renderQueue = 3018 + queueOffset };
            if (mat.HasProperty(PropCoreColor)) mat.SetColor(PropCoreColor, core);
            if (mat.HasProperty(PropEdgeColor)) mat.SetColor(PropEdgeColor, edge);
            if (mat.HasProperty(PropNoiseScale)) mat.SetFloat(PropNoiseScale, noiseScale);
            if (mat.HasProperty(PropDriftSpeed)) mat.SetVector(PropDriftSpeed, drift);
            if (mat.HasProperty(PropWarpStrength)) mat.SetFloat(PropWarpStrength, warp);
            if (mat.HasProperty(PropDensity)) mat.SetFloat(PropDensity, density);
            if (mat.HasProperty(PropSoftDepth)) mat.SetFloat(PropSoftDepth, softDepth);
            if (mat.HasProperty(PropGlobalFade)) mat.SetFloat(PropGlobalFade, 1f);
            if (mat.HasProperty(PropPhaseOffset)) mat.SetFloat(PropPhaseOffset, phase);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            _tiers.Add(new MistTier
            {
                Mesh = mesh,
                Material = mat,
                Renderer = mr,
                Vertices = verts,
                Colors = cols,
                HeightOffset = heightOffset
            });
        }

        private void BuildLowToxicSporeWisps(bool lowSpec)
        {
            var go = new GameObject("ToxicMist_GroundSpores");
            go.transform.SetParent(transform, false);
            _lowSpores = go.AddComponent<ParticleSystem>();
            _lowSpores.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _lowSpores.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.4f, 6.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.58f);
            main.maxParticles = lowSpec ? 28 : 64;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.32f, 0.96f, 0.56f, 0.52f),
                new Color(0.68f, 1.00f, 0.72f, 0.28f));

            var em = _lowSpores.emission;
            em.enabled = true;
            em.rateOverTime = lowSpec ? 6f : 14f;

            var sh = _lowSpores.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(26f, 0.36f, 26f);

            var vel = _lowSpores.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.28f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(0.01f, 0.08f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.32f);

            var col = _lowSpores.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.28f), new GradientAlphaKey(0.8f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            Shader psh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            _sporeMat = new Material(psh) { name = "Mat_PD_ToxicGroundSpores", renderQueue = 3025 };
            var dotTex = CreateSoftGlowTex();
            if (_sporeMat.HasProperty("_BaseMap")) _sporeMat.SetTexture("_BaseMap", dotTex);
            if (_sporeMat.HasProperty("_MainTex")) _sporeMat.SetTexture("_MainTex", dotTex);
            if (_sporeMat.HasProperty("_BaseColor")) _sporeMat.SetColor("_BaseColor", new Color(0.75f, 1.00f, 0.82f, 1f));
            if (_sporeMat.HasProperty("_Surface")) _sporeMat.SetFloat("_Surface", 1f);
            if (_sporeMat.HasProperty("_SrcBlend")) _sporeMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (_sporeMat.HasProperty("_DstBlend")) _sporeMat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (_sporeMat.HasProperty("_ZWrite")) _sporeMat.SetFloat("_ZWrite", 0f);
            if (_sporeMat.HasProperty("_Blend")) _sporeMat.SetFloat("_Blend", 2f);
            _sporeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            rend.sharedMaterial = _sporeMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            _lowSpores.Play();
        }

        private static Texture2D _softDotTex;
        private static Texture2D CreateSoftGlowTex()
        {
            if (_softDotTex != null) return _softDotTex;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            _softDotTex = tex;
            return tex;
        }

        private void LateUpdate()
        {
            bool visible = _visibilityProvider == null || _visibilityProvider();
            float targetFade = visible ? 1f : 0f;
            _currentVisibility = Mathf.MoveTowards(_currentVisibility, targetFade, Time.unscaledDeltaTime * 2.5f);

            bool active = _currentVisibility > 0.005f;
            for (int i = 0; i < _tiers.Count; i++)
            {
                var tier = _tiers[i];
                if (tier.Renderer != null && tier.Renderer.enabled != active)
                    tier.Renderer.enabled = active;
                if (active && tier.Material != null && tier.Material.HasProperty(PropGlobalFade))
                    tier.Material.SetFloat(PropGlobalFade, _currentVisibility);
            }
            if (_lowSpores != null)
            {
                var em = _lowSpores.emission;
                if (em.enabled != active) em.enabled = active;
            }
            if (!active) return;

            Vector3? anchor = _anchorPosProvider != null ? _anchorPosProvider() : null;
            if (!anchor.HasValue)
            {
                var cam = Camera.main;
                if (cam != null)
                    anchor = cam.transform.position + cam.transform.forward * 8f;
            }
            if (!anchor.HasValue) return;

            float sx = Mathf.Round(anchor.Value.x / SnapStepMeters) * SnapStepMeters;
            float sz = Mathf.Round(anchor.Value.z / SnapStepMeters) * SnapStepMeters;
            if (float.IsNaN(_lastSnappedCenter.x)
                || Mathf.Abs(sx - _lastSnappedCenter.x) >= SnapStepMeters * 0.9f
                || Mathf.Abs(sz - _lastSnappedCenter.y) >= SnapStepMeters * 0.9f)
            {
                ConformToCenter(new Vector2(sx, sz));
            }
        }

        private void ConformToCenter(Vector2 centerXZ)
        {
            _lastSnappedCenter = centerXZ;
            int side = _gridRes + 1;
            float half = FieldSizeMeters * 0.5f;
            float step = FieldSizeMeters / _gridRes;

            for (int t = 0; t < _tiers.Count; t++)
            {
                var tier = _tiers[t];
                for (int z = 0; z <= _gridRes; z++)
                {
                    float wz = centerXZ.y - half + z * step;
                    for (int x = 0; x <= _gridRes; x++)
                    {
                        float wx = centerXZ.x - half + x * step;
                        float gy = _groundHeightSampler != null ? _groundHeightSampler(wx, wz) : 0f;
                        // Evita submersão dentro de abismos/ravinas fundas e desvanece sobre a água ácida (-0.70 m)
                        float clampedY = Mathf.Max(-0.68f, gy) + tier.HeightOffset;
                        int idx = z * side + x;
                        tier.Vertices[idx] = new Vector3(wx, clampedY, wz);
                        float dryMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.68f, 0.05f, gy));
                        tier.Colors[idx] = new Color(1f, 1f, 1f, dryMask);
                    }
                }
                tier.Mesh.vertices = tier.Vertices;
                tier.Mesh.colors = tier.Colors;
                tier.Mesh.RecalculateBounds();
            }

            if (_lowSpores != null)
            {
                float cy = _groundHeightSampler != null ? _groundHeightSampler(centerXZ.x, centerXZ.y) : 0f;
                _lowSpores.transform.position = new Vector3(centerXZ.x, Mathf.Max(-0.62f, cy) + 0.24f, centerXZ.y);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _tiers.Count; i++)
            {
                if (_tiers[i].Mesh != null) Destroy(_tiers[i].Mesh);
                if (_tiers[i].Material != null) Destroy(_tiers[i].Material);
            }
            _tiers.Clear();
            if (_sporeMat != null) Destroy(_sporeMat);
        }
    }
}
