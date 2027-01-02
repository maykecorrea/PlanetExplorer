using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.SquadBattle;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.UI.PlanetaryConquest;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SecretPlanets
{
    public enum SecretPlanetInteractKind
    {
        Altar = 0,
        Guardian = 1,
        OrbitalPortal = 2,
        ConquestGate = 3
    }

    /// <summary>
    /// Componente <see cref="IWorldInteractable"/> oficial dos interagíveis 3D nas 6 cenas dedicadas de
    /// Planetas Secretos (Altar, Guardião, Portal Orbital e Portão de Conquista RTS), garantindo conformidade
    /// com <see cref="InteractableVisualGuard"/> (malha 3D real, material válido e extensão &lt; 24m).
    /// </summary>
    public sealed class SecretPlanetInteractable : MonoBehaviour, IWorldInteractable
    {
        public SecretPlanetInteractKind Kind;
        public string InteractableId = "";
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float SearchRadiusMeters = 4.6f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    /// <summary>
    /// Controlador Runtime compartilhado pelas 6 cenas dedicadas de Planetas Secretos:
    /// <list type="bullet">
    /// <item><c>Scene_Secret_SantuarioEter</c> (<c>planet_secret_aether</c> — EXTERIOR = INTERIOR, 7/7 texturas, desbloqueia <c>arconte_eter</c>)</item>
    /// <item><c>Scene_Secret_OrbeObsidiana</c> (<c>cosmos_planet_14</c> — caldeira vulcânica + Conquista RTS)</item>
    /// <item><c>Scene_Secret_NebulaDraconis</c> (<c>cosmos_planet_17</c> — cidadela dracônica lendária + Conquista RTS)</item>
    /// <item><c>Scene_Secret_TalassaGelada</c> (<c>cosmos_planet_18</c> — santuário glacial + Tempestade Criogênica + Conquista RTS)</item>
    /// <item><c>Scene_Secret_ForjaEter</c> (<c>cosmos_planet_19</c> — terraços vulcânicos-etéreos + Conquista RTS)</item>
    /// <item><c>Scene_Secret_TronoEstrelas</c> (<c>cosmos_planet_25</c> — cidadela cristalina celestial + Conquista RTS)</item>
    /// </list>
    /// Funciona diretamente ao abrir qualquer cena no Unity Editor via <see cref="DefaultPlanetId"/>.
    /// Zero emojis ou glifos-ícone Unicode proibidos em strings de UI (ícones PNG reais em <c>Resources/Textures/UI/</c>).
    /// </summary>
    internal sealed class SecretPlanetMinimapSceneSource : IKharDunMinimapSource
    {
        private const int GridSize = 80;
        private const float StepMeters = 0.5f;

        private readonly SecretPlanetSceneRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public SecretPlanetMinimapSceneSource(SecretPlanetSceneRuntimeController ctrl)
        {
            _ctrl = ctrl;
            float half = ctrl != null && ctrl.CurrentSpec != null ? ctrl.CurrentSpec.WorldHalfExtentMeters : 120f;
            float playableHalf = ctrl != null && ctrl.CurrentSpec != null ? Mathf.Max(30f, half - 12f) : 108f;
            float span = Mathf.Max(80f, half * 2f);
            float tile = span / GridSize;
            float orig = -span * 0.5f;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, tile, StepMeters,
                walkable: (gx, gy) =>
                {
                    if (ctrl == null || ctrl.CurrentSpec == null) return true;
                    float wx = orig + (gx + 0.5f) * tile;
                    float wz = orig + ((GridSize - 1) - gy + 0.5f) * tile;
                    return Mathf.Abs(wx) <= playableHalf && Mathf.Abs(wz) <= playableHalf;
                },
                elevationSteps: (gx, gy) =>
                {
                    if (ctrl == null || ctrl.CurrentSpec == null) return 0;
                    float wx = orig + (gx + 0.5f) * tile;
                    float wz = orig + ((GridSize - 1) - gy + 0.5f) * tile;
                    float fy = SecretPlanetSceneCatalog.SampleFloorY(ctrl.CurrentSpec, wx, wz);
                    return Mathf.RoundToInt(fy / StepMeters);
                },
                originX: orig,
                originZ: orig);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null && _ctrl.CurrentSpec != null
            ? _ctrl.GetLocalizedPlanetName()
            : ConquestLocalization.T("secret.planet_generic_upper", "PLANETA SECRETO", "SECRET PLANET");
        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.MainCamera != null
            ? _ctrl.MainCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 0f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectMinimapMarkers(into);
        }
    }

    public sealed class SecretPlanetSceneRuntimeController : MonoBehaviour, IKharDunMapWalkTargetSource
    {
        private const string ModalOwnerKey = "secret_planet_modal";
        private const string SecretIconsRoot = "Textures/UI/SecretPlanets/Icons/";
        private const string SecretRoot = "Textures/UI/SecretPlanets/";
        private const string StrikeIconPath = SecretIconsRoot + "icon_secret_strike";
        private const string BurstIconPath = SecretIconsRoot + "icon_secret_resonance_burst";
        private const string AegisIconPath = SecretIconsRoot + "icon_secret_aegis_guard";
        private const string ProfessionsIconPath = SecretIconsRoot + "icon_secret_professions";
        private const string PortalIconPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string AltarIconPath = SecretIconsRoot + "icon_secret_altar";
        private const string FallbackReturnIconPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string FallbackStrikeIconPath = "Textures/UI/Icons/icon_ui_warning_overload";
        private const string FallbackSpinIconPath = "Textures/UI/Icons/icon_ui_orbit_spin";
        private const string ConquestIconPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel";
        private const string CloseIconPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";
        private const string ModalFramePath = SecretRoot + "frame_secret_planet_modal";
        private const string ModalFrameFallbackPath = "Textures/UI/PlanetaryConquest/frame_conquest_modal_anu";
        private const string CardSlotFallbackPath = "Textures/UI/PlanetaryConquest/frame_conquest_card_slot";

        private const float StrikeMaxRangeMeters = 16.0f;
        private const float BurstMaxRangeMeters = 20.0f;
        private const float AltarMaxRangeMeters = 8.5f;
        private const float GuardianAggroRadiusMeters = 22.0f;
        private const float GuardianPulseHitRadiusMeters = 8.0f;
        private const float GuardianTelegraphDurationSec = 1.15f;
        private const float GuardianAttackIntervalSec = 4.2f;
        private const float AegisCooldownSec = 5.5f;
        private const float AegisBuffDurationSec = 2.2f;
        private const float ActiveCombatWindowSec = 10.0f;
        private const float DefeatRecoveryInvulnSec = 3.0f;
        private const float CryoStormIntervalSec = 14.0f;
        private const float CryoStormTelegraphSec = 2.2f;
        private const float CryoStormRadiusMeters = 5.5f;

        [Header("Configuração da Cena")]
        public string DefaultPlanetId = SecretPlanetSceneCatalog.SanctuaryPlanetId;
        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 18f;
        public float OrbitDistanceMeters = 10.6f;

        public SecretPlanetSceneSpec CurrentSpec { get; private set; }
        public Transform HeroTransform => _heroActor;
        public GameObject AltarObject => _altarGo;
        public GameObject GuardianObject => _guardianGo;
        public GameObject OrbitalPortalObject => _orbitalPortalGo;
        public GameObject ConquestGateObject => _conquestGateGo;
        public bool GuardianDefeated { get; private set; }
        public int GuardianHp { get; private set; }
        public int GuardianMaxHp { get; private set; }
        public int HeroResonance { get; private set; }
        public int HeroMaxResonance { get; private set; }
        public bool AltarClaimed { get; private set; }
        public int VisualGuardFailureCount { get; private set; }
        public bool UsedSharedAetherInteriorMaterial => _aetherInteriorTerrainMat != null;

        private GameSession _session;
        private readonly List<SecretPlanetInteractable> _interactables = new List<SecretPlanetInteractable>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private readonly List<Texture2D> _runtimeTextures = new List<Texture2D>();
        private readonly Dictionary<(int TexId, int BorderPx), Sprite> _runtimeSprites = new Dictionary<(int, int), Sprite>();
        private readonly List<Transform> _rotatingVisuals = new List<Transform>();
        private readonly List<Transform> _auroraRibbons = new List<Transform>();

        private Material _aetherInteriorTerrainMat;
        private GameObject _worldRoot;
        private GameObject _altarGo;
        private GameObject _guardianGo;
        private GameObject _guardianTelegraphRingGo;
        private Material _guardianTelegraphRingMat;
        private GameObject _guardianTelegraphFillGo;
        private Material _guardianTelegraphFillMat;
        private GameObject _guardianHitRingGo;
        private Material _guardianHitRingMat;
        private Light _guardianAuraLight;
        private ReflectionProbe _arenaProbe;
        private GameObject _cryoStormRingGo;
        private Material _cryoStormRingMat;
        private GameObject _orbitalPortalGo;
        private GameObject _conquestGateGo;
        private Light _conquestGateGlowLight;
        private SecretPlanetInteractable _conquestGateInteractable;
        private Transform _skyPlanetSpinTarget;
        private Transform _runicSealTransform;
        private Transform _ambientVfxRoot;
        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        private SecretPlanetInteractable _nearestInteractable;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private bool _modalOpen;
        private GameObject _dedicatedModalRootGo;
        private PlanetaryConquestBriefingModalView _conquestBriefingModal;
        private GameplayUiRuntime _gameplayUi;
        private KharDunHudMinimap _minimap;
        private SecretPlanetMinimapSceneSource _minimapSource;
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>();
        private int _mapWalkIndex;
        private bool _hasMapWalkTarget;
        private float _mapWalkDestX;
        private float _mapWalkDestZ;
        private float _mapWalkStuckTimer;

        private sealed class ActiveCastVfx
        {
            public GameObject Go;
            public Material Mat;
            public float Elapsed;
            public float Duration;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public float SpinDegPerSec;
            public Color BaseColor;
            public float RiseSpeedY;
        }

        // Estado de combate contra o Guardião
        private float _sceneClock;
        private float _strikeCd;
        private float _burstCd;
        private float _guardCd;
        private float _guardBuffTimer;
        private float _guardianAttackTimer = 3.8f;
        private float _guardianTelegraphTimer;
        private float _guardianHitFlashTimer;
        private float _cryoStormCooldownTimer = CryoStormIntervalSec * 0.7f;
        private float _cryoStormTelegraphTimer;
        private Vector3 _cryoStormCenter;
        private float _lastCombatTime = -999f;
        private float _recoveryInvulnTimer;
        private int _guardianAtk;
        private int _guardianLevel;
        private bool _guardianRewardsGranted;
        private bool _conquestLaunched;
        private bool _conquestVictoryShown;
        private GameLanguage _lastRenderedLang = GameLanguage.BR;
        private string _statusKey = "secret.status_guarding_fmt";
        private object[] _statusArgs = Array.Empty<object>();
        private string _statusFallbackPt = "";
        private string _statusFallbackEn = "";

        // VFX procedurais aditivos das habilidades do jogador
        private readonly List<ActiveCastVfx> _activeCastVfx = new List<ActiveCastVfx>();
        private GameObject _aegisShieldGo;
        private Material _aegisShieldDomeMat;
        private Material _aegisShieldRingMat;
        private Transform _aegisShieldRingTransform;
        private Texture2D _castRingTex;
        private Texture2D _castArcTex;
        private Mesh _castArcMesh;
        private Mesh _castPillarMesh;
        private Mesh _castDomeMesh;

        // HUD uGUI cósmico zero-emoji
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _zoneBannerText;
        private Text _zoneSubText;
        private GameObject _guardianPanelGo;
        private Image _guardianPortraitImg;
        private Text _guardianNameText;
        private Text _guardianHpText;
        private Image _guardianHpFill;
        private Text _heroResonanceText;
        private Image _heroResonanceFill;
        private Image _guardianTelegraphBarFill;
        private Text _guardianTelegraphText;
        private Text _combatStatusText;
        private Button _strikeBtn;
        private Text _strikeBtnTxt;
        private Button _burstBtn;
        private Text _burstBtnTxt;
        private Button _guardBtn;
        private Text _guardBtnTxt;
        private Button _professionsBtn;
        private Text _professionsBtnTxt;
        private Text _returnSpaceBtnTxt;
        private Button _conquestBtn;
        private Text _conquestBtnTxt;
        private Image _conquestBtnBgImg;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;

        private readonly Transform[] _heroIgnoreScratch = new Transform[1];
        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };

        private bool IsCurrentPlanetConquered()
        {
            if (_conquestVictoryShown) return true;
            return _session?.PlanetConquest != null
                && CurrentSpec != null
                && _session.PlanetConquest.IsPlanetConquered(CurrentSpec.PlanetId);
        }

        private bool IsGlacialPlanet()
        {
            if (CurrentSpec == null) return false;
            return CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.GlacialSanctum
                || CurrentSpec.Biome == PlanetBiome.Glacial
                || string.Equals(CurrentSpec.PlanetId, SecretPlanetSceneCatalog.TalassaGeladaPlanetId, StringComparison.OrdinalIgnoreCase);
        }

        private bool HasCryoStormHazard()
        {
            if (CurrentSpec == null) return false;
            return CurrentSpec.Hazard == SquadBiomeHazardKind.CryoStorm || IsGlacialPlanet();
        }

        private string ResolvePlanetSlug()
        {
            switch (CurrentSpec?.PlanetId)
            {
                case "planet_secret_aether": return "aether";
                case "cosmos_planet_14": return "obsidian";
                case "cosmos_planet_17": return "draconic";
                case "cosmos_planet_18": return "glacial";
                case "cosmos_planet_19": return "forge";
                case "cosmos_planet_25": return "throne";
                default: return string.Empty;
            }
        }

        private string GetLocalizedPlanetField(string fieldSuffix, string fallbackPt, string fallbackEn, string fallbackKey)
        {
            string slug = ResolvePlanetSlug();
            if (string.IsNullOrEmpty(slug))
                return ConquestLocalization.T(fallbackKey, fallbackPt, fallbackEn);
            return ConquestLocalization.T($"secret.planet.{slug}.{fieldSuffix}", fallbackPt, fallbackEn);
        }

        private void SetStatus(string key, string fallbackPt, string fallbackEn, params object[] args)
        {
            _statusKey = key;
            _statusFallbackPt = fallbackPt ?? string.Empty;
            _statusFallbackEn = fallbackEn ?? string.Empty;
            _statusArgs = args ?? Array.Empty<object>();
        }

        private string ResolveStatusText()
        {
            if (string.IsNullOrEmpty(_statusKey))
                return string.Empty;
            return ConquestLocalization.Format(_statusKey, _statusFallbackPt, _statusFallbackEn, _statusArgs);
        }

        internal string GetLocalizedPlanetName()
        {
            if (CurrentSpec == null)
                return ConquestLocalization.T("secret.planet_generic", "Planeta Secreto", "Secret Planet");
            return GetLocalizedPlanetField("name", CurrentSpec.DisplayNamePt, CurrentSpec.DisplayNameEn, "secret.planet_generic");
        }

        private string GetLocalizedPlanetSubtitle()
        {
            if (CurrentSpec == null) return string.Empty;
            return GetLocalizedPlanetField("subtitle", CurrentSpec.SubtitlePt, CurrentSpec.SubtitleEn, "secret.planet_generic");
        }

        private string GetLocalizedGuardianName()
        {
            if (CurrentSpec == null)
                return ConquestLocalization.T("secret.guardian", "Guardião", "Guardian");
            return GetLocalizedPlanetField("guardian", CurrentSpec.GuardianNamePt, CurrentSpec.GuardianNameEn, "secret.guardian");
        }

        private string GetLocalizedAltarTitle()
        {
            if (CurrentSpec == null)
                return ConquestLocalization.T("secret.altar_interact", "Examinar Altar", "Inspect Altar");
            return GetLocalizedPlanetField("altar_title", CurrentSpec.AltarTitlePt, CurrentSpec.AltarTitleEn, "secret.altar_interact");
        }

        private string GetLocalizedAltarDescription()
        {
            if (CurrentSpec == null) return string.Empty;
            return GetLocalizedPlanetField("altar_desc", CurrentSpec.AltarDescriptionPt, CurrentSpec.AltarDescriptionEn, "secret.altar_interact");
        }

        private string GetLocalizedRewardTitle()
        {
            if (CurrentSpec == null) return string.Empty;
            return GetLocalizedPlanetField("reward_title", CurrentSpec.RewardTitlePt, CurrentSpec.RewardTitleEn, "secret.relic_claimed");
        }

        private void BuildConquestGateLabels(bool conquered, out string pt, out string en)
        {
            string gatePt = ConquestLocalization.Get(GameLanguage.BR, "secret.conquest_gate", "Portão de Conquista", "Conquest Gate");
            string gateEn = ConquestLocalization.Get(GameLanguage.EN, "secret.conquest_gate", "Portão de Conquista", "Conquest Gate");
            if (conquered)
            {
                string conqPt = ConquestLocalization.Get(GameLanguage.BR, "modal.conquered", "CONQUISTADO", "CONQUERED");
                string conqEn = ConquestLocalization.Get(GameLanguage.EN, "modal.conquered", "CONQUISTADO", "CONQUERED");
                string remPt = ConquestLocalization.Get(GameLanguage.BR, "modal.rematch", "Revanche", "Rematch");
                string remEn = ConquestLocalization.Get(GameLanguage.EN, "modal.rematch", "Revanche", "Rematch");
                pt = $"{gatePt} [{conqPt} / {remPt}]: {CurrentSpec.DisplayNamePt}";
                en = $"{gateEn} [{conqEn} / {remEn}]: {CurrentSpec.DisplayNameEn}";
            }
            else
            {
                pt = $"{gatePt}: {CurrentSpec.DisplayNamePt}";
                en = $"{gateEn}: {CurrentSpec.DisplayNameEn}";
            }
        }

        private string GetInteractableLabel(SecretPlanetInteractable inter)
        {
            if (inter == null) return string.Empty;
            switch (inter.Kind)
            {
                case SecretPlanetInteractKind.Altar:
                    return GetLocalizedAltarTitle();
                case SecretPlanetInteractKind.Guardian:
                    return GetLocalizedGuardianName();
                case SecretPlanetInteractKind.OrbitalPortal:
                    return $"{ConquestLocalization.T("secret.orbital_portal", "Portal Orbital", "Orbital Portal")} ({ConquestLocalization.T("modal.return_star_map", "Voltar ao Mapa Estelar", "Return to Star Map")})";
                case SecretPlanetInteractKind.ConquestGate:
                {
                    string gate = ConquestLocalization.T("secret.conquest_gate", "Portão de Conquista", "Conquest Gate");
                    string planetName = GetLocalizedPlanetName();
                    if (IsCurrentPlanetConquered())
                    {
                        string conq = ConquestLocalization.T("modal.conquered", "CONQUISTADO", "CONQUERED");
                        string rem = ConquestLocalization.T("modal.rematch", "Revanche", "Rematch");
                        return ConquestLocalization.Format("secret.gate_conquered_fmt", "{0} [{1} / {2}]: {3}", "{0} [{1} / {2}]: {3}", gate, conq, rem, planetName);
                    }
                    return ConquestLocalization.Format("secret.gate_fmt", "{0}: {1}", "{0}: {1}", gate, planetName);
                }
                default:
                    return ConquestLocalization.T("secret.planet_generic", inter.DisplayNamePt, inter.DisplayNameEn);
            }
        }

        private void RefreshConquestGateVisualAndLabels()
        {
            if (CurrentSpec == null) return;
            bool conquered = IsCurrentPlanetConquered();

            if (CurrentSpec.SupportsPlanetaryConquestRts)
            {
                BuildConquestGateLabels(conquered, out string gatePt, out string gateEn);
                if (_conquestGateInteractable != null)
                {
                    _conquestGateInteractable.DisplayNamePt = gatePt;
                    _conquestGateInteractable.DisplayNameEn = gateEn;
                }
                if (_conquestGateGlowLight != null)
                {
                    _conquestGateGlowLight.color = conquered
                        ? new Color(0.28f, 0.96f, 0.62f)
                        : new Color(1.00f, 0.38f, 0.20f);
                    _conquestGateGlowLight.intensity = conquered ? 5.6f : 4.8f;
                }
                if (_conquestBtnTxt != null)
                {
                    _conquestBtnTxt.text = conquered
                        ? $"{ConquestLocalization.T("modal.conquered", "CONQUISTADO", "CONQUERED")} ({ConquestLocalization.T("secret.rts_label", "RTS", "RTS")})"
                        : ConquestLocalization.T("secret.enter_rts", "Entrar em Batalha RTS", "Enter RTS Battle");
                }
                if (_conquestBtnBgImg != null)
                {
                    _conquestBtnBgImg.color = conquered
                        ? new Color(0.08f, 0.24f, 0.18f, 0.94f)
                        : new Color(0.08f, 0.12f, 0.22f, 0.92f);
                }
            }

            if (_zoneBannerText != null)
                _zoneBannerText.text = GetLocalizedPlanetName().ToUpperInvariant();

            if (_zoneSubText != null)
            {
                if (CurrentSpec.SupportsPlanetaryConquestRts && conquered)
                {
                    _zoneSubText.text = ConquestLocalization.T("secret.conquered_banner", "Planeta Secreto Conquistado", "Secret Planet Conquered");
                    _zoneSubText.color = new Color(0.44f, 0.98f, 0.72f);
                    _zoneSubText.fontStyle = FontStyle.Bold;
                }
                else
                {
                    _zoneSubText.text = GetLocalizedPlanetSubtitle();
                    _zoneSubText.color = new Color(0.86f, 0.90f, 0.98f);
                    _zoneSubText.fontStyle = FontStyle.Normal;
                }
            }

            if (_returnSpaceBtnTxt != null)
                _returnSpaceBtnTxt.text = ConquestLocalization.T("secret.orbital_portal", "Portal Orbital", "Orbital Portal");
            if (_professionsBtnTxt != null)
                _professionsBtnTxt.text = ConquestLocalization.T("secret.professions", "Profissões", "Professions");
        }

        private bool IsUiBlockingMovement =>
            _modalOpen
            || _conquestLaunched
            || SquadBattleLauncher.IsActive
            || (_gameplayUi != null && _gameplayUi.IsBlockingWorld())
            || UIInputBlocker.IsModalOpen;

        private void Awake()
        {
            HeroMoveSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec;
            if (MainCamera == null) MainCamera = Camera.main;
            if (MainCamera == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                MainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            MainCamera.farClipPlane = Mathf.Max(EndlessHorizonVistaRules.MinFarClipMeters, 3600f);
            MainCamera.clearFlags = CameraClearFlags.Skybox;
        }

        private void Start() => InitializeRuntime();

        public void InitializeRuntime(GameSession injectedSession = null, string overridePlanetId = null)
        {
            if (_worldRoot != null && CurrentSpec != null && string.IsNullOrEmpty(overridePlanetId))
                return;

            CurrentSpec = ResolveSpec(overridePlanetId);
            if (CurrentSpec == null)
            {
                Debug.LogError($"[SecretPlanet] Spec não encontrada para DefaultPlanetId='{DefaultPlanetId}' / cena='{gameObject.scene.name}'.");
                return;
            }

            CloseModal();
            if (_conquestBriefingModal != null && _conquestBriefingModal.IsOpen)
                _conquestBriefingModal.Close();

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(11100);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _session.CurrentSaveSceneName = CurrentSpec.SceneName;
            _session.CurrentSaveLocationLabel = CurrentSpec.LocationLabelPt;
            _session.Galaxy?.GetPlanetOrSecret(CurrentSpec.PlanetId);
            if (_session.MarkStarMapSecretDiscovered(CurrentSpec.PlanetId) && Application.isPlaying)
                _session.SaveActiveCampaignDirect();

            ResetEncounterState();
            BuildSecretPlanetWorld();
            SpawnHero();
            if (Application.isPlaying && _arenaProbe != null)
                _arenaProbe.RenderProbe();
            BuildHud();
            _gameplayUi = GameplayUiRuntime.Ensure(gameObject, _session);

            if (Application.isPlaying)
            {
                GlobalOnlineChatOverlay.EnsureActive(_session);
                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    bgm.PlayBgm(ResolveBgmTrack(CurrentSpec.BgmTrackKey));
                }
            }

            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    CurrentSpec.PlanetId,
                    CurrentSpec.LocationLabelPt,
                    CurrentSpec.SceneName,
                    out _);
            }

            _lastRenderedLang = LocalizationCatalog.ActiveLanguage;
            VisualGuardFailureCount = InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "SecretPlanet_" + CurrentSpec.SceneName);
            string entryMsg = (CurrentSpec.SupportsPlanetaryConquestRts && IsCurrentPlanetConquered())
                ? $"{GetLocalizedPlanetName()} - {ConquestLocalization.T("secret.conquered_banner", "Planeta Secreto Conquistado", "Secret Planet Conquered")}"
                : $"{GetLocalizedPlanetName()} - {GetLocalizedPlanetSubtitle()}";
            ShowToast(entryMsg, 4.6f);
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null || CurrentSpec == null) return;
            targetSession.UpdateLiveHeroPose(_heroActor.position.x, _heroActor.position.z, _heroActor.eulerAngles.y, CurrentSpec.SceneName);
            targetSession.CurrentSaveLocationLabel = CurrentSpec.LocationLabelPt;
        }

        private SecretPlanetSceneSpec ResolveSpec(string overridePlanetId)
        {
            if (!string.IsNullOrWhiteSpace(overridePlanetId)
                && SecretPlanetSceneCatalog.TryGetByPlanetId(overridePlanetId, out var byOverride))
                return byOverride;

            if (SecretPlanetSceneCatalog.TryGetBySceneName(gameObject.scene.name, out var byScene))
                return byScene;

            if (!string.IsNullOrWhiteSpace(DefaultPlanetId)
                && SecretPlanetSceneCatalog.TryGetByPlanetId(DefaultPlanetId, out var byDefault))
                return byDefault;

            SecretPlanetSceneCatalog.TryGetByPlanetId(SecretPlanetSceneCatalog.SanctuaryPlanetId, out var fallback);
            return fallback;
        }

        private void ResetEncounterState()
        {
            ClearMapWalkTarget();
            _sceneClock = 0f;
            _strikeCd = 0f;
            _burstCd = 0f;
            _guardCd = 0f;
            _guardBuffTimer = 0f;
            _guardianAttackTimer = 3.8f;
            _guardianTelegraphTimer = 0f;
            _guardianHitFlashTimer = 0f;
            _cryoStormCooldownTimer = CryoStormIntervalSec * 0.7f;
            _cryoStormTelegraphTimer = 0f;
            _cryoStormCenter = Vector3.zero;
            _lastCombatTime = -999f;
            _recoveryInvulnTimer = 0f;
            _guardianRewardsGranted = false;
            _conquestLaunched = false;
            _conquestVictoryShown = false;

            int heroLevel = ResolveMainHeroLevel();
            _guardianLevel = Mathf.Clamp(Mathf.Max(CurrentSpec.GuardianRecommendedLevel, heroLevel + 2), 1, 105);
            var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(_guardianLevel, MonsterCombatRank.UniqueBoss);

            bool relicAlreadyClaimed = _session != null && _session.HasClaimedSecretPlanetRelic(CurrentSpec.PlanetId);
            bool guardianAlreadyDefeated = _session != null && _session.IsSecretPlanetGuardianDefeated(CurrentSpec.PlanetId);

            // Não usar classAlreadyUnlocked para pular o Guardião ou marcar a relíquia como reivindicada (evita exploit de skip/loot).
            AltarClaimed = relicAlreadyClaimed;
            GuardianDefeated = guardianAlreadyDefeated || relicAlreadyClaimed;
            _guardianRewardsGranted = guardianAlreadyDefeated || relicAlreadyClaimed;
            GuardianMaxHp = Mathf.Max(Mathf.RoundToInt(CurrentSpec.GuardianMaxHpBase * ProgressionBalanceCurve.MonsterHpScaleMultiplier), snap.MaxHp);
            GuardianHp = GuardianDefeated ? 0 : GuardianMaxHp;
            _guardianAtk = Mathf.Max(CurrentSpec.GuardianAtkBase, snap.Atk);

            HeroMaxResonance = Mathf.Max(180, 140 + heroLevel * 12);
            HeroResonance = HeroMaxResonance;

            string guardianName = GetLocalizedGuardianName();
            if (GuardianDefeated)
            {
                SetStatus(
                    "secret.status_pacified_fmt",
                    "{0} pacificado. O altar está disponível [F].",
                    "{0} pacified. The altar is ready [F].",
                    guardianName);
            }
            else
            {
                SetStatus(
                    "secret.status_guarding_fmt",
                    "{0} protege o altar. Use [ESPAÇO] Golpe, [E] Pulso e [Q] Égide.",
                    "{0} guards the altar. Use [SPACE] Strike, [E] Burst, and [Q] Aegis.",
                    guardianName);
            }
        }

        private int ResolveMainHeroLevel()
        {
            var leader = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            return leader != null ? Mathf.Max(1, leader.Level) : 10;
        }

        private void BuildSecretPlanetWorld()
        {
            ClearWorldObjects();
            _interactables.Clear();
            _rotatingVisuals.Clear();
            _auroraRibbons.Clear();
            _aetherInteriorTerrainMat = null;
            _arenaProbe = null;
            _cryoStormRingGo = null;
            _cryoStormRingMat = null;
            _conquestGateGlowLight = null;
            _conquestGateInteractable = null;

            _worldRoot = new GameObject($"SecretPlanetWorld_{CurrentSpec.SceneName}");
            _worldRoot.transform.SetParent(transform, false);

            // Iluminação, atmosfera e neblina dedicadas
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ToColor(CurrentSpec.FogColor);
            RenderSettings.fogDensity = CurrentSpec.FogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ToColor(CurrentSpec.AmbientSkyColor);
            RenderSettings.ambientEquatorColor = ToColor(CurrentSpec.AmbientEquatorColor);
            RenderSettings.ambientGroundColor = ToColor(CurrentSpec.AmbientGroundColor);

            if (MainCamera != null)
            {
                MainCamera.backgroundColor = ToColor(CurrentSpec.SkyColor);
                MainCamera.clearFlags = CameraClearFlags.Skybox;
                MainCamera.farClipPlane = Mathf.Max(EndlessHorizonVistaRules.MinFarClipMeters, 3600f);
            }

            var sunGo = new GameObject("SecretPlanet_KeySunLight");
            sunGo.transform.SetParent(_worldRoot.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(CurrentSpec.SunPitchDeg, CurrentSpec.SunYawDeg, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = ToColor(CurrentSpec.SunColor);
            sun.intensity = CurrentSpec.SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.88f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;

            // Luz de recorte (rim light) complementar oposta ao sol para escultura AAA das silhuetas
            var rimGo = new GameObject("SecretPlanet_RimFillLight");
            rimGo.transform.SetParent(_worldRoot.transform, false);
            rimGo.transform.rotation = Quaternion.Euler(Mathf.Max(14f, CurrentSpec.SunPitchDeg * 0.65f), CurrentSpec.SunYawDeg + 158f, 0f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = Color.Lerp(ToColor(CurrentSpec.AccentColor), Color.white, 0.25f);
            rim.intensity = 0.44f;
            rim.shadows = LightShadows.None;

            // ReflectionProbe sobre a arena para ouro/obsidiana/cristal refletirem o céu nebular (nunca vazio preto)
            var probeGo = new GameObject("SecretPlanet_ArenaReflectionProbe");
            probeGo.transform.SetParent(_worldRoot.transform, false);
            probeGo.transform.position = new Vector3(CurrentSpec.AltarX, 14f, CurrentSpec.AltarZ);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.resolution = 128;
            probe.hdr = true;
            probe.size = new Vector3(170f, 60f, 170f);
            probe.importance = 2;
            _arenaProbe = probe;

            EndlessHorizonVistaController.Attach(_worldRoot.transform, CurrentSpec.HorizonBiome, Vector3.zero, true, true);
            BuildCosmicSkyDome(_worldRoot.transform);
            var postVol = BiomeVisualPolishUtility.EnsureBiomePostVolume(
                _worldRoot.transform,
                "SecretPlanet_PostVolume",
                ResolvePostPreset(CurrentSpec.Atmosphere));
            ApplyUniqueSecretPostTuning(postVol, CurrentSpec.Atmosphere);

            // Terreno esculpido AAA (no Santuário do Éter: usa as texturas compartilhadas EXTERIOR = INTERIOR)
            BuildTerrain(_worldRoot.transform);

            // Mar de energia / lava / névoa animado abaixo do platô
            if (CurrentSpec.HasSeaOrLavaPlane)
                BuildHorizonEnergyPlane(_worldRoot.transform);

            // Planeta exterior no céu (variação de ângulo/posição/cor por mundo!)
            BuildExteriorPlanetLandmarkInSky(_worldRoot.transform);

            // Partículas ambientais exclusivas por planeta (brasas, cinzas do vazio, poeira estelar, faíscas dracônicas)
            BuildAmbientPlanetVfx(_worldRoot.transform);

            // Materiais compartilhados para props do Santuário do Éter (preservando materiais arquitetônicos próprios)
            Material sharedGold = null, sharedPlasma = null, sharedSeal = null;
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
                BuildSharedAetherAccentMaterials(out sharedGold, out sharedPlasma, out sharedSeal);

            // Props cênicos reais em disco
            var propsHost = new GameObject("SecretPlanet_ScenicProps");
            propsHost.transform.SetParent(_worldRoot.transform, false);
            for (int i = 0; i < CurrentSpec.ScenicProps.Count; i++)
            {
                var p = CurrentSpec.ScenicProps[i];
                float py = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, p.PosX, p.PosZ);
                var go = SpawnModelWithFallback(
                    propsHost.transform,
                    p.PropId,
                    p.PrimaryModelPath,
                    p.FallbackModelPath,
                    new Vector3(p.PosX, py, p.PosZ),
                    p.YawDegrees,
                    p.TargetHeightMeters,
                    p.SolidCollider,
                    ToColor(CurrentSpec.AccentColor));
                if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
                    BindSanctumSharedMaterials(go, null, sharedGold, sharedPlasma, sharedSeal, preserveNonMatchingSlots: true);
            }

            // Auroras e selo rúnico (reaproveita secret_planet_plasma_ribbon e secret_planet_orbital_ring -> 7/7 texturas!)
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
                BuildAetherSharedSealAndAuroras(_worldRoot.transform);

            // 1. Altar / Relíquia [F]
            float altarY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.AltarX, CurrentSpec.AltarZ);
            _altarGo = SpawnModelWithFallback(
                _worldRoot.transform,
                $"Interact_Altar_{CurrentSpec.PlanetId}",
                CurrentSpec.AltarModelPath,
                CurrentSpec.AltarFallbackModelPath,
                new Vector3(CurrentSpec.AltarX, altarY, CurrentSpec.AltarZ),
                0f,
                CurrentSpec.AltarHeightMeters,
                solidCollider: true,
                fallbackTint: ToColor(CurrentSpec.SecondaryAccentColor));
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
                BindSanctumSharedMaterials(_altarGo, null, sharedGold, sharedPlasma, sharedSeal, preserveNonMatchingSlots: true);
            AddPointLight(_altarGo.transform, "AltarGlow", new Vector3(0f, CurrentSpec.AltarHeightMeters * 0.85f, 0f), ToColor(CurrentSpec.AccentColor), 6.2f, 30f);
            AttachInteractable(_altarGo, SecretPlanetInteractKind.Altar, $"altar_{CurrentSpec.PlanetId}", CurrentSpec.AltarTitlePt, CurrentSpec.AltarTitleEn, 5.2f);

            // 2. Guardião Chefe [F]
            float guardianY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.GuardianX, CurrentSpec.GuardianZ);
            _guardianGo = SpawnModelWithFallback(
                _worldRoot.transform,
                $"Interact_Guardian_{CurrentSpec.PlanetId}",
                CurrentSpec.GuardianModelPath,
                CurrentSpec.GuardianFallbackModelPath,
                new Vector3(CurrentSpec.GuardianX, guardianY, CurrentSpec.GuardianZ),
                180f,
                CurrentSpec.GuardianHeightMeters,
                solidCollider: false,
                fallbackTint: ToColor(CurrentSpec.AccentColor));
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures && _aetherInteriorTerrainMat != null)
                BindSanctumSharedMaterials(_guardianGo, null, sharedGold, sharedPlasma, sharedSeal, preserveNonMatchingSlots: true);
            if (GuardianDefeated)
                _guardianGo.transform.localScale = Vector3.one * 0.72f;
            _guardianAuraLight = AddPointLight(_guardianGo.transform, "GuardianAura", new Vector3(0f, CurrentSpec.GuardianHeightMeters * 0.65f, 0f), ToColor(CurrentSpec.SecondaryAccentColor), 4.0f, 22f);

            // Aneis transparentes unlit de telegraph (raio visual = raio real de dano) e VFX de impacto no Guardiao
            float teleDiameter = GuardianPulseHitRadiusMeters * 2f;
            var outerRingTex = CreateRadialRingTexture("GuardianTelegraphRingTex", rimStart: 0.90f, rimAlpha: 0.94f, fillAlpha: 0.12f);
            _guardianTelegraphRingMat = CreateTransparentUnlitRingMaterial("GuardianTelegraphRingMat", new Color(1f, 0.24f, 0.16f, 0.90f), outerRingTex);
            var teleMesh = BuildHorizontalQuadMesh("GuardianTelegraphRingQuad");
            _guardianTelegraphRingGo = CreateMeshObject("GuardianTelegraphRing", _guardianGo.transform, teleMesh, _guardianTelegraphRingMat);
            _guardianTelegraphRingGo.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            _guardianTelegraphRingGo.transform.localScale = new Vector3(teleDiameter, 1f, teleDiameter);
            _guardianTelegraphRingGo.SetActive(false);

            var fillRingTex = CreateRadialRingTexture("GuardianTelegraphFillTex", rimStart: 0.84f, rimAlpha: 0.86f, fillAlpha: 0.26f);
            _guardianTelegraphFillMat = CreateTransparentUnlitRingMaterial("GuardianTelegraphFillMat", new Color(1f, 0.36f, 0.14f, 0.68f), fillRingTex);
            _guardianTelegraphFillGo = CreateMeshObject("GuardianTelegraphFill", _guardianGo.transform, teleMesh, _guardianTelegraphFillMat);
            _guardianTelegraphFillGo.transform.localPosition = new Vector3(0f, 0.13f, 0f);
            _guardianTelegraphFillGo.transform.localScale = new Vector3(teleDiameter * 0.2f, 1f, teleDiameter * 0.2f);
            _guardianTelegraphFillGo.SetActive(false);

            var hitRingTex = CreateRadialRingTexture("GuardianHitRingTex", rimStart: 0.82f, rimAlpha: 0.96f, fillAlpha: 0.08f);
            _guardianHitRingMat = CreateTransparentUnlitRingMaterial("GuardianHitRingMat", new Color(0.55f, 0.96f, 1f, 0.92f), hitRingTex);
            _guardianHitRingGo = CreateMeshObject("GuardianHitRing", _guardianGo.transform, BuildHorizontalQuadMesh("GuardianHitRingQuad"), _guardianHitRingMat);
            _guardianHitRingGo.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            _guardianHitRingGo.transform.localScale = new Vector3(3.2f, 1f, 3.2f);
            _guardianHitRingGo.SetActive(false);

            if (!GuardianDefeated)
                AttachInteractable(_guardianGo, SecretPlanetInteractKind.Guardian, $"guardian_{CurrentSpec.PlanetId}", CurrentSpec.GuardianNamePt, CurrentSpec.GuardianNameEn, 6.2f);

            // 3. Portal Orbital de retorno ao Espaço / Mapa Estelar [F]
            float portalY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.OrbitalPortalX, CurrentSpec.OrbitalPortalZ);
            _orbitalPortalGo = SpawnModelWithFallback(
                _worldRoot.transform,
                $"Interact_OrbitalPortal_{CurrentSpec.PlanetId}",
                CurrentSpec.OrbitalPortalModelPath,
                CurrentSpec.OrbitalPortalFallbackModelPath,
                new Vector3(CurrentSpec.OrbitalPortalX, portalY, CurrentSpec.OrbitalPortalZ),
                0f,
                CurrentSpec.OrbitalPortalHeightMeters,
                solidCollider: true,
                fallbackTint: new Color(0.32f, 0.84f, 1.00f));
            AddPointLight(_orbitalPortalGo.transform, "OrbitalPortalGlow", new Vector3(0f, 3.8f, 0f), new Color(0.36f, 0.84f, 1.00f), 4.2f, 26f);
            AttachInteractable(_orbitalPortalGo, SecretPlanetInteractKind.OrbitalPortal, "orbital_portal",
                "Portal Orbital (Retornar ao Espaço)", "Orbital Portal (Return to Space)", 5.8f);

            // 4. Portão de Conquista Planetária RTS [F] (nos 4 cosmos_planet_*)
            if (CurrentSpec.SupportsPlanetaryConquestRts)
            {
                float gateY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.ConquestGateX, CurrentSpec.ConquestGateZ);
                _conquestGateGo = SpawnModelWithFallback(
                    _worldRoot.transform,
                    $"Interact_ConquestGate_{CurrentSpec.PlanetId}",
                    CurrentSpec.ConquestGateModelPath,
                    CurrentSpec.ConquestGateFallbackModelPath,
                    new Vector3(CurrentSpec.ConquestGateX, gateY, CurrentSpec.ConquestGateZ),
                    -45f,
                    CurrentSpec.ConquestGateHeightMeters,
                    solidCollider: true,
                    fallbackTint: new Color(1.00f, 0.38f, 0.24f));
                _conquestGateGlowLight = AddPointLight(_conquestGateGo.transform, "ConquestGateGlow", new Vector3(0f, 4.2f, 0f), new Color(1.00f, 0.38f, 0.20f), 4.8f, 30f);
                BuildConquestGateLabels(IsCurrentPlanetConquered(), out string gatePt, out string gateEn);
                _conquestGateInteractable = AttachInteractable(_conquestGateGo, SecretPlanetInteractKind.ConquestGate, $"conquest_gate_{CurrentSpec.PlanetId}",
                    gatePt,
                    gateEn, 6.4f);
                RefreshConquestGateVisualAndLabels();
            }

            // 5. Indicador de solo da Tempestade Criogênica (Talassa Gelada / bioma Glacial)
            if (HasCryoStormHazard())
            {
                var cryoTex = CreateRadialRingTexture("CryoStormRingTex", rimStart: 0.80f, rimAlpha: 0.94f, fillAlpha: 0.20f);
                _cryoStormRingMat = CreateTransparentUnlitRingMaterial("CryoStormRingMat", new Color(0.56f, 0.94f, 1.00f, 0.72f), cryoTex);
                var cryoMesh = BuildHorizontalQuadMesh("CryoStormRingQuad");
                _cryoStormRingGo = CreateMeshObject("CryoStormTelegraphRing", _worldRoot.transform, cryoMesh, _cryoStormRingMat);
                float d = CryoStormRadiusMeters * 2f;
                _cryoStormRingGo.transform.localScale = new Vector3(d, 1f, d);
                _cryoStormRingGo.SetActive(false);
            }
        }

        private void BuildTerrain(Transform parent)
        {
            float size = CurrentSpec.WorldHalfExtentMeters * 2f;
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
            {
                _aetherInteriorTerrainMat = SecretPlanetMaterialFactory.CreateInteriorTerrainMaterial(null);
                if (_aetherInteriorTerrainMat != null)
                {
                    if (_aetherInteriorTerrainMat.HasProperty("_SunWorldPos"))
                        _aetherInteriorTerrainMat.SetVector("_SunWorldPos", new Vector4(40f, 65f, 35f, 1f));
                    _runtimeMaterials.Add(_aetherInteriorTerrainMat);
                }

                OpenWorldTerrainMeshBuilder.BuildChunkedTerrain(
                    parent: parent,
                    namePrefix: "SecretAether_Terrain",
                    sizeMeters: size,
                    sampleVisualY: (x, z) => SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, x, z),
                    sampleVertexColor: null,
                    uvMetersPerTile: 24f,
                    albedoTexPath: SecretPlanetBiomeRegistry.CrustAlbedoPath,
                    normalTexPath: SecretPlanetBiomeRegistry.CrustNormalPath,
                    metallic: 0.18f,
                    smoothness: 0.56f,
                    tint: Color.white,
                    skipChunkPredicate: null,
                    chunksPerSide: 4,
                    quadsPerChunk: 32,
                    addMeshColliders: false,
                    originOffsetX: 0f,
                    originOffsetZ: 0f,
                    customMaterialOverride: _aetherInteriorTerrainMat);
                return;
            }

            var cfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = $"Mat_{CurrentSpec.SceneName}_Terrain",
                LayerAlbedoPaths = CurrentSpec.TerrainLayerAlbedoPaths,
                LayerNormalPaths = CurrentSpec.TerrainLayerNormalPaths,
                LayerTints = ToColorArray(CurrentSpec.TerrainLayerTints),
                LayerScales = CurrentSpec.TerrainLayerScales,
                LayerSmoothness = CurrentSpec.TerrainLayerSmoothness,
                EmissiveColor = ToColor(CurrentSpec.AccentColor),
                EmissiveIntensity = CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.VolcanicCaldera
                    ? 0.55f
                    : (IsGlacialPlanet() ? 0.32f : 0.36f),
                EmissivePulseSpeed = 1.15f,
                WetSmoothness = IsGlacialPlanet() ? 0.92f : 0.86f,
                WetDarken = 0.24f,
                MacroStrength = 0.22f,
                HeightBlendContrast = 1.6f,
                TriplanarStartSlope = 0.32f,
                TriplanarSharpness = 3.8f,
                NormalStrength = 1.05f,
                SplatResolution = 256,
                WorldSizeMeters = size
            };

            PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                parent,
                $"Secret_{CurrentSpec.SceneName}_Terrain",
                sizeMeters: size,
                sampleVisualY: (x, z) => SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, x, z),
                sampleSoil: (x, z, y, slope) => SecretPlanetSceneCatalog.ComputeSoilWeights(CurrentSpec, x, z, y, slope),
                cfg: cfg,
                chunksPerSide: 4,
                quadsPerChunk: 32,
                addMeshColliders: false);
        }

        private void BuildCosmicSkyDome(Transform parent)
        {
            Shader skyShader = Resources.Load<Shader>("Shaders/Environment/PD_DeepSpaceSkyDome")
                            ?? Shader.Find("PlanetDiscover/Environment/DeepSpaceSkyDome");
            if (skyShader == null) return;

            var tex = Resources.Load<Texture2D>("Textures/PBR/sky_cosmic_night")
                   ?? Resources.Load<Texture2D>("Textures/VFX/vfx_wormhole_spacetime_nebula");
            Color tint;
            float exposure;
            float stars;
            switch (CurrentSpec.Atmosphere)
            {
                case SecretPlanetAtmosphereKind.VolcanicCaldera:
                    tint = new Color(1.00f, 0.44f, 0.24f, 1f); exposure = 1.08f; stars = 1.45f; break;
                case SecretPlanetAtmosphereKind.DraconicCitadel:
                    tint = new Color(1.00f, 0.42f, 0.68f, 1f); exposure = 1.24f; stars = 1.85f; break;
                case SecretPlanetAtmosphereKind.EtherForge:
                    tint = new Color(0.42f, 0.88f, 1.00f, 1f); exposure = 1.15f; stars = 1.65f; break;
                case SecretPlanetAtmosphereKind.CelestialThrone:
                    tint = new Color(0.60f, 0.84f, 1.00f, 1f); exposure = 1.38f; stars = 2.35f; break;
                case SecretPlanetAtmosphereKind.GlacialSanctum:
                    tint = new Color(0.56f, 0.88f, 1.00f, 1f); exposure = 1.28f; stars = 2.05f; break;
                default:
                    tint = new Color(0.84f, 0.56f, 1.00f, 1f); exposure = 1.20f; stars = 1.95f; break;
            }

            var mat = new Material(skyShader) { name = $"Mat_CosmicDome_{CurrentSpec.SceneName}", hideFlags = HideFlags.DontSave };
            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", tint);
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", exposure);
            if (mat.HasProperty("_StarIntensity")) mat.SetFloat("_StarIntensity", stars);
            mat.renderQueue = (int)RenderQueue.Background + 10;
            _runtimeMaterials.Add(mat);

            Mesh domeMesh = BuildSkySphereMesh($"SkyDomeMesh_{CurrentSpec.SceneName}", 2200f, 32, 20);
            var dome = CreateMeshObject($"SecretPlanet_CosmicSkyDome_{CurrentSpec.SceneName}", parent, domeMesh, mat);
            var mr = dome.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        private void ApplyUniqueSecretPostTuning(Volume vol, SecretPlanetAtmosphereKind kind)
        {
            if (vol == null) return;
            var prof = vol.sharedProfile;
            if (prof == null) return;

            float exp = 0.08f, contrast = 4f, sat = 6f, bloom = 0.28f, vigInt = 0.10f;
            Color shTint = new Color(0.32f, 0.30f, 0.48f, 1f);
            Color hiTint = new Color(0.95f, 0.90f, 1.00f, 1f);
            Color vigCol = new Color(0.05f, 0.04f, 0.10f, 1f);
            switch (kind)
            {
                case SecretPlanetAtmosphereKind.AetherSanctum:
                    exp = 0.06f; contrast = 6f; sat = 10f; bloom = 0.34f; vigInt = 0.11f;
                    shTint = new Color(0.34f, 0.24f, 0.56f, 1f); hiTint = new Color(1.00f, 0.90f, 0.80f, 1f);
                    vigCol = new Color(0.06f, 0.02f, 0.12f, 1f);
                    break;
                case SecretPlanetAtmosphereKind.VolcanicCaldera:
                    exp = 0.10f; contrast = 10f; sat = 8f; bloom = 0.36f; vigInt = 0.14f;
                    shTint = new Color(0.36f, 0.18f, 0.16f, 1f); hiTint = new Color(1.00f, 0.78f, 0.52f, 1f);
                    vigCol = new Color(0.10f, 0.02f, 0.02f, 1f);
                    break;
                case SecretPlanetAtmosphereKind.DraconicCitadel:
                    exp = 0.08f; contrast = 9f; sat = 12f; bloom = 0.35f; vigInt = 0.13f;
                    shTint = new Color(0.42f, 0.20f, 0.38f, 1f); hiTint = new Color(1.00f, 0.84f, 0.66f, 1f);
                    vigCol = new Color(0.09f, 0.02f, 0.08f, 1f);
                    break;
                case SecretPlanetAtmosphereKind.EtherForge:
                    exp = 0.09f; contrast = 8f; sat = 7f; bloom = 0.32f; vigInt = 0.12f;
                    shTint = new Color(0.20f, 0.34f, 0.48f, 1f); hiTint = new Color(1.00f, 0.82f, 0.60f, 1f);
                    vigCol = new Color(0.03f, 0.05f, 0.10f, 1f);
                    break;
                case SecretPlanetAtmosphereKind.CelestialThrone:
                    exp = 0.12f; contrast = 5f; sat = 9f; bloom = 0.38f; vigInt = 0.08f;
                    shTint = new Color(0.26f, 0.38f, 0.62f, 1f); hiTint = new Color(1.00f, 0.96f, 0.82f, 1f);
                    vigCol = new Color(0.02f, 0.05f, 0.12f, 1f);
                    break;
                case SecretPlanetAtmosphereKind.GlacialSanctum:
                    exp = 0.09f; contrast = 7f; sat = 8f; bloom = 0.34f; vigInt = 0.10f;
                    shTint = new Color(0.16f, 0.32f, 0.56f, 1f); hiTint = new Color(0.86f, 0.96f, 1.00f, 1f);
                    vigCol = new Color(0.02f, 0.06f, 0.14f, 1f);
                    break;
            }

            if (prof.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca))
            {
                ca.postExposure.Override(exp);
                ca.contrast.Override(contrast);
                ca.saturation.Override(sat);
            }
            if (prof.TryGet<UnityEngine.Rendering.Universal.SplitToning>(out var st))
            {
                st.shadows.Override(shTint);
                st.highlights.Override(hiTint);
            }
            if (prof.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var bl))
            {
                bl.intensity.Override(bloom * GameSettingsManager.BloomIntensityScale);
            }
            if (prof.TryGet<UnityEngine.Rendering.Universal.Vignette>(out var vig))
            {
                vig.active = true;
                vig.color.Override(vigCol);
                vig.intensity.Override(vigInt);
            }
        }

        private void BuildAmbientPlanetVfx(Transform parent)
        {
            var root = new GameObject($"SecretPlanet_AmbientVfx_{CurrentSpec.SceneName}");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(CurrentSpec.SpawnX, 4f, CurrentSpec.SpawnZ + 18f);
            _ambientVfxRoot = root.transform;

            switch (CurrentSpec.Atmosphere)
            {
                case SecretPlanetAtmosphereKind.VolcanicCaldera:
                    SpawnAmbientParticleLayer(root.transform, "VoidAsh", new Color(0.26f, 0.22f, 0.24f, 0.55f), new Color(0.14f, 0.10f, 0.12f, 0.25f), false, 30f, 8.5f, 0.14f, 0.28f, new Vector3(0.4f, -0.8f, 0.2f), new Vector3(82f, 20f, 82f), 260);
                    SpawnAmbientParticleLayer(root.transform, "ObsidianEmbers", new Color(1.00f, 0.48f, 0.12f, 0.90f), new Color(1.00f, 0.20f, 0.06f, 0.45f), true, 24f, 5.2f, 0.10f, 0.22f, new Vector3(0.6f, 1.8f, 0.3f), new Vector3(68f, 12f, 68f), 180);
                    break;
                case SecretPlanetAtmosphereKind.EtherForge:
                    SpawnAmbientParticleLayer(root.transform, "ForgeEmbers", new Color(1.00f, 0.62f, 0.18f, 0.92f), new Color(1.00f, 0.32f, 0.08f, 0.50f), true, 32f, 5.8f, 0.12f, 0.26f, new Vector3(0.3f, 2.2f, -0.2f), new Vector3(74f, 14f, 74f), 220);
                    SpawnAmbientParticleLayer(root.transform, "AetherSparks", new Color(0.34f, 0.92f, 1.00f, 0.80f), new Color(0.18f, 0.62f, 1.00f, 0.35f), true, 16f, 6.5f, 0.12f, 0.24f, new Vector3(-0.3f, 0.9f, 0.3f), new Vector3(72f, 18f, 72f), 140);
                    break;
                case SecretPlanetAtmosphereKind.DraconicCitadel:
                    SpawnAmbientParticleLayer(root.transform, "DragonSparks", new Color(1.00f, 0.36f, 0.52f, 0.92f), new Color(1.00f, 0.78f, 0.28f, 0.48f), true, 34f, 5.6f, 0.13f, 0.28f, new Vector3(1.6f, 1.4f, -0.6f), new Vector3(78f, 18f, 78f), 240);
                    break;
                case SecretPlanetAtmosphereKind.CelestialThrone:
                    SpawnAmbientParticleLayer(root.transform, "StarlightDust", new Color(0.68f, 0.92f, 1.00f, 0.86f), new Color(1.00f, 0.90f, 0.54f, 0.42f), true, 34f, 8.2f, 0.16f, 0.34f, new Vector3(0.1f, -0.35f, 0.1f), new Vector3(84f, 24f, 84f), 280);
                    break;
                case SecretPlanetAtmosphereKind.GlacialSanctum:
                    SpawnAmbientParticleLayer(root.transform, "CryoSnow", new Color(0.84f, 0.96f, 1.00f, 0.78f), new Color(0.54f, 0.86f, 1.00f, 0.44f), false, 48f, 7.6f, 0.12f, 0.28f, new Vector3(1.1f, -2.1f, 0.6f), new Vector3(86f, 24f, 86f), 340);
                    SpawnAmbientParticleLayer(root.transform, "AuroraIceCrystals", new Color(0.42f, 0.94f, 1.00f, 0.82f), new Color(0.58f, 0.76f, 1.00f, 0.40f), true, 20f, 6.8f, 0.14f, 0.30f, new Vector3(-0.3f, 0.5f, 0.2f), new Vector3(78f, 20f, 78f), 160);
                    break;
                default:
                    SpawnAmbientParticleLayer(root.transform, "SanctumStarlight", new Color(0.88f, 0.56f, 1.00f, 0.84f), new Color(1.00f, 0.86f, 0.44f, 0.42f), true, 28f, 8.0f, 0.15f, 0.32f, new Vector3(0.15f, 0.42f, -0.10f), new Vector3(78f, 20f, 78f), 240);
                    break;
            }
        }

        private void SpawnAmbientParticleLayer(
            Transform parent,
            string name,
            Color colA,
            Color colB,
            bool additive,
            float rate,
            float life,
            float sizeMin,
            float sizeMax,
            Vector3 driftVel,
            Vector3 boxScale,
            int maxParticles)
        {
            var go = new GameObject($"FX_{name}");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.65f, life);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = Application.isPlaying;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(driftVel.x * 0.6f, driftVel.x * 1.4f);
            vel.y = new ParticleSystem.MinMaxCurve(driftVel.y * 0.7f, driftVel.y * 1.3f);
            vel.z = new ParticleSystem.MinMaxCurve(driftVel.z * 0.6f, driftVel.z * 1.4f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.9f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.28f;
            noise.scrollSpeed = 0.22f;

            var mat = BiomeVisualPolishUtility.CreateSoftParticleMaterial($"Mat_FX_{CurrentSpec.SceneName}_{name}", Color.white, additive);
            if (mat != null) _runtimeMaterials.Add(mat);
            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (mat != null) ren.sharedMaterial = mat;
            ren.shadowCastingMode = ShadowCastingMode.Off;
            ren.receiveShadows = false;
            ps.Play();
        }

        private void BuildHorizonEnergyPlane(Transform parent)
        {
            Mesh gridMesh = BuildSubdividedHorizontalGridMesh($"Mesh_{CurrentSpec.SceneName}_Sea", 1200f, 44);
            Material mat = null;
            bool isMolten = CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.VolcanicCaldera
                         || CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.EtherForge;

            if (isMolten)
            {
                Shader magmaSh = Resources.Load<Shader>("Shaders/Environment/PD_KharDunMagma")
                              ?? Shader.Find("PlanetDiscover/KharDun/Magma");
                if (magmaSh != null)
                {
                    mat = new Material(magmaSh) { name = $"Mat_{CurrentSpec.SceneName}_MagmaSea", hideFlags = HideFlags.DontSave };
                    var rockTex = Resources.Load<Texture2D>("Textures/PBR/mat_basalt_ore");
                    if (rockTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", rockTex);
                    if (CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.EtherForge)
                    {
                        if (mat.HasProperty("_CrustColor")) mat.SetColor("_CrustColor", new Color(0.06f, 0.08f, 0.14f, 1f));
                        if (mat.HasProperty("_HotColor")) mat.SetColor("_HotColor", new Color(0.45f, 2.25f, 3.20f, 1f));
                        if (mat.HasProperty("_WarmColor")) mat.SetColor("_WarmColor", new Color(1.15f, 0.45f, 0.08f, 1f));
                        if (mat.HasProperty("_MoltenAmount")) mat.SetFloat("_MoltenAmount", 0.48f);
                    }
                    else
                    {
                        if (mat.HasProperty("_CrustColor")) mat.SetColor("_CrustColor", new Color(0.08f, 0.05f, 0.05f, 1f));
                        if (mat.HasProperty("_HotColor")) mat.SetColor("_HotColor", new Color(3.60f, 1.15f, 0.20f, 1f));
                        if (mat.HasProperty("_WarmColor")) mat.SetColor("_WarmColor", new Color(0.95f, 0.22f, 0.04f, 1f));
                        if (mat.HasProperty("_MoltenAmount")) mat.SetFloat("_MoltenAmount", 0.56f);
                    }
                    if (mat.HasProperty("_NoiseScale")) mat.SetFloat("_NoiseScale", 0.06f);
                    if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", 0.09f);
                    if (mat.HasProperty("_PulseAmp")) mat.SetFloat("_PulseAmp", 0.18f);
                    _runtimeMaterials.Add(mat);
                }
            }
            else if (RealisticWaterSurfaceLibrary.LoadUnifiedShader() != null)
            {
                RealisticWaterPreset preset = CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.DraconicCitadel
                    ? RealisticWaterPreset.DreamNightmareCrimson
                    : (CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.CelestialThrone
                        || CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.GlacialSanctum
                        || IsGlacialPlanet()
                        ? RealisticWaterPreset.DreamLucidCyan
                        : RealisticWaterPreset.DreamAstralBlue);
                mat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(preset, $"Mat_{CurrentSpec.SceneName}_WaterSea", useUvEdgeFallback: false);
                if (mat != null) _runtimeMaterials.Add(mat);
            }

            if (mat == null)
            {
                Color c = ToColor(CurrentSpec.SeaOrLavaColor);
                mat = CreateThemedLitMaterial(
                    $"Mat_{CurrentSpec.SceneName}_Sea",
                    c,
                    metallic: 0.20f,
                    smoothness: 0.84f,
                    emission: c * (isMolten ? 1.45f : 0.45f),
                    albedoPath: CurrentSpec.UsesSharedAetherExteriorInteriorTextures
                        ? SecretPlanetBiomeRegistry.PlasmaCorePath
                        : "Textures/PBR/ground_pbr_06_liquid_aether_shallows");
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", new Vector2(28f, 28f));
            }

            var seaGo = CreateMeshObject($"SecretPlanet_EnergySea_{CurrentSpec.SceneName}", parent, gridMesh, mat);
            seaGo.transform.position = new Vector3(0f, CurrentSpec.SeaOrLavaLevelY, 0f);
            var mr = seaGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private Mesh BuildSubdividedHorizontalGridMesh(string name, float spanMeters, int segments)
        {
            int vertsPerSide = segments + 1;
            var verts = new Vector3[vertsPerSide * vertsPerSide];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segments * segments * 6];
            float half = spanMeters * 0.5f;
            float invSeg = 1f / segments;

            for (int z = 0; z < vertsPerSide; z++)
            {
                float vz = z * invSeg;
                float pz = -half + spanMeters * vz;
                for (int x = 0; x < vertsPerSide; x++)
                {
                    float vx = x * invSeg;
                    float px = -half + spanMeters * vx;
                    int idx = z * vertsPerSide + x;
                    verts[idx] = new Vector3(px, 0f, pz);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(vx * 24f, vz * 24f);
                }
            }
            int ti = 0;
            for (int z = 0; z < segments; z++)
            {
                for (int x = 0; x < segments; x++)
                {
                    int a = z * vertsPerSide + x;
                    int b = a + 1;
                    int c = a + vertsPerSide;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = verts.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Mesh BuildSkySphereMesh(string name, float radius, int lonSegments, int latSegments)
        {
            int cols = lonSegments + 1;
            int rows = latSegments + 1;
            var verts = new Vector3[cols * rows];
            var tris = new int[lonSegments * latSegments * 6];
            for (int y = 0; y < rows; y++)
            {
                float v = y / (float)latSegments;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);
                for (int x = 0; x < cols; x++)
                {
                    float u = x / (float)lonSegments;
                    float theta = u * Mathf.PI * 2f;
                    int idx = y * cols + x;
                    verts[idx] = new Vector3(
                        radius * sinPhi * Mathf.Cos(theta),
                        radius * cosPhi,
                        radius * sinPhi * Mathf.Sin(theta));
                }
            }
            int ti = 0;
            for (int y = 0; y < latSegments; y++)
            {
                for (int x = 0; x < lonSegments; x++)
                {
                    int a = y * cols + x;
                    int b = a + 1;
                    int c = a + cols;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private void BuildExteriorPlanetLandmarkInSky(Transform parent)
        {
            Vector3 skyPos;
            Vector3 skyRot;
            float targetH;
            float ringTiltX;
            float ringTiltY;
            switch (CurrentSpec.Atmosphere)
            {
                case SecretPlanetAtmosphereKind.VolcanicCaldera:
                    skyPos = new Vector3(-96f, 96f, 215f); skyRot = new Vector3(-18f, 36f, -24f); targetH = 112f; ringTiltX = 62f; ringTiltY = 28f; break;
                case SecretPlanetAtmosphereKind.DraconicCitadel:
                    skyPos = new Vector3(114f, 134f, 182f); skyRot = new Vector3(26f, -45f, 32f); targetH = 104f; ringTiltX = 76f; ringTiltY = -28f; break;
                case SecretPlanetAtmosphereKind.EtherForge:
                    skyPos = new Vector3(-62f, 146f, 232f); skyRot = new Vector3(8f, 62f, -15f); targetH = 88f; ringTiltX = 68f; ringTiltY = 18f; break;
                case SecretPlanetAtmosphereKind.CelestialThrone:
                    skyPos = new Vector3(18f, 158f, 245f); skyRot = new Vector3(34f, -18f, 12f); targetH = 118f; ringTiltX = 72f; ringTiltY = -8f; break;
                case SecretPlanetAtmosphereKind.GlacialSanctum:
                    skyPos = new Vector3(-48f, 138f, 224f); skyRot = new Vector3(18f, 28f, -14f); targetH = 102f; ringTiltX = 72f; ringTiltY = 16f; break;
                default:
                    skyPos = new Vector3(68f, 122f, 205f); skyRot = new Vector3(14f, 0f, 18f); targetH = 92f; ringTiltX = 70f; ringTiltY = -12f; break;
            }

            var skyRoot = new GameObject($"SecretPlanet_SkyLandmark_{CurrentSpec.PlanetId}");
            skyRoot.transform.SetParent(parent, false);
            skyRoot.transform.position = skyPos;

            var visual = SpawnModelWithFallback(
                skyRoot.transform,
                "ExteriorPlanetMesh",
                CurrentSpec.ExteriorPlanetModelPath,
                CurrentSpec.ExteriorPlanetFallbackModelPath,
                skyRoot.transform.position,
                skyRot.y,
                targetHeight: targetH,
                solidCollider: false,
                fallbackTint: ToColor(CurrentSpec.AccentColor));
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(skyRot.x, skyRot.y, skyRot.z);
            _skyPlanetSpinTarget = visual.transform;

            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
            {
                var sunAnchor = new GameObject("TempSunRef").transform;
                sunAnchor.position = new Vector3(-160f, 220f, -120f);
                var extMat = SecretPlanetMaterialFactory.CreateExteriorMaterial(sunAnchor, null);
                DestroySafe(sunAnchor.gameObject);
                if (extMat != null)
                {
                    _runtimeMaterials.Add(extMat);
                    ApplySingleMaterial(visual, extMat);
                }

                Mesh bandMesh = SecretPlanetMaterialFactory.BuildOpenCylinderRibbonMesh(radius: 56f, height: 24f, segments: 48);
                _runtimeMeshes.Add(bandMesh);
                var ribMat = SecretPlanetMaterialFactory.CreatePlasmaRibbonMaterial(0.15f, 1.9f);
                if (ribMat != null) _runtimeMaterials.Add(ribMat);
                var ribGo = CreateMeshObject("SkyPlanet_PlasmaRibbon", skyRoot.transform, bandMesh, ribMat);
                ribGo.transform.localRotation = Quaternion.Euler(22f, -20f, 12f);
                _rotatingVisuals.Add(ribGo.transform);

                var ringMat = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.65f);
                if (ringMat != null) _runtimeMaterials.Add(ringMat);
                var ringGo = CreateMeshObject("SkyPlanet_OrbitalRing", skyRoot.transform, BuildQuadMesh("SkyRingQuad"), ringMat);
                ringGo.transform.localRotation = Quaternion.Euler(ringTiltX, ringTiltY, 0f);
                ringGo.transform.localScale = Vector3.one * 136f;
                _rotatingVisuals.Add(ringGo.transform);
            }
            else if (CurrentSpec.SharedTexturePaths != null && CurrentSpec.SharedTexturePaths.Length > 0)
            {
                string albedo = CurrentSpec.SharedTexturePaths.Length > 0 ? CurrentSpec.SharedTexturePaths[0] : null;
                string normal = CurrentSpec.SharedTexturePaths.Length > 1 ? CurrentSpec.SharedTexturePaths[1] : null;
                string emissive = CurrentSpec.SharedTexturePaths.Length > 2 ? CurrentSpec.SharedTexturePaths[2] : null;
                var planetMat = CreateThemedLitMaterial(
                    $"Mat_SkyPlanet_{CurrentSpec.PlanetId}",
                    Color.Lerp(Color.white, ToColor(CurrentSpec.AccentColor), 0.16f),
                    metallic: 0.12f,
                    smoothness: 0.56f,
                    emission: ToColor(CurrentSpec.AccentColor) * 0.62f,
                    albedoPath: albedo,
                    normalPath: normal,
                    emissivePath: emissive);
                ApplySingleMaterial(visual, planetMat);

                if (CurrentSpec.Atmosphere != SecretPlanetAtmosphereKind.VolcanicCaldera)
                {
                    var ringMat = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.25f);
                    if (ringMat != null)
                    {
                        if (ringMat.HasProperty("_TintColor"))
                            ringMat.SetColor("_TintColor", Color.Lerp(ToColor(CurrentSpec.AccentColor), Color.white, 0.2f));
                        _runtimeMaterials.Add(ringMat);
                        var ringGo = CreateMeshObject("SkyPlanet_OrbitalRing", skyRoot.transform, BuildQuadMesh("SkyRingQuad"), ringMat);
                        ringGo.transform.localRotation = Quaternion.Euler(ringTiltX, ringTiltY, 0f);
                        ringGo.transform.localScale = Vector3.one * (targetH * 1.65f);
                        _rotatingVisuals.Add(ringGo.transform);
                    }
                }
            }
        }

        private void BuildSharedAetherAccentMaterials(out Material goldMat, out Material plasmaMat, out Material sealMat)
        {
            goldMat = CreateThemedLitMaterial(
                "Mat_SecretAether_Gold",
                new Color(0.98f, 0.80f, 0.36f, 1f),
                metallic: 0.88f,
                smoothness: 0.72f,
                emission: new Color(0.32f, 0.24f, 0.08f),
                albedoPath: SecretPlanetBiomeRegistry.CrustAlbedoPath,
                normalPath: SecretPlanetBiomeRegistry.CrustNormalPath);

            plasmaMat = CreateThemedLitMaterial(
                "Mat_SecretAether_Plasma",
                new Color(0.92f, 0.42f, 1.00f, 1f),
                metallic: 0.15f,
                smoothness: 0.82f,
                emission: new Color(1.35f, 0.58f, 1.75f),
                albedoPath: SecretPlanetBiomeRegistry.PlasmaCorePath,
                emissivePath: SecretPlanetBiomeRegistry.FlowEnergyPath);

            sealMat = CreateThemedLitMaterial(
                "Mat_SecretAether_Seal",
                new Color(1.00f, 0.88f, 0.56f, 1f),
                metallic: 0.35f,
                smoothness: 0.78f,
                emission: new Color(1.35f, 1.00f, 0.38f),
                albedoPath: SecretPlanetBiomeRegistry.OrbitalRingPath,
                emissivePath: SecretPlanetBiomeRegistry.OrbitalRingPath);
        }

        private void BuildAetherSharedSealAndAuroras(Transform parent)
        {
            float altarY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.AltarX, CurrentSpec.AltarZ);
            var sealMat = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.85f);
            if (sealMat != null) _runtimeMaterials.Add(sealMat);
            var sealGo = CreateMeshObject("SecretAether_ArchonRunicSeal", parent, BuildQuadMesh("ArchonSealQuad"), sealMat);
            sealGo.transform.position = new Vector3(CurrentSpec.AltarX, altarY + 0.12f, CurrentSpec.AltarZ);
            sealGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            sealGo.transform.localScale = new Vector3(11.5f, 11.5f, 1f);
            _runicSealTransform = sealGo.transform;

            float[] radii = { 26f, 32f };
            float[] heights = { 12f, 15f };
            for (int i = 0; i < 2; i++)
            {
                Mesh mesh = SecretPlanetMaterialFactory.BuildOpenCylinderRibbonMesh(radii[i], heights[i], 48);
                _runtimeMeshes.Add(mesh);
                var mat = SecretPlanetMaterialFactory.CreatePlasmaRibbonMaterial(i == 0 ? 0.14f : -0.11f, i == 0 ? 1.85f : 1.40f);
                if (mat != null) _runtimeMaterials.Add(mat);
                var aurora = CreateMeshObject($"SecretAether_SkyAurora_{i + 1}", parent, mesh, mat);
                aurora.transform.position = new Vector3(0f, 16f + i * 5f, 0f);
                aurora.transform.rotation = Quaternion.Euler(i == 0 ? 7f : -9f, i * 42f, i == 0 ? -5f : 6f);
                _auroraRibbons.Add(aurora.transform);
            }
        }

        private void DestroyHeroActor()
        {
            ClearMapWalkTarget();
            if (_heroActor != null)
            {
                DestroySafe(_heroActor.gameObject);
                _heroActor = null;
            }
            _heroRig = null;
        }

        private void SpawnHero()
        {
            DestroyHeroActor();
            float sy = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.SpawnX, CurrentSpec.SpawnZ);
            _floorY = sy;
            Vector3 spawnPos = new Vector3(CurrentSpec.SpawnX, sy, CurrentSpec.SpawnZ);
            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, spawnPos, 0f, _session, null, false, true);
            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = $"Hero_{CurrentSpec.SceneName}";
                _heroActor.position = new Vector3(spawnPos.x, sy + _heroRig.FootOffsetY, spawnPos.z);
            }
            else
            {
                var fb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = $"Hero_{CurrentSpec.SceneName}";
                fb.transform.position = spawnPos + Vector3.up;
                var mr = fb.GetComponent<MeshRenderer>();
                if (mr != null)
                    mr.sharedMaterial = CreateThemedLitMaterial("HeroFallback", new Color(0.28f, 0.72f, 1.00f), 0.3f, 0.6f, new Color(0.10f, 0.34f, 0.56f));
                _heroActor = fb.transform;
            }
            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, CurrentSpec.SceneName);
        }

        private SecretPlanetInteractable AttachInteractable(GameObject go, SecretPlanetInteractKind kind, string id, string namePt, string nameEn, float radius)
        {
            var inter = go.AddComponent<SecretPlanetInteractable>();
            inter.Kind = kind;
            inter.InteractableId = id;
            inter.DisplayNamePt = namePt;
            inter.DisplayNameEn = nameEn;
            inter.SearchRadiusMeters = radius;
            _interactables.Add(inter);
            return inter;
        }

        private static bool IsFloorPlateAsset(string objName, string path)
        {
            string combined = ((objName ?? "") + " " + (path ?? "")).ToLowerInvariant();
            return combined.Contains("_floor_4m")
                || combined.Contains("_deck_4m")
                || combined.Contains("space_sanctum_platform");
        }

        private static bool IsArchwayAsset(string objName, string path)
        {
            string combined = ((objName ?? "") + " " + (path ?? "")).ToLowerInvariant();
            return combined.Contains("_arch")
                || combined.Contains("portal")
                || combined.Contains("monolith_gate");
        }

        private GameObject SpawnModelWithFallback(
            Transform parent,
            string objName,
            string primaryPath,
            string fallbackPath,
            Vector3 worldPos,
            float yawDeg,
            float targetHeight,
            bool solidCollider,
            Color fallbackTint)
        {
            var root = new GameObject(objName);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject prefab = !string.IsNullOrEmpty(primaryPath) ? Resources.Load<GameObject>(primaryPath) : null;
            string usedPath = prefab != null ? primaryPath : fallbackPath;
            if (prefab == null && !string.IsNullOrEmpty(fallbackPath))
                prefab = Resources.Load<GameObject>(fallbackPath);

            bool isFloorPlate = IsFloorPlateAsset(objName, usedPath);
            bool isArchway = IsArchwayAsset(objName, usedPath);

            if (prefab != null)
            {
                var inst = Instantiate(prefab, root.transform);
                inst.name = objName + "_Model";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                    DestroySafe(c);
                SanitizeMaterials(inst, fallbackTint);
                if (isFloorPlate)
                    NormalizeAndGroundFloorPlate(inst, targetHeight);
                else
                    NormalizeAndGround(inst, targetHeight, targetHeight < 30f ? 20f : 0f);
            }
            else
            {
                // Fallback esculpido colorido com material URP/Lit (nunca caixa cinza!)
                var crystal = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                crystal.name = objName + "_FallbackCrystal";
                var col = crystal.GetComponent<Collider>();
                if (col != null) DestroySafe(col);
                crystal.transform.SetParent(root.transform, false);
                float h = Mathf.Max(1.0f, targetHeight);
                crystal.transform.localScale = new Vector3(h * 0.34f, h * 0.5f, h * 0.34f);
                crystal.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                var mr = crystal.GetComponent<MeshRenderer>();
                if (mr != null)
                    mr.sharedMaterial = CreateThemedLitMaterial("Fallback_" + objName, fallbackTint, 0.45f, 0.72f, fallbackTint * 0.45f);
            }

            if (solidCollider && !isFloorPlate)
            {
                if (isArchway)
                {
                    // Colisão apenas nos pilares laterais: deixa a passagem central do arco 100% aberta!
                    float halfSpan = Mathf.Clamp(targetHeight * 0.34f, 1.8f, 3.6f);
                    float pillarW = 0.85f;
                    float h = Mathf.Max(2.2f, targetHeight * 0.88f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var pillar = root.AddComponent<BoxCollider>();
                        pillar.size = new Vector3(pillarW, h, pillarW * 1.15f);
                        pillar.center = new Vector3(side * halfSpan, h * 0.5f, 0f);
                    }
                }
                else
                {
                    var box = root.AddComponent<BoxCollider>();
                    float w = Mathf.Clamp(targetHeight * 0.45f, 1.0f, 3.6f);
                    float h = Mathf.Max(1.4f, targetHeight * 0.85f);
                    box.size = new Vector3(w, h, w);
                    box.center = new Vector3(0f, h * 0.5f, 0f);
                }
            }

            return root;
        }

        private void SanitizeMaterials(GameObject inst, Color fallbackTint)
        {
            if (inst == null) return;
            var fallback = CreateThemedLitMaterial("SanitizedFallback", fallbackTint, 0.42f, 0.62f, fallbackTint * 0.25f);
            foreach (var ren in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (ren == null) continue;
                var mats = ren.sharedMaterials;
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
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, CurrentSpec != null ? CurrentSpec.SceneName : "SecretPlanet");
        }

        private static void NormalizeAndGroundFloorPlate(GameObject inst, float nominalThickness)
        {
            if (inst == null) return;
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float currentHoriz = Mathf.Max(0.25f, Mathf.Max(combined.size.x, combined.size.z));
            float desiredHoriz = Mathf.Clamp(nominalThickness * 5.2f, 5.2f, 13.5f);
            float scaleXZ = Mathf.Clamp(desiredHoriz / currentHoriz, 0.25f, 6.0f);

            float currentH = Mathf.Max(0.05f, combined.size.y);
            float desiredH = Mathf.Clamp(nominalThickness * 0.34f, 0.28f, 0.72f);
            float scaleY = Mathf.Clamp(desiredH / currentH, 0.15f, 3.0f);

            Vector3 ls = inst.transform.localScale;
            inst.transform.localScale = new Vector3(ls.x * scaleXZ, ls.y * scaleY, ls.z * scaleXZ);

            combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
            Vector3 p = inst.transform.position;
            p.y += (parentY - 0.04f) - combined.min.y;
            inst.transform.position = p;
        }

        private static void NormalizeAndGround(GameObject inst, float targetHeight, float maxHorizontalExtent = 0f)
        {
            if (inst == null || targetHeight <= 0.1f) return;
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float currentH = Mathf.Max(0.05f, combined.size.y);
            float scale = Mathf.Clamp(targetHeight / currentH, 0.05f, 60f);
            float currentHoriz = Mathf.Max(combined.size.x, combined.size.z);
            if (maxHorizontalExtent > 0.5f && currentHoriz * scale > maxHorizontalExtent)
                scale = maxHorizontalExtent / Mathf.Max(0.05f, currentHoriz);
            inst.transform.localScale *= scale;

            combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
            Vector3 p = inst.transform.position;
            p.y += parentY - combined.min.y;
            inst.transform.position = p;
        }

        private void BindSanctumSharedMaterials(
            GameObject root,
            Material terrainMat,
            Material goldMat,
            Material plasmaMat,
            Material sealMat,
            bool preserveNonMatchingSlots = false)
        {
            if (root == null) return;
            foreach (var ren in root.GetComponentsInChildren<Renderer>(true))
            {
                if (ren == null) continue;
                var orig = ren.sharedMaterials;
                int len = Mathf.Max(1, orig != null ? orig.Length : 1);
                var bound = new Material[len];
                bool anyChanged = false;
                for (int i = 0; i < len; i++)
                {
                    Material originalMat = (orig != null && i < orig.Length) ? orig[i] : null;
                    string slot = originalMat != null ? originalMat.name : "";
                    if (slot.IndexOf("AetherGold", StringComparison.OrdinalIgnoreCase) >= 0 && goldMat != null)
                    {
                        bound[i] = goldMat;
                        anyChanged = true;
                    }
                    else if (slot.IndexOf("PlasmaCore", StringComparison.OrdinalIgnoreCase) >= 0 && plasmaMat != null)
                    {
                        bound[i] = plasmaMat;
                        anyChanged = true;
                    }
                    else if (slot.IndexOf("OrbitalSeal", StringComparison.OrdinalIgnoreCase) >= 0 && sealMat != null)
                    {
                        bound[i] = sealMat;
                        anyChanged = true;
                    }
                    else if (preserveNonMatchingSlots || terrainMat == null)
                    {
                        if (originalMat != null && !InteractableVisualGuard.IsErrorShader(originalMat.shader))
                            bound[i] = originalMat;
                        else
                            bound[i] = goldMat ?? CreateThemedLitMaterial("GuardianSlotFallback", ToColor(CurrentSpec.AccentColor), 0.38f, 0.58f, ToColor(CurrentSpec.AccentColor) * 0.18f);
                        if (bound[i] != originalMat) anyChanged = true;
                    }
                    else
                    {
                        bound[i] = terrainMat;
                        anyChanged = true;
                    }
                }
                if (anyChanged || orig == null || orig.Length == 0)
                    ren.sharedMaterials = bound;
                ren.enabled = true;
            }
        }

        private Material CreateTransparentUnlitRingMaterial(string name, Color baseColor, Texture2D ringTex)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Unlit/Transparent");
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            mat.color = baseColor;
            if (ringTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", ringTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", ringTex);
                mat.mainTexture = ringTex;
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Texture2D CreateRadialRingTexture(string name, float rimStart, float rimAlpha, float fillAlpha)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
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
                        float edgeFade = Mathf.Clamp01((1.0f - r) / 0.045f);
                        if (r >= rimStart)
                        {
                            float rimT = Mathf.Clamp01((r - rimStart) / Mathf.Max(0.01f, 0.96f - rimStart));
                            a = Mathf.Lerp(fillAlpha, rimAlpha, rimT) * edgeFade;
                        }
                        else
                        {
                            a = fillAlpha * Mathf.Lerp(0.35f, 1.0f, r / Mathf.Max(0.01f, rimStart));
                        }
                    }
                    byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _runtimeTextures.Add(tex);
            return tex;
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
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Material CreateThemedLitMaterial(
            string name,
            Color baseColor,
            float metallic,
            float smoothness,
            Color? emission = null,
            string albedoPath = null,
            string normalPath = null,
            string emissivePath = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Standard")
                         ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            mat.color = baseColor;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (!string.IsNullOrEmpty(albedoPath))
            {
                var tex = Resources.Load<Texture2D>(albedoPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    mat.mainTexture = tex;
                }
            }
            if (!string.IsNullOrEmpty(normalPath))
            {
                var nTex = Resources.Load<Texture2D>(normalPath);
                if (nTex != null && mat.HasProperty("_BumpMap"))
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", nTex);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
                }
            }
            if (emission.HasValue || !string.IsNullOrEmpty(emissivePath))
            {
                mat.EnableKeyword("_EMISSION");
                if (!string.IsNullOrEmpty(emissivePath))
                {
                    var eTex = Resources.Load<Texture2D>(emissivePath);
                    if (eTex != null && mat.HasProperty("_EmissionMap"))
                        mat.SetTexture("_EmissionMap", eTex);
                }
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", emission ?? Color.white);
            }
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private Mesh BuildQuadMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private static void ApplySingleMaterial(GameObject root, Material mat)
        {
            if (root == null || mat == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                int len = Mathf.Max(1, r.sharedMaterials != null ? r.sharedMaterials.Length : 1);
                var arr = new Material[len];
                for (int i = 0; i < len; i++) arr[i] = mat;
                r.sharedMaterials = arr;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // =========================================================================
        // UPDATE: LOCOMOÇÃO, CÂMERA ORBITAL, COMBATE & INTERAÇÃO [F]
        // =========================================================================
        private void Update()
        {
            if (_heroActor == null || CurrentSpec == null) return;
            if (SquadBattleLauncher.IsActive) return;
            if (_conquestLaunched)
            {
                _conquestLaunched = false;
                RefreshConquestGateVisualAndLabels();
            }

            float dt = Mathf.Min(0.05f, Time.deltaTime);
            bool uiBlocked = IsUiBlockingMovement;

            TickToast(dt);
            if (!uiBlocked)
            {
                _sceneClock += dt;
                TickAmbientAnimations(dt);
                TickCastVfx(dt);
            }
            TickGuardianCombat(dt, uiBlocked);

            var kb = Keyboard.current;
            bool gameplayKeysBlocked = UIInputBlocker.AreGameplayKeysBlocked || GameInputBindings.IsTextInputFocused();
            if (!uiBlocked)
            {
                if (!gameplayKeysBlocked && GameInputBindings.WasPressed(GameInputAction.Map))
                    _minimap?.ToggleExpanded();
                TickCameraOrbitInput();
                TickLocomotion(dt);
                TickInteraction(dt, gameplayKeysBlocked ? null : kb);
                if (!GuardianDefeated && !gameplayKeysBlocked && kb != null)
                {
                    if (kb.spaceKey.wasPressedThisFrame) PerformStrike();
                    if (kb.eKey.wasPressedThisFrame) PerformResonanceBurst();
                    if (kb.qKey.wasPressedThisFrame) PerformAegisGuard();
                }
            }
            else
            {
                _orbitDragging = false;
                _worldPrompt.Hide(dt);
                if (_modalOpen && kb != null && kb.escapeKey.wasPressedThisFrame) CloseModal();
            }

            UpdateCamera();
            RefreshHud(dt);
        }

        private void TickAmbientAnimations(float dt)
        {
            if (_ambientVfxRoot != null && _heroActor != null)
                _ambientVfxRoot.position = new Vector3(_heroActor.position.x, _heroActor.position.y + 4f, _heroActor.position.z);
            if (_skyPlanetSpinTarget != null)
                _skyPlanetSpinTarget.Rotate(Vector3.up, 3.2f * dt, Space.Self);
            if (_runicSealTransform != null)
                _runicSealTransform.Rotate(Vector3.forward, 11f * dt, Space.Self);
            for (int i = 0; i < _auroraRibbons.Count; i++)
                if (_auroraRibbons[i] != null)
                    _auroraRibbons[i].Rotate(Vector3.up, (i == 0 ? 7f : -5.5f) * dt, Space.Self);
            for (int i = 0; i < _rotatingVisuals.Count; i++)
                if (_rotatingVisuals[i] != null)
                    _rotatingVisuals[i].Rotate(Vector3.up, (i == 0 ? 10f : -7f) * dt, Space.Self);
        }

        private void TickGuardianCombat(float dt, bool uiBlocked)
        {
            if (uiBlocked)
                return;

            if (_strikeCd > 0f) _strikeCd = Mathf.Max(0f, _strikeCd - dt);
            if (_burstCd > 0f) _burstCd = Mathf.Max(0f, _burstCd - dt);
            if (_guardCd > 0f) _guardCd = Mathf.Max(0f, _guardCd - dt);
            if (_guardBuffTimer > 0f) _guardBuffTimer = Mathf.Max(0f, _guardBuffTimer - dt);
            if (_guardianHitFlashTimer > 0f) _guardianHitFlashTimer = Mathf.Max(0f, _guardianHitFlashTimer - dt);
            if (_recoveryInvulnTimer > 0f) _recoveryInvulnTimer = Mathf.Max(0f, _recoveryInvulnTimer - dt);

            if (_guardianGo != null && !GuardianDefeated)
            {
                float hoverY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.GuardianX, CurrentSpec.GuardianZ);
                float bob = CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.AetherSanctum
                    || CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.DraconicCitadel
                    || CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.GlacialSanctum
                    ? Mathf.Sin(_sceneClock * 2.1f) * 0.25f
                    : 0f;
                float lunge = _guardianTelegraphTimer > 0f ? Mathf.Sin(_sceneClock * 18f) * 0.35f : 0f;
                _guardianGo.transform.position = new Vector3(
                    CurrentSpec.GuardianX + Mathf.Sin(_sceneClock * 0.55f) * 2.6f,
                    hoverY + bob,
                    CurrentSpec.GuardianZ + lunge);

                if (_heroActor != null)
                {
                    Vector3 look = _heroActor.position - _guardianGo.transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                        _guardianGo.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
                }

                float hitScale = _guardianHitFlashTimer > 0f ? 1.08f : 1.0f;
                _guardianGo.transform.localScale = Vector3.one * hitScale;
                float invParentScale = 1f / Mathf.Max(0.01f, hitScale);
                float teleDiameter = GuardianPulseHitRadiusMeters * 2f;
                bool teleOn = _guardianTelegraphTimer > 0f;
                float teleProg = teleOn ? Mathf.Clamp01(1f - _guardianTelegraphTimer / GuardianTelegraphDurationSec) : 0f;

                if (_guardianTelegraphRingGo != null)
                {
                    _guardianTelegraphRingGo.SetActive(teleOn);
                    if (teleOn)
                    {
                        float d = teleDiameter * invParentScale;
                        _guardianTelegraphRingGo.transform.localScale = new Vector3(d, 1f, d);
                        if (_guardianTelegraphRingMat != null)
                        {
                            float pulseA = 0.72f + 0.24f * Mathf.Abs(Mathf.Sin(_sceneClock * 12f));
                            SetTransparentColor(_guardianTelegraphRingMat, new Color(1f, 0.24f, 0.16f, pulseA));
                        }
                    }
                }
                if (_guardianTelegraphFillGo != null)
                {
                    _guardianTelegraphFillGo.SetActive(teleOn);
                    if (teleOn)
                    {
                        float fillD = Mathf.Lerp(teleDiameter * 0.18f, teleDiameter, teleProg) * invParentScale;
                        _guardianTelegraphFillGo.transform.localScale = new Vector3(fillD, 1f, fillD);
                        if (_guardianTelegraphFillMat != null)
                        {
                            float fillA = Mathf.Lerp(0.32f, 0.72f, teleProg);
                            SetTransparentColor(_guardianTelegraphFillMat, new Color(1f, 0.36f, 0.14f, fillA));
                        }
                    }
                }
                if (_guardianHitRingGo != null)
                {
                    bool hitOn = _guardianHitFlashTimer > 0f;
                    _guardianHitRingGo.SetActive(hitOn);
                    if (hitOn)
                    {
                        float hp = Mathf.Clamp01(1f - _guardianHitFlashTimer / 0.28f);
                        float d = Mathf.Lerp(2.8f, 8.2f, hp) * invParentScale;
                        _guardianHitRingGo.transform.localScale = new Vector3(d, 1f, d);
                        if (_guardianHitRingMat != null)
                        {
                            float hitA = Mathf.Lerp(0.92f, 0.0f, hp);
                            SetTransparentColor(_guardianHitRingMat, new Color(0.55f, 0.96f, 1f, hitA));
                        }
                    }
                }
                if (_guardianAuraLight != null)
                {
                    _guardianAuraLight.intensity = _guardianHitFlashTimer > 0f ? 8.5f
                        : teleOn ? (5.5f + Mathf.Sin(_sceneClock * 18f) * 2.5f)
                        : 4.0f;
                    _guardianAuraLight.color = teleOn
                        ? new Color(1f, 0.22f, 0.14f)
                        : ToColor(CurrentSpec.SecondaryAccentColor);
                }

                // Só inicia ataque quando o herói entra na arena; dano ocorre exatamente dentro do raio visual do anel!
                float heroDist = _heroActor != null ? Vector3.Distance(_heroActor.position, _guardianGo.transform.position) : 99f;
                if (InvulnerabilityGuard.IsInvulnerable || _recoveryInvulnTimer > 0f)
                {
                    if (_guardianTelegraphTimer > 0f)
                    {
                        _guardianTelegraphTimer = 0f;
                        _guardianAttackTimer = GuardianAttackIntervalSec;
                        if (string.Equals(_statusKey, "secret.status_alert_fmt", StringComparison.Ordinal))
                        {
                            SetStatus(
                                "secret.status_guarding_fmt",
                                "{0} protege o altar. Use [ESPAÇO] Golpe, [E] Pulso e [Q] Égide.",
                                "{0} guards the altar. Use [SPACE] Strike, [E] Burst, and [Q] Aegis.",
                                GetLocalizedGuardianName());
                        }
                    }
                    if (_cryoStormTelegraphTimer > 0f)
                    {
                        _cryoStormTelegraphTimer = 0f;
                        _cryoStormCooldownTimer = CryoStormIntervalSec * 0.7f;
                        if (_cryoStormRingGo != null) _cryoStormRingGo.SetActive(false);
                    }
                }
                else
                {
                    string activeSkill = GetLocalizedGuardianSkillName();
                    if (_guardianTelegraphTimer > 0f)
                    {
                        _guardianTelegraphTimer -= dt;
                        if (_guardianTelegraphTimer <= 0f)
                        {
                            _guardianTelegraphTimer = 0f;
                            _lastCombatTime = _sceneClock;
                            if (heroDist <= GuardianPulseHitRadiusMeters)
                            {
                                float mult = _guardBuffTimer > 0f ? 0.25f : 1.0f;
                                int dmg = Mathf.Max(6, Mathf.RoundToInt(_guardianAtk * 0.68f * mult));
                                HeroResonance = Mathf.Max(0, HeroResonance - dmg);
                                if (dmg > 0)
                                    _session?.NotifyHeroDamagedAndRollMountKnockOff(dmg, Mathf.Max(1, HeroMaxResonance), allowKnockOff: HeroResonance > 0);
                                if (HeroResonance <= 0)
                                {
                                    HandleHeroDefeatReset();
                                    return;
                                }
                                SetStatus(
                                    "secret.status_hit_fmt",
                                    "{0} atingiu você ({1} dano)!",
                                    "{0} hit you ({1} damage)!",
                                    activeSkill,
                                    dmg);
                            }
                            else
                            {
                                SetStatus(
                                    "secret.status_dodged_fmt",
                                    "Esquiva! Você saiu do raio de {0}.",
                                    "Dodged! You exited {0} radius.",
                                    activeSkill);
                            }
                            _guardianAttackTimer = GuardianAttackIntervalSec;
                        }
                    }
                    else if (heroDist < GuardianAggroRadiusMeters)
                    {
                        _guardianAttackTimer -= dt;
                        if (_guardianAttackTimer <= 0f)
                        {
                            _guardianTelegraphTimer = GuardianTelegraphDurationSec;
                            _lastCombatTime = _sceneClock;
                            SetStatus(
                                "secret.status_alert_fmt",
                                "ALERTA: {0}! Saia do anel ou use [Q] / [E]!",
                                "ALERT: {0}! Exit the ring or use [Q] / [E]!",
                                activeSkill);
                        }
                    }

                    if (HasCryoStormHazard() && (_cryoStormTelegraphTimer > 0f || heroDist < GuardianAggroRadiusMeters))
                        TickGlacialCryoStormHazard(dt);
                    else if (_cryoStormRingGo != null && _cryoStormRingGo.activeSelf && _cryoStormTelegraphTimer <= 0f)
                        _cryoStormRingGo.SetActive(false);
                }
            }
            else if (_cryoStormRingGo != null && _cryoStormRingGo.activeSelf)
            {
                _cryoStormTelegraphTimer = 0f;
                _cryoStormRingGo.SetActive(false);
            }
        }

        private void TickGlacialCryoStormHazard(float dt)
        {
            if (_heroActor == null) return;
            if (_cryoStormTelegraphTimer > 0f)
            {
                _cryoStormTelegraphTimer -= dt;
                if (_cryoStormRingGo != null)
                {
                    _cryoStormRingGo.SetActive(true);
                    float d = CryoStormRadiusMeters * 2f;
                    _cryoStormRingGo.transform.position = _cryoStormCenter + Vector3.up * 0.16f;
                    _cryoStormRingGo.transform.localScale = new Vector3(d, 1f, d);
                    if (_cryoStormRingMat != null)
                    {
                        float pulse = 0.52f + 0.36f * Mathf.Abs(Mathf.Sin(_sceneClock * 10f));
                        SetTransparentColor(_cryoStormRingMat, new Color(0.56f, 0.94f, 1.00f, pulse));
                    }
                }
                if (_cryoStormTelegraphTimer <= 0f)
                {
                    _cryoStormTelegraphTimer = 0f;
                    _cryoStormCooldownTimer = CryoStormIntervalSec;
                    if (_cryoStormRingGo != null) _cryoStormRingGo.SetActive(false);
                    Vector2 delta = new Vector2(_heroActor.position.x - _cryoStormCenter.x, _heroActor.position.z - _cryoStormCenter.z);
                    if (delta.magnitude <= CryoStormRadiusMeters)
                    {
                        float mult = _guardBuffTimer > 0f ? 0.25f : 1.0f;
                        int dmg = Mathf.Max(5, Mathf.RoundToInt(_guardianAtk * 0.42f * mult));
                        HeroResonance = Mathf.Max(0, HeroResonance - dmg);
                        if (dmg > 0)
                            _session?.NotifyHeroDamagedAndRollMountKnockOff(dmg, Mathf.Max(1, HeroMaxResonance), allowKnockOff: HeroResonance > 0);
                        if (HeroResonance <= 0)
                        {
                            HandleHeroDefeatReset();
                            return;
                        }
                        SetStatus(
                            "secret.status_cryo_hit_fmt",
                            "Tempestade Criogênica atingiu você ({0} dano)!",
                            "Cryo Storm struck you ({0} damage)!",
                            dmg);
                    }
                    else
                    {
                        SetStatus(
                            "secret.status_cryo_dodged",
                            "Esquiva da Tempestade Criogênica!",
                            "Dodged the Cryo Storm!");
                    }
                }
                return;
            }

            _cryoStormCooldownTimer -= dt;
            if (_cryoStormCooldownTimer <= 0f)
            {
                float fy = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, _heroActor.position.x, _heroActor.position.z);
                _cryoStormCenter = new Vector3(_heroActor.position.x, fy, _heroActor.position.z);
                _cryoStormTelegraphTimer = CryoStormTelegraphSec;
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.MagicCast, 0.55f);
                ShowToast(ConquestLocalization.T(
                    "hazard.cryo_storm",
                    "[PERIGO DE BIOMA] Tempestade Criogênica iminente! Saia do círculo glacial.",
                    "[BIOME HAZARD] Cryo Storm incoming! Exit the glacial ring."), 2.4f);
            }
        }

        private void HandleHeroDefeatReset()
        {
            if (CurrentSpec == null) return;

            ClearMapWalkTarget();
            // Derrota real: reseta o Guardião, recua o herói à entrada e concede breve janela de recuperação/invulnerabilidade.
            GuardianHp = GuardianMaxHp;
            HeroResonance = HeroMaxResonance;
            _strikeCd = 0f;
            _burstCd = 0f;
            _guardCd = 0f;
            _guardBuffTimer = 0f;
            _guardianTelegraphTimer = 0f;
            _guardianHitFlashTimer = 0f;
            _guardianAttackTimer = GuardianAttackIntervalSec;
            _cryoStormCooldownTimer = CryoStormIntervalSec * 0.7f;
            _cryoStormTelegraphTimer = 0f;
            _lastCombatTime = -999f;
            _recoveryInvulnTimer = DefeatRecoveryInvulnSec;
            _session?.ClearMountCombatLock();

            if (_guardianTelegraphRingGo != null) _guardianTelegraphRingGo.SetActive(false);
            if (_guardianTelegraphFillGo != null) _guardianTelegraphFillGo.SetActive(false);
            if (_guardianHitRingGo != null) _guardianHitRingGo.SetActive(false);
            if (_cryoStormRingGo != null) _cryoStormRingGo.SetActive(false);
            if (_guardianGo != null)
            {
                float guardianY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.GuardianX, CurrentSpec.GuardianZ);
                _guardianGo.transform.position = new Vector3(CurrentSpec.GuardianX, guardianY, CurrentSpec.GuardianZ);
                _guardianGo.transform.localScale = Vector3.one;
            }

            if (_heroActor != null)
            {
                float sy = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.SpawnX, CurrentSpec.SpawnZ);
                _floorY = sy;
                float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
                _heroActor.position = new Vector3(CurrentSpec.SpawnX, sy + footOff, CurrentSpec.SpawnZ);
                if (_guardianGo != null)
                {
                    Vector3 toward = _guardianGo.transform.position - _heroActor.position;
                    toward.y = 0f;
                    if (toward.sqrMagnitude > 0.01f)
                        _heroActor.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
                }
            }

            SetStatus(
                "secret.status_recovery_invuln",
                "Recuperando na entrada. Aproxime-se quando pronto.",
                "Recovering at the entrance. Approach when ready.");
            ShowToast(ConquestLocalization.T(
                "secret.status_defeated_reset",
                "Ressonância esgotada! Repelido para a entrada; o Guardião se recuperou.",
                "Resonance depleted! Repelled to the entrance; the Guardian recovered."), 4.2f);
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.TimeLoopRewind, 0.85f);
            _minimap?.InvalidateLandmarks();
        }

        private void TickCameraOrbitInput()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            bool pointerBlocked = UIInputBlocker.IsWorldPointerBlocked;
            if (mouse.rightButton.isPressed && !pointerBlocked)
            {
                Vector2 pos = mouse.position.ReadValue();
                if (_orbitDragging)
                {
                    Vector2 d = pos - _lastPointer;
                    OrbitYawDegrees += d.x * 0.24f;
                    OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - d.y * 0.18f, 8f, 60f);
                }
                _orbitDragging = true;
                _lastPointer = pos;
            }
            else _orbitDragging = false;

            if (!KharDunHudMinimap.PointerCapturesScroll && !pointerBlocked)
            {
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f)
                    OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - s * 0.012f, 5.5f, 22f);
            }
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            if (_heroActor == null || CurrentSpec == null) return false;
            if (_modalOpen || _conquestLaunched || SquadBattleLauncher.IsActive || UIInputBlocker.IsModalOpen) return false;
            if (_gameplayUi != null && (_gameplayUi.IsGameplayMenuOpen() || _gameplayUi.IsSettingsOpen())) return false;

            WalkGridNavGraph nav = _minimapSource != null ? _minimapSource.Nav : null;
            if (nav == null) return false;
            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                nav,
                worldX,
                worldZ,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                out float resolvedX,
                out float resolvedZ))
            {
                return false;
            }

            _mapWalkPath.Clear();
            bool hasPath = nav.FindPathWorld(
                _heroActor.position.x,
                _heroActor.position.z,
                resolvedX,
                resolvedZ,
                _mapWalkPath,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells);

            if (!hasPath || _mapWalkPath.Count == 0)
            {
                _mapWalkPath.Clear();
                nav.WorldToCell(resolvedX, resolvedZ, out int gx, out int gy);
                float ry = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, resolvedX, resolvedZ);
                _mapWalkPath.Add(new NavPoint(resolvedX, ry, resolvedZ, gx, gy));
            }

            _mapWalkIndex = 0;
            while (_mapWalkIndex < _mapWalkPath.Count - 1)
            {
                NavPoint wp = _mapWalkPath[_mapWalkIndex];
                if (!MapDoubleClickWalkRules.HasArrivedXZ(
                    _heroActor.position.x,
                    _heroActor.position.z,
                    wp.X,
                    wp.Z,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                {
                    break;
                }
                _mapWalkIndex++;
            }

            _mapWalkDestX = resolvedX;
            _mapWalkDestZ = resolvedZ;
            _mapWalkStuckTimer = 0f;
            _hasMapWalkTarget = true;

            if (MapDoubleClickWalkRules.HasArrivedXZ(
                _heroActor.position.x,
                _heroActor.position.z,
                _mapWalkDestX,
                _mapWalkDestZ,
                MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkTarget();
            }
            return true;
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (_hasMapWalkTarget)
            {
                worldX = _mapWalkDestX;
                worldZ = _mapWalkDestZ;
                return true;
            }
            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        private void ClearMapWalkTarget()
        {
            _hasMapWalkTarget = false;
            _mapWalkPath.Clear();
            _mapWalkIndex = 0;
            _mapWalkDestX = 0f;
            _mapWalkDestZ = 0f;
            _mapWalkStuckTimer = 0f;
        }

        private Vector3 ComputeMapWalkWishDirection(Vector3 cur)
        {
            if (!_hasMapWalkTarget) return Vector3.zero;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                cur.x,
                cur.z,
                _mapWalkDestX,
                _mapWalkDestZ,
                MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkTarget();
                return Vector3.zero;
            }

            while (_mapWalkIndex < _mapWalkPath.Count - 1)
            {
                NavPoint wp = _mapWalkPath[_mapWalkIndex];
                if (!MapDoubleClickWalkRules.HasArrivedXZ(
                    cur.x,
                    cur.z,
                    wp.X,
                    wp.Z,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                {
                    break;
                }
                _mapWalkIndex++;
            }

            float targetX = _mapWalkIndex < _mapWalkPath.Count - 1
                ? _mapWalkPath[_mapWalkIndex].X
                : _mapWalkDestX;
            float targetZ = _mapWalkIndex < _mapWalkPath.Count - 1
                ? _mapWalkPath[_mapWalkIndex].Z
                : _mapWalkDestZ;

            float dx = targetX - cur.x;
            float dz = targetZ - cur.z;
            float sqr = dx * dx + dz * dz;
            if (sqr < 1e-6f)
            {
                ClearMapWalkTarget();
                return Vector3.zero;
            }
            float inv = 1f / Mathf.Sqrt(sqr);
            return new Vector3(dx * inv, 0f, dz * inv);
        }

        private void TickLocomotion(float dt)
        {
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();
            bool isMounted = _session != null && _session.IsMounted && _session.ActiveMountSpeedMetersPerSec > 0.01f;
            bool isFlying = isMounted && _session.ActiveMountMode == MountTravelMode.Flight;
            float speed = isMounted
                ? TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(false, false, sprint, 1f, 1f, _session.ActiveMountSpeedMetersPerSec)
                : HeroMoveSpeed * (sprint ? TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier : 1.0f);

            Vector3 cur = _heroActor.position;
            Vector3 wish;
            bool followingMapWalk = false;
            if (move.sqrMagnitude > 0.01f)
            {
                if (_hasMapWalkTarget)
                    ClearMapWalkTarget();
                wish = (Quaternion.Euler(0f, OrbitYawDegrees, 0f) * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMapWalkTarget)
            {
                wish = ComputeMapWalkWishDirection(cur);
                followingMapWalk = wish.sqrMagnitude > 0.001f;
            }
            else
            {
                wish = Vector3.zero;
            }

            if (wish.sqrMagnitude > 0.001f)
            {
                float prevX = cur.x;
                float prevZ = cur.z;
                float stepLen = speed * dt;
                if (followingMapWalk && _mapWalkIndex >= _mapWalkPath.Count - 1)
                {
                    float gdx = _mapWalkDestX - cur.x;
                    float gdz = _mapWalkDestZ - cur.z;
                    float distToGoal = Mathf.Sqrt(gdx * gdx + gdz * gdz);
                    if (distToGoal < stepLen)
                        stepLen = distToGoal;
                }
                float dx = wish.x * stepLen;
                float dz = wish.z * stepLen;
                if (isFlying)
                {
                    float candX = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.x + dx);
                    float candZ = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.z + dz);
                    float flyFloorY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, candX, candZ);
                    cur.x = candX;
                    cur.z = candZ;
                    _floorY = Mathf.Lerp(_floorY, flyFloorY, 1f - Mathf.Exp(-8f * dt));
                }
                else if (TryStepCandidate(cur, cur.x + dx, cur.z + dz, out float nextY))
                { cur.x = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.x + dx); cur.z = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.z + dz); _floorY = nextY; }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepCandidate(cur, cur.x + dx, cur.z, out float yX))
                { cur.x = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.x + dx); _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepCandidate(cur, cur.x, cur.z + dz, out float yZ))
                { cur.z = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.z + dz); _floorY = yZ; }
                else
                {
                    for (int a = 0; a < MoveSlideAnglesDeg.Length; a++)
                    {
                        float rad = MoveSlideAnglesDeg[a] * Mathf.Deg2Rad;
                        float cos = Mathf.Cos(rad);
                        float sin = Mathf.Sin(rad);
                        float scale = Mathf.Max(0.45f, cos) * stepLen;
                        float rx = cur.x + (wish.x * cos - wish.z * sin) * scale;
                        float rz = cur.z + (wish.x * sin + wish.z * cos) * scale;
                        if (TryStepCandidate(cur, rx, rz, out float ry))
                        { cur.x = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, rx); cur.z = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, rz); _floorY = ry; break; }
                    }
                }
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(wish, Vector3.up), 1f - Mathf.Exp(-12f * dt));

                if (followingMapWalk)
                {
                    float movedX = cur.x - prevX;
                    float movedZ = cur.z - prevZ;
                    float movedDist = Mathf.Sqrt(movedX * movedX + movedZ * movedZ);
                    if (movedDist < Mathf.Max(0.0001f, stepLen * 0.2f))
                    {
                        _mapWalkStuckTimer += dt;
                        if (_mapWalkStuckTimer >= 0.65f)
                            ClearMapWalkTarget();
                    }
                    else
                    {
                        _mapWalkStuckTimer = 0f;
                    }

                    if (_hasMapWalkTarget && MapDoubleClickWalkRules.HasArrivedXZ(
                        cur.x,
                        cur.z,
                        _mapWalkDestX,
                        _mapWalkDestZ,
                        MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                    {
                        ClearMapWalkTarget();
                    }
                }
            }
            cur.y = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
            _heroActor.position = cur;
            if (!isMounted)
            {
                var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
                animCtrl?.SetExplorationLocomotion(wish.sqrMagnitude > 0.01f ? (sprint ? 1f : 0.65f) : 0f, sprint, _floorY, dt);
            }
        }

        private bool TryStepCandidate(Vector3 cur, float candX, float candZ, out float floorY)
        {
            float half = Mathf.Max(30f, CurrentSpec.WorldHalfExtentMeters - 12f);
            if (Mathf.Abs(candX) > half || Mathf.Abs(candZ) > half)
            {
                floorY = _floorY;
                return false;
            }
            floorY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, candX, candZ);
            if (Mathf.Abs(floorY - _floorY) > 3.2f) return false;
            _heroIgnoreScratch[0] = _heroActor;
            float sweepY = Mathf.Abs(floorY - _floorY) <= 0.75f ? floorY : _floorY;
            return !CharacterCollisionSweep.IsMoveBlockedBySolid(
                new Vector3(cur.x, _floorY, cur.z),
                new Vector3(candX, floorY, candZ),
                sweepY,
                CharacterCollisionSweep.DefaultRadius,
                CharacterCollisionSweep.DefaultHeight,
                0.75f,
                _heroIgnoreScratch);
        }

        private void TickInteraction(float dt, Keyboard kb)
        {
            _nearestInteractable = null;
            float best = float.MaxValue;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(_heroActor.position, st.transform.position);
                if (d <= st.SearchRadiusMeters && d < best)
                {
                    best = d;
                    _nearestInteractable = st;
                }
            }

            if (_nearestInteractable != null)
            {
                string lbl = GetInteractableLabel(_nearestInteractable);
                _worldPrompt.Tick(
                    MainCamera,
                    _nearestInteractable.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(lbl, false),
                    true,
                    dt);
            }
            else
            {
                _worldPrompt.Hide(dt);
            }

            if (kb != null && kb.fKey.wasPressedThisFrame && _nearestInteractable != null)
                HandleInteractable(_nearestInteractable);
        }

        private void HandleInteractable(SecretPlanetInteractable inter)
        {
            if (inter == null) return;
            switch (inter.Kind)
            {
                case SecretPlanetInteractKind.Altar:
                    TryAttuneAltar();
                    break;
                case SecretPlanetInteractKind.Guardian:
                    if (!GuardianDefeated) PerformStrike();
                    else ShowToast($"{ConquestLocalization.T("secret.guardian_defeated", "Guardião Derrotado", "Guardian Defeated")}: {GetLocalizedGuardianName()}", 2.8f);
                    break;
                case SecretPlanetInteractKind.OrbitalPortal:
                    ReturnToSpaceOrStarMap();
                    break;
                case SecretPlanetInteractKind.ConquestGate:
                    LaunchConquestRts();
                    break;
            }
        }

        // =========================================================================
        // AÇÕES PÚBLICAS DE COMBATE, ALTAR, CONQUISTA RTS E RETORNO AO ESPAÇO
        // =========================================================================
        public bool PerformStrike()
        {
            if (CurrentSpec == null || GuardianDefeated || IsUiBlockingMovement || _strikeCd > 0f) return false;
            if (!IsHeroWithinGuardianRange(StrikeMaxRangeMeters))
            {
                ShowToast(ConquestLocalization.Format(
                    "secret.move_closer_strike_fmt",
                    "Aproxime-se de {0} para golpear (<= {1}m).",
                    "Move closer to {0} to strike (<= {1}m).",
                    GetLocalizedGuardianName(),
                    StrikeMaxRangeMeters.ToString("0")), 2.2f);
                return false;
            }
            _strikeCd = 0.85f;
            ClearMapWalkTarget();
            SpawnStrikeSlashVfx();
            ApplyDamageToGuardian(ComputeHeroDamage(1.0f), false, false);
            return true;
        }

        public bool PerformResonanceBurst()
        {
            if (CurrentSpec == null || GuardianDefeated || IsUiBlockingMovement || _burstCd > 0f) return false;
            if (!IsHeroWithinGuardianRange(BurstMaxRangeMeters))
            {
                ShowToast(ConquestLocalization.Format(
                    "secret.move_closer_burst_fmt",
                    "Aproxime-se de {0} para usar Pulso (<= {1}m).",
                    "Move closer to {0} for Resonance Burst (<= {1}m).",
                    GetLocalizedGuardianName(),
                    BurstMaxRangeMeters.ToString("0")), 2.2f);
                return false;
            }
            _burstCd = 3.8f;
            ClearMapWalkTarget();
            bool interrupted = _guardianTelegraphTimer > 0f;
            if (interrupted)
            {
                _guardianTelegraphTimer = 0f;
                _guardianAttackTimer = GuardianAttackIntervalSec;
            }
            SpawnResonanceBurstVfx(interrupted);
            ApplyDamageToGuardian(ComputeHeroDamage(2.35f), true, interrupted);
            return true;
        }

        private bool IsHeroWithinGuardianRange(float maxDist)
        {
            // Fail-closed: sem ator ou sem Guardião válido, nunca liberar ação de combate à distância.
            if (_heroActor == null || _guardianGo == null) return false;
            return Vector3.Distance(_heroActor.position, _guardianGo.transform.position) <= maxDist;
        }

        private bool IsHeroWithinAltarRange(float maxDist)
        {
            if (_heroActor == null || _altarGo == null) return false;
            return Vector3.Distance(_heroActor.position, _altarGo.transform.position) <= maxDist;
        }

        public bool PerformAegisGuard()
        {
            if (CurrentSpec == null || GuardianDefeated || IsUiBlockingMovement || _guardCd > 0f) return false;
            _guardCd = AegisCooldownSec;
            _guardBuffTimer = AegisBuffDurationSec;
            ClearMapWalkTarget();

            // Cura somente em combate ativo (Guardião telegrafando, danificado ou engajado recentemente).
            bool inActiveCombat = _guardianTelegraphTimer > 0f
                || GuardianHp < GuardianMaxHp
                || (_sceneClock - _lastCombatTime) <= ActiveCombatWindowSec;
            int heal = 0;
            if (inActiveCombat && HeroResonance < HeroMaxResonance)
            {
                heal = Mathf.Max(18, HeroMaxResonance / 8);
                HeroResonance = Mathf.Min(HeroMaxResonance, HeroResonance + heal);
            }

            if (heal > 0)
            {
                SetStatus(
                    "secret.status_aegis_heal_fmt",
                    "Égide ativada (-75% dano por 2.2s | +{0} Ressonância).",
                    "Aegis raised (-75% damage for 2.2s | +{0} Resonance).",
                    heal);
            }
            else
            {
                SetStatus(
                    "secret.status_aegis_shield",
                    "Égide ativada (-75% dano por 2.2s).",
                    "Aegis raised (-75% damage for 2.2s).");
            }
            EnsureAegisShieldVfx();
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.MagicCast, 0.8f);
            return true;
        }

        private int ComputeHeroDamage(float multiplier)
        {
            var leader = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            int atk = leader != null ? Mathf.Max(leader.EffectiveAtk, leader.EffectiveMag) : 45;
            int lv = leader != null ? Mathf.Max(1, leader.Level) : 12;
            return Mathf.Max(22, Mathf.RoundToInt(Mathf.Max(34f, atk * 1.45f + lv * 4.5f) * multiplier));
        }

        private void ApplyDamageToGuardian(int dmg, bool isBurst, bool interrupted)
        {
            _lastCombatTime = _sceneClock;
            if (dmg > 0)
                _session?.NotifyHeroEnteredCombat();
            GuardianHp = Mathf.Max(0, GuardianHp - Mathf.Max(1, dmg));
            _guardianHitFlashTimer = 0.28f;
            GameAudioManager.Instance?.PlaySfx(isBurst ? GameSfxKind.SkillchainBurst : GameSfxKind.SwordSlash, 0.9f);
            string guardianSfxId = PlanetDiscover.Core.Audio.MysticAudioCatalog.ResolveSecretGuardianIdForPlanet(CurrentSpec.PlanetId);
            Vector3 guardianPos = _guardianGo != null ? _guardianGo.transform.position : transform.position;
            if (GuardianHp > 0)
                MysticAudioRuntimeService.PlayMonster(guardianSfxId, PlanetDiscover.Core.Audio.MysticMonsterAction.Hurt, guardianPos, 0.85f);

            string guardianName = GetLocalizedGuardianName();
            if (GuardianHp <= 0)
            {
                GuardianDefeated = true;
                RemoveGuardianInteractable();
                _minimap?.InvalidateLandmarks();
                MysticAudioRuntimeService.PlayMonster(guardianSfxId, PlanetDiscover.Core.Audio.MysticMonsterAction.Death, guardianPos, 1.0f);
                string lootToast = null;
                bool firstDefeat = _session == null || _session.MarkSecretPlanetGuardianDefeated(CurrentSpec.PlanetId);
                if (firstDefeat)
                {
                    lootToast = GrantGuardianRewards();
                    _session?.SaveActiveCampaignDirect();
                }
                if (_guardianTelegraphRingGo != null) _guardianTelegraphRingGo.SetActive(false);
                if (_guardianTelegraphFillGo != null) _guardianTelegraphFillGo.SetActive(false);
                if (_guardianHitRingGo != null) _guardianHitRingGo.SetActive(false);
                _cryoStormTelegraphTimer = 0f;
                if (_cryoStormRingGo != null) _cryoStormRingGo.SetActive(false);
                if (_guardianGo != null)
                    _guardianGo.transform.localScale = Vector3.one * 0.72f;
                SetStatus(
                    "secret.status_guardian_defeated_fmt",
                    "{0} derrotado! Interaja com {1} [F].",
                    "{0} defeated! Interact with {1} [F].",
                    guardianName,
                    GetLocalizedAltarTitle());
                string defeatToast = ResolveStatusText();
                if (!string.IsNullOrEmpty(lootToast))
                    ShowToast($"{defeatToast} | {lootToast}", 5.2f);
                else
                    ShowToast(defeatToast, 4.4f);
            }
            else if (interrupted)
            {
                SetStatus(
                    "secret.status_interrupted_fmt",
                    "Ressonância interrompeu o pulso! (-{0} HP)",
                    "Resonance Burst interrupted the surge! (-{0} HP)",
                    dmg);
            }
            else if (isBurst)
            {
                SetStatus(
                    "secret.status_burst_hit_fmt",
                    "Ressonância Cósmica atingiu {0}: -{1} HP.",
                    "Cosmic Resonance hit {0}: -{1} HP.",
                    guardianName,
                    dmg);
            }
            else
            {
                SetStatus(
                    "secret.status_strike_hit_fmt",
                    "Golpe atingiu {0}: -{1} HP.",
                    "Strike hit {0}: -{1} HP.",
                    guardianName,
                    dmg);
            }
        }

        private void RemoveGuardianInteractable()
        {
            for (int i = _interactables.Count - 1; i >= 0; i--)
            {
                var st = _interactables[i];
                if (st == null || st.Kind == SecretPlanetInteractKind.Guardian)
                {
                    if (st != null)
                    {
                        st.enabled = false;
                        if (_nearestInteractable == st)
                            _nearestInteractable = null;
                    }
                    _interactables.RemoveAt(i);
                }
            }
        }

        private string GrantGuardianRewards()
        {
            if (_guardianRewardsGranted || _session == null || CurrentSpec == null) return null;
            _guardianRewardsGranted = true;

            var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(_guardianLevel, MonsterCombatRank.UniqueBoss);
            if (_session.Inventory != null)
                _session.Inventory.Gold += Mathf.Max(CurrentSpec.RewardSovereigns / 2, snap.SovereignsReward);
            _session.CrystalDust += Mathf.Max(CurrentSpec.RewardCrystalDust / 2, snap.CrystalDustReward);

            int xpAward = Mathf.Max(CurrentSpec.RewardXp, snap.XpReward);
            int jpAward = Mathf.Max(CurrentSpec.RewardJobPoints, snap.JobPointsReward);
            if (_session.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u != null && u.IsAlive)
                        ExperienceSystem.AwardExperience(u, xpAward, jpAward, null);
                }
            }

            string lootToast = null;
            var leader = _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            double luck = KillDropRules.ResolveLuckMultiplier(leader, leader);
            var rng = _session.Rng ?? new System.Random();
            string guardianSpeciesId = string.Equals(CurrentSpec.PlanetId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase)
                ? "secret_sanctum_guardian"
                : PlanetDiscover.Core.Audio.MysticAudioCatalog.ResolveSecretGuardianIdForPlanet(CurrentSpec.PlanetId);
            var drops = SpaceLootDropSystem.RollSpaceKillLoot(
                SpaceLootSourceKind.SanctuaryGuardian,
                guardianSpeciesId,
                CurrentSpec.PlanetId,
                _guardianLevel,
                isElite: true,
                isBoss: true,
                rng: rng,
                luckMultiplier: luck);
            if (drops != null && drops.Count > 0)
            {
                var lootResult = _session.GrantSpaceLootDirectToBackpack(drops, notifyStateChanged: false);
                if (lootResult != null && (lootResult.TotalAddedToBackpack > 0 || lootResult.TotalRoutedToOverflow > 0))
                {
                    MysticAudioRuntimeService.PlayGeneral("world_item_pickup", Vector3.zero, 0.42f, is2D: true, pitchJitter: 0.03f);
                    lootToast = SpaceLootLocalizationCatalog.FormatLootSummaryToast(
                        LocalizationCatalog.ActiveLanguage,
                        lootResult.TotalAddedToBackpack,
                        lootResult.TotalRoutedToOverflow);
                }
            }

            _session.NotifyStateChanged();
            return lootToast;
        }

        public bool TryAttuneAltar()
        {
            if (CurrentSpec == null || IsUiBlockingMovement) return false;
            if (!GuardianDefeated)
            {
                string blockMsg = ConquestLocalization.Format(
                    "secret.guardian_blocks_altar_fmt",
                    "{0} bloqueia o altar. Derrote o Guardião primeiro.",
                    "{0} blocks the altar. Defeat the Guardian first.",
                    GetLocalizedGuardianName());
                ShowToast(blockMsg, 3.6f);
                return false;
            }
            if (!IsHeroWithinAltarRange(AltarMaxRangeMeters))
            {
                ShowToast(ConquestLocalization.Format(
                    "secret.move_closer_altar_fmt",
                    "Aproxime-se do altar para sintonizar (<= {0}m).",
                    "Move closer to the altar to attune (<= {0}m).",
                    AltarMaxRangeMeters.ToString("0")), 2.6f);
                return false;
            }

            bool wasClaimed = AltarClaimed;
            bool classAlreadyUnlocked = false;
            bool newlyUnlockedClass = false;
            bool newlyClaimedRelic = false;
            if (!string.IsNullOrEmpty(CurrentSpec.UnlocksArcanaClassId) && _session != null)
            {
                if (_session.SideQuests != null)
                {
                    classAlreadyUnlocked = _session.SideQuests.IsClassUnlocked(CurrentSpec.UnlocksArcanaClassId);
                    newlyUnlockedClass = _session.SideQuests.UnlockClass(CurrentSpec.UnlocksArcanaClassId);
                }

                // Desbloqueia o Job core real da classe arcana em TODOS os herois elegiveis (party + reserva!)
                var arcanaDef = AetherChroniclesCatalog.GetClass(CurrentSpec.UnlocksArcanaClassId)
                    ?? (string.Equals(CurrentSpec.UnlocksArcanaClassId, SpecialCosmicMageClassSystem.ClassId, StringComparison.OrdinalIgnoreCase)
                        ? SpecialCosmicMageClassSystem.BuildClassDefinition()
                        : null);
                if (arcanaDef != null)
                {
                    JobType mappedJob = arcanaDef.MappedCoreJob;
                    var allRoster = _session.GetAllRosterUnits();
                    for (int i = 0; i < allRoster.Count; i++)
                    {
                        var hero = allRoster[i];
                        if (hero != null && hero.StudiedUnlockedJobs != null && !hero.StudiedUnlockedJobs.Contains(mappedJob))
                            hero.StudiedUnlockedJobs.Add(mappedJob);
                    }
                }
            }

            if (_session != null && !_session.HasClaimedSecretPlanetRelic(CurrentSpec.PlanetId))
            {
                newlyClaimedRelic = _session.MarkSecretPlanetRelicClaimed(CurrentSpec.PlanetId);
                if (newlyClaimedRelic)
                {
                    if (_session.Inventory != null)
                        _session.Inventory.Gold += CurrentSpec.RewardSovereigns;
                    _session.CrystalDust += CurrentSpec.RewardCrystalDust;
                    if (_session.ResourceMine != null)
                    {
                        _session.ResourceMine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, CurrentSpec.RewardMetals, _session.Inventory);
                        _session.ResourceMine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, CurrentSpec.RewardMinerals, _session.Inventory);
                        _session.ResourceMine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, CurrentSpec.RewardOrganicMatter, _session.Inventory);
                    }
                }
            }

            bool newlyGranted = newlyClaimedRelic || newlyUnlockedClass;
            AltarClaimed = true;
            _session?.NotifyStateChanged();
            if (newlyGranted || !wasClaimed)
                _session?.SaveActiveCampaignDirect();
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.LevelUp, 1.0f);

            string title = GetLocalizedAltarTitle();
            string desc = GetLocalizedAltarDescription();
            string reward = GetLocalizedRewardTitle();
            string header = newlyGranted
                ? ConquestLocalization.Format("secret.reward_unlocked_fmt", "Recompensa Desbloqueada: {0}", "Reward Claimed: {0}", reward)
                : $"{ConquestLocalization.T("secret.relic_claimed", "Relíquia Reivindicada", "Relic Claimed")}: {reward}";
            if (newlyClaimedRelic)
            {
                string relicBreakdown = ConquestLocalization.Format(
                    "secret.relic_reward_breakdown_fmt",
                    "Recompensa da Relíquia: +{0:N0} SOB | +{1} Pó | +{2} Metais | +{3} Minerais | +{4} Orgânicos.",
                    "Relic Reward: +{0:N0} SOB | +{1} Dust | +{2} Metals | +{3} Minerals | +{4} Organic.",
                    CurrentSpec.RewardSovereigns,
                    CurrentSpec.RewardCrystalDust,
                    CurrentSpec.RewardMetals,
                    CurrentSpec.RewardMinerals,
                    CurrentSpec.RewardOrganicMatter);
                header = $"{header}\n{relicBreakdown}";
            }
            if (!string.IsNullOrEmpty(CurrentSpec.UnlocksArcanaClassId))
            {
                string classNote = newlyUnlockedClass
                    ? ConquestLocalization.T("secret.class_unlocked_now", "Classe secreta desbloqueada! Disponível em Profissões.", "Secret class unlocked! Available in Professions.")
                    : (classAlreadyUnlocked
                        ? ConquestLocalization.T("secret.class_already_unlocked", "Classe secreta já desbloqueada para o seu grupo.", "Secret class already unlocked for your party.")
                        : string.Empty);
                if (!string.IsNullOrEmpty(classNote))
                    header = $"{header}\n{classNote}";
            }

            var buttons = new List<(string Label, string IconPath, Action OnClick)>();
            if (!string.IsNullOrEmpty(CurrentSpec.UnlocksArcanaClassId))
            {
                buttons.Add((ConquestLocalization.T("secret.open_professions", "Abrir Profissões", "Open Professions"), AltarIconPath, () =>
                {
                    CloseModal();
                    _gameplayUi?.ToggleCharacterTab(_session, CharacterModalTab.Professions);
                }));
            }
            if (CurrentSpec.SupportsPlanetaryConquestRts)
            {
                string rtsBtnLabel = IsCurrentPlanetConquered()
                    ? $"{ConquestLocalization.T("modal.conquered", "CONQUISTADO", "CONQUERED")} / {ConquestLocalization.T("modal.rematch", "Revanche", "Rematch")}"
                    : ConquestLocalization.T("secret.enter_rts", "Entrar em Batalha RTS", "Enter RTS Battle");
                buttons.Add((rtsBtnLabel, ConquestIconPath, () =>
                {
                    if (!_conquestLaunched && !SquadBattleLauncher.IsActive)
                        LaunchConquestRts();
                    else
                        CloseModal();
                }));
            }
            buttons.Add((ConquestLocalization.T("modal.return_star_map", "Voltar ao Mapa Estelar", "Return to Star Map"), PortalIconPath, () =>
            {
                CloseModal();
                ReturnToSpaceOrStarMap();
            }));

            OpenDedicatedModal(title, $"{desc}\n\n{header}", buttons);
            return true;
        }

        public void LaunchConquestRts()
        {
            if (CurrentSpec == null || !CurrentSpec.SupportsPlanetaryConquestRts)
            {
                ShowToast(ConquestLocalization.T(
                    "secret.no_rts_theater",
                    "Este santuário secreto não possui teatro de Conquista RTS.",
                    "This secret sanctuary is not a planetary RTS conquest theater."), 3.2f);
                return;
            }
            if (_conquestLaunched || SquadBattleLauncher.IsActive)
                return;

            ClearMapWalkTarget();
            GameCursorTheme.SetUiPointerRequired(ModalOwnerKey, true);
            CloseModal(releaseCursorIfIdle: false);
            PlanetNode planet = _session?.Galaxy?.GetPlanetOrSecret(CurrentSpec.PlanetId);
            if (planet == null)
            {
                planet = new PlanetNode
                {
                    PlanetId = CurrentSpec.PlanetId,
                    Name = GetLocalizedPlanetName(),
                    Biome = CurrentSpec.Biome,
                    DangerLevel = Mathf.Clamp(CurrentSpec.PlanetTier, 1, 4),
                    RequiredMinLevel = Mathf.Max(1, CurrentSpec.RequiredMinLevel > 0 ? CurrentSpec.RequiredMinLevel : CurrentSpec.GuardianRecommendedLevel)
                };
            }

            string capturedPlanetId = CurrentSpec.PlanetId;
            int capturedTier = CurrentSpec.PlanetTier;
            var modal = PlanetaryConquestBriefingModalView.GetOrCreate(transform);
            _conquestBriefingModal = modal;
            modal.Show(
                _session,
                planet,
                onLaunch: (pid, diff) =>
                {
                    if (this == null || CurrentSpec == null) return;
                    if (_conquestLaunched || SquadBattleLauncher.IsActive) return;

                    string targetPlanetId = !string.IsNullOrWhiteSpace(pid) ? pid : capturedPlanetId;
                    SyncLiveHeroPoseToSession(_session);
                    if (Application.isPlaying)
                        _session?.SaveActiveCampaignDirect();

                    _conquestLaunched = true;
                    GameCursorTheme.SetUiPointerRequired(ModalOwnerKey, true);
                    bool launched = SquadBattleLauncher.LaunchPlanetaryConquest(
                        _session,
                        targetPlanetId,
                        GetLocalizedPlanetName(),
                        capturedTier,
                        diff,
                        onComplete: victory =>
                        {
                            if (this == null) return;
                            _conquestLaunched = false;
                            SyncCursorOwnership();
                            if (victory)
                            {
                                _conquestVictoryShown = true;
                                _session?.NotifyStateChanged();
                                RefreshConquestGateVisualAndLabels();
                                _minimap?.InvalidateLandmarks();
                                RefreshHud(0f);
                                string banner = ConquestLocalization.T("secret.conquered_banner", "Planeta Secreto Conquistado", "Secret Planet Conquered");
                                string victoryLbl = ConquestLocalization.T("modal.victory", "VITÓRIA", "VICTORY");
                                ShowToast($"{victoryLbl}! {banner}: {GetLocalizedPlanetName()}", 5.0f);
                            }
                            else
                            {
                                RefreshConquestGateVisualAndLabels();
                                _minimap?.InvalidateLandmarks();
                                RefreshHud(0f);
                                ShowToast(ConquestLocalization.T(
                                    "secret.returned_from_conquest",
                                    "Retornou da Conquista Planetária.",
                                    "Returned from planetary conquest."), 4.0f);
                            }
                        },
                        onRefreshAfterConquest: _ =>
                        {
                            if (this == null) return;
                            if (!SquadBattleLauncher.IsActive)
                                _conquestLaunched = false;
                            SyncCursorOwnership();
                            RefreshConquestGateVisualAndLabels();
                            _minimap?.InvalidateLandmarks();
                            RefreshHud(0f);
                        },
                        onSaveGame: () =>
                        {
                            if (Application.isPlaying)
                                _session?.SaveActiveCampaignDirect();
                        },
                        onShowToast: (msg, _, dur) => ShowToast(msg, dur));

                    if (!launched || !SquadBattleLauncher.IsActive)
                    {
                        _conquestLaunched = false;
                        SyncCursorOwnership();
                    }
                },
                onClose: () =>
                {
                    if (_conquestBriefingModal == modal)
                        _conquestBriefingModal = null;
                    if (!SquadBattleLauncher.IsActive)
                        _conquestLaunched = false;
                    SyncCursorOwnership();
                });
            SyncCursorOwnership();
        }

        public void ReturnToSpaceOrStarMap()
        {
            ClearMapWalkTarget();
            CloseModal(releaseCursorIfIdle: false);
            _conquestLaunched = false;
            if (_conquestBriefingModal != null)
            {
                if (_conquestBriefingModal.IsOpen)
                    _conquestBriefingModal.Close();
                _conquestBriefingModal = null;
            }
            GameCursorTheme.SetUiPointerRequired(ModalOwnerKey, false);
            if (_session != null)
            {
                SyncLiveHeroPoseToSession(_session);
                if (Application.isPlaying)
                    _session.SaveActiveCampaignDirect();
                _session.LaunchIntoSpaceFlight3D();
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
                GameBootstrapController.PendingCrossScenePlanetResume = true;
                GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = true;
            }
            if (Application.isPlaying)
            {
                if (!MapTransitionLoadingController.TransitionToScene("PlanetDiscover", "cosmic_universe_map", _session))
                {
                    if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                        SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
                }
            }
        }

        internal void CollectMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;
            bool conquered = IsCurrentPlanetConquered();
            for (int i = 0; i < _interactables.Count; i++)
            {
                var st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                Vector3 p = st.transform.position;
                switch (st.Kind)
                {
                    case SecretPlanetInteractKind.Altar:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = ConquestLocalization.T("secret.altar_label", "ALTAR", "ALTAR"), AlwaysVisible = true });
                        break;
                    case SecretPlanetInteractKind.Guardian:
                        if (!GuardianDefeated)
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Enemy, WorldX = p.x, WorldZ = p.z, Label = ConquestLocalization.T("secret.guardian", "Guardião", "Guardian").ToUpperInvariant(), AlwaysVisible = true });
                        break;
                    case SecretPlanetInteractKind.OrbitalPortal:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = ConquestLocalization.T("secret.orbital_portal", "Portal Orbital", "Orbital Portal"), AlwaysVisible = true });
                        break;
                    case SecretPlanetInteractKind.ConquestGate:
                        into.Add(new KharDunHudMinimap.Marker
                        {
                            Kind = conquered ? KharDunHudMinimap.MarkerKind.Base : KharDunHudMinimap.MarkerKind.Mission,
                            WorldX = p.x,
                            WorldZ = p.z,
                            Label = conquered ? ConquestLocalization.T("modal.conquered", "CONQUISTADO", "CONQUERED") : ConquestLocalization.T("secret.rts_label", "RTS", "RTS"),
                            AlwaysVisible = true
                        });
                        break;
                }
            }
        }

        // =========================================================================
        // HUD CÓSMICO ZERO-EMOJI + MINIMAPA + MODAIS DEDICADOS
        // =========================================================================
        private void ClearHud()
        {
            CloseModal();
            _worldPrompt.Dispose();
            if (_minimap != null)
            {
                DestroySafe(_minimap.gameObject);
                _minimap = null;
            }
            if (_hudCanvas != null)
            {
                DestroySafe(_hudCanvas.gameObject);
                _hudCanvas = null;
            }
            _minimapSource = null;
            _zoneBannerText = null;
            _zoneSubText = null;
            _guardianPanelGo = null;
            _guardianPortraitImg = null;
            _guardianNameText = null;
            _guardianHpText = null;
            _guardianHpFill = null;
            _heroResonanceText = null;
            _heroResonanceFill = null;
            _guardianTelegraphBarFill = null;
            _guardianTelegraphText = null;
            _combatStatusText = null;
            _strikeBtn = null;
            _strikeBtnTxt = null;
            _burstBtn = null;
            _burstBtnTxt = null;
            _guardBtn = null;
            _guardBtnTxt = null;
            _professionsBtn = null;
            _professionsBtnTxt = null;
            _returnSpaceBtnTxt = null;
            _conquestBtn = null;
            _conquestBtnTxt = null;
            _conquestBtnBgImg = null;
            _toastRootGo = null;
            _toastText = null;
            _toastTimer = 0f;
        }

        private void BuildHud()
        {
            ClearHud();
            var canvasGo = new GameObject($"SecretPlanetHud_{CurrentSpec.SceneName}");
            canvasGo.transform.SetParent(transform, false);
            _hudCanvas = canvasGo.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 100;
            canvasGo.AddComponent<GraphicRaycaster>();
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _hudFont = PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Banner superior central
            var banner = new GameObject("ZoneBanner", typeof(RectTransform));
            banner.transform.SetParent(canvasGo.transform, false);
            var brt = banner.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f); brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -34f); brt.sizeDelta = new Vector2(680f, 58f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 18, TextAnchor.MiddleCenter,
                ToColor(CurrentSpec.SecondaryAccentColor), new Vector2(0f, 9f), new Vector2(640f, 28f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = GetLocalizedPlanetName().ToUpperInvariant();
            _zoneSubText = CreateUiText("ZoneSubtitle", banner.transform, _hudFont, 12, TextAnchor.MiddleCenter,
                new Color(0.86f, 0.90f, 0.98f), new Vector2(0f, -13f), new Vector2(640f, 20f));
            _zoneSubText.text = GetLocalizedPlanetSubtitle();

            // Painel do Guardião (topo central livre de HeroCard/Minimap/QuestRail/NavBar em 720p..21:9)
            _guardianPanelGo = new GameObject("GuardianPanel", typeof(RectTransform));
            _guardianPanelGo.transform.SetParent(canvasGo.transform, false);
            var grt = _guardianPanelGo.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(0.5f, 1f); grt.anchorMax = new Vector2(0.5f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.anchoredPosition = new Vector2(0f, -74f); grt.sizeDelta = new Vector2(480f, 174f);
            CosmicOrnateGraphic.Create(_guardianPanelGo.transform, "GuardianFrame", CosmicOrnateStyle.Card, 6f);

            // Retrato do Guardiao (a esquerda do cabecalho de combate; filhos usam anchor padrao (0.5,0.5), y=+87 topo .. -87 base)
            var portraitFrame = new GameObject("GuardianPortraitHud", typeof(RectTransform), typeof(Image));
            portraitFrame.transform.SetParent(_guardianPanelGo.transform, false);
            var hpRt = portraitFrame.GetComponent<RectTransform>();
            hpRt.anchoredPosition = new Vector2(-186f, 29f);
            hpRt.sizeDelta = new Vector2(76f, 88f);
            portraitFrame.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.16f, 0.94f);
            var hudPortTex = Resources.Load<Texture2D>(ResolveGuardianPortraitPath());
            if (hudPortTex != null)
            {
                var pGo = new GameObject("Img", typeof(RectTransform), typeof(Image));
                pGo.transform.SetParent(portraitFrame.transform, false);
                var pRt = pGo.GetComponent<RectTransform>();
                pRt.anchorMin = Vector2.zero; pRt.anchorMax = Vector2.one;
                pRt.offsetMin = new Vector2(3f, 3f); pRt.offsetMax = new Vector2(-3f, -3f);
                _guardianPortraitImg = pGo.GetComponent<Image>();
                _guardianPortraitImg.sprite = GetOrCreateSprite(hudPortTex);
                _guardianPortraitImg.preserveAspect = true;
                _guardianPortraitImg.raycastTarget = false;
            }
            ApplySlicedFrameOverlay(portraitFrame.transform, CardSlotFallbackPath, 38f, -2f);

            _guardianNameText = CreateUiText("GuardianName", _guardianPanelGo.transform, _hudFont, 14, TextAnchor.MiddleLeft,
                ToColor(CurrentSpec.AccentColor), new Vector2(45f, 63f), new Vector2(358f, 24f));
            _guardianNameText.fontStyle = FontStyle.Bold;

            _guardianHpFill = CreateBar(_guardianPanelGo.transform, "GuardianHpBar", new Vector2(45f, 37f), new Vector2(358f, 18f),
                new Color(0.16f, 0.06f, 0.12f, 0.94f), new Color(0.92f, 0.24f, 0.36f, 1f), out _guardianHpText);

            _heroResonanceFill = CreateBar(_guardianPanelGo.transform, "HeroResonanceBar", new Vector2(45f, 14f), new Vector2(358f, 16f),
                new Color(0.06f, 0.12f, 0.22f, 0.94f), new Color(0.24f, 0.80f, 1.00f, 1f), out _heroResonanceText);

            _guardianTelegraphBarFill = CreateBar(_guardianPanelGo.transform, "GuardianTelegraphBar", new Vector2(45f, -9f), new Vector2(358f, 20f),
                new Color(0.10f, 0.08f, 0.15f, 0.95f), new Color(0.95f, 0.28f, 0.18f, 1f), out _guardianTelegraphText);

            _combatStatusText = CreateUiText("CombatStatus", _guardianPanelGo.transform, _hudFont, 11, TextAnchor.MiddleCenter,
                new Color(0.92f, 0.94f, 0.98f), new Vector2(0f, -32f), new Vector2(448f, 18f));

            _strikeBtn = CreateIconButton(_guardianPanelGo.transform, "BtnStrike", StrikeIconPath, FallbackStrikeIconPath,
                ConquestLocalization.T("secret.btn_strike", "[ESP] Golpe", "[SPC] Strike"), new Vector2(-153f, -61f), new Vector2(142f, 32f), () => PerformStrike(), out _strikeBtnTxt);
            _burstBtn = CreateIconButton(_guardianPanelGo.transform, "BtnBurst", BurstIconPath, FallbackSpinIconPath,
                ConquestLocalization.T("secret.btn_burst", "[E] Pulso", "[E] Burst"), new Vector2(0f, -61f), new Vector2(142f, 32f), () => PerformResonanceBurst(), out _burstBtnTxt);
            _guardBtn = CreateIconButton(_guardianPanelGo.transform, "BtnGuard", AegisIconPath, FallbackReturnIconPath,
                ConquestLocalization.T("secret.btn_aegis", "[Q] Égide", "[Q] Aegis"), new Vector2(153f, -61f), new Vector2(142f, 32f), () => PerformAegisGuard(), out _guardBtnTxt);
            _guardianPanelGo.SetActive(false);

            // Barra inferior esquerda de navegação/portais com ícones PNG dedicados
            bool hasConquestBtn = CurrentSpec.SupportsPlanetaryConquestRts;
            bool hasProfessionsBtn = !string.IsNullOrEmpty(CurrentSpec.UnlocksArcanaClassId);
            int navBtnCount = 1 + (hasConquestBtn ? 1 : 0) + (hasProfessionsBtn ? 1 : 0);
            float navBtnWidth = navBtnCount >= 3 ? 196f : 200f;
            float navGap = 10f;
            float navTotalW = navBtnCount * navBtnWidth + (navBtnCount - 1) * navGap + 12f;

            var navBar = new GameObject("SecretPlanetNavBar", typeof(RectTransform));
            navBar.transform.SetParent(canvasGo.transform, false);
            var nrt = navBar.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0f, 0f); nrt.anchorMax = new Vector2(0f, 0f);
            nrt.anchoredPosition = new Vector2(18f + navTotalW * 0.5f, 44f); nrt.sizeDelta = new Vector2(navTotalW, 52f);

            float navStartX = -(navTotalW - 12f) * 0.5f + navBtnWidth * 0.5f;
            int navSlot = 0;

            CreateIconButton(navBar.transform, "BtnReturnSpace", PortalIconPath, FallbackReturnIconPath,
                ConquestLocalization.T("secret.orbital_portal", "Portal Orbital", "Orbital Portal"),
                new Vector2(navStartX + navSlot * (navBtnWidth + navGap), 0f), new Vector2(navBtnWidth, 42f), ReturnToSpaceOrStarMap, out _returnSpaceBtnTxt);
            navSlot++;

            _conquestBtn = null;
            _conquestBtnTxt = null;
            _conquestBtnBgImg = null;
            _professionsBtn = null;
            _professionsBtnTxt = null;
            if (hasConquestBtn)
            {
                _conquestBtn = CreateIconButton(navBar.transform, "BtnConquestRts", ConquestIconPath, ConquestIconPath,
                    ConquestLocalization.T("secret.enter_rts", "Entrar em Batalha RTS", "Enter RTS Battle"),
                    new Vector2(navStartX + navSlot * (navBtnWidth + navGap), 0f), new Vector2(navBtnWidth, 42f), LaunchConquestRts, out _conquestBtnTxt);
                _conquestBtnBgImg = _conquestBtn != null ? _conquestBtn.GetComponent<Image>() : null;
                navSlot++;
            }
            if (hasProfessionsBtn)
            {
                _professionsBtn = CreateIconButton(navBar.transform, "BtnProfessions", ProfessionsIconPath, AltarIconPath,
                    ConquestLocalization.T("secret.professions", "Profissões", "Professions"),
                    new Vector2(navStartX + navSlot * (navBtnWidth + navGap), 0f), new Vector2(navBtnWidth, 42f), () => _gameplayUi?.ToggleCharacterTab(_session, CharacterModalTab.Professions), out _professionsBtnTxt);
            }

            // Minimapa (Altar, Guardiao, Portal Orbital, Portao RTS!)
            _minimapSource = new SecretPlanetMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, _hudFont, _minimapSource);
            _minimap?.SetMapWalkTargetSource(this);
            _minimap?.SetTeleportToShipHandler(ReturnToSpaceOrStarMap, () => true);

            // Toast flutuante posicionado logo abaixo do GuardianPanel (sem sobreposicao em 720p..21:9)
            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 1f); trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -260f);
            trt.sizeDelta = new Vector2(760f, 44f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.96f, 0.84f), Vector2.zero, new Vector2(720f, 36f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);

            _worldPrompt.Ensure(_hudCanvas.transform, _hudFont, () => HandleInteractable(_nearestInteractable));
            RefreshConquestGateVisualAndLabels();
            RefreshHud(0f);
        }

        private void RefreshHud(float dt)
        {
            if (_guardianPanelGo == null || CurrentSpec == null) return;
            GameLanguage activeLang = LocalizationCatalog.ActiveLanguage;
            if (activeLang != _lastRenderedLang)
            {
                _lastRenderedLang = activeLang;
                RefreshConquestGateVisualAndLabels();
                _minimap?.InvalidateLandmarks();
            }

            bool menuOpen = IsUiBlockingMovement
                || MenuOpenState.IsAnyFullMenuOpen
                || UIInputBlocker.IsSoftMenuOpen
                || (_conquestBriefingModal != null && _conquestBriefingModal.IsOpen);
            bool showGuardianPanel = false;
            if (!menuOpen && !GuardianDefeated && _guardianGo != null && _guardianGo.activeInHierarchy && _heroActor != null)
            {
                float distToGuardian = Vector3.Distance(_heroActor.position, _guardianGo.transform.position);
                if (distToGuardian <= 28f)
                {
                    bool guardianDamaged = GuardianMaxHp > 0 && GuardianHp < GuardianMaxHp;
                    bool guardianTargeted = _nearestInteractable != null && _nearestInteractable.Kind == SecretPlanetInteractKind.Guardian;
                    bool guardianEngaged = _guardianTelegraphTimer > 0f
                        || _guardianHitFlashTimer > 0f
                        || (_sceneClock - _lastCombatTime) <= ActiveCombatWindowSec;
                    bool guardianAggroed = distToGuardian < GuardianAggroRadiusMeters
                        && !InvulnerabilityGuard.IsInvulnerable
                        && _recoveryInvulnTimer <= 0f;

                    showGuardianPanel = guardianDamaged || guardianTargeted || guardianEngaged || guardianAggroed;
                }
            }
            if (_guardianPanelGo.activeSelf != showGuardianPanel)
                _guardianPanelGo.SetActive(showGuardianPanel);
            if (!showGuardianPanel) return;

            string guardianName = GetLocalizedGuardianName();
            _guardianNameText.text = GuardianDefeated
                ? $"{guardianName} ({ConquestLocalization.T("archon.defeated", "Derrotado", "Defeated")})"
                : $"{guardianName} | {ConquestLocalization.Format("hud.level_fmt", "Nv.{0}", "Lv.{0}", _guardianLevel)}";

            float hpFrac = GuardianMaxHp > 0 ? Mathf.Clamp01(GuardianHp / (float)GuardianMaxHp) : 0f;
            if (_guardianHpFill != null) _guardianHpFill.fillAmount = hpFrac;
            if (_guardianHpText != null) _guardianHpText.text = $"{ConquestLocalization.T("hud.hp", "Vida", "HP")} {GuardianHp}/{GuardianMaxHp}";

            float resFrac = HeroMaxResonance > 0 ? Mathf.Clamp01(HeroResonance / (float)HeroMaxResonance) : 0f;
            if (_heroResonanceFill != null) _heroResonanceFill.fillAmount = resFrac;
            if (_heroResonanceText != null)
                _heroResonanceText.text = ConquestLocalization.Format("secret.resonance_fmt", "Ressonância {0}/{1}", "Resonance {0}/{1}", HeroResonance, HeroMaxResonance);

            string activeSkill = GetLocalizedGuardianSkillName();
            if (_guardianTelegraphBarFill != null && _guardianTelegraphText != null)
            {
                if (GuardianDefeated)
                {
                    _guardianTelegraphBarFill.fillAmount = 1f;
                    _guardianTelegraphBarFill.color = new Color(0.18f, 0.62f, 0.42f, 0.92f);
                    _guardianTelegraphText.text = ConquestLocalization.T("secret.pacified_altar_ready", "PACIFICADO - ALTAR PRONTO [F]", "PACIFIED - ALTAR READY [F]");
                }
                else if (_guardianTelegraphTimer > 0f)
                {
                    float prog = Mathf.Clamp01(1f - _guardianTelegraphTimer / GuardianTelegraphDurationSec);
                    float flash = 0.78f + 0.22f * Mathf.Abs(Mathf.Sin(_sceneClock * 14f));
                    _guardianTelegraphBarFill.fillAmount = prog;
                    _guardianTelegraphBarFill.color = new Color(1.0f, 0.24f * flash, 0.14f, 0.98f);
                    _guardianTelegraphText.text = ConquestLocalization.Format(
                        "secret.cast_alert_fmt",
                        "ATAQUE: {0} ({1}s) - [Q]/[E]",
                        "CAST: {0} ({1}s) - [Q]/[E]",
                        activeSkill,
                        _guardianTelegraphTimer.ToString("0.0"));
                }
                else
                {
                    float readyFrac = 1f - Mathf.Clamp01(_guardianAttackTimer / GuardianAttackIntervalSec);
                    _guardianTelegraphBarFill.fillAmount = readyFrac;
                    _guardianTelegraphBarFill.color = new Color(0.46f, 0.26f, 0.56f, 0.85f);
                    _guardianTelegraphText.text = ConquestLocalization.Format(
                        "secret.skill_cooldown_fmt",
                        "Técnica: {0} ({1}s)",
                        "Skill: {0} ({1}s)",
                        activeSkill,
                        Mathf.Max(0f, _guardianAttackTimer).ToString("0.0"));
                }
            }

            if (_guardianPortraitImg != null)
                _guardianPortraitImg.color = GuardianDefeated ? new Color(0.62f, 0.85f, 0.70f, 0.85f) : Color.white;

            if (_combatStatusText != null) _combatStatusText.text = ResolveStatusText();

            bool canAct = !GuardianDefeated && !IsUiBlockingMovement;
            if (_strikeBtn != null) _strikeBtn.interactable = canAct && _strikeCd <= 0f;
            if (_burstBtn != null) _burstBtn.interactable = canAct && _burstCd <= 0f;
            if (_guardBtn != null) _guardBtn.interactable = canAct && _guardCd <= 0f;

            if (_strikeBtnTxt != null)
                _strikeBtnTxt.text = _strikeCd > 0f
                    ? $"{ConquestLocalization.T("secret.btn_strike_name", "Golpe", "Strike")} ({_strikeCd:0.0}s)"
                    : ConquestLocalization.T("secret.btn_strike", "[ESP] Golpe", "[SPC] Strike");
            if (_burstBtnTxt != null)
                _burstBtnTxt.text = _burstCd > 0f
                    ? $"{ConquestLocalization.T("secret.btn_burst_name", "Pulso", "Burst")} ({_burstCd:0.0}s)"
                    : ConquestLocalization.T("secret.btn_burst", "[E] Pulso", "[E] Burst");
            if (_guardBtnTxt != null)
                _guardBtnTxt.text = _guardCd > 0f
                    ? $"{ConquestLocalization.T("secret.btn_aegis_name", "Égide", "Aegis")} ({_guardCd:0.0}s)"
                    : ConquestLocalization.T("secret.btn_aegis", "[Q] Égide", "[Q] Aegis");
        }

        private Image CreateBar(Transform parent, string name, Vector2 pos, Vector2 size, Color bgCol, Color fillCol, out Text label)
        {
            var bgGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(parent, false);
            var brt = bgGo.GetComponent<RectTransform>();
            brt.anchoredPosition = pos;
            brt.sizeDelta = size;
            bgGo.GetComponent<Image>().color = bgCol;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bgGo.transform, false);
            var frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(1f, 1f); frt.offsetMax = new Vector2(-1f, -1f);
            var fill = fillGo.GetComponent<Image>();
            fill.color = fillCol;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;

            label = CreateUiText("Label", bgGo.transform, _hudFont, 11, TextAnchor.MiddleCenter, Color.white, Vector2.zero, size);
            label.fontStyle = FontStyle.Bold;
            return fill;
        }

        private Button CreateIconButton(Transform parent, string name, string iconResourcePath, string fallbackIconPath, string text, Vector2 pos, Vector2 size, Action onClick, out Text labelOut)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = new Color(0.08f, 0.12f, 0.22f, 0.92f);
            ApplySlicedFrameOverlay(go.transform, CardSlotFallbackPath, 38f, 0f);

            var iconTex = Resources.Load<Texture2D>(iconResourcePath)
                       ?? (!string.IsNullOrEmpty(fallbackIconPath) ? Resources.Load<Texture2D>(fallbackIconPath) : null);
            bool hasText = !string.IsNullOrEmpty(text);
            const float iconLeftPad = 10f;
            const float iconSize = 20f;
            const float iconTextGap = 8f;
            const float rightPad = 10f;
            float textOffsetX = 0f;
            float labelWidth = Mathf.Max(8f, size.x - (iconLeftPad + rightPad));
            if (iconTex != null)
            {
                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                iconGo.transform.SetParent(go.transform, false);
                var irt = iconGo.GetComponent<RectTransform>();
                irt.pivot = new Vector2(0.5f, 0.5f);
                if (hasText)
                {
                    irt.anchorMin = new Vector2(0f, 0.5f); irt.anchorMax = new Vector2(0f, 0.5f);
                    irt.anchoredPosition = new Vector2(iconLeftPad + iconSize * 0.5f, 0f);
                    irt.sizeDelta = new Vector2(iconSize, iconSize);
                    float labelLeft = iconLeftPad + iconSize + iconTextGap;
                    float labelRight = Mathf.Max(labelLeft + 8f, size.x - rightPad);
                    labelWidth = labelRight - labelLeft;
                    textOffsetX = (labelLeft + labelRight) * 0.5f - size.x * 0.5f;
                }
                else
                {
                    irt.anchorMin = new Vector2(0.5f, 0.5f); irt.anchorMax = new Vector2(0.5f, 0.5f);
                    irt.anchoredPosition = Vector2.zero;
                    float isz = Mathf.Min(22f, Mathf.Min(size.x, size.y) - 12f);
                    irt.sizeDelta = new Vector2(isz, isz);
                }
                var ri = iconGo.GetComponent<RawImage>();
                ri.texture = iconTex;
                ri.raycastTarget = false;
            }

            labelOut = CreateUiText("Label", go.transform, _hudFont, 11, TextAnchor.MiddleCenter,
                new Color(0.96f, 0.94f, 0.88f), new Vector2(textOffsetX, 0f), new Vector2(labelWidth, Mathf.Max(8f, size.y - 4f)));
            labelOut.fontStyle = FontStyle.Bold;
            labelOut.horizontalOverflow = HorizontalWrapMode.Wrap;
            labelOut.verticalOverflow = VerticalWrapMode.Overflow;
            labelOut.resizeTextForBestFit = true;
            labelOut.resizeTextMinSize = 10;
            labelOut.resizeTextMaxSize = 11;
            labelOut.text = text;

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private string GetLocalizedGuardianSkillName()
        {
            switch (CurrentSpec?.PlanetId)
            {
                case "planet_secret_aether":
                    return ConquestLocalization.T("secret.skill.aether", "Pulso de Éter Rupturado", "Shattered Aether Pulse");
                case "cosmos_planet_14":
                    return ConquestLocalization.T("secret.skill.obsidian", "Erupção de Basalto Magmático", "Magma Basalt Eruption");
                case "cosmos_planet_17":
                    return ConquestLocalization.T("secret.skill.draconic", "Sopro de Cristal Dracônico", "Draconic Crystal Breath");
                case "cosmos_planet_18":
                    return ConquestLocalization.T("secret.skill.glacial", "Nevasca Criogênica", "Cryogenic Blizzard");
                case "cosmos_planet_19":
                    return ConquestLocalization.T("secret.skill.forge", "Sobrecarga da Forja Etérea", "Ether Forge Overload");
                case "cosmos_planet_25":
                    return ConquestLocalization.T("secret.skill.throne", "Julgamento do Trono Estelar", "Star Throne Judgment");
                default:
                    return ConquestLocalization.T("secret.skill.default", "Pulso de Ressonância", "Resonance Pulse");
            }
        }

        private static void SetTransparentColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.color = color;
        }

        private string ResolveSecretBgPath()
        {
            switch (CurrentSpec?.PlanetId)
            {
                case "planet_secret_aether": return SecretRoot + "bg_secret_santuario_eter";
                case "cosmos_planet_14": return SecretRoot + "bg_secret_orbe_obsidiana";
                case "cosmos_planet_17": return SecretRoot + "bg_secret_nebula_draconis";
                case "cosmos_planet_18": return SecretRoot + "bg_secret_trono_estrelas";
                case "cosmos_planet_19": return SecretRoot + "bg_secret_forja_eter";
                case "cosmos_planet_25": return SecretRoot + "bg_secret_trono_estrelas";
                default: return SecretRoot + "bg_secret_santuario_eter";
            }
        }

        private string ResolveGuardianPortraitPath()
        {
            switch (CurrentSpec?.PlanetId)
            {
                case "planet_secret_aether": return SecretRoot + "portrait_secret_guardian_1";
                case "cosmos_planet_14": return SecretRoot + "portrait_secret_guardian_2";
                case "cosmos_planet_17": return SecretRoot + "portrait_secret_guardian_3";
                case "cosmos_planet_18": return SecretRoot + "portrait_secret_guardian_5";
                case "cosmos_planet_19": return SecretRoot + "portrait_secret_guardian_4";
                case "cosmos_planet_25": return SecretRoot + "portrait_secret_guardian_5";
                default: return SecretRoot + "portrait_secret_guardian_1";
            }
        }

        private void OpenDedicatedModal(string title, string body, List<(string Label, string IconPath, Action OnClick)> buttons)
        {
            ClearMapWalkTarget();
            CloseModal(releaseCursorIfIdle: false);
            if (_hudCanvas == null)
            {
                SyncCursorOwnership();
                return;
            }

            _dedicatedModalRootGo = new GameObject("SecretPlanetDedicatedModal", typeof(RectTransform));
            _dedicatedModalRootGo.transform.SetParent(_hudCanvas.transform, false);
            var ovRt = _dedicatedModalRootGo.GetComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero; ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero; ovRt.offsetMax = Vector2.zero;

            // Irmao separado atras do painel para evitar bubbling de IPointerClickHandler vindo de dentro do modal
            var backdropGo = new GameObject("ModalBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            backdropGo.transform.SetParent(_dedicatedModalRootGo.transform, false);
            var bdRt = backdropGo.GetComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero; bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero; bdRt.offsetMax = Vector2.zero;
            var bdImg = backdropGo.GetComponent<Image>();
            bdImg.color = new Color(0.02f, 0.02f, 0.06f, 0.84f);
            bdImg.raycastTarget = true;
            var bdBtn = backdropGo.GetComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;
            bdBtn.targetGraphic = bdImg;
            bdBtn.onClick.AddListener(CloseModal);

            const float w = 1020f, h = 580f;
            var panel = new GameObject("ModalPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_dedicatedModalRootGo.transform, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(w, h);
            var pImg = panel.GetComponent<Image>();
            pImg.raycastTarget = true;
            var bgTex = Resources.Load<Texture2D>(ResolveSecretBgPath());
            if (bgTex != null)
            {
                pImg.sprite = GetOrCreateSprite(bgTex);
                pImg.color = new Color(0.60f, 0.56f, 0.72f, 0.97f);
            }
            else
            {
                pImg.color = new Color(0.06f, 0.07f, 0.14f, 0.97f);
            }

            var scrim = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(panel.transform, false);
            var srt = scrim.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            var sImg = scrim.GetComponent<Image>();
            sImg.color = new Color(0.03f, 0.04f, 0.09f, 0.62f);
            sImg.raycastTarget = false;

            ApplySlicedFrameOverlay(panel.transform, ModalFramePath, 88f, -10f, ModalFrameFallbackPath);

            // Retrato do Guardiao do Planeta Secreto
            var portTex = Resources.Load<Texture2D>(ResolveGuardianPortraitPath());
            if (portTex != null)
            {
                var pfGo = new GameObject("GuardianPortraitFrame", typeof(RectTransform), typeof(Image));
                pfGo.transform.SetParent(panel.transform, false);
                var pfrt = pfGo.GetComponent<RectTransform>();
                pfrt.anchoredPosition = new Vector2(-338f, 16f);
                pfrt.sizeDelta = new Vector2(216f, 260f);
                pfGo.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.18f, 0.92f);

                var piGo = new GameObject("Img", typeof(RectTransform), typeof(Image));
                piGo.transform.SetParent(pfGo.transform, false);
                var pirt = piGo.GetComponent<RectTransform>();
                pirt.anchorMin = Vector2.zero; pirt.anchorMax = Vector2.one;
                pirt.offsetMin = new Vector2(6f, 6f); pirt.offsetMax = new Vector2(-6f, -6f);
                var pi = piGo.GetComponent<Image>();
                pi.sprite = GetOrCreateSprite(portTex);
                pi.preserveAspect = true;
                pi.raycastTarget = false;
                ApplySlicedFrameOverlay(pfGo.transform, CardSlotFallbackPath, 40f, -4f);
            }

            float textCenterX = portTex != null ? 102f : 0f;
            float textWidth = portTex != null ? 620f : 860f;
            var tLbl = CreateUiText("Title", panel.transform, PartyUiKit.TitleFont ?? _hudFont, 26, TextAnchor.MiddleLeft,
                ToColor(CurrentSpec.SecondaryAccentColor), new Vector2(textCenterX, 224f), new Vector2(textWidth, 44f));
            tLbl.fontStyle = FontStyle.Bold;
            tLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            tLbl.verticalOverflow = VerticalWrapMode.Overflow;
            tLbl.resizeTextForBestFit = true;
            tLbl.resizeTextMinSize = 18;
            tLbl.resizeTextMaxSize = 26;
            tLbl.text = title;

            const float bodyHeight = 296f;
            var bodyScrollGo = new GameObject("BodyScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            bodyScrollGo.transform.SetParent(panel.transform, false);
            var bodyScrollRt = bodyScrollGo.GetComponent<RectTransform>();
            bodyScrollRt.anchoredPosition = new Vector2(textCenterX, 31f);
            bodyScrollRt.sizeDelta = new Vector2(textWidth, bodyHeight);
            var bodyScrollBg = bodyScrollGo.GetComponent<Image>();
            bodyScrollBg.color = new Color(0.03f, 0.03f, 0.06f, 0.34f);
            bodyScrollBg.raycastTarget = true;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(bodyScrollGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, bodyHeight);
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 18, 10, 12);
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var bLbl = CreateUiText("Body", contentGo.transform, _hudFont, 15, TextAnchor.UpperLeft,
                new Color(0.92f, 0.95f, 1f), Vector2.zero, new Vector2(textWidth - 30f, bodyHeight));
            bLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            bLbl.verticalOverflow = VerticalWrapMode.Overflow;
            bLbl.lineSpacing = 1.18f;
            bLbl.text = body;

            var sbGo = new GameObject("BodyScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            sbGo.transform.SetParent(bodyScrollGo.transform, false);
            var sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-10f, 6f);
            sbRt.offsetMax = new Vector2(-2f, -6f);
            sbGo.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.05f, 0.55f);

            var slideArea = new GameObject("SlidingArea", typeof(RectTransform));
            slideArea.transform.SetParent(sbGo.transform, false);
            var saRt = slideArea.GetComponent<RectTransform>();
            saRt.anchorMin = Vector2.zero; saRt.anchorMax = Vector2.one;
            saRt.offsetMin = Vector2.zero; saRt.offsetMax = Vector2.zero;

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(slideArea.transform, false);
            var hRt = handleGo.GetComponent<RectTransform>();
            hRt.anchorMin = Vector2.zero; hRt.anchorMax = Vector2.one;
            hRt.offsetMin = Vector2.zero; hRt.offsetMax = Vector2.zero;
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.color = new Color(0.847f, 0.706f, 0.424f, 0.85f);

            var sb = sbGo.GetComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = hRt;
            sb.targetGraphic = handleImg;

            var sr = bodyScrollGo.GetComponent<ScrollRect>();
            sr.viewport = bodyScrollRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 28f;
            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
            sr.verticalNormalizedPosition = 1f;

            // Botao fechar canto superior direito (obsidiana + dourado + icon_pc_close PNG)
            var closeBtn = CreateIconButton(panel.transform, "BtnCloseX", CloseIconPath, null, "", new Vector2(w * 0.5f - 44f, h * 0.5f - 44f), new Vector2(40f, 40f), CloseModal, out _);
            if (closeBtn != null)
            {
                var closeImg = closeBtn.GetComponent<Image>();
                if (closeImg != null)
                    closeImg.color = Color.white;
                var cb = closeBtn.colors;
                cb.normalColor = new Color(0.055f, 0.047f, 0.035f, 0.96f);
                cb.highlightedColor = new Color(0.18f, 0.145f, 0.085f, 0.98f);
                cb.pressedColor = new Color(0.28f, 0.22f, 0.11f, 1f);
                cb.selectedColor = new Color(0.14f, 0.115f, 0.07f, 0.98f);
                cb.disabledColor = new Color(0.05f, 0.05f, 0.05f, 0.50f);
                cb.colorMultiplier = 1f;
                closeBtn.colors = cb;
                var closeOutline = closeBtn.gameObject.AddComponent<Outline>();
                closeOutline.effectColor = new Color(0.847f, 0.706f, 0.424f, 0.88f);
                closeOutline.effectDistance = new Vector2(1.5f, -1.5f);
                closeOutline.useGraphicAlpha = true;
                var closeFrame = closeBtn.transform.Find("FrameOverlay");
                if (closeFrame != null)
                {
                    var cfImg = closeFrame.GetComponent<Image>();
                    if (cfImg != null)
                        cfImg.color = new Color(0.847f, 0.706f, 0.424f, 0.78f);
                }
                var closeIconTr = closeBtn.transform.Find("Icon");
                if (closeIconTr != null)
                {
                    var ci = closeIconTr.GetComponent<RawImage>();
                    if (ci != null)
                        ci.color = new Color(0.957f, 0.937f, 0.894f, 1f);
                }
            }

            if (buttons != null && buttons.Count > 0)
            {
                float bw = buttons.Count >= 3 ? 256f : 310f;
                float gap = 18f;
                float total = buttons.Count * bw + (buttons.Count - 1) * gap;
                for (int i = 0; i < buttons.Count; i++)
                {
                    var captured = buttons[i].OnClick;
                    CreateIconButton(panel.transform, "ModalBtn_" + i, buttons[i].IconPath, AltarIconPath,
                        buttons[i].Label, new Vector2(-total * 0.5f + bw * 0.5f + i * (bw + gap), -220f), new Vector2(bw, 46f),
                        () => captured?.Invoke(), out _);
                }
            }

            _modalOpen = true;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, true);
            GameCursorTheme.SetUiPointerRequired(ModalOwnerKey, true);
        }

        private Sprite GetOrCreateSprite(Texture2D tex, float border = 0f)
        {
            if (tex == null) return null;
            int borderKey = Mathf.Max(0, Mathf.RoundToInt(border));
            var key = (Unity67IdCompat.LegacyInstanceId(tex), borderKey);
            if (_runtimeSprites.TryGetValue(key, out var cached) && cached != null)
                return cached;

            Sprite sp;
            if (borderKey > 0)
            {
                float b = borderKey;
                sp = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(b, b, b, b));
            }
            else
            {
                sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            sp.hideFlags = HideFlags.DontSave;
            _runtimeSprites[key] = sp;
            return sp;
        }

        private void ApplySlicedFrameOverlay(Transform parent, string resourcePath, float sliceBorder, float expandPx, string fallbackPath = null)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null && !string.IsNullOrEmpty(fallbackPath))
                tex = Resources.Load<Texture2D>(fallbackPath);
            if (tex == null) return;
            var go = new GameObject("FrameOverlay", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(expandPx, expandPx);
            rt.offsetMax = new Vector2(-expandPx, -expandPx);
            var img = go.GetComponent<Image>();
            float b = Mathf.Min(sliceBorder, Mathf.Min(tex.width, tex.height) * 0.28f);
            float targetMin = 0f;
            var parentRt = parent as RectTransform;
            if (parentRt != null)
            {
                float pw = parentRt.sizeDelta.x > 0f ? parentRt.sizeDelta.x : parentRt.rect.width;
                float ph = parentRt.sizeDelta.y > 0f ? parentRt.sizeDelta.y : parentRt.rect.height;
                float fw = pw - expandPx * 2f;
                float fh = ph - expandPx * 2f;
                if (fw > 1f && fh > 1f) targetMin = Mathf.Min(fw, fh);
            }
            img.sprite = GetOrCreateSprite(tex, b);
            img.type = Image.Type.Sliced;
            if (targetMin > 1f && b * 4.0f > targetMin)
                img.pixelsPerUnitMultiplier = Mathf.Clamp((b * 4.0f) / targetMin, 1f, 12f);
            img.raycastTarget = false;
        }

        private bool ShouldRequireUiPointer() =>
            _modalOpen
            || _conquestLaunched
            || (_conquestBriefingModal != null && _conquestBriefingModal.IsOpen);

        private void SyncCursorOwnership()
        {
            GameCursorTheme.SetUiPointerRequired(ModalOwnerKey, ShouldRequireUiPointer());
        }

        private void CloseModal() => CloseModal(releaseCursorIfIdle: true);

        private void CloseModal(bool releaseCursorIfIdle)
        {
            if (_dedicatedModalRootGo != null)
            {
                DestroySafe(_dedicatedModalRootGo);
                _dedicatedModalRootGo = null;
            }
            _modalOpen = false;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            if (releaseCursorIfIdle)
                SyncCursorOwnership();
        }

        private void ShowToast(string msg, float seconds = 3.2f)
        {
            if (_toastText == null) return;
            _toastText.text = msg;
            if (_toastRootGo != null) _toastRootGo.SetActive(true);
            _toastTimer = seconds;
            SfxBus.RaiseToast(msg);
        }

        private void TickToast(float dt)
        {
            if (_toastTimer <= 0f) return;
            _toastTimer -= dt;
            if (_toastTimer <= 0f && _toastRootGo != null) _toastRootGo.SetActive(false);
        }

        private void UpdateCamera()
        {
            if (MainCamera == null || _heroActor == null) return;
            Vector3 pivot = _heroActor.position + Vector3.up * 1.75f;
            Quaternion rot = Quaternion.Euler(OrbitPitchDegrees, OrbitYawDegrees, 0f);
            MainCamera.transform.position = pivot + rot * (Vector3.back * OrbitDistanceMeters);
            MainCamera.transform.LookAt(pivot);
        }

        private static GameBgmTrack ResolveBgmTrack(string key)
        {
            if (string.IsNullOrWhiteSpace(key)
                || string.Equals(key, "SecretPlanets", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Glacial", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "TalassaGelada", StringComparison.OrdinalIgnoreCase))
            {
                return GameBgmTrack.SecretPlanets;
            }
            if (Enum.TryParse(key, true, out GameBgmTrack track))
                return track;
            return GameBgmTrack.SecretPlanets;
        }

        private static BiomePostPreset ResolvePostPreset(SecretPlanetAtmosphereKind kind)
        {
            switch (kind)
            {
                case SecretPlanetAtmosphereKind.VolcanicCaldera: return BiomePostPreset.FerrumIX;
                case SecretPlanetAtmosphereKind.DraconicCitadel: return BiomePostPreset.MiragemDeVidro;
                case SecretPlanetAtmosphereKind.EtherForge: return BiomePostPreset.NoZero;
                case SecretPlanetAtmosphereKind.CelestialThrone: return BiomePostPreset.AureaNexo;
                case SecretPlanetAtmosphereKind.GlacialSanctum: return BiomePostPreset.NoZero;
                default: return BiomePostPreset.NoZero;
            }
        }

        private static Color ToColor(SecretPlanetRgb c) => new Color(c.R, c.G, c.B, c.A);

        private static Color[] ToColorArray(SecretPlanetRgb[] src)
        {
            if (src == null) return Array.Empty<Color>();
            var arr = new Color[src.Length];
            for (int i = 0; i < src.Length; i++) arr[i] = ToColor(src[i]);
            return arr;
        }

        private static Light AddPointLight(Transform parent, string name, Vector3 localPos, Color col, float intensity, float range)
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

        private static Text CreateUiText(string name, Transform parent, Font font, int fontSize, TextAnchor align, Color color, Vector2 pos, Vector2 size)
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
            t.raycastTarget = false;
            return t;
        }

        private void EnsureCastVfxAssets()
        {
            if (_castRingTex == null)
                _castRingTex = CreateRadialRingTexture("HeroCastRingTex", rimStart: 0.78f, rimAlpha: 1.0f, fillAlpha: 0.10f);
            if (_castArcTex == null)
                _castArcTex = CreateSlashArcTexture("HeroStrikeArcTex");
            if (_castArcMesh == null)
                _castArcMesh = BuildHorizontalQuadMesh("HeroCastQuadMesh");
            if (_castPillarMesh == null)
            {
                _castPillarMesh = SecretPlanetMaterialFactory.BuildOpenCylinderRibbonMesh(radius: 1.0f, height: 1.0f, segments: 24);
                _runtimeMeshes.Add(_castPillarMesh);
            }
            if (_castDomeMesh == null)
                _castDomeMesh = BuildSkySphereMesh("HeroAegisDomeMesh", 1.55f, 24, 14);
        }

        private Material CreateAdditiveUnlitMaterial(string name, Color baseColor, Texture2D tex)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Unlit/Transparent");
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            mat.color = baseColor;
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                mat.mainTexture = tex;
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent + 2;
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Texture2D CreateSlashArcTexture(string name)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            float invHalf = 2f / size;
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) * invHalf - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * invHalf - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = 0f;
                    if (r >= 0.42f && r <= 0.98f && ny > -0.10f)
                    {
                        float ang = Mathf.Atan2(ny, nx);
                        float arcSpan = Mathf.Clamp01(1f - Mathf.Abs(ang - Mathf.PI * 0.5f) / (Mathf.PI * 0.48f));
                        float bandCenter = 0.78f;
                        float bandHalfW = 0.14f + 0.08f * arcSpan;
                        float band = Mathf.Clamp01(1f - Mathf.Abs(r - bandCenter) / bandHalfW);
                        float core = Mathf.Pow(band, 1.4f);
                        a = core * Mathf.Pow(arcSpan, 0.75f);
                    }
                    byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _runtimeTextures.Add(tex);
            return tex;
        }

        private void SpawnCastVfxItem(
            string name,
            Mesh mesh,
            Texture2D tex,
            Color baseColor,
            Vector3 worldPos,
            Quaternion worldRot,
            Vector3 startScale,
            Vector3 endScale,
            float duration,
            float spinDegPerSec = 0f,
            float riseSpeedY = 0f)
        {
            if (_worldRoot == null || mesh == null) return;
            var mat = CreateAdditiveUnlitMaterial(name + "_Mat", baseColor, tex);
            var go = CreateMeshObject(name, _worldRoot.transform, mesh, mat);
            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            go.transform.localScale = startScale;
            _activeCastVfx.Add(new ActiveCastVfx
            {
                Go = go,
                Mat = mat,
                Elapsed = 0f,
                Duration = Mathf.Max(0.08f, duration),
                StartScale = startScale,
                EndScale = endScale,
                SpinDegPerSec = spinDegPerSec,
                BaseColor = baseColor,
                RiseSpeedY = riseSpeedY
            });
        }

        private void SpawnStrikeSlashVfx()
        {
            if (_heroActor == null) return;
            EnsureCastVfxAssets();

            Vector3 dir = _heroActor.forward;
            if (_guardianGo != null)
            {
                Vector3 toG = _guardianGo.transform.position - _heroActor.position;
                toG.y = 0f;
                if (toG.sqrMagnitude > 0.01f)
                    dir = toG.normalized;
            }
            Quaternion slashRot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, -24f, 18f);
            Color slashCol = Color.Lerp(new Color(0.38f, 0.94f, 1.00f, 0.95f), ToColor(CurrentSpec.SecondaryAccentColor), 0.35f);
            SpawnCastVfxItem(
                "HeroFX_StrikeSlash",
                _castArcMesh,
                _castArcTex,
                slashCol,
                _heroActor.position + Vector3.up * 1.35f + dir * 1.4f,
                slashRot,
                new Vector3(2.4f, 1f, 2.4f),
                new Vector3(6.2f, 1f, 6.2f),
                0.24f,
                spinDegPerSec: 210f);

            if (_guardianGo != null)
            {
                SpawnCastVfxItem(
                    "HeroFX_StrikeImpact",
                    _castArcMesh,
                    _castRingTex,
                    new Color(1.00f, 0.92f, 0.62f, 0.92f),
                    _guardianGo.transform.position + Vector3.up * 1.55f,
                    Quaternion.LookRotation(Vector3.up, -dir),
                    new Vector3(1.2f, 1f, 1.2f),
                    new Vector3(5.6f, 1f, 5.6f),
                    0.22f);
            }
        }

        private void SpawnResonanceBurstVfx(bool interrupted)
        {
            if (_heroActor == null) return;
            EnsureCastVfxAssets();

            Color novaCol = interrupted
                ? new Color(1.00f, 0.86f, 0.30f, 0.98f)
                : new Color(0.46f, 0.88f, 1.00f, 0.96f);
            Color pillarCol = interrupted
                ? new Color(1.00f, 0.64f, 0.22f, 0.72f)
                : Color.Lerp(new Color(0.76f, 0.40f, 1.00f, 0.72f), ToColor(CurrentSpec.AccentColor), 0.45f);

            SpawnCastVfxItem(
                "HeroFX_BurstNova",
                _castArcMesh,
                _castRingTex,
                novaCol,
                _heroActor.position + Vector3.up * 0.28f,
                Quaternion.identity,
                new Vector3(1.6f, 1f, 1.6f),
                new Vector3(18.0f, 1f, 18.0f),
                0.46f);

            SpawnCastVfxItem(
                "HeroFX_BurstPillar",
                _castPillarMesh,
                null,
                pillarCol,
                _heroActor.position + Vector3.up * 2.2f,
                Quaternion.identity,
                new Vector3(0.95f, 4.4f, 0.95f),
                new Vector3(2.9f, 10.5f, 2.9f),
                0.42f,
                spinDegPerSec: 120f,
                riseSpeedY: 3.6f);

            if (_guardianGo != null)
            {
                SpawnCastVfxItem(
                    "HeroFX_BurstImpact",
                    _castArcMesh,
                    _castRingTex,
                    interrupted ? new Color(1.00f, 0.95f, 0.56f, 1.0f) : new Color(0.84f, 0.48f, 1.00f, 0.95f),
                    _guardianGo.transform.position + Vector3.up * 0.35f,
                    Quaternion.identity,
                    new Vector3(2.4f, 1f, 2.4f),
                    new Vector3(interrupted ? 13.5f : 10.5f, 1f, interrupted ? 13.5f : 10.5f),
                    0.40f);
            }
        }

        private void EnsureAegisShieldVfx()
        {
            if (_aegisShieldGo != null || _worldRoot == null) return;
            EnsureCastVfxAssets();

            _aegisShieldGo = new GameObject("HeroFX_AegisShield");
            _aegisShieldGo.transform.SetParent(_worldRoot.transform, false);

            _aegisShieldDomeMat = CreateAdditiveUnlitMaterial("HeroFX_AegisDomeMat", new Color(0.28f, 0.86f, 1.00f, 0.24f), null);
            CreateMeshObject("Dome", _aegisShieldGo.transform, _castDomeMesh, _aegisShieldDomeMat);

            _aegisShieldRingMat = CreateAdditiveUnlitMaterial("HeroFX_AegisRingMat", new Color(0.66f, 0.96f, 1.00f, 0.86f), _castRingTex);
            var ringGo = CreateMeshObject("EquatorialRing", _aegisShieldGo.transform, _castArcMesh, _aegisShieldRingMat);
            ringGo.transform.localScale = new Vector3(3.8f, 1f, 3.8f);
            _aegisShieldRingTransform = ringGo.transform;
            _aegisShieldGo.SetActive(false);
        }

        private void TickCastVfx(float dt)
        {
            for (int i = _activeCastVfx.Count - 1; i >= 0; i--)
            {
                var v = _activeCastVfx[i];
                if (v == null || v.Go == null)
                {
                    _activeCastVfx.RemoveAt(i);
                    continue;
                }
                v.Elapsed += dt;
                float t = Mathf.Clamp01(v.Elapsed / v.Duration);
                if (t >= 1f)
                {
                    DestroySafe(v.Go);
                    if (v.Mat != null)
                    {
                        _runtimeMaterials.Remove(v.Mat);
                        DestroySafe(v.Mat);
                    }
                    _activeCastVfx.RemoveAt(i);
                    continue;
                }
                float ease = 1f - (1f - t) * (1f - t);
                v.Go.transform.localScale = Vector3.Lerp(v.StartScale, v.EndScale, ease);
                if (Mathf.Abs(v.SpinDegPerSec) > 0.01f)
                    v.Go.transform.Rotate(Vector3.up, v.SpinDegPerSec * dt, Space.Self);
                if (Mathf.Abs(v.RiseSpeedY) > 0.01f)
                    v.Go.transform.position += Vector3.up * (v.RiseSpeedY * dt);
                if (v.Mat != null)
                {
                    Color c = v.BaseColor;
                    c.a = v.BaseColor.a * (1f - t * t);
                    SetTransparentColor(v.Mat, c);
                }
            }

            bool shieldActive = (_guardBuffTimer > 0f || _recoveryInvulnTimer > 0f) && _heroActor != null;
            if (shieldActive)
            {
                EnsureAegisShieldVfx();
                if (_aegisShieldGo != null)
                {
                    _aegisShieldGo.SetActive(true);
                    _aegisShieldGo.transform.position = _heroActor.position + Vector3.up * 1.15f;
                    float pulse = 1.0f + Mathf.Sin(_sceneClock * 8f) * 0.03f;
                    _aegisShieldGo.transform.localScale = Vector3.one * pulse;
                    if (_aegisShieldRingTransform != null)
                        _aegisShieldRingTransform.Rotate(Vector3.up, 72f * dt, Space.Self);

                    bool isRecoveryOnly = _guardBuffTimer <= 0f && _recoveryInvulnTimer > 0f;
                    float rem = isRecoveryOnly ? _recoveryInvulnTimer : _guardBuffTimer;
                    float fade = Mathf.Clamp01(rem / 0.45f);
                    Color domeCol = isRecoveryOnly
                        ? new Color(1.00f, 0.92f, 0.60f, 0.18f * fade)
                        : new Color(0.28f, 0.86f, 1.00f, 0.24f * fade);
                    Color ringCol = isRecoveryOnly
                        ? new Color(1.00f, 0.94f, 0.66f, 0.72f * fade)
                        : new Color(0.66f, 0.96f, 1.00f, 0.86f * fade);
                    SetTransparentColor(_aegisShieldDomeMat, domeCol);
                    SetTransparentColor(_aegisShieldRingMat, ringCol);
                }
            }
            else if (_aegisShieldGo != null && _aegisShieldGo.activeSelf)
            {
                _aegisShieldGo.SetActive(false);
            }
        }

        private void ClearCastVfx()
        {
            for (int i = 0; i < _activeCastVfx.Count; i++)
            {
                if (_activeCastVfx[i]?.Go != null)
                    DestroySafe(_activeCastVfx[i].Go);
            }
            _activeCastVfx.Clear();
            _aegisShieldGo = null;
            _aegisShieldDomeMat = null;
            _aegisShieldRingMat = null;
            _aegisShieldRingTransform = null;
            _castRingTex = null;
            _castArcTex = null;
            _castArcMesh = null;
            _castPillarMesh = null;
            _castDomeMesh = null;
        }

        private void ClearWorldObjects()
        {
            ClearCastVfx();
            if (_worldRoot != null)
            {
                DestroySafe(_worldRoot);
                _worldRoot = null;
            }
            _arenaProbe = null;
            _altarGo = null;
            _guardianGo = null;
            _guardianTelegraphRingGo = null;
            _guardianTelegraphRingMat = null;
            _guardianTelegraphFillGo = null;
            _guardianTelegraphFillMat = null;
            _guardianHitRingGo = null;
            _guardianHitRingMat = null;
            _guardianAuraLight = null;
            _cryoStormRingGo = null;
            _cryoStormRingMat = null;
            _orbitalPortalGo = null;
            _conquestGateGo = null;
            _conquestGateGlowLight = null;
            _conquestGateInteractable = null;
            _skyPlanetSpinTarget = null;
            _runicSealTransform = null;
            _ambientVfxRoot = null;
            _aetherInteriorTerrainMat = null;
            for (int i = 0; i < _runtimeMaterials.Count; i++)
                DestroySafe(_runtimeMaterials[i]);
            _runtimeMaterials.Clear();
            for (int i = 0; i < _runtimeMeshes.Count; i++)
                DestroySafe(_runtimeMeshes[i]);
            _runtimeMeshes.Clear();
            for (int i = 0; i < _runtimeTextures.Count; i++)
                DestroySafe(_runtimeTextures[i]);
            _runtimeTextures.Clear();
        }

        private void OnDisable()
        {
            ClearMapWalkTarget();
            _modalOpen = false;
            _conquestLaunched = false;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            GameCursorTheme.SetUiPointerRequired(ModalOwnerKey, false);
        }

        private void OnDestroy()
        {
            ClearMapWalkTarget();
            _modalOpen = false;
            _conquestLaunched = false;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            GameCursorTheme.SetUiPointerRequired(ModalOwnerKey, false);
            if (_conquestBriefingModal != null)
            {
                if (_conquestBriefingModal.IsOpen)
                    _conquestBriefingModal.Close();
                _conquestBriefingModal = null;
            }
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
            ClearHud();
            DestroyHeroActor();
            ClearWorldObjects();
            foreach (var sp in _runtimeSprites.Values)
                DestroySafe(sp);
            _runtimeSprites.Clear();
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
