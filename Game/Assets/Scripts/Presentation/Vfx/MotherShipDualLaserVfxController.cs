using System;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    public enum LaserBeamStage
    {
        Inactive = 0,
        MagneticCharge = 1,  // Estágio 1 (0.00s - 0.09s): Carga Magnética + Arco Tesla entre asas
        IgnitionSnap = 2,    // Estágio 2 (0.09s - 0.15s): Estalo de Ignição Sabre de Luz (overshoot 1.45x)
        PlasmaSustain = 3,   // Estágio 3 (0.15s - fim): Sustentação Plasma + Raios Fractais + Anéis Mach + Ápice de Fusão
        ThermalCollapse = 4  // Estágio 4 (últimos 0.14s): Colapso Térmico & Arco Residual
    }

    public struct LaserBeamHitResult
    {
        public bool DidHit;
        public Vector3 Point;
        public Vector3 Normal;
        public float Distance;
        public object HitTag;
    }

    /// <summary>
    /// Controlador 3D AAA de Laser Dual Estilo Rail-Plasma + Raios Fractais (Unity 6 URP HDR):
    /// - 4 camadas volumétricas em metros reais (UV escalada por `_BeamLengthMeters` para nitidez extrema de 2m até 2400m):
    ///   1) Núcleo Sabre de Luz HDR (`CoreLightsaber`, Mode 0) com veio elétrico interno duplo e padrões exclusivos por nave
    ///   2) Bainha de Plasma Turbulento (`PlasmaSheath`, Mode 1) customizada pela paleta e padrão de cada chassi
    ///   3) 2 Filamentos de Raios Fractais Tesla (`ArcA`/`ArcB`, Mode 2, 28 nós, hélice externa visível)
    ///   4) Arco Tesla de Ponte (`_bridgeArcLine`, Mode 3) saltando entre as pontas das asas durante carga e tiro
    /// - Conjunto cinematográfico dark-field nas bocas: anéis magnéticos perpendiculares ao cano, vórtice em profundidade
    ///   e flare anamórfico horizontal calibrado (zero estrela cartoon e zero artefato branco na lateral da câmera!).
    /// - 3 Anéis de Compressão Mach por canhão viajando ao longo do feixe + Singularidade de Fusão no Ápice de Impacto real.
    /// - Mantém 100% do contrato EditMode: 15 texturas em `Textures/VFX/Laser/`, 28 segmentos e ciclo de 4 estágios.
    /// </summary>
    public sealed class MotherShipDualLaserVfxController : MonoBehaviour
    {
        public const string BeamShaderResourcePath = "Shaders/PD_CosmicLaserBeamHDR";
        public const string BeamMaterialResourcePath = "Materials/VFX/MAT_MotherShip_LaserHDR";
        public const string LaserTextureFolder = "Textures/VFX/Laser/";

        public static readonly string[] RequiredLaserTextureNames =
        {
            "vfx_laser_beam_core_tile",
            "vfx_laser_beam_arc_tile",
            "vfx_laser_beam_plasma_tile",
            "vfx_laser_electric_bolt_a",
            "vfx_laser_electric_bolt_b",
            "vfx_laser_muzzle_ring",
            "vfx_laser_muzzle_vortex",
            "vfx_laser_muzzle_flare",
            "vfx_laser_muzzle_plasma_orb",
            "vfx_laser_impact_shockwave",
            "vfx_laser_impact_sparks_amber",
            "vfx_laser_impact_electric_burst",
            "vfx_laser_spark_amber_jet",
            "vfx_laser_spark_cyan_burst",
            "vfx_laser_collapse_arc_puff"
        };

        private const int CompressionRingCount = 3;
        private const int BridgeArcSegments = 20;

        private static readonly int BeamLengthPropId = Shader.PropertyToID("_BeamLengthMeters");
        private static readonly int MissTipFadePropId = Shader.PropertyToID("_MissTipFade");
        private static readonly Color CyanTint = new Color(0.32f, 0.92f, 1.00f, 1f);
        private static readonly Color SapphireTint = new Color(0.28f, 0.56f, 1.00f, 1f);
        private static readonly Color GoldCritTint = new Color(1.00f, 0.72f, 0.24f, 1f);

        [Header("Referências da Nave-Mãe (6-DOF)")]
        [SerializeField] private Transform leftMuzzle;
        [SerializeField] private Transform rightMuzzle;
        [SerializeField] private Camera combatCamera;
        [SerializeField] private Material laserBeamHdrMaterial;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Alcance & Mira")]
        [SerializeField] private float maxRange = 1500f;
        [Tooltip("Posição normalizada do retículo na tela (0.5, 0.58 combina com a câmera 3ª pessoa da nave)")]
        [SerializeField] private Vector2 reticleViewportPos = new Vector2(0.5f, 0.58f);

        [Header("Geometria Rail-Plasma & Raios Fractais")]
        [SerializeField] private float coreBaseWidth = 0.52f;
        [SerializeField] private float sheathBaseWidth = 1.95f;
        [SerializeField] private float arcBaseWidth = 0.62f;
        [SerializeField] private float arcRadius = 1.55f;
        [SerializeField] private int arcSegments = 28;

        [Header("Tempos dos 4 Estágios (Segundos)")]
        [SerializeField] private float chargeDuration = 0.09f;
        [SerializeField] private float igniteExtendDuration = 0.06f;
        [SerializeField] private float defaultSustainDuration = 0.42f;
        [SerializeField] private float collapseDuration = 0.14f;

        private sealed class BarrelRig
        {
            public Transform Muzzle;
            public GameObject Root;
            public LineRenderer CoreBeam;
            public LineRenderer PlasmaSheath;
            public LineRenderer ArcA;
            public LineRenderer ArcB;
            public MaterialPropertyBlock CoreMpb;
            public MaterialPropertyBlock SheathMpb;
            public MaterialPropertyBlock ArcMpbA;
            public MaterialPropertyBlock ArcMpbB;
            public Light MuzzleLight;
            public ParticleSystem MuzzleSparks;

            // Boca do canhão (Anel Magnético axial + Vórtice axial + Orbe de carga + Flare Anamórfico + Colapso)
            public Transform MuzzleRingTf;
            public Material MuzzleRingMat;
            public Transform MuzzleVortexTf;
            public Material MuzzleVortexMat;
            public Transform MuzzlePlasmaOrbTf;
            public Material MuzzlePlasmaOrbMat;
            public Transform MuzzleFlareTf;
            public Material MuzzleFlareMat;
            public Transform MuzzleCollapseTf;
            public Material MuzzleCollapseMat;

            // 3 Anéis de compressão Mach viajando ao longo do feixe
            public Transform[] MachRingTfs;
            public Material[] MachRingMats;

            // Conjunto de impacto 3 camadas + luz HDR na superfície atingida
            public GameObject ImpactRoot;
            public Transform ImpactShockwaveTf;
            public Material ImpactShockwaveMat;
            public Transform ImpactElectricTf;
            public Material ImpactElectricMat;
            public Transform ImpactAmberTf;
            public Material ImpactAmberMat;
            public Light ImpactLight;
            public ParticleSystem ImpactSparks;

            public Vector3[] ArcBufferA;
            public Vector3[] ArcBufferB;
            public LaserBeamHitResult LastHit;
        }

        private BarrelRig _leftRig;
        private BarrelRig _rightRig;
        private Transform _lockedTarget;

        // Arco Tesla cruzando entre as duas asas + Singularidade de Fusão no ápice de convergência
        private LineRenderer _bridgeArcLine;
        private Vector3[] _bridgeBuffer;
        private Material _bridgeMat;
        private GameObject _apexRoot;
        private Transform _apexBurstTf;
        private Material _apexBurstMat;
        private Transform _apexFlareTf;
        private Material _apexFlareMat;
        private Transform _apexShockTf;
        private Material _apexShockMat;
        private Light _apexLight;
        private ParticleSystem _apexSparks;

        // Materiais compartilhados por camada (SRP Batcher friendly)
        private Material _coreMat;
        private Material _sheathMat;
        private Material _arcMatA;
        private Material _arcMatB;
        private Material _muzzleSparkMat;
        private Material _impactSparkMat;
        private Texture2D _proceduralSparkTex;

        // Texturas reais carregadas do pacote gráfico
        private Texture2D _texBeamCore;
        private Texture2D _texBeamArc;
        private Texture2D _texBeamPlasma;
        private Texture2D _texBoltA;
        private Texture2D _texBoltB;
        private Texture2D _texMuzzleRing;
        private Texture2D _texMuzzleVortex;
        private Texture2D _texMuzzleFlare;
        private Texture2D _texMuzzlePlasmaOrb;
        private Texture2D _texImpactShockwave;
        private Texture2D _texImpactAmber;
        private Texture2D _texImpactElectric;
        private Texture2D _texSparkAmber;
        private Texture2D _texSparkCyan;
        private Texture2D _texCollapsePuff;

        // Resolvedores customizados para o combate espacial analítico 6-DOF
        private Func<Vector3, Vector3, float, LaserBeamHitResult> _customHitResolver;
        private Func<Vector3> _customAimResolver;
        private Func<bool> _continuousEnergyGate;

        public event Action<LaserBeamStage> OnStageChanged;
        public event Action<LaserBeamHitResult, LaserBeamHitResult, bool> OnBeamDamagePulse;

        private LaserBeamStage _stage = LaserBeamStage.Inactive;
        private float _stageElapsed;
        private float _sustainTargetDuration;
        private float _simTime;
        private float _damagePulseAccum;
        private float _continuousEnergyAccum;
        private bool _isContinuousFiring;
        private bool _isCritSurge;
        private bool _rigsInitialized;
        private float _currentWidthMultiplier;
        private float _currentBeamAlpha;
        private PlayableShipLaserStyle _activeStyle;

        public LaserBeamStage CurrentStage => _stage;
        public bool IsFiringOrActive => _stage != LaserBeamStage.Inactive;
        public bool IsContinuousFiring => _isContinuousFiring;
        public bool IsCritSurge => _isCritSurge;
        public bool ExternalStepDriven { get; set; }
        public float CurrentWidthMultiplier => _currentWidthMultiplier;
        public float CurrentBeamAlpha => _currentBeamAlpha;
        public int ArcSegmentCount => Mathf.Max(8, arcSegments);
        public int LoadedArtTextureCount { get; private set; }
        public bool HasBothBarrelsBuilt => _leftRig != null && _rightRig != null;
        public LaserBeamHitResult LastLeftHit => _leftRig != null ? _leftRig.LastHit : default;
        public LaserBeamHitResult LastRightHit => _rightRig != null ? _rightRig.LastHit : default;
        public float MaxRange => Mathf.Max(420f, maxRange);
        public PlayableShipLaserStyle ActiveStyle => _activeStyle ??= PlayableShipCatalog.ResolveLaserStyle(PlayableShipCatalog.DefaultShipId);

        public float ChargeDuration => chargeDuration;
        public float IgniteExtendDuration => igniteExtendDuration;
        public float DefaultSustainDuration => defaultSustainDuration;
        public float CollapseDuration => collapseDuration;

        public void ConfigureRuntimeSockets(
            Transform left,
            Transform right,
            Camera cam,
            Func<Vector3, Vector3, float, LaserBeamHitResult> customHitResolver = null,
            Func<Vector3> customAimResolver = null,
            Func<bool> continuousEnergyGate = null)
        {
            leftMuzzle = left;
            rightMuzzle = right;
            if (cam != null) combatCamera = cam;
            _customHitResolver = customHitResolver;
            _customAimResolver = customAimResolver;
            _continuousEnergyGate = continuousEnergyGate;
            if (_leftRig != null && left != null && _leftRig.Muzzle != left)
            {
                _leftRig.Muzzle = left;
                if (_leftRig.Root != null) _leftRig.Root.transform.SetParent(left, false);
            }
            if (_rightRig != null && right != null && _rightRig.Muzzle != right)
            {
                _rightRig.Muzzle = right;
                if (_rightRig.Root != null) _rightRig.Root.transform.SetParent(right, false);
            }
            EnsureInitialized();
        }

        public void SetCombatCamera(Camera cam)
        {
            if (cam != null) combatCamera = cam;
        }

        public void SetLockedTarget(Transform target) => _lockedTarget = target;

        public void ApplyShipLaserStyle(PlayableShipLaserStyle style)
        {
            _activeStyle = style ?? PlayableShipCatalog.ResolveLaserStyle(PlayableShipCatalog.DefaultShipId);
            float resolvedRange = _activeStyle.MaxRangeMeters > 1f ? _activeStyle.MaxRangeMeters : 1500f;
            maxRange = Mathf.Clamp(resolvedRange, 420f, 2400f);
            coreBaseWidth = _activeStyle.CoreWidth > 0.01f ? _activeStyle.CoreWidth : 0.50f;
            sheathBaseWidth = _activeStyle.SheathWidth > 0.01f ? _activeStyle.SheathWidth : 1.88f;
            arcBaseWidth = _activeStyle.ArcWidth > 0.01f ? _activeStyle.ArcWidth : 0.58f;
            arcRadius = _activeStyle.ArcRadius > 0.01f ? _activeStyle.ArcRadius : 1.48f;

            ApplyActiveStyleToMaterialsAndRigs();
        }

        private void Awake()
        {
            if (leftMuzzle != null || rightMuzzle != null)
                EnsureInitialized();
        }

        private void OnDisable()
        {
            ForceStopImmediate();
        }

        private void OnDestroy()
        {
            ForceStopImmediate();
            DestroyBarrelRig(_leftRig);
            DestroyBarrelRig(_rightRig);
            _leftRig = null;
            _rightRig = null;

            if (_bridgeArcLine != null) SafeDestroyObj(_bridgeArcLine.gameObject);
            _bridgeArcLine = null;
            SafeDestroyObj(_bridgeMat);
            SafeDestroyObj(_apexBurstMat);
            SafeDestroyObj(_apexFlareMat);
            SafeDestroyObj(_apexShockMat);
            if (_apexRoot != null) SafeDestroyObj(_apexRoot);
            _apexRoot = null;

            SafeDestroyObj(_coreMat);
            SafeDestroyObj(_sheathMat);
            SafeDestroyObj(_arcMatA);
            SafeDestroyObj(_arcMatB);
            SafeDestroyObj(_muzzleSparkMat);
            SafeDestroyObj(_impactSparkMat);
            SafeDestroyObj(_proceduralSparkTex);
        }

        private void Update()
        {
            if (!Application.isPlaying || ExternalStepDriven) return;
            if (_stage != LaserBeamStage.Inactive)
                StepSimulation(Time.deltaTime);
        }

        public void EnsureInitialized()
        {
            if (_rigsInitialized && _leftRig != null && _rightRig != null)
                return;

            if (combatCamera == null)
                combatCamera = Camera.main;

            LoadLaserArtPack();
            EnsureBeamMaterials();

            if (_leftRig == null && leftMuzzle != null)
                _leftRig = BuildBarrelRig("LeftLaserRig", leftMuzzle);
            if (_rightRig == null && rightMuzzle != null)
                _rightRig = BuildBarrelRig("RightLaserRig", rightMuzzle);

            if (_leftRig != null && _rightRig != null)
            {
                EnsureSharedConvergenceAndBridgeRigs();
            }

            ApplyShipLaserStyle(_activeStyle ?? PlayableShipCatalog.ResolveLaserStyle(PlayableShipCatalog.DefaultShipId));

            _rigsInitialized = _leftRig != null || _rightRig != null;
            SetRigsActive(false);
        }

        public void FireLaserBurst(float sustainOverride = -1f, bool isCrit = false)
        {
            EnsureInitialized();
            _isContinuousFiring = false;
            _isCritSurge = isCrit;
            _sustainTargetDuration = sustainOverride > 0f ? sustainOverride : defaultSustainDuration;
            _damagePulseAccum = 0f;
            _continuousEnergyAccum = 0f;

            if (_stage == LaserBeamStage.PlasmaSustain || _stage == LaserBeamStage.IgnitionSnap)
            {
                EnterStage(LaserBeamStage.IgnitionSnap);
                return;
            }

            EnterStage(LaserBeamStage.MagneticCharge);
        }

        public void SetContinuousFire(bool firing, bool isCrit = false)
        {
            EnsureInitialized();
            if (firing)
            {
                _isCritSurge = isCrit;
                if (!_isContinuousFiring)
                {
                    _isContinuousFiring = true;
                    _damagePulseAccum = 0f;
                    _continuousEnergyAccum = 0f;
                    if (_stage == LaserBeamStage.Inactive || _stage == LaserBeamStage.ThermalCollapse)
                        EnterStage(LaserBeamStage.MagneticCharge);
                }
            }
            else if (_isContinuousFiring)
            {
                _isContinuousFiring = false;
                if (_stage == LaserBeamStage.PlasmaSustain)
                    EnterStage(LaserBeamStage.ThermalCollapse);
                else if (_stage == LaserBeamStage.MagneticCharge)
                    ForceStopImmediate();
            }
        }

        public void ForceStopImmediate()
        {
            _isContinuousFiring = false;
            _stage = LaserBeamStage.Inactive;
            _stageElapsed = 0f;
            _currentWidthMultiplier = 0f;
            _currentBeamAlpha = 0f;
            if (_leftRig != null) _leftRig.LastHit = default;
            if (_rightRig != null) _rightRig.LastHit = default;
            SyncBeamMaterialsMissTipFade(0f);
            SetRigsActive(false);
        }

        public void StepSimulation(float dt)
        {
            if (_stage == LaserBeamStage.Inactive) return;
            EnsureInitialized();

            float safeDt = Mathf.Clamp(dt, 0.0005f, 0.08f);
            _simTime += safeDt;
            _stageElapsed += safeDt;

            if (_stage == LaserBeamStage.MagneticCharge)
            {
                float p = chargeDuration > 0.001f ? Mathf.Clamp01(_stageElapsed / chargeDuration) : 1f;
                _currentWidthMultiplier = 0f;
                _currentBeamAlpha = 0f;
                ApplyBeamShaderRuntimeParams(critBlend: _isCritSurge ? 1f : 0f, chargePulse: p);
                UpdateChargeStage(_leftRig, p);
                UpdateChargeStage(_rightRig, p);
                UpdateCrossBarrelBridgeArc(p * 0.95f, widthMult: Mathf.Lerp(0.55f, 1.35f, p));
                if (_apexRoot != null) _apexRoot.SetActive(false);
                if (_apexLight != null) _apexLight.enabled = false;

                if (_stageElapsed >= chargeDuration)
                    EnterStage(LaserBeamStage.IgnitionSnap);
                return;
            }

            if (_stage == LaserBeamStage.IgnitionSnap)
            {
                float p = igniteExtendDuration > 0.001f ? Mathf.Clamp01(_stageElapsed / igniteExtendDuration) : 1f;
                float widthOvershoot = Mathf.Lerp(1.45f, 1.0f, p);
                _currentWidthMultiplier = widthOvershoot;
                _currentBeamAlpha = 1f;
                ApplyBeamShaderRuntimeParams(critBlend: _isCritSurge ? 1f : 0f, chargePulse: (1f - p) * 1.35f);

                Vector3 aimPoint = ResolveGlobalAimPoint();
                UpdateActiveBeam(_leftRig, aimPoint, reachProgress: p, widthMultiplier: widthOvershoot, alpha: 1f, isCollapse: false);
                UpdateActiveBeam(_rightRig, aimPoint, reachProgress: p, widthMultiplier: widthOvershoot, alpha: 1f, isCollapse: false);
                SyncBeamMaterialsMissTipFade(AnyBarrelHit ? 0f : 1f);
                UpdateCrossBarrelBridgeArc(1f, widthMult: widthOvershoot * 1.15f);
                UpdateConvergenceApex(aimPoint, p, widthOvershoot, 1f, isCollapse: false);

                if (_stageElapsed >= igniteExtendDuration)
                {
                    EnterStage(LaserBeamStage.PlasmaSustain);
                    EmitBeamDamagePulseNow();
                }
                return;
            }

            if (_stage == LaserBeamStage.PlasmaSustain)
            {
                float pulse = 1.0f + (Mathf.PerlinNoise(_simTime * 34f, 0.37f) - 0.5f) * 0.28f;
                _currentWidthMultiplier = pulse;
                _currentBeamAlpha = 1f;
                ApplyBeamShaderRuntimeParams(critBlend: _isCritSurge ? 1f : 0f, chargePulse: 0.18f * Mathf.Abs(Mathf.Sin(_simTime * 24f)));

                Vector3 aimPoint = ResolveGlobalAimPoint();
                UpdateActiveBeam(_leftRig, aimPoint, reachProgress: 1f, widthMultiplier: pulse, alpha: 1f, isCollapse: false);
                UpdateActiveBeam(_rightRig, aimPoint, reachProgress: 1f, widthMultiplier: pulse, alpha: 1f, isCollapse: false);
                SyncBeamMaterialsMissTipFade(AnyBarrelHit ? 0f : 1f);
                UpdateCrossBarrelBridgeArc(0.72f + 0.28f * Mathf.Sin(_simTime * 38f), widthMult: 0.95f * pulse);
                UpdateConvergenceApex(aimPoint, 1f, pulse, 1f, isCollapse: false);

                _damagePulseAccum += safeDt;
                if (_damagePulseAccum >= 0.24f)
                {
                    _damagePulseAccum = 0f;
                    if (_isContinuousFiring)
                    {
                        if (_continuousEnergyGate != null && !_continuousEnergyGate())
                        {
                            _isContinuousFiring = false;
                            EnterStage(LaserBeamStage.ThermalCollapse);
                            return;
                        }
                        EmitBeamDamagePulseNow();
                    }
                    else
                    {
                        EmitBeamDamagePulseNow();
                    }
                }

                if (_isContinuousFiring)
                {
                    _continuousEnergyAccum += safeDt;
                }
                else if (_stageElapsed >= _sustainTargetDuration)
                {
                    EnterStage(LaserBeamStage.ThermalCollapse);
                }
                return;
            }

            if (_stage == LaserBeamStage.ThermalCollapse)
            {
                float p = collapseDuration > 0.001f ? Mathf.Clamp01(_stageElapsed / collapseDuration) : 1f;
                float inv = 1f - p;
                float coreW = inv * inv;
                _currentWidthMultiplier = coreW;
                _currentBeamAlpha = inv;
                ApplyBeamShaderRuntimeParams(critBlend: _isCritSurge ? 1f : 0f, chargePulse: 0f);

                Vector3 aimPoint = ResolveGlobalAimPoint();
                UpdateActiveBeam(_leftRig, aimPoint, reachProgress: 1f, widthMultiplier: coreW, alpha: inv, isCollapse: true, collapseProgress: p);
                UpdateActiveBeam(_rightRig, aimPoint, reachProgress: 1f, widthMultiplier: coreW, alpha: inv, isCollapse: true, collapseProgress: p);
                SyncBeamMaterialsMissTipFade(AnyBarrelHit ? 0f : 1f);
                UpdateCrossBarrelBridgeArc(inv * 0.65f * (0.5f + 0.5f * Mathf.Sin(_simTime * 90f)), widthMult: Mathf.Max(0.25f, inv));
                UpdateConvergenceApex(aimPoint, 1f, coreW, inv, isCollapse: true);

                if (_stageElapsed >= collapseDuration)
                {
                    ForceStopImmediate();
                    OnStageChanged?.Invoke(LaserBeamStage.Inactive);
                }
            }
        }

        private bool AnyBarrelHit =>
            (_leftRig != null && _leftRig.LastHit.DidHit)
            || (_rightRig != null && _rightRig.LastHit.DidHit);

        private void EnterStage(LaserBeamStage next)
        {
            _stage = next;
            _stageElapsed = 0f;

            switch (next)
            {
                case LaserBeamStage.MagneticCharge:
                    if (_leftRig != null) _leftRig.LastHit = default;
                    if (_rightRig != null) _rightRig.LastHit = default;
                    EnableMuzzleChargeOnly(true);
                    TriggerMuzzleBurst(_leftRig, 10);
                    TriggerMuzzleBurst(_rightRig, 10);
                    break;

                case LaserBeamStage.IgnitionSnap:
                    SetBeamsEnabled(true);
                    TriggerMuzzleBurst(_leftRig, 28);
                    TriggerMuzzleBurst(_rightRig, 28);
                    break;

                case LaserBeamStage.PlasmaSustain:
                    SetBeamsEnabled(true);
                    _damagePulseAccum = 0f;
                    break;

                case LaserBeamStage.ThermalCollapse:
                    StopContinuousParticles(_leftRig);
                    StopContinuousParticles(_rightRig);
                    if (_apexSparks != null) _apexSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    TriggerCollapseArcPuff(_leftRig);
                    TriggerCollapseArcPuff(_rightRig);
                    break;

                case LaserBeamStage.Inactive:
                    SetRigsActive(false);
                    break;
            }

            OnStageChanged?.Invoke(next);
        }

        private void EmitBeamDamagePulseNow()
        {
            LaserBeamHitResult lh = _leftRig != null ? _leftRig.LastHit : default;
            LaserBeamHitResult rh = _rightRig != null ? _rightRig.LastHit : default;
            OnBeamDamagePulse?.Invoke(lh, rh, _isCritSurge);
        }

        private Vector3 ResolveGlobalAimPoint()
        {
            if (_customAimResolver != null)
                return _customAimResolver();

            float effectiveRange = MaxRange;
            if (_lockedTarget != null)
            {
                Vector3 toLocked = _lockedTarget.position - transform.position;
                float lockedDist = toLocked.magnitude;
                if (lockedDist > 0.01f)
                    return lockedDist <= effectiveRange
                        ? _lockedTarget.position
                        : transform.position + (toLocked / lockedDist) * effectiveRange;
            }

            if (combatCamera != null)
            {
                Ray camRay = combatCamera.ViewportPointToRay(new Vector3(reticleViewportPos.x, reticleViewportPos.y, 0f));
                float camDepthOffset = Mathf.Max(0f, Vector3.Dot(transform.position - camRay.origin, camRay.direction));
                Vector3 rayOrigin = camRay.origin + camRay.direction * camDepthOffset;
                if (_customHitResolver != null)
                {
                    var customCamHit = _customHitResolver(rayOrigin, camRay.direction, effectiveRange);
                    if (customCamHit.DidHit) return customCamHit.Point;
                }
                if (Physics.Raycast(rayOrigin, camRay.direction, out RaycastHit camHit, effectiveRange, hitMask, QueryTriggerInteraction.Ignore))
                    return camHit.point;
                return rayOrigin + camRay.direction * effectiveRange;
            }

            return transform.position + transform.forward * effectiveRange;
        }

        private LaserBeamHitResult ResolveSingleBarrelHit(Vector3 origin, Vector3 dir, float maxDist)
        {
            float checkDist = Mathf.Min(maxDist, MaxRange);
            if (_customHitResolver != null)
            {
                var custom = _customHitResolver(origin, dir, checkDist);
                if (custom.DidHit) return custom;
            }

            if (Physics.Raycast(origin, dir, out RaycastHit hit, checkDist, hitMask, QueryTriggerInteraction.Ignore))
            {
                return new LaserBeamHitResult
                {
                    DidHit = true,
                    Point = hit.point,
                    Normal = hit.normal.sqrMagnitude > 0.001f ? hit.normal.normalized : -dir,
                    Distance = hit.distance,
                    HitTag = hit.collider
                };
            }

            return new LaserBeamHitResult
            {
                DidHit = false,
                Point = origin + dir * checkDist,
                Normal = -dir,
                Distance = checkDist
            };
        }

        private Color StyleCoreTint => _activeStyle != null
            ? new Color(_activeStyle.CoreR, _activeStyle.CoreG, _activeStyle.CoreB, 1f)
            : new Color(0.86f, 0.99f, 1.00f, 1f);

        private Color StylePrimaryTint => _activeStyle != null
            ? new Color(_activeStyle.PrimaryR, _activeStyle.PrimaryG, _activeStyle.PrimaryB, 1f)
            : CyanTint;

        private Color StyleSecondaryTint => _activeStyle != null
            ? new Color(_activeStyle.SecondaryR, _activeStyle.SecondaryG, _activeStyle.SecondaryB, 1f)
            : SapphireTint;

        private Color StyleArcTint => _activeStyle != null
            ? new Color(_activeStyle.ArcR, _activeStyle.ArcG, _activeStyle.ArcB, 1f)
            : CyanTint;

        private Color StyleCritTint => _activeStyle != null
            ? new Color(_activeStyle.CritR, _activeStyle.CritG, _activeStyle.CritB, 1f)
            : GoldCritTint;

        private Color ActiveCoreTint => _isCritSurge ? Color.Lerp(StyleCritTint, Color.white, 0.45f) : StyleCoreTint;
        private Color ActivePrimaryTint => _isCritSurge ? StyleCritTint : StylePrimaryTint;
        private Color ActiveSecondaryTint => _isCritSurge ? Color.Lerp(StyleCritTint, StyleSecondaryTint, 0.35f) : StyleSecondaryTint;
        private Color ActiveArcTint => _isCritSurge ? StyleCritTint : StyleArcTint;
        private Color ActiveCritTint => StyleCritTint;

        private float ComputeMuzzleFlareCamProximityFade(Vector3 flareWorldPos)
        {
            Camera cam = combatCamera != null ? combatCamera : Camera.main;
            if (cam == null) return 1f;
            float camDist = Vector3.Distance(cam.transform.position, flareWorldPos);
            if (camDist < 2.8f) return 0f;
            return Mathf.Clamp01((camDist - 2.8f) / 1.8f);
        }

        private void UpdateChargeStage(BarrelRig rig, float progress)
        {
            if (rig == null || rig.Muzzle == null) return;
            Vector3 aimDir = rig.Muzzle.forward;
            if (aimDir.sqrMagnitude < 0.001f) aimDir = Vector3.forward;
            Vector3 normDir = aimDir.normalized;
            Quaternion axialRot = Quaternion.LookRotation(normDir);

            rig.MuzzleLight.enabled = true;
            rig.MuzzleLight.intensity = Mathf.Lerp(1.2f, 8.2f, progress);
            rig.MuzzleLight.color = ActivePrimaryTint;

            float widthRatio = Mathf.Clamp(coreBaseWidth / 0.50f, 0.72f, 1.65f);
            float ringScale = Mathf.Lerp(2.10f, 0.96f, progress) * widthRatio;
            float orbScale = Mathf.Lerp(0.18f, 0.85f, progress) * widthRatio;
            float spin = _simTime * 560f;

            if (rig.MuzzleRingTf != null)
            {
                rig.MuzzleRingTf.gameObject.SetActive(true);
                rig.MuzzleRingTf.position = rig.Muzzle.position + normDir * 0.18f;
                rig.MuzzleRingTf.rotation = axialRot * Quaternion.Euler(0f, 0f, spin);
                rig.MuzzleRingTf.localScale = Vector3.one * ringScale;
                SetAdditiveQuadTinted(rig.MuzzleRingMat, ActivePrimaryTint, Mathf.Sin(progress * Mathf.PI * 0.85f), 1.95f);
            }
            if (rig.MuzzleVortexTf != null)
            {
                rig.MuzzleVortexTf.gameObject.SetActive(true);
                rig.MuzzleVortexTf.position = rig.Muzzle.position + normDir * 0.82f;
                rig.MuzzleVortexTf.rotation = axialRot * Quaternion.Euler(0f, 0f, -spin * 1.35f);
                rig.MuzzleVortexTf.localScale = Vector3.one * (ringScale * 0.72f);
                SetAdditiveQuadTinted(rig.MuzzleVortexMat, ActiveSecondaryTint, progress * 0.92f, 1.80f);
            }
            if (rig.MuzzlePlasmaOrbTf != null)
            {
                rig.MuzzlePlasmaOrbTf.gameObject.SetActive(true);
                rig.MuzzlePlasmaOrbTf.position = rig.Muzzle.position + normDir * 0.12f;
                rig.MuzzlePlasmaOrbTf.localScale = Vector3.one * orbScale;
                FaceCamera(rig.MuzzlePlasmaOrbTf);
                SetAdditiveQuadTinted(rig.MuzzlePlasmaOrbMat, ActivePrimaryTint, 0.35f + progress * 0.65f, 1.85f);
            }
            if (rig.MuzzleFlareTf != null)
            {
                float flareScale = _activeStyle != null && _activeStyle.MuzzleFlareScale > 0.05f
                    ? _activeStyle.MuzzleFlareScale
                    : 0.56f;
                Vector3 flarePos = rig.Muzzle.position + normDir * 0.36f;
                float camProxFade = ComputeMuzzleFlareCamProximityFade(flarePos);
                bool showFlare = progress > 0.28f && camProxFade > 0.02f;
                rig.MuzzleFlareTf.gameObject.SetActive(showFlare);
                if (showFlare)
                {
                    float fs = Mathf.Lerp(0.75f, 1.40f, progress) * camProxFade;
                    rig.MuzzleFlareTf.position = flarePos;
                    rig.MuzzleFlareTf.localScale = new Vector3(1.25f * fs * flareScale, 0.38f * fs * flareScale, 1f);
                    FaceCamera(rig.MuzzleFlareTf, rollDeg: 0f);
                    Color flareTint = _isCritSurge ? ActiveCritTint : Color.Lerp(ActivePrimaryTint, Color.white, 0.25f);
                    SetAdditiveQuadTinted(rig.MuzzleFlareMat, flareTint, progress * 0.85f * camProxFade, 1.15f);
                }
            }
            if (rig.MuzzleCollapseTf != null)
                rig.MuzzleCollapseTf.gameObject.SetActive(false);

            HideMachRings(rig);

            if (rig.MuzzleSparks != null && !rig.MuzzleSparks.isPlaying)
                rig.MuzzleSparks.Play();
        }

        private void UpdateActiveBeam(
            BarrelRig rig,
            Vector3 desiredAimPoint,
            float reachProgress,
            float widthMultiplier,
            float alpha,
            bool isCollapse,
            float collapseProgress = 0f)
        {
            if (rig == null || rig.Muzzle == null) return;

            Vector3 origin = rig.Muzzle.position;
            Vector3 toTarget = desiredAimPoint - origin;
            float dist = toTarget.magnitude;
            Vector3 dir = dist > 0.001f ? (toTarget / dist) : rig.Muzzle.forward;
            Quaternion axialRot = Quaternion.LookRotation(dir);

            float effectiveRange = MaxRange;
            var hit = ResolveSingleBarrelHit(origin, dir, Mathf.Min(dist + 4f, effectiveRange));
            rig.LastHit = hit;
            Vector3 finalEnd = hit.DidHit
                ? hit.Point
                : (dist <= effectiveRange + 16f ? desiredAimPoint : hit.Point);
            Vector3 currentEnd = Vector3.Lerp(origin, finalEnd, Mathf.Clamp01(reachProgress));
            float beamLen = Mathf.Max(4f, Vector3.Distance(origin, currentEnd));
            float missTipFade = hit.DidHit ? 0f : 1f;

            // 1. Núcleo Sabre de Luz HDR (com _BeamLengthMeters real para detalhe nítido de perto!)
            rig.CoreBeam.widthMultiplier = coreBaseWidth * Mathf.Max(0.01f, widthMultiplier);
            rig.CoreBeam.SetPosition(0, origin);
            rig.CoreBeam.SetPosition(1, currentEnd);
            SetLineAlpha(rig.CoreBeam, alpha);
            ApplyBeamMpb(rig.CoreBeam, rig.CoreMpb, beamLen, missTipFade);

            // 2. Bainha Volumétrica de Plasma Turbulento
            if (rig.PlasmaSheath != null)
            {
                rig.PlasmaSheath.widthMultiplier = sheathBaseWidth * Mathf.Max(0.02f, widthMultiplier);
                rig.PlasmaSheath.SetPosition(0, origin);
                rig.PlasmaSheath.SetPosition(1, currentEnd);
                SetLineAlpha(rig.PlasmaSheath, alpha * 0.90f);
                ApplyBeamMpb(rig.PlasmaSheath, rig.SheathMpb, beamLen, missTipFade);
            }

            // 3. 2 Filamentos de Raios Fractais Tesla (28 nós, claramente visíveis chicoteando FORA do núcleo!)
            float arcWidthFactor = isCollapse ? Mathf.Max(0.32f, (1f - collapseProgress) * 1.25f) : Mathf.Max(0.45f, widthMultiplier);
            float arcJitterBoost = isCollapse ? Mathf.Lerp(1.0f, 1.95f, collapseProgress) : 1.0f;
            float arcAlpha = isCollapse ? Mathf.Clamp01((1f - collapseProgress) * (0.65f + 0.55f * Mathf.Sin(_simTime * 90f))) : alpha;

            UpdateElectricArcLine(rig.ArcA, rig.ArcMpbA, rig.ArcBufferA, origin, currentEnd, beamLen, missTipFade, seedOffset: 1.7f, spinSign: 1f, arcWidthFactor, arcAlpha, arcJitterBoost);
            UpdateElectricArcLine(rig.ArcB, rig.ArcMpbB, rig.ArcBufferB, origin, currentEnd, beamLen, missTipFade, seedOffset: 9.3f, spinSign: -1f, arcWidthFactor * 0.88f, arcAlpha * 0.92f, arcJitterBoost);

            // 4. Anéis de Compressão Mach viajando do bocal ao longo do feixe!
            UpdateMachCompressionRings(rig, origin, dir, axialRot, beamLen, alpha, widthMultiplier, isCollapse);

            // 5. Boca do Canhão — Anel Magnético axial + Vórtice em profundidade + Flare Anamórfico horizontal calibrado
            rig.MuzzleLight.enabled = alpha > 0.02f;
            rig.MuzzleLight.intensity = 9.0f * alpha * Mathf.Clamp(widthMultiplier, 0.25f, 1.5f);
            rig.MuzzleLight.color = ActivePrimaryTint;

            float widthRatio = Mathf.Clamp(coreBaseWidth / 0.50f, 0.72f, 1.65f);
            if (rig.MuzzleRingTf != null)
            {
                rig.MuzzleRingTf.gameObject.SetActive(!isCollapse);
                rig.MuzzleRingTf.position = origin + dir * 0.16f;
                rig.MuzzleRingTf.rotation = axialRot * Quaternion.Euler(0f, 0f, _simTime * 480f);
                rig.MuzzleRingTf.localScale = Vector3.one * (1.58f * widthRatio * Mathf.Clamp(widthMultiplier, 0.7f, 1.45f));
                SetAdditiveQuadTinted(rig.MuzzleRingMat, ActivePrimaryTint, alpha * 0.88f, 1.90f);
            }
            if (rig.MuzzleVortexTf != null)
            {
                rig.MuzzleVortexTf.gameObject.SetActive(!isCollapse);
                rig.MuzzleVortexTf.position = origin + dir * 1.15f;
                rig.MuzzleVortexTf.rotation = axialRot * Quaternion.Euler(0f, 0f, -_simTime * 640f);
                rig.MuzzleVortexTf.localScale = Vector3.one * (1.18f * widthRatio * Mathf.Clamp(widthMultiplier, 0.65f, 1.4f));
                SetAdditiveQuadTinted(rig.MuzzleVortexMat, ActiveSecondaryTint, alpha * 0.76f, 1.75f);
            }
            if (rig.MuzzlePlasmaOrbTf != null)
                rig.MuzzlePlasmaOrbTf.gameObject.SetActive(false);

            if (rig.MuzzleFlareTf != null)
            {
                float flareScale = _activeStyle != null && _activeStyle.MuzzleFlareScale > 0.05f
                    ? _activeStyle.MuzzleFlareScale
                    : 0.56f;
                Vector3 flarePos = origin + dir * 0.36f;
                float camProxFade = ComputeMuzzleFlareCamProximityFade(flarePos);
                bool showFlare = !isCollapse && alpha > 0.05f && camProxFade > 0.02f;
                rig.MuzzleFlareTf.gameObject.SetActive(showFlare);
                if (showFlare)
                {
                    float fPulse = (1.0f + Mathf.Sin(_simTime * 48f) * 0.10f) * Mathf.Clamp(widthMultiplier, 0.45f, 1.45f) * camProxFade;
                    rig.MuzzleFlareTf.position = flarePos;
                    // Flare anamórfico horizontal calibrado (sem artefato branco gigante nas bordas da câmera)
                    rig.MuzzleFlareTf.localScale = new Vector3(1.42f * fPulse * flareScale, 0.44f * fPulse * flareScale, 1f);
                    FaceCamera(rig.MuzzleFlareTf, rollDeg: 0f);
                    Color flareTint = _isCritSurge
                        ? ActiveCritTint
                        : Color.Lerp(ActivePrimaryTint, Color.white, 0.25f);
                    SetAdditiveQuadTinted(rig.MuzzleFlareMat, flareTint, alpha * camProxFade, 1.18f);
                }
            }

            if (rig.MuzzleCollapseTf != null)
            {
                rig.MuzzleCollapseTf.gameObject.SetActive(isCollapse);
                if (isCollapse)
                {
                    rig.MuzzleCollapseTf.position = origin + dir * 0.15f;
                    rig.MuzzleCollapseTf.localScale = Vector3.one * (Mathf.Lerp(0.95f, 2.40f, collapseProgress) * widthRatio);
                    FaceCamera(rig.MuzzleCollapseTf, rollDeg: collapseProgress * 120f);
                    SetAdditiveQuadTinted(rig.MuzzleCollapseMat, ActivePrimaryTint, (1f - collapseProgress) * 1.1f, 1.95f);
                }
            }

            // 6. Impacto 3 Camadas na Superfície Atingida
            bool showImpact = hit.DidHit && reachProgress >= 0.96f && alpha > 0.18f && !isCollapse;
            if (rig.ImpactRoot != null)
            {
                rig.ImpactRoot.SetActive(showImpact);
                if (showImpact)
                {
                    Vector3 nrm = hit.Normal.sqrMagnitude > 0.001f ? hit.Normal.normalized : -dir;
                    rig.ImpactRoot.transform.SetPositionAndRotation(hit.Point + nrm * 0.15f, Quaternion.LookRotation(nrm));

                    float impPulse = 0.92f + Mathf.PerlinNoise(_simTime * 30f, 2.1f) * 0.36f;
                    if (rig.ImpactShockwaveTf != null)
                    {
                        rig.ImpactShockwaveTf.localScale = Vector3.one * (3.25f * impPulse * widthMultiplier);
                        rig.ImpactShockwaveTf.localRotation = Quaternion.Euler(0f, 0f, _simTime * 220f);
                        SetAdditiveQuadTinted(rig.ImpactShockwaveMat, ActivePrimaryTint, alpha * 0.88f, 2.0f);
                    }
                    if (rig.ImpactElectricTf != null)
                    {
                        rig.ImpactElectricTf.localScale = Vector3.one * (3.15f * impPulse);
                        FaceCamera(rig.ImpactElectricTf, rollDeg: Mathf.Floor(_simTime * 24f) * 47f);
                        Color impElecTint = _isCritSurge ? ActiveCritTint : Color.Lerp(ActiveCoreTint, ActivePrimaryTint, 0.45f);
                        SetAdditiveQuadTinted(rig.ImpactElectricMat, impElecTint, alpha, 1.95f);
                    }
                    if (rig.ImpactAmberTf != null)
                    {
                        rig.ImpactAmberTf.localScale = Vector3.one * (2.45f * impPulse);
                        FaceCamera(rig.ImpactAmberTf, rollDeg: -_simTime * 140f);
                        Color impSecTint = Color.Lerp(ActiveCritTint, ActiveSecondaryTint, 0.35f);
                        SetAdditiveQuadTinted(rig.ImpactAmberMat, impSecTint, alpha * 0.92f, 1.90f);
                    }
                    if (rig.ImpactLight != null)
                    {
                        rig.ImpactLight.enabled = true;
                        rig.ImpactLight.intensity = 8.4f * alpha * impPulse;
                        rig.ImpactLight.color = ActivePrimaryTint;
                    }
                    if (rig.ImpactSparks != null && !rig.ImpactSparks.isPlaying)
                        rig.ImpactSparks.Play();
                }
                else
                {
                    if (rig.ImpactLight != null) rig.ImpactLight.enabled = false;
                    if (rig.ImpactSparks != null && rig.ImpactSparks.isPlaying)
                        rig.ImpactSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        private void UpdateMachCompressionRings(
            BarrelRig rig,
            Vector3 origin,
            Vector3 dir,
            Quaternion axialRot,
            float beamLen,
            float alpha,
            float widthMult,
            bool isCollapse)
        {
            if (rig.MachRingTfs == null) return;
            float maxTravel = Mathf.Min(beamLen * 0.88f, Mathf.Max(320f, MaxRange * 0.72f));
            bool visible = !isCollapse && alpha > 0.12f && maxTravel > 4f;
            float ringFreq = _activeStyle != null && _activeStyle.MachRingFrequency > 0.1f
                ? _activeStyle.MachRingFrequency
                : 2.15f;
            float widthRatio = Mathf.Clamp(coreBaseWidth / 0.50f, 0.75f, 1.75f);

            for (int i = 0; i < rig.MachRingTfs.Length; i++)
            {
                var tf = rig.MachRingTfs[i];
                var mat = rig.MachRingMats[i];
                if (tf == null) continue;
                tf.gameObject.SetActive(visible);
                if (!visible) continue;

                float phase = Mathf.Repeat(_simTime * ringFreq + i / (float)rig.MachRingTfs.Length, 1f);
                float dist = Mathf.Lerp(1.2f, maxTravel, phase * phase * 0.35f + phase * 0.65f);
                tf.position = origin + dir * dist;
                tf.rotation = axialRot * Quaternion.Euler(0f, 0f, _simTime * (340f + i * 95f));
                float scale = Mathf.Lerp(1.55f, 3.35f, phase) * widthRatio * Mathf.Clamp(widthMult, 0.7f, 1.35f);
                tf.localScale = Vector3.one * scale;
                float edgeFade = Mathf.Sin(phase * Mathf.PI);
                float travelFade = Mathf.Clamp01(1f - Mathf.Max(0f, phase - 0.60f) / 0.40f);
                float ringA = edgeFade * Mathf.Lerp(0.42f, 1.0f, travelFade) * alpha * 0.84f;
                Color ringTint = (i % 2 == 0) ? ActivePrimaryTint : ActiveSecondaryTint;
                SetAdditiveQuadTinted(mat, ringTint, ringA, 1.85f);
            }
        }

        private void UpdateCrossBarrelBridgeArc(float alpha, float widthMult)
        {
            if (_bridgeArcLine == null || _leftRig?.Muzzle == null || _rightRig?.Muzzle == null) return;
            float bridgeBaseW = _activeStyle != null ? _activeStyle.BridgeArcWidth : 0.34f;
            bool show = alpha > 0.05f && bridgeBaseW > 0.01f;
            _bridgeArcLine.enabled = show;
            if (!show) return;

            Vector3 a = _leftRig.Muzzle.position;
            Vector3 b = _rightRig.Muzzle.position;
            Vector3 fwd = transform.forward.sqrMagnitude > 0.001f ? transform.forward : Vector3.forward;
            Vector3 up = transform.up.sqrMagnitude > 0.001f ? transform.up : Vector3.up;
            float stepped = Mathf.Floor(_simTime * 42f) * 0.51f;

            for (int i = 0; i < _bridgeBuffer.Length; i++)
            {
                float t = i / (float)(_bridgeBuffer.Length - 1);
                Vector3 basePos = Vector3.Lerp(a, b, t);
                float env = (i == 0 || i == _bridgeBuffer.Length - 1) ? 0f : Mathf.Sin(t * Mathf.PI);
                float jf = (Mathf.PerlinNoise(t * 11f, stepped) - 0.5f) * 2.4f;
                float ju = (Mathf.PerlinNoise(stepped, t * 11f + 3.2f) - 0.5f) * 2.1f;
                _bridgeBuffer[i] = basePos + (fwd * jf * 0.75f + up * ju * 0.85f + fwd * 0.35f) * env;
            }
            if (_bridgeMat != null && _bridgeMat.HasProperty(BeamLengthPropId))
                _bridgeMat.SetFloat(BeamLengthPropId, Mathf.Max(6f, Vector3.Distance(a, b)));
            _bridgeArcLine.widthMultiplier = bridgeBaseW * Mathf.Max(0.25f, widthMult);
            _bridgeArcLine.SetPositions(_bridgeBuffer);
            SetLineAlpha(_bridgeArcLine, alpha);
        }

        private void UpdateConvergenceApex(Vector3 aimPoint, float reachProgress, float widthMult, float alpha, bool isCollapse)
        {
            if (_apexRoot == null) return;

            Vector3 apexPos = aimPoint;
            bool hasHit = false;
            float bestDist = float.MaxValue;
            if (_leftRig != null && _leftRig.LastHit.DidHit && _leftRig.LastHit.Distance < bestDist)
            {
                bestDist = _leftRig.LastHit.Distance;
                apexPos = _leftRig.LastHit.Point;
                hasHit = true;
            }
            if (_rightRig != null && _rightRig.LastHit.DidHit && _rightRig.LastHit.Distance < bestDist)
            {
                bestDist = _rightRig.LastHit.Distance;
                apexPos = _rightRig.LastHit.Point;
                hasHit = true;
            }

            // Só ativa a singularidade de impacto quando há colisão real (evita orbe flutuando no vácuo!)
            bool show = hasHit && !isCollapse && reachProgress >= 0.88f && alpha > 0.14f;
            _apexRoot.SetActive(show);
            if (!show)
            {
                if (_apexLight != null) _apexLight.enabled = false;
                if (_apexSparks != null && _apexSparks.isPlaying)
                    _apexSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }

            _apexRoot.transform.position = apexPos;
            float camDist = combatCamera != null ? Vector3.Distance(combatCamera.transform.position, apexPos) : 60f;
            // Escala compensada pela perspectiva para o nó de fusão continuar épico em curta ou longa distância!
            float sizeBase = Mathf.Clamp(camDist * 0.042f, 3.2f, 18.5f) * 1.25f;
            float pulse = 0.92f + Mathf.PerlinNoise(_simTime * 34f, 6.7f) * 0.34f;
            float s = sizeBase * pulse * Mathf.Clamp(widthMult, 0.55f, 1.45f);

            if (_apexBurstTf != null)
            {
                _apexBurstTf.localScale = Vector3.one * s;
                FaceCamera(_apexBurstTf, rollDeg: _simTime * 110f);
                Color burstTint = _isCritSurge ? ActiveCritTint : Color.Lerp(ActiveCoreTint, ActivePrimaryTint, 0.35f);
                SetAdditiveQuadTinted(_apexBurstMat, burstTint, alpha * 0.96f, 2.20f);
            }
            if (_apexFlareTf != null)
            {
                // Flare anamórfico horizontal no ponto de impacto dos raios
                _apexFlareTf.localScale = new Vector3(s * 2.15f, s * 0.92f, 1f);
                FaceCamera(_apexFlareTf, rollDeg: 0f);
                SetAdditiveQuadTinted(_apexFlareMat, ActivePrimaryTint, alpha, 2.05f);
            }
            if (_apexShockTf != null)
            {
                float wavePhase = Mathf.Repeat(_simTime * 2.4f, 1f);
                _apexShockTf.localScale = Vector3.one * (s * Mathf.Lerp(0.75f, 1.85f, wavePhase));
                FaceCamera(_apexShockTf, rollDeg: -_simTime * 75f);
                SetAdditiveQuadTinted(_apexShockMat, ActiveSecondaryTint, (1f - wavePhase) * alpha * 0.80f, 1.85f);
            }
            if (_apexLight != null)
            {
                _apexLight.enabled = true;
                _apexLight.color = ActivePrimaryTint;
                _apexLight.intensity = 12.0f * alpha * pulse;
            }
            if (_apexSparks != null && !_apexSparks.isPlaying)
                _apexSparks.Play();
        }

        private void UpdateElectricArcLine(
            LineRenderer arcLine,
            MaterialPropertyBlock mpb,
            Vector3[] buffer,
            Vector3 start,
            Vector3 end,
            float beamLen,
            float missTipFade,
            float seedOffset,
            float spinSign,
            float widthMult,
            float alpha,
            float jitterBoost = 1.0f)
        {
            if (arcLine == null || buffer == null || buffer.Length < 2) return;

            Vector3 beamVec = end - start;
            float length = beamVec.magnitude;
            Vector3 forward = length > 0.001f ? (beamVec / length) : Vector3.forward;

            Vector3 upRef = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(upRef, forward).normalized;
            Vector3 up = Vector3.Cross(forward, right).normalized;

            // Quantização rápida (38 Hz) reproduz estalo autêntico de descarga elétrica de alta voltagem
            float steppedTime = Mathf.Floor(_simTime * 38f) * 0.41f + seedOffset;
            int count = buffer.Length;
            float radiusScale = arcRadius * jitterBoost * Mathf.Clamp(length / 48f, 0.55f, 1.45f);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                Vector3 basePos = Vector3.Lerp(start, end, t);

                // Ancorado no anel magnético (t=0) e no ápice (t=1), chicoteando largo fora da bainha no meio!
                float envelope = (i == 0 || i == count - 1) ? 0f : Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.72f);
                float angle = (t * 16f * spinSign) - (_simTime * 26f * spinSign);

                float noiseR = (Mathf.PerlinNoise(t * 12.5f, steppedTime) - 0.5f) * 2.5f;
                float noiseU = (Mathf.PerlinNoise(steppedTime, t * 12.5f + 4.1f) - 0.5f) * 2.5f;

                Vector3 radialHelix = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * (radiusScale * 0.52f);
                Vector3 jaggedJitter = (right * noiseR + up * noiseU) * (radiusScale * 0.92f);

                buffer[i] = basePos + (radialHelix + jaggedJitter) * envelope;
            }

            arcLine.widthMultiplier = arcBaseWidth * Mathf.Max(0.24f, widthMult);
            arcLine.SetPositions(buffer);
            SetLineAlpha(arcLine, alpha);
            ApplyBeamMpb(arcLine, mpb, beamLen, missTipFade);
        }

        private static void ApplyBeamMpb(LineRenderer lr, MaterialPropertyBlock mpb, float lenMeters, float missTipFade)
        {
            if (lr == null || mpb == null) return;
            lr.GetPropertyBlock(mpb);
            mpb.SetFloat(BeamLengthPropId, Mathf.Max(6f, lenMeters));
            mpb.SetFloat(MissTipFadePropId, missTipFade);
            lr.SetPropertyBlock(mpb);
        }

        private BarrelRig BuildBarrelRig(string rigName, Transform muzzle)
        {
            GameObject root = new GameObject(rigName);
            root.transform.SetParent(muzzle, false);

            int segs = Mathf.Max(8, arcSegments);
            var rig = new BarrelRig
            {
                Muzzle = muzzle,
                Root = root,
                ArcBufferA = new Vector3[segs],
                ArcBufferB = new Vector3[segs],
                CoreMpb = new MaterialPropertyBlock(),
                SheathMpb = new MaterialPropertyBlock(),
                ArcMpbA = new MaterialPropertyBlock(),
                ArcMpbB = new MaterialPropertyBlock(),
                MachRingTfs = new Transform[CompressionRingCount],
                MachRingMats = new Material[CompressionRingCount]
            };

            rig.CoreBeam = CreateBeamLine(root.transform, "CoreLightsaber", 2, coreBaseWidth, isCore: true, _coreMat);
            rig.PlasmaSheath = CreateBeamLine(root.transform, "PlasmaSheath", 2, sheathBaseWidth, isCore: true, _sheathMat);
            rig.ArcA = CreateBeamLine(root.transform, "ElectricArc_A", segs, arcBaseWidth, isCore: false, _arcMatA);
            rig.ArcB = CreateBeamLine(root.transform, "ElectricArc_B", segs, arcBaseWidth * 0.85f, isCore: false, _arcMatB);

            var lightGo = new GameObject("MuzzleHdrLight");
            lightGo.transform.SetParent(root.transform, false);
            rig.MuzzleLight = lightGo.AddComponent<Light>();
            rig.MuzzleLight.type = LightType.Point;
            rig.MuzzleLight.color = ActivePrimaryTint;
            rig.MuzzleLight.range = 12f;
            rig.MuzzleLight.intensity = 0f;
            rig.MuzzleLight.shadows = LightShadows.None;

            (rig.MuzzleRingTf, rig.MuzzleRingMat) = CreateAdditiveQuad(root.transform, "MuzzleChargeRing", _texMuzzleRing, ActivePrimaryTint, 0.16f);
            (rig.MuzzleVortexTf, rig.MuzzleVortexMat) = CreateAdditiveQuad(root.transform, "MuzzleChargeVortex", _texMuzzleVortex ?? _texMuzzleRing, ActiveSecondaryTint, 0.95f);
            (rig.MuzzlePlasmaOrbTf, rig.MuzzlePlasmaOrbMat) = CreateAdditiveQuad(root.transform, "MuzzlePlasmaOrb", _texMuzzlePlasmaOrb, ActivePrimaryTint, 0.12f);
            (rig.MuzzleFlareTf, rig.MuzzleFlareMat) = CreateAdditiveQuad(root.transform, "MuzzleAnamorphicFlare", _texMuzzleFlare, Color.Lerp(ActivePrimaryTint, Color.white, 0.25f), 0.36f);
            (rig.MuzzleCollapseTf, rig.MuzzleCollapseMat) = CreateAdditiveQuad(root.transform, "MuzzleCollapsePuff", _texCollapsePuff, ActivePrimaryTint, 0.15f);

            for (int k = 0; k < CompressionRingCount; k++)
            {
                Color ringInitColor = k % 2 == 0 ? ActivePrimaryTint : ActiveSecondaryTint;
                (rig.MachRingTfs[k], rig.MachRingMats[k]) = CreateAdditiveQuad(
                    transform.parent != null ? transform.parent : transform,
                    $"{rigName}_MachRing_{k}",
                    _texMuzzleRing,
                    ringInitColor,
                    0f);
            }

            rig.MuzzleSparks = CreateSparksEmitter(root.transform, "MuzzleSparks", isImpact: false);

            rig.ImpactRoot = new GameObject($"{rigName}_ImpactRig");
            rig.ImpactRoot.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
            (rig.ImpactShockwaveTf, rig.ImpactShockwaveMat) = CreateAdditiveQuad(rig.ImpactRoot.transform, "ImpactShockwave", _texImpactShockwave, ActivePrimaryTint, 0f);
            (rig.ImpactElectricTf, rig.ImpactElectricMat) = CreateAdditiveQuad(rig.ImpactRoot.transform, "ImpactElectricBurst", _texImpactElectric, Color.Lerp(ActiveCoreTint, ActivePrimaryTint, 0.45f), 0.05f);
            (rig.ImpactAmberTf, rig.ImpactAmberMat) = CreateAdditiveQuad(rig.ImpactRoot.transform, "ImpactAmberSparks", _texImpactAmber, Color.Lerp(ActiveCritTint, ActiveSecondaryTint, 0.35f), 0.09f);

            var impLightGo = new GameObject("ImpactHdrLight");
            impLightGo.transform.SetParent(rig.ImpactRoot.transform, false);
            rig.ImpactLight = impLightGo.AddComponent<Light>();
            rig.ImpactLight.type = LightType.Point;
            rig.ImpactLight.color = ActivePrimaryTint;
            rig.ImpactLight.range = 18f;
            rig.ImpactLight.intensity = 0f;
            rig.ImpactLight.shadows = LightShadows.None;

            rig.ImpactSparks = CreateSparksEmitter(rig.ImpactRoot.transform, $"{rigName}_ImpactSparks", isImpact: true);
            rig.ImpactRoot.SetActive(false);

            return rig;
        }

        private void EnsureSharedConvergenceAndBridgeRigs()
        {
            Transform fxParent = transform.parent != null ? transform.parent : transform;

            if (_bridgeArcLine == null)
            {
                _bridgeBuffer = new Vector3[BridgeArcSegments];
                float bridgeW = _activeStyle != null && _activeStyle.BridgeArcWidth > 0.01f ? _activeStyle.BridgeArcWidth : 0.34f;
                _bridgeArcLine = CreateBeamLine(fxParent, "CrossBarrelTeslaBridge", BridgeArcSegments, bridgeW, isCore: false, _bridgeMat);
                _bridgeArcLine.enabled = false;
            }

            if (_apexRoot == null)
            {
                _apexRoot = new GameObject("LaserConvergenceApexRig");
                _apexRoot.transform.SetParent(fxParent, false);
                (_apexBurstTf, _apexBurstMat) = CreateAdditiveQuad(_apexRoot.transform, "ApexFusionBurst", _texImpactElectric, Color.Lerp(ActiveCoreTint, ActivePrimaryTint, 0.35f), 0f);
                (_apexFlareTf, _apexFlareMat) = CreateAdditiveQuad(_apexRoot.transform, "ApexAnamorphicFlare", _texMuzzleFlare, ActivePrimaryTint, 0.04f);
                (_apexShockTf, _apexShockMat) = CreateAdditiveQuad(_apexRoot.transform, "ApexShockRing", _texImpactShockwave ?? _texMuzzleRing, ActiveSecondaryTint, 0.08f);

                _apexBurstTf.gameObject.SetActive(true);
                _apexFlareTf.gameObject.SetActive(true);
                _apexShockTf.gameObject.SetActive(true);

                var apexLightGo = new GameObject("ApexFusionLight");
                apexLightGo.transform.SetParent(_apexRoot.transform, false);
                _apexLight = apexLightGo.AddComponent<Light>();
                _apexLight.type = LightType.Point;
                _apexLight.color = ActivePrimaryTint;
                _apexLight.range = 24f;
                _apexLight.intensity = 0f;
                _apexLight.shadows = LightShadows.None;

                _apexSparks = CreateSparksEmitter(_apexRoot.transform, "ApexFusionSparks", isImpact: true);
                _apexRoot.SetActive(false);
            }
        }

        private (Transform, Material) CreateAdditiveQuad(Transform parent, string objName, Texture2D tex, Color tint, float localZ)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = objName;
            SafeDestroyObj(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = new Vector3(0f, 0f, localZ);

            var tmpl = Resources.Load<Material>("VFX/SkillVfxAdditive");
            Shader sh = (tmpl != null && tmpl.shader != null && tmpl.shader.isSupported ? tmpl.shader : null)
                     ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Universal Render Pipeline/Unlit")
                     ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = $"Mat_{objName}" };
            Texture2D safeTex = tex != null ? tex : _proceduralSparkTex;
            if (safeTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", safeTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", safeTex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent + 26;

            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            quad.SetActive(false);
            return (quad.transform, mat);
        }

        private static void SetAdditiveQuadTinted(Material mat, Color tint, float alpha, float hdrBoost)
        {
            if (mat == null) return;
            float a = Mathf.Clamp01(alpha);
            Color hdr = new Color(tint.r * hdrBoost * a, tint.g * hdrBoost * a, tint.b * hdrBoost * a, a);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdr);
        }

        private void FaceCamera(Transform tf, float rollDeg = 0f)
        {
            if (tf == null) return;
            Camera cam = combatCamera != null ? combatCamera : Camera.main;
            if (cam == null) return;
            tf.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, rollDeg);
        }

        private LineRenderer CreateBeamLine(Transform parent, string objName, int positionsCount, float width, bool isCore, Material mat)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = isCore ? 6 : 2;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = positionsCount;
            lr.sharedMaterial = mat;

            var curve = new AnimationCurve();
            if (isCore)
            {
                curve.AddKey(0.00f, 0.62f);
                curve.AddKey(0.05f, 1.00f);
                curve.AddKey(0.92f, 0.92f);
                curve.AddKey(1.00f, 0.78f);
            }
            else
            {
                curve.AddKey(0.00f, 0.35f);
                curve.AddKey(0.45f, 1.00f);
                curve.AddKey(1.00f, 0.32f);
            }
            lr.widthCurve = curve;
            lr.widthMultiplier = width;
            return lr;
        }

        private ParticleSystem CreateSparksEmitter(Transform parent, string objName, bool isImpact)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, isImpact ? 0.36f : 0.24f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(isImpact ? 14f : 20f, isImpact ? 36f : 44f);
            main.startSize = new ParticleSystem.MinMaxCurve(isImpact ? 0.16f : 0.10f, isImpact ? 0.38f : 0.24f);
            main.maxParticles = 180;

            var emission = ps.emission;
            emission.rateOverTime = isImpact ? 96f : 72f;

            var shape = ps.shape;
            shape.shapeType = isImpact ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
            shape.angle = isImpact ? 60f : 26f;
            shape.radius = isImpact ? 0.35f : 0.16f;

            ApplySparksStyle(ps, StyleCoreTint, StylePrimaryTint, StyleSecondaryTint, StyleCritTint, isImpact);

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.lengthScale = 4.2f;
                pr.velocityScale = 0.09f;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                pr.sharedMaterial = isImpact ? _impactSparkMat : _muzzleSparkMat;
            }

            return ps;
        }

        private void LoadLaserArtPack()
        {
            int loaded = 0;
            Texture2D LoadTex(string name)
            {
                var t = Resources.Load<Texture2D>(LaserTextureFolder + name);
                if (t != null) loaded++;
                return t;
            }

            _texBeamCore = LoadTex("vfx_laser_beam_core_tile");
            _texBeamArc = LoadTex("vfx_laser_beam_arc_tile");
            _texBeamPlasma = LoadTex("vfx_laser_beam_plasma_tile");
            _texBoltA = LoadTex("vfx_laser_electric_bolt_a");
            _texBoltB = LoadTex("vfx_laser_electric_bolt_b");
            _texMuzzleRing = LoadTex("vfx_laser_muzzle_ring");
            _texMuzzleVortex = LoadTex("vfx_laser_muzzle_vortex");
            _texMuzzleFlare = LoadTex("vfx_laser_muzzle_flare");
            _texMuzzlePlasmaOrb = LoadTex("vfx_laser_muzzle_plasma_orb");
            _texImpactShockwave = LoadTex("vfx_laser_impact_shockwave");
            _texImpactAmber = LoadTex("vfx_laser_impact_sparks_amber");
            _texImpactElectric = LoadTex("vfx_laser_impact_electric_burst");
            _texSparkAmber = LoadTex("vfx_laser_spark_amber_jet");
            _texSparkCyan = LoadTex("vfx_laser_spark_cyan_burst");
            _texCollapsePuff = LoadTex("vfx_laser_collapse_arc_puff");
            LoadedArtTextureCount = loaded;
        }

        private void EnsureBeamMaterials()
        {
            if (laserBeamHdrMaterial == null)
                laserBeamHdrMaterial = Resources.Load<Material>(BeamMaterialResourcePath);

            Shader beamShader = Resources.Load<Shader>(BeamShaderResourcePath)
                             ?? (laserBeamHdrMaterial != null ? laserBeamHdrMaterial.shader : null)
                             ?? Shader.Find("PlanetDiscover/VFX/CosmicLaserBeamHDR")
                             ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Sprites/Default");

            if (_coreMat == null && beamShader != null)
            {
                _coreMat = new Material(beamShader) { name = "Mat_LaserCoreHDR" };
                if (_texBeamCore != null && _coreMat.HasProperty("_MainTex")) _coreMat.SetTexture("_MainTex", _texBeamCore);
                if (_texBeamPlasma != null && _coreMat.HasProperty("_NoiseTex")) _coreMat.SetTexture("_NoiseTex", _texBeamPlasma);
                if (_coreMat.HasProperty("_BeamMode")) _coreMat.SetFloat("_BeamMode", 0f);
                if (_coreMat.HasProperty("_UseMainTex")) _coreMat.SetFloat("_UseMainTex", _texBeamCore != null ? 0.85f : 0f);
                if (_coreMat.HasProperty("_ScrollSpeed")) _coreMat.SetFloat("_ScrollSpeed", 48f);
                if (_coreMat.HasProperty(MissTipFadePropId)) _coreMat.SetFloat(MissTipFadePropId, 0f);
            }

            if (_sheathMat == null && beamShader != null)
            {
                _sheathMat = new Material(beamShader) { name = "Mat_LaserPlasmaSheathHDR" };
                if (_texBeamPlasma != null && _sheathMat.HasProperty("_NoiseTex")) _sheathMat.SetTexture("_NoiseTex", _texBeamPlasma);
                if (_texBeamArc != null && _sheathMat.HasProperty("_MainTex")) _sheathMat.SetTexture("_MainTex", _texBeamArc);
                if (_sheathMat.HasProperty("_BeamMode")) _sheathMat.SetFloat("_BeamMode", 1f);
                if (_sheathMat.HasProperty("_UseMainTex")) _sheathMat.SetFloat("_UseMainTex", _texBeamPlasma != null ? 0.92f : 0f);
                if (_sheathMat.HasProperty("_ScrollSpeed")) _sheathMat.SetFloat("_ScrollSpeed", 36f);
                if (_sheathMat.HasProperty(MissTipFadePropId)) _sheathMat.SetFloat(MissTipFadePropId, 0f);
            }

            if (_arcMatA == null && beamShader != null)
            {
                _arcMatA = new Material(beamShader) { name = "Mat_LaserElectricArcA_HDR" };
                Texture2D boltA = _texBoltA ?? _texBeamArc;
                if (boltA != null && _arcMatA.HasProperty("_MainTex")) _arcMatA.SetTexture("_MainTex", boltA);
                if (_texBeamPlasma != null && _arcMatA.HasProperty("_NoiseTex")) _arcMatA.SetTexture("_NoiseTex", _texBeamPlasma);
                if (_arcMatA.HasProperty("_BeamMode")) _arcMatA.SetFloat("_BeamMode", 2f);
                if (_arcMatA.HasProperty("_UseMainTex")) _arcMatA.SetFloat("_UseMainTex", boltA != null ? 0.94f : 0f);
                if (_arcMatA.HasProperty(MissTipFadePropId)) _arcMatA.SetFloat(MissTipFadePropId, 0f);
            }

            if (_arcMatB == null && beamShader != null)
            {
                _arcMatB = new Material(beamShader) { name = "Mat_LaserElectricArcB_HDR" };
                Texture2D boltB = _texBoltB ?? _texBeamArc;
                if (boltB != null && _arcMatB.HasProperty("_MainTex")) _arcMatB.SetTexture("_MainTex", boltB);
                if (_texBeamPlasma != null && _arcMatB.HasProperty("_NoiseTex")) _arcMatB.SetTexture("_NoiseTex", _texBeamPlasma);
                if (_arcMatB.HasProperty("_BeamMode")) _arcMatB.SetFloat("_BeamMode", 2f);
                if (_arcMatB.HasProperty("_UseMainTex")) _arcMatB.SetFloat("_UseMainTex", boltB != null ? 0.94f : 0f);
                if (_arcMatB.HasProperty(MissTipFadePropId)) _arcMatB.SetFloat(MissTipFadePropId, 0f);
            }

            if (_bridgeMat == null && beamShader != null)
            {
                _bridgeMat = new Material(beamShader) { name = "Mat_LaserBridgeTesla_HDR" };
                Texture2D bolt = _texBoltA ?? _texBeamArc;
                if (bolt != null && _bridgeMat.HasProperty("_MainTex")) _bridgeMat.SetTexture("_MainTex", bolt);
                if (_texBeamPlasma != null && _bridgeMat.HasProperty("_NoiseTex")) _bridgeMat.SetTexture("_NoiseTex", _texBeamPlasma);
                if (_bridgeMat.HasProperty("_BeamMode")) _bridgeMat.SetFloat("_BeamMode", 3f);
                if (_bridgeMat.HasProperty("_UseMainTex")) _bridgeMat.SetFloat("_UseMainTex", bolt != null ? 0.92f : 0f);
                if (_bridgeMat.HasProperty(MissTipFadePropId)) _bridgeMat.SetFloat(MissTipFadePropId, 0f);
            }

            if (_proceduralSparkTex == null)
            {
                _proceduralSparkTex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++)
                {
                    for (int x = 0; x < 64; x++)
                    {
                        float dx = (x / 63f - 0.5f) * 2f;
                        float dy = (y / 63f - 0.5f) * 2f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = r >= 0.96f ? 0f : Mathf.Pow(Mathf.Clamp01(1f - r), 2.5f);
                        _proceduralSparkTex.SetPixel(x, y, new Color(a, a, a, a));
                    }
                }
                _proceduralSparkTex.Apply(false, false);
            }

            var particleTmpl = Resources.Load<Material>("VFX/SkillVfxAdditive");
            Shader urpParticleShader = (particleTmpl != null && particleTmpl.shader != null && particleTmpl.shader.isSupported ? particleTmpl.shader : null)
                                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                    ?? Shader.Find("Sprites/Default")
                                    ?? beamShader;

            if (_muzzleSparkMat == null && urpParticleShader != null)
            {
                Color muzzleSparkCol = Color.Lerp(StylePrimaryTint, Color.white, 0.28f) * 3.4f;
                muzzleSparkCol.a = 1f;
                _muzzleSparkMat = CreateSparkMaterial(urpParticleShader, _texSparkCyan ?? _proceduralSparkTex, muzzleSparkCol, "Mat_LaserMuzzleSparks");
            }
            if (_impactSparkMat == null && urpParticleShader != null)
            {
                Color impactSparkCol = Color.Lerp(StyleCritTint, StylePrimaryTint, 0.32f) * 3.6f;
                impactSparkCol.a = 1f;
                _impactSparkMat = CreateSparkMaterial(urpParticleShader, _texSparkAmber ?? _proceduralSparkTex, impactSparkCol, "Mat_LaserImpactSparks");
            }
        }

        private static Material CreateSparkMaterial(Shader sh, Texture2D tex, Color hdrColor, string matName)
        {
            var mat = new Material(sh) { name = matName };
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrColor);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent + 28;
            return mat;
        }

        private void ApplyActiveStyleToMaterialsAndRigs()
        {
            var style = ActiveStyle;
            Color coreTint = StyleCoreTint;
            Color primaryTint = StylePrimaryTint;
            Color secondaryTint = StyleSecondaryTint;
            Color arcTint = StyleArcTint;
            Color critTint = StyleCritTint;

            float coreInt = style.CoreIntensity > 0.01f ? style.CoreIntensity : 7.0f;
            float primInt = style.PrimaryIntensity > 0.01f ? style.PrimaryIntensity : 3.9f;
            float secInt = style.SecondaryIntensity > 0.01f ? style.SecondaryIntensity : 2.3f;

            Color coreHdr = coreTint * coreInt;
            Color primaryHdr = primaryTint * primInt;
            Color secondaryHdr = secondaryTint * secInt;
            Color critCoreHdr = Color.Lerp(critTint, Color.white, 0.45f) * Mathf.Max(5.8f, coreInt);
            Color critGlowHdr = critTint * Mathf.Max(3.6f, primInt);
            Color critOuterHdr = Color.Lerp(critTint, secondaryTint, 0.30f) * Mathf.Max(2.0f, secInt);

            ApplyBeamPalette(_coreMat, coreHdr, primaryHdr, secondaryHdr, critCoreHdr, critGlowHdr, critOuterHdr);
            ApplyBeamPalette(_sheathMat, coreHdr * 0.88f, primaryHdr, secondaryHdr, critCoreHdr * 0.88f, critGlowHdr, critOuterHdr);
            ApplyBeamPalette(
                _arcMatA,
                Color.Lerp(coreTint, arcTint, 0.30f) * (coreInt * 0.90f),
                arcTint * primInt,
                secondaryHdr,
                critCoreHdr,
                critGlowHdr,
                critOuterHdr);
            ApplyBeamPalette(
                _arcMatB,
                Color.Lerp(coreTint, secondaryTint, 0.25f) * (coreInt * 0.85f),
                Color.Lerp(arcTint, secondaryTint, 0.45f) * (primInt * 0.95f),
                secondaryHdr,
                critCoreHdr,
                critGlowHdr,
                critOuterHdr);
            ApplyBeamPalette(
                _bridgeMat,
                Color.Lerp(coreTint, arcTint, 0.35f) * (coreInt * 0.92f),
                arcTint * primInt,
                secondaryHdr,
                critCoreHdr,
                critGlowHdr,
                critOuterHdr);

            if (_muzzleSparkMat != null)
            {
                Color mSpark = Color.Lerp(primaryTint, Color.white, 0.28f) * 3.4f;
                mSpark.a = 1f;
                if (_muzzleSparkMat.HasProperty("_BaseColor")) _muzzleSparkMat.SetColor("_BaseColor", mSpark);
                if (_muzzleSparkMat.HasProperty("_Color")) _muzzleSparkMat.SetColor("_Color", mSpark);
            }
            if (_impactSparkMat != null)
            {
                Color iSpark = Color.Lerp(critTint, primaryTint, 0.32f) * 3.6f;
                iSpark.a = 1f;
                if (_impactSparkMat.HasProperty("_BaseColor")) _impactSparkMat.SetColor("_BaseColor", iSpark);
                if (_impactSparkMat.HasProperty("_Color")) _impactSparkMat.SetColor("_Color", iSpark);
            }

            ApplyStyleToRig(_leftRig, coreTint, primaryTint, secondaryTint, critTint);
            ApplyStyleToRig(_rightRig, coreTint, primaryTint, secondaryTint, critTint);

            if (_bridgeArcLine != null)
            {
                if (style.BridgeArcWidth <= 0.01f)
                    _bridgeArcLine.enabled = false;
                else
                    _bridgeArcLine.widthMultiplier = style.BridgeArcWidth;
            }
            if (_apexLight != null)
                _apexLight.color = ActivePrimaryTint;
            ApplySparksStyle(_apexSparks, coreTint, primaryTint, secondaryTint, critTint, isImpact: true);

            ApplyBeamShaderRuntimeParams(critBlend: _isCritSurge ? 1f : 0f, chargePulse: 0f);
        }

        private static void ApplyBeamPalette(
            Material mat,
            Color coreHdr,
            Color glowHdr,
            Color outerHdr,
            Color critCoreHdr,
            Color critGlowHdr,
            Color critOuterHdr)
        {
            if (mat == null) return;
            coreHdr.a = 1f;
            glowHdr.a = 1f;
            outerHdr.a = 1f;
            critCoreHdr.a = 1f;
            critGlowHdr.a = 1f;
            critOuterHdr.a = 1f;

            if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", coreHdr);
            if (mat.HasProperty("_GlowColor")) mat.SetColor("_GlowColor", glowHdr);
            if (mat.HasProperty("_OuterColor")) mat.SetColor("_OuterColor", outerHdr);
            if (mat.HasProperty("_CritCoreColor")) mat.SetColor("_CritCoreColor", critCoreHdr);
            if (mat.HasProperty("_CritGlowColor")) mat.SetColor("_CritGlowColor", critGlowHdr);
            if (mat.HasProperty("_CritOuterColor")) mat.SetColor("_CritOuterColor", critOuterHdr);
        }

        private void ApplyStyleToRig(BarrelRig rig, Color coreTint, Color primaryTint, Color secondaryTint, Color critTint)
        {
            if (rig == null) return;
            if (rig.CoreBeam != null) rig.CoreBeam.widthMultiplier = coreBaseWidth;
            if (rig.PlasmaSheath != null) rig.PlasmaSheath.widthMultiplier = sheathBaseWidth;
            if (rig.ArcA != null) rig.ArcA.widthMultiplier = arcBaseWidth;
            if (rig.ArcB != null) rig.ArcB.widthMultiplier = arcBaseWidth * 0.85f;
            if (rig.MuzzleLight != null) rig.MuzzleLight.color = ActivePrimaryTint;
            if (rig.ImpactLight != null) rig.ImpactLight.color = ActivePrimaryTint;
            ApplySparksStyle(rig.MuzzleSparks, coreTint, primaryTint, secondaryTint, critTint, isImpact: false);
            ApplySparksStyle(rig.ImpactSparks, coreTint, primaryTint, secondaryTint, critTint, isImpact: true);
        }

        private static void ApplySparksStyle(
            ParticleSystem ps,
            Color coreTint,
            Color primaryTint,
            Color secondaryTint,
            Color critTint,
            bool isImpact)
        {
            if (ps == null) return;
            var main = ps.main;
            main.startColor = isImpact
                ? new ParticleSystem.MinMaxGradient(Color.Lerp(coreTint, Color.white, 0.25f), critTint)
                : new ParticleSystem.MinMaxGradient(Color.Lerp(coreTint, Color.white, 0.20f), primaryTint);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                isImpact
                    ? new[]
                    {
                        new GradientColorKey(Color.Lerp(coreTint, Color.white, 0.35f), 0f),
                        new GradientColorKey(critTint, 0.38f),
                        new GradientColorKey(primaryTint, 1f)
                    }
                    : new[]
                    {
                        new GradientColorKey(Color.Lerp(coreTint, Color.white, 0.25f), 0f),
                        new GradientColorKey(primaryTint, 0.44f),
                        new GradientColorKey(secondaryTint, 1f)
                    },
                new[]
                {
                    new GradientAlphaKey(1.0f, 0f),
                    new GradientAlphaKey(0.88f, 0.55f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            col.color = grad;
        }

        private void SyncBeamMaterialsMissTipFade(float missTipFade)
        {
            Material[] mats = { _coreMat, _sheathMat, _arcMatA, _arcMatB };
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m != null && m.HasProperty(MissTipFadePropId))
                    m.SetFloat(MissTipFadePropId, missTipFade);
            }
        }

        private void ApplyBeamShaderRuntimeParams(float critBlend, float chargePulse)
        {
            var style = ActiveStyle;
            float patternVal = (float)(int)style.Pattern;
            float segFreq = Mathf.Max(0f, style.SegmentFreq);
            float helixFreq = Mathf.Max(0f, style.HelixFreq);
            float pulseSpeed = style.PulseSpeed > 0.01f ? style.PulseSpeed : 4.8f;
            float sharpness = style.BeamSharpness > 0.1f ? style.BeamSharpness : 16f;
            float turbulence = Mathf.Clamp(style.Turbulence, 0f, 0.50f);
            float scrollSpeed = Mathf.Abs(style.NoiseScrollSpeed) > 0.01f ? style.NoiseScrollSpeed : 48f;
            float internalArc = Mathf.Clamp(style.InternalArcStrength, 0f, 5.0f);

            Material[] mats = { _coreMat, _sheathMat, _arcMatA, _arcMatB, _bridgeMat };
            float[] scrollScale = { 1.0f, 0.75f, 0.90f, 0.95f, 0.85f };
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                if (m.HasProperty("_CritBlend")) m.SetFloat("_CritBlend", critBlend);
                if (m.HasProperty("_ChargePulse")) m.SetFloat("_ChargePulse", chargePulse);
                if (m.HasProperty("_BeamPattern")) m.SetFloat("_BeamPattern", patternVal);
                if (m.HasProperty("_SegmentFreq")) m.SetFloat("_SegmentFreq", segFreq);
                if (m.HasProperty("_HelixFreq")) m.SetFloat("_HelixFreq", helixFreq);
                if (m.HasProperty("_PulseSpeed")) m.SetFloat("_PulseSpeed", pulseSpeed);
                if (m.HasProperty("_CoreSharpness")) m.SetFloat("_CoreSharpness", sharpness);
                if (m.HasProperty("_Sharpness")) m.SetFloat("_Sharpness", sharpness);
                if (m.HasProperty("_Turbulence")) m.SetFloat("_Turbulence", turbulence);
                if (m.HasProperty("_ScrollSpeed")) m.SetFloat("_ScrollSpeed", scrollSpeed * scrollScale[i]);
                if (m.HasProperty("_NoiseScrollSpeed")) m.SetFloat("_NoiseScrollSpeed", scrollSpeed * scrollScale[i]);
                if (m.HasProperty("_InternalArcIntensity")) m.SetFloat("_InternalArcIntensity", internalArc);
                if (m.HasProperty("_InternalArcStrength")) m.SetFloat("_InternalArcStrength", internalArc);
            }
        }

        private static void SetLineAlpha(LineRenderer lr, float alpha)
        {
            if (lr == null) return;
            Color c = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            lr.startColor = c;
            lr.endColor = c;
        }

        private static void TriggerMuzzleBurst(BarrelRig rig, int count)
        {
            if (rig?.MuzzleSparks == null) return;
            if (!rig.MuzzleSparks.isPlaying) rig.MuzzleSparks.Play();
            rig.MuzzleSparks.Emit(count);
        }

        private static void TriggerCollapseArcPuff(BarrelRig rig)
        {
            if (rig?.MuzzleCollapseTf != null)
                rig.MuzzleCollapseTf.gameObject.SetActive(true);
        }

        private static void StopContinuousParticles(BarrelRig rig)
        {
            if (rig == null) return;
            if (rig.MuzzleSparks != null) rig.MuzzleSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (rig.ImpactSparks != null) rig.ImpactSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private static void HideMachRings(BarrelRig rig)
        {
            if (rig?.MachRingTfs == null) return;
            for (int i = 0; i < rig.MachRingTfs.Length; i++)
                if (rig.MachRingTfs[i] != null) rig.MachRingTfs[i].gameObject.SetActive(false);
        }

        private void EnableMuzzleChargeOnly(bool active)
        {
            SetSingleRigCharge(_leftRig, active);
            SetSingleRigCharge(_rightRig, active);
            if (!active)
            {
                if (_bridgeArcLine != null) _bridgeArcLine.enabled = false;
                if (_apexRoot != null) _apexRoot.SetActive(false);
                if (_apexLight != null) _apexLight.enabled = false;
                if (_apexSparks != null) _apexSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private static void SetSingleRigCharge(BarrelRig rig, bool active)
        {
            if (rig == null) return;
            if (rig.MuzzleLight != null) rig.MuzzleLight.enabled = active;
            if (rig.CoreBeam != null) rig.CoreBeam.enabled = false;
            if (rig.PlasmaSheath != null) rig.PlasmaSheath.enabled = false;
            if (rig.ArcA != null) rig.ArcA.enabled = false;
            if (rig.ArcB != null) rig.ArcB.enabled = false;
            if (rig.ImpactRoot != null) rig.ImpactRoot.SetActive(false);
            if (rig.ImpactLight != null) rig.ImpactLight.enabled = false;
            HideMachRings(rig);

            if (!active)
            {
                if (rig.MuzzleRingTf != null) rig.MuzzleRingTf.gameObject.SetActive(false);
                if (rig.MuzzleVortexTf != null) rig.MuzzleVortexTf.gameObject.SetActive(false);
                if (rig.MuzzlePlasmaOrbTf != null) rig.MuzzlePlasmaOrbTf.gameObject.SetActive(false);
                if (rig.MuzzleFlareTf != null) rig.MuzzleFlareTf.gameObject.SetActive(false);
                if (rig.MuzzleCollapseTf != null) rig.MuzzleCollapseTf.gameObject.SetActive(false);
                StopContinuousParticles(rig);
            }
            else if (rig.MuzzleSparks != null)
            {
                rig.MuzzleSparks.Play();
            }
        }

        private void SetBeamsEnabled(bool enabled)
        {
            SetSingleRigBeams(_leftRig, enabled);
            SetSingleRigBeams(_rightRig, enabled);
            if (!enabled)
            {
                if (_bridgeArcLine != null) _bridgeArcLine.enabled = false;
                if (_apexRoot != null) _apexRoot.SetActive(false);
                if (_apexLight != null) _apexLight.enabled = false;
                if (_apexSparks != null) _apexSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private static void SetSingleRigBeams(BarrelRig rig, bool enabled)
        {
            if (rig == null) return;
            if (rig.CoreBeam != null) rig.CoreBeam.enabled = enabled;
            if (rig.PlasmaSheath != null) rig.PlasmaSheath.enabled = enabled;
            if (rig.ArcA != null) rig.ArcA.enabled = enabled;
            if (rig.ArcB != null) rig.ArcB.enabled = enabled;
            if (!enabled)
            {
                HideMachRings(rig);
                if (rig.ImpactRoot != null) rig.ImpactRoot.SetActive(false);
                if (rig.ImpactLight != null) rig.ImpactLight.enabled = false;
            }
        }

        private void SetRigsActive(bool active)
        {
            EnableMuzzleChargeOnly(active);
            SetBeamsEnabled(active);
        }

        private static void DestroyBarrelRig(BarrelRig rig)
        {
            if (rig == null) return;
            SafeDestroyObj(rig.MuzzleRingMat);
            SafeDestroyObj(rig.MuzzleVortexMat);
            SafeDestroyObj(rig.MuzzlePlasmaOrbMat);
            SafeDestroyObj(rig.MuzzleFlareMat);
            SafeDestroyObj(rig.MuzzleCollapseMat);
            SafeDestroyObj(rig.ImpactShockwaveMat);
            SafeDestroyObj(rig.ImpactElectricMat);
            SafeDestroyObj(rig.ImpactAmberMat);
            if (rig.MachRingMats != null)
            {
                for (int i = 0; i < rig.MachRingMats.Length; i++)
                    SafeDestroyObj(rig.MachRingMats[i]);
            }
            if (rig.MachRingTfs != null)
            {
                for (int i = 0; i < rig.MachRingTfs.Length; i++)
                    if (rig.MachRingTfs[i] != null) SafeDestroyObj(rig.MachRingTfs[i].gameObject);
            }
            if (rig.ImpactRoot != null) SafeDestroyObj(rig.ImpactRoot);
            if (rig.Root != null) SafeDestroyObj(rig.Root);
        }

        private static void SafeDestroyObj(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
