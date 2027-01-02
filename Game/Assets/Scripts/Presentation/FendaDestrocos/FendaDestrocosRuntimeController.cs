using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.FendaDestrocos
{
    /// <summary>
    /// Controlador Runtime AAA da <b>7a Fase — Capitulo VII: Fenda dos Destrocos ("O Mercenario Que Esqueceu de Cobrar")</b>
    /// (<c>Scene_FendaDestrocos.unity</c>).
    /// </summary>
    public sealed partial class FendaDestrocosRuntimeController : MonoBehaviour
    {
        public static string ReturnSceneName = "PlanetDiscover";

        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 20f;
        public float OrbitDistanceMeters = 10.4f;

        public FendaDestrocosZoneId CurrentZone { get; private set; } = FendaDestrocosZoneId.Zone07a_CemiterioDeCascos;
        public Transform HeroTransform => _heroActor;
        public Transform KieranTransform => _kieranFollowActor;
        public FendaDestrocosProgress Progress => _progress;
        public FendaDestrocosBuiltWorld BuiltWorld => _world;
        public PlanetaryHabitatRuntimeDirector HabitatDirector => _habitatDirector;

        private GameSession _session;
        private CombatUnitState _heroUnit;
        private FendaDestrocosProgress _progress;
        private FendaDestrocosBuiltWorld _world;
        private PlanetaryHabitatRuntimeDirector _habitatDirector;
        private readonly FendaRealityAnchorEnigma _realityEnigma = new FendaRealityAnchorEnigma();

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
        private bool _hasMapWalkDestination;
        private bool _mapWalkOwnsMoveTarget;
        private Vector3 _mapWalkFinalDest;
        private Vector3 _lastSteeredMapWaypoint;
        private Vector3 _mapWalkStuckAnchor;
        private float _mapWalkStuckTimer;

        private Transform _kieranFollowActor;
        private HeroAnimationController _kieranAnimCtrl;
        private float _kieranFootOffsetY;
        private float _kieranSkillCooldown;
        private float _bossRevealTimer;

        private FendaDestrocosInteractableStation _nearestStation;
        private HabitatLoreShrineStation _nearestShrine;
        private WorldLootDrop3D _nearestLootDrop;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private Action<WorldLootDrop3D> _onPickLootDrop;
        private bool _narrativeModalOpen;
        private Text _zoneBannerText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;
        private float _riftHazardTick;
        private bool _isRewindingDeath;
        private bool _usedDropInBgm;

        private Canvas _hudCanvas;
        private Font _hudFont;
        private SaveSlotsModalPanel _saveSlotsModal;
        private PartyDialogueBoxPanel _unifiedDialogueModal;

        private bool IsEnglish => GameSettingsManager.CurrentLanguage == GameLanguage.EN;

        private bool IsUiBlockingMovement =>
            _narrativeModalOpen
            || _isRewindingDeath
            || IsGameplayUiBlockingWorld()
            || (_saveSlotsModal != null && _saveSlotsModal.IsOpen)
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
            MainCamera.farClipPlane = Mathf.Max(6400f, Mathf.Max(MainCamera.farClipPlane, EndlessHorizonVistaRules.MinFarClipMeters));
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            MainCamera.backgroundColor = new Color(0.04f, 0.08f, 0.16f, 1f);
        }

        private void Start() => InitializeRuntime();

        public void InitializeRuntime(GameSession injectedSession = null)
        {
            if (_world != null) return;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(7770);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;

            _progress = FendaDestrocosProgress.FromSaveString(_session.FendaDestrocosProgressSerialized);
            _session.CurrentSaveSceneName = FendaDestrocosIds.SceneName;
            _session.CurrentSaveLocationLabel = "Fenda dos Destrocos — Docas dos Rebocadores Civis";
            _session.NotifyWorldPlanetVisited(FendaDestrocosIds.SpacePlanetId);

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                _heroUnit = _session.PlayerSquad[0];
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
                if (_heroUnit.CurrentHp <= 0) _heroUnit.CurrentHp = _heroUnit.MaxHp;
            }

            var builder = new FendaDestrocosWorldBuilder();
            _world = builder.Build(transform);

            SpawnHeroAtStartOrSavedPose();
            SpawnAllFendaEnemies();
            ApplySavedWorldVisualState();

            _habitatDirector = gameObject.GetComponent<PlanetaryHabitatRuntimeDirector>()
                            ?? gameObject.AddComponent<PlanetaryHabitatRuntimeDirector>();
            _habitatDirector.Initialize(
                _session,
                FendaDestrocosIds.SpacePlanetId,
                FendaDestrocosWorldData.GetPlanetaryHabitats(),
                FendaDestrocosWorldData.GetLoreShrines(),
                heroPosProvider: () => _heroActor != null ? _heroActor.position : Vector3.zero,
                toastCallback: (msg, dur) => ShowToast(msg, dur),
                isEnglish: IsEnglish,
                shrinesParent: _world.LoreShrinesRoot != null ? _world.LoreShrinesRoot.transform : null,
                sampleGroundY: (x, z) => FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out _));

            InitializePlanetaryMonsters();

            BuildOverlayHudAndModal();
            EnsureUnifiedFendaHudAndSystems();

            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    FendaDestrocosIds.SpacePlanetId,
                    "Fenda dos Destrocos · Docas dos Rebocadores Civis",
                    FendaDestrocosIds.SceneName,
                    out _);
            }

            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "FendaDestrocos");

            if (!_progress.IntroSeen && Application.isPlaying)
            {
                _progress.IntroSeen = true;
                PersistProgress();
                ShowToast(IsEnglish
                    ? "Welcome to the Debris Rift (Ch. VII)! Speak with Kieran Ashvale [F] at the Tugboat Docks."
                    : "Bem-vindo a Fenda dos Destrocos (Cap. VII)! Fale com Kieran Ashvale [F] nas Docas dos Rebocadores.", 4.8f);
            }
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(
                _heroActor.position.x,
                _heroActor.position.z,
                _heroActor.eulerAngles.y,
                FendaDestrocosIds.SceneName);
            targetSession.CurrentSaveLocationLabel = $"Fenda dos Destrocos · {FendaDestrocosWorldData.GetZoneDisplayName(CurrentZone)}";
            if (_progress != null)
                targetSession.SaveFendaDestrocosProgress(_progress.ToSaveString());
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private void OnDisable()
        {
            ClearMapWalkTarget(clearMoveTarget: true);
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("fenda_destrocos_modal", false);
            HideLegacyTargetAndOverheadUi();
            HidePlanetaryOverlay();
        }

        private void OnDestroy()
        {
            ClearMapWalkTarget(clearMoveTarget: true);
            _smartOccluderFader.RestoreAll();
            DisposePlanetaryMonsters();
            _combatService?.Dispose();
            CleanupUnifiedFendaHudSubscriptions();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("fenda_destrocos_modal", false);
            if (_usedDropInBgm && GameAudioManager.Instance != null)
                GameAudioManager.Instance.SetAutoEnvironmentMode();
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
        }

        private void Update()
        {
            if (_world == null || _heroActor == null) return;
            SyncMapWalkState();
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            TickAmbientWorldVfx(dt);
            TickToast(dt);
            PollGlobalShortcutsInFenda();

            bool hideTargetUi = MenuOpenState.BigMapOpen || MenuOpenState.IsAnyFullMenuOpen;
            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput(dt);
                TickHeroLocomotionAndGroundClick(dt);
                TickKieranCompanionFollow(dt);
                TickCombatAndEnemies(dt);
                TickPlanetaryMonsters(dt, uiBlocked: hideTargetUi);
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
            float sx = FendaDestrocosWorldData.DefaultSpawnX;
            float sz = FendaDestrocosWorldData.DefaultSpawnZ;
            float syaw = 0f;

            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                bool matches = string.IsNullOrEmpty(_session.CurrentSaveSceneName)
                    || string.Equals(_session.CurrentSaveSceneName, FendaDestrocosIds.SceneName, StringComparison.OrdinalIgnoreCase);
                if (matches && (Mathf.Abs(_session.HeroWorldX) > 0.01f || Mathf.Abs(_session.HeroWorldZ) > 0.01f))
                {
                    float cy = FendaDestrocosWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool ok);
                    if (ok) { sx = _session.HeroWorldX; sz = _session.HeroWorldZ; syaw = _session.HeroYawDegrees; _floorY = cy; }
                }
            }

            _floorY = FendaDestrocosWorldData.SampleWalkableFloorY(sx, sz, out _);
            Vector3 spawnPos = new Vector3(sx, _floorY, sz);

            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                null, spawnPos, syaw, _session, null, combatStance: true, equipWeapon: true);

            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_FendaDestrocos";
                _heroActor.position = new Vector3(sx, _floorY + _heroRig.FootOffsetY, sz);
                _heroActor.rotation = Quaternion.Euler(0f, syaw, 0f);
                if (_heroUnit != null)
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, _heroUnit, _session?.Avatar);
            }
            else
            {
                var fb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_FendaDestrocos";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }

            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, "Scene_FendaDestrocos");
        }

        private void ApplySavedWorldVisualState()
        {
            if (_world == null || _progress == null) return;

            UpdateRealityBeaconColor(FendaDestrocosInteractKind.RealityBeaconAlpha, _progress.BeaconAlphaAnchored);
            UpdateRealityBeaconColor(FendaDestrocosInteractKind.RealityBeaconBeta, _progress.BeaconBetaAnchored);
            UpdateRealityBeaconColor(FendaDestrocosInteractKind.RealityBeaconGamma, _progress.BeaconGammaAnchored);

            if (_progress.CruiserAirlockOpened) SetCruiserAirlockVisualOpen(true);

            foreach (var cp in _world.Checkpoints)
                if (cp.Value != null) cp.Value.SetActivated(_progress.ActivatedCheckpoints.Contains(cp.Key), instant: true);

            foreach (var ch in _world.ChestRoots)
                if (ch.Value != null && _progress.OpenedChests.Contains(ch.Key)) ch.Value.SetActive(false);

            if (_world.EclipseMapConsoleRoot != null)
                _world.EclipseMapConsoleRoot.SetActive(_progress.CommanderBossDefeated && !_progress.EclipseMapClaimed);

            if (_progress.KieranRecruited) ActivateKieranCompanionInField();
        }

        private void UpdateRealityBeaconColor(FendaDestrocosInteractKind kind, bool anchored)
        {
            if (_world == null || !_world.RealityBeaconIndicators.TryGetValue(kind, out var mr) || mr == null || mr.sharedMaterial == null)
                return;
            Color col = anchored
                ? new Color(1.00f, 0.88f, 0.30f, 1f)
                : (kind == FendaDestrocosInteractKind.RealityBeaconBeta
                    ? new Color(0.68f, 0.28f, 1.00f, 1f)
                    : new Color(0.24f, 0.88f, 1.00f, 1f));
            if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", col);
            if (mr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                mr.sharedMaterial.EnableKeyword("_EMISSION");
                mr.sharedMaterial.SetColor("_EmissionColor", col * 2.8f);
            }
        }

        private void UpdatePlaneShifterRingColor()
        {
            var mr = _world?.PlaneShifterRingRenderer;
            if (mr == null || mr.sharedMaterial == null) return;
            Color col = _realityEnigma.ActivePlane == RiftRealityPlane.PlaneA_Hull
                ? new Color(0.24f, 0.88f, 1.00f, 1f)
                : new Color(0.72f, 0.28f, 1.00f, 1f);
            if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", col);
            if (mr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                mr.sharedMaterial.EnableKeyword("_EMISSION");
                mr.sharedMaterial.SetColor("_EmissionColor", col * 2.6f);
            }
        }

        private void SetCruiserAirlockVisualOpen(bool open)
        {
            if (_world?.CruiserAirlockShieldWall != null)
                _world.CruiserAirlockShieldWall.SetActive(!open);
            if (_world?.CruiserAirlockRoot != null && open)
                _world.CruiserAirlockRoot.transform.position = new Vector3(
                    FendaDestrocosWorldData.AirlockGateX,
                    16.0f,
                    FendaDestrocosWorldData.AirlockGateZ);
        }

        private void ActivateKieranCompanionInField()
        {
            if (_world?.KieranNpcRoot != null) _world.KieranNpcRoot.SetActive(false);
            if (_kieranFollowActor != null) return;
            var prefab = Resources.Load<GameObject>("Models/Characters/Legendaries/Legendary_07_KieranAshvale");
            if (prefab == null) return;

            Vector3 spawnFallback = new Vector3(FendaDestrocosWorldData.DefaultSpawnX + 2f, 0f, FendaDestrocosWorldData.DefaultSpawnZ - 2f);
            Vector3 desiredPos = _heroActor != null ? _heroActor.position + new Vector3(2.2f, 0f, -1.8f) : spawnFallback;
            float gy = FendaDestrocosWorldData.SampleWalkableFloorY(desiredPos.x, desiredPos.z, out bool ok);
            desiredPos.y = ok ? gy : _floorY;

            var go = Instantiate(prefab);
            go.name = "Companion_KieranAshvale";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);

            var loader = new FendaDestrocosAssetSlotLoader();
            loader.SanitizeAndFixMaterials(go, new FendaDestrocosAssetSlotSpec
            {
                SlotId = "Companion_KieranAshvale",
                Category = FendaDestrocosAssetCategory.Npc
            });

            // Normalize companion scale to heroic height (~1.88m) and ground feet cleanly
            const float targetHeight = 1.88f;
            float minLocalY = 0f;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    if (renderers[i] != null) b.Encapsulate(renderers[i].bounds);
                float h = Mathf.Max(0.1f, b.size.y);
                float s = Mathf.Clamp(targetHeight / h, 0.25f, 4.0f);
                go.transform.localScale = Vector3.one * s;
                minLocalY = b.min.y * s;
            }
            _kieranFootOffsetY = -minLocalY;
            go.transform.position = new Vector3(desiredPos.x, desiredPos.y + _kieranFootOffsetY, desiredPos.z);

            if (_heroActor != null)
            {
                Vector3 toHero = _heroActor.position - go.transform.position;
                toHero.y = 0f;
                if (toHero.sqrMagnitude > 0.01f)
                    go.transform.rotation = Quaternion.LookRotation(toHero.normalized, Vector3.up);
            }

            _kieranAnimCtrl = HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(
                go, HeroMotionState.IdleOrStop, 0.25f, combatStance: true, optionalProfileId: "party_kieran");

            var auraGo = new GameObject("KieranRiftAura");
            auraGo.transform.SetParent(go.transform, false);
            auraGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            var auraLight = auraGo.AddComponent<Light>();
            auraLight.type = LightType.Point;
            auraLight.color = new Color(0.32f, 0.86f, 1.00f, 1f);
            auraLight.intensity = 2.6f;
            auraLight.range = 12f;
            auraLight.shadows = LightShadows.None;

            _kieranFollowActor = go.transform;
        }

        private void TickAmbientWorldVfx(float dt)
        {
            if (_world == null) return;
            float t = Time.time;
            if (_bossRevealTimer > 0f)
                _bossRevealTimer = Mathf.Max(0f, _bossRevealTimer - dt);

            if (_habitatDirector?.CurrentHabitat != null && _world.KeyDirectionalLight != null)
            {
                var lt = _habitatDirector.CurrentHabitat.LightTintRgb;
                Color targetLight = new Color(lt.R, lt.G, lt.B, 1f);
                _world.KeyDirectionalLight.color = Color.Lerp(_world.KeyDirectionalLight.color, targetLight, 1f - Mathf.Exp(-1.6f * dt));
            }

            for (int i = 0; i < _world.FloatingDebris.Count; i++)
            {
                var d = _world.FloatingDebris[i];
                if (d.Body == null) continue;
                d.Body.position = new Vector3(d.BasePos.x, d.BasePos.y + Mathf.Sin(t * 0.7f + d.Phase) * d.BobAmp, d.BasePos.z);
                d.Body.Rotate(Vector3.up, d.RotSpeed * dt, Space.Self);
            }

            float pulse = 0.86f + 0.22f * Mathf.Sin(t * 2.1f);
            if (_world.PulsingRiftColors.Count > 0)
            {
                for (int i = 0; i < _world.PulsingRiftColors.Count; i++)
                {
                    var entry = _world.PulsingRiftColors[i];
                    if (entry.Mat != null && entry.Mat.HasProperty(entry.ColorPropId))
                        entry.Mat.SetColor(entry.ColorPropId, entry.BaseColor * pulse);
                }
            }
            else
            {
                for (int i = 0; i < _world.PulsingRiftMaterials.Count; i++)
                {
                    var mat = _world.PulsingRiftMaterials[i];
                    if (mat != null && mat.HasProperty("_EmissionColor"))
                    {
                        Color baseCol = mat.GetColor("_EmissionColor");
                        mat.SetColor("_EmissionColor", baseCol);
                    }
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
            else _orbitDragging = false;

            if (!KharDunHudMinimap.PointerCapturesScroll && !UIInputBlocker.IsWorldPointerBlocked)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - scroll * 0.012f, 5.5f, 20f);
            }
        }

        private bool IsFendaAirlockBlocked(Vector3 cur, float candX, float candZ)
        {
            bool airlockSealed = !_progress.CruiserAirlockOpened || HasAliveDilemmaWaveEnemies();
            if (!airlockSealed) return false;
            float curDistArena = Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ));
            float nextDistArena = Vector2.Distance(new Vector2(candX, candZ), new Vector2(FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ));
            return nextDistArena < FendaDestrocosWorldData.ArenaRadius + 24f && curDistArena >= FendaDestrocosWorldData.ArenaRadius + 22f;
        }

        private bool TryStepFendaCandidate(Vector3 cur, float candX, float candZ, out float nextY)
        {
            if (IsFendaAirlockBlocked(cur, candX, candZ)) { nextY = _floorY; return false; }
            bool isFlying = _session != null && _session.IsMounted && _session.ActiveMountMode == MountTravelMode.Flight;
            if (isFlying)
            {
                float maxBound = FendaDestrocosWorldData.HalfExtentMeters;
                if (Mathf.Abs(candX) > maxBound || Mathf.Abs(candZ) > maxBound) { nextY = _floorY; return false; }
                float sampledY = FendaDestrocosWorldData.SampleWalkableFloorY(candX, candZ, out bool okFly);
                nextY = okFly
                    ? (Mathf.Abs(sampledY - _floorY) <= 2.8f ? sampledY : Mathf.MoveTowards(_floorY, sampledY, 0.5f))
                    : _floorY;
                return true;
            }
            nextY = FendaDestrocosWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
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

        private void TickHeroLocomotionAndGroundClick(float dt)
        {
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !UIInputBlocker.IsWorldPointerBlocked)
                HandleWorldLeftClick(mouse.position.ReadValue());

            SyncMapWalkState();

            Vector3 wishDir = Vector3.zero;
            if (move.sqrMagnitude > 0.01f)
            {
                ClearMapWalkTarget(clearMoveTarget: true);
                wishDir = (Quaternion.Euler(0f, OrbitYawDegrees, 0f) * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMoveTarget)
            {
                if (_hasMapWalkDestination)
                {
                    if (MapDoubleClickWalkRules.HasArrivedXZ(
                            _heroActor.position.x,
                            _heroActor.position.z,
                            _mapWalkFinalDest.x,
                            _mapWalkFinalDest.z,
                            MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                    {
                        ClearMapWalkTarget(clearMoveTarget: true);
                    }
                    else
                    {
                        AdvanceMapWalkWaypoint(_heroActor.position);
                        Vector3 wp = CurrentMapWalkWaypoint();
                        _moveTargetPos = wp;
                        _mapWalkOwnsMoveTarget = true;
                        _lastSteeredMapWaypoint = wp;
                    }
                }
                if (_hasMoveTarget)
                {
                    Vector3 toTarget = _moveTargetPos - _heroActor.position;
                    toTarget.y = 0f;
                    float stopDist = _hasMapWalkDestination ? MapDoubleClickWalkRules.DefaultArrivalDistanceMeters : 0.9f;
                    if (toTarget.magnitude > stopDist) wishDir = toTarget.normalized;
                    else if (_hasMapWalkDestination) ClearMapWalkTarget(clearMoveTarget: true);
                    else _hasMoveTarget = false;
                }
            }

            float castMult = _combatService != null ? _combatService.CurrentCastMoveSpeedMultiplier : 1f;
            float habitatSpeedMult = _habitatDirector != null ? _habitatDirector.CurrentMoveSpeedMultiplier : 1f;
            bool isMounted = _session != null && _session.IsMounted;
            bool isFlying = isMounted && _session.ActiveMountMode == MountTravelMode.Flight;
            float mountSpeedOverride = (isMounted && _session.ActiveMountSpeedMetersPerSec > 0.01f)
                ? _session.ActiveMountSpeedMetersPerSec
                : 0f;
            float speed = mountSpeedOverride > 0.01f
                ? TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(
                    isCrouching: false,
                    isWalking: false,
                    isSprinting: sprint,
                    waterMult: 1f,
                    speedStatMult: 1f,
                    mountSpeedOverrideMetersPerSec: mountSpeedOverride)
                : HeroMoveSpeed * (sprint ? TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier : 1.0f) * castMult * habitatSpeedMult;
            Vector3 cur = _heroActor.position;
            FendaDestrocosWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
            if (!isFlying && !curOk)
            {
                _heroIgnoreScratch[0] = _heroActor;
                if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                        cur,
                        (Vector3 p, out float gy) =>
                        {
                            if (IsFendaAirlockBlocked(cur, p.x, p.z)) { gy = _floorY; return false; }
                            gy = FendaDestrocosWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                            return ok && !CharacterCollisionSweep.IsBlockedAt(p, gy, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight, 0.75f, _heroIgnoreScratch);
                        },
                        out Vector3 snapped, out float snappedY, 16f))
                {
                    cur.x = snapped.x; cur.z = snapped.z; _floorY = snappedY;
                }
            }
            if (wishDir.sqrMagnitude > 0.001f)
            {
                float stepLen = speed * dt;
                Vector3 desired = cur + wishDir * stepLen;
                Vector3 next = isFlying
                    ? desired
                    : SlideBodyStep(_heroActor, cur, desired, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius);
                float dx = next.x - cur.x;
                float dz = next.z - cur.z;
                if (TryStepFendaCandidate(cur, cur.x + dx, cur.z + dz, out float nextY))
                { cur.x += dx; cur.z += dz; _floorY = nextY; }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepFendaCandidate(cur, cur.x + dx, cur.z, out float yX))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepFendaCandidate(cur, cur.x, cur.z + dz, out float yZ))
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
                        if (TryStepFendaCandidate(cur, rx, rz, out float ry))
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
                    }
                }

                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(wishDir, Vector3.up), 1f - Mathf.Exp(-12f * dt));
                if (GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow && !_orbitDragging && Mathf.Abs(move.x) > 0.15f)
                    OrbitYawDegrees = Mathf.LerpAngle(OrbitYawDegrees, _heroActor.eulerAngles.y, 1f - Mathf.Exp(-2.4f * dt));
            }

            bool lowGrav = _habitatDirector?.CurrentHabitat != null
                        && _habitatDirector.CurrentHabitat.EnvironmentEffect == HabitatEnvironmentEffect.ZeroGLowGravity;
            if (!isMounted && _grounded && !keysBlocked && DesktopInputRouter.WasJumpPressed())
            {
                _jumpVelY = lowGrav ? 7.6f : 6.8f; _grounded = false;
            }
            if (!_grounded)
            {
                _jumpVelY -= (lowGrav ? 13.8f : 19.5f) * dt;
                cur.y += _jumpVelY * dt;
                float targetY = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
                if (cur.y <= targetY) { cur.y = targetY; _jumpVelY = 0f; _grounded = true; }
            }
            else cur.y = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);

            _heroActor.position = cur;

            if (_hasMapWalkDestination && wishDir.sqrMagnitude > 0.001f && castMult > 0.05f)
            {
                float sdx = cur.x - _mapWalkStuckAnchor.x;
                float sdz = cur.z - _mapWalkStuckAnchor.z;
                if (sdx * sdx + sdz * sdz >= 0.04f)
                {
                    _mapWalkStuckAnchor = cur;
                    _mapWalkStuckTimer = 0f;
                }
                else
                {
                    _mapWalkStuckTimer += dt;
                    if (_mapWalkStuckTimer >= 1.2f)
                        ClearMapWalkTarget(clearMoveTarget: true);
                }
            }
            else if (_hasMapWalkDestination)
            {
                _mapWalkStuckAnchor = cur;
                _mapWalkStuckTimer = 0f;
            }

            var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
            if (!isMounted && animCtrl != null)
                animCtrl.SetExplorationLocomotion(wishDir.sqrMagnitude > 0.01f ? (sprint ? 1.0f : 0.65f) : 0f, sprint, _floorY, dt);

            _riftHazardTick -= dt;
            if (_riftHazardTick <= 0f)
            {
                bool inAnomaly = FendaDestrocosWorldData.IsSurfaceRiftAnomaly(cur.x, cur.z);
                if (!isFlying && inAnomaly && _floorY < 4.5f && cur.y <= _floorY + 0.65f)
                {
                    _riftHazardTick = 1.25f;
                    ApplyDamageToHero(Mathf.Max(26, _heroUnit != null ? _heroUnit.MaxHp / 22 : 45), "DISTORCAO DE VACUO", DamagePopupKind.Dark);
                }
            }
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            if (_world == null || _heroActor == null || _isRewindingDeath) return false;
            if (_heroUnit != null && _heroUnit.CurrentHp <= 0) return false;

            WalkGridNavGraph nav = _minimapSource != null ? _minimapSource.Nav : null;
            if (nav == null) return false;

            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav,
                    worldX,
                    worldZ,
                    MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                    out float resolvedX,
                    out float resolvedZ))
                return false;

            float destY = FendaDestrocosWorldData.SampleWalkableFloorY(resolvedX, resolvedZ, out bool destOk);
            if (!destOk) destY = _floorY;

            Vector3 heroPos = _heroActor.position;
            _mapWalkPath.Clear();
            bool hasPath = nav.FindPathWorld(
                heroPos.x,
                heroPos.z,
                resolvedX,
                resolvedZ,
                _mapWalkPath,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells);

            if (!hasPath || _mapWalkPath.Count == 0)
            {
                _mapWalkPath.Clear();
                nav.WorldToCell(resolvedX, resolvedZ, out int gx, out int gy);
                _mapWalkPath.Add(new NavPoint(resolvedX, destY, resolvedZ, gx, gy));
                _mapWalkPathIndex = 0;
            }
            else
            {
                _mapWalkPathIndex = _mapWalkPath.Count > 1 ? 1 : 0;
            }

            _mapWalkFinalDest = new Vector3(resolvedX, destY, resolvedZ);
            _hasMapWalkDestination = true;
            _mapWalkStuckAnchor = heroPos;
            _mapWalkStuckTimer = 0f;

            _combatService?.CancelJackpotChase();

            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    heroPos.x,
                    heroPos.z,
                    _mapWalkFinalDest.x,
                    _mapWalkFinalDest.z,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkTarget(clearMoveTarget: true);
                return true;
            }

            AdvanceMapWalkWaypoint(heroPos);
            if (_hasMapWalkDestination)
            {
                Vector3 wp = CurrentMapWalkWaypoint();
                _moveTargetPos = wp;
                _hasMoveTarget = true;
                _mapWalkOwnsMoveTarget = true;
                _lastSteeredMapWaypoint = wp;
            }
            return true;
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            SyncMapWalkState();
            if (!_hasMapWalkDestination || !_hasMoveTarget || _world == null || _heroActor == null || _isRewindingDeath
                || (_heroUnit != null && _heroUnit.CurrentHp <= 0))
            {
                if (_hasMapWalkDestination)
                    ClearMapWalkTarget(clearMoveTarget: _mapWalkOwnsMoveTarget && (_isRewindingDeath || (_heroUnit != null && _heroUnit.CurrentHp <= 0)));
                worldX = 0f;
                worldZ = 0f;
                return false;
            }
            worldX = _mapWalkFinalDest.x;
            worldZ = _mapWalkFinalDest.z;
            return true;
        }

        private void SyncMapWalkState()
        {
            if (!_hasMapWalkDestination) return;
            if (_world == null || _heroActor == null || _isRewindingDeath || (_heroUnit != null && _heroUnit.CurrentHp <= 0))
            {
                ClearMapWalkTarget(clearMoveTarget: true);
                return;
            }
            if (!_hasMoveTarget)
            {
                ClearMapWalkTarget(clearMoveTarget: false);
                return;
            }
            if (_mapWalkOwnsMoveTarget && (_moveTargetPos - _lastSteeredMapWaypoint).sqrMagnitude > 0.0001f)
                ClearMapWalkTarget(clearMoveTarget: false);
        }

        private void ClearMapWalkTarget(bool clearMoveTarget)
        {
            _mapWalkPath.Clear();
            _mapWalkPathIndex = 0;
            _hasMapWalkDestination = false;
            _mapWalkStuckTimer = 0f;
            if (clearMoveTarget) _hasMoveTarget = false;
            _mapWalkOwnsMoveTarget = false;
        }

        private Vector3 CurrentMapWalkWaypoint()
        {
            if (_mapWalkPathIndex >= _mapWalkPath.Count - 1)
                return _mapWalkFinalDest;
            NavPoint pt = _mapWalkPath[_mapWalkPathIndex];
            return new Vector3(pt.X, pt.Y, pt.Z);
        }

        private void AdvanceMapWalkWaypoint(Vector3 heroPos)
        {
            const float intermediateReachMeters = 1.25f;
            const float intermediateReachSq = intermediateReachMeters * intermediateReachMeters;
            while (_mapWalkPathIndex < _mapWalkPath.Count - 1)
            {
                NavPoint pt = _mapWalkPath[_mapWalkPathIndex];
                float dx = pt.X - heroPos.x;
                float dz = pt.Z - heroPos.z;
                if (dx * dx + dz * dz <= intermediateReachSq)
                    _mapWalkPathIndex++;
                else
                    break;
            }
        }

        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _bodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(24);

        private Vector3 SlideBodyStep(Transform mover, Vector3 from, Vector3 desired, float moverRadius)
        {
            _bodyScratch.Clear();
            if (_kieranFollowActor != null && _kieranFollowActor != mover && _kieranFollowActor.gameObject.activeInHierarchy)
                _bodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_kieranFollowActor.position.x, _kieranFollowActor.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius, true, 1.0f));
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                if ((ep.x - from.x) * (ep.x - from.x) + (ep.z - from.z) * (ep.z - from.z) > 144f) continue;
                float r = e.Spec.IsFinalBoss ? 1.45f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f);
                _bodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(ep.x, ep.z, r, false, 0f));
            }
            CollectPlanetarySolidBodies(from, 144f, _bodyScratch);
            if (_bodyScratch.Count == 0) return desired;
            return WorldCharacterBodyConflictResolver.SlideStepAroundBodies(from, desired, moverRadius, _bodyScratch, out _);
        }

        private void TickKieranCompanionFollow(float dt)
        {
            if (_kieranFollowActor == null || _heroActor == null) return;
            Vector3 desired = _heroActor.position - _heroActor.forward * 2.5f + _heroActor.right * 1.9f;
            float gy = FendaDestrocosWorldData.SampleWalkableFloorY(desired.x, desired.z, out bool ok);
            desired.y = ok ? gy : _floorY;

            Vector3 delta = desired - _kieranFollowActor.position;
            delta.y = 0f;
            float moveNorm = 0f;
            if (delta.magnitude > 1.35f)
            {
                moveNorm = Mathf.Clamp01(delta.magnitude / 4.0f);
                Vector3 next = _kieranFollowActor.position + delta.normalized * Mathf.Min(delta.magnitude, HeroMoveSpeed * 1.18f * dt);
                float fy = FendaDestrocosWorldData.SampleWalkableFloorY(next.x, next.z, out bool okStep);
                if (okStep) _kieranFollowActor.position = new Vector3(next.x, fy + _kieranFootOffsetY, next.z);
                _kieranFollowActor.rotation = Quaternion.Slerp(_kieranFollowActor.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), 10f * dt);
            }
            if (_kieranAnimCtrl != null)
            {
                float groundY = _kieranFollowActor.position.y - _kieranFootOffsetY;
                _kieranAnimCtrl.SetExplorationLocomotion(moveNorm > 0.05f ? Mathf.Max(0.45f, moveNorm) : 0f, moveNorm > 0.85f, groundY, dt);
            }

            _kieranSkillCooldown -= dt;
            if (_kieranSkillCooldown <= 0f)
            {
                int dmg = Mathf.Max(110, (_heroUnit != null ? _heroUnit.EffectiveAtk : 260) * 6 / 10);
                if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && Vector3.Distance(_kieranFollowActor.position, _selectedEnemy.Root.position) <= 22f)
                {
                    _kieranSkillCooldown = CombatTuning.PlayerAdjustedSeconds(2.6f);
                    DealDamageToEnemy(_selectedEnemy, dmg, isCrit: false, "KIERAN · CORTE DIMENSIONAL", ElementType.Dark);
                }
                else if (TryFireCompanionAtPlanetaryTarget(_kieranFollowActor, 22f, dmg, "KIERAN · CORTE DIMENSIONAL"))
                {
                    _kieranSkillCooldown = CombatTuning.PlayerAdjustedSeconds(2.6f);
                }
            }
        }

        private void TickInteractionProximityAndPrompt(float dt)
        {
            _nearestStation = null;
            _nearestShrine = null;
            _nearestLootDrop = null;

            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null && _heroActor != null)
                _nearestLootDrop = lootMgr.FindNearestCollectible(_heroActor.position, 4.2f);

            float bestDist = float.MaxValue;
            if (_nearestLootDrop == null && _world != null && _heroActor != null)
            {
                for (int i = 0; i < _world.Interactables.Count; i++)
                {
                    var st = _world.Interactables[i];
                    if (st == null || !st.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(_heroActor.position, st.transform.position);
                    if (d <= st.SearchRadiusMeters && d < bestDist) { bestDist = d; _nearestStation = st; }
                }
            }

            if (_nearestLootDrop == null && _nearestStation == null && _habitatDirector != null && _heroActor != null)
                _nearestShrine = _habitatDirector.FindNearestShrine(_heroActor.position, 4.8f);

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
                string label = IsEnglish ? _nearestStation.DisplayNameEn : _nearestStation.DisplayNamePt;
                string txt = WorldInteractPromptView.CurrentInteractText(label, socketIsName: false);
                _worldPrompt.Tick(MainCamera, _nearestStation.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset, txt, true, dt);
            }
            else if (_nearestShrine != null)
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                string label = _nearestShrine.GetTitle(IsEnglish);
                string txt = WorldInteractPromptView.CurrentInteractText(IsEnglish ? $"Inspect: {label}" : $"Ler Marco: {label}", socketIsName: false);
                _worldPrompt.Tick(MainCamera, _nearestShrine.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset, txt, true, dt);
            }
            else
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                _worldPrompt.Hide(dt);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame) ExecuteCurrentInteract();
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
                _habitatDirector.TryReadShrine(_nearestShrine, out _);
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

        private void HandleStationInteraction(FendaDestrocosInteractableStation st)
        {
            if (st == null) return;
            switch (st.InteractKind)
            {
                case FendaDestrocosInteractKind.Checkpoint:
                    ActivateCheckpoint(st.InteractRefId, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt, openSaveSlotsModal: true);
                    break;
                case FendaDestrocosInteractKind.KieranCompanion:
                    OpenKieranRecruitmentModal();
                    break;
                case FendaDestrocosInteractKind.VexDilemma:
                    OpenVexDilemmaModal();
                    break;
                case FendaDestrocosInteractKind.PlaneRiftShifter:
                    _realityEnigma.TogglePlane();
                    UpdatePlaneShifterRingColor();
                    ShowToast(_realityEnigma.ActivePlane == RiftRealityPlane.PlaneA_Hull
                        ? "✦ Plano ativo: PLANO A (Cascos Fisicos). Ancore Alfa e Gama!"
                        : "✦ Plano ativo: PLANO B (Eco Dimensional). Ancore o Farol Beta!", 3.8f);
                    break;
                case FendaDestrocosInteractKind.RealityBeaconAlpha:
                    HandleRealityBeacon(0);
                    break;
                case FendaDestrocosInteractKind.RealityBeaconBeta:
                    HandleRealityBeacon(1);
                    break;
                case FendaDestrocosInteractKind.RealityBeaconGamma:
                    HandleRealityBeacon(2);
                    break;
                case FendaDestrocosInteractKind.CruiserAirlockGate:
                    HandleCruiserAirlockInteraction();
                    break;
                case FendaDestrocosInteractKind.RepairRelayFountain:
                    HealSquadAtRepairRelay();
                    break;
                case FendaDestrocosInteractKind.TreasureChest:
                case FendaDestrocosInteractKind.SuperChest:
                    OpenFendaTreasureChest(st.InteractRefId, st.InteractKind == FendaDestrocosInteractKind.SuperChest, st.DisplayNamePt, st.DisplayNameEn);
                    break;
                case FendaDestrocosInteractKind.EclipseMapConsole:
                    ClaimEclipseMapRelic();
                    break;
                case FendaDestrocosInteractKind.MothershipExtractionPad:
                    ReturnToMotherShipFromFendaDestrocos();
                    break;
            }
        }

        private void OpenKieranRecruitmentModal()
        {
            bool en = IsEnglish;
            var buttons = new List<(string, Action)>();
            if (!_progress.KieranRecruited)
            {
                buttons.Add((LocalizationCatalog.T(
                    "✦ Recrutar Kieran Ashvale (Mercenario Dimensional)",
                    "✦ Recruit Kieran Ashvale (Dimensional Mercenary)"), () =>
                {
                    _progress.KieranRecruited = true;
                    _session?.EnsureKieranAshvaleInPlayerSquad();
                    ActivateKieranCompanionInField();
                    PersistProgress();
                    CloseNarrativeModal();
                    ShowToast(LocalizationCatalog.T(
                        "✦ Kieran Ashvale juntou-se ao Esquadrao com a Ancora Dimensional de Fenda!",
                        "✦ Kieran Ashvale joined your squad with his Dimensional Anchor!"), 4.4f);
                }));
            }
            else
            {
                buttons.Add((LocalizationCatalog.T(
                    "Fechar e Ancorar os 3 Farois",
                    "Shift Plane with Kieran"), CloseNarrativeModal));
            }
            OpenNarrativeModal(
                FendaDestrocosDialogueCatalog.GetKieranIntroTitle(en),
                FendaDestrocosDialogueCatalog.GetKieranIntroBody(en),
                buttons,
                portraitKey: "kieran_ashvale");
        }

        private void HandleRealityBeacon(int beaconIdx)
        {
            bool ok = _realityEnigma.TryAnchorBeacon(beaconIdx, out string feedback);
            _realityEnigma.ApplyToProgress(_progress);
            UpdateRealityBeaconColor(FendaDestrocosInteractKind.RealityBeaconAlpha, _progress.BeaconAlphaAnchored);
            UpdateRealityBeaconColor(FendaDestrocosInteractKind.RealityBeaconBeta, _progress.BeaconBetaAnchored);
            UpdateRealityBeaconColor(FendaDestrocosInteractKind.RealityBeaconGamma, _progress.BeaconGammaAnchored);

            if (_progress.RealityAnchorsSolved)
                _session?.MarkPhaseEnigmaSolved("fenda_reality_anchors_enigma");

            PersistProgress();
            ShowToast(ok ? "✦ " + feedback : feedback, 4.4f);
        }

        private void OpenVexDilemmaModal()
        {
            bool en = IsEnglish;
            _progress.MetVex = true;
            var buttons = new List<(string, Action)>();

            if (_progress.DilemmaChoice == FendaDestrocosDilemmaChoice.None)
            {
                if (_progress.CanChooseThirdWay)
                {
                    buttons.Add((LocalizationCatalog.T(
                        "✦ [TERCEIRA VIA · DESPERTO] Ancoras de Fase (1.6x · 5 Elites · Salva Vex +145 Po)",
                        "✦ [THIRD WAY · AWAKENED] Phase Anchors (1.6x · 5 Elites · Saves Vex +145 Dust)"),
                        () => ResolveVexDilemma(FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors)));
                }
                buttons.Add((LocalizationCatalog.T(
                    "[COMPAIXAO] Provacao da Mao Estendida (Horda 2.8x · 9 Inimigos · Chefe 1.75x HP · +175 Po)",
                    "[COMPASSION] Extended Hand Trial (2.8x Brutal Horde · 9 Enemies · Boss 1.75x HP · +175 Dust)"),
                    () => ResolveVexDilemma(FendaDestrocosDilemmaChoice.CompassionExtendedHand)));
                buttons.Add((LocalizationCatalog.T(
                    "[ATALHO] Atalho Pragmatico (1.0x · 3 Inimigos · +550 SOB · Vex -> Memorial)",
                    "[SHORTCUT] Pragmatic Shortcut (1.0x · 3 Enemies · +550 SOB · Vex -> Memorial)"),
                    () => ResolveVexDilemma(FendaDestrocosDilemmaChoice.ShortcutPragmatic)));
            }
            else
            {
                buttons.Add((LocalizationCatalog.T(
                    "Reparar Esquadrao na Estacao do Rebocador",
                    "Repair Squad at Tugboat Relay"), () =>
                {
                    CloseNarrativeModal();
                    HealSquadAtRepairRelay();
                }));
            }

            OpenNarrativeModal(
                FendaDestrocosDialogueCatalog.GetVexDilemmaTitle(en),
                FendaDestrocosDialogueCatalog.GetVexDilemmaBody(_progress, en),
                buttons,
                portraitKey: "kieran_ashvale");
        }

        private void ResolveVexDilemma(FendaDestrocosDilemmaChoice choice)
        {
            if (_progress == null || choice == FendaDestrocosDilemmaChoice.None) return;
            if (_progress.DilemmaChoice != FendaDestrocosDilemmaChoice.None)
            {
                CloseNarrativeModal();
                return;
            }
            if (choice == FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors && !_progress.CanChooseThirdWay)
            {
                ShowToast(LocalizationCatalog.T(
                    "Ancore os 3 Farois de Realidade antes de escolher a Terceira Via!",
                    "Anchor all 3 Reality Beacons before choosing the Third Way!"), 4.0f);
                return;
            }

            _progress.DilemmaChoice = choice;
            bool rewardGranted = _session != null && _session.TryMarkDilemmaRewardPaid(7);
            ChapterConsequenceStance stance;
            if (choice == FendaDestrocosDilemmaChoice.ShortcutPragmatic)
            {
                stance = ChapterConsequenceStance.ShortcutAtCost;
                if (rewardGranted && _session.Inventory != null) _session.Inventory.Gold += 550;
            }
            else if (choice == FendaDestrocosDilemmaChoice.CompassionExtendedHand)
            {
                stance = ChapterConsequenceStance.CompassionBrutalHorde;
                if (rewardGranted) _session.CrystalDust += 175;
            }
            else
            {
                stance = ChapterConsequenceStance.AwakenedThirdWay;
                if (rewardGranted) _session.CrystalDust += 145;
            }

            if (_session?.MainStory != null)
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(_session.MainStory, 7, stance);

            SpawnDilemmaWaveForChoice(choice);
            PersistProgress();
            CloseNarrativeModal();

            string msg = choice == FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors
                ? LocalizationCatalog.T(
                    "✦ [DESPERTO] TERCEIRA VIA ATIVADA! 5 Guardioes Elite surgem — derrote-os para liberar a Eclusa!",
                    "✦ [AWAKENED] THIRD WAY ACTIVATED! 5 Elite Guardians appear — defeat them to unlock the Airlock!")
                : choice == FendaDestrocosDilemmaChoice.CompassionExtendedHand
                    ? LocalizationCatalog.T(
                        "PROVACAO DA MAO ESTENDIDA (2.8x)! Horda de 9 invasores + Chefe em Furia (1.75x HP)! Saida travada ate vencer!",
                        "EXTENDED HAND TRIAL (2.8x)! Horde of 9 raiders + Enraged Boss (1.75x HP)! Exit locked until cleared!")
                    : LocalizationCatalog.T(
                        rewardGranted
                            ? "ATALHO PRAGMATICO (+550 SOB). Piloto-Batedora Vex registrada no Memorial. 3 batedores atacam!"
                            : "ATALHO PRAGMATICO (recompensa ja resgatada). Piloto-Batedora Vex registrada no Memorial. 3 batedores atacam!",
                        rewardGranted
                            ? "PRAGMATIC SHORTCUT (+550 SOB). Scout Pilot Vex recorded on the Memorial. 3 scouts attack!"
                            : "PRAGMATIC SHORTCUT (reward already claimed). Scout Pilot Vex recorded on the Memorial. 3 scouts attack!");
            ShowToast(msg, 5.2f);
        }

        private void HandleCruiserAirlockInteraction()
        {
            if (HasAliveDilemmaWaveEnemies())
            {
                ShowToast($"Eclusa travada! Derrote a onda do dilema primeiro ({CountAliveDilemmaWaveEnemies()} restantes).", 3.8f);
                return;
            }
            if (_progress.CruiserAirlockOpened)
            {
                ShowToast(IsEnglish ? "Dark Cruiser Airlock is already open." : "A Eclusa do Cruzador Sombrio ja esta aberta.", 2.4f);
                return;
            }
            if (!_progress.CanOpenCruiserAirlock)
            {
                ShowToast(IsEnglish
                    ? $"Airlock sealed! Anchor all 3 Jump Beacons ({_progress.AnchoredBeaconsCount}/3) or decide Vex's dilemma (07b West)."
                    : $"Eclusa selada! Ancore os 3 Farois ({_progress.AnchoredBeaconsCount}/3 em 07c) ou decida o dilema de Vex (07b Oeste).", 4.4f);
                return;
            }

            _progress.CruiserAirlockOpened = true;
            SetCruiserAirlockVisualOpen(true);
            if (Application.isPlaying) _bossRevealTimer = 2.4f;
            PersistProgress();
            ShowToast("✦ ECLUSA DO CRUZADOR ABERTA! Enfrente o Comandante do Cruzador Sombrio (Lv. 82)!", 4.6f);
        }

        private void HealSquadAtRepairRelay()
        {
            if (_session?.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u == null) continue;
                    u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp;
                }
            }
            if (_heroActor != null)
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, _heroUnit != null ? _heroUnit.MaxHp : 1200, DamagePopupKind.Heal);
            _unifiedCompactHud?.Refresh(_session);
            ShowToast("✦ Estacao de Reparo: 100% de HP/MP restaurados!", 3.0f);
        }

        private void DropOverflowItemsOnGround(IList<RolledDropResult> drops, Vector3 worldPos)
        {
            if (drops == null || drops.Count == 0) return;
            var lootMgr = WorldLootDropManager.EnsureForScene(gameObject.scene);
            lootMgr?.SpawnMonsterLootDrops(
                worldPos,
                0,
                drops,
                groundYSampler: (pt, defY) =>
                {
                    float gy = FendaDestrocosWorldData.SampleWalkableFloorY(pt.x, pt.z, out bool ok);
                    return ok ? gy : defY;
                },
                walkableCheck: pt =>
                {
                    FendaDestrocosWorldData.SampleWalkableFloorY(pt.x, pt.z, out bool ok);
                    return ok;
                });
        }

        private void OpenFendaTreasureChest(string chestId, bool isSuper, string slotDisplayNamePt = null, string slotDisplayNameEn = null)
        {
            if (string.IsNullOrEmpty(chestId) || _progress.OpenedChests.Contains(chestId)) return;
            _progress.OpenedChests.Add(chestId);
            if (_world != null && _world.ChestRoots.TryGetValue(chestId, out var go) && go != null) go.SetActive(false);

            string rawName = IsEnglish && !string.IsNullOrWhiteSpace(slotDisplayNameEn)
                ? slotDisplayNameEn
                : slotDisplayNamePt;
            string chestDisplayName = StripOpenVerb(rawName);
            if (string.IsNullOrWhiteSpace(chestDisplayName))
                chestDisplayName = isSuper ? "Super Baú do Cofre do Cruzador" : "Baú dos Cascos Partidos";

            var chestKind = isSuper ? TreasureChestKind.Super : TreasureChestKind.Common;
            var rng = new System.Random(chestId.GetHashCode() ^ System.Environment.TickCount);
            var res = TreasureChestCatalog.RollChestContents(
                chestId, FendaDestrocosIds.SpacePlanetId, rng,
                planetDangerLevel: 6,
                chestKind: chestKind,
                displayName: chestDisplayName);
            _session?.TreasureChests?.MarkOpened(chestId, res != null && res.IsJackpot, chestKind);

            int gold = res != null ? res.GoldEarned : (isSuper ? 1200 : 540);
            int dust = res != null ? res.CrystalDustEarned : 0;
            var itemSummaries = new List<string>();
            List<RolledDropResult> overflowDrops = null;
            Vector3 dropPos = _heroActor != null
                ? _heroActor.position
                : new Vector3(FendaDestrocosWorldData.DefaultSpawnX, _floorY, FendaDestrocosWorldData.DefaultSpawnZ);
            if (_session?.Inventory != null)
            {
                _session.Inventory.Gold += gold;
                _session.CrystalDust += dust;
                if (res?.DroppedItems != null)
                {
                    for (int i = 0; i < res.DroppedItems.Count; i++)
                    {
                        var d = res.DroppedItems[i];
                        if (d == null || string.IsNullOrEmpty(d.ItemId)) continue;
                        int qty = Math.Max(1, d.Quantity);
                        if (!_session.Inventory.TryAddItemWithReason(d.ItemId, qty, out var rejectReason))
                        {
                            if (rejectReason == InventoryRejectReason.InvalidItem) continue;
                            if (overflowDrops == null) overflowDrops = new List<RolledDropResult>();
                            overflowDrops.Add(new RolledDropResult
                            {
                                ItemId = d.ItemId,
                                Quantity = qty,
                                RarityTier = d.RarityTier
                            });
                        }
                        string nm = ItemCatalog.Get(d.ItemId)?.Name ?? d.ItemId;
                        itemSummaries.Add(qty > 1 ? $"{qty}x {nm}" : nm);
                    }
                }
            }
            int droppedOverflowCount = overflowDrops != null ? overflowDrops.Count : 0;
            if (droppedOverflowCount > 0)
                DropOverflowItemsOnGround(overflowDrops, dropPos);
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);

            var rewardParts = new List<string> { $"+{gold} SOB" };
            if (dust > 0)
                rewardParts.Add(LocalizationCatalog.T($"+{dust} Pó de Estrela", $"+{dust} Star Dust"));
            string itemsText = itemSummaries.Count > 0
                ? string.Join(", ", itemSummaries)
                : LocalizationCatalog.T("Relíquias da Fenda", "Rift Relics");
            rewardParts.Add(itemsText);
            string summary = string.Join(" · ", rewardParts);

            string chestLabelPt = isSuper ? "SUPER BAÚ" : "BAÚ";
            string chestLabelEn = isSuper ? "SUPER CHEST" : "CHEST";
            string msg = droppedOverflowCount > 1
                ? LocalizationCatalog.T(
                    $"{chestLabelPt} ABERTO: {summary} (inventário cheio — {droppedOverflowCount} itens caíram no chão!)",
                    $"{chestLabelEn} OPENED: {summary} (inventory full — {droppedOverflowCount} items dropped on ground!)")
                : droppedOverflowCount == 1
                    ? LocalizationCatalog.T(
                        $"{chestLabelPt} ABERTO: {summary} (inventário cheio — item caiu no chão!)",
                        $"{chestLabelEn} OPENED: {summary} (inventory full — item dropped on ground!)")
                    : LocalizationCatalog.T(
                        $"{chestLabelPt} ABERTO: {summary}!",
                        $"{chestLabelEn} OPENED: {summary}!");
            ShowToast(msg, droppedOverflowCount > 0 ? 5.0f : 4.2f);
        }

        private static string StripOpenVerb(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string s = raw.Trim();
            if (s.StartsWith("Abrir ", StringComparison.OrdinalIgnoreCase))
                return s.Substring(6).Trim();
            if (s.StartsWith("Open ", StringComparison.OrdinalIgnoreCase))
                return s.Substring(5).Trim();
            return s;
        }

        private void ClaimEclipseMapRelic()
        {
            if (!_progress.CommanderBossDefeated)
            {
                ShowToast(LocalizationCatalog.T(
                    "Derrote o Comandante do Cruzador Sombrio primeiro!",
                    "Defeat the Dark Cruiser Commander first!"), 3.0f);
                return;
            }
            if (HasAliveDilemmaWaveEnemies())
            {
                int left = CountAliveDilemmaWaveEnemies();
                ShowToast(LocalizationCatalog.T(
                    $"Horda do dilema ainda ativa! Derrote os {left} inimigos restantes primeiro.",
                    $"Dilemma horde still active! Defeat the remaining {left} enemies first."), 3.6f);
                return;
            }
            if (_progress.EclipseMapClaimed) return;

            _progress.EclipseMapClaimed = true;
            _progress.Chapter07Completed = true;
            if (_world?.EclipseMapConsoleRoot != null) _world.EclipseMapConsoleRoot.SetActive(false);

            if (_session != null)
            {
                _session.CompleteChapter07FendaDestrocos(out _);
                _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act8Id;
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);

            bool en = IsEnglish;
            var buttons = new List<(string, Action)>
            {
                (LocalizationCatalog.T(
                    "✦ Retornar a Nave-Mae (Ato VIII do Cosmos)",
                    "✦ Return to Mothership (Launch Cosmic Act VIII)"), ReturnToMotherShipFromFendaDestrocos),
                (LocalizationCatalog.T(
                    "Continuar Explorando a Fenda",
                    "Continue Exploring Debris Rift"), CloseNarrativeModal)
            };
            OpenNarrativeModal(
                LocalizationCatalog.T(
                    "Capitulo VII Concluido — Mapa do Eclipse",
                    "Chapter VII Complete — Eclipse Map Secured"),
                FendaDestrocosDialogueCatalog.GetVictoryLine(en) + "\n\n" + FendaDestrocosDialogueCatalog.GetLifeLessonTeaching(en),
                buttons,
                portraitKey: "cronicas_de_anu");
        }

        private void ActivateCheckpoint(string cpId, string label, bool openSaveSlotsModal)
        {
            if (_session == null) return;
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
                    u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp;
                }
            }

            PersistProgress();
            float px = _heroActor != null ? _heroActor.position.x : FendaDestrocosWorldData.DefaultSpawnX;
            float pz = _heroActor != null ? _heroActor.position.z : FendaDestrocosWorldData.DefaultSpawnZ;
            float pyaw = _heroActor != null ? _heroActor.eulerAngles.y : 0f;

            _session.ActivateAndPersistCheckpoint(cpId, label, FendaDestrocosIds.SceneName, out int savedSlot, px, pz, pyaw);
            _unifiedCompactHud?.Refresh(_session);
            string xpNote = consolidatedXp > 0L ? $" (+{consolidatedXp:N0} XP consolidado)" : "";
            ShowToast(savedSlot > 0
                ? LocalizationCatalog.T($"✦ Checkpoint Salvo no Slot {savedSlot}{xpNote}!", $"✦ Checkpoint Saved to Slot {savedSlot}{xpNote}!")
                : LocalizationCatalog.T($"✦ Checkpoint Salvo{xpNote}!", $"✦ Checkpoint Saved{xpNote}!"), 3.6f);

            if (openSaveSlotsModal && _saveSlotsModal != null)
                _saveSlotsModal.Open(_session, label, () => ShowToast(LocalizationCatalog.T($"Save sincronizado em {label}.", $"Save synced at {label}.")));
        }

        public void ReturnToMotherShipFromFendaDestrocos()
        {
            if (HasAliveDilemmaWaveEnemies())
            {
                int left = CountAliveDilemmaWaveEnemies();
                ShowToast(LocalizationCatalog.T(
                    $"Saida travada! Derrote a horda do dilema ({left} restantes) primeiro!",
                    $"Exit locked! Defeat the dilemma horde ({left} remaining) first!"), 3.8f);
                return;
            }
            ClearMapWalkTarget(clearMoveTarget: true);
            PersistProgress();
            if (_session != null)
            {
                if (_progress != null && (_progress.Chapter07Completed || _progress.EclipseMapClaimed))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act8Id;
                _session.EnterMotherShipDeck(MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private void PersistProgress()
        {
            if (_session != null && _progress != null)
                _session.SaveFendaDestrocosProgress(_progress.ToSaveString());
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
            _smartYawOffsetDeg = CameraCollisionRules.SmoothSmartYawOffset(_smartYawOffsetDeg, smartYawOffset, dt);
            _smartPitchLiftDeg = CameraCollisionRules.SmoothSmartPitchOffset(_smartPitchLiftDeg, Mathf.Max(0f, smartPitch - OrbitPitchDegrees), dt);
            float effYaw = OrbitYawDegrees + _smartYawOffsetDeg;
            float effPitch = Mathf.Clamp(OrbitPitchDegrees + _smartPitchLiftDeg, CameraOrbitRules.MinPitchDegrees, CameraCollisionRules.MaxSmartPitchDegrees);
            Vector3 effFullPos = CameraCollisionRules.ComputeCandidateCameraPosition(pivot, effYaw, effPitch, OrbitDistanceMeters, floorMinY);
            float liveBlocked = CameraCollisionRules.ResolveLineOfSightDistance(pivot, effFullPos, emergencyFloor, _camIgnore);
            float targetDist = Mathf.Min(smartDist, liveBlocked);
            _smartCamDist = float.IsNaN(_smartCamDist) ? targetDist : CameraCollisionRules.SmoothDistance(_smartCamDist, targetDist, dt);
            Vector3 delta = effFullPos - pivot;
            float fullLen = delta.magnitude;
            Vector3 camPos = fullLen > 0.05f ? pivot + (delta / fullLen) * Mathf.Min(_smartCamDist, fullLen) : effFullPos;
            if (camPos.y < floorMinY) camPos.y = floorMinY;
            MainCamera.transform.position = camPos;
            Vector3 lookTarget = pivot;
            if (_bossRevealTimer > 0f)
            {
                float w = Mathf.Sin(Mathf.Clamp01(_bossRevealTimer / 2.4f) * Mathf.PI) * 0.65f;
                Vector3 bossFocus = new Vector3(346f, 8.2f, 346f);
                lookTarget = Vector3.Lerp(pivot, bossFocus, w);
            }
            MainCamera.transform.LookAt(lookTarget);
            _smartOccluderFader.Update(MainCamera, feet, pivot, _camIgnore);
        }

        public bool TryFastTravelToCheckpoint(string checkpointId)
        {
            if (string.IsNullOrEmpty(checkpointId) || _heroActor == null || _progress == null) return false;
            if (HasAliveDilemmaWaveEnemies())
            {
                ShowToast(IsEnglish ? "Fast-Travel locked during dilemma horde!" : "Viagem rapida bloqueada durante a horda do dilema!", 3.2f);
                return false;
            }
            if (!_progress.ActivatedCheckpoints.Contains(checkpointId)) return false;

            for (int i = 0; i < FendaDestrocosWorldData.FastTravelCheckpoints.Length; i++)
            {
                var cp = FendaDestrocosWorldData.FastTravelCheckpoints[i];
                if (!string.Equals(cp.id, checkpointId, StringComparison.OrdinalIgnoreCase)) continue;
                float fy = FendaDestrocosWorldData.SampleWalkableFloorY(cp.x, cp.z, out _);
                _floorY = fy;
                ClearMapWalkTarget(clearMoveTarget: true);
                _heroActor.position = new Vector3(cp.x, fy + (_heroRig != null ? _heroRig.FootOffsetY : 0f), cp.z);
                _habitatDirector?.ForceEvaluateNow(snapFog: true);
                ShowToast(IsEnglish ? $"Fast-Travel: {cp.labelEn}" : $"Viagem Rapida: {cp.labelPt}", 3.0f);
                return true;
            }
            return false;
        }

        private string _lastBannerHabitatId = "";

        private void UpdateZoneBannerAndHud()
        {
            if (_heroActor == null) return;
            var z = FendaDestrocosWorldData.ClassifyZone(_heroActor.position.x, _heroActor.position.z);
            var hab = _habitatDirector?.CurrentHabitat;
            string habId = hab != null ? hab.Id : "";
            if (z != CurrentZone || !string.Equals(habId, _lastBannerHabitatId, StringComparison.Ordinal))
            {
                CurrentZone = z;
                _lastBannerHabitatId = habId;
                if (_zoneBannerText != null)
                {
                    if (hab != null)
                    {
                        string eff = _habitatDirector.CurrentPolarityBonusLabel;
                        string suffix = string.IsNullOrEmpty(eff) ? "" : $" · {eff.ToUpperInvariant()}";
                        _zoneBannerText.text = $"{hab.GetName(IsEnglish).ToUpperInvariant()}{suffix}";
                    }
                    else
                    {
                        _zoneBannerText.text = $"FENDA DOS DESTROCOS · {FendaDestrocosWorldData.GetZoneDisplayName(z, IsEnglish).ToUpperInvariant()}";
                    }
                }
            }
        }

        private void BuildOverlayHudAndModal()
        {
            var canvasGo = new GameObject("FendaDestrocos_HudCanvas");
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
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -24f);
            brt.sizeDelta = new Vector2(580f, 38f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(0.56f, 0.90f, 1.00f), Vector2.zero, new Vector2(560f, 32f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = $"FENDA DOS DESTROCOS · {FendaDestrocosWorldData.GetZoneDisplayName(CurrentZone, IsEnglish).ToUpperInvariant()}";

            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.86f);
            trt.anchorMax = new Vector2(0.5f, 0.86f);
            trt.anchoredPosition = Vector2.zero;
            trt.sizeDelta = new Vector2(780f, 44f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(0.84f, 0.94f, 1.00f), Vector2.zero, new Vector2(740f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);
        }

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
            _narrativeModalOpen = true;
            UIInputBlocker.SetModalOpen("fenda_destrocos_modal", true);
            modal.ShowInteractiveDialogue(
                speaker: title, portraitKey: portraitKey, body: body, choices: buttons,
                onClose: () => { _narrativeModalOpen = false; UIInputBlocker.SetModalOpen("fenda_destrocos_modal", false); },
                closeLabel: LocalizationCatalog.T("Fechar [ESC]", "Close [ESC]"));
        }

        private void CloseNarrativeModal()
        {
            if (_unifiedDialogueModal != null && _unifiedDialogueModal.IsOpen) _unifiedDialogueModal.Close();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("fenda_destrocos_modal", false);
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
