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
using PlanetDiscover.Core.SelvaVyr;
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

namespace PlanetDiscover.Presentation.SelvaVyr
{
    /// <summary>
    /// Controlador Runtime AAA da <b>6ª Fase — Capítulo VI: Selva Venenosa de Vyr ("A Flor Dentro do Veneno")</b>
    /// (<c>Scene_SelvaVyr.unity</c>):
    /// - Constrói o mundo selvagem bioluminescente 2000m × 2000m via <see cref="SelvaVyrWorldBuilder"/> (4 Zonas:
    ///   06a Pântano de Esporos → 06b Raízes da Copa-Mãe → 06c Berçário Dracônico → 06d Santuário da Draga Alquímica);
    /// - Recrutamento e combate acompanhado de <b>Nyra Astria (Híbrida Dracônica)</b> com sua arma única <c>wpn_leg_hibrida</c>;
    /// - Puzzle integrado <b>A Respiração da Copa-Mãe</b> (3 Flores-Mãe Alfa/Beta/Gama) + <b>Dilema Moral da Cria Albina</b> (3 vias);
    /// - Combate em tempo real com monstros progressivos (Lv. 65 → 78), Mini-Boss <b>Soberana Bioluminescente de Vyr (Lv. 75)</b>
    ///   e Boss Final <b>Alquimista Corrompido da Ordem (Lv. 78 · 3 fases + BossUnique <c>boss_manoplas_soberana_vyr</c>)</b>;
    /// - Conquista do <b>Fragmento 6/7 — Cristal da Vida</b> + HUD Unificado AAA, Minimapa Holográfico,
    ///   Crônicas de ANU, Chat Global, Rádio Cósmica (<c>Audio/BGM/bgm_selva_vyr</c> com fallback automático para
    ///   <c>Audio/BGM/bgm_vaelmora</c>) e 100% conformidade com <see cref="InteractableVisualGuard"/>.
    /// </summary>
    public sealed partial class SelvaVyrRuntimeController : MonoBehaviour
    {
        public static string ReturnSceneName = "PlanetDiscover";

        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 20f;
        public float OrbitDistanceMeters = 10.4f;

        public SelvaVyrZoneId CurrentZone { get; private set; } = SelvaVyrZoneId.Zone06a_PantanoDeEsporos;
        public Transform HeroTransform => _heroActor;
        public Transform NyraTransform => _nyraFollowActor;
        public SelvaVyrProgress Progress => _progress;
        public SelvaVyrBuiltWorld BuiltWorld => _world;

        private GameSession _session;
        private CombatUnitState _heroUnit;
        private SelvaVyrProgress _progress;
        private SelvaVyrBuiltWorld _world;

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private float _jumpVelY;
        private bool _grounded = true;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        // Auto-movimento por clique no solo
        private bool _hasMoveTarget;
        private Vector3 _moveTargetPos;

        // Rota A* para duplo clique no mapa expandido [M]
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>();
        private int _mapWalkIndex;
        private bool _hasMapWalkTarget;
        private Vector3 _mapWalkFinalGoal;
        private Vector3 _mapWalkActiveWaypoint;
        private const float MapWalkStuckTimeoutSeconds = 1.25f;
        private const float MapWalkStuckMinProgressMeters = 0.2f;
        private float _mapWalkStuckTimer;
        private Vector3 _mapWalkStuckAnchorPos;
        private bool _mapWalkStuckAnchorValid;

        // Nyra Astria acompanhando em campo após recrutamento
        private Transform _nyraFollowActor;
        private float _nyraSkillCooldown;

        // Proximidade [F] & Modais Cósmicos Ornamentados AAA
        private SelvaVyrInteractableStation _nearestStation;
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
        private float _venomHazardTick;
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
            MainCamera.backgroundColor = new Color(0.04f, 0.12f, 0.14f, 1f);
        }

        private void Start()
        {
            InitializeRuntime();
        }

        public void InitializeRuntime(GameSession injectedSession = null)
        {
            if (_world != null) return;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(7760);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;

            _progress = SelvaVyrProgress.FromSaveString(_session.SelvaVyrProgressSerialized);
            HydratePollinationEnigmaFromProgress();
            _session.CurrentSaveSceneName = SelvaVyrIds.SceneName;
            _session.CurrentSaveLocationLabel = "Selva de Vyr — 06a Pântano de Esporos";
            _session.NotifyWorldPlanetVisited(SelvaVyrIds.SpacePlanetId);

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                _heroUnit = _session.PlayerSquad[0];
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
                if (_heroUnit.CurrentHp <= 0) _heroUnit.CurrentHp = _heroUnit.MaxHp;
            }

            // 1. Constrói o mundo 3D bioluminescente 2000m×2000m de Selva Venenosa de Vyr
            var builder = new SelvaVyrWorldBuilder();
            _world = builder.Build(transform);

            // 2. Spawna o Heroi no Cais de Raizes Vivas (ou pose restaurada do save)
            SpawnHeroAtStartOrSavedPose();

            // 2b. Inicializa Diretor de Habitats (7 habitats, 6 santuarios de lore, fog lerp e mitigacao acida BioNectarSanctuary)
            if (_world?.HabitatDirector != null)
            {
                var shrinesHost = new GameObject("SelvaVyr_LoreShrines");
                shrinesHost.transform.SetParent(_world.WorldRoot.transform, false);
                _world.HabitatDirector.Initialize(
                    _session,
                    SelvaVyrIds.SpacePlanetId,
                    SelvaVyrWorldData.GetPlanetaryHabitats(),
                    SelvaVyrWorldData.GetLoreShrines(),
                    () => _heroActor != null ? _heroActor.position : new Vector3(SelvaVyrWorldData.DefaultSpawnX, 0f, SelvaVyrWorldData.DefaultSpawnZ),
                    (msg, dur) => ShowToast(msg, dur),
                    IsEnglish,
                    shrinesHost.transform,
                    (x, z) => SelvaVyrWorldData.SampleWalkableFloorY(x, z, out _));
            }

            // 3. Spawna os monstros progressivos (Lv. 65 -> 78), Mini-Boss Soberana e Boss Final Alquimista Corrompido
            SpawnAllSelvaVyrEnemies();
            SpawnDilemmaHordeReinforcementsIfNeeded();
            InitializePlanetaryMonsters();

            // 4. Sincroniza estado visual salvo (3 Flores-Mãe, Barreira de Esporos, Baús, Checkpoints, Cristal 6 e Nyra)
            ApplySavedWorldVisualState();

            // 5. Monta HUD Unificado AAA, Minimapa, Crônicas, Dock, Chat, Rádio e Modais Cósmicos
            BuildOverlayHudAndModal();
            EnsureUnifiedSelvaVyrHudAndSystems();

            // 6. Auto-save obrigatório na 1ª entrada no planeta + LiveWorldPoseSync para F5/Checkpoints
            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    SelvaVyrIds.SpacePlanetId,
                    "Selva de Vyr · 06a Pântano de Esporos",
                    SelvaVyrIds.SceneName,
                    out _);
            }

            // 7. Trava obrigatória de visual 3D em runtime (docs/INTERACTABLE_VISUAL_GUARD.md)
            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "SelvaVyr");

            if (!_progress.IntroSeen && Application.isPlaying)
            {
                _progress.IntroSeen = true;
                PersistProgress();
                ShowToast(Tr(
                    "✦ Bem-vindo à Selva Venenosa de Vyr (Cap. VI)! Fale com Nyra Astria [F] no Pântano de Esporos.",
                    "✦ Welcome to Poisonous Jungle of Vyr (Ch. VI)! Speak with Nyra Astria [F] in the Spore Swamp."), 4.8f);
            }
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(
                _heroActor.position.x,
                _heroActor.position.z,
                _heroActor.eulerAngles.y,
                SelvaVyrIds.SceneName);
            targetSession.CurrentSaveLocationLabel = $"Selva de Vyr · {SelvaVyrWorldData.GetZoneDisplayName(CurrentZone)}";
            if (_progress != null)
                targetSession.SaveSelvaVyrProgress(_progress.ToSaveString());
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private void OnDisable()
        {
            ClearMapWalkPath(clearMoveTarget: true);
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("selva_vyr_modal", false);
            HideLegacyTargetAndOverheadUi();
            HidePlanetaryOverlay();
        }

        private void OnDestroy()
        {
            ClearMapWalkPath(clearMoveTarget: true);
            _smartOccluderFader.RestoreAll();
            DisposePlanetaryMonsters();
            _combatService?.Dispose();
            CleanupUnifiedSelvaVyrHudSubscriptions();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("selva_vyr_modal", false);
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
        }

        private void Update()
        {
            if (_world == null || _heroActor == null) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            TickAmbientWorldVfx(dt);
            TickToast(dt);
            PollGlobalShortcutsInSelvaVyr();

            bool hideTargetUi = MenuOpenState.BigMapOpen || MenuOpenState.IsAnyFullMenuOpen;
            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput(dt);
                TickHeroLocomotionAndGroundClick(dt);
                TickNyraCompanionFollowAndBreath(dt);
                TickCombatAndEnemies(dt);
                TickDilemmaHordeCompletionParity();
                TickPlanetaryMonsters(dt, uiBlocked: hideTargetUi);
                TickInteractionProximityAndPrompt(dt);
            }
            else
            {
                if (_isRewindingDeath && _hasMapWalkTarget)
                    ClearMapWalkPath(clearMoveTarget: true);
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
            float sx = SelvaVyrWorldData.DefaultSpawnX;
            float sz = SelvaVyrWorldData.DefaultSpawnZ;
            float syaw = 0f;

            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                bool sceneMatches = string.IsNullOrEmpty(_session.CurrentSaveSceneName)
                    || string.Equals(_session.CurrentSaveSceneName, SelvaVyrIds.SceneName, StringComparison.OrdinalIgnoreCase);
                if (sceneMatches && (Mathf.Abs(_session.HeroWorldX) > 0.01f || Mathf.Abs(_session.HeroWorldZ) > 0.01f))
                {
                    float candidateY = SelvaVyrWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool ok);
                    if (ok)
                    {
                        sx = _session.HeroWorldX;
                        sz = _session.HeroWorldZ;
                        syaw = _session.HeroYawDegrees;
                        _floorY = candidateY;
                    }
                }
            }

            _floorY = SelvaVyrWorldData.SampleWalkableFloorY(sx, sz, out _);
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
                _heroActor.name = "Hero_SelvaVyr";
                _heroActor.position = new Vector3(sx, _floorY + _heroRig.FootOffsetY, sz);
                _heroActor.rotation = Quaternion.Euler(0f, syaw, 0f);
                if (_heroUnit != null)
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, _heroUnit, _session?.Avatar);
            }
            else
            {
                var fb = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_SelvaVyr";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }

            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, "Scene_SelvaVyr");
        }

        private void ApplySavedWorldVisualState()
        {
            if (_world == null || _progress == null) return;

            UpdateMotherFlowerBeaconColor(SelvaVyrInteractKind.MotherFlowerAlpha, _progress.MotherFlowerAlphaPollinated);
            UpdateMotherFlowerBeaconColor(SelvaVyrInteractKind.MotherFlowerBeta, _progress.MotherFlowerBetaPollinated);
            UpdateMotherFlowerBeaconColor(SelvaVyrInteractKind.MotherFlowerGamma, _progress.MotherFlowerGammaPollinated);

            if (_progress.DredgeBarrierOpened)
                SetDredgeBarrierVisualOpen(true);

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

            if (_world.LifeCrystalAltarRoot != null)
                _world.LifeCrystalAltarRoot.SetActive(_progress.AlchemistBossDefeated && !_progress.CrystalClaimed);

            if (_progress.NyraRecruited)
                ActivateNyraCompanionInField();
        }

        private void UpdateMotherFlowerBeaconColor(SelvaVyrInteractKind kind, bool pollinated)
        {
            if (_world == null || !_world.MotherFlowerBeacons.TryGetValue(kind, out var mr) || mr == null || mr.sharedMaterial == null)
                return;
            Color col = pollinated ? new Color(1.00f, 0.88f, 0.30f, 1f) : new Color(0.68f, 0.24f, 0.96f, 1f);
            if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", col);
            if (mr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                mr.sharedMaterial.EnableKeyword("_EMISSION");
                mr.sharedMaterial.SetColor("_EmissionColor", col * 2.8f);
            }
        }

        private void SetDredgeBarrierVisualOpen(bool open)
        {
            if (_world?.DredgeBarrierSporeWall != null)
                _world.DredgeBarrierSporeWall.SetActive(!open);
            if (_world?.DredgeBarrierVisualRoot != null)
            {
                Vector3 basePos = _world.DredgeBarrierClosedPosition;
                _world.DredgeBarrierVisualRoot.transform.position = open ? basePos + Vector3.up * 11.5f : basePos;
            }
        }

        private void ActivateNyraCompanionInField()
        {
            if (_world?.NyraNpcRoot != null)
                _world.NyraNpcRoot.SetActive(false);

            if (_nyraFollowActor != null) return;
            var nyraPrefab = Resources.Load<GameObject>("Models/Characters/Legendaries/Legendary_05_NyraAstria");
            if (nyraPrefab == null) return;

            Vector3 pos = _heroActor != null ? _heroActor.position + new Vector3(2.2f, 0f, -1.8f) : new Vector3(SelvaVyrWorldData.DefaultSpawnX + 2f, 0f, SelvaVyrWorldData.DefaultSpawnZ + 2f);
            var go = Instantiate(nyraPrefab);
            go.name = "Companion_NyraAstria";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            go.transform.position = pos;
            _nyraFollowActor = go.transform;
        }

        private void TickAmbientWorldVfx(float dt)
        {
            if (_world == null) return;
            float t = Time.time;

            for (int i = 0; i < _world.FloatingJellyfish.Count; i++)
            {
                var jf = _world.FloatingJellyfish[i];
                if (jf.Body == null) continue;
                float a = jf.Phase + t * jf.Speed;
                float x = jf.BasePos.x + Mathf.Cos(a) * jf.DriftRadius;
                float y = jf.BasePos.y + Mathf.Sin(t * 0.9f + jf.Phase) * jf.BobAmp;
                float z = jf.BasePos.z + Mathf.Sin(a) * jf.DriftRadius;
                jf.Body.position = new Vector3(x, y, z);
                jf.Body.Rotate(Vector3.up, 12f * dt, Space.Self);
            }

            float pulse = 0.85f + 0.25f * Mathf.Sin(t * 2.1f);
            for (int i = 0; i < _world.PulsingVenomMaterials.Count; i++)
            {
                var mat = _world.PulsingVenomMaterials[i];
                if (mat == null) continue;
                if (mat.HasProperty("_EmissionColor"))
                {
                    Color baseCol = i == 0 ? new Color(0.12f, 0.82f, 0.68f) : new Color(0.64f, 0.20f, 0.98f);
                    mat.SetColor("_EmissionColor", baseCol * (1.75f * pulse));
                }
                Vector2 scroll = i == 0
                    ? new Vector2(t * 0.018f, t * 0.012f)
                    : new Vector2(Mathf.Sin(t * 0.35f) * 0.06f + t * 0.025f, Mathf.Cos(t * 0.28f) * 0.06f + t * 0.032f);
                if (mat.HasProperty("_BaseMap")) mat.SetTextureOffset("_BaseMap", scroll);
                if (mat.HasProperty("_MainTex")) mat.SetTextureOffset("_MainTex", scroll);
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

        private bool IsSelvaBarrierBlocked(Vector3 cur, float candX, float candZ)
        {
            return _progress != null
                && !_progress.DredgeBarrierOpened
                && candZ > SelvaVyrWorldData.BarrierGateZ - 2.5f
                && cur.z <= SelvaVyrWorldData.BarrierGateZ - 1.5f
                && Mathf.Abs(candX - SelvaVyrWorldData.BarrierGateX) < SelvaVyrWorldData.BarrierGateHalfWidth;
        }

        private bool IsSelvaBarrierOrArenaBlocked(Vector3 cur, float candX, float candZ)
        {
            if (_progress == null || _progress.DredgeBarrierOpened) return false;
            if (IsSelvaBarrierBlocked(cur, candX, candZ)) return true;
            float sealedRadius = SelvaVyrWorldData.ArenaRadius + 2f;
            float curDx = cur.x - SelvaVyrWorldData.ArenaCenterX;
            float curDz = cur.z - SelvaVyrWorldData.ArenaCenterZ;
            float candDx = candX - SelvaVyrWorldData.ArenaCenterX;
            float candDz = candZ - SelvaVyrWorldData.ArenaCenterZ;
            return (curDx * curDx + curDz * curDz) >= sealedRadius * sealedRadius
                && (candDx * candDx + candDz * candDz) < sealedRadius * sealedRadius;
        }

        private bool TryStepSelvaCandidate(Vector3 cur, float candX, float candZ, out float nextFloorY, bool isFlight = false)
        {
            bool barrierBlocked = isFlight
                ? IsSelvaBarrierOrArenaBlocked(cur, candX, candZ)
                : IsSelvaBarrierBlocked(cur, candX, candZ);
            if (barrierBlocked) { nextFloorY = _floorY; return false; }
            if (isFlight)
            {
                if (Mathf.Abs(candX) > SelvaVyrWorldData.HalfExtentMeters || Mathf.Abs(candZ) > SelvaVyrWorldData.HalfExtentMeters)
                {
                    nextFloorY = _floorY;
                    return false;
                }
                float sampledY = SelvaVyrWorldData.SampleWalkableFloorY(candX, candZ, out bool flightWalkable);
                nextFloorY = flightWalkable ? sampledY : Mathf.Max(0f, sampledY);
                return true;
            }
            nextFloorY = SelvaVyrWorldData.SampleWalkableFloorY(candX, candZ, out bool nextWalkable);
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

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            if (_world == null || _heroActor == null || _isRewindingDeath)
                return false;
            if (_heroUnit != null && _heroUnit.CurrentHp <= 0)
                return false;
            if (_narrativeModalOpen || (_saveSlotsModal != null && _saveSlotsModal.IsOpen))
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
            {
                return false;
            }

            Vector3 hp = _heroActor.position;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    hp.x,
                    hp.z,
                    rx,
                    rz,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkPath(clearMoveTarget: true);
                return true;
            }

            _mapWalkPath.Clear();
            bool hasPath = nav.FindPathWorld(
                hp.x,
                hp.z,
                rx,
                rz,
                _mapWalkPath,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells);
            if (!hasPath || _mapWalkPath.Count == 0)
                _mapWalkPath.Clear();

            _mapWalkIndex = _mapWalkPath.Count > 1 ? 1 : 0;
            float finalY = SelvaVyrWorldData.SampleWalkableFloorY(rx, rz, out bool finalOk);
            _mapWalkFinalGoal = new Vector3(rx, finalOk ? finalY : _floorY, rz);
            _hasMapWalkTarget = true;
            _mapWalkStuckTimer = 0f;
            _mapWalkStuckAnchorPos = hp;
            _mapWalkStuckAnchorValid = true;
            _combatService?.CancelJackpotChase();
            ApplyCurrentMapWalkWaypoint();
            return true;
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            bool invalid = _isRewindingDeath
                || (_heroUnit != null && _heroUnit.CurrentHp <= 0)
                || !_hasMoveTarget
                || (_moveTargetPos - _mapWalkActiveWaypoint).sqrMagnitude > 0.0001f;
            if (!_hasMapWalkTarget || invalid)
            {
                if (_hasMapWalkTarget && invalid)
                    ClearMapWalkPath(clearMoveTarget: false);
                worldX = 0f;
                worldZ = 0f;
                return false;
            }

            worldX = _mapWalkFinalGoal.x;
            worldZ = _mapWalkFinalGoal.z;
            return true;
        }

        private void ClearMapWalkPath(bool clearMoveTarget)
        {
            _mapWalkPath.Clear();
            _mapWalkIndex = 0;
            _hasMapWalkTarget = false;
            _mapWalkFinalGoal = Vector3.zero;
            _mapWalkActiveWaypoint = Vector3.zero;
            _mapWalkStuckTimer = 0f;
            _mapWalkStuckAnchorPos = Vector3.zero;
            _mapWalkStuckAnchorValid = false;
            if (clearMoveTarget)
                _hasMoveTarget = false;
        }

        private void ApplyCurrentMapWalkWaypoint()
        {
            Vector3 wp;
            if (_mapWalkIndex >= 0 && _mapWalkIndex < _mapWalkPath.Count - 1)
            {
                NavPoint pt = _mapWalkPath[_mapWalkIndex];
                float wy = SelvaVyrWorldData.SampleWalkableFloorY(pt.X, pt.Z, out bool wOk);
                wp = new Vector3(pt.X, wOk ? wy : pt.Y, pt.Z);
            }
            else
            {
                wp = _mapWalkFinalGoal;
            }

            _mapWalkActiveWaypoint = wp;
            _moveTargetPos = wp;
            _hasMoveTarget = true;
        }

        private void TickHeroLocomotionAndGroundClick(float dt)
        {
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !UIInputBlocker.IsWorldPointerBlocked)
                HandleWorldLeftClick(mouse.position.ReadValue());

            if (_hasMapWalkTarget
                && (_isRewindingDeath
                    || (_heroUnit != null && _heroUnit.CurrentHp <= 0)
                    || !_hasMoveTarget
                    || (_moveTargetPos - _mapWalkActiveWaypoint).sqrMagnitude > 0.0001f))
            {
                ClearMapWalkPath(clearMoveTarget: false);
            }

            Vector3 wishDir = Vector3.zero;
            if (move.sqrMagnitude > 0.01f)
            {
                ClearMapWalkPath(clearMoveTarget: true);
                Quaternion yawQ = Quaternion.Euler(0f, OrbitYawDegrees, 0f);
                wishDir = (yawQ * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMapWalkTarget)
            {
                while (_mapWalkIndex < _mapWalkPath.Count - 1)
                {
                    NavPoint mid = _mapWalkPath[_mapWalkIndex];
                    float mdx = mid.X - _heroActor.position.x;
                    float mdz = mid.Z - _heroActor.position.z;
                    if (mdx * mdx + mdz * mdz <= 1.35f * 1.35f)
                    {
                        _mapWalkIndex++;
                        ApplyCurrentMapWalkWaypoint();
                    }
                    else
                    {
                        break;
                    }
                }

                if (MapDoubleClickWalkRules.HasArrivedXZ(
                        _heroActor.position.x,
                        _heroActor.position.z,
                        _mapWalkFinalGoal.x,
                        _mapWalkFinalGoal.z,
                        MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                {
                    ClearMapWalkPath(clearMoveTarget: true);
                }
                else
                {
                    Vector3 toTarget = _moveTargetPos - _heroActor.position;
                    toTarget.y = 0f;
                    if (toTarget.sqrMagnitude > 0.0025f)
                        wishDir = toTarget.normalized;
                    else
                        ClearMapWalkPath(clearMoveTarget: true);
                }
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
                SelvaVyrWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
                if (!curOk)
                {
                    _heroIgnoreScratch[0] = _heroActor;
                    if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                            cur,
                            (Vector3 p, out float gy) =>
                            {
                                if (IsSelvaBarrierBlocked(cur, p.x, p.z)) { gy = _floorY; return false; }
                                gy = SelvaVyrWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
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
                    : SlideSelvaVyrBodyStep(_heroActor, cur, cur + wishDir * stepLen, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius);
                float dx = next.x - cur.x;
                float dz = next.z - cur.z;
                if (TryStepSelvaCandidate(cur, cur.x + dx, cur.z + dz, out float nextFloorY, isMountFlight))
                {
                    cur.x += dx; cur.z += dz; _floorY = nextFloorY;
                }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepSelvaCandidate(cur, cur.x + dx, cur.z, out float yX, isMountFlight))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepSelvaCandidate(cur, cur.x, cur.z + dz, out float yZ, isMountFlight))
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
                        if (TryStepSelvaCandidate(cur, rx, rz, out float ry, isMountFlight))
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
                    }
                }

                Quaternion targetRot = Quaternion.LookRotation(wishDir, Vector3.up);
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, targetRot, 1f - Mathf.Exp(-12f * dt));

                if (GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow && !_orbitDragging && Mathf.Abs(move.x) > 0.15f)
                    OrbitYawDegrees = Mathf.LerpAngle(OrbitYawDegrees, _heroActor.eulerAngles.y, 1f - Mathf.Exp(-2.4f * dt));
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

            // Poças de veneno ácido com dano ambiental (protegido fora das poças e sobre passarelas elevadas de raízes!)
            _venomHazardTick -= dt;
            if (!isMountFlight && _venomHazardTick <= 0f)
            {
                bool inSurfacePool = SelvaVyrWorldData.IsSurfaceAcidVenomPool(cur.x, cur.z);
                bool inDeepLagoon = SelvaVyrWorldData.IsVenomLagoonOrGorge(cur.x, cur.z);
                float checkY = SelvaVyrWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool onDeck);
                bool acidMitigated = _world?.HabitatDirector != null && _world.HabitatDirector.IsAcidMitigated;
                bool exposedToVenom = !acidMitigated && ((inSurfacePool && cur.y <= _floorY + 0.65f)
                                   || (inDeepLagoon && !onDeck && cur.y <= checkY + 0.5f));
                if (exposedToVenom)
                {
                    _venomHazardTick = 1.15f;
                    ApplyDamageToHero(Mathf.Max(22, _heroUnit != null ? _heroUnit.MaxHp / 20 : 40), "VENENO ÁCIDO DE VYR", DamagePopupKind.Poison);
                }
            }

            EnforceSelvaVyrCharacterBodySeparation();

            if (_hasMapWalkTarget)
            {
                Vector3 afterPos = _heroActor.position;
                if (!_mapWalkStuckAnchorValid)
                {
                    _mapWalkStuckAnchorPos = afterPos;
                    _mapWalkStuckAnchorValid = true;
                    _mapWalkStuckTimer = 0f;
                }
                else
                {
                    float pdx = afterPos.x - _mapWalkStuckAnchorPos.x;
                    float pdz = afterPos.z - _mapWalkStuckAnchorPos.z;
                    if (pdx * pdx + pdz * pdz >= MapWalkStuckMinProgressMeters * MapWalkStuckMinProgressMeters)
                    {
                        _mapWalkStuckAnchorPos = afterPos;
                        _mapWalkStuckTimer = 0f;
                    }
                    else
                    {
                        _mapWalkStuckTimer += dt;
                        if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                            ClearMapWalkPath(clearMoveTarget: true);
                    }
                }
            }
        }

        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _selvaBodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(24);
        private readonly List<WorldBodyHandle> _selvaHandleScratch = new List<WorldBodyHandle>(24);

        private Vector3 SlideSelvaVyrBodyStep(Transform mover, Vector3 from, Vector3 desired, float moverRadius)
        {
            _selvaBodyScratch.Clear();
            if (_heroActor != null && _heroActor != mover && _heroActor.gameObject.activeInHierarchy)
                _selvaBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_heroActor.position.x, _heroActor.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, true, 1.35f));
            if (_nyraFollowActor != null && _nyraFollowActor != mover && _nyraFollowActor.gameObject.activeInHierarchy)
                _selvaBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_nyraFollowActor.position.x, _nyraFollowActor.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius, true, 1.0f));
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || e.Root == mover || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                float dx = ep.x - from.x, dz = ep.z - from.z;
                if (dx * dx + dz * dz > 144f) continue;
                float r = e.Spec.IsFinalBoss ? 1.45f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f);
                _selvaBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(ep.x, ep.z, r, false, 0f));
            }
            CollectPlanetarySolidBodies(from, 144f, _selvaBodyScratch);
            if (_selvaBodyScratch.Count == 0) return desired;
            return WorldCharacterBodyConflictResolver.SlideStepAroundBodies(from, desired, moverRadius, _selvaBodyScratch, out _);
        }

        private void EnforceSelvaVyrCharacterBodySeparation()
        {
            if (_heroActor == null) return;
            bool heroFlying = _session != null && _session.IsMounted && _session.ActiveMountMode == MountTravelMode.Flight;
            _selvaHandleScratch.Clear();
            int heroIdx = -1;
            if (!heroFlying)
            {
                heroIdx = 0;
                _selvaHandleScratch.Add(new WorldBodyHandle(_heroActor, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, true, 1.35f));
            }
            int compIdx = -1;
            if (_nyraFollowActor != null && _nyraFollowActor.gameObject.activeInHierarchy)
            {
                compIdx = _selvaHandleScratch.Count;
                _selvaHandleScratch.Add(new WorldBodyHandle(_nyraFollowActor, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius, true, 1.0f));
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
                _selvaHandleScratch.Add(new WorldBodyHandle(e.Root, r, false, 0f));
            }
            CollectPlanetarySolidHandles(hp, 64f, _selvaHandleScratch);
            if (_selvaHandleScratch.Count < 2) return;
            WorldCharacterBodyConflictResolver.ResolveWorldOverlaps(
                _selvaHandleScratch,
                canStep: (idx, from, to) =>
                {
                    float fy = SelvaVyrWorldData.SampleWalkableFloorY(to.x, to.z, out bool ok);
                    return ok && Mathf.Abs(fy - from.y) <= 2.8f;
                },
                applyNewPos: (idx, p) =>
                {
                    float fy = SelvaVyrWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                    float y = ok ? fy : p.y;
                    if (idx == heroIdx)
                    {
                        _floorY = y;
                        _heroActor.position = new Vector3(p.x, y + (_heroRig != null ? _heroRig.FootOffsetY : 0f), p.z);
                    }
                    else if (idx == compIdx)
                    {
                        _nyraFollowActor.position = new Vector3(p.x, y, p.z);
                    }
                });
        }

        private void TickNyraCompanionFollowAndBreath(float dt)
        {
            if (_nyraFollowActor == null || _heroActor == null) return;
            Vector3 desired = _heroActor.position - _heroActor.forward * 2.5f + _heroActor.right * 1.9f;
            float gy = SelvaVyrWorldData.SampleWalkableFloorY(desired.x, desired.z, out bool ok);
            desired.y = ok ? gy : _floorY;

            Vector3 nPos = _nyraFollowActor.position;
            Vector3 delta = desired - nPos;
            delta.y = 0f;
            if (delta.magnitude > 1.35f)
            {
                Vector3 step = delta.normalized * Mathf.Min(delta.magnitude, HeroMoveSpeed * 1.18f * dt);
                Vector3 nextN = SlideSelvaVyrBodyStep(_nyraFollowActor, nPos, nPos + step, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius);
                float fy = SelvaVyrWorldData.SampleWalkableFloorY(nextN.x, nextN.z, out bool okStep);
                if (okStep)
                {
                    nPos = new Vector3(nextN.x, fy, nextN.z);
                    _nyraFollowActor.position = nPos;
                }
                _nyraFollowActor.rotation = Quaternion.Slerp(_nyraFollowActor.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), 10f * dt);
            }
            EnforceSelvaVyrCharacterBodySeparation();
            nPos = _nyraFollowActor.position;

            // Nyra Astria desfere Sopro Cósmico Elemental e regenera o herói com esporos dourados!
            _nyraSkillCooldown -= dt;
            if (_nyraSkillCooldown <= 0f)
            {
                int nyraDmg = Mathf.Max(85, (_heroUnit != null ? _heroUnit.EffectiveAtk : 220) * 6 / 10);
                bool fired = false;
                if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && Vector3.Distance(nPos, _selectedEnemy.Root.position) <= 22f)
                {
                    Vector3 aim = _selectedEnemy.Root.position - nPos;
                    aim.y = 0f;
                    if (aim.sqrMagnitude > 0.01f)
                        _nyraFollowActor.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up);
                    DealDamageToEnemy(_selectedEnemy, nyraDmg, isCrit: false, "NYRA · SOPRO CÓSMICO");
                    fired = true;
                }
                else if (TryFireCompanionAtPlanetaryTarget(_nyraFollowActor, 22f, nyraDmg, "NYRA · SOPRO CÓSMICO"))
                {
                    fired = true;
                }
                if (fired)
                {
                    _nyraSkillCooldown = CombatTuning.PlayerAdjustedSeconds(2.6f);
                    if (_heroUnit != null && _heroUnit.CurrentHp > 0 && _heroUnit.CurrentHp < _heroUnit.MaxHp)
                    {
                        int heal = Mathf.Max(25, _heroUnit.MaxHp / 25);
                        _heroUnit.CurrentHp = Mathf.Min(_heroUnit.MaxHp, _heroUnit.CurrentHp + heal);
                        FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.85f, heal, DamagePopupKind.Heal);
                    }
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

        private void HandleStationInteraction(SelvaVyrInteractableStation st)
        {
            if (st == null) return;
            switch (st.InteractKind)
            {
                case SelvaVyrInteractKind.Checkpoint:
                    ActivateCheckpoint(st.InteractRefId, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt, openSaveSlotsModal: true);
                    break;

                case SelvaVyrInteractKind.NyraCompanion:
                    OpenNyraRecruitmentModal();
                    break;

                case SelvaVyrInteractKind.CriaAlbinaDilemma:
                    OpenCriaAlbinaDilemmaModal();
                    break;

                case SelvaVyrInteractKind.MotherFlowerAlpha:
                case SelvaVyrInteractKind.MotherFlowerBeta:
                case SelvaVyrInteractKind.MotherFlowerGamma:
                    HandleMotherFlowerInteraction(st.InteractKind);
                    break;

                case SelvaVyrInteractKind.DredgeSporeBarrier:
                    HandleDredgeSporeBarrierInteraction();
                    break;

                case SelvaVyrInteractKind.NectarPurifyingFountain:
                    HealSquadAtPurifyingNectarFountain();
                    break;

                case SelvaVyrInteractKind.TreasureChest:
                case SelvaVyrInteractKind.SuperChest:
                    OpenSelvaVyrTreasureChest(st.InteractRefId, st.InteractKind == SelvaVyrInteractKind.SuperChest, st.DisplayNamePt, st.DisplayNameEn);
                    break;

                case SelvaVyrInteractKind.LifeCrystalAltar:
                    ClaimLifeCrystalFragment06();
                    break;

                case SelvaVyrInteractKind.MothershipExtractionPad:
                    ReturnToMotherShipFromSelvaVyr();
                    break;
            }
        }

        private void OpenNyraRecruitmentModal()
        {
            bool en = IsEnglish;
            var buttons = new List<(string, Action)>();
            if (!_progress.NyraRecruited)
            {
                buttons.Add((Tr("✦ Recrutar Nyra Astria (Híbrida Dracônica)", "✦ Recruit Nyra Astria (Draconic Hybrid)"), () =>
                {
                    _progress.NyraRecruited = true;
                    _session?.EnsureNyraAstriaInPlayerSquad();
                    ActivateNyraCompanionInField();
                    PersistProgress();
                    CloseNarrativeModal();
                    ShowToast(Tr(
                        "✦ Nyra Astria juntou-se ao Esquadrão com o Chicote Vivo Dracônico Estelar!",
                        "✦ Nyra Astria joined your squad with her Living Draconic Stellar Whip!"), 4.5f);
                }));
            }
            else
            {
                buttons.Add((Tr("Revisar A Respiração da Copa-Mãe", "Review Breath of the Mother-Canopy"), CloseNarrativeModal));
            }
            OpenNarrativeModal(SelvaVyrDialogueCatalog.GetNyraIntroTitle(en), SelvaVyrDialogueCatalog.GetNyraIntroBody(en), buttons, portraitKey: "nyra_astria");
        }

        private void OpenCriaAlbinaDilemmaModal()
        {
            bool en = IsEnglish;
            _progress.MetCriaAlbina = true;
            var buttons = new List<(string, Action)>();

            if (_progress.DilemmaChoice == SelvaVyrDilemmaChoice.None)
            {
                if (_progress.CanChooseThirdWay)
                {
                    buttons.Add((Tr(
                        "✦ [TERCEIRA VIA] Esporos de Contenção (3/3 Flores-Mãe · Salva Cria +130 Pó)",
                        "✦ [THIRD WAY] Containment Spores (3/3 Mother-Flowers · Saves Hatchling +130 Dust)"),
                        () => ResolveCriaAlbinaDilemma(SelvaVyrDilemmaChoice.ThirdWayContainmentSpores)));
                }
                buttons.Add((Tr(
                    "[COMPAIXÃO] Provação da Vida Frágil (Horda Brutal · Salva Cria +155 Pó)",
                    "[COMPASSION] Trial of Fragile Life (Brutal Horde · Saves Hatchling +155 Dust)"),
                    () => ResolveCriaAlbinaDilemma(SelvaVyrDilemmaChoice.CompassionFragileLife)));

                buttons.Add((Tr(
                    "[ATALHO] Caçada Direta (+450 SOB · Sacrifica a Cria Albina)",
                    "[SHORTCUT] Direct Hunt (+450 SOB · Sacrifices Albino Hatchling)"),
                    () => ResolveCriaAlbinaDilemma(SelvaVyrDilemmaChoice.ShortcutDirectHunt)));
            }
            else
            {
                buttons.Add((Tr("Acalmar o Berçário & Restaurar HP/MP", "Soothe the Nursery & Restore Squad HP/MP"), () =>
                {
                    CloseNarrativeModal();
                    HealSquadAtPurifyingNectarFountain();
                }));
            }

            // No dedicated portrait exists for Cria Albina in CharacterPortraitCatalog / Textures/UI/Portraits/.
            OpenNarrativeModal(SelvaVyrDialogueCatalog.GetCriaAlbinaTitle(en), SelvaVyrDialogueCatalog.GetCriaAlbinaBody(_progress, en), buttons, portraitKey: "");
        }

        private void ResolveCriaAlbinaDilemma(SelvaVyrDilemmaChoice choice)
        {
            if (_progress == null || _progress.DilemmaChoice != SelvaVyrDilemmaChoice.None || choice == SelvaVyrDilemmaChoice.None)
                return;
            if (choice == SelvaVyrDilemmaChoice.ThirdWayContainmentSpores && !_progress.CanChooseThirdWay)
            {
                ShowToast(Tr(
                    "Polinize as 3 Flores-Mãe antes de escolher a Terceira Via.",
                    "Pollinate all 3 Mother-Flowers before choosing the Third Way."), 3.8f);
                return;
            }

            _progress.DilemmaChoice = choice;
            ChapterConsequenceStance stance;
            bool canPayBonus = choice != SelvaVyrDilemmaChoice.ShortcutDirectHunt || _session?.Inventory != null;
            bool paidBonus = _session != null && canPayBonus && _session.TryMarkDilemmaRewardPaid(6);
            if (choice == SelvaVyrDilemmaChoice.ShortcutDirectHunt)
            {
                stance = ChapterConsequenceStance.ShortcutAtCost;
                if (paidBonus) _session.Inventory.Gold += 450;
            }
            else if (choice == SelvaVyrDilemmaChoice.CompassionFragileLife)
            {
                stance = ChapterConsequenceStance.CompassionBrutalHorde;
                if (paidBonus) _session.CrystalDust += 155;
            }
            else
            {
                stance = ChapterConsequenceStance.AwakenedThirdWay;
                if (paidBonus) _session.CrystalDust += 130;
            }

            if (_session?.MainStory != null)
            {
                if (_session.MainStory.CurrentChapterIndex == 6)
                    _session.MainStory.SelectedChapterStance = stance;
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(_session.MainStory, 6, stance);
            }

            SpawnDilemmaHordeReinforcementsIfNeeded();
            if (_session?.MainStory != null && _session.MainStory.CurrentChapterIndex == 6)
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

            string shortcutSuffixPt = paidBonus ? "(+450 SOB)" : "(bônus já resgatado)";
            string shortcutSuffixEn = paidBonus ? "(+450 SOB)" : "(bonus already claimed)";
            string msg = choice == SelvaVyrDilemmaChoice.ThirdWayContainmentSpores
                ? Tr("✦ TERCEIRA VIA ATIVADA! Esporos de Contenção salvaram a Cria Albina e abriram o acesso à Draga!",
                     "✦ THIRD WAY ACTIVATED! Containment Spores saved the Albino Hatchling and opened access to the Dredge!")
                : choice == SelvaVyrDilemmaChoice.CompassionFragileLife
                    ? Tr("PROVAÇÃO DA VIDA FRÁGIL! Cria Albina protegida — reforços tóxicos avançam no Santuário da Draga!",
                         "TRIAL OF FRAGILE LIFE! Albino Hatchling protected — toxic reinforcements advance at the Dredge Sanctuary!")
                    : Tr($"ATALHO DA CAÇADA DIRETA {shortcutSuffixPt}. O bloqueio da Comporta Alquímica foi forçado.",
                         $"DIRECT HUNT SHORTCUT {shortcutSuffixEn}. The Alchemical Floodgate blockade has been forced open.");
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
            if (_progress.DilemmaChoice == SelvaVyrDilemmaChoice.None) return;
            if (_session.MainStory.CurrentChapterIndex != 6 || _session.MainStory.ChapterHordeCleared) return;
            if (_progress.DilemmaChoice == SelvaVyrDilemmaChoice.ThirdWayContainmentSpores)
            {
                if (!HasAliveDilemmaWaveEnemies())
                    _session.MainStory.ChapterHordeCleared = true;
                return;
            }
            if (_progress.DilemmaChoice == SelvaVyrDilemmaChoice.CompassionFragileLife
                && _dilemmaHordeSpawned
                && HasAnySpawnedDilemmaWaveEnemy()
                && !HasAliveDilemmaWaveEnemies())
            {
                _session.MainStory.ChapterHordeCleared = true;
                ShowToast(Tr(
                    "Horda do dilema derrotada! Provação concluída — o Cristal da Vida poderá ser reivindicado após o chefe.",
                    "Dilemma horde cleared! Trial complete — the Life Crystal can be claimed after defeating the boss."), 4.4f);
                _questTracker?.Refresh(_session);
            }
        }

        private readonly SelvaVyrPollinationEnigma _pollinationEnigma = new SelvaVyrPollinationEnigma();

        private void HydratePollinationEnigmaFromProgress()
        {
            if (_progress == null) return;
            bool flagSolved = _session != null && _session.IsPhaseEnigmaSolved(SelvaVyrPollinationEnigma.SolvedFlagId);
            if (flagSolved && !_progress.CanopyBreathSolved)
            {
                _progress.MotherFlowerAlphaPollinated = true;
                _progress.MotherFlowerBetaPollinated = true;
                _progress.MotherFlowerGammaPollinated = true;
            }
            else if (_progress.CanopyBreathSolved && _session != null && !flagSolved)
            {
                _session.MarkPhaseEnigmaSolved(SelvaVyrPollinationEnigma.SolvedFlagId);
            }
            _pollinationEnigma.RestoreFromProgress(_progress);
            _progress.MotherFlowerAlphaPollinated = _pollinationEnigma.IsFlowerPollinated(0);
            _progress.MotherFlowerBetaPollinated = _pollinationEnigma.IsFlowerPollinated(1);
            _progress.MotherFlowerGammaPollinated = _pollinationEnigma.IsFlowerPollinated(2);
        }

        private void HandleMotherFlowerInteraction(SelvaVyrInteractKind kind)
        {
            if (_progress.CanopyBreathSolved || (_session != null && _session.IsPhaseEnigmaSolved(SelvaVyrPollinationEnigma.SolvedFlagId)))
            {
                ShowToast(Tr("A Respiração da Copa-Mãe já foi purificada (100%).", "The Breath of the Mother-Canopy is already restored (100%)."), 2.8f);
                return;
            }

            int flowerIdx = kind == SelvaVyrInteractKind.MotherFlowerAlpha ? 0
                : (kind == SelvaVyrInteractKind.MotherFlowerBeta ? 1 : 2);

            bool ok = _pollinationEnigma.TryPollinateFlower(flowerIdx);
            _progress.MotherFlowerAlphaPollinated = _pollinationEnigma.IsFlowerPollinated(0);
            _progress.MotherFlowerBetaPollinated = _pollinationEnigma.IsFlowerPollinated(1);
            _progress.MotherFlowerGammaPollinated = _pollinationEnigma.IsFlowerPollinated(2);

            UpdateMotherFlowerBeaconColor(SelvaVyrInteractKind.MotherFlowerAlpha, _progress.MotherFlowerAlphaPollinated);
            UpdateMotherFlowerBeaconColor(SelvaVyrInteractKind.MotherFlowerBeta, _progress.MotherFlowerBetaPollinated);
            UpdateMotherFlowerBeaconColor(SelvaVyrInteractKind.MotherFlowerGamma, _progress.MotherFlowerGammaPollinated);

            if (_pollinationEnigma.IsSolved)
            {
                _session?.MarkPhaseEnigmaSolved(SelvaVyrPollinationEnigma.SolvedFlagId);
            }
            PersistProgress();

            if (!ok)
            {
                ShowToast(Tr(_pollinationEnigma.CurrentHint), 4.6f);
                return;
            }

            string toast = Tr(_pollinationEnigma.CurrentHint);
            if (_progress.CanopyBreathSolved)
            {
                toast += Tr(
                    " · RESPIRAÇÃO DA COPA-MÃE COMPLETA! Socorra a Cria Albina (06c) ou abra a Barreira de Esporos!",
                    " · BREATH OF THE MOTHER-CANOPY SOLVED! Aid the Albino Hatchling (06c) or open the Spore Barrier!");
            }
            ShowToast(toast, 4.8f);
        }

        private void HandleDredgeSporeBarrierInteraction()
        {
            if (_progress.DredgeBarrierOpened)
            {
                ShowToast(Tr("A Barreira de Esporos / Comporta Alquímica já está aberta.", "The Spore Barrier is already open."), 2.4f);
                return;
            }

            if (!_progress.CanOpenDredgeBarrier)
            {
                ShowToast(Tr(
                    $"Barreira de Esporos selada! Polinize as 3 Flores-Mãe ({_progress.MotherFlowersPollinatedCount}/3 em 06a/06b) ou resolva o Dilema no Berçário (06c Leste).",
                    $"Spore Barrier sealed! Pollinate the 3 Mother-Flowers ({_progress.MotherFlowersPollinatedCount}/3 in 06a/06b) or decide the Nursery Dilemma (06c East)."), 4.6f);
                return;
            }

            _progress.DredgeBarrierOpened = true;
            SetDredgeBarrierVisualOpen(true);
            PersistProgress();
            ShowToast(Tr(
                "✦ BARREIRA DE ESPOROS ABERTA! Invada a Arena da Draga Incendiária e enfrente o Alquimista Corrompido da Ordem!",
                "✦ SPORE BARRIER OPENED! Enter the Incendiary Dredge Arena and confront the Corrupted Order Alchemist!"), 4.8f);
        }

        private void HealSquadAtPurifyingNectarFountain()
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
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, _heroUnit != null ? _heroUnit.MaxHp : 900, DamagePopupKind.Heal);
            _unifiedCompactHud?.Refresh(_session);
            ShowToast(Tr(
                "✦ Fonte de Néctar Purificador: 100% de HP/MP restaurados e venenos purificados!",
                "✦ Purifying Nectar Fountain: 100% HP & MP restored and all venom cleansed!"), 3.4f);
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
                    float gy = SelvaVyrWorldData.SampleWalkableFloorY(pt.x, pt.z, out bool ok);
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

        private void OpenSelvaVyrTreasureChest(string chestId, bool isSuper, string slotDisplayNamePt = null, string slotDisplayNameEn = null)
        {
            if (string.IsNullOrEmpty(chestId) || _progress.OpenedChests.Contains(chestId)) return;
            _progress.OpenedChests.Add(chestId);
            if (_world != null && _world.ChestRoots.TryGetValue(chestId, out var go) && go != null)
                go.SetActive(false);

            string rawName = IsEnglish && !string.IsNullOrWhiteSpace(slotDisplayNameEn)
                ? slotDisplayNameEn
                : slotDisplayNamePt;
            string chestDisplayName = StripOpenVerb(rawName);
            if (string.IsNullOrWhiteSpace(chestDisplayName))
                chestDisplayName = isSuper ? "Super Baú da Draga Alquímica" : "Baú de Esporos de Vyr";

            var chestKind = isSuper ? TreasureChestKind.Super : TreasureChestKind.Common;
            var rng = new System.Random(chestId.GetHashCode() ^ System.Environment.TickCount);
            var res = TreasureChestCatalog.RollChestContents(
                chestId,
                SelvaVyrIds.SpacePlanetId,
                rng,
                planetDangerLevel: 5,
                chestKind: chestKind,
                displayName: chestDisplayName);
            _session?.TreasureChests?.MarkOpened(chestId, res != null && res.IsJackpot, chestKind);

            int gold = res != null ? res.GoldEarned : (isSuper ? 960 : 420);
            int dust = res != null ? res.CrystalDustEarned : 0;
            var itemSummaries = new List<string>();
            int droppedOverflowCount = 0;
            Vector3 dropPos = _heroActor != null ? _heroActor.position : new Vector3(SelvaVyrWorldData.DefaultSpawnX, _floorY, SelvaVyrWorldData.DefaultSpawnZ);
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
                            DropOverflowItemOnGround(new RolledDropResult
                            {
                                ItemId = d.ItemId,
                                Quantity = qty,
                                RarityTier = d.RarityTier
                            }, dropPos);
                            droppedOverflowCount++;
                        }
                        string nm = ItemCatalog.Get(d.ItemId)?.Name ?? d.ItemId;
                        itemSummaries.Add(qty > 1 ? $"{qty}x {nm}" : nm);
                    }
                }
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);

            var rewardParts = new List<string> { $"+{gold} SOB" };
            if (dust > 0)
                rewardParts.Add(Tr($"+{dust} Pó de Estrela", $"+{dust} Star Dust"));
            string itemsText = itemSummaries.Count > 0
                ? string.Join(", ", itemSummaries)
                : Tr("Relíquias da Copa-Mãe", "Mother-Canopy Relics");
            rewardParts.Add(itemsText);
            string summary = string.Join(" · ", rewardParts);

            string chestLabelPt = isSuper ? "SUPER BAÚ" : "BAÚ";
            string chestLabelEn = isSuper ? "SUPER CHEST" : "CHEST";
            string msg = droppedOverflowCount > 1
                ? Tr($"{chestLabelPt} ABERTO: {summary} (inventário cheio — {droppedOverflowCount} itens caíram no chão!)",
                     $"{chestLabelEn} OPENED: {summary} (inventory full — {droppedOverflowCount} items dropped on ground!)")
                : droppedOverflowCount == 1
                    ? Tr($"{chestLabelPt} ABERTO: {summary} (inventário cheio — item caiu no chão!)",
                         $"{chestLabelEn} OPENED: {summary} (inventory full — item dropped on ground!)")
                    : Tr($"{chestLabelPt} ABERTO: {summary}!",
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

        private void ClaimLifeCrystalFragment06()
        {
            if (!_progress.AlchemistBossDefeated)
            {
                ShowToast(Tr("Derrote o Alquimista Corrompido da Ordem primeiro!", "Defeat the Corrupted Order Alchemist first!"), 3.0f);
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
            _progress.Chapter06Completed = true;
            if (_world?.LifeCrystalAltarRoot != null)
                _world.LifeCrystalAltarRoot.SetActive(false);

            if (_session != null)
            {
                if (_session.MainStory != null && _session.MainStory.CurrentChapterIndex == 6 && _progress.DilemmaChoice != SelvaVyrDilemmaChoice.None)
                    _session.MainStory.ChapterHordeCleared = true;
                _session.CompleteChapter06SelvaVyr(out _);
                if (_session.Journey == null || (!_session.Journey.CosmicAct07Completed && !_session.Journey.Chapter07Completed))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act7Id;
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);

            bool en = IsEnglish;
            var buttons = new List<(string, Action)>
            {
                (Tr("✦ Retornar à Nave-Mãe Planetária (Próx.: Cap. VII Fenda dos Destroços)", "✦ Return to Planetary Mothership (Next: Ch. VII Debris Rift)"), ReturnToMotherShipFromSelvaVyr),
                (Tr("Continuar Explorando a Selva de Vyr", "Continue Exploring Jungle of Vyr"), CloseNarrativeModal)
            };
            OpenNarrativeModal(SelvaVyrDialogueCatalog.GetChapterVictoryTitle(en), SelvaVyrDialogueCatalog.GetChapterVictoryBody(_progress, en), buttons, portraitKey: "nyra_astria");
        }

        private static readonly string[] CheckpointPriorityOrder =
        {
            SelvaVyrIds.Checkpoint03Nursery,
            SelvaVyrWorldData.Checkpoint05NectarSpring,
            SelvaVyrIds.Checkpoint02Canopy,
            SelvaVyrWorldData.Checkpoint04Mangrove,
            SelvaVyrIds.Checkpoint01Spores
        };

        private void ResolveLastActivatedCheckpointPosition(out float rx, out float rz)
        {
            rx = SelvaVyrWorldData.DefaultSpawnX;
            rz = SelvaVyrWorldData.DefaultSpawnZ;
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
                if (st == null || st.InteractKind != SelvaVyrInteractKind.Checkpoint) continue;
                if (!string.Equals(st.InteractRefId, chosenId, StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 candidate = st.transform.position + new Vector3(2.8f, 0f, 0f);
                SelvaVyrWorldData.SampleWalkableFloorY(candidate.x, candidate.z, out bool ok);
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
            float px = _heroActor != null ? _heroActor.position.x : SelvaVyrWorldData.DefaultSpawnX;
            float pz = _heroActor != null ? _heroActor.position.z : SelvaVyrWorldData.DefaultSpawnZ;
            float pyaw = _heroActor != null ? _heroActor.eulerAngles.y : 0f;

            _session.ActivateAndPersistCheckpoint(cpId, label, SelvaVyrIds.SceneName, out int savedSlot, px, pz, pyaw);
            _unifiedCompactHud?.Refresh(_session);

            string xpNote = consolidatedXp > 0L
                ? Tr($" (+{consolidatedXp:N0} XP consolidado)", $" (+{consolidatedXp:N0} XP consolidated)")
                : "";
            ShowToast(savedSlot > 0
                ? Tr($"✦ Checkpoint Salvo no Slot {savedSlot}{xpNote}!", $"✦ Checkpoint Saved to Slot {savedSlot}{xpNote}!")
                : Tr($"✦ Checkpoint Salvo na Selva de Vyr{xpNote}!", $"✦ Checkpoint Saved in Jungle of Vyr{xpNote}!"), 3.8f);

            if (openSaveSlotsModal && _saveSlotsModal != null)
                _saveSlotsModal.Open(_session, label, () => ShowToast(Tr($"Save sincronizado em {label}.", $"Save synced at {label}.")));
        }

        public void ReturnToMotherShipFromSelvaVyr()
        {
            ClearMapWalkPath(clearMoveTarget: true);
            PersistProgress();
            if (_session != null)
            {
                if (_progress != null && (_progress.Chapter06Completed || _progress.CrystalClaimed)
                    && (_session.Journey == null || (!_session.Journey.CosmicAct07Completed && !_session.Journey.Chapter07Completed)))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act7Id;
                _session.EnterMotherShipDeck(PlanetDiscover.Core.World.MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private void PersistProgress()
        {
            if (_session != null && _progress != null)
                _session.SaveSelvaVyrProgress(_progress.ToSaveString());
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
            var z = SelvaVyrWorldData.ClassifyZone(_heroActor.position.x, _heroActor.position.z);
            if (z != CurrentZone)
            {
                CurrentZone = z;
                if (_zoneBannerText != null)
                    _zoneBannerText.text = $"SELVA DE VYR · {SelvaVyrWorldData.GetZoneDisplayName(z, IsEnglish).ToUpperInvariant()}";
            }
        }

        private void BuildOverlayHudAndModal()
        {
            var canvasGo = new GameObject("SelvaVyr_HudCanvas");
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
            brt.sizeDelta = new Vector2(580f, 38f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(0.52f, 1.00f, 0.78f), Vector2.zero, new Vector2(560f, 32f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = $"SELVA DE VYR · {SelvaVyrWorldData.GetZoneDisplayName(CurrentZone, IsEnglish).ToUpperInvariant()}";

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
                new Color(0.84f, 1.00f, 0.82f), Vector2.zero, new Vector2(740f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);

            // Modal Narrativo / Dilema Cósmico Ornamentado AAA
            _narrativeModalPanel = new GameObject("SelvaVyr_NarrativeModal", typeof(RectTransform));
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
                new Color(0.58f, 1.00f, 0.78f), Vector2.zero, new Vector2(740f, 44f));
            _narrativeModalTitle.fontStyle = FontStyle.Bold;

            var bodyCard = new GameObject("BodyCard", typeof(RectTransform));
            bodyCard.transform.SetParent(_narrativeModalPanel.transform, false);
            var bcrd = bodyCard.GetComponent<RectTransform>();
            bcrd.anchoredPosition = new Vector2(0f, 70f);
            bcrd.sizeDelta = new Vector2(760f, 236f);
            CosmicOrnateGraphic.Create(bodyCard.transform, "BodyFrame", CosmicOrnateStyle.Card, 11f);
            _narrativeModalBody = CreateUiText("Body", bodyCard.transform, _hudFont, 14, TextAnchor.UpperLeft,
                new Color(0.92f, 0.98f, 0.96f), Vector2.zero, new Vector2(720f, 210f));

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
            UIInputBlocker.SetModalOpen("selva_vyr_modal", true);
            modal.ShowInteractiveDialogue(
                speaker: title,
                portraitKey: portraitKey ?? "",
                body: body,
                choices: buttons,
                onClose: () =>
                {
                    _narrativeModalOpen = false;
                    UIInputBlocker.SetModalOpen("selva_vyr_modal", false);
                },
                closeLabel: Tr("Fechar [ESC]", "Close [ESC]"));
        }

        private void CloseNarrativeModal()
        {
            if (_unifiedDialogueModal != null && _unifiedDialogueModal.IsOpen) _unifiedDialogueModal.Close();
            if (_narrativeModalPanel != null) _narrativeModalPanel.SetActive(false);
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("selva_vyr_modal", false);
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
