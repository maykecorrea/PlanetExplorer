using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.UI.PlanetaryConquest;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Orquestrador da partida RTS / Conquista Planetária: monta o campo (terreno texturizado, luz, pós, decoração),
    /// sincroniza Base ANU vs Base Arconde + ondas LoL + naves aéreas + coletores Warcraft e abre o Modal AAA de Upgrades/Tropas.
    /// </summary>
    public sealed partial class SquadBattleController : MonoBehaviour
    {
        public const int WorldLayer = 29;

        public static SquadBattleController Active { get; private set; }
        public SquadBattleSession Session { get; private set; }
        public float SimTimeScale { get; private set; } = 1f;
        public bool IsUserPaused { get; private set; }
        public bool IsBuildMenuOpen => _buildMenu;
        public bool IsPlacementOrTargetModeActive => _mode != Mode.None;
        public bool IsMatchPaused => (_simOverride != null && _simOverride.Paused) || (Session != null && Session.Paused) || IsUserPaused;

        private SquadBattleSim _simOverride;
        private SquadMapLayout _mapOverride;
        private SquadAiDirector _aiOverride;
        private SquadSelection _selectionOverride;
        private List<int> _heroIdsOverride;
        private readonly List<SquadEvent> _frameEventsOverride = new List<SquadEvent>();
        private float _simAccumulator;
        private bool _isSiegeDefense;

        // Saved launch parameters for RequestRematch()
        private bool _launchWasConquest;
        private PlanetNode _launchPlanet;
        private string _launchPlanetId;
        private string _launchPlanetName;
        private int _launchPlanetTier = 1;
        private List<string> _launchPartyIds;
        private string _launchProtagonistName;
        private SquadAiDifficulty _launchDifficulty = SquadAiDifficulty.Normal;
        private int _launchInitialBonusSupply;
        private bool _launchIsSiegeDefense;

        private const string PrefEdgePanKey = "pd_rts_edge_pan";
        private const string PrefCamSpeedKey = "pd_rts_cam_speed";
        private const string PrefConfineCursorKey = "pd_rts_confine_cursor";

        private SquadRtsAudioRouter _audio;
        private bool _audioMuted;
        private readonly Dictionary<int, float> _knownShieldHp = new Dictionary<int, float>();
        private bool _edgePanEnabled = true;
        private float _camSpeedMultiplier = 1f;
        private bool _confineCursorWhenFocused;
        private bool _gridOverlayEnabled = true;

        private static readonly Dictionary<RtsCursorContext, Texture2D> _cursorTexCache = new Dictionary<RtsCursorContext, Texture2D>();
        private static readonly HashSet<RtsCursorContext> _cursorTexAttempted = new HashSet<RtsCursorContext>();
        private int _hoveredEntityId;
        private bool _hasActiveCursorOverride;
        private RtsCursorContext _lastCursorContext = (RtsCursorContext)(-1);
        private GameObject _hoverRingGo;
        private MeshRenderer _hoverRingRenderer;
        private Material _hoverRingMat;
        private MaterialPropertyBlock _hoverRingMpb;
        private readonly Vector2[] _minimapFrustumCorners = new Vector2[4];

        private static GameObject _cachedBoltPrefab;
        private static bool _boltPrefabLoaded;
        private static GameObject _cachedPillarPrefab;
        private static bool _pillarPrefabLoaded;
        private static GameObject _cachedMarkerPrefab;
        private static bool _markerPrefabLoaded;
        private float _currentFxDt;
        private float _fxAnimTime;

        private const int MaxFloatingPopups = 24;
        private struct FloatingPopup
        {
            public GameObject Go;
            public Transform Tr;
            public TextMesh Text;
            public TextMesh ShadowText;
            public Vector3 WorldPos;
            public Color BaseColor;
            public float Age;
            public float Life;
            public float RiseSpeed;
            public float BaseCharSize;
            public bool Active;
        }
        private struct PendingImpactPopup
        {
            public int ProjectileId;
            public int TargetId;
            public Vector3 FallbackPos;
            public string Text;
            public Color Color;
            public float CharSize;
            public float Timer;
            public bool Heavy;
            public bool PlayHitSfx;
        }
        private Transform _floatingRoot;
        private readonly FloatingPopup[] _floatingPopups = new FloatingPopup[MaxFloatingPopups];
        private readonly List<PendingImpactPopup> _pendingImpactPopups = new List<PendingImpactPopup>(32);
        private int _nextProjectileId;
        private int _lastRangedSourceId;
        private int _lastRangedTargetId;
        private int _lastRangedProjId;
        private int _lastRangedProjFrame = -1;
        private float _lastRangedFlight;
        private Vector3 _lastRangedTargetPos;
        private int _floatingCursor;
        private bool _floatingInitialized;
        private static readonly string[] PosIntStrings = BuildIntStrings(true, 256);
        private static readonly string[] NegIntStrings = BuildIntStrings(false, 256);

        private static string[] BuildIntStrings(bool positive, int max)
        {
            var arr = new string[max + 1];
            string prefix = positive ? "+" : "-";
            for (int i = 0; i <= max; i++) arr[i] = prefix + i.ToString();
            return arr;
        }

        private static string FormatSignedInt(int val, bool positive)
        {
            if (val < 0) val = -val;
            if (val <= 256) return positive ? PosIntStrings[val] : NegIntStrings[val];
            return (positive ? "+" : "-") + val.ToString();
        }

        private SquadBattleSim Sim => _simOverride != null ? _simOverride : (Session != null ? Session.Sim : null);
        private SquadMapLayout ActiveMap => _mapOverride != null ? _mapOverride : (Session != null ? Session.Map : null);
        private SquadSelection ActiveSelection => _selectionOverride != null ? _selectionOverride : (Session != null ? Session.Selection : null);
        private List<int> ActiveHeroIds => _heroIdsOverride != null ? _heroIdsOverride : (Session != null ? Session.HeroIds : null);
        private List<SquadEvent> ActiveFrameEvents => _simOverride != null ? _frameEventsOverride : Session.FrameEvents;
        private SquadFaction Human => Sim != null ? Sim.HumanFaction : SquadFaction.Expedition;

        private const string TnRtsLaneTilePath = "Models/TerraNova/tn_rts_lane_tile";
        private const string TnRtsCliffRidgePath = "Models/TerraNova/tn_rts_cliff_ridge";
        private const string TnRtsBoulderClusterPath = "Models/TerraNova/tn_rts_boulder_cluster";
        private const string TnRtsCommandMarkerPath = "Models/TerraNova/tn_rts_command_marker";
        private const string TnRtsEnergyBoltPath = "Models/TerraNova/tn_rts_energy_bolt";
        private const string TnRtsAscensionPillarPath = "Models/TerraNova/tn_rts_ascension_pillar";
        private const string CqCosmicDragonAltarPath = "Models/EnvironmentKit/Phase11_SharedArenas/cq_cosmic_dragon_altar";
        private const string CqLaneCheckpointArchPath = "Models/EnvironmentKit/Phase11_SharedArenas/cq_lane_checkpoint_arch";
        private const string CqTripleResourceNodePath = "Models/EnvironmentKit/Phase11_SharedArenas/cq_triple_resource_node";
        private const float MinRuinDecorRadius = 2.2f;
        private const int MaxConcurrentHazardTelegraphs = 16;

        private struct RenderSettingsSnapshot
        {
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogDensity;
            public float FogStartDistance;
            public float FogEndDistance;
            public UnityEngine.Rendering.AmbientMode AmbientMode;
            public Color AmbientLight;
            public Color AmbientSkyColor;
            public Color AmbientEquatorColor;
            public Color AmbientGroundColor;
            public float AmbientIntensity;
            public Light Sun;
            public float ReflectionIntensity;
            public Material Skybox;
        }

        private struct HazardTelegraphVisual
        {
            public GameObject Go;
            public MeshRenderer Renderer;
        }

        private sealed class RelayVisual
        {
            public int RelayId;
            public GameObject Root;
            public MeshRenderer[] PillarRenderers;
            public int[][] GlowSlotIndices;
            public MeshRenderer RingRenderer;
            public MeshRenderer ProgressRenderer;
            public Transform ProgressTransform;
            public Light BeaconLight;
            public Material PillarMat;
            public Material RingMat;
            public Material ProgressMat;
            public bool PreserveMaterials;
            public MaterialPropertyBlock RelayMpb;
        }

        private SquadRtsCamera _cam;
        private SquadHud _hud;
        private TerraNovaRtsHudOverlay _terraNovaHud;
        private PlanetaryConquestBaseUpgradeModalView _conquestModal;
        private bool _conquestModalWasOpen;
        private SquadFogAndMinimap _fog;
        private Transform _world, _unitsRoot, _fxRoot, _decorRoot;
        private Texture2D _groundTex;
        private Texture2D _groundNormalTex;
        private bool _ownsGroundTex;
        private bool _ownsGroundNormalTex;
        private bool _lastAudioPaused;
        private Material _groundMat;
        private Material _ambientParticleMat;
        private Material _ownedSkyboxMat;
        private Material _prevSkyboxMat;
        private bool _hadPrevSkybox;
        private bool _hasBiomeSkybox;
        private RenderSettingsSnapshot _renderSettingsSnapshot;
        private bool _hasRenderSettingsSnapshot;
        private Color _biomeClearColor = new Color(0.05f, 0.08f, 0.12f, 1f);
        private bool _anuPerimeterPropsSpawned;
        private bool _archonPerimeterPropsSpawned;
        private TerraNovaRtsTutorialState _subscribedTutorial;
        private int _localLightCount;
        private const int MaxPooledDecorPointLights = 10;
        private Transform _lightPoolRoot;
        private readonly List<Light> _activePointLights = new List<Light>();
        private readonly Stack<Light> _pooledPointLights = new Stack<Light>();
        private readonly List<(string Kind, Vector2 Pos)> _placedDecor = new List<(string, Vector2)>();
        private readonly Dictionary<int, SquadEntityView> _views = new Dictionary<int, SquadEntityView>();
        private readonly List<SquadEntityView> _dying = new List<SquadEntityView>();
        private readonly List<(GameObject go, int tx, int tz)> _decor = new List<(GameObject, int, int)>();
        private readonly List<FxItem> _fx = new List<FxItem>();
        private readonly Stack<GameObject> _boltPool = new Stack<GameObject>();
        private readonly Stack<GameObject> _burstPool = new Stack<GameObject>();
        private readonly Stack<GameObject> _ringPool = new Stack<GameObject>();
        private Material _sharedBoltMat;
        private Material _sharedBurstMat;
        private Material _sharedRingMat;
        private readonly List<RelayVisual> _relayVisuals = new List<RelayVisual>();
        private static readonly Dictionary<string, Texture2D> _portraitCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly List<SquadHeroCardData> _heroCardsScratch = new List<SquadHeroCardData>(5);
        private readonly List<int> _selIdsScratch = new List<int>(32);
        private readonly List<(int, string, float, bool)> _selMultiScratch = new List<(int, string, float, bool)>(32);
        private readonly List<SquadEntity> _selEntsScratch = new List<SquadEntity>(32);
        private readonly List<(string, float)> _selQueueScratch = new List<(string, float)>(8);
        private List<SquadGlobalQueueItem> _cachedGlobalQueue;
        private int _cachedArmyCount;
        private int _peakSupplyUsed;
        private int _structuresBuilt;
        private sealed class SettingsSliderRowRefs
        {
            public UnityEngine.UI.Slider Slider;
            public UnityEngine.UI.Text LabelText;
            public UnityEngine.UI.Text ValueText;
            public Func<string> LabelProvider;
        }
        private GameObject _settingsSliderPanel;
        private Transform _settingsSliderParent;
        private SettingsSliderRowRefs _musicSliderRow;
        private SettingsSliderRowRefs _ambientSliderRow;
        private SettingsSliderRowRefs _sfxSliderRow;
        private UnityEngine.UI.Slider _musicSlider;
        private UnityEngine.UI.Slider _ambientSlider;
        private UnityEngine.UI.Slider _sfxSlider;
        private GameLanguage _lastSettingsSliderLang = (GameLanguage)(-1);
        private readonly List<HazardTelegraphVisual> _hazardTelegraphs = new List<HazardTelegraphVisual>();
        private Material _hazardTelegraphMat;
        private MaterialPropertyBlock _fxMpb;
        private float _panelTimer, _fogTimer, _miniTimer, _decorTimer;
        private bool _ended;
        private bool _rematchPending;
        private SquadOutcomeScreenViewModel _lastOutcomeVm;
        private int _lastSelectionVersion = -1;
        private Vector3? _lastAlertPos;
        private GameObject _rallyMarker;

        private bool AnyModalOpen => (_hud != null && _hud.ModalOpen) || (_conquestModal != null && _conquestModal.IsOpen);

        private sealed class FxItem
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public float T, Life;
            public Action<FxItem, float> Tick;
            public Action OnExpire;
            public Vector3 A, B;
            public Color Color;
            public float Size;
            public FxPoolKind PoolKind;
            public bool HeavyImpact;
            public bool SpawnImpactOnExpire;
            public string ImpactTexKey;
            public int ProjectileId;
            public bool UseUnscaledTime;
        }

        public void Init(IList<string> partyIds, string protagonistName, SquadAiDifficulty difficulty)
        {
            _launchWasConquest = false;
            _launchPlanet = null;
            _launchPlanetId = null;
            _launchPlanetName = null;
            _launchPlanetTier = 1;
            _launchPartyIds = partyIds != null ? new List<string>(partyIds) : null;
            _launchProtagonistName = protagonistName;
            _launchDifficulty = difficulty;
            _launchInitialBonusSupply = 0;
            _launchIsSiegeDefense = false;
            _rematchPending = false;

            CleanupCurrentMatch();
            var session = new SquadBattleSession(partyIds, protagonistName, difficulty);
            _simOverride = null;
            _mapOverride = null;
            _aiOverride = null;
            _selectionOverride = null;
            _heroIdsOverride = null;
            _isSiegeDefense = false;
            InitWithActiveState(session, ConquestLocalization.T(
                "ctrl.intro_skirmish",
                "Fenda de Aurora - destrua todas as construções do Império Arconde!",
                "Aurora Rift - destroy all Archon Empire structures!"));
        }

        public void InitPlanetaryConquest(string planetId, string planetName, int planetTier, IList<string> partyIds, string protagonistName, SquadAiDifficulty difficulty)
        {
            InitPlanetaryConquestForPlanet(null, planetId, planetName, planetTier, partyIds, protagonistName, difficulty, 0, false);
        }

        public void InitPlanetaryConquestForPlanet(
            PlanetNode planet,
            string planetId,
            string planetName,
            int planetTier,
            IList<string> partyIds,
            string protagonistName,
            SquadAiDifficulty difficulty,
            int initialBonusSupply,
            bool isSiegeDefense)
        {
            _launchWasConquest = true;
            _launchPlanet = planet;
            _launchPlanetId = planetId;
            _launchPlanetName = planetName;
            _launchPlanetTier = planetTier;
            _launchPartyIds = partyIds != null ? new List<string>(partyIds) : null;
            _launchProtagonistName = protagonistName;
            _launchDifficulty = difficulty;
            _launchInitialBonusSupply = initialBonusSupply;
            _launchIsSiegeDefense = isSiegeDefense;
            _rematchPending = false;

            CleanupCurrentMatch();

            SquadPlanetTheaterSpec theater = planet != null
                ? SquadPlanetTheaterCatalog.GetForPlanet(planet)
                : SquadPlanetTheaterCatalog.GetForPlanetId(
                    planetId,
                    dangerLevel: Mathf.Max(1, planetTier),
                    displayName: planetName);
            var map = SquadMapCatalog.LayoutForTheater(theater);
            string seedKey = planet != null ? planet.PlanetId : (planetId ?? planetName ?? string.Empty);
            int dynamicSeed = unchecked(System.Environment.TickCount ^ (seedKey.GetHashCode() * 397) ^ Guid.NewGuid().GetHashCode()) & 0x7FFFFFFF;
            if (dynamicSeed == 0) dynamicSeed = 1337;
            var sim = new SquadBattleSim(map.WidthTiles, map.HeightTiles, dynamicSeed);
            sim.InitialBonusSupplyExpedition = Math.Max(0, initialBonusSupply);

            var activeSession = SquadBattleLauncher.ActiveSession;
            string leaderModelPathOverride = !string.IsNullOrEmpty(GameSettingsManager.ActiveCharacterProfileOverrideId)
                ? GameSettingsManager.GetHeroModelResourcePath()
                : (activeSession?.Avatar != null && activeSession.Avatar.IsConfigured
                    ? activeSession.Avatar.BodyModelResourcePath
                    : null);
            var heroes = new List<SquadHeroDef>();
            var ids = partyIds != null && partyIds.Count > 0 ? partyIds : (IList<string>)SquadHeroFactory.DefaultPartyIds;
            foreach (var id in ids)
            {
                if (heroes.Count >= 5) break;
                var liveUnit = FindLivePartyUnit(activeSession, id);
                Func<string, int, List<ClassSkillBarSlotData>> skillProvider = liveUnit != null
                    ? (Func<string, int, List<ClassSkillBarSlotData>>)((classId, maxLevel) =>
                        ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(
                            liveUnit,
                            overrideClassId: string.IsNullOrWhiteSpace(liveUnit.ArcanaClassId)
                                ? (string.IsNullOrWhiteSpace(classId) ? null : classId)
                                : liveUnit.ArcanaClassId,
                            cooldownRemainingProvider: null,
                            levelOverride: Math.Max(1, Math.Max(liveUnit.Level, maxLevel))))
                    : null;
                var h = SquadHeroFactory.BuildFromParty(id, SquadFaction.Expedition, protagonistName, skillProvider, leaderModelPathOverride);
                if (h != null) heroes.Add(h);
            }

            bool startWithoutPlayerMain = SquadBattleLauncher.PendingStartWithoutPlayerMain;
            List<int> heroIds = planet != null
                ? SquadMapCatalog.BuildForPlanet(sim, planet, heroes, startWithoutPlayerMain: startWithoutPlayerMain)
                : SquadMapCatalog.BuildForPlanet(sim, theater, heroes, startWithoutPlayerMain: startWithoutPlayerMain);

            sim.InitialBonusSupplyExpedition = Math.Max(0, initialBonusSupply);
            sim.RecomputeSupply();
            sim.Events.Clear();
            sim.TacticalEvents.Clear();

            Session = null;
            _simOverride = sim;
            _mapOverride = map;
            _aiOverride = new SquadAiDirector(sim, SquadFaction.Void, difficulty);
            _selectionOverride = new SquadSelection(SquadFaction.Expedition);
            _heroIdsOverride = heroIds;
            _simAccumulator = 0f;
            _isSiegeDefense = isSiegeDefense;

            string pName = planet != null && !string.IsNullOrWhiteSpace(planet.Name)
                ? planet.Name
                : (string.IsNullOrWhiteSpace(planetName) ? theater.PlanetNamePt : planetName);
            if (string.IsNullOrWhiteSpace(pName)) pName = ConquestLocalization.T("ctrl.default_planet", "Planeta Hostil", "Hostile Planet");

            string intro = isSiegeDefense
                ? ConquestLocalization.Format("ctrl.intro_siege",
                    "DEFESA DE {0} - expulse o cerco Arconde para restaurar 100% dos tributos!",
                    "DEFENSE OF {0} - repel the Archon siege to restore 100% tributes!",
                    pName.ToUpperInvariant())
                : ConquestLocalization.Format("ctrl.intro_conquest",
                    "CONQUISTA DE {0} - destrua a Cidadela Arconde (NE) para liberar o MODO BASE!",
                    "CONQUEST OF {0} - destroy the Archon Citadel (NE) to unlock BASE MODE!",
                    pName.ToUpperInvariant());

            InitWithActiveState(null, intro);
        }

        public void RequestRematch()
        {
            if (_rematchPending) return;
            _rematchPending = true;
            try
            {
                _audio?.PlayUiClick();
                if (_launchWasConquest)
                {
                    if (!SquadBattleLauncher.BeginRematchSession(_launchPlanetId, _launchIsSiegeDefense))
                    {
                        _rematchPending = false;
                        _audio?.PlayError();
                        _hud?.UnlockEndScreenActions();
                        _hud?.PushAlert(
                            T7("err.rematch_failed",
                                "Could not start rematch. Please try again.",
                                "Não foi possível iniciar a revanche. Tente novamente.",
                                "Não foi possível iniciar a desforra. Tente novamente.",
                                "无法开始重赛，请重试。",
                                "Impossible de lancer la revanche. Veuillez réessayer.",
                                "Rückkampf konnte nicht gestartet werden. Bitte erneut versuchen.",
                                "تعذر بدء إعادة المباراة. يرجى المحاولة مجدداً."),
                            new Color(1f, 0.42f, 0.42f));
                        return;
                    }
                    _hud?.HideEndScreen();
                    if (_hud != null && _hud.ModalOpen) _hud.HideModal();
                    if (_conquestModal != null && _conquestModal.IsOpen) _conquestModal.Close();
                    InitPlanetaryConquestForPlanet(
                        _launchPlanet,
                        _launchPlanetId,
                        _launchPlanetName,
                        _launchPlanetTier,
                        _launchPartyIds,
                        _launchProtagonistName,
                        _launchDifficulty,
                        _launchInitialBonusSupply,
                        _launchIsSiegeDefense);
                }
                else
                {
                    if (!SquadBattleLauncher.BeginRematchSession())
                    {
                        _rematchPending = false;
                        _audio?.PlayError();
                        _hud?.UnlockEndScreenActions();
                        _hud?.PushAlert(
                            T7("err.rematch_failed",
                                "Could not start rematch. Please try again.",
                                "Não foi possível iniciar a revanche. Tente novamente.",
                                "Não foi possível iniciar a desforra. Tente novamente.",
                                "无法开始重赛，请重试。",
                                "Impossible de lancer la revanche. Veuillez réessayer.",
                                "Rückkampf konnte nicht gestartet werden. Bitte erneut versuchen.",
                                "تعذر بدء إعادة المباراة. يرجى المحاولة مجدداً."),
                            new Color(1f, 0.42f, 0.42f));
                        return;
                    }
                    _hud?.HideEndScreen();
                    if (_hud != null && _hud.ModalOpen) _hud.HideModal();
                    if (_conquestModal != null && _conquestModal.IsOpen) _conquestModal.Close();
                    Init(_launchPartyIds, _launchProtagonistName, _launchDifficulty);
                }
            }
            catch
            {
                _rematchPending = false;
                if (_hud != null && _lastOutcomeVm != null)
                    _hud.ShowConquestOutcomeScreen(_lastOutcomeVm);
                throw;
            }
        }

        private static CombatUnitState FindLivePartyUnit(GameSession session, string memberId)
        {
            if (session?.PlayerSquad == null || string.IsNullOrWhiteSpace(memberId)) return null;
            for (int i = 0; i < session.PlayerSquad.Count; i++)
            {
                var u = session.PlayerSquad[i];
                if (u != null && string.Equals(u.UnitId, memberId, StringComparison.OrdinalIgnoreCase))
                    return u;
            }
            return null;
        }

        private void InitWithActiveState(SquadBattleSession session, string introAlert)
        {
            Active = this;
            Session = session;
            _ended = false;
            _lastOutcomeVm = null;
            _mode = Mode.None;
            _placeId = null;
            _buildMenu = false;
            _subgroup = 0;
            _lastSelectionVersion = -1;
            _knownShieldHp.Clear();
            _lastAlertPos = null;
            _panelTimer = 0f;
            _fogTimer = 0f;
            _miniTimer = 0f;
            _decorTimer = 0f;
            _fxAnimTime = 0f;
            _fxMpb = new MaterialPropertyBlock();

            _audio = SquadRtsAudioRouter.EnsureOn(gameObject);
            if (_audio != null)
            {
                _audio.Muted = _audioMuted;
                _audio.StartBattleAmbience(Sim.ActiveTheater, isArchonBase: false);
            }

            LoadPersistedRtsSettings();
            BuildWorld();
            EnsureFloatingPopupPool();
            foreach (var e in Sim.Entities) EnsureView(e);
            var start = ActiveMap.ExpeditionStart;
            _cam = SquadRtsCamera.Create(transform, new Vector3(start.X + 8f, 0f, start.Z + 8f), ActiveMap.WorldSize);
            _cam.Cam.cullingMask = 1 << WorldLayer;
            _cam.SetClearColor(_biomeClearColor);
            _cam.SetSkyboxMode(_hasBiomeSkybox);
            _cam.EdgePanEnabled = _edgePanEnabled;
            _cam.PanSpeedMultiplier = _camSpeedMultiplier;
            _cam.ConfineCursorWhenFocused = _confineCursorWhenFocused;
            _cam.OnBookmarkChanged += OnCameraBookmarkChanged;
            _audio?.SetListenerFocusProvider(() => _cam != null ? (Vector3?)_cam.Focus : null);
            SquadRtsCamera.CreatePostVolume(transform, Sim.ActiveTheater);
            EnsureEventSystem();
            _hud = SquadHud.Create(transform);
            _conquestModal = PlanetaryConquestBaseUpgradeModalView.Create(transform);
            _conquestModal.OnRequestBuildStructure = bid =>
            {
                BeginPlace(bid);
                _panelTimer = 0f;
            };
            _conquestModal.OnRequestVisitArchonBase = () =>
            {
                if (_ended) return;
                if (_conquestModal != null && _conquestModal.IsOpen) _conquestModal.Close();
                string warning = _isSiegeDefense
                    ? ConquestLocalization.T("ctrl.visit_archon_siege_warn",
                        "Você está em uma defesa de cerco ativa. Sair agora abandonará a defesa sem recompensas e retornará à Fortaleza Imperial Arconde.\n\nDeseja realmente sair?",
                        "You are in an active siege defense. Leaving now will abandon the defense without rewards and return to the Archon Imperial Fortress.\n\nLeave anyway?")
                    : ConquestLocalization.T("ctrl.visit_archon_warn",
                        "Sair no meio da batalha encerrará a partida atual sem aplicar recompensas e abrirá a Fortaleza Imperial Arconde.\n\nDeseja realmente sair?",
                        "Leaving mid-battle ends this match without rewards and opens the Archon Imperial Fortress.\n\nLeave anyway?");
                _hud.ShowModal(
                    ConquestLocalization.T("modal.visit_archon_base", "VISITAR BASE ARCONDE", "VISIT ARCHON BASE"),
                    warning,
                    (ConquestLocalization.T("modal.confirm", "Confirmar", "Confirm"), () =>
                    {
                        _audio?.PlayUiClick();
                        _hud.HideModal();
                        if (!SquadBattleLauncher.LaunchArchonBase())
                        {
                            _audio?.PlayError();
                            _hud?.PushAlert(ConquestLocalization.T("ctrl.archon_unavailable",
                                "Fortaleza Arconde indisponível neste momento (verifique Scene_ArchonBase no BuildSettings).",
                                "Archon Fortress unavailable right now (check Scene_ArchonBase in BuildSettings)."),
                                new Color(1f, 0.72f, 0.45f));
                        }
                    }),
                    (ConquestLocalization.T("cmd.back", "Voltar", "Back"), () => { _audio?.PlayUiClick(); _hud.HideModal(); }));
            };
            _heroFreeMoveEnabled = Sim.IsTerraNovaMode;
            _cam.FreeHeroMoveActive = _heroFreeMoveEnabled;
            _cam.SetFollowHero(GetFollowHeroWorldPosition, enabled: _heroFreeMoveEnabled);
            if (Sim.IsTerraNovaMode)
            {
                _terraNovaHud = TerraNovaRtsHudOverlay.Create(_hud.Root);
                BindTerraNovaOverlay();
            }
            else
            {
                _terraNovaHud = null;
            }
            if (_fog != null)
            {
                _fog.ExternalFrustumOverlayActive = true;
                _fog.SkipTextureRelays = true;
            }
            _hud.MinimapImage.texture = _fog.MinimapTexture;
            _hud.OnMinimapPingClicked = HandleMinimapPingButton;
            _hud.OnMinimapCenterBaseClicked = HandleMinimapCenterBaseButton;
            _hud.OnMinimapCameraLockToggled = HandleMinimapCameraLockToggle;
            _hud.OnMinimapGridToggled = HandleMinimapGridToggle;
            _hud.SetMinimapCameraLocked(_cam != null && _cam.FollowHero);
            _hud.SetMinimapGridVisible(_gridOverlayEnabled);
            _hud.OnModalClosedByUser = HideSettingsSliderPanel;
            _hud.OnHeroCardClicked = OnHeroCard;
            _hud.OnSelectionCardClicked = id => { ActiveSelection.SetSingle(id); };
            _hud.OnQueueSlotClicked = OnQueueSlot;
            _hud.OnIdleWorkerClicked = SelectIdleWorker;
            _hud.OnSelectArmyClicked = SelectAllCombatArmy;
            _hud.OnQuickBuildClicked = OpenQuickBuildMenu;
            _hud.OnGlobalQueueLeftClicked = item => { _audio?.PlayUiClick(); if (_cam != null) _cam.FlyTo(ToWorld(item.BuildingPos)); };
            _hud.OnGlobalQueueRightClicked = item =>
            {
                var b = Sim.GetAlive(item.BuildingId);
                if (b != null && b.IsBuilding && b.Faction == Human)
                {
                    _audio?.PlayUiClick();
                    Sim.CancelProduction(b, item.QueueIndex);
                    _panelTimer = 0f;
                }
            };
            _hud.OnMenuClicked = OpenPauseMenu;
            _hud.OnOpenConquestModal = OpenConquestCommandModal;
            _hud.OnOrbitalStrikeClicked = BeginOrbitalStrikeMode;
            _hud.OnAttackMoveClicked = BeginAttackMoveMode;
            _hud.OnControlGroupClicked = RecallControlGroup;
            _hud.OnUnderAttackJumpClicked = CycleUnderAttackAlert;
            _hud.OnSpeedChanged = SetSimTimeScale;
            _hud.OnPauseToggled = ToggleUserPause;
            _hud.OnMusicVolumeChanged = HandleHudMusicVolumeChanged;
            _hud.SetAudioRouter(_audio);
            _hud.SetMusicVolumeDisplay(GameSettingsManager.MusicVolume);
            _hud.SetMatchClockControls(SimTimeScale, IsUserPaused);
            if (Session != null) Session.TimeScale = SimTimeScale;
            MarkQueuedBuildMarkersDirty();
            _hud.PushAlert(introAlert);
            if (SquadTopHudRules.ShowStartupShortcutsAlert)
            {
                _hud.PushAlert(ConquestLocalization.T("ctrl.shortcuts_banner",
                    "Atalhos: [V] WASD+Câmera | [G] Defesa | [Y] Seguir | [Z] Exército | [.] Ocioso | [B] Construir | [O] Orbital | [F1-F5] Heróis | [0-9] Grupos",
                    "Shortcuts: [V] WASD+Follow | [G] Guard | [Y] Follow | [Z] Army | [.] Idle | [B] Build | [O] Orbital | [F1-F5] Heroes | [0-9] Groups"),
                    new Color(0.65f, 1f, 0.85f));
            }
            if (ActiveHeroIds.Count > 0) ActiveSelection.SetSingle(ActiveHeroIds[0]);
            SetLayerRecursive(gameObject, WorldLayer, includeUi: false);
            if (Application.isPlaying)
                InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "SquadBattleController.Conquest");
        }

        private void OnCameraBookmarkChanged(int slot, bool saved)
        {
            _audio?.PlayUiClick();
            if (saved && _hud != null)
            {
                _hud.SetCenterHint(Format7(
                    "ctrl.cam_bookmark_saved",
                    "Camera [{0}] saved (F{1}).",
                    "Câmera [{0}] salva (F{1}).",
                    "Câmara [{0}] guardada (F{1}).",
                    "视角 [{0}] 已保存 (F{1})。",
                    "Caméra [{0}] enregistrée (F{1}).",
                    "Kamera [{0}] gespeichert (F{1}).",
                    "تم حفظ الكاميرا [{0}] (F{1}).",
                    slot + 1, 6 + slot));
            }
        }

        private static string T7(string key, string en, string br, string pt, string ch, string fr, string al, string ar)
        {
            string fallback = SelectLang(en, br, pt, ch, fr, al, ar);
            return ConquestLocalization.T(key, fallback, fallback);
        }

        private static string Format7(string key, string en, string br, string pt, string ch, string fr, string al, string ar, params object[] args)
        {
            string fallback = SelectLang(en, br, pt, ch, fr, al, ar);
            return ConquestLocalization.Format(key, fallback, fallback, args);
        }

        private static string SelectLang(string en, string br, string pt, string ch, string fr, string al, string ar)
        {
            switch (LocalizationCatalog.ActiveLanguage)
            {
                case GameLanguage.EN: return en;
                case GameLanguage.PT: return pt;
                case GameLanguage.CH: return ch;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        private Vector3? GetFollowHeroWorldPosition()
        {
            if (Sim == null || ActiveHeroIds == null || ActiveHeroIds.Count == 0) return null;
            SquadEntity targetHero = null;
            if (ActiveSelection != null)
            {
                foreach (var id in ActiveSelection.Selected)
                {
                    var cand = Sim.GetAlive(id);
                    if (cand != null && cand.IsHero && cand.Faction == Human) { targetHero = cand; break; }
                }
            }
            if (targetHero == null)
            {
                for (int i = 0; i < ActiveHeroIds.Count; i++)
                {
                    var cand = Sim.GetAlive(ActiveHeroIds[i]);
                    if (cand != null && cand.Faction == Human) { targetHero = cand; break; }
                }
            }
            if (targetHero == null) return null;
            if (_views.TryGetValue(targetHero.Id, out var hv) && hv != null)
                return hv.transform.position;
            return ToWorld(targetHero.Pos);
        }

        public void SetCameraFollowTarget(Transform target, bool enabled = true)
        {
            if (_cam == null) return;
            if (target != null) _cam.SetFollowTarget(target, enabled);
            else _cam.SetFollowHero(GetFollowHeroWorldPosition, enabled);
        }

        public void ToggleHeroFreeMove()
        {
            _audio?.PlayUiClick();
            _heroFreeMoveEnabled = !_heroFreeMoveEnabled;
            if (_cam != null)
            {
                _cam.FreeHeroMoveActive = _heroFreeMoveEnabled;
                _cam.SetFollowHero(GetFollowHeroWorldPosition, _heroFreeMoveEnabled);
            }
            _panelTimer = 0f;
            _hud?.PushAlert(
                _heroFreeMoveEnabled
                    ? ConquestLocalization.T("ctrl.free_move_on",
                        "[V] WASD + Câmera no Herói ATIVADOS (Skills em Q/E/R/F e Alt+1..4).",
                        "[V] WASD + Camera Follow ON (Skills on Q/E/R/F & Alt+1..4).")
                    : ConquestLocalization.T("ctrl.free_move_off",
                        "[V] Modo Clássico RTS ativado (Skills em Q/W/E/R).",
                        "[V] Classic RTS mode ON (Skills on Q/W/E/R)."),
                new Color(0.55f, 1f, 0.78f));
        }

        public void ToggleCameraFollow()
        {
            if (_cam == null) return;
            _audio?.PlayUiClick();
            bool on = _cam.ToggleFollowHero();
            _hud?.PushAlert(
                on
                    ? ConquestLocalization.T("ctrl.cam_follow_on", "[Y] Câmera seguindo o herói ATIVADA.", "[Y] Camera Hero Follow ON.")
                    : ConquestLocalization.T("ctrl.cam_follow_off", "[Y] Câmera livre ativada.", "[Y] Free camera ON."),
                new Color(0.55f, 0.90f, 1f));
        }

        public void ToggleHeroGuardStance()
        {
            if (Sim == null || ActiveHeroIds == null || ActiveHeroIds.Count == 0) return;
            var targets = new List<int>();
            if (ActiveSelection != null)
            {
                foreach (var id in ActiveSelection.Selected)
                {
                    var e = Sim.GetAlive(id);
                    if (e != null && e.IsHero && e.Faction == Human) targets.Add(id);
                }
            }
            if (targets.Count == 0)
            {
                for (int i = 0; i < ActiveHeroIds.Count; i++)
                {
                    var e = Sim.GetAlive(ActiveHeroIds[i]);
                    if (e != null && e.Faction == Human) { targets.Add(e.Id); break; }
                }
            }
            if (targets.Count == 0) return;

            bool anyOn = false;
            for (int i = 0; i < targets.Count; i++)
                anyOn |= Sim.ToggleHeroGuardStance(Human, targets[i]);

            _audio?.PlayUiClick();
            if (_terraNovaHud != null) _terraNovaHud.HeroGuardActive = anyOn;
            _panelTimer = 0f;
            _hud?.PushAlert(
                anyOn
                    ? ConquestLocalization.T("ctrl.guard_on", "[G] Postura Defensiva ATIVA (+45% mitigação de dano).", "[G] Defensive Guard Stance ON (+45% DR).")
                    : ConquestLocalization.T("ctrl.guard_off", "[G] Postura Defensiva desativada.", "[G] Defensive Guard Stance OFF."),
                anyOn ? new Color(0.45f, 0.92f, 1f) : new Color(0.78f, 0.84f, 0.92f));
        }

        public void SetSimTimeScale(float scale)
        {
            if (_ended) return;
            float clamped = SquadBattleSession.NormalizeTimeScale(scale);
            if (Mathf.Abs(clamped - 1.5f) < 0.05f) clamped = 1.5f;
            else if (Mathf.Abs(clamped - 2.0f) < 0.05f) clamped = 2.0f;
            else if (Mathf.Abs(clamped - 1.0f) < 0.05f) clamped = 1.0f;
            SimTimeScale = clamped;
            if (Session != null) Session.TimeScale = clamped;
            _hud?.SetMatchClockControls(SimTimeScale, IsUserPaused);
        }

        public void SetUserPaused(bool paused)
        {
            if (_ended) return;
            IsUserPaused = paused;
            bool effectivePause = AnyModalOpen || IsUserPaused || _ended;
            if (_simOverride != null) _simOverride.Paused = effectivePause;
            if (Session != null) Session.Paused = effectivePause;
            if (_lastAudioPaused != effectivePause)
            {
                _lastAudioPaused = effectivePause;
                _audio?.SetPaused(effectivePause);
            }
            _hud?.SetMatchClockControls(SimTimeScale, IsUserPaused);
        }

        public void ToggleUserPause()
        {
            if (_ended || IsExternalModalOpen()) return;
            _audio?.PlayUiClick();
            SetUserPaused(!IsUserPaused);
        }

        public void TogglePauseMenu()
        {
            if (_ended || IsExternalModalOpen()) return;
            OpenPauseMenu();
        }

        public bool TryCancelActiveModeOrMenu()
        {
            if (_ended) return false;
            if (IsExternalModalOpen()) return false;
            _fog?.EndDrag();
            if (_conquestModal != null && (_conquestModal.IsOpen || _conquestModalWasOpen))
            {
                if (_conquestModal.IsOpen) _conquestModal.Close();
                _conquestModalWasOpen = false;
                return true;
            }
            if (_hud != null && _hud.ModalOpen)
            {
                HideSettingsSliderPanel();
                _hud.HideModal();
                return true;
            }
            if (_mode != Mode.None)
            {
                if (_mode == Mode.Place) _audio?.PlayBuildCancel();
                else _audio?.PlayUiClick();
                CancelMode();
                return true;
            }
            if (_buildMenu)
            {
                _audio?.PlayBuildCancel();
                _buildMenu = false;
                _panelTimer = 0f;
                return true;
            }
            return false;
        }

        public bool TryInvokeCommandSlot(int slotIndex)
        {
            if (_ended || AnyModalOpen || IsExternalModalOpen() || _currentCommands == null) return false;
            if (slotIndex < 0 || slotIndex >= _currentCommands.Count) return false;
            var cmd = _currentCommands[slotIndex];
            if (cmd == null) return false;
            if (cmd.Enabled)
            {
                cmd.OnClick?.Invoke();
                return true;
            }
            _audio?.PlayError();
            if (!string.IsNullOrEmpty(cmd.Tooltip))
                _hud?.SetCenterHint(FirstLine(cmd.Tooltip));
            return false;
        }

        public bool TryInvokeActiveAbilitySlot(int slotIndex)
        {
            if (_ended || AnyModalOpen || IsExternalModalOpen() || Sim == null || ActiveSelection == null) return false;
            if (slotIndex < 0 || slotIndex >= 4) return false;
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            if (prim == null || !prim.Alive || prim.Faction != Human) return false;
            if (prim.IsHero && prim.Hero != null && slotIndex < prim.Hero.Abilities.Count)
            {
                CastAbility(prim.Id, slotIndex);
                return true;
            }
            if (prim.Unit != null && prim.Unit.UnitAbilities != null && slotIndex < prim.Unit.UnitAbilities.Length)
            {
                CastUnitAbility(prim.Id, slotIndex);
                return true;
            }
            return false;
        }

        internal void HideTransientOverlays()
        {
            _dragging = false;
            _fog?.EndDrag();
            _cam?.CancelAllDrags();
            _hoveredEntityId = 0;
            UpdateHoverRingVisual(0);
            ClearContextualCursorIfOwned();
            SetGhostGroupVisible(false);
            SetTargetReticleVisible(false);
            SetGamepadCursorVisible(false);
            _hud?.SetSelectionBox(false, Vector2.zero, Vector2.zero);
        }

        private void HandleHudMusicVolumeChanged(float val)
        {
            float clamped = Mathf.Clamp01(val);
            if (_audio != null)
                _audio.SetMusicVolume(clamped);
            else
                GameSettingsManager.SetMusicVolume(clamped);
            if (_musicSlider != null)
            {
                _musicSlider.SetValueWithoutNotify(clamped);
                if (_musicSliderRow != null && _musicSliderRow.ValueText != null)
                    _musicSliderRow.ValueText.text = Mathf.RoundToInt(clamped * 100f) + "%";
            }
        }

        public void OpenConquestCommandModal(int tabIndex)
        {
            if (_ended || IsExternalModalOpen() || _conquestModal == null) return;
            _audio?.PlayUiClick();
            if (_hud != null && _hud.ModalOpen) _hud.HideModal();
            var tab = (ConquestCommandModalTab)Mathf.Clamp(tabIndex, 0, 5);
            _conquestModal.Open(Sim, Human, tab);
            _conquestModalWasOpen = true;
        }

        private void CaptureRenderSettingsSnapshot()
        {
            if (_hasRenderSettingsSnapshot) return;
            _renderSettingsSnapshot = new RenderSettingsSnapshot
            {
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
                Sun = RenderSettings.sun,
                ReflectionIntensity = RenderSettings.reflectionIntensity,
                Skybox = RenderSettings.skybox
            };
            _hasRenderSettingsSnapshot = true;
        }

        private void RestoreRenderSettingsSnapshot()
        {
            if (_ownedSkyboxMat != null)
            {
                if (_hadPrevSkybox && RenderSettings.skybox == _ownedSkyboxMat)
                    RenderSettings.skybox = _prevSkyboxMat;
                SquadVisualKit.SafeDestroy(_ownedSkyboxMat);
                _ownedSkyboxMat = null;
            }
            if (_hasRenderSettingsSnapshot)
            {
                RenderSettings.fog = _renderSettingsSnapshot.Fog;
                RenderSettings.fogMode = _renderSettingsSnapshot.FogMode;
                RenderSettings.fogColor = _renderSettingsSnapshot.FogColor;
                RenderSettings.fogDensity = _renderSettingsSnapshot.FogDensity;
                RenderSettings.fogStartDistance = _renderSettingsSnapshot.FogStartDistance;
                RenderSettings.fogEndDistance = _renderSettingsSnapshot.FogEndDistance;
                RenderSettings.ambientMode = _renderSettingsSnapshot.AmbientMode;
                RenderSettings.ambientLight = _renderSettingsSnapshot.AmbientLight;
                RenderSettings.ambientSkyColor = _renderSettingsSnapshot.AmbientSkyColor;
                RenderSettings.ambientEquatorColor = _renderSettingsSnapshot.AmbientEquatorColor;
                RenderSettings.ambientGroundColor = _renderSettingsSnapshot.AmbientGroundColor;
                RenderSettings.ambientIntensity = _renderSettingsSnapshot.AmbientIntensity;
                RenderSettings.sun = _renderSettingsSnapshot.Sun;
                RenderSettings.reflectionIntensity = _renderSettingsSnapshot.ReflectionIntensity;
                RenderSettings.skybox = _renderSettingsSnapshot.Skybox;
                _renderSettingsSnapshot = default;
                _hasRenderSettingsSnapshot = false;
            }
            _hadPrevSkybox = false;
            _prevSkyboxMat = null;
            _hasBiomeSkybox = false;
        }

        private void UnsubscribeTutorialEvents()
        {
            if (_subscribedTutorial != null)
            {
                _subscribedTutorial.OnStepChanged -= HandleTerraNovaTutorialStepChanged;
                _subscribedTutorial = null;
            }
        }

        private void CleanupCurrentMatch()
        {
            ClearContextualCursorIfOwned();
            UnsubscribeTutorialEvents();
            _audio?.StopAmbience();
            _audio?.StopMusic();
            _audio?.SetListenerFocusProvider(null);
            _audio?.SetPaused(false);
            _lastAudioPaused = false;
            ResetPointLightPool(destroyAll: false);
            if (_hoverRingGo != null)
            {
                SquadVisualKit.SafeDestroy(_hoverRingGo);
                _hoverRingGo = null;
                _hoverRingRenderer = null;
            }
            if (_hoverRingMat != null)
            {
                SquadVisualKit.SafeDestroy(_hoverRingMat);
                _hoverRingMat = null;
            }
            _hoverRingMpb = null;
            if (_settingsSliderPanel != null)
            {
                SquadVisualKit.SafeDestroy(_settingsSliderPanel);
                _settingsSliderPanel = null;
            }
            _settingsSliderParent = null;
            _musicSliderRow = null;
            _ambientSliderRow = null;
            _sfxSliderRow = null;
            _musicSlider = null;
            _ambientSlider = null;
            _sfxSlider = null;
            _lastSettingsSliderLang = (GameLanguage)(-1);
            if (_conquestModal != null)
            {
                _conquestModal.OnRequestBuildStructure = null;
                _conquestModal.OnRequestVisitArchonBase = null;
                if (_conquestModal.IsOpen) _conquestModal.Close();
                SquadVisualKit.SafeDestroy(_conquestModal.gameObject);
                _conquestModal = null;
            }
            _conquestModalWasOpen = false;
            if (_terraNovaHud != null)
            {
                _terraNovaHud.OnReplayTutorial = null;
                _terraNovaHud.OnEstablishOrUpgradeBase = null;
                _terraNovaHud.OnTrainMinerRobot = null;
                _terraNovaHud.OnTrainSoldier = null;
                _terraNovaHud.OnUpgradeDefenseTower = null;
                _terraNovaHud.OnTroopsAttackEnemyBase = null;
                _terraNovaHud.OnTroopsDefendBase = null;
                _terraNovaHud.OnTroopsFollowHero = null;
                _terraNovaHud.OnToggleHeroFreeMove = null;
                _terraNovaHud.OnToggleHeroGuardStance = null;
                _terraNovaHud.OnFreePlaceBuilding = null;
                _terraNovaHud.OnSkipTutorial = null;
                _terraNovaHud = null;
            }
            DestroyPlacementVisuals();
            DisposeGamepadReticle();
            if (_hud != null)
            {
                _hud.OnMinimapPingClicked = null;
                _hud.OnMinimapCenterBaseClicked = null;
                _hud.OnMinimapCameraLockToggled = null;
                _hud.OnMinimapGridToggled = null;
                _hud.OnModalClosedByUser = null;
                _hud.OnHeroCardClicked = null;
                _hud.OnSelectionCardClicked = null;
                _hud.OnQueueSlotClicked = null;
                _hud.OnIdleWorkerClicked = null;
                _hud.OnSelectArmyClicked = null;
                _hud.OnQuickBuildClicked = null;
                _hud.OnGlobalQueueLeftClicked = null;
                _hud.OnGlobalQueueRightClicked = null;
                _hud.OnMenuClicked = null;
                _hud.OnOpenConquestModal = null;
                _hud.OnOrbitalStrikeClicked = null;
                _hud.OnAttackMoveClicked = null;
                _hud.OnControlGroupClicked = null;
                _hud.OnUnderAttackJumpClicked = null;
                _hud.OnSpeedChanged = null;
                _hud.OnPauseToggled = null;
                _hud.OnMusicVolumeChanged = null;
                _hud.SetAudioRouter(null);
                SquadVisualKit.SafeDestroy(_hud.gameObject);
                _hud = null;
            }
            if (_cam != null)
            {
                _cam.CancelAllDrags();
                _cam.OnBookmarkChanged -= OnCameraBookmarkChanged;
                SquadVisualKit.SafeDestroy(_cam.gameObject);
                _cam = null;
            }
            var postVol = transform.Find("SquadPostVolume");
            if (postVol != null) SquadVisualKit.SafeDestroy(postVol.gameObject);
            if (_fog != null)
            {
                _fog.EndDrag();
                _fog.OnPingSoundRequested -= HandleMinimapPingSound;
                _fog.Dispose();
                _fog = null;
            }
            if (_groundMat != null)
            {
                SquadVisualKit.SafeDestroy(_groundMat);
                _groundMat = null;
            }
            if (_ambientParticleMat != null)
            {
                SquadVisualKit.SafeDestroy(_ambientParticleMat);
                _ambientParticleMat = null;
            }
            foreach (var rv in _relayVisuals)
            {
                if (rv.PillarMat != null) SquadVisualKit.SafeDestroy(rv.PillarMat);
                if (rv.RingMat != null) SquadVisualKit.SafeDestroy(rv.RingMat);
                if (rv.ProgressMat != null) SquadVisualKit.SafeDestroy(rv.ProgressMat);
            }
            _relayVisuals.Clear();
            for (int i = 0; i < _hazardTelegraphs.Count; i++)
            {
                if (_hazardTelegraphs[i].Go != null) SquadVisualKit.SafeDestroy(_hazardTelegraphs[i].Go);
            }
            _hazardTelegraphs.Clear();
            if (_hazardTelegraphMat != null)
            {
                SquadVisualKit.SafeDestroy(_hazardTelegraphMat);
                _hazardTelegraphMat = null;
            }
            if (_ownsGroundTex && _groundTex != null)
            {
                SquadVisualKit.SafeDestroy(_groundTex);
            }
            _groundTex = null;
            _ownsGroundTex = false;
            if (_ownsGroundNormalTex && _groundNormalTex != null)
            {
                SquadVisualKit.SafeDestroy(_groundNormalTex);
            }
            _groundNormalTex = null;
            _ownsGroundNormalTex = false;
            RestoreRenderSettingsSnapshot();
            for (int i = 0; i < _dying.Count; i++)
            {
                if (_dying[i] != null) SquadVisualKit.SafeDestroy(_dying[i].gameObject);
            }
            _dying.Clear();
            _views.Clear();
            _decor.Clear();
            _placedDecor.Clear();
            for (int i = 0; i < _fx.Count; i++)
            {
                if (_fx[i] != null && _fx[i].Go != null) SquadVisualKit.SafeDestroy(_fx[i].Go);
            }
            _fx.Clear();
            ClearFxPools();
            _rallyMarker = null;
            _cachedGlobalQueue = null;
            _cachedArmyCount = 0;
            _peakSupplyUsed = 0;
            _structuresBuilt = 0;
            _currentCommands?.Clear();
            _heroCardsScratch.Clear();
            _selIdsScratch.Clear();
            _selMultiScratch.Clear();
            _selEntsScratch.Clear();
            _selQueueScratch.Clear();
            _frameEventsOverride.Clear();
            _knownShieldHp.Clear();
            _pendingImpactPopups.Clear();
            _lastRangedSourceId = 0;
            _lastRangedTargetId = 0;
            _lastRangedProjId = 0;
            _lastRangedProjFrame = -1;
            _lastRangedFlight = 0f;
            _lastRangedTargetPos = Vector3.zero;
            if (_floatingRoot != null)
            {
                SquadVisualKit.SafeDestroy(_floatingRoot.gameObject);
                _floatingRoot = null;
            }
            for (int i = 0; i < MaxFloatingPopups; i++) _floatingPopups[i] = default;
            _floatingInitialized = false;
            _floatingCursor = 0;
            if (_world != null)
            {
                SquadVisualKit.SafeDestroy(_world.gameObject);
                _world = null;
            }
            _unitsRoot = null;
            _fxRoot = null;
            _decorRoot = null;
            _fxMpb = null;
            _ended = false;
            _rematchPending = false;
            IsUserPaused = false;
            SimTimeScale = 1f;
            _simAccumulator = 0f;
            _mode = Mode.None;
            _placeId = null;
            _buildMenu = false;
            _subgroup = 0;
            _dragging = false;
            _lastSelectionVersion = -1;
            _lastAlertPos = null;
            _anuPerimeterPropsSpawned = false;
            _archonPerimeterPropsSpawned = false;
            _localLightCount = 0;
            _panelTimer = 0f;
            _fogTimer = 0f;
            _miniTimer = 0f;
            _decorTimer = 0f;
            _fxAnimTime = 0f;
            _currentFxDt = 0f;
            _idleCursor = 0;
            _lastClickId = 0;
            _lastClickTime = 0f;
            _lastHeroKey = -1;
            _lastHeroKeyTime = 0f;
            _underAttackCycleOffset = 0;
            _lastAlertCycleTime = -99f;
            _gamepadCursorActive = false;
            _hasLastMousePos = false;
            _lastMousePos = Vector2.zero;
            _gamepadCursorOffset = Vector2.zero;
            _gamepadCommandIndex = -1;
            _lastGamepadSelVersion = -1;
            _hoveredEntityId = 0;
            _timeSinceMouseInput = 0f;
            _lastCursorContext = (RtsCursorContext)(-1);
            _hasActiveCursorOverride = false;
            _gridOverlayEnabled = true;
            Array.Clear(_groupTapTime, 0, _groupTapTime.Length);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                _dragging = false;
                _fog?.EndDrag();
                _cam?.CancelAllDrags();
                _hud?.SetSelectionBox(false, Vector2.zero, Vector2.zero);
                _hoveredEntityId = 0;
                UpdateHoverRingVisual(0);
                ClearContextualCursorIfOwned();
            }
            else
            {
                GameCursorTheme.ForceUnlockAndShow(SquadBattleLauncher.InputOwner);
                _lastCursorContext = (RtsCursorContext)(-1);
            }
        }

        private void OnDisable()
        {
            _dragging = false;
            _fog?.EndDrag();
            _cam?.CancelAllDrags();
            _hoveredEntityId = 0;
            UpdateHoverRingVisual(0);
            ClearContextualCursorIfOwned();
        }

        private void OnDestroy()
        {
            ClearContextualCursorIfOwned();
            if (Active == this) Active = null;
            CleanupCurrentMatch();
            ResetPointLightPool(destroyAll: true);
            _launchPartyIds = null;
            _launchPlanet = null;
            _launchPlanetId = null;
            _launchPlanetName = null;
            _launchProtagonistName = null;
            if (Active == null)
            {
                _portraitCache.Clear();
                _cursorTexCache.Clear();
                _cursorTexAttempted.Clear();
                _cachedBoltPrefab = null;
                _boltPrefabLoaded = false;
                _cachedPillarPrefab = null;
                _pillarPrefabLoaded = false;
                _cachedMarkerPrefab = null;
                _markerPrefabLoaded = false;
                SquadEntityView.ClearStaticCaches();
                SquadVisualKit.ClearStaticCaches();
                SquadBattleModelVisuals.ClearStaticCaches();
                SquadCombatVfxLibrary.ClearCaches();
            }
        }

        private static void EnsureEventSystem()
        {
            PlanetDiscover.Presentation.UI.UguiEventSystemBootstrap.Ensure();
        }

        public static void SetLayerRecursive(GameObject go, int layer, bool includeUi = true)
        {
            if (go == null) return;
            if (!includeUi && go.GetComponent<RectTransform>() != null) return;
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer, includeUi);
        }

        // ── Mundo ────────────────────────────────────────────────────

        private static Color ToColor(SquadRgbFloat rgb, float a = 1f) => new Color(rgb.R, rgb.G, rgb.B, a);

        private sealed class BiomeEnvironmentKitPaths
        {
            public string[] Trees;
            public string[] Cliffs;
            public string[] Rocks;
            public string[] Crystals;
            public string[] GroundCover;
        }

        private static BiomeEnvironmentKitPaths GetBiomeEnvironmentKit(SquadTheaterLayoutKind layout, PlanetBiome biome)
        {
            switch (layout)
            {
                case SquadTheaterLayoutKind.ArquipelagoAbissal:
                    return new BiomeEnvironmentKitPaths
                    {
                        Trees = new[]
                        {
                            "Models/EnvironmentKit/Phase2/aq_kelp_anemone_column",
                            "Models/EnvironmentKit/Phase2/vm_tree_willow_glass",
                            "Models/EnvironmentKit/Phase2/vm_banyan_tree"
                        },
                        Cliffs = new[]
                        {
                            "Models/EnvironmentKit/Phase2/aq_coral_reef_cluster_hero",
                            "Models/EnvironmentKit/Phase2/vm_mossy_cliff_wall",
                            TnRtsCliffRidgePath
                        },
                        Rocks = new[]
                        {
                            "Models/EnvironmentKit/Phase2/vm_rock_09",
                            "Models/EnvironmentKit/Phase2/aq_coral_reef_cluster_hero",
                            TnRtsBoulderClusterPath
                        },
                        Crystals = new[]
                        {
                            "Models/EnvironmentKit/Phase9/f9_custom_ionic_salt_reef_spire",
                            "Models/EnvironmentKit/Phase2/vm_crystal_cluster_teal",
                            "Models/Props/CrystalCluster"
                        },
                        GroundCover = new[]
                        {
                            "Models/EnvironmentKit/Phase2/vm_grass_acid_reed",
                            "Models/EnvironmentKit/Phase2/vm_flower_glass_lily",
                            "Models/EnvironmentKit/Phase2/vm_fern_02"
                        }
                    };
                case SquadTheaterLayoutKind.CaldeiraVulcanica:
                    return new BiomeEnvironmentKitPaths
                    {
                        Trees = new[]
                        {
                            "Models/EnvironmentKit/Phase1/kd_dead_tree_trunk",
                            "Models/EnvironmentKit/Phase1/kd_old_gnarled_tree",
                            "Models/EnvironmentKit/Phase3/fx_custom_magnetic_ash_spire"
                        },
                        Cliffs = new[]
                        {
                            "Models/EnvironmentKit/Phase1/kd_basalt_column_wall",
                            "Models/EnvironmentKit/Phase1/kd_canyon_cliff_01",
                            "Models/EnvironmentKit/Phase1/kd_canyon_cliff_02",
                            TnRtsCliffRidgePath
                        },
                        Rocks = new[]
                        {
                            "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster",
                            "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02",
                            TnRtsBoulderClusterPath
                        },
                        Crystals = new[]
                        {
                            "Models/EnvironmentKit/Phase3/fx_crystal_sulfur_amber",
                            SquadVisualKit.ArchonCrimsonCrystalNodePath
                        },
                        GroundCover = new[]
                        {
                            "Models/EnvironmentKit/Phase3/fx_plant_ash_fern",
                            "Models/EnvironmentKit/Phase1/kd_flower_ember_lotus",
                            "Models/EnvironmentKit/Phase1/kd_grass_dry_tuft"
                        }
                    };
                case SquadTheaterLayoutKind.LabirintoPrismas:
                    return new BiomeEnvironmentKitPaths
                    {
                        Trees = new[]
                        {
                            "Models/EnvironmentKit/Phase4/nz_tree_circuit_bonsai",
                            "Models/EnvironmentKit/Phase8/eg_tree_eclipse_silhouette"
                        },
                        Cliffs = new[]
                        {
                            "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster",
                            "Models/EnvironmentKit/Phase8/sec_obs_shard_cluster_hero",
                            "Models/EnvironmentKit/Phase1/kd_layered_rock_01",
                            TnRtsCliffRidgePath
                        },
                        Rocks = new[]
                        {
                            "Models/EnvironmentKit/Phase1/kd_layered_rock_01",
                            "Models/EnvironmentKit/Phase8/sec_obs_shard_cluster_hero",
                            TnRtsBoulderClusterPath
                        },
                        Crystals = new[]
                        {
                            "Models/EnvironmentKit/Phase4/nz_crystal_chrono_spire",
                            "Models/EnvironmentKit/Phase8/eg_crystal_anu_prism",
                            "Models/EnvironmentKit/Phase1/kd_crystal_violet"
                        },
                        GroundCover = new[]
                        {
                            "Models/EnvironmentKit/Phase4/nz_grass_fiber_blades",
                            "Models/EnvironmentKit/Phase4/nz_flower_prism_bloom",
                            "Models/EnvironmentKit/Phase8/eg_flower_starlight_lotus"
                        }
                    };
                case SquadTheaterLayoutKind.CanyonDunas:
                    return new BiomeEnvironmentKitPaths
                    {
                        Trees = new[]
                        {
                            "Models/EnvironmentKit/Phase5/mv_tree_glass_palm",
                            "Models/EnvironmentKit/Phase5/mv_quiver_tree",
                            "Models/EnvironmentKit/Phase5/mv_palm_pack"
                        },
                        Cliffs = new[]
                        {
                            "Models/EnvironmentKit/Phase1/kd_rock_spire_mesa",
                            "Models/EnvironmentKit/Phase1/kd_canyon_cliff_01",
                            "Models/EnvironmentKit/Phase1/kd_canyon_cliff_02",
                            TnRtsCliffRidgePath
                        },
                        Rocks = new[]
                        {
                            "Models/EnvironmentKit/Phase1/kd_layered_rock_02",
                            "Models/EnvironmentKit/Phase1/kd_boulder_namaq_05",
                            TnRtsBoulderClusterPath
                        },
                        Crystals = new[]
                        {
                            "Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode",
                            "Models/EnvironmentKit/Phase5/mv_iridescent_crystal",
                            "Models/EnvironmentKit/Phase1/kd_crystal_amber"
                        },
                        GroundCover = new[]
                        {
                            "Models/EnvironmentKit/Phase5/mv_grass_crystal_dune",
                            "Models/EnvironmentKit/Phase5/mv_flower_quartz_sun",
                            "Models/EnvironmentKit/Phase1/kd_desert_shrub_thorn"
                        }
                    };
                case SquadTheaterLayoutKind.CidadelaEclipse:
                    return new BiomeEnvironmentKitPaths
                    {
                        Trees = new[]
                        {
                            "Models/EnvironmentKit/Phase8/eg_tree_eclipse_silhouette",
                            "Models/EnvironmentKit/Phase8/f8_custom_penumbra_ridge_obelisk"
                        },
                        Cliffs = new[]
                        {
                            "Models/EnvironmentKit/Phase8/sec_obs_shard_cluster_hero",
                            "Models/EnvironmentKit/Phase8/f8_eclipse_abyssal_wing_pillar",
                            "Models/EnvironmentKit/Phase1/kd_basalt_column_wall",
                            TnRtsCliffRidgePath
                        },
                        Rocks = new[]
                        {
                            "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster",
                            "Models/EnvironmentKit/Phase8/sec_obs_shard_cluster_hero",
                            TnRtsBoulderClusterPath
                        },
                        Crystals = new[]
                        {
                            "Models/EnvironmentKit/Phase8/eg_crystal_anu_prism",
                            SquadVisualKit.ArchonCrimsonCrystalNodePath,
                            "Models/EnvironmentKit/Phase1/kd_crystal_violet"
                        },
                        GroundCover = new[]
                        {
                            "Models/EnvironmentKit/Phase8/eg_flower_starlight_lotus",
                            "Models/EnvironmentKit/Phase3/fx_plant_ash_fern"
                        }
                    };
                default:
                    if (biome == PlanetBiome.Oceanic)
                        return GetBiomeEnvironmentKit(SquadTheaterLayoutKind.ArquipelagoAbissal, biome);
                    if (biome == PlanetBiome.Volcanic)
                        return GetBiomeEnvironmentKit(SquadTheaterLayoutKind.CaldeiraVulcanica, biome);
                    if (biome == PlanetBiome.Crystalline)
                        return GetBiomeEnvironmentKit(SquadTheaterLayoutKind.LabirintoPrismas, biome);
                    if (biome == PlanetBiome.Arid)
                        return GetBiomeEnvironmentKit(SquadTheaterLayoutKind.CanyonDunas, biome);
                    return new BiomeEnvironmentKitPaths
                    {
                        Trees = new[]
                        {
                            "Models/EnvironmentKit/Phase2/vm_island_tree_01",
                            "Models/EnvironmentKit/Phase2/vm_jacaranda_tree",
                            "Models/EnvironmentKit/Phase2/vm_willow_tree",
                            "Models/EnvironmentKit/Phase6/vy_aetheris_feathertree",
                            "Models/Props/tree"
                        },
                        Cliffs = new[]
                        {
                            "Models/EnvironmentKit/Phase2/vm_mossy_cliff_wall",
                            "Models/EnvironmentKit/Phase2/vm_rock_moss_set",
                            TnRtsCliffRidgePath
                        },
                        Rocks = new[]
                        {
                            "Models/EnvironmentKit/Phase6/vy_rock_boulder_mossy",
                            "Models/EnvironmentKit/Phase2/vm_rock_07",
                            TnRtsBoulderClusterPath
                        },
                        Crystals = new[]
                        {
                            "Models/EnvironmentKit/Phase2/vm_crystal_cluster_teal",
                            "Models/Props/CrystalCluster"
                        },
                        GroundCover = new[]
                        {
                            "Models/EnvironmentKit/Phase2/vm_fern_clump",
                            "Models/EnvironmentKit/Phase2/vm_lupine_bush",
                            "Models/EnvironmentKit/Phase6/vy_grass_jungle_fern",
                            "Models/EnvironmentKit/Phase2/vm_grass_medium_01"
                        }
                    };
            }
        }

        private int ComputeDecorSeed()
        {
            string key = (Sim?.ActiveTheater?.PlanetId ?? "default") + "_" + (Sim?.ActiveTheater?.LayoutKind.ToString() ?? "Fenda");
            unchecked
            {
                uint h = 2166136261u;
                for (int i = 0; i < key.Length; i++) { h ^= key[i]; h *= 16777619u; }
                return (int)(h & 0x7FFFFFFFu);
            }
        }

        private static GameObject LoadPrefabCached(Dictionary<string, GameObject> cache, string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!cache.TryGetValue(path, out var pf))
            {
                pf = Resources.Load<GameObject>(path);
                cache[path] = pf;
            }
            return pf;
        }

        private static GameObject PickPrefab(Dictionary<string, GameObject> cache, string[] paths, System.Random rng)
        {
            return PickPrefab(cache, paths, rng, out _);
        }

        private static GameObject PickPrefab(Dictionary<string, GameObject> cache, string[] paths, System.Random rng, out string pickedPath)
        {
            pickedPath = null;
            if (paths == null || paths.Length == 0) return null;
            int start = rng.Next(paths.Length);
            for (int i = 0; i < paths.Length; i++)
            {
                string candidate = paths[(start + i) % paths.Length];
                var pf = LoadPrefabCached(cache, candidate);
                if (pf != null)
                {
                    pickedPath = candidate;
                    return pf;
                }
            }
            return null;
        }

        private void ApplyBiomeSkyboxAndClearColor(SquadTheaterPalette palette, Color fogCol)
        {
            Color skyTint = palette != null ? Color.Lerp(ToColor(palette.Light), ToColor(palette.Crystal), 0.25f) : new Color(0.45f, 0.58f, 0.72f);
            Color groundCol = palette != null ? ToColor(palette.Fog) * 0.65f : new Color(0.10f, 0.13f, 0.17f);
            _biomeClearColor = Color.Lerp(fogCol, skyTint, 0.28f);
            _biomeClearColor.a = 1f;

            _hasBiomeSkybox = false;
            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null && !InteractableVisualGuard.IsErrorShader(skyShader))
            {
                if (!_hadPrevSkybox)
                {
                    _prevSkyboxMat = RenderSettings.skybox;
                    _hadPrevSkybox = true;
                }
                if (_ownedSkyboxMat != null) SquadVisualKit.SafeDestroy(_ownedSkyboxMat);
                _ownedSkyboxMat = new Material(skyShader) { name = "SquadBiomeSkybox" };
                if (_ownedSkyboxMat.HasProperty("_SkyTint")) _ownedSkyboxMat.SetColor("_SkyTint", skyTint);
                if (_ownedSkyboxMat.HasProperty("_GroundColor")) _ownedSkyboxMat.SetColor("_GroundColor", groundCol);
                if (_ownedSkyboxMat.HasProperty("_AtmosphereThickness")) _ownedSkyboxMat.SetFloat("_AtmosphereThickness", 0.92f);
                if (_ownedSkyboxMat.HasProperty("_Exposure")) _ownedSkyboxMat.SetFloat("_Exposure", 0.68f);
                if (_ownedSkyboxMat.HasProperty("_SunSize")) _ownedSkyboxMat.SetFloat("_SunSize", 0.035f);
                RenderSettings.skybox = _ownedSkyboxMat;
                _hasBiomeSkybox = true;
            }
            else
            {
                RenderSettings.skybox = null;
            }
        }

        private void EnsureLightPoolRoot()
        {
            if (_lightPoolRoot != null) return;
            var poolGo = new GameObject("PointLightPool");
            poolGo.transform.SetParent(transform, false);
            poolGo.SetActive(false);
            _lightPoolRoot = poolGo.transform;
        }

        private void ResetPointLightPool(bool destroyAll)
        {
            if (destroyAll)
            {
                for (int i = 0; i < _activePointLights.Count; i++)
                {
                    if (_activePointLights[i] != null) SquadVisualKit.SafeDestroy(_activePointLights[i].gameObject);
                }
                _activePointLights.Clear();
                while (_pooledPointLights.Count > 0)
                {
                    var l = _pooledPointLights.Pop();
                    if (l != null) SquadVisualKit.SafeDestroy(l.gameObject);
                }
                if (_lightPoolRoot != null)
                {
                    SquadVisualKit.SafeDestroy(_lightPoolRoot.gameObject);
                    _lightPoolRoot = null;
                }
                return;
            }

            EnsureLightPoolRoot();
            for (int i = _activePointLights.Count - 1; i >= 0; i--)
            {
                var l = _activePointLights[i];
                if (l == null) continue;
                l.gameObject.SetActive(false);
                l.transform.SetParent(_lightPoolRoot, false);
                if (_pooledPointLights.Count < MaxPooledDecorPointLights + 16)
                    _pooledPointLights.Push(l);
                else
                    SquadVisualKit.SafeDestroy(l.gameObject);
            }
            _activePointLights.Clear();
        }

        private Light AddLocalPointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range, bool countTowardDecorBudget = true)
        {
            if (parent == null) return null;
            if (countTowardDecorBudget)
            {
                if (_localLightCount >= MaxPooledDecorPointLights) return null;
                _localLightCount++;
            }
            Light l = null;
            while (_pooledPointLights.Count > 0 && l == null)
                l = _pooledPointLights.Pop();
            if (l == null)
            {
                var lGo = new GameObject(name);
                l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.cullingMask = 1 << WorldLayer;
            }
            l.gameObject.name = name;
            l.transform.SetParent(parent, false);
            l.transform.localPosition = localPos;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << WorldLayer;
            l.gameObject.layer = WorldLayer;
            l.gameObject.SetActive(true);
            _activePointLights.Add(l);
            return l;
        }

        private bool HasBuiltPrimaryCitadel(SquadFaction faction)
        {
            if (Sim == null || Sim.Entities == null) return false;
            for (int i = 0; i < Sim.Entities.Count; i++)
            {
                var e = Sim.Entities[i];
                if (e != null && e.Alive && e.IsBuilding && e.Faction == faction && e.IsPrimaryCitadel && !e.UnderConstruction)
                    return true;
            }
            return false;
        }

        private void BuildWorld()
        {
            CaptureRenderSettingsSnapshot();
            _world = new GameObject("World").transform; _world.SetParent(transform, false);
            _unitsRoot = new GameObject("Entities").transform; _unitsRoot.SetParent(_world, false);
            _fxRoot = new GameObject("Fx").transform; _fxRoot.SetParent(_world, false);
            _decorRoot = new GameObject("Decor").transform; _decorRoot.SetParent(_world, false);
            _placedDecor.Clear();
            _localLightCount = 0;
            _anuPerimeterPropsSpawned = false;
            _archonPerimeterPropsSpawned = false;

            float size = ActiveMap.WorldSize;
            var theater = Sim.ActiveTheater;
            var palette = theater != null ? theater.Palette : null;
            var layoutKind = theater != null ? theater.LayoutKind : SquadTheaterLayoutKind.FendaDeAurora;
            var biome = theater != null ? theater.Biome : PlanetBiome.Temperate;

            // Terreno esculpido: geração procedural multi-tom guiada pela paleta e relés reais + normal map
            if (_groundTex != null && _ownsGroundTex) SquadVisualKit.SafeDestroy(_groundTex);
            _groundTex = BuildGroundTextureSafe(null, out _ownsGroundTex);
            if (_ownsGroundNormalTex && _groundNormalTex != null) SquadVisualKit.SafeDestroy(_groundNormalTex);
            _groundNormalTex = SquadVisualKit.BuildGroundNormalMap(Sim, ActiveMap, 512, 2.35f, out _ownsGroundNormalTex);

            _groundMat = new Material(SquadVisualKit.LitShader) { name = "SquadGround" };
            _groundMat.SetTexture("_BaseMap", _groundTex);
            _groundMat.mainTexture = _groundTex;
            if (_groundNormalTex != null && _groundMat.HasProperty("_BumpMap"))
            {
                _groundMat.SetTexture("_BumpMap", _groundNormalTex);
                if (_groundMat.HasProperty("_BumpScale")) _groundMat.SetFloat("_BumpScale", 1.15f);
                _groundMat.EnableKeyword("_NORMALMAP");
            }
            if (SquadVisualKit.HasAuthoredGroundTexture(layoutKind))
            {
                float groundTiles = Mathf.Clamp(size / 10.5f, 8f, 24f);
                var tileScale = new Vector2(groundTiles, groundTiles);
                if (_groundMat.HasProperty("_BaseMap")) _groundMat.SetTextureScale("_BaseMap", tileScale);
                if (_groundMat.HasProperty("_MainTex")) _groundMat.SetTextureScale("_MainTex", tileScale);
                if (_groundNormalTex != null && _groundMat.HasProperty("_BumpMap"))
                    _groundMat.SetTextureScale("_BumpMap", tileScale);
            }
            // Textura procedural já aplica a paleta completa do bioma (evita lavar/escurecer duplamente)
            Color groundTint = Color.white;
            _groundMat.SetColor("_BaseColor", groundTint);
            float groundSmooth = (layoutKind == SquadTheaterLayoutKind.ArquipelagoAbissal || layoutKind == SquadTheaterLayoutKind.LabirintoPrismas)
                ? 0.24f
                : (layoutKind == SquadTheaterLayoutKind.CaldeiraVulcanica || layoutKind == SquadTheaterLayoutKind.CidadelaEclipse ? 0.18f : 0.14f);
            if (_groundMat.HasProperty("_Smoothness")) _groundMat.SetFloat("_Smoothness", groundSmooth);
            if (_groundMat.HasProperty("_Metallic")) _groundMat.SetFloat("_Metallic", 0.04f);
            SquadVisualKit.CreateQuadObject(
                "Ground",
                _world,
                new Vector3(size * 0.5f, -0.008f, size * 0.5f),
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(size, size, 1f),
                _groundMat,
                castShadows: false,
                receiveShadows: true);

            // Saia perimetral em tom de rocha/névoa do bioma (sem recorte abrupto contra o vazio)
            Color skirtColor = palette != null ? Color.Lerp(ToColor(palette.Rock), ToColor(palette.Fog), 0.55f) * 0.58f : new Color(0.08f, 0.10f, 0.12f);
            skirtColor.a = 1f;
            SquadVisualKit.CreateQuadObject(
                "Skirt",
                _world,
                new Vector3(size * 0.5f, -0.06f, size * 0.5f),
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(size * 4f, size * 4f, 1f),
                SquadVisualKit.Lit(skirtColor, 0.02f, 0.10f),
                castShadows: false,
                receiveShadows: false);

            // Lajes de estrada AAA (tn_rts_lane_tile, topo rigorosamente em Y <= 0.00m para nunca ocluir anéis Y=0.04m nem névoa Y=0.35m)
            SpawnRtsLaneFlagstones();

            // Luz, atmosfera e skybox suave guiados pela paleta do teatro planetário
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(_world, false);
            sun.type = LightType.Directional;
            sun.color = palette != null ? Color.Lerp(new Color(1f, 0.93f, 0.82f), ToColor(palette.Light), 0.72f) : new Color(1f, 0.93f, 0.82f);
            sun.intensity = 1.38f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.76f;
            sun.cullingMask = 1 << WorldLayer;
            sun.transform.rotation = Quaternion.Euler(52f, 28f, 0f);
            RenderSettings.sun = sun;
            var rim = new GameObject("Rim").AddComponent<Light>();
            rim.transform.SetParent(_world, false);
            rim.type = LightType.Directional;
            rim.color = palette != null ? Color.Lerp(new Color(0.45f, 0.6f, 1f), ToColor(palette.Crystal), 0.42f) : new Color(0.45f, 0.6f, 1f);
            rim.intensity = 0.36f;
            rim.shadows = LightShadows.None;
            rim.cullingMask = 1 << WorldLayer;
            rim.transform.rotation = Quaternion.Euler(30f, 220f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = palette != null ? Color.Lerp(new Color(0.42f, 0.5f, 0.62f), ToColor(palette.Light), 0.40f) : new Color(0.42f, 0.5f, 0.62f);
            RenderSettings.ambientEquatorColor = palette != null ? Color.Lerp(new Color(0.30f, 0.34f, 0.36f), ToColor(palette.Fog), 0.50f) : new Color(0.30f, 0.34f, 0.36f);
            RenderSettings.ambientGroundColor = palette != null ? Color.Lerp(new Color(0.14f, 0.13f, 0.14f), ToColor(palette.Ground), 0.45f) : new Color(0.14f, 0.13f, 0.14f);
            Color fogCol = palette != null ? ToColor(palette.Fog) : new Color(0.10f, 0.14f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogStartDistance = 112f;
            RenderSettings.fogEndDistance = 265f;
            ApplyBiomeSkyboxAndClearColor(palette, fogCol);

            // Decoração AAA guiada pelo EnvironmentKit do bioma (sem tree.fbx único nem paredões uniformes)
            var prefabCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            var envKit = GetBiomeEnvironmentKit(layoutKind, biome);
            var rng = new System.Random(ComputeDecorSeed());

            var ruinPrefab = LoadPrefabCached(prefabCache, SquadVisualKit.PropRuinedMonolithPath);
            var creepRingPrefab = LoadPrefabCached(prefabCache, SquadVisualKit.PropCreepCampRingPath);
            var sporeNodePrefab = LoadPrefabCached(prefabCache, SquadVisualKit.ResourceOrganicSporeNodePath);
            Color rockCol = palette != null ? ToColor(palette.Rock) : new Color(0.24f, 0.23f, 0.27f);
            Color crysCol = palette != null ? ToColor(palette.Crystal) : new Color(0.36f, 0.86f, 1f);
            var rockMat = SquadVisualKit.Lit(rockCol, 0.05f, 0.18f);
            var existingCreepRingPositions = new List<Vector2>();
            bool hasRuinDecor = false;
            int k = 0;

            foreach (var d in ActiveMap.Decor)
            {
                bool isVoidSide = IsNearVoidBase(d.Pos);
                string kind = d.Kind ?? "rock";
                GameObject go = null;

                if (kind == "tree")
                {
                    var treePf = PickPrefab(prefabCache, envKit.Trees, rng) ?? LoadPrefabCached(prefabCache, "Models/Props/tree");
                    if (treePf != null)
                    {
                        go = Instantiate(treePf, _decorRoot);
                        go.name = "BiomeTree_" + (++k);
                        foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                        go.transform.position = new Vector3(d.Pos.X, -0.08f, d.Pos.Z);
                        float tx = (float)(rng.NextDouble() - 0.5) * 7f;
                        float tz = (float)(rng.NextDouble() - 0.5) * 7f;
                        float yaw = d.YawDeg + (float)(rng.NextDouble() - 0.5) * 40f;
                        go.transform.rotation = Quaternion.Euler(tx, yaw, tz);
                        float scaleJitter = Mathf.Lerp(0.84f, 1.24f, (float)rng.NextDouble());
                        SquadVisualKit.FitToHeightAt(go.transform, new Vector3(d.Pos.X, -0.08f, d.Pos.Z), 5.2f * d.Scale * scaleJitter);
                    }
                }
                else if (kind == "creep_ring" && creepRingPrefab != null)
                {
                    existingCreepRingPositions.Add(new Vector2(d.Pos.X, d.Pos.Z));
                    go = SpawnDecorPrefab(creepRingPrefab, "CreepCampRing_" + (++k), d.Pos, d.YawDeg, 0.014f, 0f, Mathf.Max(4.5f, 6.2f * d.Scale), resourcePath: SquadVisualKit.PropCreepCampRingPath);
                }
                else if (kind == "ruin" && ruinPrefab != null)
                {
                    hasRuinDecor = true;
                    go = SpawnDecorPrefab(ruinPrefab, "RuinedMonolith_" + (++k), d.Pos, d.YawDeg, 0f, 3.6f * Mathf.Clamp(d.Scale, 0.7f, 1.8f), resourcePath: SquadVisualKit.PropRuinedMonolithPath);
                }
                else if (kind == "spore_node" && sporeNodePrefab != null)
                {
                    go = SpawnDecorPrefab(sporeNodePrefab, "SporeNodeDecor_" + (++k), d.Pos, d.YawDeg, 0f, 1.8f * Mathf.Clamp(d.Scale, 0.7f, 1.5f), resourcePath: SquadVisualKit.ResourceOrganicSporeNodePath);
                }
                else if (kind == "wall" || kind == "wall_tower" || kind == "gate" || kind == "bridge" || kind == "banner" || kind == "brazier" || kind == "statue" || kind == "barricade" || kind == "floor_tile" || kind == "spire" || kind == "shrine")
                {
                    string path = ResolveFactionDecorPath(kind, isVoidSide);
                    var dp = LoadPrefabCached(prefabCache, path);
                    if (dp != null)
                    {
                        float yaw = kind == "bridge" ? d.YawDeg + 90f : d.YawDeg;
                        bool isFloorTile = kind == "floor_tile";
                        float y = isFloorTile ? -0.002f : 0f;
                        float h = DecorTargetHeight(kind) * Mathf.Clamp(d.Scale, 0.7f, 1.6f);
                        float fp = kind == "bridge" ? Mathf.Max(9.5f, 11.5f * d.Scale) : isFloorTile ? Mathf.Max(4.2f, 5.2f * d.Scale) : 0f;
                        go = SpawnDecorPrefab(dp, kind + "_" + (++k), d.Pos, yaw, y, h, fp, clampTopZero: isFloorTile, resourcePath: path);
                        if (kind == "brazier" || kind == "shrine" || kind == "spire")
                        {
                            Color lCol = kind == "shrine"
                                ? crysCol
                                : (isVoidSide ? new Color(1.00f, 0.30f, 0.24f) : new Color(0.36f, 0.88f, 1.00f));
                            AddLocalPointLight(go.transform, $"DecorLight_{kind}_{k}", new Vector3(0f, Mathf.Max(1.6f, h * 0.72f), 0f), lCol, 2.2f, 12.5f);
                        }
                    }
                }

                if (go == null)
                {
                    k++;
                    var propPrefab = kind == "cliff"
                        ? PickPrefab(prefabCache, envKit.Cliffs, rng)
                        : PickPrefab(prefabCache, envKit.Rocks, rng);
                    if (propPrefab != null)
                    {
                        go = Instantiate(propPrefab, _decorRoot);
                        go.name = kind + "_" + k;
                        foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                        float sinkY = kind == "cliff" ? -0.32f : -0.10f;
                        go.transform.position = new Vector3(d.Pos.X, sinkY, d.Pos.Z);
                        float yawJ = d.YawDeg + (float)(rng.NextDouble() - 0.5) * (kind == "cliff" ? 56f : 90f);
                        float tiltX = (float)(rng.NextDouble() - 0.5) * (kind == "cliff" ? 12f : 14f);
                        float tiltZ = (float)(rng.NextDouble() - 0.5) * (kind == "cliff" ? 12f : 14f);
                        go.transform.rotation = Quaternion.Euler(tiltX, yawJ, tiltZ);
                        float scaleVar = kind == "cliff"
                            ? Mathf.Lerp(0.72f, 1.52f, (float)rng.NextDouble())
                            : Mathf.Lerp(0.76f, 1.38f, (float)rng.NextDouble());
                        float targetH = (kind == "cliff" ? 3.9f : 2.1f) * Mathf.Clamp(d.Scale * scaleVar, 0.6f, 2.6f);
                        SquadVisualKit.FitToHeightAt(go.transform, new Vector3(d.Pos.X, sinkY, d.Pos.Z), targetH);
                    }
                    else
                    {
                        float s = d.Scale;
                        go = SquadVisualKit.CreateFallbackMeshObject(
                            kind + "_" + k,
                            _decorRoot,
                            new Vector3(d.Pos.X, 0f, d.Pos.Z),
                            new Vector3(s * 2.0f, s * (kind == "cliff" ? 2.6f : 1.3f), s * 1.8f),
                            rockMat);
                        go.transform.rotation = Quaternion.Euler(0f, d.YawDeg, 0f);
                    }

                    if (kind == "cliff" && rng.NextDouble() < 0.36)
                    {
                        var crysPf = PickPrefab(prefabCache, envKit.Crystals, rng, out string crysPath);
                        if (crysPf != null)
                        {
                            var c = Instantiate(crysPf, go.transform);
                            SquadBattleModelVisuals.ApplyTexturesIfUntextured(c, crysPath);
                            foreach (var col in c.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                            c.transform.localPosition = new Vector3((float)(rng.NextDouble() - 0.5) * 1.1f, 0.25f, (float)(rng.NextDouble() - 0.5) * 1.1f);
                            c.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 18f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 18f);
                            SquadVisualKit.FitToHeightAt(c.transform, c.transform.position, Mathf.Lerp(1.3f, 2.4f, (float)rng.NextDouble()));
                        }
                    }
                    else if (kind == "rock" && rng.NextDouble() < 0.42)
                    {
                        var gcPf = PickPrefab(prefabCache, envKit.GroundCover, rng);
                        if (gcPf != null)
                        {
                            var gc = Instantiate(gcPf, go.transform);
                            foreach (var col in gc.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                            gc.transform.localPosition = new Vector3((float)(rng.NextDouble() - 0.5) * 1.4f, 0f, (float)(rng.NextDouble() - 0.5) * 1.4f);
                            gc.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                            SquadVisualKit.FitToHeightAt(gc.transform, gc.transform.position, Mathf.Lerp(0.75f, 1.45f, (float)rng.NextDouble()));
                        }
                    }
                }
                _placedDecor.Add((kind, new Vector2(d.Pos.X, d.Pos.Z)));
                SetLayerRecursive(go, WorldLayer);
                _decor.Add((go, Sim.Grid.TileX(d.Pos.X), Sim.Grid.TileZ(d.Pos.Z)));
            }

            // Anel monumental de penhascos, árvores e cristais do bioma ao redor das 4 bordas da arena (sempre visível)
            SpawnPerimeterBorderCliffs(prefabCache, envKit, rng, size);

            // Enriquecimento visual com gate por IsPrimaryCitadel e checagem de sobreposição/deduplicação
            SpawnFactionPropsAndCampRings(creepRingPrefab, ruinPrefab, existingCreepRingPositions, hasRuinDecor);

            // Landmarks compartilhados AAA (Phase11_SharedArenas): altar do Dragão, arcos de checkpoint e nódulo triplo contestado
            SpawnSharedArenaLandmarks(prefabCache, envKit, rng, size);

            // Relés Táticos 3D (anu_relay_beacon com luz dinâmica por facção) + telegraph de Perigo de Bioma
            BuildRelayVisuals();
            BuildBiomeHazardTelegraphVisual();

            _fog = new SquadFogAndMinimap(Sim, Human, _groundTex, _world);
            _fog.OnPingSoundRequested += HandleMinimapPingSound;
            SpawnBiomeAmbientParticles(layoutKind, biome, palette, size);
            if (!_markerPrefabLoaded)
            {
                _cachedMarkerPrefab = Resources.Load<GameObject>(TnRtsCommandMarkerPath);
                _markerPrefabLoaded = true;
            }
            var markerPrefab = _cachedMarkerPrefab;
            if (markerPrefab != null)
            {
                _rallyMarker = Instantiate(markerPrefab, _world);
                _rallyMarker.name = "RallyMarker";
                foreach (var col in _rallyMarker.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
            }
            else
            {
                _rallyMarker = SquadVisualKit.CreateFallbackMeshObject("RallyMarker", _world, Vector3.zero, new Vector3(0.35f, 2.2f, 0.35f),
                    SquadVisualKit.Lit(SquadVisualKit.ExpeditionColor, 0f, 0.6f, SquadVisualKit.ExpeditionColor));
            }
            SetLayerRecursive(_rallyMarker, WorldLayer);
            _rallyMarker.SetActive(false);
        }

        private void HandleMinimapPingSound(Vector2 worldXZ)
        {
            _audio?.PlayMinimapPing();
        }

        private void SpawnBiomeAmbientParticles(SquadTheaterLayoutKind layout, PlanetBiome biome, SquadTheaterPalette palette, float worldSize)
        {
            if (_world == null) return;
            var go = new GameObject("BiomeAmbientParticles");
            go.transform.SetParent(_world, false);
            go.transform.position = new Vector3(worldSize * 0.5f, 4.5f, worldSize * 0.5f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);

            Color tint;
            float vy = 0.25f;
            if (Sim != null && Sim.ActiveHazardKind == SquadBiomeHazardKind.CryoStorm)
            {
                tint = new Color(0.70f, 0.96f, 1f, 0.56f);
                vy = -0.35f;
            }
            else switch (layout)
            {
                case SquadTheaterLayoutKind.CaldeiraVulcanica:
                    tint = new Color(1f, 0.45f, 0.16f, 0.55f);
                    vy = 0.75f;
                    break;
                case SquadTheaterLayoutKind.ArquipelagoAbissal:
                    tint = new Color(0.45f, 0.88f, 1f, 0.40f);
                    vy = 0.18f;
                    break;
                case SquadTheaterLayoutKind.LabirintoPrismas:
                    tint = new Color(0.76f, 0.92f, 1f, 0.50f);
                    vy = 0.10f;
                    break;
                case SquadTheaterLayoutKind.CanyonDunas:
                    tint = new Color(0.95f, 0.76f, 0.48f, 0.42f);
                    vy = -0.05f;
                    break;
                case SquadTheaterLayoutKind.CidadelaEclipse:
                    tint = new Color(0.92f, 0.28f, 0.52f, 0.48f);
                    vy = 0.45f;
                    break;
                default:
                    if (biome == PlanetBiome.Volcanic) { tint = new Color(1f, 0.45f, 0.16f, 0.55f); vy = 0.75f; }
                    else if (biome == PlanetBiome.Oceanic) { tint = new Color(0.45f, 0.88f, 1f, 0.40f); vy = 0.18f; }
                    else if (biome == PlanetBiome.Crystalline) { tint = new Color(0.76f, 0.92f, 1f, 0.50f); vy = 0.10f; }
                    else if (biome == PlanetBiome.Arid) { tint = new Color(0.95f, 0.76f, 0.48f, 0.42f); vy = -0.05f; }
                    else
                    {
                        Color crys = palette != null ? ToColor(palette.Crystal, 0.48f) : new Color(0.48f, 0.95f, 0.78f, 0.48f);
                        tint = crys;
                    }
                    break;
            }
            main.startColor = tint;

            var emission = ps.emission;
            emission.rateOverTime = 14f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(worldSize * 0.88f, 7f, worldSize * 0.88f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.55f);
            vel.y = new ParticleSystem.MinMaxCurve(vy * 0.5f, vy * 1.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.55f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                _ambientParticleMat = SquadVisualKit.CreateOwnedTransparent(Color.white, SquadVisualKit.GlowTexture, true, 12);
                psr.sharedMaterial = _ambientParticleMat;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
            SetLayerRecursive(go, WorldLayer);
            ps.Play();
        }

        private void SpawnPerimeterBorderCliffs(Dictionary<string, GameObject> prefabCache, BiomeEnvironmentKitPaths envKit, System.Random rng, float world)
        {
            var borderRoot = new GameObject("PerimeterBorderCliffs").transform;
            borderRoot.SetParent(_world, false);

            int countPerSide = Mathf.Clamp(Mathf.RoundToInt(world / 12.5f), 10, 18);
            int idx = 0;
            for (int side = 0; side < 4; side++)
            {
                for (int i = 0; i <= countPerSide; i++)
                {
                    float t = i / (float)countPerSide;
                    float along = Mathf.Lerp(-6f, world + 6f, t);
                    float outDist = Mathf.Lerp(2.4f, 11.5f, (float)rng.NextDouble());
                    float x, z;
                    switch (side)
                    {
                        case 0: x = along; z = -outDist; break;
                        case 1: x = along; z = world + outDist; break;
                        case 2: x = -outDist; z = along; break;
                        default: x = world + outDist; z = along; break;
                    }

                    double roll = rng.NextDouble();
                    bool isCorner = (i == 0 || i == countPerSide);
                    string[] pool = isCorner || roll < 0.60
                        ? envKit.Cliffs
                        : (roll < 0.84 ? envKit.Trees : (roll < 0.94 ? envKit.Rocks : envKit.Crystals));
                    var pf = PickPrefab(prefabCache, pool, rng, out string pickedPath);
                    if (pf == null) continue;

                    var go = Instantiate(pf, borderRoot);
                    SquadBattleModelVisuals.ApplyTexturesIfUntextured(go, pickedPath);
                    go.name = $"BorderProp_{side}_{++idx}";
                    foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    var targetPos = new Vector3(x, -0.55f, z);
                    go.transform.position = targetPos;
                    go.transform.rotation = Quaternion.Euler(
                        (float)(rng.NextDouble() - 0.5) * 14f,
                        (float)rng.NextDouble() * 360f,
                        (float)(rng.NextDouble() - 0.5) * 14f);
                    float targetH = isCorner
                        ? Mathf.Lerp(9.5f, 15.0f, (float)rng.NextDouble())
                        : (pool == envKit.Cliffs ? Mathf.Lerp(5.8f, 11.5f, (float)rng.NextDouble())
                        : (pool == envKit.Trees ? Mathf.Lerp(6.2f, 10.5f, (float)rng.NextDouble())
                        : Mathf.Lerp(3.2f, 6.4f, (float)rng.NextDouble())));
                    SquadVisualKit.FitToHeightAt(go.transform, targetPos, targetH);
                    SetLayerRecursive(go, WorldLayer);
                }
            }
        }

        private bool IsNearVoidBase(Vec2 pos)
        {
            if (ActiveMap == null) return false;
            return Vec2.SqrDistance(pos, ActiveMap.VoidStart) < Vec2.SqrDistance(pos, ActiveMap.ExpeditionStart);
        }

        private static string ResolveFactionDecorPath(string kind, bool isVoid)
        {
            switch (kind)
            {
                case "wall": return isVoid ? SquadVisualKit.ArchonWallStraightPath : SquadVisualKit.AnuWallStraightPath;
                case "wall_tower": return isVoid ? SquadVisualKit.ArchonWallTowerPath : SquadVisualKit.AnuWallCornerTowerPath;
                case "gate": return isVoid ? SquadVisualKit.ArchonDarkCitadelSpirePath : SquadVisualKit.AnuGatehousePath;
                case "bridge": return isVoid ? SquadVisualKit.ArchonBridgePath : SquadVisualKit.AnuBridgePath;
                case "banner": return isVoid ? SquadVisualKit.ArchonWarBannerPath : SquadVisualKit.AnuWarBannerPath;
                case "brazier": return isVoid ? SquadVisualKit.ArchonCrimsonBrazierPath : SquadVisualKit.AnuCrystalBrazierPath;
                case "statue": return isVoid ? SquadVisualKit.ArchonGuardianStatuePath : SquadVisualKit.AnuGuardianStatuePath;
                case "barricade": return isVoid ? SquadVisualKit.ArchonBarricadePath : SquadVisualKit.AnuBarricadePath;
                case "floor_tile": return isVoid ? SquadVisualKit.ArchonFloorTilePath : SquadVisualKit.AnuFloorTilePath;
                case "spire": return isVoid ? SquadVisualKit.ArchonDarkCitadelSpirePath : SquadVisualKit.AnuSpireTowerPath;
                case "shrine": return SquadVisualKit.AnuAstralShrinePath;
                default: return null;
            }
        }

        private static float DecorTargetHeight(string kind)
        {
            switch (kind)
            {
                case "wall": return 3.2f;
                case "wall_tower": return 5.2f;
                case "gate": return 5.4f;
                case "spire": return 6.2f;
                case "shrine": return 4.4f;
                case "statue": return 3.6f;
                case "banner": return 3.2f;
                case "brazier": return 2.1f;
                case "barricade": return 1.8f;
                case "bridge": return 2.2f;
                case "floor_tile": return 0.14f;
                default: return 2.6f;
            }
        }

        private GameObject SpawnDecorPrefab(GameObject prefab, string name, Vec2 pos, float yawDeg, float y, float targetHeight, float footprintMax = 0f, bool clampTopZero = false, string resourcePath = null)
        {
            var go = Instantiate(prefab, _decorRoot);
            if (!string.IsNullOrEmpty(resourcePath))
                SquadBattleModelVisuals.ApplyTexturesIfUntextured(go, resourcePath);
            go.name = name;
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
            go.transform.position = new Vector3(pos.X, y, pos.Z);
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            if (footprintMax > 0.1f)
            {
                if (targetHeight > 0.05f) SquadVisualKit.FitToFootprint(go.transform, footprintMax, targetHeight, clampTopZero: clampTopZero);
                else
                {
                    var rs = go.GetComponentsInChildren<Renderer>();
                    if (rs.Length > 0)
                    {
                        var b = rs[0].bounds;
                        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                        float k = footprintMax / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
                        go.transform.localScale *= k;
                    }
                }
                var rs2 = go.GetComponentsInChildren<Renderer>();
                if (rs2.Length > 0)
                {
                    var b2 = rs2[0].bounds;
                    for (int i = 1; i < rs2.Length; i++) b2.Encapsulate(rs2[i].bounds);
                    float dy = clampTopZero ? (y - b2.max.y) : (y - b2.min.y);
                    go.transform.position += new Vector3(pos.X - b2.center.x, dy, pos.Z - b2.center.z);
                }
                else
                {
                    go.transform.position = new Vector3(pos.X, y, pos.Z);
                }
            }
            else if (targetHeight > 0.05f)
            {
                SquadVisualKit.FitToHeightAt(go.transform, new Vector3(pos.X, y, pos.Z), targetHeight);
            }
            return go;
        }

        private bool IsDecorSlotBlocked(string kind, Vec2 pos, float clearRadius = 2.4f)
        {
            var p = new Vector2(pos.X, pos.Z);
            float effectiveClear = kind == "ruin" ? Mathf.Max(clearRadius, MinRuinDecorRadius) : clearRadius;
            // Evita duplicar portões, landmarks e props semelhantes já criados por SquadMapCatalog.Decor
            float dedupDist = kind == "gate" ? 16f
                : kind == "lane_arch" ? 14f
                : (kind == "boss_altar" || kind == "triple_node") ? 18f
                : kind == "ruin" ? Mathf.Max(4.2f, effectiveClear)
                : 4.2f;
            for (int i = 0; i < _placedDecor.Count; i++)
            {
                var pd = _placedDecor[i];
                if (pd.Kind == "floor_tile" || pd.Kind == "creep_ring") continue;
                float minD;
                if (pd.Kind == kind) minD = dedupDist;
                else if (pd.Kind == "ruin") minD = Mathf.Max(MinRuinDecorRadius + 1.0f, effectiveClear);
                else minD = Mathf.Max(2.6f, effectiveClear);
                if ((pd.Pos - p).sqrMagnitude < minD * minD)
                    return true;
            }
            if (Sim != null && Sim.Relays != null)
            {
                for (int i = 0; i < Sim.Relays.Count; i++)
                {
                    var r = Sim.Relays[i];
                    if (r == null) continue;
                    float relayClear = (kind == "lane_arch" || kind == "boss_altar")
                        ? Mathf.Max(2.5f, r.CaptureRadius * 0.75f)
                        : Mathf.Max(4.0f, r.CaptureRadius + effectiveClear);
                    var rp = new Vector2(r.Pos.X, r.Pos.Z);
                    if ((rp - p).sqrMagnitude < relayClear * relayClear)
                        return true;
                }
            }
            if (kind != "boss_altar" && kind != "creep_ring" && Sim != null && Sim.Camps != null)
            {
                for (int i = 0; i < Sim.Camps.Count; i++)
                {
                    var camp = Sim.Camps[i];
                    if (camp == null) continue;
                    float campClear = (camp.Level >= 8 ? 6.0f : 4.2f) + effectiveClear * 0.5f;
                    var cp = new Vector2(camp.Center.X, camp.Center.Z);
                    if ((cp - p).sqrMagnitude < campClear * campClear)
                        return true;
                }
            }
            if (Sim != null && Sim.Entities != null)
            {
                for (int i = 0; i < Sim.Entities.Count; i++)
                {
                    var e = Sim.Entities[i];
                    if (e == null || !e.Alive) continue;
                    if (e.IsBuilding)
                    {
                        float halfExtent = e.Footprint * SquadGrid.TileSize * 0.56f + effectiveClear;
                        if (Mathf.Abs(pos.X - e.Pos.X) < halfExtent && Mathf.Abs(pos.Z - e.Pos.Z) < halfExtent)
                            return true;
                    }
                    else if (e.IsResource)
                    {
                        float rDist = effectiveClear + (kind == "triple_node" ? 0.6f : 1.8f);
                        var ep = new Vector2(e.Pos.X, e.Pos.Z);
                        if ((ep - p).sqrMagnitude < rDist * rDist)
                            return true;
                    }
                }
            }
            return false;
        }

        private GameObject PlaceFactionPropSafe(string kind, string path, string name, Vec2 pos, float yaw, float targetH, Color? lightCol = null, float clearRadius = 2.2f, float y = 0f)
        {
            if (ActiveMap == null) return null;
            float world = ActiveMap.WorldSize;
            pos.X = Mathf.Clamp(pos.X, 4f, world - 4f);
            pos.Z = Mathf.Clamp(pos.Z, 4f, world - 4f);
            if (IsDecorSlotBlocked(kind, pos, clearRadius)) return null;
            var pf = Resources.Load<GameObject>(path);
            if (pf == null) return null;
            var go = SpawnDecorPrefab(pf, name, pos, yaw, y, targetH, resourcePath: path);
            if (lightCol.HasValue)
                AddLocalPointLight(go.transform, name + "_Light", new Vector3(0f, Mathf.Max(1.6f, targetH * 0.72f), 0f), lightCol.Value, 2.3f, 13.5f);
            SetLayerRecursive(go, WorldLayer);
            _placedDecor.Add((kind, new Vector2(pos.X, pos.Z)));
            _decor.Add((go, Sim.Grid.TileX(pos.X), Sim.Grid.TileZ(pos.Z)));
            return go;
        }

        private void TrySpawnAnuPerimeterProps()
        {
            if (_anuPerimeterPropsSpawned || ActiveMap == null || !HasBuiltPrimaryCitadel(Human))
                return;
            _anuPerimeterPropsSpawned = true;

            var a = ActiveMap.ExpeditionStart;
            Color anuGlow = new Color(0.36f, 0.88f, 1.00f);
            PlaceFactionPropSafe("wall", SquadVisualKit.AnuWallStraightPath, "AnuPerimeterWall_A", new Vec2(a.X - 18f, a.Z - 9f), 0f, 3.0f);
            PlaceFactionPropSafe("wall", SquadVisualKit.AnuWallStraightPath, "AnuPerimeterWall_B", new Vec2(a.X - 9f, a.Z - 18f), 90f, 3.0f);
            PlaceFactionPropSafe("wall_tower", SquadVisualKit.AnuWallCornerTowerPath, "AnuPerimeterTower_SW", new Vec2(a.X - 18f, a.Z - 18f), 45f, 5.0f);
            PlaceFactionPropSafe("gate", SquadVisualKit.AnuGatehousePath, "AnuBaseGate", new Vec2(a.X + 18f, a.Z + 18f), 45f, 5.2f);
            PlaceFactionPropSafe("statue", SquadVisualKit.AnuGuardianStatuePath, "AnuStatue_L", new Vec2(a.X + 13.5f, a.Z + 21.5f), 45f, 3.4f);
            PlaceFactionPropSafe("statue", SquadVisualKit.AnuGuardianStatuePath, "AnuStatue_R", new Vec2(a.X + 21.5f, a.Z + 13.5f), 45f, 3.4f);
            PlaceFactionPropSafe("brazier", SquadVisualKit.AnuCrystalBrazierPath, "AnuBrazier_L", new Vec2(a.X + 10.5f, a.Z + 19.5f), 0f, 2.0f, anuGlow);
            PlaceFactionPropSafe("brazier", SquadVisualKit.AnuCrystalBrazierPath, "AnuBrazier_R", new Vec2(a.X + 19.5f, a.Z + 10.5f), 0f, 2.0f, anuGlow);
            PlaceFactionPropSafe("banner", SquadVisualKit.AnuWarBannerPath, "AnuBanner_L", new Vec2(a.X - 15f, a.Z + 11f), 45f, 3.1f);
            PlaceFactionPropSafe("banner", SquadVisualKit.AnuWarBannerPath, "AnuBanner_R", new Vec2(a.X + 11f, a.Z - 15f), 45f, 3.1f);
            PlaceFactionPropSafe("barricade", SquadVisualKit.AnuBarricadePath, "AnuBarricade_1", new Vec2(a.X + 17f, a.Z + 11f), 45f, 1.7f);
            PlaceFactionPropSafe("spire", SquadVisualKit.AnuSpireTowerPath, "AnuSpireDecor", new Vec2(a.X - 17f, a.Z + 14f), 25f, 6.2f, anuGlow);
            PlaceFactionPropSafe("shrine", SquadVisualKit.AnuAstralShrinePath, "AnuShrineDecor", new Vec2(a.X + 14f, a.Z - 17f), 45f, 4.4f, anuGlow);
        }

        private void TrySpawnArchonPerimeterProps()
        {
            if (_archonPerimeterPropsSpawned || ActiveMap == null || !HasBuiltPrimaryCitadel(SquadFaction.Void))
                return;
            _archonPerimeterPropsSpawned = true;

            var v = ActiveMap.VoidStart;
            Color archonGlow = new Color(1.00f, 0.28f, 0.30f);
            Color voidViolet = new Color(0.75f, 0.36f, 1.00f);
            PlaceFactionPropSafe("wall", SquadVisualKit.ArchonWallStraightPath, "ArchonPerimeterWall_A", new Vec2(v.X + 18f, v.Z + 9f), 0f, 3.2f);
            PlaceFactionPropSafe("wall", SquadVisualKit.ArchonWallStraightPath, "ArchonPerimeterWall_B", new Vec2(v.X + 9f, v.Z + 18f), 90f, 3.2f);
            PlaceFactionPropSafe("wall_tower", SquadVisualKit.ArchonWallTowerPath, "ArchonPerimeterTower_NE", new Vec2(v.X + 18f, v.Z + 18f), 225f, 5.4f);
            PlaceFactionPropSafe("wall_tower", SquadVisualKit.ArchonWallTowerPath, "ArchonPerimeterTower_NW", new Vec2(v.X - 18f, v.Z + 18f), 135f, 4.8f);
            PlaceFactionPropSafe("wall_tower", SquadVisualKit.ArchonWallTowerPath, "ArchonPerimeterTower_SE", new Vec2(v.X + 18f, v.Z - 18f), 315f, 4.8f);
            PlaceFactionPropSafe("spire", SquadVisualKit.ArchonDarkCitadelSpirePath, "ArchonCitadelSpire_NE", new Vec2(v.X + 17f, v.Z - 14f), 225f, 6.6f, archonGlow);
            PlaceFactionPropSafe("statue", SquadVisualKit.ArchonGuardianStatuePath, "ArchonStatue_L", new Vec2(v.X - 13.5f, v.Z - 21.5f), 225f, 3.6f);
            PlaceFactionPropSafe("statue", SquadVisualKit.ArchonGuardianStatuePath, "ArchonStatue_R", new Vec2(v.X - 21.5f, v.Z - 13.5f), 225f, 3.6f);
            PlaceFactionPropSafe("brazier", SquadVisualKit.ArchonCrimsonBrazierPath, "ArchonBrazier_L", new Vec2(v.X - 10.5f, v.Z - 19.5f), 0f, 2.1f, archonGlow);
            PlaceFactionPropSafe("brazier", SquadVisualKit.ArchonCrimsonBrazierPath, "ArchonBrazier_R", new Vec2(v.X - 19.5f, v.Z - 10.5f), 0f, 2.1f, archonGlow);
            PlaceFactionPropSafe("banner", SquadVisualKit.ArchonWarBannerPath, "ArchonBanner_L", new Vec2(v.X + 15f, v.Z - 11f), 225f, 3.2f);
            PlaceFactionPropSafe("banner", SquadVisualKit.ArchonWarBannerPath, "ArchonBanner_R", new Vec2(v.X - 11f, v.Z + 15f), 225f, 3.2f);
            PlaceFactionPropSafe("barricade", SquadVisualKit.ArchonBarricadePath, "ArchonBarricade_1", new Vec2(v.X - 17f, v.Z - 11f), 225f, 1.8f);
            PlaceFactionPropSafe("barricade", SquadVisualKit.ArchonBarricadePath, "ArchonBarricade_2", new Vec2(v.X - 11f, v.Z - 17f), 225f, 1.8f);
            PlaceFactionPropSafe("spire", SquadVisualKit.ArchonDefenseTurretPath, "ArchonTurretDecor", new Vec2(v.X - 18f, v.Z + 12f), 210f, 4.4f);
            PlaceFactionPropSafe("gate", SquadVisualKit.ArchonCitadelPortalPath, "ArchonPortalDecor", new Vec2(v.X - 18f, v.Z - 18f), 225f, 5.2f);
            PlaceFactionPropSafe("brazier", SquadVisualKit.ArchonDockBeaconPath, "ArchonDockBeaconDecor", new Vec2(v.X - 11f, v.Z + 18f), 225f, 4.2f, voidViolet);
            PlaceFactionPropSafe("crystal", SquadVisualKit.ArchonCrimsonCrystalNodePath, "ArchonCrystalNode_L", new Vec2(v.X + 14f, v.Z - 6f), 40f, 2.8f, archonGlow, clearRadius: 2.2f);
            PlaceFactionPropSafe("crystal", SquadVisualKit.ArchonCrimsonCrystalNodePath, "ArchonCrystalNode_R", new Vec2(v.X - 6f, v.Z + 14f), 215f, 2.8f, archonGlow, clearRadius: 2.2f);
        }

        private void SpawnFactionPropsAndCampRings(GameObject creepRingPrefab, GameObject ruinPrefab, List<Vector2> existingRings, bool hasRuinDecor)
        {
            if (ActiveMap == null) return;
            float world = ActiveMap.WorldSize;

            // Aneis de acampamento em todos os CreepCamps ainda nao cobertos por SquadDecor
            if (creepRingPrefab != null && Sim != null && Sim.Camps != null)
            {
                for (int i = 0; i < Sim.Camps.Count; i++)
                {
                    var camp = Sim.Camps[i];
                    if (camp == null) continue;
                    bool alreadyPlaced = false;
                    for (int ri = 0; ri < existingRings.Count; ri++)
                    {
                        if ((existingRings[ri] - new Vector2(camp.Center.X, camp.Center.Z)).sqrMagnitude < 16f)
                        {
                            alreadyPlaced = true;
                            break;
                        }
                    }
                    if (alreadyPlaced) continue;
                    float ringSize = camp.Level >= 8 ? 10.5f : camp.Level >= 6 ? 8.2f : 6.4f;
                    var ringGo = SpawnDecorPrefab(creepRingPrefab, $"CreepCampRing_Camp{camp.Id}", camp.Center, i * 37f, 0.012f, 0f, ringSize, resourcePath: SquadVisualKit.PropCreepCampRingPath);
                    SetLayerRecursive(ringGo, WorldLayer);
                    _decor.Add((ringGo, Sim.Grid.TileX(camp.Center.X), Sim.Grid.TileZ(camp.Center.Z)));
                }
            }

            // Props perimetrais ANU e Arconde (ambos com gate por IsPrimaryCitadel e deduplicacao)
            TrySpawnAnuPerimeterProps();
            TrySpawnArchonPerimeterProps();

            if (!hasRuinDecor && ruinPrefab != null)
            {
                PlaceFactionPropSafe("ruin", SquadVisualKit.PropRuinedMonolithPath, "RuinedMonolith_MidW", new Vec2(world * 0.28f, world * 0.62f), 32f, 3.8f, clearRadius: 2.6f);
                PlaceFactionPropSafe("ruin", SquadVisualKit.PropRuinedMonolithPath, "RuinedMonolith_MidE", new Vec2(world * 0.72f, world * 0.38f), 215f, 3.8f, clearRadius: 2.6f);
            }
        }

        private void SpawnSharedArenaLandmarks(Dictionary<string, GameObject> prefabCache, BiomeEnvironmentKitPaths envKit, System.Random rng, float world)
        {
            if (ActiveMap == null || Sim == null) return;

            // 1. Altar do Dragão Cósmico no acampamento central do chefe
            Vec2 bossCenter = new Vec2(world * 0.5f, world * 0.5f);
            if (Sim.Camps != null && Sim.Camps.Count > 0)
            {
                SquadCreepCamp bestCamp = null;
                int bestLevel = int.MinValue;
                float bestDistSq = float.MaxValue;
                for (int i = 0; i < Sim.Camps.Count; i++)
                {
                    var c = Sim.Camps[i];
                    if (c == null) continue;
                    float dSq = Vec2.SqrDistance(c.Center, bossCenter);
                    if (c.Level > bestLevel || (c.Level == bestLevel && dSq < bestDistSq))
                    {
                        bestLevel = c.Level;
                        bestDistSq = dSq;
                        bestCamp = c;
                    }
                }
                if (bestCamp != null && bestDistSq <= (world * 0.20f) * (world * 0.20f))
                    bossCenter = bestCamp.Center;
            }
            if (!IsDecorSlotBlocked("boss_altar", bossCenter, 1.5f))
            {
                var altarPf = LoadPrefabCached(prefabCache, CqCosmicDragonAltarPath);
                GameObject altarGo;
                if (altarPf != null)
                {
                    altarGo = SpawnDecorPrefab(altarPf, "CosmicDragonAltar", bossCenter, 45f, -0.04f, 2.4f, 10.6f);
                }
                else
                {
                    altarGo = new GameObject("CosmicDragonAltar_Fallback");
                    altarGo.transform.SetParent(_decorRoot, false);
                    altarGo.transform.position = new Vector3(bossCenter.X, 0f, bossCenter.Z);
                    SquadVisualKit.CreateFallbackMeshObject("Dais", altarGo.transform, new Vector3(0f, 0.12f, 0f), new Vector3(7.6f, 0.24f, 7.6f),
                        SquadVisualKit.Lit(new Color(0.18f, 0.20f, 0.26f), 0.25f, 0.45f));
                    SquadVisualKit.GroundQuad("SigilRing", altarGo.transform, 10.2f,
                        SquadVisualKit.Transparent(new Color(0.35f, 0.88f, 1f, 0.55f), SquadVisualKit.RingTexture, true, 6), 0.02f);
                }
                AddLocalPointLight(altarGo.transform, "CosmicDragonAltar_Light", new Vector3(0f, 2.8f, 0f), new Color(0.38f, 0.88f, 1f), 2.1f, 14f);
                SetLayerRecursive(altarGo, WorldLayer);
                _placedDecor.Add(("boss_altar", new Vector2(bossCenter.X, bossCenter.Z)));
                _decor.Add((altarGo, Sim.Grid.TileX(bossCenter.X), Sim.Grid.TileZ(bossCenter.Z)));
            }

            // 2. Arcos de checkpoint nas 3 rotas (Top / Mid / Bot) orientados pela tangente da lane
            var archPf = LoadPrefabCached(prefabCache, CqLaneCheckpointArchPath);
            void TrySpawnLaneArch(string archName, Vec2 pos, Vec2 dir)
            {
                pos.X = Mathf.Clamp(pos.X, 8f, world - 8f);
                pos.Z = Mathf.Clamp(pos.Z, 8f, world - 8f);
                if (IsDecorSlotBlocked("lane_arch", pos, 3.2f)) return;
                float yaw = dir.SqrLength > 0.001f ? Mathf.Atan2(dir.X, dir.Z) * Mathf.Rad2Deg : 0f;
                GameObject archGo;
                if (archPf != null)
                {
                    archGo = SpawnDecorPrefab(archPf, archName, pos, yaw, 0f, 5.2f, 9.2f);
                }
                else
                {
                    archGo = new GameObject(archName + "_Fallback");
                    archGo.transform.SetParent(_decorRoot, false);
                    archGo.transform.position = new Vector3(pos.X, 0f, pos.Z);
                    archGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    var stoneMat = SquadVisualKit.Lit(new Color(0.24f, 0.26f, 0.32f), 0.22f, 0.35f);
                    SquadVisualKit.CreateFallbackMeshObject("PillarL", archGo.transform, new Vector3(-3.8f, 2.2f, 0f), new Vector3(0.9f, 4.4f, 0.9f), stoneMat);
                    SquadVisualKit.CreateFallbackMeshObject("PillarR", archGo.transform, new Vector3(3.8f, 2.2f, 0f), new Vector3(0.9f, 4.4f, 0.9f), stoneMat);
                    SquadVisualKit.CreateFallbackMeshObject("Lintel", archGo.transform, new Vector3(0f, 4.5f, 0f), new Vector3(8.8f, 0.7f, 1.0f), stoneMat);
                }
                SetLayerRecursive(archGo, WorldLayer);
                _placedDecor.Add(("lane_arch", new Vector2(pos.X, pos.Z)));
                _decor.Add((archGo, Sim.Grid.TileX(pos.X), Sim.Grid.TileZ(pos.Z)));
            }

            var topWps = SquadLaneWaveSystem.GetWaypoints(ActiveMap, SquadLaneId.Top, SquadFaction.Expedition);
            if (topWps != null && topWps.Length >= 4)
                TrySpawnLaneArch("LaneCheckpointArch_Top", topWps[2], topWps[3] - topWps[1]);

            var botWps = SquadLaneWaveSystem.GetWaypoints(ActiveMap, SquadLaneId.Bot, SquadFaction.Expedition);
            if (botWps != null && botWps.Length >= 4)
                TrySpawnLaneArch("LaneCheckpointArch_Bot", botWps[2], botWps[3] - botWps[1]);

            var midWps = SquadLaneWaveSystem.GetWaypoints(ActiveMap, SquadLaneId.Mid, SquadFaction.Expedition);
            if (midWps != null && midWps.Length >= 4)
            {
                Vec2 midDir = midWps[3] - midWps[1];
                TrySpawnLaneArch("LaneCheckpointArch_MidW", Vec2.Lerp(midWps[1], midWps[2], 0.45f), midDir);
                TrySpawnLaneArch("LaneCheckpointArch_MidE", Vec2.Lerp(midWps[3], midWps[2], 0.45f), midDir);
            }

            // 3. Monumento triplo de recursos nas expansões disputadas (apenas quando houver cluster real)
            if (Sim.IsPlanetaryConquestMode)
            {
                var triplePf = LoadPrefabCached(prefabCache, CqTripleResourceNodePath);
                var layoutKind = Sim.ActiveTheater != null ? Sim.ActiveTheater.LayoutKind : SquadTheaterLayoutKind.FendaDeAurora;
                float cOff = layoutKind == SquadTheaterLayoutKind.CidadelaEclipse ? 42f : 36f;
                Vec2[] contestedPositions =
                {
                    new Vec2(cOff, world - cOff),
                    new Vec2(world - cOff, cOff)
                };
                for (int ci = 0; ci < contestedPositions.Length; ci++)
                {
                    Vec2 cPos = contestedPositions[ci];
                    if (!HasNearbyResourceCluster(cPos, 12f)) continue;
                    if (IsDecorSlotBlocked("triple_node", cPos, 2.0f)) continue;
                    string nodeName = ci == 0 ? "TripleResourceNode_NW" : "TripleResourceNode_SE";
                    float yaw = ci == 0 ? 45f : 225f;
                    GameObject nodeGo;
                    if (triplePf != null)
                    {
                        nodeGo = SpawnDecorPrefab(triplePf, nodeName, cPos, yaw, 0f, 3.6f, 4.8f);
                    }
                    else
                    {
                        nodeGo = new GameObject(nodeName + "_Fallback");
                        nodeGo.transform.SetParent(_decorRoot, false);
                        nodeGo.transform.position = new Vector3(cPos.X, 0f, cPos.Z);
                        nodeGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                        SquadVisualKit.CreateFallbackMeshObject("CrystalMin", nodeGo.transform, new Vector3(-1.0f, 1.4f, 0f), new Vector3(0.8f, 2.8f, 0.8f),
                            SquadVisualKit.Lit(new Color(0.28f, 0.90f, 1f), 0.1f, 0.75f, new Color(0.18f, 0.65f, 0.95f)));
                        SquadVisualKit.CreateFallbackMeshObject("CrystalMet", nodeGo.transform, new Vector3(1.0f, 1.2f, 0.4f), new Vector3(0.75f, 2.4f, 0.75f),
                            SquadVisualKit.Lit(new Color(0.72f, 0.80f, 0.92f), 0.75f, 0.65f));
                        SquadVisualKit.CreateFallbackMeshObject("CrystalOrg", nodeGo.transform, new Vector3(0f, 1.3f, -1.0f), new Vector3(0.8f, 2.6f, 0.8f),
                            SquadVisualKit.Lit(new Color(0.32f, 0.95f, 0.56f), 0.1f, 0.65f, new Color(0.18f, 0.65f, 0.36f)));
                    }
                    AddLocalPointLight(nodeGo.transform, nodeName + "_Light", new Vector3(0f, 2.4f, 0f), new Color(0.42f, 0.96f, 0.78f), 1.9f, 11.5f);
                    SetLayerRecursive(nodeGo, WorldLayer);
                    _placedDecor.Add(("triple_node", new Vector2(cPos.X, cPos.Z)));
                    _decor.Add((nodeGo, Sim.Grid.TileX(cPos.X), Sim.Grid.TileZ(cPos.Z)));
                }
            }
        }

        private bool HasNearbyResourceCluster(Vec2 center, float radius)
        {
            if (Sim == null || Sim.Entities == null) return false;
            float rSq = radius * radius;
            bool hasMin = false, hasMet = false, hasOrg = false;
            for (int i = 0; i < Sim.Entities.Count; i++)
            {
                var e = Sim.Entities[i];
                if (e == null || !e.Alive || !e.IsResource) continue;
                if (Vec2.SqrDistance(e.Pos, center) > rSq) continue;
                if (e.ResourceType == PlanetResourceType.Minerals) hasMin = true;
                else if (e.ResourceType == PlanetResourceType.Metals) hasMet = true;
                else if (e.ResourceType == PlanetResourceType.OrganicMatter) hasOrg = true;
                if (hasMin && hasMet && hasOrg) return true;
            }
            return hasMin && (hasMet || hasOrg);
        }

        private void BuildRelayVisuals()
        {
            _relayVisuals.Clear();
            if (Sim == null || Sim.Relays == null || Sim.Relays.Count == 0) return;
            var relayBeaconPrefab = Resources.Load<GameObject>(SquadVisualKit.AnuRelayBeaconPath);
            var pillarPrefab = relayBeaconPrefab ?? Resources.Load<GameObject>(TnRtsAscensionPillarPath);
            var crystalPrefab = Resources.Load<GameObject>("Models/Props/CrystalCluster");
            for (int i = 0; i < Sim.Relays.Count; i++)
            {
                var r = Sim.Relays[i];
                var root = new GameObject($"ControlRelay_{r.Id}");
                root.transform.SetParent(_world, false);
                root.transform.position = ToWorld(r.Pos);

                Color neutralCol = new Color(1f, 0.82f, 0.28f, 1f);
                bool preserveMaterials = pillarPrefab != null || crystalPrefab != null;
                Material pillarMat = preserveMaterials ? null : new Material(SquadVisualKit.Lit(neutralCol, 0.25f, 0.85f, neutralCol * 1.4f)) { name = $"RelayPillar_{r.Id}" };
                GameObject pillarGo;
                if (pillarPrefab != null)
                {
                    string pillarPath = relayBeaconPrefab != null ? SquadVisualKit.AnuRelayBeaconPath : TnRtsAscensionPillarPath;
                    pillarGo = Instantiate(pillarPrefab, root.transform);
                    SquadBattleModelVisuals.ApplyTexturesIfUntextured(pillarGo, pillarPath);
                    pillarGo.name = relayBeaconPrefab != null ? "AnuRelayBeacon" : "RelayPillar";
                    foreach (var col in pillarGo.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    SquadVisualKit.FitToHeight(pillarGo.transform, 4.4f);
                }
                else if (crystalPrefab != null)
                {
                    pillarGo = Instantiate(crystalPrefab, root.transform);
                    pillarGo.name = "RelayCrystal";
                    foreach (var col in pillarGo.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    SquadVisualKit.FitToHeight(pillarGo.transform, 3.6f);
                }
                else
                {
                    pillarGo = SquadVisualKit.CreateFallbackMeshObject("RelayCore", root.transform, Vector3.zero, new Vector3(1.1f, 3.8f, 1.1f), pillarMat);
                }

                if (!preserveMaterials)
                {
                    var renderersFb = pillarGo.GetComponentsInChildren<MeshRenderer>(true);
                    for (int ri = 0; ri < renderersFb.Length; ri++)
                    {
                        if (renderersFb[ri] == null) continue;
                        int slots = Math.Max(1, renderersFb[ri].sharedMaterials != null ? renderersFb[ri].sharedMaterials.Length : 1);
                        var mats = new Material[slots];
                        for (int si = 0; si < slots; si++) mats[si] = pillarMat;
                        renderersFb[ri].sharedMaterials = mats;
                    }
                }
                var renderers = pillarGo.GetComponentsInChildren<MeshRenderer>(true);
                int[][] glowSlots = new int[renderers.Length][];
                if (preserveMaterials)
                {
                    var slotBuf = new List<int>(4);
                    for (int ri = 0; ri < renderers.Length; ri++)
                    {
                        slotBuf.Clear();
                        var mr = renderers[ri];
                        var sharedMats = mr != null ? mr.sharedMaterials : null;
                        if (sharedMats != null)
                        {
                            for (int si = 0; si < sharedMats.Length; si++)
                            {
                                var sm = sharedMats[si];
                                if (sm == null || string.IsNullOrEmpty(sm.name)) continue;
                                string nm = sm.name.ToLowerInvariant();
                                if (nm.Contains("glow") || nm.Contains("emis") || nm.Contains("crystal") || nm.Contains("energy") || nm.Contains("core") || nm.Contains("light") || nm.Contains("neon"))
                                    slotBuf.Add(si);
                            }
                        }
                        glowSlots[ri] = slotBuf.Count > 0 ? slotBuf.ToArray() : Array.Empty<int>();
                    }
                }

                float diameter = Mathf.Max(4f, r.CaptureRadius * 2f);
                var ringMat = SquadVisualKit.CreateOwnedTransparent(new Color(neutralCol.r, neutralCol.g, neutralCol.b, 0.65f), SquadVisualKit.RingTexture, true, 12);
                var ringGo = SquadVisualKit.GroundQuad("CaptureZoneRing", root.transform, diameter, ringMat, 0.045f);
                var progMat = SquadVisualKit.CreateOwnedTransparent(new Color(neutralCol.r, neutralCol.g, neutralCol.b, 0.90f), SquadVisualKit.RingTexture, true, 13);
                var progGo = SquadVisualKit.GroundQuad("CaptureProgressRing", root.transform, 1f, progMat, 0.055f);
                progGo.transform.localScale = new Vector3(2f, 2f, 1f);
                var beaconLight = AddLocalPointLight(root.transform, $"RelayLight_{r.Id}", new Vector3(0f, 3.4f, 0f), neutralCol, 2.8f, 17f, countTowardDecorBudget: false);

                SetLayerRecursive(root, WorldLayer);
                _relayVisuals.Add(new RelayVisual
                {
                    RelayId = r.Id,
                    Root = root,
                    PillarRenderers = renderers,
                    GlowSlotIndices = glowSlots,
                    RingRenderer = ringGo.GetComponent<MeshRenderer>(),
                    ProgressRenderer = progGo.GetComponent<MeshRenderer>(),
                    ProgressTransform = progGo.transform,
                    BeaconLight = beaconLight,
                    PillarMat = pillarMat,
                    RingMat = ringMat,
                    ProgressMat = progMat,
                    PreserveMaterials = preserveMaterials,
                    RelayMpb = new MaterialPropertyBlock()
                });
            }
        }

        private void BuildBiomeHazardTelegraphVisual()
        {
            if (_hazardTelegraphMat != null)
                SquadVisualKit.SafeDestroy(_hazardTelegraphMat);
            _hazardTelegraphMat = SquadVisualKit.CreateOwnedTransparent(new Color(1f, 0.42f, 0.16f, 0.85f), SquadVisualKit.RingTexture, true, 16);
            for (int i = 0; i < _hazardTelegraphs.Count; i++)
            {
                if (_hazardTelegraphs[i].Go != null) SquadVisualKit.SafeDestroy(_hazardTelegraphs[i].Go);
            }
            _hazardTelegraphs.Clear();
            EnsureHazardTelegraphSlot(0);
        }

        private HazardTelegraphVisual EnsureHazardTelegraphSlot(int index)
        {
            while (_hazardTelegraphs.Count <= index)
            {
                var go = SquadVisualKit.GroundQuad("BiomeHazardTelegraph_" + _hazardTelegraphs.Count, _fxRoot, 1f, _hazardTelegraphMat, 0.075f);
                SetLayerRecursive(go, WorldLayer);
                go.SetActive(false);
                _hazardTelegraphs.Add(new HazardTelegraphVisual
                {
                    Go = go,
                    Renderer = go.GetComponent<MeshRenderer>()
                });
            }
            return _hazardTelegraphs[index];
        }

        private bool IsHazardPointVisibleInFog(Vec2 pos)
        {
            if (Sim == null || !Sim.FogEnabled || Sim.Fog == null || Sim.Grid == null) return true;
            return Sim.Fog.IsVisible(Human, Sim.Grid.TileX(pos.X), Sim.Grid.TileZ(pos.Z));
        }

        private void SyncRelayVisuals(float dt)
        {
            if (Sim == null || Sim.Relays == null) return;
            for (int i = 0; i < _relayVisuals.Count; i++)
            {
                var rv = _relayVisuals[i];
                SquadControlRelay relay = null;
                for (int ri = 0; ri < Sim.Relays.Count; ri++)
                {
                    if (Sim.Relays[ri].Id == rv.RelayId) { relay = Sim.Relays[ri]; break; }
                }
                if (relay == null || rv.Root == null) continue;

                Color targetCol;
                if (relay.Contested) targetCol = new Color(1f, 0.86f, 0.25f, 1f);
                else if (relay.Owner == Human) targetCol = new Color(0.28f, 1f, 0.72f, 1f);
                else if (relay.Owner != SquadFaction.Neutral) targetCol = new Color(1f, 0.24f, 0.36f, 1f);
                else if (relay.CapturingFaction == Human) targetCol = Color.Lerp(new Color(1f, 0.82f, 0.28f, 1f), new Color(0.28f, 1f, 0.72f, 1f), relay.CaptureProgress01);
                else if (relay.CapturingFaction != SquadFaction.Neutral) targetCol = Color.Lerp(new Color(1f, 0.82f, 0.28f, 1f), new Color(1f, 0.24f, 0.36f, 1f), relay.CaptureProgress01);
                else targetCol = new Color(1f, 0.82f, 0.28f, 1f);

                if (rv.PreserveMaterials && rv.PillarRenderers != null)
                {
                    if (rv.RelayMpb == null) rv.RelayMpb = new MaterialPropertyBlock();
                    Color emis = targetCol * (relay.Contested ? 0.85f : 0.45f);
                    Color slotEmis = targetCol * (relay.Contested ? 2.2f : 1.35f);
                    for (int ri = 0; ri < rv.PillarRenderers.Length; ri++)
                    {
                        var mr = rv.PillarRenderers[ri];
                        if (mr == null) continue;
                        var slots = rv.GlowSlotIndices != null && ri < rv.GlowSlotIndices.Length ? rv.GlowSlotIndices[ri] : null;
                        if (slots != null && slots.Length > 0)
                        {
                            for (int gi = 0; gi < slots.Length; gi++)
                            {
                                int si = slots[gi];
                                mr.GetPropertyBlock(rv.RelayMpb, si);
                                rv.RelayMpb.SetColor("_EmissionColor", slotEmis);
                                mr.SetPropertyBlock(rv.RelayMpb, si);
                            }
                        }
                        else
                        {
                            mr.GetPropertyBlock(rv.RelayMpb);
                            rv.RelayMpb.SetColor("_EmissionColor", emis);
                            mr.SetPropertyBlock(rv.RelayMpb);
                        }
                    }
                }
                else if (rv.PillarMat != null)
                {
                    rv.PillarMat.SetColor("_BaseColor", targetCol);
                    if (rv.PillarMat.HasProperty("_EmissionColor"))
                        rv.PillarMat.SetColor("_EmissionColor", targetCol * (relay.Contested ? 2.4f : 1.5f));
                }
                rv.RingMat.SetColor("_BaseColor", new Color(targetCol.r, targetCol.g, targetCol.b, relay.Contested ? 0.90f : 0.62f));
                rv.ProgressMat.SetColor("_BaseColor", new Color(targetCol.r, targetCol.g, targetCol.b, 0.92f));
                if (rv.BeaconLight != null)
                {
                    rv.BeaconLight.color = targetCol;
                    rv.BeaconLight.intensity = relay.Contested
                        ? 3.2f + 0.9f * Mathf.Abs(Mathf.Sin(_fxAnimTime * 8f))
                        : (relay.Owner != SquadFaction.Neutral ? 3.1f : 2.5f);
                }

                float progDiameter = Mathf.Lerp(2.4f, Mathf.Max(4f, relay.CaptureRadius * 2f), Mathf.Clamp01(relay.CaptureProgress01));
                float pulse = relay.Contested ? (1f + 0.08f * Mathf.Sin(_fxAnimTime * 10f)) : 1f;
                rv.ProgressTransform.localScale = new Vector3(progDiameter * pulse, progDiameter * pulse, 1f);
            }
        }

        private void RenderHazardTelegraphSlot(int slotIdx, SquadBiomeHazardKind kind, Vec2 pos, float radius, float remaining, float total)
        {
            if (slotIdx < 0 || slotIdx >= MaxConcurrentHazardTelegraphs) return;
            var vis = EnsureHazardTelegraphSlot(slotIdx);
            if (vis.Go == null) return;
            bool visible = kind != SquadBiomeHazardKind.None && IsHazardPointVisibleInFog(pos);
            if (vis.Go.activeSelf != visible) vis.Go.SetActive(visible);
            if (!visible) return;

            vis.Go.transform.position = new Vector3(pos.X, 0.075f + slotIdx * 0.002f, pos.Z);
            float t = total > 0.01f ? 1f - Mathf.Clamp01(remaining / total) : 0.5f;
            float size = Mathf.Max(3f, radius * 2f) * Mathf.Lerp(0.85f, 1.08f, t);
            vis.Go.transform.localScale = new Vector3(size, size, 1f);
            Color hc = HazardColor(kind);
            float alpha = 0.55f + 0.40f * Mathf.Abs(Mathf.Sin(_fxAnimTime * 9f + slotIdx * 1.1f));
            ApplyFxAlpha(vis.Renderer, hc, alpha);
        }

        private void SyncBiomeHazardVisual(float dt)
        {
            if (Sim == null || _fxRoot == null) return;
            if (_hazardTelegraphMat == null) BuildBiomeHazardTelegraphVisual();

            int activeCount = 0;
            var telegraphs = Sim.ActiveBiomeHazardTelegraphs;
            if (telegraphs != null && telegraphs.Count > 0)
            {
                int limit = Mathf.Min(telegraphs.Count, MaxConcurrentHazardTelegraphs);
                for (int i = 0; i < limit; i++)
                {
                    var h = telegraphs[i];
                    if (h == null || h.Kind == SquadBiomeHazardKind.None) continue;
                    RenderHazardTelegraphSlot(activeCount++, h.Kind, h.Pos, h.Radius, h.Remaining, h.Total);
                }
            }
            else if (Sim.BiomeHazardTelegraphActive && Sim.ActiveHazardKind != SquadBiomeHazardKind.None)
            {
                RenderHazardTelegraphSlot(
                    activeCount++,
                    Sim.ActiveHazardKind,
                    Sim.BiomeHazardTelegraphPos,
                    Sim.ActiveHazardRadius,
                    Sim.BiomeHazardTelegraphRemaining,
                    Sim.BiomeHazardTelegraphTotal);
            }

            for (int i = activeCount; i < _hazardTelegraphs.Count; i++)
            {
                if (_hazardTelegraphs[i].Go != null && _hazardTelegraphs[i].Go.activeSelf)
                    _hazardTelegraphs[i].Go.SetActive(false);
            }
        }

        private static Color HazardColor(SquadBiomeHazardKind kind)
        {
            switch (kind)
            {
                case SquadBiomeHazardKind.MagmaPulse: return new Color(1f, 0.36f, 0.12f, 1f);
                case SquadBiomeHazardKind.IonicTide: return new Color(0.28f, 0.90f, 1f, 1f);
                case SquadBiomeHazardKind.SporeStorm: return new Color(0.42f, 0.96f, 0.36f, 1f);
                case SquadBiomeHazardKind.AetherFissure: return new Color(0.82f, 0.46f, 1f, 1f);
                case SquadBiomeHazardKind.CryoStorm: return new Color(0.70f, 0.96f, 1f, 1f);
                default: return new Color(1f, 0.65f, 0.25f, 1f);
            }
        }

        private static string BiomeHazardTelegraphMessage(SquadBiomeHazardKind kind)
        {
            switch (kind)
            {
                case SquadBiomeHazardKind.MagmaPulse:
                    return ConquestLocalization.T("hazard.magma_pulse", "[PERIGO DE BIOMA] Pulso de Magma iminente! Afaste suas unidades.", "[BIOME HAZARD] Magma Pulse incoming! Move units clear.");
                case SquadBiomeHazardKind.IonicTide:
                    return ConquestLocalization.T("hazard.ionic_tide", "[PERIGO DE BIOMA] Maré Iônica iminente! Afaste suas unidades.", "[BIOME HAZARD] Ionic Tide incoming! Move units clear.");
                case SquadBiomeHazardKind.SporeStorm:
                    return ConquestLocalization.T("hazard.spore_storm", "[PERIGO DE BIOMA] Tempestade de Esporos iminente! Afaste suas unidades.", "[BIOME HAZARD] Spore Storm incoming! Move units clear.");
                case SquadBiomeHazardKind.AetherFissure:
                    return ConquestLocalization.T("hazard.aether_fissure", "[PERIGO DE BIOMA] Fissura de Éter iminente! Afaste suas unidades.", "[BIOME HAZARD] Aether Fissure incoming! Move units clear.");
                case SquadBiomeHazardKind.CryoStorm:
                    return T7(
                        "hazard.cryo_storm",
                        "[BIOME HAZARD] Cryo Storm incoming! Move units clear.",
                        "[PERIGO DE BIOMA] Tempestade Criogênica iminente! Afaste suas unidades.",
                        "[PERIGO DE BIOMA] Tempestade Criogénica iminente! Afaste as suas unidades.",
                        "[生态危险] 低温风暴即将来袭！请撤离单位。",
                        "[DANGER DE BIOME] Tempête cryogénique imminente ! Éloignez vos unités.",
                        "[BIOM-GEFAHR] Kryosturm steht bevor! Einheiten in Sicherheit bringen.",
                        "[خطر بيئي] عاصفة جليدية قادمة! أبعد وحداتك فورًا.");
                default:
                    return ConquestLocalization.T("hazard.anomaly", "[PERIGO DE BIOMA] Anomalia iminente! Afaste suas unidades.", "[BIOME HAZARD] Anomaly incoming! Move units clear.");
            }
        }

        private void SpawnRtsLaneFlagstones()
        {
            var anuFloor = Resources.Load<GameObject>(SquadVisualKit.AnuFloorTilePath);
            var archonFloor = Resources.Load<GameObject>(SquadVisualKit.ArchonFloorTilePath);
            var anuBridge = Resources.Load<GameObject>(SquadVisualKit.AnuBridgePath);
            var archonBridge = Resources.Load<GameObject>(SquadVisualKit.ArchonBridgePath);
            var lanePrefab = Resources.Load<GameObject>(TnRtsLaneTilePath);
            if ((anuFloor == null && archonFloor == null && lanePrefab == null) || ActiveMap == null) return;

            var laneRoot = new GameObject("RtsLaneFlagstones").transform;
            laneRoot.SetParent(_world, false);
            float world = ActiveMap.WorldSize;
            var a = ActiveMap.ExpeditionStart;
            var b = ActiveMap.VoidStart;
            var waypoints = new[]
            {
                new Vector3(a.X, 0f, a.Z),
                new Vector3(b.X, 0f, b.Z),
                new Vector3(world * 0.5f, 0f, world * 0.5f),
                new Vector3(Mathf.Lerp(a.X, b.X, 0.25f), 0f, Mathf.Lerp(a.Z, b.Z, 0.25f)),
                new Vector3(Mathf.Lerp(a.X, b.X, 0.75f), 0f, Mathf.Lerp(a.Z, b.Z, 0.75f)),
                new Vector3(world * 0.18f, 0f, world * 0.78f),
                new Vector3(world * 0.78f, 0f, world * 0.18f),
            };
            for (int i = 0; i < waypoints.Length; i++)
            {
                bool voidSide = IsNearVoidBase(new Vec2(waypoints[i].x, waypoints[i].z));
                var chosen = voidSide ? (archonFloor ?? lanePrefab) : (anuFloor ?? lanePrefab);
                string chosenPath = voidSide
                    ? (archonFloor != null ? SquadVisualKit.ArchonFloorTilePath : TnRtsLaneTilePath)
                    : (anuFloor != null ? SquadVisualKit.AnuFloorTilePath : TnRtsLaneTilePath);
                if (chosen == null) continue;
                var tile = Instantiate(chosen, laneRoot);
                SquadBattleModelVisuals.ApplyTexturesIfUntextured(tile, chosenPath);
                tile.name = "LaneFlagstone_" + i;
                foreach (var col in tile.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                tile.transform.rotation = Quaternion.Euler(0f, i < 5 ? 45f : 0f, 0f);
                SquadVisualKit.FitToFootprint(tile.transform, 7.2f, 0.14f, clampTopZero: true);
                var rs = tile.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var tb = rs[0].bounds;
                    for (int ri = 1; ri < rs.Length; ri++) tb.Encapsulate(rs[ri].bounds);
                    // Topo rigorosamente em Y = -0.002m (acima do Ground -0.008m e abaixo de Y=0.00m / anéis / GhostTile)
                    tile.transform.position += new Vector3(waypoints[i].x - tb.center.x, -0.002f - tb.max.y, waypoints[i].z - tb.center.z);
                }
                else
                {
                    tile.transform.position = new Vector3(waypoints[i].x, -0.002f, waypoints[i].z);
                }
                SetLayerRecursive(tile, WorldLayer);
            }

            // Pontes ANU e Arconde em escala RTS realista (11.5m x 2.2m) sobre cruzamentos diagonais
            void SpawnLaneBridge(GameObject bridgePrefab, string bridgePath, string brName, Vector3 wp)
            {
                if (bridgePrefab == null) return;
                var br = Instantiate(bridgePrefab, laneRoot);
                SquadBattleModelVisuals.ApplyTexturesIfUntextured(br, bridgePath);
                br.name = brName;
                foreach (var col in br.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                br.transform.rotation = Quaternion.Euler(0f, 45f + 90f, 0f);
                SquadVisualKit.FitToFootprint(br.transform, 11.5f, 2.2f, clampTopZero: false);
                var rs = br.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var bb = rs[0].bounds;
                    for (int ri = 1; ri < rs.Length; ri++) bb.Encapsulate(rs[ri].bounds);
                    br.transform.position += new Vector3(wp.x - bb.center.x, -0.05f - bb.min.y, wp.z - bb.center.z);
                }
                else
                {
                    br.transform.position = new Vector3(wp.x, -0.05f, wp.z);
                }
                SetLayerRecursive(br, WorldLayer);
            }

            SpawnLaneBridge(anuBridge, SquadVisualKit.AnuBridgePath, "AnuLaneBridge", new Vector3(Mathf.Lerp(a.X, b.X, 0.34f), 0f, Mathf.Lerp(a.Z, b.Z, 0.34f)));
            SpawnLaneBridge(archonBridge, SquadVisualKit.ArchonBridgePath, "ArchonLaneBridge", new Vector3(Mathf.Lerp(a.X, b.X, 0.66f), 0f, Mathf.Lerp(a.Z, b.Z, 0.66f)));
        }

        private Texture2D BuildGroundTextureSafe(Texture2D custom, out bool ownsTexture)
        {
            if (custom != null && custom.isReadable)
            {
                ownsTexture = false;
                return custom;
            }
            return SquadVisualKit.BuildGroundTexture(Sim, ActiveMap, 1024, out ownsTexture);
        }

        private SquadEntityView EnsureView(SquadEntity e)
        {
            if (e == null || _views.ContainsKey(e.Id)) return null;
            bool nearVoid = e.IsResource && IsNearVoidBase(e.Pos);
            var v = SquadEntityView.Create(e, _unitsRoot, nearVoid);
            v.SetViewerFaction(Human);
            if (v.Anim != null) v.Anim.UseUnscaledTime = true;
            if (e.IsBuilding && e.IsPrimaryCitadel)
            {
                Color cCol = e.Faction == SquadFaction.Void
                    ? new Color(0.96f, 0.26f, 0.42f)
                    : new Color(0.38f, 0.86f, 1.00f);
                AddLocalPointLight(v.transform, "CitadelLandmarkLight", new Vector3(0f, 5.8f, 0f), cCol, 3.1f, 24f, countTowardDecorBudget: false);
            }
            SetLayerRecursive(v.gameObject, WorldLayer);
            _views[e.Id] = v;
            return v;
        }

        // ── Loop ─────────────────────────────────────────────────────

        private void Update()
        {
            if (Sim == null) return;
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            bool extModalOpen = IsExternalModalOpen();
            bool paused = AnyModalOpen || IsUserPaused || _ended;
            if (_lastAudioPaused != paused)
            {
                _lastAudioPaused = paused;
                _audio?.SetPaused(paused);
            }
            if (_simOverride != null)
            {
                _simOverride.Paused = paused;
                _frameEventsOverride.Clear();
                if (!paused)
                {
                    _simAccumulator += dt * SimTimeScale;
                    int maxSteps = Mathf.Clamp(Mathf.CeilToInt(12f * SimTimeScale), 12, 36);
                    int guard = 0;
                    while (_simAccumulator >= SquadBattleSim.FixedStep && guard++ < maxSteps)
                    {
                        _simAccumulator -= SquadBattleSim.FixedStep;
                        _simOverride.Tick(SquadBattleSim.FixedStep);
                        _aiOverride?.Tick(SquadBattleSim.FixedStep);
                        _frameEventsOverride.AddRange(_simOverride.Events);
                        _simOverride.Events.Clear();
                        _aiOverride?.OnEventsCleared();
                    }
                    ActiveSelection.Prune(_simOverride);
                }
            }
            else if (Session != null)
            {
                Session.TimeScale = SimTimeScale;
                Session.Paused = paused;
                Session.Advance(dt);
            }
            foreach (var ev in ActiveFrameEvents) HandleEvent(ev);
            if (Sim.TacticalEvents.Count > 0)
            {
                for (int i = 0; i < Sim.TacticalEvents.Count; i++)
                    HandleTacticalEvent(Sim.TacticalEvents[i]);
                Sim.TacticalEvents.Clear();
            }
            if (!paused)
                _fxAnimTime += dt;
            SyncViews(dt, paused);
            if (!paused)
            {
                float simDt = dt * SimTimeScale;
                SyncRelayVisuals(dt);
                SyncBiomeHazardVisual(dt);
                TickFx(simDt, dt, pausedOnlyUnscaled: false);
                TickPendingImpactPopups(simDt);
                TickFloatingPopups(dt);
            }
            else
            {
                TickFx(0f, dt, pausedOnlyUnscaled: true);
            }
            if (_ended || extModalOpen)
            {
                HideTransientOverlays();
            }
            else
            {
                TickInput(dt);
            }
            RefreshQueuedBuildMarkers();
            UpdateRallyBeam();
            _cam.FreeHeroMoveActive = _heroFreeMoveEnabled;
            _cam.Tick(dt, _hud.IsPointerOverHud(MousePos()), !AnyModalOpen && !extModalOpen && !_ended, _heroFreeMoveEnabled, suppressEdgePan: IsEdgePanSuppressed, matchPaused: paused);
            UpdateContextualCursorAndHover(extModalOpen);
            RefreshHud(dt);
            if (_settingsSliderPanel != null && _settingsSliderPanel.activeSelf)
            {
                if (_hud == null || !_hud.ModalOpen)
                    HideSettingsSliderPanel();
                else if (LocalizationCatalog.ActiveLanguage != _lastSettingsSliderLang)
                    RefreshSettingsSliderLabels();
            }
            _conquestModalWasOpen = _conquestModal != null && _conquestModal.IsOpen;
        }

        private bool IsWorldPointVisibleInFog(Vec2 pt)
        {
            return Sim == null || !Sim.FogEnabled || Sim.IsTileVisible(Human, Sim.Grid.TileX(pt.X), Sim.Grid.TileZ(pt.Z));
        }

        private void HandleTacticalEvent(SquadTacticalEvent ev)
        {
            var at = ToWorld(ev.Point);
            bool seen = ev.Faction == Human || IsWorldPointVisibleInFog(ev.Point);
            switch (ev.Type)
            {
                case SquadTacticalEventType.RelayCaptured:
                {
                    Color col = ev.Faction == Human ? new Color(0.28f, 1f, 0.72f) : new Color(1f, 0.24f, 0.36f);
                    if (seen)
                    {
                        SpawnPillar(at, col);
                        SpawnRing(at, col, Mathf.Max(6f, ev.Radius * 1.4f), 0.9f);
                    }
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z), col);
                    _audio?.PlayRelayCaptured(ev.Faction == Human);
                    _lastAlertPos = at;
                    break;
                }
                case SquadTacticalEventType.RelayNeutralized:
                {
                    Color col = new Color(1f, 0.84f, 0.30f);
                    if (seen)
                    {
                        SpawnRing(at, col, Mathf.Max(5f, ev.Radius), 0.75f);
                        _audio?.PlayRelayNeutralized();
                    }
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z), col);
                    break;
                }
                case SquadTacticalEventType.OrbitalStrikeTelegraph:
                {
                    Color col = ev.Faction == Human ? new Color(0.35f, 0.96f, 1f) : new Color(1f, 0.32f, 0.42f);
                    if (seen)
                    {
                        // Único anel + único feixe vertical limpo (evita anel duplo do SpawnPillar).
                        SpawnRing(at, col, Mathf.Max(6f, ev.Radius * 2f), SquadBattleSim.OrbitalStrikeTelegraphSeconds);
                        SpawnVerticalBeam(at + Vector3.up * 26f, at, col, 1.15f, SquadBattleSim.OrbitalStrikeTelegraphSeconds);
                    }
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z), col);
                    _audio?.PlayOrbitalTelegraph(ev.Faction == Human);
                    _lastAlertPos = at;
                    _hud?.PushAlert(ev.Faction == Human
                        ? ConquestLocalization.T("tactical.orbital_locked", "[ORBITAL] Feixe travado! Impacto em 1.8s.", "[ORBITAL] Beam locked! Impact in 1.8s.")
                        : ConquestLocalization.T("tactical.enemy_orbital", "[ALERTA] Ataque orbital inimigo detectado!", "[ALERT] Enemy orbital strike detected!"), col);
                    break;
                }
                case SquadTacticalEventType.OrbitalStrikeImpact:
                {
                    Color col = ev.Faction == Human ? new Color(0.45f, 0.96f, 1f) : new Color(1f, 0.30f, 0.28f);
                    if (seen)
                    {
                        // Único feixe vertical limpo + único anel de impacto (sem SpawnPillar duplo).
                        SpawnVerticalBeam(at + Vector3.up * 34f, at, Color.Lerp(col, Color.white, 0.45f), 2.8f, 0.85f);
                        SpawnRing(at, col, Mathf.Max(10f, ev.Radius * 2.4f), 1.0f);
                        SpawnBurst(at + Vector3.up * 2.5f, col, Mathf.Max(8f, ev.Radius * 1.4f), 0.95f);
                        _audio?.PlayOrbitalImpactAt(at);
                        _cam?.TriggerShake(0.65f, 0.45f);
                    }
                    break;
                }
                case SquadTacticalEventType.BiomeHazardTelegraph:
                {
                    if (IsHazardPointVisibleInFog(ev.Point))
                    {
                        Color hc = HazardColor(ev.HazardKind);
                        _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z), hc);
                        _audio?.PlayBiomeHazardAlert();
                        _hud?.PushAlert(BiomeHazardTelegraphMessage(ev.HazardKind), hc);
                    }
                    break;
                }
                case SquadTacticalEventType.BiomeHazardStrike:
                {
                    Color hc = HazardColor(ev.HazardKind);
                    if (IsHazardPointVisibleInFog(ev.Point))
                    {
                        SpawnPillar(at, hc);
                        SpawnRing(at, hc, Mathf.Max(7f, ev.Radius * 2.1f), 0.85f);
                        SpawnBurst(at + Vector3.up * 1.8f, hc, Mathf.Max(5f, ev.Radius * 1.1f), 0.75f);
                        _audio?.PlayExplosionAt(at, false);
                        _cam?.TriggerShake(0.32f, 0.25f);
                    }
                    break;
                }
            }
        }

        private void SyncViews(float dt, bool matchPaused)
        {
            float viewDt = matchPaused ? 0f : dt;
            foreach (var e in Sim.Entities)
            {
                if (!_views.TryGetValue(e.Id, out var v))
                {
                    if (e.IsHero && e.HeroDead) continue;
                    v = EnsureView(e);
                    if (v == null) continue;
                }
                if (e.IsHero && e.HeroDead) continue;
                bool visible = Sim.IsVisibleTo(Human, e);
                v.SetVisible(visible);
                if (e.IsBuilding || e.IsResource)
                {
                    bool live = e.Faction == Human || Sim.IsTileVisible(Human, Sim.Grid.TileX(e.Pos.X), Sim.Grid.TileZ(e.Pos.Z));
                    v.SetMemoryTint(visible && !live);
                }
                v.SetSelected(ActiveSelection.Selected.Contains(e.Id));
                v.Sync(e, viewDt, false);
                if (e.ShieldHp > 0.01f) _knownShieldHp[e.Id] = e.ShieldHp;
                else if (_knownShieldHp.Count > 0) _knownShieldHp.Remove(e.Id);
            }
            if (!matchPaused)
            {
                for (int i = _dying.Count - 1; i >= 0; i--)
                {
                    if (_dying[i] == null || !_dying[i].TickDeath(dt)) { if (_dying[i] != null) SquadVisualKit.SafeDestroy(_dying[i].gameObject); _dying.RemoveAt(i); }
                }
                _decorTimer -= dt;
                if (_decorTimer <= 0f)
                {
                    _decorTimer = 0.3f;
                    foreach (var d in _decor) if (d.go != null) { bool on = !Sim.FogEnabled || Sim.Fog.IsExplored(Human, d.tx, d.tz); if (d.go.activeSelf != on) d.go.SetActive(on); }
                }
            }
        }

        private void RemoveView(int id, bool animateDeath)
        {
            if (!_views.TryGetValue(id, out var v)) return;
            _views.Remove(id);
            if (v == null) return;
            if (animateDeath) { v.BeginDeath(); _dying.Add(v); }
            else SquadVisualKit.SafeDestroy(v.gameObject);
        }

        private Vector3 ResolveEntityCenter(int entityId, Vec2 fallbackPoint, float fallbackHeight = 1.0f)
        {
            if (entityId != 0 && _views.TryGetValue(entityId, out var tv) && tv != null)
                return tv.CenterPosition;
            if (entityId != 0)
            {
                var te = Sim.Get(entityId);
                if (te != null)
                {
                    float y = te.IsBuilding ? te.Building.ModelHeight * 0.5f
                        : (te.Unit != null ? (te.Unit.IsFlying ? Mathf.Max(4.5f, te.Unit.FlightAltitude) : 0f) + te.Unit.ModelHeight * 0.45f : fallbackHeight);
                    return ToWorld(te.Pos) + Vector3.up * y;
                }
            }
            return ToWorld(fallbackPoint) + Vector3.up * fallbackHeight;
        }

        // ── Eventos → efeitos ────────────────────────────────────────

        private bool IsArchonGeneral(SquadEntity e)
        {
            return e != null
                && e.IsHero
                && e.Faction != Human
                && (e.Unit == null || e.Unit.Branch == SquadTroopBranch.General || e.Faction == SquadFaction.Void);
        }

        private void HandleEvent(SquadEvent ev)
        {
            switch (ev.Type)
            {
                case SquadEventType.Spawned:
                {
                    var spawned = Sim.Get(ev.SourceId);
                    EnsureView(spawned);
                    if (IsArchonGeneral(spawned)) _audio?.PlayGeneralSpawn();
                    break;
                }
                case SquadEventType.Died:
                {
                    var e = Sim.Get(ev.SourceId);
                    bool wasCancelledBuild = ev.Amount == -1;
                    bool wasResource = e == null && ev.Faction == SquadFaction.Neutral && _views.TryGetValue(ev.SourceId, out var rv) && rv.Kind == SquadEntityKind.Resource;
                    bool tileSeen = IsWorldPointVisibleInFog(ev.Point);
                    bool seenDeath = ev.Faction == Human
                        || (tileSeen && (e == null || Sim.IsVisibleTo(Human, e)));
                    Vector3 deathPos = _views.TryGetValue(ev.SourceId, out var dv) && dv != null ? dv.CenterPosition : ToWorld(ev.Point) + Vector3.up * 1.5f;
                    if (wasCancelledBuild && ev.Faction == Human) _audio?.PlayBuildCancel();
                    if (seenDeath && !wasResource && !wasCancelledBuild && dv != null)
                    {
                        if (dv.Kind == SquadEntityKind.Building)
                        {
                            SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, deathPos, new Color(1f, 0.58f, 0.18f), 6.2f, 0.85f, "vfx_07_impact_star");
                            SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, deathPos + new Vector3(0.9f, 1.2f, -0.7f), new Color(1f, 0.78f, 0.28f), 3.8f, 0.55f, "vfx_build_spark_streak");
                            SpawnSmokePuff(deathPos + Vector3.up * 0.8f, new Color(0.24f, 0.22f, 0.20f, 0.86f), 5.6f, 1.35f);
                            SpawnRing(deathPos, new Color(1f, 0.44f, 0.16f), 8.2f, 0.90f);
                            _audio?.PlayBuildingExplosionAt(deathPos);
                            bool isCitadel = e != null && e.IsPrimaryCitadel;
                            _cam?.TriggerShake(isCitadel ? 0.95f : 0.35f, isCitadel ? 0.70f : 0.25f);
                        }
                        else if (dv.FlightAltitude > 2f)
                        {
                            SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, deathPos, new Color(1f, 0.62f, 0.22f), 4.4f, 0.62f, "vfx_07_impact_star");
                            SpawnSmokePuff(deathPos, new Color(0.26f, 0.26f, 0.28f, 0.78f), 3.4f, 0.95f);
                            SpawnRing(deathPos, new Color(1f, 0.52f, 0.18f), 4.8f, 0.48f);
                            _audio?.PlayAirExplosionAt(deathPos);
                        }
                        else
                        {
                            bool largeOrMech = e != null && e.Unit != null && ((e.Unit.Tags & (SquadUnitTags.Mechanical | SquadUnitTags.Massive)) != 0 || e.Unit.Level >= 4);
                            SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, deathPos, new Color(0.96f, 0.46f, 0.24f), largeOrMech ? 2.8f : 1.7f, largeOrMech ? 0.45f : 0.34f, largeOrMech ? "vfx_07_impact_star" : "vfx_build_spark_streak");
                            if (largeOrMech)
                                SpawnSmokePuff(deathPos + Vector3.up * 0.3f, new Color(0.22f, 0.21f, 0.20f, 0.72f), 2.4f, 0.82f);
                            if (IsArchonGeneral(e)) _audio?.PlayGeneralDeathAt(deathPos);
                            else _audio?.PlayUnitDeathAt(deathPos, largeOrMech);
                        }
                        bool bountyEligible = ev.Faction != Human
                            && e != null
                            && !e.IsSummoned
                            && e.Unit != null
                            && e.Unit.BountyMinerals > 0
                            && (e.Faction == SquadFaction.Neutral || Sim.IsPlanetaryConquestMode);
                        SquadEntity killer = ev.TargetId != 0 ? Sim.Get(ev.TargetId) : null;
                        bool killedByHuman = killer != null && killer.Faction == Human;
                        if (bountyEligible && killedByHuman)
                        {
                            SpawnFloatingPopup(deathPos + Vector3.up * 0.8f, FormatSignedInt(e.Unit.BountyMinerals, true), new Color(1f, 0.86f, 0.30f), 1.05f, 0.14f);
                        }
                    }
                    if (_knownShieldHp.Count > 0) _knownShieldHp.Remove(ev.SourceId);
                    RemoveView(ev.SourceId, !wasResource && !wasCancelledBuild);
                    if (wasCancelledBuild) MarkQueuedBuildMarkersDirty();
                    if (e != null && e.IsHero && e.Faction == Human)
                    {
                        _audio?.PlayHeroFell();
                        _hud.PushAlert(ConquestLocalization.Format("evt.hero_fell",
                            "{0} caiu! Renasce no Bastião em {1} s.",
                            "{0} fell! Revives at Base in {1} s.",
                            e.NamePt, Mathf.CeilToInt(e.ReviveTimer)), new Color(1f, 0.5f, 0.45f));
                    }
                    break;
                }
                case SquadEventType.Hit:
                {
                    var victim = Sim.GetAlive(ev.TargetId) ?? Sim.Get(ev.TargetId);
                    bool hitTileSeen = IsWorldPointVisibleInFog(ev.Point);
                    bool seenHit = victim != null
                        ? (victim.Faction == Human || (hitTileSeen && Sim.IsVisibleTo(Human, victim)))
                        : hitTileSeen;
                    SquadEntityView hv = null;
                    bool hasHitView = victim != null && _views.TryGetValue(victim.Id, out hv) && hv != null;
                    Vector3 hitPos = hasHitView ? hv.CenterPosition : ToWorld(ev.Point);
                    if (victim != null && _knownShieldHp.TryGetValue(victim.Id, out float prevShield) && prevShield > 0.01f)
                    {
                        if (victim.ShieldHp <= 0.01f)
                        {
                            _knownShieldHp.Remove(victim.Id);
                            if (seenHit) _audio?.PlayShieldBreakAt(hitPos);
                        }
                        else if (victim.ShieldHp < prevShield - 0.01f)
                        {
                            _knownShieldHp[victim.Id] = victim.ShieldHp;
                            if (seenHit) _audio?.PlayShieldHitAt(hitPos);
                        }
                    }
                    if (victim != null && victim.Faction == Human && victim.Alive && victim.Hp01 > 0f
                        && ((victim.IsPrimaryCitadel && victim.Hp01 <= 0.35f) || (victim.IsHero && victim.Hp01 <= 0.25f)))
                    {
                        _audio?.PlayLowHpAlert();
                    }
                    if (hasHitView)
                    {
                        var attacker = ev.SourceId != 0 ? (Sim.GetAlive(ev.SourceId) ?? Sim.Get(ev.SourceId)) : null;
                        hv.TriggerHitReaction(victim.IsDefendingStance, attacker != null ? (Vector3?)ToWorld(attacker.Pos) : null);
                        if (seenHit && ev.Amount > 0)
                        {
                            bool heavy = ev.Amount >= 28 || (attacker != null && (attacker.IsHero || attacker.IsBuilding));
                            Color dmgCol = victim.Faction == Human ? new Color(1f, 0.38f, 0.34f) : (heavy ? new Color(1f, 0.82f, 0.30f) : new Color(0.96f, 0.96f, 0.92f));
                            float dmgCharSize = heavy ? 0.135f : 0.105f;
                            Vector3 popupPos = hv.TopPosition + Vector3.up * 0.35f;
                            bool deferToProjectile = _lastRangedProjId != 0
                                && _lastRangedProjFrame == Time.frameCount
                                && ev.SourceId == _lastRangedSourceId
                                && (ev.TargetId == _lastRangedTargetId || Vector3.Distance(hitPos, _lastRangedTargetPos) <= 8f);
                            if (deferToProjectile)
                            {
                                EnqueuePendingImpactPopup(
                                    _lastRangedProjId,
                                    victim.Id,
                                    popupPos,
                                    FormatSignedInt(ev.Amount, false),
                                    dmgCol,
                                    dmgCharSize,
                                    _lastRangedFlight,
                                    heavy,
                                    playHitSfx: true);
                            }
                            else
                            {
                                _audio?.PlayHitAt(hv.CenterPosition, heavy);
                                SpawnFloatingPopup(popupPos, FormatSignedInt(ev.Amount, false), dmgCol, 0.72f, dmgCharSize);
                            }
                        }
                    }
                    else if (seenHit && ev.Amount > 0)
                    {
                        _audio?.PlayHitAt(ToWorld(ev.Point), ev.Amount >= 28);
                    }
                    break;
                }
                case SquadEventType.ResourceDelivered:
                {
                    if (ev.Faction == Human && ev.Amount > 0)
                    {
                        _audio?.PlayResourceDeposit();
                        Color rc = string.Equals(ev.Text, "Metals", StringComparison.OrdinalIgnoreCase)
                            ? new Color(0.76f, 0.86f, 1.0f)
                            : (string.Equals(ev.Text, "Organic", StringComparison.OrdinalIgnoreCase) || string.Equals(ev.Text, "OrganicMatter", StringComparison.OrdinalIgnoreCase)
                                ? new Color(0.42f, 0.98f, 0.60f)
                                : SquadVisualKit.CrystalColor);
                        SpawnFloatingPopup(ToWorld(ev.Point) + Vector3.up * 3.1f, FormatSignedInt(ev.Amount, true), rc, 0.95f, 0.125f);
                    }
                    break;
                }
                case SquadEventType.Attack:
                {
                    var src = Sim.Get(ev.SourceId);
                    if (src == null) break;
                    _lastRangedSourceId = 0;
                    _lastRangedTargetId = 0;
                    _lastRangedProjId = 0;
                    var atkTarget = ev.TargetId != 0 ? (Sim.GetAlive(ev.TargetId) ?? Sim.Get(ev.TargetId)) : null;
                    bool hasSv = _views.TryGetValue(src.Id, out var sv) && sv != null;
                    var to = ResolveEntityCenter(ev.TargetId, ev.Point, 1.0f);
                    if (hasSv) sv.TriggerAttack(src, to, SimTimeScale);
                    bool seen = Sim.IsVisibleTo(Human, src) || IsWorldPointVisibleInFog(ev.Point);
                    if (!seen) break;
                    var from = hasSv ? sv.CenterPosition : ResolveEntityCenter(src.Id, src.Pos, src.IsBuilding ? src.Building.ModelHeight * 0.85f : 1.2f);
                    if (src.IsBuilding && hasSv)
                        from = sv.VisualBasePosition + Vector3.up * (sv.VisualHeight * 0.86f);
                    else if (src.IsBuilding)
                        from = ToWorld(src.Pos) + Vector3.up * (src.Building.ModelHeight * 0.86f);
                    var col = SquadVisualKit.FactionColor(src.Faction);
                    bool heavy = (src.Unit != null && src.Unit.SplashRadius > 0f) || (src.IsBuilding && SquadStructureUpgradeRules.TowerSplashRadius(src.StructureLevel) > 0f);
                    SquadWeaponVisualKind visualKind = SquadCombatVfxLibrary.ClassifyWeaponVisual(src, atkTarget);
                    SpawnAttackVisual(src, from, to, col, heavy, ev.Amount == 1, visualKind, ev.TargetId);
                    _audio?.PlayWeaponFireAt(SquadRtsAudioRouter.ResolveWeaponSfxKind(src, atkTarget), from);
                    break;
                }
                case SquadEventType.Cast:
                {
                    _lastRangedSourceId = 0;
                    _lastRangedTargetId = 0;
                    _lastRangedProjId = 0;
                    var src = Sim.Get(ev.SourceId);
                    if (src == null)
                    {
                        if (ev.AbilityKind == SquadAbilityKind.SuicideDetonate)
                        {
                            bool seenBlast = ev.Faction == Human || IsWorldPointVisibleInFog(ev.Point);
                            if (seenBlast)
                            {
                                var blastGround = ToWorld(ev.Point);
                                var blastCenter = blastGround + Vector3.up * 1.1f;
                                SpawnAbilityKindVfx(null, SquadAbilityKind.SuicideDetonate, 3.0f, blastGround, blastCenter, blastGround, blastCenter);
                                _audio?.PlayAbilityCastAt(SquadAbilityKind.SuicideDetonate, blastCenter);
                            }
                        }
                        break;
                    }
                    var atGround = ToWorld(ev.Point);
                    var srcPos = ToWorld(src.Pos);
                    var srcCenter = ResolveEntityCenter(src.Id, src.Pos, 1.4f);
                    var targetCenter = ResolveEntityCenter(ev.TargetId, ev.Point, 1.2f);
                    if (_views.TryGetValue(src.Id, out var cv)) cv.TriggerCast(ev.Text, targetCenter);
                    if (!Sim.IsVisibleTo(Human, src) && !IsWorldPointVisibleInFog(ev.Point)) break;
                    if (ev.Amount < 0)
                    {
                        SpawnAbilityKindVfx(src, ev.AbilityKind, 3.0f, srcPos, srcCenter, atGround, targetCenter);
                        if (IsArchonGeneral(src) && ev.AbilityKind != SquadAbilityKind.SuicideDetonate)
                            _audio?.PlayGeneralAbilityAt(targetCenter);
                        else
                            _audio?.PlayAbilityCastAt(ev.AbilityKind, targetCenter);
                        if (ev.AbilityKind == SquadAbilityKind.Shield && ev.TargetId != 0)
                        {
                            var st = Sim.GetAlive(ev.TargetId);
                            if (st != null && st.ShieldHp > 0.01f) _knownShieldHp[st.Id] = st.ShieldHp;
                        }
                        break;
                    }
                    SquadAbilityDef a = Sim.GetAbilityAtSlot(src, ev.Amount);
                    SquadAbilityKind kind = a != null ? a.Kind : ev.AbilityKind;
                    float radius = a != null ? a.Radius : 2.8f;
                    SpawnAbilityKindVfx(src, kind, radius, srcPos, srcCenter, atGround, targetCenter);
                    if (IsArchonGeneral(src) && kind != SquadAbilityKind.SuicideDetonate)
                        _audio?.PlayGeneralAbilityAt(targetCenter);
                    else
                        _audio?.PlayAbilityCastAt(kind, targetCenter);
                    if (kind == SquadAbilityKind.Shield && ev.TargetId != 0)
                    {
                        var st = Sim.GetAlive(ev.TargetId);
                        if (st != null && st.ShieldHp > 0.01f) _knownShieldHp[st.Id] = st.ShieldHp;
                    }
                    if (kind == SquadAbilityKind.Heal && a != null && a.Power > 0)
                        SpawnFloatingPopup(targetCenter + Vector3.up * 1.2f, FormatSignedInt(a.Power, true), new Color(0.36f, 1.0f, 0.56f), 0.90f, 0.13f);
                    if (a != null && src.IsHero && src.Faction == Human) _hud.PushAlert(src.NamePt + ": " + a.NamePt, new Color(0.85f, 0.9f, 1f));
                    break;
                }
                case SquadEventType.LevelUp:
                {
                    var h = Sim.Get(ev.SourceId);
                    if (h == null) break;
                    bool seenLvl = h.Faction == Human || IsWorldPointVisibleInFog(h.Pos);
                    if (seenLvl) SpawnPillar(ToWorld(h.Pos), new Color(1f, 0.85f, 0.35f));
                    if (h.Faction == Human)
                    {
                        _audio?.PlayLevelUp();
                        string unlock = "";
                        if (h.Hero != null) foreach (var ab in h.Hero.Abilities) if (ab.RequiredHeroLevel == ev.Amount) unlock = "  " + ConquestLocalization.Format("evt.new_ability", "Nova habilidade: {0}!", "New ability: {0}!", ab.NamePt);
                        _hud.PushAlert(ConquestLocalization.Format("evt.hero_level_up", "{0} alcançou o nível {1}!", "{0} reached level {1}!", h.NamePt, ev.Amount) + unlock, new Color(1f, 0.85f, 0.35f));
                    }
                    break;
                }
                case SquadEventType.StructureUpgraded:
                    if (ev.Faction == Human || IsWorldPointVisibleInFog(ev.Point))
                        SpawnPillar(ToWorld(ev.Point), ev.Faction == Human ? new Color(1f, 0.86f, 0.32f) : new Color(0.95f, 0.25f, 0.55f));
                    if (ev.Faction == Human)
                    {
                        _audio?.PlayStructureUpgraded();
                        _hud.PushAlert(ConquestLocalization.T("cmd.upgrade", "UPGRADE", "UPGRADE").ToUpperInvariant() + ": " + ev.Text, new Color(1f, 0.88f, 0.42f));
                    }
                    break;
                case SquadEventType.WaveSpawned:
                    if (ev.Faction == Human)
                    {
                        _audio?.PlayWaveSpawned();
                        _hud.PushAlert("" + ev.Text, new Color(0.55f, 0.96f, 1f));
                    }
                    break;
                case SquadEventType.BuildingPlaced:
                    if (ev.Faction == Human) { _audio?.PlayBuildPlaced(); MarkQueuedBuildMarkersDirty(); }
                    break;
                case SquadEventType.BuildingComplete:
                    TrySpawnAnuPerimeterProps();
                    TrySpawnArchonPerimeterProps();
                    if (ev.Faction == Human)
                    {
                        _structuresBuilt++;
                        MarkQueuedBuildMarkersDirty();
                        _audio?.PlayBuildComplete();
                        _hud.PushAlert(ConquestLocalization.Format("evt.building_complete", "Construção concluída: {0}", "Construction complete: {0}", ev.Text), new Color(0.6f, 1f, 0.75f));
                    }
                    break;
                case SquadEventType.TrainComplete:
                    if (ev.Faction == Human) _audio?.PlayUnitReady();
                    break;
                case SquadEventType.ResearchComplete:
                    if (ev.Faction == Human)
                    {
                        _audio?.PlayResearchComplete();
                        _hud.PushAlert(ConquestLocalization.Format("evt.research_complete", "Pesquisa concluída: {0} (nível {1})", "Research complete: {0} (level {1})", ev.Text, ev.Amount), new Color(0.6f, 0.9f, 1f));
                    }
                    break;
                case SquadEventType.Alert:
                    if (ev.Faction == Human) _hud.PushAlert(ev.Text, new Color(1f, 0.75f, 0.45f));
                    break;
                case SquadEventType.UnderAttack:
                    if (ev.Faction == Human)
                    {
                        _audio?.PlayUnderAttack();
                        _hud.PushAlert(ev.Text + "  " + ConquestLocalization.T("evt.space_jump", "(Espaço para ir até lá)", "(Space to jump)"), new Color(1f, 0.4f, 0.4f));
                        _fog.Ping(new Vector2(ev.Point.X, ev.Point.Z), new Color(1f, 0.25f, 0.25f));
                        _lastAlertPos = ToWorld(ev.Point);
                    }
                    break;
                case SquadEventType.HeroRevived:
                    RemoveView(ev.SourceId, false);
                    EnsureView(Sim.Get(ev.SourceId));
                    if (ev.Faction == Human)
                    {
                        _audio?.PlayHeroRevived();
                        _hud.PushAlert(ConquestLocalization.Format("evt.hero_revived", "{0} voltou ao campo de batalha!", "{0} returned to the battlefield!", ev.Text), new Color(1f, 0.85f, 0.35f));
                    }
                    break;
                case SquadEventType.Victory:
                case SquadEventType.Defeat:
                case SquadEventType.Draw:
                {
                    bool isDraw = ev.Type == SquadEventType.Draw || Sim.Winner == SquadFaction.Neutral || string.Equals(ev.Text, "draw", StringComparison.OrdinalIgnoreCase);
                    ShowEndScreen(!isDraw && ev.Type == SquadEventType.Victory, isDraw);
                    break;
                }
            }
        }

        private void SpawnAbilityKindVfx(SquadEntity src, SquadAbilityKind kind, float radius, Vector3 srcPos, Vector3 srcCenter, Vector3 atGround, Vector3 targetCenter)
        {
            float r = Mathf.Max(2.2f, radius * 2f);
            switch (kind)
            {
                case SquadAbilityKind.AreaDamage:
                    SpawnRing(atGround, new Color(1f, 0.55f, 0.25f), r, 0.6f);
                    SpawnBurst(targetCenter, new Color(1f, 0.7f, 0.3f), Mathf.Max(2.0f, radius * 1.1f), 0.55f);
                    _audio?.PlayExplosionAt(targetCenter, false);
                    break;
                case SquadAbilityKind.Heal:
                    SpawnRing(atGround, new Color(0.35f, 1f, 0.55f), Mathf.Max(2.6f, r), 0.8f);
                    SpawnBurst(targetCenter, new Color(0.42f, 1f, 0.62f), 2.2f, 0.5f);
                    break;
                case SquadAbilityKind.Rally:
                    SpawnRing(srcPos, SquadVisualKit.ExpeditionAccent, (radius + 2f) * 2f, 0.85f);
                    SpawnRing(srcPos + Vector3.up * 0.25f, Color.white, (radius + 1f) * 1.6f, 0.5f);
                    break;
                case SquadAbilityKind.Stun:
                    SpawnBurst(targetCenter + Vector3.up * 0.4f, new Color(0.75f, 0.88f, 1f), 2.0f, 0.5f);
                    SpawnRing(atGround, new Color(0.85f, 0.92f, 1f), 3.4f, 0.45f);
                    break;
                case SquadAbilityKind.GravityPull:
                {
                    Color gravCol = new Color(0.62f, 0.38f, 1f);
                    float topY = Mathf.Max(targetCenter.y + 3f, 14f);
                    SpawnVerticalBeam(new Vector3(atGround.x, topY, atGround.z), atGround, gravCol, 1.35f, 1.05f);
                    SpawnRing(atGround, new Color(0.28f, 0.92f, 1f), Mathf.Max(4.2f, r), 0.95f);
                    SpawnBurst(targetCenter, gravCol, 3.0f, 0.65f);
                    break;
                }
                case SquadAbilityKind.Ensnare:
                    SpawnEnsnareWebFx(atGround, Mathf.Max(2.4f, radius > 0f ? radius : 2.6f), 0.95f);
                    SpawnProjectile(srcCenter, targetCenter, new Color(0.45f, 0.98f, 0.82f), false);
                    break;
                case SquadAbilityKind.Reveal:
                    SpawnRadarPulse(atGround, Mathf.Max(6f, r), new Color(0.24f, 0.96f, 1f), 1.35f);
                    break;
                case SquadAbilityKind.Shield:
                    SpawnShieldDomeFx(targetCenter, Mathf.Max(1.6f, radius > 0f ? radius : 1.8f), 0.85f);
                    SpawnRing(atGround, new Color(0.28f, 0.90f, 1f), Mathf.Max(3.0f, r), 0.65f);
                    break;
                case SquadAbilityKind.Taunt:
                    SpawnRing(srcPos, new Color(1f, 0.22f, 0.26f), Mathf.Max(5.5f, r), 0.72f);
                    SpawnRing(srcPos, new Color(1f, 0.48f, 0.20f), Mathf.Max(3.8f, r * 0.7f), 0.45f);
                    SpawnBurst(srcCenter, new Color(1f, 0.28f, 0.28f), 2.4f, 0.4f);
                    break;
                case SquadAbilityKind.Dispel:
                    SpawnBurst(targetCenter, new Color(1f, 0.90f, 0.36f), Mathf.Max(2.8f, radius * 1.2f), 0.68f);
                    SpawnRing(atGround, new Color(1f, 0.92f, 0.48f), Mathf.Max(4.2f, r), 0.72f);
                    break;
                case SquadAbilityKind.SuicideDetonate:
                {
                    float blast = Mathf.Max(5.5f, r * 1.3f);
                    SpawnBurst(srcCenter, new Color(1f, 0.46f, 0.14f), blast, 0.85f);
                    SpawnBurst(srcCenter + Vector3.up * 0.8f, new Color(1f, 0.90f, 0.42f), blast * 0.65f, 0.55f);
                    SpawnRing(srcPos, new Color(1f, 0.28f, 0.12f), blast * 1.65f, 0.95f);
                    _audio?.PlayExplosionAt(srcCenter, true);
                    _cam?.TriggerShake(0.40f, 0.30f);
                    break;
                }
                case SquadAbilityKind.PoisonDoT:
                    SpawnRing(atGround, new Color(0.45f, 0.98f, 0.26f), Mathf.Max(3.2f, r), 0.85f);
                    SpawnBurst(targetCenter, new Color(0.55f, 1f, 0.36f), Mathf.Max(2.0f, radius), 0.62f);
                    break;
                case SquadAbilityKind.ArmorShred:
                    SpawnRing(atGround, new Color(1f, 0.52f, 0.22f), Mathf.Max(3.0f, r), 0.58f);
                    SpawnBurst(targetCenter, new Color(1f, 0.62f, 0.28f), 2.2f, 0.45f);
                    SpawnProjectile(srcCenter, targetCenter, new Color(1f, 0.52f, 0.22f), false);
                    break;
                case SquadAbilityKind.Silence:
                    SpawnVerticalBeam(targetCenter + Vector3.up * 6.5f, atGround, new Color(0.76f, 0.42f, 1f), 0.9f, 0.7f);
                    SpawnRing(atGround, new Color(0.78f, 0.46f, 1f), Mathf.Max(3.2f, r), 0.65f);
                    break;
                case SquadAbilityKind.SiegeToggle:
                    SpawnRing(srcPos, new Color(1f, 0.68f, 0.22f), 4.2f, 0.55f);
                    SpawnBurst(srcCenter, new Color(1f, 0.78f, 0.36f), 1.6f, 0.35f);
                    break;
                case SquadAbilityKind.Stimpack:
                    SpawnRing(srcPos, new Color(1f, 0.32f, 0.14f), 3.6f, 0.48f);
                    SpawnBurst(srcCenter, new Color(1f, 0.46f, 0.18f), 2.0f, 0.42f);
                    break;
                case SquadAbilityKind.BlinkStrike:
                    SpawnBurst(srcCenter, new Color(0.78f, 0.46f, 1f), 2.6f, 0.48f);
                    SpawnRing(srcPos, new Color(0.45f, 0.88f, 1f), 2.8f, 0.42f);
                    SpawnSlashStreak(srcCenter, targetCenter, new Color(0.82f, 0.56f, 1f), 0.36f);
                    SpawnBurst(targetCenter, new Color(0.45f, 0.96f, 1f), 3.0f, 0.52f);
                    SpawnRing(atGround, new Color(0.78f, 0.46f, 1f), 3.4f, 0.48f);
                    break;
                case SquadAbilityKind.Summon:
                    SpawnRing(atGround, new Color(0.32f, 0.96f, 1f), 5.2f, 1.15f);
                    SpawnVerticalBeam(atGround + Vector3.up * 8f, atGround, new Color(0.62f, 0.48f, 1f), 1.5f, 1.0f);
                    SpawnPillar(atGround, new Color(0.38f, 0.92f, 1f));
                    break;
                case SquadAbilityKind.ManaBurn:
                    SpawnSlashStreak(srcCenter, targetCenter, new Color(0.36f, 0.68f, 1f), 0.35f);
                    SpawnBurst(targetCenter, new Color(0.48f, 0.82f, 1f), 2.5f, 0.5f);
                    SpawnRing(atGround, new Color(0.32f, 0.54f, 1f), 3.2f, 0.55f);
                    break;
                case SquadAbilityKind.Slow:
                    SpawnRing(atGround, new Color(0.38f, 0.84f, 1f), Mathf.Max(3.6f, r), 0.72f);
                    SpawnBurst(targetCenter, new Color(0.58f, 0.92f, 1f), 2.0f, 0.45f);
                    break;
                case SquadAbilityKind.Damage:
                default:
                    SpawnProjectile(srcCenter, targetCenter, SquadVisualKit.FactionAccent(src.Faction) * 1.5f, true);
                    break;
            }
        }

        private static Vector3 ToWorld(Vec2 p) => new Vector3(p.X, 0f, p.Z);

        private enum FxPoolKind { None, Projectile, Burst, Ring }

        private FxItem AddFx(GameObject go, float life, Action<FxItem, float> tick, Action onExpire = null, FxPoolKind poolKind = FxPoolKind.None)
        {
            SetLayerRecursive(go, WorldLayer);
            go.transform.SetParent(_fxRoot, true);
            var f = new FxItem { Go = go, Renderer = go.GetComponentInChildren<MeshRenderer>(), Life = life, Tick = tick, OnExpire = onExpire, PoolKind = poolKind };
            _fx.Add(f);
            return f;
        }

        private void ReturnFxToPool(FxItem f)
        {
            if (f.Go == null) return;
            if (f.PoolKind == FxPoolKind.Projectile)
            {
                var tr = f.Go.GetComponent<TrailRenderer>();
                if (tr != null)
                {
                    tr.emitting = false;
                    tr.Clear();
                }
            }
            f.Go.SetActive(false);
            switch (f.PoolKind)
            {
                case FxPoolKind.Projectile:
                    if (_boltPool.Count < 48) { _boltPool.Push(f.Go); return; }
                    break;
                case FxPoolKind.Burst:
                    if (_burstPool.Count < 48) { _burstPool.Push(f.Go); return; }
                    break;
                case FxPoolKind.Ring:
                    if (_ringPool.Count < 48) { _ringPool.Push(f.Go); return; }
                    break;
            }
            SquadVisualKit.SafeDestroy(f.Go);
        }

        private void ClearFxPools()
        {
            while (_boltPool.Count > 0) { var g = _boltPool.Pop(); if (g != null) SquadVisualKit.SafeDestroy(g); }
            while (_burstPool.Count > 0) { var g = _burstPool.Pop(); if (g != null) SquadVisualKit.SafeDestroy(g); }
            while (_ringPool.Count > 0) { var g = _ringPool.Pop(); if (g != null) SquadVisualKit.SafeDestroy(g); }
            if (_sharedBoltMat != null) { SquadVisualKit.SafeDestroy(_sharedBoltMat); _sharedBoltMat = null; }
            _sharedBurstMat = null;
            _sharedRingMat = null;
        }

        private void EnsureFloatingPopupPool()
        {
            if (_floatingInitialized || _world == null) return;
            _floatingInitialized = true;
            _floatingRoot = new GameObject("FloatingPopups").transform;
            _floatingRoot.SetParent(_world, false);
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin == null) builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
            for (int i = 0; i < MaxFloatingPopups; i++)
            {
                var go = new GameObject("Popup_" + i);
                go.transform.SetParent(_floatingRoot, false);
                var tm = go.AddComponent<TextMesh>();
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontSize = 36;
                tm.characterSize = 0.12f;
                if (builtin != null) tm.font = builtin;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.sortingOrder = 50;
                }

                var shadowGo = new GameObject("Shadow");
                shadowGo.transform.SetParent(go.transform, false);
                shadowGo.transform.localPosition = new Vector3(0.035f, -0.035f, 0.02f);
                var stm = shadowGo.AddComponent<TextMesh>();
                stm.anchor = TextAnchor.MiddleCenter;
                stm.alignment = TextAlignment.Center;
                stm.fontSize = 36;
                stm.characterSize = 0.12f;
                stm.color = new Color(0.02f, 0.02f, 0.04f, 0.90f);
                if (builtin != null) stm.font = builtin;
                var smr = shadowGo.GetComponent<MeshRenderer>();
                if (smr != null)
                {
                    smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    smr.receiveShadows = false;
                    smr.sortingOrder = 49;
                }

                SetLayerRecursive(go, WorldLayer);
                go.SetActive(false);
                _floatingPopups[i] = new FloatingPopup
                {
                    Go = go,
                    Tr = go.transform,
                    Text = tm,
                    ShadowText = stm,
                    BaseCharSize = 0.12f,
                    Active = false
                };
            }
        }

        private void SpawnFloatingPopup(Vector3 worldPos, string text, Color color, float life = 0.8f, float charSize = 0.12f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (Sim != null && Sim.FogEnabled && !Sim.IsTileVisible(Human, Sim.Grid.TileX(worldPos.x), Sim.Grid.TileZ(worldPos.z)))
                return;
            if (!_floatingInitialized) EnsureFloatingPopupPool();
            if (!_floatingInitialized) return;

            int idx = _floatingCursor;
            _floatingCursor = (_floatingCursor + 1) % MaxFloatingPopups;
            ref FloatingPopup p = ref _floatingPopups[idx];
            if (p.Go == null || p.Text == null) return;

            Vector3 staggeredPos = worldPos + new Vector3(
                UnityEngine.Random.Range(-0.45f, 0.45f),
                UnityEngine.Random.Range(-0.06f, 0.14f),
                UnityEngine.Random.Range(-0.22f, 0.22f));

            p.WorldPos = staggeredPos;
            p.BaseColor = color;
            p.Age = 0f;
            p.Life = Mathf.Max(0.25f, life);
            p.RiseSpeed = 2.0f;
            p.BaseCharSize = charSize;
            p.Active = true;
            p.Text.text = text;
            p.Text.characterSize = charSize;
            p.Text.color = color;
            if (p.ShadowText != null)
            {
                p.ShadowText.text = text;
                p.ShadowText.characterSize = charSize;
                p.ShadowText.color = new Color(0.02f, 0.02f, 0.04f, 0.90f);
            }
            p.Tr.position = staggeredPos;
            p.Tr.localScale = Vector3.one * 1.35f;
            if (_cam != null && _cam.Cam != null)
                p.Tr.rotation = _cam.Cam.transform.rotation;
            p.Go.SetActive(true);
        }

        private void TickFloatingPopups(float dt)
        {
            if (!_floatingInitialized) return;
            Quaternion camRot = (_cam != null && _cam.Cam != null) ? _cam.Cam.transform.rotation : Quaternion.identity;
            for (int i = 0; i < MaxFloatingPopups; i++)
            {
                if (!_floatingPopups[i].Active) continue;
                ref FloatingPopup p = ref _floatingPopups[i];
                if (p.Go == null || p.Text == null) { p.Active = false; continue; }
                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    p.Active = false;
                    p.Go.SetActive(false);
                    continue;
                }
                float t = p.Age / p.Life;
                p.WorldPos.y += p.RiseSpeed * (1f - t * 0.45f) * dt;
                p.Tr.position = p.WorldPos;
                p.Tr.rotation = camRot;
                float scale;
                if (t < 0.18f)
                {
                    float k = t / 0.18f;
                    scale = Mathf.Lerp(1.35f, 1.0f, 1f - (1f - k) * (1f - k));
                }
                else
                {
                    scale = Mathf.Lerp(1.0f, 0.92f, (t - 0.18f) / 0.82f);
                }
                p.Tr.localScale = Vector3.one * scale;
                float alpha = 1f - t * t;
                Color c = p.BaseColor;
                c.a = alpha;
                p.Text.color = c;
                if (p.ShadowText != null)
                    p.ShadowText.color = new Color(0.02f, 0.02f, 0.04f, 0.90f * alpha);
            }
        }

        private void EnqueuePendingImpactPopup(int projectileId, int targetId, Vector3 fallbackPos, string text, Color color, float charSize, float delay, bool heavy, bool playHitSfx)
        {
            float clampedDelay = Mathf.Clamp(delay, 0.05f, 0.45f);
            _pendingImpactPopups.Add(new PendingImpactPopup
            {
                ProjectileId = projectileId,
                TargetId = targetId,
                FallbackPos = fallbackPos,
                Text = text,
                Color = color,
                CharSize = charSize,
                Timer = clampedDelay,
                Heavy = heavy,
                PlayHitSfx = playHitSfx
            });
        }

        private void EmitPendingImpactPopup(in PendingImpactPopup item)
        {
            Vector3 popupPos = item.FallbackPos;
            Vector3 sfxPos = item.FallbackPos;
            if (item.TargetId != 0 && _views.TryGetValue(item.TargetId, out var tv) && tv != null)
            {
                popupPos = tv.TopPosition + Vector3.up * 0.35f;
                sfxPos = tv.CenterPosition;
            }
            if (item.PlayHitSfx)
                _audio?.PlayHitAt(sfxPos, item.Heavy);
            SpawnFloatingPopup(popupPos, item.Text, item.Color, 0.72f, item.CharSize);
        }

        private void FlushPendingImpactPopupsForProjectile(int projectileId)
        {
            if (projectileId == 0 || _pendingImpactPopups.Count == 0) return;
            for (int i = _pendingImpactPopups.Count - 1; i >= 0; i--)
            {
                if (_pendingImpactPopups[i].ProjectileId != projectileId) continue;
                var item = _pendingImpactPopups[i];
                _pendingImpactPopups.RemoveAt(i);
                EmitPendingImpactPopup(in item);
            }
        }

        private void TickPendingImpactPopups(float dt)
        {
            if (_pendingImpactPopups.Count == 0) return;
            for (int i = _pendingImpactPopups.Count - 1; i >= 0; i--)
            {
                var item = _pendingImpactPopups[i];
                item.Timer -= dt;
                if (item.Timer <= 0f)
                {
                    _pendingImpactPopups.RemoveAt(i);
                    EmitPendingImpactPopup(in item);
                }
                else
                {
                    _pendingImpactPopups[i] = item;
                }
            }
        }

        private void TickFx(float scaledDt, float unscaledDt, bool pausedOnlyUnscaled)
        {
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var f = _fx[i];
                if (pausedOnlyUnscaled && !f.UseUnscaledTime) continue;
                float stepDt = f.UseUnscaledTime ? unscaledDt : scaledDt;
                _currentFxDt = stepDt;
                f.T += stepDt;
                if (f.Go == null || f.T >= f.Life)
                {
                    var expireCb = f.OnExpire;
                    bool isProjectile = f.PoolKind == FxPoolKind.Projectile;
                    bool spawnImpactBurst = isProjectile && f.SpawnImpactOnExpire;
                    bool heavyImpact = f.HeavyImpact;
                    Vector3 impactPos = f.B;
                    Color impactColor = new Color(f.Color.r, f.Color.g, f.Color.b, 1f);
                    string impactTex = f.ImpactTexKey;
                    int projId = f.ProjectileId;
                    f.OnExpire = null;
                    if (f.Go != null) ReturnFxToPool(f);
                    _fx.RemoveAt(i);
                    if (spawnImpactBurst)
                    {
                        float burstScale = heavyImpact ? 2.65f : 1.35f;
                        float burstDur = heavyImpact ? 0.48f : 0.28f;
                        SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, impactPos, impactColor, burstScale, burstDur, impactTex);
                        if (heavyImpact)
                            SpawnSmokePuff(impactPos + Vector3.up * 0.35f, new Color(0.28f, 0.25f, 0.23f, 0.72f), 2.5f, 0.78f);
                    }
                    if (isProjectile && projId != 0)
                        FlushPendingImpactPopupsForProjectile(projId);
                    expireCb?.Invoke();
                    continue;
                }
                float t = Mathf.Clamp01(f.T / Mathf.Max(0.001f, f.Life));
                if (f.Tick != null)
                {
                    f.Tick(f, t);
                }
                else if (f.PoolKind == FxPoolKind.Projectile)
                {
                    float arcHeight = f.HeavyImpact ? 2.5f : 0.3f;
                    var p = Vector3.Lerp(f.A, f.B, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * arcHeight);
                    Vector3 tangent = (f.B - f.A) + Vector3.up * (Mathf.Cos(t * Mathf.PI) * Mathf.PI * arcHeight);
                    if (tangent.sqrMagnitude >= 0.0001f) f.Go.transform.LookAt(p + tangent);
                    f.Go.transform.position = p;
                }
                else if (f.PoolKind == FxPoolKind.Burst)
                {
                    if (_cam != null) f.Go.transform.rotation = _cam.transform.rotation;
                    float k = f.Size * (0.4f + t * 0.9f);
                    f.Go.transform.localScale = new Vector3(k, k, k);
                    ApplyFxAlpha(f.Renderer, f.Color, 0.9f * (1f - t));
                }
                else if (f.PoolKind == FxPoolKind.Ring)
                {
                    float k = f.Size * Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(t));
                    f.Go.transform.localScale = new Vector3(k, 1f, k);
                    ApplyFxAlpha(f.Renderer, f.Color, 1f - t);
                }
            }
        }

        private void ApplyFxAlpha(MeshRenderer mr, Color baseColor, float alpha)
        {
            if (mr == null) return;
            if (_fxMpb == null) _fxMpb = new MaterialPropertyBlock();
            var cc = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(alpha));
            mr.GetPropertyBlock(_fxMpb);
            _fxMpb.SetColor("_BaseColor", cc);
            _fxMpb.SetColor("_Color", cc);
            mr.SetPropertyBlock(_fxMpb);
        }

        private void ApplyBoltColor(GameObject go, Color c)
        {
            if (go == null) return;
            if (_fxMpb == null) _fxMpb = new MaterialPropertyBlock();
            _fxMpb.Clear();
            _fxMpb.SetColor("_BaseColor", c);
            _fxMpb.SetColor("_Color", c);
            _fxMpb.SetColor("_EmissionColor", c * 4f);
            var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].SetPropertyBlock(_fxMpb);
            }
        }

        private int SpawnProjectile(
            Vector3 from,
            Vector3 to,
            Color c,
            bool heavy,
            float speedOverride,
            string impactTexKey,
            bool spawnMuzzleFlash,
            bool spawnImpactOnExpire,
            Action onImpact,
            out float flightTime)
        {
            if (!_boltPrefabLoaded)
            {
                _cachedBoltPrefab = Resources.Load<GameObject>(TnRtsEnergyBoltPath);
                _boltPrefabLoaded = true;
            }
            if (_sharedBoltMat == null)
            {
                _sharedBoltMat = new Material(SquadVisualKit.Lit(Color.white, 0f, 0.9f, Color.white)) { name = "SquadPooledBolt" };
            }
            GameObject go = null;
            while (_boltPool.Count > 0 && go == null) go = _boltPool.Pop();
            float s = heavy ? 1.55f : 0.78f;
            if (go == null)
            {
                var boltPrefab = _cachedBoltPrefab;
                if (boltPrefab != null)
                {
                    go = Instantiate(boltPrefab, _fxRoot);
                    go.name = "RtsEnergyBolt";
                    foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (r == null) continue;
                        int slotCount = Math.Max(1, r.sharedMaterials != null ? r.sharedMaterials.Length : 1);
                        var mats = new Material[slotCount];
                        for (int mi = 0; mi < slotCount; mi++) mats[mi] = _sharedBoltMat;
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                else
                {
                    go = SquadVisualKit.CreateFallbackMeshObject("RtsEnergyBolt", _fxRoot, from, new Vector3(0.28f, 0.28f, 0.95f), _sharedBoltMat);
                    go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                SetLayerRecursive(go, WorldLayer);
            }
            go.transform.position = from;
            go.transform.localScale = Vector3.one * s;
            Vector3 initDir = to - from;
            if (initDir.sqrMagnitude >= 0.0001f) go.transform.LookAt(from + initDir);
            ApplyBoltColor(go, c);
            go.SetActive(true);
            SquadCombatVfxLibrary.AttachProjectileTrail(go, c, heavy ? 0.34f : 0.16f, heavy ? 0.30f : 0.16f);
            if (spawnMuzzleFlash)
            {
                SquadCombatVfxLibrary.CreateLayeredBurst(
                    _fxRoot,
                    from,
                    Color.Lerp(c, Color.white, 0.55f),
                    heavy ? 1.35f : 0.85f,
                    0.16f,
                    "vfx_07_impact_star");
            }
            float speed = speedOverride > 0.1f ? speedOverride : (heavy ? 18f : 40f);
            flightTime = Mathf.Clamp(Vector3.Distance(from, to) / speed, 0.08f, 0.6f);
            int projId = ++_nextProjectileId;
            if (projId == 0) projId = ++_nextProjectileId;
            var f = new FxItem
            {
                Go = go,
                Renderer = go.GetComponentInChildren<MeshRenderer>(),
                Life = flightTime,
                A = from,
                B = to,
                Color = new Color(c.r, c.g, c.b, 1f),
                PoolKind = FxPoolKind.Projectile,
                HeavyImpact = heavy,
                SpawnImpactOnExpire = spawnImpactOnExpire,
                ImpactTexKey = impactTexKey,
                ProjectileId = projId,
                OnExpire = onImpact
            };
            _fx.Add(f);
            return projId;
        }

        private void SpawnProjectile(Vector3 from, Vector3 to, Color c, bool heavy)
        {
            SpawnProjectile(from, to, c, heavy, 0f, "vfx_07_impact_star", true, true, null, out _);
        }

        private void SpawnSmokePuff(Vector3 at, Color c, float size, float life)
        {
            var mat = SquadCombatVfxLibrary.GetAlphaTextureMaterial("Textures/VFX/Construction/vfx_build_smoke_4x4", c);
            if (mat == null) return;
            var go = SquadVisualKit.CreateQuadObject("DeathSmoke4x4", _fxRoot, at, Quaternion.identity, Vector3.one * (size * 0.55f), mat, false, false);
            var mr = go.GetComponent<MeshRenderer>();
            var f = AddFx(go, life, (fx, t) =>
            {
                if (_cam != null) fx.Go.transform.rotation = _cam.transform.rotation;
                float s = fx.Size * Mathf.Lerp(0.55f, 1.55f, Mathf.Sqrt(t));
                fx.Go.transform.localScale = new Vector3(s, s, s);
                int frame = Mathf.Clamp(Mathf.FloorToInt(t * 16f), 0, 15);
                int col = frame & 3;
                int row = frame >> 2;
                if (mr != null)
                {
                    if (_fxMpb == null) _fxMpb = new MaterialPropertyBlock();
                    mr.GetPropertyBlock(_fxMpb);
                    var st = new Vector4(0.25f, 0.25f, col * 0.25f, (3 - row) * 0.25f);
                    _fxMpb.SetVector("_BaseMap_ST", st);
                    _fxMpb.SetVector("_MainTex_ST", st);
                    var cc = new Color(fx.Color.r, fx.Color.g, fx.Color.b, fx.Color.a * (1f - t * t));
                    _fxMpb.SetColor("_BaseColor", cc);
                    _fxMpb.SetColor("_Color", cc);
                    mr.SetPropertyBlock(_fxMpb);
                }
            });
            f.Color = c;
            f.Size = size;
        }

        private void SpawnAttackVisual(
            SquadEntity src,
            Vector3 from,
            Vector3 to,
            Color col,
            bool heavy,
            bool isRanged,
            SquadWeaponVisualKind visualKind,
            int targetId)
        {
            switch (visualKind)
            {
                case SquadWeaponVisualKind.MeleeSlash:
                {
                    SquadCombatVfxLibrary.CreateMeleeSlashArc(_fxRoot, from, to, col, heavy ? 1.85f : 1.25f);
                    SquadCombatVfxLibrary.CreateLayeredBurst(
                        _fxRoot,
                        to,
                        Color.Lerp(col, Color.white, 0.35f),
                        heavy ? 1.85f : 1.25f,
                        0.26f,
                        "vfx_07_impact_star");
                    return;
                }
                case SquadWeaponVisualKind.TurretPiercingBeam:
                {
                    SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, from, Color.Lerp(col, Color.white, 0.55f), heavy ? 1.55f : 1.1f, 0.16f, "vfx_07_impact_star");
                    SquadCombatVfxLibrary.CreateBeamVisual(_fxRoot, from, to, col, heavy ? 0.52f : 0.34f, "vfx_01b_pierce_streak");
                    if (isRanged)
                        RegisterRangedProjectile(src.Id, targetId, from, to, col, heavy, 56f, "vfx_07_impact_star", spawnMuzzleFlash: false);
                    else
                        SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, to, col, heavy ? 2.1f : 1.4f, 0.28f, "vfx_07_impact_star");
                    return;
                }
                case SquadWeaponVisualKind.LaserBeam:
                {
                    Color beamCol = Color.Lerp(col, new Color(0.32f, 0.96f, 1f), 0.32f);
                    SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, from, Color.Lerp(beamCol, Color.white, 0.5f), heavy ? 1.4f : 0.95f, 0.15f, "vfx_07_impact_star");
                    SquadCombatVfxLibrary.CreateBeamVisual(_fxRoot, from, to, beamCol, heavy ? 0.46f : 0.30f, "vfx_04_lightning_arc");
                    if (isRanged)
                        RegisterRangedProjectile(src.Id, targetId, from, to, beamCol, heavy, 52f, "vfx_04_lightning_arc", spawnMuzzleFlash: false);
                    else
                        SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, to, beamCol, heavy ? 1.9f : 1.25f, 0.24f, "vfx_04_lightning_arc");
                    return;
                }
                case SquadWeaponVisualKind.DragonBreathCone:
                {
                    Color fireCol = new Color(1f, 0.52f, 0.16f);
                    SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, from, new Color(1f, 0.78f, 0.28f), 1.45f, 0.22f, "vfx_07_impact_star");
                    SquadCombatVfxLibrary.CreateBeamVisual(_fxRoot, from, to, fireCol, 1.35f, "vfx_missile_comet_flame");
                    SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, to, fireCol, 2.4f, 0.42f, "vfx_07_impact_star");
                    if (isRanged)
                        RegisterRangedProjectile(src.Id, targetId, from, to, fireCol, true, 28f, "vfx_07_impact_star", spawnMuzzleFlash: false);
                    return;
                }
                case SquadWeaponVisualKind.WorkerMiningBeam:
                {
                    Color mineCol = new Color(0.45f, 0.92f, 1f);
                    SquadCombatVfxLibrary.CreateBeamVisual(_fxRoot, from, to, mineCol, 0.18f, "vfx_04_lightning_arc");
                    SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, to, mineCol, 0.78f, 0.20f, "vfx_build_spark_streak");
                    return;
                }
                case SquadWeaponVisualKind.HealWave:
                {
                    Color healCol = new Color(0.36f, 1f, 0.58f);
                    SquadCombatVfxLibrary.CreateBeamVisual(_fxRoot, from, to, healCol, 0.28f, "vfx_01b_pierce_streak");
                    SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, to, healCol, 1.45f, 0.30f, "vfx_07_impact_star");
                    return;
                }
                case SquadWeaponVisualKind.AirTwinPlasma:
                {
                    Vector3 fwd = (to - from);
                    if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                    Vector3 right = Vector3.Cross(Vector3.up, fwd.normalized);
                    if (right.sqrMagnitude < 0.001f) right = Vector3.right;
                    right.Normalize();
                    Vector3 offset = right * 0.42f;
                    RegisterRangedProjectile(src.Id, targetId, from - offset, to - offset * 0.35f, col, heavy, 46f, "vfx_07_impact_star", spawnMuzzleFlash: true);
                    SpawnProjectile(from + offset, to + offset * 0.35f, Color.Lerp(col, Color.white, 0.18f), heavy, 46f, "vfx_07_impact_star", true, true, null, out _);
                    return;
                }
                case SquadWeaponVisualKind.ArtilleryShell:
                {
                    RegisterRangedProjectile(src.Id, targetId, from, to, Color.Lerp(col, new Color(1f, 0.62f, 0.20f), 0.55f), true, 18f, "vfx_07_impact_star", spawnMuzzleFlash: true);
                    return;
                }
                case SquadWeaponVisualKind.RifleTracer:
                {
                    Color tracerCol = Color.Lerp(col, new Color(1f, 0.90f, 0.58f), 0.42f);
                    if (isRanged)
                        RegisterRangedProjectile(src.Id, targetId, from, to, tracerCol, heavy, 52f, "vfx_build_spark_streak", spawnMuzzleFlash: true);
                    else
                        SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, to, tracerCol, 1.15f, 0.20f, "vfx_build_spark_streak");
                    return;
                }
                case SquadWeaponVisualKind.PlasmaOrb:
                default:
                {
                    if (isRanged)
                        RegisterRangedProjectile(src.Id, targetId, from, to, col, heavy, heavy ? 20f : 38f, "vfx_07_impact_star", spawnMuzzleFlash: true);
                    else
                        SquadCombatVfxLibrary.CreateLayeredBurst(_fxRoot, to, col, 1.25f, 0.22f, "vfx_07_impact_star");
                    return;
                }
            }
        }

        private void RegisterRangedProjectile(
            int sourceId,
            int targetId,
            Vector3 from,
            Vector3 to,
            Color col,
            bool heavy,
            float speed,
            string impactTexKey,
            bool spawnMuzzleFlash)
        {
            int projId = SpawnProjectile(from, to, col, heavy, speed, impactTexKey, spawnMuzzleFlash, true, null, out float flightTime);
            _lastRangedSourceId = sourceId;
            _lastRangedTargetId = targetId;
            _lastRangedProjId = projId;
            _lastRangedProjFrame = Time.frameCount;
            _lastRangedFlight = Mathf.Min(flightTime, 0.45f);
            _lastRangedTargetPos = to;
        }

        private void SpawnBurst(Vector3 at, Color c, float size, float life)
        {
            if (_sharedBurstMat == null)
                _sharedBurstMat = SquadVisualKit.Transparent(Color.white, SquadVisualKit.GlowTexture, true, 20);
            GameObject go = null;
            while (_burstPool.Count > 0 && go == null) go = _burstPool.Pop();
            if (go == null)
            {
                go = new GameObject("Burst");
                go.transform.SetParent(_fxRoot, false);
                var q = SquadVisualKit.GroundQuad("Flash", go.transform, 1f, _sharedBurstMat, 0f);
                q.transform.localRotation = Quaternion.identity;
                SetLayerRecursive(go, WorldLayer);
            }
            go.transform.position = at;
            go.transform.localScale = Vector3.one * (size * 0.4f);
            if (_cam != null) go.transform.rotation = _cam.transform.rotation;
            go.SetActive(true);
            var mr = go.GetComponentInChildren<MeshRenderer>();
            ApplyFxAlpha(mr, c, 0.9f);
            _fx.Add(new FxItem
            {
                Go = go,
                Renderer = mr,
                Life = life,
                Color = c,
                Size = size,
                PoolKind = FxPoolKind.Burst
            });
        }

        private void SpawnRing(Vector3 at, Color c, float size, float life, bool useUnscaledTime = false)
        {
            if (_sharedRingMat == null)
                _sharedRingMat = SquadVisualKit.Transparent(Color.white, SquadVisualKit.RingTexture, true, 14);
            GameObject go = null;
            while (_ringPool.Count > 0 && go == null) go = _ringPool.Pop();
            if (go == null)
            {
                go = new GameObject("Ring");
                go.transform.SetParent(_fxRoot, false);
                SquadVisualKit.GroundQuad("R", go.transform, 1f, _sharedRingMat, 0f);
                SetLayerRecursive(go, WorldLayer);
            }
            go.transform.position = at + Vector3.up * 0.42f;
            go.transform.localScale = new Vector3(size * 0.3f, 1f, size * 0.3f);
            go.SetActive(true);
            var mr = go.GetComponentInChildren<MeshRenderer>();
            ApplyFxAlpha(mr, c, 1f);
            _fx.Add(new FxItem
            {
                Go = go,
                Renderer = mr,
                Life = life,
                Color = c,
                Size = size,
                PoolKind = FxPoolKind.Ring,
                UseUnscaledTime = useUnscaledTime
            });
        }

        private void SpawnPillar(Vector3 at, Color c)
        {
            if (!_pillarPrefabLoaded)
            {
                _cachedPillarPrefab = Resources.Load<GameObject>(TnRtsAscensionPillarPath);
                _pillarPrefabLoaded = true;
            }
            var pillarPrefab = _cachedPillarPrefab;
            var mat = SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.65f), SquadVisualKit.GlowTexture, true, 15);
            GameObject go;
            if (pillarPrefab != null)
            {
                go = Instantiate(pillarPrefab);
                go.name = "AscensionPillar";
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                go.transform.position = at;
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null) continue;
                    int slotCount = Math.Max(1, mr.sharedMaterials != null ? mr.sharedMaterials.Length : 1);
                    var mats = new Material[slotCount];
                    for (int mi = 0; mi < slotCount; mi++) mats[mi] = mat;
                    mr.sharedMaterials = mats;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                go = SquadVisualKit.CreateFallbackMeshObject("AscensionPillar", _fxRoot, at, new Vector3(1.2f, 4.5f, 1.2f), mat);
            }
            var f = AddFx(go, 1.4f, (fx, t) =>
            {
                float w = Mathf.Lerp(1.1f, 0.25f, t);
                fx.Go.transform.localScale = new Vector3(w, 1.0f + t * 0.65f, w);
                fx.Go.transform.Rotate(0f, 95f * _currentFxDt, 0f, Space.Self);
                ApplyFxAlpha(fx.Renderer, fx.Color, 0.65f * (1f - t));
            });
            f.Color = c;
            SpawnRing(at, c, 5f, 1f);
        }

        public void SpawnOrderMarker(Vector3 at, Color c)
        {
            bool isAttack = c.r >= 0.78f && c.g <= 0.48f && c.b <= 0.48f;
            bool isUtility = (c.b >= 0.68f && c.r < 0.60f) || (c.r >= 0.75f && c.g >= 0.65f && c.b <= 0.55f);
            float outerSize = isAttack ? 3.1f : (isUtility ? 2.6f : 2.8f);
            float outerLife = isAttack ? 0.58f : (isUtility ? 0.52f : 0.50f);
            SpawnRing(at, c, outerSize, outerLife, useUnscaledTime: true);
            Color innerColor = Color.Lerp(c, Color.white, isAttack ? 0.42f : 0.34f);
            SpawnRing(at + Vector3.up * 0.03f, innerColor, outerSize * 0.56f, outerLife * 0.66f, useUnscaledTime: true);
        }

        private void SpawnVerticalBeam(Vector3 top, Vector3 bottom, Color c, float width, float life)
        {
            Vector3 mid = (top + bottom) * 0.5f;
            float height = Mathf.Max(0.8f, Vector3.Distance(top, bottom));
            var go = new GameObject("VerticalBeamFx");
            go.transform.position = mid;
            var mat = SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.72f), SquadVisualKit.GlowTexture, true, 21);
            var qa = SquadVisualKit.CreateQuadObject("BeamA", go.transform, Vector3.zero, Quaternion.identity, new Vector3(width, height, 1f), mat, false, false);
            var qb = SquadVisualKit.CreateQuadObject("BeamB", go.transform, Vector3.zero, Quaternion.Euler(0f, 90f, 0f), new Vector3(width, height, 1f), mat, false, false);
            var ra = qa.GetComponent<MeshRenderer>();
            var rb = qb.GetComponent<MeshRenderer>();
            var f = AddFx(go, life, (fx, t) =>
            {
                float w = Mathf.Lerp(width, width * 0.25f, t);
                fx.Go.transform.localScale = new Vector3(w / Mathf.Max(0.01f, width), 1f, w / Mathf.Max(0.01f, width));
                fx.Go.transform.Rotate(0f, 110f * _currentFxDt, 0f, Space.Self);
                ApplyFxAlpha(ra, fx.Color, 0.78f * (1f - t));
                ApplyFxAlpha(rb, fx.Color, 0.78f * (1f - t));
            });
            f.Color = c;
        }

        private void SpawnEnsnareWebFx(Vector3 at, float radius, float life)
        {
            Color c = new Color(0.42f, 0.96f, 0.80f);
            float diam = Mathf.Max(2.8f, radius * 2f);
            SpawnRing(at, c, diam, life);
            var go = new GameObject("EnsnareWebFx");
            go.transform.position = at + Vector3.up * 0.08f;
            var renderers = new MeshRenderer[4];
            for (int i = 0; i < 3; i++)
            {
                var q = SquadVisualKit.CreateQuadObject("Strand" + i, go.transform, Vector3.zero, Quaternion.Euler(90f, i * 60f, 0f), new Vector3(diam, 0.42f, 1f), null, false, false);
                var qmr = q.GetComponent<MeshRenderer>();
                SquadCombatVfxLibrary.ApplyEnsnareWebMaterial(qmr, new Color(c.r, c.g, c.b, 0.88f));
                renderers[i] = qmr;
            }
            var hub = SquadVisualKit.CreateQuadObject("WebHub", go.transform, Vector3.up * 0.02f, Quaternion.Euler(90f, 0f, 0f), new Vector3(diam * 0.68f, diam * 0.68f, 1f), null, false, false);
            var hubMr = hub.GetComponent<MeshRenderer>();
            SquadCombatVfxLibrary.ApplyEnsnareWebMaterial(hubMr, new Color(c.r, c.g, c.b, 0.72f));
            renderers[3] = hubMr;
            var f = AddFx(go, life, (fx, t) =>
            {
                fx.Go.transform.localScale = Vector3.one * Mathf.Lerp(0.65f, 1.05f, Mathf.Sqrt(t));
                for (int i = 0; i < renderers.Length; i++)
                    ApplyFxAlpha(renderers[i], fx.Color, (i == 3 ? 0.72f : 0.88f) * (1f - t));
            });
            f.Color = c;
        }

        private void SpawnRadarPulse(Vector3 at, float radius, Color c, float life)
        {
            float d = Mathf.Max(6f, radius);
            SpawnRing(at, c, d, life);
            SpawnRing(at + Vector3.up * 0.04f, Color.Lerp(c, Color.white, 0.35f), d * 0.72f, life * 0.78f);
            SpawnRing(at + Vector3.up * 0.08f, new Color(1f, 0.88f, 0.42f), d * 0.42f, life * 0.56f);
        }

        private void SpawnShieldDomeFx(Vector3 center, float radius, float life)
        {
            Color c = new Color(0.28f, 0.90f, 1f);
            var go = new GameObject("ShieldDomeBurstFx");
            go.transform.position = center;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = SquadVisualKit.SharedUnitSphereMesh;
            var mr = go.AddComponent<MeshRenderer>();
            SquadCombatVfxLibrary.ApplyHexShieldMaterial(mr, new Color(c.r, c.g, c.b, 0.68f));
            float baseScale = Mathf.Max(2.2f, radius * 2f);
            var f = AddFx(go, life, (fx, t) =>
            {
                float s = baseScale * Mathf.Lerp(0.55f, 1.15f, Mathf.Sqrt(t));
                fx.Go.transform.localScale = Vector3.one * s;
                ApplyFxAlpha(fx.Renderer, fx.Color, 0.68f * (1f - t));
            });
            f.Color = c;
        }

        private void SpawnSlashStreak(Vector3 from, Vector3 to, Color c, float life)
        {
            Vector3 diff = to - from;
            float len = Mathf.Max(0.8f, diff.magnitude);
            var go = new GameObject("SlashStreakFx");
            go.transform.position = (from + to) * 0.5f;
            if (diff.sqrMagnitude > 0.001f)
                go.transform.rotation = Quaternion.LookRotation(diff.normalized, Vector3.up) * Quaternion.Euler(0f, 90f, 0f);
            var mat = SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.90f), SquadVisualKit.GlowTexture, true, 22);
            var q = SquadVisualKit.CreateQuadObject("Streak", go.transform, Vector3.zero, Quaternion.identity, new Vector3(len, 0.45f, 1f), mat, false, false);
            var mr = q.GetComponent<MeshRenderer>();
            var f = AddFx(go, life, (fx, t) =>
            {
                fx.Go.transform.localScale = new Vector3(1f, Mathf.Lerp(1.2f, 0.15f, t), 1f);
                ApplyFxAlpha(mr, fx.Color, 0.92f * (1f - t));
            });
            f.Color = c;
        }

        // ── HUD ─────────────────────────────────────────────────────

        private void RefreshHud(float dt)
        {
            var p = Sim.Player(Human);
            if (p.SupplyUsed > _peakSupplyUsed) _peakSupplyUsed = p.SupplyUsed;
            int idle = 0;
            for (int i = 0; i < Sim.Entities.Count; i++)
            {
                var e = Sim.Entities[i];
                if (e != null && e.Faction == Human && e.IsWorker && e.Order.Type == SquadOrderType.None) idle++;
            }

            _panelTimer -= dt;
            bool selectionChanged = _lastSelectionVersion != ActiveSelection.Version;
            bool hadPriorSelection = _lastSelectionVersion >= 0;
            bool refreshPanels = _panelTimer <= 0f || selectionChanged;
            if (refreshPanels)
            {
                var armyList = SquadTechTreeAndCounterRules.GetAllCombatUnitIds(Sim, Human);
                _cachedArmyCount = armyList != null ? armyList.Count : 0;
                _cachedGlobalQueue = SquadTechTreeAndCounterRules.BuildGlobalProductionQueue(Sim, Human);
            }

            float upkeepMul = SquadCombatRules.UpkeepMultiplier(p.SupplyUsed, Sim.UpkeepEnabled);
            // Passa "" para que SquadHud preserve o badge localizado (NONE/LIVRE/LOW/BAIXO/HIGH/ALTO) nos 7 idiomas
            _hud.SetResources(p.Minerals, p.Metals, p.Organic, p.SupplyUsed, p.SupplyCap, Sim.Time, idle, _cachedArmyCount, upkeepMul, "");

            string laneStr = p.WaveConfig.FocusLane == SquadLaneId.All
                ? ConquestLocalization.T("ctrl.lane_all", "3 Rotas", "3 Lanes")
                : p.WaveConfig.FocusLane == SquadLaneId.Top
                    ? ConquestLocalization.T("ctrl.lane_top", "Topo", "Top")
                    : p.WaveConfig.FocusLane == SquadLaneId.Bot
                        ? ConquestLocalization.T("ctrl.lane_bot", "Baixo", "Bot")
                        : ConquestLocalization.T("ctrl.lane_mid", "Meio", "Mid");
            _hud.SetWaveStatus(p.WaveConfig.AutoWavesEnabled, p.WaveConfig.WavesDispatched + 1, p.WaveConfig.WaveTimer, laneStr);
            _hud.SetTacticalStatus(Sim, Human, ActiveSelection, IsAttackMoveModeActive, IsOrbitalStrikeModeActive);
            if (refreshPanels && _cachedGlobalQueue != null)
                _hud.SetGlobalProductionQueue(_cachedGlobalQueue);
            if (_terraNovaHud != null)
            {
                bool anyGuard = false;
                if (ActiveHeroIds != null)
                {
                    for (int hi = 0; hi < ActiveHeroIds.Count; hi++)
                    {
                        var hh = Sim.GetAlive(ActiveHeroIds[hi]);
                        if (hh != null && hh.IsDefendingStance) { anyGuard = true; break; }
                    }
                }
                _terraNovaHud.HeroGuardActive = anyGuard;
                _terraNovaHud.Refresh(Sim, Human, _heroFreeMoveEnabled, dt, IsMatchPaused);
            }

            // Barras de vida flutuantes
            _hud.BeginBars();
            bool showAll = !IsExternalModalOpen() && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.altKey.isPressed;
            for (int i = 0; i < Sim.Entities.Count; i++)
            {
                var e = Sim.Entities[i];
                if (e == null || e.IsResource || !e.Alive) continue;
                if (e.IsBuilding && e.UnderConstruction) continue;
                bool sel = ActiveSelection.Selected.Contains(e.Id);
                if (!showAll && !sel && e.Hp >= e.MaxHp - 0.5f && !e.IsHero) continue;
                if (!Sim.IsVisibleTo(Human, e) || !_views.TryGetValue(e.Id, out var v)) continue;
                Vector3 barWorldPos = e.IsBuilding && e.Upgrading
                    ? v.VisualBasePosition + Vector3.up * (Mathf.Max(2.8f, v.VisualHeight + 1.1f) + 1.05f)
                    : v.TopPosition;
                var sp = _cam.Cam.WorldToScreenPoint(barWorldPos);
                if (sp.z < 0f || sp.x < -50 || sp.x > Screen.width + 50 || sp.y < -50 || sp.y > Screen.height + 50) continue;
                var col = e.Faction == Human ? Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(0.3f, 0.95f, 0.4f), e.Hp01) : e.Faction == SquadFaction.Neutral ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.25f, 0.35f);
                if (e.ShieldHp > 0f) col = Color.Lerp(col, new Color(0.28f, 0.92f, 1f), 0.55f);
                float w = e.IsBuilding ? 40f + e.Footprint * 18f : e.IsHero ? 70f : 44f;
                _hud.DrawBar(new Vector2(sp.x, sp.y), w, e.Hp01, col);
            }
            _hud.EndBars();

            if (refreshPanels)
            {
                _panelTimer = 0.12f;
                _lastSelectionVersion = ActiveSelection.Version;
                if (selectionChanged && hadPriorSelection && !_ended && ActiveSelection.Selected.Count > 0)
                {
                    var selPrim = ActiveSelection.Primary(Sim, _subgroup);
                    if (selPrim != null)
                    {
                        if (selPrim.IsBuilding) _audio?.PlaySelectBuilding();
                        else if (!selPrim.IsResource) _audio?.PlaySelectUnit();
                    }
                }
                RefreshSelectionPanel();
                _hud.SetCommands(BuildCommands());
                RefreshHeroCards();
                RefreshRallyMarker();
            }
            _fogTimer -= dt;
            if (_fogTimer <= 0f) { _fogTimer = 0.08f; _fog.UpdateFog(0.08f); }
            if (_fog != null && _cam != null && _hud != null)
            {
                _fog.SetCameraYawDegrees(_cam.Yaw);
                _hud.SetMinimapCameraLocked(_cam.FollowHero);
                if (_fog.TryGetFrustumNormalizedCorners(_cam, _minimapFrustumCorners))
                    _hud.SetMinimapFrustumQuad(_minimapFrustumCorners);
                else
                    _hud.SetMinimapFrustumQuad(null);
            }
            _miniTimer -= dt;
            if (_miniTimer <= 0f)
            {
                _miniTimer = 0.055f;
                _fog.UpdateMinimap(_cam, ActiveSelection.Selected);
                _hud.SetMinimapRelays(Sim.Relays, ActiveMap.WorldSize, Human);
            }
        }

        private void RefreshRallyMarker()
        {
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            bool show = prim != null && prim.IsBuilding && prim.Faction == Human && prim.HasRally && prim.Building.Trains.Length > 0;
            if (_rallyMarker != null)
            {
                _rallyMarker.SetActive(show);
                if (show)
                {
                    Vector3 cur = _rallyMarker.transform.position;
                    _rallyMarker.transform.position = new Vector3(prim.RallyPoint.X, cur.y, prim.RallyPoint.Z);
                }
            }
        }

        private static Texture2D LoadPortraitCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_portraitCache.TryGetValue(resourcePath, out var cached) && (ReferenceEquals(cached, null) || cached != null))
                return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            _portraitCache[resourcePath] = loaded;
            return loaded;
        }

        private static string ResolvePartyHeroCardPath(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return null;
            const string prefix = "Textures/UI/Professions/Cards/";
            switch (heroId.ToLowerInvariant())
            {
                case "party_leader":
                    return prefix + (PlanetDiscover.Core.Story.CharacterPortraitCatalog.ActiveHeroIsFemale ? "card_hero_aelira" : "card_hero_kael");
                case "party_kael": return prefix + "card_hero_kael";
                case "party_aelira": return prefix + "card_hero_aelira";
                case "party_lucien": return prefix + "card_hero_lucien_vey";
                case "party_selene": return prefix + "card_hero_selene_vaelor";
                case "party_noxian": return prefix + "card_hero_noxian_vaelor";
                case "party_valerius": return prefix + "card_hero_valerius_korr";
                case "party_rhea": return prefix + "card_hero_rhea_voss";
                case "party_angelica": return prefix + "card_hero_angelica_solis";
                case "party_dante": return prefix + "card_hero_dante_ferros";
                case "party_nyra": return prefix + "card_hero_nyra_astria";
                case "party_kieran": return prefix + "card_hero_kieran_ashvale";
                case "party_darian": return prefix + "card_hero_darian_locke";
                case "party_cibermonge": return prefix + "card_cibermonge";
                default: return null;
            }
        }

        private static Texture2D ResolveEntityPortrait(SquadEntity en)
        {
            if (en == null) return null;
            if (en.IsResource)
            {
                string resPath;
                switch (en.ResourceType)
                {
                    case PlanetResourceType.Metals:
                        resPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_metal";
                        break;
                    case PlanetResourceType.OrganicMatter:
                        resPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_organic";
                        break;
                    default:
                        resPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_crystal";
                        break;
                }
                var rp = LoadPortraitCached(resPath);
                if (rp != null) return rp;
            }
            if (en.Unit != null && !string.IsNullOrEmpty(en.Unit.PortraitPath))
            {
                var p = LoadPortraitCached(en.Unit.PortraitPath);
                if (p != null) return p;
            }
            if (en.IsHero && en.Hero != null)
            {
                string mapped = ResolvePartyHeroCardPath(en.Hero.HeroId);
                if (!string.IsNullOrEmpty(mapped))
                {
                    var mp = LoadPortraitCached(mapped);
                    if (mp != null) return mp;
                }
                string p1 = "Textures/UI/Professions/Cards/card_hero_" + en.Hero.HeroId;
                var t = LoadPortraitCached(p1);
                if (t != null) return t;
                string p2 = "Textures/UI/Professions/Cards/card_" + en.Hero.ClassId;
                t = LoadPortraitCached(p2);
                if (t != null) return t;
                string p3 = "Textures/UI/PlanetaryConquest/Generals/" + en.Hero.HeroId;
                t = LoadPortraitCached(p3);
                if (t != null) return t;
                string p4 = "Textures/UI/PlanetaryConquest/Generals/gen_archon_" + en.Hero.HeroId;
                t = LoadPortraitCached(p4);
                if (t != null) return t;
            }
            if (en.Building != null && !string.IsNullOrEmpty(en.Building.ThumbnailPath))
            {
                var p = LoadPortraitCached(en.Building.ThumbnailPath);
                if (p != null) return p;
            }
            if (en.Unit != null && !string.IsNullOrEmpty(en.Unit.IconKey))
            {
                if (_portraitCache.TryGetValue("icon:" + en.Unit.IconKey, out var cachedIcon) && cachedIcon != null)
                    return cachedIcon;
                var p = SquadVisualKit.LoadIcon(en.Unit.IconKey);
                _portraitCache["icon:" + en.Unit.IconKey] = p;
                if (p != null) return p;
            }
            if (en.Building != null && !string.IsNullOrEmpty(en.Building.IconKey))
            {
                if (_portraitCache.TryGetValue("icon:" + en.Building.IconKey, out var cachedIcon) && cachedIcon != null)
                    return cachedIcon;
                var p = SquadVisualKit.LoadIcon(en.Building.IconKey);
                _portraitCache["icon:" + en.Building.IconKey] = p;
                if (p != null) return p;
            }
            return null;
        }

        private void RefreshHeroCards()
        {
            _heroCardsScratch.Clear();
            foreach (var id in ActiveHeroIds)
            {
                var h = Sim.Get(id);
                if (h == null) continue;
                int lvl = h.Level;
                int cur = SquadCombatRules.HeroXpThresholds[Mathf.Clamp(lvl - 1, 0, 9)];
                int next = lvl >= SquadCombatRules.MaxHeroLevel ? cur : SquadCombatRules.HeroXpThresholds[lvl];
                _heroCardsScratch.Add(new SquadHeroCardData
                {
                    EntityId = id, Name = h.NamePt, Level = lvl, Hp01 = h.Hp01, Mp01 = h.MaxMana > 0 ? h.Mana / h.MaxMana : 0f,
                    Xp01 = next > cur ? (h.Xp - cur) / (float)(next - cur) : 1f, Dead = h.HeroDead, ReviveSeconds = h.ReviveTimer,
                    Selected = ActiveSelection.Selected.Contains(id),
                    Portrait = ResolveEntityPortrait(h),
                });
            }
            _hud.SetHeroCards(_heroCardsScratch);
        }

        private static string AttackTypePt(SquadAttackType t)
        {
            switch (t)
            {
                case SquadAttackType.Pierce: return ConquestLocalization.T("atk.pierce", "Perfurante", "Pierce");
                case SquadAttackType.Siege: return ConquestLocalization.T("atk.siege", "Cerco", "Siege");
                case SquadAttackType.Magic: return ConquestLocalization.T("atk.magic", "Mágico", "Magic");
                case SquadAttackType.Chaos: return ConquestLocalization.T("atk.chaos", "Caos", "Chaos");
                case SquadAttackType.Hero: return ConquestLocalization.T("atk.hero", "Herói", "Hero");
                case SquadAttackType.Spell: return ConquestLocalization.T("atk.spell", "Feitiço", "Spell");
                default: return ConquestLocalization.T("atk.normal", "Normal", "Normal");
            }
        }

        private static string ArmorTypePt(SquadArmorType t)
        {
            switch (t)
            {
                case SquadArmorType.Light: return ConquestLocalization.T("arm.light", "Leve", "Light");
                case SquadArmorType.Heavy: return ConquestLocalization.T("arm.heavy", "Pesada", "Heavy");
                case SquadArmorType.Fortified: return ConquestLocalization.T("arm.fortified", "Fortificada", "Fortified");
                case SquadArmorType.Hero: return ConquestLocalization.T("arm.hero", "Herói", "Hero");
                case SquadArmorType.Unarmored: return ConquestLocalization.T("arm.unarmored", "Sem armadura", "Unarmored");
                case SquadArmorType.Divine: return ConquestLocalization.T("arm.divine", "Divina", "Divine");
                default: return ConquestLocalization.T("arm.medium", "Média", "Medium");
            }
        }

        private static string AltitudeLayerPt(SquadAltitudeLayer layer)
        {
            if (layer == SquadAltitudeLayer.Cosmic) return ConquestLocalization.T("layer.cosmic", "CÓSMICA", "COSMIC");
            if (layer == SquadAltitudeLayer.Air) return ConquestLocalization.T("layer.air", "AÉREA", "AIR");
            return ConquestLocalization.T("layer.ground", "SOLO", "GROUND");
        }

        private static string Initials(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            var parts = name.Split(' ');
            return parts.Length > 1 && parts[1].Length > 0 ? (parts[0].Substring(0, 1) + parts[parts.Length - 1].Substring(0, 1)).ToUpperInvariant() : name.Substring(0, Math.Min(2, name.Length)).ToUpperInvariant();
        }

        private void RefreshSelectionPanel()
        {
            var sel = ActiveSelection;
            _selIdsScratch.Clear();
            foreach (var id in sel.Selected) if (Sim.GetAlive(id) != null) _selIdsScratch.Add(id);
            if (_selIdsScratch.Count == 0) { _hud.SetSelectionBadges(SquadAltitudeLayer.None, SquadUnitTags.None, SquadAttackType.Normal, SquadArmorType.Medium); _hud.ShowNothing(); return; }
            if (_selIdsScratch.Count > 1)
            {
                _selMultiScratch.Clear();
                _selEntsScratch.Clear();
                var prim = sel.Primary(Sim, _subgroup);
                for (int i = 0; i < _selIdsScratch.Count; i++) _selEntsScratch.Add(Sim.Get(_selIdsScratch[i]));
                _selEntsScratch.Sort((a, b) => SquadSelection.SortKey(a).CompareTo(SquadSelection.SortKey(b)));
                for (int i = 0; i < _selEntsScratch.Count; i++)
                {
                    var e = _selEntsScratch[i];
                    _selMultiScratch.Add((e.Id, e.IsHero ? e.NamePt + "\n" + ConquestLocalization.Format("hud.level_fmt", "Nv.{0}", "Lv.{0}", e.Level) : e.NamePt, e.Hp01, prim != null && e.RoleKey == prim.RoleKey));
                }
                if (prim != null && prim.Unit != null)
                    _hud.SetSelectionBadges(prim.EffectiveAltitudeLayer, prim.Tags, prim.Unit.AttackType, prim.Unit.ArmorType);
                else if (prim != null && prim.IsBuilding)
                    _hud.SetSelectionBadges(SquadAltitudeLayer.Ground, SquadUnitTags.Structure, SquadAttackType.Normal, SquadArmorType.Fortified);
                else
                    _hud.SetSelectionBadges(SquadAltitudeLayer.None, SquadUnitTags.None, SquadAttackType.Normal, SquadArmorType.Medium);
                _hud.ShowMulti(_selMultiScratch);
                return;
            }
            var en = Sim.Get(_selIdsScratch[0]);
            Texture portrait = ResolveEntityPortrait(en);

            string shieldTxt = en.ShieldHp > 0f ? "   " + ConquestLocalization.T("sel.shield", "Escudo", "Shield") + " " + Mathf.CeilToInt(en.ShieldHp) : "";
            string hpText = en.IsResource
                ? ConquestLocalization.Format("sel.remaining", "Restante: {0} / {1}", "Remaining: {0} / {1}", en.ResourceAmount, en.ResourceMax)
                : ConquestLocalization.T("hud.hp", "Vida", "HP") + " " + Mathf.CeilToInt(en.Hp) + " / " + Mathf.CeilToInt(en.MaxHp) + shieldTxt
                  + (en.MaxMana > 0 ? "   " + ConquestLocalization.T("hud.mp", "Mana", "MP") + " " + Mathf.FloorToInt(en.Mana) + " / " + Mathf.FloorToInt(en.MaxMana) : "");
            string stats;
            _selQueueScratch.Clear();
            float xp01 = -1f;
            if (en.IsResource)
            {
                _hud.SetSelectionBadges(SquadAltitudeLayer.Ground, SquadUnitTags.None, SquadAttackType.Normal, SquadArmorType.Unarmored);
                stats = en.ResourceType == PlanetResourceType.Metals
                    ? ConquestLocalization.T("sel.res_metals", "Veio de metal: Robôs Mineradores extraem metal e levam até a base.", "Metal vein: Mining Robots extract metals back to base.")
                    : en.ResourceType == PlanetResourceType.OrganicMatter
                        ? ConquestLocalization.T("sel.res_organic", "Nódulo de Matéria Orgânica: Robôs Mineradores extraem matéria orgânica e entregam na base.", "Organic node: Mining Robots extract organic matter back to base.")
                        : ConquestLocalization.T("sel.res_minerals", "Campo de minerais: Robôs Mineradores extraem minerais e levam até a base.", "Mineral field: Mining Robots extract minerals back to base.");
            }
            else if (en.IsBuilding)
            {
                _hud.SetSelectionBadges(SquadAltitudeLayer.Ground, SquadUnitTags.Structure, SquadAttackType.Normal, SquadArmorType.Fortified);
                int dmg = Sim.EffectiveDamage(en);
                float rng = Sim.AttackRangeOf(en);
                string lvLbl = ConquestLocalization.T("hud.level", "Nível", "Level");
                string armLbl = ConquestLocalization.T("hud.armor", "Armadura", "Armor");
                string dmgLbl = ConquestLocalization.T("hud.damage", "Dano", "Damage");
                string rngLbl = ConquestLocalization.T("hud.range", "Alcance", "Range");
                string supLbl = ConquestLocalization.T("res.supply", "Suprimento", "Supply");
                stats = $"{lvLbl} {en.StructureLevel}/{SquadStructureUpgradeRules.MaxLevel}  |  {en.Building.DescriptionPt}\n{armLbl} {Sim.EffectiveArmor(en):0} ({ArmorTypePt(SquadArmorType.Fortified)})"
                    + (dmg > 0 ? $"   {dmgLbl} {dmg}   {rngLbl} {rng:0.#}" : "")
                    + (en.Building.SupplyProvided > 0 ? $"   +{en.Building.SupplyProvided} {supLbl}" : "");
                if (en.UnderConstruction)
                    stats = ConquestLocalization.T("hud.constructing", "Construindo", "Constructing") + ": " + Mathf.RoundToInt(en.BuildProgress * 100f) + "%\n" + stats;
                foreach (var item in en.Production)
                {
                    string nm = item.IsUpgrade ? (SquadCatalog.Upgrade(item.Id)?.NamePt ?? item.Id) : (SquadCatalog.Unit(item.Id)?.NamePt ?? item.Id);
                    _selQueueScratch.Add((nm, item.Progress01));
                }
            }
            else
            {
                var u = en.Unit;
                _hud.SetSelectionBadges(en.EffectiveAltitudeLayer, en.Tags, u.AttackType, u.ArmorType);
                string atkHint = LocalizedAttackCounterSummary(u.AttackType);
                string armHint = LocalizedArmorStrengthSummary(u.ArmorType);
                string layerTxt = AltitudeLayerPt(en.EffectiveAltitudeLayer);
                string tagsExtra = "";
                if (u.IsDetector || (en.Tags & SquadUnitTags.Detector) != 0) tagsExtra += "   " + ConquestLocalization.T("tag.detector", "DETECTOR", "DETECTOR");
                if (en.IsCurrentlyCloaked) tagsExtra += "   " + ConquestLocalization.T("tag.cloaked", "FURTIVO", "CLOAKED");
                if (en.RevealedTimer > 0f) tagsExtra += "   " + ConquestLocalization.T("tag.revealed", "REVELADO", "REVEALED");
                if (en.GravityPulledTimer > 0f) tagsExtra += "   " + ConquestLocalization.T("tag.pulled", "PUXADO", "PULLED");
                if (en.EnsnareTimer > 0f) tagsExtra += "   " + ConquestLocalization.T("tag.ensnared", "PRESO", "ENSNARED");
                if (en.SiegeModeActive) tagsExtra += "   " + ConquestLocalization.T("tag.siege", "CERCO", "SIEGE");
                stats = ConquestLocalization.T("hud.damage", "Dano", "Damage") + " " + Sim.EffectiveDamage(en) + " (" + AttackTypePt(u.AttackType) + ")   "
                    + ConquestLocalization.T("hud.armor", "Armadura", "Armor") + " " + Sim.EffectiveArmor(en).ToString("0.#") + " (" + ArmorTypePt(u.ArmorType) + ")\n"
                    + ConquestLocalization.T("hud.range", "Alcance", "Range") + " " + u.AttackRange.ToString("0.#") + "   "
                    + ConquestLocalization.T("sel.speed", "Velocidade", "Speed") + " " + u.MoveSpeed.ToString("0.#") + "   [" + layerTxt + "]" + tagsExtra
                    + (en.IsWorker && en.Carry > 0 ? "   " + ConquestLocalization.T("sel.carrying", "Carregando", "Carrying") + " " + en.Carry : "")
                    + $"\n{atkHint} | {armHint}";
                if (en.IsHero)
                {
                    int lvl = en.Level;
                    int cur = SquadCombatRules.HeroXpThresholds[Mathf.Clamp(lvl - 1, 0, 9)];
                    int next = lvl >= SquadCombatRules.MaxHeroLevel ? cur : SquadCombatRules.HeroXpThresholds[lvl];
                    xp01 = next > cur ? (en.Xp - cur) / (float)(next - cur) : 1f;
                    stats = ConquestLocalization.T("hud.hero", "Herói", "Hero") + " " + ConquestLocalization.Format("hud.level_fmt", "Nv.{0}", "Lv.{0}", lvl) + "   XP " + en.Xp
                        + (next > cur ? " / " + next : " (" + ConquestLocalization.T("ctrl.max_label", "máx.", "max") + ")") + "\n" + stats;
                }
                else stats += "\n" + u.DescriptionPt;
                if (en.Faction == SquadFaction.Neutral)
                    stats += "\n" + ConquestLocalization.Format("sel.neutral_creep", "Criatura nível {0} - XP para campeões e minerais de recompensa.", "Level {0} creature - hero XP and mineral bounty.", u.Level);
            }
            string title = en.IsHero
                ? en.NamePt + "  -  " + (en.Faction == Human ? ConquestLocalization.T("sel.party_hero", "Campeão da Party", "Party Hero") : ConquestLocalization.T("sel.archon_general", "General Arconde", "Archon General"))
                : en.NamePt;
            if (!en.IsResource && en.Faction != Human)
                title += en.Faction == SquadFaction.Neutral
                    ? "  (" + ConquestLocalization.T("sel.neutral", "neutro", "neutral") + ")"
                    : "  (" + ConquestLocalization.T("sel.archon", "Arconde", "Archon") + ")";
            _hud.ShowSingle(title, Initials(en.NamePt), portrait, en.IsResource ? (en.ResourceMax > 0 ? en.ResourceAmount / (float)en.ResourceMax : 0f) : en.Hp01, hpText,
                en.MaxMana > 0 ? en.Mana / en.MaxMana : -1f, xp01, stats, en.Faction == Human ? _selQueueScratch : null);
        }

        // ── Fim de jogo (Vitória / Derrota RTS com SquadMatchReport) ─

        private void ShowEndScreen(bool victory, bool isDraw = false)
        {
            if (_ended) return;
            _ended = true;
            CancelMode();
            HideTransientOverlays();
            HideSettingsSliderPanel();
            _fog?.EndDrag();
            if (_conquestModal != null && _conquestModal.IsOpen) _conquestModal.Close();

            // Garante cursor destravado e visivel imediatamente ao abrir a tela de resultado.
            EnsureModalCursorVisible();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameCursorTheme.ForceUnlockAndShow(SquadBattleLauncher.InputOwner);

            isDraw = isDraw || Sim.IsDraw || Sim.Winner == SquadFaction.Neutral;
            if (isDraw) victory = false;

            SquadMatchOutcomeKind outcomeKind = isDraw
                ? SquadMatchOutcomeKind.Draw
                : (Sim.IsSurrender && !victory)
                    ? SquadMatchOutcomeKind.Surrender
                    : victory
                        ? SquadMatchOutcomeKind.Victory
                        : SquadMatchOutcomeKind.Defeat;

            if (isDraw) _audio?.PlayDraw();
            else if (victory) _audio?.PlayVictory();
            else _audio?.PlayDefeat();

            var report = Sim.BuildMatchReport(Human);
            if (isDraw) report.IsDraw = true;
            if (outcomeKind == SquadMatchOutcomeKind.Surrender) report.IsSurrender = true;

            var activeSession = SquadBattleLauncher.ActiveSession;
            var telemetry = SquadConquestLootCatalog.BuildTelemetryFromSim(Sim, _structuresBuilt, _peakSupplyUsed);
            bool isConquest = Sim.IsPlanetaryConquestMode;
            bool isSiege = _isSiegeDefense;
            bool isSkirmishOnly = !isConquest;
            bool isFirstClear = isConquest && !isSiege && victory && !isDraw && SquadBattleLauncher.IsCurrentMatchFirstClear();
            bool isRepeatSkirmish = isConquest && !isSiege && victory && !isDraw && !isFirstClear;
            bool isSiegeVictory = isSiege && victory && !isDraw;
            bool isSiegeDefeat = isSiege && !victory && !isDraw;

            PlanetNode rewardPlanetNode = null;
            string rewardPlanetId = !string.IsNullOrWhiteSpace(report.PlanetId)
                ? report.PlanetId.Trim()
                : (activeSession?.ActivePlanet != null && !string.IsNullOrWhiteSpace(activeSession.ActivePlanet.PlanetId)
                    ? activeSession.ActivePlanet.PlanetId.Trim()
                    : null);
            if (activeSession?.Galaxy != null && !string.IsNullOrEmpty(rewardPlanetId))
                rewardPlanetNode = activeSession.Galaxy.GetPlanetOrSecret(rewardPlanetId);

            int siegeStrength = isSiege ? SquadBattleLauncher.ActiveSiegeStrength : 1;
            if (isRepeatSkirmish)
            {
                var repeatRarity = rewardPlanetNode != null ? rewardPlanetNode.Rarity : telemetry.Rarity;
                int repeatDanger = Math.Max(1, rewardPlanetNode != null ? rewardPlanetNode.DangerLevel : telemetry.DangerLevel);
                var skirmishReward = PlanetConquestManager.ComputeRepeatSkirmishRewards(
                    repeatRarity, repeatDanger, 0, 0, 0);
                report.RewardSovereigns = skirmishReward.Sovereigns;
                report.RewardMetals = skirmishReward.Metals;
                report.RewardMinerals = skirmishReward.Minerals;
                report.RewardOrganic = skirmishReward.Organic;
                report.RewardCrystalDust = skirmishReward.CrystalDust;
            }
            else if (isSiegeVictory)
            {
                var siegeRec = (activeSession?.PlanetConquest != null && !string.IsNullOrEmpty(rewardPlanetId))
                    ? activeSession.PlanetConquest.GetRecord(rewardPlanetId)
                    : null;
                var activeSiege = (activeSession?.PlanetConquest != null && !string.IsNullOrEmpty(rewardPlanetId))
                    ? activeSession.PlanetConquest.GetActiveSiege(rewardPlanetId)
                    : null;
                int colonyLevel = siegeRec != null
                    ? Math.Max(1, siegeRec.ColonyLevel)
                    : (activeSiege != null ? Math.Max(1, activeSiege.ColonyLevel) : 1);
                var siegeRarity = rewardPlanetNode != null
                    ? rewardPlanetNode.Rarity
                    : (activeSiege != null ? activeSiege.PlanetRarity : telemetry.Rarity);
                int siegeDanger = Math.Max(1, rewardPlanetNode != null
                    ? rewardPlanetNode.DangerLevel
                    : (activeSiege != null ? activeSiege.PlanetDangerLevel : telemetry.DangerLevel));
                var siegeReward = PlanetConquestManager.ComputeSiegeVictoryRewards(
                    siegeRarity, siegeDanger, colonyLevel, siegeStrength);
                report.RewardSovereigns = siegeReward.Sovereigns;
                report.RewardMetals = siegeReward.Metals;
                report.RewardMinerals = siegeReward.Minerals;
                report.RewardOrganic = siegeReward.Organic;
                report.RewardCrystalDust = siegeReward.CrystalDust;
            }

            bool defeatCooldown = !victory && !isDraw && !isSiegeDefeat && outcomeKind == SquadMatchOutcomeKind.Defeat && SquadBattleLauncher.IsCurrentMatchDefeatOnCooldown();
            bool tooFast = !victory && !isDraw && !isSiegeDefeat && outcomeKind == SquadMatchOutcomeKind.Defeat && report.DurationSeconds < SquadBattleLauncher.MinDefeatRewardSeconds;
            bool defeatSuppressed = defeatCooldown || tooFast || isSiegeDefeat;
            string suppReason = isDraw
                ? SquadConquestLootCatalog.SuppressedDraw
                : outcomeKind == SquadMatchOutcomeKind.Surrender
                    ? SquadConquestLootCatalog.SuppressedSurrender
                    : isSiegeDefeat
                        ? "siege_defeat"
                        : tooFast
                            ? SquadConquestLootCatalog.SuppressedTooFast
                            : defeatCooldown
                                ? SquadConquestLootCatalog.SuppressedCooldown
                                : SquadConquestLootCatalog.SuppressedNone;

            bool suppressRewards = isDraw || outcomeKind == SquadMatchOutcomeKind.Surrender || defeatSuppressed;
            if (suppressRewards)
            {
                report.RewardSovereigns = 0;
                report.RewardMetals = 0;
                report.RewardMinerals = 0;
                report.RewardOrganic = 0;
                report.RewardCrystalDust = 0;
            }

            string seedKey = SquadConquestLootCatalog.BuildSeedKey(
                SquadBattleLauncher.ActiveBattleId,
                report.PlanetId,
                outcomeKind,
                Mathf.FloorToInt(Mathf.Max(0f, report.DurationSeconds)),
                report.Kills,
                report.CreepsKilled,
                report.GeneralsDefeated,
                report.RelaysHeldAtEnd);

            var lootBundle = SquadConquestLootCatalog.RollBattleLoot(
                report,
                telemetry,
                isFirstClear,
                isRepeatSkirmish,
                isSiege,
                isSkirmishOnly,
                defeatSuppressed,
                suppReason,
                seedKey,
                siegeStrength);

            int rewardSovereigns = suppressRewards ? 0 : Math.Max(0, report.RewardSovereigns);
            int metals = suppressRewards ? 0 : Math.Max(0, report.RewardMetals);
            int minerals = suppressRewards ? 0 : Math.Max(0, report.RewardMinerals);
            int organic = suppressRewards ? 0 : Math.Max(0, report.RewardOrganic);
            int rewardCrystalDust = suppressRewards ? 0 : Math.Max(0, report.RewardCrystalDust);

            string pName = !string.IsNullOrEmpty(report.PlanetNamePt)
                ? report.PlanetNamePt
                : (!string.IsNullOrEmpty(Sim.TargetPlanetName)
                    ? Sim.TargetPlanetName
                    : (!string.IsNullOrEmpty(_launchPlanetName)
                        ? _launchPlanetName
                        : ConquestLocalization.T("conquest.planet_fallback", "Planeta", "Planet")));

            string modalTitle;
            string subtitle;
            switch (outcomeKind)
            {
                case SquadMatchOutcomeKind.Draw:
                    modalTitle = T7("end.draw_title", "DRAW", "EMPATE", "EMPATE", "平局", "ÉGALITÉ", "UNENTSCHIEDEN", "تعادل");
                    subtitle = ConquestLocalization.T(
                        "end.draw_subtitle",
                        "Nenhuma cidadela resistiu ao confronto final. Nenhum espólio ou território foi reivindicado.",
                        "Neither citadel survived the final clash. No spoils or territory were claimed.");
                    break;
                case SquadMatchOutcomeKind.Surrender:
                    modalTitle = ConquestLocalization.T("end.surrender_title", "RENDIÇÃO", "SURRENDER");
                    subtitle = ConquestLocalization.T(
                        "end.surrender_subtitle",
                        "Você retirou suas forças antes do fim da batalha. Nenhuma recompensa ou espólio foi concedido.",
                        "You withdrew your forces before the battle ended. No rewards or loot were granted.");
                    break;
                case SquadMatchOutcomeKind.Victory:
                    if (isSiege)
                    {
                        modalTitle = ConquestLocalization.T("end.colony_defended", "COLÔNIA DEFENDIDA", "COLONY DEFENDED");
                        subtitle = ConquestLocalization.T(
                            "end.victory_subtitle_siege",
                            "O cerco Arconde foi rompido. As defesas coloniais resistiram e os tributos voltaram a 100%.",
                            "The Archon siege was broken. Colony defenses held and tributes return to full output.");
                    }
                    else if (isRepeatSkirmish)
                    {
                        modalTitle = ConquestLocalization.T("modal.victory", "VITÓRIA", "VICTORY");
                        subtitle = ConquestLocalization.T(
                            "end.victory_subtitle_repeat",
                            "Escaramuça repetida concluída. Recompensas reduzidas e espólios de coleta concedidos.",
                            "Repeat skirmish cleared. Reduced anti-farm rewards and salvage spoils granted.");
                    }
                    else if (isSkirmishOnly)
                    {
                        modalTitle = ConquestLocalization.T("modal.victory", "VITÓRIA", "VICTORY");
                        subtitle = ConquestLocalization.T(
                            "end.victory_subtitle_skirmish",
                            "Forças inimigas derrotadas na escaramuça. Espólios táticos garantidos para sua frota.",
                            "Enemy forces routed in skirmish combat. Tactical spoils secured for your fleet.");
                    }
                    else if (Sim.IsTerraNovaMode)
                    {
                        modalTitle = ConquestLocalization.T("modal.victory", "VITÓRIA", "VICTORY");
                        subtitle = ConquestLocalization.T(
                            "end.terra_nova_won",
                            "TERRA NOVA CONQUISTADA! A Base Inimiga foi destruída - Renda Passiva de Minerais e Matéria Orgânica ATIVADA!",
                            "TERRA NOVA CONQUERED! Enemy Base destroyed - Passive Mineral & Organic Income ACTIVATED!");
                    }
                    else
                    {
                        modalTitle = ConquestLocalization.T("modal.victory", "VITÓRIA", "VICTORY");
                        subtitle = ConquestLocalization.Format(
                            "end.conquest_won",
                            "A Cidadela Arconde de {0} foi destruída! Modo Base e Coletores LIBERADOS!",
                            "The Archon Citadel on {0} fell! Base Mode and Workers UNLOCKED!",
                            pName);
                    }
                    break;
                default:
                    modalTitle = isSiege
                        ? ConquestLocalization.T("modal.under_siege", "SOB CERCO", "UNDER SIEGE").ToUpperInvariant()
                        : ConquestLocalization.T("modal.defeat", "DERROTA", "DEFEAT");
                    if (isSiege)
                    {
                        subtitle = ConquestLocalization.Format(
                            "end.siege_lost",
                            "As forças Arcondes mantêm o cerco em {0}. Reorganize sua defesa e tente novamente.",
                            "Archon forces hold the siege on {0}. Regroup and try again.",
                            pName);
                    }
                    else if (defeatCooldown && !tooFast)
                    {
                        subtitle = T7(
                            "end.defeat_subtitle_cooldown",
                            "Salvage recovery is on cooldown. Wait before claiming defeat spoils again.",
                            "Recuperação de espólios em recarga. Aguarde antes de receber espólios de derrota novamente.",
                            "Recuperação de espólios em recarga. Aguarde antes de receber espólios de derrota novamente.",
                            "战利品回收冷却中。请稍候再领取战败补给。",
                            "Récupération du butin en recharge. Patientez avant de recevoir du butin de défaite.",
                            "Bergung befindet sich in Abklingzeit. Warte vor erneuter Niederlagenbeute.",
                            "استرداد الغنائم في فترة تهدئة. انتظر قبل استلام غنائم الهزيمة مجددًا.");
                    }
                    else if (tooFast)
                    {
                        subtitle = ConquestLocalization.T(
                            "end.defeat_subtitle_suppressed",
                            "Confronto curto demais para recuperar espólios. Lute por mais tempo na próxima tentativa.",
                            "Too brief an engagement to claim salvage. Deploy and fight longer on your next attempt.");
                    }
                    else
                    {
                        subtitle = ConquestLocalization.T(
                            "end.defeat_subtitle_salvage",
                            "Sua cidadela caiu, mas as equipes recuperaram parte dos destroços do campo de batalha.",
                            "Your citadel fell, but field crews recovered partial salvage from the wreck.");
                    }
                    break;
            }

            string passiveNote = (Sim.IsTerraNovaMode && victory && !isSiege && !isDraw)
                ? ConquestLocalization.T("conquest.passive_income", "Renda Passiva", "Passive Income") + ": "
                  + T7(
                      "end.colony_tributes_active",
                      "Colony tributes active (check Colony panel).",
                      "Tributos coloniais ativos (consulte o painel da Colônia).",
                      "Tributos coloniais ativos (consulte o painel da Colónia).",
                      "殖民地贡品已激活（请查看殖民地面板）。",
                      "Tributs coloniaux actifs (consultez le panneau de la colonie).",
                      "Kolonietribute aktiv (siehe Kolonie-Panel).",
                      "جزية المستعمرة نشطة (تحقق من لوحة المستعمرة).")
                : "";

            var comparisons = ConquestBattleLootApplier.BuildPreviewComparisons(activeSession, lootBundle);
            var itemPreviews = BuildOutcomeItemPreviews(lootBundle, comparisons, LocalizationCatalog.ActiveLanguage);
            int projectedLevels = EstimateProjectedLevelsGained(activeSession, lootBundle);
            bool hasOverflow = EstimateLootOverflow(activeSession, lootBundle, out int overflowCount);

            var vm = new SquadOutcomeScreenViewModel
            {
                Outcome = outcomeKind,
                Title = modalTitle,
                Subtitle = subtitle,
                PlanetName = pName,
                ModeBadge = ResolveOutcomeModeBadge(isConquest, isSiege, isFirstClear, isRepeatSkirmish),
                PassiveNote = passiveNote,
                IsFirstClear = isFirstClear,
                IsRepeatSkirmish = isRepeatSkirmish,
                IsSiegeDefense = isSiege,
                IsSkirmishOnly = isSkirmishOnly,
                RewardSovereigns = rewardSovereigns,
                RewardMetals = metals,
                RewardMinerals = minerals,
                RewardOrganic = organic,
                RewardCrystalDust = rewardCrystalDust,
                Telemetry = telemetry,
                LootBundle = lootBundle,
                ItemPreviews = itemPreviews,
                ProjectedLevelsGained = projectedLevels,
                HasOverflowWarning = hasOverflow,
                OverflowPreviewCount = overflowCount
            };

            const string iconStar = "Textures/UI/PlanetaryConquest/Icons/icon_pc_star";
            const string iconArmy = "Textures/UI/PlanetaryConquest/Icons/icon_pc_army";
            const string iconGate = "Textures/UI/PlanetaryConquest/Icons/icon_pc_archon_gate";

            bool canAutoFound = SquadBattleLauncher.CanAutoFoundBase;
            if (victory && !isDraw && isConquest && !isSiege && canAutoFound)
            {
                Action colonizeAction = () => SquadBattleLauncher.Exit(true, metals, minerals, organic, true, report, autoFoundBase: true, lootBundle: lootBundle);
                Action returnAction = () => SquadBattleLauncher.Exit(true, metals, minerals, organic, true, report, autoFoundBase: false, lootBundle: lootBundle);
                vm.Buttons.Add(new SquadOutcomeButtonSpec
                {
                    Label = ConquestLocalization.T("end.btn_colonize_and_claim", "COLETAR E COLONIZAR", "CLAIM & COLONIZE"),
                    IconPath = iconStar,
                    ShortcutHint = "Enter",
                    Style = SquadOutcomeButtonStyle.PrimaryGold,
                    OnClick = colonizeAction
                });
                vm.Buttons.Add(new SquadOutcomeButtonSpec
                {
                    Label = ConquestLocalization.T("modal.rematch", "Revanche", "Rematch"),
                    IconPath = iconArmy,
                    ShortcutHint = "R",
                    Style = SquadOutcomeButtonStyle.SecondaryOutline,
                    OnClick = RequestRematch
                });
                vm.Buttons.Add(new SquadOutcomeButtonSpec
                {
                    Label = ConquestLocalization.T("modal.return_star_map", "Voltar ao Mapa Estelar", "Return to Star Map"),
                    IconPath = iconGate,
                    ShortcutHint = "Esc",
                    Style = SquadOutcomeButtonStyle.Neutral,
                    OnClick = returnAction
                });
                vm.OnPrimaryShortcut = colonizeAction;
                vm.OnRematchShortcut = RequestRematch;
                vm.OnReturnShortcut = returnAction;
            }
            else if (victory && !isDraw)
            {
                Action returnAction = () => SquadBattleLauncher.Exit(true, metals, minerals, organic, true, report, autoFoundBase: false, lootBundle: lootBundle);
                vm.Buttons.Add(new SquadOutcomeButtonSpec
                {
                    Label = ConquestLocalization.T("end.btn_claim_and_return", "COLETAR E VOLTAR", "CLAIM & RETURN"),
                    IconPath = iconStar,
                    ShortcutHint = "Enter",
                    Style = SquadOutcomeButtonStyle.PrimaryGold,
                    OnClick = returnAction
                });
                vm.Buttons.Add(new SquadOutcomeButtonSpec
                {
                    Label = ConquestLocalization.T("modal.rematch", "Revanche", "Rematch"),
                    IconPath = iconArmy,
                    ShortcutHint = "R",
                    Style = SquadOutcomeButtonStyle.SecondaryOutline,
                    OnClick = RequestRematch
                });
                vm.OnPrimaryShortcut = returnAction;
                vm.OnRematchShortcut = RequestRematch;
                vm.OnReturnShortcut = returnAction;
            }
            else
            {
                Action returnAction = () => SquadBattleLauncher.Exit(true, metals, minerals, organic, false, report, autoFoundBase: false, lootBundle: lootBundle);
                vm.Buttons.Add(new SquadOutcomeButtonSpec
                {
                    Label = ConquestLocalization.T("modal.rematch", "Revanche", "Rematch"),
                    IconPath = iconArmy,
                    ShortcutHint = "R",
                    Style = SquadOutcomeButtonStyle.PrimaryGold,
                    OnClick = RequestRematch
                });
                vm.Buttons.Add(new SquadOutcomeButtonSpec
                {
                    Label = ConquestLocalization.T("modal.return_star_map", "Voltar ao Mapa Estelar", "Return to Star Map"),
                    IconPath = iconGate,
                    ShortcutHint = "Esc",
                    Style = SquadOutcomeButtonStyle.Neutral,
                    OnClick = returnAction
                });
                vm.OnPrimaryShortcut = RequestRematch;
                vm.OnRematchShortcut = RequestRematch;
                vm.OnReturnShortcut = returnAction;
            }

            _lastOutcomeVm = vm;
            _hud?.ShowConquestOutcomeScreen(vm);
        }

        private string ResolveOutcomeModeBadge(bool isConquest, bool isSiege, bool isFirstClear, bool isRepeatSkirmish)
        {
            if (isSiege)
                return T7("end.mode_siege", "SIEGE DEFENSE", "DEFESA DE CERCO", "DEFESA DE CERCO", "围城防御", "DÉFENSE DE SIÈGE", "BELAGERUNGSVERTEIDIGUNG", "دفاع الحصار");
            if (!isConquest)
                return T7("end.mode_skirmish", "SKIRMISH", "ESCARAMUÇA", "ESCARAMUÇA", "遭遇战", "ESCARMOUCHE", "SCHARMÜTZEL", "مناوشة");
            if (isFirstClear)
                return T7("end.mode_first_clear", "FIRST CLEAR", "PRIMEIRA VITÓRIA", "PRIMEIRA VITÓRIA", "首次征服", "PREMIÈRE VICTOIRE", "ERSTER SIEG", "الانتصار الأول");
            if (isRepeatSkirmish)
                return T7("end.mode_repeat", "REPEAT SKIRMISH", "REVANCHE", "DESFORRA", "重复遭遇战", "REVANCHE", "WIEDERHOLUNG", "مناوشة متكررة");
            return T7("end.mode_conquest", "CONQUEST", "CONQUISTA", "CONQUISTA", "星球征服", "CONQUÊTE", "EROBERUNG", "الفتح الكوكبي");
        }

        private static List<SquadOutcomeItemPreview> BuildOutcomeItemPreviews(
            SquadMatchLootBundle lootBundle,
            Dictionary<string, ItemHoverComparisonReport> comparisons,
            GameLanguage lang)
        {
            var previews = new List<SquadOutcomeItemPreview>();
            if (lootBundle == null || lootBundle.Items == null || lootBundle.Items.Count == 0)
                return previews;

            for (int i = 0; i < lootBundle.Items.Count; i++)
            {
                var entry = lootBundle.Items[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.ItemId))
                    continue;

                ItemDefinition def = ItemCatalog.Get(entry.ItemId);
                ItemHoverComparisonReport cmp = null;
                if (comparisons != null)
                    comparisons.TryGetValue(entry.ItemId, out cmp);

                string rawName = def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : entry.ItemId;
                string displayName = TreasureChestDisplayCatalog.CleanItemDisplayName(rawName, def);
                if (string.IsNullOrWhiteSpace(displayName))
                    displayName = entry.ItemId;

                string catKey = TreasureChestDisplayCatalog.FormatCategoryKey(def);
                string subtitle = TreasureChestModalTextCatalog.CategoryLabel(catKey, lang);
                if (cmp != null && cmp.IsEquippable && !string.IsNullOrWhiteSpace(cmp.TargetSlotDisplayName))
                    subtitle = cmp.TargetSlotDisplayName;

                string description = TreasureChestDisplayCatalog.ResolveItemDescription(entry.ItemId, def, lang);
                string effectLine = TreasureChestDisplayCatalog.CleanEffectLine(def?.SpecialEffect, def, lang);
                if (!string.IsNullOrWhiteSpace(effectLine))
                    description = string.IsNullOrWhiteSpace(description) ? effectLine : (description + "\n" + effectLine);

                string iconPath = (def != null && !string.IsNullOrWhiteSpace(def.ThumbnailResourcePath))
                    ? def.ThumbnailResourcePath
                    : TreasureChestDisplayCatalog.ResolveIconFallbackResourcePath(def);

                int sellValue = 0;
                if (cmp != null && cmp.SellPriceSovereigns > 0)
                {
                    sellValue = cmp.SellPriceSovereigns;
                }
                else if (def != null && def.CanSell && !HistoricalItemRules.IsHistorical(def) && !HistoricalItemRules.IsPet(def))
                {
                    sellValue = Math.Max(1, Mathf.RoundToInt(def.BasePrice * 0.25f * ItemCatalog.QualityPriceMultiplier(entry.Quality)));
                }

                previews.Add(new SquadOutcomeItemPreview
                {
                    Entry = entry,
                    DisplayName = displayName,
                    Subtitle = subtitle,
                    Description = description,
                    IconPath = iconPath,
                    SellValue = sellValue,
                    Comparison = cmp
                });
            }

            return previews;
        }

        private static int EstimateProjectedLevelsGained(GameSession session, SquadMatchLootBundle lootBundle)
        {
            if (session?.PlayerSquad == null || lootBundle == null || !lootBundle.HasRewards || lootBundle.HeroXpAwarded <= 0)
                return 0;

            CombatUnitState hero = null;
            for (int i = 0; i < session.PlayerSquad.Count; i++)
            {
                var u = session.PlayerSquad[i];
                if (u != null && u.IsAlive && u.IsPlayerTeam)
                {
                    hero = u;
                    break;
                }
            }
            if (hero == null) return 0;

            int level = Math.Max(1, hero.Level);
            long xp = (long)Math.Max(0, hero.Experience) + lootBundle.HeroXpAwarded;
            int gained = 0;
            while (level < ProgressionBalanceCurve.MaxHeroLevel)
            {
                int req = ExperienceSystem.XpForNextLevel(level);
                if (req <= 0 || xp < req) break;
                xp -= req;
                level++;
                gained++;
            }
            return gained;
        }

        private struct SimLootStack
        {
            public string ItemId;
            public ItemQuality Quality;
            public int Qty;
            public int MaxStack;
        }

        private static bool IsZeroSpaceLootDef(ItemDefinition def)
        {
            return def != null && (HistoricalItemRules.IsHistorical(def)
                || HistoricalItemRules.IsPet(def)
                || InventorySystem.IsFarmItem(def));
        }

        private static void MarkInventoryCells(bool[,] occupied, int startX, int startY, int w, int h)
        {
            int cols = occupied.GetLength(0);
            int rows = occupied.GetLength(1);
            int x0 = Math.Max(0, startX);
            int y0 = Math.Max(0, startY);
            int x1 = Math.Min(cols, startX + Math.Max(1, w));
            int y1 = Math.Min(rows, startY + Math.Max(1, h));
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    occupied[x, y] = true;
        }

        private static bool TryFindOpenInventoryCell(bool[,] occupied, int w, int h, out int foundX, out int foundY)
        {
            int cols = occupied.GetLength(0);
            int rows = occupied.GetLength(1);
            int cw = Math.Max(1, w);
            int ch = Math.Max(1, h);
            for (int gy = 0; gy <= rows - ch; gy++)
            {
                for (int gx = 0; gx <= cols - cw; gx++)
                {
                    bool free = true;
                    for (int dy = 0; dy < ch && free; dy++)
                    {
                        for (int dx = 0; dx < cw; dx++)
                        {
                            if (occupied[gx + dx, gy + dy])
                            {
                                free = false;
                                break;
                            }
                        }
                    }
                    if (free)
                    {
                        foundX = gx;
                        foundY = gy;
                        return true;
                    }
                }
            }
            foundX = -1;
            foundY = -1;
            return false;
        }

        private static bool EstimateLootOverflow(GameSession session, SquadMatchLootBundle lootBundle, out int overflowCount)
        {
            overflowCount = 0;
            if (session?.Inventory == null || lootBundle?.Items == null || lootBundle.Items.Count == 0)
                return false;

            var inv = session.Inventory;
            if (inv.InfiniteBackpack)
                return false;

            var simStacks = new List<SimLootStack>();
            int liveStacks = 0;
            double rawWeight = 0d;
            if (inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count; i++)
                {
                    var s = inv.Stacks[i];
                    if (s == null || s.Quantity <= 0 || string.IsNullOrWhiteSpace(s.ItemId))
                        continue;
                    string sRawId = s.ItemId.Trim();
                    var sDef = ItemCatalog.Get(sRawId) ?? ItemCatalog.Get(sRawId.ToLowerInvariant());
                    if (IsZeroSpaceLootDef(sDef))
                        continue;
                    float unitWeight = sDef != null ? Math.Max(0f, sDef.Weight) : 0.25f;
                    rawWeight += (double)unitWeight * s.Quantity;
                    liveStacks++;
                    string canonicalId = (sDef != null && !string.IsNullOrEmpty(sDef.Id)) ? sDef.Id : s.ItemId;
                    simStacks.Add(new SimLootStack
                    {
                        ItemId = canonicalId,
                        Quality = s.Quality,
                        Qty = s.Quantity,
                        MaxStack = sDef != null ? Math.Max(1, sDef.MaxStack) : Math.Max(1, s.Quantity)
                    });
                }
            }

            int cols = InventorySystem.GridColumns;
            int rows = Math.Max(InventorySystem.GridRows, inv.EffectiveGridRows);
            bool[,] occupied = new bool[cols, rows];
            if (inv.GridPlacements != null)
            {
                for (int i = 0; i < inv.GridPlacements.Count; i++)
                {
                    var p = inv.GridPlacements[i];
                    if (p == null || p.Quantity <= 0 || string.IsNullOrWhiteSpace(p.ItemId))
                        continue;
                    string pRawId = p.ItemId.Trim();
                    var pDef = ItemCatalog.Get(pRawId) ?? ItemCatalog.Get(pRawId.ToLowerInvariant());
                    if (IsZeroSpaceLootDef(pDef))
                        continue;
                    MarkInventoryCells(occupied, p.GridX, p.GridY, p.Width, p.Height);
                }
            }

            long totalOverflow = 0;
            for (int i = 0; i < lootBundle.Items.Count; i++)
            {
                var entry = lootBundle.Items[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.ItemId) || entry.Quantity <= 0)
                    continue;

                string rawId = entry.ItemId.Trim();
                var def = ItemCatalog.Get(rawId) ?? ItemCatalog.Get(rawId.ToLowerInvariant());
                if (def == null || IsZeroSpaceLootDef(def))
                    continue;

                string itemId = !string.IsNullOrEmpty(def.Id) ? def.Id : rawId;
                int maxStack = Math.Max(1, def.MaxStack);
                int itemW = Math.Max(1, def.GridWidth);
                int itemH = Math.Max(1, def.GridHeight);
                double unitW = Math.Max(0f, def.Weight);
                ItemQuality quality = entry.Quality;
                int remaining = entry.Quantity;

                while (remaining > 0)
                {
                    double effWeight = Math.Round(rawWeight, 2);
                    if (effWeight + unitW > (double)inv.MaxWeight + 0.0001d)
                    {
                        totalOverflow += remaining;
                        break;
                    }

                    int maxByWeight = unitW > 0d
                        ? Math.Max(1, (int)Math.Floor(((double)inv.MaxWeight + 0.0001d - effWeight) / unitW))
                        : remaining;

                    int merged = 0;
                    for (int sIdx = 0; sIdx < simStacks.Count; sIdx++)
                    {
                        var st = simStacks[sIdx];
                        if (st.Qty > 0
                            && string.Equals(st.ItemId, itemId, StringComparison.Ordinal)
                            && st.Quality == quality
                            && st.Qty < st.MaxStack)
                        {
                            int add = Math.Min(remaining, Math.Min(st.MaxStack - st.Qty, maxByWeight));
                            if (add <= 0) break;
                            st.Qty += add;
                            simStacks[sIdx] = st;
                            rawWeight += unitW * add;
                            remaining -= add;
                            merged = add;
                            break;
                        }
                    }
                    if (merged > 0) continue;

                    if (liveStacks + 1 > inv.MaxSlots || !TryFindOpenInventoryCell(occupied, itemW, itemH, out int gx, out int gy))
                    {
                        totalOverflow += remaining;
                        break;
                    }

                    MarkInventoryCells(occupied, gx, gy, itemW, itemH);
                    int chunk = Math.Min(remaining, Math.Min(maxStack, maxByWeight));
                    simStacks.Add(new SimLootStack
                    {
                        ItemId = itemId,
                        Quality = quality,
                        Qty = chunk,
                        MaxStack = maxStack
                    });
                    liveStacks++;
                    rawWeight += unitW * chunk;
                    remaining -= chunk;
                }
            }

            overflowCount = (int)Math.Min(int.MaxValue, totalOverflow);
            return overflowCount > 0;
        }

        private void ReplayTutorial()
        {
            if (_ended) return;
            if (Sim?.TerraNovaTutorial == null) return;
            _audio?.PlayUiClick();
            HideSettingsSliderPanel();
            if (_hud != null && _hud.ModalOpen) _hud.HideModal();
            Sim.TerraNovaTutorial.ResetForReplay();
            _hud?.PushAlert(ConquestLocalization.T("tn.objective_prefix", "[OBJETIVO] ", "[OBJECTIVE] ") + Sim.TerraNovaTutorial.StepTitle, new Color(1f, 0.88f, 0.45f));
            _panelTimer = 0f;
        }

        private void HandleTerraNovaTutorialStepChanged(TerraNovaTutorialStep next)
        {
            if (_ended || Sim == null || Sim.TerraNovaTutorial == null) return;
            if (next == TerraNovaTutorialStep.Completed)
            {
                PlanetDiscover.Presentation.UI.UserTutorialPersistence.MarkSeen(PlanetDiscover.Core.Story.UserTutorialId.TerraNovaRts);
                if (!Sim.TerraNovaTutorial.WasSkipped)
                {
                    _audio?.PlayBuildComplete();
                    _hud?.PushAlert(ConquestLocalization.T("tn.tutorial_done",
                        "[RTS] TUTORIAL CONCLUÍDO! Batalha RTS ao vivo - destrua a Base Inimiga!",
                        "[RTS] TUTORIAL COMPLETE! Live RTS battle - destroy the Enemy Base!"),
                        new Color(0.45f, 1f, 0.65f));
                }
            }
            else
            {
                _hud?.PushAlert(ConquestLocalization.T("tn.objective_prefix", "[OBJETIVO] ", "[OBJECTIVE] ") + Sim.TerraNovaTutorial.StepTitle, new Color(1f, 0.88f, 0.45f));
            }
        }

        private void BindTerraNovaOverlay()
        {
            if (_terraNovaHud == null) return;
            UnsubscribeTutorialEvents();
            if (Sim.TerraNovaTutorial != null)
            {
                _subscribedTutorial = Sim.TerraNovaTutorial;
                _subscribedTutorial.OnStepChanged += HandleTerraNovaTutorialStepChanged;
            }
            _terraNovaHud.OnReplayTutorial = ReplayTutorial;
            _terraNovaHud.OnEstablishOrUpgradeBase = () =>
            {
                bool ok = Sim.TryQuickEstablishOrUpgradeBase(Human, out string msg);
                if (ok) _audio?.PlayBuildComplete(); else _audio?.PlayError();
                _hud.PushAlert(msg, ok ? new Color(0.55f, 1f, 0.72f) : new Color(1f, 0.55f, 0.45f));
                var b = Sim.GetMainBase(Human);
                if (ok && b != null) SpawnPillar(ToWorld(b.Pos), new Color(1f, 0.86f, 0.35f));
                _panelTimer = 0f;
            };
            _terraNovaHud.OnTrainMinerRobot = () =>
            {
                bool ok = Sim.TryQuickTrainMinerRobot(Human, out string msg);
                if (ok) _audio?.PlayOrderAck(SquadOrderSfxKind.Build); else _audio?.PlayError();
                _hud.PushAlert(msg, ok ? new Color(0.45f, 1f, 0.78f) : new Color(1f, 0.55f, 0.45f));
                _panelTimer = 0f;
            };
            _terraNovaHud.OnTrainSoldier = () =>
            {
                bool ok = Sim.TryQuickTrainSoldier(Human, out string msg);
                if (ok) _audio?.PlayOrderAck(SquadOrderSfxKind.Build); else _audio?.PlayError();
                _hud.PushAlert(msg, ok ? new Color(0.55f, 0.90f, 1f) : new Color(1f, 0.55f, 0.45f));
                _panelTimer = 0f;
            };
            _terraNovaHud.OnUpgradeDefenseTower = () =>
            {
                bool ok = Sim.TryQuickBuildDefenseTower(Human, out string msg);
                if (ok) _audio?.PlayBuildPlaced(); else _audio?.PlayError();
                _hud.PushAlert(msg, ok ? new Color(0.75f, 0.90f, 1f) : new Color(1f, 0.55f, 0.45f));
                _panelTimer = 0f;
            };
            _terraNovaHud.OnTroopsAttackEnemyBase = () =>
            {
                _audio?.PlayOrderAck(SquadOrderSfxKind.Attack);
                Sim.CommandBaseTroopsAttackEnemyBase(Human);
                var eb = Sim.GetEnemyMainBase(Human);
                if (eb != null) SpawnOrderMarker(ToWorld(eb.Pos), new Color(1f, 0.3f, 0.3f));
            };
            _terraNovaHud.OnTroopsDefendBase = () =>
            {
                _audio?.PlayOrderAck(SquadOrderSfxKind.Hold);
                Sim.CommandBaseTroopsDefendBase(Human);
                var mb = Sim.GetMainBase(Human);
                if (mb != null) SpawnOrderMarker(ToWorld(mb.Pos + new Vec2(10f, 10f)), new Color(0.45f, 0.85f, 1f));
            };
            _terraNovaHud.OnTroopsFollowHero = () =>
            {
                SquadEntity targetHero = null;
                if (ActiveSelection != null)
                {
                    var prim = ActiveSelection.Primary(Sim, _subgroup);
                    if (prim != null && prim.Alive && prim.IsHero && prim.Faction == Human)
                        targetHero = prim;
                    else
                    {
                        foreach (var id in ActiveSelection.Selected)
                        {
                            var e = Sim.GetAlive(id);
                            if (e != null && e.IsHero && e.Faction == Human) { targetHero = e; break; }
                        }
                    }
                }
                if (targetHero == null && ActiveHeroIds != null)
                {
                    for (int i = 0; i < ActiveHeroIds.Count; i++)
                    {
                        var e = Sim.GetAlive(ActiveHeroIds[i]);
                        if (e != null && e.Faction == Human) { targetHero = e; break; }
                    }
                }
                if (targetHero == null)
                {
                    foreach (var e in Sim.Entities)
                    {
                        if (e.Alive && e.IsHero && e.Faction == Human) { targetHero = e; break; }
                    }
                }
                _audio?.PlayOrderAck(SquadOrderSfxKind.Move);
                int leadId = targetHero != null ? targetHero.Id : 0;
                Sim.CommandBaseTroopsFollowHero(Human, leadId);
                if (targetHero != null) SpawnOrderMarker(ToWorld(targetHero.Pos), new Color(0.88f, 0.65f, 1f));
            };
            _terraNovaHud.OnToggleHeroFreeMove = ToggleHeroFreeMove;
            _terraNovaHud.OnToggleHeroGuardStance = ToggleHeroGuardStance;
            _terraNovaHud.OnFreePlaceBuilding = buildingId =>
            {
                BeginPlace(buildingId);
                _panelTimer = 0f;
            };
            _terraNovaHud.OnSkipTutorial = () =>
            {
                _audio?.PlayUiClick();
                Sim.TerraNovaTutorial?.Skip();
                PlanetDiscover.Presentation.UI.UserTutorialPersistence.MarkSeen(PlanetDiscover.Core.Story.UserTutorialId.TerraNovaRts);
                _hud.PushAlert(ConquestLocalization.T("tn.tutorial_skipped",
                    "Tutorial pulado - Batalha RTS completa iniciada!",
                    "Tutorial skipped - full RTS battle started!"),
                    new Color(1f, 0.86f, 0.45f));
            };
        }

        private void LoadPersistedRtsSettings()
        {
            _edgePanEnabled = PlayerPrefs.GetInt(PrefEdgePanKey, 1) != 0;
            float spd = PlayerPrefs.GetFloat(PrefCamSpeedKey, 1f);
            if (float.IsNaN(spd) || float.IsInfinity(spd)) spd = 1f;
            _camSpeedMultiplier = Mathf.Clamp(spd, 0.75f, 2.0f);
            _confineCursorWhenFocused = PlayerPrefs.GetInt(PrefConfineCursorKey, 0) != 0;
        }

        private void HandleMinimapPingButton()
        {
            if (_ended || _fog == null) return;
            Vector3 target = _cam != null
                ? _cam.Focus
                : new Vector3(ActiveMap != null ? ActiveMap.WorldSize * 0.5f : 0f, 0f, ActiveMap != null ? ActiveMap.WorldSize * 0.5f : 0f);
            Color pingCol = new Color(0.35f, 0.88f, 1f, 1f);
            _fog.TriggerPing(new Vec2(target.x, target.z), pingCol);
            _audio?.PlayMinimapPing();
            _lastAlertPos = target;
            _hud?.SetCenterHint(T7(
                "ctrl.minimap_ping_sent",
                "Tactical ping sent.",
                "Ping tático enviado.",
                "Ping tático enviado.",
                "已发送战术标记。",
                "Ping tactique envoyé.",
                "Taktischer Ping gesendet.",
                "تم إرسال إشارة تكتيكية."));
        }

        private void HandleMinimapCenterBaseButton()
        {
            if (_ended || _cam == null || Sim == null) return;
            _audio?.PlayUiClick();
            var mb = Sim.GetMainBase(Human);
            Vector3 dest = mb != null
                ? ToWorld(mb.Pos)
                : (ActiveMap != null ? ToWorld(ActiveMap.ExpeditionStart) : Vector3.zero);
            _cam.FlyTo(dest);
        }

        private void HandleMinimapCameraLockToggle()
        {
            if (_ended || _cam == null) return;
            ToggleCameraFollow();
            _hud?.SetMinimapCameraLocked(_cam.FollowHero);
        }

        private void HandleMinimapGridToggle()
        {
            if (_ended) return;
            _audio?.PlayUiClick();
            _gridOverlayEnabled = !_gridOverlayEnabled;
            _hud?.SetMinimapGridVisible(_gridOverlayEnabled);
            _hud?.SetCenterHint(_gridOverlayEnabled
                ? T7("ctrl.minimap_grid_on", "Minimap grid ON.", "Grade do minimapa ATIVADA.", "Grelha do minimapa ATIVADA.", "小地图网格已开启。", "Grille de la minicarte ACTIVÉE.", "Minimap-Raster EIN.", "شبكة الخريطة المصغرة مفعلة.")
                : T7("ctrl.minimap_grid_off", "Minimap grid OFF.", "Grade do minimapa DESATIVADA.", "Grelha do minimapa DESATIVADA.", "小地图网格已关闭。", "Grille de la minicarte DÉSACTIVÉE.", "Minimap-Raster AUS.", "شبكة الخريطة المصغرة معطلة."));
        }

        private static Texture2D LoadCursorTextureCached(RtsCursorContext ctx)
        {
            if (_cursorTexCache.TryGetValue(ctx, out var cached) && cached != null)
                return cached;
            if (_cursorTexAttempted.Contains(ctx))
                return null;
            _cursorTexAttempted.Add(ctx);
            string path = RtsCursorStateRules.GetResourcePath(ctx);
            if (string.IsNullOrEmpty(path)) return null;
            var tex = Resources.Load<Texture2D>(path);
            if (tex != null) _cursorTexCache[ctx] = tex;
            return tex;
        }

        private static Color ResolveCursorTint(RtsCursorContext ctx)
        {
            switch (ctx)
            {
                case RtsCursorContext.HoverEnemy:
                case RtsCursorContext.AttackMove:
                case RtsCursorContext.OrbitalStrike:
                case RtsCursorContext.BuildInvalid:
                    return new Color(1.00f, 0.34f, 0.38f, 1f);
                case RtsCursorContext.MoveOrder:
                case RtsCursorContext.BuildValid:
                    return new Color(0.28f, 0.96f, 0.62f, 1f);
                case RtsCursorContext.Gather:
                    return new Color(1.00f, 0.84f, 0.30f, 1f);
                case RtsCursorContext.Repair:
                    return new Color(0.42f, 0.92f, 0.98f, 1f);
                case RtsCursorContext.Rally:
                case RtsCursorContext.Patrol:
                case RtsCursorContext.CastAbility:
                    return new Color(0.46f, 0.88f, 1.00f, 1f);
                case RtsCursorContext.CameraPan:
                    return new Color(0.95f, 0.82f, 0.45f, 1f);
                default:
                    return Color.white;
            }
        }

        private void ClearContextualCursorIfOwned()
        {
            if (_hasActiveCursorOverride)
            {
                CelestialManaCursorOverlay.ClearContextualCursorOverride();
                _hasActiveCursorOverride = false;
            }
            _lastCursorContext = (RtsCursorContext)(-1);
        }

        private void UpdateContextualCursorAndHover(bool extModalOpen)
        {
            bool isModal = AnyModalOpen || extModalOpen || _ended;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (isModal || mouse == null || _gamepadCursorActive || Sim == null)
            {
                _hoveredEntityId = 0;
                UpdateHoverRingVisual(0);
                ClearContextualCursorIfOwned();
                return;
            }

            _hoveredEntityId = PickHoverCandidate(MousePos());
            bool isMiddleDrag = _cam != null && _cam.IsMiddleDragging;
            bool isTarget = _mode == Mode.Target;
            bool isPlace = _mode == Mode.Place;
            bool canPlace = isPlace && LastGhostCanPlace;
            bool hoverEnemy = false;
            bool hoverAlly = false;
            bool hoverResource = false;
            bool hoverDamagedAllyBuilding = false;

            if (!isMiddleDrag && !isTarget && !isPlace && _hoveredEntityId != 0)
            {
                var he = Sim.GetAlive(_hoveredEntityId);
                if (he != null && Sim.IsVisibleTo(Human, he))
                {
                    if (he.IsResource)
                    {
                        hoverResource = true;
                    }
                    else if (he.Faction == Human)
                    {
                        hoverAlly = true;
                        if (he.IsBuilding && he.Hp < he.MaxHp - 0.5f && !he.UnderConstruction)
                            hoverDamagedAllyBuilding = true;
                    }
                    else
                    {
                        hoverEnemy = true;
                    }
                }
                else
                {
                    _hoveredEntityId = 0;
                }
            }

            var query = new RtsCursorQuery(
                isModalOpen: false,
                isMiddleDragging: isMiddleDrag,
                isTargetMode: isTarget,
                targetKind: (RtsTargetCursorKind)(int)_targetKind,
                isPlaceMode: isPlace,
                canPlace: canPlace,
                isHoveringEnemy: hoverEnemy,
                isHoveringAlly: hoverAlly,
                isHoveringResource: hoverResource,
                isHoveringDamagedAllyBuilding: hoverDamagedAllyBuilding);

            RtsCursorContext ctx = RtsCursorStateRules.ResolveContext(query);
            if (ctx != _lastCursorContext)
            {
                var tex = LoadCursorTextureCached(ctx);
                if (tex != null)
                {
                    var hs = RtsCursorStateRules.GetHotspotPx(ctx);
                    CelestialManaCursorOverlay.SetContextualCursorOverride(tex, new Vector2(hs.x, hs.y), ResolveCursorTint(ctx));
                    _hasActiveCursorOverride = true;
                    _lastCursorContext = ctx;
                }
                else
                {
                    ClearContextualCursorIfOwned();
                }
            }

            UpdateHoverRingVisual(isMiddleDrag ? 0 : _hoveredEntityId);
        }

        private void UpdateHoverRingVisual(int entityId)
        {
            if (entityId == 0 || Sim == null || _world == null || !_views.TryGetValue(entityId, out var hv) || hv == null || hv.IsDying || !hv.gameObject.activeInHierarchy)
            {
                if (_hoverRingGo != null && _hoverRingGo.activeSelf)
                    _hoverRingGo.SetActive(false);
                return;
            }

            var he = Sim.GetAlive(entityId);
            if (he == null || !Sim.IsVisibleTo(Human, he))
            {
                if (_hoverRingGo != null && _hoverRingGo.activeSelf)
                    _hoverRingGo.SetActive(false);
                return;
            }

            if (_hoverRingGo == null)
            {
                _hoverRingMat = SquadVisualKit.CreateOwnedTransparent(Color.white, SquadVisualKit.RingTexture, true, 14);
                _hoverRingGo = SquadVisualKit.GroundQuad("HoverEntityRing", _world, 1f, _hoverRingMat, 0.40f);
                _hoverRingRenderer = _hoverRingGo != null ? _hoverRingGo.GetComponent<MeshRenderer>() : null;
                if (_hoverRingMpb == null) _hoverRingMpb = new MaterialPropertyBlock();
                SetLayerRecursive(_hoverRingGo, WorldLayer);
            }

            if (_hoverRingGo == null) return;
            bool selected = ActiveSelection != null && ActiveSelection.Selected.Contains(entityId);
            float baseDiam = he.IsBuilding
                ? Mathf.Max(2.2f, he.Footprint * SquadGrid.TileSize * 1.18f)
                : Mathf.Max(1.6f, hv.PickRadius * 2.25f);
            if (selected) baseDiam *= 1.14f;
            float pulse = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 6f);
            float diam = baseDiam * pulse;

            Vector3 p = hv.transform.position;
            _hoverRingGo.transform.position = new Vector3(p.x, 0.40f, p.z);
            _hoverRingGo.transform.localScale = new Vector3(diam, diam, 1f);
            if (!_hoverRingGo.activeSelf) _hoverRingGo.SetActive(true);

            Color col;
            if (he.IsResource)
                col = new Color(1.00f, 0.84f, 0.30f, selected ? 0.44f : 0.78f);
            else if (he.Faction == Human && he.IsBuilding && he.Hp < he.MaxHp - 0.5f && !he.UnderConstruction)
                col = new Color(0.42f, 0.94f, 1.00f, selected ? 0.46f : 0.82f);
            else if (he.Faction == Human)
                col = new Color(0.28f, 0.96f, 0.62f, selected ? 0.40f : 0.74f);
            else
                col = new Color(1.00f, 0.28f, 0.34f, selected ? 0.48f : 0.84f);

            if (_hoverRingRenderer != null)
            {
                if (_hoverRingMpb == null) _hoverRingMpb = new MaterialPropertyBlock();
                _hoverRingRenderer.GetPropertyBlock(_hoverRingMpb);
                _hoverRingMpb.SetColor("_BaseColor", col);
                _hoverRingMpb.SetColor("_Color", col);
                _hoverRingRenderer.SetPropertyBlock(_hoverRingMpb);
            }
        }

        private sealed class SettingsSliderRowHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
        {
            public UnityEngine.UI.Image Target;
            public Color NormalColor;
            public Color HoverColor;

            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
            {
                if (Target != null) Target.color = HoverColor;
            }

            public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
            {
                if (Target != null) Target.color = NormalColor;
            }
        }

        private void HideSettingsSliderPanel()
        {
            if (_settingsSliderPanel != null)
            {
                _settingsSliderPanel.SetActive(false);
            }
        }

        private void RefreshSettingsSliderLabels()
        {
            _lastSettingsSliderLang = LocalizationCatalog.ActiveLanguage;
            if (_musicSliderRow != null && _musicSliderRow.LabelText != null && _musicSliderRow.LabelProvider != null)
                _musicSliderRow.LabelText.text = _musicSliderRow.LabelProvider();
            if (_ambientSliderRow != null && _ambientSliderRow.LabelText != null && _ambientSliderRow.LabelProvider != null)
                _ambientSliderRow.LabelText.text = _ambientSliderRow.LabelProvider();
            if (_sfxSliderRow != null && _sfxSliderRow.LabelText != null && _sfxSliderRow.LabelProvider != null)
                _sfxSliderRow.LabelText.text = _sfxSliderRow.LabelProvider();
        }

        private static void SyncSettingsSliderRowValue(SettingsSliderRowRefs refs, float value)
        {
            if (refs == null || refs.Slider == null) return;
            float clamped = Mathf.Clamp01(value);
            refs.Slider.SetValueWithoutNotify(clamped);
            if (refs.ValueText != null)
                refs.ValueText.text = Mathf.RoundToInt(clamped * 100f) + "%";
        }

        private void SyncSettingsSliderValues()
        {
            SyncSettingsSliderRowValue(_musicSliderRow, GameSettingsManager.MusicVolume);
            SyncSettingsSliderRowValue(_ambientSliderRow, GameSettingsManager.AmbientVolume);
            SyncSettingsSliderRowValue(_sfxSliderRow, GameSettingsManager.SfxVolume);
        }

        private void ShowSettingsSliderPanel()
        {
            if (_hud == null || _hud.Root == null) return;
            Transform desiredParent = _hud.ModalSettingsContainer != null ? (Transform)_hud.ModalSettingsContainer : _hud.Root;
            if (_settingsSliderPanel != null && _settingsSliderParent != desiredParent)
            {
                SquadVisualKit.SafeDestroy(_settingsSliderPanel);
                _settingsSliderPanel = null;
                _musicSliderRow = null;
                _ambientSliderRow = null;
                _sfxSliderRow = null;
                _musicSlider = null;
                _ambientSlider = null;
                _sfxSlider = null;
            }

            if (_settingsSliderPanel == null)
            {
                bool embeddedInModal = _hud.ModalSettingsContainer != null && desiredParent == _hud.ModalSettingsContainer;
                var panel = new GameObject("RtsPauseVolumeSliders", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                panel.transform.SetParent(desiredParent, false);
                var prt = panel.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.5f, 0.5f);
                prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.pivot = new Vector2(0.5f, 0.5f);
                prt.anchoredPosition = embeddedInModal ? Vector2.zero : new Vector2(0f, -28f);
                prt.sizeDelta = new Vector2(540f, 168f);
                var pImg = panel.GetComponent<UnityEngine.UI.Image>();
                pImg.color = new Color(0.04f, 0.04f, 0.035f, 0.90f);
                pImg.raycastTarget = true;
                var pOut = panel.AddComponent<UnityEngine.UI.Outline>();
                pOut.effectColor = new Color(0.85f, 0.71f, 0.42f, 0.50f);

                _musicSliderRow = CreateSettingsSliderRow(
                    panel.transform,
                    "Music",
                    GameSettingsManager.MusicVolume,
                    () => LocalizationCatalog.Get("music", LocalizationCatalog.ActiveLanguage),
                    48f,
                    val =>
                    {
                        float c = Mathf.Clamp01(val);
                        if (_audio != null) _audio.SetMusicVolume(c);
                        else GameSettingsManager.SetMusicVolume(c);
                    });
                _ambientSliderRow = CreateSettingsSliderRow(
                    panel.transform,
                    "Ambient",
                    GameSettingsManager.AmbientVolume,
                    () => T7("settings.ambient", "Ambient", "Ambiente", "Ambiente", "环境音", "Ambiance", "Umgebung", "المحيط"),
                    0f,
                    val =>
                    {
                        float c = Mathf.Clamp01(val);
                        if (_audio != null) _audio.SetAmbientVolume(c);
                        else GameSettingsManager.SetAmbientVolume(c);
                    });
                _sfxSliderRow = CreateSettingsSliderRow(
                    panel.transform,
                    "SFX",
                    GameSettingsManager.SfxVolume,
                    () => LocalizationCatalog.Get("sfx", LocalizationCatalog.ActiveLanguage),
                    -48f,
                    val =>
                    {
                        float c = Mathf.Clamp01(val);
                        if (_audio != null) _audio.SetSfxVolume(c);
                        else GameSettingsManager.SetSfxVolume(c);
                    });
                _musicSlider = _musicSliderRow.Slider;
                _ambientSlider = _ambientSliderRow.Slider;
                _sfxSlider = _sfxSliderRow.Slider;
                _settingsSliderPanel = panel;
                _settingsSliderParent = desiredParent;
            }

            RefreshSettingsSliderLabels();
            SyncSettingsSliderValues();
            _settingsSliderPanel.transform.SetAsLastSibling();
            _settingsSliderPanel.SetActive(true);
        }

        private static SettingsSliderRowRefs CreateSettingsSliderRow(
            Transform parent,
            string rowKey,
            float initialVal,
            Func<string> labelProvider,
            float yPos,
            Action<float> onChanged)
        {
            string labelText = labelProvider != null ? labelProvider() : rowKey;
            float clampedInit = Mathf.Clamp01(initialVal);

            var row = new GameObject("SliderRow_" + rowKey, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            row.transform.SetParent(parent, false);
            var rrt = row.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.5f, 0.5f);
            rrt.anchorMax = new Vector2(0.5f, 0.5f);
            rrt.pivot = new Vector2(0.5f, 0.5f);
            rrt.anchoredPosition = new Vector2(0f, yPos);
            rrt.sizeDelta = new Vector2(504f, 40f);
            var rowBg = row.GetComponent<UnityEngine.UI.Image>();
            Color normalBg = new Color(0.08f, 0.07f, 0.06f, 0.0f);
            Color hoverBg = new Color(0.85f, 0.71f, 0.42f, 0.14f);
            rowBg.color = normalBg;
            rowBg.raycastTarget = true;
            var hover = row.AddComponent<SettingsSliderRowHover>();
            hover.Target = rowBg;
            hover.NormalColor = normalBg;
            hover.HoverColor = hoverBg;

            var font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont
                ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            lblGo.transform.SetParent(row.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0.5f);
            lrt.anchorMax = new Vector2(0f, 0.5f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.anchoredPosition = new Vector2(10f, 0f);
            lrt.sizeDelta = new Vector2(124f, 32f);
            var lbl = lblGo.GetComponent<UnityEngine.UI.Text>();
            lbl.text = labelText;
            lbl.font = font;
            lbl.fontSize = 15;
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 10;
            lbl.resizeTextMaxSize = 15;
            lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            lbl.verticalOverflow = VerticalWrapMode.Overflow;
            lbl.color = new Color(0.95f, 0.93f, 0.88f, 1f);
            lbl.alignment = TextAnchor.MiddleLeft;
            lbl.raycastTarget = false;

            var valGo = new GameObject("Value", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            valGo.transform.SetParent(row.transform, false);
            var vrt = valGo.GetComponent<RectTransform>();
            vrt.anchorMin = new Vector2(1f, 0.5f);
            vrt.anchorMax = new Vector2(1f, 0.5f);
            vrt.pivot = new Vector2(1f, 0.5f);
            vrt.anchoredPosition = new Vector2(-10f, 0f);
            vrt.sizeDelta = new Vector2(54f, 32f);
            var valTxt = valGo.GetComponent<UnityEngine.UI.Text>();
            valTxt.text = Mathf.RoundToInt(clampedInit * 100f) + "%";
            valTxt.font = font;
            valTxt.fontSize = 15;
            valTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            valTxt.verticalOverflow = VerticalWrapMode.Overflow;
            valTxt.color = new Color(0.92f, 0.78f, 0.44f, 1f);
            valTxt.alignment = TextAnchor.MiddleRight;
            valTxt.raycastTarget = false;

            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Slider));
            sliderGo.transform.SetParent(row.transform, false);
            var srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.5f, 0.5f);
            srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.pivot = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = new Vector2(34f, 0f);
            srt.sizeDelta = new Vector2(288f, 34f);
            var sliderCatcher = sliderGo.GetComponent<UnityEngine.UI.Image>();
            sliderCatcher.color = new Color(1f, 1f, 1f, 0f);
            sliderCatcher.raycastTarget = true;

            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgrt = bgGo.GetComponent<RectTransform>();
            bgrt.anchorMin = new Vector2(0f, 0.36f);
            bgrt.anchorMax = new Vector2(1f, 0.64f);
            bgrt.offsetMin = Vector2.zero;
            bgrt.offsetMax = Vector2.zero;
            var bgImg = bgGo.GetComponent<UnityEngine.UI.Image>();
            bgImg.color = new Color(0.16f, 0.15f, 0.13f, 1f);
            bgImg.raycastTarget = false;

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            var fart = fillArea.GetComponent<RectTransform>();
            fart.anchorMin = new Vector2(0f, 0.36f);
            fart.anchorMax = new Vector2(1f, 0.64f);
            fart.offsetMin = new Vector2(9f, 0f);
            fart.offsetMax = new Vector2(-9f, 0f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fillGo.transform.SetParent(fillArea.transform, false);
            var flrt = fillGo.GetComponent<RectTransform>();
            flrt.offsetMin = Vector2.zero;
            flrt.offsetMax = Vector2.zero;
            var fillImg = fillGo.GetComponent<UnityEngine.UI.Image>();
            fillImg.color = new Color(0.32f, 0.86f, 0.98f, 1f);
            fillImg.raycastTarget = false;

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            var hart = handleArea.GetComponent<RectTransform>();
            hart.anchorMin = Vector2.zero;
            hart.anchorMax = Vector2.one;
            hart.offsetMin = new Vector2(9f, 0f);
            hart.offsetMax = new Vector2(-9f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            handleGo.transform.SetParent(handleArea.transform, false);
            var hdrt = handleGo.GetComponent<RectTransform>();
            hdrt.sizeDelta = new Vector2(18f, 22f);
            var handleImg = handleGo.GetComponent<UnityEngine.UI.Image>();
            handleImg.color = new Color(0.95f, 0.80f, 0.44f, 1f);
            handleImg.raycastTarget = true;

            var slider = sliderGo.GetComponent<UnityEngine.UI.Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = flrt;
            slider.handleRect = hdrt;
            slider.targetGraphic = handleImg;
            slider.SetValueWithoutNotify(clampedInit);
            slider.onValueChanged.AddListener(v =>
            {
                valTxt.text = Mathf.RoundToInt(Mathf.Clamp01(v) * 100f) + "%";
                onChanged?.Invoke(v);
            });
            return new SettingsSliderRowRefs
            {
                Slider = slider,
                LabelText = lbl,
                ValueText = valTxt,
                LabelProvider = labelProvider
            };
        }

        private void OpenPauseMenu()
        {
            if (_ended || IsExternalModalOpen()) return;
            HideSettingsSliderPanel();
            if (_conquestModal != null && _conquestModal.IsOpen) { _conquestModal.Close(); return; }
            if (_hud.ModalOpen) { _hud.HideModal(); return; }
            _audio?.PlayUiClick();
            string mapLabel = Sim.IsPlanetaryConquestMode
                ? ConquestLocalization.Format("ctrl.pause_map_conquest", "Conquista de {0}", "Conquest of {0}", Sim.TargetPlanetName)
                : ConquestLocalization.T("ctrl.pause_map_skirmish", "Batalha de Esquadrão - Fenda de Aurora", "Squad Battle - Aurora Rift");
            string desc = mapLabel + "\n\n" + ConquestLocalization.T("ctrl.pause_desc",
                "Destrua a Cidadela Arconde usando suas 22 Classes, Heróis Únicos, Monstros, Naves Aéreas, Torres Evoluíveis e Coletores.",
                "Destroy the Archon Citadel using your 22 Classes, Unique Heroes, Monsters, Air Ships, Upgradeable Towers and Workers.");
            var buttons = new List<(string label, Action onClick)>
            {
                (ConquestLocalization.T("modal.resume", "Continuar", "Resume"), () => { _audio?.PlayUiClick(); HideSettingsSliderPanel(); _hud.HideModal(); }),
                (ConquestLocalization.T("modal.settings", "Configurações", "Settings"), OpenPauseSettingsMenu),
                (ConquestLocalization.T("ctrl.controls_btn", "Controles", "Controls"), ShowHelp)
            };
            if (Sim.TerraNovaTutorial != null)
            {
                buttons.Add((ConquestLocalization.T("tn.hud.replay_tut", "Rever Tutorial", "Replay Tutorial"), ReplayTutorial));
            }
            buttons.Add((ConquestLocalization.T("modal.surrender", "Render-se", "Surrender"), OpenConfirmSurrenderModal));
            _hud.ShowModal(
                ConquestLocalization.T("modal.pause", "PAUSADO", "PAUSED"),
                desc,
                buttons.ToArray());
        }

        private void OpenPauseSettingsMenu()
        {
            if (_ended || IsExternalModalOpen()) return;
            _audio?.PlayUiClick();
            string audioLabel = _audioMuted
                ? ConquestLocalization.T("ctrl.audio_off", "Áudio: OFF", "Audio: OFF")
                : ConquestLocalization.T("modal.audio_on", "Áudio: ON", "Audio: ON");
            string onLabel = T7("modal.state_on", "ON", "LIGADO", "LIGADO", "开", "ACT.", "AN", "تشغيل");
            string offLabel = T7("modal.state_off", "OFF", "DESLIGADO", "DESLIGADO", "关", "DÉSACT.", "AUS", "إيقاف");
            string edgeLabel = ConquestLocalization.T("modal.edge_pan", "Deslize nas Bordas", "Edge Pan")
                + ": " + (_edgePanEnabled ? onLabel : offLabel);
            string speedLabel = ConquestLocalization.T("modal.cam_speed", "Velocidade da Câmera", "Camera Speed")
                + ": " + _camSpeedMultiplier.ToString("0.00") + "x";
            string confineLabel = T7(
                "modal.confine_cursor",
                "Confine Cursor",
                "Confinar Cursor",
                "Confinar Cursor",
                "锁定光标于窗口",
                "Confiner le curseur",
                "Cursor binden",
                "حصر المؤشر")
                + ": " + (_confineCursorWhenFocused ? onLabel : offLabel);
            string body = ConquestLocalization.T("ctrl.settings_body",
                "Ajuste áudio e controles de câmera para esta partida.",
                "Adjust audio and camera controls for this match.");

            ShowSettingsSliderPanel();
            _hud.ShowModal(
                ConquestLocalization.T("modal.settings", "Configurações", "Settings"),
                body,
                (audioLabel, () =>
                {
                    _audioMuted = !_audioMuted;
                    if (_audio != null) _audio.Muted = _audioMuted;
                    OpenPauseSettingsMenu();
                }),
                (edgeLabel, () =>
                {
                    _edgePanEnabled = !_edgePanEnabled;
                    PlayerPrefs.SetInt(PrefEdgePanKey, _edgePanEnabled ? 1 : 0);
                    PlayerPrefs.Save();
                    if (_cam != null) _cam.EdgePanEnabled = _edgePanEnabled;
                    OpenPauseSettingsMenu();
                }),
                (speedLabel, () =>
                {
                    if (_camSpeedMultiplier < 0.9f) _camSpeedMultiplier = 1.0f;
                    else if (_camSpeedMultiplier < 1.3f) _camSpeedMultiplier = 1.5f;
                    else if (_camSpeedMultiplier < 1.8f) _camSpeedMultiplier = 2.0f;
                    else _camSpeedMultiplier = 0.75f;
                    PlayerPrefs.SetFloat(PrefCamSpeedKey, _camSpeedMultiplier);
                    PlayerPrefs.Save();
                    if (_cam != null) _cam.PanSpeedMultiplier = _camSpeedMultiplier;
                    OpenPauseSettingsMenu();
                }),
                (confineLabel, () =>
                {
                    _confineCursorWhenFocused = !_confineCursorWhenFocused;
                    PlayerPrefs.SetInt(PrefConfineCursorKey, _confineCursorWhenFocused ? 1 : 0);
                    PlayerPrefs.Save();
                    if (_cam != null) _cam.ConfineCursorWhenFocused = _confineCursorWhenFocused;
                    OpenPauseSettingsMenu();
                }),
                (ConquestLocalization.T("cmd.back", "Voltar", "Back"), OpenPauseMenuFromHelp));
        }

        private void OpenConfirmSurrenderModal()
        {
            if (_ended || IsExternalModalOpen()) return;
            HideSettingsSliderPanel();
            _audio?.PlayUiClick();
            _hud.ShowModal(
                ConquestLocalization.T("modal.surrender_confirm_title", "Confirmar Rendição", "Confirm Surrender"),
                ConquestLocalization.T("modal.surrender_confirm_body",
                    "Tem certeza de que deseja abandonar esta batalha? O progresso desta partida será perdido.",
                    "Are you sure you want to abandon this battle? Progress in this match will be lost."),
                (ConquestLocalization.T("modal.confirm", "Confirmar", "Confirm"), () =>
                {
                    _hud.HideModal();
                    if (Sim == null || !Sim.Surrender(Human))
                        SquadBattleLauncher.Exit(false, 0, 0, 0, false);
                }),
                (ConquestLocalization.T("cmd.back", "Voltar", "Back"), OpenPauseMenuFromHelp));
        }

        private void ShowHelp()
        {
            if (_ended) return;
            if (IsExternalModalOpen()) return;
            HideSettingsSliderPanel();
            _audio?.PlayUiClick();
            _hud.ShowModal(
                ConquestLocalization.T("ctrl.help_title", "CONTROLES - CONQUISTA PLANETÁRIA", "CONTROLS - PLANETARY CONQUEST"),
                ConquestLocalization.T("ctrl.help_body",
                    "[V] Movimento Livre + Câmera no Herói  |  WASD: mover herói selecionado\n" +
                    "[G] Postura Defensiva do Herói (+45% DR)  |  [Y] Câmera seguir/livre\n" +
                    "Skills do Herói: Q / E / R / F (com [V] ativo) ou Alt+1..4 (sempre)  |  Q/W/E/R clássico\n" +
                    "Câmera: Setas / Bordas / Botão do meio  |  Alt+Roda gira  |  Alt+R / Home reseta  |  Ctrl+F6..F9 salva  |  F6..F9 pula\n" +
                    "[U] Upgrades (Nv.1-5)  |  [T] Classes  |  [N] Monstros/Naves  |  [I] Arconde  |  [K] Tech  |  [L] Bestiário\n" +
                    "[Z] Exército  |  [.] Ocioso  |  [B] Construir/Fechar  |  [E] Coletar (coletor)  |  [R] Reparar  |  [J] Encontro/Parar\n" +
                    "[O] Ataque Orbital  |  [A] Atacar-Mover (clássico) / [X] (livre)  |  [Space] Alertas/Herói/Base  |  Alt+Clique: ping minimapa\n" +
                    "Campeões: F1..F5 (2x centraliza)  |  Ctrl+0..9 grupos  |  Alt: barras HP  |  Esc: pausa",
                    "[V] Free-Move + Camera Follow  |  WASD: move selected hero\n" +
                    "[G] Hero Guard Stance (+45% DR)  |  [Y] Toggle Camera Follow\n" +
                    "Hero Skills: Q / E / R / F ([V] ON) or Alt+1..4 (always)  |  Q/W/E/R classic\n" +
                    "Camera: Arrows / Edges / MMB drag  |  Alt+Scroll yaw  |  Alt+R / Home reset yaw  |  Ctrl+F6..F9 save  |  F6..F9 jump\n" +
                    "[U] Upgrades (Lv.1-5)  |  [T] Classes  |  [N] Monsters/Ships  |  [I] Archon  |  [K] Tech  |  [L] Bestiary\n" +
                    "[Z] Army  |  [.] Idle  |  [B] Build/Toggle  |  [E] Gather (worker)  |  [R] Repair  |  [J] Rally/Stop\n" +
                    "[O] Orbital Strike  |  [A] Attack-Move (classic) / [X] (free-move)  |  [Space] Alerts/Hero/Base  |  Alt+Click: minimap ping\n" +
                    "Heroes: F1..F5 (2x center)  |  Ctrl+0..9 groups  |  Alt: HP bars  |  Esc: pause"),
                (ConquestLocalization.T("cmd.back", "Voltar", "Back"), OpenPauseMenuFromHelp));
        }

        private void OpenPauseMenuFromHelp() { HideSettingsSliderPanel(); _audio?.PlayUiClick(); _hud.HideModal(); OpenPauseMenu(); }
    }
}
