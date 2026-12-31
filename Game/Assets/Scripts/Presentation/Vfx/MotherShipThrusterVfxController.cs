using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Controlador VFX 3D AAA dos 8 bocais traseiros da Nave-Mae Planetaria (ship_anu_ark_planetary.fbx).
    /// - Geometria medida diretamente no Blender 4.0.2 (maxExt = 1.0, localRot = identity, exaustao reta em -Z).
    /// - Ordem explicita de renderQueue (3014..3023) para impedir que a iris escura cubra a garganta da pluma.
    /// - Materiais compartilhados para os 16 aneis Mach (1 mat), 8 emissores de wisps (1 mat) e 8 de faiscas (1 mat).
    /// - 2 luzes pontuais de cluster (Port/Stbd) em vez de 8 luzes individuais; sombras desligadas em todos os renderers.
    /// - Ciclo de vida completo: DisposeRuntimeResources() libera todas as malhas, texturas procedurais, materiais e rig.
    /// </summary>
    public sealed class MotherShipThrusterVfxController : MonoBehaviour
    {
        public readonly struct ArkNozzleSpec
        {
            public readonly string Name;
            public readonly Vector3 NormalizedLipPos;
            public readonly float InnerLipRadiusFrac;
            public readonly float PlugDepthFrac;
            public readonly float PlumeLengthMult;

            public ArkNozzleSpec(
                string name,
                Vector3 normalizedLipPos,
                float innerLipRadiusFrac,
                float plugDepthFrac,
                float plumeLengthMult)
            {
                Name = name;
                NormalizedLipPos = normalizedLipPos;
                InnerLipRadiusFrac = innerLipRadiusFrac;
                PlugDepthFrac = plugDepthFrac;
                PlumeLengthMult = plumeLengthMult;
            }
        }

        public const string RootObjectName = "MotherShipThrusterVfxRoot";
        public const string RigObjectName = "ArkThrusterRig";
        public const string TurbineShaderResourcePath = "Shaders/VFX/VFX_HangarJetTurbineIdle";
        public const string TurbineShaderName = "PlanetDiscover/VFX/HangarJetTurbineIdle";
        public const string CosmicParticleShaderResourcePath = "Shaders/VFX/VFX_SpaceCosmicParticle";
        public const string CosmicParticleShaderName = "PlanetDiscover/VFX/SpaceCosmicParticle";
        public const string FlameParticleShaderResourcePath = "Shaders/VFX/VFX_HangarJetFlameParticle";
        public const string FlameParticleShaderName = "PlanetDiscover/VFX/HangarJetFlameParticle";
        public const string FlameFlipbookResourcePath = "Textures/Hangar/ForgeVfx/vfx_forge_flame_lick_4x4";
        public const string NoisePackAResourcePath = "Textures/VFX/NextGen/tex_vfx_noise_pack_a";
        public const string NoisePackBResourcePath = "Textures/VFX/NextGen/tex_vfx_noise_pack_b";
        public const string RadialGradientsResourcePath = "Textures/VFX/NextGen/tex_vfx_radial_gradients";

        public const float DefaultTargetRadius = 175f;
        public const float MinDepletedPowerMultiplier = 0.42f;
        public const float EcoBaseMultiplier = 0.84f;
        public const float BalancedBaseMultiplier = 1.00f;
        public const float OverdriveBaseMultiplier = 1.28f;
        public const float ThreatAlertBonus = 0.16f;
        public const int NeutralThrusterPips = 4;

        // Ordem explicita de fila transparente (iris sempre atras da garganta da pluma).
        public const int RenderQueueIris = 3014;
        public const int RenderQueuePlume = 3018;
        public const int RenderQueueCore = 3019;
        public const int RenderQueueHaze = 3020;
        public const int RenderQueueMachRings = 3021;
        public const int RenderQueueIonWisps = 3022;
        public const int RenderQueueIonSparks = 3023;

        // Paleta eletrica azul calibrada para ACES Tonemapping (B > G > R; cruza OpenBloomThreshold = 1.40 sem whiteout).
        public static readonly Color CoreHdr = new Color(0.34f, 1.85f, 3.35f, 1f);
        public static readonly Color OuterHdr = new Color(0.06f, 0.92f, 2.72f, 1f);
        public static readonly Color WakeHdr = new Color(0.03f, 0.24f, 1.45f, 1f);
        public static readonly Color MachHdr = new Color(0.32f, 2.15f, 3.45f, 1f);
        public static readonly Color OverdriveRimGold = new Color(1.00f, 0.76f, 0.24f, 1f);
        public static readonly Color LightColor = new Color(0.14f, 0.76f, 1.00f, 1f);

        private const float BaseClusterLightIntensity = 42.0f;
        private const float BaseClusterLightRange = 460f;
        private const float BaseWispRate = 12f;
        private const float BaseSparkRate = 14f;
        private const float IrisBaseAlpha = 0.90f;
        private const float PlumeBaseAlpha = 0.62f;
        private const float CoreBaseAlpha = 0.72f;
        private const float HazeBaseAlpha = 0.22f;
        private const float MachBaseAlpha = 0.78f;

        private const float ArkDepthFadeDistance = 1.6f;
        private const float ArkParticleDepthFadeDistance = 1.8f;
        private const float ArkToneMapRollOff = 0.25f;
        private const float ArkParticleToneMapRollOff = 0.22f;
        private const float ArkRefractStrength = 0.006f;
        private const float ArkMachSoftClipStrength = 0.50f;

        /// <summary>
        /// Coordenadas exatas dos 8 bocais traseiros medidas no Blender 4.0.2 (ship_anu_ark_planetary.fbx, maxExt = 1.0).
        /// </summary>
        public static readonly ArkNozzleSpec[] PlanetaryArkNozzles =
        {
            new ArkNozzleSpec("Port_Upper_Inner", new Vector3(-0.13182f, -0.01513f, -0.97417f), 0.03565f, 0.00658f, 6.4f),
            new ArkNozzleSpec("Stbd_Upper_Inner", new Vector3( 0.13190f, -0.01523f, -0.97416f), 0.03553f, 0.00679f, 6.4f),
            new ArkNozzleSpec("Port_Upper_Outer", new Vector3(-0.26089f, -0.05243f, -0.95023f), 0.03144f, 0.00857f, 5.9f),
            new ArkNozzleSpec("Stbd_Upper_Outer", new Vector3( 0.26106f, -0.05270f, -0.95027f), 0.03149f, 0.00851f, 5.9f),
            new ArkNozzleSpec("Port_Lower_Inner", new Vector3(-0.13110f, -0.17795f, -0.96060f), 0.03528f, 0.00549f, 6.2f),
            new ArkNozzleSpec("Stbd_Lower_Inner", new Vector3( 0.13124f, -0.17804f, -0.96065f), 0.03536f, 0.00553f, 6.2f),
            new ArkNozzleSpec("Port_Lower_Outer", new Vector3(-0.25917f, -0.18300f, -0.94696f), 0.02828f, 0.00620f, 5.7f),
            new ArkNozzleSpec("Stbd_Lower_Outer", new Vector3( 0.25906f, -0.18282f, -0.94697f), 0.02821f, 0.00618f, 5.7f)
        };

        private static readonly int AlphaPropId = Shader.PropertyToID("_Alpha");
        private static readonly int IdleIntensityPropId = Shader.PropertyToID("_IdleIntensity");
        private static readonly int MachColorPropId = Shader.PropertyToID("_MachColor");
        private static readonly int TintColorPropId = Shader.PropertyToID("_TintColor");
        private static readonly int IntensityPropId = Shader.PropertyToID("_Intensity");
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly int NoiseTexPropId = Shader.PropertyToID("_NoiseTex");
        private static readonly int FlowTexPropId = Shader.PropertyToID("_FlowTex");
        private static readonly int MainTexPropId = Shader.PropertyToID("_MainTex");
        private static readonly int HasNoiseTexPropId = Shader.PropertyToID("_HasNoiseTex");
        private static readonly int ThrottlePropId = Shader.PropertyToID("_Throttle");
        private static readonly int BoostBlendPropId = Shader.PropertyToID("_BoostBlend");
        private static readonly int DepthFadeDistancePropId = Shader.PropertyToID("_DepthFadeDistance");
        private static readonly int ToneMapRollOffPropId = Shader.PropertyToID("_ToneMapRollOff");
        private static readonly int RefractEnabledPropId = Shader.PropertyToID("_RefractEnabled");
        private static readonly int RefractStrengthPropId = Shader.PropertyToID("_RefractStrength");
        private static readonly int SoftClipStrengthPropId = Shader.PropertyToID("_SoftClipStrength");

        private sealed class NozzleRuntime
        {
            public Transform Root;
            public Transform IrisTr;
            public Transform PlumeTr;
            public Transform CoreTr;
            public Transform HazeTr;
            public Transform MachRingATr;
            public Transform MachRingBTr;
            public Material IrisMat;
            public Material PlumeMat;
            public Material CoreMat;
            public Material HazeMat;
            public ParticleSystem WispsPs;
            public ParticleSystem SparksPs;
            public float BaseRadius;
            public float BasePlumeLength;
            public float BaseRecessZ;
            public float PhaseSeed;
            public bool UsesFallbackIris;
            public bool UsesFallbackPlume;
            public bool UsesFallbackCore;
            public bool UsesFallbackHaze;
        }

        private readonly List<NozzleRuntime> _nozzles = new List<NozzleRuntime>(8);
        private readonly List<Material> _ownedMaterials = new List<Material>(36);
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>(4);
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>(4);

        private GameObject _rigRoot;
        private Light _portLight;
        private Light _stbdLight;
        private Material _sharedMachRingMat;
        private Material _sharedWispPsMat;
        private Material _sharedSparkPsMat;
        private bool _sharedMachRingIsFallback;
        private bool _sharedWispIsFallback;
        private bool _sharedSparkIsFallback;

        private Mesh _irisMesh;
        private Mesh _plumeMesh;
        private Mesh _machQuadMesh;
        private Texture2D _noiseTex;           // Rastreada em _ownedTextures apenas quando procedural (fallback).
        private Texture2D _flowTex;            // Referencia carregada via Resources.Load (nao destruir).
        private Texture2D _radialGradientsTex; // Referencia carregada via Resources.Load (nao destruir).
        private Texture2D _softDotTex;
        private Texture2D _flameFlipbook;      // Referencia carregada via Resources.Load (nao destruir).
        private bool _hasRealNoisePack;

        private int _driveMode = 1;
        private float _thermalLoad01;
        private bool _fuelDepleted;
        private bool _hasActiveThreat;
        private float _targetPowerMultiplier = 1f;
        private bool _hasAppliedState;
        private int _lastStateCallFrame = -1;
        private float _radiusRatio = 1f;
        private bool _built;

        public int NozzleCount => _nozzles.Count;
        public float CurrentPowerMultiplier { get; private set; } = 1f;
        public bool ExternalStepDriven { get; set; }

        /// <summary>
        /// Anexa e constroi os 8 bocais volumetricos da Nave-Mae Planetaria sob <paramref name="mothershipVisual"/>.
        /// Remove e descarta com seguranca qualquer instancia anterior antes de recriar.
        /// </summary>
        public static MotherShipThrusterVfxController AttachToPlanetaryMothership(
            GameObject mothershipVisual,
            float targetRadius = DefaultTargetRadius)
        {
            if (mothershipVisual == null)
                return null;

            Transform existing = mothershipVisual.transform.Find(RootObjectName);
            if (existing != null)
            {
                var oldCtrl = existing.GetComponent<MotherShipThrusterVfxController>();
                if (oldCtrl != null)
                    oldCtrl.DisposeRuntimeResources();
                SafeDestroy(existing.gameObject);
            }

            var rootGo = new GameObject(RootObjectName);
            rootGo.transform.SetParent(mothershipVisual.transform, false);
            rootGo.transform.localPosition = Vector3.zero;
            rootGo.transform.localRotation = Quaternion.identity;
            rootGo.transform.localScale = Vector3.one;

            var ctrl = rootGo.AddComponent<MotherShipThrusterVfxController>();
            float safeRadius = Mathf.Max(1f, targetRadius);
            ctrl.Build(safeRadius);
            return ctrl;
        }

        /// <summary>
        /// Atualiza o estado reator/ameaca e anima todos os bocais, aneis Mach, particulas e luzes de cluster.
        /// </summary>
        public void ApplyReactorAndThreatState(
            int driveMode,
            int thrusterPips,
            float thermalLoad01,
            bool fuelDepleted,
            bool hasActiveThreat,
            float dt,
            float clockSeconds)
        {
            if (!_built)
                return;

            _driveMode = Mathf.Clamp(driveMode, 0, 2);
            int clampedPips = Mathf.Clamp(thrusterPips, 0, 8);
            _thermalLoad01 = Mathf.Clamp01(thermalLoad01);
            _fuelDepleted = fuelDepleted;
            _hasActiveThreat = hasActiveThreat;

            float modeBase;
            switch (_driveMode)
            {
                case 0:
                    modeBase = EcoBaseMultiplier;
                    break;
                case 2:
                    modeBase = OverdriveBaseMultiplier;
                    break;
                default:
                    modeBase = BalancedBaseMultiplier;
                    break;
            }

            float pipDelta = (clampedPips - NeutralThrusterPips) * 0.025f;
            float threatBonus = hasActiveThreat ? ThreatAlertBonus : 0f;
            _targetPowerMultiplier = fuelDepleted
                ? MinDepletedPowerMultiplier
                : Mathf.Clamp(modeBase + pipDelta + threatBonus, MinDepletedPowerMultiplier, 1.52f);

            if (!_hasAppliedState || dt <= 0f)
            {
                CurrentPowerMultiplier = _targetPowerMultiplier;
                _hasAppliedState = true;
            }
            else
            {
                float safeDt = Mathf.Clamp(dt, 0f, 10f);
                float lerpFactor = 1f - Mathf.Exp(-safeDt * 6.0f);
                CurrentPowerMultiplier = Mathf.Lerp(CurrentPowerMultiplier, _targetPowerMultiplier, lerpFactor);
            }

            _lastStateCallFrame = Time.frameCount;
            ApplyFrameVisuals(clockSeconds);
        }

        /// <summary>
        /// Destroi todos os GameObjects de rig, materiais, malhas e texturas procedurais criados por este controlador.
        /// </summary>
        public void DisposeRuntimeResources()
        {
            if (_rigRoot != null)
            {
                SafeDestroy(_rigRoot);
                _rigRoot = null;
            }

            for (int i = 0; i < _ownedMaterials.Count; i++)
                SafeDestroy(_ownedMaterials[i]);
            _ownedMaterials.Clear();

            for (int i = 0; i < _ownedMeshes.Count; i++)
                SafeDestroy(_ownedMeshes[i]);
            _ownedMeshes.Clear();

            for (int i = 0; i < _ownedTextures.Count; i++)
                SafeDestroy(_ownedTextures[i]);
            _ownedTextures.Clear();

            _nozzles.Clear();
            _portLight = null;
            _stbdLight = null;
            _sharedMachRingMat = null;
            _sharedWispPsMat = null;
            _sharedSparkPsMat = null;
            _sharedMachRingIsFallback = false;
            _sharedWispIsFallback = false;
            _sharedSparkIsFallback = false;
            _irisMesh = null;
            _plumeMesh = null;
            _machQuadMesh = null;
            _noiseTex = null;
            _flowTex = null;
            _radialGradientsTex = null;
            _softDotTex = null;
            _flameFlipbook = null;
            _hasRealNoisePack = false;
            _hasAppliedState = false;
            _built = false;
        }

        private void Update()
        {
            if (!_built || !Application.isPlaying || ExternalStepDriven)
                return;

            if (Time.frameCount == _lastStateCallFrame)
                return;

            if (_hasAppliedState)
            {
                float safeDt = Mathf.Clamp(Time.deltaTime, 0f, 0.25f);
                float lerpFactor = 1f - Mathf.Exp(-safeDt * 6.0f);
                CurrentPowerMultiplier = Mathf.Lerp(CurrentPowerMultiplier, _targetPowerMultiplier, lerpFactor);
            }

            ApplyFrameVisuals(Time.time);
        }

        private void OnDestroy()
        {
            DisposeRuntimeResources();
        }

        private void Build(float fitRadius)
        {
            DisposeRuntimeResources();

            _rigRoot = new GameObject(RigObjectName);
            _rigRoot.transform.SetParent(transform, false);
            _rigRoot.transform.localPosition = Vector3.zero;
            _rigRoot.transform.localRotation = Quaternion.identity;
            _rigRoot.transform.localScale = Vector3.one;

            Shader turbineShader = Resources.Load<Shader>(TurbineShaderResourcePath)
                                   ?? Shader.Find(TurbineShaderName);
            Shader cosmicShader = Resources.Load<Shader>(CosmicParticleShaderResourcePath)
                                  ?? Shader.Find(CosmicParticleShaderName);
            Shader flamePsShader = Resources.Load<Shader>(FlameParticleShaderResourcePath)
                                   ?? Shader.Find(FlameParticleShaderName);

            _flameFlipbook = Resources.Load<Texture2D>(FlameFlipbookResourcePath);
            Texture2D noisePackA = Resources.Load<Texture2D>(NoisePackAResourcePath);
            _flowTex = Resources.Load<Texture2D>(NoisePackBResourcePath);
            _radialGradientsTex = Resources.Load<Texture2D>(RadialGradientsResourcePath);
            if (noisePackA != null)
            {
                _noiseTex = noisePackA; // Asset de Resources: nao adicionar em _ownedTextures.
                _hasRealNoisePack = true;
            }
            else
            {
                _noiseTex = TrackTexture(BuildSeamlessTurbulenceTexture(128));
                _hasRealNoisePack = false;
            }
            _softDotTex = TrackTexture(BuildSoftRadialDotTexture(64));
            _irisMesh = TrackMesh(BuildSoftIrisDiscMesh(32));
            _plumeMesh = TrackMesh(BuildCapitalPlumeMesh(32, 18));
            _machQuadMesh = TrackMesh(BuildMachRingQuadMesh());

            _sharedMachRingMat = CreateMachRingMaterial(cosmicShader, out _sharedMachRingIsFallback);
            _sharedWispPsMat = CreateIonParticleMaterial(
                flamePsShader,
                mode: 0f,
                map: _flameFlipbook != null ? _flameFlipbook : _softDotTex,
                useFlipbookGrid: _flameFlipbook != null,
                intensity: 0.85f,
                alpha: 0.52f,
                flickerStrength: 0.22f,
                flickerSpeed: 20f,
                renderQueue: RenderQueueIonWisps,
                name: "Mat_ArkIonWisps_Shared",
                out _sharedWispIsFallback);
            _sharedSparkPsMat = CreateIonParticleMaterial(
                flamePsShader,
                mode: 2f,
                map: _softDotTex,
                useFlipbookGrid: false,
                intensity: 1.15f,
                alpha: 0.84f,
                flickerStrength: 0.16f,
                flickerSpeed: 18f,
                renderQueue: RenderQueueIonSparks,
                name: "Mat_ArkIonSparks_Shared",
                out _sharedSparkIsFallback);

            for (int i = 0; i < PlanetaryArkNozzles.Length; i++)
            {
                ArkNozzleSpec spec = PlanetaryArkNozzles[i];
                float nozzleR = Mathf.Max(0.15f, spec.InnerLipRadiusFrac * fitRadius);
                float recessZ = spec.PlugDepthFrac * 0.52f * fitRadius;
                float plumeLen = nozzleR * spec.PlumeLengthMult;
                float seed = 1.37f + i * 2.13f;

                var nozzleGo = new GameObject($"ArkNozzle_{i}_{spec.Name}");
                nozzleGo.transform.SetParent(_rigRoot.transform, false);
                nozzleGo.transform.localPosition = spec.NormalizedLipPos * fitRadius;
                nozzleGo.transform.localRotation = Quaternion.identity;
                nozzleGo.transform.localScale = Vector3.one;

                // 1) Iris interna recuada (alpha blend, renderQueue 3014 < pluma 3018).
                var irisGo = new GameObject($"ArkIris_{i}");
                irisGo.transform.SetParent(nozzleGo.transform, false);
                irisGo.transform.localPosition = new Vector3(0f, 0f, recessZ);
                irisGo.transform.localRotation = Quaternion.identity;
                irisGo.transform.localScale = new Vector3(0.94f * nozzleR, 0.94f * nozzleR, 1f);
                Material irisMat = CreateTurbineLayerMaterial(
                    turbineShader,
                    name: $"Mat_ArkIris_{i}",
                    layerMode: 0f,
                    additive: false,
                    renderQueue: RenderQueueIris,
                    seed: seed,
                    intensity: 0.78f,
                    alpha: IrisBaseAlpha,
                    spinSpeed: 4.2f + (i % 2) * 0.7f,
                    bladeCount: 14f,
                    machCount: 2.0f,
                    fresnelPower: 1.45f,
                    recessDepth: 0.36f,
                    out bool irisFallback);
                AttachMeshRenderer(irisGo, _irisMesh, irisMat);

                // 2) Pluma principal alargada (additive, renderQueue 3018).
                var plumeGo = new GameObject($"ArkPlume_{i}");
                plumeGo.transform.SetParent(nozzleGo.transform, false);
                plumeGo.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.85f);
                plumeGo.transform.localRotation = Quaternion.identity;
                plumeGo.transform.localScale = new Vector3(0.90f * nozzleR, 0.90f * nozzleR, plumeLen);
                Material plumeMat = CreateTurbineLayerMaterial(
                    turbineShader,
                    name: $"Mat_ArkPlume_{i}",
                    layerMode: 1f,
                    additive: true,
                    renderQueue: RenderQueuePlume,
                    seed: seed + 0.41f,
                    intensity: 0.78f,
                    alpha: PlumeBaseAlpha,
                    spinSpeed: 3.3f + (i % 3) * 0.35f,
                    bladeCount: 10f,
                    machCount: 3.2f,
                    fresnelPower: 2.0f,
                    recessDepth: 0.36f,
                    out bool plumeFallback);
                AttachMeshRenderer(plumeGo, _plumeMesh, plumeMat);

                // 3) Nucleo de alta energia focado na garganta (additive, renderQueue 3019).
                var coreGo = new GameObject($"ArkCore_{i}");
                coreGo.transform.SetParent(nozzleGo.transform, false);
                coreGo.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.90f);
                coreGo.transform.localRotation = Quaternion.identity;
                coreGo.transform.localScale = new Vector3(0.44f * nozzleR, 0.44f * nozzleR, plumeLen * 0.62f);
                Material coreMat = CreateTurbineLayerMaterial(
                    turbineShader,
                    name: $"Mat_ArkCore_{i}",
                    layerMode: 1f,
                    additive: true,
                    renderQueue: RenderQueueCore,
                    seed: seed + 1.13f,
                    intensity: 0.90f,
                    alpha: CoreBaseAlpha,
                    spinSpeed: 4.8f + (i % 2) * 0.4f,
                    bladeCount: 10f,
                    machCount: 4.2f,
                    fresnelPower: 1.6f,
                    recessDepth: 0.36f,
                    out bool coreFallback);
                AttachMeshRenderer(coreGo, _plumeMesh, coreMat);

                // 4) Envelope termico externo suave (additive, renderQueue 3020).
                var hazeGo = new GameObject($"ArkHaze_{i}");
                hazeGo.transform.SetParent(nozzleGo.transform, false);
                hazeGo.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.40f);
                hazeGo.transform.localRotation = Quaternion.identity;
                hazeGo.transform.localScale = new Vector3(1.12f * nozzleR, 1.12f * nozzleR, plumeLen * 1.18f);
                Material hazeMat = CreateTurbineLayerMaterial(
                    turbineShader,
                    name: $"Mat_ArkHaze_{i}",
                    layerMode: 2f,
                    additive: true,
                    renderQueue: RenderQueueHaze,
                    seed: seed + 2.29f,
                    intensity: 0.56f,
                    alpha: HazeBaseAlpha,
                    spinSpeed: 2.15f + (i % 3) * 0.25f,
                    bladeCount: 6f,
                    machCount: 2.0f,
                    fresnelPower: 1.85f,
                    recessDepth: 0.36f,
                    out bool hazeFallback);
                AttachMeshRenderer(hazeGo, _plumeMesh, hazeMat);

                // 5) 2 Aneis de compressao Mach por bocal (1 material compartilhado nos 16 aneis, renderQueue 3021).
                var machAGo = new GameObject($"ArkMachRingA_{i}");
                machAGo.transform.SetParent(nozzleGo.transform, false);
                machAGo.transform.localPosition = new Vector3(0f, 0f, -plumeLen * 0.24f);
                machAGo.transform.localRotation = Quaternion.identity;
                machAGo.transform.localScale = new Vector3(0.72f * nozzleR, 0.72f * nozzleR, 1f);
                AttachMeshRenderer(machAGo, _machQuadMesh, _sharedMachRingMat);

                var machBGo = new GameObject($"ArkMachRingB_{i}");
                machBGo.transform.SetParent(nozzleGo.transform, false);
                machBGo.transform.localPosition = new Vector3(0f, 0f, -plumeLen * 0.50f);
                machBGo.transform.localRotation = Quaternion.identity;
                machBGo.transform.localScale = new Vector3(0.48f * nozzleR, 0.48f * nozzleR, 1f);
                AttachMeshRenderer(machBGo, _machQuadMesh, _sharedMachRingMat);

                // 6) Particulas de wisps ionicos (Billboard, World space, max 18, renderQueue 3022).
                ParticleSystem wispsPs = CreateIonWispsPs(nozzleGo.transform, i, nozzleR, recessZ, plumeLen);

                // 7) Particulas de faiscas eletricas (Stretch, World space, max 24, renderQueue 3023).
                ParticleSystem sparksPs = CreateIonSparksPs(nozzleGo.transform, i, nozzleR, recessZ, plumeLen);

                _nozzles.Add(new NozzleRuntime
                {
                    Root = nozzleGo.transform,
                    IrisTr = irisGo.transform,
                    PlumeTr = plumeGo.transform,
                    CoreTr = coreGo.transform,
                    HazeTr = hazeGo.transform,
                    MachRingATr = machAGo.transform,
                    MachRingBTr = machBGo.transform,
                    IrisMat = irisMat,
                    PlumeMat = plumeMat,
                    CoreMat = coreMat,
                    HazeMat = hazeMat,
                    WispsPs = wispsPs,
                    SparksPs = sparksPs,
                    BaseRadius = nozzleR,
                    BasePlumeLength = plumeLen,
                    BaseRecessZ = recessZ,
                    PhaseSeed = seed,
                    UsesFallbackIris = irisFallback,
                    UsesFallbackPlume = plumeFallback,
                    UsesFallbackCore = coreFallback,
                    UsesFallbackHaze = hazeFallback
                });
            }

            float radiusRatio = fitRadius / DefaultTargetRadius;
            _radiusRatio = radiusRatio;
            _portLight = CreateClusterPointLight("PortClusterIonLight", new Vector3(-34.4f, -17.3f, -180f) * radiusRatio, radiusRatio);
            _stbdLight = CreateClusterPointLight("StbdClusterIonLight", new Vector3( 34.4f, -17.3f, -180f) * radiusRatio, radiusRatio);

            CurrentPowerMultiplier = 1f;
            _targetPowerMultiplier = 1f;
            _built = true;
            ApplyFrameVisuals(0f);
        }

        private void ApplyFrameVisuals(float clockSeconds)
        {
            float power = Mathf.Clamp(CurrentPowerMultiplier, MinDepletedPowerMultiplier, 1.52f);
            float lenScale = power <= 1f
                ? Mathf.Lerp(0.58f, 1.00f, Mathf.InverseLerp(MinDepletedPowerMultiplier, 1f, power))
                : Mathf.Lerp(1.00f, 1.18f, Mathf.InverseLerp(1f, 1.52f, power));
            float radialScale = Mathf.Lerp(0.84f, 1.08f, Mathf.InverseLerp(MinDepletedPowerMultiplier, 1.52f, power));
            float emissionNorm = Mathf.InverseLerp(MinDepletedPowerMultiplier, 1.44f, power);
            float throttle = Mathf.Clamp(power, 0.2f, 2.0f);
            float boostBlend = _fuelDepleted
                ? 0f
                : Mathf.Clamp01(Mathf.InverseLerp(1.02f, 1.48f, power) + (_driveMode == 2 ? 0.18f : 0f));

            float thermalExcess = _thermalLoad01 > 0.72f ? Mathf.Clamp01((_thermalLoad01 - 0.72f) / 0.28f) : 0f;
            float overdriveTint = _driveMode == 2 ? 0.14f : 0f;
            float machGoldBlend = _fuelDepleted ? 0f : Mathf.Min(0.34f, thermalExcess * 0.28f + overdriveTint);
            Color activeMachHdr = Color.Lerp(MachHdr, OverdriveRimGold, machGoldBlend);

            float threatPulse = _hasActiveThreat && !_fuelDepleted
                ? 1f + 0.06f * Mathf.Sin(clockSeconds * 11.5f)
                : 1f;

            float wispRate = _fuelDepleted ? 9f * 0.72f : Mathf.Lerp(9f, 16f, emissionNorm);
            float sparkRate = _fuelDepleted ? 10f * 0.65f : Mathf.Lerp(10f, 20f, emissionNorm);

            float sumBreath = 0f;
            for (int i = 0; i < _nozzles.Count; i++)
            {
                NozzleRuntime n = _nozzles[i];
                float pt = clockSeconds + n.PhaseSeed;
                float breath = (0.91f
                                + 0.065f * Mathf.Sin(pt * 4.1f)
                                + 0.040f * Mathf.Sin(pt * 13.7f + 0.8f)
                                + 0.022f * Mathf.Sin(pt * 29.5f + 1.9f)) * threatPulse;
                float lenPulse = 0.94f + 0.07f * Mathf.Sin(pt * 5.9f) + 0.03f * Mathf.Sin(pt * 21.0f);
                sumBreath += breath;

                float r = n.BaseRadius;
                float pLen = n.BasePlumeLength * lenScale * lenPulse;

                if (n.IrisTr != null)
                {
                    float isc = 0.94f * r * (1f + (breath - 0.91f) * 0.05f);
                    n.IrisTr.localScale = new Vector3(isc, isc, 1f);
                }

                if (n.PlumeTr != null)
                {
                    float pr = 0.90f * r * radialScale * (0.96f + 0.04f * breath);
                    n.PlumeTr.localScale = new Vector3(pr, pr, pLen);
                }

                if (n.CoreTr != null)
                {
                    float cr = 0.44f * r * radialScale * (0.95f + 0.05f * breath);
                    n.CoreTr.localScale = new Vector3(cr, cr, pLen * 0.62f);
                }

                if (n.HazeTr != null)
                {
                    float hr = 1.12f * r * radialScale * (0.97f + 0.03f * breath);
                    n.HazeTr.localScale = new Vector3(hr, hr, pLen * 1.18f);
                }

                if (n.MachRingATr != null)
                {
                    float pulseA = 0.94f + 0.08f * Mathf.Sin(pt * 5.2f) + 0.03f * Mathf.Sin(pt * 17.5f);
                    float shiftA = Mathf.Sin(pt * 3.8f) * (n.BasePlumeLength * 0.025f);
                    float ra = 0.72f * r * radialScale * pulseA;
                    n.MachRingATr.localPosition = new Vector3(0f, 0f, -n.BasePlumeLength * 0.24f * lenScale + shiftA);
                    n.MachRingATr.localScale = new Vector3(ra, ra, 1f);
                }

                if (n.MachRingBTr != null)
                {
                    float pulseB = 0.92f + 0.10f * Mathf.Sin(pt * 4.4f + 1.4f) + 0.03f * Mathf.Sin(pt * 14.0f);
                    float shiftB = Mathf.Sin(pt * 3.1f + 1.1f) * (n.BasePlumeLength * 0.035f);
                    float rb = 0.48f * r * radialScale * pulseB;
                    n.MachRingBTr.localPosition = new Vector3(0f, 0f, -n.BasePlumeLength * 0.50f * lenScale + shiftB);
                    n.MachRingBTr.localScale = new Vector3(rb, rb, 1f);
                }

                float irisAlpha = IrisBaseAlpha * Mathf.Lerp(0.76f, 1.00f, emissionNorm);
                UpdateTurbineLayerMaterial(n.IrisMat, n.UsesFallbackIris, irisAlpha, 0.78f * breath * power, activeMachHdr, throttle, boostBlend);
                UpdateTurbineLayerMaterial(n.PlumeMat, n.UsesFallbackPlume, PlumeBaseAlpha * Mathf.Lerp(0.68f, 1.12f, emissionNorm), 0.78f * breath * power, activeMachHdr, throttle, boostBlend);
                UpdateTurbineLayerMaterial(n.CoreMat, n.UsesFallbackCore, CoreBaseAlpha * Mathf.Lerp(0.70f, 1.15f, emissionNorm), 0.90f * breath * power, activeMachHdr, throttle, boostBlend);
                UpdateTurbineLayerMaterial(n.HazeMat, n.UsesFallbackHaze, HazeBaseAlpha * Mathf.Lerp(0.60f, 1.18f, emissionNorm), 0.56f * breath * power, activeMachHdr, throttle, boostBlend);

                if (n.WispsPs != null)
                {
                    var em = n.WispsPs.emission;
                    em.rateOverTime = wispRate;
                }

                if (n.SparksPs != null)
                {
                    var em = n.SparksPs.emission;
                    em.rateOverTime = sparkRate;
                }
            }

            if (_sharedMachRingMat != null)
            {
                Color ringColor = activeMachHdr;
                ringColor.a = Mathf.Clamp01(MachBaseAlpha * Mathf.Lerp(0.55f, 1.08f, emissionNorm));
                if (_sharedMachRingIsFallback)
                {
                    SetColorSafe(_sharedMachRingMat, BaseColorPropId, ringColor);
                    SetColorSafe(_sharedMachRingMat, ColorPropId, ringColor);
                }
                else
                {
                    SetColorSafe(_sharedMachRingMat, TintColorPropId, ringColor);
                }
            }

            if (_sharedWispPsMat != null && !_sharedWispIsFallback)
                SetFloatSafe(_sharedWispPsMat, IntensityPropId, 0.85f * Mathf.Lerp(0.62f, 1.24f, emissionNorm));

            if (_sharedSparkPsMat != null && !_sharedSparkIsFallback)
                SetFloatSafe(_sharedSparkPsMat, IntensityPropId, 1.15f * Mathf.Lerp(0.68f, 1.28f, emissionNorm));

            float avgBreath = _nozzles.Count > 0 ? sumBreath / _nozzles.Count : 1f;
            float lightIntensity = BaseClusterLightIntensity * Mathf.Clamp(_radiusRatio, 0.35f, 1.5f) * power * avgBreath;
            Color activeLightColor = Color.Lerp(LightColor, OverdriveRimGold, machGoldBlend * 0.25f);
            if (_portLight != null)
            {
                _portLight.color = activeLightColor;
                _portLight.intensity = lightIntensity;
            }
            if (_stbdLight != null)
            {
                _stbdLight.color = activeLightColor;
                _stbdLight.intensity = lightIntensity;
            }
        }

        private ParticleSystem CreateIonWispsPs(Transform parent, int index, float nozzleR, float recessZ, float plumeLen)
        {
            var go = new GameObject($"ArkIonWispsPs_{index}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.5f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Cone +Z aponta para -Z traseiro.

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(plumeLen * 0.42f, plumeLen * 0.72f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.42f * nozzleR, 0.78f * nozzleR);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            main.gravityModifier = 0f;
            main.maxParticles = 18;
            main.startColor = Color.white;

            var em = ps.emission;
            em.rateOverTime = BaseWispRate;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 5.0f;
            sh.radius = 0.28f * nozzleR;

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = _flameFlipbook != null;
            if (tsa.enabled)
            {
                tsa.mode = ParticleSystemAnimationMode.Grid;
                tsa.numTilesX = 4;
                tsa.numTilesY = 4;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0f),
                    new Keyframe(1f, 1f)));
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
                tsa.cycleCount = 1;
            }

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.24f, 0.94f),
                new Keyframe(1f, 0.20f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.88f, 0.94f, 1.00f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.90f, 0.14f),
                    new GradientAlphaKey(0.50f, 0.58f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _sharedWispPsMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateIonSparksPs(Transform parent, int index, float nozzleR, float recessZ, float plumeLen)
        {
            var go = new GameObject($"ArkIonSparksPs_{index}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.4f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Cone +Z aponta para -Z traseiro.

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.92f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(plumeLen * 0.65f, plumeLen * 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Max(0.05f, 0.14f * nozzleR), Mathf.Max(0.10f, 0.28f * nozzleR));
            main.gravityModifier = 0f;
            main.maxParticles = 24;
            main.startColor = Color.white;

            var em = ps.emission;
            em.rateOverTime = BaseSparkRate;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 8.0f;
            sh.radius = 0.34f * nozzleR;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(0.55f, 0.72f),
                new Keyframe(1f, 0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(LightColor, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.08f),
                    new GradientAlphaKey(0.75f, 0.56f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _sharedSparkPsMat;
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.03f;
            psr.lengthScale = 2.6f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private Light CreateClusterPointLight(string name, Vector3 localPos, float radiusRatio)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_rigRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.color = LightColor;
            light.range = BaseClusterLightRange * Mathf.Max(0.05f, radiusRatio);
            light.intensity = BaseClusterLightIntensity * Mathf.Clamp(radiusRatio, 0.35f, 1.5f);
            return light;
        }

        private Material CreateTurbineLayerMaterial(
            Shader shader,
            string name,
            float layerMode,
            bool additive,
            int renderQueue,
            float seed,
            float intensity,
            float alpha,
            float spinSpeed,
            float bladeCount,
            float machCount,
            float fresnelPower,
            float recessDepth,
            out bool isFallback)
        {
            Material mat;
            if (shader != null && shader.isSupported)
            {
                isFallback = false;
                mat = new Material(shader) { name = name };
                if (_noiseTex != null && mat.HasProperty(NoiseTexPropId))
                    mat.SetTexture(NoiseTexPropId, _noiseTex);
                if (_flowTex != null && mat.HasProperty(FlowTexPropId))
                    mat.SetTexture(FlowTexPropId, _flowTex);
                SetFloatSafe(mat, HasNoiseTexPropId, _hasRealNoisePack ? 1f : 0f);
                SetColorSafe(mat, "_CoreColor", CoreHdr);
                SetColorSafe(mat, "_OuterColor", OuterHdr);
                SetColorSafe(mat, "_WakeColor", WakeHdr);
                SetColorSafe(mat, MachColorPropId, MachHdr);
                SetFloatSafe(mat, "_LayerMode", layerMode);
                SetFloatSafe(mat, "_FlameStyle", 2f); // IonCryo: plasma ionico liso sem cortes de combustao.
                SetFloatSafe(mat, IdleIntensityPropId, intensity);
                SetFloatSafe(mat, ThrottlePropId, 1.0f);
                SetFloatSafe(mat, BoostBlendPropId, 0.0f);
                SetFloatSafe(mat, "_SpinSpeed", spinSpeed);
                SetFloatSafe(mat, "_BladeCount", bladeCount);
                SetFloatSafe(mat, "_MachCount", machCount);
                SetFloatSafe(mat, "_FresnelPower", fresnelPower);
                SetFloatSafe(mat, AlphaPropId, alpha);
                SetFloatSafe(mat, "_RecessDepth", recessDepth);
                SetFloatSafe(mat, DepthFadeDistancePropId, ArkDepthFadeDistance);
                SetFloatSafe(mat, ToneMapRollOffPropId, ArkToneMapRollOff);
                SetFloatSafe(mat, RefractEnabledPropId, 1.0f);
                SetFloatSafe(mat, RefractStrengthPropId, ArkRefractStrength);
                SetFloatSafe(mat, "_Seed", seed);
                SetFloatSafe(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
                SetFloatSafe(mat, "_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                mat.renderQueue = renderQueue;
            }
            else
            {
                isFallback = true;
                mat = CreateFallbackTransparentMaterial(name, additive, renderQueue, LightColor, alpha * 0.65f, _softDotTex);
            }
            _ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateMachRingMaterial(Shader shader, out bool isFallback)
        {
            Material mat;
            if (shader != null && shader.isSupported)
            {
                isFallback = false;
                mat = new Material(shader) { name = "Mat_ArkMachRings_Shared" };
                if (_radialGradientsTex != null && mat.HasProperty(MainTexPropId))
                    mat.SetTexture(MainTexPropId, _radialGradientsTex);
                Color c = MachHdr;
                c.a = MachBaseAlpha;
                SetColorSafe(mat, TintColorPropId, c);
                SetFloatSafe(mat, "_Mode", 3f); // BokehRing (anel supersonico fino e nitido).
                // Mantem _UseTex = 0f: VFX_SpaceCosmicParticle multiplica RGB e A quando _UseTex > 0,
                // e tex_vfx_radial_gradients guarda o anel apenas no canal G com alpha ~0.09 em r=0.72.
                SetFloatSafe(mat, "_UseTex", 0f);
                SetFloatSafe(mat, "_SpikeStrength", 0f);
                SetFloatSafe(mat, "_CoreBoost", 1.50f);
                SetFloatSafe(mat, "_Softness", 2.4f);
                SetFloatSafe(mat, DepthFadeDistancePropId, ArkDepthFadeDistance);
                SetFloatSafe(mat, SoftClipStrengthPropId, ArkMachSoftClipStrength);
                mat.renderQueue = RenderQueueMachRings;
            }
            else
            {
                isFallback = true;
                mat = CreateFallbackTransparentMaterial("Mat_ArkMachRings_Fallback", true, RenderQueueMachRings, LightColor, MachBaseAlpha * 0.55f, _softDotTex);
            }
            _ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateIonParticleMaterial(
            Shader shader,
            float mode,
            Texture2D map,
            bool useFlipbookGrid,
            float intensity,
            float alpha,
            float flickerStrength,
            float flickerSpeed,
            int renderQueue,
            string name,
            out bool isFallback)
        {
            Material mat;
            if (shader != null && shader.isSupported)
            {
                isFallback = false;
                mat = new Material(shader) { name = name };
                if (map != null && mat.HasProperty("_BaseMap"))
                    mat.SetTexture("_BaseMap", map);
                if (mat.HasProperty("_FlipbookGrid"))
                    mat.SetVector("_FlipbookGrid", useFlipbookGrid ? new Vector4(4f, 4f, 0f, 0f) : new Vector4(1f, 1f, 0f, 0f));
                SetColorSafe(mat, "_CoreColor", CoreHdr);
                SetColorSafe(mat, "_MidColor", OuterHdr);
                SetColorSafe(mat, "_TipColor", WakeHdr);
                SetFloatSafe(mat, "_Mode", mode);
                SetFloatSafe(mat, IntensityPropId, intensity);
                SetFloatSafe(mat, AlphaPropId, alpha);
                SetFloatSafe(mat, "_FlickerStrength", flickerStrength);
                SetFloatSafe(mat, "_FlickerSpeed", flickerSpeed);
                SetFloatSafe(mat, DepthFadeDistancePropId, ArkParticleDepthFadeDistance);
                SetFloatSafe(mat, ToneMapRollOffPropId, ArkParticleToneMapRollOff);
                SetFloatSafe(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
                SetFloatSafe(mat, "_DstBlend", (float)BlendMode.One);
                mat.renderQueue = renderQueue;
            }
            else
            {
                isFallback = true;
                mat = CreateFallbackTransparentMaterial(name + "_Fallback", true, renderQueue, OuterHdr, alpha * 0.72f, map ?? _softDotTex);
            }
            _ownedMaterials.Add(mat);
            return mat;
        }

        private static Material CreateFallbackTransparentMaterial(
            string name,
            bool additive,
            int renderQueue,
            Color rgb,
            float alpha,
            Texture2D tex)
        {
            Shader fb = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(fb) { name = name };
            Color c = new Color(rgb.r, rgb.g, rgb.b, Mathf.Clamp01(alpha));
            SetColorSafe(mat, BaseColorPropId, c);
            SetColorSafe(mat, ColorPropId, c);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private static void UpdateTurbineLayerMaterial(
            Material mat,
            bool isFallback,
            float alpha,
            float intensity,
            Color machHdr,
            float throttle,
            float boostBlend)
        {
            if (mat == null) return;
            if (isFallback)
            {
                Color c = new Color(LightColor.r, LightColor.g, LightColor.b, Mathf.Clamp01(alpha * 0.65f));
                SetColorSafe(mat, BaseColorPropId, c);
                SetColorSafe(mat, ColorPropId, c);
                return;
            }
            SetFloatSafe(mat, AlphaPropId, Mathf.Clamp(alpha, 0f, 1.5f));
            SetFloatSafe(mat, IdleIntensityPropId, Mathf.Clamp(intensity, 0f, 2.8f));
            SetColorSafe(mat, MachColorPropId, machHdr);
            SetFloatSafe(mat, ThrottlePropId, Mathf.Clamp(throttle, 0f, 2.0f));
            SetFloatSafe(mat, BoostBlendPropId, Mathf.Clamp01(boostBlend));
        }

        private static void AttachMeshRenderer(GameObject go, Mesh mesh, Material mat)
        {
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private Texture2D TrackTexture(Texture2D tex)
        {
            if (tex != null) _ownedTextures.Add(tex);
            return tex;
        }

        private Mesh TrackMesh(Mesh mesh)
        {
            if (mesh != null) _ownedMeshes.Add(mesh);
            return mesh;
        }

        private static void SetFloatSafe(Material mat, string propertyName, float value)
        {
            if (mat != null && mat.HasProperty(propertyName))
                mat.SetFloat(propertyName, value);
        }

        private static void SetFloatSafe(Material mat, int propertyId, float value)
        {
            if (mat != null && mat.HasProperty(propertyId))
                mat.SetFloat(propertyId, value);
        }

        private static void SetColorSafe(Material mat, string propertyName, Color value)
        {
            if (mat != null && mat.HasProperty(propertyName))
                mat.SetColor(propertyName, value);
        }

        private static void SetColorSafe(Material mat, int propertyId, Color value)
        {
            if (mat != null && mat.HasProperty(propertyId))
                mat.SetColor(propertyId, value);
        }

        private static Texture2D BuildSeamlessTurbulenceTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "ArkThrusterTurbulence",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float a = u * Mathf.PI * 2f;
                    float b = v * Mathf.PI * 2f;
                    float n = 0.5f
                              + 0.25f * Mathf.Sin(a * 2f + Mathf.Cos(b * 3f))
                              + 0.15f * Mathf.Sin(b * 5f - Mathf.Sin(a * 4f + 0.7f))
                              + 0.10f * Mathf.Cos(a * 7f + b * 6f + 1.3f);
                    byte val = (byte)Mathf.Clamp(Mathf.RoundToInt(n * 255f), 0, 255);
                    px[y * size + x] = new Color32(val, val, val, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildSoftRadialDotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "ArkThrusterSoftDot",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, 2.2f);
                    byte av = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                    px[y * size + x] = new Color32(255, 255, 255, av);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Disco procedural voltado para -Z (32 segmentos) para a iris interna recuada.</summary>
        private static Mesh BuildSoftIrisDiscMesh(int segs)
        {
            var verts = new Vector3[segs + 1];
            var norms = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            norms[0] = Vector3.back;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segs; i++)
            {
                float ang = (float)i / segs * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                verts[i + 1] = new Vector3(c, s, 0f);
                norms[i + 1] = Vector3.back;
                uvs[i + 1] = new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f);

                int next = (i + 1) % segs;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "AAA_ArkThrusterIrisDiscMesh" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float EvaluateDeLavalPlumeRadius(float v)
        {
            v = Mathf.Clamp01(v);
            if (v < 0.06f)
            {
                // Convergencia suave dentro da campana ate a garganta sonica.
                float t = v / 0.06f;
                float s = t * t * (3f - 2f * t);
                return Mathf.Lerp(0.86f, 0.78f, s);
            }
            if (v < 0.18f)
            {
                // Expansao supersonica divergente logo apos o labio metalico.
                float t = (v - 0.06f) / 0.12f;
                float s = t * t * (3f - 2f * t);
                return Mathf.Lerp(0.78f, 1.00f, s);
            }
            {
                // Afunilamento longo e continuo (C1 em v=0.18) ate ponta fina de plasma.
                float t = (v - 0.18f) / 0.82f;
                float s = t * t * (3f - 2f * t);
                return Mathf.Lerp(1.00f, 0.025f, Mathf.Pow(s, 0.72f));
            }
        }

        /// <summary>
        /// Malha procedural De Laval convergente-divergente ao longo de -Z (32 radial x 18 aneis, z = 0..-1, uv.y = 0..1):
        /// garganta 0.86 -> 0.78 (v = 0.06), expansao suave ate 1.00 (v = 0.18) e afunilamento ate 0.025 na ponta.
        /// </summary>
        private static Mesh BuildCapitalPlumeMesh(int radial, int rings)
        {
            int vCount = (rings + 1) * (radial + 1);
            var verts = new Vector3[vCount];
            var norms = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[rings * radial * 6];

            const float eps = 0.005f;
            int idx = 0;
            for (int ry = 0; ry <= rings; ry++)
            {
                float v = (float)ry / rings;
                float rad = EvaluateDeLavalPlumeRadius(v);
                float vPrev = Mathf.Max(0f, v - eps);
                float vNext = Mathf.Min(1f, v + eps);
                float drDv = (EvaluateDeLavalPlumeRadius(vNext) - EvaluateDeLavalPlumeRadius(vPrev)) / Mathf.Max(0.0001f, vNext - vPrev);
                float nz = Mathf.Clamp(drDv, -1.5f, 1.5f);

                float z = -v;
                for (int rx = 0; rx <= radial; rx++)
                {
                    float u = (float)rx / radial;
                    float ang = u * Mathf.PI * 2f;
                    float c = Mathf.Cos(ang);
                    float s = Mathf.Sin(ang);
                    verts[idx] = new Vector3(c * rad, s * rad, z);
                    norms[idx] = new Vector3(c, s, nz).normalized;
                    uvs[idx] = new Vector2(u, v);
                    idx++;
                }
            }

            int ti = 0;
            int stride = radial + 1;
            for (int ry = 0; ry < rings; ry++)
            {
                for (int rx = 0; rx < radial; rx++)
                {
                    int a = ry * stride + rx;
                    int b = a + 1;
                    int c = (ry + 1) * stride + rx;
                    int d = c + 1;
                    tris[ti++] = a;
                    tris[ti++] = c;
                    tris[ti++] = b;
                    tris[ti++] = b;
                    tris[ti++] = c;
                    tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "AAA_ArkThrusterPlumeMesh" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Quad unitario de raio 1 (-1..+1) voltado para -Z para os aneis de compressao Mach.</summary>
        private static Mesh BuildMachRingQuadMesh()
        {
            var mesh = new Mesh { name = "AAA_ArkThrusterMachQuadMesh" };
            mesh.vertices = new[]
            {
                new Vector3(-1f, -1f, 0f),
                new Vector3( 1f, -1f, 0f),
                new Vector3( 1f,  1f, 0f),
                new Vector3(-1f,  1f, 0f)
            };
            mesh.normals = new[]
            {
                Vector3.back,
                Vector3.back,
                Vector3.back,
                Vector3.back
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.colors = new[]
            {
                Color.white,
                Color.white,
                Color.white,
                Color.white
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
