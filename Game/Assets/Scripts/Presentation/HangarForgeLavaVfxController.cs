using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador VFX AAA da Forja de Lava Fundida do Hangar Espacial 360° (<c>Hangar_ForgeMoltenMetal</c>):
    /// - Substitui o material estático da coluna e cadinho de lava por <c>PlanetDiscover/VFX/HangarMoltenLava</c>
    ///   com escoamento vertical animado, ondulação física no vértice, crosta de basalto rachada com normal map,
    ///   bolhas incandescentes em ebulição, colar de impacto borbulhante e rampa térmica blackbody HDR.
    /// - Orquestra 8 camadas coordenadas de partículas e óptica GPU sem nenhum quadrado opaco:
    ///   1) <c>VFX_ForgeSmokePlume</c>: fumaça volumétrica 4×4 densa subindo do cadinho, iluminada por baixo
    ///      pelo brilho laranja da lava e esfriando para fuligem vulcânica escura no alto;
    ///   2) <c>VFX_ForgeHotWispSmoke</c>: filetes quentes de fumaça/vapor desprendendo da cascata e do bico;
    ///   3) <c>VFX_ForgeNozzleDrips</c>: pingos de fogo pesados escorrendo do bico superior até o cadinho;
    ///   4) <c>VFX_ForgeSplashDroplets</c>: pingos de fogo balísticos saltando em arcos parabólicos do impacto;
    ///   5) <c>VFX_ForgeSplashCrowns</c>: coroas líquidas de respingo incandescente na colisão da lava;
    ///   6) <c>VFX_ForgeEmberSparks</c>: faíscas metálicas velozes (folha 2×2) com gravidade e cintilação;
    ///   7) <c>VFX_ForgeFloatingCinders</c>: brasas incandescentes flutuando lentamente até a abóbada do Hangar;
    ///   8) <c>VFX_ForgeFlameLicks</c> (línguas de fogo 4×4 lambendo o cadinho) + <c>VFX_ForgeHeatHaze</c>
    ///      (véu cilíndrico de distorção térmica ascendente em volta do fluxo de lava).
    /// - Modula as luzes dinâmicas da forja com flicker multi-harmônico + clarões sincronizados aos respingos
    ///   e reproduz loop de áudio 3D espacial da fornalha fundida (<c>sfx_hangar_forge_lava_loop</c>).
    /// </summary>
    public sealed class HangarForgeLavaVfxController : MonoBehaviour
    {
        public const string LavaShaderResourcePath = "Shaders/VFX/VFX_HangarMoltenLava";
        public const string LavaShaderName = "PlanetDiscover/VFX/HangarMoltenLava";
        public const string SmokeShaderResourcePath = "Shaders/VFX/VFX_HangarForgeSmoke";
        public const string SmokeShaderName = "PlanetDiscover/VFX/HangarForgeSmoke";
        public const string FireParticleShaderResourcePath = "Shaders/VFX/VFX_HangarForgeFireParticle";
        public const string FireParticleShaderName = "PlanetDiscover/VFX/HangarForgeFireParticle";
        public const string HeatHazeShaderResourcePath = "Shaders/VFX/VFX_HangarHeatHaze";
        public const string HeatHazeShaderName = "PlanetDiscover/VFX/HangarHeatHaze";

        public const string LavaCrustAlbedoPath = "Textures/Hangar/ForgeVfx/hangar_lava_crust_albedo";
        public const string LavaCrustNormalPath = "Textures/Hangar/ForgeVfx/hangar_lava_crust_normal";
        public const string LavaHeatFlowPath = "Textures/Hangar/ForgeVfx/hangar_lava_heat_flow";
        public const string MoltenDropletTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_molten_droplet";
        public const string SplashCrownTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_splash_crown";
        public const string EmberSparkSheetTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_ember_spark_sheet";
        public const string FlameLickSheetTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_flame_lick_4x4";
        public const string SmokeSheetTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_smoke_4x4";
        public const string HeatHazeNormalTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_heat_haze_normal";
        public const string LavaLoopAudioPath = "Audio/SFX/world/sfx_hangar_forge_lava_loop";

        // Coordenadas calibradas na malha real Hangar_ForgeMoltenMetal de hangar_360_interior.fbx
        public static readonly Vector3 DefaultForgeBaseWorldPos = new Vector3(8.94f, 0.0f, -0.88f);
        public const float DefaultPoolSurfaceY = 1.02f;
        public const float DefaultPoolRadius = 1.15f;
        public const float DefaultSpoutTopY = 4.40f;

        public bool IsBuilt { get; private set; }
        public GameObject VfxRoot => _vfxRoot;
        public Material LavaSurfaceMaterial => _lavaMaterial;
        public int ActiveParticleSystemCount => _particleSystems.Count;

        private GameObject _vfxRoot;
        private Light _primaryGlowLight;
        private Light _upperFillLight;
        private Light _crucibleRimLight;
        private float _primaryBaseIntensity = 18.0f;
        private float _upperBaseIntensity = 9.0f;
        private float _rimBaseIntensity = 11.5f;

        private Vector2 _forgeCenterXZ = new Vector2(DefaultForgeBaseWorldPos.x, DefaultForgeBaseWorldPos.z);
        private float _poolSurfaceY = DefaultPoolSurfaceY;
        private float _poolRadius = DefaultPoolRadius;
        private float _spoutTopY = DefaultSpoutTopY;

        private Material _lavaMaterial;
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private readonly List<ParticleSystem> _particleSystems = new List<ParticleSystem>();

        private ParticleSystem _splashDropletsPs;
        private ParticleSystem _splashCrownsPs;
        private ParticleSystem _emberSparksPs;
        private AudioSource _lavaAudioSource;

        private float _nextSplashBurstTime = 1.1f;
        private float _splashFlareEnergy;
        private float _audioVolumeRefreshTimer;
        private System.Random _rng;

        /// <summary>
        /// Monta todo o sistema AAA de lava fundida, fumaça volumétrica, pingos de fogo, respingos,
        /// chamas, distorção de calor, flicker de luz e som 3D espacial na Forja do Hangar 360°.
        /// </summary>
        public void Initialize(GameObject roomRoot, Transform vfxParent, Light primaryGlowLight, Light upperFillLight)
        {
            if (IsBuilt) return;
            IsBuilt = true;
            _rng = new System.Random(20261216);

            _primaryGlowLight = primaryGlowLight;
            _upperFillLight = upperFillLight;
            if (_primaryGlowLight != null) _primaryBaseIntensity = _primaryGlowLight.intensity;
            if (_upperFillLight != null) _upperBaseIntensity = _upperFillLight.intensity;

            Renderer moltenRenderer = FindMoltenMetalRenderer(roomRoot);
            CalibrateGeometryFromRenderer(moltenRenderer);

            _vfxRoot = new GameObject("VFX_HangarMoltenForgeRoot");
            if (vfxParent != null)
                _vfxRoot.transform.SetParent(vfxParent, false);
            _vfxRoot.transform.position = new Vector3(_forgeCenterXZ.x, 0f, _forgeCenterXZ.y);

            ApplyAnimatedLavaSurfaceShader(moltenRenderer);
            BuildCrucibleRimLight();
            BuildSmokePlumeLayers();
            BuildMoltenFireDropletLayers();
            BuildSplashCrownLayer();
            BuildEmberSparkAndCinderLayers();
            BuildFlameLickLayer();
            BuildHeatHazeVeil();
            BuildSpatialLavaAudio();

            _nextSplashBurstTime = 0.85f;
        }

        private void Update()
        {
            if (!IsBuilt || !Application.isPlaying) return;

            float dt = Time.deltaTime;
            float t = Time.time;

            // Pulso periódico de respingo / bolha explodindo no cadinho de lava
            _nextSplashBurstTime -= dt;
            if (_nextSplashBurstTime <= 0f)
            {
                TriggerVolcanicSplashPulse();
                _nextSplashBurstTime = 1.15f + (float)_rng.NextDouble() * 1.45f;
            }

            if (_splashFlareEnergy > 0.001f)
                _splashFlareEnergy = Mathf.MoveTowards(_splashFlareEnergy, 0f, dt * 2.6f);

            // Flicker multi-harmônico realista + clarão quente quando salta um pingo/respingo de fogo
            float slowBreath = Mathf.Sin(t * 2.85f) * 0.45f;
            float midChurn = Mathf.Sin(t * 6.90f + 0.7f) * 0.35f;
            float crispSpark = Mathf.Sin(t * 16.4f + 1.9f) * 0.20f;
            float wave = slowBreath + midChurn + crispSpark;
            float flare = _splashFlareEnergy;

            if (_primaryGlowLight != null)
            {
                _primaryGlowLight.intensity = Mathf.Max(4f, _primaryBaseIntensity + wave * 2.6f + flare * 5.8f);
                _primaryGlowLight.color = Color.Lerp(
                    new Color(1.00f, 0.44f, 0.10f),
                    new Color(1.00f, 0.66f, 0.24f),
                    Mathf.Clamp01(0.35f + wave * 0.20f + flare * 0.65f));
            }

            if (_upperFillLight != null)
            {
                _upperFillLight.intensity = Mathf.Max(2f, _upperBaseIntensity + wave * 1.4f + flare * 3.0f);
            }

            if (_crucibleRimLight != null)
            {
                _crucibleRimLight.intensity = Mathf.Max(3f, _rimBaseIntensity + wave * 2.1f + flare * 6.5f);
            }

            // Sincroniza volume do áudio espacial 3D da lava com o controle SFX do jogador
            if (_lavaAudioSource != null)
            {
                _audioVolumeRefreshTimer -= dt;
                if (_audioVolumeRefreshTimer <= 0f)
                {
                    _audioVolumeRefreshTimer = 0.25f;
                    _lavaAudioSource.volume = 0.42f * GameSettingsManager.SfxVolume;
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_runtimeMaterials[i]);
                else DestroyImmediate(_runtimeMaterials[i]);
            }
            _runtimeMaterials.Clear();

            for (int i = 0; i < _runtimeMeshes.Count; i++)
            {
                if (_runtimeMeshes[i] == null) continue;
                if (Application.isPlaying) Destroy(_runtimeMeshes[i]);
                else DestroyImmediate(_runtimeMeshes[i]);
            }
            _runtimeMeshes.Clear();
            _particleSystems.Clear();
            _lavaMaterial = null;
        }

        private void TriggerVolcanicSplashPulse()
        {
            if (_rng == null) _rng = new System.Random(20261216);
            if (_splashDropletsPs != null)
                _splashDropletsPs.Emit(_rng.Next(5, 11));
            if (_splashCrownsPs != null)
                _splashCrownsPs.Emit(_rng.Next(2, 4));
            if (_emberSparksPs != null)
                _emberSparksPs.Emit(_rng.Next(8, 16));
            _splashFlareEnergy = Mathf.Clamp01(_splashFlareEnergy + 0.85f);
        }

        // =========================================================================
        // 1. CALIBRAÇÃO DA MALHA DE LAVA + SHADER URP ANIMADO AAA
        // =========================================================================
        private static Renderer FindMoltenMetalRenderer(GameObject roomRoot)
        {
            if (roomRoot == null) return null;
            Renderer fallbackByMat = null;
            foreach (var r in roomRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r.gameObject.name.IndexOf("ForgeMoltenMetal", StringComparison.OrdinalIgnoreCase) >= 0)
                    return r;

                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name.IndexOf("ForgeMolten", StringComparison.OrdinalIgnoreCase) >= 0)
                        fallbackByMat = r;
                }
            }
            return fallbackByMat;
        }

        private void CalibrateGeometryFromRenderer(Renderer moltenRenderer)
        {
            _forgeCenterXZ = new Vector2(DefaultForgeBaseWorldPos.x, DefaultForgeBaseWorldPos.z);
            _poolSurfaceY = DefaultPoolSurfaceY;
            _poolRadius = DefaultPoolRadius;
            _spoutTopY = DefaultSpoutTopY;

            if (moltenRenderer == null) return;
            Bounds b = moltenRenderer.bounds;
            if (b.size.sqrMagnitude < 0.05f) return;

            _forgeCenterXZ = new Vector2(b.center.x, b.center.z);
            _poolRadius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), 0.70f, 1.80f);
            _poolSurfaceY = Mathf.Clamp(b.min.y + 0.16f, 0.55f, 1.60f);
            _spoutTopY = Mathf.Clamp(b.max.y, _poolSurfaceY + 1.5f, 6.5f);
        }

        private void ApplyAnimatedLavaSurfaceShader(Renderer moltenRenderer)
        {
            Shader lavaShader = LoadShaderSafe(LavaShaderResourcePath, LavaShaderName);
            if (lavaShader == null)
            {
                Debug.LogWarning($"[HangarForgeLavaVfxController] Shader de lava ausente: {LavaShaderResourcePath} ({LavaShaderName})");
                return;
            }

            _lavaMaterial = new Material(lavaShader)
            {
                name = "Hangar_ForgeMoltenLava_AAA_Mat",
                enableInstancing = true
            };
            _runtimeMaterials.Add(_lavaMaterial);

            Texture2D crustAlb = Resources.Load<Texture2D>(LavaCrustAlbedoPath);
            Texture2D crustNrm = Resources.Load<Texture2D>(LavaCrustNormalPath);
            Texture2D heatFlow = Resources.Load<Texture2D>(LavaHeatFlowPath);

            if (crustAlb != null) _lavaMaterial.SetTexture("_BaseMap", crustAlb);
            if (crustNrm != null) _lavaMaterial.SetTexture("_BumpMap", crustNrm);
            if (heatFlow != null) _lavaMaterial.SetTexture("_HeatFlowMap", heatFlow);

            _lavaMaterial.SetVector("_ForgeCenterXZ", new Vector4(_forgeCenterXZ.x, _forgeCenterXZ.y, 0f, 0f));
            _lavaMaterial.SetFloat("_PoolSurfaceY", _poolSurfaceY);
            _lavaMaterial.SetFloat("_PoolRadius", _poolRadius);
            _lavaMaterial.SetFloat("_SpoutTopY", _spoutTopY);
            _lavaMaterial.SetFloat("_EmissionBoost", 1.38f);
            _lavaMaterial.SetFloat("_StreamFlowSpeed", 1.62f);
            _lavaMaterial.SetFloat("_PoolFlowSpeed", 0.25f);
            _lavaMaterial.SetFloat("_CrustStrength", 0.80f);
            _lavaMaterial.SetFloat("_BlisterStrength", 0.90f);

            if (moltenRenderer != null)
            {
                var shared = moltenRenderer.sharedMaterials;
                if (shared == null || shared.Length <= 1)
                {
                    moltenRenderer.sharedMaterial = _lavaMaterial;
                }
                else
                {
                    for (int i = 0; i < shared.Length; i++)
                        shared[i] = _lavaMaterial;
                    moltenRenderer.sharedMaterials = shared;
                }
                moltenRenderer.shadowCastingMode = ShadowCastingMode.Off;
                moltenRenderer.receiveShadows = false;
            }
        }

        private void BuildCrucibleRimLight()
        {
            var go = new GameObject("L_ForgeCrucibleCoreLight");
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.position = new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.48f, _forgeCenterXZ.y);
            _crucibleRimLight = go.AddComponent<Light>();
            _crucibleRimLight.type = LightType.Point;
            _crucibleRimLight.color = new Color(1.00f, 0.42f, 0.08f);
            _crucibleRimLight.intensity = _rimBaseIntensity;
            _crucibleRimLight.range = 8.5f;
            _crucibleRimLight.shadows = LightShadows.None;
        }

        // =========================================================================
        // 2. FUMAÇA VOLUMÉTRICA 4×4 SUBINDO COM ILUMINAÇÃO INFERIOR DE FORNALHA
        // =========================================================================
        private void BuildSmokePlumeLayers()
        {
            Material smokeMat = CreateSmokeMaterial("Hangar_ForgeSmokePlume_Mat", underGlowStrength: 0.96f, opacity: 0.72f, glowFadeHeight: 3.8f);
            Material hotWispMat = CreateSmokeMaterial("Hangar_ForgeHotWisp_Mat", underGlowStrength: 1.38f, opacity: 0.56f, glowFadeHeight: 2.6f);

            // Camada 1: Pluma principal de fumaça volumétrica subindo do cadinho até a coifa
            var plumePs = CreateParticleSystem("VFX_ForgeSmokePlume", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.22f, _forgeCenterXZ.y));
            var m = plumePs.main;
            m.duration = 6f;
            m.loop = true;
            m.prewarm = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3.4f, 5.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.95f, 1.65f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.84f, 0.80f, 0.78f, 0.82f),
                new Color(0.96f, 0.92f, 0.88f, 0.94f));
            m.gravityModifier = -0.05f; // leve empuxo térmico ascendente
            m.maxParticles = 64;

            var em = plumePs.emission;
            em.rateOverTime = 9.5f;

            var sh = plumePs.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = _poolRadius * 0.78f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var vel = plumePs.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.14f);
            vel.y = new ParticleSystem.MinMaxCurve(0.20f, 0.55f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.16f, 0.16f);

            var col = plumePs.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.88f, 0.78f), 0.00f),
                    new GradientColorKey(new Color(0.76f, 0.74f, 0.76f), 0.35f),
                    new GradientColorKey(new Color(0.45f, 0.47f, 0.52f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.72f, 0.16f),
                    new GradientAlphaKey(0.54f, 0.58f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            col.color = g;

            var sol = plumePs.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.48f),
                new Keyframe(0.45f, 1.05f),
                new Keyframe(1.0f, 1.55f)));

            var rot = plumePs.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);

            var noise = plumePs.noise;
            noise.enabled = true;
            noise.strength = 0.42f;
            noise.frequency = 0.38f;
            noise.scrollSpeed = 0.42f;
            noise.damping = true;
            noise.octaveCount = 2;

            ConfigureFlipbook(plumePs, 4, 4, playSequential: true);
            ConfigureRenderer(plumePs, smokeMat, ParticleSystemRenderMode.Billboard);
            PlayIfRuntime(plumePs);

            // Camada 2: Filetes quentes de fumaça/vapor saindo do colar de impacto e do bico superior
            var wispPs = CreateParticleSystem("VFX_ForgeHotWispSmoke", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.30f, _forgeCenterXZ.y));
            var wm = wispPs.main;
            wm.duration = 4f;
            wm.loop = true;
            wm.prewarm = true;
            wm.simulationSpace = ParticleSystemSimulationSpace.World;
            wm.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.7f);
            wm.startSpeed = new ParticleSystem.MinMaxCurve(0.95f, 1.85f);
            wm.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.82f);
            wm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            wm.startColor = new Color(1.00f, 0.86f, 0.72f, 0.72f);
            wm.gravityModifier = -0.08f;
            wm.maxParticles = 42;

            var wem = wispPs.emission;
            wem.rateOverTime = 12f;

            var wsh = wispPs.shape;
            wsh.shapeType = ParticleSystemShapeType.Cylinder;
            wsh.radius = 0.34f;
            wsh.radiusThickness = 0.45f;
            wsh.scale = new Vector3(1f, 1f, Mathf.Max(1.0f, (_spoutTopY - _poolSurfaceY) * 0.72f));
            wsh.position = new Vector3(0f, (_spoutTopY - _poolSurfaceY) * 0.38f, 0f);
            wsh.rotation = new Vector3(-90f, 0f, 0f);

            var wcol = wispPs.colorOverLifetime;
            wcol.enabled = true;
            var wg = new Gradient();
            wg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.82f, 0.60f), 0.00f),
                    new GradientColorKey(new Color(0.68f, 0.62f, 0.62f), 0.55f),
                    new GradientColorKey(new Color(0.38f, 0.40f, 0.45f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.58f, 0.20f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            wcol.color = wg;

            var wsol = wispPs.sizeOverLifetime;
            wsol.enabled = true;
            wsol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.52f),
                new Keyframe(1.0f, 1.48f)));

            var wnoise = wispPs.noise;
            wnoise.enabled = true;
            wnoise.strength = 0.55f;
            wnoise.frequency = 0.65f;
            wnoise.scrollSpeed = 0.75f;

            ConfigureFlipbook(wispPs, 4, 4, playSequential: true);
            ConfigureRenderer(wispPs, hotWispMat, ParticleSystemRenderMode.Billboard);
            PlayIfRuntime(wispPs);
        }

        // =========================================================================
        // 3. PINGOS DE FOGO (GOTAS DE LAVA ESCORRENDO DO BICO & SALTANDO DO IMPACTO)
        // =========================================================================
        private void BuildMoltenFireDropletLayers()
        {
            Material dropletMat = CreateFireParticleMaterial(
                "Hangar_ForgeMoltenDroplet_Mat",
                MoltenDropletTexPath,
                gridCols: 1,
                gridRows: 1,
                tint: new Color(1.85f, 1.15f, 0.55f, 1f),
                intensity: 2.35f,
                coreBoost: 1.45f,
                flickerStrength: 0.16f,
                flickerSpeed: 14f,
                softFade: 0.22f);

            // Camada 3: Pingos de fogo pesados desprendendo do bico superior e caindo até o cadinho
            float fallHeight = Mathf.Max(1.6f, _spoutTopY - _poolSurfaceY - 0.12f);
            float approxFallTime = Mathf.Sqrt(2f * fallHeight / (9.81f * 1.12f));

            var nozzlePs = CreateParticleSystem("VFX_ForgeNozzleDrips", new Vector3(_forgeCenterXZ.x, _spoutTopY - 0.08f, _forgeCenterXZ.y));
            var nm = nozzlePs.main;
            nm.duration = 4f;
            nm.loop = true;
            nm.prewarm = true;
            nm.simulationSpace = ParticleSystemSimulationSpace.World;
            nm.startLifetime = new ParticleSystem.MinMaxCurve(approxFallTime * 0.84f, approxFallTime * 1.02f);
            nm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            nm.startSize = new ParticleSystem.MinMaxCurve(0.085f, 0.165f);
            nm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.92f, 0.68f, 1f),
                new Color(1.00f, 0.62f, 0.18f, 1f));
            nm.gravityModifier = 1.12f;
            nm.maxParticles = 48;

            var nem = nozzlePs.emission;
            nem.rateOverTime = 16f;

            var nsh = nozzlePs.shape;
            nsh.shapeType = ParticleSystemShapeType.Donut;
            nsh.radius = 0.27f;
            nsh.donutRadius = 0.06f;
            nsh.rotation = new Vector3(90f, 0f, 0f);

            var nvel = nozzlePs.velocityOverLifetime;
            nvel.enabled = true;
            nvel.radial = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);

            var ncol = nozzlePs.colorOverLifetime;
            ncol.enabled = true;
            var ng = new Gradient();
            ng.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.80f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.58f, 0.14f), 0.65f),
                    new GradientColorKey(new Color(0.95f, 0.24f, 0.04f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.08f),
                    new GradientAlphaKey(1.00f, 0.88f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            ncol.color = ng;

            ConfigureRenderer(nozzlePs, dropletMat, ParticleSystemRenderMode.Stretch, lengthScale: 1.45f, velocityScale: 0.11f);
            PlayIfRuntime(nozzlePs);

            // Camada 4: Pingos de fogo balísticos saltando em arcos parabólicos do colar de impacto!
            var splashPs = CreateParticleSystem("VFX_ForgeSplashDroplets", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.08f, _forgeCenterXZ.y));
            _splashDropletsPs = splashPs;
            var sm = splashPs.main;
            sm.duration = 4f;
            sm.loop = true;
            sm.prewarm = true;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.88f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 4.1f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.075f, 0.155f);
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.95f, 0.72f, 1f),
                new Color(1.00f, 0.55f, 0.12f, 1f));
            sm.gravityModifier = 1.48f;
            sm.maxParticles = 96;

            var sem = splashPs.emission;
            sem.rateOverTime = 22f;

            var ssh = splashPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 44f;
            ssh.radius = 0.36f;
            ssh.radiusThickness = 0.65f;
            ssh.rotation = new Vector3(-90f, 0f, 0f);

            var scol = splashPs.colorOverLifetime;
            scol.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.98f, 0.82f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.58f, 0.12f), 0.45f),
                    new GradientColorKey(new Color(0.88f, 0.16f, 0.03f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.62f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            scol.color = sg;

            var ssol = splashPs.sizeOverLifetime;
            ssol.enabled = true;
            ssol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.85f),
                new Keyframe(0.35f, 1.05f),
                new Keyframe(1.0f, 0.25f)));

            ConfigureRenderer(splashPs, dropletMat, ParticleSystemRenderMode.Stretch, lengthScale: 1.35f, velocityScale: 0.13f);
            PlayIfRuntime(splashPs);
        }

        // =========================================================================
        // 4. COROAS DE RESPINGO LÍQUIDO NO IMPACTO DA LAVA
        // =========================================================================
        private void BuildSplashCrownLayer()
        {
            Material crownMat = CreateFireParticleMaterial(
                "Hangar_ForgeSplashCrown_Mat",
                SplashCrownTexPath,
                gridCols: 1,
                gridRows: 1,
                tint: new Color(1.70f, 0.98f, 0.40f, 1f),
                intensity: 2.05f,
                coreBoost: 1.25f,
                flickerStrength: 0.12f,
                flickerSpeed: 18f,
                softFade: 0.25f);

            var crownPs = CreateParticleSystem("VFX_ForgeSplashCrowns", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.12f, _forgeCenterXZ.y));
            _splashCrownsPs = crownPs;
            var m = crownPs.main;
            m.duration = 4f;
            m.loop = true;
            m.prewarm = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.46f, 0.84f);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            m.startColor = new Color(1.00f, 0.86f, 0.58f, 0.88f);
            m.maxParticles = 24;

            var em = crownPs.emission;
            em.rateOverTime = 7.5f;

            var sh = crownPs.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.26f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var col = crownPs.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.78f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.52f, 0.12f), 0.55f),
                    new GradientColorKey(new Color(0.85f, 0.16f, 0.03f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.90f, 0.18f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            col.color = g;

            var sol = crownPs.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.42f),
                new Keyframe(0.32f, 1.12f),
                new Keyframe(1.0f, 0.78f)));

            ConfigureRenderer(crownPs, crownMat, ParticleSystemRenderMode.VerticalBillboard);
            PlayIfRuntime(crownPs);
        }

        // =========================================================================
        // 5. FAÍSCAS METÁLICAS VELOZES & BRASAS FLUTUANTES (FOLHA 2×2)
        // =========================================================================
        private void BuildEmberSparkAndCinderLayers()
        {
            Material sparkMat = CreateFireParticleMaterial(
                "Hangar_ForgeEmberSparks_Mat",
                EmberSparkSheetTexPath,
                gridCols: 2,
                gridRows: 2,
                tint: new Color(2.00f, 1.20f, 0.48f, 1f),
                intensity: 2.65f,
                coreBoost: 1.55f,
                flickerStrength: 0.34f,
                flickerSpeed: 22f,
                softFade: 0.16f);

            // Camada 6: Faíscas velozes de fornalha/solda jorrando do cadinho
            var sparkPs = CreateParticleSystem("VFX_ForgeEmberSparks", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.12f, _forgeCenterXZ.y));
            _emberSparksPs = sparkPs;
            var sm = sparkPs.main;
            sm.duration = 4f;
            sm.loop = true;
            sm.prewarm = true;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.75f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.042f, 0.105f);
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.94f, 0.72f, 1f),
                new Color(1.00f, 0.56f, 0.12f, 1f));
            sm.gravityModifier = 0.85f;
            sm.maxParticles = 140;

            var sem = sparkPs.emission;
            sem.rateOverTime = 38f;

            var ssh = sparkPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 40f;
            ssh.radius = 0.56f;
            ssh.rotation = new Vector3(-90f, 0f, 0f);

            var scol = sparkPs.colorOverLifetime;
            scol.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.98f, 0.86f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.60f, 0.14f), 0.50f),
                    new GradientColorKey(new Color(0.92f, 0.18f, 0.03f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(1.00f, 0.00f),
                    new GradientAlphaKey(0.95f, 0.68f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            scol.color = sg;

            var snoise = sparkPs.noise;
            snoise.enabled = true;
            snoise.strength = 0.65f;
            snoise.frequency = 1.6f;
            snoise.scrollSpeed = 1.8f;

            ConfigureFlipbook(sparkPs, 2, 2, playSequential: false);
            ConfigureRenderer(sparkPs, sparkMat, ParticleSystemRenderMode.Stretch, lengthScale: 1.55f, velocityScale: 0.14f);
            PlayIfRuntime(sparkPs);

            // Camada 7: Brasas incandescentes flutuando lentamente na corrente de ar quente até o teto
            var cinderPs = CreateParticleSystem("VFX_ForgeFloatingCinders", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.20f, _forgeCenterXZ.y));
            var cm = cinderPs.main;
            cm.duration = 6f;
            cm.loop = true;
            cm.prewarm = true;
            cm.simulationSpace = ParticleSystemSimulationSpace.World;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 5.8f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.55f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.095f);
            cm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            cm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.78f, 0.34f, 0.95f),
                new Color(1.00f, 0.38f, 0.06f, 0.92f));
            cm.gravityModifier = -0.06f;
            cm.maxParticles = 95;

            var cem = cinderPs.emission;
            cem.rateOverTime = 20f;

            var csh = cinderPs.shape;
            csh.shapeType = ParticleSystemShapeType.Circle;
            csh.radius = _poolRadius * 0.95f;
            csh.rotation = new Vector3(-90f, 0f, 0f);

            var ccol = cinderPs.colorOverLifetime;
            ccol.enabled = true;
            var cg = new Gradient();
            cg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.86f, 0.42f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.44f, 0.08f), 0.58f),
                    new GradientColorKey(new Color(0.65f, 0.10f, 0.02f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.14f),
                    new GradientAlphaKey(0.85f, 0.72f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            ccol.color = cg;

            var crot = cinderPs.rotationOverLifetime;
            crot.enabled = true;
            crot.z = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);

            var cnoise = cinderPs.noise;
            cnoise.enabled = true;
            cnoise.strength = 0.72f;
            cnoise.frequency = 0.52f;
            cnoise.scrollSpeed = 0.65f;
            cnoise.octaveCount = 2;

            ConfigureFlipbook(cinderPs, 2, 2, playSequential: false);
            ConfigureRenderer(cinderPs, sparkMat, ParticleSystemRenderMode.Billboard);
            PlayIfRuntime(cinderPs);
        }

        // =========================================================================
        // 6. LÍNGUAS DE FOGO 4×4 LAMBENDO O BANHO FUNDIDO + DISTORÇÃO TÉRMICA
        // =========================================================================
        private void BuildFlameLickLayer()
        {
            Material flameMat = CreateFireParticleMaterial(
                "Hangar_ForgeFlameLicks_Mat",
                FlameLickSheetTexPath,
                gridCols: 4,
                gridRows: 4,
                tint: new Color(1.60f, 0.92f, 0.36f, 0.92f),
                intensity: 1.85f,
                coreBoost: 1.05f,
                flickerStrength: 0.18f,
                flickerSpeed: 15f,
                softFade: 0.34f);

            var flamePs = CreateParticleSystem("VFX_ForgeFlameLicks", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.14f, _forgeCenterXZ.y));
            var m = flamePs.main;
            m.duration = 4f;
            m.loop = true;
            m.prewarm = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.98f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.38f, 0.92f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.54f, 1.04f);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
            m.startColor = new Color(1.00f, 0.88f, 0.62f, 0.86f);
            m.maxParticles = 32;

            var em = flamePs.emission;
            em.rateOverTime = 14f;

            var sh = flamePs.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = _poolRadius * 0.52f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var col = flamePs.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.94f, 0.72f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.56f, 0.14f), 0.52f),
                    new GradientColorKey(new Color(0.85f, 0.18f, 0.03f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.86f, 0.22f),
                    new GradientAlphaKey(0.58f, 0.68f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            col.color = g;

            var sol = flamePs.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.62f),
                new Keyframe(0.45f, 1.08f),
                new Keyframe(1.0f, 0.52f)));

            ConfigureFlipbook(flamePs, 4, 4, playSequential: true, cyclicLoop: true);
            ConfigureRenderer(flamePs, flameMat, ParticleSystemRenderMode.VerticalBillboard);
            PlayIfRuntime(flamePs);
        }

        private void BuildHeatHazeVeil()
        {
            Shader hazeShader = LoadShaderSafe(HeatHazeShaderResourcePath, HeatHazeShaderName);
            if (hazeShader == null) return;

            var hazeMat = new Material(hazeShader) { name = "Hangar_ForgeHeatHaze_Mat" };
            _runtimeMaterials.Add(hazeMat);
            Texture2D hazeNrm = Resources.Load<Texture2D>(HeatHazeNormalTexPath);
            if (hazeNrm != null) hazeMat.SetTexture("_DistortionNormal", hazeNrm);
            hazeMat.SetFloat("_DistortionStrength", 0.011f);
            hazeMat.SetFloat("_ScrollSpeed", 0.92f);
            hazeMat.SetFloat("_Alpha", 0.68f);

            float height = Mathf.Max(2.6f, (_spoutTopY - _poolSurfaceY) + 0.55f);
            Mesh veilMesh = BuildOpenCylinderMesh(radiusBottom: _poolRadius * 1.04f, radiusTop: _poolRadius * 0.80f, height: height, segments: 24);
            _runtimeMeshes.Add(veilMesh);

            var go = new GameObject("VFX_ForgeHeatHaze");
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.position = new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.05f, _forgeCenterXZ.y);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = veilMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = hazeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Mesh BuildOpenCylinderMesh(float radiusBottom, float radiusTop, float height, int segments)
        {
            var mesh = new Mesh { name = "HangarForgeHeatHazeCylinder" };
            int ringVerts = segments + 1;
            var verts = new Vector3[ringVerts * 2];
            var norms = new Vector3[ringVerts * 2];
            var uvs = new Vector2[ringVerts * 2];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float ang = u * Mathf.PI * 2f;
                float cs = Mathf.Cos(ang);
                float sn = Mathf.Sin(ang);
                Vector3 n = new Vector3(cs, 0f, sn);

                verts[i] = new Vector3(cs * radiusBottom, 0f, sn * radiusBottom);
                norms[i] = n;
                uvs[i] = new Vector2(u, 0f);

                verts[ringVerts + i] = new Vector3(cs * radiusTop, height, sn * radiusTop);
                norms[ringVerts + i] = n;
                uvs[ringVerts + i] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int b0 = i;
                int b1 = i + 1;
                int t0 = ringVerts + i;
                int t1 = ringVerts + i + 1;

                tris[ti++] = b0;
                tris[ti++] = t0;
                tris[ti++] = b1;

                tris[ti++] = b1;
                tris[ti++] = t0;
                tris[ti++] = t1;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        // =========================================================================
        // 7. ÁUDIO AMBIENTE 3D ESPACIAL DA FORNALHA FUNDIDA
        // =========================================================================
        private void BuildSpatialLavaAudio()
        {
            AudioClip clip = Resources.Load<AudioClip>(LavaLoopAudioPath);
            if (clip == null) return;

            var go = new GameObject("SFX_ForgeLavaAmbience");
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.position = new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 1.1f, _forgeCenterXZ.y);

            _lavaAudioSource = go.AddComponent<AudioSource>();
            _lavaAudioSource.clip = clip;
            _lavaAudioSource.loop = true;
            _lavaAudioSource.playOnAwake = false;
            _lavaAudioSource.spatialBlend = 0.88f;
            _lavaAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _lavaAudioSource.minDistance = 2.6f;
            _lavaAudioSource.maxDistance = 22.0f;
            _lavaAudioSource.volume = 0.42f * GameSettingsManager.SfxVolume;
            if (Application.isPlaying)
                _lavaAudioSource.Play();
        }

        // =========================================================================
        // HELPERS DE CRIAÇÃO DE MATERIAIS E PARTÍCULAS
        // =========================================================================
        private static Shader LoadShaderSafe(string resourcePath, string shaderName)
        {
            Shader s = Resources.Load<Shader>(resourcePath);
            if (s != null) return s;
            return Shader.Find(shaderName);
        }

        private Material CreateSmokeMaterial(string matName, float underGlowStrength, float opacity, float glowFadeHeight)
        {
            Shader s = LoadShaderSafe(SmokeShaderResourcePath, SmokeShaderName)
                    ?? Shader.Find("PlanetDiscover/VFX/SoftSteamParticle")
                    ?? Shader.Find("Sprites/Default");
            var mat = new Material(s) { name = matName };
            _runtimeMaterials.Add(mat);

            Texture2D tex = Resources.Load<Texture2D>(SmokeSheetTexPath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            if (mat.HasProperty("_FlipbookGrid")) mat.SetVector("_FlipbookGrid", new Vector4(4f, 4f, 0f, 0f));
            if (mat.HasProperty("_ForgeCenterXZ")) mat.SetVector("_ForgeCenterXZ", new Vector4(_forgeCenterXZ.x, _forgeCenterXZ.y, 0f, 0f));
            if (mat.HasProperty("_PoolSurfaceY")) mat.SetFloat("_PoolSurfaceY", _poolSurfaceY);
            if (mat.HasProperty("_GlowFadeHeight")) mat.SetFloat("_GlowFadeHeight", glowFadeHeight);
            if (mat.HasProperty("_GlowRadius")) mat.SetFloat("_GlowRadius", _poolRadius * 2.15f);
            if (mat.HasProperty("_GlowStrength")) mat.SetFloat("_GlowStrength", underGlowStrength);
            if (mat.HasProperty("_Opacity")) mat.SetFloat("_Opacity", opacity);
            return mat;
        }

        private Material CreateFireParticleMaterial(
            string matName,
            string textureResourcePath,
            int gridCols,
            int gridRows,
            Color tint,
            float intensity,
            float coreBoost,
            float flickerStrength,
            float flickerSpeed,
            float softFade)
        {
            Shader s = LoadShaderSafe(FireParticleShaderResourcePath, FireParticleShaderName)
                    ?? Shader.Find("Sprites/Default");
            var mat = new Material(s) { name = matName };
            _runtimeMaterials.Add(mat);

            Texture2D tex = Resources.Load<Texture2D>(textureResourcePath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            if (mat.HasProperty("_FlipbookGrid")) mat.SetVector("_FlipbookGrid", new Vector4(gridCols, gridRows, 0f, 0f));
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
            if (mat.HasProperty("_CoreBoost")) mat.SetFloat("_CoreBoost", coreBoost);
            if (mat.HasProperty("_FlickerStrength")) mat.SetFloat("_FlickerStrength", flickerStrength);
            if (mat.HasProperty("_FlickerSpeed")) mat.SetFloat("_FlickerSpeed", flickerSpeed);
            if (mat.HasProperty("_SoftParticleFade")) mat.SetFloat("_SoftParticleFade", softFade);
            return mat;
        }

        private ParticleSystem CreateParticleSystem(string goName, Vector3 worldPos)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            _particleSystems.Add(ps);
            return ps;
        }

        private static void ConfigureFlipbook(ParticleSystem ps, int cols, int rows, bool playSequential, bool cyclicLoop = false)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = cols;
            tsa.numTilesY = rows;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            if (playSequential)
            {
                tsa.cycleCount = 1;
                if (cyclicLoop)
                {
                    tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.999f));
                }
                else
                {
                    tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.08f);
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.91f));
                }
            }
            else
            {
                tsa.cycleCount = 1;
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            }
        }

        private static void ConfigureRenderer(
            ParticleSystem ps,
            Material mat,
            ParticleSystemRenderMode mode,
            float lengthScale = 1f,
            float velocityScale = 0f)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r == null) return;
            r.renderMode = mode;
            r.alignment = ParticleSystemRenderSpace.View;
            if (mode == ParticleSystemRenderMode.Stretch)
            {
                r.lengthScale = lengthScale;
                r.velocityScale = velocityScale;
            }
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static void PlayIfRuntime(ParticleSystem ps)
        {
            if (ps != null && Application.isPlaying)
                ps.Play(true);
        }
    }
}
