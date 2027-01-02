using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.ArchonBase;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.SquadBattle;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.ArchonBase
{
    public sealed class ArchonBaseInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public ArchonBaseInteractKind Kind;
        public string RefId = "";
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public string DescriptionPt = "";
        public string DescriptionEn = "";
        public float SearchRadiusMeters = 5.8f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    internal sealed class ArchonBaseMinimapSceneSource : IKharDunMinimapSource, IKharDunMapWalkTargetSource
    {
        private const int GridSize = 125;
        private const float TileMeters = 8.0f;
        private const float StepMeters = 0.5f;
        private const float OriginMeters = -500.0f;

        private readonly ArchonBaseRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public ArchonBaseMinimapSceneSource(ArchonBaseRuntimeController ctrl)
        {
            _ctrl = ctrl;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, TileMeters, StepMeters,
                walkable: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    ArchonBaseWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    float fy = ArchonBaseWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok ? Mathf.RoundToInt(fy / StepMeters) : 0;
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null ? _ctrl.CurrentDistrictBanner : ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Arconde", "Archon Fortress").ToUpperInvariant();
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

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
            => _ctrl != null && _ctrl.TryNavigateToWorldPoint(worldX, worldZ);

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (_ctrl != null)
                return _ctrl.TryGetActiveWalkDestination(out worldX, out worldZ);
            worldX = 0f;
            worldZ = 0f;
            return false;
        }
    }

    /// <summary>
    /// Controlador Runtime da <b>Fortaleza Imperial Arconde</b> (<c>Scene_ArchonBase.unity</c>, 1000m x 1000m):
    /// - Exploracao em 3a pessoa WASD + camera orbital sobre cidadela obsidiana/carmesim;
    /// - Carregamento plug-and-play <c>Resources.Load(Models/ArchonBase/...)</c> com fallback 3D real
    ///   (zero caixas cinzas e zero retrabalho ao colar os FBXs definitivos);
    /// - 9 predios imperiais e 6 Generais Arcondes em pedestais do Conselho de Guerra com retratos PNG reais;
    /// - Interagiveis [F] validados por <see cref="InteractableVisualGuard"/> e lancamento direto da
    ///   Conquista Planetaria RTS via <see cref="SquadBattleLauncher.LaunchPlanetaryConquest"/>;
    /// - Zero emojis ou glifos Unicode proibidos em textos de UI (somente PNGs reais).
    /// </summary>
    public sealed class ArchonBaseRuntimeController : MonoBehaviour
    {
        private const string IconArchonCitadelPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel";
        private const string IconArchonDockPath = "Textures/UI/ArchonBase/Icons/icon_archon_dock";
        private const string IconArchonExtractorPath = "Textures/UI/ArchonBase/Icons/icon_archon_extractor";
        private const string IconArchonAltarPath = "Textures/UI/ArchonBase/Icons/icon_archon_altar";
        private const string IconLaunchShipPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string IconPcClosePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";
        private const string IconPcStarPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_star";
        private const string IconPcCheckPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_check";
        private const string IconPcGatePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_archon_gate";
        private const string IconPcWarningPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_warning";
        private const string BgArchonCouncilPath = "Textures/UI/ArchonBase/bg_archon_fortress_council";
        private const string BgArchonDockPath = "Textures/UI/ArchonBase/bg_archon_dock_bay";
        private const string BgArchonExtractorPath = "Textures/UI/ArchonBase/bg_archon_dark_extractor";
        private const string BgWarRoomFallbackPath = "Textures/UI/PlanetaryConquest/bg_conquest_war_room";
        private const string FrameArchonModalPath = "Textures/UI/PlanetaryConquest/frame_conquest_modal_archon";
        private const string FrameGeneralCardPath = "Textures/UI/ArchonBase/frame_archon_general_card";
        private const string FrameCardSlotFallbackPath = "Textures/UI/PlanetaryConquest/frame_conquest_card_slot";
        private const string MalakorGeneralId = "gen_archon_malakor_avatar";

        private static readonly string[] AllFiftyDriveFbxPaths =
        {
            // Models/ArchonBase/ (11)
            "Models/ArchonBase/archon_cathedral_citadel",
            "Models/ArchonBase/archon_citadel_portal",
            "Models/ArchonBase/archon_crimson_spire_tower",
            "Models/ArchonBase/archon_dark_extractor",
            "Models/ArchonBase/archon_dock_beacon",
            "Models/ArchonBase/archon_generals_altar",
            "Models/ArchonBase/archon_legion_crypt",
            "Models/ArchonBase/archon_monster_abyss_pit",
            "Models/ArchonBase/archon_starship_dock",
            "Models/ArchonBase/archon_void_pylon",
            "Models/ArchonBase/archon_war_obelisk",
            // Models/ArchonBase/Props/ (14)
            "Models/ArchonBase/Props/archon_barricade",
            "Models/ArchonBase/Props/archon_bridge",
            "Models/ArchonBase/Props/archon_crimson_brazier",
            "Models/ArchonBase/Props/archon_crimson_crystal_node",
            "Models/ArchonBase/Props/archon_dark_citadel_spire",
            "Models/ArchonBase/Props/archon_defense_turret",
            "Models/ArchonBase/Props/archon_floor_tile",
            "Models/ArchonBase/Props/archon_guardian_statue",
            "Models/ArchonBase/Props/archon_wall_straight",
            "Models/ArchonBase/Props/archon_wall_tower",
            "Models/ArchonBase/Props/archon_war_banner",
            "Models/ArchonBase/Props/prop_creep_camp_ring",
            "Models/ArchonBase/Props/prop_ruined_monolith",
            "Models/ArchonBase/Props/resource_organic_spore_node",
            // Models/ArchonBase/Units/ (1)
            "Models/ArchonBase/Units/void_drone",
            // Models/SquadBattle/Base/ (12)
            "Models/SquadBattle/Base/anu_astral_lyceum",
            "Models/SquadBattle/Base/anu_astral_shrine",
            "Models/SquadBattle/Base/anu_barracks",
            "Models/SquadBattle/Base/anu_citadel",
            "Models/SquadBattle/Base/anu_defense_turret",
            "Models/SquadBattle/Base/anu_forge",
            "Models/SquadBattle/Base/anu_mine_refinery",
            "Models/SquadBattle/Base/anu_monster_sanctuary",
            "Models/SquadBattle/Base/anu_relay_beacon",
            "Models/SquadBattle/Base/anu_ship_hangar",
            "Models/SquadBattle/Base/anu_spire_tower",
            "Models/SquadBattle/Base/anu_supply_pylon",
            // Models/SquadBattle/Base/Props/ (9)
            "Models/SquadBattle/Base/Props/anu_barricade",
            "Models/SquadBattle/Base/Props/anu_bridge",
            "Models/SquadBattle/Base/Props/anu_crystal_brazier",
            "Models/SquadBattle/Base/Props/anu_floor_tile",
            "Models/SquadBattle/Base/Props/anu_gatehouse",
            "Models/SquadBattle/Base/Props/anu_guardian_statue",
            "Models/SquadBattle/Base/Props/anu_wall_corner_tower",
            "Models/SquadBattle/Base/Props/anu_wall_straight",
            "Models/SquadBattle/Base/Props/anu_war_banner",
            // Extra manifest slots (3: war_table + collector/ship check slots to complete 50)
            "Models/ArchonBase/archon_war_table",
            "Models/Props/collector_concept_01_spider_rover",
            "Models/Props/collector_concept_02_hover_drone"
        };

        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 18f;
        public float OrbitDistanceMeters = 11.2f;

        public Transform HeroTransform => _heroActor;
        public int LoadedDropInCount { get; private set; }
        public int LoadedFallbackCount { get; private set; }
        public int LoadedScenicPropCount { get; private set; }
        public int LoadedProceduralFallbackCount { get; private set; }
        public string CurrentDistrictBanner { get; private set; } = "FORTALEZA IMPERIAL ARCONDE";

        private GameSession _session;
        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Material, Material> _tintedMatCache = new Dictionary<Material, Material>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly Dictionary<(int TexId, int BorderPx), Sprite> _runtimeSprites = new Dictionary<(int, int), Sprite>();
        private readonly Dictionary<string, GameObject> _buildingObjects = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ArchonBaseInteractableStation> _interactables = new List<ArchonBaseInteractableStation>();
        private readonly List<(Transform Tr, Vector3 BasePos, float Phase, float Amp, float Speed)> _floatingShips =
            new List<(Transform, Vector3, float, float, float)>();
        private readonly List<(Transform Tr, Vector3 Center, float Radius, float Speed, float Phase)> _patrolSentinels =
            new List<(Transform, Vector3, float, float, float)>();
        private readonly List<(Transform Tr, Vector3 Center, float Radius, float HoverHeight, float Speed, float Phase)> _dronePatrols =
            new List<(Transform, Vector3, float, float, float, float)>();
        private readonly Dictionary<string, bool> _manifestLoadStatus = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private readonly List<(string Path, bool Exists)> _cachedManifestEntries = new List<(string, bool)>();
        private bool _manifestCacheBuilt;
        private int _cachedManifestOkCount;

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        private ArchonBaseInteractableStation _nearestStation;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private const string ArchonModalOwnerId = "archon_base_modal";
        private bool _modalOpen;
        private bool _warCouncilOpen;
        private bool _briefingOpen;
        private PlanetDiscover.Presentation.UI.PlanetaryConquest.PlanetaryConquestBriefingModalView _activeBriefingModal;
        private ActiveDedicatedModalKind _activeDedicatedModal = ActiveDedicatedModalKind.None;
        private ArchonBaseGeneralSpec _activeDossierGeneral;
        private GameObject _dedicatedModalRootGo;
        private GameplayUiRuntime _gameplayUi;
        private KharDunHudMinimap _minimap;
        private ArchonBaseMinimapSceneSource _minimapSource;
        private const float MapWalkWaypointAdvanceMeters = 1.0f;
        private const float MapWalkStuckTimeoutSeconds = 0.85f;
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>(32);
        private int _mapWalkIndex;
        private bool _hasMapWalkTarget;
        private float _mapWalkDestX;
        private float _mapWalkDestZ;
        private float _mapWalkStuckTimer;
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _zoneBannerText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;

        private GameObject _warCouncilRootGo;
        private GameLanguage _warCouncilBuiltLang;
        private GameLanguage _hudBuiltLang;
        private Text _warCouncilSelectedText;
        private Text _btnWarCouncilLbl;
        private Text _btnReturnShipLbl;
        private readonly List<Button> _difficultyButtons = new List<Button>();
        private readonly List<Image> _difficultyBtnImages = new List<Image>();
        private readonly List<WarCouncilCardRef> _warCouncilCards = new List<WarCouncilCardRef>();
        private readonly Dictionary<string, GeneralPedestalVisualRef> _generalPedestalVisuals =
            new Dictionary<string, GeneralPedestalVisualRef>(StringComparer.OrdinalIgnoreCase);
        private SquadRtsAudioRouter _rtsAudio;
        private bool _ambienceActive;
        private bool _ambienceSuspended;
        private ArchonBaseGeneralSpec _selectedGeneral;
        private SquadAiDifficulty _selectedDifficulty = SquadAiDifficulty.Normal;
        private IReadOnlyList<ArchonBaseGeneralSpec> _generals;
        private IReadOnlyList<PlanetaryHabitatDef> _habitats;

        private enum ArchonColliderMode
        {
            DefaultBox = 0,
            ArchwayPillars = 1,
            MeshBoundsBox = 2
        }

        private enum ActiveDedicatedModalKind
        {
            None = 0,
            StarshipDock = 1,
            GeneralsAltar = 2,
            CitadelPortal = 3,
            DarkExtractor = 4,
            GeneralDossier = 5
        }

        private sealed class WarCouncilCardRef
        {
            public Image CardBg;
            public Image SelectionAccent;
            public Image PortraitImg;
            public Text NameTxt;
            public Text RoleTxt;
            public Text ChallengeLbl;
            public ArchonBaseGeneralSpec Spec;
        }

        private sealed class GeneralPedestalVisualRef
        {
            public string GeneralId;
            public MeshRenderer BaseRenderer;
            public MeshRenderer RingRenderer;
            public Light AuraLight;
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private const string MissingLocSentinel = "__PD_LOC_MISSING__";

        private static string Pick7(GameLanguage lang, string en, string br, string pt, string ch, string fr, string al, string ar)
        {
            switch (lang)
            {
                case GameLanguage.EN: return en;
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.CH: return ch;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        private static string L7(string en, string br, string pt, string ch, string fr, string al, string ar)
            => Pick7(LocalizationCatalog.ActiveLanguage, en, br, pt, ch, fr, al, ar);

        private static string Format7(string en, string br, string pt, string ch, string fr, string al, string ar, params object[] args)
        {
            string pattern = L7(en, br, pt, ch, fr, al, ar);
            if (args == null || args.Length == 0)
                return pattern;
            try { return string.Format(pattern, args); }
            catch (FormatException) { return pattern; }
        }

        private static string LocOr7(GameLanguage lang, string key, string en, string br, string pt, string ch, string fr, string al, string ar)
        {
            string val = ConquestLocalization.Get(lang, key, MissingLocSentinel, MissingLocSentinel);
            if (!string.IsNullOrEmpty(val) && !string.Equals(val, MissingLocSentinel, StringComparison.Ordinal))
                return val;
            return Pick7(lang, en, br, pt, ch, fr, al, ar);
        }

        private static string LocOr7(string key, string en, string br, string pt, string ch, string fr, string al, string ar)
            => LocOr7(LocalizationCatalog.ActiveLanguage, key, en, br, pt, ch, fr, al, ar);

        private static string LocFormatOr7(string key, string en, string br, string pt, string ch, string fr, string al, string ar, params object[] args)
        {
            string pattern = LocOr7(LocalizationCatalog.ActiveLanguage, key, en, br, pt, ch, fr, al, ar);
            if (args == null || args.Length == 0)
                return pattern;
            try { return string.Format(pattern, args); }
            catch (FormatException) { return pattern; }
        }
        private bool IsUiBlockingMovement =>
            SquadBattleLauncher.IsActive
            || _modalOpen
            || _warCouncilOpen
            || _briefingOpen
            || (_gameplayUi != null && _gameplayUi.IsBlockingWorld())
            || UIInputBlocker.IsModalOpen;

        private void SyncModalInputAndCursor()
        {
            bool anyOpen = _modalOpen || _warCouncilOpen || _briefingOpen;
            if (anyOpen) _orbitDragging = false;
            UIInputBlocker.SetModalOpen(ArchonModalOwnerId, anyOpen);
            GameCursorTheme.SetUiPointerRequired(ArchonModalOwnerId, anyOpen);
        }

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
            MainCamera.backgroundColor = new Color(0.08f, 0.03f, 0.07f, 1f);
        }

        private void Start() => InitializeRuntime();

        public void InitializeRuntime(GameSession injectedSession = null)
        {
            if (_heroActor != null) return;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(11900);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _session.CurrentSaveSceneName = ArchonBaseWorldData.SceneName;
            _session.CurrentSaveLocationLabel = "Fortaleza Imperial Arconde";
            _session.MarkArchonBaseVisited();

            _generals = ArchonBaseWorldData.GetGenerals();
            _habitats = ArchonBaseWorldData.GetPlanetaryHabitats();
            if (_generals.Count > 0) _selectedGeneral = _generals[0];

            BuildFortressWorld();
            SpawnHero();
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
                    bgm.PlayBgm(GameBgmTrack.ArchonBase);
                }
                _rtsAudio = SquadRtsAudioRouter.EnsureOn(gameObject);
                _rtsAudio?.StartBattleAmbience(isArchonBase: true);
                _ambienceActive = _rtsAudio != null;
                _ambienceSuspended = false;
            }

            int invalidInteractables = InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "ArchonBase");
            if (invalidInteractables > 0)
            {
                Debug.LogError($"{InteractableVisualGuard.LogTag} ArchonBase iniciou com {invalidInteractables} interagível(is) sem visual 3D válido.");
            }
            ShowToast(
                ConquestLocalization.Format(
                    "archon.welcome_toast",
                    "{0} - Acesse a Mesa de Guerra [F] para iniciar a Conquista Planetaria RTS.",
                    "{0} - Approach the War Table [F] to launch Planetary Conquest RTS.",
                    ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Arconde", "Archon Fortress")),
                5.0f);
        }

        private void BuildFortressWorld()
        {
            var root = new GameObject("ArchonBase_World3D");
            root.transform.SetParent(transform, false);

            ConfigureAtmosphereAndLighting(root.transform);

            EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase8_EclipsePerpetuoTwinSunHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);
            BiomeVisualPolishUtility.EnsureBiomePostVolume(root.transform, "ArchonBase_PostVolume", BiomePostPreset.ArchonImperial);

            BuildFortressTerrain(root.transform);
            BuildAvenueRunesAndDecorRings(root.transform);
            BuildPlugAndPlayBuildings(root.transform);
            BuildGeneralCouncilPedestals(root.transform);
            BuildCanonicalInteractables(root.transform);
            BuildScenicProps(root.transform);
            BuildEntranceColonnade(root.transform);
            BuildOuterCalderaDressing(root.transform);
            BuildAmbientVoidPatrols(root.transform);
            BuildCrimsonEmberParticles(root.transform, "Embers_Altar", new Vector3(ArchonBaseWorldData.AltarCenterX, 3.0f, ArchonBaseWorldData.AltarCenterZ), 6.0f);
            BuildCrimsonEmberParticles(root.transform, "Embers_WarTable", new Vector3(ArchonBaseWorldData.WarTableX, 2.2f, ArchonBaseWorldData.WarTableZ), 4.0f);
            BuildCrimsonEmberParticles(root.transform, "Embers_CitadelGate", new Vector3(ArchonBaseWorldData.CitadelPortalX, 7.5f, ArchonBaseWorldData.CitadelPortalZ), 6.5f);
        }

        private static void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.12f, 0.045f, 0.095f, 1f);
            RenderSettings.fogDensity = 0.0024f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.14f, 0.28f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.14f, 0.18f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.10f, 1f);

            var sunGo = new GameObject("Archon_EclipseSun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(34f, -42f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.96f, 0.54f, 0.44f, 1f);
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;

            var rimGo = new GameObject("Archon_VoidRimLight");
            rimGo.transform.SetParent(root, false);
            rimGo.transform.rotation = Quaternion.Euler(26f, 148f, 0f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(0.56f, 0.34f, 0.88f, 1f);
            rim.intensity = 0.58f;
            rim.shadows = LightShadows.None;
        }

        private static void BuildFortressTerrain(Transform root)
        {
            var cfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_ArchonBase_ObsidianAAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/mat_slate_armor",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/ground_asphalt",
                    "Textures/PBR/ground_mud"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/mat_slate_armor_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/ground_asphalt_normal",
                    "Textures/PBR/ground_mud_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.24f, 0.18f, 0.22f, 1f),
                    new Color(0.16f, 0.13f, 0.17f, 1f),
                    new Color(0.22f, 0.19f, 0.26f, 1f),
                    new Color(0.46f, 0.12f, 0.20f, 1f),
                    new Color(0.14f, 0.12f, 0.16f, 1f),
                    new Color(0.18f, 0.11f, 0.13f, 1f)
                },
                LayerScales = new[] { 14.0f, 12.0f, 10.0f, 12.0f, 11.0f, 13.0f },
                LayerSmoothness = new[] { 0.28f, 0.32f, 0.38f, 0.42f, 0.34f, 0.28f },
                EmissiveColor = new Color(0.95f, 0.16f, 0.24f, 1f),
                EmissiveIntensity = 0.92f,
                EmissivePulseSpeed = 0.85f,
                WetSmoothness = 0.42f,
                WetDarken = 0.26f,
                MacroStrength = 0.28f,
                HeightBlendContrast = 1.65f,
                TriplanarStartSlope = 0.28f,
                TriplanarSharpness = 4.2f,
                NormalStrength = 1.15f,
                SplatResolution = 512,
                WorldSizeMeters = ArchonBaseWorldData.HalfExtentMeters * 2f
            };

            PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "ArchonBase_ObsidianTerrain",
                sizeMeters: ArchonBaseWorldData.HalfExtentMeters * 2f,
                sampleVisualY: ArchonBaseWorldData.SampleTerrainVisualY,
                sampleSoil: ArchonBaseWorldData.ComputeSoilWeights,
                cfg: cfg,
                chunksPerSide: 6,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void BuildAvenueRunesAndDecorRings(Transform root)
        {
            var crimsonGlowMat = GetOrCreateMaterial(
                "ArchonCrimsonGlow",
                new Color(0.92f, 0.14f, 0.24f, 1f),
                0.08f, 0.42f,
                new Color(1.00f, 0.16f, 0.26f) * 2.2f);
            var obsidianRingMat = GetOrCreateMaterial(
                "ArchonObsidianSlab",
                new Color(0.11f, 0.09f, 0.14f, 1f),
                0.14f, 0.36f,
                null,
                "Textures/PBR/mat_slate_armor");

            float altarY = ArchonBaseWorldData.SampleTerrainVisualY(ArchonBaseWorldData.AltarCenterX, ArchonBaseWorldData.AltarCenterZ);
            var daisBase = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            daisBase.name = "CouncilDais_ObsidianBase";
            DestroySafe(daisBase.GetComponent<Collider>());
            daisBase.transform.SetParent(root, false);
            daisBase.transform.position = new Vector3(ArchonBaseWorldData.AltarCenterX, altarY - 0.10f, ArchonBaseWorldData.AltarCenterZ);
            daisBase.transform.localScale = new Vector3(68f, 0.16f, 68f);
            daisBase.GetComponent<MeshRenderer>().sharedMaterial = obsidianRingMat;

            var daisRing = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            daisRing.name = "CouncilDais_CrimsonRing";
            DestroySafe(daisRing.GetComponent<Collider>());
            daisRing.transform.SetParent(root, false);
            daisRing.transform.position = new Vector3(ArchonBaseWorldData.AltarCenterX, altarY + 0.02f, ArchonBaseWorldData.AltarCenterZ);
            daisRing.transform.localScale = new Vector3(24f, 0.03f, 24f);
            daisRing.GetComponent<MeshRenderer>().sharedMaterial = crimsonGlowMat;

            float wtY = ArchonBaseWorldData.SampleTerrainVisualY(ArchonBaseWorldData.WarTableX, ArchonBaseWorldData.WarTableZ);
            var wtRing = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            wtRing.name = "WarTable_CrimsonRing";
            DestroySafe(wtRing.GetComponent<Collider>());
            wtRing.transform.SetParent(root, false);
            wtRing.transform.position = new Vector3(ArchonBaseWorldData.WarTableX, wtY + 0.03f, ArchonBaseWorldData.WarTableZ);
            wtRing.transform.localScale = new Vector3(14f, 0.03f, 14f);
            wtRing.GetComponent<MeshRenderer>().sharedMaterial = crimsonGlowMat;
        }

        private static bool IsInteractableBuildingAssetKey(string assetKey)
        {
            return string.Equals(assetKey, ArchonBaseWorldData.KeyGeneralsAltar, StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetKey, ArchonBaseWorldData.KeyStarshipDock, StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetKey, ArchonBaseWorldData.KeyDarkExtractor, StringComparison.OrdinalIgnoreCase);
        }

        private void BuildPlugAndPlayBuildings(Transform root)
        {
            var host = new GameObject("ArchonBase_NineBuildings_PlugAndPlay");
            host.transform.SetParent(root, false);
            _buildingObjects.Clear();

            var buildings = ArchonBaseWorldData.GetBuildings();
            for (int i = 0; i < buildings.Count; i++)
            {
                var b = buildings[i];
                float y = ArchonBaseWorldData.SampleTerrainVisualY(b.PosX, b.PosZ);
                var go = SpawnPlugAndPlayModel(
                    host.transform,
                    "Building_" + b.AssetKey,
                    b.PrimaryModelResourcePath,
                    b.FallbackModelResourcePath,
                    b.ArchitecturalFallbackPath,
                    new Vector3(b.PosX, y, b.PosZ),
                    b.YawDegrees,
                    b.TargetHeightMeters,
                    b.SolidCollider,
                    isInteractable: IsInteractableBuildingAssetKey(b.AssetKey),
                    applyObsidianTintOnFallback: true,
                    out bool usedDropIn);

                _buildingObjects[b.AssetKey] = go;
                _manifestLoadStatus[b.AssetKey] = usedDropIn;
                AddPointLight(
                    go.transform,
                    "Light_" + b.AssetKey,
                    new Vector3(0f, Mathf.Clamp(b.TargetHeightMeters * 0.55f, 4f, 14f), 0f),
                    new Color(0.96f, 0.22f, 0.30f),
                    b.AssetKey == ArchonBaseWorldData.KeyCathedralCitadel ? 6.0f : 3.2f,
                    b.AssetKey == ArchonBaseWorldData.KeyCathedralCitadel ? 48f : 26f);
            }
        }

        private void BuildGeneralCouncilPedestals(Transform root)
        {
            var host = new GameObject("ArchonBase_SixGenerals_Council");
            host.transform.SetParent(root, false);
            _generalPedestalVisuals.Clear();

            var pedMat = GetOrCreateMaterial(
                "ArchonGeneralPedestal",
                new Color(0.14f, 0.11f, 0.18f, 1f),
                0.16f, 0.38f,
                new Color(0.32f, 0.06f, 0.10f),
                "Textures/PBR/mat_basalt_ore");
            var ringMat = GetOrCreateMaterial(
                "ArchonPedestalRing",
                new Color(0.94f, 0.18f, 0.28f, 1f),
                0.10f, 0.42f,
                new Color(1.00f, 0.18f, 0.26f) * 2.0f);

            for (int i = 0; i < _generals.Count; i++)
            {
                var g = _generals[i];
                float baseY = ArchonBaseWorldData.SampleTerrainVisualY(g.PosX, g.PosZ);

                var slot = new GameObject("GeneralPedestal_" + g.GeneralId);
                slot.transform.SetParent(host.transform, false);
                slot.transform.position = new Vector3(g.PosX, baseY, g.PosZ);
                slot.transform.rotation = Quaternion.Euler(0f, g.YawDegrees, 0f);

                const float pedestalHeight = 1.05f;
                var pedBaseGo = WorldSculptedPrimitiveUtility.CreateLocalColumn(
                    "PedestalBase_" + g.GeneralId,
                    slot.transform,
                    new Vector3(0f, pedestalHeight * 0.5f, 0f),
                    new Vector3(2.4f, pedestalHeight * 0.5f, 2.4f),
                    pedMat,
                    addCollider: true);

                var glowRing = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                glowRing.name = "PedestalRing_" + g.GeneralId;
                DestroySafe(glowRing.GetComponent<Collider>());
                glowRing.transform.SetParent(slot.transform, false);
                glowRing.transform.localPosition = new Vector3(0f, pedestalHeight + 0.02f, 0f);
                glowRing.transform.localScale = new Vector3(3.6f, 0.04f, 3.6f);
                var ringRenderer = glowRing.GetComponent<MeshRenderer>();
                ringRenderer.sharedMaterial = ringMat;

                SpawnPlugAndPlayModel(
                    slot.transform,
                    "Model_" + g.GeneralId,
                    g.PrimaryModelResourcePath,
                    g.FallbackModelResourcePath,
                    null,
                    new Vector3(g.PosX, baseY + pedestalHeight, g.PosZ),
                    g.YawDegrees,
                    g.TargetHeightMeters,
                    solidCollider: false,
                    isInteractable: true,
                    applyObsidianTintOnFallback: false,
                    out bool usedDropIn);

                var genVisualGo = slot.transform.Find("Model_" + g.GeneralId)?.gameObject;
                if (genVisualGo != null)
                {
                    string animModelPath = usedDropIn ? g.PrimaryModelResourcePath : g.FallbackModelResourcePath;
                    UniversalMonsterIdleAndCombatAnimator.Attach(genVisualGo, animModelPath, g.TargetHeightMeters);
                }

                _manifestLoadStatus[g.GeneralId] = usedDropIn;
                var auraLight = AddPointLight(slot.transform, "Light_" + g.GeneralId, new Vector3(0f, pedestalHeight + 2.4f, 1.2f), new Color(1.00f, 0.28f, 0.34f), 2.6f, 14f);

                _generalPedestalVisuals[g.GeneralId] = new GeneralPedestalVisualRef
                {
                    GeneralId = g.GeneralId,
                    BaseRenderer = pedBaseGo != null ? pedBaseGo.GetComponent<MeshRenderer>() : null,
                    RingRenderer = ringRenderer,
                    AuraLight = auraLight
                };
                RefreshGeneralPedestalVisual(g.GeneralId);

                AddStation(
                    slot,
                    ArchonBaseInteractKind.GeneralPedestal,
                    g.GeneralId,
                    $"{g.DisplayNamePt} - {g.TitlePt}",
                    $"{g.DisplayNameEn} - {GetGeneralTitle(g, GameLanguage.EN)}",
                    g.LorePt,
                    GetGeneralLore(g, GameLanguage.EN),
                    4.8f);
            }
        }

        private void RefreshAllGeneralPedestals()
        {
            if (_generals == null) return;
            for (int i = 0; i < _generals.Count; i++)
                RefreshGeneralPedestalVisual(_generals[i].GeneralId);
        }

        private void RefreshGeneralPedestalVisual(string generalId)
        {
            if (string.IsNullOrEmpty(generalId)) return;
            if (!_generalPedestalVisuals.TryGetValue(generalId, out var vis) || vis == null) return;

            bool defeated = _session != null && _session.IsArchonGeneralDefeated(generalId);
            if (vis.BaseRenderer != null)
            {
                var baseMat = defeated
                    ? GetOrCreateMaterial(
                        "ArchonGeneralPedestalDefeated",
                        new Color(0.10f, 0.14f, 0.13f, 1f),
                        0.12f, 0.30f,
                        new Color(0.06f, 0.16f, 0.12f),
                        "Textures/PBR/mat_basalt_ore")
                    : GetOrCreateMaterial(
                        "ArchonGeneralPedestal",
                        new Color(0.14f, 0.11f, 0.18f, 1f),
                        0.16f, 0.38f,
                        new Color(0.32f, 0.06f, 0.10f),
                        "Textures/PBR/mat_basalt_ore");
                vis.BaseRenderer.sharedMaterial = baseMat;
            }
            if (vis.RingRenderer != null)
            {
                var ringMat = defeated
                    ? GetOrCreateMaterial(
                        "ArchonPedestalRingDefeated",
                        new Color(0.20f, 0.44f, 0.36f, 1f),
                        0.08f, 0.32f,
                        new Color(0.14f, 0.42f, 0.32f) * 0.45f)
                    : GetOrCreateMaterial(
                        "ArchonPedestalRing",
                        new Color(0.94f, 0.18f, 0.28f, 1f),
                        0.10f, 0.42f,
                        new Color(1.00f, 0.18f, 0.26f) * 2.0f);
                vis.RingRenderer.sharedMaterial = ringMat;
            }
            if (vis.AuraLight != null)
            {
                vis.AuraLight.color = defeated ? new Color(0.28f, 0.72f, 0.56f) : new Color(1.00f, 0.28f, 0.34f);
                vis.AuraLight.intensity = defeated ? 0.75f : 2.6f;
                vis.AuraLight.range = defeated ? 8.5f : 14f;
            }
        }

        private void BuildCanonicalInteractables(Transform root)
        {
            var host = new GameObject("ArchonBase_Interactables");
            host.transform.SetParent(root, false);

            var specs = ArchonBaseWorldData.GetInteractables();
            for (int i = 0; i < specs.Count; i++)
            {
                var st = specs[i];
                float y = ArchonBaseWorldData.SampleTerrainVisualY(st.PosX, st.PosZ);
                // Reaproveita o predio ja instanciado para eliminar Z-fighting/malha duplicada (ex.: Altar, Doca e Extrator)
                if (!string.IsNullOrEmpty(st.AttachToBuildingAssetKey)
                    && _buildingObjects.TryGetValue(st.AttachToBuildingAssetKey, out var existingBuilding)
                    && existingBuilding != null)
                {
                    ClampInteractableBuildingBeforeStation(
                        existingBuilding,
                        new Vector3(st.PosX, y, st.PosZ),
                        ArchonBaseWorldData.MaxInteractableHorizontalExtentMeters);
                    if (!string.IsNullOrEmpty(st.StationId)
                        && _manifestLoadStatus.TryGetValue(st.AttachToBuildingAssetKey, out bool buildingUsedDropIn))
                    {
                        _manifestLoadStatus[st.StationId] = buildingUsedDropIn;
                    }
                    AddStation(existingBuilding, st.Kind, st.RefId, st.DisplayNamePt, st.DisplayNameEn, st.DescriptionPt, st.DescriptionEn, st.SearchRadiusMeters);
                    continue;
                }

                var colliderMode = st.Kind == ArchonBaseInteractKind.CitadelPortal
                    ? ArchonColliderMode.ArchwayPillars
                    : ArchonColliderMode.DefaultBox;
                var go = SpawnPlugAndPlayModel(
                    host.transform,
                    "Interactable_" + st.StationId,
                    st.PrimaryModelResourcePath,
                    st.FallbackModelResourcePath,
                    null,
                    new Vector3(st.PosX, y, st.PosZ),
                    st.YawDegrees,
                    st.TargetHeightMeters,
                    st.SolidCollider,
                    isInteractable: true,
                    applyObsidianTintOnFallback: st.Kind == ArchonBaseInteractKind.CitadelPortal || st.Kind == ArchonBaseInteractKind.WarTable,
                    out bool usedDropIn,
                    countAsFallback: true,
                    colliderMode: colliderMode);

                if (!string.IsNullOrEmpty(st.StationId))
                    _manifestLoadStatus[st.StationId] = usedDropIn;

                AddStation(go, st.Kind, st.RefId, st.DisplayNamePt, st.DisplayNameEn, st.DescriptionPt, st.DescriptionEn, st.SearchRadiusMeters);
                AddPointLight(
                    go.transform,
                    "Beacon_" + st.StationId,
                    new Vector3(0f, Mathf.Clamp(st.TargetHeightMeters * 0.85f, 2.2f, 8.5f), 0f),
                    st.Kind == ArchonBaseInteractKind.StarshipDock ? new Color(0.55f, 0.78f, 1.00f) : new Color(1.00f, 0.24f, 0.30f),
                    3.8f,
                    22f);
            }
        }

        private static void ClampInteractableBuildingBeforeStation(GameObject root, Vector3 targetAnchorPos, float maxHorizMeters)
        {
            if (root == null) return;
            float maxOffset = maxHorizMeters * 0.5f;

            Vector3 anchor = root.transform.position;
            float anchorDx = anchor.x - targetAnchorPos.x;
            float anchorDz = anchor.z - targetAnchorPos.z;
            if (anchorDx * anchorDx + anchorDz * anchorDz > maxOffset * maxOffset)
            {
                Vector2 clamped = Vector2.ClampMagnitude(new Vector2(anchorDx, anchorDz), maxOffset);
                float groundY = ArchonBaseWorldData.SampleTerrainVisualY(targetAnchorPos.x + clamped.x, targetAnchorPos.z + clamped.y);
                root.transform.position = new Vector3(targetAnchorPos.x + clamped.x, groundY, targetAnchorPos.z + clamped.y);
            }

            if (!TryComputeCombinedBounds(root, out var bounds)) return;
            float curHoriz = Mathf.Max(bounds.size.x, bounds.size.z);
            if (curHoriz > maxHorizMeters && curHoriz > 0.05f)
            {
                float factor = Mathf.Clamp(maxHorizMeters / curHoriz, 0.01f, 1f);
                float baseY = root.transform.position.y;
                root.transform.localScale *= factor;
                if (TryComputeCombinedBounds(root, out var scaledBounds))
                    root.transform.position += new Vector3(0f, baseY - scaledBounds.min.y, 0f);
            }

            if (TryComputeCombinedBounds(root, out var finalBounds))
            {
                float centerDx = root.transform.position.x - finalBounds.center.x;
                float centerDz = root.transform.position.z - finalBounds.center.z;
                float distSq = centerDx * centerDx + centerDz * centerDz;
                if (distSq > maxOffset * maxOffset)
                {
                    float dist = Mathf.Sqrt(distSq);
                    float shift = dist - maxOffset;
                    Vector3 delta = new Vector3((centerDx / dist) * shift, 0f, (centerDz / dist) * shift);
                    bool shiftedModel = false;
                    for (int c = 0; c < root.transform.childCount; c++)
                    {
                        var child = root.transform.GetChild(c);
                        if (child != null && child.name.EndsWith("_Model", StringComparison.Ordinal))
                        {
                            child.position += delta;
                            shiftedModel = true;
                        }
                    }

                    if (shiftedModel)
                    {
                        var rootColliders = root.GetComponents<BoxCollider>();
                        if (rootColliders.Length == 1 && rootColliders[0] != null
                            && TryComputeLocalBounds(root, out var shiftedLocalBounds))
                        {
                            var col = rootColliders[0];
                            col.center = new Vector3(shiftedLocalBounds.center.x, col.center.y, shiftedLocalBounds.center.z);
                        }
                        else if (rootColliders.Length > 1)
                        {
                            Vector3 localDelta = root.transform.InverseTransformVector(delta);
                            for (int k = 0; k < rootColliders.Length; k++)
                            {
                                if (rootColliders[k] != null)
                                    rootColliders[k].center += localDelta;
                            }
                        }
                    }
                }
            }
        }

        private void BuildScenicProps(Transform root)
        {
            var host = new GameObject("ArchonBase_ScenicProps");
            host.transform.SetParent(root, false);

            var props = ArchonBaseWorldData.GetScenicProps();
            for (int i = 0; i < props.Count; i++)
            {
                var sp = props[i];
                bool isStraightWall = !string.IsNullOrEmpty(sp.ResourcePath)
                    && sp.ResourcePath.IndexOf("archon_wall_straight", StringComparison.OrdinalIgnoreCase) >= 0;
                var go = SpawnPlugAndPlayModel(
                    host.transform,
                    sp.SlotId,
                    null,
                    sp.ResourcePath,
                    null,
                    new Vector3(sp.PosX, sp.PosY, sp.PosZ),
                    sp.YawDegrees,
                    sp.TargetHeightMeters,
                    sp.SolidCollider,
                    isInteractable: false,
                    applyObsidianTintOnFallback: sp.ApplyObsidianTint,
                    out _,
                    countAsFallback: false,
                    colliderMode: isStraightWall ? ArchonColliderMode.MeshBoundsBox : ArchonColliderMode.DefaultBox);

                if (sp.IsFloatingShip)
                    _floatingShips.Add((go.transform, go.transform.position, i * 1.13f, 1.35f, 0.55f + (i % 3) * 0.14f));
            }
        }

        private void BuildEntranceColonnade(Transform root)
        {
            var host = new GameObject("ArchonBase_EntranceColonnade");
            host.transform.SetParent(root, false);

            var prefabCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            void Place(string path, string name, float x, float z, float yaw, float height, bool solid)
            {
                if (!prefabCache.TryGetValue(path, out var pf))
                {
                    pf = Resources.Load<GameObject>(path);
                    prefabCache[path] = pf;
                }
                if (pf == null) return;
                float y = ArchonBaseWorldData.SampleTerrainVisualY(x, z);
                SpawnCalderaProp(host.transform, pf, name, new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), height, solid, path);
            }

            // Colunata imperial emoldurando o spawn (0, -188) rumo ao Portao Sul
            Place("Models/ArchonBase/Props/archon_guardian_statue", "EntryStatue_SW", -12.0f, -196.0f, 58f, 6.8f, true);
            Place("Models/ArchonBase/Props/archon_guardian_statue", "EntryStatue_SE", 12.0f, -196.0f, -58f, 6.8f, true);
            Place("Models/ArchonBase/Props/archon_guardian_statue", "EntryStatue_NW", -10.5f, -180.5f, 92f, 7.6f, true);
            Place("Models/ArchonBase/Props/archon_guardian_statue", "EntryStatue_NE", 10.5f, -180.5f, -92f, 7.6f, true);

            Place("Models/ArchonBase/Props/archon_war_banner", "EntryBanner_W", -13.8f, -176.0f, 90f, 7.4f, false);
            Place("Models/ArchonBase/Props/archon_war_banner", "EntryBanner_E", 13.8f, -176.0f, -90f, 7.4f, false);

            float[] brazierZ = { -184.5f, -173.0f };
            for (int i = 0; i < brazierZ.Length; i++)
            {
                float bz = brazierZ[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    float bx = side * 7.8f;
                    float by = ArchonBaseWorldData.SampleTerrainVisualY(bx, bz);
                    Place("Models/ArchonBase/Props/archon_crimson_brazier", $"EntryBrazier_{i}_{(side < 0 ? "W" : "E")}", bx, bz, 0f, 3.1f, false);
                    if (i == 0)
                    {
                        AddPointLight(host.transform, $"EntryBrazierLight_{(side < 0 ? "W" : "E")}",
                            new Vector3(bx, by + 3.0f, bz), new Color(1.00f, 0.28f, 0.22f), 2.8f, 16f);
                        BuildCrimsonEmberParticles(host.transform, $"Embers_Entry_{(side < 0 ? "W" : "E")}",
                            new Vector3(bx, by + 2.4f, bz), 1.0f);
                    }
                }
            }
        }

        private void BuildOuterCalderaDressing(Transform root)
        {
            var host = new GameObject("ArchonBase_OuterCalderaDressing");
            host.transform.SetParent(root, false);

            string[] midPaths =
            {
                "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster",
                "Models/EnvironmentKit/Phase8/sec_obs_shard_cluster_hero",
                "Models/ArchonBase/Props/archon_crimson_crystal_node",
                "Models/EnvironmentKit/Phase3/fx_plant_ash_fern",
                "Models/EnvironmentKit/Phase8/eg_tree_eclipse_silhouette"
            };
            string[] ridgePaths =
            {
                "Models/EnvironmentKit/Phase8/f8_custom_penumbra_ridge_obelisk",
                "Models/EnvironmentKit/Phase3/fx_custom_magnetic_ash_spire",
                "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster",
                "Models/EnvironmentKit/Phase8/f8_eclipse_abyssal_wing_pillar",
                "Models/ArchonBase/Props/prop_ruined_monolith"
            };
            string[] rimPaths =
            {
                "Models/EnvironmentKit/Phase8/sec_obs_monolith_gate",
                "Models/EnvironmentKit/Phase8/f8_custom_penumbra_ridge_obelisk",
                "Models/EnvironmentKit/Phase3/fx_custom_magnetic_ash_spire",
                "Models/EnvironmentKit/Phase8/sec_obs_shard_cluster_hero"
            };
            const string brazierPoolPath = "Models/EnvironmentKit/Phase8/f8_sanctuary_stone_braziers";

            var prefabCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            GameObject LoadCached(string path)
            {
                if (!prefabCache.TryGetValue(path, out var pf))
                {
                    pf = Resources.Load<GameObject>(path);
                    prefabCache[path] = pf;
                }
                return pf;
            }

            bool IsClearOfApproachAndShips(float x, float z)
            {
                if (Mathf.Abs(x) < 34f && z < -180f && z > -280f) return false;
                if ((new Vector2(x - 232f, z + 38f)).sqrMagnitude < 900f) return false;
                if ((new Vector2(x - 184f, z + 92f)).sqrMagnitude < 700f) return false;
                if ((new Vector2(x - 196f, z - 18f)).sqrMagnitude < 700f) return false;
                return true;
            }

            var rng = new System.Random(88421);

            // Anel 1 (r=225..290m): rochas de escoria, fragmentos obsidiana, fetos de cinza e arvores eclipse
            for (int i = 0; i < 36; i++)
            {
                float ang = (i / 36f) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.12f;
                float r = Mathf.Lerp(225f, 290f, (float)rng.NextDouble());
                float x = Mathf.Cos(ang) * r;
                float z = Mathf.Sin(ang) * r;
                if (!IsClearOfApproachAndShips(x, z)) continue;

                string path = midPaths[rng.Next(midPaths.Length)];
                var pf = LoadCached(path);
                if (pf == null) continue;
                float h = path.Contains("fern") ? Mathf.Lerp(3.2f, 5.4f, (float)rng.NextDouble())
                        : path.Contains("tree") ? Mathf.Lerp(11f, 18f, (float)rng.NextDouble())
                        : Mathf.Lerp(7f, 16f, (float)rng.NextDouble());
                float y = ArchonBaseWorldData.SampleTerrainVisualY(x, z) - 0.35f;
                var rot = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 10f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 10f);
                SpawnCalderaProp(host.transform, pf, $"CalderaMid_{i}", new Vector3(x, y, z), rot, h, false, path);
            }

            // 6 Pocos de Braseiros Rituais na borda da caldeira (r=238..268m)
            var brazierPrefab = LoadCached(brazierPoolPath);
            var poolGlowMat = GetOrCreateMaterial(
                "ArchonCalderaMagmaPool",
                new Color(0.72f, 0.11f, 0.14f, 1f),
                0.08f, 0.38f,
                new Color(1.00f, 0.20f, 0.14f) * 1.45f);
            float[] poolAnglesDeg = { 18f, 68f, 128f, 178f, 226f, 326f };
            for (int i = 0; i < poolAnglesDeg.Length; i++)
            {
                float rad = poolAnglesDeg[i] * Mathf.Deg2Rad;
                float r = 248f + (i % 2) * 16f;
                float x = Mathf.Cos(rad) * r;
                float z = Mathf.Sin(rad) * r;
                if (!IsClearOfApproachAndShips(x, z)) continue;

                float y = ArchonBaseWorldData.SampleTerrainVisualY(x, z);
                var poolDisc = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                poolDisc.name = $"CalderaBrazierPool_{i}";
                DestroySafe(poolDisc.GetComponent<Collider>());
                poolDisc.transform.SetParent(host.transform, false);
                poolDisc.transform.position = new Vector3(x, y + 0.08f, z);
                poolDisc.transform.localScale = new Vector3(13f, 0.18f, 13f);
                poolDisc.GetComponent<MeshRenderer>().sharedMaterial = poolGlowMat;

                if (brazierPrefab != null)
                {
                    SpawnCalderaProp(host.transform, brazierPrefab, $"CalderaBrazier_{i}", new Vector3(x, y, z),
                        Quaternion.Euler(0f, poolAnglesDeg[i] + 90f, 0f), 6.4f, false, brazierPoolPath);
                }
                AddPointLight(host.transform, $"CalderaPoolLight_{i}", new Vector3(x, y + 4.8f, z),
                    new Color(1.00f, 0.28f, 0.18f), 2.8f, 28f);
                BuildCrimsonEmberParticles(host.transform, $"Embers_CalderaPool_{i}", new Vector3(x, y + 1.8f, z), 4.5f);
            }

            // Anel 2 (r=295..385m): obeliscos de penumbra e espirais magneticas de cinza
            for (int i = 0; i < 36; i++)
            {
                float ang = (i / 36f) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.14f;
                float r = Mathf.Lerp(295f, 385f, (float)rng.NextDouble());
                float x = Mathf.Cos(ang) * r;
                float z = Mathf.Sin(ang) * r;
                string path = ridgePaths[rng.Next(ridgePaths.Length)];
                var pf = LoadCached(path);
                if (pf == null) continue;
                float y = ArchonBaseWorldData.SampleTerrainVisualY(x, z) - 0.6f;
                float h = Mathf.Lerp(16f, 34f, (float)rng.NextDouble());
                var rot = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 10f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 10f);
                SpawnCalderaProp(host.transform, pf, $"CalderaRidge_{i}", new Vector3(x, y, z), rot, h, false, path);
            }

            // Anel 3 (r=390..460m): megalitos monumentais na crista da caldeira
            for (int i = 0; i < 24; i++)
            {
                float ang = (i / 24f) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.10f;
                float r = Mathf.Lerp(390f, 460f, (float)rng.NextDouble());
                float x = Mathf.Cos(ang) * r;
                float z = Mathf.Sin(ang) * r;
                string path = rimPaths[rng.Next(rimPaths.Length)];
                var pf = LoadCached(path);
                if (pf == null) continue;
                float y = ArchonBaseWorldData.SampleTerrainVisualY(x, z) - 1.2f;
                float h = Mathf.Lerp(24f, 46f, (float)rng.NextDouble());
                float yawToCenter = Mathf.Atan2(-x, -z) * Mathf.Rad2Deg + (float)(rng.NextDouble() - 0.5) * 40f;
                var rot = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 8f, yawToCenter, (float)(rng.NextDouble() - 0.5) * 8f);
                SpawnCalderaProp(host.transform, pf, $"CalderaRim_{i}", new Vector3(x, y, z), rot, h, false, path);
            }
        }

        private void SpawnCalderaProp(Transform parent, GameObject prefab, string name, Vector3 pos, Quaternion rot, float targetHeight, bool solidCollider, string resourcePath = null)
        {
            if (prefab == null) return;
            var inst = Instantiate(prefab, parent);
            if (!string.IsNullOrEmpty(resourcePath))
                SquadBattleModelVisuals.ApplyTexturesIfUntextured(inst, resourcePath);
            inst.name = name;
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = Vector3.one;
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                DestroySafe(col);
            SanitizeAndTintMaterials(inst, name, applyObsidianTint: false);
            if (TryComputeCombinedBounds(inst, out var bounds))
            {
                float curH = Mathf.Max(0.05f, bounds.size.y);
                float scale = targetHeight > 0.1f ? (targetHeight / curH) : 1f;
                inst.transform.localScale = Vector3.one * Mathf.Clamp(scale, 0.01f, 60f);
                if (TryComputeCombinedBounds(inst, out var scaledBounds))
                    inst.transform.position += new Vector3(0f, pos.y - scaledBounds.min.y, 0f);
            }
            if (solidCollider)
            {
                var box = inst.AddComponent<BoxCollider>();
                float width = Mathf.Clamp(targetHeight * 0.52f, 1.2f, 8f);
                box.center = new Vector3(0f, targetHeight * 0.45f, 0f);
                box.size = new Vector3(width, Mathf.Max(1.4f, targetHeight), width);
            }
        }

        private void BuildAmbientVoidPatrols(Transform root)
        {
            var host = new GameObject("ArchonBase_PatrolSentinels");
            host.transform.SetParent(root, false);

            SpawnPatrol(host.transform, "Patrol_VoidBeetle", "Models/Monsters/monster_void_beetle", new Vector3(-28f, 0f, -92f), 14f, 0.34f, 0f, 2.15f);
            SpawnPatrol(host.transform, "Patrol_ObsidianHound", "Models/Monsters/monster_obsidian_hound", new Vector3(28f, 0f, -92f), 14f, 0.42f, Mathf.PI, 1.85f);

            // Patrulha aerea de void_drone (Models/ArchonBase/Units/void_drone.fbx)
            const string dronePath = "Models/ArchonBase/Units/void_drone";
            SpawnDronePatrol(host.transform, "Patrol_VoidDrone_EntryW", dronePath, new Vector3(-18f, 0f, -148f), 9.5f, 3.2f, 0.55f, 0.0f, 1.65f);
            SpawnDronePatrol(host.transform, "Patrol_VoidDrone_EntryE", dronePath, new Vector3(18f, 0f, -148f), 9.5f, 3.4f, -0.52f, Mathf.PI, 1.65f);
            SpawnDronePatrol(host.transform, "Patrol_VoidDrone_WarTable", dronePath, new Vector3(ArchonBaseWorldData.WarTableX, 0f, ArchonBaseWorldData.WarTableZ), 15.0f, 3.8f, 0.38f, 0.8f, 1.75f);
            SpawnDronePatrol(host.transform, "Patrol_VoidDrone_DockA", dronePath, new Vector3(ArchonBaseWorldData.StarshipDockX - 10f, 0f, ArchonBaseWorldData.StarshipDockZ), 18.0f, 4.6f, 0.44f, 2.1f, 1.85f);
            SpawnDronePatrol(host.transform, "Patrol_VoidDrone_Citadel", dronePath, new Vector3(ArchonBaseWorldData.CitadelPortalX, 0f, ArchonBaseWorldData.CitadelPortalZ - 6f), 20.0f, 5.2f, 0.32f, 4.2f, 1.90f);
        }

        private void SpawnPatrol(Transform parent, string name, string path, Vector3 center, float radius, float speed, float phase, float height)
        {
            float cy = ArchonBaseWorldData.SampleTerrainVisualY(center.x, center.z);
            var go = SpawnPlugAndPlayModel(
                parent, name, null, path, null,
                new Vector3(center.x + radius, cy, center.z),
                0f, height, solidCollider: false, isInteractable: false, applyObsidianTintOnFallback: false, out _,
                countAsFallback: false);
            _patrolSentinels.Add((go.transform, center, radius, speed, phase));
        }

        private void SpawnDronePatrol(Transform parent, string name, string path, Vector3 center, float radius, float hoverHeight, float speed, float phase, float height)
        {
            float cy = ArchonBaseWorldData.SampleTerrainVisualY(center.x, center.z);
            var go = SpawnPlugAndPlayModel(
                parent, name, path, "Models/Props/collector_concept_02_hover_drone", null,
                new Vector3(center.x + radius, cy + hoverHeight, center.z),
                0f, height, solidCollider: false, isInteractable: false, applyObsidianTintOnFallback: false, out _,
                countAsFallback: false);
            _dronePatrols.Add((go.transform, center, radius, hoverHeight, speed, phase));
        }

        private void BuildCrimsonEmberParticles(Transform parent, string name, Vector3 pos, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.24f, 0.26f, 0.80f),
                new Color(0.68f, 0.22f, 0.88f, 0.55f));
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 10f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "MAT_ArchonEmbers_" + name, hideFlags = HideFlags.DontSave };
            var softTex = BiomeVisualPolishUtility.GetSoftRadialTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", softTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", softTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            ren.sharedMaterial = mat;
            _runtimeMaterials.Add(mat);
        }

        private GameObject SpawnPlugAndPlayModel(
            Transform parent,
            string name,
            string primaryPath,
            string fallbackPath,
            string secondaryFallbackPath,
            Vector3 worldPos,
            float yawDegrees,
            float targetHeight,
            bool solidCollider,
            bool isInteractable,
            bool applyObsidianTintOnFallback,
            out bool usedDropIn,
            bool countAsFallback = true,
            ArchonColliderMode colliderMode = ArchonColliderMode.DefaultBox)
        {
            usedDropIn = false;
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            GameObject prefab = null;
            string usedModelPath = null;
            if (!string.IsNullOrEmpty(primaryPath))
            {
                prefab = Resources.Load<GameObject>(primaryPath);
                if (prefab != null)
                {
                    usedModelPath = primaryPath;
                    usedDropIn = true;
                    LoadedDropInCount++;
                }
            }

            if (prefab == null && !string.IsNullOrEmpty(fallbackPath))
            {
                prefab = Resources.Load<GameObject>(fallbackPath);
                if (prefab != null)
                {
                    usedModelPath = fallbackPath;
                    if (countAsFallback) LoadedFallbackCount++;
                    else LoadedScenicPropCount++;
                }
            }

            if (prefab == null && !string.IsNullOrEmpty(secondaryFallbackPath))
            {
                prefab = Resources.Load<GameObject>(secondaryFallbackPath);
                if (prefab != null)
                {
                    usedModelPath = secondaryFallbackPath;
                    if (countAsFallback) LoadedFallbackCount++;
                    else LoadedScenicPropCount++;
                }
            }

            if (prefab != null)
            {
                var inst = Instantiate(prefab, root.transform);
                SquadBattleModelVisuals.ApplyTexturesIfUntextured(inst, usedModelPath);
                inst.name = name + "_Model";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    DestroySafe(col);

                SanitizeAndTintMaterials(inst, name, !usedDropIn && applyObsidianTintOnFallback);
                NormalizeAndGround(inst, targetHeight, isInteractable);
            }
            else
            {
                LoadedProceduralFallbackCount++;
                BuildObsidianCrimsonFallbackVisual(root.transform, name, targetHeight, isInteractable);
            }

            if (solidCollider)
            {
                if (colliderMode == ArchonColliderMode.ArchwayPillars)
                {
                    AddArchwayPillarColliders(root, targetHeight);
                }
                else if (colliderMode == ArchonColliderMode.MeshBoundsBox && TryComputeLocalBounds(root, out var lb))
                {
                    var col = root.AddComponent<BoxCollider>();
                    col.center = lb.center;
                    col.size = new Vector3(
                        Mathf.Clamp(lb.size.x, 0.8f, 36f),
                        Mathf.Clamp(lb.size.y, 1.4f, 40f),
                        Mathf.Clamp(lb.size.z, 0.8f, 36f));
                }
                else
                {
                    var col = root.AddComponent<BoxCollider>();
                    float width = Mathf.Clamp(targetHeight * 0.65f, 1.2f, 18f);
                    col.center = new Vector3(0f, targetHeight * 0.5f, 0f);
                    col.size = new Vector3(width, Mathf.Max(1.4f, targetHeight), width);
                }
            }

            return root;
        }

        private static void AddArchwayPillarColliders(GameObject root, float targetHeight)
        {
            if (TryComputeLocalBounds(root, out var lb))
            {
                bool wideAlongX = lb.size.x >= lb.size.z;
                float span = wideAlongX ? lb.size.x : lb.size.z;
                float depth = wideAlongX ? lb.size.z : lb.size.x;
                float halfSpan = Mathf.Clamp(span * 0.36f, 2.2f, 6.0f);
                float pillarW = Mathf.Clamp(Mathf.Min(span * 0.14f, halfSpan * 0.65f), 0.9f, 2.2f);
                float pillarD = Mathf.Clamp(depth * 0.72f, 1.0f, 3.2f);
                float h = Mathf.Clamp(lb.size.y * 0.90f, 2.2f, Mathf.Max(2.2f, targetHeight));
                float cy = lb.min.y + h * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var pillar = root.AddComponent<BoxCollider>();
                    if (wideAlongX)
                    {
                        pillar.size = new Vector3(pillarW, h, pillarD);
                        pillar.center = new Vector3(lb.center.x + side * halfSpan, cy, lb.center.z);
                    }
                    else
                    {
                        pillar.size = new Vector3(pillarD, h, pillarW);
                        pillar.center = new Vector3(lb.center.x, cy, lb.center.z + side * halfSpan);
                    }
                }
            }
            else
            {
                float halfSpan = Mathf.Clamp(targetHeight * 0.34f, 2.2f, 4.2f);
                float pillarW = 0.95f;
                float h = Mathf.Max(2.2f, targetHeight * 0.88f);
                for (int side = -1; side <= 1; side += 2)
                {
                    var pillar = root.AddComponent<BoxCollider>();
                    pillar.size = new Vector3(pillarW, h, pillarW * 1.15f);
                    pillar.center = new Vector3(side * halfSpan, h * 0.5f, 0f);
                }
            }
        }

        private static bool TryComputeLocalBounds(GameObject root, out Bounds localBounds)
        {
            localBounds = default;
            if (root == null) return false;
            bool hasBounds = false;
            Bounds accumulated = default;
            Matrix4x4 worldToRoot = root.transform.worldToLocalMatrix;

            void EncapsulateMeshBounds(Transform tr, Bounds meshBounds)
            {
                Matrix4x4 toRoot = worldToRoot * tr.localToWorldMatrix;
                Vector3 min = meshBounds.min;
                Vector3 max = meshBounds.max;
                for (int ix = 0; ix < 2; ix++)
                {
                    float x = ix == 0 ? min.x : max.x;
                    for (int iy = 0; iy < 2; iy++)
                    {
                        float y = iy == 0 ? min.y : max.y;
                        for (int iz = 0; iz < 2; iz++)
                        {
                            float z = iz == 0 ? min.z : max.z;
                            Vector3 pt = toRoot.MultiplyPoint3x4(new Vector3(x, y, z));
                            if (!hasBounds) { accumulated = new Bounds(pt, Vector3.zero); hasBounds = true; }
                            else accumulated.Encapsulate(pt);
                        }
                    }
                }
            }

            var meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                EncapsulateMeshBounds(mf.transform, mf.sharedMesh.bounds);
            }

            var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                EncapsulateMeshBounds(smr.transform, smr.sharedMesh.bounds);
            }

            if (!hasBounds || accumulated.size.sqrMagnitude < 1e-6f) return false;
            localBounds = accumulated;
            return true;
        }

        private void SanitizeAndTintMaterials(GameObject inst, string label, bool applyObsidianTint)
        {
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, string.IsNullOrEmpty(label) ? "ArchonBase" : label);

            var fallbackObsidian = GetOrCreateMaterial(
                "ArchonObsidianFallback",
                new Color(0.16f, 0.12f, 0.20f, 1f),
                0.12f, 0.34f,
                new Color(0.42f, 0.08f, 0.14f),
                "Textures/PBR/mat_basalt_ore");

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var mats = ren.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    ren.sharedMaterial = fallbackObsidian;
                    continue;
                }

                bool dirty = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null || !mat.shader.isSupported
                        || string.Equals(mat.shader.name, "Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
                    {
                        mats[m] = fallbackObsidian;
                        dirty = true;
                    }
                    else if (applyObsidianTint)
                    {
                        if (!_tintedMatCache.TryGetValue(mat, out var cloned) || cloned == null)
                        {
                            cloned = new Material(mat) { name = mat.name + "_ArchonTint", hideFlags = HideFlags.DontSave };
                            Color baseTint = new Color(0.42f, 0.30f, 0.40f, 1f);
                            if (cloned.HasProperty("_BaseColor"))
                                cloned.SetColor("_BaseColor", cloned.GetColor("_BaseColor") * baseTint);
                            if (cloned.HasProperty("_Color"))
                                cloned.SetColor("_Color", cloned.GetColor("_Color") * baseTint);
                            if (cloned.HasProperty("_Metallic"))
                                cloned.SetFloat("_Metallic", Mathf.Clamp(cloned.GetFloat("_Metallic"), 0.05f, 0.18f));
                            if (cloned.HasProperty("_Smoothness"))
                                cloned.SetFloat("_Smoothness", Mathf.Clamp(cloned.GetFloat("_Smoothness"), 0.28f, 0.42f));
                            if (cloned.HasProperty("_EmissionColor"))
                            {
                                cloned.EnableKeyword("_EMISSION");
                                cloned.SetColor("_EmissionColor", new Color(0.48f, 0.06f, 0.12f, 1f));
                            }
                            _tintedMatCache[mat] = cloned;
                            _runtimeMaterials.Add(cloned);
                        }
                        mats[m] = cloned;
                        dirty = true;
                    }
                }
                if (dirty) ren.sharedMaterials = mats;
            }
        }

        private static void NormalizeAndGround(GameObject inst, float targetHeight, bool isInteractable)
        {
            if (inst == null || !TryComputeCombinedBounds(inst, out var bounds)) return;
            float curH = Mathf.Max(0.05f, bounds.size.y);
            float curHoriz = Mathf.Max(0.05f, Mathf.Max(bounds.size.x, bounds.size.z));
            float scale = targetHeight > 0.1f ? (targetHeight / curH) : 1f;
            if (isInteractable && curHoriz * scale > ArchonBaseWorldData.MaxInteractableHorizontalExtentMeters)
                scale = ArchonBaseWorldData.MaxInteractableHorizontalExtentMeters / curHoriz;

            scale = Mathf.Clamp(scale, 0.01f, 60f);
            inst.transform.localScale = Vector3.one * scale;

            if (TryComputeCombinedBounds(inst, out var scaledBounds))
            {
                float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
                inst.transform.localPosition += new Vector3(0f, parentY - scaledBounds.min.y, 0f);
            }
        }

        private void BuildObsidianCrimsonFallbackVisual(Transform parent, string name, float targetHeight, bool isInteractable)
        {
            float w = Mathf.Clamp(targetHeight * 0.45f, 1.0f, isInteractable ? 14f : 22f);
            float h = Mathf.Clamp(targetHeight, 1.2f, 28f);
            var obsMat = GetOrCreateMaterial(
                "ArchonProceduralObsidian",
                new Color(0.14f, 0.10f, 0.18f, 1f),
                0.18f, 0.40f,
                new Color(0.20f, 0.04f, 0.08f),
                "Textures/PBR/mat_gunmetal_steel");
            var crimMat = GetOrCreateMaterial(
                "ArchonProceduralCrimson",
                new Color(0.92f, 0.14f, 0.24f, 1f),
                0.12f, 0.42f,
                new Color(1.00f, 0.14f, 0.24f) * 2.1f);

            WorldSculptedPrimitiveUtility.CreateLocalColumn(
                name + "_Body", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w * 0.65f, h * 0.5f, w * 0.65f), obsMat, addCollider: false);
            WorldSculptedPrimitiveUtility.CreateLocalDome(
                name + "_Core", parent, new Vector3(0f, h * 0.86f, 0f), new Vector3(w * 0.36f, h * 0.22f, w * 0.36f), crimMat, addCollider: false);
        }

        private Material GetOrCreateMaterial(string key, Color color, float metallic, float smoothness, Color? emission = null, string albedoTexPath = null)
        {
            if (_matCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Universal Render Pipeline/Unlit")
                      ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "MAT_ArchonBase_" + key };
            if (!string.IsNullOrEmpty(albedoTexPath))
            {
                var tex = Resources.Load<Texture2D>(albedoTexPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            _matCache[key] = mat;
            return mat;
        }

        private void AddStation(GameObject go, ArchonBaseInteractKind kind, string refId, string namePt, string nameEn, string descPt, string descEn, float radius)
        {
            var st = go.AddComponent<ArchonBaseInteractableStation>();
            st.Kind = kind;
            st.RefId = refId;
            st.DisplayNamePt = namePt;
            st.DisplayNameEn = nameEn;
            st.DescriptionPt = descPt;
            st.DescriptionEn = descEn;
            st.SearchRadiusMeters = radius;
            _interactables.Add(st);
        }

        private void SpawnHero()
        {
            float sy = ArchonBaseWorldData.SampleWalkableFloorY(ArchonBaseWorldData.DefaultSpawnX, ArchonBaseWorldData.DefaultSpawnZ, out _);
            _floorY = sy;
            Vector3 spawnPos = new Vector3(ArchonBaseWorldData.DefaultSpawnX, sy, ArchonBaseWorldData.DefaultSpawnZ);
            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, spawnPos, ArchonBaseWorldData.DefaultSpawnYaw, _session, null, false, true);
            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_ArchonBase";
                _heroActor.position = new Vector3(spawnPos.x, sy + _heroRig.FootOffsetY, spawnPos.z);
            }
            else
            {
                var fb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_ArchonBase";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }
            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, ArchonBaseWorldData.SceneName);
            ClearMapWalkTarget();
        }

        private void OnEnable()
        {
            if (_heroActor == null) return;
            RefreshAllGeneralPedestals();
            RefreshWarCouncilGeneralCards();
            RefreshWarCouncilSelectionLabel();
            if (_ambienceSuspended && Application.isPlaying && !SquadBattleLauncher.IsActive)
            {
                _rtsAudio = _rtsAudio != null ? _rtsAudio : SquadRtsAudioRouter.EnsureOn(gameObject);
                _rtsAudio?.StartBattleAmbience(isArchonBase: true);
                _ambienceSuspended = false;
            }
        }

        private void OnDisable()
        {
            ClearMapWalkTarget();
            _modalOpen = false;
            _warCouncilOpen = false;
            _briefingOpen = false;
            _activeBriefingModal = null;
            _orbitDragging = false;
            _activeDedicatedModal = ActiveDedicatedModalKind.None;
            _activeDossierGeneral = null;
            SyncModalInputAndCursor();
            if (_rtsAudio != null)
            {
                _rtsAudio.StopAmbience();
                _ambienceSuspended = _ambienceActive;
            }
        }

        private void OnDestroy()
        {
            ClearMapWalkTarget();
            _modalOpen = false;
            _warCouncilOpen = false;
            _briefingOpen = false;
            _activeBriefingModal = null;
            _orbitDragging = false;
            _activeDedicatedModal = ActiveDedicatedModalKind.None;
            _activeDossierGeneral = null;
            _ambienceActive = false;
            _ambienceSuspended = false;
            SyncModalInputAndCursor();
            if (_rtsAudio != null)
            {
                _rtsAudio.StopAmbience();
                _rtsAudio = null;
            }
            _generalPedestalVisuals.Clear();
            _warCouncilCards.Clear();
            for (int i = 0; i < _runtimeMaterials.Count; i++)
                DestroySafe(_runtimeMaterials[i]);
            _runtimeMaterials.Clear();
            _tintedMatCache.Clear();
            _buildingObjects.Clear();
            _cachedManifestEntries.Clear();
            _manifestCacheBuilt = false;
            _cachedManifestOkCount = 0;
            foreach (var mat in _matCache.Values)
                DestroySafe(mat);
            _matCache.Clear();
            foreach (var sp in _runtimeSprites.Values)
                DestroySafe(sp);
            _runtimeSprites.Clear();
        }

        private void Update()
        {
            if (_heroActor == null || SquadBattleLauncher.IsActive) return;

            if (_briefingOpen && (_activeBriefingModal == null || !_activeBriefingModal.IsOpen))
            {
                _briefingOpen = false;
                _activeBriefingModal = null;
                SyncModalInputAndCursor();
            }

            if (_ambienceSuspended && Application.isPlaying)
            {
                _rtsAudio = _rtsAudio != null ? _rtsAudio : SquadRtsAudioRouter.EnsureOn(gameObject);
                _rtsAudio?.StartBattleAmbience(isArchonBase: true);
                _ambienceSuspended = false;
                RefreshAllGeneralPedestals();
                RefreshWarCouncilGeneralCards();
                RefreshWarCouncilSelectionLabel();
            }

            if (_hudBuiltLang != LocalizationCatalog.ActiveLanguage)
            {
                RefreshHudLocalizedLabels();
                if (_warCouncilOpen)
                    OpenWarCouncilModal();
                else if (_modalOpen)
                    RebuildOpenDedicatedModal();
            }

            float dt = Mathf.Min(0.05f, Time.deltaTime);
            TickToast(dt);
            TickAmbientAnimations();

            var kb = Keyboard.current;
            if (!UIInputBlocker.AreGameplayKeysBlocked && GameInputBindings.WasPressed(GameInputAction.Map) && !_modalOpen && !_warCouncilOpen)
                _minimap?.ToggleExpanded();

            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput();
                TickLocomotion(dt);
                TickInteraction(dt);
            }
            else
            {
                _worldPrompt.Hide(dt);
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    if (_warCouncilOpen) CloseWarCouncilModal();
                    else if (_modalOpen) CloseModal();
                }
            }

            UpdateCamera();
            UpdateZoneBanner();
        }

        private void TickAmbientAnimations()
        {
            float t = Time.time;
            for (int i = 0; i < _floatingShips.Count; i++)
            {
                var s = _floatingShips[i];
                if (s.Tr == null) continue;
                s.Tr.position = s.BasePos + new Vector3(0f, Mathf.Sin(t * s.Speed + s.Phase) * s.Amp, 0f);
            }

            for (int i = 0; i < _patrolSentinels.Count; i++)
            {
                var p = _patrolSentinels[i];
                if (p.Tr == null) continue;
                float ang = t * p.Speed + p.Phase;
                float px = p.Center.x + Mathf.Cos(ang) * p.Radius;
                float pz = p.Center.z + Mathf.Sin(ang) * p.Radius;
                float py = ArchonBaseWorldData.SampleTerrainVisualY(px, pz);
                Vector3 nextPos = new Vector3(px, py, pz);
                Vector3 dir = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                p.Tr.position = nextPos;
                if (dir.sqrMagnitude > 0.001f)
                    p.Tr.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }

            for (int i = 0; i < _dronePatrols.Count; i++)
            {
                var d = _dronePatrols[i];
                if (d.Tr == null) continue;
                float ang = t * d.Speed + d.Phase;
                float dx = d.Center.x + Mathf.Cos(ang) * d.Radius;
                float dz = d.Center.z + Mathf.Sin(ang) * d.Radius;
                float dy = ArchonBaseWorldData.SampleTerrainVisualY(dx, dz) + d.HoverHeight + Mathf.Sin(t * 2.1f + d.Phase) * 0.45f;
                d.Tr.position = new Vector3(dx, dy, dz);
                float sign = d.Speed >= 0f ? 1f : -1f;
                Vector3 dir = new Vector3(-Mathf.Sin(ang) * sign, 0f, Mathf.Cos(ang) * sign);
                if (dir.sqrMagnitude > 0.001f)
                    d.Tr.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, -10f * sign);
            }
        }

        private void TickCameraOrbitInput()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.rightButton.isPressed && !UIInputBlocker.IsWorldPointerBlocked)
            {
                Vector2 pos = mouse.position.ReadValue();
                if (_orbitDragging)
                {
                    Vector2 d = pos - _lastPointer;
                    OrbitYawDegrees += d.x * 0.24f;
                    OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - d.y * 0.18f, 8f, 62f);
                }
                _orbitDragging = true;
                _lastPointer = pos;
            }
            else
            {
                _orbitDragging = false;
            }

            if (!KharDunHudMinimap.PointerCapturesScroll && !UIInputBlocker.IsWorldPointerBlocked)
            {
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f)
                    OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - s * 0.012f, 5.5f, 24f);
            }
        }

        private bool TryStepCandidate(Vector3 cur, float candX, float candZ, out float outY)
        {
            outY = ArchonBaseWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
            if (!ok || Mathf.Abs(outY - _floorY) > 3.2f) return false;
            _heroIgnoreScratch[0] = _heroActor;
            float sweepY = Mathf.Abs(outY - _floorY) <= 0.75f ? outY : _floorY;
            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    new Vector3(cur.x, _floorY, cur.z),
                    new Vector3(candX, outY, candZ),
                    sweepY,
                    CharacterCollisionSweep.DefaultRadius,
                    CharacterCollisionSweep.DefaultHeight,
                    0.75f,
                    _heroIgnoreScratch))
                return false;
            return true;
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            if (_heroActor == null
                || SquadBattleLauncher.IsActive
                || _modalOpen
                || _warCouncilOpen
                || _briefingOpen
                || (_gameplayUi != null && (_gameplayUi.IsGameplayMenuOpen() || _gameplayUi.IsSettingsOpen()))
                || UIInputBlocker.IsModalOpen)
            {
                return false;
            }

            var nav = _minimapSource != null ? _minimapSource.Nav : null;
            if (nav == null) return false;

            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav,
                    worldX,
                    worldZ,
                    MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                    out float rx,
                    out float rz))
            {
                return false;
            }

            Vector3 heroPos = _heroActor.position;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    heroPos.x,
                    heroPos.z,
                    rx,
                    rz,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkTarget();
                return true;
            }

            _mapWalkPath.Clear();
            bool pathOk = nav.FindPathWorld(
                heroPos.x,
                heroPos.z,
                rx,
                rz,
                _mapWalkPath,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells);

            if (!pathOk || _mapWalkPath.Count == 0)
            {
                _mapWalkPath.Clear();
                float destY = ArchonBaseWorldData.SampleWalkableFloorY(rx, rz, out _);
                nav.WorldToCell(rx, rz, out int gx, out int gy);
                _mapWalkPath.Add(new NavPoint(rx, destY, rz, gx, gy));
            }
            else
            {
                NavPoint last = _mapWalkPath[_mapWalkPath.Count - 1];
                if (!MapDoubleClickWalkRules.HasArrivedXZ(last.X, last.Z, rx, rz, 0.25f))
                {
                    float destY = ArchonBaseWorldData.SampleWalkableFloorY(rx, rz, out _);
                    nav.WorldToCell(rx, rz, out int gx, out int gy);
                    _mapWalkPath.Add(new NavPoint(rx, destY, rz, gx, gy));
                }
            }

            _mapWalkIndex = 0;
            if (_mapWalkPath.Count > 1)
            {
                NavPoint p0 = _mapWalkPath[0];
                NavPoint p1 = _mapWalkPath[1];
                float dotToNext = (p1.X - heroPos.x) * (p0.X - heroPos.x) + (p1.Z - heroPos.z) * (p0.Z - heroPos.z);
                if (dotToNext <= 0f
                    || MapDoubleClickWalkRules.HasArrivedXZ(heroPos.x, heroPos.z, p0.X, p0.Z, MapWalkWaypointAdvanceMeters))
                {
                    _mapWalkIndex = 1;
                }
            }

            _mapWalkDestX = rx;
            _mapWalkDestZ = rz;
            _mapWalkStuckTimer = 0f;
            _hasMapWalkTarget = true;
            return true;
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (_hasMapWalkTarget && _heroActor != null && !SquadBattleLauncher.IsActive)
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
            Vector3 wish = move.sqrMagnitude > 0.01f
                ? (Quaternion.Euler(0f, OrbitYawDegrees, 0f) * new Vector3(move.x, 0f, move.y)).normalized
                : Vector3.zero;
            Vector3 cur = _heroActor.position;
            ArchonBaseWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
            if (!isFlying && !curOk)
            {
                _heroIgnoreScratch[0] = _heroActor;
                if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                        cur,
                        (Vector3 p, out float gy) =>
                        {
                            gy = ArchonBaseWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                            return ok && !CharacterCollisionSweep.IsBlockedAt(p, gy, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight, 0.75f, _heroIgnoreScratch);
                        },
                        out Vector3 snapped, out float snappedY, 16f))
                {
                    cur.x = snapped.x; cur.z = snapped.z; _floorY = snappedY;
                }
            }

            bool autoWalking = false;
            float maxAutoStep = float.MaxValue;
            if (wish.sqrMagnitude > 0.001f)
            {
                ClearMapWalkTarget();
            }
            else if (_hasMapWalkTarget)
            {
                if (MapDoubleClickWalkRules.HasArrivedXZ(
                        cur.x,
                        cur.z,
                        _mapWalkDestX,
                        _mapWalkDestZ,
                        MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                {
                    ClearMapWalkTarget();
                }
                else
                {
                    while (_mapWalkIndex < _mapWalkPath.Count - 1
                        && MapDoubleClickWalkRules.HasArrivedXZ(
                            cur.x,
                            cur.z,
                            _mapWalkPath[_mapWalkIndex].X,
                            _mapWalkPath[_mapWalkIndex].Z,
                            MapWalkWaypointAdvanceMeters))
                    {
                        _mapWalkIndex++;
                    }

                    float targetX = _mapWalkIndex < _mapWalkPath.Count ? _mapWalkPath[_mapWalkIndex].X : _mapWalkDestX;
                    float targetZ = _mapWalkIndex < _mapWalkPath.Count ? _mapWalkPath[_mapWalkIndex].Z : _mapWalkDestZ;
                    float toX = targetX - cur.x;
                    float toZ = targetZ - cur.z;
                    float distSq = toX * toX + toZ * toZ;
                    if (distSq <= 0.0001f)
                    {
                        if (_mapWalkIndex < _mapWalkPath.Count - 1)
                            _mapWalkIndex++;
                        else
                            ClearMapWalkTarget();
                    }
                    else
                    {
                        float dist = Mathf.Sqrt(distSq);
                        wish = new Vector3(toX / dist, 0f, toZ / dist);
                        autoWalking = true;
                        if (_mapWalkIndex >= _mapWalkPath.Count - 1)
                            maxAutoStep = dist;
                    }
                }
            }

            if (wish.sqrMagnitude > 0.001f)
            {
                float prevX = cur.x;
                float prevZ = cur.z;
                float stepLen = Mathf.Min(speed * dt, maxAutoStep);
                float dx = wish.x * stepLen;
                float dz = wish.z * stepLen;
                if (isFlying)
                {
                    float maxExtent = ArchonBaseWorldData.HalfExtentMeters - 10f;
                    float candX = Mathf.Clamp(cur.x + dx, -maxExtent, maxExtent);
                    float candZ = Mathf.Clamp(cur.z + dz, -maxExtent, maxExtent);
                    float flyFloorY = ArchonBaseWorldData.SampleWalkableFloorY(candX, candZ, out bool flyOk);
                    cur.x = candX;
                    cur.z = candZ;
                    if (flyOk) _floorY = Mathf.Lerp(_floorY, flyFloorY, 1f - Mathf.Exp(-8f * dt));
                }
                else if (TryStepCandidate(cur, cur.x + dx, cur.z + dz, out float nextY))
                { cur.x += dx; cur.z += dz; _floorY = nextY; }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepCandidate(cur, cur.x + dx, cur.z, out float yX))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepCandidate(cur, cur.x, cur.z + dz, out float yZ))
                { cur.z += dz; _floorY = yZ; }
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
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
                    }
                }
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(wish, Vector3.up), 1f - Mathf.Exp(-12f * dt));
                if (autoWalking)
                {
                    if (MapDoubleClickWalkRules.HasArrivedXZ(
                            cur.x,
                            cur.z,
                            _mapWalkDestX,
                            _mapWalkDestZ,
                            MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                    {
                        ClearMapWalkTarget();
                    }
                    else
                    {
                        float movedDx = cur.x - prevX;
                        float movedDz = cur.z - prevZ;
                        float minProgress = Mathf.Min(stepLen, speed * dt) * 0.15f;
                        if (movedDx * movedDx + movedDz * movedDz < minProgress * minProgress)
                        {
                            _mapWalkStuckTimer += dt;
                            if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                                ClearMapWalkTarget();
                        }
                        else
                        {
                            _mapWalkStuckTimer = 0f;
                        }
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

        private void TickInteraction(float dt)
        {
            _nearestStation = null;
            float best = float.MaxValue;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(_heroActor.position, st.transform.position);
                if (d <= st.SearchRadiusMeters && d < best)
                {
                    best = d;
                    _nearestStation = st;
                }
            }

            if (_nearestStation != null)
            {
                string lbl = GetStationDisplayName(_nearestStation);
                if (_nearestStation.Kind == ArchonBaseInteractKind.GeneralPedestal
                    && _session != null
                    && _session.IsArchonGeneralDefeated(_nearestStation.RefId))
                {
                    lbl += " [" + ConquestLocalization.T("archon.defeated", "Derrotado", "Defeated").ToUpperInvariant() + "]";
                }
                _worldPrompt.Tick(
                    MainCamera,
                    _nearestStation.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(lbl, false),
                    true,
                    dt);
            }
            else
            {
                _worldPrompt.Hide(dt);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame && _nearestStation != null)
                HandleStation(_nearestStation);
        }

        private void HandleStation(ArchonBaseInteractableStation st)
        {
            ClearMapWalkTarget();
            switch (st.Kind)
            {
                case ArchonBaseInteractKind.WarTable:
                    OpenWarCouncilModal();
                    break;
                case ArchonBaseInteractKind.GeneralsAltar:
                    OpenGeneralsAltarModal();
                    break;
                case ArchonBaseInteractKind.StarshipDock:
                    OpenStarshipDockModal();
                    break;
                case ArchonBaseInteractKind.DarkExtractor:
                    OpenDarkExtractorManifestModal();
                    break;
                case ArchonBaseInteractKind.CitadelPortal:
                    OpenCitadelPortalModal();
                    break;
                case ArchonBaseInteractKind.GeneralPedestal:
                    SelectGeneralById(st.RefId);
                    OpenGeneralDossierModal(_selectedGeneral);
                    break;
            }
        }

        private void SelectGeneralById(string generalId)
        {
            if (_generals == null) return;
            for (int i = 0; i < _generals.Count; i++)
            {
                if (string.Equals(_generals[i].GeneralId, generalId, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedGeneral = _generals[i];
                    if (_warCouncilOpen) RefreshWarCouncilGeneralCards();
                    RefreshWarCouncilSelectionLabel();
                    return;
                }
            }
        }

        private int CountDefeatedNonMalakorGenerals(out int totalOther)
        {
            int defeated = 0;
            totalOther = 0;
            if (_generals == null) return 0;
            for (int i = 0; i < _generals.Count; i++)
            {
                var g = _generals[i];
                if (g == null || string.Equals(g.GeneralId, MalakorGeneralId, StringComparison.OrdinalIgnoreCase))
                    continue;
                totalOther++;
                if (_session != null && _session.IsArchonGeneralDefeated(g.GeneralId))
                    defeated++;
            }
            return defeated;
        }

        private PlanetNode ResolvePlanetNodeForGeneral(ArchonBaseGeneralSpec gen)
        {
            if (gen == null) return null;
            var node = _session?.Galaxy?.GetPlanetOrSecret(gen.TargetPlanetId);
            if (node != null) return node;
            return new PlanetNode
            {
                PlanetId = string.IsNullOrWhiteSpace(gen.TargetPlanetId) ? "planet_anu_core" : gen.TargetPlanetId,
                Name = GetTargetPlanetName(gen),
                DangerLevel = Mathf.Max(1, gen.MinPlanetTier),
                Rarity = gen.MinPlanetTier >= 4 ? PlanetRarity.Legendary : (gen.MinPlanetTier >= 2 ? PlanetRarity.Rare : PlanetRarity.Common)
            };
        }

        private void OpenBriefingForGeneral(ArchonBaseGeneralSpec gen)
        {
            if (gen == null && _generals != null && _generals.Count > 0) gen = _generals[0];
            if (gen == null) return;

            _selectedGeneral = gen;
            ClearMapWalkTarget();
            // Activate briefing state before closing sibling modals so cursor ownership never flickers.
            _briefingOpen = true;
            SyncModalInputAndCursor();
            CloseWarCouncilModal();
            CloseModal();

            var planet = ResolvePlanetNodeForGeneral(gen);
            var modal = PlanetDiscover.Presentation.UI.PlanetaryConquest.PlanetaryConquestBriefingModalView.GetOrCreate(transform);
            if (modal == null)
            {
                _briefingOpen = false;
                _activeBriefingModal = null;
                LaunchConquestAgainstGeneral(gen);
                return;
            }

            _activeBriefingModal = modal;
            try
            {
                modal.Show(
                    _session,
                    planet,
                    (pid, diff) =>
                    {
                        _briefingOpen = false;
                        _activeBriefingModal = null;
                        _selectedDifficulty = diff;
                        RefreshDifficultyButtonsVisual();
                        RefreshWarCouncilSelectionLabel();
                        LaunchConquestAgainstGeneral(gen, pid, diff);
                    },
                    onClose: () =>
                    {
                        _briefingOpen = false;
                        _activeBriefingModal = null;
                        SyncModalInputAndCursor();
                    });
            }
            catch
            {
                _briefingOpen = false;
                _activeBriefingModal = null;
                SyncModalInputAndCursor();
                throw;
            }

            if (!modal.IsOpen)
            {
                _briefingOpen = false;
                _activeBriefingModal = null;
                SyncModalInputAndCursor();
            }
        }

        public void LaunchConquestAgainstGeneral(ArchonBaseGeneralSpec gen)
            => LaunchConquestAgainstGeneral(gen, null, _selectedDifficulty);

        private void LaunchConquestAgainstGeneral(ArchonBaseGeneralSpec gen, string planetIdOverride, SquadAiDifficulty difficulty)
        {
            if (gen == null && _generals != null && _generals.Count > 0) gen = _generals[0];
            if (gen == null) return;

            ClearMapWalkTarget();
            _briefingOpen = false;
            _activeBriefingModal = null;
            CloseWarCouncilModal();
            CloseModal();
            SyncModalInputAndCursor();
            // Unlock cleanly before SquadBattleLauncher captures _prevCursorLock/_prevCursorVisible.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            string targetPlanetId = string.IsNullOrWhiteSpace(planetIdOverride) ? gen.TargetPlanetId : planetIdOverride;
            bool launched = SquadBattleLauncher.LaunchPlanetaryConquest(
                _session,
                targetPlanetId,
                GetTargetPlanetName(gen),
                Mathf.Max(1, gen.MinPlanetTier),
                difficulty,
                onComplete: victory =>
                {
                    if (victory && _session != null)
                    {
                        string lastNewGenId = _session.LastConquestDefeatedNewGeneralId;
                        bool newlyFromConquest = !string.IsNullOrEmpty(lastNewGenId)
                            && string.Equals(lastNewGenId, gen.GeneralId, StringComparison.OrdinalIgnoreCase);
                        bool markedNow = _session.MarkArchonGeneralDefeated(gen.GeneralId);
                        bool newlyDefeated = newlyFromConquest || markedNow;
                        if (newlyDefeated)
                        {
                            int tier = Mathf.Max(1, gen.MinPlanetTier);
                            int bonusSov = 250 * tier;
                            int bonusDust = 40 * tier;
                            if (_session.Inventory != null)
                                _session.Inventory.Gold += bonusSov;
                            _session.CrystalDust += bonusDust;
                            string genName = GetGeneralDisplayName(gen);
                            string clearedLbl = ConquestLocalization.T("archon.pedestal_cleared", "Pedestal Purificado", "Pedestal Cleared");
                            string bonusLbl = ConquestLocalization.T("archon.bonus_claimed", "Bônus Coletado", "Bonus Claimed");
                            string sovLbl = ConquestLocalization.T("res.sovereigns", "SOB", "SOB");
                            string dustLbl = ConquestLocalization.T("res.crystal_dust", "Pó de Cristal", "Crystal Dust");
                            ShowToast($"{clearedLbl}: {genName} | {bonusLbl}: +{bonusSov} {sovLbl}, +{bonusDust} {dustLbl}", 5.5f);
                        }
                        RefreshGeneralPedestalVisual(gen.GeneralId);
                        RefreshWarCouncilGeneralCards();
                        RefreshWarCouncilSelectionLabel();
                    }
                },
                onRefreshAfterConquest: _ =>
                {
                    RefreshAllGeneralPedestals();
                    RefreshWarCouncilGeneralCards();
                    RefreshWarCouncilSelectionLabel();
                },
                onSaveGame: SaveArchonSession,
                onShowToast: (msg, _, dur) => ShowToast(msg, dur));

            if (!launched)
            {
                ShowToast(
                    ConquestLocalization.T(
                        "archon.launch_failed",
                        "Não foi possível iniciar a Conquista Planetária RTS agora.",
                        "Could not launch Planetary Conquest RTS right now."),
                    4.5f);
            }
        }

        private void SaveArchonSession()
        {
            if (_session == null) return;
            if (!_session.SaveActiveCampaignDirect())
                Debug.LogWarning("[ArchonBase] SaveActiveCampaignDirect retornou false ao salvar a sessão.");
        }

        private static string GetGeneralDisplayName(ArchonBaseGeneralSpec gen)
            => GetGeneralDisplayName(gen, LocalizationCatalog.ActiveLanguage);

        private static string GetGeneralDisplayName(ArchonBaseGeneralSpec gen, GameLanguage lang)
        {
            if (gen == null) return "";
            string key = "general." + gen.GeneralId;
            switch (gen.GeneralId)
            {
                case "gen_archon_vorath":
                    return LocOr7(lang, key,
                        "Lord Vorath",
                        "Lorde Vorath",
                        "Lorde Vorath",
                        "沃拉思领主",
                        "Seigneur Vorath",
                        "Lord Vorath",
                        "اللورد فوراث");
                case "gen_archon_nyxara":
                    return LocOr7(lang, key,
                        "Archduchess Nyxara",
                        "Arquiduquesa Nyxara",
                        "Arquiduquesa Nyxara",
                        "尼克萨拉大公爵",
                        "Archiduchesse Nyxara",
                        "Erzherzogin Nyxara",
                        "الأرشيدوقة نيكسارا");
                case "gen_archon_kralox":
                    return LocOr7(lang, key,
                        "Marshal Kralox",
                        "Marechal Kralox",
                        "Marechal Kralox",
                        "克拉洛克斯元帅",
                        "Maréchal Kralox",
                        "Marschall Kralox",
                        "المشير كرالوكس");
                case "gen_archon_zephyra":
                    return LocOr7(lang, key,
                        "Inquisitor Zephyra",
                        "Inquisidora Zephyra",
                        "Inquisidora Zephyra",
                        "泽菲拉审判官",
                        "Inquisitrice Zephyra",
                        "Inquisitorin Zephyra",
                        "المحققة زيفيرا");
                case "gen_archon_morthael":
                    return LocOr7(lang, key,
                        "High Priest Morthael",
                        "Sumo-Sacerdote Morthael",
                        "Sumo-Sacerdote Morthael",
                        "莫萨尔大祭司",
                        "Grand-Prêtre Morthael",
                        "Hohepriester Morthael",
                        "الكاهن الأعظم مورثائيل");
                case "gen_archon_malakor_avatar":
                    return LocOr7(lang, key,
                        "Avatar of Malakor",
                        "Avatar de Malakor",
                        "Avatar de Malakor",
                        "马拉科化身",
                        "Avatar de Malakor",
                        "Avatar von Malakor",
                        "تجسّد مالاكور");
                default:
                    string fallbackPt = string.IsNullOrEmpty(gen.DisplayNamePt) ? gen.DisplayNameEn : gen.DisplayNamePt;
                    string fallbackEn = string.IsNullOrEmpty(gen.DisplayNameEn) ? gen.DisplayNamePt : gen.DisplayNameEn;
                    return LocOr7(lang, key, fallbackEn, fallbackPt, LocalizationCatalog.T(fallbackPt, fallbackEn, GameLanguage.PT),
                        LocalizationCatalog.T(fallbackPt, fallbackEn, GameLanguage.CH),
                        LocalizationCatalog.T(fallbackPt, fallbackEn, GameLanguage.FR),
                        LocalizationCatalog.T(fallbackPt, fallbackEn, GameLanguage.AL),
                        LocalizationCatalog.T(fallbackPt, fallbackEn, GameLanguage.AR));
            }
        }

        public void ReturnToMotherShip()
        {
            ClearMapWalkTarget();
            if (_activeBriefingModal != null && _activeBriefingModal.IsOpen)
                _activeBriefingModal.Close();
            _briefingOpen = false;
            _activeBriefingModal = null;
            CloseWarCouncilModal();
            CloseModal();
            SyncModalInputAndCursor();
            if (_session != null)
            {
                _session.EnterMotherShipDeck(MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
                SaveArchonSession();
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        // ── Modais Dedicados (FIM do PartyDialogueBoxPanel generico!) ────────

        private void RebuildOpenDedicatedModal()
        {
            switch (_activeDedicatedModal)
            {
                case ActiveDedicatedModalKind.StarshipDock:
                    OpenStarshipDockModal();
                    break;
                case ActiveDedicatedModalKind.GeneralsAltar:
                    OpenGeneralsAltarModal();
                    break;
                case ActiveDedicatedModalKind.CitadelPortal:
                    OpenCitadelPortalModal();
                    break;
                case ActiveDedicatedModalKind.DarkExtractor:
                    OpenDarkExtractorManifestModal();
                    break;
                case ActiveDedicatedModalKind.GeneralDossier:
                    if (_activeDossierGeneral != null)
                        OpenGeneralDossierModal(_activeDossierGeneral);
                    else
                        CloseModal();
                    break;
            }
        }

        private RectTransform CreateDedicatedArchonModalShell(string name, string bgPath, string iconPath, string titleText, string subtitleText, float width = 1040f, float height = 640f)
        {
            // Activate dedicated modal state before closing War Council so cursor ownership never flickers.
            _modalOpen = true;
            SyncModalInputAndCursor();
            if (_warCouncilOpen) CloseWarCouncilModal();
            if (_dedicatedModalRootGo != null) DestroySafe(_dedicatedModalRootGo);
            _activeDedicatedModal = ActiveDedicatedModalKind.None;
            _activeDossierGeneral = null;

            _dedicatedModalRootGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            _dedicatedModalRootGo.transform.SetParent(_hudCanvas.transform, false);
            var ovRt = _dedicatedModalRootGo.GetComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero; ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero; ovRt.offsetMax = Vector2.zero;
            var ovImg = _dedicatedModalRootGo.GetComponent<Image>();
            ovImg.color = new Color(0.02f, 0.01f, 0.02f, 0.86f);
            ovImg.raycastTarget = true;
            AddModalBackdropCloseButton(_dedicatedModalRootGo.transform, CloseModal);

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_dedicatedModalRootGo.transform, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(width, height);
            var pImg = panel.GetComponent<Image>();
            pImg.raycastTarget = true;
            var bgTex = Resources.Load<Texture2D>(bgPath) ?? Resources.Load<Texture2D>(BgArchonCouncilPath) ?? Resources.Load<Texture2D>(BgWarRoomFallbackPath);
            if (bgTex != null)
            {
                pImg.sprite = GetOrCreateSprite(bgTex);
                pImg.color = new Color(1f, 1f, 1f, 0.98f);
            }
            else
            {
                pImg.color = new Color(0.06f, 0.03f, 0.04f, 0.94f);
            }

            // Dark readability scrim
            var scrim = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(panel.transform, false);
            var srt = scrim.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            var sImg = scrim.GetComponent<Image>();
            sImg.color = new Color(0.04f, 0.02f, 0.03f, 0.48f);
            sImg.raycastTarget = false;

            AddObsidianCrimsonBorderAccent(panel.transform);
            ApplySlicedFrameOverlay(panel.transform, FrameArchonModalPath, 88f, -10f);

            CreatePngIcon("HeaderIcon", panel.transform, iconPath, new Vector2(-width * 0.5f + 56f, height * 0.5f - 48f), new Vector2(40f, 40f));
            var t = CreateUiText("Title", panel.transform, PartyUiKit.TitleFont ?? _hudFont, 28, TextAnchor.MiddleLeft,
                new Color(1.00f, 0.82f, 0.50f), new Vector2(20f, height * 0.5f - 44f), new Vector2(width - 210f, 38f));
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = 28;
            t.text = titleText;

            var sub = CreateUiText("Subtitle", panel.transform, _hudFont, 13, TextAnchor.MiddleLeft,
                new Color(0.92f, 0.78f, 0.74f), new Vector2(20f, height * 0.5f - 78f), new Vector2(width - 210f, 24f));
            sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            sub.verticalOverflow = VerticalWrapMode.Overflow;
            sub.resizeTextForBestFit = true;
            sub.resizeTextMinSize = 10;
            sub.resizeTextMaxSize = 13;
            sub.text = subtitleText;

            // Botao fechar no topo direito com icone PNG real
            CreateIconModalButton("BtnCloseX", panel.transform, new Vector2(width * 0.5f - 46f, height * 0.5f - 44f), new Vector2(42f, 42f),
                new Color(0.32f, 0.07f, 0.11f, 0.96f), IconPcClosePath, "", CloseModal);

            return prt;
        }

        private void OpenStarshipDockModal()
        {
            var prt = CreateDedicatedArchonModalShell(
                "ArchonDockBayModal",
                BgArchonDockPath,
                IconArchonDockPath,
                ConquestLocalization.T("archon.starship_dock", "DOCA ESTELAR IMPERIAL", "IMPERIAL STARSHIP DOCK").ToUpperInvariant(),
                ConquestLocalization.T(
                    "archon.dock_subtitle",
                    "Atracadouro orbital de Dreadnoughts, Foices do Vazio e Lanças de Relâmpago",
                    "Orbital berth for Siege Dreadnoughts, Void Scythes & Lightning Lances"),
                960f, 520f);
            _activeDedicatedModal = ActiveDedicatedModalKind.StarshipDock;

            var body = CreateUiText("Body", prt, _hudFont, 15, TextAnchor.UpperLeft,
                new Color(0.92f, 0.88f, 0.96f), new Vector2(0f, 28f), new Vector2(820f, 210f));
            body.text = ConquestLocalization.T(
                "archon.dock_body",
                "Unidades da Armada Atracadas:\n- Dreadnought de Cerco Arconde (Berço de Órbita Alta)\n- Esquadrilha Foice do Vazio (Patrulha Ativa)\n- Cruzador Lança de Relâmpago (Pronto para Deploy)\n\nEmbarque para retornar imediatamente à Nave-Mãe Planetária e ao Mapa Estelar, ou abra o Conselho de Guerra para lançar uma Conquista Planetária RTS.",
                "Docked Armada Units:\n- Archon Siege Dreadnought (High Orbit Berth)\n- Void Scythe Squadron (Active Patrol)\n- Lightning Lance Cruiser (Ready to Deploy)\n\nEmbark to return immediately to the Planetary Mothership and Star Map, or open the War Council to launch a Planetary Conquest RTS assault.");

            CreateIconModalButton("BtnReturnShip", prt, new Vector2(-175f, -196f), new Vector2(310f, 48f),
                new Color(0.24f, 0.20f, 0.14f, 0.96f), IconLaunchShipPath,
                ConquestLocalization.T("archon.return", "RETORNAR À NAVE-MÃE", "RETURN TO MOTHERSHIP").ToUpperInvariant(), ReturnToMotherShip);
            CreateIconModalButton("BtnWarCouncil", prt, new Vector2(175f, -196f), new Vector2(310f, 48f),
                new Color(0.68f, 0.14f, 0.24f, 0.96f), IconPcGatePath,
                ConquestLocalization.T("archon.war_council", "ABRIR CONSELHO DE GUERRA", "OPEN WAR COUNCIL").ToUpperInvariant(), OpenWarCouncilModal);
        }

        private void OpenGeneralsAltarModal()
        {
            var prt = CreateDedicatedArchonModalShell(
                "ArchonGeneralsAltarModal",
                BgArchonCouncilPath,
                IconArchonAltarPath,
                ConquestLocalization.T("archon.generals_altar", "ALTAR DOS SEIS GENERAIS", "ALTAR OF THE SIX GENERALS").ToUpperInvariant(),
                ConquestLocalization.T(
                    "archon.altar_subtitle",
                    "Pedestal ritual rastreando os comandantes Arcondes derrotados",
                    "Ritual pedestal tracking defeated Archon commanders"),
                1080f, 660f);
            _activeDedicatedModal = ActiveDedicatedModalKind.GeneralsAltar;

            string defeatedLbl = ConquestLocalization.T("archon.defeated", "Derrotado", "Defeated").ToUpperInvariant();
            string aliveLbl = ConquestLocalization.T("archon.alive", "Ativo", "Active").ToUpperInvariant();
            int defeatedCount = 0;
            int totalCount = _generals != null ? _generals.Count : 6;
            if (_generals != null)
            {
                for (int i = 0; i < _generals.Count; i++)
                {
                    var gen = _generals[i];
                    bool defeated = _session != null && _session.IsArchonGeneralDefeated(gen.GeneralId);
                    if (defeated) defeatedCount++;

                    int col = i % 3;
                    int row = i / 3;
                    var card = new GameObject("AltarGen_" + gen.GeneralId, typeof(RectTransform), typeof(Image), typeof(Button));
                    card.transform.SetParent(prt, false);
                    var crt = card.GetComponent<RectTransform>();
                    crt.anchoredPosition = new Vector2((col - 1) * 332f, 128f - row * 190f);
                    crt.sizeDelta = new Vector2(312f, 174f);
                    card.GetComponent<Image>().color = defeated ? new Color(0.08f, 0.20f, 0.14f, 0.94f) : new Color(0.14f, 0.06f, 0.08f, 0.94f);
                    ApplySlicedFrameOverlay(card.transform, FrameGeneralCardPath, 40f, 0f, FrameCardSlotFallbackPath);
                    var captured = gen;
                    card.GetComponent<Button>().onClick.AddListener(() => OpenGeneralDossierModal(captured));

                    var portTex = Resources.Load<Texture2D>(gen.PortraitResourcePath);
                    if (portTex != null)
                    {
                        var pGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                        pGo.transform.SetParent(card.transform, false);
                        var pRt = pGo.GetComponent<RectTransform>();
                        pRt.anchoredPosition = new Vector2(-100f, 0f);
                        pRt.sizeDelta = new Vector2(88f, 114f);
                        var pi = pGo.GetComponent<Image>();
                        pi.sprite = GetOrCreateSprite(portTex);
                        pi.preserveAspect = true;
                        pi.color = defeated ? new Color(0.62f, 0.85f, 0.68f, 0.85f) : Color.white;
                        pi.raycastTarget = false;
                    }

                    var nm = CreateUiText("Name", card.transform, _hudFont, 14, TextAnchor.UpperLeft,
                        new Color(1.00f, 0.84f, 0.52f), new Vector2(49f, 54f), new Vector2(186f, 26f));
                    nm.fontStyle = FontStyle.Bold;
                    nm.horizontalOverflow = HorizontalWrapMode.Wrap;
                    nm.verticalOverflow = VerticalWrapMode.Overflow;
                    nm.resizeTextForBestFit = true;
                    nm.resizeTextMinSize = 10;
                    nm.resizeTextMaxSize = 14;
                    nm.text = GetGeneralDisplayName(gen);

                    var st = CreateUiText("Status", card.transform, _hudFont, 12, TextAnchor.UpperLeft,
                        defeated ? new Color(0.45f, 1f, 0.68f) : new Color(1f, 0.56f, 0.62f), new Vector2(49f, 25f), new Vector2(186f, 22f));
                    st.fontStyle = FontStyle.Bold;
                    st.text = defeated ? defeatedLbl : $"{aliveLbl} (T{gen.MinPlanetTier})";

                    var sub = CreateUiText("Theater", card.transform, _hudFont, 11, TextAnchor.UpperLeft,
                        new Color(0.84f, 0.78f, 0.88f), new Vector2(49f, -25f), new Vector2(186f, 66f));
                    sub.horizontalOverflow = HorizontalWrapMode.Wrap;
                    sub.verticalOverflow = VerticalWrapMode.Overflow;
                    sub.resizeTextForBestFit = true;
                    sub.resizeTextMinSize = 9;
                    sub.resizeTextMaxSize = 11;
                    sub.text = $"{GetGeneralRole(gen)}\n{GetTargetPlanetName(gen)}";
                }
            }

            var progress = CreateUiText("Progress", prt, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(1f, 0.86f, 0.54f), new Vector2(0f, -188f), new Vector2(640f, 28f));
            progress.fontStyle = FontStyle.Bold;
            int remaining = Mathf.Max(0, totalCount - defeatedCount);
            progress.text = $"{defeatedLbl}: {defeatedCount}/{totalCount}  |  " +
                ConquestLocalization.Format("archon.generals_remaining", "Generais restantes: {0}", "Generals remaining: {0}", remaining);

            CreateIconModalButton("BtnCouncil", prt, new Vector2(0f, -248f), new Vector2(300f, 46f),
                new Color(0.68f, 0.14f, 0.24f, 0.96f), IconPcGatePath,
                ConquestLocalization.T("archon.war_council", "CONSELHO DE GUERRA", "WAR COUNCIL").ToUpperInvariant(), OpenWarCouncilModal);
        }

        private void OpenCitadelPortalModal()
        {
            ArchonBaseGeneralSpec malakor = null;
            if (_generals != null)
            {
                for (int i = 0; i < _generals.Count; i++)
                    if (string.Equals(_generals[i].GeneralId, MalakorGeneralId, StringComparison.OrdinalIgnoreCase))
                        malakor = _generals[i];
            }

            var prt = CreateDedicatedArchonModalShell(
                "ArchonCitadelPortalModal",
                BgArchonCouncilPath,
                IconPcGatePath,
                ConquestLocalization.T("archon.citadel_portal", "PORTAL DA CIDADELA", "CITADEL PORTAL").ToUpperInvariant(),
                ConquestLocalization.T(
                    "archon.portal_subtitle",
                    "Portal direto para desafiar o Avatar de Malakor",
                    "Direct breach gate to the Avatar of Malakor"),
                960f, 590f);
            _activeDedicatedModal = ActiveDedicatedModalKind.CitadelPortal;

            if (malakor != null)
            {
                var pTex = Resources.Load<Texture2D>(malakor.PortraitResourcePath);
                if (pTex != null)
                {
                    var pGo = new GameObject("MalakorPortrait", typeof(RectTransform), typeof(Image));
                    pGo.transform.SetParent(prt, false);
                    var pr = pGo.GetComponent<RectTransform>();
                    pr.anchoredPosition = new Vector2(-290f, 12f);
                    pr.sizeDelta = new Vector2(210f, 250f);
                    var pi = pGo.GetComponent<Image>();
                    pi.sprite = GetOrCreateSprite(pTex);
                    pi.preserveAspect = true;
                    ApplySlicedFrameOverlay(pGo.transform, FrameGeneralCardPath, 40f, -6f, FrameCardSlotFallbackPath);
                }
            }

            int malakorTier = malakor != null ? Mathf.Max(1, malakor.MinPlanetTier) : 4;
            int defeatedOther = CountDefeatedNonMalakorGenerals(out int totalOther);
            int requiredGenerals = totalOther > 0 ? totalOther : 5;
            bool prereqMet = defeatedOther >= requiredGenerals;
            string diffLbl = ConquestLocalization.T("modal.difficulty", "Dificuldade", "Difficulty");
            string diffVal = GetDifficultyLabel(_selectedDifficulty);

            var statusBar = new GameObject("MalakorPrereqBar", typeof(RectTransform), typeof(Image));
            statusBar.transform.SetParent(prt, false);
            var sbrt = statusBar.GetComponent<RectTransform>();
            sbrt.anchoredPosition = new Vector2(128f, 120f);
            sbrt.sizeDelta = new Vector2(530f, 44f);
            statusBar.GetComponent<Image>().color = prereqMet
                ? new Color(0.08f, 0.24f, 0.16f, 0.94f)
                : new Color(0.34f, 0.08f, 0.10f, 0.96f);
            ApplySlicedFrameOverlay(statusBar.transform, FrameCardSlotFallbackPath, 38f, 0f);
            CreatePngIcon(
                "PrereqIcon",
                statusBar.transform,
                prereqMet ? IconPcCheckPath : IconPcWarningPath,
                new Vector2(-240f, 0f),
                new Vector2(22f, 22f));

            var statusTxt = CreateUiText(
                "PrereqText",
                statusBar.transform,
                _hudFont,
                13,
                TextAnchor.MiddleLeft,
                prereqMet ? new Color(0.62f, 1.00f, 0.78f) : new Color(1.00f, 0.78f, 0.42f),
                new Vector2(14f, 0f),
                new Vector2(478f, 38f));
            statusTxt.fontStyle = FontStyle.Bold;
            statusTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            statusTxt.verticalOverflow = VerticalWrapMode.Overflow;
            statusTxt.resizeTextForBestFit = true;
            statusTxt.resizeTextMinSize = 9;
            statusTxt.resizeTextMaxSize = 13;
            statusTxt.text = prereqMet
                ? LocFormatOr7(
                    "archon.portal_prereq_met_fmt",
                    "{0}: {1}  |  Prerequisite: {2}/{3} Generals defeated",
                    "{0}: {1}  |  Pré-requisito: {2}/{3} Generais derrotados",
                    "{0}: {1}  |  Pré-requisito: {2}/{3} Generais derrotados",
                    "{0}：{1}  |  前置条件：已击败 {2}/{3} 名将军",
                    "{0} : {1}  |  Prérequis : {2}/{3} généraux vaincus",
                    "{0}: {1}  |  Voraussetzung: {2}/{3} Generäle besiegt",
                    "{0}: {1}  |  المتطلب: {2}/{3} من القادة مهزومون",
                    diffLbl, diffVal, defeatedOther, requiredGenerals)
                : LocFormatOr7(
                    "archon.portal_prereq_warn_fmt",
                    "{0}: {1}  |  Prerequisite: {2}/{3} Generals — MAX CHALLENGE",
                    "{0}: {1}  |  Pré-requisito: {2}/{3} Generais — DESAFIO MÁXIMO",
                    "{0}: {1}  |  Pré-requisito: {2}/{3} Generais — DESAFIO MÁXIMO",
                    "{0}：{1}  |  前置条件：{2}/{3} 名将军 — 最高挑战",
                    "{0} : {1}  |  Prérequis : {2}/{3} généraux — DÉFI MAXIMAL",
                    "{0}: {1}  |  Voraussetzung: {2}/{3} Generäle — HÖCHSTE HERAUSFORDERUNG",
                    "{0}: {1}  |  المتطلب: {2}/{3} من القادة — تحدٍ أقصى",
                    diffLbl, diffVal, defeatedOther, requiredGenerals);

            var info = CreateUiText("Info", prt, _hudFont, 14, TextAnchor.UpperLeft,
                new Color(0.98f, 0.86f, 0.88f), new Vector2(128f, -28f), new Vector2(530f, 210f));
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.verticalOverflow = VerticalWrapMode.Overflow;
            info.resizeTextForBestFit = true;
            info.resizeTextMinSize = 10;
            info.resizeTextMaxSize = 14;
            string baseWarning = ConquestLocalization.Format(
                "archon.portal_warning",
                "ATENÇÃO: Atravessar o Portal da Cidadela inicia uma Batalha RTS Tier {0} imediata contra o Avatar de Malakor e toda a Armada Imperial Arconde.\n\nDomine as camadas Solo/Aérea/Cósmica, Detectores contra Furtivos e eficiência de Upkeep.",
                "WARNING: Entering the Citadel Portal initiates an immediate Tier {0} Planetary Conquest RTS battle against the Avatar of Malakor and his full Imperial Armada.\n\nEnsure your forces master Ground, Air & Cosmic altitude layers, Detectors vs Cloaked units, and Upkeep efficiency.",
                malakorTier);
            string challengeNote = prereqMet
                ? LocFormatOr7(
                    "archon.portal_briefing_ready_fmt",
                    "Prerequisite complete ({0}/{1}). Challenging opens the Tactical Briefing so you can pick the difficulty before combat.",
                    "Pré-requisito concluído ({0}/{1}). Ao desafiar, o Briefing Tático será aberto para escolher a dificuldade antes do combate.",
                    "Pré-requisito concluído ({0}/{1}). Ao desafiar, o Resumo Tático será aberto para escolher a dificuldade antes do combate.",
                    "前置条件已完成（{0}/{1}）。发起挑战将打开战术简报，供你在开战前选择难度。",
                    "Prérequis rempli ({0}/{1}). Lancer le défi ouvre le briefing tactique pour choisir la difficulté avant le combat.",
                    "Voraussetzung erfüllt ({0}/{1}). Die Herausforderung öffnet die Einsatzbesprechung zur Wahl der Schwierigkeit vor dem Kampf.",
                    "اكتمل المتطلب ({0}/{1}). سيؤدي التحدي إلى فتح الإيجاز التكتيكي لاختيار الصعوبة قبل المعركة.",
                    defeatedOther, requiredGenerals)
                : LocFormatOr7(
                    "archon.portal_max_challenge_fmt",
                    "MAX CHALLENGE WARNING: Only {0}/{1} preceding generals have been defeated. Malakor fights at full supreme power. Challenging opens the Tactical Briefing so you can pick the difficulty.",
                    "AVISO DE DESAFIO MÁXIMO: Apenas {0}/{1} generais anteriores foram derrotados. Malakor opera em força suprema. Ao desafiar, o Briefing Tático será aberto para escolher a dificuldade.",
                    "AVISO DE DESAFIO MÁXIMO: Apenas {0}/{1} generais anteriores foram derrotados. Malakor combate em força suprema. Ao desafiar, o Resumo Tático será aberto para escolher a dificuldade.",
                    "最高挑战警告：仅击败了 {0}/{1} 名先前将军，马拉科将以巅峰战力迎战。发起挑战将打开战术简报供你选择难度。",
                    "AVERTISSEMENT DÉFI MAXIMAL : Seuls {0}/{1} généraux précédents ont été vaincus. Malakor combat à pleine puissance. Le briefing tactique s'ouvrira pour choisir la difficulté.",
                    "WARNUNG HÖCHSTE HERAUSFORDERUNG: Erst {0}/{1} vorherige Generäle wurden besiegt. Malakor kämpft mit höchster Macht. Die Einsatzbesprechung öffnet sich zur Schwierigkeitswahl.",
                    "تحذير التحدي الأقصى: لم يُهزم سوى {0}/{1} من القادة السابقين. يقاتل مالاكور بكامل قوته العليا. سيُفتح الإيجاز التكتيكي لاختيار الصعوبة.",
                    defeatedOther, requiredGenerals);
            info.text = baseWarning + "\n\n" + challengeNote;

            string challengeLbl = ConquestLocalization.T("archon.challenge", "Desafiar", "Challenge").ToUpperInvariant();
            CreateIconModalButton("BtnChallengeMalakor", prt, new Vector2(-165f, -218f), new Vector2(340f, 48f),
                new Color(0.76f, 0.12f, 0.22f, 0.98f), IconPcGatePath,
                $"{challengeLbl} MALAKOR (RTS)", () => OpenBriefingForGeneral(malakor));
            CreateIconModalButton("BtnOpenDossier", prt, new Vector2(185f, -218f), new Vector2(280f, 48f),
                new Color(0.24f, 0.20f, 0.14f, 0.96f), IconPcStarPath,
                ConquestLocalization.T("archon.view_dossier", "VER DOSSIÊ", "VIEW DOSSIER"), () => OpenGeneralDossierModal(malakor));
        }

        private void EnsureManifestCache()
        {
            if (_manifestCacheBuilt) return;
            _cachedManifestEntries.Clear();
            _cachedManifestOkCount = 0;
            for (int i = 0; i < AllFiftyDriveFbxPaths.Length; i++)
            {
                string path = AllFiftyDriveFbxPaths[i];
                bool exists = Resources.Load<GameObject>(path) != null;
                if (exists) _cachedManifestOkCount++;
                _cachedManifestEntries.Add((path, exists));
            }
            _manifestCacheBuilt = true;
        }

        private WorldGrid3D TryResolveColonyGrid(string planetId)
        {
            if (_session?.PlanetGrids == null || string.IsNullOrWhiteSpace(planetId))
                return null;
            if (_session.PlanetGrids.TryGetValue(planetId, out var direct))
                return direct;
            foreach (var kv in _session.PlanetGrids)
            {
                if (string.Equals(kv.Key, planetId, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
            return null;
        }

        private void AppendColonyExtractionTelemetry(StringBuilder sb, out int conqueredCount, out int activeSiegesCount)
        {
            conqueredCount = 0;
            activeSiegesCount = 0;

            var pc = _session?.PlanetConquest;
            if (pc != null && pc.ActiveSieges != null)
            {
                for (int i = 0; i < pc.ActiveSieges.Count; i++)
                    if (pc.ActiveSieges[i] != null && pc.ActiveSieges[i].Active) activeSiegesCount++;
            }

            sb.AppendLine(LocOr7(
                "archon.extractor_colonies_hdr",
                "--- TRIBUTE / EXTRACTION RATES (ALL COLONIES) ---",
                "--- TAXAS DE TRIBUTO / EXTRAÇÃO (TODAS AS COLÔNIAS) ---",
                "--- TAXAS DE TRIBUTO / EXTRAÇÃO (TODAS AS COLÓNIAS) ---",
                "--- 贡品 / 提取速率（全部殖民地） ---",
                "--- TAUX DE TRIBUT / EXTRACTION (TOUTES LES COLONIES) ---",
                "--- TRIBUT- / EXTRAKTIONSRATEN (ALLE KOLONIEN) ---",
                "--- معدلات الجزية / الاستخراج (جميع المستعمرات) ---"));

            string noColoniesMsg = L7(
                "- No conquered colonies yet. Conquer planets via the War Council to start passive extraction.",
                "- Nenhuma colônia conquistada ainda. Conquiste planetas no Conselho de Guerra para iniciar a extração passiva.",
                "- Nenhuma colónia conquistada ainda. Conquiste planetas no Conselho de Guerra para iniciar a extração passiva.",
                "- 尚无已征服殖民地。通过战争议会征服星球以开启被动提取。",
                "- Aucune colonie conquise pour l'instant. Conquérez des planètes via le Conseil de guerre pour lancer l'extraction passive.",
                "- Noch keine eroberten Kolonien. Erobern Sie Planeten über den Kriegsrat für passive Extraktion.",
                "- لا توجد مستعمرات مفتوحة بعد. افتح الكواكب عبر مجلس الحرب لبدء الاستخراج السلبي.");

            if (pc == null || pc.Records == null || pc.Records.Count == 0)
            {
                sb.AppendLine(noColoniesMsg);
                return;
            }

            float galacticMult = pc.GetGalacticConquestBonuses().PassiveProductionMultiplier;
            int bonusPct = Mathf.RoundToInt((galacticMult - 1f) * 100f);
            string bonusSign = bonusPct >= 0 ? "+" : "";
            sb.AppendLine(Format7(
                "Galactic Production Multiplier: x{0:0.00} ({1}{2}%)",
                "Multiplicador Galáctico de Produção: x{0:0.00} ({1}{2}%)",
                "Multiplicador Galáctico de Produção: x{0:0.00} ({1}{2}%)",
                "星系生产倍率：x{0:0.00}（{1}{2}%）",
                "Multiplicateur galactique de production : x{0:0.00} ({1}{2}%)",
                "Galaktischer Produktionsmultiplikator: x{0:0.00} ({1}{2}%)",
                "مضاعف الإنتاج المجري: x{0:0.00} ({1}{2}%)",
                galacticMult, bonusSign, bonusPct));

            long totalSovPerCycle = 0;
            long totalMetPerCycle = 0;
            long totalMinPerCycle = 0;
            long totalOrgPerCycle = 0;

            for (int i = 0; i < pc.Records.Count; i++)
            {
                var rec = pc.Records[i];
                if (rec == null || !rec.IsConquered) continue;
                conqueredCount++;

                var planet = _session.Galaxy?.GetPlanetOrSecret(rec.PlanetId);
                string colName = planet != null && !string.IsNullOrWhiteSpace(planet.Name) ? planet.Name : rec.PlanetId;
                var (rawSov, rawMet, rawMin, rawOrg) = PlanetConquestManager.ComputeCycleYield(planet, rec.ColonyLevel);

                bool underSiege = pc.IsPlanetUnderSiege(rec.PlanetId);
                float mitigation = 0f;
                if (underSiege && _session.BarracksAndFleet != null && !string.IsNullOrWhiteSpace(rec.PlanetId))
                {
                    var colonyGrid = TryResolveColonyGrid(rec.PlanetId);
                    mitigation = _session.BarracksAndFleet.ComputeColonySiegeMitigation(rec.PlanetId, _session.PlayerSquad, colonyGrid);
                }
                float siegeFactor = pc.EvaluateColonySiegePenalty(rec.PlanetId, mitigation);
                float mult = galacticMult * siegeFactor;

                int sov = rawSov > 0 ? Math.Max(1, (int)Math.Round(rawSov * mult)) : 0;
                int met = rawMet > 0 ? Math.Max(1, (int)Math.Round(rawMet * mult)) : 0;
                int min = rawMin > 0 ? Math.Max(1, (int)Math.Round(rawMin * mult)) : 0;
                int org = rawOrg > 0 ? Math.Max(1, (int)Math.Round(rawOrg * mult)) : 0;

                totalSovPerCycle += sov;
                totalMetPerCycle += met;
                totalMinPerCycle += min;
                totalOrgPerCycle += org;

                string siegeTag = "";
                if (underSiege)
                {
                    int yieldPct = Mathf.RoundToInt(siegeFactor * 100f);
                    int mitPct = Mathf.RoundToInt(mitigation * 100f);
                    siegeTag = mitPct > 0
                        ? Format7(
                            " [SIEGE {0}%, def -{1}%]",
                            " [CERCO {0}%, def -{1}%]",
                            " [CERCO {0}%, def -{1}%]",
                            " [围城 {0}%，防御 -{1}%]",
                            " [SIÈGE {0}%, déf. -{1}%]",
                            " [BELAG. {0}%, Vert. -{1}%]",
                            " [حصار {0}%، دفاع -{1}%]",
                            yieldPct, mitPct)
                        : Format7(
                            " [SIEGE {0}%]",
                            " [CERCO {0}%]",
                            " [CERCO {0}%]",
                            " [围城 {0}%]",
                            " [SIÈGE {0}%]",
                            " [BELAG. {0}%]",
                            " [حصار {0}%]",
                            yieldPct);
                }

                string lvlLabel = ConquestLocalization.Format("hud.level_fmt", "Nv.{0}", "Lv.{0}", rec.ColonyLevel);
                sb.AppendLine(Format7(
                    "- {0} ({1}){2}: +{3} SOB, +{4} Met, +{5} Min, +{6} Org / 60s  |  Pending: +{7} SOB, +{8} Met, +{9} Min, +{10} Org",
                    "- {0} ({1}){2}: +{3} SOB, +{4} Met, +{5} Min, +{6} Org / 60s  |  Pendente: +{7} SOB, +{8} Met, +{9} Min, +{10} Org",
                    "- {0} ({1}){2}: +{3} SOB, +{4} Met, +{5} Min, +{6} Org / 60s  |  Pendente: +{7} SOB, +{8} Met, +{9} Min, +{10} Org",
                    "- {0}（{1}）{2}：+{3} 主权币、+{4} 金属、+{5} 矿物、+{6} 有机 / 60s  |  待领：+{7} 主权币、+{8} 金属、+{9} 矿物、+{10} 有机",
                    "- {0} ({1}){2} : +{3} SOB, +{4} Mét, +{5} Min, +{6} Org / 60s  |  En attente : +{7} SOB, +{8} Mét, +{9} Min, +{10} Org",
                    "- {0} ({1}){2}: +{3} SOB, +{4} Met, +{5} Min, +{6} Org / 60s  |  Ausstehend: +{7} SOB, +{8} Met, +{9} Min, +{10} Org",
                    "- {0} ({1}){2}: +{3} SOB، +{4} فلز، +{5} معدن، +{6} عضوي / 60ث  |  معلق: +{7} SOB، +{8} فلز، +{9} معدن، +{10} عضوي",
                    colName, lvlLabel, siegeTag, sov, met, min, org,
                    rec.AccumulatedSovereigns, rec.AccumulatedMetals, rec.AccumulatedMinerals, rec.AccumulatedOrganic));
            }

            if (conqueredCount == 0)
            {
                sb.AppendLine(noColoniesMsg);
            }
            else
            {
                sb.AppendLine(Format7(
                    "Total Empire Rate ({0}):  +{1} SOB, +{2} Met, +{3} Min, +{4} Org / 60s  (+{5} SOB, +{6} Met, +{7} Min, +{8} Org / h)",
                    "Taxa Total do Império ({0}):  +{1} SOB, +{2} Met, +{3} Min, +{4} Org / 60s  (+{5} SOB, +{6} Met, +{7} Min, +{8} Org / h)",
                    "Taxa Total do Império ({0}):  +{1} SOB, +{2} Met, +{3} Min, +{4} Org / 60s  (+{5} SOB, +{6} Met, +{7} Min, +{8} Org / h)",
                    "帝国总速率（{0}）：+{1} 主权币、+{2} 金属、+{3} 矿物、+{4} 有机 / 60s（+{5} 主权币、+{6} 金属、+{7} 矿物、+{8} 有机 / 时）",
                    "Taux total de l'Empire ({0}) :  +{1} SOB, +{2} Mét, +{3} Min, +{4} Org / 60s  (+{5} SOB, +{6} Mét, +{7} Min, +{8} Org / h)",
                    "Gesamtrate Imperium ({0}):  +{1} SOB, +{2} Met, +{3} Min, +{4} Org / 60s  (+{5} SOB, +{6} Met, +{7} Min, +{8} Org / Std.)",
                    "إجمالي معدل الإمبراطورية ({0}):  +{1} SOB، +{2} فلز، +{3} معدن، +{4} عضوي / 60ث  (+{5} SOB، +{6} فلز، +{7} معدن، +{8} عضوي / ساعة)",
                    conqueredCount,
                    totalSovPerCycle, totalMetPerCycle, totalMinPerCycle, totalOrgPerCycle,
                    totalSovPerCycle * 60, totalMetPerCycle * 60, totalMinPerCycle * 60, totalOrgPerCycle * 60));
            }

            if (pc.TerraNovaConquered)
            {
                sb.AppendLine(Format7(
                    "Terra Nova Legacy Passive Rate:  Minerals +{0:0}/h  |  Organic +{1:0}/h  (Credited: {2} Min / {3} Org)",
                    "Taxa Passiva Legada (Terra Nova):  Minerais +{0:0}/h  |  Orgânica +{1:0}/h  (Creditado: {2} Min / {3} Org)",
                    "Taxa Passiva Legada (Terra Nova):  Minerais +{0:0}/h  |  Orgânica +{1:0}/h  (Creditado: {2} Min / {3} Org)",
                    "新地球遗留被动速率：矿物 +{0:0}/时  |  有机 +{1:0}/时（已入账：{2} 矿物 / {3} 有机）",
                    "Taux passif hérité (Terra Nova) :  Minéraux +{0:0}/h  |  Organique +{1:0}/h  (Crédité : {2} Min / {3} Org)",
                    "Legacy-Passivrate (Terra Nova):  Mineralien +{0:0}/Std.  |  Organisch +{1:0}/Std.  (Gutgeschrieben: {2} Min / {3} Org)",
                    "المعدل السلبي الإرثي (تيرا نوفا):  معادن +{0:0}/ساعة  |  عضوي +{1:0}/ساعة  (المودع: {2} معدن / {3} عضوي)",
                    pc.TerraNovaMineralsPerHour, pc.TerraNovaOrganicPerHour,
                    pc.TerraNovaTotalPassiveMineralsCredited, pc.TerraNovaTotalPassiveOrganicCredited));
            }
        }

        private static int CountEstimatedDisplayLines(string text, int charsPerLine)
        {
            if (string.IsNullOrEmpty(text)) return 1;
            int safeChars = Math.Max(40, charsPerLine);
            int totalLines = 0;
            int runLen = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    totalLines += Math.Max(1, (runLen + safeChars - 1) / safeChars);
                    runLen = 0;
                }
                else if (text[i] != '\r')
                {
                    runLen++;
                }
            }
            if (runLen > 0)
                totalLines += Math.Max(1, (runLen + safeChars - 1) / safeChars);
            return Math.Max(1, totalLines);
        }

        private void OpenDarkExtractorManifestModal()
        {
            bool isDev = DevModeController.IsDevModeEnabled;
            string title = ConquestLocalization.T("archon.dark_extractor", "EXTRATOR SOMBRIO", "DARK EXTRACTOR").ToUpperInvariant();
            string subtitle;
            if (isDev)
            {
                title += " - 50 ASSETS [DEV]";
                subtitle = ConquestLocalization.T(
                    "archon.extractor_subtitle",
                    "Status ao vivo de Models/ArchonBase/ + Models/SquadBattle/Base/ + 6 Generais",
                    "Live status of Models/ArchonBase/ + Models/SquadBattle/Base/ + 6 Generals");
            }
            else
            {
                subtitle = ConquestLocalization.T(
                    "archon.extractor_player_subtitle",
                    "Telemetria ao vivo da extração Arconde e recursos coloniais",
                    "Live Archon extraction and colony resource telemetry");
            }

            var prt = CreateDedicatedArchonModalShell(
                "ArchonDarkExtractorModal",
                BgArchonExtractorPath,
                IconArchonExtractorPath,
                title,
                subtitle,
                1140f, 680f);
            _activeDedicatedModal = ActiveDedicatedModalKind.DarkExtractor;

            var sb = new StringBuilder();
            string summaryText;

            if (isDev)
            {
                EnsureManifestCache();
                sb.AppendLine(ConquestLocalization.T("archon.extractor_dev_manifest_hdr", "--- DEV: MANIFESTO 50 ASSETS ---", "--- DEV: 50 ASSET MANIFEST ---"));
                for (int i = 0; i < _cachedManifestEntries.Count; i++)
                {
                    var entry = _cachedManifestEntries[i];
                    sb.Append(entry.Exists ? "[OK] " : "[FB] ");
                    sb.AppendLine(entry.Path);
                }
                sb.AppendLine();
                sb.AppendLine(ConquestLocalization.T("archon.extractor_generals_hdr", "--- 6 GENERAIS ARCONDES ---", "--- 6 ARCHON GENERALS ---"));
                int genOk = 0;
                if (_generals != null)
                {
                    for (int i = 0; i < _generals.Count; i++)
                    {
                        bool hasDrop = _manifestLoadStatus.TryGetValue(_generals[i].GeneralId, out bool d) && d;
                        if (hasDrop) genOk++;
                        sb.AppendLine($"{(hasDrop ? "[OK]" : "[FB]")} {_generals[i].PrimaryModelResourcePath}");
                    }
                }
                sb.AppendLine();
                AppendColonyExtractionTelemetry(sb, out int devColonies, out _);

                summaryText = ConquestLocalization.Format(
                    "archon.extractor_summary_fmt",
                    "FBXs Drive Carregados: {0}/{1}  |  Generais Drop-In: {2}/6  |  Fallbacks Ativos: {3}",
                    "Drive FBXs Loaded: {0}/{1}  |  Generals Drop-In: {2}/6  |  Fallbacks Active: {3}",
                    _cachedManifestOkCount, AllFiftyDriveFbxPaths.Length, genOk, LoadedFallbackCount)
                    + Format7(
                        "  |  Scenic: {0}  |  Colonies: {1}",
                        "  |  Cênicos: {0}  |  Colônias: {1}",
                        "  |  Cénicos: {0}  |  Colónias: {1}",
                        "  |  布景：{0}  |  殖民地：{1}",
                        "  |  Décor : {0}  |  Colonies : {1}",
                        "  |  Szenerie: {0}  |  Kolonien: {1}",
                        "  |  زخارف: {0}  |  المستعمرات: {1}",
                        LoadedScenicPropCount, devColonies);
            }
            else
            {
                int defeatedCount = 0;
                if (_generals != null && _session != null)
                {
                    for (int i = 0; i < _generals.Count; i++)
                        if (_session.IsArchonGeneralDefeated(_generals[i].GeneralId)) defeatedCount++;
                }

                var pending = _session?.PlanetConquest != null ? _session.PlanetConquest.GetTotalPendingTributes() : new ColonyTributeSummary();
                int sov = _session?.Inventory != null ? _session.Inventory.Gold : 0;
                int dust = _session != null ? _session.CrystalDust : 0;
                int metals = _session?.ResourceMine != null ? _session.ResourceMine.Metals : 0;
                int minerals = _session?.ResourceMine != null ? _session.ResourceMine.Minerals : 0;
                int organic = _session?.ResourceMine != null ? _session.ResourceMine.OrganicMatter : 0;

                sb.AppendLine(ConquestLocalization.T("archon.extractor_telemetry_hdr", "--- TELEMETRIA DE EXTRAÇÃO ---", "--- EXTRACTION TELEMETRY ---"));
                sb.AppendLine();
                sb.AppendLine(Format7(
                    "Empire Stock:  SOB {0}  |  Crystal Dust {1}  |  Metals {2}  |  Minerals {3}  |  Organic {4}",
                    "Estoque Imperial:  SOB {0}  |  Pó de Cristal {1}  |  Metais {2}  |  Minerais {3}  |  Orgânica {4}",
                    "Reserva Imperial:  SOB {0}  |  Pó de Cristal {1}  |  Metais {2}  |  Minerais {3}  |  Orgânica {4}",
                    "帝国库存：主权币 {0}  |  水晶尘 {1}  |  金属 {2}  |  矿物 {3}  |  有机 {4}",
                    "Stock impérial :  SOB {0}  |  Poussière de cristal {1}  |  Métaux {2}  |  Minéraux {3}  |  Organique {4}",
                    "Imperiumslager:  SOB {0}  |  Kristallstaub {1}  |  Metalle {2}  |  Mineralien {3}  |  Organisch {4}",
                    "مخزون الإمبراطورية:  SOB {0}  |  غبار البلور {1}  |  فلزات {2}  |  معادن {3}  |  عضوي {4}",
                    sov, dust, metals, minerals, organic));
                sb.AppendLine(Format7(
                    "Pending Colony Tributes ({0}):  SOB +{1}  |  Metals +{2}  |  Minerals +{3}  |  Organic +{4}",
                    "Tributos Coloniais Pendentes ({0}):  SOB +{1}  |  Metais +{2}  |  Minerais +{3}  |  Orgânica +{4}",
                    "Tributos Coloniais Pendentes ({0}):  SOB +{1}  |  Metais +{2}  |  Minerais +{3}  |  Orgânica +{4}",
                    "待领殖民地贡品（{0}）：主权币 +{1}  |  金属 +{2}  |  矿物 +{3}  |  有机 +{4}",
                    "Tributs coloniaux en attente ({0}) :  SOB +{1}  |  Métaux +{2}  |  Minéraux +{3}  |  Organique +{4}",
                    "Ausstehende Kolonietribute ({0}):  SOB +{1}  |  Metalle +{2}  |  Mineralien +{3}  |  Organisch +{4}",
                    "جزية المستعمرات المعلقة ({0}):  SOB +{1}  |  فلزات +{2}  |  معادن +{3}  |  عضوي +{4}",
                    pending.PlanetsCollected, pending.Sovereigns, pending.Metals, pending.Minerals, pending.Organic));
                sb.AppendLine();
                AppendColonyExtractionTelemetry(sb, out int conqueredCount, out int activeSiegesCount);
                sb.AppendLine();
                sb.AppendLine(ConquestLocalization.T("archon.extractor_generals_hdr", "--- 6 GENERAIS ARCONDES ---", "--- 6 ARCHON GENERALS ---"));
                string defeatedLbl = ConquestLocalization.T("archon.defeated", "Derrotado", "Defeated").ToUpperInvariant();
                string aliveLbl = ConquestLocalization.T("archon.alive", "Ativo", "Active").ToUpperInvariant();
                if (_generals != null)
                {
                    for (int i = 0; i < _generals.Count; i++)
                    {
                        var g = _generals[i];
                        bool def = _session != null && _session.IsArchonGeneralDefeated(g.GeneralId);
                        sb.AppendLine($"- {GetGeneralDisplayName(g)} ({GetTargetPlanetName(g)}, T{g.MinPlanetTier}): {(def ? defeatedLbl : aliveLbl)}");
                    }
                }

                summaryText = ConquestLocalization.Format(
                    "archon.extractor_telemetry_summary_fmt",
                    "Colônias: {0}  |  Cercos Ativos: {1}  |  Generais Derrotados: {2}/6",
                    "Colonies: {0}  |  Active Sieges: {1}  |  Generals Defeated: {2}/6",
                    conqueredCount, activeSiegesCount, defeatedCount);
            }

            string contentText = sb.ToString();
            int displayLines = CountEstimatedDisplayLines(contentText, isDev ? 128 : 102);

            var summary = CreateUiText("Summary", prt, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(0.75f, 1f, 0.84f), new Vector2(0f, 224f), new Vector2(960f, 28f));
            summary.fontStyle = FontStyle.Bold;
            summary.text = summaryText;

            var scrollGo = new GameObject("AssetScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(prt, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(0f, -20f);
            srt.sizeDelta = new Vector2(1020f, 430f);
            scrollGo.GetComponent<Image>().color = new Color(0.045f, 0.038f, 0.032f, 0.88f);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var crt = contentGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f); crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            float contentH = Mathf.Max(390f, (displayLines + 4) * (isDev ? 18.5f : 22f));
            crt.sizeDelta = new Vector2(0f, contentH);

            var listTxt = CreateUiText("AssetListText", contentGo.transform, _hudFont, isDev ? 12 : 14, TextAnchor.UpperLeft,
                new Color(0.88f, 0.90f, 0.96f), Vector2.zero, new Vector2(980f, contentH));
            listTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            listTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            listTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
            listTxt.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            listTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            listTxt.verticalOverflow = VerticalWrapMode.Overflow;
            listTxt.text = contentText;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = crt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;

            CreateIconModalButton("BtnCouncil", prt, new Vector2(0f, -278f), new Vector2(310f, 44f),
                new Color(0.68f, 0.14f, 0.24f, 0.96f), IconPcGatePath,
                ConquestLocalization.T("archon.war_council", "CONSELHO DE GUERRA", "WAR COUNCIL").ToUpperInvariant() + " (RTS)", OpenWarCouncilModal);
        }

        private void OpenGeneralDossierModal(ArchonBaseGeneralSpec gen)
        {
            if (gen == null) return;
            var def = SquadConquestCatalog.GetArchonGeneral(gen.GeneralId);
            var bodyDef = def != null && def.HeroDef != null ? def.HeroDef.Body : null;
            bool defeated = _session != null && _session.IsArchonGeneralDefeated(gen.GeneralId);
            string statusLbl = defeated
                ? ConquestLocalization.T("archon.defeated", "Derrotado", "Defeated").ToUpperInvariant()
                : ConquestLocalization.T("archon.alive", "Ativo", "Active").ToUpperInvariant();
            string genName = GetGeneralDisplayName(gen);

            var prt = CreateDedicatedArchonModalShell(
                "ArchonGeneralDossierModal",
                BgArchonCouncilPath,
                IconArchonAltarPath,
                genName,
                $"{GetGeneralTitle(gen)}  |  {GetGeneralRole(gen)}  |  {statusLbl}",
                1040f, 640f);
            _activeDedicatedModal = ActiveDedicatedModalKind.GeneralDossier;
            _activeDossierGeneral = gen;

            // Retrato PNG emoldurado
            var portFrame = new GameObject("PortraitCard", typeof(RectTransform), typeof(Image));
            portFrame.transform.SetParent(prt, false);
            var pfrt = portFrame.GetComponent<RectTransform>();
            pfrt.anchoredPosition = new Vector2(-310f, 0f);
            pfrt.sizeDelta = new Vector2(268f, 340f);
            portFrame.GetComponent<Image>().color = defeated ? new Color(0.08f, 0.18f, 0.14f, 0.96f) : new Color(0.10f, 0.05f, 0.05f, 0.96f);

            var portTex = Resources.Load<Texture2D>(gen.PortraitResourcePath);
            if (portTex != null)
            {
                var pImgGo = new GameObject("PortraitImg", typeof(RectTransform), typeof(Image));
                pImgGo.transform.SetParent(portFrame.transform, false);
                var pirt = pImgGo.GetComponent<RectTransform>();
                pirt.anchorMin = Vector2.zero; pirt.anchorMax = Vector2.one;
                pirt.offsetMin = new Vector2(8f, 8f); pirt.offsetMax = new Vector2(-8f, -8f);
                var pi = pImgGo.GetComponent<Image>();
                pi.sprite = GetOrCreateSprite(portTex);
                pi.preserveAspect = true;
                pi.color = defeated ? new Color(0.68f, 0.88f, 0.74f, 0.90f) : Color.white;
            }
            ApplySlicedFrameOverlay(portFrame.transform, FrameGeneralCardPath, 42f, -4f, FrameCardSlotFallbackPath);

            // Ficha completa de combate: HP / ATK / Armadura / Camada / Tags / Lore
            var sb = new StringBuilder();
            string targetPlanet = GetTargetPlanetName(gen);
            sb.AppendLine(ConquestLocalization.Format(
                "archon.dossier_theater_fmt",
                "Teatro: {0} (Tier {1}+)  |  Rota: {2}",
                "Theater: {0} (Tier {1}+)  |  Lane: {2}",
                targetPlanet, gen.MinPlanetTier, gen.PreferredLane));
            if (bodyDef != null)
            {
                var layer = bodyDef.ResolveAltitudeLayer();
                string layerLbl = layer == SquadAltitudeLayer.Cosmic
                    ? ConquestLocalization.T("archon.layer_cosmic", "CÓSMICA", "COSMIC")
                    : layer == SquadAltitudeLayer.Air
                        ? ConquestLocalization.T("archon.layer_air", "AÉREA", "AIR")
                        : ConquestLocalization.T("archon.layer_ground", "SOLO", "GROUND");
                string hpLbl = ConquestLocalization.T("hud.hp", "HP", "HP");
                string dmgLbl = ConquestLocalization.T("hud.damage", "ATK", "ATK");
                string armLbl = ConquestLocalization.T("hud.armor", "ARM", "ARM");
                string rngLbl = ConquestLocalization.T("hud.range", "Alcance", "Range");
                string spdLbl = ConquestLocalization.T("archon.speed_short", "Vel.", "Speed");
                string altLbl = L7("Altitude", "Altitude", "Altitude", "高度", "Altitude", "Höhe", "الارتفاع");
                string tagsLbl = L7("Tags", "Tags", "Etiquetas", "标签", "Balises", "Tags", "الوسوم");
                sb.AppendLine($"{hpLbl}: {bodyDef.MaxHp:0}   |   {dmgLbl}: {bodyDef.Damage} ({bodyDef.AttackType})   |   {armLbl}: {bodyDef.Armor:0.#} ({bodyDef.ArmorType})");
                sb.AppendLine($"{rngLbl}: {bodyDef.AttackRange:0.#}m   |   {spdLbl}: {bodyDef.MoveSpeed:0.#}   |   {altLbl}: {layerLbl}");
                sb.AppendLine($"{tagsLbl}: {bodyDef.Tags}");
            }
            sb.AppendLine();
            sb.AppendLine(GetGeneralLore(gen));

            var statsTxt = CreateUiText("DossierStats", prt, _hudFont, 13, TextAnchor.UpperLeft,
                new Color(0.95f, 0.90f, 0.96f), new Vector2(150f, 82f), new Vector2(600f, 176f));
            statsTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            statsTxt.verticalOverflow = VerticalWrapMode.Overflow;
            statsTxt.resizeTextForBestFit = true;
            statsTxt.resizeTextMinSize = 10;
            statsTxt.resizeTextMaxSize = 13;
            statsTxt.text = sb.ToString();

            var abHeader = CreateUiText("AbilitiesHeader", prt, _hudFont, 13, TextAnchor.MiddleLeft,
                new Color(1.00f, 0.82f, 0.48f), new Vector2(150f, -24f), new Vector2(600f, 22f));
            abHeader.fontStyle = FontStyle.Bold;
            abHeader.text = ConquestLocalization.T("archon.active_abilities", "HABILIDADES ATIVAS", "ACTIVE ABILITIES");

            // Grade 2x2 de cards de habilidade com icones PNG reais e fallback tematico
            if (def != null && def.HeroDef != null && def.HeroDef.Abilities != null)
            {
                int abCount = Mathf.Min(4, def.HeroDef.Abilities.Count);
                for (int i = 0; i < abCount; i++)
                {
                    var ab = def.HeroDef.Abilities[i];
                    int col = i % 2;
                    int row = i / 2;
                    float cx = 1f + col * 300f;
                    float cy = -72f - row * 68f;

                    var abCard = new GameObject("AbilityCard_" + i, typeof(RectTransform), typeof(Image));
                    abCard.transform.SetParent(prt, false);
                    var art = abCard.GetComponent<RectTransform>();
                    art.anchoredPosition = new Vector2(cx, cy);
                    art.sizeDelta = new Vector2(292f, 60f);
                    abCard.GetComponent<Image>().color = new Color(0.11f, 0.06f, 0.05f, 0.92f);
                    ApplySlicedFrameOverlay(abCard.transform, FrameCardSlotFallbackPath, 38f, 0f);

                    var abTex = ResolveArchonAbilityIcon(ab);
                    if (abTex != null)
                    {
                        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                        iconGo.transform.SetParent(abCard.transform, false);
                        var irt = iconGo.GetComponent<RectTransform>();
                        irt.anchoredPosition = new Vector2(-116f, 0f);
                        irt.sizeDelta = new Vector2(40f, 40f);
                        var iconImg = iconGo.GetComponent<Image>();
                        iconImg.sprite = GetOrCreateSprite(abTex);
                        iconImg.preserveAspect = true;
                        iconImg.raycastTarget = false;
                    }

                    var abName = CreateUiText("Name", abCard.transform, _hudFont, 12, TextAnchor.MiddleLeft,
                        new Color(1.00f, 0.88f, 0.62f), new Vector2(22f, 11f), new Vector2(224f, 22f));
                    abName.fontStyle = FontStyle.Bold;
                    abName.text = (ab.IsUltimate ? "[ULT] " : "") + GetAbilityName(ab);

                    var abMeta = CreateUiText("Meta", abCard.transform, _hudFont, 11, TextAnchor.MiddleLeft,
                        new Color(0.84f, 0.80f, 0.92f), new Vector2(22f, -12f), new Vector2(224f, 18f));
                    abMeta.text = Format7(
                        "{0} | CD {1:0.#}s | Rng {2:0.#}m",
                        "{0} | CD {1:0.#}s | Alc. {2:0.#}m",
                        "{0} | CD {1:0.#}s | Alc. {2:0.#}m",
                        "{0} | 冷却 {1:0.#}s | 射程 {2:0.#}m",
                        "{0} | Rech. {1:0.#}s | Port. {2:0.#}m",
                        "{0} | Abk. {1:0.#}s | Rw. {2:0.#}m",
                        "{0} | تهدئة {1:0.#}ث | مدى {2:0.#}م",
                        ab.Kind, ab.Cooldown, ab.Range);
                }
            }

            string actionWord = defeated
                ? ConquestLocalization.T("modal.rematch", "Revanche", "Rematch").ToUpperInvariant()
                : ConquestLocalization.T("archon.challenge", "Desafiar", "Challenge").ToUpperInvariant();
            CreateIconModalButton("BtnChallenge", prt, new Vector2(-175f, -254f), new Vector2(320f, 46f),
                new Color(0.74f, 0.14f, 0.24f, 0.98f), IconPcGatePath,
                $"{actionWord} {genName.ToUpperInvariant()}",
                () => OpenBriefingForGeneral(gen));
            CreateIconModalButton("BtnViewAll", prt, new Vector2(175f, -254f), new Vector2(300f, 46f),
                new Color(0.24f, 0.20f, 0.14f, 0.96f), IconArchonAltarPath,
                ConquestLocalization.T("archon.view_all_generals", "VER TODOS OS 6 GENERAIS", "VIEW ALL 6 GENERALS"), OpenWarCouncilModal);
        }

        public void OpenWarCouncilModal()
        {
            if (_warCouncilRootGo == null || _warCouncilBuiltLang != LocalizationCatalog.ActiveLanguage)
            {
                if (_warCouncilRootGo != null)
                {
                    DestroySafe(_warCouncilRootGo);
                    _warCouncilRootGo = null;
                }
                BuildWarCouncilModal();
            }
            // Activate War Council flag before closing sibling modals so cursor ownership never flickers.
            ClearMapWalkTarget();
            _warCouncilOpen = true;
            SyncModalInputAndCursor();
            if (_modalOpen) CloseModal();
            _warCouncilRootGo.SetActive(true);
            RefreshWarCouncilGeneralCards();
            RefreshWarCouncilSelectionLabel();
            RefreshDifficultyButtonsVisual();
        }

        public void CloseWarCouncilModal()
        {
            _warCouncilOpen = false;
            if (_warCouncilRootGo != null) _warCouncilRootGo.SetActive(false);
            SyncModalInputAndCursor();
        }

        private void RefreshWarCouncilGeneralCards()
        {
            string defeatedTag = " [" + ConquestLocalization.T("archon.defeated", "Derrotado", "Defeated").ToUpperInvariant() + "]";
            string challengeText = ConquestLocalization.T("archon.challenge", "Desafiar", "Challenge").ToUpperInvariant() + " RTS";
            string rematchText = ConquestLocalization.T("modal.rematch", "Revanche", "Rematch").ToUpperInvariant() + " RTS";
            for (int i = 0; i < _warCouncilCards.Count; i++)
            {
                var c = _warCouncilCards[i];
                if (c == null || c.Spec == null) continue;
                bool defeated = _session != null && _session.IsArchonGeneralDefeated(c.Spec.GeneralId);
                bool selected = _selectedGeneral != null
                    && string.Equals(_selectedGeneral.GeneralId, c.Spec.GeneralId, StringComparison.OrdinalIgnoreCase);
                if (c.CardBg != null)
                {
                    if (selected)
                    {
                        c.CardBg.color = defeated
                            ? new Color(0.16f, 0.34f, 0.24f, 0.98f)
                            : new Color(0.28f, 0.09f, 0.16f, 0.98f);
                    }
                    else
                    {
                        c.CardBg.color = defeated
                            ? new Color(0.08f, 0.20f, 0.14f, 0.94f)
                            : new Color(0.11f, 0.055f, 0.065f, 0.94f);
                    }
                }
                if (c.SelectionAccent != null)
                    c.SelectionAccent.gameObject.SetActive(selected);
                if (c.PortraitImg != null && c.PortraitImg.sprite != null)
                    c.PortraitImg.color = defeated ? new Color(0.62f, 0.85f, 0.68f, 0.85f) : Color.white;
                if (c.NameTxt != null)
                {
                    c.NameTxt.text = GetGeneralDisplayName(c.Spec);
                    c.NameTxt.color = selected ? new Color(1.00f, 0.94f, 0.66f) : new Color(1.00f, 0.84f, 0.54f);
                }
                if (c.RoleTxt != null)
                {
                    c.RoleTxt.color = defeated ? new Color(0.45f, 1f, 0.68f) : new Color(0.90f, 0.72f, 0.74f);
                    c.RoleTxt.text = $"{GetGeneralTitle(c.Spec)}\nT{c.Spec.MinPlanetTier} | {GetTargetPlanetName(c.Spec)}{(defeated ? defeatedTag : "")}";
                }
                if (c.ChallengeLbl != null)
                    c.ChallengeLbl.text = defeated ? rematchText : challengeText;
            }
        }

        private void RefreshWarCouncilSelectionLabel()
        {
            if (_warCouncilSelectedText == null || _selectedGeneral == null) return;
            bool defeated = _session != null && _session.IsArchonGeneralDefeated(_selectedGeneral.GeneralId);
            string tag = defeated ? (" [" + ConquestLocalization.T("archon.defeated", "Derrotado", "Defeated").ToUpperInvariant() + "]") : "";
            string planet = GetTargetPlanetName(_selectedGeneral);
            string diff = GetDifficultyLabel(_selectedDifficulty);
            string diffLbl = ConquestLocalization.T("modal.difficulty", "Dificuldade", "Difficulty");
            string genName = GetGeneralDisplayName(_selectedGeneral);
            _warCouncilSelectedText.text = ConquestLocalization.Format(
                "archon.selected_summary_fmt",
                "Alvo: {0}{1} | Teatro: {2} (T{3}) | {4}: {5}",
                "Selected: {0}{1} | {2} (T{3}) | {4}: {5}",
                genName, tag, planet, _selectedGeneral.MinPlanetTier, diffLbl, diff);
        }

        private void RefreshDifficultyButtonsVisual()
        {
            for (int i = 0; i < _difficultyBtnImages.Count; i++)
            {
                if (_difficultyBtnImages[i] == null) continue;
                bool active = (int)_selectedDifficulty == i;
                _difficultyBtnImages[i].color = active
                    ? new Color(0.76f, 0.16f, 0.24f, 0.96f)
                    : new Color(0.18f, 0.15f, 0.12f, 0.92f);
            }
        }

        private void RefreshHudLocalizedLabels()
        {
            _hudBuiltLang = LocalizationCatalog.ActiveLanguage;
            if (_btnWarCouncilLbl != null)
                _btnWarCouncilLbl.text = ConquestLocalization.T("archon.war_council", "Conselho de Guerra", "War Council").ToUpperInvariant() + " / RTS";
            if (_btnReturnShipLbl != null)
                _btnReturnShipLbl.text = ConquestLocalization.T("archon.return", "Retornar à Nave-Mãe", "Return to Mothership").ToUpperInvariant();
            UpdateZoneBanner();
        }

        private void UpdateZoneBanner()
        {
            if (_zoneBannerText == null || _habitats == null || _heroActor == null) return;
            Vector3 p = _heroActor.position;
            string label = ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Imperial Arconde", "Archon Imperial Fortress").ToUpperInvariant();
            for (int i = 0; i < _habitats.Count; i++)
            {
                var h = _habitats[i];
                float nx = (p.x - h.CenterX) / Mathf.Max(1f, h.RadiusX);
                float nz = (p.z - h.CenterZ) / Mathf.Max(1f, h.RadiusZ);
                if (nx * nx + nz * nz <= 1.0f)
                {
                    label = ConquestLocalization.T("archon.title", "Base Arconde", "Archon Base").ToUpperInvariant()
                        + " - " + GetHabitatName(h).ToUpperInvariant();
                    break;
                }
            }
            CurrentDistrictBanner = label;
            _zoneBannerText.text = label;
        }

        internal void CollectMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;
            bool dockMarkerAdded = false;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                Vector3 p = st.transform.position;
                switch (st.Kind)
                {
                    case ArchonBaseInteractKind.WarTable:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Mission, WorldX = p.x, WorldZ = p.z, Label = "RTS", AlwaysVisible = true });
                        break;
                    case ArchonBaseInteractKind.StarshipDock:
                        if (!dockMarkerAdded)
                        {
                            dockMarkerAdded = true;
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = ConquestLocalization.T("archon.dock_short", "NAVE", "SHIP"), AlwaysVisible = true });
                        }
                        break;
                    case ArchonBaseInteractKind.DarkExtractor:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = ConquestLocalization.T("archon.dark_extractor", "EXTRATOR", "EXTRACTOR").ToUpperInvariant(), AlwaysVisible = true });
                        break;
                    case ArchonBaseInteractKind.CitadelPortal:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Mission, WorldX = p.x, WorldZ = p.z, Label = ConquestLocalization.T("archon.citadel_short", "CIDADELA", "CITADEL"), AlwaysVisible = true });
                        break;
                    case ArchonBaseInteractKind.GeneralsAltar:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = "ALTAR", AlwaysVisible = true });
                        break;
                    case ArchonBaseInteractKind.GeneralPedestal:
                        bool defeated = _session != null && _session.IsArchonGeneralDefeated(st.RefId);
                        into.Add(new KharDunHudMinimap.Marker { Kind = defeated ? KharDunHudMinimap.MarkerKind.Checkpoint : KharDunHudMinimap.MarkerKind.Enemy, WorldX = p.x, WorldZ = p.z });
                        break;
                }
            }
        }

        private void UpdateCamera()
        {
            if (MainCamera == null || _heroActor == null) return;
            Vector3 pivot = _heroActor.position + Vector3.up * 1.85f;
            Quaternion rot = Quaternion.Euler(OrbitPitchDegrees, OrbitYawDegrees, 0f);
            MainCamera.transform.position = pivot + rot * (Vector3.back * OrbitDistanceMeters);
            MainCamera.transform.LookAt(pivot);
        }

        private void BuildHud()
        {
            _hudBuiltLang = LocalizationCatalog.ActiveLanguage;
            var canvasGo = new GameObject("ArchonBase_HudCanvas");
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

            // Banner superior com icone PNG real
            var banner = new GameObject("ZoneBanner", typeof(RectTransform));
            banner.transform.SetParent(canvasGo.transform, false);
            var brt = banner.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -24f);
            brt.sizeDelta = new Vector2(720f, 40f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            CreatePngIcon("BannerIcon", banner.transform, IconArchonCitadelPath, new Vector2(-326f, 0f), new Vector2(26f, 26f));
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.72f, 0.68f), new Vector2(14f, 0f), new Vector2(650f, 34f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Imperial Arconde", "Archon Imperial Fortress").ToUpperInvariant();
            CurrentDistrictBanner = _zoneBannerText.text;

            // Botoes rapidos no topo-esquerdo com icones PNG reais
            _btnWarCouncilLbl = CreateHudActionButton("BtnWarCouncil", canvasGo.transform, new Vector2(148f, -28f), new Vector2(246f, 42f),
                IconArchonCitadelPath, ConquestLocalization.T("archon.war_council", "Conselho de Guerra", "War Council").ToUpperInvariant() + " / RTS",
                new Color(0.58f, 0.12f, 0.18f, 0.94f), OpenWarCouncilModal);
            _btnReturnShipLbl = CreateHudActionButton("BtnReturnShip", canvasGo.transform, new Vector2(148f, -78f), new Vector2(246f, 42f),
                IconArchonDockPath, ConquestLocalization.T("archon.return", "Retornar à Nave-Mãe", "Return to Mothership").ToUpperInvariant(),
                new Color(0.24f, 0.20f, 0.14f, 0.94f), ReturnToMotherShip);

            // Toast transitorio
            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.85f);
            trt.anchorMax = new Vector2(0.5f, 0.85f);
            trt.sizeDelta = new Vector2(840f, 46f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.88f, 0.82f), Vector2.zero, new Vector2(800f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);

            _minimapSource = new ArchonBaseMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, _hudFont, _minimapSource);
            _minimap?.SetMapWalkTargetSource(_minimapSource);
            _minimap?.SetTeleportToShipHandler(ReturnToMotherShip, () => true);

            _worldPrompt.Ensure(_hudCanvas.transform, _hudFont, () =>
            {
                if (_nearestStation != null) HandleStation(_nearestStation);
            });
        }

        private void BuildWarCouncilModal()
        {
            _warCouncilBuiltLang = LocalizationCatalog.ActiveLanguage;
            _warCouncilCards.Clear();
            _difficultyButtons.Clear();
            _difficultyBtnImages.Clear();

            _warCouncilRootGo = new GameObject("ArchonWarCouncilModal", typeof(RectTransform), typeof(Image));
            _warCouncilRootGo.transform.SetParent(_hudCanvas.transform, false);
            var overlayRt = _warCouncilRootGo.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;
            var wcOvImg = _warCouncilRootGo.GetComponent<Image>();
            wcOvImg.color = new Color(0.02f, 0.01f, 0.02f, 0.86f);
            wcOvImg.raycastTarget = true;
            AddModalBackdropCloseButton(_warCouncilRootGo.transform, CloseWarCouncilModal);

            var panel = new GameObject("WarCouncilPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_warCouncilRootGo.transform, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(1200f, 716f);
            var panelImg = panel.GetComponent<Image>();
            panelImg.raycastTarget = true;
            var bgTex = Resources.Load<Texture2D>(BgArchonCouncilPath) ?? Resources.Load<Texture2D>(BgWarRoomFallbackPath);
            if (bgTex != null)
            {
                panelImg.sprite = GetOrCreateSprite(bgTex);
                panelImg.color = new Color(1f, 1f, 1f, 0.98f);
            }
            else
            {
                panelImg.color = new Color(0.06f, 0.03f, 0.04f, 0.94f);
            }

            // Dark readability scrim
            var scrim = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(panel.transform, false);
            var srt = scrim.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            var sImg = scrim.GetComponent<Image>();
            sImg.color = new Color(0.04f, 0.02f, 0.03f, 0.48f);
            sImg.raycastTarget = false;

            AddObsidianCrimsonBorderAccent(panel.transform);
            ApplySlicedFrameOverlay(panel.transform, FrameArchonModalPath, 88f, -10f);

            CreatePngIcon("ModalIcon", panel.transform, IconArchonAltarPath, new Vector2(-544f, 310f), new Vector2(40f, 40f));
            var title = CreateUiText("ModalTitle", panel.transform, PartyUiKit.TitleFont ?? _hudFont, 28, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.82f, 0.52f), new Vector2(0f, 308f), new Vector2(920f, 44f));
            title.fontStyle = FontStyle.Bold;
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 18;
            title.resizeTextMaxSize = 28;
            title.text = ConquestLocalization.T("archon.war_council", "Conselho de Guerra Arconde", "Archon War Council").ToUpperInvariant();

            CreateIconModalButton("BtnCloseX", panel.transform, new Vector2(554f, 314f), new Vector2(42f, 42f),
                new Color(0.32f, 0.07f, 0.11f, 0.96f), IconPcClosePath, "", CloseWarCouncilModal);

            _warCouncilSelectedText = CreateUiText("SelectedSummary", panel.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(0.96f, 0.84f, 0.72f), new Vector2(0f, 264f), new Vector2(980f, 28f));
            _warCouncilSelectedText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _warCouncilSelectedText.verticalOverflow = VerticalWrapMode.Overflow;
            _warCouncilSelectedText.resizeTextForBestFit = true;
            _warCouncilSelectedText.resizeTextMinSize = 11;
            _warCouncilSelectedText.resizeTextMaxSize = 15;

            // Seletor de dificuldade
            string[] diffLabels =
            {
                GetDifficultyLabel(SquadAiDifficulty.Easy),
                GetDifficultyLabel(SquadAiDifficulty.Normal),
                GetDifficultyLabel(SquadAiDifficulty.Hard)
            };
            for (int d = 0; d < diffLabels.Length; d++)
            {
                int diffIdx = d;
                var dGo = new GameObject("DiffBtn_" + d, typeof(RectTransform), typeof(Image), typeof(Button));
                dGo.transform.SetParent(panel.transform, false);
                var drt = dGo.GetComponent<RectTransform>();
                drt.anchoredPosition = new Vector2((d - 1) * 154f, 222f);
                drt.sizeDelta = new Vector2(140f, 34f);
                var dImg = dGo.GetComponent<Image>();
                var dBtn = dGo.GetComponent<Button>();
                dBtn.onClick.AddListener(() =>
                {
                    _selectedDifficulty = (SquadAiDifficulty)diffIdx;
                    RefreshDifficultyButtonsVisual();
                    RefreshWarCouncilSelectionLabel();
                });
                ApplySlicedFrameOverlay(dGo.transform, FrameCardSlotFallbackPath, 40f, 0f);
                CreatePngIcon("DiffIcon", dGo.transform, IconPcStarPath, new Vector2(-46f, 0f), new Vector2(16f, 16f));
                var dTxt = CreateUiText("Lbl", dGo.transform, _hudFont, 13, TextAnchor.MiddleCenter, Color.white, new Vector2(10f, 0f), new Vector2(104f, 30f));
                dTxt.fontStyle = FontStyle.Bold;
                dTxt.text = diffLabels[d];
                _difficultyButtons.Add(dBtn);
                _difficultyBtnImages.Add(dImg);
            }

            // Grade 3x2 com retratos PNG reais + frame_archon_general_card
            if (_generals != null)
            {
                string defeatedTag = " [" + ConquestLocalization.T("archon.defeated", "Derrotado", "Defeated").ToUpperInvariant() + "]";
                string challengeText = ConquestLocalization.T("archon.challenge", "Desafiar", "Challenge").ToUpperInvariant() + " RTS";
                string rematchText = ConquestLocalization.T("modal.rematch", "Revanche", "Rematch").ToUpperInvariant() + " RTS";
                for (int i = 0; i < _generals.Count; i++)
                {
                    var gen = _generals[i];
                    bool defeated = _session != null && _session.IsArchonGeneralDefeated(gen.GeneralId);
                    int col = i % 3;
                    int row = i / 3;
                    float cx = (col - 1) * 370f;
                    float cy = 62f - row * 212f;

                    var card = new GameObject("GeneralCard_" + gen.GeneralId, typeof(RectTransform), typeof(Image), typeof(Button));
                    card.transform.SetParent(panel.transform, false);
                    var crt = card.GetComponent<RectTransform>();
                    crt.anchoredPosition = new Vector2(cx, cy);
                    crt.sizeDelta = new Vector2(346f, 194f);
                    var cardBg = card.GetComponent<Image>();
                    bool isSelected = _selectedGeneral != null
                        && string.Equals(_selectedGeneral.GeneralId, gen.GeneralId, StringComparison.OrdinalIgnoreCase);
                    cardBg.color = isSelected
                        ? (defeated ? new Color(0.16f, 0.34f, 0.24f, 0.98f) : new Color(0.28f, 0.09f, 0.16f, 0.98f))
                        : (defeated ? new Color(0.08f, 0.20f, 0.14f, 0.94f) : new Color(0.11f, 0.055f, 0.065f, 0.94f));

                    var accentGo = new GameObject("SelectionAccent", typeof(RectTransform), typeof(Image));
                    accentGo.transform.SetParent(panel.transform, false);
                    accentGo.transform.SetSiblingIndex(card.transform.GetSiblingIndex());
                    var accRt = accentGo.GetComponent<RectTransform>();
                    accRt.anchorMin = accRt.anchorMax = new Vector2(0.5f, 0.5f);
                    accRt.anchoredPosition = new Vector2(cx, cy);
                    accRt.sizeDelta = new Vector2(354f, 202f);
                    var selectionAccent = accentGo.GetComponent<Image>();
                    selectionAccent.color = new Color(1.00f, 0.80f, 0.32f, 0.92f);
                    selectionAccent.raycastTarget = false;
                    accentGo.SetActive(isSelected);

                    ApplySlicedFrameOverlay(card.transform, FrameGeneralCardPath, 42f, 0f, FrameCardSlotFallbackPath);
                    var captured = gen;
                    card.GetComponent<Button>().onClick.AddListener(() =>
                    {
                        _selectedGeneral = captured;
                        RefreshWarCouncilGeneralCards();
                        RefreshWarCouncilSelectionLabel();
                    });

                    var portGo = new GameObject("Portrait_" + gen.GeneralId, typeof(RectTransform), typeof(Image));
                    portGo.transform.SetParent(card.transform, false);
                    var portRt = portGo.GetComponent<RectTransform>();
                    portRt.anchoredPosition = new Vector2(-104f, 6f);
                    portRt.sizeDelta = new Vector2(110f, 134f);
                    var portImg = portGo.GetComponent<Image>();
                    portImg.preserveAspect = true;
                    portImg.raycastTarget = false;
                    var portTex = Resources.Load<Texture2D>(gen.PortraitResourcePath);
                    if (portTex != null)
                    {
                        portImg.sprite = GetOrCreateSprite(portTex);
                        portImg.color = defeated ? new Color(0.62f, 0.85f, 0.68f, 0.85f) : Color.white;
                    }
                    else
                        portImg.color = new Color(0.45f, 0.12f, 0.18f, 1f);

                    var nameLbl = CreateUiText("Name", card.transform, _hudFont, 15, TextAnchor.UpperLeft,
                        isSelected ? new Color(1.00f, 0.94f, 0.66f) : new Color(1.00f, 0.84f, 0.54f), new Vector2(60f, 62f), new Vector2(198f, 28f));
                    nameLbl.fontStyle = FontStyle.Bold;
                    nameLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                    nameLbl.verticalOverflow = VerticalWrapMode.Overflow;
                    nameLbl.resizeTextForBestFit = true;
                    nameLbl.resizeTextMinSize = 10;
                    nameLbl.resizeTextMaxSize = 15;
                    nameLbl.text = GetGeneralDisplayName(gen);

                    var roleLbl = CreateUiText("Role", card.transform, _hudFont, 12, TextAnchor.UpperLeft,
                        defeated ? new Color(0.45f, 1f, 0.68f) : new Color(0.90f, 0.72f, 0.74f), new Vector2(60f, 10f), new Vector2(198f, 60f));
                    roleLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                    roleLbl.verticalOverflow = VerticalWrapMode.Overflow;
                    roleLbl.resizeTextForBestFit = true;
                    roleLbl.resizeTextMinSize = 9;
                    roleLbl.resizeTextMaxSize = 12;
                    roleLbl.text = $"{GetGeneralTitle(gen)}\nT{gen.MinPlanetTier} | {GetTargetPlanetName(gen)}{(defeated ? defeatedTag : "")}";

                    var challengeLbl = CreateIconModalButton("Challenge_" + gen.GeneralId, card.transform, new Vector2(60f, -52f), new Vector2(194f, 38f),
                        new Color(0.68f, 0.14f, 0.22f, 0.96f), IconPcGatePath,
                        defeated ? rematchText : challengeText, () => OpenBriefingForGeneral(captured), 11);
                    if (challengeLbl != null)
                    {
                        challengeLbl.resizeTextForBestFit = true;
                        challengeLbl.resizeTextMinSize = 9;
                        challengeLbl.resizeTextMaxSize = 11;
                    }

                    _warCouncilCards.Add(new WarCouncilCardRef
                    {
                        CardBg = cardBg,
                        SelectionAccent = selectionAccent,
                        PortraitImg = portImg,
                        NameTxt = nameLbl,
                        RoleTxt = roleLbl,
                        ChallengeLbl = challengeLbl,
                        Spec = gen
                    });
                }
            }

            // Rodape centralizado (x = -436..+436, espacamento uniforme 24px) com icones PNG reais
            CreateIconModalButton("BtnLaunchSelected", panel.transform, new Vector2(-270f, -298f), new Vector2(332f, 46f),
                new Color(0.76f, 0.16f, 0.24f, 0.98f), IconPcGatePath,
                ConquestLocalization.T("archon.launch_selected", "LANÇAR CONQUISTA RTS", "LAUNCH SELECTED CONQUEST"), () => OpenBriefingForGeneral(_selectedGeneral));
            CreateIconModalButton("BtnBackShip", panel.transform, new Vector2(64f, -298f), new Vector2(288f, 46f),
                new Color(0.24f, 0.20f, 0.14f, 0.96f), IconArchonDockPath,
                ConquestLocalization.T("archon.return", "RETORNAR À NAVE-MÃE", "RETURN TO MOTHERSHIP").ToUpperInvariant(), ReturnToMotherShip);
            CreateIconModalButton("BtnCloseModal", panel.transform, new Vector2(334f, -298f), new Vector2(204f, 46f),
                new Color(0.20f, 0.17f, 0.14f, 0.96f), IconPcClosePath,
                ConquestLocalization.T("modal.close", "FECHAR", "CLOSE").ToUpperInvariant() + " [ESC]", CloseWarCouncilModal);

            _warCouncilRootGo.SetActive(false);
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

        private static Texture2D ResolveArchonAbilityIcon(SquadAbilityDef ab)
        {
            if (ab == null) return null;
            string id = ab.SkillId ?? "";
            Texture2D tex = null;

            // Fallbacks tematicos verificados em disco para os 6 IDs de generais sem PNG homonimo
            string mapped = null;
            string mappedFallback = null;
            switch (id)
            {
                case "mon_inq_eclipse":
                    mapped = "Textures/UI/Skills/leg_gem_eclipse";
                    mappedFallback = "Textures/UI/PlanetaryConquest/Icons/icon_pc_atk_spell";
                    break;
                case "mon_kargos_hammer":
                    mapped = "Textures/UI/Skills/leg_pal_crush";
                    mappedFallback = "Textures/UI/PlanetaryConquest/Icons/icon_pc_cmd_armor_shred";
                    break;
                case "mon_kargos_steel":
                    mapped = "Textures/UI/Skills/suc_adapt_armor";
                    mappedFallback = "Textures/UI/PlanetaryConquest/Icons/icon_pc_cmd_shield";
                    break;
                case "mon_kargos_quake":
                    mapped = "Textures/UI/Skills/leg_mel_gravity_crush";
                    mappedFallback = "Textures/UI/PlanetaryConquest/Icons/icon_pc_cmd_siege_toggle";
                    break;
                case "mon_drg_breath":
                    mapped = "Textures/UI/Skills/leg_rei_solar_breath";
                    mappedFallback = "Textures/UI/PlanetaryConquest/Icons/icon_pc_cmd_suicide_detonate";
                    break;
                case "mon_reaper_collapse":
                    mapped = "Textures/UI/Skills/ora_temporal_collapse";
                    mappedFallback = "Textures/UI/PlanetaryConquest/Icons/icon_pc_cmd_gravity_pull";
                    break;
            }
            if (!string.IsNullOrEmpty(mapped))
                tex = Resources.Load<Texture2D>(mapped) ?? (!string.IsNullOrEmpty(mappedFallback) ? Resources.Load<Texture2D>(mappedFallback) : null);

            if (tex == null && !string.IsNullOrEmpty(id))
                tex = Resources.Load<Texture2D>("Textures/UI/Skills/" + id);
            if (tex == null && !string.IsNullOrEmpty(id))
            {
                try { tex = CombatSkillIconResolver.Resolve(id); } catch { tex = null; }
            }
            if (tex == null)
            {
                switch (ab.Kind)
                {
                    case SquadAbilityKind.Heal: tex = Resources.Load<Texture2D>("Textures/UI/PlanetaryConquest/Icons/icon_pc_cmd_shield"); break;
                    case SquadAbilityKind.Rally: tex = Resources.Load<Texture2D>("Textures/UI/PlanetaryConquest/Icons/icon_pc_rally"); break;
                    case SquadAbilityKind.Stun: tex = Resources.Load<Texture2D>("Textures/UI/PlanetaryConquest/Icons/icon_pc_cmd_silence"); break;
                    case SquadAbilityKind.AreaDamage: tex = Resources.Load<Texture2D>("Textures/UI/PlanetaryConquest/Icons/icon_pc_atk_spell"); break;
                    default: tex = Resources.Load<Texture2D>("Textures/UI/PlanetaryConquest/Icons/icon_pc_star"); break;
                }
            }
            return tex ?? Resources.Load<Texture2D>("Textures/UI/Skills/skill_basic_strike");
        }

        private static string GetDifficultyLabel(SquadAiDifficulty diff)
        {
            switch (diff)
            {
                case SquadAiDifficulty.Easy:
                    return ConquestLocalization.T("archon.diff_easy", "FÁCIL", "EASY").ToUpperInvariant();
                case SquadAiDifficulty.Hard:
                    return ConquestLocalization.T("archon.diff_hard", "DIFÍCIL", "HARD").ToUpperInvariant();
                default:
                    return ConquestLocalization.T("archon.diff_normal", "NORMAL", "NORMAL").ToUpperInvariant();
            }
        }

        private string GetStationDisplayName(ArchonBaseInteractableStation st)
        {
            if (st == null) return "";
            switch (st.Kind)
            {
                case ArchonBaseInteractKind.WarTable:
                    return LocOr7(
                        "archon.station.war_table",
                        "Imperial War Table",
                        "Mesa de Guerra Imperial",
                        "Mesa de Guerra Imperial",
                        "帝国战争沙盘",
                        "Table de guerre impériale",
                        "Imperialer Kriegstisch",
                        "طاولة الحرب الإمبراطورية");
                case ArchonBaseInteractKind.GeneralsAltar:
                    return ConquestLocalization.T("archon.generals_altar", "Altar dos Generais", "Altar of the Generals");
                case ArchonBaseInteractKind.StarshipDock:
                    if (!string.IsNullOrEmpty(st.DisplayNamePt) && st.DisplayNamePt.IndexOf("Orbital", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return LocOr7(
                            "archon.station.orbital_shipyard",
                            "Archon Orbital Shipyard",
                            "Doca Orbital Arconde",
                            "Doca Orbital Arconde",
                            "执政官轨道船坞",
                            "Chantier orbital Archonte",
                            "Archon-Orbitalwerft",
                            "حوض السفن المداري للأركون");
                    }
                    return ConquestLocalization.T("archon.starship_dock", "Doca Estelar Imperial", "Imperial Starship Dock");
                case ArchonBaseInteractKind.DarkExtractor:
                    return ConquestLocalization.T("archon.dark_extractor", "Extrator Sombrio", "Dark Extractor");
                case ArchonBaseInteractKind.CitadelPortal:
                    return ConquestLocalization.T("archon.citadel_portal", "Portal da Cidadela", "Citadel Portal");
                case ArchonBaseInteractKind.GeneralPedestal:
                    if (_generals != null)
                    {
                        for (int i = 0; i < _generals.Count; i++)
                        {
                            var g = _generals[i];
                            if (g != null && string.Equals(g.GeneralId, st.RefId, StringComparison.OrdinalIgnoreCase))
                                return $"{GetGeneralDisplayName(g)} - {GetGeneralTitle(g)}";
                        }
                    }
                    break;
            }
            return LocalizationCatalog.T(st.DisplayNamePt, st.DisplayNameEn);
        }

        private static string GetHabitatName(PlanetaryHabitatDef h)
        {
            if (h == null) return "";
            switch (h.Id)
            {
                case "archon_portao_sul":
                    return LocOr7(
                        "archon.habitat.portao_sul",
                        "Crimson Spine Gate",
                        "Portão da Espinha Carmesim",
                        "Portão da Espinha Carmesim",
                        "猩红脊柱之门",
                        "Porte de l'Épine Pourpre",
                        "Tor des Karmesindorns",
                        "بوابة العمود القرمزي");
                case "archon_patio_guerra":
                    return LocOr7(
                        "archon.habitat.patio_guerra",
                        "War Table Courtyard",
                        "Pátio da Mesa de Guerra",
                        "Pátio da Mesa de Guerra",
                        "战争沙盘庭院",
                        "Cour de la Table de Guerre",
                        "Hof des Kriegstisches",
                        "فناء طاولة الحرب");
                case "archon_conselho_generais":
                    return LocOr7(
                        "archon.habitat.conselho_generais",
                        "Council of the Six Generals",
                        "Conselho dos Seis Generais",
                        "Conselho dos Seis Generais",
                        "六将军议会",
                        "Conseil des Six Généraux",
                        "Rat der Sechs Generäle",
                        "مجلس القادة الستة");
                case "archon_acropole_cidadela":
                    return LocOr7(
                        "archon.habitat.acropole_cidadela",
                        "Cathedral Citadel Acropolis",
                        "Acrópole da Cidadela Catedral",
                        "Acrópole da Cidadela Catedral",
                        "大教堂堡垒卫城",
                        "Acropole de la Citadelle-Cathédrale",
                        "Akropolis der Kathedralzitadelle",
                        "أكروبول القلعة الكاتدرائية");
                case "archon_doca_estelar":
                    return LocOr7(
                        "archon.habitat.doca_estelar",
                        "Imperial Starship Dock",
                        "Doca Estelar Imperial",
                        "Doca Estelar Imperial",
                        "帝国星舰泊位",
                        "Quai spatial impérial",
                        "Imperiales Raumschiffdock",
                        "رصيف السفن الإمبراطوري");
                default:
                    return LocalizationCatalog.T(h.NamePt, h.NameEn);
            }
        }

        private static string GetGeneralTitle(ArchonBaseGeneralSpec gen)
            => GetGeneralTitle(gen, LocalizationCatalog.ActiveLanguage);

        private static string GetGeneralTitle(ArchonBaseGeneralSpec gen, GameLanguage lang)
        {
            if (gen == null) return "";
            string key = $"general.{gen.GeneralId}.title";
            switch (gen.GeneralId)
            {
                case "gen_archon_vorath":
                    return LocOr7(lang, key,
                        "The Crimson Executioner",
                        "O Carrasco Carmesim",
                        "O Carrasco Carmesim",
                        "猩红处刑者",
                        "Le Bourreau Écarlate",
                        "Der Karmesinrote Henker",
                        "الجلاد القرمزي");
                case "gen_archon_nyxara":
                    return LocOr7(lang, key,
                        "Weaver of the Eclipse",
                        "Tecelã do Eclipse",
                        "Tecelã do Eclipse",
                        "蚀影织者",
                        "Tisseuse de l'Éclipse",
                        "Weberin der Finsternis",
                        "ناسجة الكسوف");
                case "gen_archon_kralox":
                    return LocOr7(lang, key,
                        "Titan of the Furnaces",
                        "Titã das Fornalhas",
                        "Titã das Fornalhas",
                        "熔炉泰坦",
                        "Titan des Fournaises",
                        "Titan der Schmelzöfen",
                        "عملاق الأفران");
                case "gen_archon_zephyra":
                    return LocOr7(lang, key,
                        "Phase Reaper",
                        "Ceifadora de Fase",
                        "Ceifadora de Fase",
                        "相位收割者",
                        "Faucheuse de Phase",
                        "Phasenschnitterin",
                        "حاصدة الطور");
                case "gen_archon_morthael":
                    return LocOr7(lang, key,
                        "Prophet of Entropy",
                        "Profeta da Entropia",
                        "Profeta da Entropia",
                        "熵之先知",
                        "Prophète de l'Entropie",
                        "Prophet der Entropie",
                        "نبي الإنتروبيا");
                case "gen_archon_malakor_avatar":
                    return LocOr7(lang, key,
                        "Sovereign of the Shattered Aether",
                        "Soberano do Éter Partido",
                        "Soberano do Éter Partido",
                        "碎裂以太之主",
                        "Souverain de l'Éther Brisé",
                        "Herrscher des Zersplitterten Äthers",
                        "سيد الأثير المحطم");
                default:
                    return LocOr7(lang, key,
                        LocalizationCatalog.TranslateText(gen.TitlePt, GameLanguage.EN),
                        gen.TitlePt,
                        LocalizationCatalog.TranslateText(gen.TitlePt, GameLanguage.PT),
                        LocalizationCatalog.TranslateText(gen.TitlePt, GameLanguage.CH),
                        LocalizationCatalog.TranslateText(gen.TitlePt, GameLanguage.FR),
                        LocalizationCatalog.TranslateText(gen.TitlePt, GameLanguage.AL),
                        LocalizationCatalog.TranslateText(gen.TitlePt, GameLanguage.AR));
            }
        }

        private static string GetGeneralRole(ArchonBaseGeneralSpec gen)
            => GetGeneralRole(gen, LocalizationCatalog.ActiveLanguage);

        private static string GetGeneralRole(ArchonBaseGeneralSpec gen, GameLanguage lang)
        {
            if (gen == null) return "";
            string key = $"general.{gen.GeneralId}.role";
            switch (gen.GeneralId)
            {
                case "gen_archon_vorath":
                    return LocOr7(lang, key,
                        "Tank / Vanguard Executioner",
                        "Tanque / Executor de Vanguarda",
                        "Tanque / Executor de Vanguarda",
                        "坦克 / 先锋处刑者",
                        "Tank / Exécuteur d'avant-garde",
                        "Tank / Vorhut-Henker",
                        "دبابة / منفّذ الطليعة");
                case "gen_archon_nyxara":
                    return LocOr7(lang, key,
                        "Mage / Umbral Controller",
                        "Maga / Controladora Umbral",
                        "Maga / Controladora Umbral",
                        "法师 / 暗影控场者",
                        "Mage / Contrôleuse ombrale",
                        "Magierin / Schattenkontrolleurin",
                        "ساحرة / متحكمة الظل");
                case "gen_archon_kralox":
                    return LocOr7(lang, key,
                        "Siege / Tower Destroyer",
                        "Cerco / Demolidor de Torres",
                        "Cerco / Demolidor de Torres",
                        "攻城 / 拆塔重装",
                        "Siège / Destructeur de tours",
                        "Belagerung / Turmzerstörer",
                        "حصار / مدمّر الأبراج");
                case "gen_archon_zephyra":
                    return LocOr7(lang, key,
                        "Assassin / Hero Hunter",
                        "Assassina / Caçadora de Heróis",
                        "Assassina / Caçadora de Heróis",
                        "刺客 / 英雄猎手",
                        "Assassine / Chasseuse de héros",
                        "Assassinin / Heldenjägerin",
                        "قاتلة مأجورة / صيادة الأبطال");
                case "gen_archon_morthael":
                    return LocOr7(lang, key,
                        "Support / Necro-Healer",
                        "Suporte / Necro-Curandeiro",
                        "Suporte / Necro-Curandeiro",
                        "辅助 / 死灵治疗者",
                        "Soutien / Nécro-soigneur",
                        "Unterstützung / Nekro-Heiler",
                        "دعم / معالج نيكرو");
                case "gen_archon_malakor_avatar":
                    return LocOr7(lang, key,
                        "Supreme Archon Commander",
                        "Comandante Supremo Arconde",
                        "Comandante Supremo Arconde",
                        "执政官最高统帅",
                        "Commandant suprême Archonte",
                        "Oberster Archon-Kommandant",
                        "القائد الأعلى للأركون");
                default:
                    return LocOr7(lang, key,
                        LocalizationCatalog.TranslateText(gen.RolePt, GameLanguage.EN),
                        gen.RolePt,
                        LocalizationCatalog.TranslateText(gen.RolePt, GameLanguage.PT),
                        LocalizationCatalog.TranslateText(gen.RolePt, GameLanguage.CH),
                        LocalizationCatalog.TranslateText(gen.RolePt, GameLanguage.FR),
                        LocalizationCatalog.TranslateText(gen.RolePt, GameLanguage.AL),
                        LocalizationCatalog.TranslateText(gen.RolePt, GameLanguage.AR));
            }
        }

        private static string GetGeneralLore(ArchonBaseGeneralSpec gen)
            => GetGeneralLore(gen, LocalizationCatalog.ActiveLanguage);

        private static string GetGeneralLore(ArchonBaseGeneralSpec gen, GameLanguage lang)
        {
            if (gen == null) return "";
            string key = $"general.{gen.GeneralId}.lore";
            switch (gen.GeneralId)
            {
                case "gen_archon_vorath":
                    return LocOr7(lang, key,
                        "First Marshal of the Archon planetary invasions. Commands the frontline with a crimson plasma blade and obsidian armor.",
                        "Primeiro Marechal das invasões planetárias Arconde. Comanda a linha de frente com lâmina de plasma carmesim e armadura de obsidiana.",
                        "Primeiro Marechal das invasões planetárias Arconde. Comanda a linha da frente com lâmina de plasma carmesim e armadura de obsidiana.",
                        "执政官行星入侵的第一元帅。持猩红等离子巨刃、着黑曜石重甲统领前线。",
                        "Premier Maréchal des invasions planétaires Archontes. Mène la ligne de front avec une lame à plasma écarlate et une armure d'obsidienne.",
                        "Erster Marschall der Archon-Invasionen. Führt die Front mit karmesinroter Plasmaklinge und Obsidianrüstung.",
                        "المشير الأول لغزوات الأركون الكوكبية. يقود خط المواجهة بنصل بلازما قرمزي ودرع من السبج.");
                case "gen_archon_nyxara":
                    return LocOr7(lang, key,
                        "Architect of eclipse anomalies. Traps ANU squads in stasis before detonating violet singularities.",
                        "Arquiteta das anomalias de eclipse. Aprisiona esquadrões ANU em estase antes de detonar singularidades violetas.",
                        "Arquiteta das anomalias de eclipse. Aprisiona esquadrões ANU em estase antes de detonar singularidades violetas.",
                        "蚀影异常的缔造者。先以静滞困住 ANU 小队，再引爆紫罗兰奇点。",
                        "Architecte des anomalies d'éclipse. Piège les escouades ANU en stase avant de faire exploser des singularités violettes.",
                        "Architektin der Finsternis-Anomalien. Sperrt ANU-Trupps in Stase, bevor sie violette Singularitäten zündet.",
                        "مهندسة شذوذات الكسوف. تحبس فرق ANU في سكون قبل تفجير تفردات بنفسجية.");
                case "gen_archon_kralox":
                    return LocOr7(lang, key,
                        "Armored colossus forged inside the boilers of Ferrum-IX. Marches against ANU defensive towers, crushing fortifications.",
                        "Colosso blindado forjado nas caldeiras de Ferrum-IX. Marcha sobre torres defensivas ANU esmagando fortificações.",
                        "Colosso blindado forjado nas caldeiras de Ferrum-IX. Marcha contra as torres defensivas ANU esmagando fortificações.",
                        "于铁炉九号锅炉中锻造的装甲巨像。踏向 ANU 防御塔，碾碎一切工事。",
                        "Colosse blindé forgé dans les chaudières de Ferrum-IX. Marche sur les tours défensives ANU en écrasant les fortifications.",
                        "Gepanzerter Koloss aus den Kesseln von Ferrum-IX. Marschiert gegen ANU-Türme und zermalmt Befestigungen.",
                        "عملاق مدرّع صُنع في مراجل فيروم-9. يزحف نحو أبراج دفاع ANU محطمًا التحصينات.");
                case "gen_archon_zephyra":
                    return LocOr7(lang, key,
                        "Leader of the Rift Wraiths. Strikes behind support lines to eliminate healers and harvesters in seconds.",
                        "Líder dos Espectros da Fenda. Salta sobre linhas de apoio e elimina curandeiros e coletores em segundos.",
                        "Líder dos Espectros da Fenda. Salta sobre as linhas de apoio e elimina curandeiros e coletores em segundos.",
                        "裂隙幽灵的首领。突袭支援后排，数秒内清除治疗者与采集单位。",
                        "Cheffe des Spectres de la Faille. Frappe derrière les lignes de soutien pour éliminer soigneurs et récolteurs en quelques secondes.",
                        "Anführerin der Rissgespenster. Schlägt hinter den Unterstützungslinien zu und schaltet Heiler und Sammler in Sekunden aus.",
                        "قائدة أطياف الصدع. تضرب خلف خطوط الدعم للقضاء على المعالجين والجامعين في ثوانٍ.");
                case "gen_archon_morthael":
                    return LocOr7(lang, key,
                        "Dark oracle of the Archon Cathedral. Regenerates entire corrupted monster waves and drains the life force of ANU heroes.",
                        "Oráculo sombrio da Catedral Arconde. Regenera ondas inteiras de monstros corrompidos e drena a força vital dos heróis ANU.",
                        "Oráculo sombrio da Catedral Arconde. Regenera vagas inteiras de monstros corrompidos e drena a força vital dos heróis ANU.",
                        "执政官大教堂的暗黑神谕者。再生整波腐化魔潮并汲取 ANU 英雄的生命力。",
                        "Oracle sombre de la cathédrale Archonte. Régénère des vagues entières de monstres corrompus et draine la vie des héros ANU.",
                        "Dunkles Orakel der Archon-Kathedrale. Regeneriert ganze Wellen verderbter Monster und entzieht ANU-Helden ihre Lebenskraft.",
                        "عرّاف الظلام في كاتدرائية الأركون. يجدد موجات كاملة من الوحوش الفاسدة ويمتص قوة حياة أبطال ANU.");
                case "gen_archon_malakor_avatar":
                    return LocOr7(lang, key,
                        "Direct war manifestation of Architect Malakor. Commands every legion across Supreme Tier worlds.",
                        "Manifestação bélica direta do Arquiteto Malakor. Comanda todas as legiões nos planetas de Tier Supremo.",
                        "Manifestação bélica direta do Arquiteto Malakor. Comanda todas as legiões nos planetas de Nível Supremo.",
                        "建筑师马拉科的直接战争化身。统率至高阶位星球上的全部军团。",
                        "Manifestation guerrière directe de l'Architecte Malakor. Commande chaque légion sur les mondes de palier suprême.",
                        "Direkte Kriegsmanifestation des Architekten Malakor. Befehligt jede Legion auf Welten des höchsten Ranges.",
                        "التجسّد الحربي المباشر للمهندس مالاكور. يقود جميع الفيالق عبر عوالم الرتبة العليا.");
                default:
                    return LocOr7(lang, key,
                        LocalizationCatalog.TranslateText(gen.LorePt, GameLanguage.EN),
                        gen.LorePt,
                        LocalizationCatalog.TranslateText(gen.LorePt, GameLanguage.PT),
                        LocalizationCatalog.TranslateText(gen.LorePt, GameLanguage.CH),
                        LocalizationCatalog.TranslateText(gen.LorePt, GameLanguage.FR),
                        LocalizationCatalog.TranslateText(gen.LorePt, GameLanguage.AL),
                        LocalizationCatalog.TranslateText(gen.LorePt, GameLanguage.AR));
            }
        }

        private static string GetTargetPlanetName(ArchonBaseGeneralSpec gen)
            => GetTargetPlanetName(gen, LocalizationCatalog.ActiveLanguage);

        private static string GetTargetPlanetName(ArchonBaseGeneralSpec gen, GameLanguage lang)
        {
            if (gen == null) return "";
            string key = $"planet.{gen.TargetPlanetId}.name";
            switch (gen.TargetPlanetId)
            {
                case "planet_terra_verde":
                    return LocOr7(lang, key, "Terra Nova", "Terra Nova", "Terra Nova", "新地球", "Terra Nova", "Terra Nova", "تيرا نوفا");
                case "planet_oceania":
                    return LocOr7(lang, key, "Oceania Prime", "Oceania Prime", "Oceania Prime", "海蓝主星", "Oceania Prime", "Oceania Prime", "أوشيانيا برايم");
                case "planet_ferrum":
                    return LocOr7(lang, key, "Ferrum-IX", "Ferrum-IX", "Ferrum-IX", "铁炉九号", "Ferrum-IX", "Ferrum-IX", "فيروم-9");
                case "planet_cristal":
                    return LocOr7(lang, key, "Aetherion", "Aetherion", "Aetherion", "以太之星", "Aetherion", "Aetherion", "أيثيريون");
                case "planet_vyr":
                    return LocOr7(lang, key, "Vyr Jungle", "Selva de Vyr", "Selva de Vyr", "维尔丛林", "Jungle de Vyr", "Vyr-Dschungel", "أدغال فير");
                case "planet_anu_core":
                    return LocOr7(lang, key, "Heart of ANU", "Coração de ANU", "Coração de ANU", "ANU 之心", "Cœur d'ANU", "Herz von ANU", "قلب ANU");
                default:
                    return LocOr7(lang, key,
                        LocalizationCatalog.TranslateText(gen.TargetPlanetNamePt, GameLanguage.EN),
                        gen.TargetPlanetNamePt,
                        LocalizationCatalog.TranslateText(gen.TargetPlanetNamePt, GameLanguage.PT),
                        LocalizationCatalog.TranslateText(gen.TargetPlanetNamePt, GameLanguage.CH),
                        LocalizationCatalog.TranslateText(gen.TargetPlanetNamePt, GameLanguage.FR),
                        LocalizationCatalog.TranslateText(gen.TargetPlanetNamePt, GameLanguage.AL),
                        LocalizationCatalog.TranslateText(gen.TargetPlanetNamePt, GameLanguage.AR));
            }
        }

        private static string GetAbilityName(SquadAbilityDef ab)
            => GetAbilityName(ab, LocalizationCatalog.ActiveLanguage);

        private static string GetAbilityName(SquadAbilityDef ab, GameLanguage lang)
        {
            if (ab == null) return "";
            string key = $"skill.{ab.SkillId}";
            switch (ab.SkillId)
            {
                case "cav_sang":
                    return LocOr7(lang, key, "Blood Blade", "Lâmina Sanguínea", "Lâmina Sanguínea", "鲜血之刃", "Lame de sang", "Blutklinge", "نصل الدم");
                case "cav_armor_pact":
                    return LocOr7(lang, key, "Obsidian Pact", "Pacto de Obsidiana", "Pacto de Obsidiana", "黑曜石契约", "Pacte d'obsidienne", "Obsidianpakt", "عهد السبج");
                case "cav_rupt":
                    return LocOr7(lang, key, "Void Rupture", "Ruptura do Vazio", "Ruptura do Vazio", "虚空裂变", "Rupture du Néant", "Leerenbruch", "انفجار الفراغ");
                case "gen_cav_colap":
                case "cav_colap":
                    return LocOr7(lang, key, "Gravitational Collapse", "Colapso Gravitacional", "Colapso Gravitacional", "引力坍缩", "Effondrement gravitationnel", "Gravitationskollaps", "الانهيار الجاذبي");
                case "gen_arc_fire":
                case "arc_fire":
                    return LocOr7(lang, key, "Dark Plasma Blast", "Explosão de Plasma Negro", "Explosão de Plasma Negro", "暗黑等离子爆裂", "Explosion de plasma noir", "Dunkelplasma-Explosion", "انفجار البلازما السوداء");
                case "gen_mal_ora_stasis_prison":
                    return LocOr7(lang, key, "Temporal Paradox", "Paradoxo Temporal", "Paradoxo Temporal", "时间悖论", "Paradoxe temporel", "Zeitparadoxon", "المفارقة الزمنية");
                case "gen_ora_stasis_prison":
                case "ora_stasis_prison":
                    if (!string.IsNullOrEmpty(ab.NamePt) &&
                        (ab.NamePt.IndexOf("Paradoxo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         ab.NamePt.IndexOf("Temporal", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        return LocOr7(lang, "skill.gen_mal_ora_stasis_prison",
                            "Temporal Paradox", "Paradoxo Temporal", "Paradoxo Temporal", "时间悖论", "Paradoxe temporel", "Zeitparadoxon", "المفارقة الزمنية");
                    }
                    return LocOr7(lang, key, "Stasis Prison", "Prisão de Estase", "Prisão de Estase", "静滞牢笼", "Prison de stase", "Stasegefängnis", "سجن السكون");
                case "cav_onda":
                    return LocOr7(lang, key, "Dark Matter Wave", "Onda de Matéria Escura", "Onda de Matéria Escura", "暗物质波", "Onde de matière noire", "Dunkle-Materie-Welle", "موجة المادة المظلمة");
                case "mon_inq_eclipse":
                    return LocOr7(lang, key, "Nullifying Eclipse", "Eclipse Anulador", "Eclipse Anulador", "湮灭之蚀", "Éclipse annulatrice", "Auslöschende Finsternis", "كسوف الإبطال");
                case "mon_kargos_hammer":
                    return LocOr7(lang, key, "Foundry Hammer", "Martelada de Fundição", "Martelada de Fundição", "铸造重锤", "Marteau de fonderie", "Gießereihammer", "مطرقة المسبك");
                case "mon_kargos_steel":
                    return LocOr7(lang, key, "Archon Steel Plating", "Blindagem de Aço Arconde", "Blindagem de Aço Arconde", "执政官钢甲", "Blindage d'acier Archonte", "Archon-Stahlpanzerung", "درع فولاذ الأركون");
                case "mon_kargos_quake":
                    return LocOr7(lang, key, "Furnace Quake", "Terremoto da Fornalha", "Terremoto da Fornalha", "熔炉震击", "Séisme de la fournaise", "Schmelzofenbeben", "زلزال الفرن");
                case "gen_mon_drg_breath":
                case "mon_drg_breath":
                    return LocOr7(lang, key, "Thermobaric Cataclysm", "Cataclismo Termobárico", "Cataclismo Termobárico", "温压灾变", "Cataclysme thermobarique", "Thermobarisches Desaster", "كارثة حرارية ضغطية");
                case "gen_esp_venom_blade":
                case "esp_venom_blade":
                    return LocOr7(lang, key, "Neurotoxic Blade", "Lâmina Neurotóxica", "Lâmina Neurotóxica", "神经毒素之刃", "Lame neurotoxique", "Neurotoxische Klinge", "نصل السم العصبي");
                case "gen_saq_phantom_heist":
                case "saq_phantom_heist":
                    return LocOr7(lang, key, "Rift Step", "Passo da Fenda", "Passo da Fenda", "裂隙步", "Pas de la faille", "Rissschritt", "خطوة الصدع");
                case "gen_esp_phase_barrage":
                case "esp_phase_barrage":
                    return LocOr7(lang, key, "Blade Tempest", "Tempestade de Lâminas", "Tempestade de Lâminas", "利刃风暴", "Tempête de lames", "Klingensturm", "عاصفة النصال");
                case "mon_reaper_collapse":
                    return LocOr7(lang, key, "Hourglass Collapse", "Colapso da Ampulheta", "Colapso da Ampulheta", "沙漏坍塌", "Effondrement du sablier", "Sanduhr-Kollaps", "انهيار الساعة الرملية");
                case "gen_psi_drain":
                case "psi_drain":
                    return LocOr7(lang, key, "Entropic Faith Siphon", "Sifão de Fé Entrópico", "Sifão de Fé Entrópico", "熵能信仰虹吸", "Siphon de foi entropique", "Entropischer Glaubenssog", "شفط الإيمان الإنتروبي");
                case "gen_tec_siphon_dance":
                case "tec_siphon_dance":
                    return LocOr7(lang, key, "Profane Restoration", "Restauração Profana", "Restauração Profana", "渎神复苏", "Restauration profane", "Unheilige Wiederherstellung", "الاستعادة الدنسة");
                case "gen_emi_inspire":
                case "emi_inspire":
                    return LocOr7(lang, key, "Legion Chant", "Cântico da Legião", "Cântico da Legião", "军团圣歌", "Chant de la légion", "Legionsgesang", "نشيد الفيلق");
                case "vaz_colapso_apocalipse":
                    return LocOr7(lang, key, "Abyssal Sentence", "Sentença do Abismo", "Sentença do Abismo", "深渊裁决", "Sentence abyssale", "Abgrundurteil", "حكم الهاوية");
                case "gen_cav_abis":
                case "cav_abis":
                    return LocOr7(lang, key, "Shattered Aether Slash", "Corte do Éter Partido", "Corte do Éter Partido", "碎裂以太斩", "Entaille d'éther brisé", "Zersplitterter Ätherschnitt", "ضربة الأثير المحطم");
                case "vaz_chuva_meteoros":
                    return LocOr7(lang, key, "Dark Meteor Rain", "Chuva de Meteoros Sombrios", "Chuva de Meteoros Sombrios", "暗影流星雨", "Pluie de météores sombres", "Dunkler Meteorregen", "مطر النيازك المظلمة");
                case "vaz_buraco_negro":
                    return LocOr7(lang, key, "Singularity: Black Hole", "Singularidade: Buraco Negro", "Singularidade: Buraco Negro", "奇点：黑洞", "Singularité : Trou noir", "Singularität: Schwarzes Loch", "تفرد: الثقب الأسود");
                default:
                    return LocOr7(lang, key,
                        LocalizationCatalog.TranslateText(ab.NamePt, GameLanguage.EN),
                        ab.NamePt,
                        LocalizationCatalog.TranslateText(ab.NamePt, GameLanguage.PT),
                        LocalizationCatalog.TranslateText(ab.NamePt, GameLanguage.CH),
                        LocalizationCatalog.TranslateText(ab.NamePt, GameLanguage.FR),
                        LocalizationCatalog.TranslateText(ab.NamePt, GameLanguage.AL),
                        LocalizationCatalog.TranslateText(ab.NamePt, GameLanguage.AR));
            }
        }

        private Text CreateHudActionButton(string name, Transform parent, Vector2 topLeftPos, Vector2 size, string iconPath, string label, Color bgCol, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bgCol;
            ApplySlicedFrameOverlay(go.transform, FrameCardSlotFallbackPath, 40f, 0f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            CreatePngIcon(name + "_Icon", go.transform, iconPath, new Vector2(-size.x * 0.5f + 24f, 0f), new Vector2(26f, 26f));
            var txt = CreateUiText(name + "_Lbl", go.transform, _hudFont, 13, TextAnchor.MiddleCenter,
                Color.white, new Vector2(14f, 0f), new Vector2(size.x - 48f, size.y - 6f));
            txt.fontStyle = FontStyle.Bold;
            txt.text = label;
            return txt;
        }

        private static void AddModalBackdropCloseButton(Transform modalRoot, Action onClose)
        {
            var go = new GameObject("BackdropCloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(modalRoot, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;
            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClose?.Invoke());
        }

        private static void AddObsidianCrimsonBorderAccent(Transform panelTransform)
        {
            // Double hairline accent: outer crimson border + inner warm gold trim (non-raycast).
            AddBorderFrame(panelTransform, "CrimsonBorderAccent", 0f, 2f, new Color(0.66f, 0.14f, 0.22f, 0.92f));
            AddBorderFrame(panelTransform, "GoldTrimAccent", 4f, 1f, new Color(0.85f, 0.69f, 0.39f, 0.52f));
        }

        private static void AddBorderFrame(Transform parent, string name, float inset, float thickness, Color color)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);

            void Edge(string edgeName, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
            {
                var e = new GameObject(edgeName, typeof(RectTransform), typeof(Image));
                e.transform.SetParent(root.transform, false);
                var ert = e.GetComponent<RectTransform>();
                ert.anchorMin = aMin;
                ert.anchorMax = aMax;
                ert.offsetMin = oMin;
                ert.offsetMax = oMax;
                var img = e.GetComponent<Image>();
                img.color = color;
                img.raycastTarget = false;
            }

            Edge("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero);
            Edge("Bottom", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness));
            Edge("Left", Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, thickness), new Vector2(thickness, -thickness));
            Edge("Right", new Vector2(1f, 0f), Vector2.one, new Vector2(-thickness, thickness), new Vector2(0f, -thickness));
        }

        private Text CreateIconModalButton(string name, Transform parent, Vector2 pos, Vector2 size, Color bgCol, string iconPath, string label, Action onClick, int fontSize = 13)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bgCol;
            ApplySlicedFrameOverlay(go.transform, FrameCardSlotFallbackPath, 38f, 0f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());

            bool hasLabel = !string.IsNullOrEmpty(label);
            if (!string.IsNullOrEmpty(iconPath))
            {
                float ix = hasLabel ? -size.x * 0.5f + 22f : 0f;
                float isz = hasLabel ? 20f : Mathf.Min(24f, size.y - 12f);
                CreatePngIcon(name + "_Icon", go.transform, iconPath, new Vector2(ix, 0f), new Vector2(isz, isz));
            }
            if (hasLabel)
            {
                float offsetX = !string.IsNullOrEmpty(iconPath) ? 13f : 0f;
                float labelW = !string.IsNullOrEmpty(iconPath) ? Mathf.Max(20f, size.x - 48f) : Mathf.Max(20f, size.x - 16f);
                var txt = CreateUiText(name + "_Lbl", go.transform, _hudFont, fontSize, TextAnchor.MiddleCenter,
                    Color.white, new Vector2(offsetX, 0f), new Vector2(labelW, size.y - 6f));
                txt.fontStyle = FontStyle.Bold;
                txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                txt.resizeTextForBestFit = true;
                txt.resizeTextMinSize = Mathf.Min(9, fontSize);
                txt.resizeTextMaxSize = fontSize;
                txt.text = label;
                return txt;
            }
            return null;
        }

        private void CreatePngIcon(string name, Transform parent, string resourcePath, Vector2 pos, Vector2 size)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = GetOrCreateSprite(tex);
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private void CloseModal()
        {
            if (_dedicatedModalRootGo != null)
            {
                DestroySafe(_dedicatedModalRootGo);
                _dedicatedModalRootGo = null;
            }
            _modalOpen = false;
            _activeDedicatedModal = ActiveDedicatedModalKind.None;
            _activeDossierGeneral = null;
            SyncModalInputAndCursor();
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

        private static Light AddPointLight(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static bool TryComputeCombinedBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                var b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f) continue;
                if (!has) { bounds = b; has = true; }
                else bounds.Encapsulate(b);
            }
            return has;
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

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
