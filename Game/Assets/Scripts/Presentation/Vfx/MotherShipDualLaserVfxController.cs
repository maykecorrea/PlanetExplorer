using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    public enum LaserBeamStage
    {
        Inactive = 0,
        MagneticCharge = 1,  // Estágio 1 (0.00s - 0.09s): Carga Magnética nos Bocais
        IgnitionSnap = 2,    // Estágio 2 (0.09s - 0.15s): Estalo de Ignição Sabre de Luz (overshoot 1.45x)
        PlasmaSustain = 3,   // Estágio 3 (0.15s - fim): Sustentação de Plasma + Raios 28 nós + Faíscas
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
    /// Controlador 3D AAA de Laser Dual Estilo Sabre de Luz + Raios Elétricos Internos (Unity 6 URP HDR FP16):
    /// - Substitui disparos estáticos por 4 camadas volumétricas sincronizadas por canhão (zero GC por frame):
    ///   1) Núcleo Sabre de Luz HDR (`CoreBeam` com `PD_CosmicLaserBeamHDR.shader` + `vfx_laser_beam_core_tile`)
    ///   2) Bainha de Plasma Turbulento (`PlasmaSheath` com `vfx_laser_beam_plasma_tile`)
    ///   3) 2 Filamentos Elétricos de 28 nós (`ArcA`/`ArcB` com `vfx_laser_electric_bolt_a/b`, hélice + jitter 36 Hz)
    ///   4) Conjunto completo de Boca & Impacto usando os 15 sprites reais em `Textures/VFX/Laser/`
    ///      (anel de carga, vórtice magnético, esfera de plasma, starburst de ignição, faíscas ciano/âmbar,
    ///       onda de choque, descarga elétrica e puff de colapso térmico + PointLights HDR).
    /// - Ciclo de 4 Estágios UX (`Carga Magnética -> Ignição 1.45x -> Sustentação -> Colapso Térmico`),
    ///   com modo Rajada (`FireLaserBurst`) e modo Contínuo enquanto segura o botão (`SetContinuousFire`).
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

        [Header("Referências da Nave-Mãe (6-DOF)")]
        [SerializeField] private Transform leftMuzzle;
        [SerializeField] private Transform rightMuzzle;
        [SerializeField] private Camera combatCamera;
        [SerializeField] private Material laserBeamHdrMaterial;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Alcance & Mira")]
        [SerializeField] private float maxRange = 420f;
        [Tooltip("Posição normalizada do retículo na tela (0.5, 0.58 combina com a câmera 3ª pessoa da nave)")]
        [SerializeField] private Vector2 reticleViewportPos = new Vector2(0.5f, 0.58f);

        [Header("Geometria Sabre de Luz & Raios")]
        [SerializeField] private float coreBaseWidth = 0.72f;
        [SerializeField] private float sheathBaseWidth = 1.38f;
        [SerializeField] private float arcBaseWidth = 0.22f;
        [SerializeField] private float arcRadius = 0.44f;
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
            public Light MuzzleLight;
            public ParticleSystem MuzzleSparks;

            // Sprites reais do pacote gráfico na boca do canhão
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

        // Resolvedores customizados para o combate espacial analítico 6-DOF (sem colliders Unity nas naves)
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
            EnsureInitialized();
        }

        public void SetCombatCamera(Camera cam)
        {
            if (cam != null) combatCamera = cam;
        }

        public void SetLockedTarget(Transform target) => _lockedTarget = target;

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

            _rigsInitialized = _leftRig != null || _rightRig != null;
            SetRigsActive(false);
        }

        /// <summary>
        /// Dispara a skill [1] LASER (10 EN) executando os 4 estágios completos (Carga -> Ignição 1.45x -> Sustentação -> Colapso).
        /// </summary>
        public void FireLaserBurst(float sustainOverride = -1f, bool isCrit = false)
        {
            EnsureInitialized();
            _isContinuousFiring = false;
            _isCritSurge = isCrit;
            _sustainTargetDuration = sustainOverride > 0f ? sustainOverride : defaultSustainDuration;
            _damagePulseAccum = 0f;
            _continuousEnergyAccum = 0f;

            // Se já estiver sustentando um disparo anterior, estende suavemente com novo estalo de ignição!
            if (_stage == LaserBeamStage.PlasmaSustain || _stage == LaserBeamStage.IgnitionSnap)
            {
                EnterStage(LaserBeamStage.IgnitionSnap);
                return;
            }

            EnterStage(LaserBeamStage.MagneticCharge);
        }

        /// <summary>
        /// Modo contínuo: enquanto o jogador segurar o botão de tiro, mantém o feixe sabre de luz sustentado
        /// (com rajadas periódicas de energia/dano) e entra suavemente no Estágio 4 (Colapso Térmico) ao soltar!
        /// </summary>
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
            SetRigsActive(false);
        }

        /// <summary>
        /// Avança a máquina de 4 estágios (chamado por Update em runtime ou diretamente em testes EditMode).
        /// </summary>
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

                if (_stageElapsed >= chargeDuration)
                    EnterStage(LaserBeamStage.IgnitionSnap);
                return;
            }

            if (_stage == LaserBeamStage.IgnitionSnap)
            {
                float p = igniteExtendDuration > 0.001f ? Mathf.Clamp01(_stageElapsed / igniteExtendDuration) : 1f;
                // Overshoot explosivo 1.45x simulando sabre de luz acendendo em hipervelocidade!
                float widthOvershoot = Mathf.Lerp(1.45f, 1.0f, p);
                _currentWidthMultiplier = widthOvershoot;
                _currentBeamAlpha = 1f;
                ApplyBeamShaderRuntimeParams(critBlend: _isCritSurge ? 1f : 0f, chargePulse: (1f - p) * 1.15f);

                Vector3 aimPoint = ResolveGlobalAimPoint();
                UpdateActiveBeam(_leftRig, aimPoint, reachProgress: p, widthMultiplier: widthOvershoot, alpha: 1f, isCollapse: false);
                UpdateActiveBeam(_rightRig, aimPoint, reachProgress: p, widthMultiplier: widthOvershoot, alpha: 1f, isCollapse: false);

                if (_stageElapsed >= igniteExtendDuration)
                {
                    EnterStage(LaserBeamStage.PlasmaSustain);
                    // Primeiro pulso de impacto logo na chegada do feixe no alvo!
                    EmitBeamDamagePulseNow();
                }
                return;
            }

            if (_stage == LaserBeamStage.PlasmaSustain)
            {
                float pulse = 1.0f + (Mathf.PerlinNoise(_simTime * 32f, 0.37f) - 0.5f) * 0.24f;
                _currentWidthMultiplier = pulse;
                _currentBeamAlpha = 1f;
                ApplyBeamShaderRuntimeParams(critBlend: _isCritSurge ? 1f : 0f, chargePulse: 0.12f * Mathf.Abs(Mathf.Sin(_simTime * 22f)));

                Vector3 aimPoint = ResolveGlobalAimPoint();
                UpdateActiveBeam(_leftRig, aimPoint, reachProgress: 1f, widthMultiplier: pulse, alpha: 1f, isCollapse: false);
                UpdateActiveBeam(_rightRig, aimPoint, reachProgress: 1f, widthMultiplier: pulse, alpha: 1f, isCollapse: false);

                // Pulsos periódicos de dano contínuo (e consumo de energia no modo contínuo)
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
                        // Rajada curta também dá um 2º tick de abrasão de plasma no meio da sustentação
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

                if (_stageElapsed >= collapseDuration)
                {
                    ForceStopImmediate();
                    OnStageChanged?.Invoke(LaserBeamStage.Inactive);
                }
            }
        }

        private void EnterStage(LaserBeamStage next)
        {
            _stage = next;
            _stageElapsed = 0f;

            switch (next)
            {
                case LaserBeamStage.MagneticCharge:
                    EnableMuzzleChargeOnly(true);
                    TriggerMuzzleBurst(_leftRig, 8);
                    TriggerMuzzleBurst(_rightRig, 8);
                    break;

                case LaserBeamStage.IgnitionSnap:
                    SetBeamsEnabled(true);
                    TriggerMuzzleBurst(_leftRig, 20);
                    TriggerMuzzleBurst(_rightRig, 20);
                    break;

                case LaserBeamStage.PlasmaSustain:
                    SetBeamsEnabled(true);
                    _damagePulseAccum = 0f;
                    break;

                case LaserBeamStage.ThermalCollapse:
                    StopContinuousParticles(_leftRig);
                    StopContinuousParticles(_rightRig);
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

            if (_lockedTarget != null)
                return _lockedTarget.position;

            if (combatCamera != null)
            {
                Ray camRay = combatCamera.ViewportPointToRay(new Vector3(reticleViewportPos.x, reticleViewportPos.y, 0f));
                if (Physics.Raycast(camRay, out RaycastHit camHit, maxRange, hitMask, QueryTriggerInteraction.Ignore))
                    return camHit.point;
                return camRay.GetPoint(maxRange);
            }

            return transform.position + transform.forward * maxRange;
        }

        private LaserBeamHitResult ResolveSingleBarrelHit(Vector3 origin, Vector3 dir, float maxDist)
        {
            float checkDist = Mathf.Min(maxDist, maxRange);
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

        private void UpdateChargeStage(BarrelRig rig, float progress)
        {
            if (rig == null || rig.Muzzle == null) return;
            rig.MuzzleLight.enabled = true;
            rig.MuzzleLight.intensity = Mathf.Lerp(0.8f, 6.8f, progress);
            rig.MuzzleLight.color = _isCritSurge ? new Color(1.00f, 0.78f, 0.28f) : new Color(0.24f, 0.88f, 1.00f);

            // Anel magnético + vórtice giram e concentram energia para o centro do canhão!
            float ringScale = Mathf.Lerp(2.15f, 0.72f, progress);
            float orbScale = Mathf.Lerp(0.22f, 1.15f, progress);
            float spin = _simTime * 540f;

            if (rig.MuzzleRingTf != null)
            {
                rig.MuzzleRingTf.gameObject.SetActive(true);
                rig.MuzzleRingTf.localScale = Vector3.one * ringScale;
                rig.MuzzleRingTf.localRotation = Quaternion.Euler(0f, 0f, spin);
                SetAdditiveQuadAlpha(rig.MuzzleRingMat, Mathf.Sin(progress * Mathf.PI * 0.85f), 2.4f);
            }
            if (rig.MuzzleVortexTf != null)
            {
                rig.MuzzleVortexTf.gameObject.SetActive(true);
                rig.MuzzleVortexTf.localScale = Vector3.one * (ringScale * 0.88f);
                rig.MuzzleVortexTf.localRotation = Quaternion.Euler(0f, 0f, -spin * 1.25f);
                SetAdditiveQuadAlpha(rig.MuzzleVortexMat, progress * 0.95f, 2.2f);
            }
            if (rig.MuzzlePlasmaOrbTf != null)
            {
                rig.MuzzlePlasmaOrbTf.gameObject.SetActive(true);
                rig.MuzzlePlasmaOrbTf.localScale = Vector3.one * orbScale;
                FaceCamera(rig.MuzzlePlasmaOrbTf);
                SetAdditiveQuadAlpha(rig.MuzzlePlasmaOrbMat, 0.45f + progress * 0.55f, 2.8f);
            }
            if (rig.MuzzleFlareTf != null)
                rig.MuzzleFlareTf.gameObject.SetActive(false);
            if (rig.MuzzleCollapseTf != null)
                rig.MuzzleCollapseTf.gameObject.SetActive(false);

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

            // Raycast individual por canhão (híbrido: alvos espaciais analíticos + Physics.Raycast)
            var hit = ResolveSingleBarrelHit(origin, dir, Mathf.Min(dist + 2.5f, maxRange));
            rig.LastHit = hit;
            Vector3 finalEnd = hit.DidHit ? hit.Point : desiredAimPoint;
            Vector3 currentEnd = Vector3.Lerp(origin, finalEnd, Mathf.Clamp01(reachProgress));

            // 1. Núcleo Sabre de Luz HDR
            rig.CoreBeam.widthMultiplier = coreBaseWidth * Mathf.Max(0.01f, widthMultiplier);
            rig.CoreBeam.SetPosition(0, origin);
            rig.CoreBeam.SetPosition(1, currentEnd);
            SetLineAlpha(rig.CoreBeam, alpha);

            // 2. Bainha Volumétrica de Plasma Turbulento
            if (rig.PlasmaSheath != null)
            {
                rig.PlasmaSheath.widthMultiplier = sheathBaseWidth * Mathf.Max(0.02f, widthMultiplier);
                rig.PlasmaSheath.SetPosition(0, origin);
                rig.PlasmaSheath.SetPosition(1, currentEnd);
                SetLineAlpha(rig.PlasmaSheath, alpha * 0.82f);
            }

            // 3. 2 Filamentos de Raios Elétricos Internos/Externos (28 nós)
            // No Estágio 4 (Colapso Térmico), o núcleo afina rápido enquanto os raios dão um estalo fragmentado final!
            float arcWidthFactor = isCollapse ? Mathf.Max(0.30f, (1f - collapseProgress) * 1.15f) : Mathf.Max(0.40f, widthMultiplier);
            float arcJitterBoost = isCollapse ? Mathf.Lerp(1.0f, 1.85f, collapseProgress) : 1.0f;
            float arcAlpha = isCollapse ? Mathf.Clamp01((1f - collapseProgress) * (0.65f + 0.55f * Mathf.Sin(_simTime * 85f))) : alpha;

            UpdateElectricArcLine(rig.ArcA, rig.ArcBufferA, origin, currentEnd, seedOffset: 1.7f, spinSign: 1f, arcWidthFactor, arcAlpha, arcJitterBoost);
            UpdateElectricArcLine(rig.ArcB, rig.ArcBufferB, origin, currentEnd, seedOffset: 9.3f, spinSign: -1f, arcWidthFactor * 0.85f, arcAlpha * 0.90f, arcJitterBoost);

            // 4. Boca do Canhão (Starburst Flare + Vórtice + Luz HDR + Puff de Colapso)
            rig.MuzzleLight.enabled = alpha > 0.02f;
            rig.MuzzleLight.intensity = 7.8f * alpha * Mathf.Clamp(widthMultiplier, 0.25f, 1.5f);
            rig.MuzzleLight.color = _isCritSurge ? new Color(1.00f, 0.80f, 0.30f) : new Color(0.24f, 0.90f, 1.00f);

            if (rig.MuzzleRingTf != null)
            {
                rig.MuzzleRingTf.gameObject.SetActive(!isCollapse);
                rig.MuzzleRingTf.localScale = Vector3.one * (1.05f * Mathf.Max(0.5f, widthMultiplier));
                rig.MuzzleRingTf.localRotation = Quaternion.Euler(0f, 0f, _simTime * 420f);
                SetAdditiveQuadAlpha(rig.MuzzleRingMat, alpha * 0.70f, 2.0f);
            }
            if (rig.MuzzleVortexTf != null)
            {
                rig.MuzzleVortexTf.gameObject.SetActive(!isCollapse);
                rig.MuzzleVortexTf.localScale = Vector3.one * (1.25f * Mathf.Max(0.5f, widthMultiplier));
                rig.MuzzleVortexTf.localRotation = Quaternion.Euler(0f, 0f, -_simTime * 560f);
                SetAdditiveQuadAlpha(rig.MuzzleVortexMat, alpha * 0.65f, 2.0f);
            }
            if (rig.MuzzlePlasmaOrbTf != null)
                rig.MuzzlePlasmaOrbTf.gameObject.SetActive(false);

            if (rig.MuzzleFlareTf != null)
            {
                rig.MuzzleFlareTf.gameObject.SetActive(!isCollapse && alpha > 0.05f);
                float flareScale = (1.65f + Mathf.Sin(_simTime * 45f) * 0.22f) * Mathf.Max(0.4f, widthMultiplier);
                rig.MuzzleFlareTf.localScale = Vector3.one * flareScale;
                FaceCamera(rig.MuzzleFlareTf, rollDeg: _simTime * 90f);
                SetAdditiveQuadAlpha(rig.MuzzleFlareMat, alpha, 3.2f);
            }

            if (rig.MuzzleCollapseTf != null)
            {
                rig.MuzzleCollapseTf.gameObject.SetActive(isCollapse);
                if (isCollapse)
                {
                    rig.MuzzleCollapseTf.localScale = Vector3.one * Mathf.Lerp(0.95f, 2.25f, collapseProgress);
                    FaceCamera(rig.MuzzleCollapseTf, rollDeg: collapseProgress * 120f);
                    SetAdditiveQuadAlpha(rig.MuzzleCollapseMat, (1f - collapseProgress) * 1.1f, 2.6f);
                }
            }

            // 5. Impacto 3 Camadas na Superfície Atingida (Onda de Choque + Descarga Elétrica + Faíscas Âmbar + Luz HDR)
            bool showImpact = hit.DidHit && reachProgress >= 0.96f && alpha > 0.18f && !isCollapse;
            if (rig.ImpactRoot != null)
            {
                rig.ImpactRoot.SetActive(showImpact);
                if (showImpact)
                {
                    Vector3 nrm = hit.Normal.sqrMagnitude > 0.001f ? hit.Normal.normalized : -dir;
                    rig.ImpactRoot.transform.SetPositionAndRotation(hit.Point + nrm * 0.12f, Quaternion.LookRotation(nrm));

                    float impPulse = 0.88f + Mathf.PerlinNoise(_simTime * 28f, 2.1f) * 0.34f;
                    if (rig.ImpactShockwaveTf != null)
                    {
                        rig.ImpactShockwaveTf.localScale = Vector3.one * (2.65f * impPulse * widthMultiplier);
                        rig.ImpactShockwaveTf.localRotation = Quaternion.Euler(0f, 0f, _simTime * 190f);
                        SetAdditiveQuadAlpha(rig.ImpactShockwaveMat, alpha * 0.92f, 2.5f);
                    }
                    if (rig.ImpactElectricTf != null)
                    {
                        rig.ImpactElectricTf.localScale = Vector3.one * (2.35f * impPulse);
                        FaceCamera(rig.ImpactElectricTf, rollDeg: Mathf.Floor(_simTime * 24f) * 47f);
                        SetAdditiveQuadAlpha(rig.ImpactElectricMat, alpha, 2.8f);
                    }
                    if (rig.ImpactAmberTf != null)
                    {
                        rig.ImpactAmberTf.localScale = Vector3.one * (2.10f * impPulse);
                        FaceCamera(rig.ImpactAmberTf, rollDeg: -_simTime * 140f);
                        SetAdditiveQuadAlpha(rig.ImpactAmberMat, alpha * 0.95f, 2.6f);
                    }
                    if (rig.ImpactLight != null)
                    {
                        rig.ImpactLight.enabled = true;
                        rig.ImpactLight.intensity = 6.8f * alpha * impPulse;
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

        private void UpdateElectricArcLine(
            LineRenderer arcLine,
            Vector3[] buffer,
            Vector3 start,
            Vector3 end,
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

            // Quantização rápida de tempo (36 Hz) dá o aspecto estalado real de arco voltaico
            float steppedTime = Mathf.Floor(_simTime * 36f) * 0.37f + seedOffset;
            int count = buffer.Length;
            float radiusScale = arcRadius * jitterBoost;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                Vector3 basePos = Vector3.Lerp(start, end, t);

                // Pontas rigorosamente presas no bocal (t=0) e no impacto (t=1), barriga livre no meio!
                float envelope = (i == 0 || i == count - 1) ? 0f : Mathf.Sin(t * Mathf.PI);
                float angle = (t * 14f * spinSign) - (_simTime * 22f * spinSign);

                float noiseR = (Mathf.PerlinNoise(t * 9.5f, steppedTime) - 0.5f) * 2.2f;
                float noiseU = (Mathf.PerlinNoise(steppedTime, t * 9.5f + 4.1f) - 0.5f) * 2.2f;

                Vector3 radialHelix = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * (radiusScale * 0.45f);
                Vector3 jaggedJitter = (right * noiseR + up * noiseU) * (radiusScale * 0.85f);

                buffer[i] = basePos + (radialHelix + jaggedJitter) * envelope;
            }

            arcLine.widthMultiplier = arcBaseWidth * Mathf.Max(0.20f, widthMult);
            arcLine.SetPositions(buffer);
            SetLineAlpha(arcLine, alpha);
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
                ArcBufferB = new Vector3[segs]
            };

            rig.CoreBeam = CreateBeamLine(root.transform, "CoreLightsaber", 2, coreBaseWidth, isCore: true, _coreMat);
            rig.PlasmaSheath = CreateBeamLine(root.transform, "PlasmaSheath", 2, sheathBaseWidth, isCore: true, _sheathMat);
            rig.ArcA = CreateBeamLine(root.transform, "ElectricArc_A", segs, arcBaseWidth, isCore: false, _arcMatA);
            rig.ArcB = CreateBeamLine(root.transform, "ElectricArc_B", segs, arcBaseWidth * 0.82f, isCore: false, _arcMatB);

            var lightGo = new GameObject("MuzzleHdrLight");
            lightGo.transform.SetParent(root.transform, false);
            rig.MuzzleLight = lightGo.AddComponent<Light>();
            rig.MuzzleLight.type = LightType.Point;
            rig.MuzzleLight.color = new Color(0.24f, 0.88f, 1.0f);
            rig.MuzzleLight.range = 9.5f;
            rig.MuzzleLight.intensity = 0f;
            rig.MuzzleLight.shadows = LightShadows.None;

            // Elementos gráficos reais de boca do canhão (Anel + Vórtice + Orbe + Starburst + Colapso)
            (rig.MuzzleRingTf, rig.MuzzleRingMat) = CreateAdditiveQuad(root.transform, "MuzzleChargeRing", _texMuzzleRing, new Color(0.32f, 0.94f, 1.0f), 0.08f);
            (rig.MuzzleVortexTf, rig.MuzzleVortexMat) = CreateAdditiveQuad(root.transform, "MuzzleChargeVortex", _texMuzzleVortex, new Color(0.28f, 0.92f, 1.0f), 0.14f);
            (rig.MuzzlePlasmaOrbTf, rig.MuzzlePlasmaOrbMat) = CreateAdditiveQuad(root.transform, "MuzzlePlasmaOrb", _texMuzzlePlasmaOrb, Color.white, 0.16f);
            (rig.MuzzleFlareTf, rig.MuzzleFlareMat) = CreateAdditiveQuad(root.transform, "MuzzleStarFlare", _texMuzzleFlare, Color.white, 0.22f);
            (rig.MuzzleCollapseTf, rig.MuzzleCollapseMat) = CreateAdditiveQuad(root.transform, "MuzzleCollapsePuff", _texCollapsePuff, new Color(0.55f, 0.96f, 1.0f), 0.18f);

            rig.MuzzleSparks = CreateSparksEmitter(root.transform, "MuzzleSparks", isImpact: false);

            // Conjunto de impacto (desacoplado do bocal no espaço mundial do pai)
            rig.ImpactRoot = new GameObject($"{rigName}_ImpactRig");
            rig.ImpactRoot.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
            (rig.ImpactShockwaveTf, rig.ImpactShockwaveMat) = CreateAdditiveQuad(rig.ImpactRoot.transform, "ImpactShockwave", _texImpactShockwave, Color.white, 0f);
            (rig.ImpactElectricTf, rig.ImpactElectricMat) = CreateAdditiveQuad(rig.ImpactRoot.transform, "ImpactElectricBurst", _texImpactElectric, Color.white, 0.04f);
            (rig.ImpactAmberTf, rig.ImpactAmberMat) = CreateAdditiveQuad(rig.ImpactRoot.transform, "ImpactAmberSparks", _texImpactAmber, Color.white, 0.08f);

            var impLightGo = new GameObject("ImpactHdrLight");
            impLightGo.transform.SetParent(rig.ImpactRoot.transform, false);
            rig.ImpactLight = impLightGo.AddComponent<Light>();
            rig.ImpactLight.type = LightType.Point;
            rig.ImpactLight.color = new Color(0.55f, 0.92f, 1.0f);
            rig.ImpactLight.range = 14f;
            rig.ImpactLight.intensity = 0f;
            rig.ImpactLight.shadows = LightShadows.None;

            rig.ImpactSparks = CreateSparksEmitter(rig.ImpactRoot.transform, $"{rigName}_ImpactSparks", isImpact: true);
            rig.ImpactRoot.SetActive(false);

            return rig;
        }

        private (Transform, Material) CreateAdditiveQuad(Transform parent, string objName, Texture2D tex, Color tint, float localZ)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = objName;
            SafeDestroyObj(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = new Vector3(0f, 0f, localZ);

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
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
            mat.renderQueue = (int)RenderQueue.Transparent + 26;

            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            quad.SetActive(false);
            return (quad.transform, mat);
        }

        private static void SetAdditiveQuadAlpha(Material mat, float alpha, float hdrBoost)
        {
            if (mat == null) return;
            float a = Mathf.Clamp01(alpha);
            Color hdr = new Color(hdrBoost * a, hdrBoost * a, hdrBoost * a, a);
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
                curve.AddKey(0.00f, 0.55f);
                curve.AddKey(0.04f, 1.00f);
                curve.AddKey(0.94f, 0.92f);
                curve.AddKey(1.00f, 0.35f);
            }
            else
            {
                curve.AddKey(0.00f, 0.32f);
                curve.AddKey(0.50f, 1.00f);
                curve.AddKey(1.00f, 0.25f);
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
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.09f, isImpact ? 0.30f : 0.20f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(isImpact ? 10f : 15f, isImpact ? 26f : 34f);
            main.startSize = new ParticleSystem.MinMaxCurve(isImpact ? 0.14f : 0.09f, isImpact ? 0.34f : 0.22f);
            main.maxParticles = 140;

            var emission = ps.emission;
            emission.rateOverTime = isImpact ? 78f : 48f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = isImpact ? 52f : 22f;
            shape.radius = 0.10f;

            // Mistura faíscas ciano-elétricas com fagulhas térmicas douradas/laranjas
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                isImpact
                    ? new[]
                    {
                        new GradientColorKey(new Color(1.00f, 0.96f, 0.80f), 0f),
                        new GradientColorKey(new Color(1.00f, 0.62f, 0.16f), 0.42f),
                        new GradientColorKey(new Color(0.20f, 0.85f, 1.00f), 1f)
                    }
                    : new[]
                    {
                        new GradientColorKey(new Color(0.78f, 0.98f, 1.00f), 0f),
                        new GradientColorKey(new Color(0.18f, 0.82f, 1.00f), 0.45f),
                        new GradientColorKey(new Color(1.00f, 0.56f, 0.16f), 1f)
                    },
                new[]
                {
                    new GradientAlphaKey(1.0f, 0f),
                    new GradientAlphaKey(0.85f, 0.6f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            col.color = grad;

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.lengthScale = 3.4f;
                pr.velocityScale = 0.08f;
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

            Shader beamShader = (laserBeamHdrMaterial != null ? laserBeamHdrMaterial.shader : null)
                             ?? Resources.Load<Shader>(BeamShaderResourcePath)
                             ?? Shader.Find("PlanetDiscover/VFX/CosmicLaserBeamHDR")
                             ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Sprites/Default");

            if (_coreMat == null && beamShader != null)
            {
                _coreMat = laserBeamHdrMaterial != null ? new Material(laserBeamHdrMaterial) : new Material(beamShader);
                _coreMat.name = "Mat_LaserCoreHDR";
                if (_texBeamCore != null && _coreMat.HasProperty("_MainTex")) _coreMat.SetTexture("_MainTex", _texBeamCore);
                if (_texBeamPlasma != null && _coreMat.HasProperty("_NoiseTex")) _coreMat.SetTexture("_NoiseTex", _texBeamPlasma);
                if (_coreMat.HasProperty("_BeamMode")) _coreMat.SetFloat("_BeamMode", 0f);
                if (_coreMat.HasProperty("_UseMainTex")) _coreMat.SetFloat("_UseMainTex", _texBeamCore != null ? 0.72f : 0f);
            }

            if (_sheathMat == null && beamShader != null)
            {
                _sheathMat = new Material(beamShader) { name = "Mat_LaserPlasmaSheathHDR" };
                if (_texBeamPlasma != null && _sheathMat.HasProperty("_NoiseTex")) _sheathMat.SetTexture("_NoiseTex", _texBeamPlasma);
                if (_texBeamArc != null && _sheathMat.HasProperty("_MainTex")) _sheathMat.SetTexture("_MainTex", _texBeamArc);
                if (_sheathMat.HasProperty("_BeamMode")) _sheathMat.SetFloat("_BeamMode", 1f);
                if (_sheathMat.HasProperty("_UseMainTex")) _sheathMat.SetFloat("_UseMainTex", _texBeamPlasma != null ? 0.85f : 0f);
                if (_sheathMat.HasProperty("_ScrollSpeed")) _sheathMat.SetFloat("_ScrollSpeed", 18f);
            }

            if (_arcMatA == null && beamShader != null)
            {
                _arcMatA = new Material(beamShader) { name = "Mat_LaserElectricArcA_HDR" };
                Texture2D boltA = _texBoltA ?? _texBeamArc;
                if (boltA != null && _arcMatA.HasProperty("_MainTex")) _arcMatA.SetTexture("_MainTex", boltA);
                if (_texBeamPlasma != null && _arcMatA.HasProperty("_NoiseTex")) _arcMatA.SetTexture("_NoiseTex", _texBeamPlasma);
                if (_arcMatA.HasProperty("_BeamMode")) _arcMatA.SetFloat("_BeamMode", 2f);
                if (_arcMatA.HasProperty("_UseMainTex")) _arcMatA.SetFloat("_UseMainTex", boltA != null ? 0.88f : 0f);
                if (_arcMatA.HasProperty("_ScrollSpeed")) _arcMatA.SetFloat("_ScrollSpeed", 22f);
            }

            if (_arcMatB == null && beamShader != null)
            {
                _arcMatB = new Material(beamShader) { name = "Mat_LaserElectricArcB_HDR" };
                Texture2D boltB = _texBoltB ?? _texBeamArc;
                if (boltB != null && _arcMatB.HasProperty("_MainTex")) _arcMatB.SetTexture("_MainTex", boltB);
                if (_texBeamPlasma != null && _arcMatB.HasProperty("_NoiseTex")) _arcMatB.SetTexture("_NoiseTex", _texBeamPlasma);
                if (_arcMatB.HasProperty("_BeamMode")) _arcMatB.SetFloat("_BeamMode", 2f);
                if (_arcMatB.HasProperty("_UseMainTex")) _arcMatB.SetFloat("_UseMainTex", boltB != null ? 0.88f : 0f);
                if (_arcMatB.HasProperty("_ScrollSpeed")) _arcMatB.SetFloat("_ScrollSpeed", -19f);
            }

            // Textura radial 64x64 em memória como fallback suave (zero quadrados brancos e zero rosa)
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

            Shader urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                    ?? Shader.Find("Sprites/Default")
                                    ?? beamShader;

            if (_muzzleSparkMat == null && urpParticleShader != null)
                _muzzleSparkMat = CreateSparkMaterial(urpParticleShader, _texSparkCyan ?? _proceduralSparkTex, new Color(2.6f, 3.4f, 4.2f, 1f), "Mat_LaserMuzzleSparks");
            if (_impactSparkMat == null && urpParticleShader != null)
                _impactSparkMat = CreateSparkMaterial(urpParticleShader, _texSparkAmber ?? _proceduralSparkTex, new Color(3.6f, 2.5f, 1.4f, 1f), "Mat_LaserImpactSparks");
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
            mat.renderQueue = (int)RenderQueue.Transparent + 28;
            return mat;
        }

        private void ApplyBeamShaderRuntimeParams(float critBlend, float chargePulse)
        {
            Material[] mats = { _coreMat, _sheathMat, _arcMatA, _arcMatB };
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                if (m.HasProperty("_CritBlend")) m.SetFloat("_CritBlend", critBlend);
                if (m.HasProperty("_ChargePulse")) m.SetFloat("_ChargePulse", chargePulse);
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
            if (rig == null) return;
            if (rig.MuzzleCollapseTf != null)
                rig.MuzzleCollapseTf.gameObject.SetActive(true);
        }

        private static void StopContinuousParticles(BarrelRig rig)
        {
            if (rig == null) return;
            if (rig.MuzzleSparks != null) rig.MuzzleSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (rig.ImpactSparks != null) rig.ImpactSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void EnableMuzzleChargeOnly(bool active)
        {
            SetSingleRigCharge(_leftRig, active);
            SetSingleRigCharge(_rightRig, active);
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
        }

        private static void SetSingleRigBeams(BarrelRig rig, bool enabled)
        {
            if (rig == null) return;
            if (rig.CoreBeam != null) rig.CoreBeam.enabled = enabled;
            if (rig.PlasmaSheath != null) rig.PlasmaSheath.enabled = enabled;
            if (rig.ArcA != null) rig.ArcA.enabled = enabled;
            if (rig.ArcB != null) rig.ArcB.enabled = enabled;
            if (!enabled && rig.ImpactRoot != null)
                rig.ImpactRoot.SetActive(false);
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
