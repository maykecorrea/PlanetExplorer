using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Estúdio 3D offscreen dedicado ao Sol Central (Sol Hélios-ANU) no Atlas Estelar / Radar Espacial:
    /// - RenderTexture transparente (`512×512` ARGB32 com MSAA 4x/2x) compartilhável entre o mapa compacto e o expandido.
    /// - Esfera procedural lisa de alta resolução (56×40) com shader triplanar vivo (`PD_RealisticSunSurface`),
    ///   granulação NASA SDO, manchas solares, convecção fervilhante, escurecimento físico de limbo e inclinação axial 3D.
    /// - Cromosfera interna e coroa externa 3D contra-rotativas (`PD_RealisticSunCorona`).
    /// - 4 arcos magnéticos de proeminência solar 3D reais (`LineRenderer` curvos ancorados na fotosfera, ocluídos pelo Z-buffer da esfera).
    /// - Sistema de partículas 3D de faíscas solares em erupção contínua ao redor do limbo.
    /// - Custo zero de GPU quando oculto (`SetStageVisible(false)` desliga câmera e palco).
    /// </summary>
    public sealed class SpaceStarMapSun3DStage : IDisposable
    {
        public const int StageTextureSize = 512;
        public const string SunCssUssResource = "UI/SpaceStarMapSun";

        private static readonly Vector3 StageOrigin = new Vector3(-2400f, -6000f, -2400f);

        private const float CameraDistance = 4.60f;
        private const float CameraFovDeg = 32f;
        private const float SunSphereScale = 1.28f; // malha tem raio 0.5 -> raio real 0.64m
        private const int ProminenceLoopCountConst = 4;
        private const int ProminenceSegments = 24;

        /// <summary>
        /// Razão exata entre o raio visual da esfera sólida do Sol e metade do lado do RenderTexture.
        /// Permite alinhar o diâmetro 3D ao raio em pixels (`sR`) no Atlas Estelar com margem ampla para coroa/arcos 3D.
        /// </summary>
        public static readonly float SunRadiusToHalfExtentRatio =
            (0.5f * SunSphereScale) / (CameraDistance * Mathf.Tan(CameraFovDeg * 0.5f * Mathf.Deg2Rad));

        private sealed class ProminenceArc
        {
            public LineRenderer Line;
            public Vector3 DirA;
            public Vector3 DirB;
            public Vector3 ApexDir;
            public float BaseApexHeight;
            public float PulseSpeed;
            public float Phase;
            public Vector3[] Points;
        }

        private GameObject _stageRoot;
        private Camera _stageCam;
        private RenderTexture _renderTex;
        private Mesh _smoothSunMesh;
        private Texture2D _softSparkTex;

        private Transform _axialTiltPivot;
        private Transform _sunCoreTransform;
        private Transform _innerCoronaTransform;
        private Transform _outerCoronaTransform;
        private ParticleSystem _eruptionParticles;

        private readonly List<Material> _ownedMaterials = new List<Material>(8);
        private readonly List<ProminenceArc> _prominences = new List<ProminenceArc>(ProminenceLoopCountConst);

        private bool _stageVisible;
        private bool _disposed;
        private bool _savedFogEnabled;
        private bool _fogOverridden;
        private float _lastTickTime = -1f;

        public RenderTexture StageTexture => _renderTex;
        public bool IsBuilt => _stageRoot != null && _sunCoreTransform != null && _renderTex != null;
        public bool IsStageVisible => _stageVisible;
        public int ProminenceLoopCount => _prominences.Count;
        public bool Has3DParticleSystem => _eruptionParticles != null;

        public void EnsureBuilt()
        {
            if (_disposed) return;
            EnsureRenderTexture();
            if (_stageRoot != null) return;
            BuildSolarStudioRig();
        }

        public void SetStageVisible(bool visible)
        {
            if (_disposed) return;
            _stageVisible = visible;
            if (visible) EnsureBuilt();
            if (_stageRoot != null) _stageRoot.SetActive(visible);
            if (_stageCam != null) _stageCam.enabled = visible;
            if (visible)
            {
                if (_eruptionParticles != null && !_eruptionParticles.isPlaying)
                    _eruptionParticles.Play(true);
                RenderSingleFrame();
            }
        }

        /// <summary>Avança a rotação 3D da fotosfera, contra-rotação das coroas e pulsação dos arcos magnéticos 3D.</summary>
        public void Tick(float dt, float unscaledTime)
        {
            if (_disposed || !_stageVisible) return;
            if (!IsBuilt) EnsureBuilt();
            if (_stageRoot == null) return;

            // Evita passo duplo no mesmo frame quando ambos os mapas (compacto + expandido) referenciam o mesmo estúdio
            if (_lastTickTime >= 0f && Mathf.Abs(unscaledTime - _lastTickTime) < 0.0001f)
                return;
            _lastTickTime = unscaledTime;

            float safeDt = Mathf.Clamp(dt, 0f, 0.05f);

            if (_sunCoreTransform != null)
                _sunCoreTransform.Rotate(Vector3.up, 11.5f * safeDt, Space.Self);

            if (_innerCoronaTransform != null)
                _innerCoronaTransform.Rotate(new Vector3(0.22f, -1f, 0.14f).normalized, 8.8f * safeDt, Space.Self);

            if (_outerCoronaTransform != null)
                _outerCoronaTransform.Rotate(new Vector3(-0.18f, 0.92f, -0.26f).normalized, 5.4f * safeDt, Space.Self);

            if (_axialTiltPivot != null)
            {
                float nutation = Mathf.Sin(unscaledTime * 0.42f) * 3.5f;
                _axialTiltPivot.localRotation = Quaternion.Euler(19f + nutation, 0f, -14f);
            }

            UpdateProminenceArcs(unscaledTime);
        }

        public void RenderSingleFrame()
        {
            if (_disposed || _stageCam == null || _renderTex == null) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            bool wasEnabled = _stageCam.enabled;
            bool ownedFog = BeginCameraFogSuppress();
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            _stageCam.enabled = true;
            try
            {
                _stageCam.Render();
            }
            finally
            {
                _stageCam.enabled = wasEnabled;
                if (ownedFog) EndCameraFogSuppress();
            }
        }

        private void EnsureRenderTexture()
        {
            if (_renderTex != null) return;
            int msaa = 1;
            var d4 = new RenderTextureDescriptor(StageTextureSize, StageTextureSize, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 };
            if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d4) == 4) msaa = 4;
            else
            {
                var d2 = new RenderTextureDescriptor(StageTextureSize, StageTextureSize, RenderTextureFormat.ARGB32, 24) { msaaSamples = 2 };
                if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d2) == 2) msaa = 2;
            }
            var desc = new RenderTextureDescriptor(StageTextureSize, StageTextureSize, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = msaa,
                useMipMap = false,
                autoGenerateMips = false
            };
            _renderTex = new RenderTexture(desc)
            {
                name = "SpaceStarMapSun3D_RT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _renderTex.Create();
        }

        private void BuildSolarStudioRig()
        {
            _stageRoot = new GameObject("SpaceStarMapSun3DStageRoot");
            _stageRoot.transform.position = StageOrigin;

            _axialTiltPivot = new GameObject("SolarAxisTiltPivot").transform;
            _axialTiltPivot.SetParent(_stageRoot.transform, false);
            _axialTiltPivot.localRotation = Quaternion.Euler(19f, 0f, -14f);

            var photosphereTex = Resources.Load<Texture2D>(SpaceFlightWorld3DController.SunPhotosphereTexResource);
            var turbulenceTex = Resources.Load<Texture2D>(SpaceFlightWorld3DController.SunTurbulenceTexResource) ?? photosphereTex;

            var surfaceShader = Resources.Load<Shader>(SpaceFlightWorld3DController.SunSurfaceShaderResource)
                             ?? Shader.Find("PlanetDiscover/Environment/RealisticSunSurface")
                             ?? Shader.Find("Universal Render Pipeline/Unlit")
                             ?? Shader.Find("Sprites/Default");
            var coronaShader = Resources.Load<Shader>(SpaceFlightWorld3DController.SunCoronaShaderResource)
                            ?? Shader.Find("PlanetDiscover/Environment/RealisticSunCorona");

            _smoothSunMesh = SpaceFlightWorld3DController.BuildSmoothStarSphereMesh("StarMapSun3DSmoothMesh", 56, 40);

            // 1. Esfera 3D da Fotosfera Solar Viva (calibrada para RenderTexture ARGB32 sem estourar manchas solares)
            var sunGo = new GameObject("StarMapSunPhotosphere3D");
            sunGo.transform.SetParent(_axialTiltPivot, false);
            sunGo.transform.localPosition = Vector3.zero;
            sunGo.transform.localScale = Vector3.one * SunSphereScale;
            sunGo.AddComponent<MeshFilter>().sharedMesh = _smoothSunMesh;
            var sunMr = sunGo.AddComponent<MeshRenderer>();
            sunMr.shadowCastingMode = ShadowCastingMode.Off;
            sunMr.receiveShadows = false;

            var surfaceMat = new Material(surfaceShader) { name = "Mat_StarMapSun3D_Photosphere" };
            _ownedMaterials.Add(surfaceMat);
            if (photosphereTex != null)
            {
                if (surfaceMat.HasProperty("_PhotosphereMap")) surfaceMat.SetTexture("_PhotosphereMap", photosphereTex);
                if (surfaceMat.HasProperty("_BaseMap")) surfaceMat.SetTexture("_BaseMap", photosphereTex);
                if (surfaceMat.HasProperty("_MainTex")) surfaceMat.SetTexture("_MainTex", photosphereTex);
            }
            if (turbulenceTex != null && surfaceMat.HasProperty("_TurbulenceMap"))
                surfaceMat.SetTexture("_TurbulenceMap", turbulenceTex);

            // Cores LDR ricas em contraste: manchas solares vulcânicas -> plasma laranja fundido -> filamentos branco-ouro
            if (surfaceMat.HasProperty("_SunspotColor")) surfaceMat.SetColor("_SunspotColor", new Color(0.22f, 0.024f, 0.004f, 1f));
            if (surfaceMat.HasProperty("_PlasmaMidColor")) surfaceMat.SetColor("_PlasmaMidColor", new Color(1.00f, 0.37f, 0.03f, 1f));
            if (surfaceMat.HasProperty("_FlareHotColor")) surfaceMat.SetColor("_FlareHotColor", new Color(1.00f, 0.94f, 0.62f, 1f));
            if (surfaceMat.HasProperty("_LimbRimColor")) surfaceMat.SetColor("_LimbRimColor", new Color(1.00f, 0.68f, 0.16f, 1f));
            if (surfaceMat.HasProperty("_Tiling")) surfaceMat.SetFloat("_Tiling", 1.95f);
            if (surfaceMat.HasProperty("_FlowSpeed")) surfaceMat.SetFloat("_FlowSpeed", 0.058f);
            if (surfaceMat.HasProperty("_WarpStrength")) surfaceMat.SetFloat("_WarpStrength", 0.17f);
            if (surfaceMat.HasProperty("_SwellAmp")) surfaceMat.SetFloat("_SwellAmp", 0.011f);
            if (surfaceMat.HasProperty("_LimbDarkening")) surfaceMat.SetFloat("_LimbDarkening", 0.64f);
            if (surfaceMat.HasProperty("_EmissionIntensity")) surfaceMat.SetFloat("_EmissionIntensity", 1.12f);
            if (surfaceMat.HasProperty("_BaseColor")) surfaceMat.SetColor("_BaseColor", new Color(1.00f, 0.62f, 0.14f, 1f));
            sunMr.sharedMaterial = surfaceMat;
            _sunCoreTransform = sunGo.transform;

            // 2. Cromosfera 3D Interna Volumétrica (contra-rotativa, abraça o limbo esférico)
            _innerCoronaTransform = BuildCoronaShell(
                "StarMapSunChromosphere3D",
                sunGo.transform,
                scale: 1.105f,
                coronaShader,
                turbulenceTex,
                innerCol: new Color(2.40f, 1.24f, 0.22f, 1f),
                outerCol: new Color(1.65f, 0.42f, 0.04f, 1f),
                tiling: 2.50f,
                flowSpeed: 0.11f,
                edgeFalloff: 3.3f,
                rimPeak: 1.55f,
                intensity: 1.05f,
                alpha: 0.86f);

            // 3. Coroa 3D Externa Fluida (contra-rotação oposta)
            _outerCoronaTransform = BuildCoronaShell(
                "StarMapSunCoronaOuter3D",
                sunGo.transform,
                scale: 1.32f,
                coronaShader,
                turbulenceTex,
                innerCol: new Color(1.85f, 0.78f, 0.12f, 1f),
                outerCol: new Color(1.20f, 0.24f, 0.02f, 1f),
                tiling: 1.85f,
                flowSpeed: -0.075f,
                edgeFalloff: 4.4f,
                rimPeak: 1.85f,
                intensity: 0.85f,
                alpha: 0.58f);

            // 4. 4 Arcos Magnéticos de Proeminência Solar 3D (giram junto com a fotosfera e passam atrás/frente do Sol)
            BuildProminenceLoops(sunGo.transform);

            // 5. Partículas 3D de Erupções & Faíscas Solares na superfície
            _eruptionParticles = Build3DEruptionParticles(sunGo.transform);

            // 6. Câmera Ortogonal/Estreita dedicada com alpha transparente (0,0,0,0)
            var camGo = new GameObject("SpaceStarMapSun3DCamera");
            camGo.transform.SetParent(_stageRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -CameraDistance);
            camGo.transform.LookAt(_stageRoot.transform.position, Vector3.up);

            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _stageCam.fieldOfView = CameraFovDeg;
            _stageCam.nearClipPlane = 0.2f;
            _stageCam.farClipPlane = 18f;
            _stageCam.targetTexture = _renderTex;
            _stageCam.allowHDR = false;
            _stageCam.allowMSAA = _renderTex != null && _renderTex.antiAliasing > 1;
            var camData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderShadows = false;
            camData.renderPostProcessing = false;
            Ui3DStageIsolation.IsolateCamera(_stageCam);
            _stageCam.enabled = false;

            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            _stageRoot.SetActive(false);
        }

        private Transform BuildCoronaShell(
            string name,
            Transform parent,
            float scale,
            Shader coronaShader,
            Texture2D noiseTex,
            Color innerCol,
            Color outerCol,
            float tiling,
            float flowSpeed,
            float edgeFalloff,
            float rimPeak,
            float intensity,
            float alpha)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = _smoothSunMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (coronaShader != null)
            {
                var mat = new Material(coronaShader) { name = "Mat_" + name };
                _ownedMaterials.Add(mat);
                if (noiseTex != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
                if (mat.HasProperty("_InnerColor")) mat.SetColor("_InnerColor", innerCol);
                if (mat.HasProperty("_OuterColor")) mat.SetColor("_OuterColor", outerCol);
                if (mat.HasProperty("_Tiling")) mat.SetFloat("_Tiling", tiling);
                if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", flowSpeed);
                if (mat.HasProperty("_EdgeFalloff")) mat.SetFloat("_EdgeFalloff", edgeFalloff);
                if (mat.HasProperty("_RimPeak")) mat.SetFloat("_RimPeak", rimPeak);
                if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
                if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
                mr.sharedMaterial = mat;
            }
            return go.transform;
        }

        private void BuildProminenceLoops(Transform sunParent)
        {
            _prominences.Clear();
            var lineShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                          ?? Shader.Find("Sprites/Default")
                          ?? Shader.Find("Universal Render Pipeline/Unlit");

            var lineMat = new Material(lineShader) { name = "Mat_StarMapSun3D_ProminenceLoop" };
            _ownedMaterials.Add(lineMat);
            if (lineMat.HasProperty("_Surface")) lineMat.SetFloat("_Surface", 1f);
            if (lineMat.HasProperty("_Blend")) lineMat.SetFloat("_Blend", 0f); // Alpha blend para compor limpo no RT
            if (lineMat.HasProperty("_BaseColor")) lineMat.SetColor("_BaseColor", Color.white);
            if (lineMat.HasProperty("_Color")) lineMat.SetColor("_Color", Color.white);
            lineMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            lineMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            lineMat.SetInt("_ZWrite", 0);
            lineMat.renderQueue = (int)RenderQueue.Transparent + 12;

            // 4 proeminências distribuídas em longitudes e latitudes distintas para aparecerem no limbo durante toda a rotação
            float[] lonDegs = { 18f, 108f, 202f, 294f };
            float[] latDegs = { 22f, -18f, 15f, -26f };
            float[] spansDeg = { 32f, 28f, 36f, 30f };
            float[] apexH = { 0.175f, 0.145f, 0.195f, 0.155f };
            float[] speeds = { 1.45f, 1.90f, 1.25f, 1.72f };

            var widthCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.18f),
                new Keyframe(0.22f, 0.92f),
                new Keyframe(0.50f, 1.00f),
                new Keyframe(0.78f, 0.92f),
                new Keyframe(1.00f, 0.18f));

            var colorGrad = new Gradient();
            colorGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.95f, 0.62f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.62f, 0.14f), 0.30f),
                    new GradientColorKey(new Color(1.00f, 0.42f, 0.06f), 0.50f),
                    new GradientColorKey(new Color(1.00f, 0.62f, 0.14f), 0.70f),
                    new GradientColorKey(new Color(1.00f, 0.95f, 0.62f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.15f, 0.00f),
                    new GradientAlphaKey(0.86f, 0.24f),
                    new GradientAlphaKey(0.94f, 0.50f),
                    new GradientAlphaKey(0.86f, 0.76f),
                    new GradientAlphaKey(0.15f, 1.00f)
                });

            for (int i = 0; i < ProminenceLoopCountConst; i++)
            {
                var go = new GameObject($"StarMapSunProminence3D_{i}");
                go.transform.SetParent(sunParent, false);
                go.transform.localPosition = Vector3.zero;

                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = false;
                lr.positionCount = ProminenceSegments;
                lr.widthMultiplier = 0.026f;
                lr.widthCurve = widthCurve;
                lr.colorGradient = colorGrad;
                lr.numCapVertices = 4;
                lr.numCornerVertices = 2;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = lineMat;

                float lonA = (lonDegs[i] - spansDeg[i] * 0.5f) * Mathf.Deg2Rad;
                float lonB = (lonDegs[i] + spansDeg[i] * 0.5f) * Mathf.Deg2Rad;
                float latA = (latDegs[i] - 6f) * Mathf.Deg2Rad;
                float latB = (latDegs[i] + 7f) * Mathf.Deg2Rad;

                Vector3 dA = SphereDir(lonA, latA);
                Vector3 dB = SphereDir(lonB, latB);
                Vector3 apex = (dA + dB).normalized;

                var arc = new ProminenceArc
                {
                    Line = lr,
                    DirA = dA,
                    DirB = dB,
                    ApexDir = apex,
                    BaseApexHeight = apexH[i],
                    PulseSpeed = speeds[i],
                    Phase = i * 1.67f,
                    Points = new Vector3[ProminenceSegments]
                };
                _prominences.Add(arc);
            }

            UpdateProminenceArcs(0f);
        }

        private void UpdateProminenceArcs(float t)
        {
            const float anchorRadius = 0.486f; // ligeiramente dentro da fotosfera (r=0.5) para ancoragem perfeita
            for (int i = 0; i < _prominences.Count; i++)
            {
                var a = _prominences[i];
                if (a.Line == null) continue;
                float sway = Mathf.Sin(t * a.PulseSpeed + a.Phase);
                float h = a.BaseApexHeight * (0.86f + 0.24f * sway);
                Vector3 p0 = a.DirA * anchorRadius;
                Vector3 p2 = a.DirB * anchorRadius;
                Vector3 sideAxis = Vector3.Cross(a.ApexDir, a.DirB - a.DirA).normalized;
                Vector3 p1 = a.ApexDir * (0.5f + h * 1.85f) + sideAxis * (Mathf.Cos(t * (a.PulseSpeed * 0.8f) + a.Phase) * 0.045f);

                for (int s = 0; s < ProminenceSegments; s++)
                {
                    float u = s / (float)(ProminenceSegments - 1);
                    float inv = 1f - u;
                    a.Points[s] = inv * inv * p0 + 2f * inv * u * p1 + u * u * p2;
                }
                a.Line.SetPositions(a.Points);
            }
        }

        private ParticleSystem Build3DEruptionParticles(Transform sunParent)
        {
            var go = new GameObject("StarMapSun3DSparks");
            go.transform.SetParent(sunParent, false);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.056f);
            main.maxParticles = 72;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.95f, 0.68f, 0.95f),
                new Color(1.00f, 0.56f, 0.12f, 0.92f));

            var em = ps.emission;
            em.rateOverTime = 24f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.515f;
            shape.radiusThickness = 0.08f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.055f;
            noise.frequency = 1.9f;
            noise.scrollSpeed = 0.65f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.24f, 1.0f),
                new Keyframe(1f, 0.0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.98f, 0.78f), 0.0f),
                    new GradientColorKey(new Color(1.00f, 0.64f, 0.14f), 0.45f),
                    new GradientColorKey(new Color(0.92f, 0.24f, 0.04f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.95f, 0.18f),
                    new GradientAlphaKey(0.70f, 0.65f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            col.color = grad;

            _softSparkTex = CreateSoftSparkTexture();
            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                var pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                           ?? Shader.Find("Sprites/Default");
                var pMat = new Material(pShader) { name = "Mat_StarMapSun3D_Spark" };
                _ownedMaterials.Add(pMat);
                pMat.mainTexture = _softSparkTex;
                if (pMat.HasProperty("_BaseMap")) pMat.SetTexture("_BaseMap", _softSparkTex);
                if (pMat.HasProperty("_BaseColor")) pMat.SetColor("_BaseColor", Color.white);
                if (pMat.HasProperty("_Color")) pMat.SetColor("_Color", Color.white);
                if (pMat.HasProperty("_Surface")) pMat.SetFloat("_Surface", 1f);
                if (pMat.HasProperty("_Blend")) pMat.SetFloat("_Blend", 0f);
                pMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                pMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                pMat.SetInt("_ZWrite", 0);
                pMat.renderQueue = (int)RenderQueue.Transparent + 16;
                pr.sharedMaterial = pMat;
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }

            return ps;
        }

        private static Vector3 SphereDir(float lonRad, float latRad)
        {
            float cLat = Mathf.Cos(latRad);
            return new Vector3(cLat * Mathf.Cos(lonRad), Mathf.Sin(latRad), cLat * Mathf.Sin(lonRad));
        }

        private static Texture2D CreateSoftSparkTexture()
        {
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, mipChain: false)
            {
                name = "StarMapSun3DSparkTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[S * S];
            float half = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - half) / half;
                    float r2 = dx * dx + dy * dy;
                    if (r2 >= 1f)
                    {
                        px[y * S + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }
                    float core = Mathf.Exp(-r2 * 14f);
                    float halo = Mathf.Exp(-r2 * 3.8f) * (1f - r2);
                    float a = Mathf.Clamp01(core * 0.95f + halo * 0.55f);
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private bool BeginCameraFogSuppress()
        {
            if (_fogOverridden) return false;
            _fogOverridden = true;
            _savedFogEnabled = RenderSettings.fog;
            RenderSettings.fog = false;
            return true;
        }

        private void EndCameraFogSuppress()
        {
            if (!_fogOverridden) return;
            _fogOverridden = false;
            RenderSettings.fog = _savedFogEnabled;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam)
            {
                Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
                BeginCameraFogSuppress();
            }
            else
            {
                Ui3DStageIsolation.ExcludeStageLayerFromWorldCamera(cam, _stageCam);
            }
        }

        private void OnEndCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam) EndCameraFogSuppress();
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _stageVisible = false;

            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            EndCameraFogSuppress();

            _prominences.Clear();

            for (int i = 0; i < _ownedMaterials.Count; i++)
                SafeDestroy(_ownedMaterials[i]);
            _ownedMaterials.Clear();

            SafeDestroy(_softSparkTex);
            _softSparkTex = null;

            SafeDestroy(_smoothSunMesh);
            _smoothSunMesh = null;

            SafeDestroy(_stageRoot);
            _stageRoot = null;
            _stageCam = null;
            _axialTiltPivot = null;
            _sunCoreTransform = null;
            _innerCoronaTransform = null;
            _outerCoronaTransform = null;
            _eruptionParticles = null;

            if (_renderTex != null)
            {
                _renderTex.Release();
                SafeDestroy(_renderTex);
                _renderTex = null;
            }
        }
    }
}
