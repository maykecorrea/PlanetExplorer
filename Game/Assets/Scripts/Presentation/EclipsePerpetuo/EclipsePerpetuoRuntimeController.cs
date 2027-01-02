using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.EclipsePerpetuo;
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

namespace PlanetDiscover.Presentation.EclipsePerpetuo
{
    /// <summary>
    /// Controlador Runtime AAA da <b>8a Fase — Capitulo VIII: Santuario do Eclipse Perpetuo ("A Danca do Crepusculo")</b>
    /// (<c>Scene_EclipsePerpetuo.unity</c>).
    /// </summary>
    public sealed partial class EclipsePerpetuoRuntimeController : MonoBehaviour
    {
        public static string ReturnSceneName = "PlanetDiscover";

        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 20f;
        public float OrbitDistanceMeters = 10.4f;

        public EclipsePerpetuoZoneId CurrentZone { get; private set; } = EclipsePerpetuoZoneId.Zone08a_EscadariaCrepusculo;
        public Transform HeroTransform => _heroActor;
        public Transform SeleneTransform => _seleneFollowActor;
        public Transform NoxianTransform => _noxianFollowActor;
        public EclipsePerpetuoProgress Progress => _progress;
        public EclipsePerpetuoBuiltWorld BuiltWorld => _world;
        public PlanetaryHabitatRuntimeDirector HabitatDirector => _habitatDirector;

        private GameSession _session;
        private CombatUnitState _heroUnit;
        private EclipsePerpetuoProgress _progress;
        private EclipsePerpetuoBuiltWorld _world;
        private PlanetaryHabitatRuntimeDirector _habitatDirector;
        private readonly EclipsePolarityBalanceEnigma _balanceEnigma = new EclipsePolarityBalanceEnigma();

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
        private int _mapWalkIndex;
        private Vector3 _mapWalkFinalDest;
        private Vector3 _mapWalkExpectedMoveTarget;
        private bool _mapWalkActive;
        private Vector3 _mapWalkStuckAnchor;
        private float _mapWalkStuckTimer;
        private const float MapWalkIntermediateAdvanceRadius = 1.25f;
        private const float MapWalkFinalArrivalRadius = 0.9f;
        private const float MapWalkStuckTimeoutSeconds = 1.25f;
        private const float MapWalkStuckMinProgressSq = 0.04f;

        private Transform _seleneFollowActor;
        private Transform _noxianFollowActor;
        private float _twinsSkillCooldown;

        private EclipsePerpetuoInteractableStation _nearestStation;
        private HabitatLoreShrineStation _nearestShrine;
        private WorldLootDrop3D _nearestLootDrop;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private Action<WorldLootDrop3D> _onPickLootDrop;
        private bool _narrativeModalOpen;
        private Text _zoneBannerText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;
        private float _polarityHazardTick;
        private bool _isRewindingDeath;
        private bool _usedDropInBgm;
        private Vector3 _obsidianGateSealClosedLocalPos;
        private bool _obsidianGateSealCached;
        private bool _obsidianGateOpening;
        private float _obsidianGateOpenLerp;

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
            MainCamera.farClipPlane = Mathf.Max(MainCamera.farClipPlane, Mathf.Max(6400f, EndlessHorizonVistaRules.MinFarClipMeters));
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            MainCamera.backgroundColor = new Color(0.08f, 0.06f, 0.14f, 1f);
        }

        private void Start() => InitializeRuntime();

        public void InitializeRuntime(GameSession injectedSession = null)
        {
            if (_world != null) return;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(8880);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;

            _progress = EclipsePerpetuoProgress.FromSaveString(_session.EclipsePerpetuoProgressSerialized);
            _session.CurrentSaveSceneName = EclipsePerpetuoIds.SceneName;
            _session.CurrentSaveLocationLabel = "Santuario do Eclipse — Portao Sul da Penumbra";
            _session.NotifyWorldPlanetVisited(EclipsePerpetuoIds.SpacePlanetId);

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                _heroUnit = _session.PlayerSquad[0];
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
                if (_heroUnit.CurrentHp <= 0) _heroUnit.CurrentHp = _heroUnit.MaxHp;
            }

            var builder = new EclipsePerpetuoWorldBuilder();
            _world = builder.Build(transform);

            SpawnHeroAtStartOrSavedPose();
            SpawnAllEclipseEnemies();
            InitializePlanetaryMonsters();
            ApplySavedWorldVisualState();

            _habitatDirector = gameObject.GetComponent<PlanetaryHabitatRuntimeDirector>()
                            ?? gameObject.AddComponent<PlanetaryHabitatRuntimeDirector>();
            _habitatDirector.Initialize(
                _session,
                EclipsePerpetuoIds.SpacePlanetId,
                EclipsePerpetuoWorldData.GetPlanetaryHabitats(),
                EclipsePerpetuoWorldData.GetLoreShrines(),
                heroPosProvider: () => _heroActor != null ? _heroActor.position : Vector3.zero,
                toastCallback: (msg, dur) => ShowToast(msg, dur),
                isEnglish: IsEnglish,
                shrinesParent: _world.LoreShrinesRoot != null ? _world.LoreShrinesRoot.transform : null,
                sampleGroundY: (x, z) => EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out _));

            BuildOverlayHudAndModal();
            EnsureUnifiedEclipseHudAndSystems();

            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    EclipsePerpetuoIds.SpacePlanetId,
                    "Santuario do Eclipse · Portao Sul da Penumbra",
                    EclipsePerpetuoIds.SceneName,
                    out _);
            }

            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "EclipsePerpetuo");

            if (!_progress.IntroSeen && Application.isPlaying)
            {
                _progress.IntroSeen = true;
                PersistProgress();
                ShowToast(IsEnglish
                    ? "Welcome to the Perpetual Eclipse Sanctuary (Ch. VIII)! Meet Selene & Noxian [F]."
                    : "Bem-vindo ao Santuario do Eclipse Perpetuo (Cap. VIII)! Fale com Selene & Noxian [F].", 4.8f);
            }
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(
                _heroActor.position.x,
                _heroActor.position.z,
                _heroActor.eulerAngles.y,
                EclipsePerpetuoIds.SceneName);
            targetSession.CurrentSaveLocationLabel = $"Eclipse Perpetuo · {EclipsePerpetuoWorldData.GetZoneDisplayName(CurrentZone)}";
            if (_progress != null)
                targetSession.SaveEclipsePerpetuoProgress(_progress.ToSaveString());
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private void OnDisable()
        {
            ClearMapWalkPath();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("eclipse_perpetuo_modal", false);
            HideLegacyTargetAndOverheadUi();
            HidePlanetaryOverlay();
        }

        private void OnDestroy()
        {
            ClearMapWalkPath();
            _smartOccluderFader.RestoreAll();
            DisposePlanetaryMonsters();
            _combatService?.Dispose();
            CleanupUnifiedEclipseHudSubscriptions();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("eclipse_perpetuo_modal", false);
            if (_usedDropInBgm && GameAudioManager.Instance != null)
                GameAudioManager.Instance.SetAutoEnvironmentMode();
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
        }

        private void Update()
        {
            if (_world == null || _heroActor == null) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            TickAmbientWorldVfx(dt);
            TickToast(dt);
            PollGlobalShortcutsInEclipse();

            bool hideTargetUi = MenuOpenState.BigMapOpen || MenuOpenState.IsAnyFullMenuOpen;
            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput(dt);
                TickHeroLocomotionAndGroundClick(dt);
                TickTwinsCompanionFollow(dt);
                TickCombatAndEnemies(dt);
                TickPlanetaryMonsters(dt, uiBlocked: hideTargetUi);
                ValidateMapWalkOwnership();
                TickInteractionProximityAndPrompt(dt);
            }
            else
            {
                if (_isRewindingDeath) ClearMapWalkPath();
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
            float sx = EclipsePerpetuoWorldData.DefaultSpawnX;
            float sz = EclipsePerpetuoWorldData.DefaultSpawnZ;
            float syaw = 0f;

            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                bool matches = string.IsNullOrEmpty(_session.CurrentSaveSceneName)
                    || string.Equals(_session.CurrentSaveSceneName, EclipsePerpetuoIds.SceneName, StringComparison.OrdinalIgnoreCase);
                if (matches && (Mathf.Abs(_session.HeroWorldX) > 0.01f || Mathf.Abs(_session.HeroWorldZ) > 0.01f))
                {
                    float cy = EclipsePerpetuoWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool ok);
                    if (ok) { sx = _session.HeroWorldX; sz = _session.HeroWorldZ; syaw = _session.HeroYawDegrees; _floorY = cy; }
                }
            }

            _floorY = EclipsePerpetuoWorldData.SampleWalkableFloorY(sx, sz, out _);
            Vector3 spawnPos = new Vector3(sx, _floorY, sz);

            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                null, spawnPos, syaw, _session, null, combatStance: true, equipWeapon: true);

            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_EclipsePerpetuo";
                _heroActor.position = new Vector3(sx, _floorY + _heroRig.FootOffsetY, sz);
                _heroActor.rotation = Quaternion.Euler(0f, syaw, 0f);
                if (_heroUnit != null)
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, _heroUnit, _session?.Avatar);
            }
            else
            {
                var fb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_EclipsePerpetuo";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }

            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, "Scene_EclipsePerpetuo");
        }

        private void ApplySavedWorldVisualState()
        {
            if (_world == null || _progress == null) return;

            UpdatePolarityIndicators();
            if (_progress.BalanceEnigmaSolved || _progress.DilemmaChoice != EclipsePerpetuoDilemmaChoice.None)
                SetObsidianGateVisualOpen(true, instant: true);

            foreach (var cp in _world.Checkpoints)
                if (cp.Value != null) cp.Value.SetActivated(_progress.ActivatedCheckpoints.Contains(cp.Key), instant: true);

            foreach (var ch in _world.ChestRoots)
                if (ch.Value != null && _progress.OpenedChests.Contains(ch.Key)) ch.Value.SetActive(false);

            if (_world.PolarityCrystalAltarRoot != null)
                _world.PolarityCrystalAltarRoot.SetActive(_progress.VanguardBossDefeated && !_progress.PolarityCrystalClaimed);

            if (_progress.TwinsRecruited) ActivateTwinsCompanionsInField();
        }

        private void UpdatePolarityIndicators()
        {
            if (_world == null) return;
            SetOrbColor(_world.SolarIndicatorRenderer, _progress.SolarReflectorsAligned
                ? new Color(1.00f, 0.92f, 0.36f) : new Color(0.56f, 0.42f, 0.16f));
            SetOrbColor(_world.ShadowIndicatorRenderer, _progress.ShadowAnchorsLocked
                ? new Color(0.68f, 0.28f, 1.00f) : new Color(0.28f, 0.16f, 0.44f));
            SetOrbColor(_world.PenumbraAltarRenderer, _progress.StablePenumbraCreated
                ? new Color(0.96f, 0.92f, 1.00f) : new Color(0.64f, 0.50f, 0.68f));
        }

        private static void SetOrbColor(Renderer mr, Color col)
        {
            if (mr == null || mr.sharedMaterial == null) return;
            if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", col);
            if (mr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                mr.sharedMaterial.EnableKeyword("_EMISSION");
                mr.sharedMaterial.SetColor("_EmissionColor", col * 2.5f);
            }
        }

        private void SetObsidianGateVisualOpen(bool open, bool instant = false)
        {
            var wall = _world?.ObsidianGateBarrierWall;
            if (wall == null) return;

            if (!_obsidianGateSealCached)
            {
                _obsidianGateSealClosedLocalPos = wall.transform.localPosition;
                _obsidianGateSealCached = true;
            }

            if (!open)
            {
                _obsidianGateOpening = false;
                _obsidianGateOpenLerp = 0f;
                wall.transform.localPosition = _obsidianGateSealClosedLocalPos;
                var colClosed = wall.GetComponent<Collider>();
                if (colClosed != null) colClosed.enabled = true;
                wall.SetActive(true);
                return;
            }

            var colOpen = wall.GetComponent<Collider>();
            if (colOpen != null) colOpen.enabled = false;

            if (instant || !Application.isPlaying)
            {
                _obsidianGateOpening = false;
                _obsidianGateOpenLerp = 1f;
                wall.transform.localPosition = _obsidianGateSealClosedLocalPos + new Vector3(0f, -10.2f, 0f);
                wall.SetActive(false);
            }
            else
            {
                _obsidianGateOpening = true;
                wall.SetActive(true);
            }
        }

        private void ActivateTwinsCompanionsInField()
        {
            if (_world?.SeleneNpcRoot != null) _world.SeleneNpcRoot.SetActive(false);
            if (_world?.NoxianNpcStaticRoot != null) _world.NoxianNpcStaticRoot.SetActive(false);

            if (_seleneFollowActor == null)
            {
                var selenePrefab = Resources.Load<GameObject>("Models/Characters/Legendaries/Legendary_08A_SeleneVaelor");
                if (selenePrefab != null)
                {
                    var s = Instantiate(selenePrefab);
                    s.name = "Companion_SeleneVaelor";
                    foreach (var c in s.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    s.transform.position = _heroActor != null ? _heroActor.position + new Vector3(-2.1f, 0f, -1.8f) : new Vector3(EclipsePerpetuoWorldData.DefaultSpawnX - 2f, 0f, EclipsePerpetuoWorldData.DefaultSpawnZ - 2f);
                    _seleneFollowActor = s.transform;
                }
            }
            if (_noxianFollowActor == null)
            {
                var noxianPrefab = Resources.Load<GameObject>("Models/Characters/Legendaries/Legendary_08B_NoxianVaelor");
                if (noxianPrefab != null)
                {
                    var n = Instantiate(noxianPrefab);
                    n.name = "Companion_NoxianVaelor";
                    foreach (var c in n.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    n.transform.position = _heroActor != null ? _heroActor.position + new Vector3(2.1f, 0f, -1.8f) : new Vector3(EclipsePerpetuoWorldData.DefaultSpawnX + 2f, 0f, EclipsePerpetuoWorldData.DefaultSpawnZ - 2f);
                    _noxianFollowActor = n.transform;
                }
            }
        }

        private void TickAmbientWorldVfx(float dt)
        {
            if (_world == null) return;
            float t = Time.time;

            if (_habitatDirector?.CurrentHabitat != null)
            {
                var eff = _habitatDirector.CurrentHabitat.EnvironmentEffect;
                var lt = _habitatDirector.CurrentHabitat.LightTintRgb;
                float k = 1f - Mathf.Exp(-1.6f * dt);
                if (_world.SolarKeyDirectionalLight != null)
                {
                    Color targetKey = new Color(lt.R, lt.G, lt.B, 1f);
                    _world.SolarKeyDirectionalLight.color = Color.Lerp(_world.SolarKeyDirectionalLight.color, targetKey, k);
                    float targetKeyInt = eff == HabitatEnvironmentEffect.SolarHeatPolarity ? 1.72f
                        : (eff == HabitatEnvironmentEffect.UmbralChillPolarity ? 0.92f : 1.38f);
                    _world.SolarKeyDirectionalLight.intensity = Mathf.Lerp(_world.SolarKeyDirectionalLight.intensity, targetKeyInt, k);
                }
                if (_world.UmbralFillDirectionalLight != null)
                {
                    float targetFillInt = eff == HabitatEnvironmentEffect.UmbralChillPolarity ? 1.05f
                        : (eff == HabitatEnvironmentEffect.SolarHeatPolarity ? 0.35f : 0.68f);
                    _world.UmbralFillDirectionalLight.intensity = Mathf.Lerp(_world.UmbralFillDirectionalLight.intensity, targetFillInt, k);
                }
            }

            if (_obsidianGateOpening && _world.ObsidianGateBarrierWall != null)
            {
                _obsidianGateOpenLerp = Mathf.MoveTowards(_obsidianGateOpenLerp, 1f, dt * 1.15f);
                float eased = _obsidianGateOpenLerp * _obsidianGateOpenLerp * (3f - 2f * _obsidianGateOpenLerp);
                _world.ObsidianGateBarrierWall.transform.localPosition =
                    _obsidianGateSealClosedLocalPos + new Vector3(0f, -10.2f * eased, 0f);
                if (_obsidianGateOpenLerp >= 1f)
                {
                    _obsidianGateOpening = false;
                    _world.ObsidianGateBarrierWall.SetActive(false);
                }
            }

            for (int i = 0; i < _world.OrbitingShards.Count; i++)
            {
                var s = _world.OrbitingShards[i];
                if (s.Body == null) continue;
                s.Body.position = new Vector3(s.BasePos.x, s.BasePos.y + Mathf.Sin(t * 0.8f + s.Phase) * s.BobAmp, s.BasePos.z);
                s.Body.Rotate(Vector3.up, s.RotSpeed * dt, Space.Self);
            }

            float pulse = 0.85f + 0.25f * Mathf.Sin(t * 1.9f);
            for (int i = 0; i < _world.PulsingPolarityMaterials.Count; i++)
            {
                var mat = _world.PulsingPolarityMaterials[i];
                if (mat != null && mat.HasProperty("_EmissionColor"))
                {
                    Color baseCol = i == 0 ? new Color(0.38f, 0.20f, 0.72f) : new Color(1.00f, 0.58f, 0.18f);
                    mat.SetColor("_EmissionColor", baseCol * (1.7f * pulse));
                }
            }

            for (int i = 0; i < _world.FlickerLights.Count; i++)
            {
                var fl = _world.FlickerLights[i];
                if (fl.Light == null) continue;
                float f = 1f + 0.14f * Mathf.Sin(t * fl.Speed + fl.Phase) + 0.08f * Mathf.Sin(t * (fl.Speed * 2.37f) + fl.Phase * 1.7f);
                fl.Light.intensity = fl.BaseIntensity * f;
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

        private bool IsEclipseObsidianGateBlocked(Vector3 cur, float candX, float candZ)
        {
            if (_progress == null) return false;
            bool gateOpen = _progress.BalanceEnigmaSolved || _progress.DilemmaChoice != EclipsePerpetuoDilemmaChoice.None;
            if (gateOpen && !HasAliveDilemmaWaveEnemies()) return false;
            float gateZ = EclipsePerpetuoWorldData.ObsidianGateZ;
            if (candZ > gateZ - 2.0f && cur.z <= gateZ - 1.0f && Mathf.Abs(candX) < 28f)
                return true;
            float curDistArena = Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ));
            float nextDistArena = Vector2.Distance(new Vector2(candX, candZ), new Vector2(EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ));
            return nextDistArena < EclipsePerpetuoWorldData.ArenaRadius + 14f && curDistArena >= EclipsePerpetuoWorldData.ArenaRadius + 12f;
        }

        private bool TryStepEclipseCandidate(Vector3 cur, float candX, float candZ, out float nextY)
        {
            if (IsEclipseObsidianGateBlocked(cur, candX, candZ)) { nextY = _floorY; return false; }
            bool isFlying = _session != null && _session.IsMounted && _session.ActiveMountMode == MountTravelMode.Flight;
            if (isFlying)
            {
                float maxBound = EclipsePerpetuoWorldData.HalfExtentMeters;
                if (Mathf.Abs(candX) > maxBound || Mathf.Abs(candZ) > maxBound) { nextY = _floorY; return false; }
                float sampledY = EclipsePerpetuoWorldData.SampleWalkableFloorY(candX, candZ, out bool okFly);
                nextY = okFly
                    ? (Mathf.Abs(sampledY - _floorY) <= 2.8f ? sampledY : Mathf.MoveTowards(_floorY, sampledY, 0.5f))
                    : _floorY;
                return true;
            }
            nextY = EclipsePerpetuoWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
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

            ValidateMapWalkOwnership();

            Vector3 wishDir = Vector3.zero;
            if (move.sqrMagnitude > 0.01f)
            {
                ClearMapWalkPath();
                wishDir = (Quaternion.Euler(0f, OrbitYawDegrees, 0f) * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMoveTarget)
            {
                if (_mapWalkActive)
                {
                    wishDir = ComputeActiveMapWalkWishDir();
                }
                else
                {
                    Vector3 toTarget = _moveTargetPos - _heroActor.position;
                    toTarget.y = 0f;
                    if (toTarget.magnitude > 0.9f) wishDir = toTarget.normalized;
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
            EclipsePerpetuoWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
            if (!isFlying && !curOk)
            {
                _heroIgnoreScratch[0] = _heroActor;
                if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                        cur,
                        (Vector3 p, out float gy) =>
                        {
                            if (IsEclipseObsidianGateBlocked(cur, p.x, p.z)) { gy = _floorY; return false; }
                            gy = EclipsePerpetuoWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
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
                float dx = wishDir.x * stepLen;
                float dz = wishDir.z * stepLen;
                if (TryStepEclipseCandidate(cur, cur.x + dx, cur.z + dz, out float nextY))
                { cur.x += dx; cur.z += dz; _floorY = nextY; }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepEclipseCandidate(cur, cur.x + dx, cur.z, out float yX))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepEclipseCandidate(cur, cur.x, cur.z + dz, out float yZ))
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
                        if (TryStepEclipseCandidate(cur, rx, rz, out float ry))
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
                    }
                }

                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(wishDir, Vector3.up), 1f - Mathf.Exp(-12f * dt));
                if (GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow && !_orbitDragging && Mathf.Abs(move.x) > 0.15f)
                    OrbitYawDegrees = Mathf.LerpAngle(OrbitYawDegrees, _heroActor.eulerAngles.y, 1f - Mathf.Exp(-2.4f * dt));
            }

            if (!isMounted && _grounded && !keysBlocked && DesktopInputRouter.WasJumpPressed())
            {
                _jumpVelY = 6.8f; _grounded = false;
            }
            if (!_grounded)
            {
                _jumpVelY -= 19.5f * dt;
                cur.y += _jumpVelY * dt;
                float targetY = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
                if (cur.y <= targetY) { cur.y = targetY; _jumpVelY = 0f; _grounded = true; }
            }
            else cur.y = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);

            _heroActor.position = cur;

            if (_mapWalkActive && wishDir.sqrMagnitude > 0.001f && speed > 0.05f)
            {
                float sdx = cur.x - _mapWalkStuckAnchor.x;
                float sdz = cur.z - _mapWalkStuckAnchor.z;
                if (sdx * sdx + sdz * sdz >= MapWalkStuckMinProgressSq)
                {
                    _mapWalkStuckAnchor = cur;
                    _mapWalkStuckTimer = 0f;
                }
                else
                {
                    _mapWalkStuckTimer += dt;
                    if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                        ClearMapWalkPath();
                }
            }
            else if (_mapWalkActive)
            {
                _mapWalkStuckAnchor = cur;
                _mapWalkStuckTimer = 0f;
            }

            var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
            if (!isMounted && animCtrl != null)
                animCtrl.SetExplorationLocomotion(wishDir.sqrMagnitude > 0.01f ? (sprint ? 1.0f : 0.65f) : 0f, sprint, _floorY, dt);

            _polarityHazardTick -= dt;
            if (_polarityHazardTick <= 0f)
            {
                bool inHazard = EclipsePerpetuoWorldData.IsSurfacePolarityHazard(cur.x, cur.z);
                if (!isFlying && inHazard && _floorY < 3.0f && cur.y <= _floorY + 0.65f)
                {
                    _polarityHazardTick = 1.25f;
                    ApplyDamageToHero(Mathf.Max(30, _heroUnit != null ? _heroUnit.MaxHp / 22 : 55), "DESEQUILIBRIO POLAR", cur.x < 0f ? DamagePopupKind.Fire : DamagePopupKind.Dark);
                }
            }
        }

        private void TickTwinsCompanionFollow(float dt)
        {
            if (_heroActor == null) return;
            FollowSingleTwin(_seleneFollowActor, _heroActor.position - _heroActor.forward * 2.4f - _heroActor.right * 1.9f, dt);
            FollowSingleTwin(_noxianFollowActor, _heroActor.position - _heroActor.forward * 2.4f + _heroActor.right * 1.9f, dt);

            _twinsSkillCooldown -= dt;
            if (_twinsSkillCooldown <= 0f && (_seleneFollowActor != null || _noxianFollowActor != null))
            {
                int dmg = Mathf.Max(130, (_heroUnit != null ? _heroUnit.EffectiveAtk : 300) * 6 / 10);
                if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
                {
                    float d = _seleneFollowActor != null
                        ? Vector3.Distance(_seleneFollowActor.position, _selectedEnemy.Root.position)
                        : Vector3.Distance(_noxianFollowActor.position, _selectedEnemy.Root.position);
                    if (d <= 24f)
                    {
                        _twinsSkillCooldown = CombatTuning.PlayerAdjustedSeconds(2.5f);
                        DealDamageToEnemy(_selectedEnemy, dmg, isCrit: false, "GEMEOS · DANCA DO CREPUSCULO", ElementType.Light);
                    }
                }
                else if (TryFireCompanionAtPlanetaryTarget(_seleneFollowActor != null ? _seleneFollowActor : _noxianFollowActor, 24f, dmg, "GEMEOS · DANCA DO CREPUSCULO"))
                {
                    if (_noxianFollowActor != null && _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Transform != null)
                    {
                        Vector3 aimN = _selectedPlanetaryEnemy.Transform.position - _noxianFollowActor.position;
                        aimN.y = 0f;
                        if (aimN.sqrMagnitude > 0.01f)
                            _noxianFollowActor.rotation = Quaternion.LookRotation(aimN.normalized, Vector3.up);
                    }
                    _twinsSkillCooldown = CombatTuning.PlayerAdjustedSeconds(2.5f);
                }
                else if (_seleneFollowActor != null && _noxianFollowActor != null && TryFireCompanionAtPlanetaryTarget(_noxianFollowActor, 24f, dmg, "GEMEOS · DANCA DO CREPUSCULO"))
                {
                    _twinsSkillCooldown = CombatTuning.PlayerAdjustedSeconds(2.5f);
                }
            }
        }

        private void FollowSingleTwin(Transform twin, Vector3 desired, float dt)
        {
            if (twin == null) return;
            float gy = EclipsePerpetuoWorldData.SampleWalkableFloorY(desired.x, desired.z, out bool ok);
            desired.y = ok ? gy : _floorY;
            Vector3 delta = desired - twin.position;
            delta.y = 0f;
            if (delta.magnitude > 1.35f)
            {
                Vector3 next = twin.position + delta.normalized * Mathf.Min(delta.magnitude, HeroMoveSpeed * 1.18f * dt);
                float fy = EclipsePerpetuoWorldData.SampleWalkableFloorY(next.x, next.z, out bool okStep);
                if (okStep) twin.position = new Vector3(next.x, fy, next.z);
                twin.rotation = Quaternion.Slerp(twin.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), 10f * dt);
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

        private void HandleStationInteraction(EclipsePerpetuoInteractableStation st)
        {
            if (st == null) return;
            switch (st.InteractKind)
            {
                case EclipsePerpetuoInteractKind.Checkpoint:
                    ActivateCheckpoint(st.InteractRefId, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt, openSaveSlotsModal: true);
                    break;
                case EclipsePerpetuoInteractKind.TwinsCompanion:
                    OpenTwinsRecruitmentModal();
                    break;
                case EclipsePerpetuoInteractKind.IrmaOrlaDilemma:
                    OpenIrmaOrlaDilemmaModal();
                    break;
                case EclipsePerpetuoInteractKind.SolarReflector:
                    _balanceEnigma.PulseSolarReflector(25);
                    _balanceEnigma.ApplyToProgress(_progress);
                    UpdatePolarityIndicators();
                    PersistProgress();
                    ShowToast($"✦ Refletor Solar alinhado! Luz: {_balanceEnigma.LightCharge} | Sombra: {_balanceEnigma.ShadowCharge}", 3.6f);
                    break;
                case EclipsePerpetuoInteractKind.ShadowAnchor:
                    _balanceEnigma.PulseShadowAnchor(25);
                    _balanceEnigma.ApplyToProgress(_progress);
                    UpdatePolarityIndicators();
                    PersistProgress();
                    ShowToast($"✦ Ancora de Sombra travada! Luz: {_balanceEnigma.LightCharge} | Sombra: {_balanceEnigma.ShadowCharge}", 3.6f);
                    break;
                case EclipsePerpetuoInteractKind.PenumbraAltar:
                    HandlePenumbraAltarInteraction();
                    break;
                case EclipsePerpetuoInteractKind.ObsidianSanctumGate:
                    HandleObsidianGateInteraction();
                    break;
                case EclipsePerpetuoInteractKind.TwilightHealingFountain:
                    HealSquadAtDawnFountain();
                    break;
                case EclipsePerpetuoInteractKind.SuperChest:
                    OpenPolarSuperChest(st.InteractRefId);
                    break;
                case EclipsePerpetuoInteractKind.PolarityCrystalAltar:
                    ClaimPolarityCrystal07();
                    break;
                case EclipsePerpetuoInteractKind.MothershipExtractionPad:
                    ReturnToMotherShipFromEclipsePerpetuo();
                    break;
            }
        }

        private void OpenTwinsRecruitmentModal()
        {
            bool en = IsEnglish;
            var buttons = new List<(string, Action)>();
            if (!_progress.TwinsRecruited)
            {
                buttons.Add((LocalizationCatalog.T(
                    "✦ Recrutar Selene & Noxian Vaelor (Gemeos da Anomalia)",
                    "✦ Recruit Selene & Noxian Vaelor (Twins of the Anomaly)"), () =>
                {
                    _progress.TwinsRecruited = true;
                    _session?.EnsureSeleneAndNoxianInPlayerSquad();
                    ActivateTwinsCompanionsInField();
                    PersistProgress();
                    CloseNarrativeModal();
                    ShowToast(LocalizationCatalog.T(
                        "✦ Selene & Noxian juntaram-se ao Esquadrao com o Orbe Astrolabio da Anomalia!",
                        "✦ Selene & Noxian joined your squad with the Anomaly Astrolabe Orb!"), 4.5f);
                }));
            }
            else
            {
                buttons.Add((LocalizationCatalog.T(
                    "Fechar e Harmonizar a Balanca",
                    "Review the Scale of the Third Equilibrium"), CloseNarrativeModal));
            }
            OpenNarrativeModal(
                EclipsePerpetuoDialogueCatalog.GetTwinsIntroTitle(en),
                EclipsePerpetuoDialogueCatalog.GetTwinsIntroBody(en),
                buttons,
                portraitKey: "selene_vaelor");
        }

        private void HandlePenumbraAltarInteraction()
        {
            bool ok = _balanceEnigma.TryLockPenumbra(out string feedback);
            _balanceEnigma.ApplyToProgress(_progress);
            UpdatePolarityIndicators();
            if (ok)
            {
                _session?.MarkPhaseEnigmaSolved("eclipse_polarity_balance_enigma");
                SetObsidianGateVisualOpen(true);
            }
            PersistProgress();
            ShowToast(ok ? "✦ " + feedback : $"{feedback} (Luz: {_balanceEnigma.LightCharge} | Sombra: {_balanceEnigma.ShadowCharge})", 4.4f);
        }

        private void OpenIrmaOrlaDilemmaModal()
        {
            bool en = IsEnglish;
            _progress.MetIrmaOrla = true;
            var buttons = new List<(string, Action)>();

            if (_progress.DilemmaChoice == EclipsePerpetuoDilemmaChoice.None)
            {
                if (_progress.CanChooseThirdWay)
                {
                    buttons.Add((LocalizationCatalog.T(
                        "✦ [TERCEIRA VIA · DESPERTO] Penumbra Estavel (1.6x · 5 Elites · Salva Orla +170 Po)",
                        "✦ [THIRD WAY · AWAKENED] Stable Penumbra (1.6x · 5 Elites · Saves Orla +170 Dust)"),
                        () => ResolveOrlaDilemma(EclipsePerpetuoDilemmaChoice.ThirdWayStablePenumbra)));
                }
                buttons.Add((LocalizationCatalog.T(
                    "[COMPAIXAO] Provacao do Eclipse Inteiro (Horda 3.0x · 10 Inimigos · Chefe 1.85x HP · +200 Po)",
                    "[COMPASSION] Full Eclipse Trial (3.0x Brutal Horde · 10 Enemies · Boss 1.85x HP · +200 Dust)"),
                    () => ResolveOrlaDilemma(EclipsePerpetuoDilemmaChoice.CompassionFullEclipse)));
                buttons.Add((LocalizationCatalog.T(
                    "[ATALHO] Atalho da Polaridade Pura (1.0x · 3 Inimigos · +380 XP · Orla -> Memorial)",
                    "[SHORTCUT] Pure Polarity Shortcut (1.0x · 3 Enemies · +380 XP · Orla -> Memorial)"),
                    () => ResolveOrlaDilemma(EclipsePerpetuoDilemmaChoice.ShortcutPurePolarity)));
            }
            else
            {
                buttons.Add((LocalizationCatalog.T(
                    "Restaurar Esquadrao na Fonte da Aurora",
                    "Restore Squad at Dawn Fountain"), () =>
                {
                    CloseNarrativeModal();
                    HealSquadAtDawnFountain();
                }));
            }

            OpenNarrativeModal(
                EclipsePerpetuoDialogueCatalog.GetOrlaDilemmaTitle(en),
                EclipsePerpetuoDialogueCatalog.GetOrlaDilemmaBody(_progress, en),
                buttons,
                portraitKey: "selene_vaelor");
        }

        private void ResolveOrlaDilemma(EclipsePerpetuoDilemmaChoice choice)
        {
            if (_progress == null || choice == EclipsePerpetuoDilemmaChoice.None) return;
            if (_progress.DilemmaChoice != EclipsePerpetuoDilemmaChoice.None)
            {
                CloseNarrativeModal();
                return;
            }
            if (choice == EclipsePerpetuoDilemmaChoice.ThirdWayStablePenumbra && !_progress.CanChooseThirdWay)
            {
                ShowToast(LocalizationCatalog.T(
                    "Equilibre a Penumbra no Altar antes de escolher a Terceira Via!",
                    "Balance the Penumbra at the Altar before choosing the Third Way!"), 4.0f);
                return;
            }

            _progress.DilemmaChoice = choice;
            bool rewardGranted = _session != null && _session.TryMarkDilemmaRewardPaid(8);
            ChapterConsequenceStance stance;
            if (choice == EclipsePerpetuoDilemmaChoice.ShortcutPurePolarity)
            {
                stance = ChapterConsequenceStance.ShortcutAtCost;
                if (rewardGranted && _session.PlayerSquad != null)
                {
                    bool spilloverApplied = false;
                    for (int i = 0; i < _session.PlayerSquad.Count; i++)
                    {
                        var u = _session.PlayerSquad[i];
                        if (u == null) continue;
                        bool grantSpillover = !spilloverApplied;
                        if (grantSpillover) spilloverApplied = true;
                        ExperienceSystem.AwardExperience(u, 380, 0, grantSpillover ? _session.PlayerSquad : null);
                    }
                }
            }
            else if (choice == EclipsePerpetuoDilemmaChoice.CompassionFullEclipse)
            {
                stance = ChapterConsequenceStance.CompassionBrutalHorde;
                if (rewardGranted) _session.CrystalDust += 200;
            }
            else
            {
                stance = ChapterConsequenceStance.AwakenedThirdWay;
                if (rewardGranted) _session.CrystalDust += 170;
            }

            if (_session?.MainStory != null)
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(_session.MainStory, 8, stance);

            SpawnDilemmaWaveForChoice(choice);
            SetObsidianGateVisualOpen(true);
            PersistProgress();
            CloseNarrativeModal();

            string msg = choice == EclipsePerpetuoDilemmaChoice.ThirdWayStablePenumbra
                ? LocalizationCatalog.T(
                    "✦ [DESPERTO] PENUMBRA ESTAVEL! 5 Guardioes Elite surgem — derrote-os para liberar o Motor!",
                    "✦ [AWAKENED] STABLE PENUMBRA! 5 Elite Guardians appear — defeat them to unlock the Engine!")
                : choice == EclipsePerpetuoDilemmaChoice.CompassionFullEclipse
                    ? LocalizationCatalog.T(
                        "PROVACAO DO ECLIPSE INTEIRO (3.0x)! Horda de 10 inimigos + Vanguarda em Furia (1.85x HP)! Saida travada ate vencer!",
                        "FULL ECLIPSE TRIAL (3.0x)! Horde of 10 enemies + Enraged Vanguard (1.85x HP)! Exit locked until cleared!")
                    : LocalizationCatalog.T(
                        rewardGranted
                            ? "ATALHO DA POLARIDADE PURA (+380 XP). Irma Orla registrada no Memorial. 3 sentinelas atacam!"
                            : "ATALHO DA POLARIDADE PURA (recompensa ja resgatada). Irma Orla registrada no Memorial. 3 sentinelas atacam!",
                        rewardGranted
                            ? "PURE POLARITY SHORTCUT (+380 XP). Sister Orla recorded on the Memorial. 3 sentinels attack!"
                            : "PURE POLARITY SHORTCUT (reward already claimed). Sister Orla recorded on the Memorial. 3 sentinels attack!");
            ShowToast(msg, 5.2f);
        }

        private void HandleObsidianGateInteraction()
        {
            if (HasAliveDilemmaWaveEnemies())
            {
                ShowToast("Portao travado! Derrote a horda do dilema primeiro.", 3.6f);
                return;
            }
            if (_progress.BalanceEnigmaSolved || _progress.DilemmaChoice != EclipsePerpetuoDilemmaChoice.None)
            {
                SetObsidianGateVisualOpen(true);
                ShowToast("✦ Portao de Obsidiana aberto! Confronte a Vanguarda Bicefala (Lv. 88)!", 4.2f);
            }
            else
            {
                ShowToast("Portao selado! Harmonize o Altar da Penumbra (Centro) ou decida o dilema de Irma Orla (08c Leste).", 4.4f);
            }
        }

        private void HealSquadAtDawnFountain()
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
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, _heroUnit != null ? _heroUnit.MaxHp : 1400, DamagePopupKind.Heal);
            _unifiedCompactHud?.Refresh(_session);
            ShowToast("✦ Fonte da Aurora: 100% de HP/MP restaurados!", 3.0f);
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
                    float gy = EclipsePerpetuoWorldData.SampleWalkableFloorY(pt.x, pt.z, out bool ok);
                    return ok ? gy : defY;
                },
                walkableCheck: pt =>
                {
                    EclipsePerpetuoWorldData.SampleWalkableFloorY(pt.x, pt.z, out bool ok);
                    return ok;
                });
        }

        private void OpenPolarSuperChest(string chestId)
        {
            if (string.IsNullOrEmpty(chestId) || _progress.OpenedChests.Contains(chestId)) return;
            _progress.OpenedChests.Add(chestId);
            if (_world != null && _world.ChestRoots.TryGetValue(chestId, out var go) && go != null) go.SetActive(false);

            var rng = new System.Random(chestId.GetHashCode() ^ System.Environment.TickCount);
            var res = TreasureChestCatalog.RollChestContents(
                chestId, EclipsePerpetuoIds.SpacePlanetId, rng,
                planetDangerLevel: 7,
                chestKind: TreasureChestKind.Super,
                displayName: "Super Baú do Cofre Polar");
            _session?.TreasureChests?.MarkOpened(chestId, res != null && res.IsJackpot, TreasureChestKind.Super);

            int gold = res != null ? res.GoldEarned : 1450;
            int dust = res != null ? res.CrystalDustEarned : 0;
            var itemSummaries = new List<string>();
            List<RolledDropResult> overflowDrops = null;
            Vector3 dropPos = _heroActor != null
                ? _heroActor.position
                : new Vector3(EclipsePerpetuoWorldData.DefaultSpawnX, _floorY, EclipsePerpetuoWorldData.DefaultSpawnZ);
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
                : LocalizationCatalog.T("Relíquias da Polaridade", "Polarity Relics");
            rewardParts.Add(itemsText);
            string summary = string.Join(" · ", rewardParts);

            string msg = droppedOverflowCount > 1
                ? LocalizationCatalog.T(
                    $"SUPER BAÚ POLAR ABERTO: {summary} (inventário cheio — {droppedOverflowCount} itens caíram no chão!)",
                    $"POLAR SUPER CHEST OPENED: {summary} (inventory full — {droppedOverflowCount} items dropped on ground!)")
                : droppedOverflowCount == 1
                    ? LocalizationCatalog.T(
                        $"SUPER BAÚ POLAR ABERTO: {summary} (inventário cheio — item caiu no chão!)",
                        $"POLAR SUPER CHEST OPENED: {summary} (inventory full — item dropped on ground!)")
                    : LocalizationCatalog.T(
                        $"SUPER BAÚ POLAR ABERTO: {summary}!",
                        $"POLAR SUPER CHEST OPENED: {summary}!");
            ShowToast(msg, droppedOverflowCount > 0 ? 5.0f : 4.2f);
        }

        private void ClaimPolarityCrystal07()
        {
            if (!_progress.VanguardBossDefeated)
            {
                ShowToast(LocalizationCatalog.T(
                    "Derrote a Vanguarda Bicefala do Eclipse primeiro!",
                    "Defeat the Bicephalous Vanguard first!"), 3.0f);
                return;
            }
            if (HasAliveDilemmaWaveEnemies())
            {
                ShowToast(LocalizationCatalog.T(
                    "Horda do dilema ainda ativa! Derrote todos os inimigos primeiro.",
                    "Dilemma horde still active! Defeat all remaining enemies first."), 3.6f);
                return;
            }
            if (_progress.PolarityCrystalClaimed) return;

            _progress.Fragment7ALightClaimed = true;
            _progress.Fragment7BShadowClaimed = true;
            _progress.Chapter08Completed = true;
            if (_world?.PolarityCrystalAltarRoot != null) _world.PolarityCrystalAltarRoot.SetActive(false);

            if (_session != null)
            {
                _session.CompleteChapter08EclipsePerpetuo(out _);
                _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act9Id;
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);

            bool en = IsEnglish;
            var buttons = new List<(string, Action)>
            {
                (LocalizationCatalog.T(
                    "✦ Retornar a Nave-Mae (Ato IX do Cosmos)",
                    "✦ Return to Mothership (Launch Cosmic Act IX)"), ReturnToMotherShipFromEclipsePerpetuo),
                (LocalizationCatalog.T(
                    "Continuar Explorando o Santuario",
                    "Continue Exploring Eclipse Sanctuary"), CloseNarrativeModal)
            };
            OpenNarrativeModal(
                LocalizationCatalog.T(
                    "Capitulo VIII Concluido — Cristal da Polaridade 7/7!",
                    "Chapter VIII Complete — Polarity Crystal 7/7!"),
                EclipsePerpetuoDialogueCatalog.GetLifeLessonTeaching(en),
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
            float px = _heroActor != null ? _heroActor.position.x : EclipsePerpetuoWorldData.DefaultSpawnX;
            float pz = _heroActor != null ? _heroActor.position.z : EclipsePerpetuoWorldData.DefaultSpawnZ;
            float pyaw = _heroActor != null ? _heroActor.eulerAngles.y : 0f;

            _session.ActivateAndPersistCheckpoint(cpId, label, EclipsePerpetuoIds.SceneName, out int savedSlot, px, pz, pyaw);
            _unifiedCompactHud?.Refresh(_session);
            string xpNote = consolidatedXp > 0L ? $" (+{consolidatedXp:N0} XP consolidado)" : "";
            ShowToast(savedSlot > 0
                ? LocalizationCatalog.T($"✦ Checkpoint Salvo no Slot {savedSlot}{xpNote}!", $"✦ Checkpoint Saved to Slot {savedSlot}{xpNote}!")
                : LocalizationCatalog.T($"✦ Checkpoint Salvo{xpNote}!", $"✦ Checkpoint Saved{xpNote}!"), 3.6f);

            if (openSaveSlotsModal && _saveSlotsModal != null)
                _saveSlotsModal.Open(_session, label, () => ShowToast(LocalizationCatalog.T($"Save sincronizado em {label}.", $"Save synced at {label}.")));
        }

        public void ReturnToMotherShipFromEclipsePerpetuo()
        {
            if (HasAliveDilemmaWaveEnemies())
            {
                ShowToast(LocalizationCatalog.T(
                    "Saida travada! Derrote a horda do dilema antes de retornar a Nave-Mae!",
                    "Exit locked! Defeat the dilemma horde before returning to the MotherShip!"), 3.8f);
                return;
            }
            ClearMapWalkPath();
            PersistProgress();
            if (_session != null)
            {
                if (_progress != null && (_progress.Chapter08Completed || _progress.PolarityCrystalClaimed))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act9Id;
                _session.EnterMotherShipDeck(MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private void PersistProgress()
        {
            if (_session != null && _progress != null)
                _session.SaveEclipsePerpetuoProgress(_progress.ToSaveString());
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
            MainCamera.transform.LookAt(pivot);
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

            for (int i = 0; i < EclipsePerpetuoWorldData.FastTravelCheckpoints.Length; i++)
            {
                var cp = EclipsePerpetuoWorldData.FastTravelCheckpoints[i];
                if (!string.Equals(cp.id, checkpointId, StringComparison.OrdinalIgnoreCase)) continue;
                float fy = EclipsePerpetuoWorldData.SampleWalkableFloorY(cp.x, cp.z, out _);
                _floorY = fy;
                ClearMapWalkPath();
                _heroActor.position = new Vector3(cp.x, fy + (_heroRig != null ? _heroRig.FootOffsetY : 0f), cp.z);
                _habitatDirector?.ForceEvaluateNow(snapFog: true);
                ShowToast(IsEnglish ? $"Fast-Travel: {cp.labelEn}" : $"Viagem Rapida: {cp.labelPt}", 3.0f);
                return true;
            }
            return false;
        }

        internal bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            var nav = _minimapSource?.Nav;
            if (_heroActor == null || _isRewindingDeath || nav == null) return false;
            if (_heroUnit != null && _heroUnit.CurrentHp <= 0) return false;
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
                    heroPos.x, heroPos.z, rx, rz, MapWalkFinalArrivalRadius))
            {
                ClearMapWalkPath();
                _combatService?.CancelJackpotChase();
                return true;
            }

            float finalY = EclipsePerpetuoWorldData.SampleWalkableFloorY(rx, rz, out bool floorOk);
            if (!floorOk) finalY = _floorY;

            _mapWalkPath.Clear();
            bool foundPath = nav.FindPathWorld(
                heroPos.x,
                heroPos.z,
                rx,
                rz,
                _mapWalkPath,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells);

            if (!foundPath || _mapWalkPath.Count == 0)
            {
                _mapWalkPath.Clear();
                _mapWalkPath.Add(new NavPoint(rx, finalY, rz, 0, 0));
                _mapWalkIndex = 0;
            }
            else
            {
                _mapWalkIndex = _mapWalkPath.Count > 1 ? 1 : 0;
            }

            _mapWalkFinalDest = new Vector3(rx, finalY, rz);
            _mapWalkActive = true;
            _mapWalkStuckAnchor = heroPos;
            _mapWalkStuckTimer = 0f;
            Vector3 firstTarget = GetCurrentMapWalkWaypointPos();
            _moveTargetPos = firstTarget;
            _mapWalkExpectedMoveTarget = firstTarget;
            _hasMoveTarget = true;
            EnsureCombatService().CancelJackpotChase();
            return true;
        }

        internal bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            ValidateMapWalkOwnership();
            if (_mapWalkActive && _hasMoveTarget)
            {
                worldX = _mapWalkFinalDest.x;
                worldZ = _mapWalkFinalDest.z;
                return true;
            }
            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        private void ValidateMapWalkOwnership()
        {
            if (!_mapWalkActive) return;
            if (_isRewindingDeath)
            {
                ClearMapWalkPath();
                return;
            }
            if (!_hasMoveTarget || (_moveTargetPos - _mapWalkExpectedMoveTarget).sqrMagnitude > 0.0001f)
                ClearMapWalkOnly();
        }

        private void ClearMapWalkPath()
        {
            ClearMapWalkOnly();
            _hasMoveTarget = false;
        }

        private void ClearMapWalkOnly()
        {
            _mapWalkPath.Clear();
            _mapWalkIndex = 0;
            _mapWalkActive = false;
            _mapWalkStuckTimer = 0f;
        }

        private Vector3 GetCurrentMapWalkWaypointPos()
        {
            if (_mapWalkPath.Count == 0 || _mapWalkIndex >= _mapWalkPath.Count - 1)
                return _mapWalkFinalDest;
            var wp = _mapWalkPath[_mapWalkIndex];
            return new Vector3(wp.X, wp.Y, wp.Z);
        }

        private Vector3 ComputeActiveMapWalkWishDir()
        {
            if (_heroActor == null)
            {
                ClearMapWalkPath();
                return Vector3.zero;
            }

            Vector3 heroPos = _heroActor.position;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    heroPos.x, heroPos.z, _mapWalkFinalDest.x, _mapWalkFinalDest.z, MapWalkFinalArrivalRadius))
            {
                ClearMapWalkPath();
                return Vector3.zero;
            }

            while (_mapWalkIndex < _mapWalkPath.Count - 1)
            {
                var wp = _mapWalkPath[_mapWalkIndex];
                if (MapDoubleClickWalkRules.HasArrivedXZ(
                        heroPos.x, heroPos.z, wp.X, wp.Z, MapWalkIntermediateAdvanceRadius))
                    _mapWalkIndex++;
                else
                    break;
            }

            Vector3 target = GetCurrentMapWalkWaypointPos();
            _moveTargetPos = target;
            _mapWalkExpectedMoveTarget = target;

            Vector3 toTarget = target - heroPos;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f)
                return toTarget.normalized;

            ClearMapWalkPath();
            return Vector3.zero;
        }

        private string _lastBannerHabitatId = "";

        private void UpdateZoneBannerAndHud()
        {
            if (_heroActor == null) return;
            var z = EclipsePerpetuoWorldData.ClassifyZone(_heroActor.position.x, _heroActor.position.z);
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
                        _zoneBannerText.text = $"ECLIPSE PERPETUO · {EclipsePerpetuoWorldData.GetZoneDisplayName(z, IsEnglish).ToUpperInvariant()}";
                    }
                }
            }
        }

        private void BuildOverlayHudAndModal()
        {
            var canvasGo = new GameObject("EclipsePerpetuo_HudCanvas");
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
                new Color(1.00f, 0.88f, 0.54f), Vector2.zero, new Vector2(560f, 32f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = $"ECLIPSE PERPETUO · {EclipsePerpetuoWorldData.GetZoneDisplayName(CurrentZone, IsEnglish).ToUpperInvariant()}";

            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.86f);
            trt.anchorMax = new Vector2(0.5f, 0.86f);
            trt.anchoredPosition = Vector2.zero;
            trt.sizeDelta = new Vector2(780f, 44f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.92f, 0.72f), Vector2.zero, new Vector2(740f, 38f));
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
            UIInputBlocker.SetModalOpen("eclipse_perpetuo_modal", true);
            modal.ShowInteractiveDialogue(
                speaker: title, portraitKey: portraitKey, body: body, choices: buttons,
                onClose: () => { _narrativeModalOpen = false; UIInputBlocker.SetModalOpen("eclipse_perpetuo_modal", false); },
                closeLabel: LocalizationCatalog.T("Fechar [ESC]", "Close [ESC]"));
        }

        private void CloseNarrativeModal()
        {
            if (_unifiedDialogueModal != null && _unifiedDialogueModal.IsOpen) _unifiedDialogueModal.Close();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("eclipse_perpetuo_modal", false);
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
