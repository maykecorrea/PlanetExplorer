using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Mounts;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Mounts
{
    /// <summary>
    /// Controlador procedural de VFX AAA por montaria (sigilos de passo magico para montarias sem asas,
    /// rastros de ponta de asa, propulsores de plasma, halos/astrolabios orbitantes, particulas reativas
    /// a velocidade e locomocao organica para FBXs estaticos).
    /// Seguro em URP, Built-in e EditMode headless (zero quadrados sem textura e zero vazamento de memoria).
    /// </summary>
    public sealed class MountVfxController : MonoBehaviour
    {
        private const int SteppingPoolSize = 12;
        private const int ThrusterShockPoolSize = 4;
        private const int MaxOrbitingRings = 3;
        private const float TeleportResetDistanceSq = 256f;
        private const float ShowcaseMinWindSpeed = 0.35f;
        private const float MaxSafeHdrChannel = 1.40f;
        private const float MaxSafeQuadHdrChannel = 1.25f;
        private const float ShockRingLifetimeSeconds = 0.28f;
        private const float ShockRingShowcaseFadeStartDist = 0.85f;
        private const float ShockRingShowcaseMaxDist = 1.65f;
        private const float ShockRingMaxScaleMul = 1.60f;

        private const string VfxRootName = "MountVfxRoot";

        private static readonly string[] WingTipBonePriorityL = { "Wing_L_4", "Wing_L_3", "Wing_L_2" };
        private static readonly string[] WingTipBonePriorityR = { "Wing_R_4", "Wing_R_3", "Wing_R_2" };

        private static readonly Dictionary<string, Texture2D> TextureCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int BaseMapProp = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexProp = Shader.PropertyToID("_MainTex");

        private sealed class SteppingPlatformSlot
        {
            public GameObject Go;
            public Transform Tr;
            public MeshRenderer Renderer;
            public bool Active;
            public bool LocalMode;
            public float Age;
            public float Lifetime;
            public float BaseRadius;
            public float StartAngleDeg;
            public float SpinSpeedDeg;
            public float DriftSpeed;
            public bool UseSecondaryColor;
            public bool SpawnedInFlight;
            public Vector3 WorldPos;
            public Quaternion WorldRot;
            public Vector3 LocalPos;
        }

        private sealed class ThrusterShockSlot
        {
            public GameObject Go;
            public Transform Tr;
            public MeshRenderer Renderer;
            public bool Active;
            public bool LocalMode;
            public float Age;
            public float Lifetime;
            public float BaseScale;
            public float DriftSpeed;
            public Vector3 WorldPos;
            public Quaternion WorldRot;
            public Vector3 LocalPos;
        }

        private sealed class HaloRingEntry
        {
            public Transform Pivot;
            public Transform QuadTr;
            public MeshRenderer Renderer;
            public Vector3 BaseEuler;
            public Vector3 BaseLocalPos;
            public float BaseScale;
            public float SpinSpeedDeg;
            public float WobbleAmpDeg;
            public float WobbleFreq;
            public float PhaseOffset;
            public Color TintColor;
        }

        private readonly List<Material> _ownedMaterials = new List<Material>(16);
        private readonly List<UnityEngine.Object> _ownedMeshes = new List<UnityEngine.Object>(4);

        private SteppingPlatformSlot[] _steppingPool;
        private ThrusterShockSlot[] _thrusterShockPool;
        private HaloRingEntry[] _haloRings;
        private MaterialPropertyBlock _mpb;

        private MountDefinition _definition;
        private MountVfxProfile _profile;
        private Transform _visualRoot;
        private Transform _modelInstance;
        private Light _antiGravLight;
        private GameObject _vfxRoot;
        private Transform _vfxRootTr;

        private Mesh _xzQuadMesh;
        private Mesh _xyQuadMesh;
        private Mesh _ribbonStripMesh;
        private Mesh _plumeStripMesh;

        private Bounds _localBounds;
        private float _halfSpanX;
        private float _heightY;
        private float _minY;
        private float _centerY;
        private float _rearZ;
        private float _frontZ;
        private float _wingTipY;
        private float _wingTipZ;

        private bool _configured;
        private bool _active;
        private bool _showcaseWindSimulated;
        private bool _hasModelBaseline;
        private bool _hasBakedSkeletalAnim;
        private Vector3 _baselineModelLocalPos;
        private Quaternion _baselineModelLocalRot = Quaternion.identity;

        private MountVfxStyle _activeStyle = MountVfxStyle.None;
        private float _clock;
        private float _animPhase;
        private float _pulsePhase;
        private float _stepSpawnTimer;
        private int _stepSpawnIndex;
        private int _stepSideSign = 1;
        private float _shockSpawnTimer;
        private int _shockSpawnIndex;
        private float _ribbonScrollOffset;
        private bool _hasLastRootWorldPos;
        private Vector3 _lastRootWorldPos;
        private bool _hasActiveSteppingPlatforms;

        // Under-mount idle double-ring pedestal halo
        private Transform _underOuterRingTr;
        private MeshRenderer _underOuterRingRenderer;
        private Transform _underInnerRingTr;
        private MeshRenderer _underInnerRingRenderer;

        // Wingtip ribbons (real trails for world travel + UV-scrolling wind ribbons for showcase)
        private TrailRenderer _wingTrailL;
        private TrailRenderer _wingTrailR;
        private Transform _windRibbonRootL;
        private Transform _windRibbonRootR;
        private MeshRenderer[] _windRibbonRenderers;
        private Material _windRibbonMat;
        private Transform _wingTipBoneL;
        private Transform _wingTipBoneR;

        // Thruster plumes
        private Transform _thrusterCoreRootL;
        private Transform _thrusterCoreRootR;
        private MeshRenderer[] _thrusterCoreRenderers;
        private ParticleSystem _thrusterJetL;
        private ParticleSystem _thrusterJetR;
        private Vector3 _shockRingSpawnLocalPos;

        // Ambient, ground wake, and speed slipstream particle systems
        private ParticleSystem _ambientAuraPs;
        private ParticleSystem _groundWakePs;
        private ParticleSystem _speedSlipstreamPs;

        private Color _primaryColor = Color.cyan;
        private Color _secondaryColor = new Color(0.9f, 0.8f, 0.45f, 1f);
        private Color _coreColor = Color.white;
        private Material _steppingMat;
        private Material _thrusterShockMat;

        public MountVfxStyle ActiveStyle => _activeStyle;
        public bool HasActiveSteppingPlatforms => _hasActiveSteppingPlatforms;

        public void Configure(
            MountDefinition def,
            MountVfxProfile profile,
            Transform visualRoot,
            Transform modelInstance,
            Light antiGravLight)
        {
            Clear();

            _definition = def;
            _profile = profile ?? (def != null
                ? MountVfxProfileCatalog.GetForMount(def.Id)
                : MountVfxProfileCatalog.Get(null));
            _visualRoot = visualRoot != null ? visualRoot : transform;
            _modelInstance = modelInstance;
            _antiGravLight = antiGravLight;
            _activeStyle = _profile != null ? _profile.Style : MountVfxStyle.None;

            if (_modelInstance != null)
            {
                _baselineModelLocalPos = _modelInstance.localPosition;
                _baselineModelLocalRot = _modelInstance.localRotation;
                _hasModelBaseline = true;

                Animation anim = _modelInstance.GetComponentInChildren<Animation>(true);
                bool hasLegacy = anim != null && anim.GetClipCount() > 0;
                Animator animator = _modelInstance.GetComponentInChildren<Animator>(true);
                _hasBakedSkeletalAnim = hasLegacy || (animator != null && animator.runtimeAnimatorController != null);

                if (_profile.SpawnWingtipTrails)
                {
                    Transform[] modelTransforms = _modelInstance.GetComponentsInChildren<Transform>(true);
                    _wingTipBoneL = FindBoneByPriority(modelTransforms, WingTipBonePriorityL);
                    _wingTipBoneR = FindBoneByPriority(modelTransforms, WingTipBonePriorityR);
                }
            }
            else
            {
                _hasModelBaseline = false;
                _hasBakedSkeletalAnim = false;
                _wingTipBoneL = null;
                _wingTipBoneR = null;
            }

            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            _primaryColor = ToSafeColor(_profile.PrimaryColor, 1.0f, 1.0f, MaxSafeQuadHdrChannel);
            _secondaryColor = ToSafeColor(_profile.SecondaryColor, 1.0f, 1.0f, MaxSafeQuadHdrChannel);
            _coreColor = ToSafeColor(_profile.CoreColor, 1.05f, 1.0f, MaxSafeHdrChannel);

            MeasureLocalBounds();
            CreateMeshes();
            CreateVfxRoot();

            BuildUnderMountPedestalRings();

            if (_profile.SpawnSteppingPlatforms)
            {
                BuildSteppingPlatformPool();
            }

            if (_profile.SpawnWingtipTrails)
            {
                BuildWingtipTrails();
            }

            if (_profile.SpawnThrusterPlumes)
            {
                BuildThrusterPlumes();
            }

            if (_profile.SpawnOrbitingHalo && _profile.OrbitingRingCount > 0)
            {
                BuildOrbitingHalos();
            }

            BuildParticleSystems();

            _hasLastRootWorldPos = true;
            _lastRootWorldPos = _visualRoot.position;
            _clock = 0f;
            _animPhase = 0f;
            _pulsePhase = 0f;
            _stepSpawnTimer = 0f;
            _stepSpawnIndex = 0;
            _stepSideSign = 1;
            _shockSpawnTimer = 0f;
            _shockSpawnIndex = 0;
            _ribbonScrollOffset = 0f;
            _hasActiveSteppingPlatforms = false;
            _configured = true;

            SetState(false, MountTravelMode.GroundHover, 0f, 0f, 0f);
        }

        public void SetShowcaseWindSimulated(bool enabled)
        {
            if (_showcaseWindSimulated == enabled)
            {
                return;
            }

            _showcaseWindSimulated = enabled;

            if (_groundWakePs != null)
            {
                ParticleSystem.MainModule main = _groundWakePs.main;
                main.simulationSpace = enabled
                    ? ParticleSystemSimulationSpace.Local
                    : ParticleSystemSimulationSpace.World;
            }

            if (_wingTrailL != null)
            {
                _wingTrailL.Clear();
                _wingTrailL.emitting = false;
            }

            if (_wingTrailR != null)
            {
                _wingTrailR.Clear();
                _wingTrailR.emitting = false;
            }

            if (!enabled)
            {
                SetWindRibbonsVisible(false, 0f, 0f, 0f);
            }
            else if (_profile != null && _profile.SpawnSteppingPlatforms && !_hasActiveSteppingPlatforms)
            {
                _stepSpawnTimer = Mathf.Max(0.10f, _profile.SteppingPlatformInterval);
            }
        }

        public void SetState(bool active, MountTravelMode mode, float flightBlend, float speedNormalized, float dt)
        {
            if (!_configured || _profile == null)
            {
                return;
            }

            float safeDt = dt > 0f ? Mathf.Min(dt, 0.1f) : 0f;
            float clampedFlight = Mathf.Clamp01(flightBlend);
            float clampedSpeed = Mathf.Clamp01(speedNormalized);
            float effectiveSpeed = _showcaseWindSimulated
                ? Mathf.Max(clampedSpeed, ShowcaseMinWindSpeed)
                : clampedSpeed;

            bool isTeleported = false;
            if (_visualRoot != null)
            {
                Vector3 currentWorldPos = _visualRoot.position;
                if (_hasLastRootWorldPos)
                {
                    if ((currentWorldPos - _lastRootWorldPos).sqrMagnitude > TeleportResetDistanceSq)
                    {
                        isTeleported = true;
                    }
                }
                _lastRootWorldPos = currentWorldPos;
                _hasLastRootWorldPos = true;
            }

            if (_vfxRoot != null && _vfxRoot.activeSelf != active)
            {
                _vfxRoot.SetActive(active);
            }

            bool wasActive = _active;
            _active = active;

            if (!active)
            {
                if (wasActive)
                {
                    ResetRuntimeVisuals();
                }
                else
                {
                    UpdateLight(false, clampedFlight, effectiveSpeed, 0f);
                    RestoreModelBaseline();
                }
                return;
            }

            if (!wasActive || isTeleported)
            {
                ClearTrails();
                if (isTeleported)
                {
                    RetireAllSteppingPlatforms();
                    RetireAllThrusterShocks();
                }
            }

            float baseFreq = Mathf.Max(0.4f, _profile.LocomotionBobFrequency);
            float rateScale = Mathf.Lerp(0.58f, 1.32f, effectiveSpeed);
            if (mode == MountTravelMode.Flight || clampedFlight > 0.35f)
            {
                rateScale *= 0.90f;
            }

            _clock += safeDt;
            _animPhase += safeDt * baseFreq * rateScale;
            _pulsePhase += safeDt * Mathf.Max(0.25f, _profile.EmissivePulseSpeed);

            float pulseWave = 0.5f + 0.5f * Mathf.Sin(_pulsePhase);
            float pulseValue = Mathf.Lerp(_profile.EmissivePulseMin, _profile.EmissivePulseMax, pulseWave);
            float normalizedPulse = Mathf.Clamp(pulseValue, 0.45f, 1.45f);

            UpdateProceduralLocomotion(mode, clampedFlight, effectiveSpeed);
            UpdateLight(true, clampedFlight, effectiveSpeed, pulseWave);
            UpdateUnderMountPedestalRings(clampedFlight, effectiveSpeed, pulseValue, safeDt);
            UpdateSteppingPlatforms(mode, clampedFlight, effectiveSpeed, normalizedPulse, safeDt);
            UpdateWingtipTrails(clampedFlight, effectiveSpeed, normalizedPulse, safeDt);
            UpdateThrusterPlumes(clampedFlight, effectiveSpeed, normalizedPulse, safeDt);
            UpdateOrbitingHalos(clampedFlight, effectiveSpeed, pulseValue, safeDt);
            UpdateParticleSystems(clampedFlight, effectiveSpeed, !wasActive);
        }

        public void Clear()
        {
            RestoreModelBaseline();

            if (_antiGravLight != null)
            {
                _antiGravLight.enabled = false;
            }

            if (_vfxRoot != null)
            {
                DestroyUnityObject(_vfxRoot);
                _vfxRoot = null;
                _vfxRootTr = null;
            }

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    DestroyUnityObject(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();

            for (int i = 0; i < _ownedMeshes.Count; i++)
            {
                if (_ownedMeshes[i] != null)
                {
                    DestroyUnityObject(_ownedMeshes[i]);
                }
            }
            _ownedMeshes.Clear();

            _xzQuadMesh = null;
            _xyQuadMesh = null;
            _ribbonStripMesh = null;
            _plumeStripMesh = null;

            _steppingPool = null;
            _steppingMat = null;
            _thrusterShockPool = null;
            _thrusterShockMat = null;
            _haloRings = null;

            _underOuterRingTr = null;
            _underOuterRingRenderer = null;
            _underInnerRingTr = null;
            _underInnerRingRenderer = null;

            _wingTrailL = null;
            _wingTrailR = null;
            _windRibbonRootL = null;
            _windRibbonRootR = null;
            _windRibbonRenderers = null;
            _windRibbonMat = null;
            _wingTipBoneL = null;
            _wingTipBoneR = null;

            _thrusterCoreRootL = null;
            _thrusterCoreRootR = null;
            _thrusterCoreRenderers = null;
            _thrusterJetL = null;
            _thrusterJetR = null;
            _shockRingSpawnLocalPos = Vector3.zero;

            _ambientAuraPs = null;
            _groundWakePs = null;
            _speedSlipstreamPs = null;

            _definition = null;
            _profile = null;
            _visualRoot = null;
            _modelInstance = null;
            _antiGravLight = null;
            _hasModelBaseline = false;
            _hasBakedSkeletalAnim = false;
            _hasLastRootWorldPos = false;
            _configured = false;
            _active = false;
            _showcaseWindSimulated = false;
            _clock = 0f;
            _activeStyle = MountVfxStyle.None;
            _hasActiveSteppingPlatforms = false;
        }

        private void OnDestroy()
        {
            Clear();
        }

        private void CreateVfxRoot()
        {
            var rootGo = new GameObject(VfxRootName);
            _vfxRoot = rootGo;
            _vfxRootTr = rootGo.transform;
            _vfxRootTr.SetParent(_visualRoot, false);
            _vfxRootTr.localPosition = Vector3.zero;
            _vfxRootTr.localRotation = Quaternion.identity;
            _vfxRootTr.localScale = Vector3.one;
            rootGo.layer = _visualRoot.gameObject.layer;
        }

        private void CreateMeshes()
        {
            _xzQuadMesh = BuildXzQuadMesh("MountVfx_XzQuad");
            _xyQuadMesh = BuildXyQuadMesh("MountVfx_XyQuad");
            _ribbonStripMesh = BuildRibbonStripMesh("MountVfx_RibbonStrip", 8, false);
            _plumeStripMesh = BuildRibbonStripMesh("MountVfx_PlumeStrip", 6, true);
            _ownedMeshes.Add(_xzQuadMesh);
            _ownedMeshes.Add(_xyQuadMesh);
            _ownedMeshes.Add(_ribbonStripMesh);
            _ownedMeshes.Add(_plumeStripMesh);
        }

        private void MeasureLocalBounds()
        {
            bool hasBounds = false;
            Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
            float leftmostX = float.PositiveInfinity;
            float leftmostY = 0f;
            float leftmostZ = 0f;
            float rightmostX = float.NegativeInfinity;
            float rightmostY = 0f;
            float rightmostZ = 0f;

            if (_modelInstance != null && _visualRoot != null)
            {
                if (MountBoundsUtility.TryMeasureBoundsInSpace(
                    _modelInstance.gameObject,
                    _visualRoot,
                    out Bounds measured,
                    out Vector3 leftmost,
                    out Vector3 rightmost,
                    out bool hasLateral))
                {
                    hasBounds = true;
                    combined = measured;
                    if (hasLateral)
                    {
                        leftmostX = leftmost.x;
                        leftmostY = leftmost.y;
                        leftmostZ = leftmost.z;
                        rightmostX = rightmost.x;
                        rightmostY = rightmost.y;
                        rightmostZ = rightmost.z;
                    }
                }
            }

            if (!hasBounds || combined.size.sqrMagnitude < 0.01f)
            {
                float fallbackWidth = _profile != null && _profile.HasWings ? 3.4f : 1.6f;
                combined = new Bounds(new Vector3(0f, 0.85f, 0f), new Vector3(fallbackWidth, 1.55f, 2.8f));
                leftmostX = -fallbackWidth * 0.5f;
                leftmostY = 0.95f;
                leftmostZ = -0.25f;
                rightmostX = fallbackWidth * 0.5f;
                rightmostY = 0.95f;
                rightmostZ = -0.25f;
            }

            _localBounds = combined;
            _halfSpanX = Mathf.Clamp(combined.extents.x, 0.45f, 4.2f);
            _heightY = Mathf.Clamp(combined.size.y, 0.7f, 4.5f);
            _minY = Mathf.Clamp(combined.min.y, -0.25f, 0.65f);
            _centerY = Mathf.Clamp(combined.center.y, 0.45f, 2.8f);
            _rearZ = Mathf.Clamp(combined.min.z, -3.5f, -0.35f);
            _frontZ = Mathf.Clamp(combined.max.z, 0.35f, 3.5f);

            float avgWingY = 0.5f * (leftmostY + rightmostY);
            float avgWingZ = 0.5f * (leftmostZ + rightmostZ);
            if (float.IsInfinity(leftmostX) || float.IsInfinity(rightmostX) || Mathf.Abs(avgWingY - _minY) < 0.05f)
            {
                _wingTipY = _minY + _heightY * 0.58f;
                _wingTipZ = combined.center.z - combined.extents.z * 0.14f;
            }
            else
            {
                _wingTipY = Mathf.Clamp(Mathf.Lerp(avgWingY, _minY + _heightY * 0.58f, 0.35f), _minY + 0.35f, _minY + _heightY * 0.92f);
                _wingTipZ = Mathf.Clamp(avgWingZ, _rearZ + 0.15f, _frontZ - 0.15f);
            }
        }

        private void BuildUnderMountPedestalRings()
        {
            float baseRadius = Mathf.Max(0.95f, _profile.SteppingPlatformRadius * 1.15f);
            if (_showcaseWindSimulated)
            {
                baseRadius = Mathf.Min(baseRadius, 1.75f);
            }

            string innerTexPath = string.Equals(_profile.GroundSigilTexturePath, MountVfxProfileCatalog.TexShockRing, StringComparison.Ordinal)
                ? MountVfxProfileCatalog.TexArcaneRune
                : MountVfxProfileCatalog.TexShockRing;

            Material outerMat = CreateAdditiveMaterial("MountUnderRingOuterMat", _profile.GroundSigilTexturePath, Color.white, 85);
            Material innerMat = CreateAdditiveMaterial("MountUnderRingInnerMat", innerTexPath, Color.white, 88);

            float groundY = Mathf.Max(0.03f, _minY + 0.03f);
            GameObject outerGo = CreateQuadObject("UnderMountPedestalRing_Outer", _vfxRootTr, _xzQuadMesh, outerMat);
            _underOuterRingTr = outerGo.transform;
            _underOuterRingTr.localPosition = new Vector3(_localBounds.center.x, groundY, _localBounds.center.z);
            _underOuterRingTr.localScale = Vector3.one * (baseRadius * 2f);
            _underOuterRingRenderer = outerGo.GetComponent<MeshRenderer>();

            GameObject innerGo = CreateQuadObject("UnderMountPedestalRing_Inner", _vfxRootTr, _xzQuadMesh, innerMat);
            _underInnerRingTr = innerGo.transform;
            _underInnerRingTr.localPosition = new Vector3(_localBounds.center.x, groundY + 0.015f, _localBounds.center.z);
            _underInnerRingTr.localScale = Vector3.one * (baseRadius * 1.44f);
            _underInnerRingRenderer = innerGo.GetComponent<MeshRenderer>();
        }

        private void BuildSteppingPlatformPool()
        {
            _steppingMat = CreateAdditiveMaterial(
                "MountSteppingSigilMat",
                _profile.GroundSigilTexturePath,
                Color.white,
                96);

            _steppingPool = new SteppingPlatformSlot[SteppingPoolSize];
            for (int i = 0; i < SteppingPoolSize; i++)
            {
                GameObject go = CreateQuadObject("SteppingSigil_" + i, _vfxRootTr, _xzQuadMesh, _steppingMat);
                go.SetActive(false);
                _steppingPool[i] = new SteppingPlatformSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Renderer = go.GetComponent<MeshRenderer>(),
                    Active = false
                };
            }
        }

        private void BuildWingtipTrails()
        {
            float tipX = _halfSpanX * 0.88f;
            Vector3 leftPos = ResolveWingTipLocalPos(_wingTipBoneL, new Vector3(-tipX, _wingTipY, _wingTipZ));
            Vector3 rightPos = ResolveWingTipLocalPos(_wingTipBoneR, new Vector3(tipX, _wingTipY, _wingTipZ));

            Material trailMat = CreateAdditiveMaterial(
                "MountWingtipTrailMat",
                _profile.RibbonTexturePath,
                Color.white,
                110);

            _wingTrailL = CreateWingtipTrail("WingtipTrail_L", leftPos, trailMat);
            _wingTrailR = CreateWingtipTrail("WingtipTrail_R", rightPos, trailMat);

            _windRibbonMat = CreateAdditiveMaterial(
                "MountWingtipWindRibbonMat",
                _profile.RibbonTexturePath,
                Color.white,
                112);

            _windRibbonRenderers = new MeshRenderer[4];
            _windRibbonRootL = CreateCrossedWindRibbon("WingtipWindRibbon_L", leftPos, _windRibbonMat, _windRibbonRenderers, 0);
            _windRibbonRootR = CreateCrossedWindRibbon("WingtipWindRibbon_R", rightPos, _windRibbonMat, _windRibbonRenderers, 2);
            SetWindRibbonsVisible(false, 0f, 0f, 0f);
        }

        private TrailRenderer CreateWingtipTrail(string name, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.layer = _vfxRoot.layer;
            Transform tr = go.transform;
            tr.SetParent(_vfxRootTr, false);
            tr.localPosition = localPos;
            tr.localRotation = Quaternion.identity;

            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = mat;
            trail.time = 0.55f;
            trail.minVertexDistance = 0.08f;
            trail.emitting = false;
            trail.autodestruct = false;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.widthMultiplier = 0.36f;

            var curve = new AnimationCurve();
            curve.AddKey(0.0f, 0.36f);
            curve.AddKey(0.14f, 0.92f);
            curve.AddKey(0.55f, 0.48f);
            curve.AddKey(1.0f, 0.02f);
            trail.widthCurve = curve;

            trail.colorGradient = BuildTrailGradient(_primaryColor, _coreColor, _secondaryColor);
            return trail;
        }

        private Transform CreateCrossedWindRibbon(string name, Vector3 localPos, Material mat, MeshRenderer[] outRenderers, int startIdx)
        {
            var root = new GameObject(name);
            root.layer = _vfxRoot.layer;
            Transform tr = root.transform;
            tr.SetParent(_vfxRootTr, false);
            tr.localPosition = localPos;
            tr.localRotation = Quaternion.identity;

            GameObject horiz = CreateQuadObject(name + "_H", tr, _ribbonStripMesh, mat);
            horiz.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
            outRenderers[startIdx] = horiz.GetComponent<MeshRenderer>();

            GameObject vert = CreateQuadObject(name + "_V", tr, _ribbonStripMesh, mat);
            vert.transform.localRotation = Quaternion.Euler(0f, 0f, -72f);
            outRenderers[startIdx + 1] = vert.GetComponent<MeshRenderer>();

            root.SetActive(false);
            return tr;
        }

        private void BuildThrusterPlumes()
        {
            bool hasCustomNozzle = ResolveThrusterNozzleLayout(
                out float spreadX,
                out float plumeY,
                out float plumeZ,
                out int nozzleCount,
                out float shockOriginZ);
            float centerOffsetX = hasCustomNozzle && _hasModelBaseline ? _baselineModelLocalPos.x : 0f;
            _shockRingSpawnLocalPos = new Vector3(centerOffsetX, plumeY, shockOriginZ);

            bool useWarmFlame = !_profile.IsHoverVehicle
                && _profile.PrimaryColor.R >= 0.70f
                && _profile.PrimaryColor.B <= 0.58f;
            string coreTexPath = useWarmFlame
                ? MountVfxProfileCatalog.TexFlameWisp
                : MountVfxProfileCatalog.TexSoftGlow;
            Mesh coreMesh = useWarmFlame ? _plumeStripMesh : _ribbonStripMesh;

            Material coreMat = CreateAdditiveMaterial(
                "MountThrusterCoreMat",
                coreTexPath,
                Color.white,
                118);

            Material jetMat = CreateAdditiveMaterial(
                "MountThrusterJetPsMat",
                useWarmFlame ? MountVfxProfileCatalog.TexFlameWisp : MountVfxProfileCatalog.TexSoftGlow,
                Color.white,
                115);

            if (nozzleCount <= 1)
            {
                Vector3 centerPos = new Vector3(centerOffsetX, plumeY, plumeZ);
                _thrusterCoreRenderers = new MeshRenderer[2];
                _thrusterCoreRootL = CreateThrusterCore("ThrusterCore_C", centerPos, coreMesh, coreMat, _thrusterCoreRenderers, 0);
                _thrusterCoreRootR = null;
                _thrusterJetL = CreateThrusterParticleSystem("ThrusterJetPS_C", centerPos, jetMat);
                _thrusterJetR = null;
            }
            else
            {
                Vector3 leftPos = new Vector3(centerOffsetX - spreadX, plumeY, plumeZ);
                Vector3 rightPos = new Vector3(centerOffsetX + spreadX, plumeY, plumeZ);
                _thrusterCoreRenderers = new MeshRenderer[4];
                _thrusterCoreRootL = CreateThrusterCore("ThrusterCore_L", leftPos, coreMesh, coreMat, _thrusterCoreRenderers, 0);
                _thrusterCoreRootR = CreateThrusterCore("ThrusterCore_R", rightPos, coreMesh, coreMat, _thrusterCoreRenderers, 2);
                _thrusterJetL = CreateThrusterParticleSystem("ThrusterJetPS_L", leftPos, jetMat);
                _thrusterJetR = CreateThrusterParticleSystem("ThrusterJetPS_R", rightPos, jetMat);
            }

            _thrusterShockMat = CreateAdditiveMaterial(
                "MountThrusterShockMat",
                MountVfxProfileCatalog.TexShockRing,
                Color.white,
                120);

            _thrusterShockPool = new ThrusterShockSlot[ThrusterShockPoolSize];
            for (int i = 0; i < ThrusterShockPoolSize; i++)
            {
                GameObject go = CreateQuadObject("ThrusterShockRing_" + i, _vfxRootTr, _xyQuadMesh, _thrusterShockMat);
                go.SetActive(false);
                _thrusterShockPool[i] = new ThrusterShockSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Renderer = go.GetComponent<MeshRenderer>(),
                    Active = false
                };
            }
        }

        private bool ResolveThrusterNozzleLayout(
            out float spreadX,
            out float plumeY,
            out float plumeZ,
            out int nozzleCount,
            out float shockOriginZ)
        {
            string mountId = _definition != null ? _definition.Id : (_profile != null ? _profile.Id : null);
            float modelScale = (_modelInstance != null && _modelInstance.localScale.x > 0.01f)
                ? Mathf.Clamp(_modelInstance.localScale.x, 0.2f, 3f)
                : 1f;
            float offsetY = _hasModelBaseline ? _baselineModelLocalPos.y : 0f;
            float offsetZ = _hasModelBaseline ? _baselineModelLocalPos.z : 0f;

            if (string.Equals(mountId, "mount_anu_solaris_skiff", StringComparison.Ordinal))
            {
                spreadX = 0.222f * modelScale;
                plumeY = offsetY + 0.620f * modelScale;
                plumeZ = offsetZ - 1.62f * modelScale;
                nozzleCount = 2;
                shockOriginZ = Mathf.Min(plumeZ - 0.12f, _rearZ - 0.03f);
                return true;
            }

            if (string.Equals(mountId, "mount_anu_zephyr_speeder", StringComparison.Ordinal))
            {
                spreadX = 0.170f * modelScale;
                plumeY = offsetY + 0.479f * modelScale;
                plumeZ = offsetZ - 1.35f * modelScale;
                nozzleCount = 2;
                shockOriginZ = Mathf.Min(plumeZ - 0.12f, _rearZ - 0.03f);
                return true;
            }

            if (string.Equals(mountId, "mount_void_prism_drill", StringComparison.Ordinal))
            {
                spreadX = 0f;
                plumeY = offsetY + 1.08f * modelScale;
                plumeZ = offsetZ - 1.32f * modelScale;
                nozzleCount = 1;
                shockOriginZ = offsetZ - 1.72f * modelScale;
                return true;
            }

            spreadX = Mathf.Clamp(_halfSpanX * 0.24f, 0.16f, 0.52f);
            plumeY = Mathf.Clamp(_minY + _heightY * 0.42f, 0.25f, 1.65f);
            plumeZ = _rearZ - 0.04f;
            nozzleCount = 2;
            shockOriginZ = _rearZ - 0.18f;
            return false;
        }

        private Transform CreateThrusterCore(string name, Vector3 localPos, Mesh mesh, Material mat, MeshRenderer[] outRenderers, int startIdx)
        {
            var root = new GameObject(name);
            root.layer = _vfxRoot.layer;
            Transform tr = root.transform;
            tr.SetParent(_vfxRootTr, false);
            tr.localPosition = localPos;
            tr.localRotation = Quaternion.identity;

            GameObject a = CreateQuadObject(name + "_A", tr, mesh, mat);
            a.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            outRenderers[startIdx] = a.GetComponent<MeshRenderer>();

            GameObject b = CreateQuadObject(name + "_B", tr, mesh, mat);
            b.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            outRenderers[startIdx + 1] = b.GetComponent<MeshRenderer>();

            return tr;
        }

        private ParticleSystem CreateThrusterParticleSystem(string name, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.layer = _vfxRoot.layer;
            Transform tr = go.transform;
            tr.SetParent(_vfxRootTr, false);
            tr.localPosition = localPos;
            tr.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.44f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                WithAlpha(_coreColor, 0.85f),
                WithAlpha(_primaryColor, 0.72f));
            main.maxParticles = 32;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 16f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.08f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = BuildFadeGradient(_coreColor, _primaryColor, _secondaryColor, 0.82f);

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0f, 0.65f);
            sizeCurve.AddKey(0.22f, 1.0f);
            sizeCurve.AddKey(1f, 0.12f);
            sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 1.65f;
                r.velocityScale = 0.06f;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return ps;
        }

        private void BuildOrbitingHalos()
        {
            int count = Mathf.Clamp(_profile.OrbitingRingCount, 1, MaxOrbitingRings);
            _haloRings = new HaloRingEntry[count];
            Material haloMat = CreateAdditiveMaterial(
                "MountOrbitingHaloMat",
                _profile.HaloTexturePath,
                Color.white,
                104);

            float footprint = Mathf.Clamp(Mathf.Max(_halfSpanX * 2f, _frontZ - _rearZ) * 0.92f, 1.55f, 3.25f);
            float baseY = Mathf.Max(0.055f, _minY + 0.055f);

            Vector3[] presetEulers =
            {
                Vector3.zero,
                new Vector3(4.5f, 0f, -3.5f),
                new Vector3(-4.0f, 0f, 4.5f)
            };
            float[] scaleMul = { 0.92f, 1.12f, 0.68f };
            float[] spinDeg = { 26f, -34f, 44f };
            float[] wobbleAmp = { 1.2f, 2.2f, 2.8f };
            float[] wobbleFreq = { 0.85f, 1.15f, 1.45f };
            Color[] tints = { _primaryColor, _secondaryColor, Color.Lerp(_coreColor, _primaryColor, 0.45f) };

            for (int i = 0; i < count; i++)
            {
                var pivotGo = new GameObject("OrbitingHaloPivot_" + i);
                pivotGo.layer = _vfxRoot.layer;
                Transform pivotTr = pivotGo.transform;
                pivotTr.SetParent(_vfxRootTr, false);

                Vector3 basePos = new Vector3(_localBounds.center.x, baseY + i * 0.055f, _localBounds.center.z);
                pivotTr.localPosition = basePos;
                pivotTr.localRotation = Quaternion.Euler(presetEulers[i]);

                GameObject quadGo = CreateQuadObject("OrbitingHaloQuad_" + i, pivotTr, _xzQuadMesh, haloMat);
                Transform quadTr = quadGo.transform;
                float ringSize = footprint * scaleMul[i];
                if (_showcaseWindSimulated)
                {
                    ringSize = Mathf.Min(ringSize, 3.85f);
                }
                quadTr.localScale = Vector3.one * ringSize;

                _haloRings[i] = new HaloRingEntry
                {
                    Pivot = pivotTr,
                    QuadTr = quadTr,
                    Renderer = quadGo.GetComponent<MeshRenderer>(),
                    BaseEuler = presetEulers[i],
                    BaseLocalPos = basePos,
                    BaseScale = ringSize,
                    SpinSpeedDeg = spinDeg[i],
                    WobbleAmpDeg = wobbleAmp[i],
                    WobbleFreq = wobbleFreq[i],
                    PhaseOffset = i * 2.09f,
                    TintColor = tints[i]
                };
            }
        }

        private void BuildParticleSystems()
        {
            float pScale = Mathf.Clamp(_profile.ParticleScale, 0.18f, 0.90f);

            // System A: Ambient rising/orbiting aura
            Material auraMat = CreateAdditiveMaterial("MountAmbientAuraMat", _profile.ParticleTexturePath, Color.white, 108);
            _ambientAuraPs = CreateAmbientAuraSystem(auraMat, pScale);

            // System B: Ground / hoof wake burst (richer for wingless creatures)
            string wakeTex = _profile.HasWings ? MountVfxProfileCatalog.TexStarSpark : _profile.ParticleTexturePath;
            Material wakeMat = CreateAdditiveMaterial("MountGroundWakeMat", wakeTex, Color.white, 102);
            _groundWakePs = CreateGroundWakeSystem(wakeMat, pScale);

            // System C: Speed slipstream streaks
            Material slipMat = CreateAdditiveMaterial("MountSpeedSlipstreamMat", MountVfxProfileCatalog.TexSoftGlow, Color.white, 106);
            _speedSlipstreamPs = CreateSlipstreamSystem(slipMat);
        }

        private ParticleSystem CreateAmbientAuraSystem(Material mat, float pScale)
        {
            var go = new GameObject("AmbientAuraPS");
            go.layer = _vfxRoot.layer;
            Transform tr = go.transform;
            tr.SetParent(_vfxRootTr, false);
            tr.localPosition = new Vector3(0f, _centerY, _localBounds.center.z);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(pScale * 0.42f, pScale * 0.85f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                WithAlpha(_primaryColor, 0.72f),
                WithAlpha(_secondaryColor, 0.65f));
            main.maxParticles = 34;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 7f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(_halfSpanX * 1.45f, _heightY * 0.72f, Mathf.Max(1.4f, _frontZ - _rearZ) * 0.78f);

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.32f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.18f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.55f);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = BuildSmoothPulseGradient(_primaryColor, _coreColor, _secondaryColor, 0.72f);

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0f, 0.1f);
            sizeCurve.AddKey(0.28f, 1.0f);
            sizeCurve.AddKey(0.75f, 0.65f);
            sizeCurve.AddKey(1f, 0.0f);
            sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return ps;
        }

        private ParticleSystem CreateGroundWakeSystem(Material mat, float pScale)
        {
            var go = new GameObject("GroundWakePS");
            go.layer = _vfxRoot.layer;
            Transform tr = go.transform;
            tr.SetParent(_vfxRootTr, false);
            tr.localPosition = new Vector3(0f, Mathf.Max(0.08f, _minY + 0.10f), _localBounds.center.z - 0.15f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1.5f;
            main.simulationSpace = _showcaseWindSimulated
                ? ParticleSystemSimulationSpace.Local
                : ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(pScale * 0.45f, pScale * 0.92f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                WithAlpha(_primaryColor, 0.78f),
                WithAlpha(_coreColor, 0.70f));
            main.maxParticles = _profile.HasWings ? 26 : 42;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(_halfSpanX * 0.92f, 0.18f, Mathf.Max(0.9f, (_frontZ - _rearZ) * 0.52f));

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.42f);
            vel.z = new ParticleSystem.MinMaxCurve(-2.4f);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = BuildFadeGradient(_coreColor, _primaryColor, _secondaryColor, 0.80f);

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0f, 0.35f);
            sizeCurve.AddKey(0.20f, 1.0f);
            sizeCurve.AddKey(1f, 0.08f);
            sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return ps;
        }

        private ParticleSystem CreateSlipstreamSystem(Material mat)
        {
            var go = new GameObject("SpeedSlipstreamPS");
            go.layer = _vfxRoot.layer;
            Transform tr = go.transform;
            tr.SetParent(_vfxRootTr, false);
            tr.localPosition = new Vector3(0f, _centerY, _frontZ + 0.65f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.11f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                WithAlpha(_coreColor, 0.68f),
                WithAlpha(_primaryColor, 0.52f));
            main.maxParticles = 34;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(_halfSpanX * 1.95f, _heightY * 1.25f, 0.45f);

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(-9.5f);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = BuildSmoothPulseGradient(_coreColor, _primaryColor, _secondaryColor, 0.62f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 3.2f;
                r.velocityScale = 0.085f;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return ps;
        }

        private void UpdateProceduralLocomotion(MountTravelMode mode, float flightBlend, float speedNorm)
        {
            if (_modelInstance == null || !_hasModelBaseline)
            {
                return;
            }

            if ((_profile != null && _profile.IsHoverVehicle) || _hasBakedSkeletalAnim)
            {
                RestoreModelBaseline();
                return;
            }

            float motionWeight = Mathf.Lerp(0.45f, 1.0f, Mathf.Max(speedNorm, flightBlend * 0.65f));
            float rawBob = Mathf.Sin(_animPhase);

            bool keepFeetAboveFloor = mode == MountTravelMode.GroundHover
                && flightBlend < 0.08f
                && (_definition == null || _definition.GroundHoverHeightMeters <= 0.01f);

            float bobDelta = keepFeetAboveFloor
                ? (0.5f + 0.5f * rawBob) * _profile.LocomotionBobAmplitude * 0.72f * motionWeight
                : rawBob * _profile.LocomotionBobAmplitude * motionWeight;

            float pitchWeight = Mathf.Lerp(0.28f, 1.0f, speedNorm);
            float stridePitch = Mathf.Sin(_animPhase - 0.55f) * _profile.StridePitchDeg * pitchWeight;

            float swayWeight = Mathf.Lerp(0.42f, 1.0f, Mathf.Max(flightBlend, speedNorm * 0.75f));
            float swayRoll = Mathf.Sin(_animPhase * 0.5f) * _profile.WingSwayAmplitudeDeg * swayWeight;

            _modelInstance.localPosition = _baselineModelLocalPos + new Vector3(0f, bobDelta, 0f);
            _modelInstance.localRotation = _baselineModelLocalRot * Quaternion.Euler(stridePitch, 0f, swayRoll);
        }

        private void RestoreModelBaseline()
        {
            if (_modelInstance != null && _hasModelBaseline)
            {
                _modelInstance.localPosition = _baselineModelLocalPos;
                _modelInstance.localRotation = _baselineModelLocalRot;
            }
        }

        private void UpdateLight(bool active, float flightBlend, float speedNorm, float pulseWave)
        {
            if (_antiGravLight == null)
            {
                return;
            }

            _antiGravLight.enabled = active;
            if (!active || _profile == null)
            {
                return;
            }

            Color tinted = Color.Lerp(_primaryColor, _coreColor, 0.14f + pulseWave * 0.12f);
            tinted.a = 1f;
            _antiGravLight.color = tinted;
            _antiGravLight.range = Mathf.Max(2.0f, _profile.AuraLightRange + flightBlend * 0.65f);

            if (_profile.IsHoverVehicle)
            {
                float pulseFactor = 1f + Mathf.Sin(_clock * 1.4f) * HoverVehicleMotionRules.LightPulseAmplitude;
                _antiGravLight.intensity = Mathf.Clamp(_profile.AuraLightIntensity * pulseFactor, 0.15f, 2.2f);
            }
            else
            {
                float pulseFactor = Mathf.Lerp(0.84f, 1.14f, pulseWave);
                float activityBoost = Mathf.Lerp(0.78f, 1.08f, Mathf.Max(speedNorm, flightBlend * 0.6f));
                _antiGravLight.intensity = Mathf.Clamp(_profile.AuraLightIntensity * pulseFactor * activityBoost, 0.15f, 2.2f);
            }
        }

        private void UpdateUnderMountPedestalRings(float flightBlend, float speedNorm, float pulseValue, float dt)
        {
            if (_underOuterRingTr == null || _underInnerRingTr == null)
            {
                return;
            }

            float speedFade = _profile.SpawnSteppingPlatforms
                ? Mathf.Lerp(1.0f, 0.34f, Mathf.Clamp01(speedNorm * 1.4f))
                : Mathf.Lerp(0.95f, 0.56f, speedNorm);

            float flightFade = _profile.SpawnSteppingPlatforms
                ? Mathf.Lerp(1.0f, 0.68f, flightBlend)
                : Mathf.Lerp(1.0f, 0.32f, flightBlend);

            float baseRadius = Mathf.Max(0.95f, _profile.SteppingPlatformRadius * 1.15f);
            if (_showcaseWindSimulated)
            {
                baseRadius = Mathf.Min(baseRadius, 1.75f);
            }
            float breathe = Mathf.Lerp(0.96f, 1.05f, Mathf.Clamp01((pulseValue - _profile.EmissivePulseMin)
                / Mathf.Max(0.05f, _profile.EmissivePulseMax - _profile.EmissivePulseMin)));

            float outerSpin = dt * Mathf.Lerp(18f, 44f, speedNorm);
            _underOuterRingTr.Rotate(0f, outerSpin, 0f, Space.Self);
            _underInnerRingTr.Rotate(0f, -outerSpin * 1.45f, 0f, Space.Self);

            _underOuterRingTr.localScale = Vector3.one * (baseRadius * 2f * breathe);
            _underInnerRingTr.localScale = Vector3.one * (baseRadius * 1.44f * (2f - breathe));

            float outerAlpha = 0.58f * speedFade * flightFade;
            float innerAlpha = 0.46f * speedFade * flightFade;
            ApplyColorBlock(_underOuterRingRenderer, ScaleRgbAlpha(_primaryColor, 0.95f, outerAlpha));
            ApplyColorBlock(_underInnerRingRenderer, ScaleRgbAlpha(_secondaryColor, 0.95f, innerAlpha));
        }

        private void UpdateSteppingPlatforms(
            MountTravelMode mode,
            float flightBlend,
            float speedNorm,
            float pulseNorm,
            float dt)
        {
            if (_steppingPool == null || _steppingPool.Length == 0 || !_profile.SpawnSteppingPlatforms)
            {
                _hasActiveSteppingPlatforms = false;
                return;
            }

            bool shouldSpawn = speedNorm >= 0.08f;
            if (shouldSpawn)
            {
                float interval = Mathf.Lerp(
                    Mathf.Max(0.10f, _profile.SteppingPlatformInterval),
                    Mathf.Max(0.085f, _profile.SteppingPlatformInterval * 0.56f),
                    speedNorm);

                _stepSpawnTimer += dt;
                if (_stepSpawnTimer >= interval)
                {
                    _stepSpawnTimer = 0f;
                    SpawnSteppingPlatform(mode, flightBlend, speedNorm);
                }
            }
            else
            {
                _stepSpawnTimer = Mathf.Min(_stepSpawnTimer, _profile.SteppingPlatformInterval * 0.5f);
            }

            Vector3 rootScale = _vfxRootTr != null ? _vfxRootTr.lossyScale : Vector3.one;
            float invScaleX = Mathf.Abs(rootScale.x) > 0.001f ? 1f / Mathf.Abs(rootScale.x) : 1f;
            float invScaleY = Mathf.Abs(rootScale.y) > 0.001f ? 1f / Mathf.Abs(rootScale.y) : 1f;
            float invScaleZ = Mathf.Abs(rootScale.z) > 0.001f ? 1f / Mathf.Abs(rootScale.z) : 1f;
            float avgInvScale = (invScaleX + invScaleY + invScaleZ) / 3f;

            bool anyActive = false;
            Vector3 rootWorldPos = _visualRoot != null ? _visualRoot.position : Vector3.zero;

            for (int i = 0; i < _steppingPool.Length; i++)
            {
                SteppingPlatformSlot slot = _steppingPool[i];
                if (!slot.Active || slot.Go == null)
                {
                    continue;
                }

                slot.Age += dt;
                if (slot.Age >= slot.Lifetime || (!slot.LocalMode && (slot.WorldPos - rootWorldPos).sqrMagnitude > TeleportResetDistanceSq))
                {
                    slot.Active = false;
                    slot.Go.SetActive(false);
                    continue;
                }

                float edgeFade = 1f;
                if (slot.LocalMode)
                {
                    slot.LocalPos.z -= slot.DriftSpeed * dt;
                    if (slot.SpawnedInFlight)
                    {
                        slot.LocalPos.y -= 0.34f * dt;
                    }

                    float radialDist = Mathf.Sqrt(slot.LocalPos.x * slot.LocalPos.x + slot.LocalPos.z * slot.LocalPos.z);
                    if (radialDist >= 2.00f)
                    {
                        slot.Active = false;
                        slot.Go.SetActive(false);
                        continue;
                    }

                    edgeFade = 1f - SmoothStep01((radialDist - 1.25f) / 0.70f);
                }

                anyActive = true;
                float t = Mathf.Clamp01(slot.Age / Mathf.Max(0.05f, slot.Lifetime));
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                float scaleFactor = Mathf.Lerp(0.72f, 1.18f, eased);
                float diameter = slot.BaseRadius * 2f * scaleFactor;

                float fadeIn = SmoothStep01(t / 0.14f);
                float fadeOut = t <= 0.14f ? 1f : Mathf.Pow(1f - (t - 0.14f) / 0.86f, 1.45f);
                float alpha = Mathf.Clamp01(fadeIn * fadeOut * edgeFade * (slot.SpawnedInFlight ? 0.92f : 0.82f));

                Color baseTint = slot.UseSecondaryColor ? _secondaryColor : _primaryColor;
                float coreFlash = t < 0.22f ? (1f - t / 0.22f) * 0.55f : 0f;
                Color tint = Color.Lerp(baseTint, _coreColor, coreFlash);
                float rgbScale = Mathf.Lerp(0.92f, 1.18f, Mathf.Clamp01(pulseNorm - 0.45f));

                float spinAngle = slot.StartAngleDeg + slot.SpinSpeedDeg * slot.Age;

                if (slot.LocalMode)
                {
                    slot.Tr.localPosition = slot.LocalPos;
                    slot.Tr.localRotation = Quaternion.Euler(0f, spinAngle, 0f);
                    slot.Tr.localScale = Vector3.one * diameter;
                }
                else
                {
                    Vector3 worldP = slot.WorldPos;
                    if (slot.SpawnedInFlight)
                    {
                        worldP.y -= 0.38f * slot.Age;
                    }
                    slot.Tr.position = worldP;
                    slot.Tr.rotation = slot.WorldRot * Quaternion.Euler(0f, spinAngle, 0f);
                    slot.Tr.localScale = new Vector3(diameter * invScaleX, avgInvScale, diameter * invScaleZ);
                }

                ApplyColorBlock(slot.Renderer, ScaleRgbAlpha(tint, rgbScale, alpha));
            }

            _hasActiveSteppingPlatforms = anyActive;
        }

        private void SpawnSteppingPlatform(MountTravelMode mode, float flightBlend, float speedNorm)
        {
            if (_steppingPool == null || _steppingPool.Length == 0 || _visualRoot == null)
            {
                return;
            }

            SteppingPlatformSlot slot = _steppingPool[_stepSpawnIndex];
            _stepSpawnIndex = (_stepSpawnIndex + 1) % _steppingPool.Length;

            bool isFlight = mode == MountTravelMode.Flight || flightBlend > 0.35f;
            float lateral = _profile.IsHoverVehicle ? 0f : _stepSideSign * Mathf.Clamp(_halfSpanX * 0.24f, 0.14f, 0.36f);
            _stepSideSign = -_stepSideSign;

            bool localMode = _showcaseWindSimulated;
            float discY = Mathf.Max(0.03f, _minY + (isFlight ? 0.01f : 0.04f));
            float radius = Mathf.Max(0.65f, _profile.SteppingPlatformRadius * Mathf.Lerp(0.88f, 1.12f, isFlight ? 1f : speedNorm));
            if (localMode)
            {
                radius = Mathf.Min(radius, 0.92f);
            }

            slot.Active = true;
            slot.LocalMode = localMode;
            slot.Age = 0f;
            slot.Lifetime = localMode
                ? Mathf.Lerp(0.75f, 0.50f, speedNorm)
                : Mathf.Lerp(1.05f, 0.72f, speedNorm);
            slot.BaseRadius = radius;
            slot.StartAngleDeg = (_stepSpawnIndex * 47f) % 360f;
            slot.SpinSpeedDeg = (_stepSideSign > 0 ? 1f : -1f) * Mathf.Lerp(28f, 54f, speedNorm);
            slot.UseSecondaryColor = (_stepSpawnIndex & 1) == 1;
            slot.SpawnedInFlight = isFlight;
            slot.DriftSpeed = localMode
                ? Mathf.Lerp(1.6f, 3.4f, speedNorm)
                : Mathf.Lerp(2.4f, 6.2f, speedNorm);

            if (slot.LocalMode)
            {
                slot.LocalPos = new Vector3(lateral, discY, _profile.IsHoverVehicle ? 0.05f : 0.25f);
                slot.Tr.localPosition = slot.LocalPos;
                slot.Tr.localRotation = Quaternion.Euler(0f, slot.StartAngleDeg, 0f);
            }
            else
            {
                Vector3 localSpawn = new Vector3(lateral, discY, _profile.IsHoverVehicle ? -0.10f : -0.02f);
                slot.WorldPos = _visualRoot.TransformPoint(localSpawn);
                slot.WorldRot = Quaternion.Euler(0f, _visualRoot.eulerAngles.y, 0f);
                slot.Tr.position = slot.WorldPos;
                slot.Tr.rotation = slot.WorldRot * Quaternion.Euler(0f, slot.StartAngleDeg, 0f);
            }

            slot.Go.SetActive(true);
            _hasActiveSteppingPlatforms = true;
        }

        private void RetireAllSteppingPlatforms()
        {
            if (_steppingPool == null)
            {
                return;
            }

            for (int i = 0; i < _steppingPool.Length; i++)
            {
                _steppingPool[i].Active = false;
                if (_steppingPool[i].Go != null)
                {
                    _steppingPool[i].Go.SetActive(false);
                }
            }
            _hasActiveSteppingPlatforms = false;
        }

        private void UpdateWingtipTrails(float flightBlend, float speedNorm, float pulseNorm, float dt)
        {
            if (!_profile.SpawnWingtipTrails)
            {
                return;
            }

            float tipX = _halfSpanX * 0.88f;
            Vector3 leftPos = ResolveWingTipLocalPos(_wingTipBoneL, new Vector3(-tipX, _wingTipY, _wingTipZ));
            Vector3 rightPos = ResolveWingTipLocalPos(_wingTipBoneR, new Vector3(tipX, _wingTipY, _wingTipZ));

            if (_wingTrailL != null)
            {
                _wingTrailL.transform.localPosition = leftPos;
            }
            if (_wingTrailR != null)
            {
                _wingTrailR.transform.localPosition = rightPos;
            }
            if (_windRibbonRootL != null)
            {
                _windRibbonRootL.localPosition = leftPos;
            }
            if (_windRibbonRootR != null)
            {
                _windRibbonRootR.localPosition = rightPos;
            }

            float intensity = Mathf.Max(flightBlend, speedNorm);
            bool emitWorldTrail = !_showcaseWindSimulated && intensity > 0.12f;
            float widthMul = Mathf.Lerp(0.18f, 0.52f, intensity);
            float trailTime = Mathf.Lerp(0.32f, 0.80f, intensity);

            if (_wingTrailL != null)
            {
                _wingTrailL.emitting = emitWorldTrail;
                _wingTrailL.widthMultiplier = widthMul;
                _wingTrailL.time = trailTime;
            }

            if (_wingTrailR != null)
            {
                _wingTrailR.emitting = emitWorldTrail;
                _wingTrailR.widthMultiplier = widthMul;
                _wingTrailR.time = trailTime;
            }

            bool showWindRibbons = _showcaseWindSimulated && intensity > 0.08f;
            SetWindRibbonsVisible(showWindRibbons, intensity, pulseNorm, dt);
        }

        private void SetWindRibbonsVisible(bool visible, float intensity, float pulseNorm, float dt)
        {
            if (_windRibbonRootL != null && _windRibbonRootL.gameObject.activeSelf != visible)
            {
                _windRibbonRootL.gameObject.SetActive(visible);
            }
            if (_windRibbonRootR != null && _windRibbonRootR.gameObject.activeSelf != visible)
            {
                _windRibbonRootR.gameObject.SetActive(visible);
            }

            if (!visible || _windRibbonRenderers == null)
            {
                return;
            }

            _ribbonScrollOffset = (_ribbonScrollOffset + dt * Mathf.Lerp(1.2f, 3.2f, intensity)) % 1f;
            if (_windRibbonMat != null)
            {
                Vector2 offset = new Vector2(_ribbonScrollOffset, 0f);
                if (_windRibbonMat.HasProperty(BaseMapProp))
                {
                    _windRibbonMat.SetTextureOffset(BaseMapProp, offset);
                }
                if (_windRibbonMat.HasProperty(MainTexProp))
                {
                    _windRibbonMat.SetTextureOffset(MainTexProp, offset);
                }
            }

            float length = Mathf.Lerp(0.75f, 2.10f, intensity);
            float thickness = Mathf.Lerp(0.14f, 0.28f, intensity);
            float maxYawDeg = _profile != null && _profile.IsHoverVehicle
                ? HoverVehicleMotionRules.WindRibbonMaxYawDeg
                : 5.5f;
            float maxPitchDeg = _profile != null && _profile.IsHoverVehicle
                ? HoverVehicleMotionRules.WindRibbonMaxPitchDeg
                : 3.5f;
            float swayYaw = Mathf.Sin(_animPhase * 1.15f) * maxYawDeg;
            float swayPitch = Mathf.Cos(_animPhase * 0.9f) * maxPitchDeg;

            _windRibbonRootL.localScale = new Vector3(thickness, thickness, length);
            _windRibbonRootR.localScale = new Vector3(thickness, thickness, length);
            _windRibbonRootL.localRotation = Quaternion.Euler(swayPitch, swayYaw, 0f);
            _windRibbonRootR.localRotation = Quaternion.Euler(-swayPitch * 0.8f, -swayYaw, 0f);

            Color c = ScaleRgbAlpha(Color.Lerp(_primaryColor, _secondaryColor, 0.35f),
                Mathf.Lerp(0.88f, 1.12f, Mathf.Clamp01(pulseNorm - 0.45f)),
                Mathf.Lerp(0.35f, 0.78f, intensity));

            for (int i = 0; i < _windRibbonRenderers.Length; i++)
            {
                ApplyColorBlock(_windRibbonRenderers[i], c);
            }
        }

        private Vector3 ResolveWingTipLocalPos(Transform wingTipBone, Vector3 fallbackLocalPos)
        {
            if (wingTipBone != null && _visualRoot != null)
            {
                return _visualRoot.InverseTransformPoint(wingTipBone.position);
            }

            return fallbackLocalPos;
        }

        private static Transform FindBoneByPriority(Transform[] transforms, string[] priorityNames)
        {
            if (transforms == null || priorityNames == null)
            {
                return null;
            }

            for (int p = 0; p < priorityNames.Length; p++)
            {
                string target = priorityNames[p];
                for (int i = 0; i < transforms.Length; i++)
                {
                    Transform candidate = transforms[i];
                    if (candidate != null && string.Equals(candidate.name, target, StringComparison.OrdinalIgnoreCase))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private void UpdateThrusterPlumes(float flightBlend, float speedNorm, float pulseNorm, float dt)
        {
            if (!_profile.SpawnThrusterPlumes)
            {
                return;
            }

            float thrust = Mathf.Clamp01(Mathf.Lerp(0.22f, 1.0f, Mathf.Max(speedNorm, flightBlend * 0.78f)));
            float flicker = _profile.IsHoverVehicle
                ? 1.0f - HoverVehicleMotionRules.ThrusterFlickerAmplitude * 0.5f
                    + HoverVehicleMotionRules.ThrusterFlickerAmplitude * Mathf.Sin(_pulsePhase * 2.2f)
                : 0.92f + 0.14f * Mathf.Sin(_pulsePhase * 4.8f);
            float length = Mathf.Lerp(0.45f, 2.05f, thrust) * flicker;
            float width = Mathf.Lerp(0.18f, 0.46f, thrust) * flicker;

            if (_thrusterCoreRootL != null)
            {
                _thrusterCoreRootL.localScale = new Vector3(width, width, length);
            }
            if (_thrusterCoreRootR != null)
            {
                _thrusterCoreRootR.localScale = new Vector3(width, width, length);
            }

            if (_thrusterCoreRenderers != null)
            {
                Color coreTint = ScaleRgbAlpha(
                    Color.Lerp(_primaryColor, _coreColor, 0.42f),
                    Mathf.Lerp(0.95f, 1.24f, Mathf.Clamp01(pulseNorm - 0.4f)),
                    Mathf.Lerp(0.38f, 0.86f, thrust));
                for (int i = 0; i < _thrusterCoreRenderers.Length; i++)
                {
                    ApplyColorBlock(_thrusterCoreRenderers[i], coreTint);
                }
            }

            float jetRate = Mathf.Lerp(6f, 28f, thrust);
            float jetSpeed = Mathf.Lerp(1.6f, 5.4f, thrust);
            UpdateParticleRateAndSpeed(_thrusterJetL, jetRate, jetSpeed, true);
            UpdateParticleRateAndSpeed(_thrusterJetR, jetRate, jetSpeed, true);

            UpdateThrusterShockRings(flightBlend, speedNorm, dt);
        }

        private void UpdateThrusterShockRings(float flightBlend, float speedNorm, float dt)
        {
            if (_thrusterShockPool == null || _thrusterShockPool.Length == 0 || _visualRoot == null)
            {
                return;
            }

            bool emitHighSpeed = flightBlend > 0.35f && speedNorm > 0.50f;
            if (emitHighSpeed)
            {
                float interval = Mathf.Lerp(0.34f, 0.16f, speedNorm);
                _shockSpawnTimer += dt;
                if (_shockSpawnTimer >= interval)
                {
                    _shockSpawnTimer = 0f;
                    ThrusterShockSlot slot = _thrusterShockPool[_shockSpawnIndex];
                    _shockSpawnIndex = (_shockSpawnIndex + 1) % _thrusterShockPool.Length;

                    Vector3 spawnLocal = _shockRingSpawnLocalPos;

                    slot.Active = true;
                    slot.LocalMode = _showcaseWindSimulated;
                    slot.Age = 0f;
                    slot.Lifetime = ShockRingLifetimeSeconds;
                    slot.BaseScale = Mathf.Clamp(_halfSpanX * 0.42f, 0.34f, 0.65f);
                    slot.DriftSpeed = Mathf.Lerp(4.2f, 8.8f, speedNorm);

                    if (slot.LocalMode)
                    {
                        slot.LocalPos = spawnLocal;
                        slot.Tr.localPosition = slot.LocalPos;
                        slot.Tr.localRotation = Quaternion.identity;
                    }
                    else
                    {
                        slot.WorldPos = _visualRoot.TransformPoint(spawnLocal);
                        slot.WorldRot = _visualRoot.rotation;
                        slot.Tr.position = slot.WorldPos;
                        slot.Tr.rotation = slot.WorldRot;
                    }
                    slot.Go.SetActive(true);
                }
            }

            Vector3 rootScale = _vfxRootTr != null ? _vfxRootTr.lossyScale : Vector3.one;
            float invScale = Mathf.Abs(rootScale.x) > 0.001f ? 1f / Mathf.Abs(rootScale.x) : 1f;

            for (int i = 0; i < _thrusterShockPool.Length; i++)
            {
                ThrusterShockSlot slot = _thrusterShockPool[i];
                if (!slot.Active || slot.Go == null)
                {
                    continue;
                }

                slot.Age += dt;
                if (slot.Age >= slot.Lifetime)
                {
                    slot.Active = false;
                    slot.Go.SetActive(false);
                    continue;
                }

                float t = Mathf.Clamp01(slot.Age / slot.Lifetime);
                float scale = slot.BaseScale * Mathf.Lerp(0.45f, ShockRingMaxScaleMul, t);
                float alpha = (1f - t) * (1f - t) * 0.72f;

                if (slot.LocalMode)
                {
                    slot.LocalPos.z -= slot.DriftSpeed * dt;
                    float distBehindSpawn = _shockRingSpawnLocalPos.z - slot.LocalPos.z;
                    if (distBehindSpawn > ShockRingShowcaseMaxDist)
                    {
                        slot.Active = false;
                        slot.Go.SetActive(false);
                        continue;
                    }

                    float fadeRange = Mathf.Max(0.01f, ShockRingShowcaseMaxDist - ShockRingShowcaseFadeStartDist);
                    alpha *= 1f - SmoothStep01((distBehindSpawn - ShockRingShowcaseFadeStartDist) / fadeRange);
                    slot.Tr.localPosition = slot.LocalPos;
                    slot.Tr.localScale = Vector3.one * scale;
                }
                else
                {
                    slot.Tr.position = slot.WorldPos;
                    slot.Tr.rotation = slot.WorldRot;
                    slot.Tr.localScale = Vector3.one * (scale * invScale);
                }

                ApplyColorBlock(slot.Renderer, ScaleRgbAlpha(Color.Lerp(_coreColor, _primaryColor, t), 1.05f, alpha));
            }
        }

        private void RetireAllThrusterShocks()
        {
            if (_thrusterShockPool == null)
            {
                return;
            }

            for (int i = 0; i < _thrusterShockPool.Length; i++)
            {
                _thrusterShockPool[i].Active = false;
                if (_thrusterShockPool[i].Go != null)
                {
                    _thrusterShockPool[i].Go.SetActive(false);
                }
            }
        }

        private void UpdateOrbitingHalos(float flightBlend, float speedNorm, float pulseValue, float dt)
        {
            if (_haloRings == null)
            {
                return;
            }

            bool isHoverVehicle = _profile.IsHoverVehicle;
            float spinBoost = Mathf.Lerp(
                1.0f,
                isHoverVehicle ? 1.35f : 1.85f,
                Mathf.Max(speedNorm, flightBlend * 0.65f));
            float breathe = Mathf.Lerp(0.95f, 1.06f, Mathf.Clamp01((pulseValue - _profile.EmissivePulseMin)
                / Mathf.Max(0.05f, _profile.EmissivePulseMax - _profile.EmissivePulseMin)));
            float alpha = Mathf.Lerp(0.36f, 0.60f, Mathf.Max(flightBlend * 0.6f, speedNorm));

            for (int i = 0; i < _haloRings.Length; i++)
            {
                HaloRingEntry ring = _haloRings[i];
                if (ring == null || ring.Pivot == null || ring.QuadTr == null)
                {
                    continue;
                }

                float wobbleAmp = isHoverVehicle
                    ? Mathf.Min(ring.WobbleAmpDeg, HoverVehicleMotionRules.HaloMaxGimbalWobbleDeg)
                    : ring.WobbleAmpDeg;
                float wobbleX = Mathf.Sin(_pulsePhase * ring.WobbleFreq + ring.PhaseOffset) * wobbleAmp;
                float wobbleY = Mathf.Cos(_pulsePhase * (ring.WobbleFreq * 0.72f) + ring.PhaseOffset) * (wobbleAmp * 0.7f);
                ring.Pivot.localRotation = Quaternion.Euler(
                    ring.BaseEuler.x + wobbleX,
                    ring.BaseEuler.y + wobbleY,
                    ring.BaseEuler.z);
                float verticalBob = isHoverVehicle
                    ? HoverVehicleMotionRules.HaloVerticalBobMeters
                    : Mathf.Sin(_animPhase + ring.PhaseOffset) * 0.018f;
                ring.Pivot.localPosition = ring.BaseLocalPos + new Vector3(0f, verticalBob, 0f);

                ring.QuadTr.Rotate(0f, ring.SpinSpeedDeg * spinBoost * dt, 0f, Space.Self);
                float ringScale = ring.BaseScale * breathe;
                if (_showcaseWindSimulated)
                {
                    ringScale = Mathf.Min(ringScale, 3.85f);
                }
                ring.QuadTr.localScale = Vector3.one * ringScale;

                ApplyColorBlock(ring.Renderer, ScaleRgbAlpha(ring.TintColor, 1.02f, alpha));
            }
        }

        private void UpdateParticleSystems(float flightBlend, float speedNorm, bool forcePlay)
        {
            float auraRate = Mathf.Lerp(6f, 14f, Mathf.Max(speedNorm, flightBlend * 0.6f));
            UpdateParticleRate(_ambientAuraPs, auraRate, true);

            float wakeBase = _profile.HasWings ? 12f : 26f;
            float wakeRate = speedNorm > 0.08f
                ? Mathf.Lerp(wakeBase * 0.35f, wakeBase, speedNorm)
                : 1.5f;
            UpdateParticleRate(_groundWakePs, wakeRate, true);
            if (_groundWakePs != null)
            {
                ParticleSystem.VelocityOverLifetimeModule vel = _groundWakePs.velocityOverLifetime;
                vel.z = new ParticleSystem.MinMaxCurve(-Mathf.Lerp(1.2f, 4.6f, speedNorm));
            }

            float slipRate = speedNorm > 0.25f
                ? Mathf.Lerp(4f, 26f, (speedNorm - 0.25f) / 0.75f)
                : 0f;
            UpdateParticleRate(_speedSlipstreamPs, slipRate, slipRate > 0.01f);
            if (_speedSlipstreamPs != null)
            {
                ParticleSystem.VelocityOverLifetimeModule vel = _speedSlipstreamPs.velocityOverLifetime;
                vel.z = new ParticleSystem.MinMaxCurve(-Mathf.Lerp(5.5f, 16.5f, speedNorm));
            }

            if (forcePlay)
            {
                EnsurePlaying(_ambientAuraPs);
                EnsurePlaying(_groundWakePs);
                if (slipRate > 0.01f)
                {
                    EnsurePlaying(_speedSlipstreamPs);
                }
            }
        }

        private void ResetRuntimeVisuals()
        {
            ClearTrails();
            RetireAllSteppingPlatforms();
            RetireAllThrusterShocks();
            SetWindRibbonsVisible(false, 0f, 0f, 0f);
            StopAndClear(_ambientAuraPs);
            StopAndClear(_groundWakePs);
            StopAndClear(_speedSlipstreamPs);
            StopAndClear(_thrusterJetL);
            StopAndClear(_thrusterJetR);
            UpdateLight(false, 0f, 0f, 0f);
            RestoreModelBaseline();
        }

        private void ClearTrails()
        {
            if (_wingTrailL != null)
            {
                _wingTrailL.emitting = false;
                _wingTrailL.Clear();
            }

            if (_wingTrailR != null)
            {
                _wingTrailR.emitting = false;
                _wingTrailR.Clear();
            }
        }

        private static void UpdateParticleRate(ParticleSystem ps, float rate, bool shouldPlay)
        {
            if (ps == null)
            {
                return;
            }

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;

            if (shouldPlay)
            {
                EnsurePlaying(ps);
            }
        }

        private static void UpdateParticleRateAndSpeed(ParticleSystem ps, float rate, float maxSpeed, bool shouldPlay)
        {
            if (ps == null)
            {
                return;
            }

            ParticleSystem.MainModule main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(maxSpeed * 0.55f, maxSpeed);
            UpdateParticleRate(ps, rate, shouldPlay);
        }

        private static void EnsurePlaying(ParticleSystem ps)
        {
            if (ps == null || !ps.gameObject.activeInHierarchy)
            {
                return;
            }

            if (!ps.isPlaying)
            {
                ps.Play(false);
            }
        }

        private static void StopAndClear(ParticleSystem ps)
        {
            if (ps == null)
            {
                return;
            }

            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void ApplyColorBlock(MeshRenderer r, Color color)
        {
            if (r == null || _mpb == null)
            {
                return;
            }

            _mpb.Clear();
            _mpb.SetColor(BaseColorProp, color);
            _mpb.SetColor(ColorProp, color);
            r.SetPropertyBlock(_mpb);
        }

        private GameObject CreateQuadObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.layer = _vfxRoot.layer;
            Transform tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = Vector3.zero;
            tr.localRotation = Quaternion.identity;
            tr.localScale = Vector3.one;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        private Material CreateAdditiveMaterial(string matName, string textureResourcePath, Color baseTint, int queueOffset)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");

            if (shader == null)
            {
                return null;
            }

            var mat = new Material(shader);
            mat.name = matName;

            Texture2D tex = LoadTextureCached(textureResourcePath);
            if (tex != null)
            {
                if (mat.HasProperty(BaseMapProp)) mat.SetTexture(BaseMapProp, tex);
                if (mat.HasProperty(MainTexProp)) mat.SetTexture(MainTexProp, tex);
            }

            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, baseTint);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, baseTint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);

            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_BLENDMODE_PREMULTIPLY");
            mat.DisableKeyword("_BLENDMODE_ALPHA");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent + queueOffset;

            _ownedMaterials.Add(mat);
            return mat;
        }

        private static Texture2D LoadTextureCached(string resourcePath)
        {
            if (!string.IsNullOrEmpty(resourcePath))
            {
                if (TextureCache.TryGetValue(resourcePath, out Texture2D cached) && cached != null)
                {
                    return cached;
                }

                Texture2D loaded = Resources.Load<Texture2D>(resourcePath);
                if (loaded != null)
                {
                    TextureCache[resourcePath] = loaded;
                    return loaded;
                }
            }

            const string fallbackPath = MountVfxProfileCatalog.TexSoftGlow;
            if (TextureCache.TryGetValue(fallbackPath, out Texture2D fallbackCached) && fallbackCached != null)
            {
                return fallbackCached;
            }

            Texture2D fallbackLoaded = Resources.Load<Texture2D>(fallbackPath);
            if (fallbackLoaded != null)
            {
                TextureCache[fallbackPath] = fallbackLoaded;
            }
            return fallbackLoaded;
        }

        private static Mesh BuildXzQuadMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f, -0.5f)
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildXyQuadMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildRibbonStripMesh(string meshName, int segments, bool verticalUv)
        {
            int segCount = Mathf.Max(2, segments);
            int vertCount = (segCount + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segCount * 6];

            for (int i = 0; i <= segCount; i++)
            {
                float t = (float)i / segCount;
                float z = -t;
                float halfWidth = 0.5f * Mathf.Lerp(1.0f, 0.08f, t * t);
                float droop = verticalUv ? 0f : -Mathf.Sin(t * Mathf.PI) * 0.05f;

                int vi = i * 2;
                verts[vi] = new Vector3(-halfWidth, droop, z);
                verts[vi + 1] = new Vector3(halfWidth, droop, z);
                norms[vi] = Vector3.up;
                norms[vi + 1] = Vector3.up;
                if (verticalUv)
                {
                    uvs[vi] = new Vector2(0f, t);
                    uvs[vi + 1] = new Vector2(1f, t);
                }
                else
                {
                    uvs[vi] = new Vector2(t, 0f);
                    uvs[vi + 1] = new Vector2(t, 1f);
                }

                if (i < segCount)
                {
                    int ti = i * 6;
                    tris[ti] = vi;
                    tris[ti + 1] = vi + 1;
                    tris[ti + 2] = vi + 2;
                    tris[ti + 3] = vi + 1;
                    tris[ti + 4] = vi + 3;
                    tris[ti + 5] = vi + 2;
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Gradient BuildTrailGradient(Color primary, Color core, Color secondary)
        {
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(primary, 0.0f),
                    new GradientColorKey(core, 0.14f),
                    new GradientColorKey(secondary, 0.58f),
                    new GradientColorKey(secondary, 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.88f, 0.0f),
                    new GradientAlphaKey(0.95f, 0.12f),
                    new GradientAlphaKey(0.55f, 0.55f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            return grad;
        }

        private static Gradient BuildFadeGradient(Color startColor, Color midColor, Color endColor, float peakAlpha)
        {
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(startColor, 0.0f),
                    new GradientColorKey(midColor, 0.35f),
                    new GradientColorKey(endColor, 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(peakAlpha, 0.16f),
                    new GradientAlphaKey(peakAlpha * 0.52f, 0.62f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            return grad;
        }

        private static Gradient BuildSmoothPulseGradient(Color a, Color b, Color c, float peakAlpha)
        {
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(a, 0.0f),
                    new GradientColorKey(b, 0.45f),
                    new GradientColorKey(c, 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(peakAlpha, 0.25f),
                    new GradientAlphaKey(peakAlpha * 0.85f, 0.68f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            return grad;
        }

        private static Color ToSafeColor(MountRgbColor c, float intensity, float alpha, float maxChannelLimit)
        {
            float maxRgb = Mathf.Max(c.R, Mathf.Max(c.G, c.B));
            float scale = intensity;
            if (maxRgb * scale > maxChannelLimit)
            {
                scale = maxChannelLimit / Mathf.Max(maxRgb, 0.001f);
            }
            return new Color(c.R * scale, c.G * scale, c.B * scale, Mathf.Clamp01(alpha));
        }

        private static Color ScaleRgbAlpha(Color c, float rgbScale, float alpha)
        {
            float maxRgb = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float scale = rgbScale;
            if (maxRgb * scale > MaxSafeHdrChannel)
            {
                scale = MaxSafeHdrChannel / Mathf.Max(maxRgb, 0.001f);
            }
            return new Color(c.r * scale, c.g * scale, c.b * scale, Mathf.Clamp01(alpha));
        }

        private static Color WithAlpha(Color c, float alpha)
        {
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        }

        private static float SmoothStep01(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * (3f - 2f * t);
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
