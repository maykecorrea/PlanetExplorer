using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.FrontierPlanets
{
    public enum FrontierInteractKind
    {
        Altar = 0,
        Guardian = 1,
        ConquestGate = 2,
        ReturnBeacon = 3
    }

    /// <summary>
    /// Official <see cref="IWorldInteractable"/> marker for the 4 playable frontier surface stations
    /// (Survey Altar, Guardian Boss, Conquest RTS Gate, and Return-to-Orbit Droplet Beacon).
    /// Every instance always owns active 3D mesh renderers with valid non-error materials (&lt; 24m extent).
    /// </summary>
    public sealed class FrontierPlanetInteractable : MonoBehaviour, IWorldInteractable
    {
        public FrontierInteractKind Kind;
        public string InteractableId = "";
        public float SearchRadiusMeters = 5.2f;
        public float VisualSearchRadiusMeters => Mathf.Clamp(SearchRadiusMeters, 0.8f, 12f);
    }

    /// <summary>
    /// Playable in-place 3D planetary surface/outpost runtime controller for all 11 frontier planets
    /// (<c>planet_vulcan</c> + 10 <c>ExtraCosmosConquestPlanetIds</c>) without requiring extra
    /// <c>.unity</c> scenes or <c>EditorBuildSettings.asset</c> changes.
    /// Snapshots and restores every active camera, directional light, skybox, fog, and ambient setting
    /// so returning to space flight leaves the orbital view identical.
    /// Uses real PNG UI icons only (zero Unicode emoji/icon glyphs) and procedural geometry (zero CreatePrimitive).
    /// </summary>
    public sealed class FrontierPlanetSurfaceRuntimeController : MonoBehaviour
    {
        private const string RootObjectName = "FrontierPlanetSurfaceRoot";
        private const string ModalOwnerKey = "frontier_planet_surface_modal";
        private const string CursorOwnerKey = "frontier_planet_surface_cursor";
        private const string MountAllowedSceneName = "Scene_Secret_FrontierSurface";

        private const string IconLaunchShipPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string IconWarningPath = "Textures/UI/Icons/icon_ui_warning_overload";
        private const string IconAltarPath = "Textures/UI/SecretPlanets/Icons/icon_secret_altar";
        private const string IconStrikePath = "Textures/UI/SecretPlanets/Icons/icon_secret_strike";
        private const string IconConquestGatePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_archon_gate";
        private const string IconCheckPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_check";
        private const string IconClosePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";
        private const string IconStarPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_star";
        private const string IconOrbitalPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_orbital";

        private const string DropletPrimaryShipPath = "Models/Ships/Armada/ship_anu_solar_interceptor";
        private const string DropletFallbackShipPath = "Models/Ships/ship_cosmic_base";

        private const string SfxConfirmChimePath = "Audio/SFX/mystic_general/gen_ui_confirm_chime";
        private const string SfxQuestCompletePath = "Audio/SFX/mystic_general/gen_ui_quest_complete";
        private const string SfxDockLatchPath = "Audio/SFX/mystic_general/gen_space_dock_latch";
        private const string SfxModalClosePath = "Audio/SFX/mystic_general/gen_ui_modal_close";

        private const string SurveyPrefPrefix = "pd_frontier_surveyed_";
        private const string BossPrefPrefix = "pd_frontier_boss_";

        private const float BaseHeroMoveSpeed = 6.8f;
        private const float AttackRangeMeters = 6.8f;
        private const float AttackCooldownSec = 0.52f;
        private const float GuardianAggroRadiusMeters = 19.0f;
        private const float GuardianLeashRadiusMeters = 26.0f;
        private const float GuardianMeleeRangeMeters = 4.6f;
        private const float GuardianPulseRadiusMeters = 7.6f;
        private const float GuardianAttackIntervalSec = 3.2f;
        private const float GuardianMeleeTelegraphSec = 0.90f;
        private const float GuardianPulseTelegraphSec = 1.20f;
        private const float GuardianMoveSpeedMetersPerSec = 3.6f;
        private const float GuardianPatrolMaxSpeedMetersPerSec = 4.6f;
        private const float GuardianBodyRadiusMeters = 1.25f;
        private const float GuardianBodyHeightMeters = 3.2f;
        private const float GuardianMaxStepUpMeters = 0.75f;
        private const float GuardianBoundaryMarginMeters = 2.5f;
        private const float GuardianHeroMinSeparationMeters = GuardianBodyRadiusMeters + CharacterCollisionSweep.DefaultRadius + 0.16f;
        private const float GuardianSeparationSpeedMetersPerSec = 6.0f;
        private const float GuardianStuckFlipSec = 0.6f;
        private const float OutOfCombatRegenDelaySec = 4.5f;
        private const float RecoveryInvulnSec = 2.6f;

        private static readonly Vector3 IsolatedWorldOrigin = new Vector3(0f, -2400f, 0f);
        private static readonly Vector2 AltarLocalXZ = new Vector2(0f, 24f);
        private static readonly Vector2 GuardianLocalXZ = new Vector2(26f, 10f);
        private static readonly Vector2 ConquestGateLocalXZ = new Vector2(-26f, 10f);
        private static readonly Vector2 ReturnBeaconLocalXZ = new Vector2(0f, -22f);
        private static readonly Vector2 HeroSpawnLocalXZ = new Vector2(0f, -12f);
        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };

        private static readonly HashSet<string> SessionSurveyedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> SessionBossClearedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static FrontierPlanetSurfaceRuntimeController ActiveInstance { get; private set; }

        public FrontierPlanetSurfaceSpec CurrentSpec { get; private set; }
        public Vector3 WorldOrigin => IsolatedWorldOrigin;
        public float PlayableRadiusMeters { get; private set; } = 68f;
        public Camera SurfaceCamera { get; private set; }
        public Transform HeroTransform => _heroGo != null ? _heroGo.transform : null;
        public GameObject AltarObject => _altarGo;
        public GameObject GuardianObject => _guardianGo;
        public GameObject ConquestGateObject => _conquestGateGo;
        public GameObject ReturnBeaconObject => _returnBeaconGo;
        public bool IsSurveyed { get; private set; }
        public bool IsGuardianDefeated { get; private set; }
        public int GuardianHp { get; private set; }
        public int GuardianMaxHp { get; private set; }
        public int HeroHp { get; private set; }
        public int HeroMaxHp { get; private set; }
        public bool IsLoreModalOpen => _loreModalOpen;
        public int VisualGuardFailureCount { get; private set; }

        private struct SavedCameraState
        {
            public Camera Cam;
            public bool WasEnabled;
            public string OriginalTag;
        }

        private struct SavedLightState
        {
            public Light LightComp;
            public bool WasEnabled;
        }

        private struct RenderEnvironmentSnapshot
        {
            public Material Skybox;
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogDensity;
            public float FogStartDistance;
            public float FogEndDistance;
            public AmbientMode AmbientMode;
            public Color AmbientLight;
            public Color AmbientSkyColor;
            public Color AmbientEquatorColor;
            public Color AmbientGroundColor;
            public float AmbientIntensity;
            public DefaultReflectionMode DefaultReflectionMode;
            public Texture CustomReflectionTexture;
            public float ReflectionIntensity;
            public Color SubtractiveShadowColor;
            public Light Sun;
        }

        private sealed class ActiveSlashVfx
        {
            public GameObject Go;
            public Material Mat;
            public float Elapsed;
            public float Duration;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public Color BaseColor;
            public float RiseSpeed;
            public float SpinDegPerSec;
        }

        private sealed class FallbackHeroRig
        {
            public Transform LeftArm;
            public Transform RightArm;
            public Transform LeftLeg;
            public Transform RightLeg;
            public Transform Cape;
            public Transform BladePivot;
            public float GaitPhase;
        }

        private GameSession _session;
        private Action _onReturnToOrbit;
        private Action<string> _onLaunchConquest;
        private bool _envSaved;
        private bool _envRestored;
        private bool _exiting;
        private bool _deferCursorReleaseForHandoff;
        private bool _initialized;

        private RenderEnvironmentSnapshot _prevEnv;
        private Material _surfaceSkyboxMat;
        private readonly List<SavedCameraState> _suspendedCameras = new List<SavedCameraState>();
        private readonly List<SavedLightState> _suspendedDirLights = new List<SavedLightState>();

        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private readonly List<Texture2D> _runtimeTextures = new List<Texture2D>();
        private readonly Dictionary<int, Sprite> _runtimeSprites = new Dictionary<int, Sprite>();
        private readonly List<FrontierPlanetInteractable> _interactables = new List<FrontierPlanetInteractable>();
        private readonly List<ActiveSlashVfx> _activeVfx = new List<ActiveSlashVfx>();
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private Transform _worldRoot;
        private Light _sunLight;
        private Transform _skyDomeTransform;
        private Transform _orbitalPlanetSpin;
        private Transform _ambientParticlesAnchor;

        private GameObject _heroGo;
        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private HeroAnimationController _heroAnim;
        private FallbackHeroRig _fallbackRig;
        private float _heroFootOffsetY;
        private float _floorLocalY;
        private float _attackCd;
        private float _heroSwingAnimTimer;
        private float _lastCombatClock = -999f;
        private float _recoveryInvulnTimer;

        private GameObject _altarGo;
        private Transform _altarCrystal;
        private Material _altarCrystalMat;
        private Light _altarLight;
        private GameObject _altarRuneRing;
        private ParticleSystem _altarSparkles;

        private GameObject _guardianGo;
        private GameObject _guardianModelHost;
        private Transform _guardianWorldCanvasTr;
        private Image _guardianWorldHpFill;
        private Text _guardianWorldNameText;
        private GameObject _guardianTelegraphRing;
        private Material _guardianTelegraphRingMat;
        private GameObject _guardianTelegraphFill;
        private Material _guardianTelegraphFillMat;
        private GameObject _guardianHpRing;
        private Material _guardianHpRingMat;
        private Light _guardianLight;
        private float _guardianAttackTimer = 2.4f;
        private float _guardianTelegraphTimer;
        private float _guardianTelegraphDuration = 1.0f;
        private bool _guardianTelegraphIsPulse;
        private float _guardianHitFlashTimer;
        private int _guardianLevel = 15;
        private int _guardianAtk = 20;
        private bool _guardianEngagedAnnounced;
        private Vector3 _guardianLocalPos;
        private Transform _terrainTransform;
        private readonly Transform[] _guardianIgnoreScratch = new Transform[3];
        private Func<float, float, bool> _guardianIsWalkableFn;
        private Func<float, float, float> _guardianSampleFloorFn;
        private Transform _guardianActiveParent;
        private float _guardianActiveWorldRefY;
        private float _guardianActiveMaxRadius;
        private float _guardianActiveCurRadiusSq;
        private Vector2 _guardianActiveHeroLocalXZ;
        private float _guardianActiveHeroDistSq;
        private int _guardianDetourSide = 1;
        private float _guardianStuckTimer;

        private GameObject _conquestGateGo;
        private Transform _gateVortex;
        private Light _gateLight;

        private GameObject _returnBeaconGo;
        private Transform _dropletShipHover;
        private Transform _beaconPulseRing;

        private Mesh _slashArcMesh;
        private Mesh _flatQuadMesh;
        private Texture2D _ringTex;
        private Texture2D _slashTex;
        private Texture2D _moteTex;

        private float _clock;
        private float _orbitYawDeg = 0f;
        private float _orbitPitchDeg = 18f;
        private float _orbitDistMeters = 10.5f;
        private bool _orbitDragging;
        private Vector2 _lastPointerPos;

        private FrontierPlanetInteractable _nearestInteractable;
        private bool _loreModalOpen;
        private bool _lastSurveyWasNewClaim;
        private int _lastSurveyXp;
        private int _lastSurveyMinerals;
        private int _lastSurveyDust;
        private GameLanguage _lastLang = GameLanguage.BR;

        // Cached terrain colors and shaping seed
        private Color _groundColor;
        private Color _secondaryGroundColor;
        private Color _accentColor;
        private Color _skyTopColor;
        private Color _skyHorizonColor;
        private Color _fogColor;
        private Color _sunColor;
        private float _terrainSeed;

        // HUD widgets (uGUI, Obsidian aesthetic, real PNG icons only)
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _hudBiomeText;
        private Text _hudPlanetTitleText;
        private Text _hudDangerText;
        private Text _hudLevelText;
        private Text _hudHazardText;
        private Text _hudSurveyText;
        private Image _hudSurveyIcon;
        private Text _hudGuardianStatusText;
        private Image _hudGuardianStatusIcon;
        private Image _hudConquestBadgeBg;
        private Outline _hudConquestBadgeOutline;
        private Image _hudConquestBadgeIcon;
        private Text _hudConquestBadgeText;
        private int _lastConquestBadgeState = -1;
        private GameLanguage _lastConquestBadgeLang = (GameLanguage)(-1);
        private Text _hudOrbitBtnText;
        private Text _hudHeroHpText;
        private Image _hudHeroHpFill;
        private GameObject _hudBossBarRoot;
        private Text _hudBossNameText;
        private Text _hudBossHpText;
        private Image _hudBossHpFill;
        private Text _hudBossWarnText;
        private GameObject _hudPromptRoot;
        private Image _hudPromptIcon;
        private Text _hudPromptText;
        private Text _hudControlsHintText;
        private GameObject _hudToastRoot;
        private Text _hudToastText;
        private float _toastTimer;
        private GameObject _loreModalRoot;
        private Text _loreModalHeading;
        private Text _loreModalPlanetName;
        private Text _loreModalMeta;
        private Text _loreModalBody;
        private Text _loreModalReward;
        private Text _loreModalCloseText;

        /// <summary>
        /// Spawns and activates an isolated, playable 3D frontier planet surface directly inside the current scene,
        /// suspending active space-flight cameras/lights and saving all RenderSettings for exact restoration on exit.
        /// </summary>
        public static FrontierPlanetSurfaceRuntimeController LaunchInPlace(
            string planetId,
            GameSession session,
            Action onReturnToOrbit,
            Action<string> onLaunchConquest)
        {
            if (ActiveInstance != null)
            {
                ActiveInstance.ExitToOrbitInternal(invokeCallback: false);
            }

            var root = new GameObject(RootObjectName);
            root.transform.position = IsolatedWorldOrigin;
            root.transform.rotation = Quaternion.identity;

            var ctrl = root.AddComponent<FrontierPlanetSurfaceRuntimeController>();
            ActiveInstance = ctrl;
            ctrl.Initialize(planetId, session, onReturnToOrbit, onLaunchConquest);
            return ctrl;
        }

        private void Initialize(
            string planetId,
            GameSession session,
            Action onReturnToOrbit,
            Action<string> onLaunchConquest)
        {
            _session = session;
            _onReturnToOrbit = onReturnToOrbit;
            _onLaunchConquest = onLaunchConquest;

            CurrentSpec = FrontierPlanetSurfaceCatalog.GetSpecOrDefault(planetId);
            PlayableRadiusMeters = Mathf.Clamp(CurrentSpec.RadiusMeters * 0.5f, 64f, 80f);
            _terrainSeed = ComputeDeterministicSeed(CurrentSpec.PlanetId);

            _groundColor = ToColor(CurrentSpec.GroundColor, new Color(0.28f, 0.28f, 0.30f));
            _secondaryGroundColor = ToColor(CurrentSpec.SecondaryGroundColor, new Color(0.18f, 0.19f, 0.22f));
            _accentColor = ToColor(CurrentSpec.AccentColor, new Color(0.30f, 0.78f, 0.96f));
            _skyTopColor = ToColor(CurrentSpec.SkyTopColor, new Color(0.06f, 0.12f, 0.24f));
            _skyHorizonColor = ToColor(CurrentSpec.SkyHorizonColor, new Color(0.28f, 0.38f, 0.54f));
            _fogColor = ToColor(CurrentSpec.FogColor, Color.Lerp(_skyHorizonColor, _groundColor, 0.25f));
            _sunColor = ToColor(CurrentSpec.SunColor, new Color(1.0f, 0.94f, 0.84f));

            _lastLang = ActiveLang;
            IsSurveyed = HasCampaignFlag(SurveyPrefPrefix, SessionSurveyedKeys);
            IsGuardianDefeated = HasCampaignFlag(BossPrefPrefix, SessionBossClearedKeys);

            int heroLevel = ResolveMainHeroLevel();
            _guardianLevel = Mathf.Clamp(Mathf.Max(CurrentSpec.MinLevel, heroLevel + 1), 1, 105);
            BalancedEnemySnapshot bossSnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(_guardianLevel, MonsterCombatRank.UniqueBoss);
            GuardianMaxHp = Mathf.Max(260, bossSnap.MaxHp);
            GuardianHp = IsGuardianDefeated ? 0 : GuardianMaxHp;
            _guardianAtk = Mathf.Max(14, bossSnap.Atk);

            HeroMaxHp = ResolveHeroMaxHp(heroLevel);
            HeroHp = HeroMaxHp;

            SnapshotAndSuspendHostEnvironment();

            _worldRoot = new GameObject("FrontierSurfaceWorld").transform;
            _worldRoot.SetParent(transform, false);
            _worldRoot.localPosition = Vector3.zero;

            EnsureVfxSharedAssets();
            BuildSurfaceCamera();
            BuildLightingAndSky();
            BuildTerrain();
            BuildOceanPlaneIfNeeded();
            BuildOrbitalSisterPlanet();
            BuildPerimeterProps();
            BuildAmbientBiomeParticles();
            BuildSurveyAltar();
            BuildGuardianBossArena();
            BuildConquestRtsGate();
            BuildReturnBeaconAndDropletShip();
            SpawnPlayableHero();
            VerifyOwnInteractablesVisualGuard();

            GameCursorTheme.SetUiPointerRequired(CursorOwnerKey, true);
            BuildObsidianHud();
            UpdateCameraImmediate();
            RefreshHud(0f);

            string greeting = CurrentSpec.GetLocalizedGreeting(ActiveLang);
            if (!string.IsNullOrEmpty(greeting))
                ShowToast(greeting, 4.0f);

            PlaySfxSafe(SfxDockLatchPath, GameSfxKind.TransporterBeam, 0.75f);
            _initialized = true;
        }

        private GameLanguage ActiveLang =>
            _session != null ? _session.ActiveLanguage : LocalizationCatalog.ActiveLanguage;

        private string Tr(string key) =>
            FrontierPlanetSurfaceCatalog.GetLocalizedText(key, ActiveLang);

        private string BuildCampaignFlagKey(string prefix)
        {
            string cid = _session != null && !string.IsNullOrWhiteSpace(_session.CampaignId)
                ? _session.CampaignId.Trim()
                : "default";
            return prefix + cid + "_" + CurrentSpec.PlanetId;
        }

        private bool HasCampaignFlag(string prefix, HashSet<string> sessionSet)
        {
            string key = BuildCampaignFlagKey(prefix);
            if (sessionSet.Contains(key)) return true;
            try
            {
                return PlayerPrefs.GetInt(key, 0) == 1;
            }
            catch
            {
                return false;
            }
        }

        private bool MarkCampaignFlag(string prefix, HashSet<string> sessionSet)
        {
            string key = BuildCampaignFlagKey(prefix);
            bool already = sessionSet.Contains(key);
            if (!already)
            {
                try { already = PlayerPrefs.GetInt(key, 0) == 1; } catch { /* ignore headless */ }
            }
            if (already) return false;

            sessionSet.Add(key);
            try
            {
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.Save();
            }
            catch
            {
                // Ignore PlayerPrefs errors in restricted environments.
            }
            return true;
        }

        private int ResolveMainHeroLevel()
        {
            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                return Mathf.Max(1, _session.PlayerSquad[0].Level);
            return Mathf.Max(1, CurrentSpec.MinLevel);
        }

        private int ResolveHeroMaxHp(int heroLevel)
        {
            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                return Mathf.Max(180, _session.PlayerSquad[0].MaxHp);
            return Mathf.Max(220, 160 + heroLevel * 18);
        }

        private int ComputeHeroAttackDamage()
        {
            var leader = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            int atk = leader != null ? Mathf.Max(leader.EffectiveAtk, leader.EffectiveMag) : (26 + ResolveMainHeroLevel() * 3);
            int lv = leader != null ? Mathf.Max(1, leader.Level) : ResolveMainHeroLevel();
            return Mathf.Max(24, Mathf.RoundToInt(atk * 1.45f + lv * 4.2f));
        }

        private bool IsPlanetConquered()
        {
            return _session?.PlanetConquest != null
                && CurrentSpec != null
                && _session.PlanetConquest.IsPlanetConquered(CurrentSpec.PlanetId);
        }

        // =========================================================================
        // ENVIRONMENT SNAPSHOT, ISOLATION & EXACT RESTORE
        // =========================================================================
        private void SnapshotAndSuspendHostEnvironment()
        {
            if (_envSaved) return;

            _prevEnv = new RenderEnvironmentSnapshot
            {
                Skybox = RenderSettings.skybox,
                Fog = RenderSettings.fog,
                FogMode = RenderSettings.fogMode,
                FogColor = RenderSettings.fogColor,
                FogDensity = RenderSettings.fogDensity,
                FogStartDistance = RenderSettings.fogStartDistance,
                FogEndDistance = RenderSettings.fogEndDistance,
                AmbientMode = RenderSettings.ambientMode,
                AmbientLight = RenderSettings.ambientLight,
                AmbientSkyColor = RenderSettings.ambientSkyColor,
                AmbientEquatorColor = RenderSettings.ambientEquatorColor,
                AmbientGroundColor = RenderSettings.ambientGroundColor,
                AmbientIntensity = RenderSettings.ambientIntensity,
                DefaultReflectionMode = RenderSettings.defaultReflectionMode,
                CustomReflectionTexture = RenderSettings.customReflectionTexture,
                ReflectionIntensity = RenderSettings.reflectionIntensity,
                SubtractiveShadowColor = RenderSettings.subtractiveShadowColor,
                Sun = RenderSettings.sun
            };

            _suspendedCameras.Clear();
            Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allCameras.Length; i++)
            {
                Camera cam = allCameras[i];
                if (cam == null || cam.transform.IsChildOf(transform)) continue;
                if (cam.targetTexture != null) continue;
                if (!cam.enabled) continue;

                string origTag = cam.gameObject.tag;
                _suspendedCameras.Add(new SavedCameraState
                {
                    Cam = cam,
                    WasEnabled = cam.enabled,
                    OriginalTag = origTag
                });
                cam.enabled = false;
                if (origTag == "MainCamera")
                    cam.gameObject.tag = "Untagged";
            }

            _suspendedDirLights.Clear();
            Light[] allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l == null || l.transform.IsChildOf(transform)) continue;
                if (l.type != LightType.Directional || !l.enabled) continue;
                _suspendedDirLights.Add(new SavedLightState
                {
                    LightComp = l,
                    WasEnabled = l.enabled
                });
                l.enabled = false;
            }

            _envSaved = true;
            _envRestored = false;
        }

        private void RestoreHostEnvironmentIfNeeded()
        {
            if (!_envSaved || _envRestored) return;
            _envRestored = true;

            for (int i = 0; i < _suspendedCameras.Count; i++)
            {
                SavedCameraState s = _suspendedCameras[i];
                if (s.Cam == null) continue;
                s.Cam.enabled = s.WasEnabled;
                if (!string.IsNullOrEmpty(s.OriginalTag) && s.Cam.gameObject.tag != s.OriginalTag)
                    s.Cam.gameObject.tag = s.OriginalTag;
            }
            _suspendedCameras.Clear();

            for (int i = 0; i < _suspendedDirLights.Count; i++)
            {
                SavedLightState s = _suspendedDirLights[i];
                if (s.LightComp != null)
                    s.LightComp.enabled = s.WasEnabled;
            }
            _suspendedDirLights.Clear();

            RenderSettings.skybox = _prevEnv.Skybox;
            RenderSettings.fog = _prevEnv.Fog;
            RenderSettings.fogMode = _prevEnv.FogMode;
            RenderSettings.fogColor = _prevEnv.FogColor;
            RenderSettings.fogDensity = _prevEnv.FogDensity;
            RenderSettings.fogStartDistance = _prevEnv.FogStartDistance;
            RenderSettings.fogEndDistance = _prevEnv.FogEndDistance;
            RenderSettings.ambientMode = _prevEnv.AmbientMode;
            RenderSettings.ambientLight = _prevEnv.AmbientLight;
            RenderSettings.ambientSkyColor = _prevEnv.AmbientSkyColor;
            RenderSettings.ambientEquatorColor = _prevEnv.AmbientEquatorColor;
            RenderSettings.ambientGroundColor = _prevEnv.AmbientGroundColor;
            RenderSettings.ambientIntensity = _prevEnv.AmbientIntensity;
            RenderSettings.defaultReflectionMode = _prevEnv.DefaultReflectionMode;
            RenderSettings.customReflectionTexture = _prevEnv.CustomReflectionTexture;
            RenderSettings.reflectionIntensity = _prevEnv.ReflectionIntensity;
            RenderSettings.subtractiveShadowColor = _prevEnv.SubtractiveShadowColor;
            RenderSettings.sun = _prevEnv.Sun;
        }

        private void BuildSurfaceCamera()
        {
            var camGo = new GameObject("FrontierSurfaceCamera");
            camGo.transform.SetParent(transform, false);
            camGo.tag = "MainCamera";
            SurfaceCamera = camGo.AddComponent<Camera>();
            SurfaceCamera.nearClipPlane = 0.25f;
            SurfaceCamera.farClipPlane = 1600f;
            SurfaceCamera.fieldOfView = 58f;
            SurfaceCamera.depth = 5f;
            SurfaceCamera.cullingMask = ~0;
            SurfaceCamera.backgroundColor = _skyHorizonColor;
            SurfaceCamera.clearFlags = CameraClearFlags.Skybox;

            // Keep an AudioListener only if no active listener exists in the scene.
            AudioListener existing = FindFirstObjectByType<AudioListener>(FindObjectsInactive.Exclude);
            if (existing == null)
                camGo.AddComponent<AudioListener>();
        }

        private void BuildLightingAndSky()
        {
            // Biome Directional Sun
            var sunGo = new GameObject("FrontierBiomeSun");
            sunGo.transform.SetParent(_worldRoot, false);
            sunGo.transform.rotation = Quaternion.Euler(36f, -38f, 0f);
            _sunLight = sunGo.AddComponent<Light>();
            _sunLight.type = LightType.Directional;
            _sunLight.color = _sunColor;
            _sunLight.intensity = Mathf.Clamp(CurrentSpec.SunIntensity, 1.1f, 2.4f);
            _sunLight.shadows = LightShadows.Soft;
            _sunLight.shadowStrength = 0.72f;
            _sunLight.shadowBias = 0.04f;
            _sunLight.shadowNormalBias = 0.35f;

            ApplyBiomeRenderSettings();

            // Procedural Skybox via repo SkyAAA shader when available, plus backup sky dome mesh.
            Shader skyShader = Shader.Find("PlanetDiscover/KharDun/SkyAAA");
            if (skyShader != null && !InteractableVisualGuard.IsErrorShader(skyShader))
            {
                var skyMat = new Material(skyShader) { name = "Mat_FrontierSkyAAA", hideFlags = HideFlags.DontSave };
                skyMat.SetColor("_ZenithColor", _skyTopColor);
                skyMat.SetColor("_HorizonCool", Color.Lerp(_skyHorizonColor, _skyTopColor, 0.25f));
                skyMat.SetColor("_HorizonWarm", Color.Lerp(_skyHorizonColor, _sunColor, 0.42f));
                skyMat.SetColor("_BelowColor", Color.Lerp(_fogColor, _secondaryGroundColor, 0.45f));
                Vector3 toSun = -_sunLight.transform.forward;
                skyMat.SetVector("_SunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
                skyMat.SetColor("_SunColor", _sunColor);
                skyMat.SetColor("_CloudLit", Color.Lerp(_skyHorizonColor, _sunColor, 0.35f) * 1.15f);
                skyMat.SetColor("_CloudShadow", Color.Lerp(_skyTopColor, _fogColor, 0.55f));
                skyMat.SetFloat("_CloudCover", CurrentSpec.Biome == FrontierBiomeKind.Arid ? 0.22f : 0.42f);
                skyMat.SetFloat("_CloudSpeed", 0.008f);
                skyMat.SetColor("_MoonTint", Color.Lerp(_accentColor, Color.white, 0.55f));
                skyMat.SetFloat("_Exposure", 1.0f);
                _runtimeMaterials.Add(skyMat);
                _surfaceSkyboxMat = skyMat;
                RenderSettings.skybox = skyMat;
                if (SurfaceCamera != null) SurfaceCamera.clearFlags = CameraClearFlags.Skybox;
            }
            else
            {
                BuildFallbackSkyDome();
                if (SurfaceCamera != null) SurfaceCamera.clearFlags = CameraClearFlags.SolidColor;
            }
        }

        private void ApplyBiomeRenderSettings()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogDensity = Mathf.Clamp(CurrentSpec.FogDensity, 0.0028f, 0.0115f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(_skyTopColor, _skyHorizonColor, 0.55f) * 0.85f;
            RenderSettings.ambientEquatorColor = Color.Lerp(_fogColor, _accentColor, 0.16f) * 0.72f;
            RenderSettings.ambientGroundColor = Color.Lerp(_secondaryGroundColor, _groundColor, 0.45f) * 0.55f;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.reflectionIntensity = 0.75f;
            if (_surfaceSkyboxMat != null) RenderSettings.skybox = _surfaceSkyboxMat;
            if (_sunLight != null) RenderSettings.sun = _sunLight;
        }

        private void BuildFallbackSkyDome()
        {
            Mesh dome = BuildGradientSphereMesh("FrontierSkyDome", 900f, 32, 18, _skyTopColor, _skyHorizonColor, _fogColor, invertNormals: true);
            Shader unlit = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(unlit) { name = "Mat_FrontierSkyDome", hideFlags = HideFlags.DontSave };
            mat.color = Color.white;
            _runtimeMaterials.Add(mat);

            var go = CreateMeshObject("FrontierSkyDome", _worldRoot, dome, mat, castShadows: false, receiveShadows: false);
            go.transform.localPosition = Vector3.zero;
            _skyDomeTransform = go.transform;
        }

        // =========================================================================
        // TERRAIN MESH, VERTEX COLORS, PROCEDURAL BIOME TEXTURE & HEIGHT SAMPLER
        // =========================================================================
        private float SampleHeightLocal(float lx, float lz)
        {
            float r = Mathf.Sqrt(lx * lx + lz * lz);
            float pRad = PlayableRadiusMeters;
            float amp = Mathf.Clamp(CurrentSpec.HeightAmplitude, 1.4f, 6.2f);
            float freq = Mathf.Clamp(CurrentSpec.TerrainNoiseFreq, 0.025f, 0.095f);

            float sx = lx * freq + _terrainSeed;
            float sz = lz * freq - _terrainSeed * 0.73f;
            float n1 = Mathf.PerlinNoise(sx, sz) * 2f - 1f;
            float n2 = Mathf.PerlinNoise(sx * 2.15f + 13.7f, sz * 2.15f - 9.1f) * 2f - 1f;
            float n3 = Mathf.PerlinNoise(sx * 4.30f - 5.2f, sz * 4.30f + 21.4f) * 2f - 1f;

            float baseH;
            switch (CurrentSpec.Biome)
            {
                case FrontierBiomeKind.Volcanic:
                    baseH = (1f - Mathf.Abs(n1)) * amp * 0.78f + n2 * amp * 0.28f;
                    break;
                case FrontierBiomeKind.Crystalline:
                    float raw = (n1 * 0.65f + n2 * 0.35f) * amp * 0.55f;
                    baseH = Mathf.Round(raw * 1.4f) / 1.4f + n3 * 0.14f;
                    break;
                case FrontierBiomeKind.Arid:
                    float ridge = Mathf.Clamp(n1 * 1.45f, -0.7f, 0.85f);
                    baseH = Mathf.Round(ridge * 2.0f) * amp * 0.26f + n2 * 0.35f;
                    break;
                case FrontierBiomeKind.Oceanic:
                    baseH = Mathf.Sin(lx * 0.055f + _terrainSeed) * amp * 0.25f + n1 * amp * 0.38f + n2 * 0.22f;
                    break;
                default: // Temperate
                    baseH = n1 * amp * 0.52f + n2 * amp * 0.24f + n3 * 0.12f;
                    break;
            }

            // Smooth flattenings around playable hub zones for crisp sightlines and zero floating props.
            float centerFlat = SmoothZoneMask(lx, lz, 0f, -2f, 9f, 19f);
            baseH = Mathf.Lerp(baseH, 0.0f, centerFlat);

            float landingFlat = SmoothZoneMask(lx, lz, ReturnBeaconLocalXZ.x, ReturnBeaconLocalXZ.y, 8.5f, 15.5f);
            baseH = Mathf.Lerp(baseH, 0.0f, landingFlat);

            float altarFlat = SmoothZoneMask(lx, lz, AltarLocalXZ.x, AltarLocalXZ.y, 7.5f, 15.0f);
            baseH = Mathf.Lerp(baseH, 1.45f, altarFlat);

            float gateFlat = SmoothZoneMask(lx, lz, ConquestGateLocalXZ.x, ConquestGateLocalXZ.y, 8.5f, 16.0f);
            baseH = Mathf.Lerp(baseH, 0.90f, gateFlat);

            float arenaFlat = SmoothZoneMask(lx, lz, GuardianLocalXZ.x, GuardianLocalXZ.y, 12.5f, 20.0f);
            baseH = Mathf.Lerp(baseH, 0.25f, arenaFlat);

            // Outer mountain rim rising steeply around playable boundary so player never walks off an edge.
            if (r > pRad - 5f)
            {
                float t = Mathf.Clamp01((r - (pRad - 5f)) / 36f);
                float angle = Mathf.Atan2(lz, lx);
                float rimWave = 0.72f + 0.28f * Mathf.PerlinNoise(Mathf.Cos(angle) * 2.7f + _terrainSeed, Mathf.Sin(angle) * 2.7f - _terrainSeed);
                float rimCrag = 0.85f + 0.22f * Mathf.Abs(Mathf.Sin(angle * 7f + _terrainSeed * 2.1f));
                float rimHeight = (19f + amp * 2.4f) * t * t * rimWave * rimCrag;
                baseH += rimHeight;
            }

            return baseH;
        }

        private Vector3 SampleTerrainNormalLocal(float lx, float lz)
        {
            const float eps = 0.65f;
            float hL = SampleHeightLocal(lx - eps, lz);
            float hR = SampleHeightLocal(lx + eps, lz);
            float hD = SampleHeightLocal(lx, lz - eps);
            float hU = SampleHeightLocal(lx, lz + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
        }

        private static float SmoothZoneMask(float x, float z, float cx, float cz, float innerR, float outerR)
        {
            float dx = x - cx;
            float dz = z - cz;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d <= innerR) return 1f;
            if (d >= outerR) return 0f;
            float t = (d - innerR) / Mathf.Max(0.01f, outerR - innerR);
            return 1f - t * t * (3f - 2f * t);
        }

        private void BuildTerrain()
        {
            const int angSegs = 80;
            const int radSegs = 30;
            float outerRadius = PlayableRadiusMeters + 38f;
            int vertCount = 1 + radSegs * angSegs;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var tris = new List<int>(angSegs * 3 + (radSegs - 1) * angSegs * 6);

            float cy0 = SampleHeightLocal(0f, 0f);
            verts[0] = new Vector3(0f, cy0, 0f);
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int rIdx = 1; rIdx <= radSegs; rIdx++)
            {
                float rt = rIdx / (float)radSegs;
                float radius = Mathf.Lerp(0.02f, outerRadius, Mathf.Pow(rt, 0.94f));
                for (int aIdx = 0; aIdx < angSegs; aIdx++)
                {
                    float ang = (aIdx / (float)angSegs) * Mathf.PI * 2f;
                    float lx = Mathf.Cos(ang) * radius;
                    float lz = Mathf.Sin(ang) * radius;
                    float ly = SampleHeightLocal(lx, lz);
                    int vi = 1 + (rIdx - 1) * angSegs + aIdx;
                    verts[vi] = new Vector3(lx, ly, lz);
                    uvs[vi] = new Vector2(lx / (outerRadius * 2f) + 0.5f, lz / (outerRadius * 2f) + 0.5f);
                }
            }

            // Center cap fan
            for (int aIdx = 0; aIdx < angSegs; aIdx++)
            {
                int nextA = (aIdx + 1) % angSegs;
                tris.Add(0);
                tris.Add(1 + nextA);
                tris.Add(1 + aIdx);
            }

            // Outer rings
            for (int rIdx = 0; rIdx < radSegs - 1; rIdx++)
            {
                int rowA = 1 + rIdx * angSegs;
                int rowB = 1 + (rIdx + 1) * angSegs;
                for (int aIdx = 0; aIdx < angSegs; aIdx++)
                {
                    int nextA = (aIdx + 1) % angSegs;
                    int a0 = rowA + aIdx;
                    int a1 = rowA + nextA;
                    int b0 = rowB + aIdx;
                    int b1 = rowB + nextA;
                    tris.Add(a0);
                    tris.Add(a1);
                    tris.Add(b0);
                    tris.Add(a1);
                    tris.Add(b1);
                    tris.Add(b0);
                }
            }

            var mesh = new Mesh { name = $"FrontierTerrain_{CurrentSpec.PlanetId}", hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();

            Vector3[] normals = mesh.normals;
            for (int i = 0; i < vertCount; i++)
            {
                float hNorm = Mathf.Clamp01((verts[i].y + 2f) / 22f);
                float slope = Mathf.Clamp01(1f - normals[i].y);
                Color col = Color.Lerp(_groundColor, _secondaryGroundColor, Mathf.Clamp01(hNorm * 0.72f + slope * 0.85f));
                float veinMask = Mathf.Clamp01(Mathf.InverseLerp(0.45f, 0.92f, slope) * 0.35f + Mathf.InverseLerp(0.60f, 0.95f, hNorm) * 0.25f);
                colors[i] = Color.Lerp(col, _accentColor, veinMask * 0.38f);
            }
            mesh.colors = colors;
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);

            Texture2D albedoTex = BakeTerrainAlbedoTexture(outerRadius, 512);
            Texture2D normalTex = BakeTerrainNormalTexture(256);

            float smoothness = CurrentSpec.Biome == FrontierBiomeKind.Crystalline ? 0.56f
                : CurrentSpec.Biome == FrontierBiomeKind.Oceanic ? 0.42f
                : CurrentSpec.Biome == FrontierBiomeKind.Volcanic ? 0.34f
                : CurrentSpec.Biome == FrontierBiomeKind.Temperate ? 0.22f
                : 0.18f;

            Material terrainMat = CreateLitMaterial(
                $"Mat_FrontierTerrain_{CurrentSpec.PlanetId}",
                Color.white,
                CurrentSpec.Biome == FrontierBiomeKind.Crystalline ? 0.18f : 0.05f,
                smoothness,
                emission: null,
                albedo: albedoTex,
                normal: normalTex,
                normalScale: 0.85f);

            var terrainGo = CreateMeshObject("FrontierIslandTerrain", _worldRoot, mesh, terrainMat, castShadows: true, receiveShadows: true);
            terrainGo.transform.localPosition = Vector3.zero;
            var mc = terrainGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            _terrainTransform = terrainGo.transform;
        }

        private Texture2D BakeTerrainAlbedoTexture(float outerRadius, int res)
        {
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, true)
            {
                name = "FrontierTerrainAlbedo",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color32[res * res];
            Color pathColor = Color.Lerp(_secondaryGroundColor, Color.Lerp(_accentColor, Color.white, 0.35f), 0.30f);

            for (int y = 0; y < res; y++)
            {
                float v = (y + 0.5f) / res;
                float lz = (v - 0.5f) * outerRadius * 2f;
                for (int x = 0; x < res; x++)
                {
                    float u = (x + 0.5f) / res;
                    float lx = (u - 0.5f) * outerRadius * 2f;
                    float ly = SampleHeightLocal(lx, lz);
                    Vector3 n = SampleTerrainNormalLocal(lx, lz);
                    float slope = Mathf.Clamp01(1f - n.y);
                    float hNorm = Mathf.Clamp01((ly + 2f) / 24f);

                    float grain = Mathf.PerlinNoise(lx * 0.24f + _terrainSeed, lz * 0.24f - _terrainSeed) * 0.6f
                                + Mathf.PerlinNoise(lx * 0.72f - _terrainSeed, lz * 0.72f + _terrainSeed) * 0.4f;
                    float strata = Mathf.Sin(ly * 1.45f + grain * 2.2f) * 0.5f + 0.5f;

                    Color c = Color.Lerp(_groundColor, _secondaryGroundColor, Mathf.Clamp01(slope * 1.15f + hNorm * 0.55f + (grain - 0.5f) * 0.35f));
                    c = Color.Lerp(c, c * (0.82f + 0.34f * strata), 0.35f);

                    // Subtle biome-accent ridge highlights on steep cliffs & high mesas
                    float rimHighlight = Mathf.Clamp01(Mathf.InverseLerp(0.32f, 0.85f, slope) * 0.45f + Mathf.InverseLerp(0.55f, 0.95f, hNorm) * 0.35f);
                    c = Color.Lerp(c, _accentColor, rimHighlight * 0.30f);

                    // Volcanic magma veins in low fissures
                    if (CurrentSpec.Biome == FrontierBiomeKind.Volcanic)
                    {
                        float fissure = Mathf.PerlinNoise(lx * 0.14f + 7f, lz * 0.14f - 3f);
                        float glow = Mathf.Clamp01(1f - Mathf.Abs(fissure - 0.5f) * 18f) * (1f - SmoothZoneMask(lx, lz, 0f, 0f, 8f, 16f));
                        c = Color.Lerp(c, new Color(1.0f, 0.38f, 0.08f), glow * 0.55f);
                    }

                    // Guiding stone paths from Landing Pad -> Plaza -> Altar / Gate / Boss Arena
                    float p1 = DistanceToSegment(lx, lz, ReturnBeaconLocalXZ, AltarLocalXZ);
                    float p2 = DistanceToSegment(lx, lz, Vector2.zero, ConquestGateLocalXZ);
                    float p3 = DistanceToSegment(lx, lz, Vector2.zero, GuardianLocalXZ);
                    float plazaDist = Mathf.Sqrt(lx * lx + lz * lz);
                    float pathDist = Mathf.Min(Mathf.Min(p1, p2), p3);
                    float pathMask = Mathf.Clamp01(1f - Mathf.InverseLerp(1.8f, 3.6f, pathDist));
                    float plazaRing = Mathf.Clamp01(1f - Mathf.Abs(plazaDist - 8.2f) / 1.4f) * 0.65f;
                    float paving = Mathf.Max(pathMask * 0.62f, plazaRing) * (0.82f + 0.18f * grain);
                    c = Color.Lerp(c, pathColor, paving);

                    px[y * res + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(true, false);
            _runtimeTextures.Add(tex);
            return tex;
        }

        private Texture2D BakeTerrainNormalTexture(int res)
        {
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, true, linear: true)
            {
                name = "FrontierTerrainNormal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color32[res * res];
            float[,] h = new float[res, res];
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float nx = x / (float)res;
                    float ny = y / (float)res;
                    // Seamless periodic-like micro noise via mirrored sampling
                    float sx = Mathf.Cos(nx * Mathf.PI * 2f) * 2.2f + _terrainSeed;
                    float sz = Mathf.Sin(ny * Mathf.PI * 2f) * 2.2f - _terrainSeed;
                    h[x, y] = Mathf.PerlinNoise(sx + 5f, sz + 5f) * 0.6f + Mathf.PerlinNoise(sx * 2.3f, sz * 2.3f) * 0.4f;
                }
            }

            const float strength = 2.6f;
            for (int y = 0; y < res; y++)
            {
                int ym = (y - 1 + res) % res;
                int yp = (y + 1) % res;
                for (int x = 0; x < res; x++)
                {
                    int xm = (x - 1 + res) % res;
                    int xp = (x + 1) % res;
                    float dx = (h[xp, y] - h[xm, y]) * strength;
                    float dy = (h[x, yp] - h[x, ym]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * res + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 0, 255),
                        255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            _runtimeTextures.Add(tex);
            return tex;
        }

        private void BuildOceanPlaneIfNeeded()
        {
            if (CurrentSpec.Biome != FrontierBiomeKind.Oceanic) return;
            Mesh disc = BuildFlatDiscMesh("FrontierOceanDisc", PlayableRadiusMeters + 120f, 48);
            Color seaCol = Color.Lerp(_skyHorizonColor, _accentColor, 0.35f);
            seaCol.a = 0.62f;
            Material seaMat = CreateTransparentMaterial("Mat_FrontierOceanMist", seaCol, additive: false);
            var go = CreateMeshObject("FrontierOceanPlane", _worldRoot, disc, seaMat, castShadows: false, receiveShadows: true);
            go.transform.localPosition = new Vector3(0f, -0.75f, 0f);
        }

        private void BuildOrbitalSisterPlanet()
        {
            var anchor = new GameObject("OrbitalSisterPlanet");
            anchor.transform.SetParent(_worldRoot, false);
            anchor.transform.localPosition = new Vector3(135f, 185f, 340f);
            anchor.transform.localRotation = Quaternion.Euler(14f, -22f, 18f);

            GameObject loaded = null;
            if (!string.IsNullOrEmpty(CurrentSpec.OrbitalPropModelPath))
                loaded = Resources.Load<GameObject>(CurrentSpec.OrbitalPropModelPath);

            var spin = new GameObject("OrbitalSpin").transform;
            spin.SetParent(anchor.transform, false);
            _orbitalPlanetSpin = spin;

            if (loaded != null)
            {
                var inst = Instantiate(loaded, spin);
                inst.name = "SisterPlanetModel";
                StripAllColliders(inst);
                DisableShadows(inst);
                SanitizeMaterials(inst, _accentColor);
                FitModelUniformHeight(inst, 118f, groundAtParentY: false);
            }
            else
            {
                Mesh sphere = BuildGradientSphereMesh("SisterPlanetSphere", 54f, 32, 20,
                    Color.Lerp(_accentColor, _skyTopColor, 0.35f), _skyHorizonColor, _secondaryGroundColor, invertNormals: false);
                Material pMat = CreateLitMaterial("Mat_SisterPlanet", _accentColor, 0.08f, 0.35f, _accentColor * 0.25f);
                CreateMeshObject("SisterPlanetFallback", spin, sphere, pMat, castShadows: false, receiveShadows: false);
            }

            // Delicate atmospheric orbital ring around the distant sister planet
            Mesh ring = BuildRingRibbonMesh("SisterPlanetRing", 68f, 92f, 64);
            Color rc = Color.Lerp(_accentColor, _sunColor, 0.35f);
            rc.a = 0.32f;
            Material ringMat = CreateTransparentMaterial("Mat_SisterPlanetRing", rc, additive: true);
            var ringGo = CreateMeshObject("SisterPlanetRing", anchor.transform, ring, ringMat, castShadows: false, receiveShadows: false);
            ringGo.transform.localRotation = Quaternion.Euler(18f, 0f, -12f);
        }

        private void BuildPerimeterProps()
        {
            var propsRoot = new GameObject("FrontierPerimeterProps").transform;
            propsRoot.SetParent(_worldRoot, false);

            var prefabs = new List<GameObject>();
            if (CurrentSpec.SurfacePropPaths != null)
            {
                for (int i = 0; i < CurrentSpec.SurfacePropPaths.Length; i++)
                {
                    string p = CurrentSpec.SurfacePropPaths[i];
                    if (string.IsNullOrEmpty(p)) continue;
                    var go = Resources.Load<GameObject>(p);
                    if (go != null && !prefabs.Contains(go))
                        prefabs.Add(go);
                }
            }

            int seed = Mathf.Abs(CurrentSpec.PlanetId.GetHashCode());
            var rng = new System.Random(seed == 0 ? 42 : seed);
            int placed = 0;
            int attempts = 0;
            const int targetCount = 30;

            while (placed < targetCount && attempts < 220)
            {
                attempts++;
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float minR = placed < 12 ? 32f : 42f;
                float maxR = PlayableRadiusMeters - 6f;
                float dist = Mathf.Lerp(minR, maxR, (float)rng.NextDouble());
                float lx = Mathf.Cos(ang) * dist;
                float lz = Mathf.Sin(ang) * dist;

                // Keep central plaza, paths, and all 4 interactables unobstructed.
                if (Vector2.Distance(new Vector2(lx, lz), Vector2.zero) < 12f) continue;
                if (Vector2.Distance(new Vector2(lx, lz), AltarLocalXZ) < 11f) continue;
                if (Vector2.Distance(new Vector2(lx, lz), GuardianLocalXZ) < 16f) continue;
                if (Vector2.Distance(new Vector2(lx, lz), ConquestGateLocalXZ) < 11f) continue;
                if (Vector2.Distance(new Vector2(lx, lz), ReturnBeaconLocalXZ) < 12f) continue;
                if (DistanceToSegment(lx, lz, ReturnBeaconLocalXZ, AltarLocalXZ) < 5.2f) continue;
                if (DistanceToSegment(lx, lz, Vector2.zero, ConquestGateLocalXZ) < 4.5f) continue;
                if (DistanceToSegment(lx, lz, Vector2.zero, GuardianLocalXZ) < 4.5f) continue;

                float ly = SampleHeightLocal(lx, lz);
                float scaleH = Mathf.Lerp(2.4f, 6.8f, (float)rng.NextDouble());
                float yaw = (float)(rng.NextDouble() * 360.0);

                var holder = new GameObject($"FrontierProp_{placed:00}");
                holder.transform.SetParent(propsRoot, false);
                holder.transform.localPosition = new Vector3(lx, ly - 0.12f, lz);
                holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

                if (prefabs.Count > 0 && rng.NextDouble() < 0.78)
                {
                    GameObject prefab = prefabs[rng.Next(prefabs.Count)];
                    var inst = Instantiate(prefab, holder.transform);
                    inst.name = prefab.name + "_Mesh";
                    StripAllColliders(inst);
                    SanitizeMaterials(inst, Color.Lerp(_groundColor, _accentColor, 0.25f));
                    FitModelUniformHeight(inst, scaleH, groundAtParentY: true, maxHorizExtent: 10f);
                }
                else
                {
                    BuildBiomeFallbackProp(holder.transform, scaleH, placed);
                }

                var col = holder.AddComponent<CapsuleCollider>();
                col.radius = Mathf.Clamp(scaleH * 0.22f, 0.55f, 1.85f);
                col.height = Mathf.Clamp(scaleH * 0.85f, 1.6f, 6.0f);
                col.center = new Vector3(0f, col.height * 0.48f, 0f);
                placed++;
            }
        }

        private void BuildBiomeFallbackProp(Transform parent, float height, int seedIdx)
        {
            Color stoneCol = Color.Lerp(_secondaryGroundColor, _groundColor, 0.35f);
            Color glowCol = CurrentSpec.Biome == FrontierBiomeKind.Crystalline || CurrentSpec.Biome == FrontierBiomeKind.Volcanic
                ? _accentColor * 0.42f
                : _accentColor * 0.16f;
            float metallic = CurrentSpec.Biome == FrontierBiomeKind.Crystalline ? 0.35f : 0.08f;
            float smooth = CurrentSpec.Biome == FrontierBiomeKind.Crystalline ? 0.78f : 0.28f;

            Material mat = CreateLitMaterial($"Mat_PropFallback_{seedIdx}", stoneCol, metallic, smooth, glowCol);

            int sides = CurrentSpec.Biome == FrontierBiomeKind.Crystalline ? 6
                : CurrentSpec.Biome == FrontierBiomeKind.Volcanic ? 5
                : CurrentSpec.Biome == FrontierBiomeKind.Arid ? 4
                : 7;
            float baseR = height * (CurrentSpec.Biome == FrontierBiomeKind.Arid ? 0.38f : 0.24f);
            float topR = CurrentSpec.Biome == FrontierBiomeKind.Crystalline ? 0.04f : baseR * 0.58f;
            Mesh spire = BuildTaperedPrismMesh("FallbackPropSpire", sides, baseR, topR, height);
            var mainGo = CreateMeshObject("SpireMain", parent, spire, mat, castShadows: true, receiveShadows: true);
            mainGo.transform.localRotation = Quaternion.Euler((seedIdx % 3 - 1) * 5f, seedIdx * 37f, (seedIdx % 2 == 0 ? 1 : -1) * 4f);

            if (seedIdx % 2 == 0)
            {
                Mesh side = BuildTaperedPrismMesh("FallbackPropShard", sides, baseR * 0.55f, 0.04f, height * 0.58f);
                var shard = CreateMeshObject("SpireShard", parent, side, mat, castShadows: true, receiveShadows: true);
                shard.transform.localPosition = new Vector3(baseR * 0.75f, 0f, baseR * 0.25f);
                shard.transform.localRotation = Quaternion.Euler(14f, 45f, -18f);
            }
        }

        private void BuildAmbientBiomeParticles()
        {
            var go = new GameObject("FrontierAmbientParticles");
            go.transform.SetParent(_worldRoot, false);
            _ambientParticlesAnchor = go.transform;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 7.0f);
            main.maxParticles = 140;

            Color pCol;
            switch (CurrentSpec.Biome)
            {
                case FrontierBiomeKind.Volcanic:
                    pCol = new Color(1.0f, 0.46f, 0.14f, 0.85f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.2f);
                    main.gravityModifier = -0.10f;
                    break;
                case FrontierBiomeKind.Oceanic:
                    pCol = new Color(0.68f, 0.90f, 1.0f, 0.36f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
                    main.gravityModifier = -0.01f;
                    break;
                case FrontierBiomeKind.Crystalline:
                    pCol = Color.Lerp(_accentColor, Color.white, 0.45f);
                    pCol.a = 0.72f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
                    main.gravityModifier = -0.02f;
                    break;
                case FrontierBiomeKind.Arid:
                    pCol = Color.Lerp(_groundColor, new Color(0.96f, 0.80f, 0.52f), 0.55f);
                    pCol.a = 0.42f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
                    main.gravityModifier = 0.02f;
                    break;
                default: // Temperate spores
                    pCol = Color.Lerp(_accentColor, new Color(0.84f, 1.0f, 0.62f), 0.50f);
                    pCol.a = 0.62f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
                    main.gravityModifier = -0.02f;
                    break;
            }
            main.startColor = pCol;

            var emission = ps.emission;
            emission.rateOverTime = 20f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 6f, 34f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            if (CurrentSpec.Biome == FrontierBiomeKind.Arid)
            {
                vel.x = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f);
                vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            }
            else if (CurrentSpec.Biome == FrontierBiomeKind.Volcanic)
            {
                vel.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                vel.y = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            }
            else
            {
                vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
                vel.y = new ParticleSystem.MinMaxCurve(0.10f, 0.45f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            }

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = CreateTransparentMaterial("Mat_FrontierAmbientMote", pCol, additive: CurrentSpec.Biome == FrontierBiomeKind.Volcanic || CurrentSpec.Biome == FrontierBiomeKind.Crystalline, tex: _moteTex);
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        // =========================================================================
        // 4 REAL 3D INTERACTABLES (ALTAR, GUARDIAN BOSS, CONQUEST GATE, DROPLET)
        // =========================================================================
        private void BuildSurveyAltar()
        {
            float ly = SampleHeightLocal(AltarLocalXZ.x, AltarLocalXZ.y);
            _altarGo = new GameObject("Interactable_SurveyAltar");
            _altarGo.transform.SetParent(_worldRoot, false);
            _altarGo.transform.localPosition = new Vector3(AltarLocalXZ.x, ly, AltarLocalXZ.y);

            Material stoneMat = CreateLitMaterial("Mat_AltarStone", new Color(0.16f, 0.19f, 0.24f), 0.35f, 0.48f);
            Material trimMat = CreateLitMaterial("Mat_AltarGold", new Color(0.82f, 0.68f, 0.36f), 0.85f, 0.72f, new Color(0.18f, 0.13f, 0.04f));
            Color crystalBase = IsSurveyed ? new Color(0.24f, 0.96f, 0.64f) : _accentColor;
            _altarCrystalMat = CreateLitMaterial("Mat_AltarCrystal", crystalBase, 0.25f, 0.88f, crystalBase * 1.45f);

            // Multi-tier octagonal plinth
            CreateMeshObject("AltarBaseStep", _altarGo.transform, BuildTaperedPrismMesh("AltarStep1", 8, 3.2f, 2.95f, 0.42f), stoneMat, true, true);
            var step2 = CreateMeshObject("AltarMidStep", _altarGo.transform, BuildTaperedPrismMesh("AltarStep2", 8, 2.25f, 1.95f, 0.46f), stoneMat, true, true);
            step2.transform.localPosition = new Vector3(0f, 0.40f, 0f);
            var ped = CreateMeshObject("AltarPedestal", _altarGo.transform, BuildTaperedPrismMesh("AltarPedestal", 8, 0.95f, 0.68f, 1.45f), trimMat, true, true);
            ped.transform.localPosition = new Vector3(0f, 0.82f, 0f);

            // 3 angled ceremonial claw fins cradling the hovering crystal
            Mesh clawMesh = BuildTaperedPrismMesh("AltarClaw", 4, 0.28f, 0.07f, 2.1f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f;
                var claw = CreateMeshObject($"AltarClaw_{i}", _altarGo.transform, clawMesh, trimMat, true, true);
                claw.transform.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 1.15f, 1.35f);
                claw.transform.localRotation = Quaternion.Euler(-22f, a, 0f);
            }

            // Hovering faceted crystal beacon
            Mesh crystalMesh = BuildDiamondCrystalMesh("AltarBeaconCrystal", 0.56f, 1.65f);
            var crystalGo = CreateMeshObject("AltarBeaconCrystal", _altarGo.transform, crystalMesh, _altarCrystalMat, true, false);
            crystalGo.transform.localPosition = new Vector3(0f, 3.55f, 0f);
            _altarCrystal = crystalGo.transform;

            // Ground rune circle decal
            Material ringMat = CreateTransparentMaterial("Mat_AltarRuneRing", new Color(crystalBase.r, crystalBase.g, crystalBase.b, 0.72f), additive: true, tex: _ringTex);
            _altarRuneRing = CreateMeshObject("AltarRuneRing", _altarGo.transform, _flatQuadMesh, ringMat, false, false);
            _altarRuneRing.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            _altarRuneRing.transform.localScale = new Vector3(7.6f, 1f, 7.6f);

            _altarLight = CreatePointLight(_altarGo.transform, "AltarLight", new Vector3(0f, 3.4f, 0f), crystalBase, 4.2f, 14f);

            // Rising sparkle particles
            var spGo = new GameObject("AltarSparkles");
            spGo.transform.SetParent(_altarGo.transform, false);
            spGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            _altarSparkles = spGo.AddComponent<ParticleSystem>();
            var sm = _altarSparkles.main;
            sm.loop = true;
            sm.startLifetime = 1.8f;
            sm.startSpeed = 1.2f;
            sm.startSize = 0.14f;
            sm.startColor = crystalBase;
            sm.maxParticles = 32;
            var se = _altarSparkles.emission;
            se.rateOverTime = 11f;
            var ss = _altarSparkles.shape;
            ss.shapeType = ParticleSystemShapeType.Circle;
            ss.radius = 1.35f;
            var spsr = spGo.GetComponent<ParticleSystemRenderer>();
            spsr.sharedMaterial = CreateTransparentMaterial("Mat_AltarSparkle", crystalBase, additive: true, tex: _moteTex);

            var col = _altarGo.AddComponent<CapsuleCollider>();
            col.radius = 1.8f;
            col.height = 3.2f;
            col.center = new Vector3(0f, 1.6f, 0f);

            AttachInteractable(_altarGo, FrontierInteractKind.Altar, CurrentSpec.PlanetId + "_altar", 6.2f);
        }

        private void BuildGuardianBossArena()
        {
            float ly = SampleHeightLocal(GuardianLocalXZ.x, GuardianLocalXZ.y);
            _guardianLocalPos = new Vector3(GuardianLocalXZ.x, ly, GuardianLocalXZ.y);

            // Ground arena boundary ring anchored at arena center (stays fixed while boss patrols)
            var arenaAnchor = new GameObject("GuardianArenaRingAnchor");
            arenaAnchor.transform.SetParent(_worldRoot, false);
            arenaAnchor.transform.localPosition = new Vector3(GuardianLocalXZ.x, ly + 0.08f, GuardianLocalXZ.y);
            Color arenaCol = IsGuardianDefeated ? new Color(0.24f, 0.85f, 0.56f, 0.35f) : new Color(0.96f, 0.28f, 0.20f, 0.48f);
            Material arenaRingMat = CreateTransparentMaterial("Mat_GuardianArenaRing", arenaCol, additive: true, tex: _ringTex);
            var arenaRing = CreateMeshObject("GuardianArenaRing", arenaAnchor.transform, _flatQuadMesh, arenaRingMat, false, false);
            arenaRing.transform.localScale = new Vector3(26f, 1f, 26f);

            // Boss actor root
            _guardianGo = new GameObject("Interactable_GuardianBoss");
            _guardianGo.transform.SetParent(_worldRoot, false);
            _guardianGo.transform.localPosition = _guardianLocalPos;

            _guardianModelHost = new GameObject("GuardianModelHost");
            _guardianModelHost.transform.SetParent(_guardianGo.transform, false);

            GameObject loaded = !string.IsNullOrEmpty(CurrentSpec.BossModelFallbackPath)
                ? Resources.Load<GameObject>(CurrentSpec.BossModelFallbackPath)
                : null;
            if (loaded != null)
            {
                var inst = Instantiate(loaded, _guardianModelHost.transform);
                inst.name = "GuardianBossModel";
                StripAllColliders(inst);
                SanitizeMaterials(inst, new Color(0.86f, 0.26f, 0.30f));
                FitModelUniformHeight(inst, 3.2f, groundAtParentY: true, maxHorizExtent: 5.2f);
            }
            else
            {
                BuildFallbackGuardianSentinel(_guardianModelHost.transform);
            }

            // Glowing HP ring hovering right beneath the boss
            _guardianHpRingMat = CreateTransparentMaterial("Mat_GuardianHpRing", new Color(0.98f, 0.26f, 0.22f, 0.82f), additive: true, tex: _ringTex);
            _guardianHpRing = CreateMeshObject("GuardianHpRing", _guardianGo.transform, _flatQuadMesh, _guardianHpRingMat, false, false);
            _guardianHpRing.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            _guardianHpRing.transform.localScale = new Vector3(4.2f, 1f, 4.2f);

            // Telegraph warning ring + expanding fill disc
            _guardianTelegraphRingMat = CreateTransparentMaterial("Mat_GuardianTeleRing", new Color(1.0f, 0.22f, 0.14f, 0.90f), additive: true, tex: _ringTex);
            _guardianTelegraphRing = CreateMeshObject("GuardianTelegraphRing", _guardianGo.transform, _flatQuadMesh, _guardianTelegraphRingMat, false, false);
            _guardianTelegraphRing.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            _guardianTelegraphRing.SetActive(false);

            _guardianTelegraphFillMat = CreateTransparentMaterial("Mat_GuardianTeleFill", new Color(1.0f, 0.38f, 0.12f, 0.42f), additive: false, tex: _ringTex);
            _guardianTelegraphFill = CreateMeshObject("GuardianTelegraphFill", _guardianGo.transform, _flatQuadMesh, _guardianTelegraphFillMat, false, false);
            _guardianTelegraphFill.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            _guardianTelegraphFill.SetActive(false);

            _guardianLight = CreatePointLight(_guardianGo.transform, "GuardianAuraLight", new Vector3(0f, 2.2f, 0f), new Color(1.0f, 0.32f, 0.22f), 4.0f, 12f);

            // Compact world-space floating nameplate & HP bar above boss head
            BuildGuardianWorldNameplate();

            var col = _guardianGo.AddComponent<CapsuleCollider>();
            col.radius = 1.25f;
            col.height = 3.2f;
            col.center = new Vector3(0f, 1.6f, 0f);

            AttachInteractable(_guardianGo, FrontierInteractKind.Guardian, CurrentSpec.PlanetId + "_guardian", 7.2f);

            if (IsGuardianDefeated)
            {
                _guardianGo.SetActive(false);
            }
        }

        private void BuildFallbackGuardianSentinel(Transform parent)
        {
            Material armorMat = CreateLitMaterial("Mat_GuardianObsidian", new Color(0.14f, 0.12f, 0.18f), 0.72f, 0.58f);
            Material coreMat = CreateLitMaterial("Mat_GuardianCore", new Color(1.0f, 0.26f, 0.18f), 0.2f, 0.9f, new Color(1.5f, 0.32f, 0.16f));

            var legs = CreateMeshObject("SentinelBase", parent, BuildTaperedPrismMesh("SentBase", 6, 0.92f, 0.65f, 1.35f), armorMat, true, true);
            legs.transform.localPosition = Vector3.zero;
            var torso = CreateMeshObject("SentinelTorso", parent, BuildTaperedPrismMesh("SentTorso", 6, 0.72f, 1.05f, 1.15f), armorMat, true, true);
            torso.transform.localPosition = new Vector3(0f, 1.32f, 0f);
            var helm = CreateMeshObject("SentinelCrown", parent, BuildDiamondCrystalMesh("SentCrown", 0.45f, 0.90f), armorMat, true, true);
            helm.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            var core = CreateMeshObject("SentinelCore", parent, BuildDiamondCrystalMesh("SentCore", 0.32f, 0.68f), coreMat, false, false);
            core.transform.localPosition = new Vector3(0f, 1.92f, 0.72f);
            for (int side = -1; side <= 1; side += 2)
            {
                var p = CreateMeshObject($"SentinelPauldron_{side}", parent, BuildTaperedPrismMesh("SentP", 4, 0.58f, 0.22f, 0.85f), armorMat, true, true);
                p.transform.localPosition = new Vector3(side * 1.15f, 2.05f, 0f);
                p.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 24f);
            }
        }

        private void BuildGuardianWorldNameplate()
        {
            var wcGo = new GameObject("GuardianWorldNameplate");
            wcGo.transform.SetParent(_guardianGo.transform, false);
            wcGo.transform.localPosition = new Vector3(0f, 3.85f, 0f);
            _guardianWorldCanvasTr = wcGo.transform;

            var canvas = wcGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = wcGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(260f, 44f);
            wcGo.transform.localScale = Vector3.one * 0.011f;

            var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(wcGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.09f, 0.84f);

            Font f = PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _guardianWorldNameText = CreateUiText("Name", wcGo.transform, f, 15, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.86f, 0.72f), new Vector2(0f, 9f), new Vector2(246f, 22f));
            _guardianWorldNameText.fontStyle = FontStyle.Bold;
            _guardianWorldNameText.text = CurrentSpec.GetLocalizedBossTitle(ActiveLang);

            var barBg = new GameObject("BarBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(wcGo.transform, false);
            var bbRt = barBg.GetComponent<RectTransform>();
            bbRt.anchoredPosition = new Vector2(0f, -10f);
            bbRt.sizeDelta = new Vector2(226f, 10f);
            barBg.GetComponent<Image>().color = new Color(0.18f, 0.06f, 0.08f, 0.95f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBg.transform, false);
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0f, 0f); fRt.anchorMax = new Vector2(1f, 1f);
            fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
            _guardianWorldHpFill = fillGo.GetComponent<Image>();
            _guardianWorldHpFill.type = Image.Type.Filled;
            _guardianWorldHpFill.fillMethod = Image.FillMethod.Horizontal;
            _guardianWorldHpFill.color = new Color(0.95f, 0.24f, 0.26f, 1f);
        }

        private void BuildConquestRtsGate()
        {
            float ly = SampleHeightLocal(ConquestGateLocalXZ.x, ConquestGateLocalXZ.y);
            _conquestGateGo = new GameObject("Interactable_ConquestRtsGate");
            _conquestGateGo.transform.SetParent(_worldRoot, false);
            _conquestGateGo.transform.localPosition = new Vector3(ConquestGateLocalXZ.x, ly, ConquestGateLocalXZ.y);

            Vector3 toPlaza = new Vector3(-ConquestGateLocalXZ.x, 0f, -ConquestGateLocalXZ.y);
            _conquestGateGo.transform.localRotation = Quaternion.LookRotation(toPlaza.normalized, Vector3.up);

            bool conquered = IsPlanetConquered();
            Color portalColor = conquered ? new Color(0.24f, 0.96f, 0.62f) : new Color(1.0f, 0.42f, 0.18f);

            Material stoneMat = CreateLitMaterial("Mat_GateStone", new Color(0.14f, 0.16f, 0.22f), 0.42f, 0.50f);
            Material trimMat = CreateLitMaterial("Mat_GateTrim", new Color(0.76f, 0.62f, 0.34f), 0.85f, 0.72f, portalColor * 0.22f);

            // Base threshold plinth
            var threshold = CreateMeshObject("GateThreshold", _conquestGateGo.transform, BuildTaperedPrismMesh("GateFloor", 6, 4.4f, 4.0f, 0.32f), stoneMat, true, true);
            threshold.transform.localPosition = Vector3.zero;

            // Twin towering bastion pillars + side-only colliders (archway center stays walkable)
            Mesh pillarMesh = BuildTaperedPrismMesh("GatePillar", 6, 1.05f, 0.78f, 7.6f);
            for (int side = -1; side <= 1; side += 2)
            {
                var pil = CreateMeshObject($"GatePillar_{side}", _conquestGateGo.transform, pillarMesh, stoneMat, true, true);
                pil.transform.localPosition = new Vector3(side * 3.1f, 0.25f, 0f);
                var cap = CreateMeshObject($"GateCap_{side}", _conquestGateGo.transform, BuildTaperedPrismMesh("GateCap", 6, 1.05f, 0.42f, 1.1f), trimMat, true, false);
                cap.transform.localPosition = new Vector3(side * 3.1f, 7.75f, 0f);

                // Side brazier beacons flanking the bastion entrance
                var braz = CreateMeshObject($"GateBrazier_{side}", _conquestGateGo.transform, BuildDiamondCrystalMesh("Brazier", 0.35f, 1.0f),
                    CreateLitMaterial($"Mat_Brazier_{side}", portalColor, 0.2f, 0.9f, portalColor * 1.4f), false, false);
                braz.transform.localPosition = new Vector3(side * 3.1f, 9.25f, 0f);

                var bc = _conquestGateGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(1.6f, 7.5f, 1.6f);
                bc.center = new Vector3(side * 3.1f, 3.85f, 0f);
            }

            // Crowned bastion lintel spanning both pillars
            var lintel = CreateMeshObject("GateLintel", _conquestGateGo.transform, BuildBoxMesh("GateLintelBox", 7.8f, 1.15f, 1.65f), trimMat, true, true);
            lintel.transform.localPosition = new Vector3(0f, 7.55f, 0f);
            var crest = CreateMeshObject("GateCrest", _conquestGateGo.transform, BuildDiamondCrystalMesh("GateCrestCrystal", 0.72f, 1.85f),
                CreateLitMaterial("Mat_GateCrest", portalColor, 0.3f, 0.9f, portalColor * 1.6f), false, false);
            crest.transform.localPosition = new Vector3(0f, 9.3f, 0f);

            // Rotating glowing vortex portal disc inside the archway
            Mesh vortexMesh = BuildFlatDiscMesh("GateVortexDisc", 2.55f, 36);
            Material vortexMat = CreateTransparentMaterial("Mat_GateVortex", new Color(portalColor.r, portalColor.g, portalColor.b, 0.58f), additive: true, tex: _ringTex);
            var vortexGo = CreateMeshObject("GateVortex", _conquestGateGo.transform, vortexMesh, vortexMat, false, false);
            vortexGo.transform.localPosition = new Vector3(0f, 3.9f, 0f);
            vortexGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _gateVortex = vortexGo.transform;

            _gateLight = CreatePointLight(_conquestGateGo.transform, "ConquestGateLight", new Vector3(0f, 4.0f, 1.2f), portalColor, 5.2f, 16f);

            AttachInteractable(_conquestGateGo, FrontierInteractKind.ConquestGate, CurrentSpec.PlanetId + "_conquest_gate", 6.8f);
        }

        private void BuildReturnBeaconAndDropletShip()
        {
            float ly = SampleHeightLocal(ReturnBeaconLocalXZ.x, ReturnBeaconLocalXZ.y);
            _returnBeaconGo = new GameObject("Interactable_ReturnOrbitBeacon");
            _returnBeaconGo.transform.SetParent(_worldRoot, false);
            _returnBeaconGo.transform.localPosition = new Vector3(ReturnBeaconLocalXZ.x, ly, ReturnBeaconLocalXZ.y);

            Material padMat = CreateLitMaterial("Mat_LandingPad", new Color(0.14f, 0.17f, 0.23f), 0.55f, 0.48f);
            Material rimMat = CreateLitMaterial("Mat_LandingRim", new Color(0.26f, 0.82f, 1.0f), 0.35f, 0.82f, new Color(0.18f, 0.68f, 1.0f));

            // Stepped octagonal landing pad
            CreateMeshObject("LandingPadDeck", _returnBeaconGo.transform, BuildTaperedPrismMesh("PadDeck", 12, 6.2f, 5.7f, 0.28f), padMat, false, true);

            // Expanding pulse ring on the landing pad
            Material pulseMat = CreateTransparentMaterial("Mat_LandingPulse", new Color(0.28f, 0.86f, 1.0f, 0.78f), additive: true, tex: _ringTex);
            var pulseGo = CreateMeshObject("LandingPulseRing", _returnBeaconGo.transform, _flatQuadMesh, pulseMat, false, false);
            pulseGo.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            pulseGo.transform.localScale = new Vector3(11.6f, 1f, 11.6f);
            _beaconPulseRing = pulseGo.transform;

            // 4 illuminated landing guide pylons around perimeter
            Mesh pylonMesh = BuildTaperedPrismMesh("PadPylon", 6, 0.28f, 0.16f, 1.35f);
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                var py = CreateMeshObject($"PadPylon_{i}", _returnBeaconGo.transform, pylonMesh, padMat, true, false);
                py.transform.localPosition = new Vector3(Mathf.Cos(a) * 5.0f, 0.22f, Mathf.Sin(a) * 5.0f);
                var tip = CreateMeshObject($"PadTip_{i}", _returnBeaconGo.transform, BuildDiamondCrystalMesh("PadTip", 0.18f, 0.44f), rimMat, false, false);
                tip.transform.localPosition = new Vector3(Mathf.Cos(a) * 5.0f, 1.75f, Mathf.Sin(a) * 5.0f);
            }

            // Droplet ship hovering gently above the pad
            var hover = new GameObject("DropletShipHover").transform;
            hover.SetParent(_returnBeaconGo.transform, false);
            hover.localPosition = new Vector3(0f, 1.35f, 0f);
            _dropletShipHover = hover;

            GameObject shipPrefab = Resources.Load<GameObject>(DropletPrimaryShipPath)
                                 ?? Resources.Load<GameObject>(DropletFallbackShipPath);
            if (shipPrefab != null)
            {
                var inst = Instantiate(shipPrefab, hover);
                inst.name = "OrbitDropletShipModel";
                StripAllColliders(inst);
                SanitizeMaterials(inst, new Color(0.32f, 0.80f, 1.0f));
                FitModelUniformHeight(inst, 2.35f, groundAtParentY: true, maxHorizExtent: 8.4f);
            }
            else
            {
                BuildFallbackDropletShip(hover);
            }

            CreatePointLight(_returnBeaconGo.transform, "OrbitBeaconLight", new Vector3(0f, 2.6f, 0f), new Color(0.28f, 0.84f, 1.0f), 4.0f, 14f);

            var col = _returnBeaconGo.AddComponent<BoxCollider>();
            col.size = new Vector3(4.2f, 2.2f, 4.2f);
            col.center = new Vector3(0f, 1.4f, 0f);

            AttachInteractable(_returnBeaconGo, FrontierInteractKind.ReturnBeacon, CurrentSpec.PlanetId + "_return_orbit", 7.8f);
        }

        private void BuildFallbackDropletShip(Transform parent)
        {
            Material hullMat = CreateLitMaterial("Mat_DropletHull", new Color(0.84f, 0.88f, 0.94f), 0.78f, 0.72f);
            Material visorMat = CreateLitMaterial("Mat_DropletCanopy", new Color(0.18f, 0.78f, 1.0f), 0.35f, 0.94f, new Color(0.22f, 0.78f, 1.0f));
            var hull = CreateMeshObject("DropletHull", parent, BuildTaperedPrismMesh("DropHull", 8, 1.55f, 0.45f, 5.4f), hullMat, true, true);
            hull.transform.localPosition = new Vector3(0f, 1.0f, -2.5f);
            hull.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var canopy = CreateMeshObject("DropletCanopy", parent, BuildDiamondCrystalMesh("DropCanopy", 0.62f, 1.55f), visorMat, false, false);
            canopy.transform.localPosition = new Vector3(0f, 1.65f, 0.8f);
            canopy.transform.localRotation = Quaternion.Euler(65f, 0f, 0f);
        }

        private void AttachInteractable(GameObject go, FrontierInteractKind kind, string id, float searchRadius)
        {
            var inter = go.AddComponent<FrontierPlanetInteractable>();
            inter.Kind = kind;
            inter.InteractableId = id;
            inter.SearchRadiusMeters = searchRadius;
            _interactables.Add(inter);
        }

        private void VerifyOwnInteractablesVisualGuard()
        {
            VisualGuardFailureCount = 0;
            for (int i = 0; i < _interactables.Count; i++)
            {
                FrontierPlanetInteractable st = _interactables[i];
                if (st == null) continue;
                bool hasValidRenderer = false;
                Renderer[] renderers = st.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer ren = renderers[r];
                    if (ren == null || !ren.enabled || !ren.gameObject.activeInHierarchy) continue;
                    var mf = ren.GetComponent<MeshFilter>();
                    if (ren is MeshRenderer && (mf == null || mf.sharedMesh == null)) continue;
                    if (ren.sharedMaterials == null || ren.sharedMaterials.Length == 0) continue;
                    bool allMatsValid = true;
                    for (int m = 0; m < ren.sharedMaterials.Length; m++)
                    {
                        Material mat = ren.sharedMaterials[m];
                        if (mat == null || InteractableVisualGuard.IsErrorShader(mat.shader))
                        {
                            allMatsValid = false;
                            break;
                        }
                    }
                    if (allMatsValid)
                    {
                        hasValidRenderer = true;
                        break;
                    }
                }
                if (!hasValidRenderer)
                {
                    VisualGuardFailureCount++;
                    Debug.LogError($"{InteractableVisualGuard.LogTag} Frontier interactable '{st.name}' ({st.InteractableId}) lacks a valid renderable 3D visual.");
                }
            }
        }

        // =========================================================================
        // PLAYABLE HERO, FALLBACK ARMORED EXPLORER RIG & MOUNT HOOK
        // =========================================================================
        private void SpawnPlayableHero()
        {
            _floorLocalY = SampleHeightLocal(HeroSpawnLocalXZ.x, HeroSpawnLocalXZ.y);
            Vector3 worldSpawn = IsolatedWorldOrigin + new Vector3(HeroSpawnLocalXZ.x, _floorLocalY, HeroSpawnLocalXZ.y);

            try
            {
                _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                    existingPlaceholder: null,
                    fallbackSpawnPos: worldSpawn,
                    fallbackYawDegrees: 0f,
                    session: _session,
                    parent: _worldRoot,
                    combatStance: false,
                    equipWeapon: true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[FrontierPlanetSurface] Fallback explorer rig used because hero spawn threw: " + ex.Message);
                _heroRig = null;
            }

            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroGo = _heroRig.Transform.gameObject;
                _heroGo.name = $"Hero_Frontier_{CurrentSpec.PlanetId}";
                _heroFootOffsetY = _heroRig.FootOffsetY;
                _heroGo.transform.position = worldSpawn + Vector3.up * _heroFootOffsetY;
                _heroGo.transform.rotation = Quaternion.identity;
                _heroAnim = _heroGo.GetComponentInChildren<HeroAnimationController>(true);
            }
            else
            {
                _heroGo = BuildFallbackArmoredExplorerRig(worldSpawn);
                _heroFootOffsetY = 0f;
            }

            if (_heroGo != null)
            {
                HeroMountRigController.AttachOrGet(_heroGo, _session, MountAllowedSceneName);
            }
        }

        private GameObject BuildFallbackArmoredExplorerRig(Vector3 worldPos)
        {
            var root = new GameObject($"Hero_Frontier_{CurrentSpec.PlanetId}");
            root.transform.SetParent(_worldRoot, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.identity;

            Material armor = CreateLitMaterial("Mat_HeroArmor", new Color(0.22f, 0.28f, 0.38f), 0.72f, 0.62f);
            Material trim = CreateLitMaterial("Mat_HeroTrim", new Color(0.84f, 0.70f, 0.36f), 0.85f, 0.78f);
            Material visor = CreateLitMaterial("Mat_HeroVisor", new Color(0.24f, 0.88f, 1.0f), 0.25f, 0.94f, new Color(0.32f, 0.95f, 1.0f));
            Material capeMat = CreateLitMaterial("Mat_HeroCape", Color.Lerp(_accentColor, new Color(0.10f, 0.14f, 0.24f), 0.52f), 0.08f, 0.32f);
            Material bladeMat = CreateLitMaterial("Mat_HeroBlade", new Color(0.45f, 0.95f, 1.0f), 0.35f, 0.95f, new Color(0.55f, 1.25f, 1.6f));

            var rig = new FallbackHeroRig();

            var torso = CreateMeshObject("Torso", root.transform, BuildTaperedPrismMesh("HeroTorso", 6, 0.22f, 0.30f, 0.66f), armor, true, true);
            torso.transform.localPosition = new Vector3(0f, 0.84f, 0f);
            var helm = CreateMeshObject("Helm", root.transform, BuildTaperedPrismMesh("HeroHelm", 8, 0.17f, 0.14f, 0.30f), armor, true, true);
            helm.transform.localPosition = new Vector3(0f, 1.54f, 0f);
            var vis = CreateMeshObject("Visor", root.transform, BuildBoxMesh("HeroVisor", 0.24f, 0.07f, 0.10f), visor, false, false);
            vis.transform.localPosition = new Vector3(0f, 1.69f, 0.14f);

            for (int side = -1; side <= 1; side += 2)
            {
                var p = CreateMeshObject($"Pauldron_{side}", root.transform, BuildTaperedPrismMesh("HeroPauldron", 5, 0.14f, 0.08f, 0.18f), trim, true, false);
                p.transform.localPosition = new Vector3(side * 0.34f, 1.35f, 0f);
            }

            // Legs
            var lLegPivot = new GameObject("LeftLegPivot").transform;
            lLegPivot.SetParent(root.transform, false);
            lLegPivot.localPosition = new Vector3(-0.12f, 0.84f, 0f);
            var lLeg = CreateMeshObject("LeftLeg", lLegPivot, BuildTaperedPrismMesh("LegMesh", 6, 0.09f, 0.10f, 0.82f), armor, true, true);
            lLeg.transform.localPosition = new Vector3(0f, -0.82f, 0f);
            rig.LeftLeg = lLegPivot;

            var rLegPivot = new GameObject("RightLegPivot").transform;
            rLegPivot.SetParent(root.transform, false);
            rLegPivot.localPosition = new Vector3(0.12f, 0.84f, 0f);
            var rLeg = CreateMeshObject("RightLeg", rLegPivot, BuildTaperedPrismMesh("LegMesh", 6, 0.09f, 0.10f, 0.82f), armor, true, true);
            rLeg.transform.localPosition = new Vector3(0f, -0.82f, 0f);
            rig.RightLeg = rLegPivot;

            // Arms + glowing blade on right hand
            var lArmPivot = new GameObject("LeftArmPivot").transform;
            lArmPivot.SetParent(root.transform, false);
            lArmPivot.localPosition = new Vector3(-0.34f, 1.36f, 0f);
            var lArm = CreateMeshObject("LeftArm", lArmPivot, BuildTaperedPrismMesh("ArmMesh", 6, 0.07f, 0.08f, 0.62f), armor, true, false);
            lArm.transform.localPosition = new Vector3(0f, -0.60f, 0f);
            rig.LeftArm = lArmPivot;

            var rArmPivot = new GameObject("RightArmPivot").transform;
            rArmPivot.SetParent(root.transform, false);
            rArmPivot.localPosition = new Vector3(0.34f, 1.36f, 0f);
            var rArm = CreateMeshObject("RightArm", rArmPivot, BuildTaperedPrismMesh("ArmMesh", 6, 0.07f, 0.08f, 0.62f), armor, true, false);
            rArm.transform.localPosition = new Vector3(0f, -0.60f, 0f);
            rig.RightArm = rArmPivot;

            var bladePivot = new GameObject("BladePivot").transform;
            bladePivot.SetParent(rArmPivot, false);
            bladePivot.localPosition = new Vector3(0f, -0.58f, 0.12f);
            bladePivot.localRotation = Quaternion.Euler(48f, 0f, 0f);
            CreateMeshObject("BladeHilt", bladePivot, BuildBoxMesh("Hilt", 0.18f, 0.05f, 0.06f), trim, false, false);
            var blade = CreateMeshObject("EnergyBlade", bladePivot, BuildBoxMesh("Blade", 0.05f, 1.15f, 0.09f), bladeMat, false, false);
            blade.transform.localPosition = new Vector3(0f, 0.60f, 0f);
            rig.BladePivot = bladePivot;

            // Cape flowing behind shoulders
            var capePivot = new GameObject("CapePivot").transform;
            capePivot.SetParent(root.transform, false);
            capePivot.localPosition = new Vector3(0f, 1.40f, -0.22f);
            var capeMesh = BuildBoxMesh("Cape", 0.56f, 1.05f, 0.03f);
            var cape = CreateMeshObject("HeroCape", capePivot, capeMesh, capeMat, true, false);
            cape.transform.localPosition = new Vector3(0f, -0.52f, -0.02f);
            rig.Cape = capePivot;

            _fallbackRig = rig;
            return root;
        }

        // =========================================================================
        // UPDATE LOOP: LOCOMOTION, CAMERA, COMBAT, INTERACTION, SHORTCUTS
        // =========================================================================
        private void Update()
        {
            if (!_initialized || _exiting || _heroGo == null || CurrentSpec == null) return;

            float dt = Mathf.Min(0.05f, Time.deltaTime);
            _clock += dt;

            TickToast(dt);
            TickAmbientWorldMotion(dt);
            TickActiveVfx(dt);
            TickGuardianAi(dt);

            if (_attackCd > 0f) _attackCd = Mathf.Max(0f, _attackCd - dt);
            if (_heroSwingAnimTimer > 0f) _heroSwingAnimTimer = Mathf.Max(0f, _heroSwingAnimTimer - dt);
            if (_recoveryInvulnTimer > 0f) _recoveryInvulnTimer = Mathf.Max(0f, _recoveryInvulnTimer - dt);

            // Gentle out-of-combat hero HP regen
            if (HeroHp < HeroMaxHp && (_clock - _lastCombatClock) > OutOfCombatRegenDelaySec)
            {
                HeroHp = Mathf.Min(HeroMaxHp, HeroHp + Mathf.Max(1, Mathf.RoundToInt(HeroMaxHp * 0.06f * dt)));
            }

            Keyboard kb = Keyboard.current;
            bool textFocused = GameInputBindings.IsTextInputFocused();
            bool externalBlock = UIInputBlocker.AreGameplayKeysBlocked && !_loreModalOpen;

            if (_loreModalOpen)
            {
                _hudPromptRoot?.SetActive(false);
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                    CloseSurveyModal();
            }
            else if (!externalBlock && !textFocused)
            {
                TickCameraOrbitInput(dt, kb);
                float moveSpeed01 = TickHeroLocomotion(dt, kb);
                TickFallbackHeroAnimation(dt, moveSpeed01);
                TickNearestInteractable(kb);

                if (kb != null && kb.cKey.wasPressedThisFrame)
                {
                    ExitToOrbit();
                    return;
                }

                bool attackPressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame))
                    || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !IsPointerOverHud());
                if (attackPressed)
                    PerformHeroAttack();
            }
            else
            {
                _hudPromptRoot?.SetActive(false);
            }

            UpdateCameraSmooth(dt);
            RefreshHud(dt);
        }

        private void LateUpdate()
        {
            if (!_initialized || _exiting || ActiveInstance != this) return;
            // Guard against a paused host controller clearing fog/skybox on the transition frame.
            if (!RenderSettings.fog || (_surfaceSkyboxMat != null && RenderSettings.skybox != _surfaceSkyboxMat))
                ApplyBiomeRenderSettings();
        }

        private void TickAmbientWorldMotion(float dt)
        {
            if (_orbitalPlanetSpin != null)
                _orbitalPlanetSpin.Rotate(Vector3.up, 1.8f * dt, Space.Self);
            if (_skyDomeTransform != null && _heroGo != null)
                _skyDomeTransform.position = _heroGo.transform.position;
            if (_ambientParticlesAnchor != null && _heroGo != null)
                _ambientParticlesAnchor.position = _heroGo.transform.position + Vector3.up * 3.0f;

            if (_altarCrystal != null)
            {
                _altarCrystal.Rotate(Vector3.up, (IsSurveyed ? 36f : 18f) * dt, Space.Self);
                Vector3 lp = _altarCrystal.localPosition;
                lp.y = 3.55f + Mathf.Sin(_clock * 2.1f) * 0.24f;
                _altarCrystal.localPosition = lp;
            }
            if (_altarRuneRing != null)
                _altarRuneRing.transform.Rotate(Vector3.up, 10f * dt, Space.Self);
            if (_gateVortex != null)
                _gateVortex.Rotate(Vector3.up, 28f * dt, Space.Self);
            if (_dropletShipHover != null)
            {
                Vector3 hp = _dropletShipHover.localPosition;
                hp.y = 1.35f + Mathf.Sin(_clock * 1.9f) * 0.16f;
                _dropletShipHover.localPosition = hp;
            }
            if (_beaconPulseRing != null)
            {
                float p = 0.92f + 0.10f * Mathf.Sin(_clock * 2.6f);
                _beaconPulseRing.localScale = new Vector3(11.6f * p, 1f, 11.6f * p);
            }
            if (_guardianWorldCanvasTr != null && SurfaceCamera != null)
            {
                _guardianWorldCanvasTr.rotation = Quaternion.LookRotation(
                    _guardianWorldCanvasTr.position - SurfaceCamera.transform.position,
                    Vector3.up);
            }
        }

        private void TickCameraOrbitInput(float dt, Keyboard kb)
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                bool pointerFree = !IsPointerOverHud() && !UIInputBlocker.IsWorldPointerBlocked;
                if (mouse.rightButton.wasReleasedThisFrame || !mouse.rightButton.isPressed || !pointerFree)
                {
                    _orbitDragging = false;
                }
                else if (mouse.rightButton.wasPressedThisFrame)
                {
                    _orbitDragging = true;
                    _lastPointerPos = mouse.position.ReadValue();
                }

                if (_orbitDragging && pointerFree)
                {
                    Vector2 cur = mouse.position.ReadValue();
                    Vector2 delta = cur - _lastPointerPos;
                    _lastPointerPos = cur;
                    _orbitYawDeg += delta.x * 0.24f;
                    _orbitPitchDeg = Mathf.Clamp(_orbitPitchDeg - delta.y * 0.18f, 8f, 54f);
                }

                if (pointerFree)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f)
                        _orbitDistMeters = Mathf.Clamp(_orbitDistMeters - scroll * 0.012f, 5.8f, 18.5f);
                }
            }

            if (kb != null)
            {
                if (kb.qKey.isPressed) _orbitYawDeg -= 78f * dt;
                if (kb.eKey.isPressed) _orbitYawDeg += 78f * dt;
            }
        }

        private float TickHeroLocomotion(float dt, Keyboard kb)
        {
            Vector2 move = DesktopInputRouter.GetMoveVector();
            if (move.sqrMagnitude < 0.001f && kb != null)
            {
                float ix = 0f, iy = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) ix -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) ix += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) iy -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) iy += 1f;
                move = Vector2.ClampMagnitude(new Vector2(ix, iy), 1f);
            }

            bool sprint = DesktopInputRouter.IsSprintHeld()
                || (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed));
            bool isMounted = _session != null && _session.IsMounted && _session.ActiveMountSpeedMetersPerSec > 0.01f;
            bool isFlying = isMounted && _session.ActiveMountMode == MountTravelMode.Flight;

            float speed = isMounted
                ? TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(false, false, sprint, 1f, 1f, _session.ActiveMountSpeedMetersPerSec)
                : BaseHeroMoveSpeed * (sprint ? TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier : 1.0f);

            Vector3 wish = move.sqrMagnitude > 0.01f
                ? (Quaternion.Euler(0f, _orbitYawDeg, 0f) * new Vector3(move.x, 0f, move.y)).normalized
                : Vector3.zero;

            Vector3 curWorld = _heroGo.transform.position;
            Vector3 curLocal = curWorld - IsolatedWorldOrigin;
            float maxPlayableR = PlayableRadiusMeters - 3.5f;

            if (wish.sqrMagnitude > 0.001f)
            {
                float step = speed * dt;
                float dx = wish.x * step;
                float dz = wish.z * step;

                if (isFlying)
                {
                    Vector2 cand = ClampRadial(curLocal.x + dx, curLocal.z + dz, maxPlayableR);
                    float nextY = SampleHeightLocal(cand.x, cand.y);
                    curLocal.x = cand.x;
                    curLocal.z = cand.y;
                    _floorLocalY = Mathf.Lerp(_floorLocalY, nextY, 1f - Mathf.Exp(-7f * dt));
                }
                else if (TryHeroStepLocal(curLocal, curLocal.x + dx, curLocal.z + dz, maxPlayableR, out float y0))
                {
                    curLocal.x += dx; curLocal.z += dz; _floorLocalY = y0;
                }
                else if (Mathf.Abs(dx) > 1e-4f && TryHeroStepLocal(curLocal, curLocal.x + dx, curLocal.z, maxPlayableR, out float yX))
                {
                    curLocal.x += dx; _floorLocalY = yX;
                }
                else if (Mathf.Abs(dz) > 1e-4f && TryHeroStepLocal(curLocal, curLocal.x, curLocal.z + dz, maxPlayableR, out float yZ))
                {
                    curLocal.z += dz; _floorLocalY = yZ;
                }
                else
                {
                    for (int i = 0; i < MoveSlideAnglesDeg.Length; i++)
                    {
                        float rad = MoveSlideAnglesDeg[i] * Mathf.Deg2Rad;
                        float cos = Mathf.Cos(rad);
                        float sin = Mathf.Sin(rad);
                        float sc = Mathf.Max(0.45f, cos) * step;
                        float rx = curLocal.x + (wish.x * cos - wish.z * sin) * sc;
                        float rz = curLocal.z + (wish.x * sin + wish.z * cos) * sc;
                        if (TryHeroStepLocal(curLocal, rx, rz, maxPlayableR, out float ry))
                        {
                            curLocal.x = rx; curLocal.z = rz; _floorLocalY = ry;
                            break;
                        }
                    }
                }

                _heroGo.transform.rotation = Quaternion.Slerp(
                    _heroGo.transform.rotation,
                    Quaternion.LookRotation(wish, Vector3.up),
                    1f - Mathf.Exp(-12f * dt));
            }
            else
            {
                float targetFloor = SampleHeightLocal(curLocal.x, curLocal.z);
                _floorLocalY = Mathf.Lerp(_floorLocalY, targetFloor, 1f - Mathf.Exp(-14f * dt));
            }

            Vector3 nextWorld = IsolatedWorldOrigin + new Vector3(curLocal.x, _floorLocalY + _heroFootOffsetY, curLocal.z);
            _heroGo.transform.position = nextWorld;

            float normSpeed = wish.sqrMagnitude > 0.01f ? (sprint ? 1.0f : 0.65f) : 0f;
            if (!isMounted && _heroAnim != null)
            {
                _heroAnim.SetExplorationLocomotion(normSpeed, sprint, IsolatedWorldOrigin.y + _floorLocalY, dt);
            }
            return normSpeed;
        }

        private bool TryHeroStepLocal(Vector3 curLocal, float candX, float candZ, float maxRadius, out float nextFloorLocalY)
        {
            if (candX * candX + candZ * candZ > maxRadius * maxRadius)
            {
                nextFloorLocalY = _floorLocalY;
                return false;
            }
            nextFloorLocalY = SampleHeightLocal(candX, candZ);
            if (Mathf.Abs(nextFloorLocalY - _floorLocalY) > 2.8f) return false;

            _heroIgnoreScratch[0] = _heroGo.transform;
            Vector3 fromW = IsolatedWorldOrigin + new Vector3(curLocal.x, _floorLocalY, curLocal.z);
            Vector3 toW = IsolatedWorldOrigin + new Vector3(candX, nextFloorLocalY, candZ);
            float sweepY = Mathf.Abs(nextFloorLocalY - _floorLocalY) <= 0.75f ? toW.y : fromW.y;
            return !CharacterCollisionSweep.IsMoveBlockedBySolid(
                fromW, toW, sweepY,
                CharacterCollisionSweep.DefaultRadius,
                CharacterCollisionSweep.DefaultHeight,
                0.75f,
                _heroIgnoreScratch);
        }

        private void TickFallbackHeroAnimation(float dt, float normSpeed)
        {
            if (_fallbackRig == null) return;
            if (normSpeed > 0.05f)
            {
                _fallbackRig.GaitPhase += dt * (normSpeed > 0.8f ? 12.5f : 8.5f);
                float swing = Mathf.Sin(_fallbackRig.GaitPhase) * (normSpeed > 0.8f ? 36f : 24f);
                _fallbackRig.LeftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
                _fallbackRig.RightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                _fallbackRig.LeftArm.localRotation = Quaternion.Euler(-swing * 0.65f, 0f, 0f);
                if (_heroSwingAnimTimer <= 0f)
                    _fallbackRig.RightArm.localRotation = Quaternion.Euler(swing * 0.55f, 0f, 0f);
                _fallbackRig.Cape.localRotation = Quaternion.Euler(14f + normSpeed * 22f + Mathf.Sin(_clock * 5.2f) * 5f, 0f, 0f);
            }
            else
            {
                float damp = 1f - Mathf.Exp(-10f * dt);
                _fallbackRig.LeftLeg.localRotation = Quaternion.Slerp(_fallbackRig.LeftLeg.localRotation, Quaternion.identity, damp);
                _fallbackRig.RightLeg.localRotation = Quaternion.Slerp(_fallbackRig.RightLeg.localRotation, Quaternion.identity, damp);
                _fallbackRig.LeftArm.localRotation = Quaternion.Slerp(_fallbackRig.LeftArm.localRotation, Quaternion.identity, damp);
                if (_heroSwingAnimTimer <= 0f)
                    _fallbackRig.RightArm.localRotation = Quaternion.Slerp(_fallbackRig.RightArm.localRotation, Quaternion.identity, damp);
                _fallbackRig.Cape.localRotation = Quaternion.Euler(8f + Mathf.Sin(_clock * 2.3f) * 3f, 0f, 0f);
            }

            if (_heroSwingAnimTimer > 0f)
            {
                float t = 1f - Mathf.Clamp01(_heroSwingAnimTimer / 0.34f);
                float slashAngle = Mathf.Lerp(-75f, 75f, t);
                _fallbackRig.RightArm.localRotation = Quaternion.Euler(-68f, slashAngle, 0f);
            }
        }

        private void UpdateCameraSmooth(float dt)
        {
            if (SurfaceCamera == null || _heroGo == null) return;
            Vector3 target = ComputeDesiredCameraWorldPosition(out Vector3 pivot);
            float t = 1f - Mathf.Exp(-14f * dt);
            SurfaceCamera.transform.position = Vector3.Lerp(SurfaceCamera.transform.position, target, t);
            SurfaceCamera.transform.LookAt(pivot);
        }

        private void UpdateCameraImmediate()
        {
            if (SurfaceCamera == null || _heroGo == null) return;
            SurfaceCamera.transform.position = ComputeDesiredCameraWorldPosition(out Vector3 pivot);
            SurfaceCamera.transform.LookAt(pivot);
        }

        private Vector3 ComputeDesiredCameraWorldPosition(out Vector3 pivot)
        {
            pivot = _heroGo.transform.position + Vector3.up * 1.85f;
            Quaternion rot = Quaternion.Euler(_orbitPitchDeg, _orbitYawDeg, 0f);
            Vector3 dir = rot * Vector3.back;
            float dist = _orbitDistMeters;

            // Pull camera inward if a solid prop sits between pivot and camera
            RaycastHit[] hits = Physics.RaycastAll(pivot, dir, dist, ~0, QueryTriggerInteraction.Ignore);
            float best = dist;
            for (int i = 0; i < hits.Length; i++)
            {
                Transform tr = hits[i].transform;
                if (tr == null || tr.IsChildOf(_heroGo.transform)) continue;
                if (hits[i].distance < best && hits[i].distance > 1.2f)
                    best = hits[i].distance - 0.35f;
            }

            Vector3 desired = pivot + dir * Mathf.Max(2.4f, best);
            Vector3 loc = desired - IsolatedWorldOrigin;
            float maxCamR = PlayableRadiusMeters + 16f;
            float rad = Mathf.Sqrt(loc.x * loc.x + loc.z * loc.z);
            if (rad > maxCamR)
            {
                float s = maxCamR / rad;
                loc.x *= s;
                loc.z *= s;
            }
            float terrainWorldY = IsolatedWorldOrigin.y + SampleHeightLocal(loc.x, loc.z);
            float minCamY = terrainWorldY + 1.25f;
            if (desired.y < minCamY) desired.y = minCamY;
            desired.x = IsolatedWorldOrigin.x + loc.x;
            desired.z = IsolatedWorldOrigin.z + loc.z;
            return desired;
        }

        // =========================================================================
        // INTERACTION [F], SURVEY MODAL, GUARDIAN BOSS AI & COMBAT
        // =========================================================================
        private void TickNearestInteractable(Keyboard kb)
        {
            _nearestInteractable = null;
            float bestDist = float.MaxValue;
            Vector3 heroPos = _heroGo.transform.position;

            for (int i = 0; i < _interactables.Count; i++)
            {
                FrontierPlanetInteractable st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                if (st.Kind == FrontierInteractKind.Guardian && IsGuardianDefeated) continue;
                float d = Vector3.Distance(heroPos, st.transform.position);
                if (d <= st.SearchRadiusMeters && d < bestDist)
                {
                    bestDist = d;
                    _nearestInteractable = st;
                }
            }

            if (_nearestInteractable == null)
            {
                _hudPromptRoot?.SetActive(false);
                return;
            }

            string promptLabel;
            string iconPath;
            switch (_nearestInteractable.Kind)
            {
                case FrontierInteractKind.Altar:
                    promptLabel = IsSurveyed
                        ? string.Format(Tr("prompt.altar_done"), CurrentSpec.GetLocalizedAltarTitle(ActiveLang))
                        : CurrentSpec.GetLocalizedPrompt(ActiveLang);
                    iconPath = IsSurveyed ? IconCheckPath : IconAltarPath;
                    break;
                case FrontierInteractKind.Guardian:
                    promptLabel = string.Format(Tr("boss.engaged"), CurrentSpec.GetLocalizedBossTitle(ActiveLang));
                    iconPath = IconStrikePath;
                    break;
                case FrontierInteractKind.ConquestGate:
                    promptLabel = Tr("prompt.conquest_gate");
                    iconPath = IconConquestGatePath;
                    break;
                default:
                    promptLabel = string.Format(Tr("prompt.return_orbit"), CurrentSpec.GetLocalizedTitle(ActiveLang));
                    iconPath = IconLaunchShipPath;
                    break;
            }

            ShowPrompt(promptLabel, iconPath);

            if (kb != null && kb.fKey.wasPressedThisFrame)
                InteractWith(_nearestInteractable);
        }

        private void InteractWith(FrontierPlanetInteractable target)
        {
            if (target == null) return;
            switch (target.Kind)
            {
                case FrontierInteractKind.Altar:
                    OpenSurveyModal();
                    break;
                case FrontierInteractKind.Guardian:
                    PerformHeroAttack();
                    break;
                case FrontierInteractKind.ConquestGate:
                    LaunchConquest();
                    break;
                case FrontierInteractKind.ReturnBeacon:
                    ExitToOrbit();
                    break;
            }
        }

        public void OpenSurveyModal()
        {
            if (CurrentSpec == null) return;

            bool firstClaim = MarkCampaignFlag(SurveyPrefPrefix, SessionSurveyedKeys);
            _lastSurveyWasNewClaim = firstClaim;
            if (firstClaim)
            {
                IsSurveyed = true;
                _lastSurveyXp = Mathf.Max(120, CurrentSpec.MinLevel * 38);
                _lastSurveyMinerals = Mathf.Max(18, 12 + CurrentSpec.DangerTier * 8);
                _lastSurveyDust = Mathf.Max(12, 8 + CurrentSpec.DangerTier * 6);

                if (_session != null)
                {
                    if (_session.PlayerSquad != null)
                    {
                        for (int i = 0; i < _session.PlayerSquad.Count; i++)
                        {
                            var u = _session.PlayerSquad[i];
                            if (u != null && u.IsAlive)
                                ExperienceSystem.AwardExperience(u, _lastSurveyXp, Mathf.Max(10, _lastSurveyXp / 8), null);
                        }
                    }
                    _session.ResourceMine?.AddResource(PlanetResourceType.Minerals, _lastSurveyMinerals, _session.Inventory);
                    _session.CrystalDust += _lastSurveyDust;
                    _session.NotifyWorldPlanetVisited(CurrentSpec.PlanetId);
                    _session.NotifyStateChanged();
                    _session.SaveActiveCampaignDirect();
                }

                UpdateAltarSurveyedVisuals();
                PlaySfxSafe(SfxQuestCompletePath, GameSfxKind.LevelUp, 0.90f);
                ShowToast(string.Format(Tr("altar.reward_claimed"), _lastSurveyXp, _lastSurveyMinerals), 4.2f);
            }
            else
            {
                PlaySfxSafe(SfxConfirmChimePath, GameSfxKind.UiOpenModal, 0.78f);
            }

            _loreModalOpen = true;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, true);
            PopulateLoreModal();
            if (_loreModalRoot != null) _loreModalRoot.SetActive(true);
        }

        public void CloseSurveyModal()
        {
            if (!_loreModalOpen) return;
            _loreModalOpen = false;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            if (_loreModalRoot != null) _loreModalRoot.SetActive(false);
            PlaySfxSafe(SfxModalClosePath, GameSfxKind.UiCloseModal, 0.65f);
        }

        private void UpdateAltarSurveyedVisuals()
        {
            Color c = new Color(0.24f, 0.96f, 0.64f);
            if (_altarCrystalMat != null)
            {
                SetLitColor(_altarCrystalMat, c, c * 1.6f);
            }
            if (_altarLight != null)
            {
                _altarLight.color = c;
                _altarLight.intensity = 5.4f;
            }
            if (_altarSparkles != null)
            {
                var sm = _altarSparkles.main;
                sm.startColor = c;
            }
        }

        public void PerformHeroAttack()
        {
            if (_heroGo == null || _attackCd > 0f || _loreModalOpen) return;
            _attackCd = AttackCooldownSec;
            _heroSwingAnimTimer = 0.34f;
            _session?.NotifyHeroEnteredCombat();

            if (_heroAnim != null)
            {
                _heroAnim.TriggerActionAnimation(HeroMotionState.StrikeObject, 0.45f);
            }

            // Face guardian automatically if close and alive
            if (_guardianGo != null && !IsGuardianDefeated)
            {
                Vector3 toBoss = _guardianGo.transform.position - _heroGo.transform.position;
                toBoss.y = 0f;
                if (toBoss.sqrMagnitude > 0.05f && toBoss.magnitude <= AttackRangeMeters + 2.5f)
                {
                    _heroGo.transform.rotation = Quaternion.LookRotation(toBoss.normalized, Vector3.up);
                }
            }

            SpawnHeroSlashArcVfx();
            PlaySfxSafe(null, GameSfxKind.SwordSlash, 0.85f);

            if (_guardianGo == null || IsGuardianDefeated) return;
            float dist = Vector3.Distance(_heroGo.transform.position, _guardianGo.transform.position);
            if (dist <= AttackRangeMeters)
            {
                _lastCombatClock = _clock;
                int dmg = ComputeHeroAttackDamage();
                GuardianHp = Mathf.Max(0, GuardianHp - dmg);
                _guardianHitFlashTimer = 0.24f;
                SpawnHitBurstVfx(_guardianGo.transform.position + Vector3.up * 1.6f, new Color(0.50f, 0.96f, 1.0f));

                if (GuardianHp <= 0)
                {
                    HandleGuardianDefeated();
                }
            }
        }

        private void HandleGuardianDefeated()
        {
            IsGuardianDefeated = true;
            _guardianTelegraphTimer = 0f;
            if (_guardianTelegraphRing != null) _guardianTelegraphRing.SetActive(false);
            if (_guardianTelegraphFill != null) _guardianTelegraphFill.SetActive(false);
            if (_guardianGo != null)
            {
                SpawnHitBurstVfx(_guardianGo.transform.position + Vector3.up * 1.5f, new Color(1.0f, 0.72f, 0.28f));
                _guardianGo.SetActive(false);
            }

            int xpReward = Mathf.Max(220, _guardianLevel * 65);
            int sobReward = Mathf.Max(140, _guardianLevel * 42);
            int dustReward = Mathf.Max(18, CurrentSpec.DangerTier * 12);

            bool firstClear = MarkCampaignFlag(BossPrefPrefix, SessionBossClearedKeys);
            if (firstClear && _session != null)
            {
                if (_session.Inventory != null)
                    _session.Inventory.Gold += sobReward;
                _session.CrystalDust += dustReward;
                if (_session.PlayerSquad != null)
                {
                    for (int i = 0; i < _session.PlayerSquad.Count; i++)
                    {
                        var u = _session.PlayerSquad[i];
                        if (u != null && u.IsAlive)
                            ExperienceSystem.AwardExperience(u, xpReward, Mathf.Max(18, xpReward / 6), null);
                    }
                }
                _session.NotifyWorldEnemyDefeated(1, isBoss: true);
                _session.NotifyStateChanged();
                _session.SaveActiveCampaignDirect();
            }

            PlaySfxSafe(SfxQuestCompletePath, GameSfxKind.LevelUp, 1.0f);
            ShowToast(string.Format(Tr("boss.defeated_toast"), xpReward, sobReward), 4.6f);
        }

        private void TickGuardianAi(float dt)
        {
            if (_guardianGo == null || IsGuardianDefeated || _heroGo == null) return;
            if (!IsFinite(dt) || dt < 0f) return;

            if (_guardianHitFlashTimer > 0f && dt > 0f)
                _guardianHitFlashTimer = Mathf.Max(0f, _guardianHitFlashTimer - dt);

            Transform parentTr = _guardianGo.transform.parent;
            Vector3 bossWorld = _guardianGo.transform.position;
            Vector3 heroWorld = _heroGo.transform.position;
            if (!IsFinite(bossWorld) || !IsFinite(heroWorld)) return;

            Vector3 bossLocal = parentTr != null ? parentTr.InverseTransformPoint(bossWorld) : bossWorld;
            Vector3 heroLocal = parentTr != null ? parentTr.InverseTransformPoint(heroWorld) : heroWorld;
            if (!IsFinite(bossLocal) || !IsFinite(heroLocal)) return;

            float startFloorLocalY = SampleHeightLocal(bossLocal.x, bossLocal.z);
            if (!IsFinite(startFloorLocalY)) return;

            Vector3 bossFeetLocal = new Vector3(bossLocal.x, startFloorLocalY, bossLocal.z);
            Vector3 fromFeet = parentTr != null ? parentTr.TransformPoint(bossFeetLocal) : bossFeetLocal;
            if (!IsFinite(fromFeet)) return;

            Vector2 homeXZ = GuardianLocalXZ;
            Vector2 heroLocalXZ = new Vector2(heroLocal.x, heroLocal.z);
            Vector2 bossLocalXZ = new Vector2(bossLocal.x, bossLocal.z);
            float distToHero = Vector2.Distance(heroLocalXZ, bossLocalXZ);
            float distFromHome = Vector2.Distance(bossLocalXZ, homeXZ);

            bool aggro = distToHero <= GuardianAggroRadiusMeters && distFromHome <= GuardianLeashRadiusMeters;
            if (aggro && !_guardianEngagedAnnounced)
            {
                _guardianEngagedAnnounced = true;
                ShowToast(string.Format(Tr("boss.engaged"), CurrentSpec.GetLocalizedBossTitle(ActiveLang)), 2.8f);
            }

            float safePlayableR = IsFinite(PlayableRadiusMeters) ? PlayableRadiusMeters : 68f;
            float maxBossR = Mathf.Max(0f, safePlayableR - (GuardianBodyRadiusMeters + GuardianBoundaryMarginMeters));
            _guardianActiveMaxRadius = maxBossR;
            _guardianActiveHeroLocalXZ = heroLocalXZ;

            _guardianIgnoreScratch[0] = _guardianGo.transform;
            _guardianIgnoreScratch[1] = _heroGo.transform;
            _guardianIgnoreScratch[2] = _terrainTransform;

            bool moved = false;
            bool wantedToMove = false;
            Vector3 moveFaceDirWorld = Vector3.zero;
            Vector3 startLocal = bossLocal;

            if (dt > 0f)
            {
                // 1) Hero-boss body separation (active even during telegraph/idle/patrol)
                if (distToHero < GuardianHeroMinSeparationMeters)
                {
                    Vector3 awayWorld = new Vector3(bossWorld.x - heroWorld.x, 0f, bossWorld.z - heroWorld.z);
                    if (awayWorld.sqrMagnitude <= 1e-6f)
                    {
                        Vector3 homeWorld = parentTr != null
                            ? parentTr.TransformPoint(new Vector3(homeXZ.x, startFloorLocalY, homeXZ.y))
                            : new Vector3(homeXZ.x, startFloorLocalY, homeXZ.y);
                        awayWorld = new Vector3(homeWorld.x - heroWorld.x, 0f, homeWorld.z - heroWorld.z);
                    }
                    if (awayWorld.sqrMagnitude <= 1e-6f)
                    {
                        Vector3 back = -_guardianGo.transform.forward;
                        awayWorld = new Vector3(back.x, 0f, back.z);
                    }
                    if (awayWorld.sqrMagnitude <= 1e-6f)
                        awayWorld = Vector3.forward;

                    float overlap = GuardianHeroMinSeparationMeters - distToHero;
                    float sepStep = Mathf.Min(overlap, GuardianSeparationSpeedMetersPerSec * dt);
                    if (sepStep > 0.0005f)
                    {
                        wantedToMove = true;
                        if (TryStepGuardianAvoidance(parentTr, ref bossLocal, ref fromFeet, awayWorld, sepStep, out Vector3 sepDir))
                        {
                            moved = true;
                            if (!aggro)
                                moveFaceDirWorld = sepDir;
                        }
                        else
                        {
                            _guardianDetourSide = -_guardianDetourSide;
                        }
                    }
                }

                // 2) Out-of-bounds recovery if boss ever starts outside PlayableRadius - boss radius margin
                float curRSq = bossLocal.x * bossLocal.x + bossLocal.z * bossLocal.z;
                if (!moved && curRSq > maxBossR * maxBossR)
                {
                    Vector3 toCenterLocal = new Vector3(-bossLocal.x, 0f, -bossLocal.z);
                    Vector3 toCenterWorld = parentTr != null ? parentTr.TransformDirection(toCenterLocal) : toCenterLocal;
                    float excess = Mathf.Sqrt(curRSq) - maxBossR;
                    float returnStep = Mathf.Min(excess, GuardianPatrolMaxSpeedMetersPerSec * dt);
                    if (returnStep > 0.0005f)
                    {
                        wantedToMove = true;
                        if (TryStepGuardianAvoidance(parentTr, ref bossLocal, ref fromFeet, toCenterWorld, returnStep, out Vector3 retDir))
                        {
                            moved = true;
                            moveFaceDirWorld = retDir;
                        }
                        else
                        {
                            _guardianDetourSide = -_guardianDetourSide;
                        }
                    }
                }

                // 3) Chase toward hero with Physics capsule sweep + fan-angle detour
                if (!moved && aggro && _guardianTelegraphTimer <= 0f)
                {
                    Vector2 toHero = new Vector2(heroLocal.x - bossLocal.x, heroLocal.z - bossLocal.z);
                    float d = toHero.magnitude;
                    if (d > 3.2f)
                    {
                        wantedToMove = true;
                        float stepDist = Mathf.Min(GuardianMoveSpeedMetersPerSec * dt, d - 3.2f);
                        Vector3 desiredLocalDir = new Vector3(toHero.x / d, 0f, toHero.y / d);
                        Vector3 desiredWorldDir = parentTr != null ? parentTr.TransformDirection(desiredLocalDir) : desiredLocalDir;
                        if (TryStepGuardianAvoidance(parentTr, ref bossLocal, ref fromFeet, desiredWorldDir, stepDist, out Vector3 chaseDir))
                        {
                            moved = true;
                            moveFaceDirWorld = chaseDir;
                        }
                        else
                        {
                            _guardianDetourSide = -_guardianDetourSide;
                        }
                    }
                }
                // 4) Gentle figure-8 patrol around arena center
                else if (!moved && _guardianTelegraphTimer <= 0f)
                {
                    float px = homeXZ.x + Mathf.Sin(_clock * 0.42f) * 5.2f;
                    float pz = homeXZ.y + Mathf.Sin(_clock * 0.84f) * 2.6f;
                    Vector2 toPatrol = new Vector2(px - bossLocal.x, pz - bossLocal.z);
                    float pd = toPatrol.magnitude;
                    float lerpFrac = Mathf.Clamp01(1f - Mathf.Exp(-2.2f * dt));
                    float stepDist = Mathf.Min(pd * lerpFrac, GuardianPatrolMaxSpeedMetersPerSec * dt);
                    if (pd > 0.05f && stepDist > 0.0005f)
                    {
                        wantedToMove = true;
                        Vector3 desiredLocalDir = new Vector3(toPatrol.x / pd, 0f, toPatrol.y / pd);
                        Vector3 desiredWorldDir = parentTr != null ? parentTr.TransformDirection(desiredLocalDir) : desiredLocalDir;
                        if (TryStepGuardianAvoidance(parentTr, ref bossLocal, ref fromFeet, desiredWorldDir, stepDist, out Vector3 patrolDir))
                        {
                            moved = true;
                            moveFaceDirWorld = patrolDir;
                        }
                        else
                        {
                            _guardianDetourSide = -_guardianDetourSide;
                        }
                    }
                }

                // 5) Escape overlap with static props even when idling/telegraphing
                if (!moved && CharacterCollisionSweep.IsBlockedAt(
                        fromFeet, fromFeet.y,
                        GuardianBodyRadiusMeters, GuardianBodyHeightMeters, GuardianMaxStepUpMeters,
                        _guardianIgnoreScratch))
                {
                    Vector2 toHome = new Vector2(homeXZ.x - bossLocal.x, homeXZ.y - bossLocal.z);
                    Vector3 escLocalDir = toHome.sqrMagnitude > 0.01f
                        ? new Vector3(toHome.x, 0f, toHome.y)
                        : Vector3.forward;
                    Vector3 escWorldDir = parentTr != null ? parentTr.TransformDirection(escLocalDir) : escLocalDir;
                    wantedToMove = true;
                    if (TryStepGuardianAvoidance(parentTr, ref bossLocal, ref fromFeet, escWorldDir, GuardianMoveSpeedMetersPerSec * dt, out Vector3 escDir))
                    {
                        moved = true;
                        if (!aggro)
                            moveFaceDirWorld = escDir;
                    }
                    else
                    {
                        _guardianDetourSide = -_guardianDetourSide;
                    }
                }

                float movedDx = bossLocal.x - startLocal.x;
                float movedDz = bossLocal.z - startLocal.z;
                float movedDist = Mathf.Sqrt(movedDx * movedDx + movedDz * movedDz);
                if (wantedToMove && (!moved || movedDist < 0.08f * dt))
                {
                    _guardianStuckTimer += dt;
                    if (_guardianStuckTimer >= GuardianStuckFlipSec)
                    {
                        _guardianDetourSide = -_guardianDetourSide;
                        _guardianStuckTimer = 0f;
                    }
                }
                else
                {
                    _guardianStuckTimer = 0f;
                }
            }

            if (!moved && IsFinite(startFloorLocalY))
                bossLocal.y = startFloorLocalY;

            if (IsFinite(bossLocal))
            {
                _guardianGo.transform.localPosition = bossLocal;
                _guardianLocalPos = bossLocal;
            }

            distToHero = Vector2.Distance(heroLocalXZ, new Vector2(bossLocal.x, bossLocal.z));

            Vector3 lookDir;
            if (moveFaceDirWorld.sqrMagnitude > 0.001f)
            {
                lookDir = moveFaceDirWorld;
            }
            else if (aggro)
            {
                lookDir = new Vector3(heroWorld.x - fromFeet.x, 0f, heroWorld.z - fromFeet.z);
            }
            else
            {
                Vector3 patrolTangentLocal = new Vector3(Mathf.Cos(_clock * 0.42f), 0f, Mathf.Cos(_clock * 0.84f));
                lookDir = parentTr != null ? parentTr.TransformDirection(patrolTangentLocal) : patrolTangentLocal;
                lookDir.y = 0f;
            }
            if (IsFinite(lookDir) && lookDir.sqrMagnitude > 0.02f)
            {
                float rotBlend = dt > 0f ? Mathf.Clamp01(1f - Mathf.Exp(-7f * dt)) : 0f;
                _guardianGo.transform.rotation = Quaternion.Slerp(
                    _guardianGo.transform.rotation,
                    Quaternion.LookRotation(lookDir.normalized, Vector3.up),
                    rotBlend);
            }

            float pulseScale = _guardianHitFlashTimer > 0f ? 1.12f : 1.0f;
            if (_guardianModelHost != null)
                _guardianModelHost.transform.localScale = Vector3.one * pulseScale;

            bool teleOn = _guardianTelegraphTimer > 0f;
            if (_guardianLight != null)
            {
                _guardianLight.intensity = _guardianHitFlashTimer > 0f ? 8.5f : teleOn ? (6.4f + Mathf.Sin(_clock * 20f) * 2.2f) : 4.0f;
            }
            if (_guardianHpRingMat != null)
            {
                float hpFrac = GuardianMaxHp > 0 ? Mathf.Clamp01(GuardianHp / (float)GuardianMaxHp) : 0f;
                Color ringCol = Color.Lerp(new Color(1.0f, 0.14f, 0.14f), new Color(1.0f, 0.62f, 0.22f), hpFrac);
                ringCol.a = 0.82f;
                SetTransparentColor(_guardianHpRingMat, ringCol);
            }

            // Telegraph ring visuals
            float radius = _guardianTelegraphIsPulse ? GuardianPulseRadiusMeters : GuardianMeleeRangeMeters;
            if (_guardianTelegraphRing != null)
            {
                _guardianTelegraphRing.SetActive(teleOn);
                if (teleOn)
                {
                    float d = radius * 2f;
                    _guardianTelegraphRing.transform.localScale = new Vector3(d, 1f, d);
                }
            }
            if (_guardianTelegraphFill != null)
            {
                _guardianTelegraphFill.SetActive(teleOn);
                if (teleOn)
                {
                    float prog = Mathf.Clamp01(1f - _guardianTelegraphTimer / Mathf.Max(0.1f, _guardianTelegraphDuration));
                    float d = Mathf.Lerp(radius * 0.35f, radius * 2f, prog);
                    _guardianTelegraphFill.transform.localScale = new Vector3(d, 1f, d);
                }
            }

            if (_loreModalOpen || InvulnerabilityGuard.IsInvulnerable || _recoveryInvulnTimer > 0f)
            {
                return;
            }

            if (_guardianTelegraphTimer > 0f)
            {
                _guardianTelegraphTimer -= dt;
                if (_guardianTelegraphTimer <= 0f)
                {
                    _guardianTelegraphTimer = 0f;
                    _lastCombatClock = _clock;
                    SpawnHitBurstVfx(_guardianGo.transform.position + Vector3.up * 0.6f, new Color(1.0f, 0.28f, 0.14f));
                    if (distToHero <= radius)
                    {
                        int dmg = Mathf.Max(10, Mathf.RoundToInt(_guardianAtk * (_guardianTelegraphIsPulse ? 0.92f : 0.68f)));
                        HeroHp = Mathf.Max(0, HeroHp - dmg);
                        if (dmg > 0)
                            _session?.NotifyHeroDamagedAndRollMountKnockOff(dmg, Mathf.Max(1, HeroMaxHp), allowKnockOff: HeroHp > 0);
                        if (HeroHp <= 0)
                        {
                            HandleHeroRecoverToPad();
                            return;
                        }
                    }
                    _guardianAttackTimer = GuardianAttackIntervalSec;
                }
            }
            else if (aggro)
            {
                _guardianAttackTimer -= dt;
                if (_guardianAttackTimer <= 0f)
                {
                    _guardianTelegraphIsPulse = distToHero > GuardianMeleeRangeMeters * 0.95f || UnityEngine.Random.value < 0.45f;
                    _guardianTelegraphDuration = _guardianTelegraphIsPulse ? GuardianPulseTelegraphSec : GuardianMeleeTelegraphSec;
                    _guardianTelegraphTimer = _guardianTelegraphDuration;
                    _lastCombatClock = _clock;
                }
            }
        }

        private bool TryStepGuardianAvoidance(
            Transform parentTr,
            ref Vector3 bossLocal,
            ref Vector3 fromFeet,
            Vector3 desiredWorldDirXZ,
            float stepDist,
            out Vector3 outDirXZ)
        {
            outDirXZ = Vector3.zero;
            if (!IsFinite(desiredWorldDirXZ) || !IsFinite(stepDist) || stepDist <= 0.0001f)
                return false;

            Vector3 dirXZ = new Vector3(desiredWorldDirXZ.x, 0f, desiredWorldDirXZ.z);
            float dirSq = dirXZ.sqrMagnitude;
            if (!IsFinite(dirSq) || dirSq <= 1e-6f)
                return false;
            dirXZ /= Mathf.Sqrt(dirSq);

            if (_guardianIsWalkableFn == null)
                _guardianIsWalkableFn = IsGuardianWorldWalkableXZ;
            if (_guardianSampleFloorFn == null)
                _guardianSampleFloorFn = SampleGuardianWorldFloorY;

            float curLocalX = bossLocal.x;
            float curLocalZ = bossLocal.z;
            float hdx = curLocalX - _guardianActiveHeroLocalXZ.x;
            float hdz = curLocalZ - _guardianActiveHeroLocalXZ.y;

            _guardianActiveParent = parentTr;
            _guardianActiveWorldRefY = fromFeet.y;
            _guardianActiveCurRadiusSq = curLocalX * curLocalX + curLocalZ * curLocalZ;
            _guardianActiveHeroDistSq = hdx * hdx + hdz * hdz;

            try
            {
                if (!CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                        fromFeet,
                        dirXZ,
                        stepDist,
                        GuardianBodyRadiusMeters,
                        GuardianBodyHeightMeters,
                        GuardianMaxStepUpMeters,
                        ref _guardianDetourSide,
                        _guardianIsWalkableFn,
                        _guardianSampleFloorFn,
                        out Vector3 outFeet,
                        out Vector3 chosenDirXZ,
                        _guardianIgnoreScratch))
                {
                    return false;
                }

                if (!IsFinite(outFeet) || !IsFinite(chosenDirXZ))
                    return false;

                Vector3 nextLocal = parentTr != null ? parentTr.InverseTransformPoint(outFeet) : outFeet;
                if (!IsFinite(nextLocal))
                    return false;

                bossLocal = nextLocal;
                fromFeet = outFeet;
                outDirXZ = new Vector3(chosenDirXZ.x, 0f, chosenDirXZ.z);
                return true;
            }
            finally
            {
                _guardianActiveParent = null;
            }
        }

        private bool IsGuardianWorldWalkableXZ(float wx, float wz)
        {
            if (!IsFinite(wx) || !IsFinite(wz)) return false;
            Vector3 worldPt = new Vector3(wx, _guardianActiveWorldRefY, wz);
            Vector3 localPt = _guardianActiveParent != null
                ? _guardianActiveParent.InverseTransformPoint(worldPt)
                : worldPt;
            if (!IsFinite(localPt.x) || !IsFinite(localPt.z)) return false;

            float maxR = _guardianActiveMaxRadius;
            float maxRSq = maxR * maxR;
            float candRSq = localPt.x * localPt.x + localPt.z * localPt.z;
            if (candRSq > maxRSq)
            {
                bool allowingReturnInside = _guardianActiveCurRadiusSq > maxRSq
                    && candRSq < _guardianActiveCurRadiusSq - 1e-4f;
                if (!allowingReturnInside)
                    return false;
            }

            float hdx = localPt.x - _guardianActiveHeroLocalXZ.x;
            float hdz = localPt.z - _guardianActiveHeroLocalXZ.y;
            float candHeroDistSq = hdx * hdx + hdz * hdz;
            float minSepSq = GuardianHeroMinSeparationMeters * GuardianHeroMinSeparationMeters;
            if (candHeroDistSq < minSepSq && candHeroDistSq < _guardianActiveHeroDistSq - 1e-4f)
                return false;

            return true;
        }

        private float SampleGuardianWorldFloorY(float wx, float wz)
        {
            if (!IsFinite(wx) || !IsFinite(wz)) return float.NaN;
            Vector3 worldPt = new Vector3(wx, _guardianActiveWorldRefY, wz);
            Vector3 localPt = _guardianActiveParent != null
                ? _guardianActiveParent.InverseTransformPoint(worldPt)
                : worldPt;
            if (!IsFinite(localPt.x) || !IsFinite(localPt.z)) return float.NaN;

            float ly = SampleHeightLocal(localPt.x, localPt.z);
            if (!IsFinite(ly)) return float.NaN;
            if (_guardianActiveParent == null) return ly;
            return _guardianActiveParent.TransformPoint(new Vector3(localPt.x, ly, localPt.z)).y;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private void HandleHeroRecoverToPad()
        {
            HeroHp = HeroMaxHp;
            _recoveryInvulnTimer = RecoveryInvulnSec;
            _guardianTelegraphTimer = 0f;
            _session?.ClearMountCombatLock();
            float ly = SampleHeightLocal(HeroSpawnLocalXZ.x, HeroSpawnLocalXZ.y);
            _floorLocalY = ly;
            if (_heroGo != null)
                _heroGo.transform.position = IsolatedWorldOrigin + new Vector3(HeroSpawnLocalXZ.x, ly + _heroFootOffsetY, HeroSpawnLocalXZ.y);
            PlaySfxSafe(SfxDockLatchPath, GameSfxKind.TimeLoopRewind, 0.85f);
            ShowToast(CurrentSpec.GetLocalizedTitle(ActiveLang) + " - " + Tr("orbit.returning"), 2.4f);
        }

        public void LaunchConquest()
        {
            if (_exiting || CurrentSpec == null) return;
            if (!CurrentSpec.ConquestAvailable)
            {
                ShowToast(Tr("conquest.unavailable"), 2.8f);
                return;
            }
            string pid = CurrentSpec.PlanetId;
            Action<string> cb = _onLaunchConquest;
            ShowToast(Tr("conquest.launching"), 1.8f);

            // Keep CursorOwnerKey active across the handoff and update saved cursor state so
            // ExitToOrbitInternal / DestroyImmediate cannot restore SpaceFlight3D's Locked/hidden
            // cursor directly under the Briefing modal.
            _deferCursorReleaseForHandoff = true;
            GameCursorTheme.ForceUnlockAndShow(CursorOwnerKey);

            try
            {
                ExitToOrbitInternal(invokeCallback: false, releaseCursor: false);
                GameCursorTheme.ForceUnlockAndShow(CursorOwnerKey);
                cb?.Invoke(pid);
            }
            finally
            {
                _deferCursorReleaseForHandoff = false;
                GameCursorTheme.SetUiPointerRequired(CursorOwnerKey, false);
                if (UIInputBlocker.IsModalOpen)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
        }

        public void ExitToOrbit()
        {
            ExitToOrbitInternal(invokeCallback: true);
        }

        private void ExitToOrbitInternal(bool invokeCallback, bool releaseCursor = true)
        {
            if (_exiting) return;
            _exiting = true;

            CloseSurveyModal();
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            if (releaseCursor && !_deferCursorReleaseForHandoff)
                GameCursorTheme.SetUiPointerRequired(CursorOwnerKey, false);

            // Cleanly dismount hero rig pivot before destroying root
            var mountRig = _heroGo != null ? _heroGo.GetComponent<HeroMountRigController>() : null;
            if (mountRig != null && (mountRig.IsMounted || (_session != null && _session.IsMounted)))
                mountRig.ForceDismount();
            else if (_session != null && _session.IsMounted)
                _session.SetMounted(false);

            PlaySfxSafe(SfxModalClosePath, GameSfxKind.UiCloseModal, 0.65f);

            Action returnCb = _onReturnToOrbit;
            _onReturnToOrbit = null;
            _onLaunchConquest = null;

            RestoreHostEnvironmentIfNeeded();
            if (ActiveInstance == this) ActiveInstance = null;

            if (invokeCallback)
                returnCb?.Invoke();

            DestroySafe(gameObject);
        }

        // =========================================================================
        // PROCEDURAL VFX (SLASH ARC & IMPACT BURST)
        // =========================================================================
        private void EnsureVfxSharedAssets()
        {
            _flatQuadMesh = BuildHorizontalQuadMesh("FrontierFlatQuad");
            _slashArcMesh = BuildCrescentArcMesh("FrontierSlashArc", 2.0f, 3.1f, 135f, 16);
            _ringTex = BakeRadialRingTexture("FrontierRingTex", 128, 0.72f, 1.0f, 0.08f);
            _slashTex = BakeSoftGlowTexture("FrontierSlashTex", 64);
            _moteTex = BakeSoftGlowTexture("FrontierMoteTex", 64);
        }

        private void SpawnHeroSlashArcVfx()
        {
            Color c = new Color(0.38f, 0.92f, 1.0f, 0.95f);
            Material mat = CreateTransparentMaterial("Mat_HeroSlashVfx", c, additive: true, tex: _slashTex);
            var go = CreateMeshObject("HeroSlashArcVfx", _worldRoot, _slashArcMesh, mat, false, false);
            go.transform.position = _heroGo.transform.position + Vector3.up * 1.15f + _heroGo.transform.forward * 0.65f;
            go.transform.rotation = _heroGo.transform.rotation * Quaternion.Euler(0f, 0f, -14f);
            _activeVfx.Add(new ActiveSlashVfx
            {
                Go = go,
                Mat = mat,
                Elapsed = 0f,
                Duration = 0.24f,
                StartScale = Vector3.one * 0.78f,
                EndScale = Vector3.one * 1.48f,
                BaseColor = c,
                RiseSpeed = 0.35f,
                SpinDegPerSec = 260f
            });
        }

        private void SpawnHitBurstVfx(Vector3 worldPos, Color col)
        {
            Material mat = CreateTransparentMaterial("Mat_HitBurstVfx", col, additive: true, tex: _ringTex);
            var go = CreateMeshObject("HitBurstRing", _worldRoot, _flatQuadMesh, mat, false, false);
            go.transform.position = worldPos;
            _activeVfx.Add(new ActiveSlashVfx
            {
                Go = go,
                Mat = mat,
                Elapsed = 0f,
                Duration = 0.32f,
                StartScale = Vector3.one * 0.8f,
                EndScale = Vector3.one * 5.2f,
                BaseColor = col,
                RiseSpeed = 0.6f,
                SpinDegPerSec = 0f
            });
        }

        private void TickActiveVfx(float dt)
        {
            for (int i = _activeVfx.Count - 1; i >= 0; i--)
            {
                ActiveSlashVfx v = _activeVfx[i];
                if (v == null || v.Go == null)
                {
                    _activeVfx.RemoveAt(i);
                    continue;
                }
                v.Elapsed += dt;
                float t = Mathf.Clamp01(v.Elapsed / Mathf.Max(0.05f, v.Duration));
                v.Go.transform.localScale = Vector3.Lerp(v.StartScale, v.EndScale, t);
                v.Go.transform.position += Vector3.up * (v.RiseSpeed * dt);
                if (Mathf.Abs(v.SpinDegPerSec) > 0.1f)
                    v.Go.transform.Rotate(Vector3.up, v.SpinDegPerSec * dt, Space.Self);
                if (v.Mat != null)
                {
                    Color c = v.BaseColor;
                    c.a = Mathf.Lerp(v.BaseColor.a, 0f, t);
                    SetTransparentColor(v.Mat, c);
                }
                if (t >= 1f)
                {
                    DestroySafe(v.Go);
                    DestroySafe(v.Mat);
                    _activeVfx.RemoveAt(i);
                }
            }
        }

        // =========================================================================
        // OBSIDIAN HUD (uGUI, REAL PNG ICONS ONLY, ZERO UNICODE EMOJI/GLYPHS)
        // =========================================================================
        private void BuildObsidianHud()
        {
            var canvasGo = new GameObject("FrontierPlanetObsidianHud");
            canvasGo.transform.SetParent(transform, false);
            _hudCanvas = canvasGo.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 120;
            canvasGo.AddComponent<GraphicRaycaster>();

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _hudFont = PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. Top-Left compact Obsidian Planet Nameplate
            var card = CreateObsidianPanel("PlanetNameplate", canvasGo.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -24f), new Vector2(368f, 204f),
                new Color(0.03f, 0.045f, 0.08f, 0.90f), _accentColor);

            var biomeIcon = CreatePngIcon("BiomeIcon", card.transform, IconOrbitalPath, new Vector2(28f, -26f), new Vector2(24f, 24f), _accentColor);
            biomeIcon.anchorMin = new Vector2(0f, 1f); biomeIcon.anchorMax = new Vector2(0f, 1f);

            _hudBiomeText = CreateTopLeftText("BiomeBadge", card.transform, 11, FontStyle.Bold, _accentColor, new Vector2(48f, -18f), new Vector2(290f, 18f));
            _hudPlanetTitleText = CreateTopLeftText("PlanetTitle", card.transform, 21, FontStyle.Bold, new Color(0.96f, 0.97f, 1.0f), new Vector2(18f, -42f), new Vector2(332f, 28f));

            _hudDangerText = CreateTopLeftText("DangerTier", card.transform, 12, FontStyle.Bold, new Color(1.0f, 0.72f, 0.34f), new Vector2(18f, -74f), new Vector2(150f, 18f));
            _hudLevelText = CreateTopLeftText("MinLevel", card.transform, 12, FontStyle.Normal, new Color(0.76f, 0.84f, 0.94f), new Vector2(168f, -74f), new Vector2(180f, 18f));
            _hudHazardText = CreateTopLeftText("Hazard", card.transform, 12, FontStyle.Normal, new Color(0.84f, 0.88f, 0.96f), new Vector2(18f, -94f), new Vector2(330f, 18f));

            _hudSurveyIcon = CreateTopLeftIcon("SurveyIcon", card.transform, IconAltarPath, new Vector2(26f, -125f), new Vector2(16f, 16f), _accentColor);
            _hudSurveyText = CreateTopLeftText("SurveyStatus", card.transform, 12, FontStyle.Bold, new Color(0.86f, 0.92f, 0.98f), new Vector2(42f, -117f), new Vector2(142f, 18f));

            _hudGuardianStatusIcon = CreateTopLeftIcon("GuardianIcon", card.transform, IconWarningPath, new Vector2(194f, -125f), new Vector2(16f, 16f), new Color(1.0f, 0.42f, 0.32f));
            _hudGuardianStatusText = CreateTopLeftText("GuardianStatus", card.transform, 12, FontStyle.Bold, new Color(0.95f, 0.82f, 0.80f), new Vector2(210f, -117f), new Vector2(148f, 18f));

            // Compact Hero HP bar inside nameplate
            _hudHeroHpFill = CreateHudBar("HeroHpBar", card.transform, new Vector2(18f, -150f), new Vector2(332f, 16f),
                new Color(0.08f, 0.14f, 0.18f, 0.96f), new Color(0.22f, 0.86f, 0.62f, 1f), out _hudHeroHpText);

            var factionLbl = CreateTopLeftText("FactionMeta", card.transform, 11, FontStyle.Normal, new Color(0.60f, 0.68f, 0.80f), new Vector2(18f, -174f), new Vector2(156f, 18f));
            factionLbl.text = Tr("faction." + CurrentSpec.FactionId.ToString());

            var badgeGo = new GameObject("ConquestStatusBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(card.transform, false);
            var badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(1f, 1f); badgeRt.anchorMax = new Vector2(1f, 1f);
            badgeRt.pivot = new Vector2(1f, 1f);
            badgeRt.anchoredPosition = new Vector2(-18f, -173f);
            badgeRt.sizeDelta = new Vector2(168f, 20f);
            _hudConquestBadgeBg = badgeGo.GetComponent<Image>();
            _hudConquestBadgeBg.color = new Color(0.05f, 0.08f, 0.13f, 0.92f);
            _hudConquestBadgeBg.raycastTarget = false;
            _hudConquestBadgeOutline = badgeGo.AddComponent<Outline>();
            _hudConquestBadgeOutline.effectColor = new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.65f);
            _hudConquestBadgeOutline.effectDistance = new Vector2(1.0f, -1.0f);
            _hudConquestBadgeIcon = CreatePngIcon("BadgeIcon", badgeGo.transform, IconConquestGatePath, new Vector2(10f, 0f), new Vector2(12f, 12f), _accentColor).GetComponent<Image>();
            _hudConquestBadgeText = CreateUiText("BadgeText", badgeGo.transform, _hudFont, 10, TextAnchor.MiddleCenter,
                new Color(0.92f, 0.95f, 1.0f), new Vector2(7f, 0f), new Vector2(144f, 18f));
            _hudConquestBadgeText.fontStyle = FontStyle.Bold;

            // 2. Top-Right Quick Orbit Return Button
            var orbitBtnGo = CreateObsidianButton("BtnReturnOrbit", canvasGo.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -24f), new Vector2(228f, 44f),
                IconLaunchShipPath, Tr("hud.orbit_shortcut"), _accentColor, ExitToOrbit, out _hudOrbitBtnText);
            orbitBtnGo.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);

            // 3. Top-Center Guardian Boss Bar (visible while boss alive and engaged/nearby)
            _hudBossBarRoot = CreateObsidianPanel("BossHudBar", canvasGo.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(460f, 74f),
                new Color(0.045f, 0.03f, 0.045f, 0.92f), new Color(0.96f, 0.28f, 0.24f));
            _hudBossBarRoot.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _hudBossNameText = CreateUiText("BossName", _hudBossBarRoot.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.88f, 0.78f), new Vector2(0f, 17f), new Vector2(430f, 22f));
            _hudBossNameText.fontStyle = FontStyle.Bold;
            _hudBossHpFill = CreateHudBarCentered("BossHpBar", _hudBossBarRoot.transform, new Vector2(0f, -6f), new Vector2(420f, 16f),
                new Color(0.18f, 0.06f, 0.08f, 0.96f), new Color(0.95f, 0.22f, 0.26f, 1f), out _hudBossHpText);
            _hudBossWarnText = CreateUiText("BossWarn", _hudBossBarRoot.transform, _hudFont, 11, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.68f, 0.24f), new Vector2(0f, -26f), new Vector2(430f, 16f));
            _hudBossWarnText.fontStyle = FontStyle.Bold;
            _hudBossBarRoot.SetActive(false);

            // 4. Floating Toast Pill
            _hudToastRoot = CreateObsidianPanel("FrontierToast", canvasGo.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(680f, 42f),
                new Color(0.035f, 0.05f, 0.09f, 0.94f), _accentColor);
            _hudToastRoot.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _hudToastText = CreateUiText("ToastText", _hudToastRoot.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(0.98f, 0.96f, 0.86f), Vector2.zero, new Vector2(648f, 34f));
            _hudToastText.fontStyle = FontStyle.Bold;
            _hudToastRoot.SetActive(false);

            // 5. Bottom-Center Contextual [F] Prompt Pill
            _hudPromptRoot = CreateObsidianPanel("InteractPromptPill", canvasGo.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(460f, 48f),
                new Color(0.03f, 0.045f, 0.08f, 0.94f), _accentColor);
            _hudPromptRoot.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            _hudPromptIcon = CreatePngIcon("PromptIcon", _hudPromptRoot.transform, IconAltarPath, new Vector2(28f, 0f), new Vector2(22f, 22f), _accentColor).GetComponent<Image>();
            _hudPromptText = CreateUiText("PromptText", _hudPromptRoot.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(0.96f, 0.98f, 1.0f), new Vector2(14f, 0f), new Vector2(390f, 34f));
            _hudPromptText.fontStyle = FontStyle.Bold;
            _hudPromptRoot.SetActive(false);

            // Subtle compact controls strip along bottom edge
            var hintPill = CreateObsidianPanel("ControlsHint", canvasGo.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(660f, 32f),
                new Color(0.025f, 0.035f, 0.065f, 0.78f), new Color(0.24f, 0.34f, 0.48f));
            hintPill.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            _hudControlsHintText = CreateUiText("HintText", hintPill.transform, _hudFont, 12, TextAnchor.MiddleCenter,
                new Color(0.76f, 0.84f, 0.94f), Vector2.zero, new Vector2(636f, 24f));

            // 6. Sleek Obsidian Survey & Lore Modal
            BuildLoreModal(canvasGo.transform);
        }

        private void BuildLoreModal(Transform canvasTr)
        {
            _loreModalRoot = new GameObject("SurveyLoreModalBackdrop", typeof(RectTransform));
            _loreModalRoot.transform.SetParent(canvasTr, false);
            var brt = _loreModalRoot.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;

            // Sibling dismiss layer so clicks inside SurveyLoreCard never bubble up to close the modal.
            var backdropDismiss = new GameObject("BackdropDismiss", typeof(RectTransform), typeof(Image), typeof(Button));
            backdropDismiss.transform.SetParent(_loreModalRoot.transform, false);
            var bdrt = backdropDismiss.GetComponent<RectTransform>();
            bdrt.anchorMin = Vector2.zero; bdrt.anchorMax = Vector2.one;
            bdrt.offsetMin = Vector2.zero; bdrt.offsetMax = Vector2.zero;
            backdropDismiss.GetComponent<Image>().color = new Color(0.01f, 0.015f, 0.03f, 0.72f);
            var backdropBtn = backdropDismiss.GetComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(CloseSurveyModal);

            var card = CreateObsidianPanel("SurveyLoreCard", _loreModalRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 410f),
                new Color(0.03f, 0.042f, 0.075f, 0.97f), _accentColor);

            var crest = CreateTopLeftIcon("AltarCrest", card.transform, IconStarPath, new Vector2(38f, -40f), new Vector2(28f, 28f), _accentColor);
            crest.gameObject.name = "AltarCrestIcon";

            _loreModalHeading = CreateTopLeftText("Heading", card.transform, 13, FontStyle.Bold, _accentColor, new Vector2(62f, -24f), new Vector2(490f, 22f));
            _loreModalPlanetName = CreateTopLeftText("PlanetName", card.transform, 26, FontStyle.Bold, new Color(0.97f, 0.98f, 1.0f), new Vector2(62f, -46f), new Vector2(490f, 34f));

            var closeX = new GameObject("BtnCloseIcon", typeof(RectTransform), typeof(Image), typeof(Button));
            closeX.transform.SetParent(card.transform, false);
            var cxRt = closeX.GetComponent<RectTransform>();
            cxRt.anchorMin = new Vector2(1f, 1f); cxRt.anchorMax = new Vector2(1f, 1f);
            cxRt.pivot = new Vector2(1f, 1f);
            cxRt.anchoredPosition = new Vector2(-18f, -18f);
            cxRt.sizeDelta = new Vector2(34f, 34f);
            var cxImg = closeX.GetComponent<Image>();
            Color cxNormalBg = new Color(0.10f, 0.14f, 0.22f, 0.95f);
            Color cxHoverBg = Color.Lerp(cxNormalBg, _accentColor, 0.28f);
            cxHoverBg.a = 0.98f;
            cxImg.color = cxNormalBg;
            var cxOl = closeX.AddComponent<Outline>();
            Color cxNormalBorder = new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.48f);
            Color cxHoverBorder = new Color(_accentColor.r, _accentColor.g, _accentColor.b, 1.0f);
            cxOl.effectColor = cxNormalBorder;
            cxOl.effectDistance = new Vector2(1.0f, -1.0f);
            var cxBtn = closeX.GetComponent<Button>();
            cxBtn.onClick.AddListener(CloseSurveyModal);
            AttachButtonHoverAccent(closeX, cxBtn, cxImg, cxOl, cxNormalBg, cxHoverBg, cxNormalBorder, cxHoverBorder);
            var cxIcon = CreatePngIcon("ClosePng", closeX.transform, IconClosePath, Vector2.zero, new Vector2(18f, 18f), Color.white);
            cxIcon.anchorMin = new Vector2(0.5f, 0.5f); cxIcon.anchorMax = new Vector2(0.5f, 0.5f);

            _loreModalMeta = CreateTopLeftText("MetaRow", card.transform, 13, FontStyle.Bold, new Color(0.76f, 0.86f, 0.96f), new Vector2(28f, -94f), new Vector2(584f, 22f));

            _loreModalBody = CreateTopLeftText("LoreBody", card.transform, 16, FontStyle.Normal, new Color(0.90f, 0.93f, 0.98f), new Vector2(28f, -132f), new Vector2(584f, 148f), bestFit: false);
            _loreModalBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _loreModalBody.verticalOverflow = VerticalWrapMode.Overflow;
            _loreModalBody.lineSpacing = 1.24f;

            var rewardBox = CreateObsidianPanel("RewardBox", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(584f, 52f),
                new Color(0.05f, 0.08f, 0.12f, 0.95f), new Color(0.24f, 0.88f, 0.62f));
            rewardBox.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            CreatePngIcon("RewardIcon", rewardBox.transform, IconCheckPath, new Vector2(26f, 0f), new Vector2(20f, 20f), new Color(0.24f, 0.94f, 0.64f));
            _loreModalReward = CreateUiText("RewardText", rewardBox.transform, _hudFont, 14, TextAnchor.MiddleLeft,
                new Color(0.84f, 1.0f, 0.92f), new Vector2(22f, 0f), new Vector2(520f, 36f));
            _loreModalReward.fontStyle = FontStyle.Bold;

            var closeBtn = CreateObsidianButton("BtnCloseSurveyModal", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(220f, 44f),
                IconClosePath, Tr("altar.close_btn"), _accentColor, CloseSurveyModal, out _loreModalCloseText);
            closeBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);

            _loreModalRoot.SetActive(false);
        }

        private void PopulateLoreModal()
        {
            if (CurrentSpec == null) return;
            GameLanguage lang = ActiveLang;
            string biome = FrontierPlanetSurfaceCatalog.GetLocalizedBiomeLabel(CurrentSpec.Biome, lang);
            string faction = Tr("faction." + CurrentSpec.FactionId.ToString());
            string hazard = Tr("hazard." + CurrentSpec.HazardKind);

            _loreModalHeading.text = Tr("altar.modal_title").ToUpperInvariant();
            _loreModalPlanetName.text = CurrentSpec.GetLocalizedTitle(lang);
            _loreModalMeta.text = $"{biome}  ·  {faction}  ·  {string.Format(Tr("hud.danger_label"), CurrentSpec.DangerTier)}  ·  {hazard}";
            _loreModalBody.text = CurrentSpec.GetLocalizedLore(lang);
            _loreModalReward.text = _lastSurveyWasNewClaim
                ? string.Format(Tr("altar.reward_claimed"), _lastSurveyXp, _lastSurveyMinerals)
                : Tr("altar.already_surveyed");
            _loreModalCloseText.text = Tr("altar.close_btn");
        }

        private void RefreshHud(float dt)
        {
            if (_hudCanvas == null || CurrentSpec == null) return;
            GameLanguage lang = ActiveLang;
            if (lang != _lastLang)
            {
                _lastLang = lang;
                if (_loreModalOpen) PopulateLoreModal();
            }

            string biomeLabel = FrontierPlanetSurfaceCatalog.GetLocalizedBiomeLabel(CurrentSpec.Biome, lang);
            _hudBiomeText.text = string.Format(Tr("hud.biome_label"), biomeLabel).ToUpperInvariant();
            _hudPlanetTitleText.text = CurrentSpec.GetLocalizedTitle(lang);
            _hudDangerText.text = string.Format(Tr("hud.danger_label"), CurrentSpec.DangerTier);
            _hudLevelText.text = string.Format(Tr("hud.min_level_label"), CurrentSpec.MinLevel);
            _hudHazardText.text = string.Format(Tr("hud.hazard_label"), Tr("hazard." + CurrentSpec.HazardKind));

            _hudSurveyText.text = IsSurveyed ? Tr("hud.surveyed") : Tr("hud.unsurveyed");
            _hudSurveyText.color = IsSurveyed ? new Color(0.32f, 0.96f, 0.66f) : new Color(0.86f, 0.90f, 0.98f);
            if (_hudSurveyIcon != null)
            {
                Sprite sp = LoadCachedSprite(IsSurveyed ? IconCheckPath : IconAltarPath);
                if (sp != null) _hudSurveyIcon.sprite = sp;
                _hudSurveyIcon.color = IsSurveyed ? new Color(0.32f, 0.96f, 0.66f) : _accentColor;
            }

            _hudGuardianStatusText.text = IsGuardianDefeated ? Tr("hud.guardian_defeated") : Tr("hud.guardian_alive");
            _hudGuardianStatusText.color = IsGuardianDefeated ? new Color(0.32f, 0.96f, 0.66f) : new Color(1.0f, 0.66f, 0.56f);
            if (_hudGuardianStatusIcon != null)
            {
                Sprite sp = LoadCachedSprite(IsGuardianDefeated ? IconCheckPath : IconWarningPath);
                if (sp != null) _hudGuardianStatusIcon.sprite = sp;
                _hudGuardianStatusIcon.color = IsGuardianDefeated ? new Color(0.32f, 0.96f, 0.66f) : new Color(1.0f, 0.42f, 0.32f);
            }

            _hudOrbitBtnText.text = Tr("hud.orbit_shortcut");
            _hudControlsHintText.text = Tr("hud.controls_hint");
            RefreshConquestStatusBadge(lang);

            float heroFrac = HeroMaxHp > 0 ? Mathf.Clamp01(HeroHp / (float)HeroMaxHp) : 0f;
            _hudHeroHpFill.fillAmount = heroFrac;
            _hudHeroHpText.text = string.Format(Tr("boss.hp_label"), HeroHp, HeroMaxHp);

            bool showBossBar = false;
            if (!IsGuardianDefeated && !_loreModalOpen && !UIInputBlocker.IsModalOpen
                && _guardianGo != null && _guardianGo.activeInHierarchy && _heroGo != null)
            {
                float distToGuardian = Vector3.Distance(_heroGo.transform.position, _guardianGo.transform.position);
                if (distToGuardian <= 28f)
                {
                    Transform guardianParent = _guardianGo.transform.parent;
                    Vector3 bossLocal = guardianParent != null
                        ? guardianParent.InverseTransformPoint(_guardianGo.transform.position)
                        : _guardianGo.transform.position;
                    Vector3 heroLocal = guardianParent != null
                        ? guardianParent.InverseTransformPoint(_heroGo.transform.position)
                        : _heroGo.transform.position;
                    float distXZ = Vector2.Distance(new Vector2(heroLocal.x, heroLocal.z), new Vector2(bossLocal.x, bossLocal.z));
                    float distFromHome = Vector2.Distance(new Vector2(bossLocal.x, bossLocal.z), GuardianLocalXZ);

                    bool guardianDamaged = GuardianMaxHp > 0 && GuardianHp < GuardianMaxHp;
                    bool guardianTargeted = _nearestInteractable != null && _nearestInteractable.Kind == FrontierInteractKind.Guardian;
                    bool guardianEngaged = _guardianTelegraphTimer > 0f
                        || _guardianHitFlashTimer > 0f
                        || (_clock - _lastCombatClock) <= OutOfCombatRegenDelaySec;
                    bool guardianAggroed = distXZ <= GuardianAggroRadiusMeters && distFromHome <= GuardianLeashRadiusMeters;

                    showBossBar = guardianDamaged || guardianTargeted || guardianEngaged || guardianAggroed;
                }
            }
            if (_hudBossBarRoot != null)
                _hudBossBarRoot.SetActive(showBossBar);
            if (showBossBar)
            {
                float bFrac = GuardianMaxHp > 0 ? Mathf.Clamp01(GuardianHp / (float)GuardianMaxHp) : 0f;
                _hudBossNameText.text = CurrentSpec.GetLocalizedBossTitle(lang);
                _hudBossHpFill.fillAmount = bFrac;
                _hudBossHpText.text = string.Format(Tr("boss.hp_label"), GuardianHp, GuardianMaxHp);
                _hudBossWarnText.text = _guardianTelegraphTimer > 0f ? Tr("boss.telegraph_warning") : string.Empty;

                if (_guardianWorldHpFill != null) _guardianWorldHpFill.fillAmount = bFrac;
                if (_guardianWorldNameText != null) _guardianWorldNameText.text = CurrentSpec.GetLocalizedBossTitle(lang);
            }
        }

        private void RefreshConquestStatusBadge(GameLanguage lang)
        {
            if (_hudConquestBadgeText == null || _hudConquestBadgeBg == null || CurrentSpec == null)
                return;

            int state;
            if (!CurrentSpec.ConquestAvailable)
            {
                state = 0;
            }
            else if (_session != null && _session.PlanetConquest != null)
            {
                if (_session.PlanetConquest.IsPlanetConquered(CurrentSpec.PlanetId))
                    state = 1;
                else if (_session.PlanetConquest.IsPlanetUnderSiege(CurrentSpec.PlanetId))
                    state = 2;
                else
                    state = 3;
            }
            else
            {
                state = 3;
            }

            if (state == _lastConquestBadgeState && lang == _lastConquestBadgeLang)
                return;
            _lastConquestBadgeState = state;
            _lastConquestBadgeLang = lang;

            string label;
            string iconPath;
            Color accent;
            Color bg;
            switch (state)
            {
                case 0:
                    label = ConquestLocalization.Get(lang, "base_build.card.unavailable", "INDISPONÍVEL", "UNAVAILABLE");
                    iconPath = IconClosePath;
                    accent = new Color(0.64f, 0.70f, 0.80f);
                    bg = new Color(0.08f, 0.09f, 0.13f, 0.90f);
                    break;
                case 1:
                    label = ConquestLocalization.Get(lang, "modal.conquered", "CONQUISTADO", "CONQUERED");
                    iconPath = IconCheckPath;
                    accent = new Color(0.30f, 0.94f, 0.64f);
                    bg = new Color(0.04f, 0.12f, 0.09f, 0.92f);
                    break;
                case 2:
                    label = ConquestLocalization.Get(lang, "modal.under_siege", "Sob Cerco", "Under Siege").ToUpperInvariant();
                    iconPath = IconWarningPath;
                    accent = new Color(1.0f, 0.36f, 0.28f);
                    bg = new Color(0.14f, 0.04f, 0.05f, 0.92f);
                    break;
                default:
                    label = ConquestLocalization.Get(lang, "modal.ground_battle", "Batalha Terrestre", "Ground Battle").ToUpperInvariant();
                    iconPath = IconConquestGatePath;
                    accent = Color.Lerp(_accentColor, new Color(0.95f, 0.78f, 0.36f), 0.45f);
                    bg = new Color(0.05f, 0.08f, 0.13f, 0.92f);
                    break;
            }

            _hudConquestBadgeText.text = label;
            _hudConquestBadgeText.color = Color.Lerp(accent, Color.white, 0.22f);
            _hudConquestBadgeBg.color = bg;
            if (_hudConquestBadgeOutline != null)
                _hudConquestBadgeOutline.effectColor = new Color(accent.r, accent.g, accent.b, 0.68f);
            if (_hudConquestBadgeIcon != null)
            {
                Sprite sp = LoadCachedSprite(iconPath);
                if (sp != null) _hudConquestBadgeIcon.sprite = sp;
                _hudConquestBadgeIcon.enabled = sp != null;
                _hudConquestBadgeIcon.color = accent;
            }
        }

        private void ShowPrompt(string text, string iconResourcePath)
        {
            if (_hudPromptRoot == null) return;
            _hudPromptRoot.SetActive(true);
            _hudPromptText.text = text;
            if (_hudPromptIcon != null)
            {
                Sprite sp = LoadCachedSprite(iconResourcePath);
                if (sp != null) _hudPromptIcon.sprite = sp;
                _hudPromptIcon.enabled = sp != null;
            }
        }

        private void ShowToast(string message, float duration)
        {
            if (_hudToastRoot == null || string.IsNullOrEmpty(message)) return;
            _hudToastText.text = message;
            _hudToastRoot.SetActive(true);
            _toastTimer = Mathf.Max(0.8f, duration);
        }

        private void TickToast(float dt)
        {
            if (_toastTimer <= 0f) return;
            _toastTimer -= dt;
            if (_toastTimer <= 0f && _hudToastRoot != null)
                _hudToastRoot.SetActive(false);
        }

        private static bool IsPointerOverHud()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        // =========================================================================
        // uGUI FACTORY HELPERS
        // =========================================================================
        private GameObject CreateObsidianPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bgColor, Color borderColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin.x, anchorMax.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bgColor;

            // Subtle hairline border via Outline + top accent strip
            var ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(borderColor.r, borderColor.g, borderColor.b, 0.58f);
            ol.effectDistance = new Vector2(1.2f, -1.2f);

            var accentBar = new GameObject("TopAccent", typeof(RectTransform), typeof(Image));
            accentBar.transform.SetParent(go.transform, false);
            var art = accentBar.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0f, 1f); art.anchorMax = new Vector2(1f, 1f);
            art.pivot = new Vector2(0.5f, 1f);
            art.anchoredPosition = Vector2.zero;
            art.sizeDelta = new Vector2(0f, 2f);
            var aImg = accentBar.GetComponent<Image>();
            aImg.color = new Color(borderColor.r, borderColor.g, borderColor.b, 0.90f);
            aImg.raycastTarget = false;
            return go;
        }

        private sealed class ObsidianButtonHoverAccent : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public Image Background;
            public Outline Border;
            public Color NormalBg;
            public Color HoverBg;
            public Color NormalBorder;
            public Color HoverBorder;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (Background != null) Background.color = HoverBg;
                if (Border != null) Border.effectColor = HoverBorder;
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (Background != null) Background.color = NormalBg;
                if (Border != null) Border.effectColor = NormalBorder;
            }

            private void OnDisable()
            {
                if (Background != null) Background.color = NormalBg;
                if (Border != null) Border.effectColor = NormalBorder;
            }
        }

        private static void AttachButtonHoverAccent(
            GameObject go,
            Button btn,
            Image bg,
            Outline border,
            Color normalBg,
            Color hoverBg,
            Color normalBorder,
            Color hoverBorder)
        {
            if (btn != null)
                btn.transition = Selectable.Transition.None;
            var hover = go.AddComponent<ObsidianButtonHoverAccent>();
            hover.Background = bg;
            hover.Border = border;
            hover.NormalBg = normalBg;
            hover.HoverBg = hoverBg;
            hover.NormalBorder = normalBorder;
            hover.HoverBorder = hoverBorder;
        }

        private GameObject CreateObsidianButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size,
            string iconPath, string label, Color accent, Action onClick, out Text labelOut)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var bg = go.GetComponent<Image>();
            Color normalBg = new Color(0.05f, 0.08f, 0.14f, 0.94f);
            Color hoverBg = Color.Lerp(normalBg, accent, 0.22f);
            hoverBg.a = 0.98f;
            bg.color = normalBg;
            var ol = go.AddComponent<Outline>();
            Color normalBorder = new Color(accent.r, accent.g, accent.b, 0.72f);
            Color hoverBorder = new Color(accent.r, accent.g, accent.b, 1.0f);
            ol.effectColor = normalBorder;
            ol.effectDistance = new Vector2(1.2f, -1.2f);
            var btn = go.GetComponent<Button>();
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            AttachButtonHoverAccent(go, btn, bg, ol, normalBg, hoverBg, normalBorder, hoverBorder);

            CreatePngIcon("BtnIcon", go.transform, iconPath, new Vector2(22f, 0f), new Vector2(18f, 18f), accent);
            labelOut = CreateUiText("BtnLabel", go.transform, _hudFont, 13, TextAnchor.MiddleCenter,
                new Color(0.95f, 0.97f, 1.0f), new Vector2(12f, 0f), new Vector2(size.x - 42f, size.y - 6f));
            labelOut.fontStyle = FontStyle.Bold;
            labelOut.text = label;
            return go;
        }

        private RectTransform CreatePngIcon(string name, Transform parent, string resourcePath, Vector2 posFromLeftCenter, Vector2 size, Color tint)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.anchoredPosition = posFromLeftCenter;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            Sprite sp = LoadCachedSprite(resourcePath);
            img.sprite = sp;
            img.enabled = sp != null;
            img.color = tint;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return rt;
        }

        private Image CreateTopLeftIcon(string name, Transform parent, string resourcePath, Vector2 pos, Vector2 size, Color tint)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            Sprite sp = LoadCachedSprite(resourcePath);
            img.sprite = sp;
            img.enabled = sp != null;
            img.color = tint;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private Text CreateTopLeftText(string name, Transform parent, int fontSize, FontStyle style, Color color, Vector2 pos, Vector2 size, bool bestFit = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = _hudFont;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = TextAnchor.MiddleLeft;
            t.color = color;
            t.resizeTextForBestFit = bestFit;
            t.resizeTextMinSize = Mathf.Min(10, fontSize);
            t.resizeTextMaxSize = fontSize;
            t.raycastTarget = false;
            return t;
        }

        private static Text CreateUiText(string name, Transform parent, Font font, int fontSize, TextAnchor align, Color color, Vector2 pos, Vector2 size, bool bestFit = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.resizeTextForBestFit = bestFit;
            t.resizeTextMinSize = Mathf.Min(10, fontSize);
            t.resizeTextMaxSize = fontSize;
            t.raycastTarget = false;
            return t;
        }

        private Image CreateHudBar(string name, Transform parent, Vector2 topLeftPos, Vector2 size, Color bgCol, Color fillCol, out Text valueText)
        {
            var bg = new GameObject(name, typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(parent, false);
            var rt = bg.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;
            bg.GetComponent<Image>().color = bgCol;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(bg.transform, false);
            var frt = fill.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            var img = fill.GetComponent<Image>();
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.color = fillCol;
            img.raycastTarget = false;

            valueText = CreateUiText("Value", bg.transform, _hudFont, 11, TextAnchor.MiddleCenter, Color.white, Vector2.zero, size);
            valueText.fontStyle = FontStyle.Bold;
            return img;
        }

        private Image CreateHudBarCentered(string name, Transform parent, Vector2 pos, Vector2 size, Color bgCol, Color fillCol, out Text valueText)
        {
            var bg = new GameObject(name, typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(parent, false);
            var rt = bg.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            bg.GetComponent<Image>().color = bgCol;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(bg.transform, false);
            var frt = fill.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            var img = fill.GetComponent<Image>();
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.color = fillCol;
            img.raycastTarget = false;

            valueText = CreateUiText("Value", bg.transform, _hudFont, 11, TextAnchor.MiddleCenter, Color.white, Vector2.zero, size);
            valueText.fontStyle = FontStyle.Bold;
            return img;
        }

        private Sprite LoadCachedSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            int id = Unity67IdCompat.LegacyInstanceId(tex);
            if (_runtimeSprites.TryGetValue(id, out Sprite cached) && cached != null)
                return cached;
            var sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontSave;
            _runtimeSprites[id] = sp;
            return sp;
        }

        // =========================================================================
        // PROCEDURAL MESH, TEXTURE & MATERIAL HELPERS (ZERO CreatePrimitive)
        // =========================================================================
        private GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat, bool castShadows, bool receiveShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = receiveShadows;
            return go;
        }

        private Material CreateLitMaterial(
            string name,
            Color baseColor,
            float metallic,
            float smoothness,
            Color? emission = null,
            Texture2D albedo = null,
            Texture2D normal = null,
            float normalScale = 1.0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Standard")
                         ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            SetLitColor(mat, baseColor, emission);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                mat.mainTexture = albedo;
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", normalScale);
            }
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private static void SetLitColor(Material mat, Color baseColor, Color? emission)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            mat.color = baseColor;
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
        }

        private Material CreateTransparentMaterial(string name, Color color, bool additive, Texture2D tex = null)
        {
            Shader shader = additive
                ? (Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"))
                : (Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            SetTransparentColor(mat, color);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            mat.renderQueue = additive ? 3100 : 3000;
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private static void SetTransparentColor(Material mat, Color c)
        {
            if (mat == null) return;
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            mat.color = c;
        }

        private void SanitizeMaterials(GameObject inst, Color fallbackTint)
        {
            if (inst == null) return;
            Material fallback = CreateLitMaterial("Mat_SanitizedFallback", fallbackTint, 0.25f, 0.50f, fallbackTint * 0.2f);
            foreach (Renderer ren in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (ren == null) continue;
                Material[] mats = ren.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    ren.sharedMaterial = fallback;
                    continue;
                }
                bool dirty = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || InteractableVisualGuard.IsErrorShader(mats[i].shader))
                    {
                        mats[i] = fallback;
                        dirty = true;
                    }
                }
                if (dirty) ren.sharedMaterials = mats;
            }
            try
            {
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, "Frontier_" + CurrentSpec.PlanetId);
            }
            catch
            {
                // Ignore upgrader failures on procedural fallback meshes.
            }
        }

        private static void FitModelUniformHeight(GameObject inst, float targetHeight, bool groundAtParentY, float maxHorizExtent = 0f)
        {
            if (inst == null || targetHeight <= 0.05f) return;
            Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float h = Mathf.Max(0.05f, combined.size.y);
            float scale = Mathf.Clamp(targetHeight / h, 0.02f, 80f);
            float horiz = Mathf.Max(combined.size.x, combined.size.z);
            if (maxHorizExtent > 0.2f && horiz * scale > maxHorizExtent)
                scale = maxHorizExtent / Mathf.Max(0.05f, horiz);
            inst.transform.localScale *= scale;

            if (groundAtParentY)
            {
                combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    combined.Encapsulate(renderers[i].bounds);
                float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
                Vector3 p = inst.transform.position;
                p.y += parentY - combined.min.y;
                inst.transform.position = p;
            }
        }

        private static void StripAllColliders(GameObject root)
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                DestroySafe(c);
        }

        private static void DisableShadows(GameObject root)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private Mesh BuildTaperedPrismMesh(string name, int sides, float bottomRadius, float topRadius, float height)
        {
            sides = Mathf.Max(3, sides);
            var verts = new List<Vector3>(sides * 4 + 2);
            var tris = new List<int>(sides * 12);
            var uvs = new List<Vector2>(sides * 4 + 2);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius);
                int idx = verts.Count;
                verts.Add(b0); verts.Add(b1); verts.Add(t0); verts.Add(t1);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
            }

            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                int v0 = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius));
                verts.Add(new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius));
                uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));
                tris.Add(topCenter); tris.Add(v0 + 1); tris.Add(v0);
            }

            int botCenter = verts.Count;
            verts.Add(Vector3.zero);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                int v0 = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius));
                verts.Add(new Vector3(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius));
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                tris.Add(botCenter); tris.Add(v0); tris.Add(v0 + 1);
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Mesh BuildDiamondCrystalMesh(string name, float radius, float height)
        {
            float half = height * 0.5f;
            const int sides = 6;
            var verts = new List<Vector3>(sides * 6);
            var tris = new List<int>(sides * 6);
            Vector3 top = new Vector3(0f, half, 0f);
            Vector3 bot = new Vector3(0f, -half, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 m0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 m1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                int idx = verts.Count;
                verts.Add(top); verts.Add(m1); verts.Add(m0);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                idx = verts.Count;
                verts.Add(bot); verts.Add(m0); verts.Add(m1);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Mesh BuildBoxMesh(string name, float w, float h, float d)
        {
            float hx = w * 0.5f, hy = h * 0.5f, hz = d * 0.5f;
            var verts = new[]
            {
                new Vector3(-hx,-hy, hz), new Vector3( hx,-hy, hz), new Vector3( hx, hy, hz), new Vector3(-hx, hy, hz),
                new Vector3( hx,-hy,-hz), new Vector3(-hx,-hy,-hz), new Vector3(-hx, hy,-hz), new Vector3( hx, hy,-hz),
                new Vector3(-hx, hy, hz), new Vector3( hx, hy, hz), new Vector3( hx, hy,-hz), new Vector3(-hx, hy,-hz),
                new Vector3(-hx,-hy,-hz), new Vector3( hx,-hy,-hz), new Vector3( hx,-hy, hz), new Vector3(-hx,-hy, hz),
                new Vector3( hx,-hy, hz), new Vector3( hx,-hy,-hz), new Vector3( hx, hy,-hz), new Vector3( hx, hy, hz),
                new Vector3(-hx,-hy,-hz), new Vector3(-hx,-hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, hy,-hz)
            };
            var tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int vi = f * 4, ti = f * 6;
                tris[ti] = vi; tris[ti + 1] = vi + 2; tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 2;
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Mesh BuildHorizontalQuadMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f,  0.5f)
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Mesh BuildFlatDiscMesh(string name, float radius, int segs)
        {
            var verts = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                uvs[i + 1] = new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f);
                int next = (i + 1) % segs + 1;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next;
                tris[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Mesh BuildRingRibbonMesh(string name, float innerR, float outerR, int segs)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 12];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float a = t * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                uvs[i * 2] = new Vector2(t, 0f);
                uvs[i * 2 + 1] = new Vector2(t, 1f);
            }
            for (int i = 0; i < segs; i++)
            {
                int i0 = i * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3, ti = i * 12;
                tris[ti] = i0; tris[ti + 1] = i2; tris[ti + 2] = i1;
                tris[ti + 3] = i1; tris[ti + 4] = i2; tris[ti + 5] = i3;
                tris[ti + 6] = i0; tris[ti + 7] = i1; tris[ti + 8] = i2;
                tris[ti + 9] = i1; tris[ti + 10] = i3; tris[ti + 11] = i2;
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Mesh BuildCrescentArcMesh(string name, float innerR, float outerR, float sweepDeg, int segs)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 12];
            float startRad = -sweepDeg * 0.5f * Mathf.Deg2Rad;
            float endRad = sweepDeg * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float a = Mathf.Lerp(startRad, endRad, t);
                float c = Mathf.Sin(a), s = Mathf.Cos(a);
                float thickness = Mathf.Sin(t * Mathf.PI);
                float rOut = Mathf.Lerp(innerR + 0.15f, outerR, thickness);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * rOut, 0f, s * rOut);
                uvs[i * 2] = new Vector2(t, 0.15f);
                uvs[i * 2 + 1] = new Vector2(t, 0.85f);
            }
            for (int i = 0; i < segs; i++)
            {
                int i0 = i * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3, ti = i * 12;
                tris[ti] = i0; tris[ti + 1] = i1; tris[ti + 2] = i2;
                tris[ti + 3] = i1; tris[ti + 4] = i3; tris[ti + 5] = i2;
                tris[ti + 6] = i0; tris[ti + 7] = i2; tris[ti + 8] = i1;
                tris[ti + 9] = i1; tris[ti + 10] = i2; tris[ti + 11] = i3;
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Mesh BuildGradientSphereMesh(string name, float radius, int lonSegs, int latSegs, Color top, Color mid, Color bottom, bool invertNormals)
        {
            int cols = lonSegs + 1;
            int rows = latSegs + 1;
            var verts = new Vector3[cols * rows];
            var colors = new Color[cols * rows];
            var tris = new List<int>(lonSegs * latSegs * 6);

            for (int y = 0; y < rows; y++)
            {
                float v = y / (float)latSegs;
                float phi = v * Mathf.PI;
                float cy = Mathf.Cos(phi);
                float sinPhi = Mathf.Sin(phi);
                Color col = cy >= 0f ? Color.Lerp(mid, top, Mathf.Pow(cy, 0.72f)) : Color.Lerp(mid, bottom, Mathf.Pow(-cy, 0.72f));
                for (int x = 0; x < cols; x++)
                {
                    float theta = (x / (float)lonSegs) * Mathf.PI * 2f;
                    int idx = y * cols + x;
                    verts[idx] = new Vector3(Mathf.Cos(theta) * sinPhi, cy, Mathf.Sin(theta) * sinPhi) * radius;
                    colors[idx] = col;
                }
            }

            for (int y = 0; y < latSegs; y++)
            {
                for (int x = 0; x < lonSegs; x++)
                {
                    int i0 = y * cols + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + cols;
                    int i3 = i2 + 1;
                    if (invertNormals)
                    {
                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
                    else
                    {
                        tris.Add(i0); tris.Add(i1); tris.Add(i2);
                        tris.Add(i1); tris.Add(i3); tris.Add(i2);
                    }
                }
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Texture2D BakeRadialRingTexture(string name, int size, float rimStart, float rimAlpha, float fillAlpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color32[size * size];
            float invHalf = 2f / size;
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * invHalf - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * invHalf - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = 0f;
                    if (r <= 1.0f)
                    {
                        float fade = Mathf.Clamp01((1.0f - r) / 0.05f);
                        if (r >= rimStart)
                        {
                            float t = Mathf.Clamp01((r - rimStart) / Mathf.Max(0.01f, 0.95f - rimStart));
                            a = Mathf.Lerp(fillAlpha, rimAlpha, t) * fade;
                        }
                        else
                        {
                            a = fillAlpha * Mathf.Lerp(0.25f, 1.0f, r / Mathf.Max(0.01f, rimStart));
                        }
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _runtimeTextures.Add(tex);
            return tex;
        }

        private Texture2D BakeSoftGlowTexture(string name, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color32[size * size];
            float invHalf = 2f / size;
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * invHalf - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * invHalf - 1f;
                    float r = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                    float a = Mathf.Pow(1f - r, 2.1f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _runtimeTextures.Add(tex);
            return tex;
        }

        // =========================================================================
        // MATH, AUDIO & LIFECYCLE CLEANUP
        // =========================================================================
        private static float ComputeDeterministicSeed(string id)
        {
            if (string.IsNullOrEmpty(id)) return 1.7f;
            int hash = 17;
            for (int i = 0; i < id.Length; i++)
                hash = unchecked(hash * 31 + id[i]);
            return (Mathf.Abs(hash % 997) * 0.137f) + 1.1f;
        }

        private static Color ToColor(FrontierPlanetColor3 c, Color fallback)
        {
            if (c == null) return fallback;
            return new Color(Mathf.Clamp01(c.R), Mathf.Clamp01(c.G), Mathf.Clamp01(c.B), 1f);
        }

        private static Vector2 ClampRadial(float x, float z, float maxR)
        {
            float d2 = x * x + z * z;
            if (d2 <= maxR * maxR) return new Vector2(x, z);
            float d = Mathf.Sqrt(d2);
            return new Vector2(x * (maxR / d), z * (maxR / d));
        }

        private static float DistanceToSegment(float px, float pz, Vector2 a, Vector2 b)
        {
            Vector2 p = new Vector2(px, pz);
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-5f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        private static Light CreatePointLight(Transform parent, string name, Vector3 localPos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void PlaySfxSafe(string resourcePath, GameSfxKind fallbackKind, float volume)
        {
            GameAudioManager mgr = GameAudioManager.Instance;
            if (mgr == null) return;
            if (!string.IsNullOrEmpty(resourcePath) && Resources.Load<AudioClip>(resourcePath) != null)
            {
                mgr.PlaySfxResource(resourcePath, volume);
            }
            else
            {
                mgr.PlaySfx(fallbackKind, volume);
            }
        }

        private void OnDisable()
        {
            _loreModalOpen = false;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            if (!_deferCursorReleaseForHandoff)
                GameCursorTheme.SetUiPointerRequired(CursorOwnerKey, false);
        }

        private void OnDestroy()
        {
            _loreModalOpen = false;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            if (!_deferCursorReleaseForHandoff)
                GameCursorTheme.SetUiPointerRequired(CursorOwnerKey, false);
            RestoreHostEnvironmentIfNeeded();

            if (ActiveInstance == this)
                ActiveInstance = null;

            foreach (Sprite sp in _runtimeSprites.Values)
                DestroySafe(sp);
            _runtimeSprites.Clear();

            for (int i = 0; i < _runtimeMaterials.Count; i++)
                DestroySafe(_runtimeMaterials[i]);
            _runtimeMaterials.Clear();

            for (int i = 0; i < _runtimeMeshes.Count; i++)
                DestroySafe(_runtimeMeshes[i]);
            _runtimeMeshes.Clear();

            for (int i = 0; i < _runtimeTextures.Count; i++)
                DestroySafe(_runtimeTextures[i]);
            _runtimeTextures.Clear();

            for (int i = 0; i < _activeVfx.Count; i++)
            {
                if (_activeVfx[i] == null) continue;
                DestroySafe(_activeVfx[i].Go);
                DestroySafe(_activeVfx[i].Mat);
            }
            _activeVfx.Clear();
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
