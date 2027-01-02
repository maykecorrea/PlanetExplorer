using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.NoZero;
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

namespace PlanetDiscover.Presentation.NoZero
{
    /// <summary>
    /// Controlador Runtime AAA da <b>4ª Fase — Capítulo IV: Nó-Zero ("Jailbreak na Nostalgia")</b>
    /// (<c>Scene_NoZero.unity</c>):
    /// - Constrói a megaestrutura cyberpunk-cósmica 2000m × 2000m (4 anéis giroscópicos concêntricos) via <see cref="NoZeroWorldBuilder"/> (4 Zonas:
    ///   04a Praça dos 11 Minutos → 04b Avenida dos Reflexos / Solenne → 04c Bastilha dos Servidores → 04d Torre do Metrônomo);
    /// - Recrutamento e combate acompanhado de <b>Rhea Voss (Quebradora de Sistemas)</b> com arma única <c>wpn_leg_quebradora</c>;
    /// - Enigma integrado <b>A Sinfonia dos Três Tempos</b> (3 Torres de Frequência Grave/Média/Aguda) + <b>Dilema Moral da Violinista Solenne</b> (3 vias);
    /// - Combate em tempo real progressivo (Lv. 30 → 44), Mini-Boss <b>Paladino Abissal Alado (Lv. 42)</b> e Chefe Final
    ///   <b>Sentinela do Ontem / Sentinela Prismática de Nó-Zero (Lv. 44)</b> (3 fases + BossUnique <c>boss_diadema_prisma_nozero</c>);
    /// - Conquista do <b>Fragmento 4/7 — Cristal do Passado</b> + HUD Unificado AAA, Minimapa Holográfico,
    ///   Crônicas de ANU, Chat Global, Rádio Cósmica (<c>bgm_no_zero</c>) e 100% conformidade com <see cref="InteractableVisualGuard"/>.
    /// </summary>
    public sealed partial class NoZeroRuntimeController : MonoBehaviour
    {
        public static string ReturnSceneName = "PlanetDiscover";

        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 20f;
        public float OrbitDistanceMeters = 10.4f;

        public NoZeroZoneId CurrentZone { get; private set; } = NoZeroZoneId.Zone04a_PracaOnzeMinutos;
        public Transform HeroTransform => _heroActor;
        public Transform RheaTransform => _rheaFollowActor;
        public NoZeroProgress Progress => _progress;
        public NoZeroBuiltWorld BuiltWorld => _world;
        public PlanetaryHabitatRuntimeDirector HabitatDirector => _habitatDirector;

        private GameSession _session;
        private CombatUnitState _heroUnit;
        private NoZeroProgress _progress;
        private NoZeroBuiltWorld _world;
        private PlanetaryHabitatRuntimeDirector _habitatDirector;
        private HabitatLoreShrineStation _nearestShrine;

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private float _jumpVelY;
        private bool _grounded = true;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        // Auto-movimento por clique/duplo-clique no solo e rota A* do mapa [M]
        private bool _hasMoveTarget;
        private Vector3 _moveTargetPos;
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>();
        private int _mapWalkPathIdx;
        private bool _mapWalkActive;
        private Vector3 _mapWalkDestPos;
        private Vector3 _mapWalkActiveWaypointPos;
        private float _mapWalkStuckTimer;
        private const float MapWalkIntermediateWaypointRadiusMeters = 1.5f;
        private const float MapWalkStuckTimeoutSeconds = 0.9f;

        // Rhea Voss acompanhando em campo após recrutamento
        private Transform _rheaFollowActor;
        private float _rheaStrikeCooldown;

        // Proximidade [F] & Modais Cósmicos Ornamentados AAA
        private NoZeroInteractableStation _nearestStation;
        private WorldLootDrop3D _nearestLootDrop;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private Action<WorldLootDrop3D> _onPickLootDrop;
        private bool _narrativeModalOpen;
        private GameObject _narrativeModalPanel;
        private Text _narrativeModalTitle;
        private Text _narrativeModalBody;
        private Transform _narrativeModalButtonsRoot;
        private Text _zoneBannerText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;
        private float _riftHazardTick;
        private bool _isRewindingDeath;
        private string _lastActivatedCheckpointId = "";

        private Canvas _hudCanvas;
        private Font _hudFont;
        private SaveSlotsModalPanel _saveSlotsModal;

        private GameLanguage CurrentLang => GameSettingsManager.CurrentLanguage;
        private bool IsEnglish => CurrentLang == GameLanguage.EN;
        private string Tr(string pt, string enHint = null) => MultiLanguageTextCatalog.Translate(pt, CurrentLang, enHint);

        private bool IsUiBlockingMovement =>
            _narrativeModalOpen
            || _isRewindingDeath
            || IsGameplayUiBlockingWorld()
            || (_saveSlotsModal != null && _saveSlotsModal.IsOpen)
            || UIInputBlocker.IsModalOpen;

        private bool ShouldHideCombatTargetOverlays =>
            IsUiBlockingMovement || MenuOpenState.BigMapOpen;

        private void Awake()
        {
            HeroMoveSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec; // DS-215: mesma velocidade em todos os mapas
            if (MainCamera == null) MainCamera = Camera.main;
            if (MainCamera == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                MainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            MainCamera.farClipPlane = Mathf.Max(6400f, PlanetDiscover.Core.World.EndlessHorizonVistaRules.MinFarClipMeters);
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            MainCamera.backgroundColor = new Color(0.04f, 0.03f, 0.11f, 1f);
        }

        private void Start()
        {
            InitializeRuntime();
        }

        public void InitializeRuntime(GameSession injectedSession = null)
        {
            if (_world != null) return;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(7742);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;

            _progress = NoZeroProgress.FromSaveString(_session.NoZeroProgressSerialized);
            HydrateHarmonicEnigmaFromProgress();
            _session.CurrentSaveSceneName = NoZeroIds.SceneName;
            _session.CurrentSaveLocationLabel = "Nó-Zero — 04a Praça dos 11 Minutos";
            _session.NotifyWorldPlanetVisited(NoZeroIds.SpacePlanetId);

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                _heroUnit = _session.PlayerSquad[0];
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
                if (_heroUnit.CurrentHp <= 0) _heroUnit.CurrentHp = _heroUnit.MaxHp;
            }

            // 1. Constrói a megaestrutura 3D completa de Nó-Zero (2000m×2000m, 4 anéis giroscópicos concêntricos, 4 zonas, fendas e 68 slots)
            var builder = new NoZeroWorldBuilder();
            _world = builder.Build(transform);

            // 2. Spawna o Herói no ponto inicial (ou pose restaurada do save!)
            SpawnHeroAtStartOrSavedPose();

            // 3. Spawna os monstros progressivos (Lv. 30 -> 44), Mini-Boss Paladino Abissal e Chefe Final Sentinela do Ontem
            SpawnAllNoZeroEnemies();
            SpawnDilemmaHordeReinforcementsIfNeeded();
            InitializePlanetaryMonsters();

            // 4. Sincroniza estado visual salvo (3 Torres de Frequência, Barreira de Fase, Baús, Checkpoints, Cristal 4/7 e Rhea)
            ApplySavedWorldVisualState();

            // 4.5. Inicializa Diretor de Habitats 2000m×2000m (7 habitats + 6 santuários de lore + fog/velocidade dinâmicos)
            _habitatDirector = gameObject.GetComponent<PlanetaryHabitatRuntimeDirector>()
                            ?? gameObject.AddComponent<PlanetaryHabitatRuntimeDirector>();
            _habitatDirector.Initialize(
                _session,
                NoZeroIds.SpacePlanetId,
                NoZeroWorldData.GetPlanetaryHabitats(),
                NoZeroWorldData.GetLoreShrines(),
                () => _heroActor != null ? _heroActor.position : new Vector3(NoZeroWorldData.DefaultSpawnX, 0f, NoZeroWorldData.DefaultSpawnZ),
                (msg, dur) => ShowToast(msg, dur),
                IsEnglish,
                _world.LoreShrinesHost,
                (x, z) => NoZeroWorldData.SampleWalkableFloorY(x, z, out _));

            // 5. Monta HUD Unificado AAA, Minimapa, Crônicas, Dock, Chat, Rádio e Modais Cósmicos
            BuildOverlayHudAndModal();
            EnsureUnifiedNoZeroHudAndSystems();

            // 6. Auto-save obrigatório na 1ª entrada no planeta + LiveWorldPoseSync para F5/Checkpoints
            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    NoZeroIds.SpacePlanetId,
                    "Nó-Zero · 04a Praça dos 11 Minutos",
                    NoZeroIds.SceneName,
                    out _);
            }

            // 7. Trava obrigatória de visual 3D em runtime (docs/INTERACTABLE_VISUAL_GUARD.md)
            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "NoZero");

            if (!_progress.IntroSeen && Application.isPlaying)
            {
                _progress.IntroSeen = true;
                PersistProgress();
                ShowToast(Tr(
                    "✦ Bem-vindo a Nó-Zero (Cap. IV)! Fale com Rhea Voss [F] na Praça dos 11 Minutos.",
                    "✦ Welcome to Node-Zero (Ch. IV)! Speak with Rhea Voss [F] in the 11-Minute Plaza."), 4.6f);
            }
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(
                _heroActor.position.x,
                _heroActor.position.z,
                _heroActor.eulerAngles.y,
                NoZeroIds.SceneName);
            targetSession.CurrentSaveLocationLabel = $"Nó-Zero · {NoZeroWorldData.GetZoneDisplayName(CurrentZone)}";
            if (_progress != null)
                targetSession.SaveNoZeroProgress(_progress.ToSaveString());
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private void OnDisable()
        {
            ClearMapWalkAndMoveTarget();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("nozero_modal", false);
            HidePlanetaryMonstersOverlay();
            HideLegacyTargetAndOverheadUi();
        }

        private void OnDestroy()
        {
            ClearMapWalkAndMoveTarget();
            _smartOccluderFader.RestoreAll();
            DisposePlanetaryMonsters();
            _combatService?.Dispose();
            CleanupUnifiedNoZeroHudSubscriptions();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("nozero_modal", false);
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
        }

        private void Update()
        {
            if (_world == null || _heroActor == null) return;
            SyncMapWalkExternalOverrides();
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            TickAmbientWorldVfx(dt);
            TickToast(dt);
            PollGlobalShortcutsInNoZero();

            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput(dt);
                TickHeroLocomotionAndGroundClick(dt);
                TickRheaCompanionFollowAndStrike(dt);
                TickCombatAndEnemies(dt);
                TickDilemmaHordeCompletionParity();
                TickPlanetaryMonsters(dt, uiBlocked: ShouldHideCombatTargetOverlays);
                TickInteractionProximityAndPrompt(dt);
            }
            else
            {
                TickPlanetaryMonsters(dt, uiBlocked: true);
                HideLegacyTargetAndOverheadUi();
                _worldPrompt.Hide(dt);
                var kb = Keyboard.current;
                if (_narrativeModalOpen && kb != null && kb.escapeKey.wasPressedThisFrame)
                    CloseNarrativeModal();
            }

            UpdateCameraTransform();
            UpdateZoneBannerAndHud();
        }

        private void SpawnHeroAtStartOrSavedPose()
        {
            float sx = NoZeroWorldData.DefaultSpawnX;
            float sz = NoZeroWorldData.DefaultSpawnZ;
            float syaw = 0f;

            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                bool sceneMatches = string.IsNullOrEmpty(_session.CurrentSaveSceneName)
                    || string.Equals(_session.CurrentSaveSceneName, NoZeroIds.SceneName, StringComparison.OrdinalIgnoreCase);
                if (sceneMatches && (Mathf.Abs(_session.HeroWorldX) > 0.01f || Mathf.Abs(_session.HeroWorldZ) > 0.01f))
                {
                    float candidateY = NoZeroWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool ok);
                    if (ok)
                    {
                        sx = _session.HeroWorldX;
                        sz = _session.HeroWorldZ;
                        syaw = _session.HeroYawDegrees;
                        _floorY = candidateY;
                    }
                }
            }

            _floorY = NoZeroWorldData.SampleWalkableFloorY(sx, sz, out _);
            Vector3 spawnPos = new Vector3(sx, _floorY, sz);

            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                existingPlaceholder: null,
                fallbackSpawnPos: spawnPos,
                fallbackYawDegrees: syaw,
                session: _session,
                parent: null,
                combatStance: true,
                equipWeapon: true);

            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_NoZero";
                _heroActor.position = new Vector3(sx, _floorY + _heroRig.FootOffsetY, sz);
                _heroActor.rotation = Quaternion.Euler(0f, syaw, 0f);
                if (_heroUnit != null)
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, _heroUnit, _session?.Avatar);
            }
            else
            {
                var fb = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_NoZero";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }

            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, "Scene_NoZero");
        }

        private void ApplySavedWorldVisualState()
        {
            if (_world == null || _progress == null) return;

            UpdateFrequencyBeaconColor(NoZeroInteractKind.FrequencyTowerLow, _progress.FrequencyLowTuned);
            UpdateFrequencyBeaconColor(NoZeroInteractKind.FrequencyTowerMid, _progress.FrequencyMidTuned);
            UpdateFrequencyBeaconColor(NoZeroInteractKind.FrequencyTowerHigh, _progress.FrequencyHighTuned);

            if (_progress.MetronomeGateOpened)
                SetPhaseGateVisualOpen(true);

            foreach (var cp in _world.Checkpoints)
            {
                if (cp.Value != null)
                    cp.Value.SetActivated(_progress.ActivatedCheckpoints.Contains(cp.Key), instant: true);
            }

            foreach (var ch in _world.ChestRoots)
            {
                if (ch.Value != null && _progress.OpenedChests.Contains(ch.Key))
                    ch.Value.SetActive(false);
            }

            if (_world.PastCrystalAltarRoot != null)
                _world.PastCrystalAltarRoot.SetActive(_progress.SentinelBossDefeated && !_progress.CrystalClaimed);

            if (_progress.RheaRecruited)
                ActivateRheaCompanionInField();
        }

        private void UpdateFrequencyBeaconColor(NoZeroInteractKind kind, bool tuned)
        {
            if (_world == null || !_world.FrequencyBeacons.TryGetValue(kind, out var mr) || mr == null || mr.sharedMaterial == null)
                return;
            Color col = tuned ? new Color(0.18f, 0.96f, 1.00f, 1f) : new Color(1.00f, 0.24f, 0.62f, 1f);
            if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", col);
            if (mr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                mr.sharedMaterial.EnableKeyword("_EMISSION");
                mr.sharedMaterial.SetColor("_EmissionColor", col * 2.8f);
            }
        }

        private void SetPhaseGateVisualOpen(bool open)
        {
            if (_world?.PhaseGateEnergyBarrier != null)
                _world.PhaseGateEnergyBarrier.SetActive(!open);
            if (_world?.PhaseGateVisualRoot != null)
            {
                Vector3 basePos = _world.PhaseGateClosedPosition;
                _world.PhaseGateVisualRoot.transform.position = open ? basePos + Vector3.up * 11.5f : basePos;
            }
        }

        private void ActivateRheaCompanionInField()
        {
            if (_world?.RheaNpcRoot != null)
                _world.RheaNpcRoot.SetActive(false);

            if (_rheaFollowActor != null) return;
            var rheaPrefab = Resources.Load<GameObject>("Models/Characters/Legendaries/Legendary_06_RheaVoss");
            if (rheaPrefab == null) return;

            Vector3 pos = _heroActor != null
                ? _heroActor.position + new Vector3(2.2f, 0f, -1.8f)
                : new Vector3(NoZeroWorldData.DefaultSpawnX + 2f, 0f, NoZeroWorldData.DefaultSpawnZ - 2f);
            var go = Instantiate(rheaPrefab);
            go.name = "Companion_RheaVoss";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            go.transform.position = pos;
            _rheaFollowActor = go.transform;
        }

        private void TickAmbientWorldVfx(float dt)
        {
            if (_world == null) return;
            float t = Time.time;

            if (_world.LocalMoteCloud != null && _heroActor != null)
                _world.LocalMoteCloud.position = new Vector3(_heroActor.position.x, _heroActor.position.y + 6f, _heroActor.position.z);

            for (int i = 0; i < _world.ConcentricGyroRings.Count; i++)
            {
                var ring = _world.ConcentricGyroRings[i];
                if (ring != null)
                    ring.Rotate(Vector3.up, (i % 2 == 0 ? 1.9f : -1.35f) * dt, Space.Self);
            }

            for (int i = 0; i < _world.FloatingCrystalShards.Count; i++)
            {
                var s = _world.FloatingCrystalShards[i];
                if (s.Shard == null) continue;
                s.Shard.position = s.BasePos + Vector3.up * (Mathf.Sin(t * 0.85f + s.Phase) * s.Amp);
                s.Shard.Rotate(Vector3.up, 7.5f * dt, Space.Self);
            }

            for (int i = 0; i < _world.SkyPatrolShips.Count; i++)
            {
                var f = _world.SkyPatrolShips[i];
                if (f.Ship == null) continue;
                float a = f.Angle + t * f.Speed;
                float x = Mathf.Cos(a) * f.Radius;
                float z = Mathf.Sin(a) * f.Radius;
                f.Ship.position = new Vector3(x, f.Height + Mathf.Sin(t * 0.75f + i) * 2.0f, z);
                Vector3 tan = new Vector3(-Mathf.Sin(a) * Mathf.Sign(f.Speed), 0f, Mathf.Cos(a) * Mathf.Sign(f.Speed));
                if (tan.sqrMagnitude > 0.001f)
                    f.Ship.rotation = Quaternion.LookRotation(tan, Vector3.up);
            }

            float pulse = 2.0f + 0.55f * Mathf.Sin(t * 2.4f);
            for (int i = 0; i < _world.PulsingEnergyMaterials.Count; i++)
            {
                var m = _world.PulsingEnergyMaterials[i];
                if (m != null && m.HasProperty("_EmissionColor"))
                {
                    Color baseCol = i == 0 ? new Color(0.84f, 0.28f, 1.00f) : new Color(0.16f, 0.92f, 1.00f);
                    m.SetColor("_EmissionColor", baseCol * pulse);
                }
            }
        }

        private void TickCameraOrbitInput(float dt)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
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
                _orbitDragging = true;
                _lastPointer = pos;
            }
            else
            {
                _orbitDragging = false;
            }

            if (!KharDunHudMinimap.PointerCapturesScroll && !UIInputBlocker.IsWorldPointerBlocked)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - scroll * 0.012f, 5.5f, 20f);
            }
        }

        private bool IsHeroMounted => _session != null && _session.IsMounted && _session.ActiveMountSpeedMetersPerSec > 0.01f;
        private bool IsHeroFlying => IsHeroMounted && _session.ActiveMountMode == MountTravelMode.Flight;

        private bool TryStepNoZeroCandidate(Vector3 cur, float candX, float candZ, out float nextFloorY, bool isFlying = false)
        {
            if (Mathf.Abs(candX) > NoZeroWorldData.HalfExtentMeters || Mathf.Abs(candZ) > NoZeroWorldData.HalfExtentMeters)
            {
                nextFloorY = _floorY;
                return false;
            }
            bool gateBlocked = !_progress.MetronomeGateOpened && NoZeroWorldData.IsCrossingPhaseBarrier(cur.x, cur.z, candX, candZ);
            if (gateBlocked) { nextFloorY = _floorY; return false; }
            float sampledY = NoZeroWorldData.SampleWalkableFloorY(candX, candZ, out bool nextWalkable);
            if (isFlying)
            {
                nextFloorY = nextWalkable ? sampledY : _floorY;
                return true;
            }
            nextFloorY = sampledY;
            if (!nextWalkable || Mathf.Abs(nextFloorY - _floorY) > 2.8f) return false;
            _heroIgnoreScratch[0] = _heroActor;
            float sweepY = Mathf.Abs(nextFloorY - _floorY) <= 0.75f ? nextFloorY : _floorY;
            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    new Vector3(cur.x, _floorY, cur.z),
                    new Vector3(candX, nextFloorY, candZ),
                    sweepY,
                    CharacterCollisionSweep.DefaultRadius,
                    CharacterCollisionSweep.DefaultHeight,
                    0.75f,
                    _heroIgnoreScratch))
                return false;
            return true;
        }

        private void TickHeroLocomotionAndGroundClick(float dt)
        {
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !UIInputBlocker.IsWorldPointerBlocked)
            {
                HandleWorldLeftClick(mouse.position.ReadValue());
                SyncMapWalkExternalOverrides();
            }

            Vector3 wishDir = Vector3.zero;
            bool steeringMapWalkFinal = false;
            float remainingMapWalkDist = -1f;
            if (move.sqrMagnitude > 0.01f)
            {
                ClearMapWalkAndMoveTarget();
                Quaternion yawQ = Quaternion.Euler(0f, OrbitYawDegrees, 0f);
                wishDir = (yawQ * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMoveTarget)
            {
                if (_mapWalkActive)
                {
                    if (TryResolveMapWalkWishDirection(_heroActor.position, out wishDir, out remainingMapWalkDist))
                        steeringMapWalkFinal = _mapWalkPath.Count == 0 || _mapWalkPathIdx >= _mapWalkPath.Count - 1;
                    else
                        ClearMapWalkAndMoveTarget();
                }
                else
                {
                    Vector3 toTarget = _moveTargetPos - _heroActor.position;
                    toTarget.y = 0f;
                    if (toTarget.magnitude > 0.9f)
                        wishDir = toTarget.normalized;
                    else
                        _hasMoveTarget = false;
                }
            }

            float castMoveMult = _combatService != null ? _combatService.CurrentCastMoveSpeedMultiplier : 1f;
            float habSpeedMult = _habitatDirector != null ? _habitatDirector.CurrentMoveSpeedMultiplier : 1f;
            bool isMounted = IsHeroMounted;
            bool isFlying = IsHeroFlying;
            float speed = isMounted
                ? TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(false, false, sprint, 1f, 1f, _session.ActiveMountSpeedMetersPerSec)
                : HeroMoveSpeed * (sprint ? TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier : 1.0f) * castMoveMult * habSpeedMult;
            Vector3 cur = _heroActor.position;
            if (!isFlying)
            {
                NoZeroWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
                if (!curOk)
                {
                    _heroIgnoreScratch[0] = _heroActor;
                    if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                            cur,
                            (Vector3 p, out float gy) =>
                            {
                                if (!_progress.MetronomeGateOpened && NoZeroWorldData.IsCrossingPhaseBarrier(cur.x, cur.z, p.x, p.z))
                                { gy = _floorY; return false; }
                                gy = NoZeroWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                                return ok && !CharacterCollisionSweep.IsBlockedAt(p, gy, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight, 0.75f, _heroIgnoreScratch);
                            },
                            out Vector3 snapped, out float snappedY, 16f))
                    {
                        cur.x = snapped.x; cur.z = snapped.z; _floorY = snappedY;
                    }
                }
            }
            if (wishDir.sqrMagnitude > 0.001f)
            {
                Vector3 prevPos = cur;
                float stepLen = speed * dt;
                if (steeringMapWalkFinal && remainingMapWalkDist >= 0f)
                    stepLen = Mathf.Min(stepLen, remainingMapWalkDist);
                Vector3 next = isFlying
                    ? cur + wishDir * stepLen
                    : SlideNoZeroBodyStep(_heroActor, cur, cur + wishDir * stepLen, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius);
                float dx = next.x - cur.x;
                float dz = next.z - cur.z;
                if (TryStepNoZeroCandidate(cur, cur.x + dx, cur.z + dz, out float nextFloorY, isFlying))
                {
                    cur.x += dx; cur.z += dz; _floorY = nextFloorY;
                }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepNoZeroCandidate(cur, cur.x + dx, cur.z, out float yX, isFlying))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepNoZeroCandidate(cur, cur.x, cur.z + dz, out float yZ, isFlying))
                { cur.z += dz; _floorY = yZ; }
                else
                {
                    for (int a = 0; a < MoveSlideAnglesDeg.Length; a++)
                    {
                        float rad = MoveSlideAnglesDeg[a] * Mathf.Deg2Rad;
                        float cos = Mathf.Cos(rad);
                        float sin = Mathf.Sin(rad);
                        float scale = Mathf.Max(0.45f, cos) * stepLen;
                        float rx = cur.x + (wishDir.x * cos - wishDir.z * sin) * scale;
                        float rz = cur.z + (wishDir.x * sin + wishDir.z * cos) * scale;
                        if (TryStepNoZeroCandidate(cur, rx, rz, out float ry, isFlying))
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
                    }
                }

                if (_mapWalkActive)
                {
                    float mdx = cur.x - prevPos.x;
                    float mdz = cur.z - prevPos.z;
                    float minMove = Mathf.Max(0.001f, stepLen * 0.12f);
                    if (mdx * mdx + mdz * mdz < minMove * minMove)
                    {
                        _mapWalkStuckTimer += dt;
                        if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                            ClearMapWalkAndMoveTarget();
                    }
                    else
                    {
                        _mapWalkStuckTimer = 0f;
                    }
                }

                Quaternion targetRot = Quaternion.LookRotation(wishDir, Vector3.up);
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, targetRot, 1f - Mathf.Exp(-12f * dt));

                if (GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow && !_orbitDragging && Mathf.Abs(move.x) > 0.15f)
                {
                    OrbitYawDegrees = Mathf.LerpAngle(OrbitYawDegrees, _heroActor.eulerAngles.y, 1f - Mathf.Exp(-2.4f * dt));
                }
            }

            if (isFlying)
            {
                cur.x = Mathf.Clamp(cur.x, -NoZeroWorldData.HalfExtentMeters, NoZeroWorldData.HalfExtentMeters);
                cur.z = Mathf.Clamp(cur.z, -NoZeroWorldData.HalfExtentMeters, NoZeroWorldData.HalfExtentMeters);
            }

            // Pulo padrão global ([ '/~ ] / Gamepad A — Espaço é reservado para Auto-Attack!)
            if (!isMounted && _grounded && !keysBlocked && DesktopInputRouter.WasJumpPressed())
            {
                _jumpVelY = 6.9f;
                _grounded = false;
            }
            if (isMounted)
            {
                _jumpVelY = 0f;
                _grounded = true;
            }
            if (!_grounded)
            {
                _jumpVelY -= 19.5f * dt;
                cur.y += _jumpVelY * dt;
                float groundTarget = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
                if (cur.y <= groundTarget)
                {
                    cur.y = groundTarget;
                    _jumpVelY = 0f;
                    _grounded = true;
                }
            }
            else
            {
                cur.y = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
            }

            _heroActor.position = cur;

            if (!isMounted)
            {
                var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
                if (animCtrl != null)
                {
                    float moveSpeedNorm = wishDir.sqrMagnitude > 0.01f ? (sprint ? 1.0f : 0.65f) : 0f;
                    animCtrl.SetExplorationLocomotion(moveSpeedNorm, sprint, _floorY, dt);
                }
            }

            // Dano de alerta se encostar na fenda temporal fora das passarelas
            _riftHazardTick -= dt;
            if (!isFlying && _riftHazardTick <= 0f && (NoZeroWorldData.IsTemporalRiftVoid(cur.x, cur.z) || NoZeroWorldData.IsOpticFiberTrench(cur.x, cur.z)))
            {
                float checkY = NoZeroWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool onDeck);
                if (!onDeck && cur.y <= checkY + 0.5f)
                {
                    _riftHazardTick = 1.1f;
                    ApplyDamageToHero(Mathf.Max(18, _heroUnit != null ? _heroUnit.MaxHp / 16 : 32), "DISTORÇÃO DE LOOP");
                }
            }

            if (!isFlying)
                EnforceNoZeroCharacterBodySeparation();
        }

        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _noZeroBodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(24);
        private readonly List<WorldBodyHandle> _noZeroHandleScratch = new List<WorldBodyHandle>(24);

        private Vector3 SlideNoZeroBodyStep(Transform mover, Vector3 from, Vector3 desired, float moverRadius)
        {
            _noZeroBodyScratch.Clear();
            if (!IsHeroFlying && _heroActor != null && _heroActor != mover && _heroActor.gameObject.activeInHierarchy)
                _noZeroBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_heroActor.position.x, _heroActor.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, true, 1.35f));
            if (_rheaFollowActor != null && _rheaFollowActor != mover && _rheaFollowActor.gameObject.activeInHierarchy)
                _noZeroBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_rheaFollowActor.position.x, _rheaFollowActor.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius, true, 1.0f));
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || e.Root == mover || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                float dx = ep.x - from.x, dz = ep.z - from.z;
                if (dx * dx + dz * dz > 144f) continue;
                float r = e.Spec.IsFinalBoss ? 1.45f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f);
                _noZeroBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(ep.x, ep.z, r, false, 0f));
            }
            CollectPlanetarySolidBodies(from, 144f, _noZeroBodyScratch);
            if (_noZeroBodyScratch.Count == 0) return desired;
            return WorldCharacterBodyConflictResolver.SlideStepAroundBodies(from, desired, moverRadius, _noZeroBodyScratch, out _);
        }

        private void EnforceNoZeroCharacterBodySeparation()
        {
            if (_heroActor == null) return;
            _noZeroHandleScratch.Clear();
            int heroIdx = -1;
            if (!IsHeroFlying)
            {
                heroIdx = _noZeroHandleScratch.Count;
                _noZeroHandleScratch.Add(new WorldBodyHandle(_heroActor, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, true, 1.35f));
            }
            int compIdx = -1;
            if (_rheaFollowActor != null && _rheaFollowActor.gameObject.activeInHierarchy)
            {
                compIdx = _noZeroHandleScratch.Count;
                _noZeroHandleScratch.Add(new WorldBodyHandle(_rheaFollowActor, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius, true, 1.0f));
            }
            Vector3 hp = _heroActor.position;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                float dx = ep.x - hp.x, dz = ep.z - hp.z;
                if (dx * dx + dz * dz > 64f) continue;
                float r = e.Spec.IsFinalBoss ? 1.45f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f);
                _noZeroHandleScratch.Add(new WorldBodyHandle(e.Root, r, false, 0f));
            }
            CollectPlanetarySolidHandles(hp, 64f, _noZeroHandleScratch);
            if (_noZeroHandleScratch.Count < 2) return;
            WorldCharacterBodyConflictResolver.ResolveWorldOverlaps(
                _noZeroHandleScratch,
                canStep: (idx, from, to) =>
                {
                    float fy = NoZeroWorldData.SampleWalkableFloorY(to.x, to.z, out bool ok);
                    return ok && Mathf.Abs(fy - from.y) <= 2.8f;
                },
                applyNewPos: (idx, p) =>
                {
                    float fy = NoZeroWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                    float y = ok ? fy : p.y;
                    if (idx == heroIdx)
                    {
                        _floorY = y;
                        _heroActor.position = new Vector3(p.x, y + (_heroRig != null ? _heroRig.FootOffsetY : 0f), p.z);
                    }
                    else if (idx == compIdx)
                    {
                        _rheaFollowActor.position = new Vector3(p.x, y, p.z);
                    }
                });
        }

        private void TickRheaCompanionFollowAndStrike(float dt)
        {
            if (_rheaFollowActor == null || _heroActor == null) return;
            Vector3 desired = _heroActor.position - _heroActor.forward * 2.4f + _heroActor.right * 1.8f;
            float gy = NoZeroWorldData.SampleWalkableFloorY(desired.x, desired.z, out bool ok);
            desired.y = ok ? gy : _floorY;

            Vector3 rPos = _rheaFollowActor.position;
            Vector3 delta = desired - rPos;
            delta.y = 0f;
            if (delta.magnitude > 1.35f)
            {
                Vector3 step = delta.normalized * Mathf.Min(delta.magnitude, HeroMoveSpeed * 1.18f * dt);
                Vector3 nextR = SlideNoZeroBodyStep(_rheaFollowActor, rPos, rPos + step, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius);
                float fy = NoZeroWorldData.SampleWalkableFloorY(nextR.x, nextR.z, out bool okStep);
                if (okStep)
                {
                    rPos = new Vector3(nextR.x, fy, nextR.z);
                    _rheaFollowActor.position = rPos;
                }
                _rheaFollowActor.rotation = Quaternion.Slerp(_rheaFollowActor.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), 11f * dt);
            }
            EnforceNoZeroCharacterBodySeparation();
            rPos = _rheaFollowActor.position;

            // Rhea Voss aplica Corte Desmontador que quebra escudos prismáticos e causa dano explosivo!
            _rheaStrikeCooldown -= dt;
            if (_rheaStrikeCooldown <= 0f)
            {
                int rheaDmg = Mathf.Max(68, Mathf.RoundToInt((_heroUnit != null ? _heroUnit.EffectiveAtk : 155) * 0.58f));
                if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && Vector3.Distance(rPos, _selectedEnemy.Root.position) <= 20f)
                {
                    _rheaStrikeCooldown = CombatTuning.PlayerAdjustedSeconds(2.3f);
                    Vector3 aim = _selectedEnemy.Root.position - rPos;
                    aim.y = 0f;
                    if (aim.sqrMagnitude > 0.01f)
                        _rheaFollowActor.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up);
                    if (_selectedEnemy.PrismShieldActive)
                    {
                        _selectedEnemy.PrismShieldTimer = Mathf.Max(0f, _selectedEnemy.PrismShieldTimer - 2.5f);
                        rheaDmg = Mathf.RoundToInt(rheaDmg * 1.35f);
                    }
                    DealDamageToEnemy(_selectedEnemy, rheaDmg, isCrit: false, "RHEA · CORTE DESMONTADOR");
                }
                else if (TryFireCompanionAtPlanetaryTarget(_rheaFollowActor, 20f, rheaDmg, "RHEA · CORTE DESMONTADOR"))
                {
                    _rheaStrikeCooldown = CombatTuning.PlayerAdjustedSeconds(2.3f);
                }
            }
        }

        private void TickInteractionProximityAndPrompt(float dt)
        {
            _nearestStation = null;
            _nearestLootDrop = null;
            _nearestShrine = null;

            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null && _heroActor != null)
                _nearestLootDrop = lootMgr.FindNearestCollectible(_heroActor.position, 4.2f);

            float bestDist = float.MaxValue;
            if (_nearestLootDrop == null && _world != null && _heroActor != null)
            {
                Vector3 hp = _heroActor.position;
                for (int i = 0; i < _world.Interactables.Count; i++)
                {
                    var st = _world.Interactables[i];
                    if (st == null || !st.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(hp, st.transform.position);
                    if (d <= st.SearchRadiusMeters && d < bestDist)
                    {
                        bestDist = d;
                        _nearestStation = st;
                    }
                }
            }

            if (_nearestLootDrop == null && _nearestStation == null && _habitatDirector != null && _heroActor != null)
            {
                _nearestShrine = _habitatDirector.FindNearestShrine(_heroActor.position, 4.8f);
            }

            if (_nearestLootDrop != null && lootMgr != null && _heroActor != null)
            {
                if (_onPickLootDrop == null) _onPickLootDrop = CollectLootDrop;
                lootMgr.ConfigureLateralLootPrompt(
                    _worldPrompt,
                    _nearestLootDrop,
                    _heroActor.position,
                    4.2f,
                    CurrentLang,
                    _onPickLootDrop);
            }
            else if (_nearestStation != null)
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                string label = IsEnglish ? _nearestStation.DisplayNameEn : _nearestStation.DisplayNamePt;
                string txt = WorldInteractPromptView.CurrentInteractText(label, socketIsName: false);
                _worldPrompt.Tick(MainCamera, _nearestStation.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset, txt, true, dt);
            }
            else if (_nearestShrine != null)
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                string title = _nearestShrine.GetTitle(IsEnglish);
                string prefix = IsEnglish ? "Read Lore Shrine" : "Ler Santuário de Lore";
                string txt = WorldInteractPromptView.CurrentInteractText($"{prefix} · {title}", socketIsName: false);
                _worldPrompt.Tick(MainCamera, _nearestShrine.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset, txt, true, dt);
            }
            else
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                _worldPrompt.Hide(dt);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame)
                ExecuteCurrentInteract();
        }

        private void ExecuteCurrentInteract()
        {
            if (_nearestLootDrop != null)
            {
                CollectLootDrop(_nearestLootDrop);
                return;
            }
            if (_nearestStation != null)
            {
                HandleStationInteraction(_nearestStation);
                return;
            }
            if (_nearestShrine != null && _habitatDirector != null)
            {
                _habitatDirector.TryReadShrine(_nearestShrine, out _);
            }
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

        private void HandleStationInteraction(NoZeroInteractableStation st)
        {
            if (st == null) return;
            switch (st.InteractKind)
            {
                case NoZeroInteractKind.Checkpoint:
                    ActivateCheckpoint(st.InteractRefId, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt, openSaveSlotsModal: true);
                    break;

                case NoZeroInteractKind.RheaCompanion:
                    OpenRheaRecruitmentModal();
                    break;

                case NoZeroInteractKind.SolenneDilemma:
                    OpenSolenneDilemmaModal();
                    break;

                case NoZeroInteractKind.FrequencyTowerLow:
                case NoZeroInteractKind.FrequencyTowerMid:
                case NoZeroInteractKind.FrequencyTowerHigh:
                    HandleFrequencyTowerInteraction(st.InteractKind);
                    break;

                case NoZeroInteractKind.MetronomePhaseGate:
                    HandleMetronomePhaseGateInteraction();
                    break;

                case NoZeroInteractKind.HarmonicHealStation:
                    HealSquadAtHarmonicStation();
                    break;

                case NoZeroInteractKind.TreasureChest:
                case NoZeroInteractKind.SuperChest:
                    OpenNoZeroTreasureChest(st.InteractRefId, st.InteractKind == NoZeroInteractKind.SuperChest);
                    break;

                case NoZeroInteractKind.PastCrystalAltar:
                    ClaimPastCrystalFragment04();
                    break;

                case NoZeroInteractKind.MothershipExtractionPad:
                    ReturnToMotherShipFromNoZero();
                    break;
            }
        }

        private void OpenRheaRecruitmentModal()
        {
            bool en = IsEnglish;
            var buttons = new List<(string, Action)>();
            if (!_progress.RheaRecruited)
            {
                buttons.Add((Tr("✦ Recrutar Rhea Voss (Quebradora de Sistemas)", "✦ Recruit Rhea Voss (System Breaker)"), () =>
                {
                    _progress.RheaRecruited = true;
                    _session?.EnsureRheaVossInPlayerSquad();
                    ActivateRheaCompanionInField();
                    PersistProgress();
                    CloseNarrativeModal();
                    ShowToast(Tr(
                        "✦ Rhea Voss juntou-se ao Esquadrão com a Desmontadora Vulcânica Divina!",
                        "✦ Rhea Voss joined your squad with her Divine Volcanic Dismantler!"), 4.4f);
                }));
            }
            else
            {
                buttons.Add((Tr("Revisar Objetivo da Sinfonia dos Três Tempos", "Review Symphony of Three Times Objective"), CloseNarrativeModal));
            }
            OpenNarrativeModal(NoZeroDialogueCatalog.GetRheaIntroTitle(en), NoZeroDialogueCatalog.GetRheaIntroBody(en), buttons, portraitKey: "rhea_voss");
        }

        private void OpenSolenneDilemmaModal()
        {
            bool en = IsEnglish;
            _progress.MetSolenne = true;
            var buttons = new List<(string, Action)>();

            if (_progress.DilemmaChoice == NoZeroDilemmaChoice.None)
            {
                if (_progress.CanChooseThirdWay)
                {
                    buttons.Add((Tr(
                        "✦ [TERCEIRA VIA] Dissonância Cirúrgica (Sinfonia 3/3 · Salva Solenne +105 Pó)",
                        "✦ [THIRD WAY] Surgical Dissonance (Symphony 3/3 · Saves Solenne +105 Dust)"),
                        () => ResolveSolenneDilemma(NoZeroDilemmaChoice.ThirdWaySurgicalDissonance)));
                }
                buttons.Add((Tr(
                    "[COMPAIXÃO] Provação da Sinfonia Quebrada (Horda Brutal · Salva Solenne +125 Pó)",
                    "[COMPASSION] Broken Symphony Trial (Brutal Horde · Saves Solenne +125 Dust)"),
                    () => ResolveSolenneDilemma(NoZeroDilemmaChoice.CompassionBrokenSymphony)));

                buttons.Add((Tr(
                    "[ATALHO] Corte Bruto da Malha (+240 JP · Sacrifica Solenne)",
                    "[SHORTCUT] Brute Neural Cut (+240 JP · Sacrifices Solenne)"),
                    () => ResolveSolenneDilemma(NoZeroDilemmaChoice.ShortcutBruteCut)));
            }
            else
            {
                buttons.Add((Tr("Restaurar 100% HP/MP na Estação Harmônica", "Harmonize & Restore Squad (100% HP/MP)"), () =>
                {
                    CloseNarrativeModal();
                    HealSquadAtHarmonicStation();
                }));
            }

            // No dedicated portrait exists for Solenne in CharacterPortraitCatalog / Textures/UI/Portraits/.
            OpenNarrativeModal(NoZeroDialogueCatalog.GetSolenneTitle(en), NoZeroDialogueCatalog.GetSolenneBody(_progress, en), buttons, portraitKey: "");
        }

        private readonly NoZeroHarmonicEnigma _harmonicEnigma = new NoZeroHarmonicEnigma();

        private void HydrateHarmonicEnigmaFromProgress()
        {
            if (_progress == null) return;
            bool flagSolved = _session != null && _session.IsPhaseEnigmaSolved(NoZeroHarmonicEnigma.SolvedFlagId);
            if (flagSolved && !_progress.SymphonySolved)
            {
                _progress.FrequencyLowTuned = true;
                _progress.FrequencyMidTuned = true;
                _progress.FrequencyHighTuned = true;
            }
            else if (_progress.SymphonySolved && _session != null && !flagSolved)
            {
                _session.MarkPhaseEnigmaSolved(NoZeroHarmonicEnigma.SolvedFlagId);
            }
            _harmonicEnigma.RestoreFromProgress(_progress);
            _progress.FrequencyLowTuned = _harmonicEnigma.IsTowerTuned(0);
            _progress.FrequencyMidTuned = _harmonicEnigma.IsTowerTuned(1);
            _progress.FrequencyHighTuned = _harmonicEnigma.IsTowerTuned(2);
        }

        private void ResolveSolenneDilemma(NoZeroDilemmaChoice choice)
        {
            if (_progress == null || _progress.DilemmaChoice != NoZeroDilemmaChoice.None || choice == NoZeroDilemmaChoice.None)
                return;
            if (choice == NoZeroDilemmaChoice.ThirdWaySurgicalDissonance && !_progress.CanChooseThirdWay)
            {
                ShowToast(Tr(
                    "Conclua a Sinfonia dos Três Tempos antes de escolher a Terceira Via.",
                    "Complete the Symphony of Three Times before choosing the Third Way."), 3.8f);
                return;
            }

            _progress.DilemmaChoice = choice;
            ChapterConsequenceStance stance;
            bool canPayBonus = choice != NoZeroDilemmaChoice.ShortcutBruteCut || _session?.PlayerSquad != null;
            bool paidBonus = _session != null && canPayBonus && _session.TryMarkDilemmaRewardPaid(4);
            if (choice == NoZeroDilemmaChoice.ShortcutBruteCut)
            {
                stance = ChapterConsequenceStance.ShortcutAtCost;
                if (paidBonus)
                {
                    bool spilloverApplied = false;
                    for (int i = 0; i < _session.PlayerSquad.Count; i++)
                    {
                        var u = _session.PlayerSquad[i];
                        if (u == null) continue;
                        bool grantSpillover = !spilloverApplied;
                        if (grantSpillover) spilloverApplied = true;
                        ExperienceSystem.AwardExperience(u, 0, 240, grantSpillover ? _session.PlayerSquad : null);
                    }
                }
            }
            else if (choice == NoZeroDilemmaChoice.CompassionBrokenSymphony)
            {
                stance = ChapterConsequenceStance.CompassionBrutalHorde;
                if (paidBonus) _session.CrystalDust += 125;
            }
            else
            {
                stance = ChapterConsequenceStance.AwakenedThirdWay;
                if (paidBonus) _session.CrystalDust += 105;
            }

            if (_session?.MainStory != null)
            {
                if (_session.MainStory.CurrentChapterIndex == 4)
                    _session.MainStory.SelectedChapterStance = stance;
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(_session.MainStory, 4, stance);
            }

            SpawnDilemmaHordeReinforcementsIfNeeded();
            if (_session?.MainStory != null && _session.MainStory.CurrentChapterIndex == 4)
            {
                if (stance == ChapterConsequenceStance.AwakenedThirdWay && !HasAliveDilemmaWaveEnemies())
                    _session.MainStory.ChapterHordeCleared = true;
                else if (stance == ChapterConsequenceStance.CompassionBrutalHorde
                    && _dilemmaHordeSpawned
                    && HasAnySpawnedDilemmaWaveEnemy()
                    && !HasAliveDilemmaWaveEnemies())
                    _session.MainStory.ChapterHordeCleared = true;
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
            CloseNarrativeModal();

            string shortcutSuffixPt = paidBonus ? "(+240 JP)" : "(bônus já resgatado)";
            string shortcutSuffixEn = paidBonus ? "(+240 JP)" : "(bonus already claimed)";
            string msg = choice == NoZeroDilemmaChoice.ThirdWaySurgicalDissonance
                ? Tr("✦ TERCEIRA VIA ATIVADA! Dissonância Cirúrgica libertou Solenne viva e liberou a Barreira do Metrônomo!",
                     "✦ THIRD WAY ACTIVATED! Surgical Dissonance freed Solenne alive and unlocked the Metronome Barrier!")
                : choice == NoZeroDilemmaChoice.CompassionBrokenSymphony
                    ? Tr("SINFONIA QUEBRADA! Solenne libertada — horda de sentinelas detectada no Santuário Sul!",
                         "BROKEN SYMPHONY! Solenne freed — sentinel horde detected at the South Sanctuary!")
                    : Tr($"CORTE BRUTO EXECUTADO {shortcutSuffixPt}. A Barreira de Fase do Metrônomo foi forçada.",
                         $"BRUTE CUT EXECUTED {shortcutSuffixEn}. The Metronome Phase Barrier has been forced open.");
            ShowToast(msg, 4.5f);
        }

        public bool HasAliveDilemmaWaveEnemies()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Alive && e.Spec != null && e.Spec.IsHordeReinforcement)
                    return true;
            }
            return false;
        }

        public int CountAliveDilemmaWaveEnemies()
        {
            int count = 0;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Alive && e.Spec != null && e.Spec.IsHordeReinforcement)
                    count++;
            }
            return count;
        }

        private bool HasAnySpawnedDilemmaWaveEnemy()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Spec != null && e.Spec.IsHordeReinforcement)
                    return true;
            }
            return false;
        }

        private void TickDilemmaHordeCompletionParity()
        {
            if (_session?.MainStory == null || _progress == null) return;
            if (_progress.DilemmaChoice == NoZeroDilemmaChoice.None) return;
            if (_session.MainStory.CurrentChapterIndex != 4 || _session.MainStory.ChapterHordeCleared) return;
            if (_progress.DilemmaChoice == NoZeroDilemmaChoice.ThirdWaySurgicalDissonance)
            {
                if (!HasAliveDilemmaWaveEnemies())
                    _session.MainStory.ChapterHordeCleared = true;
                return;
            }
            if (_progress.DilemmaChoice == NoZeroDilemmaChoice.CompassionBrokenSymphony
                && _dilemmaHordeSpawned
                && HasAnySpawnedDilemmaWaveEnemy()
                && !HasAliveDilemmaWaveEnemies())
            {
                _session.MainStory.ChapterHordeCleared = true;
                ShowToast(Tr(
                    "Horda do dilema derrotada! Provação concluída — o Cristal do Passado poderá ser reivindicado após o chefe.",
                    "Dilemma horde cleared! Trial complete — the Past Crystal can be claimed after defeating the boss."), 4.4f);
                _questTracker?.Refresh(_session);
            }
        }

        private void HandleFrequencyTowerInteraction(NoZeroInteractKind kind)
        {
            if (_progress.SymphonySolved || (_session != null && _session.IsPhaseEnigmaSolved(NoZeroHarmonicEnigma.SolvedFlagId)))
            {
                ShowToast(Tr("A Sinfonia dos Três Tempos já está em ressonância plena (1563 Hz).", "The Three-Times Symphony is already in full resonance (1563 Hz)."), 2.8f);
                return;
            }

            int towerIdx = kind == NoZeroInteractKind.FrequencyTowerLow ? 0
                : (kind == NoZeroInteractKind.FrequencyTowerMid ? 1 : 2);

            bool ok = _harmonicEnigma.TryTuneTower(towerIdx);
            _progress.FrequencyLowTuned = _harmonicEnigma.IsTowerTuned(0);
            _progress.FrequencyMidTuned = _harmonicEnigma.IsTowerTuned(1);
            _progress.FrequencyHighTuned = _harmonicEnigma.IsTowerTuned(2);

            UpdateFrequencyBeaconColor(NoZeroInteractKind.FrequencyTowerLow, _progress.FrequencyLowTuned);
            UpdateFrequencyBeaconColor(NoZeroInteractKind.FrequencyTowerMid, _progress.FrequencyMidTuned);
            UpdateFrequencyBeaconColor(NoZeroInteractKind.FrequencyTowerHigh, _progress.FrequencyHighTuned);

            if (_harmonicEnigma.IsSolved)
            {
                _session?.MarkPhaseEnigmaSolved(NoZeroHarmonicEnigma.SolvedFlagId);
            }
            PersistProgress();

            if (!ok)
            {
                ShowToast(Tr(_harmonicEnigma.CurrentHint), 4.6f);
                return;
            }

            string toast = Tr(_harmonicEnigma.CurrentHint);
            if (_progress.SymphonySolved)
            {
                toast += Tr(
                    " · SINFONIA DOS TRÊS TEMPOS COMPLETA! Fale com Solenne (Leste) para a Terceira Via ou rompa a Barreira!",
                    " · SYMPHONY SOLVED! Return to Solenne (East) for Surgical Dissonance or breach the Metronome Gate!");
            }
            ShowToast(toast, 4.8f);
        }

        private void HandleMetronomePhaseGateInteraction()
        {
            if (_progress.MetronomeGateOpened)
            {
                ShowToast(Tr("A Barreira de Fase do Metrônomo já está aberta.", "The Metronome Phase Barrier is already open."), 2.4f);
                return;
            }

            if (!_progress.CanOpenMetronomeGate)
            {
                ShowToast(Tr(
                    $"Barreira de Fase selada! Sintonize as 3 Torres de Frequência ({_progress.FrequenciesTunedCount}/3: Grave SE, Média Oeste, Aguda NE) ou decida o Dilema de Solenne (Leste).",
                    $"Phase Barrier locked! Tune all 3 Frequency Towers ({_progress.FrequenciesTunedCount}/3: Low SE, Mid West, High NE) or decide Solenne's Dilemma (East)."), 4.4f);
                return;
            }

            _progress.MetronomeGateOpened = true;
            SetPhaseGateVisualOpen(true);
            PersistProgress();
            ShowToast(Tr(
                "✦ BARREIRA DE FASE DO METRÔNOMO ROMPIDA! Entre na Arena do Pêndulo Temporal e enfrente a Sentinela do Ontem!",
                "✦ METRONOME PHASE BARRIER SHATTERED! Enter the Temporal Pendulum Arena and face the Sentinel of Yesterday!"), 4.6f);
        }

        private void HealSquadAtHarmonicStation()
        {
            if (_session?.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u == null) continue;
                    u.CurrentHp = u.MaxHp;
                    u.CurrentMp = u.MaxMp;
                }
            }
            if (_heroActor != null)
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, _heroUnit != null ? _heroUnit.MaxHp : 600, DamagePopupKind.Heal);
            _unifiedCompactHud?.Refresh(_session);
            ShowToast(Tr("✦ Estação Harmônica: 100% de HP e MP restaurados!", "✦ Harmonic Station: 100% HP & MP restored!"), 3.2f);
        }

        private void DropOverflowItemOnGround(RolledDropResult drop, Vector3 worldPos)
        {
            if (drop == null || string.IsNullOrEmpty(drop.ItemId)) return;
            var lootMgr = WorldLootDropManager.EnsureForScene(gameObject.scene);
            lootMgr?.SpawnMonsterLootDrops(
                worldPos,
                0,
                new List<RolledDropResult> { drop },
                groundYSampler: (pt, defY) =>
                {
                    float gy = NoZeroWorldData.SampleWalkableFloorY(pt.x, pt.z, out bool ok);
                    return ok ? gy : defY;
                });
        }

        private void EnsureBossUniqueItemGuaranteed(string itemId, Vector3 worldPos)
        {
            if (_session?.Inventory == null || string.IsNullOrEmpty(itemId)) return;
            if (_session.Inventory.GetCount(itemId) > 0) return;
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null)
            {
                for (int i = 0; i < lootMgr.ActiveDrops.Count; i++)
                {
                    var ad = lootMgr.ActiveDrops[i];
                    if (ad != null && string.Equals(ad.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                        return;
                }
            }
            bool added = _session.Inventory.TryAddItemWithReason(itemId, 1, out _);
            if (!added)
            {
                var def = ItemCatalog.Get(itemId);
                DropOverflowItemOnGround(new RolledDropResult
                {
                    ItemId = itemId,
                    Quantity = 1,
                    RarityTier = def != null ? def.RarityTier : EquipmentRarityTier.BossUnique
                }, worldPos);
                string nm = def != null ? def.Name : itemId;
                ShowToast(Tr(
                    $"Inventário cheio! {nm} caiu no chão para não ser perdido.",
                    $"Inventory full! {nm} dropped on the ground so it is not lost."), 5.0f);
            }
        }

        private void OpenNoZeroTreasureChest(string chestId, bool isSuper)
        {
            if (string.IsNullOrEmpty(chestId) || _progress.OpenedChests.Contains(chestId)) return;
            _progress.OpenedChests.Add(chestId);
            if (_world != null && _world.ChestRoots.TryGetValue(chestId, out var go) && go != null)
                go.SetActive(false);

            var chestKind = isSuper ? TreasureChestKind.Super : TreasureChestKind.Common;
            var rng = new System.Random(chestId.GetHashCode() ^ System.Environment.TickCount);
            var res = TreasureChestCatalog.RollChestContents(
                chestId,
                NoZeroIds.SpacePlanetId,
                rng,
                planetDangerLevel: 3,
                chestKind: chestKind,
                displayName: isSuper ? "Super Baú do Cofre do Metrônomo" : "Baú Quântico de Nó-Zero");

            _session?.TreasureChests?.MarkOpened(chestId, res != null && res.IsJackpot, chestKind);

            int gold = res != null ? res.GoldEarned : (isSuper ? 560 : 240);
            int dust = res != null ? res.CrystalDustEarned : 0;
            var itemNames = new List<string>();
            bool droppedOverflow = false;
            Vector3 dropPos = _heroActor != null ? _heroActor.position : new Vector3(NoZeroWorldData.DefaultSpawnX, _floorY, NoZeroWorldData.DefaultSpawnZ);
            if (_session?.Inventory != null)
            {
                _session.Inventory.Gold += gold;
                _session.CrystalDust += dust;
            }
            if (res?.DroppedItems != null)
            {
                for (int i = 0; i < res.DroppedItems.Count; i++)
                {
                    var d = res.DroppedItems[i];
                    if (d == null || string.IsNullOrEmpty(d.ItemId)) continue;
                    int qty = Math.Max(1, d.Quantity);
                    if (_session?.Inventory != null && !_session.Inventory.TryAddItemWithReason(d.ItemId, qty, out _))
                    {
                        DropOverflowItemOnGround(d, dropPos);
                        droppedOverflow = true;
                    }
                    string itemName = ItemCatalog.Get(d.ItemId)?.Name ?? d.ItemId;
                    itemNames.Add(qty > 1 ? $"{qty}x {itemName}" : itemName);
                }
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);

            string itemsSummary = itemNames.Count > 0 ? string.Join(", ", itemNames) : "Relíquia Quântica de Nó-Zero";
            string dustPartPt = dust > 0 ? $" · +{dust} Pó de Estrela" : "";
            string dustPartEn = dust > 0 ? $" · +{dust} Star Dust" : "";
            string chestLabelPt = isSuper ? "SUPER BAÚ" : "BAÚ";
            string chestLabelEn = isSuper ? "SUPER CHEST" : "CHEST";
            string msg = droppedOverflow
                ? Tr($"✦ {chestLabelPt} ABERTO: +{gold} SOB{dustPartPt} · {itemsSummary} (inventário cheio — item caiu no chão!)",
                     $"✦ {chestLabelEn} OPENED: +{gold} SOB{dustPartEn} · {itemsSummary} (inventory full — item dropped on ground!)")
                : Tr($"✦ {chestLabelPt} ABERTO: +{gold} SOB{dustPartPt} · {itemsSummary}!",
                     $"✦ {chestLabelEn} OPENED: +{gold} SOB{dustPartEn} · {itemsSummary}!");
            ShowToast(msg, 4.2f);
        }

        private void ClaimPastCrystalFragment04()
        {
            if (!_progress.SentinelBossDefeated)
            {
                ShowToast(Tr("Derrote a Sentinela do Ontem primeiro!", "Defeat the Sentinel of Yesterday first!"), 3.0f);
                return;
            }
            if (HasAliveDilemmaWaveEnemies())
            {
                int left = CountAliveDilemmaWaveEnemies();
                ShowToast(Tr(
                    $"Horda do dilema ainda ativa! Derrote os {left} inimigos restantes primeiro.",
                    $"Dilemma horde still active! Defeat the remaining {left} enemies first."), 3.6f);
                return;
            }
            if (_progress.CrystalClaimed) return;

            _progress.CrystalClaimed = true;
            _progress.Chapter04Completed = true;
            if (_world?.PastCrystalAltarRoot != null)
                _world.PastCrystalAltarRoot.SetActive(false);

            if (_session != null)
            {
                if (_session.MainStory != null && _session.MainStory.CurrentChapterIndex == 4 && _progress.DilemmaChoice != NoZeroDilemmaChoice.None)
                    _session.MainStory.ChapterHordeCleared = true;
                _session.CompleteChapter04NoZero(out _);
                if (_session.Journey == null || (!_session.Journey.CosmicAct05Completed && !_session.Journey.Chapter05Completed))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act5Id;
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);

            bool en = IsEnglish;
            var buttons = new List<(string, Action)>
            {
                (Tr("✦ Retornar à Nave-Mãe Planetária (Próx.: Cap. V Miragem de Vidro)", "✦ Return to Planetary Mothership (Next: Ch. V Glass Mirage)"), ReturnToMotherShipFromNoZero),
                (Tr("Continuar Explorando Nó-Zero", "Continue Exploring Node-Zero"), CloseNarrativeModal)
            };
            OpenNarrativeModal(NoZeroDialogueCatalog.GetChapterVictoryTitle(en), NoZeroDialogueCatalog.GetChapterVictoryBody(_progress, en), buttons, portraitKey: "rhea_voss");
        }

        private static readonly string[] CheckpointPriorityOrder =
        {
            NoZeroIds.Checkpoint03Metronome,
            NoZeroIds.Checkpoint02Avenue,
            NoZeroWorldData.Checkpoint05ServerArchiveId,
            NoZeroWorldData.Checkpoint04LoopDistrictId,
            NoZeroIds.Checkpoint01Plaza
        };

        private void ResolveLastActivatedCheckpointPosition(out float rx, out float rz)
        {
            rx = NoZeroWorldData.DefaultSpawnX;
            rz = NoZeroWorldData.DefaultSpawnZ;
            if (_progress == null || _world == null) return;

            string chosenId = null;
            if (!string.IsNullOrEmpty(_lastActivatedCheckpointId) && _progress.ActivatedCheckpoints.Contains(_lastActivatedCheckpointId))
            {
                chosenId = _lastActivatedCheckpointId;
            }
            else
            {
                for (int i = 0; i < CheckpointPriorityOrder.Length; i++)
                {
                    if (_progress.ActivatedCheckpoints.Contains(CheckpointPriorityOrder[i]))
                    {
                        chosenId = CheckpointPriorityOrder[i];
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(chosenId)) return;
            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || st.InteractKind != NoZeroInteractKind.Checkpoint) continue;
                if (!string.Equals(st.InteractRefId, chosenId, StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 candidate = st.transform.position + new Vector3(2.8f, 0f, 0f);
                NoZeroWorldData.SampleWalkableFloorY(candidate.x, candidate.z, out bool ok);
                if (!ok) candidate = st.transform.position;
                rx = candidate.x;
                rz = candidate.z;
                return;
            }
        }

        private void ActivateCheckpoint(string cpId, string label, bool openSaveSlotsModal)
        {
            if (_session == null) return;
            _lastActivatedCheckpointId = cpId ?? "";
            _progress.ActivatedCheckpoints.Add(cpId);
            if (_world != null && _world.Checkpoints.TryGetValue(cpId, out var vis) && vis != null)
                vis.SetActivated(true, instant: false);

            long consolidatedXp = SessionUnconsolidatedXpRules.ConsolidateSquad(_session.PlayerSquad, _session.ReserveSquad);
            if (_session.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u == null) continue;
                    u.CurrentHp = u.MaxHp;
                    u.CurrentMp = u.MaxMp;
                }
            }

            PersistProgress();
            float px = _heroActor != null ? _heroActor.position.x : NoZeroWorldData.DefaultSpawnX;
            float pz = _heroActor != null ? _heroActor.position.z : NoZeroWorldData.DefaultSpawnZ;
            float pyaw = _heroActor != null ? _heroActor.eulerAngles.y : 0f;

            _session.ActivateAndPersistCheckpoint(cpId, label, NoZeroIds.SceneName, out int savedSlot, px, pz, pyaw);
            _unifiedCompactHud?.Refresh(_session);

            string xpNote = consolidatedXp > 0L
                ? Tr($" (+{consolidatedXp:N0} XP consolidado)", $" (+{consolidatedXp:N0} XP consolidated)")
                : "";
            ShowToast(savedSlot > 0
                ? Tr($"✦ Checkpoint Salvo no Slot {savedSlot}{xpNote}!", $"✦ Checkpoint Saved to Slot {savedSlot}{xpNote}!")
                : Tr($"✦ Checkpoint Salvo em Nó-Zero{xpNote}!", $"✦ Checkpoint Saved on Node-Zero{xpNote}!"), 3.8f);

            if (openSaveSlotsModal && _saveSlotsModal != null)
                _saveSlotsModal.Open(_session, label, () => ShowToast(Tr($"Save sincronizado em {label}.", $"Save synced at {label}.")));
        }

        internal void CollectCheckpointFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (into == null || _world == null) return;
            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || st.InteractKind != NoZeroInteractKind.Checkpoint) continue;
                bool unlocked = _progress != null && _progress.ActivatedCheckpoints.Contains(st.InteractRefId);
                into.Add(new FastTravelMapPoint
                {
                    CheckpointId = st.InteractRefId,
                    Label = IsEnglish ? st.DisplayNameEn : st.DisplayNamePt,
                    WorldX = st.transform.position.x,
                    WorldZ = st.transform.position.z,
                    Unlocked = unlocked
                });
            }
        }

        internal bool TryFastTravelToCheckpoint(string checkpointId)
        {
            if (string.IsNullOrEmpty(checkpointId) || _world == null || _heroActor == null || _progress == null)
                return false;
            if (!_progress.ActivatedCheckpoints.Contains(checkpointId))
                return false;

            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || st.InteractKind != NoZeroInteractKind.Checkpoint) continue;
                if (!string.Equals(st.InteractRefId, checkpointId, StringComparison.OrdinalIgnoreCase)) continue;

                Vector3 tp = st.transform.position + new Vector3(2.8f, 0f, 0f);
                float fy = NoZeroWorldData.SampleWalkableFloorY(tp.x, tp.z, out bool ok);
                if (!ok)
                {
                    tp = st.transform.position;
                    fy = NoZeroWorldData.SampleWalkableFloorY(tp.x, tp.z, out _);
                }
                _floorY = fy;
                _heroActor.position = new Vector3(tp.x, fy + (_heroRig != null ? _heroRig.FootOffsetY : 0f), tp.z);
                if (_rheaFollowActor != null)
                    _rheaFollowActor.position = new Vector3(tp.x - 1.8f, fy, tp.z - 1.5f);
                ClearMapWalkAndMoveTarget();
                _habitatDirector?.ForceEvaluateNow(snapFog: false);
                ShowToast(Tr(
                    $"[VIAGEM RÁPIDA] {st.DisplayNamePt}",
                    $"[FAST TRAVEL] {st.DisplayNameEn}"), 3.0f);
                return true;
            }
            return false;
        }

        internal bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            // Do NOT reject on MenuOpenState.BigMapOpen: minimap invokes this right before closing [M].
            if (_world == null || _heroActor == null || _isRewindingDeath)
                return false;
            if (_heroUnit != null && _heroUnit.CurrentHp <= 0)
                return false;

            WalkGridNavGraph nav = _minimapSource?.Nav;
            if (nav == null)
                return false;

            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav,
                    worldX,
                    worldZ,
                    MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                    out float rx,
                    out float rz))
                return false;

            Vector3 heroPos = _heroActor.position;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    heroPos.x,
                    heroPos.z,
                    rx,
                    rz,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkAndMoveTarget();
                return true;
            }

            _combatService?.CancelJackpotChase();

            bool pathFound = nav.FindPathWorld(
                heroPos.x,
                heroPos.z,
                rx,
                rz,
                _mapWalkPath,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells);
            if (!pathFound || _mapWalkPath.Count == 0)
                _mapWalkPath.Clear();

            float ry = NoZeroWorldData.SampleWalkableFloorY(rx, rz, out bool ryOk);
            _mapWalkDestPos = new Vector3(rx, ryOk ? ry : _floorY, rz);
            _mapWalkActive = true;
            _mapWalkStuckTimer = 0f;
            _mapWalkPathIdx = _mapWalkPath.Count > 1 ? 1 : 0;
            ApplyActiveMapWalkWaypoint();
            _hasMoveTarget = true;
            return true;
        }

        internal bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            SyncMapWalkExternalOverrides();
            if (_mapWalkActive && _hasMoveTarget)
            {
                worldX = _mapWalkDestPos.x;
                worldZ = _mapWalkDestPos.z;
                return true;
            }

            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        private bool TryResolveMapWalkWishDirection(Vector3 heroPos, out Vector3 wishDir, out float remainingDistToFinal)
        {
            wishDir = Vector3.zero;
            remainingDistToFinal = -1f;

            while (_mapWalkPath.Count > 0 && _mapWalkPathIdx < _mapWalkPath.Count - 1)
            {
                NavPoint wp = _mapWalkPath[_mapWalkPathIdx];
                float dx = wp.X - heroPos.x;
                float dz = wp.Z - heroPos.z;
                if (dx * dx + dz * dz <= MapWalkIntermediateWaypointRadiusMeters * MapWalkIntermediateWaypointRadiusMeters)
                {
                    _mapWalkPathIdx++;
                    ApplyActiveMapWalkWaypoint();
                }
                else
                {
                    break;
                }
            }

            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    heroPos.x,
                    heroPos.z,
                    _mapWalkDestPos.x,
                    _mapWalkDestPos.z,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                return false;

            bool isFinal = _mapWalkPath.Count == 0 || _mapWalkPathIdx >= _mapWalkPath.Count - 1;
            Vector3 target = isFinal ? _mapWalkDestPos : _mapWalkActiveWaypointPos;
            Vector3 toTarget = target - heroPos;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist <= 0.001f)
                return false;

            wishDir = toTarget / dist;
            if (isFinal)
                remainingDistToFinal = dist;
            return true;
        }

        private void ApplyActiveMapWalkWaypoint()
        {
            if (_mapWalkPath.Count > 0 && _mapWalkPathIdx >= 0 && _mapWalkPathIdx < _mapWalkPath.Count - 1)
            {
                NavPoint wp = _mapWalkPath[_mapWalkPathIdx];
                _mapWalkActiveWaypointPos = new Vector3(wp.X, wp.Y, wp.Z);
            }
            else
            {
                _mapWalkActiveWaypointPos = _mapWalkDestPos;
            }
            _moveTargetPos = _mapWalkActiveWaypointPos;
        }

        private void ClearMapWalkPathOnly()
        {
            _mapWalkPath.Clear();
            _mapWalkPathIdx = 0;
            _mapWalkActive = false;
            _mapWalkStuckTimer = 0f;
        }

        private void ClearMapWalkAndMoveTarget()
        {
            ClearMapWalkPathOnly();
            _hasMoveTarget = false;
        }

        private void SyncMapWalkExternalOverrides()
        {
            if (!_mapWalkActive) return;
            if (_isRewindingDeath || (_heroUnit != null && _heroUnit.CurrentHp <= 0))
            {
                ClearMapWalkAndMoveTarget();
                return;
            }
            if (!_hasMoveTarget || (_moveTargetPos - _mapWalkActiveWaypointPos).sqrMagnitude > 1e-4f)
                ClearMapWalkPathOnly();
        }

        public void ReturnToMotherShipFromNoZero()
        {
            ClearMapWalkAndMoveTarget();
            PersistProgress();
            if (_session != null)
            {
                if (_progress != null && (_progress.Chapter04Completed || _progress.CrystalClaimed)
                    && (_session.Journey == null || (!_session.Journey.CosmicAct05Completed && !_session.Journey.Chapter05Completed)))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act5Id;
                _session.EnterMotherShipDeck(PlanetDiscover.Core.World.MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private void PersistProgress()
        {
            if (_session != null && _progress != null)
                _session.SaveNoZeroProgress(_progress.ToSaveString());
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
            Vector3 feet = _heroActor.position;
            Vector3 pivot = feet + Vector3.up * 1.75f;
            float floorMinY = feet.y + 0.42f;
            float emergencyFloor = Mathf.Min(OrbitDistanceMeters, CameraCollisionRules.EmergencyMinDistance);
            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                pivot, OrbitYawDegrees, OrbitPitchDegrees, OrbitDistanceMeters, 2.2f, emergencyFloor,
                _smartYawOffsetDeg, _camIgnore, out float smartYawOffset, out float smartPitch, out float smartDist,
                floorMinY: floorMinY);
            float dt = Time.unscaledDeltaTime;
            float targetLift = Mathf.Max(0f, smartPitch - OrbitPitchDegrees);
            _smartYawOffsetDeg = CameraCollisionRules.SmoothSmartYawOffset(_smartYawOffsetDeg, smartYawOffset, dt);
            _smartPitchLiftDeg = CameraCollisionRules.SmoothSmartPitchOffset(_smartPitchLiftDeg, targetLift, dt);
            float effYaw = OrbitYawDegrees + _smartYawOffsetDeg;
            float effPitch = Mathf.Clamp(OrbitPitchDegrees + _smartPitchLiftDeg, CameraOrbitRules.MinPitchDegrees, CameraCollisionRules.MaxSmartPitchDegrees);
            Vector3 effFullPos = CameraCollisionRules.ComputeCandidateCameraPosition(pivot, effYaw, effPitch, OrbitDistanceMeters, floorMinY);
            float liveBlocked = CameraCollisionRules.ResolveLineOfSightDistance(pivot, effFullPos, emergencyFloor, _camIgnore);
            float targetDist = Mathf.Min(smartDist, liveBlocked);
            _smartCamDist = float.IsNaN(_smartCamDist)
                ? targetDist
                : CameraCollisionRules.SmoothDistance(_smartCamDist, targetDist, dt);
            Vector3 delta = effFullPos - pivot;
            float fullLen = delta.magnitude;
            Vector3 camPos = fullLen > 0.05f ? pivot + (delta / fullLen) * Mathf.Min(_smartCamDist, fullLen) : effFullPos;
            if (camPos.y < floorMinY) camPos.y = floorMinY;
            MainCamera.transform.position = camPos;
            MainCamera.transform.LookAt(pivot);
            _smartOccluderFader.Update(MainCamera, feet, pivot, _camIgnore);
        }

        private void UpdateZoneBannerAndHud()
        {
            if (_heroActor == null) return;
            var z = NoZeroWorldData.ClassifyZone(_heroActor.position.x, _heroActor.position.z);
            if (z != CurrentZone)
            {
                CurrentZone = z;
                if (_zoneBannerText != null)
                    _zoneBannerText.text = $"NÓ-ZERO · {NoZeroWorldData.GetZoneDisplayName(z, IsEnglish).ToUpperInvariant()}";
            }
        }

        private void BuildOverlayHudAndModal()
        {
            var canvasGo = new GameObject("NoZero_HudCanvas");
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

            // Banner de Zona AAA no topo central
            var banner = new GameObject("ZoneBanner", typeof(RectTransform));
            banner.transform.SetParent(canvasGo.transform, false);
            var brt = banner.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -24f);
            brt.sizeDelta = new Vector2(560f, 38f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(0.84f, 0.78f, 1.00f), Vector2.zero, new Vector2(540f, 32f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = $"NÓ-ZERO · {NoZeroWorldData.GetZoneDisplayName(CurrentZone, IsEnglish).ToUpperInvariant()}";

            // Toast cósmico
            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.86f);
            trt.anchorMax = new Vector2(0.5f, 0.86f);
            trt.anchoredPosition = Vector2.zero;
            trt.sizeDelta = new Vector2(780f, 44f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(0.86f, 0.96f, 1.00f), Vector2.zero, new Vector2(740f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);

            // Modal Narrativo / Dilema Cósmico Ornamentado AAA
            _narrativeModalPanel = new GameObject("NoZero_NarrativeModal", typeof(RectTransform));
            _narrativeModalPanel.transform.SetParent(canvasGo.transform, false);
            var mrt = _narrativeModalPanel.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.5f, 0.5f);
            mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.sizeDelta = new Vector2(820f, 560f);
            CosmicOrnateGraphic.Create(_narrativeModalPanel.transform, "ModalFrame", CosmicOrnateStyle.Panel, 19f);

            var header = new GameObject("ModalHeader", typeof(RectTransform));
            header.transform.SetParent(_narrativeModalPanel.transform, false);
            var hrt = header.GetComponent<RectTransform>();
            hrt.anchoredPosition = new Vector2(0f, 232f);
            hrt.sizeDelta = new Vector2(770f, 54f);
            CosmicOrnateGraphic.Create(header.transform, "HeaderFrame", CosmicOrnateStyle.Header, 5f);
            _narrativeModalTitle = CreateUiText("Title", header.transform, _hudFont, 18, TextAnchor.MiddleCenter,
                new Color(0.84f, 0.78f, 1.00f), Vector2.zero, new Vector2(740f, 44f));
            _narrativeModalTitle.fontStyle = FontStyle.Bold;

            var bodyCard = new GameObject("BodyCard", typeof(RectTransform));
            bodyCard.transform.SetParent(_narrativeModalPanel.transform, false);
            var bcrd = bodyCard.GetComponent<RectTransform>();
            bcrd.anchoredPosition = new Vector2(0f, 70f);
            bcrd.sizeDelta = new Vector2(760f, 236f);
            CosmicOrnateGraphic.Create(bodyCard.transform, "BodyFrame", CosmicOrnateStyle.Card, 11f);
            _narrativeModalBody = CreateUiText("Body", bodyCard.transform, _hudFont, 14, TextAnchor.UpperLeft,
                new Color(0.92f, 0.96f, 1.00f), Vector2.zero, new Vector2(720f, 210f));

            var btnsGo = new GameObject("ButtonsRoot", typeof(RectTransform), typeof(VerticalLayoutGroup));
            btnsGo.transform.SetParent(_narrativeModalPanel.transform, false);
            var br = btnsGo.GetComponent<RectTransform>();
            br.anchoredPosition = new Vector2(0f, -155f);
            br.sizeDelta = new Vector2(760f, 196f);
            var vlg = btnsGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            _narrativeModalButtonsRoot = btnsGo.transform;

            _narrativeModalPanel.SetActive(false);
        }

        private PartyDialogueBoxPanel _unifiedDialogueModal;

        private PartyDialogueBoxPanel EnsureUnifiedDialogueModal()
        {
            if (_unifiedDialogueModal == null)
            {
                _unifiedDialogueModal = GetComponent<PartyDialogueBoxPanel>() ?? gameObject.AddComponent<PartyDialogueBoxPanel>();
                _unifiedDialogueModal.Build(transform);
            }
            return _unifiedDialogueModal;
        }

        private void OpenNarrativeModal(string title, string body, List<(string Label, Action OnClick)> buttons, string portraitKey = "")
        {
            var modal = EnsureUnifiedDialogueModal();
            if (modal == null) return;
            if (_narrativeModalPanel != null) _narrativeModalPanel.SetActive(false);
            _narrativeModalOpen = true;
            UIInputBlocker.SetModalOpen("nozero_modal", true);
            modal.ShowInteractiveDialogue(
                speaker: title,
                portraitKey: portraitKey ?? "",
                body: body,
                choices: buttons,
                onClose: () =>
                {
                    _narrativeModalOpen = false;
                    UIInputBlocker.SetModalOpen("nozero_modal", false);
                },
                closeLabel: Tr("Fechar [ESC]", "Close [ESC]"));
        }

        private void CloseNarrativeModal()
        {
            if (_unifiedDialogueModal != null && _unifiedDialogueModal.IsOpen) _unifiedDialogueModal.Close();
            if (_narrativeModalPanel != null) _narrativeModalPanel.SetActive(false);
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("nozero_modal", false);
        }

        private void AddModalButton(string label, Action onClick, bool isDanger, float seed)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(_narrativeModalButtonsRoot, false);
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.004f);
            go.GetComponent<LayoutElement>().preferredHeight = 40f;
            var ornate = CosmicOrnateGraphic.Create(go.transform, "Ornate", isDanger ? CosmicOrnateStyle.DangerButton : CosmicOrnateStyle.Button, seed);
            ornate.raycastTarget = false;
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateUiText("Label", go.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                isDanger ? new Color(1.00f, 0.86f, 0.86f) : Color.white, Vector2.zero, new Vector2(720f, 34f));
            txt.fontStyle = FontStyle.Bold;
            txt.raycastTarget = false;
            txt.text = label;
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
            if (_toastTimer <= 0f && _toastRootGo != null)
                _toastRootGo.SetActive(false);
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
            return t;
        }
    }
}
