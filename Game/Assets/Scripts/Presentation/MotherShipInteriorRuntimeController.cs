using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador Runtime AAA da Nave-Mãe Principal (`Scene_MotherShip_Base.unity`):
    /// - Auto-Bootstrap seguro: garante que os 3 cômodos 3D reais (`mothership_deck1/2/3`), seus 201 materiais PBR
    ///   (incluindo vidro ciano transparente do Reator e emissões) e os props do Ferreiro/Checkpoint estejam carregados!
    /// - 3 Câmeras Fixas Cinematográficas calibradas em FOV Vertical 16:9 exato do Blender (`35.98° / 41.56° / 34.64°`),
    ///   mantendo Deck 1 idêntico ao 2º print, Deck 2 enquadrando Elevador + Reator + Nicho inteiro do Ferreiro e Deck 3 reto.
    /// - Herói animado via `HeroRuntimeSpawnAndLocomotion` + `HeroAnimationController` respeitando gênero/perfil ativo,
    ///   com colisão contra obstáculos, deslizamento em paredes (`TryMoveWithSlide`) e ajuste real de piso/degraus (`SampleGroundY`).
    /// - Interações reais por proximidade (`<= 2.8m`) em todos os 3 cômodos:
    ///     * Deck 1: Mapa Estelar Holográfico / Console -> Modal de Viagem Planetária (limpa BuyBack e carrega `PlanetDiscover`); Elevador.
    ///     * Deck 2: Oficina do Anão -> `DwarfMerchantAndBlacksmithModal` real (condicional a `!KorrCityAbandoned`);
    ///               Checkpoint -> `SaveSlotsModalPanel` + `CheckpointBannerUI` (sem cura; descanso nas cabines cura); Núcleo Quântico; Elevador.
    ///     * Deck 3: Cozinha / Mesa de Banters / Cabines -> cura real 100% HP/MP da equipe + cenas/banters de `CrewDialogueAndBanterCatalog`.
    /// </summary>
    public sealed class MotherShipInteriorRuntimeController : MonoBehaviour
    {
        [Header("Câmera Principal & Estado Inicial")]
        public Camera ShipCamera;
        public MotherShipDeckLevel ActiveDeck = MotherShipDeckLevel.Level2_EngineRoom;
        public float HeroMoveSpeed = 5.4f;
        public float InteractionRadiusMeters = 2.85f;
        /// <summary>Raio em que a trava de visual procura o modelo de um ponto interagível da nave.</summary>
        public const float ShipSpotVisualRadiusMeters = 2.5f;

        [Header("Âncoras das 3 Câmeras Fixas (FOV Vertical 16:9 calibrado no Blender)")]
        public Transform Deck1CameraPos;
        public Transform Deck1CameraTarget;
        public float Deck1Fov = MotherShipInteriorGridData.Deck1VerticalFov;

        public Transform Deck2CameraPos;
        public Transform Deck2CameraTarget;
        public float Deck2Fov = MotherShipInteriorGridData.Deck2VerticalFov;

        public Transform Deck3CameraPos;
        public Transform Deck3CameraTarget;
        public float Deck3Fov = MotherShipInteriorGridData.Deck3VerticalFov;

        [Header("Referências dos Decks & Oficina do Anão")]
        public GameObject DwarfWorkshopConditionalGroup;
        public Transform Deck1HeroSpawn;
        public Transform Deck2HeroSpawn;
        public Transform Deck3HeroSpawn;

        private const string Deck1ModelResource = "Models/Ship/mothership_deck1_cockpit";
        private const string Deck2ModelResource = "Models/Ship/mothership_deck2_engineroom";
        private const string Deck3ModelResource = "Models/Ship/mothership_deck3_quarters";

        [Serializable]
        private sealed class RuntimeRoomMatEntry
        {
            public string name;
            public string materialName;
            public string albedo;
            public string normal;
            public string emissive;
            public string metallicMap;
            public float[] baseColor;
            public float metallic;
            public float smoothness;
            public float alpha;
            public string blendMode;
            public float[] emissionColor;
            public float emissionStrength;
        }

        [Serializable]
        private sealed class RuntimeRoomMatManifest
        {
            public string roomKey;
            public float camera_fov_vertical_deg_16_9;
            public RuntimeRoomMatEntry[] items;
        }

        private sealed class InteractableSpot
        {
            public string Id;
            public string Label;
            public MotherShipDeckLevel Deck;
            public Vector3 WorldPos;
            public bool RequiresDwarf;
            public Action OnInteract;
        }

        private GameSession _session;
        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _currentFloorY = 0.232f;
        private PetCompanionController _petController;
        public PetCompanionController PetController => _petController;

        private GameObject _deck1RoomRoot;
        private GameObject _deck2RoomRoot;
        private GameObject _deck3RoomRoot;
        private MotherShipDeckNavBounds _activeNavBounds;
        private readonly List<InteractableSpot> _interactables = new List<InteractableSpot>();

        // UI & Modais reais
        private UIThemeAndPanelManager _uiTheme;
        private CombatFloatingFeedbackController _feedback;
        private DwarfMerchantAndBlacksmithModal _dwarfModal;
        private SaveSlotsModalPanel _saveSlotsPanel;
        private CheckpointBannerUI _checkpointBanner;

        // HUD minimalista + Modais nativos da Nave (Mapa Estelar & Diálogo da Tripulação)
        private Canvas _hudCanvas;
        private Text _deckBannerText;
        private Text _promptText;
        private Text _toastText;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private System.Action _shipPromptClick;
        private float _toastTimer;

        private GameObject _starMapOverlay;
        private Transform _starMapListRoot;
        private GameObject _dialogueOverlay;
        private Text _dialogueTitleText;
        private Text _dialogueBodyText;

        public Transform HeroTransform => _heroActor;
        public Animator HeroAnimator => _heroActor != null ? _heroActor.GetComponentInChildren<Animator>(true) : null;
        public HeroAnimationController HeroAnimatorController => _heroRig?.AnimatorController;
        public float CurrentHeroGroundY => _currentFloorY;
        public float CurrentHeroGroundDelta => _heroActor != null
            ? HeroRuntimeSpawnAndLocomotion.ComputeGroundFootDelta(_heroActor, _currentFloorY)
            : 0f;

        private bool IsAnyModalOpen =>
            (_dwarfModal != null && _dwarfModal.IsVisibleOrClosing) || // fechando ainda segura o input
            (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing) ||
            (_starMapOverlay != null && _starMapOverlay.activeSelf) ||
            (_dialogueOverlay != null && _dialogueOverlay.activeSelf) ||
            (GetComponent<GameplayUiRuntime>() != null && GetComponent<GameplayUiRuntime>().IsBlockingWorld()) ||
            HudShortcutsMenu.IsAnyBlockingInput;

        private void Start()
        {
            InitializeMotherShipRuntime(KharDunSceneRuntimeController.SharedPhase1Session, createHud: true);
        }

        /// <summary>
        /// Inicialização determinística da Nave-Mãe (runtime real + validação GPU Stage 4B).
        /// </summary>
        public void InitializeMotherShipRuntime(GameSession session = null, bool createHud = true)
        {
            Time.timeScale = 1f;
            if (ShipCamera == null) ShipCamera = Camera.main;
            _session = session ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            if (LocalAccountDatabaseService.ActiveLoggedInAccount != null)
                _session.ActiveAccountId = LocalAccountDatabaseService.ActiveLoggedInAccount.AccountId;
            GameInputBindings.LoadForAccount(_session.ActiveAccountId);

            // Garante consistência do estado do Anão na Nave-Mãe (salvou Korr -> IsRescuedToShipEngineRoom = true)
            _session.ReconcileDwarfRescueStateForMotherShip();

            if (_session.ActiveMotherShipDeck == MotherShipDeckLevel.Level1_Cockpit ||
                _session.ActiveMotherShipDeck == MotherShipDeckLevel.Level2_EngineRoom ||
                _session.ActiveMotherShipDeck == MotherShipDeckLevel.Level3_CrewQuarters)
            {
                ActiveDeck = _session.ActiveMotherShipDeck;
            }

            if (createHud)
                EnsureEventSystem();
            EnsureRoomsAndPropsBootstrapped();
            if (createHud)
            {
                EnsureUiHostAndModals();
                GameplayUiRuntime.Ensure(gameObject, _session);
            }
            HD2DEnvironmentController.HarmonizeActiveSceneVolumes(false);

            SyncDwarfWorkshopVisibility();
            AttachDwarfNpcIdleAnimation();
            RebuildInteractableSpots();
            EnsureAnimatedHeroActor();
            if (createHud && _hudCanvas == null)
                BuildShipHudAndOverlays();
            if (createHud)
            {
                var menu = FindFirstObjectByType<HudShortcutsMenu>();
                menu?.SetHostFactory(BuildShortcutHost);
            }
            SwitchToDeck(ActiveDeck);

            if (Application.isPlaying)
            {
                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(ShipCamera);
                bgm?.SetBgmSuspended(false);
                bgm?.PlayBgm(GameBgmTrack.MotherShip);
                if (bgm != null)
                {
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }
            }
        }

        public void RespawnHeroAtActiveDeck()
        {
            if (_heroRig != null && _heroRig.AnimatorController != null)
                _heroRig.AnimatorController.DisposeGraphForBatch();
            if (_heroActor != null)
            {
                if (Application.isPlaying) Destroy(_heroActor.gameObject);
                else DestroyImmediate(_heroActor.gameObject);
            }
            _heroRig = null;
            _heroActor = null;
            EnsureAnimatedHeroActor();
            SwitchToDeck(ActiveDeck);
        }

        public void SimulateMotherShipMovementStep(Vector2 moveInput, float dt, bool sprint = false)
        {
            StepHeroWalkRelativeToFixedCamera(moveInput, dt, sprint);
            if (_heroRig != null && _heroRig.AnimatorController != null && !Application.isPlaying)
                _heroRig.AnimatorController.EvaluateGraphStepForBatch(dt);
            if (_heroActor != null && _heroRig != null)
                _heroRig.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _heroActor, _heroRig.AnimatorController, _heroRig.FootOffsetY, _currentFloorY, dt);
        }

        /// <summary>
        /// Chamado pelo `DwarfMerchantAndBlacksmithModal` após evoluir uma arma (+0..+11) para atualizar o brilho 3D na mão do herói.
        /// </summary>
        public void RefreshLiveHeroEquipment(GameSession session)
        {
            var s = session ?? _session;
            if (_heroRig == null || _heroRig.WeaponController == null || s == null) return;
            var leader = (s.PlayerSquad != null && s.PlayerSquad.Count > 0) ? s.PlayerSquad[0] : null;
            _heroRig.WeaponController.ApplyLoadoutForUnit(leader, _heroRig.ProfileId, s.WeaponEnchants);
        }

        public void SyncDwarfWorkshopVisibility()
        {
            bool abandoned = _session?.CenarioCBossDilemma != null && _session.CenarioCBossDilemma.KorrCityAbandoned;
            if (!abandoned)
                _session?.ReconcileDwarfRescueStateForMotherShip();

            if (DwarfWorkshopConditionalGroup != null)
                DwarfWorkshopConditionalGroup.SetActive(!abandoned);
        }

        private void AttachDwarfNpcIdleAnimation()
        {
            var dwarfGo = GameObject.Find("Socket_L2_DwarfNpc3D_Model3D");
            if (dwarfGo == null) return;
            // Reaplica PBR oficial do Anão no novo SkinnedMeshRenderer após o rigging Humanoid
            ApplyRuntimePropPbr(dwarfGo, "Textures/KharDun/npc_koor_dwarf_merchant");
            HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(
                dwarfGo, HeroMotionState.Negotiating, phaseOffsetSeconds: 0.45f, combatStance: false);
        }

        public void SwitchToDeck(MotherShipDeckLevel deck)
        {
            ActiveDeck = deck;
            _activeNavBounds = MotherShipInteriorGridData.GetNavBounds(deck);
            if (_session != null) _session.EnterMotherShipDeck(deck);

            // Ativa apenas o cômodo do deck atual (reduz em 3x o pico de VRAM/GPU e leitura de texturas 2K!)
            if (_deck1RoomRoot != null) _deck1RoomRoot.SetActive(deck == MotherShipDeckLevel.Level1_Cockpit);
            if (_deck2RoomRoot != null) _deck2RoomRoot.SetActive(deck == MotherShipDeckLevel.Level2_EngineRoom);
            if (_deck3RoomRoot != null) _deck3RoomRoot.SetActive(deck == MotherShipDeckLevel.Level3_CrewQuarters);
            if (DwarfWorkshopConditionalGroup != null)
            {
                bool abandoned = _session?.CenarioCBossDilemma != null && _session.CenarioCBossDilemma.KorrCityAbandoned;
                DwarfWorkshopConditionalGroup.SetActive(deck == MotherShipDeckLevel.Level2_EngineRoom && !abandoned);
            }

            Transform camPos = null;
            Transform camTgt = null;
            Transform spawn = null;
            float fov = MotherShipInteriorGridData.GetDefaultVerticalFov(deck);
            string deckLabel = "";

            switch (deck)
            {
                case MotherShipDeckLevel.Level1_Cockpit:
                    camPos = Deck1CameraPos;
                    camTgt = Deck1CameraTarget;
                    spawn = Deck1HeroSpawn;
                    fov = NormalizeVerticalFov(Deck1Fov, MotherShipInteriorGridData.Deck1VerticalFov);
                    deckLabel = "NAVE-MÃE · NÍVEL 1 — PONTE DE COMANDO (MAPA ESTELAR)";
                    break;

                case MotherShipDeckLevel.Level2_EngineRoom:
                    camPos = Deck2CameraPos;
                    camTgt = Deck2CameraTarget;
                    spawn = Deck2HeroSpawn;
                    fov = NormalizeVerticalFov(Deck2Fov, MotherShipInteriorGridData.Deck2VerticalFov);
                    deckLabel = "NAVE-MÃE · NÍVEL 2 — SALA DE MÁQUINAS & OFICINA DO ANÃO";
                    break;

                case MotherShipDeckLevel.Level3_CrewQuarters:
                    camPos = Deck3CameraPos;
                    camTgt = Deck3CameraTarget;
                    spawn = Deck3HeroSpawn;
                    fov = NormalizeVerticalFov(Deck3Fov, MotherShipInteriorGridData.Deck3VerticalFov);
                    deckLabel = "NAVE-MÃE · NÍVEL 3 — COZINHA & QUARTOS DA TRIPULAÇÃO";
                    break;
            }

            if (ShipCamera != null && camPos != null && camTgt != null)
            {
                ShipCamera.fieldOfView = fov;
                ShipCamera.transform.position = camPos.position;
                ShipCamera.transform.LookAt(camTgt.position, Vector3.up);
            }

            if (_heroActor != null)
            {
                Vector3 targetPos = spawn != null
                    ? spawn.position
                    : new Vector3(MotherShipInteriorGridData.GetDeckOffsetX(deck), _activeNavBounds.DefaultFloorY, 4.0f);

                if (!IsPointWalkableOnActiveDeck(targetPos, out float navFloorY))
                {
                    if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(targetPos, IsPointWalkableOnActiveDeck, out Vector3 snapped, out float snappedY))
                    {
                        targetPos = snapped;
                        navFloorY = snappedY;
                    }
                }

                float realGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(targetPos, navFloorY, _heroActor, null);
                _currentFloorY = realGroundY;
                float footOffset = _heroRig != null ? _heroRig.FootOffsetY : 0f;
                _heroActor.position = new Vector3(targetPos.x, realGroundY + footOffset, targetPos.z);

                // Orienta o herói olhando para dentro da sala (em pé, Y-up!)
                float spawnYaw = deck == MotherShipDeckLevel.Level2_EngineRoom ? 270f : 180f;
                _heroActor.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
            }

            if (_deckBannerText != null) _deckBannerText.text = deckLabel;
            _petController?.NotifyHeroTeleported();
            UpdatePetCompanion(0f);
            ShowToast($"Elevador: {deckLabel}");
        }

        private void EnsurePetController()
        {
            if (_petController != null) return;
            _petController = gameObject.GetComponent<PetCompanionController>()
                ?? gameObject.AddComponent<PetCompanionController>();
            _petController.EnsureRoot(transform);
        }

        private float SamplePetGroundY(Vector3 worldPos)
        {
            float fallbackY = IsPointWalkableOnActiveDeck(worldPos, out float navY) ? navY : _currentFloorY;
            return HeroRuntimeSpawnAndLocomotion.SampleGroundY(worldPos, fallbackY, _heroActor, null);
        }

        private void UpdatePetCompanion(float dt)
        {
            if (_session == null || _heroActor == null) return;
            EnsurePetController();
            _petController.UpdateLiveForActor(_session, _heroActor, SamplePetGroundY, dt, visible: true, isNight: false);
        }

        private void Update()
        {
            DesktopInputRouter.PollActiveDeviceAndRumble();
            if (_session?.PlanetConquest != null && _session.Galaxy != null)
                _session.PlanetConquest.TickColonyProduction(Time.deltaTime, _session.Galaxy);
            if ((_dialogueOverlay == null || !_dialogueOverlay.activeSelf)
                && (_starMapOverlay == null || !_starMapOverlay.activeSelf))
            {
                GameplayShortcutRouter.Poll(BuildShortcutHost());
            }

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f && _toastText != null)
                {
                    _toastText.text = "";
                    if (_toastText.transform.parent != null && _toastText.transform.parent.parent != null)
                        _toastText.transform.parent.parent.gameObject.SetActive(false);
                }
            }

            // Fechamento dos overlays nativos da Nave via ESC / Botão B
            if (_starMapOverlay != null && _starMapOverlay.activeSelf)
            {
                GameAudioManager.Instance?.PlayBgm(GameBgmTrack.CosmicStarMap);
                if (DesktopInputRouter.WasCloseModalPressed())
                {
                    _starMapOverlay.SetActive(false);
                    GameAudioManager.Instance?.PlayBgm(GameBgmTrack.MotherShip);
                }
                return;
            }
            if (Application.isPlaying && GameAudioManager.Instance != null &&
                GameAudioManager.Instance.CurrentBgm != GameBgmTrack.MotherShip)
            {
                GameAudioManager.Instance.PlayBgm(GameBgmTrack.MotherShip);
            }

            if (_dialogueOverlay != null && _dialogueOverlay.activeSelf)
            {
                if (DesktopInputRouter.WasCloseModalPressed() || DesktopInputRouter.WasInteractOrConfirmPressed())
                    CloseDialogueCard();
                return;
            }

            if (IsAnyModalOpen)
            {
                // Mantém o herói em Idle suave enquanto negocia ou salva
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                    _heroRig?.AnimatorController, Vector3.zero, _currentFloorY, Time.deltaTime, false, HeroMoveSpeed);
                return;
            }

            // Troca de andar pelo Elevador (Teclas 1/2/3 ou Q/E ou LB/RB no Controle)
            if (DesktopInputRouter.WasDigitPressed(1)) SwitchToDeck(MotherShipDeckLevel.Level1_Cockpit);
            else if (DesktopInputRouter.WasDigitPressed(2)) SwitchToDeck(MotherShipDeckLevel.Level2_EngineRoom);
            else if (DesktopInputRouter.WasDigitPressed(3)) SwitchToDeck(MotherShipDeckLevel.Level3_CrewQuarters);
            else if (DesktopInputRouter.WasTabPrevPressed())
            {
                int prev = ((int)ActiveDeck - 1) < 1 ? 3 : ((int)ActiveDeck - 1);
                SwitchToDeck((MotherShipDeckLevel)prev);
            }
            else if (DesktopInputRouter.WasTabNextPressed())
            {
                int next = ((int)ActiveDeck + 1) > 3 ? 1 : ((int)ActiveDeck + 1);
                SwitchToDeck((MotherShipDeckLevel)next);
            }

            UpdateHeroWalkRelativeToFixedCamera(Time.deltaTime);
            UpdatePetCompanion(Time.deltaTime);
            CheckNearestInteraction();
        }

        public GameplayShortcutHost BuildShortcutHost()
        {
            var ui = GameplayUiRuntime.Ensure(gameObject, _session);
            return ui.BuildHost(
                _session,
                "",
                toggleMap: ToggleStarMapFromShortcut,
                quickSave: () =>
                {
                    if (_session == null) return;
                    EnsureUiHostAndModals();
                    _saveSlotsPanel.Open(_session, "Nave-Mãe · Save Rápido");
                },
                cycleMinimap: null,
                tryCloseLegacy: () =>
                {
                    if (_starMapOverlay != null && _starMapOverlay.activeSelf)
                    {
                        _starMapOverlay.SetActive(false);
                        return true;
                    }
                    if (_dialogueOverlay != null && _dialogueOverlay.activeSelf)
                    {
                        CloseDialogueCard();
                        return true;
                    }
                    if (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing)
                    {
                        _saveSlotsPanel.Close();
                        return true;
                    }
                    if (_dwarfModal != null && _dwarfModal.IsVisibleOrClosing)
                        return true;
                    return false;
                });
        }

        private void ToggleStarMapFromShortcut()
        {
            if (_starMapOverlay != null && _starMapOverlay.activeSelf)
            {
                _starMapOverlay.SetActive(false);
                return;
            }
            OpenStarMapTravelModal();
        }

        private void UpdateHeroWalkRelativeToFixedCamera(float dt)
        {
            Vector2 move = DesktopInputRouter.GetMoveVector();
            bool isSprinting = DesktopInputRouter.IsSprintHeld();
            StepHeroWalkRelativeToFixedCamera(move, dt, isSprinting);
        }

        private void StepHeroWalkRelativeToFixedCamera(Vector2 move, float dt, bool isSprinting)
        {
            if (_heroActor == null || ShipCamera == null) return;
            if (_activeNavBounds == null) _activeNavBounds = MotherShipInteriorGridData.GetNavBounds(ActiveDeck);

            float footOffset = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            Vector3 actualVelocity = Vector3.zero;

            // Recupera posição se por acaso o herói cair fora dos limites caminháveis
            Vector3 currentFlatPos = new Vector3(_heroActor.position.x, _currentFloorY, _heroActor.position.z);
            if (!IsPointWalkableOnActiveDeck(currentFlatPos, out _))
            {
                if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(currentFlatPos, IsPointWalkableOnActiveDeck, out Vector3 snapped, out float snapY))
                {
                    float realY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(snapped, snapY, _heroActor, null);
                    _currentFloorY = realY;
                    currentFlatPos = new Vector3(snapped.x, realY, snapped.z);
                    _heroActor.position = new Vector3(snapped.x, realY + footOffset, snapped.z);
                }
            }

            if (move.sqrMagnitude > 0.001f)
            {
                Vector3 fwd = ShipCamera.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                Vector3 moveDir = fwd * move.y + right * move.x;
                if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

                float spd = isSprinting ? HeroMoveSpeed * 1.38f : HeroMoveSpeed;
                Vector3 desiredDelta = moveDir * (spd * dt);

                if (HeroRuntimeSpawnAndLocomotion.TryMoveWithSlide(currentFlatPos, desiredDelta, IsPointWalkableOnActiveDeck, out Vector3 nextPos, out float navFloorY))
                {
                    float realY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(nextPos, navFloorY, _heroActor, null);
                    Vector3 stepFlat = new Vector3(nextPos.x - currentFlatPos.x, 0f, nextPos.z - currentFlatPos.z);
                    if (dt > 0.0001f)
                        actualVelocity = stepFlat / dt;

                    _currentFloorY = Mathf.Lerp(_currentFloorY, realY, Mathf.Clamp01(dt * 18f));
                    _heroActor.position = new Vector3(nextPos.x, _currentFloorY + footOffset, nextPos.z);

                    Vector3 lookDir = stepFlat.sqrMagnitude > 0.0001f ? stepFlat.normalized : moveDir.normalized;
                    if (lookDir.sqrMagnitude > 0.001f)
                    {
                        _heroActor.rotation = Quaternion.Slerp(
                            _heroActor.rotation,
                            Quaternion.LookRotation(lookDir, Vector3.up),
                            Mathf.Clamp01(dt * 14f));
                    }
                }
            }
            else
            {
                float realY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(currentFlatPos, _currentFloorY, _heroActor, null);
                _currentFloorY = Mathf.Lerp(_currentFloorY, realY, Mathf.Clamp01(dt * 12f));
                _heroActor.position = new Vector3(_heroActor.position.x, _currentFloorY + footOffset, _heroActor.position.z);
            }

            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                _heroRig?.AnimatorController,
                actualVelocity,
                _currentFloorY,
                dt,
                isSprinting,
                HeroMoveSpeed);

            if (_heroRig != null && Application.isPlaying)
            {
                _heroRig.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _heroActor, _heroRig.AnimatorController, _heroRig.FootOffsetY, _currentFloorY, dt);
            }
        }

        private bool IsPointWalkableOnActiveDeck(Vector3 worldPos, out float floorY)
        {
            if (_activeNavBounds == null)
                _activeNavBounds = MotherShipInteriorGridData.GetNavBounds(ActiveDeck);
            return _activeNavBounds.IsWorldPointWalkable(worldPos.x, worldPos.z, out floorY, 0.35f);
        }

        private void CheckNearestInteraction()
        {
            if (_promptText == null || _heroActor == null) return;

            string move = GameInputBindings.KeycapOf(GameInputAction.MoveForward)
                + GameInputBindings.KeycapOf(GameInputAction.MoveLeft)
                + GameInputBindings.KeycapOf(GameInputAction.MoveBack)
                + GameInputBindings.KeycapOf(GameInputAction.MoveRight);
            string deckHint = DesktopInputRouter.IsUsingGamepad
                ? $"Analógico Esq: Andar  |  {DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.CameraLeft)}/{DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.CameraRight)}: Andar"
                : $"[{move}]: Andar  |  [1] Comando  [2] Máquinas  [3] Quartos";

            bool dwarfPresent = DwarfWorkshopConditionalGroup == null || DwarfWorkshopConditionalGroup.activeSelf;
            InteractableSpot nearest = null;
            float bestDist = InteractionRadiusMeters;

            Vector2 heroXZ = new Vector2(_heroActor.position.x, _heroActor.position.z);
            for (int i = 0; i < _interactables.Count; i++)
            {
                var spot = _interactables[i];
                if (spot.Deck != ActiveDeck) continue;
                if (spot.RequiresDwarf && !dwarfPresent) continue;

                float d = Vector2.Distance(heroXZ, new Vector2(spot.WorldPos.x, spot.WorldPos.z));
                if (d <= bestDist)
                {
                    bestDist = d;
                    nearest = spot;
                }
            }

            _promptText.text = nearest != null
                ? deckHint
                : $"{deckHint}   |   Aproxime-se de um console, porta ou NPC para interagir";

            // TRAVA: ponto com prompt precisa de algo 3D em cima (console/porta/NPC); erro alto 1× (editor/dev build)
            if (nearest != null)
                InteractableVisualGuard.VerifyRuntimePoint(gameObject.scene, nearest.Id, nearest.WorldPos, ShipSpotVisualRadiusMeters, "nave " + ActiveDeck);

            if (nearest != null && DesktopInputRouter.WasInteractOrConfirmPressed())
                nearest.OnInteract?.Invoke();

            _shipPromptClick = nearest != null ? nearest.OnInteract : null;
            if (_hudCanvas != null)
            {
                Font font = _promptText != null ? _promptText.font : null;
                _worldPrompt.Ensure(_hudCanvas.transform, font, () => _shipPromptClick?.Invoke());
                bool show = nearest != null;
                string text = show ? WorldInteractPromptView.CurrentInteractText(nearest.Label, socketIsName: false) : "";
                Vector3 world = show ? nearest.WorldPos + Vector3.up * WorldInteractPromptView.WorldHeightOffset : Vector3.zero;
                _worldPrompt.Tick(ShipCamera != null ? ShipCamera : Camera.main, world, text, show, Time.unscaledDeltaTime);
            }
        }

        // =========================================================================
        // AÇÕES REAIS DOS 3 CÔMODOS (SEM STUBS!)
        // =========================================================================
        private void RebuildInteractableSpots()
        {
            _interactables.Clear();
            var sockets = MotherShipInteriorGridData.GetAllSockets();
            foreach (var s in sockets)
            {
                Vector3 pos = ResolveSocketWorldPos(s);
                switch (s.SocketId)
                {
                    case "Socket_L1_StarMapHolo":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level1_Cockpit,
                            WorldPos = pos,
                            Label = "Abrir Mapa Estelar Holográfico (Viajar para Planetas)",
                            OnInteract = OpenStarMapTravelModal
                        });
                        break;

                    case "Socket_L1_PilotHelm":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level1_Cockpit,
                            WorldPos = pos,
                            Label = "Console de Comando (Mapa Estelar & Rota Orbital)",
                            OnInteract = OpenStarMapTravelModal
                        });
                        break;

                    case "Socket_L1_Elevator":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level1_Cockpit,
                            WorldPos = pos,
                            Label = "Elevador -> Descer para Sala de Máquinas (Nível 2)",
                            OnInteract = () => SwitchToDeck(MotherShipDeckLevel.Level2_EngineRoom)
                        });
                        break;

                    case "Trigger_L2_DwarfShopAndForge":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level2_EngineRoom,
                            WorldPos = pos,
                            RequiresDwarf = true,
                            Label = "Falar com O Anão (Loja 0% Juros & Ferreiro +0 → +11)",
                            OnInteract = OpenDwarfWorkshopModal
                        });
                        break;

                    case "Socket_L2_ShipCheckpoint":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level2_EngineRoom,
                            WorldPos = pos,
                            Label = "Checkpoint da Nave (4 Slots de Save + Cura 100%)",
                            OnInteract = OpenShipCheckpointModal
                        });
                        break;

                    case "Socket_L2_ReactorCore":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level2_EngineRoom,
                            WorldPos = pos,
                            Label = "Inspecionar Núcleo / Reator Quântico da Nave",
                            OnInteract = ShowReactorCoreStatus
                        });
                        break;

                    case "Socket_L2_Elevator":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level2_EngineRoom,
                            WorldPos = pos,
                            Label = "Elevador -> Subir para Ponte de Comando (Nível 1)",
                            OnInteract = () => SwitchToDeck(MotherShipDeckLevel.Level1_Cockpit)
                        });
                        break;

                    case "Socket_L3_KitchenCounter":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                            WorldPos = pos,
                            Label = "Cozinha & Cafeteira (Conversas da Tripulação)",
                            OnInteract = () => RestAndTriggerCrewInteraction("Cozinha da Tripulação", playSceneFirst: false, heals: false)
                        });
                        break;

                    case "Socket_L3_BanterDiningTable":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                            WorldPos = pos,
                            Label = "Mesa de Refeições (Conversas & Banters da Tripulação)",
                            OnInteract = () => RestAndTriggerCrewInteraction("Refeitório da Nave-Mãe", playSceneFirst: true, heals: false)
                        });
                        break;

                    case "Socket_L3_CaptainCabin":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                            WorldPos = pos,
                            Label = "Quarto do Capitão (Descansar 100% HP/MP)",
                            OnInteract = () => RestAndTriggerCrewInteraction("Quarto do Capitão", playSceneFirst: true)
                        });
                        break;

                    case "Socket_L3_KorrAndLegendariesCabins":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                            WorldPos = pos,
                            Label = "Cabines de Korr & Heróis Lendários (Conversas & Descanso)",
                            OnInteract = () => RestAndTriggerCrewInteraction("Cabines da Tripulação", playSceneFirst: true)
                        });
                        break;

                    case "Socket_L3_Elevator":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                            WorldPos = pos,
                            Label = "Elevador -> Voltar para Sala de Máquinas (Nível 2)",
                            OnInteract = () => SwitchToDeck(MotherShipDeckLevel.Level2_EngineRoom)
                        });
                        break;
                }
            }
        }

        private void OpenDwarfWorkshopModal()
        {
            if (_session == null) return;
            bool abandoned = _session.CenarioCBossDilemma != null && _session.CenarioCBossDilemma.KorrCityAbandoned;
            if (abandoned)
            {
                ShowToast("A oficina está vazia — O Anão permaneceu na Cidade do Korr.");
                return;
            }

            _session.ReconcileDwarfRescueStateForMotherShip();
            var talkRes = _session.TalkToDwarfInShipEngineRoom(out var dialogueLines);
            if (dialogueLines != null && dialogueLines.Count > 0)
            {
                var first = dialogueLines[0];
                ShowToast($"{first.Speaker}: \"{first.Text}\"");
            }
            else if (talkRes.Ok)
            {
                ShowToast(talkRes.Message);
            }

            EnsureUiHostAndModals();
            _dwarfModal.BindSession(_session);
            _dwarfModal.Open(DwarfModalView.ChoiceHub);
        }

        private void OpenShipCheckpointModal()
        {
            if (_session == null) return;
            // Checkpoint não cura (HP/MP só descansando nas cabines/quarto, com cura ou poção). Caído levanta com 1 HP (disco de checkpoint),
            // o descanso de verdade é no Quarto do Capitão / Cabines.
            PlanetDiscover.Core.Items.ConsumableAndFoodRules.ReviveDownedAtRestPoint(_session.PlayerSquad, isCampOrShip: false);
            _session.RememberCheckpointSnapshot(); // disco de checkpoint da nave grava o ponto de rewind
            EnsureUiHostAndModals();
            _checkpointBanner?.ShowBanner("Check Point — Nave-Mãe");
            _saveSlotsPanel.Open(_session, _session.CurrentSaveLocationLabel, onClosed: () =>
            {
                ShowToast("Checkpoint da Nave-Mãe pronto.");
            });
        }

        private void ShowReactorCoreStatus()
        {
            if (_session?.Galaxy?.Ship == null)
            {
                ShowToast("Núcleo Quântico estável em 100% de eficiência.");
                return;
            }
            var ship = _session.Galaxy.Ship;
            int warpTier = ship.WarpTier(_session.Upgrades != null ? _session.Upgrades.WarpDockLevel : 1);
            int shieldTier = ship.ShieldTier(_session.Upgrades != null ? _session.Upgrades.PlanetaryShieldLevel : 0);
            string planetName = _session.ActivePlanet != null ? _session.ActivePlanet.Name : "Órbita Segura";
            ShowDialogueCard(
                "NÚCLEO QUÂNTICO DA NAVE-MÃE",
                $"Status do Reator: ESTÁVEL (Cristais Ciano em Ressonância)\n" +
                $"Combustível de Dobra: {ship.Fuel}/{ship.MaxFuel}\n" +
                $"Motor Warp: Tier {warpTier}   ·   Escudo Planetário: Tier {shieldTier}\n" +
                $"Órbita Atual: {planetName}   ·   Soberanos: {_session.Inventory.Gold:N0}");
        }

        /// <summary>Só o Quarto do Capitão e as Cabines curam (100% HP/MP); Cozinha e Refeitório só têm as conversas.</summary>
        private void RestAndTriggerCrewInteraction(string areaLabel, bool playSceneFirst, bool heals = true)
        {
            if (_session == null) return;
            int healedCount = heals ? HealEntireSquadFull() : 0;
            if (heals) _session.RememberCheckpointSnapshot(); // descansar na cabine grava o ponto de rewind
            if (heals) PlanetDiscover.Presentation.Audio.SfxBus.RaiseRest(areaLabel); // SFX
            string restoredTxt = heals ? "HP/MP 100% restaurados" : "sem cura aqui — descanse no Quarto do Capitão ou nas Cabines";

            if (playSceneFirst && _session.MainStory != null)
            {
                var available = CrewDialogueAndBanterCatalog.GetAvailableScenes(_session.MainStory);
                CrewDialogueScene chosen = null;
                for (int i = 0; i < available.Count; i++)
                {
                    if (!_session.MainStory.WatchedCrewSceneIds.Contains(available[i].SceneId))
                    {
                        chosen = available[i];
                        break;
                    }
                }
                if (chosen == null && available.Count > 0)
                    chosen = available[UnityEngine.Random.Range(0, available.Count)];

                if (chosen != null)
                {
                    var res = _session.PlayCrewDialogueScene(chosen.SceneId);
                    string bearer = _session.MainStory.GetBearerShortName();
                    var sb = new System.Text.StringBuilder();
                    sb.AppendLine($"[{areaLabel} · {(heals ? healedCount + " aliado(s) com " : "")}{restoredTxt}]\n");
                    int maxTurns = Mathf.Min(6, chosen.Turns.Count);
                    for (int i = 0; i < maxTurns; i++)
                    {
                        var turn = chosen.Turns[i];
                        string spk = turn.Speaker.Replace("[Portador]", bearer);
                        string txt = turn.Text.Replace("[Portador]", bearer);
                        sb.AppendLine($"{spk} ({turn.Mood}): \"{txt}\"");
                    }
                    ShowDialogueCard(chosen.Title.ToUpperInvariant(), sb.ToString().TrimEnd());
                    ShowToast(res.Message);
                    return;
                }
            }

            // Live crew banter + cura completa
            var banter = CrewDialogueAndBanterCatalog.PickBanter(LiveBanterTrigger.ExplorationIdle, _session.MainStory, _session.Rng);
            _session.EmitLiveCrewBanter(LiveBanterTrigger.ExplorationIdle);
            if (banter != null && banter.Lines != null && banter.Lines.Count > 0)
            {
                string bearer = _session.MainStory != null ? _session.MainStory.GetBearerShortName() : "Portador";
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"[{areaLabel} · {(heals ? "HP e MP 100% restaurados para " + healedCount + " membro(s)" : restoredTxt)}]\n");
                for (int i = 0; i < banter.Lines.Count; i++)
                {
                    var line = banter.Lines[i];
                    sb.AppendLine($"{line.Speaker.Replace("[Portador]", bearer)} ({line.Mood}): \"{line.Text.Replace("[Portador]", bearer)}\"");
                }
                ShowDialogueCard($"TRIPULAÇÃO · {banter.TopicTag.ToUpperInvariant()}", sb.ToString().TrimEnd());
            }
            ShowToast(heals ? $"{areaLabel}: HP e MP de todo o esquadrão restaurados em 100%!" : $"{areaLabel}: conversa da tripulação (sem cura).");
        }

        private int HealEntireSquadFull()
        {
            int count = 0;
            if (_session?.PlayerSquad == null) return 0;
            for (int i = 0; i < _session.PlayerSquad.Count; i++)
            {
                var u = _session.PlayerSquad[i];
                if (u == null) continue;
                u.IsDowned = false;
                u.CurrentHp = u.MaxHp;
                u.CurrentMp = u.MaxMp;
                count++;
            }
            return count;
        }

        private void OpenStarMapTravelModal()
        {
            if (_starMapOverlay == null || _starMapListRoot == null || _session?.Galaxy?.Planets == null) return;

            _session.PlanetConquest?.EnsureInitializedForGalaxy(_session.Galaxy);

            for (int i = _starMapListRoot.childCount - 1; i >= 0; i--)
                Destroy(_starMapListRoot.GetChild(i).gameObject);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            int heroLv = (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0].Level : 1;
            string currentId = _session.Galaxy.Ship != null ? _session.Galaxy.Ship.CurrentPlanetId : "";
            var conquest = _session.PlanetConquest;
            bool hasFirstBase = conquest != null && conquest.HasFirstBase;
            var pendingTributes = conquest != null ? conquest.GetTotalPendingTributes() : new ColonyTributeSummary();

            // Cabeçalho tático da Ponte (Linha Oficial: F1 -> Nave-Mãe -> Conquista 1ª Base -> Colônias)
            var headerBanner = new GameObject("ConquestEmpireHeader");
            headerBanner.transform.SetParent(_starMapListRoot, false);
            headerBanner.AddComponent<RectTransform>().sizeDelta = new Vector2(820f, 54f);
            headerBanner.AddComponent<Image>().color = !hasFirstBase
                ? new Color(0.24f, 0.17f, 0.04f, 0.96f)
                : new Color(0.06f, 0.20f, 0.28f, 0.96f);

            string bannerText = !hasFirstBase
                ? "OBJETIVO DA LINHA OFICIAL: Selecione TERRA NOVA abaixo para iniciar a Conquista da sua 1ª Base Planetária!"
                : $"IMPÉRIO COLONIAL: {conquest.TotalConqueredCount}/10 Planetas Conquistados" +
                  (pendingTributes.HasAny
                      ? $"  ·  Tributos prontos: +{pendingTributes.Sovereigns:N0} Soberanos (+{pendingTributes.Metals}M/{pendingTributes.Minerals}Min/{pendingTributes.Organic}Org)"
                      : "  ·  Colônias produzindo recursos e Soberanos em tempo real");
            var headerLbl = CreateText(headerBanner.transform, "HeaderLbl", bannerText, font, 14,
                !hasFirstBase ? new Color(1.00f, 0.88f, 0.42f) : new Color(0.70f, 0.96f, 1.00f),
                new Vector2(pendingTributes.HasAny ? -110f : 0f, 0f),
                new Vector2(pendingTributes.HasAny ? 580f : 790f, 44f));
            headerLbl.alignment = TextAnchor.MiddleLeft;

            if (pendingTributes.HasAny)
            {
                CreateButton(headerBanner.transform, "CollectAllBtn",
                    $"COLETAR (+{pendingTributes.Sovereigns:N0})",
                    new Color(0.14f, 0.54f, 0.36f),
                    new Vector2(290f, 0f), new Vector2(205f, 36f), font, () =>
                    {
                        var res = _session.CollectColonyTributes(null);
                        ShowToast(res.Message);
                        OpenStarMapTravelModal();
                    });
            }

            // Botão Principal de Decolagem: Mapa Espacial 3D com Física 6-DOF Real
            var spaceFlightRow = new GameObject("LaunchSpaceFlight3DRow");
            spaceFlightRow.transform.SetParent(_starMapListRoot, false);
            spaceFlightRow.AddComponent<RectTransform>().sizeDelta = new Vector2(820f, 54f);
            spaceFlightRow.AddComponent<Image>().color = new Color(0.06f, 0.16f, 0.30f, 0.96f);
            var sfLbl = CreateText(spaceFlightRow.transform, "SfLbl",
                "MAPA ESPACIAL 3D (VOO LIVRE 6-DOF)  ·  Pilote a Nave-Mãe com Gravidade, Inércia Newtoniana, Órbitas e Dobra!",
                font, 13, new Color(0.56f, 0.94f, 1.00f), new Vector2(-115f, 0f), new Vector2(560f, 44f));
            sfLbl.alignment = TextAnchor.MiddleLeft;
            CreateButton(spaceFlightRow.transform, "LaunchSpaceBtn", "DECOLAR NO ESPAÇO 3D",
                new Color(0.12f, 0.52f, 0.72f), new Vector2(290f, 0f), new Vector2(205f, 38f), font, () =>
                {
                    var launch = _session.LaunchIntoSpaceFlight3D();
                    if (!launch.Ok)
                    {
                        ShowToast(launch.Message);
                        return;
                    }
                    KharDunSceneRuntimeController.SharedPhase1Session = _session;
                    GameBootstrapController.PendingCrossScenePlanetResume = true;
                    GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = true;
                    _starMapOverlay.SetActive(false);
                    ShowToast(launch.Message);
                    if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
                        MapTransitionLoadingController.TransitionToScene("PlanetDiscover", "cosmic_universe_map", _session);
                });

            foreach (var p in _session.Galaxy.Planets)
            {
                if (p == null) continue;
                string pid = p.PlanetId;
                bool isOriginKharDun = string.Equals(pid, PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase);
                bool isFirstBaseTarget = !hasFirstBase &&
                                         string.Equals(pid, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);
                bool isCurrent = string.Equals(pid, currentId, StringComparison.OrdinalIgnoreCase);
                bool levelOk = heroLv >= p.RequiredMinLevel || DevModeController.IsDevModeEnabled;
                var rec = conquest != null ? conquest.GetOrCreateRecord(p) : null;
                var stage = rec != null ? rec.Stage : PlanetConquestStage.Unexplored;

                var row = new GameObject($"Planet_{pid}");
                row.transform.SetParent(_starMapListRoot, false);
                row.AddComponent<RectTransform>().sizeDelta = new Vector2(820f, 56f);
                row.AddComponent<Image>().color = isFirstBaseTarget
                    ? new Color(0.24f, 0.19f, 0.05f, 0.96f)
                    : (rec != null && rec.IsConquered)
                        ? new Color(0.08f, 0.24f, 0.28f, 0.96f)
                        : isCurrent
                            ? new Color(0.10f, 0.20f, 0.32f, 0.95f)
                            : new Color(0.08f, 0.11f, 0.18f, 0.94f);

                string resList = FormatPlanetResourcesShort(p);
                string statusTag;
                if (isOriginKharDun)
                    statusTag = "[CAP. I · ORIGEM]";
                else if (rec != null && rec.IsConquered)
                    statusTag = rec.IsFirstBase
                        ? $"[1ª BASE · COLÔNIA NV.{rec.ColonyLevel}]"
                        : $"[CONQUISTADO · NV.{rec.ColonyLevel}]";
                else if (isFirstBaseTarget && stage == PlanetConquestStage.ReadyForMothershipLanding)
                    statusTag = "[★ 1ª BASE · POUSAR NAVE-MÃE]";
                else if (isFirstBaseTarget)
                    statusTag = $"[★ 1ª BASE · GUARDIÕES {rec.GuardiansDefeated}/{rec.RequiredGuardianClears}]";
                else if (stage == PlanetConquestStage.ReadyForMothershipLanding)
                    statusTag = "[POUSO DA NAVE-MÃE LIBERADO]";
                else if (stage == PlanetConquestStage.SurfaceLandingContested && rec != null)
                    statusTag = $"[CONQUISTA: {rec.GuardiansDefeated}/{rec.RequiredGuardianClears} GUARDIÕES]";
                else if (stage == PlanetConquestStage.OrbitalContested)
                    statusTag = "[ÓRBITA HOSTIL · COMBATE CÓSMICO]";
                else
                    statusTag = "[INEXPLORADO]";

                string info = $"{p.Name}  {statusTag}\n" +
                              $"Bioma: {p.Biome}  ·  Perigo {p.DangerLevel}  ·  Nível mín.: {p.RequiredMinLevel}  ·  Recursos: {resList}";
                var lbl = CreateText(row.transform, "Lbl", info, font, 13,
                    isFirstBaseTarget
                        ? new Color(1.00f, 0.93f, 0.66f)
                        : (levelOk ? Color.white : new Color(0.62f, 0.66f, 0.74f)),
                    new Vector2(-115f, 0f), new Vector2(560f, 48f));
                lbl.alignment = TextAnchor.MiddleLeft;

                string btnText;
                Color btnCol;
                if (isOriginKharDun)
                {
                    btnText = "CAPÍTULO I CONCLUÍDO";
                    btnCol = new Color(0.24f, 0.26f, 0.32f);
                }
                else if (!levelOk)
                {
                    btnText = $"REQ. NV.{p.RequiredMinLevel}";
                    btnCol = new Color(0.24f, 0.24f, 0.28f);
                }
                else if (rec != null && rec.IsConquered)
                {
                    btnText = rec.HasPendingTribute
                        ? $"IR P/ BASE (+{rec.AccumulatedSovereigns})"
                        : "IR PARA BASE";
                    btnCol = new Color(0.14f, 0.48f, 0.38f);
                }
                else if (stage == PlanetConquestStage.ReadyForMothershipLanding)
                {
                    btnText = "POUSAR NAVE-MÃE";
                    btnCol = new Color(0.74f, 0.52f, 0.08f);
                }
                else if (isFirstBaseTarget)
                {
                    btnText = "CONQUISTAR 1ª BASE";
                    btnCol = new Color(0.78f, 0.56f, 0.10f);
                }
                else if (stage == PlanetConquestStage.SurfaceLandingContested)
                {
                    btnText = "CONTINUAR CONQUISTA";
                    btnCol = new Color(0.18f, 0.44f, 0.68f);
                }
                else
                {
                    btnText = DevModeController.IsDevModeEnabled ? "CONQUISTAR (DEV)" : "COMBATE CÓSMICO";
                    btnCol = DevModeController.IsDevModeEnabled
                        ? new Color(0.46f, 0.28f, 0.62f)
                        : new Color(0.58f, 0.16f, 0.34f);
                }

                CreateButton(row.transform, "GoBtn", btnText, btnCol, new Vector2(290f, 0f), new Vector2(205f, 38f), font, () =>
                {
                    if (isOriginKharDun)
                    {
                        ShowToast("Khar-Dûn já foi concluída! Escolha Terra Nova para fundar sua 1ª Base Planetária.");
                        return;
                    }

                    // Se o planeta ainda está em ÓRBITA HOSTIL (e fora do Modo DEV), abre direto a Ponte do Marechal (Combate Cósmico)!
                    if (stage == PlanetConquestStage.OrbitalContested && !DevModeController.IsDevModeEnabled)
                    {
                        var combatRes = _session.StartOrbitalCombatFromSpace(pid);
                        if (!combatRes.Ok)
                        {
                            ShowToast(combatRes.Message);
                            return;
                        }
                        KharDunSceneRuntimeController.SharedPhase1Session = _session;
                        GameBootstrapController.PendingCrossScenePlanetResume = true;
                        GameBootstrapController.PendingCrossSceneOrbitalCombatLaunch = true;
                        _starMapOverlay.SetActive(false);
                        ShowToast(combatRes.Message);
                        if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
                            MapTransitionLoadingController.TransitionToScene("PlanetDiscover", pid, _session);
                        return;
                    }

                    var conquestRes = _session.StartPlanetConquestFromMotherShip(pid, DevModeController.IsDevModeEnabled);
                    if (!conquestRes.Ok)
                    {
                        ShowToast(conquestRes.Message);
                        return;
                    }

                    // Preserva a sessão viva para PlanetDiscover.unity (conquista de superfície + pouso da Gota d'Água!)
                    _session.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                    KharDunSceneRuntimeController.SharedPhase1Session = _session;
                    GameBootstrapController.PendingCrossScenePlanetResume = true;
                    _starMapOverlay.SetActive(false);
                    ShowToast(conquestRes.Message);

                    if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
                    {
                        MapTransitionLoadingController.TransitionToScene("PlanetDiscover", pid, _session);
                    }
                });
            }

            _starMapOverlay.SetActive(true);
        }

        private static string FormatPlanetResourcesShort(PlanetNode p)
        {
            if (p == null || p.AvailableResources == null || p.AvailableResources.Count == 0)
                return "Orgânicos";
            var parts = new List<string>(p.AvailableResources.Count);
            for (int i = 0; i < p.AvailableResources.Count; i++)
            {
                switch (p.AvailableResources[i])
                {
                    case PlanetDiscover.Core.Base.PlanetResourceType.Metals: parts.Add("Metais"); break;
                    case PlanetDiscover.Core.Base.PlanetResourceType.Minerals: parts.Add("Minerais"); break;
                    case PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter: parts.Add("Orgânicos"); break;
                }
            }
            return string.Join(" · ", parts);
        }

        private void ShowDialogueCard(string title, string body)
        {
            if (_dialogueOverlay == null) return;
            if (_dialogueTitleText != null) _dialogueTitleText.text = title;
            if (_dialogueBodyText != null) _dialogueBodyText.text = body;
            _dialogueOverlay.SetActive(true);
            if (Application.isPlaying)
            {
                bool heroIsFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
                string charId = VoiceLineService.ResolveCharacterId(title, null, heroIsFemale);
                VoiceLineService.EnsureGlobal()?.PlayLine(charId, body);
            }
        }

        private void CloseDialogueCard()
        {
            VoiceLineService.Instance?.Stop();
            if (_dialogueOverlay != null) _dialogueOverlay.SetActive(false);
        }

        // =========================================================================
        // AUTO-BOOTSTRAP SEGURO DOS 3 CÔMODOS 3D, MATERIAIS PBR, PROPS & HERÓI
        // =========================================================================
        private void EnsureEventSystem()
        {
            // Reaproveita o EventSystem já gravado em Scene_MotherShip_Base.unity (não cria o segundo).
            UguiEventSystemBootstrap.Ensure();
        }

        private void EnsureUiHostAndModals()
        {
            if (_uiTheme == null)
                _uiTheme = GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>() ?? gameObject.AddComponent<UIThemeAndPanelManager>();
            _uiTheme.EnsureInitialized();

            if (_feedback == null)
            {
                _feedback = GetComponent<CombatFloatingFeedbackController>() ?? FindFirstObjectByType<CombatFloatingFeedbackController>() ?? gameObject.AddComponent<CombatFloatingFeedbackController>();
                _feedback.Initialize(_uiTheme);
            }

            if (_dwarfModal == null)
            {
                _dwarfModal = GetComponent<DwarfMerchantAndBlacksmithModal>() ?? FindFirstObjectByType<DwarfMerchantAndBlacksmithModal>() ?? gameObject.AddComponent<DwarfMerchantAndBlacksmithModal>();
                _dwarfModal.Initialize(_uiTheme, _session, _feedback);
                _dwarfModal.OnWeaponEnhanced += RefreshLiveHeroEquipment;
            }

            if (_saveSlotsPanel == null)
                _saveSlotsPanel = GetComponent<SaveSlotsModalPanel>() ?? FindFirstObjectByType<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();

            if (_checkpointBanner == null)
            {
                _checkpointBanner = GetComponent<CheckpointBannerUI>() ?? FindFirstObjectByType<CheckpointBannerUI>() ?? gameObject.AddComponent<CheckpointBannerUI>();
                _checkpointBanner.Initialize(_uiTheme);
            }
        }

        private void EnsureRoomsAndPropsBootstrapped()
        {
            // Se a cena já foi construída pelo MotherShipSceneBuilder, localiza os 3 quartos existentes
            _deck1RoomRoot = GameObject.Find("mothership_deck1_cockpit_Room3D");
            _deck2RoomRoot = GameObject.Find("mothership_deck2_engineroom_Room3D");
            _deck3RoomRoot = GameObject.Find("mothership_deck3_quarters_Room3D");

            if (_deck1RoomRoot != null && _deck2RoomRoot != null && _deck3RoomRoot != null &&
                Deck1CameraPos != null && Deck2CameraPos != null && Deck3CameraPos != null)
            {
                return;
            }

            // Desativa quaisquer placeholders legados se a cena ainda tiver cubos antigos
            DisableLegacyPlaceholderIfFound("Deck1_Floor_Fallback");
            DisableLegacyPlaceholderIfFound("Deck2_MainFloor_Fallback");
            DisableLegacyPlaceholderIfFound("Deck2_Reactor_Fallback");
            DisableLegacyPlaceholderIfFound("Deck3_Floor_Fallback");
            DisableLegacyPlaceholderIfFound("Deck2_GoldRail_East");
            DisableLegacyPlaceholderIfFound("Deck2_GoldRail_West");

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.28f, 0.34f);

            var deck1Parent = GameObject.Find("Deck1_Cockpit_Bridge") ?? new GameObject("Deck1_Cockpit_Bridge");
            var deck2Parent = GameObject.Find("Deck2_EngineRoom_And_DwarfBay") ?? new GameObject("Deck2_EngineRoom_And_DwarfBay");
            var deck3Parent = GameObject.Find("Deck3_Kitchen_And_CrewQuarters") ?? new GameObject("Deck3_Kitchen_And_CrewQuarters");

            if (_deck1RoomRoot == null)
            {
                _deck1RoomRoot = InstantiateRuntimeRoom(Deck1ModelResource, "mothership_deck1_cockpit", deck1Parent.transform,
                    new Vector3(MotherShipInteriorGridData.Deck1OffsetX, 0f, 0f), out float fov1);
                if (fov1 > 10f) Deck1Fov = fov1;
                EnsurePointLight("Deck1_StarMapLight", deck1Parent.transform, new Vector3(MotherShipInteriorGridData.Deck1OffsetX, 3.6f, 0f), new Color(0.65f, 0.92f, 1.0f), 7.0f, 18f);
                EnsurePointLight("Deck1_HelmLight", deck1Parent.transform, new Vector3(MotherShipInteriorGridData.Deck1OffsetX + 4.0f, 3.2f, -1.0f), new Color(0.85f, 0.92f, 1.0f), 5.5f, 16f);
            }

            if (_deck2RoomRoot == null)
            {
                _deck2RoomRoot = InstantiateRuntimeRoom(Deck2ModelResource, "mothership_deck2_engineroom", deck2Parent.transform,
                    Vector3.zero, out float fov2);
                if (fov2 > 10f) Deck2Fov = fov2;
                EnsurePointLight("Deck2_ReactorCyanLight", deck2Parent.transform, new Vector3(0f, 4.5f, 4.0f), new Color(0.35f, 0.90f, 1.0f), 9.0f, 20f);
                EnsurePointLight("Deck2_HallAmbientLight", deck2Parent.transform, new Vector3(0f, 4.2f, 10.5f), new Color(0.95f, 0.90f, 0.85f), 6.5f, 18f);
            }

            if (_deck3RoomRoot == null)
            {
                _deck3RoomRoot = InstantiateRuntimeRoom(Deck3ModelResource, "mothership_deck3_quarters", deck3Parent.transform,
                    new Vector3(MotherShipInteriorGridData.Deck3OffsetX, 0f, 0f), out float fov3);
                if (fov3 > 10f) Deck3Fov = fov3;
                EnsurePointLight("Deck3_WarmLoungeLight", deck3Parent.transform, new Vector3(MotherShipInteriorGridData.Deck3OffsetX, 4.6f, 2.0f), new Color(1.0f, 0.88f, 0.72f), 8.0f, 18f);
                EnsurePointLight("Deck3_BackCorridorLight", deck3Parent.transform, new Vector3(MotherShipInteriorGridData.Deck3OffsetX, 4.6f, -4.0f), new Color(1.0f, 0.86f, 0.68f), 7.0f, 18f);
            }

            BindRoomAnchors(_deck1RoomRoot, out Deck1CameraPos, out Deck1CameraTarget, out Deck1HeroSpawn);
            BindRoomAnchors(_deck2RoomRoot, out Deck2CameraPos, out Deck2CameraTarget, out Deck2HeroSpawn);
            BindRoomAnchors(_deck3RoomRoot, out Deck3CameraPos, out Deck3CameraTarget, out Deck3HeroSpawn);

            if (DwarfWorkshopConditionalGroup == null)
            {
                DwarfWorkshopConditionalGroup = GameObject.Find("DwarfWorkshop_ConditionalGroup")
                    ?? new GameObject("DwarfWorkshop_ConditionalGroup");
                DwarfWorkshopConditionalGroup.transform.SetParent(deck2Parent.transform, false);
            }

            // Posiciona props 3D do Ferreiro + Checkpoint caso ainda não existam na cena
            var sockets = MotherShipInteriorGridData.GetAllSockets();
            foreach (var s in sockets)
            {
                if (string.IsNullOrEmpty(s.ResourcePath)) continue;
                if (GameObject.Find($"{s.SocketId}_Model3D") != null) continue;

                var prefab = Resources.Load<GameObject>(s.ResourcePath);
                if (prefab == null) continue;

                Transform parent = s.RequiresDwarfRescued ? DwarfWorkshopConditionalGroup.transform : deck2Parent.transform;
                var socketGo = new GameObject(s.SocketId);
                socketGo.transform.SetParent(parent, false);
                socketGo.transform.position = ResolveSocketWorldPos(s);
                socketGo.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);

                var inst = Instantiate(prefab, socketGo.transform, false);
                inst.name = $"{s.SocketId}_Model3D";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;

                float targetH = ResolvePropTargetHeight(s.SocketId);
                if (targetH > 0.05f) ScaleAndGroundProp(inst, targetH);

                if (s.SocketId == "Socket_L2_DwarfCounter3D")
                {
                    ApplyRuntimePropPbr(inst, "Textures/Ship/prop_dwarf_merchant_counter");
                    EnsurePointLight("Deck2_DwarfAlcoveWarmLight", DwarfWorkshopConditionalGroup.transform,
                        socketGo.transform.position + Vector3.up * 2.1f, new Color(1.0f, 0.80f, 0.48f), 7.5f, 10f);
                }
                else if (s.SocketId == "Socket_L2_DwarfAnvil3D")
                    ApplyRuntimePropPbr(inst, "Textures/Ship/prop_dwarf_blacksmith_anvil");
                else if (s.SocketId == "Socket_L2_DwarfNpc3D")
                    ApplyRuntimePropPbr(inst, "Textures/KharDun/npc_koor_dwarf_merchant");
            }
        }

        private GameObject InstantiateRuntimeRoom(string resourcePath, string roomKey, Transform parent, Vector3 worldPos, out float verticalFov)
        {
            verticalFov = 0f;
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return null;

            var inst = Instantiate(prefab, parent);
            inst.name = $"{roomKey}_Room3D";
            inst.transform.position = worldPos;
            inst.transform.rotation = Quaternion.identity;

            var matMap = BuildRuntimeMaterialsFromManifest(roomKey, out verticalFov);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string clean = mats[i].name.Replace(" (Instance)", "").Trim();
                    int dot = clean.IndexOf('.');
                    string baseClean = dot > 0 ? clean.Substring(0, dot) : clean;
                    if ((matMap.TryGetValue(clean, out var m) || matMap.TryGetValue(baseClean, out m)) && m != null)
                    {
                        mats[i] = m;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }

            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
            return inst;
        }

        private static Dictionary<string, Material> BuildRuntimeMaterialsFromManifest(string roomKey, out float verticalFov)
        {
            verticalFov = 0f;
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var jsonAsset = Resources.Load<TextAsset>($"Textures/Ship/Rooms/{roomKey}_materials");
            if (jsonAsset == null || string.IsNullOrWhiteSpace(jsonAsset.text)) return dict;

            string raw = jsonAsset.text.Trim();
            var doc = raw.StartsWith("[", StringComparison.Ordinal)
                ? JsonUtility.FromJson<RuntimeRoomMatManifest>("{\"items\":" + raw + "}")
                : JsonUtility.FromJson<RuntimeRoomMatManifest>(raw);
            if (doc?.items == null) return dict;

            verticalFov = doc.camera_fov_vertical_deg_16_9;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            foreach (var e in doc.items)
            {
                string key = !string.IsNullOrEmpty(e.materialName) ? e.materialName : e.name;
                if (string.IsNullOrEmpty(key)) continue;

                var prebaked = Resources.Load<Material>($"Materials/Ship/Rooms/{key}");
                if (prebaked != null)
                {
                    dict[key] = prebaked;
                    continue;
                }

                var mat = new Material(urpLit) { name = key, enableInstancing = true };
                float alpha = e.alpha > 0.0001f ? Mathf.Clamp01(e.alpha) : (e.baseColor != null && e.baseColor.Length >= 4 ? Mathf.Clamp01(e.baseColor[3]) : 1f);
                bool isTransparent = string.Equals(e.blendMode, "BLEND", StringComparison.OrdinalIgnoreCase) || alpha < 0.985f;

                var alb = !string.IsNullOrEmpty(e.albedo) ? Resources.Load<Texture2D>(e.albedo) : null;
                var nrm = !string.IsNullOrEmpty(e.normal) ? Resources.Load<Texture2D>(e.normal) : null;
                var emi = !string.IsNullOrEmpty(e.emissive) ? Resources.Load<Texture2D>(e.emissive) : null;
                var met = !string.IsNullOrEmpty(e.metallicMap) ? Resources.Load<Texture2D>(e.metallicMap) : null;

                Color baseCol = (e.baseColor != null && e.baseColor.Length >= 3)
                    ? new Color(e.baseColor[0], e.baseColor[1], e.baseColor[2], alpha)
                    : new Color(0.8f, 0.8f, 0.8f, alpha);

                if (alb != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                    mat.mainTexture = alb;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
                }
                else
                {
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
                    mat.color = baseCol;
                }

                if (nrm != null && mat.HasProperty("_BumpMap"))
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", nrm);
                }

                if (met != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetTexture("_MetallicGlossMap", met);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(e.smoothness > 0f ? e.smoothness : 0.65f));
                }
                else
                {
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp01(e.metallic));
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(e.smoothness));
                }

                if (isTransparent)
                {
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                    if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                }

                if (emi != null && mat.HasProperty("_EmissionMap"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", emi);
                    mat.SetColor("_EmissionColor", Color.white * Mathf.Clamp(e.emissionStrength > 0.01f ? e.emissionStrength * 0.5f : 0.85f, 0.35f, 1.85f));
                }
                else if (e.emissionStrength > 0.001f && e.emissionColor != null && e.emissionColor.Length >= 3 && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(e.emissionColor[0], e.emissionColor[1], e.emissionColor[2]) * Mathf.Clamp(e.emissionStrength * 0.42f, 0.25f, 2.1f));
                }

                dict[key] = mat;
            }
            return dict;
        }

        private void EnsureAnimatedHeroActor()
        {
            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                return;
            }

            Vector3 initialPos = Deck2HeroSpawn != null
                ? Deck2HeroSpawn.position
                : new Vector3(2.2f, 0.232f, 8.6f);

            var existing = GameObject.Find("MotherShip_HeroActor");
            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                existingPlaceholder: existing,
                fallbackSpawnPos: initialPos,
                fallbackYawDegrees: 270f,
                session: _session,
                parent: null,
                combatStance: false,
                equipWeapon: true);

            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroRig.RootObject.name = "MotherShip_HeroActor";
                _heroActor = _heroRig.Transform;
                PotionLiquidAuraController.BindHero(_heroActor, () =>
                    _session != null && _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null);
            }
        }

        private Vector3 ResolveSocketWorldPos(MotherShipSocketDefinition s)
        {
            GameObject room = s.Deck == MotherShipDeckLevel.Level1_Cockpit ? _deck1RoomRoot
                : (s.Deck == MotherShipDeckLevel.Level3_CrewQuarters ? _deck3RoomRoot : _deck2RoomRoot);
            string anchorName = MapSocketToAnchorName(s.SocketId);
            if (room != null && !string.IsNullOrEmpty(anchorName))
            {
                foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                {
                    if (string.Equals(t.name, anchorName, StringComparison.OrdinalIgnoreCase))
                        return t.position;
                }
            }
            return new Vector3(s.X, s.Y, s.Z);
        }

        private static string MapSocketToAnchorName(string socketId)
        {
            switch (socketId)
            {
                case "Socket_L1_Elevator":    return "Anchor_Elevator";
                case "Socket_L1_HeroSpawn":   return "Anchor_HeroSpawn";
                case "Socket_L1_StarMapHolo": return "Anchor_StarMapHolo";
                case "Socket_L1_PilotHelm":   return "Anchor_HelmConsole";
                case "Socket_L2_DwarfCounter3D":     return "Anchor_DwarfCounter";
                case "Socket_L2_DwarfNpc3D":         return "Anchor_DwarfNpc";
                case "Socket_L2_DwarfAnvil3D":       return "Anchor_DwarfAnvil";
                case "Trigger_L2_DwarfShopAndForge": return "Anchor_DwarfTrigger";
                case "Socket_L2_Elevator":           return "Anchor_Elevator";
                case "Socket_L2_HeroSpawn":          return "Anchor_HeroSpawn";
                case "Socket_L2_ReactorCore":        return "Anchor_ReactorCore";
                case "Socket_L2_ShipCheckpoint":     return "Anchor_ShipCheckpoint";
                case "Socket_L3_Elevator":           return "Anchor_Elevator";
                case "Socket_L3_HeroSpawn":          return "Anchor_HeroSpawn";
                case "Socket_L3_KitchenCounter":     return "Anchor_KitchenCounter";
                case "Socket_L3_BanterDiningTable":  return "Anchor_DiningTable";
                case "Socket_L3_CaptainCabin":       return "Anchor_Cabins";
                default: return null;
            }
        }

        private static void BindRoomAnchors(GameObject room, out Transform camPos, out Transform camTgt, out Transform heroSpawn)
        {
            camPos = null; camTgt = null; heroSpawn = null;
            if (room == null) return;
            foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, "Anchor_FixedCamera", StringComparison.OrdinalIgnoreCase)) camPos = t;
                else if (string.Equals(t.name, "Anchor_FixedCameraTarget", StringComparison.OrdinalIgnoreCase)) camTgt = t;
                else if (string.Equals(t.name, "Anchor_HeroSpawn", StringComparison.OrdinalIgnoreCase)) heroSpawn = t;
            }
        }

        private static float NormalizeVerticalFov(float configuredFov, float calibratedVerticalFov)
        {
            // Protege contra cenas antigas serializadas com FOV horizontal 62°/64°
            if (configuredFov < 20f || configuredFov > 52f)
                return calibratedVerticalFov;
            return configuredFov;
        }

        private static float ResolvePropTargetHeight(string socketId)
        {
            switch (socketId)
            {
                case "Socket_L2_DwarfCounter3D": return 0.98f;
                case "Socket_L2_DwarfNpc3D":     return 1.38f;
                case "Socket_L2_DwarfAnvil3D":   return 0.92f;
                case "Socket_L2_ShipCheckpoint": return 0.55f;
                default: return 0f;
            }
        }

        private static void ScaleAndGroundProp(GameObject go, float targetHeight)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            if (b.size.y > 0.005f)
                go.transform.localScale *= (targetHeight / b.size.y);
            b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            float groundY = go.transform.parent != null ? go.transform.parent.position.y : 0f;
            go.transform.position += new Vector3(0f, groundY - b.min.y, 0f);
        }

        private static void ApplyRuntimePropPbr(GameObject root, string texBasePath)
        {
            var alb = Resources.Load<Texture2D>($"{texBasePath}_albedo");
            if (alb == null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            mat.mainTexture = alb;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            var nrm = Resources.Load<Texture2D>($"{texBasePath}_normal");
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", nrm);
            }
            var met = Resources.Load<Texture2D>($"{texBasePath}_metallic");
            if (met != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", met);
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
        }

        private static void DisableLegacyPlaceholderIfFound(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) go.SetActive(false);
        }

        private static void EnsurePointLight(string name, Transform parent, Vector3 pos, Color col, float intensity, float range)
        {
            if (GameObject.Find(name) != null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
        }

        // =========================================================================
        // HUD DA NAVE + OVERLAYS DO MAPA ESTELAR & DIÁLOGOS DA TRIPULAÇÃO
        // =========================================================================
        private void BuildShipHudAndOverlays()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cGo = new GameObject("MotherShipFixedCameraHud");
            cGo.transform.SetParent(transform, false);
            _hudCanvas = cGo.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 110;
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            cGo.AddComponent<GraphicRaycaster>();

            _deckBannerText = MakeFramedBanner(cGo.transform, "DeckBanner", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(680f, 140f), font, 16, new Color(1f, 0.90f, 0.56f), HudUiKit.TexBanner);
            HudUiKit.ApplyTopCenterSafeArea((RectTransform)_deckBannerText.transform.parent.parent, 680f, 140f, -6f);

            _toastText = MakeFramedBanner(cGo.transform, "ShipToast", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -148f), new Vector2(560f, 100f), font, 16, new Color(0.42f, 0.96f, 1f), HudUiKit.TexBanner);
            HudUiKit.ApplyTopCenterSafeArea((RectTransform)_toastText.transform.parent.parent, 560f, 100f, -148f);
            _toastText.transform.parent.parent.gameObject.SetActive(false);

            // Prompt solto no rodapé removido — o compact HUD moldurado ocupa essa faixa;
            // a interação na nave continua por proximidade nos consoles.
            _promptText = null;

            // HUD Unificado de Vitais (HP/MP/EXP), Classe Ativa e Soberanos dentro da Nave-Mãe
            var compactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            compactHud.Initialize(cGo.transform, _session, font, showSkillSlots: false);
            LootFeedOverlay.Ensure();

            // Modal Mapa Estelar Holográfico (Deck 1) com rolagem suave para todos os 11 planetas + cabeçalho imperial
            _starMapOverlay = BuildModalFrame(cGo.transform, "StarMapTravelOverlay", "MAPA ESTELAR HOLOGRÁFICO — CONQUISTA & COLÔNIAS",
                font, new Vector2(920f, 740f), () => _starMapOverlay.SetActive(false), out Transform starPanel);

            var viewportGo = new GameObject("StarMapViewport");
            viewportGo.transform.SetParent(starPanel, false);
            var vpRt = viewportGo.AddComponent<RectTransform>();
            vpRt.anchoredPosition = new Vector2(0f, -24f);
            vpRt.sizeDelta = new Vector2(856f, 620f);
            viewportGo.AddComponent<Image>().color = new Color(0.02f, 0.04f, 0.08f, 0.35f);
            viewportGo.AddComponent<RectMask2D>();

            var scroll = viewportGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;
            scroll.viewport = vpRt;

            var listGo = new GameObject("StarMapList");
            listGo.transform.SetParent(viewportGo.transform, false);
            var lrt = listGo.AddComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = Vector2.zero;
            lrt.sizeDelta = new Vector2(0f, 0f);
            var vlg = listGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6;
            vlg.padding = new RectOffset(8, 8, 8, 12);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;
            var csf = listGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = lrt;

            _starMapListRoot = listGo.transform;
            _starMapOverlay.SetActive(false);

            // Modal Diálogos da Tripulação / Status do Reator (Deck 2/3)
            _dialogueOverlay = BuildModalFrame(cGo.transform, "CrewDialogueOverlay", "COMUNICAÇÃO INTERNA DA NAVE-MÃE",
                font, new Vector2(880f, 440f), CloseDialogueCard, out Transform dlgPanel);
            _dialogueTitleText = dlgPanel.Find("Title")?.GetComponent<Text>();
            _dialogueBodyText = CreateText(dlgPanel, "BodyText", "", font, 16, new Color(0.92f, 0.95f, 1.0f),
                new Vector2(0f, -15f), new Vector2(800f, 300f));
            _dialogueBodyText.alignment = TextAnchor.UpperLeft;
            _dialogueOverlay.SetActive(false);
        }

        private GameObject BuildModalFrame(Transform parent, string name, string title, Font font, Vector2 size, Action onClose, out Transform panelOut)
        {
            var dim = new GameObject(name);
            dim.transform.SetParent(parent, false);
            var drt = dim.AddComponent<RectTransform>();
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
            drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
            dim.AddComponent<Image>().color = new Color(0.01f, 0.02f, 0.05f, 0.80f);

            var panel = new GameObject("Window");
            panel.transform.SetParent(dim.transform, false);
            panel.AddComponent<RectTransform>().sizeDelta = size;
            panel.AddComponent<Image>().color = new Color(0.05f, 0.07f, 0.13f, 0.97f);

            CreateText(panel.transform, "Title", title, font, 20, new Color(0.98f, 0.85f, 0.36f),
                new Vector2(-75f, size.y * 0.5f - 34f), new Vector2(size.x - 220f, 38f));

            CreateButton(panel.transform, "BtnClose", "FECHAR [ESC]", new Color(0.45f, 0.16f, 0.16f),
                new Vector2(size.x * 0.5f - 95f, size.y * 0.5f - 34f), new Vector2(150f, 36f), font, onClose);

            panelOut = panel.transform;
            return dim;
        }

        private void ShowToast(string msg)
        {
            if (_toastText != null)
            {
                _toastText.text = msg;
                if (_toastText.transform.parent != null && _toastText.transform.parent.parent != null)
                    _toastText.transform.parent.parent.gameObject.SetActive(true);
            }
            _toastTimer = 4.2f;
            PlanetDiscover.Presentation.Audio.SfxBus.RaiseToast(msg); // ui/error · notification · quest_complete (SfxEventRouter)
        }

        private static Text MakeBar(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, Font font, int fontSize, Color textCol, Color bgCol)
        {
            return MakeFramedBanner(parent, name, anchor, anchor, offset, size, font, fontSize, textCol, HudUiKit.TexPanelMain);
        }

        private static Text MakeFramedBanner(Transform parent, string name, Vector2 anchorMin, Vector2 pivot,
            Vector2 offset, Vector2 size, Font font, int fontSize, Color textCol, string framePath)
        {
            var bar = HudUiKit.CreateFramedRect(parent, name, anchorMin, anchorMin, pivot, offset, size, framePath);
            var host = HudUiKit.CreateInsetHost(bar.transform, "Inner",
                framePath == HudUiKit.TexBanner ? HudUiKit.InsetBanner : HudUiKit.InsetPanelMain);
            var t = CreateText(host, "Text", "", font, fontSize, textCol, Vector2.zero, Vector2.zero);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 11;
            t.resizeTextMaxSize = fontSize;
            return t;
        }

        private static Text CreateText(Transform parent, string name, string content, Font font, int fontSize, Color col, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.text = content;
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = col;
            return t;
        }

        private static void CreateButton(Transform parent, string name, string label, Color bg, Vector2 pos, Vector2 size, Font font, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.AddComponent<Image>().color = bg;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateText(go.transform, "Lbl", label, font, 14, Color.white, Vector2.zero, size);
        }
    }
}
