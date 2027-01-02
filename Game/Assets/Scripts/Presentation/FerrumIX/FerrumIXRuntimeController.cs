using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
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

namespace PlanetDiscover.Presentation.FerrumIX
{
    /// <summary>
    /// Controlador Runtime AAA da <b>3ª Fase — Capítulo III: Ferrum-IX ("Karma é Só Recuo de Cano")</b>
    /// (<c>Scene_FerrumIX.unity</c>):
    /// - Constrói o mundo industrial vulcânico 400m × 400m via <see cref="FerrumIXWorldBuilder"/> (4 Zonas:
    ///   03a Plataforma Oxidada → 03b Cúpulas Civis / Dra. Neda → 03c Malha de Pressão → 03d Núcleo da Refinaria);
    /// - Recrutamento e combate acompanhado de <b>Dante Ferros (Engenheiro Balístico)</b> com rifle único;
    /// - Puzzle integrado <b>A Malha de Pressão</b> (3 Manômetros Alfa/Beta/Gama) + <b>Dilema Moral da Cúpula Sul</b> (3 vias);
    /// - Combate em tempo real com monstros progressivos (Lv. 22 → 34), Mini-Boss <b>Andarilho de Cerco</b> e Chefe Final
    ///   <b>General Blindado Kargos</b> (3 fases + BossUnique <c>Égide da Fornalha de Kargos</c>);
    /// - Conquista do <b>Fragmento 3/7 — Cristal Cinético</b> + HUD Unificado AAA, Minimapa Holográfico,
    ///   Crônicas de ANU, Chat Global, Rádio Cósmica (<c>bgm_ferrum_ix</c>) e 100% conformidade com <see cref="InteractableVisualGuard"/>.
    /// </summary>
    public sealed partial class FerrumIXRuntimeController : MonoBehaviour
    {
        public static string ReturnSceneName = "PlanetDiscover";

        public Camera MainCamera;
        public float HeroMoveSpeed = 6.6f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 20f;
        public float OrbitDistanceMeters = 10.2f;

        public FerrumIXZoneId CurrentZone { get; private set; } = FerrumIXZoneId.Zone03a_PlataformaOxidada;
        public Transform HeroTransform => _heroActor;
        public Transform DanteTransform => _danteFollowActor;
        public FerrumIXProgress Progress => _progress;
        public FerrumIXBuiltWorld BuiltWorld => _world;
        public PlanetaryHabitatRuntimeDirector HabitatDirector => _habitatDirector;

        private GameSession _session;
        private CombatUnitState _heroUnit;
        private FerrumIXProgress _progress;
        private FerrumIXBuiltWorld _world;
        private PlanetaryHabitatRuntimeDirector _habitatDirector;
        private HabitatLoreShrineStation _nearestShrine;

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private float _jumpVelY;
        private bool _grounded = true;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        // Auto-movimento por clique/duplo-clique no solo e no mapa [M]
        private const float MapWalkIntermediateReachMeters = 1.65f;
        private const float MapWalkStuckTimeoutSeconds = 1.5f;
        private bool _hasMoveTarget;
        private Vector3 _moveTargetPos;
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>(64);
        private int _mapWalkIndex;
        private bool _hasMapWalkTarget;
        private Vector3 _mapWalkFinalPos;
        private Vector3 _lastSteeredMapWaypointPos;
        private float _mapWalkStuckTimer;
        private float _mapWalkBestDistToWaypoint;

        // Dante Ferros acompanhando em campo após recrutamento
        private Transform _danteFollowActor;
        private float _danteFireCooldown;

        // Proximidade [F] & Modais Cósmicos Ornamentados AAA
        private FerrumIXInteractableStation _nearestStation;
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
        private float _lavaHazardTick;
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
            MainCamera.backgroundColor = new Color(0.22f, 0.12f, 0.07f, 1f);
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

            _progress = FerrumIXProgress.FromSaveString(_session.FerrumIXProgressSerialized);
            HydrateManometerEnigmaFromProgress();
            _session.CurrentSaveSceneName = FerrumIXIds.SceneName;
            _session.CurrentSaveLocationLabel = "Ferrum-IX — 03a Plataforma Oxidada";
            _session.NotifyWorldPlanetVisited(FerrumIXIds.SpacePlanetId);

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                _heroUnit = _session.PlayerSquad[0];
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
                if (_heroUnit.CurrentHp <= 0) _heroUnit.CurrentHp = _heroUnit.MaxHp;
            }

            // 1. Constrói o mundo 3D completo de Ferrum-IX (400m×400m, 4 zonas, lava, anéis orbitais e slots plug-and-play)
            var builder = new FerrumIXWorldBuilder();
            _world = builder.Build(transform);

            // 2. Spawna o Herói no ponto inicial (ou pose restaurada do save!)
            SpawnHeroAtStartOrSavedPose();

            // 3. Spawna os monstros progressivos (Lv. 22 -> 34), Mini-Boss Andarilho e Chefe Final General Kargos
            SpawnAllFerrumEnemies();
            SpawnDilemmaHordeReinforcementsIfNeeded();
            InitializePlanetaryMonsters();

            // 4. Sincroniza estado visual salvo (manômetros, portão blindado, baús, checkpoints, cristal e Dante)
            ApplySavedWorldVisualState();

            // 4.5. Inicializa Diretor de Habitats 1000m×1000m (7 habitats + 6 santuários de lore + fog/velocidade dinâmicos)
            _habitatDirector = gameObject.GetComponent<PlanetaryHabitatRuntimeDirector>()
                            ?? gameObject.AddComponent<PlanetaryHabitatRuntimeDirector>();
            _habitatDirector.Initialize(
                _session,
                FerrumIXIds.SpacePlanetId,
                FerrumIXWorldData.GetPlanetaryHabitats(),
                FerrumIXWorldData.GetLoreShrines(),
                () => _heroActor != null ? _heroActor.position : new Vector3(FerrumIXWorldData.DefaultSpawnX, 24f, FerrumIXWorldData.DefaultSpawnZ),
                (msg, dur) => ShowToast(msg, dur),
                IsEnglish,
                _world.LoreShrinesHost,
                (x, z) => FerrumIXWorldData.SampleWalkableFloorY(x, z, out _));

            // 5. Monta HUD Unificado AAA, Minimapa, Crônicas, Dock, Chat, Rádio e Modais Cósmicos
            BuildOverlayHudAndModal();
            EnsureUnifiedFerrumHudAndSystems();

            // 6. Auto-save obrigatório na 1ª entrada no planeta + LiveWorldPoseSync para F5/Checkpoints
            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    FerrumIXIds.SpacePlanetId,
                    "Ferrum-IX · 03a Plataforma Oxidada",
                    FerrumIXIds.SceneName,
                    out _);
            }

            // 7. Trava obrigatória de visual 3D em runtime (docs/INTERACTABLE_VISUAL_GUARD.md)
            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "FerrumIX");

            if (!_progress.IntroSeen && Application.isPlaying)
            {
                _progress.IntroSeen = true;
                PersistProgress();
                ShowToast(Tr(
                    "✦ Bem-vindo a Ferrum-IX (Cap. III)! Fale com Dante Ferros [F] na Plataforma Oxidada.",
                    "✦ Welcome to Ferrum-IX (Ch. III)! Speak with Dante Ferros [F] on the Oxidized Platform."), 4.6f);
            }
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(
                _heroActor.position.x,
                _heroActor.position.z,
                _heroActor.eulerAngles.y,
                FerrumIXIds.SceneName);
            targetSession.CurrentSaveLocationLabel = $"Ferrum-IX · {FerrumIXWorldData.GetZoneDisplayName(CurrentZone)}";
            if (_progress != null)
                targetSession.SaveFerrumIXProgress(_progress.ToSaveString());
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private void OnDisable()
        {
            ClearMapWalkTarget(clearMoveTarget: true);
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("ferrum_ix_modal", false);
            HidePlanetaryMonstersOverlay();
            HideLegacyTargetAndOverheadUi();
        }

        private void OnDestroy()
        {
            ClearMapWalkTarget(clearMoveTarget: true);
            _smartOccluderFader.RestoreAll();
            DisposePlanetaryMonsters();
            _combatService?.Dispose();
            CleanupUnifiedFerrumHudSubscriptions();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("ferrum_ix_modal", false);
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
        }

        private void Update()
        {
            if (_world == null || _heroActor == null) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            TickAmbientWorldVfx(dt);
            TickToast(dt);
            PollGlobalShortcutsInFerrum();

            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput(dt);
                TickHeroLocomotionAndGroundClick(dt);
                TickDanteCompanionFollowAndFire(dt);
                TickCombatAndEnemies(dt);
                TickDilemmaHordeCompletionParity();
                TickPlanetaryMonsters(dt, uiBlocked: ShouldHideCombatTargetOverlays);
                TickInteractionProximityAndPrompt(dt);
            }
            else
            {
                if (_isRewindingDeath || (_heroUnit != null && _heroUnit.CurrentHp <= 0))
                    ClearMapWalkTarget(clearMoveTarget: true);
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
            float sx = FerrumIXWorldData.DefaultSpawnX;
            float sz = FerrumIXWorldData.DefaultSpawnZ;
            float syaw = 0f;

            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                bool sceneMatches = string.IsNullOrEmpty(_session.CurrentSaveSceneName)
                    || string.Equals(_session.CurrentSaveSceneName, FerrumIXIds.SceneName, StringComparison.OrdinalIgnoreCase);
                if (sceneMatches && (Mathf.Abs(_session.HeroWorldX) > 0.01f || Mathf.Abs(_session.HeroWorldZ) > 0.01f))
                {
                    float candidateY = FerrumIXWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool ok);
                    if (ok)
                    {
                        sx = _session.HeroWorldX;
                        sz = _session.HeroWorldZ;
                        syaw = _session.HeroYawDegrees;
                        _floorY = candidateY;
                    }
                }
            }

            _floorY = FerrumIXWorldData.SampleWalkableFloorY(sx, sz, out _);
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
                _heroActor.name = "Hero_FerrumIX";
                _heroActor.position = new Vector3(sx, _floorY + _heroRig.FootOffsetY, sz);
                _heroActor.rotation = Quaternion.Euler(0f, syaw, 0f);
                if (_heroUnit != null)
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, _heroUnit, _session?.Avatar);
            }
            else
            {
                var fb = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_FerrumIX";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }

            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, "Scene_FerrumIX");
        }

        private void ApplySavedWorldVisualState()
        {
            if (_world == null || _progress == null) return;

            UpdateManometerBeaconColor(FerrumIXInteractKind.ManometerAlpha, _progress.ManometerAlphaEqualized);
            UpdateManometerBeaconColor(FerrumIXInteractKind.ManometerBeta, _progress.ManometerBetaEqualized);
            UpdateManometerBeaconColor(FerrumIXInteractKind.ManometerGamma, _progress.ManometerGammaEqualized);

            if (_progress.RefineryGateOpened)
                SetBlastGateVisualOpen(true);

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

            if (_world.KineticCrystalAltarRoot != null)
                _world.KineticCrystalAltarRoot.SetActive(_progress.KargosDefeated && !_progress.KineticCrystalClaimed);

            if (_progress.DanteRecruited)
                ActivateDanteCompanionInField();
        }

        private void UpdateManometerBeaconColor(FerrumIXInteractKind kind, bool equalized)
        {
            if (_world == null || !_world.ManometerBeacons.TryGetValue(kind, out var mr) || mr == null || mr.sharedMaterial == null)
                return;
            Color col = equalized ? new Color(0.18f, 0.94f, 1.00f, 1f) : new Color(1.00f, 0.22f, 0.14f, 1f);
            if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", col);
            if (mr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                mr.sharedMaterial.EnableKeyword("_EMISSION");
                mr.sharedMaterial.SetColor("_EmissionColor", col * 2.8f);
            }
        }

        private void SetBlastGateVisualOpen(bool open)
        {
            if (_world?.BlastGateEnergyBarrier != null)
                _world.BlastGateEnergyBarrier.SetActive(!open);
            if (_world?.BlastGateVisualRoot != null)
            {
                Vector3 basePos = _world.BlastGateClosedPosition;
                _world.BlastGateVisualRoot.transform.position = open ? basePos + Vector3.up * 11.5f : basePos;
            }
        }

        private void ActivateDanteCompanionInField()
        {
            if (_world?.DanteNpcRoot != null)
                _world.DanteNpcRoot.SetActive(false); // Dante sai do posto estático e passa a acompanhar o herói!

            if (_danteFollowActor != null) return;
            var dantePrefab = Resources.Load<GameObject>("Models/Characters/Legendaries/Legendary_03_DanteFerros");
            if (dantePrefab == null) return;

            Vector3 pos = _heroActor != null
                ? _heroActor.position + new Vector3(2.2f, 0f, -1.8f)
                : new Vector3(FerrumIXWorldData.DefaultSpawnX + 2f, 24f, FerrumIXWorldData.DefaultSpawnZ - 2f);
            var go = Instantiate(dantePrefab);
            go.name = "Companion_DanteFerros";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            go.transform.position = pos;
            _danteFollowActor = go.transform;
        }

        private void TickAmbientWorldVfx(float dt)
        {
            if (_world == null) return;
            float t = Time.time;
            for (int i = 0; i < _world.OrbitalRings.Count; i++)
            {
                var ring = _world.OrbitalRings[i];
                if (ring != null)
                    ring.Rotate(Vector3.up, (i % 2 == 0 ? 1.4f : -1.0f) * dt, Space.Self);
            }

            for (int i = 0; i < _world.SkyFreighters.Count; i++)
            {
                var f = _world.SkyFreighters[i];
                if (f.Ship == null) continue;
                float a = f.Angle + t * f.Speed;
                float x = Mathf.Cos(a) * f.Radius;
                float z = Mathf.Sin(a) * f.Radius;
                f.Ship.position = new Vector3(x, f.Height + Mathf.Sin(t * 0.7f + i) * 1.8f, z);
                Vector3 tan = new Vector3(-Mathf.Sin(a) * Mathf.Sign(f.Speed), 0f, Mathf.Cos(a) * Mathf.Sign(f.Speed));
                if (tan.sqrMagnitude > 0.001f)
                    f.Ship.rotation = Quaternion.LookRotation(tan, Vector3.up);
            }

            for (int i = 0; i < _world.AnimatedLavaMaterials.Count; i++)
            {
                var m = _world.AnimatedLavaMaterials[i];
                if (m == null || m.shader == null) continue;
                // VFX_HangarMoltenLava e VM_AcidRiver já animam via _Time.y na GPU.
                if (m.shader.name.Contains("MoltenLava") || m.shader.name.Contains("AcidRiver"))
                    continue;
                Vector2 scroll = new Vector2(t * 0.045f, Mathf.Sin(t * 0.35f + i) * 0.025f);
                if (m.HasProperty("_BaseMap")) m.SetTextureOffset("_BaseMap", scroll);
                if (m.HasProperty("_BumpMap")) m.SetTextureOffset("_BumpMap", new Vector2(-scroll.x * 0.72f, t * 0.032f));
                if (m.HasProperty("_EmissionMap")) m.SetTextureOffset("_EmissionMap", scroll * 1.15f);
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

        private bool TryStepFerrumCandidate(Vector3 cur, float candX, float candZ, out float nextFloorY, bool isFlying = false)
        {
            if (Mathf.Abs(candX) > FerrumIXWorldData.HalfExtentMeters || Mathf.Abs(candZ) > FerrumIXWorldData.HalfExtentMeters)
            {
                nextFloorY = _floorY;
                return false;
            }
            bool gateBlocked = !_progress.RefineryGateOpened && FerrumIXWorldData.IsCrossingBlastGate(cur.x, cur.z, candX, candZ);
            if (isFlying && !_progress.RefineryGateOpened)
            {
                const float arenaLockRadius = FerrumIXWorldData.ArenaRadius + 8f;
                float curDx = cur.x - FerrumIXWorldData.ArenaCenterX;
                float curDz = cur.z - FerrumIXWorldData.ArenaCenterZ;
                float candDx = candX - FerrumIXWorldData.ArenaCenterX;
                float candDz = candZ - FerrumIXWorldData.ArenaCenterZ;
                if (curDx * curDx + curDz * curDz > arenaLockRadius * arenaLockRadius
                    && candDx * candDx + candDz * candDz <= arenaLockRadius * arenaLockRadius)
                    gateBlocked = true;
            }
            if (gateBlocked) { nextFloorY = _floorY; return false; }
            float sampledY = FerrumIXWorldData.SampleWalkableFloorY(candX, candZ, out bool nextWalkable);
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

        internal bool TryNavigateToWorldPointFromMap(float worldX, float worldZ)
        {
            if (_world == null || _heroActor == null || _isRewindingDeath || _narrativeModalOpen)
                return false;
            if (_heroUnit != null && _heroUnit.CurrentHp <= 0)
                return false;
            if (_saveSlotsModal != null && _saveSlotsModal.IsOpen)
                return false;
            if (_gameplayUi != null && (_gameplayUi.IsGameplayMenuOpen() || _gameplayUi.IsSettingsOpen()))
                return false;
            if (UIInputBlocker.IsModalOpen)
                return false;

            var nav = _minimapSource != null ? _minimapSource.Nav : null;
            if (nav == null) return false;

            // Do not reject on MenuOpenState.BigMapOpen: KharDunHudMinimap invokes this right before closing [M].
            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav, worldX, worldZ, MapDoubleClickWalkRules.DefaultSnapRadiusCells, out float rx, out float rz))
                return false;

            Vector3 heroPos = _heroActor.position;
            float destY = FerrumIXWorldData.SampleWalkableFloorY(rx, rz, out _);

            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    heroPos.x, heroPos.z, rx, rz, MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkTarget(clearMoveTarget: true);
                return true;
            }

            if (_combatService != null)
            {
                _combatService.CancelJackpotChase();
                _combatService.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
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
                nav.WorldToCell(rx, rz, out int gx, out int gy);
                _mapWalkPath.Add(new NavPoint(rx, destY, rz, gx, gy));
            }

            _mapWalkIndex = _mapWalkPath.Count > 1 ? 1 : 0;
            while (_mapWalkIndex < _mapWalkPath.Count - 1)
            {
                NavPoint wp = _mapWalkPath[_mapWalkIndex];
                if (!MapDoubleClickWalkRules.HasArrivedXZ(heroPos.x, heroPos.z, wp.X, wp.Z, MapWalkIntermediateReachMeters))
                    break;
                _mapWalkIndex++;
            }

            _mapWalkFinalPos = new Vector3(rx, destY, rz);
            _hasMapWalkTarget = true;
            ApplyActiveMapWalkWaypoint();
            return true;
        }

        internal bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (_world == null || _heroActor == null || _isRewindingDeath || (_heroUnit != null && _heroUnit.CurrentHp <= 0))
            {
                if (_hasMapWalkTarget)
                    ClearMapWalkTarget(clearMoveTarget: true);
                worldX = 0f;
                worldZ = 0f;
                return false;
            }

            SyncMapWalkOwnershipOrClear();

            if (_hasMapWalkTarget && _hasMoveTarget)
            {
                worldX = _mapWalkFinalPos.x;
                worldZ = _mapWalkFinalPos.z;
                return true;
            }

            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        private bool IsMapWalkOwnedByCurrentMoveTarget()
        {
            return _hasMapWalkTarget
                && _hasMoveTarget
                && (_moveTargetPos - _lastSteeredMapWaypointPos).sqrMagnitude <= 0.0001f;
        }

        private void SyncMapWalkOwnershipOrClear()
        {
            if (_hasMapWalkTarget && !IsMapWalkOwnedByCurrentMoveTarget())
                ClearMapWalkTarget(clearMoveTarget: false);
        }

        private void ClearMapWalkTarget(bool clearMoveTarget)
        {
            _mapWalkPath.Clear();
            _mapWalkIndex = 0;
            _hasMapWalkTarget = false;
            _mapWalkFinalPos = Vector3.zero;
            _lastSteeredMapWaypointPos = Vector3.zero;
            _mapWalkStuckTimer = 0f;
            _mapWalkBestDistToWaypoint = float.MaxValue;
            if (clearMoveTarget)
                _hasMoveTarget = false;
        }

        private void ApplyActiveMapWalkWaypoint()
        {
            if (!_hasMapWalkTarget || _mapWalkIndex < 0 || _mapWalkIndex >= _mapWalkPath.Count)
            {
                ClearMapWalkTarget(clearMoveTarget: true);
                return;
            }

            NavPoint wp = _mapWalkPath[_mapWalkIndex];
            float wy = FerrumIXWorldData.SampleWalkableFloorY(wp.X, wp.Z, out _);
            _moveTargetPos = new Vector3(wp.X, wy, wp.Z);
            _lastSteeredMapWaypointPos = _moveTargetPos;
            _hasMoveTarget = true;
            _mapWalkStuckTimer = 0f;

            if (_heroActor != null)
            {
                float dx = wp.X - _heroActor.position.x;
                float dz = wp.Z - _heroActor.position.z;
                _mapWalkBestDistToWaypoint = Mathf.Sqrt(dx * dx + dz * dz);
            }
            else
            {
                _mapWalkBestDistToWaypoint = float.MaxValue;
            }
        }

        private void AdvanceAndSteerMapWalk(float dt, out Vector3 wishDir)
        {
            wishDir = Vector3.zero;
            if (_heroActor == null || _mapWalkPath.Count == 0 || _mapWalkIndex >= _mapWalkPath.Count)
            {
                ClearMapWalkTarget(clearMoveTarget: true);
                return;
            }

            Vector3 heroPos = _heroActor.position;
            bool advanced = false;
            while (_mapWalkIndex < _mapWalkPath.Count - 1)
            {
                NavPoint wp = _mapWalkPath[_mapWalkIndex];
                if (!MapDoubleClickWalkRules.HasArrivedXZ(heroPos.x, heroPos.z, wp.X, wp.Z, MapWalkIntermediateReachMeters))
                    break;
                _mapWalkIndex++;
                advanced = true;
            }
            if (advanced)
                ApplyActiveMapWalkWaypoint();

            bool isFinal = _mapWalkIndex >= _mapWalkPath.Count - 1;
            if (isFinal && MapDoubleClickWalkRules.HasArrivedXZ(
                    heroPos.x, heroPos.z, _mapWalkFinalPos.x, _mapWalkFinalPos.z, MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkTarget(clearMoveTarget: true);
                return;
            }

            Vector3 toTarget = _moveTargetPos - heroPos;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist <= (isFinal ? MapDoubleClickWalkRules.DefaultArrivalDistanceMeters : 0.1f))
            {
                ClearMapWalkTarget(clearMoveTarget: true);
                return;
            }

            if (dist < _mapWalkBestDistToWaypoint - 0.15f)
            {
                _mapWalkBestDistToWaypoint = dist;
                _mapWalkStuckTimer = 0f;
            }
            else
            {
                _mapWalkStuckTimer += dt;
                if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                {
                    ClearMapWalkTarget(clearMoveTarget: true);
                    return;
                }
            }

            wishDir = toTarget / dist;
        }

        private void TickHeroLocomotionAndGroundClick(float dt)
        {
            SyncMapWalkOwnershipOrClear();

            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();

            // Clique esquerdo: seleciona inimigo (2× ataca) ou move até o ponto clicado no solo
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !UIInputBlocker.IsWorldPointerBlocked)
            {
                HandleWorldLeftClick(mouse.position.ReadValue());
                SyncMapWalkOwnershipOrClear();
            }

            Vector3 wishDir = Vector3.zero;
            if (move.sqrMagnitude > 0.01f)
            {
                ClearMapWalkTarget(clearMoveTarget: true);
                Quaternion yawQ = Quaternion.Euler(0f, OrbitYawDegrees, 0f);
                wishDir = (yawQ * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMapWalkTarget)
            {
                AdvanceAndSteerMapWalk(dt, out wishDir);
            }
            else if (_hasMoveTarget)
            {
                Vector3 toTarget = _moveTargetPos - _heroActor.position;
                toTarget.y = 0f;
                if (toTarget.magnitude > 0.9f)
                    wishDir = toTarget.normalized;
                else
                    _hasMoveTarget = false;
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
                FerrumIXWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
                if (!curOk)
                {
                    _heroIgnoreScratch[0] = _heroActor;
                    if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                            cur,
                            (Vector3 p, out float gy) =>
                            {
                                if (!_progress.RefineryGateOpened && FerrumIXWorldData.IsCrossingBlastGate(cur.x, cur.z, p.x, p.z))
                                { gy = _floorY; return false; }
                                gy = FerrumIXWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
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
                float stepLen = speed * dt;
                Vector3 next = isFlying
                    ? cur + wishDir * stepLen
                    : SlideFerrumBodyStep(_heroActor, cur, cur + wishDir * stepLen, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius);
                float dx = next.x - cur.x;
                float dz = next.z - cur.z;
                if (TryStepFerrumCandidate(cur, cur.x + dx, cur.z + dz, out float nextFloorY, isFlying))
                {
                    cur.x += dx; cur.z += dz; _floorY = nextFloorY;
                }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepFerrumCandidate(cur, cur.x + dx, cur.z, out float yX, isFlying))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepFerrumCandidate(cur, cur.x, cur.z + dz, out float yZ, isFlying))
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
                        if (TryStepFerrumCandidate(cur, rx, rz, out float ry, isFlying))
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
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
                cur.x = Mathf.Clamp(cur.x, -FerrumIXWorldData.HalfExtentMeters, FerrumIXWorldData.HalfExtentMeters);
                cur.z = Mathf.Clamp(cur.z, -FerrumIXWorldData.HalfExtentMeters, FerrumIXWorldData.HalfExtentMeters);
            }

            // Pulo padrão global ([ '/~ ] / Gamepad A — Espaço é reservado para Auto-Attack!)
            if (!isMounted && _grounded && !keysBlocked && DesktopInputRouter.WasJumpPressed())
            {
                _jumpVelY = 6.8f;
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

            // Atualiza animação de caminhada/idle do herói (ignora blending walk/run enquanto montado)
            if (!isMounted)
            {
                var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
                if (animCtrl != null)
                {
                    float moveSpeedNorm = wishDir.sqrMagnitude > 0.01f ? (sprint ? 1.0f : 0.65f) : 0f;
                    animCtrl.SetExplorationLocomotion(moveSpeedNorm, sprint, _floorY, dt);
                }
            }

            // Checa risco térmico se o jogador chegar na borda da lava/ácido (dano suave de alerta)
            _lavaHazardTick -= dt;
            if (!isFlying && _lavaHazardTick <= 0f && (FerrumIXWorldData.IsMoltenLavaChannel(cur.x, cur.z) || FerrumIXWorldData.IsAcidTrench(cur.x, cur.z)))
            {
                float checkY = FerrumIXWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool onDeck);
                if (!onDeck && cur.y <= checkY + 0.5f)
                {
                    _lavaHazardTick = 1.1f;
                    ApplyDamageToHero(Mathf.Max(12, _heroUnit != null ? _heroUnit.MaxHp / 18 : 25), "CALOR DA ESCÓRIA");
                }
            }

            if (!isFlying)
                EnforceFerrumCharacterBodySeparation();
        }

        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _ferrumBodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(24);
        private readonly List<WorldBodyHandle> _ferrumHandleScratch = new List<WorldBodyHandle>(24);

        private Vector3 SlideFerrumBodyStep(Transform mover, Vector3 from, Vector3 desired, float moverRadius)
        {
            _ferrumBodyScratch.Clear();
            if (!IsHeroFlying && _heroActor != null && _heroActor != mover && _heroActor.gameObject.activeInHierarchy)
                _ferrumBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_heroActor.position.x, _heroActor.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, true, 1.35f));
            if (_danteFollowActor != null && _danteFollowActor != mover && _danteFollowActor.gameObject.activeInHierarchy)
                _ferrumBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_danteFollowActor.position.x, _danteFollowActor.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ArmoredCompanionBodyRadius, true, 1.0f));
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || e.Root == mover || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                float dx = ep.x - from.x, dz = ep.z - from.z;
                if (dx * dx + dz * dz > 144f) continue;
                float r = e.Spec.IsFinalBoss ? 1.45f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f);
                _ferrumBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(ep.x, ep.z, r, false, 0f));
            }
            CollectPlanetarySolidBodies(from, 144f, _ferrumBodyScratch);
            if (_ferrumBodyScratch.Count == 0) return desired;
            return WorldCharacterBodyConflictResolver.SlideStepAroundBodies(from, desired, moverRadius, _ferrumBodyScratch, out _);
        }

        private void EnforceFerrumCharacterBodySeparation()
        {
            if (_heroActor == null) return;
            _ferrumHandleScratch.Clear();
            int heroIdx = -1;
            if (!IsHeroFlying)
            {
                heroIdx = _ferrumHandleScratch.Count;
                _ferrumHandleScratch.Add(new WorldBodyHandle(_heroActor, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, true, 1.35f));
            }
            int compIdx = -1;
            if (_danteFollowActor != null && _danteFollowActor.gameObject.activeInHierarchy)
            {
                compIdx = _ferrumHandleScratch.Count;
                _ferrumHandleScratch.Add(new WorldBodyHandle(_danteFollowActor, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ArmoredCompanionBodyRadius, true, 1.0f));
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
                _ferrumHandleScratch.Add(new WorldBodyHandle(e.Root, r, false, 0f));
            }
            CollectPlanetarySolidHandles(hp, 64f, _ferrumHandleScratch);
            if (_ferrumHandleScratch.Count < 2) return;
            WorldCharacterBodyConflictResolver.ResolveWorldOverlaps(
                _ferrumHandleScratch,
                canStep: (idx, from, to) =>
                {
                    float fy = FerrumIXWorldData.SampleWalkableFloorY(to.x, to.z, out bool ok);
                    return ok && Mathf.Abs(fy - from.y) <= 2.8f;
                },
                applyNewPos: (idx, p) =>
                {
                    float fy = FerrumIXWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                    float y = ok ? fy : p.y;
                    if (idx == heroIdx)
                    {
                        _floorY = y;
                        _heroActor.position = new Vector3(p.x, y + (_heroRig != null ? _heroRig.FootOffsetY : 0f), p.z);
                    }
                    else if (idx == compIdx)
                    {
                        _danteFollowActor.position = new Vector3(p.x, y, p.z);
                    }
                });
        }

        private void TickDanteCompanionFollowAndFire(float dt)
        {
            if (_danteFollowActor == null || _heroActor == null) return;
            Vector3 desired = _heroActor.position - _heroActor.forward * 2.4f + _heroActor.right * 1.8f;
            float gy = FerrumIXWorldData.SampleWalkableFloorY(desired.x, desired.z, out bool ok);
            desired.y = ok ? gy : _floorY;

            Vector3 dPos = _danteFollowActor.position;
            Vector3 delta = desired - dPos;
            delta.y = 0f;
            if (delta.magnitude > 1.35f)
            {
                Vector3 step = delta.normalized * Mathf.Min(delta.magnitude, HeroMoveSpeed * 1.15f * dt);
                Vector3 nextD = SlideFerrumBodyStep(_danteFollowActor, dPos, dPos + step, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ArmoredCompanionBodyRadius);
                float fy = FerrumIXWorldData.SampleWalkableFloorY(nextD.x, nextD.z, out bool okStep);
                if (okStep)
                {
                    dPos = new Vector3(nextD.x, fy, nextD.z);
                    _danteFollowActor.position = dPos;
                }
                _danteFollowActor.rotation = Quaternion.Slerp(_danteFollowActor.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), 10f * dt);
            }
            EnforceFerrumCharacterBodySeparation();
            dPos = _danteFollowActor.position;

            // Dante dispara tiros de precisão contra o alvo ativo do jogador em combate!
            _danteFireCooldown -= dt;
            if (_danteFireCooldown <= 0f)
            {
                int danteDmg = Mathf.Max(48, (_heroUnit != null ? _heroUnit.EffectiveAtk : 120) / 2);
                if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && Vector3.Distance(dPos, _selectedEnemy.Root.position) <= 22f)
                {
                    _danteFireCooldown = CombatTuning.PlayerAdjustedSeconds(2.4f);
                    Vector3 aim = (_selectedEnemy.Root.position - dPos);
                    aim.y = 0f;
                    if (aim.sqrMagnitude > 0.01f) _danteFollowActor.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up);
                    DealDamageToEnemy(_selectedEnemy, danteDmg, isCrit: false, "DANTE · TIRO CIRÚRGICO");
                }
                else if (TryFireCompanionAtPlanetaryTarget(_danteFollowActor, 22f, danteDmg, "DANTE · TIRO CIRÚRGICO"))
                {
                    _danteFireCooldown = CombatTuning.PlayerAdjustedSeconds(2.4f);
                }
            }
        }

        private void TickInteractionProximityAndPrompt(float dt)
        {
            _nearestStation = null;
            _nearestLootDrop = null;
            _nearestShrine = null;

            // 1. Prioriza coleta de loot físico 3D no chão (SOB / itens dropados de monstros e chefes)
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null && _heroActor != null)
                _nearestLootDrop = lootMgr.FindNearestCollectible(_heroActor.position, 4.2f);

            // 2. Procura estação interativa [F] mais próxima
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

            // 3. Santuários de Lore de habitat (quando não houver loot ou estação mais próxima)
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

        private void HandleStationInteraction(FerrumIXInteractableStation st)
        {
            if (st == null) return;
            switch (st.InteractKind)
            {
                case FerrumIXInteractKind.Checkpoint:
                    ActivateCheckpoint(st.InteractRefId, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt, openSaveSlotsModal: true);
                    break;

                case FerrumIXInteractKind.DanteCompanion:
                    OpenDanteRecruitmentModal();
                    break;

                case FerrumIXInteractKind.DoctorNedaDilemma:
                    OpenDoctorNedaDilemmaModal();
                    break;

                case FerrumIXInteractKind.ManometerAlpha:
                case FerrumIXInteractKind.ManometerBeta:
                case FerrumIXInteractKind.ManometerGamma:
                    HandleManometerInteraction(st.InteractKind);
                    break;

                case FerrumIXInteractKind.RefineryBlastGate:
                    HandleRefineryBlastGateInteraction();
                    break;

                case FerrumIXInteractKind.MedicStation:
                    HealSquadAtSouthDomeMedic();
                    break;

                case FerrumIXInteractKind.TreasureChest:
                case FerrumIXInteractKind.SuperChest:
                    OpenFerrumTreasureChest(st.InteractRefId, st.InteractKind == FerrumIXInteractKind.SuperChest);
                    break;

                case FerrumIXInteractKind.KineticCrystalAltar:
                    ClaimKineticCrystalFragment03();
                    break;

                case FerrumIXInteractKind.MothershipExtractionPad:
                    ReturnToMotherShipFromFerrumIX();
                    break;
            }
        }

        private void OpenDanteRecruitmentModal()
        {
            bool en = IsEnglish;
            var buttons = new List<(string, Action)>();
            if (!_progress.DanteRecruited)
            {
                buttons.Add((Tr("✦ Recrutar Dante Ferros (Engenheiro Balístico)", "✦ Recruit Dante Ferros (Ballistic Engineer)"), () =>
                {
                    _progress.DanteRecruited = true;
                    _session?.EnsureDanteFerrosInPlayerSquad();
                    ActivateDanteCompanionInField();
                    PersistProgress();
                    CloseNarrativeModal();
                    ShowToast(Tr(
                        "✦ Dante Ferros juntou-se ao Esquadrão com o Canhão Gravitacional Singular!",
                        "✦ Dante Ferros joined your squad with his Gravitational Pulse Rifle!"), 4.4f);
                }));
            }
            else
            {
                buttons.Add((Tr("Revisar Objetivo da Malha de Pressão", "Review Pressure Grid Objective"), CloseNarrativeModal));
            }
            OpenNarrativeModal(FerrumIXDialogueCatalog.GetDanteIntroTitle(en), FerrumIXDialogueCatalog.GetDanteIntroBody(en), buttons, portraitKey: "dante_ferros");
        }

        private void OpenDoctorNedaDilemmaModal()
        {
            bool en = IsEnglish;
            _progress.MetDoctorNeda = true;
            var buttons = new List<(string, Action)>();

            if (_progress.DilemmaChoice == FerrumIXDilemmaChoice.None)
            {
                if (_progress.CanChooseThirdWay)
                {
                    buttons.Add((Tr(
                        "✦ [TERCEIRA VIA] Bypass Cinético (Malha 3/3 · Salva Dra. Neda +90 Pó)",
                        "✦ [THIRD WAY] Kinetic Bypass (Pressure Grid 3/3 · Saves Dr. Neda +90 Dust)"),
                        () => ResolveSouthDomeDilemma(FerrumIXDilemmaChoice.ThirdWayKineticBypass)));
                }
                buttons.Add((Tr(
                    "[COMPAIXÃO] Provação Termodinâmica (Horda Brutal · Salva Dra. Neda +110 Pó)",
                    "[COMPASSION] Thermodynamic Trial (Brutal Horde · Saves Dr. Neda +110 Dust)"),
                    () => ResolveSouthDomeDilemma(FerrumIXDilemmaChoice.CompassionBrutalHorde)));

                buttons.Add((Tr(
                    "[ATALHO] Extração Rápida (+350 SOB · Sacrifica a Cúpula Sul)",
                    "[SHORTCUT] Fast Core Extraction (+350 SOB · Sacrifices South Dome)"),
                    () => ResolveSouthDomeDilemma(FerrumIXDilemmaChoice.ShortcutExtract)));
            }
            else
            {
                buttons.Add((Tr("Restaurar 100% HP/MP no Posto Médico", "Rest & Heal Squad (100% HP/MP)"), () =>
                {
                    CloseNarrativeModal();
                    HealSquadAtSouthDomeMedic();
                }));
            }

            // No dedicated portrait exists for Doctor Neda in CharacterPortraitCatalog / Textures/UI/Portraits/.
            OpenNarrativeModal(FerrumIXDialogueCatalog.GetDoctorNedaTitle(en), FerrumIXDialogueCatalog.GetDoctorNedaBody(_progress, en), buttons, portraitKey: "");
        }

        private void ResolveSouthDomeDilemma(FerrumIXDilemmaChoice choice)
        {
            if (_progress == null || _progress.DilemmaChoice != FerrumIXDilemmaChoice.None || choice == FerrumIXDilemmaChoice.None)
                return;
            if (choice == FerrumIXDilemmaChoice.ThirdWayKineticBypass && !_progress.CanChooseThirdWay)
            {
                ShowToast(Tr(
                    "Equalize os 3 Manômetros da Malha de Pressão antes de escolher a Terceira Via.",
                    "Equalize all 3 Pressure Grid Manometers before choosing the Third Way."), 3.8f);
                return;
            }

            _progress.DilemmaChoice = choice;
            ChapterConsequenceStance stance;
            bool canPayBonus = choice != FerrumIXDilemmaChoice.ShortcutExtract || _session?.Inventory != null;
            bool paidBonus = _session != null && canPayBonus && _session.TryMarkDilemmaRewardPaid(3);
            if (choice == FerrumIXDilemmaChoice.ShortcutExtract)
            {
                stance = ChapterConsequenceStance.ShortcutAtCost;
                if (paidBonus) _session.Inventory.Gold += 350;
            }
            else if (choice == FerrumIXDilemmaChoice.CompassionBrutalHorde)
            {
                stance = ChapterConsequenceStance.CompassionBrutalHorde;
                if (paidBonus) _session.CrystalDust += 110;
            }
            else
            {
                stance = ChapterConsequenceStance.AwakenedThirdWay;
                if (paidBonus) _session.CrystalDust += 90;
            }

            if (_session?.MainStory != null)
            {
                if (_session.MainStory.CurrentChapterIndex == 3)
                    _session.MainStory.SelectedChapterStance = stance;
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(_session.MainStory, 3, stance);
            }

            SpawnDilemmaHordeReinforcementsIfNeeded();
            if (_session?.MainStory != null && _session.MainStory.CurrentChapterIndex == 3)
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

            string shortcutSuffixPt = paidBonus ? "(+350 SOB)" : "(bônus já resgatado)";
            string shortcutSuffixEn = paidBonus ? "(+350 SOB)" : "(bonus already claimed)";
            string msg = choice == FerrumIXDilemmaChoice.ThirdWayKineticBypass
                ? Tr("✦ TERCEIRA VIA ATIVADA! Bypass Cinético salvou os 400 operários e liberou o Portão da Refinaria!",
                     "✦ THIRD WAY ACTIVATED! Kinetic Bypass saved all 400 workers and unlocked the Refinery Gate!")
                : choice == FerrumIXDilemmaChoice.CompassionBrutalHorde
                    ? Tr("PROVAÇÃO TERMODINÂMICA! Cúpula Sul evacuada — horda de reforço detectada na Refinaria!",
                         "THERMODYNAMIC TRIAL! South Dome evacuated — reinforcement horde detected at the Refinery!")
                    : Tr($"ATALHO ESCOLHIDO {shortcutSuffixPt}. O bloqueio da Refinaria foi forçado.",
                         $"SHORTCUT CHOSEN {shortcutSuffixEn}. The Refinery blockade has been forced open.");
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
            if (_progress.DilemmaChoice == FerrumIXDilemmaChoice.None) return;
            if (_session.MainStory.CurrentChapterIndex != 3 || _session.MainStory.ChapterHordeCleared) return;
            if (_progress.DilemmaChoice == FerrumIXDilemmaChoice.ThirdWayKineticBypass)
            {
                if (!HasAliveDilemmaWaveEnemies())
                    _session.MainStory.ChapterHordeCleared = true;
                return;
            }
            if (_progress.DilemmaChoice == FerrumIXDilemmaChoice.CompassionBrutalHorde
                && _dilemmaHordeSpawned
                && HasAnySpawnedDilemmaWaveEnemy()
                && !HasAliveDilemmaWaveEnemies())
            {
                _session.MainStory.ChapterHordeCleared = true;
                ShowToast(Tr(
                    "Horda do dilema derrotada! Provação concluída — o Cristal Cinético poderá ser reivindicado após o chefe.",
                    "Dilemma horde cleared! Trial complete — the Kinetic Crystal can be claimed after defeating the boss."), 4.4f);
                _questTracker?.Refresh(_session);
            }
        }

        private readonly FerrumManometerEnigma _manometerEnigma = new FerrumManometerEnigma();

        private void HydrateManometerEnigmaFromProgress()
        {
            if (_progress == null) return;
            bool flagSolved = _session != null && _session.IsPhaseEnigmaSolved(FerrumManometerEnigma.SolvedFlagId);
            if (flagSolved && !_progress.PressureGridSolved)
            {
                _progress.ManometerAlphaEqualized = true;
                _progress.ManometerBetaEqualized = true;
                _progress.ManometerGammaEqualized = true;
            }
            else if (_progress.PressureGridSolved && _session != null && !flagSolved)
            {
                _session.MarkPhaseEnigmaSolved(FerrumManometerEnigma.SolvedFlagId);
            }
            _manometerEnigma.RestoreFromProgress(_progress);
            _progress.ManometerAlphaEqualized = _manometerEnigma.IsValveLocked(0);
            _progress.ManometerBetaEqualized = _manometerEnigma.IsValveLocked(1);
            _progress.ManometerGammaEqualized = _manometerEnigma.IsValveLocked(2);
        }

        private void HandleManometerInteraction(FerrumIXInteractKind kind)
        {
            if (_progress.PressureGridSolved || (_session != null && _session.IsPhaseEnigmaSolved(FerrumManometerEnigma.SolvedFlagId)))
            {
                ShowToast(Tr("A malha de pressão já está equalizada em 60/60/60 bar.", "The pressure grid is already equalized at 60/60/60 bar."), 2.8f);
                return;
            }

            int valveIdx = kind == FerrumIXInteractKind.ManometerAlpha ? 0
                : (kind == FerrumIXInteractKind.ManometerBeta ? 1 : 2);

            bool ok = _manometerEnigma.TryApplyValveStep(valveIdx);
            _progress.ManometerAlphaEqualized = _manometerEnigma.IsValveLocked(0);
            _progress.ManometerBetaEqualized = _manometerEnigma.IsValveLocked(1);
            _progress.ManometerGammaEqualized = _manometerEnigma.IsValveLocked(2);

            UpdateManometerBeaconColor(FerrumIXInteractKind.ManometerAlpha, _progress.ManometerAlphaEqualized);
            UpdateManometerBeaconColor(FerrumIXInteractKind.ManometerBeta, _progress.ManometerBetaEqualized);
            UpdateManometerBeaconColor(FerrumIXInteractKind.ManometerGamma, _progress.ManometerGammaEqualized);

            if (_manometerEnigma.IsSolved)
            {
                _session?.MarkPhaseEnigmaSolved(FerrumManometerEnigma.SolvedFlagId);
            }
            PersistProgress();

            if (!ok)
            {
                ShowToast(Tr(_manometerEnigma.CurrentHint), 4.6f);
                return;
            }

            string toast = Tr(_manometerEnigma.CurrentHint);
            if (_progress.PressureGridSolved)
            {
                toast += Tr(
                    " · MALHA DE PRESSÃO EQUALIZADA! Fale com Dra. Neda para a Terceira Via ou destrave o Portão!",
                    " · PRESSURE GRID SOLVED! Return to Dr. Neda for the Third Way or breach the Refinery Gate!");
            }
            ShowToast(toast, 4.8f);
        }

        private void HandleRefineryBlastGateInteraction()
        {
            if (_progress.RefineryGateOpened)
            {
                ShowToast(Tr("O Portão Blindado da Refinaria já está aberto.", "The Refinery Blast Gate is already open."), 2.4f);
                return;
            }

            if (!_progress.CanOpenRefineryGate)
            {
                ShowToast(Tr(
                    $"Portão da Refinaria selado! Equalize os 3 Manômetros ({_progress.ManometersEqualizedCount}/3 Nordeste) ou decida o Dilema na Cúpula Sul (Sudoeste).",
                    $"Refinery Gate sealed! Equalize the 3 Manometers ({_progress.ManometersEqualizedCount}/3 Northeast) or decide the South Dome Dilemma (Southwest)."), 4.4f);
                return;
            }

            _progress.RefineryGateOpened = true;
            SetBlastGateVisualOpen(true);
            PersistProgress();
            ShowToast(Tr(
                "✦ PORTÃO BLINDADO DA REFINARIA DESTRAVADO! Destrua o Andarilho de Cerco e enfrente o General Kargos!",
                "✦ REFINERY BLAST GATE UNLOCKED! Destroy the Siege Walker and confront General Kargos!"), 4.5f);
        }

        private void HealSquadAtSouthDomeMedic()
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
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, _heroUnit != null ? _heroUnit.MaxHp : 500, DamagePopupKind.Heal);
            _unifiedCompactHud?.Refresh(_session);
            ShowToast(Tr("✦ Posto Médico da Cúpula Sul: 100% de HP e MP restaurados!", "✦ South Dome Medical Pod: 100% HP & MP restored!"), 3.2f);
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
                    float gy = FerrumIXWorldData.SampleWalkableFloorY(pt.x, pt.z, out bool ok);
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

        private void OpenFerrumTreasureChest(string chestId, bool isSuper)
        {
            if (string.IsNullOrEmpty(chestId) || _progress.OpenedChests.Contains(chestId)) return;
            _progress.OpenedChests.Add(chestId);
            if (_world != null && _world.ChestRoots.TryGetValue(chestId, out var go) && go != null)
                go.SetActive(false);

            var chestKind = isSuper ? TreasureChestKind.Super : TreasureChestKind.Common;
            var rng = new System.Random(chestId.GetHashCode() ^ System.Environment.TickCount);
            var res = TreasureChestCatalog.RollChestContents(
                chestId,
                FerrumIXIds.SpacePlanetId,
                rng,
                planetDangerLevel: 2,
                chestKind: chestKind,
                displayName: isSuper ? "Super Baú do Cofre da Refinaria" : "Baú de Suprimentos de Ferrum-IX");

            _session?.TreasureChests?.MarkOpened(chestId, res != null && res.IsJackpot, chestKind);

            int gold = res != null ? res.GoldEarned : (isSuper ? 420 : 180);
            int dust = res != null ? res.CrystalDustEarned : 0;
            var itemNames = new List<string>();
            bool droppedOverflow = false;
            Vector3 dropPos = _heroActor != null ? _heroActor.position : new Vector3(FerrumIXWorldData.DefaultSpawnX, _floorY, FerrumIXWorldData.DefaultSpawnZ);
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

            string itemsSummary = itemNames.Count > 0 ? string.Join(", ", itemNames) : "Suprimentos de Ferrum-IX";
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

        private void ClaimKineticCrystalFragment03()
        {
            if (!_progress.KargosDefeated)
            {
                ShowToast(Tr("Derrote o General Blindado Kargos primeiro!", "Defeat Armored General Kargos first!"), 3.0f);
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
            if (_progress.KineticCrystalClaimed) return;

            _progress.KineticCrystalClaimed = true;
            _progress.Chapter03Completed = true;
            if (_world?.KineticCrystalAltarRoot != null)
                _world.KineticCrystalAltarRoot.SetActive(false);

            if (_session != null)
            {
                if (_session.MainStory != null && _session.MainStory.CurrentChapterIndex == 3 && _progress.DilemmaChoice != FerrumIXDilemmaChoice.None)
                    _session.MainStory.ChapterHordeCleared = true;
                _session.CompleteChapter03FerrumIX(out _);
                if (_session.Journey == null || (!_session.Journey.CosmicAct04Completed && !_session.Journey.Chapter04Completed))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act4Id;
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);

            bool en = IsEnglish;
            var buttons = new List<(string, Action)>
            {
                (Tr("✦ Retornar à Nave-Mãe Planetária (Próx.: Cap. IV Nó-Zero)", "✦ Return to Planetary Mothership (Next: Ch. IV Node-Zero)"), ReturnToMotherShipFromFerrumIX),
                (Tr("Continuar Explorando Ferrum-IX", "Continue Exploring Ferrum-IX"), CloseNarrativeModal)
            };
            OpenNarrativeModal(FerrumIXDialogueCatalog.GetChapterVictoryTitle(en), FerrumIXDialogueCatalog.GetChapterVictoryBody(_progress, en), buttons, portraitKey: "dante_ferros");
        }

        private static readonly string[] CheckpointPriorityOrder =
        {
            FerrumIXIds.Checkpoint03Refinery,
            FerrumIXIds.Checkpoint02SouthDome,
            FerrumIXWorldData.Checkpoint05PressureGridId,
            FerrumIXWorldData.Checkpoint04AshDesertId,
            FerrumIXIds.Checkpoint01Platform
        };

        private void ResolveLastActivatedCheckpointPosition(out float rx, out float rz)
        {
            rx = FerrumIXWorldData.DefaultSpawnX;
            rz = FerrumIXWorldData.DefaultSpawnZ;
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
                if (st == null || st.InteractKind != FerrumIXInteractKind.Checkpoint) continue;
                if (!string.Equals(st.InteractRefId, chosenId, StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 candidate = st.transform.position + new Vector3(2.8f, 0f, 0f);
                FerrumIXWorldData.SampleWalkableFloorY(candidate.x, candidate.z, out bool ok);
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

            // Consolida XP da sessão + cura completa + salva checkpoint real!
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
            float px = _heroActor != null ? _heroActor.position.x : FerrumIXWorldData.DefaultSpawnX;
            float pz = _heroActor != null ? _heroActor.position.z : FerrumIXWorldData.DefaultSpawnZ;
            float pyaw = _heroActor != null ? _heroActor.eulerAngles.y : 0f;

            _session.ActivateAndPersistCheckpoint(cpId, label, FerrumIXIds.SceneName, out int savedSlot, px, pz, pyaw);
            _unifiedCompactHud?.Refresh(_session);

            string xpNote = consolidatedXp > 0L
                ? Tr($" (+{consolidatedXp:N0} XP consolidado)", $" (+{consolidatedXp:N0} XP consolidated)")
                : "";
            ShowToast(savedSlot > 0
                ? Tr($"✦ Checkpoint Salvo no Slot {savedSlot}{xpNote}!", $"✦ Checkpoint Saved to Slot {savedSlot}{xpNote}!")
                : Tr($"✦ Checkpoint Salvo em Ferrum-IX{xpNote}!", $"✦ Checkpoint Saved on Ferrum-IX{xpNote}!"), 3.8f);

            if (openSaveSlotsModal && _saveSlotsModal != null)
                _saveSlotsModal.Open(_session, label, () => ShowToast(Tr($"Save sincronizado em {label}.", $"Save synced at {label}.")));
        }

        internal void CollectCheckpointFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (into == null || _world == null) return;
            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || st.InteractKind != FerrumIXInteractKind.Checkpoint) continue;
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
                if (st == null || st.InteractKind != FerrumIXInteractKind.Checkpoint) continue;
                if (!string.Equals(st.InteractRefId, checkpointId, StringComparison.OrdinalIgnoreCase)) continue;

                Vector3 tp = st.transform.position + new Vector3(2.8f, 0f, 0f);
                float fy = FerrumIXWorldData.SampleWalkableFloorY(tp.x, tp.z, out bool ok);
                if (!ok)
                {
                    tp = st.transform.position;
                    fy = FerrumIXWorldData.SampleWalkableFloorY(tp.x, tp.z, out _);
                }
                _floorY = fy;
                _heroActor.position = new Vector3(tp.x, fy + (_heroRig != null ? _heroRig.FootOffsetY : 0f), tp.z);
                if (_danteFollowActor != null)
                    _danteFollowActor.position = new Vector3(tp.x - 1.8f, fy, tp.z - 1.5f);
                ClearMapWalkTarget(clearMoveTarget: true);
                _habitatDirector?.ForceEvaluateNow(snapFog: false);
                ShowToast(Tr(
                    $"[VIAGEM RÁPIDA] {st.DisplayNamePt}",
                    $"[FAST TRAVEL] {st.DisplayNameEn}"), 3.0f);
                return true;
            }
            return false;
        }

        public void ReturnToMotherShipFromFerrumIX()
        {
            ClearMapWalkTarget(clearMoveTarget: true);
            PersistProgress();
            if (_session != null)
            {
                if (_progress != null && (_progress.Chapter03Completed || _progress.KineticCrystalClaimed)
                    && (_session.Journey == null || (!_session.Journey.CosmicAct04Completed && !_session.Journey.Chapter04Completed)))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act4Id;
                _session.EnterMotherShipDeck(PlanetDiscover.Core.World.MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private void PersistProgress()
        {
            if (_session != null && _progress != null)
                _session.SaveFerrumIXProgress(_progress.ToSaveString());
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
            var z = FerrumIXWorldData.ClassifyZone(_heroActor.position.x, _heroActor.position.z);
            if (z != CurrentZone)
            {
                CurrentZone = z;
                if (_zoneBannerText != null)
                    _zoneBannerText.text = $"FERRUM-IX · {FerrumIXWorldData.GetZoneDisplayName(z, IsEnglish).ToUpperInvariant()}";
            }
        }

        private void BuildOverlayHudAndModal()
        {
            var canvasGo = new GameObject("FerrumIX_HudCanvas");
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
            brt.sizeDelta = new Vector2(540f, 38f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.88f, 0.56f), Vector2.zero, new Vector2(520f, 32f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = $"FERRUM-IX · {FerrumIXWorldData.GetZoneDisplayName(CurrentZone, IsEnglish).ToUpperInvariant()}";

            // Toast cósmico
            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.86f);
            trt.anchorMax = new Vector2(0.5f, 0.86f);
            trt.anchoredPosition = Vector2.zero;
            trt.sizeDelta = new Vector2(760f, 44f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.94f, 0.72f), Vector2.zero, new Vector2(720f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);

            // Modal Narrativo / Dilema Cósmico Ornamentado AAA
            _narrativeModalPanel = new GameObject("FerrumIX_NarrativeModal", typeof(RectTransform));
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
                new Color(1.00f, 0.88f, 0.52f), Vector2.zero, new Vector2(740f, 44f));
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
            UIInputBlocker.SetModalOpen("ferrum_ix_modal", true);
            modal.ShowInteractiveDialogue(
                speaker: title,
                portraitKey: portraitKey ?? "",
                body: body,
                choices: buttons,
                onClose: () =>
                {
                    _narrativeModalOpen = false;
                    UIInputBlocker.SetModalOpen("ferrum_ix_modal", false);
                },
                closeLabel: Tr("Fechar [ESC]", "Close [ESC]"));
        }

        private void CloseNarrativeModal()
        {
            if (_unifiedDialogueModal != null && _unifiedDialogueModal.IsOpen) _unifiedDialogueModal.Close();
            if (_narrativeModalPanel != null) _narrativeModalPanel.SetActive(false);
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("ferrum_ix_modal", false);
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
