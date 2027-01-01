using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.ConstructionVfx
{
    /// <summary>
    /// Shared 7-layer AAA Construction &amp; Upgrade VFX Rig used across:
    /// - Planetary Conquest RTS (<c>SquadEntityView</c>, ANU &amp; Archon, initial build &amp; Lv1-&gt;5 upgrades)
    /// - Terra Nova (<c>PlanetSurfaceRenderer</c> / <c>BaseBuildModeController</c>, colony/module upgrades &amp; placement)
    ///
    /// Layers:
    /// 1. Volumetric billowing smoke/dust plume (<c>VFX_HangarForgeSmoke</c> + 4x4 flipbook)
    /// 2. Electric welding lightning arcs (<c>VFX_FractalLightningArc</c> 4x2 flipbook quads + procedural bolts)
    /// 3. Piercing volumetric god-ray fan crown (<c>build_ray_fan_crown</c>)
    /// 4. Hot welding spark fountain &amp; rising embers (stretched billboard ParticleSystem, gravity=1.8)
    /// 5. Modular sci-fi scaffold cage (<c>URP/Lit</c>) &amp; energy dome ribs (<c>VFX_EnergyFresnel</c>)
    /// 6. Spinning ground hazard/runic seal (<c>VFX_GroundRuneDecal</c> at y=0.04m)
    /// 7. Sustained flicker point light via <c>VfxDynamicLightPool</c> + subtle hydraulic pulse recommendation
    ///
    /// Completion finale (2.6s): expanding ShockwaveRing, radial dust wave, god-ray flash, 36-spark fountain,
    /// dynamic flash light, and completion SFX cue.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ConstructionUpgradeVfxRig : MonoBehaviour
    {
        public const float CompletionDurationSeconds = 2.6f;

        private const string RigObjectName = "_ConstructionUpgradeVfxRig";
        private const string OneShotObjectName = "_ConstructionOneShotVfx";

        private const string SmokeShaderResourcePath = "Shaders/VFX/VFX_HangarForgeSmoke";
        private const string SmokeShaderName = "PlanetDiscover/VFX/HangarForgeSmoke";
        private const string LightningShaderResourcePath = "Shaders/VFX/VFX_FractalLightningArc";
        private const string LightningShaderName = "PlanetDiscover/VFX/FractalLightningArc";
        private const string FresnelShaderResourcePath = "Shaders/VFX/VFX_EnergyFresnel";
        private const string FresnelShaderName = "PlanetDiscover/VFX/EnergyFresnel";
        private const string GroundSealShaderResourcePath = "Shaders/VFX/VFX_GroundRuneDecal";
        private const string GroundSealShaderName = "PlanetDiscover/VFX/GroundRuneDecal";
        private const string ShockwaveShaderResourcePath = "Shaders/VFX/VFX_ShockwaveRing";
        private const string ShockwaveShaderName = "PlanetDiscover/VFX/ShockwaveRing";

        private const string TexSmokePath = "Textures/VFX/Construction/vfx_build_smoke_4x4";
        private const string TexLightningPath = "Textures/VFX/Construction/vfx_build_lightning_4x2";
        private const string TexGodRaysPath = "Textures/VFX/Construction/vfx_build_godrays";
        private const string TexSparkPath = "Textures/VFX/Construction/vfx_build_spark_streak";
        private const string TexGroundSealPath = "Textures/VFX/Construction/vfx_build_ground_seal";
        private const string TexShockwavePath = "Textures/VFX/vfx_07b_shockwave_ring";
        private const string TexFallbackSmokePath = "Textures/VFX/smoke_4x4";
        private const string TexFallbackNoiseSmokePath = "Textures/VFX/vfx_03_smoke_dissolve";
        private const string TexFallbackNoiseVoronoiPath = "Textures/VFX/vfx_02_voronoi_energy";
        private const string TexFallbackNoiseLightningPath = "Textures/VFX/vfx_04_lightning_arc";
        private const string TexFallbackAnuCirclePath = "Textures/VFX/vfx_05_anu_circle";
        private const string TexFallbackStreakPath = "Textures/VFX/vfx_01b_pierce_streak";

        private const string ModelScaffoldPath = "Models/ConstructionVfx/build_scaffold_cage";
        private const string ModelDomeRibsPath = "Models/ConstructionVfx/build_energy_dome_ribs";
        private const string ModelRayCrownPath = "Models/ConstructionVfx/build_ray_fan_crown";

        private const int LightningQuadPoolCount = 3;
        private const int LightningBoltPoolCount = 2;
        private const int BoltSegmentCount = 10;
        private const int CompletionSparkCount = 36;
        private const int CompletionDustCount = 20;

        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropAccentColor = Shader.PropertyToID("_AccentColor");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int PropEmissionPower = Shader.PropertyToID("_EmissionPower");
        private static readonly int PropFresnelPower = Shader.PropertyToID("_FresnelPower");
        private static readonly int PropScrollSpeed = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int PropTiling = Shader.PropertyToID("_Tiling");
        private static readonly int PropMetallic = Shader.PropertyToID("_Metallic");
        private static readonly int PropSmoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropDissolve = Shader.PropertyToID("_Dissolve");
        private static readonly int PropSpinSpeed = Shader.PropertyToID("_SpinSpeed");
        private static readonly int PropPulseSpeed = Shader.PropertyToID("_PulseSpeed");
        private static readonly int PropDistortStrength = Shader.PropertyToID("_DistortStrength");
        private static readonly int PropFlipbookGrid = Shader.PropertyToID("_FlipbookGrid");
        private static readonly int PropSmokeShadowColor = Shader.PropertyToID("_SmokeShadowColor");
        private static readonly int PropSmokeLitColor = Shader.PropertyToID("_SmokeLitColor");
        private static readonly int PropUnderGlowColor = Shader.PropertyToID("_UnderGlowColor");
        private static readonly int PropForgeCenterXZ = Shader.PropertyToID("_ForgeCenterXZ");
        private static readonly int PropPoolSurfaceY = Shader.PropertyToID("_PoolSurfaceY");
        private static readonly int PropGlowFadeHeight = Shader.PropertyToID("_GlowFadeHeight");
        private static readonly int PropGlowRadius = Shader.PropertyToID("_GlowRadius");
        private static readonly int PropGlowStrength = Shader.PropertyToID("_GlowStrength");
        private static readonly int PropSoftParticleFade = Shader.PropertyToID("_SoftParticleFade");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");
        private static readonly int PropUseFlipbook = Shader.PropertyToID("_UseFlipbook");
        private static readonly int PropFlipbookCols = Shader.PropertyToID("_FlipbookCols");
        private static readonly int PropFlipbookRows = Shader.PropertyToID("_FlipbookRows");
        private static readonly int PropFlipbookFps = Shader.PropertyToID("_FlipbookFps");
        private static readonly int PropFlipbookSeed = Shader.PropertyToID("_FlipbookSeed");
        private static readonly int PropSurface = Shader.PropertyToID("_Surface");
        private static readonly int PropBlend = Shader.PropertyToID("_Blend");
        private static readonly int PropSrcBlend = Shader.PropertyToID("_SrcBlend");
        private static readonly int PropDstBlend = Shader.PropertyToID("_DstBlend");
        private static readonly int PropZWrite = Shader.PropertyToID("_ZWrite");
        private static readonly int PropCull = Shader.PropertyToID("_Cull");
        private static readonly int PropCoreWidth = Shader.PropertyToID("_CoreWidth");
        private static readonly int PropFlickerHz = Shader.PropertyToID("_FlickerHz");
        private static readonly int PropTravelStart = Shader.PropertyToID("_TravelStart");
        private static readonly int PropTravelEnd = Shader.PropertyToID("_TravelEnd");

        private static Texture2D _fallbackSoftDisc;
        private static Mesh _sharedUnitQuadXY;
        private static Mesh _sharedUnitQuadXZ;

        private sealed class ArcQuadSlot
        {
            public Transform Tr;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private sealed class ArcBoltSlot
        {
            public LineRenderer Lr;
            public MaterialPropertyBlock Mpb;
            public Vector3 StartLocal;
            public Vector3 EndLocal;
            public float Elapsed;
            public float Duration;
            public float ReseedTimer;
            public float BaseWidth;
            public bool Active;
        }

        private readonly List<Material> _runtimeMaterials = new List<Material>(12);
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>(6);
        private readonly List<MeshRenderer> _scaffoldRenderers = new List<MeshRenderer>(4);
        private readonly List<MeshRenderer> _domeRenderers = new List<MeshRenderer>(4);
        private readonly List<MeshRenderer> _rayRenderers = new List<MeshRenderer>(4);
        private readonly ArcQuadSlot[] _arcQuads = new ArcQuadSlot[LightningQuadPoolCount];
        private readonly ArcBoltSlot[] _arcBolts = new ArcBoltSlot[LightningBoltPoolCount];
        private readonly Vector3[] _boltPointsScratch = new Vector3[BoltSegmentCount + 1];

        private ConstructionUpgradeSfxPlayer _sfx;
        private ConstructionVfxTheme _theme = ConstructionVfxTheme.AnuGoldenCyan;
        private ConstructionVfxPalette _palette = ConstructionVfxPalette.AnuGoldenCyan;

        private float _footprintRadius = 2.0f;
        private float _height = 4.0f;
        private int _layer;
        private bool _isUpgrade;
        private bool _active;
        private bool _isPaused;
        private bool _wasPausedLastFrame;
        private float _progress01;
        private bool _built;

        // Layer 1: billowing smoke plume
        private ParticleSystem _smokePs;
        private Material _smokeMat;
        private bool _smokeUsesCustomShader;

        // Layer 2: electric welding arcs
        private Material _lightningMat;
        private bool _lightningUsesCustomShader;
        private Texture2D _texLightning;
        private Texture2D _texNoiseLightning;
        private float _nextArcCooldown = 0.25f;
        private float _lightArcSurge;

        // Layer 3: volumetric piercing god-ray crown
        private Transform _rayPivot;
        private Transform _rayFit;
        private Vector3 _rayBaseScale = Vector3.one;
        private Material _rayMat;
        private MaterialPropertyBlock _rayMpb;
        private float _rayAngle;

        // Layer 4: hot welding spark fountain &amp; rising embers
        private ParticleSystem _sparkPs;
        private Material _sparkMat;

        // Layer 5: modular scaffold cage &amp; energy dome ribs
        private Transform _scaffoldPivot;
        private Transform _scaffoldFit;
        private Vector3 _scaffoldBaseScale = Vector3.one;
        private Material _scaffoldMat;
        private MaterialPropertyBlock _scaffoldMpb;
        private Transform _domePivot;
        private Transform _domeFit;
        private Vector3 _domeBaseScale = Vector3.one;
        private Material _domeMat;
        private MaterialPropertyBlock _domeMpb;
        private bool _domeUsesCustomShader;
        private float _scaffoldDeploy01;

        // Layer 6: spinning ground hazard/runic seal
        private Transform _sealTr;
        private MeshRenderer _sealMr;
        private Material _sealMat;
        private MaterialPropertyBlock _sealMpb;
        private bool _sealUsesCustomShader;
        private float _sealYawDeg;

        // Layer 7: sustained flicker light &amp; pulse timing
        private VfxDynamicLightPool.SustainedLightHandle _sustainedLight;
        private float _activeTime;

        // Completion finale
        private Transform _shockwaveTr;
        private MeshRenderer _shockwaveMr;
        private Material _shockwaveMat;
        private MaterialPropertyBlock _shockwaveMpb;
        private bool _shockwaveUsesCustomShader;
        private ParticleSystem _dustWavePs;
        private Material _dustWaveMat;
        private bool _playingCompletion;
        private float _completionElapsed;
        private Action _onCompletionFinished;

        // One-shot helper state (used by Terra Nova building placement)
        private bool _oneShotMode;
        private bool _autoDestroyAfterCompletion;
        private float _oneShotActiveDuration = 2.6f;
        private float _oneShotElapsed;

        public ConstructionVfxTheme Theme => _theme;
        public float FootprintRadius => _footprintRadius;
        public float Height => _height;
        public int AssignedLayer => _layer;
        public bool IsActive => _active;
        public bool IsPlayingCompletionBurst => _playingCompletion;
        public float RecommendedVerticalPulseOffset { get; private set; }
        public float RecommendedSquashScaleY { get; private set; } = 1f;

        /// <summary>
        /// Gets an existing <see cref="ConstructionUpgradeVfxRig"/> attached to <paramref name="target"/>
        /// or creates a dedicated child rig object, then configures scale, theme, layer, and mode.
        /// </summary>
        public static ConstructionUpgradeVfxRig AttachOrGet(
            Transform target,
            float footprintRadius,
            float height,
            ConstructionVfxTheme theme,
            int layer,
            bool isUpgrade)
        {
            if (target == null) return null;

            ConstructionUpgradeVfxRig rig = null;
            Transform existing = target.Find(RigObjectName);
            if (existing != null)
                rig = existing.GetComponent<ConstructionUpgradeVfxRig>();

            if (rig == null)
                rig = target.GetComponentInChildren<ConstructionUpgradeVfxRig>(true);

            if (rig == null)
            {
                var go = new GameObject(RigObjectName);
                go.transform.SetParent(target, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                rig = go.AddComponent<ConstructionUpgradeVfxRig>();
            }

            rig.Configure(footprintRadius, height, theme, layer, isUpgrade);
            return rig;
        }

        /// <summary>
        /// Spawns a self-contained one-shot build burst (ideal for Terra Nova building placement):
        /// plays active smoke, welding arcs, god-rays, scaffold, and ground seal for
        /// <paramref name="activeDurationSeconds"/>, then executes the 2.6s completion burst and self-destructs.
        /// </summary>
        public static ConstructionUpgradeVfxRig SpawnOneShotBuildBurst(
            Transform parent,
            Vector3 localPos,
            float footprintRadius,
            float height,
            ConstructionVfxTheme theme,
            int layer,
            float activeDurationSeconds = 2.6f)
        {
            var go = new GameObject(OneShotObjectName);
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var rig = go.AddComponent<ConstructionUpgradeVfxRig>();
            rig._oneShotMode = true;
            rig._autoDestroyAfterCompletion = true;
            rig._oneShotActiveDuration = Mathf.Max(0.25f, activeDurationSeconds);
            rig._oneShotElapsed = 0f;
            rig.Configure(footprintRadius, height, theme, layer, isUpgrade: false);
            rig.SetState(active: true, progress01: 0.04f, isUpgrade: false, isPaused: false);
            return rig;
        }

        /// <summary>
        /// Reconfigures dimensions, theme palette, upgrade flag, and recursively applies
        /// <paramref name="layer"/> to every child GameObject, renderer, particle system, line renderer, and light.
        /// </summary>
        public void Configure(
            float footprintRadius,
            float height,
            ConstructionVfxTheme theme,
            int layer,
            bool isUpgrade)
        {
            _footprintRadius = Mathf.Max(0.45f, footprintRadius);
            _height = Mathf.Max(0.75f, height);
            _theme = theme;
            _palette = ConstructionVfxPalette.For(theme);
            _layer = Mathf.Clamp(layer, 0, 31);
            _isUpgrade = isUpgrade;

            EnsureSfxPlayer();
            EnsureBuilt();
            ApplyConfiguration();
            ApplyLayerRecursive(_layer);
        }

        /// <summary>
        /// Smoothly updates all 7 construction/upgrade layers based on activity, progress (0..1),
        /// upgrade emphasis, and pause state.
        /// </summary>
        public void SetState(bool active, float progress01, bool isUpgrade, bool isPaused)
        {
            if (!_built)
                Configure(_footprintRadius, _height, _theme, _layer, isUpgrade);

            float clampedProgress = Mathf.Clamp01(progress01);
            bool starting = active && !_active && !_playingCompletion;
            bool stopping = !active && _active && !_playingCompletion;

            _isUpgrade = isUpgrade;
            _isPaused = isPaused;
            _progress01 = clampedProgress;

            if (_playingCompletion)
            {
                if (_isPaused != _wasPausedLastFrame)
                {
                    SyncPauseState(_isPaused);
                    _wasPausedLastFrame = _isPaused;
                }
                return;
            }

            _active = active;

            if (starting)
            {
                _activeTime = 0f;
                _nextArcCooldown = UnityEngine.Random.Range(0.12f, 0.34f);
                _scaffoldDeploy01 = Mathf.Max(_scaffoldDeploy01, clampedProgress >= 0.12f ? 1f : clampedProgress / 0.12f);
                if (!isPaused)
                    _sfx?.PlayStart();
                AcquireOrUpdateSustainedLight(1f);
                if (_smokePs != null && !_smokePs.isPlaying) _smokePs.Play();
                if (_sparkPs != null && !_sparkPs.isPlaying) _sparkPs.Play();
                UpdateSmokeDensityAndAnchor(clampedProgress);
                UpdateSparkEmissionRate(clampedProgress);
                SetVisualRootsEnabled(true);
            }
            else if (stopping)
            {
                HideAllActiveVisualsImmediate(stopParticlesAndClear: false);
                ReleaseSustainedLight();
                ResetPulseRecommendations();
            }

            _sfx?.SetLoopActive(_active, _isPaused);

            if (_isPaused != _wasPausedLastFrame)
            {
                SyncPauseState(_isPaused);
                _wasPausedLastFrame = _isPaused;
            }

            if (_active)
            {
                UpdateSmokeDensityAndAnchor(_progress01);
                UpdateSparkEmissionRate(_progress01);
                UpdateScaffoldAndDomeVisuals(0f);
                UpdateGroundSealVisuals(0f);
                UpdateGodRayVisuals(0f, completionFlashT: -1f);
            }
        }

        /// <summary>
        /// Fires the 2.6-second celebratory completion finale: shockwave ring, radial clearing dust wave,
        /// rising god-ray flash, 36-spark upward fountain, pooled dynamic flash light, and completion SFX.
        /// Self-destructs afterward only if spawned via <see cref="SpawnOneShotBuildBurst"/>.
        /// </summary>
        public void PlayCompletionBurst(Action onFinished = null)
        {
            if (!_built)
                Configure(_footprintRadius, _height, _theme, _layer, _isUpgrade);

            _onCompletionFinished = onFinished;
            _active = false;
            _oneShotMode = false;
            _playingCompletion = true;
            _completionElapsed = 0f;
            _progress01 = 1f;
            _lightArcSurge = 0f;

            ResetPulseRecommendations();
            HideArcPoolsImmediate();
            ReleaseSustainedLight();

            if (_smokePs != null)
            {
                var em = _smokePs.emission;
                em.rateOverTime = 0f;
                _smokePs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            if (_sparkPs != null)
            {
                var em = _sparkPs.emission;
                em.rateOverTime = 0f;
                if (!_sparkPs.isPlaying) _sparkPs.Play();
                EmitCompletionSparkFountain();
            }

            if (_dustWavePs != null)
            {
                if (_dustWaveMat != null && _smokeUsesCustomShader)
                {
                    Vector3 wp = transform.position;
                    if (_dustWaveMat.HasProperty(PropForgeCenterXZ))
                        _dustWaveMat.SetVector(PropForgeCenterXZ, new Vector4(wp.x, wp.z, 0f, 0f));
                    if (_dustWaveMat.HasProperty(PropPoolSurfaceY))
                        _dustWaveMat.SetFloat(PropPoolSurfaceY, wp.y);
                    if (_dustWaveMat.HasProperty(PropOpacity))
                        _dustWaveMat.SetFloat(PropOpacity, 0.82f);
                }
                _dustWavePs.gameObject.SetActive(true);
                _dustWavePs.Clear();
                _dustWavePs.Play();
                EmitCompletionDustWave();
            }

            if (_shockwaveTr != null)
            {
                _shockwaveTr.gameObject.SetActive(true);
                _shockwaveTr.localPosition = new Vector3(0f, 0.06f, 0f);
                float startDiam = _footprintRadius * 1.10f;
                _shockwaveTr.localScale = new Vector3(startDiam, startDiam, 1f);
                UpdateShockwaveMaterial(0f);
            }

            if (_rayPivot != null)
                _rayPivot.gameObject.SetActive(true);

            UpdateGodRayVisuals(0f, completionFlashT: 0f);

            float flashRange = Mathf.Clamp(_footprintRadius * 5.0f + 4.0f, 6.0f, 18.0f);
            VfxDynamicLightPool.SpawnFlashLight(
                transform.position + Vector3.up * (_height * 0.45f),
                _palette.FlashLightColor,
                peakIntensity: _isUpgrade ? 13.5f : 11.0f,
                range: flashRange,
                duration: 0.44f,
                flickerAmp: 0.14f);

            _sfx?.SetLoopActive(false, false);
            _sfx?.PlayComplete();

            SyncPauseState(_isPaused);
            ApplyLayerRecursive(_layer);
        }

        private void Awake()
        {
            EnsureSfxPlayer();
        }

        private void Update()
        {
            if (!_built) return;

            if (_isPaused)
            {
                if (_active)
                    AcquireOrUpdateSustainedLight(0.35f);
                _sfx?.RefreshVolume(paused: true);
                return;
            }

            float dt = Time.deltaTime > 0f
                ? Mathf.Min(Time.deltaTime, 0.05f)
                : Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (dt <= 0f) return;

            if (_oneShotMode && _active && !_playingCompletion)
            {
                _oneShotElapsed += dt;
                float p = Mathf.Clamp01(_oneShotElapsed / Mathf.Max(0.25f, _oneShotActiveDuration));
                _progress01 = p;
                if (p >= 1f)
                {
                    PlayCompletionBurst();
                    return;
                }
            }

            if (_playingCompletion)
            {
                TickCompletionBurst(dt);
                return;
            }

            if (!_active)
            {
                ResetPulseRecommendations();
                return;
            }

            _activeTime += dt;
            _sfx?.RefreshVolume(paused: false);

            // Smooth deploy/retract envelope of scaffold frame.
            float targetDeploy = ComputeScaffoldEnvelope(_progress01);
            _scaffoldDeploy01 = Mathf.MoveTowards(_scaffoldDeploy01, targetDeploy, dt * 3.8f);

            UpdateSmokeDensityAndAnchor(_progress01);
            UpdateSparkEmissionRate(_progress01);
            TickLightningArcs(dt);
            UpdateScaffoldAndDomeVisuals(dt);
            UpdateGroundSealVisuals(dt);
            UpdateGodRayVisuals(dt, completionFlashT: -1f);
            UpdateHydraulicPulseRecommendations();

            _lightArcSurge = Mathf.MoveTowards(_lightArcSurge, 0f, dt * 7.5f);
            float crescendoBoost = _progress01 >= 0.75f
                ? Mathf.Lerp(1.0f, 1.35f, (_progress01 - 0.75f) / 0.25f)
                : 1.0f;
            float fadeOut = _progress01 >= 0.90f
                ? Mathf.Clamp01(1f - (_progress01 - 0.90f) / 0.10f)
                : 1.0f;
            float upgradeBoost = _isUpgrade ? 1.15f : 1.0f;
            AcquireOrUpdateSustainedLight((crescendoBoost * upgradeBoost + _lightArcSurge) * fadeOut);
        }

        private void LateUpdate()
        {
            if (!_built) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            for (int i = 0; i < _arcQuads.Length; i++)
            {
                var q = _arcQuads[i];
                if (q == null || !q.Active || q.Tr == null) continue;
                Vector3 toCam = cam.transform.position - q.Tr.position;
                if (toCam.sqrMagnitude > 0.0001f)
                    q.Tr.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
            }
        }

        private void OnDisable()
        {
            ReleaseSustainedLight();
            _sfx?.StopAll();
            ResetPulseRecommendations();
        }

        private void OnDestroy()
        {
            ReleaseSustainedLight();
            _sfx?.Dispose();
            _sfx = null;
            _onCompletionFinished = null;

            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null)
                    SafeDestroy(_runtimeMaterials[i]);
            }
            _runtimeMaterials.Clear();

            for (int i = 0; i < _runtimeMeshes.Count; i++)
            {
                if (_runtimeMeshes[i] != null)
                    SafeDestroy(_runtimeMeshes[i]);
            }
            _runtimeMeshes.Clear();
        }

        // ------------------------------------------------------------------ Build &amp; Configure

        private void EnsureSfxPlayer()
        {
            if (_sfx == null)
                _sfx = new ConstructionUpgradeSfxPlayer(transform);
            else
                _sfx.SetHost(transform);
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            _texLightning = LoadTextureOrNull(TexLightningPath) ?? LoadTextureOrNull(TexFallbackNoiseLightningPath);
            _texNoiseLightning = LoadTextureOrNull(TexFallbackNoiseLightningPath) ?? _texLightning;

            BuildSmokeLayer();
            BuildLightningLayer();
            BuildGodRayLayer();
            BuildSparkLayer();
            BuildScaffoldAndDomeLayers();
            BuildGroundSealLayer();
            BuildCompletionLayer();
            HideAllActiveVisualsImmediate(stopParticlesAndClear: true);
        }

        private void BuildSmokeLayer()
        {
            var go = new GameObject("Layer1_SmokePlume");
            go.transform.SetParent(transform, false);
            _smokePs = go.AddComponent<ParticleSystem>();
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.renderMode = ParticleSystemRenderMode.Billboard;

            Shader custom = LoadShaderSafe(SmokeShaderResourcePath, SmokeShaderName);
            _smokeUsesCustomShader = custom != null;
            Shader sh = custom
                        ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Sprites/Default");

            _smokeMat = TrackMaterial(new Material(sh) { name = "Mat_ConstructionSmoke" });
            Texture2D smokeTex = LoadTextureOrNull(TexSmokePath)
                                 ?? LoadTextureOrNull(TexFallbackSmokePath)
                                 ?? GetFallbackSoftDisc();
            SetMaterialTexture(_smokeMat, smokeTex, setBaseMap: true, setMainTex: true);
            if (!_smokeUsesCustomShader)
                ConfigureUrpTransparentFallback(_smokeMat, additive: false, smokeTex);
            psr.sharedMaterial = _smokeMat;

            var main = _smokePs.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.35f, 2.35f);
            main.maxParticles = 64;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;

            var em = _smokePs.emission;
            em.rateOverTime = 0f;

            var shape = _smokePs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.radiusThickness = 0.45f;

            var vel = _smokePs.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalOffsetX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalOffsetY = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalOffsetZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.radial = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.speedModifier = new ParticleSystem.MinMaxCurve(1f, 1f);

            var sizeLife = _smokePs.sizeOverLifetime;
            sizeLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.42f, 1.05f),
                new Keyframe(1f, 1.38f));
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var rotLife = _smokePs.rotationOverLifetime;
            rotLife.enabled = true;
            rotLife.z = new ParticleSystem.MinMaxCurve(-0.42f, 0.42f);

            var colLife = _smokePs.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.92f, 0.92f, 0.92f), 0f),
                    new GradientColorKey(Color.white, 0.55f),
                    new GradientColorKey(new Color(0.75f, 0.75f, 0.78f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.84f, 0.16f),
                    new GradientAlphaKey(0.68f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLife.color = grad;

            var sheet = _smokePs.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.cycleCount = 1;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
        }

        private void BuildLightningLayer()
        {
            var root = new GameObject("Layer2_LightningArcs");
            root.transform.SetParent(transform, false);

            Shader custom = LoadShaderSafe(LightningShaderResourcePath, LightningShaderName);
            _lightningUsesCustomShader = custom != null;
            Shader sh = custom
                        ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default");

            _lightningMat = TrackMaterial(new Material(sh) { name = "Mat_ConstructionLightning" });
            if (_texLightning != null)
                SetMaterialTexture(_lightningMat, _texLightning, setBaseMap: true, setMainTex: true);
            if (_lightningUsesCustomShader)
            {
                if (_texNoiseLightning != null && _lightningMat.HasProperty(PropNoiseTex))
                    _lightningMat.SetTexture(PropNoiseTex, _texNoiseLightning);
                if (_lightningMat.HasProperty(PropCoreWidth))
                    _lightningMat.SetFloat(PropCoreWidth, 0.22f);
                if (_lightningMat.HasProperty(PropFlickerHz))
                    _lightningMat.SetFloat(PropFlickerHz, 26f);
                if (_lightningMat.HasProperty(PropTravelStart))
                    _lightningMat.SetFloat(PropTravelStart, 0f);
                if (_lightningMat.HasProperty(PropTravelEnd))
                    _lightningMat.SetFloat(PropTravelEnd, 1f);
            }
            else
            {
                ConfigureUrpTransparentFallback(_lightningMat, additive: true, _texLightning ?? GetFallbackSoftDisc());
            }

            Mesh quadMesh = GetSharedUnitQuadXY();
            for (int i = 0; i < _arcQuads.Length; i++)
            {
                var qGo = new GameObject($"ArcFlipbook_{i}");
                qGo.transform.SetParent(root.transform, false);
                var mf = qGo.AddComponent<MeshFilter>();
                mf.sharedMesh = quadMesh;
                var mr = qGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _lightningMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                qGo.SetActive(false);

                _arcQuads[i] = new ArcQuadSlot
                {
                    Tr = qGo.transform,
                    Mr = mr,
                    Mpb = new MaterialPropertyBlock()
                };
            }

            for (int i = 0; i < _arcBolts.Length; i++)
            {
                var bGo = new GameObject($"WeldBolt_{i}");
                bGo.transform.SetParent(root.transform, false);
                var lr = bGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.alignment = LineAlignment.View;
                lr.textureMode = LineTextureMode.Stretch;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.numCapVertices = 2;
                lr.sharedMaterial = _lightningMat;
                lr.positionCount = BoltSegmentCount + 1;
                bGo.SetActive(false);

                _arcBolts[i] = new ArcBoltSlot
                {
                    Lr = lr,
                    Mpb = new MaterialPropertyBlock()
                };
            }
        }

        private void BuildGodRayLayer()
        {
            _rayPivot = new GameObject("Layer3_GodRayCrown").transform;
            _rayPivot.SetParent(transform, false);
            _rayPivot.localPosition = new Vector3(0f, 0.02f, 0f);

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Sprites/Default");
            _rayMat = TrackMaterial(new Material(sh) { name = "Mat_ConstructionGodRays" });
            Texture2D tex = LoadTextureOrNull(TexGodRaysPath)
                            ?? LoadTextureOrNull(TexFallbackStreakPath)
                            ?? GetFallbackSoftDisc();
            ConfigureUrpTransparentFallback(_rayMat, additive: true, tex);
            _rayMat.renderQueue = (int)RenderQueue.Transparent + 25;
            _rayMpb = new MaterialPropertyBlock();

            GameObject modelPrefab = Resources.Load<GameObject>(ModelRayCrownPath);
            GameObject instance = modelPrefab != null ? Instantiate(modelPrefab) : null;
            if (instance != null)
            {
                instance.name = "RayCrownModel";
                StripNonVisualComponents(instance);
            }
            else
            {
                instance = CreateProceduralMeshObject("RayCrownFallback", BuildFallbackRayCrownMesh());
            }

            _rayFit = instance.transform;
            _rayFit.SetParent(_rayPivot, false);
            CollectAndAssignRenderers(instance, _rayRenderers, _rayMat);
        }

        private void BuildSparkLayer()
        {
            var go = new GameObject("Layer4_WeldingSparks");
            go.transform.SetParent(transform, false);
            _sparkPs = go.AddComponent<ParticleSystem>();
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 2.2f;
            psr.velocityScale = 0.09f;

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default");
            _sparkMat = TrackMaterial(new Material(sh) { name = "Mat_ConstructionSparks" });
            Texture2D tex = LoadTextureOrNull(TexSparkPath)
                            ?? LoadTextureOrNull(TexFallbackStreakPath)
                            ?? GetFallbackSoftDisc();
            ConfigureUrpTransparentFallback(_sparkMat, additive: true, tex);
            _sparkMat.renderQueue = (int)RenderQueue.Transparent + 30;
            psr.sharedMaterial = _sparkMat;

            var main = _sparkPs.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.gravityModifier = 1.8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            main.maxParticles = 128;
            main.startColor = Color.white;

            var em = _sparkPs.emission;
            em.rateOverTime = 0f;

            var shape = _sparkPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sizeLife = _sparkPs.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(0.7f, 0.72f),
                new Keyframe(1f, 0.0f)));

            var colLife = _sparkPs.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(1f, 0.90f, 0.74f), 0.45f),
                    new GradientColorKey(new Color(0.75f, 0.52f, 0.35f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.92f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLife.color = grad;
        }

        private void BuildScaffoldAndDomeLayers()
        {
            var root = new GameObject("Layer5_ScaffoldAndDome");
            root.transform.SetParent(transform, false);

            // 5a: Modular metallic scaffold cage (URP/Lit)
            _scaffoldPivot = new GameObject("ScaffoldPivot").transform;
            _scaffoldPivot.SetParent(root.transform, false);

            Shader litSh = Shader.Find("Universal Render Pipeline/Lit")
                           ?? Shader.Find("Universal Render Pipeline/Unlit")
                           ?? Shader.Find("Sprites/Default");
            _scaffoldMat = TrackMaterial(new Material(litSh) { name = "Mat_ConstructionScaffold" });
            if (_scaffoldMat.HasProperty(PropMetallic)) _scaffoldMat.SetFloat(PropMetallic, 0.78f);
            if (_scaffoldMat.HasProperty(PropSmoothness)) _scaffoldMat.SetFloat(PropSmoothness, 0.44f);
            _scaffoldMat.EnableKeyword("_EMISSION");
            _scaffoldMpb = new MaterialPropertyBlock();

            GameObject scaffoldPrefab = Resources.Load<GameObject>(ModelScaffoldPath);
            GameObject scaffoldInst = scaffoldPrefab != null ? Instantiate(scaffoldPrefab) : null;
            if (scaffoldInst != null)
            {
                scaffoldInst.name = "ScaffoldCageModel";
                StripNonVisualComponents(scaffoldInst);
            }
            else
            {
                scaffoldInst = CreateProceduralMeshObject("ScaffoldCageFallback", BuildFallbackScaffoldCageMesh());
            }

            _scaffoldFit = scaffoldInst.transform;
            _scaffoldFit.SetParent(_scaffoldPivot, false);
            CollectAndAssignRenderers(scaffoldInst, _scaffoldRenderers, _scaffoldMat);

            // 5b: Energy dome ribs (VFX_EnergyFresnel)
            _domePivot = new GameObject("EnergyDomeRibsPivot").transform;
            _domePivot.SetParent(root.transform, false);

            Shader fresnelCustom = LoadShaderSafe(FresnelShaderResourcePath, FresnelShaderName);
            _domeUsesCustomShader = fresnelCustom != null;
            Shader domeSh = fresnelCustom
                            ?? Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Sprites/Default");
            _domeMat = TrackMaterial(new Material(domeSh) { name = "Mat_ConstructionDomeRibs" });
            Texture2D voronoiTex = LoadTextureOrNull(TexFallbackNoiseVoronoiPath) ?? GetFallbackSoftDisc();
            if (_domeUsesCustomShader)
            {
                if (_domeMat.HasProperty(PropNoiseTex)) _domeMat.SetTexture(PropNoiseTex, voronoiTex);
                if (_domeMat.HasProperty(PropTiling)) _domeMat.SetVector(PropTiling, new Vector4(2.2f, 2.2f, 0f, 0f));
                if (_domeMat.HasProperty(PropScrollSpeed)) _domeMat.SetVector(PropScrollSpeed, new Vector4(0.18f, 0.55f, -0.14f, 0.42f));
            }
            else
            {
                ConfigureUrpTransparentFallback(_domeMat, additive: true, voronoiTex);
            }
            _domeMpb = new MaterialPropertyBlock();

            GameObject domePrefab = Resources.Load<GameObject>(ModelDomeRibsPath);
            GameObject domeInst = domePrefab != null ? Instantiate(domePrefab) : null;
            if (domeInst != null)
            {
                domeInst.name = "EnergyDomeRibsModel";
                StripNonVisualComponents(domeInst);
            }
            else
            {
                domeInst = CreateProceduralMeshObject("EnergyDomeRibsFallback", BuildFallbackDomeRibsMesh());
            }

            _domeFit = domeInst.transform;
            _domeFit.SetParent(_domePivot, false);
            CollectAndAssignRenderers(domeInst, _domeRenderers, _domeMat);
        }

        private void BuildGroundSealLayer()
        {
            var go = new GameObject("Layer6_GroundSeal");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedUnitQuadXZ();
            _sealMr = go.AddComponent<MeshRenderer>();
            _sealMr.shadowCastingMode = ShadowCastingMode.Off;
            _sealMr.receiveShadows = false;
            _sealTr = go.transform;

            Shader custom = LoadShaderSafe(GroundSealShaderResourcePath, GroundSealShaderName);
            _sealUsesCustomShader = custom != null;
            Shader sh = custom
                        ?? Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default");
            _sealMat = TrackMaterial(new Material(sh) { name = "Mat_ConstructionGroundSeal" });
            Texture2D sealTex = LoadTextureOrNull(TexGroundSealPath)
                                ?? LoadTextureOrNull(TexFallbackAnuCirclePath)
                                ?? GetFallbackSoftDisc();
            Texture2D noiseTex = LoadTextureOrNull(TexFallbackNoiseSmokePath) ?? sealTex;

            if (_sealUsesCustomShader)
            {
                SetMaterialTexture(_sealMat, sealTex, setBaseMap: false, setMainTex: true);
                if (_sealMat.HasProperty(PropNoiseTex)) _sealMat.SetTexture(PropNoiseTex, noiseTex);
                if (_sealMat.HasProperty(PropPulseSpeed)) _sealMat.SetFloat(PropPulseSpeed, 3.4f);
            }
            else
            {
                ConfigureUrpTransparentFallback(_sealMat, additive: true, sealTex);
            }

            _sealMr.sharedMaterial = _sealMat;
            _sealMpb = new MaterialPropertyBlock();
        }

        private void BuildCompletionLayer()
        {
            var swGo = new GameObject("Finale_ShockwaveRing");
            swGo.transform.SetParent(transform, false);
            swGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            var mf = swGo.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedUnitQuadXZ();
            _shockwaveMr = swGo.AddComponent<MeshRenderer>();
            _shockwaveMr.shadowCastingMode = ShadowCastingMode.Off;
            _shockwaveMr.receiveShadows = false;
            _shockwaveTr = swGo.transform;

            Shader custom = LoadShaderSafe(ShockwaveShaderResourcePath, ShockwaveShaderName);
            _shockwaveUsesCustomShader = custom != null;
            Shader sh = custom
                        ?? Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default");
            _shockwaveMat = TrackMaterial(new Material(sh) { name = "Mat_ConstructionShockwave" });
            Texture2D swTex = LoadTextureOrNull(TexShockwavePath) ?? GetFallbackSoftDisc();
            Texture2D noiseTex = LoadTextureOrNull(TexFallbackNoiseSmokePath) ?? swTex;
            if (_shockwaveUsesCustomShader)
            {
                SetMaterialTexture(_shockwaveMat, swTex, setBaseMap: false, setMainTex: true);
                if (_shockwaveMat.HasProperty(PropNoiseTex)) _shockwaveMat.SetTexture(PropNoiseTex, noiseTex);
                if (_shockwaveMat.HasProperty(PropDistortStrength)) _shockwaveMat.SetFloat(PropDistortStrength, 0.032f);
            }
            else
            {
                ConfigureUrpTransparentFallback(_shockwaveMat, additive: true, swTex);
            }

            _shockwaveMr.sharedMaterial = _shockwaveMat;
            _shockwaveMpb = new MaterialPropertyBlock();
            swGo.SetActive(false);

            // Outward clearing radial dust wave
            var dustGo = new GameObject("Finale_DustWaveRing");
            dustGo.transform.SetParent(transform, false);
            dustGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            _dustWavePs = dustGo.AddComponent<ParticleSystem>();
            var psr = dustGo.GetComponent<ParticleSystemRenderer>();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            if (_smokeMat != null)
            {
                _dustWaveMat = TrackMaterial(new Material(_smokeMat) { name = "Mat_ConstructionDustWave" });
                if (_smokeUsesCustomShader)
                {
                    if (_dustWaveMat.HasProperty(PropOpacity))
                        _dustWaveMat.SetFloat(PropOpacity, 0.82f);
                    if (_dustWaveMat.HasProperty(PropGlowStrength))
                        _dustWaveMat.SetFloat(PropGlowStrength, 0.42f);
                }
                psr.sharedMaterial = _dustWaveMat;
            }
            else
            {
                psr.sharedMaterial = _smokeMat;
            }

            var main = _dustWavePs.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            main.maxParticles = 32;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var em = _dustWavePs.emission;
            em.rateOverTime = 0f;

            var shape = _dustWavePs.shape;
            shape.enabled = false;

            var limitVel = _dustWavePs.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.limit = 0.25f;
            limitVel.dampen = 0.18f;

            var sizeLife = _dustWavePs.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.35f, 1.15f),
                new Keyframe(1f, 1.55f)));

            var colLife = _dustWavePs.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.75f, 0.15f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLife.color = grad;

            var sheet = _dustWavePs.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);

            dustGo.SetActive(false);
        }

        private void ApplyConfiguration()
        {
            float r = _footprintRadius;
            float h = _height;

            // Layer 1: smoke sizing scaled to footprint &amp; height (safe clamps for 1x1 towers &amp; 3x3 citadels)
            if (_smokePs != null)
            {
                var main = _smokePs.main;
                float minSize = Mathf.Clamp(r * 0.62f, 0.65f, 2.8f);
                float maxSize = Mathf.Clamp(r * 1.12f, 1.15f, 4.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
                main.startSpeed = new ParticleSystem.MinMaxCurve(
                    Mathf.Clamp(h * 0.12f, 0.25f, 0.9f),
                    Mathf.Clamp(h * 0.26f, 0.55f, 1.85f));

                var shape = _smokePs.shape;
                shape.radius = Mathf.Clamp(r * 0.92f, 0.5f, 4.5f);
                _smokePs.transform.localPosition = new Vector3(0f, Mathf.Clamp(h * 0.08f, 0.08f, 0.48f), 0f);

                var vel = _smokePs.velocityOverLifetime;
                vel.y = new ParticleSystem.MinMaxCurve(
                    Mathf.Clamp(h * 0.18f, 0.45f, 1.4f),
                    Mathf.Clamp(h * 0.40f, 0.95f, 2.6f));
                vel.radial = new ParticleSystem.MinMaxCurve(0.05f * r, 0.16f * r);
            }

            if (_smokeMat != null)
            {
                if (_smokeUsesCustomShader)
                {
                    if (_smokeMat.HasProperty(PropFlipbookGrid))
                        _smokeMat.SetVector(PropFlipbookGrid, new Vector4(4f, 4f, 0f, 0f));
                    if (_smokeMat.HasProperty(PropSmokeShadowColor))
                        _smokeMat.SetColor(PropSmokeShadowColor, _palette.SmokeShadowColor);
                    if (_smokeMat.HasProperty(PropSmokeLitColor))
                        _smokeMat.SetColor(PropSmokeLitColor, _palette.SmokeLitColor);
                    if (_smokeMat.HasProperty(PropUnderGlowColor))
                        _smokeMat.SetColor(PropUnderGlowColor, _palette.SmokeUnderGlowColor);
                    if (_smokeMat.HasProperty(PropGlowFadeHeight))
                        _smokeMat.SetFloat(PropGlowFadeHeight, Mathf.Max(1.6f, h * 0.85f));
                    if (_smokeMat.HasProperty(PropGlowRadius))
                        _smokeMat.SetFloat(PropGlowRadius, Mathf.Max(1.2f, r * 1.45f));
                    if (_smokeMat.HasProperty(PropGlowStrength))
                        _smokeMat.SetFloat(PropGlowStrength, _isUpgrade ? 1.05f : 0.82f);
                    if (_smokeMat.HasProperty(PropSoftParticleFade))
                        _smokeMat.SetFloat(PropSoftParticleFade, Mathf.Clamp(r * 0.35f, 0.35f, 1.0f));
                }
                else
                {
                    if (_smokeMat.HasProperty(PropBaseColor))
                        _smokeMat.SetColor(PropBaseColor, _palette.SmokeLitColor);
                }
            }

            // Layer 3: god-ray crown fit
            _rayBaseScale = FitModelBounds(_rayFit, r * 2.55f, h * 1.42f);

            // Layer 4: spark fountain
            if (_sparkPs != null)
            {
                var main = _sparkPs.main;
                float sparkSize = Mathf.Clamp(r * 0.055f, 0.045f, 0.16f);
                main.startSize = new ParticleSystem.MinMaxCurve(sparkSize * 0.72f, sparkSize * 1.35f);
                float minSpd = Mathf.Clamp(h * 0.65f + r * 0.4f, 2.8f, 6.2f);
                float maxSpd = Mathf.Clamp(h * 1.15f + r * 0.75f, 4.6f, 9.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(minSpd, maxSpd);

                var shape = _sparkPs.shape;
                shape.radius = Mathf.Clamp(r * 0.65f, 0.35f, 3.2f);
                _sparkPs.transform.localPosition = new Vector3(0f, Mathf.Clamp(h * 0.34f, 0.45f, 2.8f), 0f);
            }
            if (_sparkMat != null && _sparkMat.HasProperty(PropBaseColor))
                _sparkMat.SetColor(PropBaseColor, _palette.SparkColor);

            // Layer 5: scaffold cage &amp; energy dome ribs fit
            _scaffoldBaseScale = FitModelBounds(_scaffoldFit, r * 2.36f, h * 1.08f);
            _domeBaseScale = FitModelBounds(_domeFit, r * 2.48f, h * 1.14f);

            if (_scaffoldMat != null)
            {
                if (_scaffoldMat.HasProperty(PropBaseColor))
                    _scaffoldMat.SetColor(PropBaseColor, _palette.ScaffoldMetalColor);
                if (_scaffoldMat.HasProperty(PropEmissionColor))
                    _scaffoldMat.SetColor(PropEmissionColor, _palette.ScaffoldTrimEmission);
            }

            // Layer 6: ground seal
            if (_sealTr != null)
            {
                float sealDiam = r * 2.55f;
                _sealTr.localPosition = new Vector3(0f, 0.04f, 0f);
                _sealTr.localScale = new Vector3(sealDiam, sealDiam, 1f);
            }

            // Completion dust wave sizing
            if (_dustWavePs != null)
            {
                var main = _dustWavePs.main;
                main.startSize = new ParticleSystem.MinMaxCurve(
                    Mathf.Clamp(r * 0.52f, 0.55f, 2.2f),
                    Mathf.Clamp(r * 0.92f, 0.95f, 3.6f));
                main.startColor = _smokeUsesCustomShader ? Color.white : _palette.DustWaveColor;
            }
            if (_dustWaveMat != null)
            {
                if (_smokeUsesCustomShader)
                {
                    if (_dustWaveMat.HasProperty(PropFlipbookGrid))
                        _dustWaveMat.SetVector(PropFlipbookGrid, new Vector4(4f, 4f, 0f, 0f));
                    if (_dustWaveMat.HasProperty(PropSmokeShadowColor))
                        _dustWaveMat.SetColor(PropSmokeShadowColor, _palette.SmokeShadowColor);
                    if (_dustWaveMat.HasProperty(PropSmokeLitColor))
                        _dustWaveMat.SetColor(PropSmokeLitColor, _palette.DustWaveColor);
                    if (_dustWaveMat.HasProperty(PropUnderGlowColor))
                        _dustWaveMat.SetColor(PropUnderGlowColor, _palette.SmokeUnderGlowColor);
                    if (_dustWaveMat.HasProperty(PropGlowFadeHeight))
                        _dustWaveMat.SetFloat(PropGlowFadeHeight, Mathf.Max(1.4f, h * 0.65f));
                    if (_dustWaveMat.HasProperty(PropGlowRadius))
                        _dustWaveMat.SetFloat(PropGlowRadius, Mathf.Max(1.4f, r * 1.85f));
                    if (_dustWaveMat.HasProperty(PropGlowStrength))
                        _dustWaveMat.SetFloat(PropGlowStrength, 0.42f);
                    if (_dustWaveMat.HasProperty(PropSoftParticleFade))
                        _dustWaveMat.SetFloat(PropSoftParticleFade, Mathf.Clamp(r * 0.35f, 0.35f, 1.0f));
                    if (_dustWaveMat.HasProperty(PropOpacity))
                        _dustWaveMat.SetFloat(PropOpacity, 0.82f);
                }
                else if (_dustWaveMat.HasProperty(PropBaseColor))
                {
                    _dustWaveMat.SetColor(PropBaseColor, _palette.DustWaveColor);
                }
            }
        }

        // ------------------------------------------------------------------ Layer Runtime Updates

        private void UpdateSmokeDensityAndAnchor(float progress01)
        {
            if (_smokePs != null)
            {
                // Thickens smoothly during 0..0.75, then gently parts so finished structure emerges heroically.
                float env = progress01 <= 0.75f
                    ? Mathf.Lerp(0.55f, 1.15f, progress01 / 0.75f)
                    : Mathf.Lerp(1.15f, 0.22f, (progress01 - 0.75f) / 0.25f);
                float baseRate = 14f + Mathf.Clamp(_footprintRadius * 3.5f, 0f, 14f);
                float upgradeMult = _isUpgrade ? 1.18f : 1.0f;

                var em = _smokePs.emission;
                em.rateOverTime = baseRate * env * upgradeMult;
            }

            if (_smokeMat != null && _smokeUsesCustomShader)
            {
                Vector3 wp = transform.position;
                if (_smokeMat.HasProperty(PropForgeCenterXZ))
                    _smokeMat.SetVector(PropForgeCenterXZ, new Vector4(wp.x, wp.z, 0f, 0f));
                if (_smokeMat.HasProperty(PropPoolSurfaceY))
                    _smokeMat.SetFloat(PropPoolSurfaceY, wp.y);
                if (_smokeMat.HasProperty(PropOpacity))
                {
                    float op = progress01 <= 0.78f
                        ? Mathf.Lerp(0.58f, 0.88f, progress01 / 0.78f)
                        : Mathf.Lerp(0.88f, 0.34f, (progress01 - 0.78f) / 0.22f);
                    _smokeMat.SetFloat(PropOpacity, op);
                }
            }
        }

        private void UpdateSparkEmissionRate(float progress01)
        {
            if (_sparkPs == null) return;
            float baseRate = _isUpgrade ? 10.5f : 6.5f;
            float crescendo = progress01 >= 0.75f ? 1.55f : 1.0f;
            float fade = progress01 >= 0.94f ? Mathf.Clamp01(1f - (progress01 - 0.94f) / 0.06f) : 1.0f;
            var em = _sparkPs.emission;
            em.rateOverTime = baseRate * crescendo * fade;
        }

        private void TickLightningArcs(float dt)
        {
            // Advance active flipbook quads.
            for (int i = 0; i < _arcQuads.Length; i++)
            {
                var q = _arcQuads[i];
                if (q == null || !q.Active) continue;
                q.Elapsed += dt;
                float t = Mathf.Clamp01(q.Elapsed / q.Duration);
                if (t >= 1f)
                {
                    q.Active = false;
                    q.Tr.gameObject.SetActive(false);
                    continue;
                }

                float alpha = 1f - t * t;
                q.Mpb.SetFloat(PropAlpha, alpha);
                if (!_lightningUsesCustomShader)
                    q.Mpb.SetColor(PropBaseColor, WithAlpha(_palette.LightningColor, alpha));
                q.Mr.SetPropertyBlock(q.Mpb);
            }

            // Advance active procedural welding bolts.
            for (int i = 0; i < _arcBolts.Length; i++)
            {
                var b = _arcBolts[i];
                if (b == null || !b.Active) continue;
                b.Elapsed += dt;
                float t = Mathf.Clamp01(b.Elapsed / b.Duration);
                if (t >= 1f)
                {
                    b.Active = false;
                    b.Lr.gameObject.SetActive(false);
                    continue;
                }

                b.ReseedTimer += dt;
                if (b.ReseedTimer >= 0.05f)
                {
                    b.ReseedTimer = 0f;
                    PopulateBoltPositions(b);
                }

                float fade = 1f - t * t;
                b.Lr.startWidth = b.BaseWidth * fade;
                b.Lr.endWidth = b.BaseWidth * 0.34f * fade;
                b.Mpb.SetFloat(PropAlpha, fade);
                if (!_lightningUsesCustomShader)
                    b.Mpb.SetColor(PropBaseColor, WithAlpha(_palette.LightningCoreColor, fade));
                b.Lr.SetPropertyBlock(b.Mpb);
            }

            // Schedule next arc burst (faster &amp; stronger during upgrades &amp; final 25% crescendo).
            if (_progress01 >= 0.96f) return;

            _nextArcCooldown -= dt;
            if (_nextArcCooldown > 0f) return;

            bool crescendo = _progress01 >= 0.75f;
            float interval = UnityEngine.Random.Range(0.25f, 0.75f);
            if (_isUpgrade) interval *= 0.72f;
            if (crescendo) interval *= 0.60f;
            _nextArcCooldown = Mathf.Max(0.14f, interval);

            float intensity = (_isUpgrade ? 1.15f : 0.92f) * (crescendo ? 1.24f : 1.0f);
            TriggerWeldingArcBurst(intensity);
        }

        private void TriggerWeldingArcBurst(float intensity)
        {
            float angleRad = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float hullR = _footprintRadius * UnityEngine.Random.Range(0.42f, 0.72f);
            float weldY = _height * UnityEngine.Random.Range(0.24f, 0.78f);
            Vector3 weldLocal = new Vector3(Mathf.Cos(angleRad) * hullR, weldY, Mathf.Sin(angleRad) * hullR);

            // 2a: Spawn 1-2 flipbook quads around hull.
            int quadCount = intensity >= 1.2f ? 2 : 1;
            for (int q = 0; q < quadCount; q++)
            {
                float a = angleRad + q * UnityEngine.Random.Range(1.2f, 2.4f);
                float qr = _footprintRadius * UnityEngine.Random.Range(0.68f, 1.08f);
                float qy = _height * UnityEngine.Random.Range(0.24f, 0.80f);
                SpawnArcQuad(new Vector3(Mathf.Cos(a) * qr, qy, Mathf.Sin(a) * qr), intensity);
            }

            // 2b: Connect nearest scaffold corner mast to weld spot with procedural multi-segment bolt.
            int corner = Mathf.FloorToInt((angleRad / (Mathf.PI * 2f)) * 4f) & 3;
            float mastAngle = (corner * 90f + 45f) * Mathf.Deg2Rad;
            float mastR = _footprintRadius * 1.16f;
            float mastY = _height * UnityEngine.Random.Range(0.62f, 0.96f);
            Vector3 mastLocal = new Vector3(Mathf.Cos(mastAngle) * mastR, mastY, Mathf.Sin(mastAngle) * mastR);
            SpawnArcBolt(mastLocal, weldLocal, intensity);

            // Sync sparks, dynamic light micro-flicker, and welding zap audio.
            EmitWeldingSparkBurst(weldLocal, Mathf.Clamp(Mathf.RoundToInt(9f * intensity), 8, 16));
            _lightArcSurge = Mathf.Max(_lightArcSurge, 0.65f * intensity);
            _sfx?.PlayArcZap(intensity);
        }

        private void SpawnArcQuad(Vector3 localPos, float intensity)
        {
            ArcQuadSlot slot = null;
            for (int i = 0; i < _arcQuads.Length; i++)
            {
                if (_arcQuads[i] != null && !_arcQuads[i].Active)
                {
                    slot = _arcQuads[i];
                    break;
                }
            }
            if (slot == null) slot = _arcQuads[0];
            if (slot == null || slot.Tr == null) return;

            slot.Active = true;
            slot.Elapsed = 0f;
            slot.Duration = UnityEngine.Random.Range(0.18f, 0.34f);

            float w = Mathf.Clamp(_footprintRadius * UnityEngine.Random.Range(0.58f, 0.86f), 0.60f, 2.8f);
            float h = Mathf.Clamp(_height * UnityEngine.Random.Range(0.46f, 0.72f), 0.80f, 4.6f);
            slot.Tr.localPosition = localPos;
            slot.Tr.localScale = new Vector3(w, h, 1f);
            slot.Tr.gameObject.SetActive(true);

            slot.Mpb.Clear();
            if (_lightningUsesCustomShader)
            {
                if (_texLightning != null) slot.Mpb.SetTexture(PropMainTex, _texLightning);
                slot.Mpb.SetColor(PropColor, _palette.LightningColor);
                slot.Mpb.SetColor(PropCoreColor, _palette.LightningCoreColor);
                slot.Mpb.SetFloat(PropUseFlipbook, 1f);
                slot.Mpb.SetFloat(PropFlipbookCols, 4f);
                slot.Mpb.SetFloat(PropFlipbookRows, 2f);
                slot.Mpb.SetFloat(PropFlipbookFps, 20f);
                slot.Mpb.SetFloat(PropFlipbookSeed, UnityEngine.Random.Range(0f, 8f));
                slot.Mpb.SetFloat(PropEmissionPower, Mathf.Clamp(2.2f * intensity, 1.8f, 3.6f));
                slot.Mpb.SetFloat(PropAlpha, 1f);
            }
            else
            {
                slot.Mpb.SetColor(PropBaseColor, _palette.LightningColor);
            }
            slot.Mr.SetPropertyBlock(slot.Mpb);
        }

        private void SpawnArcBolt(Vector3 startLocal, Vector3 endLocal, float intensity)
        {
            ArcBoltSlot slot = null;
            for (int i = 0; i < _arcBolts.Length; i++)
            {
                if (_arcBolts[i] != null && !_arcBolts[i].Active)
                {
                    slot = _arcBolts[i];
                    break;
                }
            }
            if (slot == null) slot = _arcBolts[0];
            if (slot == null || slot.Lr == null) return;

            slot.Active = true;
            slot.StartLocal = startLocal;
            slot.EndLocal = endLocal;
            slot.Elapsed = 0f;
            slot.Duration = UnityEngine.Random.Range(0.16f, 0.28f);
            slot.ReseedTimer = 0f;
            slot.BaseWidth = Mathf.Clamp(_footprintRadius * 0.068f * intensity, 0.055f, 0.22f);

            PopulateBoltPositions(slot);
            slot.Lr.startWidth = slot.BaseWidth;
            slot.Lr.endWidth = slot.BaseWidth * 0.34f;
            slot.Lr.startColor = _palette.LightningColor;
            slot.Lr.endColor = _palette.LightningCoreColor;

            slot.Mpb.Clear();
            if (_lightningUsesCustomShader)
            {
                if (_texNoiseLightning != null) slot.Mpb.SetTexture(PropNoiseTex, _texNoiseLightning);
                slot.Mpb.SetColor(PropColor, _palette.LightningColor);
                slot.Mpb.SetColor(PropCoreColor, _palette.LightningCoreColor);
                slot.Mpb.SetFloat(PropUseFlipbook, 0f);
                slot.Mpb.SetFloat(PropEmissionPower, Mathf.Clamp(2.5f * intensity, 2.0f, 3.7f));
                slot.Mpb.SetFloat(PropAlpha, 1f);
            }
            else
            {
                slot.Mpb.SetColor(PropBaseColor, _palette.LightningCoreColor);
            }
            slot.Lr.SetPropertyBlock(slot.Mpb);
            slot.Lr.gameObject.SetActive(true);
        }

        private void PopulateBoltPositions(ArcBoltSlot slot)
        {
            Vector3 dir = slot.EndLocal - slot.StartLocal;
            float dist = dir.magnitude;
            if (dist < 0.05f) return;

            Vector3 fwd = dir / dist;
            Vector3 refUp = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(fwd, refUp).normalized;
            Vector3 ortho = Vector3.Cross(right, fwd).normalized;
            float jitter = Mathf.Clamp(dist * 0.14f, 0.10f, 0.42f);

            int count = BoltSegmentCount + 1;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)BoltSegmentCount;
                Vector3 p = Vector3.Lerp(slot.StartLocal, slot.EndLocal, t);
                if (i > 0 && i < count - 1)
                {
                    float taper = Mathf.Sin(t * Mathf.PI);
                    p += right * (UnityEngine.Random.Range(-1f, 1f) * jitter * taper);
                    p += ortho * (UnityEngine.Random.Range(-1f, 1f) * jitter * taper);
                }
                _boltPointsScratch[i] = p;
            }

            slot.Lr.positionCount = count;
            slot.Lr.SetPositions(_boltPointsScratch);
        }

        private void UpdateScaffoldAndDomeVisuals(float dt)
        {
            float env = Mathf.Clamp01(_scaffoldDeploy01);
            bool visible = env > 0.01f;
            float yScale = Mathf.Max(0.02f, env);
            float sweepPulse = 0.85f + 0.45f * (0.5f + 0.5f * Mathf.Sin(_activeTime * (_isUpgrade ? 4.8f : 3.2f)));

            if (_scaffoldPivot != null)
            {
                _scaffoldPivot.gameObject.SetActive(visible);
                if (visible)
                {
                    _scaffoldPivot.localScale = new Vector3(1f, yScale, 1f);
                    _scaffoldMpb.Clear();
                    _scaffoldMpb.SetColor(PropBaseColor, _palette.ScaffoldMetalColor);
                    _scaffoldMpb.SetColor(PropEmissionColor, _palette.ScaffoldTrimEmission * (env * sweepPulse));
                    ApplyPropertyBlock(_scaffoldRenderers, _scaffoldMpb);
                }
            }

            if (_domePivot != null)
            {
                _domePivot.gameObject.SetActive(visible);
                if (visible)
                {
                    _domePivot.localScale = new Vector3(1f, yScale, 1f);
                    float fresnelSweep = Mathf.Lerp(1.65f, 3.65f, 0.5f + 0.5f * Mathf.Sin(_activeTime * 2.8f + _progress01 * 4f));
                    float alpha = env * (_isUpgrade ? 0.88f : 0.72f);

                    _domeMpb.Clear();
                    if (_domeUsesCustomShader)
                    {
                        _domeMpb.SetColor(PropColor, _palette.DomeRibColor);
                        _domeMpb.SetColor(PropRimColor, _palette.DomeRibRimColor);
                        _domeMpb.SetFloat(PropFresnelPower, fresnelSweep);
                        _domeMpb.SetFloat(PropEmissionPower, Mathf.Clamp(1.8f * sweepPulse, 1.3f, 3.4f));
                        _domeMpb.SetFloat(PropAlpha, alpha);
                    }
                    else
                    {
                        _domeMpb.SetColor(PropBaseColor, WithAlpha(_palette.DomeRibRimColor, alpha * 0.45f));
                        _domeMpb.SetFloat(PropFresnelPower, fresnelSweep);
                    }
                    ApplyPropertyBlock(_domeRenderers, _domeMpb);
                }
            }
        }

        private void UpdateGroundSealVisuals(float dt)
        {
            if (_sealTr == null || _sealMr == null) return;

            float spinSpeed = Mathf.Lerp(0.45f, 2.25f, _progress01);
            if (!_sealUsesCustomShader)
            {
                _sealYawDeg += spinSpeed * Mathf.Rad2Deg * dt;
                _sealTr.localRotation = Quaternion.Euler(0f, _sealYawDeg, 0f);
            }

            float alpha = 1f;
            float dissolve = 0f;
            if (_progress01 < 0.10f)
            {
                float k = _progress01 / 0.10f;
                alpha = k;
                dissolve = 1f - k;
            }
            else if (_progress01 > 0.88f)
            {
                float k = Mathf.Clamp01((_progress01 - 0.88f) / 0.12f);
                alpha = 1f - k;
                dissolve = k;
            }

            _sealMr.gameObject.SetActive(alpha > 0.01f);
            if (alpha <= 0.01f) return;

            _sealMpb.Clear();
            if (_sealUsesCustomShader)
            {
                _sealMpb.SetColor(PropColor, _palette.GroundSealColor);
                _sealMpb.SetColor(PropAccentColor, _palette.GroundSealAccentColor);
                _sealMpb.SetFloat(PropSpinSpeed, spinSpeed);
                _sealMpb.SetFloat(PropEmissionPower, _isUpgrade ? 2.55f : 2.15f);
                _sealMpb.SetFloat(PropDissolve, dissolve);
                _sealMpb.SetFloat(PropAlpha, alpha * 0.88f);
            }
            else
            {
                _sealMpb.SetColor(PropBaseColor, WithAlpha(_palette.GroundSealColor, alpha * 0.65f));
            }
            _sealMr.SetPropertyBlock(_sealMpb);
        }

        private void UpdateGodRayVisuals(float dt, float completionFlashT)
        {
            if (_rayPivot == null) return;

            bool isFlash = completionFlashT >= 0f;
            float rotDegPerSec = isFlash ? 48f : (18f + _progress01 * 24f);
            _rayAngle += rotDegPerSec * dt;
            _rayPivot.localRotation = Quaternion.Euler(0f, _rayAngle, 0f);

            float alpha;
            float scaleXZ;
            float scaleY;
            if (isFlash)
            {
                if (completionFlashT >= 1f)
                {
                    _rayPivot.gameObject.SetActive(false);
                    return;
                }
                float env = completionFlashT < 0.18f
                    ? (completionFlashT / 0.18f)
                    : Mathf.Pow(1f - (completionFlashT - 0.18f) / 0.82f, 1.85f);
                alpha = 0.68f * env;
                scaleXZ = Mathf.Lerp(1.0f, 1.55f, completionFlashT);
                scaleY = Mathf.Lerp(1.05f, 1.72f, Mathf.Sqrt(completionFlashT));
            }
            else
            {
                float breathe = 0.76f + 0.24f * Mathf.Sin(_activeTime * 2.2f);
                float progressEnv = _progress01 <= 0.82f
                    ? Mathf.Lerp(0.45f, 1.0f, _progress01 / 0.82f)
                    : Mathf.Lerp(1.0f, 0.25f, (_progress01 - 0.82f) / 0.18f);
                alpha = (_isUpgrade ? 0.30f : 0.22f) * breathe * progressEnv;
                scaleXZ = 0.96f + 0.08f * breathe;
                scaleY = 0.90f + 0.18f * _progress01;
            }

            _rayPivot.gameObject.SetActive(alpha > 0.006f);
            _rayPivot.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);

            _rayMpb.Clear();
            Color tint = _palette.GodRayTint;
            tint.a = Mathf.Clamp01(alpha);
            _rayMpb.SetColor(PropBaseColor, tint);
            ApplyPropertyBlock(_rayRenderers, _rayMpb);
        }

        private void UpdateHydraulicPulseRecommendations()
        {
            if (_progress01 >= 0.90f)
            {
                ResetPulseRecommendations();
                return;
            }

            float hz = _isUpgrade ? 2.1f : 1.55f;
            float phase = Mathf.Repeat(_activeTime * hz, 1f);
            // Sharp subtle hydraulic press followed by crisp damped rebound.
            float thump = phase < 0.16f
                ? -Mathf.Sin((phase / 0.16f) * Mathf.PI)
                : Mathf.Sin(((phase - 0.16f) / 0.84f) * Mathf.PI * 2f) * (1f - phase) * 0.35f;

            float tailFade = _progress01 > 0.76f
                ? Mathf.Clamp01(1f - (_progress01 - 0.76f) / 0.14f)
                : 1.0f;
            float amp = (_isUpgrade ? 0.036f : 0.025f) * tailFade;

            RecommendedVerticalPulseOffset = thump * _height * amp * 0.65f;
            RecommendedSquashScaleY = 1f + thump * amp;
        }

        private void ResetPulseRecommendations()
        {
            RecommendedVerticalPulseOffset = 0f;
            RecommendedSquashScaleY = 1f;
        }

        // ------------------------------------------------------------------ Completion Finale

        private void TickCompletionBurst(float dt)
        {
            _completionElapsed += dt;

            // Smoothly retract scaffold &amp; dome over 0..0.45s
            float retractT = Mathf.Clamp01(_completionElapsed / 0.45f);
            _scaffoldDeploy01 = Mathf.Lerp(_scaffoldDeploy01, 0f, dt * 8.5f);
            if (retractT >= 1f) _scaffoldDeploy01 = 0f;
            UpdateScaffoldAndDomeVisuals(dt);

            // Fade ground seal over 0..0.55s
            if (_sealMr != null && _sealMr.gameObject.activeSelf)
            {
                float sealT = Mathf.Clamp01(_completionElapsed / 0.55f);
                if (sealT >= 1f)
                {
                    _sealMr.gameObject.SetActive(false);
                }
                else
                {
                    _sealMpb.Clear();
                    if (_sealUsesCustomShader)
                    {
                        _sealMpb.SetColor(PropColor, _palette.GroundSealColor);
                        _sealMpb.SetColor(PropAccentColor, _palette.GroundSealAccentColor);
                        _sealMpb.SetFloat(PropSpinSpeed, 3.0f);
                        _sealMpb.SetFloat(PropDissolve, sealT);
                        _sealMpb.SetFloat(PropAlpha, (1f - sealT) * 0.85f);
                    }
                    else
                    {
                        _sealMpb.SetColor(PropBaseColor, WithAlpha(_palette.GroundSealColor, (1f - sealT) * 0.65f));
                    }
                    _sealMr.SetPropertyBlock(_sealMpb);
                }
            }

            // Expanding ground shockwave ring over 0..0.95s
            if (_shockwaveTr != null)
            {
                float swT = Mathf.Clamp01(_completionElapsed / 0.95f);
                if (swT >= 1f)
                {
                    _shockwaveTr.gameObject.SetActive(false);
                }
                else
                {
                    float easeOut = 1f - Mathf.Pow(1f - swT, 2.4f);
                    float diam = Mathf.Lerp(_footprintRadius * 1.10f, _footprintRadius * 6.80f, easeOut);
                    _shockwaveTr.localScale = new Vector3(diam, diam, 1f);
                    UpdateShockwaveMaterial(swT);
                }
            }

            // Bright god-ray crown flash rising &amp; fading over 0..1.10s
            float flashT = _completionElapsed / 1.10f;
            UpdateGodRayVisuals(dt, completionFlashT: flashT);

            if (_completionElapsed >= CompletionDurationSeconds)
            {
                _playingCompletion = false;
                HideAllActiveVisualsImmediate(stopParticlesAndClear: true);

                var cb = _onCompletionFinished;
                _onCompletionFinished = null;
                cb?.Invoke();

                if (_autoDestroyAfterCompletion)
                    SafeDestroy(gameObject);
            }
        }

        private void UpdateShockwaveMaterial(float t01)
        {
            if (_shockwaveMr == null) return;
            _shockwaveMpb.Clear();
            float alpha = Mathf.Pow(1f - t01, 1.35f);
            if (_shockwaveUsesCustomShader)
            {
                _shockwaveMpb.SetColor(PropColor, _palette.ShockwaveColor);
                _shockwaveMpb.SetColor(PropCoreColor, _palette.ShockwaveCoreColor);
                _shockwaveMpb.SetFloat(PropEmissionPower, 2.65f);
                _shockwaveMpb.SetFloat(PropDissolve, t01);
                _shockwaveMpb.SetFloat(PropAlpha, alpha);
            }
            else
            {
                _shockwaveMpb.SetColor(PropBaseColor, WithAlpha(_palette.ShockwaveColor, alpha * 0.72f));
            }
            _shockwaveMr.SetPropertyBlock(_shockwaveMpb);
        }

        private void EmitWeldingSparkBurst(Vector3 localPos, int count)
        {
            if (_sparkPs == null || count <= 0) return;
            var ep = new ParticleSystem.EmitParams
            {
                applyShapeToPosition = false,
                position = localPos
            };
            float spdBase = Mathf.Clamp(_height * 0.9f + _footprintRadius * 0.6f, 3.4f, 8.2f);
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = UnityEngine.Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.85f + 0.35f;
                dir.Normalize();
                ep.velocity = dir * (spdBase * UnityEngine.Random.Range(0.65f, 1.25f));
                ep.startLifetime = UnityEngine.Random.Range(0.42f, 0.95f);
                _sparkPs.Emit(ep, 1);
            }
        }

        private void EmitCompletionSparkFountain()
        {
            if (_sparkPs == null) return;
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            float originY = Mathf.Clamp(_height * 0.42f, 0.5f, 3.2f);
            float spdBase = Mathf.Clamp(_height * 1.35f + _footprintRadius * 0.7f, 4.8f, 11.2f);
            for (int i = 0; i < CompletionSparkCount; i++)
            {
                float a = (i / (float)CompletionSparkCount) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.14f, 0.14f);
                float rad = _footprintRadius * UnityEngine.Random.Range(0.18f, 0.78f);
                ep.position = new Vector3(Mathf.Cos(a) * rad, originY, Mathf.Sin(a) * rad);
                Vector3 dir = new Vector3(Mathf.Cos(a) * UnityEngine.Random.Range(0.28f, 0.68f), 1.0f, Mathf.Sin(a) * UnityEngine.Random.Range(0.28f, 0.68f)).normalized;
                ep.velocity = dir * (spdBase * UnityEngine.Random.Range(0.75f, 1.32f));
                ep.startLifetime = UnityEngine.Random.Range(0.75f, 1.45f);
                _sparkPs.Emit(ep, 1);
            }
        }

        private void EmitCompletionDustWave()
        {
            if (_dustWavePs == null) return;
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            float startR = _footprintRadius * 0.72f;
            float speed = Mathf.Clamp(_footprintRadius * 1.75f, 2.4f, 8.5f);
            for (int i = 0; i < CompletionDustCount; i++)
            {
                float a = (i / (float)CompletionDustCount) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.12f, 0.12f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ep.position = radial * startR + Vector3.up * 0.12f;
                ep.velocity = radial * (speed * UnityEngine.Random.Range(0.85f, 1.18f)) + Vector3.up * UnityEngine.Random.Range(0.25f, 0.85f);
                ep.startLifetime = UnityEngine.Random.Range(0.85f, 1.40f);
                ep.startColor = _smokeUsesCustomShader ? new Color(1f, 1f, 1f, _palette.DustWaveColor.a) : _palette.DustWaveColor;
                _dustWavePs.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------------ Helpers

        private void AcquireOrUpdateSustainedLight(float intensityMult)
        {
            Vector3 lightPos = transform.position + Vector3.up * Mathf.Clamp(_height * 0.35f, 0.4f, 2.8f);
            float range = Mathf.Clamp(_footprintRadius * 3.8f + _height * 0.9f, 4.5f, 16.0f);
            if (_sustainedLight == null || !_sustainedLight.IsValid)
            {
                float baseIntensity = _isUpgrade ? 5.2f : 3.8f;
                _sustainedLight = VfxDynamicLightPool.AcquireSustainedLight(
                    lightPos,
                    _palette.SustainedLightColor,
                    intensity: baseIntensity,
                    range: range,
                    flickerAmp: 0.18f);
            }
            VfxDynamicLightPool.UpdateSustainedLight(_sustainedLight, lightPos, intensityMult, rangeOverride: range);
        }

        private void ReleaseSustainedLight()
        {
            if (_sustainedLight != null && _sustainedLight.IsValid)
                VfxDynamicLightPool.ReleaseSustainedLight(_sustainedLight);
            _sustainedLight = null;
        }

        private void SyncPauseState(bool paused)
        {
            SetParticlePaused(_smokePs, paused);
            SetParticlePaused(_sparkPs, paused);
            SetParticlePaused(_dustWavePs, paused);
        }

        private static void SetParticlePaused(ParticleSystem ps, bool paused)
        {
            if (ps == null) return;
            if (paused)
            {
                if (ps.isPlaying) ps.Pause(false);
            }
            else if (ps.isPaused)
            {
                ps.Play(false);
            }
        }

        private void SetVisualRootsEnabled(bool enabled)
        {
            if (_scaffoldPivot != null) _scaffoldPivot.gameObject.SetActive(enabled);
            if (_domePivot != null) _domePivot.gameObject.SetActive(enabled);
            if (_rayPivot != null) _rayPivot.gameObject.SetActive(enabled);
            if (_sealMr != null) _sealMr.gameObject.SetActive(enabled);
        }

        private void HideArcPoolsImmediate()
        {
            for (int i = 0; i < _arcQuads.Length; i++)
            {
                if (_arcQuads[i] == null) continue;
                _arcQuads[i].Active = false;
                if (_arcQuads[i].Tr != null) _arcQuads[i].Tr.gameObject.SetActive(false);
            }
            for (int i = 0; i < _arcBolts.Length; i++)
            {
                if (_arcBolts[i] == null) continue;
                _arcBolts[i].Active = false;
                if (_arcBolts[i].Lr != null) _arcBolts[i].Lr.gameObject.SetActive(false);
            }
        }

        private void HideAllActiveVisualsImmediate(bool stopParticlesAndClear)
        {
            HideArcPoolsImmediate();
            SetVisualRootsEnabled(false);
            _scaffoldDeploy01 = 0f;

            if (_shockwaveTr != null) _shockwaveTr.gameObject.SetActive(false);
            if (_dustWavePs != null && stopParticlesAndClear)
            {
                _dustWavePs.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                _dustWavePs.gameObject.SetActive(false);
            }

            if (_smokePs != null)
            {
                var em = _smokePs.emission;
                em.rateOverTime = 0f;
                _smokePs.Stop(false, stopParticlesAndClear
                    ? ParticleSystemStopBehavior.StopEmittingAndClear
                    : ParticleSystemStopBehavior.StopEmitting);
            }

            if (_sparkPs != null)
            {
                var em = _sparkPs.emission;
                em.rateOverTime = 0f;
                _sparkPs.Stop(false, stopParticlesAndClear
                    ? ParticleSystemStopBehavior.StopEmittingAndClear
                    : ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private static float ComputeScaffoldEnvelope(float progress01)
        {
            if (progress01 < 0.12f)
                return Mathf.SmoothStep(0f, 1f, progress01 / 0.12f);
            if (progress01 > 0.88f)
                return Mathf.SmoothStep(1f, 0f, (progress01 - 0.88f) / 0.12f);
            return 1f;
        }

        private void ApplyLayerRecursive(int layer)
        {
            var transforms = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
                transforms[i].gameObject.layer = layer;

            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].gameObject.layer = layer;

            var particles = GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particles.Length; i++)
                particles[i].gameObject.layer = layer;

            var lines = GetComponentsInChildren<LineRenderer>(true);
            for (int i = 0; i < lines.Length; i++)
                lines[i].gameObject.layer = layer;

            var lights = GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
                lights[i].gameObject.layer = layer;
        }

        private Material TrackMaterial(Material mat)
        {
            if (mat != null)
                _runtimeMaterials.Add(mat);
            return mat;
        }

        private GameObject CreateProceduralMeshObject(string name, Mesh mesh)
        {
            if (mesh != null) _runtimeMeshes.Add(mesh);
            var go = new GameObject(name);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            go.AddComponent<MeshRenderer>();
            return go;
        }

        private static void StripNonVisualComponents(GameObject root)
        {
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                SafeDestroy(cols[i]);

            var lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
                SafeDestroy(lights[i]);
        }

        private static void CollectAndAssignRenderers(GameObject root, List<MeshRenderer> dst, Material mat)
        {
            dst.Clear();
            var mrs = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                var mr = mrs[i];
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var mf = mr.GetComponent<MeshFilter>();
                int subCount = mf != null && mf.sharedMesh != null ? Mathf.Max(1, mf.sharedMesh.subMeshCount) : 1;
                var mats = new Material[subCount];
                for (int s = 0; s < subCount; s++) mats[s] = mat;
                mr.sharedMaterials = mats;
                dst.Add(mr);
            }
        }

        private static void ApplyPropertyBlock(List<MeshRenderer> renderers, MaterialPropertyBlock mpb)
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] != null)
                    renderers[i].SetPropertyBlock(mpb);
            }
        }

        private static Vector3 FitModelBounds(Transform modelRoot, float targetDiameter, float targetHeight)
        {
            if (modelRoot == null) return Vector3.one;
            modelRoot.localPosition = Vector3.zero;
            modelRoot.localRotation = Quaternion.identity;
            modelRoot.localScale = Vector3.one;

            var filters = modelRoot.GetComponentsInChildren<MeshFilter>(true);
            bool hasBounds = false;
            Bounds combined = default;

            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                Matrix4x4 m = modelRoot.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = m.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                    if (!hasBounds)
                    {
                        combined = new Bounds(p, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(p);
                    }
                }
            }

            if (!hasBounds) return Vector3.one;

            float spanXZ = Mathf.Max(0.01f, Mathf.Max(combined.size.x, combined.size.z));
            float spanY = Mathf.Max(0.01f, combined.size.y);
            float scaleXZ = targetDiameter / spanXZ;
            float scaleY = targetHeight / spanY;
            Vector3 fitScale = new Vector3(scaleXZ, scaleY, scaleXZ);
            modelRoot.localScale = fitScale;
            modelRoot.localPosition = new Vector3(
                -combined.center.x * scaleXZ,
                -combined.min.y * scaleY,
                -combined.center.z * scaleXZ);
            return fitScale;
        }

        private static Shader LoadShaderSafe(string resourcePath, string shaderName)
        {
            Shader sh = Resources.Load<Shader>(resourcePath);
            if (!IsUsableShader(sh))
                sh = Shader.Find(shaderName);
            return IsUsableShader(sh) ? sh : null;
        }

        private static bool IsUsableShader(Shader sh) =>
            sh != null && sh.isSupported && !string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);

        private static Texture2D LoadTextureOrNull(string resourcePath) =>
            string.IsNullOrEmpty(resourcePath) ? null : Resources.Load<Texture2D>(resourcePath);

        private static void SetMaterialTexture(Material mat, Texture2D tex, bool setBaseMap, bool setMainTex)
        {
            if (mat == null || tex == null) return;
            if (setBaseMap && mat.HasProperty(PropBaseMap)) mat.SetTexture(PropBaseMap, tex);
            if (setMainTex && mat.HasProperty(PropMainTex)) mat.SetTexture(PropMainTex, tex);
            mat.mainTexture = tex;
        }

        private static void ConfigureUrpTransparentFallback(Material mat, bool additive, Texture2D tex)
        {
            if (mat == null) return;
            SetMaterialTexture(mat, tex, setBaseMap: true, setMainTex: true);
            if (mat.HasProperty(PropSurface)) mat.SetFloat(PropSurface, 1f);
            if (mat.HasProperty(PropBlend)) mat.SetFloat(PropBlend, additive ? 2f : 0f);
            if (mat.HasProperty(PropSrcBlend)) mat.SetFloat(PropSrcBlend, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(PropDstBlend)) mat.SetFloat(PropDstBlend, (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty(PropZWrite)) mat.SetFloat(PropZWrite, 0f);
            if (mat.HasProperty(PropCull)) mat.SetFloat(PropCull, (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive)
                mat.EnableKeyword("_BLENDMODE_ADD");
            else
                mat.DisableKeyword("_BLENDMODE_ADD");
            mat.renderQueue = (int)RenderQueue.Transparent + 10;
        }

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        // ------------------------------------------------------------------ Pure-Mesh Fallbacks (zero primitive factory calls)

        private static Texture2D GetFallbackSoftDisc()
        {
            if (_fallbackSoftDisc != null) return _fallbackSoftDisc;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "FallbackSoftDisc",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 255f);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, makeNoLongerReadable: true);
            _fallbackSoftDisc = tex;
            return _fallbackSoftDisc;
        }

        private static Mesh GetSharedUnitQuadXY()
        {
            if (_sharedUnitQuadXY != null) return _sharedUnitQuadXY;
            var m = new Mesh { name = "ConstructionVfx_UnitQuadXY" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            _sharedUnitQuadXY = m;
            return m;
        }

        private static Mesh GetSharedUnitQuadXZ()
        {
            if (_sharedUnitQuadXZ != null) return _sharedUnitQuadXZ;
            var m = new Mesh { name = "ConstructionVfx_UnitQuadXZ" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f)
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            _sharedUnitQuadXZ = m;
            return m;
        }

        private static Mesh BuildFallbackRayCrownMesh()
        {
            const int finCount = 8;
            var verts = new List<Vector3>(finCount * 4);
            var norms = new List<Vector3>(finCount * 4);
            var uvs = new List<Vector2>(finCount * 4);
            var tris = new List<int>(finCount * 6);

            for (int i = 0; i < finCount; i++)
            {
                float a = (i / (float)finCount) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                int idx = verts.Count;
                verts.Add(dir * 0.22f - side * 0.08f);
                verts.Add(dir * 0.22f + side * 0.08f);
                verts.Add(dir * 0.62f + side * 0.24f + Vector3.up * 1.0f);
                verts.Add(dir * 0.62f - side * 0.24f + Vector3.up * 1.0f);
                for (int n = 0; n < 4; n++) norms.Add(dir);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(0f, 1f));
                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 2);
            }

            var mesh = new Mesh { name = "Fallback_RayFanCrown" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildFallbackScaffoldCageMesh()
        {
            var verts = new List<Vector3>(160);
            var uvs = new List<Vector2>(160);
            var tris = new List<int>(240);
            float half = 0.5f;
            float thick = 0.036f;

            // 4 corner masts
            for (int c = 0; c < 4; c++)
            {
                float sx = (c == 0 || c == 3) ? -half : half;
                float sz = (c < 2) ? -half : half;
                AddBox(verts, uvs, tris, new Vector3(sx, 0.5f, sz), new Vector3(thick, 1.0f, thick));
            }

            // 2 horizontal perimeter ring tiers
            float[] heights = { 0.46f, 0.94f };
            for (int hIdx = 0; hIdx < heights.Length; hIdx++)
            {
                float y = heights[hIdx];
                AddBox(verts, uvs, tris, new Vector3(0f, y,  half), new Vector3(1.0f, thick * 0.8f, thick * 0.8f));
                AddBox(verts, uvs, tris, new Vector3(0f, y, -half), new Vector3(1.0f, thick * 0.8f, thick * 0.8f));
                AddBox(verts, uvs, tris, new Vector3( half, y, 0f), new Vector3(thick * 0.8f, thick * 0.8f, 1.0f));
                AddBox(verts, uvs, tris, new Vector3(-half, y, 0f), new Vector3(thick * 0.8f, thick * 0.8f, 1.0f));
            }

            var mesh = new Mesh { name = "Fallback_ScaffoldCage" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildFallbackDomeRibsMesh()
        {
            const int ribs = 4;
            const int segs = 12;
            var verts = new List<Vector3>(ribs * (segs + 1) * 2);
            var uvs = new List<Vector2>(ribs * (segs + 1) * 2);
            var tris = new List<int>(ribs * segs * 6);
            float halfW = 0.032f;

            for (int r = 0; r < ribs; r++)
            {
                float yaw = (r / (float)ribs) * Mathf.PI;
                Vector3 dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x) * halfW;
                int startIdx = verts.Count;

                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float theta = u * Mathf.PI;
                    Vector3 p = dir * (Mathf.Cos(theta) * 0.5f) + Vector3.up * (Mathf.Sin(theta) * 1.0f);
                    verts.Add(p - side);
                    verts.Add(p + side);
                    uvs.Add(new Vector2(u, 0f));
                    uvs.Add(new Vector2(u, 1f));
                }

                for (int s = 0; s < segs; s++)
                {
                    int a = startIdx + s * 2;
                    tris.Add(a + 0); tris.Add(a + 2); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
            }

            var mesh = new Mesh { name = "Fallback_EnergyDomeRibs" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddBox(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] c =
            {
                center + new Vector3(-h.x, -h.y, -h.z),
                center + new Vector3( h.x, -h.y, -h.z),
                center + new Vector3( h.x,  h.y, -h.z),
                center + new Vector3(-h.x,  h.y, -h.z),
                center + new Vector3(-h.x, -h.y,  h.z),
                center + new Vector3( h.x, -h.y,  h.z),
                center + new Vector3( h.x,  h.y,  h.z),
                center + new Vector3(-h.x,  h.y,  h.z)
            };
            int[,] faces =
            {
                { 0, 1, 2, 3 }, { 5, 4, 7, 6 },
                { 4, 0, 3, 7 }, { 1, 5, 6, 2 },
                { 3, 2, 6, 7 }, { 4, 5, 1, 0 }
            };
            for (int f = 0; f < 6; f++)
            {
                int i0 = verts.Count;
                verts.Add(c[faces[f, 0]]);
                verts.Add(c[faces[f, 1]]);
                verts.Add(c[faces[f, 2]]);
                verts.Add(c[faces[f, 3]]);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(0f, 1f));
                tris.Add(i0 + 0); tris.Add(i0 + 2); tris.Add(i0 + 1);
                tris.Add(i0 + 0); tris.Add(i0 + 3); tris.Add(i0 + 2);
            }
        }
    }
}
