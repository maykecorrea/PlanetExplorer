using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.MiragemDeVidro
{
    /// <summary>
    /// Controlador Runtime AAA da <b>5ª Fase — Capítulo V: Miragem de Vidro ("Oráculo Silencioso · O Cirurgião das Certezas")</b>
    /// (<c>Scene_MiragemDeVidro.unity</c>):
    /// - Constrói o deserto vitrificado solar-turquesa e o mosteiro de mármore branco/ouro 2000m × 2000m via <see cref="MiragemWorldBuilder"/>
    ///   (4 Zonas: 05a Ponte de Correntes → 05b Pátio do Tabuleiro → 05c Cripta Branca → 05d Labirinto Psíquico);
    /// - Recrutamento e combate acompanhado de <b>Lucien Vey (Inquisidor Psiônico)</b> com sua Rapieira Neural única;
    /// - Enigma integrado <b>O Xadrez da Causalidade Invertida</b> (3 Peças: Torre, Bispo e Rei) + <b>Dilema Moral do Noviço Cego Elien</b> (3 vias);
    /// - Combate em tempo real com monstros progressivos (Lv. 54 → 68), Mini-Boss <b>Esfinge de Vidro da Miragem</b> (Lv. 65)
    ///   e Chefe Final <b>Parasita Psíquico da Noite Eterna</b> (Lv. 68 · 3 fases + drop <c>boss_coroa_oraculo_miragem</c>);
    /// - Conquista do <b>Fragmento 5/7 — Cristal do Futuro</b> + HUD Unificado AAA, Minimapa Holográfico,
    ///   Crônicas de ANU, Chat Global, Rádio Cósmica (<c>bgm_miragem_vidro</c>) e 100% conformidade com <see cref="InteractableVisualGuard"/>.
    /// </summary>
    public sealed partial class MiragemRuntimeController : MonoBehaviour
    {
        public static string ReturnSceneName = "PlanetDiscover";

        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 20f;
        public float OrbitDistanceMeters = 10.4f;

        public MiragemZoneId CurrentZone { get; private set; } = MiragemZoneId.Zone05a_PonteDeCorrentes;
        public Transform HeroTransform => _heroActor;
        public Transform LucienTransform => _lucienFollowActor;
        public MiragemProgress Progress => _progress;
        public MiragemBuiltWorld BuiltWorld => _world;

        private GameSession _session;
        private CombatUnitState _heroUnit;
        private MiragemProgress _progress;
        private MiragemBuiltWorld _world;

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private float _jumpVelY;
        private bool _grounded = true;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        // Auto-movimento por clique/duplo-clique no solo ou mapa [M]
        private bool _hasMoveTarget;
        private Vector3 _moveTargetPos;
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>(64);
        private int _mapWalkPathIndex;
        private bool _hasMapWalkTarget;
        private float _mapWalkDestX;
        private float _mapWalkDestZ;
        private Vector3 _mapWalkCurrentWaypoint;
        private Vector3 _mapWalkLastHeroPos;
        private float _mapWalkStuckTimer;

        // Lucien Vey acompanhando em campo após recrutamento
        private Transform _lucienFollowActor;
        private float _lucienStrikeCooldown;

        // Proximidade [F] & Modais Cósmicos Ornamentados AAA
        private MiragemInteractableStation _nearestStation;
        private HabitatLoreShrineStation _nearestShrine;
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
        private float _mirageHazardTick;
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
            MainCamera.farClipPlane = Mathf.Max(
                MainCamera.farClipPlane,
                Mathf.Max(6400f, PlanetDiscover.Core.World.EndlessHorizonVistaRules.MinFarClipMeters));
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            MainCamera.backgroundColor = new Color(0.05f, 0.14f, 0.22f, 1f);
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

            _progress = MiragemProgress.FromSaveString(_session.MiragemProgressSerialized);
            HydrateChessEnigmaFromProgress();
            _session.CurrentSaveSceneName = MiragemIds.SceneName;
            _session.CurrentSaveLocationLabel = "Miragem de Vidro — 05a Ponte de Correntes";
            _session.NotifyWorldPlanetVisited(MiragemIds.SpacePlanetId);

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                _heroUnit = _session.PlayerSquad[0];
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
                if (_heroUnit.CurrentHp <= 0) _heroUnit.CurrentHp = _heroUnit.MaxHp;
            }

            // 1. Constrói o mundo 3D completo de Miragem de Vidro (2000m×2000m, 4 zonas, tabuleiro 8x8, correntes, armilares e 89 slots)
            var builder = new MiragemWorldBuilder();
            _world = builder.Build(transform);
            WireSkyFaunaAnimations();

            // 2. Spawna o Heroi no ponto inicial (ou pose restaurada do save)
            SpawnHeroAtStartOrSavedPose();

            // 2b. Inicializa Diretor de Habitats (7 habitats, 6 santuarios de lore, fog lerp e recompensas)
            if (_world?.HabitatDirector != null)
            {
                var shrinesHost = new GameObject("MiragemDeVidro_LoreShrines");
                shrinesHost.transform.SetParent(_world.WorldRoot.transform, false);
                _world.HabitatDirector.Initialize(
                    _session,
                    MiragemIds.SpacePlanetId,
                    MiragemWorldData.GetPlanetaryHabitats(),
                    MiragemWorldData.GetLoreShrines(),
                    () => _heroActor != null ? _heroActor.position : new Vector3(MiragemWorldData.DefaultSpawnX, 0f, MiragemWorldData.DefaultSpawnZ),
                    (msg, dur) => ShowToast(msg, dur),
                    IsEnglish,
                    shrinesHost.transform,
                    (x, z) => MiragemWorldData.SampleWalkableFloorY(x, z, out _));
            }

            // 3. Spawna os monstros progressivos (Lv. 54 -> 68), Mini-Boss Esfinge e Chefe Final Parasita Psíquico
            SpawnAllMiragemEnemies();
            SpawnDilemmaHordeReinforcementsIfNeeded();
            InitializePlanetaryMonsters();

            // 4. Sincroniza estado visual salvo (peças do xadrez, selo do ponto cego, baús, checkpoints, cristal e Lucien)
            ApplySavedWorldVisualState();

            // 5. Monta HUD Unificado AAA, Minimapa, Crônicas, Dock, Chat, Rádio e Modais Cósmicos
            BuildOverlayHudAndModal();
            EnsureUnifiedMiragemHudAndSystems();

            // 6. Auto-save obrigatório na 1ª entrada no planeta + LiveWorldPoseSync para F5/Checkpoints
            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    MiragemIds.SpacePlanetId,
                    "Miragem de Vidro · 05a Ponte de Correntes",
                    MiragemIds.SceneName,
                    out _);
            }

            // 7. Trava obrigatória de visual 3D em runtime (docs/INTERACTABLE_VISUAL_GUARD.md)
            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "MiragemDeVidro");

            if (!_progress.IntroSeen && Application.isPlaying)
            {
                _progress.IntroSeen = true;
                PersistProgress();
                ShowToast(Tr(
                    "✦ Bem-vindo à Miragem de Vidro (Cap. V)! Fale com Lucien Vey [F] na Ponte de Correntes.",
                    "✦ Welcome to Glass Mirage (Ch. V)! Speak with Lucien Vey [F] on the Chain Bridge Pier."), 4.6f);
            }
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(
                _heroActor.position.x,
                _heroActor.position.z,
                _heroActor.eulerAngles.y,
                MiragemIds.SceneName);
            targetSession.CurrentSaveLocationLabel = $"Miragem de Vidro · {MiragemWorldData.GetZoneDisplayName(CurrentZone)}";
            if (_progress != null)
                targetSession.SaveMiragemProgress(_progress.ToSaveString());
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private void OnDisable()
        {
            ClearMoveAndMapWalkTarget();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("miragem_vidro_modal", false);
            HidePlanetaryMonstersOverlay();
            HideLegacyTargetAndOverheadUi();
        }

        private void OnDestroy()
        {
            ClearMoveAndMapWalkTarget();
            _smartOccluderFader.RestoreAll();
            DisposePlanetaryMonsters();
            _combatService?.Dispose();
            CleanupUnifiedMiragemHudSubscriptions();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("miragem_vidro_modal", false);
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
        }

        private void Update()
        {
            if (_world == null || _heroActor == null) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            TickAmbientWorldVfx(dt);
            TickToast(dt);
            PollGlobalShortcutsInMiragem();

            if (IsHeroDeadOrRewinding())
                ClearMoveAndMapWalkTarget();
            else
                SyncMapWalkStateWithExternalOverrides();

            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput(dt);
                TickHeroLocomotionAndGroundClick(dt);
                TickLucienCompanionFollowAndStrike(dt);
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
            float sx = MiragemWorldData.DefaultSpawnX;
            float sz = MiragemWorldData.DefaultSpawnZ;
            float syaw = 0f;

            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                bool sceneMatches = string.IsNullOrEmpty(_session.CurrentSaveSceneName)
                    || string.Equals(_session.CurrentSaveSceneName, MiragemIds.SceneName, StringComparison.OrdinalIgnoreCase);
                if (sceneMatches && (Mathf.Abs(_session.HeroWorldX) > 0.01f || Mathf.Abs(_session.HeroWorldZ) > 0.01f))
                {
                    float candidateY = MiragemWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool ok);
                    if (ok)
                    {
                        sx = _session.HeroWorldX;
                        sz = _session.HeroWorldZ;
                        syaw = _session.HeroYawDegrees;
                        _floorY = candidateY;
                    }
                }
            }

            _floorY = MiragemWorldData.SampleWalkableFloorY(sx, sz, out _);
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
                _heroActor.name = "Hero_MiragemDeVidro";
                _heroActor.position = new Vector3(sx, _floorY + _heroRig.FootOffsetY, sz);
                _heroActor.rotation = Quaternion.Euler(0f, syaw, 0f);
                if (_heroUnit != null)
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, _heroUnit, _session?.Avatar);
            }
            else
            {
                var fb = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_MiragemDeVidro";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }

            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, "Scene_MiragemDeVidro");
        }

        private void ApplySavedWorldVisualState()
        {
            if (_world == null || _progress == null) return;

            UpdateChessBeaconColor(MiragemInteractKind.ChessRook, _progress.ChessRookInverted);
            UpdateChessBeaconColor(MiragemInteractKind.ChessBishop, _progress.ChessBishopInverted);
            UpdateChessBeaconColor(MiragemInteractKind.ChessKing, _progress.ChessKingInverted);

            if (_progress.LabyrinthSealOpened)
                SetBlindSpotSealVisualOpen(true);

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

            if (_world.FutureCrystalAltarRoot != null)
                _world.FutureCrystalAltarRoot.SetActive(_progress.ParasiteBossDefeated && !_progress.CrystalClaimed);

            if (_progress.LucienRecruited)
                ActivateLucienCompanionInField();
        }

        private void UpdateChessBeaconColor(MiragemInteractKind kind, bool inverted)
        {
            if (_world == null || !_world.ChessBeacons.TryGetValue(kind, out var mr) || mr == null || mr.sharedMaterial == null)
                return;
            Color col = inverted ? new Color(0.20f, 0.96f, 0.88f, 1f) : new Color(0.76f, 0.24f, 1.00f, 1f);
            if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", col);
            if (mr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                mr.sharedMaterial.EnableKeyword("_EMISSION");
                mr.sharedMaterial.SetColor("_EmissionColor", col * 2.8f);
            }
        }

        private void SetBlindSpotSealVisualOpen(bool open)
        {
            if (_world?.BlindSpotSealEnergyBarrier != null)
                _world.BlindSpotSealEnergyBarrier.SetActive(!open);
        }

        private void ActivateLucienCompanionInField()
        {
            if (_world?.LucienNpcRoot != null)
                _world.LucienNpcRoot.SetActive(false); // Lucien sai do posto estático e acompanha o herói!

            if (_lucienFollowActor != null) return;
            var lucienPrefab = Resources.Load<GameObject>("Models/Characters/Legendaries/Legendary_04_LucienVey");
            if (lucienPrefab == null) return;

            Vector3 pos = _heroActor != null ? _heroActor.position + new Vector3(2.2f, 0f, -1.8f) : new Vector3(MiragemWorldData.DefaultSpawnX + 2f, 0f, MiragemWorldData.DefaultSpawnZ + 2f);
            var go = Instantiate(lucienPrefab);
            go.name = "Companion_LucienVey";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            go.transform.position = pos;
            _lucienFollowActor = go.transform;
        }

        private void WireSkyFaunaAnimations()
        {
            if (_world == null || _world.SkyFauna.Count == 0) return;

            const string mantaPath = "Models/AureaNexo/Fauna/fauna_ether_manta_ray";
            const string owlPath = "Models/AureaNexo/Fauna/fauna_prism_imperial_owl";
            bool mantaPrefabExists = Resources.Load<GameObject>(mantaPath) != null;

            for (int i = 0; i < _world.SkyFauna.Count; i++)
            {
                var f = _world.SkyFauna[i];
                if (f.Creature == null) continue;

                var faunaGo = f.Creature.gameObject;
                string resourcePath = mantaPrefabExists ? mantaPath : owlPath;
                if (faunaGo.name.IndexOf("owl", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    resourcePath = owlPath;
                }
                else if (mantaPrefabExists)
                {
                    var anim = faunaGo.GetComponentInChildren<Animator>(true);
                    if (anim != null && anim.name.IndexOf("owl", StringComparison.OrdinalIgnoreCase) >= 0)
                        resourcePath = owlPath;
                }

                float phaseSeed = Mathf.Repeat(i * 0.618034f + Mathf.Abs(f.Angle) * 0.17f, 1f) * 7.5f;
                float speedMultiplier = 0.90f + Mathf.Repeat(i * 0.381966f, 1f) * 0.24f;
                AureaNexoFaunaClipPlayer.AttachLoop(faunaGo, resourcePath, "Fly", phaseSeed, speedMultiplier);
            }
        }

        private void TickAmbientWorldVfx(float dt)
        {
            if (_world == null) return;
            float t = Time.time;

            for (int i = 0; i < _world.SkyArmillaryRings.Count; i++)
            {
                var ring = _world.SkyArmillaryRings[i];
                if (ring != null)
                    ring.Rotate(Vector3.up, (i % 2 == 0 ? 7.5f : -5.8f) * dt, Space.Self);
            }

            if (_world.GiantGlassPrism != null)
            {
                var p = _world.GiantGlassPrism.position;
                _world.GiantGlassPrism.position = new Vector3(p.x, 92f + Mathf.Sin(t * 0.55f) * 3.2f, p.z);
                _world.GiantGlassPrism.Rotate(Vector3.up, 2.2f * dt, Space.World);
            }

            // Skeletal Fly clip looping is attached once in WireSkyFaunaAnimations() via AureaNexoFaunaClipPlayer.
            for (int i = 0; i < _world.SkyFauna.Count; i++)
            {
                var f = _world.SkyFauna[i];
                if (f.Creature == null) continue;
                float a = f.Angle + t * f.Speed;
                float x = Mathf.Cos(a) * f.Radius;
                float z = Mathf.Sin(a) * f.Radius;
                f.Creature.position = new Vector3(x, f.Height + Mathf.Sin(t * 0.85f + i) * 2.1f, z);
                Vector3 tan = new Vector3(-Mathf.Sin(a) * Mathf.Sign(f.Speed), 0f, Mathf.Cos(a) * Mathf.Sign(f.Speed));
                if (tan.sqrMagnitude > 0.001f)
                    f.Creature.rotation = Quaternion.LookRotation(tan, Vector3.up);
            }

            for (int i = 0; i < _world.AnimatedMirrorMaterials.Count; i++)
            {
                var m = _world.AnimatedMirrorMaterials[i];
                if (m != null && m.HasProperty("_BaseMap"))
                    m.SetTextureOffset("_BaseMap", new Vector2(t * 0.014f * (i == 0 ? 1f : -1.5f), t * 0.009f));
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

        private bool IsMiragemSealOrArenaBlocked(Vector3 cur, float candX, float candZ)
        {
            if (_progress != null && _progress.LabyrinthSealOpened) return false;
            if (MiragemWorldData.IsBlockedByBlindSpotSeal(false, cur.x, cur.z, candX, candZ))
                return true;
            float sealedRadius = MiragemWorldData.ArenaRadius + 2f;
            float curDx = cur.x - MiragemWorldData.ArenaCenterX;
            float curDz = cur.z - MiragemWorldData.ArenaCenterZ;
            float candDx = candX - MiragemWorldData.ArenaCenterX;
            float candDz = candZ - MiragemWorldData.ArenaCenterZ;
            return (curDx * curDx + curDz * curDz) >= sealedRadius * sealedRadius
                && (candDx * candDx + candDz * candDz) < sealedRadius * sealedRadius;
        }

        private bool TryStepMiragemCandidate(Vector3 cur, float candX, float candZ, out float nextFloorY, bool isFlight = false)
        {
            bool sealBlocked = isFlight
                ? IsMiragemSealOrArenaBlocked(cur, candX, candZ)
                : MiragemWorldData.IsBlockedByBlindSpotSeal(_progress != null && _progress.LabyrinthSealOpened, cur.x, cur.z, candX, candZ);
            if (sealBlocked) { nextFloorY = _floorY; return false; }
            if (isFlight)
            {
                if (Mathf.Abs(candX) > MiragemWorldData.HalfExtentMeters || Mathf.Abs(candZ) > MiragemWorldData.HalfExtentMeters)
                {
                    nextFloorY = _floorY;
                    return false;
                }
                float sampledY = MiragemWorldData.SampleWalkableFloorY(candX, candZ, out bool flightWalkable);
                nextFloorY = flightWalkable ? sampledY : Mathf.Max(0f, sampledY);
                return true;
            }
            nextFloorY = MiragemWorldData.SampleWalkableFloorY(candX, candZ, out bool nextWalkable);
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

        private const float MapWalkIntermediateReachMeters = 2.25f;
        private const float MapWalkStuckTimeoutSeconds = 1.25f;

        private bool IsHeroDeadOrRewinding()
        {
            return _isRewindingDeath || (_heroUnit != null && _heroUnit.CurrentHp <= 0);
        }

        private void ClearMapWalkPathOnly()
        {
            _mapWalkPath.Clear();
            _mapWalkPathIndex = 0;
            _hasMapWalkTarget = false;
            _mapWalkDestX = 0f;
            _mapWalkDestZ = 0f;
            _mapWalkCurrentWaypoint = Vector3.zero;
            _mapWalkStuckTimer = 0f;
        }

        private void ClearMoveAndMapWalkTarget()
        {
            _hasMoveTarget = false;
            ClearMapWalkPathOnly();
        }

        private void SyncMapWalkStateWithExternalOverrides()
        {
            if (!_hasMapWalkTarget) return;
            if (!_hasMoveTarget || IsHeroDeadOrRewinding() || _heroActor == null)
            {
                ClearMapWalkPathOnly();
                return;
            }
            if ((_moveTargetPos - _mapWalkCurrentWaypoint).sqrMagnitude > 1e-4f)
            {
                // Ground click or combat auto-chase took ownership of _moveTargetPos.
                ClearMapWalkPathOnly();
            }
        }

        internal bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            // Do NOT reject on MenuOpenState.BigMapOpen: KharDunHudMinimap invokes this right before closing [M].
            if (_heroActor == null
                || IsHeroDeadOrRewinding()
                || _narrativeModalOpen
                || (_saveSlotsModal != null && _saveSlotsModal.IsOpen)
                || UIInputBlocker.IsModalOpen)
            {
                return false;
            }

            WalkGridNavGraph nav = _minimapSource != null ? _minimapSource.Nav : null;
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
                ClearMoveAndMapWalkTarget();
                return true;
            }

            _mapWalkPath.Clear();
            bool hasPath = nav.FindPathWorld(
                heroPos.x,
                heroPos.z,
                rx,
                rz,
                _mapWalkPath,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells) && _mapWalkPath.Count > 0;

            float destY = MiragemWorldData.SampleWalkableFloorY(rx, rz, out _);
            if (!hasPath)
            {
                _mapWalkPath.Clear();
                _mapWalkPath.Add(new NavPoint(rx, destY, rz, 0, 0));
            }
            else
            {
                NavPoint lastPt = _mapWalkPath[_mapWalkPath.Count - 1];
                if (!MapDoubleClickWalkRules.HasArrivedXZ(lastPt.X, lastPt.Z, rx, rz, 0.2f))
                {
                    _mapWalkPath.Add(new NavPoint(rx, destY, rz, 0, 0));
                }
                else
                {
                    rx = lastPt.X;
                    rz = lastPt.Z;
                }
            }

            _mapWalkPathIndex = _mapWalkPath.Count > 1 ? 1 : 0;
            while (_mapWalkPathIndex < _mapWalkPath.Count - 1)
            {
                NavPoint wp = _mapWalkPath[_mapWalkPathIndex];
                if (MapDoubleClickWalkRules.HasArrivedXZ(heroPos.x, heroPos.z, wp.X, wp.Z, MapWalkIntermediateReachMeters))
                    _mapWalkPathIndex++;
                else
                    break;
            }

            _mapWalkDestX = rx;
            _mapWalkDestZ = rz;
            _hasMapWalkTarget = true;
            _mapWalkLastHeroPos = heroPos;
            _mapWalkStuckTimer = 0f;

            NavPoint activeWp = _mapWalkPath[_mapWalkPathIndex];
            float wpY = MiragemWorldData.SampleWalkableFloorY(activeWp.X, activeWp.Z, out bool wpOk);
            _mapWalkCurrentWaypoint = new Vector3(activeWp.X, wpOk ? wpY : destY, activeWp.Z);
            _moveTargetPos = _mapWalkCurrentWaypoint;
            _hasMoveTarget = true;
            _combatService?.CancelJackpotChase();
            return true;
        }

        internal bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            worldX = 0f;
            worldZ = 0f;
            SyncMapWalkStateWithExternalOverrides();
            if (!_hasMoveTarget || IsHeroDeadOrRewinding() || _heroActor == null)
            {
                if (_hasMapWalkTarget) ClearMapWalkPathOnly();
                return false;
            }
            if (!_hasMapWalkTarget)
                return false;
            worldX = _mapWalkDestX;
            worldZ = _mapWalkDestZ;
            return true;
        }

        private bool TryComputeMapWalkWishDir(float dt, out Vector3 wishDir)
        {
            wishDir = Vector3.zero;
            if (!_hasMapWalkTarget || _heroActor == null || _mapWalkPath.Count == 0)
                return false;

            Vector3 hp = _heroActor.position;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    hp.x, hp.z, _mapWalkDestX, _mapWalkDestZ, MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                return false;

            while (_mapWalkPathIndex < _mapWalkPath.Count - 1)
            {
                NavPoint wp = _mapWalkPath[_mapWalkPathIndex];
                if (MapDoubleClickWalkRules.HasArrivedXZ(hp.x, hp.z, wp.X, wp.Z, MapWalkIntermediateReachMeters))
                    _mapWalkPathIndex++;
                else
                    break;
            }

            if (_mapWalkPathIndex >= _mapWalkPath.Count)
                return false;

            NavPoint activeWp = _mapWalkPath[_mapWalkPathIndex];
            if (Mathf.Abs(activeWp.X - _mapWalkCurrentWaypoint.x) > 0.001f
                || Mathf.Abs(activeWp.Z - _mapWalkCurrentWaypoint.z) > 0.001f)
            {
                float wpY = MiragemWorldData.SampleWalkableFloorY(activeWp.X, activeWp.Z, out bool wpOk);
                _mapWalkCurrentWaypoint = new Vector3(activeWp.X, wpOk ? wpY : _floorY, activeWp.Z);
                _moveTargetPos = _mapWalkCurrentWaypoint;
                _hasMoveTarget = true;
            }

            Vector3 delta = hp - _mapWalkLastHeroPos;
            delta.y = 0f;
            if (delta.sqrMagnitude >= 0.15f * 0.15f)
            {
                _mapWalkLastHeroPos = hp;
                _mapWalkStuckTimer = 0f;
            }
            else
            {
                _mapWalkStuckTimer += dt;
                if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                    return false;
            }

            Vector3 toTarget = _moveTargetPos - hp;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist <= 0.05f)
            {
                if (_mapWalkPathIndex < _mapWalkPath.Count - 1)
                {
                    _mapWalkPathIndex++;
                    NavPoint nextWp = _mapWalkPath[_mapWalkPathIndex];
                    float nextY = MiragemWorldData.SampleWalkableFloorY(nextWp.X, nextWp.Z, out bool nextOk);
                    _mapWalkCurrentWaypoint = new Vector3(nextWp.X, nextOk ? nextY : _floorY, nextWp.Z);
                    _moveTargetPos = _mapWalkCurrentWaypoint;
                    _hasMoveTarget = true;
                    toTarget = _moveTargetPos - hp;
                    toTarget.y = 0f;
                    dist = toTarget.magnitude;
                }
                if (dist <= 0.05f)
                    return false;
            }

            wishDir = toTarget / dist;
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

            Vector3 wishDir = Vector3.zero;
            if (move.sqrMagnitude > 0.01f)
            {
                ClearMoveAndMapWalkTarget();
                Quaternion yawQ = Quaternion.Euler(0f, OrbitYawDegrees, 0f);
                wishDir = (yawQ * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMoveTarget)
            {
                SyncMapWalkStateWithExternalOverrides();
                if (_hasMapWalkTarget)
                {
                    if (!TryComputeMapWalkWishDir(dt, out wishDir))
                        ClearMoveAndMapWalkTarget();
                }
                else
                {
                    Vector3 toTarget = _moveTargetPos - _heroActor.position;
                    toTarget.y = 0f;
                    if (toTarget.magnitude > 0.9f)
                        wishDir = toTarget.normalized;
                    else
                        ClearMoveAndMapWalkTarget();
                }
            }

            bool isMounted = _session != null && _session.IsMounted && _session.ActiveMountSpeedMetersPerSec > 0.01f;
            bool isMountFlight = isMounted && _session.ActiveMountMode == MountTravelMode.Flight;
            float castMoveMult = _combatService != null ? _combatService.CurrentCastMoveSpeedMultiplier : 1f;
            float habitatSpeedMult = _world?.HabitatDirector != null ? _world.HabitatDirector.CurrentMoveSpeedMultiplier : 1f;
            float speed = isMounted
                ? TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(false, false, sprint, 1f, 1f, _session.ActiveMountSpeedMetersPerSec)
                : HeroMoveSpeed * (sprint ? TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier : 1.0f) * castMoveMult * habitatSpeedMult;
            Vector3 cur = _heroActor.position;
            if (!isMountFlight)
            {
                MiragemWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
                if (!curOk)
                {
                    _heroIgnoreScratch[0] = _heroActor;
                    if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                            cur,
                            (Vector3 p, out float gy) =>
                            {
                                if (MiragemWorldData.IsBlockedByBlindSpotSeal(_progress != null && _progress.LabyrinthSealOpened, cur.x, cur.z, p.x, p.z))
                                { gy = _floorY; return false; }
                                gy = MiragemWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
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
                Vector3 next = isMountFlight
                    ? cur + wishDir * stepLen
                    : SlideMiragemBodyStep(_heroActor, cur, cur + wishDir * stepLen, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius);
                float dx = next.x - cur.x;
                float dz = next.z - cur.z;
                if (TryStepMiragemCandidate(cur, cur.x + dx, cur.z + dz, out float nextFloorY, isMountFlight))
                {
                    cur.x += dx; cur.z += dz; _floorY = nextFloorY;
                }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepMiragemCandidate(cur, cur.x + dx, cur.z, out float yX, isMountFlight))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepMiragemCandidate(cur, cur.x, cur.z + dz, out float yZ, isMountFlight))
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
                        if (TryStepMiragemCandidate(cur, rx, rz, out float ry, isMountFlight))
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

            float footOffsetY = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            if (isMounted)
            {
                _grounded = true;
                _jumpVelY = 0f;
                float targetGroundY = _floorY + footOffsetY;
                cur.y = isMountFlight
                    ? Mathf.Lerp(cur.y, targetGroundY, 1f - Mathf.Exp(-6f * dt))
                    : targetGroundY;
            }
            else
            {
                // Pulo padrão global ([ '/~ ] / Gamepad A — Espaço é reservado para Auto-Attack!)
                if (_grounded && !keysBlocked && DesktopInputRouter.WasJumpPressed())
                {
                    _jumpVelY = 6.8f;
                    _grounded = false;
                }
                if (!_grounded)
                {
                    _jumpVelY -= 19.5f * dt;
                    cur.y += _jumpVelY * dt;
                    float groundTarget = _floorY + footOffsetY;
                    if (cur.y <= groundTarget)
                    {
                        cur.y = groundTarget;
                        _jumpVelY = 0f;
                        _grounded = true;
                    }
                }
                else
                {
                    cur.y = _floorY + footOffsetY;
                }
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

            // Checa risco psíquico caso o jogador caia em fendas de ilusão fora do piso caminhável
            _mirageHazardTick -= dt;
            if (!isMountFlight && _mirageHazardTick <= 0f && (MiragemWorldData.IsMirrorAbyssChannel(cur.x, cur.z) || MiragemWorldData.IsPsychicMirageRift(cur.x, cur.z)))
            {
                float checkY = MiragemWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool onDeck);
                if (!onDeck && cur.y <= checkY + 0.5f)
                {
                    _mirageHazardTick = 1.15f;
                    ApplyDamageToHero(Mathf.Max(22, _heroUnit != null ? _heroUnit.MaxHp / 18 : 42), "REFRAÇÃO PSÍQUICA");
                }
            }

            EnforceMiragemCharacterBodySeparation();
        }

        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _miragemBodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(24);
        private readonly List<WorldBodyHandle> _miragemHandleScratch = new List<WorldBodyHandle>(24);

        private Vector3 SlideMiragemBodyStep(Transform mover, Vector3 from, Vector3 desired, float moverRadius)
        {
            _miragemBodyScratch.Clear();
            if (_heroActor != null && _heroActor != mover && _heroActor.gameObject.activeInHierarchy)
                _miragemBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_heroActor.position.x, _heroActor.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, true, 1.35f));
            if (_lucienFollowActor != null && _lucienFollowActor != mover && _lucienFollowActor.gameObject.activeInHierarchy)
                _miragemBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_lucienFollowActor.position.x, _lucienFollowActor.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius, true, 1.0f));
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || e.Root == mover || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                float dx = ep.x - from.x, dz = ep.z - from.z;
                if (dx * dx + dz * dz > 144f) continue;
                float r = e.Spec.IsFinalBoss ? 1.45f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f);
                _miragemBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(ep.x, ep.z, r, false, 0f));
            }
            CollectPlanetarySolidBodies(from, 144f, _miragemBodyScratch);
            if (_miragemBodyScratch.Count == 0) return desired;
            return WorldCharacterBodyConflictResolver.SlideStepAroundBodies(from, desired, moverRadius, _miragemBodyScratch, out _);
        }

        private void EnforceMiragemCharacterBodySeparation()
        {
            if (_heroActor == null) return;
            bool heroFlying = _session != null && _session.IsMounted && _session.ActiveMountMode == MountTravelMode.Flight;
            _miragemHandleScratch.Clear();
            int heroIdx = -1;
            if (!heroFlying)
            {
                heroIdx = 0;
                _miragemHandleScratch.Add(new WorldBodyHandle(_heroActor, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, true, 1.35f));
            }
            int compIdx = -1;
            if (_lucienFollowActor != null && _lucienFollowActor.gameObject.activeInHierarchy)
            {
                compIdx = _miragemHandleScratch.Count;
                _miragemHandleScratch.Add(new WorldBodyHandle(_lucienFollowActor, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius, true, 1.0f));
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
                _miragemHandleScratch.Add(new WorldBodyHandle(e.Root, r, false, 0f));
            }
            CollectPlanetarySolidHandles(hp, 64f, _miragemHandleScratch);
            if (_miragemHandleScratch.Count < 2) return;
            WorldCharacterBodyConflictResolver.ResolveWorldOverlaps(
                _miragemHandleScratch,
                canStep: (idx, from, to) =>
                {
                    float fy = MiragemWorldData.SampleWalkableFloorY(to.x, to.z, out bool ok);
                    return ok && Mathf.Abs(fy - from.y) <= 2.8f;
                },
                applyNewPos: (idx, p) =>
                {
                    float fy = MiragemWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                    float y = ok ? fy : p.y;
                    if (idx == heroIdx)
                    {
                        _floorY = y;
                        _heroActor.position = new Vector3(p.x, y + (_heroRig != null ? _heroRig.FootOffsetY : 0f), p.z);
                    }
                    else if (idx == compIdx)
                    {
                        _lucienFollowActor.position = new Vector3(p.x, y, p.z);
                    }
                });
        }

        private void TickLucienCompanionFollowAndStrike(float dt)
        {
            if (_lucienFollowActor == null || _heroActor == null) return;
            Vector3 desired = _heroActor.position - _heroActor.forward * 2.4f + _heroActor.right * 1.8f;
            float gy = MiragemWorldData.SampleWalkableFloorY(desired.x, desired.z, out bool ok);
            desired.y = ok ? gy : _floorY;

            Vector3 lPos = _lucienFollowActor.position;
            Vector3 delta = desired - lPos;
            delta.y = 0f;
            if (delta.magnitude > 1.35f)
            {
                Vector3 step = delta.normalized * Mathf.Min(delta.magnitude, HeroMoveSpeed * 1.15f * dt);
                Vector3 nextL = SlideMiragemBodyStep(_lucienFollowActor, lPos, lPos + step, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius);
                float fy = MiragemWorldData.SampleWalkableFloorY(nextL.x, nextL.z, out bool okStep);
                if (okStep)
                {
                    lPos = new Vector3(nextL.x, fy, nextL.z);
                    _lucienFollowActor.position = lPos;
                }
                _lucienFollowActor.rotation = Quaternion.Slerp(_lucienFollowActor.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), 10f * dt);
            }
            EnforceMiragemCharacterBodySeparation();
            lPos = _lucienFollowActor.position;

            // Lucien Vey desfere cortes psíquicos precisos contra o alvo ativo do jogador em combate!
            _lucienStrikeCooldown -= dt;
            if (_lucienStrikeCooldown <= 0f)
            {
                int lucienDmg = Mathf.Max(85, (_heroUnit != null ? _heroUnit.EffectiveAtk : 220) * 55 / 100);
                if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && Vector3.Distance(lPos, _selectedEnemy.Root.position) <= 22f)
                {
                    _lucienStrikeCooldown = CombatTuning.PlayerAdjustedSeconds(2.3f);
                    Vector3 aim = _selectedEnemy.Root.position - lPos;
                    aim.y = 0f;
                    if (aim.sqrMagnitude > 0.01f) _lucienFollowActor.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up);
                    DealDamageToEnemy(_selectedEnemy, lucienDmg, isCrit: false, "LUCIEN · LÂMINA NEURAL");
                }
                else if (TryFireCompanionAtPlanetaryTarget(_lucienFollowActor, 22f, lucienDmg, "LUCIEN · LÂMINA NEURAL"))
                {
                    _lucienStrikeCooldown = CombatTuning.PlayerAdjustedSeconds(2.3f);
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

                if (_nearestStation == null && _world.HabitatDirector != null)
                    _nearestShrine = _world.HabitatDirector.FindNearestShrine(hp, 5.2f);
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
                string label = _nearestShrine.GetTitle(IsEnglish);
                string txt = WorldInteractPromptView.CurrentInteractText(label, socketIsName: false);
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
            if (_nearestShrine != null && _world?.HabitatDirector != null)
                _world.HabitatDirector.TryReadShrine(_nearestShrine, out _);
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

        private void HandleStationInteraction(MiragemInteractableStation st)
        {
            if (st == null) return;
            switch (st.InteractKind)
            {
                case MiragemInteractKind.Checkpoint:
                    ActivateCheckpoint(st.InteractRefId, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt, openSaveSlotsModal: true);
                    break;

                case MiragemInteractKind.LucienCompanion:
                    OpenLucienRecruitmentModal();
                    break;

                case MiragemInteractKind.ElienDilemma:
                    OpenElienDilemmaModal();
                    break;

                case MiragemInteractKind.ChessRook:
                case MiragemInteractKind.ChessBishop:
                case MiragemInteractKind.ChessKing:
                    HandleChessPieceInteraction(st.InteractKind);
                    break;

                case MiragemInteractKind.LabyrinthSeal:
                    HandleLabyrinthSealInteraction();
                    break;

                case MiragemInteractKind.SilenceFountain:
                    HealSquadAtSilenceFountain();
                    break;

                case MiragemInteractKind.TreasureChest:
                case MiragemInteractKind.SuperChest:
                    OpenMiragemTreasureChest(st.InteractRefId, st.InteractKind == MiragemInteractKind.SuperChest);
                    break;

                case MiragemInteractKind.FutureCrystalAltar:
                    ClaimFutureCrystalFragment05();
                    break;

                case MiragemInteractKind.MothershipExtractionPad:
                    ReturnToMotherShipFromMiragem();
                    break;
            }
        }

        private void OpenLucienRecruitmentModal()
        {
            bool en = IsEnglish;
            var buttons = new List<(string, Action)>();
            if (!_progress.LucienRecruited)
            {
                buttons.Add((Tr("✦ Recrutar Lucien Vey (Inquisidor Psiônico)", "✦ Recruit Lucien Vey (Psionic Inquisitor)"), () =>
                {
                    _progress.LucienRecruited = true;
                    _session?.EnsureLucienVeyInPlayerSquad();
                    ActivateLucienCompanionInField();
                    PersistProgress();
                    CloseNarrativeModal();
                    ShowToast(Tr(
                        "✦ Lucien Vey juntou-se ao Esquadrão com a Rapieira Neural do Inquisidor!",
                        "✦ Lucien Vey joined your squad with his Inquisitor's Neural Rapier!"), 4.4f);
                }));
            }
            else
            {
                buttons.Add((Tr("Revisar Objetivo do Tabuleiro e Oráculo", "Review Chessboard & Oracle Objective"), CloseNarrativeModal));
            }
            OpenNarrativeModal(MiragemDialogueCatalog.GetLucienIntroTitle(en), MiragemDialogueCatalog.GetLucienIntroBody(en), buttons, portraitKey: "lucien_vey");
        }

        private void OpenElienDilemmaModal()
        {
            bool en = IsEnglish;
            _progress.MetElien = true;
            var buttons = new List<(string, Action)>();

            if (_progress.DilemmaChoice == MiragemDilemmaChoice.None)
            {
                if (_progress.CanChooseThirdWay)
                {
                    buttons.Add((Tr(
                        "✦ [TERCEIRA VIA] Corte Sináptico (Xadrez 3/3 · Salva Elien +115 Pó)",
                        "✦ [THIRD WAY] Synaptic Cut (Chess 3/3 · Saves Elien +115 Dust)"),
                        () => ResolveElienDilemma(MiragemDilemmaChoice.ThirdWaySynapticCut)));
                }
                buttons.Add((Tr(
                    "[COMPAIXÃO] Provação do Ponto Cego (Horda Brutal · Salva Elien +140 Pó)",
                    "[COMPASSION] Blind-Spot Trial (Brutal Horde · Saves Elien +140 Dust)"),
                    () => ResolveElienDilemma(MiragemDilemmaChoice.CompassionBlindSpot)));

                buttons.Add((Tr(
                    "[ATALHO] Cauterização Direta (+300 XP · Sacrifica Elien)",
                    "[SHORTCUT] Cauterize Link (+300 XP · Sacrifices Elien)"),
                    () => ResolveElienDilemma(MiragemDilemmaChoice.ShortcutCauterize)));
            }
            else
            {
                buttons.Add((Tr("Restaurar 100% HP/MP na Fonte de Silêncio", "Rest at the Fountain of Silence (100% HP/MP)"), () =>
                {
                    CloseNarrativeModal();
                    HealSquadAtSilenceFountain();
                }));
            }

            // No dedicated portrait exists for Elien in CharacterPortraitCatalog / Textures/UI/Portraits/.
            OpenNarrativeModal(MiragemDialogueCatalog.GetElienTitle(en), MiragemDialogueCatalog.GetElienBody(_progress, en), buttons, portraitKey: "");
        }

        private readonly MiragemCausalChessEnigma _chessEnigma = new MiragemCausalChessEnigma();

        private void HydrateChessEnigmaFromProgress()
        {
            if (_progress == null) return;
            bool flagSolved = _session != null && _session.IsPhaseEnigmaSolved(MiragemCausalChessEnigma.SolvedFlagId);
            if (flagSolved && !_progress.ChessPuzzleSolved)
            {
                _progress.ChessRookInverted = true;
                _progress.ChessBishopInverted = true;
                _progress.ChessKingInverted = true;
            }
            else if (_progress.ChessPuzzleSolved && _session != null && !flagSolved)
            {
                _session.MarkPhaseEnigmaSolved(MiragemCausalChessEnigma.SolvedFlagId);
            }
            _chessEnigma.RestoreFromProgress(_progress);
            _progress.ChessRookInverted = _chessEnigma.IsPiecePlaced(0);
            _progress.ChessBishopInverted = _chessEnigma.IsPiecePlaced(1);
            _progress.ChessKingInverted = _chessEnigma.IsPiecePlaced(2);
        }

        private void ResolveElienDilemma(MiragemDilemmaChoice choice)
        {
            if (_progress == null || _progress.DilemmaChoice != MiragemDilemmaChoice.None || choice == MiragemDilemmaChoice.None)
                return;
            if (choice == MiragemDilemmaChoice.ThirdWaySynapticCut && !_progress.CanChooseThirdWay)
            {
                ShowToast(Tr(
                    "Inverta as 3 Peças do Xadrez da Causalidade antes de escolher a Terceira Via.",
                    "Invert all 3 Causal Chess pieces before choosing the Third Way."), 3.8f);
                return;
            }

            _progress.DilemmaChoice = choice;
            ChapterConsequenceStance stance;
            bool canPayBonus = choice != MiragemDilemmaChoice.ShortcutCauterize || _session?.PlayerSquad != null;
            bool paidBonus = _session != null && canPayBonus && _session.TryMarkDilemmaRewardPaid(5);
            if (choice == MiragemDilemmaChoice.ShortcutCauterize)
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
                        ExperienceSystem.AwardExperience(u, 300, 0, grantSpillover ? _session.PlayerSquad : null);
                    }
                }
            }
            else if (choice == MiragemDilemmaChoice.CompassionBlindSpot)
            {
                stance = ChapterConsequenceStance.CompassionBrutalHorde;
                if (paidBonus) _session.CrystalDust += 140;
            }
            else
            {
                stance = ChapterConsequenceStance.AwakenedThirdWay;
                if (paidBonus) _session.CrystalDust += 115;
            }

            if (_session?.MainStory != null)
            {
                if (_session.MainStory.CurrentChapterIndex == 5)
                    _session.MainStory.SelectedChapterStance = stance;
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(_session.MainStory, 5, stance);
            }

            SpawnDilemmaHordeReinforcementsIfNeeded();
            if (_session?.MainStory != null && _session.MainStory.CurrentChapterIndex == 5)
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

            string shortcutSuffixPt = paidBonus ? "(+300 XP)" : "(bônus já resgatado)";
            string shortcutSuffixEn = paidBonus ? "(+300 XP)" : "(bonus already claimed)";
            string msg = choice == MiragemDilemmaChoice.ThirdWaySynapticCut
                ? Tr("✦ TERCEIRA VIA ATIVADA! Corte Sináptico libertou o Noviço Elien e enfraqueceu o Selo do Ponto Cego!",
                     "✦ THIRD WAY ACTIVATED! Synaptic Cut freed Novice Elien and weakened the Blind-Spot Seal!")
                : choice == MiragemDilemmaChoice.CompassionBlindSpot
                    ? Tr("PROVAÇÃO DO PONTO CEGO! Elien está a salvo — horda psíquica detectada na Antecâmara (NE)!",
                         "BLIND-SPOT TRIAL! Elien is safe — psychic horde detected at the Antechamber (NE)!")
                    : Tr($"CAUTERIZAÇÃO CONCLUÍDA {shortcutSuffixPt}. O vínculo do Oráculo foi rompido à força.",
                         $"CAUTERIZATION COMPLETE {shortcutSuffixEn}. The Oracle's bond was violently severed.");
            ShowToast(msg, 4.6f);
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
            if (_progress.DilemmaChoice == MiragemDilemmaChoice.None) return;
            if (_session.MainStory.CurrentChapterIndex != 5 || _session.MainStory.ChapterHordeCleared) return;
            if (_progress.DilemmaChoice == MiragemDilemmaChoice.ThirdWaySynapticCut)
            {
                if (!HasAliveDilemmaWaveEnemies())
                    _session.MainStory.ChapterHordeCleared = true;
                return;
            }
            if (_progress.DilemmaChoice == MiragemDilemmaChoice.CompassionBlindSpot
                && _dilemmaHordeSpawned
                && HasAnySpawnedDilemmaWaveEnemy()
                && !HasAliveDilemmaWaveEnemies())
            {
                _session.MainStory.ChapterHordeCleared = true;
                ShowToast(Tr(
                    "Horda do dilema derrotada! Provação concluída — o Cristal do Futuro poderá ser reivindicado após o chefe.",
                    "Dilemma horde cleared! Trial complete — the Future Crystal can be claimed after defeating the boss."), 4.4f);
                _questTracker?.Refresh(_session);
            }
        }

        private void HandleChessPieceInteraction(MiragemInteractKind kind)
        {
            if (_progress.ChessPuzzleSolved || (_session != null && _session.IsPhaseEnigmaSolved(MiragemCausalChessEnigma.SolvedFlagId)))
            {
                ShowToast(Tr("O Xadrez da Causalidade Invertida já está concluído.", "The Inverted Causality Chessboard is already solved."), 2.8f);
                return;
            }

            int pieceIdx = kind == MiragemInteractKind.ChessRook ? 0
                : (kind == MiragemInteractKind.ChessBishop ? 1 : 2);

            bool ok = _chessEnigma.TryMovePiece(pieceIdx);
            _progress.ChessRookInverted = _chessEnigma.IsPiecePlaced(0);
            _progress.ChessBishopInverted = _chessEnigma.IsPiecePlaced(1);
            _progress.ChessKingInverted = _chessEnigma.IsPiecePlaced(2);

            UpdateChessBeaconColor(MiragemInteractKind.ChessRook, _progress.ChessRookInverted);
            UpdateChessBeaconColor(MiragemInteractKind.ChessBishop, _progress.ChessBishopInverted);
            UpdateChessBeaconColor(MiragemInteractKind.ChessKing, _progress.ChessKingInverted);

            if (_chessEnigma.IsSolved)
            {
                _session?.MarkPhaseEnigmaSolved(MiragemCausalChessEnigma.SolvedFlagId);
            }
            PersistProgress();

            if (!ok)
            {
                ShowToast(Tr(_chessEnigma.CurrentHint), 4.6f);
                return;
            }

            string toast = Tr(_chessEnigma.CurrentHint);
            if (_progress.ChessPuzzleSolved)
            {
                toast += Tr(
                    " · XADREZ DA CAUSALIDADE INVERTIDO! Fale com Elien (Oeste) para a Terceira Via ou abra o Selo do Ponto Cego (NE)!",
                    " · CAUSAL CHESSBOARD SOLVED! Speak with Elien (West) for the Third Way or unseal the Blind-Spot Gate (NE)!");
            }
            ShowToast(toast, 4.8f);
        }

        private void HandleLabyrinthSealInteraction()
        {
            if (_progress.LabyrinthSealOpened)
            {
                ShowToast(Tr("O Selo do Ponto Cego já está aberto.", "The Blind-Spot Seal is already open."), 2.4f);
                return;
            }

            if (!_progress.CanOpenLabyrinthSeal)
            {
                ShowToast(Tr(
                    $"Selo do Ponto Cego trancado! Inverta as 3 Peças de Xadrez ({_progress.ChessPiecesInvertedCount}/3 Norte) ou decida o Dilema de Elien (Oeste).",
                    $"Blind-Spot Seal locked! Invert the 3 Chess Pieces ({_progress.ChessPiecesInvertedCount}/3 North) or decide Elien's Dilemma (West)."), 4.5f);
                return;
            }

            _progress.LabyrinthSealOpened = true;
            SetBlindSpotSealVisualOpen(true);
            PersistProgress();
            ShowToast(Tr(
                "✦ SELO DO PONTO CEGO ROMPIDO! Avance ao Nordeste até a Arena do Oráculo Silencioso e enfrente o Parasita Psíquico!",
                "✦ BLIND-SPOT SEAL SHATTERED! Advance Northeast into the Silent Oracle Arena and confront the Psychic Parasite!"), 4.6f);
        }

        private void HealSquadAtSilenceFountain()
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
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, _heroUnit != null ? _heroUnit.MaxHp : 800, DamagePopupKind.Heal);
            _unifiedCompactHud?.Refresh(_session);
            ShowToast(Tr("✦ Fonte de Silêncio: 100% de HP e MP restaurados!", "✦ Fountain of Silence: 100% HP & MP restored!"), 3.2f);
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
                    float gy = MiragemWorldData.SampleWalkableFloorY(pt.x, pt.z, out bool ok);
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

        private void OpenMiragemTreasureChest(string chestId, bool isSuper)
        {
            if (string.IsNullOrEmpty(chestId) || _progress.OpenedChests.Contains(chestId)) return;
            _progress.OpenedChests.Add(chestId);
            if (_world != null && _world.ChestRoots.TryGetValue(chestId, out var go) && go != null)
                go.SetActive(false);

            var chestKind = isSuper ? TreasureChestKind.Super : TreasureChestKind.Common;
            var rng = new System.Random(chestId.GetHashCode() ^ System.Environment.TickCount);
            var res = TreasureChestCatalog.RollChestContents(
                chestId,
                MiragemIds.SpacePlanetId,
                rng,
                planetDangerLevel: 4,
                chestKind: chestKind,
                displayName: isSuper ? "Super Baú do Cofre do Oráculo" : "Relicário da Miragem de Vidro");

            _session?.TreasureChests?.MarkOpened(chestId, res != null && res.IsJackpot, chestKind);

            int gold = res != null ? res.GoldEarned : (isSuper ? 780 : 320);
            int dust = res != null ? res.CrystalDustEarned : 0;
            var itemNames = new List<string>();
            bool droppedOverflow = false;
            Vector3 dropPos = _heroActor != null ? _heroActor.position : new Vector3(MiragemWorldData.DefaultSpawnX, _floorY, MiragemWorldData.DefaultSpawnZ);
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

            string itemsSummary = itemNames.Count > 0 ? string.Join(", ", itemNames) : "Relíquias da Miragem de Vidro";
            string dustPartPt = dust > 0 ? $" · +{dust} Pó de Estrela" : "";
            string dustPartEn = dust > 0 ? $" · +{dust} Star Dust" : "";
            string chestLabelPt = isSuper ? "SUPER BAÚ" : "RELICÁRIO";
            string chestLabelEn = isSuper ? "SUPER CHEST" : "RELIQUARY";
            string msg = droppedOverflow
                ? Tr($"✦ {chestLabelPt} ABERTO: +{gold} SOB{dustPartPt} · {itemsSummary} (inventário cheio — item caiu no chão!)",
                     $"✦ {chestLabelEn} OPENED: +{gold} SOB{dustPartEn} · {itemsSummary} (inventory full — item dropped on ground!)")
                : Tr($"✦ {chestLabelPt} ABERTO: +{gold} SOB{dustPartPt} · {itemsSummary}!",
                     $"✦ {chestLabelEn} OPENED: +{gold} SOB{dustPartEn} · {itemsSummary}!");
            ShowToast(msg, 4.2f);
        }

        private void ClaimFutureCrystalFragment05()
        {
            if (!_progress.ParasiteBossDefeated)
            {
                ShowToast(Tr("Derrote o Parasita Psíquico da Noite Eterna primeiro!", "Defeat the Psychic Parasite of Eternal Night first!"), 3.2f);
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
            _progress.Chapter05Completed = true;
            if (_world?.FutureCrystalAltarRoot != null)
                _world.FutureCrystalAltarRoot.SetActive(false);

            if (_session != null)
            {
                if (_session.MainStory != null && _session.MainStory.CurrentChapterIndex == 5 && _progress.DilemmaChoice != MiragemDilemmaChoice.None)
                    _session.MainStory.ChapterHordeCleared = true;
                _session.CompleteChapter05MiragemDeVidro(out _);
                if (_session.Journey == null || (!_session.Journey.CosmicAct06Completed && !_session.Journey.Chapter06Completed))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act6Id;
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);

            bool en = IsEnglish;
            var buttons = new List<(string, Action)>
            {
                (Tr("✦ Retornar à Nave-Mãe Planetária (Próx.: Cap. VI Selva de Vyr)", "✦ Return to Planetary Mothership (Next: Ch. VI Jungle of Vyr)"), ReturnToMotherShipFromMiragem),
                (Tr("Continuar Explorando Miragem de Vidro", "Continue Exploring Glass Mirage"), CloseNarrativeModal)
            };
            OpenNarrativeModal(MiragemDialogueCatalog.GetChapterVictoryTitle(en), MiragemDialogueCatalog.GetChapterVictoryBody(_progress, en), buttons, portraitKey: "lucien_vey");
        }

        private static readonly string[] CheckpointPriorityOrder =
        {
            MiragemIds.Checkpoint03Crypt,
            MiragemWorldData.Checkpoint05OracleBoard,
            MiragemIds.Checkpoint02Chessboard,
            MiragemWorldData.Checkpoint04Dunes,
            MiragemIds.Checkpoint01Chains
        };

        private void ResolveLastActivatedCheckpointPosition(out float rx, out float rz)
        {
            rx = MiragemWorldData.DefaultSpawnX;
            rz = MiragemWorldData.DefaultSpawnZ;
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
                if (st == null || st.InteractKind != MiragemInteractKind.Checkpoint) continue;
                if (!string.Equals(st.InteractRefId, chosenId, StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 candidate = st.transform.position + new Vector3(2.8f, 0f, 0f);
                MiragemWorldData.SampleWalkableFloorY(candidate.x, candidate.z, out bool ok);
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
            float px = _heroActor != null ? _heroActor.position.x : MiragemWorldData.DefaultSpawnX;
            float pz = _heroActor != null ? _heroActor.position.z : MiragemWorldData.DefaultSpawnZ;
            float pyaw = _heroActor != null ? _heroActor.eulerAngles.y : 0f;

            _session.ActivateAndPersistCheckpoint(cpId, label, MiragemIds.SceneName, out int savedSlot, px, pz, pyaw);
            _unifiedCompactHud?.Refresh(_session);

            string xpNote = consolidatedXp > 0L
                ? Tr($" (+{consolidatedXp:N0} XP consolidado)", $" (+{consolidatedXp:N0} XP consolidated)")
                : "";
            ShowToast(savedSlot > 0
                ? Tr($"✦ Checkpoint Salvo no Slot {savedSlot}{xpNote}!", $"✦ Checkpoint Saved to Slot {savedSlot}{xpNote}!")
                : Tr($"✦ Checkpoint Salvo em Miragem de Vidro{xpNote}!", $"✦ Checkpoint Saved in Glass Mirage{xpNote}!"), 3.8f);

            if (openSaveSlotsModal && _saveSlotsModal != null)
                _saveSlotsModal.Open(_session, label, () => ShowToast(Tr($"Save sincronizado em {label}.", $"Save synced at {label}.")));
        }

        public void ReturnToMotherShipFromMiragem()
        {
            ClearMoveAndMapWalkTarget();
            PersistProgress();
            if (_session != null)
            {
                if (_progress != null && (_progress.Chapter05Completed || _progress.CrystalClaimed)
                    && (_session.Journey == null || (!_session.Journey.CosmicAct06Completed && !_session.Journey.Chapter06Completed)))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act6Id;
                _session.EnterMotherShipDeck(PlanetDiscover.Core.World.MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private void PersistProgress()
        {
            if (_session != null && _progress != null)
                _session.SaveMiragemProgress(_progress.ToSaveString());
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
            var z = MiragemWorldData.ClassifyZone(_heroActor.position.x, _heroActor.position.z);
            if (z != CurrentZone)
            {
                CurrentZone = z;
                if (_zoneBannerText != null)
                    _zoneBannerText.text = $"MIRAGEM DE VIDRO · {MiragemWorldData.GetZoneDisplayName(z, IsEnglish).ToUpperInvariant()}";
            }
        }

        private void BuildOverlayHudAndModal()
        {
            var canvasGo = new GameObject("MiragemDeVidro_HudCanvas");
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
                new Color(0.72f, 0.98f, 0.94f), Vector2.zero, new Vector2(540f, 32f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = $"MIRAGEM DE VIDRO · {MiragemWorldData.GetZoneDisplayName(CurrentZone, IsEnglish).ToUpperInvariant()}";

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
                new Color(0.84f, 0.98f, 0.96f), Vector2.zero, new Vector2(740f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);

            // Modal Narrativo / Dilema Cósmico Ornamentado AAA
            _narrativeModalPanel = new GameObject("MiragemDeVidro_NarrativeModal", typeof(RectTransform));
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
                new Color(0.76f, 0.96f, 1.00f), Vector2.zero, new Vector2(740f, 44f));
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
            UIInputBlocker.SetModalOpen("miragem_vidro_modal", true);
            modal.ShowInteractiveDialogue(
                speaker: title,
                portraitKey: portraitKey ?? "",
                body: body,
                choices: buttons,
                onClose: () =>
                {
                    _narrativeModalOpen = false;
                    UIInputBlocker.SetModalOpen("miragem_vidro_modal", false);
                },
                closeLabel: Tr("Fechar [ESC]", "Close [ESC]"));
        }

        private void CloseNarrativeModal()
        {
            if (_unifiedDialogueModal != null && _unifiedDialogueModal.IsOpen) _unifiedDialogueModal.Close();
            if (_narrativeModalPanel != null) _narrativeModalPanel.SetActive(false);
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("miragem_vidro_modal", false);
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
