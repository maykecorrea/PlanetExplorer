using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.CoracaoAnu
{
    /// <summary>
    /// Controlador Runtime do <b>Capitulo X — Coracao Estilhacado de ANU</b> (<c>Scene_CoracaoAnu.unity</c>):
    /// - 10 Herois reunidos no Salao Fraturado (10a);
    /// - 3 Camaras das Tres Visoes (<see cref="CoracaoAnuThreeVisionsEnigma"/>) (10b);
    /// - Dilema Final do Livre-Arbitrio (<c>npc_livre_arbitrio</c>) (10c);
    /// - Chefe Final 3-fases <c>boss_arquiteto_malakor</c> (100% / 65% / 30% HP) (10d);
    /// - Selecao dos 3 Monumentos (<c>mon_brasao_ponte</c>, <c>mon_circulo_dez</c>, <c>mon_flor_vyr</c>),
    ///   desbloqueio da classe suprema <c>nucleo_primordial</c> (Arcano XXI) e transicao direta para <c>Scene_PortoLivreAnu</c>.
    /// </summary>
    public sealed partial class CoracaoAnuRuntimeController : MonoBehaviour
    {
        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 20f;
        public float OrbitDistanceMeters = 10.8f;

        public CoracaoAnuZoneId CurrentZone { get; private set; } = CoracaoAnuZoneId.Zone10a_SalaoFraturado;
        public Transform HeroTransform => _heroActor;
        public CoracaoAnuProgress Progress => _progress;
        public CoracaoAnuBuiltWorld BuiltWorld => _world;

        private GameSession _session;
        private CombatUnitState _heroUnit;
        private CoracaoAnuProgress _progress;
        private CoracaoAnuBuiltWorld _world;
        private readonly CoracaoAnuThreeVisionsEnigma _threeVisionsEnigma = new CoracaoAnuThreeVisionsEnigma();

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private float _jumpVelY;
        private bool _grounded = true;
        private bool _orbitDragging;
        private Vector2 _lastPointer;
        private bool _hasMoveTarget;
        private Vector3 _moveTargetPos;
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>();
        private int _mapWalkPathIndex;
        private bool _hasMapWalkTarget;
        private float _mapWalkDestX;
        private float _mapWalkDestZ;
        private Vector3 _mapWalkCurrentWaypoint;
        private const float MapWaypointAdvanceRadiusMeters = 1.6f;
        private const float MapFinalArrivalRadiusMeters = 0.9f;
        private const float MapWalkStuckTimeoutSeconds = 1.25f;
        private const float MapWalkStuckMinProgressSqr = 0.2f * 0.2f;
        private Vector3 _mapWalkStuckAnchor;
        private float _mapWalkStuckTimer;

        private CoracaoAnuInteractableStation _nearestStation;
        private HabitatLoreShrineStation _nearestShrine;
        private WorldLootDrop3D _nearestLootDrop;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private Action<WorldLootDrop3D> _onPickLootDrop;
        private bool _narrativeModalOpen;
        private PartyDialogueBoxPanel _unifiedDialogueModal;
        private Text _zoneBannerText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;
        private bool _isRewindingDeath;

        private Canvas _hudCanvas;
        private Font _hudFont;
        private SaveSlotsModalPanel _saveSlotsModal;

        private bool IsEnglish => GameSettingsManager.CurrentLanguage == GameLanguage.EN;
        private bool IsUiBlockingMovement =>
            _narrativeModalOpen || _isRewindingDeath || IsGameplayUiBlockingWorld()
            || (_saveSlotsModal != null && _saveSlotsModal.IsOpen) || UIInputBlocker.IsModalOpen;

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
            MainCamera.farClipPlane = Mathf.Max(PlanetDiscover.Core.World.EndlessHorizonVistaRules.MinFarClipMeters, 6400f);
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            MainCamera.backgroundColor = new Color(0.10f, 0.08f, 0.16f, 1f);
        }

        private void Start() => InitializeRuntime();

        public void InitializeRuntime(GameSession injectedSession = null)
        {
            if (_world != null) return;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(10100);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;

            _progress = CoracaoAnuProgress.FromSaveString(_session.CoracaoAnuProgressSerialized);
            SyncEnigmaFromProgress();

            _session.CurrentSaveSceneName = CoracaoAnuIds.SceneName;
            _session.CurrentSaveLocationLabel = "Coracao de ANU — 10a Salao Fraturado";
            _session.NotifyWorldPlanetVisited(CoracaoAnuIds.SpacePlanetId);

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                _heroUnit = _session.PlayerSquad[0];
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
                if (_heroUnit.CurrentHp <= 0) _heroUnit.CurrentHp = _heroUnit.MaxHp;
            }

            _world = new CoracaoAnuWorldBuilder().Build(transform);
            SpawnHeroAtStartOrSavedPose();
            SpawnAllCoracaoAnuEnemies();
            ApplySavedWorldVisualState();

            _world.HabitatDirector?.Initialize(
                _session,
                CoracaoAnuIds.SpacePlanetId,
                CoracaoAnuWorldData.GetPlanetaryHabitats(),
                CoracaoAnuWorldData.GetLoreShrines(),
                () => _heroActor != null ? _heroActor.position : Vector3.zero,
                (msg, sec) => ShowToast(msg, sec),
                IsEnglish,
                _world.ShrinesHost,
                (x, z) => CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out _));

            BuildOverlayHud();
            EnsureUnifiedCoracaoAnuHudAndSystems();

            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    CoracaoAnuIds.SpacePlanetId,
                    "Coracao de ANU · 10a Salao Fraturado",
                    CoracaoAnuIds.SceneName,
                    out _);
            }
            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "CoracaoAnu");

            if (!_progress.IntroSeen && Application.isPlaying)
            {
                _progress.IntroSeen = true;
                PersistProgress();
                ShowToast(LocalizationCatalog.T(
                    "✦ Coracao Estilhacado de ANU (Cap. X)! Reuna os 10 Herois Unidos [F] no Salao Fraturado.",
                    "✦ Shattered Heart of ANU (Ch. X)! Gather the 10 United Heroes [F] in the Fractured Hall."), 4.8f);
            }
        }

        private const string ThreeVisionsEnigmaFlagId = "coracao_anu_three_visions_enigma";

        private void SyncEnigmaFromProgress()
        {
            if (_progress == null) return;
            bool flagSolved = _session != null && _session.IsPhaseEnigmaSolved(ThreeVisionsEnigmaFlagId);
            if (flagSolved && !_progress.ThreeVisionsSolved)
            {
                _progress.PastPlaneCleared = true;
                _progress.PresentPlaneCleared = true;
                _progress.FuturePlaneCleared = true;
            }
            else if (_progress.ThreeVisionsSolved && _session != null && !flagSolved)
            {
                _session.MarkPhaseEnigmaSolved(ThreeVisionsEnigmaFlagId);
            }
            if (_progress.PastPlaneCleared) _threeVisionsEnigma.HarmonizePlane(VisionPlaneId.PastLoops);
            if (_progress.PresentPlaneCleared) _threeVisionsEnigma.HarmonizePlane(VisionPlaneId.PresentEternalNight);
            if (_progress.FuturePlaneCleared) _threeVisionsEnigma.HarmonizePlane(VisionPlaneId.FutureFixedSentence);
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(_heroActor.position.x, _heroActor.position.z, _heroActor.eulerAngles.y, CoracaoAnuIds.SceneName);
            targetSession.CurrentSaveLocationLabel = $"Coracao de ANU · {CoracaoAnuWorldData.GetZoneDisplayName(CurrentZone)}";
            if (_progress != null) targetSession.SaveCoracaoAnuProgress(_progress.ToSaveString());
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private void OnDisable()
        {
            _hasMoveTarget = false;
            ClearMapWalkPath();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("coracao_anu_modal", false);
            HideLegacyTargetAndOverheadUi();
        }

        private void OnDestroy()
        {
            _hasMoveTarget = false;
            ClearMapWalkPath();
            _smartOccluderFader.RestoreAll();
            _combatService?.Dispose();
            CleanupUnifiedCoracaoAnuHudSubscriptions();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("coracao_anu_modal", false);
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
        }

        private void Update()
        {
            if (_world == null || _heroActor == null) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);
            TickToast(dt);
            PollGlobalShortcutsInCoracaoAnu();

            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput();
                TickHeroLocomotion(dt);
                TickCombatAndEnemies(dt);
                SyncMapWalkOverrideFromMoveTarget();
                TickInteractionProximity(dt);
            }
            else
            {
                if (_isRewindingDeath)
                {
                    _hasMoveTarget = false;
                    ClearMapWalkPath();
                }
                HideLegacyTargetAndOverheadUi();
                _worldPrompt.Hide(dt);
                var kb = Keyboard.current;
                if (_narrativeModalOpen && kb != null && kb.escapeKey.wasPressedThisFrame) CloseNarrativeModal();
            }
            UpdateCameraTransform();
            UpdateZoneBanner();
        }

        private void SpawnHeroAtStartOrSavedPose()
        {
            float sx = CoracaoAnuWorldData.DefaultSpawnX;
            float sz = CoracaoAnuWorldData.DefaultSpawnZ;
            float syaw = 0f;
            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                if (string.Equals(_session.CurrentSaveSceneName, CoracaoAnuIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    CoracaoAnuWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool ok);
                    if (ok) { sx = _session.HeroWorldX; sz = _session.HeroWorldZ; syaw = _session.HeroYawDegrees; }
                }
            }
            _floorY = CoracaoAnuWorldData.SampleWalkableFloorY(sx, sz, out _);
            Vector3 spawnPos = new Vector3(sx, _floorY, sz);
            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, spawnPos, syaw, _session, null, true, true);
            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_CoracaoAnu";
                _heroActor.position = new Vector3(sx, _floorY + _heroRig.FootOffsetY, sz);
                _heroActor.rotation = Quaternion.Euler(0f, syaw, 0f);
                if (_heroUnit != null) HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, _heroUnit, _session?.Avatar);
            }
            else
            {
                var fb = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_CoracaoAnu";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }
            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, "Scene_CoracaoAnu");
        }

        private void ApplySavedWorldVisualState()
        {
            if (_world == null || _progress == null) return;
            UpdateVisionBeacon(CoracaoAnuInteractKind.VisionPastChamber, _progress.PastPlaneCleared);
            UpdateVisionBeacon(CoracaoAnuInteractKind.VisionPresentChamber, _progress.PresentPlaneCleared);
            UpdateVisionBeacon(CoracaoAnuInteractKind.VisionFutureChamber, _progress.FuturePlaneCleared);
            foreach (var cp in _world.Checkpoints)
                if (cp.Value != null) cp.Value.SetActivated(_progress.ActivatedCheckpoints.Contains(cp.Key), instant: true);
            foreach (var ch in _world.ChestRoots)
                if (ch.Value != null && _progress.HasOpenedChest(ch.Key)) ch.Value.SetActive(false);
            if (_world.ButterflyAltarRoot != null)
                _world.ButterflyAltarRoot.SetActive(_progress.MalakorDefeated);
        }

        private void UpdateVisionBeacon(CoracaoAnuInteractKind kind, bool active)
        {
            if (_world == null || !_world.VisionBeacons.TryGetValue(kind, out var mr) || mr == null || mr.sharedMaterial == null) return;
            Color col = active ? new Color(1.00f, 0.88f, 0.30f) : new Color(0.72f, 0.36f, 1.00f);
            if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", col);
            if (mr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                mr.sharedMaterial.EnableKeyword("_EMISSION");
                mr.sharedMaterial.SetColor("_EmissionColor", col * 2.8f);
            }
        }

        private void TickCameraOrbitInput()
        {
            var mouse = Mouse.current; if (mouse == null) return;
            var kb = Keyboard.current;
            bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
            if (mouse.rightButton.isPressed || (ctrl && (_orbitDragging || !UIInputBlocker.IsWorldPointerBlocked)))
            {
                Vector2 pos = mouse.position.ReadValue();
                if (_orbitDragging)
                {
                    Vector2 delta = pos - _lastPointer;
                    OrbitYawDegrees += delta.x * 0.24f;
                    OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - delta.y * 0.18f, 8f, 62f);
                }
                _orbitDragging = true; _lastPointer = pos;
            }
            else _orbitDragging = false;
            if (!KharDunHudMinimap.PointerCapturesScroll && !UIInputBlocker.IsWorldPointerBlocked)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - scroll * 0.012f, 5.5f, 22f);
            }
        }

        private bool TryStepCoracaoAnuCandidate(Vector3 cur, float candX, float candZ, out float nextY)
        {
            nextY = CoracaoAnuWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
            if (!ok || Mathf.Abs(nextY - _floorY) > 2.8f) return false;
            _heroIgnoreScratch[0] = _heroActor;
            float sweepY = Mathf.Abs(nextY - _floorY) <= 0.75f ? nextY : _floorY;
            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    new Vector3(cur.x, _floorY, cur.z),
                    new Vector3(candX, nextY, candZ),
                    sweepY,
                    CharacterCollisionSweep.DefaultRadius,
                    CharacterCollisionSweep.DefaultHeight,
                    0.75f,
                    _heroIgnoreScratch))
                return false;
            return true;
        }

        internal void ClearMapWalkPath()
        {
            _mapWalkPath.Clear();
            _mapWalkPathIndex = 0;
            _hasMapWalkTarget = false;
            _mapWalkDestX = 0f;
            _mapWalkDestZ = 0f;
            _mapWalkCurrentWaypoint = Vector3.zero;
            _mapWalkStuckAnchor = Vector3.zero;
            _mapWalkStuckTimer = 0f;
        }

        private void SetMoveTargetFromMapWaypoint(NavPoint wp)
        {
            float wy = CoracaoAnuWorldData.SampleWalkableFloorY(wp.X, wp.Z, out bool ok);
            Vector3 pos = new Vector3(wp.X, ok ? wy : wp.Y, wp.Z);
            _mapWalkCurrentWaypoint = pos;
            _moveTargetPos = pos;
            _hasMoveTarget = true;
        }

        private void SyncMapWalkOverrideFromMoveTarget()
        {
            if (!_hasMapWalkTarget) return;
            if (!_hasMoveTarget)
            {
                ClearMapWalkPath();
                return;
            }
            float dx = _moveTargetPos.x - _mapWalkCurrentWaypoint.x;
            float dz = _moveTargetPos.z - _mapWalkCurrentWaypoint.z;
            if (dx * dx + dz * dz > 0.0001f)
            {
                ClearMapWalkPath();
            }
        }

        internal bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            if (_isRewindingDeath || (_heroUnit != null && _heroUnit.CurrentHp <= 0) || _heroActor == null || _world == null) return false;
            if (_narrativeModalOpen || (_saveSlotsModal != null && _saveSlotsModal.IsOpen)) return false;

            var nav = _minimapSource != null ? _minimapSource.Nav : null;
            if (nav == null) return false;

            // Do NOT reject on MenuOpenState.BigMapOpen / IsUiBlockingMovement:
            // KharDunHudMinimap invokes this while [M] is still open, right before closing it.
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
            if (MapDoubleClickWalkRules.HasArrivedXZ(heroPos.x, heroPos.z, rx, rz, MapFinalArrivalRadiusMeters))
            {
                _hasMoveTarget = false;
                ClearMapWalkPath();
                return true;
            }

            _mapWalkPath.Clear();
            bool hasPath = nav.FindPathWorld(
                heroPos.x,
                heroPos.z,
                rx,
                rz,
                _mapWalkPath,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells);

            if (!hasPath || _mapWalkPath.Count == 0)
            {
                _mapWalkPath.Clear();
                float fy = CoracaoAnuWorldData.SampleWalkableFloorY(rx, rz, out _);
                nav.WorldToCell(rx, rz, out int gx, out int gy);
                _mapWalkPath.Add(new NavPoint(rx, fy, rz, gx, gy));
            }
            else if (_mapWalkPath.Count > 1)
            {
                var lastPt = _mapWalkPath[_mapWalkPath.Count - 1];
                float lastDx = lastPt.X - rx;
                float lastDz = lastPt.Z - rz;
                if (lastDx * lastDx + lastDz * lastDz > 0.01f)
                {
                    float fy = CoracaoAnuWorldData.SampleWalkableFloorY(rx, rz, out _);
                    nav.WorldToCell(rx, rz, out int gx, out int gy);
                    _mapWalkPath.Add(new NavPoint(rx, fy, rz, gx, gy));
                }
            }

            _mapWalkPathIndex = _mapWalkPath.Count > 1 ? 1 : 0;
            _mapWalkDestX = rx;
            _mapWalkDestZ = rz;
            _hasMapWalkTarget = true;
            _mapWalkStuckAnchor = heroPos;
            _mapWalkStuckTimer = 0f;
            _combatService?.CancelJackpotChase();
            SetMoveTargetFromMapWaypoint(_mapWalkPath[_mapWalkPathIndex]);
            return true;
        }

        internal bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            SyncMapWalkOverrideFromMoveTarget();
            if (!_isRewindingDeath && (_heroUnit == null || _heroUnit.CurrentHp > 0) && _heroActor != null && _hasMoveTarget && _hasMapWalkTarget)
            {
                worldX = _mapWalkDestX;
                worldZ = _mapWalkDestZ;
                return true;
            }
            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        private void TickHeroLocomotion(float dt)
        {
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !UIInputBlocker.IsWorldPointerBlocked)
            {
                HandleWorldLeftClick(mouse.position.ReadValue());
                SyncMapWalkOverrideFromMoveTarget();
            }

            Vector3 wish = Vector3.zero;
            if (move.sqrMagnitude > 0.01f)
            {
                _hasMoveTarget = false;
                ClearMapWalkPath();
                wish = (Quaternion.Euler(0f, OrbitYawDegrees, 0f) * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMoveTarget)
            {
                SyncMapWalkOverrideFromMoveTarget();
                if (_hasMoveTarget)
                {
                    Vector3 curPos = _heroActor.position;
                    while (_hasMapWalkTarget && _mapWalkPathIndex >= 0 && _mapWalkPathIndex < _mapWalkPath.Count - 1)
                    {
                        NavPoint wp = _mapWalkPath[_mapWalkPathIndex];
                        if (MapDoubleClickWalkRules.HasArrivedXZ(curPos.x, curPos.z, wp.X, wp.Z, MapWaypointAdvanceRadiusMeters))
                        {
                            _mapWalkPathIndex++;
                            SetMoveTargetFromMapWaypoint(_mapWalkPath[_mapWalkPathIndex]);
                        }
                        else
                        {
                            break;
                        }
                    }

                    float arrivalRadius = _hasMapWalkTarget ? MapFinalArrivalRadiusMeters : 0.9f;
                    if (!MapDoubleClickWalkRules.HasArrivedXZ(curPos.x, curPos.z, _moveTargetPos.x, _moveTargetPos.z, arrivalRadius))
                    {
                        Vector3 to = _moveTargetPos - curPos;
                        to.y = 0f;
                        if (to.sqrMagnitude > 1e-6f) wish = to.normalized;
                    }
                    else
                    {
                        _hasMoveTarget = false;
                        ClearMapWalkPath();
                    }
                }
            }
            else if (_hasMapWalkTarget)
            {
                ClearMapWalkPath();
            }
            float habSpeed = _world?.HabitatDirector != null ? _world.HabitatDirector.CurrentMoveSpeedMultiplier : 1f;
            bool isMounted = _session != null && _session.IsMounted && _session.ActiveMountSpeedMetersPerSec > 0.01f;
            bool isFlying = isMounted && _session.ActiveMountMode == MountTravelMode.Flight;
            float speed = isMounted
                ? TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(false, false, sprint, habSpeed, 1f, _session.ActiveMountSpeedMetersPerSec)
                : HeroMoveSpeed * habSpeed * (sprint ? TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier : 1.0f);
            Vector3 cur = _heroActor.position;
            CoracaoAnuWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
            if (!isFlying && !curOk)
            {
                _heroIgnoreScratch[0] = _heroActor;
                if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                        cur,
                        (Vector3 p, out float gy) =>
                        {
                            gy = CoracaoAnuWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                            return ok && !CharacterCollisionSweep.IsBlockedAt(p, gy, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight, 0.75f, _heroIgnoreScratch);
                        },
                        out Vector3 snapped, out float snappedY, 16f))
                {
                    cur.x = snapped.x; cur.z = snapped.z; _floorY = snappedY;
                }
            }
            if (wish.sqrMagnitude > 0.001f)
            {
                float stepLen = speed * dt;
                float dx = wish.x * stepLen;
                float dz = wish.z * stepLen;
                if (isFlying)
                {
                    float maxExtent = CoracaoAnuWorldData.HalfExtentMeters;
                    float candX = Mathf.Clamp(cur.x + dx, -maxExtent, maxExtent);
                    float candZ = Mathf.Clamp(cur.z + dz, -maxExtent, maxExtent);
                    float flyFloorY = CoracaoAnuWorldData.SampleWalkableFloorY(candX, candZ, out bool flyOk);
                    cur.x = candX;
                    cur.z = candZ;
                    if (flyOk) _floorY = Mathf.Lerp(_floorY, flyFloorY, 1f - Mathf.Exp(-8f * dt));
                }
                else if (TryStepCoracaoAnuCandidate(cur, cur.x + dx, cur.z + dz, out float nextY))
                { cur.x += dx; cur.z += dz; _floorY = nextY; }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepCoracaoAnuCandidate(cur, cur.x + dx, cur.z, out float yX))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepCoracaoAnuCandidate(cur, cur.x, cur.z + dz, out float yZ))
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
                        if (TryStepCoracaoAnuCandidate(cur, rx, rz, out float ry))
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
                    }
                }
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(wish, Vector3.up), 1f - Mathf.Exp(-12f * dt));
            }
            if (!isMounted && _grounded && !keysBlocked && DesktopInputRouter.WasJumpPressed()) { _jumpVelY = 6.8f; _grounded = false; }
            if (!_grounded)
            {
                _jumpVelY -= 19.5f * dt; cur.y += _jumpVelY * dt;
                float g = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
                if (cur.y <= g) { cur.y = g; _jumpVelY = 0f; _grounded = true; }
            }
            else cur.y = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
            _heroActor.position = cur;
            if (_hasMapWalkTarget && wish.sqrMagnitude > 0.001f)
            {
                float sdx = cur.x - _mapWalkStuckAnchor.x;
                float sdz = cur.z - _mapWalkStuckAnchor.z;
                if (sdx * sdx + sdz * sdz >= MapWalkStuckMinProgressSqr)
                {
                    _mapWalkStuckAnchor = cur;
                    _mapWalkStuckTimer = 0f;
                }
                else
                {
                    _mapWalkStuckTimer += dt;
                    if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                    {
                        _hasMoveTarget = false;
                        ClearMapWalkPath();
                    }
                }
            }
            else if (_hasMapWalkTarget)
            {
                _mapWalkStuckAnchor = cur;
                _mapWalkStuckTimer = 0f;
            }
            if (!isMounted)
            {
                var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
                animCtrl?.SetExplorationLocomotion(wish.sqrMagnitude > 0.01f ? (sprint ? 1.0f : 0.65f) : 0f, sprint, _floorY, dt);
            }
        }

        private void TickInteractionProximity(float dt)
        {
            _nearestStation = null; _nearestShrine = null; _nearestLootDrop = null;
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null && _heroActor != null) _nearestLootDrop = lootMgr.FindNearestCollectible(_heroActor.position, 4.2f);
            float best = float.MaxValue;
            if (_nearestLootDrop == null && _world != null && _heroActor != null)
            {
                for (int i = 0; i < _world.Interactables.Count; i++)
                {
                    var st = _world.Interactables[i];
                    if (st == null || !st.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(_heroActor.position, st.transform.position);
                    if (d <= st.SearchRadiusMeters && d < best) { best = d; _nearestStation = st; }
                }
                if (_nearestStation == null && _world.HabitatDirector != null)
                    _nearestShrine = _world.HabitatDirector.FindNearestShrine(_heroActor.position, 5.2f);
            }
            if (_nearestLootDrop != null && lootMgr != null && _heroActor != null)
            {
                if (_onPickLootDrop == null) _onPickLootDrop = CollectLootDrop;
                lootMgr.ConfigureLateralLootPrompt(
                    _worldPrompt,
                    _nearestLootDrop,
                    _heroActor.position,
                    4.2f,
                    GameSettingsManager.CurrentLanguage,
                    _onPickLootDrop);
            }
            else if (_nearestStation != null)
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                _worldPrompt.Tick(MainCamera, _nearestStation.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(IsEnglish ? _nearestStation.DisplayNameEn : _nearestStation.DisplayNamePt, false), true, dt);
            }
            else if (_nearestShrine != null)
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                _worldPrompt.Tick(MainCamera, _nearestShrine.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(_nearestShrine.GetTitle(IsEnglish), false), true, dt);
            }
            else
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                _worldPrompt.Hide(dt);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame && !UIInputBlocker.AreGameplayKeysBlocked) ExecuteCurrentInteract();
        }

        private void ExecuteCurrentInteract()
        {
            if (_nearestLootDrop != null)
            {
                CollectLootDrop(_nearestLootDrop);
                return;
            }
            if (_nearestStation != null) HandleStation(_nearestStation);
            else if (_nearestShrine != null) _world?.HabitatDirector?.TryReadShrine(_nearestShrine, out _);
        }

        private void CollectLootDrop(WorldLootDrop3D drop)
        {
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null && _session != null && drop != null)
            {
                lootMgr.TryCollect(drop, _session, _heroActor, msg => ShowToast(msg, 3.0f));
                _unifiedCompactHud?.Refresh(_session);
            }
        }

        private void HandleStation(CoracaoAnuInteractableStation st)
        {
            switch (st.InteractKind)
            {
                case CoracaoAnuInteractKind.Checkpoint:
                    ActivateCheckpoint(st.InteractRefId, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt, true);
                    break;
                case CoracaoAnuInteractKind.AssembleTenHeroes:
                    _progress.AllTenHeroesAssembled = true;
                    PersistProgress();
                    ShowToast(IsEnglish
                        ? "✦ All 10 United Heroes stand together! Clear the 3 Visions Chambers (10b)."
                        : "✦ Os 10 Herois Unidos juraram juntos! Purifique as 3 Camaras das Tres Visoes (10b).", 4.6f);
                    break;
                case CoracaoAnuInteractKind.VisionPastChamber:
                    HarmonizeVision(VisionPlaneId.PastLoops, st.InteractKind, "Visao do Passado (Loops Mortais)");
                    break;
                case CoracaoAnuInteractKind.VisionPresentChamber:
                    HarmonizeVision(VisionPlaneId.PresentEternalNight, st.InteractKind, "Visao do Presente (Noite Eterna)");
                    break;
                case CoracaoAnuInteractKind.VisionFutureChamber:
                    HarmonizeVision(VisionPlaneId.FutureFixedSentence, st.InteractKind, "Visao do Futuro (Sentenca Fixa)");
                    break;
                case CoracaoAnuInteractKind.FreeWillDilemma:
                    OpenFreeWillDilemmaModal();
                    break;
                case CoracaoAnuInteractKind.TreasureChest:
                case CoracaoAnuInteractKind.SuperChest:
                    OpenChest(st.InteractRefId, st.InteractKind == CoracaoAnuInteractKind.SuperChest, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt);
                    break;
                case CoracaoAnuInteractKind.ButterflyMonumentAltar:
                    OpenButterflyMonumentModal();
                    break;
                case CoracaoAnuInteractKind.MothershipExtractionPad:
                    ReturnToMotherShipFromCoracaoAnu();
                    break;
            }
        }

        private void HarmonizeVision(VisionPlaneId plane, CoracaoAnuInteractKind kind, string labelPt)
        {
            _threeVisionsEnigma.HarmonizePlane(plane);
            _threeVisionsEnigma.ApplyToProgress(_progress);
            if (_progress.ThreeVisionsSolved)
                _session?.MarkPhaseEnigmaSolved(ThreeVisionsEnigmaFlagId);
            UpdateVisionBeacon(kind, true);
            PersistProgress();
            string msg = $"✦ {labelPt} harmonizada!";
            if (_threeVisionsEnigma.TryTriggerConvergenceStrike(out string extra))
                msg += " " + extra;
            ShowToast(msg, 4.8f);
        }

        private void OpenFreeWillDilemmaModal()
        {
            bool en = IsEnglish;
            var btns = new List<(string, Action)>();
            if (_progress.DilemmaChoice == CoracaoAnuDilemmaChoice.None)
            {
                if (_progress.CanChooseThirdWay)
                {
                    btns.Add((LocalizationCatalog.T(
                        "✦ [TERCEIRA VIA] Sintese das Tres Visoes (1.6x · Liberta o Livre-Arbitrio)",
                        "✦ [THIRD WAY] Synthesis of Three Visions (1.6x · Frees the Galaxy)"),
                        () => ResolveFreeWillDilemma(CoracaoAnuDilemmaChoice.ThirdWayThreeVisions)));
                }
                btns.Add((LocalizationCatalog.T(
                    "[COMPAIXAO] Provacao da Borboleta (Horda 7x + Malakor Aprimorado · +320 Po)",
                    "[COMPASSION] Open Hand Trial (Brutal Horde 7x + Enraged Malakor · +320 Dust)"),
                    () => ResolveFreeWillDilemma(CoracaoAnuDilemmaChoice.CompassionOpenHand)));
                btns.Add((LocalizationCatalog.T(
                    "[ATALHO] Controle Estatico (+1200 SOB · Cicatriz Orbital no Memorial)",
                    "[SHORTCUT] Static Control (+1200 SOB · Orbital Scar in Memorial)"),
                    () => ResolveFreeWillDilemma(CoracaoAnuDilemmaChoice.ShortcutStaticControl)));
            }
            else
            {
                btns.Add((LocalizationCatalog.T(
                    "Enfrentar Arquiteto Malakor no Trono",
                    "Face Architect Malakor at the Throne"), CloseNarrativeModal));
            }
            OpenNarrativeModal(
                LocalizationCatalog.T(
                    "Dilema Final — O Livre-Arbitrio da Galaxia",
                    "Final Dilemma — Galactic Free Will"),
                CoracaoAnuDialogueCatalog.GetMalakorOpening(en) + "\n\n" + CoracaoAnuDialogueCatalog.GetBearerResponse(_session?.MainStory?.GetBearerShortName(), en),
                btns,
                portraitKey: "arquiteto_malakor");
        }

        private void ResolveFreeWillDilemma(CoracaoAnuDilemmaChoice choice)
        {
            if (_progress == null || choice == CoracaoAnuDilemmaChoice.None) return;
            if (_progress.DilemmaChoice != CoracaoAnuDilemmaChoice.None)
            {
                CloseNarrativeModal();
                return;
            }
            if (choice == CoracaoAnuDilemmaChoice.ThirdWayThreeVisions && !_progress.CanChooseThirdWay)
            {
                ShowToast(LocalizationCatalog.T(
                    "Purifique os 3 Planos de Visao antes de escolher a Terceira Via!",
                    "Clear all 3 Vision Planes before choosing the Third Way!"), 4.0f);
                return;
            }

            _progress.DilemmaChoice = choice;
            bool rewardGranted = _session != null && _session.TryMarkDilemmaRewardPaid(10);
            ChapterConsequenceStance stance;
            if (choice == CoracaoAnuDilemmaChoice.ShortcutStaticControl)
            {
                stance = ChapterConsequenceStance.ShortcutAtCost;
                if (rewardGranted && _session.Inventory != null) _session.Inventory.Gold += 1200;
            }
            else if (choice == CoracaoAnuDilemmaChoice.CompassionOpenHand)
            {
                stance = ChapterConsequenceStance.CompassionBrutalHorde;
                if (rewardGranted) _session.CrystalDust += 320;
            }
            else
            {
                stance = ChapterConsequenceStance.AwakenedThirdWay;
                if (rewardGranted) _session.CrystalDust += 260;
            }

            if (_session?.MainStory != null)
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(_session.MainStory, 10, stance);

            ApplyDilemmaToMalakorAndHorde();
            PersistProgress();
            CloseNarrativeModal();
            ShowToast(choice == CoracaoAnuDilemmaChoice.ThirdWayThreeVisions
                ? LocalizationCatalog.T(
                    "✦ SINTESE DAS TRES VISOES! O Golpe da Convergencia abriu caminho ate Malakor!",
                    "✦ SYNTHESIS OF THREE VISIONS! The Convergence Strike opened the path to Malakor!")
                : (choice == CoracaoAnuDilemmaChoice.CompassionOpenHand
                    ? LocalizationCatalog.T(
                        "PROVACAO DA BORBOLETA! A guarda suprema entrou no Trono da Convergencia!",
                        "OPEN HAND TRIAL! The supreme guard entered the Throne of Convergence!")
                    : LocalizationCatalog.T(
                        rewardGranted
                            ? "ATALHO DA ESTASE (+1200 SOB). A Guarnicao Orbital fica marcada no Memorial."
                            : "ATALHO DA ESTASE (recompensa ja resgatada). A Guarnicao Orbital fica marcada no Memorial.",
                        rewardGranted
                            ? "STASIS SHORTCUT (+1200 SOB). The Orbital Garrison is marked on the Memorial."
                            : "STASIS SHORTCUT (reward already claimed). The Orbital Garrison is marked on the Memorial.")), 5.0f);
        }

        private void OpenButterflyMonumentModal()
        {
            if (!_progress.MalakorDefeated)
            {
                ShowToast(LocalizationCatalog.T("Derrote Arquiteto Malakor primeiro!", "Defeat Architect Malakor first!"), 3.2f);
                return;
            }
            if (HasAliveDilemmaWaveEnemies())
            {
                int left = CountAliveDilemmaWaveEnemies();
                ShowToast(LocalizationCatalog.T(
                    $"Horda do dilema ainda ativa! Derrote os {left} inimigos restantes primeiro.",
                    $"Dilemma horde still active! Defeat the remaining {left} enemies first."), 3.8f);
                return;
            }
            bool en = IsEnglish;
            var btns = new List<(string, Action)>
            {
                (LocalizationCatalog.T("✦ O Brasao da Ponte (mon_brasao_ponte)", "✦ Crest of the Bridge (mon_brasao_ponte)"),
                    () => FinishChapter10AndEnterEpilogue(CoracaoAnuIds.MonumentBridgeCrestId)),
                (LocalizationCatalog.T("✦ O Circulo dos Dez (mon_circulo_dez)", "✦ Circle of the Ten (mon_circulo_dez)"),
                    () => FinishChapter10AndEnterEpilogue(CoracaoAnuIds.MonumentCircleOfTenId)),
                (LocalizationCatalog.T("✦ A Flor de Vyr na Pedra (mon_flor_vyr)", "✦ Flower of Vyr on Stone (mon_flor_vyr)"),
                    () => FinishChapter10AndEnterEpilogue(CoracaoAnuIds.MonumentVyrFlowerId))
            };
            OpenNarrativeModal(
                LocalizationCatalog.T(
                    "✦ O Momento da Borboleta — Escolha o Monumento do Epilogo",
                    "✦ Moment of the Butterfly — Choose Your Epilogue Monument"),
                CoracaoAnuDialogueCatalog.GetLifeLessonTeaching(en) + "\n\n"
                + LocalizationCatalog.T(
                    "Desbloqueia a classe suprema Nucleo Primordial (Arcano XXI) e segue diretamente para o Porto Livre de ANU!",
                    "Unlocks Supreme Class Nucleo Primordial (Arcana XXI) and transitions directly to the Free Port of ANU!"),
                btns,
                portraitKey: "cronicas_de_anu");
        }

        public void FinishChapter10AndEnterEpilogue(string monumentId)
        {
            _hasMoveTarget = false;
            ClearMapWalkPath();
            _progress.MalakorDefeated = true;
            _progress.ButterflyAwakened = true;
            _progress.EpilogueMonumentId = monumentId;
            _progress.Chapter10Completed = true;

            _session?.CompleteChapter10CoracaoAnu(monumentId);
            PersistProgress();
            CloseNarrativeModal();

            if (_session != null) KharDunSceneRuntimeController.SharedPhase1Session = _session;
            if (!MapTransitionLoadingController.TransitionToScene(CoracaoAnuIds.EpilogueSceneName, "porto_livre_anu", _session))
                SceneManager.LoadScene(CoracaoAnuIds.EpilogueSceneName, LoadSceneMode.Single);
        }

        private void OpenChest(string chestId, bool isSuper, string slotDisplayName = null)
        {
            if (string.IsNullOrEmpty(chestId) || _progress.HasOpenedChest(chestId)) return;
            _progress.MarkChestOpened(chestId);
            if (_world != null && _world.ChestRoots.TryGetValue(chestId, out var go) && go != null) go.SetActive(false);

            string resolvedDisplayName = slotDisplayName != null ? slotDisplayName.Trim() : "";
            if (resolvedDisplayName.StartsWith("Abrir ", StringComparison.OrdinalIgnoreCase))
                resolvedDisplayName = resolvedDisplayName.Substring(6).Trim();
            else if (resolvedDisplayName.StartsWith("Open ", StringComparison.OrdinalIgnoreCase))
                resolvedDisplayName = resolvedDisplayName.Substring(5).Trim();
            if (string.IsNullOrEmpty(resolvedDisplayName))
                resolvedDisplayName = isSuper ? "Super Bau da Convergencia" : "Bau do Salao Fraturado";

            var rng = new System.Random(chestId.GetHashCode() ^ System.Environment.TickCount);
            var chestKind = isSuper ? TreasureChestKind.Super : TreasureChestKind.Common;
            var res = TreasureChestCatalog.RollChestContents(
                chestId, CoracaoAnuIds.SpacePlanetId, rng, planetDangerLevel: 6,
                chestKind: chestKind,
                displayName: resolvedDisplayName);
            _session?.TreasureChests?.MarkOpened(chestId, res != null && res.IsJackpot, chestKind);

            int gold = res != null ? res.GoldEarned : (isSuper ? 1800 : 800);
            int dust = res != null ? res.CrystalDustEarned : (isSuper ? 120 : 50);
            var droppedLabels = new List<string>();
            var overflowDrops = new List<PlanetDiscover.Core.Monsters.RolledDropResult>();
            if (_session?.Inventory != null)
            {
                _session.Inventory.Gold += gold;
                _session.CrystalDust += dust;
            }
            if (res?.DroppedItems != null)
            {
                foreach (var d in res.DroppedItems)
                {
                    if (d == null || string.IsNullOrEmpty(d.ItemId)) continue;
                    int qty = Math.Max(1, d.Quantity);
                    var def = ItemCatalog.Get(d.ItemId);
                    string itemName = def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : d.ItemId;
                    droppedLabels.Add(qty > 1 ? $"{qty}x {itemName}" : itemName);
                    if (_session?.Inventory != null && !_session.Inventory.TryAddItemWithReason(d.ItemId, qty, out _))
                    {
                        overflowDrops.Add(new PlanetDiscover.Core.Monsters.RolledDropResult
                        {
                            ItemId = d.ItemId,
                            Quantity = qty,
                            RarityTier = def != null ? def.RarityTier : EquipmentRarityTier.Normal
                        });
                    }
                }
            }
            string chestLabelPt = isSuper ? "SUPER BAU" : "BAU";
            string chestLabelEn = isSuper ? "SUPER CHEST" : "CHEST";
            string itemsSuffix = droppedLabels.Count > 0 ? $" · {string.Join(", ", droppedLabels)}" : "";
            if (overflowDrops.Count > 0 && _heroActor != null)
            {
                WorldLootDropManager.EnsureForScene(gameObject.scene)?.SpawnMonsterLootDrops(
                    _heroActor.position, 0, overflowDrops,
                    (p, unused) => CoracaoAnuWorldData.SampleWalkableFloorY(p.x, p.z, out _),
                    p => { CoracaoAnuWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok); return ok; });
                ShowToast(LocalizationCatalog.T(
                    $"{chestLabelPt}: +{gold} SOB · +{dust} Po{itemsSuffix} · Inventario cheio (colete no chao com [F]).",
                    $"{chestLabelEn}: +{gold} SOB · +{dust} Dust{itemsSuffix} · Inventory full (collect on ground with [F])."), 4.6f);
            }
            else
            {
                ShowToast(LocalizationCatalog.T(
                    $"{chestLabelPt} ABERTO: +{gold} SOB · +{dust} Po{itemsSuffix}!",
                    $"{chestLabelEn} OPENED: +{gold} SOB · +{dust} Dust{itemsSuffix}!"), 4.2f);
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
        }

        private void ActivateCheckpoint(string cpId, string label, bool openModal)
        {
            if (_session == null) return;
            _progress.ActivatedCheckpoints.Add(cpId);
            if (_world != null && _world.Checkpoints.TryGetValue(cpId, out var vis) && vis != null) vis.SetActivated(true, instant: false);
            if (_session.PlayerSquad != null)
                foreach (var u in _session.PlayerSquad) if (u != null) { u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp; }
            PersistProgress();
            float px = _heroActor != null ? _heroActor.position.x : CoracaoAnuWorldData.DefaultSpawnX;
            float pz = _heroActor != null ? _heroActor.position.z : CoracaoAnuWorldData.DefaultSpawnZ;
            _session.ActivateAndPersistCheckpoint(cpId, label, CoracaoAnuIds.SceneName, out _, px, pz, _heroActor != null ? _heroActor.eulerAngles.y : 0f);
            _unifiedCompactHud?.Refresh(_session);
            ShowToast(LocalizationCatalog.T($"✦ Checkpoint Salvo: {label}", $"✦ Checkpoint Saved: {label}"), 3.4f);
            if (openModal && _saveSlotsModal != null)
                _saveSlotsModal.Open(_session, label, () => ShowToast(LocalizationCatalog.T($"Save sincronizado em {label}.", $"Save synced at {label}.")));
        }

        public void ReturnToMotherShipFromCoracaoAnu()
        {
            if (HasAliveDilemmaWaveEnemies())
            {
                int left = CountAliveDilemmaWaveEnemies();
                ShowToast(LocalizationCatalog.T(
                    $"Saida travada! Derrote a horda do dilema ({left} restantes) primeiro!",
                    $"Exit locked! Defeat the dilemma horde ({left} remaining) first!"), 3.8f);
                return;
            }
            _hasMoveTarget = false;
            ClearMapWalkPath();
            PersistProgress();
            if (_session != null)
            {
                _session.EnterMotherShipDeck(PlanetDiscover.Core.World.MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private void PersistProgress()
        {
            if (_session != null && _progress != null)
                _session.SaveCoracaoAnuProgress(_progress.ToSaveString());
        }

        private float _smartPitchLiftDeg;
        private float _smartYawOffsetDeg;
        private float _smartCamDist = float.NaN;
        private readonly SmartCameraOccluderFader _smartOccluderFader = new SmartCameraOccluderFader();
        private readonly Transform[] _camIgnore = new Transform[1];

        private void UpdateCameraTransform()
        {
            if (MainCamera == null || _heroActor == null) return;
            _camIgnore[0] = _heroActor;
            Vector3 feet = _heroActor.position; Vector3 pivot = feet + Vector3.up * 1.75f;
            float floorMinY = feet.y + 0.42f;
            float emergencyFloor = Mathf.Min(OrbitDistanceMeters, CameraCollisionRules.EmergencyMinDistance);
            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                pivot, OrbitYawDegrees, OrbitPitchDegrees, OrbitDistanceMeters, 2.2f, emergencyFloor,
                _smartYawOffsetDeg, _camIgnore, out float smartYawOffset, out float smartPitch, out float smartDist, floorMinY: floorMinY);
            float dt = Time.unscaledDeltaTime;
            _smartYawOffsetDeg = CameraCollisionRules.SmoothSmartYawOffset(_smartYawOffsetDeg, smartYawOffset, dt);
            _smartPitchLiftDeg = CameraCollisionRules.SmoothSmartPitchOffset(_smartPitchLiftDeg, Mathf.Max(0f, smartPitch - OrbitPitchDegrees), dt);
            float effYaw = OrbitYawDegrees + _smartYawOffsetDeg;
            float effPitch = Mathf.Clamp(OrbitPitchDegrees + _smartPitchLiftDeg, CameraOrbitRules.MinPitchDegrees, CameraCollisionRules.MaxSmartPitchDegrees);
            Vector3 effFullPos = CameraCollisionRules.ComputeCandidateCameraPosition(pivot, effYaw, effPitch, OrbitDistanceMeters, floorMinY);
            float liveBlocked = CameraCollisionRules.ResolveLineOfSightDistance(pivot, effFullPos, emergencyFloor, _camIgnore);
            float targetDist = Mathf.Min(smartDist, liveBlocked);
            _smartCamDist = float.IsNaN(_smartCamDist) ? targetDist : CameraCollisionRules.SmoothDistance(_smartCamDist, targetDist, dt);
            Vector3 delta = effFullPos - pivot; float len = delta.magnitude;
            Vector3 camPos = len > 0.05f ? pivot + (delta / len) * Mathf.Min(_smartCamDist, len) : effFullPos;
            if (camPos.y < floorMinY) camPos.y = floorMinY;
            MainCamera.transform.position = camPos; MainCamera.transform.LookAt(pivot);
            _smartOccluderFader.Update(MainCamera, feet, pivot, _camIgnore);
        }

        private void UpdateZoneBanner()
        {
            if (_heroActor == null) return;
            var z = CoracaoAnuWorldData.ClassifyZone(_heroActor.position.x, _heroActor.position.z);
            if (z != CurrentZone)
            {
                CurrentZone = z;
                if (_zoneBannerText != null)
                    _zoneBannerText.text = $"CORACAO DE ANU · {CoracaoAnuWorldData.GetZoneDisplayName(z, IsEnglish).ToUpperInvariant()}";
            }
        }

        private void BuildOverlayHud()
        {
            var canvasGo = new GameObject("CoracaoAnu_HudCanvas");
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

            var banner = new GameObject("ZoneBanner", typeof(RectTransform));
            banner.transform.SetParent(canvasGo.transform, false);
            var brt = banner.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f); brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -24f); brt.sizeDelta = new Vector2(620f, 38f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.88f, 0.44f), Vector2.zero, new Vector2(600f, 32f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = $"CORACAO DE ANU · {CoracaoAnuWorldData.GetZoneDisplayName(CurrentZone, IsEnglish).ToUpperInvariant()}";

            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.86f); trt.anchorMax = new Vector2(0.5f, 0.86f);
            trt.sizeDelta = new Vector2(840f, 44f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.94f, 0.72f), Vector2.zero, new Vector2(800f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);
        }

        private void OpenNarrativeModal(string title, string body, List<(string Label, Action OnClick)> buttons, string portraitKey = "")
        {
            if (_unifiedDialogueModal == null)
            {
                _unifiedDialogueModal = GetComponent<PartyDialogueBoxPanel>() ?? gameObject.AddComponent<PartyDialogueBoxPanel>();
                _unifiedDialogueModal.Build(transform);
            }
            _narrativeModalOpen = true;
            UIInputBlocker.SetModalOpen("coracao_anu_modal", true);
            _unifiedDialogueModal.ShowInteractiveDialogue(title, portraitKey, body, buttons, () =>
            {
                _narrativeModalOpen = false;
                UIInputBlocker.SetModalOpen("coracao_anu_modal", false);
            }, LocalizationCatalog.T("Fechar [ESC]", "Close [ESC]"));
        }

        private void CloseNarrativeModal()
        {
            if (_unifiedDialogueModal != null && _unifiedDialogueModal.IsOpen) _unifiedDialogueModal.Close();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("coracao_anu_modal", false);
        }

        public void ShowToast(string msg, float seconds = 3.2f)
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

        private static Text CreateUiText(string name, Transform parent, Font font, int fontSize, TextAnchor align, Color color, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = fontSize; t.alignment = align; t.color = color;
            return t;
        }
    }
}
