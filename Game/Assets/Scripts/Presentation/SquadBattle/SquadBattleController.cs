using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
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
        public bool IsMatchPaused => (_simOverride != null && _simOverride.Paused) || (Session != null && Session.Paused);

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

        private SquadRtsAudioRouter _audio;
        private bool _audioMuted;
        private bool _edgePanEnabled = true;
        private float _camSpeedMultiplier = 1f;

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
            public Vector3 WorldPos;
            public Color BaseColor;
            public float Age;
            public float Life;
            public float RiseSpeed;
            public float BaseCharSize;
            public bool Active;
        }
        private Transform _floatingRoot;
        private readonly FloatingPopup[] _floatingPopups = new FloatingPopup[MaxFloatingPopups];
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

        private sealed class RelayVisual
        {
            public int RelayId;
            public GameObject Root;
            public MeshRenderer[] PillarRenderers;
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
        private Material _groundMat;
        private Material _ownedSkyboxMat;
        private Material _prevSkyboxMat;
        private bool _hadPrevSkybox;
        private bool _hasBiomeSkybox;
        private Color _biomeClearColor = new Color(0.05f, 0.08f, 0.12f, 1f);
        private bool _anuPerimeterPropsSpawned;
        private int _localLightCount;
        private const int MaxPooledDecorPointLights = 10;
        private readonly List<(string Kind, Vector2 Pos)> _placedDecor = new List<(string, Vector2)>();
        private readonly Dictionary<int, SquadEntityView> _views = new Dictionary<int, SquadEntityView>();
        private readonly List<SquadEntityView> _dying = new List<SquadEntityView>();
        private readonly List<(GameObject go, int tx, int tz)> _decor = new List<(GameObject, int, int)>();
        private readonly List<FxItem> _fx = new List<FxItem>();
        private readonly List<RelayVisual> _relayVisuals = new List<RelayVisual>();
        private GameObject _hazardTelegraphGo;
        private MeshRenderer _hazardTelegraphRenderer;
        private Material _hazardTelegraphMat;
        private MaterialPropertyBlock _fxMpb;
        private float _panelTimer, _fogTimer, _miniTimer, _decorTimer;
        private bool _ended;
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
            _audio?.PlayUiClick();
            if (_hud != null && _hud.ModalOpen) _hud.HideModal();
            if (_conquestModal != null && _conquestModal.IsOpen) _conquestModal.Close();
            if (_launchWasConquest)
            {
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
                Init(_launchPartyIds, _launchProtagonistName, _launchDifficulty);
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
            _mode = Mode.None;
            _placeId = null;
            _buildMenu = false;
            _subgroup = 0;
            _lastSelectionVersion = -1;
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
                _audio.StartBattleAmbience(false);
            }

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
            _hud.MinimapImage.texture = _fog.MinimapTexture;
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
            _hud.PushAlert(introAlert);
            _hud.PushAlert(ConquestLocalization.T("ctrl.shortcuts_banner",
                "Atalhos: [V] WASD+Câmera | [G] Defesa | [Y] Seguir | [Z] Exército | [.] Ocioso | [B] Construir | [O] Orbital | [F1-F5] Heróis | [0-9] Grupos",
                "Shortcuts: [V] WASD+Follow | [G] Guard | [Y] Follow | [Z] Army | [.] Idle | [B] Build | [O] Orbital | [F1-F5] Heroes | [0-9] Groups"),
                new Color(0.65f, 1f, 0.85f));
            if (ActiveHeroIds.Count > 0) ActiveSelection.SetSingle(ActiveHeroIds[0]);
            SetLayerRecursive(gameObject, WorldLayer, includeUi: false);
            if (Application.isPlaying)
                InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "SquadBattleController.Conquest");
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

        public void OpenConquestCommandModal(int tabIndex)
        {
            if (_ended || _conquestModal == null) return;
            _audio?.PlayUiClick();
            if (_hud != null && _hud.ModalOpen) _hud.HideModal();
            var tab = (ConquestCommandModalTab)Mathf.Clamp(tabIndex, 0, 5);
            _conquestModal.Open(Sim, Human, tab);
            _conquestModalWasOpen = true;
        }

        private void CleanupCurrentMatch()
        {
            _audio?.StopAmbience();
            if (_conquestModal != null)
            {
                if (_conquestModal.IsOpen) _conquestModal.Close();
                SquadVisualKit.SafeDestroy(_conquestModal.gameObject);
                _conquestModal = null;
            }
            _conquestModalWasOpen = false;
            DestroyPlacementVisuals();
            if (_hud != null)
            {
                SquadVisualKit.SafeDestroy(_hud.gameObject);
                _hud = null;
            }
            _terraNovaHud = null;
            if (_cam != null)
            {
                SquadVisualKit.SafeDestroy(_cam.gameObject);
                _cam = null;
            }
            var postVol = transform.Find("SquadPostVolume");
            if (postVol != null) SquadVisualKit.SafeDestroy(postVol.gameObject);
            if (_fog != null)
            {
                _fog.Dispose();
                _fog = null;
            }
            if (_groundMat != null)
            {
                SquadVisualKit.SafeDestroy(_groundMat);
                _groundMat = null;
            }
            foreach (var rv in _relayVisuals)
            {
                if (rv.PillarMat != null) SquadVisualKit.SafeDestroy(rv.PillarMat);
                if (rv.RingMat != null) SquadVisualKit.SafeDestroy(rv.RingMat);
                if (rv.ProgressMat != null) SquadVisualKit.SafeDestroy(rv.ProgressMat);
            }
            _relayVisuals.Clear();
            if (_hazardTelegraphMat != null)
            {
                SquadVisualKit.SafeDestroy(_hazardTelegraphMat);
                _hazardTelegraphMat = null;
            }
            _hazardTelegraphGo = null;
            _hazardTelegraphRenderer = null;
            if (_ownsGroundTex && _groundTex != null)
            {
                SquadVisualKit.SafeDestroy(_groundTex);
            }
            _groundTex = null;
            _ownsGroundTex = false;
            if (_groundNormalTex != null)
            {
                SquadVisualKit.SafeDestroy(_groundNormalTex);
                _groundNormalTex = null;
            }
            if (_ownedSkyboxMat != null)
            {
                if (_hadPrevSkybox && RenderSettings.skybox == _ownedSkyboxMat)
                    RenderSettings.skybox = _prevSkyboxMat;
                SquadVisualKit.SafeDestroy(_ownedSkyboxMat);
                _ownedSkyboxMat = null;
            }
            _hadPrevSkybox = false;
            _prevSkyboxMat = null;
            _views.Clear();
            _dying.Clear();
            _decor.Clear();
            _placedDecor.Clear();
            _fx.Clear();
            _rallyMarker = null;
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
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            CleanupCurrentMatch();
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
            if (paths == null || paths.Length == 0) return null;
            int start = rng.Next(paths.Length);
            for (int i = 0; i < paths.Length; i++)
            {
                var pf = LoadPrefabCached(cache, paths[(start + i) % paths.Length]);
                if (pf != null) return pf;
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

        private Light AddLocalPointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range, bool countTowardDecorBudget = true)
        {
            if (parent == null) return null;
            if (countTowardDecorBudget)
            {
                if (_localLightCount >= MaxPooledDecorPointLights) return null;
                _localLightCount++;
            }
            var lGo = new GameObject(name);
            lGo.transform.SetParent(parent, false);
            lGo.transform.localPosition = localPos;
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << WorldLayer;
            lGo.layer = WorldLayer;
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
            _world = new GameObject("World").transform; _world.SetParent(transform, false);
            _unitsRoot = new GameObject("Entities").transform; _unitsRoot.SetParent(_world, false);
            _fxRoot = new GameObject("Fx").transform; _fxRoot.SetParent(_world, false);
            _decorRoot = new GameObject("Decor").transform; _decorRoot.SetParent(_world, false);
            _placedDecor.Clear();
            _localLightCount = 0;
            _anuPerimeterPropsSpawned = false;

            float size = ActiveMap.WorldSize;
            var theater = Sim.ActiveTheater;
            var palette = theater != null ? theater.Palette : null;
            var layoutKind = theater != null ? theater.LayoutKind : SquadTheaterLayoutKind.FendaDeAurora;
            var biome = theater != null ? theater.Biome : PlanetBiome.Temperate;

            // Terreno esculpido: textura dedicada se existir, senão procedural multi-tom guiada pela paleta e relés reais + normal map
            var custom = Resources.Load<Texture2D>("Textures/SquadBattle/Ground_FendaDeAurora");
            _groundTex = BuildGroundTextureSafe(custom, out _ownsGroundTex);
            if (_groundNormalTex != null) SquadVisualKit.SafeDestroy(_groundNormalTex);
            _groundNormalTex = custom == null ? SquadVisualKit.BuildGroundNormalMap(Sim, ActiveMap, 512, 2.35f) : null;

            _groundMat = new Material(SquadVisualKit.LitShader) { name = "SquadGround" };
            var groundTexToUse = custom != null ? custom : _groundTex;
            _groundMat.SetTexture("_BaseMap", groundTexToUse);
            _groundMat.mainTexture = groundTexToUse;
            if (_groundNormalTex != null && _groundMat.HasProperty("_BumpMap"))
            {
                _groundMat.SetTexture("_BumpMap", _groundNormalTex);
                if (_groundMat.HasProperty("_BumpScale")) _groundMat.SetFloat("_BumpScale", 1.15f);
                _groundMat.EnableKeyword("_NORMALMAP");
            }
            // Textura procedural já aplica a paleta completa do bioma (evita lavar/escurecer duplamente)
            Color groundTint = (custom != null && palette != null)
                ? Color.Lerp(Color.white, ToColor(palette.Ground) * 1.65f, 0.52f)
                : Color.white;
            groundTint.a = 1f;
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
                    go = SpawnDecorPrefab(creepRingPrefab, "CreepCampRing_" + (++k), d.Pos, d.YawDeg, 0.014f, 0f, Mathf.Max(4.5f, 6.2f * d.Scale));
                }
                else if (kind == "ruin" && ruinPrefab != null)
                {
                    hasRuinDecor = true;
                    go = SpawnDecorPrefab(ruinPrefab, "RuinedMonolith_" + (++k), d.Pos, d.YawDeg, 0f, 3.6f * Mathf.Clamp(d.Scale, 0.7f, 1.8f));
                }
                else if (kind == "spore_node" && sporeNodePrefab != null)
                {
                    go = SpawnDecorPrefab(sporeNodePrefab, "SporeNodeDecor_" + (++k), d.Pos, d.YawDeg, 0f, 1.8f * Mathf.Clamp(d.Scale, 0.7f, 1.5f));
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
                        go = SpawnDecorPrefab(dp, kind + "_" + (++k), d.Pos, yaw, y, h, fp, clampTopZero: isFloorTile);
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
                        var crysPf = PickPrefab(prefabCache, envKit.Crystals, rng);
                        if (crysPf != null)
                        {
                            var c = Instantiate(crysPf, go.transform);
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

            // Relés Táticos 3D (anu_relay_beacon com luz dinâmica por facção) + telegraph de Perigo de Bioma
            BuildRelayVisuals();
            BuildBiomeHazardTelegraphVisual();

            _fog = new SquadFogAndMinimap(Sim, Human, custom != null && custom.isReadable ? custom : _groundTex, _world);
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
                    var pf = PickPrefab(prefabCache, pool, rng);
                    if (pf == null) continue;

                    var go = Instantiate(pf, borderRoot);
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

        private GameObject SpawnDecorPrefab(GameObject prefab, string name, Vec2 pos, float yawDeg, float y, float targetHeight, float footprintMax = 0f, bool clampTopZero = false)
        {
            var go = Instantiate(prefab, _decorRoot);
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
            // Evita duplicar portões e props semelhantes já criados por SquadMapCatalog.Decor
            float dedupDist = kind == "gate" ? 16f : 4.2f;
            for (int i = 0; i < _placedDecor.Count; i++)
            {
                var pd = _placedDecor[i];
                if (pd.Kind == "floor_tile" || pd.Kind == "creep_ring") continue;
                float minD = pd.Kind == kind ? dedupDist : Mathf.Max(2.6f, clearRadius);
                if ((pd.Pos - p).sqrMagnitude < minD * minD)
                    return true;
            }
            if (Sim != null && Sim.Entities != null)
            {
                for (int i = 0; i < Sim.Entities.Count; i++)
                {
                    var e = Sim.Entities[i];
                    if (e == null || !e.Alive) continue;
                    if (e.IsBuilding)
                    {
                        float halfExtent = e.Footprint * SquadGrid.TileSize * 0.56f + clearRadius;
                        if (Mathf.Abs(pos.X - e.Pos.X) < halfExtent && Mathf.Abs(pos.Z - e.Pos.Z) < halfExtent)
                            return true;
                    }
                    else if (e.IsResource)
                    {
                        float rDist = clearRadius + 1.8f;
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
            var go = SpawnDecorPrefab(pf, name, pos, yaw, y, targetH);
            if (lightCol.HasValue)
                AddLocalPointLight(go.transform, name + "_Light", new Vector3(0f, Mathf.Max(1.6f, targetH * 0.72f), 0f), lightCol.Value, 2.3f, 13.5f);
            SetLayerRecursive(go, WorldLayer);
            _placedDecor.Add((kind, new Vector2(pos.X, pos.Z)));
            _decor.Add((go, Sim.Grid.TileX(pos.X), Sim.Grid.TileZ(pos.Z)));
            return go;
        }

        private void TrySpawnAnuPerimeterProps()
        {
            if (_anuPerimeterPropsSpawned || ActiveMap == null || !HasBuiltPrimaryCitadel(SquadFaction.Expedition))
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
                    var ringGo = SpawnDecorPrefab(creepRingPrefab, $"CreepCampRing_Camp{camp.Id}", camp.Center, i * 37f, 0.012f, 0f, ringSize);
                    SetLayerRecursive(ringGo, WorldLayer);
                    _decor.Add((ringGo, Sim.Grid.TileX(camp.Center.X), Sim.Grid.TileZ(camp.Center.Z)));
                }
            }

            // Props perimetrais ANU: somente quando a Cidadela ANU primaria ja estiver construida!
            TrySpawnAnuPerimeterProps();

            // Props perimetrais Arconde: verificam Cidadela primaria Void e deduplicam contra m.Decor / edificios
            if (HasBuiltPrimaryCitadel(SquadFaction.Void))
            {
                var v = ActiveMap.VoidStart;
                Color archonGlow = new Color(1.00f, 0.28f, 0.30f);
                PlaceFactionPropSafe("wall", SquadVisualKit.ArchonWallStraightPath, "ArchonPerimeterWall_A", new Vec2(v.X + 18f, v.Z + 9f), 0f, 3.2f);
                PlaceFactionPropSafe("wall", SquadVisualKit.ArchonWallStraightPath, "ArchonPerimeterWall_B", new Vec2(v.X + 9f, v.Z + 18f), 90f, 3.2f);
                PlaceFactionPropSafe("wall_tower", SquadVisualKit.ArchonWallTowerPath, "ArchonPerimeterTower_NE", new Vec2(v.X + 18f, v.Z + 18f), 225f, 5.4f);
                PlaceFactionPropSafe("spire", SquadVisualKit.ArchonDarkCitadelSpirePath, "ArchonCitadelSpire_NE", new Vec2(v.X + 17f, v.Z - 14f), 225f, 6.6f, archonGlow);
                PlaceFactionPropSafe("statue", SquadVisualKit.ArchonGuardianStatuePath, "ArchonStatue_L", new Vec2(v.X - 13.5f, v.Z - 21.5f), 225f, 3.6f);
                PlaceFactionPropSafe("statue", SquadVisualKit.ArchonGuardianStatuePath, "ArchonStatue_R", new Vec2(v.X - 21.5f, v.Z - 13.5f), 225f, 3.6f);
                PlaceFactionPropSafe("brazier", SquadVisualKit.ArchonCrimsonBrazierPath, "ArchonBrazier_L", new Vec2(v.X - 10.5f, v.Z - 19.5f), 0f, 2.1f, archonGlow);
                PlaceFactionPropSafe("brazier", SquadVisualKit.ArchonCrimsonBrazierPath, "ArchonBrazier_R", new Vec2(v.X - 19.5f, v.Z - 10.5f), 0f, 2.1f, archonGlow);
                PlaceFactionPropSafe("banner", SquadVisualKit.ArchonWarBannerPath, "ArchonBanner_L", new Vec2(v.X + 15f, v.Z - 11f), 225f, 3.2f);
                PlaceFactionPropSafe("banner", SquadVisualKit.ArchonWarBannerPath, "ArchonBanner_R", new Vec2(v.X - 11f, v.Z + 15f), 225f, 3.2f);
                PlaceFactionPropSafe("barricade", SquadVisualKit.ArchonBarricadePath, "ArchonBarricade_1", new Vec2(v.X - 17f, v.Z - 11f), 225f, 1.8f);
                PlaceFactionPropSafe("spire", SquadVisualKit.ArchonDefenseTurretPath, "ArchonTurretDecor", new Vec2(v.X - 18f, v.Z + 12f), 210f, 4.4f);
                PlaceFactionPropSafe("gate", SquadVisualKit.ArchonCitadelPortalPath, "ArchonPortalDecor", new Vec2(v.X - 18f, v.Z - 18f), 225f, 5.2f);
                PlaceFactionPropSafe("brazier", SquadVisualKit.ArchonDockBeaconPath, "ArchonDockBeaconDecor", new Vec2(v.X - 11f, v.Z + 18f), 225f, 4.2f, new Color(0.75f, 0.36f, 1.00f));
            }

            if (!hasRuinDecor && ruinPrefab != null)
            {
                PlaceFactionPropSafe("ruin", SquadVisualKit.PropRuinedMonolithPath, "RuinedMonolith_MidW", new Vec2(world * 0.28f, world * 0.62f), 32f, 3.8f);
                PlaceFactionPropSafe("ruin", SquadVisualKit.PropRuinedMonolithPath, "RuinedMonolith_MidE", new Vec2(world * 0.72f, world * 0.38f), 215f, 3.8f);
            }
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
                var pillarMat = new Material(SquadVisualKit.Lit(neutralCol, 0.25f, 0.85f, neutralCol * 1.4f)) { name = $"RelayPillar_{r.Id}" };
                GameObject pillarGo;
                if (pillarPrefab != null)
                {
                    pillarGo = Instantiate(pillarPrefab, root.transform);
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

                bool preserveMaterials = pillarPrefab != null || crystalPrefab != null;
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
            _hazardTelegraphMat = SquadVisualKit.CreateOwnedTransparent(new Color(1f, 0.42f, 0.16f, 0.85f), SquadVisualKit.RingTexture, true, 16);
            _hazardTelegraphGo = SquadVisualKit.GroundQuad("BiomeHazardTelegraph", _fxRoot, 1f, _hazardTelegraphMat, 0.075f);
            SetLayerRecursive(_hazardTelegraphGo, WorldLayer);
            _hazardTelegraphGo.SetActive(false);
            _hazardTelegraphRenderer = _hazardTelegraphGo.GetComponent<MeshRenderer>();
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
                    for (int ri = 0; ri < rv.PillarRenderers.Length; ri++)
                    {
                        var mr = rv.PillarRenderers[ri];
                        if (mr == null) continue;
                        var sharedMats = mr.sharedMaterials;
                        if (sharedMats == null) continue;
                        bool foundGlowSlot = false;
                        for (int si = 0; si < sharedMats.Length; si++)
                        {
                            var sm = sharedMats[si];
                            if (sm == null || string.IsNullOrEmpty(sm.name)) continue;
                            string nm = sm.name.ToLowerInvariant();
                            if (nm.Contains("glow") || nm.Contains("emis") || nm.Contains("crystal") || nm.Contains("energy") || nm.Contains("core") || nm.Contains("light") || nm.Contains("neon"))
                            {
                                mr.GetPropertyBlock(rv.RelayMpb, si);
                                rv.RelayMpb.SetColor("_EmissionColor", targetCol * (relay.Contested ? 2.2f : 1.35f));
                                mr.SetPropertyBlock(rv.RelayMpb, si);
                                foundGlowSlot = true;
                            }
                        }
                        if (!foundGlowSlot)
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

        private void SyncBiomeHazardVisual(float dt)
        {
            if (_hazardTelegraphGo == null || Sim == null) return;
            bool active = Sim.BiomeHazardTelegraphActive && Sim.ActiveHazardKind != SquadBiomeHazardKind.None;
            if (_hazardTelegraphGo.activeSelf != active) _hazardTelegraphGo.SetActive(active);
            if (!active) return;

            _hazardTelegraphGo.transform.position = new Vector3(Sim.BiomeHazardTelegraphPos.X, 0.075f, Sim.BiomeHazardTelegraphPos.Z);
            float t = Sim.BiomeHazardTelegraphTotal > 0.01f
                ? 1f - Mathf.Clamp01(Sim.BiomeHazardTelegraphRemaining / Sim.BiomeHazardTelegraphTotal)
                : 0.5f;
            float size = Mathf.Max(3f, Sim.ActiveHazardRadius * 2f) * Mathf.Lerp(0.85f, 1.08f, t);
            _hazardTelegraphGo.transform.localScale = new Vector3(size, size, 1f);
            Color hc = HazardColor(Sim.ActiveHazardKind);
            float alpha = 0.55f + 0.40f * Mathf.Abs(Mathf.Sin(_fxAnimTime * 9f));
            ApplyFxAlpha(_hazardTelegraphRenderer, hc, alpha);
        }

        private static Color HazardColor(SquadBiomeHazardKind kind)
        {
            switch (kind)
            {
                case SquadBiomeHazardKind.MagmaPulse: return new Color(1f, 0.36f, 0.12f, 1f);
                case SquadBiomeHazardKind.IonicTide: return new Color(0.28f, 0.90f, 1f, 1f);
                case SquadBiomeHazardKind.SporeStorm: return new Color(0.42f, 0.96f, 0.36f, 1f);
                case SquadBiomeHazardKind.AetherFissure: return new Color(0.82f, 0.46f, 1f, 1f);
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
                if (chosen == null) continue;
                var tile = Instantiate(chosen, laneRoot);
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
            void SpawnLaneBridge(GameObject bridgePrefab, string brName, Vector3 wp)
            {
                if (bridgePrefab == null) return;
                var br = Instantiate(bridgePrefab, laneRoot);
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

            SpawnLaneBridge(anuBridge, "AnuLaneBridge", new Vector3(Mathf.Lerp(a.X, b.X, 0.34f), 0f, Mathf.Lerp(a.Z, b.Z, 0.34f)));
            SpawnLaneBridge(archonBridge, "ArchonLaneBridge", new Vector3(Mathf.Lerp(a.X, b.X, 0.66f), 0f, Mathf.Lerp(a.Z, b.Z, 0.66f)));
        }

        private Texture2D BuildGroundTextureSafe(Texture2D custom, out bool ownsTexture)
        {
            if (custom != null && custom.isReadable)
            {
                ownsTexture = false;
                return custom;
            }
            ownsTexture = true;
            return SquadVisualKit.BuildGroundTexture(Sim, ActiveMap, 1024);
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
            bool paused = AnyModalOpen || _ended;
            if (_simOverride != null)
            {
                _simOverride.Paused = paused;
                _frameEventsOverride.Clear();
                if (!paused)
                {
                    _simAccumulator += dt;
                    int guard = 0;
                    while (_simAccumulator >= SquadBattleSim.FixedStep && guard++ < 12)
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
            bool matchPaused = IsMatchPaused;
            if (!matchPaused)
                _fxAnimTime += dt;
            SyncViews(dt, matchPaused);
            if (!matchPaused)
            {
                SyncRelayVisuals(dt);
                SyncBiomeHazardVisual(dt);
                TickFx(dt);
                TickFloatingPopups(dt);
            }
            if (!_ended) TickInput(dt);
            RefreshQueuedBuildMarkers();
            UpdateRallyBeam();
            _cam.FreeHeroMoveActive = _heroFreeMoveEnabled;
            _cam.Tick(dt, _hud.IsPointerOverHud(MousePos()), !AnyModalOpen && !IsExternalModalOpen(), _heroFreeMoveEnabled);
            RefreshHud(dt);
            _conquestModalWasOpen = _conquestModal != null && _conquestModal.IsOpen;
        }

        private void HandleTacticalEvent(SquadTacticalEvent ev)
        {
            var at = ToWorld(ev.Point);
            switch (ev.Type)
            {
                case SquadTacticalEventType.RelayCaptured:
                {
                    Color col = ev.Faction == Human ? new Color(0.28f, 1f, 0.72f) : new Color(1f, 0.24f, 0.36f);
                    SpawnPillar(at, col);
                    SpawnRing(at, col, Mathf.Max(6f, ev.Radius * 1.4f), 0.9f);
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z), col);
                    if (ev.Faction == Human) _audio?.PlayBuildComplete();
                    else _audio?.PlayWarningHorn();
                    _lastAlertPos = at;
                    break;
                }
                case SquadTacticalEventType.RelayNeutralized:
                {
                    Color col = new Color(1f, 0.84f, 0.30f);
                    SpawnRing(at, col, Mathf.Max(5f, ev.Radius), 0.75f);
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z), col);
                    break;
                }
                case SquadTacticalEventType.OrbitalStrikeTelegraph:
                {
                    Color col = ev.Faction == Human ? new Color(0.35f, 0.96f, 1f) : new Color(1f, 0.32f, 0.42f);
                    SpawnRing(at, col, Mathf.Max(6f, ev.Radius * 2f), SquadBattleSim.OrbitalStrikeTelegraphSeconds);
                    SpawnPillar(at, col);
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z), col);
                    if (ev.Faction != Human) _audio?.PlayWarningHorn();
                    _lastAlertPos = at;
                    _hud?.PushAlert(ev.Faction == Human
                        ? ConquestLocalization.T("tactical.orbital_locked", "[ORBITAL] Feixe travado! Impacto em 1.8s.", "[ORBITAL] Beam locked! Impact in 1.8s.")
                        : ConquestLocalization.T("tactical.enemy_orbital", "[ALERTA] Ataque orbital inimigo detectado!", "[ALERT] Enemy orbital strike detected!"), col);
                    break;
                }
                case SquadTacticalEventType.OrbitalStrikeImpact:
                {
                    Color col = ev.Faction == Human ? new Color(0.45f, 0.96f, 1f) : new Color(1f, 0.30f, 0.28f);
                    SpawnPillar(at, Color.white);
                    SpawnRing(at, col, Mathf.Max(10f, ev.Radius * 2.4f), 1.0f);
                    SpawnBurst(at + Vector3.up * 2.5f, col, Mathf.Max(8f, ev.Radius * 1.4f), 0.95f);
                    _audio?.PlayExplosion(true);
                    _cam?.TriggerShake(0.65f, 0.45f);
                    break;
                }
                case SquadTacticalEventType.BiomeHazardTelegraph:
                {
                    Color hc = HazardColor(ev.HazardKind);
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z), hc);
                    _audio?.PlayWarningHorn();
                    _hud?.PushAlert(BiomeHazardTelegraphMessage(ev.HazardKind), hc);
                    break;
                }
                case SquadTacticalEventType.BiomeHazardStrike:
                {
                    Color hc = HazardColor(ev.HazardKind);
                    SpawnPillar(at, hc);
                    SpawnRing(at, hc, Mathf.Max(7f, ev.Radius * 2.1f), 0.85f);
                    SpawnBurst(at + Vector3.up * 1.8f, hc, Mathf.Max(5f, ev.Radius * 1.1f), 0.75f);
                    _audio?.PlayExplosion(false);
                    _cam?.TriggerShake(0.32f, 0.25f);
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
            }
            if (!matchPaused)
            {
                for (int i = _dying.Count - 1; i >= 0; i--)
                {
                    if (_dying[i] == null || !_dying[i].TickDeath(dt)) { if (_dying[i] != null) Destroy(_dying[i].gameObject); _dying.RemoveAt(i); }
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
            else Destroy(v.gameObject);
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

        private void HandleEvent(SquadEvent ev)
        {
            switch (ev.Type)
            {
                case SquadEventType.Spawned:
                    EnsureView(Sim.Get(ev.SourceId));
                    break;
                case SquadEventType.Died:
                {
                    var e = Sim.Get(ev.SourceId);
                    bool wasResource = e == null && ev.Faction == SquadFaction.Neutral && _views.TryGetValue(ev.SourceId, out var rv) && rv.Kind == SquadEntityKind.Resource;
                    bool tileSeen = !Sim.FogEnabled || Sim.IsTileVisible(Human, Sim.Grid.TileX(ev.Point.X), Sim.Grid.TileZ(ev.Point.Z));
                    bool seenDeath = ev.Faction == Human
                        || (tileSeen && (e == null || Sim.IsVisibleTo(Human, e)));
                    Vector3 deathPos = _views.TryGetValue(ev.SourceId, out var dv) && dv != null ? dv.CenterPosition : ToWorld(ev.Point) + Vector3.up * 1.5f;
                    if (seenDeath && !wasResource && dv != null)
                    {
                        if (dv.Kind == SquadEntityKind.Building)
                        {
                            SpawnBurst(deathPos, new Color(1f, 0.55f, 0.2f), 6f, 0.9f);
                            _audio?.PlayExplosion(true);
                            bool isCitadel = e != null && e.IsPrimaryCitadel;
                            _cam?.TriggerShake(isCitadel ? 0.95f : 0.35f, isCitadel ? 0.70f : 0.25f);
                        }
                        else if (dv.FlightAltitude > 2f)
                        {
                            SpawnBurst(deathPos, new Color(1f, 0.62f, 0.26f), 4.2f, 0.65f);
                            _audio?.PlayExplosion(true);
                        }
                        if (ev.Faction != Human && e != null && e.Unit != null && e.Unit.BountyMinerals > 0)
                        {
                            SpawnFloatingPopup(deathPos + Vector3.up * 0.8f, FormatSignedInt(e.Unit.BountyMinerals, true), new Color(1f, 0.86f, 0.30f), 1.05f, 0.14f);
                        }
                    }
                    RemoveView(ev.SourceId, !wasResource);
                    if (e != null && e.IsHero && e.Faction == Human)
                    {
                        _audio?.PlayWarningHorn();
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
                    bool hitTileSeen = !Sim.FogEnabled || Sim.IsTileVisible(Human, Sim.Grid.TileX(ev.Point.X), Sim.Grid.TileZ(ev.Point.Z));
                    bool seenHit = victim != null
                        ? (victim.Faction == Human || (hitTileSeen && Sim.IsVisibleTo(Human, victim)))
                        : hitTileSeen;
                    if (victim != null && _views.TryGetValue(victim.Id, out var hv) && hv != null)
                    {
                        var attacker = ev.SourceId != 0 ? (Sim.GetAlive(ev.SourceId) ?? Sim.Get(ev.SourceId)) : null;
                        hv.TriggerHitReaction(victim.IsDefendingStance, attacker != null ? (Vector3?)ToWorld(attacker.Pos) : null);
                        if (seenHit && ev.Amount > 0)
                        {
                            bool heavy = ev.Amount >= 28 || (attacker != null && (attacker.IsHero || attacker.IsBuilding));
                            _audio?.PlayHit(heavy);
                            Color dmgCol = victim.Faction == Human ? new Color(1f, 0.38f, 0.34f) : (heavy ? new Color(1f, 0.82f, 0.30f) : new Color(0.96f, 0.96f, 0.92f));
                            SpawnFloatingPopup(hv.TopPosition + Vector3.up * 0.35f, FormatSignedInt(ev.Amount, false), dmgCol, 0.72f, heavy ? 0.135f : 0.105f);
                        }
                    }
                    else if (seenHit && ev.Amount > 0)
                    {
                        _audio?.PlayHit(ev.Amount >= 28);
                    }
                    break;
                }
                case SquadEventType.ResourceDelivered:
                {
                    if (ev.Faction == Human && ev.Amount > 0)
                    {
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
                    if (_views.TryGetValue(src.Id, out var sv) && src.IsUnitLike) sv.TriggerAttack(src);
                    bool seen = Sim.IsVisibleTo(Human, src) || Sim.IsTileVisible(Human, Sim.Grid.TileX(ev.Point.X), Sim.Grid.TileZ(ev.Point.Z));
                    if (!seen) break;
                    var from = sv != null ? sv.CenterPosition : ResolveEntityCenter(src.Id, src.Pos, src.IsBuilding ? src.Building.ModelHeight * 0.85f : 1.2f);
                    if (src.IsBuilding && sv != null) from = sv.transform.position + Vector3.up * (src.Building.ModelHeight * 0.88f);
                    var to = ResolveEntityCenter(ev.TargetId, ev.Point, 1.0f);
                    var col = SquadVisualKit.FactionColor(src.Faction);
                    bool heavy = (src.Unit != null && src.Unit.SplashRadius > 0f) || (src.IsBuilding && SquadStructureUpgradeRules.TowerSplashRadius(src.StructureLevel) > 0f);
                    if (ev.Amount == 1) SpawnProjectile(from, to, col, heavy);
                    else SpawnBurst(to, col, 0.9f, 0.18f);
                    break;
                }
                case SquadEventType.Cast:
                {
                    var src = Sim.Get(ev.SourceId);
                    if (src == null)
                    {
                        if (ev.AbilityKind == SquadAbilityKind.SuicideDetonate)
                        {
                            bool seenBlast = ev.Faction == Human || !Sim.FogEnabled || Sim.IsTileVisible(Human, Sim.Grid.TileX(ev.Point.X), Sim.Grid.TileZ(ev.Point.Z));
                            if (seenBlast)
                            {
                                var blastGround = ToWorld(ev.Point);
                                var blastCenter = blastGround + Vector3.up * 1.1f;
                                SpawnAbilityKindVfx(null, SquadAbilityKind.SuicideDetonate, 3.0f, blastGround, blastCenter, blastGround, blastCenter);
                            }
                        }
                        break;
                    }
                    var atGround = ToWorld(ev.Point);
                    var srcPos = ToWorld(src.Pos);
                    var srcCenter = ResolveEntityCenter(src.Id, src.Pos, 1.4f);
                    var targetCenter = ResolveEntityCenter(ev.TargetId, ev.Point, 1.2f);
                    if (_views.TryGetValue(src.Id, out var cv)) cv.TriggerCast(ev.Text, targetCenter);
                    if (!Sim.IsVisibleTo(Human, src)) break;
                    if (ev.Amount < 0)
                    {
                        SpawnAbilityKindVfx(src, ev.AbilityKind, 3.0f, srcPos, srcCenter, atGround, targetCenter);
                        break;
                    }
                    SquadAbilityDef a = Sim.GetAbilityAtSlot(src, ev.Amount);
                    SquadAbilityKind kind = a != null ? a.Kind : ev.AbilityKind;
                    float radius = a != null ? a.Radius : 2.8f;
                    SpawnAbilityKindVfx(src, kind, radius, srcPos, srcCenter, atGround, targetCenter);
                    if (kind == SquadAbilityKind.Heal && a != null && a.Power > 0)
                        SpawnFloatingPopup(targetCenter + Vector3.up * 1.2f, FormatSignedInt(a.Power, true), new Color(0.36f, 1.0f, 0.56f), 0.90f, 0.13f);
                    if (a != null && src.IsHero && src.Faction == Human) _hud.PushAlert(src.NamePt + ": " + a.NamePt, new Color(0.85f, 0.9f, 1f));
                    break;
                }
                case SquadEventType.LevelUp:
                {
                    var h = Sim.Get(ev.SourceId);
                    if (h == null) break;
                    SpawnPillar(ToWorld(h.Pos), new Color(1f, 0.85f, 0.35f));
                    if (h.Faction == Human)
                    {
                        _audio?.PlayBuildComplete();
                        string unlock = "";
                        if (h.Hero != null) foreach (var ab in h.Hero.Abilities) if (ab.RequiredHeroLevel == ev.Amount) unlock = "  " + ConquestLocalization.Format("evt.new_ability", "Nova habilidade: {0}!", "New ability: {0}!", ab.NamePt);
                        _hud.PushAlert(ConquestLocalization.Format("evt.hero_level_up", "{0} alcançou o nível {1}!", "{0} reached level {1}!", h.NamePt, ev.Amount) + unlock, new Color(1f, 0.85f, 0.35f));
                    }
                    break;
                }
                case SquadEventType.StructureUpgraded:
                    SpawnPillar(ToWorld(ev.Point), ev.Faction == Human ? new Color(1f, 0.86f, 0.32f) : new Color(0.95f, 0.25f, 0.55f));
                    if (ev.Faction == Human)
                    {
                        _audio?.PlayBuildComplete();
                        _hud.PushAlert(ConquestLocalization.T("cmd.upgrade", "UPGRADE", "UPGRADE").ToUpperInvariant() + ": " + ev.Text, new Color(1f, 0.88f, 0.42f));
                    }
                    break;
                case SquadEventType.WaveSpawned:
                    if (ev.Faction == Human) _hud.PushAlert("" + ev.Text, new Color(0.55f, 0.96f, 1f));
                    break;
                case SquadEventType.BuildingPlaced:
                    if (ev.Faction == Human) _audio?.PlayBuildPlaced();
                    break;
                case SquadEventType.BuildingComplete:
                    TrySpawnAnuPerimeterProps();
                    if (ev.Faction == Human)
                    {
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
                        _audio?.PlayBuildComplete();
                        _hud.PushAlert(ConquestLocalization.Format("evt.research_complete", "Pesquisa concluída: {0} (nível {1})", "Research complete: {0} (level {1})", ev.Text, ev.Amount), new Color(0.6f, 0.9f, 1f));
                    }
                    break;
                case SquadEventType.Alert:
                    if (ev.Faction == Human) _hud.PushAlert(ev.Text, new Color(1f, 0.75f, 0.45f));
                    break;
                case SquadEventType.UnderAttack:
                    if (ev.Faction == Human)
                    {
                        _audio?.PlayWarningHorn();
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
                        _audio?.PlayUnitReady();
                        _hud.PushAlert(ConquestLocalization.Format("evt.hero_revived", "{0} voltou ao campo de batalha!", "{0} returned to the battlefield!", ev.Text), new Color(1f, 0.85f, 0.35f));
                    }
                    break;
                case SquadEventType.Victory:
                case SquadEventType.Defeat:
                    ShowEndScreen(ev.Type == SquadEventType.Victory);
                    break;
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
                    _audio?.PlayExplosion(false);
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
                    _audio?.PlayExplosion(true);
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

        // Efeitos leves (tempo não escalado, MaterialPropertyBlock zero-leak e OnExpire garantido)
        private FxItem AddFx(GameObject go, float life, Action<FxItem, float> tick, Action onExpire = null)
        {
            SetLayerRecursive(go, WorldLayer);
            go.transform.SetParent(_fxRoot, true);
            var f = new FxItem { Go = go, Renderer = go.GetComponentInChildren<MeshRenderer>(), Life = life, Tick = tick, OnExpire = onExpire };
            _fx.Add(f);
            return f;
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
                }
                go.layer = WorldLayer;
                go.SetActive(false);
                _floatingPopups[i] = new FloatingPopup
                {
                    Go = go,
                    Tr = go.transform,
                    Text = tm,
                    BaseCharSize = 0.12f,
                    Active = false
                };
            }
        }

        private void SpawnFloatingPopup(Vector3 worldPos, string text, Color color, float life = 0.8f, float charSize = 0.12f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!_floatingInitialized) EnsureFloatingPopupPool();
            if (!_floatingInitialized) return;

            int idx = _floatingCursor;
            _floatingCursor = (_floatingCursor + 1) % MaxFloatingPopups;
            ref FloatingPopup p = ref _floatingPopups[idx];
            if (p.Go == null || p.Text == null) return;

            p.WorldPos = worldPos;
            p.BaseColor = color;
            p.Age = 0f;
            p.Life = Mathf.Max(0.25f, life);
            p.RiseSpeed = 2.0f;
            p.BaseCharSize = charSize;
            p.Active = true;
            p.Text.text = text;
            p.Text.characterSize = charSize;
            p.Text.color = color;
            p.Tr.position = worldPos;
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
                Color c = p.BaseColor;
                c.a = 1f - t * t;
                p.Text.color = c;
            }
        }

        private void TickFx(float dt)
        {
            _currentFxDt = dt;
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var f = _fx[i];
                f.T += dt;
                if (f.Go == null || f.T >= f.Life)
                {
                    var expireCb = f.OnExpire;
                    f.OnExpire = null;
                    if (f.Go != null) Destroy(f.Go);
                    _fx.RemoveAt(i);
                    expireCb?.Invoke();
                    continue;
                }
                f.Tick?.Invoke(f, Mathf.Clamp01(f.T / Mathf.Max(0.001f, f.Life)));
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

        private void SpawnProjectile(Vector3 from, Vector3 to, Color c, bool heavy)
        {
            if (!_boltPrefabLoaded)
            {
                _cachedBoltPrefab = Resources.Load<GameObject>(TnRtsEnergyBoltPath);
                _boltPrefabLoaded = true;
            }
            var boltPrefab = _cachedBoltPrefab;
            GameObject go;
            float s = heavy ? 1.55f : 0.75f;
            if (boltPrefab != null)
            {
                go = Instantiate(boltPrefab);
                go.name = "RtsEnergyBolt";
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                go.transform.position = from;
                go.transform.localScale = Vector3.one * s;
                var projMat = SquadVisualKit.Lit(c, 0f, 0.9f, c * 4f);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r == null) continue;
                    int slotCount = Math.Max(1, r.sharedMaterials != null ? r.sharedMaterials.Length : 1);
                    var mats = new Material[slotCount];
                    for (int mi = 0; mi < slotCount; mi++) mats[mi] = projMat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                go = SquadVisualKit.CreateFallbackMeshObject("RtsEnergyBolt", _fxRoot, from, new Vector3(0.28f * s, 0.28f * s, 0.95f * s), SquadVisualKit.Lit(c, 0f, 0.9f, c * 4f));
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            float life = Mathf.Clamp(Vector3.Distance(from, to) / (heavy ? 18f : 40f), 0.08f, 0.6f);
            Action onImpact = heavy ? () => SpawnBurst(to, c, 2.5f, 0.45f) : (Action)null;
            var f = AddFx(go, life, (fx, t) =>
            {
                var p = Vector3.Lerp(fx.A, fx.B, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * (fx.Color.a > 0.9f ? 2.5f : 0.3f);
                Vector3 delta = fx.B - fx.A;
                if (delta.sqrMagnitude >= 0.0001f)
                    fx.Go.transform.LookAt(p + delta);
                fx.Go.transform.position = p;
            }, onImpact);
            f.A = from; f.B = to; f.Color = new Color(c.r, c.g, c.b, heavy ? 1f : 0.5f);
        }

        private void SpawnBurst(Vector3 at, Color c, float size, float life)
        {
            var go = new GameObject("Burst");
            go.transform.position = at;
            var q = SquadVisualKit.GroundQuad("Flash", go.transform, 1f, SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.9f), SquadVisualKit.GlowTexture, true, 20), 0f);
            q.transform.localRotation = Quaternion.identity;
            var f = AddFx(go, life, (fx, t) =>
            {
                if (_cam != null) fx.Go.transform.rotation = _cam.transform.rotation;
                float k = size * (0.4f + t * 0.9f);
                fx.Go.transform.localScale = new Vector3(k, k, k);
                ApplyFxAlpha(fx.Renderer, fx.Color, 0.9f * (1f - t));
            });
            f.Color = c;
        }

        private void SpawnRing(Vector3 at, Color c, float size, float life)
        {
            var go = new GameObject("Ring");
            go.transform.position = at + Vector3.up * 0.06f;
            SquadVisualKit.GroundQuad("R", go.transform, 1f, SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 1f), SquadVisualKit.RingTexture, true, 20), 0f);
            var f = AddFx(go, life, (fx, t) =>
            {
                float k = size * Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(t));
                fx.Go.transform.localScale = new Vector3(k, 1f, k);
                ApplyFxAlpha(fx.Renderer, fx.Color, 1f - t);
            });
            f.Color = c;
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

        public void SpawnOrderMarker(Vector3 at, Color c) => SpawnRing(at, c, 1.8f, 0.45f);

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
            var mat = SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.82f), null, true, 20);
            var renderers = new MeshRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                var q = SquadVisualKit.CreateQuadObject("Strand" + i, go.transform, Vector3.zero, Quaternion.Euler(90f, i * 60f, 0f), new Vector3(diam, 0.18f, 1f), mat, false, false);
                renderers[i] = q.GetComponent<MeshRenderer>();
            }
            var f = AddFx(go, life, (fx, t) =>
            {
                fx.Go.transform.localScale = Vector3.one * Mathf.Lerp(0.65f, 1.05f, Mathf.Sqrt(t));
                for (int i = 0; i < renderers.Length; i++)
                    ApplyFxAlpha(renderers[i], fx.Color, 0.82f * (1f - t));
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
            mr.sharedMaterial = SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.40f), null, true, 22);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            float baseScale = Mathf.Max(2.2f, radius * 2f);
            var f = AddFx(go, life, (fx, t) =>
            {
                float s = baseScale * Mathf.Lerp(0.55f, 1.15f, Mathf.Sqrt(t));
                fx.Go.transform.localScale = Vector3.one * s;
                ApplyFxAlpha(fx.Renderer, fx.Color, 0.42f * (1f - t));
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
            int idle = 0;
            foreach (var e in Sim.Entities) if (e.Faction == Human && e.IsWorker && e.Order.Type == SquadOrderType.None) idle++;
            int armyCount = SquadTechTreeAndCounterRules.GetAllCombatUnitIds(Sim, Human).Count;
            float upkeepMul = SquadCombatRules.UpkeepMultiplier(p.SupplyUsed, Sim.UpkeepEnabled);
            string upkeepBand = !Sim.UpkeepEnabled ? "0-50" : (p.SupplyUsed <= 50 ? "0-50" : (p.SupplyUsed <= 80 ? "51-80" : "81+"));
            _hud.SetResources(p.Minerals, p.Metals, p.Organic, p.SupplyUsed, p.SupplyCap, Sim.Time, idle, armyCount, upkeepMul, upkeepBand);

            string laneStr = p.WaveConfig.FocusLane == SquadLaneId.All
                ? ConquestLocalization.T("ctrl.lane_all", "3 Rotas", "3 Lanes")
                : p.WaveConfig.FocusLane == SquadLaneId.Top
                    ? ConquestLocalization.T("ctrl.lane_top", "Topo", "Top")
                    : p.WaveConfig.FocusLane == SquadLaneId.Bot
                        ? ConquestLocalization.T("ctrl.lane_bot", "Baixo", "Bot")
                        : ConquestLocalization.T("ctrl.lane_mid", "Meio", "Mid");
            _hud.SetWaveStatus(p.WaveConfig.AutoWavesEnabled, p.WaveConfig.WavesDispatched + 1, p.WaveConfig.WaveTimer, laneStr);
            _hud.SetTacticalStatus(Sim, Human, ActiveSelection, IsAttackMoveModeActive, IsOrbitalStrikeModeActive);
            _hud.SetGlobalProductionQueue(SquadTechTreeAndCounterRules.BuildGlobalProductionQueue(Sim, Human));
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
                _terraNovaHud.Refresh(Sim, Human, _heroFreeMoveEnabled, dt);
            }

            // Barras de vida flutuantes
            _hud.BeginBars();
            bool showAll = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.altKey.isPressed;
            foreach (var e in Sim.Entities)
            {
                if (e.IsResource || !e.Alive) continue;
                bool sel = ActiveSelection.Selected.Contains(e.Id);
                if (!showAll && !sel && e.Hp >= e.MaxHp - 0.5f && !e.IsHero && !(e.IsBuilding && e.UnderConstruction)) continue;
                if (!Sim.IsVisibleTo(Human, e) || !_views.TryGetValue(e.Id, out var v)) continue;
                var sp = _cam.Cam.WorldToScreenPoint(v.TopPosition);
                if (sp.z < 0f || sp.x < -50 || sp.x > Screen.width + 50 || sp.y < -50 || sp.y > Screen.height + 50) continue;
                var col = e.Faction == Human ? Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(0.3f, 0.95f, 0.4f), e.Hp01) : e.Faction == SquadFaction.Neutral ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.25f, 0.35f);
                if (e.IsBuilding && e.UnderConstruction) col = new Color(0.5f, 0.75f, 1f);
                else if (e.ShieldHp > 0f) col = Color.Lerp(col, new Color(0.28f, 0.92f, 1f), 0.55f);
                float w = e.IsBuilding ? 40f + e.Footprint * 18f : e.IsHero ? 70f : 44f;
                _hud.DrawBar(new Vector2(sp.x, sp.y), w, e.IsBuilding && e.UnderConstruction ? e.BuildProgress : e.Hp01, col);
            }
            _hud.EndBars();

            _panelTimer -= dt;
            if (_panelTimer <= 0f || _lastSelectionVersion != ActiveSelection.Version)
            {
                _panelTimer = 0.12f;
                _lastSelectionVersion = ActiveSelection.Version;
                RefreshSelectionPanel();
                _hud.SetCommands(BuildCommands());
                RefreshHeroCards();
                RefreshRallyMarker();
            }
            _fogTimer -= dt;
            if (_fogTimer <= 0f) { _fogTimer = 0.08f; _fog.UpdateFog(0.08f); }
            _miniTimer -= dt;
            if (_miniTimer <= 0f)
            {
                _miniTimer = 0.2f;
                _fog.UpdateMinimap(_cam, ActiveSelection.Selected);
                _hud.SetMinimapRelays(Sim.Relays, ActiveMap.WorldSize, Human);
            }
        }

        private void RefreshRallyMarker()
        {
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            bool show = prim != null && prim.IsBuilding && prim.Faction == Human && prim.HasRally && prim.Building.Trains.Length > 0;
            _rallyMarker.SetActive(show);
            if (show) _rallyMarker.transform.position = ToWorld(prim.RallyPoint);
        }

        private static Texture2D ResolveEntityPortrait(SquadEntity en)
        {
            if (en == null) return null;
            if (en.Unit != null && !string.IsNullOrEmpty(en.Unit.PortraitPath))
            {
                var p = Resources.Load<Texture2D>(en.Unit.PortraitPath);
                if (p != null) return p;
            }
            if (en.IsHero && en.Hero != null)
            {
                string[] heroPaths =
                {
                    "Textures/UI/Professions/Cards/card_hero_" + en.Hero.HeroId,
                    "Textures/UI/Professions/Cards/card_" + en.Hero.ClassId,
                    "Textures/UI/PlanetaryConquest/Generals/" + en.Hero.HeroId,
                    "Textures/UI/PlanetaryConquest/Generals/gen_archon_" + en.Hero.HeroId
                };
                for (int i = 0; i < heroPaths.Length; i++)
                {
                    var p = Resources.Load<Texture2D>(heroPaths[i]);
                    if (p != null) return p;
                }
            }
            if (en.Building != null && !string.IsNullOrEmpty(en.Building.ThumbnailPath))
            {
                var p = Resources.Load<Texture2D>(en.Building.ThumbnailPath);
                if (p != null) return p;
            }
            if (en.Unit != null && !string.IsNullOrEmpty(en.Unit.IconKey))
            {
                var p = SquadVisualKit.LoadIcon(en.Unit.IconKey);
                if (p != null) return p;
            }
            if (en.Building != null && !string.IsNullOrEmpty(en.Building.IconKey))
            {
                var p = SquadVisualKit.LoadIcon(en.Building.IconKey);
                if (p != null) return p;
            }
            return null;
        }

        private void RefreshHeroCards()
        {
            var cards = new List<SquadHeroCardData>();
            foreach (var id in ActiveHeroIds)
            {
                var h = Sim.Get(id);
                if (h == null) continue;
                int lvl = h.Level;
                int cur = SquadCombatRules.HeroXpThresholds[Mathf.Clamp(lvl - 1, 0, 9)];
                int next = lvl >= SquadCombatRules.MaxHeroLevel ? cur : SquadCombatRules.HeroXpThresholds[lvl];
                cards.Add(new SquadHeroCardData
                {
                    EntityId = id, Name = h.NamePt, Level = lvl, Hp01 = h.Hp01, Mp01 = h.MaxMana > 0 ? h.Mana / h.MaxMana : 0f,
                    Xp01 = next > cur ? (h.Xp - cur) / (float)(next - cur) : 1f, Dead = h.HeroDead, ReviveSeconds = h.ReviveTimer,
                    Selected = ActiveSelection.Selected.Contains(id),
                    Portrait = ResolveEntityPortrait(h),
                });
            }
            _hud.SetHeroCards(cards);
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
            var ids = new List<int>();
            foreach (var id in sel.Selected) if (Sim.GetAlive(id) != null) ids.Add(id);
            if (ids.Count == 0) { _hud.SetSelectionBadges(SquadAltitudeLayer.None, SquadUnitTags.None, SquadAttackType.Normal, SquadArmorType.Medium); _hud.ShowNothing(); return; }
            if (ids.Count > 1)
            {
                var items = new List<(int, string, float, bool)>();
                var prim = sel.Primary(Sim, _subgroup);
                var ents = new List<SquadEntity>();
                foreach (var id in ids) ents.Add(Sim.Get(id));
                ents.Sort((a, b) => SquadSelection.SortKey(a).CompareTo(SquadSelection.SortKey(b)));
                foreach (var e in ents) items.Add((e.Id, e.IsHero ? e.NamePt + "\n" + ConquestLocalization.Format("hud.level_fmt", "Nv.{0}", "Lv.{0}", e.Level) : e.NamePt, e.Hp01, prim != null && e.RoleKey == prim.RoleKey));
                if (prim != null && prim.Unit != null)
                    _hud.SetSelectionBadges(prim.EffectiveAltitudeLayer, prim.Tags, prim.Unit.AttackType, prim.Unit.ArmorType);
                else if (prim != null && prim.IsBuilding)
                    _hud.SetSelectionBadges(SquadAltitudeLayer.Ground, SquadUnitTags.Structure, SquadAttackType.Normal, SquadArmorType.Fortified);
                else
                    _hud.SetSelectionBadges(SquadAltitudeLayer.None, SquadUnitTags.None, SquadAttackType.Normal, SquadArmorType.Medium);
                _hud.ShowMulti(items);
                return;
            }
            var en = Sim.Get(ids[0]);
            Texture portrait = ResolveEntityPortrait(en);

            string shieldTxt = en.ShieldHp > 0f ? "   " + ConquestLocalization.T("sel.shield", "Escudo", "Shield") + " " + Mathf.CeilToInt(en.ShieldHp) : "";
            string hpText = en.IsResource
                ? ConquestLocalization.Format("sel.remaining", "Restante: {0} / {1}", "Remaining: {0} / {1}", en.ResourceAmount, en.ResourceMax)
                : ConquestLocalization.T("hud.hp", "Vida", "HP") + " " + Mathf.CeilToInt(en.Hp) + " / " + Mathf.CeilToInt(en.MaxHp) + shieldTxt
                  + (en.MaxMana > 0 ? "   " + ConquestLocalization.T("hud.mp", "Mana", "MP") + " " + Mathf.FloorToInt(en.Mana) + " / " + Mathf.FloorToInt(en.MaxMana) : "");
            string stats;
            var queue = new List<(string, float)>();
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
                    queue.Add((nm, item.Progress01));
                }
            }
            else
            {
                var u = en.Unit;
                _hud.SetSelectionBadges(en.EffectiveAltitudeLayer, en.Tags, u.AttackType, u.ArmorType);
                string atkHint = SquadTechTreeAndCounterRules.AttackCounterSummaryPt(u.AttackType);
                string armHint = SquadTechTreeAndCounterRules.ArmorStrengthSummaryPt(u.ArmorType);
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
                en.MaxMana > 0 ? en.Mana / en.MaxMana : -1f, xp01, stats, en.Faction == Human ? queue : null);
        }

        // ── Fim de jogo (Vitória / Derrota RTS com SquadMatchReport) ─

        private void ShowEndScreen(bool victory)
        {
            if (_ended) return;
            _ended = true;
            if (_conquestModal != null && _conquestModal.IsOpen) _conquestModal.Close();
            if (victory) _audio?.PlayVictory();
            else _audio?.PlayDefeat();

            var report = Sim.BuildMatchReport(Human);
            int metals = report.RewardMetals;
            int minerals = report.RewardMinerals;
            int organic = report.RewardOrganic;
            int s = Mathf.FloorToInt(report.DurationSeconds);
            string pName = !string.IsNullOrEmpty(report.PlanetNamePt)
                ? report.PlanetNamePt
                : (string.IsNullOrEmpty(Sim.TargetPlanetName) ? "Fenda de Aurora" : Sim.TargetPlanetName);

            string headline = _isSiegeDefense
                ? (victory
                    ? ConquestLocalization.Format("end.siege_won", "CERCO ARCONDE EXPULSO EM {0}! Tributos restaurados para 100%.", "ARCHON SIEGE REPELLED ON {0}! Tributes restored to 100%.", pName.ToUpperInvariant())
                    : ConquestLocalization.Format("end.siege_lost", "As forças Arcondes mantêm o cerco em {0}. Reorganize sua defesa e tente novamente.", "Archon forces hold the siege on {0}. Regroup and try again.", pName))
                : Sim.IsTerraNovaMode
                ? (victory
                    ? ConquestLocalization.T("end.terra_nova_won", "TERRA NOVA CONQUISTADA! A Base Inimiga foi destruída - Renda Passiva de Minerais e Matéria Orgânica ATIVADA!", "TERRA NOVA CONQUERED! Enemy Base destroyed - Passive Mineral & Organic Income ACTIVATED!")
                    : ConquestLocalization.T("end.terra_nova_lost", "A Base ANU caiu em Terra Nova. Reorganize seus Robôs Mineradores, Soldados e Heróis!", "The ANU Base fell on Terra Nova. Regroup your Mining Robots, Soldiers and Heroes!"))
                : Sim.IsPlanetaryConquestMode
                ? (victory
                    ? ConquestLocalization.Format("end.conquest_won", "A Cidadela Arconde de {0} foi destruída! Modo Base e Coletores LIBERADOS!", "The Archon Citadel on {0} fell! Base Mode and Workers UNLOCKED!", pName)
                    : ConquestLocalization.Format("end.conquest_lost", "A Cidadela ANU caiu em {0}. Reorganize suas forças e tente novamente!", "The ANU Citadel fell on {0}. Regroup your forces and try again!", pName))
                : (victory
                    ? ConquestLocalization.T("modal.victory_subtitle", "A Cidadela Arconde caiu. Este setor pertence à ANU.", "The Archon Citadel has fallen. This sector belongs to ANU.")
                    : ConquestLocalization.T("modal.defeat_subtitle", "Seu centro de comando foi destruído. Reagrupe e ataque novamente.", "Your command center was destroyed. Regroup and strike again."));

            string passiveNote = (Sim.IsTerraNovaMode && victory && !_isSiegeDefense)
                ? "\n<color=#52f295>" + ConquestLocalization.T("conquest.passive_income", "Renda Passiva", "Passive Income") + ":</color>  +120 " + ConquestLocalization.T("res.minerals", "Minerais", "Minerals") + "/h  |  +80 " + ConquestLocalization.T("res.organic", "Orgânico", "Organic") + "/h"
                : "";

            string body = headline +
                $"\n\n{ConquestLocalization.T("modal.duration", "Duração", "Duration")}: {s / 60} min {s % 60:00} s" +
                "\n" + ConquestLocalization.Format("end.stats_row1", "Tropas treinadas: {0}   Inimigos derrotados: {1}   Perdas: {2}", "Troops trained: {0}   Kills: {1}   Losses: {2}", report.TroopsTrained, report.Kills, report.Losses) +
                "\n" + ConquestLocalization.Format("end.stats_row2", "Creeps eliminados: {0}   Generais Arcondes: {1}", "Creeps killed: {0}   Archon Generals: {1}", report.CreepsKilled, report.GeneralsDefeated) +
                "\n" + ConquestLocalization.Format("end.stats_row3", "Relés capturados: {0}   Relés mantidos no fim: {1}", "Relays captured: {0}   Relays held at end: {1}", report.RelaysCaptured, report.RelaysHeldAtEnd) +
                $"\n\n<color=#ffd77a>{ConquestLocalization.T("modal.rewards", "Recompensas", "Rewards")}:</color>  +{report.RewardSovereigns} {ConquestLocalization.T("res.sovereigns", "SOB", "SOB")}   +{metals} {ConquestLocalization.T("res.metals", "Metais", "Metals")}   +{minerals} {ConquestLocalization.T("res.minerals", "Minerais", "Minerals")}   +{organic} {ConquestLocalization.T("res.organic", "Orgânico", "Organic")}   +{report.RewardCrystalDust} " + ConquestLocalization.T("res.dust", "Pó", "Dust") +
                passiveNote;

            string modalTitle = _isSiegeDefense
                ? (victory ? ConquestLocalization.T("end.colony_defended", "COLÔNIA DEFENDIDA", "COLONY DEFENDED") : ConquestLocalization.T("modal.under_siege", "SOB CERCO", "UNDER SIEGE").ToUpperInvariant())
                : (victory ? ConquestLocalization.T("modal.victory", "VITÓRIA", "VICTORY") : ConquestLocalization.T("modal.defeat", "DERROTA", "DEFEAT"));
            string bgPath = victory
                ? "Textures/UI/PlanetaryConquest/bg_conquest_victory"
                : "Textures/UI/PlanetaryConquest/bg_conquest_defeat";
            string framePath = victory
                ? "Textures/UI/PlanetaryConquest/frame_conquest_modal_anu"
                : "Textures/UI/PlanetaryConquest/frame_conquest_modal_archon";

            if (victory && Sim.IsPlanetaryConquestMode && !_isSiegeDefense)
            {
                _hud.ShowModalThemed(modalTitle, body, bgPath, framePath,
                    (ConquestLocalization.T("end.start_colonization", "INICIAR COLONIZAÇÃO", "START COLONIZATION"), () => SquadBattleLauncher.Exit(true, metals, minerals, organic, true, report, autoFoundBase: true)),
                    (ConquestLocalization.T("modal.return_star_map", "Voltar ao Mapa Estelar", "Return to Star Map"), () => SquadBattleLauncher.Exit(true, metals, minerals, organic, true, report, autoFoundBase: false)));
            }
            else if (!victory)
            {
                _hud.ShowModalThemed(modalTitle, body, bgPath, framePath,
                    (ConquestLocalization.T("modal.rematch", "Revanche", "Rematch"), RequestRematch),
                    (ConquestLocalization.T("modal.return_star_map", "Voltar ao Mapa Estelar", "Return to Star Map"), () => SquadBattleLauncher.Exit(true, metals, minerals, organic, false, report)));
            }
            else
            {
                _hud.ShowModalThemed(modalTitle, body, bgPath, framePath,
                    (ConquestLocalization.T("modal.return_star_map", "Voltar ao Mapa Estelar", "Return to Star Map"), () => SquadBattleLauncher.Exit(true, metals, minerals, organic, victory, report)));
            }
        }

        private void BindTerraNovaOverlay()
        {
            if (_terraNovaHud == null) return;
            if (Sim.TerraNovaTutorial != null)
            {
                Sim.TerraNovaTutorial.OnStepChanged += next =>
                {
                    if (next == TerraNovaTutorialStep.Completed)
                    {
                        _audio?.PlayBuildComplete();
                        _hud.PushAlert(ConquestLocalization.T("tn.tutorial_done",
                            "[RTS] TUTORIAL CONCLUÍDO! Batalha RTS ao vivo - destrua a Base Inimiga!",
                            "[RTS] TUTORIAL COMPLETE! Live RTS battle - destroy the Enemy Base!"),
                            new Color(0.45f, 1f, 0.65f));
                    }
                    else
                    {
                        _hud.PushAlert(ConquestLocalization.T("tn.objective_prefix", "[OBJETIVO] ", "[OBJECTIVE] ") + Sim.TerraNovaTutorial.StepTitle, new Color(1f, 0.88f, 0.45f));
                    }
                };
            }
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
                if (ok) _audio?.PlayOrderAck(); else _audio?.PlayError();
                _hud.PushAlert(msg, ok ? new Color(0.45f, 1f, 0.78f) : new Color(1f, 0.55f, 0.45f));
                _panelTimer = 0f;
            };
            _terraNovaHud.OnTrainSoldier = () =>
            {
                bool ok = Sim.TryQuickTrainSoldier(Human, out string msg);
                if (ok) _audio?.PlayOrderAck(); else _audio?.PlayError();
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
                _audio?.PlayOrderAck();
                Sim.CommandBaseTroopsAttackEnemyBase(Human);
                var eb = Sim.GetEnemyMainBase(Human);
                if (eb != null) SpawnOrderMarker(ToWorld(eb.Pos), new Color(1f, 0.3f, 0.3f));
            };
            _terraNovaHud.OnTroopsDefendBase = () =>
            {
                _audio?.PlayOrderAck();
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
                _audio?.PlayOrderAck();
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
                _hud.PushAlert(ConquestLocalization.T("tn.tutorial_skipped",
                    "Tutorial pulado - Batalha RTS completa iniciada!",
                    "Tutorial skipped - full RTS battle started!"),
                    new Color(1f, 0.86f, 0.45f));
            };
        }

        private void OpenPauseMenu()
        {
            if (_ended) return;
            if (_conquestModal != null && _conquestModal.IsOpen) { _conquestModal.Close(); return; }
            if (_hud.ModalOpen) { _hud.HideModal(); return; }
            _audio?.PlayUiClick();
            string mapLabel = Sim.IsPlanetaryConquestMode
                ? ConquestLocalization.Format("ctrl.pause_map_conquest", "Conquista de {0}", "Conquest of {0}", Sim.TargetPlanetName)
                : ConquestLocalization.T("ctrl.pause_map_skirmish", "Batalha de Esquadrão - Fenda de Aurora", "Squad Battle - Aurora Rift");
            string desc = mapLabel + "\n\n" + ConquestLocalization.T("ctrl.pause_desc",
                "Destrua a Cidadela Arconde usando suas 22 Classes, Heróis Únicos, Monstros, Naves Aéreas, Torres Evoluíveis e Coletores.",
                "Destroy the Archon Citadel using your 22 Classes, Unique Heroes, Monsters, Air Ships, Upgradeable Towers and Workers.");
            _hud.ShowModal(
                ConquestLocalization.T("modal.pause", "PAUSADO", "PAUSED"),
                desc,
                (ConquestLocalization.T("modal.resume", "Continuar", "Resume"), () => { _audio?.PlayUiClick(); _hud.HideModal(); }),
                (ConquestLocalization.T("modal.settings", "Configurações", "Settings"), OpenPauseSettingsMenu),
                (ConquestLocalization.T("ctrl.controls_btn", "Controles", "Controls"), ShowHelp),
                (ConquestLocalization.T("modal.surrender", "Render-se", "Surrender"), OpenConfirmSurrenderModal));
        }

        private void OpenPauseSettingsMenu()
        {
            if (_ended) return;
            _audio?.PlayUiClick();
            string audioLabel = _audioMuted
                ? ConquestLocalization.T("ctrl.audio_off", "Áudio: OFF", "Audio: OFF")
                : ConquestLocalization.T("modal.audio_on", "Áudio: ON", "Audio: ON");
            string edgeLabel = ConquestLocalization.T("modal.edge_pan", "Deslize nas Bordas", "Edge Pan")
                + ": " + (_edgePanEnabled ? "ON" : "OFF");
            string speedLabel = ConquestLocalization.T("modal.cam_speed", "Velocidade da Câmera", "Camera Speed")
                + ": " + _camSpeedMultiplier.ToString("0.00") + "x";
            string body = ConquestLocalization.T("ctrl.settings_body",
                "Ajuste áudio e controles de câmera para esta partida.",
                "Adjust audio and camera controls for this match.");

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
                    if (_cam != null) _cam.EdgePanEnabled = _edgePanEnabled;
                    OpenPauseSettingsMenu();
                }),
                (speedLabel, () =>
                {
                    if (_camSpeedMultiplier < 0.9f) _camSpeedMultiplier = 1.0f;
                    else if (_camSpeedMultiplier < 1.3f) _camSpeedMultiplier = 1.5f;
                    else if (_camSpeedMultiplier < 1.8f) _camSpeedMultiplier = 2.0f;
                    else _camSpeedMultiplier = 0.75f;
                    if (_cam != null) _cam.PanSpeedMultiplier = _camSpeedMultiplier;
                    OpenPauseSettingsMenu();
                }),
                (ConquestLocalization.T("cmd.back", "Voltar", "Back"), OpenPauseMenuFromHelp));
        }

        private void OpenConfirmSurrenderModal()
        {
            if (_ended) return;
            _audio?.PlayUiClick();
            _hud.ShowModal(
                ConquestLocalization.T("modal.surrender_confirm_title", "Confirmar Rendição", "Confirm Surrender"),
                ConquestLocalization.T("modal.surrender_confirm_body",
                    "Tem certeza de que deseja abandonar esta batalha? O progresso desta partida será perdido.",
                    "Are you sure you want to abandon this battle? Progress in this match will be lost."),
                (ConquestLocalization.T("modal.confirm", "Confirmar", "Confirm"), () => SquadBattleLauncher.Exit(false, 0, 0, 0, false)),
                (ConquestLocalization.T("cmd.back", "Voltar", "Back"), OpenPauseMenuFromHelp));
        }

        private void ShowHelp()
        {
            _audio?.PlayUiClick();
            _hud.ShowModal(
                ConquestLocalization.T("ctrl.help_title", "CONTROLES - CONQUISTA PLANETÁRIA", "CONTROLS - PLANETARY CONQUEST"),
                ConquestLocalization.T("ctrl.help_body",
                    "[V] Movimento Livre + Câmera no Herói  |  WASD: mover herói selecionado\n" +
                    "[G] Postura Defensiva do Herói (+45% DR)  |  [Y] Câmera seguir/livre\n" +
                    "Skills do Herói: Q / E / R / F (com [V] ativo) ou Alt+1..4 (sempre)  |  Q/W/E/R clássico\n" +
                    "Câmera: Setas / Bordas / Botão do meio  |  Alt+Roda gira  |  Alt+R / Home reseta\n" +
                    "[U] Upgrades (Nv.1-5)  |  [T] Classes  |  [N] Monstros/Naves  |  [I] Arconde  |  [K] Tech  |  [L] Bestiário\n" +
                    "[Z] Exército  |  [.] Ocioso  |  [B] Construir/Fechar  |  [E] Coletar (coletor)  |  [R] Reparar  |  [J] Encontro\n" +
                    "[O] Ataque Orbital  |  [A] Atacar-Mover (clássico)  |  [Space] Alertas/Herói/Base  |  Shift: enfileirar\n" +
                    "Campeões: F1..F5 (2x centraliza)  |  Ctrl+0..9 grupos  |  Alt: barras HP  |  Esc: pausa",
                    "[V] Free-Move + Camera Follow  |  WASD: move selected hero\n" +
                    "[G] Hero Guard Stance (+45% DR)  |  [Y] Toggle Camera Follow\n" +
                    "Hero Skills: Q / E / R / F ([V] ON) or Alt+1..4 (always)  |  Q/W/E/R classic\n" +
                    "Camera: Arrows / Edges / MMB drag  |  Alt+Scroll yaw  |  Alt+R / Home reset yaw\n" +
                    "[U] Upgrades (Lv.1-5)  |  [T] Classes  |  [N] Monsters/Ships  |  [I] Archon  |  [K] Tech  |  [L] Bestiary\n" +
                    "[Z] Army  |  [.] Idle  |  [B] Build/Toggle  |  [E] Gather (worker)  |  [R] Repair  |  [J] Rally\n" +
                    "[O] Orbital Strike  |  [A] Attack-Move (classic)  |  [Space] Alerts/Hero/Base  |  Shift: queue\n" +
                    "Heroes: F1..F5 (2x center)  |  Ctrl+0..9 groups  |  Alt: HP bars  |  Esc: pause"),
                (ConquestLocalization.T("cmd.back", "Voltar", "Back"), OpenPauseMenuFromHelp));
        }

        private void OpenPauseMenuFromHelp() { _audio?.PlayUiClick(); _hud.HideModal(); OpenPauseMenu(); }
    }
}
