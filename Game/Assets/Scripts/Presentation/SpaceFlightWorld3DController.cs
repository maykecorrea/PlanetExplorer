using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Mapa Cósmico 3D Jogável com Física Espacial Real (`SpaceFlightPhysicsWorld`):
    /// - Nave-Mãe (`mothership_droplet_flight.fbx`) pilotável em 6-DOF (Newtoniano Puro ou Assistido RCS)
    /// - Sol Central com iluminação dinâmica + 11 Planetas PBR 2K em órbitas Keplerianas reais
    /// - Cinturão de 84 Asteroides físicos com colisão elástica 3D
    /// - Poeira espacial de velocidade, rastro iônico, turbina dinâmica e câmera 3ª pessoa com FOV adaptativo.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController : MonoBehaviour
    {
        public const string TurboTimeDilationLensShaderResource = "Shaders/VFX/VFX_TurboTimeDilationLens";

        public SpaceFlightPhysicsWorld PhysicsWorld { get; private set; }
        public MothershipCombatState CombatState { get; } = new MothershipCombatState();
        public MothershipComputedStats CurrentStats { get; private set; }
        public bool IsActive { get; private set; }
        public float TurboVisualIntensity01 => _turboVisualIntensity;
        public bool HasTurboTimeDilationLensBuilt => _turboTimeLensGo != null && _turboTimeLensMat != null;
        public GameObject PlayerShipObject => _shipRoot;
        public MotherShipDualLaserVfxController DualLaserVfx => _dualLaserVfx;
        public bool IsDualLaserBeamActive => _dualLaserVfx != null && _dualLaserVfx.IsFiringOrActive;
        public int SpawnedPlanetCount => _planetRoots.Count;
        public int SpawnedAsteroidCount => _asteroidTransforms.Count;

        public event Action<string> OnToastMessage;
        public event Action<string> OnRequestLandOrConquerPlanet;
        public event Action OnRequestReturnToMotherShip;
        public void RequestReturnToMotherShip() => OnRequestReturnToMotherShip?.Invoke();

        public Camera FlightCamera => _flightCamera != null ? _flightCamera : Camera.main;

        private GameSession _session;
        private PixelArtGenerator _art;
        private const float SpaceCameraFarClip = 80000f;
        private Transform _deepStarsRoot;
        private Transform _worldRoot;
        private GameObject _shipRoot;
        private Transform _shipVisualPivot;
        private Transform _leftLaserMuzzle;
        private Transform _rightLaserMuzzle;
        private MotherShipDualLaserVfxController _dualLaserVfx;
        private GameObject _shipForceFieldDome;
        private Material _shipForceFieldMat;
        private float _shieldImpactFlashTimer;
        // Posições exatas (em espaço local de _shipVisualPivot após NormalizeImportedShipOrientation + FitAndCenterVisualModel(3.25f))
        // dos 4 bocais traseiros circulares reais de ship_cosmic_base.fbx (central superior, central inferior e naceles traseiras)
        // e dos 2 canhões frontais gêmeos (LeftMuzzle / RightMuzzle) para os feixes sabre de luz HDR!
        public static readonly Vector3 CenterMainNozzleOffset = new Vector3(0f, 0.50f, -3.14f);
        public static readonly Vector3 CenterLowerNozzleOffset = new Vector3(0f, -0.19f, -3.11f);
        public static readonly Vector3 PortRearNozzleOffset = new Vector3(-1.18f, -0.03f, -2.62f);
        public static readonly Vector3 StarboardRearNozzleOffset = new Vector3(1.18f, -0.03f, -2.62f);
        public static readonly Vector3 LeftLaserMuzzleOffset = new Vector3(-1.42f, -0.12f, 2.18f);
        public static readonly Vector3 RightLaserMuzzleOffset = new Vector3(1.42f, -0.12f, 2.18f);

        private TrailRenderer _shipTrail;
        private TrailRenderer _shipTrailLower;
        private TrailRenderer _shipTrailPort;
        private TrailRenderer _shipTrailStarboard;
        private Light _shipEngineLight;
        private GameObject _playerShipVisualGo;
        private string _builtPlayerShipId = "";
        private readonly List<Material> _playerShipRuntimeMats = new List<Material>();
        private readonly List<Material> _mothershipRuntimeMats = new List<Material>();
        private MotherShipThrusterVfxController _mothershipThrusters;
        private MotherShipThrusterVfxController _playerArkThrusters;
        private Light _mothershipEngineLight;
        private Color _mothershipEngineBaseColor = new Color(0.14f, 0.78f, 1.00f, 1f);
        private float _mothershipEngineBaseIntensity = 11.5f;
        private int _lastEngineDriveMode = 1;
        private int _lastEngineThrusterPips = 4;
        private float _lastEngineThermalLoad01 = 0.35f;
        private bool _lastEngineFuelDepleted;
        private ShipThrusterVfxRig _shipThruster;
        private ShipThrusterVfxRig _shipThrusterLower;
        private ShipThrusterVfxRig _shipThrusterPort;
        private ShipThrusterVfxRig _shipThrusterStarboard;
        private readonly List<ShipThrusterVfxRig> _customShipThrusters = new List<ShipThrusterVfxRig>(9);
        private readonly List<float> _customShipThrusterScales = new List<float>(9);
        private readonly List<TrailRenderer> _customShipTrails = new List<TrailRenderer>(9);
        private readonly List<float> _customShipTrailBaseWidths = new List<float>(9);
        private string _customThrusterShipId = "";
        private Color _customThrusterIdentityColor = new Color(0.08f, 0.88f, 1.00f, 1f);
        private Color _customThrusterCoreColor = new Color(0.26f, 0.90f, 1.00f, 1f);
        private Color _customThrusterWakeColor = new Color(0.18f, 0.30f, 1.00f, 1f);
        private Color _customThrusterLightColor = new Color(0.18f, 0.86f, 1.00f, 1f);
        private Vector3 _customEngineLightLocalPos = new Vector3(0f, 0.14f, -3.45f);
        private float _customEngineLightRangeScale = 1.0f;
        private ParticleSystem _spaceDustVfx;
        private ParticleSystem _spaceParallaxDustVfx;
        private ParticleSystem _warpStreakVfx;
        private ParticleSystem _regenNaniteVfx;
        private Transform _hullDamageRigRoot;
        private ParticleSystem _hullDamageSparksPs;
        private ParticleSystem _hullDamageSmokePs;
        private ParticleSystem _hullDamageFirePs;
        private Material _hullDamageSparkMat;
        private Material _hullDamageSmokeMat;
        private Material _hullDamageFireMat;
        private Material _planetTexCarrierMat;
        private Volume _spacePostVolume;
        private float _spaceImpactChromaPulse;
        private Cubemap _spaceStudioEnvCubemap;
        private float _thrusterBoostBlend;
        private float _turboVisualIntensity;
        private float _turboWakeRingCooldown;
        private GameObject _turboTimeLensGo;
        private Material _turboTimeLensMat;
        private Mesh _turboTimeLensMesh;
        private Transform _sunCorona;
        private Transform _spaceSkyDome;

        // Estado anterior de iluminação/céu para restaurar ao sair do Espaço 3D
        private bool _savedRenderEnv;
        private Material _prevSkybox;
        private bool _prevFog;
        private AmbientMode _prevAmbientMode;
        private Color _prevAmbientLight;
        private Color _prevAmbientSkyColor;
        private Color _prevAmbientEquatorColor;
        private Color _prevAmbientGroundColor;
        private float _prevAmbientIntensity = 1.0f;
        private DefaultReflectionMode _prevDefaultReflectionMode;
        private Texture _prevCustomReflectionTexture;
        private float _prevReflectionIntensity = 1.0f;
        private CameraClearFlags _prevCamClearFlags;
        private Color _prevCamBgColor;
        private float _prevCamFarClip;
        private float _prevCamNearClip = 0.3f;

        private bool _savedCamEnv;
        private float _prevCamFov = 60f;
        private bool _savedCamRequiresColorTex;
        private bool _prevCamRequiresColorTex;

        // Estado de combate espacial (BGM com histerese de saida 8s), loot direto na mochila e acordes SHIFT+1..6
        private SpaceFlightHudOverlay _hudOverlay;
        private float _nextHudOverlayLookupUnscaledTime;
        private float _lastSpaceLootPickupSfxUnscaledTime = -10f;
        private float _lastSpaceOverflowWarnUnscaledTime = -10f;
        private bool _subscribedSessionHooks;
        private float _shiftSkillChordSuppressTimer;
        private float _spaceCombatHysteresisTimer;
        private float _lastPlayerHullHpForCombat;
        private float _lastPlayerShieldHpForCombat;
        private bool _hasPrevVitalsForCombat;
        private bool _rawInSpaceCombat;
        private bool _rawInSpaceBossCombat;
        private const float SpaceCombatExitHysteresisSeconds = 8.0f;
        private const float SpaceLootPickupSfxCooldownSeconds = 0.75f;
        private const float SpaceOverflowWarnCooldownSeconds = 1.5f;
        private const float SpaceCameraMinNearClip = 0.8f;

        public bool IsInSpaceCombat => IsActive && !_isSpaceShipDead && (_rawInSpaceCombat || _spaceCombatHysteresisTimer > 0f);
        public bool IsInSpaceBossCombat => IsActive && !_isSpaceShipDead && _rawInSpaceBossCombat;

        public void BindHudOverlay(SpaceFlightHudOverlay hudOverlay) => _hudOverlay = hudOverlay;

        internal void NotifyPlayerReceivedSpaceCombatDamage()
        {
            if (!IsActive || _isSpaceShipDead) return;
            _spaceCombatHysteresisTimer = SpaceCombatExitHysteresisSeconds;
            _rawInSpaceCombat = true;
        }

        private readonly Dictionary<string, Transform> _planetRoots = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Transform> _planetSpinTargets = new Dictionary<string, Transform>();
        private readonly Dictionary<string, GameObject> _planetDockRings = new Dictionary<string, GameObject>();
        private readonly List<Transform> _asteroidTransforms = new List<Transform>();
        private readonly List<Material> _spaceWorldOwnedMats = new List<Material>(96);
        private Transform _spaceKeyLightTransform;
        private Transform _spaceRimLightTransform;
        private readonly List<(Transform tr, Vector3 axis, float degPerSec)> _ambientPropRotators = new List<(Transform, Vector3, float)>();

        private Material _litTemplate;
        private bool _ownsLitTemplate;
        private Material _transparentTemplate;
        private Material _lineMat;
        private Material _orbitLineMat;
        private Material _additiveTrailMat;
        private Shader _realisticPlanetShader;
        private Shader _atmosphereShader;
        private Texture2D _cloudsTex;
        private static readonly int SunWorldPosShaderId = Shader.PropertyToID("_SunWorldPos");

        private Camera _flightCamera;
        private Vector3 _cameraVel;
        private float _cameraShakeTimer;
        private float _cameraShakePower;
        private float _visualBankAngle;
        private bool _built;
        private bool _heavyAssetsLoaded;

        // Isola o Mapa Espacial 3D gigante (+1500% = 16×) muito acima do terreno planetário (Y = 0) para zero conflito visual
        private static readonly Vector3 SpaceOriginOffset = new Vector3(0f, 8000f, 0f);

        private void EnsureHeavyAssetsLoaded()
        {
            if (_heavyAssetsLoaded) return;
            _heavyAssetsLoaded = true;

            if (_litTemplate == null)
            {
                _litTemplate = Resources.Load<Material>("HD2D_PBRNormalTemplate")
                            ?? Resources.Load<Material>("HD2D_LitTemplate");
                if (_litTemplate == null)
                {
                    var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    _litTemplate = new Material(sh);
                    _ownsLitTemplate = true;
                }
            }
            if (_transparentTemplate == null)
                _transparentTemplate = Resources.Load<Material>("HD2D_TransparentTemplate") ?? _litTemplate;

            if (_lineMat == null)
                _lineMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            if (_orbitLineMat == null)
                _orbitLineMat = CreateOrbitRibbonMaterial();
            if (_additiveTrailMat == null)
                _additiveTrailMat = CreateAdditiveTrailMaterial();
            if (_realisticPlanetShader == null)
                _realisticPlanetShader = Resources.Load<Shader>("Shaders/Environment/PD_RealisticPlanet")
                                      ?? Shader.Find("PlanetDiscover/Environment/RealisticPlanet");
            if (_atmosphereShader == null)
                _atmosphereShader = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                                 ?? Shader.Find("PlanetDiscover/Environment/PlanetAtmosphere");
            if (_cloudsTex == null)
                _cloudsTex = Resources.Load<Texture2D>("Textures/Planets/planet_clouds_realistic");
        }

        public void Initialize(GameSession session, PixelArtGenerator art, bool deferHeavyAssets = false)
        {
            _session = session;
            _art = art;

            if (!deferHeavyAssets)
                EnsureHeavyAssetsLoaded();

            PhysicsWorld = new SpaceFlightPhysicsWorld(session?.Galaxy, 7742);
            PhysicsWorld.OnEnteredDockingOrbit += body =>
            {
                if (string.Equals(body.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase))
                {
                    long pendingXp = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                        ? PlanetDiscover.Core.Combat.SessionUnconsolidatedXpRules.GetUnconsolidatedXp(_session.PlayerSquad[0])
                        : 0L;
                    OnToastMessage?.Invoke(pendingXp > 0L
                        ? TLocal(
                            $"Nave-Mãe Planetária (Base Central) alcançada! Pressione [F] para retornar e consolidar +{pendingXp:N0} XP (Checkpoint)!",
                            $"Planetary Mothership (Central Base) reached! Press [F] to dock & consolidate +{pendingXp:N0} XP (Checkpoint)!")
                        : TLocal(
                            "Nave-Mãe Planetária (Base Central) alcançada! Pressione [F] para retornar e salvar Checkpoint.",
                            "Planetary Mothership (Central Base) reached! Press [F] to dock & save Checkpoint."));
                    return;
                }
                OnToastMessage?.Invoke(TLocal(
                    $"Órbita de {body.Name} alcançada! Pressione [F] para descer/conquistar ou [O] para sincronizar órbita.",
                    $"Orbit of {body.Name} reached! Press [F] to land/conquer or [O] to sync orbit."));
            };
            PhysicsWorld.OnCollisionImpact += impulse =>
            {
                _cameraShakeTimer = 0.28f;
                _cameraShakePower = Mathf.Clamp(impulse * 0.045f, 0.12f, 0.95f);
                NotifyShieldImpactPulse(0.65f, heavyImpact: true);
                OnToastMessage?.Invoke(TLocal(
                    $"Escudo Repulsor ativado! Impacto físico: {impulse:0.0} m/s",
                    $"Repulsor Shield triggered! Physical impact: {impulse:0.0} m/s"));
            };
            PhysicsWorld.OnCometCollision += HandleCometCollision;
            PhysicsWorld.OnBlackHoleHorizonCrush += HandleBlackHoleHorizonCrush;
            PhysicsWorld.OnWarpMaterializedInsidePlanet += HandleWarpMaterializedInsidePlanet;
            PhysicsWorld.OnWarpArrived += body =>
            {
                HandleAutopilotWarpArrivedDeferred(body);
                TriggerWormholeExitBurst();
                CombatState.SetSkillPhase(MothershipSkillId.QuantumWarp, 6, 2.8f);
                if (_shipRoot != null)
                {
                    SpawnSpaceShockwaveRing(_shipRoot.transform.position + _shipRoot.transform.forward * 4f,
                        _shipRoot.transform.rotation, new Color(0.28f, 0.96f, 1.00f), 1.6f, 18.5f, 0.55f);
                    SpawnSpaceShockwaveRing(_shipRoot.transform.position,
                        _shipRoot.transform.rotation, new Color(1.00f, 0.80f, 0.28f), 1.2f, 14.0f, 0.42f);
                }
                _cameraShakeTimer = 0.30f;
                _cameraShakePower = 0.34f;
                CombatState.SetSkillPhase(MothershipSkillId.QuantumWarp, 7, 2.4f);
                OnToastMessage?.Invoke(TLocal(
                    $"Saída do Buraco de Minhoca concluída — Órbita estável em {body.Name}!",
                    $"Wormhole exit complete — stable orbit at {body.Name}!"));
            };
            PhysicsWorld.OnWarpFuelDepleted += () =>
            {
                if (_isSpaceShipDead || CombatState.IsHullBreached) return;
                TriggerWormholeExitBurst();
                CombatState.SetSkillPhase(MothershipSkillId.QuantumWarp, 7, 2.4f);
                _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.42f);
                _cameraShakePower = Mathf.Max(_cameraShakePower, 0.38f);
                OnToastMessage?.Invoke(TLocal(
                    "COMBUSTÍVEL DE DOBRA ESGOTADO! Buraco de Minhoca colapsou — coletores quânticos recarregando...",
                    "WARP FUEL DEPLETED! Wormhole collapsed — quantum collectors recharging..."));
            };

            if (Application.isPlaying)
                PlanetDiscover.Presentation.UI.CosmicMapPathMinigameOverlay.EnsureAttached(session, this);
        }

        private void SubscribeSessionHooks()
        {
            if (_session == null || _subscribedSessionHooks) return;
            _session.OnStateChanged += HandleSpaceSessionStateChanged;
            _session.OnInventoryOverloaded += HandleSpaceInventoryOverloaded;
            _subscribedSessionHooks = true;
        }

        private void UnsubscribeSessionHooks()
        {
            if (_session == null || !_subscribedSessionHooks) return;
            _session.OnStateChanged -= HandleSpaceSessionStateChanged;
            _session.OnInventoryOverloaded -= HandleSpaceInventoryOverloaded;
            _subscribedSessionHooks = false;
        }

        private void HandleSpaceSessionStateChanged()
        {
            if (!IsActive || _shipVisualPivot == null || _session == null) return;
            var active = _session.GetActivePilotShip();
            string desiredId = active != null && !string.IsNullOrWhiteSpace(active.ShipId)
                ? active.ShipId
                : PlayableShipCatalog.DefaultShipId;
            if (!string.Equals(_builtPlayerShipId, desiredId, StringComparison.OrdinalIgnoreCase))
            {
                EnsureActivePlayerShipVisualSynced();
                EnsureUniqueSkillsSyncedToActiveShip();
                SyncMothershipStatsToPhysics(refillVitals: false);
            }
        }

        private void HandleSpaceInventoryOverloaded(InventoryRejectReason reason, string message, GameLanguage lang)
        {
            if (!IsActive) return;
            float now = Application.isPlaying ? Time.unscaledTime : _lastSpaceOverflowWarnUnscaledTime + SpaceOverflowWarnCooldownSeconds + 0.1f;
            if (now - _lastSpaceOverflowWarnUnscaledTime < SpaceOverflowWarnCooldownSeconds) return;
            _lastSpaceOverflowWarnUnscaledTime = now;
            string text = !string.IsNullOrWhiteSpace(message)
                ? message
                : SpaceLootLocalizationCatalog.FormatOverflowWarning(lang, 1);
            OnToastMessage?.Invoke(text);
        }

        public void SetActive(bool active, string spawnNearPlanetId = null, bool deferStoryActUntilLaunchVideoFinished = false)
        {
            if (active && !_built)
                BuildSpaceWorld3D();

            IsActive = active;
            if (!active)
            {
                CancelAutopilot(silent: true);
                StarMapWantsCursor = false;
                ClearShipCollisionState();
                ResetSpaceCombatBgmState();
            }
            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(active);

            if (active)
            {
                SubscribeSessionHooks();
                if (!_savedRenderEnv)
                {
                    _prevSkybox = RenderSettings.skybox;
                    _prevFog = RenderSettings.fog;
                    _prevAmbientMode = RenderSettings.ambientMode;
                    _prevAmbientLight = RenderSettings.ambientLight;
                    _prevAmbientSkyColor = RenderSettings.ambientSkyColor;
                    _prevAmbientEquatorColor = RenderSettings.ambientEquatorColor;
                    _prevAmbientGroundColor = RenderSettings.ambientGroundColor;
                    _prevAmbientIntensity = RenderSettings.ambientIntensity;
                    _prevDefaultReflectionMode = RenderSettings.defaultReflectionMode;
                    _prevCustomReflectionTexture = RenderSettings.customReflectionTexture;
                    _prevReflectionIntensity = RenderSettings.reflectionIntensity;
                    _savedRenderEnv = true;
                }

                // Espaço profundo ultra-realista: desliga fog/skybox padrão, usa Trilight escuro + cubemap HDR procedural!
                RenderSettings.skybox = null;
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.04f, 0.06f, 0.11f, 1f);
                RenderSettings.ambientEquatorColor = new Color(0.03f, 0.04f, 0.07f, 1f);
                RenderSettings.ambientGroundColor = new Color(0.015f, 0.018f, 0.03f, 1f);
                RenderSettings.ambientIntensity = 1.0f;
                RenderSettings.reflectionIntensity = 0.78f;
                var envCube = BuildOrGetSpaceStudioEnvironmentCubemap();
                if (envCube != null)
                {
                    RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                    RenderSettings.customReflectionTexture = envCube;
                }

                EnsureFlightCameraBound(Camera.main);

                _spawnGraceTimer = 6.0f;
                _shieldVisualState = default;
                _shieldImpactFlashTimer = 0f;
                _spaceImpactChromaPulse = 0f;
                _shiftSkillChordSuppressTimer = 0f;
                ResetSpaceCombatBgmState();
                _spaceDeathModal?.Close();
                UIInputBlocker.SetModalOpen(UI.SpaceDeathModalOverlay.InputGateOwner, false);
                _isSpaceShipDead = false;
                _spaceDeathModalShown = false;
                _spaceDeathSequenceTimer = 0f;
                ForceRestorePlayerShipVisualAfterRespawn();
                if (_session != null)
                    _session.LiveSpaceFlightPoseSync = SyncLiveSpaceFlightPoseToSession;
                EnsureActivePlayerShipVisualSynced();
                EnsureUniqueSkillsSyncedToActiveShip();
                SyncSecretPlanetAetherSpawnState();

                var pendingSpace = _session?.ConsumePendingSpaceFlightState();
                var savedToReapply = pendingSpace;
                if (pendingSpace != null)
                {
                    RestoreShipFromSpaceSnapshot(pendingSpace, isRewind: false);
                }
                else
                {
                    SyncMothershipStatsToPhysics(refillVitals: true);

                    if (!string.IsNullOrWhiteSpace(spawnNearPlanetId))
                        PhysicsWorld.SpawnShipNearPlanet(spawnNearPlanetId);
                    else if (_session?.ActivePlanet != null)
                        PhysicsWorld.SpawnShipNearPlanet(_session.ActivePlanet.PlanetId);
                }

                SyncAllVisuals(0f);
                SnapCameraBehindShip();
                RelocateSectorRoamersAroundShip(reviveDead: true);
                RefreshConquestRings();

                GameSettingsManager.EnsureLoaded();
                bool willShowFirstFlightTutorial = Application.isPlaying && !GameSettingsManager.HasSeenSpaceFlightTutorial;

                // Embarca a Frota de Batalha montada no Hangar ou inicia o Ato do Modo História Cósmico selecionado.
                // Ato II só inicia automaticamente quando PendingCosmicStoryActId for definido explicitamente.
                string pendingStoryAct = _session != null ? _session.PendingCosmicStoryActId : "";
                if (string.IsNullOrWhiteSpace(pendingStoryAct) && _session?.Journey != null && _session.Journey.IsCosmicAct01Pending)
                {
                    pendingStoryAct = CosmicStoryCampaignCatalog.Act1Id;
                }
                if (!string.IsNullOrWhiteSpace(pendingStoryAct))
                {
                    bool isAct1 = string.Equals(pendingStoryAct, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase);
                    if (isAct1 && willShowFirstFlightTutorial)
                    {
                        if (_session != null) _session.PendingCosmicStoryActId = "";
                        _deferredStoryActAfterLaunchVideo = null;
                        IsCosmicStoryBattleActive = false;
                        ActiveCosmicStoryAct = null;
                        QueueAct1AfterTutorial();
                    }
                    else if (deferStoryActUntilLaunchVideoFinished)
                    {
                        if (_session != null) _session.PendingCosmicStoryActId = "";
                        _deferredStoryActAfterLaunchVideo = pendingStoryAct;
                        IsCosmicStoryBattleActive = false;
                        ActiveCosmicStoryAct = null;
                    }
                    else
                    {
                        _deferredStoryActAfterLaunchVideo = null;
                        bool startedStoryAct = StartCosmicStoryAct(pendingStoryAct);
                        if (startedStoryAct && _session != null)
                            _session.PendingCosmicStoryActId = "";
                        bool isAct1IntroPending = isAct1 && (_session?.Journey?.IsCosmicAct01Pending == true);
                        if (startedStoryAct && savedToReapply != null && !isAct1IntroPending)
                        {
                            // Preserva pose e vitais do save recarregado para Atos II+ e saves pós-intro do Ato I,
                            // sem sobrescrever o posicionamento da introdução quando o Ato I ainda está pendente.
                            RestoreShipFromSpaceSnapshot(savedToReapply, isRewind: false);
                            SyncAllVisuals(0f);
                            SnapCameraBehindShip();
                        }
                    }
                }
                else
                {
                    _deferredStoryActAfterLaunchVideo = null;
                    IsCosmicStoryBattleActive = false;
                    ActiveCosmicStoryAct = null;
                    BuildOrbitalFleetBattleSquadrons();
                }

                // Não sobrescreve o slot da campanha em resume load (savedToReapply != null) nem antes
                // do vídeo de saída / tutorial / introdução do Ato I concluírem.
                bool act1LaunchStillPending = _pendingAct1AfterTutorial
                    || IsCosmicAct1IntroPaused
                    || IsAct1CutscenePlaying
                    || (_session?.Journey?.IsCosmicAct01Pending == true && !_session.Journey.CosmicAct01Completed);
                if (!deferStoryActUntilLaunchVideoFinished && savedToReapply == null && !act1LaunchStillPending)
                    _session?.TryAutoSaveOnFirstSpaceEntry(out _);

                _pointerClickLatchedInFreeCursor = false;
                _suppressMouseFireUntilRelease = false;
                _allowMouseWeaponFire = true;
                ApplyJetFlightCursorLock(wantLocked: !IsCosmicAct1IntroPaused && !IsAct1CutscenePlaying && !willShowFirstFlightTutorial && !deferStoryActUntilLaunchVideoFinished && !StarMapWantsCursor && !GameCursorTheme.IsUiPointerRequired);
            }
            else
            {
                UnsubscribeSessionHooks();
                if (_session != null && _session.LiveSpaceFlightPoseSync == SyncLiveSpaceFlightPoseToSession)
                    _session.LiveSpaceFlightPoseSync = null;
                _spaceDeathModal?.Close();
                UIInputBlocker.SetModalOpen(UI.SpaceDeathModalOverlay.InputGateOwner, false);
                _isSpaceShipDead = false;
                _spaceDeathModalShown = false;
                _spaceDeathSequenceTimer = 0f;
                _spaceImpactChromaPulse = 0f;
                _shiftSkillChordSuppressTimer = 0f;
                ResetMothershipDefenseState();
                if (IsInsideSecretPlanetSanctuary)
                    ExitSecretPlanetSanctuary();
                if (IsCosmicStoryBattleActive || ActiveCosmicMechanicState != null)
                {
                    AbortCosmicStoryBattle();
                    ClearCosmicActMechanics();
                }
                IsCosmicAct1IntroPaused = false;
                SetAct1CutscenePlaying(false);
                _pendingAct1AfterTutorial = false;
                _deferredStoryActAfterLaunchVideo = null;
                _act1WaitingForModal = false;
                _act1CameraSettleTimer = -1f;
                ReleaseAct1SettleInvulnerability();
                _act1IntroOverlay?.HideAll();
                CleanupWarpMaterializations();
                _pointerClickLatchedInFreeCursor = false;
                _suppressMouseFireUntilRelease = false;
                _allowMouseWeaponFire = true;
                ForceEndKillCamAndRestoreTimeScale();
                _dualLaserVfx?.ForceStopImmediate();
                StopMissileLockAudioAndReset();
                ClearAimTargetingState();
                ApplyJetFlightCursorLock(wantLocked: false);
                ClearCosmicMinesAndExplosions();
                ActiveUniqueSkills.ResetRuntimeTimers();
                ClearUniqueShipSkillVfx();
                DeactivateTransientWormholeVfx();
                BiomeVisualPolishUtility.SetVolumeChromaticAberration(_spacePostVolume, 0f);
                RestoreSpaceEnvironmentAndCamera();
            }
        }

        private void EnsureFlightCameraBound(Camera cam)
        {
            if (cam == null) return;
            bool cameraChanged = _flightCamera != cam;
            if (cameraChanged && _savedCamEnv && _flightCamera != null)
            {
                _flightCamera.clearFlags = _prevCamClearFlags;
                _flightCamera.backgroundColor = _prevCamBgColor;
                _flightCamera.farClipPlane = Mathf.Max(200f, _prevCamFarClip);
                _flightCamera.nearClipPlane = Mathf.Clamp(_prevCamNearClip, 0.01f, 50f);
                _flightCamera.fieldOfView = Mathf.Clamp(_prevCamFov, 35f, 120f);
                _savedCamEnv = false;
            }
            if (cameraChanged && _savedCamRequiresColorTex && _flightCamera != null)
            {
                var prevUrp = _flightCamera.GetComponent<UniversalAdditionalCameraData>();
                if (prevUrp != null)
                    prevUrp.requiresColorTexture = _prevCamRequiresColorTex;
                _savedCamRequiresColorTex = false;
            }

            _flightCamera = cam;
            if (!_savedCamEnv)
            {
                _prevCamClearFlags = _flightCamera.clearFlags;
                _prevCamBgColor = _flightCamera.backgroundColor;
                _prevCamFarClip = _flightCamera.farClipPlane;
                _prevCamNearClip = _flightCamera.nearClipPlane;
                _prevCamFov = _flightCamera.fieldOfView;
                _savedCamEnv = true;
            }
            var urpCamData = _flightCamera.GetComponent<UniversalAdditionalCameraData>();
            if (urpCamData != null && !_savedCamRequiresColorTex)
            {
                _prevCamRequiresColorTex = urpCamData.requiresColorTexture;
                _savedCamRequiresColorTex = true;
            }
            EnforceSpaceCameraSettings();
        }

        private void RestoreSpaceEnvironmentAndCamera()
        {
            if (_savedRenderEnv)
            {
                RenderSettings.skybox = _prevSkybox;
                RenderSettings.fog = _prevFog;
                RenderSettings.ambientMode = _prevAmbientMode;
                RenderSettings.ambientLight = _prevAmbientLight;
                RenderSettings.ambientSkyColor = _prevAmbientSkyColor;
                RenderSettings.ambientEquatorColor = _prevAmbientEquatorColor;
                RenderSettings.ambientGroundColor = _prevAmbientGroundColor;
                RenderSettings.ambientIntensity = _prevAmbientIntensity;
                RenderSettings.defaultReflectionMode = _prevDefaultReflectionMode;
                RenderSettings.customReflectionTexture = _prevCustomReflectionTexture;
                RenderSettings.reflectionIntensity = _prevReflectionIntensity;
                _savedRenderEnv = false;
            }
            if (_flightCamera != null)
            {
                if (_savedCamEnv)
                {
                    _flightCamera.clearFlags = _prevCamClearFlags;
                    _flightCamera.backgroundColor = _prevCamBgColor;
                    _flightCamera.farClipPlane = Mathf.Max(200f, _prevCamFarClip);
                    _flightCamera.nearClipPlane = Mathf.Clamp(_prevCamNearClip, 0.01f, 50f);
                    _flightCamera.fieldOfView = Mathf.Clamp(_prevCamFov, 35f, 120f);
                    _savedCamEnv = false;
                }
                if (_savedCamRequiresColorTex)
                {
                    var urpCamData = _flightCamera.GetComponent<UniversalAdditionalCameraData>();
                    if (urpCamData != null)
                        urpCamData.requiresColorTexture = _prevCamRequiresColorTex;
                    _savedCamRequiresColorTex = false;
                }
            }
            else
            {
                _savedCamEnv = false;
                _savedCamRequiresColorTex = false;
            }
        }

        public bool IsJetMouseFlightLocked { get; private set; }
        public bool IsFreeCursorModeActive => !IsJetMouseFlightLocked;
        private Vector2 _jetMouseSteer;
        private bool _pointerClickLatchedInFreeCursor;
        private bool _suppressMouseFireUntilRelease;
        private bool _allowMouseWeaponFire = true;

        /// <summary>Sensibilidade da nave no Voo Espacial (0,3×..3,0×; padrão 1,0×). Sincronizada com Configurações.</summary>
        public static float SpaceMouseSensitivity
        {
            get
            {
                GameSettingsManager.EnsureLoaded();
                return GameSettingsManager.SpaceShipSensitivity;
            }
            set => GameSettingsManager.SetSpaceShipSensitivity(value);
        }
        private int _ignoreNextMouseDeltaFrames;

        private void OnDisable()
        {
            UnsubscribeSessionHooks();
            if (_session != null && _session.LiveSpaceFlightPoseSync == SyncLiveSpaceFlightPoseToSession)
                _session.LiveSpaceFlightPoseSync = null;
            _spaceDeathModal?.Close();
            UIInputBlocker.SetModalOpen(UI.SpaceDeathModalOverlay.InputGateOwner, false);
            _isSpaceShipDead = false;
            _spaceDeathModalShown = false;
            _spaceDeathSequenceTimer = 0f;
            _spaceImpactChromaPulse = 0f;
            _shiftSkillChordSuppressTimer = 0f;
            ResetSpaceCombatBgmState();
            ResetMothershipDefenseState();
            ClearShipCollisionState();
            ActiveUniqueSkills.ResetRuntimeTimers();
            ClearUniqueShipSkillVfx();
            ForceEndKillCamAndRestoreTimeScale();
            _dualLaserVfx?.ForceStopImmediate();
            StopMissileLockAudioAndReset();
            ClearAimTargetingState();
            ApplyJetFlightCursorLock(false);
            BiomeVisualPolishUtility.SetVolumeChromaticAberration(_spacePostVolume, 0f);
            RestoreSpaceEnvironmentAndCamera();
            ReleaseAct1SettleInvulnerability();
        }

        private void OnDestroy()
        {
            UnsubscribeSessionHooks();
            if (_session != null && _session.LiveSpaceFlightPoseSync == SyncLiveSpaceFlightPoseToSession)
                _session.LiveSpaceFlightPoseSync = null;
            _spaceDeathModal?.Dispose();
            _spaceDeathModal = null;
            UIInputBlocker.SetModalOpen(UI.SpaceDeathModalOverlay.InputGateOwner, false);
            _isSpaceShipDead = false;
            _spaceDeathModalShown = false;
            _spaceDeathSequenceTimer = 0f;
            ResetSpaceCombatBgmState();
            ResetMothershipDefenseState();
            ForceEndKillCamAndRestoreTimeScale();
            _dualLaserVfx?.ForceStopImmediate();
            StopMissileLockAudioAndReset();
            ClearAimTargetingState();
            ApplyJetFlightCursorLock(false);
            BiomeVisualPolishUtility.SetVolumeChromaticAberration(_spacePostVolume, 0f);
            RestoreSpaceEnvironmentAndCamera();
            ReleaseAct1SettleInvulnerability();
            ClearCosmicActMechanics();
            ClearSpaceMonsters();
            ClearCosmicMinesAndExplosions();
            ClearTransientSpaceVfx();
            ClearActiveLasers();
            if (_bountiesInitialized)
                SyncSpaceBountiesToSession();
            ClearAllSpaceEventMarkers();
            ClearPlayerShipRuntimeMaterials();
            ClearMothershipRuntimeMaterials();
            ClearCosmicCometsVisuals();
            ClearSpaceDebrisPool();
            ClearFleetBattleResources();
            ActiveUniqueSkills.ResetRuntimeTimers();
            ClearUniqueShipSkillVfx();
            ClearWormholeSpacetimeResources();
            ClearTurboTimeDilationLensResources();
            ClearSecretPlanetResources();
            ClearMockPlanetRuntimeMaterials();
            ClearCachedSpaceProceduralMaterials();
            if (_spaceStudioEnvCubemap != null)
            {
                SafeDestroy(_spaceStudioEnvCubemap);
                _spaceStudioEnvCubemap = null;
            }
            _planetCloudLayers.Clear();
        }

        private void ApplyJetFlightCursorLock(bool wantLocked)
        {
            if (!Application.isPlaying)
            {
                IsJetMouseFlightLocked = false;
                _jetMouseSteer = Vector2.zero;
                return;
            }

            if (wantLocked)
            {
                bool newlyLocking = !IsJetMouseFlightLocked || Cursor.lockState != CursorLockMode.Locked;
                GameCursorTheme.SetSoftwareCursorDesired(false);
                if (Cursor.lockState != CursorLockMode.Locked)
                    Cursor.lockState = CursorLockMode.Locked;
                if (Cursor.visible)
                    Cursor.visible = false;
                IsJetMouseFlightLocked = true;
                if (newlyLocking)
                {
                    // Ignora picos sintéticos de mouse.delta gerados pelo SO/Unity ao travar o cursor de volta
                    _ignoreNextMouseDeltaFrames = 4;
                    _jetMouseSteer = Vector2.zero;
                }
            }
            else
            {
                bool newlyUnlocking = IsJetMouseFlightLocked || Cursor.lockState == CursorLockMode.Locked;
                IsJetMouseFlightLocked = false;
                _jetMouseSteer = Vector2.zero;
                if (newlyUnlocking)
                {
                    // Cancela disparo contínuo iniciado pelo mouse ao soltar a setinha (SHIFT/ALT) em combate
                    if (_dualLaserVfx != null && _dualLaserVfx.IsContinuousFiring)
                        _dualLaserVfx.SetContinuousFire(false);
                    if (Cursor.lockState == CursorLockMode.Locked)
                        Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
                    GameCursorTheme.SetSoftwareCursorDesired(true);
                    GameCursorTheme.ApplyHardwareCursor();
                }
                else if (IsActive && Cursor.lockState == CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    GameCursorTheme.SetSoftwareCursorDesired(true);
                }
            }
        }

        public void SyncMothershipStatsToPhysics(bool refillVitals = false)
        {
            CurrentStats = _session != null
                ? _session.GetMothershipStats()
                : MothershipLoadoutSystem.ComputeStats(null);

            if (PhysicsWorld?.Ship != null)
            {
                float surgeMult = (CombatState.IsWarpSurgeActive ? 1.28f : 1.0f) * Mathf.Max(1.0f, ActiveUniqueSkills.BonusSpeedMult);
                float baseMaxWarpFuel = Mathf.Max(40f, CurrentStats.MaxWarpFuel > 1f ? CurrentStats.MaxWarpFuel : MothershipLoadoutSystem.BaseMaxWarpFuel);
                var starship = _session?.Galaxy?.Ship;
                var engineCfg = starship?.EngineConfig;
                var engineMods = MotherShipEngineControlSystem.ComputeFlightModifiers(engineCfg);
                _lastEngineDriveMode = engineCfg != null ? (int)engineCfg.DriveMode : (int)MotherShipDriveMode.Balanced;
                _lastEngineThrusterPips = engineCfg != null ? engineCfg.ThrusterPips : MotherShipEngineControlSystem.DefaultChannelPips;
                _lastEngineThermalLoad01 = engineMods.ThermalLoad01;
                _lastEngineFuelDepleted = starship != null && starship.Fuel <= 0;
                PhysicsWorld.ApplyEngineConfig(engineCfg, baseMaxWarpFuel);
                PhysicsWorld.Ship.MaxNormalSpeed = CurrentStats.CruiseSpeed * surgeMult;
                PhysicsWorld.Ship.MaxBoostSpeed = CurrentStats.BoostSpeed * surgeMult;
                PhysicsWorld.Ship.MaxWarpSpeed = CurrentStats.WarpSpeed;
                PhysicsWorld.Ship.MaxWarpFuel = Mathf.Max(40f, baseMaxWarpFuel + engineMods.MaxWarpFuelBonus);
                // SpaceFlightPhysicsEngine.Step já multiplica WarpFuelPassiveRegenPerSec por Ship.EngineWarpFuelRegenMultiplier.
                PhysicsWorld.Ship.WarpFuelPassiveRegenPerSec = 4.2f * (CombatState.IsRegenPulseActive ? 2.2f : 1.0f);
                float hullAgility = _session?.GetActivePilotShip()?.AgilityMult ?? 1.0f;
                PhysicsWorld.Ship.TurnSensitivityScale = SpaceMouseSensitivity * hullAgility;
                if (refillVitals)
                    PhysicsWorld.RefillWarpFuel();
                else if (PhysicsWorld.Ship.WarpFuel > PhysicsWorld.Ship.MaxWarpFuel)
                    PhysicsWorld.Ship.WarpFuel = PhysicsWorld.Ship.MaxWarpFuel;
            }

            CombatState.SyncCaps(CurrentStats, refillVitals);
        }

        public void BuildSpaceWorld3D()
        {
            EnsureHeavyAssetsLoaded();

            if (PhysicsWorld == null)
                PhysicsWorld = new SpaceFlightPhysicsWorld(_session?.Galaxy, 7742);

            DestroySecretPlanetExteriorVisual();

            if (_worldRoot != null)
                SafeDestroy(_worldRoot.gameObject);

            ClearSpaceWorldOwnedMaterials();
            _planetRoots.Clear();
            _planetSpinTargets.Clear();
            _planetDockRings.Clear();
            _planetCloudLayers.Clear();
            _asteroidTransforms.Clear();
            _ambientPropRotators.Clear();
            _spawnedMagneticDistortionShellCount = 0;

            var rootGo = new GameObject("SpaceFlight3DWorldRoot");
            _worldRoot = rootGo.transform;
            _worldRoot.SetParent(transform, false);
            _worldRoot.position = SpaceOriginOffset;

            BuildSpaceSkyDome();
            BuildSpaceLighting();
            BuildDeepStarfield();
            BuildCentralSun();
            BuildAllPlanets();
            BuildPlanetaryAndSolarMagnetospheres();
            BuildAllBlackHoles();
            BuildEnemyPlanetGuards();
            BuildSpaceMonsters();
            BuildAsteroidBelt();
            BuildAmbientOrbitalLandmarksAndNebulae();
            BuildCosmicComets();
            BuildSpaceDebrisPool();
            BuildPlayerMothership();
            BuildOrbitalFleetBattleSquadrons();

            _spacePostVolume = BiomeVisualPolishUtility.EnsureBiomePostVolume(
                _worldRoot,
                "SpaceFlight_BiomePostVolume",
                BiomePostPreset.SpaceFlight);

            _built = true;
            SyncMothershipStatsToPhysics(refillVitals: true);
            SyncAllVisuals(0f);
            _worldRoot.gameObject.SetActive(IsActive);
        }

        public void StepAndSync(float deltaTime, bool readLiveInput)
        {
            if (IsInsideSecretPlanetSanctuary)
            {
                ForceEndKillCamAndRestoreTimeScale();
                _dualLaserVfx?.ForceStopImmediate();
                ApplyJetFlightCursorLock(false);
                TickSecretPlanetSanctuary(deltaTime);
                return;
            }
            if (IsInsideMockPlanet)
            {
                ForceEndKillCamAndRestoreTimeScale();
                _dualLaserVfx?.ForceStopImmediate();
                ApplyJetFlightCursorLock(false);
                TickMockPlanetInterior(deltaTime);
                return;
            }
            if (!IsActive || PhysicsWorld == null) return;

            float unscaledDt = Application.isPlaying && Time.unscaledDeltaTime > 0.0001f
                ? Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.08f)
                : Mathf.Clamp(deltaTime, 0.001f, 0.08f);

            if (_isSpaceShipDead)
            {
                _dualLaserVfx?.ForceStopImmediate();
                ApplyJetFlightCursorLock(false);
                _lastManualPilotInput = default;
                _lastMouseSteerMagnitude = 0f;
                TickSpaceDebrisPool(deltaTime, unscaledDt);
                UpdateChaseCamera(deltaTime, unscaledDt);
                _spaceDeathSequenceTimer -= unscaledDt;
                if (_spaceDeathSequenceTimer <= 0f && !_spaceDeathModalShown)
                {
                    _spaceDeathModalShown = true;
                    ForceEndKillCamAndRestoreTimeScale();
                    if (_spaceDeathModal == null)
                        _spaceDeathModal = new SpaceDeathModalOverlay();
                    _spaceDeathModal.Open(
                        _pendingSpaceDeathReport,
                        HandleSpaceDeathRewindChosen,
                        HandleSpaceDeathReturnMothershipChosen);
                }
                return;
            }

            if (_shiftSkillChordSuppressTimer > 0f)
                _shiftSkillChordSuppressTimer = Mathf.Max(0f, _shiftSkillChordSuppressTimer - unscaledDt);

            var kbNow = Keyboard.current;
            var mouseNow = Mouse.current;
            bool textFocused = PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused();
            bool altFreeCursor = kbNow != null && (kbNow.leftAltKey.isPressed || kbNow.rightAltKey.isPressed);
            // Acordes [SHIFT+1..6] disparam skills unicas sem liberar o cursor de voo
            bool shiftSkillDigitPressed = kbNow != null && (
                kbNow.digit1Key.isPressed || kbNow.numpad1Key.isPressed ||
                kbNow.digit2Key.isPressed || kbNow.numpad2Key.isPressed ||
                kbNow.digit3Key.isPressed || kbNow.numpad3Key.isPressed ||
                kbNow.digit4Key.isPressed || kbNow.numpad4Key.isPressed ||
                kbNow.digit5Key.isPressed || kbNow.numpad5Key.isPressed ||
                kbNow.digit6Key.isPressed || kbNow.numpad6Key.isPressed);
            if (shiftSkillDigitPressed && kbNow != null && (kbNow.leftShiftKey.isPressed || kbNow.rightShiftKey.isPressed))
                _shiftSkillChordSuppressTimer = 0.20f;
            // SHIFT (segurar sem digitos 1..6) libera a setinha/cursor com seguranca em combate para clicar no Mapa / HUD / Mira IA
            bool shiftFreeCursor = kbNow != null
                && (kbNow.leftShiftKey.isPressed || kbNow.rightShiftKey.isPressed)
                && !shiftSkillDigitPressed
                && _shiftSkillChordSuppressTimer <= 0f;
            bool leftHeldNow = mouseNow != null && mouseNow.leftButton.isPressed;
            bool leftPressedNow = mouseNow != null && mouseNow.leftButton.wasPressedThisFrame;

            SpaceShipSteeringRules.ResolveFlightCursorState(
                readLiveInput: readLiveInput,
                shiftHeld: shiftFreeCursor,
                altHeld: altFreeCursor,
                textInputFocused: textFocused,
                expandedMapOpen: StarMapWantsCursor,
                uiPointerRequired: GameCursorTheme.IsUiPointerRequired,
                leftMouseHeld: leftHeldNow,
                leftMousePressedThisFrame: leftPressedNow,
                ref _pointerClickLatchedInFreeCursor,
                ref _suppressMouseFireUntilRelease,
                out bool wantJetLock,
                out _allowMouseWeaponFire);

            ApplyJetFlightCursorLock(wantJetLock);

            EnsureActivePlayerShipVisualSynced();
            SyncMothershipStatsToPhysics(refillVitals: false);
            CombatState.Tick(deltaTime, CurrentStats);
            CombatState.TickHullBreach(unscaledDt, CurrentStats);

            SpaceFlightControlInput input = default;
            if (readLiveInput)
                input = ReadPilotControls();
            else
            {
                _lastManualPilotInput = default;
                _lastMouseSteerMagnitude = 0f;
            }

            ApplyAutopilot(ref input, readLiveInput, unscaledDt);
            if (!IsAutopilotEngaged)
                ApplyAiAimAssistToSteering(ref input, deltaTime);

            CapturePlayerShipPrevLocalPos();
            PhysicsWorld.Step(input, deltaTime);
            if (_isSpaceShipDead) { UpdateChaseCamera(deltaTime, unscaledDt); return; }
            SyncAllVisuals(deltaTime);
            TickEnemyPlanetGuardsAndCombat(deltaTime, readLiveInput);
            if (_isSpaceShipDead) { UpdateChaseCamera(deltaTime, unscaledDt); return; }
            TickSpaceMonstersAndCombat(deltaTime, readLiveInput);
            if (_isSpaceShipDead) { UpdateChaseCamera(deltaTime, unscaledDt); return; }
            TickAlliedAndOrbitalFleetBattle(deltaTime, readLiveInput);
            if (_isSpaceShipDead) { UpdateChaseCamera(deltaTime, unscaledDt); return; }
            TickPlayerShipCollisions(deltaTime);
            if (_isSpaceShipDead) { UpdateChaseCamera(deltaTime, unscaledDt); return; }
            TickUniqueShipSkillsAndVfx(deltaTime);
            TickCosmicStoryBattle(deltaTime);
            bool defenseShowcaseOnly = IsCosmicAct1IntroPaused || IsAct1CutscenePlaying || InvulnerabilityGuard.IsInvulnerable;
            TickPlanetaryMothershipDefenses(deltaTime, showcaseOnly: defenseShowcaseOnly, allowDefenseFire: true);
            if (_dualLaserVfx != null)
            {
                _dualLaserVfx.SetCombatCamera(FlightCamera);
                _dualLaserVfx.SetLockedTarget(ResolveLockedTargetTransformForLaser() ?? TryGetSpaceMonsterLockTransform());
                _dualLaserVfx.StepSimulation(deltaTime);
            }
            if (!_isSpaceShipDead)
                TickMissileLockAudioAndWarning(deltaTime);
            UpdateSpaceCombatBgmState(unscaledDt);
            UpdateSpacePostVolumeDynamics(unscaledDt);
            TickSpaceDebrisPool(deltaTime, unscaledDt);
            UpdateChaseCamera(deltaTime, unscaledDt);
        }

        public event Action OnCosmicStoryModalRequested;

        private SpaceFlightControlInput ReadPilotControls()
        {
            var input = new SpaceFlightControlInput();
            var kb = Keyboard.current;
            var gp = Gamepad.current;

            bool warpKeyPressed = false;

            // Digitando (ex.: busca do Atlas Estelar ou chat) ou com modal aberto as teclas não pilotam a nave.
            bool keysAllowed = !PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused()
                            && !PlanetDiscover.Presentation.Input.UIInputBlocker.AreGameplayKeysBlocked;
            if (kb != null && keysAllowed)
            {
                if (kb.wKey.isPressed) input.ThrottleForward += 1f;
                if (kb.sKey.isPressed) input.ThrottleForward -= 1f;
                if (kb.dKey.isPressed) input.StrafeRight += 1f;
                if (kb.aKey.isPressed) input.StrafeRight -= 1f;
                if (kb.spaceKey.isPressed) input.StrafeUp += 1f;
                if (kb.leftCtrlKey.isPressed) input.StrafeUp -= 1f;
                if (kb.qKey.isPressed) input.Roll += 1f;
                if (kb.eKey.isPressed) input.Roll -= 1f;

                if (kb.upArrowKey.isPressed) input.Pitch -= 1f;
                if (kb.downArrowKey.isPressed) input.Pitch += 1f;
                if (kb.leftArrowKey.isPressed) input.Yaw -= 1f;
                if (kb.rightArrowKey.isPressed) input.Yaw += 1f;

                // Turbo iônico saiu do SHIFT (agora SHIFT libera o cursor do Mapa do Universo) e foi para [B] (Boost).
                // WarpSurge e BonusSpeedMult já escalam MaxNormalSpeed/MaxBoostSpeed sem drenar BoostEnergy silenciosamente.
                input.Afterburner = kb.bKey.isPressed;
                input.Brake = kb.xKey.isPressed;

                // Skills Únicas da Nave ([SHIFT+1..6]) — avaliadas ANTES das skills clássicas para funcionarem até com cursor travado!
                bool shiftDown = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (shiftDown)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) { _shiftSkillChordSuppressTimer = 0.20f; TriggerUniqueShipSkill(1); }
                    if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) { _shiftSkillChordSuppressTimer = 0.20f; TriggerUniqueShipSkill(2); }
                    if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) { _shiftSkillChordSuppressTimer = 0.20f; TriggerUniqueShipSkill(3); }
                    if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) { _shiftSkillChordSuppressTimer = 0.20f; TriggerUniqueShipSkill(4); }
                    if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) { _shiftSkillChordSuppressTimer = 0.20f; TriggerUniqueShipSkill(5); }
                    if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) { _shiftSkillChordSuppressTimer = 0.20f; TriggerUniqueShipSkill(6); }
                }
                else
                {
                    // Sistema clássico de armas da Nave-Mãe ANU ([1] Laser contínuo, [2] Mísseis 5×20%, [3] Escudo, [4] Turbo, [5] Regen IA, [6]/[TAB] Dobra, [7] Mina ×7)
                    // ([1], [2] e [7] também suportam segurar o dedo direto em UpdateEnemyGuardsAndCombat!)
                    if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) TriggerShipSkill(MothershipSkillId.ForceFieldOvercharge);
                    if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) TriggerShipSkill(MothershipSkillId.WarpSurge);
                    if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) TriggerShipSkill(MothershipSkillId.RegenAiPulse);
                    if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) warpKeyPressed = true;
                }
                if (kb.hKey.wasPressedThisFrame) DetonateAllActiveMinesRemotely();
                if (kb.kKey.wasPressedThisFrame) OnCosmicStoryModalRequested?.Invoke();

                if (kb.zKey.wasPressedThisFrame)
                {
                    PhysicsWorld.ToggleFlightAssist();
                    OnToastMessage?.Invoke(PhysicsWorld.Ship.FlightAssistEnabled
                        ? TLocal("Controle de Voo: ASSISTIDO (RCS Estabilizado)", "Flight Control: ASSISTED (RCS Stabilized)")
                        : TLocal("Controle de Voo: NEWTONIANO PURO (Inércia Livre no Vácuo!)", "Flight Control: PURE NEWTONIAN (Free Vacuum Inertia!)"));
                }
                if (kb.oKey.wasPressedThisFrame)
                {
                    PhysicsWorld.ToggleOrbitMatch(out string msg);
                    OnToastMessage?.Invoke(msg);
                }
                if (kb.vKey.wasPressedThisFrame)
                {
                    ToggleAiAimAssist();
                }
                if (kb.tabKey.wasPressedThisFrame)
                {
                    warpKeyPressed = true;
                }
                if (kb.rKey.wasPressedThisFrame)
                {
                    CycleLockedEnemyTarget();
                }
                if (kb.fKey.wasPressedThisFrame)
                {
                    TryRequestDockOrConquer();
                }
            }

            if (gp != null && keysAllowed)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                Vector2 rs = gp.rightStick.ReadValue();
                if (ls.sqrMagnitude > 0.04f)
                {
                    input.ThrottleForward = Mathf.Clamp(input.ThrottleForward + ls.y, -1f, 1f);
                    input.StrafeRight = Mathf.Clamp(input.StrafeRight + ls.x, -1f, 1f);
                }
                if (rs.sqrMagnitude > 0.04f)
                {
                    input.Yaw = Mathf.Clamp(input.Yaw + rs.x, -1f, 1f);
                    input.Pitch = Mathf.Clamp(input.Pitch - rs.y, -1f, 1f);
                }
                if (gp.rightTrigger.ReadValue() > 0.3f) input.Afterburner = true;
                if (gp.leftTrigger.ReadValue() > 0.3f) input.Brake = true;
            }

            // Comando manual (teclado/analógico) antes do mouse: usado pelo piloto automático para devolver o controle
            _lastManualPilotInput = input;
            _lastMouseSteerMagnitude = 0f;

            // Despacha [TAB] / [6] ANTES do delta do mouse para que micro-movimento do cursor não dispare dobra direcional por acidente:
            // - Segurando W/A/S/D/Espaço/Ctrl/Setas/Analógico -> dobra livre na direção pressionada!
            // - Sem direcionar -> dobra direto para o Planeta Base!
            if (warpKeyPressed)
            {
                TriggerQuantumWarpFromPilotInput(input);
            }

            // Controle de Jato direto pelo mouse (cursor escondido e travado: só mexer o mouse já gira o nariz da nave!)
            if (IsJetMouseFlightLocked)
            {
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    if (_ignoreNextMouseDeltaFrames > 0)
                    {
                        _ignoreNextMouseDeltaFrames--;
                        _jetMouseSteer = Vector2.zero;
                    }
                    else
                    {
                        Vector2 md = mouse.delta.ReadValue();
                        // Direção pelo mouse: px/frame -> px/s (independe do FPS), curva suave e sensibilidade ajustável.
                        float mdt = Mathf.Max(0.0005f, Time.unscaledDeltaTime);
                        float sens = SpaceMouseSensitivity;
                        Vector2 rawSteer = new Vector2(
                            SpaceShipSteeringRules.Deflection(Mathf.Clamp(md.x, -400f, 400f), mdt, sens),
                            SpaceShipSteeringRules.Deflection(-Mathf.Clamp(md.y, -400f, 400f), mdt, sens));
                        _jetMouseSteer = new Vector2(
                            SpaceShipSteeringRules.Smooth(_jetMouseSteer.x, rawSteer.x, mdt),
                            SpaceShipSteeringRules.Smooth(_jetMouseSteer.y, rawSteer.y, mdt));
                        if (_jetMouseSteer.sqrMagnitude < 0.00002f)
                            _jetMouseSteer = Vector2.zero;

                        input.Yaw = Mathf.Clamp(input.Yaw + _jetMouseSteer.x, -1f, 1f);
                        input.Pitch = Mathf.Clamp(input.Pitch + _jetMouseSteer.y, -1f, 1f);
                        _lastMouseSteerMagnitude = _jetMouseSteer.magnitude;

                        // Inclinação aerodinâmica sutil (banking de jato) ao virar com o mouse quando Q/E não estiverem pressionados
                        if (Mathf.Abs(input.Roll) < 0.05f && Mathf.Abs(_jetMouseSteer.x) > 0.04f)
                            input.Roll = Mathf.Clamp(-_jetMouseSteer.x * 0.22f, -0.25f, 0.25f);
                    }
                }
            }
            else
            {
                // Fallback quando cursor livre sem SHIFT (ex.: ALT): segurar botão direito gira a nave suavemente respeitando a sensibilidade
                bool shiftNow = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
                if (!shiftNow && !PlanetDiscover.Presentation.Input.UIInputBlocker.IsPointerOverUi())
                {
                    Vector2 spaceOrbit = CameraOrbitInput.Poll().OrbitDelta;
                    if (spaceOrbit.sqrMagnitude > 0f)
                    {
                        float sens = SpaceMouseSensitivity;
                        input.Yaw = Mathf.Clamp(input.Yaw + spaceOrbit.x * 0.08f * sens, -1f, 1f);
                        input.Pitch = Mathf.Clamp(input.Pitch - spaceOrbit.y * 0.08f * sens, -1f, 1f);
                    }
                }
            }

            return input;
        }

        public void TryRequestDockOrConquer()
        {
            if (PhysicsWorld == null) return;
            var tel = PhysicsWorld.Telemetry;
            if (tel.IsInDockingOrbit && !string.IsNullOrEmpty(tel.DominantBodyId) &&
                !string.Equals(tel.DominantBodyId, SpaceFlightPhysicsWorld.CentralSunId, StringComparison.OrdinalIgnoreCase))
            {
                TryEnterPlanetFromRadarOrOrbit(tel.DominantBodyId);
                return;
            }

            OnToastMessage?.Invoke("Aproxime-se de um planeta (ou use [TAB] Dobra Quântica) até aparecer [F] para entrar!");
        }

        private Transform _planetaryMothershipVisual;
        private bool _relocateToPlanetaryMothershipOnRebuild;

        internal bool _isSpaceShipDead;
        public bool IsSpaceShipDead => _isSpaceShipDead;
        private float _spaceDeathSequenceTimer;
        private bool _spaceDeathModalShown;
        private SpaceDeathModalOverlay _spaceDeathModal;
        private SpaceDeathReport _pendingSpaceDeathReport;
        private const float SpaceDeathSequenceDurationSeconds = 1.65f;

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private void SyncLiveSpaceFlightPoseToSession(GameSession s)
        {
            if (s == null || PhysicsWorld?.Ship == null) return;
            var ship = PhysicsWorld.Ship;
            string orbitPlanetId = !string.IsNullOrWhiteSpace(ship.OrbitMatchBodyId)
                ? ship.OrbitMatchBodyId
                : (!string.IsNullOrWhiteSpace(PhysicsWorld.Telemetry.DominantBodyId)
                   && !string.Equals(PhysicsWorld.Telemetry.DominantBodyId, SpaceFlightPhysicsWorld.CentralSunId, StringComparison.OrdinalIgnoreCase)
                    ? PhysicsWorld.Telemetry.DominantBodyId
                    : (!string.IsNullOrWhiteSpace(PhysicsWorld.SelectedTargetBodyId)
                        ? PhysicsWorld.SelectedTargetBodyId
                        : (s.ActivePlanet?.PlanetId ?? "")));

            var snap = new SpaceFlightSaveSnapshot
            {
                OrbitPlanetId = orbitPlanetId,
                PosX = ship.Position.X,
                PosY = ship.Position.Y,
                PosZ = ship.Position.Z,
                VelX = ship.Velocity.X,
                VelY = ship.Velocity.Y,
                VelZ = ship.Velocity.Z,
                RotX = ship.Orientation.X,
                RotY = ship.Orientation.Y,
                RotZ = ship.Orientation.Z,
                RotW = ship.Orientation.W,
                CruiseThrottleRatio = ship.CruiseThrottleRatio,
                SpeedLimiterRatio = ship.SpeedLimiterRatio,
                PropulsionProfile = (int)ship.PropulsionProfile,
                FlightAssistEnabled = ship.FlightAssistEnabled,
                WarpFuel = ship.WarpFuel,
                BoostEnergy = ship.BoostEnergy,
                HullHp = CombatState.CurrentHullHp,
                ShieldHp = CombatState.CurrentShieldHp,
                AttackEnergy = CombatState.CurrentAttackEnergy
            };
            s.CaptureSpaceFlightState(snap);
        }

        private void RestoreShipFromSpaceSnapshot(SpaceFlightSaveSnapshot pendingSpace, bool isRewind)
        {
            if (PhysicsWorld?.Ship == null || pendingSpace == null) return;

            string fallbackOrbitId = _session?.ActivePlanet?.PlanetId;
            var fallbackBody = !string.IsNullOrWhiteSpace(fallbackOrbitId) ? PhysicsWorld.GetBody(fallbackOrbitId) : null;
            if (fallbackBody == null || fallbackBody.IsStar)
            {
                fallbackOrbitId = PhysicsWorld.GetBody(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId) != null
                    ? SpaceFlightPhysicsWorld.PlanetaryMothershipHubId
                    : PlanetConquestManager.RecommendedFirstBasePlanetId;
            }

            string resolvedOrbitId = fallbackOrbitId;
            if (!string.IsNullOrWhiteSpace(pendingSpace.OrbitPlanetId))
            {
                var savedBody = PhysicsWorld.GetBody(pendingSpace.OrbitPlanetId);
                if (savedBody != null && !savedBody.IsStar)
                    resolvedOrbitId = savedBody.BodyId;
            }
            PhysicsWorld.SelectTargetBody(resolvedOrbitId);

            var ship = PhysicsWorld.Ship;
            bool finitePos = IsFinite(pendingSpace.PosX) && IsFinite(pendingSpace.PosY) && IsFinite(pendingSpace.PosZ);
            bool finiteVel = IsFinite(pendingSpace.VelX) && IsFinite(pendingSpace.VelY) && IsFinite(pendingSpace.VelZ);
            if (finitePos)
            {
                ship.Position = new CosmicVec3(pendingSpace.PosX, pendingSpace.PosY, pendingSpace.PosZ);
                ship.Velocity = finiteVel
                    ? new CosmicVec3(pendingSpace.VelX, pendingSpace.VelY, pendingSpace.VelZ)
                    : CosmicVec3.Zero;
            }
            else
            {
                PhysicsWorld.SpawnShipNearPlanet(resolvedOrbitId);
            }

            float qLenSq = pendingSpace.RotX * pendingSpace.RotX
                         + pendingSpace.RotY * pendingSpace.RotY
                         + pendingSpace.RotZ * pendingSpace.RotZ
                         + pendingSpace.RotW * pendingSpace.RotW;
            if (IsFinite(qLenSq) && qLenSq > 0.0001f)
            {
                float inv = 1f / Mathf.Sqrt(qLenSq);
                ship.Orientation = new CosmicQuat(
                    pendingSpace.RotX * inv,
                    pendingSpace.RotY * inv,
                    pendingSpace.RotZ * inv,
                    pendingSpace.RotW * inv);
            }
            else
            {
                ship.Orientation = CosmicQuat.Identity;
            }

            ship.LocalAngularVelocity = CosmicVec3.Zero;
            ship.WarpActive = false;
            ship.WarpMode = SpaceWarpMode.None;
            ship.WarpTargetBodyId = "";
            ship.WarpElapsedSeconds = 0f;
            ship.WarpEngageGraceTimer = 0f;
            ship.WarpTurnBendX = 0f;
            ship.WarpTurnBendY = 0f;
            ship.OrbitMatchActive = false;
            ship.OrbitMatchBodyId = "";

            ship.CruiseThrottleRatio = IsFinite(pendingSpace.CruiseThrottleRatio)
                ? Mathf.Clamp01(pendingSpace.CruiseThrottleRatio)
                : 0f;
            ship.SpeedLimiterRatio = IsFinite(pendingSpace.SpeedLimiterRatio)
                ? Mathf.Clamp(pendingSpace.SpeedLimiterRatio, 0.15f, 1.50f)
                : 1f;
            ship.PropulsionProfile = Enum.IsDefined(typeof(SpacePropulsionProfile), pendingSpace.PropulsionProfile)
                ? (SpacePropulsionProfile)pendingSpace.PropulsionProfile
                : SpacePropulsionProfile.Cruise;
            ship.FlightAssistEnabled = pendingSpace.FlightAssistEnabled;
            ship.BoostEnergy = IsFinite(pendingSpace.BoostEnergy)
                ? Mathf.Clamp01(pendingSpace.BoostEnergy)
                : 1f;

            SyncMothershipStatsToPhysics(refillVitals: false);

            ship.WarpFuel = IsFinite(pendingSpace.WarpFuel)
                ? Mathf.Clamp(pendingSpace.WarpFuel, 0f, ship.MaxWarpFuel)
                : ship.MaxWarpFuel;

            float maxHull = Mathf.Max(1f, CurrentStats.MaxHullHp);
            float maxShield = Mathf.Max(0f, CurrentStats.MaxShieldHp);
            float maxEnergy = Mathf.Max(0f, CurrentStats.MaxAttackEnergy);

            float savedHull = IsFinite(pendingSpace.HullHp) ? pendingSpace.HullHp : 0f;
            float savedShield = IsFinite(pendingSpace.ShieldHp) ? pendingSpace.ShieldHp : 0f;
            float savedEnergy = IsFinite(pendingSpace.AttackEnergy) ? pendingSpace.AttackEnergy : maxEnergy;

            bool savedDead = savedHull <= 0.1f;
            float minHull = isRewind
                ? maxHull * 0.65f
                : (savedDead ? maxHull * MothershipCombatState.RebuildHullRatio : 1f);
            float minShield = isRewind
                ? maxShield * 0.80f
                : (savedDead ? maxShield * MothershipCombatState.RebuildShieldRatio : 0f);

            CombatState.HullBreachTimer = 0f;
            CombatState.HullRegenSuppressTimer = 0f;
            CombatState.CurrentHullHp = Mathf.Clamp(Mathf.Max(savedHull, minHull), 0f, maxHull);
            CombatState.CurrentShieldHp = Mathf.Clamp(Mathf.Max(savedShield, minShield), 0f, maxShield);
            CombatState.CurrentAttackEnergy = Mathf.Clamp(savedEnergy, 0f, maxEnergy);
            CombatState.PostRebuildGraceTimer = (isRewind || savedDead)
                ? MothershipCombatState.PostRebuildGraceSeconds
                : 0f;
        }

        private void ResolveSpaceDeathCheckpointInfo(out bool hasSavedCheckpoint, out string savedLabel)
        {
            hasSavedCheckpoint = false;
            savedLabel = "";
            if (_session == null) return;
            // Garante que o checkpoint pertence à campanha ativa (CampaignId válido e slot consistente quando não há snapshot em memória).
            bool hasCampaignId = !string.IsNullOrWhiteSpace(_session.CampaignId);
            bool matchesCampaignSlot = _session.LastCheckpointSaveSlot >= 1
                && (_session.ActiveSaveSlot <= 0 || _session.ActiveSaveSlot == _session.LastCheckpointSaveSlot);
            hasSavedCheckpoint = hasCampaignId && (_session.HasCheckpointRewindSnapshot || matchesCampaignSlot);
            if (!hasSavedCheckpoint) return;
            savedLabel = !string.IsNullOrWhiteSpace(_session.CurrentSaveLocationLabel)
                ? _session.CurrentSaveLocationLabel.Trim()
                : (_session.LastCheckpointSaveSlot >= 1 ? $"Slot {_session.LastCheckpointSaveSlot}" : "Checkpoint");
        }

        private string ResolveCurrentSpaceSectorLabel()
        {
            if (ActiveCosmicStoryAct != null)
            {
                string actSector = TLocal(ActiveCosmicStoryAct.SectorNamePt, ActiveCosmicStoryAct.SectorNameEn);
                if (!string.IsNullOrWhiteSpace(actSector))
                    return actSector;
                string actTitle = TLocal(ActiveCosmicStoryAct.TitlePt, ActiveCosmicStoryAct.TitleEn);
                if (!string.IsNullOrWhiteSpace(actTitle))
                    return actTitle;
            }
            string dominantName = PhysicsWorld?.Telemetry.DominantBodyName;
            if (!string.IsNullOrWhiteSpace(dominantName))
                return dominantName;
            string activePlanetName = _session?.ActivePlanet?.Name;
            if (!string.IsNullOrWhiteSpace(activePlanetName))
                return activePlanetName;
            return TLocal("Sistema Hélios-ANU", "Helios-ANU System");
        }

        private void HandleSpaceDeathRewindChosen()
        {
            _spaceDeathModal?.Close();
            UIInputBlocker.SetModalOpen(UI.SpaceDeathModalOverlay.InputGateOwner, false);
            _isSpaceShipDead = false;
            _spaceDeathModalShown = false;
            _spaceDeathSequenceTimer = 0f;
            ForceEndKillCamAndRestoreTimeScale();

            bool rewound = false;
            try
            {
                DeathRewindNoticeDriver.SuppressNextRewindNotice = true;
                if (_session != null)
                    rewound = _session.TryRewindToLastCheckpoint(out _);
            }
            finally
            {
                DeathRewindNoticeDriver.SuppressNextRewindNotice = false;
            }

            bool restoredFromCheckpoint = rewound
                && _session != null
                && _session.LastDeathRewindReport != null
                && _session.LastDeathRewindReport.RestoredFromCheckpoint;

            if (restoredFromCheckpoint && _session.CurrentMode != GameModeState.SpaceFlight3D)
            {
                // Valida se a cena destino pode ser carregada ANTES de desligar o mundo espacial (evita deixar câmera no vazio).
                bool canLoadTargetScene =
                    GameBootstrapController.ResolveTargetSceneForSession(_session, out string targetScene, out string loadingMapId)
                    && Application.isPlaying
                    && Application.CanStreamedLevelBeLoaded(targetScene);
                if (canLoadTargetScene)
                {
                    _pointerClickLatchedInFreeCursor = false;
                    _suppressMouseFireUntilRelease = false;
                    _allowMouseWeaponFire = true;
                    ActiveUniqueSkills.ResetRuntimeTimers();
                    ClearUniqueShipSkillVfx();
                    AbortCosmicStoryBattle();
                    ResetMothershipDefenseState();
                    ClearActiveLasers();
                    ResetSpaceCombatBgmState();
                    ForceRestorePlayerShipVisualAfterRespawn();
                    ClearSpaceMonsterCombatStateOnDeath();

                    GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/hero/sfx_hero_respawn_01", 0.88f);
                    GameAudioManager.PlaySfxGlobal(GameSfxKind.TimeLoopRewind, 0.88f);

                    SetActive(false);

                    KharDunSceneRuntimeController.SharedPhase1Session = _session;
                    if (!MapTransitionLoadingController.TransitionToScene(targetScene, loadingMapId, _session))
                    {
                        UnityEngine.SceneManagement.SceneManager.LoadScene(
                            targetScene,
                            UnityEngine.SceneManagement.LoadSceneMode.Single);
                    }
                    return;
                }
            }

            // Permanecendo no Espaço (checkpoint espacial restaurado ou reconstrução na Nave-Mãe Planetária quando !restored / cena indisponível):
            // TryRewindToLastCheckpoint redefine CurrentMode para FarmAndExplore quando !restored.
            if (_session != null)
                _session.CurrentMode = GameModeState.SpaceFlight3D;

            ActiveUniqueSkills.ResetRuntimeTimers();
            ClearUniqueShipSkillVfx();
            AbortCosmicStoryBattle();
            ResetMothershipDefenseState();
            ClearActiveLasers();
            ResetSpaceCombatBgmState();

            var pendingSpace = _session?.ConsumePendingSpaceFlightState();
            if (restoredFromCheckpoint && pendingSpace != null)
            {
                RestoreShipFromSpaceSnapshot(pendingSpace, isRewind: true);
            }
            else
            {
                SyncMothershipStatsToPhysics(refillVitals: true);
                PhysicsWorld?.SpawnShipNearPlanet(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId);
                CombatState.HullBreachTimer = 0f;
                CombatState.PostRebuildGraceTimer = MothershipCombatState.PostRebuildGraceSeconds;
            }
            if (PhysicsWorld?.Ship != null)
                PhysicsWorld.Ship.CruiseThrottleRatio = 0f;
            if (_session?.CosmicStory != null && !IsCosmicStoryBattleActive)
                _session.CosmicStory.ActiveActId = "";

            _spawnGraceTimer = Mathf.Max(_spawnGraceTimer, MothershipCombatState.PostRebuildGraceSeconds + 1.5f);
            _shieldVisualState = default;
            _shieldImpactFlashTimer = 0f;
            ClearShipCollisionState();
            ForceRestorePlayerShipVisualAfterRespawn();
            SyncAllVisuals(0f);
            SnapCameraBehindShip();
            ClearSpaceMonsterCombatStateOnDeath();
            ClearCosmicMinesAndExplosions();

            GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/hero/sfx_hero_respawn_01", 0.88f);
            GameAudioManager.PlaySfxGlobal(GameSfxKind.TimeLoopRewind, 0.88f);

            _pointerClickLatchedInFreeCursor = false;
            _suppressMouseFireUntilRelease = false;
            _allowMouseWeaponFire = true;
            ApplyJetFlightCursorLock(wantLocked: !IsCosmicAct1IntroPaused && !IsAct1CutscenePlaying && !StarMapWantsCursor && !GameCursorTheme.IsUiPointerRequired);
        }

        private void HandleSpaceDeathReturnMothershipChosen()
        {
            _spaceDeathModal?.Close();
            UIInputBlocker.SetModalOpen(UI.SpaceDeathModalOverlay.InputGateOwner, false);
            _isSpaceShipDead = false;
            _spaceDeathModalShown = false;
            _spaceDeathSequenceTimer = 0f;
            ForceEndKillCamAndRestoreTimeScale();

            ActiveUniqueSkills.ResetRuntimeTimers();
            ClearUniqueShipSkillVfx();
            AbortCosmicStoryBattle();
            ResetMothershipDefenseState();
            ClearActiveLasers();
            ResetSpaceCombatBgmState();

            if (_session != null)
            {
                _session.CurrentMode = GameModeState.SpaceFlight3D;
                if (_session.CosmicStory != null)
                    _session.CosmicStory.ActiveActId = "";
            }
            _session?.ClearPendingSpaceFlightState();
            SyncMothershipStatsToPhysics(refillVitals: true);
            PhysicsWorld?.SpawnShipNearPlanet(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId);
            if (PhysicsWorld?.Ship != null)
                PhysicsWorld.Ship.CruiseThrottleRatio = 0f;
            CombatState.HullBreachTimer = 0f;
            CombatState.PostRebuildGraceTimer = MothershipCombatState.PostRebuildGraceSeconds;
            _spawnGraceTimer = Mathf.Max(_spawnGraceTimer, MothershipCombatState.PostRebuildGraceSeconds + 1.5f);
            _shieldVisualState = default;
            _shieldImpactFlashTimer = 0f;
            ClearShipCollisionState();
            ForceRestorePlayerShipVisualAfterRespawn();
            SyncAllVisuals(0f);
            SnapCameraBehindShip();
            ClearSpaceMonsterCombatStateOnDeath();
            ClearCosmicMinesAndExplosions();

            GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/hero/sfx_hero_respawn_01", 0.88f);

            _pointerClickLatchedInFreeCursor = false;
            _suppressMouseFireUntilRelease = false;
            _allowMouseWeaponFire = true;
            ApplyJetFlightCursorLock(wantLocked: !IsCosmicAct1IntroPaused && !IsAct1CutscenePlaying && !StarMapWantsCursor && !GameCursorTheme.IsUiPointerRequired);
        }

        public bool IsDockedAtPlanetaryMothership
        {
            get
            {
                if (PhysicsWorld == null) return false;
                var tel = PhysicsWorld.Telemetry;
                return tel.IsInDockingOrbit
                    && string.Equals(tel.DominantBodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
            }
        }

        private void HandleWarpMaterializedInsidePlanet(CelestialBodyPhysicsState fatalBody)
        {
            if (!IsActive || PhysicsWorld == null) return;
            if (InvulnerabilityGuard.IsInvulnerable || _isSpaceShipDead) return;
            CancelAutopilot(silent: true);
            TriggerWormholeExitBurst();
            CombatState.ForceInstantFatalHullBreach();

            Vector3 boomPos = _shipRoot != null ? _shipRoot.transform.position : SpaceOriginOffset;
            string bodyName = fatalBody != null ? fatalBody.Name.ToUpperInvariant() : "PLANETA";
            HandlePlayerSpaceShipFatalDeath(
                boomPos,
                causePt: $"MATERIALIZAÇÃO FATAL DENTRO DE {bodyName}!",
                causeEn: $"FATAL MATERIALIZATION INSIDE {bodyName}!",
                relocateToPlanetaryMothership: true);
        }

        internal void HandlePlayerSpaceShipFatalDeath(
            Vector3 boomPos,
            string causePt,
            string causeEn,
            bool relocateToPlanetaryMothership)
        {
            if (InvulnerabilityGuard.IsInvulnerable || _isSpaceShipDead) return;

            // Define _isSpaceShipDead ANTES de TriggerPlayerShipExplosionDebris para suprimir o banner antigo de auto-reconstrução
            // e manter o casco oculto entre os destroços até a escolha no Modal de Morte Espacial.
            _isSpaceShipDead = true;
            _spaceDeathSequenceTimer = SpaceDeathSequenceDurationSeconds;
            _spaceDeathModalShown = false;
            // Bloqueia atalhos ([ESC]/[U]/[J]/[C]/[M]/QuickSave) já durante a janela de 1.65s da explosão.
            UIInputBlocker.SetModalOpen(UI.SpaceDeathModalOverlay.InputGateOwner, true);

            ResetSpaceCombatBgmState();
            CombatState.CurrentHullHp = 0f;
            CombatState.CurrentShieldHp = 0f;
            CombatState.ForceInstantFatalHullBreach();
            CancelAutopilot(silent: true);
            _dualLaserVfx?.ForceStopImmediate();
            StopMissileLockAudioAndReset();
            ClearAimTargetingState();
            ActiveUniqueSkills.ResetRuntimeTimers();
            ClearUniqueShipSkillVfx();

            var leaderBefore = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            int levelBefore = leaderBefore != null ? Mathf.Max(1, leaderBefore.Level) : 1;
            int totalXpBefore = leaderBefore != null
                ? (int)Math.Min(int.MaxValue, Math.Max(0L, DeathRewindNoticeRules.TotalXp(levelBefore, leaderBefore.Experience)))
                : 0;

            long xpLost = 0L;
            int levelsLost = 0;
            if (_session != null)
                _session.ForfeitSessionUnconsolidatedXpOnDeath(out xpLost, out levelsLost);

            var leaderAfter = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            int levelAfter = leaderAfter != null ? Mathf.Max(1, leaderAfter.Level) : levelBefore;
            int totalXpAfter = leaderAfter != null
                ? (int)Math.Min(int.MaxValue, Math.Max(0L, DeathRewindNoticeRules.TotalXp(levelAfter, leaderAfter.Experience)))
                : Math.Max(0, totalXpBefore - (int)Math.Min(int.MaxValue, xpLost));

            ClearSpaceMonsterCombatStateOnDeath();

            TriggerPlayerShipExplosionDebris(
                boomPos,
                triggerKillCam: true,
                customAlertTitlePt: causePt,
                customAlertTitleEn: causeEn,
                xpLostOnDeath: xpLost,
                levelsLostOnDeath: levelsLost);

            ApplyJetFlightCursorLock(false);
            GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/world/sfx_world_death_sting_01", 0.90f);

            string inferSource = !string.IsNullOrWhiteSpace(causeEn) ? causeEn : causePt;
            string reasonDisplay = TLocal(causePt ?? causeEn ?? "", causeEn ?? causePt ?? "");
            string sectorLabel = ResolveCurrentSpaceSectorLabel();
            ResolveSpaceDeathCheckpointInfo(out bool hasSavedCheckpoint, out string savedLabel);
            _pendingSpaceDeathReport = SpaceDeathNoticeRules.BuildReport(
                SpaceDeathNoticeRules.InferCause(inferSource),
                reasonDisplay,
                sectorLabel,
                (int)Math.Min(int.MaxValue, Math.Max(0L, xpLost)),
                Math.Max(0, levelsLost),
                levelBefore,
                levelAfter,
                totalXpBefore,
                totalXpAfter,
                hasSavedCheckpoint,
                savedLabel);

            if (xpLost > 0L)
            {
                string lvSuffixPt = levelsLost > 0 ? $" (-{levelsLost} NV)" : "";
                string lvSuffixEn = levelsLost > 0 ? $" (-{levelsLost} LV)" : "";
                PushDamagePopup(
                    boomPos + Vector3.up * 3.5f,
                    TLocal($"-{xpLost:N0} XP PERDIDO{lvSuffixPt}!", $"-{xpLost:N0} XP LOST{lvSuffixEn}!"),
                    new Color(1.00f, 0.24f, 0.28f),
                    isCrit: true,
                    isBig: true);
            }
        }

        private static Gradient _conqueredEmeraldGoldGradient;
        private static Gradient _solidRingGradient;
        private static readonly GradientColorKey[] SolidRingColorKeys = new GradientColorKey[2];
        private static readonly GradientAlphaKey[] SolidRingAlphaKeys = new GradientAlphaKey[2];

        private static Gradient GetConqueredEmeraldGoldGradient()
        {
            if (_conqueredEmeraldGoldGradient != null) return _conqueredEmeraldGoldGradient;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.20f, 0.92f, 0.56f), 0.0f),
                    new GradientColorKey(new Color(0.98f, 0.82f, 0.30f), 0.5f),
                    new GradientColorKey(new Color(0.20f, 0.92f, 0.56f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.84f, 0.0f),
                    new GradientAlphaKey(0.90f, 0.5f),
                    new GradientAlphaKey(0.84f, 1.0f)
                });
            _conqueredEmeraldGoldGradient = g;
            return g;
        }

        private static Gradient GetSolidRingGradient()
        {
            if (_solidRingGradient != null) return _solidRingGradient;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0.0f),
                    new GradientColorKey(Color.white, 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(1.0f, 0.0f),
                    new GradientAlphaKey(1.0f, 1.0f)
                });
            _solidRingGradient = g;
            return g;
        }

        private static void ApplySolidRingColor(LineRenderer lr, Color c)
        {
            var g = GetSolidRingGradient();
            SolidRingColorKeys[0].color = c;
            SolidRingColorKeys[0].time = 0.0f;
            SolidRingColorKeys[1].color = c;
            SolidRingColorKeys[1].time = 1.0f;
            SolidRingAlphaKeys[0].alpha = c.a;
            SolidRingAlphaKeys[0].time = 0.0f;
            SolidRingAlphaKeys[1].alpha = c.a;
            SolidRingAlphaKeys[1].time = 1.0f;
            g.SetKeys(SolidRingColorKeys, SolidRingAlphaKeys);
            lr.colorGradient = g;
        }

        private static Color ResolveUnderSiegePulseColor(float unscaledTime)
        {
            float pulse01 = 0.5f + 0.5f * Mathf.Sin(unscaledTime * 6.5f);
            return Color.Lerp(
                new Color(0.76f, 0.08f, 0.14f, 0.78f),
                new Color(1.00f, 0.22f, 0.26f, 1.00f),
                pulse01);
        }

        private static Color ResolveConquestRingColor(PlanetConquestRecord rec, bool isUnderSiege, bool isFirstTarget, float unscaledTime, out bool useEmeraldGoldGradient)
        {
            useEmeraldGoldGradient = false;
            if (isUnderSiege)
                return ResolveUnderSiegePulseColor(unscaledTime);

            if (rec != null && rec.IsFirstBase)
                return new Color(0.18f, 0.88f, 1.00f, 0.92f); // FirstBase: cyan

            if (rec != null && rec.IsConquered)
            {
                useEmeraldGoldGradient = true;
                return new Color(0.20f, 0.92f, 0.56f, 0.84f); // Conquered: emerald/gold
            }

            if (rec != null && rec.Stage == PlanetConquestStage.GroundConquestBattle)
                return new Color(1.00f, 0.64f, 0.16f, 0.88f); // GroundConquestBattle: amber

            if (rec != null && rec.Stage == PlanetConquestStage.ReadyForMothershipLanding)
                return new Color(0.14f, 0.98f, 0.84f, 0.88f); // ReadyForMothershipLanding: bright teal

            if (isFirstTarget)
                return new Color(0.18f, 0.88f, 1.00f, 0.90f); // Recommended FirstBase: cyan

            if (rec != null && rec.OrbitCleared)
                return new Color(0.46f, 0.74f, 1.00f, 0.70f); // OrbitCleared: soft blue

            if (rec != null && rec.Stage == PlanetConquestStage.OrbitalContested)
                return new Color(0.46f, 0.54f, 0.64f, 0.44f); // OrbitalContested: muted slate

            return new Color(0.46f, 0.54f, 0.64f, 0.36f); // Unexplored: muted slate
        }

        private void TickUnderSiegeConquestRings()
        {
            var sieges = _session?.PlanetConquest?.ActiveSieges;
            if (sieges == null || sieges.Count == 0) return;

            Color siegeCol = ResolveUnderSiegePulseColor(Time.unscaledTime);
            for (int i = 0; i < sieges.Count; i++)
            {
                var siege = sieges[i];
                if (siege == null || !siege.Active || string.IsNullOrEmpty(siege.PlanetId)) continue;
                if (!_planetDockRings.TryGetValue(siege.PlanetId, out var ringGo) || ringGo == null) continue;
                var lr = ringGo.GetComponent<LineRenderer>();
                if (lr == null) continue;
                ApplySolidRingColor(lr, siegeCol);
            }
        }

        public void RefreshConquestRings()
        {
            var conquest = _session?.PlanetConquest;
            if (conquest == null) return;
            bool hasFirst = conquest.HasFirstBase;
            float now = Time.unscaledTime;

            foreach (var kv in _planetDockRings)
            {
                string pid = kv.Key;
                var ringGo = kv.Value;
                if (ringGo == null) continue;
                var lr = ringGo.GetComponent<LineRenderer>();
                if (lr == null) continue;

                if (string.Equals(pid, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase))
                {
                    ApplySolidRingColor(lr, new Color(0.24f, 0.96f, 0.88f, 0.90f));
                    continue;
                }
                if (string.Equals(pid, PlanetDiscover.Core.World.AureaNexoWorldData.HubBodyId, StringComparison.OrdinalIgnoreCase))
                {
                    ApplySolidRingColor(lr, new Color(0.98f, 0.82f, 0.34f, 0.82f));
                    continue;
                }
                if (TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(pid))
                {
                    ApplySolidRingColor(lr, new Color(0.84f, 0.46f, 1.00f, 0.78f));
                    continue;
                }

                var rec = conquest.GetRecord(pid);
                bool isUnderSiege = conquest.IsPlanetUnderSiege(pid);
                bool isFirstTarget = !hasFirst && string.Equals(pid, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);

                Color c = ResolveConquestRingColor(rec, isUnderSiege, isFirstTarget, now, out bool useEmeraldGoldGradient);
                if (useEmeraldGoldGradient)
                    lr.colorGradient = GetConqueredEmeraldGoldGradient();
                else
                    ApplySolidRingColor(lr, c);
            }
        }

        private void BuildCentralSun()
        {
            BuildRealisticCentralSun();
        }

        private void BuildAllPlanets()
        {
            for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
            {
                var body = PhysicsWorld.Bodies[i];
                if (body == null || body.IsStar || TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(body.BodyId))
                    continue;

                // Linha orbital elíptica sutil
                BuildOrbitPathLine(body);

                var pivot = new GameObject($"SpacePlanet_{body.BodyId}");
                pivot.transform.SetParent(_worldRoot, false);
                pivot.transform.localPosition = ToV3(body.Position);
                _planetRoots[body.BodyId] = pivot.transform;

                // Planetas AAA: esfera UV lisa 96x64 com texturas PBR 2K/4K (sem carregar/instanciar 33 FBXs descartados; planet_secret_aether.fbx continua em SyncSecretPlanetAetherSpawnState).
                int idx = Mathf.Clamp(body.VisualPlanetIndex, 1, 26);
                var meshObj = CreateMeshVisualObject(
                    $"PlanetSurface_{body.BodyId}",
                    pivot.transform,
                    GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments));
                meshObj.transform.localPosition = Vector3.zero;
                meshObj.transform.localRotation = Quaternion.identity;
                meshObj.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f);
                meshObj.layer = pivot.gameObject.layer;

                var mr = meshObj.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.allowOcclusionWhenDynamic = false;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }

                Material planetMat = null;
                if (_realisticPlanetShader != null && _realisticPlanetShader.isSupported)
                {
                    LoadPlanetPbrTextures(idx, isCosmosGlb: false, body.BodyId, out var pAlbedo, out var pNormal, out var pEmissive);
                    if (pAlbedo != null)
                    {
                        if (_planetTexCarrierMat == null)
                            _planetTexCarrierMat = new Material(_realisticPlanetShader) { name = "PlanetTextureCarrier_Temp", hideFlags = HideFlags.DontSave };
                        _planetTexCarrierMat.SetTexture("_BaseMap", pAlbedo);
                        _planetTexCarrierMat.SetTexture("_BumpMap", pNormal);
                        _planetTexCarrierMat.SetTexture("_EmissionMap", pEmissive);
                        var builtSurface = BuildSmoothPlanetSurfaceMaterial(_planetTexCarrierMat, body, idx, isCosmosGlb: false);
                        if (builtSurface != null && builtSurface != _planetTexCarrierMat)
                        {
                            planetMat = builtSurface;
                            if (mr != null) mr.sharedMaterial = planetMat;
                        }
                    }
                }
                if (planetMat == null)
                {
                    planetMat = ApplyPlanetPbr2KMaterial(meshObj, idx, isCosmosGlb: false, body.BodyId);
                    var surfaceMat = BuildSmoothPlanetSurfaceMaterial(planetMat, body, idx, isCosmosGlb: false);
                    if (surfaceMat != null && surfaceMat != planetMat)
                    {
                        if (mr != null) mr.sharedMaterial = surfaceMat;
                        SafeDestroy(planetMat);
                        planetMat = surfaceMat;
                    }
                    else if (planetMat != null)
                    {
                        _spaceWorldOwnedMats.Add(planetMat);
                    }
                }

                _planetSpinTargets[body.BodyId] = meshObj.transform;
                BuildPlanetCloudAndAtmosphereLayers(pivot.transform, meshObj.transform, body, idx, isCosmosGlb: false);

                // Anel de órbita de acoplagem / conquista
                var dockRing = BuildRingLine(pivot.transform, "DockingOrbitRing", body.DockingOrbitRadius,
                    new Color(0.32f, 0.84f, 1.00f, 0.42f), 0.16f * 25f);
                _planetDockRings[body.BodyId] = dockRing;
            }

            // Cidades Orbitais / Hubs Galácticos (Vista Cósmica — 4º print: Áurea-Nexo em 3D real com slots Macro Plug-and-Play!)
            BuildAllOrbitalHubs();
            // Planeta Secreto (planet_secret_aether — só spawna quando 5/5 pedaços do Mapa Cósmico foram desbloqueados!)
            SyncSecretPlanetAetherSpawnState();
        }

        private void BuildAllOrbitalHubs()
        {
            if (PhysicsWorld == null || PhysicsWorld.OrbitalHubs == null) return;
            _planetaryMothershipVisual = null;
            ClearMothershipRuntimeMaterials();
            var hubLoader = new PlanetDiscover.Presentation.AureaNexo.AureaNexoAssetSlotLoader();
            for (int i = 0; i < PhysicsWorld.OrbitalHubs.Count; i++)
            {
                var hub = PhysicsWorld.OrbitalHubs[i];
                if (hub == null) continue;

                BuildOrbitPathLine(hub);

                var pivot = new GameObject($"SpaceOrbitalHub_{hub.BodyId}");
                pivot.transform.SetParent(_worldRoot, false);
                pivot.transform.localPosition = ToV3(hub.Position);
                _planetRoots[hub.BodyId] = pivot.transform;

                if (string.Equals(hub.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase))
                {
                    // Base Central Móvel Colossal: 3D real da Nave-Mãe Planetária (ship_anu_ark_planetary.fbx) em escala gigantesca vagando suavemente em órbita!
                    var shipDef = PlayableShipCatalog.Get(SpaceFlightPhysicsWorld.PlanetaryMothershipShipId);
                    var arkVisual = PlayableShipVisualHelper.InstantiateFittedShip(
                        shipDef,
                        pivot.transform,
                        targetRadius: 175f,
                        lockedHologram: false,
                        disableShadows: false,
                        // Lista PRÓPRIA da Nave-Mãe: nunca compartilhar com a lista da nave do jogador, senão o rebuild
                        // dela destrói este material e a Nave-Mãe renderiza MAGENTA (material destruído/ausente).
                        createdMaterialsOut: _mothershipRuntimeMats);
                    arkVisual.name = "PlanetaryMothership_CentralBase_3D";
                    Vector3 initVel = ToV3(hub.Velocity);
                    if (initVel.sqrMagnitude > 0.01f)
                        arkVisual.transform.localRotation = Quaternion.LookRotation(initVel.normalized, Vector3.up);
                    _planetaryMothershipVisual = arkVisual.transform;
                    _mothershipThrusters = MotherShipThrusterVfxController.AttachToPlanetaryMothership(arkVisual, 175f);

                    // Faróis soberanos de acoplagem e brilho de reator da Base Central Colossal
                    var beaconGo = new GameObject("CentralBaseBeaconLight");
                    beaconGo.transform.SetParent(arkVisual.transform, false);
                    beaconGo.transform.localPosition = new Vector3(0f, 68f, 0f);
                    var beaconLight = beaconGo.AddComponent<Light>();
                    beaconLight.type = LightType.Point;
                    beaconLight.color = new Color(0.32f, 0.96f, 0.90f);
                    beaconLight.intensity = 9.5f;
                    beaconLight.range = 540f;

                    var engineGlowGo = new GameObject("CentralBaseEngineLight");
                    engineGlowGo.transform.SetParent(arkVisual.transform, false);
                    engineGlowGo.transform.localPosition = new Vector3(0f, -14f, -178f);
                    var engineLight = engineGlowGo.AddComponent<Light>();
                    engineLight.type = LightType.Point;
                    engineLight.color = _mothershipEngineBaseColor;
                    engineLight.intensity = _mothershipEngineBaseIntensity;
                    engineLight.range = 420f;
                    engineLight.shadows = LightShadows.None;
                    _mothershipEngineLight = engineLight;

                    // Anel duplo soberano ciano-dourado indicando área segura de retorno e Checkpoint!
                    var baseDockRing = BuildRingLine(pivot.transform, "DockingOrbitRing", hub.DockingOrbitRadius,
                        new Color(0.24f, 0.96f, 0.88f, 0.90f), 1.15f);
                    _planetDockRings[hub.BodyId] = baseDockRing;
                    BuildRingLine(pivot.transform, "CentralBaseGoldHaloRing", hub.DockingOrbitRadius * 0.78f,
                        new Color(1.00f, 0.82f, 0.30f, 0.58f), 0.72f);
                    continue;
                }

                // Planeta Confederado Galáctico (Áurea-Nexo — Ecumenópole AAA em escala planetária real com construções 3D visíveis do espaço + atmosfera!)
                var planetSpin = BuildConfederatedGalacticPlanet3D(pivot.transform, hub, hubLoader);
                _planetSpinTargets[hub.BodyId] = planetSpin;

                var dockRing = BuildRingLine(pivot.transform, "DockingOrbitRing", hub.DockingOrbitRadius,
                    new Color(0.98f, 0.82f, 0.34f, 0.82f), 0.18f * 25f);
                _planetDockRings[hub.BodyId] = dockRing;
            }
        }

        /// <summary>
        /// Garante que o planeta realmente aparece: raio medido sano (senão troca por esfera com o mesmo material),
        /// renderers ligados, na layer do pivô e sem culling por oclusão dinâmica.
        /// Antes Terra Nova podia sair sem nenhum renderer visível e só restava o prompt de órbita.
        /// </summary>
        private GameObject EnsurePlanetRenderable(GameObject meshObj, Transform pivot, CelestialBodyPhysicsState body, Material mat)
        {
            float measured = MeasureRendererRadius(meshObj);
            if (!PlanetVisualRules.IsRenderedRadiusSane(measured, body.SurfaceRadius))
            {
                Debug.LogWarning($"[SpaceFlight3D] Planeta {body.BodyId} com raio visual {measured:0.0} (esperado {body.SurfaceRadius:0.0}); recriando como esfera.");
                if (meshObj != null) SafeDestroy(meshObj);
                meshObj = CreateMeshVisualObject(
                    $"PlanetFallbackSphere_{body.BodyId}",
                    pivot,
                    GetOrCreateCachedSmoothSphereMesh(48, 32),
                    mat);
                meshObj.transform.localPosition = Vector3.zero;
                meshObj.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f);
            }

            foreach (var r in meshObj.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                r.forceRenderingOff = false;
                r.allowOcclusionWhenDynamic = false;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (mat != null && r.sharedMaterial != mat) r.sharedMaterial = mat;
                r.gameObject.layer = pivot.gameObject.layer;
            }
            meshObj.SetActive(true);
            return meshObj;
        }

        /// <summary>Raio visual a partir dos meshes (independe de o mundo estar ativo/inativo na hora da montagem).</summary>
        private static float MeasureRendererRadius(GameObject root)
        {
            if (root == null) return 0f;
            float best = 0f;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<Renderer>();
                if (mr == null) continue;
                Vector3 e = mf.sharedMesh.bounds.extents;
                Vector3 s = mf.transform.lossyScale;
                float r = Mathf.Max(Mathf.Abs(e.x * s.x), Mathf.Max(Mathf.Abs(e.y * s.y), Mathf.Abs(e.z * s.z)));
                if (r > best) best = r;
            }
            return best;
        }

        private static void LoadPlanetPbrTextures(
            int idx,
            bool isCosmosGlb,
            string bodyId,
            out Texture2D albedo,
            out Texture2D normal,
            out Texture2D emissive)
        {
            bool isCampaignPlanet = idx >= 1 && idx <= 11;
            string cosmosTexPrefix = idx == 26
                ? "Textures/Planets/Cosmos/planet_cosmos_jupiter"
                : $"Textures/Planets/Cosmos/planet_cosmos_{idx:00}";
            int legacyIdx = ((idx - 1) % 11) + 1;

            bool legacySet = isCampaignPlanet || PlanetVisualRules.UsesLegacyTextureSet(bodyId, isCosmosGlb);
            var legacyAlbedo = Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_albedo")
                            ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_tex");
            albedo = (legacySet ? legacyAlbedo : null)
                  ?? Resources.Load<Texture2D>($"{cosmosTexPrefix}_albedo")
                  ?? legacyAlbedo;
            normal = (legacySet ? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_normal") : null)
                  ?? Resources.Load<Texture2D>($"{cosmosTexPrefix}_normal")
                  ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_normal");
            emissive = (legacySet ? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_emissive") : null)
                    ?? Resources.Load<Texture2D>($"{cosmosTexPrefix}_emissive")
                    ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_emissive");
        }

        private Material ApplyPlanetPbr2KMaterial(GameObject planetObj, int idx, bool isCosmosGlb, string bodyId)
        {
            EnsureHeavyAssetsLoaded();
            LoadPlanetPbrTextures(idx, isCosmosGlb, bodyId, out var albedo, out var normal, out var emissive);

            Material mat;
            // Modelos planet_cosmos_* possuem UVs próprias do GLB original -> usar URP/Lit para exibir 100% das texturas reais!
            // Modelos legados/esferas usam PD_RealisticPlanet com _SunWorldPos sincronizado ao Sol central em tempo real.
            if (!isCosmosGlb && _realisticPlanetShader != null && _realisticPlanetShader.isSupported && albedo != null)
            {
                mat = new Material(_realisticPlanetShader);
                mat.SetTexture("_BaseMap", albedo);
                if (normal != null) mat.SetTexture("_BumpMap", normal);
                if (emissive != null) mat.SetTexture("_EmissionMap", emissive);
                if (_cloudsTex != null) mat.SetTexture("_CloudMap", _cloudsTex);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_BumpScale", 0.9f);
                mat.SetFloat("_CloudOpacity", 0.22f);
                mat.SetFloat("_AmbientSpace", PlanetVisualRules.AmbientFor(bodyId));
                mat.SetFloat("_AtmosphereIntensity", 0.45f);
                Vector3 sunPos = _sunCoreTransform != null
                    ? _sunCoreTransform.position
                    : (_worldRoot != null ? _worldRoot.position : SpaceOriginOffset);
                mat.SetVector(SunWorldPosShaderId, new Vector4(sunPos.x, sunPos.y, sunPos.z, 1f));
            }
            else
            {
                var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? _litTemplate?.shader ?? Shader.Find("Standard");
                mat = litShader != null ? new Material(litShader) : new Material(_litTemplate);
                if (albedo != null)
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.SetTexture("_MainTex", albedo);
                    mat.SetColor("_BaseColor", Color.white);
                }
                else
                {
                    mat.SetColor("_BaseColor", Color.HSVToRGB((idx * 0.137f) % 1f, 0.48f, 0.78f));
                }
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (emissive != null)
                {
                    mat.SetTexture("_EmissionMap", emissive);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.white * 1.15f);
                }
                mat.SetFloat("_Smoothness", 0.24f);
                mat.SetFloat("_Metallic", 0.05f);
            }

            foreach (var r in planetObj.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
            return mat;
        }

        private void BuildOrbitPathLine(CelestialBodyPhysicsState body)
        {
            var lineGo = new GameObject($"OrbitPath_{body.BodyId}");
            lineGo.transform.SetParent(_worldRoot, false);
            var lr = lineGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.textureMode = LineTextureMode.Stretch;
            lr.widthMultiplier = Mathf.Lerp(0.85f, 2.4f, Mathf.Clamp01(body.SemiMajorAxis / 18000f));
            lr.material = _orbitLineMat ?? _lineMat;

            bool isFirstBase = string.Equals(body.BodyId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);
            bool isConfederatedCapital = string.Equals(body.BodyId, PlanetDiscover.Core.World.AureaNexoWorldData.HubBodyId, StringComparison.OrdinalIgnoreCase);
            Color c = isConfederatedCapital
                ? new Color(1.00f, 0.86f, 0.42f, 0.36f)
                : isFirstBase
                    ? new Color(0.98f, 0.80f, 0.34f, 0.28f)
                    : new Color(0.30f, 0.72f, 1.00f, 0.16f);
            lr.startColor = c;
            lr.endColor = c;

            const int segs = 144;
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float eccAnom = (i / (float)segs) * Mathf.PI * 2f;
                CosmicVec3 pt = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(
                    body.SemiMajorAxis,
                    body.Eccentricity,
                    body.InclinationDeg,
                    body.LongitudeOfAscendingNodeDeg,
                    body.ArgumentOfPeriapsisDeg,
                    eccAnom);
                lr.SetPosition(i, ToV3(pt));
            }
        }

        private void BuildAsteroidBelt()
        {
            var beltRoot = new GameObject("AsteroidBelt3D").transform;
            beltRoot.SetParent(_worldRoot, false);

            var variants = BuildAsteroidPbrVariants();
            if (variants.Count == 0)
            {
                var fallbackMat = new Material(_litTemplate);
                fallbackMat.SetColor("_BaseColor", new Color(0.36f, 0.33f, 0.31f));
                fallbackMat.SetFloat("_Smoothness", 0.18f);
                fallbackMat.enableInstancing = true;
                _spaceWorldOwnedMats.Add(fallbackMat);
                variants.Add((GetOrCreateCachedSmoothSphereMesh(12, 8), fallbackMat, 1f));
            }

            var rng = new System.Random(91337);
            for (int i = 0; i < PhysicsWorld.Asteroids.Count; i++)
            {
                var ast = PhysicsWorld.Asteroids[i];
                var v = variants[i % variants.Count];
                var go = CreateMeshVisualObject($"Asteroid_{ast.AsteroidId}", beltRoot, v.mesh, v.mat);
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.allowOcclusionWhenDynamic = false;
                }
                go.transform.localPosition = ToV3(ast.Position);
                // Normaliza pelo raio real do FBX escolhido para manter proporção física consistente entre variantes
                float baseScale = ast.Radius * v.invMaxExtent;
                go.transform.localScale = new Vector3(
                    baseScale * (1.20f + (float)rng.NextDouble() * 0.65f),
                    baseScale * (0.95f + (float)rng.NextDouble() * 0.55f),
                    baseScale * (1.15f + (float)rng.NextDouble() * 0.65f));
                go.transform.localRotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 360f,
                    (float)rng.NextDouble() * 360f,
                    (float)rng.NextDouble() * 360f);
                _asteroidTransforms.Add(go.transform);
            }
        }

        private List<(Mesh mesh, Material mat, float invMaxExtent)> BuildAsteroidPbrVariants()
        {
            var variants = new List<(Mesh mesh, Material mat, float invMaxExtent)>(7);
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? _litTemplate?.shader
                            ?? Shader.Find("Standard");

            // Variante 0: rocha vulcânica escura texturizada com normal map real (GPU Instancing ativo)
            var rockPrefab = Resources.Load<GameObject>("Models/SpaceCombat/space_comet_black_rock")
                          ?? Resources.Load<GameObject>("Models/Stage01Props/prop_basalt_boulder");
            if (rockPrefab != null && TryExtractPrimaryMesh(rockPrefab, out Mesh rockMesh, out float rockInvExt))
            {
                var rockMat = CreateAsteroidInstancedPbrMaterial(
                    litShader,
                    "Mat_BeltRock_Obsidian",
                    Resources.Load<Texture2D>("Textures/VFX/vfx_comet_black_rock_albedo"),
                    Resources.Load<Texture2D>("Textures/VFX/vfx_comet_black_rock_normal"),
                    null,
                    new Color(0.62f, 0.58f, 0.56f, 1f),
                    metallic: 0.08f,
                    smoothness: 0.24f,
                    bumpScale: 1.35f);
                if (rockMat != null)
                    variants.Add((rockMesh, rockMat, rockInvExt));
            }

            // Variantes 1..6: destroços e fragmentos rochosos/metálicos PBR reais (space_debris_10..20)
            int[] debrisIds = { 10, 12, 14, 16, 18, 20 };
            Color[] debrisTints =
            {
                new Color(0.76f, 0.72f, 0.68f, 1f),
                new Color(0.64f, 0.68f, 0.74f, 1f),
                new Color(0.80f, 0.68f, 0.58f, 1f),
                new Color(0.60f, 0.64f, 0.70f, 1f),
                new Color(0.74f, 0.68f, 0.64f, 1f),
                new Color(0.68f, 0.72f, 0.78f, 1f)
            };

            for (int idx = 0; idx < debrisIds.Length; idx++)
            {
                int idNum = debrisIds[idx];
                var prefab = Resources.Load<GameObject>($"Models/SpaceCombat/Debris/space_debris_{idNum:00}");
                if (prefab == null || !TryExtractPrimaryMesh(prefab, out Mesh debrisMesh, out float invExt))
                    continue;

                string texBase = $"Textures/SpaceCombat/Debris/space_debris_{idNum:00}";
                var mat = CreateAsteroidInstancedPbrMaterial(
                    litShader,
                    $"Mat_BeltDebris_{idNum:00}",
                    Resources.Load<Texture2D>($"{texBase}_albedo"),
                    Resources.Load<Texture2D>($"{texBase}_normal"),
                    Resources.Load<Texture2D>($"{texBase}_metallic_smoothness"),
                    debrisTints[idx],
                    metallic: 0.42f,
                    smoothness: 0.46f,
                    bumpScale: 1.15f);
                if (mat != null)
                    variants.Add((debrisMesh, mat, invExt));
            }

            return variants;
        }

        private static bool TryExtractPrimaryMesh(GameObject prefab, out Mesh mesh, out float invMaxExtent)
        {
            mesh = null;
            invMaxExtent = 1f;
            if (prefab == null) return false;

            Mesh bestMesh = null;
            float bestExtent = 0f;
            var mfs = prefab.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                var candidate = mfs[i] != null ? mfs[i].sharedMesh : null;
                if (candidate == null) continue;
                var ext = candidate.bounds.extents;
                float maxExt = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
                if (maxExt > bestExtent)
                {
                    bestExtent = maxExt;
                    bestMesh = candidate;
                }
            }

            if (bestMesh == null || bestExtent <= 0.0001f) return false;
            mesh = bestMesh;
            invMaxExtent = Mathf.Clamp(1.0f / bestExtent, 0.02f, 200f);
            return true;
        }

        private Material CreateAsteroidInstancedPbrMaterial(
            Shader litShader,
            string matName,
            Texture2D albedo,
            Texture2D normal,
            Texture2D metalSmooth,
            Color tint,
            float metallic,
            float smoothness,
            float bumpScale)
        {
            if (litShader == null) return null;
            var mat = new Material(litShader) { name = matName, enableInstancing = true };
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metalSmooth != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metalSmooth);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            _spaceWorldOwnedMats.Add(mat);
            return mat;
        }

        private void BuildAmbientOrbitalLandmarksAndNebulae()
        {
            var ambientRoot = new GameObject("AmbientCosmicLandmarks3D").transform;
            ambientRoot.SetParent(_worldRoot, false);

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                              ?? Shader.Find("Sprites/Default")
                              ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");

            // 1) Nebulosas 3D distantes sutis (camada de profundidade espacial sem saturar bloom)
            var nebulaPrefab = Resources.Load<GameObject>("Models/Cosmic/cosmic_nebula_3d");
            if (nebulaPrefab != null && unlitShader != null)
            {
                Color[] nebulaColors =
                {
                    new Color(0.20f, 0.48f, 0.85f, 0.085f),
                    new Color(0.46f, 0.24f, 0.78f, 0.075f),
                    new Color(0.16f, 0.62f, 0.72f, 0.080f),
                    new Color(0.76f, 0.42f, 0.22f, 0.065f),
                    new Color(0.28f, 0.36f, 0.82f, 0.080f),
                    new Color(0.58f, 0.26f, 0.68f, 0.070f)
                };

                var nebRng = new System.Random(51903);
                for (int i = 0; i < nebulaColors.Length; i++)
                {
                    float ang = (i / (float)nebulaColors.Length) * Mathf.PI * 2f + 0.35f;
                    float dist = 14200f + (float)nebRng.NextDouble() * 5200f;
                    float y = ((i % 2 == 0) ? 1f : -1f) * (1200f + (float)nebRng.NextDouble() * 2400f);
                    var go = Instantiate(nebulaPrefab, ambientRoot);
                    go.name = $"AmbientNebula_{i:00}";
                    go.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, y, Mathf.Sin(ang) * dist);
                    go.transform.localRotation = Quaternion.Euler(
                        (float)nebRng.NextDouble() * 60f - 30f,
                        (float)nebRng.NextDouble() * 360f,
                        (float)nebRng.NextDouble() * 40f - 20f);
                    float scale = 1900f + (float)nebRng.NextDouble() * 1400f;
                    go.transform.localScale = Vector3.one * scale;
                    foreach (var c in go.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);

                    var nMat = CreateAdditiveAmbientPropMaterial(unlitShader, $"Mat_AmbientNebula_{i:00}", nebulaColors[i]);
                    ApplyAmbientPropMaterial(go, nMat);
                    _ambientPropRotators.Add((go.transform, Vector3.up, 0.35f + (i % 3) * 0.18f));
                }
            }

            // 2) Marcos orbitais sutis nos vãos abertos entre órbitas planetárias (cristais de névoa e sifões quânticos)
            var mistPrefab = Resources.Load<GameObject>("Models/SpaceProps/space_crystal_mist_emitter");
            var siphonPrefab = Resources.Load<GameObject>("Models/SpaceProps/space_quantum_siphon");
            if ((mistPrefab != null || siphonPrefab != null) && unlitShader != null)
            {
                var orbitRadii = new List<float>(PhysicsWorld.Bodies.Count + (PhysicsWorld.OrbitalHubs != null ? PhysicsWorld.OrbitalHubs.Count : 0));
                for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
                {
                    var b = PhysicsWorld.Bodies[i];
                    if (b != null && !b.IsStar && b.SemiMajorAxis > 0f) orbitRadii.Add(b.SemiMajorAxis);
                }
                if (PhysicsWorld.OrbitalHubs != null)
                {
                    for (int i = 0; i < PhysicsWorld.OrbitalHubs.Count; i++)
                    {
                        var h = PhysicsWorld.OrbitalHubs[i];
                        if (h != null && h.SemiMajorAxis > 0f) orbitRadii.Add(h.SemiMajorAxis);
                    }
                }
                orbitRadii.Sort();

                var mistMat = mistPrefab != null
                    ? CreateAdditiveAmbientPropMaterial(unlitShader, "Mat_AmbientCrystalMistGap", new Color(0.24f, 0.88f, 0.96f, 0.14f))
                    : null;
                var siphonMat = siphonPrefab != null
                    ? CreateAdditiveAmbientPropMaterial(unlitShader, "Mat_AmbientQuantumSiphonGap", new Color(0.46f, 0.68f, 1.00f, 0.24f))
                    : null;

                var gapRng = new System.Random(62819);
                int placed = 0;
                for (int g = 0; g + 1 < orbitRadii.Count && placed < 8; g++)
                {
                    float gap = orbitRadii[g + 1] - orbitRadii[g];
                    if (gap < 480f) continue;

                    float midR = 0.5f * (orbitRadii[g] + orbitRadii[g + 1]);
                    float ang = (placed * 1.93f) + (float)(gapRng.NextDouble() * 0.45);
                    float y = ((placed % 2 == 0) ? 1f : -1f) * (120f + (float)gapRng.NextDouble() * 240f);
                    bool useMist = (placed % 2 == 0 && mistPrefab != null) || siphonPrefab == null;
                    var prefab = useMist ? mistPrefab : siphonPrefab;
                    if (prefab == null) continue;

                    var anchor = new GameObject(useMist ? $"OrbitalGapCrystalMist_{placed:00}" : $"OrbitalGapQuantumSiphon_{placed:00}");
                    anchor.transform.SetParent(ambientRoot, false);
                    anchor.transform.localPosition = new Vector3(Mathf.Cos(ang) * midR, y, Mathf.Sin(ang) * midR);
                    anchor.transform.localRotation = Quaternion.Euler(
                        (float)gapRng.NextDouble() * 30f - 15f,
                        (float)gapRng.NextDouble() * 360f,
                        (float)gapRng.NextDouble() * 30f - 15f);

                    var prop = Instantiate(prefab, anchor.transform);
                    prop.name = "Mesh";
                    prop.transform.localPosition = Vector3.zero;
                    prop.transform.localRotation = Quaternion.identity;
                    foreach (var c in prop.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);

                    float targetRadius = useMist ? (46f + (float)gapRng.NextDouble() * 32f) : (28f + (float)gapRng.NextDouble() * 18f);
                    FitAndCenterVisualModel(prop, targetRadius);
                    ApplyAmbientPropMaterial(prop, useMist ? mistMat : siphonMat);
                    _ambientPropRotators.Add((anchor.transform, new Vector3(0.15f, 1f, 0.1f).normalized, useMist ? 2.6f : 5.2f));
                    placed++;
                }
            }
        }

        private Material CreateAdditiveAmbientPropMaterial(Shader shader, string name, Color tintAlpha)
        {
            var mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tintAlpha);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tintAlpha);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("SHADOWCASTER", false);
            mat.renderQueue = (int)RenderQueue.Transparent + 2;
            _spaceWorldOwnedMats.Add(mat);
            return mat;
        }

        private static void ApplyAmbientPropMaterial(GameObject root, Material mat)
        {
            if (root == null || mat == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.allowOcclusionWhenDynamic = false;
            }
        }

        private void BuildSpaceSkyDome()
        {
            var skyShader = Resources.Load<Shader>("Shaders/Environment/PD_DeepSpaceSkyDome")
                         ?? Shader.Find("PlanetDiscover/Environment/DeepSpaceSkyDome");
            var skyTex = Resources.Load<Texture2D>("Textures/PBR/sky_cosmic_night");

            Material domeMat;
            if (skyShader != null)
            {
                domeMat = new Material(skyShader);
                if (skyTex != null) domeMat.SetTexture("_BaseMap", skyTex);
                domeMat.SetColor("_Tint", new Color(0.76f, 0.84f, 1.0f, 1f));
                domeMat.SetFloat("_Exposure", 1.18f);
                domeMat.SetFloat("_StarIntensity", 1.55f);
            }
            else
            {
                var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
                domeMat = new Material(unlit);
                if (skyTex != null) domeMat.SetTexture("_BaseMap", skyTex);
                domeMat.SetColor("_BaseColor", new Color(0.06f, 0.08f, 0.16f, 1f));
                domeMat.SetInt("_Cull", (int)CullMode.Front);
            }
            _spaceWorldOwnedMats.Add(domeMat);

            var dome = CreateMeshVisualObject("DeepSpaceSkyDome3D", _worldRoot, GetOrCreateCachedSmoothSphereMesh(64, 40), domeMat);
            dome.transform.localPosition = Vector3.zero;
            dome.transform.localScale = Vector3.one * 28000f;
            _spaceSkyDome = dome.transform;
        }

        private void BuildSpaceLighting()
        {
            // Luz direcional solar principal alinhada dinamicamente à direção real do Sol em SyncAllVisuals
            var keyGo = new GameObject("SpaceDirectionalKeyLight");
            keyGo.transform.SetParent(_worldRoot, false);
            keyGo.transform.localRotation = Quaternion.Euler(28f, -35f, 0f);
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1.00f, 0.96f, 0.88f);
            key.intensity = 1.25f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.72f;
            key.shadowBias = 0.05f;
            key.shadowNormalBias = 0.40f;
            key.shadowResolution = LightShadowResolution.Medium;
            _spaceKeyLightTransform = keyGo.transform;

            // Luz de contorno fria cósmica no lado oposto para silhuetas nítidas das naves e planetas
            var rimGo = new GameObject("SpaceDirectionalRimLight");
            rimGo.transform.SetParent(_worldRoot, false);
            rimGo.transform.localRotation = Quaternion.Euler(-22f, 145f, 0f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(0.42f, 0.68f, 1.00f);
            rim.intensity = 0.65f;
            rim.shadows = LightShadows.None;
            _spaceRimLightTransform = rimGo.transform;
        }

        private void BuildDeepStarfield()
        {
            var starsRoot = new GameObject("DeepStarfield3D").transform;
            starsRoot.SetParent(_worldRoot, false);
            _deepStarsRoot = starsRoot; // segue a câmera (como o sky dome) para o céu estrelado cobrir o mapa inteiro

            // Campo estelar AAA em partículas billboard com textura radial circular suave (ZERO quadrados brancos pixelados!)
            var psGo = new GameObject("DeepStarfield3D_SoftGlow");
            psGo.transform.SetParent(starsRoot, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 960;
            main.startSpeed = 0f;
            main.startLifetime = float.MaxValue;

            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.enabled = false;

            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.sharedMaterial = CreateCosmicParticleMaterial(mode: 0f, spikeStrength: 0.35f, coreBoost: 1.65f, flowSpeed: 0f, name: "AAA_DeepStarfieldMat")
                                 ?? SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                pr.minParticleSize = 0.0014f;
                pr.maxParticleSize = 0.0095f;
            }

            Color[] palette =
            {
                new Color(0.94f, 0.97f, 1.00f, 0.95f),
                new Color(0.62f, 0.88f, 1.00f, 0.90f),
                new Color(1.00f, 0.90f, 0.68f, 0.92f),
                new Color(0.84f, 0.78f, 1.00f, 0.82f)
            };

            const int starCount = 900;
            var stars = new ParticleSystem.Particle[starCount];
            var rng = new System.Random(42069);
            for (int i = 0; i < starCount; i++)
            {
                double u = rng.NextDouble() * 2.0 - 1.0;
                double theta = rng.NextDouble() * Math.PI * 2.0;
                double s = Math.Sqrt(Math.Max(0.0, 1.0 - u * u));
                float radius = 13500f + (float)rng.NextDouble() * 7500f;
                Vector3 pos = new Vector3((float)(s * Math.Cos(theta)), (float)u, (float)(s * Math.Sin(theta))) * radius;

                Color c = palette[i % palette.Length];
                float brightness = 0.55f + (float)rng.NextDouble() * 0.45f;
                stars[i] = new ParticleSystem.Particle
                {
                    position = pos,
                    velocity = Vector3.zero,
                    startSize = 55f + (float)rng.NextDouble() * 110f,
                    startColor = new Color(c.r * brightness, c.g * brightness, c.b * brightness, c.a),
                    startLifetime = 100000f,
                    remainingLifetime = 100000f
                };
            }
            ps.SetParticles(stars, starCount);
            ps.Pause();
        }

        private string ResolveActivePlayerShipId()
        {
            if (!string.IsNullOrWhiteSpace(_builtPlayerShipId))
                return _builtPlayerShipId;
            if (_session != null)
            {
                var active = _session.GetActivePilotShip();
                if (active != null && !string.IsNullOrWhiteSpace(active.ShipId))
                    return active.ShipId;
            }
            return PlayableShipCatalog.DefaultShipId;
        }

        public void EnsureActivePlayerShipVisualSynced()
        {
            if (_shipVisualPivot == null) return;
            var active = (_session != null
                ? _session.GetActivePilotShip()
                : null) ?? PlayableShipCatalog.Get(PlayableShipCatalog.SovereignShipId);
            string desiredShipId = !string.IsNullOrWhiteSpace(active.ShipId)
                ? active.ShipId
                : PlayableShipCatalog.DefaultShipId;

            bool visualMatches = _playerShipVisualGo != null
                && string.Equals(_builtPlayerShipId, desiredShipId, StringComparison.OrdinalIgnoreCase);

            if (!visualMatches)
            {
                if (_playerShipVisualGo != null)
                {
                    _playerArkThrusters?.DisposeRuntimeResources();
                    _playerArkThrusters = null;
                    ClearCustomShipThrusters();
                    SafeDestroy(_playerShipVisualGo);
                    _playerShipVisualGo = null;
                }
                ClearPlayerShipRuntimeMaterials();

                _builtPlayerShipId = desiredShipId;
                _playerShipVisualGo = PlayableShipVisualHelper.InstantiateFittedShip(
                    active,
                    _shipVisualPivot,
                    targetRadius: active.FlightVisualRadius,
                    lockedHologram: false,
                    disableShadows: false,
                    createdMaterialsOut: _playerShipRuntimeMats);

                if (_shipEngineLight != null)
                {
                    var palette = ShipNozzleProfileCatalog.ResolvePalette(desiredShipId);
                    _shipEngineLight.color = NormalizePaletteRgb(palette.LightColor);
                }

                RecalibrateShipMuzzlesAndThrustersToBounds();
            }

            if (_dualLaserVfx != null)
            {
                var currentStyle = _dualLaserVfx.ActiveStyle;
                if (!visualMatches
                    || currentStyle == null
                    || !string.Equals(currentStyle.ShipId, desiredShipId, StringComparison.OrdinalIgnoreCase))
                {
                    var style = PlayableShipCatalog.ResolveLaserStyle(desiredShipId);
                    if (!visualMatches
                        || currentStyle == null
                        || !string.Equals(currentStyle.ShipId, style.ShipId, StringComparison.OrdinalIgnoreCase))
                    {
                        _dualLaserVfx.ApplyShipLaserStyle(style);
                    }
                }
            }
        }

        /// <summary>
        /// Alinha dinamicamente os canhões laser (via offsets normalizados de <see cref="PlayableShipLaserStyle"/>)
        /// e os 4 propulsores/trilhas aos bounds do modelo 3D da nave ativa, eliminando tiros no ar fora do casco
        /// e jatos tortos/deslocados.
        /// </summary>
        private void RecalibrateShipMuzzlesAndThrustersToBounds()
        {
            if (_shipVisualPivot == null || _playerShipVisualGo == null) return;

            string activeShipId = ResolveActivePlayerShipId();
            var activeDef = PlayableShipCatalog.Get(activeShipId);
            var laserStyle = PlayableShipCatalog.ResolveLaserStyle(activeShipId);

            bool hasBounds = false;
            Bounds localBounds = default;
            Matrix4x4 worldToPivot = _shipVisualPivot.worldToLocalMatrix;

            var meshFilters = _playerShipVisualGo.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var r = mf.GetComponent<Renderer>();
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, mf.sharedMesh.bounds, worldToPivot * mf.transform.localToWorldMatrix);
            }

            var skinned = _playerShipVisualGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, smr.sharedMesh.bounds, worldToPivot * smr.transform.localToWorldMatrix);
            }

            Vector3 minL = localBounds.min;
            Vector3 center = localBounds.center;
            Vector3 ext = localBounds.extents;
            if (!hasBounds || ext.x < 0.2f || ext.z < 0.2f)
            {
                float fallbackRadius = activeDef != null ? Mathf.Max(1.0f, activeDef.FlightVisualRadius) : 3.25f;
                float fallbackX = Mathf.Max(0.35f, fallbackRadius * Mathf.Abs(laserStyle.MuzzleXNorm));
                float fallbackY = fallbackRadius * 0.45f * laserStyle.MuzzleYNorm;
                float fallbackZ = fallbackRadius * laserStyle.MuzzleZNorm;
                if (fallbackZ < 0.25f)
                    fallbackZ = Mathf.Max(0.5f, LeftLaserMuzzleOffset.z * (fallbackRadius / 3.25f));
                if (_leftLaserMuzzle != null)
                    _leftLaserMuzzle.localPosition = new Vector3(-fallbackX, fallbackY, fallbackZ);
                if (_rightLaserMuzzle != null)
                    _rightLaserMuzzle.localPosition = new Vector3(fallbackX, fallbackY, fallbackZ);

                if (_shipThruster != null)          _shipThruster.transform.localPosition = CenterMainNozzleOffset;
                if (_shipThrusterLower != null)     _shipThrusterLower.transform.localPosition = CenterLowerNozzleOffset;
                if (_shipThrusterPort != null)      _shipThrusterPort.transform.localPosition = PortRearNozzleOffset;
                if (_shipThrusterStarboard != null) _shipThrusterStarboard.transform.localPosition = StarboardRearNozzleOffset;

                if (_shipTrail != null)          _shipTrail.transform.localPosition = CenterMainNozzleOffset + new Vector3(0f, 0f, -0.05f);
                if (_shipTrailLower != null)     _shipTrailLower.transform.localPosition = CenterLowerNozzleOffset + new Vector3(0f, 0f, -0.05f);
                if (_shipTrailPort != null)      _shipTrailPort.transform.localPosition = PortRearNozzleOffset + new Vector3(0f, 0f, -0.05f);
                if (_shipTrailStarboard != null) _shipTrailStarboard.transform.localPosition = StarboardRearNozzleOffset + new Vector3(0f, 0f, -0.05f);
                if (_shipEngineLight != null)    _shipEngineLight.transform.localPosition = new Vector3(0f, 0.14f, -3.45f);
                SyncPlayerArkThrusterMode(activeShipId, activeDef);
                return;
            }

            // Canhões gêmeos calibrados por nave pelos offsets normalizados de PlayableShipLaserStyle sobre bounds reais
            float wingCannonX = Mathf.Max(0.25f, ext.x * Mathf.Abs(laserStyle.MuzzleXNorm));
            float wingCannonY = center.y + ext.y * laserStyle.MuzzleYNorm;
            float wingCannonZ = center.z + ext.z * laserStyle.MuzzleZNorm;
            if (_leftLaserMuzzle != null)
                _leftLaserMuzzle.localPosition = new Vector3(center.x - wingCannonX, wingCannonY, wingCannonZ);
            if (_rightLaserMuzzle != null)
                _rightLaserMuzzle.localPosition = new Vector3(center.x + wingCannonX, wingCannonY, wingCannonZ);

            // Preserva os 4 bocais traseiros exatos medidos em ship_cosmic_base.fbx; usa heurística por bounds apenas para malhas genéricas
            bool isMeasuredCosmicBase =
                string.Equals(activeShipId, "ship_cosmic_base", StringComparison.OrdinalIgnoreCase)
                || (activeDef != null
                    && !string.IsNullOrEmpty(activeDef.ModelResourcePath)
                    && activeDef.ModelResourcePath.IndexOf("ship_cosmic_base", StringComparison.OrdinalIgnoreCase) >= 0);

            Vector3 upperNozzle;
            Vector3 lowerNozzle;
            Vector3 portNozzle;
            Vector3 stbdNozzle;
            Vector3 engineLightPos;
            if (isMeasuredCosmicBase)
            {
                float measuredScale = activeDef != null && activeDef.FlightVisualRadius > 0.1f
                    ? activeDef.FlightVisualRadius / 3.25f
                    : 1f;
                upperNozzle = CenterMainNozzleOffset * measuredScale;
                lowerNozzle = CenterLowerNozzleOffset * measuredScale;
                portNozzle = PortRearNozzleOffset * measuredScale;
                stbdNozzle = StarboardRearNozzleOffset * measuredScale;
                engineLightPos = new Vector3(0f, 0.14f, -3.45f) * measuredScale;
            }
            else
            {
                float rearZ = minL.z + Mathf.Min(0.12f, ext.z * 0.06f);
                float nozzleSideX = ext.x * 0.24f;
                upperNozzle = new Vector3(center.x, center.y + ext.y * 0.12f, rearZ);
                lowerNozzle = new Vector3(center.x, center.y - ext.y * 0.10f, rearZ);
                portNozzle = new Vector3(center.x - nozzleSideX, center.y, rearZ + ext.z * 0.05f);
                stbdNozzle = new Vector3(center.x + nozzleSideX, center.y, rearZ + ext.z * 0.05f);
                engineLightPos = new Vector3(center.x, center.y, rearZ - 0.30f);
            }

            if (_shipThruster != null)          _shipThruster.transform.localPosition = upperNozzle;
            if (_shipThrusterLower != null)     _shipThrusterLower.transform.localPosition = lowerNozzle;
            if (_shipThrusterPort != null)      _shipThrusterPort.transform.localPosition = portNozzle;
            if (_shipThrusterStarboard != null) _shipThrusterStarboard.transform.localPosition = stbdNozzle;

            if (_shipTrail != null)          _shipTrail.transform.localPosition = upperNozzle + new Vector3(0f, 0f, -0.05f);
            if (_shipTrailLower != null)     _shipTrailLower.transform.localPosition = lowerNozzle + new Vector3(0f, 0f, -0.05f);
            if (_shipTrailPort != null)      _shipTrailPort.transform.localPosition = portNozzle + new Vector3(0f, 0f, -0.05f);
            if (_shipTrailStarboard != null) _shipTrailStarboard.transform.localPosition = stbdNozzle + new Vector3(0f, 0f, -0.05f);
            if (_shipEngineLight != null)    _shipEngineLight.transform.localPosition = engineLightPos;

            if (_hullDamageRigRoot != null)
            {
                float dmgScale = activeDef != null && activeDef.FlightVisualRadius > 0.1f
                    ? Mathf.Max(0.8f, activeDef.FlightVisualRadius / 3.25f)
                    : 1f;
                _hullDamageRigRoot.localScale = Vector3.one * dmgScale;
            }

            SyncPlayerArkThrusterMode(activeShipId, activeDef);
        }

        private void SyncPlayerArkThrusterMode(string activeShipId, PlayableShipDefinition activeDef)
        {
            bool isPlayerArk = string.Equals(
                activeShipId,
                SpaceFlightPhysicsWorld.PlanetaryMothershipShipId,
                StringComparison.OrdinalIgnoreCase);
            bool isMeasuredCosmicBase =
                string.Equals(activeShipId, "ship_sovereign_cosmic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(activeShipId, "ship_cosmic_base", StringComparison.OrdinalIgnoreCase)
                || (activeDef != null
                    && !string.IsNullOrEmpty(activeDef.ModelResourcePath)
                    && activeDef.ModelResourcePath.IndexOf("ship_cosmic_base", StringComparison.OrdinalIgnoreCase) >= 0);

            if (isPlayerArk && _playerShipVisualGo != null)
            {
                ClearCustomShipThrusters();
                float arkRadius = activeDef != null ? Mathf.Max(1f, activeDef.FlightVisualRadius) : 14.50f;
                GameObject arkVisualGo = _playerShipVisualGo;
                if (_playerArkThrusters == null || _playerArkThrusters.transform.parent != arkVisualGo.transform)
                {
                    _playerArkThrusters?.DisposeRuntimeResources();
                    _playerArkThrusters = MotherShipThrusterVfxController.AttachToPlanetaryMothership(arkVisualGo, arkRadius);
                    if (_playerArkThrusters != null)
                        _playerArkThrusters.ExternalStepDriven = true;
                }

                if (_shipThruster != null) _shipThruster.gameObject.SetActive(false);
                if (_shipThrusterLower != null) _shipThrusterLower.gameObject.SetActive(false);
                if (_shipThrusterPort != null) _shipThrusterPort.gameObject.SetActive(false);
                if (_shipThrusterStarboard != null) _shipThrusterStarboard.gameObject.SetActive(false);
                SetPlayerTrailEnabled(_shipTrail, false);
                SetPlayerTrailEnabled(_shipTrailLower, false);
                SetPlayerTrailEnabled(_shipTrailPort, false);
                SetPlayerTrailEnabled(_shipTrailStarboard, false);
                if (_shipEngineLight != null) _shipEngineLight.enabled = false;
                return;
            }

            if (_playerArkThrusters != null)
            {
                _playerArkThrusters.DisposeRuntimeResources();
                _playerArkThrusters = null;
            }

            ShipPropulsionProfile customProfile = (!isMeasuredCosmicBase && _playerShipVisualGo != null)
                ? ShipNozzleProfileCatalog.Get(activeShipId)
                : null;
            bool useCustomNozzles = !isMeasuredCosmicBase
                && _playerShipVisualGo != null
                && customProfile != null
                && customProfile.Nozzles != null
                && customProfile.Nozzles.Count > 0;

            if (useCustomNozzles)
            {
                if (_shipThruster != null) _shipThruster.gameObject.SetActive(false);
                if (_shipThrusterLower != null) _shipThrusterLower.gameObject.SetActive(false);
                if (_shipThrusterPort != null) _shipThrusterPort.gameObject.SetActive(false);
                if (_shipThrusterStarboard != null) _shipThrusterStarboard.gameObject.SetActive(false);
                SetPlayerTrailEnabled(_shipTrail, false);
                SetPlayerTrailEnabled(_shipTrailLower, false);
                SetPlayerTrailEnabled(_shipTrailPort, false);
                SetPlayerTrailEnabled(_shipTrailStarboard, false);

                ShipPropulsionPalette palette = customProfile.Palette ?? ShipNozzleProfileCatalog.ResolvePalette(activeShipId);
                _customThrusterIdentityColor = NormalizePaletteRgb(palette.OuterHdr);
                _customThrusterCoreColor = NormalizePaletteRgb(palette.CoreHdr);
                _customThrusterWakeColor = NormalizePaletteRgb(palette.WakeHdr);
                _customThrusterLightColor = NormalizePaletteRgb(palette.LightColor);
                Color overdriveColor = Color.Lerp(NormalizePaletteRgb(palette.MachHdr), _customThrusterCoreColor, 0.30f);

                bool alreadyBuilt =
                    string.Equals(_customThrusterShipId, activeShipId, StringComparison.OrdinalIgnoreCase)
                    && _customShipThrusters.Count == customProfile.Nozzles.Count
                    && _customShipThrusters.Count > 0
                    && _customShipThrusters[0] != null
                    && _customShipThrusters[0].transform.parent == _playerShipVisualGo.transform;

                if (!alreadyBuilt)
                {
                    ClearCustomShipThrusters();
                    _customThrusterShipId = activeShipId;
                    float radius = activeDef != null ? Mathf.Max(1.0f, activeDef.FlightVisualRadius) : 3.25f;
                    _customEngineLightRangeScale = Mathf.Clamp(radius / 3.25f, 0.9f, 2.2f);
                    if (_additiveTrailMat == null) _additiveTrailMat = CreateAdditiveTrailMaterial();

                    Vector3 centroid = Vector3.zero;
                    Vector3 avgExhaust = Vector3.zero;
                    int count = customProfile.Nozzles.Count;
                    for (int i = 0; i < count; i++)
                    {
                        ShipNozzleSpec spec = customProfile.Nozzles[i];
                        Vector3 exhaustDir = new Vector3(spec.LocalExhaustDir.X, spec.LocalExhaustDir.Y, spec.LocalExhaustDir.Z);
                        if (exhaustDir.sqrMagnitude < 0.0001f) exhaustDir = Vector3.back;
                        else exhaustDir.Normalize();

                        Vector3 lipPos = new Vector3(spec.NormalizedLipPos.X, spec.NormalizedLipPos.Y, spec.NormalizedLipPos.Z) * radius;
                        float recess = Mathf.Min(spec.InnerRecessFrac * radius * 0.45f, 0.14f);
                        Vector3 rigPos = lipPos - exhaustDir * recess;
                        float innerLipR = spec.InnerLipRadiusFrac * radius;
                        // 2.95 keeps ShipThrusterVfxRig radius (0.19 + 0.135t)*s <= innerLipR even at full cruise (t=1.10)
                        float rigScale = Mathf.Clamp(innerLipR * 2.95f, 0.28f, 2.2f);
                        Color nozzleIdentityColor = spec.IsSecondaryVernier
                            ? Color.Lerp(_customThrusterIdentityColor, _customThrusterWakeColor, 0.22f)
                            : _customThrusterIdentityColor;

                        var rig = ShipThrusterVfxRig.AttachToWithColor(
                            _playerShipVisualGo.transform,
                            nozzleIdentityColor,
                            overdriveColor,
                            localNozzleOffset: rigPos,
                            localExhaustDirection: exhaustDir,
                            scale: rigScale,
                            enableGroundWash: false);
                        rig.name = $"ShipThruster_{customProfile.Callsign}_{spec.Name}";
                        _customShipThrusters.Add(rig);

                        float throttleWeight = spec.IsSecondaryVernier
                            ? 0.80f
                            : Mathf.Lerp(0.88f, 1.12f, Mathf.InverseLerp(0.85f, 1.25f, spec.PlumeLengthScale));
                        _customShipThrusterScales.Add(throttleWeight);

                        float baseTrailWidth = Mathf.Clamp(innerLipR * 1.45f, 0.14f, 0.72f);
                        float trailDuration = spec.IsSecondaryVernier
                            ? 0.50f
                            : Mathf.Lerp(0.60f, 0.86f, Mathf.InverseLerp(0.85f, 1.25f, spec.PlumeLengthScale));
                        var trail = CreateShipPlasmaTrail(
                            $"IonPlasmaTrail_{customProfile.Callsign}_{spec.Name}",
                            _playerShipVisualGo.transform,
                            lipPos + exhaustDir * 0.06f,
                            baseTrailWidth,
                            trailDuration);
                        trail.startColor = new Color(_customThrusterCoreColor.r, _customThrusterCoreColor.g, _customThrusterCoreColor.b, 0.82f);
                        trail.endColor = new Color(_customThrusterWakeColor.r, _customThrusterWakeColor.g, _customThrusterWakeColor.b, 0.0f);
                        _customShipTrails.Add(trail);
                        _customShipTrailBaseWidths.Add(baseTrailWidth);

                        centroid += lipPos;
                        avgExhaust += exhaustDir;
                    }

                    centroid /= count;
                    avgExhaust = avgExhaust.sqrMagnitude > 0.0001f ? avgExhaust.normalized : Vector3.back;
                    _customEngineLightLocalPos = centroid + avgExhaust * Mathf.Clamp(radius * 0.09f, 0.25f, 1.1f);
                }

                if (_shipEngineLight != null)
                {
                    _shipEngineLight.enabled = true;
                    _shipEngineLight.transform.localPosition = _customEngineLightLocalPos;
                    _shipEngineLight.color = _customThrusterLightColor;
                }
                return;
            }

            ClearCustomShipThrusters();
            if (_shipThruster != null) _shipThruster.gameObject.SetActive(true);
            if (_shipThrusterLower != null) _shipThrusterLower.gameObject.SetActive(true);
            if (_shipThrusterPort != null) _shipThrusterPort.gameObject.SetActive(true);
            if (_shipThrusterStarboard != null) _shipThrusterStarboard.gameObject.SetActive(true);
            SetPlayerTrailEnabled(_shipTrail, true);
            SetPlayerTrailEnabled(_shipTrailLower, true);
            SetPlayerTrailEnabled(_shipTrailPort, true);
            SetPlayerTrailEnabled(_shipTrailStarboard, true);
            if (_shipEngineLight != null) _shipEngineLight.enabled = true;
        }

        private void ClearCustomShipThrusters()
        {
            for (int i = 0; i < _customShipThrusters.Count; i++)
            {
                if (_customShipThrusters[i] != null)
                    SafeDestroy(_customShipThrusters[i].gameObject);
            }
            _customShipThrusters.Clear();
            _customShipThrusterScales.Clear();

            for (int i = 0; i < _customShipTrails.Count; i++)
            {
                if (_customShipTrails[i] != null)
                    SafeDestroy(_customShipTrails[i].gameObject);
            }
            _customShipTrails.Clear();
            _customShipTrailBaseWidths.Clear();
            _customThrusterShipId = "";
            _customEngineLightRangeScale = 1.0f;
        }

        private static Color NormalizePaletteRgb(ShipRgb rgb)
        {
            float r = Mathf.Max(0f, rgb.R);
            float g = Mathf.Max(0f, rgb.G);
            float b = Mathf.Max(0f, rgb.B);
            float maxC = Mathf.Max(r, Mathf.Max(g, b));
            if (maxC <= 0.0001f)
                return new Color(0.18f, 0.88f, 1.00f, 1f);
            float scale = maxC > 1.0f ? (1.0f / maxC) : 1.0f;
            return new Color(Mathf.Clamp01(r * scale), Mathf.Clamp01(g * scale), Mathf.Clamp01(b * scale), 1f);
        }

        private static void SetPlayerTrailEnabled(TrailRenderer trail, bool enabled)
        {
            if (trail == null) return;
            if (!enabled)
            {
                trail.emitting = false;
                trail.Clear();
            }
            trail.enabled = enabled;
            if (enabled)
                trail.emitting = true;
        }

        private void ClearPlayerShipRuntimeMaterials()
        {
            _playerArkThrusters?.DisposeRuntimeResources();
            _playerArkThrusters = null;
            ClearCustomShipThrusters();
            for (int i = 0; i < _playerShipRuntimeMats.Count; i++)
            {
                if (_playerShipRuntimeMats[i] != null)
                    SafeDestroy(_playerShipRuntimeMats[i]);
            }
            _playerShipRuntimeMats.Clear();
        }

        private void ClearMothershipRuntimeMaterials()
        {
            _mothershipThrusters?.DisposeRuntimeResources();
            _mothershipThrusters = null;
            _playerArkThrusters?.DisposeRuntimeResources();
            _playerArkThrusters = null;
            _mothershipEngineLight = null;
            for (int i = 0; i < _mothershipRuntimeMats.Count; i++)
            {
                if (_mothershipRuntimeMats[i] != null)
                    SafeDestroy(_mothershipRuntimeMats[i]);
            }
            _mothershipRuntimeMats.Clear();
        }

        private void BuildPlayerMothership()
        {
            _shipRoot = new GameObject("PlayerMothership_SpaceFlight3D");
            _shipRoot.transform.SetParent(_worldRoot, false);
            _shipRoot.transform.localPosition = ToV3(PhysicsWorld.Ship.Position);

            var pivotGo = new GameObject("ShipVisualPivot");
            pivotGo.transform.SetParent(_shipRoot.transform, false);
            _shipVisualPivot = pivotGo.transform;

            _builtPlayerShipId = "";
            _playerShipVisualGo = null;
            _leftLaserMuzzle = null;
            _rightLaserMuzzle = null;
            _dualLaserVfx = null;
            EnsureActivePlayerShipVisualSynced();

            // Sockets gêmeos dos canhões frontais (LeftLaserMuzzle / RightLaserMuzzle) calibrados na fuselagem real da nave ativa
            // e controlador 3D AAA de Laser Estilo Sabre de Luz HDR + Raios Elétricos 28 nós + 15 elementos gráficos!
            var leftMuzzleGo = new GameObject("LeftLaserMuzzle");
            leftMuzzleGo.transform.SetParent(_shipVisualPivot, false);
            leftMuzzleGo.transform.localPosition = LeftLaserMuzzleOffset;
            leftMuzzleGo.transform.localRotation = Quaternion.identity;
            _leftLaserMuzzle = leftMuzzleGo.transform;

            var rightMuzzleGo = new GameObject("RightLaserMuzzle");
            rightMuzzleGo.transform.SetParent(_shipVisualPivot, false);
            rightMuzzleGo.transform.localPosition = RightLaserMuzzleOffset;
            rightMuzzleGo.transform.localRotation = Quaternion.identity;
            _rightLaserMuzzle = rightMuzzleGo.transform;

            _dualLaserVfx = _shipRoot.AddComponent<MotherShipDualLaserVfxController>();
            _dualLaserVfx.ExternalStepDriven = true;
            _dualLaserVfx.ConfigureRuntimeSockets(
                _leftLaserMuzzle,
                _rightLaserMuzzle,
                FlightCamera,
                ResolveAnalyticalSpaceLaserHit,
                ResolveSpaceLaserConvergeAimPoint,
                TryConsumeContinuousLaserEnergy);
            _dualLaserVfx.OnStageChanged += HandleDualLaserStageChanged;
            _dualLaserVfx.OnBeamDamagePulse += HandleDualLaserBeamDamagePulse;
            RecalibrateShipMuzzlesAndThrustersToBounds();
            _dualLaserVfx.ApplyShipLaserStyle(PlayableShipCatalog.ResolveLaserStyle(ResolveActivePlayerShipId()));

            // Campos 3D de Geometria Sagrada dedicados para Escudo (Metatron/Merkaba) e Cura (Flor da Vida/Lótus)
            // + pequena deformação do espaço-tempo ao redor do campo magnético
            BuildMothershipSacredFields();

            // Luz suave dedicada na Nave Base para garantir leitura nítida da fuselagem mesmo em sombras planetárias
            var shipFillGo = new GameObject("ShipHullKeyLight");
            shipFillGo.transform.SetParent(_shipVisualPivot, false);
            shipFillGo.transform.localPosition = new Vector3(2.5f, 4.0f, -3.5f);
            var shipFill = shipFillGo.AddComponent<Light>();
            shipFill.type = LightType.Point;
            shipFill.color = new Color(0.82f, 0.92f, 1.00f);
            shipFill.intensity = 1.15f;
            shipFill.range = 18f;
            shipFill.shadows = LightShadows.None;

            // 4 Rastros de plasma iônico cósmico (shader VFX_SpaceCosmicParticle Mode 2 — zero quadrados/bordas duras!)
            if (_additiveTrailMat == null) _additiveTrailMat = CreateAdditiveTrailMaterial();
            _shipTrail = CreateShipPlasmaTrail("IonPlasmaTrail_CenterUpper", _shipVisualPivot, CenterMainNozzleOffset + new Vector3(0f, 0f, -0.05f), 0.48f, 0.78f);
            _shipTrailLower = CreateShipPlasmaTrail("IonPlasmaTrail_CenterLower", _shipVisualPivot, CenterLowerNozzleOffset + new Vector3(0f, 0f, -0.05f), 0.28f, 0.64f);
            _shipTrailPort = CreateShipPlasmaTrail("IonPlasmaTrail_PortRear", _shipVisualPivot, PortRearNozzleOffset + new Vector3(0f, 0f, -0.05f), 0.40f, 0.72f);
            _shipTrailStarboard = CreateShipPlasmaTrail("IonPlasmaTrail_StarboardRear", _shipVisualPivot, StarboardRearNozzleOffset + new Vector3(0f, 0f, -0.05f), 0.40f, 0.72f);

            // Luz traseira centralizada no conjunto dos 4 bocais propulsores
            var engLightGo = new GameObject("IonEngineLight");
            engLightGo.transform.SetParent(_shipVisualPivot, false);
            engLightGo.transform.localPosition = new Vector3(0f, 0.14f, -3.45f);
            _shipEngineLight = engLightGo.AddComponent<Light>();
            _shipEngineLight.type = LightType.Point;
            _shipEngineLight.color = new Color(0.22f, 0.86f, 1.00f);
            _shipEngineLight.intensity = 1.8f;
            _shipEngineLight.range = 18f;
            _shipEngineLight.shadows = LightShadows.None;

            // 4 Turbinas Volumétricas AAA calibradas nos 4 bocais traseiros exatos de ship_cosmic_base.fbx!
            Color mainCyan = new Color(0.08f, 0.90f, 1.00f);
            Color warpGold = new Color(1.00f, 0.72f, 0.18f);
            _shipThruster = ShipThrusterVfxRig.AttachToWithColor(
                _shipVisualPivot, mainCyan, warpGold,
                localNozzleOffset: CenterMainNozzleOffset,
                localExhaustDirection: Vector3.back,
                scale: 1.12f,
                enableGroundWash: false);
            _shipThruster.name = "ShipThruster_CenterUpper";
            _shipThrusterLower = ShipThrusterVfxRig.AttachToWithColor(
                _shipVisualPivot, mainCyan, warpGold,
                localNozzleOffset: CenterLowerNozzleOffset,
                localExhaustDirection: Vector3.back,
                scale: 0.68f,
                enableGroundWash: false);
            _shipThrusterLower.name = "ShipThruster_CenterLower";
            _shipThrusterPort = ShipThrusterVfxRig.AttachToWithColor(
                _shipVisualPivot, mainCyan, warpGold,
                localNozzleOffset: PortRearNozzleOffset,
                localExhaustDirection: Vector3.back,
                scale: 1.06f,
                enableGroundWash: false);
            _shipThrusterPort.name = "ShipThruster_PortRear";
            _shipThrusterStarboard = ShipThrusterVfxRig.AttachToWithColor(
                _shipVisualPivot, mainCyan, warpGold,
                localNozzleOffset: StarboardRearNozzleOffset,
                localExhaustDirection: Vector3.back,
                scale: 1.06f,
                enableGroundWash: false);
            _shipThrusterStarboard.name = "ShipThruster_StarboardRear";

            // Recalibra muzzles das asas e bocais traseiros aos bounds reais da nave ativa
            RecalibrateShipMuzzlesAndThrustersToBounds();

            // Túnel de Linhas Estelares de Pós-Combustão / Dobra Quântica (Stretched Billboard)
            _warpStreakVfx = CreateWarpStarStreakSystem(_shipRoot.transform);

            // Simulação 3D AAA de Buraco de Minhoca (Túnel curvo 2 camadas + Lente Gravitacional + 6 Anéis Relativísticos + Luzes)
            BuildWormholeSpacetimeRig();

            // Enxame de Nanorrobôs Esmeralda da IA Regenerativa ([5] Regen AI Pulse)
            _regenNaniteVfx = CreateRegenNaniteSwarmSystem(_shipVisualPivot);

            // Poeira espacial cósmica ultra-fina (agulhas luminosas esticadas pela velocidade — zero quadrados brancos!)
            var dustGo = new GameObject("SpaceVelocityDust");
            dustGo.transform.SetParent(_shipRoot.transform, false);
            _spaceDustVfx = dustGo.AddComponent<ParticleSystem>();
            var main = _spaceDustVfx.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.45f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.115f);
            main.maxParticles = 140;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.66f, 0.90f, 1.00f, 0.42f),
                new Color(0.96f, 0.88f, 0.68f, 0.28f));
            var em = _spaceDustVfx.emission;
            em.rateOverTime = 48f;
            var sh = _spaceDustVfx.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 28f;
            var pr = dustGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.015f;
                pr.lengthScale = 1.8f;
                pr.sharedMaterial = CreateCosmicParticleMaterial(mode: 1f, spikeStrength: 0f, coreBoost: 1.35f, flowSpeed: 2.0f, name: "AAA_SpaceDustMat")
                                 ?? SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }

            // Campo 3D separado de micro-poeira paralaxe flutuando no volume ao redor da nave (sensacao real de escala/velocidade)
            var parallaxGo = new GameObject("SpaceParallaxMicroDust");
            parallaxGo.transform.SetParent(_shipRoot.transform, false);
            _spaceParallaxDustVfx = parallaxGo.AddComponent<ParticleSystem>();
            var pm = _spaceParallaxDustVfx.main;
            pm.simulationSpace = ParticleSystemSimulationSpace.World;
            pm.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.0f);
            pm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.4f);
            pm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            pm.maxParticles = 240;
            pm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.58f, 0.78f, 1.00f, 0.28f),
                new Color(0.92f, 0.86f, 0.76f, 0.18f));
            var pem = _spaceParallaxDustVfx.emission;
            pem.rateOverTime = 52f;
            var psh = _spaceParallaxDustVfx.shape;
            psh.shapeType = ParticleSystemShapeType.Sphere;
            psh.radius = 78f;
            psh.radiusThickness = 0.85f;
            var ppr = parallaxGo.GetComponent<ParticleSystemRenderer>();
            if (ppr != null)
            {
                ppr.renderMode = ParticleSystemRenderMode.Billboard;
                var parallaxMat = CreateCosmicParticleMaterial(mode: 0f, spikeStrength: 0.12f, coreBoost: 1.25f, flowSpeed: 0f, name: "AAA_SpaceParallaxDustMat")
                               ?? BiomeVisualPolishUtility.CreateSoftParticleMaterial("AAA_SpaceParallaxDustFallback", new Color(0.76f, 0.88f, 1.0f, 0.55f), additive: true);
                if (parallaxMat != null)
                    _spaceWorldOwnedMats.Add(parallaxMat);
                ppr.sharedMaterial = parallaxMat;
                ppr.shadowCastingMode = ShadowCastingMode.Off;
                ppr.receiveShadows = false;
            }

            // Rig em camadas de dano no casco da nave do jogador (<65% faiscas, <40% fumaca+vazamentos, <20% fogo)
            BuildPlayerHullDamageRig(_shipVisualPivot);
        }

        private void BuildPlayerHullDamageRig(Transform parent)
        {
            if (parent == null) return;
            var rigGo = new GameObject("PlayerHullDamageRig");
            rigGo.transform.SetParent(parent, false);
            rigGo.transform.localPosition = Vector3.zero;
            _hullDamageRigRoot = rigGo.transform;

            var activeDef = _session?.GetActivePilotShip();
            float dmgScale = activeDef != null && activeDef.FlightVisualRadius > 0.1f
                ? Mathf.Max(0.8f, activeDef.FlightVisualRadius / 3.25f)
                : 1f;
            _hullDamageRigRoot.localScale = Vector3.one * dmgScale;

            DestroyAndClearMat(ref _hullDamageSparkMat);
            DestroyAndClearMat(ref _hullDamageSmokeMat);
            DestroyAndClearMat(ref _hullDamageFireMat);

            _hullDamageSparkMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("Mat_HullDamageSparks", new Color(1.00f, 0.78f, 0.28f, 0.95f), additive: true);
            _hullDamageSmokeMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("Mat_HullDamageSmoke", new Color(0.22f, 0.24f, 0.28f, 0.52f), additive: false);
            _hullDamageFireMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("Mat_HullDamageFire", new Color(1.00f, 0.42f, 0.10f, 0.88f), additive: true);

            // 1. Faiscas eletricas (<65% casco)
            var sparkGo = new GameObject("HullDamage_Sparks");
            sparkGo.transform.SetParent(_hullDamageRigRoot, false);
            sparkGo.transform.localPosition = new Vector3(0.55f, 0.25f, -0.45f);
            _hullDamageSparksPs = sparkGo.AddComponent<ParticleSystem>();
            var sm = _hullDamageSparksPs.main;
            sm.loop = true;
            sm.playOnAwake = false;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.55f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 11.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
            sm.maxParticles = 96;
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.00f, 0.92f, 0.48f, 1f), new Color(0.45f, 0.86f, 1.00f, 0.95f));
            var sem = _hullDamageSparksPs.emission;
            sem.rateOverTime = 0f;
            var ssh = _hullDamageSparksPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Sphere;
            ssh.radius = 1.6f;
            var spr = sparkGo.GetComponent<ParticleSystemRenderer>();
            if (spr != null)
            {
                spr.renderMode = ParticleSystemRenderMode.Stretch;
                spr.velocityScale = 0.08f;
                spr.lengthScale = 2.0f;
                spr.sharedMaterial = _hullDamageSparkMat;
                spr.shadowCastingMode = ShadowCastingMode.Off;
                spr.receiveShadows = false;
            }

            // 2. Fumaca escura e vazamentos de plasma (<40% casco)
            var smokeGo = new GameObject("HullDamage_SmokeAndPlasma");
            smokeGo.transform.SetParent(_hullDamageRigRoot, false);
            smokeGo.transform.localPosition = new Vector3(-0.35f, 0.30f, -0.80f);
            _hullDamageSmokePs = smokeGo.AddComponent<ParticleSystem>();
            var km = _hullDamageSmokePs.main;
            km.loop = true;
            km.playOnAwake = false;
            km.simulationSpace = ParticleSystemSimulationSpace.World;
            km.startLifetime = new ParticleSystem.MinMaxCurve(0.90f, 1.85f);
            km.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.8f);
            km.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.65f);
            km.maxParticles = 72;
            km.startColor = new ParticleSystem.MinMaxGradient(new Color(0.14f, 0.16f, 0.20f, 0.52f), new Color(0.28f, 0.58f, 0.78f, 0.32f));
            var kem = _hullDamageSmokePs.emission;
            kem.rateOverTime = 0f;
            var ksh = _hullDamageSmokePs.shape;
            ksh.shapeType = ParticleSystemShapeType.Sphere;
            ksh.radius = 1.75f;
            var ksz = _hullDamageSmokePs.sizeOverLifetime;
            ksz.enabled = true;
            ksz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.65f)));
            var kpr = smokeGo.GetComponent<ParticleSystemRenderer>();
            if (kpr != null)
            {
                kpr.renderMode = ParticleSystemRenderMode.Billboard;
                kpr.sharedMaterial = _hullDamageSmokeMat;
                kpr.shadowCastingMode = ShadowCastingMode.Off;
                kpr.receiveShadows = false;
            }

            // 3. Incendios de casco (<20% casco)
            var fireGo = new GameObject("HullDamage_Fire");
            fireGo.transform.SetParent(_hullDamageRigRoot, false);
            fireGo.transform.localPosition = new Vector3(0.0f, 0.35f, -0.65f);
            _hullDamageFirePs = fireGo.AddComponent<ParticleSystem>();
            var fm = _hullDamageFirePs.main;
            fm.loop = true;
            fm.playOnAwake = false;
            fm.simulationSpace = ParticleSystemSimulationSpace.World;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3.2f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.20f);
            fm.maxParticles = 64;
            fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.00f, 0.66f, 0.16f, 0.92f), new Color(1.00f, 0.20f, 0.06f, 0.85f));
            var fem = _hullDamageFirePs.emission;
            fem.rateOverTime = 0f;
            var fsh = _hullDamageFirePs.shape;
            fsh.shapeType = ParticleSystemShapeType.Sphere;
            fsh.radius = 1.45f;
            var fpr = fireGo.GetComponent<ParticleSystemRenderer>();
            if (fpr != null)
            {
                fpr.renderMode = ParticleSystemRenderMode.Billboard;
                fpr.sharedMaterial = _hullDamageFireMat;
                fpr.shadowCastingMode = ShadowCastingMode.Off;
                fpr.receiveShadows = false;
            }
        }

        private TrailRenderer CreateShipPlasmaTrail(string name, Transform parent, Vector3 localPos, float width, float duration)
        {
            EnsureHeavyAssetsLoaded();
            var trailGo = new GameObject(name);
            trailGo.transform.SetParent(parent, false);
            trailGo.transform.localPosition = localPos;
            var tr = trailGo.AddComponent<TrailRenderer>();
            tr.time = duration;
            tr.minVertexDistance = 0.22f;
            tr.startWidth = width;
            tr.endWidth = 0.01f;
            tr.textureMode = LineTextureMode.Stretch;
            tr.numCornerVertices = 4;
            tr.numCapVertices = 4;
            tr.material = _additiveTrailMat ?? _lineMat;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.startColor = new Color(0.18f, 0.90f, 1.00f, 0.85f);
            tr.endColor = new Color(0.32f, 0.16f, 0.98f, 0.0f);
            return tr;
        }

        private static bool IsUsableVfxShader(Shader sh)
        {
            return sh != null && sh.isSupported && !string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);
        }

        private static Material CreateCosmicParticleMaterial(float mode, float spikeStrength, float coreBoost, float flowSpeed, string name)
        {
            var sh = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceCosmicParticle");
            if (!IsUsableVfxShader(sh))
                sh = Shader.Find("PlanetDiscover/VFX/SpaceCosmicParticle");
            if (!IsUsableVfxShader(sh)) return null;
            var mat = new Material(sh) { name = name };
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", mode);
            if (mat.HasProperty("_UseTex")) mat.SetFloat("_UseTex", 0f);
            if (mat.HasProperty("_SpikeStrength")) mat.SetFloat("_SpikeStrength", spikeStrength);
            if (mat.HasProperty("_CoreBoost")) mat.SetFloat("_CoreBoost", coreBoost);
            if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", flowSpeed);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", Color.white);
            mat.renderQueue = (int)RenderQueue.Transparent + 20;
            return mat;
        }

        private Material CreateOrbitRibbonMaterial()
        {
            var sh = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceOrbitRibbon");
            if (!IsUsableVfxShader(sh))
                sh = Shader.Find("PlanetDiscover/VFX/SpaceOrbitRibbon");
            if (IsUsableVfxShader(sh))
            {
                var mat = new Material(sh) { name = "AAA_SpaceOrbitRibbonMat" };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_PulseSpeed")) mat.SetFloat("_PulseSpeed", 0.42f);
                if (mat.HasProperty("_PulseFreq")) mat.SetFloat("_PulseFreq", 6.0f);
                if (mat.HasProperty("_CoreSharpness")) mat.SetFloat("_CoreSharpness", 28.0f);
                mat.renderQueue = (int)RenderQueue.Transparent - 10;
                return mat;
            }
            return _lineMat;
        }

        private Material CreateAdditiveTrailMaterial()
        {
            // Keep _UseTex=0 on this shared Mode 2 ribbon: Textures/VFX/vfx_01b_pierce_streak only covers ~4-8% of height
            // and has alpha=0 at uv.x [0..0.04] and [0.94..1.0], which would shrink ship thruster trails to hairlines with a
            // nozzle gap and break SacredFields closed LineRenderer loops at their seam. Mode 2 provides soft FBM feathering.
            var cosmicRibbon = CreateCosmicParticleMaterial(mode: 2f, spikeStrength: 0f, coreBoost: 1.45f, flowSpeed: 3.8f, name: "AAA_IonPlasmaRibbonMat");
            if (cosmicRibbon != null)
            {
                cosmicRibbon.renderQueue = (int)RenderQueue.Transparent + 18;
                return cosmicRibbon;
            }

            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!IsUsableVfxShader(sh))
                sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!IsUsableVfxShader(sh))
                return _lineMat;
            var mat = new Material(sh) { name = "AAA_IonPlasmaRibbonFallbackMat", hideFlags = HideFlags.DontSave };
            var tex = CreateSoftSpaceDustTexture();
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_BLENDMODE_ADD");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("SHADOWCASTER", false);
            mat.renderQueue = (int)RenderQueue.Transparent + 18;
            return mat;
        }

        private ParticleSystem CreateWarpStarStreakSystem(Transform parent)
        {
            var go = new GameObject("WarpStarStreakTunnel");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, 52f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // dispara para trás passando pela nave!

            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = true;
            m.playOnAwake = true;
            m.simulationSpace = ParticleSystemSimulationSpace.Local;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(55f, 95f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            m.maxParticles = 680;
            m.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.56f, 0.96f, 1.00f, 0.92f),
                new Color(1.00f, 0.88f, 0.56f, 0.92f));

            var em = ps.emission;
            em.rateOverTime = 0f;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Donut;
            sh.radius = 15f;
            sh.donutRadius = 7.5f;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.sharedMaterial = CreateCosmicParticleMaterial(mode: 1f, spikeStrength: 0f, coreBoost: 2.0f, flowSpeed: 4.5f, name: "AAA_WarpStreakMat")
                                 ?? SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.065f;
                pr.lengthScale = 3.8f;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
            return ps;
        }

        private ParticleSystem CreateRegenNaniteSwarmSystem(Transform parent)
        {
            var go = new GameObject("RegenAiNaniteSwarm");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = true;
            m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.Local;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            m.maxParticles = 160;
            m.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.22f, 1.00f, 0.68f, 0.95f),
                new Color(0.45f, 0.96f, 1.00f, 0.90f));

            var em = ps.emission;
            em.rateOverTime = 0f;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 3.8f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.4f);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.sharedMaterial = CreateCosmicParticleMaterial(mode: 0f, spikeStrength: 0.40f, coreBoost: 1.9f, flowSpeed: 0f, name: "AAA_RegenNaniteMat")
                                 ?? SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
            return ps;
        }

        private static Texture2D _softSpaceDustTex;

        private static Texture2D CreateSoftSpaceDustTexture()
        {
            if (_softSpaceDustTex != null) return _softSpaceDustTex;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "SpaceSoftStardustTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 0.96f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    float normR = r / 0.96f;
                    float core = Mathf.Exp(-normR * normR * 10.5f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - normR), 2.6f) * 0.55f;
                    float glow = Mathf.Clamp01(core + halo);
                    tex.SetPixel(x, y, new Color(glow, glow, glow, glow));
                }
            }
            tex.Apply(false, false);
            _softSpaceDustTex = tex;
            return tex;
        }

        /// <summary>
        /// Corrige a orientação dos FBXs de nave do Espaço 3D (ship_cosmic_base, enemy_space_fighter/heavy/sniper):
        /// seus vértices locais já estão em espaço Unity Y-up / Z-forward (+Z = nariz, -Z = propulsores, +Y = dorso),
        /// porém os FBXs carregam uma rotação residual de +90° X que inclinava todas as naves de bico para baixo / ponta-cabeça.
        /// Zerar a rotação local do nó raiz e dos MeshFilters filhos restaura a orientação correta e nivelada.
        /// </summary>
        public static void NormalizeImportedShipOrientation(GameObject model)
        {
            if (model == null) return;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var meshFilters = model.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                if (meshFilters[i] != null && meshFilters[i].transform != model.transform)
                    meshFilters[i].transform.localRotation = Quaternion.identity;
            }
            var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                if (skinned[i] != null && skinned[i].transform != model.transform)
                    skinned[i].transform.localRotation = Quaternion.identity;
            }
        }

        private void SyncSunWorldPosToMaterialList(List<Material> mats, Vector4 sunWorldPosVec)
        {
            if (mats == null) return;
            for (int i = 0; i < mats.Count; i++)
            {
                var mat = mats[i];
                if (mat != null && mat.HasProperty(SunWorldPosShaderId))
                    mat.SetVector(SunWorldPosShaderId, sunWorldPosVec);
            }
        }

        private void SyncPlanetSunWorldPos()
        {
            Vector3 sunPos = _sunCoreTransform != null
                ? _sunCoreTransform.position
                : (_worldRoot != null ? _worldRoot.position : SpaceOriginOffset);
            Vector4 sunVec = new Vector4(sunPos.x, sunPos.y, sunPos.z, 1f);
            SyncSunWorldPosToMaterialList(_spaceWorldOwnedMats, sunVec);
            SyncSunWorldPosToMaterialList(_secretPlanetExteriorMaterials, sunVec);
        }

        private void SyncAllVisuals(float dt)
        {
            if (PhysicsWorld == null) return;

            SyncRealisticCentralSunVisuals(dt);
            SyncPlanetSunWorldPos();

            for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
            {
                var b = PhysicsWorld.Bodies[i];
                if (b == null || b.IsStar) continue;
                if (_planetRoots.TryGetValue(b.BodyId, out var pTr) && pTr != null)
                    pTr.localPosition = ToV3(b.Position);
                if (dt != 0f && _planetSpinTargets.TryGetValue(b.BodyId, out var spin) && spin != null)
                    spin.Rotate(Vector3.up, b.SpinDegPerSec * dt, Space.Self);
            }
            TickPlanetCloudLayers(dt);
            TickSecretPlanetExteriorVisuals(dt);
            if (dt > 0f) TickUnderSiegeConquestRings();
            for (int i = 0; i < PhysicsWorld.OrbitalHubs.Count; i++)
            {
                var h = PhysicsWorld.OrbitalHubs[i];
                if (h == null) continue;
                if (_planetRoots.TryGetValue(h.BodyId, out var hTr) && hTr != null)
                    hTr.localPosition = ToV3(h.Position);

                if (string.Equals(h.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase))
                {
                    if (_planetaryMothershipVisual != null)
                    {
                        Vector3 vel = ToV3(h.Velocity);
                        if (vel.sqrMagnitude > 0.0001f)
                        {
                            float swayRoll = Mathf.Sin(PhysicsWorld.SimulationClockSeconds * 0.45f) * 3.5f;
                            Quaternion targetRot = Quaternion.LookRotation(vel.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, swayRoll);
                            _planetaryMothershipVisual.localRotation = dt > 0f
                                ? Quaternion.Slerp(_planetaryMothershipVisual.localRotation, targetRot, ExpLerpFactor(2.5f, dt))
                                : targetRot;
                        }
                    }

                    if (_mothershipThrusters != null)
                    {
                        _mothershipThrusters.ApplyReactorAndThreatState(
                            _lastEngineDriveMode,
                            _lastEngineThrusterPips,
                            _lastEngineThermalLoad01,
                            _lastEngineFuelDepleted,
                            HasActiveMothershipThreat,
                            dt,
                            PhysicsWorld.SimulationClockSeconds);
                    }

                    if (_mothershipEngineLight != null)
                    {
                        float powerMult = _mothershipThrusters != null ? _mothershipThrusters.CurrentPowerMultiplier : 1.0f;
                        float powerFactor = Mathf.Lerp(0.65f, 1.25f, Mathf.Clamp01((powerMult - 0.35f) / 1.1f));
                        float pulse = 0.94f + 0.06f * Mathf.Sin(PhysicsWorld.SimulationClockSeconds * 5.2f);
                        _mothershipEngineLight.intensity = _mothershipEngineBaseIntensity * powerFactor * pulse;
                        float thermalWarm = _lastEngineThermalLoad01 > 0.72f
                            ? Mathf.Clamp01((_lastEngineThermalLoad01 - 0.72f) / 0.28f) * 0.28f
                            : 0f;
                        _mothershipEngineLight.color = thermalWarm > 0f
                            ? Color.Lerp(_mothershipEngineBaseColor, new Color(1.00f, 0.76f, 0.24f, 1f), thermalWarm)
                            : _mothershipEngineBaseColor;
                    }
                    continue;
                }

                if (dt != 0f)
                {
                    if (_planetSpinTargets.TryGetValue(h.BodyId, out var hSpin) && hSpin != null)
                    {
                        hSpin.Rotate(Vector3.up, h.SpinDegPerSec * dt, Space.Self);
                    }
                    else if (_planetRoots.TryGetValue(h.BodyId, out var hubPivot) && hubPivot != null)
                    {
                        var tiltRoot = hubPivot.Find("PlanetAxialTiltRoot");
                        if (tiltRoot == null) tiltRoot = hubPivot;
                        var spinGroup = tiltRoot.Find("PlanetaConfederadoGalactico_SpinGroup");
                        if (spinGroup != null)
                            spinGroup.Rotate(Vector3.up, h.SpinDegPerSec * dt, Space.Self);
                    }
                }
            }

            for (int i = 0; i < PhysicsWorld.Asteroids.Count && i < _asteroidTransforms.Count; i++)
            {
                var tr = _asteroidTransforms[i];
                if (tr == null) continue;
                tr.localPosition = ToV3(PhysicsWorld.Asteroids[i].Position);
                tr.Rotate(new Vector3(0.4f, 0.7f, 0.3f), 14f * dt, Space.Self);
            }

            SyncCosmicCometVisuals(dt);
            SyncBlackHolesAndMagnetospheres(dt);

            // Alinha a luz direcional principal ao vetor real Sol -> Câmera/Nave (sombreamento solar coerente no sistema inteiro)
            if (_spaceKeyLightTransform != null)
            {
                Vector3 sunPos = _sunCoreTransform != null
                    ? _sunCoreTransform.position
                    : (_worldRoot != null ? _worldRoot.position : SpaceOriginOffset);
                Vector3 refPos = _flightCamera != null
                    ? _flightCamera.transform.position
                    : (_shipRoot != null ? _shipRoot.transform.position : sunPos + Vector3.back * 100f);
                Vector3 fromSun = refPos - sunPos;
                if (fromSun.sqrMagnitude > 1.0f)
                {
                    Vector3 sunRayDir = fromSun.normalized;
                    Quaternion targetKeyRot = Quaternion.LookRotation(sunRayDir, Vector3.up);
                    _spaceKeyLightTransform.rotation = dt > 0f
                        ? Quaternion.Slerp(_spaceKeyLightTransform.rotation, targetKeyRot, ExpLerpFactor(4.5f, dt))
                        : targetKeyRot;
                    if (_spaceRimLightTransform != null)
                    {
                        Vector3 rimDir = (-sunRayDir + Vector3.up * 0.25f).normalized;
                        Quaternion targetRimRot = Quaternion.LookRotation(rimDir, Vector3.up);
                        _spaceRimLightTransform.rotation = dt > 0f
                            ? Quaternion.Slerp(_spaceRimLightTransform.rotation, targetRimRot, ExpLerpFactor(4.5f, dt))
                            : targetRimRot;
                    }
                }
            }

            if (dt != 0f)
            {
                for (int i = 0; i < _ambientPropRotators.Count; i++)
                {
                    var item = _ambientPropRotators[i];
                    if (item.tr != null)
                        item.tr.Rotate(item.axis, item.degPerSec * dt, Space.Self);
                }
            }

            if (_shipRoot != null)
            {
                var ship = PhysicsWorld.Ship;
                _shipRoot.transform.localPosition = ToV3(ship.Position);
                _shipRoot.transform.localRotation = ToQ(ship.Orientation);

                // Micro banking visual orgânico durante curvas de yaw (suavização exponencial independente de FPS)
                float targetBank = Mathf.Clamp(-ship.LocalAngularVelocity.Y * 14f, -24f, 24f);
                _visualBankAngle = dt > 0f
                    ? Mathf.Lerp(_visualBankAngle, targetBank, ExpLerpFactor(8f, dt))
                    : targetBank;
                if (_shipVisualPivot != null)
                    _shipVisualPivot.localRotation = Quaternion.Euler(0f, 0f, _visualBankAngle);

                float throttle = ship.CurrentThrottleNormalized;
                bool turboEngaged = !ship.WarpActive && (CombatState.IsWarpSurgeActive || throttle > 1.05f || ActiveUniqueSkills.BonusSpeedMult > 1.08f);
                float targetBoost = ship.WarpActive ? 1.0f : (CombatState.IsWarpSurgeActive ? 1.0f : (turboEngaged ? 0.90f : 0f));
                float boostLerpRate = targetBoost > _thrusterBoostBlend ? 9.5f : 4.2f;
                _thrusterBoostBlend = dt > 0f
                    ? Mathf.Lerp(_thrusterBoostBlend, targetBoost, ExpLerpFactor(boostLerpRate, dt))
                    : targetBoost;

                float maxBoostSafe = Mathf.Max(1f, ship.MaxBoostSpeed);
                float speedRatioNow = Mathf.Clamp01(PhysicsWorld.Telemetry.SpeedMetersPerSec / maxBoostSafe);
                if (_spaceDustVfx != null)
                {
                    var dem = _spaceDustVfx.emission;
                    dem.rateOverTime = Mathf.Lerp(28f, 95f, speedRatioNow) + (ship.WarpActive ? 65f : 0f);
                }
                if (_spaceParallaxDustVfx != null)
                {
                    var pem = _spaceParallaxDustVfx.emission;
                    pem.rateOverTime = Mathf.Lerp(32f, 78f, speedRatioNow);
                    if (!_spaceParallaxDustVfx.isPlaying && IsActive)
                        _spaceParallaxDustVfx.Play();
                }

                SyncPlayerHullDamageRig();

                float targetTurboVis = turboEngaged
                    ? (CombatState.IsWarpSurgeActive ? 1.0f : Mathf.Clamp01(0.72f + (throttle - 1.0f) * 0.65f))
                    : 0f;
                _turboVisualIntensity = Mathf.MoveTowards(_turboVisualIntensity, targetTurboVis, dt * (targetTurboVis > _turboVisualIntensity ? 5.2f : 2.8f));

                if (_shieldImpactFlashTimer > 0f)
                    _shieldImpactFlashTimer = Mathf.Max(0f, _shieldImpactFlashTimer - dt);

                // Atualiza os dois rigs 3D de Geometria Sagrada (Escudo Metatron/Merkaba + Cura Flor da Vida/Lótus)
                // e a deformação sutil do espaço-tempo ao redor do campo magnético
                TickMothershipSacredFields(dt);

                // Enxame de Nanorrobôs Esmeralda durante [5] IA Regenerativa (Fases 3..7)
                if (_regenNaniteVfx != null)
                {
                    var rem = _regenNaniteVfx.emission;
                    bool regenOn = CombatState.IsRegenPulseActive;
                    rem.rateOverTime = regenOn ? 62f : 0f;
                    if (regenOn && !_regenNaniteVfx.isPlaying) _regenNaniteVfx.Play();
                }

                // Simulação 3D de Buraco de Minhoca + Túnel de Linhas Estelares em Pós-Combustão / Dobra Quântica
                SyncWormholeSpacetimeVisuals(dt);

                // Lente gravitacional/temporal sutil atrás da nave + anéis supersônicos na esteira do Turbo
                SyncTurboTimeDilationVisuals(dt, ship.WarpActive);

                Vector3 netThrustAccel = ToV3(ship.LastTotalAcceleration - ship.LastGravityAcceleration - ship.LastMagneticAcceleration);
                float forwardAccel = Vector3.Dot(netThrustAccel, ToV3(ship.Orientation.Forward));
                bool isReversing = !ship.WarpActive && !turboEngaged && throttle > 0.02f && forwardAccel < -4.0f;
                float effectiveThrottle = isReversing
                    ? Mathf.Clamp(0.14f + throttle * 0.16f, 0.14f, 0.34f)
                    : Mathf.Clamp(
                        0.18f + throttle * 0.92f
                        + (ship.WarpActive ? 0.58f : 0f)
                        + (CombatState.IsWarpSurgeActive ? 0.48f : 0f)
                        + (turboEngaged ? 0.34f : 0f),
                        0.14f, 1.85f);

                if (_playerArkThrusters != null)
                {
                    int playerDriveMode = ship.WarpActive || turboEngaged ? 2 : (throttle < 0.25f ? 0 : 1);
                    _playerArkThrusters.ApplyReactorAndThreatState(
                        playerDriveMode,
                        _lastEngineThrusterPips,
                        Mathf.Clamp01(throttle * 0.55f + _thrusterBoostBlend * 0.45f),
                        fuelDepleted: false,
                        hasActiveThreat: HasActiveMothershipThreat,
                        dt: dt,
                        clockSeconds: PhysicsWorld.SimulationClockSeconds);
                }
                else if (_customShipThrusters.Count > 0)
                {
                    float trailAlpha = Mathf.Clamp01(0.48f + Mathf.Clamp01(effectiveThrottle) * 0.38f + _thrusterBoostBlend * 0.12f);
                    Color customTrailStart = Color.Lerp(
                        new Color(_customThrusterIdentityColor.r, _customThrusterIdentityColor.g, _customThrusterIdentityColor.b, trailAlpha),
                        new Color(_customThrusterCoreColor.r, _customThrusterCoreColor.g, _customThrusterCoreColor.b, Mathf.Min(0.96f, trailAlpha + 0.12f)),
                        Mathf.Clamp01(0.28f + _thrusterBoostBlend * 0.62f));
                    Color customTrailEnd = new Color(_customThrusterWakeColor.r, _customThrusterWakeColor.g, _customThrusterWakeColor.b, 0.0f);

                    if (_shipEngineLight != null)
                    {
                        _shipEngineLight.range = (16f + _thrusterBoostBlend * 10.5f) * _customEngineLightRangeScale;
                        _shipEngineLight.intensity = 1.0f + effectiveThrottle * 1.9f + _thrusterBoostBlend * 2.0f;
                        _shipEngineLight.color = Color.Lerp(_customThrusterLightColor, _customThrusterCoreColor, _thrusterBoostBlend * 0.45f);
                    }

                    float trailThrottleScale = Mathf.Lerp(0.68f, 1.0f, Mathf.Clamp01(effectiveThrottle / 1.1f));
                    for (int i = 0; i < _customShipTrails.Count; i++)
                    {
                        float baseW = i < _customShipTrailBaseWidths.Count ? _customShipTrailBaseWidths[i] : 0.30f;
                        SyncTrailColor(
                            _customShipTrails[i],
                            customTrailStart,
                            customTrailEnd,
                            Mathf.Lerp(baseW * trailThrottleScale, baseW * 1.65f, _thrusterBoostBlend));
                    }

                    Vector3 shipWorldPos = _shipRoot.transform.position;
                    float now = Time.time;
                    for (int i = 0; i < _customShipThrusters.Count; i++)
                    {
                        float scaleFactor = i < _customShipThrusterScales.Count ? _customShipThrusterScales[i] : 1.0f;
                        _customShipThrusters[i]?.ApplyState(effectiveThrottle * scaleFactor, 0f, shipWorldPos, now, _thrusterBoostBlend);
                    }
                }
                else
                {
                    Color liveTrailStart = Color.Lerp(
                        new Color(0.18f, 0.94f, 1.00f, Mathf.Lerp(0.58f, 0.88f, Mathf.Clamp01(effectiveThrottle / 1.1f))),
                        new Color(0.76f, 0.94f, 1.00f, 0.96f),
                        _thrusterBoostBlend * 0.45f);
                    if (_thrusterBoostBlend > 0.35f)
                    {
                        liveTrailStart = Color.Lerp(liveTrailStart, new Color(1.00f, 0.80f, 0.28f, 0.96f), Mathf.Clamp01((_thrusterBoostBlend - 0.35f) * 1.15f));
                    }
                    Color liveTrailEnd = Color.Lerp(
                        new Color(0.28f, 0.24f, 1.00f, 0.0f),
                        new Color(0.72f, 0.22f, 1.00f, 0.0f),
                        _thrusterBoostBlend);

                    if (_shipEngineLight != null)
                    {
                        _shipEngineLight.range = 18f + _thrusterBoostBlend * 10.5f;
                        _shipEngineLight.intensity = 1.0f + effectiveThrottle * 1.9f + _thrusterBoostBlend * 2.0f;
                        _shipEngineLight.color = Color.Lerp(new Color(0.18f, 0.88f, 1.00f), new Color(1.00f, 0.78f, 0.30f), _thrusterBoostBlend * 0.72f);
                    }
                    SyncTrailColor(_shipTrail, liveTrailStart, liveTrailEnd, Mathf.Lerp(0.38f, 0.96f, _thrusterBoostBlend));
                    SyncTrailColor(_shipTrailLower, liveTrailStart, liveTrailEnd, Mathf.Lerp(0.22f, 0.62f, _thrusterBoostBlend));
                    SyncTrailColor(_shipTrailPort, liveTrailStart, liveTrailEnd, Mathf.Lerp(0.32f, 0.84f, _thrusterBoostBlend));
                    SyncTrailColor(_shipTrailStarboard, liveTrailStart, liveTrailEnd, Mathf.Lerp(0.32f, 0.84f, _thrusterBoostBlend));

                    Vector3 shipWorldPos = _shipRoot.transform.position;
                    float now = Time.time;
                    _shipThruster?.ApplyState(effectiveThrottle, 0f, shipWorldPos, now, _thrusterBoostBlend);
                    _shipThrusterLower?.ApplyState(effectiveThrottle * 0.90f, 0f, shipWorldPos, now, _thrusterBoostBlend);
                    _shipThrusterPort?.ApplyState(effectiveThrottle * 0.96f, 0f, shipWorldPos, now, _thrusterBoostBlend);
                    _shipThrusterStarboard?.ApplyState(effectiveThrottle * 0.96f, 0f, shipWorldPos, now, _thrusterBoostBlend);
                }
            }
        }

        private void EnsureTurboTimeDilationLens()
        {
            if (_turboTimeLensGo != null && _turboTimeLensMat != null) return;
            if (_worldRoot == null) return;

            var sh = Resources.Load<Shader>(TurboTimeDilationLensShaderResource)
                  ?? Shader.Find("PlanetDiscover/VFX/TurboTimeDilationLens");
            if (sh == null) return;

            if (_turboTimeLensMesh == null)
            {
                _turboTimeLensMesh = new Mesh
                {
                    name = "TurboTimeDilationLensQuad",
                    vertices = new[]
                    {
                        new Vector3(-0.5f, -0.5f, 0f),
                        new Vector3(-0.5f,  0.5f, 0f),
                        new Vector3( 0.5f,  0.5f, 0f),
                        new Vector3( 0.5f, -0.5f, 0f)
                    },
                    uv = new[]
                    {
                        new Vector2(0f, 0f),
                        new Vector2(0f, 1f),
                        new Vector2(1f, 1f),
                        new Vector2(1f, 0f)
                    },
                    colors = new[] { Color.white, Color.white, Color.white, Color.white },
                    triangles = new[] { 0, 1, 2, 0, 2, 3 }
                };
                _turboTimeLensMesh.RecalculateNormals();
                _turboTimeLensMesh.RecalculateBounds();
            }

            _turboTimeLensMat = new Material(sh) { name = "Mat_TurboTimeDilationLens" };
            _turboTimeLensMat.SetFloat("_Intensity", 0f);
            _turboTimeLensMat.SetFloat("_DistortionStrength", 0.022f);
            _turboTimeLensMat.SetFloat("_ChromaticSplit", 0.0085f);
            _turboTimeLensMat.SetFloat("_TimeScaleFactor", 1.0f);

            _turboTimeLensGo = new GameObject("ShipTurboTimeDilationLens");
            _turboTimeLensGo.transform.SetParent(_worldRoot, false);
            _turboTimeLensGo.AddComponent<MeshFilter>().sharedMesh = _turboTimeLensMesh;
            var mr = _turboTimeLensGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _turboTimeLensMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _turboTimeLensGo.SetActive(false);
        }

        private void SyncTurboTimeDilationVisuals(float dt, bool warpActive)
        {
            if (_shipRoot == null) return;

            // Anéis supersônicos/temporais descolando na esteira durante Turbo ativo
            if (!warpActive && _turboVisualIntensity > 0.42f)
            {
                _turboWakeRingCooldown -= dt;
                if (_turboWakeRingCooldown <= 0f)
                {
                    _turboWakeRingCooldown = Mathf.Lerp(0.20f, 0.12f, _turboVisualIntensity);
                    Transform st = _shipRoot.transform;
                    Vector3 wakePos = st.position - st.forward * 4.2f;
                    bool goldAccent = CombatState.IsWarpSurgeActive || (Mathf.FloorToInt(Time.time * 8f) % 2 == 0);
                    Color ringCol = goldAccent
                        ? new Color(1.00f, 0.80f, 0.28f)
                        : new Color(0.28f, 0.94f, 1.00f);
                    SpawnSpaceShockwaveRing(wakePos, st.rotation, ringCol, 1.15f, 8.8f + _turboVisualIntensity * 3.4f, 0.36f);
                }
            }
            else
            {
                _turboWakeRingCooldown = 0.04f;
            }

            if (_turboVisualIntensity <= 0.015f || warpActive)
            {
                if (_turboTimeLensGo != null && _turboTimeLensGo.activeSelf)
                    _turboTimeLensGo.SetActive(false);
                return;
            }

            EnsureTurboTimeDilationLens();
            if (_turboTimeLensGo == null || _turboTimeLensMat == null) return;

            Camera cam = FlightCamera;
            Vector3 shipPos = _shipRoot.transform.position;
            Vector3 viewForward = cam != null ? (shipPos - cam.transform.position).normalized : _shipRoot.transform.forward;
            if (viewForward.sqrMagnitude < 0.001f) viewForward = _shipRoot.transform.forward;

            // Posiciona a lente oca ligeiramente ATRÁS da nave no raio da câmera para o casco ficar 100% nítido!
            _turboTimeLensGo.SetActive(true);
            _turboTimeLensGo.transform.position = shipPos + viewForward * 3.8f;
            _turboTimeLensGo.transform.rotation = cam != null
                ? cam.transform.rotation
                : Quaternion.LookRotation(viewForward, Vector3.up);
            float lensScale = Mathf.Lerp(15.5f, 22.8f, _turboVisualIntensity) + Mathf.Sin(Time.time * 9.0f) * 0.45f * _turboVisualIntensity;
            _turboTimeLensGo.transform.localScale = new Vector3(lensScale, lensScale, 1f);

            _turboTimeLensMat.SetFloat("_Intensity", _turboVisualIntensity);
            _turboTimeLensMat.SetFloat("_DistortionStrength", Mathf.Lerp(0.012f, 0.028f, _turboVisualIntensity));
            _turboTimeLensMat.SetFloat("_ChromaticSplit", Mathf.Lerp(0.004f, 0.011f, _turboVisualIntensity));
            _turboTimeLensMat.SetFloat("_TimeScaleFactor", Mathf.Lerp(0.8f, 2.2f, _turboVisualIntensity));
        }

        private void ClearTurboTimeDilationLensResources()
        {
            if (_turboTimeLensGo != null)
            {
                SafeDestroy(_turboTimeLensGo);
                _turboTimeLensGo = null;
            }
            if (_turboTimeLensMat != null)
            {
                SafeDestroy(_turboTimeLensMat);
                _turboTimeLensMat = null;
            }
            if (_turboTimeLensMesh != null)
            {
                SafeDestroy(_turboTimeLensMesh);
                _turboTimeLensMesh = null;
            }
        }

        private static void SyncTrailColor(TrailRenderer tr, Color startCol, Color endCol, float startWidth)
        {
            if (tr == null) return;
            tr.startColor = startCol;
            tr.endColor = endCol;
            tr.startWidth = startWidth;
        }

        private void EnforceSpaceCameraSettings()
        {
            if (_flightCamera == null) return;
            _flightCamera.clearFlags = CameraClearFlags.SolidColor;
            _flightCamera.backgroundColor = new Color(0.004f, 0.007f, 0.018f, 1f);
            // t689u: mapa 5x maior (raio ~57 km, diâmetro ~115 km) -> far clip cobre o sistema inteiro
            _flightCamera.farClipPlane = Mathf.Max(_flightCamera.farClipPlane, SpaceCameraFarClip);
            _flightCamera.nearClipPlane = Mathf.Max(_flightCamera.nearClipPlane, SpaceCameraMinNearClip);
            var urpCamData = _flightCamera.GetComponent<UniversalAdditionalCameraData>();
            if (urpCamData != null && !urpCamData.requiresColorTexture)
                urpCamData.requiresColorTexture = true;
            if (RenderSettings.skybox != null) RenderSettings.skybox = null;
            if (RenderSettings.fog) RenderSettings.fog = false;
        }

        private float GetActiveHullVisualRadius()
        {
            float r = _session?.GetActivePilotShip()?.FlightVisualRadius ?? 3.25f;
            return (float.IsNaN(r) || float.IsInfinity(r)) ? 3.25f : Mathf.Max(2.0f, r);
        }

        private static float ExpLerpFactor(float rate, float dt)
        {
            if (dt <= 0f || rate <= 0f) return 0f;
            return 1f - Mathf.Exp(-rate * dt);
        }

        private CosmicVec3 ClampLocalPositionOutsideKeepOutSpheres(CosmicVec3 localPos, float extraMargin)
        {
            if (PhysicsWorld == null) return localPos;
            float margin = Mathf.Max(0f, extraMargin);
            CosmicVec3 pos = localPos;

            if (PhysicsWorld.Bodies != null)
            {
                for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
                {
                    var b = PhysicsWorld.Bodies[i];
                    if (b == null) continue;
                    float keepOut = SpacePlanetKeepOutRules.KeepOutRadius(b.SurfaceRadius, b.AtmosphereRadius, b.IsStar) + margin;
                    CosmicVec3 delta = pos - b.Position;
                    float dSq = delta.SqrMagnitude;
                    if (dSq < keepOut * keepOut)
                    {
                        float d = Mathf.Sqrt(dSq);
                        CosmicVec3 n = d > 1e-4f ? (delta / d) : CosmicVec3.Up;
                        pos = b.Position + n * keepOut;
                    }
                }
            }

            if (PhysicsWorld.OrbitalHubs != null)
            {
                for (int i = 0; i < PhysicsWorld.OrbitalHubs.Count; i++)
                {
                    var h = PhysicsWorld.OrbitalHubs[i];
                    if (h == null) continue;
                    bool isMothership = string.Equals(h.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                    float keepOut = isMothership
                        ? (SpaceFlightPhysicsWorld.PlanetaryMothershipCollisionRadius + margin)
                        : (SpacePlanetKeepOutRules.KeepOutRadius(h.SurfaceRadius, h.AtmosphereRadius, h.IsStar) + margin);
                    CosmicVec3 delta = pos - h.Position;
                    float dSq = delta.SqrMagnitude;
                    if (dSq < keepOut * keepOut)
                    {
                        float d = Mathf.Sqrt(dSq);
                        CosmicVec3 n = d > 1e-4f ? (delta / d) : CosmicVec3.Up;
                        pos = h.Position + n * keepOut;
                    }
                }
            }

            return pos;
        }

        private Vector3 ClampWorldPositionOutsideKeepOutSpheres(Vector3 worldPos, float extraMargin)
        {
            Vector3 local = worldPos - SpaceOriginOffset;
            CosmicVec3 clamped = ClampLocalPositionOutsideKeepOutSpheres(new CosmicVec3(local.x, local.y, local.z), extraMargin);
            return SpaceOriginOffset + ToV3(clamped);
        }

        private void SnapCameraBehindShip()
        {
            if (_flightCamera == null && Camera.main != null && IsActive)
                EnsureFlightCameraBound(Camera.main);
            if (_flightCamera == null || _shipRoot == null) return;
            EnforceSpaceCameraSettings();
            Transform st = _shipRoot.transform;
            float hullRadius = GetActiveHullVisualRadius();
            float baseFollow = Mathf.Max(11.4f, hullRadius * 2.2f);
            float baseUp = Mathf.Max(3.15f, hullRadius * 0.92f);
            float lookAhead = Mathf.Max(24f, hullRadius * 4.5f);
            Vector3 camPos = ClampWorldPositionOutsideKeepOutSpheres(st.position - st.forward * (baseFollow + 0.4f) + st.up * baseUp, extraMargin: 2.0f);
            _flightCamera.transform.position = camPos;
            Vector3 lookTarget = st.position + st.forward * lookAhead + st.up * (baseUp * 0.46f);
            Vector3 toLook = lookTarget - camPos;
            if (toLook.sqrMagnitude > 1e-4f)
                _flightCamera.transform.rotation = Quaternion.LookRotation(toLook.normalized, st.up);
            if (_spaceSkyDome != null) _spaceSkyDome.position = _flightCamera.transform.position;
            if (_deepStarsRoot != null) _deepStarsRoot.position = _flightCamera.transform.position;
            _cameraVel = Vector3.zero;
        }

        private void UpdateChaseCamera(float dt, float unscaledDt)
        {
            Camera camNow = Camera.main;
            if (_flightCamera == null && camNow != null)
                EnsureFlightCameraBound(camNow);
            if (_flightCamera == null || _shipRoot == null || PhysicsWorld == null) return;
            EnforceSpaceCameraSettings();

            if (TryUpdateKillCam(unscaledDt))
                return;

            Transform st = _shipRoot.transform;
            float hullRadius = GetActiveHullVisualRadius();
            float baseFollow = Mathf.Max(11.4f, hullRadius * 2.2f);
            float baseUp = Mathf.Max(3.15f, hullRadius * 0.92f);
            float lookAhead = Mathf.Max(24f, hullRadius * 4.5f);
            float maxBoostSafe = Mathf.Max(1f, PhysicsWorld.Ship.MaxBoostSpeed);
            float speedRatio = Mathf.Clamp01(PhysicsWorld.Telemetry.SpeedMetersPerSec / maxBoostSafe);
            ComputeWormholeCameraParams(speedRatio, out float warpExtraDist, out float targetFov, out float warpRumble);
            ComputeBlackHoleAndMagneticCameraFeel(out float bhExtraFov, out float bhTremor);
            targetFov = Mathf.Clamp(targetFov + bhExtraFov, 52f, 112f);
            float followDist = Mathf.Lerp(baseFollow, baseFollow * 1.368f, speedRatio) + warpExtraDist;
            Vector3 desiredPos = st.position - st.forward * followDist + st.up * baseUp;

            if (_cameraShakeTimer > 0f)
            {
                _cameraShakeTimer = Mathf.Max(0f, _cameraShakeTimer - Mathf.Max(0f, dt));
                if (GameSettingsManager.ScreenShakeEnabled)
                    desiredPos += UnityEngine.Random.insideUnitSphere * (_cameraShakePower * Mathf.Clamp01(_cameraShakeTimer * 3.5f));
            }
            float ambientRumble = Mathf.Max(warpRumble, bhTremor);
            if (ambientRumble > 0.002f && GameSettingsManager.ScreenShakeEnabled)
            {
                desiredPos += UnityEngine.Random.insideUnitSphere * ambientRumble;
            }

            desiredPos = ClampWorldPositionOutsideKeepOutSpheres(desiredPos, extraMargin: 2.0f);

            if (dt > 0f)
                _flightCamera.transform.position = Vector3.SmoothDamp(_flightCamera.transform.position, desiredPos, ref _cameraVel, 0.08f, float.PositiveInfinity, dt);

            Vector3 lookTarget = st.position + st.forward * lookAhead + st.up * (baseUp * 0.46f);
            Vector3 toLook = lookTarget - _flightCamera.transform.position;
            if (toLook.sqrMagnitude > 1e-4f)
            {
                Quaternion desiredRot = Quaternion.LookRotation(toLook.normalized, st.up);
                _flightCamera.transform.rotation = dt > 0f
                    ? Quaternion.Slerp(_flightCamera.transform.rotation, desiredRot, ExpLerpFactor(12.5f, dt))
                    : desiredRot;
            }

            float fovLerpSpeed = PhysicsWorld.Ship.WarpActive ? 8.5f : 5.5f;
            _flightCamera.fieldOfView = dt > 0f
                ? Mathf.Lerp(_flightCamera.fieldOfView, targetFov, ExpLerpFactor(fovLerpSpeed, dt))
                : targetFov;

            if (_spaceSkyDome != null)
                _spaceSkyDome.position = _flightCamera.transform.position;
            if (_deepStarsRoot != null)
                _deepStarsRoot.position = _flightCamera.transform.position;
        }

        private void ResetSpaceCombatBgmState()
        {
            _spaceCombatHysteresisTimer = 0f;
            _rawInSpaceCombat = false;
            _rawInSpaceBossCombat = false;
            _hasPrevVitalsForCombat = false;
            _lastPlayerHullHpForCombat = 0f;
            _lastPlayerShieldHpForCombat = 0f;
        }

        private void UpdateSpaceCombatBgmState(float unscaledDt)
        {
            bool tookRecentHit = false;
            if (CombatState != null)
            {
                if (_hasPrevVitalsForCombat)
                {
                    if (CombatState.CurrentHullHp < _lastPlayerHullHpForCombat - 0.1f
                        || CombatState.CurrentShieldHp < _lastPlayerShieldHpForCombat - 0.5f)
                    {
                        tookRecentHit = true;
                        _spaceImpactChromaPulse = Mathf.Max(_spaceImpactChromaPulse, 0.08f);
                    }
                }
                _lastPlayerHullHpForCombat = CombatState.CurrentHullHp;
                _lastPlayerShieldHpForCombat = CombatState.CurrentShieldHp;
                _hasPrevVitalsForCombat = true;
            }

            bool inCombat = IsCosmicStoryBattleActive || HasActiveMothershipThreat || tookRecentHit;
            bool inBoss = CosmicStoryBossAlive;

            if (_enemyGuards != null)
            {
                for (int i = 0; i < _enemyGuards.Count; i++)
                {
                    var g = _enemyGuards[i];
                    if (g == null || !g.IsAlive || !g.IsChasing) continue;
                    inCombat = true;
                    if (g.IsBoss) inBoss = true;
                }
            }

            if (_spaceMonsters != null)
            {
                for (int i = 0; i < _spaceMonsters.Count; i++)
                {
                    var m = _spaceMonsters[i];
                    if (m == null || !m.IsAlive) continue;
                    if (!m.InCombat && !m.PlayerTagged) continue;
                    inCombat = true;
                    if (m.Species != null && m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss)
                        inBoss = true;
                }
            }

            if (_fleetEngine != null && PhysicsWorld?.Ship != null)
            {
                var agents = _fleetEngine.CurrentAgents;
                int count = Math.Min(_fleetEngine.AgentCount, agents != null ? agents.Length : 0);
                CosmicVec3 shipPos = PhysicsWorld.Ship.Position;
                for (int i = 0; i < count; i++)
                {
                    var a = agents[i];
                    if (a.Alive == 0 || a.Faction != SpaceFleetFaction.HostileArchon) continue;
                    float distSq = (a.Position - shipPos).SqrMagnitude;
                    bool isBossAgent = i < _fleetShipMetas.Count && _fleetShipMetas[i] != null && _fleetShipMetas[i].IsBoss;
                    if (distSq <= 650f * 650f)
                        inCombat = true;
                    if (isBossAgent && distSq <= 950f * 950f)
                        inBoss = true;
                }
            }

            _rawInSpaceCombat = inCombat;
            _rawInSpaceBossCombat = inBoss;
            if (inCombat)
                _spaceCombatHysteresisTimer = SpaceCombatExitHysteresisSeconds;
            else if (_spaceCombatHysteresisTimer > 0f)
                _spaceCombatHysteresisTimer = Mathf.Max(0f, _spaceCombatHysteresisTimer - Mathf.Max(0f, unscaledDt));
        }

        private void UpdateSpacePostVolumeDynamics(float unscaledDt)
        {
            if (_spaceImpactChromaPulse > 0f)
                _spaceImpactChromaPulse = Mathf.Max(0f, _spaceImpactChromaPulse - unscaledDt * 0.45f);
            if (_spacePostVolume == null) return;
            bool warpOn = PhysicsWorld?.Ship != null && PhysicsWorld.Ship.WarpActive;
            float speedChroma = warpOn ? 0.11f : (_turboVisualIntensity * 0.045f);
            float targetChroma = Mathf.Clamp(Mathf.Max(speedChroma, _spaceImpactChromaPulse), 0f, 0.22f);
            BiomeVisualPolishUtility.SetVolumeChromaticAberration(_spacePostVolume, targetChroma);
        }

        private void SyncPlayerHullDamageRig()
        {
            if (_hullDamageRigRoot == null) return;
            float maxHull = CurrentStats.MaxHullHp;
            float hullRatio = (!(_isSpaceShipDead) && maxHull > 0.01f && CombatState != null)
                ? Mathf.Clamp01(CombatState.CurrentHullHp / maxHull)
                : 1f;

            float sparkRate = (!_isSpaceShipDead && hullRatio < 0.65f) ? Mathf.Lerp(10f, 34f, Mathf.Clamp01((0.65f - hullRatio) / 0.65f)) : 0f;
            float smokeRate = (!_isSpaceShipDead && hullRatio < 0.40f) ? Mathf.Lerp(10f, 28f, Mathf.Clamp01((0.40f - hullRatio) / 0.40f)) : 0f;
            float fireRate = (!_isSpaceShipDead && hullRatio < 0.20f) ? Mathf.Lerp(14f, 36f, Mathf.Clamp01((0.20f - hullRatio) / 0.20f)) : 0f;

            ApplyDamageEmitterRate(_hullDamageSparksPs, sparkRate);
            ApplyDamageEmitterRate(_hullDamageSmokePs, smokeRate);
            ApplyDamageEmitterRate(_hullDamageFirePs, fireRate);
        }

        private static void ApplyDamageEmitterRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
            if (rate > 0.01f)
            {
                if (!ps.isPlaying) ps.Play();
            }
            else if (ps.isEmitting)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private Cubemap BuildOrGetSpaceStudioEnvironmentCubemap()
        {
            if (_spaceStudioEnvCubemap != null) return _spaceStudioEnvCubemap;
            const int size = 256;
            Cubemap cube = null;
            try
            {
                cube = new Cubemap(size, TextureFormat.RGBAHalf, true)
                {
                    name = "SpaceStudioEnvironment_HDR",
                    hideFlags = HideFlags.DontSave,
                    filterMode = FilterMode.Trilinear
                };
            }
            catch (Exception)
            {
                return null;
            }

            Vector3 sunDir = new Vector3(0.45f, 0.32f, 0.83f).normalized;
            var pixels = new Color[size * size];

            for (int f = 0; f < 6; f++)
            {
                CubemapFace face = (CubemapFace)f;
                for (int y = 0; y < size; y++)
                {
                    float v = (y + 0.5f) / size * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f;
                        Vector3 d = CubemapTexelDirection(face, u, v);

                        // Base espaco profundo
                        float r = 0.008f;
                        float g = 0.013f;
                        float b = 0.028f;

                        // Plano galactico / nebulosa fria-dourada suave para reflexos metalicos ricos
                        float band = Mathf.Exp(-Mathf.Pow(d.y * 2.4f + d.x * 0.45f, 2f) * 3.8f);
                        float swirl = 0.5f + 0.5f * Mathf.Sin(d.x * 5.2f + d.z * 3.7f) * Mathf.Cos(d.z * 4.1f - d.y * 6.0f);
                        r += band * (0.045f + 0.035f * swirl);
                        g += band * (0.085f + 0.045f * (1f - swirl));
                        b += band * (0.180f + 0.065f * swirl);

                        // Planetshine azul-ciano suave vindo de baixo
                        float bounce = Mathf.Clamp01(-d.y) * 0.14f;
                        r += bounce * 0.18f;
                        g += bounce * 0.48f;
                        b += bounce * 0.78f;

                        // Disco solar HDR + corona para reflexos especulares nitidos nos cascos PBR
                        float sunDot = Mathf.Max(0f, Vector3.Dot(d, sunDir));
                        float sunCorona = Mathf.Pow(sunDot, 22f) * 0.24f;
                        float sunDisc = Mathf.Pow(sunDot, 420f) * 1.15f;
                        r += (sunCorona + sunDisc) * 1.00f;
                        g += (sunCorona + sunDisc) * 0.92f;
                        b += (sunCorona + sunDisc) * 0.74f;

                        // Campo estelar deterministico de baixa frequencia
                        uint h = (uint)(x * 73856093 ^ y * 19349663 ^ f * 83492791);
                        h ^= h >> 13;
                        h *= 1274126177u;
                        h ^= h >> 16;
                        if ((h & 0x3FFu) == 0u)
                        {
                            float starBoost = 0.35f + (((h >> 10) & 0xFFu) / 255f) * 0.43f;
                            float temp = ((h >> 18) & 0xFFu) / 255f;
                            r += starBoost * Mathf.Lerp(0.75f, 1.00f, temp);
                            g += starBoost * Mathf.Lerp(0.88f, 0.94f, temp);
                            b += starBoost * Mathf.Lerp(1.00f, 0.78f, temp);
                        }

                        r = Mathf.Clamp(r, 0f, 1.35f);
                        g = Mathf.Clamp(g, 0f, 1.35f);
                        b = Mathf.Clamp(b, 0f, 1.35f);
                        pixels[y * size + x] = new Color(r, g, b, 1f);
                    }
                }
                cube.SetPixels(pixels, face);
            }

            cube.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            _spaceStudioEnvCubemap = cube;
            return _spaceStudioEnvCubemap;
        }

        private static Vector3 CubemapTexelDirection(CubemapFace face, float u, float v)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1f, -v, -u).normalized;
                case CubemapFace.NegativeX: return new Vector3(-1f, -v, u).normalized;
                case CubemapFace.PositiveY: return new Vector3(u, 1f, v).normalized;
                case CubemapFace.NegativeY: return new Vector3(u, -1f, -v).normalized;
                case CubemapFace.PositiveZ: return new Vector3(u, -v, 1f).normalized;
                default: return new Vector3(-u, -v, -1f).normalized;
            }
        }

        private SpaceFlightHudOverlay ResolveHudOverlay()
        {
            if (_hudOverlay != null) return _hudOverlay;
            if (!Application.isPlaying) return null;
            float now = Time.unscaledTime;
            if (now < _nextHudOverlayLookupUnscaledTime) return null;
            _nextHudOverlayLookupUnscaledTime = now + 1.5f;
            _hudOverlay = GetComponent<SpaceFlightHudOverlay>() ?? FindFirstObjectByType<SpaceFlightHudOverlay>();
            return _hudOverlay;
        }

        internal SpaceLootGrantResult GrantAndAnnounceSpaceLoot(
            SpaceLootSourceKind sourceKind,
            string speciesId,
            string planetId,
            int level,
            bool isElite,
            bool isBoss,
            string sourceDisplayName)
        {
            if (_session == null) return new SpaceLootGrantResult();
            var leader = _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            double luck = KillDropRules.ResolveLuckMultiplier(leader, leader);
            var rng = _session.Rng ?? new System.Random();
            List<SpaceLootCandidate> drops = SpaceLootDropSystem.RollSpaceKillLoot(
                sourceKind,
                speciesId,
                planetId,
                level,
                isElite,
                isBoss,
                rng,
                luck);
            return GrantAndAnnounceSpaceLoot(sourceKind, drops, sourceDisplayName);
        }

        internal SpaceLootGrantResult GrantAndAnnounceSpaceLoot(
            SpaceLootSourceKind sourceKind,
            List<SpaceLootCandidate> explicitDrops,
            string sourceDisplayName)
        {
            if (_session == null || explicitDrops == null || explicitDrops.Count == 0)
                return new SpaceLootGrantResult();

            SpaceLootGrantResult result = _session.GrantSpaceLootDirectToBackpack(explicitDrops, notifyStateChanged: true)
                ?? new SpaceLootGrantResult();

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            if (result.Entries != null && result.Entries.Count > 0)
            {
                var hud = ResolveHudOverlay();
                if (hud != null)
                {
                    hud.NotifySpaceLootToBag(result.Entries, sourceDisplayName);
                }
                else if (result.TotalAddedToBackpack > 0 || result.TotalRoutedToOverflow > 0)
                {
                    OnToastMessage?.Invoke(SpaceLootLocalizationCatalog.FormatLootSummaryToast(
                        lang,
                        result.TotalAddedToBackpack,
                        result.TotalRoutedToOverflow));
                }
            }

            if (result.TotalRoutedToOverflow > 0)
            {
                float nowWarn = Application.isPlaying ? Time.unscaledTime : _lastSpaceOverflowWarnUnscaledTime + SpaceOverflowWarnCooldownSeconds + 0.1f;
                if (nowWarn - _lastSpaceOverflowWarnUnscaledTime >= SpaceOverflowWarnCooldownSeconds)
                {
                    _lastSpaceOverflowWarnUnscaledTime = nowWarn;
                    OnToastMessage?.Invoke(SpaceLootLocalizationCatalog.FormatOverflowWarning(lang, result.TotalRoutedToOverflow));
                }
            }

            // Regra de audio: sem SFX de drop no chao; SOV/Dust/XP silenciosos; apenas UM pickup suave quando entra item real!
            if (result.TotalAddedToBackpack > 0 || result.TotalRoutedToOverflow > 0)
            {
                float nowSfx = Application.isPlaying ? Time.unscaledTime : _lastSpaceLootPickupSfxUnscaledTime + SpaceLootPickupSfxCooldownSeconds + 0.1f;
                if (nowSfx - _lastSpaceLootPickupSfxUnscaledTime >= SpaceLootPickupSfxCooldownSeconds)
                {
                    _lastSpaceLootPickupSfxUnscaledTime = nowSfx;
                    MysticAudioRuntimeService.PlayGeneral("world_item_pickup", Vector3.zero, 0.42f, is2D: true, pitchJitter: 0.03f);
                }
            }

            return result;
        }

        private GameObject BuildRingLine(Transform parent, string objName, float radius, Color color, float width)
        {
            EnsureHeavyAssetsLoaded();
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.textureMode = LineTextureMode.Stretch;
            lr.widthMultiplier = width;
            lr.material = _orbitLineMat ?? _lineMat;
            lr.startColor = color;
            lr.endColor = color;
            int segs = radius > 200f ? 160 : 48; // t689u: anéis de acoplagem agora têm km de raio
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            return go;
        }

        /// <summary>
        /// Normaliza escala e centraliza o centro geométrico de qualquer FBX/GLB usando sharedMesh.bounds
        /// (funciona 100% mesmo quando a hierarquia ainda está inativa durante BuildSpaceWorld3D!).
        /// </summary>
        private static void FitAndCenterVisualModel(GameObject root, float targetRadius)
        {
            if (root == null) return;
            root.transform.localPosition = Vector3.zero;
            root.transform.localScale = Vector3.one;

            bool hasBounds = false;
            Bounds localBounds = default;
            Matrix4x4 rotBasis = Matrix4x4.Rotate(root.transform.localRotation);
            Matrix4x4 rootWorldToRotated = rotBasis * root.transform.worldToLocalMatrix;

            var meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, mf.sharedMesh.bounds, rootWorldToRotated * mf.transform.localToWorldMatrix);
            }

            var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || smr.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, smr.sharedMesh.bounds, rootWorldToRotated * smr.transform.localToWorldMatrix);
            }

            if (!hasBounds)
            {
                NormalizeVisualRadius(root, targetRadius);
                return;
            }

            float maxExtent = Mathf.Max(localBounds.extents.x, Mathf.Max(localBounds.extents.y, localBounds.extents.z));
            if (maxExtent > 0.0001f)
            {
                float scale = targetRadius / maxExtent;
                root.transform.localScale = Vector3.one * scale;
                root.transform.localPosition = -localBounds.center * scale;
            }
        }

        private static void EncapsulateMeshBounds(ref bool hasBounds, ref Bounds target, Bounds meshBounds, Matrix4x4 toRootLocal)
        {
            Vector3 c = meshBounds.center;
            Vector3 e = meshBounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = toRootLocal.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                if (!hasBounds)
                {
                    target = new Bounds(corner, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    target.Encapsulate(corner);
                }
            }
        }

        private static void NormalizeVisualRadius(GameObject root, float targetRadius)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            float maxExtent = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z));
            if (maxExtent > 0.001f)
            {
                float scale = targetRadius / maxExtent;
                root.transform.localScale = Vector3.one * scale;
            }
        }

        private static Vector3 ToV3(CosmicVec3 v) => new Vector3(v.X, v.Y, v.Z);
        private static Quaternion ToQ(CosmicQuat q) => new Quaternion(q.X, q.Y, q.Z, q.W);

        private void ClearSpaceWorldOwnedMaterials()
        {
            for (int i = 0; i < _spaceWorldOwnedMats.Count; i++)
            {
                if (_spaceWorldOwnedMats[i] != null)
                    SafeDestroy(_spaceWorldOwnedMats[i]);
            }
            _spaceWorldOwnedMats.Clear();
        }

        private void ClearCachedSpaceProceduralMaterials()
        {
            ClearSpaceWorldOwnedMaterials();

            foreach (var kv in _boltGlowMatCache)
            {
                if (kv.Value != null)
                    SafeDestroy(kv.Value);
            }
            _boltGlowMatCache.Clear();

            foreach (var kv in _cosmicOrdnanceMatCache)
            {
                if (kv.Value != null)
                    SafeDestroy(kv.Value);
            }
            _cosmicOrdnanceMatCache.Clear();

            DestroyAndClearMat(ref _missileHullMat);
            DestroyAndClearMat(ref _missileWarheadMat);
            DestroyAndClearMat(ref _missileFinMat);
            DestroyAndClearMat(ref _missileFlameOuterMat);
            DestroyAndClearMat(ref _missileFlameCoreMat);
            DestroyAndClearMat(ref _cometTrailCoreMat);
            DestroyAndClearMat(ref _cometTrailHazeMat);
            DestroyAndClearMat(ref _cometSparkMat);
            DestroyAndClearMat(ref _missileCrossedPlumeMat);
            DestroyAndClearMat(ref _missileAfterburnerRingMat);
            DestroyAndClearMat(ref _cometDarkSmokeMat);
            DestroyAndClearMat(ref _alliedFleetLaserMat);
            DestroyAndClearMat(ref _hostileFleetLaserMat);
            DestroyAndClearMat(ref _debrisSmokeTrailMat);
            DestroyAndClearMat(ref _debrisSparkTrailMat);
            DestroyAndClearMat(ref _cometDustTailMat);
            DestroyAndClearMat(ref _sunSurfaceMat);
            DestroyAndClearMat(ref _sunCoronaInnerMat);
            DestroyAndClearMat(ref _sunCoronaOuterMat);
            DestroyAndClearMat(ref _sunFlareMat);
            DestroyAndClearMat(ref _sacredShieldDomeMat);
            DestroyAndClearMat(ref _sacredShieldDiscMat);
            DestroyAndClearMat(ref _sacredShieldSpacetimeMat);
            DestroyAndClearMat(ref _sacredHealingDomeMat);
            DestroyAndClearMat(ref _sacredHealingDiscMat);
            DestroyAndClearMat(ref _sacredHealingSpacetimeMat);
            DestroyAndClearMat(ref _shipForceFieldMat);
            DestroyAndClearMat(ref _hullDamageSparkMat);
            DestroyAndClearMat(ref _hullDamageSmokeMat);
            DestroyAndClearMat(ref _hullDamageFireMat);
            DestroyAndClearMat(ref _planetTexCarrierMat);

            if (_orbitLineMat != null && _orbitLineMat != _lineMat)
                SafeDestroy(_orbitLineMat);
            _orbitLineMat = null;
            DestroyAndClearMat(ref _additiveTrailMat);
            DestroyAndClearMat(ref _lineMat);

            if (_ownsLitTemplate && _litTemplate != null)
            {
                if (_transparentTemplate == _litTemplate) _transparentTemplate = null;
                SafeDestroy(_litTemplate);
                _litTemplate = null;
                _ownsLitTemplate = false;
            }
            _heavyAssetsLoaded = false;
        }

        private static void DestroyAndClearMat(ref Material mat)
        {
            if (mat != null)
            {
                SafeDestroy(mat);
                mat = null;
            }
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
